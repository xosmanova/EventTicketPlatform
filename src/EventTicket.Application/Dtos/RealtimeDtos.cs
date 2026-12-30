namespace EventTicket.Application.Dtos;

// What open pages get through SignalR. The scripts in wwwroot/js use these names in camel case.

/// <param name="IsOnSale">False when the event is not approved (any more) or has started.</param>
/// <param name="Seats">Null when the event has general admission.</param>
public record EventAvailabilityDto(
    int EventId, bool IsOnSale, IReadOnlyList<TicketTypeAvailabilityDto> TicketTypes, EventSeatsDto? Seats = null);

/// <summary>The seats that are not free. It does not say who holds a seat, because everyone can read it.</summary>
public record EventSeatsDto(IReadOnlyList<int> Sold, IReadOnlyList<HeldSeatDto> Held);

public record HeldSeatDto(int Id, int SecondsLeft);

public record TicketTypeAvailabilityDto(int Id, int Remaining);

/// <summary>Only paid orders count.</summary>
public record EventSalesDto(int EventId, int CheckedIn, IReadOnlyList<TicketTypeSalesDto> TicketTypes)
{
    public int Sold => TicketTypes.Sum(t => t.Sold);
    public decimal Revenue => TicketTypes.Sum(t => t.Revenue);
}

public record TicketTypeSalesDto(int Id, int Sold, int Quantity, decimal Revenue);

/// <summary>A toast. The texts are already in the language of the person who gets it.</summary>
/// <param name="Color">A Bootstrap color, such as success.</param>
public record NotificationDto(string Title, string Text, string Url, string LinkText, string Color);

public record NotificationRecipient(string UserId, string Language);

public record NotificationEvent(string Title, string ManagerName, NotificationRecipient Manager);
