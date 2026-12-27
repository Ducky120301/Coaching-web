using Coaching.Domain.Common;
using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PlanDoseTests
{
    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    private static PlanDose Create(int? sets = null, string? reps = null, string? rir = null, string? rpe = null,
        int? rest = null) => PlanDose.Create(sets, reps, rir, rpe, rest, PlanDose.Default);

    // @ADR-f05a-phase-buoi-tap-004: phần không gửi lấy từ liều dự phòng
    [Fact]
    public void ADR004_Missing_values_come_from_the_fallback() =>
        Assert.Equal(new PlanDose(4, "6-8", "2", 60), PlanDose.Create(null, null, null, null, null, new PlanDose(4, "6-8", "2", 60)));

    // @BR-f05a-phase-buoi-tap-023
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void BR023_Sets_from_the_list_are_kept(int sets) => Assert.Equal(sets, Create(sets: sets).Sets);

    // @BR-f05a-phase-buoi-tap-023: 7 sets → không lưu
    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void BR023_Sets_outside_the_list_are_rejected(int sets) =>
        Assert.Equal("plan.sets_invalid", ErrorOf(() => Create(sets: sets)));

    // @BR-f05a-phase-buoi-tap-024 @ADR-f05a-phase-buoi-tap-004: nhận "–" hoặc "-", lưu mã "-"
    [Theory]
    [InlineData("8–10", "8-10")]
    [InlineData("8-10", "8-10")]
    [InlineData("5–6", "5-6")]
    [InlineData("20–30", "20-30")]
    [InlineData("10–15", "10-15")]
    [InlineData("8–20", "8-20")]
    [InlineData("AMRAP", "AMRAP")]
    [InlineData("amrap", "AMRAP")]
    public void BR024_Reps_from_the_list_are_kept(string reps, string code) => Assert.Equal(code, Create(reps: reps).Reps);

    // @BR-f05a-phase-buoi-tap-024: 10–14 → không lưu
    [Theory]
    [InlineData("10–14")]
    [InlineData("10")]
    [InlineData("8-10-12")]
    public void BR024_Reps_outside_the_list_are_rejected(string reps) =>
        Assert.Equal("plan.reps_invalid", ErrorOf(() => Create(reps: reps)));

    // @BR-f05a-phase-buoi-tap-025
    [Theory]
    [InlineData("0", "0")]
    [InlineData("4", "4")]
    [InlineData("1–2", "1-2")]
    [InlineData("2-3", "2-3")]
    public void BR025_Rir_from_the_list_is_kept(string rir, string code) => Assert.Equal(code, Create(rir: rir).Rir);

    // @BR-f05a-phase-buoi-tap-025: RIR 5 → không lưu
    [Theory]
    [InlineData("5")]
    [InlineData("3-4")]
    [InlineData("-1")]
    public void BR025_Rir_outside_the_list_is_rejected(string rir) =>
        Assert.Equal("plan.rir_invalid", ErrorOf(() => Create(rir: rir)));

    // @BR-f05a-phase-buoi-tap-026: RPE = 10 − RIR cho từng đầu khoảng
    [Theory]
    [InlineData("2", "8")]
    [InlineData("1-2", "8-9")]
    [InlineData("0-1", "9-10")]
    [InlineData("0", "10")]
    [InlineData("4", "6")]
    [InlineData("2-3", "7-8")]
    public void BR026_Rpe_is_ten_minus_rir(string rir, string rpe) => Assert.Equal(rpe, Create(rir: rir).Rpe);

    // @BR-f05a-phase-buoi-tap-026: chỉ gửi RPE → RIR tự tính (RPE 9–10 → RIR 0–1)
    [Theory]
    [InlineData("9–10", "0-1")]
    [InlineData("8", "2")]
    [InlineData("7-8", "2-3")]
    public void BR026_Rpe_alone_is_converted_to_rir(string rpe, string rir) => Assert.Equal(rir, Create(rpe: rpe).Rir);

    // @BR-f05a-phase-buoi-tap-026
    [Fact]
    public void BR026_Rir_with_matching_rpe_is_accepted() => Assert.Equal("1-2", Create(rir: "1–2", rpe: "8–9").Rir);

    // @BR-f05a-phase-buoi-tap-026: RIR 2 cùng RPE 9 → không lưu
    [Fact]
    public void BR026_Rir_with_mismatched_rpe_is_rejected() =>
        Assert.Equal("plan.rpe_mismatch", ErrorOf(() => Create(rir: "2", rpe: "9")));

    // @BR-f05a-phase-buoi-tap-026: RPE ngoài danh sách → RIR suy ra không hợp lệ
    [Theory]
    [InlineData("5")]
    [InlineData("11")]
    [InlineData("x")]
    public void BR026_Rpe_outside_the_list_is_rejected(string rpe) =>
        Assert.Equal("plan.rir_invalid", ErrorOf(() => Create(rpe: rpe)));

    // @BR-f05a-phase-buoi-tap-027
    [Theory]
    [InlineData(45)]
    [InlineData(60)]
    [InlineData(90)]
    [InlineData(120)]
    [InlineData(150)]
    [InlineData(180)]
    [InlineData(240)]
    public void BR027_Rest_from_the_list_is_kept(int rest) => Assert.Equal(rest, Create(rest: rest).RestSeconds);

    // @BR-f05a-phase-buoi-tap-027: 100 giây → không lưu
    [Theory]
    [InlineData(100)]
    [InlineData(30)]
    [InlineData(300)]
    public void BR027_Rest_outside_the_list_is_rejected(int rest) =>
        Assert.Equal("plan.rest_invalid", ErrorOf(() => Create(rest: rest)));

    // @BR-f05a-phase-buoi-tap-034 ví dụ 1: 3 sets, 10–12, RIR 1–2, 90 giây → giữ nguyên
    [Fact]
    public void BR034_Library_dose_inside_the_lists_is_kept() =>
        Assert.Equal(new PlanDose(3, "10-12", "1-2", 90), PlanDose.FromLibrary(ExerciseDose.Create(3, 10, 12, 1, 2, 90)));

    // @BR-f05a-phase-buoi-tap-034 ví dụ 2: 8 sets, 10–14, RIR 1, 100 giây → 3 sets, 8–10, RIR 1, 120 giây
    [Fact]
    public void BR034_Library_values_outside_the_lists_fall_back_one_by_one() =>
        Assert.Equal(new PlanDose(3, "8-10", "1", 120), PlanDose.FromLibrary(ExerciseDose.Create(8, 10, 14, 1, 1, 100)));

    // @BR-f05a-phase-buoi-tap-034 ví dụ 3: chưa có liều → 3 sets, 8–10, RIR 1–2, 120 giây
    [Fact]
    public void BR034_Exercise_without_dose_gets_the_plan_default()
    {
        Assert.Equal(new PlanDose(3, "8-10", "1-2", 120), PlanDose.FromLibrary(ExerciseDose.Empty));
        Assert.Equal(PlanDose.Default, PlanDose.FromLibrary(null));
    }

    // @BR-f05a-phase-buoi-tap-034: reps đơn lẻ (10) không thuộc danh sách → mặc định; các giá trị khác giữ
    [Fact]
    public void BR034_Each_value_is_checked_separately() =>
        Assert.Equal(new PlanDose(5, "8-10", "2-3", 60), PlanDose.FromLibrary(ExerciseDose.Create(5, 10, 10, 2, 3, 60)));
}
