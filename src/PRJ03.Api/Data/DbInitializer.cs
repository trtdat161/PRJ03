
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PRJ03.Api.Models;

namespace PRJ03.Api.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(
        IServiceProvider services,
        ILoggerFactory loggerFactory)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var logger = loggerFactory.CreateLogger("DatabaseInitializer");

        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync();
        }

        var hasher = new PasswordHasher<User>();

        var demoUsers = new[]
        {
            new User
            {
                Username = "librarian",
                FullName = "Demo Librarian",
                Role = UserRole.Librarian
            },
            new User
            {
                Username = "member",
                FullName = "Demo Member",
                Role = UserRole.Member
            },
            new User
            {
                Username = "member2",
                FullName = "Demo Member 2",
                Role = UserRole.Member
            }
        };

        foreach (var user in demoUsers)
        {
            var exists = await db.Users
                .AnyAsync(u => u.Username == user.Username);

            if (exists)
            {
                continue;
            }

            var password = user.Username switch
            {
                "librarian" => "Librarian123!",
                "member" => "Member123!",
                "member2" => "Member2123!",
                _ => throw new InvalidOperationException("Unknown demo user.")
            };

            user.PasswordHash = hasher.HashPassword(user, password);

            db.Users.Add(user);

            logger.LogInformation(
                "Seeded demo account: {Username}, Role: {Role}",
                user.Username,
                user.Role);
        }

        await db.SaveChangesAsync();
    }
}
