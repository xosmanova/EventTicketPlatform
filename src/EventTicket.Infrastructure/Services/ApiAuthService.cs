using System.Security.Claims;
using EventTicket.Application.Common;
using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EventTicket.Infrastructure.Services;

public class ApiAuthService(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider,
    IStringLocalizer<Texts> texts) : IApiAuthService
{
    public async Task<OperationResult<TokenDto>> LoginAsync(LoginRequestDto request)
    {
        var user = await userManager.FindByNameAsync(request.Email.Trim());

        // Unlike PasswordSignInAsync, this checks the password and counts failures without creating a cookie.
        var result = user is null
            ? SignInResult.Failed
            : await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);

        return user is not null && result.Succeeded
            ? OperationResult<TokenDto>.Success(CreateToken(user, await userManager.GetRolesAsync(user)))
            : OperationResult<TokenDto>.Failure(LoginErrors.GetMessage(texts, result, user));
    }

    private TokenDto CreateToken(AppUser user, IList<string> roles)
    {
        var jwt = jwtOptions.Value;
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(jwt.ExpiryMinutes);

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id),
                new Claim(JwtUserValidator.StampClaim, JwtUserValidator.HashStamp(user))
            ]),
            SigningCredentials = new SigningCredentials(jwt.CreateSecurityKey(), SecurityAlgorithms.HmacSha256)
        });

        return new TokenDto(token, JwtBearerDefaults.AuthenticationScheme, expiresAt, roles.AsReadOnly());
    }
}
