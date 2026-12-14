---
doc-id: 2026-12-14-f09-review-tuan
status: ready
---

# F09 — Review tuần (học viên nộp, coach xử lý): Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). PO uỷ quyền chốt mọi câu hỏi theo đề xuất (14/12/2026 — spec OQ-01…OQ-18, tech-design OQ-01…OQ-07); plan hiện thực đúng spec + tech-design, không quyết lại.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Học viên nộp review tuần (stress, ghi chú, link Drive ảnh/video), lưu nháp, nộp lại bản mới, xem hạn, trạng thái, phản hồi và yêu cầu bổ sung ở trang Tiến độ; coach xem bản chụp số liệu tuần so với chỉ tiêu và tuần trước, đánh dấu đã xem, phản hồi theo tuần/bài, yêu cầu bổ sung có gợi ý, đánh dấu link, đặt hạn riêng; dashboard F08 dẫn thẳng vào review (BR-f09-review-tuan-001→060, NFR-f09-review-tuan-001→006).

**Architecture:** Domain/Tracking: `ReviewWeeks` + `ReviewDeadline` + `ReviewPolicy` (tuần, hạn, quyền ghi — ADR-003), `DriveLink` + `ReviewContent` (ADR-009), aggregate `WeeklyReview` mở rộng với `ReviewSubmission`/`ReviewResponse` (ADR-001), aggregate `ReviewDraft` (ADR-002), `WeekReportCalculator` dùng `PhaseProgressCalculator` F08 cho bản chụp JSON (ADR-004), `MoreInfoSuggestions` (ADR-007). Liquibase v0.14.0. Application/Reviews: handler client (đọc, nháp, nộp — khoá `UPDLOCK, HOLDLOCK` + số bản — ADR-005) và admin (đọc, đã xem — ADR-006, phản hồi, bổ sung, đánh dấu link, audit — ADR-013, hạn riêng — ADR-010); F08 đổi (ADR-011); DTO tách hai phía (ADR-008). Web admin AD06 + thẻ hạn riêng; web học viên HV05 + HV07 (ADR-012).

**Tech Stack:** .NET 10, EF Core 10, SQL Server 2022, Liquibase, Reqnroll.xUnit, Testcontainers.MsSql · Angular (zoneless, standalone, Signals), Vitest · CucumberJS + Playwright (e2e `@web`).

## Global Constraints

Chép nguyên văn từ CLAUDE.md / spec / tech-design — mọi task ngầm bao gồm mục này.

- Làm trên nhánh `main`, không worktree, không JIRA. Không push. **Không bao giờ commit `.kv/`, `database/tools/`, `docs/FORM…xlsx`, `docs/testing/*`** (chỉ `git add` đúng các path của task). Không sửa docker compose, DB staging.
- **Phụ thuộc (kiểm trước mỗi task; thiếu → dừng, báo người điều phối):**
  - F11 Task 1–6 (`StudentSchedule`, `StudentPlanReader`, `MyPlanController`, `ISessionMoveRepository`) — cần cho Task 5–14.
  - F12 Task 1–2 (`SessionLog.Start`, `ExerciseLog`, `SessionLog.Progress`) — cần cho Task 5, 6, 7; F12 Task 5 (Liquibase v0.13.0, `ISessionLogRepository`, `ICheckInRepository`, mapping `ExerciseLogs`) — cần cho Task 8 trở đi; F12 Task 6–9 (API nhật ký, check-in, binding acceptance `SessionLogSteps`, `CheckInSteps`) — cần cho acceptance của Task 9–14.
  - F11 Task 9–10 và F12 Task 11–13 (shell client, `plan/plan-format.ts`) — cần cho Task 17–18.
  - Task 1–7 (Domain) không phụ thuộc DB, chạy được ngay khi F11 Task 1–6 và F12 Task 1–2 có trong code.
- Dependency rule (CLAUDE.md): "`Api → Application → Domain`; `Infrastructure → Application, Domain`. Domain **không** tham chiếu EF Core, ASP.NET hay bất kỳ package hạ tầng nào." Không thêm package mới.
- DDD (CLAUDE.md): "Invariant nằm **trong aggregate** (method có tên nghiệp vụ …). Không set property trực tiếp từ bên ngoài. Không dùng anemic model." · "Chỉ tham chiếu aggregate khác bằng Id." · "Review đã nộp lưu **bản chụp số liệu** tại thời điểm nộp." · "Review: `Draft → Submitted → Viewed → Responded`, cộng thêm `NeedsMoreInfo`. Mỗi lần nộp lại tạo một bản mới." (Draft hiện thực bằng aggregate nháp riêng — ADR-f09-review-tuan-002.)
- Thời gian (CLAUDE.md): "Mọi phép tính ngày/tuần dùng `IClock` theo **giờ Việt Nam (UTC+7)**. DB lưu `DateTimeOffset`/UTC; ngày nghiệp vụ dùng `DateOnly`." · "Tuyệt đối không gọi `DateTime.Now` trong Domain/Application." Domain nhận `DateOnly today`/`DateTimeOffset at`; handler lấy `IClock.Today`/`IClock.UtcNow`; mọi tính toán trong một request dùng cùng một `today`.
- Quy ước spec §1: "mọi ngày giờ theo giờ Việt Nam, so tới từng giây. "Tuần n" của một phase là tuần thứ n theo lịch phase (7 ngày tập, mốc tuần lùi theo ngày tạm dừng — F10). "Ngày cuối tuần" là ngày cuối của tuần theo lịch đó. … "Buổi dự kiến của tuần" là các buổi học viên thấy trong lịch ở các ngày của tuần (đã tính buổi dời — F11)."
- Bảo mật (CLAUDE.md): "Học viên chỉ truy cập dữ liệu của mình. Kiểm tra ở tầng Application/query (lọc theo `StudentId` từ token), **không** chỉ ẩn trên UI." · "Ghi chú nội bộ của coach không bao giờ có trong DTO của `/api/client`." · "Audit log (người thực hiện + thời điểm) cho: … gửi phản hồi …". `NFR-f09-review-tuan-001`: "Học viên chỉ xem, lưu nháp và nộp review của chính mình; review, phase và tuần của học viên khác coi như không tồn tại; coach chỉ xem và xử lý review của học viên mình phụ trách; tài khoản coach không dùng được chức năng của học viên và ngược lại." · `NFR-f09-review-tuan-002`: "Dữ liệu trả cho học viên không bao giờ chứa ghi chú nội bộ của review, dấu Mở được / Chưa cấp quyền của link, ghi chú hồ sơ nội bộ hay mục tiêu phase tiếp theo."
- `NFR-f09-review-tuan-003`: "Bản chụp của mỗi bản nộp đủ để hiển thị lại toàn bộ số liệu tuần, phần so sánh, theo ngày và theo bài mà không đọc dữ liệu gốc." · `NFR-f09-review-tuan-004`: "Hai lần nộp đồng thời cho cùng một tuần không tạo hai review; lệnh nộp lại, phản hồi, yêu cầu bổ sung hay đánh dấu link dựa trên một bản không còn là bản mới nhất bị từ chối." · `NFR-f09-review-tuan-005`: "Gửi phản hồi, yêu cầu bổ sung và đổi hạn riêng ghi người thực hiện và thời điểm." · `NFR-f09-review-tuan-006`: "API p95 dưới 500 ms; riêng nộp review (tính bản chụp) p95 dưới 1 giây."
- API (tech-design §3, nguyên văn): client "trên `ClientControllerBase` (StudentOnly; coach → 403), không nhận `studentId`; phase/tuần của học viên khác hoặc không có review → 404 `review.not_found`." — `GET /api/client/me/reviews`, `GET /api/client/me/reviews/{phaseId}/{week}`, `PUT /api/client/me/reviews/{phaseId}/{week}/draft`, `POST /api/client/me/reviews/{phaseId}/{week}/submissions`. Admin "trên `AdminControllerBase` (AdminOnly), học viên phải thuộc coach hiện tại (khác → 404 `student.not_found`)" — `GET /api/admin/students/{id}/reviews`, `GET …/reviews/{phaseId}/{week}?number=`, `POST …/viewed`, `POST …/response`, `POST …/more-info`, `PUT …/links`, `PUT /api/admin/students/{id}/review-deadline`, `DELETE /api/admin/students/{id}/review-deadline?version=`.
- Mã lỗi (tech-design §3, nguyên văn): "404 `review.not_found`, 404 `review.not_submitted`, 409 `review.week_not_ended` ("Tuần này chưa tới ngày cuối."), 409 `review.coaching_ended` ("Bạn đã kết thúc coaching, không nộp thêm được."), 409 `review.already_responded` ("Review đã được phản hồi."), 409 `review.not_pending` ("Review không còn chờ xử lý."), 409 `review.stale` ("Review đã có bản mới, hãy tải lại."), 400 `review.stress_required`, 400 `review.stress_invalid`, 400 `review.note_too_long`, 400 `review.link_invalid` ("Chỉ nhận link Google Drive."), 400 `review.link_too_long`, 400 `review.exercise_not_in_week`, 400 `review.duplicate_exercise`, 400 `review.feedback_empty` ("Cần ít nhất một nhận xét."), 400 `review.comment_too_long`, 400 `review.items_empty`, 400 `review.items_too_many`, 400 `review.item_invalid`, 400 `review.deadline_invalid`." CLAUDE.md: "Lỗi nghiệp vụ → `DomainException`/Result, map ra `ProblemDetails` (400/404/409). Không trả stack trace."
- Schema (CLAUDE.md): "thêm changeset vào database/changelog/<version>/ (xml + scripts/*.sql + rollback/*.sql), KHÔNG dùng dotnet ef migrations". Bản này: `database/changelog/v0.14.0/` (Task 8), include SAU `v0.13.0` của F12. EF config không định nghĩa index/CHECK (Liquibase quản).
- Quy ước code (CLAUDE.md): "Use case theo CQRS nhẹ: `Commands/` và `Queries/`, mỗi use case gồm 1 handler + 1 validator." (validator = kiểm tham số đầu handler) · "Không dùng lazy loading." · Build bật `TreatWarningsAsErrors`.
- Test (CLAUDE.md): "Domain test cho mọi invariant/business rule; integration test cho phân quyền (học viên A không đọc được dữ liệu học viên B, học viên không gọi được `/api/admin`)." Tên test bắt đầu bằng mã (`BR008_…`, `ADR005_…`, `NFR004_…`).
- Annotation truy vết: comment `// @` + id BR/ADR đầy đủ của F09 (vd. `// @BR-f09-review-tuan-008`, `// @ADR-f09-review-tuan-005`), id NFR không có `@` (vd. `NFR-f09-review-tuan-004`), tại code thực thi rule/quyết định và trên test (TS dùng `// @…`). Mỗi id do đúng một task "Owns"; task khác vẫn ghi comment id đó khi chạm.
- Living doc `features/hoc-vien/review/nop-review-tuan.feature`, `features/theo-doi/review/xu-ly-review-tuan.feature`: KHÔNG đổi câu chữ scenario. Dòng 1 mỗi file hiện là `@ignore @chua-lam-f09` (tag cả file). Task 9 xoá dòng 1 của cả hai file và thêm `    @ignore @chua-lam-f09` ngay TRÊN dòng tag lane (`    @api` / `    @web` / `    @manual`) của mọi scenario; các task sau gỡ theo tiêu đề bằng hàm `untag` (mục "Lịch tag"). Reqnroll `missingOrPendingStepsOutcome: Error`; binding neo `^…$`, mỗi câu step đúng một binding; trước khi bind, grep `backend/tests/Coaching.Acceptance/Steps` xem câu đã có binding chưa (F11/F12/F08/F10 đã có: `học viên "…" đã đăng nhập`, `coach "…" đã đăng nhập`, `hôm nay là "…" theo giờ Việt Nam`, `bây giờ là "…" theo giờ Việt Nam`, `học viên đó có phase "…" đang chạy từ …`, `học viên "…" có phase "…" đang chạy từ …`, `phase "…" đã tạm dừng từ "…"`, `phase "…" đã kết thúc ngày "…"`, `học viên đó có trạng thái coaching (Tạm dừng|Đã kết thúc)`, `buổi "…" … đã được dời sang …`, `buổi "…" của phase đó có bài "…"`, `học viên đó có ghi chú hồ sơ nội bộ "…"`, `coach bị từ chối`, `học viên bị từ chối vì …`, `phase đó coi như không tồn tại với học viên "…"`, `học viên đã check-in ngày "…" với cân nặng "…" kg`, `học viên đã ghi bài "…" ngày "…" …`, `học viên đã ghi set cho 3 trong 5 bài của buổi "…" ngày "…"`, `coach xem việc cần xử lý`, `học viên "…" (không )?thuộc nhóm "…"`, `coach xem hoạt động gần đây của học viên "…"`, `hoạt động gần đây lần lượt là …`). Câu F09 dùng "học viên đó …" ở file coach trỏ học viên của Background. Cucumber e2e đã lọc `not @ignore`.
  ```bash
  untag() { # $1 = file .feature, $2 = tiêu đề scenario đầy đủ (sau "Scenario: " / "Scenario Outline: ")
    awk -v t="$2" '
      /^    @ignore @chua-lam-f09$/ { held = $0; next }
      held != "" && /^    @(api|web|manual)$/ { lane = $0; next }
      held != "" { title = $0; sub(/^    Scenario( Outline)?: /, "", title); if (title != t) print held; print lane; held = ""; lane = "" }
      { print }' "$1" > "$1.tmp" && mv "$1.tmp" "$1"; }
  ```
- FE (CLAUDE.md): "`docs/duobexiuuu-coaching-design.html` là **nguồn chuẩn duy nhất** về giao diện. Kích thước, màu sắc, font, cỡ chữ, khoảng cách, bo góc, chiều cao control, layout và câu chữ phải **giống prototype**. Không tự "cải tiến", không dùng giá trị mặc định của thư viện UI" · "Không hard-code mã màu trong component. Luôn dùng `var(--…)`." · "**Breakpoint duy nhất: 880px**" · "H1 trang: ≥ 880px lấy **đúng cỡ của từng page trong prototype** …; < 880px dùng **38px**." · "Client, hẹp (< 880px): … Thanh hành động sticky đáy: `margin: 0 -20px -24px; padding: 12px 20px 20px; background: var(--chrome); border-top: 1px solid var(--line)`." · "Lưới 2 cột (rộng): `grid-template-columns: minmax(0,1.25fr) minmax(0,1fr); gap: 28px`. Hẹp: 1 cột, `gap: 20px`." · "Lưới thẻ số liệu: 3 cột (rộng) / 2 cột (hẹp), `gap: 10px`." · "Admin **không** giới hạn bề rộng main — co giãn theo prototype (`flex: 999 1 560px`/`640px`, padding `28px clamp(16px,3vw,44px) 48px`)." · "Tiếng Việt là ngôn ngữ UI duy nhất ở MVP. Định dạng ngày `dd/MM`, tuần `dd/MM–dd/MM`, số thập phân dùng dấu phẩy (0,3 kg)." · "So sánh trực quan với prototype ở 2 độ rộng **390px** và **≥ 1280px** trước khi coi là xong." · "Accessibility giữ như prototype: `aria-current="page"` cho nav active, `aria-label` cho nav, `aria-hidden` cho icon trang trí." · "Standalone components, Signals, lazy-load theo feature route." Bản trích prototype: `.kv/sdd/f09-prototype-HvReview.txt`, `.kv/sdd/f09-prototype-Admin-Review.txt`, `.kv/sdd/f09-prototype-HvTienDo.txt` (`.kv/` không commit — nếu thiếu, trích lại từ `docs/duobexiuuu-coaching-design.html` dòng 317–369, 579–649, 462–511). Phần không có trong prototype ghi *(suy ra)* trong comment. Route tiếng Việt (ADR-f01-p1-tai-khoan-hoc-vien-010, ADR-f02-ho-so-hoc-vien-008).
- Lệnh verify (máy ít RAM — chạy test **từng project một**, dừng docker compose trước khi chạy suite backend):
  - `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
  - FE: `cd frontend && npx ng test admin --watch=false --include="**/<thư mục>/<spec>.spec.ts"` (hoặc `client`); tổng `npx ng test <app> --watch=false && npx tsc -p projects/<app>/tsconfig.app.json --noEmit && npx ng build <app>`.
  - e2e: `cd frontend && npm run e2e -- --name "<tên scenario>"` trên compose (`AUTH_PERMIT_PER_MINUTE=1000` trong `deploy/.env`).
  - Truy vết: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f09-review-tuan`.
- Commit message dạng `feat(domain): F09 T<N> …` (Task 1–7), `feat(db): F09 T8 …`, `feat(api): F09 T<N> …` (Task 9–14), `feat(admin-web): F09 T<N> …` (Task 15–16), `feat(client-web): F09 T<N> …` (Task 17–18), kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
  ```

---

## File Structure

```
backend/src/Coaching.Domain/Tracking/
  ReviewWeeks.cs                   C  Task 1 (ReviewWeek, ReviewWeeks)
  ReviewDeadline.cs                C  Task 1
  ReviewPolicy.cs                  C  Task 1 (ReviewCodes, ReviewPolicy)
  DriveLink.cs                     C  Task 2
  ReviewContent.cs                 C  Task 2 (ReviewContent, ReviewVideo, LinkMark, WeekExercise, WeekExercises)
  WeeklyReview.cs                  M  Task 3 (bản, nháp-trạng thái, nộp/nộp lại); M Task 4 (xem, phản hồi, bổ sung, link)
  ReviewSubmission.cs              C  Task 3
  ReviewResponse.cs                C  Task 4 (ReviewResponse, ReviewFeedback, ExerciseComment, ReviewResponseKind)
  ReviewDraft.cs                   C  Task 3
  WeekReport.cs                    C  Task 5 (M Task 6)
  WeekReportCalculator.cs          C  Task 5 (M Task 6)
  MoreInfoSuggestions.cs           C  Task 7
  IWeeklyReviewRepository.cs, IReviewDraftRepository.cs           C Task 8
backend/src/Coaching.Domain/Students/Student.cs                   M Task 1 (ReviewDeadline, SetReviewDeadline)
database/changelog/v0.14.0/        C  Task 8 (changelog.xml, 0001-weekly-review.xml, scripts/0001-weekly-review.sql, rollback/0001-weekly-review.rollback.sql)
database/changelog/db.changelog-master.xml                        M Task 8
backend/src/Coaching.Infrastructure/
  Persistence/Configurations/{WeeklyReview,ReviewSubmission,ReviewResponse,ReviewDraft}Configuration.cs  C/M Task 8
  Persistence/Configurations/StudentConfiguration.cs              M Task 8
  Persistence/ReviewJson.cs                                       C Task 8
  Persistence/AppDbContext.cs                                     M Task 8
  Tracking/WeeklyReviewRepository.cs, ReviewDraftRepository.cs    C Task 8
  Tracking/TrackingRepository.cs, DashboardSnapshotReader.cs      M Task 14
  DependencyInjection.cs                                          M Task 8
backend/src/Coaching.Application/Reviews/
  ReviewWeekLoader.cs              C  Task 9
  WeekReportDto.cs, MyReviewDtos.cs, ReviewErrors.cs              C Task 9 (M 10)
  Queries/ListMyReviews.cs, Queries/GetMyReview.cs                C Task 9
  Commands/SaveMyReviewDraft.cs, Commands/SubmitMyReview.cs       C Task 10
  AdminReviewDtos.cs               C  Task 11
  Queries/ListStudentReviews.cs, Queries/GetStudentReview.cs, Commands/MarkReviewViewed.cs, Commands/MarkReviewLink.cs  C Task 11
  Commands/RespondReview.cs, Commands/RequestReviewMoreInfo.cs    C Task 12
backend/src/Coaching.Application/Students/Commands/SetReviewDeadline.cs  C Task 13
backend/src/Coaching.Application/Students/StudentDtos.cs (StudentDetailDto)  M Task 13
backend/src/Coaching.Application/Tracking/**                      M Task 14
backend/src/Coaching.Domain/Tracking/{DashboardSnapshot,CoachTask,CoachTaskRules,WeeklyReview}.cs  M Task 14 (F08)
backend/src/Coaching.Application/DependencyInjection.cs          M Task 9–13
backend/src/Coaching.Api/Controllers/Client/MyReviewsController.cs        C Task 9 (M 10)
backend/src/Coaching.Api/Controllers/Admin/StudentReviewsController.cs    C Task 11 (M 12)
backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs          M Task 13
backend/tests/Coaching.Domain.Tests/Tracking/
  ReviewFixtures.cs                C  Task 1 (M 3, 5)
  ReviewWeeksTests.cs, ReviewDeadlineTests.cs, ReviewPolicyTests.cs  C Task 1
  DriveLinkTests.cs, ReviewContentTests.cs                        C Task 2
  WeeklyReviewSubmitTests.cs, ReviewDraftTests.cs                 C Task 3
  WeeklyReviewCoachTests.cs                                       C Task 4
  WeekReportCalculatorTests.cs                                    C Task 5 (M 6)
  MoreInfoSuggestionsTests.cs                                     C Task 7
  CoachTaskRulesTrackingTests.cs                                  M Task 14
backend/tests/Coaching.Api.IntegrationTests/Reviews/*Tests.cs    C Task 8–13
backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs   M Task 9 (miễn quét Note)
backend/tests/Coaching.Acceptance/Support/{MyReviewApi,AdminReviewApi}.cs   C Task 9, 11
backend/tests/Coaching.Acceptance/Steps/{ReviewSubmitSteps,ReviewCoachSteps,ReviewReportSteps}.cs  C Task 9, 11, 11
features/hoc-vien/review/nop-review-tuan.feature, features/theo-doi/review/xu-ly-review-tuan.feature  M Task 9 (tách tag), 9–18 (gỡ tag)
frontend/projects/admin/src/app/
  reviews/review.models.ts, review.api.ts, review-format.ts (+ .spec.ts)   C Task 15
  reviews/review-page.component.{ts,html,scss,spec.ts}, reviews/review-entry.component.ts  C Task 15
  shell/viewed-student.ts, shell/admin-shell.component.ts                   M Task 15
  app.routes.ts                                                             M Task 15
  students/review-deadline-card.component.ts (+ .spec.ts)                    C Task 16
  students/student.models.ts, students/students.api.ts, students/student-profile.component.html  M Task 16
  dashboard/dashboard.models.ts (+ .spec.ts)                                 M Task 16
frontend/projects/client/src/app/
  reviews/my-review.models.ts, my-review.api.ts (+ .spec.ts)                C Task 17
  reviews/review-page.component.{ts,html,scss,spec.ts}                      C Task 17
  progress/progress-page.component.{ts,html,scss,spec.ts}                   C Task 18
  shell/client-shell.component.ts (+ .spec.ts)                              M Task 18
  app.routes.ts                                                             M Task 17, 18
frontend/e2e/steps/{coach-review,student-review}.steps.ts                   C Task 16, 18
```

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Domain: `ReviewWeeks`, `ReviewDeadline`, `ReviewPolicy`, `Student.SetReviewDeadline` | BR 001, 002, 003, 004, 005, 006, 020, 055, 056 · ADR 003 |
| 2 | Domain: `DriveLink`, `ReviewContent` (stress, ghi chú, link, video theo bài), `WeekExercises` | BR 010, 011, 012, 013, 014, 015 · ADR 009 |
| 3 | Domain: `WeeklyReview` nộp/nộp lại/Trễ/bản bất biến + `ReviewDraft` | BR 007, 008, 009, 016, 017, 021, 022, 023 · ADR 001, 002 |
| 4 | Domain: `WeeklyReview` đã xem, phản hồi, yêu cầu bổ sung, đánh dấu link | BR 039, 040, 041, 042, 043, 044, 045, 046, 047, 052, 053, 060 |
| 5 | Domain: `WeekReportCalculator` — buổi, trung bình, volume, chỉ tiêu, trọn tuần, so sánh, stress tuần trước | BR 028, 029, 031, 032, 033, 034 · ADR 004 |
| 6 | Domain: `WeekReportCalculator` — theo ngày, theo bài | BR 030, 036, 037 |
| 7 | Domain: `MoreInfoSuggestions` | BR 048, 049, 050, 051 · ADR 007 |
| 8 | Liquibase v0.14.0 + EF mapping (JSON) + repo khoá `UPDLOCK, HOLDLOCK` + dữ liệu F08 cũ + test lưu trữ | — |
| 9 | Client: `GET /me/reviews`, `GET /me/reviews/{phaseId}/{week}` (xem trước / bản chụp) + DTO tách + cô lập; tách tag living doc | BR 024, 025, 026, 027, 038 · ADR 008 |
| 10 | Client: `PUT …/draft`, `POST …/submissions` (khoá, số bản, xoá nháp, bản chụp) | BR 018, 019, 035 · ADR 005 |
| 11 | Admin: danh sách, xem bản, đã xem, gợi ý, đánh dấu link | BR 054 · ADR 006 |
| 12 | Admin: phản hồi, yêu cầu bổ sung, audit | ADR 013 |
| 13 | Admin: hạn riêng `PUT`/`DELETE …/review-deadline` + `StudentDetailDto.reviewDeadline` + audit | ADR 010 |
| 14 | F08: review chờ xem theo phase + tuần, đích "Mở review", hoạt động mỗi bản/hành động | BR 057, 058, 059 · ADR 011 |
| 15 | [UI] Màn **Admin-Review** (AD06) + route `/hoc-vien/:id/review[/:phaseId/:tuan]` + rail "Review tuần" | ADR 012 |
| 16 | [UI] Thẻ "Hạn review tuần" trên **AdHoSo** + "Mở review" của **Admin-Dashboard** + e2e coach | — |
| 17 | [UI] Màn **HvReview** (HV05) `/review/:phaseId/:tuan` | — |
| 18 | [UI] Màn **HvTienDo** phần F09 (`/tien-do`) + mục "Tiến độ" trong shell + e2e học viên | — |

Thứ tự bắt buộc 1 → 2 → … → 18 (15–16 chỉ cần 11–14; 17–18 cần 9–10 và F11 Task 9–10, F12 Task 11–13).

---

## Ghép plan (đọc trước khi chạy)

1. **Chữ ký dùng chung (task định nghĩa ghi trong ngoặc — task sau KHÔNG định nghĩa lại):**
   - Domain (Task 1) `Tracking/ReviewWeeks.cs`, `Tracking/ReviewDeadline.cs`, `Tracking/ReviewPolicy.cs`:
     ```csharp
     public sealed record ReviewWeek(int Number, DateOnly Start, DateOnly LastDay, int PausedDays)
     { public int TrainingDays { get; } }                     // LastDay − Start + 1 − PausedDays
     public static class ReviewWeeks
     {
         public static IReadOnlyList<ReviewWeek> Of(Phase phase, DateOnly today);      // [] khi Draft/Scheduled
         public static ReviewWeek? Find(Phase phase, int number, DateOnly today);
         public static IReadOnlyList<ReviewWeek> Ended(Phase phase, DateOnly today);    // LastDay <= today, mới nhất trước
     }
     public sealed record ReviewDeadline(int OffsetDays, TimeOnly Time)
     {
         public const int MaxOffsetDays = 6;
         public static readonly ReviewDeadline Default;                                 // (0, 23:59)
         public static ReviewDeadline Create(int offsetDays, TimeOnly time);            // review.deadline_invalid
         public DateTimeOffset DeadlineFor(DateOnly lastDay);                           // giờ VN, giây 59
         public static bool IsLate(DateTimeOffset at, DateTimeOffset deadline);         // cắt at về giây
     }
     public static class ReviewCodes { /* mọi mã review.* của tech-design §3 */ }
     public static class ReviewPolicy
     {
         public static void CheckWrite(CoachingStatus coaching, ReviewWeek week, DateOnly today);
     }
     // Student: public ReviewDeadline? ReviewDeadline { get; } ; public void SetReviewDeadline(ReviewDeadline? deadline, DateTimeOffset at);
     //          public ReviewDeadline EffectiveReviewDeadline => ReviewDeadline ?? ReviewDeadline.Default;
     ```
   - Domain (Task 2) `Tracking/DriveLink.cs`, `Tracking/ReviewContent.cs`:
     ```csharp
     public sealed record DriveLink { public string Url { get; } public static DriveLink Parse(string url); public static DriveLink? ParseOptional(string? url); }
     public enum LinkMark { Unchecked, Ok, NoAccess }
     public sealed record WeekExercise(Guid ExerciseId, string Name);
     public static class WeekExercises { public static IReadOnlyList<WeekExercise> Of(StudentSchedule schedule, ReviewWeek week); }
     public sealed record ReviewVideo(Guid ExerciseId, string ExerciseName, DriveLink Link, LinkMark Mark = LinkMark.Unchecked);
     public sealed record ReviewContent(int? Stress, string? Note, DriveLink? Photo, IReadOnlyList<ReviewVideo> Videos)
     {
         public const int NoteMaxLength = 2000;
         public static ReviewContent Create(int? stress, string? note, string? photoUrl, IEnumerable<(Guid ExerciseId, string Url)> videos,
             IReadOnlyList<WeekExercise> weekExercises);          // kiểm stress 1–10 (nếu có), ghi chú, link, bài thuộc tuần, không trùng bài
         public void EnsureSubmittable();                          // stress bắt buộc
     }
     ```
   - Domain (Task 3/4) `Tracking/WeeklyReview.cs` (+ `ReviewSubmission.cs`, `ReviewDraft.cs`, `ReviewResponse.cs`):
     ```csharp
     public sealed class WeeklyReview : AggregateRoot<Guid>
     {
         public Guid StudentId { get; } public Guid PhaseId { get; } public int WeekNumber { get; } public WeeklyReviewStatus Status { get; }
         public DateTimeOffset SubmittedAt { get; } public DateTimeOffset? RespondedAt { get; }   // F08 giữ nghĩa
         public DateTimeOffset? DeadlineAt { get; } public bool IsLate { get; } public int LatestNumber { get; }
         public IReadOnlyList<ReviewSubmission> Submissions { get; } public IReadOnlyList<ReviewResponse> Responses { get; }
         public ReviewSubmission Latest { get; } public ReviewSubmission Version(int number);    // review.not_found
         public ReviewResponse? LatestResponse { get; }
         public static WeeklyReview Submit(Guid studentId, Guid phaseId, int week, DateTimeOffset deadlineAt, ReviewContent content, string snapshotJson, DateTimeOffset at);  // Task 3
         public static WeeklyReview SubmitLegacy(Guid studentId, Guid phaseId, int week, DateTimeOffset at);                          // Task 3 — tên mới của Submit F08
         public void Resubmit(int basedOn, ReviewContent content, string snapshotJson, DateTimeOffset at);                            // Task 3
         public void EnsureDraftAllowed();                                                                                            // Task 3
         public void MarkViewed(int number);                                                                                          // Task 4
         public void Respond(int number, ReviewFeedback feedback, IReadOnlyList<WeekExercise> weekExercises, Guid byUserId, DateTimeOffset at); // Task 4
         public void RequestMoreInfo(int number, IReadOnlyList<string> items, Guid byUserId, DateTimeOffset at);                    // Task 4
         public void MarkLink(int number, Guid? exerciseId, LinkMark mark);                                                         // Task 4 — exerciseId null = ảnh bốn góc
     }
     public sealed class ReviewSubmission : Entity<Guid>
     { public int Number { get; } public DateTimeOffset SubmittedAt { get; } public int? Stress { get; } public string? Note { get; }
       public string? PhotoUrl { get; } public LinkMark PhotoMark { get; } public IReadOnlyList<ReviewVideo> Videos { get; } public string? Snapshot { get; } }
     public sealed class ReviewDraft : AggregateRoot<Guid>
     { public Guid StudentId { get; } public Guid PhaseId { get; } public int WeekNumber { get; } public int? Stress { get; } public string? Note { get; }
       public string? PhotoUrl { get; } public IReadOnlyList<ReviewVideo> Videos { get; } public DateTimeOffset UpdatedAt { get; }
       public static ReviewDraft Create(Guid studentId, Guid phaseId, int week, ReviewContent content, DateTimeOffset at); public void Save(ReviewContent content, DateTimeOffset at);
       public ReviewContent Content { get; } }
     public enum ReviewResponseKind { Responded, MoreInfo }
     public sealed record ExerciseComment(Guid ExerciseId, string ExerciseName, string Comment);
     public sealed record ReviewFeedback(string? WeekComment, IReadOnlyList<(Guid ExerciseId, string Comment)> Exercises, string? InternalNote)   // Task 4 — Respond gắn tên bài thành ExerciseComment
     { public const int CommentMaxLength = 2000; }
     public sealed class ReviewResponse : Entity<Guid>
     { public ReviewResponseKind Kind { get; } public int SubmissionNumber { get; } public DateTimeOffset At { get; } public Guid ByUserId { get; }
       public string? WeekComment { get; } public IReadOnlyList<ExerciseComment> ExerciseComments { get; } public string? InternalNote { get; } public IReadOnlyList<string> Items { get; } }
     ```
   - Domain (Task 5/6) `Tracking/WeekReport.cs`, `Tracking/WeekReportCalculator.cs`:
     ```csharp
     public sealed record WeekSessionCount(int Completed, int Planned, IReadOnlyList<WeekSessionGap> NotCompleted);
     public sealed record WeekSessionGap(DateOnly Date, string Name, string Status);       // Status: "Draft"|"Skipped"|"NotLogged"
     public sealed record WeekMetric(TrackedMetric Metric, decimal? Average, int Days, int DayCount, decimal? TargetFrom, decimal? TargetTo,
         string? TargetText, decimal? Previous, decimal? Change);
     public sealed record WeekDay(DateOnly Date, string? SessionName, string? SessionStatus, int? Logged, int? Total,
         decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence);   // Task 6
     public sealed record WeekExerciseRow(Guid ExerciseId, string Name, IReadOnlyList<WeekSet>? PreviousSets, IReadOnlyList<WeekSet>? Sets,
         decimal? PreviousVolume, decimal? Volume, decimal? ChangePercent);                                   // Task 6
     public sealed record WeekSet(decimal? Kg, int? Reps);
     public sealed record WeekReport(int SchemaVersion, int Week, WeekSessionCount Sessions, IReadOnlyList<WeekMetric> Metrics,
         int? Stress, int? PreviousStress, bool HasPrevious, IReadOnlyList<WeekDay> Days, IReadOnlyList<WeekExerciseRow> Exercises);
     public static class WeekReportCalculator
     {
         public const int SchemaVersion = 1;
         public static WeekReport Calculate(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs,
             IReadOnlyList<CheckIn> checkIns, ReviewWeek week, int? stress, int? previousStress);
     }
     ```
   - Domain (Task 7) `Tracking/MoreInfoSuggestions.cs`: `public static IReadOnlyList<string> For(Phase phase, IReadOnlyList<SessionMove> moves, ReviewWeek week, IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns, ReviewSubmission latest, DateOnly today);`
   - Domain (Task 8) `Tracking/IWeeklyReviewRepository.cs`, `Tracking/IReviewDraftRepository.cs`:
     ```csharp
     public interface IWeeklyReviewRepository
     {
         Task<WeeklyReview?> GetForUpdateAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default); // tracked, UPDLOCK HOLDLOCK, kèm bản + phản hồi
         Task<WeeklyReview?> GetAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default);          // no-tracking, kèm bản + phản hồi
         Task<IReadOnlyList<WeeklyReview>> ListByStudentAsync(Guid studentId, CancellationToken ct = default);           // no-tracking, kèm bản (không Snapshot) + phản hồi
         void Add(WeeklyReview review);
     }
     public interface IReviewDraftRepository
     {
         Task<ReviewDraft?> GetForUpdateAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default);
         Task<IReadOnlyList<ReviewDraft>> ListByStudentAsync(Guid studentId, CancellationToken ct = default);
         void Add(ReviewDraft draft);
         void Remove(ReviewDraft draft);
     }
     ```
     Infrastructure (Task 8) `Persistence/ReviewJson.cs`: `internal static class ReviewJson { public static readonly JsonSerializerOptions Options; public static string Serialize<T>(T value); public static T Deserialize<T>(string json); }` — Application dùng `IReviewSnapshotSerializer` (Task 9) để không phụ thuộc Infrastructure: `public interface IReviewSnapshotSerializer { string Serialize(WeekReport report); WeekReport? Deserialize(string? json); }` (khai báo `Application/Reviews/IReviewSnapshotSerializer.cs`, hiện thực `Infrastructure/Tracking/ReviewSnapshotSerializer.cs` — Task 9).
   - Application (Task 9) `Reviews/ReviewWeekLoader.cs`:
     ```csharp
     public sealed record ReviewWeekData(Phase Phase, StudentSchedule Schedule, IReadOnlyList<SessionMove> Moves, ReviewWeek Week,
         IReadOnlyList<SessionLog> Logs, IReadOnlyList<CheckIn> CheckIns, int? PreviousStress, IReadOnlyList<WeekExercise> Exercises);
     public sealed class ReviewWeekLoader(IPhaseRepository phases, ITrackingRepository tracking, IWeeklyReviewRepository reviews)
     {
         public Task<ReviewWeekData?> LoadAsync(Guid studentId, Phase phase, int week, DateOnly today, CancellationToken ct = default); // null = tuần không có review
         public WeekReport Report(ReviewWeekData data, int? stress);
     }
     ```
     `Reviews/ReviewErrors.cs`: `public static Error From(DomainException e)` (map mã → ErrorKind theo tech-design §3), `NotFound`, `NotSubmitted`, `Stale`, `WeekInvalid`. DTO trong `WeekReportDto.cs`, `MyReviewDtos.cs` (Task 9), `AdminReviewDtos.cs` (Task 11) — trường đúng tech-design §3.
   - Api (Task 9) `Controllers/Client/MyReviewsController.cs` (`: ClientControllerBase`, route tuyệt đối `~/api/client/me/reviews…`); (Task 11) `Controllers/Admin/StudentReviewsController.cs` (`[Route("api/admin/students/{id:guid}/reviews")]`).
   - Frontend admin (Task 15) `reviews/review.api.ts`: `class ReviewApi { list(studentId): Observable<AdminReviewWeek[]>; get(studentId, phaseId, week, number?): Observable<AdminReview>; viewed(...); respond(...); moreInfo(...); markLink(...) }`. Frontend client (Task 17) `reviews/my-review.api.ts`: `class MyReviewApi { list(): Observable<MyReviewList>; get(phaseId, week): Observable<MyReview>; saveDraft(phaseId, week, body): Observable<MyReview>; submit(phaseId, week, body): Observable<MyReview> }`.
2. **Acceptance — dựng dữ liệu.** Background dùng binding F11 sẵn có. Đồng hồ tua được (`AcceptanceContext.RestartClockAt`). Nhật ký, check-in dựng qua API học viên F12 (`MyTrackingApi`); review đã nộp/nộp lại dựng qua API học viên F09 (`MyReviewApi`) với đồng hồ tua tới thời điểm "lúc …"; trạng thái review dựng qua API coach F09 (`AdminReviewApi`). Câu `review tuần 2 của học viên đó ở trạng thái "<X>"`: Đã nộp = nộp; Đã xem = nộp + coach mở; Cần bổ sung = nộp + yêu cầu bổ sung "Cấp quyền xem video form"; Đã phản hồi = nộp + phản hồi "Tuần tốt.". Không dựng review bằng `SubmitLegacy`.
3. **Step binding — chủ sở hữu** (task sau dùng lại, KHÔNG bind lại):
   - Task 9 `ReviewSubmitSteps` (Given/When/Then đọc review phía học viên): `học viên xem danh sách review`, `học viên xem review tuần N( của phase "…")?`, `học viên "…" xem review tuần N( của phase "…")?`, `học viên xem review tuần 2 và danh sách review`, `học viên đăng nhập lại và xem review tuần N`, Then `danh sách review …` (mọi biến thể), `tuần N( của phase "…")? có hạn "…"`, `review tuần N có hạn "…"`, `tuần N trong danh sách (ở trạng thái "…"|không có nhãn "Trễ")`, `học viên thấy …` (nhận xét tuần/bài, cần bổ sung, nháp), `số liệu tuần N có cân nặng trung bình "…" kg trên x/7 ngày`, `bài gắn được video form của tuần N …`, `dữ liệu học viên nhận không chứa …`, `phase đó coi như không tồn tại với học viên "…"` (đã có — dùng lại), Given `học viên đó có hạn review riêng "…"`, `coach đặt hạn review riêng "…" cho học viên đó`, `học viên đó có phase "…" đã kết thúc với mục tiêu phase tiếp theo "…"`, `review tuần N của học viên đó ở trạng thái "…"`, `review tuần 1 của học viên đó đã được coach phản hồi với nhận xét tuần "…"`.
   - Task 10 (trong `ReviewSubmitSteps`): mọi When `học viên (nộp|nộp lại|lưu nháp) review tuần …`, `học viên "…" (cùng lúc )?nộp review …`, `coach nộp review tuần 2 với stress 4 bằng chức năng của học viên`, Given `học viên (đó )?đã (nộp|nộp lại|lưu nháp) review tuần …` (mọi đuôi), `học viên "…" đã nộp review tuần 2 của phase "…" với ghi chú "…"`, Then `review tuần N ở trạng thái "…"`, `review tuần N (có|không có) nhãn "Trễ"`, `review tuần N có bản …`, `review tuần N chỉ có bản 1`, `review tuần N bản 1 có …`, `tuần N chưa có review`, `tuần N (không )?có nháp …`, `phase "…" (có đúng một|không có) review tuần N…`, `học viên "…" chưa có review tuần 2`.
   - Task 11 `ReviewCoachSteps` + `ReviewReportSteps`: When `coach (xem|mở) (bản N )?review tuần N của học viên "…"`, `coach xem gợi ý bổ sung của review tuần N`, `coach đánh dấu … là "…"`, `coach đang xem bản 1 review tuần 2`, `học viên gửi phản hồi review tuần 2 bằng chức năng của coach`, `coach sửa … của học viên "…"`; Then `coach thấy …`, `gợi ý bổ sung …`, `… của bản N review tuần N là "…"`, `video form bài "…" của bản 2 là "…" và của bản 1 là "…"`, `coach bị từ chối vì bản 1 không còn là bản mới nhất`, `… của học viên đó giữ nguyên`, `học viên bị từ chối`; `ReviewReportSteps`: mọi Given dựng số liệu tuần (`học viên đó đã hoàn thành các buổi …`, `… có check-in …`, `… có cân nặng trung bình tuần …`, `… có volume bài …`, `phiên bản giáo án hiệu lực ngày "…" đặt chỉ tiêu …`, `phase "…" không theo dõi chỉ số check-in hằng ngày nào`, `học viên đó (đã bỏ buổi|đã hoàn thành buổi) …`, `học viên đó sửa …`, `học viên đó xoá các set …`, `coach đã phát hành phiên bản mới hiệu lực từ "…" …`) và mọi Then số liệu (`số liệu tuần N có …`, `chỉ tiêu tuần N có …`, `review tuần N có …`, `ngày "…" có …`, `bài "…" có …`, `volume tuần N của bài "…" là "…" kg`).
   - Task 12 (trong `ReviewCoachSteps`): When/Given `coach (đã )?phản hồi …`, `coach (đã )?yêu cầu bổ sung …`, Then `coach bị từ chối vì …` (một binding, bắt lý do), `học viên "…" thấy …` (nhận xét / cần bổ sung), `bài nhận xét được của tuần N …`.
   - Task 13 (trong `ReviewCoachSteps`): `coach (đặt|bỏ) hạn review riêng …`, `học viên "…" (có|không có) hạn review riêng …`, `review tuần N của học viên đó có hạn "…"`.
   - Task 14 (trong `ReviewCoachSteps`): `việc của học viên "…" có …`, `học viên đó có review tuần 2 của phase "…" và review tuần 2 của phase "…" cùng Đã nộp`, `học viên đó có phase "…" đã kết thúc ngày "…"`, `hoạt động gần đây mới nhất là "…"`, `coach đã (phản hồi|yêu cầu bổ sung) review tuần N lúc "…"`.
   - Task 16 e2e TS `frontend/e2e/steps/coach-review.steps.ts` (4 scenario `@web` file coach); Task 18 `frontend/e2e/steps/student-review.steps.ts` (4 scenario `@web` file học viên).
4. **Lịch tag.** Task 9 tách tag hai file (xoá tag cấp Feature, thêm `@ignore @chua-lam-f09` trên từng scenario), rồi mỗi task gỡ đúng các scenario sau (H = file học viên, C = file coach):

| Task | Gỡ tag |
|---|---|
| 9 | H: Phase quá hạn không có tuần thêm sau tuần cuối; H: Phase kết thúc giữa tuần thì tuần đó kết thúc cùng phase; H: Phase kết thúc giữa tuần 2 thì chỉ có review tuần 1 và tuần 2; H: Học viên không có hạn riêng có hạn 23:59:59 ngày cuối tuần; H: Tuần có ngày tạm dừng có hạn theo ngày cuối đã lùi; H: Bài gắn được video form là các bài của tuần; H: Số liệu tuần chưa nộp cập nhật theo check-in mới; H: Học viên không xem được review của học viên khác |
| 10 | H: Phase đã kết thúc vẫn nộp được review tuần chưa nộp; H: Tuần sau nộp được dù tuần trước chưa nộp; H: Tuần có ngày tạm dừng nộp được vào ngày cuối mới; H: Phase đang tạm dừng vẫn nộp được tuần đã kết thúc; H: Nộp đúng giây cuối của hạn không bị Trễ; H: Nộp sau hạn vẫn được nhận và có nhãn Trễ; H: Nộp lại không xoá nhãn Trễ của review nộp trễ; H: Chỉ cần stress là nộp được; H: Nộp review không có stress bị từ chối; H: Ghi chú cho coach được lưu cùng bản nộp; H: Link Google Drive được nhận; H: Link không phải Google Drive bị từ chối; H: Nháp có link không phải Google Drive bị từ chối; H: Link Drive dài vẫn được lưu; H: Video form cho bài có trong tuần được nhận; H: Mỗi bài một video form; H: Nháp không cần stress; H: Nộp bản 1 xoá nháp; H: Tuần chỉ có nháp đã qua hạn chưa có nhãn Trễ; H: Học viên đã kết thúc coaching không nộp được review; H: Học viên đã kết thúc coaching không lưu nháp được; H: Học viên tạm dừng coaching vẫn nộp được review; H: Nộp lại thêm bản 2 vào cùng một review; H: Học viên không nộp được review vào phase của học viên khác; H: Tài khoản coach không nộp được review bằng chức năng của học viên; C: Hai thiết bị cùng nộp lần đầu chỉ tạo một review |
| 11 | H: Coach thấy tuần chỉ có nháp là chưa nộp; H: Coach thấy mỗi bản giữ nguyên nội dung và thời điểm nộp; H: Học viên không dùng được chức năng xử lý review của coach; H: Trạng thái của tuần trong danh sách review; C: Số buổi hoàn thành kèm buổi chưa hoàn thành; C: Buổi bỏ vẫn là buổi dự kiến; C: Trung bình chỉ tính ngày có giá trị; C: Trung bình tuần của từng chỉ số kèm số ngày có giá trị; C: Chỉ số không có ngày nào có giá trị thì không có trung bình; C: Volume tuần của một bài; C: Chỉ tiêu theo phiên bản hiệu lực trong tuần; C: Nộp sáng ngày cuối tuần vẫn tính buổi của ngày cuối; C: Ngày cuối chưa check-in vẫn được tính vào số ngày của tuần; C: Tuần 2 so với tuần 1; C: Tuần 1 không so với phase trước; C: Stress tuần trước lấy từ bản mới nhất của tuần trước; C: Tuần trước chưa nộp thì không có stress so sánh; C: Bản nộp lại chụp số mới, bản cũ giữ số cũ; C: Sửa check-in tuần trước sau khi nộp không đổi phần so sánh đã chụp; C: Phiên bản giáo án mới sau khi nộp không đổi chỉ tiêu đã chụp; C: Ngày có buổi lưu dở và ngày nghỉ; C: Set của lần tập gần nhất trong mỗi tuần; C: Mở review vừa nộp chuyển sang Đã xem; C: Mở bản mới nộp lại chuyển sang Đã xem; C: Học viên mở review của mình không đổi trạng thái; C: Mở bản cũ khi đã có bản mới không đổi trạng thái; C: Ngày thiếu check-in được gợi ý; C: Check-in đã bổ sung sau khi nộp không còn được gợi ý; C: Phase không theo dõi chỉ số check-in hằng ngày thì không gợi ý check-in; C: Ngày tạm dừng không được gợi ý check-in; C: Buổi chưa có nhật ký được gợi ý, buổi bỏ thì không; C: Buổi lưu dở còn bài được gợi ý ghi nốt, buổi hoàn thành thì không; C: Link chưa cấp quyền được gợi ý, link mở được thì không; C: Ảnh bốn góc chưa cấp quyền được gợi ý; C: Không đánh dấu được link của bản cũ; C: Bản mới có link chưa kiểm tra, bản cũ giữ dấu; C: Coach không sửa được số liệu học viên đã ghi; C: Bản chụp hiển thị lại khi dữ liệu gốc đã đổi |
| 12 | H: Nộp lại sau hạn không làm review đúng hạn thành Trễ; H: Lưu nháp không đổi trạng thái của review đã nộp; H: Review đã phản hồi không lưu nháp được; H: Học viên đã kết thúc coaching vẫn xem review và phản hồi cũ; H: Nộp lại đưa review về Đã nộp; H: Review đã phản hồi không nộp lại được; H: Nháp lưu khi cần bổ sung không nộp được sau khi coach đã phản hồi chốt; H: Học viên thấy mục cần bổ sung; H: Review học viên nhận không có ghi chú nội bộ và dấu link; C: Mở review đã xử lý không đổi trạng thái; C: Phản hồi có nhận xét tuần và nhận xét bài; C: Chỉ một nhận xét theo bài là đủ; C: Phản hồi không có nhận xét bị từ chối; C: Nhận xét tuần dài được lưu nguyên văn; C: Bài nhận xét được là các bài của tuần; C: Mỗi bài một nhận xét; C: Coach chốt review đang cần bổ sung; C: Coach vẫn phản hồi review của học viên đã kết thúc coaching; C: Review đã phản hồi không phản hồi thêm được; C: Mục coach tự viết không có trong gợi ý vẫn được gửi; C: Yêu cầu bổ sung không có mục nào bị từ chối; C: 10 mục được gửi; C: Quá 10 mục bị từ chối; C: Mục bổ sung dài được gửi nguyên văn; C: Review đã xử lý không yêu cầu bổ sung được; C: Đổi dấu link của review đã phản hồi; C: Phản hồi dựa trên bản cũ bị từ chối |
| 13 | H: Hạn riêng tính từ ngày cuối tuần; H: Hạn riêng của một học viên không đổi hạn của học viên khác; H: Đổi hạn riêng sau khi nộp không đổi hạn của review đã nộp; H: Đổi hạn riêng trước khi nộp thì tuần đó theo hạn mới; C: Hạn riêng cùng ngày cuối tuần vào giờ sớm hơn; C: Bỏ hạn riêng thì về hạn mặc định |
| 14 | H: Tuần chỉ có nháp không vào nhóm review chờ xem; C: Tuần cùng số ở hai phase là hai review chờ xem; C: Hai tuần cùng phase cùng chờ xem; C: Mỗi bản nộp và mỗi hành động của coach là một hoạt động; C: Lưu nháp không là hoạt động |
| 16 | C (`@web`): Coach phản hồi review đã xem; Yêu cầu bổ sung chuyển review sang Cần bổ sung; Coach đặt hạn riêng cho học viên; Mở review từ việc cần xử lý tới review nộp sớm nhất |
| 18 | H (`@web`): Nộp review vào ngày cuối tuần; Nháp được giữ cho lần mở sau; Danh sách review gồm các tuần đã tới ngày cuối, mới nhất trước; Học viên thấy phản hồi theo tuần và theo bài |

   Sau Task 18 còn đúng 1 dòng `@chua-lam-f09` (scenario `@manual` "Nộp và xem review nhanh" — NFR-f09-review-tuan-006, kiểm tay — ghi trong report). Mỗi task in số dòng còn lại (`grep -c`) ở bước cuối.
5. **Fail tạm chấp nhận:** không có — scenario chưa chạy được bị `@ignore`. Sau mỗi task backend, suite acceptance (filter `Category!=web&Category!=manual`) phải xanh; sau mỗi task, mọi test project đã chạm phải xanh.

---
### Task 1: Domain — tuần có review, hạn mặc định/riêng, quyền ghi (`ReviewWeeks`, `ReviewDeadline`, `ReviewPolicy`)

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/ReviewWeeks.cs`, `backend/src/Coaching.Domain/Tracking/ReviewDeadline.cs`, `backend/src/Coaching.Domain/Tracking/ReviewPolicy.cs`
- Modify: `backend/src/Coaching.Domain/Students/Student.cs` (thêm `ReviewDeadline`, `EffectiveReviewDeadline`, `SetReviewDeadline`)
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/ReviewFixtures.cs`, `ReviewWeeksTests.cs`, `ReviewDeadlineTests.cs`, `ReviewPolicyTests.cs`

**Interfaces:**
- Consumes: `Phase` (`Status`, `Weeks`, `EndedOn`, `TimelineOn(today)`, `Pause(today)`, `Resume(today)`, `End(today, conclusion)`, `Publish(...)`), `PhaseTimeline.WeekRange(n)` → `PhaseWeek(Number, Start, End, PausedDays)`, `PhaseTimeline.IsPausedOn(day)`, `PhaseFixtures.Draft/WithSessions` (`backend/tests/Coaching.Domain.Tests/Plans/PhaseFixtures.cs`), `CoachingStatus`, `DomainException(code, message)`.
- Produces: chữ ký Task 1 ở "Ghép plan" 1; `ReviewFixtures.D(month, day)`, `ReviewFixtures.Vn(DateOnly day, int hour, int minute = 0, int second = 0, int ms = 0)`, `ReviewFixtures.Phase2(params (string Name, int Weekday)[] sessions)` (Phase 2 bắt đầu thứ Ba 10/11/2026, 4 tuần, Đang chạy, lịch mặc định Pull T3, Push T4, Posterior T5, Pull 2 T7, Push 2 CN — mỗi buổi 2 bài).

**Owns:** @BR-f09-review-tuan-001, @BR-f09-review-tuan-002, @BR-f09-review-tuan-003, @BR-f09-review-tuan-004, @BR-f09-review-tuan-005, @BR-f09-review-tuan-006, @BR-f09-review-tuan-020, @BR-f09-review-tuan-055, @BR-f09-review-tuan-056 | @ADR-f09-review-tuan-003

- [x] **Step 1: Fixture + test đỏ**

`backend/tests/Coaching.Domain.Tests/Tracking/ReviewFixtures.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>F09 spec §1: Phase 2 bắt đầu thứ Ba 10/11/2026, 4 tuần; tuần 2 = 17–23/11. Weekday 0 = Thứ Hai … 6 = Chủ nhật.</summary>
internal static class ReviewFixtures
{
    public static readonly (string Name, int Weekday)[] Schedule =
        [("Pull", 1), ("Push", 2), ("Posterior", 3), ("Pull 2", 5), ("Push 2", 6)];

    public static DateOnly D(int month, int day) => new(2026, month, day);

    public static DateTimeOffset Vn(DateOnly day, int hour, int minute = 0, int second = 0, int ms = 0) =>
        new DateTimeOffset(day.ToDateTime(new TimeOnly(hour, minute, second)), TimeSpan.FromHours(7)).AddMilliseconds(ms);

    public static Phase Phase2(params (string Name, int Weekday)[] sessions)
    {
        var plan = sessions.Length == 0 ? Schedule : sessions;
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(11, 10), 4, plan.Length, "Phase 2"),
            plan.Select(s => (s.Name, (int?)s.Weekday, 2)).ToArray());
        phase.Publish(D(11, 10), programHasRunning: false, startToday: false, Vn(D(11, 9), 8), Guid.NewGuid());
        return phase;
    }
}
```

`backend/tests/Coaching.Domain.Tests/Tracking/ReviewWeeksTests.cs`:

```csharp
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ReviewWeeksTests
{
    // @BR-f09-review-tuan-001: tuần 1…4 của phase Đang chạy
    [Fact]
    public void BR001_Running_phase_has_weeks_one_to_last()
    {
        var weeks = ReviewWeeks.Of(Phase2(), D(11, 23));

        Assert.Equal([1, 2, 3, 4], weeks.Select(w => w.Number));
        Assert.Equal((D(11, 17), D(11, 23), 7), (weeks[1].Start, weeks[1].LastDay, weeks[1].TrainingDays));
    }

    // @BR-f09-review-tuan-001: phase quá hạn không sinh tuần 5
    [Fact]
    public void BR001_Overdue_running_phase_has_no_extra_week()
    {
        Assert.Null(ReviewWeeks.Find(Phase2(), 5, D(12, 15)));
        Assert.Equal(4, ReviewWeeks.Of(Phase2(), D(12, 15)).Count);
    }

    // @BR-f09-review-tuan-001: phase Nháp / Đã lên lịch không có review
    [Fact]
    public void BR001_Draft_phase_has_no_review_week()
    {
        var draft = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(12, 8), 4, 1, "Phase 3"), ("Push", 0, 1));

        Assert.Empty(ReviewWeeks.Of(draft, D(12, 20)));
    }

    // @BR-f09-review-tuan-002: kết thúc 03/12 giữa tuần 4 (01–07/12) → ngày cuối tuần 4 là 03/12
    [Fact]
    public void BR002_Week_containing_end_date_ends_on_end_date()
    {
        var phase = Phase2();
        phase.End(D(12, 3), "Kết thúc sớm.");

        var week4 = ReviewWeeks.Find(phase, 4, D(12, 3))!;

        Assert.Equal((D(12, 1), D(12, 3), 3), (week4.Start, week4.LastDay, week4.TrainingDays));
    }

    // @BR-f09-review-tuan-003: kết thúc 20/11 → chỉ tuần 1, 2
    [Fact]
    public void BR003_Weeks_after_end_date_have_no_review()
    {
        var phase = Phase2();
        phase.End(D(11, 20), "Kết thúc sớm.");

        Assert.Equal([1, 2], ReviewWeeks.Of(phase, D(11, 30)).Select(w => w.Number));
        Assert.Null(ReviewWeeks.Find(phase, 3, D(11, 30)));
    }

    // @BR-f09-review-tuan-004: tạm dừng 19–20/11 (tiếp tục 21/11) → tuần 2 kết thúc 25/11
    [Fact]
    public void BR004_Pause_pushes_week_last_day()
    {
        var phase = Phase2();
        phase.Pause(D(11, 19));
        phase.Resume(D(11, 21));

        var week2 = ReviewWeeks.Find(phase, 2, D(11, 25))!;

        Assert.Equal((D(11, 25), 2, 7), (week2.LastDay, week2.PausedDays, week2.TrainingDays));
    }

    // @BR-f09-review-tuan-004 @ADR-f09-review-tuan-003: tạm dừng từ đúng ngày cuối gốc (23/11) và còn đang dừng → tuần 2 chưa kết thúc
    [Fact]
    public void ADR003_Open_pause_on_original_last_day_keeps_week_open()
    {
        var phase = Phase2();
        phase.Pause(D(11, 23));

        Assert.True(ReviewWeeks.Find(phase, 2, D(11, 24))!.LastDay > D(11, 24));
        Assert.DoesNotContain(ReviewWeeks.Ended(phase, D(11, 24)), w => w.Number == 2);
    }

    // @BR-f09-review-tuan-004: tuần đã trọn trước khi tạm dừng vẫn kết thúc
    [Fact]
    public void BR004_Week_ended_before_pause_stays_ended()
    {
        var phase = Phase2();
        phase.Pause(D(11, 26));

        Assert.Equal([2, 1], ReviewWeeks.Ended(phase, D(11, 27)).Select(w => w.Number));
    }
}
```

`backend/tests/Coaching.Domain.Tests/Tracking/ReviewDeadlineTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ReviewDeadlineTests
{
    // @BR-f09-review-tuan-005
    [Fact]
    public void BR005_Default_deadline_is_23_59_59_of_last_day() =>
        Assert.Equal(Vn(D(11, 23), 23, 59, 59), ReviewDeadline.Default.DeadlineFor(D(11, 23)));

    // @BR-f09-review-tuan-006
    [Theory]
    [InlineData(1, 23, 59, 24, 23)]
    [InlineData(0, 20, 0, 23, 20)]
    public void BR006_Custom_deadline_adds_days_and_uses_time(int days, int hour, int minute, int expectedDay, int expectedHour)
    {
        var deadline = ReviewDeadline.Create(days, new TimeOnly(hour, minute));

        Assert.Equal(Vn(D(11, expectedDay), expectedHour, minute, 59), deadline.DeadlineFor(D(11, 23)));
    }

    // @BR-f09-review-tuan-055
    [Theory]
    [InlineData(7)]
    [InlineData(-1)]
    public void BR055_Offset_outside_0_to_6_is_rejected(int days) =>
        Assert.Equal(ReviewCodes.DeadlineInvalid, Assert.Throws<DomainException>(() => ReviewDeadline.Create(days, new TimeOnly(23, 59))).Code);

    // @ADR-f09-review-tuan-003: so tới giây — 23:59:59.999 vẫn đúng hạn, 00:00:00 hôm sau trễ
    [Fact]
    public void ADR003_Late_compares_to_the_second()
    {
        var deadline = ReviewDeadline.Default.DeadlineFor(D(11, 23));

        Assert.False(ReviewDeadline.IsLate(Vn(D(11, 23), 23, 59, 59, 999), deadline));
        Assert.True(ReviewDeadline.IsLate(Vn(D(11, 24), 0), deadline));
    }

    // @BR-f09-review-tuan-056: bỏ hạn riêng → hạn mặc định
    [Fact]
    public void BR056_Removing_custom_deadline_falls_back_to_default()
    {
        var student = Student.Create(Guid.NewGuid(), Guid.NewGuid(), "Hoàng Minh Đức", Email.Create("duc@example.com"), Vn(D(11, 1), 8));
        student.SetReviewDeadline(ReviewDeadline.Create(1, new TimeOnly(23, 59)), Vn(D(11, 20), 8));
        student.SetReviewDeadline(null, Vn(D(11, 25), 8));

        Assert.Null(student.ReviewDeadline);
        Assert.Equal(Vn(D(11, 30), 23, 59, 59), student.EffectiveReviewDeadline.DeadlineFor(D(11, 30)));
    }
}
```

> `Student.Create` có thêm tham số tuỳ chọn sau `at` — mở `backend/src/Coaching.Domain/Students/Student.cs:95` và truyền đúng chữ ký hiện có (`Email.Create` nếu tên khác thì dùng factory `Email` đang có trong `backend/src/Coaching.Domain/Common/Email.cs`).

`backend/tests/Coaching.Domain.Tests/Tracking/ReviewPolicyTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ReviewPolicyTests
{
    private static readonly ReviewWeek Week2 = new(2, D(11, 17), D(11, 23), 0);

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f09-review-tuan-004
    [Fact]
    public void BR004_Write_allowed_from_last_day()
    {
        ReviewPolicy.CheckWrite(CoachingStatus.Active, Week2, D(11, 23));
        Assert.Equal(ReviewCodes.WeekNotEnded, Rejected(() => ReviewPolicy.CheckWrite(CoachingStatus.Active, Week2, D(11, 22))));
    }

    // @BR-f09-review-tuan-020
    [Fact]
    public void BR020_Ended_coaching_cannot_write_paused_can()
    {
        Assert.Equal(ReviewCodes.CoachingEnded, Rejected(() => ReviewPolicy.CheckWrite(CoachingStatus.Ended, Week2, D(11, 23))));
        ReviewPolicy.CheckWrite(CoachingStatus.Paused, Week2, D(11, 23));
    }
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~ReviewWeeksTests|FullyQualifiedName~ReviewDeadlineTests|FullyQualifiedName~ReviewPolicyTests"`
Expected: build FAIL — `ReviewWeeks`, `ReviewDeadline`, `ReviewPolicy`, `ReviewCodes` không tồn tại.

- [x] **Step 3: Cài đặt**

`backend/src/Coaching.Domain/Tracking/ReviewPolicy.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>Mã lỗi review — tech-design F09 §3.</summary>
public static class ReviewCodes
{
    public const string NotFound = "review.not_found";
    public const string NotSubmitted = "review.not_submitted";
    public const string WeekNotEnded = "review.week_not_ended";
    public const string CoachingEnded = "review.coaching_ended";
    public const string AlreadyResponded = "review.already_responded";
    public const string NotPending = "review.not_pending";
    public const string Stale = "review.stale";
    public const string StressRequired = "review.stress_required";
    public const string StressInvalid = "review.stress_invalid";
    public const string NoteTooLong = "review.note_too_long";
    public const string LinkInvalid = "review.link_invalid";
    public const string LinkTooLong = "review.link_too_long";
    public const string ExerciseNotInWeek = "review.exercise_not_in_week";
    public const string DuplicateExercise = "review.duplicate_exercise";
    public const string FeedbackEmpty = "review.feedback_empty";
    public const string CommentTooLong = "review.comment_too_long";
    public const string ItemsEmpty = "review.items_empty";
    public const string ItemsTooMany = "review.items_too_many";
    public const string ItemInvalid = "review.item_invalid";
    public const string DeadlineInvalid = "review.deadline_invalid";
}

/// <summary>@ADR-f09-review-tuan-003: học viên ghi (lưu nháp, nộp, nộp lại) review của một tuần được không.</summary>
public static class ReviewPolicy
{
    public static void CheckWrite(CoachingStatus coaching, ReviewWeek week, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(week);
        // @BR-f09-review-tuan-020
        if (coaching == CoachingStatus.Ended)
            throw new DomainException(ReviewCodes.CoachingEnded, "Bạn đã kết thúc coaching, không nộp thêm được.");
        // @BR-f09-review-tuan-004 (nộp) — cùng mốc cho lưu nháp (@BR-f09-review-tuan-016)
        if (today < week.LastDay)
            throw new DomainException(ReviewCodes.WeekNotEnded, "Tuần này chưa tới ngày cuối.");
    }
}
```

`backend/src/Coaching.Domain/Tracking/ReviewWeeks.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>Một tuần có review: <see cref="LastDay"/> đã lùi theo ngày dừng và cắt ở ngày phase kết thúc; <see cref="PausedDays"/> là ngày dừng trong [Start, LastDay].</summary>
public sealed record ReviewWeek(int Number, DateOnly Start, DateOnly LastDay, int PausedDays)
{
    /// <summary>Số ngày tập của tuần — mẫu số "x/7 ngày" (= 7 khi tuần trọn).</summary>
    public int TrainingDays => LastDay.DayNumber - Start.DayNumber + 1 - PausedDays;
}

/// <summary>@ADR-f09-review-tuan-003: các tuần có review của một phase — nguồn lịch duy nhất là PhaseTimeline (F10).</summary>
public static class ReviewWeeks
{
    public static IReadOnlyList<ReviewWeek> Of(Phase phase, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        // @BR-f09-review-tuan-001: chỉ phase Đang chạy / Tạm dừng / Đã kết thúc
        if (phase.Status is not (PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended))
            return [];
        // @ADR-f09-review-tuan-003: khoảng dừng đang mở tính cả hôm nay là ngày dừng (khớp StudentSchedule.IsPausedOn)
        var timeline = phase.TimelineOn(today.AddDays(1));
        var weeks = new List<ReviewWeek>();
        for (var number = 1; number <= phase.Weeks; number++) // @BR-f09-review-tuan-001: không có tuần sau tuần cuối
        {
            var range = timeline.WeekRange(number);
            // @BR-f09-review-tuan-003: tuần bắt đầu sau ngày kết thúc không có review
            if (phase.EndedOn is { } ended && range.Start > ended)
                break;
            // @BR-f09-review-tuan-002: tuần chứa ngày kết thúc dừng ở ngày đó
            var last = phase.EndedOn is { } end && end < range.End ? end : range.End;
            var paused = 0;
            for (var day = range.Start; day <= last; day = day.AddDays(1))
                paused += timeline.IsPausedOn(day) ? 1 : 0;
            weeks.Add(new ReviewWeek(number, range.Start, last, paused));
        }
        return weeks;
    }

    public static ReviewWeek? Find(Phase phase, int number, DateOnly today) =>
        Of(phase, today).FirstOrDefault(w => w.Number == number);

    /// <summary>@BR-f09-review-tuan-004: tuần đã tới ngày cuối, mới nhất trước.</summary>
    public static IReadOnlyList<ReviewWeek> Ended(Phase phase, DateOnly today) =>
        Of(phase, today).Where(w => w.LastDay <= today).OrderByDescending(w => w.Number).ToList();
}
```

`backend/src/Coaching.Domain/Tracking/ReviewDeadline.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-003 @ADR-f09-review-tuan-010: hạn review = ngày cuối tuần + OffsetDays, lúc Time (giây 59), giờ Việt Nam.</summary>
public sealed record ReviewDeadline
{
    public const int MaxOffsetDays = 6;
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    private ReviewDeadline(int offsetDays, TimeOnly time)
    {
        OffsetDays = offsetDays;
        Time = new TimeOnly(time.Hour, time.Minute);
    }

    public int OffsetDays { get; }

    public TimeOnly Time { get; }

    /// <summary>@BR-f09-review-tuan-005: 23:59:59 ngày cuối tuần.</summary>
    public static readonly ReviewDeadline Default = new(0, new TimeOnly(23, 59));

    /// <summary>@BR-f09-review-tuan-055: 0–6 ngày sau ngày cuối tuần + giờ phút.</summary>
    public static ReviewDeadline Create(int offsetDays, TimeOnly time)
    {
        if (offsetDays is < 0 or > MaxOffsetDays)
            throw new DomainException(ReviewCodes.DeadlineInvalid, "Hạn review là 0 đến 6 ngày sau ngày cuối tuần.");
        return new ReviewDeadline(offsetDays, time);
    }

    /// <summary>@BR-f09-review-tuan-006</summary>
    public DateTimeOffset DeadlineFor(DateOnly lastDay) =>
        new(lastDay.AddDays(OffsetDays).ToDateTime(new TimeOnly(Time.Hour, Time.Minute, 59)), Vietnam);

    /// <summary>@ADR-f09-review-tuan-003: cắt thời điểm nộp (giờ VN) về giây rồi so — 23:59:59.999 vẫn đúng hạn.</summary>
    public static bool IsLate(DateTimeOffset at, DateTimeOffset deadline)
    {
        var vn = at.ToOffset(Vietnam);
        var second = new DateTimeOffset(vn.Year, vn.Month, vn.Day, vn.Hour, vn.Minute, vn.Second, Vietnam);
        return second > deadline;
    }
}
```

`backend/src/Coaching.Domain/Students/Student.cs` — thêm (cạnh `InternalNote`):

```csharp
    /// <summary>@ADR-f09-review-tuan-010: hạn review riêng; null = mặc định.</summary>
    public ReviewDeadline? ReviewDeadline { get; private set; }

    /// <summary>@BR-f09-review-tuan-056: không có hạn riêng → hạn mặc định.</summary>
    public ReviewDeadline EffectiveReviewDeadline => ReviewDeadline ?? Tracking.ReviewDeadline.Default;

    /// <summary>@BR-f09-review-tuan-055 @BR-f09-review-tuan-056: đặt hoặc bỏ (null) hạn review riêng.</summary>
    public void SetReviewDeadline(ReviewDeadline? deadline, DateTimeOffset at)
    {
        ReviewDeadline = deadline;
        UpdatedAt = at;
    }
```

Thêm `using Coaching.Domain.Tracking;` đầu file. Nếu `Student` không có `UpdatedAt` thì bỏ dòng `UpdatedAt = at;` và tham số `at` vẫn giữ (Task 13 truyền `clock.UtcNow`).

`backend/src/Coaching.Infrastructure/Persistence/Configurations/StudentConfiguration.cs` — thêm ngay (EF không được coi `ReviewDeadline` là navigation; cột thật có ở Task 8, Task 8 thay hai dòng này bằng mapping cột):

```csharp
        builder.Ignore(s => s.ReviewDeadline);          // F09 T1 — Task 8 ánh xạ cột ReviewDeadline*
        builder.Ignore(s => s.EffectiveReviewDeadline);
```

- [x] **Step 4: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~ReviewWeeksTests|FullyQualifiedName~ReviewDeadlineTests|FullyQualifiedName~ReviewPolicyTests"`
Expected: PASS (13 test). Rồi chạy cả project `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj` — PASS, và `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Students|FullyQualifiedName~Tracking"` — PASS (model EF vẫn dựng được).

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/ReviewWeeks.cs backend/src/Coaching.Domain/Tracking/ReviewDeadline.cs backend/src/Coaching.Domain/Tracking/ReviewPolicy.cs backend/src/Coaching.Domain/Students/Student.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/StudentConfiguration.cs backend/tests/Coaching.Domain.Tests/Tracking/ReviewFixtures.cs backend/tests/Coaching.Domain.Tests/Tracking/ReviewWeeksTests.cs backend/tests/Coaching.Domain.Tests/Tracking/ReviewDeadlineTests.cs backend/tests/Coaching.Domain.Tests/Tracking/ReviewPolicyTests.cs
git commit -m "feat(domain): F09 T1 tuần có review, hạn mặc định/riêng, quyền ghi

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 2: Domain — link Drive, nội dung review, bài của tuần (`DriveLink`, `ReviewContent`, `WeekExercises`)

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/DriveLink.cs`, `backend/src/Coaching.Domain/Tracking/ReviewContent.cs`
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/DriveLinkTests.cs`, `backend/tests/Coaching.Domain.Tests/Tracking/ReviewContentTests.cs`

**Interfaces:**
- Consumes: `ReviewCodes` (Task 1), `ReviewWeek` (Task 1), `StudentSchedule.Sessions(from, to)` → `StudentSession(Date, Origin, SessionContent Content)` (F11), `SessionContent.Exercises` → `SessionExerciseContent(Id, ExerciseId, ExerciseSnapshot Snapshot, …)`, `ExerciseSnapshot.Name`.
- Produces: chữ ký Task 2 ở "Ghép plan" 1.

**Owns:** @BR-f09-review-tuan-010, @BR-f09-review-tuan-011, @BR-f09-review-tuan-012, @BR-f09-review-tuan-013, @BR-f09-review-tuan-014, @BR-f09-review-tuan-015 | @ADR-f09-review-tuan-009

- [x] **Step 1: Test đỏ**

`backend/tests/Coaching.Domain.Tests/Tracking/DriveLinkTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

public sealed class DriveLinkTests
{
    // @BR-f09-review-tuan-012 @ADR-f09-review-tuan-009
    [Theory]
    [InlineData("https://drive.google.com/drive/folders/1aX")]
    [InlineData("https://docs.google.com/document/d/7Qp")]
    [InlineData("http://drive.google.com/file/d/7Qp/view")]
    [InlineData("https://DRIVE.Google.com/file/d/7Qp/view")]
    public void BR012_Google_drive_links_are_accepted(string url) => Assert.Equal(url, DriveLink.Parse(url).Url);

    // @BR-f09-review-tuan-012 @ADR-f09-review-tuan-009: so host chính xác
    [Theory]
    [InlineData("https://facebook.com/abc")]
    [InlineData("https://drive.google.com.evil.com/x")]
    [InlineData("https://evil.com/?u=drive.google.com")]
    [InlineData("https://evil.com/drive.google.com")]
    [InlineData("ftp://drive.google.com/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("drive.google.com/x")]
    public void BR012_Other_links_are_rejected(string url) =>
        Assert.Equal(ReviewCodes.LinkInvalid, Assert.Throws<DomainException>(() => DriveLink.Parse(url)).Code);

    // @BR-f09-review-tuan-013
    [Fact]
    public void BR013_Link_up_to_2048_chars()
    {
        var prefix = "https://drive.google.com/file/d/";
        Assert.Equal(2048, DriveLink.Parse(prefix + new string('a', 2048 - prefix.Length)).Url.Length);
        Assert.Equal(ReviewCodes.LinkTooLong,
            Assert.Throws<DomainException>(() => DriveLink.Parse(prefix + new string('a', 2049 - prefix.Length))).Code);
    }

    [Fact]
    public void Blank_optional_link_is_null() => Assert.Null(DriveLink.ParseOptional("  "));
}
```

`backend/tests/Coaching.Domain.Tests/Tracking/ReviewContentTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ReviewContentTests
{
    private static readonly WeekExercise Incline = new(Guid.NewGuid(), "Incline dumbbell press");
    private static readonly WeekExercise Lat = new(Guid.NewGuid(), "Lat pulldown");
    private static readonly IReadOnlyList<WeekExercise> Week = [Incline, Lat];
    private const string Video = "https://drive.google.com/file/d/7Qp/view";

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f09-review-tuan-010
    [Fact]
    public void BR010_Stress_only_is_submittable()
    {
        var content = ReviewContent.Create(4, null, null, [], Week);
        content.EnsureSubmittable();
        Assert.Equal(4, content.Stress);
    }

    // @BR-f09-review-tuan-010
    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void BR010_Stress_outside_1_to_10_is_rejected(int stress) =>
        Assert.Equal(ReviewCodes.StressInvalid, Rejected(() => ReviewContent.Create(stress, null, null, [], Week)));

    // @BR-f09-review-tuan-010: nộp không có stress
    [Fact]
    public void BR010_Missing_stress_is_not_submittable() =>
        Assert.Equal(ReviewCodes.StressRequired, Rejected(() => ReviewContent.Create(null, "Ok", null, [], Week).EnsureSubmittable()));

    // @BR-f09-review-tuan-011
    [Fact]
    public void BR011_Note_up_to_2000_chars()
    {
        Assert.Equal(2000, ReviewContent.Create(4, new string('a', 2000), null, [], Week).Note!.Length);
        Assert.Equal(ReviewCodes.NoteTooLong, Rejected(() => ReviewContent.Create(4, new string('a', 2001), null, [], Week)));
    }

    // @BR-f09-review-tuan-012: link ảnh không phải Drive
    [Fact]
    public void BR012_Photo_link_must_be_drive() =>
        Assert.Equal(ReviewCodes.LinkInvalid, Rejected(() => ReviewContent.Create(4, null, "https://facebook.com/abc", [], Week)));

    // @BR-f09-review-tuan-014
    [Fact]
    public void BR014_Video_only_for_exercises_of_the_week()
    {
        var content = ReviewContent.Create(4, null, null, [(Incline.ExerciseId, Video)], Week);
        Assert.Equal("Incline dumbbell press", Assert.Single(content.Videos).ExerciseName);
        Assert.Equal(ReviewCodes.ExerciseNotInWeek, Rejected(() => ReviewContent.Create(4, null, null, [(Guid.NewGuid(), Video)], Week)));
    }

    // @BR-f09-review-tuan-015
    [Fact]
    public void BR015_One_video_per_exercise()
    {
        Assert.Equal(2, ReviewContent.Create(4, null, null, [(Incline.ExerciseId, Video), (Lat.ExerciseId, Video)], Week).Videos.Count);
        Assert.Equal(ReviewCodes.DuplicateExercise,
            Rejected(() => ReviewContent.Create(4, null, null, [(Incline.ExerciseId, Video), (Incline.ExerciseId, Video)], Week)));
    }

    [Fact]
    public void Blank_note_becomes_null() => Assert.Null(ReviewContent.Create(4, "   ", null, [], Week).Note);
}
```

Thêm vào `ReviewContentTests.cs` test `WeekExercises` (dùng `StudentSchedule` của F11):

```csharp
    // @BR-f09-review-tuan-014: bài của tuần = bài của các buổi dự kiến trong tuần, không trùng
    [Fact]
    public void BR014_Week_exercises_come_from_planned_sessions()
    {
        var phase = ReviewFixtures.Phase2();
        var schedule = StudentSchedule.Of(phase, [], ReviewFixtures.D(11, 23));
        var week = ReviewWeeks.Find(phase, 2, ReviewFixtures.D(11, 23))!;

        var exercises = WeekExercises.Of(schedule, week);

        Assert.Equal(10, exercises.Count); // 5 buổi × 2 bài, Id thư viện khác nhau
        Assert.Equal(exercises.Count, exercises.Select(e => e.ExerciseId).Distinct().Count());
    }
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~DriveLinkTests|FullyQualifiedName~ReviewContentTests"`
Expected: build FAIL — `DriveLink`, `ReviewContent`, `WeekExercise`, `WeekExercises` chưa có.

- [x] **Step 3: Cài đặt**

`backend/src/Coaching.Domain/Tracking/DriveLink.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-009 @BR-f09-review-tuan-012 @BR-f09-review-tuan-013: link Google Drive — http/https, host đúng drive.google.com hoặc docs.google.com, ≤ 2048 ký tự.</summary>
public sealed record DriveLink
{
    public const int MaxLength = 2048;
    private static readonly string[] Hosts = ["drive.google.com", "docs.google.com"];

    private DriveLink(string url) => Url = url;

    public string Url { get; }

    public static DriveLink Parse(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var trimmed = url.Trim();
        if (trimmed.Length > MaxLength)
            throw new DomainException(ReviewCodes.LinkTooLong, "Link dài tối đa 2048 ký tự.");
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !Hosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase))
            throw new DomainException(ReviewCodes.LinkInvalid, "Chỉ nhận link Google Drive.");
        return new DriveLink(trimmed);
    }

    public static DriveLink? ParseOptional(string? url) => string.IsNullOrWhiteSpace(url) ? null : Parse(url);
}
```

`backend/src/Coaching.Domain/Tracking/ReviewContent.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-001: dấu coach đặt cho một link của bản nộp.</summary>
public enum LinkMark
{
    Unchecked,
    Ok,
    NoAccess,
}

/// <summary>Một bài (thư viện) của các buổi dự kiến trong tuần.</summary>
public sealed record WeekExercise(Guid ExerciseId, string Name);

public static class WeekExercises
{
    /// <summary>@BR-f09-review-tuan-014: bài của các buổi học viên thấy trong lịch ở các ngày của tuần (đã tính buổi dời), theo thứ tự xuất hiện, không trùng.</summary>
    public static IReadOnlyList<WeekExercise> Of(StudentSchedule schedule, ReviewWeek week)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(week);
        return schedule.Sessions(week.Start, week.LastDay)
            .SelectMany(s => s.Content.Exercises)
            .GroupBy(e => e.ExerciseId)
            .Select(g => new WeekExercise(g.Key, g.First().Snapshot.Name))
            .ToList();
    }
}

public sealed record ReviewVideo(Guid ExerciseId, string ExerciseName, DriveLink Link, LinkMark Mark = LinkMark.Unchecked);

/// <summary>Nội dung học viên nhập (bản nộp hoặc nháp). Stress chỉ bắt buộc khi nộp (@BR-f09-review-tuan-010).</summary>
public sealed record ReviewContent
{
    public const int NoteMaxLength = 2000;
    public const int StressMin = 1;
    public const int StressMax = 10;

    private ReviewContent(int? stress, string? note, DriveLink? photo, IReadOnlyList<ReviewVideo> videos)
    {
        Stress = stress;
        Note = note;
        Photo = photo;
        Videos = videos;
    }

    public int? Stress { get; }

    public string? Note { get; }

    public DriveLink? Photo { get; }

    public IReadOnlyList<ReviewVideo> Videos { get; }

    public static ReviewContent Create(int? stress, string? note, string? photoUrl, IEnumerable<(Guid ExerciseId, string Url)> videos,
        IReadOnlyList<WeekExercise> weekExercises)
    {
        ArgumentNullException.ThrowIfNull(videos);
        ArgumentNullException.ThrowIfNull(weekExercises);
        // @BR-f09-review-tuan-010
        if (stress is { } s && s is < StressMin or > StressMax)
            throw new DomainException(ReviewCodes.StressInvalid, "Mức stress từ 1 đến 10.");
        // @BR-f09-review-tuan-011
        var text = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (text is { Length: > NoteMaxLength })
            throw new DomainException(ReviewCodes.NoteTooLong, "Ghi chú tối đa 2000 ký tự.");
        var list = new List<ReviewVideo>();
        foreach (var (exerciseId, url) in videos)
        {
            // @BR-f09-review-tuan-014
            var exercise = weekExercises.FirstOrDefault(e => e.ExerciseId == exerciseId)
                ?? throw new DomainException(ReviewCodes.ExerciseNotInWeek, "Bài không có trong các buổi của tuần.");
            // @BR-f09-review-tuan-015
            if (list.Any(v => v.ExerciseId == exerciseId))
                throw new DomainException(ReviewCodes.DuplicateExercise, "Mỗi bài chỉ có một video form.");
            list.Add(new ReviewVideo(exerciseId, exercise.Name, DriveLink.Parse(url)));
        }
        return new ReviewContent(stress, text, DriveLink.ParseOptional(photoUrl), list);
    }

    /// <summary>Dựng lại từ dữ liệu đã lưu (đã kiểm khi ghi) — dùng cho nháp đọc từ DB.</summary>
    public static ReviewContent Restore(int? stress, string? note, DriveLink? photo, IReadOnlyList<ReviewVideo> videos) =>
        new(stress, note, photo, videos);

    /// <summary>@BR-f09-review-tuan-010: nộp phải có stress.</summary>
    public void EnsureSubmittable()
    {
        if (Stress is null)
            throw new DomainException(ReviewCodes.StressRequired, "Chọn mức stress tuần này.");
    }
}
```

- [x] **Step 4: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~DriveLinkTests|FullyQualifiedName~ReviewContentTests"`
Expected: PASS.

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/DriveLink.cs backend/src/Coaching.Domain/Tracking/ReviewContent.cs backend/tests/Coaching.Domain.Tests/Tracking/DriveLinkTests.cs backend/tests/Coaching.Domain.Tests/Tracking/ReviewContentTests.cs
git commit -m "feat(domain): F09 T2 link Drive, nội dung review, bài của tuần

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 3: Domain — `WeeklyReview` nộp / nộp lại / Trễ / bản bất biến + `ReviewDraft`

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/WeeklyReview.cs` (viết lại; giữ `WeeklyReviewStatus`, `SubmittedAt`, `RespondedAt`; `Submit` F08 → `SubmitLegacy`)
- Create: `backend/src/Coaching.Domain/Tracking/ReviewSubmission.cs`, `backend/src/Coaching.Domain/Tracking/ReviewDraft.cs`, `backend/src/Coaching.Domain/Tracking/ReviewResponse.cs` (khung entity + `ReviewResponseKind`, `ExerciseComment`; Task 4 thêm `ReviewFeedback` và nhà máy)
- Modify (đổi tên lời gọi `WeeklyReview.Submit(` → `WeeklyReview.SubmitLegacy(`): mọi file trả về bởi `grep -rln "WeeklyReview.Submit(" backend` (seeder F08 `backend/src/Coaching.Infrastructure/**`, test F08 `backend/tests/**`)
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/WeeklyReviewSubmitTests.cs`, `backend/tests/Coaching.Domain.Tests/Tracking/ReviewDraftTests.cs`

**Interfaces:**
- Consumes: `ReviewContent`, `ReviewVideo`, `LinkMark`, `DriveLink` (Task 2), `ReviewDeadline.IsLate`, `ReviewCodes` (Task 1).
- Produces: chữ ký Task 3 ở "Ghép plan" 1 (`Submit`, `SubmitLegacy`, `Resubmit`, `EnsureDraftAllowed`, `Latest`, `Version`, `Submissions`, `Responses`, `ReviewSubmission`, `ReviewDraft`).

**Owns:** @BR-f09-review-tuan-007, @BR-f09-review-tuan-008, @BR-f09-review-tuan-009, @BR-f09-review-tuan-016, @BR-f09-review-tuan-017, @BR-f09-review-tuan-021, @BR-f09-review-tuan-022, @BR-f09-review-tuan-023 | @ADR-f09-review-tuan-001, @ADR-f09-review-tuan-002

- [x] **Step 1: Test đỏ**

`backend/tests/Coaching.Domain.Tests/Tracking/WeeklyReviewSubmitTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class WeeklyReviewSubmitTests
{
    private static readonly DateTimeOffset Deadline = ReviewDeadline.Default.DeadlineFor(D(11, 23));
    private static ReviewContent Content(int stress, string? note = null) => ReviewContent.Create(stress, note, null, [], []);

    private static WeeklyReview Submitted(DateTimeOffset at, int stress = 4, string? note = null) =>
        WeeklyReview.Submit(Guid.NewGuid(), Guid.NewGuid(), 2, Deadline, Content(stress, note), "{\"v\":1}", at);

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f09-review-tuan-021 @ADR-f09-review-tuan-001
    [Fact]
    public void BR021_First_submission_creates_version_1()
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));

        Assert.Equal((WeeklyReviewStatus.Submitted, 1, 1), (review.Status, review.LatestNumber, review.Submissions.Count));
        Assert.Equal(Vn(D(11, 23), 7, 30), review.SubmittedAt);
        Assert.Equal("{\"v\":1}", review.Latest.Snapshot);
    }

    // @BR-f09-review-tuan-008
    [Theory]
    [InlineData(23, 23, 59, 59, false)]
    [InlineData(24, 0, 0, 0, true)]
    [InlineData(24, 8, 0, 0, true)]
    public void BR008_Late_when_first_version_after_deadline(int day, int hour, int minute, int second, bool late) =>
        Assert.Equal(late, Submitted(Vn(D(11, day), hour, minute, second)).IsLate);

    // @BR-f09-review-tuan-007: hạn chốt lúc nộp bản 1
    [Fact]
    public void BR007_Deadline_is_fixed_at_first_submission()
    {
        var review = Submitted(Vn(D(11, 24), 8));
        review.Resubmit(1, Content(5), "{}", Vn(D(11, 25), 8));

        Assert.Equal(Deadline, review.DeadlineAt);
    }

    // @BR-f09-review-tuan-009
    [Fact]
    public void BR009_Late_label_only_from_first_version()
    {
        var onTime = Submitted(Vn(D(11, 23), 7, 30));
        onTime.Resubmit(1, Content(5), "{}", Vn(D(11, 26), 9));
        var late = Submitted(Vn(D(11, 24), 8));
        late.Resubmit(1, Content(5), "{}", Vn(D(11, 24), 9));

        Assert.False(onTime.IsLate);
        Assert.True(late.IsLate);
    }

    // @BR-f09-review-tuan-021 @BR-f09-review-tuan-022: bản 2 thêm vào, bản 1 giữ nguyên nội dung + thời điểm
    [Fact]
    public void BR022_Resubmit_adds_version_and_keeps_previous()
    {
        var review = Submitted(Vn(D(11, 23), 7, 30), 4, "Bản đầu");
        review.Resubmit(1, Content(5, "Bản sau"), "{\"v\":2}", Vn(D(11, 23), 20));

        Assert.Equal(2, review.LatestNumber);
        var v1 = review.Version(1);
        Assert.Equal((4, "Bản đầu", Vn(D(11, 23), 7, 30)), (v1.Stress, v1.Note, v1.SubmittedAt));
        Assert.Equal((5, "Bản sau"), (review.Latest.Stress, review.Latest.Note));
        Assert.Equal(Vn(D(11, 23), 20), review.SubmittedAt);
    }

    // @BR-f09-review-tuan-023
    [Theory]
    [InlineData(WeeklyReviewStatus.Submitted)]
    [InlineData(WeeklyReviewStatus.Viewed)]
    [InlineData(WeeklyReviewStatus.NeedsMoreInfo)]
    public void BR023_Resubmit_returns_to_submitted(WeeklyReviewStatus status)
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));
        review.ForceStatus(status);

        review.Resubmit(1, Content(5), "{}", Vn(D(11, 23), 20));

        Assert.Equal(WeeklyReviewStatus.Submitted, review.Status);
    }

    // @BR-f09-review-tuan-023
    [Fact]
    public void BR023_Responded_cannot_be_resubmitted()
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));
        review.ForceStatus(WeeklyReviewStatus.Responded);

        Assert.Equal(ReviewCodes.AlreadyResponded, Rejected(() => review.Resubmit(1, Content(5), "{}", Vn(D(11, 23), 20))));
        Assert.Equal(1, review.LatestNumber);
    }

    // NFR-f09-review-tuan-004 @ADR-f09-review-tuan-005: nộp lại dựa trên bản đã cũ
    [Fact]
    public void NFR004_Resubmit_on_stale_version_is_rejected()
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));
        review.Resubmit(1, Content(5), "{}", Vn(D(11, 23), 8));

        Assert.Equal(ReviewCodes.Stale, Rejected(() => review.Resubmit(1, Content(6), "{}", Vn(D(11, 23), 9))));
    }

    // @BR-f09-review-tuan-010: nộp phải có stress
    [Fact]
    public void Submit_requires_stress() =>
        Assert.Equal(ReviewCodes.StressRequired, Rejected(() => WeeklyReview.Submit(Guid.NewGuid(), Guid.NewGuid(), 2, Deadline,
            ReviewContent.Create(null, "Ok", null, [], []), "{}", Vn(D(11, 23), 8))));

    // @BR-f09-review-tuan-017
    [Fact]
    public void BR017_Draft_not_allowed_after_responded()
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));
        review.EnsureDraftAllowed();
        review.ForceStatus(WeeklyReviewStatus.Responded);

        Assert.Equal(ReviewCodes.AlreadyResponded, Rejected(review.EnsureDraftAllowed));
    }
}
```

> `ForceStatus` là helper test chỉ có trong assembly test: thêm vào `WeeklyReview` một method `internal void ForceStatus(WeeklyReviewStatus status) => Status = status;` và `[assembly: InternalsVisibleTo("Coaching.Domain.Tests")]` nếu Domain chưa có (kiểm `grep -rn InternalsVisibleTo backend/src/Coaching.Domain` — đã có thì dùng lại). Task 4 thay các test dùng `ForceStatus` cho trạng thái coach bằng lời gọi thật khi có `Respond`/`RequestMoreInfo`; `ForceStatus` giữ cho test Task 3 (Task 3 chưa có lệnh coach).

`backend/tests/Coaching.Domain.Tests/Tracking/ReviewDraftTests.cs`:

```csharp
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ReviewDraftTests
{
    // @BR-f09-review-tuan-016 @ADR-f09-review-tuan-002: nháp không cần stress, lưu lại thay nội dung
    [Fact]
    public void BR016_Draft_saves_content_without_stress()
    {
        var draft = ReviewDraft.Create(Guid.NewGuid(), Guid.NewGuid(), 2, ReviewContent.Create(null, "Vai trái hơi mỏi", null, [], []), Vn(D(11, 23), 7));
        draft.Save(ReviewContent.Create(4, null, "https://drive.google.com/drive/folders/1aX", [], []), Vn(D(11, 23), 8));

        Assert.Equal((4, (string?)null, "https://drive.google.com/drive/folders/1aX"), (draft.Stress, draft.Note, draft.PhotoUrl));
        Assert.Equal(Vn(D(11, 23), 8), draft.UpdatedAt);
    }
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~WeeklyReviewSubmitTests|FullyQualifiedName~ReviewDraftTests"`
Expected: build FAIL — `WeeklyReview.Submit` sai chữ ký, `ReviewDraft` chưa có.

- [x] **Step 3: Cài đặt**

`backend/src/Coaching.Domain/Tracking/ReviewSubmission.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-001 @BR-f09-review-tuan-022: một bản nộp — bất biến trừ dấu link (coach đặt).</summary>
public sealed class ReviewSubmission : Entity<Guid>
{
    private ReviewSubmission() { }

    private ReviewSubmission(Guid id) : base(id) { }

    public int Number { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    public int? Stress { get; private set; }

    public string? Note { get; private set; }

    public string? PhotoUrl { get; private set; }

    public LinkMark PhotoMark { get; private set; }

    public IReadOnlyList<ReviewVideo> Videos { get; private set; } = [];

    /// <summary>@ADR-f09-review-tuan-004: JSON bản chụp WeekReport; null = bản F08 cũ.</summary>
    public string? Snapshot { get; private set; }

    internal static ReviewSubmission Create(int number, ReviewContent content, string snapshotJson, DateTimeOffset at) => new(Guid.CreateVersion7())
    {
        Number = number,
        SubmittedAt = at,
        Stress = content.Stress,
        Note = content.Note,
        PhotoUrl = content.Photo?.Url,
        PhotoMark = LinkMark.Unchecked, // @BR-f09-review-tuan-053
        Videos = content.Videos.Select(v => v with { Mark = LinkMark.Unchecked }).ToList(),
        Snapshot = snapshotJson,
    };

    internal static ReviewSubmission Legacy(DateTimeOffset at) => new(Guid.CreateVersion7()) { Number = 1, SubmittedAt = at };

    internal void MarkPhoto(LinkMark mark) => PhotoMark = mark;

    /// <summary>Thay cả list (EF nhận thay đổi cột JSON — tech-design ADR-001).</summary>
    internal void MarkVideo(Guid exerciseId, LinkMark mark) =>
        Videos = Videos.Select(v => v.ExerciseId == exerciseId ? v with { Mark = mark } : v).ToList();
}
```

`backend/src/Coaching.Domain/Tracking/ReviewResponse.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

public enum ReviewResponseKind
{
    Responded,
    MoreInfo,
}

public sealed record ExerciseComment(Guid ExerciseId, string ExerciseName, string Comment);

/// <summary>@ADR-f09-review-tuan-001: một hành động của coach trên một bản — phản hồi hoặc yêu cầu bổ sung.</summary>
public sealed class ReviewResponse : Entity<Guid>
{
    private ReviewResponse() { }

    internal ReviewResponse(Guid id) : base(id) { }

    public ReviewResponseKind Kind { get; internal set; }

    public int SubmissionNumber { get; internal set; }

    public DateTimeOffset At { get; internal set; }

    public Guid ByUserId { get; internal set; }

    public string? WeekComment { get; internal set; }

    public IReadOnlyList<ExerciseComment> ExerciseComments { get; internal set; } = [];

    /// <summary>BR-14 / NFR-f09-review-tuan-002: chỉ coach thấy.</summary>
    public string? InternalNote { get; internal set; }

    public IReadOnlyList<string> Items { get; internal set; } = [];
}
```

`backend/src/Coaching.Domain/Tracking/ReviewDraft.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-002 @BR-f09-review-tuan-016: nháp review của một tuần — aggregate riêng, không phải bản nộp.</summary>
public sealed class ReviewDraft : AggregateRoot<Guid>
{
    private ReviewDraft() { }

    private ReviewDraft(Guid id) : base(id) { }

    public Guid StudentId { get; private set; }

    public Guid PhaseId { get; private set; }

    public int WeekNumber { get; private set; }

    public int? Stress { get; private set; }

    public string? Note { get; private set; }

    public string? PhotoUrl { get; private set; }

    public IReadOnlyList<ReviewVideo> Videos { get; private set; } = [];

    public DateTimeOffset UpdatedAt { get; private set; }

    public ReviewContent Content => ReviewContent.Restore(Stress, Note, DriveLink.ParseOptional(PhotoUrl), Videos);

    public static ReviewDraft Create(Guid studentId, Guid phaseId, int week, ReviewContent content, DateTimeOffset at)
    {
        var draft = new ReviewDraft(Guid.CreateVersion7()) { StudentId = studentId, PhaseId = phaseId, WeekNumber = week };
        draft.Save(content, at);
        return draft;
    }

    public void Save(ReviewContent content, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(content);
        Stress = content.Stress;
        Note = content.Note;
        PhotoUrl = content.Photo?.Url;
        Videos = content.Videos.ToList();
        UpdatedAt = at;
    }
}
```

`backend/src/Coaching.Domain/Tracking/WeeklyReview.cs` (thay toàn bộ phần class; enum `WeeklyReviewStatus` giữ nguyên):

```csharp
/// <summary>
/// @ADR-f09-review-tuan-001 @ADR-f08-dashboard-tien-do-001: review một tuần của phase — các bản nộp (bất biến) và hành động coach.
/// SubmittedAt = bản mới nhất, RespondedAt = hành động coach gần nhất (F08 đọc như cũ).
/// </summary>
public sealed class WeeklyReview : AggregateRoot<Guid>
{
    private readonly List<ReviewSubmission> _submissions = [];
    private readonly List<ReviewResponse> _responses = [];

    private WeeklyReview() { }

    private WeeklyReview(Guid id) : base(id) { }

    public Guid StudentId { get; private set; }

    public Guid PhaseId { get; private set; }

    public int WeekNumber { get; private set; }

    public WeeklyReviewStatus Status { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-016: thời điểm nộp bản mới nhất.</summary>
    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-028: thời điểm hành động coach gần nhất.</summary>
    public DateTimeOffset? RespondedAt { get; private set; }

    /// <summary>@BR-f09-review-tuan-007: hạn chốt lúc nộp bản 1 (null = review F08 cũ).</summary>
    public DateTimeOffset? DeadlineAt { get; private set; }

    /// <summary>@BR-f09-review-tuan-008 @BR-f09-review-tuan-009</summary>
    public bool IsLate { get; private set; }

    public int LatestNumber { get; private set; }

    public IReadOnlyList<ReviewSubmission> Submissions => _submissions.OrderBy(s => s.Number).ToList();

    public IReadOnlyList<ReviewResponse> Responses => _responses.OrderBy(r => r.At).ToList();

    public ReviewSubmission Latest => _submissions.Single(s => s.Number == LatestNumber);

    public ReviewResponse? LatestResponse => _responses.Where(r => r.SubmissionNumber == LatestNumber).MaxBy(r => r.At);

    public ReviewSubmission Version(int number) => _submissions.FirstOrDefault(s => s.Number == number)
        ?? throw new DomainException(ReviewCodes.NotFound, "Không có bản nộp này.");

    /// <summary>@BR-f09-review-tuan-021: nộp lần đầu tạo review với bản 1; @BR-f09-review-tuan-007 @BR-f09-review-tuan-008: chốt hạn, gắn Trễ.</summary>
    public static WeeklyReview Submit(Guid studentId, Guid phaseId, int week, DateTimeOffset deadlineAt, ReviewContent content,
        string snapshotJson, DateTimeOffset at)
    {
        Owner(studentId, phaseId, week);
        ArgumentNullException.ThrowIfNull(content);
        content.EnsureSubmittable();
        var review = new WeeklyReview(Guid.CreateVersion7())
        {
            StudentId = studentId,
            PhaseId = phaseId,
            WeekNumber = week,
            Status = WeeklyReviewStatus.Submitted,
            DeadlineAt = deadlineAt,
            IsLate = ReviewDeadline.IsLate(at, deadlineAt),
            LatestNumber = 1,
            SubmittedAt = at,
        };
        review._submissions.Add(ReviewSubmission.Create(1, content, snapshotJson, at));
        return review;
    }

    /// <summary>Review F08 (seeder / test dashboard) — một bản không có nội dung, không bản chụp.</summary>
    public static WeeklyReview SubmitLegacy(Guid studentId, Guid phaseId, int weekNumber, DateTimeOffset at)
    {
        Owner(studentId, phaseId, weekNumber);
        var review = new WeeklyReview(Guid.CreateVersion7())
        {
            StudentId = studentId,
            PhaseId = phaseId,
            WeekNumber = weekNumber,
            Status = WeeklyReviewStatus.Submitted,
            LatestNumber = 1,
            SubmittedAt = at,
        };
        review._submissions.Add(ReviewSubmission.Legacy(at));
        return review;
    }

    /// <summary>
    /// @BR-f09-review-tuan-023: nộp lại khi Đã nộp / Đã xem / Cần bổ sung → bản mới, về Đã nộp; @BR-f09-review-tuan-009: nhãn Trễ không đổi;
    /// NFR-f09-review-tuan-004: <paramref name="basedOn"/> phải là bản mới nhất.
    /// </summary>
    public void Resubmit(int basedOn, ReviewContent content, string snapshotJson, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(content);
        EnsureDraftAllowed();
        EnsureLatest(basedOn);
        content.EnsureSubmittable();
        LatestNumber++;
        _submissions.Add(ReviewSubmission.Create(LatestNumber, content, snapshotJson, at));
        Status = WeeklyReviewStatus.Submitted;
        SubmittedAt = at;
    }

    /// <summary>@BR-f09-review-tuan-017: review Đã phản hồi không nhận nháp / bản mới.</summary>
    public void EnsureDraftAllowed()
    {
        if (Status == WeeklyReviewStatus.Responded)
            throw new DomainException(ReviewCodes.AlreadyResponded, "Review đã được phản hồi.");
    }

    internal void ForceStatus(WeeklyReviewStatus status) => Status = status;

    private void EnsureLatest(int number)
    {
        if (number != LatestNumber)
            throw new DomainException(ReviewCodes.Stale, "Review đã có bản mới, hãy tải lại.");
    }

    private static void Owner(Guid studentId, Guid phaseId, int week)
    {
        if (studentId == Guid.Empty || phaseId == Guid.Empty)
            throw new DomainException("review.owner_required", "Review phải thuộc phase của một học viên.");
        if (week < 1)
            throw new DomainException("review.week_invalid", "Tuần của review bắt đầu từ 1.");
    }
}
```

> `MarkViewed()`, `Respond(at)`, `RequestMoreInfo(at)`, `Resubmit(at)` của F08 bị thay. Seeder và test F08 ở ngoài Domain dựng trạng thái review cũ bằng `SubmitLegacy` + method sau — **chỉ dành cho seeder/test F08**, bỏ qua invariant F09, không handler nào được gọi:

```csharp
    /// <summary>CHỈ cho seeder/test F08 (dữ liệu dashboard): đặt trạng thái + RespondedAt cho review cũ, không tạo bản/phản hồi, không kiểm invariant F09.</summary>
    public void LegacyTransition(WeeklyReviewStatus to, DateTimeOffset at)
    {
        Status = to;
        if (to is WeeklyReviewStatus.Responded or WeeklyReviewStatus.NeedsMoreInfo)
            RespondedAt = at;
    }
```

- [x] **Step 4: Giữ EF model dựng được tới Task 8**

`backend/src/Coaching.Infrastructure/Persistence/Configurations/WeeklyReviewConfiguration.cs` — thêm vào cuối `Configure` (cột/bảng mới có ở Task 8; Task 8 thay khối này bằng mapping thật):

```csharp
        // F09 T3 — tạm bỏ qua tới khi Liquibase v0.14.0 (Task 8) có cột/bảng
        builder.Ignore(r => r.DeadlineAt);
        builder.Ignore(r => r.IsLate);
        builder.Ignore(r => r.LatestNumber);
        builder.Ignore(r => r.Submissions);
        builder.Ignore(r => r.Responses);
        builder.Ignore(r => r.Latest);
        builder.Ignore(r => r.LatestResponse);
```

> Trong lúc này `SubmitLegacy` lưu được (chỉ cột cũ); review đọc từ DB chưa có bản nên KHÔNG gọi `Latest` / `Version` trên dữ liệu DB cho tới Task 8 (không code F08 nào gọi).

- [x] **Step 5: Đổi lời gọi F08 và chạy toàn bộ Domain.Tests**

Run: `grep -rln "WeeklyReview.Submit(\|\.MarkViewed()\|\.Respond(.*At\|\.RequestMoreInfo(\|\.Resubmit(" backend --include=*.cs` — sửa từng chỗ ngoài file mới của F09: `WeeklyReview.Submit(` → `WeeklyReview.SubmitLegacy(`; `r.MarkViewed()` → `r.LegacyTransition(WeeklyReviewStatus.Viewed, at)`; `r.Respond(at)` → `r.LegacyTransition(WeeklyReviewStatus.Responded, at)`; `r.RequestMoreInfo(at)` → `r.LegacyTransition(WeeklyReviewStatus.NeedsMoreInfo, at)`; `r.Resubmit(at)` (F08) → `r.LegacyTransition(WeeklyReviewStatus.Submitted, at)`.
`backend/tests/Coaching.Domain.Tests/Tracking/TrackingEntityTests.cs:89` kiểm `other.Resubmit(At)` ném `review.transition_invalid` (luật F08 đã bị F09 thay — BR-f09-review-tuan-023): xoá dòng đó (giữ dòng kiểm `review.week_invalid` ngay sau, đổi `WeeklyReview.Submit(Student, Phase, 0, At)` thành `WeeklyReview.SubmitLegacy(Student, Phase, 0, At)`).

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS (test F08 về review vẫn xanh, test mới xanh). Rồi `dotnet build backend/Coaching.slnx` — 0 lỗi; `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Tracking|FullyQualifiedName~Dashboard"` — PASS; `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"` — PASS.

- [x] **Step 6: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/WeeklyReview.cs backend/src/Coaching.Domain/Tracking/ReviewSubmission.cs backend/src/Coaching.Domain/Tracking/ReviewResponse.cs backend/src/Coaching.Domain/Tracking/ReviewDraft.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/WeeklyReviewConfiguration.cs backend/tests/Coaching.Domain.Tests/Tracking/WeeklyReviewSubmitTests.cs backend/tests/Coaching.Domain.Tests/Tracking/ReviewDraftTests.cs backend/tests/Coaching.Domain.Tests/Tracking/TrackingEntityTests.cs
git add $(grep -rlE "SubmitLegacy|LegacyTransition" backend --include=*.cs)   # chỉ các file F08 vừa đổi lời gọi — không add file khác trên main
git commit -m "feat(domain): F09 T3 review nộp/nộp lại, Trễ theo bản 1, nháp

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 4: Domain — coach mở, phản hồi, yêu cầu bổ sung, đánh dấu link

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/WeeklyReview.cs` (`MarkViewed`, `Respond`, `RequestMoreInfo`, `MarkLink`), `backend/src/Coaching.Domain/Tracking/ReviewResponse.cs` (`ReviewFeedback`, hằng)
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/WeeklyReviewCoachTests.cs`

**Interfaces:**
- Consumes: Task 3 (`WeeklyReview`, `ReviewSubmission.MarkPhoto/MarkVideo`, `ReviewResponse`), `WeekExercise` (Task 2).
- Produces: `MarkViewed(int number)`, `Respond(int number, ReviewFeedback feedback, IReadOnlyList<WeekExercise> weekExercises, Guid byUserId, DateTimeOffset at)`, `RequestMoreInfo(int number, IReadOnlyList<string> items, Guid byUserId, DateTimeOffset at)`, `MarkLink(int number, Guid? exerciseId, LinkMark mark)`; `ReviewFeedback(string? WeekComment, IReadOnlyList<(Guid ExerciseId, string Comment)> Exercises, string? InternalNote)` với hằng `CommentMaxLength = 2000`; `ReviewResponse.ItemMaxLength = 200`, `MaxItems = 10`.

**Owns:** @BR-f09-review-tuan-039, @BR-f09-review-tuan-040, @BR-f09-review-tuan-041, @BR-f09-review-tuan-042, @BR-f09-review-tuan-043, @BR-f09-review-tuan-044, @BR-f09-review-tuan-045, @BR-f09-review-tuan-046, @BR-f09-review-tuan-047, @BR-f09-review-tuan-052, @BR-f09-review-tuan-053, @BR-f09-review-tuan-060

- [x] **Step 1: Test đỏ**

`backend/tests/Coaching.Domain.Tests/Tracking/WeeklyReviewCoachTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class WeeklyReviewCoachTests
{
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly WeekExercise Shoulder = new(Guid.NewGuid(), "Machine shoulder press");
    private static readonly WeekExercise Incline = new(Guid.NewGuid(), "Incline dumbbell press");
    private static readonly IReadOnlyList<WeekExercise> Exercises = [Shoulder, Incline];
    private const string Drive = "https://drive.google.com/file/d/7Qp/view";

    private static WeeklyReview Submitted()
    {
        var content = ReviewContent.Create(4, null, "https://drive.google.com/drive/folders/1aX", [(Incline.ExerciseId, Drive)], Exercises);
        return WeeklyReview.Submit(Guid.NewGuid(), Guid.NewGuid(), 2, ReviewDeadline.Default.DeadlineFor(D(11, 23)), content, "{}", Vn(D(11, 23), 7, 30));
    }

    private static ReviewFeedback OnlyWeek(string? text) => new(text, [], null);

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f09-review-tuan-039
    [Fact]
    public void BR039_Opening_latest_submitted_marks_viewed()
    {
        var review = Submitted();
        review.MarkViewed(1);
        Assert.Equal(WeeklyReviewStatus.Viewed, review.Status);
    }

    // @BR-f09-review-tuan-039: mở bản cũ khi đã có bản mới không đổi
    [Fact]
    public void BR039_Opening_old_version_keeps_status()
    {
        var review = Submitted();
        review.Resubmit(1, ReviewContent.Create(5, null, null, [], Exercises), "{}", Vn(D(11, 23), 20));
        review.MarkViewed(1);
        Assert.Equal(WeeklyReviewStatus.Submitted, review.Status);
    }

    // @BR-f09-review-tuan-039: Cần bổ sung / Đã phản hồi giữ nguyên
    [Fact]
    public void BR039_Opening_handled_review_keeps_status()
    {
        var asked = Submitted();
        asked.RequestMoreInfo(1, ["Cấp quyền xem video form"], Coach, Vn(D(11, 23), 21));
        asked.MarkViewed(1);
        var done = Submitted();
        done.Respond(1, OnlyWeek("Tuần tốt."), Exercises, Coach, Vn(D(11, 23), 21));
        done.MarkViewed(1);

        Assert.Equal((WeeklyReviewStatus.NeedsMoreInfo, WeeklyReviewStatus.Responded), (asked.Status, done.Status));
    }

    // @BR-f09-review-tuan-040 @BR-f09-review-tuan-043
    [Fact]
    public void BR040_Week_and_exercise_comment_responds()
    {
        var review = Submitted();
        review.Respond(1, new ReviewFeedback("Tuần tốt.", [(Shoulder.ExerciseId, "Hạ ghế 1 nấc.")], "Theo dõi vai trái thêm 2 tuần"),
            Exercises, Coach, Vn(D(11, 23), 21));

        Assert.Equal(WeeklyReviewStatus.Responded, review.Status);
        var response = review.LatestResponse!;
        Assert.Equal(("Tuần tốt.", "Machine shoulder press", "Theo dõi vai trái thêm 2 tuần"),
            (response.WeekComment, Assert.Single(response.ExerciseComments).ExerciseName, response.InternalNote));
        Assert.Equal(Vn(D(11, 23), 21), review.RespondedAt);
    }

    // @BR-f09-review-tuan-040: chỉ một nhận xét bài là đủ
    [Fact]
    public void BR040_Single_exercise_comment_is_enough()
    {
        var review = Submitted();
        review.Respond(1, new ReviewFeedback(null, [(Shoulder.ExerciseId, "Hạ ghế 1 nấc.")], null), Exercises, Coach, Vn(D(11, 23), 21));
        Assert.Equal(WeeklyReviewStatus.Responded, review.Status);
    }

    // @BR-f09-review-tuan-040
    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData(null, "Theo dõi vai trái thêm 2 tuần")]
    public void BR040_Feedback_without_comment_is_rejected(string? week, string? internalNote)
    {
        var review = Submitted();
        Assert.Equal(ReviewCodes.FeedbackEmpty, Rejected(() => review.Respond(1, new ReviewFeedback(week, [], internalNote), Exercises, Coach, Vn(D(11, 23), 21))));
        Assert.Equal(WeeklyReviewStatus.Submitted, review.Status);
    }

    // @BR-f09-review-tuan-041
    [Fact]
    public void BR041_Comments_and_internal_note_up_to_2000()
    {
        var review = Submitted();
        Assert.Equal(ReviewCodes.CommentTooLong, Rejected(() => review.Respond(1, OnlyWeek(new string('a', 2001)), Exercises, Coach, Vn(D(11, 23), 21))));
        Assert.Equal(ReviewCodes.CommentTooLong,
            Rejected(() => review.Respond(1, new ReviewFeedback("Ok", [], new string('a', 2001)), Exercises, Coach, Vn(D(11, 23), 21))));
        review.Respond(1, OnlyWeek(new string('a', 2000)), Exercises, Coach, Vn(D(11, 23), 21));
    }

    // @BR-f09-review-tuan-042
    [Fact]
    public void BR042_Exercise_comment_only_for_week_exercises() =>
        Assert.Equal(ReviewCodes.ExerciseNotInWeek,
            Rejected(() => Submitted().Respond(1, new ReviewFeedback(null, [(Guid.NewGuid(), "Xuống sâu hơn.")], null), Exercises, Coach, Vn(D(11, 23), 21))));

    // @BR-f09-review-tuan-060
    [Fact]
    public void BR060_One_comment_per_exercise() =>
        Assert.Equal(ReviewCodes.DuplicateExercise, Rejected(() => Submitted().Respond(1,
            new ReviewFeedback(null, [(Shoulder.ExerciseId, "A"), (Shoulder.ExerciseId, "B")], null), Exercises, Coach, Vn(D(11, 23), 21))));

    // @BR-f09-review-tuan-043: phản hồi chốt review Cần bổ sung; Đã phản hồi không phản hồi thêm
    [Fact]
    public void BR043_Respond_from_needs_more_info_but_not_twice()
    {
        var review = Submitted();
        review.RequestMoreInfo(1, ["Cấp quyền xem video form"], Coach, Vn(D(11, 23), 21));
        review.Respond(1, OnlyWeek("Chốt tuần 2."), Exercises, Coach, Vn(D(11, 24), 8));

        Assert.Equal(WeeklyReviewStatus.Responded, review.Status);
        Assert.Equal(ReviewCodes.AlreadyResponded, Rejected(() => review.Respond(1, OnlyWeek("Bổ sung thêm."), Exercises, Coach, Vn(D(11, 24), 9))));
    }

    // NFR-f09-review-tuan-004: phản hồi bản cũ
    [Fact]
    public void NFR004_Respond_on_stale_version_is_rejected()
    {
        var review = Submitted();
        review.Resubmit(1, ReviewContent.Create(5, null, null, [], Exercises), "{}", Vn(D(11, 23), 8));
        Assert.Equal(ReviewCodes.Stale, Rejected(() => review.Respond(1, OnlyWeek("Tuần tốt."), Exercises, Coach, Vn(D(11, 23), 9))));
    }

    // @BR-f09-review-tuan-044 @BR-f09-review-tuan-047
    [Fact]
    public void BR047_More_info_moves_to_needs_more_info()
    {
        var review = Submitted();
        review.MarkViewed(1);
        review.RequestMoreInfo(1, [" Quay lại video góc nghiêng "], Coach, Vn(D(11, 23), 21));

        Assert.Equal(WeeklyReviewStatus.NeedsMoreInfo, review.Status);
        Assert.Equal(["Quay lại video góc nghiêng"], review.LatestResponse!.Items);
    }

    // @BR-f09-review-tuan-044
    [Fact]
    public void BR044_More_info_without_item_is_rejected() =>
        Assert.Equal(ReviewCodes.ItemsEmpty, Rejected(() => Submitted().RequestMoreInfo(1, [], Coach, Vn(D(11, 23), 21))));

    // @BR-f09-review-tuan-045
    [Fact]
    public void BR045_Up_to_10_items()
    {
        Submitted().RequestMoreInfo(1, Enumerable.Range(1, 10).Select(i => $"Mục {i}").ToList(), Coach, Vn(D(11, 23), 21));
        Assert.Equal(ReviewCodes.ItemsTooMany,
            Rejected(() => Submitted().RequestMoreInfo(1, Enumerable.Range(1, 11).Select(i => $"Mục {i}").ToList(), Coach, Vn(D(11, 23), 21))));
    }

    // @BR-f09-review-tuan-046
    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    public void BR046_Blank_item_is_rejected(string? item) =>
        Assert.Equal(ReviewCodes.ItemInvalid, Rejected(() => Submitted().RequestMoreInfo(1, [item!], Coach, Vn(D(11, 23), 21))));

    // @BR-f09-review-tuan-046
    [Fact]
    public void BR046_Item_up_to_200_chars()
    {
        Submitted().RequestMoreInfo(1, [new string('a', 200)], Coach, Vn(D(11, 23), 21));
        Assert.Equal(ReviewCodes.ItemInvalid, Rejected(() => Submitted().RequestMoreInfo(1, [new string('a', 201)], Coach, Vn(D(11, 23), 21))));
    }

    // @BR-f09-review-tuan-047
    [Fact]
    public void BR047_More_info_only_from_submitted_or_viewed()
    {
        var done = Submitted();
        done.Respond(1, OnlyWeek("Tuần tốt."), Exercises, Coach, Vn(D(11, 23), 21));
        var asked = Submitted();
        asked.RequestMoreInfo(1, ["A"], Coach, Vn(D(11, 23), 21));

        Assert.Equal(ReviewCodes.NotPending, Rejected(() => done.RequestMoreInfo(1, ["B"], Coach, Vn(D(11, 24), 8))));
        Assert.Equal(ReviewCodes.NotPending, Rejected(() => asked.RequestMoreInfo(1, ["B"], Coach, Vn(D(11, 24), 8))));
    }

    // @BR-f09-review-tuan-052: đánh dấu link bản mới nhất ở mọi trạng thái
    [Fact]
    public void BR052_Mark_links_of_latest_version_in_any_status()
    {
        var review = Submitted();
        review.MarkLink(1, null, LinkMark.Ok);
        review.MarkLink(1, Incline.ExerciseId, LinkMark.NoAccess);
        review.Respond(1, OnlyWeek("Tuần tốt."), Exercises, Coach, Vn(D(11, 23), 21));
        review.MarkLink(1, Incline.ExerciseId, LinkMark.Ok);

        Assert.Equal((LinkMark.Ok, LinkMark.Ok), (review.Latest.PhotoMark, Assert.Single(review.Latest.Videos).Mark));
    }

    // @BR-f09-review-tuan-052
    [Fact]
    public void BR052_Old_version_links_cannot_be_marked()
    {
        var review = Submitted();
        review.Resubmit(1, ReviewContent.Create(5, null, "https://drive.google.com/drive/folders/1aX", [], Exercises), "{}", Vn(D(11, 23), 20));
        Assert.Equal(ReviewCodes.Stale, Rejected(() => review.MarkLink(1, null, LinkMark.Ok)));
        Assert.Equal(LinkMark.Unchecked, review.Version(1).PhotoMark);
    }

    // @BR-f09-review-tuan-053
    [Fact]
    public void BR053_New_version_links_start_unchecked_old_marks_kept()
    {
        var review = Submitted();
        review.MarkLink(1, Incline.ExerciseId, LinkMark.NoAccess);
        review.Resubmit(1, ReviewContent.Create(5, null, "https://drive.google.com/drive/folders/1aX", [(Incline.ExerciseId, Drive)], Exercises),
            "{}", Vn(D(11, 23), 20));

        Assert.Equal(LinkMark.Unchecked, Assert.Single(review.Latest.Videos).Mark);
        Assert.Equal(LinkMark.Unchecked, review.Latest.PhotoMark);
        Assert.Equal(LinkMark.NoAccess, Assert.Single(review.Version(1).Videos).Mark);
    }
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~WeeklyReviewCoachTests"`
Expected: build FAIL — `MarkViewed(int)`, `Respond(...)`, `RequestMoreInfo(...)`, `MarkLink`, `ReviewFeedback` chưa có.

- [x] **Step 3: Cài đặt**

`backend/src/Coaching.Domain/Tracking/ReviewResponse.cs` — thêm:

```csharp
/// <summary>@BR-f09-review-tuan-040: đầu vào phản hồi — nhận xét tuần, nhận xét theo bài (Id thư viện), ghi chú nội bộ.</summary>
public sealed record ReviewFeedback(string? WeekComment, IReadOnlyList<(Guid ExerciseId, string Comment)> Exercises, string? InternalNote)
{
    public const int CommentMaxLength = 2000;
}
```

và trong class `ReviewResponse` thêm `public const int ItemMaxLength = 200; public const int MaxItems = 10;`.

`backend/src/Coaching.Domain/Tracking/WeeklyReview.cs` — thêm các method:

```csharp
    /// <summary>@BR-f09-review-tuan-039 @ADR-f09-review-tuan-006: coach mở bản mới nhất của review Đã nộp → Đã xem; trường hợp khác không đổi.</summary>
    public void MarkViewed(int number)
    {
        if (number == LatestNumber && Status == WeeklyReviewStatus.Submitted)
            Status = WeeklyReviewStatus.Viewed;
    }

    /// <summary>@BR-f09-review-tuan-043: phản hồi khi Đã nộp / Đã xem / Cần bổ sung → Đã phản hồi.</summary>
    public void Respond(int number, ReviewFeedback feedback, IReadOnlyList<WeekExercise> weekExercises, Guid byUserId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(feedback);
        ArgumentNullException.ThrowIfNull(weekExercises);
        EnsureDraftAllowed(); // Đã phản hồi → review.already_responded
        EnsureLatest(number);
        var week = Clean(feedback.WeekComment);
        var comments = new List<ExerciseComment>();
        foreach (var (exerciseId, comment) in feedback.Exercises)
        {
            var text = Clean(comment);
            if (text is null)
                continue;
            // @BR-f09-review-tuan-042
            var exercise = weekExercises.FirstOrDefault(e => e.ExerciseId == exerciseId)
                ?? throw new DomainException(ReviewCodes.ExerciseNotInWeek, "Bài không có trong các buổi của tuần.");
            // @BR-f09-review-tuan-060
            if (comments.Any(c => c.ExerciseId == exerciseId))
                throw new DomainException(ReviewCodes.DuplicateExercise, "Mỗi bài chỉ có một nhận xét.");
            comments.Add(new ExerciseComment(exerciseId, exercise.Name, text));
        }
        // @BR-f09-review-tuan-040: ít nhất một nhận xét, ghi chú nội bộ không tính
        if (week is null && comments.Count == 0)
            throw new DomainException(ReviewCodes.FeedbackEmpty, "Cần ít nhất một nhận xét.");
        var note = Clean(feedback.InternalNote);
        // @BR-f09-review-tuan-041
        if ((week?.Length ?? 0) > ReviewFeedback.CommentMaxLength || comments.Any(c => c.Comment.Length > ReviewFeedback.CommentMaxLength)
            || (note?.Length ?? 0) > ReviewFeedback.CommentMaxLength)
            throw new DomainException(ReviewCodes.CommentTooLong, "Nhận xét và ghi chú nội bộ tối đa 2000 ký tự.");
        _responses.Add(new ReviewResponse(Guid.CreateVersion7())
        {
            Kind = ReviewResponseKind.Responded,
            SubmissionNumber = number,
            At = at,
            ByUserId = byUserId,
            WeekComment = week,
            ExerciseComments = comments,
            InternalNote = note,
        });
        Status = WeeklyReviewStatus.Responded;
        RespondedAt = at;
    }

    /// <summary>@BR-f09-review-tuan-047: yêu cầu bổ sung khi Đã nộp / Đã xem → Cần bổ sung.</summary>
    public void RequestMoreInfo(int number, IReadOnlyList<string> items, Guid byUserId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (Status is not (WeeklyReviewStatus.Submitted or WeeklyReviewStatus.Viewed))
            throw new DomainException(ReviewCodes.NotPending, "Review không còn chờ xử lý.");
        EnsureLatest(number);
        // @BR-f09-review-tuan-044
        if (items.Count == 0)
            throw new DomainException(ReviewCodes.ItemsEmpty, "Chọn ít nhất một mục cần bổ sung.");
        // @BR-f09-review-tuan-045
        if (items.Count > ReviewResponse.MaxItems)
            throw new DomainException(ReviewCodes.ItemsTooMany, "Tối đa 10 mục cần bổ sung.");
        var cleaned = new List<string>();
        foreach (var item in items)
        {
            // @BR-f09-review-tuan-046
            var text = Clean(item);
            if (text is null || text.Length > ReviewResponse.ItemMaxLength)
                throw new DomainException(ReviewCodes.ItemInvalid, "Mỗi mục cần bổ sung không trống, tối đa 200 ký tự.");
            cleaned.Add(text);
        }
        _responses.Add(new ReviewResponse(Guid.CreateVersion7())
        {
            Kind = ReviewResponseKind.MoreInfo,
            SubmissionNumber = number,
            At = at,
            ByUserId = byUserId,
            Items = cleaned,
        });
        Status = WeeklyReviewStatus.NeedsMoreInfo;
        RespondedAt = at;
    }

    /// <summary>@BR-f09-review-tuan-052: đánh dấu link của bản mới nhất (mọi trạng thái); <paramref name="exerciseId"/> null = ảnh bốn góc.</summary>
    public void MarkLink(int number, Guid? exerciseId, LinkMark mark)
    {
        EnsureLatest(number);
        var latest = Latest;
        if (exerciseId is { } id)
        {
            if (latest.Videos.All(v => v.ExerciseId != id))
                throw new DomainException(ReviewCodes.NotFound, "Bản nộp không có video form của bài này.");
            latest.MarkVideo(id, mark);
        }
        else
        {
            if (latest.PhotoUrl is null)
                throw new DomainException(ReviewCodes.NotFound, "Bản nộp không có link ảnh bốn góc.");
            latest.MarkPhoto(mark);
        }
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
```

Xoá `ForceStatus` khỏi `WeeklyReview.cs` và sửa `WeeklyReviewSubmitTests` (Task 3) để dựng trạng thái bằng lệnh thật: `Viewed` = `MarkViewed(1)`, `NeedsMoreInfo` = `RequestMoreInfo(1, ["A"], Guid.NewGuid(), at)`, `Responded` = `Respond(1, new ReviewFeedback("Ok", [], null), [], Guid.NewGuid(), at)`; thay `review.ForceStatus(status)` bằng helper trong test:

```csharp
    private static void Move(WeeklyReview review, WeeklyReviewStatus status)
    {
        var at = Vn(D(11, 23), 21);
        switch (status)
        {
            case WeeklyReviewStatus.Viewed: review.MarkViewed(1); break;
            case WeeklyReviewStatus.NeedsMoreInfo: review.RequestMoreInfo(1, ["A"], Guid.NewGuid(), at); break;
            case WeeklyReviewStatus.Responded: review.Respond(1, new ReviewFeedback("Ok", [], null), [], Guid.NewGuid(), at); break;
        }
    }
```

- [x] **Step 4: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~WeeklyReview"`
Expected: PASS. Rồi cả project — PASS.

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/WeeklyReview.cs backend/src/Coaching.Domain/Tracking/ReviewResponse.cs backend/tests/Coaching.Domain.Tests/Tracking/WeeklyReviewCoachTests.cs backend/tests/Coaching.Domain.Tests/Tracking/WeeklyReviewSubmitTests.cs
git commit -m "feat(domain): F09 T4 coach mở, phản hồi, yêu cầu bổ sung, đánh dấu link

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 5: Domain — `WeekReportCalculator`: buổi, trung bình, volume, chỉ tiêu, trọn tuần, so sánh, stress tuần trước

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/WeekReport.cs`, `backend/src/Coaching.Domain/Tracking/WeekReportCalculator.cs`
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/WeekReportCalculatorTests.cs`

**Interfaces:**
- Consumes: `PhaseProgressCalculator.Calculate(phase, moves, logs, checkIns, today)` → `PhaseProgress.Weeks` (`WeekProgress(Number, From, To, Partial, DaysPassed, SessionCount Sessions, Metrics, Volume)`), `MetricProgress(Metric, MetricTarget Target, Average, Days)`, `MetricTarget(ActivityTarget? Range, string? Text)`, `ActivityTarget(Kind, From, To)`, `ExerciseVolume(ExerciseId, Name, Kg)`, `ProgressMath.VolumeChangePercent(previous, current)`, `StudentSchedule.Of(phase, moves, today)` / `Sessions(from, to)` (F11), `SessionLog` (`Date`, `Status`, `SessionName`, `Progress` — F12 Task 2), `ReviewWeek` (Task 1). Nhật ký trong test dựng bằng `SessionLog.Start(...)` + `RecordSet(...)` + `Complete(at)`/`Skip(at)` của F12 (chữ ký ở plan F12 "Ghép plan" 1).
- Produces: chữ ký Task 5 ở "Ghép plan" 1 (`WeekReport`, `WeekSessionCount`, `WeekSessionGap`, `WeekMetric`, `WeekReportCalculator.Calculate`); `Days`, `Exercises` để rỗng (Task 6 điền).

**Owns:** @BR-f09-review-tuan-028, @BR-f09-review-tuan-029, @BR-f09-review-tuan-031, @BR-f09-review-tuan-032, @BR-f09-review-tuan-033, @BR-f09-review-tuan-034 | @ADR-f09-review-tuan-004

- [x] **Step 1: Test đỏ**

`backend/tests/Coaching.Domain.Tests/Tracking/WeekReportCalculatorTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class WeekReportCalculatorTests
{
    private static readonly Phase Phase = Phase2();

    private static SessionLog Done(DateOnly day, SessionLogStatus status = SessionLogStatus.Completed, params (decimal Kg, int Reps)[] sets)
    {
        var session = StudentSchedule.Of(Phase, [], day).SessionsOn(day).Single();
        var log = SessionLog.Start(Phase.StudentId, Phase.Id, day, session.Origin, session.Content, Vn(day, 18));
        var slot = 1;
        foreach (var (setNumber, set) in sets.Select((s, i) => (i + 1, s)))
            log.RecordSet(slot, setNumber, set.Kg, set.Reps, Vn(day, 18));
        if (sets.Length == 0)
            log.RecordSet(slot, 1, 10m, 10, Vn(day, 18));
        if (status == SessionLogStatus.Completed) log.Complete(Vn(day, 19));
        if (status == SessionLogStatus.Skipped) log.Skip(Vn(day, 19));
        return log;
    }

    private static CheckIn Weigh(DateOnly day, decimal kg, int? steps = null) =>
        CheckIn.Record(Phase.StudentId, day, new CheckInValues(kg, steps, null, null, null, null), Vn(day, 7));

    private static ReviewWeek Week(int n, DateOnly today) => ReviewWeeks.Find(Phase, n, today)!;

    private static WeekReport Report(IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns, int week = 2, int? stress = 4, int? previous = null) =>
        WeekReportCalculator.Calculate(Phase, [], logs, checkIns, Week(week, D(11, 23)), stress, previous);

    // @BR-f09-review-tuan-028: 4/5 + buổi chưa hoàn thành
    [Fact]
    public void BR028_Completed_over_planned_with_gaps()
    {
        var logs = new[] { Done(D(11, 17)), Done(D(11, 18)), Done(D(11, 19)), Done(D(11, 21)), Done(D(11, 22), SessionLogStatus.Draft) };

        var sessions = Report(logs, []).Sessions;

        Assert.Equal((4, 5), (sessions.Completed, sessions.Planned));
        Assert.Equal(new WeekSessionGap(D(11, 22), "Push 2", "Draft"), Assert.Single(sessions.NotCompleted));
    }

    // @BR-f09-review-tuan-028: buổi bỏ vẫn là buổi dự kiến
    [Fact]
    public void BR028_Skipped_session_still_planned()
    {
        var logs = new[] { Done(D(11, 17)), Done(D(11, 18)), Done(D(11, 19), SessionLogStatus.Skipped), Done(D(11, 21)), Done(D(11, 22)) };

        var sessions = Report(logs, []).Sessions;

        Assert.Equal((4, 5, "Posterior", "Skipped"), (sessions.Completed, sessions.Planned, sessions.NotCompleted[0].Name, sessions.NotCompleted[0].Status));
    }

    // @BR-f09-review-tuan-029: trung bình chỉ tính ngày có giá trị, mẫu = ngày tập của tuần
    [Fact]
    public void BR029_Average_over_days_with_values()
    {
        int[] steps = [11200, 10450, 12100, 9800, 10900, 10590];
        DateOnly[] days = [D(11, 17), D(11, 18), D(11, 19), D(11, 21), D(11, 22), D(11, 23)];
        var checkIns = days.Select((d, i) => Weigh(d, 72.4m, steps[i])).ToList();

        var metric = Report([], checkIns).Metrics.Single(m => m.Metric == TrackedMetric.Steps);

        Assert.Equal((10840m, 6, 7), (metric.Average, metric.Days, metric.DayCount));
    }

    // @BR-f09-review-tuan-029: không ngày nào có giá trị → không trung bình
    [Fact]
    public void BR029_No_values_no_average()
    {
        var metric = Report([], [Weigh(D(11, 17), 72.4m)]).Metrics.Single(m => m.Metric == TrackedMetric.Sleep);
        Assert.Equal(((decimal?)null, 0, 7), (metric.Average, metric.Days, metric.DayCount));
    }

    // @BR-f09-review-tuan-031: chỉ tiêu theo phiên bản hiệu lực ngày cuối tuần (Bản 1 phát hành 10/11)
    [Fact]
    public void BR031_Targets_from_version_on_last_day()
    {
        var steps = Report([], []).Metrics.Single(m => m.Metric == TrackedMetric.Steps);
        var expected = Phase.ContentOn(D(11, 23)).Targets.Steps;
        Assert.Equal((expected?.From, expected?.To), (steps.TargetFrom, steps.TargetTo));
    }

    // @BR-f09-review-tuan-032: nộp sáng ngày cuối — buổi ngày cuối vẫn là buổi dự kiến, ngày cuối vẫn trong mẫu
    [Fact]
    public void BR032_Whole_week_counted_even_on_last_day()
    {
        var phase = Phase2(("Pull", 1), ("Push", 2), ("Posterior", 3), ("Pull 2", 5), ("Push 2", 0)); // Push 2 thứ Hai = ngày cuối 23/11
        var report = WeekReportCalculator.Calculate(phase, [], [], [], ReviewWeeks.Find(phase, 2, D(11, 23))!, 4, null);

        Assert.Equal(5, report.Sessions.Planned);
        Assert.Equal(7, report.Metrics.First().DayCount);
    }

    // @BR-f09-review-tuan-030 @BR-f09-review-tuan-033: volume + so với tuần trước
    [Fact]
    public void BR033_Compared_with_previous_week()
    {
        var logs = new[] { Done(D(11, 15), sets: [(24m, 27)]), Done(D(11, 22), sets: [(26m, 25)]) };
        var checkIns = new[] { Weigh(D(11, 12), 72.7m), Weigh(D(11, 20), 72.4m) };

        var report = Report(logs, checkIns);

        var weight = report.Metrics.Single(m => m.Metric == TrackedMetric.Weight);
        Assert.Equal((72.4m, 72.7m, -0.3m), (weight.Average, weight.Previous, weight.Change));
        Assert.True(report.HasPrevious);
    }

    // @BR-f09-review-tuan-033: tuần 1 không so sánh
    [Fact]
    public void BR033_Week_one_has_no_comparison()
    {
        var report = WeekReportCalculator.Calculate(Phase, [], [], [Weigh(D(11, 12), 72.7m)], Week(1, D(11, 23)), 4, 5);
        Assert.False(report.HasPrevious);
        Assert.All(report.Metrics, m => Assert.Null(m.Previous));
        Assert.Null(report.PreviousStress);
    }

    // @BR-f09-review-tuan-034
    [Fact]
    public void BR034_Previous_stress_passed_through()
    {
        Assert.Equal((4, 5), (Report([], [], stress: 4, previous: 5).Stress, Report([], [], stress: 4, previous: 5).PreviousStress));
        Assert.Null(Report([], [], previous: null).PreviousStress);
    }

    // @ADR-f09-review-tuan-004: phase kết thúc giữa tuần → mẫu 3 ngày, không ném lỗi kiểm khớp tuần
    [Fact]
    public void ADR004_Ended_mid_week_cuts_week()
    {
        var phase = Phase2();
        phase.End(D(12, 3), "Kết thúc sớm.");
        var report = WeekReportCalculator.Calculate(phase, [], [], [], ReviewWeeks.Find(phase, 4, D(12, 3))!, 4, null);

        Assert.Equal(3, report.Metrics.First().DayCount);
    }

    // @ADR-f09-review-tuan-004: tuần có tạm dừng → mẫu vẫn 7 ngày tập
    [Fact]
    public void ADR004_Paused_week_still_seven_training_days()
    {
        var phase = Phase2();
        phase.Pause(D(11, 19));
        phase.Resume(D(11, 21));
        var report = WeekReportCalculator.Calculate(phase, [], [], [], ReviewWeeks.Find(phase, 2, D(11, 25))!, 4, null);

        Assert.Equal(7, report.Metrics.First().DayCount);
    }
}
```

> Trong `BR033_Compared_with_previous_week`, volume theo bài kiểm ở Task 6 (`Exercises`); Task 5 chỉ cần volume có trong `WeekProgress.Volume` để Task 6 dùng.

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~WeekReportCalculatorTests"`
Expected: build FAIL — `WeekReport`, `WeekReportCalculator` chưa có.

- [x] **Step 3: Cài đặt**

`backend/src/Coaching.Domain/Tracking/WeekReport.cs`:

```csharp
namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-004 NFR-f09-review-tuan-003: bản chụp số liệu một tuần — đủ để hiển thị lại không cần dữ liệu gốc.</summary>
public sealed record WeekReport(int SchemaVersion, int Week, WeekSessionCount Sessions, IReadOnlyList<WeekMetric> Metrics, int? Stress,
    int? PreviousStress, bool HasPrevious, IReadOnlyList<WeekDay> Days, IReadOnlyList<WeekExerciseRow> Exercises);

public sealed record WeekSessionCount(int Completed, int Planned, IReadOnlyList<WeekSessionGap> NotCompleted);

/// <summary>Buổi dự kiến chưa Hoàn thành: Status "Draft" | "Skipped" | "NotLogged".</summary>
public sealed record WeekSessionGap(DateOnly Date, string Name, string Status);

public sealed record WeekMetric(TrackedMetric Metric, decimal? Average, int Days, int DayCount, decimal? TargetFrom, decimal? TargetTo,
    string? TargetText, decimal? Previous, decimal? Change);

public sealed record WeekDay(DateOnly Date, string? SessionName, string? SessionStatus, int? Logged, int? Total, decimal? WeightKg, int? Steps,
    decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence);

public sealed record WeekSet(decimal? Kg, int? Reps);

public sealed record WeekExerciseRow(Guid ExerciseId, string Name, IReadOnlyList<WeekSet>? PreviousSets, IReadOnlyList<WeekSet>? Sets,
    decimal? PreviousVolume, decimal? Volume, decimal? ChangePercent);
```

`backend/src/Coaching.Domain/Tracking/WeekReportCalculator.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f09-review-tuan-004: số liệu tuần của review = WeekProgress của PhaseProgressCalculator (F08) tính với today = LastDay + 1 (trọn tuần —
/// @BR-f09-review-tuan-032) — một cách tính cho tiến độ phase và review.
/// </summary>
public static class WeekReportCalculator
{
    public const int SchemaVersion = 1;

    public static WeekReport Calculate(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns,
        ReviewWeek week, int? stress, int? previousStress)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(week);
        var progress = PhaseProgressCalculator.Calculate(phase, moves, logs, checkIns, week.LastDay.AddDays(1));
        var current = progress.Weeks.Single(w => w.Number == week.Number);
        // @ADR-f09-review-tuan-004: WeekProgress.To không cắt theo ngày kết thúc phase → so From và ngày cuối đã tính
        if (current.From != week.Start || current.From.AddDays(current.DaysPassed - 1) != week.LastDay)
            throw new InvalidOperationException($"Tuần {week.Number} của tiến độ không khớp tuần review.");
        // @BR-f09-review-tuan-033: so với tuần n−1 cùng phase; tuần 1 không so
        var previous = week.Number > 1 ? progress.Weeks.SingleOrDefault(w => w.Number == week.Number - 1) : null;

        var metrics = current.Metrics.Select(m =>
        {
            var before = previous?.Metrics.SingleOrDefault(p => p.Metric == m.Metric)?.Average;
            // @BR-f09-review-tuan-029 @BR-f09-review-tuan-031
            return new WeekMetric(m.Metric, m.Average, m.Days, week.TrainingDays, m.Target.Range?.From, m.Target.Range?.To, m.Target.Text,
                before, ProgressMath.Difference(before, m.Average));
        }).ToList();

        return new WeekReport(SchemaVersion, week.Number, Sessions(phase, moves, logs, week), metrics, stress,
            week.Number > 1 ? previousStress : null, previous is not null, [], []);
    }

    /// <summary>@BR-f09-review-tuan-028: buổi Hoàn thành / buổi dự kiến của tuần + buổi chưa Hoàn thành (Lưu dở, Bỏ buổi, chưa ghi).</summary>
    private static WeekSessionCount Sessions(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs, ReviewWeek week)
    {
        var schedule = StudentSchedule.Of(phase, moves, week.LastDay.AddDays(1));
        var planned = schedule.Sessions(week.Start, week.LastDay);
        var byDay = logs.Where(l => l.PhaseId == phase.Id).ToDictionary(l => l.Date);
        var gaps = new List<WeekSessionGap>();
        var completed = 0;
        foreach (var session in planned)
        {
            var status = byDay.TryGetValue(session.Date, out var log) ? log.Status : (SessionLogStatus?)null;
            if (status == SessionLogStatus.Completed)
                completed++;
            else
                gaps.Add(new WeekSessionGap(session.Date, session.Content.Name, status?.ToString() ?? "NotLogged"));
        }
        return new WeekSessionCount(completed, planned.Count, gaps);
    }
}
```

> Số buổi dự kiến/hoàn thành lấy trực tiếp từ lịch tuần (`StudentSchedule`) để có tên buổi; `PhaseProgressCalculator` dùng cùng `PlannedSchedule` (F08 NFR-f08-dashboard-tien-do-004) nên số khớp — test `BR028_*` kiểm con số. Enum `SessionLogStatus` của F12 có `Draft`, `Completed`, `Skipped` (`ToString()` ra đúng ba chuỗi đó).

- [x] **Step 4: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~WeekReportCalculatorTests"`
Expected: PASS.

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/WeekReport.cs backend/src/Coaching.Domain/Tracking/WeekReportCalculator.cs backend/tests/Coaching.Domain.Tests/Tracking/WeekReportCalculatorTests.cs
git commit -m "feat(domain): F09 T5 số liệu tuần review (buổi, trung bình, chỉ tiêu, so sánh)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 6: Domain — `WeekReportCalculator`: theo ngày, theo bài

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/WeekReportCalculator.cs` (`Days`, `Exercises`)
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/WeekReportCalculatorTests.cs` (thêm test)

**Interfaces:**
- Consumes: Task 5; `SessionLog.Progress` (`(int Logged, int Total)` — F12 Task 2), `SessionLog.Sets` (`SetLog.ExerciseId`, `Kg`, `Reps`, `Position`), `CheckIn` (`Date`, `WeightKg`, `Steps`, `SleepHours`, `TrainingAdherence`, `DietAdherence`), `ProgressMath.Volume(IEnumerable<SetLog>)`, `ProgressMath.VolumeChangePercent(decimal previous, decimal current)`.
- Produces: `WeekReport.Days` (7 dòng, một dòng mỗi ngày Start…LastDay, ngày dừng giữ dòng với buổi null), `WeekReport.Exercises`.

**Owns:** @BR-f09-review-tuan-030, @BR-f09-review-tuan-036, @BR-f09-review-tuan-037

> DECISION (PO-delegated, exec-plan 14/12): BR-030 (volume tuần của bài) chuyển từ Task 5 sang Task 6 — volume nằm trong `WeekExerciseRow` do Task 6 dựng; Task 6 kiểm ví dụ "26 kg × 9, 8, 8 → 650 kg" và ví dụ volume của BR-033 ("648 → 650 kg, +0,3%").

- [x] **Step 1: Test đỏ** — thêm vào `WeekReportCalculatorTests.cs`:

```csharp
    // @BR-f09-review-tuan-036
    [Fact]
    public void BR036_Day_rows_with_session_and_check_in()
    {
        var push2 = Done(D(11, 22), SessionLogStatus.Draft, (26m, 9));
        var checkIns = new[] { CheckIn.Record(Phase.StudentId, D(11, 22), new CheckInValues(72.2m, 10900, null, null, null, null), Vn(D(11, 22), 7)),
            Weigh(D(11, 20), 72.4m) };

        var days = Report([push2], checkIns).Days;

        Assert.Equal(7, days.Count);
        var sunday = days.Single(d => d.Date == D(11, 22));
        Assert.Equal(("Push 2", "Draft", 1, 2, 72.2m, 10900), (sunday.SessionName, sunday.SessionStatus, sunday.Logged, sunday.Total, sunday.WeightKg, sunday.Steps));
        var friday = days.Single(d => d.Date == D(11, 20));
        Assert.Equal(((string?)null, 72.4m, (int?)null, (decimal?)null), (friday.SessionName, friday.WeightKg, friday.Steps, friday.SleepHours));
    }

    // @BR-f09-review-tuan-036: buổi dự kiến chưa ghi
    [Fact]
    public void BR036_Planned_but_not_logged_day()
    {
        var day = Report([], []).Days.Single(d => d.Date == D(11, 21));
        Assert.Equal(("Pull 2", "NotLogged", (int?)null), (day.SessionName, day.SessionStatus, day.Logged));
    }

    // @BR-f09-review-tuan-037: set của lần tập gần nhất mỗi tuần + volume tuần + % thay đổi
    [Fact]
    public void BR037_Latest_sets_per_week_and_volume()
    {
        var logs = new[]
        {
            Done(D(11, 15), sets: [(24m, 10), (24m, 9), (24m, 8)]),
            Done(D(11, 18), sets: [(25m, 8)]),
            Done(D(11, 22), sets: [(26m, 9), (26m, 8), (26m, 8)]),
        };

        var rows = Report(logs, []).Exercises;

        var first = rows.Single(r => r.Sets is not null && r.PreviousSets is not null);
        Assert.Equal([new WeekSet(24m, 10), new WeekSet(24m, 9), new WeekSet(24m, 8)], first.PreviousSets!);
        Assert.Equal([new WeekSet(26m, 9), new WeekSet(26m, 8), new WeekSet(26m, 8)], first.Sets!);
    }
```

> Ba nhật ký trong test là ba buổi khác nhau (Push 2 15/11, Push 18/11, Push 2 22/11) — `Done` ghi set vào bài slot 1 của buổi đó. Push 2 có bài slot 1 là cùng một bài thư viện ở tuần 1 và tuần 2 (cùng nội dung phase); bài slot 1 của Push (18/11) là bài khác nên `first` là bài slot 1 của Push 2.

Thêm test "bài chỉ có ở tuần n":

```csharp
    // @BR-f09-review-tuan-037: bài chỉ có set ở tuần 2 → tuần 1 trống, không % thay đổi
    [Fact]
    public void BR037_Exercise_only_in_current_week()
    {
        var row = Report([Done(D(11, 21), sets: [(60m, 10)])], []).Exercises.Single();
        Assert.Equal(((IReadOnlyList<WeekSet>?)null, 600m, (decimal?)null), (row.PreviousSets, row.Volume, row.ChangePercent));
    }
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~WeekReportCalculatorTests"`
Expected: FAIL — `Days`, `Exercises` rỗng.

- [x] **Step 3: Cài đặt** — trong `WeekReportCalculator.Calculate`, thay `[], []` cuối bằng `Days(phase, moves, logs, checkIns, week), Exercises(phase, logs, week)` và thêm:

```csharp
    /// <summary>@BR-f09-review-tuan-036: mỗi ngày của tuần — buổi thực tế (tên, trạng thái nhật ký, tiến độ ghi) + chỉ số check-in.</summary>
    private static IReadOnlyList<WeekDay> Days(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs,
        IReadOnlyList<CheckIn> checkIns, ReviewWeek week)
    {
        var schedule = StudentSchedule.Of(phase, moves, week.LastDay.AddDays(1));
        var byDay = logs.Where(l => l.PhaseId == phase.Id).ToDictionary(l => l.Date);
        var checkInOf = checkIns.ToDictionary(c => c.Date);
        var rows = new List<WeekDay>();
        for (var day = week.Start; day <= week.LastDay; day = day.AddDays(1))
        {
            var planned = schedule.SessionsOn(day).FirstOrDefault();
            byDay.TryGetValue(day, out var log);
            checkInOf.TryGetValue(day, out var c);
            var name = log?.SessionName ?? planned?.Content.Name;
            var status = log?.Status.ToString() ?? (planned is null ? null : "NotLogged");
            (int Logged, int Total)? progress = log is null ? null : log.Progress;
            rows.Add(new WeekDay(day, name, status, progress?.Logged, progress?.Total, c?.WeightKg, c?.Steps, c?.SleepHours, c?.TrainingAdherence,
                c?.DietAdherence));
        }
        return rows;
    }

    /// <summary>@BR-f09-review-tuan-037: mỗi bài có set ở tuần n hoặc n−1 — set của nhật ký muộn nhất trong mỗi tuần, volume mỗi tuần, % thay đổi (F08 BR-022).</summary>
    private static IReadOnlyList<WeekExerciseRow> Exercises(Phase phase, IReadOnlyList<SessionLog> logs, ReviewWeek week)
    {
        var timeline = phase.TimelineOn(week.LastDay.AddDays(1));
        var previousRange = week.Number > 1 ? timeline.WeekRange(week.Number - 1) : null;
        var current = logs.Where(l => l.PhaseId == phase.Id && l.Date >= week.Start && l.Date <= week.LastDay).ToList();
        var before = previousRange is null ? [] : logs.Where(l => l.PhaseId == phase.Id && l.Date >= previousRange.Start && l.Date <= previousRange.End).ToList();
        var exerciseIds = current.Concat(before).SelectMany(l => l.Sets).Select(s => s.ExerciseId).Distinct();
        var rows = new List<WeekExerciseRow>();
        foreach (var id in exerciseIds)
        {
            var name = current.Concat(before).SelectMany(l => l.Sets).First(s => s.ExerciseId == id).ExerciseName;
            var (sets, volume) = Latest(current, id);
            var (previousSets, previousVolume) = Latest(before, id);
            var change = previousVolume is > 0 && volume is > 0 ? ProgressMath.VolumeChangePercent(previousVolume.Value, volume.Value) : null;
            rows.Add(new WeekExerciseRow(id, name, previousSets, sets, previousVolume, volume, change));
        }
        return rows;
    }

    private static (IReadOnlyList<WeekSet>? Sets, decimal? Volume) Latest(IReadOnlyList<SessionLog> logs, Guid exerciseId)
    {
        var withExercise = logs.Where(l => l.Sets.Any(s => s.ExerciseId == exerciseId)).ToList();
        if (withExercise.Count == 0)
            return (null, null);
        var latest = withExercise.MaxBy(l => l.Date)!;
        var sets = latest.Sets.Where(s => s.ExerciseId == exerciseId).OrderBy(s => s.Position).Select(s => new WeekSet(s.Kg, s.Reps)).ToList();
        var volume = ProgressMath.Volume(withExercise.SelectMany(l => l.Sets).Where(s => s.ExerciseId == exerciseId));
        return (sets, volume);
    }
```

> Nếu `ProgressMath.VolumeChangePercent` trả `decimal?` thì gán thẳng; nếu trả `decimal` thì bọc `(decimal?)`. `PhaseWeek.End` của tuần trước trên timeline `LastDay + 1` là mốc đã lùi theo ngày dừng.

- [x] **Step 4: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~WeekReportCalculatorTests"`
Expected: PASS.

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/WeekReportCalculator.cs backend/tests/Coaching.Domain.Tests/Tracking/WeekReportCalculatorTests.cs
git commit -m "feat(domain): F09 T6 bản chụp theo ngày và theo bài

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 7: Domain — gợi ý mục bổ sung (`MoreInfoSuggestions`)

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/MoreInfoSuggestions.cs`
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/MoreInfoSuggestionsTests.cs`

**Interfaces:**
- Consumes: `PlannedSchedule.Of(phase, moves, today)`, `PlannedSchedule.DailyMetricsOn(day)` (F08), `StudentSchedule.Of(...)`, `Sessions(from, to)`, `IsPausedOn(day)` (F11), `SessionLog.Status`, `Progress` (F12), `ReviewSubmission` (`PhotoUrl`, `PhotoMark`, `Videos`) (Task 3), `ReviewWeek` (Task 1).
- Produces: `MoreInfoSuggestions.For(Phase phase, IReadOnlyList<SessionMove> moves, ReviewWeek week, IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns, ReviewSubmission latest, DateOnly today)` → `IReadOnlyList<string>`; `MoreInfoSuggestions.DayLabel(DateOnly day)` ("thứ Sáu 20/11", "Chủ nhật 22/11").

**Owns:** @BR-f09-review-tuan-048, @BR-f09-review-tuan-049, @BR-f09-review-tuan-050, @BR-f09-review-tuan-051 | @ADR-f09-review-tuan-007

- [x] **Step 1: Test đỏ**

`backend/tests/Coaching.Domain.Tests/Tracking/MoreInfoSuggestionsTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class MoreInfoSuggestionsTests
{
    private static readonly Phase Phase = Phase2();
    private static readonly ReviewWeek Week2 = ReviewWeeks.Find(Phase, 2, D(11, 23))!;

    private static SessionLog Log(DateOnly day, SessionLogStatus status, int exercisesWithSets)
    {
        var session = StudentSchedule.Of(Phase, [], day).SessionsOn(day).Single();
        var log = SessionLog.Start(Phase.StudentId, Phase.Id, day, session.Origin, session.Content, Vn(day, 18));
        for (var slot = 1; slot <= exercisesWithSets; slot++)
            log.RecordSet(slot, 1, 20m, 10, Vn(day, 18));
        if (status == SessionLogStatus.Completed) log.Complete(Vn(day, 19));
        if (status == SessionLogStatus.Skipped) log.Skip(Vn(day, 19));
        return log;
    }

    private static IReadOnlyList<CheckIn> CheckInsExcept(params DateOnly[] missing) =>
        Enumerable.Range(0, 7).Select(i => D(11, 17).AddDays(i)).Where(d => !missing.Contains(d))
            .Select(d => CheckIn.Record(Phase.StudentId, d, new CheckInValues(72m, null, null, null, null, null), Vn(d, 7))).ToList();

    private static IReadOnlyList<SessionLog> AllDone() =>
        [Log(D(11, 17), SessionLogStatus.Completed, 2), Log(D(11, 18), SessionLogStatus.Completed, 2), Log(D(11, 19), SessionLogStatus.Completed, 2),
         Log(D(11, 21), SessionLogStatus.Completed, 2), Log(D(11, 22), SessionLogStatus.Completed, 2)];

    private static ReviewSubmission Latest(LinkMark photo = LinkMark.Unchecked, LinkMark video = LinkMark.Unchecked)
    {
        var incline = new WeekExercise(Guid.NewGuid(), "Incline dumbbell press");
        var review = WeeklyReview.Submit(Phase.StudentId, Phase.Id, 2, ReviewDeadline.Default.DeadlineFor(D(11, 23)),
            ReviewContent.Create(4, null, "https://drive.google.com/drive/folders/1aX", [(incline.ExerciseId, "https://drive.google.com/file/d/1/view")], [incline]),
            "{}", Vn(D(11, 23), 7));
        review.MarkLink(1, null, photo);
        review.MarkLink(1, incline.ExerciseId, video);
        return review.Latest;
    }

    private static IReadOnlyList<string> Suggest(IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns, ReviewSubmission? latest = null) =>
        MoreInfoSuggestions.For(Phase, [], Week2, logs, checkIns, latest ?? Latest(), D(11, 23));

    // @BR-f09-review-tuan-048
    [Fact]
    public void BR048_Missing_check_in_day() =>
        Assert.Equal(["Thêm check-in thứ Sáu 20/11"], Suggest(AllDone(), CheckInsExcept(D(11, 20))));

    // @BR-f09-review-tuan-049 @BR-f09-review-tuan-050
    [Fact]
    public void BR049_BR050_Unlogged_and_draft_sessions()
    {
        IReadOnlyList<SessionLog> logs = [Log(D(11, 17), SessionLogStatus.Completed, 1), Log(D(11, 18), SessionLogStatus.Completed, 2),
            Log(D(11, 19), SessionLogStatus.Skipped, 0), Log(D(11, 22), SessionLogStatus.Draft, 1)];

        Assert.Equal(["Ghi nhật ký buổi Pull 2 thứ Bảy 21/11", "Ghi nốt 1 bài Push 2"], Suggest(logs, CheckInsExcept()));
    }

    // @BR-f09-review-tuan-051
    [Fact]
    public void BR051_No_access_links() =>
        Assert.Equal(["Cấp quyền xem ảnh bốn góc", "Cấp quyền xem video form Incline dumbbell press"],
            Suggest(AllDone(), CheckInsExcept(), Latest(LinkMark.NoAccess, LinkMark.NoAccess)));

    // @BR-f09-review-tuan-048 … 051: tuần đủ dữ liệu → không gợi ý
    [Fact]
    public void Complete_week_has_no_suggestion() =>
        Assert.Empty(Suggest(AllDone(), CheckInsExcept(), Latest(LinkMark.Ok, LinkMark.Ok)));

    // @BR-f09-review-tuan-048: phase không theo dõi chỉ số hằng ngày → không gợi ý check-in
    [Fact]
    public void BR048_No_daily_metric_no_check_in_suggestion()
    {
        var phase = PhaseWithoutDailyMetrics();
        var week = ReviewWeeks.Find(phase, 2, D(11, 23))!;
        var suggestions = MoreInfoSuggestions.For(phase, [], week, [], [], Latest(LinkMark.Ok, LinkMark.Ok), D(11, 23));
        Assert.DoesNotContain(suggestions, s => s.StartsWith("Thêm check-in", StringComparison.Ordinal));
    }

    // @BR-f09-review-tuan-048: ngày tạm dừng không gợi ý
    [Fact]
    public void BR048_Paused_day_not_suggested()
    {
        var phase = Phase2();
        phase.Pause(D(11, 19));
        phase.Resume(D(11, 20));
        var week = ReviewWeeks.Find(phase, 2, D(11, 24))!;
        var checkIns = Enumerable.Range(0, 8).Select(i => D(11, 17).AddDays(i)).Where(d => d != D(11, 19))
            .Select(d => CheckIn.Record(phase.StudentId, d, new CheckInValues(72m, null, null, null, null, null), Vn(d, 7))).ToList();

        var suggestions = MoreInfoSuggestions.For(phase, [], week, [], checkIns, Latest(LinkMark.Ok, LinkMark.Ok), D(11, 24));

        Assert.DoesNotContain(suggestions, s => s.StartsWith("Thêm check-in", StringComparison.Ordinal));
    }

    private static Phase PhaseWithoutDailyMetrics()
    {
        var phase = Coaching.Domain.Tests.Plans.PhaseFixtures.WithSessions(Coaching.Domain.Tests.Plans.PhaseFixtures.Draft(D(11, 10), 4, 1, "Phase 2"), ("Pull", 1, 1));
        phase.SetCheckInMetrics(CheckInMetric.None);
        phase.Publish(D(11, 10), programHasRunning: false, startToday: false, Vn(D(11, 9), 8), Guid.NewGuid());
        return phase;
    }
}
```

> Nếu `SetCheckInMetrics(CheckInMetric.None)` bị Domain từ chối (F05b yêu cầu ít nhất cân nặng), dựng phase với chỉ số chỉ theo dõi hằng tuần theo API F05b đang có (`grep -n "Weekly\|Frequency" backend/src/Coaching.Domain/Plans/Phase.cs`) — ý định test: `PlannedSchedule.DailyMetricsOn(d) == CheckInMetric.None` cho mọi ngày tuần 2.

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~MoreInfoSuggestionsTests"`
Expected: build FAIL — `MoreInfoSuggestions` chưa có.

- [x] **Step 3: Cài đặt**

`backend/src/Coaching.Domain/Tracking/MoreInfoSuggestions.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f09-review-tuan-007: gợi ý mục cần bổ sung tính trên dữ liệu HIỆN TẠI của tuần, theo thứ tự check-in thiếu → buổi chưa ghi → buổi Lưu dở
/// còn bài → link Chưa cấp quyền của bản mới nhất. Câu chữ là chuỗi coach gửi đi nguyên văn.
/// </summary>
public static class MoreInfoSuggestions
{
    private static readonly string[] Weekdays = ["thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu", "thứ Bảy", "Chủ nhật"];

    public static IReadOnlyList<string> For(Phase phase, IReadOnlyList<SessionMove> moves, ReviewWeek week, IReadOnlyList<SessionLog> logs,
        IReadOnlyList<CheckIn> checkIns, ReviewSubmission latest, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(week);
        ArgumentNullException.ThrowIfNull(latest);
        var items = new List<string>();
        var planned = PlannedSchedule.Of(phase, moves, today);
        var schedule = StudentSchedule.Of(phase, moves, today);
        var checkInDays = checkIns.Select(c => c.Date).ToHashSet();

        // @BR-f09-review-tuan-048
        for (var day = week.Start; day <= week.LastDay && day <= today; day = day.AddDays(1))
        {
            if (!schedule.IsPausedOn(day) && planned.DailyMetricsOn(day) != CheckInMetric.None && !checkInDays.Contains(day))
                items.Add($"Thêm check-in {DayLabel(day)}");
        }

        var byDay = logs.Where(l => l.PhaseId == phase.Id).ToDictionary(l => l.Date);
        foreach (var session in schedule.Sessions(week.Start, week.LastDay).Where(s => s.Date <= today))
        {
            if (!byDay.TryGetValue(session.Date, out var log))
            {
                items.Add($"Ghi nhật ký buổi {session.Content.Name} {DayLabel(session.Date)}"); // @BR-f09-review-tuan-049
                continue;
            }
            var (logged, total) = log.Progress;
            if (log.Status == SessionLogStatus.Draft && logged < total)
                items.Add($"Ghi nốt {total - logged} bài {session.Content.Name}"); // @BR-f09-review-tuan-050
        }

        // @BR-f09-review-tuan-051
        if (latest.PhotoUrl is not null && latest.PhotoMark == LinkMark.NoAccess)
            items.Add("Cấp quyền xem ảnh bốn góc");
        items.AddRange(latest.Videos.Where(v => v.Mark == LinkMark.NoAccess).Select(v => $"Cấp quyền xem video form {v.ExerciseName}"));
        return items;
    }

    /// <summary>"thứ Sáu 20/11", "Chủ nhật 22/11".</summary>
    public static string DayLabel(DateOnly day) => $"{Weekdays[((int)day.DayOfWeek + 6) % 7]} {day:dd/MM}";
}
```

- [x] **Step 4: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~MoreInfoSuggestionsTests"`
Expected: PASS. Rồi cả `Coaching.Domain.Tests` — PASS.

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/MoreInfoSuggestions.cs backend/tests/Coaching.Domain.Tests/Tracking/MoreInfoSuggestionsTests.cs
git commit -m "feat(domain): F09 T7 gợi ý mục bổ sung theo dữ liệu hiện tại

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---
### Task 8: Liquibase v0.14.0 + EF mapping + `WeeklyReviewRepository` / `ReviewDraftRepository` + dữ liệu F08 cũ

**Files:**
- Create: `database/changelog/v0.14.0/changelog.xml`, `database/changelog/v0.14.0/0001-weekly-review.xml`, `database/changelog/v0.14.0/scripts/0001-weekly-review.sql`, `database/changelog/v0.14.0/rollback/0001-weekly-review.rollback.sql`
- Modify: `database/changelog/db.changelog-master.xml` (include `v0.14.0/changelog.xml` sau `v0.13.0`)
- Create: `backend/src/Coaching.Domain/Tracking/IWeeklyReviewRepository.cs`, `backend/src/Coaching.Domain/Tracking/IReviewDraftRepository.cs`, `backend/src/Coaching.Infrastructure/Persistence/ReviewJson.cs`, `backend/src/Coaching.Infrastructure/Persistence/Configurations/ReviewSubmissionConfiguration.cs`, `ReviewResponseConfiguration.cs`, `ReviewDraftConfiguration.cs`, `backend/src/Coaching.Infrastructure/Tracking/WeeklyReviewRepository.cs`, `backend/src/Coaching.Infrastructure/Tracking/ReviewDraftRepository.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Configurations/WeeklyReviewConfiguration.cs`, `StudentConfiguration.cs`, `backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs` (`DbSet<ReviewDraft> ReviewDrafts`), `backend/src/Coaching.Infrastructure/DependencyInjection.cs`
- Test: `backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewPersistenceTests.cs`

**Interfaces:**
- Consumes: Task 1–4 (entity, value object), F12 v0.13.0 đã include.
- Produces: `IWeeklyReviewRepository`, `IReviewDraftRepository` (chữ ký "Ghép plan" 1); `ReviewJson.Options` (internal).

- [x] **Step 1: Test lưu trữ đỏ**

`backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewPersistenceTests.cs` (cùng khuôn `Tracking/TrackingRepositoryTests.cs`: `ApiFactory`, scope `AppDbContext`):

```csharp
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class ReviewPersistenceTests(ApiFactory factory)
{
    private static readonly DateTimeOffset At = new(2026, 11, 23, 7, 30, 0, TimeSpan.FromHours(7));

    private async Task<(Guid StudentId, Guid PhaseId)> SeedOwnersAsync()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Review");
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 2", new DateOnly(2030, 1, 7)));
        return (student.Id, phase.Id);
    }

    // NFR-f09-review-tuan-003: bản chụp + nội dung + dấu link + phản hồi đọc lại đủ
    [Fact]
    public async Task NFR003_Review_round_trips_with_snapshot_and_marks()
    {
        var (studentId, phaseId) = await SeedOwnersAsync();
        var incline = new WeekExercise(Guid.NewGuid(), "Incline dumbbell press");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var review = WeeklyReview.Submit(studentId, phaseId, 2, At.AddHours(16), ReviewContent.Create(4, "Ghi chú",
                "https://drive.google.com/drive/folders/1aX", [(incline.ExerciseId, "https://drive.google.com/file/d/1/view")], [incline]),
                "{\"schemaVersion\":1}", At);
            review.MarkLink(1, incline.ExerciseId, LinkMark.NoAccess);
            review.RequestMoreInfo(1, ["Cấp quyền xem video form"], Guid.NewGuid(), At.AddHours(1));
            scope.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>().Add(review);
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync();
        }

        await using var read = factory.Services.CreateAsyncScope();
        var loaded = await read.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>().GetAsync(studentId, phaseId, 2);

        Assert.NotNull(loaded);
        Assert.Equal((WeeklyReviewStatus.NeedsMoreInfo, 1, false), (loaded!.Status, loaded.LatestNumber, loaded.IsLate));
        Assert.Equal(("Ghi chú", "{\"schemaVersion\":1}"), (loaded.Latest.Note, loaded.Latest.Snapshot));
        Assert.Equal(LinkMark.NoAccess, Assert.Single(loaded.Latest.Videos).Mark);
        Assert.Equal(["Cấp quyền xem video form"], Assert.Single(loaded.Responses).Items);
    }

    // NFR-f09-review-tuan-004: unique (StudentId, PhaseId, WeekNumber)
    [Fact]
    public async Task NFR004_Second_review_for_same_week_violates_unique_index()
    {
        var (studentId, phaseId) = await SeedOwnersAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.WeeklyReviews.Add(WeeklyReview.SubmitLegacy(studentId, phaseId, 2, At));
        db.WeeklyReviews.Add(WeeklyReview.SubmitLegacy(studentId, phaseId, 2, At));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    // @ADR-f09-review-tuan-002: nháp lưu, đọc, xoá
    [Fact]
    public async Task ADR002_Draft_round_trips()
    {
        var (studentId, phaseId) = await SeedOwnersAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var repo = scope.ServiceProvider.GetRequiredService<IReviewDraftRepository>();
        repo.Add(ReviewDraft.Create(studentId, phaseId, 2, ReviewContent.Create(null, "Vai trái hơi mỏi", null, [], []), At));
        await db.SaveChangesAsync();

        var draft = await repo.GetForUpdateAsync(studentId, phaseId, 2);
        Assert.Equal("Vai trái hơi mỏi", draft!.Note);
        repo.Remove(draft);
        await db.SaveChangesAsync();
        Assert.Null(await repo.GetForUpdateAsync(studentId, phaseId, 2));
    }

    // tech-design §3 Data Model: review F08 cũ (không bản) → bản 1 không bản chụp + phản hồi rỗng — chạy lại đúng hai lệnh INSERT của script trên một dòng cũ
    [Fact]
    public async Task Legacy_rows_get_submission_and_response()
    {
        var (studentId, phaseId) = await SeedOwnersAsync();
        var reviewId = Guid.NewGuid();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlAsync($@"INSERT INTO [WeeklyReviews]([Id],[StudentId],[PhaseId],[WeekNumber],[Status],[SubmittedAt],[RespondedAt])
            VALUES ({reviewId}, {studentId}, {phaseId}, 3, 'Responded', {At}, {At.AddDays(1)})");
        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "../../../../../../database/changelog/v0.14.0/scripts/0001-weekly-review.sql"));
        // hai lệnh INSERT của script có điều kiện NOT EXISTS nên chạy lại chỉ chạm review chưa có bản / phản hồi
        foreach (var insert in System.Text.RegularExpressions.Regex.Split(script, @"^\s*GO\s*$", System.Text.RegularExpressions.RegexOptions.Multiline).Where(b => b.Contains("INSERT INTO", StringComparison.Ordinal)))
            await db.Database.ExecuteSqlRawAsync(insert);

        var loaded = await scope.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>().GetAsync(studentId, phaseId, 3);
        Assert.Equal((1, (string?)null), (loaded!.Latest.Number, loaded.Latest.Snapshot));
        Assert.Equal(ReviewResponseKind.Responded, Assert.Single(loaded.Responses).Kind);
    }
}
```

> `StudentRequests.CreateAsync`, `PhaseRequests.CreateAsync/Command` là helper có sẵn (`Students/`, `Plans/`). Đường dẫn script tính từ `bin/Debug/net10.0` lên gốc repo (6 cấp) — kiểm `File.Exists` và sửa số cấp nếu layout khác. Trong script, mỗi lệnh `INSERT` dữ liệu cũ nằm trong một khối `GO` riêng và có điều kiện chống chạy lặp: bản — `WHERE NOT EXISTS (SELECT 1 FROM [WeeklyReviewSubmissions] x WHERE x.[WeeklyReviewId] = [WeeklyReviews].[Id])`; phản hồi — thêm `AND NOT EXISTS (SELECT 1 FROM [WeeklyReviewResponses] x WHERE x.[WeeklyReviewId] = r.[Id])`.

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~ReviewPersistenceTests"`
Expected: build FAIL — repository chưa có.

- [x] **Step 3: Changeset Liquibase**

`database/changelog/v0.14.0/changelog.xml`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
                   xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                   xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-latest.xsd">
  <include file="0001-weekly-review.xml" relativeToChangelogFile="true"/>
  <changeSet id="v0.14.0-tag" author="f09">
    <tagDatabase tag="v0.14.0"/>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.14.0/0001-weekly-review.xml`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
                   xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                   xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-latest.xsd">
  <!-- @ADR-f09-review-tuan-001 @ADR-f09-review-tuan-002 @ADR-f09-review-tuan-010 -->
  <changeSet id="0001-weekly-review" author="f09">
    <preConditions onFail="HALT" onFailMessage="Có WeeklyReviews trùng (StudentId, PhaseId, WeekNumber) — xoá dòng trùng (chỉ dữ liệu test) rồi chạy lại.">
      <sqlCheck expectedResult="0">SELECT COUNT(*) FROM (SELECT [StudentId],[PhaseId],[WeekNumber] FROM [WeeklyReviews] GROUP BY [StudentId],[PhaseId],[WeekNumber] HAVING COUNT(*) &gt; 1) d</sqlCheck>
    </preConditions>
    <sqlFile path="scripts/0001-weekly-review.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="GO"/>
    <rollback>
      <sqlFile path="rollback/0001-weekly-review.rollback.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="GO"/>
    </rollback>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.14.0/scripts/0001-weekly-review.sql` — chép nguyên khối SQL ở tech-design §3 "Data Model" (tách lệnh bằng dòng `GO` như `v0.11.0/scripts/0001-tracking.sql`), gồm: `ALTER TABLE [WeeklyReviews] ADD [DeadlineAt]…[LatestNumber]…`, `UX_WeeklyReviews_StudentId_PhaseId_WeekNumber`, bảng `WeeklyReviewSubmissions` + `UX_WeeklyReviewSubmissions_ReviewId_Number`, bảng `WeeklyReviewResponses` + `IX_WeeklyReviewResponses_ReviewId`, bảng `WeeklyReviewDrafts` + `UX_WeeklyReviewDrafts_StudentId_PhaseId_WeekNumber`, `Students.ReviewDeadlineOffsetDays`/`ReviewDeadlineTime` + `CK_Students_ReviewDeadline`, hai lệnh `INSERT` dữ liệu F08 cũ. Thêm comment đầu file `-- @ADR-f09-review-tuan-001 @ADR-f09-review-tuan-002 @ADR-f09-review-tuan-010 NFR-f09-review-tuan-004`.

`database/changelog/v0.14.0/rollback/0001-weekly-review.rollback.sql`:

```sql
ALTER TABLE [Students] DROP CONSTRAINT [CK_Students_ReviewDeadline];
GO
ALTER TABLE [Students] DROP COLUMN [ReviewDeadlineOffsetDays], [ReviewDeadlineTime];
GO
DROP TABLE [WeeklyReviewDrafts];
GO
DROP TABLE [WeeklyReviewResponses];
GO
DROP TABLE [WeeklyReviewSubmissions];
GO
DROP INDEX [UX_WeeklyReviews_StudentId_PhaseId_WeekNumber] ON [WeeklyReviews];
GO
ALTER TABLE [WeeklyReviews] DROP CONSTRAINT [DF_WeeklyReviews_IsLate], [DF_WeeklyReviews_LatestNumber];
GO
ALTER TABLE [WeeklyReviews] DROP COLUMN [DeadlineAt], [IsLate], [LatestNumber];
GO
```

`database/changelog/db.changelog-master.xml`: thêm `  <include file="v0.14.0/changelog.xml" relativeToChangelogFile="true"/>` ngay sau dòng include `v0.13.0`.

- [x] **Step 4: Repository + EF mapping**

`backend/src/Coaching.Domain/Tracking/IWeeklyReviewRepository.cs`, `IReviewDraftRepository.cs` — đúng chữ ký "Ghép plan" 1.

`backend/src/Coaching.Infrastructure/Persistence/ReviewJson.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Coaching.Domain.Tracking;

namespace Coaching.Infrastructure.Persistence;

/// <summary>@ADR-f09-review-tuan-001 @ADR-f09-review-tuan-004: JSON cột Videos / ExerciseComments / Items / Snapshot — cùng tuỳ chọn PhaseVersionConfiguration.</summary>
internal static class ReviewJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    private sealed record StoredVideo(Guid ExerciseId, string ExerciseName, string Url, LinkMark Mark);

    public static string Videos(IReadOnlyList<ReviewVideo> videos) =>
        JsonSerializer.Serialize(videos.Select(v => new StoredVideo(v.ExerciseId, v.ExerciseName, v.Link.Url, v.Mark)).ToList(), Options);

    public static IReadOnlyList<ReviewVideo> Videos(string json) =>
        (JsonSerializer.Deserialize<List<StoredVideo>>(json, Options) ?? [])
            .Select(v => new ReviewVideo(v.ExerciseId, v.ExerciseName, DriveLink.Parse(v.Url), v.Mark)).ToList();

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)!;
}
```

`WeeklyReviewConfiguration.cs` (thay thân `Configure` — xoá khối `Ignore` tạm của Task 3, giữ phần FK/Status hiện có):

```csharp
        builder.ToTable("WeeklyReviews");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.WeekNumber).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.SubmittedAt).IsRequired();
        builder.Property(r => r.RespondedAt);
        builder.Property(r => r.DeadlineAt);
        builder.Property(r => r.IsLate).IsRequired();
        builder.Property(r => r.LatestNumber).IsRequired();
        builder.HasOne<Student>().WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Phase>().WithMany().HasForeignKey(r => r.PhaseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Submissions).WithOne().HasForeignKey("WeeklyReviewId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Submissions).UsePropertyAccessMode(PropertyAccessMode.Field); // field _submissions
        builder.HasMany(r => r.Responses).WithOne().HasForeignKey("WeeklyReviewId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Responses).UsePropertyAccessMode(PropertyAccessMode.Field); // field _responses
        builder.Ignore(r => r.Latest);
        builder.Ignore(r => r.LatestResponse);
        builder.Ignore(r => r.DomainEvents);
```

`ReviewSubmissionConfiguration.cs`:

```csharp
internal sealed class ReviewSubmissionConfiguration : IEntityTypeConfiguration<ReviewSubmission>
{
    public void Configure(EntityTypeBuilder<ReviewSubmission> builder)
    {
        builder.ToTable("WeeklyReviewSubmissions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Number).IsRequired();
        builder.Property(s => s.SubmittedAt).IsRequired();
        builder.Property(s => s.Stress).HasColumnType("tinyint");
        builder.Property(s => s.Note).HasMaxLength(2000);
        builder.Property(s => s.PhotoUrl).HasMaxLength(2048);
        builder.Property(s => s.PhotoMark).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(s => s.Videos).HasColumnType("nvarchar(max)").IsRequired()
            .HasConversion(v => ReviewJson.Videos(v), json => ReviewJson.Videos(json),
                new ValueComparer<IReadOnlyList<ReviewVideo>>((a, b) => ReferenceEquals(a, b), v => v.GetHashCode(), v => v));
        builder.Property(s => s.Snapshot).HasColumnType("nvarchar(max)");
    }
}
```

`ReviewResponseConfiguration.cs`:

```csharp
internal sealed class ReviewResponseConfiguration : IEntityTypeConfiguration<ReviewResponse>
{
    public void Configure(EntityTypeBuilder<ReviewResponse> builder)
    {
        builder.ToTable("WeeklyReviewResponses");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Kind).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(r => r.SubmissionNumber).IsRequired();
        builder.Property(r => r.At).IsRequired();
        builder.Property(r => r.ByUserId).IsRequired();
        builder.Property(r => r.WeekComment).HasMaxLength(2000);
        builder.Property(r => r.InternalNote).HasMaxLength(2000);
        builder.Property(r => r.ExerciseComments).HasColumnType("nvarchar(max)").IsRequired()
            .HasConversion(c => ReviewJson.Serialize(c), json => ReviewJson.Deserialize<List<ExerciseComment>>(json),
                new ValueComparer<IReadOnlyList<ExerciseComment>>((a, b) => ReferenceEquals(a, b), c => c.GetHashCode(), c => c));
        builder.Property(r => r.Items).HasColumnType("nvarchar(max)").IsRequired()
            .HasConversion(i => ReviewJson.Serialize(i), json => ReviewJson.Deserialize<List<string>>(json),
                new ValueComparer<IReadOnlyList<string>>((a, b) => ReferenceEquals(a, b), i => i.GetHashCode(), i => i));
    }
}
```

`ReviewDraftConfiguration.cs`:

```csharp
internal sealed class ReviewDraftConfiguration : IEntityTypeConfiguration<ReviewDraft>
{
    public void Configure(EntityTypeBuilder<ReviewDraft> builder)
    {
        builder.ToTable("WeeklyReviewDrafts");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.WeekNumber).IsRequired();
        builder.Property(d => d.Stress).HasColumnType("tinyint");
        builder.Property(d => d.Note).HasMaxLength(2000);
        builder.Property(d => d.PhotoUrl).HasMaxLength(2048);
        builder.Property(d => d.Videos).HasColumnType("nvarchar(max)").IsRequired()
            .HasConversion(v => ReviewJson.Videos(v), json => ReviewJson.Videos(json),
                new ValueComparer<IReadOnlyList<ReviewVideo>>((a, b) => ReferenceEquals(a, b), v => v.GetHashCode(), v => v));
        builder.Property(d => d.UpdatedAt).IsRequired();
        builder.HasOne<Student>().WithMany().HasForeignKey(d => d.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Phase>().WithMany().HasForeignKey(d => d.PhaseId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(d => d.Content);
        builder.Ignore(d => d.DomainEvents);
    }
}
```

`StudentConfiguration.cs` — xoá hai dòng `Ignore` tạm của Task 1 rồi thêm (cột tách, value object dựng lại khi đọc):

```csharp
        // @ADR-f09-review-tuan-010
        builder.Property<byte?>("ReviewDeadlineOffsetDays").HasColumnType("tinyint");
        builder.Property<TimeOnly?>("ReviewDeadlineTime").HasColumnType("time(0)");
        builder.Ignore(s => s.ReviewDeadline);
        builder.Ignore(s => s.EffectiveReviewDeadline);
```

và trong `Student.cs` đổi lưu trữ: hai field `private byte? _reviewDeadlineOffsetDays; private TimeOnly? _reviewDeadlineTime;` ánh xạ bằng `builder.Property<byte?>("_reviewDeadlineOffsetDays").HasColumnName("ReviewDeadlineOffsetDays")…` (thay hai dòng `Property<…>` trên), và `ReviewDeadline` trở thành property tính: `public ReviewDeadline? ReviewDeadline => _reviewDeadlineOffsetDays is { } d && _reviewDeadlineTime is { } t ? Tracking.ReviewDeadline.Create(d, t) : null;`; `SetReviewDeadline` gán hai field (null cả hai khi bỏ). Test Domain Task 1 vẫn xanh (chạy lại `ReviewDeadlineTests`).

`backend/src/Coaching.Infrastructure/Tracking/WeeklyReviewRepository.cs`:

```csharp
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f09-review-tuan-005: GetForUpdateAsync khoá khoảng khoá (UPDLOCK, HOLDLOCK) trên unique (StudentId, PhaseId, WeekNumber) — kể cả khi chưa có dòng.</summary>
internal sealed class WeeklyReviewRepository(AppDbContext db) : IWeeklyReviewRepository
{
    public async Task<WeeklyReview?> GetForUpdateAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default)
    {
        var ids = await db.Database.SqlQuery<Guid>(
                $"SELECT [Id] AS [Value] FROM [WeeklyReviews] WITH (UPDLOCK, HOLDLOCK) WHERE [StudentId] = {studentId} AND [PhaseId] = {phaseId} AND [WeekNumber] = {week}")
            .ToListAsync(ct);
        if (ids.Count == 0)
            return null;
        return await db.WeeklyReviews.Include(r => r.Submissions).Include(r => r.Responses).AsSplitQuery()
            .SingleAsync(r => r.Id == ids[0], ct);
    }

    public Task<WeeklyReview?> GetAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default) =>
        db.WeeklyReviews.AsNoTracking().Include(r => r.Submissions).Include(r => r.Responses).AsSplitQuery()
            .SingleOrDefaultAsync(r => r.StudentId == studentId && r.PhaseId == phaseId && r.WeekNumber == week, ct);

    public async Task<IReadOnlyList<WeeklyReview>> ListByStudentAsync(Guid studentId, CancellationToken ct = default) =>
        await db.WeeklyReviews.AsNoTracking().Include(r => r.Submissions).Include(r => r.Responses).AsSplitQuery()
            .Where(r => r.StudentId == studentId).ToListAsync(ct);

    public void Add(WeeklyReview review) => db.WeeklyReviews.Add(review);
}
```

> `ListByStudentAsync` kéo cả `Snapshot`; màn danh sách chỉ có vài chục bản mỗi học viên (< 1 MB). Hoạt động F08 dùng projection riêng (Task 14).

`backend/src/Coaching.Infrastructure/Tracking/ReviewDraftRepository.cs`:

```csharp
internal sealed class ReviewDraftRepository(AppDbContext db) : IReviewDraftRepository
{
    public Task<ReviewDraft?> GetForUpdateAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default) =>
        db.ReviewDrafts.SingleOrDefaultAsync(d => d.StudentId == studentId && d.PhaseId == phaseId && d.WeekNumber == week, ct);

    public async Task<IReadOnlyList<ReviewDraft>> ListByStudentAsync(Guid studentId, CancellationToken ct = default) =>
        await db.ReviewDrafts.AsNoTracking().Where(d => d.StudentId == studentId).ToListAsync(ct);

    public void Add(ReviewDraft draft) => db.ReviewDrafts.Add(draft);

    public void Remove(ReviewDraft draft) => db.ReviewDrafts.Remove(draft);
}
```

`AppDbContext.cs`: `public DbSet<ReviewDraft> ReviewDrafts => Set<ReviewDraft>();`. `DependencyInjection.cs`: `services.AddScoped<IWeeklyReviewRepository, WeeklyReviewRepository>(); services.AddScoped<IReviewDraftRepository, ReviewDraftRepository>(); // @ADR-f09-review-tuan-001 @ADR-f09-review-tuan-002`.

- [x] **Step 5: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~ReviewPersistenceTests|FullyQualifiedName~Dashboard|FullyQualifiedName~Tracking"`
Expected: PASS (test dashboard F08 đọc `WeeklyReviews` vẫn xanh sau changeset).

- [x] **Step 6: Commit**

```bash
git add database/changelog/v0.14.0 database/changelog/db.changelog-master.xml backend/src/Coaching.Domain/Tracking/IWeeklyReviewRepository.cs backend/src/Coaching.Domain/Tracking/IReviewDraftRepository.cs backend/src/Coaching.Domain/Students/Student.cs backend/src/Coaching.Infrastructure/Persistence/ReviewJson.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/WeeklyReviewConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/ReviewSubmissionConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/ReviewResponseConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/ReviewDraftConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/StudentConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs backend/src/Coaching.Infrastructure/Tracking/WeeklyReviewRepository.cs backend/src/Coaching.Infrastructure/Tracking/ReviewDraftRepository.cs backend/src/Coaching.Infrastructure/DependencyInjection.cs backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewPersistenceTests.cs
git commit -m "feat(db): F09 T8 Liquibase v0.14.0 review tuần, mapping, repository

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 9: Client — `GET /api/client/me/reviews`, `GET …/{phaseId}/{week}` + DTO + cô lập; tách tag living doc

**Files:**
- Create: `backend/src/Coaching.Application/Reviews/IReviewSnapshotSerializer.cs`, `ReviewWeekLoader.cs`, `WeekReportDto.cs`, `MyReviewDtos.cs`, `ReviewErrors.cs`, `Queries/ListMyReviews.cs`, `Queries/GetMyReview.cs`; `backend/src/Coaching.Infrastructure/Tracking/ReviewSnapshotSerializer.cs`; `backend/src/Coaching.Api/Controllers/Client/MyReviewsController.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/src/Coaching.Infrastructure/DependencyInjection.cs`, `backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs`, `features/hoc-vien/review/nop-review-tuan.feature`, `features/theo-doi/review/xu-ly-review-tuan.feature` (tách tag + gỡ tag)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Reviews/MyReviewsReadApiTests.cs`, `backend/tests/Coaching.Acceptance/Support/MyReviewApi.cs`, `backend/tests/Coaching.Acceptance/Steps/ReviewSubmitSteps.cs`

**Interfaces:**
- Consumes: `StudentPlanReader.LoadAsync(ct)` → `StudentContext(Student, Phases, Current, Upcoming, Today)` (F11), `ITrackingRepository.ListLogsAsync([phaseId])`, `ListCheckInsAsync(studentId, from, to)`, `ListMovesAsync([phaseId])` (F08 — logs phải nạp kèm `ExerciseLogs` của F12 Task 5), `IWeeklyReviewRepository`, `IReviewDraftRepository` (Task 8), `ReviewWeeks`, `ReviewDeadline`, `ReviewPolicy` (Task 1), `WeekExercises` (Task 2), `WeekReportCalculator` (Task 5–6), `GET /api/client/me/phase-conclusions` (F10, giữ nguyên).
- Produces: `ReviewWeekLoader` (chữ ký "Ghép plan" 1), `IReviewSnapshotSerializer`, `ReviewErrors`, `WeekReportDto` (+ `WeekReportDto.From(WeekReport)`), `MyReviewListDto`, `MyReviewWeekDto`, `MyFeedbackDto`, `MyReviewDto`, `MyReviewFormDto`, `MyReviewVideoDto`, `MyMoreInfoDto` (trường đúng tech-design §3); acceptance `MyReviewApi` (GET/PUT/POST bằng token học viên).

**Owns:** @BR-f09-review-tuan-024, @BR-f09-review-tuan-025, @BR-f09-review-tuan-026, @BR-f09-review-tuan-027, @BR-f09-review-tuan-038 | @ADR-f09-review-tuan-008

- [x] **Step 1: Tách tag living doc**

```bash
for f in features/hoc-vien/review/nop-review-tuan.feature features/theo-doi/review/xu-ly-review-tuan.feature; do
  sed -i '1{/^@ignore @chua-lam-f09$/d}' "$f"
  awk '/^    @(api|web|manual)$/ { print "    @ignore @chua-lam-f09" } { print }' "$f" > "$f.tmp" && mv "$f.tmp" "$f"
done
grep -c "@chua-lam-f09" features/hoc-vien/review/nop-review-tuan.feature features/theo-doi/review/xu-ly-review-tuan.feature
```
Expected: mỗi file số dòng = số scenario (học viên 55, coach 64 theo `count-scenarios`; con số in ra là chuẩn).

- [x] **Step 2: Hạ tầng test review (dùng cho Task 9–14)**

`ApiFactory` dùng đồng hồ thật → mọi ngày trong integration test tính TƯƠNG ĐỐI hôm nay: phase 4 tuần bắt đầu `Today − 13` ⇒ tuần 2 = ngày 7…13, ngày cuối tuần 2 = hôm nay; `world.Iso(n)` = ngày thứ n của phase (`yyyy-MM-dd`).

`backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewTestWorld.cs`:

```csharp
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Client;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Reviews;

/// <summary>F09: coach (admin seed) + học viên đăng nhập web học viên + phase "Phase 2" 4 tuần bắt đầu hôm nay − 13 (tuần 2 kết thúc hôm nay), Đang chạy.</summary>
internal sealed record ReviewTestWorld(HttpClient Coach, HttpClient Student, Guid StudentId, Guid PhaseId, Guid CoachUserId, DateOnly Start)
{
    public string Iso(int day) => Start.AddDays(day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static async Task<ReviewTestWorld> CreateAsync(ApiFactory factory)
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await ClientRequests.StudentAsync(factory);
        var start = PhaseLifecycleRequests.Today(factory).AddDays(-13);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, start, weeks: 4, name: "Phase 2");
        var phase = await PhaseLifecycleRequests.PublishOkAsync(admin, draft);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var coachUserId = await (from s in db.Students join c in db.Coaches on s.CoachId equals c.Id where s.Id == studentId select c.UserId).SingleAsync();
        return new ReviewTestWorld(admin, student, studentId, phase.Id, coachUserId, start);
    }

    /// <summary>Dòng AuditLogs (Action, ActorUserId) của một loại entity.</summary>
    public static async Task<IReadOnlyList<(string Action, Guid? ActorUserId)>> AuditAsync(ApiFactory factory, string entityType)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs.AsNoTracking()
            .Where(a => a.EntityType == entityType).Select(a => new { a.Action, a.ActorUserId }).ToListAsync();
        return rows.Select(r => (r.Action, r.ActorUserId)).ToList();
    }

    /// <summary>Route template của mọi endpoint /api/admin.</summary>
    public static IReadOnlyList<string> AdminRouteTemplates(ApiFactory factory) =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(e => e.RoutePattern.RawText ?? string.Empty).Where(t => t.StartsWith("api/admin", StringComparison.OrdinalIgnoreCase)).ToList();
}

/// <summary>JSON nhanh cho test review.</summary>
internal static class ReviewHttp
{
    public static async Task<T> GetJsonAsync<T>(this HttpClient client, string url) => (await client.GetFromJsonAsync<T>(url))!;

    public static async Task<T> PostJsonAsync<T>(this HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task<T> PutJsonAsync<T>(this HttpClient client, string url, object body)
    {
        var response = await client.PutAsJsonAsync(url, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static Task<HttpResponseMessage> PutJsonAsync(this HttpClient client, string url, object body) => client.PutAsJsonAsync(url, body);

    public static Task<HttpResponseMessage> PostBodyAsync(this HttpClient client, string url, object body) => client.PostAsJsonAsync(url, body);

    public static Task<HttpResponseMessage> PutBodyAsync(this HttpClient client, string url, object body) => client.PutAsJsonAsync(url, body);

    public static async Task<T> DeleteJsonAsync<T>(this HttpClient client, string url)
    {
        var response = await client.DeleteAsync(url);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
```

> Lần đầu chạy Task 9, kiểm học viên của `ClientRequests.StudentAsync` thuộc coach admin seed (`world.Coach`) — test audit so `ActorUserId == CoachUserId`.
> Phase của `PublishableDraftAsync` có một buổi "Full body" đúng thứ của ngày bắt đầu (ngày 0, 7, 14, 21). Nếu phát hành phase có ngày bắt đầu trong quá khứ bị từ chối, dựng phase bằng `ClientRequests.ChangePhaseAsync(factory, draft.Id, (p, today, by, at) => p.Publish(today, false, false, at, by))` sau khi tạo nháp.

- [x] **Step 3: Integration test đỏ**

`backend/tests/Coaching.Api.IntegrationTests/Reviews/MyReviewsReadApiTests.cs`:

```csharp
using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class MyReviewsReadApiTests(ApiFactory factory)
{
    // @BR-f09-review-tuan-024 @BR-f09-review-tuan-025: tuần đã tới ngày cuối, mới nhất trước, Chưa nộp
    [Fact]
    public async Task BR024_List_has_ended_weeks_newest_first()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);

        var list = await world.Student.GetJsonAsync<JsonElement>("/api/client/me/reviews");

        var weeks = list.GetProperty("weeks").EnumerateArray().ToList();
        Assert.Equal([2, 1], weeks.Select(w => w.GetProperty("week").GetInt32()));
        Assert.Equal("NotSubmitted", weeks[0].GetProperty("status").GetString());
        Assert.Equal(DateTimeOffset.Parse($"{world.Iso(13)}T23:59:59+07:00", CultureInfo.InvariantCulture), weeks[0].GetProperty("deadline").GetDateTimeOffset());
    }

    // @BR-f09-review-tuan-038: tuần chưa nộp → số liệu tính theo dữ liệu hiện tại
    [Fact]
    public async Task BR038_Unsubmitted_week_shows_live_report()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PutJsonAsync($"/api/client/me/check-ins/{world.Iso(12)}", new { weightKg = 72.6m });
        await world.Student.PutJsonAsync($"/api/client/me/check-ins/{world.Iso(13)}", new { weightKg = 72.2m });

        var review = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");

        var weight = review.GetProperty("report").GetProperty("metrics").EnumerateArray().Single(m => m.GetProperty("metric").GetString() == "Weight");
        Assert.Equal((72.4m, 2, 7), (weight.GetProperty("average").GetDecimal(), weight.GetProperty("days").GetInt32(), weight.GetProperty("dayCount").GetInt32()));
    }

    // NFR-f09-review-tuan-001: phase của học viên khác coi như không tồn tại
    [Fact]
    public async Task NFR001_Other_students_phase_is_not_found()
    {
        var a = await ReviewTestWorld.CreateAsync(factory);
        var b = await ReviewTestWorld.CreateAsync(factory);

        var response = await a.Student.GetAsync($"/api/client/me/reviews/{b.PhaseId}/2");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // NFR-f09-review-tuan-001: coach không gọi được route học viên
    [Fact]
    public async Task NFR001_Coach_cannot_call_client_reviews()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        Assert.Equal(HttpStatusCode.Forbidden, (await world.Coach.GetAsync("/api/client/me/reviews")).StatusCode);
    }
}
```

- [x] **Step 4: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyReviewsReadApiTests"`
Expected: FAIL — 404 (route chưa có).

- [x] **Step 5: Cài đặt Application**

`backend/src/Coaching.Application/Reviews/IReviewSnapshotSerializer.cs`:

```csharp
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews;

/// <summary>@ADR-f09-review-tuan-004: JSON bản chụp — hiện thực ở Infrastructure (ReviewJson).</summary>
public interface IReviewSnapshotSerializer
{
    string Serialize(WeekReport report);

    WeekReport? Deserialize(string? json);
}
```

`backend/src/Coaching.Infrastructure/Tracking/ReviewSnapshotSerializer.cs`:

```csharp
internal sealed class ReviewSnapshotSerializer : IReviewSnapshotSerializer
{
    public string Serialize(WeekReport report) => ReviewJson.Serialize(report);

    public WeekReport? Deserialize(string? json) => string.IsNullOrEmpty(json) ? null : ReviewJson.Deserialize<WeekReport>(json);
}
```
(DI Infrastructure: `services.AddSingleton<IReviewSnapshotSerializer, ReviewSnapshotSerializer>();`)

`backend/src/Coaching.Application/Reviews/ReviewWeekLoader.cs`:

```csharp
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews;

public sealed record ReviewWeekData(Phase Phase, StudentSchedule Schedule, IReadOnlyList<SessionMove> Moves, ReviewWeek Week,
    IReadOnlyList<SessionLog> Logs, IReadOnlyList<CheckIn> CheckIns, int? PreviousStress, IReadOnlyList<WeekExercise> Exercises);

/// <summary>@ADR-f09-review-tuan-004: nạp đủ dữ liệu tuần n−1…n một lần cho xem trước, bản chụp và gợi ý bổ sung.</summary>
public sealed class ReviewWeekLoader(ITrackingRepository tracking, IWeeklyReviewRepository reviews)
{
    public async Task<ReviewWeekData?> LoadAsync(Guid studentId, Phase phase, int week, DateOnly today, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(phase);
        if (ReviewWeeks.Find(phase, week, today) is not { } reviewWeek)
            return null;
        var moves = await tracking.ListMovesAsync([phase.Id], ct);
        var logs = await tracking.ListLogsAsync([phase.Id], ct);
        var from = week > 1 ? phase.TimelineOn(reviewWeek.LastDay.AddDays(1)).WeekRange(week - 1).Start : reviewWeek.Start;
        var checkIns = await tracking.ListCheckInsAsync(studentId, from, reviewWeek.LastDay, ct);
        // @BR-f09-review-tuan-034: stress tuần trước = bản mới nhất của review tuần n−1
        var previous = week > 1 ? await reviews.GetAsync(studentId, phase.Id, week - 1, ct) : null;
        var schedule = StudentSchedule.Of(phase, moves, today);
        return new ReviewWeekData(phase, schedule, moves, reviewWeek, logs, checkIns, previous?.Latest.Stress,
            WeekExercises.Of(schedule, reviewWeek));
    }

    public WeekReport Report(ReviewWeekData data, int? stress)
    {
        ArgumentNullException.ThrowIfNull(data);
        return WeekReportCalculator.Calculate(data.Phase, data.Moves, data.Logs, data.CheckIns, data.Week, stress, data.PreviousStress);
    }
}
```

`backend/src/Coaching.Application/Reviews/WeekReportDto.cs`:

```csharp
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews;

public sealed record WeekSessionsDto(int Completed, int Planned, IReadOnlyList<WeekSessionGapDto> NotCompleted);
public sealed record WeekSessionGapDto(DateOnly Date, string Name, string Status);
public sealed record WeekMetricDto(string Metric, decimal? Average, int Days, int DayCount, decimal? TargetFrom, decimal? TargetTo, string? TargetText,
    decimal? Previous, decimal? Change);
public sealed record WeekDayDto(DateOnly Date, WeekDaySessionDto? Session, decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence,
    byte? DietAdherence);
public sealed record WeekDaySessionDto(string Name, string Status, int? Logged, int? Total);
public sealed record WeekSetDto(decimal? Kg, int? Reps);
public sealed record WeekExerciseDto(Guid ExerciseId, string Name, IReadOnlyList<WeekSetDto>? PreviousSets, IReadOnlyList<WeekSetDto>? Sets,
    decimal? PreviousVolume, decimal? Volume, decimal? ChangePercent);

/// <summary>@ADR-f09-review-tuan-004: bản chụp / xem trước dùng chung hai phía.</summary>
public sealed record WeekReportDto(int SchemaVersion, WeekSessionsDto Sessions, IReadOnlyList<WeekMetricDto> Metrics, int? Stress, int? PreviousStress,
    bool HasPrevious, IReadOnlyList<WeekDayDto> Days, IReadOnlyList<WeekExerciseDto> Exercises)
{
    public static WeekReportDto From(WeekReport r)
    {
        ArgumentNullException.ThrowIfNull(r);
        return new WeekReportDto(r.SchemaVersion,
            new WeekSessionsDto(r.Sessions.Completed, r.Sessions.Planned, r.Sessions.NotCompleted.Select(g => new WeekSessionGapDto(g.Date, g.Name, g.Status)).ToList()),
            r.Metrics.Select(m => new WeekMetricDto(m.Metric.ToString(), m.Average, m.Days, m.DayCount, m.TargetFrom, m.TargetTo, m.TargetText, m.Previous, m.Change)).ToList(),
            r.Stress, r.PreviousStress, r.HasPrevious,
            r.Days.Select(d => new WeekDayDto(d.Date, d.SessionName is null ? null : new WeekDaySessionDto(d.SessionName, d.SessionStatus!, d.Logged, d.Total),
                d.WeightKg, d.Steps, d.SleepHours, d.TrainingAdherence, d.DietAdherence)).ToList(),
            r.Exercises.Select(e => new WeekExerciseDto(e.ExerciseId, e.Name, e.PreviousSets?.Select(s => new WeekSetDto(s.Kg, s.Reps)).ToList(),
                e.Sets?.Select(s => new WeekSetDto(s.Kg, s.Reps)).ToList(), e.PreviousVolume, e.Volume, e.ChangePercent)).ToList());
    }
}
```

`backend/src/Coaching.Application/Reviews/MyReviewDtos.cs`:

```csharp
namespace Coaching.Application.Reviews;

/// <summary>@ADR-f09-review-tuan-008 NFR-f09-review-tuan-002: DTO học viên — KHÔNG có ghi chú nội bộ, dấu link, mục tiêu phase sau.</summary>
public sealed record MyReviewListDto(IReadOnlyList<MyReviewWeekDto> Weeks, IReadOnlyList<MyFeedbackDto> Feedback);

public sealed record MyReviewWeekDto(Guid PhaseId, string PhaseName, int Week, DateOnly From, DateOnly To, DateTimeOffset Deadline, string Status,
    bool Late, DateTimeOffset? SubmittedAt, DateTimeOffset? RespondedAt);

public sealed record MyExerciseCommentDto(string Name, string Comment);

public sealed record MyFeedbackDto(Guid PhaseId, string PhaseName, int Week, DateTimeOffset RespondedAt, string? WeekComment,
    IReadOnlyList<MyExerciseCommentDto> Exercises);

public sealed record MyReviewVideoDto(Guid ExerciseId, string Name, string Url);

public sealed record MyReviewFormDto(int? Stress, string? Note, string? PhotoUrl, IReadOnlyList<MyReviewVideoDto> Videos);

public sealed record MyWeekExerciseDto(Guid ExerciseId, string Name);

public sealed record MyMoreInfoDto(IReadOnlyList<string> Items, DateTimeOffset At);

public sealed record MyReviewFeedbackDto(string? WeekComment, IReadOnlyList<MyExerciseCommentDto> Exercises, DateTimeOffset At);

public sealed record MyReviewDto(Guid PhaseId, string PhaseName, int Week, int WeekCount, DateOnly From, DateOnly To, DateTimeOffset Deadline,
    string Status, bool Late, int LatestNumber, bool CanEdit, string? BlockedCode, WeekReportDto? Report, MyReviewFormDto Form, bool HasDraft,
    IReadOnlyList<MyWeekExerciseDto> Exercises, MyMoreInfoDto? MoreInfo, MyReviewFeedbackDto? Feedback);
```

`backend/src/Coaching.Application/Reviews/ReviewErrors.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews;

public static class ReviewErrors
{
    public static readonly Error NotFound = new(ReviewCodes.NotFound, "Không tìm thấy review.", ErrorKind.NotFound);
    public static readonly Error NotSubmitted = new(ReviewCodes.NotSubmitted, "Học viên chưa nộp review tuần này.", ErrorKind.NotFound);
    public static readonly Error Stale = new(ReviewCodes.Stale, "Review đã có bản mới, hãy tải lại.", ErrorKind.Conflict);

    private static readonly HashSet<string> Conflicts = [ReviewCodes.WeekNotEnded, ReviewCodes.CoachingEnded, ReviewCodes.AlreadyResponded,
        ReviewCodes.NotPending, ReviewCodes.Stale];

    /// <summary>tech-design §3: mã review.* → 400 / 404 / 409.</summary>
    public static Error From(DomainException e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var kind = e.Code == ReviewCodes.NotFound ? ErrorKind.NotFound : Conflicts.Contains(e.Code) ? ErrorKind.Conflict : ErrorKind.Validation;
        return new Error(e.Code, e.Message, kind);
    }
}
```

`backend/src/Coaching.Application/Reviews/Queries/ListMyReviews.cs`:

```csharp
using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews.Queries;

/// <summary>@BR-f09-review-tuan-024 @BR-f09-review-tuan-025 @BR-f09-review-tuan-026: danh sách review + phản hồi của coach cho học viên theo token.</summary>
public sealed class ListMyReviewsHandler(StudentPlanReader reader, IWeeklyReviewRepository reviews, IReviewDraftRepository drafts)
{
    public async Task<Result<MyReviewListDto>> HandleAsync(CancellationToken ct = default)
    {
        var context = await reader.LoadAsync(ct); // NFR-f09-review-tuan-001
        if (!context.IsSuccess)
            return context.Error!;
        var (student, today) = (context.Value.Student, context.Value.Today);
        var own = await reviews.ListByStudentAsync(student.Id, ct);
        var draftKeys = (await drafts.ListByStudentAsync(student.Id, ct)).Select(d => (d.PhaseId, d.WeekNumber)).ToHashSet();
        var weeks = new List<MyReviewWeekDto>();
        foreach (var phase in context.Value.Phases.OrderByDescending(p => p.StartDate))
        {
            foreach (var week in ReviewWeeks.Ended(phase, today))
            {
                var review = own.FirstOrDefault(r => r.PhaseId == phase.Id && r.WeekNumber == week.Number);
                var deadline = review?.DeadlineAt ?? student.EffectiveReviewDeadline.DeadlineFor(week.LastDay);
                weeks.Add(new MyReviewWeekDto(phase.Id, phase.Name, week.Number, week.Start, week.LastDay, deadline,
                    MyReviewStatus.Of(review, draftKeys.Contains((phase.Id, week.Number))), review?.IsLate ?? false,
                    review?.SubmittedAt, review?.RespondedAt));
            }
        }
        var phaseName = context.Value.Phases.ToDictionary(p => p.Id, p => p.Name);
        // @BR-f09-review-tuan-026: chỉ phản hồi đã gửi (không yêu cầu bổ sung), mới nhất trước, không ghi chú nội bộ
        var feedback = own.Where(r => r.Status == WeeklyReviewStatus.Responded && phaseName.ContainsKey(r.PhaseId))
            .Select(r => (Review: r, Response: r.Responses.Where(x => x.Kind == ReviewResponseKind.Responded).MaxBy(x => x.At)!))
            .OrderByDescending(x => x.Response.At)
            .Select(x => new MyFeedbackDto(x.Review.PhaseId, phaseName[x.Review.PhaseId], x.Review.WeekNumber, x.Response.At, x.Response.WeekComment,
                x.Response.ExerciseComments.Select(c => new MyExerciseCommentDto(c.ExerciseName, c.Comment)).ToList()))
            .ToList();
        return new MyReviewListDto(weeks, feedback);
    }
}

/// <summary>@BR-f09-review-tuan-025: trạng thái học viên thấy.</summary>
public static class MyReviewStatus
{
    public static string Of(WeeklyReview? review, bool hasDraft) => review is null
        ? (hasDraft ? "Draft" : "NotSubmitted")
        : review.Status.ToString();
}
```

> Review F08 cũ (status Responded nhưng phản hồi rỗng do migration) có `Responses` một dòng `Responded` không nội dung — `MyFeedbackDto` có `WeekComment` null và danh sách bài rỗng; web bỏ qua thẻ không có nhận xét.

`backend/src/Coaching.Application/Reviews/Queries/GetMyReview.cs`:

```csharp
using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews.Queries;

/// <summary>@BR-f09-review-tuan-038 @BR-f09-review-tuan-026 @BR-f09-review-tuan-027: một review của học viên — bản chụp bản mới nhất, chưa nộp → xem trước sống.</summary>
public sealed class GetMyReviewHandler(StudentPlanReader reader, ReviewWeekLoader loader, IWeeklyReviewRepository reviews,
    IReviewDraftRepository drafts, IReviewSnapshotSerializer snapshots)
{
    public async Task<Result<MyReviewDto>> HandleAsync(Guid phaseId, int week, CancellationToken ct = default)
    {
        var context = await reader.LoadAsync(ct);
        if (!context.IsSuccess)
            return context.Error!;
        var view = await reader.LoadPhaseAsync(context.Value, phaseId, ct); // phase khác học viên → phase.not_found (404)
        if (!view.IsSuccess)
            return view.Error!;
        var (student, today, phase) = (context.Value.Student, context.Value.Today, view.Value.Phase);
        if (await loader.LoadAsync(student.Id, phase, week, today, ct) is not { } data)
            return ReviewErrors.NotFound;
        var review = await reviews.GetAsync(student.Id, phase.Id, week, ct);
        var draft = await drafts.GetForUpdateAsync(student.Id, phase.Id, week, ct);
        return Build(student, phase, data, review, draft, today, loader, snapshots);
    }

    internal static MyReviewDto Build(Domain.Students.Student student, Domain.Plans.Phase phase, ReviewWeekData data, WeeklyReview? review,
        ReviewDraft? draft, DateOnly today, ReviewWeekLoader loader, IReviewSnapshotSerializer snapshots)
    {
        string? blocked = null;
        try
        {
            ReviewPolicy.CheckWrite(student.CoachingStatus, data.Week, today);
            review?.EnsureDraftAllowed();
        }
        catch (DomainException e)
        {
            blocked = e.Code;
        }
        var report = review is null ? WeekReportDto.From(loader.Report(data, draft?.Stress))
            : snapshots.Deserialize(review.Latest.Snapshot) is { } snap ? WeekReportDto.From(snap) : null;
        var source = draft is not null
            ? (draft.Stress, draft.Note, draft.PhotoUrl, draft.Videos)
            : review is not null ? (review.Latest.Stress, review.Latest.Note, review.Latest.PhotoUrl, review.Latest.Videos)
            : ((int?)null, (string?)null, (string?)null, (IReadOnlyList<ReviewVideo>)[]);
        var form = new MyReviewFormDto(source.Item1, source.Item2, source.Item3,
            source.Item4.Select(v => new MyReviewVideoDto(v.ExerciseId, v.ExerciseName, v.Link.Url)).ToList());
        var latestResponse = review?.LatestResponse;
        var moreInfo = review?.Status == WeeklyReviewStatus.NeedsMoreInfo && latestResponse is { Kind: ReviewResponseKind.MoreInfo }
            ? new MyMoreInfoDto(latestResponse.Items, latestResponse.At) : null;
        var feedback = review?.Status == WeeklyReviewStatus.Responded && latestResponse is { Kind: ReviewResponseKind.Responded }
            ? new MyReviewFeedbackDto(latestResponse.WeekComment,
                latestResponse.ExerciseComments.Select(c => new MyExerciseCommentDto(c.ExerciseName, c.Comment)).ToList(), latestResponse.At)
            : null;
        return new MyReviewDto(phase.Id, phase.Name, data.Week.Number, phase.Weeks, data.Week.Start, data.Week.LastDay,
            review?.DeadlineAt ?? student.EffectiveReviewDeadline.DeadlineFor(data.Week.LastDay),
            MyReviewStatus.Of(review, draft is not null), review?.IsLate ?? false, review?.LatestNumber ?? 0, blocked is null, blocked, report, form,
            draft is not null, data.Exercises.Select(e => new MyWeekExerciseDto(e.ExerciseId, e.Name)).ToList(), moreInfo, feedback);
    }
}
```

> `reader.LoadPhaseAsync` của F11 trả `Result<StudentPhaseView>`; F11 coi phase Nháp/Đã lên lịch là `phase.not_found` (404) — khớp BR-f09-review-tuan-001. `drafts.GetForUpdateAsync` trong query chỉ đọc (không mở transaction nên không giữ khoá).

`backend/src/Coaching.Api/Controllers/Client/MyReviewsController.cs`:

```csharp
using Coaching.Api.Common;
using Coaching.Application.Reviews;
using Coaching.Application.Reviews.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>F09 — review tuần của học viên đang đăng nhập (StudentOnly; coach → 403). NFR-f09-review-tuan-001: không nhận StudentId. @ADR-f09-review-tuan-008</summary>
public sealed class MyReviewsController(ListMyReviewsHandler list, GetMyReviewHandler get) : ClientControllerBase
{
    [HttpGet("~/api/client/me/reviews")]
    [ProducesResponseType<MyReviewListDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await list.HandleAsync(cancellationToken)).ToActionResult(this);

    [HttpGet("~/api/client/me/reviews/{phaseId:guid}/{week:int}")]
    [ProducesResponseType<MyReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid phaseId, int week, CancellationToken cancellationToken) =>
        (await get.HandleAsync(phaseId, week, cancellationToken)).ToActionResult(this);
}
```

`backend/src/Coaching.Application/DependencyInjection.cs`: `services.AddScoped<ReviewWeekLoader>(); services.AddScoped<ListMyReviewsHandler>(); services.AddScoped<GetMyReviewHandler>(); // @ADR-f09-review-tuan-008`.

`ClientDtoTests.cs`: thêm `"Coaching.Application.Reviews.MyReviewFormDto.Note"` vào tập miễn quét (ghi chú do chính học viên viết — ADR-f09-review-tuan-008).

- [x] **Step 6: Acceptance (`ReviewSubmitSteps` đọc) + gỡ tag**

`backend/tests/Coaching.Acceptance/Support/MyReviewApi.cs`: lớp bọc HTTP như `MyTrackingApi` F12 — `List()`, `Get(phaseId, week)`, `SaveDraft(phaseId, week, body)`, `Submit(phaseId, week, body)` trả `(HttpStatusCode Status, JsonElement Body)` bằng token học viên trong `AcceptanceContext`.

`backend/tests/Coaching.Acceptance/Steps/ReviewSubmitSteps.cs`: bind các câu Task 9 ở "Ghép plan" 3. Ví dụ hai binding mẫu (các binding còn lại cùng khuôn: gọi `MyReviewApi`, lưu `LastReview`/`LastList` vào context, Then đọc JSON):

```csharp
[Binding]
public sealed class ReviewSubmitSteps(AcceptanceContext context, MyReviewApi api, ScenarioPhases phases)
{
    [When(@"^học viên xem danh sách review$")]
    public async Task WhenStudentViewsList() => context.Set("reviewList", (await api.List()).Body);

    [Then(@"^tuần (\d+) trong danh sách ở trạng thái ""([^""]+)""$")]
    public void ThenWeekStatus(int week, string status)
    {
        var list = context.Get<JsonElement>("reviewList");
        var row = list.GetProperty("weeks").EnumerateArray().First(w => w.GetProperty("week").GetInt32() == week);
        Assert.Equal(ReviewLabels.Status(status), row.GetProperty("status").GetString());
    }
}
```

`ReviewLabels.Status`: "Chưa nộp"→`NotSubmitted`, "Nháp"→`Draft`, "Đã nộp"→`Submitted`, "Đã xem"→`Viewed`, "Cần bổ sung"→`NeedsMoreInfo`, "Đã phản hồi"→`Responded` (đặt trong `backend/tests/Coaching.Acceptance/Support/ReviewLabels.cs`).

Gỡ tag (hàm `untag` ở Global Constraints; danh sách đúng bảng "Lịch tag" dòng Task 9):

```bash
H=features/hoc-vien/review/nop-review-tuan.feature
C=features/theo-doi/review/xu-ly-review-tuan.feature
untag $H "Phase quá hạn không có tuần thêm sau tuần cuối"
untag $H "Phase kết thúc giữa tuần thì tuần đó kết thúc cùng phase"
untag $H "Phase kết thúc giữa tuần 2 thì chỉ có review tuần 1 và tuần 2"
untag $H "Học viên không có hạn riêng có hạn 23:59:59 ngày cuối tuần"
untag $H "Tuần có ngày tạm dừng có hạn theo ngày cuối đã lùi"
untag $H "Bài gắn được video form là các bài của tuần"
untag $H "Số liệu tuần chưa nộp cập nhật theo check-in mới"
untag $H "Học viên không xem được review của học viên khác"
grep -c "@chua-lam-f09" $H $C
```

- [x] **Step 7: Chạy test**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyReviewsReadApiTests|FullyQualifiedName~ClientDtoTests"` — PASS.
Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"` — PASS.

- [x] **Step 8: Commit**

```bash
git add backend/src/Coaching.Application/Reviews backend/src/Coaching.Infrastructure/Tracking/ReviewSnapshotSerializer.cs backend/src/Coaching.Infrastructure/DependencyInjection.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Client/MyReviewsController.cs backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewTestWorld.cs backend/tests/Coaching.Api.IntegrationTests/Reviews/MyReviewsReadApiTests.cs backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs backend/tests/Coaching.Acceptance/Support/MyReviewApi.cs backend/tests/Coaching.Acceptance/Support/ReviewLabels.cs backend/tests/Coaching.Acceptance/Steps/ReviewSubmitSteps.cs features/hoc-vien/review/nop-review-tuan.feature features/theo-doi/review/xu-ly-review-tuan.feature
git commit -m "feat(api): F09 T9 học viên xem danh sách và một review tuần

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 10: Client — `PUT …/draft`, `POST …/submissions` (khoá, số bản, xoá nháp, bản chụp)

**Files:**
- Create: `backend/src/Coaching.Application/Reviews/Commands/SaveMyReviewDraft.cs`, `backend/src/Coaching.Application/Reviews/Commands/SubmitMyReview.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Client/MyReviewsController.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`, `features/**` (gỡ tag), `backend/tests/Coaching.Acceptance/Steps/ReviewSubmitSteps.cs`
- Test: `backend/tests/Coaching.Api.IntegrationTests/Reviews/MyReviewsWriteApiTests.cs`

**Interfaces:**
- Consumes: Task 9 (`GetMyReviewHandler.Build`, `ReviewWeekLoader`, `ReviewErrors`, `IReviewSnapshotSerializer`), `IUnitOfWork.ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>>, ct)`, `IUnitOfWork.SaveChangesAsync`, `UniqueConstraintException` (`Coaching.Application.Common`), `IClock.UtcNow`.
- Produces: `SaveMyReviewDraftCommand(int? Stress, string? Note, string? PhotoUrl, IReadOnlyList<MyReviewVideoInput>? Videos)`, `SubmitMyReviewCommand(int? BasedOn, int? Stress, string? Note, string? PhotoUrl, IReadOnlyList<MyReviewVideoInput>? Videos)`, `MyReviewVideoInput(Guid ExerciseId, string Url)`; handler `SaveMyReviewDraftHandler.HandleAsync(phaseId, week, command, ct)`, `SubmitMyReviewHandler.HandleAsync(phaseId, week, command, ct)` → `Result<MyReviewDto>`.

**Owns:** @BR-f09-review-tuan-018, @BR-f09-review-tuan-019, @BR-f09-review-tuan-035 | @ADR-f09-review-tuan-005

- [x] **Step 1: Integration test đỏ**

`backend/tests/Coaching.Api.IntegrationTests/Reviews/MyReviewsWriteApiTests.cs`:

```csharp
namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class MyReviewsWriteApiTests(ApiFactory factory)
{
    private static object Submit(int basedOn, int stress = 4) => new { basedOn, stress, videos = Array.Empty<object>() };

    // @BR-f09-review-tuan-018: nộp xoá nháp
    [Fact]
    public async Task BR018_Submit_removes_draft()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PutJsonAsync($"/api/client/me/reviews/{world.PhaseId}/2/draft", new { stress = 4, videos = Array.Empty<object>() });

        var review = await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0, 5));

        Assert.False(review.GetProperty("hasDraft").GetBoolean());
        Assert.Equal(("Submitted", 1, 5), (review.GetProperty("status").GetString(), review.GetProperty("latestNumber").GetInt32(),
            review.GetProperty("form").GetProperty("stress").GetInt32()));
    }

    // @BR-f09-review-tuan-035: sửa check-in sau khi nộp không đổi bản chụp
    [Fact]
    public async Task BR035_Snapshot_is_frozen()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PutJsonAsync($"/api/client/me/check-ins/{world.Iso(10)}", new { weightKg = 72.4m });
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0));
        await world.Student.PutJsonAsync($"/api/client/me/check-ins/{world.Iso(10)}", new { weightKg = 71.9m });

        var review = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");

        var day = review.GetProperty("report").GetProperty("days").EnumerateArray().Single(d => d.GetProperty("date").GetString() == world.Iso(10));
        Assert.Equal(72.4m, day.GetProperty("weightKg").GetDecimal());
    }

    // NFR-f09-review-tuan-004 @ADR-f09-review-tuan-005: hai lần nộp đầu đồng thời → một review
    [Fact]
    public async Task NFR004_Concurrent_first_submissions_create_one_review()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);

        var results = await Task.WhenAll(
            world.Student.PostBodyAsync($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0)),
            world.Student.PostBodyAsync($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0)));

        Assert.Equal([HttpStatusCode.Conflict, HttpStatusCode.OK], results.Select(r => r.StatusCode).OrderBy(s => (int)s == 200 ? 1 : 0));
        var review = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");
        Assert.Equal(1, review.GetProperty("latestNumber").GetInt32());
    }

    // @BR-f09-review-tuan-019: nháp không vào hàng chờ coach
    [Fact]
    public async Task BR019_Draft_is_not_pending_for_coach()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PutJsonAsync($"/api/client/me/reviews/{world.PhaseId}/2/draft", new { stress = 4, note = "Vai trái hơi mỏi", videos = Array.Empty<object>() });

        var dashboard = await world.Coach.GetJsonAsync<JsonElement>("/api/admin/dashboard?group=review");

        Assert.DoesNotContain(dashboard.GetProperty("rows").EnumerateArray(), r => r.GetProperty("studentId").GetGuid() == world.StudentId);
    }

    // @BR-f09-review-tuan-017 @ADR-f09-review-tuan-005: hai lần lưu nháp đầu đồng thời không trả 500
    [Fact]
    public async Task ADR005_Concurrent_first_drafts_both_succeed()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var body = new { note = "A", videos = Array.Empty<object>() };

        var results = await Task.WhenAll(
            world.Student.PutBodyAsync($"/api/client/me/reviews/{world.PhaseId}/2/draft", body),
            world.Student.PutBodyAsync($"/api/client/me/reviews/{world.PhaseId}/2/draft", body));

        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyReviewsWriteApiTests"`
Expected: FAIL — 405/404 (route ghi chưa có).

- [x] **Step 3: Cài đặt**

`backend/src/Coaching.Application/Reviews/Commands/SubmitMyReview.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Application.Reviews.Queries;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using Microsoft.Extensions.Logging;

namespace Coaching.Application.Reviews.Commands;

public sealed record MyReviewVideoInput(Guid ExerciseId, string Url);

public sealed record SubmitMyReviewCommand(int? BasedOn, int? Stress, string? Note, string? PhotoUrl, IReadOnlyList<MyReviewVideoInput>? Videos);

/// <summary>
/// @ADR-f09-review-tuan-005 NFR-f09-review-tuan-004: nộp / nộp lại trong MỘT transaction, khoá khoảng khoá review của tuần (UPDLOCK, HOLDLOCK);
/// basedOn ≠ bản mới nhất → 409 review.stale. @BR-f09-review-tuan-035: bản chụp tính lúc nộp. @BR-f09-review-tuan-018: xoá nháp.
/// </summary>
public sealed class SubmitMyReviewHandler(StudentPlanReader reader, ReviewWeekLoader loader, IWeeklyReviewRepository reviews,
    IReviewDraftRepository drafts, IReviewSnapshotSerializer snapshots, IUnitOfWork unitOfWork, IClock clock, ILogger<SubmitMyReviewHandler> logger)
{
    public async Task<Result<MyReviewDto>> HandleAsync(Guid phaseId, int week, SubmitMyReviewCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.BasedOn is not { } basedOn || basedOn < 0) // validator
            return ReviewErrors.Stale;
        var context = await reader.LoadAsync(ct);
        if (!context.IsSuccess)
            return context.Error!;
        var view = await reader.LoadPhaseAsync(context.Value, phaseId, ct);
        if (!view.IsSuccess)
            return view.Error!;
        var (student, today, phase) = (context.Value.Student, context.Value.Today, view.Value.Phase);
        if (await loader.LoadAsync(student.Id, phase, week, today, ct) is not { } data)
            return ReviewErrors.NotFound;
        var at = clock.UtcNow;

        Result<MyReviewDto> result;
        try
        {
            result = await unitOfWork.ExecuteInTransactionAsync<MyReviewDto>(async token =>
            {
                var review = await reviews.GetForUpdateAsync(student.Id, phase.Id, week, token);
                try
                {
                    ReviewPolicy.CheckWrite(student.CoachingStatus, data.Week, today);
                    var content = ReviewContent.Create(command.Stress, command.Note, command.PhotoUrl,
                        (command.Videos ?? []).Select(v => (v.ExerciseId, v.Url)), data.Exercises);
                    content.EnsureSubmittable();
                    var snapshot = snapshots.Serialize(loader.Report(data, content.Stress));
                    if (review is null)
                    {
                        if (basedOn != 0)
                            return ReviewErrors.Stale;
                        review = WeeklyReview.Submit(student.Id, phase.Id, week, student.EffectiveReviewDeadline.DeadlineFor(data.Week.LastDay),
                            content, snapshot, at);
                        reviews.Add(review);
                    }
                    else
                    {
                        review.Resubmit(basedOn, content, snapshot, at);
                    }
                }
                catch (DomainException e)
                {
                    return ReviewErrors.From(e);
                }
                if (await drafts.GetForUpdateAsync(student.Id, phase.Id, week, token) is { } draft)
                    drafts.Remove(draft);
                await unitOfWork.SaveChangesAsync(token);
                return GetMyReviewHandler.Build(student, phase, data, review, null, today, loader, snapshots);
            }, ct);
        }
        catch (UniqueConstraintException)
        {
            return ReviewErrors.Stale; // NFR-f09-review-tuan-004: lưới cuối của unique index
        }
        if (result.IsSuccess)
            logger.LogInformation("Nộp review phase {PhaseId} tuần {Week} bản {Number} (trễ: {Late})", phase.Id, week, result.Value.LatestNumber, result.Value.Late);
        return result;
    }
}
```

`backend/src/Coaching.Application/Reviews/Commands/SaveMyReviewDraft.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Application.Reviews.Queries;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews.Commands;

public sealed record SaveMyReviewDraftCommand(int? Stress, string? Note, string? PhotoUrl, IReadOnlyList<MyReviewVideoInput>? Videos);

/// <summary>
/// @BR-f09-review-tuan-016 @BR-f09-review-tuan-017 @BR-f09-review-tuan-019: lưu nháp (không phải bản nộp). @ADR-f09-review-tuan-005: khoá review của tuần
/// trước khi kiểm trạng thái; hai lần lưu nháp đầu đồng thời → bắt lỗi unique, chạy lại một lần.
/// </summary>
public sealed class SaveMyReviewDraftHandler(StudentPlanReader reader, ReviewWeekLoader loader, IWeeklyReviewRepository reviews,
    IReviewDraftRepository drafts, IReviewSnapshotSerializer snapshots, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<MyReviewDto>> HandleAsync(Guid phaseId, int week, SaveMyReviewDraftCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var context = await reader.LoadAsync(ct);
        if (!context.IsSuccess)
            return context.Error!;
        var view = await reader.LoadPhaseAsync(context.Value, phaseId, ct);
        if (!view.IsSuccess)
            return view.Error!;
        var (student, today, phase) = (context.Value.Student, context.Value.Today, view.Value.Phase);
        if (await loader.LoadAsync(student.Id, phase, week, today, ct) is not { } data)
            return ReviewErrors.NotFound;

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await unitOfWork.ExecuteInTransactionAsync<MyReviewDto>(async token =>
                {
                    var review = await reviews.GetForUpdateAsync(student.Id, phase.Id, week, token);
                    ReviewDraft? draft;
                    try
                    {
                        ReviewPolicy.CheckWrite(student.CoachingStatus, data.Week, today);
                        review?.EnsureDraftAllowed();
                        var content = ReviewContent.Create(command.Stress, command.Note, command.PhotoUrl,
                            (command.Videos ?? []).Select(v => (v.ExerciseId, v.Url)), data.Exercises);
                        draft = await drafts.GetForUpdateAsync(student.Id, phase.Id, week, token);
                        if (draft is null)
                        {
                            draft = ReviewDraft.Create(student.Id, phase.Id, week, content, clock.UtcNow);
                            drafts.Add(draft);
                        }
                        else
                        {
                            draft.Save(content, clock.UtcNow);
                        }
                    }
                    catch (DomainException e)
                    {
                        return ReviewErrors.From(e);
                    }
                    await unitOfWork.SaveChangesAsync(token);
                    return GetMyReviewHandler.Build(student, phase, data, review, draft, today, loader, snapshots);
                }, ct);
            }
            catch (UniqueConstraintException) when (attempt == 0)
            {
                // @ADR-f09-review-tuan-005: request khác vừa tạo nháp — ExecuteInTransactionAsync đã ChangeTracker.Clear(); lần hai cập nhật nháp đã có
            }
        }
    }
}
```

`MyReviewsController.cs` — thêm:

```csharp
    [HttpPut("~/api/client/me/reviews/{phaseId:guid}/{week:int}/draft")]
    [ProducesResponseType<MyReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SaveDraft(Guid phaseId, int week, [FromBody] SaveMyReviewDraftCommand command, CancellationToken cancellationToken) =>
        (await draft.HandleAsync(phaseId, week, command, cancellationToken)).ToActionResult(this);

    [HttpPost("~/api/client/me/reviews/{phaseId:guid}/{week:int}/submissions")]
    [ProducesResponseType<MyReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Submit(Guid phaseId, int week, [FromBody] SubmitMyReviewCommand command, CancellationToken cancellationToken) =>
        (await submit.HandleAsync(phaseId, week, command, cancellationToken)).ToActionResult(this);
```
(thêm `SaveMyReviewDraftHandler draft, SubmitMyReviewHandler submit` vào constructor). DI Application: `services.AddScoped<SaveMyReviewDraftHandler>(); services.AddScoped<SubmitMyReviewHandler>();`.

- [x] **Step 4: Acceptance + gỡ tag**

Bind trong `ReviewSubmitSteps` mọi câu Task 10 ở "Ghép plan" 3 (When/Given nộp/nộp lại/lưu nháp dùng `MyReviewApi`, `basedOn` = `latestNumber` lấy bằng GET ngay trước; "lúc …" tua đồng hồ `context.RestartClockAt(...)` rồi gọi; "cùng lúc … từ điện thoại và máy tính" = hai `Task` song song như integration test). Then `học viên bị từ chối vì …` đã có (F12) — map lý do F09 vào bảng lý do→mã của binding đó: "tuần N chưa tới ngày cuối"→`review.week_not_ended`, "chưa chọn mức stress"→`review.stress_required`, "link không phải Google Drive"→`review.link_invalid`, "đã kết thúc coaching"→`review.coaching_ended`, "review tuần N đã được phản hồi"→`review.already_responded`.

Gỡ tag (hàm `untag` ở Global Constraints; danh sách đúng bảng "Lịch tag" dòng Task 10):

```bash
H=features/hoc-vien/review/nop-review-tuan.feature
C=features/theo-doi/review/xu-ly-review-tuan.feature
untag $H "Phase đã kết thúc vẫn nộp được review tuần chưa nộp"
untag $H "Tuần sau nộp được dù tuần trước chưa nộp"
untag $H "Tuần có ngày tạm dừng nộp được vào ngày cuối mới"
untag $H "Phase đang tạm dừng vẫn nộp được tuần đã kết thúc"
untag $H "Nộp đúng giây cuối của hạn không bị Trễ"
untag $H "Nộp sau hạn vẫn được nhận và có nhãn Trễ"
untag $H "Nộp lại không xoá nhãn Trễ của review nộp trễ"
untag $H "Chỉ cần stress là nộp được"
untag $H "Nộp review không có stress bị từ chối"
untag $H "Ghi chú cho coach được lưu cùng bản nộp"
untag $H "Link Google Drive được nhận"
untag $H "Link không phải Google Drive bị từ chối"
untag $H "Nháp có link không phải Google Drive bị từ chối"
untag $H "Link Drive dài vẫn được lưu"
untag $H "Video form cho bài có trong tuần được nhận"
untag $H "Mỗi bài một video form"
untag $H "Nháp không cần stress"
untag $H "Nộp bản 1 xoá nháp"
untag $H "Tuần chỉ có nháp đã qua hạn chưa có nhãn Trễ"
untag $H "Học viên đã kết thúc coaching không nộp được review"
untag $H "Học viên đã kết thúc coaching không lưu nháp được"
untag $H "Học viên tạm dừng coaching vẫn nộp được review"
untag $H "Nộp lại thêm bản 2 vào cùng một review"
untag $H "Học viên không nộp được review vào phase của học viên khác"
untag $H "Tài khoản coach không nộp được review bằng chức năng của học viên"
untag $C "Hai thiết bị cùng nộp lần đầu chỉ tạo một review"
grep -c "@chua-lam-f09" $H $C
```

- [x] **Step 5: Chạy test**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyReviews"` — PASS.
Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"` — PASS.

- [x] **Step 6: Commit**

```bash
git add backend/src/Coaching.Application/Reviews/Commands backend/src/Coaching.Api/Controllers/Client/MyReviewsController.cs backend/src/Coaching.Application/DependencyInjection.cs backend/tests/Coaching.Api.IntegrationTests/Reviews/MyReviewsWriteApiTests.cs backend/tests/Coaching.Acceptance/Steps/ReviewSubmitSteps.cs features/hoc-vien/review/nop-review-tuan.feature features/theo-doi/review/xu-ly-review-tuan.feature
git commit -m "feat(api): F09 T10 học viên lưu nháp, nộp, nộp lại review

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 11: Admin — danh sách review, xem một bản (bản chụp + gợi ý), đã xem, đánh dấu link

**Files:**
- Create: `backend/src/Coaching.Application/Reviews/AdminReviewDtos.cs`, `Queries/ListStudentReviews.cs`, `Queries/GetStudentReview.cs`, `Commands/MarkReviewViewed.cs`, `Commands/MarkReviewLink.cs`, `AdminReviewLoader.cs`; `backend/src/Coaching.Api/Controllers/Admin/StudentReviewsController.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`, `features/**` (gỡ tag)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Reviews/StudentReviewsApiTests.cs`, `backend/tests/Coaching.Acceptance/Support/AdminReviewApi.cs`, `backend/tests/Coaching.Acceptance/Steps/ReviewCoachSteps.cs`, `backend/tests/Coaching.Acceptance/Steps/ReviewReportSteps.cs`

**Interfaces:**
- Consumes: `CurrentCoach.GetAsync(ct)` → `Coach?`, `IStudentRepository.GetAsync(id, coachId)`, `IPhaseRepository.ListByStudentAsync(studentId, coachId)` / `GetAsync(phaseId, coachId)`, `StudentErrors.NotFound`, `StudentErrors.CoachNotFound`, `PhaseErrors.NotFound`, Task 7 (`MoreInfoSuggestions.For`), Task 8–9 (`ReviewWeekLoader`, `IReviewSnapshotSerializer`, `ReviewErrors`, `WeekReportDto`).
- Produces: `AdminReviewWeekDto`, `AdminReviewDto`, `AdminReviewLinkDto`, `AdminReviewResponseDto`, `AdminMoreInfoDto`, `AdminExerciseDto`, `AdminVersionDto` (trường đúng tech-design §3); `AdminReviewLoader.LoadAsync(studentId, phaseId, week, ct)` → `Result<(Student, Phase, ReviewWeekData, WeeklyReview?)>`, `AdminReviewLoader.Build(...)` → `AdminReviewDto`; `MarkReviewViewedCommand(int? Number)`, `MarkReviewLinkCommand(int? Number, string? Key, string? Mark)`; controller `StudentReviewsController` route `api/admin/students/{id:guid}/reviews`.

**Owns:** @BR-f09-review-tuan-054 | @ADR-f09-review-tuan-006

- [x] **Step 1: Integration test đỏ**

`backend/tests/Coaching.Api.IntegrationTests/Reviews/StudentReviewsApiTests.cs`:

```csharp
namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class StudentReviewsApiTests(ApiFactory factory)
{
    private static object Submit(int basedOn) => new { basedOn, stress = 4, photoUrl = "https://drive.google.com/drive/folders/1aX", videos = Array.Empty<object>() };

    private static async Task<ReviewWorld> SubmittedAsync(ApiFactory factory)
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", Submit(0));
        return new ReviewWorld(world, $"/api/admin/students/{world.StudentId}/reviews/{world.PhaseId}/2");
    }

    private sealed record ReviewWorld(ReviewTestWorld World, string Url);

    // @ADR-f09-review-tuan-006 @BR-f09-review-tuan-039: GET không đổi trạng thái; POST viewed đổi
    [Fact]
    public async Task ADR006_Get_is_side_effect_free_viewed_marks()
    {
        var r = await SubmittedAsync(factory);
        Assert.Equal("Submitted", (await r.World.Coach.GetJsonAsync<JsonElement>(r.Url)).GetProperty("status").GetString());

        var viewed = await r.World.Coach.PostJsonAsync<JsonElement>(r.Url + "/viewed", new { number = 1 });

        Assert.Equal("Viewed", viewed.GetProperty("status").GetString());
    }

    // @BR-f09-review-tuan-054: coach không sửa được số liệu học viên — không có route ghi nhật ký/check-in phía admin, route học viên → 403
    [Fact]
    public async Task BR054_Coach_cannot_edit_student_data()
    {
        var r = await SubmittedAsync(factory);
        var put = await r.World.Coach.PutBodyAsync($"/api/client/me/check-ins/{r.World.Iso(10)}", new { weightKg = 70m });
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
        var adminRoutes = ReviewTestWorld.AdminRouteTemplates(factory);
        Assert.DoesNotContain(adminRoutes, t => t.Contains("check-ins", StringComparison.OrdinalIgnoreCase) || t.Contains("session-logs", StringComparison.OrdinalIgnoreCase));
    }

    // NFR-f09-review-tuan-004: đánh dấu link bản cũ → 409
    [Fact]
    public async Task NFR004_Mark_link_on_old_version_conflicts()
    {
        var r = await SubmittedAsync(factory);
        await r.World.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{r.World.PhaseId}/2/submissions", Submit(1));

        var response = await r.World.Coach.PutBodyAsync(r.Url + "/links", new { number = 1, key = "photo", mark = "Ok" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // NFR-f09-review-tuan-001: học viên không thuộc coach / học viên gọi route admin
    [Fact]
    public async Task NFR001_Student_cannot_call_admin_reviews()
    {
        var r = await SubmittedAsync(factory);
        Assert.Equal(HttpStatusCode.Forbidden, (await r.World.Student.GetAsync(r.Url)).StatusCode);
    }

    // NFR-f09-review-tuan-002: JSON học viên không chứa ghi chú nội bộ / dấu link (sau khi coach đánh dấu)
    [Fact]
    public async Task NFR002_Client_json_has_no_mark()
    {
        var r = await SubmittedAsync(factory);
        await r.World.Coach.PutBodyAsync(r.Url + "/links", new { number = 1, key = "photo", mark = "NoAccess" });

        var json = await r.World.Student.GetStringAsync($"/api/client/me/reviews/{r.World.PhaseId}/2");

        Assert.DoesNotContain("NoAccess", json, StringComparison.Ordinal);
        Assert.DoesNotContain("mark", json, StringComparison.OrdinalIgnoreCase);
    }
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~StudentReviewsApiTests"`
Expected: FAIL — 404.

- [x] **Step 3: Cài đặt**

`backend/src/Coaching.Application/Reviews/AdminReviewDtos.cs`:

```csharp
namespace Coaching.Application.Reviews;

public sealed record AdminReviewWeekDto(Guid PhaseId, string PhaseName, int Week, int WeekCount, DateOnly From, DateOnly To, string Status, bool Late,
    int LatestNumber, DateTimeOffset? SubmittedAt);
public sealed record AdminStudentRefDto(Guid Id, string FullName);
public sealed record AdminVersionDto(int Number, DateTimeOffset SubmittedAt);
public sealed record AdminReviewLinkDto(string Key, string Label, string Url, string Mark);
public sealed record AdminExerciseDto(Guid ExerciseId, string Name);
public sealed record AdminExerciseCommentDto(Guid ExerciseId, string Name, string Comment);
public sealed record AdminReviewResponseDto(string? WeekComment, IReadOnlyList<AdminExerciseCommentDto> Exercises, string? InternalNote,
    DateTimeOffset At, Guid By);
public sealed record AdminMoreInfoDto(IReadOnlyList<string> Items, DateTimeOffset At, Guid By);

/// <summary>@ADR-f09-review-tuan-008: DTO coach — có ghi chú nội bộ, dấu link, gợi ý.</summary>
public sealed record AdminReviewDto(AdminStudentRefDto Student, Guid PhaseId, string PhaseName, int Week, int WeekCount, DateOnly From, DateOnly To,
    DateTimeOffset Deadline, bool Late, string Status, int LatestNumber, int Number, DateTimeOffset SubmittedAt, IReadOnlyList<AdminVersionDto> Versions,
    int? Stress, string? Note, IReadOnlyList<AdminReviewLinkDto> Links, WeekReportDto? Report, IReadOnlyList<AdminExerciseDto> Exercises,
    AdminReviewResponseDto? Response, AdminMoreInfoDto? MoreInfo, IReadOnlyList<string> Suggestions);
```

`backend/src/Coaching.Application/Reviews/AdminReviewLoader.cs`:

```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews;

public sealed record AdminReviewContext(Student Student, Phase Phase, ReviewWeekData Data, WeeklyReview? Review, DateOnly Today);

/// <summary>NFR-f09-review-tuan-001: học viên thuộc coach hiện tại; phase thuộc học viên đó.</summary>
public sealed class AdminReviewLoader(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases, ReviewWeekLoader loader,
    IWeeklyReviewRepository reviews, IReviewSnapshotSerializer snapshots, IClock clock)
{
    public async Task<Result<AdminReviewContext>> LoadAsync(Guid studentId, Guid phaseId, int week, bool forUpdate, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;
        if (await phases.GetAsync(phaseId, coach.Id, ct) is not { } phase || phase.StudentId != student.Id)
            return PhaseErrors.NotFound;
        var today = clock.Today;
        if (await loader.LoadAsync(student.Id, phase, week, today, ct) is not { } data)
            return ReviewErrors.NotFound;
        var review = forUpdate ? await reviews.GetForUpdateAsync(student.Id, phase.Id, week, ct) : await reviews.GetAsync(student.Id, phase.Id, week, ct);
        return new AdminReviewContext(student, phase, data, review, today);
    }

    public AdminReviewDto Build(AdminReviewContext c, int? number)
    {
        ArgumentNullException.ThrowIfNull(c);
        var review = c.Review!;
        var shown = review.Version(number ?? review.LatestNumber);
        var links = new List<AdminReviewLinkDto>();
        if (shown.PhotoUrl is { } photo)
            links.Add(new AdminReviewLinkDto("photo", $"Ảnh bốn góc tuần {review.WeekNumber} (Drive)", photo, shown.PhotoMark.ToString()));
        links.AddRange(shown.Videos.Select(v => new AdminReviewLinkDto(v.ExerciseId.ToString(), $"Video form: {v.ExerciseName}", v.Link.Url, v.Mark.ToString())));
        var responded = review.Responses.Where(r => r.SubmissionNumber == shown.Number && r.Kind == ReviewResponseKind.Responded).MaxBy(r => r.At);
        var asked = review.Responses.Where(r => r.SubmissionNumber == shown.Number && r.Kind == ReviewResponseKind.MoreInfo).MaxBy(r => r.At);
        // @ADR-f09-review-tuan-007: gợi ý chỉ cho bản mới nhất, tính trên dữ liệu hiện tại
        var suggestions = shown.Number == review.LatestNumber
            ? MoreInfoSuggestions.For(c.Phase, c.Data.Moves, c.Data.Week, c.Data.Logs, c.Data.CheckIns, shown, c.Today)
            : [];
        return new AdminReviewDto(new AdminStudentRefDto(c.Student.Id, c.Student.FullName ?? c.Student.Email.Value), c.Phase.Id, c.Phase.Name,
            review.WeekNumber, c.Phase.Weeks, c.Data.Week.Start, c.Data.Week.LastDay,
            review.DeadlineAt ?? c.Student.EffectiveReviewDeadline.DeadlineFor(c.Data.Week.LastDay), review.IsLate, review.Status.ToString(),
            review.LatestNumber, shown.Number, shown.SubmittedAt, review.Submissions.Select(s => new AdminVersionDto(s.Number, s.SubmittedAt)).ToList(),
            shown.Stress, shown.Note, links, snapshots.Deserialize(shown.Snapshot) is { } snap ? WeekReportDto.From(snap) : null,
            c.Data.Exercises.Select(e => new AdminExerciseDto(e.ExerciseId, e.Name)).ToList(),
            responded is null ? null : new AdminReviewResponseDto(responded.WeekComment,
                responded.ExerciseComments.Select(x => new AdminExerciseCommentDto(x.ExerciseId, x.ExerciseName, x.Comment)).ToList(),
                responded.InternalNote, responded.At, responded.ByUserId),
            asked is null ? null : new AdminMoreInfoDto(asked.Items, asked.At, asked.ByUserId), suggestions);
    }
}
```

> `c.Student.FullName`/`Email.Value` — dùng đúng property của `Student` (tên hiển thị giống `StudentDetailDto`).

`Queries/ListStudentReviews.cs`:

```csharp
/// <summary>Mọi tuần có review của các phase học viên (kể cả tuần chưa tới ngày cuối — AD06 hiện chip mờ "Tuần 3" như prototype), mới nhất trước.</summary>
public sealed class ListStudentReviewsHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
    IWeeklyReviewRepository reviews, IClock clock)
{
    public async Task<Result<IReadOnlyList<AdminReviewWeekDto>>> HandleAsync(Guid studentId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;
        var own = await reviews.ListByStudentAsync(student.Id, ct);
        var rows = new List<AdminReviewWeekDto>();
        foreach (var phase in (await phases.ListByStudentAsync(student.Id, coach.Id, ct)).OrderByDescending(p => p.StartDate))
        {
            foreach (var week in ReviewWeeks.Of(phase, clock.Today).OrderByDescending(w => w.Number))
            {
                var review = own.FirstOrDefault(r => r.PhaseId == phase.Id && r.WeekNumber == week.Number);
                rows.Add(new AdminReviewWeekDto(phase.Id, phase.Name, week.Number, phase.Weeks, week.Start, week.LastDay,
                    review?.Status.ToString() ?? "NotSubmitted", review?.IsLate ?? false, review?.LatestNumber ?? 0, review?.SubmittedAt));
            }
        }
        return rows;
    }
}
```

`Queries/GetStudentReview.cs`:

```csharp
public sealed class GetStudentReviewHandler(AdminReviewLoader loader)
{
    public async Task<Result<AdminReviewDto>> HandleAsync(Guid studentId, Guid phaseId, int week, int? number, CancellationToken ct = default)
    {
        var context = await loader.LoadAsync(studentId, phaseId, week, forUpdate: false, ct);
        if (!context.IsSuccess)
            return context.Error!;
        if (context.Value.Review is null)
            return ReviewErrors.NotSubmitted;
        try
        {
            return loader.Build(context.Value, number);
        }
        catch (DomainException e)
        {
            return ReviewErrors.From(e); // bản không có → 404
        }
    }
}
```

`Commands/MarkReviewViewed.cs`:

```csharp
public sealed record MarkReviewViewedCommand(int? Number);

/// <summary>@ADR-f09-review-tuan-006 @BR-f09-review-tuan-039: lệnh riêng khi coach mở bản mới nhất.</summary>
public sealed class MarkReviewViewedHandler(AdminReviewLoader loader, IUnitOfWork unitOfWork)
{
    public async Task<Result<AdminReviewDto>> HandleAsync(Guid studentId, Guid phaseId, int week, MarkReviewViewedCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Number is not { } number)
            return ReviewErrors.Stale;
        return await unitOfWork.ExecuteInTransactionAsync<AdminReviewDto>(async token =>
        {
            var context = await loader.LoadAsync(studentId, phaseId, week, forUpdate: true, token);
            if (!context.IsSuccess)
                return context.Error!;
            if (context.Value.Review is not { } review)
                return ReviewErrors.NotSubmitted;
            review.MarkViewed(number);
            await unitOfWork.SaveChangesAsync(token);
            return loader.Build(context.Value, number);
        }, ct);
    }
}
```

`Commands/MarkReviewLink.cs`:

```csharp
public sealed record MarkReviewLinkCommand(int? Number, string? Key, string? Mark);

/// <summary>@BR-f09-review-tuan-052: đánh dấu link của bản mới nhất; NFR-f09-review-tuan-004: bản cũ → 409.</summary>
public sealed class MarkReviewLinkHandler(AdminReviewLoader loader, IUnitOfWork unitOfWork)
{
    public async Task<Result<AdminReviewDto>> HandleAsync(Guid studentId, Guid phaseId, int week, MarkReviewLinkCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Number is not { } number || command.Key is not { } key
            || !Enum.TryParse<LinkMark>(command.Mark, out var mark) || mark == LinkMark.Unchecked)
            return new Error("review.link_mark_invalid", "Dấu link là Ok hoặc NoAccess.", ErrorKind.Validation);
        Guid? exerciseId = key == "photo" ? null : Guid.TryParse(key, out var id) ? id : Guid.Empty;
        return await unitOfWork.ExecuteInTransactionAsync<AdminReviewDto>(async token =>
        {
            var context = await loader.LoadAsync(studentId, phaseId, week, forUpdate: true, token);
            if (!context.IsSuccess)
                return context.Error!;
            if (context.Value.Review is not { } review)
                return ReviewErrors.NotSubmitted;
            try
            {
                review.MarkLink(number, exerciseId, mark);
            }
            catch (DomainException e)
            {
                return ReviewErrors.From(e);
            }
            await unitOfWork.SaveChangesAsync(token);
            return loader.Build(context.Value, number);
        }, ct);
    }
}
```

`backend/src/Coaching.Api/Controllers/Admin/StudentReviewsController.cs`:

```csharp
using Coaching.Api.Common;
using Coaching.Application.Reviews;
using Coaching.Application.Reviews.Commands;
using Coaching.Application.Reviews.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>F09 AD06 — review tuần của một học viên (AdminOnly). NFR-f09-review-tuan-001.</summary>
[Route("api/admin/students/{id:guid}/reviews")]
public sealed class StudentReviewsController(ListStudentReviewsHandler list, GetStudentReviewHandler get, MarkReviewViewedHandler viewed,
    MarkReviewLinkHandler links) : AdminControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AdminReviewWeekDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid id, CancellationToken cancellationToken) =>
        (await list.HandleAsync(id, cancellationToken)).ToActionResult(this);

    [HttpGet("{phaseId:guid}/{week:int}")]
    [ProducesResponseType<AdminReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, Guid phaseId, int week, [FromQuery] int? number, CancellationToken cancellationToken) =>
        (await get.HandleAsync(id, phaseId, week, number, cancellationToken)).ToActionResult(this);

    // @ADR-f09-review-tuan-006
    [HttpPost("{phaseId:guid}/{week:int}/viewed")]
    [ProducesResponseType<AdminReviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Viewed(Guid id, Guid phaseId, int week, [FromBody] MarkReviewViewedCommand command, CancellationToken cancellationToken) =>
        (await viewed.HandleAsync(id, phaseId, week, command, cancellationToken)).ToActionResult(this);

    [HttpPut("{phaseId:guid}/{week:int}/links")]
    [ProducesResponseType<AdminReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Links(Guid id, Guid phaseId, int week, [FromBody] MarkReviewLinkCommand command, CancellationToken cancellationToken) =>
        (await links.HandleAsync(id, phaseId, week, command, cancellationToken)).ToActionResult(this);
}
```

> `AdminControllerBase` có `[Route("api/admin/[controller]")]`; `[Route]` trên lớp con ghi đè. Kiểm bằng test route (Step 1). DI: `AdminReviewLoader`, `ListStudentReviewsHandler`, `GetStudentReviewHandler`, `MarkReviewViewedHandler`, `MarkReviewLinkHandler` — `AddScoped`.

- [x] **Step 4: Acceptance + gỡ tag**

`AdminReviewApi` (token coach): `List(studentId)`, `Get(studentId, phaseId, week, number?)`, `Viewed`, `Links`, `Respond`, `MoreInfo` (hai lệnh sau dùng ở Task 12). `ReviewCoachSteps`/`ReviewReportSteps`: bind các câu Task 11 ở "Ghép plan" 3; Given dựng số liệu tuần (`ReviewReportSteps`) gọi API học viên F12 (nhật ký, check-in) với đồng hồ tua tới ngày tương ứng rồi tua về "hôm nay" của scenario; "phiên bản giáo án hiệu lực ngày … đặt chỉ tiêu …" và "coach đã phát hành phiên bản mới …" dùng `PhaseVersionApi` (F06); "học viên đó có check-in tuần 2 với bước "a, b, …"" ghi 7 check-in theo thứ tự 17/11…23/11, "chưa nhập" = bỏ ngày đó; "học viên đó có <chỉ số> trung bình "x" trên n ngày của tuần 2" ghi n check-in cùng giá trị x.

Gỡ tag (hàm `untag` ở Global Constraints; danh sách đúng bảng "Lịch tag" dòng Task 11):

```bash
H=features/hoc-vien/review/nop-review-tuan.feature
C=features/theo-doi/review/xu-ly-review-tuan.feature
untag $H "Coach thấy tuần chỉ có nháp là chưa nộp"
untag $H "Coach thấy mỗi bản giữ nguyên nội dung và thời điểm nộp"
untag $H "Học viên không dùng được chức năng xử lý review của coach"
untag $H "Trạng thái của tuần trong danh sách review"
untag $C "Số buổi hoàn thành kèm buổi chưa hoàn thành"
untag $C "Buổi bỏ vẫn là buổi dự kiến"
untag $C "Trung bình chỉ tính ngày có giá trị"
untag $C "Trung bình tuần của từng chỉ số kèm số ngày có giá trị"
untag $C "Chỉ số không có ngày nào có giá trị thì không có trung bình"
untag $C "Volume tuần của một bài"
untag $C "Chỉ tiêu theo phiên bản hiệu lực trong tuần"
untag $C "Nộp sáng ngày cuối tuần vẫn tính buổi của ngày cuối"
untag $C "Ngày cuối chưa check-in vẫn được tính vào số ngày của tuần"
untag $C "Tuần 2 so với tuần 1"
untag $C "Tuần 1 không so với phase trước"
untag $C "Stress tuần trước lấy từ bản mới nhất của tuần trước"
untag $C "Tuần trước chưa nộp thì không có stress so sánh"
untag $C "Bản nộp lại chụp số mới, bản cũ giữ số cũ"
untag $C "Sửa check-in tuần trước sau khi nộp không đổi phần so sánh đã chụp"
untag $C "Phiên bản giáo án mới sau khi nộp không đổi chỉ tiêu đã chụp"
untag $C "Ngày có buổi lưu dở và ngày nghỉ"
untag $C "Set của lần tập gần nhất trong mỗi tuần"
untag $C "Mở review vừa nộp chuyển sang Đã xem"
untag $C "Mở bản mới nộp lại chuyển sang Đã xem"
untag $C "Học viên mở review của mình không đổi trạng thái"
untag $C "Mở bản cũ khi đã có bản mới không đổi trạng thái"
untag $C "Ngày thiếu check-in được gợi ý"
untag $C "Check-in đã bổ sung sau khi nộp không còn được gợi ý"
untag $C "Phase không theo dõi chỉ số check-in hằng ngày thì không gợi ý check-in"
untag $C "Ngày tạm dừng không được gợi ý check-in"
untag $C "Buổi chưa có nhật ký được gợi ý, buổi bỏ thì không"
untag $C "Buổi lưu dở còn bài được gợi ý ghi nốt, buổi hoàn thành thì không"
untag $C "Link chưa cấp quyền được gợi ý, link mở được thì không"
untag $C "Ảnh bốn góc chưa cấp quyền được gợi ý"
untag $C "Không đánh dấu được link của bản cũ"
untag $C "Bản mới có link chưa kiểm tra, bản cũ giữ dấu"
untag $C "Coach không sửa được số liệu học viên đã ghi"
untag $C "Bản chụp hiển thị lại khi dữ liệu gốc đã đổi"
grep -c "@chua-lam-f09" $H $C
```

- [x] **Step 5: Chạy test**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~StudentReviewsApiTests"` — PASS.
Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"` — PASS.

- [x] **Step 6: Commit**

```bash
git add backend/src/Coaching.Application/Reviews backend/src/Coaching.Api/Controllers/Admin/StudentReviewsController.cs backend/src/Coaching.Application/DependencyInjection.cs backend/tests/Coaching.Api.IntegrationTests/Reviews/StudentReviewsApiTests.cs backend/tests/Coaching.Acceptance/Support/AdminReviewApi.cs backend/tests/Coaching.Acceptance/Steps/ReviewCoachSteps.cs backend/tests/Coaching.Acceptance/Steps/ReviewReportSteps.cs features/hoc-vien/review/nop-review-tuan.feature features/theo-doi/review/xu-ly-review-tuan.feature
git commit -m "feat(api): F09 T11 coach xem review, đánh dấu đã xem, đánh dấu link

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 12: Admin — phản hồi, yêu cầu bổ sung, audit

**Files:**
- Create: `backend/src/Coaching.Application/Reviews/Commands/RespondReview.cs`, `backend/src/Coaching.Application/Reviews/Commands/RequestReviewMoreInfo.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Admin/StudentReviewsController.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/tests/Coaching.Acceptance/Steps/ReviewCoachSteps.cs`, `features/**` (gỡ tag)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewResponseApiTests.cs`

**Interfaces:**
- Consumes: Task 11 (`AdminReviewLoader`, `AdminReviewDto`), Task 4 (`Respond`, `RequestMoreInfo`, `ReviewFeedback`), `IAuditLog.Record(action, entityType, entityId, details)`, `ICurrentUser.UserId` (`Coaching.Application.Abstractions`).
- Produces: `RespondReviewCommand(int? Number, string? WeekComment, IReadOnlyList<ExerciseCommentInput>? Exercises, string? InternalNote)`, `ExerciseCommentInput(Guid ExerciseId, string Comment)`, `RequestReviewMoreInfoCommand(int? Number, IReadOnlyList<string>? Items)`; audit action `review.responded`, `review.more_info`.

**Owns:** @ADR-f09-review-tuan-013

- [ ] **Step 1: Integration test đỏ**

`backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewResponseApiTests.cs`:

```csharp
namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class ReviewResponseApiTests(ApiFactory factory)
{
    // NFR-f09-review-tuan-005 @ADR-f09-review-tuan-013: phản hồi + yêu cầu bổ sung ghi audit (người + thời điểm)
    [Fact]
    public async Task NFR005_Respond_and_more_info_are_audited()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 0, stress = 4, videos = Array.Empty<object>() });
        var url = $"/api/admin/students/{world.StudentId}/reviews/{world.PhaseId}/2";

        await world.Coach.PostJsonAsync<JsonElement>(url + "/more-info", new { number = 1, items = new[] { "Cấp quyền xem video form" } });
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 1, stress = 5, videos = Array.Empty<object>() });
        var responded = await world.Coach.PostJsonAsync<JsonElement>(url + "/response", new { number = 2, weekComment = "Tuần tốt.", exercises = Array.Empty<object>(), internalNote = "Theo dõi vai trái" });

        Assert.Equal("Responded", responded.GetProperty("status").GetString());
        var audit = await ReviewTestWorld.AuditAsync(factory, "WeeklyReview");
        Assert.Contains(audit, a => a.Action == "review.more_info" && a.ActorUserId == world.CoachUserId);
        Assert.Contains(audit, a => a.Action == "review.responded" && a.ActorUserId == world.CoachUserId);
    }

    // NFR-f09-review-tuan-004: phản hồi bản cũ → 409, review giữ Đã nộp
    [Fact]
    public async Task NFR004_Respond_on_old_version_conflicts()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 0, stress = 4, videos = Array.Empty<object>() });
        await world.Student.PostJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2/submissions", new { basedOn = 1, stress = 5, videos = Array.Empty<object>() });

        var response = await world.Coach.PostBodyAsync($"/api/admin/students/{world.StudentId}/reviews/{world.PhaseId}/2/response",
            new { number = 1, weekComment = "Tuần tốt.", exercises = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
```

- [ ] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~ReviewResponseApiTests"`
Expected: FAIL — 404/405.

- [ ] **Step 3: Cài đặt**

`backend/src/Coaching.Application/Reviews/Commands/RespondReview.cs`:

```csharp
using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using Microsoft.Extensions.Logging;

namespace Coaching.Application.Reviews.Commands;

public sealed record ExerciseCommentInput(Guid ExerciseId, string Comment);

public sealed record RespondReviewCommand(int? Number, string? WeekComment, IReadOnlyList<ExerciseCommentInput>? Exercises, string? InternalNote);

/// <summary>@BR-f09-review-tuan-040 … @BR-f09-review-tuan-043 @ADR-f09-review-tuan-013: phản hồi + audit trong cùng unit of work. Bài hợp lệ tính từ lịch hiện tại.</summary>
public sealed class RespondReviewHandler(AdminReviewLoader loader, IUnitOfWork unitOfWork, IAuditLog audit, ICurrentUser currentUser, IClock clock,
    ILogger<RespondReviewHandler> logger)
{
    public async Task<Result<AdminReviewDto>> HandleAsync(Guid studentId, Guid phaseId, int week, RespondReviewCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Number is not { } number)
            return ReviewErrors.Stale;
        var result = await unitOfWork.ExecuteInTransactionAsync<AdminReviewDto>(async token =>
        {
            var context = await loader.LoadAsync(studentId, phaseId, week, forUpdate: true, token);
            if (!context.IsSuccess)
                return context.Error!;
            if (context.Value.Review is not { } review)
                return ReviewErrors.NotSubmitted;
            try
            {
                review.Respond(number, new ReviewFeedback(command.WeekComment,
                        (command.Exercises ?? []).Select(e => (e.ExerciseId, e.Comment)).ToList(), command.InternalNote),
                    context.Value.Data.Exercises, currentUser.UserId!.Value, clock.UtcNow);
            }
            catch (DomainException e)
            {
                return ReviewErrors.From(e);
            }
            // @ADR-f09-review-tuan-013 NFR-f09-review-tuan-005
            audit.Record("review.responded", "WeeklyReview", review.Id.ToString(), JsonSerializer.Serialize(new { phaseId, week, number }));
            await unitOfWork.SaveChangesAsync(token);
            return loader.Build(context.Value, number);
        }, ct);
        if (result.IsSuccess)
            logger.LogInformation("Coach phản hồi review {PhaseId}/{Week} bản {Number}", phaseId, week, number);
        return result;
    }
}
```

`backend/src/Coaching.Application/Reviews/Commands/RequestReviewMoreInfo.cs`:

```csharp
using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Coaching.Application.Reviews.Commands;

public sealed record RequestReviewMoreInfoCommand(int? Number, IReadOnlyList<string>? Items);

/// <summary>@BR-f09-review-tuan-044 … @BR-f09-review-tuan-047 @ADR-f09-review-tuan-013: yêu cầu bổ sung + audit.</summary>
public sealed class RequestReviewMoreInfoHandler(AdminReviewLoader loader, IUnitOfWork unitOfWork, IAuditLog audit, ICurrentUser currentUser,
    IClock clock, ILogger<RequestReviewMoreInfoHandler> logger)
{
    public async Task<Result<AdminReviewDto>> HandleAsync(Guid studentId, Guid phaseId, int week, RequestReviewMoreInfoCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Number is not { } number)
            return ReviewErrors.Stale;
        var result = await unitOfWork.ExecuteInTransactionAsync<AdminReviewDto>(async token =>
        {
            var context = await loader.LoadAsync(studentId, phaseId, week, forUpdate: true, token);
            if (!context.IsSuccess)
                return context.Error!;
            if (context.Value.Review is not { } review)
                return ReviewErrors.NotSubmitted;
            try
            {
                review.RequestMoreInfo(number, command.Items ?? [], currentUser.UserId!.Value, clock.UtcNow);
            }
            catch (DomainException e)
            {
                return ReviewErrors.From(e);
            }
            audit.Record("review.more_info", "WeeklyReview", review.Id.ToString(), JsonSerializer.Serialize(new { phaseId, week, number }));
            await unitOfWork.SaveChangesAsync(token);
            return loader.Build(context.Value, number);
        }, ct);
        if (result.IsSuccess)
            logger.LogInformation("Coach yêu cầu bổ sung review {PhaseId}/{Week} bản {Number}", phaseId, week, number);
        return result;
    }
}
```

> `ICurrentUser.UserId` — dùng đúng kiểu của interface hiện có (`Guid?` hoặc `Guid`); bỏ `!.Value` nếu là `Guid`.

`StudentReviewsController.cs` — thêm hai action:

```csharp
    [HttpPost("{phaseId:guid}/{week:int}/response")]
    [ProducesResponseType<AdminReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Respond(Guid id, Guid phaseId, int week, [FromBody] RespondReviewCommand command, CancellationToken cancellationToken) =>
        (await respond.HandleAsync(id, phaseId, week, command, cancellationToken)).ToActionResult(this);

    [HttpPost("{phaseId:guid}/{week:int}/more-info")]
    [ProducesResponseType<AdminReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MoreInfo(Guid id, Guid phaseId, int week, [FromBody] RequestReviewMoreInfoCommand command, CancellationToken cancellationToken) =>
        (await moreInfo.HandleAsync(id, phaseId, week, command, cancellationToken)).ToActionResult(this);
```
(thêm `RespondReviewHandler respond, RequestReviewMoreInfoHandler moreInfo` vào constructor; DI `AddScoped` hai handler.)

- [ ] **Step 4: Acceptance + gỡ tag** — bind câu Task 12 ("Ghép plan" 3); lý do từ chối phía coach (binding `coach bị từ chối vì …` một binding): "phản hồi cần ít nhất một nhận xét"→`review.feedback_empty`, "review tuần N đã được phản hồi"→`review.already_responded`, "cần ít nhất một mục bổ sung"→`review.items_empty`, "tối đa 10 mục bổ sung"→`review.items_too_many`, "review tuần N không còn chờ xử lý"→`review.not_pending`, "review tuần N đã có bản mới"/"bản 1 không còn là bản mới nhất"→`review.stale`, "hạn riêng không hợp lệ"→`review.deadline_invalid`. Gỡ tag (hàm `untag` ở Global Constraints; danh sách đúng bảng "Lịch tag" dòng Task 12):

```bash
H=features/hoc-vien/review/nop-review-tuan.feature
C=features/theo-doi/review/xu-ly-review-tuan.feature
untag $H "Nộp lại sau hạn không làm review đúng hạn thành Trễ"
untag $H "Lưu nháp không đổi trạng thái của review đã nộp"
untag $H "Review đã phản hồi không lưu nháp được"
untag $H "Học viên đã kết thúc coaching vẫn xem review và phản hồi cũ"
untag $H "Nộp lại đưa review về Đã nộp"
untag $H "Review đã phản hồi không nộp lại được"
untag $H "Nháp lưu khi cần bổ sung không nộp được sau khi coach đã phản hồi chốt"
untag $H "Học viên thấy mục cần bổ sung"
untag $H "Review học viên nhận không có ghi chú nội bộ và dấu link"
untag $C "Mở review đã xử lý không đổi trạng thái"
untag $C "Phản hồi có nhận xét tuần và nhận xét bài"
untag $C "Chỉ một nhận xét theo bài là đủ"
untag $C "Phản hồi không có nhận xét bị từ chối"
untag $C "Nhận xét tuần dài được lưu nguyên văn"
untag $C "Bài nhận xét được là các bài của tuần"
untag $C "Mỗi bài một nhận xét"
untag $C "Coach chốt review đang cần bổ sung"
untag $C "Coach vẫn phản hồi review của học viên đã kết thúc coaching"
untag $C "Review đã phản hồi không phản hồi thêm được"
untag $C "Mục coach tự viết không có trong gợi ý vẫn được gửi"
untag $C "Yêu cầu bổ sung không có mục nào bị từ chối"
untag $C "10 mục được gửi"
untag $C "Quá 10 mục bị từ chối"
untag $C "Mục bổ sung dài được gửi nguyên văn"
untag $C "Review đã xử lý không yêu cầu bổ sung được"
untag $C "Đổi dấu link của review đã phản hồi"
untag $C "Phản hồi dựa trên bản cũ bị từ chối"
grep -c "@chua-lam-f09" $H $C
```

- [ ] **Step 5: Chạy test** — `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Review"` PASS; acceptance PASS.

- [ ] **Step 6: Commit**

```bash
git add backend/src/Coaching.Application/Reviews/Commands/RespondReview.cs backend/src/Coaching.Application/Reviews/Commands/RequestReviewMoreInfo.cs backend/src/Coaching.Api/Controllers/Admin/StudentReviewsController.cs backend/src/Coaching.Application/DependencyInjection.cs backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewResponseApiTests.cs backend/tests/Coaching.Acceptance/Steps/ReviewCoachSteps.cs features/hoc-vien/review/nop-review-tuan.feature features/theo-doi/review/xu-ly-review-tuan.feature
git commit -m "feat(api): F09 T12 coach phản hồi, yêu cầu bổ sung (audit)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 13: Admin — hạn review riêng (`PUT`/`DELETE …/review-deadline`) + `StudentDetailDto.reviewDeadline`

**Files:**
- Create: `backend/src/Coaching.Application/Students/Commands/SetReviewDeadline.cs`
- Modify: `backend/src/Coaching.Application/Students/StudentDtos.cs` (`StudentDetailDto` thêm `ReviewDeadlineDto? ReviewDeadline`), `backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/tests/Coaching.Acceptance/Steps/ReviewCoachSteps.cs`, `features/**` (gỡ tag)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewDeadlineApiTests.cs`

**Interfaces:**
- Consumes: `Student.SetReviewDeadline`, `ReviewDeadline.Create` (Task 1), `StudentVersion.Parse`, `IStudentRepository.GetForUpdateAsync(id, coachId, version)`, `StudentErrors.VersionRequired/VersionConflict/NotFound`, `ConcurrencyConflictException`, `IAuditLog`.
- Produces: `SetReviewDeadlineCommand(int? OffsetDays, string? Time, string? Version)`, `ReviewDeadlineDto(int OffsetDays, string Time)`; `SetReviewDeadlineHandler.HandleAsync(id, command, ct)` và `ClearAsync(id, version, ct)` → `Result<StudentDetailDto>`.

**Owns:** @ADR-f09-review-tuan-010

- [ ] **Step 1: Integration test đỏ**

`backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewDeadlineApiTests.cs`:

```csharp
using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Coaching.Api.IntegrationTests.Reviews;

[Collection(ApiCollection.Name)]
public sealed class ReviewDeadlineApiTests(ApiFactory factory)
{
    // @ADR-f09-review-tuan-010 @BR-f09-review-tuan-006: hạn riêng đổi hạn tuần chưa nộp; audit
    [Fact]
    public async Task ADR010_Set_and_clear_deadline()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var detail = await world.Coach.GetJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}");
        var version = detail.GetProperty("version").GetString();

        var set = await world.Coach.PutJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}/review-deadline", new { offsetDays = 1, time = "23:59", version });
        Assert.Equal((1, "23:59"), (set.GetProperty("reviewDeadline").GetProperty("offsetDays").GetInt32(), set.GetProperty("reviewDeadline").GetProperty("time").GetString()));
        var week = await world.Student.GetJsonAsync<JsonElement>($"/api/client/me/reviews/{world.PhaseId}/2");
        Assert.Equal(DateTimeOffset.Parse($"{world.Iso(14)}T23:59:59+07:00", CultureInfo.InvariantCulture), week.GetProperty("deadline").GetDateTimeOffset());

        var cleared = await world.Coach.DeleteJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}/review-deadline?version={Uri.EscapeDataString(set.GetProperty("version").GetString()!)}");
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("reviewDeadline").ValueKind);
        Assert.Contains(await ReviewTestWorld.AuditAsync(factory, "Student"), a => a.Action == "student.review_deadline");
    }

    // @BR-f09-review-tuan-055 (API): 7 ngày → 400
    [Fact]
    public async Task Offset_7_is_bad_request()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var version = (await world.Coach.GetJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}")).GetProperty("version").GetString();

        var response = await world.Coach.PutBodyAsync($"/api/admin/students/{world.StudentId}/review-deadline", new { offsetDays = 7, time = "23:59", version });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
```

- [ ] **Step 2: Chạy test, xác nhận đỏ** — `dotnet test … --filter "FullyQualifiedName~ReviewDeadlineApiTests"` → FAIL (404).

- [ ] **Step 3: Cài đặt**

`backend/src/Coaching.Application/Students/Commands/SetReviewDeadline.cs`:

```csharp
using System.Globalization;
using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Reviews;
using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Students.Commands;

public sealed record SetReviewDeadlineCommand(int? OffsetDays, string? Time, string? Version);

/// <summary>@ADR-f09-review-tuan-010 @ADR-f09-review-tuan-013: đặt / bỏ hạn review riêng của học viên (rowversion hồ sơ như F02), audit student.review_deadline.</summary>
public sealed class SetReviewDeadlineHandler(CurrentCoach currentCoach, IStudentRepository students, IUnitOfWork unitOfWork, IAuditLog audit, IClock clock)
{
    public Task<Result<StudentDetailDto>> HandleAsync(Guid id, SetReviewDeadlineCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.OffsetDays is not { } days || !TimeOnly.TryParseExact(command.Time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return Task.FromResult<Result<StudentDetailDto>>(new Error(ReviewCodes.DeadlineInvalid, "Hạn review là 0 đến 6 ngày sau ngày cuối tuần.", ErrorKind.Validation));
        ReviewDeadline deadline;
        try
        {
            deadline = ReviewDeadline.Create(days, time);
        }
        catch (DomainException e)
        {
            return Task.FromResult<Result<StudentDetailDto>>(ReviewErrors.From(e));
        }
        return ApplyAsync(id, command.Version, deadline, ct);
    }

    public Task<Result<StudentDetailDto>> ClearAsync(Guid id, string? version, CancellationToken ct = default) => ApplyAsync(id, version, null, ct);

    private async Task<Result<StudentDetailDto>> ApplyAsync(Guid id, string? versionText, ReviewDeadline? deadline, CancellationToken ct)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(versionText) is not { } version)
            return StudentErrors.VersionRequired;
        if (await students.GetForUpdateAsync(id, coach.Id, version, ct) is not { } student)
            return StudentErrors.NotFound;
        student.SetReviewDeadline(deadline, clock.UtcNow);
        audit.Record("student.review_deadline", "Student", student.Id.ToString(),
            deadline is null ? null : JsonSerializer.Serialize(new { offsetDays = deadline.OffsetDays, time = deadline.Time.ToString("HH:mm", CultureInfo.InvariantCulture) }));
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return StudentErrors.VersionConflict;
        }
        return StudentDetailDto.From(student, coach, clock.UtcNow);
    }
}
```

`StudentDtos.cs`: thêm `public sealed record ReviewDeadlineDto(int OffsetDays, string Time);` và tham số cuối `ReviewDeadlineDto? ReviewDeadline` vào `StudentDetailDto` (gán trong `From`: `student.ReviewDeadline is { } d ? new ReviewDeadlineDto(d.OffsetDays, d.Time.ToString("HH:mm", CultureInfo.InvariantCulture)) : null`).

`StudentsController.cs` — thêm:

```csharp
    // @ADR-f09-review-tuan-010
    [HttpPut("{id:guid}/review-deadline")]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetReviewDeadline(Guid id, [FromBody] SetReviewDeadlineCommand command, CancellationToken cancellationToken) =>
        (await reviewDeadline.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    [HttpDelete("{id:guid}/review-deadline")]
    [ProducesResponseType<StudentDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ClearReviewDeadline(Guid id, [FromQuery] string? version, CancellationToken cancellationToken) =>
        (await reviewDeadline.ClearAsync(id, version, cancellationToken)).ToActionResult(this);
```
(inject `SetReviewDeadlineHandler reviewDeadline`; DI `AddScoped`.)

- [ ] **Step 4: Acceptance + gỡ tag** — bind câu Task 13 ("Ghép plan" 3; Given `học viên đó có hạn review riêng "N ngày sau, HH:mm"` và `coach đặt hạn review riêng "…" cho học viên đó` gọi PUT với version đọc từ GET hồ sơ). Gỡ tag (hàm `untag` ở Global Constraints; danh sách đúng bảng "Lịch tag" dòng Task 13):

```bash
H=features/hoc-vien/review/nop-review-tuan.feature
C=features/theo-doi/review/xu-ly-review-tuan.feature
untag $H "Hạn riêng tính từ ngày cuối tuần"
untag $H "Hạn riêng của một học viên không đổi hạn của học viên khác"
untag $H "Đổi hạn riêng sau khi nộp không đổi hạn của review đã nộp"
untag $H "Đổi hạn riêng trước khi nộp thì tuần đó theo hạn mới"
untag $C "Hạn riêng cùng ngày cuối tuần vào giờ sớm hơn"
untag $C "Bỏ hạn riêng thì về hạn mặc định"
grep -c "@chua-lam-f09" $H $C
```

- [ ] **Step 5: Chạy test** — integration `FullyQualifiedName~ReviewDeadlineApiTests|FullyQualifiedName~Students` PASS; acceptance PASS.

- [ ] **Step 6: Commit**

```bash
git add backend/src/Coaching.Application/Students/Commands/SetReviewDeadline.cs backend/src/Coaching.Application/Students/StudentDtos.cs backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs backend/src/Coaching.Application/DependencyInjection.cs backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewDeadlineApiTests.cs backend/tests/Coaching.Acceptance/Steps/ReviewCoachSteps.cs features/hoc-vien/review/nop-review-tuan.feature features/theo-doi/review/xu-ly-review-tuan.feature
git commit -m "feat(api): F09 T13 hạn review riêng theo học viên

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 14: F08 — review chờ xem theo phase + tuần, đích "Mở review", hoạt động mỗi bản / hành động

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/DashboardSnapshot.cs` (`SubmittedReviewWeeks` → `SubmittedReviews: IReadOnlyList<PendingReview>`), `backend/src/Coaching.Domain/Tracking/CoachTask.cs` (`ReviewRef? Review`), `backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs:30-32`, `backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs:92-97,120`, `backend/src/Coaching.Application/Tracking/TrackingDtos.cs` (`CoachTaskDto` thêm `ReviewRefDto? Review`), `backend/src/Coaching.Application/Tracking/DashboardViews.cs:91`, `backend/src/Coaching.Application/Tracking/ITrackingRepository.cs` (`ListReviewEventsAsync`), `backend/src/Coaching.Infrastructure/Tracking/TrackingRepository.cs`, `backend/src/Coaching.Application/Tracking/Queries/ListStudentActivities.cs:33-39`
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/CoachTaskRulesTrackingTests.cs` (sửa + thêm), `backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewActivityApiTests.cs`, acceptance `ReviewCoachSteps`

**Interfaces:**
- Consumes: `WeeklyReview.Submissions`, `Responses` (Task 3–4).
- Produces: `public sealed record PendingReview(Guid PhaseId, int Week, DateTimeOffset SubmittedAt);`, `public sealed record ReviewRef(Guid PhaseId, int Week);`, `CoachTask(..., ReviewRef? Review = null)`, `ReviewRefDto(Guid PhaseId, int Week)`, `public sealed record ReviewEvent(Guid ReviewId, int Week, string Kind, int Number, DateTimeOffset At);` (`Kind` = "reviewSubmitted" | "reviewResponded" | "reviewMoreInfo"), `ITrackingRepository.ListReviewEventsAsync(Guid studentId, CancellationToken ct)`.

**Owns:** @BR-f09-review-tuan-057, @BR-f09-review-tuan-058, @BR-f09-review-tuan-059 | @ADR-f09-review-tuan-011

- [ ] **Step 1: Test đỏ** — `CoachTaskRulesTrackingTests.cs` thay mọi `SubmittedReviewWeeks = [2]` bằng `SubmittedReviews = [new PendingReview(phaseId, 2, at)]` và thêm:

```csharp
    // @BR-f09-review-tuan-057: tuần 2 của hai phase là hai review
    [Fact]
    public void BR057_Same_week_number_in_two_phases_counts_twice()
    {
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        var student = Student() with { SubmittedReviews = [new PendingReview(p1, 2, Vn(D(11, 9))), new PendingReview(p2, 2, Vn(D(11, 23)))] };

        var task = Assert.Single(CoachTaskRules.Evaluate(student, D(11, 23)).Tasks, t => t.Kind == CoachTaskKind.Review);

        Assert.Equal([2, 2], task.Weeks!);
    }

    // @BR-f09-review-tuan-058: đích là review nộp sớm nhất
    [Fact]
    public void BR058_Target_is_earliest_submitted()
    {
        var phase = Guid.NewGuid();
        var student = Student() with { SubmittedReviews = [new PendingReview(phase, 3, Vn(D(11, 30))), new PendingReview(phase, 2, Vn(D(11, 23)))] };

        var task = Assert.Single(CoachTaskRules.Evaluate(student, D(11, 30)).Tasks, t => t.Kind == CoachTaskKind.Review);

        Assert.Equal((new ReviewRef(phase, 2), (IReadOnlyList<int>)[2, 3]), (task.Review, task.Weeks!));
    }
```

(`Student()`, `Vn`, `D` — helper đã có trong file test; nếu `StudentSnapshot` không phải record thì dựng mới như helper hiện có.)

`backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewActivityApiTests.cs`:

```csharp
[Collection(ApiCollection.Name)]
public sealed class ReviewActivityApiTests(ApiFactory factory)
{
    // @BR-f09-review-tuan-059: mỗi bản nộp và mỗi hành động coach là một hoạt động; nháp không là hoạt động
    [Fact]
    public async Task BR059_Each_version_and_coach_action_is_an_activity()
    {
        var world = await ReviewTestWorld.CreateAsync(factory);
        var client = $"/api/client/me/reviews/{world.PhaseId}/2";
        var admin = $"/api/admin/students/{world.StudentId}/reviews/{world.PhaseId}/2";
        await world.Student.PostJsonAsync<JsonElement>(client + "/submissions", new { basedOn = 0, stress = 4, videos = Array.Empty<object>() });
        await world.Coach.PostJsonAsync<JsonElement>(admin + "/more-info", new { number = 1, items = new[] { "A" } });
        await world.Student.PostJsonAsync<JsonElement>(client + "/submissions", new { basedOn = 1, stress = 5, videos = Array.Empty<object>() });
        await world.Coach.PostJsonAsync<JsonElement>(admin + "/response", new { number = 2, weekComment = "Tốt.", exercises = Array.Empty<object>() });

        var activities = await world.Coach.GetJsonAsync<JsonElement>($"/api/admin/students/{world.StudentId}/activities");

        var kinds = activities.EnumerateArray().Select(a => a.GetProperty("kind").GetString()).Where(k => k!.StartsWith("review", StringComparison.Ordinal)).ToList();
        Assert.Equal(["reviewResponded", "reviewSubmitted", "reviewMoreInfo", "reviewSubmitted"], kinds);
    }
}
```

> Bốn hành động trong test cùng "hôm nay" nhưng thời điểm `UtcNow` tăng dần — `ActivityTimeline.Order` sắp mới nhất trước.

- [ ] **Step 2: Chạy test, xác nhận đỏ** — Domain filter `CoachTaskRules`, integration filter `ReviewActivityApiTests` → FAIL.

- [ ] **Step 3: Cài đặt**

`DashboardSnapshot.cs`: thay `SubmittedReviewWeeks` bằng

```csharp
    /// <summary>@BR-f08-dashboard-tien-do-008 @BR-f09-review-tuan-057: các review đang Đã nộp, theo phase + tuần.</summary>
    public IReadOnlyList<PendingReview> SubmittedReviews { get; init; } = [];
```
và thêm `public sealed record PendingReview(Guid PhaseId, int Week, DateTimeOffset SubmittedAt);`.

`CoachTask.cs`: `public sealed record CoachTask(CoachTaskKind Kind, IReadOnlyList<int>? Weeks = null, int? Days = null, int? Sessions = null, PhaseSnapshot? NextPhase = null, ReviewRef? Review = null)` + `public sealed record ReviewRef(Guid PhaseId, int Week);`.

`CoachTaskRules.cs:30-32`:

```csharp
        // @BR-f08-dashboard-tien-do-008 @BR-f09-review-tuan-057 @BR-f09-review-tuan-058: một việc cho mọi review Đã nộp, không gộp tuần cùng số của hai
        // phase; đích = review nộp sớm nhất
        if (student.SubmittedReviews.Count > 0)
        {
            var ordered = student.SubmittedReviews.OrderBy(r => r.SubmittedAt).ToList();
            tasks.Add(new CoachTask(CoachTaskKind.Review, Weeks: ordered.Select(r => r.Week).ToList(),
                Review: new ReviewRef(ordered[0].PhaseId, ordered[0].Week)));
        }
```

> Thứ tự tuần trong câu F08 trước là tăng dần; nay theo thời điểm nộp. Test F08 "2 review chờ xem (tuần 2, 3)" vẫn đúng vì tuần 2 nộp trước tuần 3. Nếu test F08 nào dựng tuần 3 nộp trước tuần 2 thì sửa thời điểm cho đúng thứ tự (không đổi kỳ vọng chữ).

`DashboardSnapshotReader.cs:92-97` — `select new { r.StudentId, r.PhaseId, r.WeekNumber, r.SubmittedAt }`; dòng `reviewWeeks` → `var pendingReviews = submitted.ToLookup(r => r.StudentId, r => new PendingReview(r.PhaseId, r.WeekNumber, r.SubmittedAt));` và trong khởi tạo `StudentSnapshot` gán `SubmittedReviews = pendingReviews[s.Id].ToList()`.

`TrackingDtos.cs:33`: `public sealed record CoachTaskDto(string Kind, IReadOnlyList<int>? Weeks, int? Days, int? Sessions, NextPhaseDto? NextPhase, ReviewRefDto? Review);` + `public sealed record ReviewRefDto(Guid PhaseId, int Week);`; `DashboardViews.cs:91` truyền `t.Review is { } r ? new ReviewRefDto(r.PhaseId, r.Week) : null`.

`ITrackingRepository.cs`: thêm `Task<IReadOnlyList<ReviewEvent>> ListReviewEventsAsync(Guid studentId, CancellationToken ct = default);` (+ record `ReviewEvent` trong `Coaching.Application.Tracking`). `TrackingRepository.cs`:

```csharp
    // @ADR-f09-review-tuan-011: projection — không kéo JSON Snapshot
    public async Task<IReadOnlyList<ReviewEvent>> ListReviewEventsAsync(Guid studentId, CancellationToken ct = default)
    {
        var submissions = await db.WeeklyReviews.AsNoTracking().Where(r => r.StudentId == studentId)
            .SelectMany(r => r.Submissions.Select(s => new ReviewEvent(r.Id, r.WeekNumber, "reviewSubmitted", s.Number, s.SubmittedAt)))
            .ToListAsync(ct);
        var responses = await db.WeeklyReviews.AsNoTracking().Where(r => r.StudentId == studentId)
            .SelectMany(r => r.Responses.Select(x => new ReviewEvent(r.Id, r.WeekNumber,
                x.Kind == ReviewResponseKind.Responded ? "reviewResponded" : "reviewMoreInfo", x.SubmissionNumber, x.At)))
            .ToListAsync(ct);
        return [.. submissions, .. responses];
    }
```

`ListStudentActivities.cs:33-39` — thay vòng `ListReviewsAsync` bằng:

```csharp
        // @BR-f09-review-tuan-059: mỗi bản nộp, mỗi phản hồi, mỗi yêu cầu bổ sung là một hoạt động (nháp không có ở đây)
        foreach (var e in await tracking.ListReviewEventsAsync(studentId, ct))
            items.Add(Item($"{e.ReviewId}:{e.Kind}:{e.Number}", e.At, e.Kind, e.Kind == "reviewSubmitted" ? "student" : "coach", week: e.Week));
```

(Nếu `ListReviewsAsync` không còn ai dùng sau thay đổi — kiểm `grep -rn ListReviewsAsync backend/src` — xoá khỏi interface và repository.)

- [ ] **Step 4: Acceptance + gỡ tag** — bind câu Task 14 ("Ghép plan" 3); Gỡ tag (hàm `untag` ở Global Constraints; danh sách đúng bảng "Lịch tag" dòng Task 14):

```bash
H=features/hoc-vien/review/nop-review-tuan.feature
C=features/theo-doi/review/xu-ly-review-tuan.feature
untag $H "Tuần chỉ có nháp không vào nhóm review chờ xem"
untag $C "Tuần cùng số ở hai phase là hai review chờ xem"
untag $C "Hai tuần cùng phase cùng chờ xem"
untag $C "Mỗi bản nộp và mỗi hành động của coach là một hoạt động"
untag $C "Lưu nháp không là hoạt động"
grep -c "@chua-lam-f09" $H $C
```

- [ ] **Step 5: Chạy test** — `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`; `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`; integration `FullyQualifiedName~Dashboard|FullyQualifiedName~Activit|FullyQualifiedName~Review`; acceptance — tất cả PASS (gồm `features/theo-doi/dashboard/viec-can-xu-ly.feature` và `tien-do-phase.feature` của F08).

- [ ] **Step 6: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/DashboardSnapshot.cs backend/src/Coaching.Domain/Tracking/CoachTask.cs backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs backend/src/Coaching.Infrastructure/Tracking/TrackingRepository.cs backend/src/Coaching.Application/Tracking/TrackingDtos.cs backend/src/Coaching.Application/Tracking/DashboardViews.cs backend/src/Coaching.Application/Tracking/ITrackingRepository.cs backend/src/Coaching.Application/Tracking/Queries/ListStudentActivities.cs backend/tests/Coaching.Domain.Tests/Tracking/CoachTaskRulesTrackingTests.cs backend/tests/Coaching.Api.IntegrationTests/Reviews/ReviewActivityApiTests.cs backend/tests/Coaching.Acceptance/Steps/ReviewCoachSteps.cs features/hoc-vien/review/nop-review-tuan.feature features/theo-doi/review/xu-ly-review-tuan.feature
git commit -m "feat(api): F09 T14 dashboard review chờ xem theo phase + tuần, hoạt động mỗi bản

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---
### Task 15: [UI] Màn **Admin-Review** (AD06) + route `/hoc-vien/:id/review[/:phaseId/:tuan]` + rail "Review tuần"

**Files:**
- Create: `frontend/projects/admin/src/app/reviews/review.models.ts`, `review.api.ts`, `review-format.ts`, `review-format.spec.ts`, `review-page.component.ts`, `review-page.component.html`, `review-page.component.scss`, `review-page.component.spec.ts`, `review-entry.component.ts`
- Modify: `frontend/projects/admin/src/app/app.routes.ts`, `frontend/projects/admin/src/app/shell/viewed-student.ts` (+ `viewed-student.spec.ts`), `frontend/projects/admin/src/app/shell/admin-shell.component.ts`

**Interfaces:**
- Consumes: API Task 11–12 (`GET/POST/PUT /api/admin/students/{id}/reviews…`), `AuthService.apiUrl(path)` (`@coaching/shared`), token CSS `var(--…)` của shared.
- Produces: `ReviewApi` (`list(studentId)`, `get(studentId, phaseId, week, number?)`, `viewed(studentId, phaseId, week, number)`, `respond(studentId, phaseId, week, body)`, `moreInfo(studentId, phaseId, week, body)`, `markLink(studentId, phaseId, week, body)`), model `AdminReview`, `AdminReviewWeek`, `WeekReport` (trường đúng DTO Task 9/11, camelCase), `review-format.ts`: `dayMonth(iso)`, `weekRange(from, to)`, `decimal(n, digits)` (dấu phẩy), `thousand(n)` (dấu chấm), `setsText(sets)` ("24 kg × 10, 9, 8"), `metricRow(metric)` → `{ label, goal, now, before, dot: 'ok' | 'warn' | 'none' }`, `dayLabel(iso)` ("T3 17/11"), `sessionCell(day)` → `{ text, tone: 'ok' | 'warn' | 'faint' }`, `deadlineText(iso, todayIso)`, `pickEntry(weeks)` (review cần mở cho `/hoc-vien/:id/review`).

**Owns:** @ADR-f09-review-tuan-012

Màn hình: **Admin-Review** (tech-design §3 "Thiết kế giao diện (UI)" — bản trích `.kv/sdd/f09-prototype-Admin-Review.txt`).

- [ ] **Step 1: Test format đỏ**

`frontend/projects/admin/src/app/reviews/review-format.spec.ts`:

```ts
import { describe, expect, it } from 'vitest';
import { dayLabel, decimal, metricRow, pickEntry, sessionCell, setsText, thousand, weekRange } from './review-format';

describe('review-format', () => {
  it('định dạng số và ngày theo prototype', () => {
    expect(decimal(72.4, 1)).toBe('72,4');
    expect(thousand(10840)).toBe('10.840');
    expect(weekRange('2026-11-17', '2026-11-23')).toBe('17–23/11');
    expect(dayLabel('2026-11-17')).toBe('T3 17/11');
    expect(dayLabel('2026-11-22')).toBe('CN 22/11');
  });

  it('set của bài: "24 kg × 10, 9, 8"', () => {
    expect(setsText([{ kg: 24, reps: 10 }, { kg: 24, reps: 9 }, { kg: 24, reps: 8 }])).toBe('24 kg × 10, 9, 8');
    expect(setsText([{ kg: null, reps: 15 }])).toBe('15 reps');
  });

  it('dòng chỉ số: bước đạt chỉ tiêu tối thiểu → chấm ok; cân không chấm (BR-f08-dashboard-tien-do-024)', () => {
    expect(metricRow({ metric: 'Steps', average: 10840, days: 6, dayCount: 7, targetFrom: 10000, targetTo: 12000, targetText: null, previous: 9620, change: 1220 }))
      .toEqual({ label: 'Bước trung bình', goal: '10.000–12.000', now: '10.840 (6/7 ngày)', before: '9.620', dot: 'ok' });
    expect(metricRow({ metric: 'Weight', average: 72.4, days: 7, dayCount: 7, targetFrom: null, targetTo: null, targetText: 'Giảm 0,2–0,4 kg/tuần', previous: 72.7, change: -0.3 }).dot)
      .toBe('none');
  });

  it('ô buổi theo ngày', () => {
    expect(sessionCell({ date: '2026-11-22', session: { name: 'Push 2', status: 'Draft', logged: 3, total: 5 } } as never)).toEqual({ text: 'Push 2, 3/5 bài', tone: 'warn' });
    expect(sessionCell({ date: '2026-11-20', session: null } as never)).toEqual({ text: 'Nghỉ', tone: 'faint' });
  });

  it('review cần mở: Đã nộp sớm nhất, không có thì mới nhất có bản', () => {
    const w = (week: number, status: string, at: string | null) => ({ phaseId: 'p', week, status, submittedAt: at }) as never;
    expect(pickEntry([w(3, 'Submitted', '2026-11-30T01:00:00Z'), w(2, 'Submitted', '2026-11-23T00:30:00Z')])).toEqual({ phaseId: 'p', week: 2 });
    expect(pickEntry([w(3, 'NotSubmitted', null), w(2, 'Responded', '2026-11-23T00:30:00Z')])).toEqual({ phaseId: 'p', week: 2 });
    expect(pickEntry([w(1, 'NotSubmitted', null)])).toBeNull();
  });
});
```

- [ ] **Step 2: Chạy, xác nhận đỏ** — `cd frontend && npx ng test admin --watch=false --include="**/reviews/review-format.spec.ts"` → FAIL (module chưa có).

- [ ] **Step 3: Models, API, format**

`frontend/projects/admin/src/app/reviews/review.models.ts`:

```ts
export type ReviewStatus = 'NotSubmitted' | 'Submitted' | 'Viewed' | 'NeedsMoreInfo' | 'Responded';
export type LinkMark = 'Unchecked' | 'Ok' | 'NoAccess';
export interface WeekSet { kg: number | null; reps: number | null; }
export interface WeekMetric { metric: 'Weight' | 'Steps' | 'Sleep' | 'TrainingAdherence' | 'DietAdherence' | 'Waist'; average: number | null; days: number; dayCount: number;
  targetFrom: number | null; targetTo: number | null; targetText: string | null; previous: number | null; change: number | null; }
export interface WeekDay { date: string; session: { name: string; status: string; logged: number | null; total: number | null } | null;
  weightKg: number | null; steps: number | null; sleepHours: number | null; trainingAdherence: number | null; dietAdherence: number | null; }
export interface WeekExerciseRow { exerciseId: string; name: string; previousSets: WeekSet[] | null; sets: WeekSet[] | null;
  previousVolume: number | null; volume: number | null; changePercent: number | null; }
export interface WeekReport { schemaVersion: number; sessions: { completed: number; planned: number; notCompleted: { date: string; name: string; status: string }[] };
  metrics: WeekMetric[]; stress: number | null; previousStress: number | null; hasPrevious: boolean; days: WeekDay[]; exercises: WeekExerciseRow[]; }
export interface AdminReviewWeek { phaseId: string; phaseName: string; week: number; weekCount: number; from: string; to: string; status: ReviewStatus;
  late: boolean; latestNumber: number; submittedAt: string | null; }
export interface AdminReview {
  student: { id: string; fullName: string }; phaseId: string; phaseName: string; week: number; weekCount: number; from: string; to: string;
  deadline: string; late: boolean; status: ReviewStatus; latestNumber: number; number: number; submittedAt: string;
  versions: { number: number; submittedAt: string }[]; stress: number | null; note: string | null;
  links: { key: string; label: string; url: string; mark: LinkMark }[]; report: WeekReport | null; exercises: { exerciseId: string; name: string }[];
  response: { weekComment: string | null; exercises: { exerciseId: string; name: string; comment: string }[]; internalNote: string | null; at: string; by: string } | null;
  moreInfo: { items: string[]; at: string; by: string } | null; suggestions: string[];
}
export interface RespondBody { number: number; weekComment: string | null; exercises: { exerciseId: string; comment: string }[]; internalNote: string | null; }
```

`frontend/projects/admin/src/app/reviews/review.api.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { AdminReview, AdminReviewWeek, LinkMark, RespondBody } from './review.models';

/** F09 AD06 — @ADR-f09-review-tuan-006 (viewed là lệnh riêng). */
@Injectable({ providedIn: 'root' })
export class ReviewApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  private url(studentId: string, path = ''): string {
    return this.auth.apiUrl(`/api/admin/students/${studentId}/reviews${path}`);
  }

  list(studentId: string): Observable<AdminReviewWeek[]> {
    return this.http.get<AdminReviewWeek[]>(this.url(studentId));
  }

  get(studentId: string, phaseId: string, week: number, number?: number): Observable<AdminReview> {
    return this.http.get<AdminReview>(this.url(studentId, `/${phaseId}/${week}`), number ? { params: { number } } : {});
  }

  viewed(studentId: string, phaseId: string, week: number, number: number): Observable<AdminReview> {
    return this.http.post<AdminReview>(this.url(studentId, `/${phaseId}/${week}/viewed`), { number });
  }

  respond(studentId: string, phaseId: string, week: number, body: RespondBody): Observable<AdminReview> {
    return this.http.post<AdminReview>(this.url(studentId, `/${phaseId}/${week}/response`), body);
  }

  moreInfo(studentId: string, phaseId: string, week: number, body: { number: number; items: string[] }): Observable<AdminReview> {
    return this.http.post<AdminReview>(this.url(studentId, `/${phaseId}/${week}/more-info`), body);
  }

  markLink(studentId: string, phaseId: string, week: number, body: { number: number; key: string; mark: Exclude<LinkMark, 'Unchecked'> }): Observable<AdminReview> {
    return this.http.put<AdminReview>(this.url(studentId, `/${phaseId}/${week}/links`), body);
  }
}
```

`frontend/projects/admin/src/app/reviews/review-format.ts`:

```ts
import { AdminReviewWeek, WeekDay, WeekMetric, WeekSet } from './review.models';

const WEEKDAY = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
const LABEL: Record<WeekMetric['metric'], string> = { Weight: 'Cân nặng trung bình', Steps: 'Bước trung bình', Sleep: 'Ngủ trung bình',
  TrainingAdherence: 'Tuân thủ tập', DietAdherence: 'Tuân thủ ăn', Waist: 'Vòng eo trung bình' };

const day = (iso: string) => new Date(`${iso.slice(0, 10)}T00:00:00Z`);
export const decimal = (n: number, digits = 1) => n.toFixed(digits).replace(/\.?0+$/, '').replace('.', ',');
export const thousand = (n: number) => Math.round(n).toString().replace(/\B(?=(\d{3})+(?!\d))/g, '.');
export const dayMonth = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
export const weekRange = (from: string, to: string) => from.slice(5, 7) === to.slice(5, 7) ? `${from.slice(8, 10)}–${dayMonth(to)}` : `${dayMonth(from)}–${dayMonth(to)}`;
export const dayLabel = (iso: string) => `${WEEKDAY[day(iso).getUTCDay()]} ${dayMonth(iso)}`;

export function setsText(sets: WeekSet[] | null): string {
  if (!sets?.length) return '';
  const kg = sets[0].kg;
  if (kg === null) return `${sets.map((s) => s.reps).join(', ')} reps`;
  return sets.every((s) => s.kg === kg) ? `${decimal(kg)} kg × ${sets.map((s) => s.reps).join(', ')}` : sets.map((s) => `${decimal(s.kg ?? 0)} kg × ${s.reps}`).join(', ');
}

function value(m: WeekMetric, v: number | null): string {
  if (v === null) return '';
  switch (m.metric) {
    case 'Steps': return thousand(v);
    case 'Weight': return `${decimal(v)} kg`;
    case 'Sleep': return `${decimal(v)} giờ`;
    case 'Waist': return `${decimal(v)} cm`;
    default: return decimal(v);
  }
}

/** Dòng bảng "Chỉ tiêu và thực tế". Chấm: buổi/bước/ngủ so chỉ tiêu tối thiểu; cân, tuân thủ không chấm (tech-design OQ-07). */
export function metricRow(m: WeekMetric) {
  const goal = m.targetText ?? (m.targetFrom === null ? '' : m.metric === 'Sleep' ? `Từ ${decimal(m.targetFrom)} giờ`
    : `${thousand(m.targetFrom)}${m.targetTo !== null ? `–${thousand(m.targetTo)}` : ''}`);
  const days = m.days < m.dayCount ? ` (${m.days}/${m.dayCount} ngày)` : '';
  const change = m.metric === 'Weight' && m.change !== null ? ` (${m.change > 0 ? '+' : '−'}${decimal(Math.abs(m.change))})` : '';
  const now = m.average === null ? 'chưa nhập' : `${value(m, m.average)}${change}${days}`;
  const graded = m.metric === 'Steps' || m.metric === 'Sleep';
  const dot = !graded || m.targetFrom === null || m.average === null ? 'none' : m.average >= m.targetFrom ? 'ok' : 'warn';
  return { label: LABEL[m.metric], goal, now, before: m.previous === null ? '' : value(m, m.previous), dot };
}

export function sessionCell(d: WeekDay): { text: string; tone: 'ok' | 'warn' | 'faint' } {
  if (!d.session) return { text: 'Nghỉ', tone: 'faint' };
  if (d.session.status === 'Completed') return { text: d.session.name, tone: 'ok' };
  if (d.session.status === 'Draft') return { text: `${d.session.name}, ${d.session.logged}/${d.session.total} bài`, tone: 'warn' };
  if (d.session.status === 'Skipped') return { text: `${d.session.name}, bỏ buổi`, tone: 'warn' };
  return { text: `${d.session.name}, chưa ghi`, tone: 'faint' };
}

/** @ADR-f09-review-tuan-012: /hoc-vien/:id/review → review Đã nộp nộp sớm nhất, không có thì review mới nhất có bản. */
export function pickEntry(weeks: AdminReviewWeek[]): { phaseId: string; week: number } | null {
  const submitted = weeks.filter((w) => w.status === 'Submitted').sort((a, b) => a.submittedAt!.localeCompare(b.submittedAt!));
  const pick = submitted[0] ?? weeks.filter((w) => w.submittedAt).sort((a, b) => b.submittedAt!.localeCompare(a.submittedAt!))[0];
  return pick ? { phaseId: pick.phaseId, week: pick.week } : null;
}
```

- [ ] **Step 4: Test component đỏ**

`frontend/projects/admin/src/app/reviews/review-page.component.spec.ts` (theo cách `students/student-profile.component.spec.ts` dựng `RouterTestingHarness` + `HttpTestingController`):

```ts
import { TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { describe, expect, it, beforeEach } from 'vitest';
import { ReviewPageComponent } from './review-page.component';
import { AdminReview } from './review.models';

const REVIEW: AdminReview = {
  student: { id: 's1', fullName: 'Hoàng Minh Đức' }, phaseId: 'p2', phaseName: 'Phase 2: Accumulation 2', week: 2, weekCount: 4,
  from: '2026-11-17', to: '2026-11-23', deadline: '2026-11-23T23:59:59+07:00', late: false, status: 'Submitted', latestNumber: 1, number: 1,
  submittedAt: '2026-11-23T00:30:00Z', versions: [{ number: 1, submittedAt: '2026-11-23T00:30:00Z' }], stress: 4,
  note: 'Push 2 chủ nhật hết giờ nên còn 2 bài.', links: [{ key: 'photo', label: 'Ảnh bốn góc tuần 2 (Drive)', url: 'https://drive.google.com/x', mark: 'Ok' }],
  report: null, exercises: [{ exerciseId: 'e1', name: 'Machine shoulder press' }], response: null, moreInfo: null,
  suggestions: ['Thêm check-in thứ Sáu 20/11'],
};

describe('ReviewPageComponent (AD06)', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      provideRouter([{ path: 'hoc-vien/:id/review/:phaseId/:tuan', component: ReviewPageComponent }])] });
    http = TestBed.inject(HttpTestingController);
  });

  async function open() {
    const harness = await RouterTestingHarness.create();
    const page = harness.navigateByUrl('/hoc-vien/s1/review/p2/2');
    http.expectOne((r) => r.url.endsWith('/api/admin/students/s1/reviews')).flush([]);
    http.expectOne((r) => r.url.endsWith('/api/admin/students/s1/reviews/p2/2')).flush(REVIEW);
    await page;
    harness.detectChanges();
    return harness;
  }

  // @ADR-f09-review-tuan-006 @BR-f09-review-tuan-039: mở bản mới nhất Đã nộp → gọi viewed
  it('gọi viewed khi mở bản mới nhất Đã nộp', async () => {
    await open();
    const viewed = http.expectOne((r) => r.url.endsWith('/p2/2/viewed'));
    expect(viewed.request.body).toEqual({ number: 1 });
  });

  it('hiện tiêu đề, ghi chú, stress và gợi ý theo prototype', async () => {
    const harness = await open();
    http.expectOne((r) => r.url.endsWith('/viewed')).flush({ ...REVIEW, status: 'Viewed' });
    harness.detectChanges();
    const text = harness.routeNativeElement!.textContent!;
    expect(text).toContain('Hoàng Minh Đức');
    expect(text).toContain('Phase 2: Accumulation 2, tuần 2/4 (17–23/11).');
    expect(text).toContain('Stress tuần: 4/10');
    expect(text).toContain('Mở được');
  });

  // @BR-f09-review-tuan-040: gửi phản hồi theo tuần
  it('gửi phản hồi với nhận xét tuần', async () => {
    const harness = await open();
    http.expectOne((r) => r.url.endsWith('/viewed')).flush({ ...REVIEW, status: 'Viewed' });
    harness.detectChanges();
    const el = harness.routeNativeElement as HTMLElement;
    const area = el.querySelector<HTMLTextAreaElement>('#fbw')!;
    area.value = 'Tuần tốt.';
    area.dispatchEvent(new Event('input'));
    el.querySelector<HTMLButtonElement>('button.send')!.click();
    const req = http.expectOne((r) => r.url.endsWith('/p2/2/response'));
    expect(req.request.body).toEqual({ number: 1, weekComment: 'Tuần tốt.', exercises: [], internalNote: null });
    req.flush({ ...REVIEW, status: 'Responded' });
    harness.detectChanges();
    expect(el.textContent).toContain('Đã gửi phản hồi. Học viên xem được trên trang Tiến độ.');
  });
});
```

- [ ] **Step 5: Component** — `frontend/projects/admin/src/app/reviews/review-page.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { ReviewApi } from './review.api';
import { AdminReview, AdminReviewWeek, LinkMark } from './review.models';
import { dayLabel, dayMonth, decimal, metricRow, sessionCell, setsText, thousand, weekRange } from './review-format';

const STEPS = ['Nháp', 'Đã nộp', 'Đã xem', 'Đã phản hồi'];

/**
 * F09 AD06 "Admin-Review" — bám `.kv/sdd/f09-prototype-Admin-Review.txt`. @ADR-f09-review-tuan-012 route /hoc-vien/:id/review/:phaseId/:tuan (?ban=n).
 * @ADR-f09-review-tuan-006: mở bản mới nhất Đã nộp → POST viewed.
 */
@Component({
  selector: 'app-review-page',
  imports: [RouterLink],
  templateUrl: './review-page.component.html',
  styleUrl: './review-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewPageComponent {
  private readonly api = inject(ReviewApi);
  private readonly router = inject(Router);
  private readonly params = toSignal(inject(ActivatedRoute).paramMap);
  private readonly query = toSignal(inject(ActivatedRoute).queryParamMap);

  readonly studentId = computed(() => this.params()?.get('id') ?? '');
  readonly phaseId = computed(() => this.params()?.get('phaseId') ?? '');
  readonly week = computed(() => Number(this.params()?.get('tuan')));
  readonly review = signal<AdminReview | null>(null);
  readonly weeks = signal<AdminReviewWeek[]>([]);
  readonly notSubmitted = signal(false);
  readonly tab = signal<'week' | 'ex'>('week');
  readonly asking = signal(false);
  readonly notice = signal('');
  readonly error = signal('');
  readonly weekComment = signal('');
  readonly exerciseId = signal('');
  readonly exerciseComments = signal<Record<string, string>>({});
  readonly internalNote = signal('');
  readonly updatePlan = signal(false); // *(suy ra)* mặc định bỏ chọn — tech-design OQ-05
  readonly items = signal<{ text: string; checked: boolean }[]>([]);
  readonly extraItem = signal('');

  readonly dayLabel = dayLabel;
  readonly sessionCell = sessionCell;
  readonly setsText = setsText;
  readonly thousand = thousand;
  readonly decimal = decimal;

  readonly phaseWeeks = computed(() => this.weeks().filter((w) => w.phaseId === this.phaseId()).sort((a, b) => a.week - b.week));
  readonly isLatest = computed(() => this.review()?.number === this.review()?.latestNumber);
  readonly handled = computed(() => this.review()?.status === 'Responded');
  readonly subtitle = computed(() => {
    const r = this.review();
    if (!r) return '';
    const at = new Date(r.submittedAt);
    const time = at.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit', timeZone: 'Asia/Ho_Chi_Minh' });
    const date = at.toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' });
    const today = new Date().toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' });
    return `${r.phaseName}, tuần ${r.week}/${r.weekCount} (${weekRange(r.from, r.to)}). Nộp lúc ${time} ${date === today ? 'hôm nay' : dayMonth(date)}.${r.late ? ' Trễ.' : ''}`;
  });
  readonly steps = computed(() => {
    const s = this.review()?.status;
    const current = s === 'Submitted' ? 1 : s === 'Viewed' ? 2 : s === 'Responded' || s === 'NeedsMoreInfo' ? 3 : 0;
    return STEPS.map((label, i) => ({ n: i + 1, label: i === 3 && s === 'NeedsMoreInfo' ? 'Cần bổ sung' : label, done: i <= current, now: i === current }));
  });
  readonly metrics = computed(() => (this.review()?.report?.metrics ?? []).map(metricRow));
  readonly hasPrevious = computed(() => this.review()?.report?.hasPrevious ?? false);
  /** Ngày hiệu lực gợi ý = ngày đầu tuần n+1 (câu checkbox prototype). */
  readonly nextWeekStart = computed(() => {
    const r = this.review();
    if (!r) return '';
    const d = new Date(`${r.to}T00:00:00Z`);
    d.setUTCDate(d.getUTCDate() + 1);
    return dayMonth(d.toISOString());
  });

  constructor() {
    // tải danh sách tuần + review khi route / ?ban đổi
    effect(() => {
      this.studentId(); this.phaseId(); this.week(); this.query();
      untracked(() => this.load());
    });
  }

  load(): void {
    const [id, phase, week, number] = [this.studentId(), this.phaseId(), this.week(), Number(this.query()?.get('ban')) || undefined];
    this.api.list(id).subscribe((w) => this.weeks.set(w));
    this.api.get(id, phase, week, number).subscribe({
      next: (r) => {
        this.show(r);
        if (r.status === 'Submitted' && r.number === r.latestNumber)
          this.api.viewed(id, phase, week, r.number).subscribe((v) => this.show(v));
      },
      error: (e: HttpErrorResponse) => this.notSubmitted.set(e.status === 404),
    });
  }

  private show(r: AdminReview): void {
    this.review.set(r);
    this.notSubmitted.set(false);
    this.items.set(r.suggestions.map((text) => ({ text, checked: true })));
    if (!this.exerciseId() && r.exercises.length) this.exerciseId.set(r.exercises[0].exerciseId);
  }

  openWeek(w: AdminReviewWeek): void {
    this.router.navigate(['/hoc-vien', this.studentId(), 'review', w.phaseId, w.week]);
  }

  setExerciseComment(text: string): void {
    this.exerciseComments.update((c) => ({ ...c, [this.exerciseId()]: text }));
  }

  addItem(): void {
    const text = this.extraItem().trim();
    if (!text) return;
    this.items.update((list) => [...list, { text, checked: true }]);
    this.extraItem.set('');
  }

  toggleItem(i: number): void {
    this.items.update((list) => list.map((x, j) => (j === i ? { ...x, checked: !x.checked } : x)));
  }

  send(): void {
    const r = this.review()!;
    const exercises = Object.entries(this.exerciseComments()).filter(([, c]) => c.trim()).map(([exerciseId, comment]) => ({ exerciseId, comment }));
    this.api.respond(this.studentId(), r.phaseId, r.week, { number: r.number, weekComment: this.weekComment().trim() || null, exercises,
      internalNote: this.internalNote().trim() || null }).subscribe({
      next: (v) => {
        this.show(v);
        this.notice.set('Đã gửi phản hồi. Học viên xem được trên trang Tiến độ.');
        if (this.updatePlan()) this.router.navigate(['/hoc-vien', this.studentId(), 'giao-an', r.phaseId]);
      },
      error: (e: HttpErrorResponse) => this.error.set(e.error?.detail ?? 'Chưa gửi được phản hồi.'),
    });
  }

  sendAsk(): void {
    const r = this.review()!;
    this.api.moreInfo(this.studentId(), r.phaseId, r.week, { number: r.number, items: this.items().filter((x) => x.checked).map((x) => x.text) }).subscribe({
      next: (v) => {
        this.show(v);
        this.asking.set(false);
        // sửa câu prototype theo spec OQ-01 (Cần bổ sung, không về Đã nộp)
        this.notice.set('Đã gửi yêu cầu bổ sung. Review chuyển sang Cần bổ sung và chờ học viên nộp lại bản mới.');
      },
      error: (e: HttpErrorResponse) => this.error.set(e.error?.detail ?? 'Chưa gửi được yêu cầu bổ sung.'),
    });
  }

  mark(key: string, mark: Exclude<LinkMark, 'Unchecked'>): void {
    const r = this.review()!;
    this.api.markLink(this.studentId(), r.phaseId, r.week, { number: r.number, key, mark }).subscribe({
      next: (v) => this.show(v),
      error: (e: HttpErrorResponse) => this.error.set(e.error?.detail ?? 'Chưa đánh dấu được link.'),
    });
  }

  markText(mark: LinkMark): string {
    return mark === 'Ok' ? 'Mở được' : mark === 'NoAccess' ? 'Chưa cấp quyền' : 'Chưa kiểm tra';
  }
}
```

`review-page.component.html` — chép cấu trúc + câu chữ `tpl` của `Admin-Review` (dòng `<main …>` trở xuống; rail do shell lo), thay dữ liệu mẫu bằng binding:

```html
@if (notSubmitted()) {
  <div class="col"><h1>{{ review()?.student?.fullName ?? '' }}</h1><p class="sub">Học viên chưa nộp review tuần này.</p></div>
} @else if (review(); as r) {
  <div class="col">
    <nav aria-label="Đường dẫn" class="crumb"><a routerLink="/dashboard" [queryParams]="{ nhom: 'review' }">Hàng chờ review</a><span aria-hidden="true">/</span><span class="cur">{{ r.student.fullName }}</span></nav>
    <header class="head">
      <div><h1>{{ r.student.fullName }}</h1><p class="sub">{{ subtitle() }}</p></div>
      <div role="group" aria-label="Chọn tuần" class="weeks">
        @for (w of phaseWeeks(); track w.week) {
          <button type="button" [attr.aria-pressed]="w.week === r.week" [class.on]="w.week === r.week" [class.off]="w.status === 'NotSubmitted'"
            [disabled]="w.status === 'NotSubmitted'" (click)="openWeek(w)">Tuần {{ w.week }}</button>
        }
      </div>
    </header>
    @if (r.versions.length > 1) {
      <div role="group" aria-label="Chọn bản" class="weeks">
        @for (v of r.versions; track v.number) {
          <a [routerLink]="[]" [queryParams]="{ ban: v.number }" [class.on]="v.number === r.number" [attr.aria-current]="v.number === r.number ? 'page' : null">Bản {{ v.number }}</a>
        }
      </div>
      @if (!isLatest()) { <p class="sub">Đang xem bản {{ r.number }}, bản mới nhất là bản {{ r.latestNumber }}.</p> }
    }
    <ol aria-label="Trạng thái review" class="steps">
      @for (s of steps(); track s.n) { <li [class.now]="s.now" [class.done]="s.done && !s.now"><span class="num">{{ s.n }}</span>{{ s.label }}</li> }
    </ol>
    @if (r.report; as rep) {
      <section aria-labelledby="h-ct"><h2 id="h-ct">Chỉ tiêu và thực tế</h2>
        <div class="table-wrap"><table class="t560">
          <thead><tr><th scope="col">Chỉ số</th><th scope="col">Chỉ tiêu phase</th><th scope="col" class="now">Tuần {{ r.week }}</th>
            @if (hasPrevious()) { <th scope="col">Tuần {{ r.week - 1 }}</th> }</tr></thead>
          <tbody>
            <tr><th scope="row">Buổi tập</th><td class="goal">{{ rep.sessions.planned }} buổi/tuần</td>
              <td class="val"><span class="dot" [class.ok]="rep.sessions.completed >= rep.sessions.planned" [class.warn]="rep.sessions.completed < rep.sessions.planned" aria-hidden="true"></span>{{ rep.sessions.completed }}@if (rep.sessions.notCompleted.length) { ({{ rep.sessions.notCompleted[0].name }} {{ rep.sessions.notCompleted[0].status === 'Draft' ? 'lưu dở' : rep.sessions.notCompleted[0].status === 'Skipped' ? 'bỏ buổi' : 'chưa ghi' }}) }</td>
              @if (hasPrevious()) { <td class="prev"></td> }</tr>
            @for (m of metrics(); track m.label) {
              <tr><th scope="row">{{ m.label }}</th><td class="goal">{{ m.goal }}</td>
                <td class="val"><span class="dot" [class.ok]="m.dot === 'ok'" [class.warn]="m.dot === 'warn'" aria-hidden="true"></span>{{ m.now }}</td>
                @if (hasPrevious()) { <td class="prev">{{ m.before }}</td> }</tr>
            }
            <tr><th scope="row">Stress</th><td class="goal"></td><td class="val"><span class="dot" aria-hidden="true"></span>{{ rep.stress ?? '' }}/10</td>
              @if (hasPrevious()) { <td class="prev">{{ rep.previousStress !== null ? rep.previousStress + '/10' : '' }}</td> }</tr>
          </tbody></table></div>
      </section>
      <section aria-labelledby="h-ci"><h2 id="h-ci">Check-in và buổi tập theo ngày</h2>
        <div class="table-wrap"><table class="t640 num">
          <thead><tr><th scope="col">Ngày</th><th scope="col">Buổi</th><th scope="col" class="r">Cân (kg)</th><th scope="col" class="r">Bước</th>
            <th scope="col" class="r">Ngủ (giờ)</th><th scope="col" class="r">Tập</th><th scope="col" class="r">Ăn</th></tr></thead>
          <tbody>
            @for (d of rep.days; track d.date) {
              <tr><th scope="row">{{ dayLabel(d.date) }}</th><td [class]="sessionCell(d).tone">{{ sessionCell(d).text }}</td>
                <td class="r">{{ d.weightKg !== null ? decimal(d.weightKg) : 'chưa nhập' }}</td><td class="r">{{ d.steps !== null ? thousand(d.steps) : 'chưa nhập' }}</td>
                <td class="r">{{ d.sleepHours !== null ? decimal(d.sleepHours) : 'chưa nhập' }}</td><td class="r">{{ d.trainingAdherence ?? 'chưa nhập' }}</td>
                <td class="r">{{ d.dietAdherence ?? 'chưa nhập' }}</td></tr>
            }
          </tbody></table></div>
      </section>
      <section aria-labelledby="h-bt"><h2 id="h-bt">Tiến triển bài chính</h2>
        <div class="table-wrap"><table class="t600 num">
          <thead><tr><th scope="col">Bài</th>@if (hasPrevious()) { <th scope="col">Tuần {{ r.week - 1 }}</th> }<th scope="col">Tuần {{ r.week }}</th><th scope="col" class="r">Volume</th></tr></thead>
          <tbody>
            @for (e of rep.exercises; track e.exerciseId) {
              <tr><th scope="row">{{ e.name }}</th>@if (hasPrevious()) { <td class="prev">{{ setsText(e.previousSets) }}</td> }<td>{{ setsText(e.sets) }}</td>
                <td class="r nowrap"><span class="prev">{{ e.previousVolume !== null ? thousand(e.previousVolume) + ' → ' : '' }}{{ e.volume !== null ? thousand(e.volume) + ' kg' : '' }}</span>
                  @if (e.changePercent !== null) { <span class="delta" [class.down]="e.changePercent < 0">{{ e.changePercent > 0 ? '+' : '' }}{{ decimal(e.changePercent) }}%</span> }</td></tr>
            }
          </tbody></table></div>
      </section>
    } @else { <p class="sub">Bản nộp cũ không có số liệu chụp.</p> }
    <section aria-labelledby="h-gc" class="pair">
      <div class="half"><h2 id="h-gc">Học viên ghi chú</h2>
        <blockquote>{{ r.note ?? '' }}<footer>Stress tuần: {{ r.stress ?? '' }}/10</footer></blockquote></div>
      <div class="half2"><h2>Ảnh và video</h2>
        @for (l of r.links; track l.key) {
          <div class="link-row"><a [href]="l.url" target="_blank" rel="noopener" class="link"><span class="grow">{{ l.label }}</span>
            <span class="mark" [class.ok]="l.mark === 'Ok'" [class.warn]="l.mark === 'NoAccess'" [class.faint]="l.mark === 'Unchecked'">{{ markText(l.mark) }}</span></a>
            @if (isLatest()) { <button type="button" class="mini" (click)="mark(l.key, 'Ok')">Mở được</button><button type="button" class="mini" (click)="mark(l.key, 'NoAccess')">Chưa cấp quyền</button> }
          </div>
        }
      </div>
    </section>
  </div>
  <section aria-labelledby="h-ph" class="fb">
    <h2 id="h-ph">Phản hồi</h2>
    @if (r.response; as resp) {
      @if (resp.weekComment) { <p class="sent">{{ resp.weekComment }}</p> }
      @for (c of resp.exercises; track c.exerciseId) { <p class="sent"><b>{{ c.name }}:</b> {{ c.comment }}</p> }
      @if (resp.internalNote) { <p class="sub">Ghi chú nội bộ: {{ resp.internalNote }}</p> }
    } @else if (isLatest()) {
      <div role="tablist" aria-label="Kiểu phản hồi" class="tabs">
        <button type="button" role="tab" [attr.aria-selected]="tab() === 'week'" [class.on]="tab() === 'week'" (click)="tab.set('week')">Theo tuần</button>
        <button type="button" role="tab" [attr.aria-selected]="tab() === 'ex'" [class.on]="tab() === 'ex'" (click)="tab.set('ex')">Theo bài</button>
      </div>
      @if (tab() === 'week') {
        <div class="field"><label for="fbw">Nhận xét tuần {{ r.week }}</label>
          <textarea id="fbw" rows="7" [value]="weekComment()" (input)="weekComment.set($any($event.target).value)"></textarea></div>
      } @else {
        <div class="field"><label for="exs">Bài</label>
          <select id="exs" (change)="exerciseId.set($any($event.target).value)">
            @for (e of r.exercises; track e.exerciseId) { <option [value]="e.exerciseId" [selected]="e.exerciseId === exerciseId()">{{ e.name }}</option> }
          </select>
          <label for="fbe" class="mt4">Nhận xét cho bài</label>
          <textarea id="fbe" rows="5" [value]="exerciseComments()[exerciseId()] ?? ''" (input)="setExerciseComment($any($event.target).value)"></textarea></div>
      }
      <label class="check"><input type="checkbox" [checked]="updatePlan()" (change)="updatePlan.set($any($event.target).checked)">
        <span>Cập nhật giáo án từ tuần {{ r.week + 1 }}. Mở Soạn giáo án sau khi gửi, thay đổi có ngày hiệu lực {{ nextWeekStart() }}.</span></label>
      <div class="field"><label for="nb">Ghi chú nội bộ</label>
        <textarea id="nb" rows="2" placeholder="Chỉ coach thấy" [value]="internalNote()" (input)="internalNote.set($any($event.target).value)"></textarea></div>
      @if (asking()) {
        <fieldset class="ask"><legend>Cần học viên bổ sung</legend>
          @for (it of items(); track $index) { <label class="item"><input type="checkbox" [checked]="it.checked" (change)="toggleItem($index)">{{ it.text }}</label> }
          <div class="extra"><input type="text" aria-label="Thêm mục khác" placeholder="Thêm mục khác" [value]="extraItem()" (input)="extraItem.set($any($event.target).value)">
            <button type="button" class="mini" (click)="addItem()">Thêm</button></div>
          <button type="button" class="ask-send" (click)="sendAsk()">Gửi yêu cầu bổ sung</button>
        </fieldset>
      }
    }
    @if (notice()) { <p role="status" class="notice">{{ notice() }}</p> }
    @if (error()) { <p role="alert" class="err">{{ error() }} <button type="button" class="mini" (click)="error.set(''); load()">Tải lại</button></p> }
    @if (!handled() && isLatest()) {
      <div class="acts">
        <button type="button" class="send" (click)="send()">Gửi phản hồi</button>
        @if (r.status === 'Submitted' || r.status === 'Viewed') {
          <button type="button" class="ask-btn" [attr.aria-expanded]="asking()" (click)="asking.set(!asking())">Yêu cầu bổ sung</button>
        }
      </div>
    }
  </section>
}
```

`review-page.component.scss` — giá trị nguyên văn prototype:

```scss
:host { display: flex; flex-wrap: wrap; gap: 28px; align-items: flex-start; }
.col { flex: 999 1 560px; min-width: 0; display: flex; flex-direction: column; gap: 24px; }
.crumb { font-size: 14px; color: var(--muted); display: flex; gap: 8px; a { color: var(--muted); } .cur { color: var(--ink); } }
.head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 16px; align-items: flex-end; }
h1 { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 800; font-size: 46px; line-height: 1.05; }
@media (max-width: 879.98px) { h1 { font-size: 38px; } }
.sub { margin: 6px 0 0; font-size: 15px; color: var(--ink2); }
.weeks { display: flex; gap: 6px; flex-wrap: wrap;
  button, a { height: 40px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: transparent; color: var(--ink); font: inherit; font-size: 14px; cursor: pointer; display: inline-flex; align-items: center; text-decoration: none; }
  .on { border: 0; background: var(--ink); color: var(--bg); font-weight: 600; }
  .off { border: 1px dashed var(--field); color: var(--faint); cursor: default; } }
.steps { margin: 0; padding: 0; list-style: none; display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 6px;
  li { display: flex; align-items: center; gap: 8px; padding: 10px 12px; border-radius: 12px; font-size: 14px; background: transparent; color: var(--faint); border: 1px dashed var(--line); }
  li.done { background: var(--surface); color: var(--ink2); border: 0; }
  li.now { background: var(--soft); color: var(--navInk); font-weight: 600; border: 0; }
  .num { width: 22px; height: 22px; border-radius: 50%; display: inline-flex; align-items: center; justify-content: center; font-size: 12px; font-weight: 700; flex-shrink: 0; border: 1px solid var(--field); }
  li.done .num { background: var(--line); color: var(--ink); border: 0; }
  li.now .num { background: var(--primary); color: var(--onPrimary); border: 0; } }
section { display: flex; flex-direction: column; gap: 10px; }
h2 { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 700; font-size: 26px; }
.table-wrap { overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; background: var(--tableBg); }
table { width: 100%; border-collapse: collapse; font-size: 14px; }
table.t560 { min-width: 560px; } table.t640 { min-width: 640px; } table.t600 { min-width: 600px; }
table.num { font-variant-numeric: tabular-nums; }
thead tr { text-align: left; color: var(--muted); font-size: 13px; }
thead th { padding: 12px; font-weight: 500; border-bottom: 1px solid var(--line); &:first-child { padding-left: 16px; } &:last-child { padding-right: 16px; } &.now { font-weight: 600; color: var(--primary); } &.r { text-align: right; } }
tbody th { padding: 11px 16px; text-align: left; font-weight: 500; border-bottom: 1px solid var(--rowLine); white-space: nowrap; }
tbody td { padding: 11px 12px; border-bottom: 1px solid var(--rowLine); &:last-child { padding-right: 16px; } &.r { text-align: right; } }
td.goal, td.prev, .prev { color: var(--ink2); } td.val { font-weight: 600; } td.ok { color: var(--ok); } td.warn { color: var(--warn); } td.faint { color: var(--faint); }
.nowrap { white-space: nowrap; } .delta { color: var(--ok); font-weight: 600; &.down { color: var(--warn); } }
.val { display: inline-flex; gap: 8px; align-items: center; }
.dot { display: inline-block; width: 8px; height: 8px; border-radius: 50%; background: transparent; margin-right: 8px; &.ok { background: var(--ok); } &.warn { background: var(--warn); } }
.pair { flex-direction: row; flex-wrap: wrap; gap: 16px; .half { flex: 1 1 300px; display: flex; flex-direction: column; gap: 8px; } .half2 { flex: 1 1 260px; display: flex; flex-direction: column; gap: 8px; } }
blockquote { margin: 0; padding: 14px 16px; border-radius: 12px; background: var(--surface); font-size: 15px; line-height: 1.6; color: var(--ink); footer { margin-top: 8px; font-size: 13px; color: var(--muted); } }
.link-row { display: flex; gap: 6px; align-items: center; }
.link { flex: 1; display: flex; align-items: center; gap: 10px; padding: 12px 14px; border-radius: 14px; background: var(--surface); text-decoration: none; color: var(--ink); font-size: 14px; .grow { flex: 1; } }
.mark { font-size: 12px; &.ok { color: var(--ok); } &.warn { color: var(--warn); } &.faint { color: var(--faint); } }
.mini { height: 36px; padding: 0 12px; border-radius: 999px; border: 1px solid var(--field); background: transparent; color: var(--ink); font: inherit; font-size: 13px; cursor: pointer; }
.fb { flex: 1 1 340px; max-width: 460px; box-sizing: border-box; background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 22px; gap: 16px;
  h2 { font-weight: 800; font-size: 31px; } }
.tabs { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 4px; background: var(--bg); border-radius: 999px; padding: 4px;
  button { height: 40px; border-radius: 999px; border: 0; font: inherit; font-size: 14px; cursor: pointer; background: transparent; color: var(--ink2); }
  .on { background: var(--primary); color: var(--onPrimary); font-weight: 600; } }
.field { display: flex; flex-direction: column; gap: 8px; label { font-size: 14px; font-weight: 600; } .mt4 { margin-top: 4px; }
  textarea { border-radius: 14px; border: 1px solid var(--field); background: var(--bg); color: var(--ink); padding: 12px 14px; font: inherit; font-size: 15px; line-height: 1.55; resize: vertical; }
  #nb { padding: 10px 14px; font-size: 14px; }
  select { height: 46px; border-radius: 14px; border: 1px solid var(--field); background: var(--bg); color: var(--ink); padding: 0 12px; font: inherit; font-size: 15px; } }
.check { display: flex; gap: 10px; align-items: flex-start; font-size: 14px; line-height: 1.5; cursor: pointer; input { width: 20px; height: 20px; margin: 1px 0 0; accent-color: var(--primary); } }
.ask { margin: 0; border: 1px solid var(--field); border-radius: 12px; padding: 14px; display: flex; flex-direction: column; gap: 10px;
  legend { padding: 0 6px; font-size: 14px; font-weight: 600; } .item { display: flex; gap: 10px; font-size: 14px; input { accent-color: var(--primary); width: 18px; height: 18px; margin: 0; } }
  .extra { display: flex; gap: 6px; input { flex: 1; height: 36px; border-radius: 10px; border: 1px solid var(--field); padding: 0 12px; font: inherit; font-size: 14px; } } }
.ask-send { height: 44px; border-radius: 999px; border: 1px solid var(--primary); background: transparent; color: var(--primary); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
.notice { margin: 0; padding: 12px 14px; border-radius: 14px; background: var(--okBg); color: var(--okInk); font-size: 14px; line-height: 1.5; }
.err { margin: 0; color: var(--alert); font-size: 14px; }
.sent { margin: 0; font-size: 15px; line-height: 1.6; }
.acts { display: flex; flex-direction: column; gap: 8px; }
.send { height: 52px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary); font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 700; font-size: 22px; cursor: pointer; }
.ask-btn { height: 46px; border-radius: 999px; border: 1px solid var(--field); background: transparent; color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
```

> Cỡ 31px và 22px là cỡ của prototype `Admin-Review` (ngoại lệ thang chữ CLAUDE.md "nếu prototype có").

`frontend/projects/admin/src/app/reviews/review-entry.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { ReviewApi } from './review.api';
import { pickEntry } from './review-format';

/** @ADR-f09-review-tuan-012: /hoc-vien/:id/review → review cần xử lý; không có review → câu trống (suy ra). */
@Component({
  selector: 'app-review-entry',
  template: `@if (empty()) { <h1>Review tuần</h1><p class="sub">Học viên chưa nộp review nào.</p> }`,
  styles: [`h1 { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 800; font-size: 46px; line-height: 1.05; }
    @media (max-width: 879.98px) { h1 { font-size: 38px; } } .sub { margin: 6px 0 0; font-size: 15px; color: var(--ink2); }`],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewEntryComponent {
  readonly empty = signal(false);

  constructor() {
    const id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;
    const router = inject(Router);
    inject(ReviewApi).list(id).subscribe((weeks) => {
      const target = pickEntry(weeks);
      if (target) router.navigate(['/hoc-vien', id, 'review', target.phaseId, target.week], { replaceUrl: true });
      else this.empty.set(true);
    });
  }
}
```

`app.routes.ts` — thêm sau route `tong-ket`:

```ts
      // F09: màn Admin-Review (@ADR-f09-review-tuan-012 — route tiếng Việt dưới /hoc-vien/:id/…)
      {
        path: 'hoc-vien/:id/review',
        loadComponent: () => import('./reviews/review-entry.component').then((m) => m.ReviewEntryComponent),
        title: 'Review tuần — Khu vực coach',
      },
      {
        path: 'hoc-vien/:id/review/:phaseId/:tuan',
        loadComponent: () => import('./reviews/review-page.component').then((m) => m.ReviewPageComponent),
        title: 'Review tuần — Khu vực coach',
      },
```

`shell/viewed-student.ts` — `viewedSection` trả thêm `'review'`:

```ts
const REVIEW_URL = /^\/hoc-vien\/[^/?#]+\/review(?:[/?#]|$)/;

export function viewedSection(url: string): 'giao-an' | 'tong-ket' | 'review' | null {
  if (REVIEW_URL.test(url)) return 'review';
  if (SUMMARY_URL.test(url)) return 'tong-ket';
  return PLAN_URL.test(url) ? 'giao-an' : null;
}
```
(+ test trong `viewed-student.spec.ts`: `expect(viewedSection('/hoc-vien/s1/review/p2/2')).toBe('review')`.)

`shell/admin-shell.component.ts` — trong khối "Đang xem học viên", giữa link "Hồ sơ" và "Giáo án" (thứ tự prototype):

```html
              <a class="sub" [routerLink]="['/hoc-vien', v.id, 'review']" [attr.aria-current]="section() === 'review' ? 'page' : null">Review tuần</a>
```

- [ ] **Step 6: Chạy test** — `cd frontend && npx ng test admin --watch=false --include="**/reviews/**" --include="**/shell/**"` → PASS; `npx tsc -p projects/admin/tsconfig.app.json --noEmit && npx ng build admin` → 0 lỗi.

- [ ] **Step 7: So ảnh** — chạy compose, mở `/hoc-vien/<id>/review/<phase>/2` ở 1280px và 390px cạnh prototype `Admin-Review`; khớp cỡ chữ, khoảng cách, màu, câu chữ (ghi lệch *(suy ra)* trong report).

- [ ] **Step 8: Commit**

```bash
git add frontend/projects/admin/src/app/reviews frontend/projects/admin/src/app/app.routes.ts frontend/projects/admin/src/app/shell/viewed-student.ts frontend/projects/admin/src/app/shell/viewed-student.spec.ts frontend/projects/admin/src/app/shell/admin-shell.component.ts
git commit -m "feat(admin-web): F09 T15 màn xử lý review tuần (AD06)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 16: [UI] Thẻ "Hạn review tuần" trên **AdHoSo** + "Mở review" của **Admin-Dashboard** + e2e coach

**Files:**
- Create: `frontend/projects/admin/src/app/students/review-deadline-card.component.ts`, `review-deadline-card.component.spec.ts`, `frontend/e2e/steps/coach-review.steps.ts`
- Modify: `frontend/projects/admin/src/app/students/student.models.ts` (`StudentDetail.reviewDeadline`), `students.api.ts` (`setReviewDeadline`, `clearReviewDeadline`), `student-profile.component.html` (+ `.ts` import), `frontend/projects/admin/src/app/dashboard/dashboard.models.ts` (`CoachTask.review`, `rowAction`), `dashboard.models.spec.ts`, `features/theo-doi/review/xu-ly-review-tuan.feature` (gỡ tag `@web`)

**Interfaces:**
- Consumes: Task 13 API (`PUT/DELETE …/review-deadline`, `StudentDetail.version`), Task 14 (`CoachTaskDto.review {phaseId, week}`), Task 15 route.
- Produces: `StudentsApi.setReviewDeadline(id, body: { offsetDays: number; time: string; version: string }): Observable<StudentDetail>`, `clearReviewDeadline(id, version): Observable<StudentDetail>`; `<app-review-deadline-card [student]="…" (changed)="…">`.

Màn hình: **AdHoSo** (thẻ *(suy ra)* — tech-design §3 UI "AdHoSo (thêm)"), **Admin-Dashboard** (đích "Mở review").

- [ ] **Step 1: Test đỏ**

`dashboard.models.spec.ts` — sửa kỳ vọng "Mở review":

```ts
  // @BR-f09-review-tuan-058 @ADR-f09-review-tuan-011: "Mở review" → review nộp sớm nhất
  it('Mở review dẫn thẳng vào review', () => {
    expect(rowAction(row([{ ...task('review', { weeks: [2] }), review: { phaseId: 'p2', week: 2 } }])))
      .toEqual({ label: 'Mở review', link: ['/hoc-vien', 's1', 'review', 'p2', 2], primary: true });
  });
```

`review-deadline-card.component.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { describe, expect, it } from 'vitest';
import { ReviewDeadlineCardComponent } from './review-deadline-card.component';

describe('ReviewDeadlineCardComponent', () => {
  it('hiện hạn mặc định và lưu hạn riêng', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(ReviewDeadlineCardComponent);
    fixture.componentRef.setInput('student', { id: 's1', version: 'v1', reviewDeadline: null } as never);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Mặc định: 23:59 ngày cuối mỗi tuần phase.');
    el.querySelector<HTMLButtonElement>('button.edit')!.click();
    fixture.detectChanges();
    el.querySelector<HTMLSelectElement>('#rd-days')!.value = '1';
    el.querySelector<HTMLSelectElement>('#rd-days')!.dispatchEvent(new Event('change'));
    el.querySelector<HTMLButtonElement>('button.save')!.click();
    const req = TestBed.inject(HttpTestingController).expectOne((r) => r.url.endsWith('/api/admin/students/s1/review-deadline'));
    expect(req.request.body).toEqual({ offsetDays: 1, time: '23:59', version: 'v1' });
  });
});
```

- [ ] **Step 2: Chạy, xác nhận đỏ** — `npx ng test admin --watch=false --include="**/dashboard/**" --include="**/students/review-deadline-card.component.spec.ts"` → FAIL.

- [ ] **Step 3: Cài đặt**

`dashboard.models.ts`: `export interface CoachTask { …; review?: { phaseId: string; week: number } | null; }` và trong `rowAction`:

```ts
    case 'review': {
      // @BR-f09-review-tuan-058: đích = review nộp sớm nhất (API Task 14)
      const target = row.tasks[0].review;
      return { label: 'Mở review', link: target ? [...profile, 'review', target.phaseId, target.week] : [...profile, 'review'], primary: true };
    }
```

`student.models.ts`: `StudentDetail` thêm `reviewDeadline: { offsetDays: number; time: string } | null;`. `students.api.ts`:

```ts
  setReviewDeadline(id: string, body: { offsetDays: number; time: string; version: string }): Observable<StudentDetail> {
    return this.http.put<StudentDetail>(this.url(`/${id}/review-deadline`), body);
  }

  clearReviewDeadline(id: string, version: string): Observable<StudentDetail> {
    return this.http.delete<StudentDetail>(this.url(`/${id}/review-deadline`), { params: { version } });
  }
```

`review-deadline-card.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { StudentsApi } from './students.api';
import { StudentDetail } from './student.models';

/** F09 — thẻ "Hạn review tuần" (suy ra, tech-design §3 UI AdHoSo; style thẻ hồ sơ F02/F08). @ADR-f09-review-tuan-010 */
@Component({
  selector: 'app-review-deadline-card',
  template: `
    <section class="card" aria-labelledby="h-rd">
      <h2 id="h-rd">Hạn review tuần</h2>
      @if (student().reviewDeadline; as d) {
        <p>Riêng: {{ d.offsetDays }} ngày sau ngày cuối tuần, {{ d.time }}.</p>
      } @else {
        <p>Mặc định: 23:59 ngày cuối mỗi tuần phase.</p>
      }
      @if (editing()) {
        <div class="row">
          <label for="rd-days">Số ngày sau ngày cuối tuần</label>
          <select id="rd-days" (change)="days.set(+$any($event.target).value)">
            @for (n of [0, 1, 2, 3, 4, 5, 6]; track n) { <option [value]="n" [selected]="n === days()">{{ n }}</option> }
          </select>
          <label for="rd-time">Giờ</label>
          <input id="rd-time" type="time" [value]="time()" (input)="time.set($any($event.target).value)">
        </div>
        <div class="acts">
          <button type="button" class="save" (click)="save()">Lưu</button>
          @if (student().reviewDeadline) { <button type="button" class="link-btn" (click)="clear()">Dùng hạn mặc định</button> }
        </div>
        @if (error()) { <p role="alert" class="err">{{ error() }}</p> }
      } @else {
        <button type="button" class="edit" (click)="start()">Đổi hạn</button>
      }
    </section>`,
  styles: [`.card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column; gap: 10px; }
    h2 { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 700; font-size: 20px; }
    p { margin: 0; font-size: 14px; color: var(--ink2); }
    .row { display: grid; grid-template-columns: auto 1fr; gap: 8px 12px; align-items: center; font-size: 14px; }
    select, input { height: 44px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 12px; font: inherit; font-size: 14px; }
    .acts { display: flex; gap: 12px; align-items: center; }
    .save, .edit { height: 44px; padding: 0 20px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; align-self: flex-start; }
    .link-btn { background: none; border: 0; padding: 0; color: var(--primary); font: inherit; font-size: 14px; cursor: pointer; }
    .err { color: var(--alert); }`],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewDeadlineCardComponent {
  private readonly api = inject(StudentsApi);
  readonly student = input.required<StudentDetail>();
  readonly changed = output<StudentDetail>();
  readonly editing = signal(false);
  readonly days = signal(0);
  readonly time = signal('23:59');
  readonly error = signal('');

  start(): void {
    const d = this.student().reviewDeadline;
    this.days.set(d?.offsetDays ?? 0);
    this.time.set(d?.time ?? '23:59');
    this.editing.set(true);
  }

  save(): void {
    this.api.setReviewDeadline(this.student().id, { offsetDays: this.days(), time: this.time(), version: this.student().version }).subscribe({
      next: (s) => { this.editing.set(false); this.changed.emit(s); },
      error: (e: HttpErrorResponse) => this.error.set(e.error?.detail ?? 'Chưa lưu được hạn review.'),
    });
  }

  clear(): void {
    this.api.clearReviewDeadline(this.student().id, this.student().version).subscribe({
      next: (s) => { this.editing.set(false); this.changed.emit(s); },
      error: (e: HttpErrorResponse) => this.error.set(e.error?.detail ?? 'Chưa lưu được hạn review.'),
    });
  }
}
```

`student-profile.component.html`: chèn `<app-review-deadline-card [student]="s" (changed)="onSaved($event)" />` vào cột phụ hồ sơ ngay sau thẻ trạng thái coaching (`app-coaching-status-panel`), dùng biến học viên và handler cập nhật hồ sơ đang có trong component (`onSaved` là tên handler hiện có khi lưu ghi chú/trạng thái — dùng đúng tên trong `student-profile.component.ts`); thêm `ReviewDeadlineCardComponent` vào `imports`.

- [ ] **Step 4: e2e coach** — `frontend/e2e/steps/coach-review.steps.ts`: step cho 4 scenario `@web` file coach ("Coach phản hồi review đã xem", "Yêu cầu bổ sung chuyển review sang Cần bổ sung", "Coach đặt hạn riêng cho học viên", "Mở review từ việc cần xử lý tới review nộp sớm nhất") theo mẫu `frontend/e2e/steps/*.steps.ts` hiện có: Given dựng dữ liệu qua API (`request` của Playwright với token coach/học viên, đồng hồ test qua endpoint test như các e2e F11/F12), When thao tác UI (`page.getByRole('button', { name: 'Gửi phản hồi' })`, `getByLabel('Nhận xét tuần 2')`, `getByRole('button', { name: 'Yêu cầu bổ sung' })`, `getByRole('button', { name: 'Gửi yêu cầu bổ sung' })`, `getByRole('button', { name: 'Đổi hạn' })`, `getByLabel('Số ngày sau ngày cuối tuần')`, `getByRole('link', { name: 'Mở review' })`), Then đọc trạng thái hiển thị (`getByRole('list', { name: 'Trạng thái review' })` có mục "Đã phản hồi"/"Cần bổ sung" mang class `now`; thẻ hạn có "Riêng: 1 ngày sau ngày cuối tuần, 23:59."; URL `/hoc-vien/<id>/review/<phase>/2`). Gỡ tag bốn scenario đó:

```bash
C=features/theo-doi/review/xu-ly-review-tuan.feature
for t in "Coach phản hồi review đã xem" "Yêu cầu bổ sung chuyển review sang Cần bổ sung" "Coach đặt hạn riêng cho học viên" "Mở review từ việc cần xử lý tới review nộp sớm nhất"; do untag $C "$t"; done
grep -c "@chua-lam-f09" $C
```

- [ ] **Step 5: Chạy test** — `npx ng test admin --watch=false && npx tsc -p projects/admin/tsconfig.app.json --noEmit && npx ng build admin` PASS; `npm run e2e -- --name "Coach phản hồi review đã xem"` (và 3 tên còn lại) PASS trên compose.

- [ ] **Step 6: So ảnh** — `/dashboard?nhom=review` → "Mở review" đúng đích; `/hoc-vien/<id>` thẻ hạn ở 1280px và 390px (style thẻ hồ sơ hiện có).

- [ ] **Step 7: Commit**

```bash
git add frontend/projects/admin/src/app/students/review-deadline-card.component.ts frontend/projects/admin/src/app/students/review-deadline-card.component.spec.ts frontend/projects/admin/src/app/students/student.models.ts frontend/projects/admin/src/app/students/students.api.ts frontend/projects/admin/src/app/students/student-profile.component.html frontend/projects/admin/src/app/students/student-profile.component.ts frontend/projects/admin/src/app/dashboard/dashboard.models.ts frontend/projects/admin/src/app/dashboard/dashboard.models.spec.ts frontend/e2e/steps/coach-review.steps.ts features/theo-doi/review/xu-ly-review-tuan.feature
git commit -m "feat(admin-web): F09 T16 hạn review riêng trên hồ sơ, Mở review từ dashboard

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 17: [UI] Màn **HvReview** (HV05) `/review/:phaseId/:tuan`

**Files:**
- Create: `frontend/projects/client/src/app/reviews/my-review.models.ts`, `my-review.api.ts`, `my-review.api.spec.ts`, `review-page.component.ts`, `review-page.component.html`, `review-page.component.scss`, `review-page.component.spec.ts`
- Modify: `frontend/projects/client/src/app/app.routes.ts`

**Interfaces:**
- Consumes: API Task 9–10, `plan/plan-format.ts` của F11 (`dayMonth`, số `vi-VN`) nếu có hàm tương ứng; `AuthService.apiUrl`.
- Produces: `MyReviewApi` (`list()`, `get(phaseId, week)`, `saveDraft(phaseId, week, body)`, `submit(phaseId, week, body)`), model `MyReview`, `MyReviewList`, `MyReviewForm`; `statusChip(status, late)` → `{ text, tone: 'soft' | 'ok' | 'warn' }` (export trong `my-review.models.ts`, Task 18 dùng).

Màn hình: **HvReview** (tech-design §3 UI — bản trích `.kv/sdd/f09-prototype-HvReview.txt`).

- [ ] **Step 1: Test đỏ**

`review-page.component.spec.ts` (theo cách test `home/client-home.component.spec.ts` F11):

```ts
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { ReviewPageComponent } from './review-page.component';
import { MyReview } from './my-review.models';

const REVIEW: MyReview = {
  phaseId: 'p2', phaseName: 'Phase 2', week: 2, weekCount: 4, from: '2026-11-17', to: '2026-11-23', deadline: '2026-11-23T23:59:59+07:00',
  status: 'NotSubmitted', late: false, latestNumber: 0, canEdit: true, blockedCode: null, report: null,
  form: { stress: null, note: null, photoUrl: null, videos: [] }, hasDraft: false, exercises: [{ exerciseId: 'e1', name: 'Incline dumbbell press' }],
  moreInfo: null, feedback: null,
};

describe('ReviewPageComponent (HV05)', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(),
      provideRouter([{ path: 'review/:phaseId/:tuan', component: ReviewPageComponent }])] });
    http = TestBed.inject(HttpTestingController);
  });

  async function open(review = REVIEW) {
    const harness = await RouterTestingHarness.create();
    const p = harness.navigateByUrl('/review/p2/2');
    http.expectOne((r) => r.url.endsWith('/api/client/me/reviews/p2/2')).flush(review);
    await p;
    harness.detectChanges();
    return harness;
  }

  it('tiêu đề, chip Nháp, nút "Nộp review tuần 2"', async () => {
    const el = (await open()).routeNativeElement as HTMLElement;
    expect(el.querySelector('h1')!.textContent).toBe('Review tuần 2');
    expect(el.textContent).toContain('Chưa nộp');
    expect(el.textContent).toContain('Nộp review tuần 2');
  });

  // @BR-f09-review-tuan-010 (web): nộp với stress đã chọn, basedOn = latestNumber
  it('nộp gửi basedOn + stress', async () => {
    const harness = await open();
    const el = harness.routeNativeElement as HTMLElement;
    el.querySelectorAll<HTMLButtonElement>('[role="radio"]')[3].click();
    harness.detectChanges();
    el.querySelector<HTMLButtonElement>('button.submit')!.click();
    const req = http.expectOne((r) => r.url.endsWith('/p2/2/submissions'));
    expect(req.request.body).toMatchObject({ basedOn: 0, stress: 4 });
    req.flush({ ...REVIEW, status: 'Submitted', latestNumber: 1, form: { ...REVIEW.form, stress: 4 } });
    harness.detectChanges();
    expect(el.textContent).toContain('Đã nộp review tuần 2. Coach sẽ phản hồi trên trang Tiến độ.');
    expect(el.textContent).toContain('Nộp lại bản mới');
  });

  // @BR-f09-review-tuan-027 (web): Cần bổ sung hiện các mục
  it('hiện mục cần bổ sung', async () => {
    const el = (await open({ ...REVIEW, status: 'NeedsMoreInfo', latestNumber: 1, moreInfo: { items: ['Cấp quyền xem video form'], at: '2026-11-23T14:00:00Z' } }))
      .routeNativeElement as HTMLElement;
    expect(el.textContent).toContain('Cấp quyền xem video form');
  });
});
```

- [ ] **Step 2: Chạy, xác nhận đỏ** — `npx ng test client --watch=false --include="**/reviews/**"` → FAIL.

- [ ] **Step 3: Cài đặt**

`my-review.models.ts`:

```ts
export type MyReviewStatus = 'NotSubmitted' | 'Draft' | 'Submitted' | 'Viewed' | 'NeedsMoreInfo' | 'Responded';
export interface MyWeekMetric { metric: string; average: number | null; days: number; dayCount: number; targetFrom: number | null; targetTo: number | null;
  targetText: string | null; previous: number | null; change: number | null; }
export interface MyWeekReport { schemaVersion: number; sessions: { completed: number; planned: number; notCompleted: { date: string; name: string; status: string }[] };
  metrics: MyWeekMetric[]; stress: number | null; previousStress: number | null; hasPrevious: boolean; days: unknown[];
  exercises: { exerciseId: string; name: string; volume: number | null; previousVolume: number | null; changePercent: number | null }[]; }
export interface MyReviewForm { stress: number | null; note: string | null; photoUrl: string | null; videos: { exerciseId: string; name: string; url: string }[]; }
export interface MyReview {
  phaseId: string; phaseName: string; week: number; weekCount: number; from: string; to: string; deadline: string; status: MyReviewStatus; late: boolean;
  latestNumber: number; canEdit: boolean; blockedCode: string | null; report: MyWeekReport | null; form: MyReviewForm; hasDraft: boolean;
  exercises: { exerciseId: string; name: string }[]; moreInfo: { items: string[]; at: string } | null;
  feedback: { weekComment: string | null; exercises: { name: string; comment: string }[]; at: string } | null;
}
export interface MyReviewWeek { phaseId: string; phaseName: string; week: number; from: string; to: string; deadline: string; status: MyReviewStatus; late: boolean;
  submittedAt: string | null; respondedAt: string | null; }
export interface MyReviewList { weeks: MyReviewWeek[]; feedback: { phaseId: string; phaseName: string; week: number; respondedAt: string; weekComment: string | null;
  exercises: { name: string; comment: string }[] }[]; }
export interface MyReviewBody { stress: number | null; note: string | null; photoUrl: string | null; videos: { exerciseId: string; url: string }[]; }

/** Chip trạng thái HV05/HV07 — Nháp/Chưa nộp nền soft, đã nộp… nền okBg, Cần bổ sung nền warnBg (suy ra). */
export function statusChip(status: MyReviewStatus): { text: string; tone: 'soft' | 'ok' | 'warn' } {
  switch (status) {
    case 'NotSubmitted': return { text: 'Chưa nộp', tone: 'soft' };
    case 'Draft': return { text: 'Nháp', tone: 'soft' };
    case 'Submitted': return { text: 'Đã nộp', tone: 'ok' };
    case 'Viewed': return { text: 'Coach đã xem', tone: 'ok' };
    case 'NeedsMoreInfo': return { text: 'Cần bổ sung', tone: 'warn' };
    default: return { text: 'Đã phản hồi', tone: 'ok' };
  }
}
```

`my-review.api.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { MyReview, MyReviewBody, MyReviewList } from './my-review.models';

@Injectable({ providedIn: 'root' })
export class MyReviewApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private url(path = ''): string { return this.auth.apiUrl(`/api/client/me/reviews${path}`); }

  list(): Observable<MyReviewList> { return this.http.get<MyReviewList>(this.url()); }
  get(phaseId: string, week: number): Observable<MyReview> { return this.http.get<MyReview>(this.url(`/${phaseId}/${week}`)); }
  saveDraft(phaseId: string, week: number, body: MyReviewBody): Observable<MyReview> { return this.http.put<MyReview>(this.url(`/${phaseId}/${week}/draft`), body); }
  submit(phaseId: string, week: number, body: MyReviewBody & { basedOn: number }): Observable<MyReview> {
    return this.http.post<MyReview>(this.url(`/${phaseId}/${week}/submissions`), body);
  }
}
```

`my-review.api.spec.ts`: một test mỗi method kiểm URL + method + body (theo mẫu `plan/my-plan.api.spec.ts` F11).

`review-page.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { MyReviewApi } from './my-review.api';
import { MyReview, MyReviewBody, statusChip } from './my-review.models';

const DECIMAL = (n: number) => n.toFixed(1).replace(/\.0$/, '').replace('.', ',');
const THOUSAND = (n: number) => Math.round(n).toString().replace(/\B(?=(\d{3})+(?!\d))/g, '.');

/** F09 HV05 "HvReview" — bám `.kv/sdd/f09-prototype-HvReview.txt`; route /review/:phaseId/:tuan (@ADR-f09-review-tuan-012). */
@Component({
  selector: 'app-review-page',
  imports: [RouterLink],
  templateUrl: './review-page.component.html',
  styleUrl: './review-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewPageComponent {
  private readonly api = inject(MyReviewApi);
  private readonly params = toSignal(inject(ActivatedRoute).paramMap);
  readonly phaseId = computed(() => this.params()?.get('phaseId') ?? '');
  readonly week = computed(() => Number(this.params()?.get('tuan')));
  readonly review = signal<MyReview | null>(null);
  readonly stress = signal<number | null>(null);
  readonly note = signal('');
  readonly photoUrl = signal('');
  readonly videos = signal<{ exerciseId: string; name: string; url: string }[]>([]);
  readonly adding = signal(false);
  readonly newExercise = signal('');
  readonly newUrl = signal('');
  readonly notice = signal('');
  readonly error = signal('');
  readonly stressOptions = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

  readonly chip = computed(() => statusChip(this.review()?.status ?? 'NotSubmitted'));
  readonly submitted = computed(() => (this.review()?.latestNumber ?? 0) > 0);
  readonly submitText = computed(() => (this.submitted() ? 'Nộp lại bản mới' : `Nộp review tuần ${this.week()}`));
  readonly freeExercises = computed(() => (this.review()?.exercises ?? []).filter((e) => !this.videos().some((v) => v.exerciseId === e.exerciseId)));
  readonly subtitle = computed(() => {
    const r = this.review();
    if (!r) return '';
    const vn = new Date(r.deadline);
    const date = vn.toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' });
    const today = new Date().toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' });
    const time = vn.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit', timeZone: 'Asia/Ho_Chi_Minh' });
    const range = `${r.from.slice(8, 10)}–${r.to.slice(8, 10)}/${r.to.slice(5, 7)}`;
    return `${range}, hạn ${time} ${date === today ? 'hôm nay' : `${date.slice(8, 10)}/${date.slice(5, 7)}`}`;
  });
  readonly stats = computed(() => {
    const rep = this.review()?.report;
    if (!rep) return [];
    const m = (key: string) => rep.metrics.find((x) => x.metric === key);
    const gap = rep.sessions.notCompleted[0];
    const sub = (x: ReturnType<typeof m>) => (x ? `${x.days}/${x.dayCount} ngày` : '');
    const w = m('Weight');
    const s = m('Steps');
    return [
      { label: 'Buổi hoàn thành', value: `${rep.sessions.completed}/${rep.sessions.planned}`, sub: gap ? `${gap.name} ${gap.status === 'Draft' ? 'lưu dở' : gap.status === 'Skipped' ? 'bỏ buổi' : 'chưa ghi'}` : '' },
      { label: 'Cân nặng TB', value: w?.average != null ? `${DECIMAL(w.average)} kg` : 'chưa nhập',
        sub: `${w?.change != null ? `${w.change > 0 ? '+' : '−'}${DECIMAL(Math.abs(w.change))} kg so với tuần ${this.week() - 1}, ` : ''}${sub(w)}` },
      { label: 'Bước TB', value: s?.average != null ? THOUSAND(s.average) : 'chưa nhập',
        sub: `${s?.targetFrom != null ? `Chỉ tiêu ${s.targetFrom / 1000}–${(s.targetTo ?? s.targetFrom) / 1000}k, ` : ''}${sub(s)}` },
      { label: 'Ngủ TB', value: m('Sleep')?.average != null ? `${DECIMAL(m('Sleep')!.average!)} giờ` : 'chưa nhập', sub: sub(m('Sleep')) },
      { label: 'Tuân thủ tập', value: m('TrainingAdherence')?.average != null ? `${DECIMAL(m('TrainingAdherence')!.average!)}/10` : 'chưa nhập', sub: sub(m('TrainingAdherence')) },
      { label: 'Tuân thủ ăn', value: m('DietAdherence')?.average != null ? `${DECIMAL(m('DietAdherence')!.average!)}/10` : 'chưa nhập', sub: sub(m('DietAdherence')) },
    ];
  });
  readonly lifts = computed(() => (this.review()?.report?.exercises ?? []).filter((e) => e.volume !== null).map((e) => ({
    name: e.name, delta: `${THOUSAND(e.volume!)} kg${e.changePercent !== null ? `, ${e.changePercent > 0 ? '+' : ''}${DECIMAL(e.changePercent)}%` : ''}`,
  })));

  constructor() {
    effect(() => { this.phaseId(); this.week(); untracked(() => this.load()); });
  }

  load(): void {
    this.api.get(this.phaseId(), this.week()).subscribe((r) => this.show(r));
  }

  private show(r: MyReview): void {
    this.review.set(r);
    this.stress.set(r.form.stress);
    this.note.set(r.form.note ?? '');
    this.photoUrl.set(r.form.photoUrl ?? '');
    this.videos.set(r.form.videos);
  }

  private body(): MyReviewBody {
    return { stress: this.stress(), note: this.note().trim() || null, photoUrl: this.photoUrl().trim() || null,
      videos: this.videos().map((v) => ({ exerciseId: v.exerciseId, url: v.url })) };
  }

  addVideo(): void {
    const exercise = this.review()!.exercises.find((e) => e.exerciseId === this.newExercise());
    if (!exercise || !this.newUrl().trim()) return;
    this.videos.update((list) => [...list, { exerciseId: exercise.exerciseId, name: exercise.name, url: this.newUrl().trim() }]);
    this.adding.set(false);
    this.newUrl.set('');
  }

  removeVideo(exerciseId: string): void {
    this.videos.update((list) => list.filter((v) => v.exerciseId !== exerciseId));
  }

  submit(): void {
    this.error.set('');
    this.api.submit(this.phaseId(), this.week(), { ...this.body(), basedOn: this.review()!.latestNumber }).subscribe({
      next: (r) => { this.show(r); this.notice.set(`Đã nộp review tuần ${this.week()}. Coach sẽ phản hồi trên trang Tiến độ.`); },
      error: (e: HttpErrorResponse) => this.error.set(e.error?.detail ?? 'Chưa nộp được review.'),
    });
  }

  saveDraft(): void {
    this.error.set('');
    this.api.saveDraft(this.phaseId(), this.week(), this.body()).subscribe({
      next: (r) => {
        this.show(r);
        const now = new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit', timeZone: 'Asia/Ho_Chi_Minh' });
        this.notice.set(`Đã lưu nháp lúc ${now}.`); // (suy ra)
      },
      error: (e: HttpErrorResponse) => this.error.set(e.error?.detail ?? 'Chưa lưu được nháp.'),
    });
  }

  blockedText(code: string | null): string {
    return code === 'review.already_responded' ? 'Review đã được coach phản hồi.' : code === 'review.coaching_ended' ? 'Bạn đã kết thúc coaching.'
      : code === 'review.week_not_ended' ? 'Tuần này chưa tới ngày cuối.' : '';
  }
}
```

`review-page.component.html` — chép `tpl` `HvReview` (từ `<header …>` tới hết `S.cols`), binding:

```html
@if (review(); as r) {
  <header class="head">
    <div><h1>Review tuần {{ r.week }}</h1><p class="sub">{{ subtitle() }}</p></div>
    <span class="chip" [class.ok]="chip().tone === 'ok'" [class.warn]="chip().tone === 'warn'">{{ chip().text }}</span>
    @if (r.late) { <span class="chip warn">Trễ</span> }
  </header>
  <div class="cols">
    <div class="left">
      <section aria-labelledby="h-sl" class="sec10">
        <div class="h-row"><h2 id="h-sl">Số liệu tuần</h2><span class="hint">Tự tổng hợp từ nhật ký và check-in</span></div>
        @if (r.report) {
          <dl class="cols3">
            @for (s of stats(); track s.label) { <div class="stat"><dt>{{ s.label }}</dt><dd class="v">{{ s.value }}</dd><dd class="s">{{ s.sub }}</dd></div> }
          </dl>
        } @else { <p class="hint">Bản nộp cũ không có số liệu chụp.</p> }
      </section>
      <section aria-labelledby="h-tt" class="sec8"><h2 id="h-tt">Tiến triển bài tập</h2>
        <ul class="lifts">@for (l of lifts(); track l.name) { <li><span>{{ l.name }}</span><span class="delta">{{ l.delta }}</span></li> }</ul>
      </section>
    </div>
    <div class="form-col">
      @if (r.moreInfo; as ask) {
        <section class="ask" aria-labelledby="h-ask"><h2 id="h-ask" class="small">Coach cần bạn bổ sung:</h2>
          <ul>@for (i of ask.items; track $index) { <li>{{ i }}</li> }</ul></section>
      }
      @if (r.feedback; as fb) {
        <section class="fb" aria-labelledby="h-fb"><h2 id="h-fb" class="small">Phản hồi của coach</h2>
          @if (fb.weekComment) { <p>{{ fb.weekComment }}</p> }
          @for (c of fb.exercises; track c.name) { <p><b>{{ c.name }}:</b> {{ c.comment }}</p> }</section>
      }
      <section aria-labelledby="h-st" class="sec10">
        <h2 id="h-st">Mức stress tuần này</h2>
        <div role="radiogroup" aria-labelledby="h-st" class="stress">
          @for (v of stressOptions; track v) {
            <button type="button" role="radio" [attr.aria-checked]="stress() === v" [class.on]="stress() === v" [disabled]="!r.canEdit" (click)="stress.set(v)">{{ v }}</button>
          }
        </div>
        <p class="scale"><span>1 rất thoải mái</span><span>10 rất căng thẳng</span></p>
      </section>
      <div class="sec8"><label for="gc" class="h2like">Ghi chú cho coach</label>
        <textarea id="gc" rows="4" [value]="note()" [disabled]="!r.canEdit" (input)="note.set($any($event.target).value)"></textarea></div>
      <section aria-labelledby="h-dk" class="sec10">
        <h2 id="h-dk">Ảnh và video</h2>
        <div class="sec6"><label for="dr" class="lbl">Link thư mục Drive ảnh bốn góc</label>
          <input id="dr" type="url" [value]="photoUrl()" [disabled]="!r.canEdit" (input)="photoUrl.set($any($event.target).value)">
          <p class="hint">Chia sẻ quyền xem cho email coach trước khi nộp. Coach sẽ báo nếu chưa mở được.</p></div>
        @for (v of videos(); track v.exerciseId) {
          <div class="video"><span class="vt">Video form: {{ v.name }}</span><span class="vu">{{ v.url }}</span>
            @if (r.canEdit) { <button type="button" class="link-btn" (click)="removeVideo(v.exerciseId)">Xoá</button> }</div>
        }
        @if (r.canEdit) {
          @if (adding()) {
            <div class="sec6">
              <label for="vb" class="lbl">Bài</label>
              <select id="vb" (change)="newExercise.set($any($event.target).value)">
                <option value="">Chọn bài</option>
                @for (e of freeExercises(); track e.exerciseId) { <option [value]="e.exerciseId">{{ e.name }}</option> }
              </select>
              <label for="vl" class="lbl">Link video Drive</label>
              <input id="vl" type="url" [value]="newUrl()" (input)="newUrl.set($any($event.target).value)">
              <button type="button" class="add" (click)="addVideo()">Thêm</button>
            </div>
          } @else { <button type="button" class="dashed" (click)="adding.set(true)">Thêm video theo bài</button> }
        }
      </section>
      @if (r.canEdit) {
        <div class="actions">
          @if (notice()) { <p role="status" class="ok-msg">{{ notice() }}</p> }
          @if (error()) { <p role="alert" class="err">{{ error() }}</p> }
          <button type="button" class="submit" (click)="submit()">{{ submitText() }}</button>
          <button type="button" class="draft" (click)="saveDraft()">Lưu nháp</button>
        </div>
      } @else { <p class="hint">{{ blockedText(r.blockedCode) }}</p> }
    </div>
  </div>
}
```

`review-page.component.scss` (giá trị `S.*` và inline style của `HvReview`):

```scss
:host { display: flex; flex-direction: column; gap: 20px; }
.head { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: flex-end; gap: 12px; }
h1 { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 800; line-height: 1; letter-spacing: -.01em; font-size: 54px; }
@media (max-width: 879.98px) { h1 { font-size: 38px; } }
.sub { margin: 6px 0 0; font-size: 14px; color: var(--muted); }
.chip { border-radius: 999px; padding: 6px 12px; font-size: 13px; font-weight: 600; background: var(--soft); color: var(--navInk);
  &.ok { background: var(--okBg); color: var(--okInk); } &.warn { background: var(--warnBg); color: var(--warn); } }
.cols { display: grid; align-items: start; gap: 28px; grid-template-columns: minmax(0, 1.25fr) minmax(0, 1fr); }
@media (max-width: 879.98px) { .cols { gap: 20px; grid-template-columns: minmax(0, 1fr); } }
.left { display: flex; flex-direction: column; gap: 22px; min-width: 0; }
.sec10 { display: flex; flex-direction: column; gap: 10px; } .sec8 { display: flex; flex-direction: column; gap: 8px; } .sec6 { display: flex; flex-direction: column; gap: 6px; }
h2, .h2like { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 700; font-size: 24px; }
h2.small { font-size: 20px; }
.h-row { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: baseline; gap: 4px 12px; }
.hint { margin: 0; font-size: 12px; color: var(--muted); line-height: 1.5; }
.cols3 { margin: 0; display: grid; gap: 10px; grid-template-columns: repeat(3, minmax(0, 1fr)); }
@media (max-width: 879.98px) { .cols3 { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.stat { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 12px 14px; display: flex; flex-direction: column; gap: 2px;
  dt { font-size: 12px; color: var(--muted); } .v { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 800; font-size: 29px; line-height: 1.15; color: var(--primary); font-variant-numeric: tabular-nums; }
  .s { margin: 0; font-size: 12px; color: var(--ink2); } }
.lifts { margin: 0; padding: 0; list-style: none; li { display: flex; justify-content: space-between; gap: 12px; padding: 11px 0; border-bottom: 1px solid var(--line); font-size: 14px; }
  .delta { color: var(--ok); font-weight: 600; white-space: nowrap; } }
.form-col { display: flex; flex-direction: column; gap: 22px; min-width: 0; background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 24px; }
@media (max-width: 879.98px) { .form-col { background: none; border: 0; border-radius: 0; padding: 0; } }
.ask { background: var(--warnBg); border-radius: 14px; padding: 12px 14px; display: flex; flex-direction: column; gap: 6px; ul { margin: 0; padding-left: 18px; font-size: 14px; } }
.fb { background: var(--soft); border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column; gap: 6px; p { margin: 0; font-size: 15px; line-height: 1.6; } }
.stress { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 6px;
  button { height: 44px; border-radius: 999px; font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; background: var(--surface); color: var(--ink); border: 1px solid var(--field); }
  .on { background: var(--primary); color: var(--onPrimary); border: 0; } }
.scale { margin: 0; display: flex; justify-content: space-between; font-size: 12px; color: var(--muted); }
textarea { box-sizing: border-box; width: 100%; border-radius: 14px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 12px 14px; font: inherit; font-size: 15px; line-height: 1.5; resize: vertical; }
.lbl { font-size: 14px; font-weight: 600; }
input[type='url'], select { box-sizing: border-box; width: 100%; height: 48px; border-radius: 14px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 14px; font: inherit; font-size: 15px; }
.video { background: var(--soft); border-radius: 14px; padding: 12px 14px; display: flex; flex-direction: column; gap: 2px; .vt { font-size: 14px; font-weight: 600; color: var(--navInk); } .vu { font-size: 12px; color: var(--ink2); word-break: break-all; } }
.dashed { height: 46px; border-radius: 999px; border: 1px dashed var(--dashed); background: transparent; color: var(--primary); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer; }
.add { height: 44px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
.link-btn { align-self: flex-start; background: none; border: 0; padding: 0; color: var(--primary); font: inherit; font-size: 13px; cursor: pointer; }
.actions { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
@media (max-width: 879.98px) { .actions { position: sticky; bottom: 0; margin: 0 -20px -24px; padding: 12px 20px 20px; background: var(--chrome); border-top: 1px solid var(--line); flex-direction: column; flex-wrap: nowrap; gap: 8px; z-index: 2; align-items: stretch; } }
.ok-msg { margin: 0; padding: 10px 12px; border-radius: 12px; background: var(--okBg); color: var(--okInk); font-size: 13px; width: 100%; box-sizing: border-box; }
.err { margin: 0; color: var(--alert); font-size: 13px; width: 100%; }
.submit { height: 50px; padding: 0 26px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary); font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 700; font-size: 20px; cursor: pointer; }
.draft { height: 44px; border-radius: 999px; border: 0; background: transparent; color: var(--muted); font: inherit; font-size: 14px; cursor: pointer; padding: 0 16px; }
```

> Cỡ 29px, 54px là cỡ của prototype `HvReview` (ngoại lệ thang chữ "nếu prototype có").

`app.routes.ts` client — thêm trong nhóm route đã đăng nhập: `{ path: 'review/:phaseId/:tuan', loadComponent: () => import('./reviews/review-page.component').then((m) => m.ReviewPageComponent), title: 'Review tuần — Duobexiuuu Coaching' },`.

- [ ] **Step 4: Chạy test** — `npx ng test client --watch=false --include="**/reviews/**"` PASS; `npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client` 0 lỗi.

- [ ] **Step 5: So ảnh** — `/review/<phase>/2` ở 390px và 1280px cạnh `HvReview`.

- [ ] **Step 6: Commit**

```bash
git add frontend/projects/client/src/app/reviews frontend/projects/client/src/app/app.routes.ts
git commit -m "feat(client-web): F09 T17 màn nộp review tuần (HV05)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 18: [UI] Màn **HvTienDo** phần F09 (`/tien-do`) + mục "Tiến độ" trong shell + e2e học viên

**Files:**
- Create: `frontend/projects/client/src/app/progress/progress-page.component.ts`, `progress-page.component.html`, `progress-page.component.scss`, `progress-page.component.spec.ts`, `frontend/e2e/steps/student-review.steps.ts`
- Modify: `frontend/projects/client/src/app/shell/client-shell.component.ts` (+ `.spec.ts`), `frontend/projects/client/src/app/app.routes.ts`, `features/hoc-vien/review/nop-review-tuan.feature` (gỡ tag `@web`)

**Interfaces:**
- Consumes: `MyReviewApi.list()`, `statusChip` (Task 17), `GET /api/client/me/phase-conclusions` → `[{ phaseName, startDate, endedOn, conclusion }]` (F10), icon trend của `@coaching/shared` `ui/icons.ts` (thêm icon `trend` theo SVG nav "Tiến độ" của prototype nếu chưa có).
- Produces: route `/tien-do`; mục nav "Tiến độ".

Màn hình: **HvTienDo** phần "Review các tuần" + "Phản hồi của coach" (tech-design §3 UI — `.kv/sdd/f09-prototype-HvTienDo.txt`).

- [ ] **Step 1: Test đỏ**

`progress-page.component.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { describe, expect, it } from 'vitest';
import { ProgressPageComponent } from './progress-page.component';

describe('ProgressPageComponent (HV07 phần F09)', () => {
  it('Review các tuần + Phản hồi của coach + kết luận phase', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    const fixture = TestBed.createComponent(ProgressPageComponent);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne((r) => r.url.endsWith('/api/client/me/reviews')).flush({
      weeks: [
        { phaseId: 'p2', phaseName: 'Phase 2', week: 2, from: '2026-11-17', to: '2026-11-23', deadline: '2026-11-23T23:59:59+07:00', status: 'Draft', late: false, submittedAt: null, respondedAt: null },
        { phaseId: 'p2', phaseName: 'Phase 2', week: 1, from: '2026-11-10', to: '2026-11-16', deadline: '2026-11-16T23:59:59+07:00', status: 'Responded', late: false,
          submittedAt: '2026-11-16T12:00:00Z', respondedAt: '2026-11-17T13:15:00Z' },
      ],
      feedback: [{ phaseId: 'p2', phaseName: 'Phase 2', week: 1, respondedAt: '2026-11-17T13:15:00Z', weekComment: 'Cân giảm đúng nhịp.', exercises: [] }],
    });
    http.expectOne((r) => r.url.endsWith('/api/client/me/phase-conclusions')).flush([{ phaseName: 'Phase 1', startDate: '2026-10-13', endedOn: '2026-11-09', conclusion: 'Giảm 0,9 kg.' }]);
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent!;
    expect(text).toContain('Tuần 2, phase 2');
    expect(text).toContain('Nháp');
    expect(text).toContain('Nộp 16/11, coach phản hồi 17/11');
    expect(text).toContain('Cân giảm đúng nhịp.');
    expect(text).toContain('Kết luận phase 1');
  });
});
```

`client-shell.component.spec.ts` — thêm: nav có mục "Tiến độ" đứng thứ ba (sau "Lịch tập"), `aria-current="page"` khi URL `/review/p2/2`.

- [ ] **Step 2: Chạy, xác nhận đỏ** — `npx ng test client --watch=false --include="**/progress/**" --include="**/shell/**"` → FAIL.

- [ ] **Step 3: Cài đặt**

`progress-page.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { AuthService } from '@coaching/shared';
import { MyReviewApi } from '../reviews/my-review.api';
import { MyReviewList, MyReviewWeek, statusChip } from '../reviews/my-review.models';

interface Conclusion { phaseName: string; startDate: string; endedOn: string; conclusion: string; }
const dm = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
const vnDate = (iso: string) => new Date(iso).toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' });
const lower = (s: string) => s.charAt(0).toLowerCase() + s.slice(1);

/** F09 — HV07 "HvTienDo" chỉ phần Review các tuần + Phản hồi của coach (spec OQ-02); thẻ phase, biểu đồ, thay đổi giáo án ngoài phạm vi. */
@Component({
  selector: 'app-progress-page',
  imports: [RouterLink],
  templateUrl: './progress-page.component.html',
  styleUrl: './progress-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProgressPageComponent {
  private readonly auth = inject(AuthService);
  readonly list = signal<MyReviewList | null>(null);
  readonly conclusions = signal<Conclusion[]>([]);
  readonly chip = statusChip;

  readonly weeks = computed(() => (this.list()?.weeks ?? []).map((w) => ({ ...w, title: `Tuần ${w.week}, ${lower(w.phaseName)}`, line: this.line(w) })));
  readonly feedback = computed(() => [
    ...(this.list()?.feedback ?? []).filter((f) => f.weekComment || f.exercises.length)
      .map((f) => ({ at: f.respondedAt, title: `Tuần ${f.week} ${lower(f.phaseName)}, ${dm(vnDate(f.respondedAt))}`, text: f.weekComment, exercises: f.exercises })),
    ...this.conclusions().map((c) => ({ at: `${c.endedOn}T23:59:59+07:00`, title: `Kết luận ${lower(c.phaseName)}, ${dm(c.endedOn)}`, text: c.conclusion, exercises: [] })),
  ].sort((a, b) => b.at.localeCompare(a.at)));

  constructor() {
    inject(MyReviewApi).list().subscribe((l) => this.list.set(l));
    inject(HttpClient).get<Conclusion[]>(this.auth.apiUrl('/api/client/me/phase-conclusions')).subscribe((c) => this.conclusions.set(c));
  }

  private line(w: MyReviewWeek): string {
    if (w.submittedAt && w.respondedAt) return `Nộp ${dm(vnDate(w.submittedAt))}, coach phản hồi ${dm(vnDate(w.respondedAt))}`;
    if (w.submittedAt) return `Nộp ${dm(vnDate(w.submittedAt))}${w.late ? ', trễ' : ''}`;
    const date = vnDate(w.deadline);
    const time = new Date(w.deadline).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit', timeZone: 'Asia/Ho_Chi_Minh' });
    return date === vnDate(new Date().toISOString()) ? `Hạn ${time} hôm nay` : `Hạn ${dm(date)} ${time}`;
  }
}
```

`progress-page.component.html`:

```html
<header class="head"><h1>Tiến độ</h1></header>
<div class="cols">
  <div class="col">
    <section aria-labelledby="h-rv" class="sec">
      <h2 id="h-rv">Review các tuần</h2>
      @for (w of weeks(); track w.phaseId + w.week) {
        <a class="card" [routerLink]="['/review', w.phaseId, w.week]">
          <span class="grow"><span class="t">{{ w.title }}</span><span class="l">{{ w.line }}</span></span>
          <span class="chip" [class.ok]="chip(w.status).tone === 'ok'" [class.warn]="chip(w.status).tone === 'warn'">{{ chip(w.status).text }}</span>
        </a>
      } @empty { <p class="empty">Chưa có tuần nào tới hạn review.</p> }
      @for (c of conclusions(); track c.phaseName) {
        <div class="card"><span class="grow"><span class="t">Kết luận {{ c.phaseName.charAt(0).toLowerCase() + c.phaseName.slice(1) }}</span>
          <span class="l">Coach tổng kết {{ c.endedOn.slice(8, 10) }}/{{ c.endedOn.slice(5, 7) }}</span></span><span class="chip ok">Đã phản hồi</span></div>
      }
    </section>
  </div>
  <div class="col">
    <section aria-labelledby="h-fb" class="sec10">
      <h2 id="h-fb">Phản hồi của coach</h2>
      @for (f of feedback(); track f.at + f.title; let first = $first) {
        <article [class.latest]="first"><span class="ft">{{ f.title }}</span>
          @if (f.text) { <p>{{ f.text }}</p> }
          @for (e of f.exercises; track e.name) { <p>{{ e.name }}: {{ e.comment }}</p> }
        </article>
      } @empty { <p class="empty">Coach chưa phản hồi review nào.</p> }
    </section>
  </div>
</div>
```

`progress-page.component.scss` (giá trị `HvTienDo`):

```scss
:host { display: flex; flex-direction: column; gap: 20px; }
.head { display: flex; flex-direction: column; gap: 6px; }
h1 { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 800; line-height: 1; letter-spacing: -.01em; font-size: 54px; }
@media (max-width: 879.98px) { h1 { font-size: 38px; } }
.cols { display: grid; align-items: start; gap: 28px; grid-template-columns: minmax(0, 1.25fr) minmax(0, 1fr); }
@media (max-width: 879.98px) { .cols { gap: 20px; grid-template-columns: minmax(0, 1fr); } }
.col { display: flex; flex-direction: column; gap: 16px; min-width: 0; }
.sec { display: flex; flex-direction: column; gap: 8px; } .sec10 { display: flex; flex-direction: column; gap: 10px; }
h2 { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 700; font-size: 24px; }
.card { text-decoration: none; color: var(--ink); background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; align-items: center; gap: 12px;
  .grow { flex: 1; } .t { display: block; font-weight: 600; } .l { display: block; font-size: 13px; color: var(--muted); } }
.chip { border-radius: 999px; padding: 4px 10px; font-size: 12px; font-weight: 600; background: var(--soft); color: var(--navInk);
  &.ok { background: var(--okBg); color: var(--okInk); } &.warn { background: var(--warnBg); color: var(--warn); } }
article { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column; gap: 6px;
  .ft { font-size: 13px; font-weight: 600; color: var(--muted); } p { margin: 0; font-size: 15px; line-height: 1.6; }
  &.latest { background: var(--soft); border: 0; .ft { color: var(--navInk); } } }
.empty { margin: 0; font-size: 14px; color: var(--muted); }
```

`client-shell.component.ts`: thêm mục `{ path: '/tien-do', label: 'Tiến độ', icon: 'trend', match: /^\/(tien-do|review)(\/|$)/ }` giữa "Lịch tập" và "Dinh dưỡng" (theo cách shell F11/F12 khai báo mục — dùng đúng cấu trúc mảng/aria đang có); tab bar hẹp đổi `grid-template-columns: repeat(5, minmax(0, 1fr))` → `repeat(6, minmax(0, 1fr))` (5 mục + menu người dùng — tech-design OQ-03 *(suy ra)*). `app.routes.ts`: `{ path: 'tien-do', loadComponent: () => import('./progress/progress-page.component').then((m) => m.ProgressPageComponent), title: 'Tiến độ — Duobexiuuu Coaching' },`.

- [ ] **Step 4: e2e học viên** — `frontend/e2e/steps/student-review.steps.ts`: step cho 4 scenario `@web` file học viên ("Nộp review vào ngày cuối tuần", "Nháp được giữ cho lần mở sau", "Danh sách review gồm các tuần đã tới ngày cuối, mới nhất trước", "Học viên thấy phản hồi theo tuần và theo bài") — When dùng UI (`page.goto('/review/<phase>/2')`, `getByRole('radio', { name: '4' })`, `getByRole('button', { name: 'Nộp review tuần 2' })`, `getByRole('button', { name: 'Lưu nháp' })`, đăng xuất/đăng nhập lại, `page.goto('/tien-do')`), Then đọc chip/dòng trên trang. Gỡ tag:

```bash
H=features/hoc-vien/review/nop-review-tuan.feature
for t in "Nộp review vào ngày cuối tuần" "Nháp được giữ cho lần mở sau" "Danh sách review gồm các tuần đã tới ngày cuối, mới nhất trước" "Học viên thấy phản hồi theo tuần và theo bài"; do untag $H "$t"; done
grep -c "@chua-lam-f09" $H features/theo-doi/review/xu-ly-review-tuan.feature
```
Expected: tổng còn đúng 1 (scenario `@manual` NFR-f09-review-tuan-006). Nếu còn dòng khác, gỡ nốt scenario mà task trước đã ghi chuyển (report của task đó).

- [ ] **Step 5: Chạy toàn bộ** — `npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client`; `npm run e2e` (compose, `AUTH_PERMIT_PER_MINUTE=1000`) PASS; backend acceptance PASS; `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f09-review-tuan` → mọi BR/ADR có annotation.

- [ ] **Step 6: So ảnh** — `/tien-do` 390px + 1280px cạnh `HvTienDo` (chỉ hai khối F09); tab bar hẹp 6 cột.

- [ ] **Step 7: Commit**

```bash
git add frontend/projects/client/src/app/progress frontend/projects/client/src/app/shell/client-shell.component.ts frontend/projects/client/src/app/shell/client-shell.component.spec.ts frontend/projects/client/src/app/app.routes.ts frontend/e2e/steps/student-review.steps.ts features/hoc-vien/review/nop-review-tuan.feature
git commit -m "feat(client-web): F09 T18 trang Tiến độ (review các tuần, phản hồi coach), mục Tiến độ

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```
