using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.DTOs;

public record LoginRequest(
    [Required] [StringLength(100)] string Username,
    [Required] [StringLength(200)] string Password);

public record LoginResponse(string Token, int UserId, string Username, string FullName, string Role);
