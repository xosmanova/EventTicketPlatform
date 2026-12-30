using EventTicket.Application.Interfaces;
using EventTicket.Domain.Constants;
using EventTicket.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

// The tests share one database, and LocalDB is not reliable under parallel load.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace EventTicket.Tests.Setup;

/// <summary>
/// The real application on its own SQL Server database. SQLite cannot be used, because the services rely on
/// SQL Server row locks. The database is created from the migrations at the start and deleted at the end.
/// </summary>
public class TestApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string ConnectionVariable = "EVENTTICKET_TEST_CONNECTION";
    private const string DefaultConnection =
        @"Server=(localdb)\MSSQLLocalDB;Database=EventTicket_Tests;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=60";

    private readonly string _connectionString = GetConnectionString();

    public const string BaseUrl = "https://tickets.example.com";

    public QueryCounter Queries { get; } = new();

    public FakeEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not Development, so there is no demo data and errors are handled as in production.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        builder.UseSetting("App:BaseUrl", BaseUrl);
        builder.UseSetting("Email:Host", "smtp.example.com");
        builder.UseSetting("Email:FromAddress", "no-reply@example.com");
        builder.UseSetting("Jwt:Key", $"{Guid.NewGuid()}{Guid.NewGuid()}");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Fatal");
        builder.UseSetting(
            "Serilog:WriteTo:File:Args:path", Path.Combine(Path.GetTempPath(), "eventticket-tests", "test-.log"));

        builder.ConfigureTestServices(services =>
        {
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(Queries));
            services.AddSingleton<IEmailSender>(Emails);
        });
    }

    /// <summary>
    /// Clients use English, because most tests compare English texts. LocalizationTests checks the other languages.
    /// </summary>
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        var culture = CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(Languages.English));
        client.DefaultRequestHeaders.Add("Cookie", $"{CookieRequestCultureProvider.DefaultCookieName}={culture}");
        client.DefaultRequestHeaders.Add("Accept-Language", Languages.English);
    }

    public async Task InitializeAsync()
    {
        await DeleteDatabaseAsync();
        _ = Services; // Starts the application, which applies the migrations.
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await DeleteDatabaseAsync();
    }

    private async Task DeleteDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connectionString).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureDeletedAsync();
    }

    private static string GetConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable) ?? DefaultConnection;
        var database = new SqlConnectionStringBuilder(connectionString).InitialCatalog;

        // The tests delete this database, so make sure it can never be a real one.
        return database.EndsWith("_Tests", StringComparison.Ordinal)
            ? connectionString
            : throw new InvalidOperationException($"The database in {ConnectionVariable} must have a name ending in '_Tests'.");
    }
}

[CollectionDefinition(Name)]
public class AppCollection : ICollectionFixture<TestApp>
{
    public const string Name = "App";
}
