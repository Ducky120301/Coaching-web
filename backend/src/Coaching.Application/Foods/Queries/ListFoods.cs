using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Queries;

/// <summary>
/// @BR-f04-thu-vien-thuc-pham-008: <paramref name="Hidden"/> mặc định false — danh sách không gồm thực phẩm đã ẩn.
/// <paramref name="Group"/>: mã nhóm (ADR-f04-thu-vien-thuc-pham-003), trống = mọi nhóm.
/// </summary>
public sealed record ListFoodsQuery(string? Q, string? Group, bool Hidden);

public sealed class ListFoodsHandler(CurrentCoach currentCoach, IFoodRepository foods)
{
    public async Task<Result<IReadOnlyList<FoodListItemDto>>> HandleAsync(ListFoodsQuery query, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        FoodGroup? group = null;
        if (!string.IsNullOrWhiteSpace(query.Group))
        {
            if (!FoodClassification.TryParseGroup(query.Group, out var parsed))
                return FoodErrors.GroupInvalid; // 400 request.invalid
            group = parsed;
        }

        // @BR-f04-thu-vien-thuc-pham-010 @ADR-f04-thu-vien-thuc-pham-002: từ khoá chuẩn hoá giống SearchKey
        // @BR-f04-thu-vien-thuc-pham-011: nhóm + từ khoá kết hợp (AND)
        var filter = new FoodFilter(LibraryNameKey.For(query.Q), group, query.Hidden);
        var rows = await foods.ListAsync(coach.Id, filter, ct);

        IReadOnlyList<FoodListItemDto> items = rows.Select(FoodListItemDto.From).ToList();
        return Result<IReadOnlyList<FoodListItemDto>>.Success(items);
    }
}
