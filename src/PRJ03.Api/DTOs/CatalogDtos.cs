using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.DTOs;

public record CategoryRequest(
    [Required] [StringLength(200)] string Name);

public record CategoryResponse(int Id, string Name);

public record BookRequest(
    [Required] [StringLength(300)] string Title,
    [Required] [StringLength(200)] string Author,
    [Range(1, int.MaxValue)] int TotalCopies,
    [Range(1, int.MaxValue)] int CategoryId);

public record BookResponse(
    int Id,
    string Title,
    string Author,
    int TotalCopies,
    int AvailableCopies,
    int CategoryId,
    string CategoryName);

public record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);
