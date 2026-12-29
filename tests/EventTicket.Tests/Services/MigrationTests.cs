using EventTicket.Infrastructure.Data;
using EventTicket.Tests.Setup;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EventTicket.Tests.Services;

public class MigrationTests(TestApp app) : AppTest(app)
{
    [Fact]
    public async Task Existing_tickets_get_the_price_of_their_ticket_type()
    {
        // A second database next to the normal test database, because this one starts with the old tables.
        var connection = new SqlConnectionStringBuilder(await Db(db => Task.FromResult(db.Database.GetConnectionString())))
        {
            InitialCatalog = "EventTicket_Migration_Tests"
        };
        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection.ConnectionString).Options);

        await db.Database.EnsureDeletedAsync();
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("AddVenueCoordinates");
            await db.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO AspNetUsers (Id, FullName, CreatedAt, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
                VALUES ('u', 'User', GETUTCDATE(), 1, 0, 0, 0, 0);
                INSERT INTO Categories (Name) VALUES ('Concert');
                INSERT INTO Venues (Name, City, Address, Capacity) VALUES ('Venue', 'Baku', 'Street 1', 100);
                INSERT INTO Events (Title, Description, StartDate, EndDate, Status, CreatedAt, CategoryId, VenueId, ManagerId)
                VALUES ('Event', 'Text', GETUTCDATE(), GETUTCDATE(), 'Approved', GETUTCDATE(), 1, 1, 'u');
                INSERT INTO TicketTypes (Name, Price, Quantity, SoldCount, EventId) VALUES ('Standard', 12.50, 10, 2, 1), ('VIP', 40, 10, 1, 1);
                INSERT INTO Orders (TotalPrice, Status, CreatedAt, UserId) VALUES (65, 'Paid', GETUTCDATE(), 'u');
                INSERT INTO Tickets (Code, IsCheckedIn, OrderId, TicketTypeId) VALUES ('a', 0, 1, 1), ('b', 0, 1, 1), ('c', 0, 1, 2);
                """);

            await migrator.MigrateAsync();

            var tickets = await db.Tickets.OrderBy(t => t.Code).ToListAsync();
            Assert.Equal([12.50m, 12.50m, 40m], tickets.Select(t => t.UnitPrice));
            Assert.All(tickets, t => Assert.Equal(0, t.DiscountAmount));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
