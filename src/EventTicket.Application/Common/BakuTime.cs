namespace EventTicket.Application.Common;

/// <summary>Dates are stored in UTC and shown in Azerbaijan time, which is UTC+4 all year.</summary>
public static class BakuTime
{
    public const int UtcOffsetHours = 4;

    public static DateTime FromUtc(DateTime utc) => utc.AddHours(UtcOffsetHours);

    public static DateTime ToUtc(DateTime local) => local.AddHours(-UtcOffsetHours);

    /// <summary>Adds the UTC offset to a date that is already in Azerbaijan time.</summary>
    public static DateTimeOffset WithOffset(DateTime local) =>
        new(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), TimeSpan.FromHours(UtcOffsetHours));

    /// <summary>Returns the UTC moment at which the given day starts in Azerbaijan.</summary>
    public static DateTime StartOfDayUtc(DateOnly day) => day.ToDateTime(TimeOnly.MinValue).AddHours(-UtcOffsetHours);
}
