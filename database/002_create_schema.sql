USE HfiBankingLab;
GO

CREATE TABLE dbo.Customers (
    CustomerId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerNumber VARCHAR(20) NOT NULL UNIQUE,
    CompanyName NVARCHAR(200) NOT NULL,
    Industry NVARCHAR(100) NOT NULL,
    RelationshipManager NVARCHAR(100) NOT NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.CreditFacilities (
    FacilityId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId INT NOT NULL
        REFERENCES dbo.Customers(CustomerId),
    FacilityNumber VARCHAR(20) NOT NULL UNIQUE,
    FacilityType VARCHAR(30) NOT NULL,
    CreditLimit DECIMAL(18,2) NOT NULL
        CHECK (CreditLimit > 0),
    OutstandingBalance DECIMAL(18,2) NOT NULL
        CHECK (OutstandingBalance >= 0),
    MinimumDscr DECIMAL(8,4) NOT NULL DEFAULT 1.25
        CHECK (MinimumDscr > 0),
    MaturityDate DATE NOT NULL,
    IsActive BIT NOT NULL DEFAULT 1
);

CREATE TABLE dbo.FinancialStatements (
    StatementId INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId INT NOT NULL
        REFERENCES dbo.Customers(CustomerId),
    FiscalYearEnd DATE NOT NULL,
    ReceivedDate DATE NOT NULL,
    AnnualCashFlow DECIMAL(18,2) NULL,
    AnnualDebtService DECIMAL(18,2) NULL,

    CONSTRAINT UQ_FinancialStatement
        UNIQUE (CustomerId, FiscalYearEnd)
);

CREATE TABLE dbo.CreditReviews (
    ReviewId INT IDENTITY(1,1) PRIMARY KEY,
    FacilityId INT NOT NULL
        REFERENCES dbo.CreditFacilities(FacilityId),
    DueDate DATE NOT NULL,
    CompletedDate DATE NULL,
    Status VARCHAR(20) NOT NULL DEFAULT 'Pending'
        CHECK (Status IN (
            'Pending',
            'InProgress',
            'Completed',
            'ManualReview'
        )),

    CONSTRAINT UQ_CreditReview
        UNIQUE (FacilityId, DueDate)
);

CREATE TABLE dbo.AutomationRuns (
    RunId BIGINT IDENTITY(1,1) PRIMARY KEY,
    AutomationName VARCHAR(100) NOT NULL,
    StartedAt DATETIME2 NOT NULL
        DEFAULT SYSUTCDATETIME(),
    CompletedAt DATETIME2 NULL,
    Status VARCHAR(20) NOT NULL DEFAULT 'Running'
        CHECK (Status IN (
            'Running',
            'Succeeded',
            'Failed'
        )),
    RecordsProcessed INT NOT NULL DEFAULT 0,
    ErrorMessage NVARCHAR(MAX) NULL
);

CREATE TABLE dbo.ReviewExceptions (
    ExceptionId BIGINT IDENTITY(1,1) PRIMARY KEY,
    ReviewId INT NOT NULL
        REFERENCES dbo.CreditReviews(ReviewId),
    RunId BIGINT NOT NULL
        REFERENCES dbo.AutomationRuns(RunId),
    ExceptionType VARCHAR(50) NOT NULL,
    Description NVARCHAR(1000) NOT NULL,
    DetectedAt DATETIME2 NOT NULL
        DEFAULT SYSUTCDATETIME(),
    ResolvedAt DATETIME2 NULL
);

CREATE UNIQUE INDEX UX_OpenReviewException
ON dbo.ReviewExceptions (ReviewId, ExceptionType)
WHERE ResolvedAt IS NULL;

CREATE INDEX IX_CreditReviews_DueDate_Status
ON dbo.CreditReviews (DueDate, Status);

CREATE INDEX IX_CreditFacilities_CustomerId
ON dbo.CreditFacilities (CustomerId);
GO