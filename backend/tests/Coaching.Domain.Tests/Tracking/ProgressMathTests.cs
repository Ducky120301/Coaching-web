using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ProgressMathTests
{
    private static readonly Guid Exercise = Guid.NewGuid();
    private static readonly DateTimeOffset At = new(2026, 11, 3, 19, 0, 0, TimeSpan.FromHours(7));

    private static SessionLog Log(SessionLogStatus status, params SetEntry[] sets) =>
        SessionLog.Record(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 11, 3), "Push", status, sets, At);

    // @BR-f08-dashboard-tien-do-018: chỉ nhật ký Hoàn thành
    [Fact]
    public void BR018_Only_completed_logs_count()
    {
        SessionLog[] logs =
        [
            Log(SessionLogStatus.Completed), Log(SessionLogStatus.Completed), Log(SessionLogStatus.Completed),
            Log(SessionLogStatus.Draft), Log(SessionLogStatus.Skipped),
        ];

        Assert.Equal(3, ProgressMath.Completed(logs));
    }

    // @BR-f08-dashboard-tien-do-020: trung bình chỉ trên ngày có giá trị, 0 hợp lệ, không ngày nào → không có trung bình
    [Fact]
    public void BR020_Average_uses_only_days_with_values_and_zero_is_a_value()
    {
        Assert.Equal(72.7m, ProgressMath.Average([72.5m, 72.8m, 72.6m, 72.9m, 72.7m]));
        Assert.Equal(6666.67m, ProgressMath.Average([10000m, 10000m, 0m]));
        Assert.Null(ProgressMath.Average([]));
    }

    // @BR-f08-dashboard-tien-do-021: set đủ kg và reps; 0 kg cộng 0; thiếu reps không tính
    [Fact]
    public void BR021_Volume_counts_sets_with_both_kg_and_reps()
    {
        var log = Log(SessionLogStatus.Completed,
            new SetEntry(Exercise, "Incline DB press", 26m, 10), new SetEntry(Exercise, "Incline DB press", 26m, 10),
            new SetEntry(Exercise, "Incline DB press", 26m, 10), new SetEntry(Exercise, "Incline DB press", 0m, 12),
            new SetEntry(Exercise, "Incline DB press", 26m, null));

        Assert.Equal(780m, ProgressMath.Volume(log.Sets));
        Assert.Null(ProgressMath.SetVolume(26m, null));
        Assert.Equal(0m, ProgressMath.SetVolume(0m, 12));
    }

    // @BR-f08-dashboard-tien-do-022: % thay đổi chỉ khi cả hai bên có volume > 0
    [Fact]
    public void BR022_Volume_change_needs_volume_on_both_sides()
    {
        Assert.Equal(4.7m, ProgressMath.VolumeChangePercent(620m, 649m));
        Assert.Equal(10.7m, ProgressMath.VolumeChangePercent(1480m, 1638m));
        Assert.Null(ProgressMath.VolumeChangePercent(0m, 649m));
        Assert.Null(ProgressMath.VolumeChangePercent(620m, 0m));
    }

    // @BR-f08-dashboard-tien-do-027 (dùng ở Task 6): chênh lệch tuyệt đối; một bên không có trung bình → không có thay đổi
    [Fact]
    public void BR027_Difference_is_absolute_and_needs_both_averages()
    {
        Assert.Equal(-0.8m, ProgressMath.Difference(73.4m, 72.6m));
        Assert.Equal(830m, ProgressMath.Difference(9400m, 10230m));
        Assert.Null(ProgressMath.Difference(null, 7m));
    }
}
