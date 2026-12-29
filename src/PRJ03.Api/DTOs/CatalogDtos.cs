using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.DTOs;

public record CategoryRequest(
    [Required(ErrorMessage = "Tên danh mục không được để trống.")]
    [StringLength(200, ErrorMessage = "Tên danh mục không được vượt quá 200 ký tự.")]
    string Name);

public record CategoryResponse(int Id, string Name);

public record BookRequest(
    [Required(ErrorMessage = "Tên sách không được để trống.")]
    [StringLength(300, ErrorMessage = "Tên sách không được vượt quá 300 ký tự.")]
    string Title,
    [Required(ErrorMessage = "Tên tác giả không được để trống.")]
    [StringLength(200, ErrorMessage = "Tên tác giả không được vượt quá 200 ký tự.")]
    string Author,
    [Range(1, int.MaxValue, ErrorMessage = "Tổng số bản phải lớn hơn hoặc bằng 1.")]
    int TotalCopies,
    [Range(1, int.MaxValue, ErrorMessage = "ID danh mục phải lớn hơn hoặc bằng 1.")]
    int CategoryId);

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
