using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>"Hôm nay" 23/11/2026; phase 2 Đang chạy từ 10/11 (4 tuần), Bản 1 "Bench press" 3 set.</summary>
public sealed class PhaseVersionEditTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 40, 0, TimeSpan.FromHours(7));
    private static readonly DateTimeOffset Later = new(2026, 11, 23, 11, 0, 0, TimeSpan.FromHours(7));
    private static readonly Guid Coach = Guid.NewGuid();

    private static DomainException ErrorOf(Action action) => Assert.Throws<DomainException>(action);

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

    private static int SetsOf(Phase p) => p.Sessions[0].Exercises[0].Dose.Sets;

    private static PhaseVersion Pending(Phase phase, DateOnly effective, int sets = 4) =>
        phase.CreateVersion(WithSets(phase.CaptureContent(), sets), effective, "vai trái mỏi", Today, Coach, Now);

    private static PhaseVersion Update(Phase phase, PhaseVersion version, int sets, DateOnly? effective = null, DateOnly? today = null) =>
        phase.UpdatePendingVersion(version.Id, WithSets(version.Content, sets), effective ?? version.EffectiveDate, version.Reason, today ?? Today, Later);

    // @BR-f06b-phien-ban-giao-an-013: bản chờ sửa được nội dung, ngày hiệu lực, lý do — vẫn là Bản 2, ghi thời điểm sửa
    [Fact]
    public void BR013_A_pending_version_can_change_content_and_date()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 28));

        Update(phase, v2, 5, D(11, 30));

        Assert.Equal((2, D(11, 30), 5, Later), (v2.Number, v2.EffectiveDate, SetsOf(v2.Content), v2.UpdatedAt!.Value));
        Assert.Equal(new[] { "Bench press: 3 → 5 set" }, v2.Changes);
        Assert.Equal((1, 2), (phase.VersionOn(D(11, 28))!.Number, phase.VersionOn(D(11, 30))!.Number));
    }

    // @BR-f06b-phien-ban-giao-an-013: đổi ngày hiệu lực về trước hôm nay → từ chối, bản chờ giữ nguyên; đổi về hôm nay → áp dụng ngay
    [Fact]
    public void BR013_Moving_a_pending_version_to_the_past_is_rejected_and_to_today_applies_it()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 28));

        Assert.Equal(PhaseStateCodes.VersionEffectivePast, ErrorOf(() => Update(phase, v2, 4, D(11, 20))).Code);
        Assert.Equal((D(11, 28), 4), (v2.EffectiveDate, SetsOf(v2.Content)));

        Update(phase, v2, 5, Today);

        Assert.Equal((PhaseVersionStatus.Applied, 5), (v2.Status, SetsOf(phase)));
    }

    // @BR-f06b-phien-ban-giao-an-014: huỷ bản chờ → Đã huỷ, không bao giờ áp dụng; ngày hiệu lực của nó dùng bản trước
    [Fact]
    public void BR014_A_cancelled_version_never_applies()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 28));

        phase.CancelPendingVersion(v2.Id, Today, Later);

        Assert.Equal((PhaseVersionStatus.Cancelled, Later), (v2.Status, v2.UpdatedAt!.Value));
        Assert.Equal(1, phase.VersionOn(D(11, 28))!.Number);
        Assert.Null(phase.ApplyDueVersion(D(11, 28)));
        Assert.Equal(3, SetsOf(phase));
    }

    // @BR-f06b-phien-ban-giao-an-015: bản đã tới ngày hiệu lực (kể cả Bản 1) không sửa, không huỷ; bản đã huỷ cũng không
    [Fact]
    public void BR015_Versions_in_effect_are_locked()
    {
        var phase = Running();
        var v1 = phase.Versions[0];
        var v2 = Pending(phase, Today);

        Assert.Equal(PhaseStateCodes.VersionLocked, ErrorOf(() => Update(phase, v2, 5)).Code);
        Assert.Equal(PhaseStateCodes.VersionLocked, ErrorOf(() => phase.CancelPendingVersion(v1.Id, Today, Later)).Code);
        var v3 = Pending(phase, D(11, 28), sets: 5);
        phase.CancelPendingVersion(v3.Id, Today, Later);
        Assert.Equal(PhaseStateCodes.VersionLocked, ErrorOf(() => phase.CancelPendingVersion(v3.Id, Today, Later)).Code);
        Assert.Equal(PhaseStateCodes.VersionNotFound, ErrorOf(() => phase.CancelPendingVersion(Guid.NewGuid(), Today, Later)).Code);
        Assert.Equal(4, SetsOf(v2.Content));
    }

    // @BR-f06b-phien-ban-giao-an-015: hôm nay 24/11, bản hiệu lực 24/11 (đã tới hạn) → không sửa được
    [Fact]
    public void BR015_A_pending_version_reaching_its_date_is_locked()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 24));

        Assert.Equal(PhaseStateCodes.VersionLocked, ErrorOf(() => Update(phase, v2, 5, today: D(11, 24))).Code);
        Assert.Equal(PhaseVersionStatus.Applied, v2.Status); // lệnh áp dụng bản tới hạn trước khi kiểm
    }

    // @BR-f06b-phien-ban-giao-an-026 @BR-f06b-phien-ban-giao-an-018: sửa bản chờ về y hệt Bản 1 → từ chối; sửa bản chờ không đổi Bản 1
    [Fact]
    public void BR026_Updating_back_to_the_previous_content_is_rejected_and_version_1_never_changes()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 28));

        Assert.Equal(PhaseStateCodes.VersionNoChange, ErrorOf(() => Update(phase, v2, 3)).Code);
        Update(phase, v2, 5);
        Assert.Equal((3, 5), (SetsOf(phase.Versions[0].Content), SetsOf(v2.Content)));
    }

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-017: tới ngày hiệu lực → áp dụng (bảng nội dung = bản đó); gọi lại không đổi gì
    [Fact]
    public void ADR003_A_due_version_is_applied_once()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 24));

        Assert.Null(phase.ApplyDueVersion(Today));
        Assert.True(phase.HasDueVersion(D(11, 24)));
        Assert.Same(v2, phase.ApplyDueVersion(D(11, 24)));
        Assert.Null(phase.ApplyDueVersion(D(11, 24)));

        Assert.Equal((PhaseVersionStatus.Applied, 4, false), (v2.Status, SetsOf(phase), phase.HasDueVersion(D(11, 24))));
    }

    // @BR-f06b-phien-ban-giao-an-016: kết thúc 26/11 khi còn bản chờ 28/11 → bản đó "chưa áp dụng", ngày 28/11 không dùng nó
    [Fact]
    public void BR016_Ending_marks_pending_versions_not_applied()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 28));

        phase.End(D(11, 26), "Hoàn thành phase");

        Assert.Equal(PhaseVersionStatus.NotApplied, v2.Status);
        Assert.Equal(1, phase.VersionOn(D(11, 28))!.Number);
        Assert.Equal(3, SetsOf(phase));
    }

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-024 (Task 5 sở hữu): kết thúc 26/11 mà bản 24/11 chưa kịp áp dụng → áp dụng trước
    [Fact]
    public void ADR003_Ending_first_applies_a_due_version()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 24));

        phase.End(D(11, 26), "Hoàn thành phase");

        Assert.Equal((PhaseVersionStatus.Applied, 4), (v2.Status, SetsOf(phase)));
    }
}
