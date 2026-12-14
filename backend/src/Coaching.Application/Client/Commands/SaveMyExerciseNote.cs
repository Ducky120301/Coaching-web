using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

/// <summary>Thân PUT …/exercises/{slot}: RIR thực tế ("0"…"3", "4+", null) và ghi chú của bài.</summary>
public sealed record SaveExerciseCommand(string? ActualRir, string? Note);

/// <summary>@BR-f12-nhat-ky-checkin-015 @BR-f12-nhat-ky-checkin-016: RIR thực tế + ghi chú theo bài (thay cả hai).</summary>
public sealed class SaveMyExerciseNoteHandler(SessionLogWriter writer)
{
    public Task<Result<MySessionLogSummaryDto>> HandleAsync(DateOnly date, int slot, SaveExerciseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return writer.WriteAsync(date, (log, at) =>
        {
            log.SetActualRir(slot, ActualRirText.Parse(command.ActualRir), at);
            log.SetNote(slot, command.Note, at);
        }, log => SessionLogHistory.Volume(log, log.ExerciseAt(slot)), ct);
    }
}
