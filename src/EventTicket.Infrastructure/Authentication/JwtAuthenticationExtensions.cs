using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace EventTicket.Infrastructure.Authentication;

internal static class JwtAuthenticationExtensions
{
    /// <summary>
    /// Adds JWT Bearer as an extra scheme. The Identity cookie stays the default, so only endpoints
    /// that ask for the Bearer scheme use it.
    /// </summary>
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                o => o.HasValidKey,
                $"'Jwt:Key' must be set to a secret of at least {JwtOptions.MinKeyBytes} characters. Set it with: " +
                "dotnet user-secrets set \"Jwt:Key\" \"<secret>\" --project src/EventTicket.Web")
            .Validate(
                o => o.Issuer.Length > 0 && o.Audience.Length > 0 && o.ExpiryMinutes > 0,
                "'Jwt:Issuer', 'Jwt:Audience' and 'Jwt:ExpiryMinutes' must be set.")
            .ValidateOnStart();

        services.AddAuthentication().AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.CreateSecurityKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.Zero
                };
                options.Events = new JwtBearerEvents { OnTokenValidated = JwtUserValidator.ValidateAsync };
            });

        return services;
    }
}
