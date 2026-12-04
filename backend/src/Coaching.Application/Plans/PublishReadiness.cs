using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-006: mục đạt + cảnh báo KHÔNG chặn phát hành (BR-f06a-phat-hanh-vong-doi-008 … 011). Video xét theo thư viện
/// hiện tại (OQ-02 đề xuất a): bài còn trong thư viện (kể cả đang ẩn) → Exercise.VideoUrl; bài không còn → bản chụp. Một truy vấn thư viện
/// cho mọi bài của phase (NFR-f06a-phat-hanh-vong-doi-006).
/// </summary>
internal sealed class PublishReadiness
{
    private static readonly (CheckInMetric Metric, string Label)[] MetricLabels =
    [
        (CheckInMetric.Steps, "bước"),
        (CheckInMetric.Sleep, "ngủ"),
        (CheckInMetric.Weight, "cân nặng"),
        (CheckInMetric.Adherence, "tuân thủ"),
        (CheckInMetric.Waist, "vòng eo"),
    ];

    private readonly IReadOnlyDictionary<Guid, Exercise> _library;

    private PublishReadiness(IReadOnlyDictionary<Guid, Exercise> library, IReadOnlyList<PublishCheckItemDto> items)
    {
        _library = library;
        Items = items;
    }

    /// <summary>Theo thứ tự hiển thị của prototype: lịch, thực đơn, check-in, rồi mỗi bài thiếu video (theo thứ tự xuất hiện).</summary>
    public IReadOnlyList<PublishCheckItemDto> Items { get; }

    /// <summary>@ADR-f06a-phat-hanh-vong-doi-006: video hiện tại của bài trong thư viện; null = bài không còn hoặc chưa có video.</summary>
    public string? LibraryVideo(Guid exerciseId) => _library.TryGetValue(exerciseId, out var exercise) ? exercise.VideoUrl : null;

    public static async Task<PublishReadiness> LoadAsync(IExerciseRepository exercises, Guid coachId, Phase phase, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(exercises);
        ArgumentNullException.ThrowIfNull(phase);

        var sessions = phase.Sessions; // theo Position
        var rows = sessions.SelectMany(s => s.Exercises).ToList();
        var library = (await exercises.ListByIdsAsync(coachId, rows.Select(r => r.ExerciseId).Distinct().ToList(), ct))
            .ToDictionary(e => e.Id);
        var items = new List<PublishCheckItemDto>();

        // @BR-f06a-phat-hanh-vong-doi-009: số buổi đã xếp thứ khác số buổi mỗi tuần đã khai báo → cảnh báo, không chặn
        var scheduled = sessions.Count(s => s.Weekday is not null);
        if (scheduled > 0)
            items.Add(scheduled == phase.SessionsPerWeek
                ? Ok(PublishCheckCodes.ScheduleOk, $"Lịch đủ {phase.SessionsPerWeek} buổi mỗi tuần, {phase.Weeks} tuần")
                : Warn(PublishCheckCodes.SessionsMismatch, $"Lịch mới xếp {scheduled}/{phase.SessionsPerWeek} buổi mỗi tuần"));

        // @BR-f06a-phat-hanh-vong-doi-010 (OQ-03): thực đơn không có món nào → cảnh báo, không chặn
        var meals = phase.Meals;
        items.Add(meals.Any(m => m.Items.Count > 0)
            ? Ok(PublishCheckCodes.MenuOk, $"Thực đơn {meals.Count} bữa")
            : Warn(PublishCheckCodes.MenuEmpty, "Thực đơn chưa có món nào"));

        // @BR-f06a-phat-hanh-vong-doi-011: không theo dõi chỉ số check-in nào → cảnh báo, không chặn
        items.Add(phase.CheckInMetrics == CheckInMetric.None
            ? Warn(PublishCheckCodes.CheckInNone, "Chưa theo dõi chỉ số check-in nào")
            : Ok(PublishCheckCodes.CheckInOk, $"Chỉ tiêu check-in: {Labels(phase.CheckInMetrics)}"));

        // @BR-f06a-phat-hanh-vong-doi-008: một cảnh báo cho mỗi bài (bài lặp ở nhiều buổi → một cảnh báo)
        foreach (var group in rows.GroupBy(r => r.ExerciseId))
        {
            var first = group.First();
            var current = library.GetValueOrDefault(first.ExerciseId);
            var video = current is not null ? current.VideoUrl : first.Snapshot.VideoUrl;
            if (video is null)
                items.Add(new PublishCheckItemDto(PublishCheckLevels.Warn, PublishCheckCodes.ExerciseWithoutVideo,
                    $"{current?.Name ?? first.Snapshot.Name} chưa có video mẫu.", [], first.ExerciseId));
        }

        return new PublishReadiness(library, items);
    }

    private static PublishCheckItemDto Ok(string code, string text) => new(PublishCheckLevels.Ok, code, text, [], null);

    private static PublishCheckItemDto Warn(string code, string text) => new(PublishCheckLevels.Warn, code, text, [], null);

    private static string Labels(CheckInMetric metrics) =>
        string.Join(", ", MetricLabels.Where(m => metrics.HasFlag(m.Metric)).Select(m => m.Label));
}
