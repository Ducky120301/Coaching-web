using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng PhaseOriginalMeals (Liquibase v0.8.0-0001). @ADR-f05b-thuc-don-chi-tieu-001: bản gốc là cặp bảng riêng, FK bóng PhaseId (quan hệ
/// ở PhaseConfiguration); giờ ăn là 2 cột time(0) map từ thuộc tính private.
/// </summary>
internal sealed class OriginalMealConfiguration : IEntityTypeConfiguration<OriginalMeal>
{
    public void Configure(EntityTypeBuilder<OriginalMeal> builder)
    {
        builder.ToTable("PhaseOriginalMeals");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Name).HasMaxLength(Meal.NameMaxLength).IsRequired();
        builder.Property<TimeOnly?>("StartTime").HasColumnType("time(0)");
        builder.Property<TimeOnly?>("EndTime").HasColumnType("time(0)");
        builder.Ignore(m => m.Time);
        builder.Ignore(m => m.Totals);

        builder.Property<Guid>("PhaseId");
        builder.HasIndex("PhaseId");

        builder.HasMany(m => m.Items).WithOne().HasForeignKey("OriginalMealId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(m => m.Items).UsePropertyAccessMode(PropertyAccessMode.Field); // field _items
    }
}
