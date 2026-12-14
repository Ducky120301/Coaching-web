using Coaching.Api.Common;
using Coaching.Application.Reviews;
using Coaching.Application.Reviews.Commands;
using Coaching.Application.Reviews.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>F09 AD06 — review tuần của một học viên (AdminOnly). NFR-f09-review-tuan-001: học viên của coach khác → 404 student.not_found.</summary>
// @BR-f09-review-tuan-054: coach chỉ đọc số liệu học viên — không có lệnh sửa set, nhật ký, check-in hay bản chụp review phía admin
[Route("api/admin/students/{id:guid}/reviews")]
public sealed class StudentReviewsController(ListStudentReviewsHandler list, GetStudentReviewHandler get, MarkReviewViewedHandler viewed,
    MarkReviewLinkHandler links, RespondReviewHandler respond, RequestReviewMoreInfoHandler moreInfo) : AdminControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AdminReviewWeekDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(Guid id, CancellationToken cancellationToken) =>
        (await list.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @ADR-f09-review-tuan-006: GET không đổi trạng thái
    [HttpGet("{phaseId:guid}/{week:int}")]
    [ProducesResponseType<AdminReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, Guid phaseId, int week, [FromQuery] int? number, CancellationToken cancellationToken) =>
        (await get.HandleAsync(id, phaseId, week, number, cancellationToken)).ToActionResult(this);

    // @ADR-f09-review-tuan-006 @BR-f09-review-tuan-039
    [HttpPost("{phaseId:guid}/{week:int}/viewed")]
    [ProducesResponseType<AdminReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Viewed(Guid id, Guid phaseId, int week, [FromBody] MarkReviewViewedCommand command, CancellationToken cancellationToken) =>
        (await viewed.HandleAsync(id, phaseId, week, command, cancellationToken)).ToActionResult(this);

    // @BR-f09-review-tuan-052 NFR-f09-review-tuan-004
    [HttpPut("{phaseId:guid}/{week:int}/links")]
    [ProducesResponseType<AdminReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Links(Guid id, Guid phaseId, int week, [FromBody] MarkReviewLinkCommand command, CancellationToken cancellationToken) =>
        (await links.HandleAsync(id, phaseId, week, command, cancellationToken)).ToActionResult(this);

    // @BR-f09-review-tuan-040 @BR-f09-review-tuan-043 @ADR-f09-review-tuan-013 NFR-f09-review-tuan-004
    [HttpPost("{phaseId:guid}/{week:int}/response")]
    [ProducesResponseType<AdminReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Respond(Guid id, Guid phaseId, int week, [FromBody] RespondReviewCommand command, CancellationToken cancellationToken) =>
        (await respond.HandleAsync(id, phaseId, week, command, cancellationToken)).ToActionResult(this);

    // @BR-f09-review-tuan-044 @BR-f09-review-tuan-047 @ADR-f09-review-tuan-013
    [HttpPost("{phaseId:guid}/{week:int}/more-info")]
    [ProducesResponseType<AdminReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MoreInfo(Guid id, Guid phaseId, int week, [FromBody] RequestReviewMoreInfoCommand command, CancellationToken cancellationToken) =>
        (await moreInfo.HandleAsync(id, phaseId, week, command, cancellationToken)).ToActionResult(this);
}
