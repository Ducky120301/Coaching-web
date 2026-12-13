using Coaching.Application.Client;
using Coaching.Application.Client.Commands;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using Microsoft.Extensions.Logging.Abstractions;

namespace Coaching.Application.Tests.Client;

public sealed class MoveMySessionHandlerTests
{
    private readonly ClientFixture _f = new();
    private readonly FakeSessionMoveRepository _moves = new();

    private MoveMySessionHandler Handler() =>
        new(_f.Reader(ClientFixture.D(11, 30)), _f.Phases, _moves, _f.UnitOfWork, NullLogger<MoveMySessionHandler>.Instance);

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

}
