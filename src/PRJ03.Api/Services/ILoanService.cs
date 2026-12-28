using PRJ03.Api.DTOs;

namespace PRJ03.Api.Services;

public interface ILoanService
{
    Task<LoanResponse> BorrowAsync(CreateLoanRequest request);
    Task<LoanResponse> ReturnAsync(int loanId);
    Task<IReadOnlyList<LoanResponse>> GetAllAsync();
    Task<IReadOnlyList<LoanResponse>> GetHistoryForMemberAsync(int memberId);
    Task<IReadOnlyList<LoanStatsResponse>> GetBorrowedStatsAsync();
}
