using System.Text.Encodings.Web;
using System.Text.Unicode;
using EventTicket.Application.Resources;
using EventTicket.Domain.Constants;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace EventTicket.Web.Localization;

public static class LocalizationExtensions
{
    public static IMvcBuilder AddAppLocalization(this IMvcBuilder mvc)
    {
        var services = mvc.Services;
        services.AddLocalization();
        services.AddSingleton<IConfigureOptions<MvcOptions>, LocalizedMvcOptions>();

        // By default, letters such as ə and all Russian letters are written as &#x...; codes, which makes pages much larger.
        services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All));

        // The website uses the cookie of the language switcher, the API the Accept-Language header.
        // Without them, or with another language, both use the default.
        services.Configure<RequestLocalizationOptions>(options =>
        {
            var website = new CookieRequestCultureProvider();
            var api = new AcceptLanguageHeaderRequestCultureProvider();
            string[] languages = [.. Languages.All];

            options.SetDefaultCulture(Languages.Default)
                .AddSupportedCultures(languages)
                .AddSupportedUICultures(languages);
            options.ApplyCurrentCultureToResponseHeaders = true;
            options.RequestCultureProviders =
            [
                new CustomRequestCultureProvider(context => context.Request.Path.StartsWithSegments("/api")
                    ? api.DetermineProviderCultureResult(context)
                    : website.DetermineProviderCultureResult(context))
            ];
        });

        // The title of API errors. The detail is already translated where it is created.
        services.Configure<ProblemDetailsOptions>(options => options.CustomizeProblemDetails = context =>
        {
            if (context.ProblemDetails.Title is { } title)
            {
                context.ProblemDetails.Title =
                    context.HttpContext.RequestServices.GetRequiredService<IStringLocalizer<Texts>>().ProblemTitle(title);
            }
        });

        return mvc.AddDataAnnotationsLocalization(options =>
            options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(Texts)));
    }

    /// <summary>Remembers the language of the website in this browser for a year.</summary>
    public static void SetLanguage(this HttpContext context, string language) =>
        context.Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(language)),
            new CookieOptions
            {
                MaxAge = TimeSpan.FromDays(365),
                IsEssential = true,
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = context.Request.IsHttps
            });

    /// <summary>The address of the page the visitor sees, to come back to it after changing the language.</summary>
    public static string GetPageUrl(this HttpContext context)
    {
        var request = context.Request;

        // Error pages run under their own address.
        if (context.Features.Get<IStatusCodeReExecuteFeature>() is { } error)
        {
            return error.OriginalPathBase + error.OriginalPath + error.OriginalQueryString;
        }

        // After an error in a form, the address may only accept forms. The page with the form is the one before.
        if (!HttpMethods.IsGet(request.Method))
        {
            return Uri.TryCreate(request.Headers.Referer, UriKind.Absolute, out var referer)
                && referer.Authority == request.Host.Value
                    ? referer.PathAndQuery
                    : "/";
        }

        return request.PathBase + request.Path + request.QueryString;
    }

    private static string ProblemTitle(this IStringLocalizer texts, string title) => title switch
    {
        "Bad Request" => texts["Bad Request"],
        "Unauthorized" => texts["Unauthorized"],
        "Forbidden" => texts["Forbidden"],
        "Not Found" => texts["Not Found"],
        "Method Not Allowed" => texts["Method Not Allowed"],
        "Unsupported Media Type" => texts["Unsupported Media Type"],
        "Conflict" => texts["Conflict"],
        "One or more validation errors occurred." => texts["One or more validation errors occurred."],
        "An error occurred while processing your request." => texts["An error occurred while processing your request."],
        _ => title
    };
}
