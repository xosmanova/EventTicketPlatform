using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Data;

/// <summary>
/// Locks that make related changes wait for each other until the current transaction ends.
/// Buying, holding seats, refunding, cancelling and changing ticket types, rows or discount codes all lock the event
/// first. A venue or user lock is only taken after the event lock, so two transactions can never wait for each other.
/// </summary>
internal static class RowLocks
{
    public static Task LockEventAsync(this AppDbContext db, int eventId) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM Events WITH (UPDLOCK, ROWLOCK) WHERE Id = {eventId}");

    public static Task LockUserAsync(this AppDbContext db, string userId) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM AspNetUsers WITH (UPDLOCK, ROWLOCK) WHERE Id = {userId}");

    public static Task LockVenueAsync(this AppDbContext db, int venueId) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM Venues WITH (UPDLOCK, ROWLOCK) WHERE Id = {venueId}");
}
