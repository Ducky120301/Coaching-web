using Coaching.Api.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>Xem trước bản chụp + liều mặc định khi thêm bài vào buổi (AdminOnly — NFR-f05a-phase-buoi-tap-002).</summary>
// Route riêng (kebab-case) thay [controller] của AdminControllerBase
[Route("api/admin/phase-exercise-defaults")]
public sealed class PhaseExerciseDefaultsController : AdminControllerBase
{
    // @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005
    [HttpGet("{exerciseId:guid}")]
    [ProducesResponseType<PhaseExerciseDefaultsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid exerciseId, [FromServices] GetPhaseExerciseDefaultsHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(exerciseId, cancellationToken)).ToActionResult(this);
}
