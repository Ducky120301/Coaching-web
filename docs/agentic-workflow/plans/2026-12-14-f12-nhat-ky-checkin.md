---
doc-id: 2026-12-14-f12-nhat-ky-checkin
status: ready
---

# F12 — Nhật ký buổi tập và Check-in ngày (web học viên): Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). PO uỷ quyền chốt mọi câu hỏi theo đề xuất (14/12/2026 — spec OQ-01…OQ-14, tech-design OQ-01…OQ-06); plan hiện thực đúng spec + tech-design, không quyết lại.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Học viên ghi từng set (kg, reps), RIR thực tế và ghi chú theo bài, đặt trạng thái buổi Lưu dở / Hoàn thành / Bỏ buổi, xem lần tập trước và volume, check-in mỗi ngày kèm buổi thực tế; trang Hôm nay có "Việc còn thiếu", bước chân thực tế và trạng thái tập theo ngày (BR-f12-nhat-ky-checkin-001→044, NFR-f12-nhat-ky-checkin-001→004).

**Architecture:** Domain: `SessionLog.Start` chụp chỉ tiêu buổi vào `ExerciseLog` (ADR-001), set khoá theo (Slot, SetNumber) và mọi chuyển trạng thái trong aggregate (ADR-002), `TrainingLogPolicy` quyết định tạo/sửa được (ADR-005), `SessionLogHistory` cho lần trước; `CheckIn` thêm giới hạn và ghi chú. Liquibase v0.13.0 thêm `ExerciseLogs`, cột set, `CheckIns.Note`, CHECK tuân thủ. Application/Client: `GetMySessionLog`, `SessionLogWriter` (đọc phase ngoài transaction, trong transaction khoá dòng nhật ký hoặc khoá chương trình khi tạo — ADR-003), các lệnh set/bài/trạng thái, check-in (ADR-006), mở rộng DTO F11 (ADR-007), API theo ngày (ADR-004), DTO riêng (ADR-008). Web client: `/nhat-ky/:ngay`, `/check-in`, phần F12 của Hôm nay, Lịch tập, rail (ADR-009).

**Tech Stack:** .NET 10, EF Core 10, SQL Server 2022, Liquibase, Reqnroll.xUnit, Testcontainers.MsSql · Angular (zoneless, standalone, Signals), Vitest · CucumberJS + Playwright (e2e `@web`).

## Global Constraints

Chép nguyên văn từ CLAUDE.md / spec / tech-design — mọi task ngầm bao gồm mục này.

- Làm trên nhánh `main`, không worktree, không JIRA. Không push. **Không bao giờ commit `.kv/`, `database/tools/`, `docs/FORM…xlsx`, `docs/testing/*`** (chỉ `git add` đúng các path của task). Không sửa docker compose, DB staging.
- Phụ thuộc F11: Task 1–9 cần F11 Task 1–6 đã có trong code (`StudentSchedule`, `StudentPlanReader`, `MyPlanController`, `ISessionMoveRepository`); Task 10 cần F11 Task 5 (`GetMyWeek`); Task 11–13 cần F11 Task 9–10 (shell 4 mục, `plan/my-plan.api.ts`, `plan/plan-format.ts`, `home/`, `schedule/`). Trước mỗi task kiểm file đó tồn tại; thiếu → dừng, báo người điều phối.
- Dependency rule (CLAUDE.md): "`Api → Application → Domain`; `Infrastructure → Application, Domain`. Domain **không** tham chiếu EF Core, ASP.NET hay bất kỳ package hạ tầng nào." Không thêm package mới.
- DDD (CLAUDE.md): "Invariant nằm **trong aggregate** (method có tên nghiệp vụ …). Không set property trực tiếp từ bên ngoài. Không dùng anemic model." · "Chỉ tham chiếu aggregate khác bằng Id." · "Giáo án lưu **bản chụp (snapshot)** bài tập/thực phẩm, không tham chiếu sống tới thư viện."
- Thời gian (CLAUDE.md): "Mọi phép tính ngày/tuần dùng `IClock` theo **giờ Việt Nam (UTC+7)**. DB lưu `DateTimeOffset`/UTC; ngày nghiệp vụ dùng `DateOnly`." · "Tuyệt đối không gọi `DateTime.Now` trong Domain/Application." Domain nhận `DateOnly today`/`DateTimeOffset at`; handler lấy `IClock.Today`/`IClock.UtcNow`; mọi tính toán trong một request dùng cùng một `today`.
- Quy ước spec §1: "'Buổi dự kiến' của một ngày là buổi học viên thấy ở ngày đó trong lịch của phase (đã tính buổi dời, ngày tạm dừng, ngày sau khi phase kết thúc — F11). 'Nhật ký' của một buổi là bản ghi buổi đó ở một trong ba trạng thái Lưu dở, Hoàn thành, Bỏ buổi. 'Set đã ghi' là set đã lưu lên máy chủ." Buổi dự kiến chỉ lấy qua `StudentSchedule.SessionsOn(day)`.
- Bảo mật (CLAUDE.md): "Học viên chỉ truy cập dữ liệu của mình. Kiểm tra ở tầng Application/query (lọc theo `StudentId` từ token), **không** chỉ ẩn trên UI." · "Ghi chú nội bộ của coach không bao giờ có trong DTO của `/api/client`." · `NFR-f12-nhat-ky-checkin-001`: "Học viên chỉ ghi, sửa và xem nhật ký, check-in của chính mình; nhật ký, set, check-in, phase và ngày của học viên khác coi như không tồn tại; tài khoản coach không dùng được chức năng ghi nhật ký, check-in dành cho học viên." · `NFR-f12-nhat-ky-checkin-002`: "Dữ liệu trả cho học viên trong nhật ký và check-in không chứa ghi chú nội bộ của coach (ghi chú hồ sơ học viên, lý do và người sửa phiên bản giáo án, mục tiêu phase tiếp theo)."
- `NFR-f12-nhat-ky-checkin-003`: "Lưu một set phản hồi dưới 300 ms ở p95; các API khác phía học viên p95 dưới 500 ms." · `NFR-f12-nhat-ky-checkin-004`: "Hai thiết bị cùng ghi một buổi không bao giờ tạo hai nhật ký cho một buổi; hai lần lưu cùng một set thì lần lưu sau thắng; các set khác nhau ghi từ hai thiết bị đều được giữ."
- API (tech-design §3, nguyên văn): "Trên `ClientControllerBase` (StudentOnly; coach → 403). Không nhận `studentId`. `{date}` dạng `yyyy-MM-dd`. Ngày không có buổi, phase/nhật ký của học viên khác → 404." Bảy endpoint: `GET /api/client/me/session-logs/{date}`, `PUT …/session-logs/{date}/exercises/{slot}/sets/{setNumber}` `{kg?, reps}`, `DELETE …/session-logs/{date}/exercises/{slot}/sets/{setNumber}`, `PUT …/session-logs/{date}/exercises/{slot}` `{actualRir?, note?}`, `PUT …/session-logs/{date}/status` `{status}`, `GET /api/client/me/check-ins/{date}`, `PUT /api/client/me/check-ins/{date}`.
- Mã lỗi (tech-design §3, nguyên văn): "409 `training_log.coaching_ended` ("Bạn đã kết thúc coaching, không ghi thêm được."), 409 `training_log.phase_not_running` ("Phase không đang chạy, không ghi được buổi mới."), 400 `training_log.future_day` ("Chưa tới ngày này."), 404 `training_log.no_session` ("Ngày này không có buổi tập."), 404 `training_log.exercise_not_found`, 409 `training_log.not_editable` (nhật ký F08 cũ không có bản chụp), 400 `set_log.kg_invalid`, 400 `set_log.reps_invalid`, 400 `set_log.reps_required`, 400 `set_log.too_many` ("Mỗi bài tối đa 10 set."), 400 `exercise_log.rir_invalid`, 400 `exercise_log.note_too_long` (500 ký tự), 409 `session_log.no_sets` ("Buổi chưa có set nào."), 400 `checkin.value_invalid` (kèm tên chỉ số), 400 `checkin.empty` ("Nhập ít nhất một chỉ số."), 400 `checkin.note_too_long` (1000 ký tự)." CLAUDE.md: "Lỗi nghiệp vụ → `DomainException`/Result, map ra `ProblemDetails` (400/404/409). Không trả stack trace."
- Schema (CLAUDE.md): "thêm changeset vào database/changelog/<version>/ (xml + scripts/*.sql + rollback/*.sql), KHÔNG dùng dotnet ef migrations". Bản này: `database/changelog/v0.13.0/` (Task 5). EF config không định nghĩa index/CHECK (Liquibase quản).
- Quy ước code (CLAUDE.md): "Use case theo CQRS nhẹ: `Commands/` và `Queries/`, mỗi use case gồm 1 handler + 1 validator." (validator = kiểm tham số đầu handler) · "Không dùng lazy loading." · Build bật `TreatWarningsAsErrors`.
- Test (CLAUDE.md): "Domain test cho mọi invariant/business rule; integration test cho phân quyền (học viên A không đọc được dữ liệu học viên B, học viên không gọi được `/api/admin`)." Tên test bắt đầu bằng mã (`BR008_…`, `ADR003_…`, `NFR004_…`).
- Annotation truy vết: comment `// @` + id BR/ADR đầy đủ của F12 (vd. `// @BR-f12-nhat-ky-checkin-020`, `// @ADR-f12-nhat-ky-checkin-003`), id NFR không có `@` (vd. `NFR-f12-nhat-ky-checkin-004`), tại code thực thi rule/quyết định và trên test (TS dùng `// @…`). Mỗi id do đúng một task "Owns"; task khác vẫn ghi comment id đó khi chạm.
- Living doc `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature`: KHÔNG đổi câu chữ scenario. Dòng 1 hiện là `@ignore @chua-lam-f12` (tag cả file). Task 6 xoá dòng 1 và thêm `    @ignore @chua-lam-f12` ngay TRÊN dòng tag lane (`    @api` / `    @web` / `    @manual`) của mọi scenario; các task sau gỡ theo tiêu đề bằng hàm `untag` (mục "Lịch tag"). Reqnroll `missingOrPendingStepsOutcome: Error`; binding neo `^…$`, mỗi câu step đúng một binding; trước khi bind, grep `backend/tests/Coaching.Acceptance/Steps` xem câu đã có binding chưa (F11 đã có: `học viên "…" đã đăng nhập`, `hôm nay là "…" theo giờ Việt Nam`, `bây giờ là "…" theo giờ Việt Nam`, `học viên đó có phase "…" đang chạy từ "…", N tuần, thứ X tập "…"…`, `học viên "…" có phase "…" đang chạy từ …`, `phase "…" đã tạm dừng từ "…"`, `học viên đó có trạng thái coaching (Tạm dừng|Đã kết thúc)`, `buổi "…" thứ X "…" đã được dời sang thứ Y "…"`, `học viên xem lịch tuần N của phase "…"`, `học viên đó có ghi chú hồ sơ nội bộ "…"`, `coach "…" đã đăng nhập`, `coach bị từ chối`, `phase đó coi như không tồn tại với học viên "…"`, `học viên đó có phase "…" đã lên lịch bắt đầu "…"`). Cucumber e2e đã lọc `not @ignore`.
  ```bash
  untag() { # $1 = file .feature, $2 = tiêu đề scenario đầy đủ (sau "Scenario: " / "Scenario Outline: ")
    awk -v t="$2" '
      /^    @ignore @chua-lam-f12$/ { held = $0; next }
      held != "" && /^    @(api|web|manual)$/ { lane = $0; next }
      held != "" { title = $0; sub(/^    Scenario( Outline)?: /, "", title); if (title != t) print held; print lane; held = ""; lane = "" }
      { print }' "$1" > "$1.tmp" && mv "$1.tmp" "$1"; }
  ```
- FE (CLAUDE.md): "`docs/duobexiuuu-coaching-design.html` là **nguồn chuẩn duy nhất** về giao diện. Kích thước, màu sắc, font, cỡ chữ, khoảng cách, bo góc, chiều cao control, layout và câu chữ phải **giống prototype**. Không tự "cải tiến", không dùng giá trị mặc định của thư viện UI" · "Không hard-code mã màu trong component. Luôn dùng `var(--…)`." · "**Breakpoint duy nhất: 880px**" · "H1 trang: ≥ 880px lấy **đúng cỡ của từng page trong prototype** …; < 880px dùng **38px**." · "Client, hẹp (< 880px): … Thanh hành động sticky đáy: `margin: 0 -20px -24px; padding: 12px 20px 20px; background: var(--chrome); border-top: 1px solid var(--line)`." · "Lưới 2 cột (rộng): `grid-template-columns: minmax(0,1.25fr) minmax(0,1fr); gap: 28px`. Hẹp: 1 cột, `gap: 20px`." · "Tiếng Việt là ngôn ngữ UI duy nhất ở MVP. Định dạng ngày `dd/MM`, tuần `dd/MM–dd/MM`, số thập phân dùng dấu phẩy (0,3 kg)." · "So sánh trực quan với prototype ở 2 độ rộng **390px** và **≥ 1280px** trước khi coi là xong." · "Accessibility giữ như prototype: `aria-current="page"` cho nav active, `aria-label` cho nav, `aria-hidden` cho icon trang trí." · "Standalone components, Signals, lazy-load theo feature route." Bản trích prototype: `.kv/sdd/f12-prototype-HvNhatKy.txt`, `.kv/sdd/f12-prototype-HvCheckIn.txt`, `.kv/sdd/f11-prototype-HvHomNay.txt`, `.kv/sdd/f11-prototype-HvLich.txt` (`.kv/` không commit — nếu thiếu, trích lại từ `docs/duobexiuuu-coaching-design.html` dòng 211–273, 274–316, 100–145, 146–210). Phần không có trong prototype ghi *(suy ra)* trong comment. Route client tiếng Việt (ADR-f01-p1-tai-khoan-hoc-vien-010).
- Lệnh verify (máy ít RAM — chạy test **từng project một**, dừng docker compose trước khi chạy suite backend):
  - `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
  - FE: `cd frontend && npx ng test client --watch=false --include="**/<thư mục>/<spec>.spec.ts"`; tổng `npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client`.
  - e2e: `cd frontend && npm run e2e -- --name "<tên scenario>"` trên compose (`AUTH_PERMIT_PER_MINUTE=1000` trong `deploy/.env`).
  - Truy vết: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f12-nhat-ky-checkin`.
- Commit message dạng `feat(domain): F12 T<N> …` (Task 1–4), `feat(db): F12 T5 …`, `feat(client): F12 T<N> …` (Task 6–10), `feat(client-web): F12 T<N> …` (Task 11–13), kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
  ```

---

## File Structure

```
backend/src/Coaching.Domain/Tracking/
  SessionLog.cs                    M  Task 1 (Start, OriginDate, Exercises, RecordSet, RemoveSet, SetsOf); M Task 2 (SetActualRir, SetNote, Complete, Skip, Reopen, Progress)
  ExerciseLog.cs                   C  Task 1 (M Task 2: SetActualRir, SetNote, ClearActualRir)
  ActualRir.cs                     C  Task 2
  TrainingLogPolicy.cs             C  Task 3 (TrainingLogCodes, CheckStart, CheckEdit); M Task 4 (CheckCheckIn)
  SessionLogHistory.cs             C  Task 3 (PastSet, PreviousSets, Previous)
  CheckIn.cs                       M  Task 4 (giới hạn, Note, ít nhất một chỉ số)
  ISessionLogRepository.cs         C  Task 5
  ICheckInRepository.cs            C  Task 5
database/changelog/v0.13.0/        C  Task 5 (changelog.xml, 0001-training-log.xml, scripts/0001-training-log.sql, rollback/0001-training-log.rollback.sql)
database/changelog/db.changelog-master.xml                     M Task 5
backend/src/Coaching.Infrastructure/Persistence/Configurations/
  SessionLogConfiguration.cs, SetLogConfiguration.cs, CheckInConfiguration.cs   M Task 5
  ExerciseLogConfiguration.cs      C  Task 5
backend/src/Coaching.Infrastructure/Tracking/
  SessionLogRepository.cs, CheckInRepository.cs                  C Task 5
backend/src/Coaching.Infrastructure/DependencyInjection.cs       M Task 5
backend/src/Coaching.Application/Client/
  StudentPlanReader.cs             M  Task 6 (LoadDayAsync, StudentDayView); M Task 10 (LogStatuses)
  MyTrackingDtos.cs                C  Task 6 (M Task 7, 9)
  MyTrackingErrors.cs              C  Task 6
  Queries/GetMySessionLog.cs       C  Task 6
  Commands/SessionLogWriter.cs     C  Task 7
  Commands/SaveMySet.cs, DeleteMySet.cs                            C Task 7
  Commands/SaveMyExerciseNote.cs, SetMySessionStatus.cs            C Task 8
  Queries/GetMyCheckIn.cs, Commands/SaveMyCheckIn.cs               C Task 9
  MyPlanDtos.cs, Queries/GetMyToday.cs, Queries/GetMyWeek.cs       M Task 10
backend/src/Coaching.Application/DependencyInjection.cs          M Task 6, 7, 8, 9
backend/src/Coaching.Api/Controllers/Client/MyTrackingController.cs C Task 6; M Task 7, 8, 9
backend/tests/Coaching.Domain.Tests/Tracking/
  SessionLogStartTests.cs, SessionLogStatusTests.cs, TrainingLogPolicyTests.cs, SessionLogHistoryTests.cs, CheckInRulesTests.cs  C Task 1–4
  SingleSourceTests.cs             M  Task 4 (cân 0 → giá trị hợp lệ)
  TrainingLogFixtures.cs           C  Task 1
backend/tests/Coaching.Application.Tests/Client/*Tests.cs        C Task 6–10
backend/tests/Coaching.Api.IntegrationTests/Client/*ApiTests.cs  C Task 6–10
backend/tests/Coaching.Api.IntegrationTests/Tracking/TrainingLogPersistenceTests.cs C Task 5
backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs           M Task 6, 9 (miễn quét Note)
backend/tests/Coaching.Acceptance/Support/MyTrackingApi.cs       C Task 6 (M 7, 8, 9)
backend/tests/Coaching.Acceptance/Steps/SessionLogSteps.cs       C Task 6 (M 7, 8)
backend/tests/Coaching.Acceptance/Steps/CheckInSteps.cs          C Task 9
backend/tests/Coaching.Acceptance/Steps/StudentTodoSteps.cs      C Task 10
features/hoc-vien/nhat-ky/nhat-ky-checkin.feature                M Task 6 (tách tag), 6–13 (gỡ tag)
frontend/projects/client/src/app/
  tracking/my-tracking.models.ts, my-tracking.api.ts (+ .spec.ts)   C Task 11 (M 12)
  session-log/session-log-page.component.{ts,html,scss,spec.ts}    C Task 11
  check-in/check-in-page.component.{ts,html,scss,spec.ts}          C Task 12
  shell/client-shell.component.ts                                  M Task 12 (nút "Check-in hôm nay")
  plan/my-plan.models.ts                                           M Task 13
  home/client-home.component.{ts,html,scss,spec.ts}                M Task 13
  schedule/schedule-page.component.{ts,html,scss,spec.ts}          M Task 13
  app.routes.ts                                                    M Task 11, 12
frontend/e2e/steps/student-tracking.steps.ts                     C Task 13
```

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Domain: `SessionLog.Start` + `ExerciseLog` (bản chụp chỉ tiêu), `RecordSet`/`RemoveSet` (kg, reps, reps bắt buộc, tối đa 10 set, chỉ bài trong chỉ tiêu, set đầu tạo Lưu dở) | BR 007, 008, 009, 010, 012, 013, 014, 018 · ADR 001 |
| 2 | Domain: RIR thực tế, ghi chú theo bài, trạng thái (Hoàn thành, Bỏ buổi, Lưu dở, tự chuyển), tiến độ | BR 015, 016, 017, 019, 020, 021, 022, 023, 024, 027 |
| 3 | Domain: `TrainingLogPolicy` (tạo/sửa được) + `SessionLogHistory` (lần trước, volume) | BR 001, 002, 003, 004, 005, 025, 026 · ADR 005 |
| 4 | Domain: `CheckIn` giới hạn, ghi chú, ít nhất một chỉ số + `TrainingLogPolicy.CheckCheckIn` + sửa `SingleSourceTests` | BR 006, 028, 030, 031, 032, 033, 034, 035 |
| 5 | Liquibase v0.13.0 + EF mapping + `SessionLogRepository` / `CheckInRepository` + test lưu trữ | — |
| 6 | `GET /api/client/me/session-logs/{date}` + `StudentPlanReader.LoadDayAsync` + DTO + cô lập dữ liệu; tách tag living doc | ADR 004, 008 |
| 7 | `SessionLogWriter` + `PUT`/`DELETE` set (hai đường khoá, đồng thời) | BR 011, 038 · ADR 002, 003 |
| 8 | `PUT …/exercises/{slot}` (RIR, ghi chú) + `PUT …/status` | — |
| 9 | Check-in `GET`/`PUT /api/client/me/check-ins/{date}` (buổi thực tế, 7 ngày, lưu thay toàn bộ, đồng thời) | BR 029, 036, 037, 039, 044 · ADR 006 |
| 10 | Mở rộng F11: việc còn thiếu, bước chân hôm nay, trạng thái tập theo ngày | BR 040, 041, 042, 043 · ADR 007 |
| 11 | [UI] Màn **HvNhatKy** (`/nhat-ky/:ngay`) + `MyTrackingApi` | ADR 009 |
| 12 | [UI] Màn **HvCheckIn** (`/check-in`) + nút rail "Check-in hôm nay" | — |
| 13 | [UI] Phần F12 của **HvHomNay** và **HvLich** + e2e `@web` | — |

Thứ tự bắt buộc 1 → 2 → … → 13 (11–13 chỉ cần 6–10 đã xong và F11 Task 9–10).

---

## Ghép plan (đọc trước khi chạy)

1. **Chữ ký dùng chung (task định nghĩa ghi trong ngoặc — task sau KHÔNG định nghĩa lại):**
   - Domain (Task 1) `Tracking/SessionLog.cs`, `Tracking/ExerciseLog.cs`:
     ```csharp
     public sealed class SessionLog : AggregateRoot<Guid>
     {
         public const int MaxSetsPerExercise = 10;
         public const decimal MaxKg = 500m;
         public const int MaxReps = 100;
         public DateOnly? OriginDate { get; }                       // null = nhật ký F08 cũ
         public IReadOnlyList<ExerciseLog> Exercises { get; }       // theo Slot
         public bool HasSnapshot { get; }                           // Exercises.Count > 0
         public static SessionLog Start(Guid studentId, Guid phaseId, DateOnly date, DateOnly origin, SessionContent content, DateTimeOffset at);
         public ExerciseLog ExerciseAt(int slot);                   // DomainException training_log.exercise_not_found
         public IReadOnlyList<SetLog> SetsOf(ExerciseLog exercise); // theo SetNumber
         public void RecordSet(int slot, int setNumber, decimal? kg, int? reps, DateTimeOffset at);
         public void RemoveSet(int slot, int setNumber, DateTimeOffset at);
         // F08 giữ nguyên: Record(...), StudentId, PhaseId, Date, SessionName, Status, CreatedAt, UpdatedAt, Sets
     }
     public sealed class ExerciseLog : Entity<Guid>
     {
         public int Slot { get; } public Guid ExerciseId { get; } public string ExerciseName { get; } public string? VideoUrl { get; }
         public int PlannedSets { get; } public string PlannedReps { get; } public string PlannedRir { get; } public int RestSeconds { get; }
         public string? CoachNote { get; } public ActualRir? ActualRir { get; } public string? Note { get; }   // Task 2 thêm setter nghiệp vụ
         internal static ExerciseLog Snapshot(int slot, SessionExerciseContent content);
     }
     // SetLog thêm: public Guid? ExerciseLogId { get; } public int? SetNumber { get; }
     ```
   - Domain (Task 2): `public enum ActualRir : byte { Zero = 0, One = 1, Two = 2, Three = 3, FourPlus = 4 }`, `public static class ActualRirText { public static ActualRir? Parse(string? text); public static string? Format(ActualRir? rir); }` ("0"…"3", "4+"); `SessionLog.SetActualRir(int slot, ActualRir? rir, DateTimeOffset at)`, `SetNote(int slot, string? note, DateTimeOffset at)`, `Complete(DateTimeOffset at)`, `Skip(DateTimeOffset at)`, `Reopen(DateTimeOffset at)`, `(int Logged, int Total) Progress { get; }`, `ExerciseLog.NoteMaxLength = 500`.
   - Domain (Task 3) `Tracking/TrainingLogPolicy.cs`, `Tracking/SessionLogHistory.cs`:
     ```csharp
     public static class TrainingLogCodes
     {
         public const string CoachingEnded = "training_log.coaching_ended";
         public const string PhaseNotRunning = "training_log.phase_not_running";
         public const string FutureDay = "training_log.future_day";
         public const string NoSession = "training_log.no_session";
         public const string ExerciseNotFound = "training_log.exercise_not_found";
         public const string NotEditable = "training_log.not_editable";
     }
     public static class TrainingLogPolicy
     {
         public static StudentSession CheckStart(StudentSchedule schedule, DateOnly date, CoachingStatus coaching); // DomainException khi từ chối
         public static void CheckEdit(SessionLog log, CoachingStatus coaching);
         public static void CheckCheckIn(DateOnly date, DateOnly today, CoachingStatus coaching);   // Task 4
     }
     public sealed record PastSet(Guid ExerciseId, DateOnly Date, int Position, decimal? Kg, int? Reps);
     public sealed record PreviousSets(DateOnly Date, IReadOnlyList<PastSet> Sets);
     public static class SessionLogHistory
     {
         public static PreviousSets? Previous(Guid exerciseId, DateOnly before, IEnumerable<PastSet> sets);
         public static decimal Volume(SessionLog log, ExerciseLog exercise);   // ProgressMath.Volume(log.SetsOf(exercise))
     }
     ```
   - Domain (Task 4) `Tracking/CheckIn.cs`: `CheckInValues(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence, decimal? WaistCm, string? Note = null)`; `CheckIn.Note`; hằng `MinWeightKg = 20`, `MaxWeightKg = 300`, `MaxSleepHours = 24`, `MaxSteps = 100_000`, `MinWaistCm = 30`, `MaxWaistCm = 300`, `NoteMaxLength = 1000`, `AdherenceMin = 1`; mã `checkin.value_invalid`, `checkin.empty`, `checkin.note_too_long`.
   - Domain (Task 5) `Tracking/ISessionLogRepository.cs`, `Tracking/ICheckInRepository.cs`:
     ```csharp
     public interface ISessionLogRepository
     {
         Task<SessionLog?> GetForUpdateAsync(Guid studentId, DateOnly date, CancellationToken ct = default); // tracked, UPDLOCK ROWLOCK, kèm Exercises + Sets
         Task<SessionLog?> GetAsync(Guid studentId, DateOnly date, CancellationToken ct = default);          // no-tracking, kèm Exercises + Sets
         Task<IReadOnlyList<PastSet>> ListPastSetsAsync(Guid studentId, DateOnly before, IReadOnlyCollection<Guid> exerciseIds, CancellationToken ct = default);
         Task<IReadOnlyList<SessionLog>> ListBetweenAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default); // no-tracking, không kèm set
         void Add(SessionLog log);
     }
     public interface ICheckInRepository
     {
         Task<CheckIn?> GetForUpdateAsync(Guid studentId, DateOnly date, CancellationToken ct = default);
         Task<IReadOnlyList<CheckIn>> ListAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default); // no-tracking
         void Add(CheckIn checkIn);
     }
     ```
   - Application (Task 6) `Client/StudentPlanReader.cs` thêm `public sealed record StudentDayView(StudentPhaseView Phase, StudentSession? Session);` và `public Task<StudentDayView?> LoadDayAsync(StudentContext context, DateOnly date, Guid? phaseId = null, CancellationToken ct = default);` (phaseId có → nạp đúng phase đó; null → phase có nội dung bắt đầu muộn nhất mà `StartDate <= date`). `Client/MyTrackingErrors.cs`: `public static Error From(DomainException e)`, `DateInvalid`, `SlotInvalid`. DTO `MySessionLogDto`, `MyLogExerciseDto`, `MyLogSetDto`, `MyPreviousDto`, `MyPreviousSetDto`, `MySessionLogSummaryDto` (Task 6), `MyCheckInDto`, `MyCheckInValuesDto`, `MyActualSessionDto`, `MyCheckInDayDto` (Task 9) — trường đúng tech-design §3.
   - Application (Task 7) `Client/Commands/SessionLogWriter.cs`: `public sealed class SessionLogWriter(StudentPlanReader reader, IPhaseRepository phases, ISessionMoveRepository moves, ISessionLogRepository logs, IUnitOfWork unitOfWork, IClock clock)` với `public Task<Result<MySessionLogSummaryDto>> WriteAsync(DateOnly date, Action<SessionLog, DateTimeOffset> change, Func<SessionLog, decimal?>? volume = null, CancellationToken ct = default);` — Task 8 dùng lại.
   - Api (Task 6): `Controllers/Client/MyTrackingController.cs` — `sealed class MyTrackingController(...) : ClientControllerBase`, route tuyệt đối `~/api/client/me/...`; Task 7, 8, 9 thêm tham số handler + action.
   - Frontend (Task 11) `tracking/my-tracking.api.ts`:
     ```ts
     @Injectable({ providedIn: 'root' }) export class MyTrackingApi {
       sessionLog(date: string): Observable<MySessionLog>;
       saveSet(date: string, slot: number, setNumber: number, body: { kg: number | null; reps: number }): Observable<MySessionLogSummary>;
       deleteSet(date: string, slot: number, setNumber: number): Observable<MySessionLogSummary>;
       saveExercise(date: string, slot: number, body: { actualRir: string | null; note: string | null }): Observable<MySessionLogSummary>;
       setStatus(date: string, status: 'Draft' | 'Completed' | 'Skipped'): Observable<MySessionLogSummary>;
       checkIn(date: string): Observable<MyCheckIn>;                         // Task 12
       saveCheckIn(date: string, body: MyCheckInValues & { note: string | null }): Observable<MyCheckIn>; // Task 12
     }
     ```
2. **Acceptance — dựng dữ liệu.** Background dùng binding F11 sẵn có (`học viên "…" đã đăng nhập`, `hôm nay là "…" theo giờ Việt Nam`, `học viên đó có phase "…" đang chạy từ "…", 4 tuần, thứ Hai tập "…", …`). Đồng hồ tua lùi được (`AcceptanceContext.RestartClockAt`). Given "nhật ký … đang …" và "học viên đã ghi …" dựng qua API học viên của F12 (`MyTrackingApi`) — KHÔNG qua `SessionLog.Record`/seeder F08 (nhật ký không bản chụp sẽ `canEdit = false`); nhật ký cần cho phase Tạm dừng/Đã kết thúc được tạo khi phase còn Đang chạy (tua đồng hồ về ngày đó, ghi, rồi tạm dừng/kết thúc bằng step F10).
3. **Step binding — chủ sở hữu** (task sau dùng lại, KHÔNG bind lại):
   - Task 6 `SessionLogSteps`: Given `buổi "…" của phase đó có 5 bài, bài đầu là "…" 3 set 8–10 reps` ("phase đó" = phase dựng gần nhất của học viên — Background hoặc Given phase sau đó), `buổi "…" của phase đó có bài thứ 4 là "…"`, `buổi "…" của phase đó có bài "…"`, `phase "…" có Bản 2 với lý do sửa "…"` (tạo Bản 2 hiệu lực ngày mai bằng `PhaseVersionApi` với lý do đó; F11 chỉ có câu "có thực đơn gốc và Bản 2…" — khác câu); When `học viên xem nhật ký buổi "…" ngày "…"`, `học viên "…" xem nhật ký ngày "…"` (đăng nhập học viên đó, GET); Then `buổi "…" ngày "…" ở trạng thái "Chưa ghi"`, `chỉ tiêu bài "…" trong nhật ký …`, `chỉ tiêu trong nhật ký vẫn có bài "…"`, `lần trước của bài "…" là ngày "…": …`, `bài "…" không có lần trước`, `volume bài "…" là "…"`, `tiến độ ghi của buổi "…" ngày "…" là "…"`, `dữ liệu học viên nhận không chứa "…", "…" hay người sửa phiên bản`, `học viên thấy set N của bài "…" là …`, `học viên "…" không thấy nhật ký nào ngày "…"` (GET → 404 `training_log.no_session`).
   - Task 7 (trong `SessionLogSteps`): mọi When/Given `học viên (đã )?ghi set …`, `học viên "…" ghi set …`, `học viên đã ghi bài "…" ngày "…" gồm …`, `học viên đã ghi set cho 3 trong 5 bài …`, `học viên đã ghi N set của bài …`, `học viên đã ghi buổi "…" ngày "…" không có set bài "…"` (ghi set cho bài khác của buổi), `học viên chưa ghi gì cho buổi "…" ngày "…"` (không làm gì), `học viên xoá set …`, `điện thoại đã lưu set …`, `máy tính lưu set …`, `học viên cùng lúc ghi set …`, `học viên "…" đã ghi nhật ký buổi "…" ngày "…"` (đăng nhập học viên đó, tua đồng hồ, ghi set 1 bài 1), `nhật ký buổi "…" ngày "…" đang "Lưu dở" với set 1 …` (chỉ trạng thái Lưu dở — ghi set); When `học viên xem nhật ký buổi "…" ngày "…" trên một thiết bị khác` (đăng nhập lại cùng học viên lấy token mới, GET); Then `học viên thấy đủ các set của 3 bài đã ghi`, `học viên "…" không có nhật ký ngày "…"`; Then `nhật ký buổi … có set …`, `… có N set …`, `học viên bị từ chối vì …` (một binding, bắt lý do), `ngày "…" không có nhật ký`, `buổi "…" ngày "…" có nhật ký`, `… có đúng một nhật ký với cả set 1 và set 2`, `volume bài "…" tuần N trong tiến độ phase của coach là "…"`, `phase "…" đã kết thúc ngày "…"` (Given), `coach đã phát hành bản mới … / coach phát hành bản mới …` (Given).
   - Task 8 (trong `SessionLogSteps`): `học viên ghi RIR thực tế …`, `học viên ghi chú …`, `học viên hoàn thành/bỏ buổi/lưu dở buổi …`, Given `nhật ký buổi "…" ngày "…" đang "(Hoàn thành|Bỏ buổi)"` (± `với set 1 …` / `với 6 set` / `với 6 set, trong đó bài "…" có 3 set`), `nhật ký buổi "…" ngày "…" đang "Lưu dở" chưa có set` (PUT status Draft), `bài "…" ngày "…" có RIR thực tế "…" và ghi chú "…"`; Then `nhật ký buổi … ở trạng thái …` (mọi biến thể đuôi), `buổi "…" ngày "…" chỉ ở trạng thái "…"`, RIR/ghi chú. Mỗi câu một binding; câu "đang …" dùng chung một binding có nhóm bắt trạng thái chỉ khi phần đuôi giống hệt.
   - Task 9 `CheckInSteps`: mọi step check-in.
   - Task 10 `StudentTodoSteps`: `học viên xem việc còn thiếu hôm nay`, `học viên xem bước chân hôm nay`, `phase "…" có chỉ tiêu bước "…" đến "…"`, `phase "…" không có chỉ tiêu bước`, `học viên chưa check-in hôm nay`, Then việc còn thiếu / bước chân / `trạng thái tập của các ngày là:`. (`học viên chưa ghi gì cho buổi …` đã bind ở Task 7.)
   - Task 13 (e2e TS `frontend/e2e/steps/student-tracking.steps.ts`): Given/When/Then của 3 scenario `@web`.
4. **Lịch tag.** Task 6 tách tag file thành tag từng scenario rồi gỡ theo bảng của từng task. Số dòng còn lại (`grep -c "@chua-lam-f12" features/hoc-vien/nhat-ky/nhat-ky-checkin.feature`) do từng task ghi ở bước cuối; Task 13 kết thúc ở 1 (scenario `@manual` NFR-f12-nhat-ky-checkin-003 giữ `@ignore` vì là kiểm tay — ghi trong report).
5. **Fail tạm chấp nhận:** không có — scenario chưa chạy được bị `@ignore`. Sau mỗi task backend, suite acceptance (filter `Category!=web&Category!=manual`) phải xanh; sau mỗi task, mọi test project đã chạm phải xanh.

---

### Task 1: Domain — `SessionLog.Start` + `ExerciseLog` (bản chụp chỉ tiêu), `RecordSet` / `RemoveSet`

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/ExerciseLog.cs`
- Modify: `backend/src/Coaching.Domain/Tracking/SessionLog.cs` (thêm `OriginDate`, `_exercises`, `Start`, `ExerciseAt`, `SetsOf`, `RecordSet`, `RemoveSet`, hằng; `SetLog` thêm `ExerciseLogId`, `SetNumber`, `ForExercise`, `Update`)
- Create (test): `backend/tests/Coaching.Domain.Tests/Tracking/TrainingLogFixtures.cs`, `backend/tests/Coaching.Domain.Tests/Tracking/SessionLogStartTests.cs`

**Interfaces:**
- Consumes: `SessionContent`, `SessionExerciseContent`, `ExerciseSnapshot`, `PlanDose` (`Coaching.Domain.Plans`), `DomainException(code, message)`, `AggregateRoot<Guid>`, `Entity<Guid>`.
- Produces: chữ ký Task 1 ở mục "Ghép plan" 1; `TrainingLogFixtures.Push()` (`SessionContent` "Push" 5 bài: Incline dumbbell press 3×8-10 RIR 1-2 nghỉ 120, Machine shoulder press, Cable lateral raise, Pec deck 2×12-15 RIR 0-1 nghỉ 90 ghi chú "giữ ngực mở", Overhead cable triceps extension), `TrainingLogFixtures.At(DateOnly)`, `TrainingLogFixtures.D(int month, int day)`.

**Owns:** @BR-f12-nhat-ky-checkin-007, @BR-f12-nhat-ky-checkin-008, @BR-f12-nhat-ky-checkin-009, @BR-f12-nhat-ky-checkin-010, @BR-f12-nhat-ky-checkin-012, @BR-f12-nhat-ky-checkin-013, @BR-f12-nhat-ky-checkin-014, @BR-f12-nhat-ky-checkin-018 | @ADR-f12-nhat-ky-checkin-001

- [x] **Step 1: Fixture + test đỏ**

`backend/tests/Coaching.Domain.Tests/Tracking/TrainingLogFixtures.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>F12: buổi "Push" 5 bài theo prototype HvNhatKy (spec §1). Id bài thư viện cố định để so "lần trước" theo bài.</summary>
internal static class TrainingLogFixtures
{
    public static readonly Guid Student = Guid.NewGuid();
    public static readonly Guid PhaseId = Guid.NewGuid();
    public static readonly Guid Incline = Guid.NewGuid();
    public static readonly Guid Shoulder = Guid.NewGuid();
    public static readonly Guid Lateral = Guid.NewGuid();
    public static readonly Guid PecDeck = Guid.NewGuid();
    public static readonly Guid Triceps = Guid.NewGuid();

    public static DateOnly D(int month, int day) => new(2026, month, day);

    public static DateTimeOffset At(DateOnly day, int hour = 8) => new(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.FromHours(7));

    private static SessionExerciseContent Item(Guid id, string name, PlanDose dose, string? note = null) =>
        new(Guid.NewGuid(), id, new ExerciseSnapshot(name, "Ngực", "Máy", "https://drive.google.com/x"), dose, note);

    public static SessionContent Push(PlanDose? first = null) => new(Guid.NewGuid(), "Push", null, "Ngực + Vai + Tay sau", 75, null, 0,
    [
        Item(Incline, "Incline dumbbell press", first ?? new PlanDose(3, "8-10", "1-2", 120)),
        Item(Shoulder, "Machine shoulder press", new PlanDose(3, "10-12", "1-2", 120)),
        Item(Lateral, "Cable lateral raise", new PlanDose(3, "12-15", "0-1", 60)),
        Item(PecDeck, "Pec deck", new PlanDose(2, "12-15", "0-1", 90), "giữ ngực mở, dừng 1 giây ở điểm co"),
        Item(Triceps, "Overhead cable triceps extension", new PlanDose(3, "10-12", "1-2", 60)),
    ]);

    public static SessionLog Started(DateOnly? date = null, SessionContent? content = null) =>
        SessionLog.Start(Student, PhaseId, date ?? D(11, 23), date ?? D(11, 23), content ?? Push(), At(date ?? D(11, 23)));
}
```

`backend/tests/Coaching.Domain.Tests/Tracking/SessionLogStartTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrainingLogFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class SessionLogStartTests
{
    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f12-nhat-ky-checkin-007 @ADR-f12-nhat-ky-checkin-001
    [Fact]
    public void BR007_Start_SnapshotsPlannedTargetsOfSession()
    {
        var log = Started();

        Assert.Equal(5, log.Exercises.Count);
        var first = log.ExerciseAt(1);
        Assert.Equal((Incline, "Incline dumbbell press", 3, "8-10", "1-2", 120), (first.ExerciseId, first.ExerciseName, first.PlannedSets,
            first.PlannedReps, first.PlannedRir, first.RestSeconds));
        Assert.Equal("giữ ngực mở, dừng 1 giây ở điểm co", log.ExerciseAt(4).CoachNote);
        Assert.Equal(D(11, 23), log.OriginDate);
        Assert.True(log.HasSnapshot);
    }

    // @BR-f12-nhat-ky-checkin-007: bản chụp độc lập với nội dung đưa vào (phiên bản sau không đổi nhật ký đã có)
    [Fact]
    public void BR007_SnapshotDoesNotFollowLaterContent()
    {
        var content = Push();
        var log = Started(content: content);
        var later = content with { Exercises = content.Exercises.Where(e => e.ExerciseId != PecDeck).ToList() };

        Assert.NotEqual(later.Exercises.Count, log.Exercises.Count);
        Assert.Contains(log.Exercises, e => e.ExerciseName == "Pec deck");
    }

    // @BR-f12-nhat-ky-checkin-018
    [Fact]
    public void BR018_FirstSet_LogIsDraft()
    {
        var log = Started();

        log.RecordSet(1, 1, 26m, 10, At(D(11, 23), 9));

        Assert.Equal(SessionLogStatus.Draft, log.Status);
        var set = Assert.Single(log.SetsOf(log.ExerciseAt(1)));
        Assert.Equal((1, 26m, 10), (set.SetNumber, set.Kg, set.Reps));
        Assert.Equal(Incline, set.ExerciseId);
        Assert.Equal(At(D(11, 23), 9), log.UpdatedAt);
    }

    // @BR-f12-nhat-ky-checkin-008
    [Theory]
    [InlineData("26")]
    [InlineData("22.5")]
    [InlineData("0")]
    [InlineData("500")]
    public void BR008_ValidKg_Saved(string kg)
    {
        var log = Started();
        log.RecordSet(1, 1, decimal.Parse(kg, System.Globalization.CultureInfo.InvariantCulture), 10, At(D(11, 23)));
        Assert.Single(log.Sets);
    }

    // @BR-f12-nhat-ky-checkin-008
    [Theory]
    [InlineData("-5")]
    [InlineData("501")]
    [InlineData("22.555")]
    public void BR008_InvalidKg_Rejected(string kg)
    {
        var log = Started();
        Assert.Equal("set_log.kg_invalid",
            Rejected(() => log.RecordSet(1, 1, decimal.Parse(kg, System.Globalization.CultureInfo.InvariantCulture), 10, At(D(11, 23)))));
        Assert.Empty(log.Sets);
    }

    // @BR-f12-nhat-ky-checkin-009
    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void BR009_InvalidReps_Rejected(int reps)
    {
        var log = Started();
        Assert.Equal("set_log.reps_invalid", Rejected(() => log.RecordSet(1, 1, 26m, reps, At(D(11, 23)))));
    }

    // @BR-f12-nhat-ky-checkin-009
    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void BR009_RepsBoundaries_Saved(int reps)
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, reps, At(D(11, 23)));
        Assert.Equal(reps, Assert.Single(log.Sets).Reps);
    }

    // @BR-f12-nhat-ky-checkin-010
    [Fact]
    public void BR010_NoKg_SavedForBodyweight_NoReps_Rejected()
    {
        var log = Started();
        log.RecordSet(1, 1, null, 15, At(D(11, 23)));
        Assert.Null(Assert.Single(log.Sets).Kg);
        Assert.Equal("set_log.reps_required", Rejected(() => log.RecordSet(1, 2, 26m, null, At(D(11, 23)))));
    }

    // @BR-f12-nhat-ky-checkin-011 (Task 7 kiểm qua API) — cùng khoá set thì sửa tại chỗ, không thêm dòng
    [Fact]
    public void RecordSameSetTwice_UpdatesInPlace()
    {
        var log = Started();
        log.RecordSet(1, 3, 26m, 9, At(D(11, 23)));
        var first = log.Sets.Single();

        log.RecordSet(1, 3, 26m, 8, At(D(11, 23), 9));

        Assert.Same(first, log.Sets.Single());
        Assert.Equal(8, first.Reps);
    }

    // @BR-f12-nhat-ky-checkin-012
    [Fact]
    public void BR012_UpToTenSetsPerExercise_EleventhRejected()
    {
        var log = Started();
        for (var n = 1; n <= SessionLog.MaxSetsPerExercise; n++)
            log.RecordSet(1, n, 20m, 8, At(D(11, 23)));

        Assert.Equal(10, log.SetsOf(log.ExerciseAt(1)).Count);
        Assert.Equal("set_log.too_many", Rejected(() => log.RecordSet(1, 11, 20m, 8, At(D(11, 23)))));
        Assert.Equal(10, log.Sets.Count);
    }

    // @BR-f12-nhat-ky-checkin-013
    [Fact]
    public void BR013_RemoveSet_GoneFromLogAndVolume()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, At(D(11, 23)));
        log.RecordSet(1, 2, 26m, 9, At(D(11, 23)));
        log.RecordSet(1, 3, 26m, 8, At(D(11, 23)));

        log.RemoveSet(1, 2, At(D(11, 23), 9));

        Assert.Equal([1, 3], log.SetsOf(log.ExerciseAt(1)).Select(s => s.SetNumber!.Value));
        Assert.Equal(468m, ProgressMath.Volume(log.Sets));
    }

    // @BR-f12-nhat-ky-checkin-014
    [Fact]
    public void BR014_SlotOutsideSnapshot_Rejected()
    {
        var log = Started();
        Assert.Equal("training_log.exercise_not_found", Rejected(() => log.RecordSet(6, 1, 80m, 5, At(D(11, 23)))));
        log.RecordSet(4, 1, 55m, 15, At(D(11, 23)));
        Assert.Equal(PecDeck, Assert.Single(log.Sets).ExerciseId);
    }

    [Fact]
    public void SetPosition_OrdersBySlotThenSetNumber()
    {
        var log = Started();
        log.RecordSet(2, 1, 40m, 12, At(D(11, 23)));
        log.RecordSet(1, 2, 26m, 9, At(D(11, 23)));
        log.RecordSet(1, 1, 26m, 10, At(D(11, 23)));

        Assert.Equal([(1, 1), (1, 2), (2, 1)], log.Sets.Select(s => (s.Position / 10 + 1, s.SetNumber!.Value)));
    }
}
```

- [x] **Step 2: Chạy test — đỏ (biên dịch lỗi: chưa có `Start`, `ExerciseLog`)**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~SessionLogStartTests"`
Expected: build FAIL — `'SessionLog' does not contain a definition for 'Start'`.

- [x] **Step 3: `ExerciseLog`**

`backend/src/Coaching.Domain/Tracking/ExerciseLog.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f12-nhat-ky-checkin-001 @BR-f12-nhat-ky-checkin-007: một bài của nhật ký — bản chụp chỉ tiêu (bài, set, reps, RIR, nghỉ, ghi chú coach) lúc
/// nhật ký được tạo, kèm RIR thực tế và ghi chú của học viên (Task 2). Không có navigation set: set của bài = SessionLog.SetsOf(this) (ADR-002).
/// </summary>
public sealed class ExerciseLog : Entity<Guid>
{
    public const int ExerciseNameMaxLength = 100;

    public int Slot { get; private set; }

    public Guid ExerciseId { get; private set; }

    public string ExerciseName { get; private set; } = default!;

    public string? VideoUrl { get; private set; }

    public int PlannedSets { get; private set; }

    public string PlannedReps { get; private set; } = default!;

    public string PlannedRir { get; private set; } = default!;

    public int RestSeconds { get; private set; }

    public string? CoachNote { get; private set; }

    private ExerciseLog() { }

    private ExerciseLog(Guid id) : base(id) { }

    internal static ExerciseLog Snapshot(int slot, SessionExerciseContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var name = content.Snapshot.Name.Trim();
        return new ExerciseLog(Guid.CreateVersion7())
        {
            Slot = slot,
            ExerciseId = content.ExerciseId,
            ExerciseName = name.Length > ExerciseNameMaxLength ? name[..ExerciseNameMaxLength] : name,
            VideoUrl = content.Snapshot.VideoUrl,
            PlannedSets = content.Dose.Sets,
            PlannedReps = content.Dose.Reps,
            PlannedRir = content.Dose.Rir,
            RestSeconds = content.Dose.RestSeconds,
            CoachNote = content.Note,
        };
    }
}
```

- [x] **Step 4: `SessionLog` + `SetLog`**

Trong `backend/src/Coaching.Domain/Tracking/SessionLog.cs` giữ nguyên `Record` (F08). Thêm vào lớp `SessionLog`:

```csharp
    public const int MaxSetsPerExercise = 10;
    public const decimal MaxKg = 500m;
    public const int MaxReps = 100;

    private readonly List<ExerciseLog> _exercises = [];

    /// <summary>@ADR-f12-nhat-ky-checkin-001: ngày gốc của buổi (buổi dời: ngày trước khi dời); null = nhật ký F08 cũ.</summary>
    public DateOnly? OriginDate { get; private set; }

    public IReadOnlyList<ExerciseLog> Exercises => _exercises.OrderBy(e => e.Slot).ToList();

    /// <summary>@ADR-f12-nhat-ky-checkin-001: nhật ký F08 cũ không có bản chụp → học viên chỉ xem.</summary>
    public bool HasSnapshot => _exercises.Count > 0;

    /// <summary>
    /// @ADR-f12-nhat-ky-checkin-001 @BR-f12-nhat-ky-checkin-007: tạo nhật ký Lưu dở cho buổi <paramref name="content"/> (nội dung theo phiên bản ngày gốc —
    /// StudentSession.Content), chụp chỉ tiêu từng bài theo thứ tự (Slot 1…n). Kiểm "tạo được" ở TrainingLogPolicy.CheckStart (Task 3).
    /// </summary>
    public static SessionLog Start(Guid studentId, Guid phaseId, DateOnly date, DateOnly origin, SessionContent content, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(content);
        var log = Record(studentId, phaseId, date, content.Name, SessionLogStatus.Draft, [], at);
        log.OriginDate = origin;
        log._exercises.AddRange(content.Exercises.Select((e, i) => ExerciseLog.Snapshot(i + 1, e)));
        return log;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-014: chỉ bài có trong bản chụp.</summary>
    public ExerciseLog ExerciseAt(int slot) =>
        _exercises.FirstOrDefault(e => e.Slot == slot)
        ?? throw new DomainException("training_log.exercise_not_found", "Bài không có trong buổi này.");

    public IReadOnlyList<SetLog> SetsOf(ExerciseLog exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return _sets.Where(s => s.ExerciseLogId == exercise.Id).OrderBy(s => s.SetNumber).ToList();
    }

    /// <summary>
    /// @ADR-f12-nhat-ky-checkin-002 @BR-f12-nhat-ky-checkin-011: lưu một set theo khoá (bài, số set) — đã có thì sửa tại chỗ (lần lưu sau thắng), chưa có thì
    /// thêm. @BR-f12-nhat-ky-checkin-018 nhật ký vừa Start đã Lưu dở; @BR-f12-nhat-ky-checkin-021 (Task 2) buổi Bỏ buổi về Lưu dở.
    /// </summary>
    public void RecordSet(int slot, int setNumber, decimal? kg, int? reps, DateTimeOffset at)
    {
        var exercise = ExerciseAt(slot);
        // @BR-f12-nhat-ky-checkin-012
        if (setNumber < 1 || setNumber > MaxSetsPerExercise)
            throw new DomainException("set_log.too_many", "Mỗi bài tối đa 10 set.");
        // @BR-f12-nhat-ky-checkin-010
        if (reps is not { } repsValue)
            throw new DomainException("set_log.reps_required", "Nhập số reps của set.");
        // @BR-f12-nhat-ky-checkin-009
        if (repsValue < 0 || repsValue > MaxReps)
            throw new DomainException("set_log.reps_invalid", "Reps là số nguyên từ 0 đến 100.");
        // @BR-f12-nhat-ky-checkin-008
        if (kg is { } k && (k < 0m || k > MaxKg || decimal.Round(k, 2) != k))
            throw new DomainException("set_log.kg_invalid", "Kg là số từ 0 đến 500, tối đa 2 chữ số thập phân.");

        if (_sets.FirstOrDefault(s => s.ExerciseLogId == exercise.Id && s.SetNumber == setNumber) is { } existing)
            existing.Update(kg, repsValue);
        else
            _sets.Add(SetLog.ForExercise(exercise, setNumber, kg, repsValue));
        OnSetsChanged();
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-013: xoá set (gỡ khỏi _sets — EF xoá dòng); set không tồn tại → không làm gì.</summary>
    public void RemoveSet(int slot, int setNumber, DateTimeOffset at)
    {
        var exercise = ExerciseAt(slot);
        if (_sets.FirstOrDefault(s => s.ExerciseLogId == exercise.Id && s.SetNumber == setNumber) is not { } set)
            return;
        _sets.Remove(set);
        OnSetsChanged();
        UpdatedAt = at;
    }

    // Task 2 điền luật tự chuyển trạng thái (BR-021, BR-023)
    private void OnSetsChanged() { }
```

Trong lớp `SetLog` thêm:

```csharp
    /// <summary>@ADR-f12-nhat-ky-checkin-002: bài của nhật ký (null = set F08 cũ).</summary>
    public Guid? ExerciseLogId { get; private set; }

    /// <summary>@ADR-f12-nhat-ky-checkin-002: số set 1…10 trong bài (null = set F08 cũ).</summary>
    public int? SetNumber { get; private set; }

    // Position = (Slot − 1) × 10 + SetNumber để F08 (Sets theo Position) vẫn sắp theo bài rồi số set
    internal static SetLog ForExercise(ExerciseLog exercise, int setNumber, decimal? kg, int reps) => new(Guid.CreateVersion7())
    {
        Position = (exercise.Slot - 1) * 10 + setNumber,
        ExerciseLogId = exercise.Id,
        SetNumber = setNumber,
        ExerciseId = exercise.ExerciseId,
        ExerciseName = exercise.ExerciseName,
        Kg = kg,
        Reps = reps,
    };

    internal void Update(decimal? kg, int reps)
    {
        Kg = kg;
        Reps = reps;
    }
```

Lưu ý: `Record(...)` hiện dựng `new SessionLog(...)` — `Start` gọi `Record(..., [], at)` nên giữ một đường tạo; `Status` Draft.

- [x] **Step 5: Chạy test — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~SessionLogStartTests"`
Expected: PASS (13 test). Sau đó cả project: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj` — PASS (test F08 `TrackingEntityTests` không đổi).

- [x] **Step 6: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/ExerciseLog.cs backend/src/Coaching.Domain/Tracking/SessionLog.cs backend/tests/Coaching.Domain.Tests/Tracking/TrainingLogFixtures.cs backend/tests/Coaching.Domain.Tests/Tracking/SessionLogStartTests.cs
git commit -m "feat(domain): F12 T1 SessionLog.Start chụp chỉ tiêu, RecordSet/RemoveSet theo khoá bài + số set

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 2: Domain — RIR thực tế, ghi chú theo bài, trạng thái buổi, tiến độ

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/ActualRir.cs`
- Modify: `backend/src/Coaching.Domain/Tracking/ExerciseLog.cs` (`ActualRir`, `Note`, `SetActualRir`, `SetNote`, `ClearActualRir`, `NoteMaxLength`)
- Modify: `backend/src/Coaching.Domain/Tracking/SessionLog.cs` (`SetActualRir`, `SetNote`, `Complete`, `Skip`, `Reopen`, `Progress`, thân `OnSetsChanged`)
- Create (test): `backend/tests/Coaching.Domain.Tests/Tracking/SessionLogStatusTests.cs`

**Interfaces:**
- Consumes: Task 1 (`SessionLog.Start`, `RecordSet`, `RemoveSet`, `ExerciseAt`, `SetsOf`, `TrainingLogFixtures`).
- Produces: chữ ký Task 2 ở mục "Ghép plan" 1.

**Owns:** @BR-f12-nhat-ky-checkin-015, @BR-f12-nhat-ky-checkin-016, @BR-f12-nhat-ky-checkin-017, @BR-f12-nhat-ky-checkin-019, @BR-f12-nhat-ky-checkin-020, @BR-f12-nhat-ky-checkin-021, @BR-f12-nhat-ky-checkin-022, @BR-f12-nhat-ky-checkin-023, @BR-f12-nhat-ky-checkin-024, @BR-f12-nhat-ky-checkin-027

- [ ] **Step 1: Test đỏ**

`backend/tests/Coaching.Domain.Tests/Tracking/SessionLogStatusTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrainingLogFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class SessionLogStatusTests
{
    private static readonly DateTimeOffset T = At(D(11, 23), 9);

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f12-nhat-ky-checkin-015
    [Theory]
    [InlineData("0", ActualRir.Zero)]
    [InlineData("1", ActualRir.One)]
    [InlineData("3", ActualRir.Three)]
    [InlineData("4+", ActualRir.FourPlus)]
    public void BR015_ActualRirPerExercise(string text, ActualRir expected)
    {
        var log = Started();
        log.SetActualRir(1, ActualRirText.Parse(text), T);
        Assert.Equal(expected, log.ExerciseAt(1).ActualRir);
        Assert.Null(log.ExerciseAt(2).ActualRir);
        Assert.Equal(text, ActualRirText.Format(log.ExerciseAt(1).ActualRir));
    }

    // @BR-f12-nhat-ky-checkin-015: giá trị ngoài 0/1/2/3/4+ (chỉ gửi được bằng request tự soạn — contract test của Domain)
    [Theory]
    [InlineData("5")]
    [InlineData("-1")]
    [InlineData("4")]
    public void BR015_InvalidRir_Rejected(string text) =>
        Assert.Equal("exercise_log.rir_invalid", Rejected(() => ActualRirText.Parse(text)));

    // @BR-f12-nhat-ky-checkin-015
    [Fact]
    public void BR015_EmptyRir_Allowed()
    {
        var log = Started();
        log.SetActualRir(1, ActualRirText.Parse(null), T);
        log.SetActualRir(1, ActualRirText.Parse(" "), T);
        Assert.Null(log.ExerciseAt(1).ActualRir);
    }

    // @BR-f12-nhat-ky-checkin-016
    [Fact]
    public void BR016_NotePerExercise_OptionalAndCapped()
    {
        var log = Started();
        log.SetNote(1, "  vai hơi đau ", T);
        Assert.Equal("vai hơi đau", log.ExerciseAt(1).Note);
        Assert.All(log.Exercises.Where(e => e.Slot != 1), e => Assert.Null(e.Note));
        log.SetNote(1, "", T);
        Assert.Null(log.ExerciseAt(1).Note);
        Assert.Equal("exercise_log.note_too_long", Rejected(() => log.SetNote(1, new string('a', 501), T)));
    }

    // @BR-f12-nhat-ky-checkin-017
    [Fact]
    public void BR017_LogHasExactlyOneStatus()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, T);
        log.Complete(T);
        Assert.Equal(SessionLogStatus.Completed, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-019
    [Fact]
    public void BR019_CompleteNeedsAtLeastOneSet_PartialAllowed()
    {
        var empty = Started();
        Assert.Equal("session_log.no_sets", Rejected(() => empty.Complete(T)));
        Assert.Equal(SessionLogStatus.Draft, empty.Status);

        var partial = Started();
        partial.RecordSet(1, 1, 26m, 10, T);
        partial.RecordSet(2, 1, 40m, 12, T);
        partial.RecordSet(3, 1, 7.5m, 15, T);
        partial.Complete(T);
        Assert.Equal(SessionLogStatus.Completed, partial.Status);
    }

    // @BR-f12-nhat-ky-checkin-020
    [Fact]
    public void BR020_Skip_ClearsSetsAndRir_KeepsNotes()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, T);
        log.RecordSet(1, 2, 26m, 9, T);
        log.SetActualRir(1, ActualRir.One, T);
        log.SetNote(1, "đau gối", T);

        log.Skip(T);

        Assert.Equal(SessionLogStatus.Skipped, log.Status);
        Assert.Empty(log.Sets);
        Assert.Null(log.ExerciseAt(1).ActualRir);
        Assert.Equal("đau gối", log.ExerciseAt(1).Note);
    }

    // @BR-f12-nhat-ky-checkin-021
    [Fact]
    public void BR021_RecordSetOnSkipped_BackToDraft()
    {
        var log = Started();
        log.Skip(T);
        log.RecordSet(1, 1, 26m, 10, T);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-022
    [Fact]
    public void BR022_ChangeSetsOfCompleted_StaysCompletedWhileSetsRemain()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, T);
        log.RecordSet(1, 2, 26m, 9, T);
        log.Complete(T);

        log.RecordSet(1, 1, 28m, 10, T);
        log.RecordSet(2, 1, 40m, 12, T);
        log.RemoveSet(1, 2, T);

        Assert.Equal(SessionLogStatus.Completed, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-023
    [Fact]
    public void BR023_CompletedWithoutSets_BackToDraft()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, T);
        log.Complete(T);
        log.RemoveSet(1, 1, T);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-024
    [Fact]
    public void BR024_ReopenFromCompletedOrSkipped_KeepsSets()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, T);
        log.Complete(T);
        log.Reopen(T);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
        Assert.Single(log.Sets);

        log.Skip(T);
        log.Reopen(T);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-027
    [Fact]
    public void BR027_Progress_ExercisesWithSetsOverPlanned()
    {
        var log = Started();
        Assert.Equal((0, 5), log.Progress);
        log.RecordSet(1, 1, 26m, 9, T);
        log.RecordSet(1, 2, 26m, 8, T);
        log.RecordSet(2, 1, 40m, 12, T);
        log.RecordSet(3, 1, 7.5m, 15, T);
        Assert.Equal((3, 5), log.Progress);
    }
}
```

- [ ] **Step 2: Chạy — đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~SessionLogStatusTests"`
Expected: build FAIL — `ActualRir` chưa có.

- [ ] **Step 3: `ActualRir`**

`backend/src/Coaching.Domain/Tracking/ActualRir.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@BR-f12-nhat-ky-checkin-015: RIR thực tế của một bài (lưu tinyint 0…4; 4 = "4+").</summary>
public enum ActualRir : byte
{
    Zero = 0,
    One = 1,
    Two = 2,
    Three = 3,
    FourPlus = 4,
}

/// <summary>@BR-f12-nhat-ky-checkin-015: chữ "0", "1", "2", "3", "4+" ↔ <see cref="ActualRir"/>; trống → null; khác → exercise_log.rir_invalid.</summary>
public static class ActualRirText
{
    public static ActualRir? Parse(string? text) => text?.Trim() switch
    {
        null or "" => null,
        "0" => ActualRir.Zero,
        "1" => ActualRir.One,
        "2" => ActualRir.Two,
        "3" => ActualRir.Three,
        "4+" => ActualRir.FourPlus,
        _ => throw new DomainException("exercise_log.rir_invalid", "RIR thực tế là 0, 1, 2, 3 hoặc 4+."),
    };

    public static string? Format(ActualRir? rir) => rir switch
    {
        null => null,
        ActualRir.FourPlus => "4+",
        { } value => ((byte)value).ToString(System.Globalization.CultureInfo.InvariantCulture),
    };
}
```

- [ ] **Step 4: `ExerciseLog` + `SessionLog`**

Thêm vào `ExerciseLog`:

```csharp
    public const int NoteMaxLength = 500;

    /// <summary>@BR-f12-nhat-ky-checkin-015</summary>
    public ActualRir? ActualRir { get; private set; }

    /// <summary>@BR-f12-nhat-ky-checkin-016: ghi chú của học viên cho bài.</summary>
    public string? Note { get; private set; }

    internal void SetActualRir(ActualRir? rir) => ActualRir = rir;

    internal void ClearActualRir() => ActualRir = null;

    internal void SetNote(string? note)
    {
        var text = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (text is { Length: > NoteMaxLength })
            throw new DomainException("exercise_log.note_too_long", "Ghi chú tối đa 500 ký tự.");
        Note = text;
    }
```

Thêm vào `SessionLog` (thay `OnSetsChanged` rỗng của Task 1):

```csharp
    /// <summary>@BR-f12-nhat-ky-checkin-027: số bài có ít nhất một set / số bài trong bản chụp.</summary>
    public (int Logged, int Total) Progress => (_exercises.Count(e => _sets.Any(s => s.ExerciseLogId == e.Id)), _exercises.Count);

    /// <summary>@BR-f12-nhat-ky-checkin-015</summary>
    public void SetActualRir(int slot, ActualRir? rir, DateTimeOffset at)
    {
        ExerciseAt(slot).SetActualRir(rir);
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-016</summary>
    public void SetNote(int slot, string? note, DateTimeOffset at)
    {
        ExerciseAt(slot).SetNote(note);
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-019: cần ít nhất một set; được hoàn thành khi chưa ghi đủ bài.</summary>
    public void Complete(DateTimeOffset at)
    {
        if (_sets.Count == 0)
            throw new DomainException("session_log.no_sets", "Buổi chưa có set nào.");
        Status = SessionLogStatus.Completed;
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-020: bỏ buổi xoá set và RIR thực tế, giữ ghi chú.</summary>
    public void Skip(DateTimeOffset at)
    {
        _sets.Clear();
        foreach (var exercise in _exercises)
            exercise.ClearActualRir();
        Status = SessionLogStatus.Skipped;
        UpdatedAt = at;
    }

    /// <summary>@BR-f12-nhat-ky-checkin-024: đặt lại Lưu dở từ mọi trạng thái, giữ set.</summary>
    public void Reopen(DateTimeOffset at)
    {
        Status = SessionLogStatus.Draft;
        UpdatedAt = at;
    }

    private void OnSetsChanged()
    {
        // @BR-f12-nhat-ky-checkin-021: ghi set vào buổi đã bỏ → Lưu dở
        if (Status == SessionLogStatus.Skipped && _sets.Count > 0)
            Status = SessionLogStatus.Draft;
        // @BR-f12-nhat-ky-checkin-023 (@BR-f12-nhat-ky-checkin-022: còn set thì giữ Hoàn thành)
        if (Status == SessionLogStatus.Completed && _sets.Count == 0)
            Status = SessionLogStatus.Draft;
    }
```

- [ ] **Step 5: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~SessionLog"`
Expected: PASS (SessionLogStartTests + SessionLogStatusTests).

- [ ] **Step 6: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/ActualRir.cs backend/src/Coaching.Domain/Tracking/ExerciseLog.cs backend/src/Coaching.Domain/Tracking/SessionLog.cs backend/tests/Coaching.Domain.Tests/Tracking/SessionLogStatusTests.cs
git commit -m "feat(domain): F12 T2 RIR thực tế, ghi chú theo bài, trạng thái buổi, tiến độ ghi

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 3: Domain — `TrainingLogPolicy` (tạo/sửa được) + `SessionLogHistory` (lần trước, volume)

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/TrainingLogPolicy.cs`
- Create: `backend/src/Coaching.Domain/Tracking/SessionLogHistory.cs`
- Create (test): `backend/tests/Coaching.Domain.Tests/Tracking/TrainingLogPolicyTests.cs`, `backend/tests/Coaching.Domain.Tests/Tracking/SessionLogHistoryTests.cs`

**Interfaces:**
- Consumes: `StudentSchedule.Of(phase, moves, today)`, `StudentSchedule.SessionsOn(day)`, `StudentSchedule.Today`, `StudentSession` (F11), `StudentPlanFixtures.Running(DateOnly start, params (string, int)[])`, `StudentPlanFixtures.D`, `SessionMove.Create`, `Phase.Pause(DateOnly)`, `Phase.End(DateOnly, string conclusion)` (F10, như `StudentScheduleTests`), `CoachingStatus`, `ProgressMath.Volume`, Task 1–2.
- Produces: chữ ký Task 3 ở mục "Ghép plan" 1.

**Owns:** @BR-f12-nhat-ky-checkin-001, @BR-f12-nhat-ky-checkin-002, @BR-f12-nhat-ky-checkin-003, @BR-f12-nhat-ky-checkin-004, @BR-f12-nhat-ky-checkin-005, @BR-f12-nhat-ky-checkin-025, @BR-f12-nhat-ky-checkin-026 | @ADR-f12-nhat-ky-checkin-005

- [ ] **Step 1: Test đỏ**

`backend/tests/Coaching.Domain.Tests/Tracking/TrainingLogPolicyTests.cs` (lịch spec §1: Phase 1 từ thứ Hai 16/11/2026, Push T2, Pull T3, Legs T5, Upper T7):

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.StudentPlanFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class TrainingLogPolicyTests
{
    private static Phase Phase1() => Running(D(11, 16), ("Push", 0), ("Pull", 1), ("Legs", 3), ("Upper", 5));

    private static StudentSchedule Schedule(Phase phase, DateOnly today, params SessionMove[] moves) => StudentSchedule.Of(phase, moves, today);

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f12-nhat-ky-checkin-001
    [Fact]
    public void BR001_PlannedSessionOfDay_CanStart()
    {
        var session = TrainingLogPolicy.CheckStart(Schedule(Phase1(), D(11, 23)), D(11, 16), CoachingStatus.Active);
        Assert.Equal(("Push", D(11, 16)), (session.Content.Name, session.Origin));
    }

    // @BR-f12-nhat-ky-checkin-001
    [Fact]
    public void BR001_MovedSession_LoggedOnNewDay_NotOnOrigin()
    {
        var phase = Phase1();
        var move = SessionMove.Create(phase.Id, D(11, 23), D(11, 25));
        var schedule = Schedule(phase, D(11, 25), move);

        var session = TrainingLogPolicy.CheckStart(schedule, D(11, 25), CoachingStatus.Active);
        Assert.Equal(("Push", D(11, 23)), (session.Content.Name, session.Origin));
        Assert.Equal(TrainingLogCodes.NoSession, Rejected(() => TrainingLogPolicy.CheckStart(schedule, D(11, 23), CoachingStatus.Active)));
    }

    // @BR-f12-nhat-ky-checkin-001
    [Fact]
    public void BR001_RestDay_Rejected() =>
        Assert.Equal(TrainingLogCodes.NoSession,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(Phase1(), D(11, 23)), D(11, 18), CoachingStatus.Active)));

    // @BR-f12-nhat-ky-checkin-002
    [Fact]
    public void BR002_FutureDay_Rejected_PastDay_Allowed()
    {
        var schedule = Schedule(Phase1(), D(11, 23));
        Assert.Equal(TrainingLogCodes.FutureDay, Rejected(() => TrainingLogPolicy.CheckStart(schedule, D(11, 24), CoachingStatus.Active)));
        Assert.Equal("Push", TrainingLogPolicy.CheckStart(Schedule(Phase1(), D(11, 17)), D(11, 16), CoachingStatus.Active).Content.Name);
    }

    // @BR-f12-nhat-ky-checkin-003
    [Fact]
    public void BR003_PausedOrEndedPhase_CannotStart()
    {
        var paused = Phase1();
        paused.Pause(D(11, 20));
        Assert.Equal(TrainingLogCodes.PhaseNotRunning,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(paused, D(11, 23)), D(11, 16), CoachingStatus.Active)));

        var ended = Phase1();
        ended.End(D(11, 21), "Đạt mục tiêu");
        Assert.Equal(TrainingLogCodes.PhaseNotRunning,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(ended, D(11, 23)), D(11, 16), CoachingStatus.Active)));
    }

    // @BR-f12-nhat-ky-checkin-004: phase Tạm dừng / Đã kết thúc không chặn sửa nhật ký đã có
    [Fact]
    public void BR004_ExistingLog_EditableRegardlessOfPhaseStatus()
    {
        var log = TrainingLogFixtures.Started(D(11, 16));
        TrainingLogPolicy.CheckEdit(log, CoachingStatus.Active);
        TrainingLogPolicy.CheckEdit(log, CoachingStatus.Paused);
    }

    // @BR-f12-nhat-ky-checkin-005
    [Fact]
    public void BR005_CoachingEnded_CannotStartNorEdit()
    {
        Assert.Equal(TrainingLogCodes.CoachingEnded,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(Phase1(), D(11, 23)), D(11, 23), CoachingStatus.Ended)));
        Assert.Equal(TrainingLogCodes.CoachingEnded,
            Rejected(() => TrainingLogPolicy.CheckEdit(TrainingLogFixtures.Started(), CoachingStatus.Ended)));
    }

    [Fact]
    public void LegacyLogWithoutSnapshot_NotEditable()
    {
        var legacy = SessionLog.Record(Guid.NewGuid(), Guid.NewGuid(), D(11, 16), "Push", SessionLogStatus.Completed, [], Now(D(11, 16)));
        Assert.Equal(TrainingLogCodes.NotEditable, Rejected(() => TrainingLogPolicy.CheckEdit(legacy, CoachingStatus.Active)));
    }

}
```

`backend/tests/Coaching.Domain.Tests/Tracking/SessionLogHistoryTests.cs`:

```csharp
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrainingLogFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class SessionLogHistoryTests
{
    // @BR-f12-nhat-ky-checkin-025
    [Fact]
    public void BR025_Previous_LatestEarlierDayWithSetsOfSameExercise()
    {
        PastSet[] sets =
        [
            new(PecDeck, D(11, 16), 31, 55m, 14),
            new(PecDeck, D(11, 16), 32, 55m, 13),
            new(PecDeck, D(11, 9), 31, 50m, 15),
            new(Incline, D(11, 23), 1, 26m, 10),
        ];

        var previous = SessionLogHistory.Previous(PecDeck, D(11, 30), sets)!;

        Assert.Equal(D(11, 16), previous.Date);
        Assert.Equal([(55m, 14), (55m, 13)], previous.Sets.Select(s => (s.Kg!.Value, s.Reps!.Value)));
    }

    // @BR-f12-nhat-ky-checkin-025: không lấy ngày sau ngày đang ghi; chưa từng ghi → null
    [Fact]
    public void BR025_NoEarlierSets_NoPrevious()
    {
        PastSet[] sets = [new(Incline, D(11, 30), 1, 28m, 10)];
        Assert.Null(SessionLogHistory.Previous(Incline, D(11, 23), sets));
        Assert.Null(SessionLogHistory.Previous(PecDeck, D(11, 23), sets));
    }

    // @BR-f12-nhat-ky-checkin-026
    [Fact]
    public void BR026_Volume_SumKgTimesReps_SetsWithoutKgIgnored()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 9, At(D(11, 23)));
        log.RecordSet(1, 2, 26m, 8, At(D(11, 23)));
        log.RecordSet(1, 3, 26m, 8, At(D(11, 23)));
        log.RecordSet(2, 1, null, 15, At(D(11, 23)));

        Assert.Equal(650m, SessionLogHistory.Volume(log, log.ExerciseAt(1)));
        Assert.Equal(0m, SessionLogHistory.Volume(log, log.ExerciseAt(2)));
    }
}
```

- [ ] **Step 2: Chạy — đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~TrainingLogPolicyTests|FullyQualifiedName~SessionLogHistoryTests"`
Expected: build FAIL — `TrainingLogPolicy` chưa có.

- [ ] **Step 3: Cài đặt**

`backend/src/Coaching.Domain/Tracking/TrainingLogPolicy.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>Mã lỗi ghi nhật ký / check-in (tech-design §3).</summary>
public static class TrainingLogCodes
{
    public const string CoachingEnded = "training_log.coaching_ended";
    public const string PhaseNotRunning = "training_log.phase_not_running";
    public const string FutureDay = "training_log.future_day";
    public const string NoSession = "training_log.no_session";
    public const string ExerciseNotFound = "training_log.exercise_not_found";
    public const string NotEditable = "training_log.not_editable";
}

/// <summary>
/// @ADR-f12-nhat-ky-checkin-005: học viên tạo / sửa được nhật ký (và check-in — Task 4) hay không. Thứ tự kiểm cố định để mã lỗi ổn định:
/// coaching → ngày → trạng thái phase → buổi dự kiến.
/// </summary>
public static class TrainingLogPolicy
{
    public static StudentSession CheckStart(StudentSchedule schedule, DateOnly date, CoachingStatus coaching)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        // @BR-f12-nhat-ky-checkin-005
        if (coaching == CoachingStatus.Ended)
            throw new DomainException(TrainingLogCodes.CoachingEnded, "Bạn đã kết thúc coaching, không ghi thêm được.");
        // @BR-f12-nhat-ky-checkin-002
        if (date > schedule.Today)
            throw new DomainException(TrainingLogCodes.FutureDay, "Chưa tới ngày này.");
        // @BR-f12-nhat-ky-checkin-003
        if (schedule.Phase.Status != PhaseStatus.Running)
            throw new DomainException(TrainingLogCodes.PhaseNotRunning, "Phase không đang chạy, không ghi được buổi mới.");
        // @BR-f12-nhat-ky-checkin-001: buổi dự kiến của ngày (đã tính buổi dời — ngày gốc của buổi dời không còn buổi)
        return schedule.SessionsOn(date).FirstOrDefault()
               ?? throw new DomainException(TrainingLogCodes.NoSession, "Ngày này không có buổi tập.");
    }

    /// <summary>@BR-f12-nhat-ky-checkin-004: trạng thái phase không chặn sửa; @BR-f12-nhat-ky-checkin-005 coaching Đã kết thúc thì chặn.</summary>
    public static void CheckEdit(SessionLog log, CoachingStatus coaching)
    {
        ArgumentNullException.ThrowIfNull(log);
        if (coaching == CoachingStatus.Ended)
            throw new DomainException(TrainingLogCodes.CoachingEnded, "Bạn đã kết thúc coaching, không ghi thêm được.");
        // @ADR-f12-nhat-ky-checkin-001: nhật ký F08 cũ không có bản chụp
        if (!log.HasSnapshot)
            throw new DomainException(TrainingLogCodes.NotEditable, "Nhật ký này không sửa được.");
    }
}
```

`backend/src/Coaching.Domain/Tracking/SessionLogHistory.cs`:

```csharp
namespace Coaching.Domain.Tracking;

/// <summary>Một set đã ghi trước đây của học viên (đọc từ SetLogs + SessionLogs).</summary>
public sealed record PastSet(Guid ExerciseId, DateOnly Date, int Position, decimal? Kg, int? Reps);

public sealed record PreviousSets(DateOnly Date, IReadOnlyList<PastSet> Sets);

/// <summary>Lần tập trước và volume của một bài trong nhật ký.</summary>
public static class SessionLogHistory
{
    /// <summary>
    /// @BR-f12-nhat-ky-checkin-025: các set của cùng bài thư viện ở ngày gần nhất trước <paramref name="before"/> có set của bài đó (mọi phase — nguồn
    /// <paramref name="sets"/> là mọi set của học viên).
    /// </summary>
    public static PreviousSets? Previous(Guid exerciseId, DateOnly before, IEnumerable<PastSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        var earlier = sets.Where(s => s.ExerciseId == exerciseId && s.Date < before).ToList();
        if (earlier.Count == 0)
            return null;
        var date = earlier.Max(s => s.Date);
        return new PreviousSets(date, earlier.Where(s => s.Date == date).OrderBy(s => s.Position).ToList());
    }

    /// <summary>@BR-f12-nhat-ky-checkin-026: tổng kg × reps các set đủ cả hai (cùng công thức F08 — ProgressMath).</summary>
    public static decimal Volume(SessionLog log, ExerciseLog exercise)
    {
        ArgumentNullException.ThrowIfNull(log);
        return ProgressMath.Volume(log.SetsOf(exercise));
    }
}
```

- [ ] **Step 4: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~TrainingLogPolicyTests|FullyQualifiedName~SessionLogHistoryTests"`
Expected: PASS (11 test).

- [ ] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/TrainingLogPolicy.cs backend/src/Coaching.Domain/Tracking/SessionLogHistory.cs backend/tests/Coaching.Domain.Tests/Tracking/TrainingLogPolicyTests.cs backend/tests/Coaching.Domain.Tests/Tracking/SessionLogHistoryTests.cs
git commit -m "feat(domain): F12 T3 TrainingLogPolicy (tạo/sửa nhật ký), lần tập trước, volume bài

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 4: Domain — `CheckIn` giới hạn, ghi chú, ít nhất một chỉ số + `TrainingLogPolicy.CheckCheckIn`

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/CheckIn.cs`
- Modify: `backend/src/Coaching.Domain/Tracking/TrainingLogPolicy.cs` (thêm `CheckCheckIn`)
- Modify (test F08): `backend/tests/Coaching.Domain.Tests/Tracking/SingleSourceTests.cs:51` (`weights = [73.1m, 72.9m, 0m]` → `[73.1m, 72.9m, 72.0m]`, sửa giá trị kỳ vọng trung bình theo `ProgressMath.Average` — giữ ý đồ test "trung bình lấy từ ProgressMath")
- Create (test): `backend/tests/Coaching.Domain.Tests/Tracking/CheckInRulesTests.cs`

**Interfaces:**
- Consumes: `CheckIn.Record/Correct` (F08), Task 3 `TrainingLogCodes`.
- Produces: chữ ký Task 4 ở mục "Ghép plan" 1; `TrainingLogPolicy.CheckCheckIn(DateOnly date, DateOnly today, CoachingStatus coaching)`.

**Owns:** @BR-f12-nhat-ky-checkin-006, @BR-f12-nhat-ky-checkin-028, @BR-f12-nhat-ky-checkin-030, @BR-f12-nhat-ky-checkin-031, @BR-f12-nhat-ky-checkin-032, @BR-f12-nhat-ky-checkin-033, @BR-f12-nhat-ky-checkin-034, @BR-f12-nhat-ky-checkin-035

- [ ] **Step 1: Test đỏ**

`backend/tests/Coaching.Domain.Tests/Tracking/CheckInRulesTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrainingLogFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class CheckInRulesTests
{
    private static CheckInValues V(decimal? weight = null, int? steps = null, decimal? sleep = null, byte? training = null, byte? diet = null,
        decimal? waist = null, string? note = null) => new(weight, steps, sleep, training, diet, waist, note);

    private static string Rejected(CheckInValues values) =>
        Assert.Throws<DomainException>(() => CheckIn.Record(Student, D(11, 23), values, At(D(11, 23)))).Code;

    // @BR-f12-nhat-ky-checkin-030
    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(10)]
    public void BR030_AdherenceOneToTen_Saved(byte score)
    {
        var checkIn = CheckIn.Record(Student, D(11, 23), V(training: score, diet: score), At(D(11, 23)));
        Assert.Equal((score, score), (checkIn.TrainingAdherence!.Value, checkIn.DietAdherence!.Value));
    }

    // @BR-f12-nhat-ky-checkin-030
    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void BR030_AdherenceOutside_Rejected(byte score)
    {
        Assert.Equal("checkin.value_invalid", Rejected(V(training: score)));
        Assert.Equal("checkin.value_invalid", Rejected(V(diet: score)));
    }

    // @BR-f12-nhat-ky-checkin-031
    [Theory]
    [InlineData("72.2", true)]
    [InlineData("20", true)]
    [InlineData("300", true)]
    [InlineData("0", false)]
    [InlineData("19.99", false)]
    [InlineData("301", false)]
    [InlineData("72.255", false)]
    public void BR031_WeightRange(string kg, bool ok) => Check(V(weight: Dec(kg)), ok);

    // @BR-f12-nhat-ky-checkin-032
    [Theory]
    [InlineData("7.5", true)]
    [InlineData("0", true)]
    [InlineData("24", true)]
    [InlineData("25", false)]
    public void BR032_SleepRange(string hours, bool ok) => Check(V(sleep: Dec(hours)), ok);

    // @BR-f12-nhat-ky-checkin-033
    [Theory]
    [InlineData(4210, true)]
    [InlineData(0, true)]
    [InlineData(100_000, true)]
    [InlineData(100_001, false)]
    [InlineData(-1, false)]
    public void BR033_StepsRange(int steps, bool ok) => Check(V(steps: steps), ok);

    // @BR-f12-nhat-ky-checkin-034
    [Theory]
    [InlineData("78.5", true)]
    [InlineData("10", false)]
    [InlineData("301", false)]
    public void BR034_WaistRange(string cm, bool ok) => Check(V(waist: Dec(cm)), ok);

    // @BR-f12-nhat-ky-checkin-035
    [Fact]
    public void BR035_AtLeastOneMetric_NoteAloneRejected()
    {
        Assert.Equal("checkin.empty", Rejected(V()));
        Assert.Equal("checkin.empty", Rejected(V(note: "ăn ngoài")));
        var checkIn = CheckIn.Record(Student, D(11, 23), V(diet: 8), At(D(11, 23)));
        Assert.Null(checkIn.WeightKg);
    }

    [Fact]
    public void Note_TrimmedAndCapped()
    {
        var checkIn = CheckIn.Record(Student, D(11, 23), V(weight: 72.2m, note: "  ngủ không sâu "), At(D(11, 23)));
        Assert.Equal("ngủ không sâu", checkIn.Note);
        Assert.Equal("checkin.note_too_long", Rejected(V(weight: 72.2m, note: new string('a', 1001))));
    }

    // @BR-f12-nhat-ky-checkin-029 (Task 9 qua API): Correct thay toàn bộ — chỉ số bỏ trống thành chưa nhập
    [Fact]
    public void Correct_ReplacesAllValues()
    {
        var checkIn = CheckIn.Record(Student, D(11, 23), V(weight: 72.2m, sleep: 7m), At(D(11, 23)));
        checkIn.Correct(V(weight: 72.2m), At(D(11, 23), 21));
        Assert.Null(checkIn.SleepHours);
    }

    // @BR-f12-nhat-ky-checkin-028
    [Fact]
    public void BR028_FutureDay_Rejected_TodayAllowed()
    {
        TrainingLogPolicy.CheckCheckIn(D(11, 23), D(11, 23), CoachingStatus.Active);
        TrainingLogPolicy.CheckCheckIn(D(11, 20), D(11, 23), CoachingStatus.Active);
        Assert.Equal(TrainingLogCodes.FutureDay,
            Assert.Throws<DomainException>(() => TrainingLogPolicy.CheckCheckIn(D(11, 25), D(11, 23), CoachingStatus.Active)).Code);
    }

    // @BR-f12-nhat-ky-checkin-006
    [Fact]
    public void BR006_CoachingEnded_CannotCheckIn_PausedCan()
    {
        TrainingLogPolicy.CheckCheckIn(D(11, 23), D(11, 23), CoachingStatus.Paused);
        Assert.Equal(TrainingLogCodes.CoachingEnded,
            Assert.Throws<DomainException>(() => TrainingLogPolicy.CheckCheckIn(D(11, 23), D(11, 23), CoachingStatus.Ended)).Code);
    }

    private static decimal Dec(string text) => decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static void Check(CheckInValues values, bool ok)
    {
        if (ok)
            Assert.NotNull(CheckIn.Record(Student, D(11, 23), values, At(D(11, 23))));
        else
            Assert.Equal("checkin.value_invalid", Rejected(values));
    }
}
```

- [ ] **Step 2: Chạy — đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~CheckInRulesTests"`
Expected: build FAIL — `CheckInValues` không nhận 7 tham số / chưa có `CheckCheckIn`.

- [ ] **Step 3: Cài đặt `CheckIn`**

Trong `backend/src/Coaching.Domain/Tracking/CheckIn.cs`: đổi record và phần kiểm (giữ `Record`/`Correct`/`Apply` cũ, thêm `Note`):

```csharp
/// <summary>Các chỉ số của một check-in ngày (chỉ số nào cũng được trống) + ghi chú (F12).</summary>
public sealed record CheckInValues(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence,
    decimal? WaistCm, string? Note = null);
```

Trong lớp `CheckIn` thêm hằng + thuộc tính và thay `Check`, `Apply`:

```csharp
    public const byte AdherenceMin = 1;
    public const decimal MinWeightKg = 20m;
    public const decimal MaxWeightKg = 300m;
    public const decimal MaxSleepHours = 24m;
    public const int MaxSteps = 100_000;
    public const decimal MinWaistCm = 30m;
    public const decimal MaxWaistCm = 300m;
    public const int NoteMaxLength = 1000;

    /// <summary>F12: ghi chú của học viên cho ngày.</summary>
    public string? Note { get; private set; }

    private void Apply(CheckInValues values, DateTimeOffset at)
    {
        WeightKg = values.WeightKg;
        Steps = values.Steps;
        SleepHours = values.SleepHours;
        TrainingAdherence = values.TrainingAdherence;
        DietAdherence = values.DietAdherence;
        WaistCm = values.WaistCm;
        Note = string.IsNullOrWhiteSpace(values.Note) ? null : values.Note.Trim();
        UpdatedAt = at;
    }

    private static void Check(CheckInValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        // @BR-f12-nhat-ky-checkin-035
        if (values is { WeightKg: null, Steps: null, SleepHours: null, TrainingAdherence: null, DietAdherence: null, WaistCm: null })
            throw new DomainException("checkin.empty", "Nhập ít nhất một chỉ số.");
        // @BR-f12-nhat-ky-checkin-031
        if (values.WeightKg is { } w && (w < MinWeightKg || w > MaxWeightKg || !TwoDecimals(w)))
            throw Invalid("Cân nặng", "từ 20 đến 300 kg");
        // @BR-f12-nhat-ky-checkin-033
        if (values.Steps is { } s && (s < 0 || s > MaxSteps))
            throw Invalid("Bước", "từ 0 đến 100.000");
        // @BR-f12-nhat-ky-checkin-032
        if (values.SleepHours is { } h && (h < 0m || h > MaxSleepHours || !TwoDecimals(h)))
            throw Invalid("Ngủ", "từ 0 đến 24 giờ");
        // @BR-f12-nhat-ky-checkin-030
        if (values.TrainingAdherence is { } t && (t < AdherenceMin || t > AdherenceMax))
            throw Invalid("Tuân thủ tập", "từ 1 đến 10");
        if (values.DietAdherence is { } d && (d < AdherenceMin || d > AdherenceMax))
            throw Invalid("Tuân thủ ăn", "từ 1 đến 10");
        // @BR-f12-nhat-ky-checkin-034
        if (values.WaistCm is { } c && (c < MinWaistCm || c > MaxWaistCm || !TwoDecimals(c)))
            throw Invalid("Vòng eo", "từ 30 đến 300 cm");
        if (values.Note?.Trim() is { Length: > NoteMaxLength })
            throw new DomainException("checkin.note_too_long", "Ghi chú tối đa 1000 ký tự.");
    }

    private static bool TwoDecimals(decimal value) => decimal.Round(value, 2) == value;

    private static DomainException Invalid(string metric, string range) =>
        new("checkin.value_invalid", $"{metric} phải {range}.", metric);
```

Trong `TrainingLogPolicy` thêm:

```csharp
    /// <summary>@BR-f12-nhat-ky-checkin-006 @BR-f12-nhat-ky-checkin-028: check-in không phụ thuộc phase (BR-f12-nhat-ky-checkin-037).</summary>
    public static void CheckCheckIn(DateOnly date, DateOnly today, CoachingStatus coaching)
    {
        if (coaching == CoachingStatus.Ended)
            throw new DomainException(TrainingLogCodes.CoachingEnded, "Bạn đã kết thúc coaching, không ghi thêm được.");
        if (date > today)
            throw new DomainException(TrainingLogCodes.FutureDay, "Chưa tới ngày này.");
    }
```

- [ ] **Step 4: Sửa test F08 vỡ**

Mở `backend/tests/Coaching.Domain.Tests/Tracking/SingleSourceTests.cs`, dòng 51: `weights = [73.1m, 72.9m, 0m]` → `[73.1m, 72.9m, 72.0m]`; tính lại mọi giá trị kỳ vọng dùng mảng đó bằng `ProgressMath.Average` (vd. trung bình 72,67). Quét thêm: `grep -rn "CheckInValues(\|CheckIn.Record(" backend/tests` — mọi chỗ dựng check-in phải có ít nhất một chỉ số, tuân thủ 1–10, cân 20–300 (tech-design reviewer đã xác nhận chỉ `SingleSourceTests` vỡ; nếu thấy chỗ khác, sửa giá trị cho hợp lệ, giữ ý đồ test).

- [ ] **Step 5: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS toàn project.
Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS (không có test Application dựng check-in ngoài giới hạn; nếu có, sửa như Step 4).

- [ ] **Step 6: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/CheckIn.cs backend/src/Coaching.Domain/Tracking/TrainingLogPolicy.cs backend/tests/Coaching.Domain.Tests/Tracking/CheckInRulesTests.cs backend/tests/Coaching.Domain.Tests/Tracking/SingleSourceTests.cs
git commit -m "feat(domain): F12 T4 CheckIn giới hạn chỉ số, tuân thủ 1-10, ghi chú, ít nhất một chỉ số

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 5: Liquibase v0.13.0 + EF mapping + `SessionLogRepository` / `CheckInRepository`

**Files:**
- Create: `database/changelog/v0.13.0/changelog.xml`, `database/changelog/v0.13.0/0001-training-log.xml`, `database/changelog/v0.13.0/scripts/0001-training-log.sql`, `database/changelog/v0.13.0/rollback/0001-training-log.rollback.sql`
- Modify: `database/changelog/db.changelog-master.xml` (include `v0.13.0/changelog.xml` sau v0.12.0)
- Create: `backend/src/Coaching.Domain/Tracking/ISessionLogRepository.cs`, `backend/src/Coaching.Domain/Tracking/ICheckInRepository.cs`
- Create: `backend/src/Coaching.Infrastructure/Persistence/Configurations/ExerciseLogConfiguration.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Configurations/SessionLogConfiguration.cs`, `SetLogConfiguration.cs`, `CheckInConfiguration.cs`
- Create: `backend/src/Coaching.Infrastructure/Tracking/SessionLogRepository.cs`, `backend/src/Coaching.Infrastructure/Tracking/CheckInRepository.cs`
- Modify: `backend/src/Coaching.Infrastructure/DependencyInjection.cs` (đăng ký 2 repo, cạnh `ISessionMoveRepository`)
- Create (test): `backend/tests/Coaching.Api.IntegrationTests/Tracking/TrainingLogPersistenceTests.cs`

**Interfaces:**
- Consumes: Task 1–4 (entity), `AppDbContext` (`SessionLogs`, `CheckIns` DbSet có sẵn), pattern khoá `PhaseRepository.LockProgramAsync` (`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs:106`), `UniqueConstraintException` (`Coaching.Application.Common`).
- Produces: chữ ký Task 5 ở mục "Ghép plan" 1.

(Task hạ tầng — không sở hữu id; hiện thực schema của ADR-001, ADR-002, ADR-006 của F12: ghi comment id đầy đủ trong SQL/config.)

- [ ] **Step 1: Changeset**

`database/changelog/v0.13.0/changelog.xml`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<!-- v0.13.0 = F12 nhật ký buổi tập + check-in ngày. Thêm changeset mới TRƯỚC changeset tag. -->
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <include file="0001-training-log.xml" relativeToChangelogFile="true"/>

  <changeSet id="v0.13.0-tag" author="duc.hm4@kiotviet.com">
    <tagDatabase tag="v0.13.0"/>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.13.0/0001-training-log.xml`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <!-- @ADR-f12-nhat-ky-checkin-001 @ADR-f12-nhat-ky-checkin-002 @ADR-f12-nhat-ky-checkin-006: bản chụp bài, khoá set, ghi chú + CHECK tuân thủ -->
  <changeSet id="v0.13.0-0001-training-log" author="duc.hm4@kiotviet.com">
    <comment>F12: SessionLogs.OriginDate, bảng ExerciseLogs, SetLogs.ExerciseLogId/SetNumber, CheckIns.Note, CK_CheckIns_Adherence</comment>
    <sqlFile path="scripts/0001-training-log.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO" stripComments="false"/>
    <rollback>
      <sqlFile path="rollback/0001-training-log.rollback.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO"/>
    </rollback>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.13.0/scripts/0001-training-log.sql`:

```sql
-- v0.13.0-0001: nhật ký buổi tập + check-in ngày (F12)
-- @ADR-f12-nhat-ky-checkin-001: ngày gốc + bản chụp chỉ tiêu từng bài lúc tạo nhật ký
ALTER TABLE [SessionLogs] ADD [OriginDate] date NULL;
GO
CREATE TABLE [ExerciseLogs] (
    [Id] uniqueidentifier NOT NULL,
    [SessionLogId] uniqueidentifier NOT NULL,
    [Slot] int NOT NULL,
    [ExerciseId] uniqueidentifier NOT NULL,
    [ExerciseName] nvarchar(100) NOT NULL,
    [VideoUrl] nvarchar(2048) NULL,
    [PlannedSets] int NOT NULL,
    [PlannedReps] nvarchar(10) NOT NULL,
    [PlannedRir] nvarchar(10) NOT NULL,
    [RestSeconds] int NOT NULL,
    [CoachNote] nvarchar(500) NULL,
    [ActualRir] tinyint NULL,
    [Note] nvarchar(500) NULL,
    CONSTRAINT [PK_ExerciseLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ExerciseLogs_SessionLogs_SessionLogId] FOREIGN KEY ([SessionLogId]) REFERENCES [SessionLogs] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ExerciseLogs_Exercises_ExerciseId] FOREIGN KEY ([ExerciseId]) REFERENCES [Exercises] ([Id]),
    CONSTRAINT [CK_ExerciseLogs_ActualRir] CHECK ([ActualRir] IS NULL OR [ActualRir] BETWEEN 0 AND 4)
);
GO
CREATE UNIQUE INDEX [UX_ExerciseLogs_SessionLogId_Slot] ON [ExerciseLogs] ([SessionLogId], [Slot]);
GO
-- @ADR-f12-nhat-ky-checkin-002: set khoá theo (bài, số set). FK NO ACTION — tránh multiple cascade paths; set xoá theo SessionLogs
ALTER TABLE [SetLogs] ADD [ExerciseLogId] uniqueidentifier NULL, [SetNumber] int NULL;
GO
ALTER TABLE [SetLogs] ADD
    CONSTRAINT [FK_SetLogs_ExerciseLogs_ExerciseLogId] FOREIGN KEY ([ExerciseLogId]) REFERENCES [ExerciseLogs] ([Id]),
    CONSTRAINT [CK_SetLogs_SetNumber] CHECK ([SetNumber] IS NULL OR [SetNumber] BETWEEN 1 AND 10);
GO
CREATE UNIQUE INDEX [UX_SetLogs_ExerciseLogId_SetNumber] ON [SetLogs] ([ExerciseLogId], [SetNumber]) WHERE [ExerciseLogId] IS NOT NULL;
GO
-- @BR-f12-nhat-ky-checkin-025: lần tập trước theo bài thư viện
CREATE INDEX [IX_SetLogs_ExerciseId] ON [SetLogs] ([ExerciseId]) INCLUDE ([SessionLogId], [Position], [Kg], [Reps]);
GO
-- @ADR-f12-nhat-ky-checkin-006: ghi chú check-in; tuân thủ 1–10 (0 cũ — chỉ dữ liệu test — thành chưa nhập)
ALTER TABLE [CheckIns] ADD [Note] nvarchar(1000) NULL;
GO
UPDATE [CheckIns] SET [TrainingAdherence] = NULL WHERE [TrainingAdherence] = 0;
GO
UPDATE [CheckIns] SET [DietAdherence] = NULL WHERE [DietAdherence] = 0;
GO
ALTER TABLE [CheckIns] ADD CONSTRAINT [CK_CheckIns_Adherence] CHECK (
    ([TrainingAdherence] IS NULL OR [TrainingAdherence] BETWEEN 1 AND 10) AND ([DietAdherence] IS NULL OR [DietAdherence] BETWEEN 1 AND 10));
GO
```

`database/changelog/v0.13.0/rollback/0001-training-log.rollback.sql`:

```sql
-- Rollback v0.13.0-0001 (tuân thủ 0 đã đổi NULL không khôi phục — tech-design §8)
ALTER TABLE [CheckIns] DROP CONSTRAINT IF EXISTS [CK_CheckIns_Adherence];
GO
ALTER TABLE [CheckIns] DROP COLUMN IF EXISTS [Note];
GO
DROP INDEX IF EXISTS [IX_SetLogs_ExerciseId] ON [SetLogs];
GO
DROP INDEX IF EXISTS [UX_SetLogs_ExerciseLogId_SetNumber] ON [SetLogs];
GO
ALTER TABLE [SetLogs] DROP CONSTRAINT IF EXISTS [FK_SetLogs_ExerciseLogs_ExerciseLogId], [CK_SetLogs_SetNumber];
GO
ALTER TABLE [SetLogs] DROP COLUMN IF EXISTS [ExerciseLogId], [SetNumber];
GO
DROP TABLE IF EXISTS [ExerciseLogs];
GO
ALTER TABLE [SessionLogs] DROP COLUMN IF EXISTS [OriginDate];
GO
```

Thêm vào cuối `database/changelog/db.changelog-master.xml` (sau dòng v0.12.0): `  <include file="v0.13.0/changelog.xml" relativeToChangelogFile="true"/>`.

- [ ] **Step 2: Repository interface (Domain)**

`backend/src/Coaching.Domain/Tracking/ISessionLogRepository.cs` và `ICheckInRepository.cs` — đúng chữ ký Task 5 ở mục "Ghép plan" 1, kèm `/// <summary>` (ADR-f12-nhat-ky-checkin-003 cho `GetForUpdateAsync`).

- [ ] **Step 3: Integration test đỏ**

`backend/tests/Coaching.Api.IntegrationTests/Tracking/TrainingLogPersistenceTests.cs` (dùng `ApiFactory` + học viên/phase như `backend/tests/Coaching.Api.IntegrationTests/Tracking/TrackingRepositoryTests.cs` — chép helper dựng học viên + phase Đang chạy + bài thư viện của file đó):

```csharp
// Kiểm:
// 1. ADR001_SessionLogWithSnapshot_RoundTrips: SessionLog.Start(...) với SessionContent 2 bài (ExerciseId là bài thư viện có thật), RecordSet(1,1,26,10),
//    SetActualRir(1, One), SetNote(1,"vai hơi đau") → Add + SaveChanges → scope mới GetAsync(studentId, date): Exercises.Count == 2, OriginDate, ActualRir,
//    Note, SetsOf(ExerciseAt(1)) có đúng 1 set (SetNumber 1, ExerciseLogId khớp).
// 2. BR013_RemoveSet_DeletesRow: GetForUpdateAsync → RemoveSet → SaveChanges → db.Set<SetLog>().CountAsync(s => s.ExerciseLogId == ...) == 0.
// 3. BR020_Skip_DeletesSetRows: như trên với Skip.
// 4. DeleteSessionLog_CascadesExercisesAndSets: xoá dòng SessionLogs bằng ExecuteSqlInterpolated "DELETE FROM SessionLogs WHERE Id = {id}" → không lỗi
//    (không vướng multiple cascade paths), ExerciseLogs/SetLogs của nó còn 0.
// 5. LegacyF08Log_StillReadable: SessionLog.Record(...) với 1 SetEntry → lưu → ITrackingRepository.ListLogsAsync trả set (F08 không đổi).
// 6. ListPastSetsAsync_ReturnsSetsBeforeDate: 2 nhật ký 16/11 và 23/11 cùng bài → ListPastSetsAsync(studentId, 23/11, [exerciseId]) chỉ có set 16/11.
// 7. CheckIn_NoteRoundTrip + ADR006_AdherenceCheckConstraint: CheckIn.Record(..., Note "ăn ngoài") lưu/đọc lại; UPDATE thẳng SQL đặt TrainingAdherence = 0 →
//    ném SqlException (CK_CheckIns_Adherence).
```

Viết đủ 7 test `[Fact]` theo mô tả trên (tên đúng như liệt kê, mỗi test tự dựng dữ liệu, `Assert` đúng các giá trị nêu).

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~TrainingLogPersistenceTests"`
Expected: FAIL (chưa mapping / chưa repo).

- [ ] **Step 4: EF mapping**

`backend/src/Coaching.Infrastructure/Persistence/Configurations/ExerciseLogConfiguration.cs`:

```csharp
using Coaching.Domain.Exercises;
using Coaching.Domain.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f12-nhat-ky-checkin-001: bảng ExerciseLogs (Liquibase v0.13.0-0001 — index/CHECK do Liquibase quản).</summary>
internal sealed class ExerciseLogConfiguration : IEntityTypeConfiguration<ExerciseLog>
{
    public void Configure(EntityTypeBuilder<ExerciseLog> builder)
    {
        builder.ToTable("ExerciseLogs");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Slot).IsRequired();
        builder.Property(e => e.ExerciseName).HasMaxLength(ExerciseLog.ExerciseNameMaxLength).IsRequired();
        builder.Property(e => e.VideoUrl).HasMaxLength(2048);
        builder.Property(e => e.PlannedReps).HasMaxLength(10).IsRequired();
        builder.Property(e => e.PlannedRir).HasMaxLength(10).IsRequired();
        builder.Property(e => e.CoachNote).HasMaxLength(500);
        builder.Property(e => e.ActualRir).HasConversion<byte?>().HasColumnType("tinyint");
        builder.Property(e => e.Note).HasMaxLength(ExerciseLog.NoteMaxLength);
        builder.HasOne<Exercise>().WithMany().HasForeignKey(e => e.ExerciseId).OnDelete(DeleteBehavior.Restrict);
    }
}
```

`SessionLogConfiguration.cs` — thêm sau dòng `Sets`:

```csharp
        builder.Property(l => l.OriginDate);
        // @ADR-f12-nhat-ky-checkin-001: bản chụp bài, xoá theo nhật ký
        builder.HasMany(l => l.Exercises).WithOne().HasForeignKey("SessionLogId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(l => l.Exercises).UsePropertyAccessMode(PropertyAccessMode.Field); // field _exercises
        builder.Ignore(l => l.HasSnapshot);
        builder.Ignore(l => l.Progress);
```

`SetLogConfiguration.cs` — thêm:

```csharp
        builder.Property(s => s.SetNumber);
        // @ADR-f12-nhat-ky-checkin-002: FK tới bài, KHÔNG navigation, NoAction (set xoá theo SessionLogs; _sets là nguồn duy nhất)
        builder.HasOne<ExerciseLog>().WithMany().HasForeignKey(s => s.ExerciseLogId).OnDelete(DeleteBehavior.NoAction);
```

`CheckInConfiguration.cs` — thêm `builder.Property(c => c.Note).HasMaxLength(CheckIn.NoteMaxLength);`.

- [ ] **Step 5: Repository**

`backend/src/Coaching.Infrastructure/Tracking/SessionLogRepository.cs`:

```csharp
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f12-nhat-ky-checkin-003: đọc / khoá / ghi nhật ký của một học viên theo ngày.</summary>
internal sealed class SessionLogRepository(AppDbContext db) : ISessionLogRepository
{
    // @ADR-f12-nhat-ky-checkin-003: khoá dòng nhật ký (UPDLOCK, ROWLOCK) trong transaction của lệnh — chưa có dòng thì không khoá gì (lệnh tạo khoá chương trình)
    public Task<SessionLog?> GetForUpdateAsync(Guid studentId, DateOnly date, CancellationToken ct = default) =>
        db.SessionLogs
            .FromSqlInterpolated($"SELECT * FROM [SessionLogs] WITH (UPDLOCK, ROWLOCK) WHERE [StudentId] = {studentId} AND [Date] = {date}")
            .Include(l => l.Exercises)
            .Include(l => l.Sets)
            .AsSplitQuery()
            .SingleOrDefaultAsync(ct);

    public Task<SessionLog?> GetAsync(Guid studentId, DateOnly date, CancellationToken ct = default) =>
        db.SessionLogs.AsNoTracking()
            .Where(l => l.StudentId == studentId && l.Date == date)
            .Include(l => l.Exercises)
            .Include(l => l.Sets)
            .AsSplitQuery()
            .SingleOrDefaultAsync(ct);

    // @BR-f12-nhat-ky-checkin-025: mọi set trước ngày của các bài (mọi phase) — một truy vấn, IX_SetLogs_ExerciseId
    public async Task<IReadOnlyList<PastSet>> ListPastSetsAsync(Guid studentId, DateOnly before, IReadOnlyCollection<Guid> exerciseIds,
        CancellationToken ct = default) =>
        await db.SessionLogs.AsNoTracking()
            .Where(l => l.StudentId == studentId && l.Date < before)
            .SelectMany(l => l.Sets.Where(s => exerciseIds.Contains(s.ExerciseId)),
                (l, s) => new PastSet(s.ExerciseId, l.Date, s.Position, s.Kg, s.Reps))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SessionLog>> ListBetweenAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.SessionLogs.AsNoTracking()
            .Where(l => l.StudentId == studentId && l.Date >= from && l.Date <= to)
            .OrderBy(l => l.Date)
            .ToListAsync(ct);

    public void Add(SessionLog log) => db.SessionLogs.Add(log);
}
```

`backend/src/Coaching.Infrastructure/Tracking/CheckInRepository.cs`:

```csharp
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f12-nhat-ky-checkin-006: check-in theo (học viên, ngày) — UX_CheckIns_StudentId_Date.</summary>
internal sealed class CheckInRepository(AppDbContext db) : ICheckInRepository
{
    public Task<CheckIn?> GetForUpdateAsync(Guid studentId, DateOnly date, CancellationToken ct = default) =>
        db.CheckIns.SingleOrDefaultAsync(c => c.StudentId == studentId && c.Date == date, ct);

    public async Task<IReadOnlyList<CheckIn>> ListAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.CheckIns.AsNoTracking()
            .Where(c => c.StudentId == studentId && c.Date >= from && c.Date <= to)
            .OrderBy(c => c.Date)
            .ToListAsync(ct);

    public void Add(CheckIn checkIn) => db.CheckIns.Add(checkIn);
}
```

`backend/src/Coaching.Infrastructure/DependencyInjection.cs` (cạnh dòng `ISessionMoveRepository`):

```csharp
        services.AddScoped<ISessionLogRepository, SessionLogRepository>(); // @ADR-f12-nhat-ky-checkin-003
        services.AddScoped<ICheckInRepository, CheckInRepository>(); // @ADR-f12-nhat-ky-checkin-006
```

- [ ] **Step 6: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~TrainingLogPersistenceTests|FullyQualifiedName~Tracking"`
Expected: PASS (7 test mới + test F08 `Tracking` cũ). Testcontainers chạy Liquibase changelog đầy đủ (như các bản trước).

- [ ] **Step 7: Commit**

```bash
git add database/changelog/v0.13.0 database/changelog/db.changelog-master.xml backend/src/Coaching.Domain/Tracking/ISessionLogRepository.cs backend/src/Coaching.Domain/Tracking/ICheckInRepository.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/ExerciseLogConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/SessionLogConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/SetLogConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/CheckInConfiguration.cs backend/src/Coaching.Infrastructure/Tracking/SessionLogRepository.cs backend/src/Coaching.Infrastructure/Tracking/CheckInRepository.cs backend/src/Coaching.Infrastructure/DependencyInjection.cs backend/tests/Coaching.Api.IntegrationTests/Tracking/TrainingLogPersistenceTests.cs
git commit -m "feat(db): F12 T5 Liquibase v0.13.0 ExerciseLogs, khoá set, ghi chú check-in + repository

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 6: `GET /api/client/me/session-logs/{date}` + `StudentPlanReader.LoadDayAsync` + DTO + cô lập dữ liệu; tách tag living doc

**Files:**
- Modify: `backend/src/Coaching.Application/Client/StudentPlanReader.cs` (`StudentDayView`, `LoadDayAsync`)
- Create: `backend/src/Coaching.Application/Client/MyTrackingDtos.cs`, `MyTrackingErrors.cs`, `Queries/GetMySessionLog.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs` (`services.AddScoped<GetMySessionLogHandler>();`)
- Create: `backend/src/Coaching.Api/Controllers/Client/MyTrackingController.cs`
- Modify: `backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs` (thêm `MyLogExerciseDto.CoachNote`, `MyLogExerciseDto.Note` vào `PlanNotesForStudent`, comment "ghi chú giáo án cho học viên / ghi chú do học viên viết — ADR-f12-nhat-ky-checkin-008")
- Create (test): `backend/tests/Coaching.Application.Tests/Client/GetMySessionLogHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Client/MySessionLogApiTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Client/TrackingRequests.cs`
- Create (acceptance): `backend/tests/Coaching.Acceptance/Support/MyTrackingApi.cs`, `backend/tests/Coaching.Acceptance/Steps/SessionLogSteps.cs`
- Modify: `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature` (tách tag, gỡ tag theo bảng)

**Interfaces:**
- Consumes: `StudentPlanReader.LoadAsync/LoadPhaseAsync`, `StudentContext`, `StudentPhaseView`, `StudentPhases.HasContent` (F11), `ISessionLogRepository` (Task 5), `TrainingLogPolicy` (Task 3), `SessionLogHistory` (Task 3), `ActualRirText` (Task 2), `ClientControllerBase`, `ToActionResult(this)` (`Coaching.Api.Common`), `PhaseErrors.NotFound`.
- Produces: `StudentDayView`, `LoadDayAsync`, DTO, `MyTrackingErrors`, `GetMySessionLogHandler.HandleAsync(DateOnly date, CancellationToken ct)`, `MyTrackingController`, acceptance `MyTrackingApi` (Task 7–9 thêm phương thức).

**Owns:** @ADR-f12-nhat-ky-checkin-004, @ADR-f12-nhat-ky-checkin-008

(Phủ NFR-f12-nhat-ky-checkin-001, NFR-f12-nhat-ky-checkin-002.)

- [ ] **Step 1: DTO + lỗi**

`backend/src/Coaching.Application/Client/MyTrackingDtos.cs`:

```csharp
namespace Coaching.Application.Client;

// @ADR-f12-nhat-ky-checkin-008: DTO RIÊNG phía học viên cho nhật ký / check-in — không có ghi chú hồ sơ, lý do / người sửa phiên bản, mục tiêu phase tiếp
// theo (NFR-f12-nhat-ky-checkin-002). Ngày nghiệp vụ là DateOnly (JSON "yyyy-MM-dd").

public sealed record MyLogSetDto(int Number, decimal? Kg, int Reps);

public sealed record MyPreviousSetDto(decimal? Kg, int? Reps);

public sealed record MyPreviousDto(DateOnly Date, IReadOnlyList<MyPreviousSetDto> Sets);

/// <summary>ActualRir: "0" | "1" | "2" | "3" | "4+" | null. CoachNote: ghi chú giáo án của bài; Note: ghi chú do học viên viết.</summary>
public sealed record MyLogExerciseDto(int Slot, Guid ExerciseId, string Name, string? VideoUrl, int PlannedSets, string PlannedReps,
    string PlannedRir, int RestSeconds, string? CoachNote, string? ActualRir, string? Note, IReadOnlyList<MyLogSetDto> Sets, decimal Volume,
    MyPreviousDto? Previous);

public sealed record MyLogProgressDto(int Logged, int Total);

/// <summary>Status: "NotStarted" | "Draft" | "Completed" | "Skipped". BlockedCode: mã lỗi khi CanEdit = false.</summary>
public sealed record MySessionLogDto(DateOnly Date, DateOnly Origin, Guid PhaseId, string PhaseName, int? WeekNumber, string SessionName,
    string Status, MyLogProgressDto Progress, DateTimeOffset? SavedAt, bool CanEdit, string? BlockedCode, IReadOnlyList<MyLogExerciseDto> Exercises);

/// <summary>Trả sau mỗi lệnh ghi nhật ký. ExerciseVolume: volume bài vừa sửa (null với lệnh trạng thái).</summary>
public sealed record MySessionLogSummaryDto(string Status, MyLogProgressDto Progress, DateTimeOffset SavedAt, decimal? ExerciseVolume);
```

`backend/src/Coaching.Application/Client/MyTrackingErrors.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client;

/// <summary>Lỗi API nhật ký / check-in (tech-design §3): mã Domain → 400 / 404 / 409.</summary>
public static class MyTrackingErrors
{
    public static readonly Error SlotInvalid = new("training_log.exercise_not_found", "Bài không có trong buổi này.", ErrorKind.NotFound);

    public static readonly Error StatusInvalid = new("session_log.status_invalid", "Trạng thái buổi không hợp lệ.", ErrorKind.Validation);

    public static readonly Error NoSession = new(TrainingLogCodes.NoSession, "Ngày này không có buổi tập.", ErrorKind.NotFound);

    private static readonly IReadOnlyDictionary<string, ErrorKind> Kinds = new Dictionary<string, ErrorKind>
    {
        [TrainingLogCodes.CoachingEnded] = ErrorKind.Conflict,
        [TrainingLogCodes.PhaseNotRunning] = ErrorKind.Conflict,
        [TrainingLogCodes.FutureDay] = ErrorKind.Validation,
        [TrainingLogCodes.NoSession] = ErrorKind.NotFound,
        [TrainingLogCodes.ExerciseNotFound] = ErrorKind.NotFound,
        [TrainingLogCodes.NotEditable] = ErrorKind.Conflict,
        ["session_log.no_sets"] = ErrorKind.Conflict,
    };

    /// <summary>Lỗi Domain → Error giữ mã + câu báo; mã không có trong bảng (set_log.*, exercise_log.*, checkin.*) → 400.</summary>
    public static Error From(DomainException e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return new Error(e.Code, e.Message, Kinds.TryGetValue(e.Code, out var kind) ? kind : ErrorKind.Validation);
    }
}
```

- [ ] **Step 2: `LoadDayAsync`**

Thêm vào `backend/src/Coaching.Application/Client/StudentPlanReader.cs`:

```csharp
/// <summary>@ADR-f12-nhat-ky-checkin-004: phase có nội dung chứa ngày + buổi dự kiến của ngày (null = ngày không có buổi).</summary>
public sealed record StudentDayView(StudentPhaseView Phase, StudentSession? Session);
```

và trong lớp:

```csharp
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
```

- [ ] **Step 3: Handler test đỏ**

`backend/tests/Coaching.Application.Tests/Client/GetMySessionLogHandlerTests.cs` — dùng fake trong `backend/tests/Coaching.Application.Tests/Client/ClientFakes.cs` (F11: học viên theo token, `IPhaseRepository`, `ITrackingRepository`, `IClock`); thêm vào `ClientFakes.cs` một `FakeSessionLogRepository : ISessionLogRepository` (danh sách `SessionLog` trong bộ nhớ; `ListPastSetsAsync` dựng `PastSet` từ `Sets` của các log có `Date < before`). Test:

```csharp
// @ADR-f12-nhat-ky-checkin-004 — chưa có nhật ký: Status "NotStarted", bài từ nội dung buổi (Slot 1…n), CanEdit true, Progress (0, n)
// @BR-f12-nhat-ky-checkin-007 — có nhật ký: bài lấy từ bản chụp (Exercises của log), không phải nội dung phase hiện tại
// @BR-f12-nhat-ky-checkin-025 — Previous của bài = SessionLogHistory.Previous (ngày + set), bài chưa ghi → null
// @BR-f12-nhat-ky-checkin-026 — Volume = SessionLogHistory.Volume
// @BR-f12-nhat-ky-checkin-003 — phase Tạm dừng, ngày chưa có nhật ký: CanEdit false, BlockedCode "training_log.phase_not_running"
// @BR-f12-nhat-ky-checkin-005 — coaching Đã kết thúc, có nhật ký: CanEdit false, BlockedCode "training_log.coaching_ended", vẫn trả set
// ngày nghỉ, không có nhật ký → 404 training_log.no_session; nhật ký F08 cũ (Record) → CanEdit false, BlockedCode "training_log.not_editable",
// bài dựng từ set (tên bài theo ExerciseName, kế hoạch rỗng: PlannedSets 0, PlannedReps "", PlannedRir "")
```

Viết mỗi dòng trên thành một `[Fact]` tên `ADR004_NotStarted_PreviewFromSession`, `BR007_ExistingLog_UsesSnapshot`, `BR025_PreviousPerExercise`, `BR026_VolumePerExercise`, `BR003_PausedPhase_NewLogBlocked`, `BR005_CoachingEnded_ReadOnly`, `RestDay_NoLog_NotFound`, `LegacyLog_ReadOnly`.

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~GetMySessionLogHandlerTests"` → FAIL (chưa có handler).

- [ ] **Step 4: Handler**

`backend/src/Coaching.Application/Client/Queries/GetMySessionLog.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @ADR-f12-nhat-ky-checkin-004 @ADR-f12-nhat-ky-checkin-008: GET /api/client/me/session-logs/{date} — nhật ký của học viên (token) ở một ngày; chưa có
/// thì xem trước buổi dự kiến. NFR-f12-nhat-ky-checkin-001: nhật ký tìm theo (StudentId từ token, ngày).
/// </summary>
public sealed class GetMySessionLogHandler(StudentPlanReader reader, ISessionLogRepository logs)
{
    public async Task<Result<MySessionLogDto>> HandleAsync(DateOnly date, CancellationToken ct = default)
    {
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var student = context.Student;

        var log = await logs.GetAsync(student.Id, date, ct);
        var day = await reader.LoadDayAsync(context, date, log?.PhaseId, ct);
        if (day is null || (log is null && day.Session is null))
            return MyTrackingErrors.NoSession;

        var schedule = day.Phase.Schedule;
        var blocked = Blocked(() =>
        {
            if (log is null)
                TrainingLogPolicy.CheckStart(schedule, date, student.CoachingStatus);
            else
                TrainingLogPolicy.CheckEdit(log, student.CoachingStatus);
        });

        var exercises = log is { HasSnapshot: true }
            ? log.Exercises.Select(e => (e.Slot, e.ExerciseId, e.ExerciseName, e.VideoUrl, e.PlannedSets, e.PlannedReps, e.PlannedRir, e.RestSeconds,
                e.CoachNote, Rir: ActualRirText.Format(e.ActualRir), e.Note, Sets: log.SetsOf(e), Volume: SessionLogHistory.Volume(log, e))).ToList()
            : log is not null
                ? Legacy(log)
                : day.Session!.Content.Exercises.Select((e, i) => (Slot: i + 1, e.ExerciseId, ExerciseName: e.Snapshot.Name, e.Snapshot.VideoUrl,
                    PlannedSets: e.Dose.Sets, PlannedReps: e.Dose.Reps, PlannedRir: e.Dose.Rir, RestSeconds: e.Dose.RestSeconds, CoachNote: e.Note,
                    Rir: (string?)null, Note: (string?)null, Sets: (IReadOnlyList<SetLog>)[], Volume: 0m)).ToList();

        // @BR-f12-nhat-ky-checkin-025: lần trước — một truy vấn cho mọi bài của buổi
        var past = await logs.ListPastSetsAsync(student.Id, date, exercises.Select(e => e.ExerciseId).Distinct().ToList(), ct);
        var items = exercises.Select(e => new MyLogExerciseDto(e.Slot, e.ExerciseId, e.ExerciseName, e.VideoUrl, e.PlannedSets, e.PlannedReps,
                e.PlannedRir, e.RestSeconds, e.CoachNote, e.Rir, e.Note,
                e.Sets.Select(s => new MyLogSetDto(s.SetNumber ?? 0, s.Kg, s.Reps ?? 0)).ToList(), e.Volume,
                SessionLogHistory.Previous(e.ExerciseId, date, past) is { } p
                    ? new MyPreviousDto(p.Date, p.Sets.Select(s => new MyPreviousSetDto(s.Kg, s.Reps)).ToList())
                    : null))
            .ToList();

        var progress = log is null ? new MyLogProgressDto(0, items.Count) : new MyLogProgressDto(log.Progress.Logged, log.Progress.Total);
        var phase = day.Phase.Phase;
        return new MySessionLogDto(date, log?.OriginDate ?? day.Session?.Origin ?? date, phase.Id, phase.Name, schedule.WeekOf(date),
            log?.SessionName ?? day.Session!.Content.Name, log?.Status.ToString() ?? "NotStarted", progress, log?.UpdatedAt, blocked is null, blocked,
            items);
    }

    private static string? Blocked(Action check)
    {
        try
        {
            check();
            return null;
        }
        catch (DomainException e)
        {
            return e.Code;
        }
    }

    // nhật ký F08 cũ: bài dựng từ set theo ExerciseId, không có chỉ tiêu
    private static List<(int Slot, Guid ExerciseId, string ExerciseName, string? VideoUrl, int PlannedSets, string PlannedReps, string PlannedRir,
        int RestSeconds, string? CoachNote, string? Rir, string? Note, IReadOnlyList<SetLog> Sets, decimal Volume)> Legacy(SessionLog log) =>
        log.Sets.GroupBy(s => s.ExerciseId)
            .Select((g, i) => (i + 1, g.Key, g.First().ExerciseName, (string?)null, 0, "", "", 0, (string?)null, (string?)null, (string?)null,
                (IReadOnlyList<SetLog>)g.ToList(), ProgressMath.Volume(g)))
            .ToList();
}
```

> Ghi chú cho implementer: nếu biên dịch phàn nàn kiểu tuple khác nhau giữa ba nhánh, tách một record nội bộ `LogExerciseRow(...)` cùng 13 trường và dựng ba nhánh bằng nó — giữ nguyên hành vi.

`backend/src/Coaching.Api/Controllers/Client/MyTrackingController.cs`:

```csharp
using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F12 — nhật ký buổi tập và check-in của học viên đang đăng nhập (StudentOnly; coach → 403). NFR-f12-nhat-ky-checkin-001: không nhận StudentId.
/// @ADR-f12-nhat-ky-checkin-004: theo ngày "yyyy-MM-dd".
/// </summary>
public sealed class MyTrackingController(GetMySessionLogHandler getLog) : ClientControllerBase
{
    [HttpGet("~/api/client/me/session-logs/{date}")]
    [ProducesResponseType<MySessionLogDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SessionLog(DateOnly date, CancellationToken cancellationToken) =>
        (await getLog.HandleAsync(date, cancellationToken)).ToActionResult(this);
}
```

`DependencyInjection.cs` (Application): `services.AddScoped<GetMySessionLogHandler>(); // @ADR-f12-nhat-ky-checkin-004`.

- [ ] **Step 5: Integration test (cô lập)**

`backend/tests/Coaching.Api.IntegrationTests/Client/TrackingRequests.cs`: `SessionLogUrl(DateOnly date) => $"/api/client/me/session-logs/{date:yyyy-MM-dd}"`, `SetUrl(date, slot, n)`, `ExerciseUrl(date, slot)`, `StatusUrl(date)`, `CheckInUrl(date)`.
`backend/tests/Coaching.Api.IntegrationTests/Client/MySessionLogApiTests.cs` (dùng `ClientRequests.StudentAsync`, `ClientRequests.RunningTodayAsync` của F11):

```csharp
// NFR001_OtherStudentsLog_NotVisible: học viên B ghi nhật ký hôm nay qua DB (SessionLog.Start + RecordSet), học viên A GET ngày đó → 404 hoặc
//   status "NotStarted" của chính A (A không có phase → 404 training_log.no_session); JSON của A không chứa set của B.
// NFR001_Coach_Forbidden: token coach GET /api/client/me/session-logs/{today} → 403.
// NFR002_NoInternalNotes: học viên có InternalNote "Hay bỏ buổi chân", phase có Bản 2 lý do "Học viên kêu đau vai" → GET nhật ký hôm nay: chuỗi JSON
//   không chứa hai câu đó, không có "createdByUserId"/"reason".
// ADR004_TodayPreview_200: học viên có phase Đang chạy buổi hôm nay → 200, status "NotStarted", exercises.Count == số bài.
```

Viết 4 `[Fact]` đúng tên trên. Sửa `ClientDtoTests.PlanNotesForStudent` như mục Files.

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MySessionLogApiTests|FullyQualifiedName~ClientDtoTests"` → PASS.

- [ ] **Step 6: Living doc — tách tag + acceptance**

1. Trong `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature`: xoá dòng 1 (`@ignore @chua-lam-f12`); chèn `    @ignore @chua-lam-f12` ngay trên mỗi dòng `    @api`, `    @web`, `    @manual`:
   ```bash
   f=features/hoc-vien/nhat-ky/nhat-ky-checkin.feature
   sed -i '1{/^@ignore @chua-lam-f12$/d}' "$f"
   awk '/^    @(api|web|manual)$/ { print "    @ignore @chua-lam-f12" } { print }' "$f" > "$f.tmp" && mv "$f.tmp" "$f"
   ```
2. `backend/tests/Coaching.Acceptance/Support/MyTrackingApi.cs`: lớp dùng `AcceptanceContext` + token học viên hiện tại (như `MyPlanApi` của F11, file `backend/tests/Coaching.Acceptance/Support/MyPlanApi.cs`): `Task<MySessionLogDto> SessionLogAsync(DateOnly date)`, `Task<HttpResponseMessage> TrySessionLogAsync(DateOnly date)`, thuộc tính `LastLog`, `LastResponse`.
3. `backend/tests/Coaching.Acceptance/Steps/SessionLogSteps.cs`: bind đúng các câu Task 6 ở mục "Ghép plan" 3, gồm các Given dựng buổi (`buổi "…" của phase đó có 5 bài, bài đầu là "…" 3 set 8–10 reps` — sửa nội dung buổi trước khi phát hành bằng `PhaseSessionApi`/`SessionExerciseSteps` sẵn có: buổi thứ Hai gồm Incline dumbbell press 3×8-10, Machine shoulder press, Cable lateral raise, Pec deck, Overhead cable triceps extension (tạo bài thư viện nếu chưa có); `buổi "…" của phase đó có bài thứ 4 là "…"`, `buổi "…" của phase đó có bài "…"` (thêm bài vào buổi bằng cùng API)), When `học viên xem nhật ký buổi "…" ngày "…"`, Then `buổi "…" ngày "…" ở trạng thái "Chưa ghi"` (Status "NotStarted"), `dữ liệu học viên nhận không chứa "…", "…" hay người sửa phiên bản`. Câu `học viên "…" đã ghi nhật ký buổi "…" ngày "…"` cần PUT (Task 7) nên bind ở Task 7; hai scenario NFR-001 về nhật ký gỡ tag ở Task 7.
4. Gỡ tag (hàm `untag` mục Global Constraints):
   - "Buổi chưa ghi gì ở trạng thái Chưa ghi"
   - "Nhật ký học viên nhận không có ghi chú nội bộ"
5. Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"` → PASS. Ghi `grep -c "@chua-lam-f12" features/hoc-vien/nhat-ky/nhat-ky-checkin.feature` vào report.

- [ ] **Step 7: Commit**

```bash
git add backend/src/Coaching.Application/Client/StudentPlanReader.cs backend/src/Coaching.Application/Client/MyTrackingDtos.cs backend/src/Coaching.Application/Client/MyTrackingErrors.cs backend/src/Coaching.Application/Client/Queries/GetMySessionLog.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Client/MyTrackingController.cs backend/tests/Coaching.Application.Tests/Client backend/tests/Coaching.Api.IntegrationTests/Client/MySessionLogApiTests.cs backend/tests/Coaching.Api.IntegrationTests/Client/TrackingRequests.cs backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs backend/tests/Coaching.Acceptance/Support/MyTrackingApi.cs backend/tests/Coaching.Acceptance/Steps/SessionLogSteps.cs features/hoc-vien/nhat-ky/nhat-ky-checkin.feature
git commit -m "feat(client): F12 T6 GET nhật ký theo ngày, LoadDayAsync, DTO học viên, cô lập dữ liệu

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 7: `SessionLogWriter` + `PUT` / `DELETE` set (hai đường khoá, đồng thời)

**Files:**
- Create: `backend/src/Coaching.Application/Client/Commands/SessionLogWriter.cs`, `Commands/SaveMySet.cs`, `Commands/DeleteMySet.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs` (`SessionLogWriter`, `SaveMySetHandler`, `DeleteMySetHandler` — scoped)
- Modify: `backend/src/Coaching.Api/Controllers/Client/MyTrackingController.cs` (2 action)
- Create (test): `backend/tests/Coaching.Application.Tests/Client/SaveMySetHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Client/MySetApiTests.cs`
- Modify (acceptance): `backend/tests/Coaching.Acceptance/Support/MyTrackingApi.cs`, `backend/tests/Coaching.Acceptance/Steps/SessionLogSteps.cs`, feature (gỡ tag)

**Interfaces:**
- Consumes: Task 1–6; `IPhaseRepository.LockProgramAsync`, `IPhaseRepository.GetAsync(id, coachId)`, `ISessionMoveRepository.ListForUpdateAsync` (F11), `IUnitOfWork.ExecuteInTransactionAsync<T>`, `UniqueConstraintException`, `IClock`.
- Produces: `SessionLogWriter.WriteAsync(DateOnly date, Action<SessionLog, DateTimeOffset> change, Func<SessionLog, decimal?>? volume = null, CancellationToken ct = default)`; `SaveMySetHandler.HandleAsync(DateOnly date, int slot, int setNumber, SaveSetCommand command, CancellationToken ct)`, `SaveSetCommand(decimal? Kg, int? Reps)`; `DeleteMySetHandler.HandleAsync(DateOnly date, int slot, int setNumber, CancellationToken ct)`.

**Owns:** @BR-f12-nhat-ky-checkin-011, @BR-f12-nhat-ky-checkin-038 | @ADR-f12-nhat-ky-checkin-002, @ADR-f12-nhat-ky-checkin-003

(Phủ NFR-f12-nhat-ky-checkin-003, NFR-f12-nhat-ky-checkin-004.)

- [ ] **Step 1: Test đỏ**

`backend/tests/Coaching.Application.Tests/Client/SaveMySetHandlerTests.cs` (fake như Task 6, thêm fake `IUnitOfWork` chạy thẳng delegate và đếm `LockProgramAsync`):

```csharp
// ADR003_NoLog_LocksProgramThenStarts: chưa có nhật ký → LockProgramAsync gọi 1 lần, log mới được Add, set 1 lưu, Status "Draft", Progress (1, 5)
// ADR003_ExistingLog_NoProgramLock: có nhật ký → LockProgramAsync 0 lần, set cập nhật
// BR011_SameSetTwice_LastWins: PUT set 3 (26×9) rồi (26×8) → một set, reps 8
// BR003_PausedPhase_NoLog_409: phase Tạm dừng, chưa có nhật ký → Error "training_log.phase_not_running", Kind Conflict, không Add
// BR002_Future_400: ngày mai → "training_log.future_day"
// Validator: Reps null → "set_log.reps_required" (400)
```

`backend/tests/Coaching.Api.IntegrationTests/Client/MySetApiTests.cs`:

```csharp
// NFR004_ConcurrentFirstSets_OneLogBothSets: hai PUT song song (Task.WhenAll) set 1 và set 2 cùng bài cho ngày chưa có nhật ký → cả hai 200, DB có đúng
//   một SessionLogs của (StudentId, ngày) với 2 SetLogs.
// NFR004_ConcurrentSameSet_OneRow: hai PUT song song set 3 (26×9) và (26×8) → một dòng SetLogs (ExerciseLogId, SetNumber 3), reps là 8 hoặc 9.
// NFR001_OtherStudentsPhase_NotFound: học viên A PUT set cho ngày chỉ B có buổi (A không phase) → 404 training_log.no_session; B không có nhật ký mới.
// BR038_EditPastSet_CoachProgressRecalculated: tạo nhật ký 1 set 26×10 hôm nay, PUT sửa 28×10 → GET tiến độ phase phía admin
//   (/api/admin/students/{id}/phases/{phaseId}/progress — endpoint F08) có volume bài = 280.
// DeleteSet_200_ProgressUpdated: DELETE set → 200, progress.logged giảm.
// NFR003_SaveSet_Under300ms_Smoke: đo 20 PUT liên tiếp trên nhật ký đã có, p95 < 300 ms (Stopwatch, bỏ qua lần đầu).
```

Run cả hai filter → FAIL.

- [ ] **Step 2: `SessionLogWriter`**

`backend/src/Coaching.Application/Client/Commands/SessionLogWriter.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

/// <summary>
/// @ADR-f12-nhat-ky-checkin-003: đường ghi chung của mọi lệnh nhật ký. Đọc học viên + phase của ngày NGOÀI transaction (LoadAsync có thể tự chạy
/// PhaseActivation trong transaction riêng — như MoveMySessionHandler). Trong transaction: khoá dòng nhật ký (UPDLOCK); chưa có → khoá chương trình
/// (tuần tự với dời buổi F11, tạm dừng / kết thúc F10), nạp lại phase + lần dời, đọc lại nhật ký (request khác có thể vừa tạo), kiểm CheckStart rồi Start;
/// có → CheckEdit. Sau đó áp <c>change</c>, lưu. NFR-f12-nhat-ky-checkin-004: va unique (hiếm — đã khoá) → chạy lại một lần.
/// </summary>
public sealed class SessionLogWriter(
    StudentPlanReader reader,
    IPhaseRepository phases,
    ISessionMoveRepository moves,
    ISessionLogRepository logs,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<MySessionLogSummaryDto>> WriteAsync(DateOnly date, Action<SessionLog, DateTimeOffset> change,
        Func<SessionLog, decimal?>? volume = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var student = context.Student;
        var existing = await logs.GetAsync(student.Id, date, ct);
        var day = await reader.LoadDayAsync(context, date, existing?.PhaseId, ct);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await unitOfWork.ExecuteInTransactionAsync<MySessionLogSummaryDto>(async token =>
                {
                    var now = clock.UtcNow;
                    var log = await logs.GetForUpdateAsync(student.Id, date, token);
                    try
                    {
                        if (log is null)
                        {
                            if (day is null)
                                return MyTrackingErrors.NoSession;
                            var phaseId = day.Phase.Phase.Id;
                            // @ADR-f12-nhat-ky-checkin-003: khoá chương trình rồi mới nạp — thấy lần dời / trạng thái phase mới nhất
                            await phases.LockProgramAsync(day.Phase.Phase.ProgramId, token);
                            if (await phases.GetAsync(phaseId, student.CoachId, token) is not { } phase || phase.StudentId != student.Id)
                                return MyTrackingErrors.NoSession;
                            log = await logs.GetForUpdateAsync(student.Id, date, token);
                            if (log is null)
                            {
                                var schedule = StudentSchedule.Of(phase, await moves.ListForUpdateAsync(phaseId, token), context.Today);
                                var session = TrainingLogPolicy.CheckStart(schedule, date, student.CoachingStatus);
                                log = SessionLog.Start(student.Id, phase.Id, date, session.Origin, session.Content, now);
                                logs.Add(log);
                            }
                            else
                                TrainingLogPolicy.CheckEdit(log, student.CoachingStatus);
                        }
                        else
                            TrainingLogPolicy.CheckEdit(log, student.CoachingStatus);

                        change(log, now);
                    }
                    catch (DomainException e)
                    {
                        return MyTrackingErrors.From(e);
                    }
                    await unitOfWork.SaveChangesAsync(token);
                    return new MySessionLogSummaryDto(log.Status.ToString(), new MyLogProgressDto(log.Progress.Logged, log.Progress.Total),
                        log.UpdatedAt, volume?.Invoke(log));
                }, ct);
            }
            catch (UniqueConstraintException) when (attempt == 0)
            {
                // NFR-f12-nhat-ky-checkin-004: request khác vừa tạo nhật ký / set → lần hai đi đường sửa
            }
        }
    }
}
```

- [ ] **Step 3: Handler set + controller**

`backend/src/Coaching.Application/Client/Commands/SaveMySet.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

/// <summary>Thân PUT …/exercises/{slot}/sets/{setNumber}.</summary>
public sealed record SaveSetCommand(decimal? Kg, int? Reps);

/// <summary>@ADR-f12-nhat-ky-checkin-002 @BR-f12-nhat-ky-checkin-011: lưu MỘT set ngay khi ghi (idempotent theo khoá bài + số set — lần lưu sau thắng).</summary>
public sealed class SaveMySetHandler(SessionLogWriter writer)
{
    public Task<Result<MySessionLogSummaryDto>> HandleAsync(DateOnly date, int slot, int setNumber, SaveSetCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return writer.WriteAsync(date,
            (log, at) => log.RecordSet(slot, setNumber, command.Kg, command.Reps, at),
            log => SessionLogHistory.Volume(log, log.ExerciseAt(slot)), ct);
    }
}
```

`backend/src/Coaching.Application/Client/Commands/DeleteMySet.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

/// <summary>@BR-f12-nhat-ky-checkin-013: xoá một set (bỏ "Xong" trên web — ADR-f12-nhat-ky-checkin-009).</summary>
public sealed class DeleteMySetHandler(SessionLogWriter writer)
{
    public Task<Result<MySessionLogSummaryDto>> HandleAsync(DateOnly date, int slot, int setNumber, CancellationToken ct = default) =>
        writer.WriteAsync(date, (log, at) => log.RemoveSet(slot, setNumber, at), log => SessionLogHistory.Volume(log, log.ExerciseAt(slot)), ct);
}
```

`MyTrackingController` — thêm tham số `SaveMySetHandler saveSet, DeleteMySetHandler deleteSet` và:

```csharp
    // @ADR-f12-nhat-ky-checkin-002: một request mỗi set (auto-save)
    [HttpPut("~/api/client/me/session-logs/{date}/exercises/{slot:int}/sets/{setNumber:int}")]
    [ProducesResponseType<MySessionLogSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveSet(DateOnly date, int slot, int setNumber, [FromBody] SaveSetCommand command, CancellationToken cancellationToken) =>
        (await saveSet.HandleAsync(date, slot, setNumber, command, cancellationToken)).ToActionResult(this);

    [HttpDelete("~/api/client/me/session-logs/{date}/exercises/{slot:int}/sets/{setNumber:int}")]
    [ProducesResponseType<MySessionLogSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteSet(DateOnly date, int slot, int setNumber, CancellationToken cancellationToken) =>
        (await deleteSet.HandleAsync(date, slot, setNumber, cancellationToken)).ToActionResult(this);
```

DI (Application): `services.AddScoped<SessionLogWriter>(); services.AddScoped<SaveMySetHandler>(); services.AddScoped<DeleteMySetHandler>();` (comment `// @ADR-f12-nhat-ky-checkin-003`).

- [ ] **Step 4: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~SaveMySetHandlerTests"` → PASS.
Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MySetApiTests"` → PASS.

- [ ] **Step 5: Acceptance + gỡ tag**

`MyTrackingApi`: `Task<HttpResponseMessage> SaveSetAsync(DateOnly date, int slot, int setNumber, decimal? kg, int? reps)`, `DeleteSetAsync(...)`, helper tìm `slot` theo tên bài (`SessionLogAsync(date)` rồi `Exercises.Single(e => e.Name == name).Slot`), `LastError` (mã ProblemDetails). `SessionLogSteps` bind các câu của Task 7 (mục "Ghép plan" 3). Câu `học viên bị từ chối vì …`: một binding `^học viên bị từ chối vì (.+)$` ánh xạ lý do → mã:

| Lý do trong feature | Mã |
|---|---|
| `ngày "…" không có buổi tập` | `training_log.no_session` |
| `ngày "…" chưa tới` | `training_log.future_day` |
| `phase không đang chạy` | `training_log.phase_not_running` |
| `đã kết thúc coaching` | `training_log.coaching_ended` |
| `kg không hợp lệ` | `set_log.kg_invalid` |
| `reps không hợp lệ` | `set_log.reps_invalid` |
| `set phải có reps` | `set_log.reps_required` |
| `mỗi bài tối đa 10 set` | `set_log.too_many` |
| `bài không có trong buổi` | `training_log.exercise_not_found` |
| `buổi chưa có set nào` | `session_log.no_sets` |
| `cân nặng / giờ ngủ / số bước / vòng eo / điểm tuân thủ không hợp lệ` | `checkin.value_invalid` (Task 9) |
| `check-in chưa có chỉ số nào` | `checkin.empty` (Task 9) |

`kg` trong feature viết dấu phẩy ("22,5", "-5") → parse `vi-VN`; reps "8,5" → gửi JSON số 8.5 để API trả 400 (System.Text.Json không đọc 8.5 vào int → 400 `ProblemDetails` của model binding — binding chấp nhận mã bất kỳ khi HTTP 400 cho lý do `reps không hợp lệ`). Given `coach đã phát hành bản mới …`/`coach phát hành bản mới … đổi bài … thành N set M reps` dùng `PhaseVersionApi` sẵn có (F06b). Given `phase "…" đã kết thúc ngày "…"` (không có "học viên" ở đầu): tua đồng hồ tới ngày đó, kết thúc phase bằng API F10 với kết luận "Đạt mục tiêu", tua về. Given `nhật ký buổi "…" ngày "…" đang "<trạng thái>" …`: tua đồng hồ về ngày đó (phase còn Đang chạy), ghi qua API (Hoàn thành → set 1 rồi PUT status Completed — PUT status có ở Task 8, nên các scenario cần "đang Hoàn thành"/"đang Bỏ buổi" gỡ tag ở Task 8), tua lại.

Gỡ tag (Task 7):
- "Ghi nhật ký cho buổi dự kiến của ngày", "Buổi đã dời được ghi vào ngày mới", "Ngày nghỉ không ghi được nhật ký tập bù", "Ngày gốc của buổi đã dời không ghi được nhật ký"
- "Ghi bù nhật ký cho buổi đã qua", "Vừa qua nửa đêm giờ Việt Nam thì ghi được buổi của ngày mới", "Trước nửa đêm giờ Việt Nam chưa ghi được buổi của ngày mai", "Không ghi nhật ký cho buổi ngày mai"
- "Phase đang chạy thì tạo được nhật ký mới", "Phase không đang chạy thì không ghi được set cho buổi chưa có nhật ký"
- "Học viên tạm dừng coaching vẫn ghi được nhật ký"
- "Phiên bản phát hành sau khi ghi không đổi chỉ tiêu của nhật ký", "Nhật ký tạo sau khi phiên bản mới có hiệu lực theo phiên bản mới", "Buổi dời giữ chỉ tiêu của phiên bản ở ngày gốc", "Phiên bản mới bỏ bài không làm mất bài trong nhật ký đã có"
- "Kg hợp lệ được lưu", "Kg ngoài khoảng bị từ chối", "Reps hợp lệ được lưu", "Reps không hợp lệ bị từ chối", "Set không có kg vẫn được lưu cho bài không dùng tạ", "Set không có reps bị từ chối"
- "Set đã ghi có ngay trên máy chủ khi buổi còn dở", "Lần lưu sau của cùng một set thắng"
- "Ghi nhiều set hơn chỉ tiêu", "Không ghi được set thứ 11 của một bài", "Xoá một set đã ghi", "Ghi set cho bài thứ tư của buổi", "Không ghi được bài ngoài buổi"
- "Set đầu tiên tạo nhật ký Lưu dở"
- "Lần trước là buổi gần nhất có set của bài", "Bỏ qua buổi gần hơn không có set của bài", "Lần trước lấy từ phase trước", "Bài chưa ghi trước ngày đang ghi không có lần trước, kể cả khi đã ghi ở ngày sau"
- "Volume bài là tổng kg × reps", "Set không có kg không tính volume", "Tiến độ ghi theo số bài đã có set"
- "Sửa kg set tuần trước làm đổi volume coach thấy"
- "Học viên không xem được nhật ký của học viên khác", "Học viên không ghi được set vào buổi của học viên khác"
- "Hai thiết bị cùng ghi set đầu tiên của một buổi"

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"` → PASS. Ghi số tag còn lại.

- [ ] **Step 6: Commit**

```bash
git add backend/src/Coaching.Application/Client/Commands/SessionLogWriter.cs backend/src/Coaching.Application/Client/Commands/SaveMySet.cs backend/src/Coaching.Application/Client/Commands/DeleteMySet.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Client/MyTrackingController.cs backend/tests/Coaching.Application.Tests/Client/SaveMySetHandlerTests.cs backend/tests/Coaching.Application.Tests/Client/ClientFakes.cs backend/tests/Coaching.Api.IntegrationTests/Client/MySetApiTests.cs backend/tests/Coaching.Acceptance/Support/MyTrackingApi.cs backend/tests/Coaching.Acceptance/Steps/SessionLogSteps.cs features/hoc-vien/nhat-ky/nhat-ky-checkin.feature
git commit -m "feat(client): F12 T7 lưu/xoá từng set, SessionLogWriter khoá dòng hoặc khoá chương trình khi tạo

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 8: `PUT …/exercises/{slot}` (RIR thực tế, ghi chú) + `PUT …/status`

**Files:**
- Create: `backend/src/Coaching.Application/Client/Commands/SaveMyExerciseNote.cs`, `Commands/SetMySessionStatus.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/src/Coaching.Api/Controllers/Client/MyTrackingController.cs`
- Create (test): `backend/tests/Coaching.Application.Tests/Client/SetMySessionStatusHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Client/MySessionStatusApiTests.cs`
- Modify (acceptance): `MyTrackingApi.cs`, `SessionLogSteps.cs`, feature (gỡ tag)

**Interfaces:**
- Consumes: `SessionLogWriter.WriteAsync` (Task 7), `ActualRirText.Parse` (Task 2), `SessionLog.SetActualRir/SetNote/Complete/Skip/Reopen` (Task 2).
- Produces: `SaveExerciseCommand(string? ActualRir, string? Note)`, `SaveMyExerciseNoteHandler.HandleAsync(DateOnly date, int slot, SaveExerciseCommand command, CancellationToken ct)`; `SetStatusCommand(string? Status)`, `SetMySessionStatusHandler.HandleAsync(DateOnly date, SetStatusCommand command, CancellationToken ct)`.

(Task endpoint — các BR trạng thái/RIR/ghi chú thuộc Task 2; ghi comment id khi chạm.)

- [ ] **Step 1: Test đỏ**

`SetMySessionStatusHandlerTests.cs`:

```csharp
// BR019: Completed khi chưa có set → Error "session_log.no_sets" (409); có set → "Completed"
// BR020: Skipped trên buổi Chưa ghi → tạo nhật ký "Skipped" không set (đi qua CheckStart: phase Tạm dừng → "training_log.phase_not_running")
// BR024: Draft trên buổi Chưa ghi → nhật ký "Draft" không set; trên Completed → "Draft", set giữ
// Validator: Status "Done" hoặc null → MyTrackingErrors.StatusInvalid (400)
// BR015/BR016 (SaveMyExerciseNote): ActualRir "4+" → ExerciseAt(slot).ActualRir FourPlus; "5" → "exercise_log.rir_invalid"; Note 501 ký tự → "exercise_log.note_too_long"
```

`MySessionStatusApiTests.cs`: `Completed_Then_Draft_Then_Skipped_RoundTrip` (PUT status lần lượt, GET thấy đúng trạng thái và Skipped thì exercises[*].sets rỗng, note giữ), `Coach_Forbidden` (403).

Run → FAIL.

- [ ] **Step 2: Handlers**

`backend/src/Coaching.Application/Client/Commands/SaveMyExerciseNote.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

/// <summary>Thân PUT …/exercises/{slot}: RIR thực tế ("0"…"3", "4+", null) và ghi chú của bài.</summary>
public sealed record SaveExerciseCommand(string? ActualRir, string? Note);

/// <summary>@BR-f12-nhat-ky-checkin-015 @BR-f12-nhat-ky-checkin-016: RIR thực tế + ghi chú theo bài (thay cả hai).</summary>
public sealed class SaveMyExerciseNoteHandler(SessionLogWriter writer)
{
    public Task<Result<MySessionLogSummaryDto>> HandleAsync(DateOnly date, int slot, SaveExerciseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return writer.WriteAsync(date, (log, at) =>
        {
            log.SetActualRir(slot, ActualRirText.Parse(command.ActualRir), at);
            log.SetNote(slot, command.Note, at);
        }, log => SessionLogHistory.Volume(log, log.ExerciseAt(slot)), ct);
    }
}
```

`backend/src/Coaching.Application/Client/Commands/SetMySessionStatus.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

/// <summary>Thân PUT …/status: "Draft" | "Completed" | "Skipped".</summary>
public sealed record SetStatusCommand(string? Status);

/// <summary>
/// @BR-f12-nhat-ky-checkin-019 @BR-f12-nhat-ky-checkin-020 @BR-f12-nhat-ky-checkin-024: đổi trạng thái buổi; buổi Chưa ghi thì tạo nhật ký trước (qua
/// SessionLogWriter → TrainingLogPolicy.CheckStart).
/// </summary>
public sealed class SetMySessionStatusHandler(SessionLogWriter writer)
{
    public Task<Result<MySessionLogSummaryDto>> HandleAsync(DateOnly date, SetStatusCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        Action<SessionLog, DateTimeOffset>? change = command.Status switch
        {
            "Draft" => (log, at) => log.Reopen(at),
            "Completed" => (log, at) => log.Complete(at),
            "Skipped" => (log, at) => log.Skip(at),
            _ => null,
        };
        return change is null
            ? Task.FromResult<Result<MySessionLogSummaryDto>>(MyTrackingErrors.StatusInvalid)
            : writer.WriteAsync(date, change, null, ct);
    }
}
```

`MyTrackingController` — thêm `SaveMyExerciseNoteHandler exerciseNote, SetMySessionStatusHandler status` và:

```csharp
    [HttpPut("~/api/client/me/session-logs/{date}/exercises/{slot:int}")]
    [ProducesResponseType<MySessionLogSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveExercise(DateOnly date, int slot, [FromBody] SaveExerciseCommand command, CancellationToken cancellationToken) =>
        (await exerciseNote.HandleAsync(date, slot, command, cancellationToken)).ToActionResult(this);

    [HttpPut("~/api/client/me/session-logs/{date}/status")]
    [ProducesResponseType<MySessionLogSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetStatus(DateOnly date, [FromBody] SetStatusCommand command, CancellationToken cancellationToken) =>
        (await status.HandleAsync(date, command, cancellationToken)).ToActionResult(this);
```

DI: `services.AddScoped<SaveMyExerciseNoteHandler>(); services.AddScoped<SetMySessionStatusHandler>();`.

- [ ] **Step 3: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~SetMySessionStatusHandlerTests"` → PASS.
Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MySessionStatusApiTests"` → PASS.

- [ ] **Step 4: Acceptance + gỡ tag**

`MyTrackingApi`: `SaveExerciseAsync(date, slot, rir, note)`, `SetStatusAsync(date, status)`. `SessionLogSteps` bind câu Task 8 (mục "Ghép plan" 3); map trạng thái tiếng Việt: "Lưu dở" ↔ "Draft", "Hoàn thành" ↔ "Completed", "Bỏ buổi" ↔ "Skipped", "Chưa ghi" ↔ "NotStarted".

Gỡ tag (Task 8):
- "Phase tạm dừng thì không bỏ buổi được buổi chưa có nhật ký", "Phase tạm dừng thì không lưu dở được buổi chưa có nhật ký"
- "Sửa nhật ký đã có khi phase không còn chạy"
- "Học viên đã kết thúc coaching không sửa được nhật ký", "Học viên đã kết thúc coaching vẫn xem lại được nhật ký"
- "Ghi ít set hơn chỉ tiêu"
- "Ghi RIR thực tế cho một bài", "Bài không có RIR thực tế vẫn được ghi", "Ghi chú gắn với đúng bài", "Bài không có ghi chú vẫn được ghi"
- "Buổi đã hoàn thành chỉ ở trạng thái Hoàn thành", "Hoàn thành buổi khi mới ghi 3 trong 5 bài", "Không hoàn thành được buổi chưa có set nào"
- "Bỏ buổi đã có set", "Bỏ buổi chưa ghi", "Ghi set vào buổi đã bỏ"
- "Sửa kg của buổi đã hoàn thành", "Xoá một trong nhiều set của buổi đã hoàn thành", "Xoá set duy nhất của buổi đã hoàn thành"
- "Mở lại buổi đã hoàn thành", "Lưu dở buổi chưa ghi", "Mở lại buổi đã bỏ"

Run acceptance → PASS. Ghi số tag còn lại.

- [ ] **Step 5: Commit**

```bash
git add backend/src/Coaching.Application/Client/Commands/SaveMyExerciseNote.cs backend/src/Coaching.Application/Client/Commands/SetMySessionStatus.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Client/MyTrackingController.cs backend/tests/Coaching.Application.Tests/Client/SetMySessionStatusHandlerTests.cs backend/tests/Coaching.Api.IntegrationTests/Client/MySessionStatusApiTests.cs backend/tests/Coaching.Acceptance/Support/MyTrackingApi.cs backend/tests/Coaching.Acceptance/Steps/SessionLogSteps.cs features/hoc-vien/nhat-ky/nhat-ky-checkin.feature
git commit -m "feat(client): F12 T8 RIR thực tế, ghi chú theo bài, đổi trạng thái buổi

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 9: Check-in `GET` / `PUT /api/client/me/check-ins/{date}`

**Files:**
- Create: `backend/src/Coaching.Application/Client/Queries/GetMyCheckIn.cs`, `Commands/SaveMyCheckIn.cs`
- Modify: `backend/src/Coaching.Application/Client/MyTrackingDtos.cs` (DTO check-in), `DependencyInjection.cs`, `MyTrackingController.cs`
- Modify: `backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs` (thêm `MyCheckInDto.Note` vào `PlanNotesForStudent`, comment "ghi chú do học viên viết — ADR-f12-nhat-ky-checkin-008")
- Create (test): `backend/tests/Coaching.Application.Tests/Client/CheckInHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Client/MyCheckInApiTests.cs`
- Create (acceptance): `backend/tests/Coaching.Acceptance/Steps/CheckInSteps.cs`; Modify `MyTrackingApi.cs`, feature

**Interfaces:**
- Consumes: `ICheckInRepository`, `ISessionLogRepository.GetAsync` (Task 5), `StudentPlanReader.LoadAsync/LoadDayAsync` (Task 6), `TrainingLogPolicy.CheckCheckIn` (Task 4), `CheckIn.Record/Correct`, `CheckInMetrics.Default/Order` (`Coaching.Domain.Plans`), `StudentSchedule.ContentOn(date)`.
- Produces: DTO + `GetMyCheckInHandler.HandleAsync(DateOnly date, CancellationToken ct)`, `SaveCheckInCommand(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence, decimal? WaistCm, string? Note)`, `SaveMyCheckInHandler.HandleAsync(DateOnly date, SaveCheckInCommand command, CancellationToken ct)`.

**Owns:** @BR-f12-nhat-ky-checkin-029, @BR-f12-nhat-ky-checkin-036, @BR-f12-nhat-ky-checkin-037, @BR-f12-nhat-ky-checkin-039, @BR-f12-nhat-ky-checkin-044 | @ADR-f12-nhat-ky-checkin-006

- [ ] **Step 1: DTO**

Thêm vào `MyTrackingDtos.cs`:

```csharp
public sealed record MyCheckInValuesDto(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence,
    decimal? WaistCm);

/// <summary>@BR-f12-nhat-ky-checkin-036 @BR-f12-nhat-ky-checkin-044: Status "Completed" | "Draft" | "Skipped" | "NotLogged"; null ở MyCheckInDto = ngày nghỉ.</summary>
public sealed record MyActualSessionDto(string Name, string Status);

public sealed record MyCheckInDayDto(DateOnly Date, decimal? WeightKg, int? Steps, decimal? SleepHours);

/// <summary>Metrics: chỉ số coach yêu cầu ("Weight", "Steps", "Sleep", "Adherence", "Waist"). Recent: 7 ngày tới Date.</summary>
public sealed record MyCheckInDto(DateOnly Date, int? WeekNumber, MyCheckInValuesDto Values, string? Note, DateTimeOffset? SavedAt,
    IReadOnlyList<string> Metrics, MyActualSessionDto? ActualSession, IReadOnlyList<MyCheckInDayDto> Recent, bool CanEdit, string? BlockedCode);
```

- [ ] **Step 2: Test đỏ**

`CheckInHandlerTests.cs`:

```csharp
// BR036_ActualSessionFromLog: nhật ký Push hôm nay Completed → ActualSession ("Push", "Completed"); Skipped → ("Push", "Skipped"); Draft → ("Push","Draft")
// BR044_NoLog_PlannedOrRest: ngày có Push chưa ghi → ("Push", "NotLogged"); ngày nghỉ → ActualSession null
// BR037_NoPhase_StillCheckIn: học viên không có phase → PUT lưu được, GET Metrics = CheckInMetrics.Default theo Order, WeekNumber null
// BR037_PausedPhase_StillCheckIn
// BR029_SaveTwice_UpdatesSameRow_ReplacesAll: PUT (72.2, ngủ 7) rồi PUT (72.2) → một check-in, SleepHours null
// BR039_PastDay_Allowed: hôm nay 23/11, PUT 20/11 → lưu
// Recent_SevenDaysEndingAtDate: 7 phần tử date−6…date, ngày chưa có → các giá trị null
// BR006 (qua policy): coaching Đã kết thúc → GET CanEdit false BlockedCode "training_log.coaching_ended"; PUT → 409
```

`MyCheckInApiTests.cs`: `NFR001_OtherStudentsCheckIn_NotVisible` (B check-in 23/11, A GET 23/11 → Values toàn null), `NFR004_ConcurrentCreate_OneRow` (hai PUT song song cùng ngày → cả hai 200, DB đúng một dòng), `Coach_Forbidden` (403), `ADR006_AdherenceZeroViaApi_400`.

Run → FAIL.

- [ ] **Step 3: Handlers**

`backend/src/Coaching.Application/Client/Queries/GetMyCheckIn.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Queries;

/// <summary>GET /api/client/me/check-ins/{date}: check-in của ngày + buổi thực tế + chỉ số coach yêu cầu + 7 ngày gần nhất.</summary>
public sealed class GetMyCheckInHandler(StudentPlanReader reader, ICheckInRepository checkIns, ISessionLogRepository logs)
{
    public async Task<Result<MyCheckInDto>> HandleAsync(DateOnly date, CancellationToken ct = default)
    {
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var student = context.Student;

        var recent = await checkIns.ListAsync(student.Id, date.AddDays(-6), date, ct);
        var current = recent.FirstOrDefault(c => c.Date == date);
        var log = await logs.GetAsync(student.Id, date, ct);
        var day = await reader.LoadDayAsync(context, date, log?.PhaseId, ct);

        // @BR-f12-nhat-ky-checkin-036: có nhật ký → tên + trạng thái; @BR-f12-nhat-ky-checkin-044: chưa có → buổi dự kiến "NotLogged", không có → ngày nghỉ
        var actual = log is not null
            ? new MyActualSessionDto(log.SessionName, log.Status.ToString())
            : day?.Session is { } session ? new MyActualSessionDto(session.Content.Name, "NotLogged") : null;
        // @BR-f12-nhat-ky-checkin-037: không phụ thuộc phase — không có phase thì bộ chỉ số mặc định
        var metrics = day?.Phase.Schedule.ContentOn(date).CheckInMetrics ?? CheckInMetrics.Default;
        string? blocked = null;
        try
        {
            TrainingLogPolicy.CheckCheckIn(date, context.Today, student.CoachingStatus);
        }
        catch (DomainException e)
        {
            blocked = e.Code;
        }

        return new MyCheckInDto(date, day?.Phase.Schedule.WeekOf(date),
            new MyCheckInValuesDto(current?.WeightKg, current?.Steps, current?.SleepHours, current?.TrainingAdherence, current?.DietAdherence,
                current?.WaistCm),
            current?.Note, current?.UpdatedAt,
            CheckInMetrics.Order.Where(m => metrics.HasFlag(m)).Select(m => m.ToString()).ToList(),
            actual,
            Enumerable.Range(0, 7).Select(i => date.AddDays(i - 6))
                .Select(d => recent.FirstOrDefault(c => c.Date == d) is { } c
                    ? new MyCheckInDayDto(d, c.WeightKg, c.Steps, c.SleepHours)
                    : new MyCheckInDayDto(d, null, null, null))
                .ToList(),
            blocked is null, blocked);
    }
}
```

`backend/src/Coaching.Application/Client/Commands/SaveMyCheckIn.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Client.Queries;
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

public sealed record SaveCheckInCommand(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence,
    decimal? WaistCm, string? Note);

/// <summary>
/// @ADR-f12-nhat-ky-checkin-006 @BR-f12-nhat-ky-checkin-029: PUT check-in một ngày — chưa có thì tạo, có thì thay toàn bộ giá trị. Lưu trong transaction
/// (tự ChangeTracker.Clear khi lỗi); hai request tạo cùng lúc → UX_CheckIns_StudentId_Date bắn → chạy lại một lần (lần hai Correct). Trả lại GET.
/// </summary>
public sealed class SaveMyCheckInHandler(StudentPlanReader reader, ICheckInRepository checkIns, IUnitOfWork unitOfWork, IClock clock,
    GetMyCheckInHandler get)
{
    public async Task<Result<MyCheckInDto>> HandleAsync(DateOnly date, SaveCheckInCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var student = loaded.Value.Student;
        var values = new CheckInValues(command.WeightKg, command.Steps, command.SleepHours, command.TrainingAdherence, command.DietAdherence,
            command.WaistCm, command.Note);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var saved = await unitOfWork.ExecuteInTransactionAsync<bool>(async token =>
                {
                    try
                    {
                        // @BR-f12-nhat-ky-checkin-039: ngày đã qua ghi / sửa được không giới hạn; chỉ chặn tương lai và coaching Đã kết thúc
                        TrainingLogPolicy.CheckCheckIn(date, loaded.Value.Today, student.CoachingStatus);
                        if (await checkIns.GetForUpdateAsync(student.Id, date, token) is { } existing)
                            existing.Correct(values, clock.UtcNow);
                        else
                            checkIns.Add(CheckIn.Record(student.Id, date, values, clock.UtcNow));
                    }
                    catch (DomainException e)
                    {
                        return MyTrackingErrors.From(e);
                    }
                    await unitOfWork.SaveChangesAsync(token);
                    return true;
                }, ct);
                if (!saved.IsSuccess)
                    return saved.Error!;
                return await get.HandleAsync(date, ct);
            }
            catch (UniqueConstraintException) when (attempt == 0)
            {
                // NFR-f12-nhat-ky-checkin-004: request khác vừa tạo check-in ngày này → lần hai Correct
            }
        }
    }
}
```

`MyTrackingController` — thêm `GetMyCheckInHandler getCheckIn, SaveMyCheckInHandler saveCheckIn`:

```csharp
    [HttpGet("~/api/client/me/check-ins/{date}")]
    [ProducesResponseType<MyCheckInDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckIn(DateOnly date, CancellationToken cancellationToken) =>
        (await getCheckIn.HandleAsync(date, cancellationToken)).ToActionResult(this);

    // @ADR-f12-nhat-ky-checkin-006
    [HttpPut("~/api/client/me/check-ins/{date}")]
    [ProducesResponseType<MyCheckInDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveCheckIn(DateOnly date, [FromBody] SaveCheckInCommand command, CancellationToken cancellationToken) =>
        (await saveCheckIn.HandleAsync(date, command, cancellationToken)).ToActionResult(this);
```

DI: `services.AddScoped<GetMyCheckInHandler>(); services.AddScoped<SaveMyCheckInHandler>();`.

- [ ] **Step 4: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~CheckInHandlerTests"` → PASS.
Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyCheckInApiTests|FullyQualifiedName~ClientDtoTests"` → PASS.

- [ ] **Step 5: Acceptance + gỡ tag**

`MyTrackingApi`: `CheckInAsync(date)`, `SaveCheckInAsync(date, SaveCheckInCommand)`. `CheckInSteps`: When `học viên check-in ngày "…" với cân nặng "…" kg` / `với "…" bước` / `với ngủ "…" giờ` / `với vòng eo "…" cm` / `với tuân thủ tập "…"` / `với <chỉ số> "…"` (Outline BR-035: `cân nặng`, `tuân thủ ăn`) / `với cân nặng "…" kg và "…" bước` / `chỉ với ghi chú "…"` / `không có chỉ số và không có ghi chú`; `học viên "…" check-in ngày …`; `coach check-in ngày "…" với cân nặng "…" kg bằng chức năng của học viên`; When `học viên (\"…\" )?xem check-in ngày "…"`; Given `học viên đã check-in ngày "…" với …`, `học viên đã check-in cân nặng "…" kg ngày "…" và "…" kg ngày "…"`, `học viên "…" đã check-in …`, `học viên "…" chưa có phase nào được phát hành` (đăng nhập học viên mới không phase), `học viên đó có phase "…" đã lên lịch bắt đầu "…"` (F10/F11 đã có — dùng lại); Then `check-in ngày "…" có …`, `học viên có đúng một check-in ngày "…" với …`, `… và chưa nhập giờ ngủ`, `… và các chỉ số khác chưa nhập`, `ngày "…" không có check-in`, `buổi tập thực tế của ngày "…" là "…"` (map: "Push, hoàn thành" ↔ ("Push","Completed"), "Push, lưu dở" ↔ Draft, "Push, bỏ buổi" ↔ Skipped, "Push, chưa ghi nhật ký" ↔ NotLogged, "ngày nghỉ" ↔ null), `học viên "…" không thấy cân nặng "…" kg`, `cân nặng trung bình tuần 1 trong tiến độ phase của coach là "…"` (đọc tiến độ F08). Số dạng "4.210" / "72,2" parse `vi-VN`.

Gỡ tag (Task 9):
- "Học viên tạm dừng coaching vẫn check-in được", "Học viên đã kết thúc coaching không check-in được"
- "Check-in lúc 23:59 cho chính ngày đó", "Không check-in cho ngày tương lai"
- "Lưu lại check-in cùng ngày cập nhật bản đã có", "Chỉ số để trống khi lưu lại thành chưa nhập"
- "Điểm tuân thủ hợp lệ được lưu", "Cân nặng hợp lệ được lưu", "Cân nặng ngoài khoảng bị từ chối", "Giờ ngủ hợp lệ được lưu", "Giờ ngủ quá 24 bị từ chối", "Số bước hợp lệ được lưu", "Số bước không hợp lệ bị từ chối", "Vòng eo hợp lệ được lưu", "Vòng eo quá nhỏ bị từ chối"
- "Check-in chỉ với một chỉ số", "Check-in không có chỉ số nào bị từ chối"
- "Buổi thực tế lấy từ nhật ký cùng ngày", "Buổi thực tế theo lịch khi chưa có nhật ký"
- "Check-in khi phase không đang chạy", "Học viên chưa có phase nào vẫn check-in được", "Ngày giữa hai phase vẫn check-in được"
- "Ghi bù check-in ngày đã qua", "Sửa check-in cũ làm đổi trung bình coach thấy"
- "Học viên không xem được check-in của học viên khác", "Tài khoản coach không check-in được"

Run acceptance → PASS. Ghi số tag còn lại.

- [ ] **Step 6: Commit**

```bash
git add backend/src/Coaching.Application/Client/Queries/GetMyCheckIn.cs backend/src/Coaching.Application/Client/Commands/SaveMyCheckIn.cs backend/src/Coaching.Application/Client/MyTrackingDtos.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Client/MyTrackingController.cs backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs backend/tests/Coaching.Application.Tests/Client/CheckInHandlerTests.cs backend/tests/Coaching.Api.IntegrationTests/Client/MyCheckInApiTests.cs backend/tests/Coaching.Acceptance/Support/MyTrackingApi.cs backend/tests/Coaching.Acceptance/Steps/CheckInSteps.cs features/hoc-vien/nhat-ky/nhat-ky-checkin.feature
git commit -m "feat(client): F12 T9 check-in ngày (buổi thực tế, 7 ngày gần nhất, lưu thay toàn bộ)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 10: Mở rộng F11 — việc còn thiếu, bước chân hôm nay, trạng thái tập theo ngày

**Files:**
- Modify: `backend/src/Coaching.Application/Client/StudentPlanReader.cs` (`StudentPhaseView.LogStatuses`)
- Modify: `backend/src/Coaching.Application/Client/MyPlanDtos.cs` (`MyTodosDto`, `MyLogTodoDto`, `MyStepsDto`; `MyTodayDto` thêm `Todos`, `Steps`; `MyStripDayDto`, `MySessionDto` thêm `LogStatus`; `MyPlanViews.Strip/Session` nhận trạng thái)
- Modify: `backend/src/Coaching.Application/Client/Queries/GetMyToday.cs`, `Queries/GetMyWeek.cs`
- Modify (test F11 bị đổi chữ ký): mọi chỗ `new MyTodayDto(` / `new MyStripDayDto(` / `new MySessionDto(` / `MyPlanViews.Session(` trong `backend/tests/**` (grep) — thêm tham số mới
- Create (test): `backend/tests/Coaching.Application.Tests/Client/TodayTodosHandlerTests.cs`, `backend/tests/Coaching.Acceptance/Steps/StudentTodoSteps.cs`; Modify feature

**Interfaces:**
- Consumes: `ICheckInRepository.ListAsync`, `ISessionLogRepository` (Task 5), `SessionLog.Progress` (Task 2), `ActivityTarget` (`content.Targets.Steps` — `From` là chỉ tiêu tối thiểu), F11 `GetMyTodayHandler`, `GetMyWeekHandler`, `MyPlanViews`.
- Produces (DTO, camelCase JSON):
  ```csharp
  public sealed record MyLogTodoDto(string SessionName, DateOnly Date, string Status, int Logged, int Total); // Status "NotStarted" | "Draft"
  public sealed record MyTodosDto(MyLogTodoDto? Log, bool CheckIn);
  public sealed record MyStepsDto(int Today, decimal? Min, decimal? Remaining, int? Percent);
  // MyTodayDto(..., MyNextSessionDto? NextSession, MyTodosDto Todos, MyStepsDto Steps)
  // MyStripDayDto(DateOnly Date, string? SessionName, bool IsToday, bool IsPaused, string? LogStatus)
  // MySessionDto(..., bool CanMove, IReadOnlyList<DateOnly> MoveTargets, string? LogStatus)
  // StudentPhaseView(..., IReadOnlySet<DateOnly> LoggedDays, IReadOnlyDictionary<DateOnly, SessionLogStatus> LogStatuses)
  ```

**Owns:** @BR-f12-nhat-ky-checkin-040, @BR-f12-nhat-ky-checkin-041, @BR-f12-nhat-ky-checkin-042, @BR-f12-nhat-ky-checkin-043 | @ADR-f12-nhat-ky-checkin-007

- [ ] **Step 1: Test đỏ**

`TodayTodosHandlerTests.cs` (fake F11 + fake check-in/log repo):

```csharp
// BR040_TodayPushNotStarted_LogTodo: Log = ("Push", today, "NotStarted", 0, 5)
// BR040_TodayDraft_LogTodoWithProgress: nhật ký Draft 3/5 → Log ("Push", today, "Draft", 3, 5)
// BR040_CompletedOrSkipped_NoLogTodo; BR040_RestDay_NoLogTodo
// BR041_NoCheckInToday_CheckInTodo; BR041_PartialCheckIn_NoTodo (chỉ cân nặng)
// BR041_NoPhase_StillCheckInTodo: học viên chưa có phase → Phase null, Todos.CheckIn true, Todos.Log null
// BR042_Steps: chỉ tiêu 8000–10000, check-in 3150 → (3150, 8000, 4850, 39); 9000 → Remaining 0, Percent 100; chưa check-in → (0, 8000, 8000, 0);
//              phase không chỉ tiêu bước, 5000 → (5000, null, null, null)
// BR043_WeekDaysLogStatus (GetMyWeek): 16/11 Completed, 17/11 Draft, 19/11 Skipped, 21/11 không có → sessions[0].LogStatus "Completed", "Draft",
//              "Skipped", null; MyStripDayDto.LogStatus của tuần hôm nay tương tự
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~TodayTodosHandlerTests"` → FAIL.

- [ ] **Step 2: Reader + DTO + handler**

`StudentPlanReader.LoadPhaseAsync`: sau `var logs = await tracking.ListLogsAsync([phase.Id], ct);` dựng `logs.ToDictionary(l => l.Date, l => l.Status)` và truyền vào `StudentPhaseView` (tham số mới `LogStatuses`). Thêm `GetMyTodayHandler` phụ thuộc `ICheckInRepository checkIns, ISessionLogRepository sessionLogs`:

```csharp
        // @BR-f12-nhat-ky-checkin-041 @BR-f12-nhat-ky-checkin-042: check-in hôm nay (không phụ thuộc phase)
        var todayCheckIn = (await checkIns.ListAsync(context.Student.Id, today, today, ct)).FirstOrDefault();
```

- Nhánh không có phase có nội dung: `return new MyTodayDto(today, greeting, null, upcomingDto, null, null, null, null, null, new MyTodosDto(null, todayCheckIn is null), new MyStepsDto(todayCheckIn?.Steps ?? 0, null, null, null));`
- Nhánh có phase:

```csharp
        // @BR-f12-nhat-ky-checkin-040: nhật ký buổi hôm nay khi Chưa ghi hoặc Lưu dở, kèm tiến độ ghi
        MyLogTodoDto? logTodo = null;
        if (session is not null)
        {
            var log = view.LogStatuses.TryGetValue(today, out var status) ? await sessionLogs.GetAsync(context.Student.Id, today, ct) : null;
            if (log is null)
                logTodo = new MyLogTodoDto(session.Content.Name, today, "NotStarted", 0, session.Content.Exercises.Count);
            else if (log.Status == SessionLogStatus.Draft)
                logTodo = new MyLogTodoDto(log.SessionName, today, "Draft", log.Progress.Logged, log.Progress.Total);
        }
        // @BR-f12-nhat-ky-checkin-042: số bước so với chỉ tiêu tối thiểu (chỉ phase Đang chạy có chỉ tiêu — như F11 Targets)
        var min = phase.Status == PhaseStatus.Running ? content.Targets.Steps?.From : null;
        var steps = todayCheckIn?.Steps ?? 0;
        var stepsDto = min is { } m and > 0
            ? new MyStepsDto(steps, m, Math.Max(0, m - steps), (int)Math.Min(100, Math.Floor(steps * 100m / m)))
            : new MyStepsDto(steps, null, null, null);
```

  rồi thêm `new MyTodosDto(logTodo, todayCheckIn is null), stepsDto` vào cuối `new MyTodayDto(...)`.
- `MyPlanViews.Strip(schedule, IReadOnlyDictionary<DateOnly, SessionLogStatus> statuses)`: `LogStatus = statuses.TryGetValue(day, out var s) ? s.ToString() : null` (@BR-f12-nhat-ky-checkin-043). `MyPlanViews.Session(session, canMove, moveTargets, string? logStatus)`; `GetMyWeekHandler` truyền `view.LogStatuses.TryGetValue(session.Date, …)`; `GetMyToday` truyền trạng thái của hôm nay.
- Kiểm `ActivityTarget` có thuộc tính `From` (decimal) — mở `backend/src/Coaching.Domain/Plans/ActivityTargets.cs`; nếu tên khác, dùng đúng tên đầu dưới của khoảng (F11 `MyTargetDto(Kind, From, To)` dựng từ nó trong `MyPlanViews.Targets`).
- Đăng ký không đổi (handler F11 đã scoped).

- [ ] **Step 3: Sửa test F11 theo chữ ký mới + chạy**

`grep -rln "new MyTodayDto(\|new MyStripDayDto(\|new MySessionDto(\|MyPlanViews.Session(\|new StudentPhaseView(\|new GetMyTodayHandler(" backend/tests backend/src` — thêm tham số mới; `new GetMyTodayHandler(` (vd. `backend/tests/Coaching.Application.Tests/Client/GetMyTodayHandlerTests.cs:17`) nhận thêm `ICheckInRepository`, `ISessionLogRepository` — thêm `FakeCheckInRepository` (danh sách trong bộ nhớ) vào `ClientFakes.cs` cạnh `FakeSessionLogRepository` (Task 6) (test F11 không kiểm trường mới: truyền `new MyTodosDto(null, false)`, `new MyStepsDto(0, null, null, null)`, `null`, `new Dictionary<DateOnly, SessionLogStatus>()`).

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj` → PASS (F11 + F12).
Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Client"` → PASS.

- [ ] **Step 4: Acceptance + gỡ tag**

`StudentTodoSteps`: When `học viên xem việc còn thiếu hôm nay`, `học viên xem bước chân hôm nay` (đều gọi `/api/client/me/today`); Given `phase "…" có chỉ tiêu bước "…" đến "…"` (sửa chỉ tiêu bằng API F05b trước khi phát hành, hoặc tạo Bản 2 hiệu lực ngày bắt đầu như binding F11 `Bản 2 của phase đó hiệu lực từ … đặt chỉ tiêu bước …` — dùng lại helper của nó), `phase "…" không có chỉ tiêu bước`, `học viên chưa check-in hôm nay` (không làm gì); Then `việc còn thiếu có nhật ký buổi "…" với tiến độ "x/y bài"`, `việc còn thiếu không có nhật ký buổi`, `việc còn thiếu có check-in hôm nay`, `việc còn thiếu không có check-in hôm nay`, `bước chân hôm nay là "…", còn "…", đạt "…"`, `bước chân hôm nay là "…" và không có số bước còn lại`, `trạng thái tập của các ngày là:` (bảng `ngay`/`trang_thai`; map "Đã tập" ↔ Completed, "Lưu dở" ↔ Draft, "Bỏ buổi" ↔ Skipped, "Chưa tập" ↔ null).

Gỡ tag (Task 10):
- "Nhật ký hôm nay còn thiếu", "Nhật ký hôm nay đã xong thì không còn thiếu", "Ngày nghỉ không có việc nhật ký"
- "Chưa check-in hôm nay", "Đã check-in một phần thì không còn thiếu"
- "Bước chân hôm nay so với chỉ tiêu", "Phase không có chỉ tiêu bước"
- "Trạng thái tập từng ngày của tuần"

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"` → PASS (gồm cả scenario F11 — không được đỏ). Ghi số tag còn lại (kỳ vọng 4: 3 `@web` + 1 `@manual`).

- [ ] **Step 5: Commit**

```bash
git add backend/src/Coaching.Application/Client/StudentPlanReader.cs backend/src/Coaching.Application/Client/MyPlanDtos.cs backend/src/Coaching.Application/Client/Queries/GetMyToday.cs backend/src/Coaching.Application/Client/Queries/GetMyWeek.cs backend/tests/Coaching.Application.Tests/Client backend/tests/Coaching.Api.IntegrationTests/Client backend/tests/Coaching.Acceptance/Steps/StudentTodoSteps.cs features/hoc-vien/nhat-ky/nhat-ky-checkin.feature
git commit -m "feat(client): F12 T10 việc còn thiếu, bước chân hôm nay, trạng thái tập theo ngày trong DTO F11

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 11: [UI] Màn HvNhatKy "Nhật ký buổi tập" (`/nhat-ky/:ngay`) + `MyTrackingApi`

**Screen:** `HvNhatKy` → `/nhat-ky/:ngay` (tech-design §3 "Thiết kế giao diện (UI)"; bản trích `.kv/sdd/f12-prototype-HvNhatKy.txt`).

**Files:**
- Create: `frontend/projects/client/src/app/tracking/my-tracking.models.ts`, `tracking/my-tracking.api.ts`, `tracking/my-tracking.api.spec.ts`
- Create: `frontend/projects/client/src/app/session-log/session-log-page.component.ts`, `.html`, `.scss`, `.spec.ts`
- Modify: `frontend/projects/client/src/app/app.routes.ts` (route con của shell: `{ path: 'nhat-ky/:ngay', loadComponent: () => import('./session-log/session-log-page.component').then(m => m.SessionLogPageComponent), title: 'Nhật ký buổi tập — Duobexiuuu Coaching' }`)

**Interfaces:**
- Consumes: `plan/plan-format.ts` (F11 Task 9: `ddMM`, `weekdayLong`, `formatNumber`), `HttpClient`, shell F11 (rail/tab bar — màn này đánh dấu mục "Lịch tập" active như prototype `S.side.lich`; nếu shell F11 chọn active theo URL, thêm `/nhat-ky` vào nhóm "Lịch tập").
- Produces: `MyTrackingApi` (mục "Ghép plan" 1), model TS khớp DTO Task 6–9 (`MySessionLog`, `MyLogExercise`, `MyLogSet`, `MyPrevious`, `MySessionLogSummary`, `MyCheckIn`, `MyCheckInValues`, `MyActualSession`, `MyCheckInDay`).

**Owns:** @ADR-f12-nhat-ky-checkin-009

- [ ] **Step 1: Model + API + test đỏ**

`tracking/my-tracking.models.ts` (camelCase, ngày chuỗi `yyyy-MM-dd`):

```ts
export type LogStatus = 'NotStarted' | 'Draft' | 'Completed' | 'Skipped';
export interface MyLogSet { number: number; kg: number | null; reps: number; }
export interface MyPrevious { date: string; sets: { kg: number | null; reps: number | null }[]; }
export interface MyLogExercise {
  slot: number; exerciseId: string; name: string; videoUrl: string | null; plannedSets: number; plannedReps: string; plannedRir: string;
  restSeconds: number; coachNote: string | null; actualRir: string | null; note: string | null; sets: MyLogSet[]; volume: number; previous: MyPrevious | null;
}
export interface MyLogProgress { logged: number; total: number; }
export interface MySessionLog {
  date: string; origin: string; phaseId: string; phaseName: string; weekNumber: number | null; sessionName: string; status: LogStatus;
  progress: MyLogProgress; savedAt: string | null; canEdit: boolean; blockedCode: string | null; exercises: MyLogExercise[];
}
export interface MySessionLogSummary { status: LogStatus; progress: MyLogProgress; savedAt: string; exerciseVolume: number | null; }
export interface MyCheckInValues {
  weightKg: number | null; steps: number | null; sleepHours: number | null; trainingAdherence: number | null; dietAdherence: number | null; waistCm: number | null;
}
export interface MyActualSession { name: string; status: 'Completed' | 'Draft' | 'Skipped' | 'NotLogged'; }
export interface MyCheckInDay { date: string; weightKg: number | null; steps: number | null; sleepHours: number | null; }
export interface MyCheckIn {
  date: string; weekNumber: number | null; values: MyCheckInValues; note: string | null; savedAt: string | null; metrics: string[];
  actualSession: MyActualSession | null; recent: MyCheckInDay[]; canEdit: boolean; blockedCode: string | null;
}
```

`tracking/my-tracking.api.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { MyCheckIn, MyCheckInValues, MySessionLog, MySessionLogSummary } from './my-tracking.models';

// @ADR-f12-nhat-ky-checkin-009 @ADR-f12-nhat-ky-checkin-002: một request mỗi set (auto-save)
@Injectable({ providedIn: 'root' })
export class MyTrackingApi {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/client/me';

  sessionLog(date: string): Observable<MySessionLog> { return this.http.get<MySessionLog>(`${this.base}/session-logs/${date}`); }
  saveSet(date: string, slot: number, setNumber: number, body: { kg: number | null; reps: number }): Observable<MySessionLogSummary> {
    return this.http.put<MySessionLogSummary>(`${this.base}/session-logs/${date}/exercises/${slot}/sets/${setNumber}`, body);
  }
  deleteSet(date: string, slot: number, setNumber: number): Observable<MySessionLogSummary> {
    return this.http.delete<MySessionLogSummary>(`${this.base}/session-logs/${date}/exercises/${slot}/sets/${setNumber}`);
  }
  saveExercise(date: string, slot: number, body: { actualRir: string | null; note: string | null }): Observable<MySessionLogSummary> {
    return this.http.put<MySessionLogSummary>(`${this.base}/session-logs/${date}/exercises/${slot}`, body);
  }
  setStatus(date: string, status: 'Draft' | 'Completed' | 'Skipped'): Observable<MySessionLogSummary> {
    return this.http.put<MySessionLogSummary>(`${this.base}/session-logs/${date}/status`, { status });
  }
  checkIn(date: string): Observable<MyCheckIn> { return this.http.get<MyCheckIn>(`${this.base}/check-ins/${date}`); }
  saveCheckIn(date: string, body: MyCheckInValues & { note: string | null }): Observable<MyCheckIn> {
    return this.http.put<MyCheckIn>(`${this.base}/check-ins/${date}`, body);
  }
}
```

`my-tracking.api.spec.ts`: `HttpTestingController` kiểm 7 URL + method + body (vd. `saveSet('2026-11-23', 4, 2, { kg: 55, reps: 15 })` → `PUT /api/client/me/session-logs/2026-11-23/exercises/4/sets/2` body `{ kg: 55, reps: 15 }`).

`session-log-page.component.spec.ts` (Vitest + TestBed, `MyTrackingApi` giả trả `MySessionLog` mẫu theo prototype: Push 5 bài, 3 bài có set, bài 4 Pec deck đang ghi):

```ts
// render: h1 "Push" (sessionName), dòng "Chủ nhật 22/11, tuần 2" (weekdayLong + ddMM + weekNumber), nhãn "Lưu dở, 3/5 bài"
// danh sách bài: bài có set có tick + tóm tắt "26 kg × 9, 8, 8 (RIR 1)" + "650 kg"; bài chưa set hiện "2 × 12–15, RIR 0–1"
// khối bài đang ghi = bài đầu tiên chưa có set (Pec deck): "Bài 4/5", Sets 2 / Reps 12–15 / RIR 0–1 / Nghỉ 90s,
//   "Ghi chú coach: giữ ngực mở, dừng 1 giây ở điểm co. Lần trước (15/11): 55 kg × 14, 55 kg × 13."
// bấm "Đánh dấu set 1 xong" khi kg "55", reps "15" → api.saveSet(date, 4, 1, { kg: 55, reps: 15 }); status hiện "Đã lưu lên máy chủ lúc HH:mm. …"
// bấm lại set đã lưu → api.deleteSet(date, 4, 1)
// rời ô reps có giá trị → saveSet; reps trống → không gọi
// chọn RIR "1" → api.saveExercise(date, 4, { actualRir: '1', note: null }); rời textarea ghi chú → saveExercise với note
// "Hoàn thành buổi" → setStatus('Completed'); "Lưu dở" → setStatus('Draft');
// "Bỏ buổi này" khi có set → hiện xác nhận "Bỏ buổi sẽ xoá các set đã ghi." + "Bỏ buổi"/"Giữ lại"; xác nhận → setStatus('Skipped')
// lỗi API (ProblemDetails detail "Mỗi bài tối đa 10 set.") → dòng role="alert" "Chưa lưu được: Mỗi bài tối đa 10 set."
// canEdit false + blockedCode "training_log.phase_not_running" → input disabled, không có hành động, dòng "Phase đang tạm dừng, không ghi được buổi mới."
// 404 training_log.no_session → "Ngày này không có buổi tập." *(suy ra)*
// hẹp (< 880px, giả innerWidth 390): danh sách chỉ bài đã có set + link "Lịch tập" quay lại + "Bài trước"/"Bài tiếp" *(suy ra)*
```

Viết mỗi dòng thành một `it(...)`.

Run: `cd frontend && npx ng test client --watch=false --include="**/tracking/*.spec.ts" --include="**/session-log/*.spec.ts"` → FAIL.

- [ ] **Step 2: Component**

`session-log-page.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { MyTrackingApi } from '../tracking/my-tracking.api';
import { MyLogExercise, MySessionLog, MySessionLogSummary } from '../tracking/my-tracking.models';
import { ddMM, formatNumber, weekdayLong } from '../plan/plan-format';

// *(suy ra)* câu theo mã lỗi — tech-design §3
const BLOCKED: Record<string, string> = {
  'training_log.phase_not_running': 'Phase đang tạm dừng, không ghi được buổi mới.',
  'training_log.coaching_ended': 'Bạn đã kết thúc coaching.',
  'training_log.future_day': 'Chưa tới ngày này.',
  'training_log.not_editable': 'Nhật ký này không sửa được.',
};

const dash = (code: string) => code.replace('-', '–');
const num = (text: string): number | null => (text.trim() === '' ? null : Number(text.trim().replace(/\./g, '').replace(',', '.')));

// @ADR-f12-nhat-ky-checkin-009: lưu một set khi "Xong" hoặc rời ô reps có giá trị; bỏ "Xong" của set đã lưu = xoá set
@Component({
  selector: 'app-session-log-page',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './session-log-page.component.html',
  styleUrl: './session-log-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SessionLogPageComponent {
  private readonly api = inject(MyTrackingApi);
  readonly date = inject(ActivatedRoute).snapshot.paramMap.get('ngay')!;
  readonly log = signal<MySessionLog | null>(null);
  readonly notFound = signal(false);
  readonly current = signal(1);
  readonly savedAt = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly confirmSkip = signal(false);
  readonly extraRows = signal<Record<number, number>>({});
  readonly wide = signal(typeof window !== 'undefined' && window.innerWidth >= 880);
  /** Ô đang gõ: key `${slot}-${n}`. */
  readonly drafts = signal<Record<string, { kg: string; reps: string }>>({});

  readonly exercise = computed(() => this.log()?.exercises.find((e) => e.slot === this.current()) ?? null);
  readonly listed = computed(() => {
    const all = this.log()?.exercises ?? [];
    return this.wide() ? all : all.filter((e) => e.sets.length > 0);
  });
  readonly blockedText = computed(() => {
    const code = this.log()?.blockedCode;
    return code ? (BLOCKED[code] ?? null) : null;
  });
  readonly badge = computed(() => {
    const log = this.log();
    if (!log) return null;
    const p = `${log.progress.logged}/${log.progress.total} bài`;
    switch (log.status) {
      case 'Draft': return { text: `Lưu dở, ${p}`, cls: 'badge--draft' };
      case 'Completed': return { text: `Hoàn thành, ${p}`, cls: 'badge--done' };
      case 'Skipped': return { text: 'Bỏ buổi', cls: 'badge--skipped' };
      default: return { text: `Chưa ghi, ${p}`, cls: 'badge--new' };
    }
  });
  readonly subtitle = computed(() => {
    const log = this.log();
    return log ? `${weekdayLong(log.date)} ${ddMM(log.date)}${log.weekNumber ? `, tuần ${log.weekNumber}` : ''}` : '';
  });
  readonly savedText = computed(() => {
    const at = this.savedAt();
    if (!at) return null;
    const time = new Intl.DateTimeFormat('vi-VN', { hour: '2-digit', minute: '2-digit', hour12: false, timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date(at));
    return `Đã lưu lên máy chủ lúc ${time}. Mở máy khác vẫn thấy dữ liệu này.`;
  });

  constructor() {
    if (typeof window !== 'undefined') {
      const onResize = () => this.wide.set(window.innerWidth >= 880);
      window.addEventListener('resize', onResize);
      inject(DestroyRef).onDestroy(() => window.removeEventListener('resize', onResize));
    }
    this.load(true);
  }

  load(pickCurrent = false): void {
    this.api.sessionLog(this.date).subscribe({
      next: (log) => {
        this.log.set(log);
        this.savedAt.set(log.savedAt);
        if (pickCurrent) this.current.set(log.exercises.find((e) => e.sets.length === 0)?.slot ?? log.exercises[0]?.slot ?? 1);
      },
      error: (err: HttpErrorResponse) => (err.status === 404 ? this.notFound.set(true) : this.fail(err)),
    });
  }

  rows(e: MyLogExercise): number[] {
    const last = Math.max(e.plannedSets, ...e.sets.map((s) => s.number), 0) + (this.extraRows()[e.slot] ?? 0);
    return Array.from({ length: Math.min(10, Math.max(1, last)) }, (_, i) => i + 1);
  }

  addRow(e: MyLogExercise): void {
    if (this.rows(e).length < 10) this.extraRows.update((r) => ({ ...r, [e.slot]: (r[e.slot] ?? 0) + 1 }));
  }

  saved(e: MyLogExercise, n: number) { return e.sets.find((s) => s.number === n) ?? null; }

  cell(e: MyLogExercise, n: number) {
    const s = this.saved(e, n);
    return this.drafts()[`${e.slot}-${n}`] ?? { kg: s?.kg != null ? formatNumber(s.kg, s.kg % 1 ? 1 : 0) : '', reps: s ? String(s.reps) : '' };
  }

  edit(e: MyLogExercise, n: number, field: 'kg' | 'reps', value: string): void {
    this.drafts.update((d) => ({ ...d, [`${e.slot}-${n}`]: { ...this.cell(e, n), [field]: value } }));
  }

  summary(e: MyLogExercise): string {
    if (e.sets.length === 0) return `${e.plannedSets} × ${dash(e.plannedReps)}, RIR ${dash(e.plannedRir)}`;
    const kgs = [...new Set(e.sets.map((s) => s.kg))];
    const body = kgs.length === 1
      ? `${kgs[0] != null ? `${formatNumber(kgs[0]!, kgs[0]! % 1 ? 1 : 0)} kg × ` : ''}${e.sets.map((s) => s.reps).join(', ')}`
      : e.sets.map((s) => `${s.kg != null ? `${formatNumber(s.kg, s.kg % 1 ? 1 : 0)} kg × ` : ''}${s.reps}`).join(', ');
    return e.actualRir ? `${body} (RIR ${e.actualRir})` : body;
  }

  coachText(e: MyLogExercise): string | null {
    const parts: string[] = [];
    if (e.coachNote) parts.push(`Ghi chú coach: ${e.coachNote.replace(/\.$/, '')}.`);
    if (e.previous) {
      const sets = e.previous.sets.map((s) => `${s.kg != null ? `${formatNumber(s.kg, s.kg % 1 ? 1 : 0)} kg × ` : ''}${s.reps ?? ''}`).join(', ');
      parts.push(`Lần trước (${ddMM(e.previous.date)}): ${sets}.`);
    }
    return parts.length ? parts.join(' ') : null;
  }

  volumeText(e: MyLogExercise): string {
    if (e.slot === this.current() && e.sets.length === 0) return 'Đang ghi';
    return e.sets.length ? `${formatNumber(e.volume)} kg` : '';
  }

  toggleSet(e: MyLogExercise, n: number): void {
    if (this.saved(e, n)) {
      this.run(this.api.deleteSet(this.date, e.slot, n), () => this.clearDraft(e, n));
      return;
    }
    this.saveSet(e, n);
  }

  blurReps(e: MyLogExercise, n: number): void {
    if (this.cell(e, n).reps.trim() !== '') this.saveSet(e, n);
  }

  pickRir(e: MyLogExercise, value: string): void {
    this.run(this.api.saveExercise(this.date, e.slot, { actualRir: value, note: e.note }));
  }

  blurNote(e: MyLogExercise, note: string): void {
    if ((note.trim() || null) !== e.note) this.run(this.api.saveExercise(this.date, e.slot, { actualRir: e.actualRir, note: note.trim() || null }));
  }

  setStatus(status: 'Draft' | 'Completed' | 'Skipped'): void {
    if (status === 'Skipped' && (this.log()?.exercises.some((e) => e.sets.length > 0) ?? false) && !this.confirmSkip()) {
      this.confirmSkip.set(true);
      return;
    }
    this.confirmSkip.set(false);
    this.run(this.api.setStatus(this.date, status));
  }

  step(delta: number): void {
    const slots = this.log()?.exercises.map((e) => e.slot) ?? [];
    const i = slots.indexOf(this.current()) + delta;
    if (i >= 0 && i < slots.length) this.current.set(slots[i]);
  }

  private saveSet(e: MyLogExercise, n: number): void {
    const c = this.cell(e, n);
    const reps = num(c.reps);
    if (reps == null) return;
    this.run(this.api.saveSet(this.date, e.slot, n, { kg: num(c.kg), reps }), () => this.clearDraft(e, n));
  }

  private clearDraft(e: MyLogExercise, n: number): void {
    this.drafts.update((d) => {
      const { [`${e.slot}-${n}`]: _, ...rest } = d;
      return rest;
    });
  }

  private run(call: Observable<MySessionLogSummary>, done?: () => void): void {
    this.error.set(null);
    call.subscribe({
      next: (summary) => {
        this.savedAt.set(summary.savedAt);
        done?.();
        this.load();
      },
      error: (err: HttpErrorResponse) => this.fail(err),
    });
  }

  private fail(err: HttpErrorResponse): void {
    this.error.set(`Chưa lưu được: ${err.error?.detail ?? err.message}`);
  }

  protected readonly dash = dash;
}
```

Kg nhập "22,5" → 22.5, "1.320" → 1320 (hàm `num`); hiển thị kg/volume bằng `formatNumber` (vi-VN, "1.320 kg", "7,5 kg").

`session-log-page.component.html` — chép cấu trúc + câu chữ `tpl` của prototype (`.kv/sdd/f12-prototype-HvNhatKy.txt`, phần `<main>`), thay dữ liệu mẫu bằng binding; mọi style inline của prototype chuyển sang class trong `.scss`. Thành phần bắt buộc: link hẹp "Lịch tập" (`routerLink="/lich-tap"`), `header` (h1, dòng ngày, nhãn trạng thái), `ol aria-label="Bài trong buổi"`, `section aria-label="Bài đang ghi"` (Bài k/n, h2, "Video mẫu" khi `videoUrl`, `dl` 4 ô Sets/Reps/RIR/Nghỉ — reps/RIR hiển thị "12–15"/"0–1" thay "-" bằng "–", nghỉ "90s"), đoạn ghi chú coach + lần trước, `div role="table" aria-label="Các set {tên bài}"` với hàng tiêu đề Set/kg/Reps/Xong và từng hàng (input `inputmode="decimal"` placeholder = kg lần trước hoặc trống; input `inputmode="numeric"` placeholder = plannedReps "12–15"; nút `aria-pressed` + `aria-label="Đánh dấu set N xong"`), *(suy ra)* nút "Thêm set" khi số dòng < 10, `radiogroup` "RIR thực tế của bài" 0/1/2/3/4+, `label for="note"` "Ghi chú" + textarea placeholder "Cảm giác, đau mỏi, thay máy…", `p role="status"` "Đã lưu lên máy chủ lúc {HH:mm}. Mở máy khác vẫn thấy dữ liệu này." (chỉ khi `savedAt`), `p role="alert"` lỗi, khối hành động "Lưu dở" / "Hoàn thành buổi" / "Bỏ buổi này" + xác nhận inline *(suy ra)*, *(suy ra)* hẹp "Bài trước"/"Bài tiếp".

`session-log-page.component.scss` — giá trị nguyên văn prototype (không hard-code màu, dùng `var(--…)`):

```scss
:host { display: flex; flex-direction: column; gap: 20px; }
h1 { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 800; line-height: 1; letter-spacing: -.01em; font-size: 38px; }
@media (min-width: 880px) { h1 { font-size: 54px; } }
.head { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: flex-end; gap: 12px; }
.head p { margin: 6px 0 0; font-size: 14px; color: var(--muted); }
.badge { border-radius: 999px; padding: 6px 12px; font-size: 13px; font-weight: 600; }
.badge--draft { background: var(--warnBg); color: var(--warn); }
.badge--done { background: var(--okBg); color: var(--okInk); }      // *(suy ra)*
.badge--skipped { background: var(--pausedBg); color: var(--ink2); } // *(suy ra)*
.badge--new { background: var(--soft); color: var(--navInk); }       // *(suy ra)*
.grid { display: grid; align-items: start; gap: 12px; grid-template-columns: minmax(0, 1fr); }
@media (min-width: 880px) { .grid { gap: 24px; grid-template-columns: minmax(260px, 340px) minmax(0, 1fr); } }
.items { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 8px; min-width: 0; }
.item { display: flex; align-items: center; gap: 12px; padding: 12px 14px; border-radius: 12px; background: var(--surface); box-shadow: inset 0 0 0 1px var(--line); }
.item--now { background: var(--soft); box-shadow: inset 0 0 0 1.5px var(--primary); }
.item--next { background: transparent; box-shadow: inset 0 0 0 1px var(--line); color: var(--ink2); }
.mark { width: 24px; height: 24px; border-radius: 50%; flex-shrink: 0; display: inline-flex; align-items: center; justify-content: center; box-sizing: border-box; border: 2px solid var(--field); }
.mark--done { background: var(--ok); color: var(--onOk); border: 0; }
.mark--now { border: 2px solid var(--primary); }
.item-name { display: block; font-weight: 600; font-size: 15px; }
.item-sets { display: block; margin-top: 2px; font-size: 13px; color: var(--muted); }
.item-vol { font-size: 12px; color: var(--muted); white-space: nowrap; }
.current { background: var(--surface); border: 1.5px solid var(--primary); border-radius: 12px; padding: 20px; display: flex; flex-direction: column; gap: 14px; }
.current-index { margin: 0; font-size: 13px; color: var(--primary); font-weight: 600; }
.current h2 { margin: 2px 0 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 800; font-size: 31px; line-height: 1.1; }
.video { display: inline-flex; align-items: center; gap: 6px; font-size: 13px; text-decoration: none; border: 1px solid var(--field); border-radius: 999px; padding: 8px 12px; }
.dose { margin: 0; display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px; font-size: 12px; }
.dose div { background: var(--soft); border-radius: 12px; padding: 8px 10px; }
.dose dt { color: var(--navInk); }
.dose dd { margin: 2px 0 0; font-weight: 600; font-size: 15px; }
.coach { margin: 0; font-size: 14px; color: var(--ink2); line-height: 1.55; }
.sets { display: flex; flex-direction: column; gap: 8px; max-width: 520px; }
.set-row { display: grid; grid-template-columns: 40px minmax(0,1fr) minmax(0,1fr) 64px; gap: 8px; align-items: center; }
.set-head { font-size: 12px; color: var(--muted); }
.set-n { font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 700; font-size: 22px; text-align: center; }
.set-row input { box-sizing: border-box; width: 100%; height: 48px; border-radius: 14px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 14px; font: inherit; font-size: 15px; text-align: center; }
.done { width: 100%; height: 48px; border-radius: 12px; cursor: pointer; display: flex; align-items: center; justify-content: center; background: transparent; color: var(--faint); border: 1px solid var(--field); }
.done[aria-pressed='true'] { background: var(--ok); color: var(--onOk); border: 0; }
.rir { display: flex; flex-direction: column; gap: 8px; max-width: 520px; }
.rir-label, .note label { font-size: 14px; font-weight: 600; }
.rir-options { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 6px; }
.rir-options button { height: 44px; border-radius: 999px; font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; background: transparent; color: var(--ink); border: 1px solid var(--field); }
.rir-options button[aria-checked='true'] { background: var(--primary); color: var(--onPrimary); border: 0; }
.note { display: flex; flex-direction: column; gap: 6px; }
.note textarea { box-sizing: border-box; width: 100%; border-radius: 14px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 12px 14px; font: inherit; font-size: 15px; line-height: 1.5; resize: vertical; }
.saved { margin: 0; font-size: 13px; color: var(--ok); display: flex; align-items: center; gap: 6px; }
.failed { margin: 0; font-size: 13px; color: var(--alert); }                      // *(suy ra)*
.actions { position: sticky; bottom: 0; margin: 0 -20px -24px; padding: 12px 20px 20px; background: var(--chrome); border-top: 1px solid var(--line); display: flex; flex-direction: column; gap: 8px; z-index: 2; }
@media (min-width: 880px) { .actions { position: static; margin: 0; padding: 0; background: none; border-top: 0; flex-direction: row; flex-wrap: wrap; gap: 10px; align-items: center; } }
.btn-ghost { height: 50px; padding: 0 22px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
.btn-primary { height: 50px; padding: 0 26px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary); font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 700; font-size: 20px; cursor: pointer; }
.btn-text { background: none; border: 0; color: var(--muted); font: inherit; font-size: 14px; padding: 10px; cursor: pointer; }
.back { display: inline-flex; align-items: center; gap: 4px; text-decoration: none; font-size: 14px; color: var(--muted); min-height: 32px; align-self: flex-start; }
@media (min-width: 880px) { .back { display: none; } }
```

- [ ] **Step 3: Chạy — xanh**

Run: `cd frontend && npx ng test client --watch=false --include="**/tracking/*.spec.ts" --include="**/session-log/*.spec.ts"` → PASS.
Run: `cd frontend && npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client` → PASS.

- [ ] **Step 4: So ảnh**

Chạy `npm run start:client` (proxy API compose), đăng nhập học viên có phase Đang chạy, mở `/nhat-ky/<hôm nay>`; so với prototype `HvNhatKy` (mở `docs/duobexiuuu-coaching-design.html`) ở 390px và 1280px: cỡ h1 54/38px, lưới 2 cột, ô input 48px radius 14px, nút 50px, thanh hành động sticky đáy khi hẹp. Chụp hai ảnh đính kèm report task.

- [ ] **Step 5: Commit**

```bash
git add frontend/projects/client/src/app/tracking frontend/projects/client/src/app/session-log frontend/projects/client/src/app/app.routes.ts
git commit -m "feat(client-web): F12 T11 màn Nhật ký buổi tập /nhat-ky/:ngay lưu từng set

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 12: [UI] Màn HvCheckIn "Check-in ngày" (`/check-in`) + nút rail "Check-in hôm nay"

**Screen:** `HvCheckIn` → `/check-in?ngay=` (tech-design §3 "Thiết kế giao diện (UI)"; bản trích `.kv/sdd/f12-prototype-HvCheckIn.txt`); shell: nút rail "Check-in hôm nay".

**Files:**
- Create: `frontend/projects/client/src/app/check-in/check-in-page.component.ts`, `.html`, `.scss`, `.spec.ts`
- Modify: `frontend/projects/client/src/app/app.routes.ts` (`{ path: 'check-in', loadComponent: () => import('./check-in/check-in-page.component').then(m => m.CheckInPageComponent), title: 'Check-in ngày — Duobexiuuu Coaching' }`)
- Modify: `frontend/projects/client/src/app/shell/client-shell.component.ts` (+ spec nếu có) — rail: link-nút "Check-in hôm nay" giữa `nav` và khối người dùng

**Interfaces:**
- Consumes: `MyTrackingApi.checkIn/saveCheckIn`, model (Task 11), `plan-format` (`ddMM`, `weekdayLong`, `weekdayShort`, `formatNumber`).
- Produces: route `/check-in`.

(Không sở hữu id — UI cho BR check-in thuộc Task 4, 9; ghi comment id khi chạm.)

- [ ] **Step 1: Test đỏ**

`check-in-page.component.spec.ts` (API giả trả `MyCheckIn` mẫu prototype: 23/11, tuần 2, ngày nghỉ, cân 72,2, bước 4210, ngủ 7, tuân thủ 9/8, 7 ngày gần nhất):

```ts
// h1 "Check-in hôm nay" khi ngay = hôm nay (không có query); ?ngay=2026-11-20 → "Check-in 20/11" *(suy ra)*
// dòng "Thứ Hai 23/11, tuần 2. Ngày nghỉ theo lịch." ; có buổi → "Thứ Hai 23/11, tuần 2. Buổi Push."
// ô Cân nặng (kg) "72,2", Bước "4.210", Ngủ (giờ) "7,0"; câu "Bước chân có thể cập nhật lại vào cuối ngày."
// radiogroup Tuân thủ tập (1–10) aria-checked ở "9", Tuân thủ ăn ở "8"
// khối buổi: null → "Buổi tập hôm nay: ngày nghỉ (lấy từ lịch). Nếu bạn có tập bù, hãy ghi trong nhật ký buổi tập."; ("Push","Completed") →
//   "Buổi tập hôm nay: Push, hoàn thành."; ("Push","NotLogged") → "Buổi tập hôm nay: Push (theo lịch, chưa ghi nhật ký)." *(suy ra hai câu sau)*
// metrics có "Waist" → có ô "Vòng eo (cm)" *(suy ra)*; không có → không có ô
// "Lưu check-in" → api.saveCheckIn('2026-11-23', { weightKg: 72.2, steps: 4210, sleepHours: 7, trainingAdherence: 9, dietAdherence: 8, waistCm: null, note: null })
//   rồi hiện role="status" "Đã lưu check-in 23/11 lên máy chủ."
// lỗi 400 checkin.value_invalid detail "Cân nặng phải từ 20 đến 300 kg." → role="alert" hiện detail *(suy ra)*
// bảng "7 ngày gần nhất": 7 dòng mới nhất trước ("T2 23/11" …), ô null → "chưa nhập"; dòng là link /check-in?ngay=… *(suy ra)*
// KHÔNG có câu "Chưa lưu. Nếu mất mạng…" (offline ngoài phạm vi)
// canEdit false (coaching_ended) → form disabled, không có nút lưu, câu "Bạn đã kết thúc coaching." *(suy ra)*
```

Shell spec: rail rộng có link "Check-in hôm nay" `routerLink="/check-in"`.

Run: `cd frontend && npx ng test client --watch=false --include="**/check-in/*.spec.ts" --include="**/shell/*.spec.ts"` → FAIL.

- [ ] **Step 2: Component + shell**

`check-in-page.component.ts` — standalone, OnPush, Signals: `date` = query `ngay` ?? hôm nay (giờ VN — dùng helper "hôm nay" của F11 `plan-format`/`MyPlanApi.today().today` nếu có, nếu không `new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date())`); `data = signal<MyCheckIn|null>`; form là các signal chuỗi (`weight`, `steps`, `sleep`, `waist`, `note`) + số (`training`, `diet`); `save()` parse dấu phẩy và dấu chấm hàng nghìn (`'4.210'` → 4210, `'72,2'` → 72.2; chuỗi rỗng → null), gọi `saveCheckIn`, cập nhật `data`, `saved.set(true)`; lắng nghe `queryParamMap` để đổi ngày khi bấm dòng bảng.

`check-in-page.component.html` — cấu trúc + câu chữ `tpl` prototype (`<main>` của `.kv/sdd/f12-prototype-HvCheckIn.txt`): link hẹp "Hôm nay" (`routerLink="/hom-nay"`), `header` (h1, dòng ngày), lưới `cols` 2 cột: `form` (lưới 3 ô Cân/Bước/Ngủ, câu nhắc bước, 2 `fieldset` radiogroup 10 nút, *(suy ra)* ô vòng eo, khối buổi nền soft, Ghi chú textarea placeholder "Đau mỏi, ăn ngoài, ngủ không sâu…", `p role="status"` thành công, `p role="alert"` lỗi, khối hành động với nút submit "Lưu check-in"), `section aria-labelledby="h-7"` h2 "7 ngày gần nhất" + bảng Ngày/Cân/Bước/Ngủ.

`check-in-page.component.scss` (nguyên văn prototype):

```scss
:host { display: flex; flex-direction: column; gap: 20px; }
header { display: flex; flex-direction: column; gap: 6px; }
h1 { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 800; line-height: 1; letter-spacing: -.01em; font-size: 38px; }
@media (min-width: 880px) { h1 { font-size: 54px; } }
header p { margin: 0; font-size: 14px; color: var(--ink2); }
.cols { display: grid; align-items: start; gap: 20px; grid-template-columns: minmax(0, 1fr); }
@media (min-width: 880px) { .cols { gap: 28px; grid-template-columns: minmax(0, 1.25fr) minmax(0, 1fr); } }
form { display: flex; flex-direction: column; gap: 18px; min-width: 0; }
.metrics { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 10px; }
.field { display: flex; flex-direction: column; gap: 6px; }
.field label, legend { font-size: 14px; font-weight: 600; }
.field input { box-sizing: border-box; width: 100%; height: 48px; border-radius: 14px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 14px; font: inherit; font-size: 15px; }
.hint { margin: -8px 0 0; font-size: 12px; color: var(--muted); }
fieldset { margin: 0; padding: 0; border: 0; display: flex; flex-direction: column; gap: 8px; }
legend { margin-bottom: 8px; }
.scale { display: grid; grid-template-columns: repeat(10, minmax(0, 1fr)); gap: 4px; }
.scale button { height: 44px; border-radius: 10px; font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; padding: 0; background: var(--surface); color: var(--ink); border: 1px solid var(--field); }
.scale button[aria-checked='true'] { background: var(--primary); color: var(--onPrimary); border: 0; }
.session { background: var(--soft); border-radius: 14px; padding: 12px 14px; font-size: 14px; color: var(--navInk); }
textarea { box-sizing: border-box; width: 100%; border-radius: 14px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 12px 14px; font: inherit; font-size: 15px; line-height: 1.5; resize: vertical; }
.ok { margin: 0; padding: 12px 14px; border-radius: 14px; background: var(--okBg); color: var(--okInk); font-size: 14px; }
.failed { margin: 0; padding: 12px 14px; border-radius: 14px; background: var(--warnBg); color: var(--alert); font-size: 14px; } // *(suy ra)*
.actions { position: sticky; bottom: 0; margin: 0 -20px -24px; padding: 12px 20px 20px; background: var(--chrome); border-top: 1px solid var(--line); display: flex; flex-direction: column; gap: 8px; z-index: 2; }
@media (min-width: 880px) { .actions { position: static; margin: 0; padding: 0; background: none; border-top: 0; flex-direction: row; flex-wrap: wrap; gap: 10px; align-items: center; } }
.btn-primary { height: 50px; padding: 0 26px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary); font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 700; font-size: 20px; cursor: pointer; }
.recent { display: flex; flex-direction: column; gap: 10px; min-width: 0; }
.recent h2 { margin: 0; font-family: 'Barlow Condensed', 'Be Vietnam Pro', sans-serif; font-weight: 700; font-size: 24px; }
.table-wrap { overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; background: var(--tableBg); }
table { width: 100%; border-collapse: collapse; font-size: 14px; font-variant-numeric: tabular-nums; }
th[scope='col'] { padding: 12px 14px; font-weight: 500; font-size: 13px; color: var(--muted); text-align: left; border-bottom: 1px solid var(--line); }
th[scope='col'].num { text-align: right; }
tbody th, tbody td { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); }
tbody th { text-align: left; font-weight: 500; }
tbody td { text-align: right; }
tbody tr:hover { background: var(--rowHover); }
.back { display: inline-flex; align-items: center; gap: 4px; text-decoration: none; font-size: 14px; color: var(--muted); min-height: 32px; align-self: flex-start; }
@media (min-width: 880px) { .back { display: none; } }
```

Định dạng bảng: ngày `weekdayShort + ' ' + ddMM` ("T2 23/11"), cân `formatNumber(v, 1)` ("72,2"), bước `formatNumber(v)` ("10.900"), ngủ `formatNumber(v, 1)` ("7,0"), null → "chưa nhập".

Shell (`client-shell.component.ts`) — thêm trong rail (chỉ rộng), sau `nav`:

```html
<a class="checkin-cta" routerLink="/check-in">Check-in hôm nay</a>
```

```scss
.checkin-cta { display: flex; align-items: center; justify-content: center; height: 44px; border-radius: 999px; background: var(--primary); color: var(--onPrimary); text-decoration: none; font-weight: 600; font-size: 14px; }
```

- [ ] **Step 3: Chạy — xanh**

Run: `cd frontend && npx ng test client --watch=false --include="**/check-in/*.spec.ts" --include="**/shell/*.spec.ts"` → PASS; tổng `npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client` → PASS.

- [ ] **Step 4: So ảnh** `/check-in` với prototype `HvCheckIn` ở 390px và 1280px (cỡ h1, lưới 3 ô, thang 10 nút 44px radius 10px, nút "Lưu check-in" 50px, bảng). Ảnh vào report.

- [ ] **Step 5: Commit**

```bash
git add frontend/projects/client/src/app/check-in frontend/projects/client/src/app/shell frontend/projects/client/src/app/app.routes.ts
git commit -m "feat(client-web): F12 T12 màn Check-in ngày /check-in, nút rail Check-in hôm nay

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 13: [UI] Phần F12 của HvHomNay (Việc còn thiếu, bước chân, chấm trạng thái) và HvLich (nhãn trạng thái, "Mở nhật ký buổi") + e2e `@web`

**Screen:** `HvHomNay` → `/hom-nay`, `HvLich` → `/lich-tap` (tech-design §3 "Thiết kế giao diện (UI)", mục HvHomNay/HvLich phần F12; bản trích `.kv/sdd/f11-prototype-HvHomNay.txt`, `.kv/sdd/f11-prototype-HvLich.txt`).

**Files:**
- Modify: `frontend/projects/client/src/app/plan/my-plan.models.ts` (`MyToday.todos`, `MyToday.steps`, `MyStripDay.logStatus`, `MySession.logStatus` khớp DTO Task 10)
- Modify: `frontend/projects/client/src/app/home/client-home.component.{ts,html,scss,spec.ts}`
- Modify: `frontend/projects/client/src/app/schedule/schedule-page.component.{ts,html,scss,spec.ts}`
- Create: `frontend/e2e/steps/student-tracking.steps.ts`
- Modify: `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature` (gỡ tag 3 scenario `@web`)

**Interfaces:**
- Consumes: DTO Task 10, `MyPlanApi.today()/week()` (F11), route `/nhat-ky/:ngay`, `/check-in` (Task 11–12), e2e hạ tầng F11 (`frontend/e2e/steps/student-plan.steps.ts` — đăng nhập học viên, dựng phase qua API admin; dùng lại helper, không bind lại câu đã có).
- Produces: không.

(Không sở hữu id — UI cho BR 040–043 của F12 thuộc Task 10; ghi comment id khi chạm.)

- [ ] **Step 1: Test đỏ**

`client-home.component.spec.ts` thêm:

```ts
// tiêu đề cột phải "Việc còn thiếu" (thay "Chỉ tiêu hôm nay" của F11)
// todos.log ("Push", NotStarted, 0/7) → thẻ link /nhat-ky/<today> "Nhật ký buổi Push" + "Chưa ghi 0/7 bài. Ghi sau khi tập xong.", chấm --warn
// todos.log Draft 3/7 → "Lưu dở, 3/7 bài." *(suy ra)*
// todos.checkIn true → thẻ link /check-in "Check-in hôm nay" + "Cân nặng lúc vừa thức dậy, bước chân, giấc ngủ", chấm --primary
// không còn việc → "Đã xong việc hôm nay." *(suy ra)*
// steps (3150, 8000, 4850, 39) → "Bước chân hôm nay", "Chỉ tiêu 8.000–10.000", "3.150", "bước, còn 4.850", thanh role="img" aria-label="Đạt 39% chỉ tiêu tối thiểu" width 39%
// steps.min null → không có thanh, không có "còn"
// thẻ "Buổi hôm nay" là link /nhat-ky/<today> có "Bắt đầu ghi buổi tập"; todos.log Draft → "Ghi tiếp buổi tập" *(suy ra)*
// dải tuần: logStatus Completed → chấm --ok; Draft → chấm --warn; khác → không chấm
```

`schedule-page.component.spec.ts` thêm:

```ts
// nhãn ngày: logStatus Completed → "Đã tập" (--okBg/--okInk), Draft → "Lưu dở" (--warnBg/--warn), Skipped → "Bỏ buổi" (--pausedBg) *(suy ra)*;
//   null giữ nhãn F11 ("Hôm nay"/"Chưa tập"/"Nghỉ")
// chi tiết buổi ngày ≤ hôm nay → link "Mở nhật ký buổi" routerLink /nhat-ky/<date>; ngày sau hôm nay → không có link
```

Run: `cd frontend && npx ng test client --watch=false --include="**/home/*.spec.ts" --include="**/schedule/*.spec.ts"` → FAIL.

- [ ] **Step 2: Cài đặt**

Home — cột phải theo prototype (`.kv/sdd/f11-prototype-HvHomNay.txt`): h2 "Việc còn thiếu" (Barlow 700 24px), thẻ việc (`text-decoration: none; color: var(--ink); background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; align-items: center; gap: 12px`; chấm 10px radius 50%; tiêu đề 600 15px; mô tả 13px `--muted`; mũi tên 18px), thẻ bước chân (`background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; gap: 10px`; số Barlow 800 36px; thanh 8px radius 999px nền `--soft`, phần đạt `--primary`), giữ thẻ nước/muối F11, "Thực đơn mỗi ngày", "Buổi kế tiếp". Thẻ "Buổi hôm nay" thành `<a [routerLink]="['/nhat-ky', today]">` với chip "Bắt đầu ghi buổi tập" (`align-self: flex-start; background: var(--onPrimary); color: var(--primary); border-radius: 999px; padding: 10px 18px; font-weight: 600; font-size: 15px`). Chấm dải tuần: `width: 6px; height: 6px; border-radius: 50%` nền `--ok` / `--warn` / transparent.

Lịch — map `logStatus` sang nhãn + nền như spec ở Step 1; nút "Mở nhật ký buổi" theo prototype (`display: inline-flex; align-items: center; height: 44px; padding: 0 18px; border-radius: 999px; background: var(--primary); color: var(--onPrimary); text-decoration: none; font-weight: 600; font-size: 14px`).

- [ ] **Step 3: Chạy — xanh**

Run: `cd frontend && npx ng test client --watch=false --include="**/home/*.spec.ts" --include="**/schedule/*.spec.ts"` → PASS; tổng `npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client` → PASS.

- [ ] **Step 4: e2e `@web`**

`frontend/e2e/steps/student-tracking.steps.ts` — bind (Playwright, hai `BrowserContext` cho hai thiết bị):
- `Given học viên đã ghi set 1 của bài "…" ngày "…" là … kg × … reps trên điện thoại` → context 1 (viewport 390×844) mở `/nhat-ky/<ngày>`, chọn bài, nhập kg/reps, bấm "Đánh dấu set 1 xong", chờ "Đã lưu lên máy chủ".
- `When học viên mở nhật ký buổi "…" hôm nay trên máy tính` → context 2 (1280×800, đăng nhập lại cùng học viên) mở `/nhat-ky/<hôm nay>`.
- `Then học viên thấy set 1 của bài "…" là … kg × … reps` → ô kg/reps hàng 1 có giá trị.
- `Given học viên đã check-in hôm nay với cân nặng "…" kg` → API học viên (`PUT /api/client/me/check-ins/<hôm nay>`).
- `When học viên sửa cân nặng check-in hôm nay thành "…" kg` → mở `/check-in`, sửa ô "Cân nặng (kg)", bấm "Lưu check-in", chờ "Đã lưu check-in".
- `Then học viên có đúng một check-in hôm nay với cân nặng "…" kg` → bảng "7 ngày gần nhất" dòng hôm nay có cân đó và chỉ một dòng hôm nay.
- `Given học viên chưa check-in hôm nay` → không làm gì; `When học viên check-in hôm nay với cân nặng "…" kg` → `/check-in`, nhập, lưu; `Then việc còn thiếu hôm nay không có check-in hôm nay` → mở `/hom-nay`, cột "Việc còn thiếu" không có thẻ "Check-in hôm nay".

Gỡ tag: "Học viên ghi set trên điện thoại rồi mở máy tính vẫn thấy", "Học viên check-in hôm nay rồi sửa cân nặng", "Học viên thấy việc còn thiếu rồi check-in".

Run (compose, `AUTH_PERMIT_PER_MINUTE=1000`): `cd frontend && npm run e2e -- --name "Học viên ghi set trên điện thoại rồi mở máy tính vẫn thấy"` và hai scenario còn lại → PASS.
`grep -c "@chua-lam-f12" features/hoc-vien/nhat-ky/nhat-ky-checkin.feature` → 1 (scenario `@manual` NFR-f12-nhat-ky-checkin-003 — kiểm tay theo tech-design §6, giữ `@ignore`).

- [ ] **Step 5: So ảnh + truy vết**

So `/hom-nay` và `/lich-tap` với prototype `HvHomNay`/`HvLich` ở 390px và 1280px (ảnh vào report). Chạy `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f12-nhat-ky-checkin` → mọi BR/ADR F12 có annotation trong code + test.

- [ ] **Step 6: Commit**

```bash
git add frontend/projects/client/src/app/plan/my-plan.models.ts frontend/projects/client/src/app/home frontend/projects/client/src/app/schedule frontend/e2e/steps/student-tracking.steps.ts features/hoc-vien/nhat-ky/nhat-ky-checkin.feature
git commit -m "feat(client-web): F12 T13 Việc còn thiếu, bước chân, trạng thái tập trên Hôm nay và Lịch + e2e

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

## Self-review (to-plan)

1. **Spec coverage:** BR 001–044 của F12 mỗi id đúng một dòng sở hữu (Task 1–4, 7, 9, 10); NFR-001/002 ở Task 6, NFR-003/004 ở Task 7 (+ check-in đồng thời Task 9); Out of Scope (offline, đồng hồ nghỉ, bài ngoài giáo án, coach sửa) không có task — đúng.
2. **Placeholder scan:** không có TBD/TODO; code Domain/Application/Infra/component đầy đủ; test tích hợp Task 5 và test component liệt kê đủ tên + dữ liệu + kỳ vọng từng ca.
3. **Type consistency:** `SessionLog.Start/RecordSet/RemoveSet/SetActualRir/SetNote/Complete/Skip/Reopen/Progress/SetsOf/ExerciseAt`, `TrainingLogPolicy.CheckStart/CheckEdit/CheckCheckIn`, `SessionLogHistory.Previous/Volume`, `PastSet`, `ISessionLogRepository` (5 thành viên), `ICheckInRepository` (3), `StudentPlanReader.LoadDayAsync`, `SessionLogWriter.WriteAsync(date, change, volume?, ct)`, DTO — dùng thống nhất ở Task 1–13.
4. **UI marking:** Task 11 (HvNhatKy), 12 (HvCheckIn + shell), 13 (HvHomNay, HvLich) — đều có trong tech-design §3 "Thiết kế giao diện (UI)".
5. **Ownership:** `bash "D:/project/kv-engineering/kv-engineering/hooks/check-plan-ownership" 2026-12-14-f12-nhat-ky-checkin` → exit 0.
