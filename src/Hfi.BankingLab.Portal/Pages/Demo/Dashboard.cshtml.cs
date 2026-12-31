using Hfi.BankingLab.Portal.Services.Demo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Hfi.BankingLab.Portal.Pages.Demo;

/// <summary>
/// Launches and monitors isolated Selenium demonstration runs.
/// </summary>
public sealed class DashboardModel : PageModel
{
    private readonly IWebHostEnvironment _environment;

    public DashboardModel(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    [BindProperty(SupportsGet = true)]
    public Guid? RunId { get; set; }

    [TempData]
    public string? LaunchMessage { get; set; }

    public IActionResult OnGet()
    {
        if (_environment.IsDevelopment()) return Page();

        var access = HttpContext.RequestServices.GetService<DemoCloudAccess>();
        if (access is null) return NotFound();

        // Cached pages must never expose an old visitor's run identifier.
        Response.Headers.CacheControl = "no-store";
        if (RunId.HasValue && !access.Allows(HttpContext, RunId.Value))
            return RedirectToPage("/Demo/Dashboard");
        return Page();
    }

    public async Task<IActionResult> OnPostLaunchAsync()
    {
        DemoLaunchResult result;
        if (_environment.IsDevelopment())
        {
            var execution = HttpContext.RequestServices
                .GetRequiredService<DemoExecutionService>();
            result = execution.TryStart();
        }
        else
        {
            var cloud = HttpContext.RequestServices.GetService<DemoCloudExecutionService>();
            var access = HttpContext.RequestServices.GetService<DemoCloudAccess>();
            if (cloud is null || access is null) return NotFound();

            result = await cloud.TryStartAsync();
            if (result.Accepted && result.RunId.HasValue)
                access.Grant(HttpContext, result.RunId.Value);
        }

        if (!result.Accepted)
        {
            LaunchMessage = result.Message;
            return RedirectToPage("/Demo/Dashboard", new { runId = RunId });
        }

        return RedirectToPage("/Demo/Dashboard", new { runId = result.RunId });
    }
}
