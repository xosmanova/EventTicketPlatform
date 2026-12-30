using EventTicket.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

/// <summary>The messages for failed logins, shared by the website and the API.</summary>
internal static class LoginErrors
{
    public static string GetMessage(IStringLocalizer texts, SignInResult result, AppUser? user)
    {
        if (!result.IsLockedOut)
        {
            return texts["The email or password is incorrect."];
        }

        // Admins lock accounts without an end date; failed attempts only lock them for a few minutes.
        return user?.LockoutEnd == DateTimeOffset.MaxValue
            ? texts["This account has been locked by an administrator."]
            : texts["Too many failed attempts. Please try again in a few minutes."];
    }
}
