using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @ADR-f12-nhat-ky-checkin-004 @ADR-f12-nhat-ky-checkin-008: GET /api/client/me/session-logs/{date} — nhật ký của học viên (token) ở một ngày; chưa có
/// thì xem trước buổi dự kiến. NFR-f12-nhat-ky-checkin-001: nhật ký tìm theo (StudentId từ token, ngày).
/// </summary>
public sealed class GetMySessionLogHandler(StudentPlanReader reader, ISessionLogRepository logs)
{
    private sealed record Row(int Slot, Guid ExerciseId, string Name, string? VideoUrl, int PlannedSets, string PlannedReps, string PlannedRir,
        int RestSeconds, string? CoachNote, string? Rir, string? Note, IReadOnlyList<SetLog> Sets, decimal Volume);

    public async Task<Result<MySessionLogDto>> HandleAsync(DateOnly date, CancellationToken ct = default)
    {
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var student = context.Student;

        var log = await logs.GetAsync(student.Id, date, ct);
        var day = await reader.LoadDayAsync(context, date, log?.PhaseId, ct);
        if (day is null || (log is null && day.Session is null))
            return MyTrackingErrors.NoSession;

        var schedule = day.Phase.Schedule;
        var blocked = Blocked(() =>
        {
            if (log is null)
                TrainingLogPolicy.CheckStart(schedule, date, student.CoachingStatus);
            else
                TrainingLogPolicy.CheckEdit(log, student.CoachingStatus);
        });

        List<Row> rows;
        if (log is { HasSnapshot: true })
            rows = log.Exercises.Select(e => new Row(e.Slot, e.ExerciseId, e.ExerciseName, e.VideoUrl, e.PlannedSets, e.PlannedReps, e.PlannedRir,
                e.RestSeconds, e.CoachNote, ActualRirText.Format(e.ActualRir), e.Note, log.SetsOf(e), SessionLogHistory.Volume(log, e))).ToList();
        else if (log is not null)
            rows = Legacy(log);
        else
            rows = day.Session!.Content.Exercises.Select((e, i) => new Row(i + 1, e.ExerciseId, e.Snapshot.Name, e.Snapshot.VideoUrl, e.Dose.Sets,
                e.Dose.Reps, e.Dose.Rir, e.Dose.RestSeconds, e.Note, null, null, [], 0m)).ToList();

        // @BR-f12-nhat-ky-checkin-025: lần trước — một truy vấn cho mọi bài của buổi
        var past = await logs.ListPastSetsAsync(student.Id, date, rows.Select(e => e.ExerciseId).Distinct().ToList(), ct);
        var items = rows.Select(e => new MyLogExerciseDto(e.Slot, e.ExerciseId, e.Name, e.VideoUrl, e.PlannedSets, e.PlannedReps,
                e.PlannedRir, e.RestSeconds, e.CoachNote, e.Rir, e.Note,
                e.Sets.Select((s, i) => new MyLogSetDto(s.SetNumber ?? i + 1, s.Kg, s.Reps ?? 0)).ToList(), e.Volume,
                SessionLogHistory.Previous(e.ExerciseId, date, past) is { } p
                    ? new MyPreviousDto(p.Date, p.Sets.Select(s => new MyPreviousSetDto(s.Kg, s.Reps)).ToList())
                    : null))
            .ToList();

        var progress = log is null ? new MyLogProgressDto(0, items.Count) : new MyLogProgressDto(log.Progress.Logged, log.Progress.Total);
        var phase = day.Phase.Phase;
        return new MySessionLogDto(date, log?.OriginDate ?? day.Session?.Origin ?? date, phase.Id, phase.Name, schedule.WeekOf(date),
            log?.SessionName ?? day.Session!.Content.Name, log?.Status.ToString() ?? "NotStarted", progress, log?.UpdatedAt, blocked is null, blocked,
            items);
    }

    private static string? Blocked(Action check)
    {
        try
        {
            check();
            return null;
        }
        catch (DomainException e)
        {
            return e.Code;
        }
    }

    // nhật ký F08 cũ: bài dựng từ set theo ExerciseId, không có chỉ tiêu; set không có số → số thứ tự trong bài (1, 2, …)
    private static List<Row> Legacy(SessionLog log) =>
        log.Sets.GroupBy(s => s.ExerciseId)
            .Select((g, i) => new Row(i + 1, g.Key, g.First().ExerciseName, null, 0, "", "", 0, null, null, null, g.ToList(), ProgressMath.Volume(g)))
            .ToList();
}
