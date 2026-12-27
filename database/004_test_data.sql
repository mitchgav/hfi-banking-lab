USE HfiBankingLab;
GO

SET NOCOUNT ON;

IF (SELECT COUNT(*) FROM dbo.Customers) <> 250
    THROW 50001, 'Customer count validation failed.', 1;

IF (SELECT COUNT(*) FROM dbo.CreditFacilities) <> 375
    THROW 50002, 'Facility count validation failed.', 1;

IF (SELECT COUNT(*) FROM dbo.FinancialStatements) <> 450
    THROW 50003, 'Financial statement count validation failed.', 1;

IF (SELECT COUNT(*) FROM dbo.CreditReviews) <> 375
    THROW 50004, 'Credit review count validation failed.', 1;

IF (
    SELECT COUNT(*)
    FROM dbo.CreditFacilities
    WHERE OutstandingBalance > CreditLimit
) <> 16
    THROW 50005, 'Overlimit scenario validation failed.', 1;

PRINT 'PASS: All database assertions succeeded.';