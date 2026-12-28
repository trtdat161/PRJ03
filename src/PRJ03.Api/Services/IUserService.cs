using PRJ03.Api.DTOs;

namespace PRJ03.Api.Services;

public interface IUserService
{
    Task<IReadOnlyList<MemberOptionResponse>> GetMembersAsync();
}
