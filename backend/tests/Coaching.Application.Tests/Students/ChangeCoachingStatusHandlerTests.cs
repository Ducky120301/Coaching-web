using Coaching.Application.Accounts;
using Coaching.Application.Students;
using Coaching.Application.Students.Commands;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Students;

/// <summary>@BR-f01-p1-tai-khoan-hoc-vien-028: kết thúc coaching thu hồi mọi phiên của học viên, trong cùng transaction.</summary>
public sealed class ChangeCoachingStatusHandlerTests
{
    private sealed class FakeSessionRevoker : ISessionRevoker
    {
        public List<Guid> EndedRevocations { get; } = [];

        public Task RevokeAllAsync(Guid userId, CancellationToken ct = default) =>
            throw new InvalidOperationException("Đổi trạng thái coaching không thu hồi theo lý do đặt lại mật khẩu.");

        public Task RevokeAllOnCoachingEndedAsync(Guid userId, CancellationToken ct = default)
        {
            EndedRevocations.Add(userId);
            return Task.CompletedTask;
        }
    }

    private readonly FakeStudentRepository _students = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionRevoker _sessions = new();
    private readonly Student _student;
    private readonly ChangeCoachingStatusHandler _handler;

    public ChangeCoachingStatusHandlerTests()
    {
        var (coach, coachId) = PlanFakes.CurrentCoach();
        _student = PlanFakes.Student(coachId);
        _students.Students.Add(_student);
        _handler = new ChangeCoachingStatusHandler(coach, _students, _unitOfWork, new FakeAuditLog(), _sessions,
            new FakeClock(new DateOnly(2026, 12, 15)));
    }

    private Task<Coaching.Application.Common.Result<StudentDetailDto>> ChangeAsync(string status) =>
        _handler.HandleAsync(_student.Id, new ChangeCoachingStatusCommand(status, "Kịch bản", Convert.ToBase64String([1, 2, 3])));

    [Fact]
    public async Task BR028_Ending_coaching_revokes_all_sessions_inside_the_transaction()
    {
        var result = await ChangeAsync("Ended");

        Assert.True(result.IsSuccess);
        Assert.Equal([_student.UserId], _sessions.EndedRevocations);
        Assert.Equal(1, _unitOfWork.Transactions);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Theory]
    [InlineData("Paused")]
    public async Task BR028_Pausing_keeps_sessions(string status)
    {
        var result = await ChangeAsync(status);

        Assert.True(result.IsSuccess);
        Assert.Empty(_sessions.EndedRevocations);
    }

    [Fact]
    public async Task BR028_Reopening_after_end_does_not_revoke_again()
    {
        await ChangeAsync("Ended");

        var reopened = await ChangeAsync("Active");

        Assert.True(reopened.IsSuccess);
        Assert.Single(_sessions.EndedRevocations);
        Assert.Equal(CoachingStatus.Active, _student.CoachingStatus);
    }

    [Fact]
    public async Task BR028_Version_conflict_does_not_revoke()
    {
        _unitOfWork.Throw = new Coaching.Application.Common.ConcurrencyConflictException(new InvalidOperationException("rowversion"));

        var result = await ChangeAsync("Ended");

        Assert.False(result.IsSuccess);
        Assert.Empty(_sessions.EndedRevocations);
    }
}
