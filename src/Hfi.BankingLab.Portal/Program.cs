
using Hfi.BankingLab.Portal.Data;
using Hfi.BankingLab.Portal.Services.Demo;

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

// Local execution and artifact storage are development-only.
// Cloud deployment will use managed execution and storage services.
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<DemoArtifactService>();
    builder.Services.AddSingleton<DemoExecutionService>();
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

// Fail closed on the public host until cloud launch, storage and
// cost controls have been implemented. Development remains unchanged.
if (!app.Environment.IsDevelopment() && !workerRunId.HasValue)
{
    app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/Demo")
            || context.Request.Path.StartsWithSegments("/api/demo"))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    });
}

app.UseRouting();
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

// Public deployment requires cloud storage and access controls.
if (app.Environment.IsDevelopment())
{
    var demoApi = app.MapGroup("/api/demo/runs/{runId:guid}");

    demoApi.MapGet("/progress",
        async (
            Guid runId,
            DemoArtifactService artifacts,
            HttpContext context,
            CancellationToken cancellationToken) =>
        {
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
            DemoArtifactService artifacts,
            HttpContext context,
            CancellationToken cancellationToken) =>
        {
            context.Response.Headers.CacheControl = "no-store";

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
