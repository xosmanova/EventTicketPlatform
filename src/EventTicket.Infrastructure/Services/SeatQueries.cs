using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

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
}
