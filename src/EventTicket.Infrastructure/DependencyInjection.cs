using EventTicket.Application.Interfaces;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Authentication;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Data.Seed;
using EventTicket.Infrastructure.Email;
using EventTicket.Infrastructure.Pdf;
using EventTicket.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicket.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));

        services.AddIdentity<AppUser, IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddErrorDescriber<LocalizedIdentityErrors>()
            .AddDefaultTokenProviders();

        // How soon a role change or lock reaches users who are already logged in. The default is 30 minutes.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

        services.AddJwtAuthentication(configuration);

        services.AddEmail(configuration);

        services.AddScoped<DbSeeder>();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IQrCodeService, QrCodeService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IApiAuthService, ApiAuthService>();
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<ICalendarService, CalendarService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<ISeatService, SeatService>();
        services.AddHostedService<SeatHoldCleanupService>();
        services.AddScoped<IRealtimeDataService, RealtimeDataService>();
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<ITicketPdfService, TicketPdfService>();
        services.AddScoped<IFavoriteService, FavoriteService>();
        services.AddScoped<IReviewService, ReviewService>();

        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddScoped<IManagerEventService, ManagerEventService>();
        services.AddScoped<IManagerTicketTypeService, ManagerTicketTypeService>();
        services.AddScoped<IEventSeatingService, EventSeatingService>();
        services.AddScoped<IDiscountCodeService, DiscountCodeService>();
        services.AddScoped<IManagerReviewService, ManagerReviewService>();
        services.AddScoped<IExportService, ExportService>();
        services.AddScoped<ISalesService, SalesService>();
        services.AddScoped<ICheckInService, CheckInService>();
        services.AddScoped<IEventCancellationService, EventCancellationService>();

        services.AddScoped<IAdminDashboardService, AdminDashboardService>();
        services.AddScoped<IAdminEventService, AdminEventService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IAdminOrderService, AdminOrderService>();
        services.AddScoped<IAdminReviewService, AdminReviewService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IVenueService, VenueService>();
        services.AddScoped<ISeatingPlanService, SeatingPlanService>();

        return services;
    }

    /// <summary>Applies pending migrations and seeds the database. Call once at startup.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
    }
}
