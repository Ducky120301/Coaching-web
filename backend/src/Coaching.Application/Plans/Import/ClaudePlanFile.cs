using System.Text.Json;
using System.Text.Json.Serialization;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-003: hình dạng khối JSON &lt;script type="application/json" id="plan"&gt; của trang giáo án Claude (không
/// có schema chính thức — theo file mẫu 23/12/2026). Chỉ khai báo phần được nhập; mọi trường khác (thuật ngữ, gói, cấp độ, tổng quan, coach,
/// tổng macro dự kiến, tên học viên) bị bỏ qua khi đọc (@BR-f15-import-giao-an-claude-004).
/// </summary>
public sealed record ClaudePlanFile(ClaudePlanClient? Client, IReadOnlyList<ClaudePhase>? Phases);

/// <summary>@BR-f15-import-giao-an-claude-004: chỉ đọc ngày bắt đầu ("yyyy-MM-dd") — tên học viên trong file không được đọc.</summary>
public sealed record ClaudePlanClient(string? StartDate);

/// <summary>Một phase trong file: <see cref="N"/> = số buổi mỗi tuần, <see cref="Target"/> = mục tiêu.</summary>
public sealed record ClaudePhase(
    string? Name,
    int? Weeks,
    int? N,
    string? Target,
    ClaudeSchedule? Schedule,
    IReadOnlyList<ClaudeSession>? Sessions,
    ClaudeTargets? Targets,
    ClaudeNutrition? Nutrition);

/// <summary>Lịch tuần: <see cref="Days"/>[0] = Thứ Hai … [6] = Chủ nhật; giá trị = key buổi, null = nghỉ.</summary>
public sealed record ClaudeSchedule(IReadOnlyList<string?>? Days, string? Note);

public sealed record ClaudeSession(string? Key, string? Code, string? Name, string? Muscles, IReadOnlyList<ClaudeExercise>? Exercises);

/// <summary>Sets/reps/RIR/nghỉ đọc như chữ (file ghi số hoặc chữ: 2, "6–8", "120s"). Video trong file bị bỏ qua (@BR-f15-import-giao-an-claude-015).</summary>
public sealed record ClaudeExercise(
    string? Name,
    string? Option,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Sets,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Reps,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Rir,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Rest,
    string? Bench,
    string? Grip,
    string? Note);

public sealed record ClaudeTargets(
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Steps,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Water,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Salt);

public sealed record ClaudeNutrition(IReadOnlyList<ClaudeMeal>? Meals, IReadOnlyList<ClaudeSupplementGroup>? SuppGroups);

/// <summary><see cref="Time"/> = ["07:00", "08:00"] hoặc ["", ""].</summary>
public sealed record ClaudeMeal(string? Name, IReadOnlyList<string?>? Time, IReadOnlyList<ClaudeMealItem>? Items);

/// <summary>Món ghi dạng mảng [lượng, tên, C, F, P, kcal] — chỉ đọc lượng và tên (macro theo thư viện — @BR-f15-import-giao-an-claude-015).</summary>
[JsonConverter(typeof(ClaudeMealItemConverter))]
public sealed record ClaudeMealItem(string? Quantity, string? Name);

public sealed record ClaudeSupplementGroup(string? Title, IReadOnlyList<ClaudeSupplement>? Items);

public sealed record ClaudeSupplement(string? Name, string? Dose);

/// <summary>Đọc chuỗi hoặc số thành chữ ("2", "120s"); null / true / false / object / array → null.</summary>
public sealed class ClaudeTextConverter : JsonConverter<string?>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return reader.GetString();
            case JsonTokenType.Number:
                using (var number = JsonDocument.ParseValue(ref reader))
                    return number.RootElement.GetRawText();
            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}

/// <summary>Món [lượng, tên, …] → <see cref="ClaudeMealItem"/>; phần tử không phải mảng → JSON hỏng (file bị từ chối).</summary>
public sealed class ClaudeMealItemConverter : JsonConverter<ClaudeMealItem>
{
    public override ClaudeMealItem Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
            throw new JsonException("Món trong thực đơn phải là mảng [lượng, tên, …].");
        var parts = root.EnumerateArray().ToList();
        return new ClaudeMealItem(parts.Count > 0 ? Text(parts[0]) : null, parts.Count > 1 ? Text(parts[1]) : null);
    }

    public override void Write(Utf8JsonWriter writer, ClaudeMealItem value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        writer.WriteStartArray();
        writer.WriteStringValue(value.Quantity);
        writer.WriteStringValue(value.Name);
        writer.WriteEndArray();
    }

    private static string? Text(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.GetRawText(),
        _ => null,
    };
}
