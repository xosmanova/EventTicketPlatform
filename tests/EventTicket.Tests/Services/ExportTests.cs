using System.Text;
using ClosedXML.Excel;
using EventTicket.Application.Exports;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Services;

public class ExportTests(TestApp app) : AppTest(app)
{
    private const int HeaderRows = 1;

    [Theory]
    [InlineData(ExportFormat.Xlsx)]
    [InlineData(ExportFormat.Csv)]
    public async Task A_manager_cannot_export_another_managers_event(ExportFormat format)
    {
        var ev = await CreateEventAsync();
        await BuyAsync((await CreateUserAsync()).Id, ev);
        var other = (await CreateUserAsync(RoleNames.Manager)).Id;

        Assert.Null(await ExportAttendeesAsync(other, ev.Id, format));
        Assert.Null(await ExportAttendeesAsync(ev.ManagerId, int.MaxValue, format));
        Assert.NotNull(await ExportAttendeesAsync(ev.ManagerId, ev.Id, format));
    }

    [Fact]
    public async Task The_attendee_list_has_one_row_for_every_paid_ticket_of_the_event()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        await CreateCodeAsync(ev, "SAVE");
        // More than a page of the sales list.
        for (var i = 0; i < 6; i++)
        {
            await BuyAsync(user.Id, ev, 10);
        }

        var discounted = await BuyAsync(user.Id, ev, 1, "SAVE");
        var refunded = await BuyAsync(user.Id, ev, 5);
        await Call((IAdminOrderService s) => s.RefundAsync(refunded.OrderId));
        await BuyAsync(user.Id, await CreateEventAsync(managerId: ev.ManagerId));
        await Call((ICheckInService s) => s.CheckInAsync(ev.ManagerId, discounted.TicketCodes[0]));

        // A price change after the sale must not change what was paid.
        await Db(db => db.TicketTypes.Where(t => t.Id == ev.TicketTypeId).ExecuteUpdateAsync(s => s.SetProperty(t => t.Price, 999)));

        var csv = ReadCsv((await ExportAttendeesAsync(ev.ManagerId, ev.Id, ExportFormat.Csv))!);
        using var workbook = ReadExcel((await ExportAttendeesAsync(ev.ManagerId, ev.Id, ExportFormat.Xlsx))!);
        var sheet = workbook.Worksheet("Attendees");

        Assert.Equal(61, await PaidTicketsAsync(ev));
        Assert.Equal(61 + HeaderRows, csv.Count);
        Assert.Equal(61 + HeaderRows, sheet.LastRowUsed()!.RowNumber());
        Assert.Equal(
            ["Ticket code", "Attendee", "Email", "Ticket type", "Price paid (AZN)", "Discount code", "Order date", "Checked in", "Check-in time",
                "Section", "Row", "Seat"],
            csv[0]);
        Assert.Equal(csv[0], sheet.Row(1).CellsUsed().Select(c => c.GetText()));

        var row = Assert.Single(csv, r => r[0] == discounted.TicketCodes[0]);
        Assert.Equal(["Test User", user.Email!, "Standard", "15.00", "SAVE"], row[1..6]);
        Assert.Equal("Yes", row[7]);
        Assert.Matches(@"^\d{4}-\d\d-\d\d \d\d:\d\d$", row[6]);
        Assert.Matches(@"^\d{4}-\d\d-\d\d \d\d:\d\d$", row[8]);
        Assert.Equal(60, csv.Count(r => r[4] == "20.00" && r[5] == "" && r[7] == "No" && r[8] == ""));

        var excelRow = sheet.RowsUsed().Single(r => r.Cell(1).GetText() == discounted.TicketCodes[0]);
        Assert.Equal(15, excelRow.Cell(5).GetValue<decimal>());
        Assert.Equal("15.00 AZN", excelRow.Cell(5).GetFormattedString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.InRange(excelRow.Cell(7).GetDateTime(), DateTime.UtcNow.AddHours(4).AddMinutes(-5), DateTime.UtcNow.AddHours(4));
        Assert.Equal("yyyy-mm-dd hh:mm", excelRow.Cell(9).Style.DateFormat.Format);
    }

    [Fact]
    public async Task Excel_files_have_a_bold_frozen_header_and_columns_that_fit()
    {
        var ev = await CreateEventAsync();
        await BuyAsync((await CreateUserAsync()).Id, ev);

        using var workbook = ReadExcel((await ExportAttendeesAsync(ev.ManagerId, ev.Id, ExportFormat.Xlsx))!);
        var sheet = Assert.Single(workbook.Worksheets);

        Assert.All(sheet.Row(1).CellsUsed(), c => Assert.True(c.Style.Font.Bold));
        Assert.False(sheet.Cell(2, 1).Style.Font.Bold);
        Assert.Equal(1, sheet.SheetView.SplitRow);
        Assert.True(sheet.Column(1).Width > 30); // A 32 character ticket code.
        Assert.InRange(sheet.Column(4).Width, 8, 20);
    }

    [Fact]
    public async Task Names_that_look_like_formulas_are_exported_as_text()
    {
        const string attack = "=HYPERLINK(\"http://evil.example\",\"Click\")";
        var user = await CreateUserAsync();
        var ev = await CreateEventAsync();
        await BuyAsync(user.Id, ev);
        await Db(db => db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.FullName, attack)));
        await Db(db => db.Events.Where(e => e.Id == ev.Id).ExecuteUpdateAsync(s => s.SetProperty(e => e.Title, "@SUM(1)")));
        var orders = new OrderFilterViewModel { Search = user.Email };

        Assert.Equal("'" + attack, ReadCsv((await ExportAttendeesAsync(ev.ManagerId, ev.Id, ExportFormat.Csv))!)[1][1]);
        var order = ReadCsv(await ExportOrdersAsync(orders, ExportFormat.Csv))[1];
        Assert.Equal(("'" + attack, "'@SUM(1)"), (order[1], order[3]));
        Assert.Contains(ReadCsv(await ExportEventsAsync(null, ExportFormat.Csv)), r => r[0] == $"{ev.Id}" && r[1] == "'@SUM(1)");

        using var workbook = ReadExcel(await ExportOrdersAsync(orders, ExportFormat.Xlsx));
        var name = workbook.Worksheet(1).Cell(2, 2);
        Assert.False(name.HasFormula);
        Assert.Equal(attack, name.GetText());
        Assert.True(name.Style.IncludeQuotePrefix);
    }

    [Theory]
    [InlineData("=1+1", true)]
    [InlineData("+1", true)]
    [InlineData("-1", true)]
    [InlineData("@SUM(1)", true)]
    [InlineData("  =1+1", true)]
    [InlineData("\t=1+1", true)]
    [InlineData("\r\n@x", true)]
    [InlineData("＝1+1", true)]
    [InlineData("Jean-Luc", false)]
    [InlineData("a=b", false)]
    [InlineData("", false)]
    public void Formulas_get_an_apostrophe(string text, bool escaped) =>
        Assert.Equal(escaped ? "'" + text : text, FormulaInjection.Escape(text));

    [Fact]
    public void Csv_values_are_quoted_and_numbers_are_not_escaped()
    {
        var table = new ExportTable("Test", ["A", "B"], [["x,\"y\"\r\nz", -5m], ["=1,2", -3], [null, "Yes"]]);

        var csv = Encoding.UTF8.GetString(CsvWriter.Write(table));

        Assert.Equal("\uFEFFA,B\r\n\"x,\"\"y\"\"\r\nz\",-5.00\r\n\"'=1,2\",-3\r\n,Yes\r\n", csv);
    }

    [Theory]
    [InlineData("attendees-Yeni İl Şənliyi: Bakı 2027!", "attendees-Yeni-Il-Senliyi-Baki-2027-2026-12-29.csv")]
    [InlineData("attendees-../../etc\\pass\"wd\r\n", "attendees-etc-pass-wd-2026-12-29.csv")]
    [InlineData("attendees-Концерт", "attendees-2026-12-29.csv")]
    [InlineData("a_b", "a_b-2026-12-29.csv")]
    public void File_names_have_only_safe_characters(string name, string expected) =>
        Assert.Equal(expected, ExportFileName.Create(name, new DateOnly(2026, 12, 29), ExportFormat.Csv));

    [Fact]
    public void Long_names_are_cut()
    {
        var name = ExportFileName.Create(new string('a', 300), new DateOnly(2026, 12, 29), ExportFormat.Xlsx);

        Assert.Equal(new string('a', 80) + "-2026-12-29.xlsx", name);
    }

    [Fact]
    public async Task The_order_export_respects_the_filters_and_has_all_pages()
    {
        var user = await CreateUserAsync();
        var ev = await CreateEventAsync();
        await CreateCodeAsync(ev, "SAVE");
        for (var i = 0; i < 21; i++) // More than a page of the list.
        {
            await BuyAsync(user.Id, ev, 2, "SAVE");
        }

        var refunded = await BuyAsync(user.Id, ev);
        await Call((IAdminOrderService s) => s.RefundAsync(refunded.OrderId));
        await BuyAsync((await CreateUserAsync()).Id, ev);

        await AssertCountAsync(22, new OrderFilterViewModel { Search = user.Email });
        await AssertCountAsync(22, new OrderFilterViewModel { Search = user.Email, PageNumber = 2 });
        await AssertCountAsync(21, new OrderFilterViewModel { Search = user.Email, Status = OrderStatus.Paid });
        await AssertCountAsync(1, new OrderFilterViewModel { Search = $"#{refunded.OrderId}" });
        await AssertCountAsync(0, new OrderFilterViewModel { Search = user.Email, To = new DateOnly(2020, 1, 1) });
        await AssertCountAsync(22, new OrderFilterViewModel { Search = user.Email, From = new DateOnly(2020, 1, 1) });

        var row = ReadCsv(await ExportOrdersAsync(new OrderFilterViewModel { Search = user.Email, Status = OrderStatus.Paid }, ExportFormat.Csv))[1];
        Assert.Equal([ev.Title, "2", "10.00", "SAVE", "30.00", "Paid"], row[3..9]);

        async Task AssertCountAsync(int expected, OrderFilterViewModel filter)
        {
            Assert.Equal(expected, (await Call((IAdminOrderService s) => s.GetOrdersAsync(filter))).TotalCount);
            Assert.Equal(expected + HeaderRows, ReadCsv(await ExportOrdersAsync(filter, ExportFormat.Csv)).Count);
            using var workbook = ReadExcel(await ExportOrdersAsync(filter, ExportFormat.Xlsx));
            Assert.Equal(expected + HeaderRows, workbook.Worksheet("Orders").LastRowUsed()!.RowNumber());
        }
    }

    [Fact]
    public async Task The_event_export_has_every_event_with_the_chosen_status()
    {
        var approved = await CreateEventAsync();
        await CreateCodeAsync(approved, "SAVE");
        await BuyAsync((await CreateUserAsync()).Id, approved, 2, "SAVE");
        var rejected = await CreateEventAsync(status: EventStatus.Rejected);

        var all = ReadCsv(await ExportEventsAsync(null, ExportFormat.Csv));
        var onlyRejected = ReadCsv(await ExportEventsAsync(EventStatus.Rejected, ExportFormat.Csv));

        Assert.Equal(await Db(db => db.Events.CountAsync()) + HeaderRows, all.Count);
        Assert.Equal(await Db(db => db.Events.CountAsync(e => e.Status == EventStatus.Rejected)) + HeaderRows, onlyRejected.Count);
        Assert.Contains(onlyRejected, r => r[0] == $"{rejected.Id}");
        Assert.Equal(["Approved", "2", "100", "30.00"], all.Single(r => r[0] == $"{approved.Id}")[9..]);
    }

    private Task<ExportFile?> ExportAttendeesAsync(string managerId, int eventId, ExportFormat format) =>
        Call((IExportService s) => s.ExportAttendeesAsync(managerId, eventId, format));

    private Task<ExportFile> ExportOrdersAsync(OrderFilterViewModel filter, ExportFormat format) =>
        Call((IExportService s) => s.ExportOrdersAsync(filter, format));

    private Task<ExportFile> ExportEventsAsync(EventStatus? status, ExportFormat format) =>
        Call((IExportService s) => s.ExportEventsAsync(status, format));

    private static XLWorkbook ReadExcel(ExportFile file) => new(new MemoryStream(file.Content));

    /// <summary>Reads CSV like a spreadsheet does, so values with commas, quotes and line breaks are counted right.</summary>
    private static List<string[]> ReadCsv(ExportFile file)
    {
        var text = Encoding.UTF8.GetString(file.Content).TrimStart('\uFEFF');
        var rows = new List<string[]>();
        var row = new List<string>();
        var value = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c != '"')
                {
                    value.Append(c);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    value.Append(c);
                    i++;
                }
                else
                {
                    quoted = false;
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c is ',' or '\n')
            {
                row.Add(value.ToString());
                value.Clear();
                if (c == '\n')
                {
                    rows.Add([.. row]);
                    row.Clear();
                }
            }
            else if (c != '\r')
            {
                value.Append(c);
            }
        }

        return rows;
    }
}
