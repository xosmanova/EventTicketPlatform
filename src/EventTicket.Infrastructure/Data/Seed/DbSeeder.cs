using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EventTicket.Infrastructure.Data.Seed;

/// <summary>
/// Applies migrations and creates the roles in every environment.
/// Demo users and content are added only in Development, and only to an empty database.
/// </summary>
public class DbSeeder(
    AppDbContext db,
    UserManager<AppUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<DbSeeder> logger)
{
    private const string PasswordKey = "Seed:DefaultPassword";

    public async Task SeedAsync()
    {
        await db.Database.MigrateAsync();
        await SeedRolesAsync();

        if (!environment.IsDevelopment())
        {
            return;
        }

        if (await HasDataAsync())
        {
            logger.LogInformation("Database already contains data; skipping demo data.");
            return;
        }

        await SeedDemoDataAsync();
    }

    private async Task SeedRolesAsync()
    {
        foreach (var role in new[] { RoleNames.Admin, RoleNames.Manager, RoleNames.User })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(role)), $"create role {role}");
            }
        }
    }

    private async Task<bool> HasDataAsync() =>
        await db.Users.AnyAsync()
        || await db.Categories.AnyAsync()
        || await db.Venues.AnyAsync()
        || await db.Events.AnyAsync()
        || await db.Orders.AnyAsync();

    private async Task SeedDemoDataAsync()
    {
        var password = configuration[PasswordKey];
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                $"'{PasswordKey}' is not configured, so the demo users cannot be created. Set it with: " +
                $"dotnet user-secrets set \"{PasswordKey}\" \"<password>\" --project src/EventTicket.Web");
        }

        // One transaction, so a failure never leaves a half-seeded database that later runs would skip.
        await using var transaction = await db.Database.BeginTransactionAsync();

        var today = DateTime.UtcNow.Date;

        foreach (var (user, role) in DemoData.CreateUsers(today))
        {
            EnsureSucceeded(await userManager.CreateAsync(user, password), $"create user {user.Email}");
            EnsureSucceeded(await userManager.AddToRoleAsync(user, role), $"add {user.Email} to role {role}");
        }

        var managers = await GetUsersAsync(RoleNames.Manager);
        var customers = await GetUsersAsync(RoleNames.User);

        var events = DemoData.CreateEvents(managers, today);
        db.Events.AddRange(events);
        db.EventSeatRows.AddRange(DemoData.CreateSeatRows(events));
        db.Orders.AddRange(DemoData.CreateOrders(events, customers, today));
        db.Reviews.AddRange(DemoData.CreateReviews(events, customers));
        await db.SaveChangesAsync();

        await transaction.CommitAsync();
        logger.LogInformation("Demo data created.");
    }

    private async Task<List<AppUser>> GetUsersAsync(string role) =>
        (await userManager.GetUsersInRoleAsync(role)).OrderBy(u => u.Email).ToList();

    private static void EnsureSucceeded(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Seeding failed to {action}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
        }
    }
}
