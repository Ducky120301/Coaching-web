---
doc-id: 2026-12-07-f08-dashboard-tien-do
status: ready
---

# F08 — Dashboard việc cần xử lý và hồ sơ tiến độ (admin): Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). User mark Ready sau khi review. PO đã chốt OQ-01…OQ-12 (spec §6) và 3 câu hỏi tech-design (§9) ngày 07/12/2026.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Coach mở `/dashboard` thấy mọi học viên kèm việc cần xử lý (review chờ xem, phase quá hạn, thiếu log/check-in, sắp hết phase, chưa có phase sau, chờ kích hoạt), tìm/lọc/đếm theo nhóm; trên hồ sơ học viên thấy chỉ tiêu và thực tế theo tuần của một phase, so sánh với phase liền trước và hoạt động gần đây — mọi chỉ số tính từ một nguồn duy nhất (BR-f08-dashboard-tien-do-001→029, NFR-f08-dashboard-tien-do-001→004).

**Architecture:** Bounded context `Tracking` trong Domain với 4 entity tối thiểu (`SessionLog`+`SetLog`, `CheckIn`, `WeeklyReview`, `SessionMove`) và một changeset Liquibase v0.11.0 (ADR-001, ADR-002). Mọi phép tính là hàm thuần Domain: `PlannedSchedule` (lịch dự kiến theo phiên bản từng ngày + dời buổi + ngày quá hạn, ADR-003), `CoachTaskRules` (nhóm việc, thứ tự, vị trí phase), `ProgressMath` + `PhaseProgressCalculator` (tuần, trung bình, volume, so sánh, ADR-005). Dashboard nạp toàn bộ học viên của coach bằng ~12 truy vấn cố định (`DashboardSnapshotReader`, ADR-004) rồi tìm/lọc/đếm trong bộ nhớ; API trả mã việc + tham số, FE ghép câu (ADR-006). Web admin: màn Dashboard theo prototype `Admin-Dashboard` (thay danh sách tạm), hồ sơ có tab Tổng quan / So sánh phase / Tài khoản theo `AdHoSo`.

**Tech Stack:** .NET 10, EF Core 10, SQL Server 2022, Liquibase 4.33, Reqnroll.xUnit, Testcontainers.MsSql · Angular (zoneless, standalone, Signals), Vitest.

## Global Constraints

Chép nguyên văn từ CLAUDE.md / spec / tech-design — mọi task ngầm bao gồm mục này.

- Làm trên nhánh `main`, không worktree, không JIRA. Không push.
- Dependency rule (CLAUDE.md): "`Api → Application → Domain`; `Infrastructure → Application, Domain`. Domain **không** tham chiếu EF Core, ASP.NET hay bất kỳ package hạ tầng nào." Không thêm package mới.
- DDD (CLAUDE.md): "Invariant nằm **trong aggregate** (method có tên nghiệp vụ: `Publish()`, `Pause()`, `CreateVersion(effectiveDate, reason)`…). Không set property trực tiếp từ bên ngoài. Không dùng anemic model." · "Chỉ tham chiếu aggregate khác bằng Id."
- Thời gian (CLAUDE.md): "Mọi phép tính ngày/tuần dùng `IClock` theo **giờ Việt Nam (UTC+7)**. DB lưu `DateTimeOffset`/UTC; ngày nghiệp vụ dùng `DateOnly`." · "Tuần thứ n = 7 ngày bắt đầu từ `phaseStart + 7*(n-1)`." · "Tuyệt đối không gọi `DateTime.Now` trong Domain/Application." (cũng không `DateTime.UtcNow`/`DateTimeOffset.Now`). Domain nhận `DateOnly today`; handler lấy `IClock.Today`.
- Quy ước chung (spec §1): "Quy ước chung: mọi ngày tính theo giờ Việt Nam. "Hôm nay" là ngày Việt Nam hiện tại. Ngày kết thúc dự kiến của phase = ngày bắt đầu + số tuần × 7 − 1. Tuần thứ n gồm 7 ngày, bắt đầu từ ngày bắt đầu phase + 7 × (n − 1). Phase kế tiếp là phase Nháp hoặc Đã lên lịch có ngày bắt đầu sớm nhất sau phase đang chạy của cùng học viên."
- Khái niệm F12/F09 (spec §1): "**Nhật ký buổi:** mỗi buổi dự kiến có tối đa một nhật ký, ở trạng thái Lưu dở, Hoàn thành hoặc Bỏ buổi. Set có kg (≥ 0) và reps (số nguyên ≥ 0), được thiếu một trong hai. Học viên dời được buổi sang ngày khác trong cùng tuần, và buổi dời vẫn là một buổi." · "**Check-in ngày:** tối đa một check-in mỗi ngày, gồm cân nặng, bước, ngủ, tuân thủ tập, tuân thủ ăn và vòng eo. Chỉ số nào cũng được để trống." · "**Review tuần:** có các trạng thái Đã nộp, Đã xem, Đã phản hồi, Cần bổ sung. Nộp lại tạo bản mới."
- `NFR-f08-dashboard-tien-do-001` (spec): "(Performance) — Danh sách việc cần xử lý cùng số đếm các nhóm tải xong dưới 1 giây với 1000 học viên; dữ liệu được nạp bằng một số truy vấn cố định, không truy vấn riêng từng học viên (PO chốt 07/12/2026)."
- `NFR-f08-dashboard-tien-do-002` (spec): "(Security) — Chỉ coach xem được dashboard và tiến độ; mỗi coach chỉ thấy học viên của mình; học viên không gọi được các dữ liệu này." · CLAUDE.md: "Học viên chỉ truy cập dữ liệu của mình. Kiểm tra ở tầng Application/query (lọc theo `StudentId` từ token), **không** chỉ ẩn trên UI." · "Ghi chú nội bộ của coach không bao giờ có trong DTO của `/api/client`." Endpoint mới chỉ dưới `/api/admin` (AdminOnly → học viên 403).
- `NFR-f08-dashboard-tien-do-003` (spec): "(Correctness) — Mọi phép tính ngày, tuần, "hôm nay", "hôm qua" theo giờ Việt Nam (UTC+7)."
- `NFR-f08-dashboard-tien-do-004` (spec): "(Consistency) — Buổi hoàn thành, buổi dự kiến, trung bình check-in và volume dùng một cách tính duy nhất ở mọi nơi hiển thị." → nguồn duy nhất = `PlannedSchedule` (lịch dự kiến) + `ProgressMath` (hoàn thành, trung bình, volume, thay đổi).
- Lỗi (tech-design §3): "Lỗi: 404 `student.not_found` / `phase.not_found` (học viên hoặc phase không thuộc coach), 403 với học viên (`AdminOnly`)." · CLAUDE.md: "Lỗi nghiệp vụ → `DomainException`/Result, map ra `ProblemDetails` (400/404/409). Không trả stack trace."
- `ADR-f08-dashboard-tien-do-006` (tech-design): "Nhãn việc và câu "Phase và tuần" do backend trả sẵn dạng mã kèm tham số (`TaskKind` + số); frontend ghép câu tiếng Việt theo prototype."
- Ngoài phạm vi (spec §5): "Chỉ tiêu tuân thủ trong giáo án; nhãn đánh giá kiểu "Giữ ổn định"; chấm đạt/không đạt cân nặng." · "Ghi dữ liệu phía học viên (F12, F09)." — F08 KHÔNG có lệnh ghi nhật ký/check-in/review/dời buổi qua API; acceptance dựng dữ liệu bằng `TrackingSeeder`.
- Schema (CLAUDE.md): "thêm changeset vào database/changelog/<version>/ (xml + scripts/*.sql + rollback/*.sql), KHÔNG dùng dotnet ef migrations". Changeset `database/changelog/v0.11.0/` theo khuôn `v0.10.0` (+ changeset tag `v0.11.0`, include vào `db.changelog-master.xml`). EF configuration chỉ map cột + quan hệ, không khai index.
- Quy ước code (CLAUDE.md): "Use case theo CQRS nhẹ: `Commands/` và `Queries/`, mỗi use case gồm 1 handler + 1 validator." (validator = kiểm tham số đầu handler) · "EF Core: mỗi entity 1 `IEntityTypeConfiguration`… Không dùng lazy loading." · "Target hiệu năng: API p95 < 500ms."
- Test (CLAUDE.md): "Domain test cho mọi invariant/business rule; integration test cho phân quyền (học viên A không đọc được dữ liệu học viên B, học viên không gọi được `/api/admin`)." · "Code và test nên tham chiếu đúng mã BR (ví dụ tên test `BR33_PhaseStart_MustBeAfterPreviousEnd`)." Tên test bắt đầu bằng mã (`BR017_…`, `ADR004_…`, `NFR002_…`).
- Annotation truy vết: comment `// @` + id BR/ADR đầy đủ của F08 (vd. `// @BR-f08-dashboard-tien-do-012`, `// @ADR-f08-dashboard-tien-do-003`), id NFR không có `@` (vd. `NFR-f08-dashboard-tien-do-002`), tại code thực thi rule/quyết định và trên test (TS dùng `// @…`). Mỗi id do đúng một task "Owns"; task khác vẫn ghi comment id đó khi chạm.
- Living doc `features/theo-doi/dashboard/viec-can-xu-ly.feature`, `features/theo-doi/tien-do/tien-do-phase.feature`: KHÔNG đổi câu chữ; chỉ thêm/xoá dòng tag `    @ignore @chua-lam-f08` (lịch ở mục "Ghép plan"). Reqnroll `missingOrPendingStepsOutcome: Error`; binding neo `^…$`, không nhóm bắt tuỳ chọn, mỗi câu step đúng một binding.
- FE (CLAUDE.md): "`docs/duobexiuuu-coaching-design.html` là **nguồn chuẩn duy nhất** về giao diện. Kích thước, màu sắc, font, cỡ chữ, khoảng cách, bo góc, chiều cao control, layout và câu chữ phải **giống prototype**. Không tự "cải tiến", không dùng giá trị mặc định của thư viện UI" · "Không hard-code mã màu trong component. Luôn dùng `var(--…)`." · "**Breakpoint duy nhất: 880px** (`wide = innerWidth >= 880`)." · "Thang cỡ chữ đang dùng: 11 · 11.5 · 12 · 13 · 13.5 · **14 (mặc định)** · 15 · 16 · 20 · 22 · 24 · 26 · 34 · 48px. Không thêm cỡ ngoài thang này nếu prototype không có." · "Tiếng Việt là ngôn ngữ UI duy nhất ở MVP. Định dạng ngày `dd/MM`, tuần `dd/MM–dd/MM`, số thập phân dùng dấu phẩy (0,3 kg)." · "So sánh trực quan với prototype ở 2 độ rộng **390px** và **≥ 1280px** trước khi coi là xong." · "Accessibility giữ như prototype: `aria-current="page"` cho nav active, `aria-label` cho nav, `aria-hidden` cho icon trang trí." Giá trị rgba nguyên văn prototype (vd. `rgba(255,255,255,.14)`) giữ như shell hiện có. Phần không có trong prototype ghi *(suy ra)* trong comment.
- Lệnh verify (máy ít RAM — chạy test từng project một, dừng docker compose trước khi chạy suite backend):
  - `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
  - FE: `cd frontend && npx ng test admin --watch=false --include="**/<thư mục>/<spec>.spec.ts"`; tổng `npx ng test admin --watch=false && npx tsc -p projects/admin/tsconfig.app.json --noEmit && npx ng build admin`.
  - Truy vết: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-07-f08-dashboard-tien-do`.
- Commit message dạng `feat(tracking): F08 T<N> …` (Task 7–8: `feat(admin-web): F08 T<N> …`), kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
  ```

---

## File Structure

```
database/changelog/
  v0.11.0/changelog.xml, 0001-tracking.xml                           C  Task 1
  v0.11.0/scripts/0001-tracking.sql                                  C  Task 1 (SessionLogs, SetLogs, CheckIns, WeeklyReviews, SessionMoves + index)
  v0.11.0/rollback/0001-tracking.rollback.sql                        C  Task 1
  db.changelog-master.xml                                            M  Task 1
backend/src/Coaching.Domain/Tracking/
  SessionLog.cs        (SessionLogStatus, SetEntry, SessionLog, SetLog)            C  Task 1
  CheckIn.cs           (CheckInValues, CheckIn)                                    C  Task 1
  WeeklyReview.cs      (WeeklyReviewStatus, WeeklyReview)                          C  Task 1
  SessionMove.cs                                                                   C  Task 1
  DashboardSnapshot.cs (PhaseSnapshot, StudentActionKind, StudentAction, StudentSnapshot)  C Task 2; M Task 3 (+5 thuộc tính dữ liệu)
  CoachTask.cs         (CoachTaskKind, CoachTaskGroup, CoachTask, PositionKind, PhasePosition, StudentTasks)  C Task 2
  CoachTaskRules.cs                                                                C  Task 2; M Task 3 (thiếu log/check-in, review, hoạt động gần nhất)
  PlannedSchedule.cs   (WeeklySession, PlanContent, PlannedSession, PlannedSchedule) C  Task 3
  TrackedMetric.cs     (TrackedMetric, TrackedMetrics)                             C  Task 5
  ProgressMath.cs                                                                  C  Task 5
  PhaseProgressCalculator.cs (SessionCount, MetricTarget, MetricProgress, ExerciseVolume, WeekProgress, PhaseSummary, PhaseProgress)
                                                                                   C  Task 5; M Task 6 (Compare + MetricChange, VolumeChange, PhaseComparison)
backend/src/Coaching.Application/Tracking/
  ITrackingRepository.cs                                             C  Task 1
  IDashboardSnapshotReader.cs                                        C  Task 2
  TrackingDtos.cs                                                    C  Task 2 (dashboard); M Task 5 (tiến độ); M Task 6 (hoạt động)
  DashboardViews.cs                                                  C  Task 2 (Domain → DTO, khoá nhóm)
  DashboardFilter.cs, TrackingErrors.cs                              C  Task 4
  PhaseProgressViews.cs                                              C  Task 5; M Task 6 (so sánh)
  ActivityTimeline.cs                                                C  Task 6
  Queries/GetDashboard.cs                                            C  Task 2; M Task 4 (tìm, lọc, đếm)
  Queries/GetPhaseProgress.cs                                        C  Task 5; M Task 6 (phase liền trước)
  Queries/ListStudentActivities.cs                                   C  Task 6
backend/src/Coaching.Application/DependencyInjection.cs              M  Task 2, 5, 6
backend/src/Coaching.Infrastructure/
  Persistence/Configurations/{SessionLog,SetLog,CheckIn,WeeklyReview,SessionMove}Configuration.cs  C  Task 1
  Persistence/AppDbContext.cs                                        M  Task 1 (4 DbSet)
  Tracking/TrackingRepository.cs                                     C  Task 1
  Tracking/DashboardSnapshotReader.cs                                C  Task 2; thay toàn bộ ở Task 3
  DependencyInjection.cs                                             M  Task 1, 2
backend/src/Coaching.Api/Controllers/Admin/
  DashboardController.cs                                             C  Task 2
  StudentsController.cs                                              M  Task 5 (progress), Task 6 (activities)
backend/tests/
  Coaching.Domain.Tests/Tracking/TrackingEntityTests.cs              C  Task 1
  Coaching.Domain.Tests/Tracking/TrackingFixtures.cs                 C  Task 2; M Task 3, 5
  Coaching.Domain.Tests/Tracking/CoachTaskRulesPhaseTests.cs         C  Task 2
  Coaching.Domain.Tests/Tracking/PlannedScheduleTests.cs             C  Task 3
  Coaching.Domain.Tests/Tracking/CoachTaskRulesTrackingTests.cs      C  Task 3
  Coaching.Domain.Tests/Tracking/ProgressMathTests.cs                C  Task 5
  Coaching.Domain.Tests/Tracking/PhaseProgressCalculatorTests.cs     C  Task 5
  Coaching.Domain.Tests/Tracking/PhaseComparisonTests.cs             C  Task 6
  Coaching.Domain.Tests/Tracking/SingleSourceTests.cs                C  Task 6
  Coaching.Application.Tests/Tracking/TrackingFakes.cs               C  Task 4; M Task 6
  Coaching.Application.Tests/Tracking/GetDashboardHandlerTests.cs    C  Task 4
  Coaching.Application.Tests/Tracking/ActivityTimelineTests.cs       C  Task 6
  Coaching.Api.IntegrationTests/Tracking/TrackingRepositoryTests.cs  C  Task 1
  Coaching.Api.IntegrationTests/Tracking/DashboardRequests.cs        C  Task 2; M Task 5, 6
  Coaching.Api.IntegrationTests/Tracking/DashboardApiTests.cs        C  Task 2; M Task 3
  Coaching.Api.IntegrationTests/Tracking/DashboardAccessTests.cs     C  Task 4 (NFR-001 số truy vấn, NFR-002)
  Coaching.Api.IntegrationTests/Tracking/DashboardLoadTests.cs       C  Task 4 (@manual NFR-001, 1000 học viên)
  Coaching.Api.IntegrationTests/Tracking/PhaseProgressApiTests.cs    C  Task 5; M Task 6
  Coaching.Acceptance/Support/TrackingSeeder.cs                      C  Task 1
  Coaching.Acceptance/Support/DashboardApi.cs, DashboardText.cs      C  Task 2
  Coaching.Acceptance/Support/ProgressApi.cs, ProgressText.cs        C  Task 5; M Task 6
  Coaching.Acceptance/Steps/DashboardSteps.cs                        C  Task 2
  Coaching.Acceptance/Steps/DashboardTrackingSteps.cs                C  Task 3
  Coaching.Acceptance/Steps/DashboardFilterSteps.cs                  C  Task 4
  Coaching.Acceptance/Steps/PhaseProgressSteps.cs                    C  Task 5
  Coaching.Acceptance/Steps/PhaseCompareSteps.cs                     C  Task 6
features/theo-doi/dashboard/viec-can-xu-ly.feature                   M  Task 1 (thêm tag), Task 2–5 (bỏ tag)
features/theo-doi/tien-do/tien-do-phase.feature                      M  Task 1 (thêm tag), Task 3, 5, 6 (bỏ tag)
frontend/projects/admin/src/app/
  dashboard/dashboard.models.ts (+spec), dashboard.api.ts, dashboard-groups.store.ts   C  Task 7
  dashboard/dashboard.component.{ts,html,scss,spec.ts}               C  Task 7
  shell/admin-shell.component.{ts,spec.ts}                           M  Task 7 (subnav nhóm việc)
  app.routes.ts                                                      M  Task 7
  students/student-list.component.{ts,spec.ts}                       D  Task 7
  students/student.models.ts, students.api.ts                        M  Task 8 (tiến độ, hoạt động)
  students/progress-format.ts (+spec)                                C  Task 8
  students/phase-progress.component.{ts,spec.ts}                     C  Task 8
  students/phase-compare.component.{ts,spec.ts}                      C  Task 8
  students/student-activities.component.{ts,spec.ts}                C  Task 8
  students/testing/progress.fixtures.ts                              C  Task 8 (dữ liệu spec dùng chung)
  students/student-profile.component.{ts,html,scss,spec.ts}          M  Task 8 (tab)
```

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Nền dữ liệu Tracking: Liquibase v0.11.0, entity `SessionLog`/`SetLog`/`CheckIn`/`WeeklyReview`/`SessionMove`, EF + `AppDbContext`, `ITrackingRepository`/`TrackingRepository`, acceptance `TrackingSeeder`; gắn tag `@ignore @chua-lam-f08` cho 74 scenario | ADR-001, ADR-002 |
| 2 | Dashboard — nhóm dựa trên phase: `CoachTaskRules` (sắp hết, quá hạn, phase kế tiếp, chưa có phase sau, chờ kích hoạt, thứ tự, vị trí phase), `DashboardSnapshotReader` (truy vấn cố định), `GetDashboardHandler`, `GET /api/admin/dashboard` | BR-001, 002, 003, 004, 005, 009, 010, 017 · ADR-004, ADR-006 |
| 3 | Dashboard — nhóm dựa trên dữ liệu học viên: `PlannedSchedule` (phiên bản từng ngày, dời buổi, ngày quá hạn), thiếu check-in / nhật ký, review chờ xem, hoạt động gần nhất | BR-006, 007, 008, 016 · ADR-003 |
| 4 | Dashboard — tìm, lọc, đếm + NFR: `DashboardFilter`, đếm sau lọc, số truy vấn cố định, phân quyền, 00:30 giờ VN | BR-011, 012, 013, 014, 015 · NFR-001, 002, 003 |
| 5 | API tiến độ phase: `ProgressMath`, `PhaseProgressCalculator`, `GET …/students/{id}/phases/{phaseId}/progress` | BR-018, 019, 020, 021, 022, 023, 024, 025, 029 · ADR-005 |
| 6 | So sánh phase + hoạt động gần đây: phase liền trước, `Compare`, `GET …/students/{id}/activities`, một nguồn (NFR-004) | BR-026, 027, 028 · NFR-004 |
| 7 | [UI] Màn Dashboard `/dashboard` (`Admin-Dashboard`) — thay `student-list` | — |
| 8 | [UI] Tab hồ sơ `/hoc-vien/:id` (`AdHoSo`): Tổng quan / So sánh phase / Tài khoản | — |

Thứ tự bắt buộc 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8.

---

## Ghép plan (đọc trước khi chạy)

1. **Lệch so với cấu trúc PO đưa:** không có. Ba ghi chú ranh giới:
   - Bộ lọc `q/status/phase/group` có trong `DashboardQuery` và controller ngay từ Task 2 (handler Task 2 bỏ qua chúng); Task 4 thêm `DashboardFilter` và đếm sau lọc.
   - BR-f08-dashboard-tien-do-022 (Task 5 sở hữu, hàm `ProgressMath.VolumeChangePercent`) chỉ kiểm được qua so sánh hai phase → hai scenario BR-022 bỏ tag ở Task 6.
   - BR-f08-dashboard-tien-do-029 (Task 5 sở hữu): scenario "Ngày quá hạn vẫn được xét thiếu check-in" kiểm qua dashboard → bỏ tag ở Task 3 (`PlannedSchedule.LastDayOf` đã tính ngày quá hạn).
2. **Chữ ký dùng chung (task định nghĩa ghi trong ngoặc — task sau KHÔNG định nghĩa lại):**
   - Domain (Task 1): `enum SessionLogStatus { Draft, Completed, Skipped }`; `record SetEntry(Guid ExerciseId, string ExerciseName, decimal? Kg, int? Reps)`; `SessionLog.Record(Guid studentId, Guid phaseId, DateOnly date, string? sessionName, SessionLogStatus status, IReadOnlyList<SetEntry> sets, DateTimeOffset at)` (props `StudentId, PhaseId, Date, SessionName, Status, CreatedAt, UpdatedAt, Sets`); `SetLog` (`Position, ExerciseId, ExerciseName, Kg, Reps`); `record CheckInValues(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence, decimal? WaistCm)`; `CheckIn.Record(Guid studentId, DateOnly date, CheckInValues values, DateTimeOffset at)`, `CheckIn.Correct(CheckInValues, DateTimeOffset)`; `enum WeeklyReviewStatus { Submitted, Viewed, Responded, NeedsMoreInfo }`; `WeeklyReview.Submit(Guid studentId, Guid phaseId, int weekNumber, DateTimeOffset at)`, `MarkViewed()`, `Respond(DateTimeOffset)`, `RequestMoreInfo(DateTimeOffset)`, `Resubmit(DateTimeOffset)`; `SessionMove.Create(Guid phaseId, DateOnly from, DateOnly to)`.
   - Application (Task 1): `ITrackingRepository.ListLogsAsync(IReadOnlyCollection<Guid> phaseIds, ct)`, `ListCheckInsAsync(Guid studentId, DateOnly from, DateOnly to, ct)`, `ListMovesAsync(IReadOnlyCollection<Guid> phaseIds, ct)`, `ListReviewsAsync(Guid studentId, ct)`.
   - Domain (Task 2): `PhaseSnapshot(Guid Id, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn)` + `EndDate`; `StudentActionKind { ReviewSubmitted, CheckIn, SessionLogged, CredentialsSent }`; `StudentAction(StudentActionKind Kind, DateTimeOffset At, int? Week = null, string? Session = null)`; `StudentSnapshot` (init: `Id, FullName, Email, SearchKey, CoachingStatus, AccountStatus, PausedSince, Phases, CredentialsSentAt`); `CoachTaskKind { Review, Overdue, MissingCheckIn, MissingLog, Ending, NoNext, NoPhase, Pending }` (thứ tự = ưu tiên BR-010); `CoachTaskGroup { Review, Overdue, Missing, Ending, NoNext, Pending }`; `CoachTask(Kind, Weeks?, Days?, Sessions?, NextPhase?)` + `Group`; `PositionKind { Week, LastWeek, StartsOn, Overdue, Paused, None }`; `PhasePosition(Kind, Week?, Weeks?, From?, To?, Date?, Days?)`; `StudentTasks(PhaseSnapshot? CurrentPhase, PhasePosition Position, IReadOnlyList<CoachTask> Tasks, StudentAction? LastActivity)`; `CoachTaskRules.Evaluate(StudentSnapshot, DateOnly today)`, `CoachTaskRules.CurrentPhase(IReadOnlyList<PhaseSnapshot>)`, `CoachTaskRules.NextAfter(IReadOnlyList<PhaseSnapshot>, PhaseSnapshot)`.
   - Application (Task 2): `IDashboardSnapshotReader.ReadAsync(Guid coachId, DateOnly today, ct)`; `DashboardQuery(string? Q, string? Status, string? Phase, string? Group)`; DTO `DashboardDto`, `DashboardGroupDto`, `DashboardRowDto`, `DashboardPhaseDto`, `PhasePositionDto`, `CoachTaskDto`, `NextPhaseDto`, `LastActivityDto`; `DashboardViews.GroupKey(CoachTaskGroup)`, `DashboardViews.StatusOf(StudentSnapshot)`, `DashboardViews.Row(...)`, `DashboardViews.Groups(...)`.
   - Domain (Task 3): `WeeklySession(int Weekday, string Name)`; `PlanContent(IReadOnlyList<WeeklySession> Sessions, CheckInMetric Metrics, ActivityTargets Targets)` + `Of(PhaseContent)`, `Of(Phase)`; `PlannedSession(DateOnly Date, string Name)`; `PlannedSchedule.LastDayOf(PhaseStatus, DateOnly start, int weeks, DateOnly? endedOn, DateOnly today)`, `PlannedSchedule.Of(Phase, IEnumerable<SessionMove>, DateOnly today)`, `PlannedSchedule.Fixed(Guid phaseId, DateOnly start, DateOnly lastDay, PlanContent, IEnumerable<SessionMove>)`, `Start`, `LastDay`, `Contains(DateOnly)`, `ContentOn(DateOnly)`, `DailyMetricsOn(DateOnly)`, `Sessions(DateOnly from, DateOnly to)`; `StudentSnapshot` thêm `RunningSchedule`, `CheckInDays`, `LoggedDays`, `SubmittedReviewWeeks`, `LastAction`.
   - Application (Task 4): `DashboardFilter.Parse(DashboardQuery) : Result<DashboardFilter>`, `DashboardFilter.Matches(StudentSnapshot, StudentTasks)`, `DashboardFilter.InGroup(StudentTasks)`; `TrackingErrors.FilterInvalid`.
   - Domain (Task 5): `TrackedMetric { Weight, Steps, Sleep, TrainingAdherence, DietAdherence, Waist }`; `TrackedMetrics.Of(CheckInMetric)`, `ValueOf(CheckIn, TrackedMetric)`, `Code(TrackedMetric)`; `ProgressMath.Average`, `SetVolume`, `Volume`, `Completed`, `Difference`, `VolumeChangePercent`; `PhaseProgressCalculator.Calculate(Phase, IReadOnlyList<SessionMove>, IReadOnlyList<SessionLog>, IReadOnlyList<CheckIn>, DateOnly today) : PhaseProgress`.
   - Application (Task 5): DTO `PhaseProgressDto`, `ProgressPhaseDto`, `ProgressWeekDto`, `SessionCountDto`, `ProgressMetricDto`, `ExerciseVolumeDto`, `PhaseSummaryDto`, `ComparisonRowDto`; `PhaseProgressViews.ToDto(Phase, PhaseProgress)` (Previous null, Comparison rỗng); Task 6 thay file, thêm `ToDto(Phase, PhaseProgress, Phase?, PhaseProgress?, PhaseComparison?)`.
   - Domain (Task 6): `PhaseProgressCalculator.Compare(PhaseSummary previous, PhaseSummary current) : PhaseComparison`; `MetricChange`, `VolumeChange`, `PhaseComparison`.
   - Application (Task 6): `ActivityItem`, `ActivityTimeline.Order(IEnumerable<ActivityItem>, int take)`; DTO `ActivityDto`.
3. **Constructor cuối cùng** (test/factory dựng tay đúng thứ tự):
   - `TrackingRepository(AppDbContext db)` (Task 1); `DashboardSnapshotReader(AppDbContext db, IClock clock, ILogger<DashboardSnapshotReader> logger)` (Task 2, giữ ở Task 3).
   - `GetDashboardHandler(CurrentCoach currentCoach, IDashboardSnapshotReader reader, IClock clock)` (Task 2, giữ ở Task 4).
   - `GetPhaseProgressHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases, ITrackingRepository tracking, IClock clock)` (Task 5, giữ ở Task 6).
   - `ListStudentActivitiesHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases, ITrackingRepository tracking, IPhaseHistoryReader history, IClock clock)` (Task 6).
4. **Lịch tag living doc.** Task 1 thêm dòng `    @ignore @chua-lam-f08` ngay trên mọi dòng `    Scenario:` / `    Scenario Outline:` của hai file. Task sau xoá dòng tag ngay trên scenario đã chạy được. Số dòng còn lại `grep -c "@chua-lam-f08" <file>`:

   | Sau task | `viec-can-xu-ly.feature` | `tien-do-phase.feature` |
   |---|---|---|
   | 1 | 46 | 28 |
   | 2 | 29 (bỏ 17: BR-001 ×3, BR-002 ×3, BR-003 ×2, BR-004 ×3, BR-005 ×3, BR-009 ×2, BR-017 ×1) | 28 |
   | 3 | 13 (bỏ 16: BR-006 ×5, BR-007 ×2, BR-008 ×3, BR-010 "Nhiều việc…" + "Học viên không thuộc nhóm nào", BR-016 ×4) | 27 (bỏ BR-029 "Ngày quá hạn vẫn được xét thiếu check-in") |
   | 4 | 1 (bỏ 12: BR-010 "Học viên đã kết thúc coaching…", BR-011, BR-012 ×2, BR-013 ×3, BR-014 ×2, BR-015, NFR-001, NFR-003) | 27 |
   | 5 | 0 (bỏ NFR-002 — cần endpoint tiến độ) | 8 (bỏ 19: BR-018, BR-019 ×4, BR-020 ×4, BR-021 ×2, BR-023 ×4, BR-024, BR-025, BR-029 ×2) |
   | 6 | 0 | 0 (bỏ 8: BR-022 ×2, BR-026 ×3, BR-027 ×2, BR-028) |

   NFR-001 mang `@manual` ở Rule → filter `Category!=manual` không chạy, nhưng vẫn bỏ tag ở Task 4 (chủ NFR-001) để living doc sạch.
5. **"Hôm nay" của acceptance.** Đồng hồ scenario bắt đầu 01/11/2026 07:00 giờ VN (Chủ nhật). Step không nói "hôm nay là …" tính mọi ngày tương đối `DashboardApi.Today`. Step tiến độ cần một ngày tối thiểu gọi `ProgressApi.EnsureTodayAsync(date)` (tua tiến tới 00:00 giờ VN của ngày đó nếu đang sớm hơn).
6. **Học viên trong step dashboard.** Học viên tạo qua API là Chờ kích hoạt. Step F08 tạo học viên bằng `DashboardApi.StudentAsync(name)` = tạo + kích hoạt (`TrackingSeeder.ActivateAsync`), trừ câu nói rõ "chờ kích hoạt / chưa kích hoạt". "Học viên đó" = `PhaseApi.CurrentStudent`, chưa có thì `DashboardApi.DefaultStudent` = "Hoàng Minh Đức" (living doc BR-017 chỉ nêu tên học viên ở bước Then).
7. **Step binding — chủ sở hữu:** Task 2 `DashboardSteps`, Task 3 `DashboardTrackingSteps`, Task 4 `DashboardFilterSteps`, Task 5 `PhaseProgressSteps`, Task 6 `PhaseCompareSteps` (bảng ở từng task). Dùng lại binding có sẵn: `coach "…" đã đăng nhập`, `hôm nay là "…" theo giờ Việt Nam`, `học viên "…" có phase "…" đang chạy từ "…", N tuần` (PhaseLifecycleSteps.HasRunning), `học viên "…" đang tạm dừng coaching` (PhaseSteps.IsPaused), `học viên "…" đang coaching và chưa có phase nào` (PhaseCloneSteps.CoachingWithoutPhases).
8. **Fail tạm chấp nhận:** không có — scenario chưa làm được bị `@ignore`. Sau mỗi task backend, suite acceptance (filter `Category!=web&Category!=manual`) phải xanh.

---
### Task 1: Nền dữ liệu Tracking — Liquibase v0.11.0, entity tối thiểu, EF, repository đọc, `TrackingSeeder`, tag chờ living doc

**Files:**
- Create: `database/changelog/v0.11.0/changelog.xml`, `database/changelog/v0.11.0/0001-tracking.xml`, `database/changelog/v0.11.0/scripts/0001-tracking.sql`, `database/changelog/v0.11.0/rollback/0001-tracking.rollback.sql`
- Modify: `database/changelog/db.changelog-master.xml`
- Create: `backend/src/Coaching.Domain/Tracking/{SessionLog.cs, CheckIn.cs, WeeklyReview.cs, SessionMove.cs}`
- Create: `backend/src/Coaching.Infrastructure/Persistence/Configurations/{SessionLogConfiguration.cs, SetLogConfiguration.cs, CheckInConfiguration.cs, WeeklyReviewConfiguration.cs, SessionMoveConfiguration.cs}`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs` (4 DbSet), `backend/src/Coaching.Infrastructure/DependencyInjection.cs`
- Create: `backend/src/Coaching.Application/Tracking/ITrackingRepository.cs`, `backend/src/Coaching.Infrastructure/Tracking/TrackingRepository.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Tracking/TrackingEntityTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Tracking/TrackingRepositoryTests.cs`, `backend/tests/Coaching.Acceptance/Support/TrackingSeeder.cs`
- Modify: `features/theo-doi/dashboard/viec-can-xu-ly.feature` (46 dòng tag), `features/theo-doi/tien-do/tien-do-phase.feature` (28 dòng tag)

**Interfaces:**
- Consumes (có sẵn): `AggregateRoot<Guid>`, `Entity<Guid>`, `DomainException(code, message)`, `AppDbContext`, `IUnitOfWork`, `UniqueConstraintException`, `IPhaseRepository.GetAsync`, `Phase.CaptureContent/CreateVersion`, `PhaseAudit.EntityType/Details`, `AuditLogEntry`, `PhaseTransition`, `ApiFactory`, `StudentRequests.CreateAsync`, `PhaseRequests.CreateAsync/Command`, `ExerciseRequests.CreateAsync/UniqueName`, `AcceptanceContext.Host/Clock`.
- Produces:
  ```csharp
  // ── Domain/Tracking ──────────────────────────────────────────────────────────────────────────────
  public enum SessionLogStatus { Draft, Completed, Skipped }
  public sealed record SetEntry(Guid ExerciseId, string ExerciseName, decimal? Kg, int? Reps);
  public sealed class SessionLog : AggregateRoot<Guid>   // StudentId, PhaseId, Date, SessionName, Status, CreatedAt, UpdatedAt, Sets
  { public static SessionLog Record(Guid studentId, Guid phaseId, DateOnly date, string? sessionName, SessionLogStatus status,
        IReadOnlyList<SetEntry> sets, DateTimeOffset at); }
  public sealed class SetLog : Entity<Guid>              // Position, ExerciseId, ExerciseName, Kg, Reps
  public sealed record CheckInValues(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence, decimal? WaistCm);
  public sealed class CheckIn : AggregateRoot<Guid>      // StudentId, Date, 6 chỉ số, CreatedAt, UpdatedAt
  { public static CheckIn Record(Guid studentId, DateOnly date, CheckInValues values, DateTimeOffset at);
    public void Correct(CheckInValues values, DateTimeOffset at); }
  public enum WeeklyReviewStatus { Submitted, Viewed, Responded, NeedsMoreInfo }
  public sealed class WeeklyReview : AggregateRoot<Guid> // StudentId, PhaseId, WeekNumber, Status, SubmittedAt, RespondedAt
  { public static WeeklyReview Submit(Guid studentId, Guid phaseId, int weekNumber, DateTimeOffset at);
    public void MarkViewed(); public void Respond(DateTimeOffset at); public void RequestMoreInfo(DateTimeOffset at); public void Resubmit(DateTimeOffset at); }
  public sealed class SessionMove : AggregateRoot<Guid>  // PhaseId, FromDate, ToDate
  { public static SessionMove Create(Guid phaseId, DateOnly from, DateOnly to); }

  // ── Application/Tracking/ITrackingRepository.cs ─────────────────────────────────────────────────
  public interface ITrackingRepository
  {
      Task<IReadOnlyList<SessionLog>> ListLogsAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default);   // kèm Sets, theo Date
      Task<IReadOnlyList<CheckIn>> ListCheckInsAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default);
      Task<IReadOnlyList<SessionMove>> ListMovesAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default);
      Task<IReadOnlyList<WeeklyReview>> ListReviewsAsync(Guid studentId, CancellationToken ct = default);
  }
  // AppDbContext: DbSet SessionLogs, CheckIns, WeeklyReviews, SessionMoves

  // ── Acceptance/Support/TrackingSeeder.cs (Task 2–6 dùng) ─────────────────────────────────────────
  public sealed class TrackingSeeder(AcceptanceContext ctx)
  {
      public static DateTimeOffset Vn(DateOnly day, int hour = 20, int minute = 0);
      public Task ActivateAsync(Guid studentId);
      public Task CredentialsSentAsync(Guid studentId, DateTimeOffset at);
      public Task PausedFromAsync(Guid studentId, DateTimeOffset at);
      public Task CheckInAsync(Guid studentId, DateOnly date, CheckInValues values, DateTimeOffset? at = null);
      public Task CorrectCheckInAsync(Guid studentId, DateOnly date, CheckInValues values, DateTimeOffset at);
      public Task<int> CheckInCountAsync(Guid studentId, DateOnly date);
      public Task<IReadOnlyList<(DateOnly Date, decimal? WeightKg)>> WeightsAsync(Guid studentId);
      public Task LogAsync(Guid studentId, Guid phaseId, DateOnly date, string session, SessionLogStatus status,
          IReadOnlyList<SetEntry>? sets = null, DateTimeOffset? at = null);
      public Task<Guid> ReviewAsync(Guid studentId, Guid phaseId, int week, DateTimeOffset submittedAt);
      public Task ChangeReviewAsync(Guid reviewId, Action<WeeklyReview> change);
      public Task MoveAsync(Guid phaseId, DateOnly from, DateOnly to);
      public Task VersionAsync(Guid phaseId, DateOnly effectiveDate, Func<PhaseContent, PhaseContent> change);
      public Task PhaseAuditAsync(Guid phaseId, string action, PhaseTransition transition, DateTimeOffset at, Guid? actorUserId);
  }
  ```

**Owns:** `@ADR-f08-dashboard-tien-do-001`, `@ADR-f08-dashboard-tien-do-002`

- [x] **Step 1: Domain test entity Tracking (đỏ vì chưa có lớp)**

`backend/tests/Coaching.Domain.Tests/Tracking/TrackingEntityTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

public sealed class TrackingEntityTests
{
    private static readonly Guid Student = Guid.NewGuid();
    private static readonly Guid Phase = Guid.NewGuid();
    private static readonly Guid Exercise = Guid.NewGuid();
    private static readonly DateOnly Day = new(2026, 12, 6);
    private static readonly DateTimeOffset At = new(2026, 12, 6, 19, 0, 0, TimeSpan.FromHours(7));

    // @ADR-f08-dashboard-tien-do-001: nhật ký buổi giữ set theo thứ tự ghi; set được thiếu kg hoặc reps (spec §1)
    [Fact]
    public void ADR001_Session_log_keeps_sets_in_order_and_allows_a_missing_kg_or_reps()
    {
        var log = SessionLog.Record(Student, Phase, Day, " Pull ", SessionLogStatus.Draft,
            [
                new SetEntry(Exercise, "Lat pulldown", 20m, 10),
                new SetEntry(Exercise, "Lat pulldown", 26m, null),
                new SetEntry(Exercise, "Lat pulldown", null, 12),
            ], At);

        Assert.Equal("Pull", log.SessionName);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
        Assert.Equal(Day, log.Date);
        Assert.Equal(At, log.CreatedAt);
        Assert.Equal(At, log.UpdatedAt);
        Assert.Equal(new[] { 1, 2, 3 }, log.Sets.Select(s => s.Position));
        Assert.Equal(new decimal?[] { 20m, 26m, null }, log.Sets.Select(s => s.Kg));
        Assert.Equal(new int?[] { 10, null, 12 }, log.Sets.Select(s => s.Reps));
    }

    // @ADR-f08-dashboard-tien-do-001: kg ≥ 0, reps nguyên ≥ 0 (spec §1)
    [Theory]
    [InlineData(-1, 10, "set_log.kg_invalid")]
    [InlineData(20, -1, "set_log.reps_invalid")]
    public void ADR001_Negative_kg_or_reps_is_rejected(int kg, int reps, string code)
    {
        var error = Assert.Throws<DomainException>(() => SessionLog.Record(Student, Phase, Day, "Pull", SessionLogStatus.Completed,
            [new SetEntry(Exercise, "Lat pulldown", kg, reps)], At));

        Assert.Equal(code, error.Code);
    }

    // @ADR-f08-dashboard-tien-do-001: chỉ số check-in nào cũng được trống; sửa lại dời thời điểm thao tác (dùng cho BR-f08-dashboard-tien-do-016)
    [Fact]
    public void ADR001_Check_in_keeps_empty_values_and_a_correction_moves_updated_at()
    {
        var checkIn = CheckIn.Record(Student, Day, new CheckInValues(72.5m, null, null, null, null, null), At);
        var later = At.AddHours(14);

        checkIn.Correct(new CheckInValues(72.3m, 8000, null, null, null, null), later);

        Assert.Equal(72.3m, checkIn.WeightKg);
        Assert.Equal(8000, checkIn.Steps);
        Assert.Null(checkIn.SleepHours);
        Assert.Equal(At, checkIn.CreatedAt);
        Assert.Equal(later, checkIn.UpdatedAt);
    }

    // @ADR-f08-dashboard-tien-do-001: giá trị âm hoặc tuân thủ > 10 → checkin.value_invalid
    [Fact]
    public void ADR001_Negative_value_or_adherence_over_ten_is_rejected()
    {
        Assert.Equal("checkin.value_invalid", Assert.Throws<DomainException>(() =>
            CheckIn.Record(Student, Day, new CheckInValues(null, -1, null, null, null, null), At)).Code);
        Assert.Equal("checkin.value_invalid", Assert.Throws<DomainException>(() =>
            CheckIn.Record(Student, Day, new CheckInValues(null, null, null, null, 11, null), At)).Code);
    }

    // @ADR-f08-dashboard-tien-do-001: review Đã nộp → Đã xem → Đã phản hồi; Cần bổ sung → nộp lại về Đã nộp; tuần ≥ 1
    [Fact]
    public void ADR001_Weekly_review_moves_through_its_states()
    {
        var review = WeeklyReview.Submit(Student, Phase, 2, At);
        review.MarkViewed();
        review.Respond(At.AddHours(1));
        Assert.Equal(WeeklyReviewStatus.Responded, review.Status);
        Assert.Equal(At.AddHours(1), review.RespondedAt);

        var other = WeeklyReview.Submit(Student, Phase, 3, At);
        other.RequestMoreInfo(At.AddHours(1));
        other.Resubmit(At.AddHours(2));
        Assert.Equal(WeeklyReviewStatus.Submitted, other.Status);
        Assert.Equal(At.AddHours(2), other.SubmittedAt);

        Assert.Equal("review.transition_invalid", Assert.Throws<DomainException>(() => other.Resubmit(At)).Code);
        Assert.Equal("review.week_invalid", Assert.Throws<DomainException>(() => WeeklyReview.Submit(Student, Phase, 0, At)).Code);
    }

    // @ADR-f08-dashboard-tien-do-002: dời buổi = (phase, ngày gốc, ngày mới); hai ngày phải khác nhau
    [Fact]
    public void ADR002_A_move_links_two_different_days_of_a_phase()
    {
        var move = SessionMove.Create(Phase, new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 7));

        Assert.Equal(Phase, move.PhaseId);
        Assert.Equal(new DateOnly(2026, 12, 5), move.FromDate);
        Assert.Equal(new DateOnly(2026, 12, 7), move.ToDate);
        Assert.Equal("session_move.same_day", Assert.Throws<DomainException>(() => SessionMove.Create(Phase, Day, Day)).Code);
    }
}
```

- [x] **Step 2: Chạy test để thấy đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~TrackingEntityTests"`
Expected: FAIL biên dịch — `The type or namespace name 'Tracking' does not exist in the namespace 'Coaching.Domain'`.

- [x] **Step 3: Tạo 4 file entity Domain**

`backend/src/Coaching.Domain/Tracking/SessionLog.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-001: trạng thái nhật ký buổi (lưu chuỗi). Mọi trạng thái đều là "đã ghi" (spec OQ-02).</summary>
public enum SessionLogStatus
{
    Draft,
    Completed,
    Skipped,
}

/// <summary>Một set gửi vào nhật ký: bài thư viện (Id + tên chụp lúc ghi), kg ≥ 0, reps nguyên ≥ 0, được thiếu một trong hai.</summary>
public sealed record SetEntry(Guid ExerciseId, string ExerciseName, decimal? Kg, int? Reps);

/// <summary>
/// @ADR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-002: nhật ký một buổi — gắn ngày tập thực tế (mỗi phase mỗi ngày tối đa một nhật ký,
/// UX_SessionLogs_PhaseId_Date), không gắn Id buổi (Id buổi đổi giữa các phiên bản). F08 chỉ đọc; F12 thêm lệnh ghi/sửa.
/// </summary>
public sealed class SessionLog : AggregateRoot<Guid>
{
    public const int SessionNameMaxLength = 100;

    private readonly List<SetLog> _sets = [];

    public Guid StudentId { get; private set; }

    public Guid PhaseId { get; private set; }

    public DateOnly Date { get; private set; }

    public string SessionName { get; private set; } = default!;

    public SessionLogStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-016: thời điểm học viên ghi hoặc cập nhật nhật ký gần nhất.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<SetLog> Sets => _sets.OrderBy(s => s.Position).ToList();

    private SessionLog() { }

    private SessionLog(Guid id) : base(id) { }

    public static SessionLog Record(Guid studentId, Guid phaseId, DateOnly date, string? sessionName, SessionLogStatus status,
        IReadOnlyList<SetEntry> sets, DateTimeOffset at)
    {
        if (studentId == Guid.Empty || phaseId == Guid.Empty)
            throw new DomainException("session_log.owner_required", "Nhật ký buổi phải thuộc phase của một học viên.");
        var name = sessionName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > SessionNameMaxLength)
            throw new DomainException("session_log.name_invalid", $"Tên buổi bắt buộc, tối đa {SessionNameMaxLength} ký tự.");
        ArgumentNullException.ThrowIfNull(sets);

        // kiểm mọi set trước khi dựng nhật ký
        var rows = sets.Select((entry, index) => SetLog.Create(entry, index + 1)).ToList();
        var log = new SessionLog(Guid.CreateVersion7())
        {
            StudentId = studentId,
            PhaseId = phaseId,
            Date = date,
            SessionName = name,
            Status = status,
            CreatedAt = at,
            UpdatedAt = at,
        };
        log._sets.AddRange(rows);
        return log;
    }
}

/// <summary>@ADR-f08-dashboard-tien-do-001: một set của nhật ký (bảng SetLogs, xoá theo nhật ký).</summary>
public sealed class SetLog : Entity<Guid>
{
    public const int ExerciseNameMaxLength = 100;

    public int Position { get; private set; }

    /// <summary>Bài trong thư viện — so sánh tiến triển theo Id này (@BR-f08-dashboard-tien-do-022).</summary>
    public Guid ExerciseId { get; private set; }

    public string ExerciseName { get; private set; } = default!;

    public decimal? Kg { get; private set; }

    public int? Reps { get; private set; }

    private SetLog() { }

    private SetLog(Guid id) : base(id) { }

    internal static SetLog Create(SetEntry entry, int position)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var name = entry.ExerciseName?.Trim();
        if (entry.ExerciseId == Guid.Empty || string.IsNullOrEmpty(name) || name.Length > ExerciseNameMaxLength)
            throw new DomainException("set_log.exercise_required", "Set phải thuộc một bài trong thư viện.");
        if (entry.Kg is < 0m)
            throw new DomainException("set_log.kg_invalid", "Kg không được âm.");
        if (entry.Reps is < 0)
            throw new DomainException("set_log.reps_invalid", "Reps là số nguyên không âm.");
        return new SetLog(Guid.CreateVersion7())
        {
            Position = position,
            ExerciseId = entry.ExerciseId,
            ExerciseName = name,
            Kg = entry.Kg,
            Reps = entry.Reps,
        };
    }
}
```

`backend/src/Coaching.Domain/Tracking/CheckIn.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>Sáu chỉ số của một check-in ngày; chỉ số nào cũng được trống (spec §1).</summary>
public sealed record CheckInValues(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence,
    decimal? WaistCm);

/// <summary>
/// @ADR-f08-dashboard-tien-do-001: check-in một ngày của học viên (tối đa một mỗi ngày — UX_CheckIns_StudentId_Date). F08 chỉ đọc; F12 thêm
/// lệnh ghi. <see cref="Correct"/> có để dựng dữ liệu "sửa check-in ngày cũ" (@BR-f08-dashboard-tien-do-016).
/// </summary>
public sealed class CheckIn : AggregateRoot<Guid>
{
    public const byte AdherenceMax = 10;

    public Guid StudentId { get; private set; }

    public DateOnly Date { get; private set; }

    public decimal? WeightKg { get; private set; }

    public int? Steps { get; private set; }

    public decimal? SleepHours { get; private set; }

    public byte? TrainingAdherence { get; private set; }

    public byte? DietAdherence { get; private set; }

    public decimal? WaistCm { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-016: thời điểm học viên ghi hoặc sửa check-in gần nhất.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    private CheckIn() { }

    private CheckIn(Guid id) : base(id) { }

    public static CheckIn Record(Guid studentId, DateOnly date, CheckInValues values, DateTimeOffset at)
    {
        if (studentId == Guid.Empty)
            throw new DomainException("checkin.owner_required", "Check-in phải thuộc một học viên.");
        Check(values);
        var checkIn = new CheckIn(Guid.CreateVersion7()) { StudentId = studentId, Date = date, CreatedAt = at };
        checkIn.Apply(values, at);
        return checkIn;
    }

    public void Correct(CheckInValues values, DateTimeOffset at)
    {
        Check(values);
        Apply(values, at);
    }

    private void Apply(CheckInValues values, DateTimeOffset at)
    {
        WeightKg = values.WeightKg;
        Steps = values.Steps;
        SleepHours = values.SleepHours;
        TrainingAdherence = values.TrainingAdherence;
        DietAdherence = values.DietAdherence;
        WaistCm = values.WaistCm;
        UpdatedAt = at;
    }

    private static void Check(CheckInValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.WeightKg is < 0m || values.Steps is < 0 || values.SleepHours is < 0m || values.WaistCm is < 0m
            || values.TrainingAdherence is > AdherenceMax || values.DietAdherence is > AdherenceMax)
            throw new DomainException("checkin.value_invalid", "Giá trị check-in không hợp lệ.");
    }
}
```

`backend/src/Coaching.Domain/Tracking/WeeklyReview.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-001: trạng thái hiện tại của review tuần (lưu chuỗi). F09 thêm các bản nộp.</summary>
public enum WeeklyReviewStatus
{
    Submitted,
    Viewed,
    Responded,
    NeedsMoreInfo,
}

/// <summary>
/// @ADR-f08-dashboard-tien-do-001: review một tuần của phase — F08 đọc trạng thái hiện tại, thời điểm nộp (gần nhất) và thời điểm coach phản hồi.
/// Chuyển trạng thái có kiểm tra (CLAUDE.md: Draft → Submitted → Viewed → Responded, cộng NeedsMoreInfo); nộp lại đưa về Submitted.
/// </summary>
public sealed class WeeklyReview : AggregateRoot<Guid>
{
    public Guid StudentId { get; private set; }

    public Guid PhaseId { get; private set; }

    public int WeekNumber { get; private set; }

    public WeeklyReviewStatus Status { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-016: thời điểm học viên nộp (hoặc nộp lại) gần nhất.</summary>
    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-028: thời điểm coach phản hồi (hành động của coach).</summary>
    public DateTimeOffset? RespondedAt { get; private set; }

    private WeeklyReview() { }

    private WeeklyReview(Guid id) : base(id) { }

    public static WeeklyReview Submit(Guid studentId, Guid phaseId, int weekNumber, DateTimeOffset at)
    {
        if (studentId == Guid.Empty || phaseId == Guid.Empty)
            throw new DomainException("review.owner_required", "Review phải thuộc phase của một học viên.");
        if (weekNumber < 1)
            throw new DomainException("review.week_invalid", "Tuần của review bắt đầu từ 1.");
        return new WeeklyReview(Guid.CreateVersion7())
        {
            StudentId = studentId,
            PhaseId = phaseId,
            WeekNumber = weekNumber,
            Status = WeeklyReviewStatus.Submitted,
            SubmittedAt = at,
        };
    }

    public void MarkViewed()
    {
        if (Status == WeeklyReviewStatus.Viewed)
            return;
        Ensure(WeeklyReviewStatus.Submitted);
        Status = WeeklyReviewStatus.Viewed;
    }

    public void Respond(DateTimeOffset at)
    {
        Ensure(WeeklyReviewStatus.Submitted, WeeklyReviewStatus.Viewed);
        Status = WeeklyReviewStatus.Responded;
        RespondedAt = at;
    }

    public void RequestMoreInfo(DateTimeOffset at)
    {
        Ensure(WeeklyReviewStatus.Submitted, WeeklyReviewStatus.Viewed);
        Status = WeeklyReviewStatus.NeedsMoreInfo;
        RespondedAt = at;
    }

    public void Resubmit(DateTimeOffset at)
    {
        Ensure(WeeklyReviewStatus.NeedsMoreInfo);
        Status = WeeklyReviewStatus.Submitted;
        SubmittedAt = at;
    }

    private void Ensure(params WeeklyReviewStatus[] allowed)
    {
        if (!allowed.Contains(Status))
            throw new DomainException("review.transition_invalid", "Review không chuyển được sang trạng thái này.");
    }
}
```

`backend/src/Coaching.Domain/Tracking/SessionMove.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-002: học viên dời buổi dự kiến của <see cref="FromDate"/> sang <see cref="ToDate"/> (mỗi phase mỗi ngày gốc tối đa một
/// dòng — UX_SessionMoves_PhaseId_FromDate). Buổi dời vẫn là một buổi, được xét theo ngày mới. F11 thêm lệnh dời và kiểm "cùng tuần, ngày đích
/// chưa có buổi" (F11 BR-82).
/// </summary>
public sealed class SessionMove : AggregateRoot<Guid>
{
    public Guid PhaseId { get; private set; }

    public DateOnly FromDate { get; private set; }

    public DateOnly ToDate { get; private set; }

    private SessionMove() { }

    private SessionMove(Guid id) : base(id) { }

    public static SessionMove Create(Guid phaseId, DateOnly from, DateOnly to)
    {
        if (phaseId == Guid.Empty)
            throw new DomainException("session_move.phase_required", "Dời buổi phải thuộc một phase.");
        if (from == to)
            throw new DomainException("session_move.same_day", "Ngày mới phải khác ngày dự kiến.");
        return new SessionMove(Guid.CreateVersion7()) { PhaseId = phaseId, FromDate = from, ToDate = to };
    }
}
```

- [x] **Step 4: Chạy Domain test — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~TrackingEntityTests"`
Expected: PASS (7 test — Theory bung 2).

- [x] **Step 5: Liquibase v0.11.0**

`database/changelog/v0.11.0/changelog.xml`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<!-- v0.11.0 = F08 dữ liệu theo dõi tối thiểu. Thêm changeset mới TRƯỚC changeset tag. -->
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <include file="0001-tracking.xml" relativeToChangelogFile="true"/>

  <changeSet id="v0.11.0-tag" author="duc.hm4@kiotviet.com">
    <tagDatabase tag="v0.11.0"/>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.11.0/0001-tracking.xml`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <!-- @ADR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-002: 5 bảng dữ liệu học viên tối thiểu F08 đọc -->
  <changeSet id="v0.11.0-0001-tracking" author="duc.hm4@kiotviet.com">
    <comment>F08: nhật ký buổi + set, check-in ngày, review tuần, dời buổi — chỉ cột F08 đọc; F12/F09/F11 thêm cột bằng changeset mới</comment>
    <sqlFile path="scripts/0001-tracking.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO" stripComments="false"/>
    <rollback>
      <sqlFile path="rollback/0001-tracking.rollback.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO"/>
    </rollback>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.11.0/scripts/0001-tracking.sql`:

```sql
-- v0.11.0-0001: dữ liệu theo dõi tối thiểu (F08)
-- @ADR-f08-dashboard-tien-do-001: chỉ cột F08 đọc; F12 (nhật ký, check-in), F09 (review), F11 (dời buổi) thêm cột + lệnh ghi bằng changeset mới.
-- @ADR-f08-dashboard-tien-do-002: nhật ký gắn ngày tập thực tế — mỗi phase mỗi ngày tối đa một nhật ký; dời buổi là một dòng SessionMoves.
CREATE TABLE [SessionLogs] (
    [Id] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Date] date NOT NULL,
    [SessionName] nvarchar(100) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_SessionLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SessionLogs_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Students] ([Id]),
    CONSTRAINT [FK_SessionLogs_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]),
    CONSTRAINT [CK_SessionLogs_Status] CHECK ([Status] IN ('Draft', 'Completed', 'Skipped'))
);
GO
-- @ADR-f08-dashboard-tien-do-002: mỗi phase mỗi ngày tối đa một nhật ký (F12 không ghi trùng được)
CREATE UNIQUE INDEX [UX_SessionLogs_PhaseId_Date] ON [SessionLogs] ([PhaseId], [Date]);
GO
-- NFR-f08-dashboard-tien-do-001: dashboard đọc nhật ký hai ngày qua + hoạt động gần nhất theo học viên
CREATE INDEX [IX_SessionLogs_StudentId_Date] ON [SessionLogs] ([StudentId], [Date]) INCLUDE ([Status], [UpdatedAt]);
GO
CREATE TABLE [SetLogs] (
    [Id] uniqueidentifier NOT NULL,
    [SessionLogId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [ExerciseId] uniqueidentifier NOT NULL,
    [ExerciseName] nvarchar(100) NOT NULL,
    [Kg] decimal(6,2) NULL,
    [Reps] int NULL,
    CONSTRAINT [PK_SetLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SetLogs_SessionLogs_SessionLogId] FOREIGN KEY ([SessionLogId]) REFERENCES [SessionLogs] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_SetLogs_Exercises_ExerciseId] FOREIGN KEY ([ExerciseId]) REFERENCES [Exercises] ([Id]),
    CONSTRAINT [CK_SetLogs_Kg] CHECK ([Kg] IS NULL OR [Kg] >= 0),
    CONSTRAINT [CK_SetLogs_Reps] CHECK ([Reps] IS NULL OR [Reps] >= 0)
);
GO
CREATE INDEX [IX_SetLogs_SessionLogId] ON [SetLogs] ([SessionLogId]);
GO
CREATE TABLE [CheckIns] (
    [Id] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [Date] date NOT NULL,
    [WeightKg] decimal(5,2) NULL,
    [Steps] int NULL,
    [SleepHours] decimal(4,2) NULL,
    [TrainingAdherence] tinyint NULL,
    [DietAdherence] tinyint NULL,
    [WaistCm] decimal(5,2) NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_CheckIns] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CheckIns_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Students] ([Id])
);
GO
-- @ADR-f08-dashboard-tien-do-001 (F12 BR-75): một check-in mỗi ngày
CREATE UNIQUE INDEX [UX_CheckIns_StudentId_Date] ON [CheckIns] ([StudentId], [Date]) INCLUDE ([UpdatedAt]);
GO
CREATE TABLE [WeeklyReviews] (
    [Id] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [WeekNumber] int NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [SubmittedAt] datetimeoffset NOT NULL,
    [RespondedAt] datetimeoffset NULL,
    CONSTRAINT [PK_WeeklyReviews] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WeeklyReviews_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Students] ([Id]),
    CONSTRAINT [FK_WeeklyReviews_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]),
    CONSTRAINT [CK_WeeklyReviews_Status] CHECK ([Status] IN ('Submitted', 'Viewed', 'Responded', 'NeedsMoreInfo')),
    CONSTRAINT [CK_WeeklyReviews_WeekNumber] CHECK ([WeekNumber] >= 1)
);
GO
-- NFR-f08-dashboard-tien-do-001: dashboard đọc review Đã nộp theo học viên
CREATE INDEX [IX_WeeklyReviews_StudentId_Status] ON [WeeklyReviews] ([StudentId], [Status]) INCLUDE ([WeekNumber], [SubmittedAt]);
GO
CREATE TABLE [SessionMoves] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [FromDate] date NOT NULL,
    [ToDate] date NOT NULL,
    CONSTRAINT [PK_SessionMoves] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SessionMoves_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_SessionMoves_Dates] CHECK ([FromDate] <> [ToDate])
);
GO
-- @ADR-f08-dashboard-tien-do-002: mỗi buổi dự kiến (ngày gốc) dời tối đa một lần
CREATE UNIQUE INDEX [UX_SessionMoves_PhaseId_FromDate] ON [SessionMoves] ([PhaseId], [FromDate]);
GO
```

`database/changelog/v0.11.0/rollback/0001-tracking.rollback.sql`:

```sql
-- Rollback v0.11.0-0001: bỏ 5 bảng theo dõi (index và ràng buộc đi theo bảng; SetLogs trước SessionLogs vì FK)
DROP TABLE IF EXISTS [SetLogs];
GO
DROP TABLE IF EXISTS [SessionLogs];
GO
DROP TABLE IF EXISTS [CheckIns];
GO
DROP TABLE IF EXISTS [WeeklyReviews];
GO
DROP TABLE IF EXISTS [SessionMoves];
GO
```

Trong `database/changelog/db.changelog-master.xml`, ngay sau dòng `<include file="v0.10.0/changelog.xml" relativeToChangelogFile="true"/>` thêm:

```xml
  <include file="v0.11.0/changelog.xml" relativeToChangelogFile="true"/>
```

- [x] **Step 6: EF — 5 configuration + 4 DbSet**

`backend/src/Coaching.Infrastructure/Persistence/Configurations/SessionLogConfiguration.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-002: bảng SessionLogs (Liquibase v0.11.0-0001 — index/CHECK do Liquibase quản).</summary>
internal sealed class SessionLogConfiguration : IEntityTypeConfiguration<SessionLog>
{
    public void Configure(EntityTypeBuilder<SessionLog> builder)
    {
        builder.ToTable("SessionLogs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Date).IsRequired();
        builder.Property(l => l.SessionName).HasMaxLength(SessionLog.SessionNameMaxLength).IsRequired();
        builder.Property(l => l.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.UpdatedAt).IsRequired();
        builder.HasOne<Student>().WithMany().HasForeignKey(l => l.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Phase>().WithMany().HasForeignKey(l => l.PhaseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(l => l.Sets).WithOne().HasForeignKey("SessionLogId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(l => l.Sets).UsePropertyAccessMode(PropertyAccessMode.Field); // field _sets
        builder.Ignore(l => l.DomainEvents);
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/SetLogConfiguration.cs`:

```csharp
using Coaching.Domain.Exercises;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-001: bảng SetLogs — FK bóng SessionLogId (xoá theo nhật ký), FK bài thư viện (không xoá theo).</summary>
internal sealed class SetLogConfiguration : IEntityTypeConfiguration<SetLog>
{
    public void Configure(EntityTypeBuilder<SetLog> builder)
    {
        builder.ToTable("SetLogs");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Position).IsRequired();
        builder.Property(s => s.ExerciseId).IsRequired();
        builder.Property(s => s.ExerciseName).HasMaxLength(SetLog.ExerciseNameMaxLength).IsRequired();
        builder.Property(s => s.Kg).HasPrecision(6, 2);
        builder.Property(s => s.Reps);
        builder.HasOne<Exercise>().WithMany().HasForeignKey(s => s.ExerciseId).OnDelete(DeleteBehavior.Restrict);
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/CheckInConfiguration.cs`:

```csharp
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-001: bảng CheckIns (UX_CheckIns_StudentId_Date do Liquibase quản).</summary>
internal sealed class CheckInConfiguration : IEntityTypeConfiguration<CheckIn>
{
    public void Configure(EntityTypeBuilder<CheckIn> builder)
    {
        builder.ToTable("CheckIns");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Date).IsRequired();
        builder.Property(c => c.WeightKg).HasPrecision(5, 2);
        builder.Property(c => c.Steps);
        builder.Property(c => c.SleepHours).HasPrecision(4, 2);
        builder.Property(c => c.TrainingAdherence).HasColumnType("tinyint");
        builder.Property(c => c.DietAdherence).HasColumnType("tinyint");
        builder.Property(c => c.WaistCm).HasPrecision(5, 2);
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.UpdatedAt).IsRequired();
        builder.HasOne<Student>().WithMany().HasForeignKey(c => c.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(c => c.DomainEvents);
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/WeeklyReviewConfiguration.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-001: bảng WeeklyReviews — trạng thái hiện tại, thời điểm nộp và phản hồi.</summary>
internal sealed class WeeklyReviewConfiguration : IEntityTypeConfiguration<WeeklyReview>
{
    public void Configure(EntityTypeBuilder<WeeklyReview> builder)
    {
        builder.ToTable("WeeklyReviews");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.WeekNumber).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.SubmittedAt).IsRequired();
        builder.Property(r => r.RespondedAt);
        builder.HasOne<Student>().WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Phase>().WithMany().HasForeignKey(r => r.PhaseId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(r => r.DomainEvents);
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/SessionMoveConfiguration.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f08-dashboard-tien-do-002: bảng SessionMoves (xoá theo phase; UX_SessionMoves_PhaseId_FromDate do Liquibase quản).</summary>
internal sealed class SessionMoveConfiguration : IEntityTypeConfiguration<SessionMove>
{
    public void Configure(EntityTypeBuilder<SessionMove> builder)
    {
        builder.ToTable("SessionMoves");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.FromDate).IsRequired();
        builder.Property(m => m.ToDate).IsRequired();
        builder.HasOne<Phase>().WithMany().HasForeignKey(m => m.PhaseId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(m => m.DomainEvents);
    }
}
```

Trong `backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs`: thêm `using Coaching.Domain.Tracking;` và ngay sau dòng `public DbSet<Phase> Phases => Set<Phase>();` thêm:

```csharp

    // @ADR-f08-dashboard-tien-do-001: dữ liệu theo dõi tối thiểu (F08 đọc; F12/F09/F11 ghi)
    public DbSet<SessionLog> SessionLogs => Set<SessionLog>();

    public DbSet<CheckIn> CheckIns => Set<CheckIn>();

    public DbSet<WeeklyReview> WeeklyReviews => Set<WeeklyReview>();

    public DbSet<SessionMove> SessionMoves => Set<SessionMove>();
```

- [x] **Step 7: `ITrackingRepository` + `TrackingRepository` + DI**

`backend/src/Coaching.Application/Tracking/ITrackingRepository.cs`:

```csharp
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-001: đọc dữ liệu theo dõi của MỘT học viên (tiến độ, hoạt động). Không kiểm quyền — handler kiểm học viên / phase
/// thuộc coach trước khi gọi (NFR-f08-dashboard-tien-do-002). Chỉ đọc (không theo dõi thay đổi).
/// </summary>
public interface ITrackingRepository
{
    /// <summary>Nhật ký (kèm set) của các phase, theo ngày.</summary>
    Task<IReadOnlyList<SessionLog>> ListLogsAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default);

    /// <summary>Check-in của học viên có ngày trong [<paramref name="from"/>, <paramref name="to"/>], theo ngày.</summary>
    Task<IReadOnlyList<CheckIn>> ListCheckInsAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default);

    Task<IReadOnlyList<SessionMove>> ListMovesAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default);

    /// <summary>Mọi review của học viên, theo thời điểm nộp.</summary>
    Task<IReadOnlyList<WeeklyReview>> ListReviewsAsync(Guid studentId, CancellationToken ct = default);
}
```

`backend/src/Coaching.Infrastructure/Tracking/TrackingRepository.cs`:

```csharp
using Coaching.Application.Tracking;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-001: đọc theo dõi của một học viên — index (PhaseId, Date), (StudentId, Date), (StudentId, Status).</summary>
internal sealed class TrackingRepository(AppDbContext db) : ITrackingRepository
{
    public async Task<IReadOnlyList<SessionLog>> ListLogsAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default) =>
        await db.SessionLogs.AsNoTracking()
            .Include(l => l.Sets)
            .Where(l => phaseIds.Contains(l.PhaseId))
            .OrderBy(l => l.Date).ThenBy(l => l.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CheckIn>> ListCheckInsAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.CheckIns.AsNoTracking()
            .Where(c => c.StudentId == studentId && c.Date >= from && c.Date <= to)
            .OrderBy(c => c.Date)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SessionMove>> ListMovesAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default) =>
        await db.SessionMoves.AsNoTracking()
            .Where(m => phaseIds.Contains(m.PhaseId))
            .OrderBy(m => m.FromDate)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<WeeklyReview>> ListReviewsAsync(Guid studentId, CancellationToken ct = default) =>
        await db.WeeklyReviews.AsNoTracking()
            .Where(r => r.StudentId == studentId)
            .OrderBy(r => r.SubmittedAt).ThenBy(r => r.Id)
            .ToListAsync(ct);
}
```

Trong `backend/src/Coaching.Infrastructure/DependencyInjection.cs`: thêm `using Coaching.Application.Tracking;` và `using Coaching.Infrastructure.Tracking;`, rồi ngay sau dòng `services.AddScoped<IPhaseRepository, PhaseRepository>(); // @ADR-f05a-phase-buoi-tap-001` thêm:

```csharp
        services.AddScoped<ITrackingRepository, TrackingRepository>(); // @ADR-f08-dashboard-tien-do-001
```

- [x] **Step 8: Integration test — schema, đọc, unique index**

`backend/tests/Coaching.Api.IntegrationTests/Tracking/TrackingRepositoryTests.cs`:

```csharp
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Tracking;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Tracking;

[Collection(ApiCollection.Name)]
public sealed class TrackingRepositoryTests(ApiFactory factory)
{
    private static readonly DateOnly Day = new(2026, 12, 6);
    private static readonly DateTimeOffset At = new(2026, 12, 6, 19, 0, 0, TimeSpan.FromHours(7));

    private async Task<(Guid StudentId, Guid PhaseId, Guid ExerciseId)> SeedOwnersAsync()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Tracking");
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 2", new DateOnly(2030, 1, 7)));
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Lat pulldown"));
        return (student.Id, phase.Id, exercise.Id);
    }

    // @ADR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-002: 5 bảng v0.11.0 lưu và đọc lại đúng qua ITrackingRepository
    [Fact]
    public async Task ADR001_Tracking_rows_round_trip_through_the_repository()
    {
        var (studentId, phaseId, exerciseId) = await SeedOwnersAsync();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.SessionLogs.Add(SessionLog.Record(studentId, phaseId, Day, "Pull", SessionLogStatus.Completed,
                [new SetEntry(exerciseId, "Lat pulldown", 20m, 10), new SetEntry(exerciseId, "Lat pulldown", 22.5m, null)], At));
            db.CheckIns.Add(CheckIn.Record(studentId, Day, new CheckInValues(72.5m, 0, 7.25m, 8, 9, null), At));
            db.WeeklyReviews.Add(WeeklyReview.Submit(studentId, phaseId, 2, At));
            db.SessionMoves.Add(SessionMove.Create(phaseId, Day, Day.AddDays(1)));
            await db.SaveChangesAsync();
        }

        await using var read = factory.Services.CreateAsyncScope();
        var tracking = read.ServiceProvider.GetRequiredService<ITrackingRepository>();
        var log = Assert.Single(await tracking.ListLogsAsync([phaseId]));
        Assert.Equal(("Pull", SessionLogStatus.Completed, Day), (log.SessionName, log.Status, log.Date));
        Assert.Equal(new decimal?[] { 20m, 22.5m }, log.Sets.Select(s => s.Kg));
        Assert.Equal(new int?[] { 10, null }, log.Sets.Select(s => s.Reps));
        var checkIn = Assert.Single(await tracking.ListCheckInsAsync(studentId, Day, Day));
        Assert.Equal(72.5m, checkIn.WeightKg);
        Assert.Equal(0, checkIn.Steps);
        Assert.Equal(7.25m, checkIn.SleepHours);
        Assert.Equal(At, checkIn.UpdatedAt);
        Assert.Empty(await tracking.ListCheckInsAsync(studentId, Day.AddDays(1), Day.AddDays(3)));
        var review = Assert.Single(await tracking.ListReviewsAsync(studentId));
        Assert.Equal((2, WeeklyReviewStatus.Submitted), (review.WeekNumber, review.Status));
        var move = Assert.Single(await tracking.ListMovesAsync([phaseId]));
        Assert.Equal((Day, Day.AddDays(1)), (move.FromDate, move.ToDate));
    }

    // @ADR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-002: một check-in mỗi ngày, một nhật ký mỗi phase mỗi ngày — DB chặn trùng
    [Fact]
    public async Task ADR002_Database_rejects_a_second_check_in_or_log_on_the_same_day()
    {
        var (studentId, phaseId, _) = await SeedOwnersAsync();
        await using (var first = factory.Services.CreateAsyncScope())
        {
            var db = first.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CheckIns.Add(CheckIn.Record(studentId, Day, new CheckInValues(72.5m, null, null, null, null, null), At));
            db.SessionLogs.Add(SessionLog.Record(studentId, phaseId, Day, "Pull", SessionLogStatus.Draft, [], At));
            await db.SaveChangesAsync();
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CheckIns.Add(CheckIn.Record(studentId, Day, new CheckInValues(72.4m, null, null, null, null, null), At));
            await Assert.ThrowsAsync<UniqueConstraintException>(() => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.SessionLogs.Add(SessionLog.Record(studentId, phaseId, Day, "Push", SessionLogStatus.Draft, [], At));
            await Assert.ThrowsAsync<UniqueConstraintException>(() => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());
        }
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~TrackingRepositoryTests"`
Expected: PASS (2 test). Nếu FAIL "Invalid object name 'SessionLogs'" → kiểm include v0.11.0 trong `db.changelog-master.xml` (DatabaseFixture chạy Liquibase vào database mẫu).

- [x] **Step 9: Acceptance — `TrackingSeeder`**

`backend/tests/Coaching.Acceptance/Support/TrackingSeeder.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Audit;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// @ADR-f08-dashboard-tien-do-001: dựng dữ liệu phía học viên (nhật ký, check-in, review, dời buổi) và trạng thái tài khoản / lịch sử bằng cách ghi
/// thẳng DB qua AppDbContext của host — F12/F09/F11 chưa có API ghi. Giống PhaseStateSeeder: KHÔNG gọi API, không kích hoạt "tính lại khi đọc".
/// </summary>
public sealed class TrackingSeeder(AcceptanceContext ctx)
{
    /// <summary>Thời điểm giờ Việt Nam của một ngày (mặc định 20:00 — giờ học viên hay check-in buổi tối).</summary>
    public static DateTimeOffset Vn(DateOnly day, int hour = 20, int minute = 0) =>
        new(day.ToDateTime(new TimeOnly(hour, minute)), StepText.VietnamOffset);

    /// <summary>Tài khoản Đã kích hoạt (học viên tạo qua API là Chờ kích hoạt).</summary>
    public async Task ActivateAsync(Guid studentId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = ctx.Clock.GetUtcNow();
        var rows = await db.Students.Where(s => s.Id == studentId).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.AccountStatus, AccountStatus.Activated)
            .SetProperty(x => x.ActivatedAt, now));
        Assert.Equal(1, rows);
    }

    /// <summary>@BR-f08-dashboard-tien-do-016: lần gửi thông tin đăng nhập gần nhất.</summary>
    public async Task CredentialsSentAsync(Guid studentId, DateTimeOffset at)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Students.Where(s => s.Id == studentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CredentialsSentAt, at));
        Assert.Equal(1, rows);
    }

    /// <summary>@BR-f08-dashboard-tien-do-017: dời dòng "→ Tạm dừng" mới nhất của lịch sử coaching về <paramref name="at"/>.</summary>
    public async Task PausedFromAsync(Guid studentId, DateTimeOffset at)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [StudentCoachingStatusChanges] SET [At] = {at} WHERE [Id] = (SELECT TOP 1 [Id] FROM [StudentCoachingStatusChanges] WHERE [StudentId] = {studentId} AND [ToStatus] = 'Paused' ORDER BY [At] DESC)");
        Assert.Equal(1, rows);
    }

    public async Task CheckInAsync(Guid studentId, DateOnly date, CheckInValues values, DateTimeOffset? at = null)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CheckIns.Add(CheckIn.Record(studentId, date, values, at ?? Vn(date)));
        await db.SaveChangesAsync();
    }

    /// <summary>@BR-f08-dashboard-tien-do-016: học viên sửa check-in của <paramref name="date"/> lúc <paramref name="at"/>.</summary>
    public async Task CorrectCheckInAsync(Guid studentId, DateOnly date, CheckInValues values, DateTimeOffset at)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var checkIn = await db.CheckIns.SingleAsync(c => c.StudentId == studentId && c.Date == date);
        checkIn.Correct(values, at);
        await db.SaveChangesAsync();
    }

    public async Task<int> CheckInCountAsync(Guid studentId, DateOnly date)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.CheckIns.CountAsync(c => c.StudentId == studentId && c.Date == date);
    }

    /// <summary>Mọi check-in của học viên (ngày, cân nặng) theo ngày — bước Then tự tính kỳ vọng từ DB.</summary>
    public async Task<IReadOnlyList<(DateOnly Date, decimal? WeightKg)>> WeightsAsync(Guid studentId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.CheckIns.AsNoTracking().Where(c => c.StudentId == studentId).OrderBy(c => c.Date)
            .Select(c => new { c.Date, c.WeightKg }).ToListAsync();
        return rows.Select(r => (r.Date, r.WeightKg)).ToList();
    }

    public async Task LogAsync(Guid studentId, Guid phaseId, DateOnly date, string session, SessionLogStatus status,
        IReadOnlyList<SetEntry>? sets = null, DateTimeOffset? at = null)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.SessionLogs.Add(SessionLog.Record(studentId, phaseId, date, session, status, sets ?? [], at ?? Vn(date, 19)));
        await db.SaveChangesAsync();
    }

    public async Task<Guid> ReviewAsync(Guid studentId, Guid phaseId, int week, DateTimeOffset submittedAt)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var review = WeeklyReview.Submit(studentId, phaseId, week, submittedAt);
        db.WeeklyReviews.Add(review);
        await db.SaveChangesAsync();
        return review.Id;
    }

    /// <summary>Đổi trạng thái review bằng method nghiệp vụ (MarkViewed / Respond / RequestMoreInfo / Resubmit).</summary>
    public async Task ChangeReviewAsync(Guid reviewId, Action<WeeklyReview> change)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        change(await db.WeeklyReviews.SingleAsync(r => r.Id == reviewId));
        await db.SaveChangesAsync();
    }

    public async Task MoveAsync(Guid phaseId, DateOnly from, DateOnly to)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.SessionMoves.Add(SessionMove.Create(phaseId, from, to));
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Phiên bản hiệu lực <paramref name="effectiveDate"/> của phase Đang chạy (dựng bằng PhaseStateSeeder — chưa có phiên bản): gọi
    /// Phase.CreateVersion với "hôm nay" = ngày hiệu lực → lần đầu sinh Bản 1 (nội dung hiện tại, hiệu lực ngày bắt đầu — OQ-T3 của F06b) rồi Bản mới
    /// áp dụng ngay. Không ghi lịch sử phase.
    /// </summary>
    public async Task VersionAsync(Guid phaseId, DateOnly effectiveDate, Func<PhaseContent, PhaseContent> change)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var phase = await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phaseId}.");
        phase.CreateVersion(change(phase.CaptureContent()), effectiveDate, "Kịch bản F08", effectiveDate, Guid.NewGuid(), Vn(effectiveDate, 0));
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    /// <summary>@BR-f08-dashboard-tien-do-028: một dòng lịch sử phase (AuditLogs) — actor null = Hệ thống.</summary>
    public async Task PhaseAuditAsync(Guid phaseId, string action, PhaseTransition transition, DateTimeOffset at, Guid? actorUserId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AuditLogs.Add(new AuditLogEntry
        {
            OccurredAt = at,
            ActorUserId = actorUserId,
            Action = action,
            EntityType = PhaseAudit.EntityType,
            EntityId = phaseId.ToString(),
            Details = PhaseAudit.Details(transition),
        });
        await db.SaveChangesAsync();
    }
}
```

Run: `dotnet build backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj`
Expected: Build succeeded, 0 warning.

- [x] **Step 10: Gắn tag chờ cho 74 scenario của living doc**

Chạy (Git Bash, file LF):

```bash
perl -0pi -e 's/^(    Scenario(?: Outline)?:)/    \@ignore \@chua-lam-f08\n$1/mg' features/theo-doi/dashboard/viec-can-xu-ly.feature features/theo-doi/tien-do/tien-do-phase.feature
grep -c "@chua-lam-f08" features/theo-doi/dashboard/viec-can-xu-ly.feature features/theo-doi/tien-do/tien-do-phase.feature
git diff --stat features/theo-doi
```

Expected: `viec-can-xu-ly.feature:46`, `tien-do-phase.feature:28`; diff chỉ có dòng thêm (`46 insertions(+)` và `28 insertions(+)`), không dòng nào bị xoá.

- [x] **Step 11: Chạy lại suite để chứng minh không vỡ gì**

Dừng docker compose nếu đang chạy, rồi lần lượt:

```bash
dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj
dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Tracking|FullyQualifiedName~PhaseVersion|FullyQualifiedName~Architecture"
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
```

Expected: cả ba PASS; acceptance báo các test của hai file F08 là Skipped (74 scenario, Outline bung thêm dòng), không test nào Failed.

- [x] **Step 12: Commit**

```bash
git add database/changelog/v0.11.0 database/changelog/db.changelog-master.xml backend/src/Coaching.Domain/Tracking backend/src/Coaching.Infrastructure/Persistence/Configurations/SessionLogConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/SetLogConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/CheckInConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/WeeklyReviewConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/SessionMoveConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs backend/src/Coaching.Infrastructure/Tracking backend/src/Coaching.Infrastructure/DependencyInjection.cs backend/src/Coaching.Application/Tracking backend/tests/Coaching.Domain.Tests/Tracking backend/tests/Coaching.Api.IntegrationTests/Tracking backend/tests/Coaching.Acceptance/Support/TrackingSeeder.cs features/theo-doi
git commit -m "$(cat <<'EOF'
feat(tracking): F08 T1 nền dữ liệu Tracking (Liquibase v0.11.0, entity, repository, seeder), tag chờ living doc

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---
### Task 2: Dashboard — nhóm việc dựa trên phase, vị trí phase, `GET /api/admin/dashboard`

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/{DashboardSnapshot.cs, CoachTask.cs, CoachTaskRules.cs}`
- Create: `backend/src/Coaching.Application/Tracking/{IDashboardSnapshotReader.cs, TrackingDtos.cs, DashboardViews.cs}`, `backend/src/Coaching.Application/Tracking/Queries/GetDashboard.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`
- Create: `backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs`; Modify: `backend/src/Coaching.Infrastructure/DependencyInjection.cs`
- Create: `backend/src/Coaching.Api/Controllers/Admin/DashboardController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Tracking/{TrackingFixtures.cs, CoachTaskRulesPhaseTests.cs}`, `backend/tests/Coaching.Api.IntegrationTests/Tracking/{DashboardRequests.cs, DashboardApiTests.cs}`, `backend/tests/Coaching.Acceptance/Support/{DashboardApi.cs, DashboardText.cs}`, `backend/tests/Coaching.Acceptance/Steps/DashboardSteps.cs`
- Modify: `features/theo-doi/dashboard/viec-can-xu-ly.feature` (bỏ 17 dòng tag)

**Interfaces:**
- Consumes: Task 1 — `TrackingSeeder` (`ActivateAsync`, `PausedFromAsync`, `Vn`); có sẵn — `PhaseCalendar.EndDate`, `PhaseStatus`, `CoachingStatus`, `AccountStatus`, `CheckInMetric`, `CheckInMetrics.Order/Default`, `CurrentCoach`, `IClock`, `StudentErrors.CoachNotFound`, `Result<T>`, `ToActionResult`, `AdminControllerBase`, `PhaseLifecycleApi.SeedRunningAsync/SeedScheduledAsync/SeedEndedAsync/CreateDraftAsync/TryUnscheduleAsync/FullSessions/SafeStart`, `PhaseStateSeeder.SetStartAsync/RunningAsync/EndedAsync/ScheduledAsync`, `PhaseApi.CreateOkAsync/TrySaveAsync/IdOf/ListAsync/GetAsync/CurrentStudent`, `PlanExerciseApi.EnsureExerciseAsync/NewRow`, `PhaseSessionApi.NewSession`, `StudentApi.EnsureAsync/TryChangeStatusAsync/Ids/AdminToken`.
- Produces:
  ```csharp
  // ── Domain/Tracking/DashboardSnapshot.cs ────────────────────────────────────────────────────────
  public sealed record PhaseSnapshot(Guid Id, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn) { public DateOnly EndDate { get; } }
  public enum StudentActionKind { ReviewSubmitted, CheckIn, SessionLogged, CredentialsSent }
  public sealed record StudentAction(StudentActionKind Kind, DateTimeOffset At, int? Week = null, string? Session = null);
  public sealed record StudentSnapshot { required Id, FullName, Email, SearchKey, CoachingStatus, AccountStatus; PausedSince; Phases; CredentialsSentAt }
  // ── Domain/Tracking/CoachTask.cs ────────────────────────────────────────────────────────────────
  public enum CoachTaskKind { Review, Overdue, MissingCheckIn, MissingLog, Ending, NoNext, NoPhase, Pending }
  public enum CoachTaskGroup { Review, Overdue, Missing, Ending, NoNext, Pending }
  public sealed record CoachTask(CoachTaskKind Kind, IReadOnlyList<int>? Weeks = null, int? Days = null, int? Sessions = null, PhaseSnapshot? NextPhase = null) { public CoachTaskGroup Group { get; } }
  public enum PositionKind { Week, LastWeek, StartsOn, Overdue, Paused, None }
  public sealed record PhasePosition(PositionKind Kind, int? Week = null, int? Weeks = null, DateOnly? From = null, DateOnly? To = null, DateOnly? Date = null, int? Days = null);
  public sealed record StudentTasks(PhaseSnapshot? CurrentPhase, PhasePosition Position, IReadOnlyList<CoachTask> Tasks, StudentAction? LastActivity);
  // ── Domain/Tracking/CoachTaskRules.cs ───────────────────────────────────────────────────────────
  public static class CoachTaskRules
  {
      public const int EndingWindowDays = 7;
      public static StudentTasks Evaluate(StudentSnapshot student, DateOnly today);
      public static PhaseSnapshot? CurrentPhase(IReadOnlyList<PhaseSnapshot> phases);
      public static PhaseSnapshot? NextAfter(IReadOnlyList<PhaseSnapshot> phases, PhaseSnapshot running);
      public static PhasePosition PositionOf(StudentSnapshot student, PhaseSnapshot? current, DateOnly today);
  }
  // ── Application/Tracking ────────────────────────────────────────────────────────────────────────
  public interface IDashboardSnapshotReader { Task<IReadOnlyList<StudentSnapshot>> ReadAsync(Guid coachId, DateOnly today, CancellationToken ct = default); }
  public sealed record DashboardQuery(string? Q, string? Status, string? Phase, string? Group);
  public sealed class GetDashboardHandler(CurrentCoach currentCoach, IDashboardSnapshotReader reader, IClock clock)
  { public Task<Result<DashboardDto>> HandleAsync(DashboardQuery query, CancellationToken ct = default); }
  // DTO: DashboardDto(Today, Groups, Rows), DashboardGroupDto(Key, Count), DashboardRowDto(StudentId, FullName, Email, Status, CoachingStatus,
  //   AccountStatus, Phase, Position, Tasks, LastActivity), DashboardPhaseDto(Id, Name, Status, StartDate, EndDate, Week, Weeks),
  //   PhasePositionDto(Kind, Week, Weeks, From, To, Date, Days), CoachTaskDto(Kind, Weeks, Days, Sessions, NextPhase), NextPhaseDto(Name, Status),
  //   LastActivityDto(Kind, Week, Session, At)
  public static class DashboardViews
  {
      public static readonly IReadOnlyList<string> GroupKeys;            // all, review, overdue, missing, ending, noNext, pending
      public static string GroupKey(CoachTaskGroup group);
      public static string StatusOf(StudentSnapshot student);            // ended | paused | pending | active
      public static IReadOnlyList<DashboardGroupDto> Groups(IReadOnlyCollection<StudentTasks> rows);
      public static IReadOnlyList<DashboardRowDto> Rows(IEnumerable<(StudentSnapshot Student, StudentTasks Tasks)> rows);
  }
  // Api: GET /api/admin/dashboard?q=&status=&phase=&group= → 200 DashboardDto (AdminOnly)
  // Acceptance: DashboardApi (Url, DefaultStudent, Last, RunningPhases, Reviews, Today, ThatStudent, ViewAsync, Row, RowOf, StudentAsync, DraftAsync,
  //   RunningAsync, EndedAsync, FullWeek, QuietSessions), DashboardText (Groups, GroupOf, Task, Tasks, Position, Activity, DayMonth)
  ```

**Owns:** `@BR-f08-dashboard-tien-do-001`, `@BR-f08-dashboard-tien-do-002`, `@BR-f08-dashboard-tien-do-003`, `@BR-f08-dashboard-tien-do-004`, `@BR-f08-dashboard-tien-do-005`, `@BR-f08-dashboard-tien-do-009`, `@BR-f08-dashboard-tien-do-010`, `@BR-f08-dashboard-tien-do-017` | `@ADR-f08-dashboard-tien-do-004`, `@ADR-f08-dashboard-tien-do-006`

**Lệch / Giả định:**
- Trạng thái học viên trên một dòng (badge + bộ lọc BR-012) gộp hai trạng thái: Đã kết thúc coaching → `ended`; Tạm dừng → `paused`; còn lại tài khoản chưa kích hoạt → `pending`; còn lại `active` (prototype chỉ có một badge mỗi dòng). Học viên vừa Tạm dừng vừa chưa kích hoạt hiện "Tạm dừng" nhưng vẫn có việc "Chưa kích hoạt tài khoản" (BR-009).
- Thứ tự dòng (spec không nêu): việc ưu tiên cao nhất trước (theo BR-010), học viên không có việc cuối; cùng mức theo `SearchKey` (tên không dấu).
- "Phase kế tiếp sau phase đang chạy" = Nháp/Đã lên lịch có ngày bắt đầu > ngày bắt đầu của phase đang chạy, sớm nhất (cùng ngày → theo tên).

- [x] **Step 1: Domain fixture + test nhóm việc dựa trên phase (đỏ)**

`backend/tests/Coaching.Domain.Tests/Tracking/TrackingFixtures.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>F08: snapshot học viên / phase dựng tay cho test quy tắc thuần (Task 2 tạo; Task 3, 5 thêm).</summary>
internal static class TrackingFixtures
{
    public static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    public static PhaseSnapshot Running(DateOnly start, int weeks = 4, string name = "Phase 2") =>
        new(Guid.NewGuid(), name, PhaseStatus.Running, start, weeks, null);

    public static PhaseSnapshot Scheduled(DateOnly start, string name = "Phase 3", int weeks = 4) =>
        new(Guid.NewGuid(), name, PhaseStatus.Scheduled, start, weeks, null);

    public static PhaseSnapshot Draft(DateOnly start, string name = "Phase 3", int weeks = 4) =>
        new(Guid.NewGuid(), name, PhaseStatus.Draft, start, weeks, null);

    public static PhaseSnapshot Ended(DateOnly start, DateOnly endedOn, string name = "Phase 1", int weeks = 4) =>
        new(Guid.NewGuid(), name, PhaseStatus.Ended, start, weeks, endedOn);

    public static StudentSnapshot Student(IReadOnlyList<PhaseSnapshot>? phases = null, CoachingStatus coaching = CoachingStatus.Active,
        AccountStatus account = AccountStatus.Activated, DateOnly? pausedSince = null, string fullName = "Hoàng Minh Đức",
        string email = "hmd@gmail.com") =>
        new()
        {
            Id = Guid.NewGuid(),
            FullName = fullName,
            Email = email,
            SearchKey = SearchText.Normalize($"{fullName} {email}"),
            CoachingStatus = coaching,
            AccountStatus = account,
            PausedSince = pausedSince,
            Phases = phases ?? [],
        };

    public static IReadOnlyList<CoachTaskKind> Kinds(StudentTasks tasks) => tasks.Tasks.Select(t => t.Kind).ToList();
}
```

`backend/tests/Coaching.Domain.Tests/Tracking/CoachTaskRulesPhaseTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>"Hôm nay" 07/12/2026 (thứ Hai) trừ khi test nói khác.</summary>
public sealed class CoachTaskRulesPhaseTests
{
    private static readonly DateOnly Today = D(12, 7);

    // @BR-f08-dashboard-tien-do-001: còn 0…7 ngày tới ngày kết thúc dự kiến → Sắp hết phase
    [Theory]
    [InlineData(11, 17, 4, true)]  // kết thúc 14/12 — còn 7 ngày
    [InlineData(11, 10, 4, true)]  // kết thúc 07/12 — còn 0 ngày
    [InlineData(12, 7, 1, true)]   // phase 1 tuần bắt đầu hôm nay — còn 6 ngày
    [InlineData(11, 18, 4, false)] // kết thúc 15/12 — còn 8 ngày
    [InlineData(11, 9, 4, false)]  // kết thúc 06/12 — đã qua
    public void BR001_Ending_when_zero_to_seven_days_are_left(int month, int day, int weeks, bool ending)
    {
        var tasks = CoachTaskRules.Evaluate(Student([Running(D(month, day), weeks)]), Today);

        Assert.Equal(ending, Kinds(tasks).Contains(CoachTaskKind.Ending));
    }

    // @BR-f08-dashboard-tien-do-001: Tạm dừng vẫn thuộc nhóm; đã kết thúc coaching thì không
    [Fact]
    public void BR001_Paused_student_is_ending_but_ended_coaching_is_not()
    {
        var running = Running(D(11, 13)); // kết thúc 10/12 — còn 3 ngày

        Assert.Contains(CoachTaskKind.Ending, Kinds(CoachTaskRules.Evaluate(Student([running], CoachingStatus.Paused, pausedSince: D(12, 1)), Today)));
        Assert.Empty(CoachTaskRules.Evaluate(Student([running], CoachingStatus.Ended), Today).Tasks);
    }

    // @BR-f08-dashboard-tien-do-002: qua ngày kết thúc dự kiến mà coach chưa kết thúc → Phase quá hạn; đúng ngày kết thúc / đã kết thúc → không
    [Fact]
    public void BR002_Overdue_after_the_planned_end_until_the_coach_ends_it()
    {
        var running = Running(D(11, 10)); // kết thúc dự kiến 07/12

        var overdue = CoachTaskRules.Evaluate(Student([running]), D(12, 9)).Tasks.Single(t => t.Kind == CoachTaskKind.Overdue);
        Assert.Equal(2, overdue.Days);
        Assert.DoesNotContain(CoachTaskKind.Overdue, Kinds(CoachTaskRules.Evaluate(Student([running]), D(12, 7))));
        Assert.DoesNotContain(CoachTaskKind.Overdue,
            Kinds(CoachTaskRules.Evaluate(Student([Ended(D(11, 10), D(12, 7), "Phase 2")]), D(12, 9))));
        Assert.Empty(CoachTaskRules.Evaluate(Student([running], CoachingStatus.Ended), D(12, 9)).Tasks);
    }

    // @BR-f08-dashboard-tien-do-003: việc quá hạn nêu số ngày và phase kế tiếp sớm nhất kèm trạng thái
    [Fact]
    public void BR003_Overdue_task_names_the_earliest_next_phase_and_its_status()
    {
        var running = Running(D(11, 10));
        var scheduled = Scheduled(D(12, 15), "Phase 3");
        var later = Draft(D(1, 12, 2027), "Phase 4");

        var both = CoachTaskRules.Evaluate(Student([running, later, scheduled]), D(12, 9)).Tasks[0];
        Assert.Equal((CoachTaskKind.Overdue, 2, "Phase 3", PhaseStatus.Scheduled), (both.Kind, both.Days!.Value, both.NextPhase!.Name, both.NextPhase.Status));

        var draftOnly = CoachTaskRules.Evaluate(Student([running, Draft(D(12, 15), "Phase 3")]), D(12, 8)).Tasks[0];
        Assert.Equal((1, PhaseStatus.Draft), (draftOnly.Days!.Value, draftOnly.NextPhase!.Status));

        Assert.Null(CoachTaskRules.Evaluate(Student([running]), D(12, 8)).Tasks[0].NextPhase);
    }

    // @BR-f08-dashboard-tien-do-004: phase đang chạy không có phase kế tiếp (kể cả đã quá hạn) → Chưa có phase sau; có Nháp / Đã lên lịch sau → không
    [Fact]
    public void BR004_Running_phase_without_a_next_one_has_no_next()
    {
        var running = Running(D(11, 10));

        Assert.Equal(new[] { CoachTaskKind.NoNext }, Kinds(CoachTaskRules.Evaluate(Student([running]), D(11, 23))));
        Assert.Equal(new[] { CoachTaskKind.Overdue, CoachTaskKind.NoNext }, Kinds(CoachTaskRules.Evaluate(Student([running]), D(12, 9))));
        Assert.Empty(CoachTaskRules.Evaluate(Student([running, Draft(D(12, 8))]), D(11, 23)).Tasks);
        Assert.Empty(CoachTaskRules.Evaluate(Student([running, Scheduled(D(12, 8))]), D(11, 23)).Tasks);
    }

    // @BR-f08-dashboard-tien-do-005: không có phase chạy/Nháp/Đã lên lịch → Chưa có phase sau ("Chưa có phase nào" khi chưa có phase)
    [Fact]
    public void BR005_Student_without_a_running_draft_or_scheduled_phase_has_no_next()
    {
        Assert.Equal(new[] { CoachTaskKind.NoPhase }, Kinds(CoachTaskRules.Evaluate(Student(), Today)));
        Assert.Equal(new[] { CoachTaskKind.NoNext }, Kinds(CoachTaskRules.Evaluate(Student([Ended(D(10, 5), D(11, 1))]), Today)));
        Assert.Empty(CoachTaskRules.Evaluate(Student([Draft(D(12, 14))]), Today).Tasks);
        Assert.Empty(CoachTaskRules.Evaluate(Student([Scheduled(D(12, 14))]), Today).Tasks);
        Assert.Empty(CoachTaskRules.Evaluate(Student([Ended(D(10, 5), D(11, 1))], CoachingStatus.Ended), Today).Tasks);
    }

    // @BR-f08-dashboard-tien-do-009
    [Fact]
    public void BR009_Pending_account_is_a_task_until_activated()
    {
        var phases = new[] { Running(D(11, 30)), Scheduled(D(12, 28)) };

        Assert.Equal(new[] { CoachTaskKind.Pending }, Kinds(CoachTaskRules.Evaluate(Student(phases, account: AccountStatus.PendingActivation), Today)));
        Assert.Empty(CoachTaskRules.Evaluate(Student(phases), Today).Tasks);
    }

    // @BR-f08-dashboard-tien-do-010: mọi việc theo thứ tự ưu tiên; đã kết thúc coaching → không việc nào
    [Fact]
    public void BR010_Tasks_follow_the_priority_order_and_an_ended_student_has_none()
    {
        var ending = Running(D(11, 14)); // kết thúc 11/12 — còn 4 ngày

        Assert.Equal(new[] { CoachTaskKind.Ending, CoachTaskKind.NoNext, CoachTaskKind.Pending },
            Kinds(CoachTaskRules.Evaluate(Student([ending], account: AccountStatus.PendingActivation), Today)));
        Assert.Empty(CoachTaskRules.Evaluate(Student([Running(D(11, 2))], CoachingStatus.Ended), Today).Tasks);
    }

    // @BR-f08-dashboard-tien-do-017: phase hiện tại + vị trí — hôm nay 23/11
    [Fact]
    public void BR017_Position_names_the_week_last_week_start_overdue_pause_or_none()
    {
        var today = D(11, 23);
        PhasePosition Of(StudentSnapshot s) => CoachTaskRules.Evaluate(s, today).Position;

        Assert.Equal(new PhasePosition(PositionKind.Week, 2, 4, D(11, 17), D(11, 23)), Of(Student([Running(D(11, 10))])));
        Assert.Equal(new PhasePosition(PositionKind.LastWeek, 4, 4, Date: D(11, 29)), Of(Student([Running(D(11, 2), name: "Phase 1")])));
        Assert.Equal(new PhasePosition(PositionKind.StartsOn, Date: D(12, 1)), Of(Student([Scheduled(D(12, 1), "Phase 1")])));
        Assert.Equal(new PhasePosition(PositionKind.Overdue, Days: 8), Of(Student([Running(D(10, 19))])));
        Assert.Equal(new PhasePosition(PositionKind.Paused, Date: D(11, 15)),
            Of(Student([Running(D(11, 10))], CoachingStatus.Paused, pausedSince: D(11, 15))));
        Assert.Equal(new PhasePosition(PositionKind.None), Of(Student()));
    }

    // @BR-f08-dashboard-tien-do-017 (BR-f08-dashboard-tien-do-013 dùng lại): phase hiện tại = đang chạy, nếu không thì Nháp/Đã lên lịch sớm nhất
    [Fact]
    public void BR017_Current_phase_is_the_running_one_else_the_earliest_upcoming()
    {
        var running = Running(D(11, 10));
        var draft = Draft(D(12, 8));
        var scheduled = Scheduled(D(12, 1), "Phase 1");

        Assert.Same(running, CoachTaskRules.CurrentPhase([draft, running]));
        Assert.Same(scheduled, CoachTaskRules.CurrentPhase([draft, scheduled]));
        Assert.Null(CoachTaskRules.CurrentPhase([Ended(D(10, 5), D(11, 1))]));
    }
}
```

- [x] **Step 2: Chạy test để thấy đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~CoachTaskRulesPhaseTests"`
Expected: FAIL biên dịch — `The type or namespace name 'StudentSnapshot' could not be found`.

- [x] **Step 3: Domain — snapshot, việc, quy tắc**

`backend/src/Coaching.Domain/Tracking/DashboardSnapshot.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-004: một phase trong snapshot dashboard — chỉ cột Phases, không nạp nội dung.</summary>
public sealed record PhaseSnapshot(Guid Id, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn)
{
    /// <summary>Ngày kết thúc dự kiến = bắt đầu + số tuần × 7 − 1 (spec §1).</summary>
    public DateOnly EndDate => PhaseCalendar.EndDate(StartDate, Weeks);
}

/// <summary>@BR-f08-dashboard-tien-do-016: loại hành động gần nhất (nộp review, check-in, ghi nhật ký; chưa kích hoạt → lần gửi thông tin đăng nhập).</summary>
public enum StudentActionKind
{
    ReviewSubmitted,
    CheckIn,
    SessionLogged,
    CredentialsSent,
}

public sealed record StudentAction(StudentActionKind Kind, DateTimeOffset At, int? Week = null, string? Session = null);

/// <summary>
/// @ADR-f08-dashboard-tien-do-004: dữ liệu một học viên mà <see cref="CoachTaskRules"/> cần — do DashboardSnapshotReader nạp bằng truy vấn cố định.
/// Thuộc tính init (không theo vị trí) để task sau thêm dữ liệu theo dõi mà không đổi chỗ dựng.
/// </summary>
public sealed record StudentSnapshot
{
    public required Guid Id { get; init; }

    public required string FullName { get; init; }

    public required string Email { get; init; }

    /// <summary>"họ tên email" đã chuẩn hoá không dấu (Student.SearchKey — @BR-f08-dashboard-tien-do-011).</summary>
    public required string SearchKey { get; init; }

    public required CoachingStatus CoachingStatus { get; init; }

    public required AccountStatus AccountStatus { get; init; }

    /// <summary>@BR-f08-dashboard-tien-do-017: ngày (giờ VN) lần chuyển sang Tạm dừng gần nhất; null = chưa từng.</summary>
    public DateOnly? PausedSince { get; init; }

    public IReadOnlyList<PhaseSnapshot> Phases { get; init; } = [];

    /// <summary>@BR-f08-dashboard-tien-do-016: lần gửi thông tin đăng nhập gần nhất.</summary>
    public DateTimeOffset? CredentialsSentAt { get; init; }
}
```

`backend/src/Coaching.Domain/Tracking/CoachTask.cs`:

```csharp
namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-006: mã việc (frontend ghép câu). @BR-f08-dashboard-tien-do-010: THỨ TỰ KHAI BÁO = thứ tự ưu tiên — review chờ xem,
/// phase quá hạn, thiếu check-in, thiếu nhật ký, sắp hết phase, chưa có phase sau (chưa có phase kế tiếp / chưa có phase nào), chờ kích hoạt.
/// </summary>
public enum CoachTaskKind
{
    Review,
    Overdue,
    MissingCheckIn,
    MissingLog,
    Ending,
    NoNext,
    NoPhase,
    Pending,
}

/// <summary>Nhóm việc của dashboard (chip / mục rail có số đếm).</summary>
public enum CoachTaskGroup
{
    Review,
    Overdue,
    Missing,
    Ending,
    NoNext,
    Pending,
}

/// <summary>Một việc kèm tham số: tuần review, số ngày (quá hạn / thiếu check-in), số buổi thiếu nhật ký, phase kế tiếp.</summary>
public sealed record CoachTask(CoachTaskKind Kind, IReadOnlyList<int>? Weeks = null, int? Days = null, int? Sessions = null,
    PhaseSnapshot? NextPhase = null)
{
    public CoachTaskGroup Group => Kind switch
    {
        CoachTaskKind.Review => CoachTaskGroup.Review,
        CoachTaskKind.Overdue => CoachTaskGroup.Overdue,
        CoachTaskKind.MissingCheckIn or CoachTaskKind.MissingLog => CoachTaskGroup.Missing,
        CoachTaskKind.Ending => CoachTaskGroup.Ending,
        CoachTaskKind.NoNext or CoachTaskKind.NoPhase => CoachTaskGroup.NoNext,
        CoachTaskKind.Pending => CoachTaskGroup.Pending,
        _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, null),
    };
}

/// <summary>@BR-f08-dashboard-tien-do-017: loại câu "Phase và tuần".</summary>
public enum PositionKind
{
    Week,
    LastWeek,
    StartsOn,
    Overdue,
    Paused,
    None,
}

/// <summary>
/// @BR-f08-dashboard-tien-do-017 @ADR-f08-dashboard-tien-do-006: Week → tuần Week/Weeks từ From tới To; LastWeek → tuần cuối, kết thúc Date;
/// StartsOn → bắt đầu Date; Overdue → quá hạn Days ngày; Paused → tạm dừng từ Date; None → chưa có phase.
/// </summary>
public sealed record PhasePosition(PositionKind Kind, int? Week = null, int? Weeks = null, DateOnly? From = null, DateOnly? To = null,
    DateOnly? Date = null, int? Days = null);

/// <summary>Kết quả xét một học viên: phase hiện tại, vị trí, việc theo thứ tự ưu tiên, hoạt động gần nhất.</summary>
public sealed record StudentTasks(PhaseSnapshot? CurrentPhase, PhasePosition Position, IReadOnlyList<CoachTask> Tasks, StudentAction? LastActivity);
```

`backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-004: hàm thuần xếp việc cần xử lý cho MỘT học viên từ snapshot đã nạp sẵn — không truy vấn, test được bằng unit test.
/// "Hôm nay" là ngày giờ Việt Nam do handler lấy từ IClock (NFR-f08-dashboard-tien-do-003).
/// </summary>
public static class CoachTaskRules
{
    /// <summary>@BR-f08-dashboard-tien-do-001: còn từ 0 đến 7 ngày.</summary>
    public const int EndingWindowDays = 7;

    public static StudentTasks Evaluate(StudentSnapshot student, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(student);
        var phases = student.Phases;
        var running = phases.FirstOrDefault(p => p.Status == PhaseStatus.Running);
        var current = CurrentPhase(phases);
        var position = PositionOf(student, current, today);
        var tasks = new List<CoachTask>();

        // @BR-f08-dashboard-tien-do-010: học viên đã kết thúc coaching → "Không có việc", không thuộc nhóm nào (spec OQ-04)
        if (student.CoachingStatus == CoachingStatus.Ended)
            return new StudentTasks(current, position, tasks, null);

        if (running is not null)
        {
            var next = NextAfter(phases, running);
            var daysLeft = running.EndDate.DayNumber - today.DayNumber;
            // @BR-f08-dashboard-tien-do-002 @BR-f08-dashboard-tien-do-003: qua ngày kết thúc dự kiến, coach chưa kết thúc → số ngày quá hạn + phase kế tiếp
            if (daysLeft < 0)
                tasks.Add(new CoachTask(CoachTaskKind.Overdue, Days: -daysLeft, NextPhase: next));
            // @BR-f08-dashboard-tien-do-001: còn 0…7 ngày (kể cả học viên Tạm dừng)
            else if (daysLeft <= EndingWindowDays)
                tasks.Add(new CoachTask(CoachTaskKind.Ending));
            // @BR-f08-dashboard-tien-do-004: không có phase kế tiếp (kể cả khi đã quá hạn)
            if (next is null)
                tasks.Add(new CoachTask(CoachTaskKind.NoNext));
        }
        // @BR-f08-dashboard-tien-do-005: không phase nào đang chạy, Nháp hoặc Đã lên lịch
        else if (!phases.Any(IsUpcoming))
        {
            tasks.Add(new CoachTask(phases.Count == 0 ? CoachTaskKind.NoPhase : CoachTaskKind.NoNext));
        }

        // @BR-f08-dashboard-tien-do-009
        if (student.AccountStatus == AccountStatus.PendingActivation)
            tasks.Add(new CoachTask(CoachTaskKind.Pending));

        // @BR-f08-dashboard-tien-do-010: thứ tự ưu tiên = thứ tự khai báo CoachTaskKind (OrderBy ổn định)
        return new StudentTasks(current, position, tasks.OrderBy(t => t.Kind).ToList(), null);
    }

    /// <summary>@BR-f08-dashboard-tien-do-017 (BR-f08-dashboard-tien-do-013): phase đang chạy, nếu không có thì Nháp/Đã lên lịch bắt đầu sớm nhất.</summary>
    public static PhaseSnapshot? CurrentPhase(IReadOnlyList<PhaseSnapshot> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        return phases.FirstOrDefault(p => p.Status == PhaseStatus.Running)
            ?? phases.Where(IsUpcoming).OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault();
    }

    /// <summary>Spec §1: phase kế tiếp = Nháp/Đã lên lịch có ngày bắt đầu sớm nhất sau phase đang chạy (@BR-f08-dashboard-tien-do-003).</summary>
    public static PhaseSnapshot? NextAfter(IReadOnlyList<PhaseSnapshot> phases, PhaseSnapshot running)
    {
        ArgumentNullException.ThrowIfNull(phases);
        ArgumentNullException.ThrowIfNull(running);
        return phases.Where(p => IsUpcoming(p) && p.StartDate > running.StartDate)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-017: Tạm dừng → ngày bắt đầu tạm dừng; không phase → chưa có phase; Nháp/Đã lên lịch → bắt đầu; đang chạy → quá hạn N
    /// ngày / tuần cuối kèm ngày kết thúc / tuần n kèm khoảng ngày của tuần.
    /// </summary>
    public static PhasePosition PositionOf(StudentSnapshot student, PhaseSnapshot? current, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(student);
        if (student.CoachingStatus == CoachingStatus.Paused && student.PausedSince is { } since)
            return new PhasePosition(PositionKind.Paused, Date: since);
        if (current is null)
            return new PhasePosition(PositionKind.None);
        if (current.Status != PhaseStatus.Running)
            return new PhasePosition(PositionKind.StartsOn, Date: current.StartDate);
        if (today > current.EndDate)
            return new PhasePosition(PositionKind.Overdue, Days: today.DayNumber - current.EndDate.DayNumber);

        var week = Math.Max(0, today.DayNumber - current.StartDate.DayNumber) / 7 + 1;
        if (week >= current.Weeks)
            return new PhasePosition(PositionKind.LastWeek, current.Weeks, current.Weeks, Date: current.EndDate);
        var from = current.StartDate.AddDays(7 * (week - 1));
        return new PhasePosition(PositionKind.Week, week, current.Weeks, from, from.AddDays(6));
    }

    private static bool IsUpcoming(PhaseSnapshot phase) => phase.Status is PhaseStatus.Draft or PhaseStatus.Scheduled;
}
```

- [x] **Step 4: Chạy Domain test — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~CoachTaskRulesPhaseTests"`
Expected: PASS (14 test — Theory BR001 bung 5).

- [x] **Step 5: Application — port, DTO, views, handler, DI**

`backend/src/Coaching.Application/Tracking/IDashboardSnapshotReader.cs`:

```csharp
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-004 NFR-f08-dashboard-tien-do-001: snapshot MỌI học viên của coach bằng một số truy vấn cố định (không truy vấn riêng từng
/// học viên). NFR-f08-dashboard-tien-do-002: chỉ học viên có CoachId = <paramref name="coachId"/>.
/// </summary>
public interface IDashboardSnapshotReader
{
    Task<IReadOnlyList<StudentSnapshot>> ReadAsync(Guid coachId, DateOnly today, CancellationToken ct = default);
}
```

`backend/src/Coaching.Application/Tracking/TrackingDtos.cs`:

```csharp
namespace Coaching.Application.Tracking;

// ── Dashboard (GET /api/admin/dashboard) — @ADR-f08-dashboard-tien-do-006: mã + tham số, frontend ghép câu ──────────────────────

/// <summary>Today = ngày giờ VN của lần xem; Groups đếm sau tìm/lọc (Task 4); Rows theo nhóm đang chọn.</summary>
public sealed record DashboardDto(DateOnly Today, IReadOnlyList<DashboardGroupDto> Groups, IReadOnlyList<DashboardRowDto> Rows);

/// <summary>Key: all | review | overdue | missing | ending | noNext | pending.</summary>
public sealed record DashboardGroupDto(string Key, int Count);

/// <summary>Status: active | pending | paused | ended (badge + bộ lọc trạng thái). CoachingStatus / AccountStatus: tên enum.</summary>
public sealed record DashboardRowDto(
    Guid StudentId,
    string FullName,
    string Email,
    string Status,
    string CoachingStatus,
    string AccountStatus,
    DashboardPhaseDto? Phase,
    PhasePositionDto Position,
    IReadOnlyList<CoachTaskDto> Tasks,
    LastActivityDto? LastActivity);

/// <summary>Phase hiện tại; Week = tuần đang chạy (null khi chưa chạy hoặc quá hạn). Status: tên PhaseStatus.</summary>
public sealed record DashboardPhaseDto(Guid Id, string Name, string Status, DateOnly StartDate, DateOnly EndDate, int? Week, int Weeks);

/// <summary>Kind: week | lastWeek | startsOn | overdue | paused | none.</summary>
public sealed record PhasePositionDto(string Kind, int? Week, int? Weeks, DateOnly? From, DateOnly? To, DateOnly? Date, int? Days);

/// <summary>Kind: review | overdue | missingCheckIn | missingLog | ending | noNext | noPhase | pending.</summary>
public sealed record CoachTaskDto(string Kind, IReadOnlyList<int>? Weeks, int? Days, int? Sessions, NextPhaseDto? NextPhase);

/// <summary>Status: tên PhaseStatus (Draft | Scheduled).</summary>
public sealed record NextPhaseDto(string Name, string Status);

/// <summary>Kind: review | checkIn | log | credentialsSent.</summary>
public sealed record LastActivityDto(string Kind, int? Week, string? Session, DateTimeOffset At);
```

`backend/src/Coaching.Application/Tracking/DashboardViews.cs`:

```csharp
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-006: Domain (việc, vị trí) → mã + tham số của API; khoá nhóm; trạng thái một dòng.</summary>
public static class DashboardViews
{
    public static readonly IReadOnlyList<string> GroupKeys = ["all", "review", "overdue", "missing", "ending", "noNext", "pending"];

    public static string GroupKey(CoachTaskGroup group) => group switch
    {
        CoachTaskGroup.Review => "review",
        CoachTaskGroup.Overdue => "overdue",
        CoachTaskGroup.Missing => "missing",
        CoachTaskGroup.Ending => "ending",
        CoachTaskGroup.NoNext => "noNext",
        CoachTaskGroup.Pending => "pending",
        _ => throw new ArgumentOutOfRangeException(nameof(group), group, null),
    };

    /// <summary>Một trạng thái mỗi dòng: Đã kết thúc → Tạm dừng → Chờ kích hoạt → Đang coaching (badge + bộ lọc BR-f08-dashboard-tien-do-012).</summary>
    public static string StatusOf(StudentSnapshot student)
    {
        ArgumentNullException.ThrowIfNull(student);
        return student.CoachingStatus switch
        {
            CoachingStatus.Ended => "ended",
            CoachingStatus.Paused => "paused",
            _ => student.AccountStatus == AccountStatus.PendingActivation ? "pending" : "active",
        };
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-015: mỗi nhóm đếm học viên có ít nhất một việc thuộc nhóm; "Tất cả" đếm mỗi học viên một lần.
    /// </summary>
    public static IReadOnlyList<DashboardGroupDto> Groups(IReadOnlyCollection<StudentTasks> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return GroupKeys
            .Select(key => new DashboardGroupDto(key,
                key == "all" ? rows.Count : rows.Count(r => r.Tasks.Any(t => GroupKey(t.Group) == key))))
            .ToList();
    }

    /// <summary>Thứ tự dòng: việc ưu tiên cao nhất trước (BR-f08-dashboard-tien-do-010), không việc cuối; cùng mức theo tên không dấu.</summary>
    public static IReadOnlyList<DashboardRowDto> Rows(IEnumerable<(StudentSnapshot Student, StudentTasks Tasks)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows
            .OrderBy(r => r.Tasks.Tasks.Count == 0 ? int.MaxValue : (int)r.Tasks.Tasks[0].Kind)
            .ThenBy(r => r.Student.SearchKey, StringComparer.Ordinal)
            .Select(r => Row(r.Student, r.Tasks))
            .ToList();
    }

    private static DashboardRowDto Row(StudentSnapshot student, StudentTasks tasks) =>
        new(student.Id, student.FullName, student.Email, StatusOf(student), student.CoachingStatus.ToString(), student.AccountStatus.ToString(),
            tasks.CurrentPhase is { } phase
                ? new DashboardPhaseDto(phase.Id, phase.Name, phase.Status.ToString(), phase.StartDate, phase.EndDate,
                    tasks.Position.Kind is PositionKind.Week or PositionKind.LastWeek ? tasks.Position.Week : null, phase.Weeks)
                : null,
            Position(tasks.Position),
            tasks.Tasks.Select(Task).ToList(),
            Activity(tasks.LastActivity));

    private static PhasePositionDto Position(PhasePosition p) =>
        new(p.Kind switch
            {
                PositionKind.Week => "week",
                PositionKind.LastWeek => "lastWeek",
                PositionKind.StartsOn => "startsOn",
                PositionKind.Overdue => "overdue",
                PositionKind.Paused => "paused",
                _ => "none",
            },
            p.Week, p.Weeks, p.From, p.To, p.Date, p.Days);

    private static CoachTaskDto Task(CoachTask t) =>
        new(t.Kind switch
            {
                CoachTaskKind.Review => "review",
                CoachTaskKind.Overdue => "overdue",
                CoachTaskKind.MissingCheckIn => "missingCheckIn",
                CoachTaskKind.MissingLog => "missingLog",
                CoachTaskKind.Ending => "ending",
                CoachTaskKind.NoNext => "noNext",
                CoachTaskKind.NoPhase => "noPhase",
                _ => "pending",
            },
            t.Weeks, t.Days, t.Sessions,
            t.NextPhase is { } next ? new NextPhaseDto(next.Name, next.Status.ToString()) : null);

    private static LastActivityDto? Activity(StudentAction? action) =>
        action is null
            ? null
            : new LastActivityDto(action.Kind switch
                {
                    StudentActionKind.ReviewSubmitted => "review",
                    StudentActionKind.CheckIn => "checkIn",
                    StudentActionKind.SessionLogged => "log",
                    _ => "credentialsSent",
                },
                action.Week, action.Session, action.At);
}
```

`backend/src/Coaching.Application/Tracking/Queries/GetDashboard.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking.Queries;

/// <summary>GET /api/admin/dashboard?q=&amp;status=&amp;phase=&amp;group= — Task 4 áp dụng tìm / lọc / nhóm.</summary>
public sealed record DashboardQuery(string? Q, string? Status, string? Phase, string? Group);

/// <summary>
/// @ADR-f08-dashboard-tien-do-004: nạp snapshot mọi học viên của coach (số truy vấn cố định) rồi xếp việc bằng hàm thuần CoachTaskRules trong bộ nhớ.
/// NFR-f08-dashboard-tien-do-002: chỉ coach đang đăng nhập (AdminOnly ở controller).
/// </summary>
public sealed class GetDashboardHandler(CurrentCoach currentCoach, IDashboardSnapshotReader reader, IClock clock)
{
    public async Task<Result<DashboardDto>> HandleAsync(DashboardQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f08-dashboard-tien-do-003: "hôm nay" = ngày giờ Việt Nam của đồng hồ hệ thống
        var today = clock.Today;
        var students = await reader.ReadAsync(coach.Id, today, ct);
        var evaluated = students.Select(s => (Student: s, Tasks: CoachTaskRules.Evaluate(s, today))).ToList();
        return new DashboardDto(today, DashboardViews.Groups(evaluated.Select(e => e.Tasks).ToList()), DashboardViews.Rows(evaluated));
    }
}
```

Trong `backend/src/Coaching.Application/DependencyInjection.cs`: thêm `using Coaching.Application.Tracking.Queries;` và ngay trên dòng `services.AddScoped<PhaseVersionGate>(); // @ADR-f06b-phien-ban-giao-an-004` thêm:

```csharp
        services.AddScoped<GetDashboardHandler>(); // @ADR-f08-dashboard-tien-do-004
```

- [x] **Step 6: Infrastructure — `DashboardSnapshotReader` (truy vấn phase) + DI**

`backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs`:

```csharp
using System.Diagnostics;
using Coaching.Application.Abstractions;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Coaching.Infrastructure.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-004 NFR-f08-dashboard-tien-do-001: snapshot mọi học viên của coach bằng số truy vấn cố định (Task 2: học viên, lịch sử tạm
/// dừng, phase; Task 3 thêm dữ liệu theo dõi). NFR-f08-dashboard-tien-do-002: mọi truy vấn lọc CoachId. Log thời gian để so NFR-001 trên staging.
/// </summary>
internal sealed class DashboardSnapshotReader(AppDbContext db, IClock clock, ILogger<DashboardSnapshotReader> logger) : IDashboardSnapshotReader
{
    public async Task<IReadOnlyList<StudentSnapshot>> ReadAsync(Guid coachId, DateOnly today, CancellationToken ct = default)
    {
        var started = Stopwatch.GetTimestamp();

        // 1. học viên của coach
        var students = await db.Students.AsNoTracking()
            .Where(s => s.CoachId == coachId)
            .Select(s => new { s.Id, s.FullName, s.Email, s.SearchKey, s.CoachingStatus, s.AccountStatus, s.CredentialsSentAt })
            .ToListAsync(ct);

        // 2. @BR-f08-dashboard-tien-do-017: các lần chuyển sang Tạm dừng
        var pauses = await db.Students.AsNoTracking()
            .Where(s => s.CoachId == coachId)
            .SelectMany(s => s.StatusHistory.Where(h => h.ToStatus == CoachingStatus.Paused).Select(h => new { StudentId = s.Id, h.At }))
            .ToListAsync(ct);

        // 3. phase — chỉ dòng Phases
        var phases = await db.Phases.AsNoTracking()
            .Where(p => p.CoachId == coachId)
            .Select(p => new PhaseRow(p.Id, p.StudentId, p.Name, p.Status, p.StartDate, p.Weeks, p.EndedOn, p.CheckInMetrics))
            .ToListAsync(ct);

        var pausedSince = pauses.GroupBy(p => p.StudentId)
            .ToDictionary(g => g.Key, g => DateOnly.FromDateTime(clock.ToVietnamTime(g.Max(p => p.At)).DateTime));
        var phasesOf = phases.ToLookup(p => p.StudentId);

        var result = students.Select(s => new StudentSnapshot
            {
                Id = s.Id,
                FullName = s.FullName,
                Email = s.Email.Value,
                SearchKey = s.SearchKey,
                CoachingStatus = s.CoachingStatus,
                AccountStatus = s.AccountStatus,
                CredentialsSentAt = s.CredentialsSentAt,
                PausedSince = pausedSince.TryGetValue(s.Id, out var since) ? since : null,
                Phases = phasesOf[s.Id].Select(p => p.ToSnapshot()).ToList(),
            })
            .ToList();

        logger.LogInformation("Dashboard coach {CoachId} ngày {Today}: {Students} học viên trong {Elapsed} ms", coachId, today, result.Count,
            Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return result;
    }

    private sealed record PhaseRow(Guid Id, Guid StudentId, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn,
        CheckInMetric CheckInMetrics)
    {
        public PhaseSnapshot ToSnapshot() => new(Id, Name, Status, StartDate, Weeks, EndedOn);
    }
}
```


Trong `backend/src/Coaching.Infrastructure/DependencyInjection.cs`, ngay sau dòng `services.AddScoped<ITrackingRepository, TrackingRepository>(); // @ADR-f08-dashboard-tien-do-001` thêm:

```csharp
        services.AddScoped<IDashboardSnapshotReader, DashboardSnapshotReader>(); // @ADR-f08-dashboard-tien-do-004
```

- [x] **Step 7: Api — `DashboardController`**

`backend/src/Coaching.Api/Controllers/Admin/DashboardController.cs`:

```csharp
using Coaching.Api.Common;
using Coaching.Application.Tracking;
using Coaching.Application.Tracking.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>
/// AD02 — việc cần xử lý của coach. NFR-f08-dashboard-tien-do-002: AdminOnly (học viên 403) qua AdminControllerBase; dữ liệu lọc theo coach đang
/// đăng nhập ở tầng Application/query.
/// </summary>
public sealed class DashboardController : AdminControllerBase
{
    // @ADR-f08-dashboard-tien-do-006: trả mã việc + tham số, không trả câu
    [HttpGet]
    [ProducesResponseType<DashboardDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] string? q, [FromQuery] string? status, [FromQuery] string? phase, [FromQuery] string? group,
        [FromServices] GetDashboardHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(new DashboardQuery(q, status, phase, group), cancellationToken)).ToActionResult(this);
}
```

Run: `dotnet build backend/src/Coaching.Api/Coaching.Api.csproj`
Expected: Build succeeded, 0 warning.

- [x] **Step 8: Integration test — mã việc, vị trí, nhóm**

`backend/tests/Coaching.Api.IntegrationTests/Tracking/DashboardRequests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Tracking;

internal static class DashboardRequests
{
    public const string Url = "/api/admin/dashboard";

    public static async Task<DashboardDto> GetAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync(Url + query);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<DashboardDto>())!;
    }

    /// <summary>Đặt thẳng trạng thái + ngày bắt đầu (+ ngày kết thúc thực tế) của phase trong DB — tiền đề test (như PhaseRequests.SetStatusAsync).</summary>
    public static async Task SetPhaseAsync(ApiFactory factory, Guid phaseId, PhaseStatus status, DateOnly start, DateOnly? endedOn = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Status, status)
            .SetProperty(p => p.StartDate, start)
            .SetProperty(p => p.EndedOn, endedOn));
        Assert.Equal(1, rows);
    }

    public static async Task ActivateAsync(ApiFactory factory, Guid studentId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Students.Where(s => s.Id == studentId).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.AccountStatus, AccountStatus.Activated)
            .SetProperty(x => x.ActivatedAt, DateTimeOffset.UtcNow));
        Assert.Equal(1, rows);
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Tracking/DashboardApiTests.cs`:

```csharp
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Domain.Plans;

namespace Coaching.Api.IntegrationTests.Tracking;

[Collection(ApiCollection.Name)]
public sealed class DashboardApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    // @ADR-f08-dashboard-tien-do-006: việc trả dạng mã + tham số (không câu), theo thứ tự @BR-f08-dashboard-tien-do-010;
    // @ADR-f08-dashboard-tien-do-004: dashboard của coach mới chỉ có học viên của coach đó; nhóm đếm đủ 7 khoá
    [Fact]
    public async Task ADR006_Rows_carry_task_codes_with_parameters_in_priority_order()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var phase = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 2", new DateOnly(2030, 1, 7)));
        // không theo dõi chỉ số nào, không có buổi → Task 3 (thiếu log/check-in) không thêm việc cho test này
        await PhaseRequests.SaveOkAsync(coach, phase, c => c with { CheckInMetrics = [] });
        var next = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 3", new DateOnly(2030, 3, 4)));
        await DashboardRequests.SetPhaseAsync(factory, phase.Id, PhaseStatus.Running, Today.AddDays(-30)); // 4 tuần → kết thúc today − 3
        await DashboardRequests.SetPhaseAsync(factory, next.Id, PhaseStatus.Scheduled, Today.AddDays(7));

        var dashboard = await DashboardRequests.GetAsync(coach);

        Assert.Equal(Today, dashboard.Today);
        var row = Assert.Single(dashboard.Rows);
        Assert.Equal(("Hoàng Minh Đức", "pending", "Active", "PendingActivation"), (row.FullName, row.Status, row.CoachingStatus, row.AccountStatus));
        Assert.Equal(new[] { "overdue", "pending" }, row.Tasks.Select(t => t.Kind));
        Assert.Equal(3, row.Tasks[0].Days);
        Assert.Equal(("Phase 3", "Scheduled"), (row.Tasks[0].NextPhase!.Name, row.Tasks[0].NextPhase!.Status));
        Assert.Equal(("overdue", (int?)3), (row.Position.Kind, row.Position.Days));
        Assert.Equal(("Phase 2", "Running", Today.AddDays(-30), (int?)null), (row.Phase!.Name, row.Phase.Status, row.Phase.StartDate, row.Phase.Week));
        Assert.Null(row.LastActivity);
        Assert.Equal(new[] { ("all", 1), ("review", 0), ("overdue", 1), ("missing", 0), ("ending", 0), ("noNext", 0), ("pending", 1) },
            dashboard.Groups.Select(g => (g.Key, g.Count)));
    }

    // @BR-f08-dashboard-tien-do-017: học viên Tạm dừng → vị trí "paused" kèm ngày bắt đầu tạm dừng (giờ VN)
    [Fact]
    public async Task BR017_Paused_student_shows_the_pause_date()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Ngô Đức Thịnh");
        await PhaseRequests.ChangeCoachingStatusAsync(coach, student.Id, "Paused");

        var row = Assert.Single((await DashboardRequests.GetAsync(coach)).Rows);

        Assert.Equal(("paused", "paused", Today), (row.Status, row.Position.Kind, row.Position.Date!.Value));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~DashboardApiTests"`
Expected: PASS (2 test).

- [x] **Step 9: Acceptance — `DashboardApi`, `DashboardText`**

`backend/tests/Coaching.Acceptance/Support/DashboardApi.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F08: GET /api/admin/dashboard bằng phiên coach + dựng học viên / phase cho bước dashboard và tiến độ. Phase dựng qua API (nháp + nội dung) rồi đặt
/// trạng thái bằng PhaseStateSeeder. Nhớ phase đang chạy và review theo học viên.
/// </summary>
public sealed class DashboardApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PlanExerciseApi planExercises,
    PhaseStateSeeder seeder, TrackingSeeder tracking)
{
    public const string Url = "/api/admin/dashboard";

    /// <summary>"Học viên đó" khi scenario chưa nói tới học viên nào (living doc BR-017 chỉ nêu tên ở bước Then).</summary>
    public const string DefaultStudent = "Hoàng Minh Đức";

    public const string DefaultExercise = "Bench press";

    /// <summary>Lịch tuần đủ buổi của F06a: T2 Push, T3 Pull, T5 Upper, T6 Legs, T7 Lower — Chủ nhật nghỉ.</summary>
    public static readonly IReadOnlyList<(string Session, int Weekday)> FullWeek =
        PhaseLifecycleApi.FullSessions.Select(s => (s.Session, s.Weekday)).ToList();

    public DashboardDto? Last { get; private set; }

    /// <summary>Phase Đang chạy dựng gần nhất cho mỗi học viên — review / nhật ký gắn vào đây.</summary>
    public Dictionary<string, Guid> RunningPhases { get; } = new();

    /// <summary>Review đã dựng theo (học viên, tuần).</summary>
    public Dictionary<(string Student, int Week), Guid> Reviews { get; } = new();

    public DateOnly Today => StepText.VietnamDate(ctx.Clock.GetUtcNow());

    public string ThatStudent => phases.CurrentStudent ?? DefaultStudent;

    public async Task<DashboardDto> ViewAsync(string? q = null, string? status = null, string? phase = null, string? group = null)
    {
        var query = new List<string>();
        if (q is not null)
            query.Add($"q={Uri.EscapeDataString(q)}");
        if (status is not null)
            query.Add($"status={status}");
        if (phase is not null)
            query.Add($"phase={phase}");
        if (group is not null)
            query.Add($"group={group}");
        var url = query.Count == 0 ? Url : $"{Url}?{string.Join('&', query)}";
        var response = await ctx.GetAsync(url, students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        Last = (await response.Content.ReadFromJsonAsync<DashboardDto>())!;
        return Last;
    }

    public DashboardRowDto? RowOf(string fullName) =>
        (Last ?? throw new InvalidOperationException("Scenario chưa xem việc cần xử lý.")).Rows.SingleOrDefault(r => r.FullName == fullName);

    public DashboardRowDto Row(string fullName) =>
        RowOf(fullName) ?? throw new InvalidOperationException($"Việc cần xử lý không có dòng của học viên \"{fullName}\".");

    /// <summary>Học viên (tạo nếu chưa có), đặt "học viên đó"; mặc định kích hoạt tài khoản.</summary>
    public async Task<Guid> StudentAsync(string fullName, bool activated = true)
    {
        var id = await students.EnsureAsync(fullName);
        phases.CurrentStudent = fullName;
        if (activated)
            await tracking.ActivateAsync(id);
        return id;
    }

    /// <summary>Phase Nháp với buổi theo thứ (mỗi buổi một bài <see cref="DefaultExercise"/>), chỉ số check-in và chỉ tiêu; ngày bắt đầu đặt bằng DB.</summary>
    public async Task<Guid> DraftAsync(string student, string phase, DateOnly start, int weeks, IReadOnlyList<(string Session, int Weekday)> sessions,
        CheckInMetric metrics, TargetsCommand? targets = null)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student,
            new CreatePhaseCommand(phase, PhaseLifecycleApi.SafeStart, weeks, Math.Clamp(sessions.Count, 1, 7), null, null));
        var exerciseId = await planExercises.EnsureExerciseAsync(DefaultExercise);
        var drafts = sessions
            .Select(s => PhaseSessionApi.NewSession(s.Session, s.Weekday, exercises: [PlanExerciseApi.NewRow(exerciseId)]))
            .ToList();
        var codes = CheckInMetrics.Order.Where(m => metrics.HasFlag(m)).Select(m => (string?)m.ToString()).ToList();
        var response = await phases.TrySaveAsync(phase, c => c with { Sessions = drafts, CheckInMetrics = codes, Targets = targets });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var id = phases.IdOf(phase);
        await seeder.SetStartAsync(id, start);
        return id;
    }

    public async Task<Guid> RunningAsync(string student, string phase, DateOnly start, int weeks, IReadOnlyList<(string Session, int Weekday)> sessions,
        CheckInMetric metrics, TargetsCommand? targets = null)
    {
        var id = await DraftAsync(student, phase, start, weeks, sessions, metrics, targets);
        await seeder.RunningAsync(id, start);
        RunningPhases[student] = id;
        return id;
    }

    public async Task<Guid> EndedAsync(string student, string phase, DateOnly start, int weeks, DateOnly endedOn,
        IReadOnlyList<(string Session, int Weekday)> sessions, CheckInMetric metrics)
    {
        var id = await DraftAsync(student, phase, start, weeks, sessions, metrics);
        await seeder.EndedAsync(id, start, endedOn);
        return id;
    }

    /// <summary>Một buổi vào thứ của hôm nay — không có buổi dự kiến hôm qua và hôm kia.</summary>
    public IReadOnlyList<(string Session, int Weekday)> QuietSessions() => [("Push", PhaseSession.WeekdayOf(Today))];
}
```

`backend/tests/Coaching.Acceptance/Support/DashboardText.cs`:

```csharp
using System.Globalization;
using Coaching.Application.Tracking;

namespace Coaching.Acceptance.Support;

/// <summary>
/// @ADR-f08-dashboard-tien-do-006: ghép câu từ mã + tham số như frontend (dashboard.models.ts) để so với câu của living doc.
/// </summary>
public static class DashboardText
{
    public static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    {
        ["Tất cả"] = "all",
        ["Review chờ xem"] = "review",
        ["Phase quá hạn"] = "overdue",
        ["Thiếu log, check-in"] = "missing",
        ["Sắp hết phase"] = "ending",
        ["Chưa có phase sau"] = "noNext",
        ["Chờ kích hoạt"] = "pending",
    };

    public const string NoTask = "Không có việc";

    public static string GroupOf(string kind) => kind switch
    {
        "review" => "review",
        "overdue" => "overdue",
        "missingCheckIn" or "missingLog" => "missing",
        "ending" => "ending",
        "noNext" or "noPhase" => "noNext",
        "pending" => "pending",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static IReadOnlyList<string> GroupsOf(DashboardRowDto row) => row.Tasks.Select(t => GroupOf(t.Kind)).Distinct().ToList();

    public static string Task(CoachTaskDto task) => task.Kind switch
    {
        "review" when task.Weeks!.Count == 1 => $"Review tuần {task.Weeks![0]} chờ xem",
        "review" => $"{task.Weeks!.Count} review chờ xem (tuần {string.Join(", ", task.Weeks!)})",
        "overdue" when task.NextPhase is { } next =>
            $"Quá {task.Days} ngày, {Lower(next.Name)} {(next.Status == "Scheduled" ? "đã lên lịch" : "đang nháp")}",
        "overdue" => $"Quá {task.Days} ngày",
        "missingCheckIn" => $"Thiếu check-in {task.Days} ngày",
        "missingLog" => $"Thiếu nhật ký {task.Sessions} buổi",
        "ending" => "Sắp hết phase",
        "noNext" => "Chưa có phase kế tiếp",
        "noPhase" => "Chưa có phase nào",
        "pending" => "Chưa kích hoạt tài khoản",
        _ => throw new ArgumentOutOfRangeException(nameof(task), task.Kind, null),
    };

    /// <summary>Mỗi việc một câu; không có việc → "Không có việc".</summary>
    public static IReadOnlyList<string> Tasks(DashboardRowDto row) => row.Tasks.Count == 0 ? [NoTask] : row.Tasks.Select(Task).ToList();

    public static string Position(PhasePositionDto p) => p.Kind switch
    {
        "week" => $"Tuần {p.Week}/{p.Weeks}, {Range(p.From!.Value, p.To!.Value)}",
        "lastWeek" => $"Tuần {p.Week}/{p.Weeks}, kết thúc {DayMonth(p.Date!.Value)}",
        "startsOn" => $"Bắt đầu {DayMonth(p.Date!.Value)}",
        "overdue" => $"Quá hạn {p.Days} ngày",
        "paused" => $"Tạm dừng từ {DayMonth(p.Date!.Value)}",
        "none" => "Chưa có phase",
        _ => throw new ArgumentOutOfRangeException(nameof(p), p.Kind, null),
    };

    /// <summary>@BR-f08-dashboard-tien-do-016: nhãn hoạt động gần nhất (không kèm giờ — bước Then so giờ riêng).</summary>
    public static string Activity(LastActivityDto a) => a.Kind switch
    {
        "review" => $"Nộp review tuần {a.Week}",
        "checkIn" => "Check-in",
        "log" => $"Ghi {a.Session}",
        "credentialsSent" => "Gửi thông tin đăng nhập",
        _ => throw new ArgumentOutOfRangeException(nameof(a), a.Kind, null),
    };

    public static string DayMonth(DateOnly d) => d.ToString("dd'/'MM", CultureInfo.InvariantCulture);

    /// <summary>"17–23/11"; khác tháng "28/11–04/12".</summary>
    public static string Range(DateOnly from, DateOnly to) =>
        from.Month == to.Month ? $"{from:dd}–{DayMonth(to)}" : $"{DayMonth(from)}–{DayMonth(to)}";

    private static string Lower(string name) => name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
```

Lưu ý: `$"{from:dd}"` dùng culture hiện tại nhưng "dd" chỉ là số ngày (không có dấu phân cách) nên không phụ thuộc culture.

- [x] **Step 10: Acceptance — `DashboardSteps`**

**Step binding (Reqnroll)** — file mới `DashboardSteps.cs`, `Q = @"""([^""]*)"""`:

| Keyword | Regex | Method |
|---|---|---|
| Given | `"^học viên " + Q + " có phase đang chạy từ " + Q + @", (\d+) tuần$"` | `RunningFrom` |
| Given | `"^học viên " + Q + " có phase " + Q + " từ " + Q + @", (\d+) tuần, đã được coach kết thúc ngày " + Q + "$"` | `EndedByCoach` |
| Given | `"^học viên đó có phase " + Q + " đã lên lịch từ " + Q + "$"` | `ThatHasScheduled` |
| Given | `"^học viên đó có phase " + Q + " nháp từ " + Q + "$"` | `ThatHasDraft` |
| Given | `"^học viên đó không có phase nào sau " + Q + "$"` | `ThatHasNothingAfter` |
| Given | `"^không có phase nào sau " + Q + "$"` | `NothingAfter` |
| Given | `"^học viên " + Q + " có phase " + Q + " đã lên lịch từ " + Q + " và phase " + Q + " nháp từ " + Q + "$"` | `ScheduledAndDraft` |
| Given | `"^học viên " + Q + " có phase " + Q + " (nháp\|đã lên lịch\|nháp sau khi bị thu hồi lịch) từ " + Q + "$"` | `NextPhase` |
| Given | `"^học viên " + Q + " đang coaching và mọi phase của học viên đó đã kết thúc$"` | `AllEnded` |
| Given | `"^học viên " + Q + " đang coaching và chỉ có một phase (nháp\|đã lên lịch)$"` | `OnlyOnePhase` |
| Given | `"^học viên " + Q + " có tài khoản chờ kích hoạt$"` | `PendingAccount` |
| Given | `"^học viên " + Q + " có tài khoản đã kích hoạt$"` | `ActivatedAccount` |
| Given | `"^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần$"` | `ThatHasRunning` |
| Given | `"^học viên đó có phase " + Q + " đang chạy và tạm dừng coaching từ " + Q + "$"` | `ThatRunningAndPausedFrom` |
| Given | `"^học viên đó không có phase nào$"` | `ThatHasNoPhase` |
| When | `"^coach xem việc cần xử lý$"` | `View` |
| Then | `"^học viên " + Q + " thuộc nhóm " + Q + "$"` | `InGroup` |
| Then | `"^học viên " + Q + " không thuộc nhóm " + Q + "$"` | `NotInGroup` |
| Then | `"^học viên " + Q + " thuộc nhóm " + Q + " với việc " + Q + "$"` | `InGroupWithTask` |
| Then | `"^việc của học viên " + Q + " có " + Q + "$"` | `HasTask` |
| Then | `"^việc của học viên " + Q + " lần lượt là (.+)$"` | `TasksInOrder` |
| Then | `"^việc của học viên " + Q + " là " + Q + "$"` | `OnlyTask` |
| Then | `"^nhóm " + Q + @" có (\d+) học viên$"` | `GroupCount` |
| Then | `"^phase và tuần của học viên " + Q + " là " + Q + "$"` | `PositionIs` |

(Dùng lại, không bind lại: `hôm nay là "…" theo giờ Việt Nam`, `học viên "…" có phase "…" đang chạy từ "…", N tuần`, `học viên "…" đang tạm dừng coaching`, `học viên "…" đang coaching và chưa có phase nào`.)

`backend/tests/Coaching.Acceptance/Steps/DashboardSteps.cs`:

```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F08 Task 2 — nhóm việc dựa trên phase, vị trí phase, các bước Then chung của dashboard (Task 3, 4 dùng lại).</summary>
[Binding]
public sealed class DashboardSteps(DashboardApi dashboard, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle,
    PhaseStateSeeder seeder, TrackingSeeder tracking)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private async Task AssertNothingAfterAsync(string student, string phase)
    {
        var list = await phases.ListAsync(student);
        var current = list.Single(p => p.Name == phase);
        Assert.DoesNotContain(list, p => p.Status is "Draft" or "Scheduled" && p.StartDate > current.StartDate);
    }

    // ---------- Given ----------

    // @BR-f08-dashboard-tien-do-001: phase "Phase đang chạy" đủ buổi (lịch F06a), học viên đã kích hoạt
    [Given("^học viên " + Q + " có phase đang chạy từ " + Q + @", (\d+) tuần$")]
    public async Task RunningFrom(string student, string start, int weeks)
    {
        await dashboard.StudentAsync(student);
        dashboard.RunningPhases[student] = await lifecycle.SeedRunningAsync(student, "Phase đang chạy", Date(start), weeks);
    }

    // @BR-f08-dashboard-tien-do-002 (BR-f08-dashboard-tien-do-029 dùng lại)
    [Given("^học viên " + Q + " có phase " + Q + " từ " + Q + @", (\d+) tuần, đã được coach kết thúc ngày " + Q + "$")]
    public async Task EndedByCoach(string student, string phase, string start, int weeks, string endedOn)
    {
        await dashboard.StudentAsync(student);
        var draft = await lifecycle.CreateDraftAsync(student, phase, Date(start), weeks);
        await seeder.EndedAsync(draft.Id, Date(start), Date(endedOn));
    }

    // @BR-f08-dashboard-tien-do-003 @BR-f08-dashboard-tien-do-017
    [Given("^học viên đó có phase " + Q + " đã lên lịch từ " + Q + "$")]
    public async Task ThatHasScheduled(string phase, string start)
    {
        var student = dashboard.ThatStudent;
        await dashboard.StudentAsync(student);
        await lifecycle.SeedScheduledAsync(student, phase, Date(start));
    }

    // @BR-f08-dashboard-tien-do-003
    [Given("^học viên đó có phase " + Q + " nháp từ " + Q + "$")]
    public async Task ThatHasDraft(string phase, string start) =>
        await lifecycle.CreateDraftAsync(dashboard.ThatStudent, phase, Date(start), 4);

    // @BR-f08-dashboard-tien-do-003
    [Given("^học viên đó không có phase nào sau " + Q + "$")]
    public Task ThatHasNothingAfter(string phase) => AssertNothingAfterAsync(dashboard.ThatStudent, phase);

    // @BR-f08-dashboard-tien-do-004
    [Given("^không có phase nào sau " + Q + "$")]
    public Task NothingAfter(string phase) => AssertNothingAfterAsync(dashboard.ThatStudent, phase);

    // @BR-f08-dashboard-tien-do-003
    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch từ " + Q + " và phase " + Q + " nháp từ " + Q + "$")]
    public async Task ScheduledAndDraft(string student, string scheduled, string scheduledStart, string draft, string draftStart)
    {
        await lifecycle.SeedScheduledAsync(student, scheduled, Date(scheduledStart));
        await lifecycle.CreateDraftAsync(student, draft, Date(draftStart), 4);
    }

    // @BR-f08-dashboard-tien-do-004: phase kế tiếp Nháp / Đã lên lịch / Nháp sau khi thu hồi lịch (thu hồi thật qua API F06a)
    [Given("^học viên " + Q + " có phase " + Q + " (nháp|đã lên lịch|nháp sau khi bị thu hồi lịch) từ " + Q + "$")]
    public async Task NextPhase(string student, string phase, string state, string start)
    {
        if (state == "nháp")
        {
            await lifecycle.CreateDraftAsync(student, phase, Date(start), 4);
            return;
        }
        await lifecycle.SeedScheduledAsync(student, phase, Date(start));
        if (state == "đã lên lịch")
            return;
        var response = await lifecycle.TryUnscheduleAsync(phase);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        Assert.Equal("Draft", (await phases.GetAsync(phase)).Status);
    }

    // @BR-f08-dashboard-tien-do-005
    [Given("^học viên " + Q + " đang coaching và mọi phase của học viên đó đã kết thúc$")]
    public async Task AllEnded(string student)
    {
        await dashboard.StudentAsync(student);
        await lifecycle.SeedEndedAsync(student, "Phase 1", dashboard.Today.AddDays(-1));
    }

    // @BR-f08-dashboard-tien-do-005
    [Given("^học viên " + Q + " đang coaching và chỉ có một phase (nháp|đã lên lịch)$")]
    public async Task OnlyOnePhase(string student, string state)
    {
        await dashboard.StudentAsync(student);
        if (state == "nháp")
            await lifecycle.CreateDraftAsync(student, "Phase 1", dashboard.Today.AddDays(7), 4);
        else
            await lifecycle.SeedScheduledAsync(student, "Phase 1", dashboard.Today.AddDays(7));
    }

    // @BR-f08-dashboard-tien-do-009
    [Given("^học viên " + Q + " có tài khoản chờ kích hoạt$")]
    public async Task PendingAccount(string student) => await dashboard.StudentAsync(student, activated: false);

    // @BR-f08-dashboard-tien-do-009
    [Given("^học viên " + Q + " có tài khoản đã kích hoạt$")]
    public async Task ActivatedAccount(string student) => await dashboard.StudentAsync(student);

    // @BR-f08-dashboard-tien-do-017
    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần$")]
    public async Task ThatHasRunning(string phase, string start, int weeks)
    {
        var student = dashboard.ThatStudent;
        await dashboard.StudentAsync(student);
        dashboard.RunningPhases[student] = await lifecycle.SeedRunningAsync(student, phase, Date(start), weeks);
    }

    // @BR-f08-dashboard-tien-do-017: tạm dừng qua API F02 rồi dời thời điểm của dòng lịch sử về ngày đã nêu
    [Given("^học viên đó có phase " + Q + " đang chạy và tạm dừng coaching từ " + Q + "$")]
    public async Task ThatRunningAndPausedFrom(string phase, string pausedFrom)
    {
        var student = dashboard.ThatStudent;
        var id = await dashboard.StudentAsync(student);
        dashboard.RunningPhases[student] = await lifecycle.SeedRunningAsync(student, phase, dashboard.Today.AddDays(-14), 4);
        Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(student, "Paused", "Đi công tác")).StatusCode);
        await tracking.PausedFromAsync(id, TrackingSeeder.Vn(Date(pausedFrom), 8));
    }

    // @BR-f08-dashboard-tien-do-017
    [Given("^học viên đó không có phase nào$")]
    public async Task ThatHasNoPhase()
    {
        var student = dashboard.ThatStudent;
        await dashboard.StudentAsync(student);
        Assert.Empty(await phases.ListAsync(student));
    }

    // ---------- When ----------

    [When("^coach xem việc cần xử lý$")]
    public Task View() => dashboard.ViewAsync();

    // ---------- Then ----------

    [Then("^học viên " + Q + " thuộc nhóm " + Q + "$")]
    public void InGroup(string student, string group) =>
        Assert.Contains(DashboardText.Groups[group], DashboardText.GroupsOf(dashboard.Row(student)));

    [Then("^học viên " + Q + " không thuộc nhóm " + Q + "$")]
    public void NotInGroup(string student, string group)
    {
        if (dashboard.RowOf(student) is { } row)
            Assert.DoesNotContain(DashboardText.Groups[group], DashboardText.GroupsOf(row));
    }

    [Then("^học viên " + Q + " thuộc nhóm " + Q + " với việc " + Q + "$")]
    public void InGroupWithTask(string student, string group, string task)
    {
        InGroup(student, group);
        Assert.Contains(task, DashboardText.Tasks(dashboard.Row(student)));
    }

    [Then("^việc của học viên " + Q + " có " + Q + "$")]
    public void HasTask(string student, string task) => Assert.Contains(task, DashboardText.Tasks(dashboard.Row(student)));

    // @BR-f08-dashboard-tien-do-010
    [Then("^việc của học viên " + Q + " lần lượt là (.+)$")]
    public void TasksInOrder(string student, string list) =>
        Assert.Equal(StepText.Quoted(list), DashboardText.Tasks(dashboard.Row(student)));

    // @BR-f08-dashboard-tien-do-010
    [Then("^việc của học viên " + Q + " là " + Q + "$")]
    public void OnlyTask(string student, string task) => Assert.Equal(new[] { task }, DashboardText.Tasks(dashboard.Row(student)));

    // @BR-f08-dashboard-tien-do-015 (dùng ở BR-008, BR-014)
    [Then("^nhóm " + Q + @" có (\d+) học viên$")]
    public void GroupCount(string group, int count) =>
        Assert.Equal(count, dashboard.Last!.Groups.Single(g => g.Key == DashboardText.Groups[group]).Count);

    // @BR-f08-dashboard-tien-do-017
    [Then("^phase và tuần của học viên " + Q + " là " + Q + "$")]
    public void PositionIs(string student, string text) => Assert.Equal(text, DashboardText.Position(dashboard.Row(student).Position));
}
```

- [x] **Step 11: Bỏ tag 17 scenario của Task 2 rồi chạy acceptance**

Trong `features/theo-doi/dashboard/viec-can-xu-ly.feature`, xoá dòng `    @ignore @chua-lam-f08` ngay trên các scenario thuộc Rule `@BR-f08-dashboard-tien-do-001` (3), `-002` (3), `-003` (2), `-004` (3), `-005` (3), `-009` (2), `-017` (1).

Run:
```bash
grep -c "@chua-lam-f08" features/theo-doi/dashboard/viec-can-xu-ly.feature
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
```
Expected: `29`; acceptance PASS, không test nào Failed (các scenario còn tag vẫn Skipped).

- [x] **Step 12: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking backend/src/Coaching.Application/Tracking backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Infrastructure/Tracking backend/src/Coaching.Infrastructure/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/DashboardController.cs backend/tests/Coaching.Domain.Tests/Tracking backend/tests/Coaching.Api.IntegrationTests/Tracking backend/tests/Coaching.Acceptance/Support/DashboardApi.cs backend/tests/Coaching.Acceptance/Support/DashboardText.cs backend/tests/Coaching.Acceptance/Steps/DashboardSteps.cs features/theo-doi/dashboard/viec-can-xu-ly.feature
git commit -m "$(cat <<'EOF'
feat(tracking): F08 T2 dashboard nhóm việc dựa trên phase, vị trí phase, GET /api/admin/dashboard

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---
### Task 3: Dashboard — nhóm việc dựa trên dữ liệu học viên: `PlannedSchedule`, thiếu check-in / nhật ký, review chờ xem, hoạt động gần nhất

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs`
- Modify: `backend/src/Coaching.Domain/Tracking/DashboardSnapshot.cs` (+5 thuộc tính), `backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs` (thay toàn bộ)
- Modify: `backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs` (thay toàn bộ — thêm 7 truy vấn dữ liệu theo dõi)
- Test (C): `backend/tests/Coaching.Domain.Tests/Tracking/{PlannedScheduleTests.cs, CoachTaskRulesTrackingTests.cs}`, `backend/tests/Coaching.Acceptance/Steps/DashboardTrackingSteps.cs`
- Test (M): `backend/tests/Coaching.Domain.Tests/Tracking/TrackingFixtures.cs`, `backend/tests/Coaching.Api.IntegrationTests/Tracking/DashboardApiTests.cs`
- Modify: `features/theo-doi/dashboard/viec-can-xu-ly.feature` (bỏ 16 tag), `features/theo-doi/tien-do/tien-do-phase.feature` (bỏ 1 tag)

**Interfaces:**
- Consumes: Task 1 — `SessionMove`, `TrackingSeeder` (`CheckInAsync`, `CorrectCheckInAsync`, `CheckInCountAsync`, `LogAsync`, `ReviewAsync`, `ChangeReviewAsync`, `MoveAsync`, `CredentialsSentAsync`, `Vn`); Task 2 — `StudentSnapshot`, `CoachTaskRules` (`CurrentPhase`, `NextAfter`, `PositionOf`), `CoachTask`, `StudentTasks`, `DashboardApi` (`StudentAsync`, `RunningAsync`, `RunningPhases`, `Reviews`, `FullWeek`, `QuietSessions`, `Today`, `ThatStudent`, `Row`), `DashboardText.Activity`, `DashboardRequests`, `TrackingFixtures`; có sẵn — `Phase.VersionOn`, `PhaseContent`, `SessionContent.Weekday/Name`, `PhaseSession.WeekdayOf`, `CheckInMetrics.Order/FrequencyOf`, `PhaseFixtures.Publishable`.
- Produces:
  ```csharp
  // ── Domain/Tracking/PlannedSchedule.cs ──────────────────────────────────────────────────────────
  public sealed record WeeklySession(int Weekday, string Name);
  public sealed record PlanContent(IReadOnlyList<WeeklySession> Sessions, CheckInMetric Metrics, ActivityTargets Targets)
  { public static PlanContent Of(PhaseContent content); public static PlanContent Of(Phase phase); }
  public sealed record PlannedSession(DateOnly Date, string Name);
  public sealed class PlannedSchedule
  {
      public DateOnly Start { get; }
      public DateOnly LastDay { get; }
      public static DateOnly LastDayOf(PhaseStatus status, DateOnly start, int weeks, DateOnly? endedOn, DateOnly today);
      public static PlannedSchedule Of(Phase phase, IEnumerable<SessionMove> moves, DateOnly today);                     // phiên bản từng ngày
      public static PlannedSchedule Fixed(Guid phaseId, DateOnly start, DateOnly lastDay, PlanContent content, IEnumerable<SessionMove> moves);
      public bool Contains(DateOnly day);
      public PlanContent ContentOn(DateOnly day);
      public CheckInMetric DailyMetricsOn(DateOnly day);
      public IReadOnlyList<PlannedSession> Sessions(DateOnly from, DateOnly to);
  }
  // ── Domain/Tracking/DashboardSnapshot.cs — StudentSnapshot thêm ─────────────────────────────────
  public PlannedSchedule? RunningSchedule { get; init; }
  public IReadOnlySet<DateOnly> CheckInDays { get; init; }        // ngày có check-in trong (hôm kia, hôm qua)
  public IReadOnlySet<DateOnly> LoggedDays { get; init; }         // ngày có nhật ký (mọi trạng thái) của phase đang chạy, hôm kia/hôm qua
  public IReadOnlyList<int> SubmittedReviewWeeks { get; init; }   // tuần các review Đã nộp
  public StudentAction? LastAction { get; init; }                 // hành động mới nhất của học viên (review, check-in, nhật ký)
  // ── CoachTaskRules thêm ─────────────────────────────────────────────────────────────────────────
  public static StudentAction? LastActivityOf(StudentSnapshot student);
  ```

**Owns:** `@BR-f08-dashboard-tien-do-006`, `@BR-f08-dashboard-tien-do-007`, `@BR-f08-dashboard-tien-do-008`, `@BR-f08-dashboard-tien-do-016` | `@ADR-f08-dashboard-tien-do-003`

**Lệch / Giả định:**
- Thứ tự trong nhóm "Thiếu log, check-in": việc thiếu check-in đứng trước việc thiếu nhật ký (spec BR-010 gộp chung một mức).
- Ngày học viên chưa có check-in nhưng KHÔNG có chỉ số hằng ngày nào được theo dõi vào ngày đó thì không xét (BR-006 ❌ "chỉ theo dõi vòng eo"); chỉ số hằng ngày lấy theo phiên bản có hiệu lực vào chính ngày đó.
- Review "nộp trễ hạn": F08 không lưu cờ trễ (tech-design §3 Data Model) — dựng dữ liệu chỉ khác thời điểm nộp.

- [x] **Step 1: Domain test `PlannedSchedule` (đỏ)**

`backend/tests/Coaching.Domain.Tests/Tracking/PlannedScheduleTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class PlannedScheduleTests
{
    private static readonly Guid Coach = Guid.NewGuid();

    /// <summary>Phase 2 từ thứ Ba 10/11, 4 tuần: T2 Push, T3 Pull, T5 Upper, T6 Legs, T7 Lower; phát hành ngày <paramref name="today"/> (Bản 1).</summary>
    private static Phase Running(DateOnly today)
    {
        var phase = PhaseFixtures.Publishable(D(11, 10), name: "Phase 2");
        phase.Publish(today, programHasRunning: false, startToday: false, new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)), Coach);
        return phase;
    }

    // @ADR-f08-dashboard-tien-do-003 @BR-f08-dashboard-tien-do-019: lịch mỗi ngày theo phiên bản hiệu lực ngày đó (Phase.VersionOn) — Bản 2 từ thứ Tư 18/11
    // bỏ buổi thứ Sáu → tuần 2 còn 4 buổi, tuần 1 vẫn 5
    [Fact]
    public void ADR003_Sessions_follow_the_version_in_effect_on_each_day()
    {
        var phase = Running(D(11, 18));
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { Sessions = content.Sessions.Where(s => s.Weekday != 4).ToList(), SessionsPerWeek = 4 },
            D(11, 18), "Bỏ buổi thứ Sáu", D(11, 18), Coach, new DateTimeOffset(2026, 11, 18, 9, 0, 0, TimeSpan.FromHours(7)));

        var schedule = PlannedSchedule.Of(phase, [], D(11, 24));

        Assert.Equal(5, schedule.Sessions(D(11, 10), D(11, 16)).Count);
        Assert.Equal(new[] { D(11, 17), D(11, 19), D(11, 21), D(11, 23) }, schedule.Sessions(D(11, 17), D(11, 23)).Select(s => s.Date));
        Assert.Equal("Pull", schedule.Sessions(D(11, 17), D(11, 17)).Single().Name);
    }

    // @ADR-f08-dashboard-tien-do-003: phase chưa có phiên bản (dựng trước F06b / seed) → nội dung hiện tại
    [Fact]
    public void ADR003_Phase_without_versions_uses_its_current_content()
    {
        var phase = PhaseFixtures.Publishable(D(11, 10), name: "Phase 2");
        typeof(Phase).GetProperty(nameof(Phase.Status))!.SetValue(phase, PhaseStatus.Running);

        Assert.Equal(5, PlannedSchedule.Of(phase, [], D(11, 24)).Sessions(D(11, 10), D(11, 16)).Count);
    }

    // @ADR-f08-dashboard-tien-do-002 @ADR-f08-dashboard-tien-do-003: buổi dời vẫn là một buổi, xét theo ngày mới
    [Fact]
    public void ADR003_A_moved_session_counts_once_on_its_new_day()
    {
        var phaseId = Guid.NewGuid();
        var schedule = PlannedSchedule.Fixed(phaseId, D(11, 23), D(12, 20),
            new PlanContent([new WeeklySession(5, "Lower")], CheckInMetric.Weight, ActivityTargets.Empty),
            [SessionMove.Create(phaseId, D(12, 5), D(12, 7)), SessionMove.Create(Guid.NewGuid(), D(11, 28), D(11, 30))]);

        Assert.Empty(schedule.Sessions(D(12, 5), D(12, 6)));
        Assert.Equal(new PlannedSession(D(12, 7), "Lower"), Assert.Single(schedule.Sessions(D(12, 7), D(12, 7))));
        Assert.Equal(4, schedule.Sessions(D(11, 23), D(12, 20)).Count);
    }

    // @ADR-f08-dashboard-tien-do-003 (BR-f08-dashboard-tien-do-029): phase đang chạy giữ ngày quá hạn tới khi coach kết thúc; đã kết thúc → tới EndedOn
    [Fact]
    public void ADR003_Running_phase_keeps_overdue_days_and_an_ended_phase_stops_at_its_end()
    {
        Assert.Equal(D(12, 10), PlannedSchedule.LastDayOf(PhaseStatus.Running, D(11, 10), 4, null, D(12, 10)));
        Assert.Equal(D(12, 7), PlannedSchedule.LastDayOf(PhaseStatus.Running, D(11, 10), 4, null, D(12, 1)));
        Assert.Equal(D(12, 7), PlannedSchedule.LastDayOf(PhaseStatus.Ended, D(11, 10), 4, D(12, 7), D(12, 10)));
        Assert.Equal(D(12, 1), PlannedSchedule.LastDayOf(PhaseStatus.Ended, D(11, 10), 4, D(12, 1), D(12, 10)));
        Assert.Equal(D(12, 7), PlannedSchedule.LastDayOf(PhaseStatus.Scheduled, D(11, 10), 4, null, D(12, 10)));
    }

    // @ADR-f08-dashboard-tien-do-003 @BR-f08-dashboard-tien-do-006: chỉ số hằng ngày = theo dõi trừ vòng eo (hằng tuần); ngoài phase → không có
    [Fact]
    public void ADR003_Daily_metrics_exclude_the_weekly_waist_and_days_outside_the_phase()
    {
        var phaseId = Guid.NewGuid();
        PlannedSchedule With(CheckInMetric metrics) =>
            PlannedSchedule.Fixed(phaseId, D(11, 23), D(12, 20), new PlanContent([], metrics, ActivityTargets.Empty), []);

        Assert.Equal(CheckInMetric.Weight, With(CheckInMetric.Weight | CheckInMetric.Waist).DailyMetricsOn(D(12, 6)));
        Assert.Equal(CheckInMetric.None, With(CheckInMetric.Waist).DailyMetricsOn(D(12, 6)));
        Assert.Equal(CheckInMetric.None, With(CheckInMetric.Weight).DailyMetricsOn(D(11, 22)));
        Assert.Equal(CheckInMetric.None, With(CheckInMetric.Weight).DailyMetricsOn(D(12, 21)));
    }
}
```

- [x] **Step 2: Domain test việc dựa trên dữ liệu học viên (đỏ)**

Thêm vào cuối lớp `TrackingFixtures` (`backend/tests/Coaching.Domain.Tests/Tracking/TrackingFixtures.cs`):

```csharp
    /// <summary>Lịch cố định của <paramref name="phase"/>: buổi theo thứ, chỉ số theo dõi, dời buổi; ngày cuối theo <see cref="PlannedSchedule.LastDayOf"/>.</summary>
    public static PlannedSchedule Fixed(PhaseSnapshot phase, CheckInMetric metrics, IReadOnlyList<(string Name, int Weekday)> sessions, DateOnly today,
        IReadOnlyList<SessionMove>? moves = null) =>
        PlannedSchedule.Fixed(phase.Id, phase.StartDate, PlannedSchedule.LastDayOf(phase.Status, phase.StartDate, phase.Weeks, phase.EndedOn, today),
            new PlanContent(sessions.Select(s => new WeeklySession(s.Weekday, s.Name)).ToList(), metrics, ActivityTargets.Empty), moves ?? Array.Empty<SessionMove>());

    /// <summary>Học viên có phase đang chạy <paramref name="running"/> kèm dữ liệu theo dõi hai ngày qua.</summary>
    public static StudentSnapshot Tracking(PhaseSnapshot running, PlannedSchedule schedule, IEnumerable<DateOnly>? checkIns = null,
        IEnumerable<DateOnly>? logged = null, IReadOnlyList<int>? reviews = null, CoachingStatus coaching = CoachingStatus.Active,
        IReadOnlyList<PhaseSnapshot>? others = null) =>
        Student([running, .. others ?? Array.Empty<PhaseSnapshot>()], coaching, pausedSince: coaching == CoachingStatus.Paused ? D(12, 1) : null) with
        {
            RunningSchedule = schedule,
            CheckInDays = (checkIns ?? Enumerable.Empty<DateOnly>()).ToHashSet(),
            LoggedDays = (logged ?? Enumerable.Empty<DateOnly>()).ToHashSet(),
            SubmittedReviewWeeks = reviews ?? Array.Empty<int>(),
        };
```

`backend/tests/Coaching.Domain.Tests/Tracking/CoachTaskRulesTrackingTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>"Hôm nay" thứ Hai 07/12/2026 — hôm qua Chủ nhật 06/12, hôm kia thứ Bảy 05/12.</summary>
public sealed class CoachTaskRulesTrackingTests
{
    private static readonly DateOnly Today = D(12, 7);
    private static readonly IReadOnlyList<(string, int)> MondayOnly = [("Push", 0)];

    private static CoachTask? TaskOf(StudentSnapshot student, CoachTaskKind kind) =>
        CoachTaskRules.Evaluate(student, Today).Tasks.SingleOrDefault(t => t.Kind == kind);

    private static StudentSnapshot WeightTracked(DateOnly start, IEnumerable<DateOnly>? checkIns = null, CoachingStatus coaching = CoachingStatus.Active)
    {
        var running = Running(start);
        return Tracking(running, Fixed(running, CheckInMetric.Weight, MondayOnly, Today), checkIns, coaching: coaching);
    }

    // @BR-f08-dashboard-tien-do-006: không check-in hôm kia và hôm qua (kể cả Chủ nhật nghỉ tập) → "Thiếu check-in 2 ngày"
    [Fact]
    public void BR006_Missing_check_ins_count_yesterday_and_the_day_before_even_on_rest_days()
    {
        Assert.Equal(2, TaskOf(WeightTracked(D(11, 23)), CoachTaskKind.MissingCheckIn)!.Days);
        Assert.Null(TaskOf(WeightTracked(D(11, 23)), CoachTaskKind.MissingLog));
    }

    // @BR-f08-dashboard-tien-do-006: phase bắt đầu hôm qua → chỉ xét hôm qua; bắt đầu hôm nay → không ngày nào để xét
    [Fact]
    public void BR006_Only_days_inside_the_phase_are_checked()
    {
        Assert.Equal(1, TaskOf(WeightTracked(D(12, 6)), CoachTaskKind.MissingCheckIn)!.Days);
        Assert.Null(TaskOf(WeightTracked(D(12, 7)), CoachTaskKind.MissingCheckIn));
    }

    // @BR-f08-dashboard-tien-do-006: có check-in (dù chỉ một chỉ số) là đã check-in; hôm nay không xét
    [Fact]
    public void BR006_Any_check_in_counts_and_today_is_not_checked() =>
        Assert.Null(TaskOf(WeightTracked(D(11, 23), [D(12, 5), D(12, 6)]), CoachTaskKind.MissingCheckIn));

    // @BR-f08-dashboard-tien-do-006: chỉ theo dõi vòng eo / Tạm dừng → không xét thiếu check-in
    [Fact]
    public void BR006_Waist_only_phase_or_paused_student_is_not_checked()
    {
        var running = Running(D(11, 23));

        Assert.Null(TaskOf(Tracking(running, Fixed(running, CheckInMetric.Waist, MondayOnly, Today)), CoachTaskKind.MissingCheckIn));
        Assert.Null(TaskOf(WeightTracked(D(11, 23), coaching: CoachingStatus.Paused), CoachTaskKind.MissingCheckIn));
    }

    // @BR-f08-dashboard-tien-do-029 (qua dashboard): phase đang chạy quá hạn — ngày quá hạn vẫn xét thiếu check-in
    [Fact]
    public void BR006_Overdue_days_of_a_running_phase_are_still_checked()
    {
        var running = Running(D(11, 10)); // kết thúc dự kiến 07/12
        var today = D(12, 10);
        var student = Tracking(running, Fixed(running, CheckInMetric.Weight, MondayOnly, today));

        Assert.Equal(2, CoachTaskRules.Evaluate(student, today).Tasks.Single(t => t.Kind == CoachTaskKind.MissingCheckIn).Days);
    }

    // @BR-f08-dashboard-tien-do-007: buổi dự kiến hôm kia / hôm qua chưa có nhật ký (mọi trạng thái là đã ghi); buổi dời xét theo ngày mới; hôm nay không xét
    [Fact]
    public void BR007_Planned_session_without_any_log_is_missing()
    {
        var running = Running(D(11, 23));
        var sunday = Fixed(running, CheckInMetric.Weight, [("Pull", 6)], Today);
        var saturdayMovedToToday = Fixed(running, CheckInMetric.Weight, [("Lower", 5)], Today, [SessionMove.Create(running.Id, D(12, 5), Today)]);
        var todayOnly = Fixed(running, CheckInMetric.Weight, MondayOnly, Today);
        DateOnly[] checkedIn = [D(12, 5), D(12, 6)];

        Assert.Equal(1, TaskOf(Tracking(running, sunday, checkedIn), CoachTaskKind.MissingLog)!.Sessions);
        Assert.Null(TaskOf(Tracking(running, sunday, checkedIn, logged: [D(12, 6)]), CoachTaskKind.MissingLog));
        Assert.Null(TaskOf(Tracking(running, saturdayMovedToToday, checkedIn), CoachTaskKind.MissingLog));
        Assert.Null(TaskOf(Tracking(running, todayOnly, checkedIn), CoachTaskKind.MissingLog));
    }

    // @BR-f08-dashboard-tien-do-008: nhiều review Đã nộp → một việc, các tuần tăng dần; Tạm dừng vẫn có; đã kết thúc coaching thì không
    [Fact]
    public void BR008_Submitted_reviews_make_one_task_with_their_weeks()
    {
        var running = Running(D(11, 23));
        var schedule = Fixed(running, CheckInMetric.None, MondayOnly, Today);

        Assert.Equal(new[] { 2, 3 }, TaskOf(Tracking(running, schedule, reviews: [3, 2, 3]), CoachTaskKind.Review)!.Weeks);
        Assert.NotNull(TaskOf(Tracking(running, schedule, reviews: [2], coaching: CoachingStatus.Paused), CoachTaskKind.Review));
        Assert.Null(TaskOf(Tracking(running, schedule, reviews: [2], coaching: CoachingStatus.Ended), CoachTaskKind.Review));
    }

    // @BR-f08-dashboard-tien-do-010: review chờ xem → thiếu check-in → sắp hết phase → chưa có phase kế tiếp
    [Fact]
    public void BR010_Review_comes_first_then_missing_check_in_then_ending_then_no_next()
    {
        var running = Running(D(11, 14)); // kết thúc 11/12 — còn 4 ngày
        var student = Tracking(running, Fixed(running, CheckInMetric.Weight, MondayOnly, Today), [D(12, 5)], reviews: [3]);

        Assert.Equal(new[] { CoachTaskKind.Review, CoachTaskKind.MissingCheckIn, CoachTaskKind.Ending, CoachTaskKind.NoNext },
            Kinds(CoachTaskRules.Evaluate(student, Today)));
    }

    // @BR-f08-dashboard-tien-do-016: hành động mới nhất của học viên; chưa kích hoạt → lần gửi thông tin đăng nhập; đã kích hoạt chưa làm gì → không có
    [Fact]
    public void BR016_Last_activity_is_the_latest_student_action_or_the_last_credentials_for_a_pending_account()
    {
        var sent = new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.FromHours(7));
        var review = new StudentAction(StudentActionKind.ReviewSubmitted, new DateTimeOffset(2026, 11, 23, 7, 30, 0, TimeSpan.FromHours(7)), Week: 2);

        Assert.Equal(new StudentAction(StudentActionKind.CredentialsSent, sent),
            CoachTaskRules.Evaluate(Student(account: AccountStatus.PendingActivation) with { CredentialsSentAt = sent }, Today).LastActivity);
        Assert.Equal(review, CoachTaskRules.Evaluate(Student() with { LastAction = review }, Today).LastActivity);
        Assert.Null(CoachTaskRules.Evaluate(Student(), Today).LastActivity);
    }
}
```

- [x] **Step 3: Chạy test để thấy đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PlannedScheduleTests|FullyQualifiedName~CoachTaskRulesTrackingTests"`
Expected: FAIL biên dịch — `The type or namespace name 'PlannedSchedule' could not be found`.

- [x] **Step 4: Domain — `PlannedSchedule`**

`backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>Một buổi của lịch tuần mẫu: thứ (0 = Thứ Hai … 6 = Chủ nhật) và tên buổi.</summary>
public sealed record WeeklySession(int Weekday, string Name);

/// <summary>Nội dung giáo án cần để lập lịch một ngày: lịch tuần mẫu (buổi đã xếp thứ), chỉ số check-in theo dõi, chỉ tiêu.</summary>
public sealed record PlanContent(IReadOnlyList<WeeklySession> Sessions, CheckInMetric Metrics, ActivityTargets Targets)
{
    /// <summary>Nội dung bản chụp của một phiên bản (F06b).</summary>
    public static PlanContent Of(PhaseContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new PlanContent(
            content.Sessions.Where(s => s.Weekday is not null).Select(s => new WeeklySession(s.Weekday!.Value, s.Name)).ToList(),
            content.CheckInMetrics, content.Targets);
    }

    /// <summary>Nội dung đang áp dụng (bảng nội dung của phase — ADR-f06b-phien-ban-giao-an-002).</summary>
    public static PlanContent Of(Phase phase)
    {
        ArgumentNullException.ThrowIfNull(phase);
        return new PlanContent(
            phase.Sessions.Where(s => s.Weekday is not null).Select(s => new WeeklySession(s.Weekday!.Value, s.Name)).ToList(),
            phase.CheckInMetrics, phase.Targets);
    }
}

/// <summary>Một buổi dự kiến: ngày (đã áp dời buổi) và tên buổi.</summary>
public sealed record PlannedSession(DateOnly Date, string Name);

/// <summary>
/// @ADR-f08-dashboard-tien-do-003 NFR-f08-dashboard-tien-do-004: NGUỒN DUY NHẤT của "ngày nào có buổi dự kiến" và "chỉ số hằng ngày nào được theo dõi"
/// của một phase — dashboard (thiếu log/check-in) và tiến độ (buổi dự kiến, chỉ tiêu) đều dùng lớp này. Nội dung mỗi ngày theo phiên bản có hiệu lực
/// ngày đó (Phase.VersionOn — nguồn duy nhất của F06b); buổi dời (SessionMove) vẫn là một buổi, xét theo ngày mới (@ADR-f08-dashboard-tien-do-002).
/// </summary>
public sealed class PlannedSchedule
{
    private readonly Func<DateOnly, PlanContent> _contentOn;
    private readonly IReadOnlyList<SessionMove> _moves;

    private PlannedSchedule(DateOnly start, DateOnly lastDay, Func<DateOnly, PlanContent> contentOn, IEnumerable<SessionMove> moves)
    {
        Start = start;
        LastDay = lastDay;
        _contentOn = contentOn;
        _moves = moves.ToList();
    }

    public DateOnly Start { get; }

    /// <summary>Ngày cuối thuộc phase (xem <see cref="LastDayOf"/>).</summary>
    public DateOnly LastDay { get; }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-029: phase Đang chạy giữ các ngày quá hạn tới hôm nay (coach chưa kết thúc); phase Đã kết thúc dừng ở ngày kết thúc
    /// thực tế; phase chưa chạy = ngày kết thúc dự kiến.
    /// </summary>
    public static DateOnly LastDayOf(PhaseStatus status, DateOnly start, int weeks, DateOnly? endedOn, DateOnly today)
    {
        var planned = PhaseCalendar.EndDate(start, weeks);
        return status switch
        {
            PhaseStatus.Ended => endedOn ?? planned,
            PhaseStatus.Running => today > planned ? today : planned,
            _ => planned,
        };
    }

    /// <summary>@BR-f08-dashboard-tien-do-019: lịch theo phiên bản có hiệu lực từng ngày; phase chưa có phiên bản → nội dung hiện tại.</summary>
    public static PlannedSchedule Of(Phase phase, IEnumerable<SessionMove> moves, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(moves);
        var current = PlanContent.Of(phase);
        return new PlannedSchedule(phase.StartDate, LastDayOf(phase.Status, phase.StartDate, phase.Weeks, phase.EndedOn, today),
            day => phase.VersionOn(day) is { } version ? PlanContent.Of(version.Content) : current,
            moves.Where(m => m.PhaseId == phase.Id));
    }

    /// <summary>
    /// @ADR-f08-dashboard-tien-do-004: một nội dung cho mọi ngày — dashboard dùng khi không có phiên bản nào hiệu lực trong (hôm kia, hôm nay] (bảng nội
    /// dung = nội dung của mọi ngày được xét).
    /// </summary>
    public static PlannedSchedule Fixed(Guid phaseId, DateOnly start, DateOnly lastDay, PlanContent content, IEnumerable<SessionMove> moves)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(moves);
        return new PlannedSchedule(start, lastDay, _ => content, moves.Where(m => m.PhaseId == phaseId));
    }

    public bool Contains(DateOnly day) => day >= Start && day <= LastDay;

    public PlanContent ContentOn(DateOnly day) => _contentOn(day);

    /// <summary>@BR-f08-dashboard-tien-do-006: chỉ số hằng ngày (trừ vòng eo — hằng tuần) theo dõi vào ngày đó; ngày ngoài phase → None.</summary>
    public CheckInMetric DailyMetricsOn(DateOnly day) =>
        Contains(day)
            ? CheckInMetrics.Order
                .Where(m => ContentOn(day).Metrics.HasFlag(m) && CheckInMetrics.FrequencyOf(m) == CheckInFrequency.Daily)
                .Aggregate(CheckInMetric.None, (all, m) => all | m)
            : CheckInMetric.None;

    /// <summary>
    /// @BR-f08-dashboard-tien-do-007 @BR-f08-dashboard-tien-do-019: buổi dự kiến có ngày (sau khi dời) trong [<paramref name="from"/>, <paramref name="to"/>] ∩
    /// phase. Mỗi buổi đúng một lần: ngày gốc đã dời đi không còn buổi; buổi dời tới được tính ở ngày mới.
    /// </summary>
    public IReadOnlyList<PlannedSession> Sessions(DateOnly from, DateOnly to)
    {
        var lo = from > Start ? from : Start;
        var hi = to < LastDay ? to : LastDay;
        var movedFrom = _moves.Select(m => m.FromDate).ToHashSet();
        var result = new List<PlannedSession>();
        for (var day = lo; day <= hi; day = day.AddDays(1))
        {
            if (!movedFrom.Contains(day) && SessionOn(day) is { } name)
                result.Add(new PlannedSession(day, name));
        }
        foreach (var move in _moves)
        {
            if (move.ToDate >= lo && move.ToDate <= hi && Contains(move.FromDate) && SessionOn(move.FromDate) is { } name)
                result.Add(new PlannedSession(move.ToDate, name));
        }
        return result.OrderBy(s => s.Date).ToList();
    }

    private string? SessionOn(DateOnly day)
    {
        var weekday = PhaseSession.WeekdayOf(day);
        return ContentOn(day).Sessions.FirstOrDefault(s => s.Weekday == weekday)?.Name;
    }
}
```

- [x] **Step 5: Domain — snapshot thêm dữ liệu, `CoachTaskRules` thêm việc theo dữ liệu**

Trong `backend/src/Coaching.Domain/Tracking/DashboardSnapshot.cs`, thêm vào cuối record `StudentSnapshot` (sau `CredentialsSentAt`):

```csharp

    /// <summary>@ADR-f08-dashboard-tien-do-003: lịch dự kiến của phase đang chạy; null = không có phase chạy.</summary>
    public PlannedSchedule? RunningSchedule { get; init; }

    /// <summary>@BR-f08-dashboard-tien-do-006: ngày có check-in (bất kỳ chỉ số nào) trong hôm kia / hôm qua.</summary>
    public IReadOnlySet<DateOnly> CheckInDays { get; init; } = new HashSet<DateOnly>();

    /// <summary>@BR-f08-dashboard-tien-do-007: ngày có nhật ký (Lưu dở / Hoàn thành / Bỏ buổi) của phase đang chạy trong hôm kia / hôm qua.</summary>
    public IReadOnlySet<DateOnly> LoggedDays { get; init; } = new HashSet<DateOnly>();

    /// <summary>@BR-f08-dashboard-tien-do-008: tuần của các review đang Đã nộp.</summary>
    public IReadOnlyList<int> SubmittedReviewWeeks { get; init; } = [];

    /// <summary>@BR-f08-dashboard-tien-do-016: hành động mới nhất do học viên làm (nộp review, check-in, ghi / cập nhật nhật ký) theo thời điểm thao tác.</summary>
    public StudentAction? LastAction { get; init; }
```

Thay toàn bộ `backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs` bằng:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-004: hàm thuần xếp việc cần xử lý cho MỘT học viên từ snapshot đã nạp sẵn — không truy vấn, test được bằng unit test.
/// "Hôm nay" là ngày giờ Việt Nam do handler lấy từ IClock (NFR-f08-dashboard-tien-do-003).
/// </summary>
public static class CoachTaskRules
{
    /// <summary>@BR-f08-dashboard-tien-do-001: còn từ 0 đến 7 ngày.</summary>
    public const int EndingWindowDays = 7;

    public static StudentTasks Evaluate(StudentSnapshot student, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(student);
        var phases = student.Phases;
        var running = phases.FirstOrDefault(p => p.Status == PhaseStatus.Running);
        var current = CurrentPhase(phases);
        var position = PositionOf(student, current, today);
        var lastActivity = LastActivityOf(student);
        var tasks = new List<CoachTask>();

        // @BR-f08-dashboard-tien-do-010: học viên đã kết thúc coaching → "Không có việc", không thuộc nhóm nào (spec OQ-04)
        if (student.CoachingStatus == CoachingStatus.Ended)
            return new StudentTasks(current, position, tasks, lastActivity);

        // @BR-f08-dashboard-tien-do-008: review Đã nộp — một việc cho mọi review, nêu số review và các tuần
        if (student.SubmittedReviewWeeks.Count > 0)
            tasks.Add(new CoachTask(CoachTaskKind.Review, Weeks: student.SubmittedReviewWeeks.Distinct().Order().ToList()));

        if (running is not null)
        {
            var next = NextAfter(phases, running);
            var daysLeft = running.EndDate.DayNumber - today.DayNumber;
            // @BR-f08-dashboard-tien-do-002 @BR-f08-dashboard-tien-do-003: qua ngày kết thúc dự kiến, coach chưa kết thúc → số ngày quá hạn + phase kế tiếp
            if (daysLeft < 0)
                tasks.Add(new CoachTask(CoachTaskKind.Overdue, Days: -daysLeft, NextPhase: next));
            // @BR-f08-dashboard-tien-do-001: còn 0…7 ngày (kể cả học viên Tạm dừng)
            else if (daysLeft <= EndingWindowDays)
                tasks.Add(new CoachTask(CoachTaskKind.Ending));
            // @BR-f08-dashboard-tien-do-004: không có phase kế tiếp (kể cả khi đã quá hạn)
            if (next is null)
                tasks.Add(new CoachTask(CoachTaskKind.NoNext));

            // @BR-f08-dashboard-tien-do-006 @BR-f08-dashboard-tien-do-007: chỉ học viên Đang coaching (Tạm dừng thì không — OQ-04); xét hôm kia và hôm qua,
            // ngày nằm trong phase (ngày quá hạn vẫn thuộc phase — BR-f08-dashboard-tien-do-029); hôm nay không xét
            if (student.CoachingStatus == CoachingStatus.Active && student.RunningSchedule is { } schedule)
            {
                DateOnly[] days = [today.AddDays(-2), today.AddDays(-1)];
                var missingCheckIns = days.Count(d => schedule.DailyMetricsOn(d) != CheckInMetric.None && !student.CheckInDays.Contains(d));
                if (missingCheckIns > 0)
                    tasks.Add(new CoachTask(CoachTaskKind.MissingCheckIn, Days: missingCheckIns));
                // @ADR-f08-dashboard-tien-do-002: buổi dự kiến khớp nhật ký theo ngày (buổi dời xét theo ngày mới)
                var missingLogs = schedule.Sessions(days[0], days[1]).Count(s => !student.LoggedDays.Contains(s.Date));
                if (missingLogs > 0)
                    tasks.Add(new CoachTask(CoachTaskKind.MissingLog, Sessions: missingLogs));
            }
        }
        // @BR-f08-dashboard-tien-do-005: không phase nào đang chạy, Nháp hoặc Đã lên lịch
        else if (!phases.Any(IsUpcoming))
        {
            tasks.Add(new CoachTask(phases.Count == 0 ? CoachTaskKind.NoPhase : CoachTaskKind.NoNext));
        }

        // @BR-f08-dashboard-tien-do-009
        if (student.AccountStatus == AccountStatus.PendingActivation)
            tasks.Add(new CoachTask(CoachTaskKind.Pending));

        // @BR-f08-dashboard-tien-do-010: thứ tự ưu tiên = thứ tự khai báo CoachTaskKind (OrderBy ổn định)
        return new StudentTasks(current, position, tasks.OrderBy(t => t.Kind).ToList(), lastActivity);
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-016: tài khoản chưa kích hoạt → lần gửi thông tin đăng nhập gần nhất; còn lại → hành động mới nhất do chính học viên làm
    /// (hành động của coach không tính). Không có → null ("Chưa có hoạt động").
    /// </summary>
    public static StudentAction? LastActivityOf(StudentSnapshot student)
    {
        ArgumentNullException.ThrowIfNull(student);
        if (student.AccountStatus == AccountStatus.PendingActivation)
            return student.CredentialsSentAt is { } sent ? new StudentAction(StudentActionKind.CredentialsSent, sent) : null;
        return student.LastAction;
    }

    /// <summary>@BR-f08-dashboard-tien-do-017 (BR-f08-dashboard-tien-do-013): phase đang chạy, nếu không có thì Nháp/Đã lên lịch bắt đầu sớm nhất.</summary>
    public static PhaseSnapshot? CurrentPhase(IReadOnlyList<PhaseSnapshot> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        return phases.FirstOrDefault(p => p.Status == PhaseStatus.Running)
            ?? phases.Where(IsUpcoming).OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault();
    }

    /// <summary>Spec §1: phase kế tiếp = Nháp/Đã lên lịch có ngày bắt đầu sớm nhất sau phase đang chạy (@BR-f08-dashboard-tien-do-003).</summary>
    public static PhaseSnapshot? NextAfter(IReadOnlyList<PhaseSnapshot> phases, PhaseSnapshot running)
    {
        ArgumentNullException.ThrowIfNull(phases);
        ArgumentNullException.ThrowIfNull(running);
        return phases.Where(p => IsUpcoming(p) && p.StartDate > running.StartDate)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-017: Tạm dừng → ngày bắt đầu tạm dừng; không phase → chưa có phase; Nháp/Đã lên lịch → bắt đầu; đang chạy → quá hạn N
    /// ngày / tuần cuối kèm ngày kết thúc / tuần n kèm khoảng ngày của tuần.
    /// </summary>
    public static PhasePosition PositionOf(StudentSnapshot student, PhaseSnapshot? current, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(student);
        if (student.CoachingStatus == CoachingStatus.Paused && student.PausedSince is { } since)
            return new PhasePosition(PositionKind.Paused, Date: since);
        if (current is null)
            return new PhasePosition(PositionKind.None);
        if (current.Status != PhaseStatus.Running)
            return new PhasePosition(PositionKind.StartsOn, Date: current.StartDate);
        if (today > current.EndDate)
            return new PhasePosition(PositionKind.Overdue, Days: today.DayNumber - current.EndDate.DayNumber);

        var week = Math.Max(0, today.DayNumber - current.StartDate.DayNumber) / 7 + 1;
        if (week >= current.Weeks)
            return new PhasePosition(PositionKind.LastWeek, current.Weeks, current.Weeks, Date: current.EndDate);
        var from = current.StartDate.AddDays(7 * (week - 1));
        return new PhasePosition(PositionKind.Week, week, current.Weeks, from, from.AddDays(6));
    }

    private static bool IsUpcoming(PhaseSnapshot phase) => phase.Status is PhaseStatus.Draft or PhaseStatus.Scheduled;
}
```

- [x] **Step 6: Chạy Domain test — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~Tracking"`
Expected: PASS (TrackingEntityTests, CoachTaskRulesPhaseTests, PlannedScheduleTests 5, CoachTaskRulesTrackingTests 10).

- [x] **Step 7: Infrastructure — thay toàn bộ `DashboardSnapshotReader`**

`backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs`:

```csharp
using System.Diagnostics;
using Coaching.Application.Abstractions;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Coaching.Infrastructure.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-004 NFR-f08-dashboard-tien-do-001: snapshot mọi học viên của coach bằng 10 truy vấn cố định (+2 truy vấn tách khi có phase
/// đang chạy mang phiên bản hiệu lực trong (hôm kia, hôm nay]) — không truy vấn riêng từng học viên. NFR-f08-dashboard-tien-do-002: mọi truy vấn lọc
/// CoachId. Log thời gian để so NFR-001 trên staging.
/// </summary>
internal sealed class DashboardSnapshotReader(AppDbContext db, IClock clock, ILogger<DashboardSnapshotReader> logger) : IDashboardSnapshotReader
{
    public async Task<IReadOnlyList<StudentSnapshot>> ReadAsync(Guid coachId, DateOnly today, CancellationToken ct = default)
    {
        var started = Stopwatch.GetTimestamp();
        var dayBefore = today.AddDays(-2);
        var yesterday = today.AddDays(-1);

        // 1. học viên của coach
        var students = await db.Students.AsNoTracking()
            .Where(s => s.CoachId == coachId)
            .Select(s => new { s.Id, s.FullName, s.Email, s.SearchKey, s.CoachingStatus, s.AccountStatus, s.CredentialsSentAt })
            .ToListAsync(ct);

        // 2. @BR-f08-dashboard-tien-do-017: các lần chuyển sang Tạm dừng
        var pauses = await db.Students.AsNoTracking()
            .Where(s => s.CoachId == coachId)
            .SelectMany(s => s.StatusHistory.Where(h => h.ToStatus == CoachingStatus.Paused).Select(h => new { StudentId = s.Id, h.At }))
            .ToListAsync(ct);

        // 3. phase — chỉ dòng Phases
        var phases = await db.Phases.AsNoTracking()
            .Where(p => p.CoachId == coachId)
            .Select(p => new PhaseRow(p.Id, p.StudentId, p.Name, p.Status, p.StartDate, p.Weeks, p.EndedOn, p.CheckInMetrics))
            .ToListAsync(ct);

        // 4. lịch tuần mẫu của phase đang chạy (bảng nội dung = phiên bản áp dụng hôm nay — ADR-f06b-phien-ban-giao-an-002)
        var templates = (await db.Phases.AsNoTracking()
                .Where(p => p.CoachId == coachId && p.Status == PhaseStatus.Running)
                .SelectMany(p => p.Sessions.Where(s => s.Weekday != null).Select(s => new { PhaseId = p.Id, Weekday = s.Weekday!.Value, s.Name }))
                .ToListAsync(ct))
            .ToLookup(x => x.PhaseId, x => new WeeklySession(x.Weekday, x.Name));

        // 5. @ADR-f08-dashboard-tien-do-004: phase đang chạy có phiên bản hiệu lực trong (hôm kia, hôm nay] → nạp aggregate (nội dung từng ngày khác bảng)
        var versioned = (await db.Phases.AsNoTracking()
                .Where(p => p.CoachId == coachId && p.Status == PhaseStatus.Running
                    && p.Versions.Any(v => v.EffectiveDate > dayBefore && v.EffectiveDate <= today
                        && (v.Status == PhaseVersionStatus.Applied || v.Status == PhaseVersionStatus.Pending)))
                .Include(p => p.Sessions)
                .Include(p => p.Versions)
                .AsSplitQuery()
                .ToListAsync(ct))
            .ToDictionary(p => p.Id);

        // 6. @BR-f08-dashboard-tien-do-006: check-in hôm kia + hôm qua
        var checkIns = await (from c in db.CheckIns.AsNoTracking()
                              join s in db.Students on c.StudentId equals s.Id
                              where s.CoachId == coachId && c.Date >= dayBefore && c.Date <= yesterday
                              select new { c.StudentId, c.Date })
            .ToListAsync(ct);

        // 7. @BR-f08-dashboard-tien-do-007: nhật ký hôm kia + hôm qua của phase đang chạy (mọi trạng thái)
        var logs = await (from l in db.SessionLogs.AsNoTracking()
                          join p in db.Phases on l.PhaseId equals p.Id
                          where p.CoachId == coachId && p.Status == PhaseStatus.Running && l.Date >= dayBefore && l.Date <= yesterday
                          select new { l.PhaseId, l.Date })
            .ToListAsync(ct);

        // 8. @ADR-f08-dashboard-tien-do-002: dời buổi của phase đang chạy
        var moves = (await (from m in db.SessionMoves.AsNoTracking()
                            join p in db.Phases on m.PhaseId equals p.Id
                            where p.CoachId == coachId && p.Status == PhaseStatus.Running
                            select m)
                .ToListAsync(ct))
            .ToLookup(m => m.PhaseId);

        // 9. @BR-f08-dashboard-tien-do-008: review Đã nộp
        var submitted = await (from r in db.WeeklyReviews.AsNoTracking()
                               join s in db.Students on r.StudentId equals s.Id
                               where s.CoachId == coachId && r.Status == WeeklyReviewStatus.Submitted
                               select new { r.StudentId, r.WeekNumber })
            .ToListAsync(ct);

        // 10. @BR-f08-dashboard-tien-do-016: hành động mới nhất của học viên ở mỗi bảng (một truy vấn, OUTER APPLY TOP 1)
        var latest = await db.Students.AsNoTracking()
            .Where(s => s.CoachId == coachId)
            .Select(s => new
            {
                s.Id,
                Review = db.WeeklyReviews.Where(r => r.StudentId == s.Id).OrderByDescending(r => r.SubmittedAt)
                    .Select(r => new LastRow(r.SubmittedAt, r.WeekNumber, null)).FirstOrDefault(),
                CheckIn = db.CheckIns.Where(c => c.StudentId == s.Id).OrderByDescending(c => c.UpdatedAt)
                    .Select(c => new LastRow(c.UpdatedAt, null, null)).FirstOrDefault(),
                Log = db.SessionLogs.Where(l => l.StudentId == s.Id).OrderByDescending(l => l.UpdatedAt)
                    .Select(l => new LastRow(l.UpdatedAt, null, l.SessionName)).FirstOrDefault(),
            })
            .ToListAsync(ct);

        var pausedSince = pauses.GroupBy(p => p.StudentId)
            .ToDictionary(g => g.Key, g => DateOnly.FromDateTime(clock.ToVietnamTime(g.Max(p => p.At)).DateTime));
        var phasesOf = phases.ToLookup(p => p.StudentId);
        var checkInDays = checkIns.ToLookup(c => c.StudentId, c => c.Date);
        var loggedDays = logs.ToLookup(l => l.PhaseId, l => l.Date);
        var reviewWeeks = submitted.ToLookup(r => r.StudentId, r => r.WeekNumber);
        var latestOf = latest.ToDictionary(l => l.Id);

        var result = students.Select(s =>
            {
                var own = phasesOf[s.Id].ToList();
                var running = own.FirstOrDefault(p => p.Status == PhaseStatus.Running);
                var last = latestOf[s.Id];
                return new StudentSnapshot
                {
                    Id = s.Id,
                    FullName = s.FullName,
                    Email = s.Email.Value,
                    SearchKey = s.SearchKey,
                    CoachingStatus = s.CoachingStatus,
                    AccountStatus = s.AccountStatus,
                    CredentialsSentAt = s.CredentialsSentAt,
                    PausedSince = pausedSince.TryGetValue(s.Id, out var since) ? since : null,
                    Phases = own.Select(p => p.ToSnapshot()).ToList(),
                    RunningSchedule = running is null ? null : ScheduleOf(running, templates, versioned, moves, today),
                    CheckInDays = checkInDays[s.Id].ToHashSet(),
                    LoggedDays = running is null ? new HashSet<DateOnly>() : loggedDays[running.Id].ToHashSet(),
                    SubmittedReviewWeeks = reviewWeeks[s.Id].ToList(),
                    LastAction = Latest(last.Review, last.CheckIn, last.Log),
                };
            })
            .ToList();

        logger.LogInformation("Dashboard coach {CoachId} ngày {Today}: {Students} học viên trong {Elapsed} ms", coachId, today, result.Count,
            Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return result;
    }

    /// <summary>@ADR-f08-dashboard-tien-do-003 @ADR-f08-dashboard-tien-do-004: aggregate (phiên bản từng ngày) khi có phiên bản mới trong cửa sổ, ngược lại lịch cố định từ bảng.</summary>
    private static PlannedSchedule ScheduleOf(PhaseRow running, ILookup<Guid, WeeklySession> templates, IReadOnlyDictionary<Guid, Phase> versioned,
        ILookup<Guid, SessionMove> moves, DateOnly today) =>
        versioned.TryGetValue(running.Id, out var aggregate)
            ? PlannedSchedule.Of(aggregate, moves[running.Id], today)
            : PlannedSchedule.Fixed(running.Id, running.StartDate,
                PlannedSchedule.LastDayOf(running.Status, running.StartDate, running.Weeks, running.EndedOn, today),
                new PlanContent(templates[running.Id].ToList(), running.CheckInMetrics, ActivityTargets.Empty), moves[running.Id]);

    private static StudentAction? Latest(LastRow? review, LastRow? checkIn, LastRow? log)
    {
        var candidates = new List<StudentAction>(3);
        if (review is not null)
            candidates.Add(new StudentAction(StudentActionKind.ReviewSubmitted, review.At, Week: review.Week));
        if (checkIn is not null)
            candidates.Add(new StudentAction(StudentActionKind.CheckIn, checkIn.At));
        if (log is not null)
            candidates.Add(new StudentAction(StudentActionKind.SessionLogged, log.At, Session: log.Session));
        return candidates.MaxBy(a => a.At);
    }

    private sealed record LastRow(DateTimeOffset At, int? Week, string? Session);

    private sealed record PhaseRow(Guid Id, Guid StudentId, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn,
        CheckInMetric CheckInMetrics)
    {
        public PhaseSnapshot ToSnapshot() => new(Id, Name, Status, StartDate, Weeks, EndedOn);
    }
}
```

Run: `dotnet build backend/src/Coaching.Infrastructure/Coaching.Infrastructure.csproj`
Expected: Build succeeded, 0 warning.

- [x] **Step 8: Integration test — phiên bản trong cửa sổ hai ngày dùng nội dung của từng ngày**

Thêm vào `backend/tests/Coaching.Api.IntegrationTests/Tracking/DashboardApiTests.cs` các using `Coaching.Application.Abstractions;`, `Coaching.Domain.Plans;` (đã có), `Microsoft.Extensions.DependencyInjection;` và test sau vào cuối lớp:

```csharp
    // @ADR-f08-dashboard-tien-do-003 @ADR-f08-dashboard-tien-do-004: phiên bản hiệu lực hôm nay bỏ buổi của thứ hôm qua → dashboard vẫn tính buổi hôm qua
    // theo phiên bản cũ (nạp aggregate cho phase có phiên bản trong cửa sổ), nên thiếu nhật ký 2 buổi chứ không phải 1
    [Fact]
    public async Task ADR003_Missing_logs_follow_the_version_in_effect_on_each_day()
    {
        var (coachId, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Vũ Minh Tâm");
        var draft = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 1", new DateOnly(2030, 1, 7), 4, 7));
        await PhaseRequests.SaveOkAsync(coach, draft, c => c with
        {
            Sessions = Enumerable.Range(0, 7).Select(d => new SessionDraft(null, $"Buổi {d}", null, null, null, null, d, [])).ToList(),
            CheckInMetrics = [],
        });
        await DashboardRequests.SetPhaseAsync(factory, draft.Id, PhaseStatus.Running, Today.AddDays(-10));
        var yesterdayWeekday = PhaseSession.WeekdayOf(Today.AddDays(-1));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var phase = (await scope.ServiceProvider.GetRequiredService<IPhaseRepository>().GetAsync(draft.Id, coachId))!;
            var content = phase.CaptureContent();
            phase.CreateVersion(content with { Sessions = content.Sessions.Where(s => s.Weekday != yesterdayWeekday).ToList(), SessionsPerWeek = 6 },
                Today, "Bỏ buổi", Today, Guid.NewGuid(), DateTimeOffset.UtcNow);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        var row = Assert.Single((await DashboardRequests.GetAsync(coach)).Rows);

        Assert.Equal(2, row.Tasks.Single(t => t.Kind == "missingLog").Sessions);
    }
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~DashboardApiTests"`
Expected: PASS (3 test). Nếu FAIL với lỗi dịch LINQ ở truy vấn 10 → thay `new LastRow(...)` trong subquery bằng anonymous type `new { At = …, Week = (int?)…, Session = (string?)… }` rồi dựng `LastRow` sau `ToListAsync` (giữ một truy vấn).

- [x] **Step 9: Acceptance — `DashboardTrackingSteps`**

**Step binding (Reqnroll)** — file mới `DashboardTrackingSteps.cs`, `Q = @"""([^""]*)"""`:

| Keyword | Regex | Method |
|---|---|---|
| Given | `"^học viên " + Q + " có phase đang chạy từ " + Q + @", (\d+) tuần, theo dõi (.+) hằng ngày$"` | `RunningTracking` |
| Given | `"^học viên " + Q + " có phase đang chạy từ " + Q + @", (\d+) tuần, theo dõi (.+) hằng ngày, không có buổi tập dự kiến trong hai ngày qua$"` | `RunningTrackingQuiet` |
| Given | `"^học viên " + Q + " có phase đang chạy từ " + Q + ", theo dõi (.+) hằng ngày$"` | `RunningTrackingFourWeeks` |
| Given | `"^học viên " + Q + " có phase đang chạy từ " + Q + ", chỉ theo dõi vòng eo, không có buổi tập dự kiến trong hai ngày qua$"` | `RunningWaistOnly` |
| Given | `"^học viên " + Q + " đang tạm dừng coaching, có phase đang chạy từ " + Q + ", theo dõi (.+) hằng ngày$"` | `PausedRunning` |
| Given | `"^Chủ nhật " + Q + " là ngày nghỉ tập của phase đó$"` | `SundayRest` |
| Given | `"^học viên " + Q + " không có check-in ngày " + Q + " và " + Q + "$"` | `NoCheckIns` |
| Given | `"^học viên " + Q + " không có check-in ngày " + Q + "$"` | `NoCheckIn` |
| Given | `"^học viên " + Q + " đã check-in ngày " + Q + " và " + Q + ", chưa check-in hôm nay$"` | `CheckedInTwoDays` |
| Given | `"^check-in ngày " + Q + " và " + Q + " của học viên " + Q + " chỉ có cân nặng$"` | `WeightOnlyCheckIns` |
| Given | `"^học viên " + Q + " đã check-in đủ hai ngày qua$"` | `CheckedInBothDays` |
| Given | `"^học viên " + Q + " có buổi " + Q + " dự kiến Chủ nhật " + Q + " chưa có nhật ký$"` | `PlannedSundayWithoutLog` |
| Given | `"^học viên " + Q + @" có buổi dự kiến (thứ Bảy\|Chủ nhật) (\d\d/\d\d) có nhật ký (Lưu dở\|Bỏ buổi)$"` | `PlannedWithLog` |
| Given | `"^học viên " + Q + @" có buổi dự kiến thứ Bảy (\d\d/\d\d) đã dời sang hôm nay$"` | `MovedToToday` |
| Given | `"^học viên " + Q + " có buổi dự kiến hôm nay chưa có nhật ký$"` | `PlannedToday` |
| Given | `"^học viên " + Q + @" có review tuần (\d+) (đã nộp\|đã nộp trễ hạn\|nộp lại sau khi coach yêu cầu bổ sung)$"` | `Review` |
| Given | `"^học viên " + Q + @" có review tuần (\d+) và tuần (\d+) đã nộp$"` | `TwoReviews` |
| Given | `"^học viên " + Q + @" chỉ có review tuần (\d+) ở trạng thái " + Q + "$"` | `ReviewIn` |
| Given | `"^học viên " + Q + @" có review tuần (\d+) đã nộp, thiếu check-in 1 ngày, phase đang chạy còn 4 ngày và chưa có phase kế tiếp$"` | `ManyTasks` |
| Given | `"^học viên " + Q + " đang coaching, đủ check-in và nhật ký, phase đang chạy còn 20 ngày và đã có phase kế tiếp$"` | `NoTasks` |
| Given | `"^học viên " + Q + " check-in lúc " + Q + @" và nộp review tuần (\d+) lúc " + Q + "$"` | `CheckInThenReview` |
| Given | `"^học viên " + Q + @" nộp review tuần (\d+) lúc " + Q + "$"` | `SubmitReviewAt` |
| Given | `"^học viên " + Q + " sửa check-in ngày " + Q + " lúc " + Q + "$"` | `CorrectCheckIn` |
| Given | `"^học viên " + Q + " chưa kích hoạt tài khoản, được gửi thông tin đăng nhập lần gần nhất lúc " + Q + "$"` | `CredentialsSentAt` |
| Given | `@"^coach phản hồi review tuần (\d+) đó lúc " + Q + "$"` | `CoachRespondedToThat` |
| Given | `"^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, theo dõi cân nặng hằng ngày, chưa kết thúc$"` | `OverdueTracking` |
| Given | `"^học viên đó không có check-in ngày " + Q + " và " + Q + "$"` | `ThatHasNoCheckIns` |
| Then | `"^hoạt động gần nhất của học viên " + Q + " là " + Q + " lúc " + Q + "$"` | `LastActivityIs` |

`backend/tests/Coaching.Acceptance/Steps/DashboardTrackingSteps.cs`:

```csharp
using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F08 Task 3 — thiếu check-in / nhật ký, review chờ xem, hoạt động gần nhất (dữ liệu học viên dựng bằng TrackingSeeder).</summary>
[Binding]
public sealed class DashboardTrackingSteps(DashboardApi dashboard, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle,
    TrackingSeeder tracking)
{
    private const string Q = @"""([^""]*)""";
    private const string RunningName = "Phase đang chạy";
    private static readonly CheckInValues WeightOnly = new(72.5m, null, null, null, null, null);

    private DateOnly Today => dashboard.Today;

    private DateOnly Yesterday => Today.AddDays(-1);

    private DateOnly DayBefore => Today.AddDays(-2);

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    /// <summary>"23/11/2026 07:30" → thời điểm giờ Việt Nam.</summary>
    private static DateTimeOffset At(string text)
    {
        var parts = text.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        return StepText.VietnamTime(parts[0], time.Hour, time.Minute);
    }

    /// <summary>"05/12" → ngày của năm hiện tại của scenario.</summary>
    private DateOnly DayOf(string ddMM) => DateOnly.ParseExact($"{ddMM}/{Today.Year}", "dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>"cân nặng", "cân nặng, bước và ngủ" → tập chỉ số check-in.</summary>
    private static CheckInMetric Metrics(string text) =>
        text.Split([", ", " và "], StringSplitOptions.RemoveEmptyEntries)
            .Select(m => m.Trim() switch
            {
                "cân nặng" => CheckInMetric.Weight,
                "bước" => CheckInMetric.Steps,
                "ngủ" => CheckInMetric.Sleep,
                "tuân thủ" => CheckInMetric.Adherence,
                "vòng eo" => CheckInMetric.Waist,
                var other => throw new ArgumentException($"Chỉ số check-in lạ: {other}"),
            })
            .Aggregate(CheckInMetric.None, (all, m) => all | m);

    private async Task<Guid> RunningAsync(string student, DateOnly start, int weeks, CheckInMetric metrics,
        IReadOnlyList<(string Session, int Weekday)> sessions)
    {
        await dashboard.StudentAsync(student);
        return await dashboard.RunningAsync(student, RunningName, start, weeks, sessions, metrics);
    }

    /// <summary>Học viên (đã kích hoạt) + phase đang chạy để gắn review; chưa có thì dựng phase 4 tuần từ 14 ngày trước.</summary>
    private async Task<(Guid StudentId, Guid PhaseId)> ReviewOwnerAsync(string student)
    {
        var studentId = await dashboard.StudentAsync(student);
        if (!dashboard.RunningPhases.TryGetValue(student, out var phaseId))
            phaseId = await dashboard.RunningAsync(student, RunningName, Today.AddDays(-14), 4, DashboardApi.FullWeek, CheckInMetrics.Default);
        return (studentId, phaseId);
    }

    // ---------- BR-006 ----------

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " có phase đang chạy từ " + Q + @", (\d+) tuần, theo dõi (.+) hằng ngày$")]
    public Task RunningTracking(string student, string start, int weeks, string metrics) =>
        RunningAsync(student, Date(start), weeks, Metrics(metrics), DashboardApi.FullWeek);

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " có phase đang chạy từ " + Q + @", (\d+) tuần, theo dõi (.+) hằng ngày, không có buổi tập dự kiến trong hai ngày qua$")]
    public Task RunningTrackingQuiet(string student, string start, int weeks, string metrics) =>
        RunningAsync(student, Date(start), weeks, Metrics(metrics), dashboard.QuietSessions());

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " có phase đang chạy từ " + Q + ", theo dõi (.+) hằng ngày$")]
    public Task RunningTrackingFourWeeks(string student, string start, string metrics) =>
        RunningAsync(student, Date(start), 4, Metrics(metrics), DashboardApi.FullWeek);

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " có phase đang chạy từ " + Q + ", chỉ theo dõi vòng eo, không có buổi tập dự kiến trong hai ngày qua$")]
    public Task RunningWaistOnly(string student, string start) =>
        RunningAsync(student, Date(start), 4, CheckInMetric.Waist, dashboard.QuietSessions());

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " đang tạm dừng coaching, có phase đang chạy từ " + Q + ", theo dõi (.+) hằng ngày$")]
    public async Task PausedRunning(string student, string start, string metrics)
    {
        await RunningAsync(student, Date(start), 4, Metrics(metrics), DashboardApi.FullWeek);
        Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(student, "Paused", "Đi công tác")).StatusCode);
    }

    // @BR-f08-dashboard-tien-do-006: tiền đề — Chủ nhật không có buổi trong lịch tuần của phase
    [Given("^Chủ nhật " + Q + " là ngày nghỉ tập của phase đó$")]
    public async Task SundayRest(string date)
    {
        var day = Date(date);
        Assert.Equal(DayOfWeek.Sunday, day.DayOfWeek);
        var phase = await phases.GetAsync(phases.Phase);
        Assert.DoesNotContain(phase.Sessions, s => s.Weekday == PhaseSession.WeekdayOf(day));
    }

    // @BR-f08-dashboard-tien-do-006: tiền đề — DB không có check-in các ngày đó
    [Given("^học viên " + Q + " không có check-in ngày " + Q + " và " + Q + "$")]
    public async Task NoCheckIns(string student, string first, string second)
    {
        var id = await students.EnsureAsync(student);
        Assert.Equal(0, await tracking.CheckInCountAsync(id, Date(first)));
        Assert.Equal(0, await tracking.CheckInCountAsync(id, Date(second)));
    }

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " không có check-in ngày " + Q + "$")]
    public async Task NoCheckIn(string student, string date) =>
        Assert.Equal(0, await tracking.CheckInCountAsync(await students.EnsureAsync(student), Date(date)));

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " đã check-in ngày " + Q + " và " + Q + ", chưa check-in hôm nay$")]
    public async Task CheckedInTwoDays(string student, string first, string second)
    {
        var id = await students.EnsureAsync(student);
        await tracking.CheckInAsync(id, Date(first), WeightOnly);
        await tracking.CheckInAsync(id, Date(second), WeightOnly);
        Assert.Equal(0, await tracking.CheckInCountAsync(id, Today));
    }

    // @BR-f08-dashboard-tien-do-006: check-in chỉ có cân nặng vẫn là đã check-in
    [Given("^check-in ngày " + Q + " và " + Q + " của học viên " + Q + " chỉ có cân nặng$")]
    public async Task WeightOnlyCheckIns(string first, string second, string student)
    {
        var id = await students.EnsureAsync(student);
        await tracking.CheckInAsync(id, Date(first), WeightOnly);
        await tracking.CheckInAsync(id, Date(second), WeightOnly);
    }

    // ---------- BR-007 ----------

    // @BR-f08-dashboard-tien-do-007
    [Given("^học viên " + Q + " đã check-in đủ hai ngày qua$")]
    public async Task CheckedInBothDays(string student)
    {
        var id = await dashboard.StudentAsync(student);
        await tracking.CheckInAsync(id, DayBefore, WeightOnly);
        await tracking.CheckInAsync(id, Yesterday, WeightOnly);
    }

    // @BR-f08-dashboard-tien-do-007
    [Given("^học viên " + Q + " có buổi " + Q + " dự kiến Chủ nhật " + Q + " chưa có nhật ký$")]
    public async Task PlannedSundayWithoutLog(string student, string session, string date)
    {
        var day = Date(date);
        Assert.Equal(DayOfWeek.Sunday, day.DayOfWeek);
        await RunningAsync(student, Today.AddDays(-14), 4, CheckInMetric.Weight, [(session, PhaseSession.WeekdayOf(day))]);
    }

    // @BR-f08-dashboard-tien-do-007: nhật ký Lưu dở / Bỏ buổi là đã ghi
    [Given("^học viên " + Q + @" có buổi dự kiến (thứ Bảy|Chủ nhật) (\d\d/\d\d) có nhật ký (Lưu dở|Bỏ buổi)$")]
    public async Task PlannedWithLog(string student, string weekday, string dayMonth, string status)
    {
        var day = DayOf(dayMonth);
        var session = $"Buổi {weekday}";
        var phaseId = await RunningAsync(student, Today.AddDays(-14), 4, CheckInMetric.Weight, [(session, PhaseSession.WeekdayOf(day))]);
        await tracking.LogAsync(students.Ids[student], phaseId, day, session,
            status == "Lưu dở" ? SessionLogStatus.Draft : SessionLogStatus.Skipped);
    }

    // @BR-f08-dashboard-tien-do-007 @ADR-f08-dashboard-tien-do-002: buổi dời xét theo ngày mới
    [Given("^học viên " + Q + @" có buổi dự kiến thứ Bảy (\d\d/\d\d) đã dời sang hôm nay$")]
    public async Task MovedToToday(string student, string dayMonth)
    {
        var day = DayOf(dayMonth);
        var phaseId = await RunningAsync(student, Today.AddDays(-14), 4, CheckInMetric.Weight, [("Buổi thứ Bảy", PhaseSession.WeekdayOf(day))]);
        await tracking.MoveAsync(phaseId, day, Today);
    }

    // @BR-f08-dashboard-tien-do-007: buổi hôm nay không xét
    [Given("^học viên " + Q + " có buổi dự kiến hôm nay chưa có nhật ký$")]
    public Task PlannedToday(string student) =>
        RunningAsync(student, Today.AddDays(-14), 4, CheckInMetric.Weight, dashboard.QuietSessions());

    // ---------- BR-008 ----------

    // @BR-f08-dashboard-tien-do-008: Đã nộp / nộp trễ (chỉ khác thời điểm nộp) / nộp lại sau Cần bổ sung → Đã nộp
    [Given("^học viên " + Q + @" có review tuần (\d+) (đã nộp|đã nộp trễ hạn|nộp lại sau khi coach yêu cầu bổ sung)$")]
    public async Task Review(string student, int week, string how)
    {
        var (studentId, phaseId) = await ReviewOwnerAsync(student);
        var submitted = how == "đã nộp trễ hạn" ? TrackingSeeder.Vn(Today, 9) : TrackingSeeder.Vn(Yesterday, 21);
        var id = await tracking.ReviewAsync(studentId, phaseId, week, submitted);
        dashboard.Reviews[(student, week)] = id;
        if (how != "nộp lại sau khi coach yêu cầu bổ sung")
            return;
        await tracking.ChangeReviewAsync(id, r => r.RequestMoreInfo(submitted.AddHours(1)));
        await tracking.ChangeReviewAsync(id, r => r.Resubmit(submitted.AddHours(2)));
    }

    // @BR-f08-dashboard-tien-do-008
    [Given("^học viên " + Q + @" có review tuần (\d+) và tuần (\d+) đã nộp$")]
    public async Task TwoReviews(string student, int first, int second)
    {
        var (studentId, phaseId) = await ReviewOwnerAsync(student);
        dashboard.Reviews[(student, first)] = await tracking.ReviewAsync(studentId, phaseId, first, TrackingSeeder.Vn(DayBefore, 21));
        dashboard.Reviews[(student, second)] = await tracking.ReviewAsync(studentId, phaseId, second, TrackingSeeder.Vn(Yesterday, 21));
    }

    // @BR-f08-dashboard-tien-do-008: Đã xem / Đã phản hồi / Cần bổ sung không còn chờ xem
    [Given("^học viên " + Q + @" chỉ có review tuần (\d+) ở trạng thái " + Q + "$")]
    public async Task ReviewIn(string student, int week, string status)
    {
        var (studentId, phaseId) = await ReviewOwnerAsync(student);
        var at = TrackingSeeder.Vn(Yesterday, 21);
        var id = await tracking.ReviewAsync(studentId, phaseId, week, at);
        Action<WeeklyReview> change = status switch
        {
            "Đã xem" => r => r.MarkViewed(),
            "Đã phản hồi" => r => r.Respond(at.AddHours(2)),
            "Cần bổ sung" => r => r.RequestMoreInfo(at.AddHours(2)),
            _ => throw new ArgumentException($"Trạng thái review lạ: {status}"),
        };
        await tracking.ChangeReviewAsync(id, change);
    }

    // ---------- BR-010 ----------

    // @BR-f08-dashboard-tien-do-010: review tuần 3 + thiếu check-in hôm qua + phase kết thúc sau 4 ngày, không phase kế tiếp, tài khoản đã kích hoạt
    [Given("^học viên " + Q + @" có review tuần (\d+) đã nộp, thiếu check-in 1 ngày, phase đang chạy còn 4 ngày và chưa có phase kế tiếp$")]
    public async Task ManyTasks(string student, int week)
    {
        var studentId = await dashboard.StudentAsync(student);
        var end = Today.AddDays(4);
        var phaseId = await dashboard.RunningAsync(student, RunningName, end.AddDays(-27), 4, dashboard.QuietSessions(), CheckInMetric.Weight);
        await tracking.CheckInAsync(studentId, DayBefore, WeightOnly);
        await tracking.ReviewAsync(studentId, phaseId, week, TrackingSeeder.Vn(Yesterday, 21));
    }

    // @BR-f08-dashboard-tien-do-010: đủ check-in, đủ nhật ký cho mọi buổi dự kiến hai ngày qua, phase còn 20 ngày, có phase kế tiếp Nháp
    [Given("^học viên " + Q + " đang coaching, đủ check-in và nhật ký, phase đang chạy còn 20 ngày và đã có phase kế tiếp$")]
    public async Task NoTasks(string student)
    {
        var studentId = await dashboard.StudentAsync(student);
        var end = Today.AddDays(20);
        var phaseId = await dashboard.RunningAsync(student, RunningName, end.AddDays(-27), 4, DashboardApi.FullWeek, CheckInMetric.Weight);
        foreach (var day in new[] { DayBefore, Yesterday })
        {
            await tracking.CheckInAsync(studentId, day, WeightOnly);
            if (DashboardApi.FullWeek.FirstOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(day)) is { Session: { } session })
                await tracking.LogAsync(studentId, phaseId, day, session, SessionLogStatus.Completed);
        }
        await lifecycle.CreateDraftAsync(student, "Phase kế tiếp", end.AddDays(1), 4);
    }

    // ---------- BR-016 ----------

    // @BR-f08-dashboard-tien-do-016
    [Given("^học viên " + Q + " check-in lúc " + Q + @" và nộp review tuần (\d+) lúc " + Q + "$")]
    public async Task CheckInThenReview(string student, string checkInAt, int week, string reviewAt)
    {
        var (studentId, phaseId) = await ReviewOwnerAsync(student);
        var at = At(checkInAt);
        await tracking.CheckInAsync(studentId, StepText.VietnamDate(at), WeightOnly, at);
        dashboard.Reviews[(student, week)] = await tracking.ReviewAsync(studentId, phaseId, week, At(reviewAt));
    }

    // @BR-f08-dashboard-tien-do-016
    [Given("^học viên " + Q + @" nộp review tuần (\d+) lúc " + Q + "$")]
    public async Task SubmitReviewAt(string student, int week, string at)
    {
        var (studentId, phaseId) = await ReviewOwnerAsync(student);
        dashboard.Reviews[(student, week)] = await tracking.ReviewAsync(studentId, phaseId, week, At(at));
    }

    // @BR-f08-dashboard-tien-do-016: sửa check-in ngày cũ là hoạt động mới (theo thời điểm sửa)
    [Given("^học viên " + Q + " sửa check-in ngày " + Q + " lúc " + Q + "$")]
    public async Task CorrectCheckIn(string student, string date, string at)
    {
        var studentId = await dashboard.StudentAsync(student);
        await tracking.CheckInAsync(studentId, Date(date), WeightOnly);
        await tracking.CorrectCheckInAsync(studentId, Date(date), WeightOnly with { WeightKg = 72.1m }, At(at));
    }

    // @BR-f08-dashboard-tien-do-016
    [Given("^học viên " + Q + " chưa kích hoạt tài khoản, được gửi thông tin đăng nhập lần gần nhất lúc " + Q + "$")]
    public async Task CredentialsSentAt(string student, string at) =>
        await tracking.CredentialsSentAsync(await dashboard.StudentAsync(student, activated: false), At(at));

    // @BR-f08-dashboard-tien-do-016: hành động của coach không phải hoạt động của học viên
    [Given(@"^coach phản hồi review tuần (\d+) đó lúc " + Q + "$")]
    public Task CoachRespondedToThat(int week, string at) =>
        tracking.ChangeReviewAsync(dashboard.Reviews[(dashboard.ThatStudent, week)], r => r.Respond(At(at)));

    // ---------- BR-029 (qua dashboard) ----------

    // @BR-f08-dashboard-tien-do-029
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, theo dõi cân nặng hằng ngày, chưa kết thúc$")]
    public async Task OverdueTracking(string student, string phase, string start, int weeks)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Date(start), weeks, DashboardApi.FullWeek, CheckInMetric.Weight);
    }

    // @BR-f08-dashboard-tien-do-029
    [Given("^học viên đó không có check-in ngày " + Q + " và " + Q + "$")]
    public Task ThatHasNoCheckIns(string first, string second) => NoCheckIns(dashboard.ThatStudent, first, second);

    // ---------- Then ----------

    // @BR-f08-dashboard-tien-do-016
    [Then("^hoạt động gần nhất của học viên " + Q + " là " + Q + " lúc " + Q + "$")]
    public void LastActivityIs(string student, string text, string at)
    {
        var activity = dashboard.Row(student).LastActivity;
        Assert.NotNull(activity);
        Assert.Equal(text, DashboardText.Activity(activity));
        Assert.Equal(At(at), activity.At);
    }
}
```

- [x] **Step 10: Bỏ tag 17 scenario của Task 3 rồi chạy acceptance**

Xoá dòng `    @ignore @chua-lam-f08` ngay trên:
- `viec-can-xu-ly.feature`: mọi scenario của Rule `@BR-f08-dashboard-tien-do-006` (5), `-007` (2), `-008` (3), `-016` (4); và hai scenario đầu của Rule `-010` ("Nhiều việc được liệt kê theo thứ tự ưu tiên", "Học viên không thuộc nhóm nào").
- `tien-do-phase.feature`: scenario "Ngày quá hạn vẫn được xét thiếu check-in" (Rule `-029`).

Run:
```bash
grep -c "@chua-lam-f08" features/theo-doi/dashboard/viec-can-xu-ly.feature features/theo-doi/tien-do/tien-do-phase.feature
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
```
Expected: `viec-can-xu-ly.feature:13`, `tien-do-phase.feature:27`; acceptance PASS, không test nào Failed.

- [x] **Step 11: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs backend/tests/Coaching.Domain.Tests/Tracking backend/tests/Coaching.Api.IntegrationTests/Tracking/DashboardApiTests.cs backend/tests/Coaching.Acceptance/Steps/DashboardTrackingSteps.cs features/theo-doi
git commit -m "$(cat <<'EOF'
feat(tracking): F08 T3 PlannedSchedule, thiếu log/check-in, review chờ xem, hoạt động gần nhất

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---
### Task 4: Dashboard — tìm, lọc, đếm sau lọc + NFR (số truy vấn cố định, phân quyền, giờ Việt Nam)

**Files:**
- Create: `backend/src/Coaching.Application/Tracking/{DashboardFilter.cs, TrackingErrors.cs}`
- Modify: `backend/src/Coaching.Application/Tracking/Queries/GetDashboard.cs` (áp bộ lọc, đếm sau lọc)
- Test (C): `backend/tests/Coaching.Application.Tests/Tracking/{TrackingFakes.cs, GetDashboardHandlerTests.cs}`, `backend/tests/Coaching.Api.IntegrationTests/Tracking/{DashboardAccessTests.cs, DashboardLoadTests.cs}`, `backend/tests/Coaching.Acceptance/Steps/DashboardFilterSteps.cs`
- Modify: `features/theo-doi/dashboard/viec-can-xu-ly.feature` (bỏ 12 tag)

**Interfaces:**
- Consumes: Task 2 — `DashboardQuery`, `GetDashboardHandler`, `DashboardViews.GroupKeys/GroupKey/StatusOf/Groups/Rows`, `IDashboardSnapshotReader`, `CoachTaskRules`, `DashboardApi`, `DashboardText`, `DashboardRequests`; Task 3 — `StudentSnapshot.SubmittedReviewWeeks`; có sẵn — `SearchText.Normalize`, `Result<T>`, `Error`, `ErrorKind`, `FakeCoachRepository`, `FakeCurrentUser`, `FakeClock` (Application.Tests/Plans), `ExerciseRequests.NewCoachAsync/StudentClientAsync`, `PhaseLifecycleApi.LoginStudentAsync/StudentToken`, `AcceptanceContext.GetAsync/LastResponse`, `StudentApi.CreateOkAsync/TryChangeStatusAsync/MoveClockToAsync`.
- Produces:
  ```csharp
  // ── Application/Tracking/DashboardFilter.cs ─────────────────────────────────────────────────────
  public sealed record DashboardFilter(string Keyword, string Status, PhaseStatus? Phase, CoachTaskGroup? Group)
  {
      public static Result<DashboardFilter> Parse(DashboardQuery query);   // trống → "all"; giá trị lạ → 400 dashboard.filter_invalid
      public bool Matches(StudentSnapshot student, StudentTasks tasks);    // q + trạng thái + phase hiện tại
      public bool InGroup(StudentTasks tasks);                             // nhóm đang chọn
  }
  // ── Application/Tracking/TrackingErrors.cs ──────────────────────────────────────────────────────
  public static class TrackingErrors { public static readonly Error FilterInvalid; }   // 400 dashboard.filter_invalid "Bộ lọc không hợp lệ."
  // ── Application.Tests/Tracking/TrackingFakes.cs ─────────────────────────────────────────────────
  internal sealed class FakeSnapshotReader : IDashboardSnapshotReader { public List<StudentSnapshot> Students { get; } }
  ```

**Owns:** `@BR-f08-dashboard-tien-do-011`, `@BR-f08-dashboard-tien-do-012`, `@BR-f08-dashboard-tien-do-013`, `@BR-f08-dashboard-tien-do-014`, `@BR-f08-dashboard-tien-do-015` · NFR: `NFR-f08-dashboard-tien-do-001`, `NFR-f08-dashboard-tien-do-002`, `NFR-f08-dashboard-tien-do-003`

**Lệch / Giả định:**
- Giá trị lọc lạ (`status=xyz`) → 400 `dashboard.filter_invalid` (spec không nêu; web chỉ gửi giá trị từ danh sách chọn).
- NFR-001 `@manual`: đo bằng test `DashboardLoadTests` gắn `[Trait("Category", "manual")]` (filter CI `Category!=manual` bỏ qua) — chạy tay trên máy đủ RAM; kiểm tự động "số truy vấn không tăng theo số học viên" ở `DashboardAccessTests`.
- "Mỗi coach chỉ thấy học viên của mình" (NFR-002) kiểm ở integration test (living doc ghi rõ MVP chỉ một coach).

- [x] **Step 1: Application test tìm / lọc / đếm (đỏ ở phần lọc)**

`backend/tests/Coaching.Application.Tests/Tracking/TrackingFakes.cs`:

```csharp
using Coaching.Application.Tracking;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Tracking;

/// <summary>F08: snapshot dashboard giả — trả nguyên danh sách, ghi lại coach/ngày được hỏi.</summary>
internal sealed class FakeSnapshotReader : IDashboardSnapshotReader
{
    public List<StudentSnapshot> Students { get; } = [];

    public List<(Guid CoachId, DateOnly Today)> Calls { get; } = [];

    public Task<IReadOnlyList<StudentSnapshot>> ReadAsync(Guid coachId, DateOnly today, CancellationToken ct = default)
    {
        Calls.Add((coachId, today));
        return Task.FromResult<IReadOnlyList<StudentSnapshot>>(Students.ToList());
    }
}
```

`backend/tests/Coaching.Application.Tests/Tracking/GetDashboardHandlerTests.cs`:

```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Tests.Plans;
using Coaching.Application.Tracking;
using Coaching.Application.Tracking.Queries;
using Coaching.Domain.Coaches;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Tracking;

/// <summary>"Hôm nay" 07/12/2026 trừ khi test nói khác.</summary>
public sealed class GetDashboardHandlerTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Coach Me = Coach.Create(UserId, "Coach Duobexiuuu", Email.Create("coach@duobexiuuu.vn"));
    private static readonly DateOnly Today = new(2026, 12, 7);

    private readonly FakeSnapshotReader _reader = new();

    private GetDashboardHandler Handler(DateOnly? today = null, TimeOnly? at = null) =>
        new(new CurrentCoach(new FakeCoachRepository(Me), new FakeCurrentUser(UserId)), _reader, new FakeClock(today ?? Today, at));

    private static PhaseSnapshot Phase(PhaseStatus status, DateOnly start, string name = "Phase 2") =>
        new(Guid.NewGuid(), name, status, start, 4, status == PhaseStatus.Ended ? start.AddDays(27) : null);

    private StudentSnapshot Add(string name, string email, CoachingStatus coaching = CoachingStatus.Active,
        AccountStatus account = AccountStatus.Activated, IReadOnlyList<PhaseSnapshot>? phases = null, IReadOnlyList<int>? reviews = null)
    {
        var student = new StudentSnapshot
        {
            Id = Guid.NewGuid(),
            FullName = name,
            Email = email,
            SearchKey = SearchText.Normalize($"{name} {email}"),
            CoachingStatus = coaching,
            AccountStatus = account,
            Phases = phases ?? [Phase(PhaseStatus.Running, new DateOnly(2026, 11, 30)), Phase(PhaseStatus.Draft, new DateOnly(2026, 12, 28), "Phase 3")],
            SubmittedReviewWeeks = reviews ?? [],
        };
        _reader.Students.Add(student);
        return student;
    }

    private async Task<DashboardDto> ViewAsync(string? q = null, string? status = null, string? phase = null, string? group = null)
    {
        var result = await Handler().HandleAsync(new DashboardQuery(q, status, phase, group));
        Assert.True(result.IsSuccess, result.Error?.Code);
        return result.Value;
    }

    private static int Count(DashboardDto d, string key) => d.Groups.Single(g => g.Key == key).Count;

    // @BR-f08-dashboard-tien-do-011: tên hoặc email, không phân biệt hoa thường và dấu
    [Fact]
    public async Task BR011_Search_matches_name_or_email_ignoring_case_and_accents()
    {
        Add("Hoàng Minh Đức", "hmd@gmail.com");
        Add("Nguyễn Thu Trang", "trang.nt@gmail.com");

        Assert.Equal(new[] { "Hoàng Minh Đức" }, (await ViewAsync("duc")).Rows.Select(r => r.FullName));
        Assert.Equal(new[] { "Nguyễn Thu Trang" }, (await ViewAsync("TRANG.NT")).Rows.Select(r => r.FullName));
        var none = await ViewAsync("xyz");
        Assert.Empty(none.Rows);
        Assert.All(none.Groups, g => Assert.Equal(0, g.Count));
    }

    // @BR-f08-dashboard-tien-do-012: "Tất cả" không gồm Đã kết thúc; từng trạng thái lọc đúng
    [Fact]
    public async Task BR012_All_hides_ended_students_and_each_status_filters_its_own()
    {
        Add("Hoàng Minh Đức", "a@x.vn");
        Add("Phạm Gia Huy", "b@x.vn", account: AccountStatus.PendingActivation);
        Add("Ngô Đức Thịnh", "c@x.vn", CoachingStatus.Paused);
        Add("Bùi Ngọc Hân", "d@x.vn", CoachingStatus.Ended);

        Assert.Equal(new[] { "Hoàng Minh Đức", "Ngô Đức Thịnh", "Phạm Gia Huy" }, (await ViewAsync()).Rows.Select(r => r.FullName).Order());
        Assert.Equal(new[] { "Bùi Ngọc Hân" }, (await ViewAsync(status: "ended")).Rows.Select(r => r.FullName));
        Assert.Equal(new[] { "Phạm Gia Huy" }, (await ViewAsync(status: "pending")).Rows.Select(r => r.FullName));
        Assert.Equal(new[] { "Ngô Đức Thịnh" }, (await ViewAsync(status: "paused")).Rows.Select(r => r.FullName));
        Assert.Equal(new[] { "Hoàng Minh Đức" }, (await ViewAsync(status: "active")).Rows.Select(r => r.FullName));
    }

    // @BR-f08-dashboard-tien-do-013: khớp phase hiện tại (đang chạy, nếu không có thì Nháp / Đã lên lịch sớm nhất)
    [Fact]
    public async Task BR013_Phase_filter_matches_the_current_phase()
    {
        Add("Hoàng Minh Đức", "a@x.vn");
        Add("Phạm Gia Huy", "b@x.vn", phases: [Phase(PhaseStatus.Scheduled, new DateOnly(2026, 12, 14), "Phase 1")]);

        Assert.Equal(new[] { "Hoàng Minh Đức" }, (await ViewAsync(phase: "running")).Rows.Select(r => r.FullName));
        Assert.Empty((await ViewAsync(phase: "draft")).Rows);
        Assert.Equal(new[] { "Phạm Gia Huy" }, (await ViewAsync(phase: "scheduled")).Rows.Select(r => r.FullName));
    }

    // @BR-f08-dashboard-tien-do-014: số đếm chỉ tính học viên khớp tìm / lọc; nhóm đang chọn chỉ lọc danh sách
    [Fact]
    public async Task BR014_Group_counts_follow_search_and_filters()
    {
        Add("Nguyễn Thu Trang", "trang.nt@gmail.com", reviews: [2]);
        Add("Lê Quốc Bảo", "bao@x.vn", reviews: [2]);
        Add("Hoàng Minh Đức", "duc@x.vn", reviews: [3]);
        var ending = new[] { Phase(PhaseStatus.Running, new DateOnly(2026, 11, 13)), Phase(PhaseStatus.Draft, new DateOnly(2026, 12, 28), "Phase 3") };
        Add("Ngô Đức Thịnh", "thinh@x.vn", CoachingStatus.Paused, phases: ending);
        Add("Vũ Minh Tâm", "tam@x.vn", phases: ending);

        Assert.Equal(1, Count(await ViewAsync("trang"), "review"));
        var paused = await ViewAsync(status: "paused", group: "ending");
        Assert.Equal(new[] { "Ngô Đức Thịnh" }, paused.Rows.Select(r => r.FullName));
        Assert.Equal(1, Count(paused, "ending"));
        Assert.Equal(1, Count(paused, "all"));
    }

    // @BR-f08-dashboard-tien-do-015: thuộc hai nhóm → mỗi nhóm đếm 1, "Tất cả" đếm 1
    [Fact]
    public async Task BR015_A_student_in_two_groups_counts_in_each_and_once_in_all()
    {
        Add("Nguyễn Thu Trang", "trang.nt@gmail.com", phases: [Phase(PhaseStatus.Running, new DateOnly(2026, 11, 14))]);

        var dashboard = await ViewAsync();

        Assert.Equal((1, 1, 1), (Count(dashboard, "ending"), Count(dashboard, "noNext"), Count(dashboard, "all")));
    }

    // giá trị lọc lạ → 400 dashboard.filter_invalid
    [Fact]
    public async Task Unknown_filter_value_is_rejected()
    {
        var result = await Handler().HandleAsync(new DashboardQuery(null, "xyz", null, null));

        Assert.Equal(TrackingErrors.FilterInvalid, result.Error);
    }

    // NFR-f08-dashboard-tien-do-003: 00:30 ngày 08/12 giờ VN (vẫn 07/12 UTC) → hôm nay là 08/12, phase kết thúc 07/12 đã quá hạn
    [Fact]
    public async Task NFR003_Today_is_the_vietnam_date_of_the_clock()
    {
        Add("Hoàng Minh Đức", "hmd@gmail.com", phases: [Phase(PhaseStatus.Running, new DateOnly(2026, 11, 10))]);

        var result = await Handler(new DateOnly(2026, 12, 8), new TimeOnly(0, 30)).HandleAsync(new DashboardQuery(null, null, null, null));

        Assert.Equal(new DateOnly(2026, 12, 8), result.Value.Today);
        Assert.Equal(new DateOnly(2026, 12, 8), _reader.Calls.Single().Today);
        Assert.Contains("overdue", result.Value.Rows.Single().Tasks.Select(t => t.Kind));
        Assert.DoesNotContain("ending", result.Value.Rows.Single().Tasks.Select(t => t.Kind));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~GetDashboardHandlerTests"`
Expected: FAIL biên dịch — `The name 'TrackingErrors' does not exist in the current context` (BR011…015 sẽ đỏ vì handler Task 2 chưa lọc).

- [x] **Step 2: Application — `TrackingErrors`, `DashboardFilter`, handler lọc và đếm sau lọc**

`backend/src/Coaching.Application/Tracking/TrackingErrors.cs`:

```csharp
using Coaching.Application.Common;

namespace Coaching.Application.Tracking;

public static class TrackingErrors
{
    public static readonly Error FilterInvalid = new("dashboard.filter_invalid", "Bộ lọc không hợp lệ.");
}
```

`backend/src/Coaching.Application/Tracking/DashboardFilter.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Application.Tracking.Queries;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>
/// Bộ lọc dashboard: từ khoá đã chuẩn hoá, trạng thái (all | active | pending | paused | ended), phase hiện tại (all | running | scheduled | draft),
/// nhóm việc (all | review | overdue | missing | ending | noNext | pending). Trống = "all".
/// </summary>
public sealed record DashboardFilter(string Keyword, string Status, PhaseStatus? Phase, CoachTaskGroup? Group)
{
    private static readonly string[] Statuses = ["all", "active", "pending", "paused", "ended"];

    private static readonly Dictionary<string, PhaseStatus?> PhaseFilters = new()
    {
        ["all"] = null,
        ["running"] = PhaseStatus.Running,
        ["scheduled"] = PhaseStatus.Scheduled,
        ["draft"] = PhaseStatus.Draft,
    };

    public static Result<DashboardFilter> Parse(DashboardQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var status = OrAll(query.Status);
        var group = OrAll(query.Group);
        if (!Statuses.Contains(status) || !PhaseFilters.TryGetValue(OrAll(query.Phase), out var phase) || !DashboardViews.GroupKeys.Contains(group))
            return TrackingErrors.FilterInvalid;
        CoachTaskGroup? groupValue = group == "all" ? null : Enum.GetValues<CoachTaskGroup>().Single(g => DashboardViews.GroupKey(g) == group);
        // @BR-f08-dashboard-tien-do-011: chuẩn hoá giống Student.SearchKey (bỏ dấu, đ → d, chữ thường)
        return new DashboardFilter(SearchText.Normalize(query.Q), status, phase, groupValue);
    }

    public bool Matches(StudentSnapshot student, StudentTasks tasks)
    {
        ArgumentNullException.ThrowIfNull(student);
        ArgumentNullException.ThrowIfNull(tasks);
        // @BR-f08-dashboard-tien-do-011: khớp một phần tên hoặc email
        if (Keyword.Length > 0 && !student.SearchKey.Contains(Keyword, StringComparison.Ordinal))
            return false;
        // @BR-f08-dashboard-tien-do-012: "Tất cả" không gồm học viên Đã kết thúc
        var status = DashboardViews.StatusOf(student);
        if (Status == "all" ? status == "ended" : status != Status)
            return false;
        // @BR-f08-dashboard-tien-do-013: phase hiện tại = đang chạy, nếu không có thì Nháp / Đã lên lịch sớm nhất
        return Phase is null || tasks.CurrentPhase?.Status == Phase;
    }

    /// <summary>@BR-f08-dashboard-tien-do-014: chọn nhóm chỉ lọc danh sách, không đổi số đếm.</summary>
    public bool InGroup(StudentTasks tasks)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        return Group is null || tasks.Tasks.Any(t => t.Group == Group);
    }

    private static string OrAll(string? value) => string.IsNullOrWhiteSpace(value) ? "all" : value.Trim();
}
```

Thay thân `HandleAsync` trong `backend/src/Coaching.Application/Tracking/Queries/GetDashboard.cs` (giữ record `DashboardQuery` và constructor) bằng:

```csharp
    public async Task<Result<DashboardDto>> HandleAsync(DashboardQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var filter = DashboardFilter.Parse(query);
        if (!filter.IsSuccess)
            return filter.Error!;
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f08-dashboard-tien-do-003: "hôm nay" = ngày giờ Việt Nam của đồng hồ hệ thống
        var today = clock.Today;
        var students = await reader.ReadAsync(coach.Id, today, ct);
        var matched = students
            .Select(s => (Student: s, Tasks: CoachTaskRules.Evaluate(s, today)))
            .Where(e => filter.Value.Matches(e.Student, e.Tasks))
            .ToList();
        // @BR-f08-dashboard-tien-do-014 @BR-f08-dashboard-tien-do-015: đếm sau tìm / lọc; nhóm đang chọn chỉ lọc danh sách
        return new DashboardDto(today,
            DashboardViews.Groups(matched.Select(e => e.Tasks).ToList()),
            DashboardViews.Rows(matched.Where(e => filter.Value.InGroup(e.Tasks))));
    }
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~GetDashboardHandlerTests"`
Expected: PASS (7 test).

- [x] **Step 3: Integration test — số truy vấn cố định, phân quyền**

`backend/tests/Coaching.Api.IntegrationTests/Tracking/DashboardAccessTests.cs`:

```csharp
using System.Data.Common;
using System.Net;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Tracking;

[Collection(ApiCollection.Name)]
public sealed class DashboardAccessTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    /// <summary>Học viên mới của coach, mỗi người một phase Đang chạy 10 ngày trước, một check-in hôm qua và một review Đã nộp.</summary>
    internal static async Task SeedStudentsAsync(ApiFactory factory, HttpClient coach, int count, DateOnly today)
    {
        var created = new List<(Guid Student, Guid Phase)>();
        for (var i = 0; i < count; i++)
        {
            var student = await StudentRequests.CreateAsync(coach, $"Học viên tải {i}");
            var phase = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 1", new DateOnly(2030, 1, 7)));
            await DashboardRequests.SetPhaseAsync(factory, phase.Id, PhaseStatus.Running, today.AddDays(-10));
            created.Add((student.Id, phase.Id));
        }
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var (student, phase) in created)
        {
            db.CheckIns.Add(CheckIn.Record(student, today.AddDays(-1), new CheckInValues(72m, null, null, null, null, null), DateTimeOffset.UtcNow));
            db.WeeklyReviews.Add(WeeklyReview.Submit(student, phase, 1, DateTimeOffset.UtcNow));
        }
        await db.SaveChangesAsync();
    }

    private static async Task<int> CountQueriesAsync(HttpClient client, CommandCounter counter, int expectedRows)
    {
        counter.Reset();
        counter.Enabled = true;
        var dashboard = await DashboardRequests.GetAsync(client);
        counter.Enabled = false;
        Assert.Equal(expectedRows, dashboard.Rows.Count);
        return counter.Count;
    }

    // NFR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-004: một lần xem dashboard chạy cùng số lệnh SQL với 5 hay 50 học viên
    [Fact]
    public async Task NFR001_Dashboard_runs_the_same_number_of_queries_for_5_and_50_students()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var counter = new CommandCounter();
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.ConfigureDbContext<AppDbContext>((_, options) => options.AddInterceptors(counter))));
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = coach.DefaultRequestHeaders.Authorization;

        await SeedStudentsAsync(factory, coach, 5, Today);
        var five = await CountQueriesAsync(client, counter, 5);
        await SeedStudentsAsync(factory, coach, 45, Today);
        var fifty = await CountQueriesAsync(client, counter, 50);

        Assert.Equal(five, fifty);
        Assert.InRange(fifty, 1, 20);
    }

    // NFR-f08-dashboard-tien-do-002: học viên gọi /api/admin/dashboard → 403
    [Fact]
    public async Task NFR002_Student_cannot_call_the_dashboard()
    {
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync(DashboardRequests.Url)).StatusCode);
    }

    // NFR-f08-dashboard-tien-do-002: mỗi coach chỉ thấy học viên của mình
    [Fact]
    public async Task NFR002_Each_coach_sees_only_own_students()
    {
        var (_, first) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var (_, second) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        await StudentRequests.CreateAsync(first, "Học viên của coach A");
        await StudentRequests.CreateAsync(second, "Học viên của coach B");

        Assert.Equal(new[] { "Học viên của coach A" }, (await DashboardRequests.GetAsync(first, "?status=all")).Rows.Select(r => r.FullName));
        Assert.Equal(new[] { "Học viên của coach B" }, (await DashboardRequests.GetAsync(second)).Rows.Select(r => r.FullName));
    }

    // giá trị lọc lạ → 400 dashboard.filter_invalid
    [Fact]
    public async Task Unknown_filter_value_returns_400()
    {
        var admin = await factory.AdminClientAsync();

        await PhaseRequests.AssertProblemAsync(await admin.GetAsync($"{DashboardRequests.Url}?phase=xyz"), HttpStatusCode.BadRequest,
            "dashboard.filter_invalid");
    }

    /// <summary>Đếm lệnh đọc (SELECT) của DbContext khi <see cref="Enabled"/>.</summary>
    internal sealed class CommandCounter : DbCommandInterceptor
    {
        private int _count;

        public bool Enabled { get; set; }

        public int Count => _count;

        public void Reset() => Interlocked.Exchange(ref _count, 0);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (Enabled)
                Interlocked.Increment(ref _count);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Tracking/DashboardLoadTests.cs`:

```csharp
using System.Diagnostics;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;

namespace Coaching.Api.IntegrationTests.Tracking;

/// <summary>
/// NFR-f08-dashboard-tien-do-001 (@manual trong living doc): 1000 học viên → p95 của 20 lần GET /api/admin/dashboard dưới 1 giây. Chạy tay
/// (`--filter "FullyQualifiedName~DashboardLoadTests"`) trên máy đủ RAM; CI bỏ qua nhờ `Category!=manual`.
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "manual")]
public sealed class DashboardLoadTests(ApiFactory factory)
{
    [Fact]
    public async Task NFR001_Dashboard_with_1000_students_loads_under_one_second()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        await DashboardAccessTests.SeedStudentsAsync(factory, coach, 1000, PhaseLifecycleRequests.Today(factory));
        await DashboardRequests.GetAsync(coach); // làm nóng

        var times = new List<TimeSpan>();
        for (var i = 0; i < 20; i++)
        {
            var started = Stopwatch.GetTimestamp();
            Assert.Equal(1000, (await DashboardRequests.GetAsync(coach)).Rows.Count);
            times.Add(Stopwatch.GetElapsedTime(started));
        }
        var p95 = times.Order().ElementAt((int)Math.Ceiling(0.95 * times.Count) - 1);

        Assert.True(p95 < TimeSpan.FromSeconds(1), $"p95 = {p95.TotalMilliseconds:F0} ms");
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~DashboardAccessTests"`
Expected: PASS (4 test). Ghi số lệnh SQL đo được (biến `fifty`) vào báo cáo task.

- [x] **Step 4: Acceptance — `DashboardFilterSteps`**

**Step binding (Reqnroll)** — file mới `DashboardFilterSteps.cs`, `Q = @"""([^""]*)"""`:

| Keyword | Regex | Method |
|---|---|---|
| Given | `"^học viên " + Q + " đã kết thúc coaching và (phase đang chạy còn 3 ngày, đã có phase kế tiếp\|phase đang chạy đã quá hạn, không có phase kế tiếp\|mọi phase đã kết thúc)$"` | `EndedWith` |
| Given | `"^có học viên " + Q + " email " + Q + " và học viên " + Q + " email " + Q + "$"` | `TwoWithEmails` |
| Given | `"^có học viên đang coaching " + Q + ", chờ kích hoạt " + Q + ", tạm dừng " + Q + " và đã kết thúc " + Q + "$"` | `FourStatuses` |
| Given | `"^có học viên đang coaching " + Q + " và đã kết thúc " + Q + "$"` | `ActiveAndEnded` |
| Given | `"^học viên " + Q + " có phase " + Q + " đang chạy và phase " + Q + " nháp$"` | `RunningAndDraft` |
| Given | `"^học viên " + Q + " chỉ có phase " + Q + " đã lên lịch$"` | `OnlyScheduled` |
| Given | `@"^có (\d+) học viên có review chờ xem, trong đó chỉ " + Q + " khớp từ khoá " + Q + "$"` | `ReviewsWithKeyword` |
| Given | `"^học viên tạm dừng " + Q + " và học viên đang coaching " + Q + " cùng có phase còn 3 ngày$"` | `PausedAndActiveEnding` |
| Given | `"^học viên " + Q + " là học viên duy nhất, phase đang chạy còn 4 ngày và chưa có phase kế tiếp$"` | `OnlyStudentEnding` |
| Given | `"^học viên " + Q + " có phase " + Q + " đang chạy$"` | `HasRunningPhase` |
| Given | `"^bây giờ là " + Q + @" giờ Việt Nam \(vẫn là ngày " + Q + @" theo UTC\)$"` | `VietnamMidnight` |
| When | `"^coach xem việc cần xử lý của các học viên đã kết thúc$"` | `ViewEnded` |
| When | `"^coach tìm học viên với " + Q + "$"` | `Search` |
| When | `"^coach xem việc cần xử lý với trạng thái " + Q + "$"` | `ViewStatus` |
| When | `"^coach xem việc cần xử lý với phase " + Q + "$"` | `ViewPhase` |
| When | `"^coach xem nhóm " + Q + " với trạng thái " + Q + "$"` | `ViewGroupWithStatus` |
| When | `"^học viên đó đăng nhập web học viên và yêu cầu xem việc cần xử lý của coach$"` | `StudentRequestsDashboard` |
| Then | `"^học viên " + Q + " không thuộc nhóm việc nào$"` | `NoGroup` |
| Then | `"^kết quả chỉ có học viên " + Q + "$"` | `OnlyResult` |
| Then | `"^danh sách có (.+)$"` | `ListHas` |
| Then | `"^danh sách không có " + Q + "$"` | `ListLacks` |
| Then | `"^danh sách chỉ có " + Q + "$"` | `ListOnly` |
| Then | `@"^""Tất cả"" có (\d+) học viên$"` | `AllCount` |
| Then | `"^hệ thống từ chối vì học viên không có quyền$"` | `Forbidden` |

`backend/tests/Coaching.Acceptance/Steps/DashboardFilterSteps.cs`:

```csharp
using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F08 Task 4 — tìm, lọc, đếm; học viên đã kết thúc; phân quyền; mốc nửa đêm giờ Việt Nam.</summary>
[Binding]
public sealed class DashboardFilterSteps(AcceptanceContext ctx, DashboardApi dashboard, StudentApi students, PhaseLifecycleApi lifecycle,
    TrackingSeeder tracking)
{
    private const string Q = @"""([^""]*)""";

    private static readonly IReadOnlyDictionary<string, string> Statuses = new Dictionary<string, string>
    {
        ["Tất cả"] = "all",
        ["Đang coaching"] = "active",
        ["Chờ kích hoạt"] = "pending",
        ["Tạm dừng"] = "paused",
        ["Đã kết thúc"] = "ended",
    };

    private static readonly IReadOnlyDictionary<string, string> PhaseFilters = new Dictionary<string, string>
    {
        ["Tất cả"] = "all",
        ["Đang chạy"] = "running",
        ["Đã lên lịch"] = "scheduled",
        ["Nháp"] = "draft",
    };

    private DateOnly Today => dashboard.Today;

    private IReadOnlyList<string> Names => dashboard.Last!.Rows.Select(r => r.FullName).ToList();

    private async Task ChangeStatusAsync(string student, string status) =>
        Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(student, status, "Chuẩn bị kịch bản")).StatusCode);

    /// <summary>Phase đang chạy kết thúc sau <paramref name="daysLeft"/> ngày (4 tuần, đủ buổi, không theo dõi chỉ số nào → không thiếu log/check-in).</summary>
    private Task<Guid> EndingInAsync(string student, string phase, int daysLeft) =>
        dashboard.RunningAsync(student, phase, Today.AddDays(daysLeft - 27), 4, DashboardApi.FullWeek.Take(1).ToList(), CheckInMetric.None);

    // ---------- Given ----------

    // @BR-f08-dashboard-tien-do-010: dựng phase khi còn Đang coaching rồi mới kết thúc coaching (học viên đã kết thúc không tạo được phase)
    [Given("^học viên " + Q + " đã kết thúc coaching và (phase đang chạy còn 3 ngày, đã có phase kế tiếp|phase đang chạy đã quá hạn, không có phase kế tiếp|mọi phase đã kết thúc)$")]
    public async Task EndedWith(string student, string situation)
    {
        await dashboard.StudentAsync(student);
        switch (situation)
        {
            case "phase đang chạy còn 3 ngày, đã có phase kế tiếp":
                await EndingInAsync(student, "Phase 2", 3);
                await lifecycle.CreateDraftAsync(student, "Phase 3", Today.AddDays(4), 4);
                break;
            case "phase đang chạy đã quá hạn, không có phase kế tiếp":
                await EndingInAsync(student, "Phase 2", -2);
                break;
            default:
                await lifecycle.SeedEndedAsync(student, "Phase 1", Today.AddDays(-1));
                break;
        }
        await ChangeStatusAsync(student, "Ended");
    }

    // @BR-f08-dashboard-tien-do-011
    [Given("^có học viên " + Q + " email " + Q + " và học viên " + Q + " email " + Q + "$")]
    public async Task TwoWithEmails(string first, string firstEmail, string second, string secondEmail)
    {
        await tracking.ActivateAsync((await students.CreateOkAsync(first, firstEmail)).Id);
        await tracking.ActivateAsync((await students.CreateOkAsync(second, secondEmail)).Id);
    }

    // @BR-f08-dashboard-tien-do-012
    [Given("^có học viên đang coaching " + Q + ", chờ kích hoạt " + Q + ", tạm dừng " + Q + " và đã kết thúc " + Q + "$")]
    public async Task FourStatuses(string active, string pending, string paused, string ended)
    {
        await dashboard.StudentAsync(active);
        await dashboard.StudentAsync(pending, activated: false);
        await dashboard.StudentAsync(paused);
        await ChangeStatusAsync(paused, "Paused");
        await dashboard.StudentAsync(ended);
        await ChangeStatusAsync(ended, "Ended");
    }

    // @BR-f08-dashboard-tien-do-012
    [Given("^có học viên đang coaching " + Q + " và đã kết thúc " + Q + "$")]
    public async Task ActiveAndEnded(string active, string ended)
    {
        await dashboard.StudentAsync(active);
        await dashboard.StudentAsync(ended);
        await ChangeStatusAsync(ended, "Ended");
    }

    // @BR-f08-dashboard-tien-do-013
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy và phase " + Q + " nháp$")]
    public async Task RunningAndDraft(string student, string running, string draft)
    {
        await dashboard.StudentAsync(student);
        dashboard.RunningPhases[student] = await lifecycle.SeedRunningAsync(student, running, Today.AddDays(-7), 4);
        await lifecycle.CreateDraftAsync(student, draft, Today.AddDays(30), 4);
    }

    // @BR-f08-dashboard-tien-do-013
    [Given("^học viên " + Q + " chỉ có phase " + Q + " đã lên lịch$")]
    public async Task OnlyScheduled(string student, string phase)
    {
        await dashboard.StudentAsync(student);
        await lifecycle.SeedScheduledAsync(student, phase, Today.AddDays(7));
    }

    // @BR-f08-dashboard-tien-do-014: N học viên có review Đã nộp, chỉ một tên khớp từ khoá (kiểm tiền đề bằng cùng phép chuẩn hoá với server)
    [Given(@"^có (\d+) học viên có review chờ xem, trong đó chỉ " + Q + " khớp từ khoá " + Q + "$")]
    public async Task ReviewsWithKeyword(int count, string matching, string keyword)
    {
        var names = new[] { matching, "Lê Quốc Bảo", "Hoàng Minh Đức", "Vũ Minh Tâm" }.Take(count).ToList();
        Assert.Equal(count, names.Count);
        foreach (var name in names)
        {
            var studentId = await dashboard.StudentAsync(name);
            var phaseId = await dashboard.RunningAsync(name, $"Phase của {name}", Today.AddDays(-14), 4, DashboardApi.FullWeek.Take(1).ToList(),
                CheckInMetric.None);
            dashboard.Reviews[(name, 2)] = await tracking.ReviewAsync(studentId, phaseId, 2, TrackingSeeder.Vn(Today.AddDays(-1), 21));
        }
        Assert.Equal(new[] { matching }, names.Where(n => SearchText.Normalize(n).Contains(SearchText.Normalize(keyword), StringComparison.Ordinal)));
    }

    // @BR-f08-dashboard-tien-do-014
    [Given("^học viên tạm dừng " + Q + " và học viên đang coaching " + Q + " cùng có phase còn 3 ngày$")]
    public async Task PausedAndActiveEnding(string paused, string active)
    {
        foreach (var student in new[] { paused, active })
        {
            await dashboard.StudentAsync(student);
            await EndingInAsync(student, $"Phase của {student}", 3);
        }
        await ChangeStatusAsync(paused, "Paused");
    }

    // @BR-f08-dashboard-tien-do-015
    [Given("^học viên " + Q + " là học viên duy nhất, phase đang chạy còn 4 ngày và chưa có phase kế tiếp$")]
    public async Task OnlyStudentEnding(string student)
    {
        await dashboard.StudentAsync(student);
        await EndingInAsync(student, "Phase 1", 4);
        Assert.Equal(new[] { student }, students.Ids.Keys);
    }

    // NFR-f08-dashboard-tien-do-002
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy$")]
    public async Task HasRunningPhase(string student, string phase)
    {
        await dashboard.StudentAsync(student);
        dashboard.RunningPhases[student] = await lifecycle.SeedRunningAsync(student, phase, Today.AddDays(-7), 4);
    }

    // NFR-f08-dashboard-tien-do-003: "08/12/2026 00:30" giờ VN = 07/12 17:30 UTC
    [Given("^bây giờ là " + Q + @" giờ Việt Nam \(vẫn là ngày " + Q + @" theo UTC\)$")]
    public async Task VietnamMidnight(string vietnamTime, string utcDate)
    {
        var parts = vietnamTime.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        var instant = StepText.VietnamTime(parts[0], time.Hour, time.Minute);
        Assert.Equal(StepText.ParseDate(utcDate), DateOnly.FromDateTime(instant.UtcDateTime));
        await students.MoveClockToAsync(instant);
    }

    // ---------- When ----------

    // @BR-f08-dashboard-tien-do-010
    [When("^coach xem việc cần xử lý của các học viên đã kết thúc$")]
    public Task ViewEnded() => dashboard.ViewAsync(status: "ended");

    // @BR-f08-dashboard-tien-do-011 @BR-f08-dashboard-tien-do-014
    [When("^coach tìm học viên với " + Q + "$")]
    public Task Search(string keyword) => dashboard.ViewAsync(q: keyword);

    // @BR-f08-dashboard-tien-do-012
    [When("^coach xem việc cần xử lý với trạng thái " + Q + "$")]
    public Task ViewStatus(string status) => dashboard.ViewAsync(status: Statuses[status]);

    // @BR-f08-dashboard-tien-do-013
    [When("^coach xem việc cần xử lý với phase " + Q + "$")]
    public Task ViewPhase(string phase) => dashboard.ViewAsync(phase: PhaseFilters[phase]);

    // @BR-f08-dashboard-tien-do-014
    [When("^coach xem nhóm " + Q + " với trạng thái " + Q + "$")]
    public Task ViewGroupWithStatus(string group, string status) =>
        dashboard.ViewAsync(status: Statuses[status], group: DashboardText.Groups[group]);

    // NFR-f08-dashboard-tien-do-002: học viên (có mật khẩu riêng) gọi API của khu vực coach
    [When("^học viên đó đăng nhập web học viên và yêu cầu xem việc cần xử lý của coach$")]
    public async Task StudentRequestsDashboard()
    {
        await lifecycle.LoginStudentAsync();
        await ctx.GetAsync(DashboardApi.Url, lifecycle.StudentToken);
    }

    // ---------- Then ----------

    // @BR-f08-dashboard-tien-do-010
    [Then("^học viên " + Q + " không thuộc nhóm việc nào$")]
    public void NoGroup(string student) => Assert.Empty(DashboardText.GroupsOf(dashboard.Row(student)));

    // @BR-f08-dashboard-tien-do-011
    [Then("^kết quả chỉ có học viên " + Q + "$")]
    public void OnlyResult(string student) => Assert.Equal(new[] { student }, Names);

    // @BR-f08-dashboard-tien-do-012 @BR-f08-dashboard-tien-do-013
    [Then("^danh sách có (.+)$")]
    public void ListHas(string list)
    {
        foreach (var name in StepText.Quoted(list))
            Assert.Contains(name, Names);
    }

    [Then("^danh sách không có " + Q + "$")]
    public void ListLacks(string student) => Assert.DoesNotContain(student, Names);

    [Then("^danh sách chỉ có " + Q + "$")]
    public void ListOnly(string student) => Assert.Equal(new[] { student }, Names);

    // @BR-f08-dashboard-tien-do-015
    [Then(@"^""Tất cả"" có (\d+) học viên$")]
    public void AllCount(int count) => Assert.Equal(count, dashboard.Last!.Groups.Single(g => g.Key == "all").Count);

    // NFR-f08-dashboard-tien-do-002
    [Then("^hệ thống từ chối vì học viên không có quyền$")]
    public void Forbidden() => Assert.Equal(HttpStatusCode.Forbidden, ctx.LastResponse!.StatusCode);
}
```

- [x] **Step 5: Bỏ tag 12 scenario của Task 4 rồi chạy acceptance**

Trong `features/theo-doi/dashboard/viec-can-xu-ly.feature`, xoá dòng `    @ignore @chua-lam-f08` ngay trên: scenario "Học viên đã kết thúc coaching không có việc nào" (Rule `-010`), mọi scenario của Rule `-011` (1), `-012` (2), `-013` (3), `-014` (2), `-015` (1), `@NFR-f08-dashboard-tien-do-001` (1), `@NFR-f08-dashboard-tien-do-003` (1). GIỮ tag của Rule `@NFR-f08-dashboard-tien-do-002` (cần endpoint tiến độ — Task 5).

Run:
```bash
grep -c "@chua-lam-f08" features/theo-doi/dashboard/viec-can-xu-ly.feature
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
```
Expected: `1`; acceptance PASS, không test nào Failed (NFR-001 bị filter `manual` loại).

- [x] **Step 6: Chạy Domain + Application rồi commit**

```bash
dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~Tracking"
dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj
git add backend/src/Coaching.Application/Tracking backend/tests/Coaching.Application.Tests/Tracking backend/tests/Coaching.Api.IntegrationTests/Tracking backend/tests/Coaching.Acceptance/Steps/DashboardFilterSteps.cs features/theo-doi/dashboard/viec-can-xu-ly.feature
git commit -m "$(cat <<'EOF'
feat(tracking): F08 T4 dashboard tìm, lọc, đếm sau lọc, số truy vấn cố định, phân quyền

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

Expected: Domain + Application PASS.

---
### Task 5: API tiến độ phase — `ProgressMath`, `PhaseProgressCalculator`, `GET /api/admin/students/{id}/phases/{phaseId}/progress`

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/{TrackedMetric.cs, ProgressMath.cs, PhaseProgressCalculator.cs}`
- Modify: `backend/src/Coaching.Application/Tracking/TrackingDtos.cs` (DTO tiến độ)
- Create: `backend/src/Coaching.Application/Tracking/PhaseProgressViews.cs`, `backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Tracking/{ProgressMathTests.cs, PhaseProgressCalculatorTests.cs}`, `backend/tests/Coaching.Api.IntegrationTests/Tracking/PhaseProgressApiTests.cs`, `backend/tests/Coaching.Acceptance/Support/{ProgressApi.cs, ProgressText.cs}`, `backend/tests/Coaching.Acceptance/Steps/PhaseProgressSteps.cs`
- Test (M): `backend/tests/Coaching.Api.IntegrationTests/Tracking/DashboardRequests.cs`
- Modify: `features/theo-doi/tien-do/tien-do-phase.feature` (bỏ 19 tag), `features/theo-doi/dashboard/viec-can-xu-ly.feature` (bỏ 1 tag NFR-002)

**Interfaces:**
- Consumes: Task 1 — `SessionLog`, `SetLog`, `CheckIn`, `SessionMove`, `ITrackingRepository`, `TrackingSeeder` (`CheckInAsync`, `LogAsync`, `MoveAsync`, `VersionAsync`, `WeightsAsync`, `Vn`); Task 3 — `PlannedSchedule` (`Of`, `LastDayOf`, `Contains`, `ContentOn`, `Sessions`), `PlanContent`; Task 2 — `DashboardApi` (`StudentAsync`, `RunningAsync`, `EndedAsync`, `RunningPhases`, `ThatStudent`, `Today`, `Url`), `DashboardRequests.SetPhaseAsync`; có sẵn — `Phase`, `PhaseErrors.NotFound`, `StudentErrors.NotFound/CoachNotFound`, `TargetDto.Of`, `ActivityTargets`, `ActivityTarget`, `TargetKind`, `IStudentRepository.GetAsync`, `IPhaseRepository.GetAsync`, `PhaseFixtures`, `PlanExerciseApi.EnsureExerciseAsync`, `PhaseLifecycleApi.LoginStudentAsync/StudentToken`, `StudentApi.MoveClockToAsync`.
- Produces:
  ```csharp
  // ── Domain/Tracking/TrackedMetric.cs ────────────────────────────────────────────────────────────
  public enum TrackedMetric { Weight, Steps, Sleep, TrainingAdherence, DietAdherence, Waist }
  public static class TrackedMetrics
  {
      public static IReadOnlyList<TrackedMetric> Of(CheckInMetric metrics);   // Tuân thủ → tập + ăn
      public static decimal? ValueOf(CheckIn checkIn, TrackedMetric metric);
      public static string Code(TrackedMetric metric);                        // weight | steps | sleep | trainingAdherence | dietAdherence | waist
  }
  // ── Domain/Tracking/ProgressMath.cs ─────────────────────────────────────────────────────────────
  public static class ProgressMath
  {
      public static int Completed(IEnumerable<SessionLog> logs);
      public static decimal? Average(IEnumerable<decimal> values);            // null khi không có giá trị; làm tròn 2 chữ số
      public static decimal? SetVolume(decimal? kg, int? reps);
      public static decimal Volume(IEnumerable<SetLog> sets);
      public static decimal? Difference(decimal? previous, decimal? current);
      public static decimal? VolumeChangePercent(decimal previous, decimal current);  // null trừ khi cả hai > 0; 1 chữ số
  }
  // ── Domain/Tracking/PhaseProgressCalculator.cs ──────────────────────────────────────────────────
  public sealed record SessionCount(int Planned, int Completed);
  public sealed record MetricTarget(ActivityTarget? Range, string? Text) { public static readonly MetricTarget None; }
  public sealed record MetricProgress(TrackedMetric Metric, MetricTarget Target, decimal? Average, int Days);
  public sealed record ExerciseVolume(Guid ExerciseId, string Name, decimal Kg);
  public sealed record WeekProgress(int Number, DateOnly From, DateOnly To, bool Partial, int DaysPassed, SessionCount Sessions,
      IReadOnlyList<MetricProgress> Metrics, IReadOnlyList<ExerciseVolume> Volume);
  public sealed record PhaseSummary(int StartedWeeks, int DaysPassed, SessionCount Sessions, IReadOnlyList<MetricProgress> Averages,
      IReadOnlyList<ExerciseVolume> VolumePerWeek);
  public sealed record PhaseProgress(IReadOnlyList<WeekProgress> Weeks, PhaseSummary Summary);
  public static class PhaseProgressCalculator
  { public static PhaseProgress Calculate(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns, DateOnly today); }
  // ── Application ─────────────────────────────────────────────────────────────────────────────────
  // DTO: PhaseProgressDto(Phase, Weeks, Summary, Previous, Comparison), ProgressPhaseDto(Id, Name, Status, StartDate, EndDate, EndedOn, Weeks),
  //   ProgressWeekDto(Number, From, To, Partial, DaysPassed, Sessions, Metrics, Volume), SessionCountDto(Planned, Completed),
  //   ProgressMetricDto(Code, Target, TargetText, Average, Days), ExerciseVolumeDto(ExerciseId, Name, Kg),
  //   PhaseSummaryDto(Id, Name, Weeks, StartedWeeks, DaysPassed, Sessions, Averages, VolumePerWeek),
  //   ComparisonRowDto(Code, ExerciseId, Name, Previous, Current, Change, Unit)
  public static class PhaseProgressViews { public static PhaseProgressDto ToDto(Phase phase, PhaseProgress progress); }   // Previous null, Comparison []
  public sealed class GetPhaseProgressHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
      ITrackingRepository tracking, IClock clock)
  { public Task<Result<PhaseProgressDto>> HandleAsync(Guid studentId, Guid phaseId, CancellationToken ct = default); }
  // Api: GET /api/admin/students/{id}/phases/{phaseId}/progress → 200 PhaseProgressDto; 404 student.not_found / phase.not_found; học viên 403
  // Acceptance: ProgressApi (Url, MonWedToSat, TueToSat, Last, LastJson, DayInPhase, Today, EnsureTodayAsync, ViewAsync, Week, EnsurePhaseAsync,
  //   StartOfAsync, PlannedDays, Number), ProgressText (Codes, Number, Value, Target, Days, Kg, Change, Ratio)
  ```

**Owns:** `@BR-f08-dashboard-tien-do-018`, `@BR-f08-dashboard-tien-do-019`, `@BR-f08-dashboard-tien-do-020`, `@BR-f08-dashboard-tien-do-021`, `@BR-f08-dashboard-tien-do-022`, `@BR-f08-dashboard-tien-do-023`, `@BR-f08-dashboard-tien-do-024`, `@BR-f08-dashboard-tien-do-025`, `@BR-f08-dashboard-tien-do-029` | `@ADR-f08-dashboard-tien-do-005`

**Lệch / Giả định:**
- Chỉ tiêu của một tuần (BR-023) lấy theo phiên bản có hiệu lực vào ngày cuối được tính của tuần đó (ngày cuối tuần, hoặc hôm nay nếu tuần đang chạy). Spec ví dụ phiên bản đổi từ ngày đầu tuần; khi phiên bản đổi giữa tuần, tuần đó theo phiên bản mới.
- Buổi dự kiến tính tới hôm qua với phase Đang chạy; phase Đã kết thúc tính tới ngày kết thúc (khoảng đã qua — BR-019). Buổi hoàn thành đếm mọi nhật ký Hoàn thành trong tuần tới hôm nay (spec không giới hạn tử số).
- Số ngày đã qua của tuần (BR-020) tính cả hôm nay (ví dụ spec "hôm nay là ngày 3 → 2/3 ngày").
- Volume "mỗi tuần" của phase (dùng cho so sánh — Task 6) = tổng volume / số tuần đã bắt đầu.
- Hai chỉ số Tuân thủ tập / Tuân thủ ăn tách thành hai dòng (cờ `CheckInMetric.Adherence` của phase bật cả hai); vòng eo theo dõi hằng tuần nhưng trung bình vẫn theo ngày có giá trị.

- [x] **Step 1: Domain test `ProgressMath` (đỏ)**

`backend/tests/Coaching.Domain.Tests/Tracking/ProgressMathTests.cs`:

```csharp
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ProgressMathTests
{
    private static readonly Guid Exercise = Guid.NewGuid();
    private static readonly DateTimeOffset At = new(2026, 11, 3, 19, 0, 0, TimeSpan.FromHours(7));

    private static SessionLog Log(SessionLogStatus status, params SetEntry[] sets) =>
        SessionLog.Record(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 11, 3), "Push", status, sets, At);

    // @BR-f08-dashboard-tien-do-018: chỉ nhật ký Hoàn thành
    [Fact]
    public void BR018_Only_completed_logs_count()
    {
        SessionLog[] logs =
        [
            Log(SessionLogStatus.Completed), Log(SessionLogStatus.Completed), Log(SessionLogStatus.Completed),
            Log(SessionLogStatus.Draft), Log(SessionLogStatus.Skipped),
        ];

        Assert.Equal(3, ProgressMath.Completed(logs));
    }

    // @BR-f08-dashboard-tien-do-020: trung bình chỉ trên ngày có giá trị, 0 hợp lệ, không ngày nào → không có trung bình
    [Fact]
    public void BR020_Average_uses_only_days_with_values_and_zero_is_a_value()
    {
        Assert.Equal(72.7m, ProgressMath.Average([72.5m, 72.8m, 72.6m, 72.9m, 72.7m]));
        Assert.Equal(6666.67m, ProgressMath.Average([10000m, 10000m, 0m]));
        Assert.Null(ProgressMath.Average([]));
    }

    // @BR-f08-dashboard-tien-do-021: set đủ kg và reps; 0 kg cộng 0; thiếu reps không tính
    [Fact]
    public void BR021_Volume_counts_sets_with_both_kg_and_reps()
    {
        var log = Log(SessionLogStatus.Completed,
            new SetEntry(Exercise, "Incline DB press", 26m, 10), new SetEntry(Exercise, "Incline DB press", 26m, 10),
            new SetEntry(Exercise, "Incline DB press", 26m, 10), new SetEntry(Exercise, "Incline DB press", 0m, 12),
            new SetEntry(Exercise, "Incline DB press", 26m, null));

        Assert.Equal(780m, ProgressMath.Volume(log.Sets));
        Assert.Null(ProgressMath.SetVolume(26m, null));
        Assert.Equal(0m, ProgressMath.SetVolume(0m, 12));
    }

    // @BR-f08-dashboard-tien-do-022: % thay đổi chỉ khi cả hai bên có volume > 0
    [Fact]
    public void BR022_Volume_change_needs_volume_on_both_sides()
    {
        Assert.Equal(4.7m, ProgressMath.VolumeChangePercent(620m, 649m));
        Assert.Equal(10.7m, ProgressMath.VolumeChangePercent(1480m, 1638m));
        Assert.Null(ProgressMath.VolumeChangePercent(0m, 649m));
        Assert.Null(ProgressMath.VolumeChangePercent(620m, 0m));
    }

    // @BR-f08-dashboard-tien-do-027 (dùng ở Task 6): chênh lệch tuyệt đối; một bên không có trung bình → không có thay đổi
    [Fact]
    public void BR027_Difference_is_absolute_and_needs_both_averages()
    {
        Assert.Equal(-0.8m, ProgressMath.Difference(73.4m, 72.6m));
        Assert.Equal(830m, ProgressMath.Difference(9400m, 10230m));
        Assert.Null(ProgressMath.Difference(null, 7m));
    }
}
```

- [x] **Step 2: Domain test `PhaseProgressCalculator` (đỏ)**

`backend/tests/Coaching.Domain.Tests/Tracking/PhaseProgressCalculatorTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class PhaseProgressCalculatorTests
{
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly (string, int)[] TueToSat = [("Push", 1), ("Pull", 2), ("Legs", 3), ("Upper", 4), ("Lower", 5)];
    private static readonly (string, int)[] MonWedToSat = [("Push", 0), ("Pull", 2), ("Legs", 3), ("Upper", 4), ("Lower", 5)];

    private static DateTimeOffset Vn(DateOnly day, int hour = 20) => new(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.FromHours(7));

    /// <summary>Phase Nháp đủ buổi (mỗi buổi một bài), chỉ số + chỉ tiêu cho trước, rồi phát hành ngày <paramref name="publishedOn"/> (Đang chạy, Bản 1).</summary>
    private static Phase Running(DateOnly start, (string Name, int Weekday)[] sessions, DateOnly publishedOn, int weeks = 4,
        CheckInMetric metrics = CheckInMetrics.Default, ActivityTargets? targets = null)
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(start, weeks, sessions.Length, "Phase 2"),
            sessions.Select(s => (s.Name, (int?)s.Weekday, 1)).ToArray());
        phase.SetCheckInMetrics(metrics);
        if (targets is not null)
            phase.SetTargets(targets);
        phase.Publish(publishedOn, programHasRunning: false, startToday: false, Vn(publishedOn, 0), Coach);
        return phase;
    }

    private static IEnumerable<DateOnly> PlannedDays((string Name, int Weekday)[] sessions, DateOnly from, DateOnly to)
    {
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (sessions.Any(s => s.Weekday == PhaseSession.WeekdayOf(day)))
                yield return day;
        }
    }

    private static SessionLog Log(Phase phase, DateOnly day, SessionLogStatus status = SessionLogStatus.Completed, params SetEntry[] sets) =>
        SessionLog.Record(phase.StudentId, phase.Id, day, "Buổi tập", status, sets, Vn(day, 19));

    private static CheckIn CheckInOn(Phase phase, DateOnly day, CheckInValues values) =>
        CheckIn.Record(phase.StudentId, day, values, Vn(day));

    private static CheckInValues Weight(decimal kg) => new(kg, null, null, null, null, null);

    private static MetricProgress Metric(WeekProgress week, TrackedMetric metric) => week.Metrics.Single(m => m.Metric == metric);

    // @BR-f08-dashboard-tien-do-018: tuần 1 xong với 3 Hoàn thành, 1 Lưu dở, 1 Bỏ buổi → 3 buổi hoàn thành / 5 dự kiến
    [Fact]
    public void BR018_Week_counts_only_completed_logs()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var days = PlannedDays(TueToSat, D(11, 10), D(11, 16)).ToList();
        SessionLog[] logs =
        [
            Log(phase, days[0]), Log(phase, days[1]), Log(phase, days[2]),
            Log(phase, days[3], SessionLogStatus.Draft), Log(phase, days[4], SessionLogStatus.Skipped),
        ];

        var week = PhaseProgressCalculator.Calculate(phase, [], logs, [], D(11, 17)).Weeks[0];

        Assert.Equal(new SessionCount(5, 3), week.Sessions);
    }

    // @BR-f08-dashboard-tien-do-019: buổi dự kiến tới hôm qua (buổi hôm nay chưa tính) → "9/10"
    [Fact]
    public void BR019_Running_phase_counts_planned_sessions_up_to_yesterday()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var logs = PlannedDays(TueToSat, D(11, 10), D(11, 23)).Take(9).Select(d => Log(phase, d)).ToList();

        var progress = PhaseProgressCalculator.Calculate(phase, [], logs, [], D(11, 24));

        Assert.Equal(new SessionCount(10, 9), progress.Summary.Sessions);
        Assert.Equal(0, progress.Weeks[2].Sessions.Planned);
    }

    // @BR-f08-dashboard-tien-do-019 @ADR-f08-dashboard-tien-do-003: Bản 2 từ thứ Tư 18/11 bỏ buổi thứ Sáu → tuần 2 có 4 buổi dự kiến
    [Fact]
    public void BR019_Planned_sessions_follow_the_version_of_each_day()
    {
        var phase = Running(D(11, 10), MonWedToSat, D(11, 18));
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { Sessions = content.Sessions.Where(s => s.Weekday != 4).ToList(), SessionsPerWeek = 4 },
            D(11, 18), "Bỏ buổi thứ Sáu", D(11, 18), Coach, Vn(D(11, 18), 9));

        var progress = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 24));

        Assert.Equal(new[] { 5, 4 }, progress.Weeks.Take(2).Select(w => w.Sessions.Planned));
    }

    // @BR-f08-dashboard-tien-do-019 @ADR-f08-dashboard-tien-do-002: buổi thứ Hai dời sang thứ Ba vẫn là một buổi
    [Fact]
    public void BR019_A_moved_session_is_still_one_planned_session()
    {
        var phase = Running(D(11, 9), MonWedToSat, D(11, 9));

        var week = PhaseProgressCalculator.Calculate(phase, [SessionMove.Create(phase.Id, D(11, 9), D(11, 10))], [], [], D(11, 24)).Weeks[0];

        Assert.Equal(5, week.Sessions.Planned);
    }

    // @BR-f08-dashboard-tien-do-019 @BR-f08-dashboard-tien-do-023: phase đã kết thúc đếm đủ mọi tuần → "19/20", có tuần 1…4
    [Fact]
    public void BR019_Ended_phase_counts_every_week()
    {
        var phase = Running(D(10, 5), MonWedToSat, D(10, 5));
        phase.End(D(11, 1));
        var logs = PlannedDays(MonWedToSat, D(10, 5), D(11, 1)).Take(19).Select(d => Log(phase, d)).ToList();

        var progress = PhaseProgressCalculator.Calculate(phase, [], logs, [], D(11, 1));

        Assert.Equal(new SessionCount(20, 19), progress.Summary.Sessions);
        Assert.Equal(new[] { 1, 2, 3, 4 }, progress.Weeks.Select(w => w.Number));
        Assert.All(progress.Weeks, w => Assert.False(w.Partial));
    }

    // @BR-f08-dashboard-tien-do-020: trung bình tuần trên ngày có giá trị, kèm số ngày có giá trị / số ngày đã qua (tuần đang chạy tính cả hôm nay)
    [Fact]
    public void BR020_Week_average_uses_days_with_values_over_days_passed()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        decimal[] weights = [72.5m, 72.8m, 72.6m, 72.9m, 72.7m];
        var checkIns = weights.Select((kg, i) => CheckInOn(phase, D(11, 10).AddDays(i), new CheckInValues(kg, i < 2 ? 10000 : i == 2 ? 0 : (int?)null, null, null, null, null)))
            .Append(CheckInOn(phase, D(11, 17), Weight(72.4m)))
            .Append(CheckInOn(phase, D(11, 18), Weight(72.2m)))
            .ToList();

        var progress = PhaseProgressCalculator.Calculate(phase, [], [], checkIns, D(11, 19));

        var first = progress.Weeks[0];
        Assert.Equal((72.7m, 5, 7), (Metric(first, TrackedMetric.Weight).Average!.Value, Metric(first, TrackedMetric.Weight).Days, first.DaysPassed));
        Assert.Equal((6666.67m, 3), (Metric(first, TrackedMetric.Steps).Average!.Value, Metric(first, TrackedMetric.Steps).Days));
        Assert.Null(Metric(first, TrackedMetric.Sleep).Average);
        var second = progress.Weeks[1];
        Assert.Equal((2, 3, true), (Metric(second, TrackedMetric.Weight).Days, second.DaysPassed, second.Partial));
    }

    // @BR-f08-dashboard-tien-do-021: volume theo bài ở mọi buổi đã có nhật ký (kể cả Lưu dở)
    [Fact]
    public void BR021_Volume_per_exercise_includes_draft_logs()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var incline = Guid.NewGuid();
        var lat = Guid.NewGuid();
        SessionLog[] logs =
        [
            Log(phase, D(11, 10), SessionLogStatus.Completed,
                new SetEntry(incline, "Incline DB press", 26m, 10), new SetEntry(incline, "Incline DB press", 26m, 10),
                new SetEntry(incline, "Incline DB press", 26m, 10), new SetEntry(incline, "Incline DB press", 0m, 12),
                new SetEntry(incline, "Incline DB press", 26m, null)),
            Log(phase, D(11, 11), SessionLogStatus.Draft, new SetEntry(lat, "Lat pulldown", 20m, 10), new SetEntry(lat, "Lat pulldown", 20m, 10)),
        ];

        var week = PhaseProgressCalculator.Calculate(phase, [], logs, [], D(11, 17)).Weeks[0];

        Assert.Equal(new[] { ("Incline DB press", 780m), ("Lat pulldown", 400m) }, week.Volume.Select(v => (v.Name, v.Kg)));
    }

    // @BR-f08-dashboard-tien-do-023: chỉ tuần đã bắt đầu; chỉ tiêu theo phiên bản hiệu lực trong tuần (Bản 2 đổi bước từ ngày đầu tuần 2)
    [Fact]
    public void BR023_Started_weeks_only_with_the_targets_of_their_version()
    {
        var steps = new ActivityTarget(TargetKind.Range, 8000m, 10000m);
        var phase = Running(D(11, 10), TueToSat, D(11, 17), weeks: 8, targets: ActivityTargets.Create(steps, null, null, null, null));
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { Targets = content.Targets with { Steps = new ActivityTarget(TargetKind.Range, 10000m, 12000m) } },
            D(11, 17), "Tăng bước", D(11, 17), Coach, Vn(D(11, 17), 9));

        var progress = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 25));

        Assert.Equal(new[] { 1, 2, 3 }, progress.Weeks.Select(w => w.Number));
        Assert.Equal(steps, Metric(progress.Weeks[0], TrackedMetric.Steps).Target.Range);
        Assert.Equal(new ActivityTarget(TargetKind.Range, 10000m, 12000m), Metric(progress.Weeks[1], TrackedMetric.Steps).Target.Range);
        Assert.Equal(2, progress.Weeks[2].DaysPassed);
    }

    // @BR-f08-dashboard-tien-do-024: cân nặng nêu nguyên văn chữ coach ghi; tuân thủ không có chỉ tiêu
    [Fact]
    public void BR024_Weight_target_is_the_coach_text_and_adherence_has_none()
    {
        var targets = ActivityTargets.Create(new ActivityTarget(TargetKind.Range, 10000m, 12000m), null, null, null, "Giảm 0,2–0,4 kg/tuần");
        var phase = Running(D(11, 10), TueToSat, D(11, 10), targets: targets);

        var week = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 17)).Weeks[0];

        Assert.Equal(new MetricTarget(null, "Giảm 0,2–0,4 kg/tuần"), Metric(week, TrackedMetric.Weight).Target);
        Assert.Equal(new MetricTarget(new ActivityTarget(TargetKind.Range, 10000m, 12000m), null), Metric(week, TrackedMetric.Steps).Target);
        Assert.Equal(MetricTarget.None, Metric(week, TrackedMetric.DietAdherence).Target);
    }

    // @BR-f08-dashboard-tien-do-025: chỉ số không theo dõi không có trong tiến độ
    [Fact]
    public void BR025_Untracked_metrics_are_left_out()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var withWaist = Running(D(11, 10), TueToSat, D(11, 10), metrics: CheckInMetrics.Default | CheckInMetric.Waist);

        Assert.Equal(
            new[] { TrackedMetric.Weight, TrackedMetric.Steps, TrackedMetric.Sleep, TrackedMetric.TrainingAdherence, TrackedMetric.DietAdherence },
            PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 17)).Weeks[0].Metrics.Select(m => m.Metric));
        Assert.Contains(TrackedMetric.Waist, PhaseProgressCalculator.Calculate(withWaist, [], [], [], D(11, 17)).Weeks[0].Metrics.Select(m => m.Metric));
    }

    // @BR-f08-dashboard-tien-do-029: phase đang chạy quá hạn có tuần 5 và tính ngày quá hạn; phase đã kết thúc dừng ở ngày kết thúc
    [Fact]
    public void BR029_Overdue_days_belong_to_a_running_phase_until_it_ends()
    {
        var running = Running(D(11, 10), TueToSat, D(11, 10));
        var overdue = PhaseProgressCalculator.Calculate(running, [], [], [CheckInOn(running, D(12, 8), Weight(72m))], D(12, 10));

        Assert.Equal(5, overdue.Weeks.Count);
        Assert.Equal(72m, Metric(overdue.Weeks[4], TrackedMetric.Weight).Average);
        Assert.Equal((72m, 1), (overdue.Summary.Averages.Single(m => m.Metric == TrackedMetric.Weight).Average!.Value,
            overdue.Summary.Averages.Single(m => m.Metric == TrackedMetric.Weight).Days));

        var ended = Running(D(11, 10), TueToSat, D(11, 10));
        ended.End(D(12, 7));
        var stopped = PhaseProgressCalculator.Calculate(ended, [], [], [CheckInOn(ended, D(12, 8), Weight(72m))], D(12, 10));

        Assert.Equal(4, stopped.Weeks.Count);
        Assert.Null(stopped.Summary.Averages.Single(m => m.Metric == TrackedMetric.Weight).Average);
    }
}
```

- [x] **Step 3: Chạy test để thấy đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~ProgressMathTests|FullyQualifiedName~PhaseProgressCalculatorTests"`
Expected: FAIL biên dịch — `The name 'ProgressMath' does not exist in the current context`.

- [x] **Step 4: Domain — `TrackedMetric`, `ProgressMath`, `PhaseProgressCalculator`**

`backend/src/Coaching.Domain/Tracking/TrackedMetric.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>Chỉ số check-in hiển thị trong tiến độ — cờ Tuân thủ của phase tách thành tuân thủ tập và tuân thủ ăn.</summary>
public enum TrackedMetric
{
    Weight,
    Steps,
    Sleep,
    TrainingAdherence,
    DietAdherence,
    Waist,
}

public static class TrackedMetrics
{
    /// <summary>@BR-f08-dashboard-tien-do-025: chỉ số phase theo dõi, theo thứ tự hiển thị; không theo dõi → không có.</summary>
    public static IReadOnlyList<TrackedMetric> Of(CheckInMetric metrics)
    {
        var result = new List<TrackedMetric>(6);
        if (metrics.HasFlag(CheckInMetric.Weight))
            result.Add(TrackedMetric.Weight);
        if (metrics.HasFlag(CheckInMetric.Steps))
            result.Add(TrackedMetric.Steps);
        if (metrics.HasFlag(CheckInMetric.Sleep))
            result.Add(TrackedMetric.Sleep);
        if (metrics.HasFlag(CheckInMetric.Adherence))
        {
            result.Add(TrackedMetric.TrainingAdherence);
            result.Add(TrackedMetric.DietAdherence);
        }
        if (metrics.HasFlag(CheckInMetric.Waist))
            result.Add(TrackedMetric.Waist);
        return result;
    }

    public static decimal? ValueOf(CheckIn checkIn, TrackedMetric metric)
    {
        ArgumentNullException.ThrowIfNull(checkIn);
        return metric switch
        {
            TrackedMetric.Weight => checkIn.WeightKg,
            TrackedMetric.Steps => checkIn.Steps,
            TrackedMetric.Sleep => checkIn.SleepHours,
            TrackedMetric.TrainingAdherence => checkIn.TrainingAdherence,
            TrackedMetric.DietAdherence => checkIn.DietAdherence,
            TrackedMetric.Waist => checkIn.WaistCm,
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, null),
        };
    }

    public static string Code(TrackedMetric metric) => metric switch
    {
        TrackedMetric.Weight => "weight",
        TrackedMetric.Steps => "steps",
        TrackedMetric.Sleep => "sleep",
        TrackedMetric.TrainingAdherence => "trainingAdherence",
        TrackedMetric.DietAdherence => "dietAdherence",
        TrackedMetric.Waist => "waist",
        _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, null),
    };
}
```

`backend/src/Coaching.Domain/Tracking/ProgressMath.cs`:

```csharp
namespace Coaching.Domain.Tracking;

/// <summary>
/// NFR-f08-dashboard-tien-do-004: MỘT cách tính cho buổi hoàn thành, trung bình check-in, volume và thay đổi giữa hai phase — tiến độ, so sánh phase
/// (và trang Tiến độ học viên HV07 về sau) đều gọi lớp này.
/// </summary>
public static class ProgressMath
{
    /// <summary>@BR-f08-dashboard-tien-do-018: chỉ nhật ký Hoàn thành.</summary>
    public static int Completed(IEnumerable<SessionLog> logs)
    {
        ArgumentNullException.ThrowIfNull(logs);
        return logs.Count(l => l.Status == SessionLogStatus.Completed);
    }

    /// <summary>@BR-f08-dashboard-tien-do-020: trung bình trên các ngày có giá trị (0 hợp lệ); không có ngày nào → null ("—"). Làm tròn 2 chữ số.</summary>
    public static decimal? Average(IEnumerable<decimal> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var list = values.ToList();
        return list.Count == 0 ? null : Math.Round(list.Sum() / list.Count, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>@BR-f08-dashboard-tien-do-021: kg × reps khi có đủ cả hai; thiếu một → không tính.</summary>
    public static decimal? SetVolume(decimal? kg, int? reps) => kg is { } k && reps is { } r ? k * r : null;

    /// <summary>@BR-f08-dashboard-tien-do-021: tổng volume các set đủ kg và reps.</summary>
    public static decimal Volume(IEnumerable<SetLog> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        return sets.Sum(s => SetVolume(s.Kg, s.Reps) ?? 0m);
    }

    /// <summary>@BR-f08-dashboard-tien-do-027: chênh lệch tuyệt đối (sau − trước); một bên không có trung bình → null.</summary>
    public static decimal? Difference(decimal? previous, decimal? current) => previous is { } p && current is { } c ? c - p : null;

    /// <summary>
    /// @BR-f08-dashboard-tien-do-022 @BR-f08-dashboard-tien-do-027: % thay đổi volume, chỉ khi cả hai bên có volume &gt; 0; làm tròn 1 chữ số.
    /// </summary>
    public static decimal? VolumeChangePercent(decimal previous, decimal current) =>
        previous > 0m && current > 0m ? Math.Round((current - previous) / previous * 100m, 1, MidpointRounding.AwayFromZero) : null;
}
```

`backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

public sealed record SessionCount(int Planned, int Completed);

/// <summary>@BR-f08-dashboard-tien-do-024: bước / ngủ → chỉ tiêu cấu trúc; cân nặng → chữ coach ghi; tuân thủ, vòng eo → không có. Không có cờ đạt / không đạt.</summary>
public sealed record MetricTarget(ActivityTarget? Range, string? Text)
{
    public static readonly MetricTarget None = new(null, null);
}

/// <summary>Trung bình một chỉ số + số ngày có giá trị. Không có trường đánh giá (spec §5).</summary>
public sealed record MetricProgress(TrackedMetric Metric, MetricTarget Target, decimal? Average, int Days);

public sealed record ExerciseVolume(Guid ExerciseId, string Name, decimal Kg);

/// <summary>Một tuần đã bắt đầu: From/To là 7 ngày của tuần; Partial = tuần chưa trọn (đang chạy hoặc phase kết thúc giữa tuần).</summary>
public sealed record WeekProgress(int Number, DateOnly From, DateOnly To, bool Partial, int DaysPassed, SessionCount Sessions,
    IReadOnlyList<MetricProgress> Metrics, IReadOnlyList<ExerciseVolume> Volume);

/// <summary>Cả phase: số tuần đã bắt đầu, số ngày đã qua, buổi, trung bình trên mọi ngày có giá trị, volume mỗi tuần theo bài.</summary>
public sealed record PhaseSummary(int StartedWeeks, int DaysPassed, SessionCount Sessions, IReadOnlyList<MetricProgress> Averages,
    IReadOnlyList<ExerciseVolume> VolumePerWeek);

public sealed record PhaseProgress(IReadOnlyList<WeekProgress> Weeks, PhaseSummary Summary);

/// <summary>
/// @ADR-f08-dashboard-tien-do-005: chỉ tiêu và thực tế của một phase tính khi đọc (không lưu sẵn) — lịch dự kiến từ PlannedSchedule, mọi phép đếm /
/// trung bình / volume từ ProgressMath (NFR-f08-dashboard-tien-do-004). "Hôm nay" là ngày giờ Việt Nam do handler truyền.
/// </summary>
public static class PhaseProgressCalculator
{
    public static PhaseProgress Calculate(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs,
        IReadOnlyList<CheckIn> checkIns, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(moves);
        ArgumentNullException.ThrowIfNull(logs);
        ArgumentNullException.ThrowIfNull(checkIns);

        var schedule = PlannedSchedule.Of(phase, moves, today);
        var ended = phase.Status == PhaseStatus.Ended;
        // @BR-f08-dashboard-tien-do-020: ngày đã qua tính tới hôm nay; @BR-f08-dashboard-tien-do-029: phase đang chạy giữ ngày quá hạn, đã kết thúc dừng ở EndedOn
        var lastCounted = Min(schedule.LastDay, today);
        // @BR-f08-dashboard-tien-do-019: buổi dự kiến tới hôm qua; khoảng đã qua (phase kết thúc) → tới hết khoảng
        var sessionCutoff = ended ? schedule.LastDay : Min(schedule.LastDay, today.AddDays(-1));
        var phaseLogs = logs.Where(l => l.PhaseId == phase.Id && schedule.Contains(l.Date)).ToList();

        var weeks = new List<WeekProgress>();
        if (phase.Status is PhaseStatus.Running or PhaseStatus.Ended)
        {
            for (var number = 1; ; number++)
            {
                var from = phase.StartDate.AddDays(7 * (number - 1));
                // @BR-f08-dashboard-tien-do-023: chỉ tuần đã bắt đầu (phase quá hạn sang tuần 5 vẫn có tuần 5 — BR-f08-dashboard-tien-do-029)
                if (from > lastCounted)
                    break;
                var to = from.AddDays(6);
                var countedTo = Min(to, lastCounted);
                var planned = from <= sessionCutoff ? schedule.Sessions(from, Min(to, sessionCutoff)).Count : 0;
                var weekLogs = phaseLogs.Where(l => l.Date >= from && l.Date <= countedTo).ToList();
                // @BR-f08-dashboard-tien-do-023: chỉ tiêu theo phiên bản có hiệu lực vào ngày cuối được tính của tuần
                var content = schedule.ContentOn(countedTo);
                weeks.Add(new WeekProgress(number, from, to, to > lastCounted, countedTo.DayNumber - from.DayNumber + 1,
                    new SessionCount(planned, ProgressMath.Completed(weekLogs)),
                    Metrics(content, checkIns, from, countedTo),
                    Volumes(weekLogs)));
            }
        }

        return new PhaseProgress(weeks, Summarize(phase, schedule, weeks, phaseLogs, checkIns, lastCounted));
    }

    private static PhaseSummary Summarize(Phase phase, PlannedSchedule schedule, IReadOnlyList<WeekProgress> weeks, IReadOnlyList<SessionLog> logs,
        IReadOnlyList<CheckIn> checkIns, DateOnly lastCounted)
    {
        var sessions = new SessionCount(weeks.Sum(w => w.Sessions.Planned), weeks.Sum(w => w.Sessions.Completed));
        if (weeks.Count == 0)
            return new PhaseSummary(0, 0, sessions, [], []);
        // @BR-f08-dashboard-tien-do-026: trung bình phase trên mọi ngày có giá trị trong phase (không phải trung bình của các tuần)
        var averages = Metrics(schedule.ContentOn(lastCounted), checkIns, phase.StartDate, lastCounted);
        var perWeek = Volumes(logs.Where(l => l.Date <= lastCounted).ToList())
            .Select(v => v with { Kg = Math.Round(v.Kg / weeks.Count, 2, MidpointRounding.AwayFromZero) })
            .ToList();
        return new PhaseSummary(weeks.Count, lastCounted.DayNumber - phase.StartDate.DayNumber + 1, sessions, averages, perWeek);
    }

    /// <summary>@BR-f08-dashboard-tien-do-020 @BR-f08-dashboard-tien-do-025: mỗi chỉ số phase theo dõi (theo phiên bản), trung bình trên ngày có giá trị.</summary>
    private static IReadOnlyList<MetricProgress> Metrics(PlanContent content, IReadOnlyList<CheckIn> checkIns, DateOnly from, DateOnly to)
    {
        var inRange = checkIns.Where(c => c.Date >= from && c.Date <= to).ToList();
        return TrackedMetrics.Of(content.Metrics)
            .Select(metric =>
            {
                var values = inRange.Select(c => TrackedMetrics.ValueOf(c, metric)).OfType<decimal>().ToList();
                return new MetricProgress(metric, TargetOf(content.Targets, metric), ProgressMath.Average(values), values.Count);
            })
            .ToList();
    }

    /// <summary>@BR-f08-dashboard-tien-do-024: cân nặng nguyên văn; tuân thủ / vòng eo không có chỉ tiêu; không đánh giá đạt hay không đạt.</summary>
    private static MetricTarget TargetOf(ActivityTargets targets, TrackedMetric metric) => metric switch
    {
        TrackedMetric.Steps => new MetricTarget(targets.Steps, null),
        TrackedMetric.Sleep => new MetricTarget(targets.Sleep, null),
        TrackedMetric.Weight => new MetricTarget(null, targets.Weight),
        _ => MetricTarget.None,
    };

    /// <summary>@BR-f08-dashboard-tien-do-021: volume theo bài thư viện ở mọi buổi đã có nhật ký (mọi trạng thái).</summary>
    private static IReadOnlyList<ExerciseVolume> Volumes(IReadOnlyList<SessionLog> logs) =>
        logs.SelectMany(l => l.Sets)
            .GroupBy(s => s.ExerciseId)
            .Select(g => new ExerciseVolume(g.Key, g.First().ExerciseName, ProgressMath.Volume(g)))
            .OrderBy(v => v.Name, StringComparer.Ordinal)
            .ToList();

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
```

- [x] **Step 5: Chạy Domain test — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~ProgressMathTests|FullyQualifiedName~PhaseProgressCalculatorTests"`
Expected: PASS (17 test).

- [x] **Step 6: Application — DTO, views, handler, DI; Api — endpoint**

Thêm vào cuối `backend/src/Coaching.Application/Tracking/TrackingDtos.cs` (thêm `using Coaching.Application.Plans;` ở đầu file):

```csharp

// ── Tiến độ phase (GET /api/admin/students/{id}/phases/{phaseId}/progress) — @ADR-f08-dashboard-tien-do-005 ─────────────────────

/// <summary>Previous / Comparison: phase liền trước và thay đổi (Task 6; Task 5 trả null / rỗng).</summary>
public sealed record PhaseProgressDto(
    ProgressPhaseDto Phase,
    IReadOnlyList<ProgressWeekDto> Weeks,
    PhaseSummaryDto Summary,
    PhaseSummaryDto? Previous,
    IReadOnlyList<ComparisonRowDto> Comparison);

public sealed record ProgressPhaseDto(Guid Id, string Name, string Status, DateOnly StartDate, DateOnly EndDate, DateOnly? EndedOn, int Weeks);

public sealed record SessionCountDto(int Planned, int Completed);

/// <summary>
/// Code: weight | steps | sleep | trainingAdherence | dietAdherence | waist. Target: chỉ tiêu bước / ngủ; TargetText: chỉ tiêu cân nặng nguyên văn;
/// cả hai null = "—". Average null = không có ngày nào có giá trị. Không có trường đánh giá đạt / không đạt (@BR-f08-dashboard-tien-do-024).
/// </summary>
public sealed record ProgressMetricDto(string Code, TargetDto? Target, string? TargetText, decimal? Average, int Days);

public sealed record ExerciseVolumeDto(Guid ExerciseId, string Name, decimal Kg);

public sealed record ProgressWeekDto(
    int Number,
    DateOnly From,
    DateOnly To,
    bool Partial,
    int DaysPassed,
    SessionCountDto Sessions,
    IReadOnlyList<ProgressMetricDto> Metrics,
    IReadOnlyList<ExerciseVolumeDto> Volume);

/// <summary>Weeks = số tuần của phase; StartedWeeks = số tuần đã bắt đầu; Averages trên mọi ngày có giá trị; VolumePerWeek = tổng / số tuần đã bắt đầu.</summary>
public sealed record PhaseSummaryDto(
    Guid Id,
    string Name,
    int Weeks,
    int StartedWeeks,
    int DaysPassed,
    SessionCountDto Sessions,
    IReadOnlyList<ProgressMetricDto> Averages,
    IReadOnlyList<ExerciseVolumeDto> VolumePerWeek);

/// <summary>
/// Một dòng thay đổi giữa phase liền trước và phase đang xem: Code = mã chỉ số hoặc "volume" (kèm ExerciseId, Name); Change = chênh lệch tuyệt đối
/// (Unit kg | steps | hours | cm | null) hoặc % (Unit "%"); null = không có thay đổi. Không có nhãn đánh giá (@BR-f08-dashboard-tien-do-027).
/// </summary>
public sealed record ComparisonRowDto(string Code, Guid? ExerciseId, string? Name, decimal? Previous, decimal? Current, decimal? Change, string? Unit);
```

`backend/src/Coaching.Application/Tracking/PhaseProgressViews.cs`:

```csharp
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-005: kết quả PhaseProgressCalculator → DTO (mã chỉ số, chỉ tiêu cấu trúc / chữ, không đánh giá).</summary>
public static class PhaseProgressViews
{
    public static PhaseProgressDto ToDto(Phase phase, PhaseProgress progress)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(progress);
        return new PhaseProgressDto(PhaseOf(phase), progress.Weeks.Select(Week).ToList(), Summary(phase, progress.Summary), null, []);
    }

    internal static ProgressPhaseDto PhaseOf(Phase p) => new(p.Id, p.Name, p.Status.ToString(), p.StartDate, p.EndDate, p.EndedOn, p.Weeks);

    internal static PhaseSummaryDto Summary(Phase p, PhaseSummary s) =>
        new(p.Id, p.Name, p.Weeks, s.StartedWeeks, s.DaysPassed, Sessions(s.Sessions), s.Averages.Select(Metric).ToList(),
            s.VolumePerWeek.Select(Volume).ToList());

    private static ProgressWeekDto Week(WeekProgress w) =>
        new(w.Number, w.From, w.To, w.Partial, w.DaysPassed, Sessions(w.Sessions), w.Metrics.Select(Metric).ToList(), w.Volume.Select(Volume).ToList());

    private static SessionCountDto Sessions(SessionCount c) => new(c.Planned, c.Completed);

    private static ProgressMetricDto Metric(MetricProgress m) =>
        new(TrackedMetrics.Code(m.Metric), TargetDto.Of(m.Target.Range), m.Target.Text, m.Average, m.Days);

    private static ExerciseVolumeDto Volume(ExerciseVolume v) => new(v.ExerciseId, v.Name, v.Kg);
}
```

`backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking.Queries;

/// <summary>
/// @ADR-f08-dashboard-tien-do-005: chỉ tiêu và thực tế của một phase tính khi đọc. NFR-f08-dashboard-tien-do-002: học viên / phase của coach khác (hoặc
/// phase không thuộc học viên đó) coi như không tồn tại → 404.
/// </summary>
public sealed class GetPhaseProgressHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
    ITrackingRepository tracking, IClock clock)
{
    public async Task<Result<PhaseProgressDto>> HandleAsync(Guid studentId, Guid phaseId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is null)
            return StudentErrors.NotFound;
        if (await phases.GetAsync(phaseId, coach.Id, ct) is not { } phase || phase.StudentId != studentId)
            return PhaseErrors.NotFound;

        // NFR-f08-dashboard-tien-do-003: "hôm nay" theo giờ Việt Nam
        var today = clock.Today;
        return PhaseProgressViews.ToDto(phase, await ProgressOfAsync(phase, today, ct));
    }

    private async Task<PhaseProgress> ProgressOfAsync(Phase phase, DateOnly today, CancellationToken ct)
    {
        var lastDay = PlannedSchedule.LastDayOf(phase.Status, phase.StartDate, phase.Weeks, phase.EndedOn, today);
        var logs = await tracking.ListLogsAsync([phase.Id], ct);
        var moves = await tracking.ListMovesAsync([phase.Id], ct);
        var checkIns = await tracking.ListCheckInsAsync(phase.StudentId, phase.StartDate, lastDay, ct);
        return PhaseProgressCalculator.Calculate(phase, moves, logs, checkIns, today);
    }
}
```

Trong `backend/src/Coaching.Application/DependencyInjection.cs`, ngay dưới dòng `services.AddScoped<GetDashboardHandler>(); // @ADR-f08-dashboard-tien-do-004` thêm:

```csharp
        services.AddScoped<GetPhaseProgressHandler>(); // @ADR-f08-dashboard-tien-do-005
```

Trong `backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs`: thêm `using Coaching.Application.Tracking;` và `using Coaching.Application.Tracking.Queries;`, rồi thêm action (ngay trên action import):

```csharp
    // @ADR-f08-dashboard-tien-do-005 NFR-f08-dashboard-tien-do-002: tiến độ một phase của học viên (AdminOnly; học viên / phase của coach khác → 404)
    [HttpGet("{id:guid}/phases/{phaseId:guid}/progress")]
    [ProducesResponseType<PhaseProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> PhaseProgress(Guid id, Guid phaseId, [FromServices] GetPhaseProgressHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, phaseId, cancellationToken)).ToActionResult(this);
```

Run: `dotnet build backend/src/Coaching.Api/Coaching.Api.csproj`
Expected: Build succeeded, 0 warning.

- [x] **Step 7: Integration test — tiến độ tính khi đọc, phân quyền**

Thêm vào `backend/tests/Coaching.Api.IntegrationTests/Tracking/DashboardRequests.cs` (thêm `using Coaching.Infrastructure.Persistence;` nếu chưa có):

```csharp
    public static string ProgressUrl(Guid studentId, Guid phaseId) => $"/api/admin/students/{studentId}/phases/{phaseId}/progress";

    public static async Task<PhaseProgressDto> GetProgressAsync(HttpClient client, Guid studentId, Guid phaseId)
    {
        var response = await client.GetAsync(ProgressUrl(studentId, phaseId));
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseProgressDto>())!;
    }

    /// <summary>Ghi thẳng dữ liệu theo dõi (nhật ký, check-in, review, dời buổi) — F12/F09/F11 chưa có API ghi.</summary>
    public static async Task SeedAsync(ApiFactory factory, Action<AppDbContext> add)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        add(db);
        await db.SaveChangesAsync();
    }
```

`backend/tests/Coaching.Api.IntegrationTests/Tracking/PhaseProgressApiTests.cs`:

```csharp
using System.Net;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Api.IntegrationTests.Tracking;

[Collection(ApiCollection.Name)]
public sealed class PhaseProgressApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    /// <summary>Phase Đang chạy 7 buổi/tuần (mỗi ngày một buổi, chưa có bài), chỉ theo dõi cân nặng, bắt đầu <paramref name="start"/>.</summary>
    private async Task<PhaseDetailDto> RunningAsync(HttpClient coach, Guid studentId, string name, DateOnly start)
    {
        var draft = await PhaseRequests.CreateAsync(coach, studentId, PhaseRequests.Command(name, new DateOnly(2030, 1, 7), 4, 7));
        await PhaseRequests.SaveOkAsync(coach, draft, c => c with
        {
            Sessions = Enumerable.Range(0, 7).Select(d => new SessionDraft(null, $"Buổi {d}", null, null, null, null, d, [])).ToList(),
            CheckInMetrics = ["Weight"],
        });
        await DashboardRequests.SetPhaseAsync(factory, draft.Id, PhaseStatus.Running, start);
        return draft;
    }

    // @ADR-f08-dashboard-tien-do-005: tiến độ tính khi đọc từ nhật ký + check-in trong DB — tuần đã bắt đầu, buổi dự kiến tới hôm qua, trung bình, volume
    [Fact]
    public async Task ADR005_Progress_is_computed_on_read_from_tracking_rows()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var exercise = await ExerciseRequests.CreateAsync(coach, ExerciseRequests.UniqueName("Lat pulldown"));
        var start = Today.AddDays(-8); // hôm nay = ngày 2 của tuần 2
        var phase = await RunningAsync(coach, student.Id, "Phase 2", start);
        var at = DateTimeOffset.UtcNow;
        await DashboardRequests.SeedAsync(factory, db =>
        {
            db.SessionLogs.Add(SessionLog.Record(student.Id, phase.Id, start, "Buổi 0", SessionLogStatus.Completed,
                [new SetEntry(exercise.Id, exercise.Name, 20m, 10)], at));
            db.SessionLogs.Add(SessionLog.Record(student.Id, phase.Id, start.AddDays(1), "Buổi 1", SessionLogStatus.Draft, [], at));
            db.CheckIns.Add(CheckIn.Record(student.Id, start, new CheckInValues(72.5m, null, null, null, null, null), at));
            db.CheckIns.Add(CheckIn.Record(student.Id, start.AddDays(1), new CheckInValues(72.7m, null, null, null, null, null), at));
        });

        var progress = await DashboardRequests.GetProgressAsync(coach, student.Id, phase.Id);

        Assert.Equal(("Phase 2", "Running"), (progress.Phase.Name, progress.Phase.Status));
        Assert.Equal(new[] { 1, 2 }, progress.Weeks.Select(w => w.Number));
        var first = progress.Weeks[0];
        Assert.Equal((7, 1, false, 7), (first.Sessions.Planned, first.Sessions.Completed, first.Partial, first.DaysPassed));
        var weight = Assert.Single(first.Metrics);
        Assert.Equal(("weight", (decimal?)72.6m, 2), (weight.Code, weight.Average, weight.Days));
        Assert.Equal(200m, Assert.Single(first.Volume).Kg);
        Assert.Equal((1, true, 2), (progress.Weeks[1].Sessions.Planned, progress.Weeks[1].Partial, progress.Weeks[1].DaysPassed));
        Assert.Equal((8, 1), (progress.Summary.Sessions.Planned, progress.Summary.Sessions.Completed));
        Assert.Null(progress.Previous);
        Assert.Empty(progress.Comparison);
    }

    // NFR-f08-dashboard-tien-do-002: học viên gọi tiến độ trong khu vực coach → 403
    [Fact]
    public async Task NFR002_Student_cannot_read_progress()
    {
        var admin = await factory.AdminClientAsync();
        var target = await StudentRequests.CreateAsync(admin, "Hoàng Minh Đức");
        var phase = await PhaseRequests.CreateAsync(admin, target.Id);
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync(DashboardRequests.ProgressUrl(target.Id, phase.Id))).StatusCode);
    }

    // NFR-f08-dashboard-tien-do-002: học viên của coach khác → 404 student.not_found; phase không thuộc học viên đó → 404 phase.not_found
    [Fact]
    public async Task NFR002_Other_coach_or_mismatched_phase_is_not_found()
    {
        var (_, first) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var (_, second) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var own = await StudentRequests.CreateAsync(first, "Hoàng Minh Đức");
        var other = await StudentRequests.CreateAsync(first, "Nguyễn Thu Trang");
        var phase = await PhaseRequests.CreateAsync(first, own.Id);

        await PhaseRequests.AssertProblemAsync(await second.GetAsync(DashboardRequests.ProgressUrl(own.Id, phase.Id)), HttpStatusCode.NotFound,
            "student.not_found");
        await PhaseRequests.AssertProblemAsync(await first.GetAsync(DashboardRequests.ProgressUrl(other.Id, phase.Id)), HttpStatusCode.NotFound,
            "phase.not_found");
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseProgressApiTests"`
Expected: PASS (3 test).

- [x] **Step 8: Acceptance — `ProgressApi`, `ProgressText`**

`backend/tests/Coaching.Acceptance/Support/ProgressApi.cs`:

```csharp
using System.Globalization;
using System.Net;
using System.Text.Json;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>F08: GET tiến độ phase bằng phiên coach + dựng phase / dữ liệu cho bước tiến độ. Nhớ bản trả về gần nhất (DTO và JSON thô).</summary>
public sealed class ProgressApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, DashboardApi dashboard)
{
    /// <summary>T2 Push, T4 Pull, T5 Legs, T6 Upper, T7 Lower — thứ Ba trống (dời buổi thứ Hai sang được), có buổi thứ Sáu.</summary>
    public static readonly IReadOnlyList<(string Session, int Weekday)> MonWedToSat =
        [("Push", 0), ("Pull", 2), ("Legs", 3), ("Upper", 4), ("Lower", 5)];

    /// <summary>T3 → T7 — có buổi thứ Ba.</summary>
    public static readonly IReadOnlyList<(string Session, int Weekday)> TueToSat =
        [("Push", 1), ("Pull", 2), ("Legs", 3), ("Upper", 4), ("Lower", 5)];

    public PhaseProgressDto? Last { get; private set; }

    public string? LastJson { get; private set; }

    /// <summary>"hôm nay là ngày thứ N của tuần W" → số ngày từ ngày bắt đầu phase tới hôm nay (phase dựng sau đó bắt đầu từ hôm nay − giá trị này).</summary>
    public int? DayInPhase { get; set; }

    public DateOnly Today => dashboard.Today;

    public static string Url(Guid studentId, Guid phaseId) => $"/api/admin/students/{studentId}/phases/{phaseId}/progress";

    /// <summary>Tua đồng hồ tới 00:00 giờ VN của <paramref name="date"/> nếu hôm nay còn sớm hơn.</summary>
    public async Task EnsureTodayAsync(DateOnly date)
    {
        if (Today < date)
            await students.MoveClockToAsync(TrackingSeeder.Vn(date, 0));
    }

    public async Task<PhaseProgressDto> ViewAsync(string phase, string student)
    {
        var response = await ctx.GetAsync(Url(students.Ids[student], phases.IdOf(phase)), students.AdminToken);
        LastJson = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, LastJson);
        Last = JsonSerializer.Deserialize<PhaseProgressDto>(LastJson, JsonSerializerOptions.Web)!;
        return Last;
    }

    public ProgressWeekDto Week(int number) => Last!.Weeks.Single(w => w.Number == number);

    /// <summary>Phase Đang chạy <paramref name="phase"/> của học viên (dựng nếu chưa có): MonWedToSat, chỉ số mặc định, bắt đầu hôm nay − DayInPhase (mặc định 7).</summary>
    public async Task<Guid> EnsurePhaseAsync(string student, string phase = "Phase 2")
    {
        if (dashboard.RunningPhases.TryGetValue(student, out var running) && phases.Ids.GetValueOrDefault(phase) == running)
            return running;
        await dashboard.StudentAsync(student);
        return await dashboard.RunningAsync(student, phase, Today.AddDays(-(DayInPhase ?? 7)), 4, MonWedToSat, CheckInMetrics.Default);
    }

    public async Task<DateOnly> StartOfAsync(string phase) => (await phases.GetAsync(phase)).StartDate;

    /// <summary>Ngày có buổi theo lịch tuần trong [from, to].</summary>
    public static IReadOnlyList<DateOnly> PlannedDays(IReadOnlyList<(string Session, int Weekday)> sessions, DateOnly from, DateOnly to)
    {
        var days = new List<DateOnly>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (sessions.Any(s => s.Weekday == PhaseSession.WeekdayOf(day)))
                days.Add(day);
        }
        return days;
    }

    /// <summary>"10.000" → 10000; "72,5" → 72.5.</summary>
    public static decimal Number(string text) =>
        decimal.Parse(text.Trim().Replace(".", "", StringComparison.Ordinal).Replace(",", ".", StringComparison.Ordinal), CultureInfo.InvariantCulture);
}
```

`backend/tests/Coaching.Acceptance/Support/ProgressText.cs`:

```csharp
using System.Globalization;
using Coaching.Application.Tracking;

namespace Coaching.Acceptance.Support;

/// <summary>Ghép câu số liệu tiến độ như frontend (progress-format.ts): số kiểu Việt ("9.620", "72,7"), "—" khi không có.</summary>
public static class ProgressText
{
    private static readonly NumberFormatInfo Vi = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = ",", NegativeSign = "-" };

    /// <summary>Tên chỉ số trong living doc → mã API.</summary>
    public static readonly IReadOnlyDictionary<string, string> Codes = new Dictionary<string, string>
    {
        ["cân nặng"] = "weight",
        ["bước"] = "steps",
        ["ngủ"] = "sleep",
        ["Cân nặng TB"] = "weight",
        ["Bước TB"] = "steps",
        ["Ngủ TB"] = "sleep",
        ["Tuân thủ tập"] = "trainingAdherence",
        ["Tuân thủ ăn"] = "dietAdherence",
    };

    public static string Number(decimal value, string format = "#,##0.#") => value.ToString(format, Vi);

    public static string Value(string code, decimal? value) => value is not { } v
        ? "—"
        : code switch
        {
            "weight" => $"{Number(v)} kg",
            "steps" => Number(v, "#,##0"),
            "sleep" => $"{Number(v)} giờ",
            "waist" => $"{Number(v)} cm",
            _ => Number(v),
        };

    public static string Days(ProgressMetricDto metric, ProgressWeekDto week) => $"{metric.Days}/{week.DaysPassed} ngày";

    /// <summary>Chỉ tiêu: chữ cân nặng nguyên văn; bước "10.000–12.000"; không có → "—".</summary>
    public static string Target(ProgressMetricDto metric)
    {
        if (metric.TargetText is { } text)
            return text;
        if (metric.Target is not { } t)
            return "—";
        var whole = metric.Code == "steps" ? "#,##0" : "#,##0.#";
        return t.Kind switch
        {
            "Range" => $"{Number(t.From, whole)}–{Number(t.To!.Value, whole)}",
            "AtLeast" => $"Từ {Number(t.From, whole)}",
            _ => Number(t.From, whole),
        };
    }

    public static string Kg(decimal kg) => $"{Number(kg)} kg";

    /// <summary>"+830", "−0,8 kg", "+10,7%" (dấu trừ U+2212); không có → "—".</summary>
    public static string Change(decimal? change, string? unit)
    {
        if (change is not { } c)
            return "—";
        var sign = c < 0 ? "−" : "+";
        var number = Number(Math.Abs(c), unit == "steps" ? "#,##0" : "#,##0.#");
        var suffix = unit switch
        {
            "kg" => " kg",
            "hours" => " giờ",
            "cm" => " cm",
            "%" => "%",
            _ => "",
        };
        return $"{sign}{number}{suffix}";
    }

    public static string Ratio(SessionCountDto sessions) => $"{sessions.Completed}/{sessions.Planned}";
}
```

- [x] **Step 9: Acceptance — `PhaseProgressSteps`**

**Step binding (Reqnroll)** — file mới `PhaseProgressSteps.cs`, `Q = @"""([^""]*)"""`:

| Keyword | Regex | Method |
|---|---|---|
| Given | `"^học viên " + Q + @" có tuần 1 của phase " + Q + @" đã xong với (\d+) buổi Hoàn thành, (\d+) buổi Lưu dở và (\d+) buổi Bỏ buổi$"` | `FirstWeekLogs` |
| Given | `"^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) buổi mỗi tuần, đã hoàn thành (\d+) buổi trong (\d+) tuần đầu$"` | `RunningWithCompleted` |
| Given | `"^phase đó có buổi dự kiến hôm nay$"` | `PlannedToday` |
| Given | `"^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) buổi mỗi tuần, có buổi thứ Sáu$"` | `RunningWithFriday` |
| Given | `"^Bản 2 của phase đó hiệu lực từ thứ Tư " + Q + " bỏ buổi thứ Sáu$"` | `VersionDropsFriday` |
| Given | `"^học viên " + Q + " có phase " + Q + @" (\d+) buổi mỗi tuần$"` | `RunningPerWeek` |
| Given | `@"^buổi thứ Hai của tuần (\d+) được dời sang thứ Ba$"` | `MondayMovedToTuesday` |
| Given | `"^học viên " + Q + " có phase " + Q + @" đã kết thúc, (\d+) tuần, (\d+) buổi mỗi tuần, đã hoàn thành (\d+) buổi$"` | `EndedWithCompleted` |
| Given | `"^học viên " + Q + " có tuần 1 đã xong, nhập cân nặng (.+) kg ở " + @"(\d+) ngày, (\d+) ngày không nhập$"` | `FirstWeekWeights` |
| Given | `@"^hôm nay là ngày thứ (\d+) của tuần (\d+)$"` | `TodayIsDayOfWeek` |
| Given | `"^học viên " + Q + @" đã nhập cân nặng (\d+) ngày trong tuần (\d+)$"` | `WeightDaysInWeek` |
| Given | `"^học viên " + Q + @" có tuần 1 đã xong, nhập bước ([\d.]+) ở (\d+) ngày và (\d+) ở (\d+) ngày$"` | `FirstWeekSteps` |
| Given | `"^học viên " + Q + " có tuần 1 đã xong, không nhập ngủ ngày nào$"` | `FirstWeekNoSleep` |
| Given | `"^học viên " + Q + " ghi bài " + Q + @" trong tuần 1 gồm (\d+) set (\d+) kg × (\d+) reps, (\d+) set (\d+) kg × (\d+) reps và (\d+) set (\d+) kg chưa có reps$"` | `LoggedSets` |
| Given | `"^học viên " + Q + " có buổi Lưu dở trong tuần 1 ghi bài " + Q + @" (\d+) set (\d+) kg × (\d+) reps$"` | `DraftLogSets` |
| Given | `"^học viên " + Q + " có phase " + Q + @" (\d+) tuần, đang ở ngày thứ (\d+) của tuần (\d+), đã nhập cân nặng (\d+) ngày trong tuần (\d+)$"` | `MidPhaseWeights` |
| Given | `"^học viên " + Q + " có phase " + Q + @" (\d+) buổi mỗi tuần, tuần 1 đã xong$"` | `FirstWeekDone` |
| Given | `"^học viên " + Q + " có phase " + Q + @" (\d+) tuần đã kết thúc$"` | `EndedWeeks` |
| Given | `"^phase " + Q + " của học viên " + Q + @" có chỉ tiêu bước ([\d.]+)–([\d.]+)$"` | `StepsTarget` |
| Given | `@"^Bản 2 đổi chỉ tiêu bước thành ([\d.]+)–([\d.]+) từ ngày đầu tuần 2$"` | `VersionStepsTarget` |
| Given | `"^phase " + Q + " có chỉ tiêu cân nặng " + Q + @" và chỉ tiêu bước ([\d.]+)–([\d.]+)$"` | `WeightAndStepsTargets` |
| Given | `@"^tuần (\d+) học viên " + Q + @" có cân nặng trung bình ([\d,]+) kg, bước trung bình ([\d.]+), tuân thủ ăn trung bình ([\d,]+)$"` | `WeekAverages` |
| Given | `"^phase " + Q + " của học viên " + Q + " theo dõi cân nặng, bước, ngủ, tuân thủ, không theo dõi vòng eo$"` | `DefaultMetrics` |
| Given | `"^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chưa kết thúc, cân nặng ngày " + Q + @" là (\d+) kg$"` | `OverdueWithWeight` |
| Given | `@"^học viên đó check-in cân nặng (\d+) kg ngày " + Q + "$"` | `ThatChecksInWeight` |
| When | `"^coach xem tiến độ phase " + Q + " của học viên " + Q + "$"` | `ViewProgress` |
| When | `"^học viên đó đăng nhập web học viên và yêu cầu xem tiến độ phase " + Q + " trong khu vực coach$"` | `StudentRequestsProgress` |
| Then | `@"^tuần (\d+) có (\d+) buổi hoàn thành$"` | `WeekCompleted` |
| Then | `"^buổi hoàn thành của phase là " + Q + "$"` | `PhaseCompleted` |
| Then | `@"^tuần (\d+) có (\d+) buổi dự kiến$"` | `WeekPlanned` |
| Then | `@"^(cân nặng\|bước\|ngủ) trung bình tuần (\d+) là " + Q + " trên " + Q + "$"` | `WeekAverageOn` |
| Then | `@"^(cân nặng\|bước\|ngủ) trung bình tuần (\d+) tính trên " + Q + "$"` | `WeekAverageDays` |
| Then | `@"^(cân nặng\|bước\|ngủ) trung bình tuần (\d+) là " + Q + "$"` | `WeekAverage` |
| Then | `"^volume bài " + Q + @" tuần (\d+) là " + Q + "$"` | `WeekVolume` |
| Then | `@"^chỉ tiêu và thực tế có tuần (\d+(?:, \d+)*), chưa có tuần (\d+) trở đi$"` | `WeeksUpTo` |
| Then | `@"^cân nặng tuần (\d+) tính trên " + Q + "$"` | `WeightDays` |
| Then | `@"^chỉ tiêu buổi tập của tuần (\d+) là (\d+) buổi$"` | `SessionTarget` |
| Then | `@"^chỉ tiêu và thực tế có tuần (\d+(?:, \d+)*)$"` | `HasWeeks` |
| Then | `"^chỉ tiêu và thực tế có cân nặng, bước, ngủ, tuân thủ$"` | `HasDefaultMetrics` |
| Then | `"^chỉ tiêu và thực tế không có vòng eo$"` | `NoWaist` |
| Then | `@"^chỉ tiêu và thực tế không có tuần (\d+)$"` | `NoWeek` |
| Then | `@"^chỉ tiêu bước tuần (\d+) là " + Q + @" và tuần (\d+) là " + Q + "$"` | `StepsTargets` |
| Then | `@"^chỉ tiêu và thực tế tuần (\d+) là:$"` | `WeekTable` |
| Then | `"^cân nặng và tuân thủ ăn không có đánh giá đạt hay không đạt$"` | `NoEvaluation` |
| Then | `@"^cân nặng tuần (\d+) có " + Q + "$"` | `WeightValue` |
| Then | `"^cân nặng trung bình của phase " + Q + " có tính ngày " + Q + "$"` | `PhaseAverageIncludes` |

`backend/tests/Coaching.Acceptance/Steps/PhaseProgressSteps.cs`:

```csharp
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F08 Task 5 — tiến độ phase: buổi, trung bình check-in, volume, chỉ tiêu theo phiên bản, ngày quá hạn.</summary>
[Binding]
public sealed class PhaseProgressSteps(AcceptanceContext ctx, ProgressApi progress, DashboardApi dashboard, StudentApi students, PhaseApi phases,
    PlanExerciseApi planExercises, PhaseLifecycleApi lifecycle, TrackingSeeder tracking)
{
    private const string Q = @"""([^""]*)""";

    private DateOnly Today => progress.Today;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static CheckInValues Weight(decimal kg) => new(kg, null, null, null, null, null);

    private Guid StudentId(string name) => students.Ids[name];

    private static IReadOnlyList<(string Session, int Weekday)> First(int count) => ProgressApi.MonWedToSat.Take(count).ToList();

    private async Task LogAsync(string student, Guid phaseId, DateOnly day, SessionLogStatus status, IReadOnlyList<SetEntry>? sets = null) =>
        await tracking.LogAsync(StudentId(student), phaseId, day, "Buổi tập", status, sets);

    private static TargetsCommand StepsRange(string from, string to, string? weight = null) =>
        new(new TargetCommand("Range", ProgressApi.Number(from), ProgressApi.Number(to)), null, null, null, weight);

    private ProgressMetricDto MetricOf(int week, string name) =>
        progress.Week(week).Metrics.Single(m => m.Code == ProgressText.Codes[name]);

    // ---------- Given: buổi ----------

    // @BR-f08-dashboard-tien-do-018
    [Given("^học viên " + Q + @" có tuần 1 của phase " + Q + @" đã xong với (\d+) buổi Hoàn thành, (\d+) buổi Lưu dở và (\d+) buổi Bỏ buổi$")]
    public async Task FirstWeekLogs(string student, string phase, int completed, int draft, int skipped)
    {
        var phaseId = await progress.EnsurePhaseAsync(student, phase);
        var start = await progress.StartOfAsync(phase);
        var days = ProgressApi.PlannedDays(ProgressApi.MonWedToSat, start, start.AddDays(6));
        Assert.Equal(completed + draft + skipped, days.Count);
        for (var i = 0; i < days.Count; i++)
            await LogAsync(student, phaseId, days[i], i < completed ? SessionLogStatus.Completed : i < completed + draft ? SessionLogStatus.Draft : SessionLogStatus.Skipped);
    }

    // @BR-f08-dashboard-tien-do-019: lịch T3 → T7 (có buổi hôm nay khi hôm nay là thứ Ba)
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) buổi mỗi tuần, đã hoàn thành (\d+) buổi trong (\d+) tuần đầu$")]
    public async Task RunningWithCompleted(string student, string phase, string start, int perWeek, int completed, int weeks)
    {
        await dashboard.StudentAsync(student);
        var sessions = ProgressApi.TueToSat.Take(perWeek).ToList();
        var phaseId = await dashboard.RunningAsync(student, phase, Date(start), 4, sessions, CheckInMetrics.Default);
        foreach (var day in ProgressApi.PlannedDays(sessions, Date(start), Date(start).AddDays(7 * weeks - 1)).Take(completed))
            await LogAsync(student, phaseId, day, SessionLogStatus.Completed);
    }

    // @BR-f08-dashboard-tien-do-019: tiền đề — hôm nay có buổi dự kiến (chưa vào số buổi dự kiến)
    [Given("^phase đó có buổi dự kiến hôm nay$")]
    public async Task PlannedToday()
    {
        var phase = await phases.GetAsync(phases.Phase);
        Assert.Contains(phase.Sessions, s => s.Weekday == PhaseSession.WeekdayOf(Today));
    }

    // @BR-f08-dashboard-tien-do-019: lịch có buổi thứ Sáu; hôm nay ≥ ngày đầu tuần 3 để tuần 2 đã qua
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) buổi mỗi tuần, có buổi thứ Sáu$")]
    public async Task RunningWithFriday(string student, string phase, string start, int perWeek)
    {
        await progress.EnsureTodayAsync(Date(start).AddDays(14));
        await dashboard.StudentAsync(student);
        var sessions = First(perWeek);
        Assert.Contains(sessions, s => s.Weekday == 4);
        await dashboard.RunningAsync(student, phase, Date(start), 4, sessions, CheckInMetrics.Default);
    }

    // @BR-f08-dashboard-tien-do-019 @ADR-f08-dashboard-tien-do-003: Bản 2 (qua Phase.CreateVersion) bỏ buổi thứ Sáu từ thứ Tư
    [Given("^Bản 2 của phase đó hiệu lực từ thứ Tư " + Q + " bỏ buổi thứ Sáu$")]
    public async Task VersionDropsFriday(string date)
    {
        Assert.Equal(DayOfWeek.Wednesday, Date(date).DayOfWeek);
        await tracking.VersionAsync(phases.IdOf(phases.Phase), Date(date),
            c => c with { Sessions = c.Sessions.Where(s => s.Weekday != 4).ToList(), SessionsPerWeek = c.SessionsPerWeek - 1 });
    }

    // @BR-f08-dashboard-tien-do-019: phase bắt đầu thứ Hai 09/11/2026 (tuần 1 = 09–15/11), hôm nay ≥ 23/11
    [Given("^học viên " + Q + " có phase " + Q + @" (\d+) buổi mỗi tuần$")]
    public async Task RunningPerWeek(string student, string phase, int perWeek)
    {
        var start = new DateOnly(2026, 11, 9);
        await progress.EnsureTodayAsync(start.AddDays(14));
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, start, 4, First(perWeek), CheckInMetrics.Default);
    }

    // @BR-f08-dashboard-tien-do-019 @ADR-f08-dashboard-tien-do-002
    [Given(@"^buổi thứ Hai của tuần (\d+) được dời sang thứ Ba$")]
    public async Task MondayMovedToTuesday(int week)
    {
        var start = await progress.StartOfAsync(phases.Phase);
        var monday = start.AddDays(7 * (week - 1));
        while (monday.DayOfWeek != DayOfWeek.Monday)
            monday = monday.AddDays(1);
        await tracking.MoveAsync(phases.IdOf(phases.Phase), monday, monday.AddDays(1));
    }

    // @BR-f08-dashboard-tien-do-019: phase kết thúc hôm nay, đủ N tuần
    [Given("^học viên " + Q + " có phase " + Q + @" đã kết thúc, (\d+) tuần, (\d+) buổi mỗi tuần, đã hoàn thành (\d+) buổi$")]
    public async Task EndedWithCompleted(string student, string phase, int weeks, int perWeek, int completed)
    {
        await dashboard.StudentAsync(student);
        var start = Today.AddDays(-(7 * weeks - 1));
        var sessions = First(perWeek);
        var phaseId = await dashboard.EndedAsync(student, phase, start, weeks, Today, sessions, CheckInMetrics.Default);
        foreach (var day in ProgressApi.PlannedDays(sessions, start, Today).Take(completed))
            await LogAsync(student, phaseId, day, SessionLogStatus.Completed);
    }

    // ---------- Given: check-in, volume ----------

    // @BR-f08-dashboard-tien-do-020: "72,5 / 72,8 / …" ở N ngày đầu tuần 1
    [Given("^học viên " + Q + " có tuần 1 đã xong, nhập cân nặng (.+) kg ở " + @"(\d+) ngày, (\d+) ngày không nhập$")]
    public async Task FirstWeekWeights(string student, string values, int days, int empty)
    {
        await progress.EnsurePhaseAsync(student);
        var start = await progress.StartOfAsync("Phase 2");
        var weights = values.Split(" / ").Select(ProgressApi.Number).ToList();
        Assert.Equal((days, 7), (weights.Count, days + empty));
        for (var i = 0; i < weights.Count; i++)
            await tracking.CheckInAsync(StudentId(student), start.AddDays(i), Weight(weights[i]));
    }

    // @BR-f08-dashboard-tien-do-020
    [Given(@"^hôm nay là ngày thứ (\d+) của tuần (\d+)$")]
    public void TodayIsDayOfWeek(int day, int week) => progress.DayInPhase = 7 * (week - 1) + day - 1;

    // @BR-f08-dashboard-tien-do-020: N ngày đầu của tuần W (không quá hôm nay)
    [Given("^học viên " + Q + @" đã nhập cân nặng (\d+) ngày trong tuần (\d+)$")]
    public async Task WeightDaysInWeek(string student, int days, int week)
    {
        await progress.EnsurePhaseAsync(student);
        var weekStart = (await progress.StartOfAsync("Phase 2")).AddDays(7 * (week - 1));
        for (var i = 0; i < days; i++)
        {
            Assert.True(weekStart.AddDays(i) <= Today);
            await tracking.CheckInAsync(StudentId(student), weekStart.AddDays(i), Weight(72.5m + i * 0.1m));
        }
    }

    // @BR-f08-dashboard-tien-do-020: 0 là giá trị hợp lệ
    [Given("^học viên " + Q + @" có tuần 1 đã xong, nhập bước ([\d.]+) ở (\d+) ngày và (\d+) ở (\d+) ngày$")]
    public async Task FirstWeekSteps(string student, string steps, int days, int other, int otherDays)
    {
        await progress.EnsurePhaseAsync(student);
        var start = await progress.StartOfAsync("Phase 2");
        var values = Enumerable.Repeat((int)ProgressApi.Number(steps), days).Concat(Enumerable.Repeat(other, otherDays)).ToList();
        for (var i = 0; i < values.Count; i++)
            await tracking.CheckInAsync(StudentId(student), start.AddDays(i), new CheckInValues(null, values[i], null, null, null, null));
    }

    // @BR-f08-dashboard-tien-do-020
    [Given("^học viên " + Q + " có tuần 1 đã xong, không nhập ngủ ngày nào$")]
    public async Task FirstWeekNoSleep(string student)
    {
        await progress.EnsurePhaseAsync(student);
        var start = await progress.StartOfAsync("Phase 2");
        await tracking.CheckInAsync(StudentId(student), start, Weight(72.5m));
    }

    // @BR-f08-dashboard-tien-do-021: một nhật ký Hoàn thành ngày đầu tuần 1
    [Given("^học viên " + Q + " ghi bài " + Q + @" trong tuần 1 gồm (\d+) set (\d+) kg × (\d+) reps, (\d+) set (\d+) kg × (\d+) reps và (\d+) set (\d+) kg chưa có reps$")]
    public async Task LoggedSets(string student, string exercise, int n1, int kg1, int reps1, int n2, int kg2, int reps2, int n3, int kg3)
    {
        var phaseId = await progress.EnsurePhaseAsync(student);
        var id = await planExercises.EnsureExerciseAsync(exercise);
        var sets = Enumerable.Repeat(new SetEntry(id, exercise, kg1, reps1), n1)
            .Concat(Enumerable.Repeat(new SetEntry(id, exercise, kg2, reps2), n2))
            .Concat(Enumerable.Repeat(new SetEntry(id, exercise, kg3, null), n3))
            .ToList();
        await LogAsync(student, phaseId, await progress.StartOfAsync("Phase 2"), SessionLogStatus.Completed, sets);
    }

    // @BR-f08-dashboard-tien-do-021: buổi Lưu dở vẫn góp vào volume
    [Given("^học viên " + Q + " có buổi Lưu dở trong tuần 1 ghi bài " + Q + @" (\d+) set (\d+) kg × (\d+) reps$")]
    public async Task DraftLogSets(string student, string exercise, int count, int kg, int reps)
    {
        var phaseId = await progress.EnsurePhaseAsync(student);
        var id = await planExercises.EnsureExerciseAsync(exercise);
        await LogAsync(student, phaseId, await progress.StartOfAsync("Phase 2"), SessionLogStatus.Draft,
            Enumerable.Repeat(new SetEntry(id, exercise, kg, reps), count).ToList());
    }

    // ---------- Given: chỉ tiêu và thực tế ----------

    // @BR-f08-dashboard-tien-do-023
    [Given("^học viên " + Q + " có phase " + Q + @" (\d+) tuần, đang ở ngày thứ (\d+) của tuần (\d+), đã nhập cân nặng (\d+) ngày trong tuần (\d+)$")]
    public async Task MidPhaseWeights(string student, string phase, int weeks, int day, int week, int days, int inWeek)
    {
        var start = Today.AddDays(-(7 * (week - 1) + day - 1));
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, start, weeks, ProgressApi.MonWedToSat, CheckInMetrics.Default);
        var weekStart = start.AddDays(7 * (inWeek - 1));
        for (var i = 0; i < days; i++)
            await tracking.CheckInAsync(StudentId(student), weekStart.AddDays(i), Weight(72.5m));
    }

    // @BR-f08-dashboard-tien-do-023: chỉ tiêu buổi tập = số buổi dự kiến của tuần
    [Given("^học viên " + Q + " có phase " + Q + @" (\d+) buổi mỗi tuần, tuần 1 đã xong$")]
    public async Task FirstWeekDone(string student, string phase, int perWeek)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Today.AddDays(-7), 4, First(perWeek), CheckInMetrics.Default);
    }

    // @BR-f08-dashboard-tien-do-023: phase N tuần kết thúc hôm qua
    [Given("^học viên " + Q + " có phase " + Q + @" (\d+) tuần đã kết thúc$")]
    public async Task EndedWeeks(string student, string phase, int weeks)
    {
        await dashboard.StudentAsync(student);
        await dashboard.EndedAsync(student, phase, Today.AddDays(-7 * weeks), weeks, Today.AddDays(-1), ProgressApi.MonWedToSat,
            CheckInMetrics.Default);
    }

    // @BR-f08-dashboard-tien-do-023: phase đang chạy từ 7 ngày trước (tuần 2 bắt đầu hôm nay) với chỉ tiêu bước
    [Given("^phase " + Q + " của học viên " + Q + @" có chỉ tiêu bước ([\d.]+)–([\d.]+)$")]
    public async Task StepsTarget(string phase, string student, string from, string to)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Today.AddDays(-7), 4, ProgressApi.MonWedToSat, CheckInMetrics.Default, StepsRange(from, to));
    }

    // @BR-f08-dashboard-tien-do-023: Bản 2 hiệu lực ngày đầu tuần 2
    [Given(@"^Bản 2 đổi chỉ tiêu bước thành ([\d.]+)–([\d.]+) từ ngày đầu tuần 2$")]
    public async Task VersionStepsTarget(string from, string to)
    {
        var start = await progress.StartOfAsync(phases.Phase);
        await tracking.VersionAsync(phases.IdOf(phases.Phase), start.AddDays(7), c => c with
        {
            Targets = c.Targets with { Steps = new ActivityTarget(TargetKind.Range, ProgressApi.Number(from), ProgressApi.Number(to)) },
        });
    }

    // @BR-f08-dashboard-tien-do-024: học viên mặc định "Hoàng Minh Đức" (bước When nêu tên)
    [Given("^phase " + Q + " có chỉ tiêu cân nặng " + Q + @" và chỉ tiêu bước ([\d.]+)–([\d.]+)$")]
    public async Task WeightAndStepsTargets(string phase, string weight, string from, string to)
    {
        var student = dashboard.ThatStudent;
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Today.AddDays(-7), 4, ProgressApi.MonWedToSat, CheckInMetrics.Default,
            StepsRange(from, to, weight));
    }

    // @BR-f08-dashboard-tien-do-024: 5 ngày đầu tuần cùng cân nặng và bước; tuân thủ ăn là số nguyên mỗi ngày, trung bình đúng giá trị nêu
    [Given(@"^tuần (\d+) học viên " + Q + @" có cân nặng trung bình ([\d,]+) kg, bước trung bình ([\d.]+), tuân thủ ăn trung bình ([\d,]+)$")]
    public async Task WeekAverages(int week, string student, string weight, string steps, string diet)
    {
        var weekStart = (await progress.StartOfAsync(phases.Phase)).AddDays(7 * (week - 1));
        const int days = 5;
        var total = (int)(ProgressApi.Number(diet) * days);
        for (var i = 0; i < days; i++)
        {
            var adherence = (byte)(total / days + (i < total % days ? 1 : 0));
            await tracking.CheckInAsync(StudentId(student), weekStart.AddDays(i),
                new CheckInValues(ProgressApi.Number(weight), (int)ProgressApi.Number(steps), null, null, adherence, null));
        }
    }

    // @BR-f08-dashboard-tien-do-025: chỉ số mặc định (không vòng eo), tuần 1 bắt đầu hôm nay
    [Given("^phase " + Q + " của học viên " + Q + " theo dõi cân nặng, bước, ngủ, tuân thủ, không theo dõi vòng eo$")]
    public async Task DefaultMetrics(string phase, string student)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Today, 4, ProgressApi.MonWedToSat, CheckInMetrics.Default);
    }

    // ---------- Given: ngày quá hạn ----------

    // @BR-f08-dashboard-tien-do-029
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chưa kết thúc, cân nặng ngày " + Q + @" là (\d+) kg$")]
    public async Task OverdueWithWeight(string student, string phase, string start, int weeks, string day, int kg)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Date(start), weeks, ProgressApi.MonWedToSat, CheckInMetrics.Default);
        await tracking.CheckInAsync(StudentId(student), Date(day), Weight(kg));
    }

    // @BR-f08-dashboard-tien-do-029
    [Given(@"^học viên đó check-in cân nặng (\d+) kg ngày " + Q + "$")]
    public Task ThatChecksInWeight(int kg, string day) =>
        tracking.CheckInAsync(StudentId(dashboard.ThatStudent), Date(day), Weight(kg));

    // ---------- When ----------

    [When("^coach xem tiến độ phase " + Q + " của học viên " + Q + "$")]
    public Task ViewProgress(string phase, string student) => progress.ViewAsync(phase, student);

    // NFR-f08-dashboard-tien-do-002
    [When("^học viên đó đăng nhập web học viên và yêu cầu xem tiến độ phase " + Q + " trong khu vực coach$")]
    public async Task StudentRequestsProgress(string phase)
    {
        await lifecycle.LoginStudentAsync();
        await ctx.GetAsync(ProgressApi.Url(StudentId(dashboard.ThatStudent), phases.IdOf(phase)), lifecycle.StudentToken);
    }

    // ---------- Then ----------

    // @BR-f08-dashboard-tien-do-018
    [Then(@"^tuần (\d+) có (\d+) buổi hoàn thành$")]
    public void WeekCompleted(int week, int count) => Assert.Equal(count, progress.Week(week).Sessions.Completed);

    // @BR-f08-dashboard-tien-do-019
    [Then("^buổi hoàn thành của phase là " + Q + "$")]
    public void PhaseCompleted(string ratio) => Assert.Equal(ratio, ProgressText.Ratio(progress.Last!.Summary.Sessions));

    // @BR-f08-dashboard-tien-do-019
    [Then(@"^tuần (\d+) có (\d+) buổi dự kiến$")]
    public void WeekPlanned(int week, int count) => Assert.Equal(count, progress.Week(week).Sessions.Planned);

    // @BR-f08-dashboard-tien-do-020
    [Then(@"^(cân nặng|bước|ngủ) trung bình tuần (\d+) là " + Q + " trên " + Q + "$")]
    public void WeekAverageOn(string metric, int week, string value, string days)
    {
        WeekAverage(metric, week, value);
        WeekAverageDays(metric, week, days);
    }

    // @BR-f08-dashboard-tien-do-020
    [Then(@"^(cân nặng|bước|ngủ) trung bình tuần (\d+) tính trên " + Q + "$")]
    public void WeekAverageDays(string metric, int week, string days) =>
        Assert.Equal(days, ProgressText.Days(MetricOf(week, metric), progress.Week(week)));

    // @BR-f08-dashboard-tien-do-020
    [Then(@"^(cân nặng|bước|ngủ) trung bình tuần (\d+) là " + Q + "$")]
    public void WeekAverage(string metric, int week, string value)
    {
        var m = MetricOf(week, metric);
        Assert.Equal(value, ProgressText.Value(m.Code, m.Average));
    }

    // @BR-f08-dashboard-tien-do-021
    [Then("^volume bài " + Q + @" tuần (\d+) là " + Q + "$")]
    public void WeekVolume(string exercise, int week, string kg) =>
        Assert.Equal(kg, ProgressText.Kg(progress.Week(week).Volume.Single(v => v.Name == exercise).Kg));

    // @BR-f08-dashboard-tien-do-023
    [Then(@"^chỉ tiêu và thực tế có tuần (\d+(?:, \d+)*), chưa có tuần (\d+) trở đi$")]
    public void WeeksUpTo(string list, int notFrom)
    {
        Assert.Equal(list.Split(", ").Select(int.Parse), progress.Last!.Weeks.Select(w => w.Number));
        Assert.DoesNotContain(progress.Last.Weeks, w => w.Number >= notFrom);
    }

    // @BR-f08-dashboard-tien-do-023
    [Then(@"^cân nặng tuần (\d+) tính trên " + Q + "$")]
    public void WeightDays(int week, string days) => WeekAverageDays("cân nặng", week, days);

    // @BR-f08-dashboard-tien-do-023
    [Then(@"^chỉ tiêu buổi tập của tuần (\d+) là (\d+) buổi$")]
    public void SessionTarget(int week, int count) => Assert.Equal(count, progress.Week(week).Sessions.Planned);

    // @BR-f08-dashboard-tien-do-023 @BR-f08-dashboard-tien-do-029: có (ít nhất) các tuần đã nêu
    [Then(@"^chỉ tiêu và thực tế có tuần (\d+(?:, \d+)*)$")]
    public void HasWeeks(string list)
    {
        foreach (var number in list.Split(", ").Select(int.Parse))
            Assert.Contains(number, progress.Last!.Weeks.Select(w => w.Number));
    }

    // @BR-f08-dashboard-tien-do-025
    [Then("^chỉ tiêu và thực tế có cân nặng, bước, ngủ, tuân thủ$")]
    public void HasDefaultMetrics() =>
        Assert.Equal(new[] { "weight", "steps", "sleep", "trainingAdherence", "dietAdherence" }, progress.Week(1).Metrics.Select(m => m.Code));

    // @BR-f08-dashboard-tien-do-025
    [Then("^chỉ tiêu và thực tế không có vòng eo$")]
    public void NoWaist() => Assert.All(progress.Last!.Weeks, w => Assert.DoesNotContain(w.Metrics, m => m.Code == "waist"));

    // @BR-f08-dashboard-tien-do-029
    [Then(@"^chỉ tiêu và thực tế không có tuần (\d+)$")]
    public void NoWeek(int week) => Assert.DoesNotContain(week, progress.Last!.Weeks.Select(w => w.Number));

    // @BR-f08-dashboard-tien-do-023
    [Then(@"^chỉ tiêu bước tuần (\d+) là " + Q + @" và tuần (\d+) là " + Q + "$")]
    public void StepsTargets(int first, string firstTarget, int second, string secondTarget)
    {
        Assert.Equal(firstTarget, ProgressText.Target(MetricOf(first, "bước")));
        Assert.Equal(secondTarget, ProgressText.Target(MetricOf(second, "bước")));
    }

    // @BR-f08-dashboard-tien-do-024
    [Then(@"^chỉ tiêu và thực tế tuần (\d+) là:$")]
    public void WeekTable(int week, DataTable table)
    {
        foreach (var row in table.Rows)
        {
            var metric = MetricOf(week, row["chi_so"]);
            Assert.Equal(row["chi_tieu"], ProgressText.Target(metric));
            Assert.Equal(row["thuc_te"], ProgressText.Value(metric.Code, metric.Average));
        }
    }

    // @BR-f08-dashboard-tien-do-024: JSON chỉ số không có trường đánh giá nào (chỉ code, target, targetText, average, days)
    [Then("^cân nặng và tuân thủ ăn không có đánh giá đạt hay không đạt$")]
    public void NoEvaluation()
    {
        string[] allowed = ["code", "target", "targetText", "average", "days"];
        using var json = JsonDocument.Parse(progress.LastJson!);
        foreach (var week in json.RootElement.GetProperty("weeks").EnumerateArray())
        foreach (var metric in week.GetProperty("metrics").EnumerateArray())
        {
            if (metric.GetProperty("code").GetString() is "weight" or "dietAdherence")
                Assert.All(metric.EnumerateObject(), p => Assert.Contains(p.Name, allowed));
        }
    }

    // @BR-f08-dashboard-tien-do-029
    [Then(@"^cân nặng tuần (\d+) có " + Q + "$")]
    public void WeightValue(int week, string value) => WeekAverage("cân nặng", week, value);

    // @BR-f08-dashboard-tien-do-029: trung bình phase gồm ngày đã nêu — đếm lại từ DB các ngày có cân nặng trong khoảng của phase
    [Then("^cân nặng trung bình của phase " + Q + " có tính ngày " + Q + "$")]
    public async Task PhaseAverageIncludes(string phase, string day)
    {
        Assert.Equal(phase, progress.Last!.Phase.Name);
        var last = progress.Last.Weeks[^1];
        var lastCounted = last.From.AddDays(last.DaysPassed - 1);
        var counted = (await tracking.WeightsAsync(StudentId(dashboard.ThatStudent)))
            .Where(w => w.WeightKg is not null && w.Date >= progress.Last.Phase.StartDate && w.Date <= lastCounted)
            .Select(w => w.Date)
            .ToList();
        Assert.Contains(Date(day), counted);
        Assert.Equal(counted.Count, progress.Last.Summary.Averages.Single(m => m.Code == "weight").Days);
    }
}
```

- [x] **Step 10: Bỏ tag 20 scenario của Task 5 rồi chạy acceptance**

Xoá dòng `    @ignore @chua-lam-f08` ngay trên:
- `tien-do-phase.feature`: mọi scenario của Rule `@BR-f08-dashboard-tien-do-018` (1), `-019` (4), `-020` (4), `-021` (2), `-023` (4), `-024` (1), `-025` (1); hai scenario cuối của Rule `-029` ("Phase quá hạn sang tuần 5 có tuần 5 trong tiến độ", "Phase đã kết thúc thì ngày sau đó không thuộc phase").
- `viec-can-xu-ly.feature`: scenario outline của Rule `@NFR-f08-dashboard-tien-do-002`.

Run:
```bash
grep -c "@chua-lam-f08" features/theo-doi/dashboard/viec-can-xu-ly.feature features/theo-doi/tien-do/tien-do-phase.feature
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
```
Expected: `viec-can-xu-ly.feature:0`, `tien-do-phase.feature:8`; acceptance PASS, không test nào Failed.

- [x] **Step 11: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking backend/src/Coaching.Application/Tracking backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs backend/tests/Coaching.Domain.Tests/Tracking backend/tests/Coaching.Api.IntegrationTests/Tracking backend/tests/Coaching.Acceptance/Support/ProgressApi.cs backend/tests/Coaching.Acceptance/Support/ProgressText.cs backend/tests/Coaching.Acceptance/Steps/PhaseProgressSteps.cs features/theo-doi
git commit -m "$(cat <<'EOF'
feat(tracking): F08 T5 tiến độ phase (ProgressMath, PhaseProgressCalculator, GET …/progress)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---
### Task 6: So sánh với phase liền trước + hoạt động gần đây (`GET …/students/{id}/activities`), một nguồn tính

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs` (thêm `MetricChange`, `VolumeChange`, `PhaseComparison`, `Compare`)
- Modify: `backend/src/Coaching.Application/Tracking/TrackingDtos.cs` (`ActivityDto`), `backend/src/Coaching.Application/Tracking/PhaseProgressViews.cs` (thay toàn bộ), `backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs` (thay toàn bộ)
- Create: `backend/src/Coaching.Application/Tracking/ActivityTimeline.cs`, `backend/src/Coaching.Application/Tracking/Queries/ListStudentActivities.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Tracking/{PhaseComparisonTests.cs, SingleSourceTests.cs}`, `backend/tests/Coaching.Application.Tests/Tracking/ActivityTimelineTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseCompareSteps.cs`
- Test (M): `backend/tests/Coaching.Api.IntegrationTests/Tracking/{DashboardRequests.cs, PhaseProgressApiTests.cs}`, `backend/tests/Coaching.Acceptance/Support/{ProgressApi.cs, ProgressText.cs}`
- Modify: `features/theo-doi/tien-do/tien-do-phase.feature` (bỏ 8 tag)

**Interfaces:**
- Consumes: Task 5 — `PhaseSummary`, `MetricProgress`, `ExerciseVolume`, `TrackedMetric(s)`, `ProgressMath.Difference/VolumeChangePercent`, `PhaseProgressCalculator.Calculate`, `PhaseProgressDto` + DTO con, `PhaseProgressViews.PhaseOf/Summary`, `ProgressApi`, `ProgressText`; Task 3 — `PlannedSchedule`, `CoachTaskRules`; Task 2 — `TrackingFixtures`; Task 1 — `ITrackingRepository`, `TrackingSeeder` (`ReviewAsync`, `ChangeReviewAsync`, `PhaseAuditAsync`, `CheckInAsync`, `LogAsync`); có sẵn — `IPhaseRepository.ListByStudentAsync/GetAsync`, `IPhaseHistoryReader.ListAsync` (`PhaseHistoryItemDto`), `PhaseAudit.Activated/Published/Label`, `Student.AccountEvents`, `PhaseTransition`.
- Produces:
  ```csharp
  // ── Domain/Tracking/PhaseProgressCalculator.cs (thêm) ───────────────────────────────────────────
  public sealed record MetricChange(TrackedMetric Metric, decimal? Previous, decimal? Current, decimal? Change);
  public sealed record VolumeChange(Guid ExerciseId, string Name, decimal? Previous, decimal? Current, decimal? ChangePercent);
  public sealed record PhaseComparison(IReadOnlyList<MetricChange> Metrics, IReadOnlyList<VolumeChange> Volume);
  public static PhaseComparison Compare(PhaseSummary previous, PhaseSummary current);   // trong PhaseProgressCalculator
  // ── Application ─────────────────────────────────────────────────────────────────────────────────
  public sealed record ActivityDto(DateTimeOffset At, string Kind, string Actor, int? Week, DateOnly? Date, string? Session, string? SessionStatus,
      string? PhaseName, string? Action, string? Label, string? To, string? AccountEvent);
  // Kind: reviewSubmitted | reviewResponded | reviewMoreInfo | checkIn | sessionLogged | phase | account; Actor: student | coach | system
  public sealed record ActivityItem(string Key, ActivityDto Activity);
  public static class ActivityTimeline { public static IReadOnlyList<ActivityDto> Order(IEnumerable<ActivityItem> items, int take); }
  public static class PhaseProgressViews
  {
      public static PhaseProgressDto ToDto(Phase phase, PhaseProgress progress);
      public static PhaseProgressDto ToDto(Phase phase, PhaseProgress progress, Phase? previous, PhaseProgress? previousProgress, PhaseComparison? comparison);
      public static string? UnitOf(TrackedMetric metric);                  // kg | steps | hours | cm | null
  }
  public sealed class ListStudentActivitiesHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
      ITrackingRepository tracking, IPhaseHistoryReader history, IClock clock)
  { public const int DefaultTake = 20; public const int MaxTake = 100;
    public Task<Result<IReadOnlyList<ActivityDto>>> HandleAsync(Guid studentId, int? take, CancellationToken ct = default); }
  // Api: GET /api/admin/students/{id}/activities?take=20 → 200 ActivityDto[] (mới nhất trước); 404 student.not_found; học viên 403
  // Acceptance: ProgressApi thêm TwoPhasesAsync, ActivitiesAsync, LastActivities; ProgressText thêm Activity(ActivityDto)
  ```

**Owns:** `@BR-f08-dashboard-tien-do-026`, `@BR-f08-dashboard-tien-do-027`, `@BR-f08-dashboard-tien-do-028` · NFR: `NFR-f08-dashboard-tien-do-004`

**Lệch / Giả định:**
- "Phase liền trước" = phase Đã kết thúc của cùng học viên có ngày kết thúc thực tế gần nhất và KHÔNG SAU ngày bắt đầu của phase đang xem (`EndedOn <= StartDate`). Tech-design ghi `EndedOn < StartDate`; dùng `<=` vì F06a cho kết thúc phase và bắt đầu phase kế tiếp cùng ngày (ngày bắt đầu = hôm nay).
- So sánh liệt kê mọi chỉ số có ở ít nhất một phase; volume liệt kê mọi bài có ở ít nhất một phase (thay đổi chỉ khi cả hai > 0 — BR-022). Đơn vị vòng eo `cm` (contract tech-design chưa liệt kê).
- Hoạt động của coach gồm phản hồi review (`reviewResponded`), yêu cầu bổ sung (`reviewMoreInfo`), các dòng lịch sử phase do coach làm và sự kiện tài khoản do coach gửi; hệ thống = dòng lịch sử phase không có người thực hiện. Học viên = nộp review, check-in (theo thời điểm ghi/sửa), nhật ký, kích hoạt tài khoản.
- Cùng thời điểm: thứ tự cố định theo (Kind, Key) — Key là Id dòng gốc (review, check-in, nhật ký, sự kiện) hoặc `phaseId:action:ticks`.

- [x] **Step 1: Domain test so sánh + một nguồn (đỏ)**

`backend/tests/Coaching.Domain.Tests/Tracking/PhaseComparisonTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class PhaseComparisonTests
{
    private static readonly Guid Lat = Guid.NewGuid();

    private static PhaseSummary Summary(SessionCount sessions, IReadOnlyList<MetricProgress> averages, IReadOnlyList<ExerciseVolume> volume) =>
        new(4, 28, sessions, averages, volume);

    private static MetricProgress Avg(TrackedMetric metric, decimal? value) => new(metric, MetricTarget.None, value, value is null ? 0 : 5);

    // @BR-f08-dashboard-tien-do-026: trung bình phase trên mọi ngày có giá trị — 7 ngày 74 kg + 1 ngày 70 kg → 73,5 (không phải (74 + 70) / 2)
    [Fact]
    public void BR026_Phase_average_uses_every_day_with_a_value()
    {
        var phase = PhaseFixtures.Publishable(D(10, 5), name: "Phase 1");
        phase.Publish(D(10, 5), programHasRunning: false, startToday: false);
        phase.End(D(11, 1));
        var checkIns = Enumerable.Range(0, 7)
            .Select(i => CheckIn.Record(phase.StudentId, D(10, 5).AddDays(i), new CheckInValues(74m, null, null, null, null, null), DateTimeOffset.UnixEpoch))
            .Append(CheckIn.Record(phase.StudentId, D(10, 12), new CheckInValues(70m, null, null, null, null, null), DateTimeOffset.UnixEpoch))
            .ToList();

        var weight = PhaseProgressCalculator.Calculate(phase, [], [], checkIns, D(12, 1)).Summary.Averages.Single(m => m.Metric == TrackedMetric.Weight);

        Assert.Equal((73.5m, 8), (weight.Average!.Value, weight.Days));
    }

    // @BR-f08-dashboard-tien-do-027: chênh lệch tuyệt đối cho chỉ số check-in, % cho volume theo bài
    [Fact]
    public void BR027_Change_is_absolute_for_metrics_and_a_percent_for_volume()
    {
        var previous = Summary(new SessionCount(20, 19), [Avg(TrackedMetric.Weight, 73.4m), Avg(TrackedMetric.Steps, 9400m)],
            [new ExerciseVolume(Lat, "Lat pulldown", 1480m)]);
        var current = Summary(new SessionCount(10, 9), [Avg(TrackedMetric.Weight, 72.6m), Avg(TrackedMetric.Steps, 10230m)],
            [new ExerciseVolume(Lat, "Lat pulldown", 1638m)]);

        var comparison = PhaseProgressCalculator.Compare(previous, current);

        Assert.Equal(new MetricChange(TrackedMetric.Weight, 73.4m, 72.6m, -0.8m), comparison.Metrics[0]);
        Assert.Equal(new MetricChange(TrackedMetric.Steps, 9400m, 10230m, 830m), comparison.Metrics[1]);
        Assert.Equal(new VolumeChange(Lat, "Lat pulldown", 1480m, 1638m, 10.7m), Assert.Single(comparison.Volume));
    }

    // @BR-f08-dashboard-tien-do-027: một bên không có trung bình → không có thay đổi
    [Fact]
    public void BR027_No_change_when_one_side_has_no_average()
    {
        var comparison = PhaseProgressCalculator.Compare(
            Summary(new SessionCount(20, 19), [Avg(TrackedMetric.Sleep, null)], []),
            Summary(new SessionCount(10, 9), [Avg(TrackedMetric.Sleep, 7m)], []));

        Assert.Null(Assert.Single(comparison.Metrics).Change);
    }

    // @BR-f08-dashboard-tien-do-022: chỉ cùng bài thư viện, cả hai bên volume > 0
    [Fact]
    public void BR022_Volume_change_needs_the_same_exercise_with_volume_on_both_sides()
    {
        Guid incline = Guid.NewGuid(), smith = Guid.NewGuid(), cable = Guid.NewGuid(), pushUp = Guid.NewGuid();
        var comparison = PhaseProgressCalculator.Compare(
            Summary(new SessionCount(0, 0), [], [new(incline, "Incline DB press", 620m), new(pushUp, "Push up", 0m)]),
            Summary(new SessionCount(0, 0), [],
                [new(incline, "Incline DB press", 649m), new(smith, "Smith incline", 600m), new(cable, "Cable fly", 50m), new(pushUp, "Push up", 100m)]));

        var change = comparison.Volume.ToDictionary(v => v.Name, v => v.ChangePercent);
        Assert.Equal(4.7m, change["Incline DB press"]);
        Assert.Null(change["Smith incline"]);
        Assert.Null(change["Cable fly"]);
        Assert.Null(change["Push up"]);
    }
}
```

`backend/tests/Coaching.Domain.Tests/Tracking/SingleSourceTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>NFR-f08-dashboard-tien-do-004: dashboard và tiến độ dùng chung một cách tính.</summary>
public sealed class SingleSourceTests
{
    private static readonly Guid Coach = Guid.NewGuid();

    /// <summary>Phase từ thứ Hai 09/11 (T2 Push, T3 Pull, T5 Upper, T6 Legs, T7 Lower), Bản 2 từ 18/11 bỏ thứ Sáu, buổi thứ Hai 23/11 dời sang thứ Ba 24/11.</summary>
    private static (Phase Phase, IReadOnlyList<SessionMove> Moves) Scenario()
    {
        var phase = PhaseFixtures.Publishable(D(11, 9), name: "Phase 2");
        phase.Publish(D(11, 18), programHasRunning: false, startToday: false, null, Coach);
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { Sessions = content.Sessions.Where(s => s.Weekday != 4).ToList(), SessionsPerWeek = 4 },
            D(11, 18), "Bỏ buổi thứ Sáu", D(11, 18), Coach, DateTimeOffset.UnixEpoch);
        return (phase, [SessionMove.Create(phase.Id, D(11, 23), D(11, 24))]);
    }

    // NFR-f08-dashboard-tien-do-004 @ADR-f08-dashboard-tien-do-003: số buổi thiếu nhật ký của dashboard (hôm kia + hôm qua) = số buổi dự kiến tiến độ đếm cho
    // đúng hai ngày đó = PlannedSchedule.Sessions — cùng phiên bản, cùng dời buổi
    [Fact]
    public void NFR004_Dashboard_and_progress_count_the_same_planned_sessions()
    {
        var (phase, moves) = Scenario();
        var today = D(11, 25); // hôm kia 23/11 (Push dời đi), hôm qua 24/11 (Push dời tới)
        var schedule = PlannedSchedule.Of(phase, moves, today);
        var snapshot = Student([new PhaseSnapshot(phase.Id, phase.Name, PhaseStatus.Running, phase.StartDate, phase.Weeks, null)]) with
        {
            RunningSchedule = schedule,
            CheckInDays = new HashSet<DateOnly> { D(11, 23), D(11, 24) },
        };

        var missing = CoachTaskRules.Evaluate(snapshot, today).Tasks.Single(t => t.Kind == CoachTaskKind.MissingLog).Sessions;
        var week3 = PhaseProgressCalculator.Calculate(phase, moves, [], [], today).Weeks.Single(w => w.Number == 3);

        Assert.Equal(schedule.Sessions(D(11, 23), D(11, 24)).Count, missing);
        Assert.Equal(missing, week3.Sessions.Planned);
    }

    // NFR-f08-dashboard-tien-do-004: trung bình và volume của tiến độ đúng bằng ProgressMath trên cùng dữ liệu
    [Fact]
    public void NFR004_Progress_averages_and_volume_come_from_ProgressMath()
    {
        var (phase, moves) = Scenario();
        var exercise = Guid.NewGuid();
        decimal[] weights = [73.1m, 72.9m, 0m];
        var checkIns = weights.Select((kg, i) => CheckIn.Record(phase.StudentId, D(11, 9).AddDays(i), new CheckInValues(kg, null, null, null, null, null),
            DateTimeOffset.UnixEpoch)).ToList();
        var log = SessionLog.Record(phase.StudentId, phase.Id, D(11, 9), "Push", SessionLogStatus.Completed,
            [new SetEntry(exercise, "Bench press", 60m, 8), new SetEntry(exercise, "Bench press", 60m, null)], DateTimeOffset.UnixEpoch);

        var week = PhaseProgressCalculator.Calculate(phase, moves, [log], checkIns, D(11, 25)).Weeks[0];

        Assert.Equal(ProgressMath.Average(weights), week.Metrics.Single(m => m.Metric == TrackedMetric.Weight).Average);
        Assert.Equal(ProgressMath.Volume(log.Sets), Assert.Single(week.Volume).Kg);
        Assert.Equal(ProgressMath.Completed([log]), week.Sessions.Completed);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseComparisonTests|FullyQualifiedName~SingleSourceTests"`
Expected: FAIL biên dịch — `'PhaseProgressCalculator' does not contain a definition for 'Compare'`.

- [x] **Step 2: Domain — `Compare`**

Trong `backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs`, thêm ngay trên dòng `/// <summary>` của `public static class PhaseProgressCalculator`:

```csharp
/// <summary>@BR-f08-dashboard-tien-do-027: chênh lệch tuyệt đối (sau − trước); null = một bên không có trung bình.</summary>
public sealed record MetricChange(TrackedMetric Metric, decimal? Previous, decimal? Current, decimal? Change);

/// <summary>@BR-f08-dashboard-tien-do-022 @BR-f08-dashboard-tien-do-027: volume mỗi tuần hai bên; % thay đổi chỉ khi cùng bài, cả hai &gt; 0.</summary>
public sealed record VolumeChange(Guid ExerciseId, string Name, decimal? Previous, decimal? Current, decimal? ChangePercent);

/// <summary>Thay đổi giữa phase liền trước và phase đang xem — không nhãn đánh giá (spec §5).</summary>
public sealed record PhaseComparison(IReadOnlyList<MetricChange> Metrics, IReadOnlyList<VolumeChange> Volume);

```

và thêm method sau vào trong lớp `PhaseProgressCalculator` (ngay sau `Calculate`):

```csharp
    /// <summary>
    /// @BR-f08-dashboard-tien-do-027: chỉ số check-in → chênh lệch tuyệt đối của trung bình phase (BR-f08-dashboard-tien-do-026); volume theo bài → % thay
    /// đổi volume mỗi tuần, chỉ giữa cùng bài thư viện khi cả hai bên &gt; 0 (BR-f08-dashboard-tien-do-022). Buổi hoàn thành: hai tỉ lệ đọc thẳng từ hai
    /// PhaseSummary, không tính thay đổi. Không nhãn đánh giá.
    /// </summary>
    public static PhaseComparison Compare(PhaseSummary previous, PhaseSummary current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        var metrics = Enum.GetValues<TrackedMetric>()
            .Where(m => previous.Averages.Any(a => a.Metric == m) || current.Averages.Any(a => a.Metric == m))
            .Select(m =>
            {
                var before = previous.Averages.FirstOrDefault(a => a.Metric == m)?.Average;
                var after = current.Averages.FirstOrDefault(a => a.Metric == m)?.Average;
                return new MetricChange(m, before, after, ProgressMath.Difference(before, after));
            })
            .ToList();
        var volume = previous.VolumePerWeek.Select(v => v.ExerciseId)
            .Union(current.VolumePerWeek.Select(v => v.ExerciseId))
            .Select(id =>
            {
                var before = previous.VolumePerWeek.FirstOrDefault(v => v.ExerciseId == id);
                var after = current.VolumePerWeek.FirstOrDefault(v => v.ExerciseId == id);
                return new VolumeChange(id, (after ?? before)!.Name, before?.Kg, after?.Kg,
                    ProgressMath.VolumeChangePercent(before?.Kg ?? 0m, after?.Kg ?? 0m));
            })
            .OrderBy(v => v.Name, StringComparer.Ordinal)
            .ToList();
        return new PhaseComparison(metrics, volume);
    }
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~Tracking"`
Expected: PASS (mọi test Tracking, thêm 6 test mới).

- [x] **Step 3: Application test thứ tự hoạt động (đỏ)**

`backend/tests/Coaching.Application.Tests/Tracking/ActivityTimelineTests.cs`:

```csharp
using Coaching.Application.Tracking;

namespace Coaching.Application.Tests.Tracking;

public sealed class ActivityTimelineTests
{
    private static ActivityItem Item(string key, string kind, int day, int hour, int minute, string actor = "student") =>
        new(key, new ActivityDto(new DateTimeOffset(2026, 11, day, hour, minute, 0, TimeSpan.FromHours(7)), kind, actor, null, null, null, null,
            null, null, null, null, null));

    // @BR-f08-dashboard-tien-do-028: mới nhất trước; hai hoạt động cùng thời điểm luôn cùng thứ tự dù thứ tự đầu vào khác
    [Fact]
    public void BR028_Newest_first_and_the_same_instant_keeps_one_order()
    {
        ActivityItem[] items =
        [
            Item("p1:phase.activated", "phase", 10, 0, 0, "system"),
            Item("r1:responded", "reviewResponded", 17, 20, 15, "coach"),
            Item("r2", "reviewSubmitted", 23, 7, 30),
            Item("c9", "checkIn", 23, 7, 30),
        ];

        var forward = ActivityTimeline.Order(items, 20).Select(a => a.Kind).ToList();
        var backward = ActivityTimeline.Order(Enumerable.Reverse(items), 20).Select(a => a.Kind).ToList();

        Assert.Equal(new[] { "checkIn", "reviewSubmitted", "reviewResponded", "phase" }, forward);
        Assert.Equal(forward, backward);
        Assert.Equal(2, ActivityTimeline.Order(items, 2).Count);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~ActivityTimelineTests"`
Expected: FAIL biên dịch — `The type or namespace name 'ActivityItem' could not be found`.

- [x] **Step 4: Application — DTO hoạt động, timeline, views, handler tiến độ có phase trước, handler hoạt động, DI, endpoint**

Thêm vào cuối `backend/src/Coaching.Application/Tracking/TrackingDtos.cs`:

```csharp

// ── Hoạt động gần đây (GET /api/admin/students/{id}/activities) — @BR-f08-dashboard-tien-do-028 ───────────────────────────────

/// <summary>
/// Kind: reviewSubmitted | reviewResponded | reviewMoreInfo | checkIn | sessionLogged | phase | account; Actor: student | coach | system.
/// At theo giờ Việt Nam. Tham số theo Kind: Week (review), Date (check-in, nhật ký), Session + SessionStatus (nhật ký), PhaseName + Action + Label + To
/// (lịch sử phase), AccountEvent (tên AccountEventType). Frontend ghép câu (@ADR-f08-dashboard-tien-do-006).
/// </summary>
public sealed record ActivityDto(
    DateTimeOffset At,
    string Kind,
    string Actor,
    int? Week,
    DateOnly? Date,
    string? Session,
    string? SessionStatus,
    string? PhaseName,
    string? Action,
    string? Label,
    string? To,
    string? AccountEvent);
```

`backend/src/Coaching.Application/Tracking/ActivityTimeline.cs`:

```csharp
namespace Coaching.Application.Tracking;

/// <summary>Một hoạt động kèm khoá ổn định (Id dòng gốc) để xếp các hoạt động cùng thời điểm.</summary>
public sealed record ActivityItem(string Key, ActivityDto Activity);

public static class ActivityTimeline
{
    /// <summary>@BR-f08-dashboard-tien-do-028: mới nhất trước; cùng thời điểm → theo Kind rồi Key (luôn cùng một thứ tự); lấy <paramref name="take"/> dòng đầu.</summary>
    public static IReadOnlyList<ActivityDto> Order(IEnumerable<ActivityItem> items, int take)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items
            .OrderByDescending(i => i.Activity.At)
            .ThenBy(i => i.Activity.Kind, StringComparer.Ordinal)
            .ThenBy(i => i.Key, StringComparer.Ordinal)
            .Take(take)
            .Select(i => i.Activity)
            .ToList();
    }
}
```

Thay toàn bộ `backend/src/Coaching.Application/Tracking/PhaseProgressViews.cs` bằng:

```csharp
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-005: kết quả PhaseProgressCalculator → DTO (mã chỉ số, chỉ tiêu cấu trúc / chữ, không đánh giá); so sánh với phase liền
/// trước (@BR-f08-dashboard-tien-do-026 @BR-f08-dashboard-tien-do-027).
/// </summary>
public static class PhaseProgressViews
{
    public static PhaseProgressDto ToDto(Phase phase, PhaseProgress progress) => ToDto(phase, progress, null, null, null);

    public static PhaseProgressDto ToDto(Phase phase, PhaseProgress progress, Phase? previous, PhaseProgress? previousProgress,
        PhaseComparison? comparison)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(progress);
        return new PhaseProgressDto(PhaseOf(phase), progress.Weeks.Select(Week).ToList(), Summary(phase, progress.Summary),
            previous is not null && previousProgress is not null ? Summary(previous, previousProgress.Summary) : null,
            comparison is null ? [] : Rows(comparison));
    }

    /// <summary>@BR-f08-dashboard-tien-do-027: đơn vị của chênh lệch tuyệt đối.</summary>
    public static string? UnitOf(TrackedMetric metric) => metric switch
    {
        TrackedMetric.Weight => "kg",
        TrackedMetric.Steps => "steps",
        TrackedMetric.Sleep => "hours",
        TrackedMetric.Waist => "cm",
        _ => null,
    };

    internal static ProgressPhaseDto PhaseOf(Phase p) => new(p.Id, p.Name, p.Status.ToString(), p.StartDate, p.EndDate, p.EndedOn, p.Weeks);

    internal static PhaseSummaryDto Summary(Phase p, PhaseSummary s) =>
        new(p.Id, p.Name, p.Weeks, s.StartedWeeks, s.DaysPassed, Sessions(s.Sessions), s.Averages.Select(Metric).ToList(),
            s.VolumePerWeek.Select(Volume).ToList());

    private static IReadOnlyList<ComparisonRowDto> Rows(PhaseComparison comparison) =>
    [
        .. comparison.Metrics.Select(m => new ComparisonRowDto(TrackedMetrics.Code(m.Metric), null, null, m.Previous, m.Current, m.Change, UnitOf(m.Metric))),
        .. comparison.Volume.Select(v => new ComparisonRowDto("volume", v.ExerciseId, v.Name, v.Previous, v.Current, v.ChangePercent, "%")),
    ];

    private static ProgressWeekDto Week(WeekProgress w) =>
        new(w.Number, w.From, w.To, w.Partial, w.DaysPassed, Sessions(w.Sessions), w.Metrics.Select(Metric).ToList(), w.Volume.Select(Volume).ToList());

    private static SessionCountDto Sessions(SessionCount c) => new(c.Planned, c.Completed);

    private static ProgressMetricDto Metric(MetricProgress m) =>
        new(TrackedMetrics.Code(m.Metric), TargetDto.Of(m.Target.Range), m.Target.Text, m.Average, m.Days);

    private static ExerciseVolumeDto Volume(ExerciseVolume v) => new(v.ExerciseId, v.Name, v.Kg);
}
```

Thay toàn bộ `backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs` bằng:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking.Queries;

/// <summary>
/// @ADR-f08-dashboard-tien-do-005: chỉ tiêu và thực tế của một phase tính khi đọc, kèm phase liền trước và thay đổi (@BR-f08-dashboard-tien-do-026,
/// @BR-f08-dashboard-tien-do-027). NFR-f08-dashboard-tien-do-002: học viên / phase của coach khác (hoặc phase không thuộc học viên đó) → 404.
/// </summary>
public sealed class GetPhaseProgressHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
    ITrackingRepository tracking, IClock clock)
{
    public async Task<Result<PhaseProgressDto>> HandleAsync(Guid studentId, Guid phaseId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is null)
            return StudentErrors.NotFound;
        if (await phases.GetAsync(phaseId, coach.Id, ct) is not { } phase || phase.StudentId != studentId)
            return PhaseErrors.NotFound;

        // NFR-f08-dashboard-tien-do-003: "hôm nay" theo giờ Việt Nam
        var today = clock.Today;
        var progress = await ProgressOfAsync(phase, today, ct);
        if (await PreviousOfAsync(phase, coach.Id, ct) is not { } previous)
            return PhaseProgressViews.ToDto(phase, progress);

        var previousProgress = await ProgressOfAsync(previous, today, ct);
        return PhaseProgressViews.ToDto(phase, progress, previous, previousProgress,
            PhaseProgressCalculator.Compare(previousProgress.Summary, progress.Summary));
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-026: phase liền trước = phase Đã kết thúc của cùng học viên có ngày kết thúc thực tế gần nhất, không sau ngày bắt đầu của
    /// phase đang xem. Phase đầu tiên → null.
    /// </summary>
    private async Task<Phase?> PreviousOfAsync(Phase phase, Guid coachId, CancellationToken ct)
    {
        var candidate = (await phases.ListByStudentAsync(phase.StudentId, coachId, ct))
            .Where(p => p.Id != phase.Id && p.Status == PhaseStatus.Ended && p.EndedOn is { } endedOn && endedOn <= phase.StartDate)
            .OrderByDescending(p => p.EndedOn)
            .ThenByDescending(p => p.StartDate)
            .FirstOrDefault();
        return candidate is null ? null : await phases.GetAsync(candidate.Id, coachId, ct);
    }

    private async Task<PhaseProgress> ProgressOfAsync(Phase phase, DateOnly today, CancellationToken ct)
    {
        var lastDay = PlannedSchedule.LastDayOf(phase.Status, phase.StartDate, phase.Weeks, phase.EndedOn, today);
        var logs = await tracking.ListLogsAsync([phase.Id], ct);
        var moves = await tracking.ListMovesAsync([phase.Id], ct);
        var checkIns = await tracking.ListCheckInsAsync(phase.StudentId, phase.StartDate, lastDay, ct);
        return PhaseProgressCalculator.Calculate(phase, moves, logs, checkIns, today);
    }
}
```

`backend/src/Coaching.Application/Tracking/Queries/ListStudentActivities.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking.Queries;

/// <summary>
/// @BR-f08-dashboard-tien-do-028: hoạt động gần đây của học viên — hành động của học viên (nộp review, check-in, nhật ký, kích hoạt), của coach (phản hồi /
/// yêu cầu bổ sung review, lịch sử phase do coach làm, gửi thông tin tài khoản) và của hệ thống (lịch sử phase không người thực hiện), mới nhất trước.
/// NFR-f08-dashboard-tien-do-002: học viên của coach khác → 404.
/// </summary>
public sealed class ListStudentActivitiesHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
    ITrackingRepository tracking, IPhaseHistoryReader history, IClock clock)
{
    public const int DefaultTake = 20;
    public const int MaxTake = 100;

    public async Task<Result<IReadOnlyList<ActivityDto>>> HandleAsync(Guid studentId, int? take, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        var own = await phases.ListByStudentAsync(studentId, coach.Id, ct);
        var items = new List<ActivityItem>();

        foreach (var review in await tracking.ListReviewsAsync(studentId, ct))
        {
            items.Add(Item(review.Id.ToString(), review.SubmittedAt, "reviewSubmitted", "student", week: review.WeekNumber));
            if (review.RespondedAt is { } responded)
                items.Add(Item($"{review.Id}:coach", responded, review.Status == WeeklyReviewStatus.Responded ? "reviewResponded" : "reviewMoreInfo",
                    "coach", week: review.WeekNumber));
        }

        foreach (var checkIn in await tracking.ListCheckInsAsync(studentId, DateOnly.MinValue, DateOnly.MaxValue, ct))
            items.Add(Item(checkIn.Id.ToString(), checkIn.UpdatedAt, "checkIn", "student", date: checkIn.Date));

        foreach (var log in await tracking.ListLogsAsync(own.Select(p => p.Id).ToList(), ct))
            items.Add(Item(log.Id.ToString(), log.UpdatedAt, "sessionLogged", "student", date: log.Date, session: log.SessionName,
                sessionStatus: log.Status.ToString()));

        foreach (var phase in own)
        {
            foreach (var row in await history.ListAsync(phase.Id, ct))
                items.Add(Item($"{phase.Id}:{row.Action}:{row.OccurredAt.UtcTicks}", row.OccurredAt, "phase", row.BySystem ? "system" : "coach",
                    phaseName: phase.Name, action: row.Action, label: row.Label, to: row.To));
        }

        foreach (var accountEvent in student.AccountEvents)
            items.Add(Item(accountEvent.Id.ToString(), accountEvent.At, "account",
                accountEvent.Type == AccountEventType.Activated ? "student" : "coach", accountEvent: accountEvent.Type.ToString()));

        return Result<IReadOnlyList<ActivityDto>>.Success(ActivityTimeline.Order(items, Math.Clamp(take ?? DefaultTake, 1, MaxTake)));
    }

    private ActivityItem Item(string key, DateTimeOffset at, string kind, string actor, int? week = null, DateOnly? date = null, string? session = null,
        string? sessionStatus = null, string? phaseName = null, string? action = null, string? label = null, string? to = null,
        string? accountEvent = null) =>
        new(key, new ActivityDto(clock.ToVietnamTime(at), kind, actor, week, date, session, sessionStatus, phaseName, action, label, to, accountEvent));
}
```

Trong `backend/src/Coaching.Application/DependencyInjection.cs`, ngay dưới dòng `services.AddScoped<GetPhaseProgressHandler>(); // @ADR-f08-dashboard-tien-do-005` thêm:

```csharp
        services.AddScoped<ListStudentActivitiesHandler>(); // @BR-f08-dashboard-tien-do-028
```

Trong `backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs`, ngay dưới action `PhaseProgress` thêm:

```csharp
    // @BR-f08-dashboard-tien-do-028 NFR-f08-dashboard-tien-do-002: hoạt động gần đây (mới nhất trước), AdminOnly
    [HttpGet("{id:guid}/activities")]
    [ProducesResponseType<IReadOnlyList<ActivityDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Activities(Guid id, [FromQuery] int? take, [FromServices] ListStudentActivitiesHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, take, cancellationToken)).ToActionResult(this);
```

Run:
```bash
dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Tracking"
dotnet build backend/src/Coaching.Api/Coaching.Api.csproj
```
Expected: ActivityTimelineTests + GetDashboardHandlerTests PASS; build 0 warning.

- [x] **Step 5: Integration test — phase liền trước, so sánh, hoạt động, phân quyền**

Thêm vào `backend/tests/Coaching.Api.IntegrationTests/Tracking/DashboardRequests.cs`:

```csharp
    public static string ActivitiesUrl(Guid studentId) => $"/api/admin/students/{studentId}/activities";

    public static async Task<List<ActivityDto>> GetActivitiesAsync(HttpClient client, Guid studentId)
    {
        var response = await client.GetAsync(ActivitiesUrl(studentId));
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<List<ActivityDto>>())!;
    }
```

Thêm vào `backend/tests/Coaching.Api.IntegrationTests/Tracking/PhaseProgressApiTests.cs` (thêm `using Coaching.Application.Plans;` nếu chưa có, `using Coaching.Infrastructure.Audit;`) các test sau vào cuối lớp:

```csharp
    // @BR-f08-dashboard-tien-do-026 @BR-f08-dashboard-tien-do-027: phase 3 đang chạy so với phase 2 (kết thúc gần nhất trước nó); thay đổi cân nặng −0,8
    [Fact]
    public async Task BR026_Running_phase_is_compared_with_the_latest_phase_ended_before_it()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var third = await RunningAsync(coach, student.Id, "Phase 3", Today.AddDays(-7));
        var first = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 1", new DateOnly(2030, 3, 4)));
        var second = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 2", new DateOnly(2030, 6, 3)));
        await PhaseRequests.SaveOkAsync(coach, second, c => c with { CheckInMetrics = ["Weight"] });
        await DashboardRequests.SetPhaseAsync(factory, first.Id, PhaseStatus.Ended, Today.AddDays(-63), Today.AddDays(-36));
        await DashboardRequests.SetPhaseAsync(factory, second.Id, PhaseStatus.Ended, Today.AddDays(-35), Today.AddDays(-8));
        var at = DateTimeOffset.UtcNow;
        await DashboardRequests.SeedAsync(factory, db =>
        {
            db.CheckIns.Add(CheckIn.Record(student.Id, Today.AddDays(-20), new CheckInValues(73.4m, null, null, null, null, null), at));
            db.CheckIns.Add(CheckIn.Record(student.Id, Today.AddDays(-3), new CheckInValues(72.6m, null, null, null, null, null), at));
        });

        var progress = await DashboardRequests.GetProgressAsync(coach, student.Id, third.Id);

        Assert.Equal("Phase 2", progress.Previous!.Name);
        var weight = progress.Comparison.Single(c => c.Code == "weight");
        Assert.Equal((73.4m, 72.6m, -0.8m, "kg"), (weight.Previous!.Value, weight.Current!.Value, weight.Change!.Value, weight.Unit));
    }

    // @BR-f08-dashboard-tien-do-028: học viên + coach + hệ thống, mới nhất trước, giờ Việt Nam
    [Fact]
    public async Task BR028_Activities_merge_student_coach_and_system_newest_first()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var phase = await RunningAsync(coach, student.Id, "Phase 2", Today.AddDays(-14));
        var vn = TimeSpan.FromHours(7);
        var started = new DateTimeOffset(2026, 11, 10, 0, 0, 0, vn);
        var responded = new DateTimeOffset(2026, 11, 17, 20, 15, 0, vn);
        var submitted = new DateTimeOffset(2026, 11, 23, 7, 30, 0, vn);
        await DashboardRequests.SeedAsync(factory, db =>
        {
            var week1 = WeeklyReview.Submit(student.Id, phase.Id, 1, responded.AddHours(-20));
            week1.Respond(responded);
            db.WeeklyReviews.Add(week1);
            db.WeeklyReviews.Add(WeeklyReview.Submit(student.Id, phase.Id, 2, submitted));
            db.AuditLogs.Add(new AuditLogEntry
            {
                OccurredAt = started, Action = PhaseAudit.Activated, EntityType = PhaseAudit.EntityType, EntityId = phase.Id.ToString(),
                Details = PhaseAudit.Details(new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Running, Today.AddDays(-14), null)),
            });
        });

        var activities = await DashboardRequests.GetActivitiesAsync(coach, student.Id);

        Assert.Equal(new[] { ("reviewSubmitted", "student"), ("reviewResponded", "coach"), ("reviewSubmitted", "student"), ("phase", "system") },
            activities.Select(a => (a.Kind, a.Actor)));
        Assert.Equal((2, TimeSpan.FromHours(7)), (activities[0].Week!.Value, activities[0].At.Offset));
        Assert.Equal(("Phase 2", PhaseAudit.Activated), (activities[3].PhaseName, activities[3].Action));
    }

    // NFR-f08-dashboard-tien-do-002: học viên → 403; học viên của coach khác → 404 student.not_found
    [Fact]
    public async Task NFR002_Activities_are_admin_only_and_scoped_to_the_coach()
    {
        var (_, first) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var (_, second) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var own = await StudentRequests.CreateAsync(first, "Hoàng Minh Đức");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync(DashboardRequests.ActivitiesUrl(own.Id))).StatusCode);
        await PhaseRequests.AssertProblemAsync(await second.GetAsync(DashboardRequests.ActivitiesUrl(own.Id)), HttpStatusCode.NotFound,
            "student.not_found");
    }
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseProgressApiTests"`
Expected: PASS (6 test).

- [x] **Step 6: Acceptance — mở rộng `ProgressApi`, `ProgressText`**

Thêm vào lớp `ProgressApi` (`backend/tests/Coaching.Acceptance/Support/ProgressApi.cs`; thêm `using System.Net.Http.Json;` ở đầu file):

```csharp
    /// <summary>Phase 1: thứ Hai 05/10/2026, 4 tuần, kết thúc 01/11 (mọi tuần đã qua).</summary>
    public static readonly DateOnly FirstStart = new(2026, 10, 5);

    /// <summary>Phase 2: thứ Hai 02/11/2026, đang chạy; hôm nay 16/11 → đã bắt đầu 3 tuần, buổi dự kiến tới hôm qua = 2 tuần × 5 = 10.</summary>
    public static readonly DateOnly SecondStart = new(2026, 11, 2);

    public IReadOnlyList<ActivityDto>? LastActivities { get; private set; }

    /// <summary>Phase 1 Đã kết thúc + Phase 2 Đang chạy (cùng lịch MonWedToSat, chỉ số mặc định), hôm nay ≥ 16/11/2026. Trả (Id phase 1, Id phase 2).</summary>
    public async Task<(Guid First, Guid Second)> TwoPhasesAsync(string student)
    {
        await dashboard.StudentAsync(student);
        var first = await dashboard.EndedAsync(student, "Phase 1", FirstStart, 4, FirstStart.AddDays(27), MonWedToSat, CheckInMetrics.Default);
        var second = await dashboard.RunningAsync(student, "Phase 2", SecondStart, 4, MonWedToSat, CheckInMetrics.Default);
        await EnsureTodayAsync(SecondStart.AddDays(14));
        return (first, second);
    }

    public async Task<IReadOnlyList<ActivityDto>> ActivitiesAsync(string student)
    {
        var response = await ctx.GetAsync($"/api/admin/students/{students.Ids[student]}/activities", students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LastActivities = (await response.Content.ReadFromJsonAsync<List<ActivityDto>>())!;
        return LastActivities;
    }
```

Thêm vào lớp `ProgressText` (`backend/tests/Coaching.Acceptance/Support/ProgressText.cs`):

```csharp
    /// <summary>@BR-f08-dashboard-tien-do-028: câu hoạt động như frontend (student-activities.component.ts), không kèm thời điểm.</summary>
    public static string Activity(ActivityDto a) => a.Kind switch
    {
        "reviewSubmitted" => $"Nộp review tuần {a.Week}",
        "reviewResponded" => $"Coach phản hồi review tuần {a.Week}",
        "reviewMoreInfo" => $"Coach yêu cầu bổ sung review tuần {a.Week}",
        "checkIn" => $"Check-in ngày {a.Date!.Value.ToString("dd'/'MM", CultureInfo.InvariantCulture)}",
        "sessionLogged" => a.SessionStatus switch
        {
            "Completed" => $"Hoàn thành buổi {a.Session}",
            "Skipped" => $"Bỏ buổi {a.Session}",
            _ => $"Lưu dở buổi {a.Session}",
        },
        "phase" when a.Action == "phase.activated" || (a.Action == "phase.published" && a.To == "Running") => $"{a.PhaseName} bắt đầu chạy",
        "phase" => $"{a.Label} {a.PhaseName}",
        "account" => a.AccountEvent switch
        {
            "CredentialsSent" => "Gửi thông tin đăng nhập",
            "CredentialsResent" => "Gửi lại thông tin đăng nhập",
            "EmailChanged" => "Sửa email đăng nhập",
            "ResetLinkSent" => "Gửi link đặt lại mật khẩu",
            _ => "Học viên kích hoạt tài khoản",
        },
        _ => throw new ArgumentOutOfRangeException(nameof(a), a.Kind, null),
    };
```

- [x] **Step 7: Acceptance — `PhaseCompareSteps`**

**Step binding (Reqnroll)** — file mới `PhaseCompareSteps.cs`, `Q = @"""([^""]*)"""`:

| Keyword | Regex | Method |
|---|---|---|
| Given | `"^bài " + Q + @" có volume mỗi tuần (\d+) kg ở phase " + Q + @" và (\d+) kg ở phase " + Q + "$"` | `VolumePerWeek` |
| Given | `"^phase 1 tập " + Q + ", phase 2 tập " + Q + @" \(bài khác\)$"` | `DifferentExercises` |
| Given | `"^bài " + Q + " chỉ có ở phase 2$"` | `OnlyInSecond` |
| Given | `"^bài " + Q + " ở phase 1 chỉ có set 0 kg$"` | `ZeroKgInFirst` |
| Given | `"^học viên " + Q + " có " + Q + " và " + Q + " đã kết thúc, " + Q + " đang chạy$"` | `TwoEndedOneRunning` |
| Given | `"^phase " + Q + " của học viên " + Q + @" có tuần 1 nhập cân 7 ngày đều (\d+) kg và tuần 2 nhập 1 ngày (\d+) kg$"` | `FirstPhaseWeights` |
| Given | `"^học viên " + Q + " chỉ có phase " + Q + " đang chạy$"` | `OnlyRunning` |
| Given | `"^phase " + Q + " và " + Q + " của học viên " + Q + " có số liệu:$"` | `TwoPhaseFigures` |
| Given | `"^phase " + Q + " của học viên " + Q + " không có ngày nào nhập ngủ, phase " + Q + @" có ngủ trung bình ([\d,]+) giờ$"` | `SleepOnlyInSecond` |
| Given | `"^phase " + Q + " của học viên " + Q + " bắt đầu chạy lúc " + Q + "$"` | `PhaseStartedAt` |
| Given | `@"^coach phản hồi review tuần (\d+) lúc " + Q + "$"` | `CoachResponded` |
| Given | `@"^học viên đó nộp review tuần (\d+) lúc " + Q + "$"` | `ThatSubmits` |
| When | `"^coach xem hoạt động gần đây của học viên " + Q + "$"` | `ViewActivities` |
| Then | `"^thay đổi volume bài " + Q + " là " + Q + "$"` | `VolumeChange` |
| Then | `"^bài " + Q + " không có thay đổi volume$"` | `NoVolumeChange` |
| Then | `"^phase " + Q + " được so sánh với phase " + Q + "$"` | `ComparedWith` |
| Then | `"^cân nặng trung bình của phase " + Q + " là " + Q + "$"` | `PhaseWeightAverage` |
| Then | `"^phase " + Q + " không có phase để so sánh$"` | `NothingToCompare` |
| Then | `"^thay đổi giữa hai phase là:$"` | `ChangesTable` |
| Then | `"^các thay đổi không kèm nhãn đánh giá$"` | `NoLabels` |
| Then | `"^ngủ trung bình không có thay đổi giữa hai phase$"` | `NoSleepChange` |
| Then | `"^hoạt động gần đây lần lượt là (.+)$"` | `ActivitiesInOrder` |

`backend/tests/Coaching.Acceptance/Steps/PhaseCompareSteps.cs`:

```csharp
using System.Globalization;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F08 Task 6 — so sánh với phase liền trước (trung bình phase, chênh lệch, % volume, hai tỉ lệ buổi) và hoạt động gần đây.</summary>
[Binding]
public sealed class PhaseCompareSteps(ProgressApi progress, DashboardApi dashboard, StudentApi students, PlanExerciseApi planExercises,
    TrackingSeeder tracking)
{
    private const string Q = @"""([^""]*)""";
    private const int Reps = 10;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static DateTimeOffset At(string text)
    {
        var parts = text.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        return StepText.VietnamTime(parts[0], time.Hour, time.Minute);
    }

    private Guid StudentId(string name) => students.Ids[name];

    /// <summary>Một nhật ký Hoàn thành với một set kg × 10 reps sao cho volume mỗi tuần (tổng / số tuần đã bắt đầu) = <paramref name="perWeek"/>.</summary>
    private async Task VolumeAsync(string student, Guid phaseId, DateOnly day, string exercise, decimal perWeek, int startedWeeks)
    {
        var id = await planExercises.EnsureExerciseAsync(exercise);
        await tracking.LogAsync(StudentId(student), phaseId, day, exercise, SessionLogStatus.Completed,
            [new SetEntry(id, exercise, perWeek * startedWeeks / Reps, Reps)]);
    }

    // ---------- Given: volume ----------

    // @BR-f08-dashboard-tien-do-022: học viên mặc định (bước When nêu tên); phase 1 đủ 4 tuần, phase 2 đã bắt đầu 3 tuần
    [Given("^bài " + Q + @" có volume mỗi tuần (\d+) kg ở phase " + Q + @" và (\d+) kg ở phase " + Q + "$")]
    public async Task VolumePerWeek(string exercise, int first, string firstPhase, int second, string secondPhase)
    {
        Assert.Equal(("Phase 1", "Phase 2"), (firstPhase, secondPhase));
        var student = DashboardApi.DefaultStudent;
        var (firstId, secondId) = await progress.TwoPhasesAsync(student);
        await VolumeAsync(student, firstId, ProgressApi.FirstStart, exercise, first, 4);
        await VolumeAsync(student, secondId, ProgressApi.SecondStart, exercise, second, 3);
    }

    // @BR-f08-dashboard-tien-do-022: hai bài khác nhau trong thư viện
    [Given("^phase 1 tập " + Q + ", phase 2 tập " + Q + @" \(bài khác\)$")]
    public async Task DifferentExercises(string first, string second)
    {
        var (firstId, secondId) = await progress.TwoPhasesAsync(DashboardApi.DefaultStudent);
        await VolumeAsync(DashboardApi.DefaultStudent, firstId, ProgressApi.FirstStart, first, 1000m, 4);
        await VolumeAsync(DashboardApi.DefaultStudent, secondId, ProgressApi.SecondStart, second, 1000m, 3);
    }

    // @BR-f08-dashboard-tien-do-022
    [Given("^bài " + Q + " chỉ có ở phase 2$")]
    public async Task OnlyInSecond(string exercise)
    {
        var (_, secondId) = await progress.TwoPhasesAsync(DashboardApi.DefaultStudent);
        await VolumeAsync(DashboardApi.DefaultStudent, secondId, ProgressApi.SecondStart, exercise, 500m, 3);
    }

    // @BR-f08-dashboard-tien-do-022: phase 1 chỉ có set 0 kg (volume 0), phase 2 có volume
    [Given("^bài " + Q + " ở phase 1 chỉ có set 0 kg$")]
    public async Task ZeroKgInFirst(string exercise)
    {
        var (firstId, secondId) = await progress.TwoPhasesAsync(DashboardApi.DefaultStudent);
        var id = await planExercises.EnsureExerciseAsync(exercise);
        await tracking.LogAsync(StudentId(DashboardApi.DefaultStudent), firstId, ProgressApi.FirstStart, exercise, SessionLogStatus.Completed,
            [new SetEntry(id, exercise, 0m, 12)]);
        await VolumeAsync(DashboardApi.DefaultStudent, secondId, ProgressApi.SecondStart, exercise, 300m, 3);
    }

    // ---------- Given: phase liền trước, trung bình phase ----------

    // @BR-f08-dashboard-tien-do-026: Phase 1 05/10–01/11, Phase 2 02/11–29/11 (đã kết thúc), Phase 3 đang chạy từ 30/11
    [Given("^học viên " + Q + " có " + Q + " và " + Q + " đã kết thúc, " + Q + " đang chạy$")]
    public async Task TwoEndedOneRunning(string student, string first, string second, string third)
    {
        await dashboard.StudentAsync(student);
        await dashboard.EndedAsync(student, first, ProgressApi.FirstStart, 4, ProgressApi.FirstStart.AddDays(27), ProgressApi.MonWedToSat,
            CheckInMetrics.Default);
        await dashboard.EndedAsync(student, second, ProgressApi.SecondStart, 4, ProgressApi.SecondStart.AddDays(27), ProgressApi.MonWedToSat,
            CheckInMetrics.Default);
        var thirdStart = ProgressApi.SecondStart.AddDays(28);
        await dashboard.RunningAsync(student, third, thirdStart, 4, ProgressApi.MonWedToSat, CheckInMetrics.Default);
        await progress.EnsureTodayAsync(thirdStart.AddDays(1));
    }

    // @BR-f08-dashboard-tien-do-026
    [Given("^phase " + Q + " của học viên " + Q + @" có tuần 1 nhập cân 7 ngày đều (\d+) kg và tuần 2 nhập 1 ngày (\d+) kg$")]
    public async Task FirstPhaseWeights(string phase, string student, int week1, int week2)
    {
        Assert.Equal("Phase 1", phase);
        await progress.TwoPhasesAsync(student);
        for (var i = 0; i < 7; i++)
            await tracking.CheckInAsync(StudentId(student), ProgressApi.FirstStart.AddDays(i), new CheckInValues(week1, null, null, null, null, null));
        await tracking.CheckInAsync(StudentId(student), ProgressApi.FirstStart.AddDays(7), new CheckInValues(week2, null, null, null, null, null));
    }

    // @BR-f08-dashboard-tien-do-026: phase đầu tiên
    [Given("^học viên " + Q + " chỉ có phase " + Q + " đang chạy$")]
    public async Task OnlyRunning(string student, string phase)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, dashboard.Today.AddDays(-7), 4, ProgressApi.MonWedToSat, CheckInMetrics.Default);
    }

    // @BR-f08-dashboard-tien-do-027: dựng đúng số liệu của bảng — một check-in mỗi phase (cân nặng + bước), volume Lat pulldown mỗi tuần, buổi hoàn thành
    [Given("^phase " + Q + " và " + Q + " của học viên " + Q + " có số liệu:$")]
    public async Task TwoPhaseFigures(string first, string second, string student, DataTable table)
    {
        Assert.Equal(("Phase 1", "Phase 2"), (first, second));
        var (firstId, secondId) = await progress.TwoPhasesAsync(student);
        var rows = table.Rows.ToDictionary(r => r["chi_so"]);
        decimal Kg(string text) => ProgressApi.Number(text.Replace(" kg", "", StringComparison.Ordinal));

        foreach (var (phaseId, column, start, startedWeeks, plannedTo) in new[]
                 {
                     (firstId, "phase_1", ProgressApi.FirstStart, 4, ProgressApi.FirstStart.AddDays(27)),
                     (secondId, "phase_2", ProgressApi.SecondStart, 3, ProgressApi.SecondStart.AddDays(13)),
                 })
        {
            await tracking.CheckInAsync(StudentId(student), start.AddDays(1),
                new CheckInValues(Kg(rows["Cân nặng TB"][column]), (int)ProgressApi.Number(rows["Bước TB"][column]), null, null, null, null));
            var ratio = rows["Buổi hoàn thành"][column].Split('/');
            var planned = ProgressApi.PlannedDays(ProgressApi.MonWedToSat, start, plannedTo);
            Assert.Equal(int.Parse(ratio[1], CultureInfo.InvariantCulture), planned.Count);
            var exercise = await planExercises.EnsureExerciseAsync("Lat pulldown");
            var total = Kg(rows["Volume Lat pulldown / tuần"][column]) * startedWeeks;
            for (var i = 0; i < int.Parse(ratio[0], CultureInfo.InvariantCulture); i++)
            {
                await tracking.LogAsync(StudentId(student), phaseId, planned[i], "Buổi tập", SessionLogStatus.Completed,
                    i == 0 ? [new SetEntry(exercise, "Lat pulldown", total / Reps, Reps)] : null);
            }
        }
    }

    // @BR-f08-dashboard-tien-do-027
    [Given("^phase " + Q + " của học viên " + Q + " không có ngày nào nhập ngủ, phase " + Q + @" có ngủ trung bình ([\d,]+) giờ$")]
    public async Task SleepOnlyInSecond(string first, string student, string second, string hours)
    {
        Assert.Equal(("Phase 1", "Phase 2"), (first, second));
        await progress.TwoPhasesAsync(student);
        await tracking.CheckInAsync(StudentId(student), ProgressApi.SecondStart.AddDays(1),
            new CheckInValues(null, null, ProgressApi.Number(hours), null, null, null));
    }

    // ---------- Given: hoạt động gần đây ----------

    // @BR-f08-dashboard-tien-do-028: phase đang chạy từ ngày đó + dòng lịch sử "bắt đầu chạy" của Hệ thống
    [Given("^phase " + Q + " của học viên " + Q + " bắt đầu chạy lúc " + Q + "$")]
    public async Task PhaseStartedAt(string phase, string student, string at)
    {
        var start = At(at);
        await dashboard.StudentAsync(student);
        var phaseId = await dashboard.RunningAsync(student, phase, StepText.VietnamDate(start), 4, ProgressApi.MonWedToSat, CheckInMetrics.Default);
        await tracking.PhaseAuditAsync(phaseId, PhaseAudit.Activated,
            new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Running, StepText.VietnamDate(start), null), start, null);
    }

    // @BR-f08-dashboard-tien-do-028: review tuần N nộp trước đó, coach phản hồi lúc đã nêu
    [Given(@"^coach phản hồi review tuần (\d+) lúc " + Q + "$")]
    public async Task CoachResponded(int week, string at)
    {
        var student = dashboard.ThatStudent;
        var id = await tracking.ReviewAsync(StudentId(student), dashboard.RunningPhases[student], week, At(at).AddHours(-20));
        await tracking.ChangeReviewAsync(id, r => r.Respond(At(at)));
    }

    // @BR-f08-dashboard-tien-do-028
    [Given(@"^học viên đó nộp review tuần (\d+) lúc " + Q + "$")]
    public async Task ThatSubmits(int week, string at)
    {
        var student = dashboard.ThatStudent;
        await tracking.ReviewAsync(StudentId(student), dashboard.RunningPhases[student], week, At(at));
    }

    // ---------- When ----------

    [When("^coach xem hoạt động gần đây của học viên " + Q + "$")]
    public Task ViewActivities(string student) => progress.ActivitiesAsync(student);

    // ---------- Then ----------

    // @BR-f08-dashboard-tien-do-022 @BR-f08-dashboard-tien-do-027
    [Then("^thay đổi volume bài " + Q + " là " + Q + "$")]
    public void VolumeChange(string exercise, string change)
    {
        var row = progress.Last!.Comparison.Single(c => c.Code == "volume" && c.Name == exercise);
        Assert.Equal(change, ProgressText.Change(row.Change, row.Unit));
    }

    // @BR-f08-dashboard-tien-do-022
    [Then("^bài " + Q + " không có thay đổi volume$")]
    public void NoVolumeChange(string exercise) =>
        Assert.All(progress.Last!.Comparison.Where(c => c.Code == "volume" && c.Name == exercise), c => Assert.Null(c.Change));

    // @BR-f08-dashboard-tien-do-026
    [Then("^phase " + Q + " được so sánh với phase " + Q + "$")]
    public void ComparedWith(string current, string previous)
    {
        Assert.Equal(current, progress.Last!.Phase.Name);
        Assert.Equal(previous, progress.Last.Previous?.Name);
    }

    // @BR-f08-dashboard-tien-do-026: phase đang xem → Summary; phase liền trước → Previous
    [Then("^cân nặng trung bình của phase " + Q + " là " + Q + "$")]
    public void PhaseWeightAverage(string phase, string value)
    {
        var summary = progress.Last!.Summary.Name == phase ? progress.Last.Summary : progress.Last.Previous!;
        Assert.Equal(phase, summary.Name);
        Assert.Equal(value, ProgressText.Value("weight", summary.Averages.Single(m => m.Code == "weight").Average));
    }

    // @BR-f08-dashboard-tien-do-026
    [Then("^phase " + Q + " không có phase để so sánh$")]
    public void NothingToCompare(string phase)
    {
        Assert.Equal(phase, progress.Last!.Phase.Name);
        Assert.Null(progress.Last.Previous);
        Assert.Empty(progress.Last.Comparison);
    }

    // @BR-f08-dashboard-tien-do-027: chênh lệch tuyệt đối kèm đơn vị, % volume, hai tỉ lệ buổi hoàn thành
    [Then("^thay đổi giữa hai phase là:$")]
    public void ChangesTable(DataTable table)
    {
        var last = progress.Last!;
        foreach (var row in table.Rows)
        {
            var label = row["chi_so"];
            string actual;
            if (label == "Buổi hoàn thành")
            {
                actual = $"{ProgressText.Ratio(last.Previous!.Sessions)} → {ProgressText.Ratio(last.Summary.Sessions)}";
            }
            else if (label.StartsWith("Volume ", StringComparison.Ordinal))
            {
                var exercise = label["Volume ".Length..label.IndexOf(" / tuần", StringComparison.Ordinal)];
                var volume = last.Comparison.Single(c => c.Code == "volume" && c.Name == exercise);
                actual = ProgressText.Change(volume.Change, volume.Unit);
            }
            else
            {
                var metric = last.Comparison.Single(c => c.Code == ProgressText.Codes[label]);
                actual = ProgressText.Change(metric.Change, metric.Unit);
            }
            Assert.Equal(row["thay_doi"], actual);
        }
    }

    // @BR-f08-dashboard-tien-do-027: mỗi dòng so sánh chỉ có số liệu — không trường nhãn / đánh giá nào
    [Then("^các thay đổi không kèm nhãn đánh giá$")]
    public void NoLabels()
    {
        string[] allowed = ["code", "exerciseId", "name", "previous", "current", "change", "unit"];
        using var json = JsonDocument.Parse(progress.LastJson!);
        foreach (var row in json.RootElement.GetProperty("comparison").EnumerateArray())
            Assert.All(row.EnumerateObject(), p => Assert.Contains(p.Name, allowed));
    }

    // @BR-f08-dashboard-tien-do-027
    [Then("^ngủ trung bình không có thay đổi giữa hai phase$")]
    public void NoSleepChange() => Assert.Null(progress.Last!.Comparison.Single(c => c.Code == "sleep").Change);

    // @BR-f08-dashboard-tien-do-028: các hoạt động đã nêu xuất hiện đúng thứ tự (mới nhất trước) trong danh sách
    [Then("^hoạt động gần đây lần lượt là (.+)$")]
    public void ActivitiesInOrder(string list)
    {
        var texts = progress.LastActivities!.Select(ProgressText.Activity).ToList();
        var positions = StepText.Quoted(list).Select(expected => texts.IndexOf(expected)).ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order(), positions);
    }
}
```

Lưu ý: `PhaseAudit` nằm ở `Coaching.Application.Plans`; `PhaseTransition`, `PhaseStatus` ở `Coaching.Domain.Plans`; `ActivityDto` ở `Coaching.Application.Tracking` (using đã có).

- [x] **Step 8: Bỏ tag 8 scenario cuối rồi chạy acceptance**

Trong `features/theo-doi/tien-do/tien-do-phase.feature`, xoá dòng `    @ignore @chua-lam-f08` ngay trên mọi scenario của Rule `@BR-f08-dashboard-tien-do-022` (2), `-026` (3), `-027` (2), `-028` (1).

Run:
```bash
grep -c "@chua-lam-f08" features/theo-doi/dashboard/viec-can-xu-ly.feature features/theo-doi/tien-do/tien-do-phase.feature
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
```
Expected: cả hai `0`; acceptance PASS, không test nào Failed hay Skipped thuộc hai file F08 (trừ NFR-001 `@manual` bị filter loại).

- [x] **Step 9: Chạy lại toàn bộ backend từng project, truy vết, commit**

Dừng docker compose nếu đang chạy, rồi lần lượt:

```bash
dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj
dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj
dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "Category!=manual"
bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-07-f08-dashboard-tien-do
git add backend/src/Coaching.Domain/Tracking backend/src/Coaching.Application backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs backend/tests/Coaching.Domain.Tests/Tracking backend/tests/Coaching.Application.Tests/Tracking backend/tests/Coaching.Api.IntegrationTests/Tracking backend/tests/Coaching.Acceptance/Support/ProgressApi.cs backend/tests/Coaching.Acceptance/Support/ProgressText.cs backend/tests/Coaching.Acceptance/Steps/PhaseCompareSteps.cs features/theo-doi/tien-do/tien-do-phase.feature
git commit -m "$(cat <<'EOF'
feat(tracking): F08 T6 so sánh phase liền trước, hoạt động gần đây, một nguồn tính

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

Expected: ba suite PASS; `trace-coverage` báo mọi BR-f08 / ADR-f08 có annotation ở code và test (exit 0).

---
### Task 7: [UI] Màn Dashboard `/dashboard` (`Admin-Dashboard`) — thay danh sách học viên tạm

**Screen (tech-design §3 "Thiết kế giao diện (UI)"):** **Dashboard** `/dashboard` (`Admin-Dashboard`) — dòng ngày, H1 "Việc cần xử lý", ô "Tìm học viên", bộ lọc Trạng thái và Phase, nhóm việc có số đếm, bảng Học viên / Trạng thái / Phase và tuần / Việc cần xử lý / Hoạt động gần nhất / Thao tác; thao tác theo việc đầu tiên; câu khi nhóm trống theo prototype; nút "Tạo hồ sơ học viên" giữ nguyên.

**Files:**
- Create: `frontend/projects/admin/src/app/dashboard/{dashboard.models.ts, dashboard.models.spec.ts, dashboard.api.ts, dashboard-groups.store.ts, dashboard.component.ts, dashboard.component.html, dashboard.component.scss, dashboard.component.spec.ts}`
- Modify: `frontend/projects/admin/src/app/shell/admin-shell.component.ts`, `frontend/projects/admin/src/app/shell/admin-shell.component.spec.ts`, `frontend/projects/admin/src/app/app.routes.ts`, `frontend/e2e/steps/login.steps.ts`, `frontend/e2e/steps/session.steps.ts`, `frontend/e2e/steps/student-profile.steps.ts`
- Delete: `frontend/projects/admin/src/app/students/student-list.component.ts`, `frontend/projects/admin/src/app/students/student-list.component.spec.ts`

**Interfaces:**
- Consumes: Task 2/4 — `GET /api/admin/dashboard?q=&status=&phase=&group=` → `DashboardDto` (camelCase); có sẵn — `AuthService.apiUrl`, `StatusBadgeComponent`/`BadgeTone`, `ICONS`, `initialsOf`, `formatVnDate` (`@coaching/shared`), `formatVnDay`, `formatVnTime` (`students/format.ts`), `addDays`, `PhaseStatus` (`plans/plan.models.ts`).
- Produces:
  ```ts
  // dashboard/dashboard.models.ts
  export type DashboardGroupKey = 'all' | 'review' | 'overdue' | 'missing' | 'ending' | 'noNext' | 'pending';
  export type DashboardStatus = 'active' | 'pending' | 'paused' | 'ended';
  export type DashboardStatusFilter = 'all' | DashboardStatus;
  export type DashboardPhaseFilter = 'all' | 'running' | 'scheduled' | 'draft';
  export type TaskKind = 'review' | 'overdue' | 'missingCheckIn' | 'missingLog' | 'ending' | 'noNext' | 'noPhase' | 'pending';
  export interface Dashboard { today: string; groups: DashboardGroup[]; rows: DashboardRow[]; }   // + DashboardGroup, DashboardRow, CoachTask, PhasePosition, LastActivity
  export const GROUPS, STATUS_FILTERS, PHASE_FILTERS, STATUS_LABEL, STATUS_TONE;
  export function asGroup(value: string | null): DashboardGroupKey;
  export function taskText(task: CoachTask): string;  export function tasksText(tasks: CoachTask[]): string;
  export function positionText(p: PhasePosition): string;  export function activityText(a: LastActivity | null, today: string): string;
  export function dotColor(tasks: CoachTask[]): string;  export function rowAction(row: DashboardRow): RowAction;
  // dashboard/dashboard.api.ts
  @Injectable({ providedIn: 'root' }) export class DashboardApi { get(filter: DashboardFilter): Observable<Dashboard>; }
  // dashboard/dashboard-groups.store.ts — rail đọc số đếm nhóm
  @Injectable({ providedIn: 'root' }) export class DashboardGroupsStore { readonly groups: WritableSignal<DashboardGroup[] | null>; }
  ```

**Lệch / Giả định (UI):**
- Nhóm việc đặt ở **rail** (mục con dưới "Dashboard", có số đếm) đúng như `tpl` của prototype `Admin-Dashboard` (tech-design gọi là "chip"; prototype chỉ render subnav ở rail). Chọn nhóm = query `?nhom=<key>`. Rail hiện mục con khi dashboard đã tải ít nhất một lần trong phiên *(suy ra)*.
- Thêm nhóm "Phase quá hạn" (BR-002) sau "Review chờ xem" *(suy ra — prototype chưa có)*; chấm màu của việc quá hạn = `var(--alert)` *(suy ra)*.
- Thao tác: review → "Mở review" (nút chính, tạm vào hồ sơ vì màn review chưa có); việc đầu là quá hạn / sắp hết phase → "Tổng kết phase" (vào giáo án), trừ khi cũng chưa có phase sau → "Soạn phase" (prototype dòng Nguyễn Thu Trang); chưa có phase sau / chưa có phase nào → "Soạn phase" (giáo án); thiếu log/check-in → "Xem hồ sơ"; chờ kích hoạt → "Gửi lại thông tin" (hồ sơ); không việc → "Xem hồ sơ".
- Hoạt động gần nhất: "{nhãn} HH:mm hôm nay" / "HH:mm hôm qua" / "dd/MM" *(suy ra từ prototype "Nộp review 07:30 sáng nay")*; không có → "Chưa có hoạt động".
- Tìm không ra ai → "Không tìm thấy học viên phù hợp." (câu của danh sách cũ); nhóm trống → câu prototype; lỗi tải → "Không tải được việc cần xử lý. Vui lòng tải lại trang." *(suy ra)*.

- [x] **Step 1: Spec model (đỏ)**

`frontend/projects/admin/src/app/dashboard/dashboard.models.spec.ts`:

```ts
import { describe, expect, it } from 'vitest';
import {
  CoachTask, DashboardRow, activityText, asGroup, dotColor, positionText, rowAction, taskText, tasksText,
} from './dashboard.models';

const task = (kind: CoachTask['kind'], extra: Partial<CoachTask> = {}): CoachTask =>
  ({ kind, weeks: null, days: null, sessions: null, nextPhase: null, ...extra });

const row = (tasks: CoachTask[]): DashboardRow => ({
  studentId: 's1', fullName: 'Hoàng Minh Đức', email: 'duc.hoang@gmail.com', status: 'active', coachingStatus: 'Active',
  accountStatus: 'Activated', phase: null, position: { kind: 'none', week: null, weeks: null, from: null, to: null, date: null, days: null },
  tasks, lastActivity: null,
});

describe('dashboard.models', () => {
  // @ADR-f08-dashboard-tien-do-006 @BR-f08-dashboard-tien-do-003 @BR-f08-dashboard-tien-do-008: mã + tham số → câu
  it('turns task codes into the Vietnamese task sentences', () => {
    expect(taskText(task('review', { weeks: [2] }))).toBe('Review tuần 2 chờ xem');
    expect(taskText(task('review', { weeks: [2, 3] }))).toBe('2 review chờ xem (tuần 2, 3)');
    expect(taskText(task('overdue', { days: 2, nextPhase: { name: 'Phase 3', status: 'Scheduled' } }))).toBe('Quá 2 ngày, phase 3 đã lên lịch');
    expect(taskText(task('overdue', { days: 1, nextPhase: { name: 'Phase 3', status: 'Draft' } }))).toBe('Quá 1 ngày, phase 3 đang nháp');
    expect(taskText(task('overdue', { days: 1 }))).toBe('Quá 1 ngày');
    expect(taskText(task('missingCheckIn', { days: 2 }))).toBe('Thiếu check-in 2 ngày');
    expect(taskText(task('missingLog', { sessions: 1 }))).toBe('Thiếu nhật ký 1 buổi');
    expect(taskText(task('noPhase'))).toBe('Chưa có phase nào');
    expect(taskText(task('pending'))).toBe('Chưa kích hoạt tài khoản');
  });

  // @BR-f08-dashboard-tien-do-010: nối theo thứ tự, câu sau viết thường; không việc → "Không có việc"
  it('joins tasks in order and says there is nothing to do', () => {
    expect(tasksText([task('ending'), task('noNext')])).toBe('Sắp hết phase, chưa có phase kế tiếp');
    expect(tasksText([])).toBe('Không có việc');
  });

  // @BR-f08-dashboard-tien-do-017
  it('describes the phase position', () => {
    const p = { kind: 'week', week: 2, weeks: 4, from: '2026-11-17', to: '2026-11-23', date: null, days: null } as const;
    expect(positionText(p)).toBe('Tuần 2/4, 17–23/11');
    expect(positionText({ ...p, from: '2026-11-28', to: '2026-12-04' })).toBe('Tuần 2/4, 28/11–04/12');
    expect(positionText({ ...p, kind: 'lastWeek', week: 4, date: '2026-11-29' })).toBe('Tuần 4/4, kết thúc 29/11');
    expect(positionText({ ...p, kind: 'startsOn', date: '2026-12-01' })).toBe('Bắt đầu 01/12');
    expect(positionText({ ...p, kind: 'overdue', days: 2 })).toBe('Quá hạn 2 ngày');
    expect(positionText({ ...p, kind: 'paused', date: '2026-11-15' })).toBe('Tạm dừng từ 15/11');
    expect(positionText({ ...p, kind: 'none' })).toBe('Chưa có phase');
  });

  // @BR-f08-dashboard-tien-do-016
  it('describes the last activity relative to today', () => {
    const today = '2026-11-23';
    expect(activityText({ kind: 'review', week: 2, session: null, at: '2026-11-23T00:30:00+00:00' }, today)).toBe('Nộp review tuần 2 07:30 hôm nay');
    expect(activityText({ kind: 'checkIn', week: null, session: null, at: '2026-11-22T13:40:00+00:00' }, today)).toBe('Check-in 20:40 hôm qua');
    expect(activityText({ kind: 'log', week: null, session: 'Pull', at: '2026-11-20T12:00:00+00:00' }, today)).toBe('Ghi Pull 20/11');
    expect(activityText({ kind: 'credentialsSent', week: null, session: null, at: '2026-11-20T03:00:00+00:00' }, today))
      .toBe('Gửi thông tin đăng nhập 20/11');
    expect(activityText(null, today)).toBe('Chưa có hoạt động');
  });

  it('picks the row action and dot colour from the first task', () => {
    expect(rowAction(row([task('review', { weeks: [2] }), task('missingCheckIn', { days: 1 })])))
      .toEqual({ label: 'Mở review', link: ['/hoc-vien', 's1'], primary: true });
    expect(rowAction(row([task('ending'), task('noNext')]))).toEqual({ label: 'Soạn phase', link: ['/hoc-vien', 's1', 'giao-an'], primary: false });
    expect(rowAction(row([task('ending')]))).toEqual({ label: 'Tổng kết phase', link: ['/hoc-vien', 's1', 'giao-an'], primary: false });
    expect(rowAction(row([task('missingLog', { sessions: 2 })]))).toEqual({ label: 'Xem hồ sơ', link: ['/hoc-vien', 's1'], primary: false });
    expect(rowAction(row([task('pending')]))).toEqual({ label: 'Gửi lại thông tin', link: ['/hoc-vien', 's1'], primary: false });
    expect(rowAction(row([]))).toEqual({ label: 'Xem hồ sơ', link: ['/hoc-vien', 's1'], primary: false });
    expect(dotColor([task('missingLog', { sessions: 1 }), task('review', { weeks: [1] })])).toBe('var(--primary)');
    expect(dotColor([task('missingCheckIn', { days: 1 })])).toBe('var(--warn)');
    expect(dotColor([task('noNext')])).toBe('var(--alert)');
    expect(dotColor([task('pending')])).toBe('var(--muted)');
    expect(dotColor([])).toBe('transparent');
  });

  it('reads the group from the query string, unknown → all', () => {
    expect(asGroup('review')).toBe('review');
    expect(asGroup('xyz')).toBe('all');
    expect(asGroup(null)).toBe('all');
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/dashboard/dashboard.models.spec.ts"`
Expected: FAIL — `Failed to resolve import "./dashboard.models"`.

- [x] **Step 2: Model, API, store**

`frontend/projects/admin/src/app/dashboard/dashboard.models.ts`:

```ts
import { BadgeTone } from '@coaching/shared';
import { PhaseStatus, addDays } from '../plans/plan.models';
import { formatVnDay, formatVnTime } from '../students/format';

/** @ADR-f08-dashboard-tien-do-006: API trả mã việc + tham số; file này ghép câu tiếng Việt theo prototype Admin-Dashboard. */
export type DashboardGroupKey = 'all' | 'review' | 'overdue' | 'missing' | 'ending' | 'noNext' | 'pending';
export type DashboardStatus = 'active' | 'pending' | 'paused' | 'ended';
export type DashboardStatusFilter = 'all' | DashboardStatus;
export type DashboardPhaseFilter = 'all' | 'running' | 'scheduled' | 'draft';
export type TaskKind = 'review' | 'overdue' | 'missingCheckIn' | 'missingLog' | 'ending' | 'noNext' | 'noPhase' | 'pending';

export interface DashboardGroup { key: DashboardGroupKey; count: number; }

export interface NextPhase { name: string; status: 'Draft' | 'Scheduled'; }

export interface CoachTask { kind: TaskKind; weeks: number[] | null; days: number | null; sessions: number | null; nextPhase: NextPhase | null; }

export interface PhasePosition {
  kind: 'week' | 'lastWeek' | 'startsOn' | 'overdue' | 'paused' | 'none';
  week: number | null;
  weeks: number | null;
  from: string | null;
  to: string | null;
  date: string | null;
  days: number | null;
}

export interface DashboardPhase { id: string; name: string; status: PhaseStatus; startDate: string; endDate: string; week: number | null; weeks: number; }

export interface LastActivity { kind: 'review' | 'checkIn' | 'log' | 'credentialsSent'; week: number | null; session: string | null; at: string; }

export interface DashboardRow {
  studentId: string;
  fullName: string;
  email: string;
  status: DashboardStatus;
  coachingStatus: string;
  accountStatus: string;
  phase: DashboardPhase | null;
  position: PhasePosition;
  tasks: CoachTask[];
  lastActivity: LastActivity | null;
}

/** GET /api/admin/dashboard — số đếm nhóm sau tìm/lọc (@BR-f08-dashboard-tien-do-014). */
export interface Dashboard { today: string; groups: DashboardGroup[]; rows: DashboardRow[]; }

export interface DashboardFilter { q: string; status: DashboardStatusFilter; phase: DashboardPhaseFilter; group: DashboardGroupKey; }

export interface RowAction { label: string; link: string[]; primary: boolean; }

/** Mục con dưới "Dashboard" ở rail — nhãn nguyên văn prototype; "Phase quá hạn" (suy ra, BR-002). */
export const GROUPS: readonly { key: DashboardGroupKey; label: string }[] = [
  { key: 'all', label: 'Tất cả' },
  { key: 'review', label: 'Review chờ xem' },
  { key: 'overdue', label: 'Phase quá hạn' },
  { key: 'missing', label: 'Thiếu log, check-in' },
  { key: 'ending', label: 'Sắp hết phase' },
  { key: 'noNext', label: 'Chưa có phase sau' },
  { key: 'pending', label: 'Chờ kích hoạt' },
];

/** @BR-f08-dashboard-tien-do-012: "Tất cả" không gồm học viên Đã kết thúc. */
export const STATUS_FILTERS: readonly { value: DashboardStatusFilter; label: string }[] = [
  { value: 'all', label: 'Tất cả' },
  { value: 'active', label: 'Đang coaching' },
  { value: 'pending', label: 'Chờ kích hoạt' },
  { value: 'paused', label: 'Tạm dừng' },
  { value: 'ended', label: 'Đã kết thúc' },
];

/** @BR-f08-dashboard-tien-do-013 */
export const PHASE_FILTERS: readonly { value: DashboardPhaseFilter; label: string }[] = [
  { value: 'all', label: 'Tất cả' },
  { value: 'running', label: 'Đang chạy' },
  { value: 'scheduled', label: 'Đã lên lịch' },
  { value: 'draft', label: 'Nháp' },
];

export const STATUS_LABEL: Record<DashboardStatus, string> = {
  active: 'Đang coaching', pending: 'Chờ kích hoạt', paused: 'Tạm dừng', ended: 'Đã kết thúc',
};

export const STATUS_TONE: Record<DashboardStatus, BadgeTone> = { active: 'ok', pending: 'warn', paused: 'paused', ended: 'ended' };

const dayMonth = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
const lowerFirst = (text: string) => (text ? text[0].toLowerCase() + text.slice(1) : text);

export function asGroup(value: string | null): DashboardGroupKey {
  return GROUPS.find((g) => g.key === value)?.key ?? 'all';
}

/** @BR-f08-dashboard-tien-do-003 @BR-f08-dashboard-tien-do-008: câu của một việc. */
export function taskText(t: CoachTask): string {
  switch (t.kind) {
    case 'review':
      return t.weeks!.length === 1 ? `Review tuần ${t.weeks![0]} chờ xem` : `${t.weeks!.length} review chờ xem (tuần ${t.weeks!.join(', ')})`;
    case 'overdue':
      return t.nextPhase
        ? `Quá ${t.days} ngày, ${lowerFirst(t.nextPhase.name)} ${t.nextPhase.status === 'Scheduled' ? 'đã lên lịch' : 'đang nháp'}`
        : `Quá ${t.days} ngày`;
    case 'missingCheckIn':
      return `Thiếu check-in ${t.days} ngày`;
    case 'missingLog':
      return `Thiếu nhật ký ${t.sessions} buổi`;
    case 'ending':
      return 'Sắp hết phase';
    case 'noNext':
      return 'Chưa có phase kế tiếp';
    case 'noPhase':
      return 'Chưa có phase nào';
    case 'pending':
      return 'Chưa kích hoạt tài khoản';
  }
}

/** @BR-f08-dashboard-tien-do-010: mọi việc theo thứ tự, câu sau viết thường ("Sắp hết phase, chưa có phase kế tiếp"). */
export function tasksText(tasks: CoachTask[]): string {
  if (tasks.length === 0) return 'Không có việc';
  return tasks.map((t, i) => (i === 0 ? taskText(t) : lowerFirst(taskText(t)))).join(', ');
}

/** @BR-f08-dashboard-tien-do-017: "Tuần 2/4, 17–23/11", "Tuần 4/4, kết thúc 29/11", "Bắt đầu 01/12", "Quá hạn 2 ngày", "Tạm dừng từ 15/11". */
export function positionText(p: PhasePosition): string {
  switch (p.kind) {
    case 'week': {
      const range = p.from!.slice(5, 7) === p.to!.slice(5, 7) ? `${p.from!.slice(8, 10)}–${dayMonth(p.to!)}` : `${dayMonth(p.from!)}–${dayMonth(p.to!)}`;
      return `Tuần ${p.week}/${p.weeks}, ${range}`;
    }
    case 'lastWeek':
      return `Tuần ${p.week}/${p.weeks}, kết thúc ${dayMonth(p.date!)}`;
    case 'startsOn':
      return `Bắt đầu ${dayMonth(p.date!)}`;
    case 'overdue':
      return `Quá hạn ${p.days} ngày`;
    case 'paused':
      return `Tạm dừng từ ${dayMonth(p.date!)}`;
    default:
      return 'Chưa có phase';
  }
}

/** @BR-f08-dashboard-tien-do-016: nhãn + "HH:mm hôm nay" / "HH:mm hôm qua" / "dd/MM" (giờ Việt Nam). */
export function activityText(a: LastActivity | null, today: string): string {
  if (!a) return 'Chưa có hoạt động';
  const label = a.kind === 'review' ? `Nộp review tuần ${a.week}`
    : a.kind === 'checkIn' ? 'Check-in'
      : a.kind === 'log' ? `Ghi ${a.session}`
        : 'Gửi thông tin đăng nhập';
  const day = formatVnDay(a.at);
  if (day === dayMonth(today)) return `${label} ${formatVnTime(a.at)} hôm nay`;
  if (day === dayMonth(addDays(today, -1))) return `${label} ${formatVnTime(a.at)} hôm qua`;
  return `${label} ${day}`;
}

/** Chấm màu của cột việc — nguyên văn dotFor của prototype (+ quá hạn = alert, suy ra). */
export function dotColor(tasks: CoachTask[]): string {
  const kinds = tasks.map((t) => t.kind);
  if (kinds.includes('review')) return 'var(--primary)';
  if (kinds.includes('missingCheckIn') || kinds.includes('missingLog')) return 'var(--warn)';
  if (kinds.includes('noNext') || kinds.includes('noPhase') || kinds.includes('overdue')) return 'var(--alert)';
  return tasks.length > 0 ? 'var(--muted)' : 'transparent';
}

/** Thao tác theo việc đầu tiên (tech-design UI); màn review (F09) chưa có → tạm vào hồ sơ. */
export function rowAction(row: DashboardRow): RowAction {
  const profile = ['/hoc-vien', row.studentId];
  const plan = [...profile, 'giao-an'];
  const kinds = row.tasks.map((t) => t.kind);
  const noNext = kinds.includes('noNext') || kinds.includes('noPhase');
  switch (kinds[0]) {
    case 'review':
      return { label: 'Mở review', link: profile, primary: true };
    case 'overdue':
    case 'ending':
      return noNext ? { label: 'Soạn phase', link: plan, primary: false } : { label: 'Tổng kết phase', link: plan, primary: false };
    case 'noNext':
    case 'noPhase':
      return { label: 'Soạn phase', link: plan, primary: false };
    case 'pending':
      return { label: 'Gửi lại thông tin', link: profile, primary: false };
    default:
      return { label: 'Xem hồ sơ', link: profile, primary: false };
  }
}
```

`frontend/projects/admin/src/app/dashboard/dashboard.api.ts`:

```ts
import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { Dashboard, DashboardFilter } from './dashboard.models';

/** GET /api/admin/dashboard — chỉ gửi tham số khác mặc định ("all", từ khoá trống). */
@Injectable({ providedIn: 'root' })
export class DashboardApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  get(filter: DashboardFilter): Observable<Dashboard> {
    let params = new HttpParams();
    const q = filter.q.trim();
    if (q) params = params.set('q', q);
    if (filter.status !== 'all') params = params.set('status', filter.status);
    if (filter.phase !== 'all') params = params.set('phase', filter.phase);
    if (filter.group !== 'all') params = params.set('group', filter.group);
    return this.http.get<Dashboard>(this.auth.apiUrl('/api/admin/dashboard'), { params });
  }
}
```

`frontend/projects/admin/src/app/dashboard/dashboard-groups.store.ts`:

```ts
import { Injectable, signal } from '@angular/core';
import { DashboardGroup } from './dashboard.models';

/** Số đếm nhóm việc của lần xem dashboard gần nhất — rail (AdminShell) hiện mục con theo prototype Admin-Dashboard. */
@Injectable({ providedIn: 'root' })
export class DashboardGroupsStore {
  readonly groups = signal<DashboardGroup[] | null>(null);
}
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/dashboard/dashboard.models.spec.ts"`
Expected: PASS (6 test).

- [x] **Step 3: Spec component Dashboard (đỏ)**

`frontend/projects/admin/src/app/dashboard/dashboard.component.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { DashboardGroupsStore } from './dashboard-groups.store';
import { DashboardComponent } from './dashboard.component';
import { Dashboard } from './dashboard.models';

const DATA: Dashboard = {
  today: '2026-11-23',
  groups: [
    { key: 'all', count: 2 }, { key: 'review', count: 1 }, { key: 'overdue', count: 0 }, { key: 'missing', count: 1 },
    { key: 'ending', count: 1 }, { key: 'noNext', count: 1 }, { key: 'pending', count: 0 },
  ],
  rows: [
    {
      studentId: 'a', fullName: 'Hoàng Minh Đức', email: 'duc.hoang@gmail.com', status: 'active', coachingStatus: 'Active', accountStatus: 'Activated',
      phase: { id: 'p2', name: 'Phase 2: Accumulation 2', status: 'Running', startDate: '2026-11-10', endDate: '2026-12-07', week: 2, weeks: 4 },
      position: { kind: 'week', week: 2, weeks: 4, from: '2026-11-17', to: '2026-11-23', date: null, days: null },
      tasks: [{ kind: 'review', weeks: [2], days: null, sessions: null, nextPhase: null }],
      lastActivity: { kind: 'review', week: 2, session: null, at: '2026-11-23T00:30:00+00:00' },
    },
    {
      studentId: 'b', fullName: 'Nguyễn Thu Trang', email: 'trang.nt@gmail.com', status: 'pending', coachingStatus: 'Active',
      accountStatus: 'PendingActivation',
      phase: { id: 'p1', name: 'Phase 1: Foundation', status: 'Running', startDate: '2026-11-02', endDate: '2026-11-29', week: 4, weeks: 4 },
      position: { kind: 'lastWeek', week: 4, weeks: 4, from: null, to: null, date: '2026-11-29', days: null },
      tasks: [
        { kind: 'missingCheckIn', weeks: null, days: 1, sessions: null, nextPhase: null },
        { kind: 'ending', weeks: null, days: null, sessions: null, nextPhase: null },
        { kind: 'noNext', weeks: null, days: null, sessions: null, nextPhase: null },
      ],
      lastActivity: null,
    },
  ],
};

describe('DashboardComponent', () => {
  afterEach(() => vi.useRealTimers());

  function providers() {
    return [
      { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
      { provide: CLIENT_APP, useValue: 'admin' },
      provideRouter([{ path: 'dashboard', component: DashboardComponent }]),
      provideHttpClient(),
      provideHttpClientTesting(),
    ];
  }

  function setup() {
    TestBed.configureTestingModule({ providers: providers() });
    const fixture = TestBed.createComponent(DashboardComponent);
    fixture.detectChanges();
    return { fixture, http: TestBed.inject(HttpTestingController), el: fixture.nativeElement as HTMLElement };
  }

  const rows = (el: HTMLElement) => [...el.querySelectorAll('tbody tr')].map((tr) => tr.textContent ?? '');

  // @ADR-f08-dashboard-tien-do-006 @BR-f08-dashboard-tien-do-010 @BR-f08-dashboard-tien-do-016 @BR-f08-dashboard-tien-do-017
  it('shows the date, the title and one row per student with status, phase position, tasks, last activity and action', () => {
    const { fixture, http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush(DATA);
    fixture.detectChanges();

    expect(el.querySelector('.date')?.textContent?.trim()).toBe('Thứ Hai, 23/11/2026');
    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Việc cần xử lý');
    const [first, second] = rows(el);
    expect(first).toContain('Hoàng Minh Đức');
    expect(first).toContain('Đang coaching');
    expect(first).toContain('Phase 2: Accumulation 2');
    expect(first).toContain('Tuần 2/4, 17–23/11');
    expect(first).toContain('Review tuần 2 chờ xem');
    expect(first).toContain('Nộp review tuần 2 07:30 hôm nay');
    expect(second).toContain('Chờ kích hoạt');
    expect(second).toContain('Tuần 4/4, kết thúc 29/11');
    expect(second).toContain('Thiếu check-in 1 ngày, sắp hết phase, chưa có phase kế tiếp');
    expect(second).toContain('Chưa có hoạt động');
    const actions = [...el.querySelectorAll('tbody a.action')] as HTMLAnchorElement[];
    expect(actions.map((a) => [a.textContent?.trim(), a.getAttribute('href'), a.classList.contains('primary')])).toEqual([
      ['Mở review', '/hoc-vien/a', true],
      ['Xem hồ sơ', '/hoc-vien/b', false],
    ]);
    expect(el.querySelector('a.create')?.getAttribute('href')).toBe('/hoc-vien/moi');
    expect(TestBed.inject(DashboardGroupsStore).groups()).toEqual(DATA.groups);
  });

  // @BR-f08-dashboard-tien-do-011: chờ ngừng gõ 250ms rồi tìm
  it('searches with the typed keyword after typing pauses', () => {
    vi.useFakeTimers();
    const { http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush(DATA);

    const input = el.querySelector('input[type=search]') as HTMLInputElement;
    input.value = 'duc';
    input.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(250);

    http.expectOne((r) => r.url === '/api/admin/dashboard' && r.params.get('q') === 'duc').flush({ ...DATA, rows: [DATA.rows[0]] });
  });

  // @BR-f08-dashboard-tien-do-012 @BR-f08-dashboard-tien-do-013
  it('reloads with the chosen status and phase filters', () => {
    const { http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush(DATA);

    const [status, phase] = [...el.querySelectorAll('select')] as HTMLSelectElement[];
    expect([...status.options].map((o) => o.textContent?.trim())).toEqual(['Tất cả', 'Đang coaching', 'Chờ kích hoạt', 'Tạm dừng', 'Đã kết thúc']);
    expect([...phase.options].map((o) => o.textContent?.trim())).toEqual(['Tất cả', 'Đang chạy', 'Đã lên lịch', 'Nháp']);
    status.value = 'ended';
    status.dispatchEvent(new Event('change'));
    http.expectOne((r) => r.params.get('status') === 'ended').flush(DATA);
    phase.value = 'draft';
    phase.dispatchEvent(new Event('change'));
    http.expectOne((r) => r.params.get('status') === 'ended' && r.params.get('phase') === 'draft').flush(DATA);
  });

  // @BR-f08-dashboard-tien-do-014: nhóm chọn ở rail = ?nhom=
  it('asks for the group chosen in the URL and shows the empty-group sentence', async () => {
    TestBed.configureTestingModule({ providers: providers() });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/dashboard?nhom=review', DashboardComponent);
    TestBed.inject(HttpTestingController).expectOne((r) => r.params.get('group') === 'review').flush({ ...DATA, rows: [] });
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('Không còn việc trong nhóm này. Chọn nhóm khác để xem tiếp.');
  });

  it('says nobody matches the search and shows an error when loading fails', () => {
    vi.useFakeTimers();
    const { fixture, http, el } = setup();
    http.expectOne('/api/admin/dashboard').flush(DATA);
    const input = el.querySelector('input[type=search]') as HTMLInputElement;
    input.value = 'xyz';
    input.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(250);
    http.expectOne((r) => r.params.get('q') === 'xyz').flush({ ...DATA, rows: [] });
    fixture.detectChanges();
    expect(el.textContent).toContain('Không tìm thấy học viên phù hợp.');

    input.value = 'trang';
    input.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(250);
    http.expectOne((r) => r.params.get('q') === 'trang').flush('boom', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(el.textContent).toContain('Không tải được việc cần xử lý. Vui lòng tải lại trang.');
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/dashboard/dashboard.component.spec.ts"`
Expected: FAIL — `Failed to resolve import "./dashboard.component"`.

- [x] **Step 4: Component Dashboard (giá trị nguyên văn `window.__PAGES__["Admin-Dashboard"]`)**

`frontend/projects/admin/src/app/dashboard/dashboard.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DomSanitizer } from '@angular/platform-browser';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ICONS, StatusBadgeComponent, formatVnDate, initialsOf } from '@coaching/shared';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, map, merge, of, switchMap, tap } from 'rxjs';
import { DashboardApi } from './dashboard.api';
import { DashboardGroupsStore } from './dashboard-groups.store';
import {
  Dashboard, DashboardGroupKey, DashboardPhaseFilter, DashboardRow, DashboardStatusFilter, PHASE_FILTERS, STATUS_FILTERS, STATUS_LABEL, STATUS_TONE,
  activityText, asGroup, dotColor, positionText, rowAction, tasksText,
} from './dashboard.models';

/**
 * AD02 Dashboard — trang đích của coach (@ADR-f02-ho-so-hoc-vien-008), nguyên văn page Admin-Dashboard của prototype.
 * @ADR-f08-dashboard-tien-do-006: ghép câu từ mã việc. Nhóm việc chọn ở rail (`?nhom=`), số đếm đưa lên rail qua DashboardGroupsStore.
 */
@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, StatusBadgeComponent],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardComponent {
  private readonly api = inject(DashboardApi);
  private readonly store = inject(DashboardGroupsStore);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly typed$ = new Subject<string>();
  private readonly filters$ = new BehaviorSubject<{ status: DashboardStatusFilter; phase: DashboardPhaseFilter }>({ status: 'all', phase: 'all' });

  protected readonly plusIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.plus);
  protected readonly searchIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.search);
  protected readonly statusFilters = STATUS_FILTERS;
  protected readonly phaseFilters = PHASE_FILTERS;
  protected readonly statusLabel = STATUS_LABEL;
  protected readonly statusTone = STATUS_TONE;
  protected readonly initials = initialsOf;
  protected readonly position = positionText;
  protected readonly tasks = tasksText;
  protected readonly dot = dotColor;
  protected readonly action = rowAction;

  protected readonly data = signal<Dashboard | null>(null);
  protected readonly failed = signal(false);
  protected readonly query = signal('');
  protected readonly group = signal<DashboardGroupKey>('all');
  protected readonly today = computed(() => {
    const today = this.data()?.today;
    return formatVnDate(today ? new Date(`${today}T00:00:00`) : new Date(), true);
  });

  constructor() {
    const query$ = merge(of(''), this.typed$.pipe(debounceTime(250))).pipe(
      map((q) => q.trim()),
      distinctUntilChanged(),
      tap((q) => this.query.set(q)),
    );
    const group$ = inject(ActivatedRoute).queryParamMap.pipe(
      map((params) => asGroup(params.get('nhom'))),
      distinctUntilChanged(),
      tap((g) => this.group.set(g)),
    );
    combineLatest([query$, this.filters$, group$])
      .pipe(
        switchMap(([q, filters, group]) => this.api.get({ q, ...filters, group }).pipe(catchError(() => of(null)))),
        takeUntilDestroyed(),
      )
      .subscribe((data) => {
        this.data.set(data);
        this.failed.set(data === null);
        if (data) this.store.groups.set(data.groups);
      });
  }

  protected onSearch(value: string): void {
    this.typed$.next(value);
  }

  protected onStatus(value: string): void {
    this.filters$.next({ ...this.filters$.value, status: value as DashboardStatusFilter });
  }

  protected onPhase(value: string): void {
    this.filters$.next({ ...this.filters$.value, phase: value as DashboardPhaseFilter });
  }

  protected last(row: DashboardRow): string {
    return activityText(row.lastActivity, this.data()!.today);
  }
}
```

`frontend/projects/admin/src/app/dashboard/dashboard.component.html`:

```html
<div class="head">
  <div>
    <p class="date">{{ today() }}</p>
    <h1>Việc cần xử lý</h1>
  </div>
  <a class="create" routerLink="/hoc-vien/moi">
    <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"
         stroke-linecap="round" [innerHTML]="plusIcon"></svg>Tạo hồ sơ học viên</a>
</div>

<div class="filters">
  <div class="search">
    <svg aria-hidden="true" class="search-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor"
         stroke-width="2" stroke-linecap="round" [innerHTML]="searchIcon"></svg>
    <label for="q" class="sr-only">Tìm học viên</label>
    <input id="q" type="search" placeholder="Tìm theo tên hoặc email" (input)="onSearch($any($event.target).value)" />
  </div>
  <label class="pick">Trạng thái
    <select (change)="onStatus($any($event.target).value)">
      @for (s of statusFilters; track s.value) {
        <option [value]="s.value">{{ s.label }}</option>
      }
    </select>
  </label>
  <label class="pick">Phase
    <select (change)="onPhase($any($event.target).value)">
      @for (p of phaseFilters; track p.value) {
        <option [value]="p.value">{{ p.label }}</option>
      }
    </select>
  </label>
</div>

<div class="table-wrap">
  @if (data(); as d) {
    @if (d.rows.length > 0) {
      <table>
        <thead>
          <tr>
            <th scope="col" class="first">Học viên</th>
            <th scope="col">Trạng thái</th>
            <th scope="col">Phase và tuần</th>
            <th scope="col">Việc cần xử lý</th>
            <th scope="col">Hoạt động gần nhất</th>
            <th scope="col" class="last"><span class="sr-only">Thao tác</span></th>
          </tr>
        </thead>
        <tbody>
          @for (r of d.rows; track r.studentId) {
            <tr>
              <td class="first">
                <div class="who">
                  <span aria-hidden="true" class="ini">{{ initials(r.fullName) }}</span>
                  <span><a class="name" [routerLink]="['/hoc-vien', r.studentId]">{{ r.fullName }}</a><span class="email">{{ r.email }}</span></span>
                </div>
              </td>
              <td><dbx-status-badge [tone]="statusTone[r.status]">{{ statusLabel[r.status] }}</dbx-status-badge></td>
              <td><span class="block">{{ r.phase?.name ?? '—' }}</span><span class="block week">{{ position(r.position) }}</span></td>
              <td><span class="task"><span aria-hidden="true" class="dot" [style.background]="dot(r.tasks)"></span>{{ tasks(r.tasks) }}</span></td>
              <td class="activity">{{ last(r) }}</td>
              <td class="last act">
                @if (action(r); as a) {
                  <a class="action" [class.primary]="a.primary" [routerLink]="a.link">{{ a.label }}</a>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
    } @else {
      <p class="empty">{{ query() ? 'Không tìm thấy học viên phù hợp.' : 'Không còn việc trong nhóm này. Chọn nhóm khác để xem tiếp.' }}</p>
    }
  } @else if (failed()) {
    <p class="empty" role="alert">Không tải được việc cần xử lý. Vui lòng tải lại trang.</p>
  }
</div>
```

`frontend/projects/admin/src/app/dashboard/dashboard.component.scss`:

```scss
// Nguyên văn page Admin-Dashboard: main padding 32px clamp(16px, 3vw, 48px) 48px, gap 24px
:host { display: flex; flex-direction: column; gap: 24px; box-sizing: border-box; padding: 32px clamp(16px, 3vw, 48px) 48px; }
.head { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: flex-end; gap: 16px; }
.date { margin: 0; font-size: 14px; color: var(--muted); }
h1 { margin: 4px 0 0; font-family: var(--font-head); font-weight: 800; font-size: 48px; line-height: 1.05; }
.create { height: 48px; padding: 0 22px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary);
  font-family: var(--font-head); font-weight: 700; font-size: 20px; text-decoration: none; display: inline-flex; align-items: center; gap: 8px; }
.create:hover { color: var(--onPrimary); }
.filters { display: flex; flex-wrap: wrap; gap: 10px; }
.search { flex: 1 1 280px; position: relative; }
.search-icon { color: var(--muted); position: absolute; left: 14px; top: 15px; }
.sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
input { width: 100%; box-sizing: border-box; height: 48px; border-radius: 14px; border: 1px solid var(--field); background: var(--surface);
  color: var(--ink); padding: 0 14px 0 42px; font: inherit; font-size: 15px; }
.pick { display: flex; align-items: center; gap: 8px; font-size: 14px; color: var(--muted); }
select { height: 48px; border-radius: 14px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 12px;
  font: inherit; font-size: 15px; }
.table-wrap { overflow-x: auto; border: 1px solid var(--line); border-radius: 14px; background: var(--tableBg); }
table { width: 100%; min-width: 880px; border-collapse: collapse; font-size: 14px; }
thead tr { text-align: left; color: var(--muted); font-size: 13px; }
th { padding: 14px 12px; font-weight: 500; border-bottom: 1px solid var(--line); }
td { padding: 14px 12px; border-bottom: 1px solid var(--rowLine); }
th.first, td.first, th.last, td.last { padding: 14px 18px; }
tbody tr:hover { background: var(--rowHover); }
.who { display: flex; align-items: center; gap: 12px; }
.ini { width: 36px; height: 36px; flex-shrink: 0; border-radius: 50%; background: var(--soft); color: var(--primary); display: flex;
  align-items: center; justify-content: center; font-weight: 700; font-size: 13px; }
.name { display: block; font-weight: 600; color: var(--ink); text-decoration: none; }
.name:hover { color: var(--linkHover); }
.email { display: block; font-size: 12px; color: var(--muted); }
.block { display: block; }
.week { font-size: 12px; color: var(--muted); }
.task { display: inline-flex; align-items: center; gap: 8px; }
.dot { width: 8px; height: 8px; border-radius: 50%; flex-shrink: 0; }
.activity { color: var(--ink2); }
.act { text-align: right; }
.action { display: inline-flex; align-items: center; height: 38px; padding: 0 16px; border-radius: 999px; text-decoration: none; font-size: 13px;
  font-weight: 600; white-space: nowrap; border: 1px solid var(--field); color: var(--ink); }
.action.primary { border: 0; background: var(--primary); color: var(--onPrimary); }
.empty { margin: 0; padding: 32px; text-align: center; color: var(--muted); }
@media (max-width: 879.98px) { h1 { font-size: 38px; } }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/dashboard/dashboard.component.spec.ts"`
Expected: PASS (5 test).

- [x] **Step 5: Rail — mục con nhóm việc có số đếm (spec đỏ trước)**

Thêm vào cuối `describe` trong `frontend/projects/admin/src/app/shell/admin-shell.component.spec.ts` (thêm import `import { DashboardGroupsStore } from '../dashboard/dashboard-groups.store';`):

```ts
  // @BR-f08-dashboard-tien-do-014 @BR-f08-dashboard-tien-do-015: mục con dưới Dashboard theo prototype — nhãn, số đếm, link ?nhom=, mục đang chọn
  it('shows the task groups with their counts under Dashboard once the dashboard has loaded', async () => {
    const { fixture, el } = setup([{ path: 'dashboard', component: BlankPage }]);
    TestBed.inject(DashboardGroupsStore).groups.set([
      { key: 'all', count: 10 }, { key: 'review', count: 3 }, { key: 'overdue', count: 1 }, { key: 'missing', count: 2 },
      { key: 'ending', count: 2 }, { key: 'noNext', count: 1 }, { key: 'pending', count: 2 },
    ]);
    await TestBed.inject(Router).navigateByUrl('/dashboard?nhom=review');
    await fixture.whenStable();
    fixture.detectChanges();

    const subs = [...el.querySelectorAll('.subnav a.sub')];
    expect(subs.map((a) => [a.childNodes[0].textContent?.trim(), a.querySelector('.cnt')?.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['Tất cả', '10', '/dashboard'],
      ['Review chờ xem', '3', '/dashboard?nhom=review'],
      ['Phase quá hạn', '1', '/dashboard?nhom=overdue'],
      ['Thiếu log, check-in', '2', '/dashboard?nhom=missing'],
      ['Sắp hết phase', '2', '/dashboard?nhom=ending'],
      ['Chưa có phase sau', '1', '/dashboard?nhom=noNext'],
      ['Chờ kích hoạt', '2', '/dashboard?nhom=pending'],
    ]);
    expect(el.querySelector('.subnav a.sub[aria-current="page"]')?.childNodes[0].textContent?.trim()).toBe('Review chờ xem');
    expect(el.querySelector('.subnav .cnt.hot')?.textContent?.trim()).toBe('3');
  });
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/shell/admin-shell.component.spec.ts"`
Expected: FAIL — test mới không tìm thấy `.subnav a.sub`.

Sửa `frontend/projects/admin/src/app/shell/admin-shell.component.ts`:

1. Thêm import:
```ts
import { DashboardGroupsStore } from '../dashboard/dashboard-groups.store';
import { GROUPS, asGroup } from '../dashboard/dashboard.models';
```
2. Trong template, ngay sau thẻ `</a>` của link Dashboard (dòng `stroke-linecap="round" stroke-linejoin="round" [innerHTML]="homeIcon"></svg>Dashboard</a>`), chèn:
```html
          @if (groups(); as list) {
            <!-- Nhóm việc — nguyên văn subnav của prototype Admin-Dashboard (@BR-f08-dashboard-tien-do-014) -->
            <div class="subnav">
              @for (g of list; track g.key) {
                <a class="sub" routerLink="/dashboard" [queryParams]="g.key === 'all' ? {} : { nhom: g.key }"
                   [attr.aria-current]="currentGroup() === g.key ? 'page' : null">{{ groupLabel(g.key) }}<span class="cnt" [class.hot]="g.key === 'review'">{{ g.count }}</span></a>
              }
            </div>
          }
```
3. Thêm vào `styles` (sau dòng `nav a.sub { … }`):
```scss
    /* Subnav nhóm việc — nguyên văn prototype Admin-Dashboard (.sub màu #C9A9B8 = --coverMuted; mục chọn đậm 600) */
    .subnav { display: flex; flex-direction: column; gap: 1px; margin: 2px 0 8px 21px; padding-left: 10px; border-left: 1px solid rgba(255, 255, 255, .14); }
    .subnav a.sub { padding: 7px 10px 7px 12px; color: var(--coverMuted) !important; }
    .subnav a.sub[aria-current="page"] { color: var(--onPrimary) !important; font-weight: 600; }
    .cnt { margin-left: auto; min-width: 22px; text-align: center; border-radius: 999px; padding: 1px 7px; font-size: 11.5px; font-weight: 700;
      background: rgba(255, 255, 255, .1); }
    .cnt.hot { background: var(--primary); color: var(--onPrimary); }
```
4. Thêm vào lớp `AdminShellComponent`:
```ts
  private readonly groupStore = inject(DashboardGroupsStore);
  protected readonly groups = this.groupStore.groups;
  /** Nhóm đang chọn khi ở /dashboard (`?nhom=`); ở trang khác → không mục con nào được chọn. */
  protected readonly currentGroup = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => e.urlAfterRedirects),
      startWith(this.router.url),
      map((url) => {
        const parsed = this.router.parseUrl(url);
        return parsed.root.children['primary']?.segments[0]?.path === 'dashboard' ? asGroup(parsed.queryParams['nhom'] ?? null) : null;
      }),
    ),
    { initialValue: null },
  );

  protected groupLabel(key: string): string {
    return GROUPS.find((g) => g.key === key)?.label ?? key;
  }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/shell/admin-shell.component.spec.ts"`
Expected: PASS (mọi test cũ + test mới).

- [x] **Step 6: Route `/dashboard` → `DashboardComponent`, xoá danh sách tạm**

Trong `frontend/projects/admin/src/app/app.routes.ts`, thay khối route `dashboard`:

```ts
      {
        path: 'dashboard',
        loadComponent: () => import('./students/student-list.component').then((m) => m.StudentListComponent),
        title: 'Học viên — Khu vực coach',
      },
```

bằng:

```ts
      // F08: AD02 Dashboard việc cần xử lý (prototype Admin-Dashboard) — trang đích
      {
        path: 'dashboard',
        loadComponent: () => import('./dashboard/dashboard.component').then((m) => m.DashboardComponent),
        title: 'Dashboard — Khu vực coach',
      },
```

và sửa comment đầu file thành `// @ADR-f02-ho-so-hoc-vien-008: route tiếng Việt; dashboard (F08) là trang đích thay trang-chu`.

```bash
git rm frontend/projects/admin/src/app/students/student-list.component.ts frontend/projects/admin/src/app/students/student-list.component.spec.ts
```

Các bước e2e @web chờ heading "Học viên" sau khi đăng nhập (trang đích `/dashboard`) — 7 chỗ: `login.steps.ts:18`, `session.steps.ts:9, 42, 58, 89`, `student-profile.steps.ts:14, 48`. Đổi tất cả sang H1 mới (ô `getByLabel('Tìm học viên')` và link tên học viên vẫn khớp template mới):

```bash
sed -i "s/getByRole('heading', { name: 'Học viên', exact: true })/getByRole('heading', { name: 'Việc cần xử lý', exact: true })/" frontend/e2e/steps/login.steps.ts frontend/e2e/steps/session.steps.ts frontend/e2e/steps/student-profile.steps.ts
grep -rn "name: 'Học viên'" frontend/e2e   # Expected: không còn kết quả
```

- [x] **Step 7: Chạy toàn bộ test admin, kiểm kiểu, build**

```bash
cd frontend && npx ng test admin --watch=false && npx tsc -p projects/admin/tsconfig.app.json --noEmit && npx ng build admin
```
Expected: mọi spec PASS, tsc không lỗi, build thành công.

- [x] **Step 8: So giao diện với prototype ở 390px và ≥ 1280px**

Chạy `docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait`, đăng nhập `http://localhost:4200`, mở `/dashboard` cạnh `docs/duobexiuuu-coaching-design.html#Admin-Dashboard` ở 1280px và 390px. Kiểm: dòng ngày 14px muted; H1 48px (38px dưới 880px); nút "Tạo hồ sơ học viên" 48px Barlow 20px; ô tìm 48px bo 14px; hai select 48px; bảng min-width 880px cuộn ngang trên 390px; avatar 36px; badge trạng thái; chấm 8px; nút thao tác 38px (review nền primary); subnav rail đúng khoảng cách, số đếm 11.5px, "Review chờ xem" nền primary. Dừng compose sau khi kiểm (máy ít RAM).

- [x] **Step 9: Commit**

```bash
git add frontend/projects/admin/src/app/dashboard frontend/projects/admin/src/app/shell frontend/projects/admin/src/app/app.routes.ts frontend/e2e/steps/login.steps.ts frontend/e2e/steps/student-profile.steps.ts frontend/e2e/steps/session.steps.ts
git commit -m "$(cat <<'EOF'
feat(admin-web): F08 T7 màn Dashboard việc cần xử lý (Admin-Dashboard), nhóm việc ở rail

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---
### Task 8: [UI] Tab hồ sơ `/hoc-vien/:id` (`AdHoSo`) — Tổng quan / So sánh phase / Tài khoản

**Screen (tech-design §3 "Thiết kế giao diện (UI)"):** **Hồ sơ** `/hoc-vien/:id` (`AdHoSo`) — dãy tab "Tổng quan / So sánh phase / Tài khoản". Tab **Tổng quan**: bố cục hiện tại + khối "Chỉ tiêu và thực tế {phase}" (mặc định phase đang chạy, không có thì phase gần nhất; chọn phase khác từ danh sách phase) + khối "Hoạt động gần đây". Tab **So sánh phase**: bảng "So sánh {phase trước} và {phase}". Tab **Tài khoản**: khối tài khoản hiện có. Kiểm ở 390px và ≥ 1280px.

**Files:**
- Modify: `frontend/projects/admin/src/app/students/student.models.ts`, `frontend/projects/admin/src/app/students/students.api.ts`
- Create: `frontend/projects/admin/src/app/students/{progress-format.ts, progress-format.spec.ts, phase-progress.component.ts, phase-progress.component.spec.ts, phase-compare.component.ts, phase-compare.component.spec.ts, student-activities.component.ts, student-activities.component.spec.ts, testing/progress.fixtures.ts}`
- Modify: `frontend/projects/admin/src/app/students/student-profile.component.{ts,html,scss,spec.ts}`

**Interfaces:**
- Consumes: Task 5/6 — `GET /api/admin/students/{id}/phases/{phaseId}/progress` (`PhaseProgressDto`), `GET /api/admin/students/{id}/activities?take=` (`ActivityDto[]`); có sẵn — `PlansApi.listPhases`, `PhaseListItem`, `PhaseStatus`, `TargetModel`, `formatTarget` (`plans/target-text.ts`), `formatVnDayTime`, `formatVnDay` (`students/format.ts`), `AccountCardComponent`, `AccountEventType`.
- Produces:
  ```ts
  // students/student.models.ts (thêm)
  export type MetricCode = 'weight' | 'steps' | 'sleep' | 'trainingAdherence' | 'dietAdherence' | 'waist';
  export interface SessionCount, ProgressMetric, ExerciseVolume, ProgressWeek, PhaseSummary, ComparisonRow, PhaseProgress, Activity; export type ActivityKind;
  // students/students.api.ts (thêm)
  progress(id: string, phaseId: string): Observable<PhaseProgress>;
  activities(id: string, take?: number): Observable<Activity[]>;
  // students/progress-format.ts
  export const METRIC_ORDER: readonly MetricCode[]; export const METRIC_LABEL: Record<MetricCode, string>;
  export function metricValue(code: MetricCode, value: number | null): string;   export function metricTarget(m: ProgressMetric): string;
  export function changeText(change: number | null, unit: ComparisonRow['unit']): string;   export function ratio(s: SessionCount): string;
  export function perWeek(s: SessionCount, weeks: number): string;   export function volumeKg(kg: number | null): string;
  export function activityText(a: Activity): string;   export function lowerFirst(text: string): string;
  // components: <app-phase-progress [progress] [phases] (selected)>, <app-phase-compare [progress]>, <app-student-activities [studentId]>
  ```

**Lệch / Giả định (UI):**
- Bảng "Chỉ tiêu và thực tế": cột "Chỉ tiêu" lấy theo tuần cuối đã bắt đầu (prototype một cột chỉ tiêu); mỗi ô check-in có thêm dòng nhỏ "n/m ngày" (BR-020 yêu cầu số ngày; prototype chưa có — *suy ra*, 12px `var(--muted)`); dòng "Buổi tập" hiện số buổi hoàn thành mỗi tuần, chỉ tiêu "{dự kiến} buổi/tuần", cột phase trước = trung bình buổi hoàn thành / tuần ("4,8" như prototype).
- Ô chọn phase (chỉ phase Đang chạy / Đã kết thúc) đặt cạnh tiêu đề khối khi học viên có từ hai phase như vậy *(suy ra)*.
- Hoạt động gần đây không có nút "Mở review" / "Xem nhật ký" (màn F09/F12 chưa có) *(suy ra)*; rỗng → "Chưa có hoạt động".
- Cột "Thay đổi" giữ màu `var(--ok)` đậm 600 của prototype nhưng không có câu đánh giá (bỏ "Giữ ổn định" — spec §5); dòng buổi hoàn thành hiện "19/20 → 9/10".
- Phase đầu tiên → "{phase} là phase đầu tiên, chưa có phase trước để so sánh." *(suy ra)*.

- [ ] **Step 1: Model + API + format (spec đỏ trước)**

`frontend/projects/admin/src/app/students/progress-format.spec.ts`:

```ts
import { describe, expect, it } from 'vitest';
import { activityText, changeText, metricTarget, metricValue, perWeek, ratio, volumeKg } from './progress-format';
import { Activity } from './student.models';

const activity = (extra: Partial<Activity>): Activity => ({
  at: '2026-11-23T07:30:00+07:00', kind: 'reviewSubmitted', actor: 'student', week: null, date: null, session: null, sessionStatus: null,
  phaseName: null, action: null, label: null, to: null, accountEvent: null, ...extra,
});

describe('progress-format', () => {
  // @BR-f08-dashboard-tien-do-020: số kiểu Việt, không có giá trị → "—"
  it('formats metric values the Vietnamese way', () => {
    expect(metricValue('weight', 72.7)).toBe('72,7 kg');
    expect(metricValue('weight', 72)).toBe('72 kg');
    expect(metricValue('steps', 6666.67)).toBe('6.667');
    expect(metricValue('sleep', 7)).toBe('7 giờ');
    expect(metricValue('dietAdherence', 8.2)).toBe('8,2');
    expect(metricValue('sleep', null)).toBe('—');
  });

  // @BR-f08-dashboard-tien-do-024: cân nặng nguyên văn, bước theo khoảng, tuân thủ "—"
  it('shows the target as the coach wrote it', () => {
    expect(metricTarget({ code: 'weight', target: null, targetText: 'Giảm 0,2–0,4 kg/tuần', average: 72.7, days: 5 })).toBe('Giảm 0,2–0,4 kg/tuần');
    expect(metricTarget({ code: 'steps', target: { kind: 'Range', from: 10000, to: 12000 }, targetText: null, average: 9620, days: 5 }))
      .toBe('10.000–12.000');
    expect(metricTarget({ code: 'sleep', target: { kind: 'AtLeast', from: 7, to: null }, targetText: null, average: null, days: 0 })).toBe('Từ 7 giờ');
    expect(metricTarget({ code: 'dietAdherence', target: null, targetText: null, average: 8.2, days: 5 })).toBe('—');
  });

  // @BR-f08-dashboard-tien-do-027: chênh lệch kèm đơn vị, % volume, hai tỉ lệ
  it('formats the changes between two phases', () => {
    expect(changeText(-0.8, 'kg')).toBe('−0,8 kg');
    expect(changeText(830, 'steps')).toBe('+830');
    expect(changeText(10.7, '%')).toBe('+10,7%');
    expect(changeText(0.2, 'hours')).toBe('+0,2 giờ');
    expect(changeText(null, 'kg')).toBe('—');
    expect(ratio({ planned: 20, completed: 19 })).toBe('19/20');
    expect(perWeek({ planned: 20, completed: 19 }, 4)).toBe('4,8');
    expect(volumeKg(1480)).toBe('1.480 kg');
  });

  // @BR-f08-dashboard-tien-do-028
  it('turns activities into sentences', () => {
    expect(activityText(activity({ kind: 'reviewSubmitted', week: 2 }))).toBe('Nộp review tuần 2');
    expect(activityText(activity({ kind: 'reviewResponded', actor: 'coach', week: 1 }))).toBe('Coach phản hồi review tuần 1');
    expect(activityText(activity({ kind: 'checkIn', date: '2026-11-23' }))).toBe('Check-in ngày 23/11');
    expect(activityText(activity({ kind: 'sessionLogged', session: 'Push 2', sessionStatus: 'Draft' }))).toBe('Lưu dở buổi Push 2');
    expect(activityText(activity({ kind: 'sessionLogged', session: 'Pull 2', sessionStatus: 'Completed' }))).toBe('Hoàn thành buổi Pull 2');
    expect(activityText(activity({ kind: 'phase', actor: 'system', phaseName: 'Phase 2', action: 'phase.activated', to: 'Running' })))
      .toBe('Phase 2 bắt đầu chạy');
    expect(activityText(activity({ kind: 'phase', actor: 'coach', phaseName: 'Phase 1', action: 'phase.ended', label: 'Kết thúc phase' })))
      .toBe('Kết thúc phase Phase 1');
    expect(activityText(activity({ kind: 'account', actor: 'coach', accountEvent: 'CredentialsSent' }))).toBe('Gửi thông tin đăng nhập');
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/students/progress-format.spec.ts"`
Expected: FAIL — `Failed to resolve import "./progress-format"`.

Thêm vào cuối `frontend/projects/admin/src/app/students/student.models.ts` (thêm `import { PhaseStatus, TargetModel } from '../plans/plan.models';` ở đầu file):

```ts

// ── F08 tiến độ phase + hoạt động gần đây (@ADR-f08-dashboard-tien-do-005, @BR-f08-dashboard-tien-do-028) ─────────────────────

export type MetricCode = 'weight' | 'steps' | 'sleep' | 'trainingAdherence' | 'dietAdherence' | 'waist';

export interface SessionCount { planned: number; completed: number; }

/** `target`: chỉ tiêu bước / ngủ; `targetText`: chỉ tiêu cân nặng nguyên văn; cả hai null = "—". `average` null = không có ngày nào có giá trị. */
export interface ProgressMetric { code: MetricCode; target: TargetModel | null; targetText: string | null; average: number | null; days: number; }

export interface ExerciseVolume { exerciseId: string; name: string; kg: number; }

export interface ProgressWeek {
  number: number;
  from: string;
  to: string;
  partial: boolean;
  daysPassed: number;
  sessions: SessionCount;
  metrics: ProgressMetric[];
  volume: ExerciseVolume[];
}

export interface PhaseSummary {
  id: string;
  name: string;
  weeks: number;
  startedWeeks: number;
  daysPassed: number;
  sessions: SessionCount;
  averages: ProgressMetric[];
  volumePerWeek: ExerciseVolume[];
}

export interface ComparisonRow {
  code: MetricCode | 'volume';
  exerciseId: string | null;
  name: string | null;
  previous: number | null;
  current: number | null;
  change: number | null;
  unit: 'kg' | 'steps' | 'hours' | 'cm' | '%' | null;
}

/** GET /api/admin/students/{id}/phases/{phaseId}/progress. */
export interface PhaseProgress {
  phase: { id: string; name: string; status: PhaseStatus; startDate: string; endDate: string; endedOn: string | null; weeks: number };
  weeks: ProgressWeek[];
  summary: PhaseSummary;
  previous: PhaseSummary | null;
  comparison: ComparisonRow[];
}

export type ActivityKind = 'reviewSubmitted' | 'reviewResponded' | 'reviewMoreInfo' | 'checkIn' | 'sessionLogged' | 'phase' | 'account';

/** GET /api/admin/students/{id}/activities — mới nhất trước, `at` theo giờ Việt Nam. */
export interface Activity {
  at: string;
  kind: ActivityKind;
  actor: 'student' | 'coach' | 'system';
  week: number | null;
  date: string | null;
  session: string | null;
  sessionStatus: 'Draft' | 'Completed' | 'Skipped' | null;
  phaseName: string | null;
  action: string | null;
  label: string | null;
  to: string | null;
  accountEvent: AccountEventType | null;
}
```

Thêm vào lớp `StudentsApi` (`frontend/projects/admin/src/app/students/students.api.ts`; bổ sung `Activity, PhaseProgress` vào import từ `./student.models`):

```ts
  /** F08: chỉ tiêu và thực tế của một phase, phase liền trước và thay đổi (@ADR-f08-dashboard-tien-do-005). */
  progress(id: string, phaseId: string): Observable<PhaseProgress> {
    return this.http.get<PhaseProgress>(this.url(`/${id}/phases/${phaseId}/progress`));
  }

  /** F08: hoạt động gần đây, mới nhất trước (@BR-f08-dashboard-tien-do-028). */
  activities(id: string, take = 20): Observable<Activity[]> {
    return this.http.get<Activity[]>(this.url(`/${id}/activities`), { params: { take } });
  }
```

`frontend/projects/admin/src/app/students/progress-format.ts`:

```ts
import { formatTarget } from '../plans/target-text';
import { Activity, ComparisonRow, MetricCode, ProgressMetric, SessionCount } from './student.models';

/** NFR-f08-dashboard-tien-do-004: frontend chỉ định dạng số do API tính — không tính lại trung bình / volume. */
const ONE = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 1 });
const WHOLE = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 });

export const METRIC_ORDER: readonly MetricCode[] = ['weight', 'steps', 'sleep', 'trainingAdherence', 'dietAdherence', 'waist'];

/** Nhãn dòng — nguyên văn prototype AdHoSo ("Cân nặng TB", "Bước TB", "Ngủ TB", "Tuân thủ ăn"); tuân thủ tập / vòng eo suy ra. */
export const METRIC_LABEL: Record<MetricCode, string> = {
  weight: 'Cân nặng TB',
  steps: 'Bước TB',
  sleep: 'Ngủ TB',
  trainingAdherence: 'Tuân thủ tập',
  dietAdherence: 'Tuân thủ ăn',
  waist: 'Vòng eo TB',
};

export const lowerFirst = (text: string): string => (text ? text[0].toLowerCase() + text.slice(1) : text);

/** @BR-f08-dashboard-tien-do-020: "72,7 kg", "9.620", "7 giờ", "8,2"; không có giá trị → "—". */
export function metricValue(code: MetricCode, value: number | null): string {
  if (value === null) return '—';
  switch (code) {
    case 'weight':
      return `${ONE.format(value)} kg`;
    case 'steps':
      return WHOLE.format(value);
    case 'sleep':
      return `${ONE.format(value)} giờ`;
    case 'waist':
      return `${ONE.format(value)} cm`;
    default:
      return ONE.format(value);
  }
}

/** @BR-f08-dashboard-tien-do-024: chữ cân nặng nguyên văn; bước / ngủ theo mẫu ô chỉ tiêu; không có → "—". */
export function metricTarget(m: ProgressMetric): string {
  if (m.targetText) return m.targetText;
  if (!m.target) return '—';
  return formatTarget(m.code === 'steps' ? 'steps' : 'sleep', m.target);
}

/** @BR-f08-dashboard-tien-do-027: "+830", "−0,8 kg", "+10,7%" (dấu trừ U+2212); không có → "—". Không nhãn đánh giá. */
export function changeText(change: number | null, unit: ComparisonRow['unit']): string {
  if (change === null) return '—';
  const sign = change < 0 ? '−' : '+';
  const number = (unit === 'steps' ? WHOLE : ONE).format(Math.abs(change));
  const suffix = unit === 'kg' ? ' kg' : unit === 'hours' ? ' giờ' : unit === 'cm' ? ' cm' : unit === '%' ? '%' : '';
  return `${sign}${number}${suffix}`;
}

/** @BR-f08-dashboard-tien-do-018 @BR-f08-dashboard-tien-do-019: "9/10". */
export function ratio(s: SessionCount): string {
  return `${s.completed}/${s.planned}`;
}

/** Buổi hoàn thành trung bình mỗi tuần của phase trước ("4,8" như prototype). */
export function perWeek(s: SessionCount, weeks: number): string {
  return weeks > 0 ? ONE.format(s.completed / weeks) : '—';
}

export function volumeKg(kg: number | null): string {
  return kg === null ? '—' : `${ONE.format(kg)} kg`;
}

const dayMonth = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;

/** @BR-f08-dashboard-tien-do-028: câu một hoạt động (học viên, coach, hệ thống). */
export function activityText(a: Activity): string {
  switch (a.kind) {
    case 'reviewSubmitted':
      return `Nộp review tuần ${a.week}`;
    case 'reviewResponded':
      return `Coach phản hồi review tuần ${a.week}`;
    case 'reviewMoreInfo':
      return `Coach yêu cầu bổ sung review tuần ${a.week}`;
    case 'checkIn':
      return `Check-in ngày ${dayMonth(a.date!)}`;
    case 'sessionLogged':
      return a.sessionStatus === 'Completed' ? `Hoàn thành buổi ${a.session}`
        : a.sessionStatus === 'Skipped' ? `Bỏ buổi ${a.session}` : `Lưu dở buổi ${a.session}`;
    case 'phase':
      return a.action === 'phase.activated' || (a.action === 'phase.published' && a.to === 'Running')
        ? `${a.phaseName} bắt đầu chạy`
        : `${a.label} ${a.phaseName}`;
    case 'account':
      switch (a.accountEvent) {
        case 'CredentialsSent':
          return 'Gửi thông tin đăng nhập';
        case 'CredentialsResent':
          return 'Gửi lại thông tin đăng nhập';
        case 'EmailChanged':
          return 'Sửa email đăng nhập';
        case 'ResetLinkSent':
          return 'Gửi link đặt lại mật khẩu';
        default:
          return 'Học viên kích hoạt tài khoản';
      }
  }
}
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/students/progress-format.spec.ts"`
Expected: PASS (4 test).

- [ ] **Step 2: Spec ba component (đỏ)**

`frontend/projects/admin/src/app/students/testing/progress.fixtures.ts` (dữ liệu dùng chung cho spec — không import vào code chạy):

```ts
import { PhaseProgress, ProgressMetric } from '../student.models';

const metric = (code: ProgressMetric['code'], average: number | null, days: number, extra: Partial<ProgressMetric> = {}): ProgressMetric =>
  ({ code, target: null, targetText: null, average, days, ...extra });

/** Phase 2 đang chạy tuần 2/4, phase liền trước Phase 1 (19/20 buổi). */
export const PROGRESS: PhaseProgress = {
  phase: { id: 'p2', name: 'Phase 2', status: 'Running', startDate: '2026-11-10', endDate: '2026-12-07', endedOn: null, weeks: 4 },
  weeks: [
    { number: 1, from: '2026-11-10', to: '2026-11-16', partial: false, daysPassed: 7, sessions: { planned: 5, completed: 5 },
      metrics: [metric('weight', 72.7, 5, { targetText: 'Giảm 0,2–0,4 kg/tuần' }), metric('steps', 9620, 5, { target: { kind: 'Range', from: 10000, to: 12000 } }),
        metric('dietAdherence', 8.2, 5)], volume: [] },
    { number: 2, from: '2026-11-17', to: '2026-11-23', partial: true, daysPassed: 7, sessions: { planned: 5, completed: 4 },
      metrics: [metric('weight', 72.4, 6, { targetText: 'Giảm 0,2–0,4 kg/tuần' }), metric('steps', null, 0, { target: { kind: 'Range', from: 10000, to: 12000 } }),
        metric('dietAdherence', 7.9, 6)], volume: [] },
  ],
  summary: { id: 'p2', name: 'Phase 2', weeks: 4, startedWeeks: 2, daysPassed: 14, sessions: { planned: 10, completed: 9 },
    averages: [metric('weight', 72.6, 11), metric('steps', 10230, 5), metric('dietAdherence', 8, 11)], volumePerWeek: [] },
  previous: { id: 'p1', name: 'Phase 1', weeks: 4, startedWeeks: 4, daysPassed: 28, sessions: { planned: 20, completed: 19 },
    averages: [metric('weight', 73.4, 20), metric('steps', 9400, 20), metric('dietAdherence', 8, 20)], volumePerWeek: [] },
  comparison: [],
};
```

`frontend/projects/admin/src/app/students/phase-progress.component.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { PhaseListItem } from '../plans/plan.models';
import { PhaseProgressComponent } from './phase-progress.component';
import { PhaseProgress } from './student.models';
import { PROGRESS } from './testing/progress.fixtures';

const PHASES: PhaseListItem[] = [
  { id: 'p1', name: 'Phase 1', startDate: '2026-10-13', endDate: '2026-11-09', weeks: 4, status: 'Ended', endedOn: '2026-11-09' },
  { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Running', endedOn: null },
];

describe('PhaseProgressComponent', () => {
  function setup(progress: PhaseProgress = PROGRESS, phases: PhaseListItem[] = PHASES) {
    const fixture = TestBed.createComponent(PhaseProgressComponent);
    fixture.componentRef.setInput('progress', progress);
    fixture.componentRef.setInput('phases', phases);
    fixture.detectChanges();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  const cells = (tr: Element) => [...tr.children].map((c) => c.textContent?.trim().replace(/\s+/g, ' '));

  // @BR-f08-dashboard-tien-do-023 @BR-f08-dashboard-tien-do-020 @BR-f08-dashboard-tien-do-024: mỗi tuần đã bắt đầu, chỉ tiêu, trung bình + số ngày, TB phase trước
  it('shows a column per started week, the target and the previous phase average', () => {
    const { el } = setup();

    expect(el.querySelector('h2')?.textContent?.trim()).toBe('Chỉ tiêu và thực tế phase 2');
    expect(cells(el.querySelector('thead tr')!)).toEqual(['Chỉ số', 'Chỉ tiêu', 'Tuần 1', 'Tuần 2', 'TB phase 1']);
    expect(el.querySelector('thead th.now')?.textContent?.trim()).toBe('Tuần 2');
    const rows = [...el.querySelectorAll('tbody tr')].map(cells);
    expect(rows[0]).toEqual(['Buổi tập', '5 buổi/tuần', '5', '4', '4,8']);
    expect(rows[1]).toEqual(['Cân nặng TB', 'Giảm 0,2–0,4 kg/tuần', '72,7 kg 5/7 ngày', '72,4 kg 6/7 ngày', '73,4 kg']);
    expect(rows[2]).toEqual(['Bước TB', '10.000–12.000', '9.620 5/7 ngày', '— 0/7 ngày', '9.400']);
    expect(rows[3]).toEqual(['Tuân thủ ăn', '—', '8,2 5/7 ngày', '7,9 6/7 ngày', '8']);
  });

  it('lets the coach pick another running or ended phase', () => {
    const { fixture, el } = setup();
    const picked: string[] = [];
    fixture.componentInstance.selected.subscribe((id) => picked.push(id));

    const select = el.querySelector('select') as HTMLSelectElement;
    select.value = 'p1';
    select.dispatchEvent(new Event('change'));

    expect(picked).toEqual(['p1']);
  });

  it('says the phase has not started a week yet', () => {
    const { el } = setup({ ...PROGRESS, weeks: [] }, [PHASES[1]]);

    expect(el.textContent).toContain('Phase chưa bắt đầu tuần nào.');
    expect(el.querySelector('select')).toBeNull();
  });
});
```

`frontend/projects/admin/src/app/students/phase-compare.component.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { PhaseCompareComponent } from './phase-compare.component';
import { PhaseProgress } from './student.models';
import { PROGRESS } from './testing/progress.fixtures';

const COMPARED: PhaseProgress = {
  ...PROGRESS,
  comparison: [
    { code: 'weight', exerciseId: null, name: null, previous: 73.4, current: 72.6, change: -0.8, unit: 'kg' },
    { code: 'steps', exerciseId: null, name: null, previous: 9400, current: 10230, change: 830, unit: 'steps' },
    { code: 'sleep', exerciseId: null, name: null, previous: null, current: 7, change: null, unit: 'hours' },
    { code: 'volume', exerciseId: 'e1', name: 'Lat pulldown', previous: 1480, current: 1638, change: 10.7, unit: '%' },
  ],
};

describe('PhaseCompareComponent', () => {
  function setup(progress: PhaseProgress | null) {
    const fixture = TestBed.createComponent(PhaseCompareComponent);
    fixture.componentRef.setInput('progress', progress);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  const rows = (el: HTMLElement) => [...el.querySelectorAll('tbody tr')].map((tr) => [...tr.children].map((c) => c.textContent?.trim()));

  // @BR-f08-dashboard-tien-do-026 @BR-f08-dashboard-tien-do-027: chênh lệch kèm đơn vị, % volume, hai tỉ lệ buổi, không nhãn đánh giá
  it('compares the phase with the previous one without any judgement label', () => {
    const el = setup(COMPARED);

    expect(el.querySelector('h2')?.textContent?.trim()).toBe('So sánh phase 1 và phase 2');
    expect([...el.querySelectorAll('thead th')].map((th) => th.textContent?.trim()))
      .toEqual(['Chỉ số', 'Phase 1 (4 tuần)', 'Phase 2 (2/4 tuần)', 'Thay đổi']);
    expect(rows(el)).toEqual([
      ['Cân nặng TB', '73,4 kg', '72,6 kg', '−0,8 kg'],
      ['Bước TB', '9.400', '10.230', '+830'],
      ['Ngủ TB', '—', '7 giờ', '—'],
      ['Volume Lat pulldown / tuần', '1.480 kg', '1.638 kg', '+10,7%'],
      ['Buổi hoàn thành', '19/20', '9/10', '19/20 → 9/10'],
    ]);
    expect(el.textContent).not.toContain('Giữ ổn định');
  });

  // @BR-f08-dashboard-tien-do-026: phase đầu tiên
  it('says the first phase has nothing to compare with', () => {
    const el = setup({ ...PROGRESS, previous: null });

    expect(el.textContent).toContain('Phase 2 là phase đầu tiên, chưa có phase trước để so sánh.');
    expect(el.querySelector('table')).toBeNull();
  });
});
```

`frontend/projects/admin/src/app/students/student-activities.component.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { StudentActivitiesComponent } from './student-activities.component';
import { Activity } from './student.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

const base: Activity = {
  at: '', kind: 'reviewSubmitted', actor: 'student', week: null, date: null, session: null, sessionStatus: null, phaseName: null, action: null,
  label: null, to: null, accountEvent: null,
};

describe('StudentActivitiesComponent', () => {
  async function setup(items: Activity[]) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(StudentActivitiesComponent);
    fixture.componentRef.setInput('studentId', 's1');
    fixture.detectChanges();
    const request = TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/admin/students/s1/activities');
    expect(request.request.params.get('take')).toBe('20');
    request.flush(items);
    await settle();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  // @BR-f08-dashboard-tien-do-028: học viên, coach, hệ thống — mới nhất trước như server trả
  it('lists student, coach and system activities newest first', async () => {
    const el = await setup([
      { ...base, at: '2026-11-23T07:30:00+07:00', kind: 'reviewSubmitted', week: 2 },
      { ...base, at: '2026-11-17T20:15:00+07:00', kind: 'reviewResponded', actor: 'coach', week: 1 },
      { ...base, at: '2026-11-10T00:00:00+07:00', kind: 'phase', actor: 'system', phaseName: 'Phase 2', action: 'phase.activated', to: 'Running' },
    ]);

    expect([...el.querySelectorAll('li')].map((li) => [li.querySelector('.time')?.textContent?.trim(), li.querySelector('.text')?.textContent?.trim()]))
      .toEqual([
        ['23/11 07:30', 'Nộp review tuần 2'],
        ['17/11 20:15', 'Coach phản hồi review tuần 1'],
        ['10/11 00:00', 'Phase 2 bắt đầu chạy'],
      ]);
    expect(el.querySelector('h2')?.textContent?.trim()).toBe('Hoạt động gần đây');
  });

  it('says there is no activity yet', async () => {
    const el = await setup([]);

    expect(el.textContent).toContain('Chưa có hoạt động');
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/students/phase-*.spec.ts" --include="**/students/student-activities.component.spec.ts"`
Expected: FAIL — các component chưa có.

- [ ] **Step 3: Ba component (giá trị nguyên văn `window.__PAGES__["AdHoSo"]`)**

`frontend/projects/admin/src/app/students/phase-progress.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { PhaseListItem } from '../plans/plan.models';
import { METRIC_LABEL, METRIC_ORDER, lowerFirst, metricTarget, metricValue, perWeek } from './progress-format';
import { MetricCode, PhaseProgress, ProgressMetric, ProgressWeek } from './student.models';

/**
 * Khối "Chỉ tiêu và thực tế {phase}" của tab Tổng quan — nguyên văn section h-ss của prototype AdHoSo (@BR-f08-dashboard-tien-do-023
 * @BR-f08-dashboard-tien-do-024 @BR-f08-dashboard-tien-do-025). Số liệu do API tính (NFR-f08-dashboard-tien-do-004); dòng "n/m ngày" suy ra từ BR-020.
 */
@Component({
  selector: 'app-phase-progress',
  template: `
    <section aria-labelledby="h-ss">
      <div class="head">
        <h2 id="h-ss">Chỉ tiêu và thực tế {{ lower(progress().phase.name) }}</h2>
        @if (phases().length > 1) {
          <label class="pick">Phase
            <select (change)="selected.emit($any($event.target).value)">
              @for (p of phases(); track p.id) {
                <option [value]="p.id" [selected]="p.id === progress().phase.id">{{ p.name }}</option>
              }
            </select>
          </label>
        }
      </div>
      @if (lastWeek(); as last) {
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Chỉ số</th>
                <th scope="col">Chỉ tiêu</th>
                @for (w of progress().weeks; track w.number) {
                  <th scope="col" [class.now]="w.partial">Tuần {{ w.number }}</th>
                }
                @if (progress().previous; as prev) {
                  <th scope="col">TB {{ lower(prev.name) }}</th>
                }
              </tr>
            </thead>
            <tbody>
              <tr>
                <th scope="row">Buổi tập</th>
                <td class="goal">{{ last.sessions.planned }} buổi/tuần</td>
                @for (w of progress().weeks; track w.number) {
                  <td [class.now]="w.partial">{{ w.sessions.completed }}</td>
                }
                @if (progress().previous; as prev) {
                  <td class="goal">{{ perWeek(prev.sessions, prev.startedWeeks) }}</td>
                }
              </tr>
              @for (code of codes(); track code) {
                <tr>
                  <th scope="row">{{ label[code] }}</th>
                  <td class="goal">{{ targetOf(last, code) }}</td>
                  @for (w of progress().weeks; track w.number) {
                    <td [class.now]="w.partial">{{ value(code, metric(w, code)?.average ?? null) }} <span class="days">{{ metric(w, code)?.days ?? 0 }}/{{ w.daysPassed }} ngày</span></td>
                  }
                  @if (progress().previous; as prev) {
                    <td class="goal">{{ value(code, previousAverage(code)) }}</td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <p class="empty">Phase chưa bắt đầu tuần nào.</p>
      }
    </section>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    section { display: flex; flex-direction: column; gap: 10px; }
    .head { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 12px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
    .pick { display: flex; align-items: center; gap: 8px; font-size: 14px; color: var(--muted); }
    select { height: 40px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 12px;
      font: inherit; font-size: 14px; }
    .table-wrap { overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; background: var(--tableBg); }
    table { width: 100%; min-width: 560px; border-collapse: collapse; font-size: 14px; font-variant-numeric: tabular-nums; }
    thead th { padding: 12px 14px; font-weight: 500; font-size: 13px; color: var(--muted); text-align: left; border-bottom: 1px solid var(--line); }
    thead th.now { color: var(--primary); }
    tbody th { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); text-align: left; font-weight: 500; }
    td { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); }
    td.goal { color: var(--ink2); }
    td.now { font-weight: 600; }
    .days { display: block; font-size: 12px; font-weight: 400; color: var(--muted); }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseProgressComponent {
  readonly progress = input.required<PhaseProgress>();
  /** Phase Đang chạy / Đã kết thúc của học viên — chọn phase khác. */
  readonly phases = input<PhaseListItem[]>([]);
  readonly selected = output<string>();

  protected readonly label = METRIC_LABEL;
  protected readonly value = metricValue;
  protected readonly perWeek = perWeek;
  protected readonly lower = lowerFirst;
  protected readonly lastWeek = computed(() => this.progress().weeks.at(-1) ?? null);
  /** @BR-f08-dashboard-tien-do-025: chỉ chỉ số phase theo dõi (hợp mọi tuần, theo thứ tự hiển thị). */
  protected readonly codes = computed(() => {
    const present = new Set(this.progress().weeks.flatMap((w) => w.metrics.map((m) => m.code)));
    return METRIC_ORDER.filter((code) => present.has(code));
  });

  protected metric(week: ProgressWeek, code: MetricCode): ProgressMetric | null {
    return week.metrics.find((m) => m.code === code) ?? null;
  }

  protected targetOf(week: ProgressWeek, code: MetricCode): string {
    const m = this.metric(week, code);
    return m ? metricTarget(m) : '—';
  }

  protected previousAverage(code: MetricCode): number | null {
    return this.progress().previous?.averages.find((m) => m.code === code)?.average ?? null;
  }
}
```

`frontend/projects/admin/src/app/students/phase-compare.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { METRIC_LABEL, changeText, lowerFirst, metricValue, ratio, volumeKg } from './progress-format';
import { ComparisonRow, MetricCode, PhaseProgress } from './student.models';

/**
 * Tab "So sánh phase" — nguyên văn template isSoSanh của prototype AdHoSo (@BR-f08-dashboard-tien-do-026 @BR-f08-dashboard-tien-do-027): chênh lệch
 * tuyệt đối kèm đơn vị, % volume theo bài, hai tỉ lệ buổi hoàn thành; KHÔNG nhãn đánh giá ("Giữ ổn định" bỏ theo spec §5).
 */
@Component({
  selector: 'app-phase-compare',
  template: `
    <section>
      @if (progress(); as p) {
        @if (p.previous; as prev) {
          <h2>So sánh {{ lower(prev.name) }} và {{ lower(p.phase.name) }}</h2>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th scope="col">Chỉ số</th>
                  <th scope="col">{{ prev.name }} ({{ prev.weeks }} tuần)</th>
                  <th scope="col">{{ p.summary.name }} ({{ p.summary.startedWeeks }}/{{ p.summary.weeks }} tuần)</th>
                  <th scope="col">Thay đổi</th>
                </tr>
              </thead>
              <tbody>
                @for (row of metricRows(); track row.code) {
                  <tr>
                    <th scope="row">{{ label[$any(row.code)] }}</th>
                    <td>{{ value($any(row.code), row.previous) }}</td>
                    <td>{{ value($any(row.code), row.current) }}</td>
                    <td class="change">{{ change(row.change, row.unit) }}</td>
                  </tr>
                }
                @for (row of volumeRows(); track row.exerciseId) {
                  <tr>
                    <th scope="row">Volume {{ row.name }} / tuần</th>
                    <td>{{ kg(row.previous) }}</td>
                    <td>{{ kg(row.current) }}</td>
                    <td class="change">{{ change(row.change, row.unit) }}</td>
                  </tr>
                }
                <tr>
                  <th scope="row">Buổi hoàn thành</th>
                  <td>{{ ratio(prev.sessions) }}</td>
                  <td>{{ ratio(p.summary.sessions) }}</td>
                  <td class="change">{{ ratio(prev.sessions) }} → {{ ratio(p.summary.sessions) }}</td>
                </tr>
              </tbody>
            </table>
          </div>
        } @else {
          <h2>So sánh phase</h2>
          <p class="empty">{{ p.phase.name }} là phase đầu tiên, chưa có phase trước để so sánh.</p>
        }
      } @else {
        <h2>So sánh phase</h2>
        <p class="empty">Chưa có phase đang chạy hoặc đã kết thúc để so sánh.</p>
      }
    </section>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    section { display: flex; flex-direction: column; gap: 10px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
    .table-wrap { overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; background: var(--tableBg); }
    table { width: 100%; min-width: 640px; border-collapse: collapse; font-size: 14px; font-variant-numeric: tabular-nums; }
    thead th { padding: 12px 14px; font-weight: 500; font-size: 13px; color: var(--muted); text-align: left; border-bottom: 1px solid var(--line); }
    tbody th { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); text-align: left; font-weight: 500; }
    td { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); }
    td.change { color: var(--ok); font-weight: 600; }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseCompareComponent {
  readonly progress = input.required<PhaseProgress | null>();

  protected readonly label: Record<MetricCode, string> = METRIC_LABEL;
  protected readonly value = metricValue;
  protected readonly change = changeText;
  protected readonly ratio = ratio;
  protected readonly kg = volumeKg;
  protected readonly lower = lowerFirst;
  protected readonly metricRows = computed<ComparisonRow[]>(() => (this.progress()?.comparison ?? []).filter((r) => r.code !== 'volume'));
  protected readonly volumeRows = computed<ComparisonRow[]>(() => (this.progress()?.comparison ?? []).filter((r) => r.code === 'volume'));
}
```

`frontend/projects/admin/src/app/students/student-activities.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { formatVnDayTime } from './format';
import { activityText } from './progress-format';
import { Activity } from './student.models';
import { StudentsApi } from './students.api';

/** Khối "Hoạt động gần đây" của tab Tổng quan — nguyên văn section h-tl của prototype AdHoSo (@BR-f08-dashboard-tien-do-028). */
@Component({
  selector: 'app-student-activities',
  template: `
    <section aria-labelledby="h-tl">
      <h2 id="h-tl">Hoạt động gần đây</h2>
      @if (items(); as list) {
        @if (list.length > 0) {
          <ol>
            @for (a of list; track $index) {
              <li><span class="time">{{ time(a.at) }}</span><span class="text">{{ text(a) }}</span></li>
            }
          </ol>
        } @else {
          <p class="empty">Chưa có hoạt động</p>
        }
      } @else if (failed()) {
        <p class="empty">Không tải được hoạt động gần đây. <button type="button" class="link-btn" (click)="load()">Thử lại</button></p>
      }
    </section>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    section { display: flex; flex-direction: column; gap: 10px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
    ol { margin: 0; padding: 0 0 0 18px; border-left: 2px solid var(--soft); list-style: none; display: flex; flex-direction: column; gap: 12px; }
    li { display: flex; flex-wrap: wrap; gap: 4px 12px; font-size: 14px; }
    .time { width: 110px; color: var(--muted); }
    .text { flex: 1; min-width: 220px; }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
    .link-btn { border: 0; background: transparent; padding: 0; color: var(--primary); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer;
      text-decoration: underline; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StudentActivitiesComponent implements OnInit {
  readonly studentId = input.required<string>();

  private readonly api = inject(StudentsApi);

  protected readonly items = signal<Activity[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly time = formatVnDayTime;
  protected readonly text = activityText;

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    try {
      this.items.set(await firstValueFrom(this.api.activities(this.studentId())));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }
}
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/students/phase-*.spec.ts" --include="**/students/student-activities.component.spec.ts"`
Expected: PASS (7 test).

- [ ] **Step 4: Hồ sơ có tab (spec đỏ trước)**

Trong `frontend/projects/admin/src/app/students/student-profile.component.spec.ts`:

1. Thêm import `import { PROGRESS } from './testing/progress.fixtures';`.
2. Trong ba test `'sends the login details and shows the new account state and history'`, `'shows the server message when the email could not be sent'`, `'shows the activation date and sends a reset link for an activated account'`: ngay sau dòng `const { … } = await setup(…);` thêm hai dòng
```ts
    click('Tài khoản');
    fixture.detectChanges();
```
(ba test này đã lấy `fixture` và `click` từ `setup`; khối tài khoản giờ ở tab "Tài khoản").
3. Thêm hai test vào cuối `describe`:

```ts
  // tech-design UI AdHoSo: tab Tổng quan / So sánh phase / Tài khoản; Tổng quan mặc định có khối chỉ tiêu và thực tế của phase đang chạy
  it('has overview, comparison and account tabs and loads the running phase progress', async () => {
    const phases: PhaseListItem[] = [
      { id: 'p1', name: 'Phase 1', startDate: '2026-10-13', endDate: '2026-11-09', weeks: 4, status: 'Ended', endedOn: '2026-11-09' },
      { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Running', endedOn: null },
    ];
    const { fixture, http, el, click } = await setup(detail(), phases);
    http.expectOne('/api/admin/students/s1/phases/p2/progress').flush(PROGRESS);
    await settle();
    fixture.detectChanges();

    const tabs = [...el.querySelectorAll('[role="tab"]')];
    expect(tabs.map((t) => [t.textContent?.trim(), t.getAttribute('aria-selected')])).toEqual([
      ['Tổng quan', 'true'], ['So sánh phase', 'false'], ['Tài khoản', 'false'],
    ]);
    expect(el.querySelector('app-phase-progress h2')?.textContent?.trim()).toBe('Chỉ tiêu và thực tế phase 2');
    expect(el.querySelector('app-student-activities')).not.toBeNull();
    expect(el.querySelector('app-account-card')).toBeNull();

    click('So sánh phase');
    fixture.detectChanges();
    expect(el.querySelector('app-phase-compare h2')?.textContent?.trim()).toBe('So sánh phase 1 và phase 2');
    expect(el.querySelector('app-phase-progress')).toBeNull();

    click('Tài khoản');
    fixture.detectChanges();
    expect(el.querySelector('app-account-card')).not.toBeNull();
  });

  // tech-design UI: không có phase đang chạy → phase kết thúc gần nhất; chọn phase khác tải lại tiến độ
  it('falls back to the latest ended phase and reloads when another phase is picked', async () => {
    const phases: PhaseListItem[] = [
      { id: 'p1', name: 'Phase 1', startDate: '2026-09-14', endDate: '2026-10-11', weeks: 4, status: 'Ended', endedOn: '2026-10-11' },
      { id: 'p2', name: 'Phase 2', startDate: '2026-10-12', endDate: '2026-11-08', weeks: 4, status: 'Ended', endedOn: '2026-11-08' },
    ];
    const { fixture, http, el } = await setup(detail(), phases);
    http.expectOne('/api/admin/students/s1/phases/p2/progress').flush({ ...PROGRESS, phase: { ...PROGRESS.phase, status: 'Ended' } });
    await settle();
    fixture.detectChanges();

    const select = el.querySelector('app-phase-progress select') as HTMLSelectElement;
    select.value = 'p1';
    select.dispatchEvent(new Event('change'));
    http.expectOne('/api/admin/students/s1/phases/p1/progress').flush({ ...PROGRESS, phase: { ...PROGRESS.phase, id: 'p1', name: 'Phase 1' } });
    await settle();
    fixture.detectChanges();

    expect(el.querySelector('app-phase-progress h2')?.textContent?.trim()).toBe('Chỉ tiêu và thực tế phase 1');
  });
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/students/student-profile.component.spec.ts"`
Expected: FAIL — không có `[role="tab"]`, ba test tài khoản không tìm được nút "Tài khoản".

- [ ] **Step 5: Hồ sơ — tab, khối tiến độ, hoạt động, so sánh, tài khoản**

Trong `frontend/projects/admin/src/app/students/student-profile.component.ts`:

1. Import thêm:
```ts
import { PhaseCompareComponent } from './phase-compare.component';
import { PhaseProgressComponent } from './phase-progress.component';
import { StudentActivitiesComponent } from './student-activities.component';
import { PhaseProgress } from './student.models';
```
(gộp `PhaseProgress` vào dòng import `./student.models` sẵn có).
2. Thêm trên `@Component`:
```ts
type ProfileTab = 'tong' | 'ss' | 'tk';

/** Tab hồ sơ — nguyên văn prototype AdHoSo. */
const TABS: { key: ProfileTab; label: string }[] = [
  { key: 'tong', label: 'Tổng quan' },
  { key: 'ss', label: 'So sánh phase' },
  { key: 'tk', label: 'Tài khoản' },
];

/** Tech-design UI: phase đang chạy, không có thì phase đã kết thúc gần nhất. */
function defaultPhase(list: PhaseListItem[]): PhaseListItem | null {
  return list.find((p) => p.status === 'Running')
    ?? [...list].filter((p) => p.status === 'Ended').sort((a, b) => (b.endedOn ?? b.endDate).localeCompare(a.endedOn ?? a.endDate))[0]
    ?? null;
}
```
3. `imports` của `@Component` thêm `PhaseProgressComponent, PhaseCompareComponent, StudentActivitiesComponent`.
4. Thêm thành viên vào lớp:
```ts
  protected readonly tabs = TABS;
  protected readonly tab = signal<ProfileTab>('tong');
  /** F08: tiến độ của phase đang xem (tab Tổng quan + So sánh phase). */
  protected readonly progress = signal<PhaseProgress | null>(null);
  protected readonly progressFailed = signal(false);
  /** Phase chọn được trong khối tiến độ: Đang chạy / Đã kết thúc. */
  protected readonly progressPhases = computed(() => (this.phases() ?? []).filter((p) => p.status === 'Running' || p.status === 'Ended'));

  protected async selectPhase(phaseId: string): Promise<void> {
    try {
      this.progress.set(await firstValueFrom(this.api.progress(this.id(), phaseId)));
      this.progressFailed.set(false);
    } catch {
      this.progressFailed.set(true);
    }
  }
```
5. Trong `loadPhases()`, thay thân `try` bằng:
```ts
      const list = await firstValueFrom(this.plansApi.listPhases(this.id()));
      this.phases.set(list);
      this.phasesFailed.set(false);
      const first = defaultPhase(list);
      if (first) await this.selectPhase(first.id);
```

Trong `frontend/projects/admin/src/app/students/student-profile.component.html`:

1. Ngay sau khối `@if (conflict()) { … }` (trước `<div class="layout">`) chèn:
```html
  <div role="tablist" aria-label="Phần hồ sơ" class="tabs">
    @for (t of tabs; track t.key) {
      <button type="button" role="tab" class="tab" [attr.aria-selected]="tab() === t.key" (click)="tab.set(t.key)">{{ t.label }}</button>
    }
  </div>
```
2. Bọc toàn bộ `<div class="layout"> … </div>` trong `@if (tab() === 'tong') { … }`.
3. Trong `<div class="main-col">`, ngay sau `</section>` của khối "Chương trình và phase" chèn:
```html
      @if (progress(); as p) {
        <app-phase-progress [progress]="p" [phases]="progressPhases()" (selected)="selectPhase($event)" />
      } @else if (progressFailed()) {
        <p class="small">Không tải được chỉ tiêu và thực tế. <button type="button" class="link-btn" (click)="loadPhases()">Thử lại</button></p>
      }
      <app-student-activities [studentId]="d.id" />
```
4. Trong `<aside>`, xoá dòng `<app-account-card [account]="d.account" />`.
5. Ngay sau `}` đóng của `@if (tab() === 'tong')` chèn:
```html
  @if (tab() === 'ss') {
    <app-phase-compare [progress]="progress()" />
  }
  @if (tab() === 'tk') {
    <div class="account-tab"><app-account-card [account]="d.account" /></div>
  }
```

Thêm vào cuối `frontend/projects/admin/src/app/students/student-profile.component.scss`:

```scss
// Tab hồ sơ — nguyên văn chip() của prototype AdHoSo
.tabs { display: flex; flex-wrap: wrap; gap: 8px; }
.tab { height: 40px; padding: 0 16px; border-radius: 999px; font: inherit; font-size: 14px; cursor: pointer; background: var(--surface);
  color: var(--ink); border: 1px solid var(--field); }
.tab[aria-selected="true"] { background: var(--primary); color: var(--onPrimary); border: 0; font-weight: 600; }
// Tab Tài khoản: section max-width 640px như template isTaiKhoan
.account-tab { max-width: 640px; }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/students/student-profile.component.spec.ts"`
Expected: PASS (mọi test cũ + 2 test mới).

- [ ] **Step 6: Chạy toàn bộ test admin, kiểm kiểu, build**

```bash
cd frontend && npx ng test admin --watch=false && npx tsc -p projects/admin/tsconfig.app.json --noEmit && npx ng build admin
```
Expected: mọi spec PASS, tsc không lỗi, build thành công.

- [ ] **Step 7: So giao diện với prototype ở 390px và ≥ 1280px**

Chạy compose (`docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait`), mở `/hoc-vien/<id>` của một học viên có phase đang chạy cạnh `docs/duobexiuuu-coaching-design.html#AdHoSo`. Kiểm: dãy tab chip 40px bo 999px (tab chọn nền primary, chữ trắng 600); tiêu đề khối Barlow 24px 700; bảng chỉ tiêu min-width 560px (so sánh 640px) cuộn ngang ở 390px; ô tuần hiện tại đậm 600, tiêu đề tuần hiện tại màu primary; cột chỉ tiêu màu ink2; cột "Thay đổi" màu ok 600; danh sách hoạt động viền trái 2px soft, cột giờ 110px; tab Tài khoản rộng tối đa 640px; bố cục Tổng quan cũ không đổi. Dừng compose sau khi kiểm.

- [ ] **Step 8: Truy vết rồi commit**

```bash
bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-07-f08-dashboard-tien-do
git add frontend/projects/admin/src/app/students
git commit -m "$(cat <<'EOF'
feat(admin-web): F08 T8 hồ sơ có tab Tổng quan / So sánh phase / Tài khoản, chỉ tiêu và thực tế, hoạt động gần đây

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

Expected: `trace-coverage` exit 0.

---

## Self-review (to-plan)

1. **Spec coverage:** BR-001…005, 009, 010, 017 → Task 2; BR-006, 007, 008, 016 → Task 3; BR-011…015 → Task 4; BR-018…025, 029 → Task 5; BR-026…028 → Task 6. NFR-001 (truy vấn cố định + đo tay 1000 học viên), NFR-002 (403 / 404 / coach khác), NFR-003 (00:30 giờ VN) → Task 4; NFR-004 (một nguồn) → Task 6. Màn Dashboard → Task 7, tab hồ sơ → Task 8. Ngoài phạm vi spec §5 (HV07, xuất báo cáo, lệnh ghi F12/F09/F11, nhãn đánh giá) không có task.
2. **Placeholder scan:** không có TBD/TODO; mọi bước code có code đầy đủ; bước "thay thân" / "chèn sau dòng" nêu đúng đoạn cần thay.
3. **Type consistency:** `StudentSnapshot` (init) Task 2 → +5 thuộc tính Task 3; `CoachTaskRules.Evaluate/CurrentPhase/NextAfter/PositionOf` giữ chữ ký; `PlannedSchedule.Of/Fixed/LastDayOf/Sessions/DailyMetricsOn/ContentOn` dùng ở Task 3, 5, 6; `PhaseProgressViews.ToDto(Phase, PhaseProgress)` Task 5 → thêm overload 5 tham số Task 6; DTO camelCase khớp `dashboard.models.ts` / `student.models.ts`; `TrackingSeeder`, `DashboardApi`, `ProgressApi` khai ở task đầu tiên dùng, task sau chỉ thêm thành viên.
4. **UI marking:** Task 7 ↔ màn "Dashboard `/dashboard` (`Admin-Dashboard`)", Task 8 ↔ màn "Hồ sơ `/hoc-vien/:id` (`AdHoSo`)" — cả hai có trong tech-design §3 "Thiết kế giao diện (UI)".
5. **Ownership:** `"D:/project/kv-engineering/kv-engineering/hooks/check-plan-ownership" 2026-12-07-f08-dashboard-tien-do` → exit 0 (29 BR + 6 ADR, mỗi id đúng một task).
