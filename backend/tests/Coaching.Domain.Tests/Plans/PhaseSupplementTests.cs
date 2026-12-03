using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseSupplementTests
{
    private static Phase NewPhase() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));

    private static SupplementDraft Draft(string? name = "Creatine", string? group = "PreWorkout", string? dose = null,
        string? timing = null) => new(name, dose, group, timing);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    private static PhaseSupplement Single(Phase phase) => Assert.Single(phase.Supplements);

    // @BR-f05b-thuc-don-chi-tieu-028: chữ tự do (không cần có trong thư viện thực phẩm), bỏ khoảng trắng đầu/cuối
    [Fact]
    public void BR028_Name_is_free_text_and_trimmed()
    {
        var phase = NewPhase();

        phase.ReplaceSupplements([Draft("  Vitamin D3 & K2  ", "Vitamin")]);

        Assert.Equal("Vitamin D3 & K2", Single(phase).Name);
    }

    // @BR-f05b-thuc-don-chi-tieu-028
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BR028_Name_is_required(string? name) =>
        Assert.Equal("supplement.name_required", ErrorOf(() => NewPhase().ReplaceSupplements([Draft(name)])));

    // @BR-f05b-thuc-don-chi-tieu-028: tối đa 100 ký tự sau khi trim
    [Fact]
    public void BR028_Name_is_at_most_100_characters()
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(" " + new string('a', 100) + " ")]);
        Assert.Equal(100, Single(phase).Name.Length);

        Assert.Equal("supplement.name_too_long", ErrorOf(() => phase.ReplaceSupplements([Draft(new string('a', 101))])));
    }

    // @BR-f05b-thuc-don-chi-tieu-029: liều tự do, không bắt buộc, ≤ 100
    [Theory]
    [InlineData("5 gram", "5 gram")]
    [InlineData("1 serving", "1 serving")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void BR029_Dose_is_optional_free_text(string? dose, string? expected)
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(dose: dose)]);
        Assert.Equal(expected, Single(phase).Dose);
    }

    // @BR-f05b-thuc-don-chi-tieu-029
    [Fact]
    public void BR029_Dose_is_at_most_100_characters()
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(dose: new string('d', 100))]);

        Assert.Equal("supplement.dose_too_long", ErrorOf(() => phase.ReplaceSupplements([Draft(dose: new string('d', 101))])));
    }

    // @BR-f05b-thuc-don-chi-tieu-031: thời điểm tự do, không bắt buộc, ≤ 100
    [Theory]
    [InlineData("Trước buổi tập", "Trước buổi tập")]
    [InlineData("Bữa sáng 07:00–08:00", "Bữa sáng 07:00–08:00")]
    [InlineData("", null)]
    public void BR031_Timing_is_optional_free_text(string? timing, string? expected)
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(timing: timing)]);
        Assert.Equal(expected, Single(phase).Timing);
    }

    // @BR-f05b-thuc-don-chi-tieu-031
    [Fact]
    public void BR031_Timing_is_at_most_100_characters()
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(timing: new string('t', 100))]);

        Assert.Equal("supplement.timing_too_long",
            ErrorOf(() => phase.ReplaceSupplements([Draft(timing: new string('t', 101))])));
    }

    // @BR-f05b-thuc-don-chi-tieu-030 OQ-18: nhóm bắt buộc
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BR030_Group_is_required(string? group) =>
        Assert.Equal("supplement.group_required", ErrorOf(() => NewPhase().ReplaceSupplements([Draft(group: group)])));

    // @BR-f05b-thuc-don-chi-tieu-030: chỉ đúng 4 mã nhóm
    [Theory]
    [InlineData("Protein")]
    [InlineData("preworkout")]
    [InlineData("1")]
    [InlineData("PreWorkout,Vitamin")]
    public void BR030_Group_outside_the_four_is_invalid(string group) =>
        Assert.Equal("supplement.group_invalid", ErrorOf(() => NewPhase().ReplaceSupplements([Draft(group: group)])));

    // @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033 @ADR-f05b-thuc-don-chi-tieu-011:
    // ngày áp dụng suy ra từ nhóm, không lưu
    [Theory]
    [InlineData("PreWorkout", SupplementGroup.PreWorkout, SupplementSchedule.TrainingDays)]
    [InlineData("PostWorkout", SupplementGroup.PostWorkout, SupplementSchedule.TrainingDays)]
    [InlineData("Vitamin", SupplementGroup.Vitamin, SupplementSchedule.EveryDay)]
    [InlineData("Micronutrient", SupplementGroup.Micronutrient, SupplementSchedule.EveryDay)]
    public void BR032_BR033_Schedule_follows_the_group(string code, SupplementGroup group, SupplementSchedule schedule)
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(group: code)]);

        Assert.Equal((group, schedule), (Single(phase).Group, Single(phase).Schedule));
        Assert.Equal(schedule, SupplementGroups.ScheduleOf(group));
    }

    // @BR-f05b-thuc-don-chi-tieu-034 @ADR-f05b-thuc-don-chi-tieu-011: thứ tự gửi lên = Position 1..n; thay trọn danh sách, Id mới mỗi lần lưu
    [Fact]
    public void BR034_Order_is_kept_and_the_list_is_replaced_with_new_ids()
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft("Hydration Product"), Draft("Creatine"), Draft("Vitamin C", "Vitamin")]);
        var firstIds = phase.Supplements.Select(s => s.Id).ToList();

        phase.ReplaceSupplements([Draft("Creatine"), Draft("Hydration Product")]);

        Assert.Equal(new[] { ("Creatine", 1), ("Hydration Product", 2) }, phase.Supplements.Select(s => (s.Name, s.Position)));
        Assert.Empty(phase.Supplements.Select(s => s.Id).Intersect(firstIds));
    }

    // @BR-f05b-thuc-don-chi-tieu-034: kiểm hết rồi mới ghi — dòng thứ 3 lỗi thì danh sách cũ giữ nguyên; [] xoá hết
    [Fact]
    public void BR034_Invalid_row_leaves_the_list_unchanged_and_empty_list_clears_it()
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft("Omega 3", "Micronutrient")]);

        Assert.Equal("supplement.group_invalid",
            ErrorOf(() => phase.ReplaceSupplements([Draft("A"), Draft("B"), Draft("C", "Protein")])));
        Assert.Equal("Omega 3", Single(phase).Name);

        phase.ReplaceSupplements([]);
        Assert.Empty(phase.Supplements);
    }
}
