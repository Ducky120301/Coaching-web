using System.Text.Json;
using System.Text.Json.Serialization;
using Coaching.Domain.Foods;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Seeding;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-006 NFR-f04-thu-vien-thuc-pham-003: thư viện thực phẩm ban đầu của coach — 95 thực phẩm prototype
/// (Phụ lục tech-design: giữ nguyên tên, nhóm, số liệu; spoon → Spoon (muỗng); 3 món không tính macro). Chạy lúc khởi động ở MỌI
/// môi trường; mỗi coach được xét đúng một lần (bảng FoodLibrarySeeds): thư viện trống → nạp 95 thực phẩm; đã có thực phẩm → chỉ
/// đánh dấu. Không bao giờ nạp lại, ghi đè hay nhân đôi. Host test tắt bằng Seed:FoodLibrary=false.
/// </summary>
public static class FoodLibrarySeeder
{
    public const string EnabledKey = "Seed:FoodLibrary";
    internal const string ResourceName = "Coaching.Infrastructure.Seeding.foods.seed.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerOptions.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task SeedAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct = default)
    {
        var coachIds = await db.Coaches
            .Where(coach => !db.Set<FoodLibrarySeed>().Any(s => s.CoachId == coach.Id))
            .Select(coach => coach.Id)
            .ToListAsync(ct);
        if (coachIds.Count == 0)
            return;

        var seeds = Load();
        foreach (var coachId in coachIds)
            await SeedCoachAsync(db, coachId, seeds, now, ct);
    }

    internal static async Task<int> SeedCoachAsync(AppDbContext db, Guid coachId, IReadOnlyList<SeedFood> seeds,
        DateTimeOffset now, CancellationToken ct)
    {
        var added = 0;
        if (!await db.Foods.AnyAsync(f => f.CoachId == coachId, ct))
        {
            foreach (var seed in seeds)
            {
                // cùng luật với coach nhập tay (BR-f04-thu-vien-thuc-pham-001, 003, 004, 006, 007, 012)
                var food = Food.Create(coachId, seed.Name, seed.Group, seed.Unit);
                food.SetNutrition(FoodNutrition.Create(seed.Kcal, seed.Carb, seed.Fat, seed.Protein));
                db.Foods.Add(food);
            }
            added = seeds.Count;
        }

        db.Set<FoodLibrarySeed>().Add(new FoodLibrarySeed(coachId, now, added));
        await db.SaveChangesAsync(ct);
        return added;
    }

    internal static IReadOnlyList<SeedFood> Load()
    {
        using var stream = typeof(FoodLibrarySeeder).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Thiếu resource nhúng {ResourceName}.");
        return JsonSerializer.Deserialize<List<SeedFood>>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"{ResourceName} rỗng.");
    }

    /// <summary>Một dòng của foods.seed.json: nhóm/đơn vị là mã enum; số liệu null cả 4 = không tính macro.</summary>
    internal sealed record SeedFood(
        string Name, FoodGroup Group, FoodUnit Unit, decimal? Kcal, decimal? Carb, decimal? Fat, decimal? Protein);
}
