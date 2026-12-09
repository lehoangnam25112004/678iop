using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace _678iop.Models;

public class LoanSlip : IValidatableObject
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

    [Display(Name = "Ngày mượn")]
    [DataType(DataType.Date)]
    public DateOnly LoanDate { get; set; }

    [Display(Name = "Hạn trả")]
    [DataType(DataType.Date)]
    public DateOnly DueDate { get; set; }

    [Range(
        typeof(decimal),
        "0",
        "9999999999999999.99",
        ErrorMessage = "Phí mượn phải từ 0 trở lên.",
        ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)]
    [Display(Name = "Phí mượn")]
    public decimal LoanFee { get; set; }

    [ForeignKey(nameof(Book))]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn đầu sách.")]
    [Display(Name = "Đầu sách")]
    public int BookId { get; set; }

    public Book Book { get; set; } = null!;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (LoanDate == default)
        {
            yield return new ValidationResult("Vui lòng nhập ngày mượn.", [nameof(LoanDate)]);
        }

        if (DueDate == default)
        {
            yield return new ValidationResult("Vui lòng nhập hạn trả.", [nameof(DueDate)]);
        }
        else if (LoanDate != default && DueDate < LoanDate)
        {
            yield return new ValidationResult("Hạn trả không được trước ngày mượn.", [nameof(DueDate)]);
        }
    }
}
