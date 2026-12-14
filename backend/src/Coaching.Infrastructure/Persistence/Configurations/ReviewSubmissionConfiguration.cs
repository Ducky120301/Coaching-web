using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f09-review-tuan-001 @ADR-f09-review-tuan-004: bảng WeeklyReviewSubmissions (Liquibase v0.14.0-0001) — video + bản chụp là JSON.</summary>
internal sealed class ReviewSubmissionConfiguration : IEntityTypeConfiguration<ReviewSubmission>
{
    public void Configure(EntityTypeBuilder<ReviewSubmission> builder)
    {
        builder.ToTable("WeeklyReviewSubmissions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Number).IsRequired();
        builder.Property(s => s.SubmittedAt).IsRequired();
        builder.Property(s => s.Stress).HasConversion<byte?>().HasColumnType("tinyint");
        builder.Property(s => s.Note).HasMaxLength(2000);
        builder.Property(s => s.PhotoUrl).HasMaxLength(2048);
        builder.Property(s => s.PhotoMark).HasConversion<string>().HasMaxLength(10).IsRequired();
        // Domain thay cả list khi đổi dấu link → so sánh theo tham chiếu là đủ
        builder.Property(s => s.Videos).HasColumnType("nvarchar(max)").IsRequired()
            .HasConversion(v => ReviewJson.Videos(v), json => ReviewJson.Videos(json),
                new ValueComparer<IReadOnlyList<ReviewVideo>>((a, b) => ReferenceEquals(a, b), v => v.GetHashCode(), v => v));
        builder.Property(s => s.Snapshot).HasColumnType("nvarchar(max)");
    }
}
