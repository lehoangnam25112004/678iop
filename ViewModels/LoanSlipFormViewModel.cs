using System.ComponentModel.DataAnnotations;
using _678iop.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace _678iop.ViewModels;

public class LoanSlipFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã phiếu.")]
    [StringLength(30, ErrorMessage = "Mã phiếu không được vượt quá 30 ký tự.")]
    [Display(Name = "Mã phiếu")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên người mượn.")]
    [StringLength(150, ErrorMessage = "Tên người mượn không được vượt quá 150 ký tự.")]
    [Display(Name = "Tên người mượn")]
    public string BorrowerName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập ngày mượn.")]
    [DataType(DataType.Date)]
    [Display(Name = "Ngày mượn")]
    public DateOnly? LoanDate { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập hạn trả.")]
    [DataType(DataType.Date)]
    [Display(Name = "Hạn trả")]
    public DateOnly? DueDate { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập phí mượn.")]
    [ModelBinder(BinderType = typeof(InvariantDecimalModelBinder))]
    [Range(typeof(decimal), "0", "9999999999999999.99",
        ErrorMessage = "Phí mượn phải từ 0 đến 9999999999999999,99.",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    [Display(Name = "Phí mượn")]
    public decimal? LoanFee { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn đầu sách.")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn đầu sách.")]
    [Display(Name = "Đầu sách")]
    public int? BookId { get; set; }

    public IReadOnlyList<SelectListItem> BookOptions { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (LoanDate.HasValue && DueDate.HasValue)
        {
            var loan = new _678iop.Models.LoanSlip { LoanDate = LoanDate.Value, DueDate = DueDate.Value };
            foreach (var error in loan.Validate(validationContext))
            {
                yield return error;
            }
        }

        if (LoanFee.HasValue && decimal.Round(LoanFee.Value, 2) != LoanFee.Value)
        {
            yield return new ValidationResult("Phí mượn chỉ được có tối đa 2 chữ số thập phân.", [nameof(LoanFee)]);
        }
    }
}
