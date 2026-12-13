using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F11 — giáo án của học viên đang đăng nhập (StudentOnly; coach gọi → 403). NFR-f11-hom-nay-lich-dinh-duong-001: không nhận StudentId từ request.
/// @ADR-f11-hom-nay-lich-dinh-duong-007: DTO riêng phía học viên.
/// </summary>
public sealed class MyPlanController(GetMyTodayHandler today) : ClientControllerBase
{
    [HttpGet("~/api/client/me/today")]
    [ProducesResponseType<MyTodayDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Today(CancellationToken cancellationToken) =>
        (await today.HandleAsync(cancellationToken)).ToActionResult(this);
}
