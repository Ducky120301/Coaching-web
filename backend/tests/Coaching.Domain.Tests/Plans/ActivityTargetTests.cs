using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class ActivityTargetTests
{
    private static DomainException ErrorOf(Action action) => Assert.Throws<DomainException>(action);

    // @BR-f05b-thuc-don-chi-tieu-035: không đặt gì → không có chỉ tiêu; mọi chỉ tiêu đều không bắt buộc
    [Fact]
    public void BR035_Every_target_is_optional()
    {
        Assert.Null(ActivityTarget.Create(TargetType.Steps, null, null, null));
        var phase = PhaseTests.Draft();

        phase.SetTargets(ActivityTargets.Create(
            ActivityTarget.Create(TargetType.Steps, "Range", 10000, 12000), null, null, null, null));
        Assert.Equal(new ActivityTarget(TargetKind.Range, 10000, 12000), phase.Targets.Steps);
        Assert.True(phase.Targets is { Sleep: null, Water: null, Salt: null, Weight: null });

        phase.SetTargets(ActivityTargets.Empty);
        Assert.Equal(ActivityTargets.Empty, phase.Targets);
    }

    // @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-046: phase mới chưa có chỉ tiêu nào
    [Fact]
    public void BR035_New_phase_has_no_targets()
    {
        Assert.Equal(ActivityTargets.Empty, PhaseTests.Draft().Targets);
    }

    // @BR-f05b-thuc-don-chi-tieu-036 @ADR-f05b-thuc-don-chi-tieu-009: một số / khoảng từ–đến / chỉ có "từ"
    [Theory]
    [InlineData(TargetType.Water, "Exact", 3, null)]
    [InlineData(TargetType.Steps, "Range", 10000, 12000)]
    [InlineData(TargetType.Sleep, "AtLeast", 7, null)]
    public void BR036_Target_is_a_number_a_range_or_from_only(TargetType type, string kind, int from, int? to)
    {
        var target = ActivityTarget.Create(type, kind, from, to)!;

        Assert.Equal((Enum.Parse<TargetKind>(kind), (decimal)from, (decimal?)to), (target.Kind, target.From, target.To));
    }

    // @BR-f05b-thuc-don-chi-tieu-036: chỉ có "đến" (thiếu "từ"), khoảng thiếu "đến" → value_required; mã kiểu lạ, một số mà
    // có "đến" → kind_invalid; lỗi mang trường để web đặt cạnh ô
    [Theory]
    [InlineData(null, null, 12000, "target.value_required", "Chỉ tiêu bước: nhập giá trị \"từ\".")]
    [InlineData("Range", null, 12000, "target.value_required", "Chỉ tiêu bước: nhập giá trị \"từ\".")]
    [InlineData("Range", 10000, null, "target.value_required", "Chỉ tiêu bước: nhập giá trị \"từ\".")]
    [InlineData("AtLeast", null, null, "target.value_required", "Chỉ tiêu bước: nhập giá trị \"từ\".")]
    [InlineData("Exact", 8000, 9000, "target.kind_invalid", "Chỉ tiêu bước không hợp lệ.")]
    [InlineData("AtMost", 8000, null, "target.kind_invalid", "Chỉ tiêu bước không hợp lệ.")]
    [InlineData("exact", 8000, null, "target.kind_invalid", "Chỉ tiêu bước không hợp lệ.")]
    [InlineData("1", 8000, null, "target.kind_invalid", "Chỉ tiêu bước không hợp lệ.")]
    public void BR036_Malformed_target_is_rejected(string? kind, int? from, int? to, string code, string message)
    {
        var error = ErrorOf(() => ActivityTarget.Create(TargetType.Steps, kind, from, to));

        Assert.Equal((code, message, "steps"), (error.Code, error.Message, error.Field));
    }

    // @BR-f05b-thuc-don-chi-tieu-037: 0 được, âm (kể cả "đến" âm) không
    [Fact]
    public void BR037_Values_cannot_be_negative()
    {
        Assert.Equal(0m, ActivityTarget.Create(TargetType.Salt, "Exact", 0, null)!.From);

        var error = ErrorOf(() => ActivityTarget.Create(TargetType.Water, "Exact", -1, null));
        Assert.Equal(("target.negative", "Chỉ tiêu nước không được âm.", "water"), (error.Code, error.Message, error.Field));
        Assert.Equal("target.negative", ErrorOf(() => ActivityTarget.Create(TargetType.Sleep, "Range", -2, -1)).Code);
    }

    // @BR-f05b-thuc-don-chi-tieu-038: từ = đến được; từ > đến không
    [Fact]
    public void BR038_From_cannot_exceed_to()
    {
        Assert.Equal(new ActivityTarget(TargetKind.Range, 8, 8), ActivityTarget.Create(TargetType.Sleep, "Range", 8, 8));

        var error = ErrorOf(() => ActivityTarget.Create(TargetType.Steps, "Range", 12000, 10000));
        Assert.Equal(("target.range_reversed", "Chỉ tiêu bước: \"từ\" đang lớn hơn \"đến\"."), (error.Code, error.Message));
    }

    // @BR-f05b-thuc-don-chi-tieu-039: bước là số nguyên
    [Fact]
    public void BR039_Steps_must_be_whole()
    {
        var error = ErrorOf(() => ActivityTarget.Create(TargetType.Steps, "Exact", 8000.5m, null));

        Assert.Equal(("target.not_integer", "Chỉ tiêu bước là số nguyên.", "steps"), (error.Code, error.Message, error.Field));
        Assert.Equal("target.not_integer", ErrorOf(() => ActivityTarget.Create(TargetType.Steps, "Range", 8000, 9000.5m)).Code);
    }

    // @BR-f05b-thuc-don-chi-tieu-040: ngủ/nước/muối tối đa 1 chữ số thập phân (OQ-16)
    [Theory]
    [InlineData(TargetType.Sleep, "AtLeast", "7.5")]
    [InlineData(TargetType.Water, "Exact", "2.5")]
    public void BR040_One_decimal_place_is_accepted(TargetType type, string kind, string value)
    {
        var from = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(from, ActivityTarget.Create(type, kind, from, null)!.From);
    }

    // @BR-f05b-thuc-don-chi-tieu-040
    [Fact]
    public void BR040_Two_decimal_places_are_rejected()
    {
        var error = ErrorOf(() => ActivityTarget.Create(TargetType.Salt, "Exact", 2.25m, null));

        Assert.Equal(("target.precision", "Chỉ tiêu muối tối đa 1 chữ số thập phân.", "salt"), (error.Code, error.Message, error.Field));
    }

    // @BR-f05b-thuc-don-chi-tieu-041: không có mức trần nghiệp vụ (OQ-16) — giá trị lớn vẫn lưu được
    [Theory]
    [InlineData(TargetType.Steps, "150000")]
    [InlineData(TargetType.Sleep, "30")]
    [InlineData(TargetType.Water, "21")]
    [InlineData(TargetType.Salt, "60.5")]
    public void BR041_Large_values_are_accepted_without_a_cap(TargetType type, string value)
    {
        var to = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(to, ActivityTarget.Create(type, "Range", 0, to)!.To);
    }

    // Vượt khả năng lưu của cột (int / decimal(9,1)) là dữ liệu không hợp lệ, không phải mức trần nghiệp vụ
    [Theory]
    [InlineData(TargetType.Steps, "steps")]
    [InlineData(TargetType.Water, "water")]
    public void Values_beyond_storage_are_rejected_as_invalid(TargetType type, string field)
    {
        var error = ErrorOf(() => ActivityTarget.Create(type, "Exact", 100_000_000m, null));

        Assert.Equal(("target.kind_invalid", field), (error.Code, error.Field));
    }

    // @BR-f05b-thuc-don-chi-tieu-042: cân nặng chữ tự do, bỏ khoảng trắng đầu/cuối, trống = không đặt, tối đa 200
    [Fact]
    public void BR042_Weight_target_is_free_text_up_to_200_characters()
    {
        Assert.Equal("Giảm 0,2–0,3 kg/tuần", ActivityTargets.Create(null, null, null, null, "  Giảm 0,2–0,3 kg/tuần ").Weight);
        Assert.Null(ActivityTargets.Create(null, null, null, null, "   ").Weight);
        Assert.Equal(200, ActivityTargets.Create(null, null, null, null, new string('k', 200)).Weight!.Length);

        var error = ErrorOf(() => ActivityTargets.Create(null, null, null, null, new string('k', 201)));
        Assert.Equal(("target.weight_too_long", "Chỉ tiêu cân nặng tối đa 200 ký tự.", "weight"), (error.Code, error.Message, error.Field));
    }

    // @ADR-f05b-thuc-don-chi-tieu-009: Phase.SetTargets kiểm lại bất biến (giá trị dựng thẳng bằng constructor) — lỗi thì giữ cũ
    [Fact]
    public void ADR009_SetTargets_rechecks_and_keeps_the_old_targets_on_error()
    {
        var phase = PhaseTests.Draft();
        var kept = ActivityTargets.Create(ActivityTarget.Create(TargetType.Steps, "Exact", 8000, null), null, null, null, "Giữ cân");
        phase.SetTargets(kept);

        Assert.Equal("target.negative", ErrorOf(() => phase.SetTargets(
            new ActivityTargets(null, null, new ActivityTarget(TargetKind.Exact, -1, null), null, null))).Code);
        Assert.Equal("target.kind_invalid", ErrorOf(() => phase.SetTargets(
            new ActivityTargets(new ActivityTarget(TargetKind.AtLeast, 8000, 9000), null, null, null, null))).Code);
        Assert.Equal("target.weight_too_long", ErrorOf(() => phase.SetTargets(
            new ActivityTargets(null, null, null, null, new string('k', 201)))).Code);

        Assert.Equal(kept, phase.Targets);
    }
}
