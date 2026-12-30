namespace Hfi.BankingLab.Portal.Services.Demo;

/// <summary>
/// Represents a synthetic commercial credit review.
/// Immutable snapshots allow the store to replace records atomically
/// without exposing partially updated data to concurrent requests.
/// </summary>
public sealed record DemoCreditReview
{
    // Record identification
    public int ReviewId { get; init; }
    public string CustomerNumber { get; init; } = "";
    public string CompanyName { get; init; } = "";
    public string FacilityNumber { get; init; } = "";

    // Credit facility information
    public decimal CreditLimit { get; init; }
    public decimal OutstandingBalance { get; init; }

    // Simulated minimum debt service coverage ratio.
    public decimal MinimumDscr { get; init; } = 1.25m;

    // Facility maturity and review deadlines
    public DateTime MaturityDate { get; init; }
    public DateTime DueDate { get; init; }

    // Financial documentation
    // Nullable amounts distinguish missing data from zero values.
    public bool HasFinancialStatements { get; init; } = true;
    public decimal? AnnualCashFlow { get; init; }
    public decimal? AnnualDebtService { get; init; }

    // Automation results
    // Submission represents recorded findings, not credit approval.
    public string Status { get; init; } = "Pending";
    public string? Recommendation { get; init; }
    public string? ReviewNotes { get; init; }

    // Audit timestamp and idempotency marker.
    public DateTimeOffset? SubmittedAt { get; init; }
}
