namespace EventTicket.Application.ViewModels;

/// <summary>What a calendar needs to know about an event. The dates are in Azerbaijan time.</summary>
public record CalendarEventViewModel(int EventId, string Title, DateTime StartDate, DateTime EndDate, string Location)
{
    public static string FormatLocation(string venueName, string address, string city) => $"{venueName}, {address}, {city}";
}
