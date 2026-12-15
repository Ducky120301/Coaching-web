using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseEndTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    private static Phase Ended(string name, DateOnly start, DateOnly endedOn)
    {
        var phase = PhaseLifecycleFixtures.Running(name, start);
        phase.End(endedOn, "Hoàn thành phase");
        return phase;
    }

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @ADR-f06a-phat-hanh-vong-doi-001: Đang chạy → Kết thúc, ngày kết thúc
    // thực tế = ngày coach kết thúc (kể cả sau ngày kết thúc dự kiến 07/12); trả PhaseTransition cho lịch sử
    [Fact]
    public void BR019_End_moves_a_running_phase_to_ended_on_today()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        var transition = phase2.End(D(12, 9), "Hoàn thành phase");

        Assert.Equal((PhaseStatus.Ended, D(12, 9)), (phase2.Status, phase2.EndedOn));
        Assert.Equal(new PhaseTransition(PhaseStatus.Running, PhaseStatus.Ended, D(11, 10), D(12, 9)), transition);
    }

    // @BR-f06a-phat-hanh-vong-doi-020: kết thúc sớm → ngày kết thúc thực tế là hôm nay, ngày kết thúc dự kiến (theo số tuần) không đổi
    [Fact]
    public void BR020_Ending_early_keeps_the_planned_end_date()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(12, 1));

        phase2.End(D(12, 4), "Hoàn thành phase");

        Assert.Equal((D(12, 4), D(12, 28)), (phase2.EndedOn, phase2.EndDate));
    }

    // SA-02 (docs/business-rules/changes/archived/2026-12-15-phase-ket-thuc-som-khoang-thuc-te.md): số tuần đã chạy của phase Đã kết thúc = tuần
    // chứa ngày kết thúc thực tế — kết thúc sớm trong tuần 1 → 1 tuần; kết thúc sau ngày kết thúc dự kiến → tuần quá hạn; tuần dừng không tính
    [Fact]
    public void SA02_Ended_weeks_count_up_to_the_actual_end()
    {
        Assert.Equal(1, Ended("Phase 1", D(12, 5), D(12, 10)).EndedWeeks);
        Assert.Equal(2, Ended("Phase 1", D(12, 5), D(12, 12)).EndedWeeks);
        Assert.Equal(5, Ended("Phase 2", D(11, 10), D(12, 9)).EndedWeeks);
        var paused = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        paused.Pause(D(11, 30));
        paused.End(D(12, 5), "Học viên nghỉ hẳn vì chấn thương");
        Assert.Equal(3, paused.EndedWeeks); // tuần 4 lẽ ra bắt đầu 01/12 nhưng đã dừng từ 30/11
        Assert.Null(PhaseLifecycleFixtures.Running("Phase 3", D(12, 1)).EndedWeeks);
    }

    // @BR-f06a-phat-hanh-vong-doi-019: chỉ phase Đang chạy kết thúc được — Nháp, Đã lên lịch giữ nguyên
    [Fact]
    public void BR019_Only_running_phases_can_be_ended()
    {
        var draft = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 8));
        var scheduled = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        Assert.Equal("phase.end_not_running", ErrorOf(() => draft.End(D(12, 4), "Hoàn thành phase")));
        Assert.Equal("phase.end_not_running", ErrorOf(() => scheduled.End(D(12, 8), "Hoàn thành phase")));
        Assert.Equal((PhaseStatus.Draft, (DateOnly?)null), (draft.Status, draft.EndedOn));
        Assert.Equal((PhaseStatus.Scheduled, (DateOnly?)null), (scheduled.Status, scheduled.EndedOn));
    }

    // @BR-f06a-phat-hanh-vong-doi-022: phase đã Kết thúc không chuyển sang trạng thái nào — kết thúc lại, chạy lại, phát hành lại đều bị từ
    // chối; ngày kết thúc thực tế giữ nguyên
    [Fact]
    public void BR022_Ended_phase_never_moves_again()
    {
        var phase1 = Ended("Phase 1", D(11, 3), D(12, 1));

        Assert.Equal("phase.end_not_running", ErrorOf(() => phase1.End(D(12, 4), "Hoàn thành phase")));
        Assert.Equal("phase.activate_not_scheduled", ErrorOf(() => phase1.Activate(D(12, 4), D(12, 4))));
        Assert.Equal("phase.publish_not_draft", ErrorOf(() => phase1.Publish(D(12, 4), false, false)));
        Assert.Equal((PhaseStatus.Ended, D(12, 1)), (phase1.Status, phase1.EndedOn));
    }

    // @BR-f06a-phat-hanh-vong-doi-021: không có gì tự kết thúc phase — qua ngày kết thúc dự kiến (07/12) phase vẫn Đang chạy và quy tắc
    // tự chuyển không chọn phase nào khác (phase chạy chặn)
    [Fact]
    public void BR021_Running_phase_is_not_ended_by_time()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        Assert.Null(PhaseSchedule.NextToActivate([phase2, phase3], D(12, 20)));
        Assert.Equal((PhaseStatus.Running, (DateOnly?)null), (phase2.Status, phase2.EndedOn));
    }

    // @BR-f06a-phat-hanh-vong-doi-025: ngày bắt đầu của phase kế tiếp chỉ là hôm nay hoặc ngày đã hẹn
    [Fact]
    public void BR025_Next_phase_starts_today_or_on_its_scheduled_date_only()
    {
        var keep = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var fromToday = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var other = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        keep.Activate(D(12, 10), D(12, 8));
        fromToday.Activate(D(12, 10), D(12, 10));

        Assert.Equal(D(12, 8), keep.StartDate);
        Assert.Equal(D(12, 10), fromToday.StartDate);
        Assert.Equal("phase.next_start_invalid", ErrorOf(() => other.Activate(D(12, 10), D(12, 9))));
    }
}
