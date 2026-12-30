using EventTicket.Domain.Entities;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

internal static class DiscountCodeRules
{
    public static string UsedUpMessage(IStringLocalizer texts) => texts["This discount code has been used up."];

    /// <summary>
    /// Returns why the code cannot be used now for an order with these ticket types, or null if it can.
    /// The code is null when the event has no such code.
    /// </summary>
    public static string? GetError(IStringLocalizer texts, DiscountCode? code, IEnumerable<int> ticketTypeIds, DateTime utcNow) => code switch
    {
        null => texts["This discount code is not valid for this event."],
        { IsActive: false } => texts["This discount code is no longer active."],
        _ when utcNow < code.ValidFrom => texts["This discount code is not valid yet."],
        _ when utcNow >= code.ValidUntil => texts["This discount code has expired."],
        _ when code.TicketTypeId is { } onlyType && !ticketTypeIds.Contains(onlyType) =>
            texts["This discount code is not valid for this ticket type."],
        _ when code.UsedCount >= code.MaxUses => UsedUpMessage(texts),
        _ => null
    };
}
