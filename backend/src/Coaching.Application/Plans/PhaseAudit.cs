using System.Globalization;
using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: lịch sử đổi trạng thái phase dùng AuditLogs sẵn có — EntityType "Phase",
/// EntityId = Id phase, Details = JSON {"from","to","startDate","endedOn"} (ngày yyyy-MM-dd) + "reason" khi coach ghi lý do kết thúc
/// (@BR-f06a-phat-hanh-vong-doi-023). Actor null = "Hệ thống".
/// </summary>
public static class PhaseAudit
{
    public const string EntityType = "Phase";
    public const string Published = "phase.published";
    public const string Activated = "phase.activated";
    public const string Ended = "phase.ended";
    public const string Unscheduled = "phase.unscheduled";
    public const string ScheduledEdited = "phase.scheduled_edited";
    // @BR-f06b-phien-ban-giao-an-020: lịch sử phiên bản (@ADR-f06b-phien-ban-giao-an-003 áp dụng bản tới hạn do Hệ thống ghi)
    public const string VersionCreated = "phase.version_created";
    public const string VersionApplied = "phase.version_applied";
    public const string VersionUpdated = "phase.version_updated";
    public const string VersionCancelled = "phase.version_cancelled";
    // @ADR-f10-chuyen-phase-005 @BR-f10-chuyen-phase-029 @BR-f10-chuyen-phase-030: tạm dừng / tiếp tục / gia hạn / lùi ngày bắt đầu
    public const string Paused = "phase.paused";
    public const string Resumed = "phase.resumed";
    public const string Extended = "phase.extended";
    public const string Shifted = "phase.shifted";
    public const string SystemActorName = "Hệ thống";

    private const string DateFormat = "yyyy-MM-dd";

    private static readonly Dictionary<string, string> Labels = new()
    {
        [Published] = "Phát hành",
        [Activated] = "Bắt đầu chạy",
        [Ended] = "Kết thúc phase",
        [Unscheduled] = "Thu hồi về nháp",
        [ScheduledEdited] = "Sửa phase đã lên lịch",
        [VersionCreated] = "Tạo phiên bản",
        [VersionApplied] = "Áp dụng phiên bản",
        [VersionUpdated] = "Sửa phiên bản",
        [VersionCancelled] = "Huỷ phiên bản",
        [Paused] = "Tạm dừng phase",
        [Resumed] = "Tiếp tục phase",
        [Extended] = "Gia hạn phase",
        [Shifted] = "Lùi ngày bắt đầu",
    };

    /// <summary>Nhãn tiếng Việt của một action lịch sử phase; action không biết → null.</summary>
    public static string? Label(string action) => Labels.GetValueOrDefault(action);

    /// <summary><paramref name="reason"/> != null → thêm khoá "reason" (chỉ phase.ended — BR-f06a-phat-hanh-vong-doi-023).</summary>
    public static string Details(PhaseTransition transition, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(transition);
        var details = new Dictionary<string, string?>
        {
            ["from"] = transition.From.ToString(),
            ["to"] = transition.To.ToString(),
            ["startDate"] = transition.StartDate.ToString(DateFormat, CultureInfo.InvariantCulture),
            ["endedOn"] = transition.EndedOn?.ToString(DateFormat, CultureInfo.InvariantCulture),
        };
        if (reason is not null)
            details["reason"] = reason;
        return JsonSerializer.Serialize(details);
    }

    /// <summary>null khi không có / không phải JSON object (dòng audit cũ của thực thể khác).</summary>
    public static PhaseAuditDetails? ParseDetails(string? details)
    {
        if (string.IsNullOrWhiteSpace(details))
            return null;
        try
        {
            using var json = JsonDocument.Parse(details);
            var root = json.RootElement;
            return root.ValueKind != JsonValueKind.Object
                ? null
                : new PhaseAuditDetails(Text(root, "from"), Text(root, "to"), Date(root, "startDate"), Date(root, "endedOn"),
                    Text(root, "reason"), Int(root, "number"), Date(root, "effectiveDate"),
                    // @ADR-f10-chuyen-phase-005
                    Int(root, "weeksAdded"), Date(root, "previousEnd"), Date(root, "newEnd"), Int(root, "pausedDays"),
                    Date(root, "previousStart"), Date(root, "newStart"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // @BR-f06a-phat-hanh-vong-doi-034: người thực hiện = coach đang đăng nhập (IAuditLog lấy từ ICurrentUser);
    // @BR-f06a-phat-hanh-vong-doi-023: Task 4 truyền lý do kết thúc (đã trim, null = không ghi)
    public static void Record(IAuditLog audit, string action, Phase phase, PhaseTransition transition, string? reason = null) =>
        audit.Record(action, EntityType, phase.Id.ToString(), Details(transition, reason));

    // @BR-f06a-phat-hanh-vong-doi-034: tự chuyển ghi "Hệ thống"
    public static void RecordSystem(IAuditLog audit, string action, Phase phase, PhaseTransition transition) =>
        audit.RecordSystem(action, EntityType, phase.Id.ToString(), Details(transition));

    // @BR-f06a-phat-hanh-vong-doi-035 (Task 5): sửa phase Đã lên lịch — from = to = Scheduled
    public static void RecordScheduledEdit(IAuditLog audit, Phase phase) =>
        audit.Record(ScheduledEdited, EntityType, phase.Id.ToString(),
            Details(new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Scheduled, phase.StartDate, null)));

    /// <summary>@BR-f06b-phien-ban-giao-an-020: Details của dòng lịch sử phiên bản — {"number","effectiveDate","reason"} (ngày yyyy-MM-dd).</summary>
    public static string VersionDetails(PhaseVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["number"] = version.Number,
            ["effectiveDate"] = version.EffectiveDate.ToString(DateFormat, CultureInfo.InvariantCulture),
            ["reason"] = version.Reason,
        });
    }

    // @BR-f06b-phien-ban-giao-an-020: người thực hiện = coach đang đăng nhập (IAuditLog lấy từ ICurrentUser), thời điểm = IClock
    public static void RecordVersion(IAuditLog audit, string action, Phase phase, PhaseVersion version) =>
        audit.Record(action, EntityType, phase.Id.ToString(), VersionDetails(version));

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-020: áp dụng bản tới hạn do worker / đọc / cổng lệnh ghi "Hệ thống"
    public static void RecordVersionSystem(IAuditLog audit, string action, Phase phase, PhaseVersion version) =>
        audit.RecordSystem(action, EntityType, phase.Id.ToString(), VersionDetails(version));

    /// <summary>
    /// @ADR-f10-chuyen-phase-005: Details của dòng F10 — chỉ ghi khoá có giá trị: from/to (tên PhaseStatus), startDate, reason, weeksAdded, previousEnd,
    /// newEnd, pausedDays, previousStart, newStart (ngày yyyy-MM-dd).
    /// </summary>
    public static string ChangeDetails(PhaseChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var details = new Dictionary<string, object?>();
        void Put(string key, object? value)
        {
            if (value is not null)
                details[key] = value;
        }

        Put("from", change.From?.ToString());
        Put("to", change.To?.ToString());
        Put("startDate", Format(change.StartDate));
        Put("reason", change.Reason);
        Put("weeksAdded", change.WeeksAdded);
        Put("previousEnd", Format(change.PreviousEnd));
        Put("newEnd", Format(change.NewEnd));
        Put("pausedDays", change.PausedDays);
        Put("previousStart", Format(change.PreviousStart));
        Put("newStart", Format(change.NewStart));
        return JsonSerializer.Serialize(details);
    }

    // @BR-f10-chuyen-phase-029 @BR-f10-chuyen-phase-030: người thực hiện = coach đang đăng nhập (IAuditLog lấy từ ICurrentUser), thời điểm = IClock
    public static void RecordChange(IAuditLog audit, string action, Guid phaseId, PhaseChange change) =>
        audit.Record(action, EntityType, phaseId.ToString(), ChangeDetails(change));

    private static string? Format(DateOnly? day) => day?.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static int? Int(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : (int?)null;

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateOnly? Date(JsonElement root, string name) =>
        Text(root, name) is { } text
        && DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}

/// <summary>
/// Details của một dòng lịch sử phase; From/To là tên <see cref="PhaseStatus"/>; Reason ở phase.ended (khi coach ghi) và dòng phiên bản;
/// Number/EffectiveDate chỉ ở dòng phiên bản (@BR-f06b-phien-ban-giao-an-020).
/// </summary>
public sealed record PhaseAuditDetails(string? From, string? To, DateOnly? StartDate, DateOnly? EndedOn, string? Reason = null,
    int? Number = null, DateOnly? EffectiveDate = null, int? WeeksAdded = null, DateOnly? PreviousEnd = null, DateOnly? NewEnd = null,
    int? PausedDays = null, DateOnly? PreviousStart = null, DateOnly? NewStart = null);

/// <summary>@ADR-f10-chuyen-phase-005: nội dung một dòng lịch sử F10 (mọi trường tuỳ chọn — chỉ trường có giá trị vào Details).</summary>
public sealed record PhaseChange(PhaseStatus? From = null, PhaseStatus? To = null, DateOnly? StartDate = null, string? Reason = null,
    int? WeeksAdded = null, DateOnly? PreviousEnd = null, DateOnly? NewEnd = null, int? PausedDays = null, DateOnly? PreviousStart = null,
    DateOnly? NewStart = null);
