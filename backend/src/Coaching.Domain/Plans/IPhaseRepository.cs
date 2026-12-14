namespace Coaching.Domain.Plans;

public interface IPhaseRepository
{
    /// <summary>Phase (kèm buổi tập) của coach; phase của coach khác coi như không tồn tại.</summary>
    Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default);

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-029: như <see cref="GetAsync"/>, lấy <paramref name="expectedVersion"/> (version lúc mở) làm giá trị
    /// gốc để lần lưu bị từ chối nếu phase vừa được lưu ở nơi khác.
    /// </summary>
    Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-026: Version (rowversion) đang lưu của phase, chỉ đọc một cột; null = phase
    /// không còn hoặc thuộc coach khác. Nhân bản so với Version của nguồn vừa nạp để chắc nội dung chép là bản đã lưu gần nhất.
    /// </summary>
    Task<byte[]?> GetVersionAsync(Guid id, Guid coachId, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-003: ProgramId của phase (một cột, không theo dõi) để khoá chương trình TRƯỚC khi nạp phase; null = phase không còn
    /// hoặc thuộc coach khác.
    /// </summary>
    Task<Guid?> GetProgramIdAsync(Guid id, Guid coachId, CancellationToken ct = default);

    /// <summary>Mọi phase của học viên, theo ngày bắt đầu rồi tên.</summary>
    Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f13-tien-do-hoc-vien-004 @ADR-f13-tien-do-hoc-vien-007: meta mọi phiên bản của các phase (không Content, lý do, người tạo) — không kiểm quyền,
    /// handler truyền đúng phase của học viên.
    /// </summary>
    Task<IReadOnlyList<PhaseVersionInfo>> ListVersionInfosAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default);

    /// <summary>
    /// NFR-f13-tien-do-hoc-vien-004: các phase của coach kèm đúng phần cần để tính tiến độ (buổi — không có bài, phiên bản, khoảng dừng), chỉ đọc, nạp gộp
    /// một lần cho mọi phase (số lệnh SQL không theo số phase). Không có thực đơn / bài của buổi — chỉ dùng cho tính tiến độ, không sửa, không dựng DTO giáo án.
    /// </summary>
    Task<IReadOnlyList<Phase>> ListForProgressAsync(IReadOnlyCollection<Guid> ids, Guid coachId, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-004 @BR-f05c-nhan-ban-phase-001: mọi phase của coach (mọi học viên, mọi trạng thái), chỉ dòng
    /// Phases — không nạp buổi/thực đơn (chỉ đọc).
    /// </summary>
    Task<IReadOnlyList<Phase>> ListByCoachAsync(Guid coachId, CancellationToken ct = default);

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009: phase Đã lên lịch / Đang chạy của chương trình, trừ
    /// <paramref name="exceptPhaseId"/> (chỉ đọc). Phase Nháp không bao giờ có trong danh sách.
    /// </summary>
    Task<IReadOnlyList<Phase>> ListPublishedInProgramAsync(Guid programId, Guid exceptPhaseId, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: khoá dòng Programs (UPDLOCK, HOLDLOCK) tới hết transaction hiện tại —
    /// tuần tự hoá mọi thao tác vòng đời của một chương trình. Không có transaction → InvalidOperationException.
    /// </summary>
    Task LockProgramAsync(Guid programId, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-003: mọi phase của chương trình (mọi trạng thái), chỉ dòng Phases (không nạp buổi/thực đơn), được theo
    /// dõi để đổi trạng thái; theo ngày bắt đầu rồi Id. Gọi SAU <see cref="LockProgramAsync"/>.
    /// </summary>
    Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default);

    /// <summary>@BR-f05a-phase-buoi-tap-033: có dòng bài nào (phase bất kỳ trạng thái, kể cả Nháp) trỏ tới bài thư viện này.</summary>
    Task<bool> UsesExerciseAsync(Guid exerciseId, CancellationToken ct = default);

    /// <summary>
    /// @BR-f05b-thuc-don-chi-tieu-049 @ADR-f05b-thuc-don-chi-tieu-012: có món trong thực đơn HOẶC thực đơn gốc của phase bất kỳ
    /// (kể cả Nháp) trỏ tới thực phẩm. Thực phẩm chỉ thuộc một coach nên không cần lọc thêm theo coach.
    /// </summary>
    Task<bool> UsesFoodAsync(Guid foodId, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-005: chương trình có phase Đã lên lịch với ngày bắt đầu &lt;= <paramref name="today"/> (theo
    /// IX_Phases_Status_StartDate). KHÔNG lọc coach — chỉ worker tự chuyển (Hệ thống) được gọi, không lộ ra endpoint.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListProgramsWithDueScheduledAsync(DateOnly today, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-003: chương trình có phase Đang chạy với phiên bản chờ hiệu lực ≤ <paramref name="today"/>. KHÔNG lọc coach — chỉ worker
    /// (Hệ thống) gọi, không lộ ra endpoint.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListProgramsWithDueVersionsAsync(DateOnly today, CancellationToken ct = default);

    /// <summary>@ADR-f06b-phien-ban-giao-an-003: phase (đã lọc coach ở lệnh gọi) có phiên bản chờ hiệu lực ≤ <paramref name="today"/>.</summary>
    Task<bool> HasDueVersionsAsync(Guid phaseId, DateOnly today, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-001: nạp phần nội dung CHƯA nạp của một phase đang được theo dõi (buổi + bài, bữa + món, thực đơn gốc, bổ sung, phiên
    /// bản) — phase chỉ nạp dòng Phases (ListInProgramForUpdateAsync) cần trọn nội dung trước khi chụp Bản 1 hoặc áp phiên bản. Phần đã nạp không nạp lại
    /// (không đè thay đổi chưa lưu).
    /// </summary>
    Task LoadContentAsync(Phase phase, CancellationToken ct = default);
    void Add(Phase p);

    void Remove(Phase p);
}
