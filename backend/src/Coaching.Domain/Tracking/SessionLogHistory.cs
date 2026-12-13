namespace Coaching.Domain.Tracking;

/// <summary>Một set đã ghi trước đây của học viên (đọc từ SetLogs + SessionLogs).</summary>
public sealed record PastSet(Guid ExerciseId, DateOnly Date, int Position, decimal? Kg, int? Reps);

public sealed record PreviousSets(DateOnly Date, IReadOnlyList<PastSet> Sets);

/// <summary>Lần tập trước và volume của một bài trong nhật ký.</summary>
public static class SessionLogHistory
{
    /// <summary>
    /// @BR-f12-nhat-ky-checkin-025: các set của cùng bài thư viện ở ngày gần nhất trước <paramref name="before"/> có set của bài đó (mọi phase — nguồn
    /// <paramref name="sets"/> là mọi set của học viên).
    /// </summary>
    public static PreviousSets? Previous(Guid exerciseId, DateOnly before, IEnumerable<PastSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        var earlier = sets.Where(s => s.ExerciseId == exerciseId && s.Date < before).ToList();
        if (earlier.Count == 0)
            return null;
        var date = earlier.Max(s => s.Date);
        return new PreviousSets(date, earlier.Where(s => s.Date == date).OrderBy(s => s.Position).ToList());
    }

    /// <summary>@BR-f12-nhat-ky-checkin-026: tổng kg × reps các set đủ cả hai (cùng công thức F08 — ProgressMath).</summary>
    public static decimal Volume(SessionLog log, ExerciseLog exercise)
    {
        ArgumentNullException.ThrowIfNull(log);
        return ProgressMath.Volume(log.SetsOf(exercise));
    }
}
