using EventTicket.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace EventTicket.Infrastructure.Services;

/// <summary>The messages for failed logins, shared by the website and the API.</summary>
internal static class LoginErrors
{
    public static string GetMessage(SignInResult result, AppUser? user)
    {
        if (!result.IsLockedOut)
        {
            return "The email or password is incorrect.";
        }

        // Admins lock accounts without an end date; failed attempts only lock them for a few minutes.
        return user?.LockoutEnd == DateTimeOffset.MaxValue
            ? "This account has been locked by an administrator."
            : "Too many failed attempts. Please try again in a few minutes.";
    }
}
