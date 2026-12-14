using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Commands;
using Coaching.Application.Client.Queries;
using Coaching.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F12 — nhật ký buổi tập và check-in của học viên đang đăng nhập (StudentOnly; coach → 403). NFR-f12-nhat-ky-checkin-001: không nhận StudentId.
/// @ADR-f12-nhat-ky-checkin-004: theo ngày "yyyy-MM-dd".
/// </summary>
public sealed class MyTrackingController(GetMySessionLogHandler getLog, SaveMySetHandler saveSet, DeleteMySetHandler deleteSet,
    SaveMyExerciseNoteHandler exerciseNote, SetMySessionStatusHandler status, GetMyCheckInHandler getCheckIn, SaveMyCheckInHandler saveCheckIn) : ClientControllerBase
{
    [HttpGet("~/api/client/me/session-logs/{date}")]
    [ProducesResponseType<MySessionLogDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SessionLog(DateOnly date, CancellationToken cancellationToken) =>
        (await getLog.HandleAsync(date, cancellationToken)).ToActionResult(this);

    // @ADR-f12-nhat-ky-checkin-002: một request mỗi set (auto-save)
    [HttpPut("~/api/client/me/session-logs/{date}/exercises/{slot:int}/sets/{setNumber:int}")]
    [ProducesResponseType<MySessionLogSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveSet(DateOnly date, int slot, int setNumber, [FromBody] SaveSetCommand command, CancellationToken cancellationToken) =>
        (await saveSet.HandleAsync(date, slot, setNumber, command, cancellationToken)).ToActionResult(this);

    [HttpDelete("~/api/client/me/session-logs/{date}/exercises/{slot:int}/sets/{setNumber:int}")]
    [ProducesResponseType<MySessionLogSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteSet(DateOnly date, int slot, int setNumber, CancellationToken cancellationToken) =>
        (await deleteSet.HandleAsync(date, slot, setNumber, cancellationToken)).ToActionResult(this);

    // @BR-f12-nhat-ky-checkin-015 @BR-f12-nhat-ky-checkin-016: RIR thực tế + ghi chú theo bài
    [HttpPut("~/api/client/me/session-logs/{date}/exercises/{slot:int}")]
    [ProducesResponseType<MySessionLogSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveExercise(DateOnly date, int slot, [FromBody] SaveExerciseCommand command, CancellationToken cancellationToken) =>
        (await exerciseNote.HandleAsync(date, slot, command, cancellationToken)).ToActionResult(this);

    // @BR-f12-nhat-ky-checkin-019 @BR-f12-nhat-ky-checkin-020 @BR-f12-nhat-ky-checkin-024
    [HttpPut("~/api/client/me/session-logs/{date}/status")]
    [ProducesResponseType<MySessionLogSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetStatus(DateOnly date, [FromBody] SetStatusCommand command, CancellationToken cancellationToken) =>
        (await status.HandleAsync(date, command, cancellationToken)).ToActionResult(this);

    [HttpGet("~/api/client/me/check-ins/{date}")]
    [ProducesResponseType<MyCheckInDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckIn(DateOnly date, CancellationToken cancellationToken) =>
        (await getCheckIn.HandleAsync(date, cancellationToken)).ToActionResult(this);

    // @ADR-f12-nhat-ky-checkin-006: số lẻ / ngoài khoảng của bước, điểm tuân thủ → checkin.value_invalid (SaveCheckInRequest.ToCommand)
    [HttpPut("~/api/client/me/check-ins/{date}")]
    [ProducesResponseType<MyCheckInDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveCheckIn(DateOnly date, [FromBody] SaveCheckInRequest request, CancellationToken cancellationToken)
    {
        var command = request.ToCommand();
        if (!command.IsSuccess)
            return Result<MyCheckInDto>.Failure(command.Error!).ToActionResult(this);
        return (await saveCheckIn.HandleAsync(date, command.Value, cancellationToken)).ToActionResult(this);
    }
}
