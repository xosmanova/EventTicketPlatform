using System.Net;
using System.Net.Http.Json;
using EventTicket.Application.Emails;
using EventTicket.Application.Interfaces;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Tests.Localization;

/// <summary>Which language pages, emails and API answers have.</summary>
public class LocalizationTests(TestApp app) : WebTest(app)
{
    [Fact]
    public async Task The_website_is_in_Azerbaijani_until_the_visitor_chooses_another_language()
    {
        var client = CreateNewVisitor();
        client.DefaultRequestHeaders.Add("Accept-Language", "ru"); // Only the API uses this header.

        var page = await client.GetStringAsync("/Events?city=Baku");
        Assert.Contains("<html lang=\"az\">", page);
        Assert.Contains("Biletlərim", page);

        page = await ChooseAsync(client, "ru", "/Events?city=Baku");
        Assert.Contains("<html lang=\"ru\">", page);
        Assert.Contains("Мои билеты", page);
        Assert.Contains("name=\"returnUrl\" value=\"/Events?city=Baku\"", page);

        Assert.Contains("<html lang=\"ru\">", await client.GetStringAsync("/"));
    }

    [Fact]
    public async Task The_choice_is_saved_on_the_profile_and_used_after_the_next_login()
    {
        var user = await CreateUserAsync(language: Languages.Azerbaijani);
        await ChooseAsync(await LoginAsync(CreateNewVisitor(), user.Email!), "ru", "/");

        Assert.Equal("ru", await Db(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.PreferredLanguage).SingleAsync()));

        var otherBrowser = await LoginAsync(CreateNewVisitor(), user.Email!);
        Assert.Contains("<html lang=\"ru\">", await otherBrowser.GetStringAsync("/"));
    }

    [Fact]
    public async Task New_users_get_the_language_in_which_they_registered()
    {
        var client = CreateNewVisitor();
        await ChooseAsync(client, "ru", "/");
        var address = $"{Guid.NewGuid():N}@example.com";

        await PostAsync(client, "/Account/Register", new()
        {
            ["FullName"] = "New User", ["Email"] = address, ["Password"] = Password, ["ConfirmPassword"] = Password
        });

        Assert.Equal("Подтвердите адрес почты", Assert.Single(await EmailsToAsync(address)).Subject);
    }

    [Fact]
    public async Task The_language_switcher_refuses_unknown_languages_and_other_websites()
    {
        var client = CreateNewVisitor();

        await PostAsync(client, "/", "/Language/Set", new() { ["language"] = "de" }, HttpStatusCode.BadRequest);
        var home = await PostAsync(client, "/", "/Language/Set", new() { ["language"] = "en", ["returnUrl"] = "https://example.org/" });

        Assert.Contains("<html lang=\"en\">", home);
    }

    [Theory]
    [InlineData(RoleNames.Admin, "/Admin/Events", "Модерация", "Одобрено")]
    [InlineData(RoleNames.Manager, "/Manager/Events", "Мои мероприятия", "Одобрено")]
    public async Task The_panels_have_the_switcher_and_translated_statuses(string role, string url, string menu, string status)
    {
        var user = await CreateUserAsync(role);
        await CreateEventAsync(managerId: role == RoleNames.Manager ? user.Id : null);

        var page = await ChooseAsync(await LoginAsync(CreateNewVisitor(), user.Email!), "ru", url);

        Assert.Contains("class=\"language-switcher\"", page);
        Assert.Contains(menu, page);
        Assert.Contains(status, page);
    }

    [Fact]
    public async Task Error_pages_are_translated_and_the_switcher_returns_to_the_same_address()
    {
        var response = await CreateNewVisitor().GetAsync("/unknown?x=1");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Səhifə tapılmadı", page);
        Assert.Contains("name=\"returnUrl\" value=\"/unknown?x=1\"", page);
    }

    [Fact]
    public async Task Validation_messages_are_translated()
    {
        var client = CreateNewVisitor();

        // From attributes, FluentValidation and ASP.NET Core Identity.
        var page = await RegisterAsync("", "name@host", "Password-1", "Password-2");
        Assert.Contains("“Ad və soyad” sahəsi doldurulmalıdır.", page);
        Assert.Contains("Tam e-poçt ünvanını daxil edin", page);
        Assert.Contains("Şifrələr uyğun gəlmir.", page);

        page = await RegisterAsync("Name", "name@example.com", "No-digits", "No-digits");
        Assert.Contains("Şifrədə ən azı bir rəqəm", page);

        // For the validation in the browser.
        Assert.Contains("data-val-required=\"“E-poçt” sahəsi doldurulmalıdır.\"", page);

        Task<string> RegisterAsync(string name, string email, string password, string confirm) =>
            PostAsync(client, "/Account/Register", new()
            {
                ["FullName"] = name, ["Email"] = email, ["Password"] = password, ["ConfirmPassword"] = confirm
            });
    }

    /// <summary>In Azerbaijani, 12.50 would be 1250, because the point separates thousands.</summary>
    [Theory]
    [InlineData("az")]
    [InlineData("en")]
    [InlineData("ru")]
    public async Task Numbers_and_dates_in_forms_keep_their_value_in_every_language(string language)
    {
        var manager = await CreateUserAsync(RoleNames.Manager, language: language);
        var ev = await CreateEventAsync(managerId: manager.Id);
        var client = await LoginAsync(CreateNewVisitor(), manager.Email!);
        var edit = $"/Manager/TicketTypes/Edit/{ev.TicketTypeId}";

        await PostAsync(client, edit, new() { ["Form.Name"] = "Standard", ["Form.Price"] = "12.50", ["Form.Quantity"] = "1000" });

        Assert.Equal(12.50m, await Db(db => db.TicketTypes.Where(t => t.Id == ev.TicketTypeId).Select(t => t.Price).SingleAsync()));
        Assert.Matches("name=\"Form.Price\"[^>]* value=\"12\\.50\"", await client.GetStringAsync(edit));

        await Db(db => db.Venues.Where(v => v.Id == ev.VenueId).ExecuteUpdateAsync(s => s
            .SetProperty(v => v.Latitude, 40.368441m).SetProperty(v => v.Longitude, 49.832779m)));
        var admin = await LoginAsync(CreateNewVisitor(), (await CreateUserAsync(RoleNames.Admin, language: language)).Email!);
        Assert.Matches("name=\"Latitude\"[^>]* value=\"40\\.368441\"", await admin.GetStringAsync($"/Admin/Venues/Edit/{ev.VenueId}"));
        Assert.Contains("data-latitude=\"40.368441\"", await client.GetStringAsync($"/Events/Details/{ev.Id}"));

        var start = await Db(db => db.Events.Where(e => e.Id == ev.Id).Select(e => e.StartDate).SingleAsync());
        Assert.Contains($"value=\"{start.AddHours(4):yyyy-MM-ddTHH:mm}\"", await client.GetStringAsync($"/Manager/Events/Edit/{ev.Id}"));
    }

    [Fact]
    public async Task Emails_are_in_the_language_of_the_person_who_gets_them()
    {
        var azerbaijani = await CreateUserAsync(language: Languages.Azerbaijani);
        var russian = await CreateUserAsync(language: Languages.Russian);
        var manager = await CreateUserAsync(RoleNames.Manager, language: Languages.Russian);
        var ev = await CreateEventAsync(status: EventStatus.Pending, managerId: manager.Id);

        // The tests, like the admin here, use English.
        Assert.True((await Call((IAdminEventService s) => s.ApproveAsync(ev.Id))).Succeeded);
        await BuyAsync(azerbaijani.Id, ev, quantity: 2);
        await BuyAsync(russian.Id, ev);
        Assert.True((await Call((IEventCancellationService s) => s.CancelAsync(ev.Id, managerId: null))).Succeeded);

        AssertEmail(Assert.Single(await EmailsToAsync(manager.Email)), "ru", $"Мероприятие одобрено: {ev.Title}", "Здравствуйте, Test User!");

        var toAzerbaijani = await EmailsToAsync(azerbaijani.Email);
        AssertEmail(toAzerbaijani[0], "az", $"Biletləriniz: {ev.Title}", "40,00 AZN");
        AssertEmail(toAzerbaijani[1], "az", $"Tədbir ləğv edildi: {ev.Title}", "Salam, Test User!");

        var toRussian = await EmailsToAsync(russian.Email);
        AssertEmail(toRussian[0], "ru", $"Ваши билеты: {ev.Title}", "20,00 AZN");
        AssertEmail(toRussian[1], "ru", $"Мероприятие отменено: {ev.Title}", "Или откройте эту ссылку:", htmlOnly: true);

        static void AssertEmail(EmailMessage email, string language, string subject, string text, bool htmlOnly = false)
        {
            Assert.Equal(subject, email.Subject);
            Assert.Contains($"<html lang=\"{language}\">", email.Html);
            Assert.Contains(text, WebUtility.HtmlDecode(email.Html));
            if (!htmlOnly)
            {
                Assert.Contains(text, email.Text);
            }
        }
    }

    [Theory]
    [InlineData("az", "E-poçt və ya şifrə yanlışdır.", "Giriş tələb olunur")]
    [InlineData("en-US,en;q=0.9", "The email or password is incorrect.", "Unauthorized")]
    [InlineData("ru-RU,ru;q=0.9,en;q=0.8", "Неверная почта или пароль.", "Требуется вход")]
    [InlineData("de", "E-poçt və ya şifrə yanlışdır.", "Giriş tələb olunur")]
    [InlineData(null, "E-poçt və ya şifrə yanlışdır.", "Giriş tələb olunur")]
    public async Task API_messages_follow_the_Accept_Language_header(string? header, string detail, string title)
    {
        var client = CreateNewVisitor();
        if (header is not null)
        {
            client.DefaultRequestHeaders.Add("Accept-Language", header);
        }

        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "nobody@example.com", password = "x" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(detail, problem!.Detail);
        Assert.Equal(title, problem.Title);
    }

    [Fact]
    public async Task API_validation_messages_are_translated_but_field_names_are_not()
    {
        var client = CreateNewVisitor();
        client.DefaultRequestHeaders.Add("Accept-Language", "ru");

        var attribute = await GetErrorsAsync("/api/events?pageSize=500");
        Assert.Equal("Значение поля «PageSize» должно быть от 1 до 50.", Assert.Single(attribute["PageSize"]));

        // FluentValidation has its own translations of its standard messages.
        var fluent = await GetErrorsAsync($"/api/events?city={new string('a', 101)}");
        Assert.Matches(@"\p{IsCyrillic}", Assert.Single(fluent["City"]));

        async Task<IDictionary<string, string[]>> GetErrorsAsync(string url)
        {
            var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors;
        }
    }

    /// <summary>A browser that has not chosen a language yet.</summary>
    private HttpClient CreateNewVisitor()
    {
        var client = App.CreateClient();
        client.DefaultRequestHeaders.Clear();
        return client;
    }

    private static async Task<HttpClient> LoginAsync(HttpClient client, string email)
    {
        await PostAsync(client, "/Account/Login", new() { ["Email"] = email, ["Password"] = Password });
        return client;
    }

    private static Task<string> ChooseAsync(HttpClient client, string language, string page) =>
        PostAsync(client, page, "/Language/Set", new() { ["language"] = language, ["returnUrl"] = page });
}
