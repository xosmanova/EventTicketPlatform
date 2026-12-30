using EventTicket.Application.Common;
using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Data.Configurations;

public class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.Property(t => t.Code).IsRequired().HasMaxLength(64);
        builder.HasIndex(t => t.Code).IsUnique();

        builder.Property(t => t.UnitPrice).HasPrecision(18, 2);
        builder.Property(t => t.DiscountAmount).HasPrecision(18, 2);

        builder.Property(t => t.SeatSection).HasMaxLength(SeatRules.MaxSectionNameLength);
        builder.Property(t => t.SeatRow).HasMaxLength(SeatRules.MaxRowNameLength);

        builder.HasOne(t => t.Order)
            .WithMany(o => o.Tickets)
            .HasForeignKey(t => t.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict: a ticket type with sold tickets must not be deletable, and a second
        // cascade into Tickets could create multiple cascade paths in SQL Server.
        builder.HasOne(t => t.TicketType)
            .WithMany(tt => tt.Tickets)
            .HasForeignKey(t => t.TicketTypeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
