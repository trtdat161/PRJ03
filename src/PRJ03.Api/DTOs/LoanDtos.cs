using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.DTOs;

public record CreateLoanRequest(
    [Range(1, int.MaxValue, ErrorMessage = "ID thành viên phải lớn hơn hoặc bằng 1.")]
    int MemberId,
    [Range(1, int.MaxValue, ErrorMessage = "ID sách phải lớn hơn hoặc bằng 1.")]
    int BookId);

public record LoanResponse(
    int Id,
    int BookId,
    string BookTitle,
    int MemberId,
    string MemberName,
    DateTime BorrowDate,
    DateTime DueDate,
    DateTime? ReturnDate,
    string Status,
    bool IsOverdue);

public record LoanStatsResponse(
    int BookId,
    string BookTitle,
    int CurrentlyBorrowed);
