using EventTicket.Domain.Entities;

namespace EventTicket.Infrastructure.Services;

internal static class DiscountCodeRules
{
    public const string UsedUpMessage = "This discount code has been used up.";

    /// <summary>
    /// Returns why the code cannot be used now, or null if it can. The code is null when the event has no such code.
    /// </summary>
    public static string? GetError(DiscountCode? code, int ticketTypeId, DateTime utcNow) => code switch
    {
        null => "This discount code is not valid for this event.",
        { IsActive: false } => "This discount code is no longer active.",
        _ when utcNow < code.ValidFrom => "This discount code is not valid yet.",
        _ when utcNow >= code.ValidUntil => "This discount code has expired.",
        _ when code.TicketTypeId is { } onlyType && onlyType != ticketTypeId =>
            "This discount code is not valid for this ticket type.",
        _ when code.UsedCount >= code.MaxUses => UsedUpMessage,
        _ => null
    };
}
