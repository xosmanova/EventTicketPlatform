using System.Net;
using System.Text.RegularExpressions;
using EventTicket.Application.Common;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using EventTicket.Web;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Web;

public partial class SharingTests(TestApp app) : AppTest(app)
{
    [Theory]
    [InlineData("/uploads/photo.jpg", TestApp.BaseUrl + "/uploads/photo.jpg")]
    [InlineData("https://images.example.org/photo.jpg?w=800&h=450", "https://images.example.org/photo.jpg?w=800&h=450")]
    public async Task The_event_page_has_meta_tags_with_absolute_urls(string imageUrl, string expectedImageUrl)
    {
        var ev = await CreateEventAsync();
        await Db(db => db.Events.Where(e => e.Id == ev.Id).ExecuteUpdateAsync(s => s
            .SetProperty(e => e.Title, "Rock & \"Roll\" gecəsi")
            .SetProperty(e => e.Description, "First line.\r\n\r\nSecond line. " + new string('a', 300))
            .SetProperty(e => e.ImageUrl, imageUrl)));

        // The request goes to localhost, so this also shows that the addresses come from the settings.
        var tags = await GetMetaTagsAsync(ev);

        Assert.Equal($"{TestApp.BaseUrl}/Events/Details/{ev.Id}", tags["og:url"]);
        Assert.Equal(expectedImageUrl, tags["og:image"]);
        Assert.Equal(expectedImageUrl, tags["twitter:image"]);
        Assert.Equal("summary_large_image", tags["twitter:card"]);
        foreach (var prefix in new[] { "og", "twitter" })
        {
            Assert.Equal("Rock & \"Roll\" gecəsi", tags[$"{prefix}:title"]);
            Assert.Equal("First line. Second line…", tags[$"{prefix}:description"]);
        }
    }

    [Fact]
    public async Task Without_an_image_there_is_no_image_tag()
    {
        var tags = await GetMetaTagsAsync(await CreateEventAsync());

        Assert.Equal("summary", tags["twitter:card"]);
        Assert.DoesNotContain("og:image", tags.Keys);
        Assert.DoesNotContain("twitter:image", tags.Keys);
    }

    [Theory]
    [InlineData(EventStatus.Approved, true)]
    [InlineData(EventStatus.Pending, false)]
    [InlineData(EventStatus.Rejected, false)]
    [InlineData(EventStatus.Cancelled, false)]
    public async Task Only_approved_events_have_share_buttons(EventStatus status, bool isShared)
    {
        var ev = await CreateEventAsync(status: status);

        var page = await (await App.CreateClient().GetAsync($"/Events/Details/{ev.Id}")).Content.ReadAsStringAsync();

        foreach (var text in new[] { "id=\"share\"", "https://wa.me/", "https://t.me/", "facebook.com/sharer", "x.com/intent", "og:url" })
        {
            Assert.Equal(isShared, page.Contains(text));
        }
    }

    private async Task<Dictionary<string, string>> GetMetaTagsAsync(TestEvent ev)
    {
        var page = await App.CreateClient().GetStringAsync($"/Events/Details/{ev.Id}");
        var head = page[..page.IndexOf("</head>", StringComparison.Ordinal)];
        return MetaTag().Matches(head).ToDictionary(m => m.Groups[1].Value, m => WebUtility.HtmlDecode(m.Groups[2].Value));
    }

    [GeneratedRegex("""<meta (?:property|name)="((?:og|twitter):[^"]+)" content="([^"]*)" />""")]
    private static partial Regex MetaTag();
}

public class ShareHelperTests
{
    [Theory]
    [InlineData("Short text.", 20, "Short text.")]
    [InlineData(" Two\r\n\r\n  lines ", 20, "Two lines")]
    [InlineData("One two, three four", 12, "One two…")]
    [InlineData("Exactly ten", 11, "Exactly ten")]
    [InlineData("abcdefghij", 5, "abcd…")]
    [InlineData("abc🎵🎵🎵", 5, "abc…")]
    public void Descriptions_are_shortened_after_a_whole_word(string text, int maxLength, string expected)
    {
        var result = TextSummary.Shorten(text, maxLength);

        Assert.Equal(expected, result);
        Assert.InRange(result.Length, 1, maxLength);
    }

    [Fact]
    public void Share_links_escape_the_title_and_the_address()
    {
        const string title = "Rock & Roll #1";
        const string url = "https://example.com/Events/Details/1?a=b&c=d";
        const string escapedTitle = "Rock%20%26%20Roll%20%231";
        var escapedUrl = Uri.EscapeDataString(url);

        Assert.Equal($"https://wa.me/?text={escapedTitle}%20{escapedUrl}", ShareLinks.WhatsApp(title, url));
        Assert.Equal($"https://t.me/share/url?url={escapedUrl}&text={escapedTitle}", ShareLinks.Telegram(title, url));
        Assert.Equal($"https://www.facebook.com/sharer/sharer.php?u={escapedUrl}", ShareLinks.Facebook(url));
        Assert.Equal($"https://x.com/intent/post?url={escapedUrl}&text={escapedTitle}", ShareLinks.X(title, url));
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("http://localhost:5227/", true)]
    [InlineData("", false)]
    [InlineData("example.com", false)]
    [InlineData("ftp://example.com", false)]
    [InlineData("https://example.com/app", false)]
    public void The_base_url_must_be_a_web_address_without_a_path(string baseUrl, bool valid) =>
        Assert.Equal(valid, new AppOptions { BaseUrl = baseUrl }.HasValidBaseUrl);
}
