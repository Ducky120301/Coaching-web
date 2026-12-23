using System.Text.Json;
using Coaching.Api.Common;
using Coaching.Application.Common;
using Coaching.Application.Plans.Import;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>
/// @ADR-f15-import-giao-an-claude-001: import giáo án Claude — xem trước và tạo đều nhận lại file + quyết định (server không lưu bản tạm).
/// NFR-f15-import-giao-an-claude-002: AdminOnly (AdminControllerBase); học viên của coach khác → 404. File chỉ nằm trong bộ nhớ.
/// </summary>
public sealed class PhaseImportsController : AdminControllerBase
{
    /// <summary>Phần multipart ngoài nội dung file (ranh giới, tiêu đề phần, JSON quyết định).</summary>
    private const long OverheadBytes = 64 * 1024;

    private const long LimitBytes = ClaudePlanReader.MaxBytes + OverheadBytes;

    [HttpPost("~/api/admin/students/{studentId:guid}/phase-imports/preview")]
    [Consumes("multipart/form-data")]
    [DisableFormValueModelBinding]
    [RequestSizeLimit(LimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimitBytes, MemoryBufferThreshold = (int)LimitBytes)]
    [ProducesResponseType<PlanImportPreviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Preview(Guid studentId, [FromServices] PreviewPlanImportHandler handler,
        CancellationToken cancellationToken)
    {
        var form = await ReadAsync(cancellationToken);
        if (form.Error is { } error)
            return error.ToProblem(this);
        return (await handler.HandleAsync(studentId, form.File!, form.Decisions, cancellationToken)).ToActionResult(this);
    }

    /// <summary>Đọc multipart: phần "file" (bắt buộc, ≤ 5 MB) và phần "decisions" (JSON, tuỳ chọn).</summary>
    private async Task<(byte[]? File, PlanImportDecisions? Decisions, Error? Error)> ReadAsync(CancellationToken cancellationToken)
    {
        // @BR-f15-import-giao-an-claude-002: từ chối theo Content-Length trước khi đọc body (không để 413 thô của Kestrel)
        if (Request.ContentLength > LimitBytes)
            return (null, null, PlanImportErrors.FileTooLarge);

        IFormCollection form;
        try
        {
            form = await Request.ReadFormAsync(cancellationToken);
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return (null, null, PlanImportErrors.FileTooLarge);
        }
        catch (InvalidDataException)
        {
            return (null, null, PlanImportErrors.FileInvalid);
        }

        // @BR-f15-import-giao-an-claude-001
        if (form.Files.GetFile("file") is not { } file)
            return (null, null, PlanImportErrors.FileInvalid);
        if (file.Length > ClaudePlanReader.MaxBytes)
            return (null, null, PlanImportErrors.FileTooLarge);

        using var buffer = new MemoryStream((int)file.Length);
        await using (var stream = file.OpenReadStream())
            await stream.CopyToAsync(buffer, cancellationToken);

        PlanImportDecisions? decisions = null;
        if (form.TryGetValue("decisions", out var raw) && !string.IsNullOrWhiteSpace(raw.ToString()))
        {
            try
            {
                decisions = JsonSerializer.Deserialize<PlanImportDecisions>(raw.ToString(), JsonSerializerOptions.Web);
            }
            catch (JsonException)
            {
                return (null, null, PlanImportErrors.DecisionsInvalid); // @ADR-f15-import-giao-an-claude-004
            }
        }

        return (buffer.ToArray(), decisions, null);
    }
}
