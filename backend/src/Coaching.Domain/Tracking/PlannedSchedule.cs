using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>Một buổi của lịch tuần mẫu: thứ (0 = Thứ Hai … 6 = Chủ nhật) và tên buổi.</summary>
public sealed record WeeklySession(int Weekday, string Name);

/// <summary>Nội dung giáo án cần để lập lịch một ngày: lịch tuần mẫu (buổi đã xếp thứ), chỉ số check-in theo dõi, chỉ tiêu.</summary>
public sealed record PlanContent(IReadOnlyList<WeeklySession> Sessions, CheckInMetric Metrics, ActivityTargets Targets)
{
    /// <summary>Nội dung bản chụp của một phiên bản (F06b).</summary>
    public static PlanContent Of(PhaseContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new PlanContent(
            content.Sessions.Where(s => s.Weekday is not null).Select(s => new WeeklySession(s.Weekday!.Value, s.Name)).ToList(),
            content.CheckInMetrics, content.Targets);
    }

    /// <summary>Nội dung đang áp dụng (bảng nội dung của phase — ADR-f06b-phien-ban-giao-an-002).</summary>
    public static PlanContent Of(Phase phase)
    {
        ArgumentNullException.ThrowIfNull(phase);
        return new PlanContent(
            phase.Sessions.Where(s => s.Weekday is not null).Select(s => new WeeklySession(s.Weekday!.Value, s.Name)).ToList(),
            phase.CheckInMetrics, phase.Targets);
    }
}

/// <summary>Một buổi dự kiến: ngày (đã áp dời buổi) và tên buổi.</summary>
public sealed record PlannedSession(DateOnly Date, string Name);

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-001: một buổi dự kiến kèm ngày gốc — <see cref="Origin"/> = ngày theo lịch trước khi dời (= <see cref="Date"/> khi
/// không dời). Lịch học viên lấy nội dung buổi theo ngày gốc (@BR-f11-hom-nay-lich-dinh-duong-006).
/// </summary>
public sealed record SessionPlacement(DateOnly Date, DateOnly Origin, string Name);

/// <summary>
/// @ADR-f08-dashboard-tien-do-003 NFR-f08-dashboard-tien-do-004: NGUỒN DUY NHẤT của "ngày nào có buổi dự kiến" và "chỉ số hằng ngày nào được theo dõi"
/// của một phase — dashboard (thiếu log/check-in) và tiến độ (buổi dự kiến, chỉ tiêu) đều dùng lớp này. Nội dung mỗi ngày theo phiên bản có hiệu lực
/// ngày đó (Phase.VersionOn — nguồn duy nhất của F06b); buổi dời (SessionMove) vẫn là một buổi, xét theo ngày mới (@ADR-f08-dashboard-tien-do-002).
/// </summary>
public sealed class PlannedSchedule
{
    private readonly Func<DateOnly, PlanContent> _contentOn;
    private readonly IReadOnlyList<SessionMove> _moves;
    private readonly PhaseTimeline? _timeline;

    private PlannedSchedule(DateOnly start, DateOnly lastDay, Func<DateOnly, PlanContent> contentOn, IEnumerable<SessionMove> moves,
        PhaseTimeline? timeline)
    {
        Start = start;
        LastDay = lastDay;
        _contentOn = contentOn;
        _moves = moves.ToList();
        _timeline = timeline; // @ADR-f10-chuyen-phase-002: null = không có ngày dừng (ngày tập = ngày lịch)
    }

    public DateOnly Start { get; }

    /// <summary>Ngày cuối thuộc phase (xem <see cref="LastDayOf"/>).</summary>
    public DateOnly LastDay { get; }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-029: phase Đang chạy giữ các ngày quá hạn tới hôm nay (coach chưa kết thúc); phase Đã kết thúc dừng ở ngày kết thúc
    /// thực tế; phase chưa chạy = ngày kết thúc dự kiến. Giữ cho test F08 — code nghiệp vụ gọi overload nhận <see cref="PhaseTimeline"/>.
    /// </summary>
    public static DateOnly LastDayOf(PhaseStatus status, DateOnly start, int weeks, DateOnly? endedOn, DateOnly today) =>
        LastDayOf(status, PhaseTimeline.Of(start, weeks), endedOn, today);

    /// <summary>@ADR-f10-chuyen-phase-002: như trên, ngày kết thúc dự kiến lấy từ <paramref name="timeline"/>.</summary>
    public static DateOnly LastDayOf(PhaseStatus status, PhaseTimeline timeline, DateOnly? endedOn, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        var planned = timeline.EndDate;
        return status switch
        {
            PhaseStatus.Ended => endedOn ?? planned,
            // @BR-f10-chuyen-phase-023: phase Tạm dừng giữ các ngày tới hôm nay như phase Đang chạy (ngày dừng bị loại ở SessionOn)
            PhaseStatus.Running or PhaseStatus.Paused => today > planned ? today : planned,
            _ => planned,
        };
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-019: lịch theo phiên bản có hiệu lực từng ngày; phase chưa có phiên bản → nội dung hiện tại. @ADR-f10-chuyen-phase-002: ngày
    /// dừng (khoảng đang mở tính tới hôm qua) không có buổi, buổi theo thứ của ngày "theo lịch gốc".
    /// </summary>
    public static PlannedSchedule Of(Phase phase, IEnumerable<SessionMove> moves, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(moves);
        var current = PlanContent.Of(phase);
        var timeline = phase.TimelineOn(today);
        return new PlannedSchedule(phase.StartDate, LastDayOf(phase.Status, timeline, phase.EndedOn, today),
            day => phase.VersionOn(day) is { } version ? PlanContent.Of(version.Content) : current,
            moves.Where(m => m.PhaseId == phase.Id), timeline);
    }

    /// <summary>
    /// @ADR-f08-dashboard-tien-do-004: một nội dung cho mọi ngày — dashboard dùng khi không có phiên bản nào hiệu lực trong (hôm kia, hôm nay] (bảng nội
    /// dung = nội dung của mọi ngày được xét). @ADR-f10-chuyen-phase-002: <paramref name="timeline"/> có khoảng dừng của phase (null = không có).
    /// </summary>
    public static PlannedSchedule Fixed(Guid phaseId, DateOnly start, DateOnly lastDay, PlanContent content, IEnumerable<SessionMove> moves,
        PhaseTimeline? timeline = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(moves);
        return new PlannedSchedule(start, lastDay, _ => content, moves.Where(m => m.PhaseId == phaseId), timeline);
    }

    /// <summary>@BR-f10-chuyen-phase-023: ngày phase đang / đã tạm dừng — không có buổi dự kiến, không theo dõi chỉ số.</summary>
    public bool IsPausedOn(DateOnly day) => _timeline?.IsPausedOn(day) ?? false;

    public bool Contains(DateOnly day) => day >= Start && day <= LastDay;

    public PlanContent ContentOn(DateOnly day) => _contentOn(day);

    /// <summary>@BR-f08-dashboard-tien-do-006: chỉ số hằng ngày (trừ vòng eo — hằng tuần) theo dõi vào ngày đó; ngày ngoài phase hoặc ngày dừng → None.</summary>
    public CheckInMetric DailyMetricsOn(DateOnly day) =>
        Contains(day) && !IsPausedOn(day)
            ? CheckInMetrics.Order
                .Where(m => ContentOn(day).Metrics.HasFlag(m) && CheckInMetrics.FrequencyOf(m) == CheckInFrequency.Daily)
                .Aggregate(CheckInMetric.None, (all, m) => all | m)
            : CheckInMetric.None;

    /// <summary>
    /// @BR-f08-dashboard-tien-do-007 @BR-f08-dashboard-tien-do-019: buổi dự kiến có ngày (sau khi dời) trong [<paramref name="from"/>, <paramref name="to"/>] ∩
    /// phase. Mỗi buổi đúng một lần: ngày gốc đã dời đi không còn buổi; buổi dời tới được tính ở ngày mới.
    /// </summary>
    public IReadOnlyList<PlannedSession> Sessions(DateOnly from, DateOnly to) =>
        Placements(from, to).Select(p => new PlannedSession(p.Date, p.Name)).ToList();

    /// <summary>
    /// @ADR-f11-hom-nay-lich-dinh-duong-001: như <see cref="Sessions"/>, kèm ngày gốc của từng buổi — buổi theo lịch có Origin = Date, buổi dời có Origin =
    /// ngày gốc (tên buổi theo phiên bản của ngày gốc như F08).
    /// </summary>
    public IReadOnlyList<SessionPlacement> Placements(DateOnly from, DateOnly to)
    {
        var lo = from > Start ? from : Start;
        var hi = to < LastDay ? to : LastDay;
        var movedFrom = _moves.Select(m => m.FromDate).ToHashSet();
        var result = new List<SessionPlacement>();
        for (var day = lo; day <= hi; day = day.AddDays(1))
        {
            if (!movedFrom.Contains(day) && SessionOn(day) is { } name)
                result.Add(new SessionPlacement(day, day, name));
        }
        foreach (var move in _moves)
        {
            if (move.ToDate >= lo && move.ToDate <= hi && !IsPausedOn(move.ToDate) && Contains(move.FromDate) && SessionOn(move.FromDate) is { } name)
                result.Add(new SessionPlacement(move.ToDate, move.FromDate, name));
        }
        return result.OrderBy(p => p.Date).ToList();
    }

    // @BR-f10-chuyen-phase-021 @BR-f10-chuyen-phase-023: ngày dừng không có buổi; buổi theo thứ của ngày "theo lịch gốc" (lùi theo số ngày đã dừng)
    private string? SessionOn(DateOnly day)
    {
        if (IsPausedOn(day))
            return null;
        var weekday = PhaseSession.WeekdayOf(_timeline?.ScheduleDateOf(day) ?? day);
        return ContentOn(day).Sessions.FirstOrDefault(s => s.Weekday == weekday)?.Name;
    }
}
