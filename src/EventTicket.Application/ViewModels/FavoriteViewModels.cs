namespace EventTicket.Application.ViewModels;

public class FavoritesViewModel
{
    /// <summary>Events that have not ended yet, the next one first.</summary>
    public required IReadOnlyList<EventCardViewModel> Upcoming { get; init; }

    /// <summary>Events that have ended, the latest one first.</summary>
    public required IReadOnlyList<EventCardViewModel> Past { get; init; }
}

/// <summary>The heart button of one event.</summary>
public record FavoriteButtonViewModel(int EventId, string Title, bool IsFavorite);
