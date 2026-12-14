using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-001: bảng CheckIns (UX_CheckIns_StudentId_Date do Liquibase quản).</summary>
internal sealed class CheckInConfiguration : IEntityTypeConfiguration<CheckIn>
{
    public void Configure(EntityTypeBuilder<CheckIn> builder)
    {
        builder.ToTable("CheckIns");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Date).IsRequired();
        builder.Property(c => c.WeightKg).HasPrecision(5, 2);
        builder.Property(c => c.Steps);
        builder.Property(c => c.SleepHours).HasPrecision(4, 2);
        builder.Property(c => c.TrainingAdherence).HasColumnType("tinyint");
        builder.Property(c => c.DietAdherence).HasColumnType("tinyint");
        builder.Property(c => c.WaistCm).HasPrecision(5, 2);
        builder.Property(c => c.Note).HasMaxLength(CheckIn.NoteMaxLength);
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.UpdatedAt).IsRequired();
        builder.HasOne<Student>().WithMany().HasForeignKey(c => c.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(c => c.DomainEvents);
    }
}
