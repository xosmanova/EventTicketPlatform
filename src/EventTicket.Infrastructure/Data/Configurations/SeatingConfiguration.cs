using EventTicket.Application.Common;
using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Data.Configurations;

public class SeatSectionConfiguration : IEntityTypeConfiguration<SeatSection>
{
    public void Configure(EntityTypeBuilder<SeatSection> builder)
    {
        builder.Property(s => s.Name).IsRequired().HasMaxLength(SeatRules.MaxSectionNameLength);
        builder.HasIndex(s => new { s.VenueId, s.Name }).IsUnique();

        builder.HasOne(s => s.Venue)
            .WithMany(v => v.SeatSections)
            .HasForeignKey(s => s.VenueId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SeatRowConfiguration : IEntityTypeConfiguration<SeatRow>
{
    public void Configure(EntityTypeBuilder<SeatRow> builder)
    {
        builder.Property(r => r.Name).IsRequired().HasMaxLength(SeatRules.MaxRowNameLength);
        builder.HasIndex(r => new { r.SectionId, r.Name }).IsUnique();

        builder.HasOne(r => r.Section)
            .WithMany(s => s.Rows)
            .HasForeignKey(r => r.SectionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SeatConfiguration : IEntityTypeConfiguration<Seat>
{
    public void Configure(EntityTypeBuilder<Seat> builder)
    {
        builder.HasIndex(s => new { s.RowId, s.Number }).IsUnique();

        builder.HasOne(s => s.Row)
            .WithMany(r => r.Seats)
            .HasForeignKey(s => s.RowId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class EventSeatRowConfiguration : IEntityTypeConfiguration<EventSeatRow>
{
    public void Configure(EntityTypeBuilder<EventSeatRow> builder)
    {
        // The key also makes sure that a row has only one ticket type per event.
        builder.HasKey(r => new { r.EventId, r.SeatRowId });

        builder.HasOne(r => r.TicketType)
            .WithMany()
            .HasForeignKey(r => r.TicketTypeId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict: SQL Server does not allow a second cascade path from Events.
        builder.HasOne(r => r.Event)
            .WithMany()
            .HasForeignKey(r => r.EventId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.SeatRow)
            .WithMany()
            .HasForeignKey(r => r.SeatRowId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SeatHoldConfiguration : IEntityTypeConfiguration<SeatHold>
{
    public void Configure(EntityTypeBuilder<SeatHold> builder)
    {
        // The key also makes sure that two users cannot hold the same seat.
        builder.HasKey(h => new { h.EventId, h.SeatId });
        builder.HasIndex(h => h.ExpiresAt);

        // For the limit per user.
        builder.HasIndex(h => new { h.UserId, h.ExpiresAt });

        builder.HasOne(h => h.Event)
            .WithMany()
            .HasForeignKey(h => h.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(h => h.Seat)
            .WithMany()
            .HasForeignKey(h => h.SeatId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(h => h.User)
            .WithMany()
            .HasForeignKey(h => h.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SoldSeatConfiguration : IEntityTypeConfiguration<SoldSeat>
{
    public void Configure(EntityTypeBuilder<SoldSeat> builder)
    {
        // This key is what guarantees that a seat is never sold twice for the same event.
        builder.HasKey(s => new { s.EventId, s.SeatId });

        builder.HasOne(s => s.Ticket)
            .WithOne(t => t.SoldSeat)
            .HasForeignKey<SoldSeat>(s => s.TicketId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.Event)
            .WithMany()
            .HasForeignKey(s => s.EventId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: the database also refuses to delete a seat that is sold.
        builder.HasOne(s => s.Seat)
            .WithMany()
            .HasForeignKey(s => s.SeatId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
