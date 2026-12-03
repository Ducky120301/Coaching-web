using Coaching.Api.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>
/// Giáo án — phase của học viên (AdminOnly — NFR-f05a-phase-buoi-tap-002). /api/admin/phases/{id} và
/// /api/admin/students/{studentId}/phases.
/// </summary>
public sealed class PhasesController : AdminControllerBase
{
    // @BR-f05a-phase-buoi-tap-001
    [HttpGet("~/api/admin/students/{studentId:guid}/phases")]
    [ProducesResponseType<IReadOnlyList<PhaseListItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid studentId, [FromServices] ListPhasesHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(studentId, cancellationToken)).ToActionResult(this);

    // @ADR-f05c-nhan-ban-phase-004 @ADR-f05c-nhan-ban-phase-005 @BR-f05c-nhan-ban-phase-003: tìm phase nguồn của mọi học viên
    // của coach (AdminOnly — NFR-f05c-nhan-ban-phase-003)
    [HttpGet("~/api/admin/phases")]
    [ProducesResponseType<IReadOnlyList<PhaseSearchItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery] string? q, [FromServices] SearchPhasesHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(q, cancellationToken)).ToActionResult(this);

    // @BR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-031
    [HttpPost("~/api/admin/students/{studentId:guid}/phases")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(Guid studentId, [FromBody] CreatePhaseCommand command,
        [FromServices] CreatePhaseHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(studentId, command, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : result.Error!.ToProblem(this);
    }

    // @ADR-f05c-nhan-ban-phase-003 @BR-f05c-nhan-ban-phase-005 @BR-f05c-nhan-ban-phase-009: nhân bản phase nguồn thành phase Nháp
    // mới cho học viên đích; 201 + Location như action Create
    [HttpPost("~/api/admin/students/{studentId:guid}/phases/clone")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Clone(Guid studentId, [FromBody] ClonePhaseCommand command,
        [FromServices] ClonePhaseHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(studentId, command, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : result.Error!.ToProblem(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, [FromServices] GetPhaseHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-029: lưu nháp gửi trọn phase + version
    [HttpPut("{id:guid}")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Save(Guid id, [FromBody] SavePhaseCommand command, [FromServices] SavePhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @BR-f05a-phase-buoi-tap-030
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeletePhaseHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(this);
    }
}
