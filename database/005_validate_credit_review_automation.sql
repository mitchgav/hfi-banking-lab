USE HfiBankingLab;
GO

DECLARE @AsOfDate DATE = '2026-12-27';

WITH ReviewData AS (
    SELECT
        r.ReviewId,
        r.DueDate,
        r.Status,
        f.CreditLimit,
        f.OutstandingBalance,
        f.MaturityDate,
        f.MinimumDscr,
        s.StatementId,
        s.AnnualCashFlow,
        s.AnnualDebtService
    FROM dbo.CreditReviews r
    INNER JOIN dbo.CreditFacilities f
        ON r.FacilityId = f.FacilityId
    INNER JOIN dbo.Customers c
        ON f.CustomerId = c.CustomerId
    OUTER APPLY (
        SELECT TOP 1
            fs.StatementId,
            fs.AnnualCashFlow,
            fs.AnnualDebtService
        FROM dbo.FinancialStatements fs
        WHERE fs.CustomerId = f.CustomerId
        ORDER BY fs.FiscalYearEnd DESC
    ) s
    WHERE r.DueDate < @AsOfDate
      AND r.Status <> 'Completed'
      AND f.IsActive = 1
      AND c.IsActive = 1
)
SELECT
    COUNT(*) AS ReviewsProcessed,

    COUNT(*) AS ReviewOverdue,

    SUM(CASE
        WHEN AnnualDebtService > 0
         AND AnnualCashFlow <
             MinimumDscr * AnnualDebtService
        THEN 1 ELSE 0
    END) AS DscrCovenantBreach,

    SUM(CASE
        WHEN StatementId IS NULL
        THEN 1 ELSE 0
    END) AS MissingFinancialStatements,

    SUM(CASE
        WHEN StatementId IS NOT NULL
         AND (
             AnnualCashFlow IS NULL
             OR AnnualDebtService IS NULL
             OR AnnualDebtService <= 0
         )
        THEN 1 ELSE 0
    END) AS InvalidFinancialData,

    SUM(CASE
        WHEN OutstandingBalance > CreditLimit
        THEN 1 ELSE 0
    END) AS CreditLimitExceeded,

    SUM(CASE
        WHEN MaturityDate < @AsOfDate
        THEN 1 ELSE 0
    END) AS FacilityExpired

FROM ReviewData;