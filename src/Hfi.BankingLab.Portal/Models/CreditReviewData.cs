namespace Hfi.BankingLab.Portal.Models;

public class CreditReviewData
{
    public int ReviewId { get; set; }
    public string CustomerNumber { get; set; } = "";
    public string CompanyName { get; set; } = "";
    public string Industry { get; set; } = "";
    public string RelationshipManager { get; set; } = "";
    public string FacilityNumber { get; set; } = "";
    public string FacilityType { get; set; } = "";

    public decimal CreditLimit { get; set; }
    public decimal OutstandingBalance { get; set; }
    public decimal MinimumDscr { get; set; }

    public DateTime MaturityDate { get; set; }
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = "";

    public List<FinancialStatementRow> Statements { get; } = new();

    public bool HasFinancialStatements => Statements.Count > 0;

    public decimal? AnnualCashFlow =>
        Statements.FirstOrDefault()?.AnnualCashFlow;

    public decimal? AnnualDebtService =>
        Statements.FirstOrDefault()?.AnnualDebtService;
}

public record FinancialStatementRow(
    DateTime FiscalYearEnd,
    DateTime ReceivedDate,
    decimal? AnnualCashFlow,
    decimal? AnnualDebtService
);