using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng PhaseOriginalMealItems (Liquibase v0.8.0-0001). @BR-f05b-thuc-don-chi-tieu-027: bản chụp lúc chốt là cột của chính dòng
/// (Name, FoodGroup, Unit, Kcal/Carb/Fat/Protein decimal(9,2) NULL, Quantity decimal(9,1)) — thuộc tính private như Food của F04.
/// FK FoodId → Foods NO ACTION (FK_PhaseOriginalMealItems_Foods_FoodId) do Liquibase tạo, EF không khai báo (như SessionExercises).
/// </summary>
internal sealed class OriginalMealItemConfiguration : IEntityTypeConfiguration<OriginalMealItem>
{
    private const int CodeMaxLength = 20;

    public void Configure(EntityTypeBuilder<OriginalMealItem> builder)
    {
        builder.ToTable("PhaseOriginalMealItems");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property<Guid>("OriginalMealId"); // FK bóng — quan hệ ở OriginalMealConfiguration
        builder.HasIndex("OriginalMealId");

        builder.Property<string>("Name").HasMaxLength(Food.NameMaxLength).IsRequired();
        builder.Property<FoodGroup>("FoodGroup").HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();
        builder.Property<FoodUnit>("Unit").HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();
        foreach (var column in new[] { "Kcal", "Carb", "Fat", "Protein" })
            builder.Property<decimal?>(column).HasPrecision(9, 2);
        builder.Property<decimal>("QuantityValue").HasColumnName("Quantity").HasPrecision(9, 1);

        builder.Ignore(i => i.Snapshot);
        builder.Ignore(i => i.Quantity);
        builder.Ignore(i => i.Amounts);
    }
}
