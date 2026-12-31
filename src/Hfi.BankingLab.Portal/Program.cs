
using Hfi.BankingLab.Portal.Data;
using Hfi.BankingLab.Portal.Services.Demo;
using Microsoft.AspNetCore.DataProtection;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Each Linux worker hosts an isolated copy of the existing legacy
// interface. This configuration is set only by its entrypoint.
Guid? workerRunId = null;
var configuredWorkerRunId = builder.Configuration["Demo:WorkerRunId"];
if (configuredWorkerRunId is not null)
{
    if (!Guid.TryParse(configuredWorkerRunId, out var parsedRunId)
        || parsedRunId == Guid.Empty)
    {
        throw new InvalidOperationException("Invalid worker run ID.");
    }

    workerRunId = parsedRunId;
    builder.WebHost.UseUrls("http://127.0.0.1:5253");
}

// Register application services.
builder.Services.AddRazorPages();
builder.Services.AddScoped<CreditReviewRepository>();
builder.Services.AddSingleton<DemoRunStore>();

// Cloud execution is explicitly enabled only after infrastructure,
// identity assignments, and the validated worker image are ready.
var cloudEnabled = !workerRunId.HasValue
    && !builder.Environment.IsDevelopment()
    && builder.Configuration.GetValue<bool>("Demo:CloudEnabled");

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<DemoArtifactService>();
    builder.Services.AddSingleton<IDemoArtifactService>(
        services => services.GetRequiredService<DemoArtifactService>());
    builder.Services.AddSingleton<DemoExecutionService>();
}
else if (cloudEnabled)
{
    builder.Services.AddSingleton<DemoCloudStorage>();
    builder.Services.AddSingleton<IDemoArtifactService, DemoCloudArtifactService>();
    builder.Services.AddSingleton<DemoCloudExecutionService>();
    builder.Services.AddSingleton<DemoCloudAccess>();
    builder.Services.AddDataProtection();
    builder.Services.AddHttpClient("DemoArm", client =>
        client.Timeout = TimeSpan.FromSeconds(15))
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false
        });

    // Bound anonymous request traffic before contacting cloud storage.
    // The signed run cookie further restricts access to one visitor run.
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
            context =>
            {
                var path = context.Request.Path;
                if (path.StartsWithSegments("/api/demo"))
                {
                    var screenshot = path.Value?.Contains("/screenshots/",
                        StringComparison.OrdinalIgnoreCase) == true;
                    return RateLimitPartition.GetFixedWindowLimiter(
                        screenshot ? "demo-screenshots" : "demo-progress",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = screenshot ? 60 : 90,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                            AutoReplenishment = true
                        });
                }
                if (path.StartsWithSegments("/Demo"))
                {
                    return RateLimitPartition.GetFixedWindowLimiter(
                        "demo-dashboard", _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 20,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                            AutoReplenishment = true
                        });
                }
                return RateLimitPartition.GetNoLimiter("other");
            });
    });
}

var app = builder.Build();

// Seed exactly the run requested by the worker. No SQL connection
// or externally visible legacy form is needed for the demonstration.
if (workerRunId.HasValue)
{
    app.Services.GetRequiredService<DemoRunStore>()
        .CreateRun(workerRunId.Value);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment() && !workerRunId.HasValue)
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// The worker serves HTTP on loopback only. Keep HTTPS redirection
// for the existing public App Service and ordinary development runs.
if (!workerRunId.HasValue)
{
    app.UseHttpsRedirection();
}

// The public host exposes only the dashboard and read-only artifact
// API when explicitly enabled. Legacy write forms stay private.
if (!app.Environment.IsDevelopment() && !workerRunId.HasValue)
{
    app.Use(async (context, next) =>
    {
        var path = context.Request.Path;
        var allowedDashboard = cloudEnabled
            && path.Equals(new PathString("/Demo/Dashboard"));
        if ((path.StartsWithSegments("/Demo") && !allowedDashboard)
            || (path.StartsWithSegments("/api/demo") && !cloudEnabled))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    });
}

app.UseRouting();
if (cloudEnabled)
{
    app.UseRateLimiter();
}
app.UseAuthorization();

app.MapStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

// ========================================================
// Credit review REST API
// ========================================================

app.MapGet("/api/credit-reviews",
    async (CreditReviewRepository repository) =>
    {
        var asOfDate = new DateTime(2026, 12, 27);

        var reviewIds =
            await repository.GetOverdueReviewIdsAsync(asOfDate);

        return Results.Ok(reviewIds);
    });

app.MapGet("/api/credit-reviews/{id:int}",
    async (int id, CreditReviewRepository repository) =>
    {
        var review = await repository.GetByIdAsync(id);

        if (review is null)
        {
            return Results.NotFound();
        }

        return Results.Ok(review);
    });

// ========================================================
// Demonstration artifact API
// ========================================================

// The same API contract supports local artifacts and private cloud blobs.
if (app.Environment.IsDevelopment() || cloudEnabled)
{
    var demoApi = app.MapGroup("/api/demo/runs/{runId:guid}");

    demoApi.MapGet("/progress",
        async (
            Guid runId,
            IDemoArtifactService artifacts,
            HttpContext context,
            CancellationToken cancellationToken) =>
        {
            if (cloudEnabled && !context.RequestServices
                .GetRequiredService<DemoCloudAccess>().Allows(context, runId))
                return Results.NotFound();

            // Progress snapshots change throughout execution.
            context.Response.Headers.CacheControl = "no-store";

            var progress = await artifacts.GetProgressAsync(
                runId,
                cancellationToken);

            if (progress is null)
            {
                return Results.NotFound();
            }

            return Results.Content(
                progress,
                "application/json");
        });

    demoApi.MapGet("/screenshots/{fileName}",
        async (
            Guid runId,
            string fileName,
            IDemoArtifactService artifacts,
            HttpContext context,
            CancellationToken cancellationToken) =>
        {
            if (cloudEnabled && !context.RequestServices
                .GetRequiredService<DemoCloudAccess>().Allows(context, runId))
                return Results.NotFound();

            // Captures have unique names and are never changed during
            // execution. Cache only in the authorized visitor's browser.
            context.Response.Headers.CacheControl = cloudEnabled
                ? "private, max-age=600, immutable" : "no-store";

            var screenshot = await artifacts.GetScreenshotAsync(
                runId,
                fileName,
                cancellationToken);

            if (screenshot is null)
            {
                return Results.NotFound();
            }

            return Results.File(
                screenshot,
                "image/png");
        });
}

app.Run();
