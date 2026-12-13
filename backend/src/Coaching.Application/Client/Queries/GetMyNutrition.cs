using Coaching.Application.Common;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @BR-f11-hom-nay-lich-dinh-duong-022 @BR-f11-hom-nay-lich-dinh-duong-023: GET /api/client/me/nutrition — dinh dưỡng của phase hiện tại của học viên trong
/// token (NFR-f11-hom-nay-lich-dinh-duong-001). Phase hiện tại chưa có nội dung (Đã lên lịch) hoặc chưa có phase → MyNutritionDto.Empty.
/// </summary>
public sealed class GetMyNutritionHandler(StudentPlanReader reader)
{
    public async Task<Result<MyNutritionDto>> HandleAsync(CancellationToken ct = default)
    {
        var context = await reader.LoadAsync(ct);
        if (!context.IsSuccess)
            return context.Error!;
        return await reader.LoadCurrentAsync(context.Value, ct) is { } view
            ? MyNutritionViews.From(view.Phase, context.Value.Today)
            : MyNutritionDto.Empty;
    }
}
