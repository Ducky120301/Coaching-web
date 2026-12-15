using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Students;

/// <summary>
/// Hồ sơ học viên: form đăng ký, ghi chú nội bộ, trạng thái tài khoản và trạng thái coaching.
/// Không có thao tác xóa — ngừng coaching bằng trạng thái Ended.
/// </summary>
public sealed class Student : AggregateRoot<Guid>
{
    // @ADR-f02-ho-so-hoc-vien-009
    public const int FullNameMaxLength = 100;
    public const int InternalNoteMaxLength = 5000; // @ADR-f02-ho-so-hoc-vien-009
    public const int ReasonMaxLength = 500; // @ADR-f02-ho-so-hoc-vien-009
    public const int SearchKeyMaxLength = 400; // họ tên 100 + " " + email 256

    /// <summary>Mật khẩu tạm sống 72 giờ kể từ lần gửi gần nhất.</summary>
    public static readonly TimeSpan TempPasswordLifetime = TimeSpan.FromHours(72);

    private readonly List<CoachingStatusChange> _statusHistory = [];

    // @ADR-f01-p1-tai-khoan-hoc-vien-006
    private readonly List<StudentAccountEvent> _accountEvents = [];

    public Guid CoachId { get; private set; }

    /// <summary>Id tài khoản đăng nhập (Identity user) tạo cùng hồ sơ.</summary>
    public Guid UserId { get; private set; }

    public string FullName { get; private set; } = default!;

    public Email Email { get; private set; } = default!;

    /// <summary>@ADR-f02-ho-so-hoc-vien-003: họ tên + email đã bỏ dấu, lowercase — chỉ dùng để tìm kiếm.</summary>
    public string SearchKey { get; private set; } = string.Empty;

    public AccountStatus AccountStatus { get; private set; }

    public CoachingStatus CoachingStatus { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    // @ADR-f02-ho-so-hoc-vien-002
    public RegistrationForm Registration { get; private set; } = default!;

    /// <summary>@BR-f02-ho-so-hoc-vien-004: hồ sơ luôn cho biết mục bắt buộc còn thiếu.</summary>
    public IReadOnlyList<string> MissingRequiredFields => Registration.MissingRequired();

    // @BR-f02-ho-so-hoc-vien-013: chỉ ghi lần sửa gần nhất, không lưu giá trị cũ
    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedByUserId { get; private set; }

    /// <summary>@ADR-f02-ho-so-hoc-vien-004: rowversion do SQL Server sinh, dùng chặn ghi đè.</summary>
    public byte[] Version { get; private set; } = [];

    /// <summary>Chỉ coach thấy — không bao giờ có trong dữ liệu trả cho học viên (@BR-f02-ho-so-hoc-vien-016).</summary>
    public string? InternalNote { get; private set; }

    /// <summary>@BR-f02-ho-so-hoc-vien-014: thời điểm sửa ghi chú, tách khỏi UpdatedAt của hồ sơ.</summary>
    public DateTimeOffset? InternalNoteUpdatedAt { get; private set; }

    // @ADR-f09-review-tuan-010: lưu hai cột tách (Students.ReviewDeadlineOffsetDays / ReviewDeadlineTime), null cả hai = mặc định
    private byte? _reviewDeadlineOffsetDays;
    private TimeOnly? _reviewDeadlineTime;

    /// <summary>@ADR-f09-review-tuan-010: hạn review riêng; null = mặc định.</summary>
    public ReviewDeadline? ReviewDeadline => _reviewDeadlineOffsetDays is { } d && _reviewDeadlineTime is { } t
        ? Tracking.ReviewDeadline.Create(d, t)
        : null;

    /// <summary>@BR-f09-review-tuan-056: không có hạn riêng → hạn mặc định.</summary>
    public ReviewDeadline EffectiveReviewDeadline => ReviewDeadline ?? Tracking.ReviewDeadline.Default;

    /// <summary>@BR-f09-review-tuan-055 @BR-f09-review-tuan-056: đặt hoặc bỏ (null) hạn review riêng.</summary>
    public void SetReviewDeadline(ReviewDeadline? deadline, DateTimeOffset at)
    {
        _reviewDeadlineOffsetDays = deadline is null ? null : (byte)deadline.OffsetDays;
        _reviewDeadlineTime = deadline?.Time;
        UpdatedAt = at;
    }

    /// <summary>@BR-f02-ho-so-hoc-vien-021: chỉ đọc; chỉ ChangeCoachingStatus thêm dòng.</summary>
    public IReadOnlyList<CoachingStatusChange> StatusHistory => _statusHistory.AsReadOnly();

    /// <summary>Lần gửi thông tin đăng nhập gần nhất (null = chưa gửi).</summary>
    public DateTimeOffset? CredentialsSentAt { get; private set; }

    /// <summary>Hạn mật khẩu tạm đang dùng; null khi chưa gửi hoặc đã kích hoạt.</summary>
    public DateTimeOffset? TempPasswordExpiresAt { get; private set; }

    public DateTimeOffset? ActivatedAt { get; private set; }

    // @BR-f01-p1-tai-khoan-hoc-vien-027: chỉ thêm — gửi lần đầu, gửi lại, sửa email, gửi link đặt lại, kích hoạt: mỗi việc đúng một dòng; không sửa, không xóa
    /// <summary>@ADR-f01-p1-tai-khoan-hoc-vien-006: chỉ đọc; chỉ các hàm nghiệp vụ của Student thêm dòng.</summary>
    public IReadOnlyList<StudentAccountEvent> AccountEvents => _accountEvents.AsReadOnly();

    /// <summary>Trạng thái tài khoản tại thời điểm <paramref name="now"/>; mật khẩu tạm hết hạn khi now &gt;= hạn.</summary>
    // @BR-f01-p1-tai-khoan-hoc-vien-026: chưa gửi / đã gửi / mật khẩu tạm đã hết hạn / đã kích hoạt
    public AccountState GetAccountState(DateTimeOffset now)
    {
        if (AccountStatus == AccountStatus.Activated)
            return AccountState.Activated;
        if (CredentialsSentAt is null)
            return AccountState.NotSent;
        return TempPasswordExpiresAt is { } expiresAt && now >= expiresAt
            ? AccountState.TempPasswordExpired
            : AccountState.Sent;
    }

    private Student() { }

    private Student(Guid id) : base(id) { }

    public static Student Create(Guid coachId, Guid userId, string? fullName, Email email, DateTimeOffset at,
        RegistrationForm? registration = null)
    {
        ArgumentNullException.ThrowIfNull(email);
        if (coachId == Guid.Empty)
            throw new DomainException("student.coach_required", "Hồ sơ phải thuộc một coach.");
        if (userId == Guid.Empty)
            throw new DomainException("student.user_required", "Hồ sơ phải gắn với một tài khoản đăng nhập.");

        var student = new Student(Guid.CreateVersion7())
        {
            CoachId = coachId, // @BR-f02-ho-so-hoc-vien-007
            UserId = userId,
            FullName = NormalizeFullName(fullName), // @BR-f02-ho-so-hoc-vien-003
            Email = email, // @BR-f02-ho-so-hoc-vien-001 @BR-f02-ho-so-hoc-vien-002: Email đã chuẩn hóa (trim + lowercase)
            AccountStatus = AccountStatus.PendingActivation, // @BR-f02-ho-so-hoc-vien-005
            CoachingStatus = CoachingStatus.Active, // @BR-f02-ho-so-hoc-vien-006
            CreatedAt = at,
            Registration = registration ?? RegistrationForm.CreateEmpty(),
        };
        student.RefreshSearchKey();
        return student;
    }

    /// <summary>
    /// @BR-f02-ho-so-hoc-vien-012: sửa họ tên và mọi mục form (kể cả số đo, ảnh ban đầu); email không sửa ở đây.
    /// @BR-f02-ho-so-hoc-vien-013: ghi người sửa và thời điểm sửa gần nhất.
    /// </summary>
    public void UpdateRegistration(string? fullName, RegistrationForm registration, Guid actorUserId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(registration);
        var name = NormalizeFullName(fullName); // kiểm trước khi đổi gì
        FullName = name;
        RefreshSearchKey();
        Registration = registration;
        UpdatedAt = at;
        UpdatedByUserId = actorUserId;
    }

    /// <summary>@BR-f02-ho-so-hoc-vien-014: thời điểm sửa ghi chú chỉ đổi khi nội dung ghi chú đổi.</summary>
    public void UpdateInternalNote(string? note, DateTimeOffset at)
    {
        var value = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (value is not null && value.Length > InternalNoteMaxLength)
            throw new DomainException("student.internal_note_too_long",
                $"Ghi chú nội bộ tối đa {InternalNoteMaxLength} ký tự.");
        if (value == InternalNote)
            return;
        InternalNote = value;
        InternalNoteUpdatedAt = at;
    }

    /// <summary>
    /// @BR-f02-ho-so-hoc-vien-017: chỉ sang trạng thái khác trạng thái hiện tại.
    /// @BR-f02-ho-so-hoc-vien-018: cần lý do 1–500 ký tự (sau trim).
    /// @BR-f02-ho-so-hoc-vien-019: Active / Paused / Ended đổi qua lại theo mọi chiều; dữ liệu khác giữ nguyên.
    /// @BR-f02-ho-so-hoc-vien-020 @ADR-f02-ho-so-hoc-vien-005: thành công ⇒ thêm đúng một dòng lịch sử; thất bại ⇒ không thêm.
    /// @BR-f02-ho-so-hoc-vien-022: không phụ thuộc trạng thái tài khoản.
    /// </summary>
    public void ChangeCoachingStatus(CoachingStatus newStatus, string? reason, Guid actorUserId, DateTimeOffset at)
    {
        if (!Enum.IsDefined(newStatus))
            throw new DomainException("student.status_invalid", "Trạng thái coaching không hợp lệ.");
        if (newStatus == CoachingStatus)
            throw new DomainException("student.status_unchanged", "Trạng thái coaching không thay đổi.");

        var text = reason?.Trim();
        if (string.IsNullOrEmpty(text))
            throw new DomainException("student.reason_required", "Cần nhập lý do đổi trạng thái coaching.");
        if (text.Length > ReasonMaxLength)
            throw new DomainException("student.reason_too_long", $"Lý do tối đa {ReasonMaxLength} ký tự.");

        _statusHistory.Add(new CoachingStatusChange(CoachingStatus, newStatus, actorUserId, at, text));
        CoachingStatus = newStatus;
    }

    /// <summary>
    /// @BR-f01-p1-tai-khoan-hoc-vien-004: mật khẩu tạm còn hiệu lực khi tài khoản Chờ kích hoạt và now &lt; hạn
    /// (hết hạn khi now >= hạn — đúng 72 giờ là hết).
    /// @BR-f01-p1-tai-khoan-hoc-vien-012: tài khoản đã kích hoạt không còn mật khẩu tạm nào dùng được.
    /// </summary>
    public bool IsTempPasswordValid(DateTimeOffset now) =>
        AccountStatus == AccountStatus.PendingActivation && TempPasswordExpiresAt is { } expiresAt && now < expiresAt;

    /// <summary>
    /// Coach gửi (lần đầu) hoặc gửi lại thông tin đăng nhập. Mật khẩu tạm do IAccountCredentials đặt trong cùng transaction
    /// (@ADR-f01-p1-tai-khoan-hoc-vien-001: mật khẩu tạm là mật khẩu Identity, hạn dùng nằm ở đây).
    /// </summary>
    public void RecordCredentialsSent(Guid actorUserId, DateTimeOffset at)
    {
        // @BR-f01-p1-tai-khoan-hoc-vien-001: chỉ tài khoản Chờ kích hoạt, ở mọi trạng thái coaching
        if (AccountStatus == AccountStatus.Activated)
            throw new DomainException("account.already_activated", "Tài khoản đã kích hoạt. Chỉ gửi được link đặt lại mật khẩu.");

        var first = CredentialsSentAt is null;
        // @BR-f01-p1-tai-khoan-hoc-vien-002: chỉ lần gửi đầu mới cần đủ mục bắt buộc
        var missing = MissingRequiredFields.Count;
        if (first && missing > 0)
            throw new DomainException("account.required_fields_missing", $"Còn {missing} mục bắt buộc chưa điền.");

        CredentialsSentAt = at;
        TempPasswordExpiresAt = at + TempPasswordLifetime; // @BR-f01-p1-tai-khoan-hoc-vien-004
        // @BR-f01-p1-tai-khoan-hoc-vien-005: gửi lại = mật khẩu tạm mới, mật khẩu tạm cũ bị huỷ
        _accountEvents.Add(new StudentAccountEvent(
            first ? AccountEventType.CredentialsSent : AccountEventType.CredentialsResent, at, actorUserId));
    }

    /// <summary>
    /// Chờ kích hoạt → Đã kích hoạt, ghi thời điểm kích hoạt; mật khẩu tạm hết hiệu lực ngay.
    /// Không kiểm mật khẩu tạm ở đây: use case kích hoạt kiểm (Task 5); seed học viên demo kích hoạt trực tiếp vì demo đã có mật khẩu riêng.
    /// </summary>
    public void Activate(DateTimeOffset at)
    {
        // @BR-f01-p1-tai-khoan-hoc-vien-016: chỉ Chờ kích hoạt → Đã kích hoạt; ghi thời điểm, mật khẩu tạm hết hiệu lực ngay
        if (AccountStatus == AccountStatus.Activated)
            throw new DomainException("account.already_activated", "Tài khoản đã kích hoạt.");
        AccountStatus = AccountStatus.Activated;
        ActivatedAt = at;
        TempPasswordExpiresAt = null;
        _accountEvents.Add(new StudentAccountEvent(AccountEventType.Activated, at, UserId));
    }

    /// <summary>
    /// Coach sửa email trước khi kích hoạt. Trả true khi hồ sơ đã từng được gửi thông tin đăng nhập: use case phải gửi thông tin
    /// mới tới email mới trong cùng transaction. Cùng email (sau chuẩn hóa) → không đổi gì, không thêm lịch sử, trả false.
    /// </summary>
    public bool ChangeEmail(Email newEmail, Guid actorUserId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(newEmail);
        // @BR-f01-p1-tai-khoan-hoc-vien-007: chỉ sửa được khi Chờ kích hoạt
        if (AccountStatus == AccountStatus.Activated)
            throw new DomainException("account.email_locked", "Tài khoản đã kích hoạt, không sửa được email.");
        if (newEmail == Email)
            return false;

        var wasSent = CredentialsSentAt is not null;
        // @BR-f01-p1-tai-khoan-hoc-vien-027: một dòng "sửa email từ … sang …"
        _accountEvents.Add(new StudentAccountEvent(AccountEventType.EmailChanged, at, actorUserId, Email.Value, newEmail.Value));
        Email = newEmail;
        RefreshSearchKey();
        if (wasSent)
        {
            // @BR-f01-p1-tai-khoan-hoc-vien-009: thông tin đăng nhập mới đi cùng lần sửa → hạn 72 giờ tính lại từ lúc sửa
            CredentialsSentAt = at;
            TempPasswordExpiresAt = at + TempPasswordLifetime;
        }

        return wasSent; // @BR-f01-p1-tai-khoan-hoc-vien-010: chưa gửi lần nào → false, không gửi thư
    }

    /// <summary>Coach gửi link đặt lại mật khẩu. Link (token) do IAccountTokens tạo trong cùng transaction.</summary>
    public void RecordResetLinkSent(Guid actorUserId, DateTimeOffset at)
    {
        // @BR-f01-p1-tai-khoan-hoc-vien-017: chỉ tài khoản Đã kích hoạt, ở mọi trạng thái coaching
        if (AccountStatus != AccountStatus.Activated)
            throw new DomainException("account.not_activated", "Tài khoản chưa kích hoạt. Hãy gửi thông tin đăng nhập.");
        _accountEvents.Add(new StudentAccountEvent(AccountEventType.ResetLinkSent, at, actorUserId));
    }

    /// <summary>@ADR-f02-ho-so-hoc-vien-003: tính lại SearchKey (gọi khi tạo, khi đổi tên, và khi backfill lúc khởi động).</summary>
    public void RefreshSearchKey() => SearchKey = SearchText.Normalize($"{FullName} {Email.Value}");

    /// <summary>BUG-10 @BR-f02-ho-so-hoc-vien-003: kiểm họ tên trước (gom cùng lỗi email / form để báo một lần).</summary>
    public static void CheckFullName(string? fullName) => NormalizeFullName(fullName);

    // @BR-f02-ho-so-hoc-vien-003
    private static string NormalizeFullName(string? fullName)
    {
        var name = fullName?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new DomainException("student.full_name_required", "Họ tên là bắt buộc.");
        if (name.Length > FullNameMaxLength)
            throw new DomainException("student.full_name_too_long", $"Họ tên tối đa {FullNameMaxLength} ký tự.");
        return name;
    }
}
