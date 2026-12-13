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

    // @ADR-f06a-phat-hanh-vong-doi-011 @ADR-f06a-phat-hanh-vong-doi-002: kiểm tra trước khi phát hành (chỉ đọc) — AdminOnly,
    // NFR-f06a-phat-hanh-vong-doi-005
    [HttpGet("{id:guid}/publish-check")]
    [ProducesResponseType<PublishCheckDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> PublishCheck(Guid id, [FromServices] GetPublishCheckHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @ADR-f06a-phat-hanh-vong-doi-011 @BR-f06a-phat-hanh-vong-doi-001 @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-013
    // @BR-f06a-phat-hanh-vong-doi-014: phát hành → 200 PhaseDetailDto (version mới); còn phase chạy mà bắt đầu ≤ hôm nay → 409 running_exists
    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Publish(Guid id, [FromBody] PublishPhaseCommand command, [FromServices] PublishPhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: lịch sử đổi trạng thái của phase (cũ → mới)
    [HttpGet("{id:guid}/history")]
    [ProducesResponseType<IReadOnlyList<PhaseHistoryItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> History(Guid id, [FromServices] GetPhaseHistoryHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @ADR-f10-chuyen-phase-006 @BR-f10-chuyen-phase-027 NFR-f10-chuyen-phase-001: dữ liệu màn AD07 "Tổng kết và chuyển phase"
    [HttpGet("{id:guid}/summary")]
    [ProducesResponseType<PhaseSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(Guid id, [FromServices] GetPhaseSummaryHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-022: các phiên bản của phase, mới → cũ (AdminOnly — NFR-f06b-phien-ban-giao-an-003)
    [HttpGet("{id:guid}/versions")]
    [ProducesResponseType<IReadOnlyList<PhaseVersionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Versions(Guid id, [FromServices] ListPhaseVersionsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @ADR-f06b-phien-ban-giao-an-001: một phiên bản + nội dung bản chụp (editor nạp bản chờ)
    [HttpGet("{id:guid}/versions/{versionId:guid}")]
    [ProducesResponseType<PhaseVersionDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Version(Guid id, Guid versionId, [FromServices] GetPhaseVersionHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, versionId, cancellationToken)).ToActionResult(this);

    // @BR-f06b-phien-ban-giao-an-017 @BR-f06b-phien-ban-giao-an-023 NFR-f06b-phien-ban-giao-an-001: nội dung phase tại ngày (?date=yyyy-MM-dd)
    [HttpGet("{id:guid}/content")]
    [ProducesResponseType<PhaseContentOnDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ContentOn(Guid id, [FromQuery] DateOnly? date, [FromServices] GetPhaseContentOnHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, date, cancellationToken)).ToActionResult(this);

    // @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-008: tạo phiên bản -> 201 PhaseDetailDto (version mới); AdminOnly -
    // NFR-f06b-phien-ban-giao-an-003 (học viên 403, phase coach khác 404)
    [HttpPost("{id:guid}/versions")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateVersion(Guid id, [FromBody] PhaseVersionCommand command,
        [FromServices] CreatePhaseVersionHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, command, cancellationToken);
        return result.IsSuccess ? CreatedAtAction(nameof(Versions), new { id }, result.Value) : result.Error!.ToProblem(this);
    }

    // @BR-f06b-phien-ban-giao-an-013 @BR-f06b-phien-ban-giao-an-015: sửa bản chờ → 200 PhaseDetailDto; đã có hiệu lực → 409 phase.version_locked
    [HttpPut("{id:guid}/versions/{versionId:guid}")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateVersion(Guid id, Guid versionId, [FromBody] PhaseVersionCommand command,
        [FromServices] UpdatePhaseVersionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, versionId, command, cancellationToken)).ToActionResult(this);

    // @BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-015: huỷ bản chờ → 200 PhaseDetailDto
    [HttpPost("{id:guid}/versions/{versionId:guid}/cancel")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelVersion(Guid id, Guid versionId, [FromBody] CancelPhaseVersionCommand command,
        [FromServices] CancelPhaseVersionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, versionId, command, cancellationToken)).ToActionResult(this);

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-023 @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-026
    // @BR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-002 @ADR-f06a-phat-hanh-vong-doi-010: kết thúc phase đang chạy / tạm dừng kèm kết luận (+ phase kế tiếp đến hạn chạy trong cùng transaction); 200 EndPhaseResultDto
    // (phase vừa kết thúc — version mới — và phase kế tiếp, có cờ giữ ngày hẹn)
    [HttpPost("{id:guid}/end")]
    [ProducesResponseType<EndPhaseResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> End(Guid id, [FromBody] EndPhaseCommand command, [FromServices] EndPhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015 NFR-f10-chuyen-phase-001: tạm dừng phase đang chạy từ hôm nay (AdminOnly; phase coach khác → 404)
    [HttpPost("{id:guid}/pause")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Pause(Guid id, [FromBody] PausePhaseCommand command, [FromServices] PausePhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @BR-f10-chuyen-phase-019 NFR-f10-chuyen-phase-001: lịch sau khi lùi nếu tiếp tục hôm nay (không ghi gì)
    [HttpGet("{id:guid}/resume-preview")]
    [ProducesResponseType<ResumePreviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ResumePreview(Guid id, [FromServices] PreviewResumeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-019 NFR-f10-chuyen-phase-001: tiếp tục phase Tạm dừng (cần scheduleConfirmed = true)
    [HttpPost("{id:guid}/resume")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Resume(Guid id, [FromBody] ResumePhaseCommand command, [FromServices] ResumePhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012 NFR-f10-chuyen-phase-001: ngày kết thúc mới + đề xuất lùi nếu gia hạn ?weeks= tuần (không ghi gì)
    [HttpGet("{id:guid}/extend-preview")]
    [ProducesResponseType<ShiftPreviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExtendPreview(Guid id, [FromQuery] int? weeks, [FromServices] PreviewExtendHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, weeks, cancellationToken)).ToActionResult(this);

    // @BR-f10-chuyen-phase-008 … 012 NFR-f10-chuyen-phase-001: gia hạn phase đang chạy (+ lùi phase đã lên lịch theo đề xuất đã xác nhận)
    [HttpPost("{id:guid}/extend")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Extend(Guid id, [FromBody] ExtendPhaseCommand command, [FromServices] ExtendPhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @BR-f10-chuyen-phase-006 NFR-f10-chuyen-phase-001: sửa / bổ sung kết luận phase đã kết thúc
    [HttpPut("{id:guid}/conclusion")]
    [ProducesResponseType<PhaseConclusionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReviseConclusion(Guid id, [FromBody] ReviseConclusionCommand command,
        [FromServices] ReviseConclusionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-011: thu hồi phase Đã lên lịch về Nháp (AdminOnly — NFR-f06a-phat-hanh-vong-doi-005)
    [HttpPost("{id:guid}/unschedule")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Unschedule(Guid id, [FromBody] UnschedulePhaseCommand command,
        [FromServices] UnschedulePhaseHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @BR-f05a-phase-buoi-tap-030 @BR-f06a-phat-hanh-vong-doi-029
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeletePhaseHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(this);
    }
}
