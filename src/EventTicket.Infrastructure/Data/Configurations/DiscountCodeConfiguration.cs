using EventTicket.Application.Common;
using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Data.Configurations;

public class DiscountCodeConfiguration : IEntityTypeConfiguration<DiscountCode>
{
    public void Configure(EntityTypeBuilder<DiscountCode> builder)
    {
        builder.Property(d => d.Code).IsRequired().HasMaxLength(Discounts.MaxCodeLength);
        builder.HasIndex(d => new { d.EventId, d.Code }).IsUnique();

        builder.Property(d => d.Type).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.Value).HasPrecision(18, 2);

        builder.HasOne(d => d.Event)
            .WithMany(e => e.DiscountCodes)
            .HasForeignKey(d => d.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict: SQL Server does not allow a second cascade path from Events.
        builder.HasOne(d => d.TicketType)
            .WithMany()
            .HasForeignKey(d => d.TicketTypeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
