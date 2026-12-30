using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

/// <summary>An event cannot offer more tickets than its venue holds.</summary>
internal static class VenueCapacityRule
{
    /// <summary>
    /// Returns an error if the venue does not hold the given number of tickets. Locks the venue, so its capacity
    /// cannot change before the transaction ends. The caller must already hold the event lock.
    /// </summary>
    public static async Task<string?> CheckVenueCapacityAsync(
        this AppDbContext db, IStringLocalizer texts, int venueId, int totalTickets)
    {
        await db.LockVenueAsync(venueId);
        var venue = await db.Venues.Where(v => v.Id == venueId).Select(v => new { v.Name, v.Capacity }).SingleAsync();

        return totalTickets > venue.Capacity
            ? texts["{0} holds {1} people, but the event would have {2} tickets in total.", venue.Name, venue.Capacity, totalTickets].Value
            : null;
    }
}
