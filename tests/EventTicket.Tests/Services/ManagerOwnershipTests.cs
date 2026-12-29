using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Services;

public class ManagerOwnershipTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task A_manager_cannot_read_another_managers_event()
    {
        var ev = await CreateEventAsync();
        var other = (await CreateUserAsync(RoleNames.Manager)).Id;

        Assert.Empty(await Call((IManagerEventService s) => s.GetEventsAsync(other)));
        Assert.Equal(0, (await Call((IManagerEventService s) => s.GetDashboardAsync(other))).EventCount);
        Assert.Null(await Call((IManagerEventService s) => s.GetForEditAsync(other, ev.Id)));
        Assert.Null(await Call((IManagerTicketTypeService s) => s.GetForEventAsync(other, ev.Id)));
        Assert.Null(await Call((IManagerTicketTypeService s) => s.GetForEditAsync(other, ev.TicketTypeId)));
        Assert.Null(await Call((ISalesService s) => s.GetEventSalesAsync(other, ev.Id, 1)));

        var codeId = await CreateCodeAsync(ev);
        Assert.Null(await Call((IDiscountCodeService s) => s.GetForEventAsync(other, ev.Id)));
        Assert.Null(await Call((IDiscountCodeService s) => s.GetNewAsync(other, ev.Id)));
        Assert.Null(await Call((IDiscountCodeService s) => s.GetForEditAsync(other, codeId)));

        Assert.Single(await Call((IManagerEventService s) => s.GetEventsAsync(ev.ManagerId)));
    }

    [Fact]
    public async Task A_manager_cannot_change_another_managers_event()
    {
        var ev = await CreateEventAsync();
        var other = (await CreateUserAsync(RoleNames.Manager)).Id;
        var type = new TicketTypeFormViewModel { Name = "Changed", Price = 1, Quantity = 1 };
        var form = (await Call((IManagerEventService s) => s.GetForEditAsync(ev.ManagerId, ev.Id)))!.Form;
        form.Title = "Changed";

        Assert.True((await Call((IManagerEventService s) => s.UpdateAsync(other, ev.Id, form, null))).IsNotFound);
        Assert.True((await Call((IEventCancellationService s) => s.CancelAsync(ev.Id, other))).IsNotFound);
        Assert.True((await Call((IManagerTicketTypeService s) => s.CreateAsync(other, ev.Id, type))).IsNotFound);
        Assert.True((await Call((IManagerTicketTypeService s) => s.UpdateAsync(other, ev.TicketTypeId, type))).IsNotFound);
        Assert.True((await Call((IManagerTicketTypeService s) => s.DeleteAsync(other, ev.TicketTypeId))).IsNotFound);

        var codeId = await CreateCodeAsync(ev);
        var code = (await Call((IDiscountCodeService s) => s.GetForEditAsync(ev.ManagerId, codeId)))!.Form;
        Assert.True((await Call((IDiscountCodeService s) => s.CreateAsync(other, ev.Id, code))).IsNotFound);
        Assert.True((await Call((IDiscountCodeService s) => s.UpdateAsync(other, codeId, code))).IsNotFound);
        Assert.True((await Call((IDiscountCodeService s) => s.SetActiveAsync(other, codeId, false))).IsNotFound);
        Assert.True(await Db(db => db.DiscountCodes.Where(d => d.Id == codeId).Select(d => d.IsActive).SingleAsync()));

        var stored = await Db(db => db.Events.AsNoTracking().Include(e => e.TicketTypes).SingleAsync(e => e.Id == ev.Id));
        Assert.Equal(ev.Title, stored.Title);
        Assert.Equal(EventStatus.Approved, stored.Status);
        Assert.Equal("Standard", Assert.Single(stored.TicketTypes).Name);
    }

    [Fact]
    public async Task Ticket_types_cannot_be_added_to_a_cancelled_event()
    {
        var ev = await CreateEventAsync(status: EventStatus.Cancelled);
        var type = new TicketTypeFormViewModel { Name = "Late", Price = 1, Quantity = 1 };

        var result = await Call((IManagerTicketTypeService s) => s.CreateAsync(ev.ManagerId, ev.Id, type));

        Assert.False(result.Succeeded);
        Assert.False(result.IsNotFound);
    }
}
