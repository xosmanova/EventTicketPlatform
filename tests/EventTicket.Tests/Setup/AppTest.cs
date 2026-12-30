using EventTicket.Application.Common;
using EventTicket.Application.Dtos;
using EventTicket.Application.Emails;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicket.Tests.Setup;

/// <summary>Base class for tests that use the database. Every test creates its own users and events.</summary>
[Collection(AppCollection.Name)]
public abstract class AppTest : IDisposable
{
    private readonly IDisposable _language = CurrentLanguage.Use(Languages.English);

    protected AppTest(TestApp app) => App = app;

    protected const string Password = "Test-password-1";

    protected TestApp App { get; }

    public void Dispose()
    {
        _language.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Calls a service in its own scope, like a separate web request.</summary>
    protected async Task<TResult> Call<TService, TResult>(Func<TService, Task<TResult>> action) where TService : notnull
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    protected Task<TResult> Db<TResult>(Func<AppDbContext, Task<TResult>> action) => Call(action);

    /// <summary>Runs the action several times at the same moment.</summary>
    protected static Task<TResult[]> AtOnce<TResult>(int times, Func<int, Task<TResult>> action) =>
        Task.WhenAll(Enumerable.Range(0, times).Select(i => Task.Run(() => action(i))));

    protected Task<AppUser> CreateUserAsync(
        string role = RoleNames.User, bool confirmed = true, string language = Languages.English) =>
        Call(async (UserManager<AppUser> users) =>
        {
            var email = $"{Guid.NewGuid():N}@example.com";
            var user = new AppUser
            {
                UserName = email, Email = email, FullName = "Test User", EmailConfirmed = confirmed, PreferredLanguage = language
            };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            return user;
        });

    /// <summary>Creates an event with one ticket type of 20 AZN. By default it is on sale.</summary>
    protected async Task<TestEvent> CreateEventAsync(
        int quantity = 100,
        int capacity = 1000,
        EventStatus status = EventStatus.Approved,
        int startsInDays = 30,
        string? managerId = null)
    {
        managerId ??= (await CreateUserAsync(RoleNames.Manager)).Id;

        return await Db(async db =>
        {
            var start = DateTime.UtcNow.AddDays(startsInDays);
            var ev = new Event
            {
                Title = $"Event {Guid.NewGuid():N}",
                Description = "Description",
                StartDate = start,
                EndDate = start.AddHours(3),
                Status = status,
                ManagerId = managerId,
                Category = new Category { Name = $"Category {Guid.NewGuid():N}" },
                Venue = new Venue { Name = $"Venue {Guid.NewGuid():N}", City = "Baku", Address = "Street 1", Capacity = capacity },
                TicketTypes = [new TicketType { Name = "Standard", Price = 20, Quantity = quantity }]
            };
            db.Events.Add(ev);
            await db.SaveChangesAsync();
            return new TestEvent(ev.Id, ev.TicketTypes.Single().Id, ev.VenueId, ev.CategoryId, managerId, ev.Title);
        });
    }

    /// <summary>
    /// Creates an event with reserved seating on sale. The section "Parterre" has the rows 1 and 2 with 6 seats each:
    /// row 1 is "VIP" for 50 AZN and row 2 "Standard" for 20 AZN.
    /// </summary>
    protected async Task<SeatedEvent> CreateSeatedEventAsync()
    {
        var ev = await CreateEventAsync();

        return await Db(async db =>
        {
            var section = new SeatSection
            {
                VenueId = ev.VenueId,
                Name = "Parterre",
                Position = 1,
                Rows = Enumerable.Range(1, 2)
                    .Select(row => new SeatRow
                    {
                        Name = $"{row}",
                        Position = row,
                        Seats = Enumerable.Range(1, 6).Select(number => new Seat { Number = number }).ToList()
                    })
                    .ToList()
            };
            var vip = new TicketType { EventId = ev.Id, Name = "VIP", Price = 50, Quantity = 6 };
            db.AddRange(section, vip);
            await db.SaveChangesAsync();

            var (front, back) = (section.Rows.First(), section.Rows.Last());
            db.EventSeatRows.AddRange(
                new EventSeatRow { EventId = ev.Id, SeatRowId = front.Id, TicketTypeId = vip.Id },
                new EventSeatRow { EventId = ev.Id, SeatRowId = back.Id, TicketTypeId = ev.TicketTypeId });
            await db.SaveChangesAsync();
            await db.Events.Where(e => e.Id == ev.Id).ExecuteUpdateAsync(s => s.SetProperty(e => e.HasReservedSeating, true));
            await db.TicketTypes.Where(t => t.Id == ev.TicketTypeId).ExecuteUpdateAsync(s => s.SetProperty(t => t.Quantity, 6));

            return new SeatedEvent(
                ev, vip.Id, section.Id, front.Id, back.Id,
                front.Seats.OrderBy(s => s.Number).Select(s => s.Id).ToList(),
                back.Seats.OrderBy(s => s.Number).Select(s => s.Id).ToList());
        });
    }

    protected Task<OperationResult<IReadOnlyList<SelectedSeatViewModel>>> HoldAsync(string userId, SeatedEvent ev, int seatId) =>
        Call((ISeatService s) => s.HoldAsync(userId, ev.Id, seatId));

    protected async Task<OrderConfirmationDto> BuyAsync(string userId, SeatedEvent ev, params int[] seatIds)
    {
        await HoldAllAsync(userId, ev, seatIds);
        var result = await BuySeatsAsync(userId, ev, seatIds);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        return result.Value!;
    }

    protected async Task HoldAllAsync(string userId, SeatedEvent ev, params int[] seatIds)
    {
        foreach (var seatId in seatIds)
        {
            var result = await HoldAsync(userId, ev, seatId);
            Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        }
    }

    protected Task<OperationResult<OrderConfirmationDto>> BuySeatsAsync(string userId, SeatedEvent ev, params int[] seatIds) =>
        Call((IOrderService s) => s.BuySeatsAsync(userId, ev.Id, seatIds));

    protected Task<OperationResult<OrderConfirmationDto>> TryBuyAsync(
        string userId, TestEvent ev, int quantity = 1, string? code = null) =>
        Call((IOrderService orders) => orders.BuyTicketsAsync(userId, ev.Id, ev.TicketTypeId, quantity, code));

    protected async Task<OrderConfirmationDto> BuyAsync(string userId, TestEvent ev, int quantity = 1, string? code = null)
    {
        var result = await TryBuyAsync(userId, ev, quantity, code);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        return result.Value!;
    }

    /// <summary>Adds a discount code to the event. By default it gives 25% off, works now and has 100 uses.</summary>
    protected Task<int> CreateCodeAsync(TestEvent ev, string code = "SAVE", Action<DiscountCode>? change = null) =>
        Db(async db =>
        {
            var discountCode = new DiscountCode
            {
                EventId = ev.Id,
                Code = code,
                Type = DiscountType.Percentage,
                Value = 25,
                MaxUses = 100,
                ValidFrom = DateTime.UtcNow.AddDays(-1),
                ValidUntil = DateTime.UtcNow.AddDays(1)
            };
            change?.Invoke(discountCode);
            db.DiscountCodes.Add(discountCode);
            await db.SaveChangesAsync();
            return discountCode.Id;
        });

    /// <summary>Creates an event that has ended and for which the given users have a paid ticket.</summary>
    protected async Task<TestEvent> CreatePastEventAsync(params AppUser[] buyers)
    {
        var ev = await CreateEventAsync();
        foreach (var buyer in buyers)
        {
            await BuyAsync(buyer.Id, ev);
        }

        // Tickets can only be bought before the event, so it moves to the past afterwards.
        await Db(db => db.Events.Where(e => e.Id == ev.Id).ExecuteUpdateAsync(s => s
            .SetProperty(e => e.StartDate, DateTime.UtcNow.AddDays(-2))
            .SetProperty(e => e.EndDate, DateTime.UtcNow.AddDays(-1))));
        return ev;
    }

    protected Task<OperationResult<ReviewViewModel>> TryReviewAsync(
        string userId, TestEvent ev, int rating = 5, string? comment = "Good") =>
        Call((IReviewService s) => s.CreateAsync(userId, ev.Id, new ReviewFormViewModel { Rating = rating, Comment = comment }));

    protected async Task<int> ReviewAsync(string userId, TestEvent ev, int rating = 5, string? comment = "Good")
    {
        var result = await TryReviewAsync(userId, ev, rating, comment);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        return result.Value!.Id;
    }

    /// <summary>All emails that were queued for this address so far.</summary>
    protected async Task<IReadOnlyList<EmailMessage>> EmailsToAsync(string? address)
    {
        // Emails are sent in order, so everything queued before this one has arrived when it arrives.
        var marker = new EmailMessage($"{Guid.NewGuid():N}@marker", "Marker", "", "");
        App.Services.GetRequiredService<IEmailQueue>().Enqueue(marker);
        await App.Emails.WaitForAsync(marker);

        return App.Emails.Sent.Where(e => e.To == address).ToList();
    }

    protected Task<int> UsedCountAsync(int discountCodeId) =>
        Db(db => db.DiscountCodes.Where(d => d.Id == discountCodeId).Select(d => d.UsedCount).SingleAsync());

    protected Task<int> SoldCountAsync(TestEvent ev) =>
        Db(db => db.TicketTypes.Where(t => t.EventId == ev.Id).SumAsync(t => t.SoldCount));

    protected Task<int> PaidTicketsAsync(TestEvent ev) =>
        Db(db => db.Tickets.CountAsync(t => t.TicketType.EventId == ev.Id && t.Order.Status == OrderStatus.Paid));

    protected Task<OrderStatus> OrderStatusAsync(int orderId) =>
        Db(db => db.Orders.Where(o => o.Id == orderId).Select(o => o.Status).SingleAsync());

    protected Task<EventStatus> EventStatusAsync(TestEvent ev) =>
        Db(db => db.Events.Where(e => e.Id == ev.Id).Select(e => e.Status).SingleAsync());
}

/// <param name="Vip">The ids of the seats in row 1.</param>
/// <param name="Standard">The ids of the seats in row 2.</param>
public record SeatedEvent(
    TestEvent Event, int VipTypeId, int SectionId, int VipRowId, int StandardRowId,
    IReadOnlyList<int> Vip, IReadOnlyList<int> Standard)
{
    public int Id => Event.Id;
}

public record TestEvent(int Id, int TicketTypeId, int VenueId, int CategoryId, string ManagerId, string Title);
