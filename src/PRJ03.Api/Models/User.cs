using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.Models;

public class User
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Tên đăng nhập không được để trống.")]
    [StringLength(100, ErrorMessage = "Tên đăng nhập không được vượt quá 100 ký tự.")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mã băm mật khẩu không được để trống.")]
    public string PasswordHash { get; set; } = string.Empty;

    [Required(ErrorMessage = "Họ tên không được để trống.")]
    [StringLength(200, ErrorMessage = "Họ tên không được vượt quá 200 ký tự.")]
    public string FullName { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    public ICollection<Loan> Loans { get; set; } = new List<Loan>();
}
