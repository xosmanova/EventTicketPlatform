using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Services;

public class ReviewTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task A_user_who_had_a_paid_ticket_can_review_after_the_event()
    {
        var user = await CreateUserAsync();
        var ev = await CreatePastEventAsync(user);
        Assert.True((await GetAsync(ev, user.Id)).CanReview);

        await ReviewAsync(user.Id, ev, 4, "  Good\nshow ");

        var reviews = await GetAsync(ev, user.Id);
        var review = Assert.Single(reviews.Reviews.Items);
        Assert.Equal((4, "Good\nshow", "Test U."), (review.Rating, review.Comment, review.AuthorName));
        Assert.Equal(new OwnReviewViewModel(4, false), reviews.OwnReview);
        Assert.False(reviews.CanReview);
    }

    [Fact]
    public async Task A_user_without_a_ticket_cannot_review()
    {
        var ev = await CreatePastEventAsync(await CreateUserAsync());

        await AssertRefusedAsync((await CreateUserAsync()).Id, ev, "had a ticket");
    }

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Refunded)]
    public async Task A_ticket_that_is_not_paid_is_not_enough(OrderStatus status)
    {
        var user = await CreateUserAsync();
        var ev = await CreatePastEventAsync(user);
        await Db(db => db.Orders.Where(o => o.UserId == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, status)));

        await AssertRefusedAsync(user.Id, ev, "had a ticket");
    }

    [Fact]
    public async Task An_event_cannot_be_reviewed_before_it_has_ended()
    {
        var user = await CreateUserAsync();
        var ev = await CreateEventAsync();
        await BuyAsync(user.Id, ev);
        await AssertRefusedAsync(user.Id, ev, "after it has ended");

        // It has started, but is not over.
        await Db(db => db.Events.Where(e => e.Id == ev.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.StartDate, DateTime.UtcNow.AddHours(-1))));
        await AssertRefusedAsync(user.Id, ev, "after it has ended");
    }

    [Theory]
    [InlineData(EventStatus.Pending)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Events_that_are_not_public_have_no_reviews(EventStatus status)
    {
        var user = await CreateUserAsync();
        var ev = await CreatePastEventAsync(user);
        await Db(db => db.Events.Where(e => e.Id == ev.Id).ExecuteUpdateAsync(s => s.SetProperty(e => e.Status, status)));

        Assert.True((await TryReviewAsync(user.Id, ev)).IsNotFound);
        Assert.Null(await Call((IReviewService s) => s.GetForEventAsync(ev.Id, 1, 10)));
    }

    [Fact]
    public async Task A_user_can_review_an_event_only_once_even_at_the_same_moment()
    {
        var user = await CreateUserAsync();
        var ev = await CreatePastEventAsync(user);

        var results = await AtOnce(6, _ => TryReviewAsync(user.Id, ev));

        Assert.Single(results, r => r.Succeeded);
        Assert.All(results.Where(r => !r.Succeeded), r => Assert.Contains("already reviewed", Assert.Single(r.Errors)));
        Assert.Equal(1, await Db(db => db.Reviews.CountAsync(r => r.EventId == ev.Id)));
    }

    [Fact]
    public async Task The_database_refuses_a_second_review_and_a_wrong_rating()
    {
        var user = await CreateUserAsync();
        var other = await CreateUserAsync();
        var ev = await CreatePastEventAsync(user);
        await ReviewAsync(user.Id, ev);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(user.Id, 5));
        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(other.Id, 6));
        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(other.Id, 0));

        Task<int> AddAsync(string userId, int rating) => Db(db =>
        {
            db.Reviews.Add(new Review { EventId = ev.Id, UserId = userId, Rating = rating });
            return db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task Users_change_and_delete_only_their_own_review()
    {
        var user = await CreateUserAsync();
        var other = await CreateUserAsync();
        var ev = await CreatePastEventAsync(user, other);
        await ReviewAsync(user.Id, ev, 5, "Mine");

        Assert.True((await UpdateAsync(other.Id, ev, 1, "Changed")).IsNotFound);
        Assert.True((await DeleteAsync(other.Id, ev)).IsNotFound);
        Assert.Equal("Mine", Assert.Single((await GetAsync(ev)).Reviews.Items).Comment);

        Assert.True((await UpdateAsync(user.Id, ev, 2, " ")).Succeeded);
        var changed = Assert.Single((await GetAsync(ev)).Reviews.Items);
        Assert.Equal((2, null), (changed.Rating, changed.Comment));

        Assert.True((await DeleteAsync(user.Id, ev)).Succeeded);
        Assert.Equal(0, (await GetAsync(ev)).Count);
        await ReviewAsync(user.Id, ev);
    }

    [Fact]
    public async Task Hidden_reviews_do_not_count_until_they_are_shown_again()
    {
        var users = new[] { await CreateUserAsync(), await CreateUserAsync(), await CreateUserAsync() };
        var ev = await CreatePastEventAsync(users);
        await ReviewAsync(users[0].Id, ev, 5);
        await ReviewAsync(users[1].Id, ev, 4);
        var hiddenId = await ReviewAsync(users[2].Id, ev, 1, "Rude");
        await Call((IFavoriteService s) => s.AddAsync(users[0].Id, ev.Id));
        await AssertAverageAsync(10 / 3.0, 3);

        await SetHiddenAsync(hiddenId, true);
        await AssertAverageAsync(4.5, 2);
        var reviews = await GetAsync(ev);
        Assert.Equal([1, 1, 0, 0, 0], reviews.Breakdown.Select(b => b.Count));
        Assert.DoesNotContain(reviews.Reviews.Items, r => r.Id == hiddenId);

        // The author cannot get around it.
        Assert.True((await UpdateAsync(users[2].Id, ev, 1, "Rude again")).Succeeded);
        Assert.False((await DeleteAsync(users[2].Id, ev)).Succeeded);
        Assert.False((await TryReviewAsync(users[2].Id, ev)).Succeeded);
        await AssertAverageAsync(4.5, 2);
        Assert.True((await GetAsync(ev, users[2].Id)).OwnReview!.IsHidden);

        await SetHiddenAsync(hiddenId, false);
        await AssertAverageAsync(10 / 3.0, 3);
        Assert.True((await SetHiddenAsync(int.MaxValue, true)).IsNotFound);

        async Task AssertAverageAsync(double average, int count)
        {
            var current = await GetAsync(ev);
            Assert.Equal(average, current.AverageRating!.Value, 5);
            Assert.Equal(count, current.Count);
            var card = Assert.Single((await Call((IFavoriteService s) => s.GetFavoritesAsync(users[0].Id))).Past);
            Assert.Equal(average, card.AverageRating!.Value, 5);
        }
    }

    [Fact]
    public async Task An_event_without_visible_reviews_has_no_average()
    {
        var user = await CreateUserAsync();
        var ev = await CreatePastEventAsync(user);
        await SetHiddenAsync(await ReviewAsync(user.Id, ev), true);

        var reviews = await GetAsync(ev);

        Assert.Null(reviews.AverageRating);
        Assert.Equal(0, reviews.Count);
    }

    [Fact]
    public async Task Reviews_have_pages_with_the_newest_first()
    {
        var users = new[] { await CreateUserAsync(), await CreateUserAsync(), await CreateUserAsync() };
        var ev = await CreatePastEventAsync(users);
        var ids = new List<int>();
        foreach (var user in users)
        {
            ids.Add(await ReviewAsync(user.Id, ev));
        }

        var first = (await Call((IReviewService s) => s.GetForEventAsync(ev.Id, 1, 2)))!;
        var second = (await Call((IReviewService s) => s.GetForEventAsync(ev.Id, 2, 2)))!;

        Assert.Equal([ids[2], ids[1]], first.Reviews.Items.Select(r => r.Id));
        Assert.Equal([ids[0]], second.Reviews.Items.Select(r => r.Id));
        Assert.Equal((2, 3), (second.Reviews.TotalPages, second.Count));
    }

    [Fact]
    public async Task Managers_see_and_answer_only_reviews_of_their_own_events()
    {
        var user = await CreateUserAsync();
        var ev = await CreatePastEventAsync(user);
        var other = (await CreateUserAsync(RoleNames.Manager)).Id;
        var id = await ReviewAsync(user.Id, ev);

        Assert.Empty((await GetPanelAsync(other)).Reviews.Items);
        Assert.Empty((await GetPanelAsync(other, ev.Id)).Reviews.Items);
        Assert.True((await ReplyAsync(other, id, "Not mine")).IsNotFound);
        Assert.Null(Assert.Single((await GetAsync(ev)).Reviews.Items).ManagerReply);

        Assert.Equal(id, Assert.Single((await GetPanelAsync(ev.ManagerId)).Reviews.Items).Id);
        Assert.True((await ReplyAsync(ev.ManagerId, id, " Thanks ")).Succeeded);
        Assert.True((await ReplyAsync(ev.ManagerId, id, "Thank you")).Succeeded);

        // A review has one reply, so the second one replaced the first.
        var review = Assert.Single((await GetAsync(ev)).Reviews.Items);
        Assert.Equal("Thank you", review.ManagerReply);
        Assert.NotNull(review.RepliedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("long")]
    public async Task A_reply_needs_text_of_a_valid_length(string? reply)
    {
        var user = await CreateUserAsync();
        var ev = await CreatePastEventAsync(user);
        var id = await ReviewAsync(user.Id, ev);

        var text = reply == "long" ? new string('a', ReviewRules.MaxReplyLength + 1) : reply;

        Assert.False((await ReplyAsync(ev.ManagerId, id, text)).Succeeded);
    }

    [Fact]
    public async Task Hidden_reviews_cannot_get_a_reply()
    {
        var user = await CreateUserAsync();
        var ev = await CreatePastEventAsync(user);
        var id = await ReviewAsync(user.Id, ev);
        await SetHiddenAsync(id, true);

        var result = await ReplyAsync(ev.ManagerId, id, "Thanks");

        Assert.False(result.Succeeded);
        Assert.False(result.IsNotFound);
        Assert.True(Assert.Single((await GetPanelAsync(ev.ManagerId)).Reviews.Items).IsHidden);
    }

    [Theory]
    [InlineData("Nigar Huseynova", "Nigar H.")]
    [InlineData("Anna Maria Əliyeva", "Anna Ə.")]
    [InlineData(" Madonna ", "Madonna")]
    public void Public_names_are_short(string fullName, string expected) =>
        Assert.Equal(expected, ReviewRules.ShortenName(fullName));

    private async Task AssertRefusedAsync(string userId, TestEvent ev, string message)
    {
        Assert.False((await GetAsync(ev, userId)).CanReview);
        Assert.Contains(message, Assert.Single((await Call((IReviewService s) => s.GetForEditAsync(userId, ev.Id))).Errors));
        Assert.Contains(message, Assert.Single((await TryReviewAsync(userId, ev)).Errors));
        Assert.Equal(0, await Db(db => db.Reviews.CountAsync(r => r.EventId == ev.Id)));
    }

    private async Task<EventReviewsViewModel> GetAsync(TestEvent ev, string? userId = null) =>
        (await Call((IReviewService s) => s.GetForEventAsync(ev.Id, 1, 10, userId)))!;

    private Task<OperationResult> UpdateAsync(string userId, TestEvent ev, int rating, string comment) =>
        Call((IReviewService s) => s.UpdateAsync(userId, ev.Id, new ReviewFormViewModel { Rating = rating, Comment = comment }));

    private Task<OperationResult> DeleteAsync(string userId, TestEvent ev) =>
        Call((IReviewService s) => s.DeleteAsync(userId, ev.Id));

    private Task<OperationResult> SetHiddenAsync(int reviewId, bool isHidden) =>
        Call((IAdminReviewService s) => s.SetHiddenAsync(reviewId, isHidden));

    private Task<ManagerReviewsViewModel> GetPanelAsync(string managerId, int? eventId = null) =>
        Call((IManagerReviewService s) => s.GetReviewsAsync(managerId, eventId, 1));

    private Task<OperationResult> ReplyAsync(string managerId, int reviewId, string? reply) =>
        Call((IManagerReviewService s) => s.ReplyAsync(managerId, reviewId, reply));
}
