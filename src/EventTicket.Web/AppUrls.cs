using Microsoft.Extensions.Options;

namespace EventTicket.Web;

public class AppOptions
{
    public const string SectionName = "App";

    /// <summary>The public address of the website, such as https://example.com.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    public bool HasValidBaseUrl =>
        Uri.TryCreate(BaseUrl, UriKind.Absolute, out var url)
        && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp)
        && url.PathAndQuery == "/" && url.Fragment.Length == 0;
}

/// <summary>Builds full addresses for links that are used outside the website. They come from the settings and
/// not from the request, whose host name can be wrong behind a proxy or chosen by the visitor.</summary>
public class AppUrls(IOptions<AppOptions> options)
{
    private readonly Uri _baseUrl = new(options.Value.BaseUrl);

    /// <summary>Addresses that are already absolute stay the same.</summary>
    public string ToAbsolute(string url) => new Uri(_baseUrl, url).AbsoluteUri;
}

public static class AppUrlsExtensions
{
    public static IServiceCollection AddAppUrls(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AppOptions>()
            .Bind(configuration.GetSection(AppOptions.SectionName))
            .Validate(
                o => o.HasValidBaseUrl,
                "'App:BaseUrl' must be set to the public address of the website without a path, such as " +
                "https://example.com. In production, set the environment variable App__BaseUrl.")
            .ValidateOnStart();

        return services.AddSingleton<AppUrls>();
    }
}
