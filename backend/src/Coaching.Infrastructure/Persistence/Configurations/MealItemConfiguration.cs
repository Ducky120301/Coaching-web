using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng PhaseMealItems (Liquibase v0.8.0-0001). @ADR-f05b-thuc-don-chi-tieu-003: bản chụp là 7 thuộc tính private ↔ 7 cột của chính
/// dòng (4 số liệu cùng NULL = không tính macro); @ADR-f05b-thuc-don-chi-tieu-004: lượng decimal(9,1). FK tới Foods chỉ ở DB
/// (FK_PhaseMealItems_Foods_FoodId, NO ACTION — ADR-f05b-thuc-don-chi-tieu-012), như SessionExercises của F05a.
/// </summary>
internal sealed class MealItemConfiguration : IEntityTypeConfiguration<MealItem>
{
    private const int CodeMaxLength = 20;

    public void Configure(EntityTypeBuilder<MealItem> builder)
    {
        builder.ToTable("PhaseMealItems");
        builder.HasKey(i => i.Id);
        // Id do Domain sinh: món mới thêm qua navigation phải được EF coi là Added
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property<Guid>("MealId");
        builder.HasOne<Meal>()
            .WithMany(m => m.Items)
            .HasForeignKey("MealId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property<string>("Name").HasMaxLength(Food.NameMaxLength).IsRequired();
        builder.Property<FoodGroup>("FoodGroup").HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();
        builder.Property<FoodUnit>("Unit").HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();
        foreach (var column in new[] { "Kcal", "Carb", "Fat", "Protein" })
            builder.Property<decimal?>(column).HasPrecision(9, 2);
        builder.Ignore(i => i.Snapshot);

        builder.ComplexProperty(i => i.Quantity, q => q.Property(x => x.Value).HasColumnName("Quantity").HasPrecision(9, 1));
        builder.Property(i => i.OriginalItemId);

        builder.HasIndex("MealId");
        builder.HasIndex(i => i.FoodId);
    }
}
