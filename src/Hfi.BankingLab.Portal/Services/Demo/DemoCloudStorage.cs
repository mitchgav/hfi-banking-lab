using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using System.Text.RegularExpressions;

namespace Hfi.BankingLab.Portal.Services.Demo;

/// <summary>
/// Shared managed-identity clients. Account credentials are never stored
/// in the application or sent to a visitor.
/// </summary>
public sealed class DemoCloudStorage
{
    public string AccountName { get; }
    public ManagedIdentityCredential Credential { get; } = new();
    public BlobContainerClient Artifacts { get; }
    public BlobContainerClient Control { get; }

    public DemoCloudStorage(IConfiguration configuration)
    {
        AccountName = configuration["Demo:StorageAccount"]
            ?? throw new InvalidOperationException("Demo storage is not configured.");

        if (!Regex.IsMatch(AccountName, @"\A[a-z0-9]{3,24}\z"))
            throw new InvalidOperationException("Invalid demo storage account.");

        var options = new BlobClientOptions();
        options.Retry.MaxRetries = 2;
        options.Retry.NetworkTimeout = TimeSpan.FromSeconds(8);
        var service = new BlobServiceClient(
            new Uri($"https://{AccountName}.blob.core.windows.net"),
            Credential, options);
        Artifacts = service.GetBlobContainerClient("demo-runs");
        Control = service.GetBlobContainerClient("demo-control");
    }
}

/// <summary>Read-only access to authenticated, run-specific cloud artifacts.</summary>
public sealed class DemoCloudArtifactService(DemoCloudStorage storage) : IDemoArtifactService
{
    public async Task<string?> GetProgressAsync(Guid runId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await storage.Artifacts.GetBlobClient($"{runId:D}/progress.json")
                .DownloadContentAsync(cancellationToken);
            return result.Value.Content.ToString();
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task<byte[]?> GetScreenshotAsync(Guid runId, string fileName,
        CancellationToken cancellationToken = default)
    {
        // A visitor must never be able to construct an arbitrary blob path.
        if (!Regex.IsMatch(fileName, @"\A[0-9]{4,10}\.png\z"))
            return null;

        try
        {
            var result = await storage.Artifacts.GetBlobClient($"{runId:D}/screenshots/{fileName}")
                .DownloadContentAsync(cancellationToken);
            // Captures are bounded, synthetic PNGs produced by the worker.
            if (result.Value.Content.ToMemory().Length > 2 * 1024 * 1024)
                return null;
            return result.Value.Content.ToArray();
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }
}
