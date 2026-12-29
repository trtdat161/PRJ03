using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.Models;

public class Category
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Tên danh mục không được để trống.")]
    [StringLength(200, ErrorMessage = "Tên danh mục không được vượt quá 200 ký tự.")]
    public string Name { get; set; } = string.Empty;

    public ICollection<Book> Books { get; set; } = new List<Book>();
}
