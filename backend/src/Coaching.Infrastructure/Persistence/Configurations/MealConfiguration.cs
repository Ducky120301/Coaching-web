using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng PhaseMeals (Liquibase v0.8.0-0001) — entity con của Phase (quan hệ ở PhaseConfiguration, FK bóng PhaseId).
/// @ADR-f05b-thuc-don-chi-tieu-001: giờ ăn là 2 thuộc tính private ↔ 2 cột time(0) NULL; Time chỉ là cách đọc.
/// @ADR-f05b-thuc-don-chi-tieu-008: OriginalMealId không có FK.
/// </summary>
internal sealed class MealConfiguration : IEntityTypeConfiguration<Meal>
{
    public void Configure(EntityTypeBuilder<Meal> builder)
    {
        builder.ToTable("PhaseMeals");
        builder.HasKey(m => m.Id);
        // Id do Domain sinh: bữa mới thêm qua navigation phải được EF coi là Added
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Name).HasMaxLength(Meal.NameMaxLength).IsRequired();
        builder.Property<TimeOnly?>("StartTime").HasColumnType("time(0)");
        builder.Property<TimeOnly?>("EndTime").HasColumnType("time(0)");
        builder.Ignore(m => m.Time);
        builder.Property(m => m.OriginalMealId);

        builder.Property<Guid>("PhaseId");
        builder.HasIndex("PhaseId");
    }
}
