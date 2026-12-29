using System.Net;
using System.Text.RegularExpressions;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Tests.Setup;
using EventTicket.Web.Controllers.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EventTicket.Tests.Web;

public partial class WebsiteTests(TestApp app) : AppTest(app)
{
    /// <summary>A new action that nobody protected makes this test fail, until it is added here on purpose.</summary>
    [Fact]
    public void Only_these_actions_are_public()
    {
        string[] expected =
        [
            "Account.AccessDenied", "Account.Login", "Account.Logout", "Account.Register",
            "AuthApi.Login", "CategoriesApi.GetCategories", "Events.Calendar", "Events.Details", "Events.Index",
            "EventsApi.GetEvent", "EventsApi.GetEvents", "Home.Error", "Home.HttpStatus", "Home.Index", "Home.Privacy",
            "ReviewsApi.GetReviews", "VenuesApi.GetVenues"
        ];

        var actual = Actions()
            .Where(a => a.Access.Count == 0)
            .Select(a => $"{a.Action.ControllerName}.{a.Action.ActionName}")
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Panels_need_their_role_and_the_API_accepts_only_JWTs()
    {
        var actions = Actions().ToList();

        AssertRole("Admin", RoleNames.Admin);
        AssertRole("Manager", RoleNames.Manager);
        Assert.All(
            actions.Where(a => a.Action.ControllerTypeInfo.IsAssignableTo(typeof(ApiControllerBase)) && a.Access.Count > 0),
            a => Assert.Contains(a.Access, x => x.AuthenticationSchemes == "Bearer"));

        void AssertRole(string area, string role)
        {
            var inArea = actions.Where(a => a.Action.RouteValues.TryGetValue("area", out var value) && value == area).ToList();
            Assert.NotEmpty(inArea);
            Assert.All(inArea, a => Assert.Contains(a.Access, x => x.Roles == role));
        }
    }

    [Fact]
    public async Task The_event_page_and_My_Tickets_offer_the_calendar_file_and_Google_Calendar()
    {
        var ev = await CreateEventAsync();
        var user = await CreateUserAsync();
        await BuyAsync(user.Id, ev);
        var client = await LoginAsync(user);

        foreach (var page in new[] { $"/Events/Details/{ev.Id}", "/Tickets" })
        {
            var html = await client.GetStringAsync(page);
            Assert.Contains($"href=\"/Events/Calendar/{ev.Id}\"", html);
            Assert.Contains("https://calendar.google.com/calendar/render?action=TEMPLATE", html);
        }

        var response = await App.CreateClient().GetAsync($"/Events/Calendar/{ev.Id}");

        Assert.Equal("text/calendar", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal($"event-{ev.Id}.ics", response.Content.Headers.ContentDisposition.FileName);
        Assert.Contains($"URL:{TestApp.BaseUrl}/Events/Details/{ev.Id}\r\n", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Buying_on_the_website_needs_a_login()
    {
        var ev = await CreateEventAsync();
        var client = App.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.PostAsync($"/Events/Details/{ev.Id}", new FormUrlEncodedContent([]));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task The_heart_button_saves_and_removes_a_favorite()
    {
        var ev = await CreateEventAsync();
        var client = await LoginAsync(await CreateUserAsync());
        var details = $"/Events/Details/{ev.Id}";
        Assert.Contains("aria-pressed=\"false\"", await client.GetStringAsync(details));

        Assert.Equal(HttpStatusCode.NoContent, (await SetFavoriteAsync(client, ev, true)).StatusCode);
        Assert.Contains("aria-pressed=\"true\"", await client.GetStringAsync(details));
        Assert.Contains(ev.Title, await client.GetStringAsync("/Favorites"));

        Assert.Equal(HttpStatusCode.NoContent, (await SetFavoriteAsync(client, ev, false)).StatusCode);
        Assert.Contains("aria-pressed=\"false\"", await client.GetStringAsync(details));
        Assert.DoesNotContain(ev.Title, await client.GetStringAsync("/Favorites"));
    }

    [Fact]
    public async Task Anonymous_visitors_are_asked_to_log_in_to_save_a_favorite()
    {
        var ev = await CreateEventAsync();
        var client = App.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var page = await client.GetStringAsync($"/Events/Details/{ev.Id}");
        Assert.Contains($"href=\"/Account/Login?returnUrl=%2FEvents%2FDetails%2F{ev.Id}\"", page);
        Assert.DoesNotContain("data-favorite", page);

        // The script relies on this answer when a login has expired.
        var request = new HttpRequestMessage(HttpMethod.Post, $"/Favorites/Set/{ev.Id}");
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode);

        Assert.Contains("/Account/Login", (await client.GetAsync("/Favorites")).Headers.Location!.ToString());
    }

    [Fact]
    public async Task FluentValidation_errors_are_shown_next_to_the_field()
    {
        var client = App.CreateClient();
        var page = await PostAsync(client, "/Account/Register", new()
        {
            ["FullName"] = "Test", ["Email"] = "name@host", ["Password"] = Password, ["ConfirmPassword"] = Password
        });

        Assert.Contains("Enter a complete email address", page);
    }

    [Fact]
    public async Task FluentValidation_errors_are_shown_in_forms_with_a_prefix()
    {
        var ev = await CreateEventAsync();
        var client = await LoginAsync(await CreateUserAsync(RoleNames.Manager));

        var page = await PostAsync(client, "/Manager/Events/Create", new()
        {
            ["Form.Title"] = "Backwards", ["Form.Description"] = "Text",
            ["Form.CategoryId"] = $"{ev.CategoryId}", ["Form.VenueId"] = $"{ev.VenueId}",
            ["Form.StartDate"] = "2035-01-02T10:00", ["Form.EndDate"] = "2035-01-01T10:00"
        });

        Assert.Matches("""data-valmsg-for="Form.EndDate"[^>]*>The event must end after it starts\.""", page);
    }

    [Fact]
    public async Task Admins_set_the_coordinates_that_the_event_page_shows_on_a_map()
    {
        var ev = await CreateEventAsync();
        var admin = await LoginAsync(await CreateUserAsync(RoleNames.Admin));
        var editUrl = $"/Admin/Venues/Edit/{ev.VenueId}";

        var withoutMap = await GetEventPageAsync();
        Assert.DoesNotContain("venue-map", withoutMap);
        Assert.DoesNotContain("leaflet", withoutMap);
        Assert.Contains("https://www.google.com/maps/dir/?api=1&amp;destination=Venue%20", withoutMap);

        Assert.Contains("The venue was saved.", await SaveAsync("40.368441", "49.832779"));
        var withMap = await GetEventPageAsync();
        Assert.Contains("data-latitude=\"40.368441\" data-longitude=\"49.832779\"", withMap);
        Assert.Contains("leaflet.js", withMap);
        Assert.Contains("destination=40.368441%2C49.832779", withMap);

        // The form must show every digit, or saving it again would move the venue.
        var form = await admin.GetStringAsync(editUrl);
        Assert.Contains("value=\"40.368441\"", form);
        Assert.Contains("value=\"49.832779\"", form);

        Assert.Contains("The field Latitude must be between -90 and 90.", await SaveAsync("91", "49.8"));
        Assert.Contains("Enter both the latitude and the longitude", await SaveAsync("40.4", ""));

        Assert.Contains("The venue was saved.", await SaveAsync("", ""));
        Assert.DoesNotContain("venue-map", await GetEventPageAsync());

        Task<string> GetEventPageAsync() => App.CreateClient().GetStringAsync($"/Events/Details/{ev.Id}");

        Task<string> SaveAsync(string latitude, string longitude) => PostAsync(admin, editUrl, new()
        {
            ["Name"] = $"Venue {ev.VenueId}", ["City"] = "Baku", ["Address"] = "Street 1", ["Capacity"] = "1000",
            ["Latitude"] = latitude, ["Longitude"] = longitude
        });
    }

    [Fact]
    public async Task Managers_add_edit_and_deactivate_discount_codes()
    {
        var user = await CreateUserAsync(RoleNames.Manager);
        var ev = await CreateEventAsync(managerId: user.Id);
        var client = await LoginAsync(user);
        var createUrl = $"/Manager/DiscountCodes/Create?eventId={ev.Id}";
        Assert.Contains($"/Manager/DiscountCodes?eventId={ev.Id}", await client.GetStringAsync("/Manager/Events"));

        var invalid = await PostAsync(client, createUrl, Form("SUMMER", "150"));
        Assert.Matches("""data-valmsg-for="Form.Value"[^>]*>A percentage cannot be higher than 100\.""", invalid);

        var list = await PostAsync(client, createUrl, Form("summer", "15"));
        Assert.Contains("The discount code was added.", list);
        Assert.Contains("SUMMER", list);
        Assert.Contains("15%", list);
        Assert.Contains("0 / 5", list);

        var editUrl = Regex.Match(list, @"/Manager/DiscountCodes/Edit/\d+").Value;
        list = await PostAsync(client, editUrl, Form("SUMMER", "20"));
        Assert.Contains("The discount code was saved.", list);
        Assert.Contains("20%", list);

        list = await PostAsync(
            client, $"/Manager/DiscountCodes?eventId={ev.Id}",
            editUrl.Replace("Edit", "SetActive") + $"?eventId={ev.Id}&isActive=False", []);
        Assert.Contains("The discount code was deactivated.", list);
        Assert.Contains(">Inactive<", list);

        static Dictionary<string, string> Form(string code, string value) => new()
        {
            ["Form.Code"] = code, ["Form.Type"] = "Percentage", ["Form.Value"] = value, ["Form.MaxUses"] = "5",
            ["Form.ValidFrom"] = "2026-01-01T10:00", ["Form.ValidUntil"] = "2050-01-01T10:00", ["Form.TicketTypeId"] = ""
        };
    }

    [Fact]
    public async Task Buyers_see_the_discounted_price_and_then_the_discount_on_their_order()
    {
        var ev = await CreateEventAsync();
        await CreateCodeAsync(ev, "WEB25");
        var client = await LoginAsync(await CreateUserAsync());
        var details = $"/Events/Details/{ev.Id}";
        Assert.Contains("discount.js", await client.GetStringAsync(details));
        Assert.DoesNotContain("discount.js", await App.CreateClient().GetStringAsync(details));

        var price = await PostAsync(client, details, $"/Events/Price/{ev.Id}", Purchase("web25"));
        Assert.Equal("""{"subtotal":40.00,"discount":10.00,"total":30.00}""", price);

        var error = await PostAsync(client, details, $"/Events/Price/{ev.Id}", Purchase("NOPE"), HttpStatusCode.BadRequest);
        Assert.Contains("This discount code is not valid for this event.", error);
        Assert.Equal(0, await SoldCountAsync(ev));

        var failed = await PostAsync(client, details, Purchase("NOPE"));
        Assert.Contains("This discount code is not valid for this event.", failed);
        Assert.Contains("value=\"NOPE\"", failed);

        var tickets = await PostAsync(client, details, Purchase("web25"));
        Assert.Contains("code <strong>WEB25</strong> saved 10.00 AZN", tickets);
        Assert.Contains("30.00 AZN paid", tickets);

        var orderId = Regex.Match(tickets, @"Order #(\d+)").Groups[1].Value;
        var admin = await LoginAsync(await CreateUserAsync(RoleNames.Admin));
        var order = await admin.GetStringAsync($"/Admin/Orders/Details/{orderId}");
        Assert.Contains("10.00 AZN with code <strong>WEB25</strong>", order);
        Assert.Contains("40.00 AZN", order);
        Assert.Contains("30.00 AZN", order);

        Dictionary<string, string> Purchase(string code) => new()
        {
            ["Purchase.TicketTypeId"] = $"{ev.TicketTypeId}", ["Purchase.Quantity"] = "2", ["Purchase.DiscountCode"] = code
        };
    }

    [Fact]
    public async Task Text_of_reviews_and_replies_is_encoded_on_every_page()
    {
        const string attack = "<script>alert('x')</script><img src=x onerror=alert(1)>";
        const string encoded = "&lt;script&gt;alert(&#x27;x&#x27;)&lt;/script&gt;&lt;img src=x onerror=alert(1)&gt;";
        var author = await CreateUserAsync();
        var manager = await CreateUserAsync(RoleNames.Manager);
        var ev = await CreatePastEventAsync(author);
        await Db(db => db.Events.Where(e => e.Id == ev.Id).ExecuteUpdateAsync(s => s.SetProperty(e => e.ManagerId, manager.Id)));
        await Db(db => db.Users.Where(u => u.Id == author.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.FullName, "<b>Eve</b> <i>")));
        var user = await LoginAsync(author);
        var edit = $"/Reviews/Edit/{ev.Id}";
        Assert.Contains($"href=\"{edit}\"", await user.GetStringAsync("/Tickets"));

        AssertEncoded(await PostAsync(user, edit, new() { ["Form.Rating"] = "2", ["Form.Comment"] = attack }), 1);
        AssertEncoded(await user.GetStringAsync(edit), 1);

        var managerClient = await LoginAsync(manager);
        var id = await Db(db => db.Reviews.Where(r => r.EventId == ev.Id).Select(r => r.Id).SingleAsync());
        // The reply is shown once as text and once in the form that edits it.
        AssertEncoded(await PostAsync(managerClient, "/Manager/Reviews", $"/Manager/Reviews/Reply/{id}", new() { ["reply"] = attack }), 3);

        AssertEncoded(await App.CreateClient().GetStringAsync($"/Events/Details/{ev.Id}"), 2);
        var admin = await LoginAsync(await CreateUserAsync(RoleNames.Admin));
        AssertEncoded(await admin.GetStringAsync("/Admin/Reviews"), 2);

        static void AssertEncoded(string page, int times)
        {
            Assert.Equal(times, Regex.Count(page, Regex.Escape(encoded)));
            Assert.DoesNotContain("<script>alert", page);
            Assert.DoesNotContain("<img src=x", page);
            Assert.DoesNotContain("<b>Eve", page);
        }
    }

    [Fact]
    public async Task Reviews_are_written_edited_hidden_and_deleted_on_the_website()
    {
        var author = await CreateUserAsync();
        var ev = await CreatePastEventAsync(author);
        var user = await LoginAsync(author);
        var edit = $"/Reviews/Edit/{ev.Id}";
        var details = $"/Events/Details/{ev.Id}";
        Assert.Contains("Write a review", await user.GetStringAsync(details));
        Assert.DoesNotContain("Write a review", await App.CreateClient().GetStringAsync(details));

        Assert.Matches("""data-valmsg-for="Form.Rating"[^>]*>Choose a rating\.""", await PostAsync(user, edit, new() { ["Form.Comment"] = "x" }));
        Assert.Contains("Your review was saved.", await PostAsync(user, edit, new() { ["Form.Rating"] = "3", ["Form.Comment"] = "First text" }));
        var changed = await PostAsync(user, edit, new() { ["Form.Rating"] = "4", ["Form.Comment"] = "Second text" });
        Assert.Contains("Second text", changed);
        Assert.DoesNotContain("First text", changed);
        Assert.Contains("4.0 (1 review)", changed);

        var admin = await LoginAsync(await CreateUserAsync(RoleNames.Admin));
        var id = await Db(db => db.Reviews.Where(r => r.EventId == ev.Id).Select(r => r.Id).SingleAsync());
        Assert.Contains("The review was hidden.", await PostAsync(admin, "/Admin/Reviews", $"/Admin/Reviews/Hide/{id}", []));
        Assert.DoesNotContain("Second text", await App.CreateClient().GetStringAsync(details));
        Assert.Contains("An administrator has hidden your review.", await user.GetStringAsync(details));
        Assert.Contains("visible again", await PostAsync(admin, "/Admin/Reviews", $"/Admin/Reviews/Unhide/{id}", []));

        Assert.Contains("Your review was deleted.", await PostAsync(user, details, $"/Reviews/Delete/{ev.Id}", []));
        Assert.Contains("This event has no reviews yet.", await user.GetStringAsync(details));

        // Without a ticket, the page explains why there is no form.
        var stranger = await LoginAsync(await CreateUserAsync());
        Assert.Contains("Only people who had a ticket", await stranger.GetStringAsync(edit));
    }

    [Fact]
    public async Task Export_links_download_files_for_the_right_people_only()
    {
        var manager = await CreateUserAsync(RoleNames.Manager);
        var ev = await CreateEventAsync(managerId: manager.Id);
        var buyer = await CreateUserAsync();
        await BuyAsync(buyer.Id, ev);
        var managerClient = await LoginAsync(manager);
        var admin = await LoginAsync(await CreateUserAsync(RoleNames.Admin));

        var attendees = await AssertLinksAsync(managerClient, $"/Manager/Events/Sales/{ev.Id}", "attendees-Event-[0-9a-f]+");
        Assert.Contains(buyer.Email!, attendees);

        // The links keep the filters of the page.
        var orders = await AssertLinksAsync(
            admin, $"/Admin/Orders?search={buyer.Email}&status=Paid&from=2020-01-31&to=2050-01-31", "orders");
        Assert.Equal(3, orders.Split("\r\n").Length); // The header, one order and the end of the file.
        var events = await AssertLinksAsync(admin, "/Admin/Events?status=Approved", "events");
        Assert.DoesNotContain(",Rejected,", events);

        var export = $"/Manager/Events/ExportAttendees/{ev.Id}";
        var otherManager = await LoginAsync(await CreateUserAsync(RoleNames.Manager));
        Assert.Equal(HttpStatusCode.NotFound, (await otherManager.GetAsync(export)).StatusCode);
        Assert.Equal("/Account/AccessDenied", (await managerClient.GetAsync("/Admin/Orders/Export")).RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Equal("/Account/Login", (await App.CreateClient().GetAsync(export)).RequestMessage!.RequestUri!.AbsolutePath);

        static async Task<string> AssertLinksAsync(HttpClient client, string page, string fileName)
        {
            var html = await client.GetStringAsync(page);
            var links = Regex.Matches(html, "href=\"([^\"]*/Export[^\"]*)\"").Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
            Assert.Equal(2, links.Count);

            var excel = await client.GetAsync(links[0]);
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excel.Content.Headers.ContentType!.MediaType);
            Assert.Matches($@"^{fileName}-\d{{4}}-\d\d-\d\d\.xlsx$", excel.Content.Headers.ContentDisposition!.FileName!);

            var csv = await client.GetAsync(links[1]);
            Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
            Assert.Equal("attachment", csv.Content.Headers.ContentDisposition!.DispositionType);
            Assert.Matches($@"^{fileName}-\d{{4}}-\d\d-\d\d\.csv$", csv.Content.Headers.ContentDisposition.FileName!);
            return await csv.Content.ReadAsStringAsync();
        }
    }

    [Fact]
    public async Task Every_layout_sets_the_theme_before_the_styles_and_has_the_theme_button()
    {
        var manager = await LoginAsync(await CreateUserAsync(RoleNames.Manager));
        var admin = await LoginAsync(await CreateUserAsync(RoleNames.Admin));

        foreach (var (client, url) in new[] { (App.CreateClient(), "/"), (App.CreateClient(), "/missing"), (manager, "/Manager"), (admin, "/Admin") })
        {
            var page = await (await client.GetAsync(url)).Content.ReadAsStringAsync();

            // Without defer or async, so the browser runs it before it paints the page.
            var script = Regex.Match(page, """<script src="/js/theme\.js[^"]*"></script>""");
            Assert.True(script.Success);
            Assert.InRange(script.Index, 0, page.IndexOf("rel=\"stylesheet\"", StringComparison.Ordinal));
            Assert.Single(Regex.Matches(page, "data-theme-toggle"));
        }
    }

    [Fact]
    public async Task Pages_of_other_roles_are_refused()
    {
        var client = await LoginAsync(await CreateUserAsync(RoleNames.Manager));

        Assert.Equal("/Manager", (await client.GetAsync("/Manager")).RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Equal("/Account/AccessDenied", (await client.GetAsync("/Admin")).RequestMessage!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Changing_the_password_keeps_this_session_and_ends_the_others()
    {
        const string newPassword = "New-password-2";
        var user = await CreateUserAsync();
        var client = await LoginAsync(user);
        var otherSession = await LoginAsync(user);

        var page = await PostAsync(client, "/Profile/ChangePassword", new()
        {
            ["Password.CurrentPassword"] = Password,
            ["Password.NewPassword"] = newPassword,
            ["Password.ConfirmPassword"] = newPassword
        });

        Assert.Contains("Your password was changed.", page);

        // Sessions are normally checked once a minute. Check them on every request here, so there is no wait.
        var options = App.Services.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value;
        var interval = options.ValidationInterval;
        options.ValidationInterval = TimeSpan.Zero;
        try
        {
            Assert.Equal("/Profile", await OpenProfileAsync(client));
            Assert.Equal("/Account/Login", await OpenProfileAsync(otherSession));
        }
        finally
        {
            options.ValidationInterval = interval;
        }

        Assert.Equal("/Account/Login", await OpenProfileAsync(await LoginAsync(user)));
        Assert.Equal("/Profile", await OpenProfileAsync(await LoginAsync(user, newPassword)));

        static async Task<string> OpenProfileAsync(HttpClient client) =>
            (await client.GetAsync("/Profile")).RequestMessage!.RequestUri!.AbsolutePath;
    }

    [Fact]
    public async Task Profile_errors_are_shown_and_the_other_form_keeps_its_values()
    {
        var client = await LoginAsync(await CreateUserAsync());

        var wrongPassword = await PostAsync(client, "/Profile/ChangePassword", new()
        {
            ["Password.CurrentPassword"] = "Wrong-password-1",
            ["Password.NewPassword"] = "New-password-2",
            ["Password.ConfirmPassword"] = "New-password-2"
        });
        Assert.Contains("The current password is incorrect.", wrongPassword);
        Assert.Contains("value=\"Test User\"", wrongPassword);
        Assert.DoesNotContain("New-password-2", wrongPassword);

        var mismatch = await PostAsync(client, "/Profile/ChangePassword", new()
        {
            ["Password.CurrentPassword"] = Password,
            ["Password.NewPassword"] = "New-password-2",
            ["Password.ConfirmPassword"] = "Other-password-3"
        });
        Assert.Matches("""data-valmsg-for="Password.ConfirmPassword"[^>]*>The passwords do not match\.""", mismatch);

        var noName = await PostAsync(client, "/Profile", new() { ["Form.FullName"] = " " });
        Assert.Matches("""data-valmsg-for="Form.FullName"[^>]*>The Full name field is required\.""", noName);
    }

    [Fact]
    public async Task The_profile_page_saves_the_name_and_is_linked_from_the_user_menu()
    {
        var client = await LoginAsync(await CreateUserAsync());

        Assert.Contains("href=\"/Profile\"", await client.GetStringAsync("/"));

        var page = await PostAsync(client, "/Profile", new() { ["Form.FullName"] = "New Name" });

        Assert.Contains("Your profile was saved.", page);
        Assert.Contains("value=\"New Name\"", page);
    }

    private IEnumerable<(ControllerActionDescriptor Action, IReadOnlyList<IAuthorizeData> Access)> Actions() =>
        from endpoint in App.Services.GetRequiredService<EndpointDataSource>().Endpoints
        let action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()
        where action is not null
        let isPublic = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
        select (action, isPublic ? [] : endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>());

    private async Task<HttpClient> LoginAsync(AppUser user, string password = Password)
    {
        var client = App.CreateClient();
        await PostAsync(client, "/Account/Login", new() { ["Email"] = user.Email!, ["Password"] = password });
        return client;
    }

    private static async Task<HttpResponseMessage> SetFavoriteAsync(HttpClient client, TestEvent ev, bool isFavorite)
    {
        var page = await client.GetStringAsync($"/Events/Details/{ev.Id}");
        return await client.PostAsync($"/Favorites/Set/{ev.Id}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["isFavorite"] = $"{isFavorite}",
            ["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value
        }));
    }

    /// <summary>Sends a form together with the antiforgery token of its page.</summary>
    private static Task<string> PostAsync(HttpClient client, string url, Dictionary<string, string> form) =>
        PostAsync(client, url, url, form);

    /// <summary>Sends a form of one page to another address.</summary>
    private static async Task<string> PostAsync(
        HttpClient client, string pageUrl, string url, Dictionary<string, string> form,
        HttpStatusCode expected = HttpStatusCode.OK)
    {
        var token = AntiforgeryToken().Match(await client.GetStringAsync(pageUrl)).Groups[1].Value;
        Assert.NotEmpty(token);
        form["__RequestVerificationToken"] = token;

        var response = await client.PostAsync(url, new FormUrlEncodedContent(form));
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)""")]
    private static partial Regex AntiforgeryToken();
}
