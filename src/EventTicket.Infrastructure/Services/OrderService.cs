using EventTicket.Application.Common;
using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using EventTicket.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class OrderService(
    AppDbContext db,
    EmailNotifications emails,
    IRealtimeNotifier realtime,
    TimeProvider timeProvider,
    IStringLocalizer<Texts> texts) : IOrderService
{
    private string NotOnSaleMessage => texts["These tickets are not on sale."];

    private string QuantityMessage =>
        texts["You can buy between {0} and {1} tickets at a time.", 1, BuyTicketsViewModel.MaxTicketsPerOrder];

    public async Task<OperationResult<OrderPrice>> GetPriceAsync(
        int eventId, int ticketTypeId, int quantity, string? discountCode)
    {
        if (quantity is < 1 or > BuyTicketsViewModel.MaxTicketsPerOrder)
        {
            return OperationResult<OrderPrice>.Failure(QuantityMessage);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var price = await db.TicketTypes
            .Where(t => t.Id == ticketTypeId
                && t.EventId == eventId
                && t.Event.Status == EventStatus.Approved
                && t.Event.StartDate > now)
            .Select(t => (decimal?)t.Price)
            .SingleOrDefaultAsync();

        if (price is null)
        {
            return new OperationResult<OrderPrice>(null, [NotOnSaleMessage]) { IsNotFound = true };
        }

        var (_, orderPrice, error) = await ApplyCodeAsync(eventId, ticketTypeId, price.Value * quantity, discountCode, now);
        return error is null ? OperationResult<OrderPrice>.Success(orderPrice) : OperationResult<OrderPrice>.Failure(error);
    }

    public async Task<OperationResult<OrderConfirmationDto>> BuyTicketsAsync(
        string userId, int eventId, int ticketTypeId, int quantity, string? discountCode = null)
    {
        if (quantity is < 1 or > BuyTicketsViewModel.MaxTicketsPerOrder)
        {
            return OperationResult<OrderConfirmationDto>.Failure(QuantityMessage);
        }

        if (!await db.Users.AnyAsync(u => u.Id == userId && u.EmailConfirmed))
        {
            return new OperationResult<OrderConfirmationDto>(null, [texts["Confirm your email address before you buy tickets."]])
            {
                IsForbidden = true
            };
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

        var (codeId, orderPrice, codeError) =
            await ApplyCodeAsync(eventId, ticketTypeId, price * quantity, discountCode, now);
        if (codeError is not null)
        {
            return OperationResult<OrderConfirmationDto>.Failure(codeError);
        }

        // Take a use in a single UPDATE, like the seats above, so the last use can never go to two buyers.
        if (codeId is not null
            && await db.DiscountCodes
                .Where(d => d.Id == codeId && d.UsedCount < d.MaxUses)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.UsedCount, d => d.UsedCount + 1)) == 0)
        {
            return OperationResult<OrderConfirmationDto>.Failure(DiscountCodeRules.UsedUpMessage(texts));
        }

        var order = new Order
        {
            UserId = userId,
            Status = OrderStatus.Paid, // No real payment yet.
            TotalPrice = orderPrice.Total,
            DiscountCodeId = codeId,
            CreatedAt = now,
            Tickets = Discounts.Split(orderPrice.Discount, quantity)
                .Select(discount => new Ticket
                {
                    TicketTypeId = ticketTypeId,
                    Code = Guid.NewGuid().ToString("N"),
                    UnitPrice = price,
                    DiscountAmount = discount
                })
                .ToList()
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        realtime.TicketsChanged(eventId);
        await emails.OrderPaidAsync(order.Id);

        return OperationResult<OrderConfirmationDto>.Success(new OrderConfirmationDto(
            order.Id, order.TotalPrice, orderPrice.Discount, order.Tickets.Select(t => t.Code).ToList()));
    }

    /// <summary>
    /// Checks the code and calculates the price. An empty code gives the full price. When buying, the event lock
    /// is already held, so the manager cannot change the code between this check and the purchase.
    /// </summary>
    private async Task<(int? CodeId, OrderPrice Price, string? Error)> ApplyCodeAsync(
        int eventId, int ticketTypeId, decimal subtotal, string? discountCode, DateTime now)
    {
        var fullPrice = new OrderPrice(subtotal, 0, subtotal);
        if (Discounts.NormalizeCode(discountCode) is not { } normalizedCode)
        {
            return (null, fullPrice, null);
        }

        var code = await db.DiscountCodes.AsNoTracking()
            .SingleOrDefaultAsync(d => d.EventId == eventId && d.Code == normalizedCode);
        if (DiscountCodeRules.GetError(texts, code, ticketTypeId, now) is { } error)
        {
            return (null, fullPrice, error);
        }

        var discount = Discounts.Calculate(code!.Type, code.Value, subtotal);
        return discount == 0
            ? (null, fullPrice, texts["This discount code does not lower the price of these tickets."])
            : (code.Id, new OrderPrice(subtotal, discount, subtotal - discount), null);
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
            return new OperationResult<OrderConfirmationDto>(null, [NotOnSaleMessage]) { IsNotFound = true };
        }

        return OperationResult<OrderConfirmationDto>.Failure(remaining switch
        {
            <= 0 => texts["Sorry, this ticket type is sold out."],
            1 => texts["Only 1 ticket of this type is left."],
            _ => texts["Only {0} tickets of this type are left.", remaining]
        });
    }
}
