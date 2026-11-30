using Coaching.Domain.Coaches;
using Coaching.Domain.Foods;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f04-thu-vien-thuc-pham-001: bảng Foods (Liquibase v0.6.0-0001).</summary>
internal sealed class FoodConfiguration : IEntityTypeConfiguration<Food>
{
    private const int CodeMaxLength = 20;

    public void Configure(EntityTypeBuilder<Food> builder)
    {
        builder.ToTable("Foods");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.Name).HasMaxLength(Food.NameMaxLength).IsRequired();
        builder.Property(f => f.NameKey).HasMaxLength(Food.KeyMaxLength).IsRequired();
        builder.Property(f => f.SearchKey).HasMaxLength(Food.KeyMaxLength).IsRequired();

        // @ADR-f04-thu-vien-thuc-pham-003: nhóm/đơn vị lưu mã enum dạng chuỗi
        builder.Property(f => f.Group).HasColumnName("Group").HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();
        builder.Property(f => f.Unit).HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();

        // @ADR-f04-thu-vien-thuc-pham-004: 4 thuộc tính private của aggregate ↔ 4 cột decimal(9,2) NULL; Nutrition chỉ là cách đọc
        foreach (var column in new[] { "Kcal", "Carb", "Fat", "Protein" })
            builder.Property<decimal?>(column).HasPrecision(9, 2);
        builder.Ignore(f => f.Nutrition);

        // @BR-f04-thu-vien-thuc-pham-002 @ADR-f04-thu-vien-thuc-pham-001: chốt chặn cuối khi hai request đua (không gồm Unit)
        builder.HasIndex(f => new { f.CoachId, f.NameKey }).IsUnique();
        builder.HasIndex(f => new { f.CoachId, f.IsHidden });
        builder.HasOne<Coach>().WithMany().HasForeignKey(f => f.CoachId).OnDelete(DeleteBehavior.Restrict);

        // @BR-f04-thu-vien-thuc-pham-014: rowversion là concurrency token của mọi lệnh sửa
        builder.Property(f => f.Version).IsRowVersion();
        builder.Ignore(f => f.DomainEvents);
    }
}
