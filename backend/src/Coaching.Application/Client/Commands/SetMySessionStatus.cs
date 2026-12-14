using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

/// <summary>Thân PUT …/status: "Draft" | "Completed" | "Skipped".</summary>
public sealed record SetStatusCommand(string? Status);

/// <summary>
/// @BR-f12-nhat-ky-checkin-019 @BR-f12-nhat-ky-checkin-020 @BR-f12-nhat-ky-checkin-024: đổi trạng thái buổi; buổi Chưa ghi thì tạo nhật ký trước (qua
/// SessionLogWriter → TrainingLogPolicy.CheckStart).
/// </summary>
public sealed class SetMySessionStatusHandler(SessionLogWriter writer)
{
    public Task<Result<MySessionLogSummaryDto>> HandleAsync(DateOnly date, SetStatusCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        Action<SessionLog, DateTimeOffset>? change = command.Status switch
        {
            "Draft" => (log, at) => log.Reopen(at),
            "Completed" => (log, at) => log.Complete(at),
            "Skipped" => (log, at) => log.Skip(at),
            _ => null,
        };
        return change is null
            ? Task.FromResult<Result<MySessionLogSummaryDto>>(MyTrackingErrors.StatusInvalid)
            : writer.WriteAsync(date, change, null, ct);
    }
}
