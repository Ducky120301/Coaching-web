using System.Linq.Expressions;
using Coaching.Application.Abstractions;
using Coaching.Application.Accounts;
using Coaching.Application.Auth;
using Coaching.Application.Common;
using Coaching.Domain.Students;
using Coaching.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Coaching.Infrastructure.Identity;

internal sealed class AuthService(
    UserManager<AppUser> userManager,
    AppDbContext db,
    JwtTokenGenerator tokenGenerator,
    IOptions<JwtOptions> jwtOptions,
    IAccountTokens accountTokens,
    SessionRevoker sessions,
    IClock clock) : IAuthService
{
    // @BR-f00-codebase-007: áp cho MỌI tài khoản, kể cả admin. Đã cân nhắc bỏ khóa / khóa ngắn hơn cho admin (người ngoài cố tình
    // nhập sai để khóa coach — DoS): giữ nguyên vì (1) BR-f00-codebase-007 trong living doc áp cho mọi tài khoản, đổi cần PO chốt;
    // (2) giới hạn theo IP thật (@BR-f00-codebase-008, 10 lần/phút, chỉ tin X-Forwarded-For từ proxy đã biết) chỉ chặn một nguồn,
    // còn khóa tài khoản chặn dò mật khẩu phân tán từ nhiều IP — với tài khoản admin, lộ mật khẩu nguy hiểm hơn bị khóa 5 phút;
    // (3) khóa tự hết sau 5 phút kể từ lần sai thứ 5, không cần ai mở.
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(5);

    // Thua cuộc đua xoay vòng (request gia hạn trùng cùng lúc) → đọc lại và thử tối đa từng này lần
    private const int MaxRotationAttempts = 5;

    // Hash mật khẩu giả để kiểm khi email không tồn tại — thời gian phản hồi không lộ email nào có tài khoản (@BR-f00-codebase-006)
    private static string? s_dummyPasswordHash;

    // @BR-f00-codebase-011 @BR-f00-codebase-012
    public static readonly TimeSpan ReuseGracePeriod = TimeSpan.FromSeconds(30);

    public async Task<Result<LoginOutcome>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
            return AuthErrors.InvalidCredentials;

        if (request.App is not { } app)
            return AuthErrors.AppRequired;

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            VerifyDummyPassword(request.Password); // @BR-f00-codebase-006: tốn thời gian như kiểm mật khẩu thật
            return AuthErrors.InvalidCredentials;
        }

        // @ADR-f00-codebase-005: tự kiểm khóa theo IClock thay vì IsLockedOutAsync (đồng hồ thật)
        var now = clock.UtcNow;
        if (IsLockedOut(user, now))
            return AuthErrors.InvalidCredentials; // @BR-f00-codebase-006: không lộ trạng thái khóa

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await RegisterFailedAttemptAsync(user, now, cancellationToken);
            return AuthErrors.InvalidCredentials;
        }

        // @ADR-f01-p1-tai-khoan-hoc-vien-002 @ADR-f01-p1-tai-khoan-hoc-vien-001: học viên Chờ kích hoạt chỉ có mật khẩu tạm.
        // Kiểm TRƯỚC vai trò: mật khẩu tạm trên web quản trị nhận thông báo chung, không phải WrongApp.
        if (await FindPendingStudentAsync(user.Id, cancellationToken) is { } pending)
            return await ChallengeAsync(user, pending, app, now, cancellationToken);

        // @ADR-f00-codebase-001 @BR-f00-codebase-004 @BR-f00-codebase-005: sai web → không cấp phiên.
        // Kiểm SAU khi mật khẩu đúng: người chưa biết mật khẩu chỉ nhận thông báo chung (@BR-f00-codebase-006).
        var requiredRole = app == ClientApp.Admin ? Roles.Admin : Roles.Student;
        if (!await userManager.IsInRoleAsync(user, requiredRole))
            return AuthErrors.WrongApp(app);

        await ResetFailedAttemptsAsync(user);
        return new LoginOutcome(await IssueTokensAsync(user, cancellationToken), null);
    }

    public async Task<AuthTokens> IssueSessionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new InvalidOperationException($"Không tìm thấy tài khoản {userId}.");
        return await IssueTokensAsync(user, cancellationToken);
    }

    private Task<Student?> FindPendingStudentAsync(Guid userId, CancellationToken ct) =>
        db.Students.AsNoTracking()
            .SingleOrDefaultAsync(s => s.UserId == userId && s.AccountStatus == AccountStatus.PendingActivation, ct);

    private async Task<Result<LoginOutcome>> ChallengeAsync(AppUser user, Student pending, ClientApp app, DateTimeOffset now,
        CancellationToken ct)
    {
        // @BR-f01-p1-tai-khoan-hoc-vien-004 @BR-f01-p1-tai-khoan-hoc-vien-012: mật khẩu tạm hết hạn → thông báo chung, tính là một lần sai
        if (!pending.IsTempPasswordValid(now))
        {
            await RegisterFailedAttemptAsync(user, now, ct);
            return AuthErrors.InvalidCredentials;
        }

        // @ADR-f01-p1-tai-khoan-hoc-vien-002 @BR-f01-p1-tai-khoan-hoc-vien-011: mật khẩu tạm không mở web quản trị (thông báo chung)
        if (app == ClientApp.Admin)
            return AuthErrors.InvalidCredentials;

        await ResetFailedAttemptsAsync(user);
        // @ADR-f01-p1-tai-khoan-hoc-vien-002 @BR-f01-p1-tai-khoan-hoc-vien-011: không cấp JWT → chưa gọi được API dữ liệu nào;
        // mã kích hoạt 30 phút, không quá hạn mật khẩu tạm
        var cap = now + AccountTokenLifetimes.Activation;
        var tempExpiry = pending.TempPasswordExpiresAt!.Value;
        var expiresAt = tempExpiry < cap ? tempExpiry : cap;
        var token = await accountTokens.IssueAsync(user.Id, AccountTokenPurpose.Activation, AccountTokenSource.Login, expiresAt, ct);
        return new LoginOutcome(null, new ActivationChallenge(true, token, expiresAt));
    }

    private void VerifyDummyPassword(string password)
    {
        var hasher = userManager.PasswordHasher;
        var dummy = new AppUser();
        var hash = s_dummyPasswordHash ??= hasher.HashPassword(dummy, Guid.NewGuid().ToString("N"));
        hasher.VerifyHashedPassword(dummy, hash, password);
    }

    private static bool IsLockedOut(AppUser user, DateTimeOffset now) =>
        user.LockoutEnd is { } end && end > now;

    // @BR-f00-codebase-007: chỉ xóa bộ đếm khi mật khẩu đúng VÀ đúng web
    private async Task ResetFailedAttemptsAsync(AppUser user)
    {
        if (user.AccessFailedCount != 0 || user.LockoutEnd is not null)
        {
            user.AccessFailedCount = 0;
            user.LockoutEnd = null;
            await userManager.UpdateAsync(user);
        }
    }

    // @BR-f00-codebase-007: sai 5 lần liên tiếp → khóa 5 phút.
    // Một câu UPDATE nguyên tử: cả hai vế SET tính từ giá trị cũ của dòng → không mất lần đếm khi đăng nhập song song.
    private async Task RegisterFailedAttemptAsync(AppUser user, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var lockUntil = now.Add(LockoutDuration);
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.LockoutEnd, u => u.AccessFailedCount + 1 >= MaxFailedAttempts ? lockUntil : u.LockoutEnd)
            .SetProperty(u => u.AccessFailedCount, u => u.AccessFailedCount + 1 >= MaxFailedAttempts ? 0 : u.AccessFailedCount + 1),
            cancellationToken);
    }

    public async Task<Result<AuthTokens>> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return AuthErrors.InvalidRefreshToken;

        var hash = TokenHasher.Hash(request.RefreshToken);
        // Xoay vòng nguyên tử: hai request gia hạn cùng mã chạy song song thì chỉ một bên xoay được; bên thua đọc lại — lúc này mã
        // đã "vừa được đổi" nên đi nhánh gửi trùng trong 30s (@BR-f00-codebase-011), xoay tiếp từ lá mới nhất → luôn một nhánh sống.
        for (var attempt = 0; attempt < MaxRotationAttempts; attempt++)
        {
            if (await TryRefreshOnceAsync(hash, cancellationToken) is { } outcome)
                return outcome;
        }

        return AuthErrors.InvalidRefreshToken;
    }

    /// <summary>Một lượt gia hạn; null = thua cuộc đua xoay vòng (mã vừa bị request khác xoay) → gọi lại với dữ liệu mới.</summary>
    private async Task<Result<AuthTokens>?> TryRefreshOnceAsync(string hash, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        // AsNoTracking: lần thử lại phải thấy giá trị mới trong DB, không phải bản đã theo dõi của lần trước
        var stored = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (stored is null)
            return AuthErrors.InvalidRefreshToken;

        RefreshToken rotateFrom;
        if (stored.RevokedAt is { } revokedAt)
        {
            if (stored.RevokedReason != RefreshTokenRevokedReason.Rotated)
                return AuthErrors.InvalidRefreshToken; // @BR-f00-codebase-013: phiên đã đăng xuất / đã bị thu hồi

            if (now - revokedAt > ReuseGracePeriod)
            {
                // @BR-f00-codebase-012: gửi lại sau 30s → coi là lộ mã, thu hồi mọi phiên
                await sessions.RevokeAllAsync(stored.UserId, RefreshTokenRevokedReason.ReuseDetected, cancellationToken);
                return AuthErrors.InvalidRefreshToken;
            }

            // @ADR-f00-codebase-003 @BR-f00-codebase-011: gửi trùng trong 30s → cấp cặp mới, không thu hồi.
            // Chuỗi chỉ được có MỘT nhánh sống: xoay từ lá mới nhất của chuỗi.
            if (await FindLiveLeafAsync(stored, now, cancellationToken) is not { } leaf)
                return AuthErrors.InvalidRefreshToken;
            rotateFrom = leaf;
        }
        else
        {
            if (!stored.IsActive(now))
                return AuthErrors.InvalidRefreshToken;
            rotateFrom = stored;
        }

        var user = await FindActiveUserAsync(stored.UserId);
        if (user is null)
            return AuthErrors.InvalidRefreshToken;

        return await RotateAsync(user, rotateFrom.Id, cancellationToken) is { } tokens
            ? Result<AuthTokens>.Success(tokens)
            : null;
    }

    // @ADR-f00-codebase-003: lần theo ReplacedByTokenHash (tối đa 5 bước) tới hậu duệ mới nhất còn hiệu lực.
    private async Task<RefreshToken?> FindLiveLeafAsync(RefreshToken start, DateTimeOffset now, CancellationToken ct)
    {
        var current = start;
        for (var hop = 0; hop < 5 && current.ReplacedByTokenHash is { } next; hop++)
        {
            var child = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == next, ct);
            if (child is null)
                return null;
            if (child.RevokedAt is null)
                return child.IsActive(now) ? child : null;
            current = child;
        }

        return null;
    }

    // Khóa đăng nhập (BR-007) chỉ áp cho đăng nhập; mã làm mới hợp lệ đã chứng minh quyền sở hữu phiên → vẫn gia hạn được.
    private async Task<AppUser?> FindActiveUserAsync(Guid userId) =>
        await userManager.FindByIdAsync(userId.ToString());

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return;

        // @BR-f00-codebase-013: thu hồi nguyên tử (UPDATE ... WHERE RevokedAt IS NULL) — cùng điều kiện với RotateAsync nên đăng xuất và
        // gia hạn song song không thể cùng "thắng": hoặc đăng xuất trước (gia hạn bị từ chối), hoặc gia hạn xoay trước (đăng xuất thu hồi lá mới).
        var hash = TokenHasher.Hash(refreshToken);
        if (await RevokeForLogoutAsync(t => t.TokenHash == hash, cancellationToken))
            return;

        // Mã đã bị xoay: còn trong 30s (@BR-f00-codebase-011, mã này vẫn gia hạn được) → thu hồi luôn lá sống của chuỗi, không để lại
        // phiên sống sau khi đăng xuất. Lá có thể vừa bị xoay tiếp → tìm lại, tối đa MaxRotationAttempts lần.
        for (var attempt = 0; attempt < MaxRotationAttempts; attempt++)
        {
            var now = clock.UtcNow;
            var stored = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
            if (stored is not { RevokedReason: RefreshTokenRevokedReason.Rotated, RevokedAt: { } revokedAt }
                || now - revokedAt > ReuseGracePeriod
                || await FindLiveLeafAsync(stored, now, cancellationToken) is not { } leaf)
                return;
            if (await RevokeForLogoutAsync(t => t.Id == leaf.Id, cancellationToken))
                return;
        }
    }

    private async Task<bool> RevokeForLogoutAsync(Expression<Func<RefreshToken, bool>> match, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var revoked = await db.RefreshTokens
            .Where(match)
            .Where(t => t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedReason, RefreshTokenRevokedReason.Logout), ct);
        return revoked > 0;
    }

    private async Task<AuthTokens> IssueTokensAsync(AppUser user, CancellationToken cancellationToken)
    {
        var (refreshToken, refreshEntity) = NewRefreshToken(user.Id);
        db.RefreshTokens.Add(refreshEntity);
        await db.SaveChangesAsync(cancellationToken);
        return await BuildTokensAsync(user, refreshToken, refreshEntity);
    }

    /// <summary>
    /// Xoay mã gia hạn nguyên tử: thu hồi mã cũ bằng UPDATE có điều kiện "chưa bị thu hồi" và thêm mã mới trong cùng transaction.
    /// null = mã cũ đã bị request khác xoay trước (không cấp phiên thứ hai).
    /// </summary>
    private async Task<AuthTokens?> RotateAsync(AppUser user, Guid rotateFromId, CancellationToken cancellationToken)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            var now = clock.UtcNow;
            var (refreshToken, refreshEntity) = NewRefreshToken(user.Id);
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var rotated = await db.RefreshTokens
                .Where(t => t.Id == rotateFromId && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevokedReason, RefreshTokenRevokedReason.Rotated)
                    .SetProperty(t => t.ReplacedByTokenHash, refreshEntity.TokenHash), ct);
            if (rotated == 0)
                return null; // thua cuộc đua → rollback (transaction chưa commit)

            db.RefreshTokens.Add(refreshEntity);
            try
            {
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            catch
            {
                db.Entry(refreshEntity).State = EntityState.Detached; // lần thử lại của execution strategy tạo mã mới
                throw;
            }

            return await BuildTokensAsync(user, refreshToken, refreshEntity);
        }, cancellationToken);
    }

    private (string Raw, RefreshToken Entity) NewRefreshToken(Guid userId)
    {
        var now = clock.UtcNow;
        var raw = TokenHasher.NewToken();
        return (raw, new RefreshToken
        {
            UserId = userId,
            TokenHash = TokenHasher.Hash(raw),
            CreatedAt = now,
            ExpiresAt = now.AddDays(jwtOptions.Value.RefreshTokenDays),
        });
    }

    private async Task<AuthTokens> BuildTokensAsync(AppUser user, string refreshToken, RefreshToken refreshEntity)
    {
        var roles = (await userManager.GetRolesAsync(user)).ToList();
        var (accessToken, accessExpiresAt) = tokenGenerator.CreateAccessToken(user, roles);
        return new AuthTokens(
            accessToken,
            accessExpiresAt,
            refreshToken,
            refreshEntity.ExpiresAt,
            new AuthUser(user.Id, user.Email ?? string.Empty, user.FullName, roles));
    }
}
