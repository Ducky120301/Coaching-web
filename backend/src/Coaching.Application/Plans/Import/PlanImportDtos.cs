namespace Coaching.Application.Plans.Import;

/// <summary>@BR-f15-import-giao-an-claude-031: một vi phạm ràng buộc nội dung — <see cref="Phase"/> = chỉ số phase trong file (0..n-1).</summary>
public sealed record PlanImportViolationDto(int Phase, string Field, string Code, string Message);
