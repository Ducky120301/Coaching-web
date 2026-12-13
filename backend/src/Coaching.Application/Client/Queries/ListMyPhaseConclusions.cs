using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @ADR-f10-chuyen-phase-007 @BR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-005: DTO riêng phía học viên — chỉ tên phase, ngày bắt đầu, ngày kết thúc thực
/// tế, kết luận mới nhất; KHÔNG có lý do và mục tiêu phase tiếp theo (ghi chú nội bộ của coach).
/// </summary>
public sealed record MyPhaseConclusionDto(string PhaseName, DateOnly StartDate, DateOnly EndedOn, string Conclusion);

/// <summary>@ADR-f10-chuyen-phase-007: GET /api/client/me/phase-conclusions — lọc theo học viên trong token (không nhận StudentId từ request).</summary>
public sealed class ListMyPhaseConclusionsHandler(IStudentRepository students, IPhaseRepository phases, ICurrentUser currentUser)
{
    public async Task<Result<IReadOnlyList<MyPhaseConclusionDto>>> HandleAsync(CancellationToken ct = default)
    {
        if (currentUser.UserId is not { } userId)
            return new Error("auth.unauthenticated", "Chưa đăng nhập.", ErrorKind.Unauthorized);
        // @BR-f10-chuyen-phase-004: chỉ phase của chính học viên đang đăng nhập
        if (await students.GetByUserIdAsync(userId, ct) is not { } student)
            return StudentErrors.NotFound;
        var list = await phases.ListByStudentAsync(student.Id, student.CoachId, ct);
        return Result<IReadOnlyList<MyPhaseConclusionDto>>.Success(list
            .Where(p => p.Status == PhaseStatus.Ended && p.EndedOn is not null && p.Conclusion is not null)
            .OrderByDescending(p => p.EndedOn)
            .Select(p => new MyPhaseConclusionDto(p.Name, p.StartDate, p.EndedOn!.Value, p.Conclusion!))
            .ToList());
    }
}
