using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F13 — trang Tiến độ của học viên đang đăng nhập (StudentOnly; coach → 403). @ADR-f13-tien-do-hoc-vien-001. NFR-f13-tien-do-hoc-vien-001: không nhận
/// StudentId từ request.
/// </summary>
public sealed class MyProgressController(GetMyProgressHandler handler) : ClientControllerBase
{
    [HttpGet("~/api/client/me/progress")]
    [ProducesResponseType<MyProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
