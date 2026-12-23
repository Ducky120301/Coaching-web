using System.Text.RegularExpressions;
using Coaching.Domain.Common;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Import;

/// <summary>Một bài trong thư viện của coach (kể cả bài ẩn), khoá tên + khoá dụng cụ theo LibraryNameKey.</summary>
public sealed record LibraryExercise(Guid Id, string Name, string NameKey, string Equipment, string EquipmentKey, bool IsHidden, PlanDose DefaultDose);

public sealed record LibraryFood(Guid Id, string Name, string NameKey, FoodUnit Unit, bool IsHidden);

/// <summary>Kết quả khớp một tên: <see cref="Item"/> = mục đang hiện khớp; không thì <see cref="Reason"/> (UnmatchedReasons) và, nếu lý do là
/// "hidden", <see cref="HiddenItem"/> = mục ẩn trùng tên.</summary>
public sealed record LibraryMatch<T>(T? Item, string? Reason, T? HiddenItem) where T : class;

/// <summary>Lý do tên trong file chưa khớp thư viện (mã gửi web).</summary>
public static class UnmatchedReasons
{
    public const string Missing = "missing";
    public const string Hidden = "hidden";
    public const string Ambiguous = "ambiguous";
    public const string Equipment = "equipment";
}

/// <summary>
/// @ADR-f15-import-giao-an-claude-005: thư viện bài + danh mục + thực phẩm của coach nạp MỘT lần (3 truy vấn — NFR-f15-import-giao-an-claude-003),
/// tra theo khoá. Khoá bài = LibraryNameKey(tên bỏ tiền tố ^[A-Z]\d*\.\s*) | LibraryNameKey(dụng cụ); khớp khi đúng một bài đang hiện cùng khoá.
/// Khoá thực phẩm = LibraryNameKey(tên). NFR-f15-import-giao-an-claude-002: chỉ thư viện của coach đang đăng nhập.
/// </summary>
public sealed class ImportLibraryIndex
{
    private static readonly Regex OrderPrefix = new(@"^[A-Z]\d*\.\s*", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private readonly Dictionary<Guid, LibraryExercise> _exercises;
    private readonly ILookup<string, LibraryExercise> _exercisesByName;
    private readonly Dictionary<Guid, LibraryFood> _foods;
    private readonly ILookup<string, LibraryFood> _foodsByName;

    private ImportLibraryIndex(IReadOnlyList<LibraryExercise> exercises, IReadOnlyList<LibraryFood> foods)
    {
        _exercises = exercises.ToDictionary(e => e.Id);
        _exercisesByName = exercises.ToLookup(e => e.NameKey, StringComparer.Ordinal);
        _foods = foods.ToDictionary(f => f.Id);
        _foodsByName = foods.ToLookup(f => f.NameKey, StringComparer.Ordinal);
    }

    public static async Task<ImportLibraryIndex> LoadAsync(IExerciseRepository exercises, IExerciseCategoryRepository categories,
        IFoodRepository foods, Guid coachId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(exercises);
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(foods);

        var allExercises = await exercises.ListAllAsync(coachId, ct);
        var catalog = (await categories.ListAsync(coachId, ct)).ToDictionary(c => c.Id);
        var allFoods = await foods.ListAllAsync(coachId, ct);

        var libraryExercises = allExercises.Select(e =>
        {
            var equipment = catalog.GetValueOrDefault(e.EquipmentId);
            return new LibraryExercise(e.Id, e.Name, e.NameKey, equipment?.Name ?? "", equipment?.NameKey ?? "", e.IsHidden,
                PlanDose.FromLibrary(e.Dose));
        }).ToList();
        var libraryFoods = allFoods.Select(f => new LibraryFood(f.Id, f.Name, f.NameKey, f.Unit, f.IsHidden)).ToList();
        return new ImportLibraryIndex(libraryExercises, libraryFoods);
    }

    /// <summary>"A. Rack Pull" / "C1. Cable Crossover" → "Rack Pull" / "Cable Crossover".</summary>
    public static string StripOrder(string? name) => OrderPrefix.Replace((name ?? "").Trim(), "", 1);

    public static string ExerciseKey(string? fileName, string? equipment) =>
        $"{LibraryNameKey.For(StripOrder(fileName))}|{LibraryNameKey.For(equipment)}";

    public static string FoodKey(string? fileName) => LibraryNameKey.For(fileName);

    // @BR-f15-import-giao-an-claude-012: trùng tên (bỏ tiền tố, không phân biệt hoa thường và dấu) và trùng dụng cụ, bài đang hiện
    public LibraryMatch<LibraryExercise> MatchExercise(string? fileName, string? equipment)
    {
        var sameName = _exercisesByName[LibraryNameKey.For(StripOrder(fileName))].ToList();
        var equipmentKey = LibraryNameKey.For(equipment);
        var sameEquipment = sameName.Where(e => e.EquipmentKey == equipmentKey).ToList();
        var visible = sameEquipment.Where(e => !e.IsHidden).ToList();
        if (visible.Count == 1)
            return new LibraryMatch<LibraryExercise>(visible[0], null, null);
        if (visible.Count > 1)
            return new LibraryMatch<LibraryExercise>(null, UnmatchedReasons.Ambiguous, null);
        if (sameEquipment.Count > 0)
            return new LibraryMatch<LibraryExercise>(null, UnmatchedReasons.Hidden, sameEquipment[0]);
        return new LibraryMatch<LibraryExercise>(null, sameName.Count > 0 ? UnmatchedReasons.Equipment : UnmatchedReasons.Missing, null);
    }

    // @BR-f15-import-giao-an-claude-013: trùng tên (không phân biệt hoa thường và dấu), thực phẩm đang hiện
    public LibraryMatch<LibraryFood> MatchFood(string? fileName)
    {
        var sameName = _foodsByName[FoodKey(fileName)].ToList();
        var visible = sameName.Where(f => !f.IsHidden).ToList();
        if (visible.Count == 1)
            return new LibraryMatch<LibraryFood>(visible[0], null, null);
        if (visible.Count > 1)
            return new LibraryMatch<LibraryFood>(null, UnmatchedReasons.Ambiguous, null);
        return sameName.Count > 0
            ? new LibraryMatch<LibraryFood>(null, UnmatchedReasons.Hidden, sameName[0])
            : new LibraryMatch<LibraryFood>(null, UnmatchedReasons.Missing, null);
    }

    /// <summary>Bài coach chọn tay — chỉ bài đang hiện của chính coach (NFR-f15-import-giao-an-claude-002).</summary>
    public LibraryExercise? VisibleExercise(Guid id) => _exercises.TryGetValue(id, out var e) && !e.IsHidden ? e : null;

    public LibraryFood? VisibleFood(Guid id) => _foods.TryGetValue(id, out var f) && !f.IsHidden ? f : null;

    public string? ExerciseName(Guid id) => _exercises.GetValueOrDefault(id)?.Name;

    public string? FoodName(Guid id) => _foods.GetValueOrDefault(id)?.Name;
}
