using System.ComponentModel.DataAnnotations;

namespace _678iop.Models;

public class Book
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã sách.")]
    [StringLength(30, ErrorMessage = "Mã sách không được vượt quá 30 ký tự.")]
    [Display(Name = "Mã sách")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên sách.")]
    [StringLength(200, ErrorMessage = "Tên sách không được vượt quá 200 ký tự.")]
    [Display(Name = "Tên sách")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tác giả.")]
    [StringLength(150, ErrorMessage = "Tên tác giả không được vượt quá 150 ký tự.")]
    [Display(Name = "Tác giả")]
    public string Author { get; set; } = string.Empty;

    [Range(1, 9999, ErrorMessage = "Năm xuất bản phải từ 1 đến 9999.")]
    [Display(Name = "Năm xuất bản")]
    public int PublicationYear { get; set; }

    [Display(Name = "Đang lưu hành")]
    public bool IsCirculating { get; set; } = true;

    public ICollection<LoanSlip> LoanSlips { get; set; } = new List<LoanSlip>();
}
