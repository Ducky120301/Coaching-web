using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>Phase 2 Đang chạy từ 10/11 (4 tuần), Bản 1 "Bench press" 3 set, phát hành 23/11.</summary>
public sealed class PhaseLatestContentTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 40, 0, TimeSpan.FromHours(7));
    private static readonly Guid Coach = Guid.NewGuid();

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static Phase Running()
    {
        var phase = PhaseFixtures.Publishable(Start, name: "Phase 2");
        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);
        return phase;
    }

    private static PhaseContent WithSets(PhaseContent c, int sets) =>
        c with
        {
            Sessions = [c.Sessions[0] with { Exercises = [c.Sessions[0].Exercises[0] with { Dose = c.Sessions[0].Exercises[0].Dose with { Sets = sets } }] },
                .. c.Sessions.Skip(1)],
        };

    private static int SetsOf(PhaseContent c) => c.Sessions[0].Exercises[0].Dose.Sets;

    private static PhaseVersion Create(Phase phase, DateOnly effective, int sets, DateOnly today) =>
        phase.CreateVersion(WithSets(phase.CaptureContent(), sets), effective, "điều chỉnh", today, Coach, Now);

    // @BR-f06b-phien-ban-giao-an-025: bản mới nhất chưa huỷ — kể cả bản chờ
    [Fact]
    public void BR025_Latest_content_includes_a_pending_version()
    {
        var phase = Running();
        Create(phase, D(11, 28), 4, Today);

        Assert.Equal(4, SetsOf(phase.LatestContent()));
    }

    // @BR-f06b-phien-ban-giao-an-025: bản chờ đã huỷ bị bỏ qua → Bản 1
    [Fact]
    public void BR025_Latest_content_skips_cancelled_versions()
    {
        var phase = Running();
        var v2 = Create(phase, D(11, 28), 4, Today);
        phase.CancelPendingVersion(v2.Id, Today, Now);

        Assert.Equal(3, SetsOf(phase.LatestContent()));
    }

    // @BR-f06b-phien-ban-giao-an-025: phase đã kết thúc có Bản 1 → 3 → nội dung Bản 3; bản nhân bản (từ bản làm việc) không mang phiên bản nào
    [Fact]
    public void BR025_A_clone_takes_the_latest_version_and_no_version_at_all()
    {
        var phase = Running();
        Create(phase, D(11, 24), 4, D(11, 24));
        Create(phase, D(11, 25), 5, D(11, 25));
        phase.End(D(11, 26), "Hoàn thành phase");

        var clone = phase.CreateWorkingCopy(phase.LatestContent()).CloneTo(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), D(12, 7));

        Assert.Equal((PhaseStatus.Draft, 5, D(12, 7)), (clone.Status, clone.Sessions[0].Exercises[0].Dose.Sets, clone.StartDate));
        Assert.Empty(clone.Versions);
        Assert.NotEqual(phase.Id, clone.Id);
    }

    // @BR-f06b-phien-ban-giao-an-024: kết thúc 26/11 — Bản 2 (24/11) đang áp dụng, Bản 3 (28/11) chờ → nội dung hiện tại và mọi ngày sau là Bản 2
    [Fact]
    public void BR024_An_ended_phase_keeps_the_version_applied_on_its_end_date()
    {
        var phase = Running();
        Create(phase, D(11, 24), 4, D(11, 24));
        var v3 = Create(phase, D(11, 28), 5, D(11, 26));

        phase.End(D(11, 26), "Hoàn thành phase");

        Assert.Equal((4, 2, 2, PhaseVersionStatus.NotApplied),
            (phase.Sessions[0].Exercises[0].Dose.Sets, phase.VersionOn(D(11, 26))!.Number, phase.VersionOn(D(11, 30))!.Number, v3.Status));
        Assert.Equal(2, phase.CurrentVersion!.Number);
    }
}
