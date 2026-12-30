
using Hfi.BankingLab.Portal.Data;
using Hfi.BankingLab.Portal.Services.Demo;

var builder = WebApplication.CreateBuilder(args);

// Register application services.
builder.Services.AddRazorPages();
builder.Services.AddScoped<CreditReviewRepository>();
builder.Services.AddSingleton<DemoRunStore>();

// Local artifact storage is enabled only during development.
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<DemoArtifactService>();
}

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthorization();

app.MapStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

// Credit review REST API endpoints.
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

// Demonstration artifact endpoints.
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
