using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Microsoft.Extensions.Logging;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011: thân POST …/end. <see cref="NextStart"/>: "today" | "scheduled" | null (= "today") — ngày bắt đầu của
/// phase kế tiếp nếu nó chạy trong cùng lần kết thúc (BR-f06a-phat-hanh-vong-doi-025). <see cref="Reason"/>: lý do kết thúc tuỳ chọn, tối đa
/// 500 ký tự sau trim (@BR-f06a-phat-hanh-vong-doi-023, OQ-07). @ADR-f10-chuyen-phase-004: <see cref="Conclusion"/> bắt buộc
/// (@BR-f10-chuyen-phase-002), <see cref="NextPhaseNote"/> tuỳ chọn (@BR-f10-chuyen-phase-007).
/// </summary>
public sealed record EndPhaseCommand(string? Version, string? NextStart = null, string? Reason = null, string? Conclusion = null,
    string? NextPhaseNote = null);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-026: phase kế tiếp vừa chạy trong cùng lần kết thúc.
/// <see cref="KeptScheduledStart"/> = coach chọn/mặc định hôm nay nhưng khoảng ngày mới sẽ chồng <see cref="OverlapsPhaseName"/> → hệ thống
/// giữ ngày đã hẹn (OQ-08).
/// </summary>
public sealed record EndPhaseNextDto(Guid PhaseId, string PhaseName, DateOnly StartDate, bool KeptScheduledStart, string? OverlapsPhaseName);

/// <summary>@ADR-f06a-phat-hanh-vong-doi-011: 200 của POST …/end — phase vừa kết thúc (version mới) + phase kế tiếp (null = không có).</summary>
public sealed record EndPhaseResultDto(PhaseDetailDto Phase, EndPhaseNextDto? Next);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-010 NFR-f06a-phat-hanh-vong-doi-003: kết thúc phase Đang chạy và (nếu có) cho phase kế tiếp đến hạn chạy —
/// MỘT transaction dưới khoá chương trình (ADR-f06a-phat-hanh-vong-doi-003): bị từ chối / hỏng ở bất kỳ bước nào (kể cả lúc lưu) thì không
/// phase nào đổi, không dòng lịch sử nào.
/// </summary>
public sealed class EndPhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock,
    ILogger<EndPhaseHandler>? logger = null)
{
    public const string NextStartToday = "today";
    public const string NextStartScheduled = "scheduled";
    public const int ReasonMaxLength = 500;

    public async Task<Result<EndPhaseResultDto>> HandleAsync(Guid id, EndPhaseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // @BR-f06a-phat-hanh-vong-doi-025: kiểm trước mọi thứ (kể cả khi chương trình không có phase kế tiếp)
        if (command.NextStart is not (null or NextStartToday or NextStartScheduled))
            return PhaseErrors.NextStartInvalid;
        var keepScheduledDate = command.NextStart == NextStartScheduled;

        // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn — trim, rỗng → null; > 500 ký tự → 400, kiểm trước khi khoá/đổi gì
        var reason = string.IsNullOrWhiteSpace(command.Reason) ? null : command.Reason.Trim();
        if (reason is { Length: > ReasonMaxLength })
            return PhaseErrors.EndReasonTooLong;

        // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007 @BR-f10-chuyen-phase-003: kết luận bắt buộc, lý do / mục tiêu tuỳ chọn — kiểm trước khi khoá
        var conclusion = command.Conclusion?.Trim();
        if (string.IsNullOrEmpty(conclusion))
            return PhaseErrors.ConclusionRequired;
        if (conclusion.Length > Phase.ConclusionMaxLength)
            return PhaseErrors.ConclusionTooLong;
        var nextPhaseNote = string.IsNullOrWhiteSpace(command.NextPhaseNote) ? null : command.NextPhaseNote.Trim();
        if (nextPhaseNote is { Length: > Phase.ConclusionMaxLength })
            return PhaseErrors.NextNoteTooLong;

        try
        {
            // mọi bước nạp nằm TRONG delegate: execution strategy có thể chạy lại sau ChangeTracker.Clear()
            return await unitOfWork.ExecuteInTransactionAsync<EndPhaseResultDto>(async token =>
            {
                // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác coi như không tồn tại
                if (await phases.GetProgramIdAsync(id, coach.Id, token) is not { } programId)
                    return PhaseErrors.NotFound;
                // @ADR-f06a-phat-hanh-vong-doi-003 + final review F06b I1: khoá TRƯỚC khi nạp phase (hệ thống áp bản tới hạn không tăng rowversion)
                await phases.LockProgramAsync(programId, token);
                if (await phases.GetForUpdateAsync(id, coach.Id, version, token) is not { } phase)
                    return PhaseErrors.NotFound;
                if (await students.GetAsync(phase.StudentId, coach.Id, token) is not { } student)
                    return StudentErrors.NotFound;
                var programPhases = await phases.ListInProgramForUpdateAsync(phase.ProgramId, token);
                var today = clock.Today;
                // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-024: bản chờ đã tới hạn áp dụng trước khi kết thúc (Hệ thống ghi lịch sử,
                // log Information); Phase.End đánh dấu bản chờ còn lại "chưa áp dụng" (@BR-f06b-phien-ban-giao-an-016). Phase nạp trọn nội dung
                // (GetForUpdateAsync). Không lưu riêng: lần lưu đầu của lệnh gom UPDATE bản cũ + Phase; bản chờ mới không được chèn ở đây
                if (phase.Status == PhaseStatus.Running && phase.ApplyDueVersion(today) is { } applied)
                {
                    PhaseAudit.RecordVersionSystem(audit, PhaseAudit.VersionApplied, phase, applied);
                    logger?.LogInformation("Đã áp dụng phiên bản {VersionNumber} của phase {PhaseId} trước khi kết thúc", applied.Number, phase.Id);
                }

                // @BR-f06a-phat-hanh-vong-doi-019 @BR-f10-chuyen-phase-001: chỉ Đang chạy / Tạm dừng; sai → 409. @ADR-f10-chuyen-phase-004: kết luận ghi
                // cùng lần kết thúc (người = coach, thời điểm = IClock) — bị từ chối ở bất kỳ bước nào sau đây thì transaction rollback (BR-003)
                var ended = PhaseLifecycle.Try(() => phase.End(today, conclusion, nextPhaseNote, coach.UserId, clock.UtcNow));
                if (!ended.IsSuccess)
                    return ended.Error!;

                // Final review C1: lưu phase vừa End TRƯỚC khi kích hoạt phase kế tiếp (cùng transaction). EF gửi UPDATE theo thứ tự khoá chính và
                // UX_Phases_ProgramId_Live (@ADR-f10-chuyen-phase-001) (chỉ có ở Liquibase) kiểm sau từng câu lệnh → nếu next.Id < phase.Id, một SaveChanges duy nhất sẽ
                // làm next Running khi phase còn Running trong DB.
                PhaseAudit.Record(audit, PhaseAudit.Ended, phase, ended.Value, reason);
                await unitOfWork.SaveChangesAsync(token);

                // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-027: phase vừa End không còn Running trong bộ nhớ → quy tắc tự chuyển
                // chọn phase Đã lên lịch đã tới/quá hẹn, sớm nhất; phase hẹn sau hôm nay không bị đụng. Học viên Ended: không kích hoạt
                // (ADR-f06a-phat-hanh-vong-doi-009 / OQ-T1)
                (Phase Phase, PhaseTransition Transition, string? OverlapsName)? started = null;
                if (student.CoachingStatus != CoachingStatus.Ended && PhaseSchedule.NextToActivate(programPhases, today) is { } next)
                {
                    // @BR-f06b-phien-ban-giao-an-021: Bản 1 chụp trọn nội dung phase kế tiếp (danh sách sau khoá chỉ có dòng Phases)
                    await phases.LoadContentAsync(next, token);
                    // @BR-f06a-phat-hanh-vong-doi-025: "scheduled" → giữ ngày đã hẹn; không chọn / "today" → thử bắt đầu hôm nay.
                    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08): khoảng ngày bắt đầu hôm nay chồng phase Đã lên lịch khác (bỏ phase vừa kết thúc và
                    // chính next) → KHÔNG từ chối: bắt đầu theo ngày đã hẹn và báo coach tên phase bị chồng — ADR-f06a-phat-hanh-vong-doi-010
                    var clash = keepScheduledDate ? null : PhaseOverlap.FirstClash(next, programPhases, [phase.Id], start: today);
                    var start = keepScheduledDate || clash is not null ? next.StartDate : today;
                    started = (next, next.Activate(today, start, clock.UtcNow, coach.UserId), clash?.Name);
                }

                // @ADR-f06a-phat-hanh-vong-doi-007: ghi lịch sử SAU mọi kiểm tra; phase kế tiếp ghi do coach (coach đã chọn ngày — OQ-T3);
                // @BR-f06a-phat-hanh-vong-doi-023: lý do (nếu có) nằm ở Details của dòng phase.ended
                if (started is { } activated)
                    PhaseAudit.Record(audit, PhaseAudit.Activated, activated.Phase, activated.Transition);

                if (started is not null)
                    await unitOfWork.SaveChangesAsync(token); // lần lưu thứ hai: kích hoạt phase kế tiếp (lần đầu đã lưu phase vừa End)
                return new EndPhaseResultDto(PhaseDetailDto.From(phase), started is { } s
                    ? new EndPhaseNextDto(s.Phase.Id, s.Phase.Name, s.Phase.StartDate, s.OverlapsName is not null, s.OverlapsName)
                    : null);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // phase vừa được lưu / đổi trạng thái ở nơi khác
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.Conflict; // NFR-f06a-phat-hanh-vong-doi-002: UX_Phases_ProgramId_Live (@ADR-f10-chuyen-phase-001)
        }
    }
}
