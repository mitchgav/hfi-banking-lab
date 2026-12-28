using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Hfi.BankingLab.Portal.Data;
using Hfi.BankingLab.Portal.Models;

namespace Hfi.BankingLab.Portal.Pages;

public class CreditReviewDetailsModel : PageModel
{
    private readonly CreditReviewRepository _repository;

    public CreditReviewDetailsModel(
        CreditReviewRepository repository)
    {
        _repository = repository;
    }

    public CreditReviewData Review { get; private set; } = new();

    public int ReviewId => Review.ReviewId;
    public string CustomerNumber => Review.CustomerNumber;
    public string CompanyName => Review.CompanyName;
    public string Industry => Review.Industry;
    public string RelationshipManager => Review.RelationshipManager;
    public string FacilityNumber => Review.FacilityNumber;
    public string FacilityType => Review.FacilityType;

    public decimal CreditLimit => Review.CreditLimit;
    public decimal OutstandingBalance => Review.OutstandingBalance;
    public decimal MinimumDscr => Review.MinimumDscr;

    public DateTime MaturityDate => Review.MaturityDate;
    public DateTime DueDate => Review.DueDate;
    public string Status => Review.Status;

    public List<FinancialStatementRow> Statements =>
        Review.Statements;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var review = await _repository.GetByIdAsync(id);

        if (review is null)
        {
            return NotFound();
        }

        Review = review;

        return Page();
    }
}