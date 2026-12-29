using EventTicket.Application.Emails;
using EventTicket.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicket.Infrastructure.Email;

internal static class EmailExtensions
{
    public static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .Validate(
                o => o.IsValid,
                "'Email:Host', 'Email:Port' and 'Email:FromAddress' must be set. In production, set the environment " +
                "variables Email__Host, Email__Port and Email__FromAddress.")
            .ValidateOnStart();

        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<IEmailQueue>(provider => provider.GetRequiredService<EmailQueue>());
        services.AddHostedService<EmailBackgroundService>();

        services.AddSingleton<EmailCooldown>();
        services.AddSingleton<EmailTemplates>();
        services.AddScoped<EmailNotifications>();
        return services;
    }
}
