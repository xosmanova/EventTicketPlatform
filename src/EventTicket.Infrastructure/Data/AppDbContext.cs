using EventTicket.Domain.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<TicketType> TicketTypes => Set<TicketType>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<DiscountCode> DiscountCodes => Set<DiscountCode>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<SeatSection> SeatSections => Set<SeatSection>();
    public DbSet<SeatRow> SeatRows => Set<SeatRow>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<EventSeatRow> EventSeatRows => Set<EventSeatRow>();
    public DbSet<SeatHold> SeatHolds => Set<SeatHold>();
    public DbSet<SoldSeat> SoldSeats => Set<SoldSeat>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Must run first: it configures the Identity tables.
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
