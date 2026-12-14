using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// GET /api/client/me/check-ins/{date}: check-in của ngày + buổi thực tế + chỉ số coach yêu cầu + 7 ngày gần nhất.
/// NFR-f12-nhat-ky-checkin-001: check-in tìm theo (StudentId từ token, ngày).
/// </summary>
public sealed class GetMyCheckInHandler(StudentPlanReader reader, ICheckInRepository checkIns, ISessionLogRepository logs)
{
    public async Task<Result<MyCheckInDto>> HandleAsync(DateOnly date, CancellationToken ct = default)
    {
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var student = context.Student;

        var recent = await checkIns.ListAsync(student.Id, date.AddDays(-6), date, ct);
        var current = recent.FirstOrDefault(c => c.Date == date);
        var log = await logs.GetAsync(student.Id, date, ct);
        var day = await reader.LoadDayAsync(context, date, log?.PhaseId, ct);

        // @BR-f12-nhat-ky-checkin-036: có nhật ký → tên + trạng thái; @BR-f12-nhat-ky-checkin-044: chưa có → buổi dự kiến "NotLogged", không có → ngày nghỉ
        var actual = log is not null
            ? new MyActualSessionDto(log.SessionName, log.Status.ToString())
            : day?.Session is { } session ? new MyActualSessionDto(session.Content.Name, "NotLogged") : null;
        // @BR-f12-nhat-ky-checkin-037: không phụ thuộc phase — không có phase thì bộ chỉ số mặc định
        var metrics = day?.Phase.Schedule.ContentOn(date).CheckInMetrics ?? CheckInMetrics.Default;
        string? blocked = null;
        try
        {
            TrainingLogPolicy.CheckCheckIn(date, context.Today, student.CoachingStatus);
        }
        catch (DomainException e)
        {
            blocked = e.Code;
        }

        return new MyCheckInDto(date, day?.Phase.Schedule.WeekOf(date),
            new MyCheckInValuesDto(current?.WeightKg, current?.Steps, current?.SleepHours, current?.TrainingAdherence, current?.DietAdherence,
                current?.WaistCm),
            current?.Note, current?.UpdatedAt,
            CheckInMetrics.Order.Where(m => metrics.HasFlag(m)).Select(m => m.ToString()).ToList(),
            actual,
            Enumerable.Range(0, 7).Select(i => date.AddDays(i - 6))
                .Select(d => recent.FirstOrDefault(c => c.Date == d) is { } c
                    ? new MyCheckInDayDto(d, c.WeightKg, c.Steps, c.SleepHours)
                    : new MyCheckInDayDto(d, null, null, null))
                .ToList(),
            blocked is null, blocked);
    }
}
