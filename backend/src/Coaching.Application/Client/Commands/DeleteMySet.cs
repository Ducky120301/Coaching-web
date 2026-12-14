using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

/// <summary>@BR-f12-nhat-ky-checkin-013: xoá một set (bỏ "Xong" trên web — ADR-f12-nhat-ky-checkin-009).</summary>
public sealed class DeleteMySetHandler(SessionLogWriter writer)
{
    public Task<Result<MySessionLogSummaryDto>> HandleAsync(DateOnly date, int slot, int setNumber, CancellationToken ct = default) =>
        writer.WriteAsync(date, (log, at) => log.RemoveSet(slot, setNumber, at), log => SessionLogHistory.Volume(log, log.ExerciseAt(slot)), ct);
}
