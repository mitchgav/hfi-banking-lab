USE HfiBankingLab;
GO

CREATE OR ALTER VIEW dbo.vw_OpenReviewExceptions
AS
SELECT
    e.ExceptionId,
    r.ReviewId,
    c.CustomerNumber,
    c.CompanyName,
    c.Industry,
    c.RelationshipManager,
    f.FacilityNumber,
    f.FacilityType,
    f.CreditLimit,
    f.OutstandingBalance,
    r.DueDate AS ReviewDueDate,
    e.ExceptionType,
    e.Description,
    e.DetectedAt,
    e.RunId
FROM dbo.ReviewExceptions e
INNER JOIN dbo.CreditReviews r
    ON e.ReviewId = r.ReviewId
INNER JOIN dbo.CreditFacilities f
    ON r.FacilityId = f.FacilityId
INNER JOIN dbo.Customers c
    ON f.CustomerId = c.CustomerId
WHERE e.ResolvedAt IS NULL;
GO

CREATE OR ALTER VIEW dbo.vw_ExceptionSummary
AS
SELECT
    ExceptionType,
    COUNT(*) AS ExceptionCount
FROM dbo.vw_OpenReviewExceptions
GROUP BY ExceptionType;
GO

CREATE OR ALTER VIEW dbo.vw_AutomationRunHistory
AS
SELECT
    RunId,
    AutomationName,
    StartedAt,
    CompletedAt,
    Status,
    RecordsProcessed,
    CAST(
        DATEDIFF_BIG(
            MILLISECOND, StartedAt, CompletedAt
        ) / 1000.0 AS DECIMAL(18, 2)
    ) AS DurationSeconds,
    ErrorMessage
FROM dbo.AutomationRuns;
GO