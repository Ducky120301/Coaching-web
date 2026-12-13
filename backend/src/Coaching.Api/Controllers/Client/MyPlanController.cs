using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Commands;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F11 — giáo án của học viên đang đăng nhập (StudentOnly; coach gọi → 403). NFR-f11-hom-nay-lich-dinh-duong-001: không nhận StudentId từ request.
/// @ADR-f11-hom-nay-lich-dinh-duong-007: DTO riêng phía học viên.
/// </summary>
public sealed class MyPlanController(GetMyTodayHandler today, GetMyWeekHandler weeks, MoveMySessionHandler move,
    GetMyNutritionHandler nutrition) : ClientControllerBase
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

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-022 @BR-f11-hom-nay-lich-dinh-duong-023: thực đơn, macro, thực phẩm bổ sung của phase hiện tại.</summary>
    [HttpGet("~/api/client/me/nutrition")]
    [ProducesResponseType<MyNutritionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Nutrition(CancellationToken cancellationToken) =>
        (await nutrition.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>
    /// @ADR-f11-hom-nay-lich-dinh-duong-004 @BR-f11-hom-nay-lich-dinh-duong-019: học viên dời buổi của chính mình, có hiệu lực ngay (không cần coach duyệt).
    /// 204; lỗi → ProblemDetails (mã session_move.* — tech-design §3); phase không thuộc học viên → 404 phase.not_found.
    /// </summary>
    [HttpPost("~/api/client/me/phases/{phaseId:guid}/session-moves")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)] // lỗi dời → ProblemDetails (ClientDtoTests cần ít nhất một kiểu để quét)
    public async Task<IActionResult> MoveSession(Guid phaseId, [FromBody] MoveSessionCommand command, CancellationToken cancellationToken)
    {
        var result = await move.HandleAsync(phaseId, command, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(this);
    }
}
