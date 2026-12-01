using Coaching.Domain.Coaches;
using Coaching.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f04-thu-vien-thuc-pham-006: bảng FoodLibrarySeeds (Liquibase v0.6.0-0002).</summary>
internal sealed class FoodLibrarySeedConfiguration : IEntityTypeConfiguration<FoodLibrarySeed>
{
    public void Configure(EntityTypeBuilder<FoodLibrarySeed> builder)
    {
        builder.ToTable("FoodLibrarySeeds");
        builder.HasKey(s => s.CoachId);
        builder.Property(s => s.CoachId).ValueGeneratedNever();
        builder.HasOne<Coach>().WithOne().HasForeignKey<FoodLibrarySeed>(s => s.CoachId).OnDelete(DeleteBehavior.Restrict);
    }
}
