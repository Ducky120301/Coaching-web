using Coaching.Domain.Coaches;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f05a-phase-buoi-tap-001: bảng Programs (Liquibase v0.7.0-0001).</summary>
internal sealed class ProgramConfiguration : IEntityTypeConfiguration<Program>
{
    public void Configure(EntityTypeBuilder<Program> builder)
    {
        builder.ToTable("Programs");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        // @BR-f05a-phase-buoi-tap-001: một chương trình mỗi học viên
        builder.HasIndex(p => p.StudentId).IsUnique();
        builder.HasIndex(p => p.CoachId);
        builder.HasOne<Coach>().WithMany().HasForeignKey(p => p.CoachId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Student>().WithMany().HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(p => p.DomainEvents);
    }
}
