using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using EventTicket.Domain.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

namespace EventTicket.Infrastructure.Authentication;

/// <summary>
/// Checks every API request against the database, because a JWT itself stays valid until it expires.
/// Locked users are refused at once, and so are tokens issued before a role change or lock.
/// </summary>
internal static class JwtUserValidator
{
    public const string StampClaim = "stamp";

    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();

        var userId = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var user = userId is null ? null : await userManager.FindByIdAsync(userId);

        if (user is null
            || await userManager.IsLockedOutAsync(user)
            || context.Principal!.FindFirstValue(StampClaim) != HashStamp(user))
        {
            context.Fail("The token is no longer valid.");
            return;
        }

        // Roles come from the database, not from the token, so they are always current.
        var roles = await userManager.GetRolesAsync(user);
        var claims = roles.Select(role => new Claim(ClaimTypes.Role, role))
            .Append(new Claim(ClaimTypes.NameIdentifier, user.Id))
            .Append(new Claim(ClaimTypes.Name, user.UserName!));

        context.Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, JwtBearerDefaults.AuthenticationScheme));
    }

    /// <summary>
    /// The security stamp changes when an admin changes the role or locks the account, and when the user
    /// changes the password. It is hashed because anyone who has the token can read its contents.
    /// </summary>
    public static string HashStamp(AppUser user) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user.SecurityStamp ?? string.Empty)));
}
