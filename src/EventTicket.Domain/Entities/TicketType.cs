namespace EventTicket.Domain.Entities;

public class TicketType
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }

    /// <summary>With reserved seating, this is the number of seats in the rows of this type.</summary>
    public int Quantity { get; set; }
    public int SoldCount { get; set; }

    public int EventId { get; set; }
    public Event Event { get; set; } = null!;

    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}
