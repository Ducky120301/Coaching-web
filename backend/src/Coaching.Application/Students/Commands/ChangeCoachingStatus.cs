using Coaching.Application.Abstractions;
using Coaching.Application.Accounts;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Domain.Students;

namespace Coaching.Application.Students.Commands;

/// <param name="Status">"Active" | "Paused" | "Ended".</param>
public sealed record ChangeCoachingStatusCommand(string? Status, string? Reason, string? Version);

public sealed class ChangeCoachingStatusHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    ISessionRevoker sessions,
    IClock clock)
{
    public async Task<Result<StudentDetailDto>> HandleAsync(Guid id, ChangeCoachingStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.Status is null || !Enum.GetNames<CoachingStatus>().Contains(command.Status))
            return StudentErrors.StatusInvalid;
        var status = Enum.Parse<CoachingStatus>(command.Status);

        if (await currentCoach.GetAsync(cancellationToken) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return StudentErrors.VersionRequired;

        // @BR-f01-p1-tai-khoan-hoc-vien-028: đổi trạng thái + thu hồi phiên trong một transaction — thu hồi lỗi thì trạng thái giữ nguyên (và ngược lại)
        return await unitOfWork.ExecuteInTransactionAsync<StudentDetailDto>(async ct =>
        {
            if (await students.GetForUpdateAsync(id, coach.Id, version, ct) is not { } student)
                return Result<StudentDetailDto>.Failure(StudentErrors.NotFound);

            var from = student.CoachingStatus;
            // @BR-f02-ho-so-hoc-vien-017..022 @ADR-f02-ho-so-hoc-vien-005: invariant nằm trong aggregate
            student.ChangeCoachingStatus(status, command.Reason, coach.UserId, clock.UtcNow);
            // NFR-f02-ho-so-hoc-vien-002: audit chỉ ghi From→To (người + thời điểm do IAuditLog lấy) — không lý do, không ghi chú
            audit.Record("coaching_status.changed", "Student", student.Id.ToString(), $"{from}→{status}");

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                // @BR-f02-ho-so-hoc-vien-015: hai lệnh cùng phiên bản → chỉ một thành công
                return Result<StudentDetailDto>.Failure(StudentErrors.VersionConflict);
            }

            // @BR-f01-p1-tai-khoan-hoc-vien-028: kết thúc coaching → mọi phiên đang có của học viên kết thúc (Tạm dừng không ảnh hưởng).
            // Không chặn đăng nhập lại: học viên Đã kết thúc vẫn vào xem lịch sử, chỉ đọc (ghi đã bị chặn ở từng tính năng F09/F11/F12).
            if (status == CoachingStatus.Ended)
                await sessions.RevokeAllOnCoachingEndedAsync(student.UserId, ct);

            return Result<StudentDetailDto>.Success(StudentDetailDto.From(student, coach, clock.UtcNow));
        }, cancellationToken);
    }
}
