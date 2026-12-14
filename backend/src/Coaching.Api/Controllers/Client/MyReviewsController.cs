using Coaching.Api.Common;
using Coaching.Application.Reviews;
using Coaching.Application.Reviews.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>F09 — review tuần của học viên đang đăng nhập (StudentOnly; coach → 403). NFR-f09-review-tuan-001: không nhận StudentId. @ADR-f09-review-tuan-008</summary>
public sealed class MyReviewsController(ListMyReviewsHandler list, GetMyReviewHandler get) : ClientControllerBase
{
    // @BR-f09-review-tuan-024 @BR-f09-review-tuan-025 @BR-f09-review-tuan-026
    [HttpGet("~/api/client/me/reviews")]
    [ProducesResponseType<MyReviewListDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await list.HandleAsync(cancellationToken)).ToActionResult(this);

    // @BR-f09-review-tuan-038 @BR-f09-review-tuan-027
    [HttpGet("~/api/client/me/reviews/{phaseId:guid}/{week:int}")]
    [ProducesResponseType<MyReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid phaseId, int week, CancellationToken cancellationToken) =>
        (await get.HandleAsync(phaseId, week, cancellationToken)).ToActionResult(this);
}
