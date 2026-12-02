using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>Bảng PhaseSessions — entity con của Phase (quan hệ khai báo ở PhaseConfiguration, FK bóng PhaseId).</summary>
internal sealed class PhaseSessionConfiguration : IEntityTypeConfiguration<PhaseSession>
{
    public void Configure(EntityTypeBuilder<PhaseSession> builder)
    {
        builder.ToTable("PhaseSessions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Name).HasMaxLength(PhaseSession.NameMaxLength).IsRequired();
        builder.Property(s => s.Type).HasConversion<string>().HasMaxLength(20); // tên enum: "FullBody", "ChestBack"…
        builder.Property(s => s.MuscleGroups).HasMaxLength(PhaseSession.MuscleGroupsMaxLength);
        builder.Property(s => s.Note).HasMaxLength(PhaseSession.NoteMaxLength);
        builder.Property(s => s.Weekday).HasConversion<byte?>(); // cột tinyint

        builder.Property<Guid>("PhaseId"); // FK bóng — quan hệ ở PhaseConfiguration
        builder.HasIndex("PhaseId");
        // @BR-f05a-phase-buoi-tap-014 @ADR-f05a-phase-buoi-tap-002: mỗi thứ tối đa một buổi (khớp index Liquibase) — EF biết để xếp thứ tự lệnh khi buổi nhường thứ
        builder.HasIndex("PhaseId", nameof(PhaseSession.Weekday))
            .IsUnique()
            .HasFilter("[Weekday] IS NOT NULL")
            .HasDatabaseName("IX_PhaseSessions_PhaseId_Weekday");
    }
}
