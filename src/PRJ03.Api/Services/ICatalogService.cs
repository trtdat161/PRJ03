using PRJ03.Api.DTOs;

namespace PRJ03.Api.Services;

public interface ICatalogService
{
    Task<CategoryResponse> CreateCategoryAsync(CategoryRequest request);
    Task<IReadOnlyList<CategoryResponse>> GetCategoriesAsync();
    Task UpdateCategoryAsync(int id, CategoryRequest request);
    Task DeleteCategoryAsync(int id);

    Task<BookResponse> CreateBookAsync(BookRequest request);
    Task<BookResponse> GetBookAsync(int id);
    Task<PagedResponse<BookResponse>> SearchBooksAsync(
        string? keyword, int? categoryId, string? availability, int page, int pageSize);
    Task UpdateBookAsync(int id, BookRequest request);
    Task DeleteBookAsync(int id);
}
