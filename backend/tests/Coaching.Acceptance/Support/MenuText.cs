using System.Globalization;
using System.Text.RegularExpressions;

namespace Coaching.Acceptance.Support;

/// <summary>Chữ của living doc thực đơn: lượng "250 gram", "2 quả", "1,5 scoop" ↔ (số, mã đơn vị API).</summary>
public static class MenuText
{
    /// <summary>Nhãn đơn vị trong living doc (dùng trong regex của step).</summary>
    public const string UnitPattern = "gram|quả|scoop|muỗng|thìa";

    /// <summary>"250 gram" → (250, "Gram"); "1,5 scoop" → (1.5, "Scoop").</summary>
    public static (decimal Quantity, string UnitCode) Amount(string text)
    {
        var m = Regex.Match(text.Trim(), @"^([\d,]+) (" + UnitPattern + ")$");
        Assert.True(m.Success, $"Không đọc được lượng \"{text}\".");
        return (FoodApi.Number(m.Groups[1].Value), FoodApi.Units[m.Groups[2].Value]);
    }

    /// <summary>(1.5, "Scoop") → "1,5 scoop"; (250.0, "Gram") → "250 gram".</summary>
    public static string Show(decimal q, string unitCode) =>
        $"{q.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',')} {FoodApi.Units.Single(u => u.Value == unitCode).Key}";
}
