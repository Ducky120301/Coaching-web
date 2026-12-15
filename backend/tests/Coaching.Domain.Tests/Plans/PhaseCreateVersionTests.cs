using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>"Hôm nay" 23/11/2026; phase 2 Đang chạy từ 10/11, 4 tuần (kết thúc dự kiến 07/12), 5 buổi mỗi buổi 1 bài "Bench press" 3 set.</summary>
public sealed class PhaseCreateVersionTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 40, 0, TimeSpan.FromHours(7));
    private static readonly Guid Coach = Guid.NewGuid();

    private static DomainException ErrorOf(Action action) => Assert.Throws<DomainException>(action);

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static Phase Running(DateOnly? publishedOn = null)
    {
        var phase = PhaseFixtures.Publishable(Start, name: "Phase 2");
        phase.Publish(publishedOn ?? Today, programHasRunning: false, startToday: false, Now, Coach);
        return phase;
    }

    /// <summary>Phase Đang chạy từ trước v0.10.0: chưa có phiên bản nào (OQ-T3).</summary>
    private static Phase RunningWithoutVersions()
    {
        var phase = PhaseFixtures.Publishable(Start, name: "Phase 2");
        typeof(Phase).GetProperty(nameof(Phase.Status))!.SetValue(phase, PhaseStatus.Running);
        Assert.Empty(phase.Versions);
        return phase;
    }

    private static PhaseContent WithSets(PhaseContent c, int sets) =>
        c with
        {
            Sessions = [c.Sessions[0] with { Exercises = [c.Sessions[0].Exercises[0] with { Dose = c.Sessions[0].Exercises[0].Dose with { Sets = sets } }] },
                .. c.Sessions.Skip(1)],
        };

    private static PhaseVersion Create(Phase phase, DateOnly effective, int sets = 4, string? reason = "vai trái mỏi", DateOnly? today = null) =>
        phase.CreateVersion(WithSets(phase.CaptureContent(), sets), effective, reason, today ?? Today, Coach, Now);

    private static int SetsOf(PhaseContent c) => c.Sessions[0].Exercises[0].Dose.Sets;

    private static int SetsOf(Phase p) => p.Sessions[0].Exercises[0].Dose.Sets;

    // @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-018: phiên bản hiệu lực 24/11 → Bản 2 chờ (4 set); hôm nay phase vẫn 3 set
    [Fact]
    public void BR001_A_version_for_tomorrow_waits_and_leaves_today_unchanged()
    {
        var phase = Running();

        var v2 = Create(phase, D(11, 24));

        Assert.Equal((2, PhaseVersionStatus.Pending, D(11, 24)), (v2.Number, v2.Status, v2.EffectiveDate));
        Assert.Equal((4, 3), (SetsOf(v2.Content), SetsOf(phase)));
        Assert.Equal(v2.Id, phase.PendingVersion!.Id);
        Assert.Equal(3, SetsOf(phase.Versions[0].Content));
    }

    // @BR-f06b-phien-ban-giao-an-002: tên, mục tiêu, ghi chú lịch tuần đổi được qua phiên bản (phase đổi khi bản áp dụng)
    [Fact]
    public void BR002_Name_goal_and_schedule_note_change_through_a_version()
    {
        var phase = Running();
        var content = phase.CaptureContent() with { Name = "Phase 2 — giảm tải", Goal = "Giữ sức, giảm tải vai", ScheduleNote = "Tuần 3 nghỉ vai" };

        var v2 = phase.CreateVersion(content, D(11, 24), "vai trái mỏi", Today, Coach, Now);

        Assert.Equal(("Phase 2 — giảm tải", "Giữ sức, giảm tải vai", "Tuần 3 nghỉ vai"), (v2.Content.Name, v2.Content.Goal, v2.Content.ScheduleNote));
        Assert.Equal("Phase 2", phase.Name);
    }

    // @BR-f06b-phien-ban-giao-an-004: Nháp, Đã lên lịch, Kết thúc → phase.version_not_running
    [Fact]
    public void BR004_Only_a_running_phase_takes_versions()
    {
        var draft = PhaseFixtures.Publishable(Start);
        var scheduled = PhaseFixtures.Publishable(D(12, 8));
        scheduled.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);
        var ended = Running();
        ended.End(Today, "Hoàn thành phase");

        foreach (var phase in new[] { draft, scheduled, ended })
            Assert.Equal(PhaseStateCodes.VersionNotRunning, ErrorOf(() => Create(phase, D(11, 24))).Code);
    }

    // @BR-f06b-phien-ban-giao-an-006: lý do bắt buộc, không rỗng sau trim, tối đa 500 ký tự; bị từ chối thì không thêm phiên bản
    [Theory]
    [InlineData(null, PhaseStateCodes.VersionReasonRequired)]
    [InlineData("", PhaseStateCodes.VersionReasonRequired)]
    [InlineData("   ", PhaseStateCodes.VersionReasonRequired)]
    public void BR006_A_version_needs_a_reason(string? reason, string code)
    {
        var phase = Running();

        Assert.Equal(code, ErrorOf(() => Create(phase, D(11, 24), reason: reason)).Code);
        Assert.Single(phase.Versions);
    }

    [Fact]
    public void BR006_Reason_is_trimmed_and_at_most_500_characters()
    {
        var phase = Running();

        Assert.Equal(PhaseStateCodes.VersionReasonTooLong, ErrorOf(() => Create(phase, D(11, 24), reason: new string('a', 501))).Code);
        Assert.Equal("vai trái mỏi", Create(phase, D(11, 24), reason: "  vai trái mỏi  ").Reason);
    }

    // @BR-f06b-phien-ban-giao-an-007: người tạo và thời điểm do lệnh truyền (coach đang thực hiện, đồng hồ hệ thống)
    [Fact]
    public void BR007_Creator_and_time_come_from_the_command()
    {
        var v2 = Create(Running(), D(11, 24));

        Assert.Equal((Coach, Now), (v2.CreatedByUserId!.Value, v2.CreatedAt));
    }

    // @BR-f06b-phien-ban-giao-an-008: không sớm hơn hôm nay; hiệu lực hôm nay → đang áp dụng ngay (bảng nội dung đổi), Bản 1 thành bản cũ
    [Fact]
    public void BR008_Effective_date_is_today_or_later_and_today_applies_now()
    {
        var phase = Running();
        Assert.Equal(PhaseStateCodes.VersionEffectivePast, ErrorOf(() => Create(phase, D(11, 22))).Code);

        var v2 = Create(phase, Today);

        Assert.Equal(PhaseVersionStatus.Applied, v2.Status);
        Assert.Equal(4, SetsOf(phase));
        Assert.Equal(v2.Id, phase.CurrentVersion!.Id);
        Assert.Equal(v2.Id, phase.VersionOn(Today)!.Id);
    }

    // @BR-f06b-phien-ban-giao-an-009: không muộn hơn ngày kết thúc dự kiến 07/12
    [Fact]
    public void BR009_Effective_date_is_at_most_the_planned_end()
    {
        var phase = Running();

        Assert.Equal(PhaseStateCodes.VersionEffectiveAfterEnd, ErrorOf(() => Create(phase, D(12, 8))).Code);
        Assert.Equal(D(12, 7), Create(phase, D(12, 7)).EffectiveDate);
    }

    // @BR-f06b-phien-ban-giao-an-010: phase đã qua ngày kết thúc dự kiến (hôm nay 09/12) chỉ nhận hiệu lực hôm nay
    [Fact]
    public void BR010_An_overdue_phase_only_takes_today()
    {
        var phase = Running(publishedOn: D(12, 9));

        Assert.Equal(PhaseStateCodes.VersionEffectiveOverdueTodayOnly, ErrorOf(() => Create(phase, D(12, 10), today: D(12, 9))).Code);
        Assert.Equal(PhaseVersionStatus.Applied, Create(phase, D(12, 9), today: D(12, 9)).Status);
    }

    // @BR-f06b-phien-ban-giao-an-011: hai phiên bản còn hiệu lực không cùng ngày (kể cả ngày hôm nay đã áp dụng)
    [Fact]
    public void BR011_Two_versions_never_share_an_effective_date()
    {
        var pending = Running();
        Create(pending, D(11, 24));
        Assert.Equal(PhaseStateCodes.VersionDateTaken, ErrorOf(() => Create(pending, D(11, 24), sets: 5)).Code);

        var applied = Running();
        Create(applied, Today);
        Assert.Equal(PhaseStateCodes.VersionDateTaken, ErrorOf(() => Create(applied, Today, sets: 5)).Code);
        Assert.Equal(2, applied.Versions.Count);
    }

    // @BR-f06b-phien-ban-giao-an-012: tối đa một bản chờ; bản đã áp dụng hôm nay không tính là bản chờ
    [Fact]
    public void BR012_At_most_one_pending_version()
    {
        var phase = Running();
        Create(phase, D(11, 28));
        Assert.Equal(PhaseStateCodes.VersionPendingExists, ErrorOf(() => Create(phase, D(12, 1), sets: 5)).Code);

        var other = Running();
        Create(other, Today);
        Assert.Equal((3, PhaseVersionStatus.Pending), (Create(other, D(11, 28), sets: 5).Number, other.PendingVersion!.Status));
    }

    // @BR-f06b-phien-ban-giao-an-026: nội dung y hệt bản liền trước → phase.version_no_change, không thêm phiên bản
    [Fact]
    public void BR026_A_version_must_differ_from_the_previous_one()
    {
        var phase = Running();

        Assert.Equal(PhaseStateCodes.VersionNoChange,
            ErrorOf(() => phase.CreateVersion(phase.CaptureContent(), D(11, 24), "ghi mốc", Today, Coach, Now)).Code);
        Assert.Single(phase.Versions);
    }

    // @BR-f06b-phien-ban-giao-an-019 @ADR-f06b-phien-ban-giao-an-006: tóm tắt so với bản liền trước, tính lúc tạo
    [Fact]
    public void BR019_Summary_lists_changes_against_the_previous_version()
    {
        var phase = Running();
        var content = WithSets(phase.CaptureContent(), 4) with { Name = "Phase 2 — giảm tải" };

        var v2 = phase.CreateVersion(content, D(11, 24), "vai trái mỏi", Today, Coach, Now);

        Assert.Equal(new[] { "Đổi tên phase", "Bench press: 3 → 4 set" }, v2.Changes);
    }

    // @BR-f06b-phien-ban-giao-an-017: Bản 1 từ 10/11, Bản 2 từ 24/11 → 23/11 dùng Bản 1, 24/11 trở đi dùng Bản 2; Bản 2 hiệu lực hôm nay → hôm nay dùng Bản 2
    [Fact]
    public void BR017_Each_day_uses_the_latest_version_not_after_it()
    {
        var phase = Running();
        Create(phase, D(11, 24));

        Assert.Equal((1, 2, 2), (phase.VersionOn(D(11, 23))!.Number, phase.VersionOn(D(11, 24))!.Number, phase.VersionOn(D(11, 30))!.Number));
        var today = Running();
        Create(today, Today);
        Assert.Equal(2, today.VersionOn(Today)!.Number);
    }

    // @BR-f06b-phien-ban-giao-an-018 @ADR-f06b-phien-ban-giao-an-002: áp dụng phiên bản không đổi bản chụp Bản 1; dòng cùng Id được dùng lại (EF cập nhật tại chỗ)
    [Fact]
    public void BR018_Applying_a_version_keeps_version_1_and_reuses_rows()
    {
        var phase = Running();
        var sessionId = phase.Sessions[0].Id;
        var rowId = phase.Sessions[0].Exercises[0].Id;

        Create(phase, Today);

        Assert.Equal(3, SetsOf(phase.Versions[0].Content));
        Assert.Equal((sessionId, rowId), (phase.Sessions[0].Id, phase.Sessions[0].Exercises[0].Id));
    }

    // @BR-f06b-phien-ban-giao-an-001 OQ-T3: phase Đang chạy chưa có phiên bản → Bản 1 (Hệ thống, hiệu lực ngày bắt đầu) rồi Bản 2
    [Fact]
    public void OQT3_A_running_phase_without_versions_gets_version_1_then_version_2()
    {
        var phase = RunningWithoutVersions();

        var v2 = Create(phase, D(11, 24));

        Assert.Equal(new[] { 1, 2 }, phase.Versions.Select(v => v.Number));
        Assert.Equal((Start, null, 3), (phase.Versions[0].EffectiveDate, phase.Versions[0].CreatedByUserId, SetsOf(phase.Versions[0].Content)));
        Assert.Equal((2, PhaseVersionStatus.Pending), (v2.Number, v2.Status));
    }

    // @BR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-011
    // @BR-f06b-phien-ban-giao-an-026: kiểm hết rồi mới ghi — phase chưa có phiên bản mà bị từ chối thì không để lại Bản 1 nào
    [Fact]
    public void A_rejected_create_on_a_phase_without_versions_leaves_no_trace()
    {
        var phase = RunningWithoutVersions();
        var same = phase.CaptureContent();
        var changed = WithSets(same, 4);

        var rejections = new (Action Act, string Code)[]
        {
            (() => phase.CreateVersion(changed, D(11, 24), "  ", Today, Coach, Now), PhaseStateCodes.VersionReasonRequired),
            (() => phase.CreateVersion(changed, D(11, 22), "x", Today, Coach, Now), PhaseStateCodes.VersionEffectivePast),
            (() => phase.CreateVersion(changed, D(12, 8), "x", Today, Coach, Now), PhaseStateCodes.VersionEffectiveAfterEnd),
            (() => phase.CreateVersion(same, D(11, 24), "x", Today, Coach, Now), PhaseStateCodes.VersionNoChange),
            (() => phase.CreateVersion(changed, Start, "x", Start, Coach, Now), PhaseStateCodes.VersionDateTaken),
        };

        foreach (var (act, code) in rejections)
        {
            Assert.Equal(code, ErrorOf(act).Code);
            Assert.Empty(phase.Versions);
        }
    }
    // BUG-04 @BR-f06b-phien-ban-giao-an-004 @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010:
    // AD06 chỉ gợi ý "Cập nhật giáo án từ tuần n+1" khi phase nhận được phiên bản hiệu lực từ ngày đó
    [Fact]
    public void BR004_AcceptsVersionFrom_only_a_valid_date_of_a_running_phase()
    {
        var phase = Running();

        Assert.True(phase.AcceptsVersionFrom(D(11, 24), Today));
        Assert.True(phase.AcceptsVersionFrom(Today, Today));
        Assert.False(phase.AcceptsVersionFrom(D(11, 22), Today)); // trước hôm nay
        Assert.False(phase.AcceptsVersionFrom(D(12, 8), Today)); // sau ngày kết thúc dự kiến 07/12
        Assert.True(phase.AcceptsVersionFrom(D(12, 10), D(12, 10))); // quá hạn: chỉ hôm nay
        Assert.False(phase.AcceptsVersionFrom(D(12, 11), D(12, 10)));

        phase.End(D(12, 4), "Hoàn thành phase");
        Assert.False(phase.AcceptsVersionFrom(D(12, 5), D(12, 4)));
    }
}
