using System.Text.Json;
using System.Text.Json.Serialization;
using Coaching.Domain.Tracking;

namespace Coaching.Infrastructure.Persistence;

/// <summary>@ADR-f09-review-tuan-001 @ADR-f09-review-tuan-004: JSON cột Videos / ExerciseComments / Items / Snapshot — cùng tuỳ chọn PhaseVersionConfiguration.</summary>
internal static class ReviewJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    private sealed record StoredVideo(Guid ExerciseId, string ExerciseName, string Url, LinkMark Mark);

    public static string Videos(IReadOnlyList<ReviewVideo> videos) =>
        JsonSerializer.Serialize(videos.Select(v => new StoredVideo(v.ExerciseId, v.ExerciseName, v.Link.Url, v.Mark)).ToList(), Options);

    public static IReadOnlyList<ReviewVideo> Videos(string json) =>
        (JsonSerializer.Deserialize<List<StoredVideo>>(json, Options) ?? [])
            .Select(v => new ReviewVideo(v.ExerciseId, v.ExerciseName, DriveLink.Parse(v.Url), v.Mark)).ToList();

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)!;
}
