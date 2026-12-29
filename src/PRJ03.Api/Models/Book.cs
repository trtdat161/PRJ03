using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.Models;

public class Book
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Tên sách không được để trống.")]
    [StringLength(300, ErrorMessage = "Tên sách không được vượt quá 300 ký tự.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tên tác giả không được để trống.")]
    [StringLength(200, ErrorMessage = "Tên tác giả không được vượt quá 200 ký tự.")]
    public string Author { get; set; } = string.Empty;

    [Range(0, int.MaxValue, ErrorMessage = "Tổng số bản không được là số âm.")]
    public int TotalCopies { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Số bản khả dụng không được là số âm.")]
    public int AvailableCopies { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public ICollection<Loan> Loans { get; set; } = new List<Loan>();
}
