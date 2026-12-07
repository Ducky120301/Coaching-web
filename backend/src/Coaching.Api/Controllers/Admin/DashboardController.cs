using Coaching.Api.Common;
using Coaching.Application.Tracking;
using Coaching.Application.Tracking.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>
/// AD02 — việc cần xử lý của coach. NFR-f08-dashboard-tien-do-002: AdminOnly (học viên 403) qua AdminControllerBase; dữ liệu lọc theo coach đang
/// đăng nhập ở tầng Application/query.
/// </summary>
public sealed class DashboardController : AdminControllerBase
{
    // @ADR-f08-dashboard-tien-do-006: trả mã việc + tham số, không trả câu
    [HttpGet]
    [ProducesResponseType<DashboardDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] string? q, [FromQuery] string? status, [FromQuery] string? phase, [FromQuery] string? group,
        [FromServices] GetDashboardHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(new DashboardQuery(q, status, phase, group), cancellationToken)).ToActionResult(this);
}
