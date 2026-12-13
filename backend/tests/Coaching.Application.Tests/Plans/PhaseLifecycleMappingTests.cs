using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PhaseLifecycleMappingTests
{
    // @ADR-f06a-phat-hanh-vong-doi-001: mỗi mã "sai trạng thái" của Domain → Error 409 giữ nguyên mã + câu chữ (Try và Check)
    [Theory]
    [InlineData(PhaseStateCodes.PublishNotDraft)]
    [InlineData(PhaseStateCodes.PublishRunningExists)]
    [InlineData(PhaseStateCodes.EndNotRunning)]
    [InlineData(PhaseStateCodes.UnscheduleNotScheduled)]
    [InlineData(PhaseStateCodes.NotEditable)]
    public void ADR001_State_codes_map_to_409(string code)
    {
        var tried = PhaseLifecycle.Try(() => throw new DomainException(code, "Câu chữ Domain."));
        var checkedError = PhaseLifecycle.Check(() => throw new DomainException(code, "Câu chữ Domain."));

        Assert.False(tried.IsSuccess);
        Assert.Equal((code, "Câu chữ Domain.", ErrorKind.Conflict), (tried.Error!.Code, tried.Error.Message, tried.Error.Kind));
        Assert.Equal((code, ErrorKind.Conflict), (checkedError!.Code, checkedError.Kind));
    }

    // @ADR-f06a-phat-hanh-vong-doi-001: mã khác (vd. phase.not_publishable, phase.next_start_invalid) vẫn ném → 400 qua GlobalExceptionHandler
    [Theory]
    [InlineData(PhaseStateCodes.NotPublishable)]
    [InlineData(PhaseStateCodes.NextStartInvalid)]
    public void ADR001_Other_domain_codes_still_throw(string code)
    {
        Assert.Equal(code, Assert.Throws<DomainException>(() => PhaseLifecycle.Try(() => throw new DomainException(code, "x"))).Code);
        Assert.Equal(code, Assert.Throws<DomainException>(() => PhaseLifecycle.Check(() => throw new DomainException(code, "x"))).Code);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001: thành công → Try trả transition, Check trả null
    [Fact]
    public void ADR001_Success_passes_through()
    {
        var transition = new PhaseTransition(PhaseStatus.Draft, PhaseStatus.Scheduled, new DateOnly(2026, 12, 8), null);

        Assert.Equal(transition, PhaseLifecycle.Try(() => transition).Value);
        Assert.Null(PhaseLifecycle.Check(() => { }));
    }

    // @BR-f06b-phien-ban-giao-an-004 @BR-f06b-phien-ban-giao-an-006: Attempt map mã trạng thái phiên bản → 409, mã khác (lý do, ngày) ném lại → 400
    [Fact]
    public void BR004_Attempt_maps_version_state_codes_to_409_and_rethrows_the_rest()
    {
        var conflict = PhaseLifecycle.Attempt<int>(() => throw new DomainException(PhaseStateCodes.VersionPendingExists, "Chờ."));

        Assert.Equal((PhaseStateCodes.VersionPendingExists, ErrorKind.Conflict), (conflict.Error!.Code, conflict.Error.Kind));
        Assert.Equal(PhaseStateCodes.VersionReasonRequired,
            Assert.Throws<DomainException>(() => PhaseLifecycle.Attempt<int>(() => throw new DomainException(PhaseStateCodes.VersionReasonRequired, "x"))).Code);
        Assert.Equal(7, PhaseLifecycle.Attempt(() => 7).Value);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001: mã Domain map 409 — 5 mã vòng đời F06a + 4 mã phiên bản F06b (@BR-f06b-phien-ban-giao-an-004, @BR-f06b-phien-ban-giao-an-015,
    // @BR-f06b-phien-ban-giao-an-011, @BR-f06b-phien-ban-giao-an-012); thêm mã trạng thái mới phải thêm vào đây; F10 @BR-f10-chuyen-phase-014 thêm phase.pause_not_running, @BR-f10-chuyen-phase-018 thêm phase.resume_not_paused, @BR-f10-chuyen-phase-008 thêm phase.extend_not_running, @BR-f10-chuyen-phase-013 thêm phase.shift_not_scheduled
    [Fact]
    public void ADR001_State_conflict_codes_are_the_lifecycle_and_version_state_codes()
    {
        Assert.Equal(
            new[]
            {
                PhaseStateCodes.ConclusionNotEnded, PhaseStateCodes.EndNotRunning, PhaseStateCodes.ExtendNotRunning, PhaseStateCodes.NotEditable, PhaseStateCodes.PauseNotRunning, PhaseStateCodes.PublishNotDraft,
                PhaseStateCodes.PublishRunningExists, PhaseStateCodes.ResumeNotPaused, PhaseStateCodes.ShiftNotScheduled, PhaseStateCodes.UnscheduleNotScheduled, PhaseStateCodes.VersionDateTaken, PhaseStateCodes.VersionLocked,
                PhaseStateCodes.VersionNotRunning, PhaseStateCodes.VersionPendingExists,
            },
            PhaseErrors.StateConflictCodes.Order(StringComparer.Ordinal));
    }

    // @ADR-f06a-phat-hanh-vong-doi-007: Details JSON {"from","to","startDate","endedOn"} đọc lại được; @BR-f06a-phat-hanh-vong-doi-023:
    // "reason" chỉ có khi truyền lý do (phase.ended), đọc lại nguyên văn
    [Fact]
    public void ADR007_Audit_details_round_trip()
    {
        var transition = new PhaseTransition(PhaseStatus.Running, PhaseStatus.Ended, new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 9));

        var details = PhaseAudit.Details(transition);

        Assert.Equal("""{"from":"Running","to":"Ended","startDate":"2026-11-10","endedOn":"2026-12-09"}""", details);
        Assert.Equal(new PhaseAuditDetails("Running", "Ended", new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 9)),
            PhaseAudit.ParseDetails(details));
        Assert.Null(PhaseAudit.ParseDetails(null));
        Assert.Null(PhaseAudit.ParseDetails("Active→Ended")); // dòng audit không phải JSON (coaching_status.changed) → null
        Assert.Equal("Học viên chấn thương vai",
            PhaseAudit.ParseDetails(PhaseAudit.Details(transition, "Học viên chấn thương vai"))!.Reason);
    }
}
