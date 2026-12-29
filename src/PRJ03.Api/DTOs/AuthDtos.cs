using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.DTOs;

public record LoginRequest(
    [Required(ErrorMessage = "Tên đăng nhập không được để trống.")]
    [StringLength(100, ErrorMessage = "Tên đăng nhập không được vượt quá 100 ký tự.")]
    string Username,
    [Required(ErrorMessage = "Mật khẩu không được để trống.")]
    [StringLength(200, ErrorMessage = "Mật khẩu không được vượt quá 200 ký tự.")]
    string Password);

public record LoginResponse(string Token, int UserId, string Username, string FullName, string Role);
