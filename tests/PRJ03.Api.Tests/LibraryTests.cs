using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PRJ03.Api.Data;
using PRJ03.Api.DTOs;
using PRJ03.Api.Exceptions;
using PRJ03.Api.Models;
using PRJ03.Api.Services;

namespace PRJ03.Api.Tests;

public class LibraryTests
{
    [Fact]
    public async Task Borrow_DecreasesStockAndReturnsDueDate()
    {
        await using var db = CreateDb();
        var member = await SeedMemberAsync(db);
        var book = await SeedBookAsync(db, 2);
        var service = CreateLoanService(db);

        var loan = await service.BorrowAsync(new CreateLoanRequest(member.Id, book.Id));

        Assert.Equal(1, (await db.Books.FindAsync(book.Id))!.AvailableCopies);
        Assert.Equal(LoanStatus.Borrowed.ToString(), loan.Status);
        Assert.Equal(14, (loan.DueDate - loan.BorrowDate).Days);
    }

    [Fact]
    public async Task Borrow_IsRejectedWhenNoCopiesRemain()
    {
        await using var db = CreateDb();
        var member = await SeedMemberAsync(db);
        var book = await SeedBookAsync(db, 1);
        book.AvailableCopies = 0;
        await db.SaveChangesAsync();
        var service = CreateLoanService(db);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.BorrowAsync(new CreateLoanRequest(member.Id, book.Id)));
        Assert.Equal(0, (await db.Books.FindAsync(book.Id))!.AvailableCopies);
    }

    [Fact]
    public async Task ThirdActiveLoanIsAllowedAndFourthIsRejected()
    {
        await using var db = CreateDb();
        var member = await SeedMemberAsync(db);
        var books = new List<Book>();
        for (var i = 0; i < 4; i++)
        {
            books.Add(await SeedBookAsync(db, 1));
        }
        var service = CreateLoanService(db);

        await service.BorrowAsync(new CreateLoanRequest(member.Id, books[0].Id));
        await service.BorrowAsync(new CreateLoanRequest(member.Id, books[1].Id));
        await service.BorrowAsync(new CreateLoanRequest(member.Id, books[2].Id));

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.BorrowAsync(new CreateLoanRequest(member.Id, books[3].Id)));
        Assert.Equal(3, await db.Loans.CountAsync(item =>
            item.MemberId == member.Id && item.Status == LoanStatus.Borrowed));
    }

    [Fact]
    public async Task ReturnSucceedsOnceAndRepeatedReturnIsRejected()
    {
        await using var db = CreateDb();
        var member = await SeedMemberAsync(db);
        var book = await SeedBookAsync(db, 1);
        var service = CreateLoanService(db);
        var loan = await service.BorrowAsync(
            new CreateLoanRequest(member.Id, book.Id));

        var returned = await service.ReturnAsync(loan.Id);
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.ReturnAsync(loan.Id));

        Assert.Equal(LoanStatus.Returned.ToString(), returned.Status);
        Assert.Equal(1, (await db.Books.FindAsync(book.Id))!.AvailableCopies);
    }

    [Fact]
    public async Task SearchSupportsKeywordCombinedFiltersAndPagination()
    {
        await using var db = CreateDb();
        var categoryA = new Category { Name = "Fiction" };
        var categoryB = new Category { Name = "Science" };
        db.Categories.AddRange(categoryA, categoryB);
        await db.SaveChangesAsync();
        db.Books.AddRange(
            new Book
            {
                Title = "Clean Code",
                Author = "Robert Martin",
                TotalCopies = 2,
                AvailableCopies = 2,
                CategoryId = categoryA.Id
            },
            new Book
            {
                Title = "The Algorithm",
                Author = "Ada Author",
                TotalCopies = 1,
                AvailableCopies = 0,
                CategoryId = categoryB.Id
            });
        await db.SaveChangesAsync();
        var service = new CatalogService(db);

        var available = await service.SearchBooksAsync(
            null, categoryA.Id, "available", 1, 10);
        var noMatches = await service.SearchBooksAsync(
            "missing", null, null, 1, 10);
        var filtered = await service.SearchBooksAsync(
            "Ada", categoryB.Id, "unavailable", 1, 10);

        Assert.Single(available.Items);
        Assert.Empty(noMatches.Items);
        Assert.Single(filtered.Items);
    }

    [Fact]
    public async Task BorrowedStatsCountOnlyUnreturnedLoansPerBook()
    {
        await using var db = CreateDb();
        var member = await SeedMemberAsync(db);
        var book = await SeedBookAsync(db, 3);
        db.Loans.AddRange(
            new Loan
            {
                BookId = book.Id,
                MemberId = member.Id,
                BorrowDate = DateTime.UtcNow.AddDays(-20),
                DueDate = DateTime.UtcNow.AddDays(-6),
                Status = LoanStatus.Borrowed
            },
            new Loan
            {
                BookId = book.Id,
                MemberId = member.Id,
                BorrowDate = DateTime.UtcNow.AddDays(-30),
                DueDate = DateTime.UtcNow.AddDays(-16),
                ReturnDate = DateTime.UtcNow.AddDays(-15),
                Status = LoanStatus.Returned
            });
        await db.SaveChangesAsync();

        var stats = await CreateLoanService(db).GetBorrowedStatsAsync();

        var stat = Assert.Single(stats);
        Assert.Equal(book.Id, stat.BookId);
        Assert.Equal(1, stat.CurrentlyBorrowed);
    }

    [Fact]
    public async Task GetMembersReturnsOnlyMemberIdsAndNames()
    {
        await using var db = CreateDb();
        db.Users.AddRange(
            new User
            {
                Username = "librarian",
                PasswordHash = "not-returned",
                FullName = "Library Staff",
                Role = UserRole.Librarian
            },
            new User
            {
                Username = "member-b",
                PasswordHash = "not-returned",
                FullName = "Nguyen Van B",
                Role = UserRole.Member
            },
            new User
            {
                Username = "member-a",
                PasswordHash = "not-returned",
                FullName = "Nguyen Van A",
                Role = UserRole.Member
            });
        await db.SaveChangesAsync();

        var members = await new UserService(db).GetMembersAsync();

        Assert.Equal(2, members.Count);
        Assert.Equal("Nguyen Van A", members[0].FullName);
        Assert.Equal("Nguyen Van B", members[1].FullName);
        Assert.All(members, member => Assert.True(member.Id > 0));
        Assert.Equal(2, typeof(MemberOptionResponse).GetProperties().Length);
    }

    [Fact]
    public void LibrarianEndpointsUseLibrarianRoleAuthorization()
    {
        var categoryAuthorize = typeof(PRJ03.Api.Controllers.CategoriesController)
            .GetCustomAttribute<AuthorizeAttribute>();
        var borrowAuthorize = typeof(PRJ03.Api.Controllers.LoansController)
            .GetMethod(nameof(PRJ03.Api.Controllers.LoansController.Borrow))!
            .GetCustomAttribute<AuthorizeAttribute>();
        var memberMethodAuthorize = typeof(PRJ03.Api.Controllers.LoansController)
            .GetMethod(nameof(PRJ03.Api.Controllers.LoansController.GetMyHistory))!
            .GetCustomAttribute<AuthorizeAttribute>();
        var usersAuthorize = typeof(PRJ03.Api.Controllers.UsersController)
            .GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(categoryAuthorize);
        Assert.Equal("Librarian", categoryAuthorize!.Roles);
        Assert.NotNull(borrowAuthorize);
        Assert.Equal("Librarian", borrowAuthorize!.Roles);
        Assert.Equal("Member", memberMethodAuthorize!.Roles);
        Assert.NotNull(usersAuthorize);
        Assert.Equal("Librarian", usersAuthorize!.Roles);
    }

    private static LibraryDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<LibraryDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new LibraryDbContext(options);
        db.Database.EnsureCreated();
        return db;
    }

    private static LoanService CreateLoanService(LibraryDbContext db)
    {
        return new LoanService(
            db,
            NullLogger<LoanService>.Instance,
            TimeProvider.System);
    }

    private static async Task<User> SeedMemberAsync(LibraryDbContext db)
    {
        var member = new User
        {
            Username = "member-" + Guid.NewGuid(),
            PasswordHash = "test",
            FullName = "Test Member",
            Role = UserRole.Member
        };
        db.Users.Add(member);
        await db.SaveChangesAsync();
        return member;
    }

    private static async Task<Book> SeedBookAsync(
        LibraryDbContext db,
        int copies)
    {
        var category = new Category { Name = "Test-" + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var book = new Book
        {
            Title = "Test Book " + Guid.NewGuid(),
            Author = "Test Author",
            TotalCopies = copies,
            AvailableCopies = copies,
            CategoryId = category.Id
        };
        db.Books.Add(book);
        await db.SaveChangesAsync();
        return book;
    }
}
