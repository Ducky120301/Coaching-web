using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>Một buổi học viên thấy: ngày tập (sau khi dời), ngày gốc và nội dung buổi (bài, liều, ghi chú) theo phiên bản của ngày gốc.</summary>
public sealed record StudentSession(DateOnly Date, DateOnly Origin, SessionContent Content);

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-001: lịch của học viên cho một phase có nội dung (Đang chạy, Tạm dừng, Đã kết thúc) — dựng trên
/// <see cref="PlannedSchedule"/> (nguồn duy nhất của "ngày nào có buổi", đã áp dời buổi và ngày dừng), thêm nội dung buổi theo ngày gốc và các ngày từ
/// ngày tạm dừng của phase đang Tạm dừng. Trang Hôm nay, lịch tuần và kiểm dời buổi dùng chung lớp này. Mọi phép tính dùng cùng <see cref="Today"/>.
/// </summary>
public sealed class StudentSchedule
{
    private readonly PlannedSchedule _planned;

    private StudentSchedule(Phase phase, PlannedSchedule planned, DateOnly today)
    {
        Phase = phase;
        _planned = planned;
        Today = today;
        Timeline = phase.TimelineOn(today);
    }

    public Phase Phase { get; }

    public DateOnly Today { get; }

    /// <summary>Lịch phase tính tới hôm nay (khoảng dừng đang mở tính tới hôm qua — ADR-f10-chuyen-phase-002).</summary>
    public PhaseTimeline Timeline { get; }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-008 @BR-f11-hom-nay-lich-dinh-duong-009: ngày cuối có buổi — phase Đã kết thúc: ngày kết thúc thực tế; Đang chạy đã
    /// quá ngày kết thúc dự kiến: hôm nay; còn lại: ngày kết thúc dự kiến (PlannedSchedule.LastDayOf).
    /// </summary>
    public DateOnly LastDay => _planned.LastDay;

    public static StudentSchedule Of(Phase phase, IEnumerable<SessionMove> moves, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(moves);
        if (phase.Status is not (PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended))
            throw new InvalidOperationException("Chỉ phase Đang chạy, Tạm dừng hoặc Đã kết thúc có lịch cho học viên.");
        return new StudentSchedule(phase, PlannedSchedule.Of(phase, moves, today), today);
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-007: ngày phase đang hoặc đã tạm dừng — ngày trong khoảng dừng đã qua, và với phase đang Tạm dừng mọi ngày từ ngày tạm
    /// dừng trở đi (lịch sau đó chưa biết cho tới khi coach tiếp tục).
    /// </summary>
    public bool IsPausedOn(DateOnly day) =>
        _planned.IsPausedOn(day) || (Phase.Status == PhaseStatus.Paused && Phase.PausedSince is { } since && day >= since);

    public IReadOnlyList<StudentSession> SessionsOn(DateOnly day) => Sessions(day, day);

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-006 @BR-f11-hom-nay-lich-dinh-duong-007 @BR-f11-hom-nay-lich-dinh-duong-008
    /// @BR-f11-hom-nay-lich-dinh-duong-009: buổi có ngày trong [<paramref name="from"/>, <paramref name="to"/>] ∩ [ngày bắt đầu, <see cref="LastDay"/>], trừ
    /// ngày tạm dừng; nội dung buổi theo phiên bản của ngày gốc.
    /// </summary>
    public IReadOnlyList<StudentSession> Sessions(DateOnly from, DateOnly to) =>
        _planned.Placements(from, to)
            .Where(p => !IsPausedOn(p.Date))
            .Select(p => ContentOf(p.Origin) is { } content ? new StudentSession(p.Date, p.Origin, content) : null)
            .OfType<StudentSession>()
            .ToList();

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-008: buổi dự kiến của một ngày — như <see cref="SessionsOn"/>, thêm các ngày sau <see cref="LastDay"/> của phase
    /// Đang chạy / Tạm dừng (coach chưa kết thúc nên lịch tuần vẫn tiếp diễn). Dải 7 ngày của trang Hôm nay, buổi kế tiếp và lịch tuần (tuần quá hạn —
    /// @BR-f14-chinh-hanh-vi-nho-006) dùng hàm này; kiểm dời buổi vẫn dừng ở <see cref="LastDay"/> (không dời được tới sau ngày kết thúc dự kiến —
    /// BR-f11-hom-nay-lich-dinh-duong-015).
    /// </summary>
    public IReadOnlyList<StudentSession> ExpectedSessionsOn(DateOnly day) => ExpectedSessions(day, day);

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-010: buổi dự kiến gần nhất sau hôm nay trong phase (đã tính dời buổi); null = không còn buổi.</summary>
    public StudentSession? Next()
    {
        // @BR-f11-hom-nay-lich-dinh-duong-008: phase sống quá hạn (LastDay = hôm nay) vẫn có buổi theo lịch tuần sau hôm nay — tìm ít nhất 7 ngày tới
        var to = Phase.Status.IsLive() && LastDay < Today.AddDays(7) ? Today.AddDays(7) : LastDay;
        return Today >= to ? null : ExpectedSessions(Today.AddDays(1), to).FirstOrDefault();
    }

    /// <summary>Tuần 1…số tuần chứa <paramref name="day"/>; ngày dừng, trước ngày bắt đầu hoặc sau tuần cuối (quá hạn) → null.</summary>
    public int? WeekOf(DateOnly day) => Timeline.WeekOf(day) is { } week && week <= Timeline.Weeks ? week : null;

    /// <summary>
    /// @BR-f14-chinh-hanh-vi-nho-004 @ADR-f14-chinh-hanh-vi-nho-003: số tuần lịch học viên xem được — max(số tuần dự kiến, tuần chứa ngày mốc). Mốc: Đang chạy
    /// → ngày muộn hơn giữa hôm nay và buổi kế tiếp; Tạm dừng → ngày liền trước ngày tạm dừng; Đã kết thúc → ngày kết thúc thực tế.
    /// </summary>
    public int VisibleWeeks
    {
        get
        {
            DateOnly? anchor = Phase.Status switch
            {
                PhaseStatus.Running => Next() is { } next && next.Date > Today ? next.Date : Today,
                PhaseStatus.Paused => Phase.PausedSince is { } since && since > Phase.StartDate ? since.AddDays(-1) : null,
                PhaseStatus.Ended => Phase.EndedOn,
                _ => null,
            };
            var week = anchor is { } day ? Timeline.WeekOf(day) : null;
            return Math.Max(Timeline.Weeks, week ?? 0);
        }
    }

    public PhaseWeek Week(int number) => Timeline.WeekRange(number);

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-005: chỉ tiêu, thực đơn, thực phẩm bổ sung của một ngày.</summary>
    public PhaseContent ContentOn(DateOnly day) => Phase.ContentOn(day);

    // @BR-f11-hom-nay-lich-dinh-duong-008: Sessions trong phạm vi LastDay + phép chiếu lịch tuần cho các ngày sau LastDay của phase sống (không trùng với
    // Sessions vì Placements đã chặn ở LastDay; không có dời buổi ở đó — đích dời không được sau ngày kết thúc dự kiến, nguồn dời là buổi ≤ hôm nay)
    private IReadOnlyList<StudentSession> ExpectedSessions(DateOnly from, DateOnly to)
    {
        var sessions = Sessions(from, to).ToList();
        if (!Phase.Status.IsLive())
            return sessions;
        var after = LastDay.AddDays(1);
        for (var day = from > after ? from : after; day <= to; day = day.AddDays(1))
        {
            if (!IsPausedOn(day) && ContentOf(day) is { } content)
                sessions.Add(new StudentSession(day, day, content));
        }
        return sessions;
    }

    // @BR-f11-hom-nay-lich-dinh-duong-006: buổi = buổi xếp vào thứ của ngày "theo lịch gốc" của ngày gốc, trong phiên bản có hiệu lực ở ngày gốc
    private SessionContent? ContentOf(DateOnly origin) =>
        Phase.ContentOn(origin).SessionAt(PhaseSession.WeekdayOf(Timeline.ScheduleDateOf(origin) ?? origin));
}
