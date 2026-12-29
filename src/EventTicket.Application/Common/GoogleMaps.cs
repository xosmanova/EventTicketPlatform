using System.Globalization;

namespace EventTicket.Application.Common;

public static class GoogleMaps
{
    /// <summary>Returns a link to directions. Without coordinates, Google searches for the address.</summary>
    public static string DirectionsUrl(decimal? latitude, decimal? longitude, string address)
    {
        var destination = latitude is { } lat && longitude is { } lng
            ? string.Create(CultureInfo.InvariantCulture, $"{lat},{lng}")
            : address;

        return $"https://www.google.com/maps/dir/?api=1&destination={Uri.EscapeDataString(destination)}";
    }
}
