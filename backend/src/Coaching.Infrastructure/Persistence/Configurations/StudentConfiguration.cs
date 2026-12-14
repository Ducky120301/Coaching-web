using Coaching.Domain.Coaches;
using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

internal sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.ToTable("Students");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.FullName).HasMaxLength(Student.FullNameMaxLength).IsRequired();
        builder.Property(s => s.Email)
            .HasConversion(e => e.Value, v => Email.Create(v))
            .HasMaxLength(Email.MaxLength)
            .IsRequired();
        // @BR-f02-ho-so-hoc-vien-001: chốt chặn cuối; kiểm trùng chính nằm ở Identity (gồm cả tài khoản coach)
        builder.HasIndex(s => s.Email).IsUnique();

        builder.Property(s => s.AccountStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.CoachingStatus).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(s => s.UserId).IsUnique();
        builder.HasIndex(s => new { s.CoachId, s.CreatedAt });
        builder.HasOne<Coach>().WithMany().HasForeignKey(s => s.CoachId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithOne().HasForeignKey<Student>(s => s.UserId).OnDelete(DeleteBehavior.Restrict);

        // @ADR-f02-ho-so-hoc-vien-002: toàn bộ mục form trong 1 cột JSON
        builder.OwnsOne(s => s.Registration, r => r.ToJson("Registration"));
        builder.Navigation(s => s.Registration).IsRequired();
        builder.Ignore(s => s.MissingRequiredFields);
        // @ADR-f09-review-tuan-010: hạn review riêng — hai cột tách, value object dựng lại khi đọc
        builder.Property<byte?>("_reviewDeadlineOffsetDays").HasColumnName("ReviewDeadlineOffsetDays").HasColumnType("tinyint");
        builder.Property<TimeOnly?>("_reviewDeadlineTime").HasColumnName("ReviewDeadlineTime").HasColumnType("time(0)");
        builder.Ignore(s => s.ReviewDeadline);
        builder.Ignore(s => s.EffectiveReviewDeadline);

        // @ADR-f02-ho-so-hoc-vien-004: rowversion là concurrency token của mọi lệnh sửa
        builder.Property(s => s.Version).IsRowVersion();

        // @ADR-f02-ho-so-hoc-vien-005: lịch sử là entity con, bảng riêng, chỉ thêm
        builder.OwnsMany(s => s.StatusHistory, h =>
        {
            h.ToTable("StudentCoachingStatusChanges");
            h.WithOwner().HasForeignKey("StudentId");
            h.HasKey(c => c.Id);
            h.Property(c => c.Id).ValueGeneratedNever();
            h.Property(c => c.FromStatus).HasConversion<string>().HasMaxLength(20);
            h.Property(c => c.ToStatus).HasConversion<string>().HasMaxLength(20);
            h.Property(c => c.Reason).HasMaxLength(Student.ReasonMaxLength).IsRequired();
            h.HasIndex("StudentId", nameof(CoachingStatusChange.At));
        });
        builder.Navigation(s => s.StatusHistory).UsePropertyAccessMode(PropertyAccessMode.Field);

        // @ADR-f01-p1-tai-khoan-hoc-vien-006: lịch sử tài khoản là entity con, bảng riêng, chỉ thêm
        builder.OwnsMany(s => s.AccountEvents, e =>
        {
            e.ToTable("StudentAccountEvents");
            e.WithOwner().HasForeignKey("StudentId");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.FromEmail).HasMaxLength(Email.MaxLength);
            e.Property(x => x.ToEmail).HasMaxLength(Email.MaxLength);
            e.HasIndex("StudentId", nameof(StudentAccountEvent.At));
        });
        builder.Navigation(s => s.AccountEvents).UsePropertyAccessMode(PropertyAccessMode.Field);

        // @ADR-f02-ho-so-hoc-vien-003
        builder.Property(s => s.SearchKey).HasMaxLength(Student.SearchKeyMaxLength).IsRequired();
        builder.Ignore(s => s.DomainEvents);
    }
}
