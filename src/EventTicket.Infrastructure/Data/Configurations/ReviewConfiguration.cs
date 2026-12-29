using EventTicket.Application.Common;
using EventTicket.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTicket.Infrastructure.Data.Configurations;

public class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint(
            "CK_Reviews_Rating", $"[Rating] BETWEEN {ReviewRules.MinRating} AND {ReviewRules.MaxRating}"));

        builder.Property(r => r.Comment).HasMaxLength(ReviewRules.MaxCommentLength);
        builder.Property(r => r.ManagerReply).HasMaxLength(ReviewRules.MaxReplyLength);

        // One review per user per event.
        builder.HasIndex(r => new { r.EventId, r.UserId }).IsUnique();

        builder.HasOne(r => r.Event)
            .WithMany(e => e.Reviews)
            .HasForeignKey(r => r.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.User)
            .WithMany(u => u.Reviews)
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
