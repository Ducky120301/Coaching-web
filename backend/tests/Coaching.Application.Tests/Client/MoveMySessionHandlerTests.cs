using Coaching.Application.Client;
using Coaching.Application.Client.Commands;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Microsoft.Extensions.Logging.Abstractions;

namespace Coaching.Application.Tests.Client;

public sealed class MoveMySessionHandlerTests
{
    private readonly ClientFixture _f = new();
    private readonly FakeSessionMoveRepository _moves = new();

    private MoveMySessionHandler Handler(IStudentRepository? students = null) =>
        new(_f.Reader(ClientFixture.D(11, 30)), students ?? _f.Students, _f.Phases, _moves, _f.UnitOfWork, NullLogger<MoveMySessionHandler>.Instance);

    // CLAUDE.md "mỗi use case gồm 1 handler + 1 validator": thiếu ngày gốc hoặc ngày mới → 400 session_move.dates_required, không khoá, không lưu
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ADR004_Missing_dates_are_rejected_before_any_lock(bool hasFrom, bool hasTo)
    {
        var command = new MoveSessionCommand(hasFrom ? new DateOnly(2026, 11, 30) : null, hasTo ? new DateOnly(2026, 12, 2) : null);

        var result = await Handler().HandleAsync(Guid.NewGuid(), command);

        Assert.Equal(("session_move.dates_required", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal((0, 0, 0), (_f.Phases.LockCalls, _f.UnitOfWork.Transactions, _f.UnitOfWork.SaveCount));
        Assert.Empty(_moves.Added);
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-004: mã lỗi dời (tech-design §3) → loại lỗi ProblemDetails
    [Theory]
    [InlineData(SessionMoveCodes.CoachingEnded, ErrorKind.Conflict)]
    [InlineData(SessionMoveCodes.PhaseNotRunning, ErrorKind.Conflict)]
    [InlineData(SessionMoveCodes.NoSession, ErrorKind.NotFound)]
    [InlineData(SessionMoveCodes.Logged, ErrorKind.Conflict)]
    [InlineData(SessionMoveCodes.PastDay, ErrorKind.Validation)]
    [InlineData(SessionMoveCodes.AfterEnd, ErrorKind.Validation)]
    [InlineData(SessionMoveCodes.OtherWeek, ErrorKind.Validation)]
    [InlineData(SessionMoveCodes.DayTaken, ErrorKind.Conflict)]
    [InlineData(SessionMoveCodes.DayLogged, ErrorKind.Conflict)]
    [InlineData(SessionMoveCodes.SameDay, ErrorKind.Validation)]
    public void ADR004_Move_codes_map_to_problem_kinds(string code, ErrorKind kind)
    {
        var error = MyPlanErrors.Move(new DomainException(code, "câu báo"));

        Assert.Equal((code, "câu báo", kind), (error.Code, error.Message, error.Kind));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-004: ngày có nhật ký lấy từ lần đọc SAU khoá — nhật ký chỉ xuất hiện ở lần đọc thứ hai vẫn chặn việc dời
    [Fact]
    public async Task ADR004_Logged_days_are_read_after_the_program_lock()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", ClientFixture.D(11, 30)));
        _f.Tracking.OnListLogs = call =>
        {
            if (call == 2)
                _f.Tracking.Logs.Add(SessionLog.Record(_f.Student.Id, phase.Id, new DateOnly(2026, 12, 1), "Push", SessionLogStatus.Completed, [], DateTimeOffset.UtcNow));
        };

        var result = await Handler().HandleAsync(phase.Id, new MoveSessionCommand(new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 1)));

        Assert.Equal(("session_move.day_logged", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(1, _f.Phases.LockCalls);
        Assert.Empty(_moves.Added);
    }
    // @BR-f11-hom-nay-lich-dinh-duong-020 @ADR-f11-hom-nay-lich-dinh-duong-004: trạng thái coaching đọc LẠI sau khoá — học viên còn Đang coaching ở lần đọc
    // trước khoá nhưng coach vừa kết thúc coaching (lần đọc trong transaction) → 409 session_move.coaching_ended, không lưu lần dời
    [Fact]
    public async Task BR020_Coaching_status_is_read_after_the_program_lock()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", ClientFixture.D(11, 30)));
        var ended = Student.Create(_f.CoachId, _f.Student.UserId, _f.Student.FullName, _f.Student.Email, DateTimeOffset.UnixEpoch);
        ended.ChangeCoachingStatus(CoachingStatus.Ended, "Kết thúc coaching", Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        var result = await Handler(new AfterLockStudents(_f.Students, ended))
            .HandleAsync(phase.Id, new MoveSessionCommand(ClientFixture.D(11, 30), ClientFixture.D(12, 2)));

        Assert.Equal((SessionMoveCodes.CoachingEnded, ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Empty(_moves.Added);
        Assert.Equal(0, _f.UnitOfWork.SaveCount);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-003 @BR-f14-chinh-hanh-vi-nho-003 @ADR-f14-chinh-hanh-vi-nho-002: lần lưu đụng dòng vừa bị sửa / xoá ở nơi khác
    // (ConcurrencyConflictException) → 409 session_move.schedule_changed, không phải 500
    [Fact]
    public async Task BR003_Concurrency_conflict_returns_schedule_changed()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", ClientFixture.D(11, 30)));
        _f.UnitOfWork.Throw = new ConcurrencyConflictException(new InvalidOperationException("row changed"));

        var result = await Handler().HandleAsync(phase.Id, new MoveSessionCommand(ClientFixture.D(11, 30), ClientFixture.D(12, 2)));

        Assert.Equal(("session_move.schedule_changed", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal("Lịch vừa thay đổi, tải lại để xem mới nhất.", result.Error.Message);
    }

    /// <summary>Lần đọc theo token (trước khoá) thấy hồ sơ gốc; lần đọc theo Id (trong transaction, sau khoá) thấy <paramref name="afterLock"/>.</summary>
    private sealed class AfterLockStudents(IStudentRepository inner, Student afterLock) : IStudentRepository
    {
        public Task<Student?> GetAsync(Guid id, Guid coachId, CancellationToken cancellationToken = default) => Task.FromResult<Student?>(afterLock);

        public Task<Student?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken cancellationToken = default) =>
            inner.GetForUpdateAsync(id, coachId, expectedVersion, cancellationToken);

        public Task<Student?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) => inner.GetByUserIdAsync(userId, cancellationToken);

        public Task<Student?> GetTrackedByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
            inner.GetTrackedByUserIdAsync(userId, cancellationToken);

        public Task<IReadOnlyList<StudentSummary>> ListAsync(Guid coachId, string normalizedQuery, CancellationToken cancellationToken = default) =>
            inner.ListAsync(coachId, normalizedQuery, cancellationToken);

        public void Add(Student student) => inner.Add(student);
    }
}
