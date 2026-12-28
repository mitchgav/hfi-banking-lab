using Microsoft.Data.SqlClient;
using System.Data;
using Hfi.BankingLab.Portal.Models;

namespace Hfi.BankingLab.Portal.Data;

public class CreditReviewRepository
{
    private readonly string _connectionString;

    public CreditReviewRepository(IConfiguration configuration)
    {
        _connectionString =
            configuration.GetConnectionString("BankingDatabase")
            ?? throw new InvalidOperationException(
                "Database connection string is missing.");
    }

    public async Task<List<int>> GetOverdueReviewIdsAsync(
        DateTime asOfDate)
    {
        var reviewIds = new List<int>();

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync();

        string sql = """
            SELECT r.ReviewId
            FROM dbo.CreditReviews r
            INNER JOIN dbo.CreditFacilities f
                ON r.FacilityId = f.FacilityId
            INNER JOIN dbo.Customers c
                ON f.CustomerId = c.CustomerId
            WHERE r.DueDate < @AsOfDate
                AND r.Status <> 'Completed'
                AND f.IsActive = 1
                AND c.IsActive = 1
            ORDER BY r.DueDate, r.ReviewId;
            """;

        await using var command =
            new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@AsOfDate", SqlDbType.Date
        ).Value = asOfDate.Date;

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            reviewIds.Add(reader.GetInt32(0));
        }

        return reviewIds;
    }

    public async Task<CreditReviewData?> GetByIdAsync(int id)
    {
        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync();

        string sql = """
            SELECT
                r.ReviewId,
                c.CustomerNumber,
                c.CompanyName,
                c.Industry,
                c.RelationshipManager,
                f.FacilityNumber,
                f.FacilityType,
                f.CreditLimit,
                f.OutstandingBalance,
                f.MinimumDscr,
                f.MaturityDate,
                r.DueDate,
                r.Status
            FROM dbo.CreditReviews r
            INNER JOIN dbo.CreditFacilities f
                ON r.FacilityId = f.FacilityId
            INNER JOIN dbo.Customers c
                ON f.CustomerId = c.CustomerId
            WHERE r.ReviewId = @ReviewId;

            SELECT
                s.FiscalYearEnd,
                s.ReceivedDate,
                s.AnnualCashFlow,
                s.AnnualDebtService
            FROM dbo.FinancialStatements s
            INNER JOIN dbo.CreditFacilities f
                ON s.CustomerId = f.CustomerId
            INNER JOIN dbo.CreditReviews r
                ON f.FacilityId = r.FacilityId
            WHERE r.ReviewId = @ReviewId
            ORDER BY s.FiscalYearEnd DESC;
            """;

        await using var command =
            new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@ReviewId", SqlDbType.Int
        ).Value = id;

        await using var reader =
            await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return null;
        }

        var review = new CreditReviewData
        {
            ReviewId = reader.GetInt32(0),
            CustomerNumber = reader.GetString(1),
            CompanyName = reader.GetString(2),
            Industry = reader.GetString(3),
            RelationshipManager = reader.GetString(4),
            FacilityNumber = reader.GetString(5),
            FacilityType = reader.GetString(6),
            CreditLimit = reader.GetDecimal(7),
            OutstandingBalance = reader.GetDecimal(8),
            MinimumDscr = reader.GetDecimal(9),
            MaturityDate = reader.GetDateTime(10),
            DueDate = reader.GetDateTime(11),
            Status = reader.GetString(12)
        };

        await reader.NextResultAsync();

        while (await reader.ReadAsync())
        {
            review.Statements.Add(new FinancialStatementRow(
                reader.GetDateTime(0),
                reader.GetDateTime(1),
                reader.IsDBNull(2) ? null : reader.GetDecimal(2),
                reader.IsDBNull(3) ? null : reader.GetDecimal(3)
            ));
        }

        return review;
    }
}