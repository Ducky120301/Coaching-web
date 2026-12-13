using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-004: trạng thái lưu của phiên bản (chuỗi). "Đã thay" không lưu — suy ra lúc đọc (Applied nhưng không còn là bản
/// đang áp dụng).
/// </summary>
public enum PhaseVersionStatus
{
    Pending,
    Applied,
    Cancelled,
    NotApplied,
}

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-004: một phiên bản của phase (entity con, bảng PhaseVersions) — bản chụp trọn nội
/// dung (<see cref="Content"/>) và tóm tắt thay đổi tính sẵn (<see cref="Changes"/>, @ADR-f06b-phien-ban-giao-an-006). Chỉ <see cref="Phase"/>
/// tạo / đổi phiên bản.
/// </summary>
public sealed class PhaseVersion : Entity<Guid>
{
    public const int ReasonMaxLength = 500;

    /// <summary>@BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-019: lý do và tóm tắt của Bản 1.</summary>
    public const string InitialReason = "Phát hành ban đầu";

    public Guid PhaseId { get; private set; }

    public int Number { get; private set; }

    public DateOnly EffectiveDate { get; private set; }

    public string Reason { get; private set; } = default!;

    public IReadOnlyList<string> Changes { get; private set; } = [];

    public PhaseContent Content { get; private set; } = default!;

    public PhaseVersionStatus Status { get; private set; }

    /// <summary>null = Hệ thống (Bản 1 khi phase tự chạy).</summary>
    public Guid? CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    private PhaseVersion() { }

    private PhaseVersion(Guid id) : base(id) { }

    internal static PhaseVersion Create(Guid phaseId, int number, DateOnly effectiveDate, string reason, IReadOnlyList<string> changes,
        PhaseContent content, PhaseVersionStatus status, Guid? createdByUserId, DateTimeOffset createdAt) =>
        new(Guid.CreateVersion7())
        {
            PhaseId = phaseId,
            Number = number,
            EffectiveDate = effectiveDate,
            Reason = reason,
            Changes = changes,
            Content = content,
            Status = status,
            CreatedByUserId = createdByUserId,
            CreatedAt = createdAt,
        };

    internal void MarkApplied() => Status = PhaseVersionStatus.Applied;

    /// <summary>@BR-f06b-phien-ban-giao-an-013: sửa bản chờ — nội dung, tóm tắt (so lại bản liền trước), ngày hiệu lực, lý do; ghi thời điểm sửa.</summary>
    internal void Revise(PhaseContent content, IReadOnlyList<string> changes, DateOnly effectiveDate, string reason, DateTimeOffset at)
    {
        Content = content;
        Changes = changes;
        EffectiveDate = effectiveDate;
        Reason = reason;
        UpdatedAt = at;
    }

    /// <summary>@BR-f06b-phien-ban-giao-an-014: huỷ — không bao giờ được áp dụng.</summary>
    internal void Cancel(DateTimeOffset at)
    {
        Status = PhaseVersionStatus.Cancelled;
        UpdatedAt = at;
    }

    /// <summary>@BR-f06b-phien-ban-giao-an-016: phase kết thúc trước ngày hiệu lực.</summary>
    internal void MarkNotApplied() => Status = PhaseVersionStatus.NotApplied;

    /// <summary>@BR-f10-chuyen-phase-022 @ADR-f10-chuyen-phase-008: bản chờ lùi ngày hiệu lực đúng số ngày phase đã dừng.</summary>
    internal void ShiftEffectiveDate(int days) => EffectiveDate = EffectiveDate.AddDays(days);

    /// <summary>00:00 giờ Việt Nam của <paramref name="day"/> — thời điểm mặc định khi lệnh không truyền thời điểm.</summary>
    internal static DateTimeOffset StartOfDay(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7));
}
