using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PRJ03.Api.DTOs;
using PRJ03.Api.Services;

namespace PRJ03.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Librarian")]
public class UsersController : ControllerBase
{
    private readonly IUserService _users;

    public UsersController(IUserService users)
    {
        _users = users;
    }

    [HttpGet("members")]
    public async Task<ActionResult<IReadOnlyList<MemberOptionResponse>>> GetMembers()
    {
        return Ok(await _users.GetMembersAsync());
    }
}
