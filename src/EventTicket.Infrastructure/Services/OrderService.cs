using EventTicket.Application.Common;
using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class OrderService(AppDbContext db, TimeProvider timeProvider) : IOrderService
{
    public async Task<OperationResult<OrderConfirmationDto>> BuyTicketsAsync(
        string userId, int eventId, int ticketTypeId, int quantity)
    {
        if (quantity is < 1 or > BuyTicketsViewModel.MaxTicketsPerOrder)
        {
            return OperationResult<OrderConfirmationDto>.Failure(
                $"You can buy between 1 and {BuyTicketsViewModel.MaxTicketsPerOrder} tickets at a time.");
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        // Disposing the transaction without committing rolls everything back.
        await using var transaction = await db.Database.BeginTransactionAsync();

        // Waits for a cancellation of the event to finish, so a cancelled event cannot get new paid orders.
        await db.LockEventAsync(eventId);

        // Check availability and reserve the seats in a single UPDATE. SQL Server locks the row until
        // the transaction ends, so two simultaneous buyers can never both take the last seats.
        // SoldCount only counts tickets of paid orders, and this order is created as Paid below.
        var reserved = await db.TicketTypes
            .Where(t => t.Id == ticketTypeId
                && t.EventId == eventId
                && t.Event.Status == EventStatus.Approved
                && t.Event.StartDate > now
                && t.SoldCount + quantity <= t.Quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.SoldCount, t => t.SoldCount + quantity));

        if (reserved == 0)
        {
            return await GetFailureAsync(eventId, ticketTypeId, now);
        }

        var price = await db.TicketTypes.Where(t => t.Id == ticketTypeId).Select(t => t.Price).SingleAsync();

        var order = new Order
        {
            UserId = userId,
            Status = OrderStatus.Paid, // No real payment yet.
            TotalPrice = price * quantity,
            CreatedAt = now,
            Tickets = Enumerable.Range(0, quantity)
                .Select(_ => new Ticket { TicketTypeId = ticketTypeId, Code = Guid.NewGuid().ToString("N") })
                .ToList()
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return OperationResult<OrderConfirmationDto>.Success(new OrderConfirmationDto(
            order.Id, order.TotalPrice, order.Tickets.Select(t => t.Code).ToList()));
    }

    private async Task<OperationResult<OrderConfirmationDto>> GetFailureAsync(int eventId, int ticketTypeId, DateTime now)
    {
        var remaining = await db.TicketTypes
            .Where(t => t.Id == ticketTypeId
                && t.EventId == eventId
                && t.Event.Status == EventStatus.Approved
                && t.Event.StartDate > now)
            .Select(t => (int?)(t.Quantity - t.SoldCount))
            .SingleOrDefaultAsync();

        if (remaining is null)
        {
            return new OperationResult<OrderConfirmationDto>(null, ["These tickets are not on sale."]) { IsNotFound = true };
        }

        return OperationResult<OrderConfirmationDto>.Failure(remaining switch
        {
            <= 0 => "Sorry, this ticket type is sold out.",
            1 => "Only 1 ticket of this type is left.",
            _ => $"Only {remaining} tickets of this type are left."
        });
    }
}
