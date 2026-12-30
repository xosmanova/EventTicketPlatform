using EventTicket.Application.Exports;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using EventTicket.Tests.Setup;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicket.Tests.Services;

public class QueryTests(TestApp app) : AppTest(app)
{
    /// <summary>With an N+1 problem, more rows would mean more queries.</summary>
    [Fact]
    public async Task The_number_of_queries_does_not_grow_with_the_number_of_rows()
    {
        var manager = (await CreateUserAsync(RoleNames.Manager)).Id;
        var user = (await CreateUserAsync()).Id;
        var ev = await CreateEventAsync(managerId: manager);
        await BuyAsync(user, ev);
        await Call((IFavoriteService s) => s.AddAsync(user, ev.Id));

        // Reviews cannot be written for a future event, so they are added directly.
        await AddReviewAsync();
        var before = await CountQueriesAsync(manager, user, ev.Id);

        for (var i = 0; i < 4; i++)
        {
            await BuyAsync(user, ev, 2);
            var another = await CreateEventAsync(managerId: manager);
            await BuyAsync(user, another);
            await Call((IFavoriteService s) => s.AddAsync(user, another.Id));
            await AddReviewAsync();
        }

        Assert.Equal(before, await CountQueriesAsync(manager, user, ev.Id));
        Assert.All(before.Values, count => Assert.InRange(count, 1, 5));

        async Task AddReviewAsync()
        {
            var author = (await CreateUserAsync()).Id;
            await Db(db =>
            {
                db.Reviews.Add(new Review { EventId = ev.Id, UserId = author, Rating = 4 });
                return db.SaveChangesAsync();
            });
        }
    }

    [Fact]
    public async Task Seat_queries_do_not_grow_with_the_number_of_seats()
    {
        var ev = await CreateSeatedEventAsync();
        var user = (await CreateUserAsync()).Id;
        await HoldAllAsync(user, ev, ev.Vip[0]);
        var before = await CountAsync();

        await BuyAsync(user, ev, ev.Vip[1], ev.Vip[2]);
        await HoldAllAsync(user, ev, ev.Standard[0], ev.Standard[1]);
        await Call((ISeatingPlanService s) => s.AddSectionAsync(
            ev.Event.VenueId, new SeatSectionFormViewModel { Name = "Balcony", RowCount = 5, SeatsPerRow = 5 }));

        Assert.Equal(before, await CountAsync());
        Assert.All(before, count => Assert.InRange(count, 1, 6));

        async Task<int[]> CountAsync()
        {
            await using var scope = App.Services.CreateAsyncScope();
            var services = scope.ServiceProvider;
            return
            [
                await App.Queries.CountAsync(() => services.GetRequiredService<ISeatService>().GetMapAsync(ev.Id, user)),
                await App.Queries.CountAsync(() =>
                    services.GetRequiredService<IEventSeatingService>().GetAsync(ev.Event.ManagerId, ev.Id)),
                await App.Queries.CountAsync(() =>
                    services.GetRequiredService<ISeatingPlanService>().GetAsync(ev.Event.VenueId)),
                await App.Queries.CountAsync(() =>
                    services.GetRequiredService<IRealtimeDataService>().GetAvailabilityAsync(ev.Id))
            ];
        }
    }

    [Fact]
    public async Task Reading_does_not_track_entities()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        await BuyAsync(user.Id, ev);

        await using var scope = App.Services.CreateAsyncScope();
        foreach (var (_, read) in Reads(scope.ServiceProvider, ev.ManagerId, user.Id, ev.Id))
        {
            await read();
        }

        Assert.Empty(scope.ServiceProvider.GetRequiredService<AppDbContext>().ChangeTracker.Entries());
    }

    private async Task<Dictionary<string, int>> CountQueriesAsync(string managerId, string userId, int eventId)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var counts = new Dictionary<string, int>();
        foreach (var (name, read) in Reads(scope.ServiceProvider, managerId, userId, eventId))
        {
            counts[name] = await App.Queries.CountAsync(read);
        }

        return counts;
    }

    private static Dictionary<string, Func<Task>> Reads(IServiceProvider services, string managerId, string userId, int eventId)
    {
        T Get<T>() where T : notnull => services.GetRequiredService<T>();

        return new Dictionary<string, Func<Task>>
        {
            ["home page"] = () => Get<IEventService>().GetUpcomingAsync(6, userId),
            ["event search"] = () => Get<IEventService>().SearchAsync(new EventFilterViewModel(), userId),
            ["API event list"] = () => Get<IEventService>().GetPageAsync(new EventFilterViewModel(), 50),
            ["event details"] = () => Get<IEventService>().GetDetailsAsync(eventId, userId),
            ["event reviews"] = () => Get<IReviewService>().GetForEventAsync(eventId, 1, 10, userId),
            ["manager reviews"] = () => Get<IManagerReviewService>().GetReviewsAsync(managerId, null, 1),
            ["admin reviews"] = () => Get<IAdminReviewService>().GetReviewsAsync(null, 1),
            ["seat map"] = () => Get<ISeatService>().GetMapAsync(eventId, userId),
            ["my favorites"] = () => Get<IFavoriteService>().GetFavoritesAsync(userId),
            ["my tickets"] = () => Get<ITicketService>().GetMyTicketsAsync(userId),
            ["profile"] = () => Get<IProfileService>().GetProfileAsync(userId),
            ["manager dashboard"] = () => Get<IManagerEventService>().GetDashboardAsync(managerId),
            ["manager events"] = () => Get<IManagerEventService>().GetEventsAsync(managerId),
            ["manager event form"] = () => Get<IManagerEventService>().GetForEditAsync(managerId, eventId),
            ["manager ticket types"] = () => Get<IManagerTicketTypeService>().GetForEventAsync(managerId, eventId),
            ["manager sales"] = () => Get<ISalesService>().GetEventSalesAsync(managerId, eventId, 1),
            ["check-in events"] = () => Get<ICheckInService>().GetEventsAsync(managerId),
            ["live tickets"] = () => Get<IRealtimeDataService>().GetAvailabilityAsync(eventId),
            ["live sales"] = () => Get<IRealtimeDataService>().GetSalesAsync(eventId, managerId),
            ["attendee export"] = () => Get<IExportService>().ExportAttendeesAsync(managerId, eventId, ExportFormat.Csv),
            ["order export"] = () => Get<IExportService>().ExportOrdersAsync(new OrderFilterViewModel(), ExportFormat.Csv),
            ["event export"] = () => Get<IExportService>().ExportEventsAsync(null, ExportFormat.Csv),
            ["admin dashboard"] = () => Get<IAdminDashboardService>().GetDashboardAsync(),
            ["admin pending events"] = () => Get<IAdminEventService>().GetPendingAsync(1),
            ["admin events"] = () => Get<IAdminEventService>().GetEventsAsync(null, 1),
            ["admin event details"] = () => Get<IAdminEventService>().GetDetailsAsync(eventId),
            ["admin orders"] = () => Get<IAdminOrderService>().GetOrdersAsync(new OrderFilterViewModel()),
            ["admin users"] = () => Get<IAdminUserService>().GetUsersAsync(null, 1),
            ["categories"] = () => Get<ICategoryService>().GetAllAsync(),
            ["manager seats"] = () => Get<IEventSeatingService>().GetAsync(managerId, eventId),
            ["venues"] = () => Get<IVenueService>().GetAllAsync()
        };
    }
}
