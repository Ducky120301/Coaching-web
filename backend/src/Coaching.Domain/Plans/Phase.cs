using System.Globalization;
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-001: phase của chương trình — đơn vị soạn/lưu/khoá lạc quan; sở hữu buổi tập (PhaseSession).
/// CoachId/StudentId chép từ chương trình để lọc theo coach (NFR-f05a-phase-buoi-tap-002).
/// </summary>
public sealed class Phase : AggregateRoot<Guid>
{
    public const int NameMaxLength = 100;
    public const int GoalMaxLength = 200;
    public const int NoteMaxLength = 2000;
    public const int MinWeeks = 1;
    public const int MaxWeeks = 52;
    public const int MinSessions = 1;
    public const int MaxSessions = 7;
    public const int ConclusionMaxLength = 2000; // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007

    private readonly List<PhaseSession> _sessions = [];
    private readonly List<Meal> _meals = [];
    private readonly List<PhasePause> _pauses = [];

    public Guid ProgramId { get; private set; }

    public Guid CoachId { get; private set; }

    public Guid StudentId { get; private set; }

    public string Name { get; private set; } = default!;

    public DateOnly StartDate { get; private set; }

    public int Weeks { get; private set; }

    public int SessionsPerWeek { get; private set; }

    public string? Goal { get; private set; }

    public string? ScheduleNote { get; private set; }

    public PhaseStatus Status { get; private set; }

    /// <summary>
    /// @BR-f06a-phat-hanh-vong-doi-020 @ADR-f06a-phat-hanh-vong-doi-012: ngày kết thúc thực tế (giờ VN) — chỉ có khi Ended
    /// (CK_Phases_EndedOn); khác <see cref="EndDate"/> (kết thúc dự kiến).
    /// </summary>
    public DateOnly? EndedOn { get; private set; }

    /// <summary>@ADR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-004: kết luận mới nhất (học viên xem được); null = chưa có (phase chưa kết thúc / kết thúc trước F10).</summary>
    public string? Conclusion { get; private set; }

    /// <summary>@ADR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-005: lý do và mục tiêu phase tiếp theo — chỉ coach xem.</summary>
    public string? NextPhaseNote { get; private set; }

    /// <summary>@BR-f10-chuyen-phase-006: thời điểm lưu kết luận cuối.</summary>
    public DateTimeOffset? ConclusionUpdatedAt { get; private set; }

    /// <summary>@BR-f10-chuyen-phase-006: người lưu kết luận cuối (UserId của coach).</summary>
    public Guid? ConclusionUpdatedByUserId { get; private set; }

    /// <summary>rowversion do SQL Server sinh, dùng chặn ghi đè khi lưu nháp.</summary>
    public byte[] Version { get; private set; } = [];

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035: chỉ tiêu hoạt động; phase mới/phase cũ = chưa đặt gì.</summary>
    public ActivityTargets Targets { get; private set; } = ActivityTargets.Empty;

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: chỉ số học viên phải check-in.</summary>
    public CheckInMetric CheckInMetrics { get; private set; }

    /// <summary>@ADR-f10-chuyen-phase-002: khoảng tạm dừng dạng giá trị (theo ngày dừng) cho <see cref="PhaseTimeline"/>.</summary>
    public IReadOnlyList<PausePeriod> PausePeriods =>
        _pauses.OrderBy(p => p.PausedOn).Select(p => new PausePeriod(p.PausedOn, p.ResumedOn)).ToList();

    /// <summary>
    /// @ADR-f10-chuyen-phase-002: lịch của phase — một nguồn cho mọi phép tính ngày. Khoảng đang mở chưa tính ngày nào (ngày kết thúc dự kiến như thể
    /// tiếp tục ngay ngày dừng); cần "tới hôm qua" thì dùng <see cref="TimelineOn"/>.
    /// </summary>
    public PhaseTimeline Timeline => PhaseTimeline.Of(StartDate, Weeks, PausePeriods);

    /// <summary>@ADR-f10-chuyen-phase-002: khoảng đang mở tính tới hôm qua khi cần ngày kết thúc dự kiến tạm thời — <paramref name="today"/> = IClock.Today.</summary>
    public PhaseTimeline TimelineOn(DateOnly today) => PhaseTimeline.Of(StartDate, Weeks, PausePeriods, today);

    // @BR-f05a-phase-buoi-tap-007
    public DateOnly EndDate => Timeline.EndDate;

    /// <summary>
    /// Số tuần phase Đã kết thúc thực sự đã chạy: tuần có mốc bắt đầu muộn nhất không sau <see cref="EndedOn"/> (kết thúc sớm → ít hơn số tuần dự kiến,
    /// kết thúc sau ngày kết thúc dự kiến → tính cả tuần quá hạn); null khi chưa kết thúc. Change doc 2026-12-15-phase-ket-thuc-som-khoang-thuc-te.
    /// </summary>
    public int? EndedWeeks
    {
        get
        {
            if (Status != PhaseStatus.Ended || EndedOn is not { } ended)
                return null;
            var timeline = TimelineOn(ended);
            var weeks = 1;
            while (timeline.WeekRange(weeks + 1).Start <= ended)
                weeks++;
            return weeks;
        }
    }

    public IReadOnlyList<PhaseSession> Sessions => _sessions.OrderBy(s => s.Position).ToList();

    /// <summary>@BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005: thực đơn duy nhất của phase, theo Position.</summary>
    public IReadOnlyList<Meal> Meals => _meals.OrderBy(m => m.Position).ToList();

    /// <summary>@BR-f05b-thuc-don-chi-tieu-017: tổng ngày = mọi món của mọi bữa (thực đơn dùng chung mọi ngày — BR-f05b-thuc-don-chi-tieu-001).</summary>
    public MacroAmounts MenuTotals => MacroAmounts.Sum(_meals.Select(m => m.Totals));

    private readonly List<OriginalMeal> _originalMeals = [];

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-001: thực đơn gốc đã chốt, theo Position; rỗng = chưa chốt.</summary>
    public IReadOnlyList<OriginalMeal> OriginalMeals => _originalMeals.OrderBy(m => m.Position).ToList();

    // @BR-f05b-thuc-don-chi-tieu-026: không cột cờ riêng — chốt thực đơn rỗng = chưa có gốc (PO OQ-23)
    public bool HasOriginalMenu => _originalMeals.Count > 0;

    private readonly List<PhaseSupplement> _supplements = [];

    /// <summary>@BR-f05b-thuc-don-chi-tieu-034: thực phẩm bổ sung theo Position.</summary>
    public IReadOnlyList<PhaseSupplement> Supplements => _supplements.OrderBy(s => s.Position).ToList();

    private readonly List<PhaseVersion> _versions = [];

    /// <summary>@ADR-f06b-phien-ban-giao-an-004: các phiên bản theo số bản; phase chưa từng chạy → rỗng (@BR-f06b-phien-ban-giao-an-022).</summary>
    public IReadOnlyList<PhaseVersion> Versions => _versions.OrderBy(v => v.Number).ToList();

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: bản đang áp dụng = bản Applied có ngày hiệu lực muộn nhất — bảng nội dung là nội dung bản này.</summary>
    public PhaseVersion? CurrentVersion => _versions.Where(v => v.Status == PhaseVersionStatus.Applied).MaxBy(v => v.EffectiveDate);

    /// <summary>@BR-f06b-phien-ban-giao-an-012: bản chờ hiệu lực (tối đa một).</summary>
    public PhaseVersion? PendingVersion => _versions.FirstOrDefault(v => v.Status == PhaseVersionStatus.Pending);

    /// <summary>@ADR-f10-chuyen-phase-002: các khoảng tạm dừng theo ngày dừng; khoảng mở (ResumedOn null) = phase đang Tạm dừng.</summary>
    public IReadOnlyList<PhasePause> Pauses => _pauses.OrderBy(p => p.PausedOn).ToList();

    /// <summary>@BR-f10-chuyen-phase-015: ngày tạm dừng của khoảng đang mở; null = phase không tạm dừng.</summary>
    public DateOnly? PausedSince => _pauses.FirstOrDefault(p => p.IsOpen)?.PausedOn;

    private Phase() { }

    private Phase(Guid id) : base(id) { }

    // @BR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-002: phase thuộc chương trình của học viên, mới tạo luôn là Nháp
    public static Phase CreateDraft(Guid programId, Guid coachId, Guid studentId, PhaseInfo info)
    {
        if (programId == Guid.Empty || coachId == Guid.Empty || studentId == Guid.Empty)
            throw new DomainException("phase.owner_required", "Phase phải thuộc chương trình của một học viên.");

        var phase = new Phase(Guid.CreateVersion7())
        {
            ProgramId = programId,
            CoachId = coachId,
            StudentId = studentId,
            Status = PhaseStatus.Draft,
            // @BR-f05b-thuc-don-chi-tieu-046 @ADR-f05b-thuc-don-chi-tieu-010: Cân nặng, Bước, Ngủ, Tuân thủ; Vòng eo chưa chọn
            CheckInMetrics = global::Coaching.Domain.Plans.CheckInMetrics.Default,
        };
        phase.UpdateInfo(info);
        return phase;
    }

    /// <summary>@ADR-f05a-phase-buoi-tap-001: kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên.</summary>
    public void UpdateInfo(PhaseInfo info)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        ArgumentNullException.ThrowIfNull(info);

        // @BR-f05a-phase-buoi-tap-003
        var name = info.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new DomainException("phase.name_required", "Nhập tên phase.");
        if (name.Length > NameMaxLength)
            throw new DomainException("phase.name_too_long", $"Tên phase tối đa {NameMaxLength} ký tự.");

        // @BR-f05a-phase-buoi-tap-004: bắt buộc, ngày quá khứ vẫn được
        if (info.StartDate is not { } start)
            throw new DomainException("phase.start_required", "Chọn ngày bắt đầu phase.");

        // @BR-f05a-phase-buoi-tap-005
        if (info.Weeks is not { } weeks || weeks is < MinWeeks or > MaxWeeks)
            throw new DomainException("phase.weeks_out_of_range", $"Số tuần phải từ {MinWeeks} đến {MaxWeeks}.");

        // @BR-f05a-phase-buoi-tap-012: số buổi mỗi tuần là số nguyên 1–7
        if (info.SessionsPerWeek is not { } sessionsPerWeek || sessionsPerWeek is < MinSessions or > MaxSessions)
            throw new DomainException("phase.sessions_per_week_out_of_range",
                $"Số buổi mỗi tuần phải từ {MinSessions} đến {MaxSessions}.");

        // @BR-f05a-phase-buoi-tap-010
        var goal = OptionalText.Normalize(info.Goal, GoalMaxLength, "phase.goal_too_long",
            $"Mục tiêu phase tối đa {GoalMaxLength} ký tự.");

        // @BR-f05a-phase-buoi-tap-011
        var note = OptionalText.Normalize(info.ScheduleNote, NoteMaxLength, "phase.note_too_long",
            $"Ghi chú lịch tuần tối đa {NoteMaxLength} ký tự.");

        Name = name;
        StartDate = start;
        Weeks = weeks;
        SessionsPerWeek = sessionsPerWeek;
        Goal = goal;
        ScheduleNote = note;
    }

    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-001: nhân bản phase này thành một phase Nháp MỚI thuộc chương trình/học viên đích. Phase này
    /// (nguồn) không đổi. Chỉ <paramref name="startDate"/> do coach nhập; mọi thứ khác chép từ nguồn đã lưu. Thứ tự trong thân:
    /// thông tin → buổi (+ bài) → thực đơn gốc + bảng ánh xạ → thực đơn → thực phẩm bổ sung → chỉ tiêu → chỉ số check-in.
    /// @BR-f05c-nhan-ban-phase-020 @BR-f05c-nhan-ban-phase-021 @BR-f05c-nhan-ban-phase-022 @BR-f05c-nhan-ban-phase-023
    /// @BR-f05c-nhan-ban-phase-024 @BR-f05c-nhan-ban-phase-025: thực đơn, thực đơn gốc (lineage remap), thực phẩm bổ sung, chỉ tiêu, check-in.
    /// </summary>
    public Phase CloneTo(Guid programId, Guid coachId, Guid studentId, DateOnly? startDate)
    {
        // @BR-f05c-nhan-ban-phase-009: luôn là phase Nháp mới, bất kể trạng thái nguồn (CreateDraft đặt Draft, Id mới)
        // @BR-f05c-nhan-ban-phase-010 @BR-f05c-nhan-ban-phase-011: ngày bắt đầu bắt buộc, là ngày coach nhập (quá khứ được),
        // không lấy StartDate của nguồn — thiếu → phase.start_required từ UpdateInfo
        // @BR-f05c-nhan-ban-phase-014: tên ban đầu = tên nguồn (được trùng tên)
        // @BR-f05c-nhan-ban-phase-015: số tuần, số buổi mỗi tuần, mục tiêu (kể cả null), ghi chú lịch tuần
        var clone = CreateDraft(programId, coachId, studentId,
            new PhaseInfo(Name, startDate, Weeks, SessionsPerWeek, Goal, ScheduleNote));

        // @BR-f05c-nhan-ban-phase-016 @BR-f05c-nhan-ban-phase-017 @BR-f05c-nhan-ban-phase-018 @BR-f05c-nhan-ban-phase-019: chép
        // thẳng buổi + bài (Id mới, giữ bản chụp) — không qua ReplaceSessions nên bài đang ẩn/đã sửa trong thư viện vẫn giữ (OQ-06)
        clone._sessions.AddRange(_sessions.OrderBy(s => s.Position).Select(PhaseSession.CopyOf));

        // @BR-f05c-nhan-ban-phase-022 @ADR-f05c-nhan-ban-phase-002: chép thực đơn gốc TRƯỚC, ghi bảng ánh xạ Id gốc nguồn → Id gốc bản
        var idMap = new Dictionary<Guid, Guid>();
        clone._originalMeals.AddRange(_originalMeals.Select(meal => OriginalMeal.CopyOf(meal, idMap)));
        Func<Guid, Guid?> remap = id => idMap.TryGetValue(id, out var mapped) ? mapped : null;

        // @BR-f05c-nhan-ban-phase-020 @BR-f05c-nhan-ban-phase-021 @BR-f05c-nhan-ban-phase-023: bữa/món giữ bản chụp, lineage trỏ gốc của bản
        // @BR-f05c-nhan-ban-phase-028: mọi dòng con là đối tượng mới, Id mới — sửa/xoá nguồn không chạm bản và ngược lại
        // @BR-f05c-nhan-ban-phase-030: món (thực đơn và thực đơn gốc) của bản giữ FoodId → PhaseFoodUsage/UsesFoodAsync (F05b, không đổi —
        // @ADR-f05c-nhan-ban-phase-007) thấy bản nhân bản như mọi phase Nháp khác
        clone._meals.AddRange(_meals.Select(meal => Meal.CopyOf(meal, remap)));

        // @BR-f05c-nhan-ban-phase-024
        clone._supplements.AddRange(_supplements.Select(PhaseSupplement.CopyOf));

        // @BR-f05c-nhan-ban-phase-025: gán thẳng (không qua SetTargets/SetCheckInMetrics — nguồn đã hợp lệ), kể cả tập chỉ số rỗng:
        // ghi đè mặc định 4 chỉ số mà CreateDraft vừa đặt
        clone.Targets = Targets;
        clone.CheckInMetrics = CheckInMetrics;

        return clone;
    }

    /// <summary>
    /// Thay buổi (Task 3) và bài trong buổi. @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-021 @BR-f05a-phase-buoi-tap-022
    /// @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005: dòng mới chụp bản từ thư viện
    /// (<paramref name="snapshotFor"/> null = bài ẩn/không thuộc coach → từ chối) và nhận liều mặc định
    /// (<paramref name="defaultDoseFor"/>); dòng cũ giữ bản chụp. Mọi dòng được kiểm trước khi phase bị đổi.
    /// </summary>
    public void ReplaceSessions(IReadOnlyList<SessionDraft> sessions, Func<Guid, ExerciseSnapshot?> snapshotFor,
        Func<Guid, PlanDose> defaultDoseFor)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(snapshotFor);
        ArgumentNullException.ThrowIfNull(defaultDoseFor);

        var current = Sessions.ToDictionary(s => s.Id);
        var pending = new List<IReadOnlyList<SessionExercise.Pending>>(sessions.Count);
        foreach (var draft in sessions)
        {
            IReadOnlyDictionary<Guid, SessionExercise> rows = draft.Id is { } id && current.TryGetValue(id, out var session)
                ? session.Exercises.ToDictionary(e => e.Id)
                : new Dictionary<Guid, SessionExercise>();
            var claimed = new HashSet<Guid>();
            pending.Add((draft.Exercises ?? [])
                .Select(row => SessionExercise.Check(row, rows, claimed, snapshotFor, defaultDoseFor))
                .ToList());
        }

        ApplySessions(sessions);

        var ordered = Sessions;
        if (ordered.Count != pending.Count)
            throw new InvalidOperationException("Số buổi sau khi thay không khớp số buổi gửi lên.");
        for (var i = 0; i < ordered.Count; i++)
            ordered[i].ReplaceExercises(pending[i]);
    }

    /// <summary>Thay buổi khi không có thư viện bài tập: dòng bài cũ giữ nguyên, mọi dòng bài mới bị từ chối.</summary>
    public void ReplaceSessions(IReadOnlyList<SessionDraft> sessions) =>
        ReplaceSessions(sessions, _ => null, _ => PlanDose.Default);

    /// <summary>
    /// @ADR-f05a-phase-buoi-tap-002 @ADR-f05a-phase-buoi-tap-003: thay toàn bộ buổi theo danh sách gửi lên — thứ tự danh sách là
    /// Position 1..n; buổi có Id đang thuộc phase được sửa tại chỗ (giữ Id), không Id hoặc Id lạ là buổi mới, buổi vắng mặt bị xoá.
    /// Chỉ dựng buổi, bỏ qua <see cref="SessionDraft.Exercises"/> (bài do ReplaceSessions 3 tham số xử lý). Kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên.
    /// </summary>
    private void ApplySessions(IReadOnlyList<SessionDraft> sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);

        // @BR-f05a-phase-buoi-tap-016: chỉ kiểm từng buổi — số buổi đã xếp ngày không phải bằng số buổi mỗi tuần,
        // buổi chưa xếp ngày hay chưa có bài vẫn lưu được ở nháp
        var details = sessions.Select(PhaseSession.Check).ToList();

        // @BR-f05a-phase-buoi-tap-015: buổi ≤ 1 thứ — buổi có một cột Weekday, nên chỉ còn chặn cùng buổi gửi hai lần
        var ids = sessions.Where(s => s.Id is not null).Select(s => s.Id!.Value).ToList();
        if (ids.Count != ids.Distinct().Count())
            throw new DomainException("session.duplicate", "Mỗi buổi chỉ xếp vào một thứ.");

        // @BR-f05a-phase-buoi-tap-014: thứ ≤ 1 buổi
        var weekdays = details.Where(d => d.Weekday is not null).Select(d => d.Weekday!.Value).ToList();
        if (weekdays.Count != weekdays.Distinct().Count())
            throw new DomainException("session.weekday_taken", "Mỗi thứ chỉ có một buổi.");

        var current = _sessions.ToDictionary(s => s.Id);
        var next = new List<PhaseSession>(sessions.Count);
        for (var i = 0; i < sessions.Count; i++)
        {
            var session = sessions[i].Id is { } id && current.TryGetValue(id, out var existing) ? existing : PhaseSession.New();
            session.Apply(details[i], i + 1);
            next.Add(session);
        }

        // @BR-f05a-phase-buoi-tap-019: buổi không còn trong danh sách bị bỏ cùng bài trong buổi (FK cascade), thứ của nó thành ngày nghỉ
        var kept = next.Select(s => s.Id).ToHashSet();
        _sessions.RemoveAll(s => !kept.Contains(s.Id));
        _sessions.AddRange(next.Where(s => !current.ContainsKey(s.Id)));
    }

    /// <summary>
    /// @ADR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005 @BR-f05b-thuc-don-chi-tieu-006
    /// @BR-f05b-thuc-don-chi-tieu-007: thay trọn thực đơn — thứ tự danh sách là Position 1..n của bữa và của món; bữa có Id đang thuộc phase
    /// (chưa dòng nào nhận) được sửa tại chỗ, không Id / Id lạ / Id lặp là bữa mới, bữa vắng mặt bị bỏ cùng món.
    /// @BR-f05b-thuc-don-chi-tieu-008 @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: món mới chụp bản từ
    /// <paramref name="snapshotFor"/> (null = thực phẩm ẩn / không có / coach khác → từ chối); món cũ giữ bản chụp.
    /// Mọi bữa và món được kiểm trước khi phase bị đổi.
    /// </summary>
    public void ReplaceMenu(IReadOnlyList<MealDraft> meals, Func<Guid, FoodSnapshot?> snapshotFor)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        ArgumentNullException.ThrowIfNull(meals);
        ArgumentNullException.ThrowIfNull(snapshotFor);

        // @ADR-f05b-thuc-don-chi-tieu-008: làm sạch lineage trước khi kiểm/ghi
        meals = LinkToOriginal(meals);

        // @BR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004
        var details = meals.Select(Meal.Check).ToList();

        var current = _meals.ToDictionary(m => m.Id);
        var claimedMeals = new HashSet<Guid>();
        var targets = new List<Meal?>(meals.Count);
        var pending = new List<IReadOnlyList<MealItem.Pending>>(meals.Count);
        foreach (var draft in meals)
        {
            var existing = draft.Id is { } id && current.TryGetValue(id, out var meal) && claimedMeals.Add(id) ? meal : null;
            targets.Add(existing);
            IReadOnlyDictionary<Guid, MealItem> rows = existing?.Items.ToDictionary(i => i.Id) ?? new Dictionary<Guid, MealItem>();
            var claimedItems = new HashSet<Guid>();
            pending.Add((draft.Items ?? [])
                // @ADR-f05b-thuc-don-chi-tieu-003: (b) bản chụp món gốc chỉ cho dòng mới → (c) thư viện
                .Select(item => MealItem.Check(item, rows, claimedItems, snapshotFor, OriginalSnapshotFor(item)))
                .ToList());
        }

        var next = new List<Meal>(meals.Count);
        for (var i = 0; i < meals.Count; i++)
        {
            var meal = targets[i] ?? Meal.New();
            meal.Apply(details[i], i + 1, meals[i].OriginalMealId);
            meal.ReplaceItems(pending[i]);
            next.Add(meal);
        }

        var kept = next.Select(m => m.Id).ToHashSet();
        _meals.RemoveAll(m => !kept.Contains(m.Id));
        _meals.AddRange(next.Where(m => !current.ContainsKey(m.Id)));
    }

    /// <summary>
    /// @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: chốt thực đơn hiện tại làm thực đơn gốc — xoá bản gốc cũ (FK cascade),
    /// chép bữa/món (bản chụp, lượng, thứ tự, giờ ăn) và trỏ lineage của bữa/món hiện tại vào bản chép.
    /// </summary>
    public void PinOriginalMenu()
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        var meals = Meals;
        var copies = meals.Select(OriginalMeal.CopyOf).ToList();
        _originalMeals.Clear();
        _originalMeals.AddRange(copies);
        foreach (var (meal, copy) in meals.Zip(copies))
        {
            meal.LinkOriginal(copy.Id);
            foreach (var (item, original) in meal.Items.Zip(copy.Items))
                item.LinkOriginal(original.Id);
        }
    }

    /// <summary>
    /// @BR-f05b-thuc-don-chi-tieu-028…034 @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-011: thay trọn danh sách thực phẩm bổ
    /// sung — thứ tự gửi lên là Position 1..n, Id mới mỗi lần lưu. Kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên.
    /// </summary>
    public void ReplaceSupplements(IReadOnlyList<SupplementDraft> drafts)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        ArgumentNullException.ThrowIfNull(drafts);
        var next = drafts.Select((draft, index) => PhaseSupplement.Create(draft, index + 1)).ToList();
        _supplements.Clear();
        _supplements.AddRange(next);
    }

    /// <summary>
    /// @ADR-f05b-thuc-don-chi-tieu-008: lineage client gửi chỉ được nhận khi trỏ đúng bữa gốc của phase (mỗi bữa gốc một bữa) và món gốc
    /// thuộc chính bữa gốc đã ghép (mỗi món gốc một món); còn lại coi như null.
    /// </summary>
    private List<MealDraft> LinkToOriginal(IReadOnlyList<MealDraft> meals)
    {
        var originals = _originalMeals.ToDictionary(m => m.Id);
        var matched = new HashSet<Guid>();
        var linked = new List<MealDraft>(meals.Count);
        foreach (var meal in meals)
        {
            if (meal is null)
            {
                linked.Add(meal!); // Meal.Check báo lỗi bữa null
                continue;
            }
            var original = meal.OriginalMealId is { } id && originals.TryGetValue(id, out var found) && matched.Add(id) ? found : null;
            var originalItems = original?.Items.Select(i => i.Id).ToHashSet() ?? [];
            var claimed = new HashSet<Guid>();
            var items = (meal.Items ?? []).Select(item => item with
            {
                OriginalItemId = item.OriginalItemId is { } itemId && originalItems.Contains(itemId) && claimed.Add(itemId)
                    ? itemId
                    : null,
            }).ToList();
            linked.Add(meal with { OriginalMealId = original?.Id, Items = items });
        }
        return linked;
    }

    /// <summary>
    /// @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-003 nhánh (b): dòng mới mang lineage món gốc cùng thực phẩm → bản chụp lúc chốt
    /// (kể cả khi thư viện đã sửa số liệu hoặc ẩn thực phẩm). Lineage đã được <see cref="LinkToOriginal"/> làm sạch.
    /// </summary>
    private FoodSnapshot? OriginalSnapshotFor(MealItemDraft row) =>
        row is { OriginalItemId: { } id }
        && _originalMeals.SelectMany(m => m.Items).FirstOrDefault(i => i.Id == id) is { } original
        && original.FoodId == row.FoodId
            ? original.Snapshot
            : null;

    /// <summary>
    /// @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035 … @BR-f05b-thuc-don-chi-tieu-042:
    /// thay trọn chỉ tiêu; kiểm lại mọi luật (giá trị có thể dựng thẳng bằng constructor) rồi mới ghi — lỗi thì giữ cũ.
    /// </summary>
    public void SetTargets(ActivityTargets targets)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        ArgumentNullException.ThrowIfNull(targets);
        targets.Check();
        Targets = targets;
    }

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: tập con (có thể rỗng) của 5 chỉ số; cờ lạ → lỗi, giữ cũ.</summary>
    public void SetCheckInMetrics(CheckInMetric metrics)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        if ((metrics & ~global::Coaching.Domain.Plans.CheckInMetrics.All) != 0)
            throw global::Coaching.Domain.Plans.CheckInMetrics.Invalid();
        CheckInMetrics = metrics;
    }

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-002: MỌI điều kiện chặn phát hành (không dừng ở lỗi đầu) theo thứ tự no_sessions → buổi thiếu bài →
    /// buổi chưa xếp thứ. Dùng chung cho kiểm tra trước phát hành, phát hành và lưu phase Đã lên lịch.
    /// @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): ngày kết thúc dự kiến trước hôm nay KHÔNG chặn — vì vậy không nhận "hôm nay".
    /// </summary>
    public IReadOnlyList<PublishBlocker> PublishBlockers() => SessionBlockers();

    /// <summary>@ADR-f06a-phat-hanh-vong-doi-002: 3 điều kiện về buổi (PublishBlockers và PhaseBlockers.ForScheduledSave dùng chung).</summary>
    internal IReadOnlyList<PublishBlocker> SessionBlockers()
    {
        var sessions = Sessions; // theo Position
        var scheduled = sessions.Where(s => s.Weekday is not null).ToList();
        var blockers = new List<PublishBlocker>();

        // @BR-f06a-phat-hanh-vong-doi-003: ít nhất một buổi xếp vào một thứ
        if (scheduled.Count == 0)
            blockers.Add(PublishBlocker.NoScheduledSessions());

        // @BR-f06a-phat-hanh-vong-doi-004: mỗi buổi đã xếp thứ có ít nhất một bài — nêu mọi buổi thiếu
        var withoutExercises = scheduled.Where(s => s.Exercises.Count == 0).Select(s => s.Name).ToList();
        if (withoutExercises.Count > 0)
            blockers.Add(PublishBlocker.WithoutExercises(withoutExercises));

        // @BR-f06a-phat-hanh-vong-doi-005 (OQ-01): không còn buổi chưa xếp thứ
        var unscheduled = sessions.Where(s => s.Weekday is null).Select(s => s.Name).ToList();
        if (unscheduled.Count > 0)
            blockers.Add(PublishBlocker.Unscheduled(unscheduled));

        return blockers;
    }

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-001: phát hành phase Nháp. <paramref name="programHasRunning"/> = chương trình đang có phase SỐNG khác
    /// (Đang chạy hoặc Tạm dừng — @BR-f10-chuyen-phase-017 @ADR-f10-chuyen-phase-001), handler đọc sau khi khoá chương trình
    /// (ADR-f06a-phat-hanh-vong-doi-003). <paramref name="startToday"/> = lựa chọn
    /// "Phát hành ngay" của web (ADR-f06a-phat-hanh-vong-doi-013, OQ-T4).
    /// </summary>
    public PhaseTransition Publish(DateOnly today, bool programHasRunning, bool startToday, DateTimeOffset? now = null,
        Guid? actorUserId = null)
    {
        // @BR-f06a-phat-hanh-vong-doi-001 @BR-f06a-phat-hanh-vong-doi-022: chỉ từ Nháp
        if (Status != PhaseStatus.Draft)
            throw new DomainException(PhaseStateCodes.PublishNotDraft, "Chỉ phát hành được phase Nháp.");

        // @ADR-f06a-phat-hanh-vong-doi-002: phòng thủ — handler đã trả danh sách lỗi chặn trước khi gọi
        if (PublishBlockers().Count > 0)
            throw new DomainException(PhaseStateCodes.NotPublishable, "Phase chưa đủ điều kiện phát hành.");

        // @ADR-f06a-phat-hanh-vong-doi-013: "Phát hành ngay" khi ngày bắt đầu ở tương lai → bắt đầu hôm nay (tuần 1 từ hôm nay)
        var start = StartDateOnPublish(today, startToday);

        // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): bắt đầu từ hôm nay trở về trước mà chương trình còn phase Đang chạy → từ chối TRƯỚC khi
        // đổi gì (handler kiểm trước để trả 409 phase.running_exists có tên phase đang chạy — đây là phòng thủ)
        if (start <= today && programHasRunning)
            throw new DomainException(PhaseStateCodes.PublishRunningExists,
                "Chương trình đang có phase chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.");

        var from = Status;
        StartDate = start;
        // @BR-f06a-phat-hanh-vong-doi-012: tới ngày bắt đầu (chương trình không có phase chạy) → Đang chạy ngay
        // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): kể cả khi ngày kết thúc dự kiến đã qua — coach tự kết thúc
        // @BR-f06a-phat-hanh-vong-doi-014: bắt đầu sau hôm nay → Đã lên lịch (kể cả khi còn phase chạy — BR-013)
        // NFR-f06a-phat-hanh-vong-doi-004: today là ngày giờ VN do handler lấy từ IClock
        Status = start <= today ? PhaseStatus.Running : PhaseStatus.Scheduled;
        // @BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-022: chạy ngay → Bản 1 (người phát hành); Đã lên lịch → chưa có phiên bản
        if (Status == PhaseStatus.Running)
            StartVersioning(actorUserId, now ?? PhaseVersion.StartOfDay(today));
        return new PhaseTransition(from, Status, StartDate, null);
    }

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-013: ngày bắt đầu phase sẽ có nếu phát hành hôm nay — "Phát hành ngay" (<paramref name="startToday"/>)
    /// với ngày bắt đầu ở tương lai thì là hôm nay, ngược lại giữ ngày đã soạn. Không đổi gì (handler dùng để kiểm chồng ngày và BR-013
    /// trước khi gọi <see cref="Publish"/>).
    /// </summary>
    public DateOnly StartDateOnPublish(DateOnly today, bool startToday) => startToday && StartDate > today ? today : StartDate;

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-001: phase Đang chạy (đến F06b — OQ-11) và phase Kết thúc không sửa được. Task 5 gọi ở đầu mọi mutator
    /// (UpdateInfo, ReplaceSessions, ReplaceMenu, PinOriginalMenu, ReplaceSupplements, SetTargets, SetCheckInMetrics).
    /// </summary>
    public void EnsureEditable()
    {
        if (Status == PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.NotEditable, "Phase đang chạy chỉ xem được, chưa sửa được.");
        // @ADR-f10-chuyen-phase-001: phase Tạm dừng khoá như phase Đang chạy (chỉnh bằng phiên bản sau khi tiếp tục — spec §5)
        if (Status == PhaseStatus.Paused)
            throw new DomainException(PhaseStateCodes.NotEditable, "Phase đang tạm dừng chỉ xem được, chưa sửa được.");
        if (Status == PhaseStatus.Ended)
            throw new DomainException(PhaseStateCodes.NotEditable, "Phase đã kết thúc, không sửa được.");
    }

    /// <summary>
    /// @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-001: thu hồi phase Đã lên lịch về Nháp — giữ nguyên nội dung và
    /// ngày bắt đầu (OQ-09). Trạng thái khác → phase.unschedule_not_scheduled (Application map 409 qua PhaseLifecycle).
    /// </summary>
    public PhaseTransition Unschedule()
    {
        if (Status != PhaseStatus.Scheduled)
            throw new DomainException(PhaseStateCodes.UnscheduleNotScheduled, "Chỉ thu hồi được phase đã lên lịch.");
        Status = PhaseStatus.Draft;
        return new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Draft, StartDate, null);
    }

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-008 (OQ-02): khi phát hành, dòng bài có bản chụp chưa có video nhận
    /// video hiện tại của bài trong thư viện (<paramref name="libraryVideo"/>: null/rỗng = bài không còn hoặc thư viện chưa có video).
    /// Chỉ ở Nháp, trước <see cref="Publish"/>.
    /// </summary>
    public void FillMissingVideos(Func<Guid, string?> libraryVideo)
    {
        ArgumentNullException.ThrowIfNull(libraryVideo);
        if (Status != PhaseStatus.Draft)
            throw new DomainException(PhaseStateCodes.PublishNotDraft, "Chỉ phát hành được phase Nháp.");

        foreach (var row in _sessions.SelectMany(s => s.Exercises))
        {
            if (row.Snapshot.VideoUrl is null && libraryVideo(row.ExerciseId) is { Length: > 0 } url)
                row.FillVideo(url);
        }
    }

    /// <summary>
    /// @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-004: Đã lên lịch → Đang chạy khi đã
    /// tới ngày hẹn. <paramref name="newStart"/> = ngày bắt đầu thật: ngày hẹn (tự chuyển) hoặc hôm nay (kết thúc phase trước, Task 4).
    /// Bất biến liên phase (không phase nào khác đang chạy, phase sớm nhất trước — BR-016, 017) do <see cref="PhaseSchedule"/> và handler
    /// giữ dưới khoá chương trình. Kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên.
    /// </summary>
    public PhaseTransition Activate(DateOnly today, DateOnly newStart, DateTimeOffset? now = null, Guid? actorUserId = null)
    {
        if (Status != PhaseStatus.Scheduled)
            throw new DomainException("phase.activate_not_scheduled", "Chỉ phase đã lên lịch mới chuyển sang đang chạy.");
        if (StartDate > today)
            throw new DomainException("phase.activate_not_due", "Phase chưa tới ngày bắt đầu.");
        // @ADR-f06a-phat-hanh-vong-doi-004 @BR-f06a-phat-hanh-vong-doi-025: ngày bắt đầu thật chỉ là hôm nay hoặc ngày đã hẹn
        if (newStart != today && newStart != StartDate)
            throw new DomainException(PhaseStateCodes.NextStartInvalid,
                "Ngày bắt đầu phase kế tiếp chỉ có thể là hôm nay hoặc ngày đã hẹn.");

        StartDate = newStart;
        Status = PhaseStatus.Running;
        // @BR-f06b-phien-ban-giao-an-021: Bản 1 hiệu lực từ ngày bắt đầu thật; tự chạy → actor null (Hệ thống), kết thúc phase trước → coach
        StartVersioning(actorUserId, now ?? PhaseVersion.StartOfDay(today));
        return new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Running, StartDate, null);
    }

    /// <summary>
    /// @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-022 @ADR-f06a-phat-hanh-vong-doi-001
    /// @BR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007 @ADR-f10-chuyen-phase-004: coach kết thúc phase Đang chạy hoặc Tạm dừng
    /// kèm kết luận (bắt buộc) và lý do / mục tiêu phase tiếp theo (tuỳ chọn). <paramref name="today"/> = IClock.Today (giờ VN) = ngày kết thúc thực tế.
    /// Phase Tạm dừng: khoảng dừng đóng ở ngày kết thúc. Kiểm hết rồi mới ghi — bị từ chối thì không lưu kết luận (@BR-f10-chuyen-phase-003). Kết thúc
    /// là trạng thái cuối (BR-f06a-022); phase kế tiếp do handler chọn (ADR-f06a-phat-hanh-vong-doi-010).
    /// </summary>
    public PhaseTransition End(DateOnly today, string? conclusion, string? nextPhaseNote = null, Guid? actorUserId = null,
        DateTimeOffset? now = null)
    {
        if (!Status.IsLive())
            throw new DomainException(PhaseStateCodes.EndNotRunning, "Chỉ kết thúc được phase đang chạy hoặc tạm dừng.");
        var text = ConclusionText(conclusion);
        var note = NextPhaseNoteText(nextPhaseNote);

        var from = Status;
        // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-024: bản chờ đã tới hạn mà chưa áp dụng → áp dụng trước khi kết thúc (chỉ Đang chạy)
        ApplyDueVersion(today);
        // @BR-f10-chuyen-phase-001: kết thúc phase Tạm dừng → đóng khoảng dừng ở ngày kết thúc
        _pauses.SingleOrDefault(p => p.IsOpen)?.Close(today);
        Status = PhaseStatus.Ended;
        EndedOn = today;
        // @BR-f06b-phien-ban-giao-an-016: bản chờ còn lại không bao giờ được áp dụng
        foreach (var pending in _versions.Where(v => v.Status == PhaseVersionStatus.Pending))
            pending.MarkNotApplied();
        // @ADR-f10-chuyen-phase-004: kết luận lưu cùng lần kết thúc (một SaveChanges)
        Conclusion = text;
        NextPhaseNote = note;
        ConclusionUpdatedAt = now ?? PhaseVersion.StartOfDay(today);
        ConclusionUpdatedByUserId = actorUserId;
        return new PhaseTransition(from, PhaseStatus.Ended, StartDate, today);
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-006: sửa / bổ sung kết luận phase Đã kết thúc (kể cả phase kết thúc trước F10) — nội dung không trống, ghi người sửa và thời
    /// điểm. Không ghi lịch sử (ADR-f10-chuyen-phase-005).
    /// </summary>
    public void ReviseConclusion(string? conclusion, Guid actorUserId, DateTimeOffset at)
    {
        if (Status != PhaseStatus.Ended)
            throw new DomainException(PhaseStateCodes.ConclusionNotEnded, "Chỉ sửa được kết luận của phase đã kết thúc.");
        Conclusion = ConclusionText(conclusion);
        ConclusionUpdatedAt = at;
        ConclusionUpdatedByUserId = actorUserId;
    }

    /// <summary>@BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-006: kết luận sau trim — trống (kể cả chỉ khoảng trắng) hoặc quá 2000 ký tự → lỗi.</summary>
    public static string ConclusionText(string? conclusion)
    {
        var text = conclusion?.Trim();
        if (string.IsNullOrEmpty(text))
            throw new DomainException(PhaseStateCodes.ConclusionRequired, "Nhập kết luận phase.");
        if (text.Length > ConclusionMaxLength)
            throw new DomainException(PhaseStateCodes.ConclusionTooLong, $"Kết luận phase tối đa {ConclusionMaxLength} ký tự.");
        return text;
    }

    /// <summary>@BR-f10-chuyen-phase-007: lý do và mục tiêu phase tiếp theo tuỳ chọn — trống → null; quá 2000 ký tự → lỗi.</summary>
    public static string? NextPhaseNoteText(string? note)
    {
        var text = note?.Trim();
        if (string.IsNullOrEmpty(text))
            return null;
        if (text.Length > ConclusionMaxLength)
            throw new DomainException(PhaseStateCodes.NextNoteTooLong, $"Lý do và mục tiêu phase tiếp theo tối đa {ConclusionMaxLength} ký tự.");
        return text;
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015 @ADR-f10-chuyen-phase-002: tạm dừng phase Đang chạy từ <paramref name="today"/> (IClock.Today,
    /// giờ VN) — mở một khoảng dừng. Không đổi trạng thái coaching của học viên (@BR-f10-chuyen-phase-026). Kiểm rồi mới ghi.
    /// </summary>
    public PhaseTransition Pause(DateOnly today)
    {
        if (Status != PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.PauseNotRunning, "Chỉ tạm dừng được phase đang chạy.");
        _pauses.Add(PhasePause.Start(Id, today));
        Status = PhaseStatus.Paused;
        return new PhaseTransition(PhaseStatus.Running, PhaseStatus.Paused, StartDate, null);
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-021: lịch nếu tiếp tục hôm nay — ngày kết thúc dự kiến mới và các buổi còn
    /// lại (từ hôm nay tới ngày kết thúc mới, theo nội dung đang áp dụng). Không đổi gì: dùng để coach xác nhận và để tính đề xuất lùi.
    /// </summary>
    public ResumePlan PlanResume(DateOnly today)
    {
        var since = EnsurePausedSince();
        var timeline = TimelineOn(today);
        var sessions = new List<ResumeSession>();
        for (var day = today; day <= timeline.EndDate; day = day.AddDays(1))
        {
            if (timeline.ScheduleDateOf(day) is { } scheduleDate
                && _sessions.SingleOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(scheduleDate)) is { } session)
                sessions.Add(new ResumeSession(day, session.Name));
        }
        return new ResumePlan(today, today.DayNumber - since.DayNumber, timeline.EndDate, sessions);
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-022 @ADR-f10-chuyen-phase-008: tiếp tục phase Tạm dừng từ
    /// <paramref name="today"/> — đóng khoảng dừng (số ngày dừng = hôm nay − ngày tạm dừng), ngày kết thúc dự kiến và mốc tuần còn lại lùi theo; bản chờ
    /// có ngày hiệu lực từ ngày tạm dừng trở đi lùi đúng số ngày đã dừng. Xác nhận lịch (BR-019) và đề xuất lùi (BR-024) do handler kiểm trước.
    /// </summary>
    public PhaseResume Resume(DateOnly today)
    {
        EnsurePausedSince();
        var previousEnd = EndDate;
        var open = _pauses.Single(p => p.IsOpen);
        var days = open.Close(today);
        foreach (var pending in _versions.Where(v => v.Status == PhaseVersionStatus.Pending && v.EffectiveDate >= open.PausedOn))
            pending.ShiftEffectiveDate(days);
        Status = PhaseStatus.Running;
        return new PhaseResume(new PhaseTransition(PhaseStatus.Paused, PhaseStatus.Running, StartDate, null), days, previousEnd, EndDate);
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-013 @ADR-f10-chuyen-phase-003: lùi ngày bắt đầu của phase Đã lên lịch theo đề xuất coach đã xác nhận — số tuần giữ nguyên;
    /// chỉ lùi về sau. Trả ngày bắt đầu cũ (cho dòng lịch sử phase.shifted).
    /// </summary>
    public DateOnly ShiftStart(DateOnly newStart)
    {
        if (Status != PhaseStatus.Scheduled || newStart <= StartDate)
            throw new DomainException(PhaseStateCodes.ShiftNotScheduled, "Chỉ lùi được ngày bắt đầu của phase đã lên lịch về sau.");
        var previous = StartDate;
        StartDate = newStart;
        return previous;
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-009 @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-011: ngày kết thúc dự kiến nếu gia hạn
    /// <paramref name="weeks"/> tuần hôm nay — kiểm mọi điều kiện, không đổi gì (xem trước và tính đề xuất lùi trước khi gia hạn).
    /// </summary>
    public DateOnly ExtendedEnd(int weeks, DateOnly today)
    {
        if (Status != PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.ExtendNotRunning, "Chỉ gia hạn được phase đang chạy.");
        if (weeks is < MinWeeks or > MaxWeeks)
            throw new DomainException(PhaseStateCodes.ExtendWeeksInvalid, $"Số tuần gia hạn phải từ {MinWeeks} đến {MaxWeeks}.");
        if (Weeks + weeks > MaxWeeks)
            throw new DomainException(PhaseStateCodes.ExtendOverMax,
                $"Phase tối đa {MaxWeeks} tuần. Phase đang có {Weeks} tuần nên chỉ gia hạn thêm được tối đa {MaxWeeks - Weeks} tuần.");
        // @BR-f10-chuyen-phase-010 @ADR-f10-chuyen-phase-002: lùi đúng N × 7 ngày so với ngày kết thúc dự kiến hiện tại (đã gồm ngày dừng)
        var newEnd = PhaseTimeline.Of(StartDate, Weeks + weeks, PausePeriods).EndDate;
        if (newEnd < today)
            throw new DomainException(PhaseStateCodes.ExtendEndPast,
                $"Ngày kết thúc mới {newEnd.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} trước hôm nay. Gia hạn thêm tuần hoặc kết thúc phase.");
        return newEnd;
    }

    /// <summary>@BR-f10-chuyen-phase-008 … 011: gia hạn phase Đang chạy thêm <paramref name="weeks"/> tuần. Đề xuất lùi phase sau (BR-012) do handler kiểm trước.</summary>
    public PhaseExtension Extend(int weeks, DateOnly today)
    {
        var newEnd = ExtendedEnd(weeks, today);
        var previousEnd = EndDate;
        Weeks += weeks;
        return new PhaseExtension(weeks, previousEnd, newEnd);
    }

    // @BR-f10-chuyen-phase-018: chỉ phase Tạm dừng tiếp tục được
    private DateOnly EnsurePausedSince() =>
        Status == PhaseStatus.Paused && PausedSince is { } since
            ? since
            : throw new DomainException(PhaseStateCodes.ResumeNotPaused, "Chỉ tiếp tục được phase đang tạm dừng.");

    /// <summary>@ADR-f06b-phien-ban-giao-an-001: bản chụp nội dung hiện tại (trừ ngày bắt đầu, số tuần — @BR-f06b-phien-ban-giao-an-003).</summary>
    public PhaseContent CaptureContent() => new(
        Name, Goal, ScheduleNote, SessionsPerWeek,
        Sessions.Select(s => new SessionContent(s.Id, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday,
            s.Exercises.Select(e => new SessionExerciseContent(e.Id, e.ExerciseId, e.Snapshot, e.Dose, e.Note)).ToList())).ToList(),
        Meals.Select(m => new MealContent(m.Id, m.Name, m.Time?.Start, m.Time?.End, m.OriginalMealId,
            m.Items.Select(i => new MealItemContent(i.Id, i.FoodId, i.Snapshot, i.Quantity.Value, i.OriginalItemId)).ToList())).ToList(),
        OriginalMeals.Select(m => new OriginalMealContent(m.Id, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new OriginalMealItemContent(i.Id, i.FoodId, i.Snapshot, i.Quantity.Value)).ToList())).ToList(),
        Supplements.Select(s => new SupplementContent(s.Name, s.Dose, s.Group, s.Timing)).ToList(),
        Targets,
        CheckInMetrics);

    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-002: bảng nội dung := <paramref name="content"/> (áp dụng một phiên bản / dựng bản làm việc). Ghi thẳng collection,
    /// không qua EnsureEditable. Thực thể con cùng Id được dùng lại (EF cập nhật tại chỗ); Id bản chụp đang là dòng của cha khác nhận Id mới (EF không
    /// theo dõi được hai thực thể cùng khoá); buổi / dòng vắng mặt bị bỏ (FK cascade). Lineage bữa / món trỏ Id bữa / món gốc thật sau khi áp.
    /// </summary>
    internal void ApplyContent(PhaseContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Name = content.Name;
        Goal = content.Goal;
        ScheduleNote = content.ScheduleNote;
        SessionsPerWeek = content.SessionsPerWeek;

        var sessions = _sessions.ToDictionary(s => s.Id);
        var rowIds = _sessions.SelectMany(s => s.Exercises).Select(e => e.Id).ToHashSet();
        var nextSessions = new List<PhaseSession>(content.Sessions.Count);
        for (var i = 0; i < content.Sessions.Count; i++)
        {
            var source = content.Sessions[i];
            var session = sessions.GetValueOrDefault(source.Id) ?? PhaseSession.WithId(source.Id);
            var own = session.Exercises.ToDictionary(e => e.Id);
            var rows = source.Exercises
                .Select((row, j) => SessionExercise.Restore(own.GetValueOrDefault(row.Id), FreeId(row.Id, own.ContainsKey(row.Id), rowIds), row, j + 1))
                .ToList();
            session.Restore(source, i + 1, rows);
            nextSessions.Add(session);
        }
        _sessions.Clear();
        _sessions.AddRange(nextSessions);

        // thực đơn gốc trước — bảng ánh xạ Id gốc trong bản chụp → Id gốc thật cho lineage của thực đơn
        var originals = _originalMeals.ToDictionary(m => m.Id);
        var originalItemIds = _originalMeals.SelectMany(m => m.Items).Select(i => i.Id).ToHashSet();
        var mealLineage = new Dictionary<Guid, Guid>();
        var itemLineage = new Dictionary<Guid, Guid>();
        var nextOriginals = new List<OriginalMeal>(content.OriginalMeals.Count);
        for (var i = 0; i < content.OriginalMeals.Count; i++)
        {
            var source = content.OriginalMeals[i];
            var meal = originals.GetValueOrDefault(source.Id) ?? OriginalMeal.WithId(source.Id);
            mealLineage[source.Id] = meal.Id;
            var own = meal.Items.ToDictionary(x => x.Id);
            var items = new List<OriginalMealItem>(source.Items.Count);
            for (var j = 0; j < source.Items.Count; j++)
            {
                var item = source.Items[j];
                var restored = OriginalMealItem.Restore(own.GetValueOrDefault(item.Id),
                    FreeId(item.Id, own.ContainsKey(item.Id), originalItemIds), item, j + 1);
                itemLineage[item.Id] = restored.Id;
                items.Add(restored);
            }
            meal.Restore(source, i + 1, items);
            nextOriginals.Add(meal);
        }
        _originalMeals.Clear();
        _originalMeals.AddRange(nextOriginals);

        var meals = _meals.ToDictionary(m => m.Id);
        var itemIds = _meals.SelectMany(m => m.Items).Select(x => x.Id).ToHashSet();
        var nextMeals = new List<Meal>(content.Meals.Count);
        for (var i = 0; i < content.Meals.Count; i++)
        {
            var source = content.Meals[i];
            var meal = meals.GetValueOrDefault(source.Id) ?? Meal.WithId(source.Id);
            var own = meal.Items.ToDictionary(x => x.Id);
            var items = source.Items
                .Select((item, j) => MealItem.Restore(own.GetValueOrDefault(item.Id), FreeId(item.Id, own.ContainsKey(item.Id), itemIds), item,
                    j + 1, Lineage(item.OriginalItemId, itemLineage)))
                .ToList();
            meal.Restore(source, i + 1, Lineage(source.OriginalMealId, mealLineage), items);
            nextMeals.Add(meal);
        }
        _meals.Clear();
        _meals.AddRange(nextMeals);

        _supplements.Clear();
        _supplements.AddRange(content.Supplements.Select((s, i) => PhaseSupplement.Restore(s, i + 1)));
        Targets = content.Targets;
        CheckInMetrics = content.CheckInMetrics;
    }

    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-005: bản làm việc tạm (Nháp, không thuộc DbContext, không phiên bản) cùng Id, chương trình, học viên, ngày bắt đầu,
    /// số tuần, version với phase này; nội dung = <paramref name="content"/> (mặc định nội dung hiện tại), giữ Id dòng của bản chụp. Lệnh lưu áp lên bản
    /// này rồi chụp lại thành nội dung phiên bản — phase thật không đổi.
    /// </summary>
    public Phase CreateWorkingCopy(PhaseContent? content = null)
    {
        var copy = new Phase(Id)
        {
            ProgramId = ProgramId,
            CoachId = CoachId,
            StudentId = StudentId,
            StartDate = StartDate,
            Weeks = Weeks,
            Status = PhaseStatus.Draft,
            Version = Version,
            Name = Name,
        };
        copy._pauses.AddRange(_pauses.Select(p => p.CopyFor(Id))); // @ADR-f10-chuyen-phase-002: bản làm việc cùng lịch (ngày dừng) với phase thật
        copy.ApplyContent(content ?? CaptureContent());
        return copy;
    }

    /// <summary>
    /// @BR-f06b-phien-ban-giao-an-017 NFR-f06b-phien-ban-giao-an-001: NGUỒN DUY NHẤT của "phiên bản áp dụng cho ngày <paramref name="day"/>" — bản còn hiệu
    /// lực (Applied, và Pending khi phase chưa kết thúc) có ngày hiệu lực muộn nhất không sau ngày đó; ngày trước ngày bắt đầu / phase chưa có phiên bản
    /// → null. Phase đã Kết thúc chỉ xét bản Applied (bản chờ không bao giờ áp dụng — BR-016, BR-024).
    /// </summary>
    public PhaseVersion? VersionOn(DateOnly day)
    {
        if (day < StartDate)
            return null;
        return _versions
            .Where(v => v.Status == PhaseVersionStatus.Applied || (Status != PhaseStatus.Ended && v.Status == PhaseVersionStatus.Pending))
            .Where(v => v.EffectiveDate <= day)
            .MaxBy(v => v.EffectiveDate);
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-005 @ADR-f11-hom-nay-lich-dinh-duong-001: nội dung (buổi, chỉ tiêu, thực đơn, thực phẩm bổ sung) của ngày
    /// <paramref name="day"/> — bản chụp của phiên bản áp dụng ngày đó (<see cref="VersionOn"/>, nguồn duy nhất), không có thì nội dung hiện tại. Bản đã huỷ
    /// / không áp dụng không bao giờ được dùng (VersionOn đã loại).
    /// </summary>
    public PhaseContent ContentOn(DateOnly day) => VersionOn(day)?.Content ?? CaptureContent();

    /// <summary>@BR-f06b-phien-ban-giao-an-025: nội dung bản mới nhất chưa bị huỷ (kể cả chờ / chưa áp dụng); chưa có phiên bản → nội dung hiện tại.</summary>
    public PhaseContent LatestContent() =>
        _versions.Where(v => v.Status != PhaseVersionStatus.Cancelled).MaxBy(v => v.Number)?.Content ?? CaptureContent();

    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-004: tạo phiên bản của phase Đang chạy từ bản chụp <paramref name="content"/> (dựng trên bản làm việc —
    /// ADR-f06b-phien-ban-giao-an-005). Ngoại lệ có chủ đích: bản chờ đã tới hạn (theo thời gian) được áp dụng TRƯỚC khi kiểm — việc đó không phụ thuộc lệnh, và lệnh bị từ chối thì
    /// transaction của lệnh gọi (đã gồm bước áp dụng) tự hoàn tác. Sau bước đó kiểm hết rồi mới ghi — lỗi thì không thêm gì (kể cả Bản 1 của phase chưa
    /// có phiên bản: chỉ được thêm vào sau khi mọi kiểm tra qua). Hiệu lực hôm nay → áp dụng ngay (bảng nội dung = bản này).
    /// </summary>
    public PhaseVersion CreateVersion(PhaseContent content, DateOnly effectiveDate, string? reason, DateOnly today, Guid actorUserId,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        // @BR-f06b-phien-ban-giao-an-004 @BR-f06b-phien-ban-giao-an-001
        EnsureRunningForVersion();
        // @ADR-f06b-phien-ban-giao-an-003: bản chờ đã tới hạn mà chưa áp dụng → áp dụng trước (lệnh đã làm qua PhaseVersionGate — phòng thủ)
        ApplyDueVersion(today);
        // @BR-f06b-phien-ban-giao-an-006
        var text = VersionReason(reason);
        // @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010
        CheckEffectiveDate(effectiveDate, today);
        // OQ-T3: phase chạy từ trước v0.10.0 chưa có Bản 1 → dựng Bản 1 (nội dung hiện tại, hiệu lực ngày bắt đầu, Hệ thống) NHƯNG chưa thêm vào phase;
        // các kiểm tra dưới đây xét nó như đã có, và nó chỉ được thêm khi mọi kiểm tra đã qua
        var first = _versions.Count == 0 ? NewFirstVersion(null, now) : null;
        IReadOnlyList<PhaseVersion> source = first is null ? _versions : [first];
        // @BR-f06b-phien-ban-giao-an-011
        CheckDateFree(effectiveDate, except: null, source);
        // @BR-f06b-phien-ban-giao-an-012: bản chờ = Pending có ngày hiệu lực sau hôm nay
        if (_versions.FirstOrDefault(v => v.Status == PhaseVersionStatus.Pending && v.EffectiveDate > today) is { } pending)
            throw new DomainException(PhaseStateCodes.VersionPendingExists,
                $"Bản {pending.Number} đang chờ hiệu lực. Sửa hoặc huỷ bản đó trước.");
        // @BR-f06b-phien-ban-giao-an-026 @BR-f06b-phien-ban-giao-an-019
        var changes = ChangesFrom(PreviousOf(effectiveDate, except: null, source), content);

        // ---- từ đây chỉ ghi, không còn kiểm tra nào có thể ném ----
        if (first is not null)
            _versions.Add(first);
        // @BR-f06b-phien-ban-giao-an-007: người tạo + thời điểm do lệnh truyền (coach đang đăng nhập, đồng hồ hệ thống)
        var version = PhaseVersion.Create(Id, _versions.Max(v => v.Number) + 1, effectiveDate, text, changes, content,
            PhaseVersionStatus.Pending, actorUserId, now);
        _versions.Add(version);
        // @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-017: hiệu lực hôm nay → áp dụng từ 00:00 hôm nay
        if (effectiveDate == today)
            Apply(version);
        return version;
    }

    /// <summary>
    /// @BR-f06b-phien-ban-giao-an-013 @BR-f06b-phien-ban-giao-an-015: sửa bản chờ (ngày hiệu lực sau hôm nay) — kiểm như tạo (lý do, ngày, trùng ngày,
    /// khác bản liền trước); đổi ngày về hôm nay → áp dụng ngay. Bản khác không đổi (@BR-f06b-phien-ban-giao-an-018). Như <see cref="CreateVersion"/>:
    /// bản chờ đã tới hạn (theo thời gian) được áp dụng trước khi kiểm, rồi mới kiểm hết và ghi.
    /// </summary>
    public PhaseVersion UpdatePendingVersion(Guid versionId, PhaseContent content, DateOnly effectiveDate, string? reason, DateOnly today,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        EnsureRunningForVersion();
        ApplyDueVersion(today);
        var version = EditablePending(versionId, today);
        var text = VersionReason(reason);
        CheckEffectiveDate(effectiveDate, today);
        CheckDateFree(effectiveDate, except: version.Id);
        // @BR-f06b-phien-ban-giao-an-026
        var changes = ChangesFrom(PreviousOf(effectiveDate, except: version.Id), content);
        version.Revise(content, changes, effectiveDate, text, now);
        if (effectiveDate == today)
            Apply(version);
        return version;
    }

    /// <summary>
    /// @BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-015: huỷ bản chờ (ngày hiệu lực sau hôm nay). Như <see cref="CreateVersion"/>: bản chờ đã
    /// tới hạn (theo thời gian) được áp dụng trước khi kiểm.
    /// </summary>
    public PhaseVersion CancelPendingVersion(Guid versionId, DateOnly today, DateTimeOffset now)
    {
        EnsureRunningForVersion();
        ApplyDueVersion(today);
        var version = EditablePending(versionId, today);
        version.Cancel(now);
        return version;
    }

    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-017: bản chờ có ngày hiệu lực ≤ hôm nay → Applied + bảng nội dung = bản đó (từ 00:00
    /// giờ VN ngày hiệu lực). Chỉ phase Đang chạy; gọi lại không đổi gì (idempotent). null = không có bản tới hạn.
    /// </summary>
    public PhaseVersion? ApplyDueVersion(DateOnly today)
    {
        if (Status != PhaseStatus.Running)
            return null;
        var due = _versions.Where(v => v.Status == PhaseVersionStatus.Pending && v.EffectiveDate <= today).MaxBy(v => v.EffectiveDate);
        if (due is null)
            return null;
        Apply(due);
        return due;
    }

    /// <summary>@ADR-f06b-phien-ban-giao-an-003: có bản chờ tới hạn chưa áp dụng (đọc → tính lại).</summary>
    public bool HasDueVersion(DateOnly today) =>
        Status == PhaseStatus.Running && _versions.Any(v => v.Status == PhaseVersionStatus.Pending && v.EffectiveDate <= today);

    // @BR-f06b-phien-ban-giao-an-015: chỉ bản Pending có ngày hiệu lực SAU hôm nay sửa / huỷ được
    private PhaseVersion EditablePending(Guid versionId, DateOnly today)
    {
        var version = _versions.FirstOrDefault(v => v.Id == versionId)
            ?? throw new DomainException(PhaseStateCodes.VersionNotFound, "Không tìm thấy phiên bản.");
        if (version.Status != PhaseVersionStatus.Pending || version.EffectiveDate <= today)
            throw new DomainException(PhaseStateCodes.VersionLocked,
                "Phiên bản đã có hiệu lực hoặc không còn chờ nên không sửa, không huỷ được. Muốn đổi, tạo phiên bản mới.");
        return version;
    }

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: áp dụng = Applied + bảng nội dung chép bản chụp.</summary>
    private void Apply(PhaseVersion version)
    {
        version.MarkApplied();
        ApplyContent(version.Content);
    }

    // @BR-f06b-phien-ban-giao-an-004: chỉ phase Đang chạy có phiên bản mới / sửa / huỷ (Application map 409)
    private void EnsureRunningForVersion()
    {
        if (Status != PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.VersionNotRunning, "Chỉ phase đang chạy mới chỉnh được bằng phiên bản.");
    }

    // @BR-f06b-phien-ban-giao-an-006: bắt buộc, trim, tối đa 500 ký tự (tech-design Meta)
    private static string VersionReason(string? reason)
    {
        var text = reason?.Trim();
        if (string.IsNullOrEmpty(text))
            throw new DomainException(PhaseStateCodes.VersionReasonRequired, "Nhập lý do của phiên bản.");
        if (text.Length > PhaseVersion.ReasonMaxLength)
            throw new DomainException(PhaseStateCodes.VersionReasonTooLong, $"Lý do tối đa {PhaseVersion.ReasonMaxLength} ký tự.");
        return text;
    }

    // @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010 NFR-f06b-phien-ban-giao-an-001: today = ngày giờ VN
    /// <summary>
    /// BUG-04 @BR-f06b-phien-ban-giao-an-004 @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010:
    /// phase nhận được phiên bản hiệu lực từ <paramref name="effectiveDate"/> không (đang chạy + ngày hiệu lực hợp lệ; chưa xét trùng ngày).
    /// </summary>
    public bool AcceptsVersionFrom(DateOnly effectiveDate, DateOnly today) =>
        Status == PhaseStatus.Running && effectiveDate >= today && (today > EndDate ? effectiveDate == today : effectiveDate <= EndDate);

    private void CheckEffectiveDate(DateOnly effectiveDate, DateOnly today)
    {
        if (effectiveDate < today)
            throw new DomainException(PhaseStateCodes.VersionEffectivePast, "Ngày hiệu lực không được trước hôm nay.");
        if (today > EndDate)
        {
            if (effectiveDate != today)
                throw new DomainException(PhaseStateCodes.VersionEffectiveOverdueTodayOnly,
                    "Phase đã qua ngày kết thúc dự kiến nên phiên bản chỉ có hiệu lực từ hôm nay.");
        }
        else if (effectiveDate > EndDate)
            throw new DomainException(PhaseStateCodes.VersionEffectiveAfterEnd,
                $"Ngày hiệu lực không được sau ngày kết thúc dự kiến {EndDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.");
    }

    // @BR-f06b-phien-ban-giao-an-011: phiên bản còn hiệu lực (chờ / đã áp dụng) khác cùng ngày → từ chối
    private void CheckDateFree(DateOnly effectiveDate, Guid? except, IEnumerable<PhaseVersion>? source = null)
    {
        if ((source ?? _versions).Any(v => v.Id != except && v.EffectiveDate == effectiveDate
                && v.Status is PhaseVersionStatus.Pending or PhaseVersionStatus.Applied))
            throw new DomainException(PhaseStateCodes.VersionDateTaken,
                $"Đã có phiên bản hiệu lực ngày {effectiveDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.");
    }

    // @BR-f06b-phien-ban-giao-an-026: "liền trước" = bản còn hiệu lực có ngày muộn nhất trước ngày hiệu lực (luôn có: Bản 1 từ ngày bắt đầu)
    private PhaseVersion PreviousOf(DateOnly effectiveDate, Guid? except, IEnumerable<PhaseVersion>? source = null) =>
        (source ?? _versions)
            .Where(v => v.Id != except && v.EffectiveDate < effectiveDate
                && v.Status is PhaseVersionStatus.Pending or PhaseVersionStatus.Applied)
            .MaxBy(v => v.EffectiveDate)
        ?? throw new InvalidOperationException("Phase đang chạy phải có phiên bản trước ngày hiệu lực.");

    // @BR-f06b-phien-ban-giao-an-026 @ADR-f06b-phien-ban-giao-an-006: y hệt bản liền trước → từ chối; khác → tóm tắt tính sẵn
    private static IReadOnlyList<string> ChangesFrom(PhaseVersion previous, PhaseContent content)
    {
        if (previous.Content.SameAs(content))
            throw new DomainException(PhaseStateCodes.VersionNoChange, "Phiên bản không có thay đổi nào so với phiên bản trước.");
        return PhaseContentDiff.Describe(previous.Content, content);
    }

    /// <summary>@BR-f06b-phien-ban-giao-an-021: Bản 1 = nội dung lúc chuyển sang Đang chạy, hiệu lực ngày bắt đầu, lý do "Phát hành ban đầu".</summary>
    private void StartVersioning(Guid? actorUserId, DateTimeOffset now)
    {
        if (_versions.Count > 0)
            return;
        _versions.Add(NewFirstVersion(actorUserId, now));
    }

    private PhaseVersion NewFirstVersion(Guid? actorUserId, DateTimeOffset now) =>
        PhaseVersion.Create(Id, 1, StartDate, PhaseVersion.InitialReason, [PhaseVersion.InitialReason], CaptureContent(),
            PhaseVersionStatus.Applied, actorUserId, now);

    private static Guid FreeId(Guid id, bool ownRow, ISet<Guid> taken) => ownRow || !taken.Contains(id) ? id : Guid.CreateVersion7();

    private static Guid? Lineage(Guid? id, IReadOnlyDictionary<Guid, Guid> map) =>
        id is { } key && map.TryGetValue(key, out var mapped) ? mapped : (Guid?)null;

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-013 @BR-f10-chuyen-phase-021: buổi của một ngày là buổi xếp vào thứ của ngày "theo lịch gốc"; ngày dừng (khoảng đang mở
    /// tính tới hết ngày được hỏi) và ngày ngoài phase → null.
    /// </summary>
    public PhaseSession? SessionOn(DateOnly date)
    {
        var timeline = TimelineOn(date.AddDays(1));
        if (date > timeline.EndDate || timeline.ScheduleDateOf(date) is not { } scheduleDate)
            return null;
        return _sessions.SingleOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(scheduleDate));
    }

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-008: khoảng ngày của phase này (StartDate…EndDate) chung ít nhất một ngày với khoảng kia.
    /// Phase nào cần so (Đã lên lịch / Đang chạy cùng chương trình — BR-f05a-phase-buoi-tap-009) do handler chọn.
    /// </summary>
    public bool OverlapsWith(DateOnly otherStart, DateOnly otherEnd) => StartDate <= otherEnd && otherStart <= EndDate;
}
