using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PRJ03.Api.DTOs;
using PRJ03.Api.Services;

namespace PRJ03.Api.Controllers;

[ApiController]
[Route("api/categories")]
[Authorize(Roles = "Librarian")]
public class CategoriesController : ControllerBase
{
    private readonly ICatalogService _catalog;

    public CategoriesController(ICatalogService catalog)
    {
        _catalog = catalog;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryResponse>>> GetAll()
    {
        return Ok(await _catalog.GetCategoriesAsync());
    }

    [HttpPost]
    public async Task<ActionResult<CategoryResponse>> Create(
        [FromBody] CategoryRequest request)
    {
        var category = await _catalog.CreateCategoryAsync(request);
        return CreatedAtAction(nameof(GetAll), new { id = category.Id }, category);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] CategoryRequest request)
    {
        await _catalog.UpdateCategoryAsync(id, request);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await _catalog.DeleteCategoryAsync(id);
        return NoContent();
    }
}
