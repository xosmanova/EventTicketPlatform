using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;

namespace EventTicket.Infrastructure.Services;

public class AccountService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager) : IAccountService
{
    public async Task<OperationResult> RegisterAsync(RegisterViewModel model)
    {
        var email = model.Email.Trim();
        var user = new AppUser { UserName = email, Email = email, FullName = model.FullName.Trim() };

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

        await signInManager.SignInAsync(user, isPersistent: false);
        return OperationResult.Success();
    }

    public async Task<OperationResult> LoginAsync(LoginViewModel model)
    {
        // The user name is always the email address.
        var result = await signInManager.PasswordSignInAsync(
            model.Email.Trim(), model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            return OperationResult.Success();
        }

        if (!result.IsLockedOut)
        {
            return OperationResult.Failure("The email or password is incorrect.");
        }

        // Admins lock accounts without an end date; failed attempts only lock them for a few minutes.
        var user = await userManager.FindByNameAsync(model.Email.Trim());
        return OperationResult.Failure(user?.LockoutEnd == DateTimeOffset.MaxValue
            ? "This account has been locked by an administrator."
            : "Too many failed attempts. Please try again in a few minutes.");
    }

    public Task LogoutAsync() => signInManager.SignOutAsync();

    private static string ToMessage(IdentityError error) =>
        error.Code == nameof(IdentityErrorDescriber.DuplicateUserName)
            ? "An account with this email already exists."
            : error.Description;
}
