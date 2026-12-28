using PRJ03.Api.DTOs;

namespace PRJ03.Api.Services;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request);
}
