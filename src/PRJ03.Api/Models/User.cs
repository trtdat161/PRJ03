using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.Models;

public class User
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string FullName { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    public ICollection<Loan> Loans { get; set; } = new List<Loan>();
}
