using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-002: bảng SessionLogs (Liquibase v0.11.0-0001 — index/CHECK do Liquibase quản).</summary>
internal sealed class SessionLogConfiguration : IEntityTypeConfiguration<SessionLog>
{
    public void Configure(EntityTypeBuilder<SessionLog> builder)
    {
        builder.ToTable("SessionLogs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Date).IsRequired();
        builder.Property(l => l.SessionName).HasMaxLength(SessionLog.SessionNameMaxLength).IsRequired();
        builder.Property(l => l.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.UpdatedAt).IsRequired();
        builder.HasOne<Student>().WithMany().HasForeignKey(l => l.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Phase>().WithMany().HasForeignKey(l => l.PhaseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(l => l.Sets).WithOne().HasForeignKey("SessionLogId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(l => l.Sets).UsePropertyAccessMode(PropertyAccessMode.Field); // field _sets
        builder.Property(l => l.OriginDate);
        // @ADR-f12-nhat-ky-checkin-001: bản chụp bài, xoá theo nhật ký
        builder.HasMany(l => l.Exercises).WithOne().HasForeignKey("SessionLogId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(l => l.Exercises).UsePropertyAccessMode(PropertyAccessMode.Field); // field _exercises
        builder.Ignore(l => l.HasSnapshot);
        builder.Ignore(l => l.Progress);
        builder.Ignore(l => l.DomainEvents);
    }
}
