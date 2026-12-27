using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Services;

public class VenueCapacityTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task Ticket_types_together_can_fill_the_venue_but_not_exceed_it()
    {
        var ev = await CreateEventAsync(quantity: 60, capacity: 100);

        Assert.False((await AddTypeAsync(ev, 41)).Succeeded);
        Assert.True((await AddTypeAsync(ev, 40)).Succeeded);
        Assert.False((await AddTypeAsync(ev, 1)).Succeeded);
        Assert.Equal(100, await TotalAsync(ev));
    }

    [Fact]
    public async Task Raising_a_quantity_is_limited_too()
    {
        var ev = await CreateEventAsync(quantity: 60, capacity: 100);

        Assert.False((await SetQuantityAsync(ev, 101)).Succeeded);
        Assert.True((await SetQuantityAsync(ev, 100)).Succeeded);
        Assert.Equal(100, await TotalAsync(ev));
    }

    [Fact]
    public async Task Simultaneous_additions_stop_at_the_capacity()
    {
        var ev = await CreateEventAsync(quantity: 10, capacity: 40);

        var results = await AtOnce(6, _ => AddTypeAsync(ev, 10));

        Assert.Equal(3, results.Count(r => r.Succeeded));
        Assert.Equal(40, await TotalAsync(ev));
    }

    [Fact]
    public async Task An_event_cannot_move_to_a_venue_that_is_too_small()
    {
        var ev = await CreateEventAsync(quantity: 60, capacity: 100);
        var small = await CreateEventAsync(quantity: 1, capacity: 59);

        var form = (await Call((IManagerEventService s) => s.GetForEditAsync(ev.ManagerId, ev.Id)))!.Form;
        form.VenueId = small.VenueId;
        var result = await Call((IManagerEventService s) => s.UpdateAsync(ev.ManagerId, ev.Id, form, null));

        Assert.False(result.Succeeded);
        Assert.Equal(ev.VenueId, await Db(db => db.Events.Where(e => e.Id == ev.Id).Select(e => e.VenueId).SingleAsync()));
    }

    [Fact]
    public async Task A_venue_cannot_shrink_below_the_tickets_of_an_event()
    {
        var ev = await CreateEventAsync(quantity: 60, capacity: 100);

        Assert.False((await SetCapacityAsync(ev, 59)).Succeeded);
        Assert.True((await SetCapacityAsync(ev, 60)).Succeeded);
    }

    private Task<OperationResult> AddTypeAsync(TestEvent ev, int quantity) =>
        Call((IManagerTicketTypeService s) => s.CreateAsync(
            ev.ManagerId, ev.Id, new TicketTypeFormViewModel { Name = "Extra", Price = 5, Quantity = quantity }));

    private Task<OperationResult> SetQuantityAsync(TestEvent ev, int quantity) =>
        Call((IManagerTicketTypeService s) => s.UpdateAsync(
            ev.ManagerId, ev.TicketTypeId, new TicketTypeFormViewModel { Name = "Standard", Price = 20, Quantity = quantity }));

    private Task<OperationResult> SetCapacityAsync(TestEvent ev, int capacity) =>
        Call(async (IVenueService s) =>
        {
            var form = (await s.GetForEditAsync(ev.VenueId))!;
            form.Capacity = capacity;
            return await s.UpdateAsync(ev.VenueId, form);
        });

    private Task<int> TotalAsync(TestEvent ev) =>
        Db(db => db.TicketTypes.Where(t => t.EventId == ev.Id).SumAsync(t => t.Quantity));
}
