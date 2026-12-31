using Hfi.BankingLab.Portal.Services.Demo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Hfi.BankingLab.Portal.Pages.Demo;

/// <summary>
/// Displays an individual credit review and accepts automation
/// findings through the simulated legacy application's form.
/// </summary>
public class LegacyReviewModel : PageModel
{
    private readonly DemoRunStore _store;

    public LegacyReviewModel(DemoRunStore store)
    {
        _store = store;
    }

    // Page state exposed to the Razor view.
    public Guid RunId { get; private set; }

    public DemoCreditReview Review { get; private set; } = null!;

    // Form inputs populated through model binding.
    [BindProperty]
    public string Recommendation { get; set; } = "";

    [BindProperty]
    public string Notes { get; set; } = "";

    // Submission feedback exposed to the UI and Selenium.
    public string SubmissionMessage { get; private set; } = "";

    public bool SubmissionSucceeded { get; private set; }


    // ========================================================
    // GET: Retrieve and display a credit review
    // ========================================================

    public IActionResult OnGet(Guid runId, int reviewId)
    {
        if (!LoadReview(runId, reviewId))
        {
            return NotFound();
        }

        Recommendation = Review.Recommendation ?? "";
        Notes = Review.ReviewNotes ?? "";

        return Page();
    }


    // ========================================================
    // POST: Validate and save automation findings
    // ========================================================

    public IActionResult OnPost(Guid runId, int reviewId)
    {
        if (!LoadReview(runId, reviewId))
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            SubmissionMessage = "Invalid form submission.";
            return Page();
        }

        // Centralize validation, concurrency control and
        // duplicate prevention within the data store.
        var result = _store.SubmitReview(
            runId,
            reviewId,
            Recommendation,
            Notes);

        SubmissionSucceeded = result is
            DemoSubmissionResult.Saved or
            DemoSubmissionResult.AlreadySubmitted;

        SubmissionMessage = result switch
        {
            DemoSubmissionResult.Saved =>
                "Credit review findings saved successfully.",

            DemoSubmissionResult.AlreadySubmitted =>
                "Identical submission already recorded.",

            DemoSubmissionResult.Conflict =>
                "Conflicting submission rejected. Original findings preserved.",

            DemoSubmissionResult.InvalidSubmission =>
                "Invalid recommendation or review notes.",

            _ => "Credit review could not be located."
        };

        // Reload the authoritative record after submission.
        if (!LoadReview(runId, reviewId))
        {
            return NotFound();
        }

        // Display stored findings rather than attempted changes
        // when a submission has already been recorded.
        if (Review.SubmittedAt.HasValue)
        {
            ModelState.Clear();

            Recommendation = Review.Recommendation ?? "";
            Notes = Review.ReviewNotes ?? "";
        }

        return Page();
    }


    // ========================================================
    // Shared data retrieval
    // ========================================================

    private bool LoadReview(Guid runId, int reviewId)
    {
        var review = _store.GetReview(runId, reviewId);

        if (review is null)
        {
            return false;
        }

        RunId = runId;
        Review = review;

        return true;
    }
}
