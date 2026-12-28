# HFI Banking Lab

### Commercial Banking Automation & Systems Integration

An enterprise-style automation demonstration developed by **Here For IT Solutions Inc.**

HFI Banking Lab simulates a commercial lending environment in which credit facilities, financial statements and periodic credit reviews are monitored through automated business rules, exception detection and operational reporting.

The project demonstrates legacy browser automation, REST API modernization, relational database design, transactional persistence, Excel integration and professional software development workflows.

All customer and financial information is synthetic. This project is independent and is not affiliated with any financial institution.

## Live Demonstration

- **[Launch the live Azure application](https://hfi-banking-lab.azurewebsites.net)**
- [Commercial Banking case study](https://hereforit.ca/labs/commercial-banking)
- [Live credit review queue](https://hfi-banking-lab.azurewebsites.net/CreditReviews)
- [Live REST API — overdue review identifiers](https://hfi-banking-lab.azurewebsites.net/api/credit-reviews)
- [Successful CI/CD workflow run](https://github.com/mitchgav/hfi-banking-lab/actions/runs/52388287006)

The public portal and REST API are read-only demonstrations backed by Azure SQL Database. The Selenium and REST automation executables and Excel workbook are currently run locally. The cloud database contains a migrated snapshot of the synthetic dataset and validated automation results.

The free hosting tier and serverless database may introduce startup delays after inactivity. Availability is subject to free-tier resource limits.

## Project Highlights

| Metric | Result |
|---|---:|
| Synthetic commercial customers | 250 |
| Credit facilities | 375 |
| Financial statements | 450 |
| Credit reviews | 375 |
| Total authorized credit | $1.89 billion |
| Overdue credit reviews processed | 106 |
| Exceptions detected | 152 |
| Automated unit tests passed | 13/13 |
| Duplicate exceptions inserted during repeat runs | 0 |
| REST API execution time | 0.86 seconds |
| Selenium execution time | 17.68 seconds |
| Observed end-to-end speed improvement | 20.6x |

Performance measurements represent individual executions in a local development environment, not a controlled production benchmark.

## Technology Stack

| Technology | Application |
|---|---|
| VB.NET | Automation engine and business rule evaluation |
| C# | ASP.NET Core portal and REST API |
| ASP.NET Core / Razor Pages | Commercial banking web application |
| .NET 10 | Application runtime |
| Selenium WebDriver | Browser-based process automation |
| HttpClient | REST API integration |
| SQL Server 2025 | Relational database and reporting infrastructure |
| T-SQL | Schema, queries, views and validation |
| Python | Synthetic enterprise data generation |
| Faker | Reproducible customer and financial datasets |
| pyodbc | Python database connectivity |
| VBA | Excel reporting automation |
| ADO / ODBC | Excel-to-SQL Server integration |
| MSTest | Automated unit testing |
| PowerShell | Development workflow automation |
| Git / GitHub | Source control and collaboration |
| GitHub Actions | Continuous integration and deployment |
| Azure App Service | Linux-hosted ASP.NET Core application |
| Azure SQL Database | Cloud relational database |
| Microsoft Entra ID | Managed identity and federated authentication |
| OpenID Connect (OIDC) | Passwordless GitHub Actions authentication to Azure |
| GitHub Projects | Feature and issue management |

## System Architecture

### Local integration architecture

```mermaid
flowchart TD
    PY["Python Synthetic Data Generator"]
    DB[("SQL Server")]
    REPO["Shared Data Repository"]
    UI["ASP.NET Core Banking Portal"]
    API["REST API"]
    SEL["VB.NET Selenium Client"]
    HTTP["VB.NET HTTP Client"]
    ENG["VB.NET Automation Engine"]
    RULES["Credit Review Business Rules"]
    PERSIST["Transactional Persistence"]
    VIEWS["SQL Reporting Views"]
    EXCEL["Excel VBA Reporting"]

    PY --> DB
    DB --> REPO
    REPO --> UI
    REPO --> API
    UI --> SEL
    API --> HTTP
    SEL --> ENG
    HTTP --> ENG
    ENG --> RULES
    RULES --> PERSIST
    PERSIST --> DB
    DB --> VIEWS
    VIEWS --> EXCEL
```

The architecture separates data access, presentation, integration, business logic, persistence and reporting.

Both automation clients implement a shared interface, allowing the underlying integration method to change without rewriting the business rules or persistence logic.

### Cloud deployment architecture

```mermaid
flowchart TD
    DEV["Developer workstation"] --> GH["GitHub repository / main"]
    GH --> CI["GitHub Actions: build and test"]
    CI --> CD["Publish Linux package and deploy"]
    CD -->|OIDC federation| ENTRA["Microsoft Entra ID"]
    CD -->|Authorized deployment| APP["Azure App Service / ASP.NET Core"]
    VISITOR["Public demo visitor"] -->|HTTPS| APP
    APP -->|Managed identity / encrypted SQL connection| SQL[("Azure SQL Database")]
    CD -->|REST API smoke test| APP
    PORTFOLIO["HFI website / Netlify"] -->|Live demo link| APP
```

The cloud deployment is separate from the local automation environment. The public application does not execute automation jobs or modify credit review data.

## Business Scenario

Commercial lending portfolios require periodic monitoring to identify financial, operational and credit-related risks.

The simulated automation:

1. Retrieves overdue credit reviews.
2. Identifies the associated customer and credit facility.
3. Retrieves the most recent available financial statement.
4. Evaluates the applicable business rules.
5. Generates operational exceptions.
6. Persists exceptions transactionally.
7. Records execution results in an audit table.
8. Makes the results available through Excel reporting.

The system identifies exceptions for human review rather than making automated lending decisions.

## Business Rules

| Exception | Detection Logic |
|---|---|
| ReviewOverdue | Review due date has passed and review is not completed |
| CreditLimitExceeded | Outstanding balance exceeds authorized credit limit |
| FacilityExpired | Credit facility maturity date has passed |
| MissingFinancialStatements | No financial statements are available |
| InvalidFinancialData | Required financial values are missing or debt service is non-positive |
| DscrCovenantBreach | Calculated debt service coverage ratio falls below the facility threshold |

### Debt Service Coverage Ratio

DSCR is calculated as:

```text
DSCR = Annual Cash Flow / Annual Debt Service
```

For example:

```text
Annual Cash Flow:     $1,200,000
Annual Debt Service:    $800,000

DSCR = 1.50
```

If the required minimum DSCR is 1.25, this example satisfies the covenant.

The automation evaluates the unrounded calculated ratio against the applicable threshold. Invalid or incomplete financial information is flagged rather than silently substituted with older financial data.

## Database Design

```mermaid
erDiagram
    Customers ||--o{ CreditFacilities : holds
    Customers ||--o{ FinancialStatements : submits
    CreditFacilities ||--o{ CreditReviews : requires
    CreditReviews ||--o{ ReviewExceptions : generates
    AutomationRuns ||--o{ ReviewExceptions : detects
```

### Core Tables

| Table | Purpose |
|---|---|
| Customers | Commercial customer master data |
| CreditFacilities | Lending facilities, limits, balances and covenants |
| FinancialStatements | Customer financial reporting history |
| CreditReviews | Periodic credit review requirements |
| AutomationRuns | Execution audit history |
| ReviewExceptions | Detected operational exceptions |

The schema incorporates primary keys, foreign keys, unique constraints, check constraints, indexes and appropriate financial data types.

### Reporting Views

- `dbo.vw_OpenReviewExceptions`
- `dbo.vw_ExceptionSummary`
- `dbo.vw_AutomationRunHistory`

These views provide a reusable reporting layer that can be consumed by Excel or extended to support additional analytics and reporting platforms.

## Commercial Banking Portal

The ASP.NET Core Razor Pages application simulates an internal commercial banking operations portal.

Features include:

- Portfolio-level dashboard.
- Customer and credit facility information.
- Searchable credit review work queue.
- Review status filtering.
- Individual credit review details.
- Financial statement history.
- Missing financial information indicators.

The portal uses SQL Server locally and Azure SQL Database in the hosted environment.

## Browser Automation

The VB.NET automation uses Selenium WebDriver to navigate the simulated banking portal and extract credit review information.

This represents an integration approach applicable to legacy enterprise applications where direct API access may not be available.

The automation retrieves the required information through the browser, converts it into structured objects and passes those objects to the shared business rule evaluator.

## REST API Modernization

The portal also exposes REST endpoints backed by the shared data repository.

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/api/credit-reviews` | Retrieve overdue review identifiers |
| GET | `/api/credit-reviews/{id}` | Retrieve individual credit review information |

The VB.NET HTTP client retrieves JSON responses and deserializes them into the same domain model used by the Selenium client.

```mermaid
flowchart LR
    SEL["PortalClient"]
    API["ApiClient"]
    INT["ICreditReviewSource"]
    ENG["Automation Engine"]
    EVAL["CreditReviewEvaluator"]
    DB["AutomationRepository"]

    SEL --> INT
    API --> INT
    INT --> ENG
    ENG --> EVAL
    EVAL --> DB
```

The interchangeable integration clients demonstrate incremental modernization without replacing the existing business logic.

### Observed Performance

| Integration Method | Reviews Processed | Exceptions Detected | Execution Time |
|---|---:|---:|---:|
| Selenium | 106 | 152 | 17.68s |
| REST API | 106 | 152 | 0.86s |

The REST API eliminated browser navigation overhead and reduced observed end-to-end execution time by approximately 95%.

Both methods produced matching aggregate exception counts during validation.

## Idempotency and Data Integrity

Repeated automation execution must not create duplicate unresolved exceptions.

The project implements:

- Conditional exception insertion.
- Transactional batch persistence.
- SQL Server locking hints during duplicate checks.
- A unique filtered index on unresolved exceptions.
- Database-enforced referential integrity.

The initial Selenium execution inserted 152 exceptions. Subsequent Selenium and REST API executions detected the same exceptions without inserting duplicates.

The unique filtered index provides an additional database-level safeguard against duplicate open exceptions.

Resolved exceptions can be detected again if the underlying condition recurs, although an exception resolution workflow is not implemented in the current demonstration.

## Execution Audit Logging

Each automation execution records:

- Automation name and integration method.
- Execution start time.
- Execution completion time.
- Execution status.
- Number of successfully processed records.
- Error information when applicable.

The audit history supports operational monitoring, troubleshooting and performance analysis.

## Excel VBA Reporting

The macro-enabled Excel workbook provides a familiar operational reporting interface.

Workbook features include:

- Credit review exception dashboard.
- Summary metrics.
- Exception breakdown.
- Filterable exception detail table.
- Automation execution history.
- Execution duration reporting.
- One-click SQL Server refresh.
- Error handling and connection cleanup.

The workbook connects directly to SQL Server using late-bound ADO, ODBC Driver 18 and Windows Authentication.

Reporting queries consume the reusable SQL views. Refreshing the workbook replaces existing report data rather than appending duplicate records.

The exported VBA source is included alongside the workbook for source control and code review.

## Synthetic Data Generation

The Python data generation script uses Faker and a fixed random seed to produce reproducible commercial banking test data.

The dataset contains customers across multiple industries, including manufacturing, commercial real estate, transportation, wholesale, retail, construction and professional services.

The generated scenarios include:

- Overdue credit reviews.
- Expired lending facilities.
- Credit limit violations.
- Missing financial statements.
- Incomplete financial information.
- DSCR covenant breaches.

The generator supports repeated execution without duplicating the existing seeded dataset.

The demonstration uses a fixed business reference date of December 27, 2026.

## Validation Results

The automation identified the following exceptions within the overdue credit review work queue:

| Exception Type | Count |
|---|---:|
| ReviewOverdue | 106 |
| DscrCovenantBreach | 25 |
| MissingFinancialStatements | 14 |
| InvalidFinancialData | 5 |
| CreditLimitExceeded | 1 |
| FacilityExpired | 1 |
| **Total** | **152** |

Validation included independent SQL queries, repeated automation executions, aggregate reconciliation between integration methods and Excel reporting verification.

A database transaction rollback scenario was also tested using a deliberately invalid foreign key insertion.

## Automated Testing

The MSTest suite contains 13 unit tests covering credit review evaluation and DSCR calculation.

Test scenarios include:

- Valid credit reviews.
- Overdue and completed reviews.
- DSCR covenant breaches.
- Exact covenant threshold boundaries.
- Missing financial statements.
- Incomplete financial information.
- Zero and negative debt service.
- Credit limit violations.
- Expired facilities.
- Multiple simultaneous exceptions.

All 13 tests passed in the validated Release build.

A deliberate mutation of the DSCR threshold comparison was introduced temporarily to verify that the boundary test detected the regression.

## Continuous Integration and Deployment

GitHub Actions executes the .NET continuous integration pipeline on pushes and pull requests.

The pipeline performs:

1. Repository checkout.
2. .NET SDK configuration.
3. Dependency restoration.
4. Release compilation.
5. Automated unit testing.

After a successful build on a push to `main`, a separate Linux deployment job:

1. Publishes the ASP.NET Core portal for `linux-x64`.
2. Creates a ZIP deployment package using Linux-compatible paths.
3. Authenticates to Azure through GitHub OIDC and Microsoft Entra workload identity federation, without a stored client secret.
4. Deploys the package to Azure App Service.
5. Calls the live REST API and verifies that it returns 106 integer review identifiers.

Pull requests run build and test checks without deploying to production. Production deployments are serialized using a GitHub Actions concurrency group.

The [validated workflow run](https://github.com/mitchgav/hfi-banking-lab/actions/runs/52388287006) completed successfully on December 28, 2026: build and test in 65 seconds and deployment in 56 seconds. These are individual job durations, not a deployment SLA.

Database integration, browser automation and Excel VBA execution are currently validated locally rather than through the CI pipeline. The live API smoke test provides a limited post-deployment connectivity and response check.

## Azure Hosting and Identity

| Component | Configuration |
|---|---|
| Application | Azure App Service, Linux F1 free tier, .NET 10 |
| Database | Azure SQL Database, serverless free offer with auto-pause at free allowance exhaustion |
| Region | Canada East |
| Application-to-database authentication | System-assigned managed identity |
| Database authorization | Explicit SELECT grants on required tables and reporting views |
| Deployment authentication | GitHub OIDC federated credential restricted to the repository main branch |
| Deployment authorization | Website Contributor scoped to the individual web app |
| Transport | HTTPS-only web app and encrypted SQL connection with certificate validation |
| Configuration | App Service environment settings; no database password in source control |

The SQL server uses selected-network firewall rules for App Service possible outbound IP addresses and authorized administrative access. These outbound addresses are shared and may change; they are not a private network boundary.

The local schema, reporting views and synthetic records were migrated to Azure SQL. Validation confirmed all six tables, three reporting views, matching table counts, enabled and trusted foreign keys, the unique filtered exception index, and matching exception summaries and execution history. The migration was not atomic and validation did not include a full row-by-row comparison.

The hosted demo uses free-tier resources, but actual consumption and billing should be monitored. No guarantee of zero cost or continuous availability is implied.

## Development Workflow

Features are managed through GitHub Issues, feature branches, pull requests and GitHub Projects.

Custom PowerShell scripts streamline the development lifecycle:

| Script | Purpose |
|---|---|
| `scripts/start-feature.ps1` | Create issue, feature branch and project status |
| `scripts/submit-feature.ps1` | Build, test, commit, push and create pull request |
| `scripts/complete-feature.ps1` | Verify CI, merge, synchronize main and update project status |

The scripts incorporate working tree validation, command error handling and confirmation prompts.

## Repository Structure

```text
hfi-banking-lab/
├── .github/
│   └── workflows/
├── database/
│   ├── 001_create_database.sql
│   ├── 002_create_schema.sql
│   ├── 003_validate_data.sql
│   ├── 004_test_data.sql
│   ├── 005_validate_credit_review_automation.sql
│   └── 006_create_reporting_views.sql
├── integrations/
│   └── excel/
│       ├── CreditReviewReporting.bas
│       └── HFI_Credit_Review_Report.xlsm
├── scripts/
│   ├── generate_data.py
│   ├── workflow-common.ps1
│   ├── start-feature.ps1
│   ├── submit-feature.ps1
│   └── complete-feature.ps1
├── src/
│   ├── Hfi.BankingLab.Automation/
│   └── Hfi.BankingLab.Portal/
├── tests/
│   └── Hfi.BankingLab.Tests/
├── global.json
├── Hfi.BankingLab.slnx
└── README.md
```

## Local Development Setup

The following instructions reproduce the local environment, including the automation executables and Excel workbook. Azure resources are not required to run these steps. The hosted demo is already available at the link above; provisioning a separate cloud deployment requires Azure resources, identity configuration and deployment permissions.

### Prerequisites

- Windows development environment.
- .NET SDK 10.0.405 or compatible version permitted by `global.json`.
- SQL Server with Windows Authentication.
- SQL Server command-line utilities.
- Python 3.12.
- Microsoft ODBC Driver for SQL Server.
- Google Chrome for Selenium automation.
- Microsoft Excel for VBA reporting.

### Initialize the Database

From the repository root:

```powershell
sqlcmd -S localhost -E -C -b -i database/001_create_database.sql

sqlcmd -S localhost -d HfiBankingLab -E -C -b -i database/002_create_schema.sql

sqlcmd -S localhost -d HfiBankingLab -E -C -b -i database/006_create_reporting_views.sql
```

The schema creation script is intended for initial database setup.

### Generate Synthetic Data

Create and activate a Python virtual environment:

```powershell
python -m venv .venv

.\.venv\Scripts\Activate.ps1

pip install pyodbc==5.5.0 Faker==40.83.0 tzdata==2026.6

python scripts/generate_data.py
```

Validate the generated dataset:

```powershell
sqlcmd -S localhost -d HfiBankingLab -E -C -b -i database/004_test_data.sql
```

### Build and Test

```powershell
dotnet restore

dotnet build --configuration Release

dotnet test --configuration Release
```

### Start the Banking Portal

```powershell
dotnet run --project src/Hfi.BankingLab.Portal
```

The local development portal is configured to run at:

```text
http://localhost:5253
```

### Run Browser Automation

With the portal running, open another terminal:

```powershell
dotnet run --project src/Hfi.BankingLab.Automation
```

### Run REST API Automation

```powershell
dotnet run --project src/Hfi.BankingLab.Automation -- --api
```

### Validate Automation Results

```powershell
sqlcmd -S localhost -d HfiBankingLab -E -C -b -i database/005_validate_credit_review_automation.sql
```

### Open Excel Reporting

Open:

```text
integrations/excel/HFI_Credit_Review_Report.xlsm
```

Review the included VBA source before enabling macros in the trusted local development workbook.

Select **Refresh from SQL Server** to retrieve current exception data and automation execution history.

## Security and Production Considerations

This project is a publicly hosted synthetic-data demonstration rather than a production banking application. The cloud portal has read-only database access, but the public portal and API do not authenticate visitors.

Production implementation would require additional controls, including:

- Authentication and role-based authorization.
- Least-privilege database access.
- Managed configuration and secrets.
- Trusted TLS certificates.
- API access controls and monitoring.
- Sensitive data protection.
- Formal audit retention policies.
- Automated integration and end-to-end testing.
- Concurrency and crash recovery validation.
- Deployment infrastructure and operational monitoring.
- Regulatory and organizational compliance review.

The local implementation uses Windows Authentication and development certificate trust settings. The hosted application instead uses Microsoft Entra managed identity, explicit database read permissions and certificate-validated encrypted SQL connections. Deployment uses OIDC federation rather than a stored Azure client secret.

## Known Limitations

- The business reference date is fixed for reproducible demonstrations.
- The REST API and portal do not implement authentication.
- Exception resolution and remediation workflows are not implemented.
- Duplicate detections are not recorded as separate per-run exception history.
- Audit completion and exception persistence use separate database operations.
- Interrupted execution recovery and concurrent execution require further testing.
- Selenium depends on the portal's HTML structure.
- Selenium and REST API parity has been validated using aggregate results rather than automated record-by-record comparison.
- Excel refresh is not atomic across worksheets.
- The CI pipeline does not execute database, browser or VBA integration tests.
- The PowerShell workflow scripts require improved recovery from partial failures and CI registration delays.
- Performance measurements are illustrative local results.
- The hosted database is a migrated snapshot; local automation runs do not automatically synchronize to Azure.
- The public application does not trigger automation jobs or provide interactive cloud Excel reporting.
- Free-tier resource limits and cold starts may affect availability and response times.
- The deployment pipeline has no automated rollback; the smoke test checks the expected fixed dataset response, not full application functionality or deployed version identity.
- Branch protection, stronger operational monitoring and dependency/action maintenance remain future improvements.

## About HFI

**Here For IT Solutions Inc.**

Business process automation, enterprise systems integration, software development and data-driven operational solutions.

HFI Banking Lab demonstrates practical approaches to modernizing enterprise workflows while maintaining compatibility with existing business systems.

Website: https://hereforit.ca
---

## Application Showcase

### Commercial Banking Portfolio Dashboard

![Portfolio Dashboard](docs/screenshots/01-portfolio-dashboard.png)

### Credit Review Work Queue

![Credit Review Queue](docs/screenshots/02-credit-review-queue.png)

### Individual Credit Review

![Credit Review Details](docs/screenshots/03-credit-review-details.png)

### Excel Operational Reporting Dashboard

![Excel Dashboard](docs/screenshots/04-excel-dashboard.png)

### Exception Reporting

![Exception Reporting](docs/screenshots/05-excel-exceptions.png)

### Automation Execution History

![Automation History](docs/screenshots/06-automation-history.png)

---

**Copyright (c) 2026 Here For IT Solutions Inc. All rights reserved.**

See [COPYRIGHT.txt](COPYRIGHT.txt) for usage information.