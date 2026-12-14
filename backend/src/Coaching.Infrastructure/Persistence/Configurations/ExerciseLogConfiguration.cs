using Coaching.Domain.Exercises;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f12-nhat-ky-checkin-001: bảng ExerciseLogs (Liquibase v0.13.0-0001 — index/CHECK do Liquibase quản).</summary>
internal sealed class ExerciseLogConfiguration : IEntityTypeConfiguration<ExerciseLog>
{
    public void Configure(EntityTypeBuilder<ExerciseLog> builder)
    {
        builder.ToTable("ExerciseLogs");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Slot).IsRequired();
        builder.Property(e => e.ExerciseName).HasMaxLength(ExerciseLog.ExerciseNameMaxLength).IsRequired();
        builder.Property(e => e.VideoUrl).HasMaxLength(2048);
        builder.Property(e => e.PlannedReps).HasMaxLength(10).IsRequired();
        builder.Property(e => e.PlannedRir).HasMaxLength(10).IsRequired();
        builder.Property(e => e.CoachNote).HasMaxLength(500);
        builder.Property(e => e.ActualRir).HasConversion<byte?>().HasColumnType("tinyint");
        builder.Property(e => e.Note).HasMaxLength(ExerciseLog.NoteMaxLength);
        builder.HasOne<Exercise>().WithMany().HasForeignKey(e => e.ExerciseId).OnDelete(DeleteBehavior.Restrict);
    }
}
