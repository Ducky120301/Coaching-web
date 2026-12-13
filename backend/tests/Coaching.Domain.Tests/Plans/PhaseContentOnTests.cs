using Coaching.Domain.Plans;
using static Coaching.Domain.Tests.Tracking.StudentPlanFixtures;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F11: nội dung một ngày theo phiên bản có hiệu lực ngày đó (Phase 1 từ thứ Hai 30/11/2026, Legs thứ Năm).</summary>
public sealed class PhaseContentOnTests
{
    private const int Thursday = 3;

    private static ActivityTargets Steps(decimal from, decimal to) =>
        new(new ActivityTarget(TargetKind.Range, from, to), null, null, null, null);

    // @BR-f11-hom-nay-lich-dinh-duong-005: bản 2 chờ hiệu lực từ thứ Năm 03/12 (tạo hôm 30/11) → 02/12 theo bản 1, từ 03/12 theo bản 2 (buổi + chỉ tiêu)
    [Fact]
    public void BR005_Each_day_uses_the_version_effective_that_day()
    {
        var phase = Running();
        Version(phase, D(12, 3), c => Rename(c, Thursday, "Lower") with { Targets = Steps(10_000m, 12_000m) }, today: D(11, 30));

        Assert.Equal("Legs", phase.ContentOn(D(12, 2)).SessionAt(Thursday)!.Name);
        Assert.Equal("Lower", phase.ContentOn(D(12, 3)).SessionAt(Thursday)!.Name);
        Assert.Null(phase.ContentOn(D(12, 2)).Targets.Steps);
        Assert.Equal(new ActivityTarget(TargetKind.Range, 10_000m, 12_000m), phase.ContentOn(D(12, 10)).Targets.Steps);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005: hôm nay 24/11, bản 2 hiệu lực từ 24/11 → 24/11 theo bản 2; 23/11 (kể cả 23:59 giờ VN — handler truyền
    // IClock.Today) vẫn theo bản 1
    [Fact]
    public void BR005_Version_applies_from_its_effective_day_not_before()
    {
        var phase = Running(D(11, 16), weeks: 4); // weeks: chọn overload lịch Push/Pull/Legs/Upper (không phải overload params)
        Version(phase, D(11, 24), c => c with { Targets = Steps(10_000m, 12_000m) }, today: D(11, 23));

        Assert.Null(phase.ContentOn(D(11, 23)).Targets.Steps);
        Assert.Equal(10_000m, phase.ContentOn(D(11, 24)).Targets.Steps!.From);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005: bản đã huỷ không làm đổi buổi học viên thấy
    [Fact]
    public void BR005_Cancelled_version_never_changes_the_day()
    {
        var phase = Running();
        var v2 = Version(phase, D(12, 3), c => Rename(c, Thursday, "Lower"), today: D(11, 30));
        phase.CancelPendingVersion(v2.Id, D(11, 30), Now(D(11, 30)));

        Assert.Equal("Legs", phase.ContentOn(D(12, 3)).SessionAt(Thursday)!.Name);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005: phase kết thúc trước ngày hiệu lực → bản chờ "không áp dụng", không bao giờ là nội dung của ngày nào
    [Fact]
    public void BR005_Version_not_applied_after_end_never_changes_the_day()
    {
        var phase = Running();
        Version(phase, D(12, 10), c => Rename(c, Thursday, "Lower"), today: D(11, 30));
        phase.End(D(12, 5), "Đạt mục tiêu");

        Assert.Equal("Legs", phase.ContentOn(D(12, 10)).SessionAt(Thursday)!.Name);
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-001: phase chưa có phiên bản → nội dung hiện tại; thứ không có buổi → null
    [Fact]
    public void ADR001_Phase_without_versions_uses_current_content()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(12, 7), 4, 1, "Phase 2"), ("Push", 0, 1));

        Assert.True(phase.ContentOn(D(12, 8)).SameAs(phase.CaptureContent()));
        Assert.Equal("Push", phase.ContentOn(D(12, 8)).SessionAt(0)!.Name);
        Assert.Null(phase.ContentOn(D(12, 8)).SessionAt(2));
    }
}
