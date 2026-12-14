using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

/// <summary>
/// @ADR-f12-nhat-ky-checkin-003: đường ghi chung của mọi lệnh nhật ký. Đọc học viên + phase của ngày NGOÀI transaction (LoadAsync có thể tự chạy
/// PhaseActivation trong transaction riêng — như MoveMySessionHandler). Trong transaction: khoá dòng nhật ký (UPDLOCK); chưa có → khoá chương trình
/// (tuần tự với dời buổi F11, tạm dừng / kết thúc F10), nạp lại phase + lần dời, đọc lại nhật ký (request khác có thể vừa tạo), kiểm CheckStart rồi Start;
/// có → CheckEdit. Sau đó áp <c>change</c>, lưu. NFR-f12-nhat-ky-checkin-004: va unique (hiếm — đã khoá) → chạy lại một lần.
/// </summary>
public sealed class SessionLogWriter(
    StudentPlanReader reader,
    IPhaseRepository phases,
    ISessionMoveRepository moves,
    ISessionLogRepository logs,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<MySessionLogSummaryDto>> WriteAsync(DateOnly date, Action<SessionLog, DateTimeOffset> change,
        Func<SessionLog, decimal?>? volume = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var student = context.Student;
        var existing = await logs.GetAsync(student.Id, date, ct);
        // NFR-f12-nhat-ky-checkin-003: nội dung ngày chỉ cần khi tạo nhật ký mới; nhật ký không bao giờ bị xoá nên đã có thì không nạp phase
        var day = existing is null ? await reader.LoadDayAsync(context, date, null, ct) : null;

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await unitOfWork.ExecuteInTransactionAsync<MySessionLogSummaryDto>(async token =>
                {
                    var now = clock.UtcNow;
                    var log = await logs.GetForUpdateAsync(student.Id, date, token);
                    try
                    {
                        if (log is null)
                        {
                            if (day is null)
                                return MyTrackingErrors.NoSession;
                            var phaseId = day.Phase.Phase.Id;
                            // @ADR-f12-nhat-ky-checkin-003: khoá chương trình rồi mới nạp — thấy lần dời / trạng thái phase mới nhất
                            await phases.LockProgramAsync(day.Phase.Phase.ProgramId, token);
                            if (await phases.GetAsync(phaseId, student.CoachId, token) is not { } phase || phase.StudentId != student.Id)
                                return MyTrackingErrors.NoSession;
                            log = await logs.GetForUpdateAsync(student.Id, date, token);
                            if (log is null)
                            {
                                var schedule = StudentSchedule.Of(phase, await moves.ListForUpdateAsync(phaseId, token), context.Today);
                                var session = TrainingLogPolicy.CheckStart(schedule, date, student.CoachingStatus);
                                log = SessionLog.Start(student.Id, phase.Id, date, session.Origin, session.Content, now);
                                logs.Add(log);
                            }
                            else
                                TrainingLogPolicy.CheckEdit(log, student.CoachingStatus);
                        }
                        else
                            TrainingLogPolicy.CheckEdit(log, student.CoachingStatus); // @BR-f12-nhat-ky-checkin-038: ngày đã qua không chặn sửa nhật ký đã có

                        change(log, now);
                    }
                    catch (DomainException e)
                    {
                        return MyTrackingErrors.From(e);
                    }
                    await unitOfWork.SaveChangesAsync(token);
                    return new MySessionLogSummaryDto(log.Status.ToString(), new MyLogProgressDto(log.Progress.Logged, log.Progress.Total),
                        log.UpdatedAt, volume?.Invoke(log));
                }, ct);
            }
            catch (UniqueConstraintException) when (attempt == 0)
            {
                // NFR-f12-nhat-ky-checkin-004: request khác vừa tạo nhật ký / set → lần hai đi đường sửa
            }
        }
    }
}
