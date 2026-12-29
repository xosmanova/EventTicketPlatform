using System.Text;
using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;
using Calendar = Ical.Net.Calendar;

namespace EventTicket.Tests.Services;

public class CalendarExportTests
{
    private const string EventUrl = "https://example.com/Events/Details/7";
    private static readonly DateTime Now = new(2026, 12, 29, 8, 0, 0, DateTimeKind.Utc);

    // Special characters, a line break, and enough non-ASCII text to need folding.
    private static readonly CalendarEventViewModel Event = new(
        7,
        "Şəhər günü; \"Bahar\", musiqi \\ rəqs\nəöüğıçş " + string.Concat(Enumerable.Repeat("ə🎵", 40)),
        new DateTime(2027, 1, 7, 19, 30, 0),
        new DateTime(2027, 1, 8, 1, 0, 0),
        "Heydər Əliyev Sarayı, Bülbül prospekti 35, Bakı");

    /// <summary>Ical.Net is a separate implementation of the standard, so it checks more than our own idea of it.</summary>
    [Fact]
    public void The_ics_file_is_read_back_correctly_by_another_library()
    {
        var calendar = Calendar.Load(CalendarExport.ToIcs(Event, EventUrl, Now))!;

        Assert.Equal("2.0", calendar.Version);
        Assert.Equal("Asia/Baku", Assert.Single(calendar.TimeZones).TzId);

        var ev = Assert.Single(calendar.Events);
        Assert.Equal("event-7@eventticket", ev.Uid);
        Assert.Equal(Event.Title, ev.Summary);
        Assert.Equal(Event.Location, ev.Location);
        Assert.Equal(EventUrl, ev.Description);
        Assert.Equal(EventUrl, ev.Url!.ToString());
        Assert.Equal(Now, ev.DtStamp!.AsUtc);

        Assert.Equal("Asia/Baku", ev.DtStart!.TzId);
        Assert.Equal("Asia/Baku", ev.DtEnd!.TzId);
        Assert.Equal(new DateTime(2027, 1, 7, 15, 30, 0), ev.DtStart.AsUtc);
        Assert.Equal(new DateTime(2027, 1, 7, 21, 0, 0), ev.DtEnd.AsUtc);
    }

    /// <summary>Rules that calendar libraries forgive but some calendar apps do not.</summary>
    [Fact]
    public void The_ics_file_follows_the_format_rules()
    {
        var ics = CalendarExport.ToIcs(Event, EventUrl, Now);

        Assert.EndsWith("END:VCALENDAR\r\n", ics);
        var lines = ics[..^2].Split("\r\n");
        Assert.All(lines, line =>
        {
            Assert.DoesNotContain(line, char.IsControl);
            Assert.InRange(Encoding.UTF8.GetByteCount(line), 1, 75);
            Assert.DoesNotContain('\uFFFD', Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(line)));
        });

        foreach (var name in new[] { "VERSION:", "PRODID:", "UID:", "DTSTAMP:", "DTSTART;", "DTEND;", "SUMMARY:", "LOCATION:", "URL:" })
        {
            Assert.Single(lines, line => line.StartsWith(name, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void A_title_cannot_add_its_own_fields()
    {
        var ics = CalendarExport.ToIcs(Event with { Title = "A\r\nATTACH:x\rURL:y\nEND:VEVENT" }, EventUrl, Now);

        Assert.Equal("A\nATTACH:xURL:y\nEND:VEVENT", Assert.Single(Calendar.Load(ics)!.Events).Summary);
        Assert.Single(ics.Split("\r\n"), line => line.StartsWith("END:VEVENT", StringComparison.Ordinal));
    }

    [Fact]
    public void The_Google_link_has_the_same_details()
    {
        var url = new Uri(CalendarExport.ToGoogleUrl(Event, EventUrl));
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(url.Query);

        Assert.Equal("calendar.google.com", url.Host);
        Assert.Equal("TEMPLATE", query["action"]);
        Assert.Equal(Event.Title, query["text"]);
        Assert.Equal("20270107T193000/20270108T010000", query["dates"]);
        Assert.Equal("Asia/Baku", query["ctz"]);
        Assert.Equal(Event.Location, query["location"]);
        Assert.Equal(EventUrl, query["details"]);
    }
}

public class CalendarTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task The_file_has_the_details_from_the_database()
    {
        var ev = await CreateEventAsync();
        var saved = await Db(db => db.Events.Include(e => e.Venue).SingleAsync(e => e.Id == ev.Id));

        var entry = Assert.Single(Calendar.Load((await GetIcsAsync(ev, null))!)!.Events);

        Assert.Equal(ev.Title, entry.Summary);
        Assert.Equal($"{saved.Venue.Name}, Street 1, Baku", entry.Location);
        // The file has no fractions of a second.
        Assert.Equal(saved.StartDate, entry.DtStart!.AsUtc, TimeSpan.FromSeconds(1));
        Assert.Equal(saved.EndDate, entry.DtEnd!.AsUtc, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task While_a_change_waits_for_approval_only_ticket_holders_get_the_file()
    {
        var ev = await CreateEventAsync();
        var holder = await CreateUserAsync();
        var refunded = await CreateUserAsync();
        await BuyAsync(holder.Id, ev);
        var order = await BuyAsync(refunded.Id, ev);
        await Call((IAdminOrderService s) => s.RefundAsync(order.OrderId));

        await SetStatusAsync(ev, EventStatus.Pending);
        Assert.NotNull(await GetIcsAsync(ev, holder.Id));
        Assert.Null(await GetIcsAsync(ev, refunded.Id));
        Assert.Null(await GetIcsAsync(ev, null));

        await SetStatusAsync(ev, EventStatus.Cancelled);
        Assert.Null(await GetIcsAsync(ev, holder.Id));
    }

    private Task<int> SetStatusAsync(TestEvent ev, EventStatus status) =>
        Db(db => db.Events.Where(e => e.Id == ev.Id).ExecuteUpdateAsync(s => s.SetProperty(e => e.Status, status)));

    private Task<string?> GetIcsAsync(TestEvent ev, string? userId) =>
        Call((ICalendarService s) => s.GetIcsAsync(ev.Id, userId, "https://example.com/event"));
}
