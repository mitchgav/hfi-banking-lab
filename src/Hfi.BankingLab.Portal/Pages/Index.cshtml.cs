using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Hfi.BankingLab.Portal.Pages;

public class IndexModel : PageModel
{
    private readonly IConfiguration _configuration;

    public int TotalCustomers { get; private set; }
    public int TotalFacilities { get; private set; }
    public decimal TotalAuthorizedCredit { get; private set; }
    public decimal TotalOutstanding { get; private set; }
    public int OverdueReviews { get; private set; }

    public IndexModel(IConfiguration configuration)
    {
        _configuration = configuration;
    }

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
                (SELECT COUNT(*) FROM dbo.Customers),
                COUNT(*),
                COALESCE(SUM(CreditLimit), 0),
                COALESCE(SUM(OutstandingBalance), 0),
                (
                    SELECT COUNT(*)
                    FROM dbo.CreditReviews
                    WHERE DueDate < @AsOfDate
                      AND Status <> 'Completed'
                )
            FROM dbo.CreditFacilities
            WHERE IsActive = 1;
            """;

        await using var command =
            new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@AsOfDate", System.Data.SqlDbType.Date
        ).Value = new DateTime(2026, 12, 27);

        await using var reader =
            await command.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            TotalCustomers = reader.GetInt32(0);
            TotalFacilities = reader.GetInt32(1);
            TotalAuthorizedCredit = reader.GetDecimal(2);
            TotalOutstanding = reader.GetDecimal(3);
            OverdueReviews = reader.GetInt32(4);
        }
    }
}