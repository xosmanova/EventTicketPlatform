using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Data.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.Property(o => o.TotalPrice).HasPrecision(18, 2);
        builder.Property(o => o.Status).IsRequired().HasConversion<string>().HasMaxLength(20);

        builder.HasOne(o => o.User)
            .WithMany(u => u.Orders)
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(o => o.DiscountCode)
            .WithMany(d => d.Orders)
            .HasForeignKey(o => o.DiscountCodeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
