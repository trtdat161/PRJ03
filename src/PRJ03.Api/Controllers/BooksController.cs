using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PRJ03.Api.DTOs;
using PRJ03.Api.Services;

namespace PRJ03.Api.Controllers;

[ApiController]
[Route("api/books")]
[Authorize]
public class BooksController : ControllerBase
{
    private readonly ICatalogService _catalog;

    public BooksController(ICatalogService catalog)
    {
        _catalog = catalog;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<BookResponse>>> Search(
        [FromQuery] string? keyword,
        [FromQuery] int? categoryId,
        [FromQuery] string? availability,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        return Ok(await _catalog.SearchBooksAsync(
            keyword, categoryId, availability, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<BookResponse>> Get(int id)
    {
        return Ok(await _catalog.GetBookAsync(id));
    }

    [Authorize(Roles = "Librarian")]
    [HttpPost]
    public async Task<ActionResult<BookResponse>> Create(
        [FromBody] BookRequest request)
    {
        var book = await _catalog.CreateBookAsync(request);
        return CreatedAtAction(nameof(Get), new { id = book.Id }, book);
    }

    [Authorize(Roles = "Librarian")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] BookRequest request)
    {
        await _catalog.UpdateBookAsync(id, request);
        return NoContent();
    }

    [Authorize(Roles = "Librarian")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await _catalog.DeleteBookAsync(id);
        return NoContent();
    }
}
