using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client;

/// <summary>Học viên đang đăng nhập + mọi phase thấy được (bỏ Nháp), phase hiện tại / sắp tới, "hôm nay" theo giờ VN của request.</summary>
public sealed record StudentContext(Student Student, IReadOnlyList<Phase> Phases, Phase? Current, Phase? Upcoming, DateOnly Today);

/// <summary>Một phase có nội dung đã nạp trọn + lịch học viên + lần dời + các ngày đã có nhật ký (mọi trạng thái).</summary>
public sealed record StudentPhaseView(Phase Phase, StudentSchedule Schedule, IReadOnlyList<SessionMove> Moves, IReadOnlySet<DateOnly> LoggedDays,
    IReadOnlyDictionary<DateOnly, SessionLogStatus> LogStatuses);

/// <summary>@ADR-f12-nhat-ky-checkin-004: phase có nội dung chứa ngày + buổi dự kiến của ngày (null = ngày không có buổi).</summary>
public sealed record StudentDayView(StudentPhaseView Phase, StudentSession? Session);

/// <summary>
/// NFR-f11-hom-nay-lich-dinh-duong-001: phần nạp chung của mọi API học viên F11 — học viên lấy từ token (không nhận StudentId từ request), phase lọc theo
/// học viên + coach của học viên; phase không thuộc học viên, Nháp, Đã lên lịch coi như không tồn tại (phase.not_found). Public vì handler public inject.
/// </summary>
public sealed class StudentPlanReader(ICurrentUser currentUser, IStudentRepository students, IPhaseRepository phases,
    ITrackingRepository tracking, PhaseActivation activation, IClock clock)
{
    private static readonly Error Unauthenticated = new("auth.unauthenticated", "Chưa đăng nhập.", ErrorKind.Unauthorized);

    public async Task<Result<StudentContext>> LoadAsync(CancellationToken ct = default)
    {
        if (currentUser.UserId is not { } userId)
            return Unauthenticated;
        // NFR-f11-hom-nay-lich-dinh-duong-001: học viên theo token
        if (await students.GetByUserIdAsync(userId, ct) is not { } student)
            return StudentErrors.NotFound;

        var today = clock.Today; // một "hôm nay" cho cả request
        var all = await phases.ListByStudentAsync(student.Id, student.CoachId, ct);
        // @ADR-f06a-phat-hanh-vong-doi-005: phase Đã lên lịch tới hẹn khi chương trình không có phase sống → tự chuyển khi đọc rồi đọc lại danh sách
        if (!all.Any(p => p.Status.IsLive())
            && all.FirstOrDefault(p => p.Status == PhaseStatus.Scheduled && p.StartDate <= today) is { } due
            && await phases.GetAsync(due.Id, student.CoachId, ct) is { } loaded)
        {
            await activation.CatchUpAsync(loaded, token => phases.GetAsync(due.Id, student.CoachId, token), ct);
            all = await phases.ListByStudentAsync(student.Id, student.CoachId, ct);
        }

        // @BR-f11-hom-nay-lich-dinh-duong-003 @BR-f11-hom-nay-lich-dinh-duong-004 @ADR-f11-hom-nay-lich-dinh-duong-002
        var visible = all.Where(StudentPhases.IsVisible).ToList();
        var current = StudentPhases.Current(visible);
        return new StudentContext(student, visible, current, StudentPhases.Upcoming(visible, current), today);
    }

    public async Task<Result<StudentPhaseView>> LoadPhaseAsync(StudentContext context, Guid phaseId, CancellationToken ct = default)
    {
        var own = await LoadOwnPhaseAsync(context, phaseId, ct);
        if (!own.IsSuccess)
            return own.Error!;
        var phase = own.Value;

        var moves = await tracking.ListMovesAsync([phase.Id], ct);
        var logs = await tracking.ListLogsAsync([phase.Id], ct);
        return new StudentPhaseView(phase, StudentSchedule.Of(phase, moves, context.Today), moves, logs.Select(l => l.Date).ToHashSet(),
            logs.ToDictionary(l => l.Date, l => l.Status)); // @BR-f12-nhat-ky-checkin-043
    }

    /// <summary>
    /// Chỉ phase (nạp trọn) của chính học viên và có nội dung — không nạp lần dời / nhật ký. Dùng khi handler tự nạp phần còn lại
    /// (review: @ADR-f09-review-tuan-004 nạp lần dời + nhật ký tuần n−1…n một lần, NFR-f09-review-tuan-006).
    /// </summary>
    public async Task<Result<Phase>> LoadOwnPhaseAsync(StudentContext context, Guid phaseId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        // NFR-f11-hom-nay-lich-dinh-duong-001 @BR-f11-hom-nay-lich-dinh-duong-001 @BR-f11-hom-nay-lich-dinh-duong-002: chỉ phase của chính học viên và có
        // nội dung (Đang chạy / Tạm dừng / Đã kết thúc); còn lại 404 như không tồn tại
        if (context.Phases.FirstOrDefault(p => p.Id == phaseId) is not { } row || !StudentPhases.HasContent(row))
            return PhaseErrors.NotFound;
        if (await phases.GetAsync(phaseId, context.Student.CoachId, ct) is not { } phase || phase.StudentId != context.Student.Id)
            return PhaseErrors.NotFound;
        return phase;
    }

    /// <summary>@ADR-f11-hom-nay-lich-dinh-duong-004: các ngày đã có nhật ký (mọi trạng thái) của phase — lệnh dời gọi lại SAU khi khoá chương trình.</summary>
    public async Task<IReadOnlySet<DateOnly>> LoggedDaysAsync(Guid phaseId, CancellationToken ct = default) =>
        (await tracking.ListLogsAsync([phaseId], ct)).Select(l => l.Date).ToHashSet();

    /// <summary>
    /// @ADR-f12-nhat-ky-checkin-004: phase của một ngày — <paramref name="phaseId"/> có (nhật ký đã có) thì đúng phase đó; không thì phase có nội dung bắt
    /// đầu muộn nhất mà ngày bắt đầu ≤ ngày (phase không chồng ngày). Không có → null.
    /// </summary>
    public async Task<StudentDayView?> LoadDayAsync(StudentContext context, DateOnly date, Guid? phaseId = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var candidate = phaseId is { } id
            ? context.Phases.FirstOrDefault(p => p.Id == id)
            : context.Phases.Where(p => StudentPhases.HasContent(p) && p.StartDate <= date).MaxBy(p => p.StartDate);
        if (candidate is null)
            return null;
        var view = await LoadPhaseAsync(context, candidate.Id, ct);
        return view.IsSuccess ? new StudentDayView(view.Value, view.Value.Schedule.SessionsOn(date).FirstOrDefault()) : null;
    }

    public async Task<StudentPhaseView?> LoadCurrentAsync(StudentContext context, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Current is not { } current || !StudentPhases.HasContent(current))
            return null;
        var view = await LoadPhaseAsync(context, current.Id, ct);
        return view.IsSuccess ? view.Value : null;
    }
}
