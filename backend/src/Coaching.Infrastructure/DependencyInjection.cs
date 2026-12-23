using Coaching.Application.Abstractions;
using Coaching.Application.Accounts;
using Coaching.Application.Auth;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Application.Students.Import;
using Coaching.Application.Reviews;
using Coaching.Application.Tracking;
using Coaching.Domain.Coaches;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Infrastructure.Persistence.Repositories;
using Coaching.Infrastructure.Audit;
using Coaching.Infrastructure.Emailing;
using Coaching.Infrastructure.Hosting;
using Coaching.Infrastructure.Identity;
using Coaching.Infrastructure.Import;
using Coaching.Infrastructure.Persistence;
using Coaching.Infrastructure.Plans;
using Coaching.Infrastructure.Seeding;
using Coaching.Infrastructure.Time;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Tracking;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Coaching.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Thiếu ConnectionStrings:Default.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(maxRetryCount: 5)));

        services
            .AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8; // BR-07
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.Configure<AdminSeedOptions>(configuration.GetSection(AdminSeedOptions.SectionName));
        services.Configure<DemoSeedOptions>(configuration.GetSection(DemoSeedOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, VietnamClock>();
        services.AddScoped<JwtTokenGenerator>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IPhaseHistoryReader, PhaseHistoryReader>(); // @ADR-f06a-phat-hanh-vong-doi-007
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<ICoachRepository, CoachRepository>();
        services.AddScoped<IStudentRepository, StudentRepository>();
        services.AddScoped<IExerciseCategoryRepository, ExerciseCategoryRepository>(); // @ADR-f03-thu-vien-bai-tap-003
        services.AddScoped<IExerciseRepository, ExerciseRepository>(); // @ADR-f03-thu-vien-bai-tap-001
        services.AddScoped<IFoodRepository, FoodRepository>(); // @ADR-f04-thu-vien-thuc-pham-001
        services.AddScoped<IProgramRepository, ProgramRepository>(); // @ADR-f05a-phase-buoi-tap-001
        services.AddScoped<IPhaseRepository, PhaseRepository>(); // @ADR-f05a-phase-buoi-tap-001
        services.AddScoped<ITrackingRepository, TrackingRepository>(); // @ADR-f08-dashboard-tien-do-001
        services.AddScoped<ISessionMoveRepository, SessionMoveRepository>(); // @ADR-f11-hom-nay-lich-dinh-duong-004
        services.AddScoped<ISessionLogRepository, SessionLogRepository>(); // @ADR-f12-nhat-ky-checkin-003
        services.AddScoped<ICheckInRepository, CheckInRepository>(); // @ADR-f12-nhat-ky-checkin-006
        services.AddScoped<IWeeklyReviewRepository, WeeklyReviewRepository>(); // @ADR-f09-review-tuan-001
        services.AddScoped<IReviewDraftRepository, ReviewDraftRepository>(); // @ADR-f09-review-tuan-002
        services.AddSingleton<IReviewSnapshotSerializer, ReviewSnapshotSerializer>(); // @ADR-f09-review-tuan-004
        services.AddScoped<IDashboardSnapshotReader, DashboardSnapshotReader>(); // @ADR-f08-dashboard-tien-do-004
        services.AddScoped<IStudentAccounts, StudentAccounts>();
        services.AddScoped<IAccountCredentials, AccountCredentials>();
        services.AddScoped<SessionRevoker>();
        services.AddScoped<ISessionRevoker>(sp => sp.GetRequiredService<SessionRevoker>());
        services.AddScoped<IAccountTokens, AccountTokenStore>(); // @ADR-f01-p1-tai-khoan-hoc-vien-003
        services.AddSingleton<IWorkbookReader, ClosedXmlWorkbookReader>(); // @ADR-f02-import-excel-004

        AddEmail(services, configuration, environment);
        // Ngoài dev/e2e: khóa JWT / mật khẩu admin còn là giá trị mẫu → dừng khởi động
        StartupSecretsValidator.EnsureValid(configuration, environment);

        return services;
    }

    private static void AddEmail(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var provider = EmailProviders.Resolve(configuration);
        // Endpoint test (đọc hộp thư Capture) chỉ được bật ở môi trường dev/e2e — bật nhầm ở VPS thì dừng khởi động
        if (TestEndpoints.IsEnabled(configuration) && !DevEnvironments.Contains(environment))
            throw new InvalidOperationException(
                $"{TestEndpoints.EnabledKey}=true chỉ dùng cho dev/e2e ({string.Join(", ", DevEnvironments.Names)}), " +
                $"không được bật ở môi trường '{environment.EnvironmentName}'.");
        if (EmailProviders.IsCapture(configuration))
        {
            // @ADR-f01-p1-tai-khoan-hoc-vien-007: chốt 1 — hộp thư đọc được qua API, chỉ bật ở môi trường dev/e2e (allowlist)
            if (!DevEnvironments.Contains(environment))
                throw new InvalidOperationException(
                    $"Email:Provider=Capture chỉ dùng cho dev/e2e ({string.Join(", ", DevEnvironments.Names)}), " +
                    $"không được bật ở môi trường '{environment.EnvironmentName}'.");
            services.AddSingleton<EmailOutbox>();
            services.AddScoped<IEmailSender, CapturingEmailSender>();
        }
        else if (string.Equals(provider, EmailProviders.Resend, StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<IEmailSender, ResendEmailSender>(client =>
                client.BaseAddress = new Uri("https://api.resend.com/"));
        }
        else if (string.Equals(provider, EmailProviders.Smtp, StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            services.AddScoped<IEmailSender, LoggingEmailSender>();
        }

        // Hàng đợi trong process cho email không cần chờ kết quả (Quên mật khẩu)
        services.AddSingleton<QueuedEmailSender>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<QueuedEmailSender>());
        services.AddHostedService<EmailQueueWorker>();

        // @ADR-f06a-phat-hanh-vong-doi-005: worker tự chuyển phase — singleton để test lấy được bản đang chạy và gọi RunOnceAsync
        services.Configure<PhaseActivationOptions>(configuration.GetSection(PhaseActivationOptions.SectionName));
        services.AddSingleton<PhaseActivationWorker>();
        services.AddHostedService(sp => sp.GetRequiredService<PhaseActivationWorker>());

        // @ADR-f01-p1-tai-khoan-hoc-vien-008: thiếu App:ClientBaseUrl API vẫn chạy, chỉ lần gửi trả 503
        services.Configure<AppOptions>(configuration.GetSection(AppOptions.SectionName));
        services.AddSingleton<IAccountEmails, AccountEmails>();
    }

    public static Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        DatabaseInitializer.InitializeAsync(services, cancellationToken);
}
