namespace Coaching.Domain.Tracking;

/// <summary>
/// NFR-f08-dashboard-tien-do-004: MỘT cách tính cho buổi hoàn thành, trung bình check-in, volume và thay đổi giữa hai phase — tiến độ, so sánh phase
/// (và trang Tiến độ học viên HV07 về sau) đều gọi lớp này.
/// </summary>
public static class ProgressMath
{
    /// <summary>@BR-f08-dashboard-tien-do-018: chỉ nhật ký Hoàn thành.</summary>
    public static int Completed(IEnumerable<SessionLog> logs)
    {
        ArgumentNullException.ThrowIfNull(logs);
        return logs.Count(l => l.Status == SessionLogStatus.Completed);
    }

    /// <summary>@BR-f08-dashboard-tien-do-020: trung bình trên các ngày có giá trị (0 hợp lệ); không có ngày nào → null ("—"). Làm tròn 2 chữ số.</summary>
    public static decimal? Average(IEnumerable<decimal> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var list = values.ToList();
        return list.Count == 0 ? null : Math.Round(list.Sum() / list.Count, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>@BR-f08-dashboard-tien-do-021: kg × reps khi có đủ cả hai; thiếu một → không tính.</summary>
    public static decimal? SetVolume(decimal? kg, int? reps) => kg is { } k && reps is { } r ? k * r : null;

    /// <summary>@BR-f08-dashboard-tien-do-021: tổng volume các set đủ kg và reps.</summary>
    public static decimal Volume(IEnumerable<SetLog> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        return sets.Sum(s => SetVolume(s.Kg, s.Reps) ?? 0m);
    }

    /// <summary>@BR-f08-dashboard-tien-do-027: chênh lệch tuyệt đối (sau − trước); một bên không có trung bình → null.</summary>
    public static decimal? Difference(decimal? previous, decimal? current) => previous is { } p && current is { } c ? c - p : null;

    /// <summary>
    /// @BR-f08-dashboard-tien-do-022 @BR-f08-dashboard-tien-do-027: % thay đổi volume, chỉ khi cả hai bên có volume &gt; 0; làm tròn 1 chữ số.
    /// </summary>
    public static decimal? VolumeChangePercent(decimal previous, decimal current) =>
        previous > 0m && current > 0m ? Math.Round((current - previous) / previous * 100m, 1, MidpointRounding.AwayFromZero) : null;
}
