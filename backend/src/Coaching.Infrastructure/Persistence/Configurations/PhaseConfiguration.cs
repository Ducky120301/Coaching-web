using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f05a-phase-buoi-tap-001: bảng Phases; buổi tập là entity con (bảng PhaseSessions, FK bóng PhaseId, xoá theo phase).</summary>
internal sealed class PhaseConfiguration : IEntityTypeConfiguration<Phase>
{
    public void Configure(EntityTypeBuilder<Phase> builder)
    {
        builder.ToTable("Phases");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.Name).HasMaxLength(Phase.NameMaxLength).IsRequired();
        builder.Property(p => p.Goal).HasMaxLength(Phase.GoalMaxLength);
        builder.Property(p => p.ScheduleNote).HasMaxLength(Phase.NoteMaxLength);
        // @ADR-f05a-phase-buoi-tap-007: trạng thái lưu mã enum dạng chuỗi
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Ignore(p => p.EndDate);

        builder.HasIndex(p => new { p.ProgramId, p.StartDate });
        builder.HasIndex(p => new { p.StudentId, p.StartDate });
        builder.HasOne<Program>().WithMany().HasForeignKey(p => p.ProgramId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(p => p.Version).IsRowVersion();

        builder.HasMany(p => p.Sessions).WithOne().HasForeignKey("PhaseId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Sessions).UsePropertyAccessMode(PropertyAccessMode.Field); // field _sessions
        // @ADR-f05b-thuc-don-chi-tieu-001: bữa là entity con (bảng PhaseMeals, FK bóng PhaseId, xoá theo phase)
        builder.HasMany(p => p.Meals).WithOne().HasForeignKey("PhaseId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Meals).UsePropertyAccessMode(PropertyAccessMode.Field); // field _meals
        // @ADR-f05b-thuc-don-chi-tieu-001 @ADR-f05b-thuc-don-chi-tieu-006: thực đơn gốc xoá theo phase; chốt lại xoá bản cũ (orphan delete)
        builder.HasMany(p => p.OriginalMeals).WithOne().HasForeignKey("PhaseId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.OriginalMeals).UsePropertyAccessMode(PropertyAccessMode.Field); // field _originalMeals
        builder.Ignore(p => p.HasOriginalMenu);
        // @ADR-f05b-thuc-don-chi-tieu-011: thay trọn danh sách → dòng cũ bị xoá (orphan delete), xoá theo phase
        builder.HasMany(p => p.Supplements).WithOne().HasForeignKey("PhaseId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Supplements).UsePropertyAccessMode(PropertyAccessMode.Field); // field _supplements
        builder.Ignore(p => p.DomainEvents);
    }
}
