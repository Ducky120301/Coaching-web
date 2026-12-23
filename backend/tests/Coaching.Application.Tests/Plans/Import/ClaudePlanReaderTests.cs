using System.Text;
using Coaching.Application.Plans.Import;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class ClaudePlanReaderTests
{
    // @BR-f15-import-giao-an-claude-001
    [Fact]
    public void BR001_Claude_plan_page_with_two_phases_is_read()
    {
        var result = ClaudePlanReader.Read(ClaudePlanHtml.Standard().ToBytes());

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(new[] { "Phase 2: Accumulation 2", "Phase 3: Intensification 1" }, result.Value.Phases!.Select(p => p.Name));
    }

    // @BR-f15-import-giao-an-claude-001
    [Theory]
    [InlineData("xlsx")]
    [InlineData("html-without-plan")]
    [InlineData("broken-plan")]
    [InlineData("no-phase")]
    public void BR001_Other_files_are_rejected_as_not_a_Claude_plan(string kind)
    {
        var noPhase = ClaudePlanHtml.Standard();
        noPhase.Phases.Clear();
        var bytes = kind switch
        {
            "xlsx" => ImportWorkbook.Standard().ToBytes(),
            "html-without-plan" => ClaudePlanHtml.WithoutPlanBlock(),
            "broken-plan" => ClaudePlanHtml.BrokenPlanBlock(),
            _ => noPhase.ToBytes(),
        };

        var result = ClaudePlanReader.Read(bytes);

        Assert.Equal(PlanImportErrors.FileInvalid, result.Error);
        Assert.Equal("Không phải file giáo án Claude.", result.Error!.Message);
    }

    // @BR-f15-import-giao-an-claude-002
    [Fact]
    public void BR002_File_over_5_MB_is_rejected()
    {
        Assert.Equal(PlanImportErrors.FileTooLarge, ClaudePlanReader.Read(ClaudePlanHtml.Standard().ToBytes(6 * 1024 * 1024)).Error);
        Assert.True(ClaudePlanReader.Read(ClaudePlanHtml.Standard().ToBytes(200 * 1024)).IsSuccess);
    }

    // @BR-f15-import-giao-an-claude-003
    [Fact]
    public void BR003_Phase_without_schedule_rejects_the_whole_file_naming_the_phase()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].Remove("schedule");

        var error = ClaudePlanReader.Read(html.ToBytes()).Error!;

        Assert.Equal("planimport.phase_incomplete", error.Code);
        Assert.Equal(2, error.Extensions!["phase"]);
        Assert.Equal("Phase 3: Intensification 1", error.Extensions["phaseName"]);
        Assert.Equal(PhaseIncompleteReasons.Schedule, error.Extensions["reason"]);
        Assert.Equal("Phase \"Phase 3: Intensification 1\" trong file thiếu lịch tuần.", error.Message);
    }

    // @BR-f15-import-giao-an-claude-003
    [Fact]
    public void BR003_Schedule_pointing_to_a_missing_session_rejects_the_whole_file()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0]["schedule"]!["days"]![3] = "buoi_khong_co";

        var error = ClaudePlanReader.Read(html.ToBytes()).Error!;

        Assert.Equal("planimport.phase_incomplete", error.Code);
        Assert.Equal(1, error.Extensions!["phase"]);
        Assert.Equal(PhaseIncompleteReasons.UnknownSession, error.Extensions["reason"]);
    }

    // @BR-f15-import-giao-an-claude-003
    [Theory]
    [InlineData("name", PhaseIncompleteReasons.Name)]
    [InlineData("weeks", PhaseIncompleteReasons.Weeks)]
    [InlineData("n", PhaseIncompleteReasons.SessionsPerWeek)]
    [InlineData("sessions", PhaseIncompleteReasons.Sessions)]
    public void BR003_Phase_missing_a_required_part_is_rejected(string part, string reason)
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].Remove(part);

        var error = ClaudePlanReader.Read(html.ToBytes()).Error!;

        Assert.Equal("planimport.phase_incomplete", error.Code);
        Assert.Equal(reason, error.Extensions!["reason"]);
    }

    // @BR-f15-import-giao-an-claude-004
    [Fact]
    public void BR004_Parts_outside_phases_are_ignored_and_do_not_reject_the_file()
    {
        var html = ClaudePlanHtml.Standard();
        html.ClientName = "Hoang Minh Duc";
        Assert.True(html.WithExtras);

        var result = ClaudePlanReader.Read(html.ToBytes());

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal("2026-11-10", result.Value.Client!.StartDate);
        Assert.Equal(2, result.Value.Phases!.Count);
    }

    // @BR-f15-import-giao-an-claude-003
    [Theory]
    [InlineData(6)]
    [InlineData(8)]
    public void BR003_Schedule_without_exactly_7_days_rejects_the_whole_file(int dayCount)
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0]["schedule"]!["days"] = new System.Text.Json.Nodes.JsonArray(
            Enumerable.Repeat<System.Text.Json.Nodes.JsonNode?>(null, dayCount).ToArray());

        var error = ClaudePlanReader.Read(html.ToBytes()).Error!;

        Assert.Equal("planimport.phase_incomplete", error.Code);
        Assert.Equal(1, error.Extensions!["phase"]);
        Assert.Equal(PhaseIncompleteReasons.ScheduleDays, error.Extensions["reason"]);
    }

    // @BR-f15-import-giao-an-claude-003
    [Fact]
    public void BR003_Phase_with_empty_sessions_list_is_rejected()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0]["sessions"] = new System.Text.Json.Nodes.JsonArray();
        for (var i = 0; i < 7; i++)
            html.Phases[0]["schedule"]!["days"]![i] = null;

        var error = ClaudePlanReader.Read(html.ToBytes()).Error!;

        Assert.Equal("planimport.phase_incomplete", error.Code);
        Assert.Equal(PhaseIncompleteReasons.Sessions, error.Extensions!["reason"]);
    }

    // @ADR-f15-import-giao-an-claude-003: data-id="plan" / data-type="application/json" không phải thuộc tính id/type thật
    [Fact]
    public void ADR003_Script_with_data_id_plan_decoy_is_skipped()
    {
        var decoy = "<script data-type=\"application/json\" data-id=\"plan\" type=\"application/json\">{\"phases\":[]}</script>";
        var result = ClaudePlanReader.Read(Encoding.UTF8.GetBytes(decoy + ClaudePlanHtml.Standard().ToHtml()));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(2, result.Value.Phases!.Count);
    }

    // @ADR-f15-import-giao-an-claude-003 NFR-f15-import-giao-an-claude-001: chỉ khối JSON id="plan" đầu tiên được đọc như dữ liệu
    [Fact]
    public void ADR003_Only_the_first_json_script_with_id_plan_is_read_and_numbers_are_read_as_text()
    {
        var html = "<script>var hint = 'id=\"plan\"';</script><script type=\"application/json\" id=\"other\">{\"phases\":[]}</script>"
            + ClaudePlanHtml.Standard().ToHtml();

        var result = ClaudePlanReader.Read(Encoding.UTF8.GetBytes(html));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var rackPull = result.Value.Phases![0].Sessions![0].Exercises![0];
        Assert.Equal<(string?, string?, string?, string?, string?)>(("A. Rack Pull", "Barbell", "2", "6–8", "120s"),
            (rackPull.Name, rackPull.Option, rackPull.Sets, rackPull.Reps, rackPull.Rest));
        var rice = result.Value.Phases[0].Nutrition!.Meals![1].Items![0];
        Assert.Equal(new ClaudeMealItem("150 gram", "Cơm trắng"), rice);
    }
    // @BR-f15-import-giao-an-claude-003: phần tử null trong danh sách bài / bữa / món / nhóm bổ sung / thực phẩm bổ sung → phase thiếu phần
    // (không để lỗi 500)
    [Theory]
    [InlineData("exercise")]
    [InlineData("meal")]
    [InlineData("meal-item")]
    [InlineData("supp-group")]
    [InlineData("supp-item")]
    public void BR003_Null_element_in_a_list_rejects_the_file_as_phase_incomplete(string where)
    {
        var html = ClaudePlanHtml.Standard();
        var phase = html.Phases[1];
        switch (where)
        {
            case "exercise": phase["sessions"]![0]!["exercises"]!.AsArray().Add(null); break;
            case "meal": phase["nutrition"]!["meals"]!.AsArray().Add(null); break;
            case "meal-item": phase["nutrition"]!["meals"]![0]!["items"]!.AsArray().Add(null); break;
            case "supp-group": phase["nutrition"]!["suppGroups"]!.AsArray().Add(null); break;
            default: phase["nutrition"]!["suppGroups"]![0]!["items"]!.AsArray().Add(null); break;
        }

        var error = ClaudePlanReader.Read(html.ToBytes()).Error!;

        Assert.Equal("planimport.phase_incomplete", error.Code);
        Assert.Equal(2, error.Extensions!["phase"]);
        Assert.Equal(PhaseIncompleteReasons.EmptyEntry, error.Extensions["reason"]);
    }

    // NFR-f15-import-giao-an-claude-001 @BR-f15-import-giao-an-claude-001: 5 MB "<script" không có ">" không được làm regex chạy quá giờ (500)
    [Fact]
    public void NFR001_Pathological_script_tags_are_rejected_quickly_as_not_a_Claude_plan()
    {
        var text = string.Concat(Enumerable.Repeat("<script ", (int)(ClaudePlanReader.MaxBytes / 8) - 1));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var result = ClaudePlanReader.Read(Encoding.UTF8.GetBytes(text));

        Assert.Equal(PlanImportErrors.FileInvalid, result.Error);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"took {watch.Elapsed}");
    }
    // NFR-f15-import-giao-an-claude-001: ~700k "<script " rồi MỘT ">" ở cuối — mỗi thẻ không được quét lại tới cuối file (bậc hai)
    [Fact]
    public void NFR001_Many_script_openings_before_a_single_closing_bracket_are_rejected_quickly()
    {
        var text = string.Concat(Enumerable.Repeat("<script ", (int)(ClaudePlanReader.MaxBytes / 8) - 1)) + ">";
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var result = ClaudePlanReader.Read(Encoding.UTF8.GetBytes(text));

        Assert.Equal(PlanImportErrors.FileInvalid, result.Error);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"took {watch.Elapsed}");
    }
}
