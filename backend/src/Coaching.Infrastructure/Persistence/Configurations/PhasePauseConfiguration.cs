using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// @ADR-f10-chuyen-phase-002: bảng PhasePauses (Liquibase v0.12.0-0001 — FK cascade, CHECK ResumedOn ≥ PausedOn, index và unique lọc khoảng mở do
/// Liquibase quản, không khai ở đây).
/// </summary>
internal sealed class PhasePauseConfiguration : IEntityTypeConfiguration<PhasePause>
{
    public void Configure(EntityTypeBuilder<PhasePause> builder)
    {
        builder.ToTable("PhasePauses");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.PhaseId).IsRequired();
        builder.Property(p => p.PausedOn).IsRequired();
        builder.Property(p => p.ResumedOn);
        builder.Ignore(p => p.IsOpen);
    }
}
