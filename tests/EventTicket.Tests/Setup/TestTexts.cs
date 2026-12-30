using EventTicket.Application.Resources;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EventTicket.Tests.Setup;

/// <summary>The real texts, for tests that do not start the application.</summary>
public static class TestTexts
{
    public static IStringLocalizer<Texts> Localizer { get; } = new StringLocalizer<Texts>(
        new ResourceManagerStringLocalizerFactory(Options.Create(new LocalizationOptions()), NullLoggerFactory.Instance));
}
