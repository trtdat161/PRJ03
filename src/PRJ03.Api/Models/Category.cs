using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.Models;

public class Category
{
    public int Id { get; set; }

    [Required]
    [StringLength(200)]
    public string Name { get; set; } = string.Empty;

    public ICollection<Book> Books { get; set; } = new List<Book>();
}
