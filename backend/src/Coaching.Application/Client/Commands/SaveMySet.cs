using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

/// <summary>Thân PUT …/exercises/{slot}/sets/{setNumber}.</summary>
public sealed record SaveSetCommand(decimal? Kg, int? Reps);

/// <summary>@ADR-f12-nhat-ky-checkin-002 @BR-f12-nhat-ky-checkin-011: lưu MỘT set ngay khi ghi (idempotent theo khoá bài + số set — lần lưu sau thắng).</summary>
public sealed class SaveMySetHandler(SessionLogWriter writer)
{
    public Task<Result<MySessionLogSummaryDto>> HandleAsync(DateOnly date, int slot, int setNumber, SaveSetCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return writer.WriteAsync(date,
            (log, at) => log.RecordSet(slot, setNumber, command.Kg, command.Reps, at),
            log => SessionLogHistory.Volume(log, log.ExerciseAt(slot)), ct);
    }
}
