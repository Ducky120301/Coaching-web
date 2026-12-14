using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f09-review-tuan-001: bảng WeeklyReviewResponses (Liquibase v0.14.0-0001) — nhận xét theo bài + mục bổ sung là JSON.</summary>
internal sealed class ReviewResponseConfiguration : IEntityTypeConfiguration<ReviewResponse>
{
    public void Configure(EntityTypeBuilder<ReviewResponse> builder)
    {
        builder.ToTable("WeeklyReviewResponses");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Kind).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(r => r.SubmissionNumber).IsRequired();
        builder.Property(r => r.At).IsRequired();
        builder.Property(r => r.ByUserId).IsRequired();
        builder.Property(r => r.WeekComment).HasMaxLength(2000);
        builder.Property(r => r.InternalNote).HasMaxLength(2000);
        // phản hồi không sửa sau khi tạo → so sánh theo tham chiếu là đủ
        builder.Property(r => r.ExerciseComments).HasColumnType("nvarchar(max)").IsRequired()
            .HasConversion(c => ReviewJson.Serialize(c), json => ReviewJson.Deserialize<List<ExerciseComment>>(json),
                new ValueComparer<IReadOnlyList<ExerciseComment>>((a, b) => ReferenceEquals(a, b), c => c.GetHashCode(), c => c));
        builder.Property(r => r.Items).HasColumnType("nvarchar(max)").IsRequired()
            .HasConversion(i => ReviewJson.Serialize(i), json => ReviewJson.Deserialize<List<string>>(json),
                new ValueComparer<IReadOnlyList<string>>((a, b) => ReferenceEquals(a, b), i => i.GetHashCode(), i => i));
    }
}
