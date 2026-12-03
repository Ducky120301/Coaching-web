using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng PhaseSupplements (Liquibase v0.8.0-0002). @ADR-f05b-thuc-don-chi-tieu-011: nhóm lưu tên enum (CHECK IN 4 mã ở DB), ngày áp dụng
/// không lưu; FK bóng PhaseId (quan hệ ở PhaseConfiguration).
/// </summary>
internal sealed class PhaseSupplementConfiguration : IEntityTypeConfiguration<PhaseSupplement>
{
    public void Configure(EntityTypeBuilder<PhaseSupplement> builder)
    {
        builder.ToTable("PhaseSupplements");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Name).HasMaxLength(PhaseSupplement.NameMaxLength).IsRequired();
        builder.Property(s => s.Dose).HasMaxLength(PhaseSupplement.DoseMaxLength);
        builder.Property(s => s.Timing).HasMaxLength(PhaseSupplement.TimingMaxLength);
        builder.Property(s => s.Group).HasColumnName("Group").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Ignore(s => s.Schedule);

        builder.Property<Guid>("PhaseId");
        builder.HasIndex("PhaseId");
    }
}
