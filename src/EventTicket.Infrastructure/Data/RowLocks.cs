using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Data;

/// <summary>
/// Locks that make related changes wait for each other until the current transaction ends.
/// Buying, refunding, cancelling and changing ticket types or discount codes all lock the event first. A venue lock
/// is only taken after the event lock, so two transactions can never wait for each other.
/// </summary>
internal static class RowLocks
{
    public static Task LockEventAsync(this AppDbContext db, int eventId) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM Events WITH (UPDLOCK, ROWLOCK) WHERE Id = {eventId}");

    public static Task LockVenueAsync(this AppDbContext db, int venueId) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM Venues WITH (UPDLOCK, ROWLOCK) WHERE Id = {venueId}");
}
