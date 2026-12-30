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
using Microsoft.EntityFrameworkCore.Storage;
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

    private string SeatsNotHeldMessage =>
        texts["Your seats are no longer reserved for you. Choose them again on the seat map."];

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

        var lines = Enumerable.Repeat(new OrderLine(ticketTypeId, price.Value), quantity).ToList();
        var (_, orderPrice, _, error) = await ApplyCodeAsync(eventId, lines, discountCode, now);
        return error is null ? OperationResult<OrderPrice>.Success(orderPrice) : OperationResult<OrderPrice>.Failure(error);
    }

    public async Task<OperationResult<OrderConfirmationDto>> BuyTicketsAsync(
        string userId, int eventId, int ticketTypeId, int quantity, string? discountCode = null)
    {
        if (quantity is < 1 or > BuyTicketsViewModel.MaxTicketsPerOrder)
        {
            return OperationResult<OrderConfirmationDto>.Failure(QuantityMessage);
        }

        if (!await IsEmailConfirmedAsync(userId))
        {
            return EmailNotConfirmed();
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
                && !t.Event.HasReservedSeating
                && t.Event.Status == EventStatus.Approved
                && t.Event.StartDate > now
                && t.SoldCount + quantity <= t.Quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.SoldCount, t => t.SoldCount + quantity));

        if (reserved == 0)
        {
            return await GetFailureAsync(eventId, ticketTypeId, now);
        }

        var price = await db.TicketTypes.Where(t => t.Id == ticketTypeId).Select(t => t.Price).SingleAsync();
        var lines = Enumerable.Repeat(new OrderLine(ticketTypeId, price), quantity).ToList();
        return await CreatePaidOrderAsync(userId, eventId, lines, discountCode, now, transaction);
    }

    public async Task<OperationResult<OrderPrice>> GetSeatPriceAsync(
        string userId, int eventId, IReadOnlyCollection<int> seatIds, string? discountCode)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var lines = await GetSeatLinesAsync(userId, eventId, seatIds, now);
        if (lines is null)
        {
            return OperationResult<OrderPrice>.Failure(SeatsNotHeldMessage);
        }

        var (_, orderPrice, _, error) = await ApplyCodeAsync(eventId, lines, discountCode, now);
        return error is null ? OperationResult<OrderPrice>.Success(orderPrice) : OperationResult<OrderPrice>.Failure(error);
    }

    public async Task<OperationResult<OrderConfirmationDto>> BuySeatsAsync(
        string userId, int eventId, IReadOnlyCollection<int> seatIds, string? discountCode = null)
    {
        if (!await IsEmailConfirmedAsync(userId))
        {
            return EmailNotConfirmed();
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockEventAsync(eventId);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (!await db.Events.AnyAsync(e => e.Id == eventId
            && e.HasReservedSeating && e.Status == EventStatus.Approved && e.StartDate > now))
        {
            return new OperationResult<OrderConfirmationDto>(null, [NotOnSaleMessage]) { IsNotFound = true };
        }

        if (await GetSeatLinesAsync(userId, eventId, seatIds, now) is not { } lines)
        {
            return OperationResult<OrderConfirmationDto>.Failure(SeatsNotHeldMessage);
        }

        foreach (var type in lines.CountBy(l => l.TicketTypeId))
        {
            await db.TicketTypes
                .Where(t => t.Id == type.Key)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.SoldCount, t => t.SoldCount + type.Value));
        }

        await db.SeatHolds
            .Where(h => h.EventId == eventId && h.UserId == userId && seatIds.Contains(h.SeatId))
            .ExecuteDeleteAsync();

        return await CreatePaidOrderAsync(userId, eventId, lines, discountCode, now, transaction);
    }

    /// <summary>Returns null unless the user holds all of these seats and nobody has bought one of them.</summary>
    private async Task<List<OrderLine>?> GetSeatLinesAsync(
        string userId, int eventId, IReadOnlyCollection<int> seatIds, DateTime now)
    {
        var wanted = seatIds.Distinct().ToList();
        if (wanted.Count is < 1 or > BuyTicketsViewModel.MaxTicketsPerOrder)
        {
            return null;
        }

        var seats = await db.HeldSeats(userId, eventId, now)
            .Where(h => wanted.Contains(h.SeatId) && !db.SoldSeats.Any(s => s.EventId == eventId && s.SeatId == h.SeatId))
            .ToListAsync();

        return seats.Count == wanted.Count
            ? seats.Select(s => new OrderLine(s.TicketTypeId, s.Price, s.SeatId, s.Label)).ToList()
            : null;
    }

    /// <summary>The last step of every purchase. The caller has checked the tickets and counted them as sold.</summary>
    private async Task<OperationResult<OrderConfirmationDto>> CreatePaidOrderAsync(
        string userId, int eventId, List<OrderLine> lines, string? discountCode, DateTime now,
        IDbContextTransaction transaction)
    {
        var (codeId, orderPrice, discounts, codeError) = await ApplyCodeAsync(eventId, lines, discountCode, now);
        if (codeError is not null)
        {
            return OperationResult<OrderConfirmationDto>.Failure(codeError);
        }

        // Take a use in a single UPDATE, like the tickets, so the last use can never go to two buyers.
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
            Tickets = lines
                .Zip(discounts, (line, discount) => new Ticket
                {
                    TicketTypeId = line.TicketTypeId,
                    Code = Guid.NewGuid().ToString("N"),
                    UnitPrice = line.Price,
                    DiscountAmount = discount,
                    SeatSection = line.Seat?.Section,
                    SeatRow = line.Seat?.Row,
                    SeatNumber = line.Seat?.Number,
                    // The key of this table makes the purchase fail if the seat is already sold for the event.
                    SoldSeat = line.SeatId is { } seatId ? new SoldSeat { EventId = eventId, SeatId = seatId } : null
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
    /// Checks the code and calculates the price and the discount of every line. An empty code gives the full price.
    /// A code for one ticket type only lowers the price of its tickets. When buying, the event lock is already held,
    /// so the manager cannot change the code between this check and the purchase.
    /// </summary>
    private async Task<(int? CodeId, OrderPrice Price, IReadOnlyList<decimal> Discounts, string? Error)> ApplyCodeAsync(
        int eventId, IReadOnlyList<OrderLine> lines, string? discountCode, DateTime now)
    {
        var subtotal = lines.Sum(l => l.Price);
        var fullPrice = new OrderPrice(subtotal, 0, subtotal);
        var noDiscounts = lines.Select(_ => 0m).ToList();
        if (Discounts.NormalizeCode(discountCode) is not { } normalizedCode)
        {
            return (null, fullPrice, noDiscounts, null);
        }

        var code = await db.DiscountCodes.AsNoTracking()
            .SingleOrDefaultAsync(d => d.EventId == eventId && d.Code == normalizedCode);
        if (DiscountCodeRules.GetError(texts, code, lines.Select(l => l.TicketTypeId), now) is { } error)
        {
            return (null, fullPrice, noDiscounts, error);
        }

        // Tickets that the code is not for count as 0, so they get no part of the discount.
        var prices = lines
            .Select(l => code!.TicketTypeId is null || code.TicketTypeId == l.TicketTypeId ? l.Price : 0)
            .ToList();
        var discount = Discounts.Calculate(code!.Type, code.Value, prices.Sum());
        return discount == 0
            ? (null, fullPrice, noDiscounts, texts["This discount code does not lower the price of these tickets."])
            : (code.Id, new OrderPrice(subtotal, discount, subtotal - discount), Discounts.Split(discount, prices), null);
    }

    private Task<bool> IsEmailConfirmedAsync(string userId) =>
        db.Users.AnyAsync(u => u.Id == userId && u.EmailConfirmed);

    private OperationResult<OrderConfirmationDto> EmailNotConfirmed() =>
        new(null, [texts["Confirm your email address before you buy tickets."]]) { IsForbidden = true };

    private async Task<OperationResult<OrderConfirmationDto>> GetFailureAsync(int eventId, int ticketTypeId, DateTime now)
    {
        var type = await db.TicketTypes
            .Where(t => t.Id == ticketTypeId
                && t.EventId == eventId
                && t.Event.Status == EventStatus.Approved
                && t.Event.StartDate > now)
            .Select(t => new { t.Event.HasReservedSeating, Remaining = t.Quantity - t.SoldCount })
            .SingleOrDefaultAsync();

        if (type is null)
        {
            return new OperationResult<OrderConfirmationDto>(null, [NotOnSaleMessage]) { IsNotFound = true };
        }

        if (type.HasReservedSeating)
        {
            return OperationResult<OrderConfirmationDto>.Failure(
                texts["This event has reserved seating. Choose your seats on the seat map of the event page."]);
        }

        return OperationResult<OrderConfirmationDto>.Failure(type.Remaining switch
        {
            <= 0 => texts["Sorry, this ticket type is sold out."],
            1 => texts["Only 1 ticket of this type is left."],
            _ => texts["Only {0} tickets of this type are left.", type.Remaining]
        });
    }

    /// <summary>One ticket of an order. The seat is null with general admission.</summary>
    private sealed record OrderLine(int TicketTypeId, decimal Price, int? SeatId = null, SeatLabel? Seat = null);
}
