using Coaching.Application.Abstractions;
using Coaching.Domain.Coaches;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>@ADR-f06b-phien-ban-giao-an-004: trạng thái phiên bản trên API ("superseded" = Applied nhưng không còn là bản đang áp dụng).</summary>
public static class PhaseVersionStatuses
{
    public const string Pending = "pending";
    public const string Applied = "applied";
    public const string Superseded = "superseded";
    public const string Cancelled = "cancelled";
    public const string NotApplied = "notApplied";
}

/// <summary>
/// @BR-f06b-phien-ban-giao-an-019 @BR-f06b-phien-ban-giao-an-021: một dòng danh sách phiên bản. <see cref="CreatedBy"/> = tên hiển thị coach, hoặc
/// "Hệ thống" (Bản 1 khi tự chạy); <see cref="CreatedAt"/> theo giờ Việt Nam (+07:00). Không có email.
/// </summary>
public sealed record PhaseVersionDto(
    Guid Id,
    int Number,
    DateOnly EffectiveDate,
    string Reason,
    IReadOnlyList<string> Changes,
    string Status,
    string CreatedBy,
    DateTimeOffset CreatedAt)
{
    /// <summary>Mới → cũ.</summary>
    public static IReadOnlyList<PhaseVersionDto> ListFrom(Phase phase, Func<Guid?, string> actorName,
        Func<DateTimeOffset, DateTimeOffset> toVietnam)
    {
        var current = phase.CurrentVersion;
        return phase.Versions.OrderByDescending(v => v.Number).Select(v => From(v, current, actorName, toVietnam)).ToList();
    }

    public static PhaseVersionDto From(PhaseVersion v, PhaseVersion? current, Func<Guid?, string> actorName,
        Func<DateTimeOffset, DateTimeOffset> toVietnam) =>
        new(v.Id, v.Number, v.EffectiveDate, v.Reason, v.Changes, StatusOf(v, current), actorName(v.CreatedByUserId), toVietnam(v.CreatedAt));

    private static string StatusOf(PhaseVersion v, PhaseVersion? current) => v.Status switch
    {
        PhaseVersionStatus.Pending => PhaseVersionStatuses.Pending,
        PhaseVersionStatus.Cancelled => PhaseVersionStatuses.Cancelled,
        PhaseVersionStatus.NotApplied => PhaseVersionStatuses.NotApplied,
        _ => current is not null && current.Id == v.Id ? PhaseVersionStatuses.Applied : PhaseVersionStatuses.Superseded,
    };
}

/// <summary>GET …/versions/{versionId}: meta + nội dung bản chụp dựng thành PhaseDetailDto (editor nạp bản chờ).</summary>
public sealed record PhaseVersionDetailDto(PhaseVersionDto Version, PhaseDetailDto Phase);

/// <summary>@BR-f06b-phien-ban-giao-an-017 @BR-f06b-phien-ban-giao-an-023: nội dung phase tại một ngày; Phase null = ngày không có bản áp dụng.</summary>
public sealed record PhaseContentOnDto(DateOnly Date, int? VersionNumber, PhaseDetailDto? Phase);

internal static class PhaseVersionViews
{
    /// <summary>@ADR-f06b-phien-ban-giao-an-001: PhaseDetailDto của bản chụp — dựng trên bản làm việc, giữ trạng thái / ngày kết thúc thật của phase.</summary>
    public static PhaseDetailDto FromContent(Phase phase, PhaseContent content, IClock clock) =>
        PhaseDetailDto.From(phase.CreateWorkingCopy(content), clock) with { Status = phase.Status.ToString(), EndedOn = phase.EndedOn };
}

internal static class PhaseVersionActors
{
    /// <summary>Người tạo có UserId nhưng không còn tra được coach.</summary>
    public const string UnknownActorName = "Không rõ";

    /// <summary>Tên người tạo phiên bản: coach đang đăng nhập, coach khác (tra theo UserId), null → "Hệ thống", không tra được → "Không rõ".</summary>
    public static async Task<Func<Guid?, string>> ResolveAsync(Phase phase, Coach current, ICoachRepository coaches, CancellationToken ct)
    {
        var names = new Dictionary<Guid, string> { [current.UserId] = current.DisplayName };
        foreach (var userId in phase.Versions.Select(v => v.CreatedByUserId).OfType<Guid>().Distinct())
        {
            if (!names.ContainsKey(userId) && await coaches.GetByUserIdAsync(userId, ct) is { } other)
                names[userId] = other.DisplayName;
        }
        return userId => userId is { } id ? names.GetValueOrDefault(id, UnknownActorName) : PhaseAudit.SystemActorName;
    }
}
