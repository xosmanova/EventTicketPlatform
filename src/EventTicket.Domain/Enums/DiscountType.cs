namespace EventTicket.Domain.Enums;

public enum DiscountType
{
    Percentage,

    /// <summary>An amount in AZN off the whole order, not off every ticket.</summary>
    FixedAmount
}
