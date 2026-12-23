using Coaching.Application.Exercises;
using Coaching.Application.Exercises.Commands;
using Coaching.Application.Exercises.Queries;
using Coaching.Application.Foods;
using Coaching.Application.Foods.Commands;
using Coaching.Application.Foods.Queries;
using Coaching.Application.Accounts;
using Coaching.Application.Accounts.Commands;
using Coaching.Application.Client;
using Coaching.Application.Client.Commands;
using Coaching.Application.Client.Queries;
using Coaching.Application.Coaches;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Import;
using Coaching.Application.Plans.Queries;
using Coaching.Application.Reviews;
using Coaching.Application.Reviews.Commands;
using Coaching.Application.Reviews.Queries;
using Coaching.Application.Students;
using Coaching.Application.Students.Commands;
using Coaching.Application.Students.Import;
using Coaching.Application.Students.Queries;
using Coaching.Application.Tracking.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Đăng ký use case của tầng Application. Quy ước: mỗi use case là một handler
    /// (`XxxHandler.HandleAsync`) đăng ký Scoped, controller inject trực tiếp handler.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<GetMyCoachProfileHandler>();
        services.AddScoped<CurrentCoach>();
        services.AddScoped<StudentRegistrar>();
        services.AddScoped<CreateStudentHandler>();
        services.AddScoped<GetStudentHandler>();
        services.AddScoped<UpdateStudentHandler>();
        services.AddScoped<UpdateInternalNoteHandler>();
        services.AddScoped<GetStudentSelfHandler>();
        services.AddScoped<ChangeCoachingStatusHandler>();
        services.AddScoped<SetReviewDeadlineHandler>();
        services.AddScoped<ListStudentsHandler>();
        services.AddScoped<CredentialsMailer>();
        services.AddScoped<SendCredentialsHandler>();
        services.AddScoped<ActivateAccountHandler>();
        services.AddScoped<ChangeStudentEmailHandler>();
        services.AddScoped<SendPasswordResetLinkHandler>();
        services.AddScoped<RequestPasswordResetHandler>();
        services.AddScoped<ResetPasswordHandler>();
        services.AddScoped<ImportStudentsHandler>(); // @ADR-f02-import-excel-007
        services.AddScoped<ListCategoriesHandler>(); // @BR-f03-thu-vien-bai-tap-005
        services.AddScoped<AddCategoryHandler>(); // @BR-f03-thu-vien-bai-tap-006
        services.AddScoped<CreateExerciseHandler>(); // @ADR-f03-thu-vien-bai-tap-001
        services.AddScoped<UpdateExerciseHandler>(); // @BR-f03-thu-vien-bai-tap-020
        services.AddScoped<GetExerciseHandler>();
        services.AddScoped<HideExerciseHandler>(); // @BR-f03-thu-vien-bai-tap-015
        services.AddScoped<UnhideExerciseHandler>();
        services.AddScoped<DeleteExerciseHandler>(); // @BR-f03-thu-vien-bai-tap-017
        services.AddScoped<ListExercisesHandler>(); // @BR-f03-thu-vien-bai-tap-016 @BR-f03-thu-vien-bai-tap-018 @BR-f03-thu-vien-bai-tap-019
        services.AddScoped<CreateFoodHandler>(); // @ADR-f04-thu-vien-thuc-pham-001
        services.AddScoped<UpdateFoodHandler>(); // @BR-f04-thu-vien-thuc-pham-014
        services.AddScoped<GetFoodHandler>();
        services.AddScoped<HideFoodHandler>(); // @BR-f04-thu-vien-thuc-pham-008
        services.AddScoped<UnhideFoodHandler>();
        services.AddScoped<DeleteFoodHandler>(); // @BR-f04-thu-vien-thuc-pham-009
        services.AddScoped<ListFoodsHandler>(); // @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011
        services.AddScoped<CreatePhaseHandler>(); // @ADR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-001
        services.AddScoped<ClonePhaseHandler>(); // @ADR-f05c-nhan-ban-phase-003
        services.AddScoped<PreviewPlanImportHandler>(); // @ADR-f15-import-giao-an-claude-001
        services.AddScoped<CreatePlanImportHandler>(); // @ADR-f15-import-giao-an-claude-002
        services.AddScoped<GetPhaseHandler>();
        services.AddScoped<ListPhasesHandler>();
        services.AddScoped<PhaseActivation>(); // @ADR-f06a-phat-hanh-vong-doi-004 @ADR-f06a-phat-hanh-vong-doi-005
        services.AddScoped<SearchPhasesHandler>(); // @ADR-f05c-nhan-ban-phase-004 @BR-f05c-nhan-ban-phase-001
        services.AddScoped<PhaseContentWriter>(); // @ADR-f06b-phien-ban-giao-an-005
        services.AddScoped<SavePhaseHandler>(); // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-029
        services.AddScoped<DeletePhaseHandler>(); // @BR-f05a-phase-buoi-tap-030
        services.AddScoped<UnschedulePhaseHandler>(); // @BR-f06a-phat-hanh-vong-doi-028
        services.AddScoped<EndPhaseHandler>(); // @ADR-f06a-phat-hanh-vong-doi-010
        services.AddScoped<PausePhaseHandler>(); // @BR-f10-chuyen-phase-014
        services.AddScoped<ResumePhaseHandler>(); // @BR-f10-chuyen-phase-018
        services.AddScoped<PreviewResumeHandler>(); // @BR-f10-chuyen-phase-019
        services.AddScoped<ExtendPhaseHandler>(); // @BR-f10-chuyen-phase-008
        services.AddScoped<PreviewExtendHandler>(); // @BR-f10-chuyen-phase-012
        services.AddScoped<ReviseConclusionHandler>(); // @BR-f10-chuyen-phase-006
        services.AddScoped<ListMyPhaseConclusionsHandler>(); // @ADR-f10-chuyen-phase-007
        services.AddScoped<StudentPlanReader>(); // NFR-f11-hom-nay-lich-dinh-duong-001
        services.AddScoped<GetMyTodayHandler>(); // @ADR-f11-hom-nay-lich-dinh-duong-007
        services.AddScoped<GetMyWeekHandler>(); // @ADR-f11-hom-nay-lich-dinh-duong-005
        services.AddScoped<GetMyNutritionHandler>(); // @BR-f11-hom-nay-lich-dinh-duong-022 @BR-f11-hom-nay-lich-dinh-duong-023
        services.AddScoped<GetMyProgressHandler>(); // @ADR-f13-tien-do-hoc-vien-001
        services.AddScoped<GetMySessionLogHandler>(); // @ADR-f12-nhat-ky-checkin-004
        services.AddScoped<SessionLogWriter>(); // @ADR-f12-nhat-ky-checkin-003
        services.AddScoped<SaveMySetHandler>(); // @ADR-f12-nhat-ky-checkin-002
        services.AddScoped<DeleteMySetHandler>(); // @BR-f12-nhat-ky-checkin-013
        services.AddScoped<SaveMyExerciseNoteHandler>(); // @BR-f12-nhat-ky-checkin-015 @BR-f12-nhat-ky-checkin-016
        services.AddScoped<SetMySessionStatusHandler>(); // @BR-f12-nhat-ky-checkin-019 @BR-f12-nhat-ky-checkin-020 @BR-f12-nhat-ky-checkin-024
        services.AddScoped<GetMyCheckInHandler>(); // @BR-f12-nhat-ky-checkin-036 @BR-f12-nhat-ky-checkin-044
        services.AddScoped<SaveMyCheckInHandler>(); // @ADR-f12-nhat-ky-checkin-006 @BR-f12-nhat-ky-checkin-029
        services.AddScoped<MoveMySessionHandler>(); // @ADR-f11-hom-nay-lich-dinh-duong-004
        services.AddScoped<ReviewWeekLoader>(); // @ADR-f09-review-tuan-004
        services.AddScoped<ListMyReviewsHandler>(); // @ADR-f09-review-tuan-008 @BR-f09-review-tuan-024
        services.AddScoped<GetMyReviewHandler>(); // @ADR-f09-review-tuan-008 @BR-f09-review-tuan-038
        services.AddScoped<SaveMyReviewDraftHandler>(); // @BR-f09-review-tuan-019 @ADR-f09-review-tuan-005
        services.AddScoped<SubmitMyReviewHandler>(); // @BR-f09-review-tuan-018 @ADR-f09-review-tuan-005
        services.AddScoped<AdminReviewLoader>(); // NFR-f09-review-tuan-001
        services.AddScoped<ListStudentReviewsHandler>();
        services.AddScoped<GetStudentReviewHandler>(); // @ADR-f09-review-tuan-006
        services.AddScoped<MarkReviewViewedHandler>(); // @ADR-f09-review-tuan-006 @BR-f09-review-tuan-039
        services.AddScoped<MarkReviewLinkHandler>(); // @BR-f09-review-tuan-052
        services.AddScoped<RespondReviewHandler>(); // @ADR-f09-review-tuan-013
        services.AddScoped<RequestReviewMoreInfoHandler>(); // @ADR-f09-review-tuan-013
        services.AddScoped<GetPhaseSummaryHandler>(); // @ADR-f10-chuyen-phase-006
        services.AddScoped<PublishPhaseHandler>(); // @ADR-f06a-phat-hanh-vong-doi-011
        services.AddScoped<GetPublishCheckHandler>(); // @ADR-f06a-phat-hanh-vong-doi-002 @ADR-f06a-phat-hanh-vong-doi-011
        services.AddScoped<GetPhaseHistoryHandler>(); // @ADR-f06a-phat-hanh-vong-doi-007
        services.AddScoped<ListPhaseVersionsHandler>(); // @BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-022
        services.AddScoped<GetPhaseVersionHandler>(); // @ADR-f06b-phien-ban-giao-an-001
        services.AddScoped<GetPhaseContentOnHandler>(); // @BR-f06b-phien-ban-giao-an-017 NFR-f06b-phien-ban-giao-an-001
        services.AddScoped<GetDashboardHandler>(); // @ADR-f08-dashboard-tien-do-004
        services.AddScoped<GetPhaseProgressHandler>(); // @ADR-f08-dashboard-tien-do-005
        services.AddScoped<ListStudentActivitiesHandler>(); // @BR-f08-dashboard-tien-do-028
        services.AddScoped<PhaseVersionGate>(); // @ADR-f06b-phien-ban-giao-an-004
        services.AddScoped<CreatePhaseVersionHandler>(); // @BR-f06b-phien-ban-giao-an-001
        services.AddScoped<UpdatePhaseVersionHandler>(); // @BR-f06b-phien-ban-giao-an-013
        services.AddScoped<CancelPhaseVersionHandler>(); // @BR-f06b-phien-ban-giao-an-014
        services.AddScoped<GetPhaseExerciseDefaultsHandler>(); // @ADR-f05a-phase-buoi-tap-005
        // @ADR-f03-thu-vien-bai-tap-004 @ADR-f05a-phase-buoi-tap-006: bài đang có trong phase bất kỳ không xoá được
        services.AddScoped<IExerciseUsage, PhaseExerciseUsage>();
        // @ADR-f04-thu-vien-thuc-pham-005: F05 đăng ký lại IFoodUsage bằng truy vấn thực đơn (đăng ký sau thắng)
        services.AddScoped<IFoodUsage, NoFoodUsage>();
        // @ADR-f05b-thuc-don-chi-tieu-012 @BR-f05b-thuc-don-chi-tieu-049: thực phẩm đang có trong thực đơn/thực đơn gốc chỉ ẩn được
        services.AddScoped<IFoodUsage, PhaseFoodUsage>();
        return services;
    }
}
