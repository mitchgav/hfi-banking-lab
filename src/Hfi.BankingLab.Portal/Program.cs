using Hfi.BankingLab.Portal.Data;
using Hfi.BankingLab.Portal.Services.Demo;

var builder = WebApplication.CreateBuilder(args);

// Register application services.
builder.Services.AddRazorPages();
builder.Services.AddScoped<CreditReviewRepository>();
builder.Services.AddSingleton<DemoRunStore>();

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

// REST API endpoints.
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

app.Run();
