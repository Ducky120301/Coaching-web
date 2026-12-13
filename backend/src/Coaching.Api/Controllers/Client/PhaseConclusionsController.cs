using Coaching.Api.Common;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// @ADR-f10-chuyen-phase-007 @BR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-005: kết luận các phase đã kết thúc của học viên đang đăng nhập (StudentOnly —
/// admin gọi → 403). DTO không có lý do và mục tiêu phase tiếp theo.
/// </summary>
public sealed class PhaseConclusionsController(ListMyPhaseConclusionsHandler handler) : ClientControllerBase
{
    [HttpGet("~/api/client/me/phase-conclusions")]
    [ProducesResponseType<IReadOnlyList<MyPhaseConclusionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
