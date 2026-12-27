using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.TestSupport;

namespace Coaching.Domain.Tests.Students;

public sealed class RegistrationFormTests
{
    private static RegistrationForm Create(RegistrationInput input) => RegistrationForm.Create(input);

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

    // @ADR-f02-ho-so-hoc-vien-009 (PO đổi 2026-12-27): mọi mục chữ tự do tối đa 2000 ký tự
    [Theory]
    [InlineData("price")]
    [InlineData("weightKg")]
    [InlineData("chestCm")]
    [InlineData("leftThighCm")]
    public void Free_text_longer_than_the_limit_is_rejected(string code)
    {
        var tooLong = new string('9', RegistrationForm.TextMaxLength + 1);
        var input = code switch
        {
            "price" => new RegistrationInput { Price = tooLong },
            "weightKg" => new RegistrationInput { WeightKg = tooLong },
            "chestCm" => new RegistrationInput { ChestCm = tooLong },
            _ => new RegistrationInput { LeftThighCm = tooLong },
        };

        Assert.Equal($"student.{code}.too_long", ErrorOf(input));
    }

    // @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-27): tuổi, chiều cao là chữ tự do — không kiểm khoảng, không đọc số
    [Theory]
    [InlineData("5", "1m72")]
    [InlineData("28 tuổi", "172,5 cm")]
    [InlineData("khoảng 30", "300")]
    public void Age_and_height_are_free_text(string age, string height)
    {
        var form = Create(new RegistrationInput { Age = age, HeightCm = height });
        Assert.Equal(age, form.Age);
        Assert.Equal(height, form.HeightCm);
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

    // @BR-f02-ho-so-hoc-vien-009 (PO đổi 2026-12-27): danh sách chỉ là gợi ý — chữ ngoài danh sách vẫn lưu nguyên văn
    [Fact]
    public void Option_outside_list_is_kept_as_free_text()
    {
        var form = Create(new RegistrationInput { SessionsPerWeek = "8 buổi", StressLevel = "Stress-free", Pack = "Gói VIP" });
        Assert.Equal("8 buổi", form.SessionsPerWeek);
        Assert.Equal("Stress-free", form.StressLevel);
        Assert.Equal("Gói VIP", form.Pack);
    }

    // @BR-f02-ho-so-hoc-vien-010 (PO đổi 2026-12-27): ngày chuyển khoản là chữ tự do — kể cả ngày sau hôm nay
    [Theory]
    [InlineData("01/11/2026")]
    [InlineData("31/12/2099")]
    [InlineData("đầu tháng 12")]
    public void Transfer_date_is_free_text(string date) =>
        Assert.Equal(date, Create(new RegistrationInput { TransferDate = date }).TransferDate);

    // @BR-f02-ho-so-hoc-vien-011 (PO đổi 2026-12-27): link ảnh là chữ tự do — không kiểm http/https
    [Theory]
    [InlineData("https://drive.google.com/open?id=abc")]
    [InlineData("drive.google.com/abc")]
    [InlineData("Gửi qua Zalo")]
    public void Photo_link_is_free_text(string url) =>
        Assert.Equal(url, Create(new RegistrationInput { BodyPhotoUrl = url }).BodyPhotoUrl);

    // @ADR-f02-ho-so-hoc-vien-009 (PO đổi 2026-12-27): mọi mục cùng giới hạn 2000 ký tự
    [Fact]
    public void Text_length_limits_apply()
    {
        Assert.Equal(2000, Create(new RegistrationInput { Address = new string('a', 2000) }).Address!.Length);
        Assert.Equal("student.address.too_long", ErrorOf(new RegistrationInput { Address = new string('a', 2001) }));
        Assert.Equal(2000, Create(new RegistrationInput { TrainingGoal = new string('a', 2000) }).TrainingGoal!.Length);
        Assert.Equal("student.trainingGoal.too_long", ErrorOf(new RegistrationInput { TrainingGoal = new string('a', 2001) }));
        Assert.Equal("student.bodyPhotoUrl.too_long", ErrorOf(new RegistrationInput { BodyPhotoUrl = new string('a', 2001) }));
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
        var tooLong = new string('a', RegistrationForm.TextMaxLength + 1);
        var error = Assert.Throws<DomainException>(() =>
            Create(new RegistrationInput { Age = tooLong, HeightCm = tooLong, SessionsPerWeek = tooLong }));

        Assert.Equal("student.age.too_long", error.Code);
        Assert.Equal([("student.age.too_long", "age"), ("student.heightCm.too_long", "heightCm"),
                ("student.sessionsPerWeek.too_long", "sessionsPerWeek")],
            error.Errors.Select(e => (e.Code, e.Field)));
    }
}
