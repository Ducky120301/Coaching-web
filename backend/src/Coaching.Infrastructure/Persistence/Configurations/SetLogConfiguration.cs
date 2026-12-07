using Coaching.Domain.Exercises;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-001: bảng SetLogs — FK bóng SessionLogId (xoá theo nhật ký), FK bài thư viện (không xoá theo).</summary>
internal sealed class SetLogConfiguration : IEntityTypeConfiguration<SetLog>
{
    public void Configure(EntityTypeBuilder<SetLog> builder)
    {
        builder.ToTable("SetLogs");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Position).IsRequired();
        builder.Property(s => s.ExerciseId).IsRequired();
        builder.Property(s => s.ExerciseName).HasMaxLength(SetLog.ExerciseNameMaxLength).IsRequired();
        builder.Property(s => s.Kg).HasPrecision(6, 2);
        builder.Property(s => s.Reps);
        builder.HasOne<Exercise>().WithMany().HasForeignKey(s => s.ExerciseId).OnDelete(DeleteBehavior.Restrict);
    }
}
