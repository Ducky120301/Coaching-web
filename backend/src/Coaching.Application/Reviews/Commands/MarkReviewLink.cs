using System.Globalization;
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews.Commands;

/// <summary>Key = "photo" (ảnh bốn góc) hoặc ExerciseId của video form; Mark = "Ok" | "NoAccess".</summary>
public sealed record MarkReviewLinkCommand(int? Number, string? Key, string? Mark);

/// <summary>@BR-f09-review-tuan-052: đánh dấu link của bản mới nhất (mọi trạng thái); NFR-f09-review-tuan-004: bản cũ → 409 review.stale.</summary>
public sealed class MarkReviewLinkHandler(AdminReviewLoader loader, IUnitOfWork unitOfWork)
{
    private static readonly Error MarkInvalid = new(ReviewCodes.MarkInvalid, "Dấu link là Ok hoặc NoAccess.", ErrorKind.Validation);

    public async Task<Result<AdminReviewDto>> HandleAsync(Guid studentId, Guid phaseId, int week, MarkReviewLinkCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        // validator — @BR-f09-review-tuan-052: dấu chỉ là Ok / NoAccess (không nhận "Unchecked" hay số)
        if (command.Number is not { } number || string.IsNullOrWhiteSpace(command.Key) || ParseMark(command.Mark) is not { } mark)
            return MarkInvalid;
        Guid? exerciseId = command.Key == "photo" ? null : Guid.TryParse(command.Key, CultureInfo.InvariantCulture, out var id) ? id : Guid.Empty;
        return await unitOfWork.ExecuteInTransactionAsync<AdminReviewDto>(async token =>
        {
            var context = await loader.LoadAsync(studentId, phaseId, week, forUpdate: true, token);
            if (!context.IsSuccess)
                return context.Error!;
            if (context.Value.Review is not { } review)
                return ReviewErrors.NotSubmitted;
            AdminReviewDto dto;
            try
            {
                review.MarkLink(number, exerciseId, mark);
                dto = loader.Build(context.Value, number);
            }
            catch (DomainException e)
            {
                return ReviewErrors.From(e); // review.stale → 409, review.mark_invalid → 400, link không có → 404 review.not_found
            }
            await unitOfWork.SaveChangesAsync(token);
            return dto;
        }, ct);
    }

    private static LinkMark? ParseMark(string? text) => text switch
    {
        nameof(LinkMark.Ok) => LinkMark.Ok,
        nameof(LinkMark.NoAccess) => LinkMark.NoAccess,
        _ => null,
    };
}
