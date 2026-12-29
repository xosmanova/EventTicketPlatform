using System.Globalization;
using System.Text;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Common;

/// <summary>Turns an event into an iCalendar file (RFC 5545) or a Google Calendar link.</summary>
public static class CalendarExport
{
    private const string TimeZoneId = "Asia/Baku";
    private const string LocalFormat = "yyyyMMdd'T'HHmmss";
    private const int MaxLineBytes = 75;

    /// <param name="ev">The event.</param>
    /// <param name="eventUrl">The full address of the event page.</param>
    /// <param name="utcNow">When the file is created.</param>
    public static string ToIcs(CalendarEventViewModel ev, string eventUrl, DateTime utcNow)
    {
        string[] lines =
        [
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//EventTicket//EventTicket//EN",
            "CALSCALE:GREGORIAN",
            "METHOD:PUBLISH",
            // Azerbaijan has had no daylight saving time since 2016, so one fixed offset is enough.
            "BEGIN:VTIMEZONE",
            $"TZID:{TimeZoneId}",
            "BEGIN:STANDARD",
            "DTSTART:19700101T000000",
            $"TZOFFSETFROM:+{BakuTime.UtcOffsetHours:00}00",
            $"TZOFFSETTO:+{BakuTime.UtcOffsetHours:00}00",
            $"TZNAME:+{BakuTime.UtcOffsetHours:00}",
            "END:STANDARD",
            "END:VTIMEZONE",
            "BEGIN:VEVENT",
            // Always the same for one event, so importing the file again updates the entry.
            $"UID:event-{ev.EventId}@eventticket",
            $"DTSTAMP:{Format(utcNow)}Z",
            $"DTSTART;TZID={TimeZoneId}:{Format(ev.StartDate)}",
            $"DTEND;TZID={TimeZoneId}:{Format(ev.EndDate)}",
            $"SUMMARY:{Escape(ev.Title)}",
            $"LOCATION:{Escape(ev.Location)}",
            // Many calendars do not show the URL field, so the link is in the description too.
            $"DESCRIPTION:{Escape(eventUrl)}",
            $"URL:{eventUrl}",
            "END:VEVENT",
            "END:VCALENDAR"
        ];

        var ics = new StringBuilder();
        foreach (var line in lines)
        {
            AppendFolded(ics, line);
        }

        return ics.ToString();
    }

    public static string ToGoogleUrl(CalendarEventViewModel ev, string eventUrl) =>
        "https://calendar.google.com/calendar/render?action=TEMPLATE" +
        $"&text={Uri.EscapeDataString(ev.Title)}" +
        $"&dates={Format(ev.StartDate)}/{Format(ev.EndDate)}" +
        $"&ctz={Uri.EscapeDataString(TimeZoneId)}" +
        $"&location={Uri.EscapeDataString(ev.Location)}" +
        $"&details={Uri.EscapeDataString(eventUrl)}";

    private static string Format(DateTime date) => date.ToString(LocalFormat, CultureInfo.InvariantCulture);

    private static string Escape(string text)
    {
        var escaped = text
            .Replace("\r\n", "\n")
            .Replace("\\", "\\\\")
            .Replace(";", "\\;")
            .Replace(",", "\\,")
            .Replace("\n", "\\n");

        // Other control characters are not allowed in the file.
        return string.Concat(escaped.Where(c => !char.IsControl(c)));
    }

    /// <summary>Lines have at most 75 bytes. Longer ones continue on the next line after a space.</summary>
    private static void AppendFolded(StringBuilder ics, string line)
    {
        var bytes = 0;
        foreach (var rune in line.EnumerateRunes())
        {
            if (bytes + rune.Utf8SequenceLength > MaxLineBytes)
            {
                ics.Append("\r\n ");
                bytes = 1;
            }

            ics.Append(rune.ToString());
            bytes += rune.Utf8SequenceLength;
        }

        ics.Append("\r\n");
    }
}
