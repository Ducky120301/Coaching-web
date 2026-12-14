using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Commands;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F12 — nhật ký buổi tập và check-in của học viên đang đăng nhập (StudentOnly; coach → 403). NFR-f12-nhat-ky-checkin-001: không nhận StudentId.
/// @ADR-f12-nhat-ky-checkin-004: theo ngày "yyyy-MM-dd".
/// </summary>
public sealed class MyTrackingController(GetMySessionLogHandler getLog, SaveMySetHandler saveSet, DeleteMySetHandler deleteSet) : ClientControllerBase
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
}
