namespace Hfi.BankingLab.Portal.Services.Demo;

/// <summary>
/// Generates deterministic, synthetic commercial credit reviews
/// covering representative business exception scenarios.
/// </summary>
public static class DemoSeedData
{
    // Fixed simulation date ensures reproducible evaluation
    // results regardless of when the demonstration is executed.
    public static readonly DateTime AsOfDate = new(2026, 12, 27);

    /// <summary>
    /// Creates a fresh dataset for an independent demonstration run.
    /// All customer and financial information is fictional.
    /// </summary>
    public static IReadOnlyList<DemoCreditReview> Create()
    {
        return new List<DemoCreditReview>
        {
            // Scenario 1: Routine review with healthy financials.
            new()
            {
                ReviewId = 1001,
                CustomerNumber = "DEMO-001",
                CompanyName = "Northstar Manufacturing",
                FacilityNumber = "FAC-001",
                CreditLimit = 500000m,
                OutstandingBalance = 320000m,
                AnnualCashFlow = 180000m,
                AnnualDebtService = 100000m,
                DueDate = AsOfDate.AddDays(-5),
                MaturityDate = AsOfDate.AddMonths(12)
            },

            // Scenario 2: Outstanding balance exceeds credit limit.
            new()
            {
                ReviewId = 1002,
                CustomerNumber = "DEMO-002",
                CompanyName = "Harbour Logistics",
                FacilityNumber = "FAC-002",
                CreditLimit = 750000m,
                OutstandingBalance = 810000m,
                AnnualCashFlow = 250000m,
                AnnualDebtService = 150000m,
                DueDate = AsOfDate.AddDays(-12),
                MaturityDate = AsOfDate.AddMonths(8)
            },

            // Scenario 3: Debt service coverage below policy threshold.
            new()
            {
                ReviewId = 1003,
                CustomerNumber = "DEMO-003",
                CompanyName = "Summit Construction",
                FacilityNumber = "FAC-003",
                CreditLimit = 1000000m,
                OutstandingBalance = 680000m,
                AnnualCashFlow = 110000m,
                AnnualDebtService = 150000m,
                DueDate = AsOfDate.AddDays(-8),
                MaturityDate = AsOfDate.AddMonths(6)
            },

            // Scenario 4: Required financial documentation is missing.
            new()
            {
                ReviewId = 1004,
                CustomerNumber = "DEMO-004",
                CompanyName = "Evergreen Distribution",
                FacilityNumber = "FAC-004",
                CreditLimit = 350000m,
                OutstandingBalance = 210000m,
                HasFinancialStatements = false,
                AnnualCashFlow = null,
                AnnualDebtService = null,
                DueDate = AsOfDate.AddDays(-20),
                MaturityDate = AsOfDate.AddMonths(10)
            },

            // Scenario 5: Credit facility has passed its maturity date.
            new()
            {
                ReviewId = 1005,
                CustomerNumber = "DEMO-005",
                CompanyName = "Meridian Industrial",
                FacilityNumber = "FAC-005",
                CreditLimit = 900000m,
                OutstandingBalance = 540000m,
                AnnualCashFlow = 300000m,
                AnnualDebtService = 180000m,
                DueDate = AsOfDate.AddDays(-15),
                MaturityDate = AsOfDate.AddDays(-30)
            }
        };
    }
}
