using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace EventTicket.Infrastructure.Authentication;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinKeyBytes = 32;

    /// <summary>Secret. Comes from user-secrets or environment variables, never from appsettings files.</summary>
    public string Key { get; set; } = string.Empty;

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 60;

    public bool HasValidKey => Encoding.UTF8.GetByteCount(Key) >= MinKeyBytes;

    public SymmetricSecurityKey CreateSecurityKey() => new(Encoding.UTF8.GetBytes(Key));
}
