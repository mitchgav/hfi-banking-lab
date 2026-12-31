using Azure;
using Azure.Core;
using Azure.Storage.Blobs.Models;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Hfi.BankingLab.Portal.Services.Demo;

/// <summary>
/// Launches the single preconfigured Azure Container Apps Job. All reservation
/// and allowance decisions are durable, not tied to an App Service process.
/// </summary>
public sealed class DemoCloudExecutionService
{
    private const string ApiVersion = "2025-07-01";
    private static readonly Uri ArmOrigin = new("https://management.azure.com");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly DemoCloudStorage _storage;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<DemoCloudExecutionService> _logger;
    private readonly string _jobId;

    public DemoCloudExecutionService(DemoCloudStorage storage,
        IHttpClientFactory httpClientFactory, IConfiguration configuration,
        ILogger<DemoCloudExecutionService> logger)
    {
        _storage = storage;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _jobId = configuration["Demo:JobResourceId"]
            ?? throw new InvalidOperationException("Demo job is not configured.");

        // Only a server-configured, specific Azure job is permitted.
        // Never accept an ARM URL, image, command or resource size from a visitor.
        if (!Regex.IsMatch(_jobId,
            @"\A/subscriptions/[0-9a-fA-F-]{36}/resourceGroups/[\w.()-]+/providers/Microsoft\.App/jobs/[a-zA-Z0-9-]+\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new InvalidOperationException("Invalid demo job resource ID.");
    }

    private sealed record Execution(string Name, Guid? RunId, string Status)
    {
        public bool IsTerminal => Status is "Succeeded" or "Failed" or "Stopped";
    }

    public async Task<DemoLaunchResult> TryStartAsync()
    {
        // Do not cancel dispatch just because a visitor closes their tab.
        // A timed-out/ambiguous ARM response is never automatically retried.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        var ct = timeout.Token;
        Guid? reservedRunId = null;

        try
        {
            var (ledger, etag) = await ReadLedgerAsync(ct);
            var now = DateTimeOffset.UtcNow;
            var limit = ledger.GetLimitMessage(now);
            if (limit is not null)
                return Reject(limit);

            // Verify job history before replacing the previous reservation.
            // If the prior start was ambiguous and is not visible, fail
            // closed rather than risk a second execution or unexpected cost.
            var executions = await ListExecutionsAsync(ct);
            if (executions.Any(e => !e.IsTerminal))
                return Reject("A demonstration is already running. Please try again shortly.");

            var previousEnded = !ledger.ActiveRunId.HasValue
                || executions.Any(e => e.IsTerminal &&
                    (e.RunId == ledger.ActiveRunId
                     || (ledger.ActiveExecutionName is not null
                         && e.Name == ledger.ActiveExecutionName)));
            if (!previousEnded)
                return Reject("The previous execution is awaiting confirmation. Please try again shortly.");

            var runId = Guid.NewGuid();
            var template = await BuildExecutionTemplateAsync(runId, ct);
            var next = ledger.TryReserve(runId, now, previousEnded);
            if (next is null)
                return Reject("The demonstration is currently unavailable.");

            // Conditional upload is the distributed compare-and-swap.
            // Only one request can reserve the same previous ledger version.
            ETag reservationTag;
            try
            {
                reservationTag = await WriteLedgerAsync(next, etag, ct);
                reservedRunId = runId;
            }
            catch (RequestFailedException ex) when (ex.Status is 409 or 412)
            {
                return Reject("Another demonstration was just requested. Please try again shortly.");
            }

            using var response = await SendArmAsync(HttpMethod.Post,
                JobUri("/start"), template.ToJsonString(), ct);

            if (response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Accepted)
            {
                // HTTP 202 can have no body. Execution history includes the
                // reserved GUID in the non-secret environment variables.
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    try
                    {
                        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct));
                        var name = body?["name"]?.GetValue<string>();
                        if (!string.IsNullOrWhiteSpace(name))
                            await WriteLedgerAsync(next with { ActiveExecutionName = name },
                                reservationTag, ct);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Could not record execution name for {RunId}.", runId);
                    }
                }
                return new DemoLaunchResult(true, runId, "Cloud execution requested.");
            }

            _logger.LogWarning("ARM start returned {StatusCode} for {RunId}.",
                response.StatusCode, runId);

            // A definitive rejection releases the reservation, but never
            // refunds the allowance. Ambiguous/5xx results retain the lock.
            if (response.StatusCode is HttpStatusCode.BadRequest
                or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                or HttpStatusCode.NotFound)
            {
                await WriteLedgerAsync(next with { ActiveRunId = null },
                    reservationTag, ct);
                return Reject("The cloud worker could not be started. Please try again later.");
            }

            return new DemoLaunchResult(true, runId,
                "Azure has not yet confirmed the request. Monitoring will wait for progress.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cloud demo launch could not be confirmed.");
            return reservedRunId.HasValue
                ? new DemoLaunchResult(true, reservedRunId,
                    "Azure has not yet confirmed the request. Monitoring will wait for progress.")
                : Reject("The cloud demonstration is temporarily unavailable.");
        }
    }

    private static DemoLaunchResult Reject(string message) => new(false, null, message);

    private async Task<(DemoLaunchLedger Ledger, ETag? Tag)> ReadLedgerAsync(CancellationToken ct)
    {
        try
        {
            var blob = await _storage.Control.GetBlobClient("launch-ledger.json")
                .DownloadContentAsync(ct);
            var ledger = JsonSerializer.Deserialize<DemoLaunchLedger>(
                blob.Value.Content.ToString(), JsonOptions)
                ?? throw new InvalidOperationException("Invalid launch ledger.");
            return (ledger, blob.Value.Details.ETag);
        }
        catch (RequestFailedException ex) when (ex.Status == 404 && ex.ErrorCode == "BlobNotFound")
        {
            return (new DemoLaunchLedger(), null);
        }
    }

    private async Task<ETag> WriteLedgerAsync(DemoLaunchLedger ledger, ETag? previous,
        CancellationToken ct)
    {
        var conditions = previous.HasValue
            ? new BlobRequestConditions { IfMatch = previous.Value }
            : new BlobRequestConditions { IfNoneMatch = ETag.All };
        var options = new BlobUploadOptions
        {
            Conditions = conditions,
            HttpHeaders = new BlobHttpHeaders { ContentType = "application/json" }
        };
        var response = await _storage.Control.GetBlobClient("launch-ledger.json")
            .UploadAsync(BinaryData.FromString(JsonSerializer.Serialize(ledger, JsonOptions)), options, ct);
        return response.Value.ETag;
    }

    private Uri JobUri(string suffix) => new(ArmOrigin, $"{_jobId}{suffix}?api-version={ApiVersion}");

    private async Task<HttpResponseMessage> SendArmAsync(HttpMethod method, Uri uri,
        string? json, CancellationToken ct)
    {
        // Validate even server-provided pagination links before sending a token.
        if (uri.Scheme != "https" || uri.Host != ArmOrigin.Host || !uri.IsDefaultPort)
            throw new InvalidOperationException("Invalid Azure management URL.");

        var token = await _storage.Credential.GetTokenAsync(
            new TokenRequestContext(["https://management.azure.com/.default"]), ct);
        using var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        if (json is not null)
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using var client = _httpClientFactory.CreateClient("DemoArm");
        return await client.SendAsync(request, ct);
    }

    private async Task<JsonNode> ReadArmAsync(Uri uri, CancellationToken ct)
    {
        using var response = await SendArmAsync(HttpMethod.Get, uri, null, ct);
        response.EnsureSuccessStatusCode();
        return JsonNode.Parse(await response.Content.ReadAsStringAsync(ct))
            ?? throw new InvalidOperationException("Empty ARM response.");
    }

    private async Task<List<Execution>> ListExecutionsAsync(CancellationToken ct)
    {
        var result = new List<Execution>();
        Uri? uri = JobUri("/executions");
        // Bound history traversal; fail closed if ARM responses are incomplete.
        for (var page = 0; uri is not null && page < 10; page++)
        {
            var body = await ReadArmAsync(uri, ct);
            var values = body["value"]?.AsArray()
                ?? throw new InvalidOperationException("Missing execution history.");
            foreach (var execution in values)
            {
                var properties = execution?["properties"];
                Guid? runId = null;
                if (properties?["template"]?["containers"] is JsonArray containers)
                {
                    foreach (var container in containers)
                    {
                        if (container?["env"] is not JsonArray env) continue;
                        foreach (var variable in env)
                        {
                            if (variable?["name"]?.GetValue<string>() == "HFI_WORKER_RUN_ID"
                                && Guid.TryParse(variable?["value"]?.GetValue<string>(), out var parsed))
                                runId = parsed;
                        }
                    }
                }
                result.Add(new Execution(
                    execution?["name"]?.GetValue<string>() ?? "",
                    runId, properties?["status"]?.GetValue<string>() ?? "Unknown"));
            }
            var nextLink = body["nextLink"]?.GetValue<string>();
            uri = string.IsNullOrWhiteSpace(nextLink) ? null : new Uri(nextLink);
        }
        if (uri is not null)
            throw new InvalidOperationException("Execution history exceeded the safety bound.");
        return result;
    }

    private async Task<JsonObject> BuildExecutionTemplateAsync(Guid runId, CancellationToken ct)
    {
        var job = await ReadArmAsync(JobUri(""), ct);
        var properties = job["properties"] ?? throw new InvalidOperationException("Missing job configuration.");
        var configuration = properties["configuration"];
        var template = properties["template"];
        var manual = configuration?["manualTriggerConfig"];
        var containers = template?["containers"]?.AsArray();
        var container = containers?.Count == 1 ? containers[0] : null;

        // Refuse to launch if the configured Azure job drifts away from
        // our approved cost envelope. Never substitute visitor settings.
        if (configuration?["triggerType"]?.GetValue<string>() != "Manual"
            || (configuration?["replicaTimeout"]?.GetValue<int>() is not > 0 or > 180)
            || configuration?["replicaRetryLimit"]?.GetValue<int>() != 0
            || manual?["parallelism"]?.GetValue<int>() != 1
            || manual?["replicaCompletionCount"]?.GetValue<int>() != 1
            || properties["workloadProfileName"]?.GetValue<string>() != "Consumption"
            || template?["initContainers"] is JsonArray init && init.Count != 0
            || container?["resources"]?["cpu"]?.GetValue<double>() != 1
            || container?["resources"]?["memory"]?.GetValue<string>() != "2Gi")
            throw new InvalidOperationException("Azure job exceeds the approved execution configuration.");

        var image = container?["image"]?.GetValue<string>() ?? "";
        if (!Regex.IsMatch(image, @"\Aghcr\.io/mitchgav/hfi-banking-lab-selenium:[a-f0-9]{40}\z"))
            throw new InvalidOperationException("Worker image must be pinned to a Git commit.");

        // ARM replaces the entire execution template. Rebuild the single
        // approved container using the exact published image and resources.
        return new JsonObject
        {
            ["containers"] = new JsonArray(new JsonObject
            {
                ["name"] = container?["name"]?.GetValue<string>() ?? "main",
                ["image"] = image,
                ["resources"] = new JsonObject { ["cpu"] = 1, ["memory"] = "2Gi" },
                ["env"] = new JsonArray(
                    new JsonObject { ["name"] = "HFI_WORKER_RUN_ID", ["value"] = runId.ToString("D") },
                    new JsonObject { ["name"] = "HFI_DEMO_STORAGE_ACCOUNT", ["value"] = _storage.AccountName })
            })
        };
    }
}
