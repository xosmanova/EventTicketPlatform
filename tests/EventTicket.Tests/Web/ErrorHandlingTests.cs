using System.Net;
using System.Net.Http.Headers;
using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.ViewModels;
using EventTicket.Tests.Setup;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicket.Tests.Web;

public class ErrorHandlingTests(TestApp app) : AppTest(app)
{
    private const string Secret = "internal details";

    [Fact]
    public async Task An_unexpected_error_in_the_API_gives_a_problem_without_details()
    {
        await using var failingApp = CreateFailingApp();

        var response = await failingApp.CreateClient().GetAsync("/api/events");

        await ApiTests.AssertProblemAsync(HttpStatusCode.InternalServerError, response);
        Assert.DoesNotContain(Secret, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task An_unexpected_error_on_the_website_gives_a_friendly_page_without_details()
    {
        await using var failingApp = CreateFailingApp();

        var response = await failingApp.CreateClient().GetAsync("/");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Something went wrong", page);
        Assert.DoesNotContain(Secret, page);
    }

    [Fact]
    public async Task An_unknown_page_gives_a_friendly_404()
    {
        var response = await App.CreateClient().GetAsync("/unknown");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page not found", await response.Content.ReadAsStringAsync());
        Assert.Equal(new MediaTypeHeaderValue("text/html", "utf-8"), response.Content.Headers.ContentType);
    }

    private WebApplicationFactory<Program> CreateFailingApp() =>
        App.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IEventService, FailingEventService>()));

    private class FailingEventService : IEventService
    {
        public Task<IReadOnlyList<EventCardViewModel>> GetUpcomingAsync(int count, string? userId = null) => throw new InvalidOperationException(Secret);
        public Task<EventListViewModel> SearchAsync(EventFilterViewModel filter, string? userId = null) => throw new InvalidOperationException(Secret);
        public Task<PagedResult<EventCardViewModel>> GetPageAsync(EventFilterViewModel filter, int pageSize, string? userId = null) => throw new InvalidOperationException(Secret);
        public Task<EventDetailsViewModel?> GetDetailsAsync(int id, string? userId = null) => throw new InvalidOperationException(Secret);
    }
}
