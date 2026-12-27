USE HfiBankingLab;
GO

-- Validate record counts

SELECT 'Customers' AS TableName, COUNT(*) AS Records
FROM dbo.Customers
UNION ALL
SELECT 'Credit Facilities', COUNT(*)
FROM dbo.CreditFacilities
UNION ALL
SELECT 'Financial Statements', COUNT(*)
FROM dbo.FinancialStatements
UNION ALL
SELECT 'Credit Reviews', COUNT(*)
FROM dbo.CreditReviews;

-- Validate industry distribution

SELECT Industry, COUNT(*) AS CustomerCount
FROM dbo.Customers
GROUP BY Industry
ORDER BY CustomerCount DESC;

-- Portfolio financial summary

SELECT
    COUNT(*) AS TotalFacilities,
    SUM(CreditLimit) AS TotalAuthorizedCredit,
    SUM(OutstandingBalance) AS TotalOutstanding,
    SUM(CreditLimit - OutstandingBalance) AS NetUnusedCredit,
    CAST(
        SUM(OutstandingBalance) * 100.0 /
        NULLIF(SUM(CreditLimit), 0)
        AS DECIMAL(10,2)
    ) AS UtilizationPercent
FROM dbo.CreditFacilities
WHERE IsActive = 1;

-- Validate business exception scenarios

DECLARE @AsOfDate DATE = '2026-12-27';

SELECT 'Overlimit facilities' AS ExceptionType,
       COUNT(*) AS Total
FROM dbo.CreditFacilities
WHERE OutstandingBalance > CreditLimit

UNION ALL

SELECT 'Expired facilities', COUNT(*)
FROM dbo.CreditFacilities
WHERE MaturityDate < @AsOfDate

UNION ALL

SELECT 'Customers missing financials', COUNT(*)
FROM dbo.Customers c
WHERE NOT EXISTS (
    SELECT 1
    FROM dbo.FinancialStatements s
    WHERE s.CustomerId = c.CustomerId
)

UNION ALL

SELECT 'Overdue credit reviews', COUNT(*)
FROM dbo.CreditReviews
WHERE DueDate < @AsOfDate
  AND Status <> 'Completed'

UNION ALL

SELECT 'Invalid or incomplete financials', COUNT(*)
FROM dbo.FinancialStatements
WHERE AnnualDebtService <= 0
   OR AnnualDebtService IS NULL
   OR AnnualCashFlow IS NULL;