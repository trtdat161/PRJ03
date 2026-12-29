using Microsoft.EntityFrameworkCore;
using PRJ03.Api.Data;
using PRJ03.Api.DTOs;
using PRJ03.Api.Exceptions;
using PRJ03.Api.Models;

namespace PRJ03.Api.Services;

public class CatalogService : ICatalogService
{
    private readonly LibraryDbContext _db;

    public CatalogService(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<CategoryResponse> CreateCategoryAsync(
    CategoryRequest request)
    {
        var normalizedName = request.Name.Trim();

        if (await _db.Categories.AnyAsync(
            item => item.Name == normalizedName))
        {
            throw new ConflictException("Tên danh mục đã tồn tại.");
        }

        var category = new Category { Name = normalizedName };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        return new CategoryResponse(category.Id, category.Name);
    }

    public async Task<IReadOnlyList<CategoryResponse>> GetCategoriesAsync()
    {
        return await _db.Categories.AsNoTracking()
            .OrderBy(item => item.Name)
            .Select(item => new CategoryResponse(item.Id, item.Name))
            .ToListAsync();
    }

    public async Task UpdateCategoryAsync(
    int id, CategoryRequest request)
    {
        var category = await _db.Categories.FindAsync(id)
            ?? throw new NotFoundException("Không tìm thấy danh mục.");

        var normalizedName = request.Name.Trim();

        if (await _db.Categories.AnyAsync(item =>
            item.Id != id && item.Name == normalizedName))
        {
            throw new ConflictException("Tên danh mục đã tồn tại.");
        }

        category.Name = normalizedName;
        await _db.SaveChangesAsync();
    }

    public async Task DeleteCategoryAsync(int id)
    {
        var category = await _db.Categories
            .Include(item => item.Books)
            .FirstOrDefaultAsync(item => item.Id == id)
            ?? throw new NotFoundException("Không tìm thấy danh mục.");
        if (category.Books.Count > 0)
        {
            throw new ConflictException(
                "Không thể xóa danh mục vì đang được sách tham chiếu.");
        }
        _db.Categories.Remove(category);
        await _db.SaveChangesAsync();
    }

    public async Task<BookResponse> CreateBookAsync(BookRequest request)
    {
        var category = await _db.Categories.FindAsync(request.CategoryId)
            ?? throw new NotFoundException("Không tìm thấy danh mục.");

        var book = new Book
        {
            Title = request.Title.Trim(),
            Author = request.Author.Trim(),
            TotalCopies = request.TotalCopies,
            AvailableCopies = request.TotalCopies,
            CategoryId = category.Id
        };
        _db.Books.Add(book);
        await _db.SaveChangesAsync();
        return await MapBookAsync(book);
    }

    public async Task<BookResponse> GetBookAsync(int id)
    {
        var book = await _db.Books.Include(item => item.Category)
            .FirstOrDefaultAsync(item => item.Id == id)
            ?? throw new NotFoundException("Không tìm thấy sách.");
        return new BookResponse(book.Id, book.Title, book.Author,
            book.TotalCopies, book.AvailableCopies,
            book.CategoryId, book.Category.Name);
    }

    public async Task<PagedResponse<BookResponse>> SearchBooksAsync(
        string? keyword, int? categoryId, string? availability,
        int page, int pageSize)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
        {
            throw new BusinessRuleException(
                "Số trang phải từ 1 trở lên và kích thước trang phải từ 1 đến 100.");
        }

        var query = _db.Books.Include(item => item.Category).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim();
            query = query.Where(item =>
                item.Title.Contains(term) || item.Author.Contains(term));
        }
        if (categoryId.HasValue)
        {
            query = query.Where(item => item.CategoryId == categoryId.Value);
        }
        if (!string.IsNullOrWhiteSpace(availability))
        {
            var normalized = availability.Trim().ToLowerInvariant();
            query = normalized switch
            {
                "available" => query.Where(item => item.AvailableCopies > 0),
                "unavailable" => query.Where(item => item.AvailableCopies == 0),
                _ => throw new BusinessRuleException(
                    "Tình trạng phải là available hoặc unavailable.")
            };
        }

        var totalCount = await query.CountAsync();
        var books = await query.OrderBy(item => item.Title)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        var items = books.Select(book => new BookResponse(
            book.Id, book.Title, book.Author, book.TotalCopies,
            book.AvailableCopies, book.CategoryId, book.Category.Name)).ToList();
        return new PagedResponse<BookResponse>(items, page, pageSize, totalCount);
    }

    public async Task UpdateBookAsync(int id, BookRequest request)
    {
        var book = await _db.Books.FindAsync(id)
            ?? throw new NotFoundException("Không tìm thấy sách.");
        var category = await _db.Categories.FindAsync(request.CategoryId)
            ?? throw new NotFoundException("Không tìm thấy danh mục.");
        if (request.TotalCopies < book.AvailableCopies)
        {
            throw new BusinessRuleException(
                "Tổng số bản không thể ít hơn số bản hiện còn khả dụng.");
        }

        var borrowedCopies = book.TotalCopies - book.AvailableCopies;
        book.Title = request.Title.Trim();
        book.Author = request.Author.Trim();
        book.TotalCopies = request.TotalCopies;
        book.AvailableCopies = request.TotalCopies - borrowedCopies;
        book.CategoryId = category.Id;
        await _db.SaveChangesAsync();
    }

    public async Task DeleteBookAsync(int id)
    {
        var book = await _db.Books
            .Include(item => item.Loans)
            .FirstOrDefaultAsync(item => item.Id == id)
            ?? throw new NotFoundException("Không tìm thấy sách.");
        if (book.Loans.Count > 0)
        {
            throw new ConflictException(
                "Không thể xóa sách vì đã có lượt mượn tham chiếu đến sách.");
        }
        _db.Books.Remove(book);
        await _db.SaveChangesAsync();
    }

    private async Task<BookResponse> MapBookAsync(Book book)
    {
        await _db.Entry(book).Reference(item => item.Category).LoadAsync();
        return new BookResponse(book.Id, book.Title, book.Author,
            book.TotalCopies, book.AvailableCopies,
            book.CategoryId, book.Category.Name);
    }
}
