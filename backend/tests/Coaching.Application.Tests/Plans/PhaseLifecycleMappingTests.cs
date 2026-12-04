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

    // @ADR-f06a-phat-hanh-vong-doi-001: đúng 5 mã map 409 — thêm mã trạng thái mới phải thêm vào đây (trade-off của ADR)
    [Fact]
    public void ADR001_State_conflict_codes_are_exactly_the_five_state_codes()
    {
        Assert.Equal(
            new[]
            {
                PhaseStateCodes.EndNotRunning, PhaseStateCodes.NotEditable, PhaseStateCodes.PublishNotDraft,
                PhaseStateCodes.PublishRunningExists, PhaseStateCodes.UnscheduleNotScheduled,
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
