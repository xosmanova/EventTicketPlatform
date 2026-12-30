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
    /// Divides an order's discount over its tickets in proportion to their prices. The parts add up to exactly the
    /// discount, so of tickets with the same price some can get 0.01 AZN more than others. No part is more than its price.
    /// </summary>
    public static IReadOnlyList<decimal> Split(decimal discount, IReadOnlyList<decimal> prices)
    {
        var total = prices.Sum();
        if (total == 0)
        {
            return prices.Select(_ => 0m).ToList();
        }

        // Rounds the running total up and not the single parts, so the rounding never adds up to a difference.
        var parts = new List<decimal>(prices.Count);
        decimal priceSoFar = 0, discountSoFar = 0;
        foreach (var price in prices)
        {
            priceSoFar += price;
            var next = decimal.Ceiling(discount * 100 * priceSoFar / total) / 100;
            parts.Add(next - discountSoFar);
            discountSoFar = next;
        }

        return parts;
    }
}
