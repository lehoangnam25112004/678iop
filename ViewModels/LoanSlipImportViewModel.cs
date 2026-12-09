namespace _678iop.ViewModels;

public sealed class LoanSlipImportViewModel
{
    public string? ErrorMessage { get; set; }
    public string? SuccessMessage { get; set; }
    public LoanSlipImportPreview? Preview { get; set; }
}

public sealed class LoanSlipImportPreview
{
    public string Token { get; init; } = string.Empty;
    public IReadOnlyList<LoanSlipImportPreviewRow> Rows { get; init; } = [];
    public int ErrorRows => Rows.Count(row => row.Errors.Count > 0);
    public int DuplicateRows => Rows.Count(row => row.IsDuplicate);
    public bool CanConfirm => ErrorRows == 0 && Rows.Count > 0 && Token.Length > 0;
}

public sealed class LoanSlipImportPreviewRow
{
    public int RowNumber { get; init; }
    public string Code { get; init; } = string.Empty;
    public string BorrowerName { get; init; } = string.Empty;
    public string LoanDate { get; init; } = string.Empty;
    public string DueDate { get; init; } = string.Empty;
    public string LoanFee { get; init; } = string.Empty;
    public string BookCode { get; init; } = string.Empty;
    public bool IsDuplicate { get; set; }
    public List<string> Errors { get; } = [];
}
