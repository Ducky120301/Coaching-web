using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Thực phẩm bổ sung của phase (bảng PhaseSupplements). @ADR-f05b-thuc-don-chi-tieu-011: chữ tự do, không bản chụp thư viện, thay trọn
/// danh sách mỗi lần lưu (Id mới).
/// </summary>
public sealed class PhaseSupplement : Entity<Guid>
{
    public const int NameMaxLength = 100;
    public const int DoseMaxLength = 100;
    public const int TimingMaxLength = 100;

    /// <summary>@BR-f05b-thuc-don-chi-tieu-034: vị trí 1..n trên toàn phase.</summary>
    public int Position { get; private set; }

    public string Name { get; private set; } = default!;

    public string? Dose { get; private set; }

    public SupplementGroup Group { get; private set; }

    public string? Timing { get; private set; }

    // @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033
    public SupplementSchedule Schedule => SupplementGroups.ScheduleOf(Group);

    private PhaseSupplement() { }

    private PhaseSupplement(Guid id) : base(id) { }

    /// <summary>Kiểm một dòng (tên → liều → nhóm → thời điểm); lỗi → DomainException, chưa ghi gì vào phase.</summary>
    internal static PhaseSupplement Create(SupplementDraft draft, int position)
    {
        ArgumentNullException.ThrowIfNull(draft);

        // @BR-f05b-thuc-don-chi-tieu-028: chữ tự do, không cần có trong thư viện thực phẩm
        var name = draft.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new DomainException("supplement.name_required", "Nhập tên thực phẩm bổ sung.");
        if (name.Length > NameMaxLength)
            throw new DomainException("supplement.name_too_long", $"Tên thực phẩm bổ sung tối đa {NameMaxLength} ký tự.");

        // @BR-f05b-thuc-don-chi-tieu-029
        var dose = OptionalText.Normalize(draft.Dose, DoseMaxLength, "supplement.dose_too_long",
            $"Liều dùng tối đa {DoseMaxLength} ký tự.");

        // @BR-f05b-thuc-don-chi-tieu-030
        var group = SupplementGroups.Parse(draft.Group);

        // @BR-f05b-thuc-don-chi-tieu-031
        var timing = OptionalText.Normalize(draft.Timing, TimingMaxLength, "supplement.timing_too_long",
            $"Thời điểm dùng tối đa {TimingMaxLength} ký tự.");

        return new PhaseSupplement(Guid.CreateVersion7())
        {
            Position = position,
            Name = name,
            Dose = dose,
            Group = group,
            Timing = timing,
        };
    }

    // @BR-f05c-nhan-ban-phase-024 @ADR-f05c-nhan-ban-phase-001: chép thực phẩm bổ sung của phase nguồn — Id mới; giữ vị trí, tên, liều,
    // nhóm, thời điểm dùng (không kiểm lại: nguồn đã hợp lệ lúc lưu)
    internal static PhaseSupplement CopyOf(PhaseSupplement source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new PhaseSupplement(Guid.CreateVersion7())
        {
            Position = source.Position,
            Name = source.Name,
            Dose = source.Dose,
            Group = source.Group,
            Timing = source.Timing,
        };
    }

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: thực phẩm bổ sung theo bản chụp — luôn Id mới (như ReplaceSupplements).</summary>
    internal static PhaseSupplement Restore(SupplementContent content, int position) => new(Guid.CreateVersion7())
    {
        Position = position,
        Name = content.Name,
        Dose = content.Dose,
        Group = content.Group,
        Timing = content.Timing,
    };
}
