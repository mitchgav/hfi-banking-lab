using Hfi.BankingLab.Portal.Services.Demo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Hfi.BankingLab.Portal.Pages.Demo;

/// <summary>
/// Handles requests for the simulated legacy credit review queue.
/// Retrieves and filters records within an isolated demo run.
/// </summary>
public class LegacyQueueModel : PageModel
{
    private readonly DemoRunStore _store;

    // Dependency injection provides the shared singleton store.
    public LegacyQueueModel(DemoRunStore store)
    {
        _store = store;
    }

    // Page state exposed to the Razor view.
    public Guid RunId { get; private set; }

    public IReadOnlyList<DemoCreditReview> Reviews
        { get; private set; } = Array.Empty<DemoCreditReview>();

    // Bind the status filter from the URL query string.
    [BindProperty(SupportsGet = true)]
    public string Status { get; set; } = "";

    /// <summary>
    /// Loads the requested demonstration queue and applies
    /// the selected processing status filter.
    /// </summary>
    public IActionResult OnGet(Guid runId)
    {
        // Reject requests for nonexistent demonstration runs.
        if (!_store.Exists(runId))
        {
            return NotFound();
        }

        RunId = runId;

        var reviews = _store.GetReviews(runId);

        // Apply the filter selected through the legacy interface.
        // An empty or unrecognized filter returns all records.
        Reviews = Status switch
        {
            "Pending" => reviews
                .Where(r => r.Status == "Pending")
                .ToList(),

            "Submitted" => reviews
                .Where(r => r.Status == "Submitted")
                .ToList(),

            _ => reviews
        };

        return Page();
    }
}
