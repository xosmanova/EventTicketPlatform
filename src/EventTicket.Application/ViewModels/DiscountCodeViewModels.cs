using System.ComponentModel.DataAnnotations;
using EventTicket.Application.Common;
using EventTicket.Domain.Enums;

namespace EventTicket.Application.ViewModels;

// All dates in these models are in Azerbaijan time.

public enum DiscountCodeStatus
{
    Active,
    Inactive,
    Scheduled,
    Expired,
    UsedUp
}

public class EventDiscountCodesViewModel
{
    public int EventId { get; init; }
    public required string EventTitle { get; init; }
    public bool CanEdit { get; init; }
    public required IReadOnlyList<DiscountCodeViewModel> Codes { get; init; }
}

public class DiscountCodeViewModel
{
    public int Id { get; init; }
    public required string Code { get; init; }
    public DiscountType Type { get; init; }
    public decimal Value { get; init; }

    /// <summary>Null when the code works for all ticket types.</summary>
    public string? TicketTypeName { get; init; }

    public int UsedCount { get; init; }
    public int MaxUses { get; init; }

    /// <summary>The discounts of all paid orders with this code together.</summary>
    public decimal TotalDiscount { get; init; }

    public DateTime ValidFrom { get; init; }
    public DateTime ValidUntil { get; init; }
    public bool IsActive { get; init; }
    public DiscountCodeStatus Status { get; init; }
}

public record TicketTypeOption(int Id, string Name);

public class DiscountCodeEditViewModel
{
    /// <summary>Null for a new code.</summary>
    public int? Id { get; init; }

    public int EventId { get; init; }
    public required string EventTitle { get; init; }
    public int UsedCount { get; init; }

    /// <summary>True when any order has the code, also a refunded one.</summary>
    public bool HasOrders { get; init; }

    public bool CanEdit { get; init; }
    public required IReadOnlyList<TicketTypeOption> TicketTypes { get; init; }
    public required DiscountCodeFormViewModel Form { get; set; }
}

public class DiscountCodeFormViewModel
{
    [Required, StringLength(Discounts.MaxCodeLength, MinimumLength = 3)]
    [Display(Name = "Code")]
    public string Code { get; set; } = string.Empty;

    [Required, Display(Name = "Discount type")]
    public DiscountType? Type { get; set; }

    [Required, Range(0.01, 100000)]
    [Display(Name = "Value")]
    public decimal? Value { get; set; }

    [Required, Range(1, 100000)]
    [Display(Name = "Maximum uses")]
    public int? MaxUses { get; set; }

    [Required, Display(Name = "Valid from")]
    public DateTime? ValidFrom { get; set; }

    [Required, Display(Name = "Valid until")]
    public DateTime? ValidUntil { get; set; }

    [Display(Name = "Ticket type")]
    public int? TicketTypeId { get; set; }
}
