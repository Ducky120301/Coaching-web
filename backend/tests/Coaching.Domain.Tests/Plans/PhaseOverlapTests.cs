using System.Globalization;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseOverlapTests
{
    // Phase mẫu của PhaseTests: bắt đầu 10/11/2026, 4 tuần → 10/11–07/12
    private static Phase Draft() => PhaseTests.Draft();

    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);

    // @BR-f05a-phase-buoi-tap-008: hai khoảng ngày chung ít nhất một ngày (tính cả ngày đầu và ngày cuối) là chồng
    [Theory]
    [InlineData("2026-12-05", "2026-12-20")] // bắt đầu trước ngày kết thúc 07/12 (living doc: 05/12)
    [InlineData("2026-12-07", "2026-12-07")] // đúng ngày kết thúc
    [InlineData("2026-11-01", "2026-11-10")] // kết thúc đúng ngày bắt đầu
    [InlineData("2026-11-12", "2026-11-20")] // nằm trong
    [InlineData("2026-11-01", "2026-12-31")] // bao trùm
    public void BR008_Ranges_sharing_a_day_overlap(string from, string to) =>
        Assert.True(Draft().OverlapsWith(D(from), D(to)));

    // @BR-f05a-phase-buoi-tap-008: liền kề (không chung ngày nào) thì không chồng — living doc: bắt đầu 08/12 sau phase kết thúc 07/12
    [Theory]
    [InlineData("2026-12-08", "2026-12-31")]
    [InlineData("2026-10-01", "2026-11-09")]
    public void BR008_Adjacent_ranges_do_not_overlap(string from, string to) =>
        Assert.False(Draft().OverlapsWith(D(from), D(to)));
}
