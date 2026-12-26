namespace EventTicket.Domain.Entities;

public class Ticket
{
    public int Id { get; set; }

    /// <summary>Unique code encoded in the ticket's QR code.</summary>
    public string Code { get; set; } = string.Empty;

    public bool IsCheckedIn { get; set; }
    public DateTime? CheckedInAt { get; set; }

    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public int TicketTypeId { get; set; }
    public TicketType TicketType { get; set; } = null!;
}
