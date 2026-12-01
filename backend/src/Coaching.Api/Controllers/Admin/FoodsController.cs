using Coaching.Api.Common;
using Coaching.Application.Foods;
using Coaching.Application.Foods.Commands;
using Coaching.Application.Foods.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>Thư viện thực phẩm của coach đang đăng nhập (AdminOnly — NFR-f04-thu-vien-thuc-pham-002).</summary>
public sealed class FoodsController : AdminControllerBase
{
    // @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<FoodListItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? q, [FromQuery] string? group, [FromQuery] bool hidden,
        [FromServices] ListFoodsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(new ListFoodsQuery(q, group, hidden), cancellationToken)).ToActionResult(this);

    // @ADR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-002
    [HttpPost]
    [ProducesResponseType<FoodDetailDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] SaveFoodCommand command, [FromServices] CreateFoodHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : result.Error!.ToProblem(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<FoodDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, [FromServices] GetFoodHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @BR-f04-thu-vien-thuc-pham-014: bắt buộc version
    [HttpPut("{id:guid}")]
    [ProducesResponseType<FoodDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveFoodCommand command, [FromServices] UpdateFoodHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @BR-f04-thu-vien-thuc-pham-008
    [HttpPost("{id:guid}/hide")]
    [ProducesResponseType<FoodDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Hide(Guid id, [FromServices] HideFoodHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @BR-f04-thu-vien-thuc-pham-008
    [HttpPost("{id:guid}/unhide")]
    [ProducesResponseType<FoodDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Unhide(Guid id, [FromServices] UnhideFoodHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeleteFoodHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(this);
    }
}
