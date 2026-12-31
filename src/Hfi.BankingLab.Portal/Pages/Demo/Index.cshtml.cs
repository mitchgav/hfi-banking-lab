using Hfi.BankingLab.Portal.Services.Demo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Hfi.BankingLab.Portal.Pages.Demo;

/// <summary>
/// Entry point for the interactive automation demonstration.
/// Initializes an isolated dataset for each demonstration run.
/// </summary>
public class IndexModel : PageModel
{
    private readonly DemoRunStore _store;

    public IndexModel(DemoRunStore store)
    {
        _store = store;
    }

    // Display the demonstration landing page.
    public void OnGet()
    {
    }

    /// <summary>
    /// Creates a fresh demonstration run and redirects the
    /// browser to its corresponding legacy work queue.
    /// </summary>
    public IActionResult OnPostStart()
    {
        var runId = _store.CreateRun();

        return RedirectToPage(
            "/Demo/LegacyQueue",
            new { runId });
    }
}
