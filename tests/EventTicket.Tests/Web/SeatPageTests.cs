using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EventTicket.Application.Exports;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Web;

public partial class SeatPageTests(TestApp app) : WebTest(app)
{
    private const string Seat = "Parterre, row 1, seat 2";

    [Fact]
    public async Task A_buyer_selects_gives_back_and_buys_seats_on_the_event_page()
    {
        var ev = await CreateSeatedEventAsync();
        var client = await LoginAsync(await CreateUserAsync());
        var page = $"/Events/Details/{ev.Id}";

        await PostAsync(client, page, $"/Seats/Hold/{ev.Id}", new() { ["seatId"] = $"{ev.Vip[0]}" });
        var held = await PostAsync(client, page, $"/Seats/Hold/{ev.Id}", new() { ["seatId"] = $"{ev.Vip[1]}" });
        Assert.Contains($"\"name\":\"{Seat}\"", held);
        var left = await PostAsync(client, page, $"/Seats/Release/{ev.Id}", new() { ["seatId"] = $"{ev.Vip[0]}" });
        Assert.DoesNotContain("seat 1", left);
        Assert.Contains(Seat, await client.GetStringAsync(page)); // Still selected after a reload.

        var price = await PostAsync(client, page, $"/Seats/Price/{ev.Id}", new() { ["Purchase.SeatIds"] = $"{ev.Vip[1]}" });
        Assert.Contains("\"total\":50", price);
        await PostAsync(client, page, $"/Seats/Hold/{ev.Id}", new() { ["seatId"] = "0" }, HttpStatusCode.BadRequest);

        Assert.Contains("Choose at least one seat.", await PostAsync(client, page, $"/Seats/Buy/{ev.Id}", []));
        var tickets = await PostAsync(client, page, $"/Seats/Buy/{ev.Id}", new() { ["Purchase.SeatIds"] = $"{ev.Vip[1]}" });
        Assert.Contains("Your purchase is complete.", tickets);
        Assert.Contains(Seat, tickets);
    }

    [Fact]
    public async Task Visitors_see_the_map_but_cannot_select_seats()
    {
        var ev = await CreateSeatedEventAsync();
        var client = App.CreateClient();

        var page = await client.GetStringAsync($"/Events/Details/{ev.Id}");
        Assert.Equal(12, SeatButton().Count(page));
        Assert.Contains("data-can-select=\"false\"", page);

        var response = await client.GetAsync($"/Seats/Buy/{ev.Id}");
        Assert.Contains("/Account/Login", response.RequestMessage!.RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task The_seat_is_shown_everywhere_a_ticket_is_shown()
    {
        var ev = await CreateSeatedEventAsync();
        var user = await CreateUserAsync();
        var order = await BuyAsync(user.Id, ev, ev.Vip[1]);
        var manager = await LoginAsync(await Db(db => db.Users.SingleAsync(u => u.Id == ev.Event.ManagerId)));
        var admin = await LoginAsync(await CreateUserAsync(RoleNames.Admin));

        var email = (await EmailsToAsync(user.Email)).Last();
        Assert.Contains(Seat, email.Html);
        Assert.Contains(Seat, email.Text);
        Assert.NotEmpty(Assert.Single(email.Attachments).Content);

        Assert.Contains(Seat, await (await LoginAsync(user)).GetStringAsync("/Tickets"));
        Assert.Contains(Seat, await manager.GetStringAsync($"/Manager/Events/Sales/{ev.Id}"));
        Assert.Contains(Seat, await admin.GetStringAsync($"/Admin/Orders/Details/{order.OrderId}"));
        Assert.Contains(Seat, await PostAsync(manager, "/Manager/CheckIn", new() { ["code"] = order.TicketCodes[0] }));

        var attendees = (await Call((IExportService s) => s.ExportAttendeesAsync(ev.Event.ManagerId, ev.Id, ExportFormat.Csv)))!;
        Assert.EndsWith(",Parterre,1,2", Encoding.UTF8.GetString(attendees.Content).TrimEnd());
        var orders = await Call((IExportService s) =>
            s.ExportOrdersAsync(new OrderFilterViewModel { Search = user.Email }, ExportFormat.Csv));
        Assert.EndsWith($"\"{Seat}\"", Encoding.UTF8.GetString(orders.Content).TrimEnd());

        // The PDF is compressed, so its content is checked before it is created.
        var ticket = Assert.Single((await Call((ITicketService s) => s.GetMyTicketsAsync(user.Id))).ValidTickets).Tickets[0];
        Assert.Equal(new("Parterre", "1", 2), ticket.Seat);
        Assert.NotNull(await Call((ITicketPdfService s) => s.GetForOrderAsync(user.Id, order.OrderId)));
    }

    [Fact]
    public async Task Admins_edit_the_seating_plan_of_a_venue()
    {
        var ev = await CreateEventAsync();
        var admin = await LoginAsync(await CreateUserAsync(RoleNames.Admin));
        var url = $"/Admin/SeatingPlan/Index/{ev.VenueId}";

        var page = await PostAsync(admin, url, $"/Admin/SeatingPlan/AddSection/{ev.VenueId}", new()
        {
            ["NewSection.Name"] = "Balcony", ["NewSection.RowCount"] = "2", ["NewSection.SeatsPerRow"] = "7"
        });

        Assert.Contains("The seating plan was saved.", page);
        Assert.Equal(2, Regex.Count(page, "name=\"SeatCount\" value=\"7\""));
        Assert.Contains("Seats: 14", await admin.GetStringAsync("/Admin/Venues"));
    }

    [GeneratedRegex("data-seat=\"\\d+\"")]
    private static partial Regex SeatButton();
}
