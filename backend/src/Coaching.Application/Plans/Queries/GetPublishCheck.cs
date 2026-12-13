using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011 @ADR-f06a-phat-hanh-vong-doi-002: kiểm tra trước khi phát hành — chỉ đọc (không khoá, không tự chuyển),
/// nên "chương trình đang có phase chạy" có thể trễ so với lúc bấm phát hành; POST …/publish luôn tính lại sau khoá.
/// </summary>
public sealed class GetPublishCheckHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IExerciseRepository exercises,
    IClock clock)
{
    public async Task<Result<PublishCheckDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f06a-phat-hanh-vong-doi-005
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        var today = clock.Today; // NFR-f06a-phat-hanh-vong-doi-004
        var published = await phases.ListPublishedInProgramAsync(phase.ProgramId, phase.Id, ct);
        var running = published.FirstOrDefault(p => p.Status.IsLive()); // @ADR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-017

        var items = new List<PublishCheckItemDto>();
        // @BR-f06a-phat-hanh-vong-doi-001
        if (phase.Status != PhaseStatus.Draft)
            items.Add(Block(PublishCheckCodes.PublishNotDraft, PhaseErrors.PublishNotDraft.Message));
        // @BR-f06a-phat-hanh-vong-doi-002
        if (student.CoachingStatus == CoachingStatus.Ended)
            items.Add(Block(PublishCheckCodes.StudentEnded, PhaseErrors.StudentEnded.Message));
        // @BR-f06a-phat-hanh-vong-doi-003 @BR-f06a-phat-hanh-vong-doi-004 @BR-f06a-phat-hanh-vong-doi-005 (@BR-f06a-phat-hanh-vong-doi-006:
        // ngày kết thúc dự kiến đã qua không chặn)
        items.AddRange(phase.PublishBlockers().Select(b => Block(b.Code, b.Message, b.Sessions)));
        // @BR-f06a-phat-hanh-vong-doi-007
        if (PhaseOverlap.Find(phase, published) is { } overlap)
            items.Add(Block(PublishCheckCodes.Overlaps, overlap.Message));
        // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): ngày bắt đầu từ hôm nay trở về trước mà chương trình còn phase Đang chạy — cùng câu chữ
        // với 409 phase.running_exists của POST …/publish
        if (running is not null && phase.StartDate <= today)
            items.Add(Block(PublishCheckCodes.RunningExists, PhaseErrors.LiveExists(running).Message));

        // @BR-f06a-phat-hanh-vong-doi-008 @BR-f06a-phat-hanh-vong-doi-009 @BR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-011
        // @ADR-f06a-phat-hanh-vong-doi-006: mục đạt + cảnh báo — không ảnh hưởng CanPublish
        items.AddRange((await PublishReadiness.LoadAsync(exercises, coach.Id, phase, ct)).Items);

        // Xem trước như học viên: ngày đầu tiên học viên mở app = max(ngày bắt đầu, hôm nay)
        var previewDate = phase.StartDate > today ? phase.StartDate : today;
        var session = phase.SessionOn(previewDate);
        var preview = new PublishPreviewDto(previewDate,
            session is null ? null : new PublishPreviewSessionDto(session.Name, session.Exercises.Count, session.DurationMinutes),
            phase.Goal);
        // PO chốt 2026-12-05: ngày bắt đầu sau hôm nay → thêm bản xem trước nếu coach chọn "Phát hành ngay" (bắt đầu hôm nay):
        // buổi theo thứ của hôm nay trong lịch tuần mẫu
        PublishPreviewDto? previewToday = null;
        if (phase.StartDate > today)
        {
            var todaySession = phase.Sessions.SingleOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(today));
            previewToday = new PublishPreviewDto(today,
                todaySession is null ? null : new PublishPreviewSessionDto(todaySession.Name, todaySession.Exercises.Count, todaySession.DurationMinutes),
                phase.Goal);
        }

        return new PublishCheckDto(phase.Id, phase.Name, phase.Status.ToString(), StudentVersion.Format(phase.Version), today,
            phase.StartDate, phase.EndDate, phase.Weeks, phase.SessionsPerWeek, running is not null, running?.Name,
            items.All(i => i.Level != PublishCheckLevels.Block), items, preview, previewToday);
    }

    private static PublishCheckItemDto Block(string code, string text, IReadOnlyList<string>? sessions = null) =>
        new(PublishCheckLevels.Block, code, text, sessions ?? [], null);
}
