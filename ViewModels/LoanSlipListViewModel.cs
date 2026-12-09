using Microsoft.AspNetCore.Mvc.Rendering;

namespace _678iop.ViewModels;

public class LoanSlipListViewModel
{
    public string SearchTerm { get; init; } = string.Empty;
    public int? SelectedBookId { get; init; }
    public int CurrentPage { get; init; }
    public int TotalPages { get; init; }
    public int TotalItems { get; init; }
    public IReadOnlyList<SelectListItem> BookOptions { get; init; } = [];
    public IReadOnlyList<LoanSlipRowViewModel> Items { get; init; } = [];
}

public class LoanSlipRowViewModel
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string BorrowerName { get; init; } = string.Empty;
    public DateOnly LoanDate { get; init; }
    public DateOnly DueDate { get; init; }
    public decimal LoanFee { get; init; }
    public string BookCode { get; init; } = string.Empty;
    public string BookTitle { get; init; } = string.Empty;
}
