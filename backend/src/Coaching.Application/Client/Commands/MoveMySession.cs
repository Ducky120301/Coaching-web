using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Microsoft.Extensions.Logging;

namespace Coaching.Application.Client.Commands;

/// <summary>Thân POST /api/client/me/phases/{phaseId}/session-moves: ngày hiện tại của buổi (đã dời thì là ngày mới) và ngày muốn dời sang.</summary>
public sealed record MoveSessionCommand(DateOnly? From, DateOnly? To);

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-004 NFR-f11-hom-nay-lich-dinh-duong-003: học viên dời buổi của chính mình — kiểm và ghi trong MỘT transaction,
/// khoá chương trình (UPDLOCK) TRƯỚC khi nạp phase / lần dời nên hai lần dời đồng thời, hoặc dời song song với coach tạm dừng / kết thúc phase,
/// chạy tuần tự. Mọi quy tắc dời ở Domain (SessionRescheduler — @ADR-f11-hom-nay-lich-dinh-duong-003).
/// </summary>
public sealed class MoveMySessionHandler(
    StudentPlanReader reader,
    IStudentRepository students,
    IPhaseRepository phases,
    ISessionMoveRepository moves,
    IUnitOfWork unitOfWork,
    ILogger<MoveMySessionHandler> logger)
{
    public async Task<Result> HandleAsync(Guid phaseId, MoveSessionCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        // validator: đủ hai ngày
        if (command.From is not { } from || command.To is not { } to)
            return Result.Failure(MyPlanErrors.MoveDatesRequired);

        // NFR-f11-hom-nay-lich-dinh-duong-001: học viên theo token; phase không thuộc học viên / Nháp / Đã lên lịch → 404 phase.not_found.
        // Đọc ngoài transaction: LoadPhaseAsync có thể tự chuyển phase tới hạn (PhaseActivation mở transaction riêng).
        var context = await reader.LoadAsync(ct);
        if (!context.IsSuccess)
            return Result.Failure(context.Error!);
        var view = await reader.LoadPhaseAsync(context.Value, phaseId, ct);
        if (!view.IsSuccess)
            return Result.Failure(view.Error!);
        var student = context.Value.Student;
        var today = context.Value.Today;
        var programId = view.Value.Phase.ProgramId;

        Result<SessionMoveChange> moved;
        try
        {
            moved = await unitOfWork.ExecuteInTransactionAsync<SessionMoveChange>(async token =>
            {
                // @ADR-f11-hom-nay-lich-dinh-duong-004: khoá rồi mới nạp — thấy lần dời / trạng thái phase mới nhất
                await phases.LockProgramAsync(programId, token);
                if (await phases.GetAsync(phaseId, student.CoachId, token) is not { } phase || phase.StudentId != student.Id)
                    return PhaseErrors.NotFound;
                // @BR-f11-hom-nay-lich-dinh-duong-020: trạng thái coaching đọc LẠI sau khoá — coach vừa kết thúc coaching thì lần dời bị từ chối
                if (await students.GetAsync(student.Id, student.CoachId, token) is not { } fresh)
                    return PhaseErrors.NotFound;
                var current = await moves.ListForUpdateAsync(phaseId, token);
                // @ADR-f11-hom-nay-lich-dinh-duong-004: ngày có nhật ký đọc LẠI sau khoá (không dùng bản đọc trước khoá)
                var loggedDays = await reader.LoggedDaysAsync(phaseId, token);
                SessionMoveChange change;
                try
                {
                    change = SessionRescheduler.Plan(StudentSchedule.Of(phase, current, today), current, loggedDays,
                        fresh.CoachingStatus, from, to);
                    Apply(change);
                }
                catch (DomainException e)
                {
                    return MyPlanErrors.Move(e);
                }
                await unitOfWork.SaveChangesAsync(token);
                return change;
            }, ct);
        }
        catch (UniqueConstraintException)
        {
            return Result.Failure(MyPlanErrors.MoveConflict); // NFR-f11-hom-nay-lich-dinh-duong-003
        }
        catch (ConcurrencyConflictException)
        {
            // NFR-f11-hom-nay-lich-dinh-duong-003: dòng dời vừa bị sửa / xoá ở nơi khác (vd. coach tạm dừng huỷ lần dời) → 409 như các lệnh vòng đời phase
            return Result.Failure(PhaseErrors.Conflict);
        }

        if (!moved.IsSuccess)
            return Result.Failure(moved.Error!);
        // tech-design §8: log Information (phaseId, ngày, loại thay đổi) — không log tên học viên
        logger.LogInformation("Dời buổi phase {PhaseId}: {From} → {To} ({Change})", phaseId, from, to, moved.Value.GetType().Name);
        return Result.Success();
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-003: dời lần đầu thêm dòng; dời tiếp sửa ngày mới của dòng sẵn có; dời về ngày gốc xoá dòng
    private void Apply(SessionMoveChange change)
    {
        switch (change)
        {
            case SessionMoveChange.Create create:
                moves.Add(SessionMove.Create(create.PhaseId, create.Origin, create.To));
                break;
            case SessionMoveChange.Retarget retarget:
                retarget.Move.Retarget(retarget.To);
                break;
            case SessionMoveChange.Cancel cancel:
                moves.Remove(cancel.Move);
                break;
            default:
                throw new InvalidOperationException($"Thay đổi dời buổi không hỗ trợ: {change.GetType().Name}.");
        }
    }
}
