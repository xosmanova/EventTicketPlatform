using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class AdminUserService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    TimeProvider timeProvider,
    IStringLocalizer<Texts> texts) : IAdminUserService
{
    private const int PageSize = 20;

    public Task<PagedResult<AdminUserViewModel>> GetUsersAsync(string? search, int pageNumber)
    {
        var now = timeProvider.GetUtcNow();
        var users = db.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            users = users.Where(u => u.FullName.Contains(search) || u.Email!.Contains(search));
        }

        return users
            .OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Select(u => new AdminUserViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                Role = db.UserRoles
                    .Where(ur => ur.UserId == u.Id)
                    .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
                    .FirstOrDefault(),
                CreatedAt = u.CreatedAt.AddHours(BakuTime.UtcOffsetHours),
                IsLocked = u.LockoutEnd > now
            })
            .ToPagedResultAsync(pageNumber, PageSize);
    }

    public async Task<OperationResult> ChangeRoleAsync(string currentAdminId, string userId, string? role)
    {
        if (userId == currentAdminId)
        {
            return OperationResult.Failure(texts["You cannot change your own role."]);
        }

        if (role is not (RoleNames.Admin or RoleNames.Manager or RoleNames.User))
        {
            return OperationResult.Failure(texts["Choose a valid role."]);
        }

        return await UpdateUserAsync(userId, async user =>
        {
            var result = await userManager.RemoveFromRolesAsync(user, await userManager.GetRolesAsync(user));
            return result.Succeeded ? await userManager.AddToRoleAsync(user, role) : result;
        });
    }

    public async Task<OperationResult> LockAsync(string currentAdminId, string userId)
    {
        if (userId == currentAdminId)
        {
            return OperationResult.Failure(texts["You cannot lock your own account."]);
        }

        return await UpdateUserAsync(userId, async user =>
        {
            var result = await userManager.SetLockoutEnabledAsync(user, true);
            return result.Succeeded
                ? await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue)
                : result;
        });
    }

    public Task<OperationResult> UnlockAsync(string userId) =>
        UpdateUserAsync(userId, async user =>
        {
            var result = await userManager.SetLockoutEndDateAsync(user, null);
            return result.Succeeded ? await userManager.ResetAccessFailedCountAsync(user) : result;
        });

    private async Task<OperationResult> UpdateUserAsync(string userId, Func<AppUser, Task<IdentityResult>> update)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return OperationResult.NotFound();
        }

        var result = await update(user);
        if (result.Succeeded)
        {
            // Ends the user's current sessions, so the change also applies where they are already logged in.
            result = await userManager.UpdateSecurityStampAsync(user);
        }

        if (!result.Succeeded)
        {
            return OperationResult.Failure(result.Errors.Select(e => e.Description).ToArray());
        }

        await transaction.CommitAsync();
        return OperationResult.Success();
    }
}
