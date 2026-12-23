using Coaching.Application.Plans.Import;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class ImportSuggestionsDoseTests
{
    // @BR-f15-import-giao-an-claude-016
    [Theory]
    [InlineData("8–10", "8-10")]
    [InlineData("AMRAP", "AMRAP")]
    [InlineData(" 6-8 ", "6-8")]
    public void BR016_Reps_in_the_list_are_taken_as_is(string text, string code) =>
        Assert.Equal(ImportReading.Ok(code), ImportSuggestions.Reps(text, "8-10"));

    // @BR-f15-import-giao-an-claude-016
    [Fact]
    public void BR016_Valid_sets_rir_and_rest_are_taken_as_is()
    {
        Assert.Equal(ImportReading.Ok("2"), ImportSuggestions.Sets("2", 3));
        Assert.Equal(ImportReading.Ok("1-2"), ImportSuggestions.Rir("1–2", "2"));
        Assert.Equal(ImportReading.Ok("120"), ImportSuggestions.Rest("120s", 90));
        Assert.Equal(ImportReading.Ok("120"), ImportSuggestions.Rest("2 phút", 90));
    }

    // @BR-f15-import-giao-an-claude-017 @ADR-f15-import-giao-an-claude-008: khoảng → so trung điểm; hoà → mức nhỏ hơn
    [Theory]
    [InlineData("4–6", "5-6")]
    [InlineData("7", "6-8")]
    [InlineData("10-15", "12-15")]
    [InlineData("8–11", "8-10")]
    [InlineData("", "8-12")]
    [InlineData("nhiều", "8-12")]
    public void BR017_Reps_outside_the_list_suggest_the_nearest_level(string text, string suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Reps(text, "8-12"));

    // @BR-f15-import-giao-an-claude-017 @ADR-f15-import-giao-an-claude-008
    [Theory]
    [InlineData("100s", "90")]
    [InlineData("75s", "60")]
    [InlineData("200s", "180")]
    [InlineData("", "120")]
    public void BR017_Rest_outside_the_list_suggests_the_nearest_level_smaller_on_tie(string text, string suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Rest(text, 120));

    // @BR-f15-import-giao-an-claude-017: RIR trống → RIR mặc định của bài trong thư viện
    [Theory]
    [InlineData("", "1-2")]
    [InlineData("1.5", "1-2")]
    [InlineData("5", "4")]
    public void BR017_Rir_blank_or_outside_the_list_suggests_the_library_default_or_nearest(string text, string suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Rir(text, "1-2"));

    // @BR-f15-import-giao-an-claude-017
    [Theory]
    [InlineData("0", "1")]
    [InlineData("8", "6")]
    [InlineData("2-3", "2")]
    [InlineData("", "3")]
    public void BR017_Sets_outside_the_list_suggest_the_nearest_level(string text, string suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Sets(text, 3));

    // @BR-f15-import-giao-an-claude-020
    [Theory]
    [InlineData("PULL", "PULL")]
    [InlineData("pos", "POS")]
    [InlineData("full  body", "FULL BODY")]
    [InlineData("", null)]
    public void BR020_Session_code_matching_a_type_is_taken(string code, string? type) =>
        Assert.Equal(ImportReading.Ok(type), ImportSuggestions.SessionType(code));

    // @BR-f15-import-giao-an-claude-021
    [Theory]
    [InlineData("PULL 2", "PULL")]
    [InlineData("UPPER 1", "UPPER")]
    [InlineData("LOWER + ARMS", null)]
    public void BR021_Unknown_code_suggests_the_type_without_number_suffix(string code, string? type) =>
        Assert.Equal(ImportReading.Suggest(type), ImportSuggestions.SessionType(code));

    // @BR-f15-import-giao-an-claude-027
    [Fact]
    public void BR027_Bench_grip_and_note_are_joined_in_that_order()
    {
        var combined = ImportSuggestions.CombinedNote("30°", "Neutral", "Chậm pha hạ");

        Assert.Equal("Bench 30° · Grip Neutral · Chậm pha hạ", combined);
        Assert.Equal(ImportReading.Ok("Bench 30° · Grip Neutral · Chậm pha hạ"), ImportSuggestions.ExerciseNote(combined));
        Assert.Null(ImportSuggestions.CombinedNote("", " ", null));
        Assert.Equal(ImportReading.Ok(null), ImportSuggestions.ExerciseNote(null));
    }

    // @BR-f15-import-giao-an-claude-027
    [Fact]
    public void BR027_Note_over_500_characters_suggests_the_first_500()
    {
        var note = new string('n', 620);

        Assert.Equal(ImportReading.Suggest(note[..500]), ImportSuggestions.ExerciseNote(note));
    }
    // @BR-f15-import-giao-an-claude-017: số quá lớn → coi như không đọc được số (không lỗi 500), gợi ý mặc định của bài
    [Fact]
    public void BR017_Huge_numbers_are_unreadable_and_fall_back_to_the_library_default()
    {
        var huge = new string('9', 40);
        Assert.Equal(ImportReading.Suggest("90"), ImportSuggestions.Rest("99999999999s", 90));
        Assert.Equal(ImportReading.Suggest("3"), ImportSuggestions.Sets(huge, 3));
        Assert.Equal(ImportReading.Suggest("8-12"), ImportSuggestions.Reps(huge + "-" + huge, "8-12"));
        Assert.Equal(ImportReading.Suggest("2"), ImportSuggestions.Rir(huge, "2"));
    }
}
