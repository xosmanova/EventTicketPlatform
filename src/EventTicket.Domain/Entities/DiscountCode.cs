using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Entities;

public class DiscountCode
{
    public int Id { get; set; }

    /// <summary>Stored in upper case and unique within the event.</summary>
    public string Code { get; set; } = string.Empty;

    public DiscountType Type { get; set; }
    public decimal Value { get; set; }

    /// <summary>How many orders can use the code. The number of tickets in an order does not matter.</summary>
    public int MaxUses { get; set; }

    /// <summary>Only counts paid orders. A refund gives the use back.</summary>
    public int UsedCount { get; set; }

    public DateTime ValidFrom { get; set; }

    /// <summary>The first moment at which the code no longer works.</summary>
    public DateTime ValidUntil { get; set; }

    public bool IsActive { get; set; } = true;

    public int EventId { get; set; }
    public Event Event { get; set; } = null!;

    /// <summary>Null when the code works for all ticket types of the event.</summary>
    public int? TicketTypeId { get; set; }
    public TicketType? TicketType { get; set; }

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
