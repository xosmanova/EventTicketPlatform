using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Services;

public class FavoriteTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task Favorites_belong_to_one_user()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        var other = await CreateUserAsync();
        await AddAsync(user.Id, ev);
        await AddAsync(other.Id, ev);

        await RemoveAsync(other.Id, ev);

        var card = Assert.Single((await GetAsync(user.Id)).Upcoming);
        Assert.Equal(ev.Id, card.Id);
        Assert.True(card.IsFavorite);
        Assert.Empty((await GetAsync(other.Id)).Upcoming);
    }

    [Fact]
    public async Task Saving_the_same_event_at_the_same_moment_keeps_one_favorite()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();

        var results = await AtOnce(6, _ => AddAsync(user.Id, ev));

        Assert.All(results, r => Assert.True(r.Succeeded));
        Assert.Equal(1, await Db(db => db.Favorites.CountAsync(f => f.UserId == user.Id)));
    }

    [Fact]
    public async Task The_database_refuses_a_second_favorite_for_the_same_event()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        await AddAsync(user.Id, ev);

        await Assert.ThrowsAsync<DbUpdateException>(() => Db(db =>
        {
            db.Favorites.Add(new Favorite { UserId = user.Id, EventId = ev.Id });
            return db.SaveChangesAsync();
        }));
    }

    [Theory]
    [InlineData(EventStatus.Pending)]
    [InlineData(EventStatus.Rejected)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Only_public_events_can_be_saved(EventStatus status)
    {
        var ev = await CreateEventAsync(status: status);
        var user = await CreateUserAsync();

        Assert.True((await AddAsync(user.Id, ev)).IsNotFound);
        Assert.Equal(0, await Db(db => db.Favorites.CountAsync(f => f.UserId == user.Id)));
    }

    [Fact]
    public async Task Favorites_are_split_into_upcoming_and_past_and_hide_cancelled_events()
    {
        var user = await CreateUserAsync();
        var later = await CreateEventAsync(startsInDays: 20);
        var next = await CreateEventAsync(startsInDays: 10);
        var old = await CreateEventAsync(startsInDays: -20);
        var recent = await CreateEventAsync(startsInDays: -10);
        var cancelled = await CreateEventAsync();
        foreach (var ev in new[] { later, next, old, recent, cancelled })
        {
            Assert.True((await AddAsync(user.Id, ev)).Succeeded);
        }

        await Db(db => db.Events.Where(e => e.Id == cancelled.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Status, EventStatus.Cancelled)));

        var favorites = await GetAsync(user.Id);

        Assert.Equal([next.Id, later.Id], favorites.Upcoming.Select(e => e.Id));
        Assert.Equal([recent.Id, old.Id], favorites.Past.Select(e => e.Id));
    }

    [Fact]
    public async Task Event_pages_show_only_the_visitors_own_favorites()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        var other = await CreateUserAsync();
        await AddAsync(user.Id, ev);

        Assert.True(await IsMarkedAsync(user.Id));
        Assert.False(await IsMarkedAsync(other.Id));
        Assert.False(await IsMarkedAsync(null));

        async Task<bool> IsMarkedAsync(string? userId)
        {
            var details = await Call((IEventService s) => s.GetDetailsAsync(ev.Id, userId));
            var list = await Call((IEventService s) => s.SearchAsync(new EventFilterViewModel { Search = ev.Title }, userId));
            Assert.Equal(details!.IsFavorite, Assert.Single(list.Events).IsFavorite);
            return details.IsFavorite;
        }
    }

    private Task<FavoritesViewModel> GetAsync(string userId) =>
        Call((IFavoriteService s) => s.GetFavoritesAsync(userId));

    private Task<OperationResult> AddAsync(string userId, TestEvent ev) =>
        Call((IFavoriteService s) => s.AddAsync(userId, ev.Id));

    private Task<bool> RemoveAsync(string userId, TestEvent ev) =>
        Call(async (IFavoriteService s) =>
        {
            await s.RemoveAsync(userId, ev.Id);
            return true;
        });
}
