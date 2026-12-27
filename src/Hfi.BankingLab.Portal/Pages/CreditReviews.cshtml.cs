using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using System.Data;

namespace Hfi.BankingLab.Portal.Pages;

public class CreditReviewsModel : PageModel
{
    private readonly IConfiguration _configuration;

    public CreditReviewsModel(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; }

    public List<CreditReviewRow> Reviews { get; } = new();

    public async Task OnGetAsync()
    {
        string connectionString =
            _configuration.GetConnectionString("BankingDatabase")
            ?? throw new InvalidOperationException(
                "Database connection string is missing.");

        await using var connection =
            new SqlConnection(connectionString);

        await connection.OpenAsync();

        string sql = """
            SELECT
                r.ReviewId,
                c.CustomerNumber,
                c.CompanyName,
                c.RelationshipManager,
                f.FacilityNumber,
                f.FacilityType,
                f.CreditLimit,
                f.OutstandingBalance,
                r.DueDate,
                r.Status
            FROM dbo.CreditReviews r
            INNER JOIN dbo.CreditFacilities f
                ON r.FacilityId = f.FacilityId
            INNER JOIN dbo.Customers c
                ON f.CustomerId = c.CustomerId
            WHERE (
                @Search = ''
                OR c.CompanyName LIKE '%' + @Search + '%'
                OR c.CustomerNumber LIKE '%' + @Search + '%'
                OR f.FacilityNumber LIKE '%' + @Search + '%'
            )
            AND (
                @Status = ''
                OR r.Status = @Status
                OR (
                    @Status = 'Overdue'
                    AND r.DueDate < @AsOfDate
                    AND r.Status <> 'Completed'
                )
            )
            ORDER BY r.DueDate, r.ReviewId;
            """;

        await using var command =
            new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@Search", SqlDbType.NVarChar, 200
        ).Value = Search ?? "";

        command.Parameters.Add(
            "@Status", SqlDbType.VarChar, 20
        ).Value = Status ?? "";

        command.Parameters.Add(
            "@AsOfDate", SqlDbType.Date
        ).Value = new DateTime(2026, 12, 27);

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            Reviews.Add(new CreditReviewRow(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetDecimal(6),
                reader.GetDecimal(7),
                reader.GetDateTime(8),
                reader.GetString(9)
            ));
        }
    }
}

public record CreditReviewRow(
    int ReviewId,
    string CustomerNumber,
    string CompanyName,
    string RelationshipManager,
    string FacilityNumber,
    string FacilityType,
    decimal CreditLimit,
    decimal OutstandingBalance,
    DateTime DueDate,
    string Status
);