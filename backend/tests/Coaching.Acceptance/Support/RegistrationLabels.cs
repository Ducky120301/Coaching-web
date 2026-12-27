using System.Text.Json;
using System.Text.Json.Nodes;
using Coaching.Domain.Students;

namespace Coaching.Acceptance.Support;

/// <summary>Tên mục trong living doc → mã mục JSON của `registration` (@ADR-f02-import-excel-001: mục theo Google Form).</summary>
public static class RegistrationLabels
{
    public static readonly IReadOnlyDictionary<string, string> Codes = new Dictionary<string, string>
    {
        ["Gói đã mua"] = "pack",
        ["Giá"] = "price",
        ["Ngày chuyển khoản"] = "transferDate",
        ["Tuổi"] = "age",
        ["Chiều cao"] = "heightCm",
        ["Cân nặng"] = "weightKg",
        ["Mục tiêu tập luyện"] = "trainingGoal",
        ["Số buổi tập mỗi tuần"] = "sessionsPerWeek",
        ["Mức độ căng thẳng"] = "stressLevel",
        ["Số năm tập luyện"] = "trainingYears", // @BR-f02-import-excel-003
        ["Mỡ cơ thể và cách đo"] = "bodyFatAndMethod", // @BR-f02-import-excel-004
        ["Cân nặng và chiều cao trước khi tập tạ"] = "weightHeightBeforeLifting", // @BR-f02-import-excel-005
        ["Link ảnh toàn thân"] = "bodyPhotoUrl", // @BR-f02-import-excel-006
    };

    /// <summary>Đặt mục <paramref name="code"/> = <paramref name="text"/> (null = để trống) — PO đổi 2026-12-27: mọi mục là chữ tự do.</summary>
    public static RegistrationInput With(RegistrationInput input, string code, string? text)
    {
        var json = JsonSerializer.SerializeToNode(input, JsonSerializerOptions.Web)!.AsObject();
        json[code] = text is null ? null : JsonValue.Create(text);
        return json.Deserialize<RegistrationInput>(JsonSerializerOptions.Web)!;
    }

    public static void AssertValue(RegistrationInput registration, string code, string expected)
    {
        var node = JsonSerializer.SerializeToNode(registration, JsonSerializerOptions.Web)![code];
        Assert.NotNull(node);
        Assert.Equal(expected, node!.GetValue<string>());
    }
}
