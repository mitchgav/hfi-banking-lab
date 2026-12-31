using System.Collections.Concurrent;

namespace Hfi.BankingLab.Portal.Services.Demo;

/// <summary>
/// Possible outcomes of a credit review submission.
/// Distinguishes successful retries from conflicting submissions
/// and invalid requests.
/// </summary>
public enum DemoSubmissionResult
{
    Saved,
    AlreadySubmitted,
    NotFound,
    InvalidSubmission,
    Conflict
}

/// <summary>
/// Thread-safe, in-memory storage for isolated demonstration runs.
/// Each run receives an independent dataset and supports
/// idempotent credit review submissions.
/// </summary>
/// <remarks>
/// Data is not persisted across application restarts.
/// This implementation is intended for single-instance execution.
/// </remarks>
public sealed class DemoRunStore
{
    // Outer dictionary: demonstration run ID -> review collection.
    // Inner dictionary: credit review ID -> credit review snapshot.
    private readonly ConcurrentDictionary<
        Guid, ConcurrentDictionary<int, DemoCreditReview>> _runs = new();


    // ========================================================
    // Run lifecycle
    // ========================================================

    /// <summary>
    /// Initializes an independent run with fresh synthetic data.
    /// </summary>
    public Guid CreateRun(Guid? requestedRunId = null)
    {
        // The cloud worker receives its run ID from the orchestrator.
        // Local interactive runs continue to generate a fresh ID.
        var runId = requestedRunId ?? Guid.NewGuid();
        if (runId == Guid.Empty)
        {
            throw new ArgumentException("A nonempty run ID is required.",
                nameof(requestedRunId));
        }

        var reviews = new ConcurrentDictionary<int, DemoCreditReview>(
            DemoSeedData.Create()
                .ToDictionary(review => review.ReviewId));

        if (!_runs.TryAdd(runId, reviews))
        {
            throw new InvalidOperationException(
                "Unable to create demonstration run.");
        }

        return runId;
    }

    public bool Exists(Guid runId)
    {
        return _runs.ContainsKey(runId);
    }

    public bool RemoveRun(Guid runId)
    {
        return _runs.TryRemove(runId, out _);
    }


    // ========================================================
    // Data retrieval
    // ========================================================

    /// <summary>
    /// Returns the current review snapshots in a consistent order.
    /// </summary>
    public IReadOnlyList<DemoCreditReview> GetReviews(Guid runId)
    {
        if (!_runs.TryGetValue(runId, out var reviews))
        {
            return Array.Empty<DemoCreditReview>();
        }

        return reviews.Values
            .OrderBy(review => review.ReviewId)
            .ToList();
    }

    public DemoCreditReview? GetReview(Guid runId, int reviewId)
    {
        if (!_runs.TryGetValue(runId, out var reviews))
        {
            return null;
        }

        return reviews.TryGetValue(reviewId, out var review)
            ? review
            : null;
    }


    // ========================================================
    // Submission and duplicate prevention
    // ========================================================

    /// <summary>
    /// Validates and atomically saves automation findings.
    /// Identical retries are accepted without modifying the record;
    /// conflicting submissions preserve the original findings.
    /// </summary>
    public DemoSubmissionResult SubmitReview(
        Guid runId,
        int reviewId,
        string recommendation,
        string notes)
    {
        // Validate submitted values independently of the UI.
        if (recommendation is not ("RoutineReview" or "ManualReview"))
        {
            return DemoSubmissionResult.InvalidSubmission;
        }

        if (string.IsNullOrWhiteSpace(notes) || notes.Length > 4000)
        {
            return DemoSubmissionResult.InvalidSubmission;
        }

        notes = notes.Trim();

        if (!_runs.TryGetValue(runId, out var reviews))
        {
            return DemoSubmissionResult.NotFound;
        }

        // Optimistic concurrency: retry if another request changes
        // the record between retrieval and attempted replacement.
        while (true)
        {
            if (!reviews.TryGetValue(reviewId, out var current))
            {
                return DemoSubmissionResult.NotFound;
            }

            // Idempotency: identical retries must not create
            // duplicate submissions or alter the audit timestamp.
            if (current.SubmittedAt.HasValue)
            {
                return current.Recommendation == recommendation
                    && current.ReviewNotes == notes
                    ? DemoSubmissionResult.AlreadySubmitted
                    : DemoSubmissionResult.Conflict;
            }

            // Create a new immutable snapshot rather than
            // modifying a record that other requests may be reading.
            var updated = current with
            {
                Status = "Submitted",
                Recommendation = recommendation,
                ReviewNotes = notes,
                SubmittedAt = DateTimeOffset.UtcNow
            };

            // Replace only if the stored value still matches
            // the snapshot originally retrieved.
            if (reviews.TryUpdate(reviewId, updated, current))
            {
                return DemoSubmissionResult.Saved;
            }
        }
    }
}
