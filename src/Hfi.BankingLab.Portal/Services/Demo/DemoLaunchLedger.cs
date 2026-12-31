using System.Globalization;

namespace Hfi.BankingLab.Portal.Services.Demo;

/// <summary>
/// Persistent UTC-calendar launch allowance and exclusive reservation.
/// Every reserved attempt consumes allowance, even if the launch fails.
/// Storage ETags protect the ledger from concurrent updates.
/// </summary>
public sealed record DemoLaunchLedger(
    string Day = "",
    string Month = "",
    int DailyStarts = 0,
    int MonthlyStarts = 0,
    Guid? ActiveRunId = null,
    string? ActiveExecutionName = null)
{
    public const int DailyLimit = 20;
    public const int MonthlyLimit = 300;

    public string? GetLimitMessage(DateTimeOffset now)
    {
        // Corruption must never silently reset cost controls.
        if (DailyStarts < 0 || MonthlyStarts < 0)
            throw new InvalidOperationException("Invalid stored launch counts.");

        var utc = now.UtcDateTime;
        if (Month == utc.ToString("yyyy-MM", CultureInfo.InvariantCulture)
            && MonthlyStarts >= MonthlyLimit)
            return "The monthly demonstration allowance has been reached.";
        if (Day == utc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            && DailyStarts >= DailyLimit)
            return "The daily demonstration allowance has been reached.";
        return null;
    }

    public DemoLaunchLedger? TryReserve(Guid runId, DateTimeOffset now,
        bool previousExecutionEnded)
    {
        if (runId == Guid.Empty || GetLimitMessage(now) is not null
            || (ActiveRunId.HasValue && !previousExecutionEnded))
            return null;

        var utc = now.UtcDateTime;
        var day = utc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var month = utc.ToString("yyyy-MM", CultureInfo.InvariantCulture);

        return new DemoLaunchLedger(day, month,
            (Day == day ? DailyStarts : 0) + 1,
            (Month == month ? MonthlyStarts : 0) + 1,
            runId);
    }
}
