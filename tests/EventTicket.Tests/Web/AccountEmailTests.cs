using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using EventTicket.Application.Dtos;
using EventTicket.Application.Emails;
using EventTicket.Application.Interfaces;
using EventTicket.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Web;

/// <summary>The pages that send emails to users, and the pages that their links open.</summary>
public class AccountEmailTests(TestApp app) : WebTest(app)
{
    [Fact]
    public async Task New_users_can_browse_but_only_buy_after_opening_the_link_in_the_email()
    {
        var ev = await CreateEventAsync();
        var details = $"/Events/Details/{ev.Id}";
        var address = $"{Guid.NewGuid():N}@example.com";
        var client = App.CreateClient();
        var home = await PostAsync(client, "/Account/Register", new()
        {
            ["FullName"] = "Buy cheap pills", ["Email"] = address, ["Password"] = Password, ["ConfirmPassword"] = Password
        });
        Assert.Contains("We sent you an email with a link", home);

        var email = Assert.Single(await EmailsToAsync(address));
        Assert.Equal("Confirm your email address", email.Subject);
        // Nobody can use the form to send their own text to a stranger.
        Assert.DoesNotContain("pills", email.Html + email.Text);

        var page = await client.GetStringAsync(details);
        Assert.Contains("Confirm your email address to buy tickets.", page);
        Assert.DoesNotContain("Purchase.Quantity", page);

        // The link also works in a browser that is not logged in.
        Assert.Contains("You can buy tickets now.", await App.CreateClient().GetStringAsync(GetLink(email)));

        Assert.Contains("Purchase.Quantity", await client.GetStringAsync(details));
        var tickets = await PostAsync(client, details, new()
        {
            ["Purchase.TicketTypeId"] = $"{ev.TicketTypeId}", ["Purchase.Quantity"] = "1"
        });
        Assert.Contains("Your purchase is complete.", tickets);
    }

    [Fact]
    public async Task A_wrong_confirmation_link_confirms_nothing()
    {
        var user = await CreateUserAsync(confirmed: false);
        var other = await CreateUserAsync(confirmed: false);
        await Call((IAccountService s) => s.ResendConfirmationAsync(other.Id));
        var link = GetLink(Assert.Single(await EmailsToAsync(other.Email)));

        foreach (var url in new[] { link.Replace(other.Id, user.Id), "/Account/ConfirmEmail", $"/Account/ConfirmEmail?userId={user.Id}&token=x" })
        {
            Assert.Contains("not valid or has expired", await App.CreateClient().GetStringAsync(url));
        }

        Assert.False(await Call((IAccountService s) => s.IsEmailConfirmedAsync(user.Id)));
    }

    [Fact]
    public async Task The_confirmation_email_can_be_sent_again_but_not_twice_in_a_minute()
    {
        const string resend = "/Account/ResendConfirmation";
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync(confirmed: false);
        var client = await LoginAsync(user);
        Assert.Contains("Resend confirmation email", await client.GetStringAsync("/Profile"));

        // The button on the event page returns to the event.
        var details = $"/Events/Details/{ev.Id}";
        var returnUrl = $"{resend}?returnUrl={Uri.EscapeDataString(details)}";
        Assert.Contains($"formaction=\"{returnUrl}\"", await client.GetStringAsync(details));
        var page = await PostAsync(client, details, returnUrl, []);
        Assert.Contains("We sent you a new confirmation email.", page);
        Assert.Contains(ev.Title, page);

        Assert.Contains("less than a minute ago", await PostAsync(client, "/Profile", resend, []));
        await client.GetStringAsync(GetLink(Assert.Single(await EmailsToAsync(user.Email))));

        Assert.DoesNotContain("Resend confirmation email", await client.GetStringAsync("/Profile"));
        Assert.Contains("already confirmed", await PostAsync(client, "/Profile", resend, []));
    }

    [Fact]
    public async Task The_API_refuses_orders_of_unconfirmed_users()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync(confirmed: false);
        var client = App.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = Password });
        var token = await login.Content.ReadFromJsonAsync<TokenDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);

        var response = await client.PostAsJsonAsync(
            "/api/orders", new { eventId = ev.Id, ticketTypeId = ev.TicketTypeId, quantity = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Confirm your email address", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_forgotten_password_is_replaced_with_the_link_in_the_email()
    {
        const string newPassword = "New-password-2";
        var user = await CreateUserAsync();
        Assert.Contains("href=\"/Account/ForgotPassword\"", await App.CreateClient().GetStringAsync("/Account/Login"));

        // Too many failed attempts lock the account for a few minutes. The new password ends that.
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(user, "Wrong-password-1");
        }

        await ForgotAsync(user.Email!);
        await ForgotAsync(user.Email!); // Less than a minute later, so it sends nothing.
        var email = Assert.Single(await EmailsToAsync(user.Email));
        Assert.Equal("Reset your password", email.Subject);
        var link = GetLink(email);

        Assert.Contains("must have at least one digit", await ResetAsync("No-digits"));
        Assert.Contains("Your password was changed.", await ResetAsync(newPassword));
        Assert.Contains("This link is not valid or has expired.", await ResetAsync("Other-password-3"));

        Assert.False(await IsLoggedInAsync(Password));
        Assert.True(await IsLoggedInAsync(newPassword));

        async Task<bool> IsLoggedInAsync(string password) =>
            (await (await LoginAsync(user, password)).GetAsync("/Profile")).RequestMessage!.RequestUri!.AbsolutePath == "/Profile";

        // Sends the hidden fields that the page of the link has, like a browser.
        async Task<string> ResetAsync(string password)
        {
            var client = App.CreateClient();
            var page = await client.GetStringAsync(link);
            return await PostAsync(client, link, "/Account/ResetPassword", new()
            {
                ["UserId"] = HiddenField(page, "UserId"), ["Token"] = HiddenField(page, "Token"),
                ["NewPassword"] = password, ["ConfirmPassword"] = password
            });
        }
    }

    [Fact]
    public async Task Resetting_the_password_does_not_open_an_account_that_an_admin_locked()
    {
        var user = await CreateUserAsync();
        var admin = await CreateUserAsync(Domain.Constants.RoleNames.Admin);
        await Call((IAdminUserService s) => s.LockAsync(admin.Id, user.Id));
        await ForgotAsync(user.Email!);
        var link = new Uri(GetLink(Assert.Single(await EmailsToAsync(user.Email)), relative: false));
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(link.Query);

        var result = await Call((IAccountService s) => s.ResetPasswordAsync(new()
        {
            UserId = query["userId"]!, Token = query["token"]!, NewPassword = "New-password-2", ConfirmPassword = "New-password-2"
        }));

        Assert.True(result.Succeeded);
        Assert.Equal(DateTimeOffset.MaxValue, await Db(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.LockoutEnd).SingleAsync()));
    }

    [Fact]
    public async Task The_forgot_password_page_does_not_tell_who_has_an_account()
    {
        var unknown = $"{Guid.NewGuid():N}@example.com";

        Assert.Equal(WithoutToken(await ForgotAsync((await CreateUserAsync()).Email!)), WithoutToken(await ForgotAsync(unknown)));

        Assert.Empty(await EmailsToAsync(unknown));

        // The antiforgery token of the language switcher is random.
        static string WithoutToken(string page)
        {
            Assert.Matches(AntiforgeryToken(), page);
            return AntiforgeryToken().Replace(page, "");
        }
    }

    [Fact]
    public async Task My_Tickets_has_a_PDF_for_each_order_that_only_the_buyer_can_download()
    {
        var ev = await CreateEventAsync();
        var buyer = await CreateUserAsync();
        var first = await BuyAsync(buyer.Id, ev);
        var second = await BuyAsync(buyer.Id, ev, quantity: 2);
        var client = await LoginAsync(buyer);

        var page = await client.GetStringAsync("/Tickets");
        Assert.Contains($"href=\"/Tickets/Pdf/{first.OrderId}\"", page);
        Assert.Contains($"href=\"/Tickets/Pdf/{second.OrderId}\"", page);

        var pdf = await client.GetAsync($"/Tickets/Pdf/{first.OrderId}");
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"tickets-order-{first.OrderId}.pdf", pdf.Content.Headers.ContentDisposition!.FileName);

        var stranger = await LoginAsync(await CreateUserAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/Tickets/Pdf/{first.OrderId}")).StatusCode);

        // Refunded tickets are not valid, so there is no PDF any more.
        await Call((IAdminOrderService s) => s.RefundAsync(first.OrderId));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Tickets/Pdf/{first.OrderId}")).StatusCode);
        Assert.DoesNotContain($"/Tickets/Pdf/{first.OrderId}\"", await client.GetStringAsync("/Tickets"));
    }

    private Task<string> ForgotAsync(string email) =>
        PostAsync(App.CreateClient(), "/Account/ForgotPassword", new() { ["Email"] = email });

    /// <summary>The address of the button. The HTML and the plain text must have the same one.</summary>
    private static string GetLink(EmailMessage email, bool relative = true)
    {
        var link = Regex.Match(email.Text, $@"{Regex.Escape(TestApp.BaseUrl)}/Account/\S+").Value;
        Assert.NotEmpty(link);
        Assert.Contains($"href=\"{WebUtility.HtmlEncode(link)}\"", email.Html);
        return relative ? link[TestApp.BaseUrl.Length..] : link;
    }

    private static string HiddenField(string page, string name) =>
        WebUtility.HtmlDecode(Regex.Match(page, $"name=\"{name}\" value=\"([^\"]*)\"").Groups[1].Value);
}
