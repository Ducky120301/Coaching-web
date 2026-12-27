using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Students.Import;
using Coaching.TestSupport;

namespace Coaching.Api.IntegrationTests.Students;

[Collection(ApiCollection.Name)]
public sealed class ImportResultTests(ApiFactory factory)
{
    // @BR-f02-import-excel-034: 5 dòng — 3 hợp lệ, 1 trùng email đã có, 1 tuổi sai → "Đã tạo 3, bỏ qua 2" kèm lý do theo số dòng Excel
    // @BR-f02-import-excel-023 @BR-f02-import-excel-025
    [Fact]
    public async Task Result_reports_counts_and_reason_per_excel_row()
    {
        var admin = await factory.AdminClientAsync();
        var existing = ImportRequests.NewEmail();
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync(StudentRequests.Url, new { fullName = "Đã có hồ sơ", email = existing })).StatusCode);
        var workbook = ImportWorkbook.Standard();
        workbook.AddValidRow(ImportRequests.NewEmail(), "Học viên 1");                 // dòng 2
        workbook.AddValidRow(existing.ToUpperInvariant(), "Trùng email đã có");        // dòng 3
        workbook.AddValidRow(ImportRequests.NewEmail(), "Học viên 2");                 // dòng 4
        var tooLong = workbook.AddValidRow(ImportRequests.NewEmail(), "Địa chỉ dài");  // dòng 5
        workbook.Set(tooLong, ImportWorkbook.AddressHeader, new string('a', 2001));
        workbook.AddValidRow(ImportRequests.NewEmail(), "Học viên 3");                 // dòng 6

        var response = await ImportRequests.PostAsync(admin, workbook.ToBytes());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ImportResultDto>(json, JsonSerializerOptions.Web)!;
        Assert.Equal(3, result.Created);
        Assert.Equal(2, result.Skipped);
        Assert.Equal(new[] { 2, 3, 4, 5, 6 }, result.Rows.Select(r => r.Row));

        var duplicate = result.Rows.Single(r => r.Row == 3);
        Assert.Equal("Skipped", duplicate.Status);
        Assert.Equal(existing, duplicate.Email);
        Assert.Equal(new ImportCellErrorDto("Địa chỉ email", "email đã có hồ sơ"), Assert.Single(duplicate.Errors));

        var longRow = result.Rows.Single(r => r.Row == 5);
        Assert.Equal("Skipped", longRow.Status);
        Assert.Equal(new ImportCellErrorDto("Địa chỉ (Address)", "tối đa 2000 ký tự"), Assert.Single(longRow.Errors));

        Assert.All(result.Rows.Where(r => r.Status == "Created"), r =>
        {
            Assert.NotNull(r.StudentId);
            Assert.Empty(r.Errors);
        });

        // NFR-f02-import-excel-002: mỗi dòng kết quả chỉ có số dòng, email, trạng thái, Id hồ sơ và lỗi (cột + lý do)
        string[] allowed = ["row", "email", "status", "studentId", "errors"];
        using var document = JsonDocument.Parse(json);
        foreach (var row in document.RootElement.GetProperty("rows").EnumerateArray())
            Assert.All(row.EnumerateObject().Select(p => p.Name), name => Assert.Contains(name, allowed));
    }

    // @BR-f02-import-excel-032 @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-26): giá, cân nặng, số đo là chữ tự do —
    // ô chữ không phải số vẫn tạo hồ sơ, không báo lỗi ô; ô số giữ chữ số như hiển thị
    [Fact]
    public async Task Free_text_price_weight_and_girth_cells_are_imported_as_is()
    {
        var admin = await factory.AdminClientAsync();
        var workbook = ImportWorkbook.Standard();
        var row = workbook.AddValidRow(ImportRequests.NewEmail(), "Chữ tự do");
        workbook.Set(row, ImportWorkbook.PriceHeader, "3.500.000đ");
        workbook.Set(row, "Cân nặng (Weight)", "khoảng 72");
        workbook.Set(row, "Số đo Vòng 1 / Chest measurement", 98);

        var response = await ImportRequests.PostAsync(admin, workbook.ToBytes());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = JsonSerializer.Deserialize<ImportResultDto>(await response.Content.ReadAsStringAsync(), JsonSerializerOptions.Web)!;
        var created = Assert.Single(result.Rows);
        Assert.Empty(created.Errors);
        Assert.Equal("Created", created.Status);
        var detail = (await admin.GetFromJsonAsync<Coaching.Application.Students.StudentDetailDto>($"{StudentRequests.Url}/{created.StudentId}"))!;
        Assert.Equal(("3.500.000đ", "khoảng 72", "98"),
            (detail.Registration.Price, detail.Registration.WeightKg, detail.Registration.ChestCm));
    }

    // @BR-f02-import-excel-023/030/031 (PO đổi 2026-12-27): ô tuổi, ngày, danh sách, link sai dạng vẫn tạo hồ sơ và giữ nguyên chữ;
    // cách viết quen của mục có danh sách vẫn được đưa về giá trị chuẩn
    [Fact]
    public async Task Any_cell_text_is_imported_as_is()
    {
        var admin = await factory.AdminClientAsync();
        var workbook = ImportWorkbook.Standard();
        var row = workbook.AddValidRow(ImportRequests.NewEmail(), "Ô tự do");
        workbook.Set(row, ImportWorkbook.AgeHeader, "khoảng 30");
        workbook.Set(row, ImportWorkbook.TransferDateHeader, "đầu tháng 12");
        workbook.Set(row, "Bạn sẽ tập được bao nhiêu buổi một tuần?", "8 buổi");
        workbook.Set(row, "Bạn muốn giáo án tập theo phong cách nào?", "ppl");

        var response = await ImportRequests.PostAsync(admin, workbook.ToBytes());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = JsonSerializer.Deserialize<ImportResultDto>(await response.Content.ReadAsStringAsync(), JsonSerializerOptions.Web)!;
        var created = Assert.Single(result.Rows);
        Assert.Empty(created.Errors);
        Assert.Equal("Created", created.Status);
        var r = (await admin.GetFromJsonAsync<Coaching.Application.Students.StudentDetailDto>($"{StudentRequests.Url}/{created.StudentId}"))!.Registration;
        Assert.Equal(("khoảng 30", "đầu tháng 12", "8 buổi", "Push / Pull / Legs"), (r.Age, r.TransferDate, r.SessionsPerWeek, r.ProgramStyle));
    }
}
