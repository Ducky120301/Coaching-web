using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F11 — giáo án của học viên đang đăng nhập (StudentOnly; coach gọi → 403). NFR-f11-hom-nay-lich-dinh-duong-001: không nhận StudentId từ request.
/// @ADR-f11-hom-nay-lich-dinh-duong-007: DTO riêng phía học viên.
/// </summary>
public sealed class MyPlanController(GetMyTodayHandler today, GetMyWeekHandler weeks) : ClientControllerBase
{
    [HttpGet("~/api/client/me/today")]
    [ProducesResponseType<MyTodayDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Today(CancellationToken cancellationToken) =>
        (await today.HandleAsync(cancellationToken)).ToActionResult(this);

    // @ADR-f11-hom-nay-lich-dinh-duong-005: buổi kèm ngày dời hợp lệ
    [HttpGet("~/api/client/me/phases/{phaseId:guid}/weeks/{week:int}")]
    [ProducesResponseType<MyWeekDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Week(Guid phaseId, int week, CancellationToken cancellationToken) =>
        (await weeks.HandleAsync(phaseId, week, cancellationToken)).ToActionResult(this);
}
