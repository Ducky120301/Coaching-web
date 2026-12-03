using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @ADR-f05c-nhan-ban-phase-004 @ADR-f05c-nhan-ban-phase-005: tìm phase nguồn để nhân bản — 2 truy vấn chỉ-đọc (phase của coach,
/// học viên của coach) rồi ghép theo StudentId và lọc trong bộ nhớ bằng <see cref="SearchText"/>.
/// </summary>
public sealed class SearchPhasesHandler(CurrentCoach currentCoach, IPhaseRepository phases, IStudentRepository students)
{
    public async Task<Result<IReadOnlyList<PhaseSearchItemDto>>> HandleAsync(string? q, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-002: mọi phase, mọi trạng thái phase, học viên ở mọi trạng thái
        // coaching — không lọc trạng thái nào. NFR-f05c-nhan-ban-phase-003: cả hai truy vấn lọc theo coach đang đăng nhập.
        var names = (await students.ListAsync(coach.Id, string.Empty, ct)).ToDictionary(s => s.Id, s => s.FullName);
        var all = await phases.ListByCoachAsync(coach.Id, ct);

        // @BR-f05c-nhan-ban-phase-003: tên phase HOẶC tên học viên chứa từ khoá, không phân biệt hoa thường và dấu ("đ" = "d");
        // không dùng email hay tên buổi. Từ khoá trống/chỉ khoảng trắng = mọi phase (OQ-03).
        var key = SearchText.Normalize(q);
        var items = all
            .Where(p => names.ContainsKey(p.StudentId))
            .Select(p => (Phase: p, StudentName: names[p.StudentId]))
            .Where(x => key.Length == 0
                || SearchText.Normalize(x.Phase.Name).Contains(key, StringComparison.Ordinal)
                || SearchText.Normalize(x.StudentName).Contains(key, StringComparison.Ordinal))
            // @ADR-f05c-nhan-ban-phase-005: ngày bắt đầu giảm dần, rồi tên học viên, tên phase, PhaseId; không phân trang
            .OrderByDescending(x => x.Phase.StartDate)
            .ThenBy(x => x.StudentName, StringComparer.Ordinal)
            .ThenBy(x => x.Phase.Name, StringComparer.Ordinal)
            .ThenBy(x => x.Phase.Id)
            .Select(x => new PhaseSearchItemDto(x.Phase.Id, x.Phase.Name, x.Phase.Status.ToString(), x.Phase.StartDate,
                x.Phase.EndDate, x.Phase.Weeks, x.Phase.StudentId, x.StudentName))
            .ToList();
        return Result<IReadOnlyList<PhaseSearchItemDto>>.Success(items);
    }
}
