using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F13 Task 1: chương trình và các phase phía học viên. "Hôm nay" mặc định 23/11/2026.</summary>
public sealed class ProgramPhasesTests
{
    private static readonly DateOnly Today = D(11, 23);

    private static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    private static Phase Running(string name, DateOnly start, int weeks = 4)
    {
        var phase = PhaseFixtures.Publishable(start, weeks, name);
        phase.Publish(start, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Running, phase.Status);
        return phase;
    }

    private static Phase Ended(string name, DateOnly start, DateOnly endedOn)
    {
        var phase = Running(name, start);
        phase.End(endedOn, "Đạt mục tiêu");
        return phase;
    }

    private static Phase Scheduled(string name, DateOnly start, DateOnly publishedOn)
    {
        var phase = PhaseFixtures.Publishable(start, name: name);
        phase.Publish(publishedOn, programHasRunning: true, startToday: false);
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        return phase;
    }

    private static Phase Draft(string name, DateOnly start) => PhaseFixtures.Draft(start, 4, 5, name);

    // @BR-f13-tien-do-hoc-vien-001: ngày bắt đầu chương trình = ngày bắt đầu sớm nhất của phase Đang chạy / Tạm dừng / Đã kết thúc
    [Fact]
    public void BR001_Program_starts_with_the_earliest_phase_that_has_run()
    {
        var result = ProgramPhases.Of([Ended("Accumulation 1", D(10, 13), D(11, 9)), Running("Accumulation 2", D(11, 10)),
            Scheduled("Intensification", D(12, 8), Today)], Today);

        Assert.Equal(D(10, 13), result.ProgramStart);
    }

    // @BR-f13-tien-do-hoc-vien-001: chỉ có phase Đã lên lịch → chưa có ngày bắt đầu chương trình
    [Fact]
    public void BR001_Only_scheduled_phase_has_no_program_start()
    {
        Assert.Null(ProgramPhases.Of([Scheduled("Intensification", D(12, 8), Today)], Today).ProgramStart);
    }

    // @BR-f13-tien-do-hoc-vien-002: phase Nháp không được đưa vào (handler đã lọc) — đưa vào là lỗi lập trình
    [Fact]
    public void BR002_Draft_phase_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => ProgramPhases.Of([Draft("Peak", D(9, 1))], Today));
    }

    // @BR-f13-tien-do-hoc-vien-002: xếp theo ngày bắt đầu tăng dần
    [Fact]
    public void BR002_Phases_are_ordered_by_start_date()
    {
        var result = ProgramPhases.Of([Scheduled("Intensification", D(12, 8), Today), Running("Accumulation 2", D(11, 10)),
            Ended("Accumulation 1", D(10, 13), D(11, 9))], Today);

        Assert.Equal(["Accumulation 1", "Accumulation 2", "Intensification"], result.Items.Select(i => i.Phase.Name));
    }

    // @BR-f13-tien-do-hoc-vien-002 @BR-f13-tien-do-hoc-vien-003: cùng ngày bắt đầu → theo tên (thứ tự byte)
    [Fact]
    public void BR003_Same_start_date_is_ordered_by_name()
    {
        var result = ProgramPhases.Of([Scheduled("B phase", D(12, 8), Today), Scheduled("A phase", D(12, 8), Today)], Today);

        Assert.Equal([("A phase", 1), ("B phase", 2)], result.Items.Select(i => (i.Phase.Name, i.Number)));
    }

    // @BR-f13-tien-do-hoc-vien-003: "Phase n" = vị trí trong danh sách không có phase Nháp
    [Fact]
    public void BR003_Number_is_the_position_without_drafts()
    {
        var result = ProgramPhases.Of([Ended("Accumulation 1", D(10, 13), D(11, 9)), Running("Accumulation 2", D(11, 10))], Today);

        Assert.Equal([1, 2], result.Items.Select(i => i.Number));
    }

    // @BR-f13-tien-do-hoc-vien-004: phase kết thúc sớm → khoảng ngày tới ngày kết thúc thực tế
    [Fact]
    public void BR004_Ended_phase_spans_to_the_actual_end()
    {
        var item = ProgramPhases.Of([Ended("Accumulation 1", D(10, 13), D(11, 5))], Today).Items.Single();

        Assert.Equal((PhaseStage.Ended, D(10, 13), (DateOnly?)D(11, 5), false), (item.Stage, item.Start, item.End, item.IsCurrent));
    }

    // @BR-f13-tien-do-hoc-vien-005: tuần hiện tại / tổng số tuần, đổi đúng nửa đêm giờ VN, hôm nay đúng ngày kết thúc dự kiến vẫn là tuần cuối
    [Theory]
    [InlineData(11, 23, 2)]
    [InlineData(11, 24, 3)]
    [InlineData(12, 7, 4)]
    public void BR005_Running_phase_has_the_current_week(int month, int day, int week)
    {
        var item = ProgramPhases.Of([Running("Accumulation 2", D(11, 10))], D(month, day)).Items.Single();

        Assert.Equal((PhaseStage.Running, (DateOnly?)D(12, 7), (int?)week, (int?)null, true),
            (item.Stage, item.End, item.Week, item.OverdueDays, item.IsCurrent));
    }

    // @BR-f13-tien-do-hoc-vien-005: tạm dừng 12/11–15/11 rồi tiếp tục → kết thúc dự kiến lùi 3 ngày (10/12)
    [Fact]
    public void BR005_Expected_end_shifts_by_paused_days()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        phase.Pause(D(11, 12));
        phase.Resume(D(11, 15));

        var item = ProgramPhases.Of([phase], Today).Items.Single();

        Assert.Equal(((DateOnly?)D(12, 10), (int?)2), (item.End, item.Week));
    }

    // @BR-f13-tien-do-hoc-vien-006: qua ngày kết thúc dự kiến → số ngày quá hạn, không có tuần
    [Fact]
    public void BR006_Overdue_running_phase_has_overdue_days()
    {
        var item = ProgramPhases.Of([Running("Accumulation 2", D(11, 10))], D(12, 9)).Items.Single();

        Assert.Equal(((int?)null, (int?)2), (item.Week, item.OverdueDays));
        Assert.Equal((PhaseStage.Running, D(11, 10), (DateOnly?)D(12, 7), true), (item.Stage, item.Start, item.End, item.IsCurrent));
    }

    // @BR-f13-tien-do-hoc-vien-007: phase Tạm dừng → ngày bắt đầu tạm dừng
    [Fact]
    public void BR007_Paused_phase_has_paused_since()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        phase.Pause(D(11, 20));

        var item = ProgramPhases.Of([phase], Today).Items.Single();

        Assert.Equal((PhaseStage.Paused, (DateOnly?)D(11, 20), (int?)null, true), (item.Stage, item.PausedSince, item.Week, item.IsCurrent));
    }

    // @BR-f13-tien-do-hoc-vien-007 @BR-f13-tien-do-hoc-vien-005: phase Tạm dừng nêu ngày kết thúc dự kiến đã lùi theo khoảng dừng đang mở
    [Fact]
    public void BR007_Paused_phase_end_is_the_shifted_expected_end()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        phase.Pause(D(11, 20));

        var item = ProgramPhases.Of([phase], Today).Items.Single();

        Assert.Equal(phase.TimelineOn(Today).EndDate, item.End);
        Assert.True(item.End > D(12, 7));
    }

    // @BR-f13-tien-do-hoc-vien-008: phase Đã lên lịch (đã tới hẹn) vẫn chờ khi phase sống đang Tạm dừng
    [Fact]
    public void BR008_Scheduled_phase_waits_for_a_paused_phase()
    {
        var paused = Running("Accumulation 2", D(11, 10));
        paused.Pause(D(11, 20));
        var result = ProgramPhases.Of([paused, Scheduled("Intensification", D(12, 8), Today)], D(12, 10));

        Assert.Equal((int?)1, result.Items[1].WaitsForNumber);
    }

    // @BR-f13-tien-do-hoc-vien-008: phase Đã lên lịch nêu ngày hẹn; tới hẹn mà còn phase đang chạy → chờ phase đó (số của phase đó)
    [Theory]
    [InlineData(11, 23, null)]
    [InlineData(12, 10, 2)]
    public void BR008_Scheduled_phase_has_its_date_or_waits(int month, int day, int? waitsFor)
    {
        var today = D(month, day);
        var result = ProgramPhases.Of([Ended("Accumulation 1", D(10, 13), D(11, 9)), Running("Accumulation 2", D(11, 10)),
            Scheduled("Intensification", D(12, 8), Today)], today);
        var item = result.Items[2];

        Assert.Equal((PhaseStage.Scheduled, 3, D(12, 8), (DateOnly?)null, waitsFor, false),
            (item.Stage, item.Number, item.Start, item.End, item.WaitsForNumber, item.IsCurrent));
    }

    // @BR-f13-tien-do-hoc-vien-009: không có phase nào (chỉ Nháp đã bị lọc) → danh sách trống, không ngày bắt đầu
    [Fact]
    public void BR009_No_visible_phase_gives_an_empty_program()
    {
        var result = ProgramPhases.Of([], Today);

        Assert.Equal(((DateOnly?)null, 0), (result.ProgramStart, result.Items.Count));
    }
}
