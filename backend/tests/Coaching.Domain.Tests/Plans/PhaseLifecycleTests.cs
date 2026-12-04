using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F06a vòng đời phase. Task 1: Publish + EnsureEditable; Task 3 thêm Activate, Task 4 End, Task 5 Unschedule + mutator.</summary>
public sealed class PhaseLifecycleTests
{
    /// <summary>Thứ Sáu 04/12/2026 — "hôm nay" của spec F06a.</summary>
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static DomainException ErrorOf(Action action) => Assert.Throws<DomainException>(action);

    // @BR-f06a-phat-hanh-vong-doi-012: bắt đầu hôm nay / trong quá khứ, chương trình không có phase chạy → Đang chạy ngay
    [Theory]
    [InlineData(2026, 12, 4)]
    [InlineData(2026, 11, 10)]
    public void BR012_Start_today_or_past_without_running_phase_runs_now(int year, int month, int day)
    {
        var start = new DateOnly(year, month, day);
        var phase = PhaseFixtures.Publishable(start);

        var transition = phase.Publish(Today, programHasRunning: false, startToday: false);

        Assert.Equal(PhaseStatus.Running, phase.Status);
        Assert.Equal(new PhaseTransition(PhaseStatus.Draft, PhaseStatus.Running, start, null), transition);
        Assert.Equal(start, phase.StartDate);
    }

    // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): phase 01/10–28/10 đã qua toàn bộ ngày dự kiến, chương trình chưa có phase chạy → không
    // lỗi chặn, phát hành → Đang chạy (coach tự kết thúc sau)
    [Fact]
    public void BR006_Phase_ending_before_today_publishes_and_runs()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 10, 1));
        Assert.True(phase.EndDate < Today);
        Assert.Empty(phase.PublishBlockers());

        var transition = phase.Publish(Today, programHasRunning: false, startToday: false);

        Assert.Equal(PhaseStatus.Running, phase.Status);
        Assert.Equal(new PhaseTransition(PhaseStatus.Draft, PhaseStatus.Running, new DateOnly(2026, 10, 1), null), transition);
    }

    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): ngày bắt đầu (sau "Phát hành ngay") từ hôm nay trở về trước mà chương trình còn phase
    // chạy → phase.publish_running_exists; phase vẫn Nháp, ngày bắt đầu không đổi
    [Theory]
    [InlineData(2026, 12, 1, false)]
    [InlineData(2026, 12, 4, false)]
    [InlineData(2026, 12, 8, true)]
    public void BR013_Start_from_today_or_past_while_another_phase_runs_is_rejected(int year, int month, int day, bool startToday)
    {
        var start = new DateOnly(year, month, day);
        var phase = PhaseFixtures.Publishable(start);

        var error = ErrorOf(() => phase.Publish(Today, programHasRunning: true, startToday));

        Assert.Equal(PhaseStateCodes.PublishRunningExists, error.Code);
        Assert.Equal((PhaseStatus.Draft, start), (phase.Status, phase.StartDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-014: bắt đầu sau hôm nay → Đã lên lịch dù chương trình còn phase chạy
    // (lên lịch phase kế tiếp trong lúc phase trước còn chạy)
    [Fact]
    public void BR013_Future_start_while_another_phase_runs_is_scheduled()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));

        var transition = phase.Publish(Today, programHasRunning: true, startToday: false);

        Assert.Equal((PhaseStatus.Scheduled, PhaseStatus.Scheduled), (phase.Status, transition.To));
        Assert.Equal(new DateOnly(2026, 12, 8), phase.StartDate);
    }

    // @BR-f06a-phat-hanh-vong-doi-014: bắt đầu sau hôm nay → Đã lên lịch, kể cả khi chương trình không có phase chạy
    [Fact]
    public void BR014_Future_start_is_scheduled()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));

        phase.Publish(Today, programHasRunning: false, startToday: false);

        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        Assert.Equal(new DateOnly(2026, 12, 8), phase.StartDate);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001 (ADR-f06a-phat-hanh-vong-doi-013): "Phát hành ngay" với ngày bắt đầu tương lai → bắt đầu hôm nay;
    // ngày bắt đầu không ở tương lai thì giữ nguyên. StartDateOnPublish cho cùng ngày đó mà không đổi gì. (Còn phase chạy → BR013 ở trên.)
    [Theory]
    [InlineData(2026, 12, 8, 2026, 12, 4)]
    [InlineData(2026, 11, 10, 2026, 11, 10)]
    public void ADR001_Start_today_moves_only_a_future_start(int y, int m, int d, int ey, int em, int ed)
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(y, m, d));
        Assert.Equal(new DateOnly(ey, em, ed), phase.StartDateOnPublish(Today, startToday: true));
        Assert.Equal(new DateOnly(y, m, d), phase.StartDate);

        var transition = phase.Publish(Today, programHasRunning: false, startToday: true);

        Assert.Equal(new DateOnly(ey, em, ed), phase.StartDate);
        Assert.Equal(new DateOnly(ey, em, ed), transition.StartDate);
        Assert.Equal(PhaseStatus.Running, phase.Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-001: chỉ phase Nháp phát hành được — phát hành lần hai → phase.publish_not_draft, giữ nguyên
    [Fact]
    public void BR001_Only_a_draft_can_be_published()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));
        phase.Publish(Today, false, false);

        var error = ErrorOf(() => phase.Publish(Today, false, false));

        Assert.Equal(PhaseStateCodes.PublishNotDraft, error.Code);
        Assert.Equal("Chỉ phát hành được phase Nháp.", error.Message);
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-002: Publish tự kiểm lại điều kiện chặn (phòng thủ) — còn lỗi → phase.not_publishable, vẫn Nháp
    [Fact]
    public void ADR002_Publish_rechecks_blockers()
    {
        var phase = PhaseFixtures.Draft(new DateOnly(2026, 12, 8));

        var error = ErrorOf(() => phase.Publish(Today, false, startToday: true));

        Assert.Equal(PhaseStateCodes.NotPublishable, error.Code);
        Assert.Equal(PhaseStatus.Draft, phase.Status);
        Assert.Equal(new DateOnly(2026, 12, 8), phase.StartDate);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001: phase mới chưa có ngày kết thúc thực tế
    [Fact]
    public void ADR001_New_and_published_phases_have_no_ended_on()
    {
        var phase = PhaseFixtures.Publishable(Today);
        Assert.Null(phase.EndedOn);

        phase.Publish(Today, false, false);

        Assert.Null(phase.EndedOn);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001: Nháp và Đã lên lịch sửa được; Đang chạy → phase.not_editable (câu chữ bảng lỗi).
    // Task 5 gắn EnsureEditable vào mọi mutator và thêm ca Kết thúc (BR-f06a-phat-hanh-vong-doi-032/033).
    [Fact]
    public void ADR001_Draft_and_scheduled_are_editable_running_is_not()
    {
        var draft = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));
        draft.EnsureEditable();

        draft.Publish(Today, false, false); // Scheduled
        draft.EnsureEditable();

        var running = PhaseFixtures.Publishable(Today);
        running.Publish(Today, false, false);
        var error = ErrorOf(running.EnsureEditable);
        Assert.Equal(PhaseStateCodes.NotEditable, error.Code);
        Assert.Equal("Phase đang chạy chỉ xem được, chưa sửa được.", error.Message);
    }
}
