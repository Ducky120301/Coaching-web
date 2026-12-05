using System.Text.Json;
using System.Text.Json.Serialization;
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-004: bảng PhaseVersions (Liquibase v0.10.0-0001 — index và ràng buộc do Liquibase
/// quản, không khai ở đây). Content (PhaseContent) và Changes (mảng chuỗi) lưu JSON: enum ghi tên, bỏ qua trường lạ, thiếu trường = mặc định — bản
/// chụp cũ vẫn đọc được khi cấu trúc phase thêm trường. Bản chụp bất biến (Domain chỉ thay cả đối tượng) nên so theo tham chiếu.
/// </summary>
internal sealed class PhaseVersionConfiguration : IEntityTypeConfiguration<PhaseVersion>
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    public void Configure(EntityTypeBuilder<PhaseVersion> builder)
    {
        builder.ToTable("PhaseVersions");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.PhaseId).IsRequired();
        builder.Property(v => v.Number).IsRequired();
        builder.Property(v => v.EffectiveDate).IsRequired();
        builder.Property(v => v.Reason).HasMaxLength(PhaseVersion.ReasonMaxLength).IsRequired();
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(v => v.CreatedByUserId);
        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.UpdatedAt);

        builder.Property(v => v.Content)
            .HasColumnType("nvarchar(max)")
            .IsRequired()
            .HasConversion(c => ToJson(c), json => FromJson<PhaseContent>(json),
                new ValueComparer<PhaseContent>((a, b) => ReferenceEquals(a, b), c => c.GetHashCode(), c => c));

        builder.Property(v => v.Changes)
            .HasColumnType("nvarchar(max)")
            .IsRequired()
            .HasConversion(c => ToJson(c), json => FromJson<List<string>>(json),
                new ValueComparer<IReadOnlyList<string>>((a, b) => ReferenceEquals(a, b), c => c.GetHashCode(), c => c));
    }

    internal static string ToJson<T>(T value) => JsonSerializer.Serialize(value, Json);

    internal static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;
}
