using EventTicket.Application.Common;
using EventTicket.Application.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

internal sealed class HeldSeat
{
    public required int SeatId { get; init; }
    public required SeatLabel Label { get; init; }
    public required int TicketTypeId { get; init; }
    public required string TicketTypeName { get; init; }
    public required decimal Price { get; init; }
    public required DateTime ExpiresAt { get; init; }
}

internal static class SeatQueries
{
    /// <summary>
    /// With reserved seating, the quantity of a ticket type is the number of seats in its rows. Must run after every
    /// change of the rows, in the same transaction and with the lock of the event.
    /// </summary>
    public static Task UpdateSeatQuantitiesAsync(this AppDbContext db, IQueryable<TicketType> ticketTypes) =>
        ticketTypes.ExecuteUpdateAsync(s => s.SetProperty(
            t => t.Quantity,
            t => db.Seats.Count(seat => db.EventSeatRows.Any(r => r.TicketTypeId == t.Id && r.SeatRowId == seat.RowId))));

    /// <summary>The seats on sale that the user holds for the event, in the order of the seating plan.</summary>
    public static IQueryable<HeldSeat> HeldSeats(this AppDbContext db, string userId, int eventId, DateTime utcNow) =>
        from hold in db.SeatHolds
        where hold.EventId == eventId && hold.UserId == userId && hold.ExpiresAt > utcNow
        join row in db.EventSeatRows on new { hold.EventId, SeatRowId = hold.Seat.RowId } equals new { row.EventId, row.SeatRowId }
        orderby hold.Seat.Row.Section.Position, hold.Seat.Row.Position, hold.Seat.Number
        select new HeldSeat
        {
            SeatId = hold.SeatId,
            Label = new SeatLabel(hold.Seat.Row.Section.Name, hold.Seat.Row.Name, hold.Seat.Number),
            TicketTypeId = row.TicketTypeId,
            TicketTypeName = row.TicketType.Name,
            Price = row.TicketType.Price,
            ExpiresAt = hold.ExpiresAt
        };

    /// <summary>The seats of the event that are not free.</summary>
    public static async Task<EventSeatsDto> GetSeatsAsync(
        this AppDbContext db, int eventId, DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var sold = await db.SoldSeats.Where(s => s.EventId == eventId).Select(s => s.SeatId).ToListAsync(cancellationToken);
        var held = await db.SeatHolds
            .Where(h => h.EventId == eventId && h.ExpiresAt > utcNow)
            .Select(h => new { h.SeatId, h.ExpiresAt })
            .ToListAsync(cancellationToken);

        return new EventSeatsDto(
            sold, held.Select(h => new HeldSeatDto(h.SeatId, SecondsLeft(h.ExpiresAt, utcNow))).ToList());
    }

    /// <summary>Not a time, because the clock of the browser can be wrong.</summary>
    public static int SecondsLeft(DateTime expiresAt, DateTime utcNow) => (int)Math.Ceiling((expiresAt - utcNow).TotalSeconds);
}
