using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.TestSupport;

namespace Coaching.Domain.Tests.Students;

public sealed class RegistrationFormTests
{
    private static readonly DateOnly Today = new(2026, 11, 25);

    private static RegistrationForm Create(RegistrationInput input) => RegistrationForm.Create(input, Today);

    private static string ErrorOf(RegistrationInput input) =>
        Assert.Throws<DomainException>(() => Create(input)).Code;

    // @BR-f02-ho-so-hoc-vien-004
    [Fact]
    public void Complete_form_has_no_missing_required() =>
        Assert.Empty(Create(RegistrationSamples.Complete()).MissingRequired());

    // @BR-f02-ho-so-hoc-vien-004 @BR-f02-import-excel-007
    [Fact]
    public void Missing_required_lists_exactly_the_empty_required_fields_in_form_order()
    {
        var input = RegistrationSamples.Complete() with
        {
            Pack = null, TrainingGoal = "", BodyPhotoUrl = null, BodyFatAndMethod = null, // Mỡ cơ thể và cách đo không bắt buộc
        };

        Assert.Equal(new[] { "pack", "trainingGoal", "bodyPhotoUrl" }, Create(input).MissingRequired());
    }

    // @BR-f02-ho-so-hoc-vien-004 (seed loại khỏi living doc): mục chỉ chứa khoảng trắng tính là thiếu
    [Fact]
    public void Whitespace_only_required_text_counts_as_missing()
    {
        var form = Create(RegistrationSamples.Complete() with { TrainingGoal = "   " });

        Assert.Null(form.TrainingGoal);
        Assert.Equal(new[] { "trainingGoal" }, form.MissingRequired());
    }

    // @BR-f02-ho-so-hoc-vien-004 @BR-f02-import-excel-007
    [Fact]
    public void Empty_form_misses_all_24_required_fields() =>
        Assert.Equal(24, RegistrationForm.CreateEmpty().MissingRequired().Count);

    // @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-26): cân nặng là chữ tự do — giữ nguyên sau khi trim, không đọc số
    [Theory]
    [InlineData("72kg", "72kg")]
    [InlineData(" 72,5 ", "72,5")]
    [InlineData("khoảng 80", "khoảng 80")]
    [InlineData("720", "720")]
    public void Weight_is_free_text_kept_as_is(string raw, string stored) =>
        Assert.Equal(stored, Create(new RegistrationInput { WeightKg = raw }).WeightKg);

    // @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-26)
    [Fact]
    public void Whitespace_only_weight_counts_as_missing()
    {
        var form = Create(RegistrationSamples.Complete() with { WeightKg = "   " });

        Assert.Null(form.WeightKg);
        Assert.Equal(new[] { "weightKg" }, form.MissingRequired());
    }

    // @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-26): giá, cân nặng, số đo tối đa một dòng
    [Theory]
    [InlineData("price")]
    [InlineData("weightKg")]
    [InlineData("chestCm")]
    [InlineData("leftThighCm")]
    public void Free_text_numbers_longer_than_a_line_are_rejected(string code)
    {
        var tooLong = new string('9', RegistrationForm.LineMaxLength + 1);
        var input = code switch
        {
            "price" => new RegistrationInput { Price = tooLong },
            "weightKg" => new RegistrationInput { WeightKg = tooLong },
            "chestCm" => new RegistrationInput { ChestCm = tooLong },
            _ => new RegistrationInput { LeftThighCm = tooLong },
        };

        Assert.Equal($"student.{code}.too_long", ErrorOf(input));
    }

    // @BR-f02-ho-so-hoc-vien-008
    [Theory]
    [InlineData(10, true)]
    [InlineData(100, true)]
    [InlineData(9, false)]
    [InlineData(101, false)]
    public void Age_must_be_between_10_and_100(int age, bool valid)
    {
        var input = new RegistrationInput { Age = age };
        if (valid)
            Assert.Equal(age, Create(input).Age);
        else
            Assert.Equal("student.age.out_of_range", ErrorOf(input));
    }

    // @BR-f02-ho-so-hoc-vien-008
    [Theory]
    [InlineData(100, true)]
    [InlineData(250, true)]
    [InlineData(99.9, false)]
    [InlineData(250.1, false)]
    public void Height_must_be_between_100_and_250(double cm, bool valid)
    {
        var input = new RegistrationInput { HeightCm = (decimal)cm };
        if (valid)
            Assert.Equal((decimal)cm, Create(input).HeightCm);
        else
            Assert.Equal("student.heightCm.out_of_range", ErrorOf(input));
    }

    // @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-26): số đo là chữ tự do, không kiểm khoảng
    [Fact]
    public void Girths_are_free_text()
    {
        var form = Create(new RegistrationInput { ChestCm = "98 cm", WaistCm = "9", HipCm = "khoảng 1m", LeftThighCm = "  " });
        Assert.Equal("98 cm", form.ChestCm);
        Assert.Equal("9", form.WaistCm);
        Assert.Equal("khoảng 1m", form.HipCm);
        Assert.Null(form.LeftThighCm);
    }

    // @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-26): giá là chữ tự do
    [Theory]
    [InlineData("3tr5")]
    [InlineData("3.500.000đ")]
    [InlineData("-1")]
    public void Price_is_free_text_kept_as_is(string price) =>
        Assert.Equal(price, Create(new RegistrationInput { Price = price }).Price);

    // @BR-f02-ho-so-hoc-vien-004: giá và cân nặng vẫn bắt buộc
    [Fact]
    public void Price_and_weight_stay_required() =>
        Assert.Equal(new[] { "price", "weightKg" },
            Create(RegistrationSamples.Complete() with { Price = null, WeightKg = "" }).MissingRequired());

    // @BR-f02-ho-so-hoc-vien-009
    [Fact]
    public void Option_in_list_is_kept_trimmed() =>
        Assert.Equal("4 buổi", Create(new RegistrationInput { SessionsPerWeek = " 4 buổi " }).SessionsPerWeek);

    // @BR-f02-ho-so-hoc-vien-009
    [Fact]
    public void Option_outside_list_is_rejected()
    {
        Assert.Equal("student.sessionsPerWeek.invalid_option", ErrorOf(new RegistrationInput { SessionsPerWeek = "8 buổi" }));
        Assert.Equal("student.stressLevel.invalid_option", ErrorOf(new RegistrationInput { StressLevel = "Stress-free" }));
    }

    // @BR-f02-ho-so-hoc-vien-010
    [Fact]
    public void Transfer_date_cannot_be_after_today()
    {
        Assert.Equal(Today, Create(new RegistrationInput { TransferDate = Today }).TransferDate);
        Assert.Equal("student.transferDate.in_future", ErrorOf(new RegistrationInput { TransferDate = Today.AddDays(1) }));
    }

    // @BR-f02-ho-so-hoc-vien-011
    [Theory]
    [InlineData("https://drive.google.com/open?id=abc")]
    [InlineData("http://example.com/anh.jpg")]
    public void Http_and_https_photo_links_are_kept(string url) =>
        Assert.Equal(url, Create(new RegistrationInput { BodyPhotoUrl = url }).BodyPhotoUrl);

    // @BR-f02-ho-so-hoc-vien-011 (seed "javascript:" loại khỏi living doc)
    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("drive.google.com/abc")]
    [InlineData("ftp://example.com/anh.jpg")]
    public void Non_web_photo_links_are_rejected(string url) =>
        Assert.Equal("student.bodyPhotoUrl.invalid_url", ErrorOf(new RegistrationInput { BodyPhotoUrl = url }));

    // @ADR-f02-ho-so-hoc-vien-009
    [Fact]
    public void Text_length_limits_apply()
    {
        Assert.Equal(200, Create(new RegistrationInput { Address = new string('a', 200) }).Address!.Length);
        Assert.Equal("student.address.too_long", ErrorOf(new RegistrationInput { Address = new string('a', 201) }));
        Assert.Equal(2000, Create(new RegistrationInput { TrainingGoal = new string('a', 2000) }).TrainingGoal!.Length);
        Assert.Equal("student.trainingGoal.too_long", ErrorOf(new RegistrationInput { TrainingGoal = new string('a', 2001) }));
        Assert.Equal("student.bodyPhotoUrl.too_long",
            ErrorOf(new RegistrationInput { BodyPhotoUrl = "https://x.vn/" + new string('a', 2048) }));
    }

    // @ADR-f02-ho-so-hoc-vien-002
    [Fact]
    public void ToInput_round_trips_every_field() =>
        Assert.Equal(RegistrationSamples.Complete(), Create(RegistrationSamples.Complete()).ToInput());

    // @BR-f02-ho-so-hoc-vien-004
    [Fact]
    public void Student_exposes_missing_required_of_its_form()
    {
        var at = new DateTimeOffset(2026, 11, 25, 2, 0, 0, TimeSpan.Zero);
        var email = Email.Create("lan@gmail.com");

        Assert.Equal(24, Student.Create(Guid.NewGuid(), Guid.NewGuid(), "Lan", email, at).MissingRequiredFields.Count);
        Assert.Empty(Student.Create(Guid.NewGuid(), Guid.NewGuid(), "Lan", email, at,
            Create(RegistrationSamples.Complete())).MissingRequiredFields);
    }

    // @BR-f02-ho-so-hoc-vien-004: thêm mục vào RegistrationFields mà quên ánh xạ giá trị (hoặc ngược lại) sẽ gây KeyNotFoundException
    [Fact]
    public void Every_registration_field_code_has_a_value_mapping_and_vice_versa()
    {
        var method = typeof(RegistrationForm).GetMethod("ValuesByCode",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var mapped = ((IDictionary<string, object?>)method.Invoke(RegistrationForm.CreateEmpty(), null)!).Keys.ToHashSet();

        Assert.Equal(RegistrationFields.All.Select(f => f.Code).OrderBy(c => c), mapped.OrderBy(c => c));
        Assert.Equal(
            RegistrationFields.All.Where(f => f.Required).Select(f => f.Code),
            RegistrationForm.CreateEmpty().MissingRequired());
    }

    // BUG-10 @ADR-f02-ho-so-hoc-vien-006: lưu hồ sơ báo mọi mục sai trong một lần (lỗi đầu tiên giữ mã cũ), mỗi lỗi mang ô gây lỗi
    [Fact]
    public void BUG10_Every_invalid_field_is_reported_at_once()
    {
        var error = Assert.Throws<DomainException>(() => Create(new RegistrationInput { Age = 5, HeightCm = 50, SessionsPerWeek = "8 buổi" }));

        Assert.Equal("student.age.out_of_range", error.Code);
        Assert.Equal([("student.age.out_of_range", "age"), ("student.heightCm.out_of_range", "heightCm"),
                ("student.sessionsPerWeek.invalid_option", "sessionsPerWeek")],
            error.Errors.Select(e => (e.Code, e.Field)));
    }
}
