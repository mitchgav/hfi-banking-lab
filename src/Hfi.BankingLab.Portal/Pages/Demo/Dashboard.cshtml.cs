
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Hfi.BankingLab.Portal.Pages.Demo;

/// <summary>
/// Visitor-facing dashboard for monitoring Selenium automation.
/// Execution artifacts are retrieved independently through the demo API.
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

    public IActionResult OnGet()
    {
        // The dashboard remains development-only until cloud
        // execution and public access controls are implemented.
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        return Page();
    }
}
