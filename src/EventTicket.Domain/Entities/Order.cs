using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Entities;

public class Order
{
    public int Id { get; set; }
    /// <summary>What the buyer paid, after the discount.</summary>
    public decimal TotalPrice { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;

    /// <summary>Null when the order was bought without a discount code.</summary>
    public int? DiscountCodeId { get; set; }
    public DiscountCode? DiscountCode { get; set; }

    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}
