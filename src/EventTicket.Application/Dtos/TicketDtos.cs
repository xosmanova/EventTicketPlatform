using System.ComponentModel.DataAnnotations;

namespace EventTicket.Application.Dtos;

/// <param name="Valid">Tickets that can be used: upcoming events first, then past ones.</param>
/// <param name="Invalid">Tickets of refunded orders and cancelled events. They have no code.</param>
public record MyTicketsDto(IReadOnlyList<EventTicketsDto> Valid, IReadOnlyList<InvalidEventTicketsDto> Invalid);

public record EventTicketsDto(
    int EventId,
    string Title,
    DateTimeOffset StartsAt,
    string Venue,
    string City,
    bool IsPast,
    IReadOnlyList<TicketDto> Tickets);

/// <param name="Code">The text to show as a QR code at the entrance.</param>
public record TicketDto(string Code, string TicketType, decimal Price, bool IsCheckedIn);

public record InvalidEventTicketsDto(
    string Title,
    DateTimeOffset StartsAt,
    string Venue,
    string City,
    bool IsEventCancelled,
    IReadOnlyList<InvalidTicketsDto> Tickets);

public record InvalidTicketsDto(string TicketType, decimal Price, int Count, bool IsRefunded);

public class CheckInRequestDto
{
    [Required, StringLength(64)]
    public string Code { get; set; } = string.Empty;
}

public record CheckedInTicketDto(
    string EventTitle,
    DateTimeOffset StartsAt,
    string TicketType,
    string AttendeeName,
    DateTimeOffset? CheckedInAt);
