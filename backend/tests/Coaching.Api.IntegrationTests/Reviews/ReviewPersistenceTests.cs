using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Common;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Coaching.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class ReviewPersistenceTests(ApiFactory factory)
{
    private static readonly DateTimeOffset At = new(2026, 11, 23, 7, 30, 0, TimeSpan.FromHours(7));

    private async Task<(Guid StudentId, Guid PhaseId)> SeedOwnersAsync()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Review");
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 2", new DateOnly(2030, 1, 7)));
        return (student.Id, phase.Id);
    }

    // NFR-f09-review-tuan-003: bản chụp + nội dung + dấu link + phản hồi đọc lại đủ
    [Fact]
    public async Task NFR003_Review_round_trips_with_snapshot_and_marks()
    {
        var (studentId, phaseId) = await SeedOwnersAsync();
        var incline = new WeekExercise(Guid.NewGuid(), "Incline dumbbell press");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var review = WeeklyReview.Submit(studentId, phaseId, 2, At.AddHours(16), ReviewContent.Create(4, "Ghi chú",
                "https://drive.google.com/drive/folders/1aX", [(incline.ExerciseId, "https://drive.google.com/file/d/1/view")], [incline]),
                "{\"schemaVersion\":1}", At);
            review.MarkLink(1, incline.ExerciseId, LinkMark.NoAccess);
            review.RequestMoreInfo(1, ["Cấp quyền xem video form"], Guid.NewGuid(), At.AddHours(1));
            scope.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>().Add(review);
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync();
        }

        await using var read = factory.Services.CreateAsyncScope();
        var loaded = await read.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>().GetAsync(studentId, phaseId, 2);

        Assert.NotNull(loaded);
        Assert.Equal((WeeklyReviewStatus.NeedsMoreInfo, 1, false), (loaded!.Status, loaded.LatestNumber, loaded.IsLate));
        Assert.Equal(("Ghi chú", "{\"schemaVersion\":1}"), (loaded.Latest.Note, loaded.Latest.Snapshot));
        Assert.Equal(4, loaded.Latest.Stress);
        Assert.Equal(LinkMark.NoAccess, Assert.Single(loaded.Latest.Videos).Mark);
        Assert.Equal(["Cấp quyền xem video form"], Assert.Single(loaded.Responses).Items);
    }

    // NFR-f09-review-tuan-003: dấu link đặt trên review đã lưu (thay cả list JSON) được ghi lại qua GetForUpdateAsync
    [Fact]
    public async Task NFR003_Link_mark_on_tracked_review_is_persisted()
    {
        var (studentId, phaseId) = await SeedOwnersAsync();
        var incline = new WeekExercise(Guid.NewGuid(), "Incline dumbbell press");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>().Add(WeeklyReview.Submit(studentId, phaseId, 2, At.AddHours(16),
                ReviewContent.Create(4, null, null, [(incline.ExerciseId, "https://drive.google.com/file/d/1/view")], [incline]), "{}", At));
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync();
        }
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var repo = scope.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>();
            var result = await db.ExecuteInTransactionAsync(async ct =>
            {
                var review = await repo.GetForUpdateAsync(studentId, phaseId, 2, ct);
                review!.MarkLink(1, incline.ExerciseId, LinkMark.Ok);
                await db.SaveChangesAsync(ct);
                return Result<bool>.Success(true);
            });
            Assert.True(result.IsSuccess);
        }

        await using var read = factory.Services.CreateAsyncScope();
        var loaded = await read.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>().GetAsync(studentId, phaseId, 2);
        Assert.Equal(LinkMark.Ok, Assert.Single(loaded!.Latest.Videos).Mark);
    }

    // NFR-f09-review-tuan-004: unique (StudentId, PhaseId, WeekNumber)
    [Fact]
    public async Task NFR004_Second_review_for_same_week_violates_unique_index()
    {
        var (studentId, phaseId) = await SeedOwnersAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.WeeklyReviews.Add(WeeklyReview.SubmitLegacy(studentId, phaseId, 2, At));
        db.WeeklyReviews.Add(WeeklyReview.SubmitLegacy(studentId, phaseId, 2, At));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    // @ADR-f09-review-tuan-002: nháp lưu, đọc, xoá
    [Fact]
    public async Task ADR002_Draft_round_trips()
    {
        var (studentId, phaseId) = await SeedOwnersAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var repo = scope.ServiceProvider.GetRequiredService<IReviewDraftRepository>();
        repo.Add(ReviewDraft.Create(studentId, phaseId, 2, ReviewContent.Create(null, "Vai trái hơi mỏi", null, [], []), At));
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var readOnly = await repo.GetAsync(studentId, phaseId, 2);
        Assert.Equal("Vai trái hơi mỏi", readOnly!.Note);
        Assert.Empty(db.ChangeTracker.Entries<ReviewDraft>()); // GetAsync không theo dõi
        var draft = await repo.GetForUpdateAsync(studentId, phaseId, 2);
        Assert.Equal("Vai trái hơi mỏi", draft!.Note);
        repo.Remove(draft);
        await db.SaveChangesAsync();
        Assert.Null(await repo.GetForUpdateAsync(studentId, phaseId, 2));
    }

    // @ADR-f09-review-tuan-010: hạn review riêng lưu hai cột và dựng lại khi đọc; bỏ → null
    [Fact]
    public async Task ADR010_Student_review_deadline_round_trips()
    {
        var (studentId, _) = await SeedOwnersAsync();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var student = await db.Students.SingleAsync(s => s.Id == studentId);
            student.SetReviewDeadline(ReviewDeadline.Create(2, new TimeOnly(9, 30)), At);
            await db.SaveChangesAsync();
        }
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var student = await db.Students.SingleAsync(s => s.Id == studentId);
            Assert.Equal(ReviewDeadline.Create(2, new TimeOnly(9, 30)), student.ReviewDeadline);
            student.SetReviewDeadline(null, At);
            await db.SaveChangesAsync();
        }

        await using var read = factory.Services.CreateAsyncScope();
        var reloaded = await read.ServiceProvider.GetRequiredService<AppDbContext>().Students.AsNoTracking().SingleAsync(s => s.Id == studentId);
        Assert.Null(reloaded.ReviewDeadline);
    }

    // tech-design §3 Data Model: review F08 cũ (không bản) → bản 1 không bản chụp + phản hồi rỗng — chạy lại đúng hai lệnh INSERT của script trên một dòng cũ
    [Fact]
    public async Task Legacy_rows_get_submission_and_response()
    {
        var (studentId, phaseId) = await SeedOwnersAsync();
        var reviewId = Guid.NewGuid();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlAsync($@"INSERT INTO [WeeklyReviews]([Id],[StudentId],[PhaseId],[WeekNumber],[Status],[SubmittedAt],[RespondedAt])
            VALUES ({reviewId}, {studentId}, {phaseId}, 3, 'Responded', {At}, {At.AddDays(1)})");
        var script = await File.ReadAllTextAsync(Path.Combine(DatabaseFixture.FindChangelogDirectory(), "v0.14.0", "scripts", "0001-weekly-review.sql"));
        // hai lệnh INSERT của script, thu hẹp về đúng dòng cũ vừa thêm — không chạm review của test khác trong DB dùng chung
        var scope1 = $"WHERE [WeeklyReviews].[Id] = '{reviewId}' AND NOT EXISTS";
        var scope2 = $"WHERE r.[Id] = '{reviewId}' AND r.[RespondedAt] IS NOT NULL";
        var inserts = System.Text.RegularExpressions.Regex.Split(script, @"^\s*GO\s*$", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Where(b => b.Contains("INSERT INTO", StringComparison.Ordinal))
            .Select(b => b.Replace("WHERE NOT EXISTS", scope1, StringComparison.Ordinal)
                .Replace("WHERE r.[RespondedAt] IS NOT NULL", scope2, StringComparison.Ordinal))
            .ToList();
        Assert.Equal(2, inserts.Count);
        Assert.Contains(scope1, inserts[0], StringComparison.Ordinal);
        Assert.Contains(scope2, inserts[1], StringComparison.Ordinal);
        foreach (var insert in inserts)
            await db.Database.ExecuteSqlRawAsync(insert);

        var loaded = await scope.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>().GetAsync(studentId, phaseId, 3);
        Assert.Equal((1, (string?)null), (loaded!.Latest.Number, loaded.Latest.Snapshot));
        Assert.Equal(ReviewResponseKind.Responded, Assert.Single(loaded.Responses).Kind);
    }
}
