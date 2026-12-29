namespace EventTicket.Domain.Entities;

public class Ticket
{
    public int Id { get; set; }

    /// <summary>Unique code encoded in the ticket's QR code.</summary>
    public string Code { get; set; } = string.Empty;

    public bool IsCheckedIn { get; set; }
    public DateTime? CheckedInAt { get; set; }

    /// <summary>The price of the ticket type when the ticket was bought. Later price changes do not affect it.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>This ticket's part of the order's discount. The buyer paid UnitPrice - DiscountAmount.</summary>
    public decimal DiscountAmount { get; set; }

    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public int TicketTypeId { get; set; }
    public TicketType TicketType { get; set; } = null!;
}
