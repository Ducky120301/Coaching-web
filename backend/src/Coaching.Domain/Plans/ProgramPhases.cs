namespace Coaching.Domain.Plans;

/// <summary>@ADR-f13-tien-do-hoc-vien-002: trạng thái phase phía học viên (không có Nháp — BR-f13-tien-do-hoc-vien-002).</summary>
public enum PhaseStage
{
    Ended,
    Running,
    Paused,
    Scheduled,
}

/// <summary>
/// Một phase trong danh sách của học viên. <see cref="End"/>: Ended = ngày kết thúc thực tế, Running/Paused = ngày kết thúc dự kiến (đã lùi theo tạm
/// dừng), Scheduled = null. <see cref="Week"/> chỉ có khi Running chưa quá hạn; <see cref="OverdueDays"/> khi Running đã qua ngày kết thúc dự kiến;
/// <see cref="WaitsForNumber"/> = số của phase đang chạy / tạm dừng mà phase Đã lên lịch (đã tới hẹn) đang chờ.
/// </summary>
public sealed record ProgramPhase(int Number, Phase Phase, PhaseStage Stage, DateOnly Start, DateOnly? End, int? Week, int? OverdueDays,
    DateOnly? PausedSince, int? WaitsForNumber, bool IsCurrent);

/// <summary>
/// @ADR-f13-tien-do-hoc-vien-002: chương trình của học viên trên trang Tiến độ — ngày bắt đầu + danh sách phase có số thứ tự. Danh sách vào là mọi phase
/// KHÔNG Nháp của chính học viên (StudentPlanReader đã lọc — @BR-f13-tien-do-hoc-vien-002).
/// </summary>
public sealed record ProgramPhases(DateOnly? ProgramStart, IReadOnlyList<ProgramPhase> Items)
{
    public static ProgramPhases Of(IReadOnlyList<Phase> visible, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(visible);
        // @BR-f13-tien-do-hoc-vien-002: phase Nháp không bao giờ vào danh sách của học viên
        if (visible.Any(p => !StudentPhases.IsVisible(p)))
            throw new ArgumentException("Danh sách phase của học viên không được có phase Nháp.", nameof(visible));

        // @BR-f13-tien-do-hoc-vien-002 @BR-f13-tien-do-hoc-vien-003: theo ngày bắt đầu (rồi tên, Id — cùng thứ tự ListByStudentAsync); số = vị trí
        var ordered = visible.OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal).ThenBy(p => p.Id).ToList();
        var numbers = ordered.Select((p, i) => (p.Id, Number: i + 1)).ToDictionary(x => x.Id, x => x.Number);
        var live = ordered.FirstOrDefault(p => p.Status.IsLive());
        var items = ordered.Select(p => Item(p, numbers[p.Id], live, numbers, today)).ToList();

        // @BR-f13-tien-do-hoc-vien-001: ngày bắt đầu sớm nhất của phase Đang chạy / Tạm dừng / Đã kết thúc
        var start = ordered.Where(StudentPhases.HasContent).Select(p => (DateOnly?)p.StartDate).Min();
        return new ProgramPhases(start, items);
    }

    private static ProgramPhase Item(Phase p, int number, Phase? live, IReadOnlyDictionary<Guid, int> numbers, DateOnly today)
    {
        switch (p.Status)
        {
            case PhaseStatus.Ended:
                // @BR-f13-tien-do-hoc-vien-004: tới ngày kết thúc thực tế
                return new ProgramPhase(number, p, PhaseStage.Ended, p.StartDate, p.EndedOn, null, null, null, null, false);
            case PhaseStatus.Running:
            {
                var timeline = p.TimelineOn(today);
                // @BR-f13-tien-do-hoc-vien-006: qua ngày kết thúc dự kiến → số ngày quá hạn thay tuần hiện tại
                if (today > timeline.EndDate)
                    return new ProgramPhase(number, p, PhaseStage.Running, p.StartDate, timeline.EndDate, null,
                        today.DayNumber - timeline.EndDate.DayNumber, null, null, true);
                // @BR-f13-tien-do-hoc-vien-005: tuần hiện tại theo mốc tuần đã lùi theo tạm dừng
                return new ProgramPhase(number, p, PhaseStage.Running, p.StartDate, timeline.EndDate, timeline.WeekOf(today), null, null, null, true);
            }
            case PhaseStatus.Paused:
                // @BR-f13-tien-do-hoc-vien-007: ngày bắt đầu tạm dừng
                return new ProgramPhase(number, p, PhaseStage.Paused, p.StartDate, p.TimelineOn(today).EndDate, null, null, p.PausedSince, null, true);
            case PhaseStatus.Scheduled:
            {
                // @BR-f13-tien-do-hoc-vien-008: đã tới hẹn mà còn phase sống → bắt đầu khi phase đó kết thúc
                int? waits = live is not null && StudentPhases.WaitsForCurrent(p, live, today) ? numbers[live.Id] : null;
                return new ProgramPhase(number, p, PhaseStage.Scheduled, p.StartDate, null, null, null, null, waits, false);
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(p), p.Status, "Phase Nháp không có trong danh sách của học viên.");
        }
    }
}
