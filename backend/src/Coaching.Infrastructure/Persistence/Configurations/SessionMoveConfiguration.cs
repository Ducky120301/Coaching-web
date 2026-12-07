using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-002: bảng SessionMoves (xoá theo phase; UX_SessionMoves_PhaseId_FromDate do Liquibase quản).</summary>
internal sealed class SessionMoveConfiguration : IEntityTypeConfiguration<SessionMove>
{
    public void Configure(EntityTypeBuilder<SessionMove> builder)
    {
        builder.ToTable("SessionMoves");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.FromDate).IsRequired();
        builder.Property(m => m.ToDate).IsRequired();
        builder.HasOne<Phase>().WithMany().HasForeignKey(m => m.PhaseId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(m => m.DomainEvents);
    }
}
