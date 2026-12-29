using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicket.Tests.Services;

public class ProfileTests(TestApp app) : AppTest(app)
{
    private const string NewPassword = "New-password-2";

    [Fact]
    public async Task The_name_is_trimmed_and_saved_for_this_user_only()
    {
        var user = await CreateUserAsync();
        var other = await CreateUserAsync();

        var result = await Call((IProfileService s) =>
            s.UpdateAsync(user.Id, new ProfileFormViewModel { FullName = "  New Name " }));

        Assert.True(result.Succeeded);
        var profile = await GetProfileAsync(user.Id);
        Assert.Equal("New Name", profile.Form.FullName);
        Assert.Equal(user.Email, profile.Email);
        Assert.Equal("Test User", (await GetProfileAsync(other.Id)).Form.FullName);
    }

    [Fact]
    public async Task The_password_changes_when_the_current_one_is_correct()
    {
        var user = await CreateUserAsync();

        Assert.True((await ChangePasswordAsync(user.Id, Password, NewPassword)).Succeeded);

        Assert.True(await HasPasswordAsync(user.Id, NewPassword));
        Assert.False(await HasPasswordAsync(user.Id, Password));
    }

    [Theory]
    [InlineData("Wrong-password-1", NewPassword, "The current password is incorrect.")]
    [InlineData(Password, "weakpassword", "Passwords must have at least one digit ('0'-'9').")]
    public async Task The_password_stays_when_the_change_is_refused(string current, string changed, string error)
    {
        var user = await CreateUserAsync();

        var result = await ChangePasswordAsync(user.Id, current, changed);

        Assert.False(result.Succeeded);
        Assert.Contains(error, result.Errors);
        Assert.True(await HasPasswordAsync(user.Id, Password));
    }

    [Fact]
    public async Task Unknown_users_are_not_found()
    {
        Assert.Null(await Call((IProfileService s) => s.GetProfileAsync("unknown")));
        Assert.True((await Call((IProfileService s) =>
            s.UpdateAsync("unknown", new ProfileFormViewModel { FullName = "Name" }))).IsNotFound);
        Assert.True((await ChangePasswordAsync("unknown", Password, NewPassword)).IsNotFound);
    }

    [Fact]
    public async Task Order_history_has_only_the_users_own_orders_newest_first()
    {
        var first = await CreateEventAsync();
        var second = await CreateEventAsync();
        var user = await CreateUserAsync();
        var older = await BuyAsync(user.Id, first, 3);
        var newer = await BuyAsync(user.Id, second);
        await BuyAsync((await CreateUserAsync()).Id, first);

        // 22:30 UTC is already the next day in Azerbaijan.
        await Db(db => db.Orders.Where(o => o.Id == older.OrderId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.CreatedAt, new DateTime(2026, 1, 1, 22, 30, 0))));

        var orders = (await GetProfileAsync(user.Id)).Orders;

        Assert.Equal([newer.OrderId, older.OrderId], orders.Select(o => o.Id));
        Assert.Equal(new DateTime(2026, 1, 2, 2, 30, 0), orders[1].CreatedAt);
        Assert.Equal(60, orders[1].TotalPrice);
        Assert.Equal(first.Title, Assert.Single(orders[1].EventTitles));
        Assert.Equal(second.Title, Assert.Single(orders[0].EventTitles));
    }

    [Fact]
    public async Task Order_history_shows_every_status()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        var statuses = Enum.GetValues<OrderStatus>();
        foreach (var status in statuses)
        {
            var order = await BuyAsync(user.Id, ev);
            await Db(db => db.Orders.Where(o => o.Id == order.OrderId)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, status)));
        }

        var orders = (await GetProfileAsync(user.Id)).Orders;

        Assert.Equal(statuses.Order(), orders.Select(o => o.Status).Order());
    }

    [Fact]
    public async Task An_order_for_several_events_shows_each_name_once()
    {
        var first = await CreateEventAsync();
        var second = await CreateEventAsync();
        var user = await CreateUserAsync();
        var order = await BuyAsync(user.Id, first, 2);
        await Db(db =>
        {
            db.Tickets.Add(new Ticket { OrderId = order.OrderId, TicketTypeId = second.TicketTypeId, Code = $"{Guid.NewGuid():N}" });
            return db.SaveChangesAsync();
        });

        var titles = Assert.Single((await GetProfileAsync(user.Id)).Orders).EventTitles;

        Assert.Equal(new[] { first.Title, second.Title }.Order(), titles.Order());
    }

    private async Task<ProfileViewModel> GetProfileAsync(string userId) =>
        (await Call((IProfileService s) => s.GetProfileAsync(userId)))!;

    private Task<bool> HasPasswordAsync(string userId, string password) =>
        Call(async (UserManager<AppUser> users) =>
            await users.CheckPasswordAsync((await users.FindByIdAsync(userId))!, password));

    /// <summary>Renewing the login needs a web request, so this creates an empty one.</summary>
    private async Task<OperationResult> ChangePasswordAsync(string userId, string current, string changed)
    {
        await using var scope = App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext =
            new DefaultHttpContext { RequestServices = scope.ServiceProvider };

        return await scope.ServiceProvider.GetRequiredService<IProfileService>().ChangePasswordAsync(
            userId,
            new ChangePasswordViewModel { CurrentPassword = current, NewPassword = changed, ConfirmPassword = changed });
    }
}
