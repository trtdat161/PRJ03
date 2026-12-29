using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PRJ03.Api.Data;
using PRJ03.Api.DTOs;
using PRJ03.Api.Models;

namespace PRJ03.Api.Tests;

public class LibraryApiIntegrationTests
{
    [Fact]
    public async Task LibrarianEndpointsRequireAuthenticationAndLibrarianRole()
    {
        await using var factory = new LibraryApiFactory();
        using var client = factory.CreateClient();
        await SeedUserAsync(factory, UserRole.Member, "member-password");

        var anonymousResponse = await client.GetAsync("/api/categories");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        await LoginAsAsync(client, "test-member", "member-password");
        var memberResponse = await client.GetAsync("/api/categories");

        Assert.Equal(HttpStatusCode.Forbidden, memberResponse.StatusCode);
    }

    [Fact]
    public async Task LoginRejectsInvalidPasswordOverHttp()
    {
        await using var factory = new LibraryApiFactory();
        using var client = factory.CreateClient();
        await SeedUserAsync(factory, UserRole.Member, "correct-password");

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("test-member", "incorrect-password"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("Tên đăng nhập hoặc mật khẩu không chính xác.", error.Message);
    }

    [Fact]
    public async Task LibrarianCanCreateCategoryAndRejectedRequestsDoNotPersist()
    {
        await using var factory = new LibraryApiFactory();
        using var client = factory.CreateClient();
        await SeedUserAsync(factory, UserRole.Librarian, "librarian-password");
        await LoginAsAsync(client, "test-librarian", "librarian-password");

        var createResponse = await client.PostAsJsonAsync(
            "/api/categories",
            new CategoryRequest("  Fiction  "));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createdCategory =
            await createResponse.Content.ReadFromJsonAsync<CategoryResponse>();
        Assert.NotNull(createdCategory);
        Assert.Equal("Fiction", createdCategory.Name);

        var duplicateResponse = await client.PostAsJsonAsync(
            "/api/categories",
            new CategoryRequest(" Fiction "));
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        var invalidResponse = await client.PostAsJsonAsync(
            "/api/categories",
            new CategoryRequest(" "));
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        var invalidError = await invalidResponse.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(invalidError);
        Assert.Equal("Dữ liệu đầu vào không hợp lệ.", invalidError.Message);
        Assert.Contains(
            "Tên danh mục không được để trống.",
            invalidError.Errors!["Name"]);

        var malformedResponse = await client.PostAsync(
            "/api/books",
            new StringContent(
                """{"title":"Test","author":"Test","totalCopies":"sai","categoryId":1}""",
                Encoding.UTF8,
                "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformedResponse.StatusCode);
        var malformedError = await malformedResponse.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(malformedError);
        Assert.Contains(
            "Dữ liệu JSON không đúng định dạng hoặc kiểu dữ liệu.",
            malformedError.Errors!.Values.SelectMany(messages => messages));

        var invalidPageResponse = await client.GetAsync("/api/books?page=sai");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPageResponse.StatusCode);
        var invalidPageError =
            await invalidPageResponse.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(invalidPageError);
        Assert.Contains(
            "không hợp lệ",
            string.Join(" ", invalidPageError.Errors!.Values.SelectMany(messages => messages)));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var categories = await db.Categories.ToListAsync();
        var persistedCategory = Assert.Single(categories);
        Assert.Equal("Fiction", persistedCategory.Name);
        Assert.Equal(createdCategory.Id, persistedCategory.Id);
    }

    [Fact]
    public async Task LibrarianCanUpdateCategoryAndRejectedRequestsDoNotPersist()
    {
        await using var factory = new LibraryApiFactory();
        using var client = factory.CreateClient();
        await SeedUserAsync(factory, UserRole.Librarian, "librarian-password");
        await LoginAsAsync(client, "test-librarian", "librarian-password");

        int categoryId;
        int duplicateCategoryId;
        await using (var seedScope = factory.Services.CreateAsyncScope())
        {
            var seedDb =
                seedScope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var category = new Category { Name = "Original" };
            var duplicateCategory = new Category { Name = "Existing" };
            seedDb.Categories.AddRange(category, duplicateCategory);
            await seedDb.SaveChangesAsync();
            categoryId = category.Id;
            duplicateCategoryId = duplicateCategory.Id;
        }

        var updateResponse = await client.PutAsJsonAsync(
            $"/api/categories/{categoryId}",
            new CategoryRequest("  Updated  "));
        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);

        var duplicateResponse = await client.PutAsJsonAsync(
            $"/api/categories/{categoryId}",
            new CategoryRequest(" Existing "));
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        var invalidResponse = await client.PutAsJsonAsync(
            $"/api/categories/{categoryId}",
            new CategoryRequest(" "));
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        var missingCategoryResponse = await client.PutAsJsonAsync(
            "/api/categories/2147483647",
            new CategoryRequest("Missing target"));
        Assert.Equal(HttpStatusCode.NotFound, missingCategoryResponse.StatusCode);

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        Assert.Equal("Updated", (await verifyDb.Categories.FindAsync(categoryId))!.Name);
        Assert.Equal(
            "Existing",
            (await verifyDb.Categories.FindAsync(duplicateCategoryId))!.Name);
    }

    [Fact]
    public async Task LibrarianCanBorrowAndReturnBookAndChangesPersist()
    {
        await using var factory = new LibraryApiFactory();
        using var client = factory.CreateClient();
        var (memberId, bookId) = await SeedBorrowScenarioAsync(factory, copies: 1);
        await LoginAsAsync(client, "test-librarian", "librarian-password");

        var borrowResponse = await client.PostAsJsonAsync(
            "/api/loans",
            new CreateLoanRequest(memberId, bookId));
        Assert.Equal(HttpStatusCode.Created, borrowResponse.StatusCode);
        var borrowedLoan = await borrowResponse.Content.ReadFromJsonAsync<LoanResponse>();
        Assert.NotNull(borrowedLoan);
        Assert.Equal("Borrowed", borrowedLoan.Status);
        Assert.Equal(14, (borrowedLoan.DueDate - borrowedLoan.BorrowDate).Days);

        var returnedResponse = await client.PostAsync(
            $"/api/loans/{borrowedLoan.Id}/return",
            content: null);
        Assert.Equal(HttpStatusCode.OK, returnedResponse.StatusCode);
        var returnedLoan = await returnedResponse.Content.ReadFromJsonAsync<LoanResponse>();

        Assert.NotNull(returnedLoan);
        Assert.Equal("Returned", returnedLoan.Status);
        Assert.NotNull(returnedLoan.ReturnDate);

        var bookResponse = await client.GetAsync($"/api/books/{bookId}");
        bookResponse.EnsureSuccessStatusCode();
        var book = await bookResponse.Content.ReadFromJsonAsync<BookResponse>();
        Assert.NotNull(book);
        Assert.Equal(1, book.AvailableCopies);
    }

    [Fact]
    public async Task BorrowingFourthActiveLoanReturnsBadRequest()
    {
        await using var factory = new LibraryApiFactory();
        using var client = factory.CreateClient();
        var (memberId, bookIds) = await SeedMultipleBooksAsync(factory, count: 4);
        await LoginAsAsync(client, "test-librarian", "librarian-password");

        foreach (var bookId in bookIds.Take(3))
        {
            var response = await client.PostAsJsonAsync(
                "/api/loans",
                new CreateLoanRequest(memberId, bookId));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        var rejectedResponse = await client.PostAsJsonAsync(
            "/api/loans",
            new CreateLoanRequest(memberId, bookIds[3]));
        var error = await rejectedResponse.Content.ReadFromJsonAsync<ApiError>();

        Assert.Equal(HttpStatusCode.BadRequest, rejectedResponse.StatusCode);
        Assert.NotNull(error);
        Assert.Contains("tối đa 3 lượt mượn chưa trả", error.Message);
    }

    private static async Task SeedUserAsync(
        LibraryApiFactory factory,
        UserRole role,
        string password)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var username = role == UserRole.Librarian ? "test-librarian" : "test-member";
        var user = new User
        {
            Username = username,
            FullName = "Integration Test User",
            Role = role
        };
        user.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<User>()
            .HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }

    private static async Task<(int MemberId, int BookId)> SeedBorrowScenarioAsync(
        LibraryApiFactory factory,
        int copies)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var (member, _) = await SeedUsersAsync(db);
        var category = new Category { Name = "Integration-" + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var book = new Book
        {
            Title = "Integration Book",
            Author = "Integration Author",
            TotalCopies = copies,
            AvailableCopies = copies,
            CategoryId = category.Id
        };
        db.Books.Add(book);
        await db.SaveChangesAsync();
        return (member.Id, book.Id);
    }

    private static async Task<(int MemberId, int[] BookIds)> SeedMultipleBooksAsync(
        LibraryApiFactory factory,
        int count)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var (member, _) = await SeedUsersAsync(db);
        var category = new Category { Name = "Integration-" + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var books = Enumerable.Range(0, count)
            .Select(index => new Book
            {
                Title = $"Integration Book {index}",
                Author = "Integration Author",
                TotalCopies = 1,
                AvailableCopies = 1,
                CategoryId = category.Id
            })
            .ToArray();
        db.Books.AddRange(books);
        await db.SaveChangesAsync();
        return (member.Id, books.Select(book => book.Id).ToArray());
    }

    private static async Task<(User Member, User Librarian)> SeedUsersAsync(
        LibraryDbContext db)
    {
        var member = CreateUser("test-member", UserRole.Member, "member-password");
        var librarian = CreateUser(
            "test-librarian",
            UserRole.Librarian,
            "librarian-password");
        db.Users.AddRange(member, librarian);
        await db.SaveChangesAsync();
        return (member, librarian);
    }

    private static User CreateUser(string username, UserRole role, string password)
    {
        var user = new User
        {
            Username = username,
            FullName = "Integration Test User",
            Role = role
        };
        user.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<User>()
            .HashPassword(user, password);
        return user;
    }

    private static async Task LoginAsAsync(
        HttpClient client,
        string username,
        string password)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(username, password));
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.Token);
    }

    private sealed record ApiError(
        bool Success,
        string Message,
        Dictionary<string, string[]>? Errors = null);
}

internal sealed class LibraryApiFactory : WebApplicationFactory<global::Program>
{
    private const string TestJwtKey =
        "integration-test-key-with-more-than-thirty-two-characters";
    private const string TestJwtIssuer = "PRJ03.Api.Tests";
    private const string TestJwtAudience = "PRJ03.Api.Tests";
    private readonly string _databaseName = "PRJ03-Integration-" + Guid.NewGuid();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = TestJwtKey,
                ["Jwt:Issuer"] = TestJwtIssuer,
                ["Jwt:Audience"] = TestJwtAudience,
                ["Jwt:ExpireMinutes"] = "60"
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IConfigureOptions<JwtBearerOptions>>();
            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                .Configure(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidIssuer = TestJwtIssuer,
                        ValidAudience = TestJwtAudience,
                        IssuerSigningKey = new SymmetricSecurityKey(
                            Encoding.UTF8.GetBytes(TestJwtKey)),
                        ClockSkew = TimeSpan.Zero
                    };
                });
            services.RemoveAll<DbContextOptions<LibraryDbContext>>();
            services.RemoveAll<LibraryDbContext>();
            services.AddDbContext<LibraryDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));
        });
    }
}
