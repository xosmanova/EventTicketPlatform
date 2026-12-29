using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface IFavoriteService
{
    /// <summary>Returns the events the user saved. Events that are not public at the moment, such as
    /// cancelled ones, are left out because their pages cannot be opened.</summary>
    Task<FavoritesViewModel> GetFavoritesAsync(string userId);

    /// <summary>Saves an event. Also succeeds if it was already saved.
    /// The result is "not found" when the event does not exist or is not public.</summary>
    Task<OperationResult> AddAsync(string userId, int eventId);

    /// <summary>Does nothing if the event was not saved.</summary>
    Task RemoveAsync(string userId, int eventId);
}
