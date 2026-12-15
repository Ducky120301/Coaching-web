using System.Globalization;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-019: tóm tắt thay đổi của một phiên bản so với bản liền trước — hàm thuần, lưu sẵn vào
/// PhaseVersion.Changes lúc tạo / sửa. Buổi ghép theo Id rồi theo tên; bài theo Id rồi theo bài thư viện; bữa theo Id rồi tên; món theo Id rồi thực
/// phẩm. Khác nhau mà không có câu riêng → <see cref="Other"/>; y hệt (<see cref="PhaseContent.SameAs"/>) → rỗng.
/// </summary>
public static class PhaseContentDiff
{
    public const string Other = "Đổi nội dung khác";

    /// <summary>@ADR-f13-tien-do-hoc-vien-004: dòng tóm tắt về thực đơn gốc — phía học viên bỏ dòng này (NFR-f13-tien-do-hoc-vien-002).</summary>
    public const string OriginalMenuLine = "Chốt lại thực đơn gốc";

    private static readonly NumberFormatInfo Vietnamese = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    private static readonly (CheckInMetric Metric, string Label)[] CheckInLabels =
    [
        (CheckInMetric.Weight, "cân nặng"), (CheckInMetric.Steps, "bước"), (CheckInMetric.Sleep, "ngủ"),
        (CheckInMetric.Adherence, "tuân thủ"), (CheckInMetric.Waist, "vòng eo"),
    ];

    public static IReadOnlyList<string> Describe(PhaseContent before, PhaseContent after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        var lines = new List<string>();
        if (before.Name != after.Name)
            lines.Add("Đổi tên phase");
        if (before.Goal != after.Goal)
            lines.Add("Đổi mục tiêu");
        if (before.ScheduleNote != after.ScheduleNote)
            lines.Add("Đổi ghi chú lịch tuần");
        if (before.SessionsPerWeek != after.SessionsPerWeek)
            lines.Add($"Số buổi mỗi tuần: {before.SessionsPerWeek} → {after.SessionsPerWeek}");
        Sessions(before.Sessions, after.Sessions, lines);
        Menu(before.Meals, after.Meals, lines);
        if (!SameOriginals(before.OriginalMeals, after.OriginalMeals))
            lines.Add(OriginalMenuLine);
        if (!before.Supplements.SequenceEqual(after.Supplements))
            lines.Add("Đổi thực phẩm bổ sung");
        // @BR-f05b-thuc-don-chi-tieu-036: đơn vị như ô chỉ tiêu của coach — bước không ghi đơn vị ("10.000–12.000")
        Target("bước", null, before.Targets.Steps, after.Targets.Steps, lines);
        Target("ngủ", "giờ", before.Targets.Sleep, after.Targets.Sleep, lines);
        Target("nước", "lít", before.Targets.Water, after.Targets.Water, lines);
        Target("muối", "gram", before.Targets.Salt, after.Targets.Salt, lines);
        if (before.Targets.Weight != after.Targets.Weight)
            lines.Add("Đổi chỉ tiêu cân nặng");
        foreach (var (metric, label) in CheckInLabels)
        {
            var had = before.CheckInMetrics.HasFlag(metric);
            var has = after.CheckInMetrics.HasFlag(metric);
            if (!had && has)
                lines.Add($"Check-in: thêm {label}");
            else if (had && !has)
                lines.Add($"Check-in: bỏ {label}");
        }

        // tóm tắt chỉ để hiển thị — khác nhau mà chưa có câu riêng vẫn phải có một dòng (BR-026 dựa trên SameAs, không dựa trên số dòng)
        if (lines.Count == 0 && !before.SameAs(after))
            lines.Add(Other);
        return lines;
    }

    private static void Sessions(IReadOnlyList<SessionContent> before, IReadOnlyList<SessionContent> after, List<string> lines)
    {
        var unmatched = before.ToList();
        var order = new List<int>();
        foreach (var next in after)
        {
            var prev = unmatched.Find(s => s.Id == next.Id) ?? unmatched.Find(s => s.Name == next.Name);
            if (prev is null)
            {
                lines.Add($"Thêm buổi {next.Name}");
                continue;
            }

            unmatched.Remove(prev);
            order.Add(IndexOf(before, prev));
            if (prev.Name != next.Name)
                lines.Add($"Đổi tên buổi {prev.Name} → {next.Name}");
            if (prev.Weekday != next.Weekday)
                lines.Add($"Buổi {next.Name}: đổi ngày trong tuần");
            if (prev.Type != next.Type || prev.MuscleGroups != next.MuscleGroups || prev.DurationMinutes != next.DurationMinutes
                || prev.Note != next.Note)
                lines.Add($"Buổi {next.Name}: đổi thông tin buổi");
            Exercises(next.Name, prev.Exercises, next.Exercises, lines);
        }

        lines.AddRange(unmatched.Select(s => $"Bỏ buổi {s.Name}"));
        if (Reordered(order))
            lines.Add("Đổi thứ tự buổi");
    }

    private static void Exercises(string session, IReadOnlyList<SessionExerciseContent> before, IReadOnlyList<SessionExerciseContent> after,
        List<string> lines)
    {
        var unmatched = before.Select((row, index) => (Row: row, Index: index)).ToList();
        var order = new List<int>();
        foreach (var next in after)
        {
            var found = unmatched.FindIndex(x => x.Row.Id == next.Id);
            if (found < 0)
                found = unmatched.FindIndex(x => x.Row.ExerciseId == next.ExerciseId);
            if (found < 0)
            {
                lines.Add($"Thêm bài {next.Snapshot.Name} vào {session}");
                continue;
            }

            var (prev, index) = unmatched[found];
            unmatched.RemoveAt(found);
            order.Add(index);
            var name = next.Snapshot.Name;
            if (prev.Dose.Sets != next.Dose.Sets)
                lines.Add($"{name}: {prev.Dose.Sets} → {next.Dose.Sets} set");
            if (prev.Dose.Reps != next.Dose.Reps)
                lines.Add($"{name}: reps {Range(prev.Dose.Reps)} → {Range(next.Dose.Reps)}");
            if (prev.Dose.Rir != next.Dose.Rir)
                lines.Add($"{name}: RIR {Range(prev.Dose.Rir)} → {Range(next.Dose.Rir)}");
            if (prev.Dose.RestSeconds != next.Dose.RestSeconds)
                lines.Add($"{name}: nghỉ {prev.Dose.RestSeconds} → {next.Dose.RestSeconds} giây");
            if (prev.Note != next.Note)
                lines.Add($"{name}: đổi ghi chú");
        }

        lines.AddRange(unmatched.Select(x => $"Bỏ bài {x.Row.Snapshot.Name} khỏi {session}"));
        if (Reordered(order))
            lines.Add($"Buổi {session}: đổi thứ tự bài");
    }

    private static void Menu(IReadOnlyList<MealContent> before, IReadOnlyList<MealContent> after, List<string> lines)
    {
        var unmatched = before.ToList();
        var order = new List<int>();
        foreach (var next in after)
        {
            var prev = unmatched.Find(m => m.Id == next.Id) ?? unmatched.Find(m => m.Name == next.Name);
            if (prev is null)
            {
                lines.Add($"Thực đơn: thêm bữa {next.Name}");
                lines.AddRange(next.Items.Select(i => $"Thực đơn: thêm {Food(i.Snapshot, i.Quantity)}"));
                continue;
            }

            unmatched.Remove(prev);
            order.Add(IndexOf(before, prev));
            if (prev.Name != next.Name)
                lines.Add($"Thực đơn: đổi tên bữa {prev.Name} → {next.Name}");
            if (prev.StartTime != next.StartTime || prev.EndTime != next.EndTime)
                lines.Add($"Thực đơn: đổi giờ {next.Name}");
            var items = prev.Items.ToList();
            var itemOrder = new List<int>();
            foreach (var item in next.Items)
            {
                var old = items.Find(i => i.Id == item.Id) ?? items.Find(i => i.FoodId == item.FoodId);
                if (old is null)
                {
                    lines.Add($"Thực đơn: thêm {Food(item.Snapshot, item.Quantity)}");
                    continue;
                }

                items.Remove(old);
                itemOrder.Add(IndexOf(prev.Items, old));
                if (old.FoodId != item.FoodId)
                    lines.Add($"Thực đơn: {old.Snapshot.Name} → {Food(item.Snapshot, item.Quantity)}");
                else if (old.Quantity != item.Quantity)
                    lines.Add($"Thực đơn: {item.Snapshot.Name} {Number(old.Quantity)} → {Number(item.Quantity)} {Unit(item.Snapshot.Unit)}");
            }

            lines.AddRange(items.Select(i => $"Thực đơn: bỏ {i.Snapshot.Name}"));
            if (Reordered(itemOrder))
                lines.Add($"Thực đơn: {next.Name} đổi thứ tự món");
        }

        lines.AddRange(unmatched.Select(m => $"Thực đơn: bỏ bữa {m.Name}"));
        if (Reordered(order))
            lines.Add("Thực đơn: đổi thứ tự bữa");
    }

    /// <summary>Vị trí cũ của các dòng còn giữ, theo thứ tự mới — không tăng dần nghĩa là coach đã đổi thứ tự.</summary>
    private static bool Reordered(List<int> previousIndexes) => !previousIndexes.SequenceEqual(previousIndexes.Order());

    private static int IndexOf<T>(IReadOnlyList<T> list, T item) where T : class
    {
        for (var i = 0; i < list.Count; i++)
            if (ReferenceEquals(list[i], item))
                return i;
        return -1;
    }

    private static bool SameOriginals(IReadOnlyList<OriginalMealContent> a, IReadOnlyList<OriginalMealContent> b) =>
        a.Count == b.Count && a.Zip(b).All(p =>
            p.First.Name == p.Second.Name && p.First.StartTime == p.Second.StartTime && p.First.EndTime == p.Second.EndTime
            && p.First.Items.Select(i => (i.FoodId, i.Snapshot, i.Quantity))
                .SequenceEqual(p.Second.Items.Select(i => (i.FoodId, i.Snapshot, i.Quantity))));

    private static void Target(string label, string? unit, ActivityTarget? before, ActivityTarget? after, List<string> lines)
    {
        if (before != after)
            lines.Add($"Chỉ tiêu {label}: {TargetText(before, unit)} → {TargetText(after, unit)}");
    }

    private static string TargetText(ActivityTarget? target, string? unit)
    {
        if (target is null)
            return "chưa đặt";
        var value = target switch
        {
            { Kind: TargetKind.Range, To: { } to } => $"{Number(target.From)}–{Number(to)}",
            { Kind: TargetKind.AtLeast } => $"từ {Number(target.From)}",
            _ => Number(target.From),
        };
        return unit is null ? value : $"{value} {unit}";
    }

    private static string Food(FoodSnapshot snapshot, decimal quantity) => $"{snapshot.Name} {Number(quantity)} {Unit(snapshot.Unit)}";

    private static string Unit(FoodUnit unit) => unit switch
    {
        FoodUnit.Piece => "quả",
        FoodUnit.Scoop => "scoop",
        FoodUnit.Spoon => "muỗng",
        FoodUnit.Teaspoon => "thìa",
        _ => "g",
    };

    private static string Number(decimal value) => value.ToString("#,##0.##", Vietnamese);

    private static string Range(string code) => code.Replace('-', '–');
}
