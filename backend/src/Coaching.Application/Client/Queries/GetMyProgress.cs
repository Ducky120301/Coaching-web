using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @ADR-f13-tien-do-hoc-vien-001: trang Tiến độ của học viên đang đăng nhập — một lần nạp StudentPlanReader (học viên theo token, bỏ phase Nháp,
/// NFR-f13-tien-do-hoc-vien-001), rồi chương trình + xu hướng + mốc.
/// </summary>
public sealed class GetMyProgressHandler(StudentPlanReader reader, IPhaseRepository phases, ITrackingRepository tracking, IClock clock)
{
    public async Task<Result<MyProgressDto>> HandleAsync(CancellationToken ct = default)
    {
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var today = context.Today; // NFR-f13-tien-do-hoc-vien-005: một "hôm nay" giờ VN cho cả request

        var program = ProgramPhases.Of(context.Phases, today);
        var withContent = program.Items.Where(i => i.Stage != PhaseStage.Scheduled).ToList();

        // NFR-f13-tien-do-hoc-vien-003: trung bình tuần qua đúng PhaseProgressLoader của F08; NFR-f13-tien-do-hoc-vien-004: dừng khi đủ 6 tuần —
        // chọn phase theo số tuần (tính từ dòng phase đã có, không cần nội dung), rồi nạp gộp nội dung + dữ liệu theo dõi của các phase được chọn
        var chosen = new List<ProgramPhase>();
        var weeks = 0;
        foreach (var item in withContent.OrderByDescending(i => i.Start).ThenByDescending(i => i.Number))
        {
            if (weeks >= WeeklyTrend.MaxWeeks)
                break;
            chosen.Add(item);
            weeks += PhaseProgressLoader.WeekCount(item.Phase, today);
        }
        var contents = (await phases.ListForProgressAsync(chosen.Select(i => i.Phase.Id).ToList(), context.Student.CoachId, ct)).ToDictionary(p => p.Id);
        var present = chosen.Where(i => contents.ContainsKey(i.Phase.Id)).ToList();
        var computed = await PhaseProgressLoader.LoadManyAsync(tracking, present.Select(i => contents[i.Phase.Id]).ToList(), today, ct);
        var progress = present.Zip(computed, (item, phaseProgress) => (PhaseNumber: item.Number, Progress: phaseProgress)).ToList();
        var trend = WeeklyTrend.Of(progress);

        // NFR-f13-tien-do-hoc-vien-004: meta phiên bản một truy vấn, không Content
        IReadOnlyList<PhaseVersionInfo> versions = withContent.Count == 0
            ? []
            : await phases.ListVersionInfosAsync(withContent.Select(i => i.Phase.Id).ToList(), ct);
        var milestones = PlanMilestones.Of(program, versions);

        return new MyProgressDto(today, program.ProgramStart,
            program.Items.Select(i => new MyProgressPhaseDto(i.Number, i.Phase.Name, i.Stage.ToString(), i.Start, i.End, i.Phase.Weeks, i.Week,
                i.OverdueDays, i.PausedSince, i.WaitsForNumber, i.IsCurrent)).ToList(),
            new MyTrendDto(trend.Weeks.Select(w => new MyTrendWeekDto(w.PhaseNumber, w.Week, w.Weight, w.Steps, w.Sleep)).ToList(),
                new MyTrendRemarksDto(trend.Remark(TrackedMetric.Weight), trend.Remark(TrackedMetric.Steps), trend.Remark(TrackedMetric.Sleep))),
            // @ADR-f13-tien-do-hoc-vien-005: chỉ ngày tạo (giờ VN), không người tạo, không số bản
            milestones.Select(m => new MyMilestoneDto(m.EffectiveDate, m.Kind.ToString(), m.Lines,
                m.CreatedAt is { } at ? DateOnly.FromDateTime(clock.ToVietnamTime(at).DateTime) : null)).ToList());
    }
}
