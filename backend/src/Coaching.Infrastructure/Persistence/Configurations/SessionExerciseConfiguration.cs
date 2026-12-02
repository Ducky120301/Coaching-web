using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng SessionExercises (Liquibase v0.7.0). @ADR-f05a-phase-buoi-tap-005: bản chụp là cột của chính dòng;
/// @ADR-f05a-phase-buoi-tap-004: liều là 4 cột (Sets tinyint, Reps, Rir, RestSeconds smallint) — RPE không lưu.
/// </summary>
internal sealed class SessionExerciseConfiguration : IEntityTypeConfiguration<SessionExercise>
{
    public void Configure(EntityTypeBuilder<SessionExercise> builder)
    {
        builder.ToTable("SessionExercises");
        builder.HasKey(e => e.Id);
        // Id do Domain sinh: dòng mới thêm qua navigation phải được EF coi là Added (không phải Modified)
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property<Guid>("SessionId");
        builder.HasOne<PhaseSession>()
            .WithMany(s => s.Exercises)
            .HasForeignKey("SessionId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(e => e.Note).HasMaxLength(SessionExercise.NoteMaxLength);

        builder.ComplexProperty(e => e.Snapshot, snapshot =>
        {
            snapshot.Property(s => s.Name).HasColumnName("Name").HasMaxLength(Exercise.NameMaxLength).IsRequired();
            snapshot.Property(s => s.MuscleGroup).HasColumnName("MuscleGroup").HasMaxLength(ExerciseCategory.NameMaxLength)
                .IsRequired();
            snapshot.Property(s => s.Equipment).HasColumnName("Equipment").HasMaxLength(ExerciseCategory.NameMaxLength)
                .IsRequired();
            snapshot.Property(s => s.VideoUrl).HasColumnName("VideoUrl").HasMaxLength(Exercise.VideoUrlMaxLength);
        });

        builder.ComplexProperty(e => e.Dose, dose =>
        {
            dose.Property(d => d.Sets).HasColumnName("Sets").HasConversion<byte>();
            dose.Property(d => d.Reps).HasColumnName("Reps").HasMaxLength(10).IsRequired();
            dose.Property(d => d.Rir).HasColumnName("Rir").HasMaxLength(5).IsRequired();
            dose.Property(d => d.RestSeconds).HasColumnName("RestSeconds").HasConversion<short>();
        });
    }
}
