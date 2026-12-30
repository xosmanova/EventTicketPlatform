using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class AccountService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    EmailNotifications emails,
    EmailCooldown emailCooldown) : IAccountService
{
    private const string ConfirmationEmail = "confirm";
    private const string PasswordResetEmail = "reset";

    public async Task<OperationResult> RegisterAsync(RegisterViewModel model)
    {
        var email = model.Email.Trim();
        var user = new AppUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            PreferredLanguage = CurrentLanguage.Code
        };

        // One transaction, so an account can never exist without its role.
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            var result = await userManager.CreateAsync(user, model.Password);
            if (result.Succeeded)
            {
                result = await userManager.AddToRoleAsync(user, RoleNames.User);
            }

            if (!result.Succeeded)
            {
                return OperationResult.Failure(result.Errors.Select(ToMessage).ToArray());
            }

            await transaction.CommitAsync();
        }

        emailCooldown.TryStart(ConfirmationEmail, user.Id);
        await emails.ConfirmEmailAsync(user);

        await signInManager.SignInAsync(user, isPersistent: false);
        return OperationResult.Success();
    }

    public async Task<OperationResult<string>> LoginAsync(LoginViewModel model)
    {
        // The user name is always the email address.
        var result = await signInManager.PasswordSignInAsync(
            model.Email.Trim(), model.Password, model.RememberMe, lockoutOnFailure: true);

        var user = await userManager.FindByNameAsync(model.Email.Trim());

        return result.Succeeded
            ? OperationResult<string>.Success(user!.PreferredLanguage)
            : OperationResult<string>.Failure(LoginErrors.GetMessage(result, user));
    }

    public Task LogoutAsync() => signInManager.SignOutAsync();

    public Task<bool> IsEmailConfirmedAsync(string userId) =>
        db.Users.AnyAsync(u => u.Id == userId && u.EmailConfirmed);

    public async Task<OperationResult> ResendConfirmationAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return OperationResult.NotFound();
        }

        if (user.EmailConfirmed)
        {
            return OperationResult.Failure("Your email address is already confirmed.");
        }

        if (!emailCooldown.TryStart(ConfirmationEmail, user.Id))
        {
            return OperationResult.Failure(
                "We sent you an email less than a minute ago. Check your inbox and spam folder before you ask for another one.");
        }

        await emails.ConfirmEmailAsync(user);
        return OperationResult.Success();
    }

    public async Task<OperationResult> ConfirmEmailAsync(string userId, string token)
    {
        var user = await userManager.FindByIdAsync(userId);
        return user is not null && (await userManager.ConfirmEmailAsync(user, token)).Succeeded
            ? OperationResult.Success()
            : OperationResult.Failure("This confirmation link is not valid or has expired.");
    }

    public async Task SendPasswordResetAsync(ForgotPasswordViewModel model)
    {
        var user = await userManager.FindByNameAsync(model.Email.Trim());
        if (user is not null && emailCooldown.TryStart(PasswordResetEmail, user.Id))
        {
            await emails.ResetPasswordAsync(user);
        }
    }

    public async Task<OperationResult> ResetPasswordAsync(ResetPasswordViewModel model)
    {
        const string invalidLink = "This link is not valid or has expired. Ask for a new one.";

        var user = await userManager.FindByIdAsync(model.UserId);
        if (user is null)
        {
            return OperationResult.Failure(invalidLink);
        }

        // Also ends all sessions of the user, because it changes the security stamp.
        var result = await userManager.ResetPasswordAsync(user, model.Token, model.NewPassword);
        if (!result.Succeeded)
        {
            return OperationResult.Failure(result.Errors
                .Select(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken) ? invalidLink : e.Description)
                .ToArray());
        }

        // Failed attempts with the old password no longer matter. A lock set by an admin stays.
        if (user.LockoutEnd != DateTimeOffset.MaxValue)
        {
            await userManager.SetLockoutEndDateAsync(user, null);
            await userManager.ResetAccessFailedCountAsync(user);
        }

        return OperationResult.Success();
    }

    private static string ToMessage(IdentityError error) =>
        error.Code == nameof(IdentityErrorDescriber.DuplicateUserName)
            ? "An account with this email already exists."
            : error.Description;
}
