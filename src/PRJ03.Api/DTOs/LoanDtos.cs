using System.ComponentModel.DataAnnotations;

namespace PRJ03.Api.DTOs;

public record CreateLoanRequest(
    [Range(1, int.MaxValue)] int MemberId,
    [Range(1, int.MaxValue)] int BookId);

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
