using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Queries;

public sealed class ListPhasesHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    PhaseActivation activation,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<PhaseListItemDto>>> HandleAsync(Guid studentId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound; // NFR-f05a-phase-buoi-tap-002

        // @BR-f05a-phase-buoi-tap-001: mọi phase trong chương trình của học viên, theo ngày bắt đầu rồi tên
        var list = await phases.ListByStudentAsync(studentId, coach.Id, ct);

        // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-005 NFR-f06a-phat-hanh-vong-doi-001: worker có thể chưa chạy (máy
        // ngủ qua 00:00) — có phase tới hẹn theo đúng quy tắc tự chuyển thì chuyển dưới khoá rồi đọc lại (tối đa một lần). Điều kiện nhanh
        // trên dữ liệu vừa đọc: có phase chạy (BR-016) / học viên đã nghỉ (BR-018) → không khoá, không ghi.
        if (student.CoachingStatus != CoachingStatus.Ended && PhaseSchedule.NextToActivate(list, clock.Today) is { } due)
        {
            await activation.RunAsync(due.ProgramId, ct);
            list = await phases.ListByStudentAsync(studentId, coach.Id, ct);
        }
        // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-023: phase Đang chạy có bản chờ tới hạn → áp dụng trước khi đọc (tên phase hôm nay)
        else if (list.FirstOrDefault(p => p.Status == PhaseStatus.Running) is { } running
                 && await phases.HasDueVersionsAsync(running.Id, clock.Today, ct))
        {
            await activation.RunAsync(running.ProgramId, ct);
            list = await phases.ListByStudentAsync(studentId, coach.Id, ct);
        }

        return Result<IReadOnlyList<PhaseListItemDto>>.Success(list.Select(PhaseListItemDto.From).ToList());
    }
}
