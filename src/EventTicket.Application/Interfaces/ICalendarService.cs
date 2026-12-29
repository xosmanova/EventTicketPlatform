namespace EventTicket.Application.Interfaces;

public interface ICalendarService
{
    /// <summary>Returns the event as an .ics file, or null if the visitor may not see it. Everyone can see approved
    /// events. Users with a paid ticket also see their event while a change to it waits for approval.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="userId">Null for anonymous visitors.</param>
    /// <param name="eventUrl">The full address of the event page.</param>
    Task<string?> GetIcsAsync(int eventId, string? userId, string eventUrl);
}
