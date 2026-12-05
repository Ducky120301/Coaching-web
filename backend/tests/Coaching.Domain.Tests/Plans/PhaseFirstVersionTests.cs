using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseFirstVersionTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 40, 0, TimeSpan.FromHours(7));
    private static readonly Guid Coach = Guid.NewGuid();

    // @BR-f06b-phien-ban-giao-an-021: phát hành và chạy ngay → Bản 1 đang áp dụng, hiệu lực ngày bắt đầu, lý do + tóm tắt "Phát hành ban đầu",
    // nội dung = nội dung lúc chuyển, người tạo / thời điểm do lệnh truyền
    [Fact]
    public void BR021_Publishing_into_running_creates_version_1()
    {
        var phase = PhaseFixtures.Publishable(Start);
        var content = phase.CaptureContent();

        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);

        var v1 = Assert.Single(phase.Versions);
        Assert.Equal((1, Start, PhaseVersionStatus.Applied, "Phát hành ban đầu"), (v1.Number, v1.EffectiveDate, v1.Status, v1.Reason));
        Assert.Equal(new[] { "Phát hành ban đầu" }, v1.Changes);
        Assert.True(v1.Content.SameAs(content));
        Assert.Equal((Coach, Now, phase.Id), (v1.CreatedByUserId!.Value, v1.CreatedAt, v1.PhaseId));
        Assert.Equal(v1.Id, phase.CurrentVersion!.Id);
        Assert.Null(phase.PendingVersion);
    }

    // @BR-f06b-phien-ban-giao-an-021: "Phát hành ngay" với ngày bắt đầu tương lai → Bản 1 hiệu lực hôm nay (ngày bắt đầu mới)
    [Fact]
    public void BR021_Start_today_gives_version_1_from_today()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));

        phase.Publish(Today, programHasRunning: false, startToday: true, Now, Coach);

        Assert.Equal(Today, Assert.Single(phase.Versions).EffectiveDate);
    }

    // @BR-f06b-phien-ban-giao-an-022: Nháp và Đã lên lịch chưa có phiên bản nào
    [Fact]
    public void BR022_Draft_and_scheduled_phases_have_no_version()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));
        Assert.Empty(phase.Versions);

        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);

        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        Assert.Empty(phase.Versions);
        Assert.Null(phase.CurrentVersion);
    }

    // @BR-f06b-phien-ban-giao-an-021: tự chạy (Hệ thống, actor null) → Bản 1 mang nội dung đã sửa lúc còn Đã lên lịch, hiệu lực ngày bắt đầu mới
    [Fact]
    public void BR021_Activation_creates_version_1_with_the_scheduled_edits()
    {
        var phase = PhaseFixtures.Publishable(Start);
        phase.Publish(new DateOnly(2026, 11, 8), programHasRunning: false, startToday: false);
        phase.UpdateInfo(new PhaseInfo("Phase 2 — đã sửa", phase.StartDate, phase.Weeks, phase.SessionsPerWeek, phase.Goal, phase.ScheduleNote));

        phase.Activate(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 10), Now);

        var v1 = Assert.Single(phase.Versions);
        Assert.Equal((new DateOnly(2026, 12, 10), (Guid?)null, "Phase 2 — đã sửa"), (v1.EffectiveDate, v1.CreatedByUserId, v1.Content.Name));
    }

    // @BR-f06b-phien-ban-giao-an-021: lệnh không truyền thời điểm (test F06a cũ) → 00:00 giờ Việt Nam của hôm nay
    [Fact]
    public void BR021_Missing_now_defaults_to_the_start_of_today_in_vietnam()
    {
        var phase = PhaseFixtures.Publishable(Start);

        phase.Publish(Today, programHasRunning: false, startToday: false);

        Assert.Equal(new DateTimeOffset(2026, 11, 23, 0, 0, 0, TimeSpan.FromHours(7)), Assert.Single(phase.Versions).CreatedAt);
    }

    // @BR-f06b-phien-ban-giao-an-017: chỉ có Bản 1 — trước ngày bắt đầu không có bản áp dụng; từ ngày bắt đầu trở đi là Bản 1; phase chưa chạy → null
    [Fact]
    public void BR017_Version_on_a_day_with_only_version_1()
    {
        var phase = PhaseFixtures.Publishable(Start);
        Assert.Null(phase.VersionOn(Start));

        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);

        Assert.Null(phase.VersionOn(Start.AddDays(-1)));
        Assert.Equal(1, phase.VersionOn(Start)!.Number);
        Assert.Equal(1, phase.VersionOn(new DateOnly(2026, 12, 20))!.Number);
    }

    // @BR-f06b-phien-ban-giao-an-025 (Task 5 sở hữu): chưa có phiên bản → nội dung hiện tại; có Bản 1 → nội dung Bản 1
    [Fact]
    public void BR025_Latest_content_falls_back_to_the_current_content()
    {
        var phase = PhaseFixtures.Publishable(Start);
        Assert.True(phase.LatestContent().SameAs(phase.CaptureContent()));

        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);

        Assert.Same(phase.Versions[0].Content, phase.LatestContent());
    }
}
