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
        return _environment.IsDevelopment() ? Page() : NotFound();
    }

    public IActionResult OnPostLaunch()
    {
        // Resolve the development-only service after checking the environment.
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var execution = HttpContext.RequestServices
            .GetRequiredService<DemoExecutionService>();

        var result = execution.TryStart();

        if (!result.Accepted)
        {
            LaunchMessage = result.Message;
            return RedirectToPage("/Demo/Dashboard", new { runId = RunId });
        }

        return RedirectToPage("/Demo/Dashboard", new { runId = result.RunId });
    }
}
