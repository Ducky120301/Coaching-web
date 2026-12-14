using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-001: bảng WeeklyReviews — trạng thái hiện tại, thời điểm nộp và phản hồi.</summary>
internal sealed class WeeklyReviewConfiguration : IEntityTypeConfiguration<WeeklyReview>
{
    public void Configure(EntityTypeBuilder<WeeklyReview> builder)
    {
        builder.ToTable("WeeklyReviews");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.WeekNumber).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.SubmittedAt).IsRequired();
        builder.Property(r => r.RespondedAt);
        builder.HasOne<Student>().WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Phase>().WithMany().HasForeignKey(r => r.PhaseId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(r => r.DomainEvents);
        // F09 T3 — tạm bỏ qua tới khi Liquibase v0.14.0 (Task 8) có cột/bảng
        builder.Ignore(r => r.DeadlineAt);
        builder.Ignore(r => r.IsLate);
        builder.Ignore(r => r.LatestNumber);
        builder.Ignore(r => r.Submissions);
        builder.Ignore(r => r.Responses);
        builder.Ignore(r => r.Latest);
        builder.Ignore(r => r.LatestResponse);
    }
}
