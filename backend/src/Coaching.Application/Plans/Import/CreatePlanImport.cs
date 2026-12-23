using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-001: tạo — đọc lại file, áp quyết định, phân tích lại với thư viện MỚI NHẤT (không tin bản xem trước của client),
/// còn vấn đề thì không tạo gì; đủ thì @ADR-f15-import-giao-an-claude-002 mỗi phase được chọn = Phase.CreateDraft + PhaseContentWriter.ApplyAsync,
/// tất cả trong một ExecuteInTransactionAsync, một SaveChanges.
/// </summary>
public sealed class CreatePlanImportHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IProgramRepository programs,
    IPhaseRepository phases,
    IExerciseRepository exercises,
    IExerciseCategoryRepository categories,
    IFoodRepository foods,
    PhaseContentWriter writer,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PlanImportCreatedDto>> HandleAsync(Guid studentId, byte[] file, PlanImportDecisions? decisions,
        CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f15-import-giao-an-claude-002
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        // @BR-f15-import-giao-an-claude-005
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        var read = ClaudePlanReader.Read(file);
        if (!read.IsSuccess)
            return read.Error!;

        var chosen = decisions ?? PlanImportDecisions.None;
        var phaseCount = read.Value.Phases!.Count;

        // @BR-f15-import-giao-an-claude-006: phải chọn ít nhất một phase của file
        if (chosen.Phases is { } indexes && !indexes.Any(i => i >= 0 && i < phaseCount))
            return PlanImportErrors.NoPhaseSelected;

        // @BR-f15-import-giao-an-claude-008: lúc tạo bắt buộc ngày coach chọn
        if (chosen.StartDate is null)
            return PlanImportErrors.StartRequired;

        var library = await ImportLibraryIndex.LoadAsync(exercises, categories, foods, coach.Id, ct);
        var analysis = PlanImportAnalyzer.Analyze(read.Value, chosen, library);

        // @BR-f15-import-giao-an-claude-030: bài / thực phẩm đã chọn hoặc đã khớp mà không còn đang hiện → báo đủ mọi mục
        if (analysis.LibraryChanged.Count > 0)
            return PlanImportErrors.LibraryChanged(analysis.LibraryChanged);

        // @BR-f15-import-giao-an-claude-029: còn tên chưa khớp chưa xử lý / giá trị chưa xác nhận / nhóm chưa chọn ở bất kỳ phase được chọn nào
        var unmatched = analysis.Unmatched.Where(u => u.Reason != UnmatchedReasons.Hidden).Select(u => u.Key).ToList();
        if (unmatched.Count > 0 || analysis.Pending.Count > 0)
            return PlanImportErrors.Unresolved(unmatched, analysis.Pending);

        // @BR-f15-import-giao-an-claude-031
        if (analysis.Violations.Count > 0)
            return PlanImportErrors.InvalidContent(analysis.Violations);

        // @ADR-f15-import-giao-an-claude-002
        return await unitOfWork.ExecuteInTransactionAsync(innerCt => CreateAsync(coach.Id, student.Id, analysis.Selected, innerCt), ct);
    }

    private async Task<Result<PlanImportCreatedDto>> CreateAsync(Guid coachId, Guid studentId, IReadOnlyList<AnalyzedPhase> selected,
        CancellationToken ct)
    {
        // @BR-f05a-phase-buoi-tap-001: chương trình tạo ngầm ở phase đầu tiên, phase sau dùng lại
        var program = await programs.FindByStudentAsync(studentId, coachId, ct);
        if (program is null)
        {
            program = Program.Create(coachId, studentId);
            programs.Add(program);
        }

        var ids = new List<Guid>(selected.Count);
        foreach (var phase in selected)
        {
            var command = phase.Command;
            // @BR-f15-import-giao-an-claude-007: luôn là phase Nháp MỚI — không phát hành, không chạm phase đã có; Nháp được chồng ngày nên
            // không kiểm PhaseOverlap (chặn ở lúc phát hành)
            var draft = Phase.CreateDraft(program.Id, coachId, studentId,
                new PhaseInfo(command.Name, command.StartDate, command.Weeks, command.SessionsPerWeek, command.Goal, command.ScheduleNote));

            // @BR-f15-import-giao-an-claude-015: PhaseContentWriter chụp bản bài / thực phẩm từ thư viện LÚC TẠO (video, nhóm cơ, dụng cụ,
            // nhóm, đơn vị, macro theo thư viện, không theo file); lỗi nội dung → DomainException 400, transaction huỷ trọn
            var written = await writer.ApplyAsync(draft, command, coachId, ct);
            if (!written.IsSuccess)
                return written.Error!;

            phases.Add(draft);
            ids.Add(draft.Id);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ReferenceConstraintException e)
        {
            // bài / thực phẩm bị xoá giữa lúc kiểm và lúc ghi (FK SQL 547) → 400, không phase nào được tạo
            return PhaseWriteErrors.FromReferenceConstraint(e);
        }

        return new PlanImportCreatedDto(ids);
    }
}
