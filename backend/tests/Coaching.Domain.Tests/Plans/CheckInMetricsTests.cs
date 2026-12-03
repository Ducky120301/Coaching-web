using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class CheckInMetricsTests
{
    // @BR-f05b-thuc-don-chi-tieu-043 @ADR-f05b-thuc-don-chi-tieu-010: tập con bất kỳ của 5 chỉ số, kể cả rỗng; mã trùng không sao
    [Fact]
    public void BR043_Metrics_are_any_subset_of_the_five()
    {
        Assert.Equal(CheckInMetric.Weight | CheckInMetric.Waist, CheckInMetrics.Parse(["Weight", "Waist", "Weight"]));
        Assert.Equal(CheckInMetric.None, CheckInMetrics.Parse([]));
        Assert.Equal((CheckInMetric)31, CheckInMetrics.Parse(["Weight", "Steps", "Sleep", "Adherence", "Waist"]));

        var phase = PhaseTests.Draft();
        phase.SetCheckInMetrics(CheckInMetric.None);
        Assert.Equal(CheckInMetric.None, phase.CheckInMetrics);
    }

    // @BR-f05b-thuc-don-chi-tieu-043: mã ngoài 5 mã (kể cả sai hoa/thường, null, số) → checkin.metric_invalid
    [Theory]
    [InlineData("Water")]
    [InlineData("weight")]
    [InlineData("1")]
    [InlineData(null)]
    public void BR043_Unknown_metric_is_rejected(string? code)
    {
        var error = Assert.Throws<DomainException>(() => CheckInMetrics.Parse(["Weight", code]));

        Assert.Equal(("checkin.metric_invalid", "Chỉ số check-in không hợp lệ."), (error.Code, error.Message));
    }

    // @BR-f05b-thuc-don-chi-tieu-043: giá trị cờ ngoài 5 bit cũng bị chặn trong aggregate, phase giữ cũ
    [Fact]
    public void BR043_Phase_rejects_flags_outside_the_five_metrics()
    {
        var phase = PhaseTests.Draft();

        Assert.Equal("checkin.metric_invalid",
            Assert.Throws<DomainException>(() => phase.SetCheckInMetrics((CheckInMetric)32)).Code);
        Assert.Equal(CheckInMetrics.Default, phase.CheckInMetrics);
    }

    // @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045: Vòng eo mỗi tuần, còn lại mỗi ngày
    [Theory]
    [InlineData(CheckInMetric.Weight, CheckInFrequency.Daily)]
    [InlineData(CheckInMetric.Steps, CheckInFrequency.Daily)]
    [InlineData(CheckInMetric.Sleep, CheckInFrequency.Daily)]
    [InlineData(CheckInMetric.Adherence, CheckInFrequency.Daily)]
    [InlineData(CheckInMetric.Waist, CheckInFrequency.Weekly)]
    public void BR044_BR045_Frequency_of_each_metric(CheckInMetric metric, CheckInFrequency frequency)
    {
        Assert.Equal(frequency, CheckInMetrics.FrequencyOf(metric));
    }

    // @BR-f05b-thuc-don-chi-tieu-046 @ADR-f05b-thuc-don-chi-tieu-010: phase mới = Cân nặng, Bước, Ngủ, Tuân thủ (15); Vòng eo chưa chọn
    [Fact]
    public void BR046_New_phase_has_the_four_default_metrics()
    {
        var phase = PhaseTests.Draft();

        Assert.Equal(CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Sleep | CheckInMetric.Adherence, phase.CheckInMetrics);
        Assert.Equal(15, (int)CheckInMetrics.Default);
        Assert.False(phase.CheckInMetrics.HasFlag(CheckInMetric.Waist));
        Assert.Equal(new[] { CheckInMetric.Weight, CheckInMetric.Steps, CheckInMetric.Sleep, CheckInMetric.Adherence, CheckInMetric.Waist },
            CheckInMetrics.Order);
    }
}
