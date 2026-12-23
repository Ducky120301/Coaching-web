using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-001: xem trước — đọc file, áp quyết định (nếu có), đối chiếu thư viện hiện tại của coach. Không ghi gì.
/// </summary>
public sealed class PreviewPlanImportHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IExerciseRepository exercises,
    IExerciseCategoryRepository categories,
    IFoodRepository foods)
{
    public async Task<Result<PlanImportPreviewDto>> HandleAsync(Guid studentId, byte[] file, PlanImportDecisions? decisions,
        CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f15-import-giao-an-claude-002: học viên của coach khác coi như không tồn tại
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        // @BR-f15-import-giao-an-claude-005: đang coaching / tạm dừng được, đã kết thúc thì không
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        var read = ClaudePlanReader.Read(file);
        if (!read.IsSuccess)
            return read.Error!;

        // NFR-f15-import-giao-an-claude-002 NFR-f15-import-giao-an-claude-003: thư viện của chính coach, nạp một lần
        var library = await ImportLibraryIndex.LoadAsync(exercises, categories, foods, coach.Id, ct);
        return PlanImportAnalyzer.Analyze(read.Value, decisions ?? PlanImportDecisions.None, library).ToPreview();
    }
}
