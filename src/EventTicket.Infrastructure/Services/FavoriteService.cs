using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Services;

public class FavoriteService(AppDbContext db, TimeProvider timeProvider) : IFavoriteService
{
    public async Task<FavoritesViewModel> GetFavoritesAsync(string userId)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var events = db.Events
            .Where(e => e.Status == EventStatus.Approved && e.Favorites.Any(f => f.UserId == userId));

        return new FavoritesViewModel
        {
            Upcoming = await events
                .Where(e => e.EndDate > now)
                .OrderBy(e => e.StartDate).ThenBy(e => e.Id)
                .Select(EventCards.ToCard(userId))
                .ToListAsync(),
            Past = await events
                .Where(e => e.EndDate <= now)
                .OrderByDescending(e => e.StartDate).ThenByDescending(e => e.Id)
                .Select(EventCards.ToCard(userId))
                .ToListAsync()
        };
    }

    public async Task<OperationResult> AddAsync(string userId, int eventId)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId && e.Status == EventStatus.Approved))
        {
            return OperationResult.NotFound();
        }

        if (await IsFavoriteAsync(userId, eventId))
        {
            return OperationResult.Success();
        }

        var favorite = new Favorite { UserId = userId, EventId = eventId };
        db.Favorites.Add(favorite);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            db.Entry(favorite).State = EntityState.Detached;

            // Another request may have saved the same event after the check. That is fine; anything else is not.
            if (!await IsFavoriteAsync(userId, eventId))
            {
                throw;
            }
        }

        return OperationResult.Success();
    }

    public async Task RemoveAsync(string userId, int eventId) =>
        await db.Favorites.Where(f => f.UserId == userId && f.EventId == eventId).ExecuteDeleteAsync();

    private Task<bool> IsFavoriteAsync(string userId, int eventId) =>
        db.Favorites.AnyAsync(f => f.UserId == userId && f.EventId == eventId);
}
