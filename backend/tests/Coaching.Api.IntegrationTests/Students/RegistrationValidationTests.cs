using System.Net;
using System.Net.Http.Json;
using System.Text;
using Coaching.Application.Students;
using Coaching.Infrastructure.Persistence;
using Coaching.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Students;

[Collection(ApiCollection.Name)]
public sealed class RegistrationValidationTests(ApiFactory factory)
{
    // @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-26): giá, cân nặng, số đo là chữ tự do — lưu nguyên văn đã trim
    [Fact]
    public async Task Free_text_price_weight_and_girth_are_stored_as_is()
    {
        var admin = await factory.AdminClientAsync();
        var body = $$$"""{"fullName":"Lan","email":"{{{StudentRequests.NewEmail()}}}","registration":{"price":"3tr5","weightKg":" khoảng 72kg ","chestCm":"98 cm"}}""";

        var response = await admin.PostAsync(StudentRequests.Url, new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var detail = (await response.Content.ReadFromJsonAsync<StudentDetailDto>())!;
        Assert.Equal(("3tr5", "khoảng 72kg", "98 cm"),
            (detail.Registration.Price, detail.Registration.WeightKg, detail.Registration.ChestCm));
    }

    // @BR-f02-ho-so-hoc-vien-008..011 (PO đổi 2026-12-27): mọi mục là chữ tự do — ngoài danh sách, tuổi/chiều cao bất kỳ,
    // ngày sau hôm nay, link không phải http(s) đều lưu nguyên văn
    [Fact]
    public async Task Every_registration_field_is_free_text()
    {
        var admin = await factory.AdminClientAsync();
        var registration = new Dictionary<string, object?>
        {
            ["sessionsPerWeek"] = "8 buổi", ["stressLevel"] = "Stress-free", ["age"] = "khoảng 30", ["heightCm"] = "1m72",
            ["transferDate"] = "31/12/2099", ["bodyPhotoUrl"] = "Gửi qua Zalo",
        };

        var response = await admin.PostAsJsonAsync(StudentRequests.Url,
            new { fullName = "Lan", email = StudentRequests.NewEmail(), registration });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var r = (await response.Content.ReadFromJsonAsync<StudentDetailDto>())!.Registration;
        Assert.Equal(("8 buổi", "Stress-free", "khoảng 30", "1m72", "31/12/2099", "Gửi qua Zalo"),
            (r.SessionsPerWeek, r.StressLevel, r.Age, r.HeightCm, r.TransferDate, r.BodyPhotoUrl));
    }

    // @ADR-f02-ho-so-hoc-vien-002 @BR-f02-ho-so-hoc-vien-004: form đủ mục lưu vào cột JSON và đọc lại nguyên vẹn
    [Fact]
    public async Task Complete_registration_round_trips_through_json_column()
    {
        var admin = await factory.AdminClientAsync();
        var input = RegistrationSamples.Complete();

        var created = await admin.PostAsJsonAsync(StudentRequests.Url,
            new { fullName = "Lan", email = StudentRequests.NewEmail(), registration = input });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<StudentDetailDto>())!.Id;

        var detail = (await admin.GetFromJsonAsync<StudentDetailDto>($"{StudentRequests.Url}/{id}"))!;
        Assert.Equal(input, detail.Registration);
        Assert.Empty(detail.MissingRequired);
    }

    // @BR-f02-import-excel-001 (seed ❌ loại khỏi living doc): client cũ gửi Lịch rảnh/Dụng cụ → bỏ qua, không lưu vào cột JSON
    [Fact]
    public async Task Availability_and_equipment_sent_by_old_clients_are_not_stored()
    {
        var admin = await factory.AdminClientAsync();
        var registration = new Dictionary<string, object?>
        {
            ["availability"] = "Tối 2-4-6",
            ["equipment"] = "Tạ đơn",
            ["trainingYears"] = "1",
        };

        var response = await admin.PostAsJsonAsync(StudentRequests.Url,
            new { fullName = "Lan", email = StudentRequests.NewEmail(), registration });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<StudentDetailDto>())!.Id;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var raw = await db.Database
            .SqlQuery<string>($"SELECT [Registration] AS [Value] FROM [Students] WHERE [Id] = {id}")
            .SingleAsync();
        Assert.DoesNotContain("Availability", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Equipment", raw, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("TrainingYears", raw, StringComparison.OrdinalIgnoreCase);
    }

    // BUG-10: email, mục form và họ tên sai cùng lúc → một 400, mã của lỗi đầu tiên (như trước), `errors` liệt kê đủ để web đánh dấu mọi ô
    [Fact]
    public async Task BUG10_Every_invalid_field_is_reported_at_once()
    {
        var admin = await factory.AdminClientAsync();

        var response = await admin.PostAsJsonAsync(StudentRequests.Url,
            new { fullName = " ", email = "abc", registration = new { age = new string('1', 2001), heightCm = new string('1', 2001) } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("email.invalid", await StudentRequests.ErrorCodeAsync(response));
        Assert.Equal(["email.invalid", "student.age.too_long", "student.heightCm.too_long", "student.full_name_required"],
            await StudentRequests.ErrorCodesAsync(response));
    }
}
