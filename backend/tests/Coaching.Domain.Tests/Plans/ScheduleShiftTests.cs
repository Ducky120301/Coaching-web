using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class ScheduleShiftTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static readonly Phase Phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

    // @BR-f10-chuyen-phase-013 @ADR-f10-chuyen-phase-003: không chồng → không đề xuất gì
    [Fact]
    public void ADR003_No_overlap_needs_no_shift()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 15));

        Assert.Empty(ScheduleShift.Plan([Phase2, phase3], Phase2.Id, D(12, 14)));
    }

    // @BR-f10-chuyen-phase-013: phase 3 hẹn 10/12, phase 2 kéo dài tới 12/12 → phase 3 lùi 3 ngày sang 13/12 (đúng số ngày cần)
    [Fact]
    public void BR013_Shift_only_by_the_overlapping_days()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 10));

        var shift = Assert.Single(ScheduleShift.Plan([Phase2, phase3], Phase2.Id, D(12, 12)));

        Assert.Equal(new PlannedShift(phase3.Id, D(12, 10), D(12, 13)), shift);
    }

    // @BR-f10-chuyen-phase-013: phase 3 (08/12, 4 tuần) lùi sang 15/12 làm chồng phase 4 (05/01) → phase 4 cũng lùi trong cùng đề xuất (12/01)
    [Fact]
    public void BR013_Shifts_chain_through_later_scheduled_phases()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var phase4 = PhaseLifecycleFixtures.Scheduled("Phase 4", new DateOnly(2027, 1, 5));

        var shifts = ScheduleShift.Plan([Phase2, phase4, phase3], Phase2.Id, D(12, 14));

        Assert.Equal(new[]
        {
            new PlannedShift(phase3.Id, D(12, 8), D(12, 15)),
            new PlannedShift(phase4.Id, new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 12)),
        }, shifts);
    }

    // @BR-f10-chuyen-phase-012 (dùng ở Task 5): phase kế tiếp còn Nháp không tính chồng
    [Fact]
    public void BR013_Draft_phases_are_never_shifted()
    {
        var draft = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 8));

        Assert.Empty(ScheduleShift.Plan([Phase2, draft], Phase2.Id, D(12, 14)));
    }

    // @BR-f10-chuyen-phase-013: lùi giữ số tuần; chỉ phase Đã lên lịch, chỉ lùi về sau
    [Fact]
    public void BR013_Shift_start_keeps_the_weeks_and_only_moves_scheduled_phases_later()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var running = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        var previous = phase3.ShiftStart(D(12, 15));

        Assert.Equal((D(12, 8), D(12, 15), 4, D(1, 11).AddYears(1)), (previous, phase3.StartDate, phase3.Weeks, phase3.EndDate));
        Assert.Equal("phase.shift_not_scheduled", Assert.Throws<DomainException>(() => running.ShiftStart(D(12, 15))).Code);
        Assert.Equal("phase.shift_not_scheduled", Assert.Throws<DomainException>(() => phase3.ShiftStart(D(12, 1))).Code);
    }
}
