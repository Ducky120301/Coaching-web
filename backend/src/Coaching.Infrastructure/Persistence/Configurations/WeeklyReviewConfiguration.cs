using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-001 @ADR-f09-review-tuan-001: bảng WeeklyReviews (Liquibase v0.11.0-0001, v0.14.0-0001 — index/CHECK do Liquibase quản).</summary>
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
        // @ADR-f09-review-tuan-001: hạn chốt, Trễ, số bản mới nhất; bản nộp + phản hồi là entity con (bảng riêng, xoá theo review)
        builder.Property(r => r.DeadlineAt);
        builder.Property(r => r.IsLate).IsRequired();
        builder.Property(r => r.LatestNumber).IsRequired();
        builder.HasMany(r => r.Submissions).WithOne().HasForeignKey("WeeklyReviewId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Submissions).UsePropertyAccessMode(PropertyAccessMode.Field); // field _submissions
        builder.HasMany(r => r.Responses).WithOne().HasForeignKey("WeeklyReviewId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Responses).UsePropertyAccessMode(PropertyAccessMode.Field); // field _responses
        builder.Ignore(r => r.Latest);
        builder.Ignore(r => r.LatestResponse);
        builder.Ignore(r => r.DomainEvents);
    }
}
