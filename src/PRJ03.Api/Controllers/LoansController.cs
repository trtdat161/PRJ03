using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PRJ03.Api.DTOs;
using PRJ03.Api.Services;

namespace PRJ03.Api.Controllers;

[ApiController]
[Route("api/loans")]
[Authorize]
public class LoansController : ControllerBase
{
    private readonly ILoanService _loans;

    public LoansController(ILoanService loans)
    {
        _loans = loans;
    }

    [Authorize(Roles = "Librarian")]
    [HttpPost]
    public async Task<ActionResult<LoanResponse>> Borrow(
        [FromBody] CreateLoanRequest request)
    {
        var loan = await _loans.BorrowAsync(request);
        return CreatedAtAction(nameof(GetAll), new { id = loan.Id }, loan);
    }

    [Authorize(Roles = "Librarian")]
    [HttpPost("{id:int}/return")]
    public async Task<ActionResult<LoanResponse>> Return(int id)
    {
        return Ok(await _loans.ReturnAsync(id));
    }

    [Authorize(Roles = "Librarian")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LoanResponse>>> GetAll()
    {
        return Ok(await _loans.GetAllAsync());
    }

    [Authorize(Roles = "Librarian")]
    [HttpGet("stats")]
    public async Task<ActionResult<IReadOnlyList<LoanStatsResponse>>> GetStats()
    {
        return Ok(await _loans.GetBorrowedStatsAsync());
    }

    [Authorize(Roles = "Member")]
    [HttpGet("me")]
    public async Task<ActionResult<IReadOnlyList<LoanResponse>>> GetMyHistory()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(claim, out var memberId))
        {
            return Unauthorized();
        }
        return Ok(await _loans.GetHistoryForMemberAsync(memberId));
    }
}
