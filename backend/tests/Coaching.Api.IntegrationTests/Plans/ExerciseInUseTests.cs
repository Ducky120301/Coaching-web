using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Exercises;
using Coaching.Application.Plans;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static Coaching.Api.IntegrationTests.Plans.SessionExerciseRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class ExerciseInUseTests(ApiFactory factory)
{
    private static string Url(Guid id) => $"{ExerciseRequests.Url}/{id}";

    private static async Task<(ExerciseDetailDto Exercise, PhaseDetailDto Phase)> ExerciseInPhaseAsync(HttpClient admin)
    {
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"), "Đùi trước", "Machine");
        var phase = await SaveOkAsync(admin, await NewPhaseAsync(admin), [Legs(Row(exercise.Id))]);
        return (exercise, phase);
    }

    private static async Task AssertInUseAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("exercise.in_use", json.RootElement.GetProperty("code").GetString());
        Assert.Equal("Bài đang có trong giáo án, chỉ ẩn được.", json.RootElement.GetProperty("title").GetString());
    }

    // @BR-f05a-phase-buoi-tap-033: bài trong phase nháp → 409 exercise.in_use, bài vẫn còn, ẩn được
    [Fact]
    public async Task BR033_Exercise_in_a_draft_phase_cannot_be_deleted_only_hidden()
    {
        var admin = await factory.AdminClientAsync();
        var (exercise, _) = await ExerciseInPhaseAsync(admin);

        await AssertInUseAsync(await admin.DeleteAsync(Url(exercise.Id)));

        Assert.Equal(exercise.Name, (await ExerciseRequests.GetAsync(admin, exercise.Id)).Name);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Url(exercise.Id)}/hide", null)).StatusCode);
    }

    // @BR-f05a-phase-buoi-tap-033: xoá phase nháp duy nhất có bài → xoá được bài
    [Fact]
    public async Task BR033_Deleting_the_only_phase_frees_the_exercise()
    {
        var admin = await factory.AdminClientAsync();
        var (exercise, phase) = await ExerciseInPhaseAsync(admin);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{PhasesUrl}/{phase.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Url(exercise.Id))).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Url(exercise.Id))).StatusCode);
    }

    // @ADR-f05a-phase-buoi-tap-006: bước kiểm bị vượt (IExerciseUsage giả "chưa dùng" — như hai request đua) → FK (SQL 547)
    // vẫn chặn, map ReferenceConstraintException → 409 exercise.in_use; bài còn nguyên
    [Fact]
    public async Task ADR006_Foreign_key_blocks_the_delete_when_the_check_is_bypassed()
    {
        var admin = await factory.AdminClientAsync();
        var (exercise, _) = await ExerciseInPhaseAsync(admin);
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            services.RemoveAll<IExerciseUsage>();
            services.AddScoped<IExerciseUsage, NeverUsed>();
        }));
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        await AssertInUseAsync(await racing.DeleteAsync(Url(exercise.Id)));

        Assert.Equal(exercise.Name, (await ExerciseRequests.GetAsync(admin, exercise.Id)).Name);
    }

    // @ADR-f05a-phase-buoi-tap-006: cài đặt đăng ký là truy vấn giáo án — true chỉ khi có dòng bài trỏ tới bài
    [Fact]
    public async Task ADR006_Registered_usage_reports_exercises_in_phases()
    {
        var admin = await factory.AdminClientAsync();
        var (used, _) = await ExerciseInPhaseAsync(admin);
        var unused = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Leg Press"));

        await using var scope = factory.Services.CreateAsyncScope();
        var usage = scope.ServiceProvider.GetRequiredService<IExerciseUsage>();

        Assert.IsType<PhaseExerciseUsage>(usage);
        Assert.True(await usage.IsUsedAsync(used.Id));
        Assert.False(await usage.IsUsedAsync(unused.Id));
    }

    private sealed class NeverUsed : IExerciseUsage
    {
        public Task<bool> IsUsedAsync(Guid exerciseId, CancellationToken ct = default) => Task.FromResult(false);
    }
}
