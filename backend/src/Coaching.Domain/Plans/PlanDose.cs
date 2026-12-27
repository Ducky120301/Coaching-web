using System.Globalization;
using Coaching.Domain.Common;
using Coaching.Domain.Exercises;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-004: liều của bài trong giáo án là bộ giá trị cố định. Mã dùng dấu "-" ("8-10", "1-2"); web hiển thị
/// "–". Chỉ lưu RIR; RPE luôn suy ra = 10 − RIR cho từng đầu khoảng (BR-f05a-phase-buoi-tap-026).
/// </summary>
public sealed record PlanDose(int Sets, string Reps, string Rir, int RestSeconds)
{
    // @BR-f05a-phase-buoi-tap-023
    public static readonly int[] SetsAllowed = { 1, 2, 3, 4, 5, 6 };

    // @BR-f05a-phase-buoi-tap-024
    public static readonly string[] RepsAllowed = { "5-6", "6-8", "8-10", "8-12", "8-20", "10-12", "10-15", "12-15", "15-20", "20-30", "AMRAP" };

    // @BR-f05a-phase-buoi-tap-025
    public static readonly string[] RirAllowed = { "0", "1", "2", "3", "4", "0-1", "1-2", "2-3" };

    // @BR-f05a-phase-buoi-tap-027
    public static readonly int[] RestAllowed = { 45, 60, 90, 120, 150, 180, 240 };

    // @BR-f05a-phase-buoi-tap-034: 3 sets, 8–10 reps, RIR 1–2, nghỉ 120 giây
    public static PlanDose Default => new(3, "8-10", "1-2", 120);

    // @BR-f05a-phase-buoi-tap-026
    public string Rpe => RpeFromRir(Rir);

    /// <summary>@BR-f05a-phase-buoi-tap-026: "2" → "8", "1-2" → "8-9" (mỗi đầu 10 − x, giữ thứ tự thấp–cao).</summary>
    public static string RpeFromRir(string rir) =>
        Flip(rir) ?? throw new ArgumentException($"RIR \"{rir}\" không hợp lệ.", nameof(rir));

    /// <summary>
    /// Liều từ thân request. Phần null lấy từ <paramref name="fallback"/> (dòng mới: liều mặc định — BR-f05a-phase-buoi-tap-034;
    /// dòng cũ: liều đang có). Nhận "–" hoặc "-"; gửi cả RIR lẫn RPE mà lệch → plan.rpe_mismatch; chỉ gửi RPE → đổi ra RIR.
    /// </summary>
    public static PlanDose Create(int? sets, string? reps, string? rir, string? rpe, int? rest, PlanDose fallback)
    {
        ArgumentNullException.ThrowIfNull(fallback);

        // @BR-f05a-phase-buoi-tap-023
        var setsValue = sets ?? fallback.Sets;
        if (!SetsAllowed.Contains(setsValue))
            throw new DomainException("plan.sets_invalid", "Sets phải là 1, 2, 3, 4, 5 hoặc 6.");

        // @BR-f05a-phase-buoi-tap-024
        var repsValue = Code(reps) ?? fallback.Reps;
        if (!RepsAllowed.Contains(repsValue))
            throw new DomainException("plan.reps_invalid",
                "Reps phải là 5–6, 6–8, 8–10, 8–12, 8–20, 10–12, 10–15, 12–15, 15–20, 20–30 hoặc AMRAP.");

        // @BR-f05a-phase-buoi-tap-025 @BR-f05a-phase-buoi-tap-026
        var rirValue = RirOf(Code(rir), Code(rpe)) ?? fallback.Rir;

        // @BR-f05a-phase-buoi-tap-027
        var restValue = rest ?? fallback.RestSeconds;
        if (!RestAllowed.Contains(restValue))
            throw new DomainException("plan.rest_invalid", "Thời gian nghỉ phải là 45, 60, 90, 120, 150, 180 hoặc 240 giây.");

        return new PlanDose(setsValue, repsValue, rirValue, restValue);
    }

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-034: lấy từng giá trị Sets/Reps/RIR/nghỉ của liều thư viện nếu thuộc danh sách giáo án
    /// (reps/RIR "a-b", hoặc "a" khi thấp = cao); giá trị còn lại lấy <see cref="Default"/>.
    /// </summary>
    public static PlanDose FromLibrary(ExerciseDose? libraryDose)
    {
        var fallback = Default;
        if (libraryDose is null)
            return fallback;

        var sets = libraryDose.Sets is { } s && SetsAllowed.Contains(s) ? s : fallback.Sets;
        var reps = RangeCode(libraryDose.RepsMin, libraryDose.RepsMax) is { } r && RepsAllowed.Contains(r) ? r : fallback.Reps;
        var rir = RangeCode(libraryDose.RirMin, libraryDose.RirMax) is { } i && RirAllowed.Contains(i) ? i : fallback.Rir;
        var rest = libraryDose.RestSeconds is { } t && RestAllowed.Contains(t) ? t : fallback.RestSeconds;
        return new PlanDose(sets, reps, rir, rest);
    }

    private static string? RirOf(string? rir, string? rpe)
    {
        if (rir is null && rpe is null)
            return null;

        if (rir is not null)
        {
            if (!RirAllowed.Contains(rir))
                throw new DomainException("plan.rir_invalid", "RIR phải là 0, 1, 2, 3, 4, 0–1, 1–2 hoặc 2–3.");
            if (rpe is not null && Flip(rpe) != rir)
                throw new DomainException("plan.rpe_mismatch", "RIR và RPE phải cộng lại bằng 10.");
            return rir;
        }

        var converted = Flip(rpe!);
        if (converted is null || !RirAllowed.Contains(converted))
            throw new DomainException("plan.rir_invalid", "RPE phải là 6, 7, 8, 9, 10, 7–8, 8–9 hoặc 9–10.");
        return converted;
    }

    /// <summary>Đổi RIR ↔ RPE: mỗi đầu thành 10 − x, sắp lại thấp–cao. Không đọc được (hoặc &gt; 10) → null.</summary>
    private static string? Flip(string code)
    {
        var parts = code.Split('-');
        if (parts.Length > 2)
            return null;

        var values = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value > 10)
                return null;
            values[i] = 10 - value;
        }

        if (values.Length == 1)
            return values[0].ToString(CultureInfo.InvariantCulture);
        var (low, high) = values[0] <= values[1] ? (values[0], values[1]) : (values[1], values[0]);
        return string.Create(CultureInfo.InvariantCulture, $"{low}-{high}");
    }

    /// <summary>Chuẩn hoá chữ người dùng gõ: bỏ khoảng trắng, "–" → "-", chữ in hoa. Trống → null.</summary>
    private static string? Code(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        return string.Concat(text.Where(c => !char.IsWhiteSpace(c))).Replace('–', '-').ToUpperInvariant();
    }

    private static string? RangeCode(int? min, int? max) => (min, max) switch
    {
        (null, null) => null,
        ({ } low, { } high) when low != high => string.Create(CultureInfo.InvariantCulture, $"{low}-{high}"),
        _ => (min ?? max)!.Value.ToString(CultureInfo.InvariantCulture),
    };
}
