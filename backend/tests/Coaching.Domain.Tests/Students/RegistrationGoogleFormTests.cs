using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.TestSupport;

namespace Coaching.Domain.Tests.Students;

public sealed class RegistrationGoogleFormTests
{
    private static RegistrationForm Create(RegistrationInput input) => RegistrationForm.Create(input);

    private static string ErrorOf(RegistrationInput input) =>
        Assert.Throws<DomainException>(() => Create(input)).Code;

    // @BR-f02-import-excel-001 @ADR-f02-import-excel-001: form không còn Lịch rảnh, Dụng cụ
    [Fact]
    public void Form_has_no_availability_or_equipment()
    {
        foreach (var name in new[] { "Availability", "Equipment" })
        {
            Assert.Null(typeof(RegistrationInput).GetProperty(name));
            Assert.Null(typeof(RegistrationForm).GetProperty(name));
        }
        Assert.DoesNotContain(RegistrationFields.All, f => f.Code is "availability" or "equipment");
    }

    // @ADR-f02-import-excel-001: 4 ảnh + 2 mục số + mỡ/cách đo cũ đã gộp
    [Fact]
    public void Merged_google_form_questions_replace_old_fields()
    {
        string[] removed =
        [
            "BodyFatPercent", "BodyFatMethod", "WeightBeforeLiftingKg", "HeightThenCm",
            "PhotoFrontUrl", "PhotoBackUrl", "PhotoLeftUrl", "PhotoRightUrl",
        ];
        foreach (var name in removed)
            Assert.Null(typeof(RegistrationInput).GetProperty(name));

        Assert.Equal("Mỡ cơ thể và cách đo", RegistrationFields.LabelOf("bodyFatAndMethod"));
        Assert.Equal("Cân nặng và chiều cao trước khi tập tạ", RegistrationFields.LabelOf("weightHeightBeforeLifting"));
        Assert.Equal("Link ảnh toàn thân", RegistrationFields.LabelOf("bodyPhotoUrl"));
    }

    // @BR-f02-import-excel-003
    [Theory]
    [InlineData("1")]
    [InlineData("Khoảng 2 năm rưỡi")]
    [InlineData("1–2 năm")] // giá trị của hồ sơ cũ vẫn giữ nguyên
    public void Training_years_is_free_text_kept_verbatim(string text) =>
        Assert.Equal(text, Create(new RegistrationInput { TrainingYears = text }).TrainingYears);

    // @BR-f02-import-excel-003 (PO đổi 2026-12-27: mọi mục tối đa 2000 ký tự)
    [Fact]
    public void Training_years_is_at_most_2000_characters()
    {
        Assert.Equal(2000, Create(new RegistrationInput { TrainingYears = new string('a', 2000) }).TrainingYears!.Length);
        Assert.Equal("student.trainingYears.too_long",
            ErrorOf(new RegistrationInput { TrainingYears = new string('a', 2001) }));
    }

    // @BR-f02-import-excel-004
    [Theory]
    [InlineData("34")]
    [InlineData("18% đo InBody")]
    public void Body_fat_and_method_is_free_text_kept_verbatim(string text) =>
        Assert.Equal(text, Create(new RegistrationInput { BodyFatAndMethod = text }).BodyFatAndMethod);

    // @BR-f02-import-excel-004 (PO đổi 2026-12-27: mọi mục tối đa 2000 ký tự)
    [Fact]
    public void Body_fat_and_method_is_at_most_2000_characters()
    {
        Assert.Equal(2000, Create(new RegistrationInput { BodyFatAndMethod = new string('a', 2000) }).BodyFatAndMethod!.Length);
        Assert.Equal("student.bodyFatAndMethod.too_long",
            ErrorOf(new RegistrationInput { BodyFatAndMethod = new string('a', 2001) }));
    }

    // @BR-f02-import-excel-005
    [Fact]
    public void Weight_and_height_before_lifting_is_a_paragraph_of_at_most_2000_characters()
    {
        Assert.Equal("60kg, 1m70",
            Create(new RegistrationInput { WeightHeightBeforeLifting = "60kg, 1m70" }).WeightHeightBeforeLifting);
        Assert.Equal(2000,
            Create(new RegistrationInput { WeightHeightBeforeLifting = new string('a', 2000) }).WeightHeightBeforeLifting!.Length);
        Assert.Equal("student.weightHeightBeforeLifting.too_long",
            ErrorOf(new RegistrationInput { WeightHeightBeforeLifting = new string('a', 2001) }));
    }

    // @BR-f02-import-excel-006
    [Theory]
    [InlineData("https://drive.google.com/open?id=abc")]
    [InlineData("http://example.com/anh.jpg")]
    public void Body_photo_url_accepts_web_links(string url) =>
        Assert.Equal(url, Create(new RegistrationInput { BodyPhotoUrl = url }).BodyPhotoUrl);

    // @BR-f02-import-excel-006 (PO đổi 2026-12-27): link là chữ tự do — không kiểm http/https (web chỉ tạo link khi bắt đầu bằng http(s))
    [Theory]
    [InlineData("drive.google.com/abc")]
    [InlineData("ftp://x.vn/a.jpg")]
    [InlineData("javascript:alert(1)")]
    public void Body_photo_url_is_free_text(string url) =>
        Assert.Equal(url, Create(new RegistrationInput { BodyPhotoUrl = url }).BodyPhotoUrl);

    // @BR-f02-import-excel-006 (PO đổi 2026-12-27): tối đa 2000 ký tự như mọi mục
    [Fact]
    public void Body_photo_url_is_at_most_2000_characters()
    {
        var max = new string('a', 2000);
        Assert.Equal(max, Create(new RegistrationInput { BodyPhotoUrl = max }).BodyPhotoUrl);
        Assert.Equal("student.bodyPhotoUrl.too_long", ErrorOf(new RegistrationInput { BodyPhotoUrl = max + "a" }));
    }

    // @BR-f02-import-excel-007
    [Fact]
    public void Required_fields_follow_google_form()
    {
        var required = RegistrationFields.All.Where(f => f.Required).Select(f => f.Code).ToHashSet();

        Assert.Contains("trainingYears", required);
        Assert.Contains("weightHeightBeforeLifting", required);
        Assert.Contains("bodyPhotoUrl", required);
        Assert.DoesNotContain("bodyFatAndMethod", required);
        Assert.Contains(RegistrationFields.All, f => f.Code == "bodyFatAndMethod");
        Assert.Equal(24, required.Count);
    }

    // @BR-f02-import-excel-007
    [Fact]
    public void Empty_body_photo_url_is_reported_missing() =>
        Assert.Equal(new[] { "bodyPhotoUrl" },
            Create(RegistrationSamples.Complete() with { BodyPhotoUrl = null }).MissingRequired());

    // @BR-f02-import-excel-007
    [Fact]
    public void Empty_body_fat_and_method_is_not_missing() =>
        Assert.Empty(Create(RegistrationSamples.Complete() with { BodyFatAndMethod = "  " }).MissingRequired());

    // @ADR-f02-import-excel-003: Validate gom mọi lỗi theo thứ tự form, lý do không kèm tên mục
    // (PO đổi 2026-12-27: lỗi duy nhất còn lại là quá dài)
    [Fact]
    public void Validate_collects_every_error_in_form_order()
    {
        var tooLong = new string('a', RegistrationForm.TextMaxLength + 1);
        var input = new RegistrationInput
        {
            TransferDate = "31/12/2099",
            Address = tooLong,
            Age = "5",
            HeightCm = "300",
            StressLevel = tooLong,
            BodyPhotoUrl = "drive.google.com/abc",
        };

        var (form, errors) = RegistrationForm.Validate(input);

        Assert.Null(form);
        Assert.Equal(
            new[]
            {
                new RegistrationFieldError("address", "tối đa 2000 ký tự"),
                new RegistrationFieldError("stressLevel", "tối đa 2000 ký tự"),
            },
            errors);
    }

    // @ADR-f02-import-excel-003
    [Fact]
    public void Validate_returns_the_form_when_everything_is_valid()
    {
        var (form, errors) = RegistrationForm.Validate(RegistrationSamples.Complete());

        Assert.Empty(errors);
        Assert.NotNull(form);
        Assert.Equal(RegistrationSamples.Complete(), form.ToInput());
    }

    // @ADR-f02-import-excel-003 @ADR-f02-ho-so-hoc-vien-006: Create vẫn ném lỗi đầu tiên kèm mã + câu chữ
    [Fact]
    public void Create_still_throws_the_first_error_with_code_and_message()
    {
        var ex = Assert.Throws<DomainException>(() =>
            Create(new RegistrationInput { Price = new string('1', RegistrationForm.TextMaxLength + 1) }));
        Assert.Equal("student.price.too_long", ex.Code);
        Assert.Equal("Giá tối đa 2000 ký tự.", ex.Message);
    }
}
