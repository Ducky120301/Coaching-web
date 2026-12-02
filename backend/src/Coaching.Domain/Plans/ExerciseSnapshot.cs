namespace Coaching.Domain.Plans;

/// <summary>
/// @BR-f05a-phase-buoi-tap-032 @ADR-f05a-phase-buoi-tap-005: bản chụp bài thư viện lúc thêm vào buổi (tên, nhóm cơ, dụng cụ, link video).
/// Sửa/đổi tên/ẩn bài trong thư viện không đổi bản chụp.
/// </summary>
public sealed record ExerciseSnapshot(string Name, string MuscleGroup, string Equipment, string? VideoUrl);
