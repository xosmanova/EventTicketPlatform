using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class ProfileService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager) : IProfileService
{
    public async Task<ProfileViewModel?> GetProfileAsync(string userId)
    {
        var user = await db.Users
            .Where(u => u.Id == userId)
            .Select(u => new { u.Email, u.EmailConfirmed, u.FullName })
            .SingleOrDefaultAsync();

        if (user is null)
        {
            return null;
        }

        var orders = await db.Orders
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Select(o => new MyOrderViewModel
            {
                Id = o.Id,
                EventTitles = o.Tickets.Select(t => t.TicketType.Event.Title).Distinct().ToList(),
                TotalPrice = o.TotalPrice,
                Status = o.Status,
                CreatedAt = o.CreatedAt.AddHours(BakuTime.UtcOffsetHours)
            })
            .ToListAsync();

        return new ProfileViewModel
        {
            Email = user.Email,
            IsEmailConfirmed = user.EmailConfirmed,
            Form = new ProfileFormViewModel { FullName = user.FullName },
            Orders = orders
        };
    }

    public async Task<OperationResult> UpdateAsync(string userId, ProfileFormViewModel form)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return OperationResult.NotFound();
        }

        user.FullName = form.FullName.Trim();
        return ToOperationResult(await userManager.UpdateAsync(user));
    }

    public Task SetLanguageAsync(string userId, string language) =>
        db.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredLanguage, language));

    public async Task<OperationResult> ChangePasswordAsync(string userId, ChangePasswordViewModel model)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return OperationResult.NotFound();
        }

        var result = await userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (result.Succeeded)
        {
            // The new password changed the security stamp, which ends every session. Renew the current one.
            await signInManager.RefreshSignInAsync(user);
        }

        return ToOperationResult(result);
    }

    private static OperationResult ToOperationResult(IdentityResult result) =>
        result.Succeeded
            ? OperationResult.Success()
            : OperationResult.Failure(result.Errors.Select(ToMessage).ToArray());

    private static string ToMessage(IdentityError error) =>
        error.Code == nameof(IdentityErrorDescriber.PasswordMismatch)
            ? "The current password is incorrect."
            : error.Description;
}
