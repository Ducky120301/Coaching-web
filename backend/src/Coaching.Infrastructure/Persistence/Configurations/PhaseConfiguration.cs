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
        builder.Ignore(p => p.EndedWeeks);
        builder.Ignore(p => p.Timeline); // @ADR-f10-chuyen-phase-002: tính từ StartDate/Weeks (+ khoảng dừng từ Task 2), không lưu
        // @ADR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-020: ngày kết thúc thực tế (date NULL, Liquibase v0.9.0-0001 — CHECK
        // CK_Phases_EndedOn và index do Liquibase quản, không khai ở đây)
        builder.Property(p => p.EndedOn);
        // @ADR-f10-chuyen-phase-004: kết luận + lý do / mục tiêu phase tiếp theo + người / lúc sửa cuối (Liquibase v0.12.0-0001)
        builder.Property(p => p.Conclusion).HasMaxLength(Phase.ConclusionMaxLength);
        builder.Property(p => p.NextPhaseNote).HasMaxLength(Phase.ConclusionMaxLength);
        builder.Property(p => p.ConclusionUpdatedAt);
        builder.Property(p => p.ConclusionUpdatedByUserId);

        builder.HasIndex(p => new { p.ProgramId, p.StartDate });
        builder.HasIndex(p => new { p.StudentId, p.StartDate });
        builder.HasOne<Program>().WithMany().HasForeignKey(p => p.ProgramId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(p => p.Version).IsRowVersion();

        // @ADR-f05b-thuc-don-chi-tieu-009: chỉ tiêu là cột trên Phases (Liquibase v0.8.0-0003). Targets bắt buộc (luôn khác null);
        // 4 chỉ tiêu con là complex type tuỳ chọn — cột {Loại}Kind/From NULL = chưa đặt. Bước là int, còn lại decimal(9,1).
        builder.ComplexProperty(p => p.Targets, targets =>
        {
            MapTarget(targets.ComplexProperty(t => t.Steps), "Steps", whole: true);
            MapTarget(targets.ComplexProperty(t => t.Sleep), "Sleep", whole: false);
            MapTarget(targets.ComplexProperty(t => t.Water), "Water", whole: false);
            MapTarget(targets.ComplexProperty(t => t.Salt), "Salt", whole: false);
            targets.Property(t => t.Weight).HasColumnName("WeightTarget").HasMaxLength(ActivityTargets.WeightMaxLength);
        });

        // @ADR-f05b-thuc-don-chi-tieu-010: tinyint cờ. KHÔNG HasDefaultValue — EF sẽ bỏ qua None (0) khi chèn và DB đổi thành 15;
        // DEFAULT 15 của cột chỉ dành cho dòng có trước F05b (NFR-f05b-thuc-don-chi-tieu-003)
        builder.Property(p => p.CheckInMetrics).HasColumnType("tinyint").IsRequired();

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
        // @ADR-f06b-phien-ban-giao-an-004: phiên bản là entity con (bảng PhaseVersions, FK PhaseId, xoá theo phase)
        builder.HasMany(p => p.Versions).WithOne().HasForeignKey(v => v.PhaseId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Versions).UsePropertyAccessMode(PropertyAccessMode.Field); // field _versions
        builder.Ignore(p => p.CurrentVersion);
        builder.Ignore(p => p.PendingVersion);
        // @ADR-f10-chuyen-phase-002: khoảng tạm dừng là entity con (bảng PhasePauses, FK PhaseId, xoá theo phase). Luôn nạp cùng phase (AutoInclude)
        // vì mọi phép tính ngày kết thúc / tuần / buổi cần chúng — kể cả danh sách chỉ dòng Phases
        builder.HasMany(p => p.Pauses).WithOne().HasForeignKey(x => x.PhaseId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Pauses).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude(); // field _pauses
        builder.Ignore(p => p.PausedSince);
        builder.Ignore(p => p.PausePeriods);
        builder.Ignore(p => p.DomainEvents);
    }

    private static void MapTarget(ComplexPropertyBuilder<ActivityTarget> target, string prefix, bool whole)
    {
        target.Property(t => t.Kind).HasColumnName($"{prefix}Kind").HasConversion<string>().HasMaxLength(10);
        var from = target.Property(t => t.From).HasColumnName($"{prefix}From");
        var to = target.Property(t => t.To).HasColumnName($"{prefix}To");
        if (whole)
        {
            from.HasConversion<int>();
            to.HasConversion<int?>();
        }
        else
        {
            from.HasPrecision(9, 1);
            to.HasPrecision(9, 1);
        }
    }
}
