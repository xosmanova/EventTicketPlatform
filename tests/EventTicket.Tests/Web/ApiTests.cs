using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Tests.Web;

public class ApiTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task Login_returns_a_JWT_that_opens_protected_endpoints()
    {
        var user = await CreateUserAsync();
        var client = App.CreateClient();

        var response = await LoginAsync(client, user);
        var token = await response.Content.ReadFromJsonAsync<TokenDto>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, token!.AccessToken.Split('.').Length);
        Assert.Equal([RoleNames.User], token.Roles);
        Assert.False(response.Headers.Contains("Set-Cookie"));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/tickets/my")).StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_gives_401()
    {
        var user = await CreateUserAsync();

        await AssertProblemAsync(HttpStatusCode.Unauthorized, await LoginAsync(App.CreateClient(), user, "wrong"));
    }

    [Theory]
    [InlineData("GET", "/api/tickets/my")]
    [InlineData("POST", "/api/orders")]
    [InlineData("POST", "/api/checkin")]
    [InlineData("GET", "/api/favorites")]
    [InlineData("POST", "/api/favorites")]
    [InlineData("DELETE", "/api/favorites/1")]
    public async Task Protected_endpoints_give_401_without_a_token(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "POST")
        {
            request.Content = JsonContent.Create(new { });
        }

        await AssertProblemAsync(HttpStatusCode.Unauthorized, await App.CreateClient().SendAsync(request));
    }

    [Fact]
    public async Task Only_managers_can_check_in_tickets()
    {
        var ev = await CreateEventAsync();
        var client = await CreateClientAsync(await CreateUserAsync());
        var order = await (await client.PostAsJsonAsync("/api/orders", new { eventId = ev.Id, ticketTypeId = ev.TicketTypeId, quantity = 1 }))
            .Content.ReadFromJsonAsync<OrderConfirmationDto>();

        var response = await client.PostAsJsonAsync("/api/checkin", new { code = order!.TicketCodes[0] });

        await AssertProblemAsync(HttpStatusCode.Forbidden, response);
    }

    [Fact]
    public async Task Orders_accept_an_optional_discount_code()
    {
        var ev = await CreateEventAsync();
        await CreateCodeAsync(ev, "API25");
        var client = await CreateClientAsync(await CreateUserAsync());

        var response = await OrderAsync("api25");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await response.Content.ReadFromJsonAsync<OrderConfirmationDto>();
        Assert.Equal((30, 10), (order!.TotalPrice, order.DiscountAmount));

        var tickets = await client.GetFromJsonAsync<MyTicketsDto>("/api/tickets/my");
        Assert.All(Assert.Single(tickets!.Valid).Tickets, t => Assert.Equal((15, 5), (t.Price, t.DiscountAmount)));

        Assert.Equal(HttpStatusCode.Created, (await OrderAsync(null)).StatusCode);
        await AssertProblemAsync(HttpStatusCode.Conflict, await OrderAsync("WRONG"));
        await AssertProblemAsync(HttpStatusCode.BadRequest, await OrderAsync(new string('A', 31)));

        Task<HttpResponseMessage> OrderAsync(string? discountCode) => client.PostAsJsonAsync(
            "/api/orders", new { eventId = ev.Id, ticketTypeId = ev.TicketTypeId, quantity = 2, discountCode });
    }

    [Fact]
    public async Task Favorites_can_be_added_listed_and_removed()
    {
        var ev = await CreateEventAsync();
        var client = await CreateClientAsync(await CreateUserAsync());

        // Repeating a request gives the same answer.
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/favorites", new { eventId = ev.Id })).StatusCode);
        }

        var favorites = await client.GetFromJsonAsync<FavoritesDto>("/api/favorites");
        Assert.Equal(ev.Id, Assert.Single(favorites!.Upcoming).Id);
        Assert.Empty(favorites.Past);

        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/favorites/{ev.Id}")).StatusCode);
        }

        Assert.Empty((await client.GetFromJsonAsync<FavoritesDto>("/api/favorites"))!.Upcoming);
    }

    [Fact]
    public async Task Adding_a_favorite_needs_a_public_event()
    {
        var pending = await CreateEventAsync(status: EventStatus.Pending);
        var client = await CreateClientAsync(await CreateUserAsync());

        await AssertProblemAsync(HttpStatusCode.NotFound, await client.PostAsJsonAsync("/api/favorites", new { eventId = pending.Id }));
        await AssertProblemAsync(HttpStatusCode.NotFound, await client.PostAsJsonAsync("/api/favorites", new { eventId = int.MaxValue }));
        await AssertProblemAsync(HttpStatusCode.BadRequest, await client.PostAsJsonAsync("/api/favorites", new { }));
    }

    [Fact]
    public async Task Locking_a_user_or_changing_their_role_ends_their_token_at_once()
    {
        var locked = await CreateUserAsync();
        var demoted = await CreateUserAsync(RoleNames.Manager);
        var lockedClient = await CreateClientAsync(locked);
        var demotedClient = await CreateClientAsync(demoted);

        await Call((IAdminUserService s) => s.LockAsync("admin", locked.Id));
        await Call((IAdminUserService s) => s.ChangeRoleAsync("admin", demoted.Id, RoleNames.User));

        await AssertProblemAsync(HttpStatusCode.Unauthorized, await lockedClient.GetAsync("/api/tickets/my"));
        await AssertProblemAsync(HttpStatusCode.Unauthorized, await demotedClient.PostAsJsonAsync("/api/checkin", new { code = "x" }));
        await AssertProblemAsync(HttpStatusCode.Unauthorized, await LoginAsync(App.CreateClient(), locked));
    }

    [Fact]
    public async Task FluentValidation_errors_give_a_400_with_the_field_name()
    {
        var response = await App.CreateClient().GetAsync("/api/events?search=" + new string('a', 201));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal("Search", Assert.Single(problem!.Errors).Key);
    }

    [Fact]
    public async Task Unknown_API_addresses_give_a_404_problem() =>
        await AssertProblemAsync(HttpStatusCode.NotFound, await App.CreateClient().GetAsync("/api/unknown"));

    private async Task<HttpClient> CreateClientAsync(AppUser user)
    {
        var client = App.CreateClient();
        var token = await (await LoginAsync(client, user)).Content.ReadFromJsonAsync<TokenDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, AppUser user, string password = Password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password });

    internal static async Task AssertProblemAsync(HttpStatusCode expected, HttpResponseMessage response)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal((int)expected, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Status);
    }
}
