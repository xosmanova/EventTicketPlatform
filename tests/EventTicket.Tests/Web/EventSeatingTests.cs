using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Web;

/// <summary>Managers choose reserved seating and the ticket types of the rows.</summary>
public class EventSeatingTests(TestApp app) : WebTest(app)
{
    [Fact]
    public async Task The_rows_decide_how_many_tickets_a_type_has()
    {
        var ev = await CreateSeatedEventAsync();
        var manager = await Db(db => db.Users.SingleAsync(u => u.Id == ev.Event.ManagerId));
        var client = await LoginAsync(manager);

        // Row 1 also becomes Standard, and row 2 is taken off sale.
        var page = await PostAsync(client, $"/Manager/Seating?eventId={ev.Id}", new()
        {
            [$"rows[{ev.VipRowId}]"] = $"{ev.Event.TicketTypeId}",
            [$"rows[{ev.StandardRowId}]"] = ""
        });

        Assert.Contains("The rows were saved.", page);
        Assert.Equal((0, 6), (await QuantityAsync(ev.VipTypeId), await QuantityAsync(ev.Event.TicketTypeId)));
        Assert.Equal([(ev.VipRowId, ev.Event.TicketTypeId)], await RowsAsync(ev));

        // The number of tickets cannot be entered by hand.
        var type = new TicketTypeFormViewModel { Name = "Standard", Price = 20, Quantity = 500 };
        Assert.True((await Call((IManagerTicketTypeService s) => s.UpdateAsync(manager.Id, ev.Event.TicketTypeId, type))).Succeeded);
        Assert.Equal(6, await QuantityAsync(ev.Event.TicketTypeId));
    }

    [Fact]
    public async Task Rows_and_ticket_types_must_belong_to_the_event()
    {
        var ev = await CreateSeatedEventAsync();
        var other = await CreateSeatedEventAsync();

        Assert.True((await AssignAsync(other.Event.ManagerId, ev, ev.VipRowId, null)).IsNotFound);
        Assert.False((await AssignAsync(ev.Event.ManagerId, ev, other.VipRowId, ev.VipTypeId)).Succeeded);
        Assert.False((await AssignAsync(ev.Event.ManagerId, ev, ev.VipRowId, other.VipTypeId)).Succeeded);
        Assert.Equal(2, (await RowsAsync(ev)).Count);
    }

    [Fact]
    public async Task Reserved_seating_needs_a_seating_plan_and_a_change_resets_the_rows()
    {
        var ev = await CreateSeatedEventAsync();
        var form = (await Call((IManagerEventService s) => s.GetForEditAsync(ev.Event.ManagerId, ev.Id)))!.Form;
        Assert.True(form.HasReservedSeating);

        form.VenueId = (await CreateEventAsync()).VenueId;
        Assert.False((await SaveAsync()).Succeeded);
        Assert.Equal(2, (await RowsAsync(ev)).Count);

        form.VenueId = (await CreateSeatedEventAsync()).Event.VenueId;
        Assert.True((await SaveAsync()).Succeeded);
        Assert.Empty(await RowsAsync(ev));
        Assert.Equal(0, await QuantityAsync(ev.VipTypeId));

        Task<OperationResult> SaveAsync() =>
            Call((IManagerEventService s) => s.UpdateAsync(ev.Event.ManagerId, ev.Id, form, null));
    }

    [Fact]
    public async Task Changing_the_seating_plan_changes_the_number_of_tickets()
    {
        var ev = await CreateSeatedEventAsync();

        var row = new SeatRowFormViewModel { Name = "1", SeatCount = 9 };
        Assert.True((await Call((ISeatingPlanService s) => s.UpdateRowAsync(ev.Event.VenueId, ev.VipRowId, row))).Succeeded);
        Assert.True((await Call((ISeatingPlanService s) => s.DeleteRowAsync(ev.Event.VenueId, ev.StandardRowId))).Succeeded);

        Assert.Equal((9, 0), (await QuantityAsync(ev.VipTypeId), await QuantityAsync(ev.Event.TicketTypeId)));
    }

    [Fact]
    public async Task General_admission_still_needs_a_quantity()
    {
        var ev = await CreateEventAsync();
        var type = new TicketTypeFormViewModel { Name = "Extra", Price = 5 };

        Assert.False((await Call((IManagerTicketTypeService s) => s.CreateAsync(ev.ManagerId, ev.Id, type))).Succeeded);
        Assert.False((await Call((IManagerTicketTypeService s) => s.UpdateAsync(ev.ManagerId, ev.TicketTypeId, type))).Succeeded);
    }

    private Task<OperationResult> AssignAsync(string managerId, SeatedEvent ev, int rowId, int? typeId) =>
        Call((IEventSeatingService s) => s.AssignAsync(managerId, ev.Id, new Dictionary<int, int?> { [rowId] = typeId }));

    private Task<List<(int, int)>> RowsAsync(SeatedEvent ev) =>
        Db(async db => (await db.EventSeatRows.Where(r => r.EventId == ev.Id).OrderBy(r => r.SeatRowId).ToListAsync())
            .Select(r => (r.SeatRowId, r.TicketTypeId)).ToList());

    private Task<int> QuantityAsync(int ticketTypeId) =>
        Db(db => db.TicketTypes.Where(t => t.Id == ticketTypeId).Select(t => t.Quantity).SingleAsync());
}
