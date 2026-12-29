namespace EventTicket.Application.Common;

public static class ReviewRules
{
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int MaxCommentLength = 1000;
    public const int MaxReplyLength = 1000;

    /// <summary>Reviews are public, so they show "Nigar H." instead of the full name.</summary>
    public static string ShortenName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length < 2 ? fullName.Trim() : $"{parts[0]} {parts[^1].EnumerateRunes().First()}.";
    }
}
