using Microsoft.EntityFrameworkCore;
using PRJ03.Api.Data;
using PRJ03.Api.DTOs;
using PRJ03.Api.Models;

namespace PRJ03.Api.Services;

public class UserService : IUserService
{
    private readonly LibraryDbContext _db;

    public UserService(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<MemberOptionResponse>> GetMembersAsync()
    {
        return await _db.Users.AsNoTracking()
            .Where(user => user.Role == UserRole.Member)
            .OrderBy(user => user.FullName)
            .ThenBy(user => user.Id)
            .Select(user => new MemberOptionResponse(user.Id, user.FullName))
            .ToListAsync();
    }
}
