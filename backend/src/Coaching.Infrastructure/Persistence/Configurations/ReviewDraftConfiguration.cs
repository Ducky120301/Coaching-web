using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f09-review-tuan-002: bảng WeeklyReviewDrafts (Liquibase v0.14.0-0001) — nháp tách khỏi review, unique theo tuần.</summary>
internal sealed class ReviewDraftConfiguration : IEntityTypeConfiguration<ReviewDraft>
{
    public void Configure(EntityTypeBuilder<ReviewDraft> builder)
    {
        builder.ToTable("WeeklyReviewDrafts");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.WeekNumber).IsRequired();
        builder.Property(d => d.Stress).HasConversion<byte?>().HasColumnType("tinyint");
        builder.Property(d => d.Note).HasMaxLength(2000);
        builder.Property(d => d.PhotoUrl).HasMaxLength(2048);
        // Save thay cả list → so sánh theo tham chiếu là đủ
        builder.Property(d => d.Videos).HasColumnType("nvarchar(max)").IsRequired()
            .HasConversion(v => ReviewJson.Videos(v), json => ReviewJson.Videos(json),
                new ValueComparer<IReadOnlyList<ReviewVideo>>((a, b) => ReferenceEquals(a, b), v => v.GetHashCode(), v => v));
        builder.Property(d => d.UpdatedAt).IsRequired();
        builder.HasOne<Student>().WithMany().HasForeignKey(d => d.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Phase>().WithMany().HasForeignKey(d => d.PhaseId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(d => d.Content);
        builder.Ignore(d => d.DomainEvents);
    }
}
