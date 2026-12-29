using System.Data;
using Microsoft.EntityFrameworkCore;
using PRJ03.Api.Data;
using PRJ03.Api.DTOs;
using PRJ03.Api.Exceptions;
using PRJ03.Api.Models;

namespace PRJ03.Api.Services;

public class LoanService : ILoanService
{
    private readonly LibraryDbContext _db;
    private readonly ILogger<LoanService> _logger;
    private readonly TimeProvider _timeProvider;

    public LoanService(
        LibraryDbContext db,
        ILogger<LoanService> logger,
        TimeProvider timeProvider)
    {
        _db = db;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task<LoanResponse> BorrowAsync(CreateLoanRequest request)
    {
        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : null;
        try
        {
            var member = await _db.Users
                .FirstOrDefaultAsync(item => item.Id == request.MemberId)
                ?? throw new NotFoundException("Không tìm thấy thành viên.");
            if (member.Role != UserRole.Member)
            {
                throw new BusinessRuleException(
                    "Tài khoản được chọn không phải là thành viên.");
            }

            var book = await _db.Books
                .FirstOrDefaultAsync(item => item.Id == request.BookId)
                ?? throw new NotFoundException("Không tìm thấy sách.");

            var activeCount = await _db.Loans.CountAsync(item =>
                item.MemberId == member.Id &&
                item.Status == LoanStatus.Borrowed);
            if (activeCount >= 3)
            {
                _logger.LogWarning(
                    "Borrow rejected: MemberId={MemberId} active loans={ActiveCount}",
                    member.Id, activeCount);
                throw new BusinessRuleException(
                    "Thành viên đã đạt tối đa 3 lượt mượn chưa trả.");
            }
            if (book.AvailableCopies <= 0)
            {
                _logger.LogWarning(
                    "Borrow rejected: BookId={BookId} no copies available",
                    book.Id);
                throw new BusinessRuleException(
                    "Sách hiện không còn bản khả dụng.");
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var loan = new Loan
            {
                BookId = book.Id,
                MemberId = member.Id,
                BorrowDate = now,
                DueDate = now.AddDays(14),
                Status = LoanStatus.Borrowed
            };
            book.AvailableCopies--;
            _db.Loans.Add(loan);
            await _db.SaveChangesAsync();
            if (transaction is not null)
            {
                await transaction.CommitAsync();
            }
            return await MapLoanAsync(loan);
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync();
            }
            throw;
        }
    }

    public async Task<LoanResponse> ReturnAsync(int loanId)
    {
        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : null;
        try
        {
            var loan = await _db.Loans
                .Include(item => item.Book)
                .Include(item => item.Member)
                .FirstOrDefaultAsync(item => item.Id == loanId)
                ?? throw new NotFoundException("Không tìm thấy lượt mượn.");

            if (loan.Status != LoanStatus.Borrowed)
            {
                _logger.LogWarning(
                    "Repeated return rejected: LoanId={LoanId} Status={Status}",
                    loan.Id, loan.Status);
                throw new BusinessRuleException(
                    "Chỉ có thể trả lượt mượn đang ở trạng thái Borrowed.");
            }

            loan.Status = LoanStatus.Returned;
            loan.ReturnDate = _timeProvider.GetUtcNow().UtcDateTime;
            loan.Book.AvailableCopies++;
            if (loan.Book.AvailableCopies > loan.Book.TotalCopies)
            {
                throw new BusinessRuleException(
                    "Số bản khả dụng không thể vượt quá tổng số bản.");
            }

            await _db.SaveChangesAsync();
            if (transaction is not null)
            {
                await transaction.CommitAsync();
            }
            return await MapLoanAsync(loan);
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync();
            }
            throw;
        }
    }

    public async Task<IReadOnlyList<LoanResponse>> GetAllAsync()
    {
        var loans = await _db.Loans
            .Include(item => item.Book)
            .Include(item => item.Member)
            .AsNoTracking()
            .OrderByDescending(item => item.BorrowDate)
            .ToListAsync();
        return loans.Select(MapLoan).ToList();
    }

    public async Task<IReadOnlyList<LoanResponse>> GetHistoryForMemberAsync(int memberId)
    {
        var loans = await _db.Loans
            .Include(item => item.Book)
            .Include(item => item.Member)
            .AsNoTracking()
            .Where(item => item.MemberId == memberId)
            .OrderByDescending(item => item.BorrowDate)
            .ToListAsync();
        return loans.Select(MapLoan).ToList();
    }

    public async Task<IReadOnlyList<LoanStatsResponse>> GetBorrowedStatsAsync()
    {
        var stats = await _db.Loans
            .AsNoTracking()
            .Where(item => item.Status == LoanStatus.Borrowed)
            .GroupBy(item => new { item.BookId, item.Book.Title })
            .Select(group => new
            {
                BookId = group.Key.BookId,
                BookTitle = group.Key.Title,
                CurrentlyBorrowed = group.Count()
            })
            .OrderByDescending(item => item.CurrentlyBorrowed)
            .ThenBy(item => item.BookTitle)
            .ToListAsync();

        return stats.Select(item => new LoanStatsResponse(
            item.BookId,
            item.BookTitle,
            item.CurrentlyBorrowed)).ToList();
    }

    private async Task<LoanResponse> MapLoanAsync(Loan loan)
    {
        await _db.Entry(loan).Reference(item => item.Book).LoadAsync();
        await _db.Entry(loan).Reference(item => item.Member).LoadAsync();
        return MapLoan(loan);
    }

    private LoanResponse MapLoan(Loan loan)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var isOverdue = loan.Status == LoanStatus.Borrowed &&
                        now.Date > loan.DueDate.Date;
        return new LoanResponse(
            loan.Id,
            loan.BookId,
            loan.Book.Title,
            loan.MemberId,
            loan.Member.FullName,
            loan.BorrowDate,
            loan.DueDate,
            loan.ReturnDate,
            loan.Status.ToString(),
            isOverdue);
    }
}
