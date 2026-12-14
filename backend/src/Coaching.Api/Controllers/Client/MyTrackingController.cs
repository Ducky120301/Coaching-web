using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F12 — nhật ký buổi tập và check-in của học viên đang đăng nhập (StudentOnly; coach → 403). NFR-f12-nhat-ky-checkin-001: không nhận StudentId.
/// @ADR-f12-nhat-ky-checkin-004: theo ngày "yyyy-MM-dd".
/// </summary>
public sealed class MyTrackingController(GetMySessionLogHandler getLog) : ClientControllerBase
{
    [HttpGet("~/api/client/me/session-logs/{date}")]
    [ProducesResponseType<MySessionLogDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SessionLog(DateOnly date, CancellationToken cancellationToken) =>
        (await getLog.HandleAsync(date, cancellationToken)).ToActionResult(this);
}
