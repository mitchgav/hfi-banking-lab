import random
from datetime import date, timedelta
from contextlib import closing

import pyodbc
from faker import Faker


# Configuration
SEED = 42
CUSTOMER_COUNT = 250
AS_OF_DATE = date(2026, 12, 27)

# Reproducible random data
random.seed(SEED)
Faker.seed(SEED)
fake = Faker("en_CA")

# Local development database
CONNECTION_STRING = (
    "DRIVER={ODBC Driver 18 for SQL Server};"
    "SERVER=localhost;"
    "DATABASE=HfiBankingLab;"
    "Trusted_Connection=yes;"
    "TrustServerCertificate=yes;"
)

def generate_customers(cursor):
    industries = (
        ["Manufacturing"] * 50
        + ["Transportation & Logistics"] * 40
        + ["Commercial Real Estate"] * 40
        + ["Wholesale Distribution"] * 35
        + ["Retail"] * 35
        + ["Construction"] * 25
        + ["Professional Services"] * 25
    )

    random.shuffle(industries)

    managers = [fake.name() for _ in range(12)]

    customers = []

    for i in range(1, CUSTOMER_COUNT + 1):
        customers.append((
            f"CUST-{i:05d}",
            fake.company(),
            industries[i - 1],
            random.choice(managers)
        ))

    cursor.executemany("""
        INSERT INTO dbo.Customers (
            CustomerNumber,
            CompanyName,
            Industry,
            RelationshipManager
        )
        SELECT ?, ?, ?, ?
        WHERE NOT EXISTS (
            SELECT 1
            FROM dbo.Customers
            WHERE CustomerNumber = ?
        )
    """, [(*customer, customer[0]) for customer in customers])

def generate_credit_facilities(cursor):
    customers = cursor.execute("""
        SELECT CustomerId, CustomerNumber
        FROM dbo.Customers
        ORDER BY CustomerNumber
    """).fetchall()

    facility_types = [
        "Operating Line",
        "Term Loan",
        "Commercial Mortgage",
        "Equipment Financing"
    ]

    facilities = []

    for i, customer in enumerate(customers):
        facility_count = 2 if i < 125 else 1

        for j in range(1, facility_count + 1):
            facility_number = f"FAC-{customer.CustomerNumber[5:]}-{j}"

            credit_limit = random.randint(5, 1000) * 10000

            utilization = random.uniform(0.10, 0.98)

            # Deliberately introduce overlimit exceptions
            if random.random() < 0.05:
                utilization = random.uniform(1.01, 1.15)

            outstanding = round(credit_limit * utilization, 2)

            minimum_dscr = random.choice([1.20, 1.25, 1.35])

            maturity_date = AS_OF_DATE + timedelta(
                days=random.randint(-30, 1825)
            )

            facilities.append((
                customer.CustomerId,
                facility_number,
                random.choice(facility_types),
                credit_limit,
                outstanding,
                minimum_dscr,
                maturity_date
            ))

    cursor.executemany("""
        INSERT INTO dbo.CreditFacilities (
            CustomerId,
            FacilityNumber,
            FacilityType,
            CreditLimit,
            OutstandingBalance,
            MinimumDscr,
            MaturityDate
        )
        SELECT ?, ?, ?, ?, ?, ?, ?
        WHERE NOT EXISTS (
            SELECT 1
            FROM dbo.CreditFacilities
            WHERE FacilityNumber = ?
        )
    """, [(*facility, facility[1]) for facility in facilities])

def generate_financial_statements(cursor):
    customers = cursor.execute("""
        SELECT CustomerId
        FROM dbo.Customers
        ORDER BY CustomerNumber
    """).fetchall()

    missing_customers = set(
        random.sample([c.CustomerId for c in customers], 25)
    )

    statements = []

    for customer in customers:
        if customer.CustomerId in missing_customers:
            continue

        for year in [2024, 2025]:
            fiscal_year_end = date(year, 12, 31)

            received_date = fiscal_year_end + timedelta(
                days=random.randint(30, 180)
            )

            debt_service = random.randint(5, 200) * 10000

            dscr = random.uniform(0.65, 2.50)

            cash_flow = round(debt_service * dscr, 2)

            # Deliberate data quality exceptions
            scenario = random.random()

            if scenario < 0.03:
                debt_service = 0
            elif scenario < 0.06:
                cash_flow = None
            elif scenario < 0.09:
                debt_service = None

            statements.append((
                customer.CustomerId,
                fiscal_year_end,
                received_date,
                cash_flow,
                debt_service
            ))

    cursor.executemany("""
        INSERT INTO dbo.FinancialStatements (
            CustomerId,
            FiscalYearEnd,
            ReceivedDate,
            AnnualCashFlow,
            AnnualDebtService
        )
        SELECT ?, ?, ?, ?, ?
        WHERE NOT EXISTS (
            SELECT 1
            FROM dbo.FinancialStatements
            WHERE CustomerId = ?
              AND FiscalYearEnd = ?
        )
    """, [(*s, s[0], s[1]) for s in statements])

def generate_credit_reviews(cursor):
    facilities = cursor.execute("""
        SELECT FacilityId
        FROM dbo.CreditFacilities
        ORDER BY FacilityNumber
    """).fetchall()

    reviews = []

    for facility in facilities:
        due_date = AS_OF_DATE + timedelta(
            days=random.randint(-90, 180)
        )

        status = random.choices(
            ["Pending", "InProgress", "Completed"],
            weights=[65, 15, 20]
        )[0]

        completed_date = None

        if status == "Completed":
            completed_date = min(due_date, AS_OF_DATE) - timedelta(
                days=random.randint(0, 30)
            )

        reviews.append((
            facility.FacilityId,
            due_date,
            completed_date,
            status
        ))

    cursor.executemany("""
        INSERT INTO dbo.CreditReviews (
            FacilityId,
            DueDate,
            CompletedDate,
            Status
        )
        SELECT ?, ?, ?, ?
        WHERE NOT EXISTS (
            SELECT 1
            FROM dbo.CreditReviews
            WHERE FacilityId = ?
              AND DueDate = ?
        )
    """, [(*r, r[0], r[1]) for r in reviews])


def main():
    with closing(pyodbc.connect(CONNECTION_STRING)) as conn:
        cursor = conn.cursor()

        before = cursor.execute(
            "SELECT COUNT(*) FROM dbo.Customers"
        ).fetchone()[0]

        generate_customers(cursor)
        generate_credit_facilities(cursor)
        generate_financial_statements(cursor)
        generate_credit_reviews(cursor)
        
        conn.commit()

        after = cursor.execute(
            "SELECT COUNT(*) FROM dbo.Customers"
        ).fetchone()[0]

        print(f"Customers before: {before}")
        print(f"Customers inserted: {after - before}")
        print(f"Total customers: {after}")


if __name__ == "__main__":
    main()