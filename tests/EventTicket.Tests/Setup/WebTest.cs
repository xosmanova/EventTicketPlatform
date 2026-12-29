using System.Net;
using System.Text.RegularExpressions;
using EventTicket.Domain.Entities;

namespace EventTicket.Tests.Setup;

/// <summary>Base class for tests that open pages and send forms like a browser.</summary>
public abstract partial class WebTest(TestApp app) : AppTest(app)
{
    protected async Task<HttpClient> LoginAsync(AppUser user, string password = Password)
    {
        var client = App.CreateClient();
        await PostAsync(client, "/Account/Login", new() { ["Email"] = user.Email!, ["Password"] = password });
        return client;
    }

    /// <summary>Sends a form together with the antiforgery token of its page.</summary>
    protected static Task<string> PostAsync(HttpClient client, string url, Dictionary<string, string> form) =>
        PostAsync(client, url, url, form);

    /// <summary>Sends a form of one page to another address.</summary>
    protected static async Task<string> PostAsync(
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
    protected static partial Regex AntiforgeryToken();
}
