using EventTicket.Domain.Enums;

namespace EventTicket.Application.Common;

/// <summary>The price rules of discount codes. The preview and the purchase both use them, so they always agree.</summary>
public static class Discounts
{
    public const int MaxCodeLength = 30;

    /// <summary>Codes are stored and compared in upper case. Returns null when no code was entered.</summary>
    public static string? NormalizeCode(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();

    /// <summary>The discount on a whole order. Never more than the order costs.</summary>
    public static decimal Calculate(DiscountType type, decimal value, decimal subtotal)
    {
        var discount = type == DiscountType.Percentage
            ? decimal.Round(subtotal * value / 100, 2, MidpointRounding.AwayFromZero)
            : value;

        return Math.Clamp(discount, 0, subtotal);
    }

    /// <summary>
    /// Divides an order's discount over its tickets. The parts add up to exactly the discount,
    /// so some tickets can get 0.01 AZN more than others.
    /// </summary>
    public static IReadOnlyList<decimal> Split(decimal discount, int ticketCount)
    {
        var cents = (long)(discount * 100);
        var (perTicket, rest) = Math.DivRem(cents, ticketCount);

        return Enumerable.Range(0, ticketCount)
            .Select(i => (perTicket + (i < rest ? 1 : 0)) / 100m)
            .ToList();
    }
}
