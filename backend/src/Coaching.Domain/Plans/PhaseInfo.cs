namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-001: thông tin chung của phase (tạo và lưu nháp dùng chung). null = coach chưa nhập —
/// <see cref="Phase.UpdateInfo"/> báo lỗi theo mã.
/// </summary>
public sealed record PhaseInfo(string? Name, DateOnly? StartDate, int? Weeks, int? SessionsPerWeek, string? Goal, string? ScheduleNote);
