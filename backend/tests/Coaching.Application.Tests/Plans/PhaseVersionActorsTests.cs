using Coaching.Application.Plans;
using Coaching.Domain.Coaches;
using Coaching.Domain.Common;

namespace Coaching.Application.Tests.Plans;

public sealed class PhaseVersionActorsTests
{
    // @BR-f06b-phien-ban-giao-an-021: người tạo — coach đang đăng nhập, hệ thống (null), người không còn tra được → "Không rõ" (không để trống)
    [Fact]
    public async Task BR021_Names_the_current_coach_the_system_and_an_unknown_creator()
    {
        var userId = Guid.NewGuid();
        var coach = Coach.Create(userId, "Coach Duobexiuuu", Email.Create("coach@duobexiuuu.vn"));
        var phase = PlanFakes.Phase(coach.Id);

        var name = await PhaseVersionActors.ResolveAsync(phase, coach, new FakeCoachRepository(coach), CancellationToken.None);

        Assert.Equal(
            ("Coach Duobexiuuu", PhaseAudit.SystemActorName, PhaseVersionActors.UnknownActorName),
            (name(userId), name(null), name(Guid.NewGuid())));
        Assert.Equal("Không rõ", PhaseVersionActors.UnknownActorName);
    }
}
