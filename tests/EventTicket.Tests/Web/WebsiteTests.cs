using System.Net;
using System.Text.RegularExpressions;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Tests.Setup;
using EventTicket.Web.Controllers.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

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
            "VenuesApi.GetVenues"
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
        Assert.Contains($"URL:http://localhost/Events/Details/{ev.Id}\r\n", await response.Content.ReadAsStringAsync());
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
    public async Task Pages_of_other_roles_are_refused()
    {
        var client = await LoginAsync(await CreateUserAsync(RoleNames.Manager));

        Assert.Equal("/Manager", (await client.GetAsync("/Manager")).RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Equal("/Account/AccessDenied", (await client.GetAsync("/Admin")).RequestMessage!.RequestUri!.AbsolutePath);
    }

    private IEnumerable<(ControllerActionDescriptor Action, IReadOnlyList<IAuthorizeData> Access)> Actions() =>
        from endpoint in App.Services.GetRequiredService<EndpointDataSource>().Endpoints
        let action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()
        where action is not null
        let isPublic = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
        select (action, isPublic ? [] : endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>());

    private async Task<HttpClient> LoginAsync(AppUser user)
    {
        var client = App.CreateClient();
        await PostAsync(client, "/Account/Login", new() { ["Email"] = user.Email!, ["Password"] = Password });
        return client;
    }

    /// <summary>Sends a form together with the antiforgery token of its page.</summary>
    private static async Task<string> PostAsync(HttpClient client, string url, Dictionary<string, string> form)
    {
        var token = AntiforgeryToken().Match(await client.GetStringAsync(url)).Groups[1].Value;
        Assert.NotEmpty(token);
        form["__RequestVerificationToken"] = token;

        var response = await client.PostAsync(url, new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)""")]
    private static partial Regex AntiforgeryToken();
}
