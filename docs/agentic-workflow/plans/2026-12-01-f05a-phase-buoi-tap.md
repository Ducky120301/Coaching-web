---
doc-id: 2026-12-01-f05a-phase-buoi-tap
status: ready
---

# F05a — Phase và buổi tập: Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). User mark Ready sau khi review.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Coach soạn được phase nháp cho học viên — thông tin phase, lịch tuần mẫu, buổi tập, bài từ thư viện kèm liều — và thư viện bài tập không xoá được bài đang dùng (BR-f05a-phase-buoi-tap-001→034).

**Architecture:** Aggregate `Program` (1/học viên) + `Phase` sở hữu `PhaseSession`/`SessionExercise`; lưu nháp gửi trọn phase (`PUT`, rowversion); lịch tuần là cột `Weekday` của buổi; liều là bộ giá trị cố định, chỉ lưu RIR (RPE = 10 − RIR); bài trong buổi là bản chụp, FK tới thư viện + `PhaseExerciseUsage` thay `NoExerciseUsage`. Web admin thêm khối "Đang xem học viên" trên rail, màn Giáo án, Soạn phase, Thêm buổi theo `AdSoanGiaoAn`/`AdThemBuoi`.

**Tech Stack:** .NET 10, EF Core 10, Liquibase 4.33.0, Reqnroll.xUnit, Testcontainers.MsSql · Angular 22 (zoneless), Vitest · @cucumber/cucumber + Playwright.

## Global Constraints

- Làm trên nhánh `main`, không worktree (quyết định của user). Không push.
- Dependency rule: `Api → Application → Domain`; `Infrastructure → Application, Domain`; Domain không tham chiếu EF/ASP.NET.
- Không gọi `DateTime.Now`/`DateTime.UtcNow` trong Domain/Application; ngày nghiệp vụ `DateOnly`, giờ Việt Nam qua `IClock`.
- Schema chỉ đổi qua Liquibase `database/changelog/v0.7.0/`; KHÔNG dùng `dotnet ef migrations`. Không thêm package mới.
- Phase: tên bắt buộc ≤ 100; ngày bắt đầu bắt buộc (quá khứ được); số tuần 1–52; số buổi mỗi tuần 1–7; mục tiêu ≤ 200; ghi chú lịch tuần ≤ 2000; tuần n = 7 ngày từ ngày bắt đầu + 7×(n−1); ngày kết thúc = bắt đầu + 7×số tuần − 1; phase mới là Nháp; 1 chương trình/học viên, nhiều nháp được; nháp không chặn nhau về ngày, chỉ chặn chồng với phase Đã lên lịch/Đang chạy; học viên Đã kết thúc coaching thì không tạo/sửa/xoá phase.
- Buổi: tên bắt buộc ≤ 100; kiểu thuộc PUSH, PULL, LEGS, UPPER, LOWER, FULL BODY, POS, ANT, ARMS, CHEST + BACK, SHOULDERS + ARMS, GLUTES, QUADS hoặc trống; nhóm cơ chính ≤ 200; thời lượng dự kiến 45/60/75 phút hoặc trống; ghi chú cho học viên ≤ 2000; lịch tuần mẫu: thứ ≤ 1 buổi, buổi ≤ 1 thứ; nháp lưu được khi buổi chưa xếp/chưa có bài.
- Bài trong buổi: chỉ bài đang không ẩn của coach; được lặp; có thứ tự; Sets 1–6; Reps 5–6, 6–8, 8–10, 8–12, 10–12, 12–15, 15–20, 20–30, AMRAP; RIR 0, 1, 2, 3, 4, 0–1, 1–2, 2–3; RPE = 10 − RIR; nghỉ 45, 60, 90, 120, 150, 180, 240 giây; ghi chú ≤ 500; liều mặc định lấy từng giá trị hợp lệ của thư viện, còn lại 3 / 8–10 / 1–2 / 120; bản chụp tên, nhóm cơ, dụng cụ, link video lúc thêm.
- Bài đang có trong bất kỳ phase nào (kể cả Nháp) không xoá được khỏi thư viện (409 `exercise.in_use`).
- Mã lỗi và câu chữ theo bảng API Contracts của tech-design, nguyên văn.
- `NFR-f05a-phase-buoi-tap-001`: mở/lưu phase 52 tuần × 7 buổi × 12 bài p95 < 500 ms (kiểm tay Task 9). `NFR-f05a-phase-buoi-tap-002`: AdminOnly, lọc `CoachId`, học viên 403. `NFR-f05a-phase-buoi-tap-003`: rời trang khi còn thay đổi chưa lưu thì hỏi xác nhận.
- Route admin tiếng Việt: `/hoc-vien/:id/giao-an`, `/hoc-vien/:id/giao-an/:phaseId`, `/hoc-vien/:id/giao-an/:phaseId/them-buoi`; rail có khối "Đang xem học viên" (Hồ sơ, Giáo án).
- FE bám **chính xác** prototype `docs/duobexiuuu-coaching-design.html` page `AdSoanGiaoAn` (tab Tổng quan phase, Lịch và buổi tập) và `AdThemBuoi`; màn Giáo án là *suy ra* theo tech-design (PO duyệt). Breakpoint 880px; không hard-code màu; kiểm ở 390px và 1280px.
- Living doc `features/giao-an/soan/phase-buoi-tap.feature` đã chốt — KHÔNG sửa. `@api` chạy Reqnroll, `@web` chạy CucumberJS, `@manual` không chạy.
- `reqnroll.json` `missingOrPendingStepsOutcome: Error`: scenario của task sau fail missing step cho tới khi được bind; mọi lỗi khác phải sửa.
- Annotation truy vết: `// @BR-f05a-phase-buoi-tap-<số>` / `// @ADR-f05a-phase-buoi-tap-<số>` tại code thực thi và trên test (SQL `-- @…`, TS `// @…`).
- Lệnh verify tổng: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"` và `cd frontend && npm run test:ci`. Máy ít RAM: dừng docker compose trước khi chạy suite backend.
- Commit message kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
  ```

---

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Schema v0.7.0 + tạo/xem/danh sách phase + thông tin phase | BR-001–007, 010, 011, 031; ADR-001, 007 |
| 2 | Lưu nháp + chồng ngày + xoá nháp | BR-008, 009, 029, 030; ADR-003 |
| 3 | Buổi tập và lịch tuần mẫu | BR-012–019; ADR-002 |
| 4 | Bài trong buổi: liều, RIR↔RPE, bản chụp, liều mặc định | BR-020–028, 032, 034; ADR-004, 005 |
| 5 | Bài đang dùng không xoá được | BR-033; ADR-006 |
| 6 | [UI] Giáo án + khối "Đang xem học viên" | — |
| 7 | [UI] Soạn phase | — |
| 8 | [UI] Thêm buổi | — |
| 9 | e2e @web + CLAUDE.md | — |

---

### Task 1: Schema v0.7.0 + tạo/xem/danh sách phase + thông tin phase

**Files:**
- Create: `database/changelog/v0.7.0/changelog.xml`, `database/changelog/v0.7.0/0001-phases.xml`, `database/changelog/v0.7.0/scripts/0001-phases.sql`, `database/changelog/v0.7.0/rollback/0001-phases.rollback.sql`
- Modify: `database/changelog/db.changelog-master.xml`
- Create (Domain `backend/src/Coaching.Domain/Plans/`): `PhaseStatus.cs`, `SessionType.cs`, `SessionTypes.cs`, `PhaseCalendar.cs`, `OptionalText.cs`, `Program.cs`, `PhaseInfo.cs`, `Phase.cs`, `PhaseSession.cs` (hình dạng — Task 3 thêm hành vi, Task 4 thêm `Exercises`), `SessionDraft.cs` (`SessionDraft` + `SessionExerciseDraft`, chỉ là record dữ liệu — Task 2 dùng trong `SavePhaseCommand`), `IProgramRepository.cs`, `IPhaseRepository.cs`. KHÔNG tạo `SessionExercise.cs` / `ExerciseSnapshot.cs` / `PlanDose.cs` (Task 4).
- Create (Application `backend/src/Coaching.Application/Plans/`): `PhaseErrors.cs`, `PhaseDtos.cs`, `Commands/CreatePhase.cs`, `Queries/GetPhase.cs`, `Queries/ListPhases.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`
- Create (Infrastructure): `backend/src/Coaching.Infrastructure/Persistence/Configurations/ProgramConfiguration.cs`, `PhaseConfiguration.cs`, `PhaseSessionConfiguration.cs` (KHÔNG có `SessionExerciseConfiguration.cs` — Task 4); `backend/src/Coaching.Infrastructure/Persistence/Repositories/ProgramRepository.cs`, `PhaseRepository.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs`, `backend/src/Coaching.Infrastructure/DependencyInjection.cs`
- Create: `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PhaseTests.cs`, `backend/tests/Coaching.Domain.Tests/Plans/PhaseCalendarTests.cs` (mới)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseRequests.cs`, `Plans/PhaseSchemaTests.cs`, `Plans/PhaseCrudTests.cs` (mới); Modify `backend/tests/Coaching.Api.IntegrationTests/Foods/FoodSchemaTests.cs` (bỏ giả định "v0.6.0-tag là changeset cuối")
- Acceptance: `backend/tests/Coaching.Acceptance/Support/PlanText.cs`, `Support/PhaseApi.cs`, `Steps/PhaseSteps.cs` (mới)
- Living docs bind: Rule `@BR-f05a-phase-buoi-tap-001`…`007`, 2/3 scenario của `@BR-f05a-phase-buoi-tap-031`. KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes (F02/F03/F04, có sẵn): `AggregateRoot<Guid>`, `Entity<Guid>`, `DomainException(code, message)`, `Result<T>`/`Result`/`Error(Code, Message, Kind, Extensions)`/`ErrorKind`, `CurrentCoach.GetAsync(ct)`, `StudentErrors.CoachNotFound`, `StudentErrors.NotFound` (`student.not_found` — dùng thay `PhaseErrors.StudentNotFound`), `IStudentRepository.GetAsync(Guid id, Guid coachId, ct)`, `Student.CoachingStatus`/`CoachingStatus.Ended`, `StudentVersion.Format(byte[])` (internal, cùng assembly), `IUnitOfWork.SaveChangesAsync`, `AdminControllerBase`, `ResultExtensions.ToActionResult/ToProblem`; test: `ApiFactory`, `ApiCollection.Name`, `StudentRequests.Url/CreateAsync/ErrorCodeAsync`, `ExerciseRequests.NewCoachAsync/StudentClientAsync`; acceptance: `AcceptanceContext` (`Clock`, `Host`, `Client()`, `SendJsonAsync`, `LastResponse`), `StudentApi` (`AdminToken`, `Ids`, `EnsureAsync`, `GetAsync`, `TryChangeStatusAsync`, `AssertErrorAsync`), `StepText.ParseDate/VietnamDate/Quoted`, Background `coach "Coach Duobexiuuu" đã đăng nhập` (đã bind — `StudentCreateSteps.CoachLoggedIn`).
- Produces:
  - Domain (`Coaching.Domain.Plans`):
    - `enum PhaseStatus { Draft, Scheduled, Running, Ended }`
    - `enum SessionType { Push, Pull, Legs, Upper, Lower, FullBody, Pos, Ant, Arms, ChestBack, ShouldersArms, Glutes, Quads }`; `static class SessionTypes { IReadOnlyList<string> AllCodes; string ToCode(SessionType); SessionType? Parse(string?) }` (mã lỗi `session.type_invalid`)
    - `static class PhaseCalendar { DateOnly EndDate(DateOnly start, int weeks); IReadOnlyList<(int Number, DateOnly Start, DateOnly End)> Weeks(DateOnly start, int weeks) }`
    - `sealed class Program : AggregateRoot<Guid> { Guid CoachId; Guid StudentId; static Program Create(Guid coachId, Guid studentId) }` (lỗi `program.owner_required`)
    - `sealed record PhaseInfo(string? Name, DateOnly? StartDate, int? Weeks, int? SessionsPerWeek, string? Goal, string? ScheduleNote)`
    - `sealed class Phase : AggregateRoot<Guid>` — đúng skeleton: `ProgramId, CoachId, StudentId, Name, StartDate, Weeks, SessionsPerWeek, Goal, ScheduleNote, Status, Version, Sessions, EndDate`, hằng `NameMaxLength = 100, GoalMaxLength = 200, NoteMaxLength = 2000, MinWeeks = 1, MaxWeeks = 52, MinSessions = 1, MaxSessions = 7`; `static Phase CreateDraft(Guid programId, Guid coachId, Guid studentId, PhaseInfo info)`; `void UpdateInfo(PhaseInfo info)` (lỗi `phase.owner_required`, `phase.name_required`, `phase.name_too_long`, `phase.start_required`, `phase.weeks_out_of_range`, `phase.sessions_per_week_out_of_range`, `phase.goal_too_long`, `phase.note_too_long`)
    - `sealed class PhaseSession : Entity<Guid>` — hình dạng: `Position, Name, Type (SessionType?), MuscleGroups, DurationMinutes, Note, Weekday (int?)`; hằng `NameMaxLength = 100, MuscleGroupsMaxLength = 200, NoteMaxLength = 2000`. KHÔNG có `Exercises` (Task 4 thêm); hành vi (tạo/sửa buổi) thêm ở Task 3
    - `sealed record SessionDraft(Guid? Id, string? Name, string? Type, string? MuscleGroups, int? DurationMinutes, string? Note, int? Weekday, IReadOnlyList<SessionExerciseDraft> Exercises)`; `sealed record SessionExerciseDraft(Guid? Id, Guid ExerciseId, int? Sets, string? Reps, string? Rir, string? Rpe, int? RestSeconds, string? Note)` — đúng skeleton, chỉ dữ liệu (Task 2 dùng trong `SavePhaseCommand`, Task 3/4 dùng trong `ReplaceSessions`)
    - `interface IProgramRepository { Task<Program?> FindByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default); void Add(Program p); }`
    - `interface IPhaseRepository { Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default); Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default); void Add(Phase p); }` (Task 2 thêm `GetForUpdateAsync`, `ListPublishedInProgramAsync`, `Remove`; Task 5 thêm `UsesExerciseAsync`)
  - Application (`Coaching.Application.Plans`): `PhaseErrors.NotFound` (404 `phase.not_found`), `PhaseErrors.StudentEnded` (409 `phase.student_ended` "Học viên đã kết thúc coaching."); DTO đúng skeleton: `PhaseListItemDto`, `WeekRangeDto`, `SessionExerciseDto` (chỉ khai báo — Task 4 thêm mapping), `PhaseSessionDto`, `PhaseDetailDto` (+ `From(...)`; `PhaseSessionDto.From(PhaseSession s)` truyền `Exercises: Array.Empty<SessionExerciseDto>()` — Task 4 thay bằng `SessionExerciseMapping.ToDtos(s.Exercises)`); `Commands.CreatePhaseCommand(string? Name, DateOnly? StartDate, int? Weeks, int? SessionsPerWeek, string? Goal, string? ScheduleNote)`; `Commands.CreatePhaseHandler.HandleAsync(Guid studentId, CreatePhaseCommand, ct) → Result<PhaseDetailDto>`; `Queries.GetPhaseHandler.HandleAsync(Guid id, ct) → Result<PhaseDetailDto>`; `Queries.ListPhasesHandler.HandleAsync(Guid studentId, ct) → Result<IReadOnlyList<PhaseListItemDto>>`.
  - Infrastructure: `ProgramConfiguration`, `PhaseConfiguration` (`HasMany(Sessions)` → bảng `PhaseSessions`, FK bóng `PhaseId`, cascade), `PhaseSessionConfiguration : IEntityTypeConfiguration<PhaseSession>` (entity thường, KHÔNG `OwnsMany`); `internal sealed class ProgramRepository(AppDbContext db)`, `internal sealed class PhaseRepository(AppDbContext db)` — `GetAsync` nạp `.Include(p => p.Sessions)` (Task 4 thêm `.ThenInclude(s => s.Exercises)`).
  - Api: `GET /api/admin/students/{studentId}/phases` → 200 | 404 `student.not_found`; `POST /api/admin/students/{studentId}/phases` → 201 (+ Location `/api/admin/phases/{id}`) | 400 `phase.*` | 404 | 409 `phase.student_ended`; `GET /api/admin/phases/{id}` → 200 | 404 `phase.not_found`.
  - DB: Liquibase `v0.7.0-0001-phases` (4 bảng `Programs`, `Phases`, `PhaseSessions`, `SessionExercises`; FK `SessionExercises.ExerciseId → Exercises` NO ACTION; unique lọc `(PhaseId, Weekday) WHERE Weekday IS NOT NULL`), tag `v0.7.0` cuối.
  - Test support: `PhaseRequests` (`Start`, `StudentPhasesUrl`, `PhaseUrl`, `Command`, `CreateAsync`, `GetAsync`, `ListAsync`, `ChangeCoachingStatusAsync`, `CountAsync`, `AssertProblemAsync`); acceptance `PlanText` (`WeekdayPattern`, `Weekday`, `WeekdayOf`), `PhaseApi` (`Url`, `DefaultStart`, `Ids`, `CurrentStudent`, `CurrentPhase`, `Student`, `Phase`, `IdOf`, `Command`, `TryCreateAsync`, `CreateOkAsync`, `GetAsync`, `ListAsync`, `ProgramCountsAsync`, `AssertErrorAsync`) — học viên luôn tạo qua `StudentApi.EnsureAsync` nên có trong `StudentApi.Ids` (Task 4 `PlanExerciseApi` dựa vào đó).

**Owns:** `@BR-f05a-phase-buoi-tap-001`, `@BR-f05a-phase-buoi-tap-002`, `@BR-f05a-phase-buoi-tap-003`, `@BR-f05a-phase-buoi-tap-004`, `@BR-f05a-phase-buoi-tap-005`, `@BR-f05a-phase-buoi-tap-006`, `@BR-f05a-phase-buoi-tap-007`, `@BR-f05a-phase-buoi-tap-010`, `@BR-f05a-phase-buoi-tap-011`, `@BR-f05a-phase-buoi-tap-031` | `@ADR-f05a-phase-buoi-tap-001`, `@ADR-f05a-phase-buoi-tap-007`

Quyết định (ghi lại cho Task 2/3/4/5):
- **Schema đủ 4 bảng ngay Task 1** (một changeset `v0.7.0-0001-phases`, tag `v0.7.0` cuối). EF Task 1 chỉ map `Program`, `Phase`, `PhaseSession`; `PhaseSession` là **entity thường** (không owned) với `PhaseSessionConfiguration` riêng, quan hệ `Phase.Sessions` một-nhiều, FK bóng `PhaseId`, `OnDelete(Cascade)` (khớp FK DB). Bảng `SessionExercises` có sẵn nhưng chưa map — Task 4 tạo `SessionExercise`, `ExerciseSnapshot`, `PlanDose`, `SessionExerciseConfiguration` và thêm `PhaseSession.Exercises`.
- **Hình dạng tối thiểu ở Task 1**: `PhaseSession` chỉ có thuộc tính + ctor private (EF dựng); hành vi thêm ở Task 3. `SessionDraft`/`SessionExerciseDraft` (record skeleton) tạo ở Task 1 để Task 2 khai báo `SavePhaseCommand.Sessions` — Task 3/4 KHÔNG tạo lại, chỉ dùng.
- `SessionType` + `SessionTypes` (Parse/ToCode) tạo ở Task 1 vì EF và `PhaseSessionDto` cần; annotation `@BR-…-018` + test ở Task 3. Kiểu buổi lưu tên enum (`FullBody`, `ChestBack`…) trong cột `Type`; API dùng mã `FULL BODY`, `CHEST + BACK`….
- `PhaseInfo` kiểm `SessionsPerWeek` 1–7 ngay Task 1 nhưng KHÔNG gắn `@BR-…-012` (skeleton) — Task 3 gắn annotation + test + step.
- **Unique lọc `IX_PhaseSessions_PhaseId_Weekday` `(PhaseId, Weekday) WHERE [Weekday] IS NOT NULL`** đúng tech-design (ADR-002), khai báo cả trong EF model (`HasFilter`) để EF xếp thứ tự lệnh UPDATE khi một buổi "nhường" thứ cho buổi khác. Rủi ro cho **Task 3**: đổi chéo thứ giữa hai buổi trong một lần lưu là vòng phụ thuộc → EF không xếp được (hoặc SQL 2601 → `UniqueConstraintException`); Task 3 phải có test cho trường hợp chuyển buổi sang thứ đang có buổi khác và xử lý nếu đỏ. Có CHECK `Weekday BETWEEN 0 AND 6`, `DurationMinutes IN (45, 60, 75)`.
- FK `SessionExercises.ExerciseId → Exercises` (NO ACTION) có ở DB ngay Task 1; Task 5 dựa vào lỗi 547.
- `Programs.CreatedAt` (tech-design) là cột `datetimeoffset` có DEFAULT `SYSDATETIMEOFFSET()` do DB điền — KHÔNG map EF (Program.Create không nhận thời điểm, không gọi đồng hồ trong Domain).
- Bước kiểm `phase … có mục tiêu …`/ghi chú/đổi tên (2 scenario BR-010, 2 BR-011, scenario 3 của BR-031) cần `PUT` → step bind ở **Task 2** (annotation code + Domain/integration test vẫn ở Task 1).
- Tên `Program` trùng lớp `Program` (global) của host Api: file test KHÔNG được dùng tên ngắn `Program` khi đã `using Coaching.Domain.Plans;` (chỉ `ApiFactory`/`ApiHost`/`ExerciseRequests` dùng `WebApplicationFactory<Program>` và các file này không import `Plans`).

Ghi chú bind step (đã soát mọi `Steps/*.cs` — không trùng regex; mọi regex neo `^…$`):
| Step trong living doc | Binding |
|---|---|
| Background `coach "Coach Duobexiuuu" đã đăng nhập` | có sẵn `StudentCreateSteps.CoachLoggedIn` |
| `học viên "…" đã có phase nháp "…"` / `… đang có phase nháp "…"` / `… có phase nháp "…"` (Given) | **mới** `PhaseSteps.HasDraft` (một regex; Task 2–5 dùng lại) |
| `học viên "…" đang coaching` / `… đang tạm dừng coaching` / `… đã kết thúc coaching` | **mới** `IsCoaching` / `IsPaused` / `HasEnded` |
| `học viên "…" có phase nháp "…" bắt đầu thứ Ba 10/11/2026, dài 4 tuần` | **mới** `HasDraftStartingOn` |
| `coach tạo phase "…" cho học viên đó` / `coach tạo thêm phase "…" cho học viên đó` | **mới** `Create` (một regex) |
| `coach tạo phase với tên trống cho học viên đó` / `coach tạo phase có tên dài 101 ký tự cho học viên đó` | **mới** `CreateBlankName` / `CreateLongName` |
| `coach tạo phase "…" cho học viên đó bắt đầu từ hôm qua` / `… mà không có ngày bắt đầu` | **mới** `CreateStartingYesterday` / `CreateWithoutStart` |
| `coach tạo phase "…" dài <so_tuan> tuần cho học viên đó` | **mới** `CreateWithWeeks` |
| `coach tạo phase "…" bắt đầu <ngay_bat_dau>, dài <so_tuan> tuần cho học viên đó` | **mới** `CreateStartingWithWeeks` |
| `coach xem các tuần của phase "…"` | **mới** `ViewWeeks` |
| `học viên "…" có một chương trình gồm hai phase "…" và "…"` | **mới** `OneProgramWithTwoPhases` |
| `phase "…" ở trạng thái Nháp` | **mới** `IsDraft` |
| `học viên "…" có hai phase nháp` | **mới** `HasTwoDrafts` (Task 2 dùng lại ở BR-009) |
| `học viên "…" có phase "…"` / `học viên "…" có phase nháp "…"` (Then) | **mới** `HasPhase` (một regex) |
| `phase không được lưu vì thiếu tên phase` / `… vì tên phase quá 100 ký tự` / `… vì thiếu ngày bắt đầu` / `… vì số tuần phải từ 1 đến 52` | **mới** `NameMissing` / `NameTooLong` / `StartMissing` / `WeeksOutOfRange` (chuỗi đúng nguyên văn, KHÔNG regex chung — Task 2/3 thêm lý do khác) |
| `phase "…" được lưu với ngày bắt đầu là hôm qua` / `phase "…" có <so_tuan> tuần` / `phase "…" kết thúc ngày <ngay_ket_thuc>` | **mới** `StartsYesterday` / `HasWeeks` / `EndsOn` |
| `tuần 1 là 10/11–16/11 và tuần 2 là 17/11–23/11` | **mới** `FirstTwoWeeks` |
| `phase không được tạo vì học viên đã kết thúc coaching` | **mới** `RejectedStudentEnded` |
| BR-010 ×2, BR-011 ×2, BR-031 "Phase nháp cũ của học viên đã kết thúc coaching không sửa được" | bind ở **Task 2** (cần `PUT`); tới lúc đó fail `No matching step definition found` |

- [x] **Step 1: Viết Domain test cho `Program`, `Phase`, `PhaseCalendar`**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseTests
{
    private static readonly Guid CoachId = Guid.NewGuid();
    private static readonly Guid StudentId = Guid.NewGuid();
    internal static readonly DateOnly Start = new(2026, 11, 10);

    internal static PhaseInfo Info(string? name = "PPL + Upper") => new(name, Start, 4, 4, null, null);

    internal static Phase Draft(PhaseInfo? info = null)
    {
        var program = Program.Create(CoachId, StudentId);
        return Phase.CreateDraft(program.Id, CoachId, StudentId, info ?? Info());
    }

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f05a-phase-buoi-tap-001 @ADR-f05a-phase-buoi-tap-001: một chương trình cho một học viên; mọi phase trỏ về chương trình đó
    [Fact]
    public void BR001_Phases_of_a_student_belong_to_the_students_program()
    {
        var program = Program.Create(CoachId, StudentId);

        var first = Phase.CreateDraft(program.Id, CoachId, StudentId, Info("PPL + Upper"));
        var second = Phase.CreateDraft(program.Id, CoachId, StudentId, Info("Thử Full body"));

        Assert.NotEqual(Guid.Empty, program.Id);
        Assert.Equal((CoachId, StudentId), (program.CoachId, program.StudentId));
        Assert.Equal(program.Id, first.ProgramId);
        Assert.Equal(program.Id, second.ProgramId);
        Assert.NotEqual(first.Id, second.Id);
    }

    // @ADR-f05a-phase-buoi-tap-001: chương trình và phase luôn có chủ (coach + học viên)
    [Fact]
    public void ADR001_Program_and_phase_need_their_owners()
    {
        Assert.Equal("program.owner_required", ErrorOf(() => Program.Create(Guid.Empty, StudentId)));
        Assert.Equal("program.owner_required", ErrorOf(() => Program.Create(CoachId, Guid.Empty)));
        Assert.Equal("phase.owner_required", ErrorOf(() => Phase.CreateDraft(Guid.Empty, CoachId, StudentId, Info())));
    }

    // @BR-f05a-phase-buoi-tap-002: phase mới luôn là Nháp, chưa có buổi
    [Fact]
    public void BR002_New_phase_is_a_draft_without_sessions()
    {
        var phase = Draft();

        Assert.Equal(PhaseStatus.Draft, phase.Status);
        Assert.Equal((CoachId, StudentId), (phase.CoachId, phase.StudentId));
        Assert.Empty(phase.Sessions);
    }

    // @BR-f05a-phase-buoi-tap-003: tên trống / chỉ khoảng trắng → thiếu tên
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BR003_Name_is_required(string? name) => Assert.Equal("phase.name_required", ErrorOf(() => Draft(Info(name))));

    // @BR-f05a-phase-buoi-tap-003: bỏ khoảng trắng đầu/cuối; 100 ký tự lưu được, 101 thì không
    [Fact]
    public void BR003_Name_is_trimmed_and_at_most_100_characters()
    {
        Assert.Equal("PPL + Upper", Draft(Info("  PPL + Upper ")).Name);
        Assert.Equal(100, Draft(Info($"  {new string('a', 100)}  ")).Name.Length);
        Assert.Equal("phase.name_too_long", ErrorOf(() => Draft(Info(new string('a', 101)))));
    }

    // @BR-f05a-phase-buoi-tap-004: bắt buộc, quá khứ vẫn được
    [Fact]
    public void BR004_Start_date_is_required_and_may_be_in_the_past()
    {
        Assert.Equal(new DateOnly(2020, 1, 6), Draft(Info() with { StartDate = new DateOnly(2020, 1, 6) }).StartDate);
        Assert.Equal("phase.start_required", ErrorOf(() => Draft(Info() with { StartDate = null })));
    }

    // @BR-f05a-phase-buoi-tap-005
    [Theory]
    [InlineData(1)]
    [InlineData(52)]
    public void BR005_Weeks_from_1_to_52_are_kept(int weeks) =>
        Assert.Equal(weeks, Draft(Info() with { Weeks = weeks }).Weeks);

    // @BR-f05a-phase-buoi-tap-005
    [Theory]
    [InlineData(0)]
    [InlineData(53)]
    [InlineData(-1)]
    [InlineData(null)]
    public void BR005_Weeks_outside_1_to_52_are_rejected(int? weeks) =>
        Assert.Equal("phase.weeks_out_of_range", ErrorOf(() => Draft(Info() with { Weeks = weeks })));

    // @BR-f05a-phase-buoi-tap-007: ngày kết thúc = bắt đầu + 7×số tuần − 1 (10/11, 4 tuần → 07/12, không phải 08/12)
    [Fact]
    public void BR007_End_date_follows_start_and_weeks() =>
        Assert.Equal(new DateOnly(2026, 12, 7), Draft().EndDate);

    // @BR-f05a-phase-buoi-tap-010: không bắt buộc, bỏ khoảng trắng đầu/cuối, ≤ 200 ký tự
    [Fact]
    public void BR010_Goal_is_optional_trimmed_and_at_most_200_characters()
    {
        Assert.Null(Draft().Goal);
        Assert.Null(Draft(Info() with { Goal = "   " }).Goal);
        Assert.Equal("Recomp · giảm mỡ, tăng cơ", Draft(Info() with { Goal = " Recomp · giảm mỡ, tăng cơ " }).Goal);
        Assert.Equal(200, Draft(Info() with { Goal = new string('g', 200) }).Goal!.Length);
        Assert.Equal("phase.goal_too_long", ErrorOf(() => Draft(Info() with { Goal = new string('g', 201) })));
    }

    // @BR-f05a-phase-buoi-tap-011: không bắt buộc, ≤ 2000 ký tự
    [Fact]
    public void BR011_Schedule_note_is_optional_and_at_most_2000_characters()
    {
        Assert.Null(Draft().ScheduleNote);
        const string note = "Nghỉ Thứ 4 và Chủ nhật. Lệch lịch thì giữ đúng thứ tự Push → Pull → Legs → Upper.";
        Assert.Equal(note, Draft(Info() with { ScheduleNote = note }).ScheduleNote);
        Assert.Equal(2000, Draft(Info() with { ScheduleNote = new string('n', 2000) }).ScheduleNote!.Length);
        Assert.Equal("phase.note_too_long", ErrorOf(() => Draft(Info() with { ScheduleNote = new string('n', 2001) })));
    }

    // @ADR-f05a-phase-buoi-tap-001: UpdateInfo kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên
    [Fact]
    public void ADR001_Update_info_is_all_or_nothing()
    {
        var phase = Draft(Info() with { Goal = "Giảm mỡ" });

        Assert.Equal("phase.note_too_long", ErrorOf(() =>
            phase.UpdateInfo(new PhaseInfo("PPL", new DateOnly(2026, 12, 1), 8, 5, "Tăng cơ", new string('n', 2001)))));
        Assert.Equal(("PPL + Upper", Start, 4, 4, "Giảm mỡ"),
            (phase.Name, phase.StartDate, phase.Weeks, phase.SessionsPerWeek, phase.Goal));

        phase.UpdateInfo(new PhaseInfo("PPL", new DateOnly(2026, 12, 1), 8, 5, "Tăng cơ", "Nghỉ CN"));

        Assert.Equal(("PPL", new DateOnly(2026, 12, 1), 8, 5, "Tăng cơ", "Nghỉ CN"),
            (phase.Name, phase.StartDate, phase.Weeks, phase.SessionsPerWeek, phase.Goal, phase.ScheduleNote));
        Assert.Equal(new DateOnly(2027, 1, 25), phase.EndDate); // 01/12 + 7×8 − 1
    }
}
```

`backend/tests/Coaching.Domain.Tests/Plans/PhaseCalendarTests.cs`:
```csharp
using System.Globalization;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseCalendarTests
{
    // @BR-f05a-phase-buoi-tap-006: tuần n = 7 ngày từ ngày bắt đầu + 7×(n−1) — bắt đầu thứ Ba thì tuần là thứ Ba → thứ Hai
    [Fact]
    public void BR006_Week_n_is_the_7_day_block_from_start_plus_7_times_n_minus_1()
    {
        var weeks = PhaseCalendar.Weeks(new DateOnly(2026, 11, 10), 4);

        Assert.Equal(4, weeks.Count);
        Assert.Equal((1, new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 16)), weeks[0]);
        Assert.Equal((2, new DateOnly(2026, 11, 17), new DateOnly(2026, 11, 23)), weeks[1]);
        Assert.Equal((4, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 7)), weeks[3]);
        Assert.Equal(DayOfWeek.Tuesday, weeks[0].Start.DayOfWeek); // không kéo về thứ Hai 09/11
    }

    // @BR-f05a-phase-buoi-tap-007
    [Theory]
    [InlineData("2026-11-10", 4, "2026-12-07")]
    [InlineData("2026-12-29", 2, "2027-01-11")]
    [InlineData("2026-11-10", 1, "2026-11-16")]
    public void BR007_End_date_is_start_plus_7_times_weeks_minus_1(string start, int weeks, string end) =>
        Assert.Equal(DateOnly.Parse(end, CultureInfo.InvariantCulture),
            PhaseCalendar.EndDate(DateOnly.Parse(start, CultureInfo.InvariantCulture), weeks));
}
```

- [x] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: FAIL — build error `CS0234: The type or namespace name 'Plans' does not exist in the namespace 'Coaching.Domain'`.

- [x] **Step 3: Domain — `Coaching.Domain/Plans/**`**

`backend/src/Coaching.Domain/Plans/PhaseStatus.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-007: đủ 4 trạng thái để F06 chỉ thêm chuyển trạng thái. F05 chỉ tạo <see cref="Draft"/>;
/// chồng ngày chỉ so với <see cref="Scheduled"/>/<see cref="Running"/>. Lưu dạng chuỗi.
/// </summary>
public enum PhaseStatus
{
    Draft,
    Scheduled,
    Running,
    Ended,
}
```

`backend/src/Coaching.Domain/Plans/SessionType.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>Kiểu buổi tập (13 kiểu cố định). Mã hiển thị/API ở <see cref="SessionTypes"/>; DB lưu tên enum.</summary>
public enum SessionType
{
    Push,
    Pull,
    Legs,
    Upper,
    Lower,
    FullBody,
    Pos,
    Ant,
    Arms,
    ChestBack,
    ShouldersArms,
    Glutes,
    Quads,
}
```

`backend/src/Coaching.Domain/Plans/SessionTypes.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>Mã kiểu buổi trên API/web ↔ <see cref="SessionType"/>.</summary>
public static class SessionTypes
{
    private static readonly IReadOnlyList<(SessionType Type, string Code)> Map =
    [
        (SessionType.Push, "PUSH"),
        (SessionType.Pull, "PULL"),
        (SessionType.Legs, "LEGS"),
        (SessionType.Upper, "UPPER"),
        (SessionType.Lower, "LOWER"),
        (SessionType.FullBody, "FULL BODY"),
        (SessionType.Pos, "POS"),
        (SessionType.Ant, "ANT"),
        (SessionType.Arms, "ARMS"),
        (SessionType.ChestBack, "CHEST + BACK"),
        (SessionType.ShouldersArms, "SHOULDERS + ARMS"),
        (SessionType.Glutes, "GLUTES"),
        (SessionType.Quads, "QUADS"),
    ];

    public static IReadOnlyList<string> AllCodes { get; } = Map.Select(m => m.Code).ToList();

    public static string ToCode(SessionType type) => Map.Single(m => m.Type == type).Code;

    /// <summary>Trống → không có kiểu; mã khác danh sách → session.type_invalid. Không phân biệt hoa/thường.</summary>
    public static SessionType? Parse(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;
        var trimmed = code.Trim();
        foreach (var (type, value) in Map)
        {
            if (string.Equals(value, trimmed, StringComparison.OrdinalIgnoreCase))
                return type;
        }
        throw new DomainException("session.type_invalid", "Kiểu buổi không có trong danh sách.");
    }
}
```

`backend/src/Coaching.Domain/Plans/PhaseCalendar.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>Lịch của phase theo ngày nghiệp vụ (DateOnly, giờ Việt Nam do IClock quyết ngày hôm nay).</summary>
public static class PhaseCalendar
{
    // @BR-f05a-phase-buoi-tap-007: ngày kết thúc = bắt đầu + 7×số tuần − 1
    public static DateOnly EndDate(DateOnly start, int weeks) => start.AddDays(7 * weeks - 1);

    // @BR-f05a-phase-buoi-tap-006: tuần n là 7 ngày từ bắt đầu + 7×(n−1), không kéo về thứ Hai
    public static IReadOnlyList<(int Number, DateOnly Start, DateOnly End)> Weeks(DateOnly start, int weeks) =>
        Enumerable.Range(1, weeks)
            .Select(n => (n, start.AddDays(7 * (n - 1)), start.AddDays(7 * n - 1)))
            .ToList();
}
```

`backend/src/Coaching.Domain/Plans/OptionalText.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

internal static class OptionalText
{
    /// <summary>Trống/chỉ khoảng trắng → null; còn lại bỏ khoảng trắng đầu/cuối và không dài quá <paramref name="maxLength"/>.</summary>
    public static string? Normalize(string? text, int maxLength, string code, string message)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var trimmed = text.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException(code, message);
        return trimmed;
    }
}
```

`backend/src/Coaching.Domain/Plans/Program.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// @BR-f05a-phase-buoi-tap-001 @ADR-f05a-phase-buoi-tap-001: chương trình của một học viên — gốc nhóm các phase, tạo ngầm khi
/// coach tạo phase đầu tiên. Duy nhất theo StudentId (chỉ mục duy nhất trong DB). Phase trỏ tới bằng Id.
/// </summary>
public sealed class Program : AggregateRoot<Guid>
{
    public Guid CoachId { get; private set; }

    public Guid StudentId { get; private set; }

    private Program() { }

    private Program(Guid id) : base(id) { }

    public static Program Create(Guid coachId, Guid studentId)
    {
        if (coachId == Guid.Empty || studentId == Guid.Empty)
            throw new DomainException("program.owner_required", "Chương trình phải thuộc một học viên của coach.");
        return new Program(Guid.CreateVersion7()) { CoachId = coachId, StudentId = studentId };
    }
}
```

`backend/src/Coaching.Domain/Plans/PhaseInfo.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-001: thông tin chung của phase (tạo và lưu nháp dùng chung). null = coach chưa nhập —
/// <see cref="Phase.UpdateInfo"/> báo lỗi theo mã.
/// </summary>
public sealed record PhaseInfo(string? Name, DateOnly? StartDate, int? Weeks, int? SessionsPerWeek, string? Goal, string? ScheduleNote);
```

`backend/src/Coaching.Domain/Plans/Phase.cs`:
```csharp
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

    private readonly List<PhaseSession> _sessions = [];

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

    /// <summary>rowversion do SQL Server sinh, dùng chặn ghi đè khi lưu nháp.</summary>
    public byte[] Version { get; private set; } = [];

    // @BR-f05a-phase-buoi-tap-007
    public DateOnly EndDate => PhaseCalendar.EndDate(StartDate, Weeks);

    public IReadOnlyList<PhaseSession> Sessions => _sessions.OrderBy(s => s.Position).ToList();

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
        };
        phase.UpdateInfo(info);
        return phase;
    }

    /// <summary>@ADR-f05a-phase-buoi-tap-001: kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên.</summary>
    public void UpdateInfo(PhaseInfo info)
    {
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
}
```

`backend/src/Coaching.Domain/Plans/PhaseSession.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Một buổi tập của phase (bảng PhaseSessions). <see cref="Weekday"/>: 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp ngày.
/// Chỉ Phase tạo/sửa buổi.
/// </summary>
public sealed class PhaseSession : Entity<Guid>
{
    public const int NameMaxLength = 100;
    public const int MuscleGroupsMaxLength = 200;
    public const int NoteMaxLength = 2000;

    public int Position { get; private set; }

    public string Name { get; private set; } = default!;

    public SessionType? Type { get; private set; }

    public string? MuscleGroups { get; private set; }

    public int? DurationMinutes { get; private set; }

    public string? Note { get; private set; }

    public int? Weekday { get; private set; }

    private PhaseSession() { }

    private PhaseSession(Guid id) : base(id) { }
}
```

`backend/src/Coaching.Domain/Plans/SessionDraft.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-003: một buổi trong bản lưu nháp gửi trọn phase. <see cref="Id"/> null = buổi mới;
/// <see cref="Type"/> là mã kiểu buổi ("FULL BODY"…); <see cref="Weekday"/> 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp.
/// </summary>
public sealed record SessionDraft(
    Guid? Id,
    string? Name,
    string? Type,
    string? MuscleGroups,
    int? DurationMinutes,
    string? Note,
    int? Weekday,
    IReadOnlyList<SessionExerciseDraft> Exercises);

/// <summary>
/// @ADR-f05a-phase-buoi-tap-003: một dòng bài trong buổi của bản lưu nháp. <see cref="Id"/> null = dòng mới (server chụp bản từ
/// thư viện); liều để trống = mặc định. Reps/Rir/Rpe là mã ("8-10", "1-2").
/// </summary>
public sealed record SessionExerciseDraft(
    Guid? Id,
    Guid ExerciseId,
    int? Sets,
    string? Reps,
    string? Rir,
    string? Rpe,
    int? RestSeconds,
    string? Note);
```

`backend/src/Coaching.Domain/Plans/IProgramRepository.cs`:
```csharp
namespace Coaching.Domain.Plans;

public interface IProgramRepository
{
    /// <summary>@BR-f05a-phase-buoi-tap-001: chương trình (duy nhất) của học viên thuộc coach; null = chưa có phase nào.</summary>
    Task<Program?> FindByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default);

    void Add(Program p);
}
```

`backend/src/Coaching.Domain/Plans/IPhaseRepository.cs`:
```csharp
namespace Coaching.Domain.Plans;

public interface IPhaseRepository
{
    /// <summary>Phase (kèm buổi tập) của coach; phase của coach khác coi như không tồn tại.</summary>
    Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default);

    /// <summary>Mọi phase của học viên, theo ngày bắt đầu rồi tên.</summary>
    Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default);

    void Add(Phase p);
}
```

- [x] **Step 4: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: PASS — 22 test (`PhaseTests` 18, `PhaseCalendarTests` 4), build 0 warning.

- [x] **Step 5: Viết schema test cho v0.7.0**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSchemaTests.cs`:
```csharp
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseSchemaTests(ApiFactory factory)
{
    private async Task<string[]> ColumnsAsync(AppDbContext db, string table) =>
        (await db.Database
            .SqlQuery<string>($"SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {table}")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();

    // @ADR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-001: changeset v0.7.0-0001 tạo 4 bảng; một chương trình mỗi học viên
    // (unique StudentId); buổi/bài xoá theo phase (CASCADE); bài trỏ thư viện bằng FK NO ACTION (ADR-f05a-phase-buoi-tap-006)
    [Fact]
    public async Task Changelog_v0_7_0_creates_the_plan_tables()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.7.0-0001-phases"}")
            .SingleAsync());

        Assert.Equal(new[] { "CoachId", "CreatedAt", "Id", "StudentId" }, await ColumnsAsync(db, "Programs"));
        Assert.Equal(
            new[]
            {
                "CoachId", "Goal", "Id", "Name", "ProgramId", "ScheduleNote", "SessionsPerWeek", "StartDate", "Status", "StudentId",
                "Version", "Weeks",
            },
            await ColumnsAsync(db, "Phases"));
        Assert.Equal(
            new[] { "DurationMinutes", "Id", "MuscleGroups", "Name", "Note", "PhaseId", "Position", "Type", "Weekday" },
            await ColumnsAsync(db, "PhaseSessions"));
        Assert.Equal(
            new[]
            {
                "Equipment", "ExerciseId", "Id", "MuscleGroup", "Name", "Note", "Position", "Reps", "RestSeconds", "Rir", "SessionId",
                "Sets", "VideoUrl",
            },
            await ColumnsAsync(db, "SessionExercises"));

        var types = (await db.Database.SqlQuery<string>(
                $"SELECT CONCAT(TABLE_NAME, '.', COLUMN_NAME, ':', DATA_TYPE) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE (TABLE_NAME = 'Phases' AND COLUMN_NAME = 'StartDate') OR (TABLE_NAME = 'PhaseSessions' AND COLUMN_NAME = 'Weekday') OR (TABLE_NAME = 'SessionExercises' AND COLUMN_NAME IN ('Sets', 'RestSeconds'))")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(
            new[]
            {
                "PhaseSessions.Weekday:tinyint", "Phases.StartDate:date", "SessionExercises.RestSeconds:smallint",
                "SessionExercises.Sets:tinyint",
            },
            types);

        var foreignKeys = (await db.Database.SqlQuery<string>(
                $"SELECT CONCAT([name], ':', [delete_referential_action_desc]) AS [Value] FROM sys.foreign_keys WHERE [parent_object_id] IN (OBJECT_ID(N'Programs'), OBJECT_ID(N'Phases'), OBJECT_ID(N'PhaseSessions'), OBJECT_ID(N'SessionExercises'))")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(
            new[]
            {
                "FK_PhaseSessions_Phases_PhaseId:CASCADE", "FK_Phases_Programs_ProgramId:NO_ACTION",
                "FK_Programs_Coaches_CoachId:NO_ACTION", "FK_Programs_Students_StudentId:NO_ACTION",
                "FK_SessionExercises_Exercises_ExerciseId:NO_ACTION", "FK_SessionExercises_PhaseSessions_SessionId:CASCADE",
            },
            foreignKeys);

        Assert.Equal(1, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE [name] = {"IX_Programs_StudentId"} AND [is_unique] = 1")
            .SingleAsync());
        // @ADR-f05a-phase-buoi-tap-002 (Task 3 gắn BR-014): mỗi thứ tối đa một buổi — unique lọc bỏ buổi chưa xếp ngày
        Assert.Equal(1, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE [name] = {"IX_PhaseSessions_PhaseId_Weekday"} AND [is_unique] = 1 AND [has_filter] = 1")
            .SingleAsync());

        var checks = (await db.Database.SqlQuery<string>(
                $"SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN (OBJECT_ID(N'Phases'), OBJECT_ID(N'PhaseSessions'))")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(
            new[] { "CK_PhaseSessions_DurationMinutes", "CK_PhaseSessions_Weekday", "CK_Phases_SessionsPerWeek", "CK_Phases_Weeks" },
            checks);
    }

    [Fact]
    public async Task Changelog_ends_with_the_v0_7_0_tag()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var last = await db.Database
            .SqlQuery<string>($"SELECT TOP 1 [ID] AS [Value] FROM [DATABASECHANGELOG] ORDER BY [ORDEREXECUTED] DESC")
            .SingleAsync();
        Assert.Equal("v0.7.0-tag", last);
    }
}
```

Sửa `backend/tests/Coaching.Api.IntegrationTests/Foods/FoodSchemaTests.cs` — trong `Changelog_v0_6_0_creates_the_food_library_seed_marker_and_ends_with_the_tag`, thay đoạn
```csharp
        var last = await db.Database
            .SqlQuery<string>($"SELECT TOP 1 [ID] AS [Value] FROM [DATABASECHANGELOG] ORDER BY [ORDEREXECUTED] DESC")
            .SingleAsync();
        Assert.Equal("v0.6.0-tag", last);
```
bằng
```csharp
        // tag v0.6.0 là changeset cuối của v0.6.0 (v0.7.0 trở đi chạy sau nó)
        var v060 = await db.Database
            .SqlQuery<string>($"SELECT [ID] AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] LIKE {"v0.6.0-%"} ORDER BY [ORDEREXECUTED]")
            .ToListAsync();
        Assert.Equal("v0.6.0-tag", v060[^1]);
```

- [x] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseSchemaTests|FullyQualifiedName~Coaching.Api.IntegrationTests.Foods.FoodSchemaTests"`
Expected: FAIL — `Changelog_v0_7_0_creates_the_plan_tables` (`Assert.Equal() Failure: Expected 1, Actual 0`), `Changelog_ends_with_the_v0_7_0_tag` (`Expected "v0.7.0-tag", Actual "v0.6.0-tag"`); 3 test `FoodSchemaTests` PASS.

- [x] **Step 7: Liquibase v0.7.0**

`database/changelog/v0.7.0/changelog.xml`:
```xml
<?xml version="1.0" encoding="UTF-8"?>
<!-- v0.7.0 = F05a phase và buổi tập. Thêm changeset mới TRƯỚC changeset tag. -->
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <include file="0001-phases.xml" relativeToChangelogFile="true"/>

  <changeSet id="v0.7.0-tag" author="duc.hm4@kiotviet.com">
    <tagDatabase tag="v0.7.0"/>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.7.0/0001-phases.xml`:
```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <!-- @ADR-f05a-phase-buoi-tap-001: Programs, Phases, PhaseSessions, SessionExercises -->
  <changeSet id="v0.7.0-0001-phases" author="duc.hm4@kiotviet.com">
    <comment>F05a: chương trình (1/học viên), phase (rowversion), buổi tập (thứ trong tuần), bài trong buổi (bản chụp + liều, FK tới thư viện)</comment>
    <sqlFile path="scripts/0001-phases.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO" stripComments="false"/>
    <rollback>
      <sqlFile path="rollback/0001-phases.rollback.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO"/>
    </rollback>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.7.0/scripts/0001-phases.sql`:
```sql
-- v0.7.0-0001: chương trình, phase, buổi tập, bài trong buổi (F05a)
-- @ADR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-001: một chương trình cho mỗi học viên
CREATE TABLE [Programs] (
    [Id] uniqueidentifier NOT NULL,
    [CoachId] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL CONSTRAINT [DF_Programs_CreatedAt] DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT [PK_Programs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Programs_Coaches_CoachId] FOREIGN KEY ([CoachId]) REFERENCES [Coaches] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Programs_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Students] ([Id]) ON DELETE NO ACTION
);
GO
CREATE UNIQUE INDEX [IX_Programs_StudentId] ON [Programs] ([StudentId]);
GO
CREATE INDEX [IX_Programs_CoachId] ON [Programs] ([CoachId]);
GO
-- @ADR-f05a-phase-buoi-tap-001: phase; Status lưu mã enum dạng chuỗi (@ADR-f05a-phase-buoi-tap-007); Version chặn ghi đè
-- khi lưu nháp (rowversion). Số tuần 1–52 (@BR-f05a-phase-buoi-tap-005), số buổi mỗi tuần 1–7
CREATE TABLE [Phases] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [CoachId] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [StartDate] date NOT NULL,
    [Weeks] int NOT NULL,
    [SessionsPerWeek] int NOT NULL,
    [Goal] nvarchar(200) NULL,
    [ScheduleNote] nvarchar(2000) NULL,
    [Status] nvarchar(20) NOT NULL,
    [Version] rowversion NOT NULL,
    CONSTRAINT [PK_Phases] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Phases_Programs_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [Programs] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [CK_Phases_Weeks] CHECK ([Weeks] BETWEEN 1 AND 52),
    CONSTRAINT [CK_Phases_SessionsPerWeek] CHECK ([SessionsPerWeek] BETWEEN 1 AND 7)
);
GO
-- @BR-f05a-phase-buoi-tap-008: kiểm chồng ngày trong cùng chương trình
CREATE INDEX [IX_Phases_ProgramId_StartDate] ON [Phases] ([ProgramId], [StartDate]);
GO
-- Danh sách phase của học viên (màn Giáo án)
CREATE INDEX [IX_Phases_StudentId_StartDate] ON [Phases] ([StudentId], [StartDate]);
GO
-- @ADR-f05a-phase-buoi-tap-002: lịch tuần mẫu = Weekday của buổi (0 = Thứ Hai … 6 = Chủ nhật, NULL = chưa xếp ngày);
-- mỗi thứ tối đa một buổi = unique lọc (PhaseId, Weekday). Thời lượng dự kiến 45/60/75 phút hoặc NULL.
CREATE TABLE [PhaseSessions] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Type] nvarchar(20) NULL,
    [MuscleGroups] nvarchar(200) NULL,
    [DurationMinutes] int NULL,
    [Note] nvarchar(2000) NULL,
    [Weekday] tinyint NULL,
    CONSTRAINT [PK_PhaseSessions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseSessions_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_PhaseSessions_Weekday] CHECK ([Weekday] BETWEEN 0 AND 6),
    CONSTRAINT [CK_PhaseSessions_DurationMinutes] CHECK ([DurationMinutes] IN (45, 60, 75))
);
GO
CREATE INDEX [IX_PhaseSessions_PhaseId] ON [PhaseSessions] ([PhaseId]);
GO
CREATE UNIQUE INDEX [IX_PhaseSessions_PhaseId_Weekday] ON [PhaseSessions] ([PhaseId], [Weekday]) WHERE [Weekday] IS NOT NULL;
GO
-- @ADR-f05a-phase-buoi-tap-005 @BR-f05a-phase-buoi-tap-032: bản chụp tên/nhóm cơ/dụng cụ/link video lúc thêm;
-- @ADR-f05a-phase-buoi-tap-004: liều (Sets, mã Reps, mã RIR, nghỉ giây) — chỉ lưu RIR;
-- @ADR-f05a-phase-buoi-tap-006 @BR-f05a-phase-buoi-tap-033: FK tới thư viện NO ACTION — bài đang dùng không xoá được
CREATE TABLE [SessionExercises] (
    [Id] uniqueidentifier NOT NULL,
    [SessionId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [ExerciseId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [MuscleGroup] nvarchar(100) NOT NULL,
    [Equipment] nvarchar(100) NOT NULL,
    [VideoUrl] nvarchar(2048) NULL,
    [Sets] tinyint NOT NULL,
    [Reps] nvarchar(10) NOT NULL,
    [Rir] nvarchar(5) NOT NULL,
    [RestSeconds] smallint NOT NULL,
    [Note] nvarchar(500) NULL,
    CONSTRAINT [PK_SessionExercises] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SessionExercises_PhaseSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [PhaseSessions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_SessionExercises_Exercises_ExerciseId] FOREIGN KEY ([ExerciseId]) REFERENCES [Exercises] ([Id]) ON DELETE NO ACTION
);
GO
CREATE INDEX [IX_SessionExercises_SessionId] ON [SessionExercises] ([SessionId]);
GO
-- @ADR-f05a-phase-buoi-tap-006: "bài có đang dùng không" = 1 truy vấn theo ExerciseId
CREATE INDEX [IX_SessionExercises_ExerciseId] ON [SessionExercises] ([ExerciseId]);
GO
```

`database/changelog/v0.7.0/rollback/0001-phases.rollback.sql`:
```sql
-- Rollback v0.7.0-0001 (thứ tự ngược)
DROP TABLE IF EXISTS [SessionExercises];
GO
DROP TABLE IF EXISTS [PhaseSessions];
GO
DROP TABLE IF EXISTS [Phases];
GO
DROP TABLE IF EXISTS [Programs];
GO
```

Sửa `database/changelog/db.changelog-master.xml` — thêm sau dòng include v0.6.0:
```xml
  <include file="v0.7.0/changelog.xml" relativeToChangelogFile="true"/>
```

- [x] **Step 8: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseSchemaTests|FullyQualifiedName~Coaching.Api.IntegrationTests.Foods.FoodSchemaTests"`
Expected: PASS — 5 test (2 `PhaseSchemaTests`, 3 `FoodSchemaTests`).

- [x] **Step 9: Viết integration test API tạo/xem/danh sách phase**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseRequests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Students;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

internal static class PhaseRequests
{
    public static readonly DateOnly Start = new(2026, 11, 10);

    public static string StudentPhasesUrl(Guid studentId) => $"{StudentRequests.Url}/{studentId}/phases";

    public static string PhaseUrl(Guid id) => $"/api/admin/phases/{id}";

    public static CreatePhaseCommand Command(string? name = "PPL + Upper", DateOnly? start = null, int? weeks = 4,
        int? sessionsPerWeek = 4) =>
        new(name, start ?? Start, weeks, sessionsPerWeek, null, null);

    public static async Task<PhaseDetailDto> CreateAsync(HttpClient client, Guid studentId, CreatePhaseCommand? command = null)
    {
        var response = await client.PostAsJsonAsync(StudentPhasesUrl(studentId), command ?? Command());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static async Task<PhaseDetailDto> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<PhaseDetailDto>(PhaseUrl(id)))!;

    public static async Task<List<PhaseListItemDto>> ListAsync(HttpClient client, Guid studentId) =>
        (await client.GetFromJsonAsync<List<PhaseListItemDto>>(StudentPhasesUrl(studentId)))!;

    /// <summary>Đổi trạng thái coaching qua API F02 (Active / Paused / Ended).</summary>
    public static async Task ChangeCoachingStatusAsync(HttpClient admin, Guid studentId, string status)
    {
        var current = (await admin.GetFromJsonAsync<StudentDetailDto>($"{StudentRequests.Url}/{studentId}"))!;
        var response = await admin.PostAsJsonAsync($"{StudentRequests.Url}/{studentId}/coaching-status",
            new { status, reason = "Kiểm thử phase", version = current.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static async Task<int> CountAsync(ApiFactory factory, FormattableString sql)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database.SqlQuery<int>(sql).SingleAsync();
    }

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await StudentRequests.ErrorCodeAsync(response));
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCrudTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseCrudTests(ApiFactory factory)
{
    // @ADR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-006 @BR-f05a-phase-buoi-tap-007:
    // tạo → 201 + Location, Nháp, ngày kết thúc + các tuần, chưa có buổi, có version; GET trả đúng bản đó
    [Fact]
    public async Task ADR001_Created_phase_round_trips_as_a_draft_with_dates()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);

        var response = await admin.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(student.Id),
            new CreatePhaseCommand("  PPL + Upper ", new DateOnly(2026, 11, 10), 4, 4, "Recomp · giảm mỡ, tăng cơ",
                "Nghỉ Thứ 4 và Chủ nhật."));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        Assert.Equal(PhaseRequests.PhaseUrl(created.Id), response.Headers.Location!.AbsolutePath, ignoreCase: true);
        Assert.Equal(student.Id, created.StudentId);
        Assert.Equal(("PPL + Upper", "Draft"), (created.Name, created.Status));
        Assert.Equal((new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 7), 4, 4),
            (created.StartDate, created.EndDate, created.Weeks, created.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật."), (created.Goal, created.ScheduleNote));
        Assert.Equal(
            new[]
            {
                new WeekRangeDto(1, new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 16)),
                new WeekRangeDto(2, new DateOnly(2026, 11, 17), new DateOnly(2026, 11, 23)),
                new WeekRangeDto(3, new DateOnly(2026, 11, 24), new DateOnly(2026, 11, 30)),
                new WeekRangeDto(4, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 7)),
            },
            created.WeekRanges);
        Assert.Empty(created.Sessions);
        Assert.NotEmpty(created.Version);
        Assert.Equivalent(created, await PhaseRequests.GetAsync(admin, created.Id), strict: true);
    }

    // @BR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-002: một chương trình mỗi học viên; nhiều nháp cùng chương trình
    [Fact]
    public async Task BR001_Phases_of_one_student_share_one_program()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var other = await StudentRequests.CreateAsync(admin);

        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("PPL + Upper"));
        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Thử Full body"));
        await PhaseRequests.CreateAsync(admin, other.Id);

        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] = {student.Id}"));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(DISTINCT [ProgramId]) AS [Value] FROM [Phases] WHERE [StudentId] = {student.Id}"));
        Assert.Equal(2, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] IN ({student.Id}, {other.Id})"));
        var list = await PhaseRequests.ListAsync(admin, student.Id);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal("Draft", p.Status));
    }

    // @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-004 @BR-f05a-phase-buoi-tap-005 @BR-f05a-phase-buoi-tap-010
    // @BR-f05a-phase-buoi-tap-011: thông tin sai → 400 đúng mã, không tạo phase
    [Fact]
    public async Task BR003_BR004_BR005_BR010_BR011_Invalid_phase_info_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var cases = new (CreatePhaseCommand Command, string Code)[]
        {
            (PhaseRequests.Command(null), "phase.name_required"),
            (PhaseRequests.Command("   "), "phase.name_required"),
            (PhaseRequests.Command(new string('a', 101)), "phase.name_too_long"),
            (PhaseRequests.Command() with { StartDate = null }, "phase.start_required"),
            (PhaseRequests.Command(weeks: 0), "phase.weeks_out_of_range"),
            (PhaseRequests.Command(weeks: 53), "phase.weeks_out_of_range"),
            (PhaseRequests.Command(weeks: null), "phase.weeks_out_of_range"),
            (PhaseRequests.Command() with { Goal = new string('g', 201) }, "phase.goal_too_long"),
            (PhaseRequests.Command() with { ScheduleNote = new string('n', 2001) }, "phase.note_too_long"),
        };

        foreach (var (command, code) in cases)
            await PhaseRequests.AssertProblemAsync(
                await admin.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(student.Id), command), HttpStatusCode.BadRequest, code);

        Assert.Empty(await PhaseRequests.ListAsync(admin, student.Id));
    }

    // @BR-f05a-phase-buoi-tap-004 @BR-f05a-phase-buoi-tap-005: ngày quá khứ, 1 và 52 tuần lưu được
    [Fact]
    public async Task BR004_BR005_Past_start_and_week_bounds_are_accepted()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);

        var past = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command("Phase cũ", new DateOnly(2020, 1, 6), weeks: 1));
        var longest = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Dài nhất", weeks: 52));

        Assert.Equal((new DateOnly(2020, 1, 6), new DateOnly(2020, 1, 12)), (past.StartDate, past.EndDate));
        Assert.Equal(52, longest.WeekRanges.Count);
    }

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: học viên đã kết thúc → 409; đang tạm dừng vẫn tạo được
    [Fact]
    public async Task BR031_Ended_student_gets_no_new_phase_paused_student_does()
    {
        var admin = await factory.AdminClientAsync();
        var ended = await StudentRequests.CreateAsync(admin);
        var paused = await StudentRequests.CreateAsync(admin);
        await PhaseRequests.ChangeCoachingStatusAsync(admin, ended.Id, "Ended");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, paused.Id, "Paused");

        var rejected = await admin.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(ended.Id), PhaseRequests.Command());

        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Empty(await PhaseRequests.ListAsync(admin, ended.Id));
        Assert.Equal("Draft", (await PhaseRequests.CreateAsync(admin, paused.Id)).Status);
    }

    // @ADR-f05a-phase-buoi-tap-001: danh sách theo ngày bắt đầu, cùng ngày thì theo tên
    [Fact]
    public async Task ADR001_Phases_are_listed_by_start_date_then_name()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("B tuần sau", new DateOnly(2026, 11, 20)));
        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("A tuần sau", new DateOnly(2026, 11, 20)));
        var first = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("C đầu tiên", new DateOnly(2026, 11, 10)));

        var list = await PhaseRequests.ListAsync(admin, student.Id);

        Assert.Equal(new[] { "C đầu tiên", "A tuần sau", "B tuần sau" }, list.Select(p => p.Name));
        Assert.Equal(new PhaseListItemDto(first.Id, "C đầu tiên", new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 7), 4, "Draft"),
            list[0]);
    }

    // NFR-f05a-phase-buoi-tap-002: coach khác → 404 như không tồn tại; học viên → 403; học viên không có → 404
    [Fact]
    public async Task NFR002_Phases_are_hidden_from_other_coaches_and_students()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var studentClient = await ExerciseRequests.StudentClientAsync(factory);

        await PhaseRequests.AssertProblemAsync(await otherCoach.GetAsync(PhaseRequests.PhaseUrl(phase.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await otherCoach.GetAsync(PhaseRequests.StudentPhasesUrl(student.Id)),
            HttpStatusCode.NotFound, "student.not_found");
        await PhaseRequests.AssertProblemAsync(
            await otherCoach.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(student.Id), PhaseRequests.Command()),
            HttpStatusCode.NotFound, "student.not_found");
        await PhaseRequests.AssertProblemAsync(
            await admin.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(Guid.NewGuid()), PhaseRequests.Command()),
            HttpStatusCode.NotFound, "student.not_found");

        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync(PhaseRequests.PhaseUrl(phase.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync(PhaseRequests.StudentPhasesUrl(student.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await studentClient.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(student.Id), PhaseRequests.Command())).StatusCode);
        Assert.Single(await PhaseRequests.ListAsync(admin, student.Id));
    }
}
```

- [x] **Step 10: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseCrudTests"`
Expected: FAIL — build error `CS0234: The type or namespace name 'Plans' does not exist in the namespace 'Coaching.Application'`.

- [x] **Step 11: Application — lỗi, DTO, tạo/xem/danh sách**

`backend/src/Coaching.Application/Plans/PhaseErrors.cs`:
```csharp
using Coaching.Application.Common;

namespace Coaching.Application.Plans;

/// <summary>
/// Lỗi của soạn phase (mã + câu chữ theo bảng API Contracts của tech-design F05a). Học viên không có / của coach khác dùng
/// <see cref="Students.StudentErrors.NotFound"/> (student.not_found).
/// </summary>
public static class PhaseErrors
{
    public static readonly Error NotFound =
        new("phase.not_found", "Không tìm thấy phase.", ErrorKind.NotFound);

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007
    public static readonly Error StudentEnded =
        new("phase.student_ended", "Học viên đã kết thúc coaching.", ErrorKind.Conflict);
}
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs`:
```csharp
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>Một dòng của màn Giáo án.</summary>
public sealed record PhaseListItemDto(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, int Weeks, string Status)
{
    public static PhaseListItemDto From(Phase p) => new(p.Id, p.Name, p.StartDate, p.EndDate, p.Weeks, p.Status.ToString());
}

/// <summary>@BR-f05a-phase-buoi-tap-006: tuần n của phase.</summary>
public sealed record WeekRangeDto(int Number, DateOnly Start, DateOnly End);

/// <summary>
/// Bài trong buổi: bản chụp + liều. Reps/Rir/Rpe là mã gạch nối ("8-10"); web hiển thị "–". Task 1–3 chưa có dòng bài
/// (danh sách rỗng); Task 4 map từ SessionExercise.
/// </summary>
public sealed record SessionExerciseDto(
    Guid Id,
    int Position,
    Guid ExerciseId,
    string Name,
    string MuscleGroup,
    string Equipment,
    string? VideoUrl,
    int Sets,
    string Reps,
    string Rir,
    string Rpe,
    int RestSeconds,
    string? Note);

/// <summary>Buổi tập. <see cref="Type"/>: mã kiểu buổi ("FULL BODY"…); <see cref="Weekday"/>: 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp.</summary>
public sealed record PhaseSessionDto(
    Guid Id,
    int Position,
    string Name,
    string? Type,
    string? MuscleGroups,
    int? DurationMinutes,
    string? Note,
    int? Weekday,
    IReadOnlyList<SessionExerciseDto> Exercises)
{
    public static PhaseSessionDto From(PhaseSession s) => new(
        s.Id, s.Position, s.Name, s.Type is { } type ? SessionTypes.ToCode(type) : null, s.MuscleGroups, s.DurationMinutes,
        s.Note, s.Weekday, Array.Empty<SessionExerciseDto>());
}

/// <summary>Chi tiết phase. <see cref="Version"/>: base64 của rowversion (BR-f05a-phase-buoi-tap-029).</summary>
public sealed record PhaseDetailDto(
    Guid Id,
    Guid StudentId,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    int Weeks,
    int SessionsPerWeek,
    string? Goal,
    string? ScheduleNote,
    string Status,
    IReadOnlyList<WeekRangeDto> WeekRanges,
    IReadOnlyList<PhaseSessionDto> Sessions,
    string Version)
{
    public static PhaseDetailDto From(Phase p) => new(
        p.Id, p.StudentId, p.Name, p.StartDate, p.EndDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote, p.Status.ToString(),
        PhaseCalendar.Weeks(p.StartDate, p.Weeks).Select(w => new WeekRangeDto(w.Number, w.Start, w.End)).ToList(), // @BR-f05a-phase-buoi-tap-006
        p.Sessions.Select(PhaseSessionDto.From).ToList(),
        StudentVersion.Format(p.Version)); // cùng định dạng version base64 với hồ sơ (ADR-f02-ho-so-hoc-vien-004)
}
```

`backend/src/Coaching.Application/Plans/Commands/CreatePhase.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>Tạo phase nháp. null = coach chưa nhập (Domain báo lỗi theo mã).</summary>
public sealed record CreatePhaseCommand(
    string? Name,
    DateOnly? StartDate,
    int? Weeks,
    int? SessionsPerWeek,
    string? Goal,
    string? ScheduleNote)
{
    internal PhaseInfo ToInfo() => new(Name, StartDate, Weeks, SessionsPerWeek, Goal, ScheduleNote);
}

public sealed class CreatePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IProgramRepository programs,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid studentId, CreatePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f05a-phase-buoi-tap-002: học viên của coach khác coi như không tồn tại
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: đang coaching / tạm dừng được, đã kết thúc thì không
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @BR-f05a-phase-buoi-tap-001 @ADR-f05a-phase-buoi-tap-001: chương trình tạo ngầm ở phase đầu tiên, phase sau dùng lại
        var program = await programs.FindByStudentAsync(student.Id, coach.Id, ct);
        if (program is null)
        {
            program = Program.Create(coach.Id, student.Id);
            programs.Add(program);
        }

        // @BR-f05a-phase-buoi-tap-002…007 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011 → 400 phase.*
        var phase = Phase.CreateDraft(program.Id, coach.Id, student.Id, command.ToInfo());
        phases.Add(phase);
        await unitOfWork.SaveChangesAsync(ct);

        return PhaseDetailDto.From(phase);
    }
}
```

`backend/src/Coaching.Application/Plans/Queries/GetPhase.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

public sealed class GetPhaseHandler(CurrentCoach currentCoach, IPhaseRepository phases)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f05a-phase-buoi-tap-002: phase của coach khác coi như không tồn tại
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;

        return PhaseDetailDto.From(phase);
    }
}
```

`backend/src/Coaching.Application/Plans/Queries/ListPhases.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Queries;

public sealed class ListPhasesHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases)
{
    public async Task<Result<IReadOnlyList<PhaseListItemDto>>> HandleAsync(Guid studentId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is null)
            return StudentErrors.NotFound; // NFR-f05a-phase-buoi-tap-002

        // @BR-f05a-phase-buoi-tap-001: mọi phase trong chương trình của học viên, theo ngày bắt đầu rồi tên
        var items = (await phases.ListByStudentAsync(studentId, coach.Id, ct)).Select(PhaseListItemDto.From).ToList();
        return Result<IReadOnlyList<PhaseListItemDto>>.Success(items);
    }
}
```

Sửa `backend/src/Coaching.Application/DependencyInjection.cs` — thêm using:
```csharp
using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Queries;
```
và trước dòng `// @ADR-f03-thu-vien-bai-tap-004: F05 đăng ký lại IExerciseUsage …` thêm:
```csharp
        services.AddScoped<CreatePhaseHandler>(); // @ADR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-001
        services.AddScoped<GetPhaseHandler>();
        services.AddScoped<ListPhasesHandler>();
```

- [x] **Step 12: Infrastructure — cấu hình EF, repository, DbSet, DI**

`backend/src/Coaching.Infrastructure/Persistence/Configurations/ProgramConfiguration.cs`:
```csharp
using Coaching.Domain.Coaches;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f05a-phase-buoi-tap-001: bảng Programs (Liquibase v0.7.0-0001).</summary>
internal sealed class ProgramConfiguration : IEntityTypeConfiguration<Program>
{
    public void Configure(EntityTypeBuilder<Program> builder)
    {
        builder.ToTable("Programs");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        // @BR-f05a-phase-buoi-tap-001: một chương trình mỗi học viên
        builder.HasIndex(p => p.StudentId).IsUnique();
        builder.HasIndex(p => p.CoachId);
        builder.HasOne<Coach>().WithMany().HasForeignKey(p => p.CoachId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Student>().WithMany().HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(p => p.DomainEvents);
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs`:
```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f05a-phase-buoi-tap-001: bảng Phases; buổi tập là entity con (bảng PhaseSessions, FK bóng PhaseId, xoá theo phase).</summary>
internal sealed class PhaseConfiguration : IEntityTypeConfiguration<Phase>
{
    public void Configure(EntityTypeBuilder<Phase> builder)
    {
        builder.ToTable("Phases");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.Name).HasMaxLength(Phase.NameMaxLength).IsRequired();
        builder.Property(p => p.Goal).HasMaxLength(Phase.GoalMaxLength);
        builder.Property(p => p.ScheduleNote).HasMaxLength(Phase.NoteMaxLength);
        // @ADR-f05a-phase-buoi-tap-007: trạng thái lưu mã enum dạng chuỗi
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Ignore(p => p.EndDate);

        builder.HasIndex(p => new { p.ProgramId, p.StartDate });
        builder.HasIndex(p => new { p.StudentId, p.StartDate });
        builder.HasOne<Program>().WithMany().HasForeignKey(p => p.ProgramId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(p => p.Version).IsRowVersion();

        builder.HasMany(p => p.Sessions).WithOne().HasForeignKey("PhaseId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Sessions).UsePropertyAccessMode(PropertyAccessMode.Field); // field _sessions
        builder.Ignore(p => p.DomainEvents);
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseSessionConfiguration.cs`:
```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>Bảng PhaseSessions — entity con của Phase (quan hệ khai báo ở PhaseConfiguration, FK bóng PhaseId).</summary>
internal sealed class PhaseSessionConfiguration : IEntityTypeConfiguration<PhaseSession>
{
    public void Configure(EntityTypeBuilder<PhaseSession> builder)
    {
        builder.ToTable("PhaseSessions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Name).HasMaxLength(PhaseSession.NameMaxLength).IsRequired();
        builder.Property(s => s.Type).HasConversion<string>().HasMaxLength(20); // tên enum: "FullBody", "ChestBack"…
        builder.Property(s => s.MuscleGroups).HasMaxLength(PhaseSession.MuscleGroupsMaxLength);
        builder.Property(s => s.Note).HasMaxLength(PhaseSession.NoteMaxLength);
        builder.Property(s => s.Weekday).HasConversion<byte?>(); // cột tinyint

        builder.Property<Guid>("PhaseId"); // FK bóng — quan hệ ở PhaseConfiguration
        builder.HasIndex("PhaseId");
        // @ADR-f05a-phase-buoi-tap-002: mỗi thứ tối đa một buổi (khớp index Liquibase) — EF biết để xếp thứ tự lệnh khi buổi nhường thứ
        builder.HasIndex("PhaseId", nameof(PhaseSession.Weekday))
            .IsUnique()
            .HasFilter("[Weekday] IS NOT NULL")
            .HasDatabaseName("IX_PhaseSessions_PhaseId_Weekday");
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/ProgramRepository.cs`:
```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Persistence.Repositories;

internal sealed class ProgramRepository(AppDbContext db) : IProgramRepository
{
    // @BR-f05a-phase-buoi-tap-001: theo chỉ mục duy nhất StudentId
    public Task<Program?> FindByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        db.Programs.SingleOrDefaultAsync(p => p.StudentId == studentId && p.CoachId == coachId, ct);

    public void Add(Program p) => db.Programs.Add(p);
}
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`:
```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Persistence.Repositories;

internal sealed class PhaseRepository(AppDbContext db) : IPhaseRepository
{
    // NFR-f05a-phase-buoi-tap-002: lọc CoachId; buổi nạp cùng phase trong 1 truy vấn (NFR-f05a-phase-buoi-tap-001)
    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        db.Phases.Include(p => p.Sessions)
            .SingleOrDefaultAsync(p => p.Id == id && p.CoachId == coachId, ct);

    // @BR-f05a-phase-buoi-tap-001: mọi phase của học viên, theo index (StudentId, StartDate); danh sách không cần buổi
    public async Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.CoachId == coachId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name).ThenBy(p => p.Id)
            .ToListAsync(ct);

    public void Add(Phase p) => db.Phases.Add(p);
}
```

Sửa `backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs` — thêm `using Coaching.Domain.Plans;` và sau `public DbSet<Food> Foods => Set<Food>();`:
```csharp

    public DbSet<Program> Programs => Set<Program>();

    public DbSet<Phase> Phases => Set<Phase>();
```

Sửa `backend/src/Coaching.Infrastructure/DependencyInjection.cs` — thêm `using Coaching.Domain.Plans;` và sau dòng `services.AddScoped<IFoodRepository, FoodRepository>(); …`:
```csharp
        services.AddScoped<IProgramRepository, ProgramRepository>(); // @ADR-f05a-phase-buoi-tap-001
        services.AddScoped<IPhaseRepository, PhaseRepository>(); // @ADR-f05a-phase-buoi-tap-001
```

- [x] **Step 13: Api — `PhasesController`**

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`:
```csharp
using Coaching.Api.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>
/// Giáo án — phase của học viên (AdminOnly — NFR-f05a-phase-buoi-tap-002). /api/admin/phases/{id} và
/// /api/admin/students/{studentId}/phases.
/// </summary>
public sealed class PhasesController : AdminControllerBase
{
    // @BR-f05a-phase-buoi-tap-001
    [HttpGet("~/api/admin/students/{studentId:guid}/phases")]
    [ProducesResponseType<IReadOnlyList<PhaseListItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid studentId, [FromServices] ListPhasesHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(studentId, cancellationToken)).ToActionResult(this);

    // @BR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-031
    [HttpPost("~/api/admin/students/{studentId:guid}/phases")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(Guid studentId, [FromBody] CreatePhaseCommand command,
        [FromServices] CreatePhaseHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(studentId, command, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : result.Error!.ToProblem(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, [FromServices] GetPhaseHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);
}
```

- [x] **Step 14: Chạy integration — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: PASS — 9 test (`PhaseSchemaTests` 2, `PhaseCrudTests` 7).

- [x] **Step 15: Acceptance — `PlanText`, `PhaseApi`, `PhaseSteps`**

`backend/tests/Coaching.Acceptance/Support/PlanText.cs`:
```csharp
namespace Coaching.Acceptance.Support;

/// <summary>Chữ của living doc giáo án: thứ trong tuần ↔ số Weekday (0 = Thứ Hai … 6 = Chủ nhật).</summary>
public static class PlanText
{
    public const string WeekdayPattern = "thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật";

    private static readonly IReadOnlyDictionary<string, int> Weekdays = new Dictionary<string, int>
    {
        ["thứ Hai"] = 0,
        ["thứ Ba"] = 1,
        ["thứ Tư"] = 2,
        ["thứ Năm"] = 3,
        ["thứ Sáu"] = 4,
        ["thứ Bảy"] = 5,
        ["Chủ nhật"] = 6,
    };

    public static int Weekday(string label) => Weekdays[label];

    public static int WeekdayOf(DateOnly date) => ((int)date.DayOfWeek + 6) % 7;
}
```

`backend/tests/Coaching.Acceptance/Support/PhaseApi.cs`:
```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Gọi API phase bằng phiên coach; nhớ Id phase theo tên, "học viên đó" / "phase đó" của scenario. Đọc KHÔNG ghi đè
/// ctx.LastResponse.
/// </summary>
public sealed class PhaseApi(AcceptanceContext ctx, StudentApi students)
{
    public const string Url = "/api/admin/phases";

    public static readonly DateOnly DefaultStart = new(2026, 11, 16);

    public Dictionary<string, Guid> Ids { get; } = new();

    public string? CurrentStudent { get; set; }

    public string? CurrentPhase { get; set; }

    public string Student => CurrentStudent ?? throw new InvalidOperationException("Scenario chưa nói tới học viên nào.");

    public string Phase => CurrentPhase ?? throw new InvalidOperationException("Scenario chưa nói tới phase nào.");

    public Guid IdOf(string name) =>
        Ids.TryGetValue(name, out var id) ? id : throw new InvalidOperationException($"Scenario chưa tạo phase \"{name}\".");

    public static CreatePhaseCommand Command(string? name) => new(name, DefaultStart, 4, 4, null, null);

    public async Task<HttpResponseMessage> TryCreateAsync(string studentName, CreatePhaseCommand command)
    {
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"/api/admin/students/{students.Ids[studentName]}/phases",
            command, students.AdminToken);
        if (response.StatusCode == HttpStatusCode.Created)
        {
            var created = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
            Ids[created.Name] = created.Id;
        }
        if (!string.IsNullOrWhiteSpace(command.Name))
            CurrentPhase = command.Name.Trim();
        return response;
    }

    public async Task<PhaseDetailDto> CreateOkAsync(string studentName, CreatePhaseCommand command)
    {
        CurrentStudent = studentName;
        var response = await TryCreateAsync(studentName, command);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await GetAsync(command.Name!.Trim());
    }

    public async Task<PhaseDetailDto> GetAsync(string phaseName)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{Url}/{IdOf(phaseName)}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public async Task<IReadOnlyList<PhaseListItemDto>> ListAsync(string studentName)
    {
        using var response = await SendAsync(HttpMethod.Get, $"/api/admin/students/{students.Ids[studentName]}/phases");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<PhaseListItemDto>>())!;
    }

    /// <summary>@BR-f05a-phase-buoi-tap-001: (số chương trình của học viên, số chương trình khác nhau mà các phase trỏ tới).</summary>
    public async Task<(int Programs, int ProgramsOfPhases)> ProgramCountsAsync(string studentName)
    {
        var studentId = students.Ids[studentName];
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var programs = await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] = {studentId}").SingleAsync();
        var ofPhases = await db.Database
            .SqlQuery<int>($"SELECT COUNT(DISTINCT [ProgramId]) AS [Value] FROM [Phases] WHERE [StudentId] = {studentId}")
            .SingleAsync();
        return (programs, ofPhases);
    }

    public Task AssertErrorAsync(HttpStatusCode status, string code) => students.AssertErrorAsync(status, code);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        return await ctx.Client().SendAsync(request);
    }
}
```

`backend/tests/Coaching.Acceptance/Steps/PhaseSteps.cs`:
```csharp
using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class PhaseSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases)
{
    private const string Day = "(" + PlanText.WeekdayPattern + ")";

    private DateOnly Yesterday => StepText.VietnamDate(ctx.Clock.GetUtcNow()).AddDays(-1);

    private async Task StudentAsync(string fullName, string status)
    {
        await students.EnsureAsync(fullName);
        phases.CurrentStudent = fullName;
        if ((await students.GetAsync(fullName)).CoachingStatus != status)
            Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(fullName, status, "Chuẩn bị kịch bản")).StatusCode);
    }

    // @BR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-002 (dùng lại ở BR-010, 011, 012, 029, 030, 031)
    [Given(@"^học viên ""([^""]*)"" (?:đã có|đang có|có) phase nháp ""([^""]*)""$")]
    public async Task HasDraft(string fullName, string phaseName)
    {
        await students.EnsureAsync(fullName);
        await phases.CreateOkAsync(fullName, PhaseApi.Command(phaseName));
    }

    [Given(@"^học viên ""([^""]*)"" đang coaching$")]
    public Task IsCoaching(string fullName) => StudentAsync(fullName, "Active");

    // @BR-f05a-phase-buoi-tap-031
    [Given(@"^học viên ""([^""]*)"" đang tạm dừng coaching$")]
    public Task IsPaused(string fullName) => StudentAsync(fullName, "Paused");

    // @BR-f05a-phase-buoi-tap-031
    [Given(@"^học viên ""([^""]*)"" đã kết thúc coaching$")]
    public Task HasEnded(string fullName) => StudentAsync(fullName, "Ended");

    // @BR-f05a-phase-buoi-tap-006
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" bắt đầu " + Day + @" (\d\d/\d\d/\d{4}), dài (\d+) tuần$")]
    public async Task HasDraftStartingOn(string fullName, string phaseName, string weekday, string date, int weeks)
    {
        var start = StepText.ParseDate(date);
        Assert.Equal(PlanText.Weekday(weekday), PlanText.WeekdayOf(start)); // living doc ghi đúng thứ của ngày
        await students.EnsureAsync(fullName);
        await phases.CreateOkAsync(fullName, PhaseApi.Command(phaseName) with { StartDate = start, Weeks = weeks });
    }

    // @BR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-031
    [When(@"^coach tạo (?:thêm )?phase ""([^""]*)"" cho học viên đó$")]
    public Task Create(string phaseName) => phases.TryCreateAsync(phases.Student, PhaseApi.Command(phaseName));

    // @BR-f05a-phase-buoi-tap-003
    [When(@"^coach tạo phase với tên trống cho học viên đó$")]
    public Task CreateBlankName() => phases.TryCreateAsync(phases.Student, PhaseApi.Command("   "));

    // @BR-f05a-phase-buoi-tap-003
    [When(@"^coach tạo phase có tên dài (\d+) ký tự cho học viên đó$")]
    public Task CreateLongName(int length) => phases.TryCreateAsync(phases.Student, PhaseApi.Command(new string('a', length)));

    // @BR-f05a-phase-buoi-tap-004
    [When(@"^coach tạo phase ""([^""]*)"" cho học viên đó bắt đầu từ hôm qua$")]
    public Task CreateStartingYesterday(string phaseName) =>
        phases.TryCreateAsync(phases.Student, PhaseApi.Command(phaseName) with { StartDate = Yesterday });

    // @BR-f05a-phase-buoi-tap-004
    [When(@"^coach tạo phase ""([^""]*)"" cho học viên đó mà không có ngày bắt đầu$")]
    public Task CreateWithoutStart(string phaseName) =>
        phases.TryCreateAsync(phases.Student, PhaseApi.Command(phaseName) with { StartDate = null });

    // @BR-f05a-phase-buoi-tap-005
    [When(@"^coach tạo phase ""([^""]*)"" dài (\d+) tuần cho học viên đó$")]
    public Task CreateWithWeeks(string phaseName, int weeks) =>
        phases.TryCreateAsync(phases.Student, PhaseApi.Command(phaseName) with { Weeks = weeks });

    // @BR-f05a-phase-buoi-tap-007
    [When(@"^coach tạo phase ""([^""]*)"" bắt đầu (\d\d/\d\d/\d{4}), dài (\d+) tuần cho học viên đó$")]
    public Task CreateStartingWithWeeks(string phaseName, string date, int weeks) =>
        phases.TryCreateAsync(phases.Student,
            PhaseApi.Command(phaseName) with { StartDate = StepText.ParseDate(date), Weeks = weeks });

    // @BR-f05a-phase-buoi-tap-006
    private PhaseDetailDto? _viewed;

    [When(@"^coach xem các tuần của phase ""([^""]*)""$")]
    public async Task ViewWeeks(string phaseName) => _viewed = await phases.GetAsync(phaseName);

    [Then(@"^tuần 1 là (\d\d/\d\d)–(\d\d/\d\d) và tuần 2 là (\d\d/\d\d)–(\d\d/\d\d)$")]
    public void FirstTwoWeeks(string start1, string end1, string start2, string end2)
    {
        string Text(DateOnly d) => d.ToString("dd/MM", CultureInfo.InvariantCulture);
        var weeks = _viewed!.WeekRanges;
        Assert.Equal((1, start1, end1), (weeks[0].Number, Text(weeks[0].Start), Text(weeks[0].End)));
        Assert.Equal((2, start2, end2), (weeks[1].Number, Text(weeks[1].Start), Text(weeks[1].End)));
    }

    // @BR-f05a-phase-buoi-tap-001
    [Then(@"^học viên ""([^""]*)"" có một chương trình gồm hai phase ""([^""]*)"" và ""([^""]*)""$")]
    public async Task OneProgramWithTwoPhases(string fullName, string first, string second)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        Assert.Equal((1, 1), await phases.ProgramCountsAsync(fullName));
        Assert.Equal(new[] { first, second }.Order(), (await phases.ListAsync(fullName)).Select(p => p.Name).Order());
    }

    // @BR-f05a-phase-buoi-tap-002
    [Then(@"^phase ""([^""]*)"" ở trạng thái Nháp$")]
    public async Task IsDraft(string phaseName) => Assert.Equal("Draft", (await phases.GetAsync(phaseName)).Status);

    // @BR-f05a-phase-buoi-tap-002 (dùng lại ở BR-009)
    [Then(@"^học viên ""([^""]*)"" có hai phase nháp$")]
    public async Task HasTwoDrafts(string fullName)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        var list = await phases.ListAsync(fullName);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal("Draft", p.Status));
        Assert.Equal((1, 1), await phases.ProgramCountsAsync(fullName));
    }

    // @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-031
    [Then(@"^học viên ""([^""]*)"" có phase (?:nháp )?""([^""]*)""$")]
    public async Task HasPhase(string fullName, string phaseName)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        var item = Assert.Single(await phases.ListAsync(fullName), p => p.Name == phaseName);
        Assert.Equal("Draft", item.Status);
    }

    // @BR-f05a-phase-buoi-tap-003
    [Then("phase không được lưu vì thiếu tên phase")]
    public Task NameMissing() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.name_required");

    // @BR-f05a-phase-buoi-tap-003
    [Then("phase không được lưu vì tên phase quá 100 ký tự")]
    public Task NameTooLong() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.name_too_long");

    // @BR-f05a-phase-buoi-tap-004
    [Then(@"^phase ""([^""]*)"" được lưu với ngày bắt đầu là hôm qua$")]
    public async Task StartsYesterday(string phaseName) =>
        Assert.Equal(Yesterday, (await phases.GetAsync(phaseName)).StartDate);

    // @BR-f05a-phase-buoi-tap-004
    [Then("phase không được lưu vì thiếu ngày bắt đầu")]
    public Task StartMissing() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.start_required");

    // @BR-f05a-phase-buoi-tap-005
    [Then(@"^phase ""([^""]*)"" có (\d+) tuần$")]
    public async Task HasWeeks(string phaseName, int weeks)
    {
        var phase = await phases.GetAsync(phaseName);
        Assert.Equal(weeks, phase.Weeks);
        Assert.Equal(weeks, phase.WeekRanges.Count);
    }

    // @BR-f05a-phase-buoi-tap-005
    [Then("phase không được lưu vì số tuần phải từ 1 đến 52")]
    public Task WeeksOutOfRange() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.weeks_out_of_range");

    // @BR-f05a-phase-buoi-tap-007
    [Then(@"^phase ""([^""]*)"" kết thúc ngày (\d\d/\d\d/\d{4})$")]
    public async Task EndsOn(string phaseName, string date) =>
        Assert.Equal(StepText.ParseDate(date), (await phases.GetAsync(phaseName)).EndDate);

    // @BR-f05a-phase-buoi-tap-031
    [Then("phase không được tạo vì học viên đã kết thúc coaching")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");
}
```
> Lưu ý: KHÔNG đặt tên method là `Coaching` (che namespace `Coaching.*` trong thân class).

- [x] **Step 16: Chạy acceptance — kỳ vọng PASS cho phần Task 1**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05a-phase-buoi-tap-001|Category=BR-f05a-phase-buoi-tap-002|Category=BR-f05a-phase-buoi-tap-003|Category=BR-f05a-phase-buoi-tap-004|Category=BR-f05a-phase-buoi-tap-005|Category=BR-f05a-phase-buoi-tap-006|Category=BR-f05a-phase-buoi-tap-007|Category=BR-f05a-phase-buoi-tap-010|Category=BR-f05a-phase-buoi-tap-011|Category=BR-f05a-phase-buoi-tap-031)&Category!=web&Category!=manual"`
Expected: 17 scenario/example `Passed` (BR-001 ×1, BR-002 ×2, BR-003 ×3, BR-004 ×2, BR-005 ×4, BR-006 ×1, BR-007 ×2, BR-031 ×2 — "Học viên đang tạm dừng…", "Học viên đã kết thúc coaching thì không tạo được phase"). Đúng 5 `Failed` với `No matching step definition found`: BR-010 ×2, BR-011 ×2, BR-031 "Phase nháp cũ của học viên đã kết thúc coaching không sửa được" (bind ở Task 2). Không lỗi khác.

- [x] **Step 17: Verify tổng backend**

Run: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: Build thành công (0 warning). Mọi test `Passed` trừ 38 scenario `@api` của `phase-buoi-tap.feature` fail `No matching step definition found` (interim rule): BR-009 ×1, BR-010 ×2, BR-011 ×2, BR-031 ×1, BR-029 ×1, BR-030 ×1 (Task 2); BR-012 ×3, BR-013 ×1, BR-014 ×2, BR-015 ×1, BR-016 ×2, BR-017 ×2, BR-018 ×1, BR-019 ×1 (Task 3); BR-020 ×2, BR-021 ×1, BR-022 ×1, BR-023 ×1, BR-024 ×2, BR-025 ×1, BR-027 ×1, BR-028 ×1, BR-034 ×3, BR-032 ×2 (Task 4); BR-033 ×2 (Task 5). Không lỗi khác.

- [x] **Step 18: Commit**

```bash
git add database/changelog/db.changelog-master.xml database/changelog/v0.7.0 backend/src/Coaching.Domain/Plans backend/src/Coaching.Application/Plans backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/ProgramConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseSessionConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/ProgramRepository.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs backend/src/Coaching.Infrastructure/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs backend/tests/Coaching.Domain.Tests/Plans backend/tests/Coaching.Api.IntegrationTests/Plans backend/tests/Coaching.Api.IntegrationTests/Foods/FoodSchemaTests.cs backend/tests/Coaching.Acceptance/Support/PlanText.cs backend/tests/Coaching.Acceptance/Support/PhaseApi.cs backend/tests/Coaching.Acceptance/Steps/PhaseSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): phase schema v0.7.0, create/read/list draft phases with phase info (BR-f05a-phase-buoi-tap-001..007, 010, 011, 031)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---


### Task 2: Lưu nháp (PUT, version) + chồng ngày + xoá nháp

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (thêm `OverlapsWith`), `backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` (thêm `GetForUpdateAsync`, `ListPublishedInProgramAsync`, `Remove`)
- Create (Application `backend/src/Coaching.Application/Plans/`): `PhaseOverlap.cs`, `Commands/SavePhase.cs`, `Commands/DeletePhase.cs`
- Modify: `backend/src/Coaching.Application/Plans/PhaseErrors.cs` (thêm `Overlaps`, `VersionRequired`, `VersionConflict`, `NotDraft`), `backend/src/Coaching.Application/Plans/Commands/CreatePhase.cs` (kiểm chồng ngày), `backend/src/Coaching.Application/DependencyInjection.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` (`PUT`, `DELETE`)
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PhaseOverlapTests.cs` (mới)
- Test: Modify `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseRequests.cs`; Create `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSaveTests.cs`, `Plans/PhaseOverlapApiTests.cs`, `Plans/PhaseDeleteTests.cs`
- Acceptance: Modify `backend/tests/Coaching.Acceptance/Support/PhaseApi.cs`; Create `backend/tests/Coaching.Acceptance/Steps/PhaseDraftSteps.cs`
- Living docs bind: Rule `@BR-f05a-phase-buoi-tap-009`, `029`, `030` + các scenario cần `PUT` của Rule `010`, `011`, `031` (Task 1 để lại). `@BR-f05a-phase-buoi-tap-008` chỉ có 2 scenario `@manual` (chờ F06) → kiểm bằng Domain + integration test. KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes (Task 1): `Phase` (`ProgramId`, `StudentId`, `StartDate`, `EndDate`, `Status`, `Version`, `UpdateInfo(PhaseInfo)`), `PhaseStatus`, `SessionDraft`, `IPhaseRepository` (`GetAsync`, `ListByStudentAsync`, `Add`), `PhaseRepository(AppDbContext db)` (`GetAsync` có `.Include(p => p.Sessions)`), `PhaseErrors.NotFound/StudentEnded`, `PhaseDetailDto.From`, `CreatePhaseCommand`/`CreatePhaseHandler`, `PhasesController`; test `PhaseTests.Draft` (internal), `PhaseRequests` (`Start`, `StudentPhasesUrl`, `PhaseUrl`, `Command`, `CreateAsync`, `GetAsync`, `ListAsync`, `ChangeCoachingStatusAsync`, `AssertProblemAsync`), acceptance `PhaseApi` (`Url`, `Ids`, `CurrentPhase`, `Student`, `Phase`, `IdOf`, `Command`, `TryCreateAsync`, `CreateOkAsync`, `GetAsync`, `ListAsync`, `AssertErrorAsync`, private `SendAsync`), step Task 1 `học viên "…" có phase nháp "…"` (`PhaseSteps.HasDraft`), `học viên "…" có hai phase nháp` (`PhaseSteps.HasTwoDrafts`). Có sẵn: `StudentVersion.Parse(string?)` (internal), `ConcurrencyConflictException`, `Result.Success()/Failure(Error)`, `StudentApi.TryChangeStatusAsync`, `StepText.ParseDate`.
- Produces:
  - Domain: `bool Phase.OverlapsWith(DateOnly otherStart, DateOnly otherEnd)`; `IPhaseRepository` thêm `Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default)`, `Task<IReadOnlyList<Phase>> ListPublishedInProgramAsync(Guid programId, Guid exceptPhaseId, CancellationToken ct = default)`, `void Remove(Phase p)`.
  - Application: `PhaseErrors.Overlaps(string name, DateOnly from, DateOnly to)` (409 `phase.overlaps` "Trùng ngày với phase {tên} ({dd/MM}–{dd/MM})."), `PhaseErrors.VersionRequired` (400 `phase.version_required`), `PhaseErrors.VersionConflict` (409 `phase.version_conflict` "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất."), `PhaseErrors.NotDraft` (409 `phase.not_draft`); `internal static class PhaseOverlap { Task<Error?> FindAsync(IPhaseRepository phases, Phase phase, CancellationToken ct) }`; `Commands.SavePhaseCommand(string? Name, DateOnly? StartDate, int? Weeks, int? SessionsPerWeek, string? Goal, string? ScheduleNote, IReadOnlyList<SessionDraft>? Sessions, string? Version)`; `Commands.SavePhaseHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases, IUnitOfWork unitOfWork).HandleAsync(Guid id, SavePhaseCommand command, CancellationToken ct = default) → Result<PhaseDetailDto>` — biến cục bộ `coach`, tham số `ct`; dòng `phase.UpdateInfo(command.ToInfo());` là chỗ **Task 3 chèn ngay sau**:
    ```csharp
            if (command.Sessions is not null)
                phase.ReplaceSessions(command.Sessions);
    ```
    (Task 2 CHƯA đọc `Sessions` — lưu nháp ở Task 2 luôn giữ nguyên buổi); `Commands.DeletePhaseHandler.HandleAsync(Guid id, CancellationToken ct = default) → Result`. `CreatePhaseHandler` nay kiểm chồng ngày.
  - Infrastructure: `PhaseRepository.GetForUpdateAsync` luôn đánh dấu dòng `Phases` là đã sửa → mọi lần lưu (kể cả chỉ đổi buổi/bài ở Task 3/4, hoặc không đổi gì) đều kiểm và tăng rowversion.
  - Api: `PUT /api/admin/phases/{id}` → 200 `PhaseDetailDto` | 400 `phase.*`, `phase.version_required` | 404 `phase.not_found` | 409 `phase.version_conflict`, `phase.overlaps`, `phase.student_ended`; `DELETE /api/admin/phases/{id}` → 204 | 404 | 409 `phase.not_draft`, `phase.student_ended`, `phase.version_conflict`; `POST …/phases` thêm 409 `phase.overlaps`.
  - Test support: `PhaseRequests` thêm `SaveCommand`, `SaveAsync`, `SaveOkAsync`, `SetStatusAsync` (đặt `Status` thẳng trong DB — ADR-007), `TitleAsync`; acceptance `PhaseApi` thêm `ToCommand`, `TrySaveAsync`, `TryDeleteAsync`, `GetStatusAsync`.

**Owns:** `@BR-f05a-phase-buoi-tap-008`, `@BR-f05a-phase-buoi-tap-009`, `@BR-f05a-phase-buoi-tap-029`, `@BR-f05a-phase-buoi-tap-030` | `@ADR-f05a-phase-buoi-tap-003`

Quyết định:
- Chồng ngày (BR-008) là bất biến liên aggregate → kiểm ở handler qua `PhaseOverlap.FindAsync` (dùng chung cho tạo và lưu): chỉ so với phase `Scheduled`/`Running` cùng `ProgramId`, trừ chính nó; nháp với nháp không bao giờ chặn (BR-009). Báo phase chồng có ngày bắt đầu sớm nhất. Vì F05 chỉ tạo Nháp, integration test đặt `Status` thẳng bằng SQL (ADR-007).
- Thứ tự kiểm khi lưu: version thiếu/hỏng (400) → không tìm thấy (404) → học viên đã kết thúc (409) → thông tin phase (400, Domain) → chồng ngày (409) → rowversion khi `SaveChanges` (409). Khi xoá: 404 → học viên đã kết thúc (409) → không phải Nháp (409).
- `DELETE` không nhận version (đúng API Contracts); nếu phase bị lưu ở nơi khác giữa lúc nạp và xoá → 409 `phase.version_conflict`.
- Xoá phase không xoá `Program` (chương trình vẫn là gốc nhóm phase của học viên — BR-001).

Ghi chú bind step (đã soát `Steps/*.cs`: `FoodNutritionSteps` `^coach mở "…" ở hai nơi$`, `^nơi thứ nhất đã lưu "…" với … kcal$`, `FoodSteps` `^coach đổi tên "…" thành "…"$`, `ExerciseVisibilitySteps` `^coach xoá bài "…"$` đều neo `^…$` và cần dấu `"` hoặc chữ "bài" ngay sau động từ → không khớp câu phase; regex mới neo `^…$`; Task 5 bind `Given coach đã xoá phase "…"` — khác keyword và chữ):

| Step trong living doc | Binding |
|---|---|
| `học viên "…" có phase nháp "…" bắt đầu 08/12/2026` (Given) | **mới** `PhaseDraftSteps.HasDraftFrom` (khác regex Task 1 `… bắt đầu thứ Ba 10/11/2026, dài 4 tuần`) |
| `coach tạo phase nháp "…" bắt đầu 08/12/2026 cho học viên đó` | **mới** `CreateDraftFrom` |
| `học viên "…" có hai phase nháp` | có sẵn Task 1 `PhaseSteps.HasTwoDrafts` |
| `coach đặt mục tiêu "…" cho phase đó` / `coach đặt mục tiêu dài 201 ký tự cho phase đó` | **mới** `SetGoal` / `SetLongGoal` |
| `phase "…" có mục tiêu "…"` (Then, cả BR-010 và BR-029) | **mới** `HasGoal` |
| `phase không được lưu vì mục tiêu quá 200 ký tự` | **mới** `GoalTooLong` |
| `coach ghi chú lịch tuần "…" cho phase đó` / `… dài 2001 ký tự cho phase đó` | **mới** `SetScheduleNote` / `SetLongScheduleNote` |
| `phase "…" có ghi chú lịch tuần đó` / `phase không được lưu vì ghi chú lịch tuần quá 2000 ký tự` | **mới** `HasThatScheduleNote` / `ScheduleNoteTooLong` |
| `học viên đó đã kết thúc coaching` (And sau Given) | **mới** `ThatStudentEnded` |
| `coach đổi tên phase "…" thành "…"` / `phase không được lưu vì học viên đã kết thúc coaching` | **mới** `Rename` / `RejectedStudentEnded` |
| `coach mở phase "…" ở hai nơi` / `nơi thứ nhất đã lưu phase với mục tiêu "…"` / `nơi thứ hai lưu phase với mục tiêu "…"` | **mới** `OpenTwice` / `FirstPlaceSaved` / `SecondPlaceSaves` |
| `thay đổi của nơi thứ hai bị từ chối vì phase vừa được lưu ở nơi khác` | **mới** `SecondPlaceRejected` |
| `coach xoá phase "…"` (When) / `chương trình của học viên "…" không còn phase "…"` | **mới** `Delete` / `ProgramNoLongerHas` |
| BR-008 ×2 `@manual` | không bind (không chạy) |

- [x] **Step 1: Viết Domain test cho chồng ngày**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseOverlapTests.cs`:
```csharp
using System.Globalization;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseOverlapTests
{
    // Phase mẫu của PhaseTests: bắt đầu 10/11/2026, 4 tuần → 10/11–07/12
    private static Phase Draft() => PhaseTests.Draft();

    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);

    // @BR-f05a-phase-buoi-tap-008: hai khoảng ngày chung ít nhất một ngày (tính cả ngày đầu và ngày cuối) là chồng
    [Theory]
    [InlineData("2026-12-05", "2026-12-20")] // bắt đầu trước ngày kết thúc 07/12 (living doc: 05/12)
    [InlineData("2026-12-07", "2026-12-07")] // đúng ngày kết thúc
    [InlineData("2026-11-01", "2026-11-10")] // kết thúc đúng ngày bắt đầu
    [InlineData("2026-11-12", "2026-11-20")] // nằm trong
    [InlineData("2026-11-01", "2026-12-31")] // bao trùm
    public void BR008_Ranges_sharing_a_day_overlap(string from, string to) =>
        Assert.True(Draft().OverlapsWith(D(from), D(to)));

    // @BR-f05a-phase-buoi-tap-008: liền kề (không chung ngày nào) thì không chồng — living doc: bắt đầu 08/12 sau phase kết thúc 07/12
    [Theory]
    [InlineData("2026-12-08", "2026-12-31")]
    [InlineData("2026-10-01", "2026-11-09")]
    public void BR008_Adjacent_ranges_do_not_overlap(string from, string to) =>
        Assert.False(Draft().OverlapsWith(D(from), D(to)));
}
```

- [x] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: FAIL — build error `CS1061: 'Phase' does not contain a definition for 'OverlapsWith'`.

- [x] **Step 3: Domain — `Phase.OverlapsWith`**

`backend/src/Coaching.Domain/Plans/Phase.cs` — thêm ngay trước dấu `}` đóng class `Phase` (sau method `UpdateInfo`):
```csharp

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-008: khoảng ngày của phase này (StartDate…EndDate) chung ít nhất một ngày với khoảng kia.
    /// Phase nào cần so (Đã lên lịch / Đang chạy cùng chương trình — BR-f05a-phase-buoi-tap-009) do handler chọn.
    /// </summary>
    public bool OverlapsWith(DateOnly otherStart, DateOnly otherEnd) => StartDate <= otherEnd && otherStart <= EndDate;
```

- [x] **Step 4: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: PASS — 29 test (`PhaseTests` 18, `PhaseCalendarTests` 4, `PhaseOverlapTests` 7).

- [x] **Step 5: Viết integration test lưu nháp, chồng ngày, xoá nháp**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseRequests.cs` — thêm `using System.Text.Json;` vào nhóm using, rồi thêm ngay trước method `CountAsync`:
```csharp
    /// <summary>Lệnh lưu nháp giữ nguyên bản <paramref name="d"/> (buổi null = giữ nguyên), kèm version của bản đó.</summary>
    public static SavePhaseCommand SaveCommand(PhaseDetailDto d) =>
        new(d.Name, d.StartDate, d.Weeks, d.SessionsPerWeek, d.Goal, d.ScheduleNote, null, d.Version);

    public static Task<HttpResponseMessage> SaveAsync(HttpClient client, Guid id, SavePhaseCommand command) =>
        client.PutAsJsonAsync(PhaseUrl(id), command);

    public static async Task<PhaseDetailDto> SaveOkAsync(HttpClient client, PhaseDetailDto current,
        Func<SavePhaseCommand, SavePhaseCommand> change)
    {
        var response = await SaveAsync(client, current.Id, change(SaveCommand(current)));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>@ADR-f05a-phase-buoi-tap-007: F05 chỉ tạo Nháp — đặt trạng thái thẳng trong DB (phát hành có ở F06).</summary>
    public static async Task SetStatusAsync(ApiFactory factory, Guid id, string status)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Phases] SET [Status] = {status} WHERE [Id] = {id}");
    }

    /// <summary>Câu báo lỗi (ProblemDetails.title).</summary>
    public static async Task<string?> TitleAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }

```
`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSaveTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseSaveTests(ApiFactory factory)
{
    // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011: PUT gửi trọn thông tin + version
    // → 200, thay hết thông tin, version mới; GET trả đúng bản vừa lưu
    [Fact]
    public async Task ADR003_Save_replaces_the_phase_info_and_returns_a_new_version()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var created = await PhaseRequests.CreateAsync(admin, student.Id);

        var saved = await PhaseRequests.SaveOkAsync(admin, created, c => c with
        {
            Name = " PPL ",
            StartDate = new DateOnly(2026, 12, 1),
            Weeks = 8,
            SessionsPerWeek = 5,
            Goal = "Recomp · giảm mỡ, tăng cơ",
            ScheduleNote = "Nghỉ Thứ 4 và Chủ nhật. Lệch lịch thì giữ đúng thứ tự Push → Pull → Legs → Upper.",
        });

        Assert.Equal(("PPL", new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 25), 8, 5),
            (saved.Name, saved.StartDate, saved.EndDate, saved.Weeks, saved.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật. Lệch lịch thì giữ đúng thứ tự Push → Pull → Legs → Upper."),
            (saved.Goal, saved.ScheduleNote));
        Assert.Equal(8, saved.WeekRanges.Count);
        Assert.Equal("Draft", saved.Status);
        Assert.Empty(saved.Sessions);
        Assert.NotEqual(created.Version, saved.Version);
        Assert.Equivalent(saved, await PhaseRequests.GetAsync(admin, created.Id), strict: true);
    }

    // @BR-f05a-phase-buoi-tap-029: lưu dựa trên version cũ → 409, bản đã lưu giữ nguyên — kể cả khi bản cũ gửi đúng dữ liệu
    // đang có (dòng Phases luôn được ghi); lưu lại với version mới nhất thì được và version lại đổi
    [Fact]
    public async Task BR029_Save_based_on_a_stale_version_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var opened = await PhaseRequests.CreateAsync(admin, student.Id);
        var first = await PhaseRequests.SaveOkAsync(admin, opened, c => c with { Goal = "Giảm mỡ" });

        var stale = await PhaseRequests.SaveAsync(admin, opened.Id, PhaseRequests.SaveCommand(opened) with { Goal = "Tăng cơ" });
        await PhaseRequests.AssertProblemAsync(stale, HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal("Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất.", await PhaseRequests.TitleAsync(stale));

        var sameDataStaleVersion = await PhaseRequests.SaveAsync(admin, opened.Id,
            PhaseRequests.SaveCommand(first) with { Version = opened.Version });
        await PhaseRequests.AssertProblemAsync(sameDataStaleVersion, HttpStatusCode.Conflict, "phase.version_conflict");

        var current = await PhaseRequests.GetAsync(admin, opened.Id);
        Assert.Equal(("Giảm mỡ", first.Version), (current.Goal, current.Version));

        var again = await PhaseRequests.SaveOkAsync(admin, current, c => c);
        Assert.NotEqual(first.Version, again.Version);
    }

    // @BR-f05a-phase-buoi-tap-029: thiếu / hỏng version → 400 phase.version_required
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("khong-phai-base64!")]
    public async Task BR029_Save_requires_the_version(string? version)
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var created = await PhaseRequests.CreateAsync(admin, student.Id);

        var response = await PhaseRequests.SaveAsync(admin, created.Id,
            PhaseRequests.SaveCommand(created) with { Goal = "Tăng cơ", Version = version });

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.version_required");
        Assert.Null((await PhaseRequests.GetAsync(admin, created.Id)).Goal);
    }

    // @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-004 @BR-f05a-phase-buoi-tap-005 @BR-f05a-phase-buoi-tap-010
    // @BR-f05a-phase-buoi-tap-011: thông tin sai khi lưu nháp → 400 đúng mã, phase giữ nguyên
    [Fact]
    public async Task BR010_BR011_Invalid_info_on_save_is_rejected_and_nothing_changes()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var created = await PhaseRequests.CreateAsync(admin, student.Id);
        var cases = new (Func<SavePhaseCommand, SavePhaseCommand> Change, string Code)[]
        {
            (c => c with { Name = "  " }, "phase.name_required"),
            (c => c with { Name = new string('a', 101) }, "phase.name_too_long"),
            (c => c with { StartDate = null }, "phase.start_required"),
            (c => c with { Weeks = 53 }, "phase.weeks_out_of_range"),
            (c => c with { SessionsPerWeek = 8 }, "phase.sessions_per_week_out_of_range"),
            (c => c with { Goal = new string('g', 201) }, "phase.goal_too_long"),
            (c => c with { ScheduleNote = new string('n', 2001) }, "phase.note_too_long"),
        };

        foreach (var (change, code) in cases)
            await PhaseRequests.AssertProblemAsync(
                await PhaseRequests.SaveAsync(admin, created.Id, change(PhaseRequests.SaveCommand(created))),
                HttpStatusCode.BadRequest, code);

        Assert.Equivalent(created, await PhaseRequests.GetAsync(admin, created.Id), strict: true);
    }

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: phase của học viên đã kết thúc coaching không sửa được;
    // học viên đang tạm dừng thì sửa được
    [Fact]
    public async Task BR031_Phase_of_an_ended_student_cannot_be_saved()
    {
        var admin = await factory.AdminClientAsync();
        var ended = await StudentRequests.CreateAsync(admin);
        var paused = await StudentRequests.CreateAsync(admin);
        var endedPhase = await PhaseRequests.CreateAsync(admin, ended.Id);
        var pausedPhase = await PhaseRequests.CreateAsync(admin, paused.Id);
        await PhaseRequests.ChangeCoachingStatusAsync(admin, ended.Id, "Ended");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, paused.Id, "Paused");

        var rejected = await PhaseRequests.SaveAsync(admin, endedPhase.Id,
            PhaseRequests.SaveCommand(endedPhase) with { Name = "PPL" });

        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equal("Học viên đã kết thúc coaching.", await PhaseRequests.TitleAsync(rejected));
        Assert.Equal("PPL + Upper", (await PhaseRequests.GetAsync(admin, endedPhase.Id)).Name);
        Assert.Equal("PPL", (await PhaseRequests.SaveOkAsync(admin, pausedPhase, c => c with { Name = "PPL" })).Name);
    }

    // NFR-f05a-phase-buoi-tap-002: coach khác → 404 như không tồn tại; học viên → 403; phase không đổi
    [Fact]
    public async Task NFR002_Only_the_owning_coach_can_save()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var created = await PhaseRequests.CreateAsync(admin, student.Id);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var studentClient = await ExerciseRequests.StudentClientAsync(factory);
        var command = PhaseRequests.SaveCommand(created) with { Name = "Của người khác" };

        await PhaseRequests.AssertProblemAsync(await PhaseRequests.SaveAsync(otherCoach, created.Id, command),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await PhaseRequests.SaveAsync(studentClient, created.Id, command)).StatusCode);
        await PhaseRequests.AssertProblemAsync(await PhaseRequests.SaveAsync(admin, Guid.NewGuid(), command),
            HttpStatusCode.NotFound, "phase.not_found");

        Assert.Equal("PPL + Upper", (await PhaseRequests.GetAsync(admin, created.Id)).Name);
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseOverlapApiTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseOverlapApiTests(ApiFactory factory)
{
    // @BR-f05a-phase-buoi-tap-008 @ADR-f05a-phase-buoi-tap-007: có phase Đã lên lịch / Đang chạy 10/11–07/12 → phase mới bắt
    // đầu 05/12 bị từ chối (409 kèm tên + khoảng ngày); bắt đầu 08/12 thì tạo được
    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Running")]
    public async Task BR008_New_phase_may_not_overlap_a_scheduled_or_running_phase(string status)
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var published = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command("Phase 2", new DateOnly(2026, 11, 10), weeks: 4));
        await PhaseRequests.SetStatusAsync(factory, published.Id, status);

        var rejected = await admin.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(student.Id),
            PhaseRequests.Command("Phase 3", new DateOnly(2026, 12, 5)));

        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal("Trùng ngày với phase Phase 2 (10/11–07/12).", await PhaseRequests.TitleAsync(rejected));
        Assert.Single(await PhaseRequests.ListAsync(admin, student.Id));

        var after = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 3", new DateOnly(2026, 12, 8)));
        Assert.Equal("Draft", after.Status);
    }

    // @BR-f05a-phase-buoi-tap-008: lưu nháp dời vào khoảng ngày của phase Đã lên lịch → 409; nháp giữ ngày cũ
    [Fact]
    public async Task BR008_Saving_a_draft_into_a_scheduled_range_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var published = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command("Phase 2", new DateOnly(2026, 11, 10), weeks: 4));
        await PhaseRequests.SetStatusAsync(factory, published.Id, "Scheduled");
        var draft = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 3", new DateOnly(2026, 12, 8)));

        var rejected = await PhaseRequests.SaveAsync(admin, draft.Id,
            PhaseRequests.SaveCommand(draft) with { StartDate = new DateOnly(2026, 12, 1) });

        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal(new DateOnly(2026, 12, 8), (await PhaseRequests.GetAsync(admin, draft.Id)).StartDate);
        // đổi thông tin khác, giữ ngày không chồng → lưu được
        Assert.Equal("Tăng cơ", (await PhaseRequests.SaveOkAsync(admin, draft, c => c with { Goal = "Tăng cơ" })).Goal);
    }

    // @BR-f05a-phase-buoi-tap-009: các phase Nháp chồng ngày nhau thoải mái; phase Đã lên lịch của học viên khác (chương trình
    // khác) không chặn
    [Fact]
    public async Task BR009_Drafts_may_overlap_each_other_and_phases_of_other_programs()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var other = await StudentRequests.CreateAsync(admin);
        var otherScheduled = await PhaseRequests.CreateAsync(admin, other.Id,
            PhaseRequests.Command("Của học viên khác", new DateOnly(2026, 12, 8)));
        await PhaseRequests.SetStatusAsync(factory, otherScheduled.Id, "Scheduled");

        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("PPL + Upper", new DateOnly(2026, 12, 8)));
        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Thử Full body", new DateOnly(2026, 12, 8)));

        var list = await PhaseRequests.ListAsync(admin, student.Id);
        Assert.Equal(new[] { "PPL + Upper", "Thử Full body" }, list.Select(p => p.Name));
        Assert.All(list, p => Assert.Equal("Draft", p.Status));
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseDeleteTests.cs`:
```csharp
using System.Net;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseDeleteTests(ApiFactory factory)
{
    // @BR-f05a-phase-buoi-tap-030: xoá phase Nháp → 204; không còn trong chương trình; GET/xoá lại → 404; chương trình vẫn còn
    [Fact]
    public async Task BR030_Draft_phase_can_be_deleted()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var kept = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("PPL + Upper"));
        var deleted = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Thử PPL"));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(deleted.Id))).StatusCode);

        Assert.Equal(new[] { kept.Id }, (await PhaseRequests.ListAsync(admin, student.Id)).Select(p => p.Id));
        await PhaseRequests.AssertProblemAsync(await admin.GetAsync(PhaseRequests.PhaseUrl(deleted.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await admin.DeleteAsync(PhaseRequests.PhaseUrl(deleted.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] = {student.Id}"));
    }

    // @BR-f05a-phase-buoi-tap-030: chỉ phase Nháp xoá được → 409 phase.not_draft, phase còn nguyên
    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Running")]
    [InlineData("Ended")]
    public async Task BR030_Only_draft_phases_can_be_deleted(string status)
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id);
        await PhaseRequests.SetStatusAsync(factory, phase.Id, status);

        await PhaseRequests.AssertProblemAsync(await admin.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id)),
            HttpStatusCode.Conflict, "phase.not_draft");
        Assert.Equal(status, (await PhaseRequests.GetAsync(admin, phase.Id)).Status);
    }

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: học viên đã kết thúc coaching → không xoá được phase
    [Fact]
    public async Task BR031_Phase_of_an_ended_student_cannot_be_deleted()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id);
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, "Ended");

        await PhaseRequests.AssertProblemAsync(await admin.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id)),
            HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Single(await PhaseRequests.ListAsync(admin, student.Id));
    }

    // NFR-f05a-phase-buoi-tap-002: coach khác → 404; học viên → 403; phase vẫn còn
    [Fact]
    public async Task NFR002_Only_the_owning_coach_can_delete()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var studentClient = await ExerciseRequests.StudentClientAsync(factory);

        await PhaseRequests.AssertProblemAsync(await otherCoach.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id))).StatusCode);

        Assert.Single(await PhaseRequests.ListAsync(admin, student.Id));
    }
}
```

- [x] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: FAIL — build error `CS0246: The type or namespace name 'SavePhaseCommand' could not be found`.

- [x] **Step 7: Domain/Application/Infrastructure/Api — lưu nháp, chồng ngày, xoá nháp**

`backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` (thay toàn bộ):
```csharp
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

    /// <summary>Mọi phase của học viên, theo ngày bắt đầu rồi tên.</summary>
    Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default);

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009: phase Đã lên lịch / Đang chạy của chương trình, trừ
    /// <paramref name="exceptPhaseId"/> (chỉ đọc). Phase Nháp không bao giờ có trong danh sách.
    /// </summary>
    Task<IReadOnlyList<Phase>> ListPublishedInProgramAsync(Guid programId, Guid exceptPhaseId, CancellationToken ct = default);

    void Add(Phase p);

    void Remove(Phase p);
}
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` (thay toàn bộ):
```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Persistence.Repositories;

internal sealed class PhaseRepository(AppDbContext db) : IPhaseRepository
{
    // NFR-f05a-phase-buoi-tap-002: lọc CoachId; buổi nạp cùng phase trong 1 truy vấn (NFR-f05a-phase-buoi-tap-001)
    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        db.Phases.Include(p => p.Sessions)
            .SingleOrDefaultAsync(p => p.Id == id && p.CoachId == coachId, ct);

    public async Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default)
    {
        var phase = await GetAsync(id, coachId, ct);
        if (phase is not null)
        {
            var entry = db.Entry(phase);
            entry.Property(p => p.Version).OriginalValue = expectedVersion; // @BR-f05a-phase-buoi-tap-029
            // @BR-f05a-phase-buoi-tap-029 @ADR-f05a-phase-buoi-tap-003: luôn ghi dòng Phases (kể cả khi chỉ buổi/bài đổi hoặc
            // không đổi gì) → UPDATE … WHERE Version = version lúc mở luôn chạy, rowversion luôn tăng
            entry.Property(p => p.Name).IsModified = true;
        }
        return phase;
    }

    // @BR-f05a-phase-buoi-tap-001: mọi phase của học viên, theo index (StudentId, StartDate); danh sách không cần buổi
    public async Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.CoachId == coachId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name).ThenBy(p => p.Id)
            .ToListAsync(ct);

    // @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009 @ADR-f05a-phase-buoi-tap-007: theo index (ProgramId, StartDate)
    public async Task<IReadOnlyList<Phase>> ListPublishedInProgramAsync(Guid programId, Guid exceptPhaseId,
        CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.ProgramId == programId && p.Id != exceptPhaseId
                && (p.Status == PhaseStatus.Scheduled || p.Status == PhaseStatus.Running))
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .ToListAsync(ct);

    public void Add(Phase p) => db.Phases.Add(p);

    // buổi tập xoá theo (cascade trong model + FK DB)
    public void Remove(Phase p) => db.Phases.Remove(p);
}
```

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` (thay toàn bộ):
```csharp
using System.Globalization;
using Coaching.Application.Common;

namespace Coaching.Application.Plans;

/// <summary>
/// Lỗi của soạn phase (mã + câu chữ theo bảng API Contracts của tech-design F05a). Học viên không có / của coach khác dùng
/// <see cref="Students.StudentErrors.NotFound"/> (student.not_found).
/// </summary>
public static class PhaseErrors
{
    public static readonly Error NotFound =
        new("phase.not_found", "Không tìm thấy phase.", ErrorKind.NotFound);

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007
    public static readonly Error StudentEnded =
        new("phase.student_ended", "Học viên đã kết thúc coaching.", ErrorKind.Conflict);

    // @BR-f05a-phase-buoi-tap-008: "Trùng ngày với phase {tên} ({dd/MM}–{dd/MM})."
    public static Error Overlaps(string name, DateOnly from, DateOnly to) =>
        new("phase.overlaps",
            $"Trùng ngày với phase {name} ({from.ToString("dd/MM", CultureInfo.InvariantCulture)}–{to.ToString("dd/MM", CultureInfo.InvariantCulture)}).",
            ErrorKind.Conflict);

    // @BR-f05a-phase-buoi-tap-029
    public static readonly Error VersionRequired =
        new("phase.version_required", "Thiếu phiên bản phase. Tải lại phase rồi thử lại.");

    // @BR-f05a-phase-buoi-tap-029
    public static readonly Error VersionConflict =
        new("phase.version_conflict", "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất.", ErrorKind.Conflict);

    // @BR-f05a-phase-buoi-tap-030
    public static readonly Error NotDraft =
        new("phase.not_draft", "Chỉ xoá được phase Nháp.", ErrorKind.Conflict);
}
```

`backend/src/Coaching.Application/Plans/PhaseOverlap.cs`:
```csharp
using Coaching.Application.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009 @ADR-f05a-phase-buoi-tap-007: chồng ngày là bất biến liên aggregate
/// (ADR-f05a-phase-buoi-tap-001) — kiểm ở handler khi tạo và khi lưu nháp.
/// </summary>
internal static class PhaseOverlap
{
    /// <summary>Lỗi phase.overlaps nếu <paramref name="phase"/> chung ngày với phase Đã lên lịch / Đang chạy cùng chương trình.</summary>
    public static async Task<Error?> FindAsync(IPhaseRepository phases, Phase phase, CancellationToken ct)
    {
        var published = await phases.ListPublishedInProgramAsync(phase.ProgramId, phase.Id, ct);
        var clash = published.FirstOrDefault(p => phase.OverlapsWith(p.StartDate, p.EndDate)); // đã theo ngày bắt đầu
        return clash is null ? null : PhaseErrors.Overlaps(clash.Name, clash.StartDate, clash.EndDate);
    }
}
```

`backend/src/Coaching.Application/Plans/Commands/CreatePhase.cs` — thay
```csharp
        // @BR-f05a-phase-buoi-tap-002…007 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011 → 400 phase.*
        var phase = Phase.CreateDraft(program.Id, coach.Id, student.Id, command.ToInfo());
        phases.Add(phase);
```
bằng
```csharp
        // @BR-f05a-phase-buoi-tap-002…007 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011 → 400 phase.*
        var phase = Phase.CreateDraft(program.Id, coach.Id, student.Id, command.ToInfo());

        // @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009: không chồng phase Đã lên lịch / Đang chạy; nháp thì được
        if (await PhaseOverlap.FindAsync(phases, phase, ct) is { } overlap)
            return overlap;

        phases.Add(phase);
```

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-003: "Lưu nháp" gửi trọn phase + version lúc mở. null ở thông tin = coach chưa nhập (Domain báo lỗi
/// theo mã); <see cref="Sessions"/> null = giữ nguyên buổi tập.
/// </summary>
public sealed record SavePhaseCommand(
    string? Name,
    DateOnly? StartDate,
    int? Weeks,
    int? SessionsPerWeek,
    string? Goal,
    string? ScheduleNote,
    IReadOnlyList<SessionDraft>? Sessions,
    string? Version)
{
    internal PhaseInfo ToInfo() => new(Name, StartDate, Weeks, SessionsPerWeek, Goal, ScheduleNote);
}

public sealed class SavePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, SavePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05a-phase-buoi-tap-029: bắt buộc version lúc mở
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // NFR-f05a-phase-buoi-tap-002: phase của coach khác coi như không tồn tại
        if (await phases.GetForUpdateAsync(id, coach.Id, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: học viên đã kết thúc coaching → không sửa phase nào
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-003…007 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011:
        // thay toàn bộ thông tin → 400 phase.* (phase giữ nguyên)
        phase.UpdateInfo(command.ToInfo());

        // @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009
        if (await PhaseOverlap.FindAsync(phases, phase, ct) is { } overlap)
            return overlap;

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // @BR-f05a-phase-buoi-tap-029
        }

        return PhaseDetailDto.From(phase);
    }
}
```

`backend/src/Coaching.Application/Plans/Commands/DeletePhase.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

public sealed class DeletePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return Result.Failure(StudentErrors.CoachNotFound);
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return Result.Failure(PhaseErrors.NotFound); // NFR-f05a-phase-buoi-tap-002

        // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return Result.Failure(StudentErrors.NotFound);
        if (student.CoachingStatus == CoachingStatus.Ended)
            return Result.Failure(PhaseErrors.StudentEnded);

        // @BR-f05a-phase-buoi-tap-030: chỉ phase Nháp xoá được; buổi (và bài) xoá theo, chương trình giữ nguyên
        if (phase.Status != PhaseStatus.Draft)
            return Result.Failure(PhaseErrors.NotDraft);

        phases.Remove(phase);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure(PhaseErrors.VersionConflict); // phase vừa được lưu ở nơi khác giữa lúc nạp và xoá
        }
        return Result.Success();
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — ngay sau dòng `services.AddScoped<ListPhasesHandler>();` (Task 1) thêm:
```csharp
        services.AddScoped<SavePhaseHandler>(); // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-029
        services.AddScoped<DeletePhaseHandler>(); // @BR-f05a-phase-buoi-tap-030
```

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — thêm sau action `Get` (trước dấu `}` đóng class):
```csharp

    // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-029: lưu nháp gửi trọn phase + version
    [HttpPut("{id:guid}")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Save(Guid id, [FromBody] SavePhaseCommand command, [FromServices] SavePhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @BR-f05a-phase-buoi-tap-030
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeletePhaseHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(this);
    }
```

- [x] **Step 8: Chạy integration + Domain — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: PASS — 27 test (`PhaseSchemaTests` 2, `PhaseCrudTests` 7, `PhaseSaveTests` 8, `PhaseOverlapApiTests` 4, `PhaseDeleteTests` 6).

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: PASS — 29 test.

- [x] **Step 9: Acceptance — `PhaseApi` (lưu/xoá) + `PhaseDraftSteps`**

`backend/tests/Coaching.Acceptance/Support/PhaseApi.cs` — thêm ngay trước method `public Task AssertErrorAsync(...)`:
```csharp
    /// <summary>Lệnh lưu nháp từ bản đã mở: giữ nguyên mọi thứ (buổi null = giữ nguyên), version của bản đó.</summary>
    public static SavePhaseCommand ToCommand(PhaseDetailDto opened) =>
        new(opened.Name, opened.StartDate, opened.Weeks, opened.SessionsPerWeek, opened.Goal, opened.ScheduleNote, null,
            opened.Version);

    /// <summary>
    /// PUT phase <paramref name="phaseName"/> dựa trên bản <paramref name="opened"/> (mặc định: bản mới nhất), áp
    /// <paramref name="change"/>. Ghi ctx.LastResponse; đổi tên thành công thì nhớ Id theo tên mới.
    /// </summary>
    public async Task<HttpResponseMessage> TrySaveAsync(string phaseName, Func<SavePhaseCommand, SavePhaseCommand> change,
        PhaseDetailDto? opened = null)
    {
        var id = IdOf(phaseName);
        var command = change(ToCommand(opened ?? await GetAsync(phaseName)));
        var response = await ctx.SendJsonAsync(HttpMethod.Put, $"{Url}/{id}", command, students.AdminToken);
        if (response.StatusCode == HttpStatusCode.OK && command.Name?.Trim() is { Length: > 0 } name)
        {
            Ids[name] = id;
            CurrentPhase = name;
        }
        return response;
    }

    /// <summary>DELETE phase. Ghi ctx.LastResponse.</summary>
    public Task<HttpResponseMessage> TryDeleteAsync(string phaseName) =>
        ctx.SendJsonAsync(HttpMethod.Delete, $"{Url}/{IdOf(phaseName)}", null, students.AdminToken);

    /// <summary>Mã HTTP khi GET phase (không ghi ctx.LastResponse).</summary>
    public async Task<HttpStatusCode> GetStatusAsync(string phaseName)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{Url}/{IdOf(phaseName)}");
        return response.StatusCode;
    }

```

`backend/tests/Coaching.Acceptance/Steps/PhaseDraftSteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>Lưu nháp (PUT), chồng ngày, xoá phase — F05a Task 2; cùng các scenario cần PUT của Rule 010, 011, 031.</summary>
[Binding]
public sealed class PhaseDraftSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases)
{
    private readonly PhaseDetailDto?[] _places = new PhaseDetailDto?[2];
    private string? _scheduleNote;

    // @BR-f05a-phase-buoi-tap-009
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" bắt đầu (\d\d/\d\d/\d{4})$")]
    public async Task HasDraftFrom(string fullName, string phaseName, string date)
    {
        await students.EnsureAsync(fullName);
        await phases.CreateOkAsync(fullName, PhaseApi.Command(phaseName) with { StartDate = StepText.ParseDate(date) });
    }

    // @BR-f05a-phase-buoi-tap-009 (BR-f05a-phase-buoi-tap-008 dùng câu này ở 2 scenario @manual)
    [When(@"^coach tạo phase nháp ""([^""]*)"" bắt đầu (\d\d/\d\d/\d{4}) cho học viên đó$")]
    public Task CreateDraftFrom(string phaseName, string date) =>
        phases.TryCreateAsync(phases.Student, PhaseApi.Command(phaseName) with { StartDate = StepText.ParseDate(date) });

    // @BR-f05a-phase-buoi-tap-010
    [When(@"^coach đặt mục tiêu ""([^""]*)"" cho phase đó$")]
    public Task SetGoal(string goal) => phases.TrySaveAsync(phases.Phase, c => c with { Goal = goal });

    // @BR-f05a-phase-buoi-tap-010
    [When(@"^coach đặt mục tiêu dài (\d+) ký tự cho phase đó$")]
    public Task SetLongGoal(int length) => phases.TrySaveAsync(phases.Phase, c => c with { Goal = new string('g', length) });

    // @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-029 (không kiểm LastResponse: BR-029 gọi sau một lần lưu bị từ chối)
    [Then(@"^phase ""([^""]*)"" có mục tiêu ""([^""]*)""$")]
    public async Task HasGoal(string phaseName, string goal) => Assert.Equal(goal, (await phases.GetAsync(phaseName)).Goal);

    // @BR-f05a-phase-buoi-tap-010
    [Then("phase không được lưu vì mục tiêu quá 200 ký tự")]
    public Task GoalTooLong() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.goal_too_long");

    // @BR-f05a-phase-buoi-tap-011
    [When(@"^coach ghi chú lịch tuần ""([^""]*)"" cho phase đó$")]
    public Task SetScheduleNote(string note)
    {
        _scheduleNote = note;
        return phases.TrySaveAsync(phases.Phase, c => c with { ScheduleNote = note });
    }

    // @BR-f05a-phase-buoi-tap-011
    [When(@"^coach ghi chú lịch tuần dài (\d+) ký tự cho phase đó$")]
    public Task SetLongScheduleNote(int length) =>
        phases.TrySaveAsync(phases.Phase, c => c with { ScheduleNote = new string('n', length) });

    // @BR-f05a-phase-buoi-tap-011
    [Then(@"^phase ""([^""]*)"" có ghi chú lịch tuần đó$")]
    public async Task HasThatScheduleNote(string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Equal(_scheduleNote, (await phases.GetAsync(phaseName)).ScheduleNote);
    }

    // @BR-f05a-phase-buoi-tap-011
    [Then("phase không được lưu vì ghi chú lịch tuần quá 2000 ký tự")]
    public Task ScheduleNoteTooLong() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.note_too_long");

    // @BR-f05a-phase-buoi-tap-031
    [Given("học viên đó đã kết thúc coaching")]
    public async Task ThatStudentEnded() =>
        Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(phases.Student, "Ended", "Hết gói")).StatusCode);

    // @BR-f05a-phase-buoi-tap-031
    [When(@"^coach đổi tên phase ""([^""]*)"" thành ""([^""]*)""$")]
    public Task Rename(string phaseName, string newName) => phases.TrySaveAsync(phaseName, c => c with { Name = newName });

    // @BR-f05a-phase-buoi-tap-031
    [Then("phase không được lưu vì học viên đã kết thúc coaching")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f05a-phase-buoi-tap-029: hai nơi cùng giữ version lúc mở
    [Given(@"^coach mở phase ""([^""]*)"" ở hai nơi$")]
    public async Task OpenTwice(string phaseName)
    {
        phases.CurrentPhase = phaseName;
        _places[0] = await phases.GetAsync(phaseName);
        _places[1] = await phases.GetAsync(phaseName);
    }

    // @BR-f05a-phase-buoi-tap-029
    [Given(@"^nơi thứ nhất đã lưu phase với mục tiêu ""([^""]*)""$")]
    public async Task FirstPlaceSaved(string goal) =>
        Assert.Equal(HttpStatusCode.OK, (await phases.TrySaveAsync(phases.Phase, c => c with { Goal = goal }, _places[0])).StatusCode);

    // @BR-f05a-phase-buoi-tap-029: nơi thứ hai vẫn gửi version lúc mở (đã cũ)
    [When(@"^nơi thứ hai lưu phase với mục tiêu ""([^""]*)""$")]
    public Task SecondPlaceSaves(string goal) => phases.TrySaveAsync(phases.Phase, c => c with { Goal = goal }, _places[1]);

    // @BR-f05a-phase-buoi-tap-029
    [Then("thay đổi của nơi thứ hai bị từ chối vì phase vừa được lưu ở nơi khác")]
    public Task SecondPlaceRejected() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_conflict");

    // @BR-f05a-phase-buoi-tap-030
    [When(@"^coach xoá phase ""([^""]*)""$")]
    public Task Delete(string phaseName) => phases.TryDeleteAsync(phaseName);

    // @BR-f05a-phase-buoi-tap-030
    [Then(@"^chương trình của học viên ""([^""]*)"" không còn phase ""([^""]*)""$")]
    public async Task ProgramNoLongerHas(string fullName, string phaseName)
    {
        Assert.Equal(HttpStatusCode.NoContent, ctx.LastResponse!.StatusCode);
        Assert.DoesNotContain(await phases.ListAsync(fullName), p => p.Name == phaseName);
        Assert.Equal(HttpStatusCode.NotFound, await phases.GetStatusAsync(phaseName));
    }
}
```

- [x] **Step 10: Chạy acceptance — kỳ vọng PASS cho phần Task 1 + Task 2**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05a-phase-buoi-tap-001|Category=BR-f05a-phase-buoi-tap-002|Category=BR-f05a-phase-buoi-tap-003|Category=BR-f05a-phase-buoi-tap-004|Category=BR-f05a-phase-buoi-tap-005|Category=BR-f05a-phase-buoi-tap-006|Category=BR-f05a-phase-buoi-tap-007|Category=BR-f05a-phase-buoi-tap-008|Category=BR-f05a-phase-buoi-tap-009|Category=BR-f05a-phase-buoi-tap-010|Category=BR-f05a-phase-buoi-tap-011|Category=BR-f05a-phase-buoi-tap-029|Category=BR-f05a-phase-buoi-tap-030|Category=BR-f05a-phase-buoi-tap-031)&Category!=web&Category!=manual"`
Expected: `Passed: 25, Failed: 0` — Task 1: BR-001 ×1, BR-002 ×2, BR-003 ×3, BR-004 ×2, BR-005 ×4, BR-006 ×1, BR-007 ×2; Task 2 bind thêm: BR-009 ×1, BR-010 ×2, BR-011 ×2, BR-029 ×1, BR-030 ×1, BR-031 ×3 (2 của Task 1 + "Phase nháp cũ của học viên đã kết thúc coaching không sửa được"). BR-008 chỉ có `@manual` → không chạy.

- [x] **Step 11: Verify tổng backend**

Run: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: Build thành công (0 warning). Mọi test `Passed` trừ đúng 30 scenario `@api` của `phase-buoi-tap.feature` fail `No matching step definition found` (interim rule): BR-012 ×3, BR-013 ×1, BR-014 ×2, BR-015 ×1, BR-016 ×2, BR-017 ×2, BR-018 ×1, BR-019 ×1 (Task 3); BR-020 ×2, BR-021 ×1, BR-022 ×1, BR-023 ×1, BR-024 ×2, BR-025 ×1, BR-027 ×1, BR-028 ×1, BR-032 ×2, BR-034 ×3 (Task 4); BR-033 ×2 (Task 5). Không lỗi khác (đặc biệt không có `Ambiguous step definitions`).

- [x] **Step 12: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Plans/IPhaseRepository.cs backend/src/Coaching.Application/Plans/PhaseErrors.cs backend/src/Coaching.Application/Plans/PhaseOverlap.cs backend/src/Coaching.Application/Plans/Commands/CreatePhase.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/src/Coaching.Application/Plans/Commands/DeletePhase.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseOverlapTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSaveTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseOverlapApiTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseDeleteTests.cs backend/tests/Coaching.Acceptance/Support/PhaseApi.cs backend/tests/Coaching.Acceptance/Steps/PhaseDraftSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): save draft phase with version, overlap check, delete draft (BR-f05a-phase-buoi-tap-008, 009, 029, 030)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---


---

### Task 3: Buổi tập và lịch tuần mẫu

**Files:**
- Modify (thay trọn file): `backend/src/Coaching.Domain/Plans/PhaseSession.cs` (Task 1 — bản tối thiểu → đầy đủ: kiểm buổi, `Weekday`, `WeekdayOf`)
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (Task 1 — thêm `ReplaceSessions(IReadOnlyList<SessionDraft>)` một tham số, `SessionOn(DateOnly)`, chú thích `@BR-f05a-phase-buoi-tap-012` ở chỗ kiểm số buổi mỗi tuần)
- Modify: `backend/src/Coaching.Application/Plans/PhaseDtos.cs` (Task 1 — `PhaseSessionDto.From`, `PhaseDetailDto.From` map buổi), `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` (Task 2 — dòng `phase.ReplaceSessions(command.Sessions);`)
- Modify (thay trọn file): `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseSessionConfiguration.cs` (Task 1)
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` (Task 1 — `Include(p => p.Sessions)`), `backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs` (gọi `WeekdaySlots.SaveAsync`)
- Create: `backend/src/Coaching.Infrastructure/Persistence/WeekdaySlots.cs`
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PhaseSessionTests.cs` (mới)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSessionRequests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSessionApiTests.cs` (mới)
- Acceptance: Create `backend/tests/Coaching.Acceptance/Support/PhaseSessionApi.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseSessionSteps.cs`
- Living docs bind: mọi scenario `@api` của Rule `@BR-f05a-phase-buoi-tap-012` … `019` (13 scenario/example) + scenario `@web` "Chuyển buổi sang thứ khác" (BR-015) cũng bind cho Reqnroll. KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes (giả định đúng tên/chữ ký skeleton + file assumptions — Task 1–2):
  - Domain `Coaching.Domain.Plans`: `Phase` có trường `private readonly List<PhaseSession> _sessions` và `IReadOnlyList<PhaseSession> Sessions` đọc từ trường đó; `Phase.CreateDraft(Guid programId, Guid coachId, Guid studentId, PhaseInfo info)`, `Phase.UpdateInfo(PhaseInfo)` (đã kiểm `SessionsPerWeek` 1–7 → `phase.sessions_per_week_out_of_range`, Task 1 chưa gắn BR), `Phase.StartDate`, `Phase.EndDate`; `PhaseCalendar.Weeks(DateOnly, int)`; `PhaseInfo(Name, StartDate, Weeks, SessionsPerWeek, Goal, ScheduleNote)`; `SessionType` (13 giá trị) + `SessionTypes.Parse(string?)` (trống → null; mã đúng → enum; mã lạ ném `session.type_invalid` hoặc trả null — Task 3 xử lý được cả hai) và `SessionTypes.ToCode(SessionType)`; `SessionDraft` + `SessionExerciseDraft` (Task 1 tạo ở `backend/src/Coaching.Domain/Plans/SessionDraft.cs` — Task 3 KHÔNG tạo lại): `SessionDraft(Guid? Id, string? Name, string? Type, string? MuscleGroups, int? DurationMinutes, string? Note, int? Weekday, IReadOnlyList<SessionExerciseDraft> Exercises)`, `SessionExerciseDraft(Guid? Id, Guid ExerciseId, int? Sets, string? Reps, string? Rir, string? Rpe, int? RestSeconds, string? Note)`; `PhaseSession : Entity<Guid>` tối thiểu (Task 3 thay trọn file).
  - Application `Coaching.Application.Plans`: `PhaseSessionDto(Id, Position, Name, Type, MuscleGroups, DurationMinutes, Note, Weekday, Exercises)`, `SessionExerciseDto`, `WeekRangeDto(Number, Start, End)`, `PhaseListItemDto`, `PhaseDetailDto(…, WeekRanges, Sessions, Version)` có `static PhaseDetailDto From(Phase p)` (mẫu `FoodDetailDto.From`); `Coaching.Application.Plans.Commands.SavePhaseHandler` gọi `phase.UpdateInfo(command.ToInfo());` rồi `unitOfWork.SaveChangesAsync(ct)`, `SavePhaseCommand.Sessions` (null = giữ nguyên buổi); `PhaseRepository.GetForUpdateAsync` luôn đánh dấu dòng `Phases` là modified nên rowversion đổi cả khi chỉ đổi buổi (Task 2).
  - Infrastructure: `PhaseSessionConfiguration : IEntityTypeConfiguration<PhaseSession>` (bảng `PhaseSessions`, Task 3 thay trọn file), `internal sealed class PhaseRepository(AppDbContext db)` với `GetAsync(id, coachId, ct)` (và `GetForUpdateAsync` gọi `GetAsync` như `FoodRepository`); Liquibase v0.7.0: `PhaseSessions(Id, PhaseId FK cascade, Position, Name nvarchar(100), Type nvarchar(20) NULL, MuscleGroups nvarchar(200) NULL, DurationMinutes int NULL, Note nvarchar(2000) NULL, Weekday tinyint NULL CHECK 0–6)` + unique lọc `(PhaseId, Weekday) WHERE Weekday IS NOT NULL` (có cả trong Liquibase lẫn mô hình EF của Task 1), `SessionExercises.SessionId` FK cascade; `AppDbContext.Phases`.
  - Api: `POST /api/admin/students/{studentId}/phases` (201 `PhaseDetailDto`), `GET /api/admin/students/{studentId}/phases`, `GET/PUT /api/admin/phases/{id}` (PUT nhận `{ name, startDate, weeks, sessionsPerWeek, goal, scheduleNote, sessions, version }`).
  - Acceptance: step Task 1 `học viên "…" có phase nháp "…"` (tạo học viên qua `StudentApi` nên `StudentApi.Ids` có học viên); có sẵn `StudentApi` (`EnsureAsync`, `Ids`, `AdminToken`, `AssertErrorAsync`), `ExerciseApi.CreateOkAsync`, `StepText.Quoted`, `AcceptanceContext.SendJsonAsync/Client/LastResponse`. Integration: `ApiFactory.AdminClientAsync`, `ApiCollection`, `StudentRequests.CreateAsync/ErrorCodeAsync`.
- Produces:
  - Domain: `PhaseSession` (`Position`, `Name`, `Type`, `MuscleGroups`, `DurationMinutes`, `Note`, `Weekday`; hằng `NameMaxLength = 100`, `MuscleGroupsMaxLength = 200`, `NoteMaxLength = 2000`, `Monday = 0`, `Sunday = 6`, `DurationsAllowed = [45, 60, 75]`; `static int WeekdayOf(DateOnly)`); **`public void ReplaceSessions(IReadOnlyList<SessionDraft> sessions)` — MỘT tham số, bỏ qua `Exercises`, Position = thứ tự gửi lên 1..n, khớp buổi cũ theo `SessionDraft.Id`** (Task 4 đổi đúng dòng khai báo này thành `private void ApplySessions(...)`); `Phase.SessionOn(DateOnly)`.
  - Mã lỗi 400 (DomainException): `session.name_required`, `session.name_too_long`, `session.type_invalid`, `session.muscle_groups_too_long`, `session.duration_invalid`, `session.note_too_long`, `session.weekday_invalid`, `session.weekday_taken`, `session.duplicate` (mới — xem Deviation 1).
  - Application: `PhaseSessionDto.From(PhaseSession)` (đối số `Exercises` = `Array.Empty<SessionExerciseDto>()` — Task 4 thay bằng `SessionExerciseMapping.ToDtos(s.Exercises)`); `SavePhaseHandler` có dòng `phase.ReplaceSessions(command.Sessions);` trong nhánh `command.Sessions is not null`.
  - Infrastructure: `PhaseRepository.GetAsync` nạp `.Include(p => p.Sessions)` (Task 4 nối `.ThenInclude(s => s.Exercises)`); `WeekdaySlots.SaveAsync(AppDbContext, CancellationToken)`.
  - Acceptance: `PhaseSessionApi` (`CreateDraftAsync`, `GetAsync`, `AllAsync`, `NamedAsync`, `OnlyAsync`, `WithSessionAsync`, `TrySaveAsync`, `TryScheduleAsync`, `NewSession`, `Draft`, `Weekday`, `WeekdayPattern`); step `học viên "…" có phase nháp "…" với buổi "…"` (Task 4 dùng lại).

**Owns:** `@BR-f05a-phase-buoi-tap-012`, `@BR-f05a-phase-buoi-tap-013`, `@BR-f05a-phase-buoi-tap-014`, `@BR-f05a-phase-buoi-tap-015`, `@BR-f05a-phase-buoi-tap-016`, `@BR-f05a-phase-buoi-tap-017`, `@BR-f05a-phase-buoi-tap-018`, `@BR-f05a-phase-buoi-tap-019` | `@ADR-f05a-phase-buoi-tap-002`

**Deviation (reviewer duyệt):**
1. Thêm mã lỗi `session.duplicate` (400, "Mỗi buổi chỉ xếp vào một thứ.") — chưa có trong bảng API Contracts. "Buổi ≤ 1 thứ" (BR-015) đã do cấu trúc (một cột `Weekday`); cách duy nhất API nhận "một buổi ở hai thứ" là cùng `id` buổi gửi hai lần. Không chặn thì bản 3 tham số của Task 4 (`ordered.Count != pending.Count`) ném `InvalidOperationException` → 500.
2. Thêm `WeekdaySlots` (Infrastructure): SQL Server kiểm chỉ mục duy nhất `(PhaseId, Weekday)` theo từng câu `UPDATE`, nên đổi chỗ hai buổi (Push thứ Hai ↔ Legs thứ Năm) trong một lần "Lưu nháp" làm EF báo vòng phụ thuộc dù kết quả cuối hợp lệ → 500. Lưu hai lượt trong một transaction: lượt 1 ghi mọi thay đổi với thứ của các buổi vừa đổi/xếp để trống, lượt 2 đặt thứ thật.
3. `id` buổi không thuộc phase (của phase khác / bịa) được coi là buổi mới (Id do server sinh) — không "mượn" được buổi của phase khác (NFR-f05a-phase-buoi-tap-002).
4. Scenario BR-019 "… với buổi "Legs" vào thứ Sáu có 3 bài": ở Task 3 step Given gửi 3 dòng bài nhưng `ReplaceSessions` một tham số bỏ qua `Exercises` (assumption #1) — "cùng các bài trong buổi" do FK `SessionExercises.SessionId` cascade (Task 1) bảo đảm, có dòng bài thật từ Task 4 (handler dùng bản 3 tham số, step Given không đổi).
5. Thêm `Phase.SessionOn(DateOnly)` + `PhaseSession.WeekdayOf(DateOnly)` để BR-013 (lịch tuần mẫu lặp y hệt mọi tuần) có code thực thi + Domain test.

Ghi chú bind step (regex neo `^…$`; đã soát mẫu Task 1 `^học viên "…" (?:đã có|đang có|có) phase nháp "…"$`, `^phase "…" có (\d+) tuần$`, `^phase "…" được lưu với ngày bắt đầu là hôm qua$`, mẫu Task 4 `… với buổi "…" có "…" (\d+) sets (\S+)$`, `… với buổi "…" gồm …$`, `^buổi "…" có bài "…"$` — không trùng vì `[^"]*` không vượt dấu ngoặc kép và phần đuôi khác nhau):

| Step trong living doc | Binding |
|---|---|
| `học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"` | có sẵn Task 1 |
| `coach đặt số buổi mỗi tuần của phase đó là <so_buoi>` | **mới** `SetSessionsPerWeek` |
| `phase "PPL + Upper" có 4 buổi mỗi tuần` | **mới** `HasSessionsPerWeek` |
| `phase không được lưu vì số buổi mỗi tuần phải từ 1 đến 7` | **mới** `RejectedSessionsPerWeek` |
| `học viên "…" có phase nháp "PPL + Upper" dài 4 tuần` | **mới** `PhaseOfWeeks` |
| `lịch tuần của phase đó có buổi "Push" thứ Hai và buổi "Pull" thứ Ba` | **mới** `TemplateHasTwo` |
| `coach xem lịch tập 4 tuần của phase "PPL + Upper"` | **mới** `ViewWeeks` |
| `tuần nào cũng có "Push" vào thứ Hai và "Pull" vào thứ Ba` | **mới** `EveryWeekHas` |
| `học viên "…" có phase nháp "…" với buổi "Legs"` / `… với buổi "Push"` | **mới** `PhaseWithSession` |
| `học viên "…" có phase nháp "…" với buổi "Push" và buổi "Pull"` | **mới** `PhaseWithTwoSessions` |
| `học viên "…" có phase nháp "…" với buổi "Push" vào thứ Hai` | **mới** `PhaseWithScheduledSession` |
| `học viên "…" có phase nháp "…" 4 buổi mỗi tuần với các buổi "Push", "Pull", "Legs", "Upper"` | **mới** `PhaseWithSessions` |
| `học viên "…" có phase nháp "…" với buổi "Legs" vào thứ Sáu có 3 bài` | **mới** `PhaseWithScheduledSessionAndExercises` |
| `coach xếp buổi "Legs" vào thứ Sáu` / `coach xếp buổi "Push" sang thứ Năm` | **mới** `Move` |
| `coach lưu lịch tuần có cả "Push" và "Pull" vào thứ Hai` | **mới** `SaveTwoOnOneDay` |
| `coach lưu lịch tuần có buổi "Push" vào cả thứ Hai và thứ Năm` | **mới** `SaveOneOnTwoDays` |
| `coach lưu lịch tuần chỉ xếp "Push", "Pull", "Legs"` | **mới** `ScheduleOnly` |
| `coach thêm buổi "Upper" chưa có bài vào phase đó` / `coach thêm buổi "Legs" vào phase đó` / `coach thêm buổi "Legs" kiểu "LEGS" vào phase đó` / `coach thêm một buổi không có tên vào phase đó` | **mới** `AddEmptySession` / `AddSession` / `AddTypedSession` / `AddUnnamedSession` |
| `coach xoá buổi "Legs"` | **mới** `RemoveSession` |
| `thứ Sáu của phase "…" là buổi "Legs"` / `thứ Năm của phase "…" là buổi "Push"` | **mới** `DayHasSession` |
| `thứ Hai của phase "…" là ngày nghỉ` / `thứ Sáu của phase "…" là ngày nghỉ` | **mới** `DayIsOff` |
| `phase không được lưu vì mỗi thứ chỉ có một buổi` / `… vì mỗi buổi chỉ xếp vào một thứ` / `… vì thiếu tên buổi` | **mới** `RejectedWeekdayTaken` / `RejectedDuplicate` / `RejectedNoName` |
| `phase "PPL + Upper" được lưu` / `buổi "Upper" là buổi chưa xếp ngày` / `phase "…" được lưu với buổi "Upper" chưa có bài` / `phase "…" có buổi "Legs"` / `buổi "Legs" có kiểu "LEGS"` / `phase "…" không còn buổi "Legs"` | **mới** `Saved` / `IsUnscheduled` / `SavedWithEmptySession` / `HasSession` / `HasType` / `HasNoSession` |

- [x] **Step 1: Viết Domain test cho buổi tập và lịch tuần mẫu**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseSessionTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseSessionTests
{
    /// <summary>Thứ Ba 10/11/2026 — tuần của phase không trùng tuần lịch (BR-f05a-phase-buoi-tap-006).</summary>
    private static readonly DateOnly Start = new(2026, 11, 10);

    private static readonly string[] AllTypeCodes =
    [
        "PUSH", "PULL", "LEGS", "UPPER", "LOWER", "FULL BODY", "POS", "ANT", "ARMS", "CHEST + BACK", "SHOULDERS + ARMS",
        "GLUTES", "QUADS",
    ];

    private static Phase NewPhase(int weeks = 4, int sessionsPerWeek = 4) =>
        Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("PPL + Upper", Start, weeks, sessionsPerWeek, null, null));

    private static SessionDraft Draft(string? name, int? weekday = null, Guid? id = null, string? type = null,
        string? muscleGroups = null, int? duration = null, string? note = null) =>
        new(id, name, type, muscleGroups, duration, note, weekday, []);

    private static SessionDraft Keep(PhaseSession s, int? weekday) =>
        Draft(s.Name, weekday, s.Id, s.Type is { } type ? SessionTypes.ToCode(type) : null, s.MuscleGroups, s.DurationMinutes, s.Note);

    private static PhaseSession Named(Phase phase, string name) => phase.Sessions.Single(s => s.Name == name);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f05a-phase-buoi-tap-012: 1–7 buổi mỗi tuần lưu được
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(7)]
    public void BR012_Sessions_per_week_from_1_to_7_is_kept(int sessionsPerWeek)
    {
        var phase = NewPhase(sessionsPerWeek: sessionsPerWeek);

        Assert.Equal(sessionsPerWeek, phase.SessionsPerWeek);
    }

    // @BR-f05a-phase-buoi-tap-012: ngoài 1–7 → không tạo/không lưu, phase giữ số cũ
    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(-1)]
    public void BR012_Sessions_per_week_outside_1_to_7_is_rejected(int sessionsPerWeek)
    {
        Assert.Equal("phase.sessions_per_week_out_of_range", ErrorOf(() => NewPhase(sessionsPerWeek: sessionsPerWeek)));

        var phase = NewPhase(sessionsPerWeek: 4);
        Assert.Equal("phase.sessions_per_week_out_of_range",
            ErrorOf(() => phase.UpdateInfo(new PhaseInfo("PPL + Upper", Start, 4, sessionsPerWeek, null, null))));
        Assert.Equal(4, phase.SessionsPerWeek);
    }

    // @ADR-f05a-phase-buoi-tap-002: thứ tự gửi lên là Position 1..n; chữ bỏ khoảng trắng đầu/cuối, trống → null
    [Fact]
    public void ADR002_Sessions_take_positions_in_the_order_sent_with_trimmed_details()
    {
        var phase = NewPhase();

        phase.ReplaceSessions([
            Draft("  Push ", 0, type: "PUSH", muscleGroups: " Ngực + Vai + Tay sau ", duration: 60, note: " Khởi động vai kỹ. "),
            Draft("Pull", null, muscleGroups: "   ", note: ""),
        ]);

        Assert.Equal(new[] { "Push", "Pull" }, phase.Sessions.OrderBy(s => s.Position).Select(s => s.Name));
        Assert.Equal(new[] { 1, 2 }, phase.Sessions.OrderBy(s => s.Position).Select(s => s.Position));
        var push = Named(phase, "Push");
        Assert.NotEqual(Guid.Empty, push.Id);
        Assert.Equal(SessionType.Push, push.Type);
        Assert.Equal("Ngực + Vai + Tay sau", push.MuscleGroups);
        Assert.Equal(60, push.DurationMinutes);
        Assert.Equal("Khởi động vai kỹ.", push.Note);
        Assert.Equal(0, push.Weekday);
        var pull = Named(phase, "Pull");
        Assert.Null(pull.Type);
        Assert.Null(pull.MuscleGroups);
        Assert.Null(pull.Note);
        Assert.Null(pull.Weekday);
    }

    // @BR-f05a-phase-buoi-tap-013: phase 4 tuần bắt đầu thứ Ba, Push thứ Hai + Pull thứ Ba → tuần nào cũng vậy; ngoài phase → không buổi
    [Fact]
    public void BR013_Weekly_template_repeats_in_every_week()
    {
        var phase = NewPhase(weeks: 4);
        phase.ReplaceSessions([Draft("Push", PhaseSession.Monday), Draft("Pull", 1)]);

        foreach (var (_, weekStart, weekEnd) in PhaseCalendar.Weeks(phase.StartDate, phase.Weeks))
        {
            var days = Enumerable.Range(0, 7).Select(weekStart.AddDays).ToList();
            Assert.Equal(weekEnd, days[^1]);
            Assert.Equal("Push", phase.SessionOn(days.Single(d => PhaseSession.WeekdayOf(d) == 0))?.Name);
            Assert.Equal("Pull", phase.SessionOn(days.Single(d => PhaseSession.WeekdayOf(d) == 1))?.Name);
            Assert.Null(phase.SessionOn(days.Single(d => PhaseSession.WeekdayOf(d) == 2)));
        }

        Assert.Null(phase.SessionOn(new DateOnly(2026, 11, 9)));   // thứ Hai trước ngày bắt đầu
        Assert.Equal("Push", phase.SessionOn(new DateOnly(2026, 12, 7))?.Name); // thứ Hai = ngày kết thúc
        Assert.Null(phase.SessionOn(new DateOnly(2026, 12, 8)));   // thứ Ba sau ngày kết thúc
    }

    // @BR-f05a-phase-buoi-tap-013: Weekday 0 = Thứ Hai … 6 = Chủ nhật
    [Fact]
    public void BR013_Weekday_of_a_date_counts_from_Monday()
    {
        Assert.Equal(0, PhaseSession.WeekdayOf(new DateOnly(2026, 11, 9)));
        Assert.Equal(1, PhaseSession.WeekdayOf(new DateOnly(2026, 11, 10)));
        Assert.Equal(6, PhaseSession.WeekdayOf(new DateOnly(2026, 11, 15)));
    }

    // @BR-f05a-phase-buoi-tap-014: thứ Sáu có một buổi → lưu được
    [Fact]
    public void BR014_One_session_on_a_weekday_is_saved()
    {
        var phase = NewPhase();

        phase.ReplaceSessions([Draft("Legs", 4)]);

        Assert.Equal(4, Named(phase, "Legs").Weekday);
    }

    // @BR-f05a-phase-buoi-tap-014: thứ Hai có cả Push và Pull → không lưu, phase giữ nguyên
    [Fact]
    public void BR014_Two_sessions_on_one_weekday_are_rejected_and_phase_is_unchanged()
    {
        var phase = NewPhase();
        phase.ReplaceSessions([Draft("Legs", 4)]);

        Assert.Equal("session.weekday_taken", ErrorOf(() => phase.ReplaceSessions([Draft("Push", 0), Draft("Pull", 0)])));

        var only = Assert.Single(phase.Sessions);
        Assert.Equal(("Legs", (int?)4), (only.Name, only.Weekday));
    }

    // @BR-f05a-phase-buoi-tap-015: Push thứ Hai → thứ Năm: vẫn là buổi đó (giữ Id), thứ Hai thành ngày nghỉ
    [Fact]
    public void BR015_Moving_a_session_keeps_it_and_frees_the_old_weekday()
    {
        var phase = NewPhase();
        phase.ReplaceSessions([Draft("Push", 0), Draft("Legs", 3)]);
        var push = Named(phase, "Push");
        var legs = Named(phase, "Legs");

        phase.ReplaceSessions([Keep(push, 3), Keep(legs, null)]);

        Assert.Same(push, Named(phase, "Push"));
        Assert.Equal(3, push.Weekday);
        Assert.Null(legs.Weekday);
        Assert.DoesNotContain(phase.Sessions, s => s.Weekday == 0);
    }

    // @BR-f05a-phase-buoi-tap-015: cùng buổi gửi hai lần (thứ Hai và thứ Năm) → không lưu
    [Fact]
    public void BR015_Same_session_on_two_weekdays_is_rejected()
    {
        var phase = NewPhase();
        phase.ReplaceSessions([Draft("Push")]);
        var push = Named(phase, "Push");

        Assert.Equal("session.duplicate", ErrorOf(() => phase.ReplaceSessions([Keep(push, 0), Keep(push, 3)])));

        Assert.Null(push.Weekday);
    }

    // @BR-f05a-phase-buoi-tap-016: 4 buổi mỗi tuần nhưng mới xếp 3, thêm buổi thứ 5 chưa xếp → nháp vẫn lưu được
    [Fact]
    public void BR016_Draft_keeps_unscheduled_sessions_whatever_the_sessions_per_week()
    {
        var phase = NewPhase(sessionsPerWeek: 4);

        phase.ReplaceSessions([Draft("Push", 0), Draft("Pull", 1), Draft("Legs", 3), Draft("Upper"), Draft("Arms")]);

        Assert.Equal(5, phase.Sessions.Count);
        Assert.Null(Named(phase, "Upper").Weekday);
        Assert.Equal(4, phase.SessionsPerWeek);
    }

    // @BR-f05a-phase-buoi-tap-017: buổi không có tên → báo thiếu tên buổi
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BR017_Session_name_is_required(string? name)
    {
        var phase = NewPhase();

        Assert.Equal("session.name_required", ErrorOf(() => phase.ReplaceSessions([Draft(name)])));
        Assert.Empty(phase.Sessions);
    }

    // @BR-f05a-phase-buoi-tap-017: 100 ký tự lưu được, 101 → không lưu
    [Fact]
    public void BR017_Session_name_is_at_most_100_characters()
    {
        var phase = NewPhase();

        Assert.Equal("session.name_too_long", ErrorOf(() => phase.ReplaceSessions([Draft(new string('a', 101))])));
        phase.ReplaceSessions([Draft(new string('a', 100))]);

        Assert.Equal(100, Assert.Single(phase.Sessions).Name.Length);
    }

    // @BR-f05a-phase-buoi-tap-018: không chọn kiểu → lưu được; 13 mã trong danh sách đều lưu được
    [Fact]
    public void BR018_Session_type_is_optional_or_one_of_the_13_codes()
    {
        var phase = NewPhase();

        phase.ReplaceSessions([Draft("Không kiểu", type: null), Draft("Kiểu trống", type: "  "),
            .. AllTypeCodes.Select(code => Draft($"Buổi {code}", type: code))]);

        Assert.Null(Named(phase, "Không kiểu").Type);
        Assert.Null(Named(phase, "Kiểu trống").Type);
        foreach (var code in AllTypeCodes)
            Assert.Equal(code, SessionTypes.ToCode(Named(phase, $"Buổi {code}").Type!.Value));
    }

    // @BR-f05a-phase-buoi-tap-018: kiểu "CARDIO" → không lưu
    [Theory]
    [InlineData("CARDIO")]
    [InlineData("PUSH PULL")]
    public void BR018_Unknown_session_type_is_rejected(string type)
    {
        var phase = NewPhase();

        Assert.Equal("session.type_invalid", ErrorOf(() => phase.ReplaceSessions([Draft("Cardio", type: type)])));
    }

    // @BR-f05a-phase-buoi-tap-019: xoá Legs đang ở thứ Sáu → không còn Legs, thứ Sáu là ngày nghỉ
    [Fact]
    public void BR019_Omitted_session_is_removed_and_its_weekday_freed()
    {
        var phase = NewPhase();
        phase.ReplaceSessions([Draft("Push", 0), Draft("Legs", 4)]);
        var push = Named(phase, "Push");

        phase.ReplaceSessions([Keep(push, 0)]);

        Assert.Equal("Push", Assert.Single(phase.Sessions).Name);
        Assert.DoesNotContain(phase.Sessions, s => s.Weekday == 4);
        Assert.Null(phase.SessionOn(new DateOnly(2026, 11, 13))); // thứ Sáu tuần 1
    }

    // @ADR-f05a-phase-buoi-tap-002: thứ ngoài 0–6 → không lưu
    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public void ADR002_Weekday_outside_Monday_to_Sunday_is_rejected(int weekday)
    {
        var phase = NewPhase();

        Assert.Equal("session.weekday_invalid", ErrorOf(() => phase.ReplaceSessions([Draft("Push", weekday)])));
    }

    // Thời lượng dự kiến: Khoảng 45/60/75 phút hoặc trống
    [Theory]
    [InlineData(45)]
    [InlineData(60)]
    [InlineData(75)]
    [InlineData(null)]
    public void Duration_is_45_60_75_minutes_or_empty(int? duration)
    {
        var phase = NewPhase();

        phase.ReplaceSessions([Draft("Push", duration: duration)]);

        Assert.Equal(duration, Assert.Single(phase.Sessions).DurationMinutes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    [InlineData(90)]
    public void Other_durations_are_rejected(int duration)
    {
        var phase = NewPhase();

        Assert.Equal("session.duration_invalid", ErrorOf(() => phase.ReplaceSessions([Draft("Push", duration: duration)])));
    }

    // Nhóm cơ chính ≤ 200, ghi chú cho học viên ≤ 2000 ký tự
    [Fact]
    public void Muscle_groups_and_note_have_length_limits()
    {
        var phase = NewPhase();

        Assert.Equal("session.muscle_groups_too_long",
            ErrorOf(() => phase.ReplaceSessions([Draft("Push", muscleGroups: new string('m', 201))])));
        Assert.Equal("session.note_too_long",
            ErrorOf(() => phase.ReplaceSessions([Draft("Push", note: new string('n', 2001))])));
        phase.ReplaceSessions([Draft("Push", muscleGroups: new string('m', 200), note: new string('n', 2000))]);

        var push = Assert.Single(phase.Sessions);
        Assert.Equal((200, 2000), (push.MuscleGroups!.Length, push.Note!.Length));
    }

    // @ADR-f05a-phase-buoi-tap-003: kiểm hết rồi mới ghi — một buổi lỗi thì không buổi nào bị đổi
    [Fact]
    public void ADR003_Invalid_session_leaves_every_session_unchanged()
    {
        var phase = NewPhase();
        phase.ReplaceSessions([Draft("Push", 0)]);
        var push = Named(phase, "Push");

        Assert.Equal("session.name_required",
            ErrorOf(() => phase.ReplaceSessions([Draft("Push A", 2, push.Id), Draft(null)])));

        Assert.Same(push, Assert.Single(phase.Sessions));
        Assert.Equal(("Push", (int?)0, 1), (push.Name, push.Weekday, push.Position));
    }

    // NFR-f05a-phase-buoi-tap-002: Id không thuộc phase → buổi mới do server sinh Id
    [Fact]
    public void Unknown_session_id_creates_a_new_session()
    {
        var phase = NewPhase();
        var foreign = Guid.NewGuid();

        phase.ReplaceSessions([Draft("Push", 0, foreign)]);

        Assert.NotEqual(foreign, Assert.Single(phase.Sessions).Id);
    }
}
```

- [x] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans.PhaseSessionTests"`
Expected: FAIL — build error `CS1061: 'Phase' does not contain a definition for 'ReplaceSessions'` (và `'SessionOn'`), `CS0117: 'PhaseSession' does not contain a definition for 'Monday'` / `'WeekdayOf'`.

- [x] **Step 3: Domain — `PhaseSession` đầy đủ, `Phase.ReplaceSessions`, `Phase.SessionOn`**

`backend/src/Coaching.Domain/Plans/PhaseSession.cs` — thay trọn file (bản tối thiểu của Task 1):
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Buổi tập của phase (bảng PhaseSessions); chỉ <see cref="Phase"/> tạo/sửa buổi.
/// @ADR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-013: <see cref="Weekday"/> là chỗ của buổi trong lịch tuần mẫu dùng chung
/// cho mọi tuần của phase — 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp ngày. Một cột nên mỗi buổi tối đa một thứ (BR-015).
/// </summary>
public sealed class PhaseSession : Entity<Guid>
{
    public const int NameMaxLength = 100;
    public const int MuscleGroupsMaxLength = 200;
    public const int NoteMaxLength = 2000;
    public const int Monday = 0;
    public const int Sunday = 6;

    /// <summary>Thời lượng dự kiến được chọn (phút): "Khoảng 45/60/75 phút"; null = chưa chọn.</summary>
    public static readonly IReadOnlyList<int> DurationsAllowed = [45, 60, 75];

    public int Position { get; private set; }

    public string Name { get; private set; } = default!;

    public SessionType? Type { get; private set; }

    public string? MuscleGroups { get; private set; }

    public int? DurationMinutes { get; private set; }

    public string? Note { get; private set; }

    public int? Weekday { get; private set; }

    private PhaseSession() { }

    private PhaseSession(Guid id) : base(id) { }

    /// <summary>@BR-f05a-phase-buoi-tap-013: thứ của một ngày theo quy ước <see cref="Weekday"/> (0 = Thứ Hai … 6 = Chủ nhật).</summary>
    public static int WeekdayOf(DateOnly date) => ((int)date.DayOfWeek + 6) % 7;

    internal static PhaseSession New() => new(Guid.CreateVersion7());

    /// <summary>Kiểm một buổi gửi lên; lỗi → DomainException và chưa buổi nào bị đổi.</summary>
    internal static Details Check(SessionDraft? draft)
    {
        // @BR-f05a-phase-buoi-tap-017
        var name = draft?.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new DomainException("session.name_required", "Nhập tên buổi.");
        if (name.Length > NameMaxLength)
            throw new DomainException("session.name_too_long", $"Tên buổi tối đa {NameMaxLength} ký tự.");

        // @BR-f05a-phase-buoi-tap-018: trống → không có kiểu; mã ngoài 13 kiểu → từ chối
        var type = SessionTypes.Parse(draft!.Type);
        if (type is null && !string.IsNullOrWhiteSpace(draft.Type))
            throw new DomainException("session.type_invalid", "Kiểu buổi không có trong danh sách.");

        var muscleGroups = Optional(draft.MuscleGroups, MuscleGroupsMaxLength, "session.muscle_groups_too_long",
            $"Nhóm cơ chính tối đa {MuscleGroupsMaxLength} ký tự.");

        if (draft.DurationMinutes is { } minutes && !DurationsAllowed.Contains(minutes))
            throw new DomainException("session.duration_invalid", "Thời lượng dự kiến là 45, 60 hoặc 75 phút.");

        var note = Optional(draft.Note, NoteMaxLength, "session.note_too_long",
            $"Ghi chú cho học viên tối đa {NoteMaxLength} ký tự.");

        // @ADR-f05a-phase-buoi-tap-002
        if (draft.Weekday is { } weekday && weekday is < Monday or > Sunday)
            throw new DomainException("session.weekday_invalid", "Ngày trong tuần không hợp lệ.");

        return new Details(name, type, muscleGroups, draft.DurationMinutes, note, draft.Weekday);
    }

    internal void Apply(Details details, int position)
    {
        Position = position;
        Name = details.Name;
        Type = details.Type;
        MuscleGroups = details.MuscleGroups;
        DurationMinutes = details.DurationMinutes;
        Note = details.Note;
        Weekday = details.Weekday;
    }

    private static string? Optional(string? text, int maxLength, string code, string message)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var trimmed = text.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException(code, message);
        return trimmed;
    }

    /// <summary>Buổi đã kiểm hợp lệ, chờ ghi.</summary>
    internal sealed record Details(string Name, SessionType? Type, string? MuscleGroups, int? DurationMinutes, string? Note, int? Weekday);
}
```

`backend/src/Coaching.Domain/Plans/Phase.cs` (Task 1) — ba thay đổi:

(a) trong `UpdateInfo`, thêm một dòng chú thích ngay trên câu `if` kiểm `info.SessionsPerWeek` (đang ném `phase.sessions_per_week_out_of_range`):
```csharp
        // @BR-f05a-phase-buoi-tap-012: số buổi mỗi tuần là số nguyên 1–7
```

(b) thêm hai method public vào thân class, ngay sau `UpdateInfo`:
```csharp
    /// <summary>
    /// @ADR-f05a-phase-buoi-tap-002 @ADR-f05a-phase-buoi-tap-003: thay toàn bộ buổi theo danh sách gửi lên — thứ tự danh sách là
    /// Position 1..n; buổi có Id đang thuộc phase được sửa tại chỗ (giữ Id), không Id hoặc Id lạ là buổi mới, buổi vắng mặt bị xoá.
    /// Bỏ qua <see cref="SessionDraft.Exercises"/> (bài trong buổi: Task 4). Kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên.
    /// </summary>
    public void ReplaceSessions(IReadOnlyList<SessionDraft> sessions)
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

    /// <summary>@BR-f05a-phase-buoi-tap-013: lịch tuần mẫu áp y hệt mọi tuần — ngày trong phase có buổi xếp vào thứ của ngày đó.</summary>
    public PhaseSession? SessionOn(DateOnly date) =>
        date < StartDate || date > EndDate
            ? null
            : _sessions.SingleOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(date));
```

(c) giữ nguyên khai báo `Sessions` của Task 1 (đọc từ `_sessions`); không thêm setter.

Lưu ý cho Task 4: dòng khai báo `    public void ReplaceSessions(IReadOnlyList<SessionDraft> sessions)` ở trên là dòng Task 4 đổi thành `    private void ApplySessions(IReadOnlyList<SessionDraft> sessions)` (thân giữ nguyên); `Check` ném trước khi đổi gì, `next` có đúng `sessions.Count` buổi, Position = vị trí trong danh sách → khớp `Sessions.OrderBy(s => s.Position)` theo chỉ số như Task 4 giả định.

- [x] **Step 4: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: `Failed: 0`; `PhaseSessionTests` 34 test/case `Passed` (BR012 3 + 3, ADR002 1, BR013 2, BR014 2, BR015 2, BR016 1, BR017 3 + 1, BR018 1 + 2, BR019 1, ADR002 weekday 2, Duration 4 + 3, Muscle/note 1, ADR003 1, Unknown id 1); test `Plans` của Task 1–2 vẫn `Passed`.

- [x] **Step 5: Viết integration test — lưu buổi qua `PUT`, lịch tuần, xoá buổi**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSessionRequests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Buổi tập của phase nháp qua /api/admin/phases (F05a Task 3). Buổi gửi lên là object ẩn danh, không bài.</summary>
internal static class PhaseSessionRequests
{
    public const string PhasesUrl = "/api/admin/phases";

    /// <summary>Thứ Ba 10/11/2026.</summary>
    public static readonly DateOnly Start = new(2026, 11, 10);

    public static readonly string[] AllTypeCodes =
    [
        "PUSH", "PULL", "LEGS", "UPPER", "LOWER", "FULL BODY", "POS", "ANT", "ARMS", "CHEST + BACK", "SHOULDERS + ARMS",
        "GLUTES", "QUADS",
    ];

    /// <summary>Học viên mới của coach admin + phase nháp 4 tuần, chưa có buổi.</summary>
    public static async Task<PhaseDetailDto> NewPhaseAsync(HttpClient admin, int sessionsPerWeek = 4)
    {
        var student = await StudentRequests.CreateAsync(admin);
        var response = await admin.PostAsJsonAsync($"/api/admin/students/{student.Id}/phases",
            new { name = "PPL + Upper", startDate = Start, weeks = 4, sessionsPerWeek });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static object Session(string? name, int? weekday = null, Guid? id = null, string? type = null,
        string? muscleGroups = null, int? durationMinutes = null, string? note = null) =>
        new { id, name, type, muscleGroups, durationMinutes, note, weekday, exercises = Array.Empty<object>() };

    /// <summary>Buổi đang có (giữ Id và chi tiết), đặt vào <paramref name="weekday"/>.</summary>
    public static object Keep(PhaseSessionDto s, int? weekday) =>
        Session(s.Name, weekday, s.Id, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note);

    /// <summary>PUT trọn phase; <paramref name="sessions"/> null = không gửi buổi (giữ nguyên).</summary>
    public static Task<HttpResponseMessage> SaveAsync(HttpClient admin, PhaseDetailDto phase, IEnumerable<object>? sessions,
        int? sessionsPerWeek = null) =>
        admin.PutAsJsonAsync($"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name,
            startDate = phase.StartDate,
            weeks = phase.Weeks,
            sessionsPerWeek = sessionsPerWeek ?? phase.SessionsPerWeek,
            goal = phase.Goal,
            scheduleNote = phase.ScheduleNote,
            sessions,
            version = phase.Version,
        });

    public static async Task<PhaseDetailDto> SaveOkAsync(HttpClient admin, PhaseDetailDto phase, params object[] sessions)
    {
        var response = await SaveAsync(admin, phase, sessions);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static async Task<PhaseDetailDto> GetAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<PhaseDetailDto>($"{PhasesUrl}/{id}"))!;

    public static PhaseSessionDto Named(PhaseDetailDto phase, string name) => phase.Sessions.Single(s => s.Name == name);

    public static string? NameOn(PhaseDetailDto phase, int weekday) => phase.Sessions.SingleOrDefault(s => s.Weekday == weekday)?.Name;

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await StudentRequests.ErrorCodeAsync(response));
    }

    /// <summary>Số dòng PhaseSessions của phase trong DB (kiểm buổi bị xoá thật, không chỉ ẩn khỏi DTO).</summary>
    public static async Task<int> SessionRowsAsync(ApiFactory factory, Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [PhaseSessions] WHERE [PhaseId] = {phaseId}")
            .SingleAsync();
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSessionApiTests.cs`:
```csharp
using System.Net;
using static Coaching.Api.IntegrationTests.Plans.PhaseSessionRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseSessionApiTests(ApiFactory factory)
{
    // @ADR-f05a-phase-buoi-tap-002 @ADR-f05a-phase-buoi-tap-003: buổi lưu theo thứ tự gửi (Position 1..n), kiểu trả mã ("FULL BODY",
    // "CHEST + BACK"), chi tiết + thứ khứ hồi; bài trong buổi rỗng (Task 4)
    [Fact]
    public async Task ADR002_Sessions_round_trip_in_order_with_details()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        await SaveOkAsync(admin, phase,
            Session(" Push ", 0, type: "PUSH", muscleGroups: "Ngực + Vai + Tay sau", durationMinutes: 60, note: "Khởi động vai kỹ."),
            Session("Full", type: "FULL BODY"),
            Session("Pull", 1, type: "CHEST + BACK"));

        var read = await GetAsync(admin, phase.Id);
        var ordered = read.Sessions.OrderBy(s => s.Position).ToList();
        Assert.Equal(new[] { "Push", "Full", "Pull" }, ordered.Select(s => s.Name));
        Assert.Equal(new[] { 1, 2, 3 }, ordered.Select(s => s.Position));
        var push = Named(read, "Push");
        Assert.Equal(("PUSH", "Ngực + Vai + Tay sau", (int?)60, "Khởi động vai kỹ.", (int?)0),
            (push.Type, push.MuscleGroups, push.DurationMinutes, push.Note, push.Weekday));
        Assert.Equal(("FULL BODY", (int?)null), (Named(read, "Full").Type, Named(read, "Full").Weekday));
        Assert.Equal("CHEST + BACK", Named(read, "Pull").Type);
        Assert.All(read.Sessions, s => Assert.Empty(s.Exercises));
    }

    // @ADR-f05a-phase-buoi-tap-003: PUT không gửi "sessions" → giữ nguyên buổi (chỉ đổi thông tin phase)
    [Fact]
    public async Task ADR003_Save_without_sessions_keeps_sessions()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0));

        var response = await SaveAsync(admin, saved, null, sessionsPerWeek: 5);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var read = await GetAsync(admin, saved.Id);
        Assert.Equal(5, read.SessionsPerWeek);
        Assert.Equal((int?)0, Named(read, "Push").Weekday);
    }

    // @BR-f05a-phase-buoi-tap-012: 0 / 8 buổi mỗi tuần → 400; 1, 4, 7 → lưu được
    [Fact]
    public async Task BR012_Sessions_per_week_must_be_1_to_7()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        foreach (var wrong in new[] { 0, 8 })
            await AssertProblemAsync(await SaveAsync(admin, phase, null, wrong), HttpStatusCode.BadRequest,
                "phase.sessions_per_week_out_of_range");
        foreach (var ok in new[] { 1, 4, 7 })
        {
            var response = await SaveAsync(admin, phase, null, ok);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            phase = await GetAsync(admin, phase.Id);
            Assert.Equal(ok, phase.SessionsPerWeek);
        }
    }

    // @BR-f05a-phase-buoi-tap-014: thứ Sáu có Legs → lưu; thứ Hai có cả Push và Pull → 400, phase giữ nguyên
    [Fact]
    public async Task BR014_Two_sessions_on_the_same_weekday_are_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Legs", 4));

        await AssertProblemAsync(await SaveAsync(admin, saved, [Session("Push", 0), Session("Pull", 0)]),
            HttpStatusCode.BadRequest, "session.weekday_taken");

        var read = await GetAsync(admin, saved.Id);
        Assert.Equal("Legs", NameOn(read, 4));
        Assert.Single(read.Sessions);
    }

    // @BR-f05a-phase-buoi-tap-015: Push thứ Hai → thứ Năm (Legs đang ở thứ Năm thành chưa xếp): giữ Id, thứ Hai là ngày nghỉ
    [Fact]
    public async Task BR015_Moving_a_session_frees_the_old_weekday()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0), Session("Legs", 3));
        var push = Named(saved, "Push");

        await SaveOkAsync(admin, saved, Keep(push, 3), Keep(Named(saved, "Legs"), null));

        var read = await GetAsync(admin, saved.Id);
        Assert.Equal(push.Id, Named(read, "Push").Id);
        Assert.Equal("Push", NameOn(read, 3));
        Assert.Null(NameOn(read, 0));
        Assert.Null(Named(read, "Legs").Weekday);
    }

    // @BR-f05a-phase-buoi-tap-015: cùng buổi Push gửi hai lần (thứ Hai và thứ Năm) → 400
    [Fact]
    public async Task BR015_The_same_session_on_two_weekdays_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push"));
        var push = Named(saved, "Push");

        await AssertProblemAsync(await SaveAsync(admin, saved, [Keep(push, 0), Keep(push, 3)]),
            HttpStatusCode.BadRequest, "session.duplicate");

        Assert.Null(Named(await GetAsync(admin, saved.Id), "Push").Weekday);
    }

    // @BR-f05a-phase-buoi-tap-016: 4 buổi mỗi tuần, mới xếp 3, có buổi chưa xếp/chưa có bài, tổng 5 buổi → nháp lưu được
    [Fact]
    public async Task BR016_Draft_with_unscheduled_and_empty_sessions_saves()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin, sessionsPerWeek: 4);

        await SaveOkAsync(admin, phase,
            Session("Push", 0), Session("Pull", 1), Session("Legs", 3), Session("Upper"), Session("Arms"));

        var read = await GetAsync(admin, phase.Id);
        Assert.Equal(5, read.Sessions.Count);
        Assert.Null(Named(read, "Upper").Weekday);
        Assert.Empty(Named(read, "Upper").Exercises);
    }

    // @BR-f05a-phase-buoi-tap-017: không tên / chỉ khoảng trắng → session.name_required; 101 ký tự → session.name_too_long; 100 → lưu
    [Fact]
    public async Task BR017_Session_name_is_required_and_at_most_100_characters()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        foreach (var blank in new[] { null, "", "   " })
            await AssertProblemAsync(await SaveAsync(admin, phase, [Session(blank)]),
                HttpStatusCode.BadRequest, "session.name_required");
        await AssertProblemAsync(await SaveAsync(admin, phase, [Session(new string('a', 101))]),
            HttpStatusCode.BadRequest, "session.name_too_long");

        var saved = await SaveOkAsync(admin, phase, Session(new string('a', 100)));
        Assert.Equal(100, Assert.Single(saved.Sessions).Name.Length);
    }

    // @BR-f05a-phase-buoi-tap-018: "CARDIO" → 400; không kiểu → null; đủ 13 mã khứ hồi đúng chữ
    [Fact]
    public async Task BR018_Session_type_is_one_of_the_13_codes_or_empty()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        await AssertProblemAsync(await SaveAsync(admin, phase, [Session("Cardio", type: "CARDIO")]),
            HttpStatusCode.BadRequest, "session.type_invalid");

        await SaveOkAsync(admin, phase,
            [Session("Không kiểu"), Session("Kiểu trống", type: ""), .. AllTypeCodes.Select(code => Session($"Buổi {code}", type: code))]);

        var read = await GetAsync(admin, phase.Id);
        Assert.Null(Named(read, "Không kiểu").Type);
        Assert.Null(Named(read, "Kiểu trống").Type);
        Assert.Equal(AllTypeCodes, AllTypeCodes.Select(code => Named(read, $"Buổi {code}").Type));
    }

    // Giới hạn còn lại của buổi: nhóm cơ ≤ 200, ghi chú ≤ 2000, thời lượng 45/60/75, thứ 0–6
    [Fact]
    public async Task Session_field_limits_are_enforced()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        await AssertProblemAsync(await SaveAsync(admin, phase, [Session("Push", muscleGroups: new string('m', 201))]),
            HttpStatusCode.BadRequest, "session.muscle_groups_too_long");
        await AssertProblemAsync(await SaveAsync(admin, phase, [Session("Push", note: new string('n', 2001))]),
            HttpStatusCode.BadRequest, "session.note_too_long");
        await AssertProblemAsync(await SaveAsync(admin, phase, [Session("Push", durationMinutes: 50)]),
            HttpStatusCode.BadRequest, "session.duration_invalid");
        foreach (var weekday in new[] { -1, 7 })
            await AssertProblemAsync(await SaveAsync(admin, phase, [Session("Push", weekday)]),
                HttpStatusCode.BadRequest, "session.weekday_invalid");

        var saved = await SaveOkAsync(admin, phase,
            Session("Push", 6, muscleGroups: new string('m', 200), durationMinutes: 45, note: new string('n', 2000)),
            Session("Pull", durationMinutes: 75));
        Assert.Equal((200, 2000, (int?)45, (int?)6),
            (Named(saved, "Push").MuscleGroups!.Length, Named(saved, "Push").Note!.Length, Named(saved, "Push").DurationMinutes,
                Named(saved, "Push").Weekday));
        Assert.Equal((int?)75, Named(saved, "Pull").DurationMinutes);
    }

    // @BR-f05a-phase-buoi-tap-019: bỏ Legs (thứ Sáu) khỏi danh sách → dòng PhaseSessions bị xoá, thứ Sáu là ngày nghỉ
    [Fact]
    public async Task BR019_Omitted_session_is_deleted_and_its_weekday_freed()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0), Session("Legs", 4));
        Assert.Equal(2, await SessionRowsAsync(factory, saved.Id));

        await SaveOkAsync(admin, saved, Keep(Named(saved, "Push"), 0));

        var read = await GetAsync(admin, saved.Id);
        Assert.Equal("Push", Assert.Single(read.Sessions).Name);
        Assert.Null(NameOn(read, 4));
        Assert.Equal(1, await SessionRowsAsync(factory, saved.Id));
    }

    // @ADR-f05a-phase-buoi-tap-003: một buổi lỗi → 400 và không buổi nào bị đổi
    [Fact]
    public async Task ADR003_Rejected_save_changes_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0));
        var push = Named(saved, "Push");

        await AssertProblemAsync(
            await SaveAsync(admin, saved, [Session("Push A", 2, push.Id), Session(null)]),
            HttpStatusCode.BadRequest, "session.name_required");

        var read = Named(await GetAsync(admin, saved.Id), "Push");
        Assert.Equal((push.Id, "Push", (int?)0), (read.Id, read.Name, read.Weekday));
    }

    // NFR-f05a-phase-buoi-tap-002: gửi Id buổi của phase khác → thành buổi mới của phase này, phase kia không đổi
    [Fact]
    public async Task NFR002_Session_id_of_another_phase_creates_a_new_session()
    {
        var admin = await factory.AdminClientAsync();
        var other = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push"));
        var foreign = Named(other, "Push");

        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0, foreign.Id));

        Assert.NotEqual(foreign.Id, Named(saved, "Push").Id);
        var untouched = Named(await GetAsync(admin, other.Id), "Push");
        Assert.Equal((foreign.Id, (int?)null), (untouched.Id, untouched.Weekday));
    }
}
```

- [x] **Step 6: Chạy — kỳ vọng FAIL**

Run (cần Docker cho Testcontainers): `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseSessionApiTests"`
Expected: 12 FAIL — `SavePhaseHandler` (Task 2) chưa gọi `ReplaceSessions` và DTO chưa map buổi: các test đọc buổi báo `Sequence contains no matching element` / `Assert.Single() Failure: The collection was empty`; `BR014_…`, `BR015_The_same_session…`, `BR017_…`, `BR018_…`, `Session_field_limits…`, `ADR003_Rejected…` nhận `200` thay vì `400`. 1 PASS: `BR012_Sessions_per_week_must_be_1_to_7` (Task 1 đã kiểm 1–7).

- [x] **Step 7: Application + Infrastructure — map buổi, gọi `ReplaceSessions`, nạp buổi, cấu hình EF**

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` (Task 1) — (a) thay khai báo record `PhaseSessionDto` bằng:
```csharp
/// <summary>
/// Buổi tập. <see cref="Type"/>: mã kiểu buổi ("FULL BODY"…) hoặc null; <see cref="Weekday"/>: 0 = Thứ Hai … 6 = Chủ nhật,
/// null = chưa xếp ngày (ADR-f05a-phase-buoi-tap-002).
/// </summary>
public sealed record PhaseSessionDto(
    Guid Id,
    int Position,
    string Name,
    string? Type,
    string? MuscleGroups,
    int? DurationMinutes,
    string? Note,
    int? Weekday,
    IReadOnlyList<SessionExerciseDto> Exercises)
{
    // @ADR-f05a-phase-buoi-tap-002: bài trong buổi map ở Task 4
    public static PhaseSessionDto From(PhaseSession s) => new(
        s.Id, s.Position, s.Name, s.Type is { } type ? SessionTypes.ToCode(type) : null, s.MuscleGroups, s.DurationMinutes,
        s.Note, s.Weekday, Array.Empty<SessionExerciseDto>());
}
```
(b) trong `PhaseDetailDto.From(Phase p)`, thay đối số `Sessions` (Task 1 đang truyền danh sách rỗng `[]` / `Array.Empty<PhaseSessionDto>()`) bằng:
```csharp
        p.Sessions.OrderBy(s => s.Position).Select(PhaseSessionDto.From).ToList(), // @ADR-f05a-phase-buoi-tap-002
```
(c) bảo đảm file có `using Coaching.Domain.Plans;` (Task 1 đã có vì `PhaseDetailDto.From(Phase p)`).

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` (Task 2) — trong `SavePhaseHandler.HandleAsync`, ngay sau dòng `phase.UpdateInfo(command.ToInfo());` (trước khối `try { await unitOfWork.SaveChangesAsync(ct); }`), thêm:
```csharp
        // @BR-f05a-phase-buoi-tap-013 … @BR-f05a-phase-buoi-tap-019 @ADR-f05a-phase-buoi-tap-002: Sessions null → giữ nguyên buổi;
        // có → thay trọn danh sách buổi (lỗi DomainException → 400 trước khi lưu)
        if (command.Sessions is not null)
            phase.ReplaceSessions(command.Sessions);
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseSessionConfiguration.cs` — thay trọn file:
```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f05a-phase-buoi-tap-001 @ADR-f05a-phase-buoi-tap-002: bảng PhaseSessions (Liquibase v0.7.0-0001).</summary>
internal sealed class PhaseSessionConfiguration : IEntityTypeConfiguration<PhaseSession>
{
    private const int TypeMaxLength = 20;

    public void Configure(EntityTypeBuilder<PhaseSession> builder)
    {
        builder.ToTable("PhaseSessions");
        builder.HasKey(s => s.Id);
        // Id do Domain sinh: buổi mới thêm qua navigation của Phase phải được EF coi là Added, không phải Modified
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Name).HasMaxLength(PhaseSession.NameMaxLength).IsRequired();
        builder.Property(s => s.Type).HasConversion<string>().HasMaxLength(TypeMaxLength); // tên enum (FullBody…)
        builder.Property(s => s.MuscleGroups).HasMaxLength(PhaseSession.MuscleGroupsMaxLength);
        builder.Property(s => s.Note).HasMaxLength(PhaseSession.NoteMaxLength);

        // @BR-f05a-phase-buoi-tap-014 @ADR-f05a-phase-buoi-tap-002: cột tinyint 0–6, mỗi thứ tối đa một buổi của phase
        builder.Property(s => s.Weekday).HasConversion<byte?>();
        builder.HasIndex("PhaseId", nameof(PhaseSession.Weekday)).IsUnique().HasFilter("[Weekday] IS NOT NULL");

        // @BR-f05a-phase-buoi-tap-019: buổi bị bỏ khỏi Phase.Sessions là orphan → DELETE (FK cascade xoá bài trong buổi)
        builder.HasOne<Phase>().WithMany(p => p.Sessions).HasForeignKey("PhaseId").OnDelete(DeleteBehavior.Cascade);
    }
}
```
Nếu `PhaseConfiguration` (Task 1) cũng khai báo quan hệ `HasMany(p => p.Sessions).WithOne().HasForeignKey("PhaseId")`, giữ nguyên — hai khai báo cùng một quan hệ, EF gộp (không đổi schema).

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` (Task 1) — thay method `GetAsync` bằng (nếu Task 1 đã có `.Include(p => p.Sessions)` thì chỉ thêm chú thích):
```csharp
    // NFR-f05a-phase-buoi-tap-002: lọc CoachId; @ADR-f05a-phase-buoi-tap-002: nạp phase kèm buổi trong một truy vấn (NFR-f05a-phase-buoi-tap-001)
    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        db.Phases
            .Include(p => p.Sessions)
            .SingleOrDefaultAsync(p => p.Id == id && p.CoachId == coachId, ct);
```
`GetForUpdateAsync` gọi `GetAsync` (mẫu `FoodRepository`) nên cũng nạp buổi; nếu Task 1 viết truy vấn riêng trong `GetForUpdateAsync`, thêm `.Include(p => p.Sessions)` vào đó y như trên.

- [x] **Step 8: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: `PhaseSessionApiTests` 13 test `Passed`; mọi test `Plans` của Task 1–2 (`PhaseSchemaTests`, CRUD/lưu nháp/xoá) vẫn `Passed`, `Failed: 0`. Nếu `PhaseSchemaTests` (Task 1) so mô hình EF với schema và báo lệch chỉ mục `IX_PhaseSessions_PhaseId_Weekday`: sửa tên chỉ mục trong `HasIndex(...).HasDatabaseName("<tên trong scripts/0001-phases.sql>")` cho khớp Liquibase, không sửa changelog.

- [x] **Step 9: Viết test đổi chỗ thứ của hai buổi — kỳ vọng FAIL**

Thêm vào `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSessionApiTests.cs` (trong class, sau `BR015_The_same_session_on_two_weekdays_is_rejected`):
```csharp
    // @ADR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015: đổi chỗ (Push thứ Hai ↔ Legs thứ Năm) và
    // xoay vòng ba buổi trong một lần lưu — kết quả cuối hợp lệ nên phải lưu được dù chỉ mục (PhaseId, Weekday) duy nhất
    [Fact]
    public async Task ADR002_Swapping_weekdays_between_sessions_saves()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0), Session("Legs", 3));

        saved = await SaveOkAsync(admin, saved, Keep(Named(saved, "Push"), 3), Keep(Named(saved, "Legs"), 0));

        var read = await GetAsync(admin, saved.Id);
        Assert.Equal(("Legs", "Push"), (NameOn(read, 0), NameOn(read, 3)));

        var rotated = await SaveOkAsync(admin, read,
            Keep(Named(read, "Legs"), 1), Keep(Named(read, "Push"), 0), Session("Pull", 3));
        rotated = await SaveOkAsync(admin, rotated,
            Keep(Named(rotated, "Legs"), 3), Keep(Named(rotated, "Push"), 1), Keep(Named(rotated, "Pull"), 0));

        var final = await GetAsync(admin, rotated.Id);
        Assert.Equal(("Pull", "Push", "Legs"), (NameOn(final, 0), NameOn(final, 1), NameOn(final, 3)));
        Assert.Equal(3, await SessionRowsAsync(factory, final.Id));
    }
```

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseSessionApiTests.ADR002_Swapping_weekdays_between_sessions_saves"`
Expected: FAIL — `Assert.True() Failure` với thân lỗi 500 `"Đã có lỗi xảy ra. Vui lòng thử lại sau."` ở lần lưu đổi chỗ đầu tiên (log API: `InvalidOperationException: Unable to save changes because a circular dependency was detected in the data to be saved` của EF — hai UPDATE đổi giá trị chỉ mục duy nhất của nhau; nếu mô hình EF không có chỉ mục thì là `SqlException 2601` trên `PhaseSessions`).

- [x] **Step 10: Infrastructure — `WeekdaySlots` (lưu hai lượt khi buổi đổi/xếp thứ)**

`backend/src/Coaching.Infrastructure/Persistence/WeekdaySlots.cs`:
```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Coaching.Infrastructure.Persistence;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015: chỉ mục duy nhất (PhaseId, Weekday) được
/// SQL Server kiểm theo từng câu lệnh, nên đổi chỗ thứ giữa các buổi trong một lần "Lưu nháp" đụng chỉ mục giữa chừng (EF báo vòng
/// phụ thuộc) dù kết quả cuối hợp lệ — Domain đã bảo đảm mỗi thứ tối đa một buổi. Khi có buổi mới/được đổi thứ sang một thứ cụ thể:
/// lượt 1 ghi mọi thay đổi với thứ của các buổi đó để trống, lượt 2 đặt thứ thật; cả hai trong một transaction.
/// </summary>
internal static class WeekdaySlots
{
    public static async Task<int> SaveAsync(AppDbContext db, CancellationToken ct)
    {
        db.ChangeTracker.DetectChanges();
        var moves = db.ChangeTracker.Entries<PhaseSession>()
            .Where(e => e.State == EntityState.Added
                || (e.State == EntityState.Modified && e.Property(s => s.Weekday).IsModified))
            .Select(e => new Move(e, e.Property(s => s.Weekday).CurrentValue))
            .Where(m => m.Weekday is not null)
            .ToList();
        if (moves.Count == 0)
            return await db.SaveChangesAsync(ct);

        try
        {
            var written = db.Database.CurrentTransaction is not null
                ? await WriteAsync(db, moves, ct)
                : await db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
                {
                    await using var transaction = await db.Database.BeginTransactionAsync(token);
                    var count = await WriteAsync(db, moves, token);
                    await transaction.CommitAsync(token);
                    return count;
                }, ct);
            Restore(moves);
            db.ChangeTracker.AcceptAllChanges();
            return written;
        }
        catch
        {
            Restore(moves); // tracker trở lại như trước khi lưu (lỗi phiên bản/chỉ mục được map ở IUnitOfWork)
            throw;
        }
    }

    private static async Task<int> WriteAsync(AppDbContext db, IReadOnlyList<Move> moves, CancellationToken ct)
    {
        foreach (var move in moves)
            move.Entry.Property(s => s.Weekday).CurrentValue = null;

        // Không accept để lần thử lại (execution strategy) ghi lại y hệt; accept sau khi commit
        var written = await db.SaveChangesAsync(acceptAllChangesOnSuccess: false, ct);
        foreach (var move in moves)
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [PhaseSessions] SET [Weekday] = {move.Weekday} WHERE [Id] = {move.Entry.Entity.Id}", ct);
        return written;
    }

    private static void Restore(IReadOnlyList<Move> moves)
    {
        foreach (var move in moves)
            move.Entry.Property(s => s.Weekday).CurrentValue = move.Weekday;
    }

    private sealed record Move(EntityEntry<PhaseSession> Entry, int? Weekday);
}
```

`backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs` — trong `IUnitOfWork.SaveChangesAsync`, thay dòng
```csharp
            return await SaveChangesAsync(cancellationToken);
```
bằng
```csharp
            // @ADR-f05a-phase-buoi-tap-002: đổi chỗ thứ giữa các buổi không đụng chỉ mục (PhaseId, Weekday) giữa chừng
            return await WeekdaySlots.SaveAsync(this, cancellationToken);
```
(các khối `catch` giữ nguyên — `DbUpdateConcurrencyException` → `ConcurrencyConflictException`, 2601/2627 → `UniqueConstraintException`; Task 5 thêm `catch` 547 sau đó).

- [x] **Step 11: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans|FullyQualifiedName~Coaching.Api.IntegrationTests.Students|FullyQualifiedName~Coaching.Api.IntegrationTests.Foods"`
Expected: `PhaseSessionApiTests` 14 test `Passed` (gồm `ADR002_Swapping_weekdays_between_sessions_saves`); test `Plans` Task 1–2 và `Students`/`Foods` (đi qua `IUnitOfWork.SaveChangesAsync`, không có buổi → nhánh `moves.Count == 0`) vẫn `Passed`, `Failed: 0`.

- [x] **Step 12: Acceptance — `PhaseSessionApi`, `PhaseSessionSteps`**

`backend/tests/Coaching.Acceptance/Support/PhaseSessionApi.cs`:
```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Buổi tập + lịch tuần mẫu của phase nháp qua /api/admin (F05a Task 3). Tìm phase trong các học viên của scenario
/// (StudentApi.Ids) nên dùng được với phase do step Task 1–2 tạo. Đọc KHÔNG ghi đè ctx.LastResponse; lưu (POST/PUT) thì có.
/// </summary>
public sealed class PhaseSessionApi(AcceptanceContext ctx, StudentApi coach)
{
    public const string PhasesUrl = "/api/admin/phases";

    /// <summary>Thứ Ba 10/11/2026.</summary>
    public static readonly DateOnly StartDate = new(2026, 11, 10);

    /// <summary>Chữ thứ trong living doc; vị trí trong mảng = Weekday (0 = Thứ Hai … 6 = Chủ nhật).</summary>
    public const string WeekdayPattern = "(thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật)";

    private static readonly string[] WeekdayNames = ["thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu", "thứ Bảy", "Chủ nhật"];

    public static int Weekday(string text)
    {
        var index = Array.FindIndex(WeekdayNames, n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase));
        return index >= 0 ? index : throw new ArgumentException($"Không hiểu thứ \"{text}\".", nameof(text));
    }

    /// <summary>Phase nháp (10/11/2026) cho học viên, lưu kèm <paramref name="sessions"/> nếu có.</summary>
    public async Task<PhaseDetailDto> CreateDraftAsync(string student, string phase, int weeks = 4, int sessionsPerWeek = 4,
        IReadOnlyList<SessionDraft>? sessions = null)
    {
        var studentId = await coach.EnsureAsync(student);
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"/api/admin/students/{studentId}/phases",
            new { name = phase, startDate = StartDate, weeks, sessionsPerWeek }, coach.AdminToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        if (sessions is null || sessions.Count == 0)
            return created;

        var saved = await TrySaveAsync(created, sessions);
        Assert.True(saved.StatusCode == HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        return (await saved.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public async Task<PhaseDetailDto> GetAsync(Guid id)
    {
        using var response = await SendGetAsync($"{PhasesUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>Mọi phase (chi tiết) của các học viên scenario đã tạo.</summary>
    public async Task<IReadOnlyList<PhaseDetailDto>> AllAsync()
    {
        var phases = new List<PhaseDetailDto>();
        foreach (var studentId in coach.Ids.Values)
        {
            using var response = await SendGetAsync($"/api/admin/students/{studentId}/phases");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            foreach (var item in (await response.Content.ReadFromJsonAsync<List<PhaseListItemDto>>())!)
                phases.Add(await GetAsync(item.Id));
        }
        return phases;
    }

    public async Task<PhaseDetailDto> NamedAsync(string phase) => (await AllAsync()).Single(p => p.Name == phase);

    /// <summary>"phase đó": phase duy nhất của scenario.</summary>
    public async Task<PhaseDetailDto> OnlyAsync() => Assert.Single(await AllAsync());

    public async Task<PhaseDetailDto> WithSessionAsync(string session) =>
        (await AllAsync()).Single(p => p.Sessions.Any(s => s.Name == session));

    public static SessionDraft NewSession(string? name, int? weekday = null, string? type = null,
        IReadOnlyList<SessionExerciseDraft>? exercises = null) =>
        new(null, name, type, null, null, null, weekday, exercises ?? []);

    /// <summary>Buổi đang có: giữ Id, chi tiết và dòng bài (dòng cũ giữ Id — Task 4), đặt vào <paramref name="weekday"/>.</summary>
    public static SessionDraft Draft(PhaseSessionDto s, int? weekday) =>
        new(s.Id, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, weekday,
            s.Exercises.OrderBy(e => e.Position)
                .Select(e => new SessionExerciseDraft(e.Id, e.ExerciseId, e.Sets, e.Reps, e.Rir, null, e.RestSeconds, e.Note))
                .ToList());

    public static IReadOnlyList<PhaseSessionDto> Ordered(PhaseDetailDto phase) => phase.Sessions.OrderBy(s => s.Position).ToList();

    public Task<HttpResponseMessage> TrySaveAsync(PhaseDetailDto phase, IReadOnlyList<SessionDraft> sessions,
        int? sessionsPerWeek = null) =>
        ctx.SendJsonAsync(HttpMethod.Put, $"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name,
            startDate = phase.StartDate,
            weeks = phase.Weeks,
            sessionsPerWeek = sessionsPerWeek ?? phase.SessionsPerWeek,
            goal = phase.Goal,
            scheduleNote = phase.ScheduleNote,
            sessions,
            version = phase.Version,
        }, coach.AdminToken);

    /// <summary>Lưu phase, giữ mọi buổi theo thứ tự, thứ của từng buổi do <paramref name="weekdayOf"/> quyết định.</summary>
    public Task<HttpResponseMessage> TryScheduleAsync(PhaseDetailDto phase, Func<PhaseSessionDto, int?> weekdayOf) =>
        TrySaveAsync(phase, Ordered(phase).Select(s => Draft(s, weekdayOf(s))).ToList());

    private async Task<HttpResponseMessage> SendGetAsync(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coach.AdminToken);
        return await ctx.Client().SendAsync(request);
    }
}
```

`backend/tests/Coaching.Acceptance/Steps/PhaseSessionSteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class PhaseSessionSteps(AcceptanceContext ctx, PhaseSessionApi sessions, StudentApi coach, ExerciseApi exercises)
{
    private const string W = PhaseSessionApi.WeekdayPattern;
    private const string QuotedList = @"(""[^""]+""(?:, ""[^""]+"")*)";

    private PhaseDetailDto? _viewed;

    // ---------- Given ----------

    // @BR-f05a-phase-buoi-tap-013
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" dài (\d+) tuần$")]
    public Task PhaseOfWeeks(string student, string phase, int weeks) => sessions.CreateDraftAsync(student, phase, weeks);

    // @BR-f05a-phase-buoi-tap-013
    [Given(@"^lịch tuần của phase đó có buổi ""([^""]*)"" " + W + @" và buổi ""([^""]*)"" " + W + "$")]
    public async Task TemplateHasTwo(string first, string firstDay, string second, string secondDay)
    {
        var phase = await sessions.OnlyAsync();
        await SaveOkAsync(phase, [
            PhaseSessionApi.NewSession(first, PhaseSessionApi.Weekday(firstDay)),
            PhaseSessionApi.NewSession(second, PhaseSessionApi.Weekday(secondDay)),
        ]);
    }

    // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 (Task 4 dùng lại): buổi chưa xếp ngày, chưa có bài
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)""$")]
    public Task PhaseWithSession(string student, string phase, string session) =>
        sessions.CreateDraftAsync(student, phase, sessions: [PhaseSessionApi.NewSession(session)]);

    // @BR-f05a-phase-buoi-tap-014
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)"" và buổi ""([^""]*)""$")]
    public Task PhaseWithTwoSessions(string student, string phase, string first, string second) =>
        sessions.CreateDraftAsync(student, phase,
            sessions: [PhaseSessionApi.NewSession(first), PhaseSessionApi.NewSession(second)]);

    // @BR-f05a-phase-buoi-tap-015
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)"" vào " + W + "$")]
    public Task PhaseWithScheduledSession(string student, string phase, string session, string day) =>
        sessions.CreateDraftAsync(student, phase,
            sessions: [PhaseSessionApi.NewSession(session, PhaseSessionApi.Weekday(day))]);

    // @BR-f05a-phase-buoi-tap-016
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" (\d+) buổi mỗi tuần với các buổi " + QuotedList + "$")]
    public Task PhaseWithSessions(string student, string phase, int sessionsPerWeek, string list) =>
        sessions.CreateDraftAsync(student, phase, sessionsPerWeek: sessionsPerWeek,
            sessions: StepText.Quoted(list).Select(name => PhaseSessionApi.NewSession(name)).ToList());

    // @BR-f05a-phase-buoi-tap-019: n bài lấy từ thư viện (Task 3 bỏ qua dòng bài; từ Task 4 lưu thật với liều mặc định)
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)"" vào " + W + @" có (\d+) bài$")]
    public async Task PhaseWithScheduledSessionAndExercises(string student, string phase, string session, string day, int count)
    {
        var rows = new List<SessionExerciseDraft>();
        for (var i = 1; i <= count; i++)
        {
            var exercise = await exercises.CreateOkAsync($"{session} bài {i}", "Đùi trước", "Machine");
            rows.Add(new SessionExerciseDraft(null, exercise.Id, null, null, null, null, null, null));
        }
        await sessions.CreateDraftAsync(student, phase,
            sessions: [PhaseSessionApi.NewSession(session, PhaseSessionApi.Weekday(day), exercises: rows)]);
    }

    // ---------- When ----------

    // @BR-f05a-phase-buoi-tap-012
    [When(@"^coach đặt số buổi mỗi tuần của phase đó là (-?\d+)$")]
    public async Task SetSessionsPerWeek(int sessionsPerWeek)
    {
        var phase = await sessions.OnlyAsync();
        await sessions.TrySaveAsync(phase,
            PhaseSessionApi.Ordered(phase).Select(s => PhaseSessionApi.Draft(s, s.Weekday)).ToList(), sessionsPerWeek);
    }

    // @BR-f05a-phase-buoi-tap-013: xem phase (thông tin tuần + lịch tuần mẫu)
    [When(@"^coach xem lịch tập (\d+) tuần của phase ""([^""]*)""$")]
    public async Task ViewWeeks(int weeks, string phase)
    {
        _viewed = await sessions.NamedAsync(phase);
        Assert.Equal(weeks, _viewed.WeekRanges.Count);
    }

    // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015: như web — ô thứ mới nhận buổi, ô cũ của buổi thành ngày nghỉ,
    // buổi đang ở ô mới (nếu có) thành chưa xếp ngày
    [When(@"^coach xếp buổi ""([^""]*)"" (?:vào|sang) " + W + "$")]
    public async Task Move(string session, string day)
    {
        var weekday = PhaseSessionApi.Weekday(day);
        var phase = await sessions.WithSessionAsync(session);
        await sessions.TryScheduleAsync(phase, s => s.Name == session ? weekday : s.Weekday == weekday ? null : s.Weekday);
    }

    // @BR-f05a-phase-buoi-tap-014
    [When(@"^coach lưu lịch tuần có cả ""([^""]*)"" và ""([^""]*)"" vào " + W + "$")]
    public async Task SaveTwoOnOneDay(string first, string second, string day)
    {
        var weekday = PhaseSessionApi.Weekday(day);
        var phase = await sessions.WithSessionAsync(first);
        await sessions.TryScheduleAsync(phase, s => s.Name == first || s.Name == second ? weekday : s.Weekday);
    }

    // @BR-f05a-phase-buoi-tap-015: cùng buổi (cùng Id) gửi hai lần, mỗi lần một thứ
    [When(@"^coach lưu lịch tuần có buổi ""([^""]*)"" vào cả " + W + " và " + W + "$")]
    public async Task SaveOneOnTwoDays(string session, string firstDay, string secondDay)
    {
        var phase = await sessions.WithSessionAsync(session);
        var target = phase.Sessions.Single(s => s.Name == session);
        await sessions.TrySaveAsync(phase, [
            PhaseSessionApi.Draft(target, PhaseSessionApi.Weekday(firstDay)),
            PhaseSessionApi.Draft(target, PhaseSessionApi.Weekday(secondDay)),
            .. PhaseSessionApi.Ordered(phase).Where(s => s.Id != target.Id).Select(s => PhaseSessionApi.Draft(s, s.Weekday)),
        ]);
    }

    // @BR-f05a-phase-buoi-tap-016: các buổi được nêu xếp lần lượt thứ Hai, thứ Ba, …; buổi còn lại chưa xếp ngày
    [When(@"^coach lưu lịch tuần chỉ xếp " + QuotedList + "$")]
    public async Task ScheduleOnly(string list)
    {
        var names = StepText.Quoted(list).ToList();
        var phase = await sessions.WithSessionAsync(names[0]);
        await sessions.TryScheduleAsync(phase, s => names.IndexOf(s.Name) is var i && i >= 0 ? i : (int?)null);
    }

    // @BR-f05a-phase-buoi-tap-016
    [When(@"^coach thêm buổi ""([^""]*)"" chưa có bài vào phase đó$")]
    public Task AddEmptySession(string session) => AppendAsync(PhaseSessionApi.NewSession(session));

    // @BR-f05a-phase-buoi-tap-017
    [When(@"^coach thêm buổi ""([^""]*)"" vào phase đó$")]
    public Task AddSession(string session) => AppendAsync(PhaseSessionApi.NewSession(session));

    // @BR-f05a-phase-buoi-tap-017
    [When(@"^coach thêm một buổi không có tên vào phase đó$")]
    public Task AddUnnamedSession() => AppendAsync(PhaseSessionApi.NewSession(null));

    // @BR-f05a-phase-buoi-tap-018
    [When(@"^coach thêm buổi ""([^""]*)"" kiểu ""([^""]*)"" vào phase đó$")]
    public Task AddTypedSession(string session, string type) => AppendAsync(PhaseSessionApi.NewSession(session, type: type));

    // @BR-f05a-phase-buoi-tap-019: lưu phase không còn buổi đó
    [When(@"^coach xoá buổi ""([^""]*)""$")]
    public async Task RemoveSession(string session)
    {
        var phase = await sessions.WithSessionAsync(session);
        await sessions.TrySaveAsync(phase, PhaseSessionApi.Ordered(phase)
            .Where(s => s.Name != session)
            .Select(s => PhaseSessionApi.Draft(s, s.Weekday))
            .ToList());
    }

    // ---------- Then ----------

    // @BR-f05a-phase-buoi-tap-012
    [Then(@"^phase ""([^""]*)"" có (\d+) buổi mỗi tuần$")]
    public async Task HasSessionsPerWeek(string phase, int sessionsPerWeek)
    {
        AssertSaved();
        Assert.Equal(sessionsPerWeek, (await sessions.NamedAsync(phase)).SessionsPerWeek);
    }

    // @BR-f05a-phase-buoi-tap-012
    [Then("phase không được lưu vì số buổi mỗi tuần phải từ 1 đến 7")]
    public Task RejectedSessionsPerWeek() =>
        coach.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.sessions_per_week_out_of_range");

    // @BR-f05a-phase-buoi-tap-013: mỗi tuần của phase (7 ngày từ ngày bắt đầu + 7×(n−1)) có đúng buổi đó vào đúng thứ đó
    [Then(@"^tuần nào cũng có ""([^""]*)"" vào " + W + @" và ""([^""]*)"" vào " + W + "$")]
    public void EveryWeekHas(string first, string firstDay, string second, string secondDay)
    {
        var phase = _viewed ?? throw new InvalidOperationException("Chưa có bước \"coach xem lịch tập …\".");
        foreach (var week in phase.WeekRanges)
        {
            Assert.Equal(first, SessionOn(phase, week, PhaseSessionApi.Weekday(firstDay)));
            Assert.Equal(second, SessionOn(phase, week, PhaseSessionApi.Weekday(secondDay)));
        }
    }

    // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015
    [Then(@"^" + W + @" của phase ""([^""]*)"" là buổi ""([^""]*)""$")]
    public async Task DayHasSession(string day, string phase, string session)
    {
        AssertSaved();
        var weekday = PhaseSessionApi.Weekday(day);
        Assert.Equal(session, (await sessions.NamedAsync(phase)).Sessions.Single(s => s.Weekday == weekday).Name);
    }

    // @BR-f05a-phase-buoi-tap-015 @BR-f05a-phase-buoi-tap-019
    [Then(@"^" + W + @" của phase ""([^""]*)"" là ngày nghỉ$")]
    public async Task DayIsOff(string day, string phase)
    {
        var weekday = PhaseSessionApi.Weekday(day);
        Assert.DoesNotContain((await sessions.NamedAsync(phase)).Sessions, s => s.Weekday == weekday);
    }

    // @BR-f05a-phase-buoi-tap-014
    [Then("phase không được lưu vì mỗi thứ chỉ có một buổi")]
    public Task RejectedWeekdayTaken() => coach.AssertErrorAsync(HttpStatusCode.BadRequest, "session.weekday_taken");

    // @BR-f05a-phase-buoi-tap-015
    [Then("phase không được lưu vì mỗi buổi chỉ xếp vào một thứ")]
    public Task RejectedDuplicate() => coach.AssertErrorAsync(HttpStatusCode.BadRequest, "session.duplicate");

    // @BR-f05a-phase-buoi-tap-017
    [Then("phase không được lưu vì thiếu tên buổi")]
    public Task RejectedNoName() => coach.AssertErrorAsync(HttpStatusCode.BadRequest, "session.name_required");

    // @BR-f05a-phase-buoi-tap-016
    [Then(@"^phase ""([^""]*)"" được lưu$")]
    public async Task Saved(string phase)
    {
        AssertSaved();
        Assert.Equal(phase, (await sessions.NamedAsync(phase)).Name);
    }

    // @BR-f05a-phase-buoi-tap-016
    [Then(@"^buổi ""([^""]*)"" là buổi chưa xếp ngày$")]
    public async Task IsUnscheduled(string session) =>
        Assert.Null((await sessions.WithSessionAsync(session)).Sessions.Single(s => s.Name == session).Weekday);

    // @BR-f05a-phase-buoi-tap-016
    [Then(@"^phase ""([^""]*)"" được lưu với buổi ""([^""]*)"" chưa có bài$")]
    public async Task SavedWithEmptySession(string phase, string session)
    {
        AssertSaved();
        Assert.Empty((await sessions.NamedAsync(phase)).Sessions.Single(s => s.Name == session).Exercises);
    }

    // @BR-f05a-phase-buoi-tap-017
    [Then(@"^phase ""([^""]*)"" có buổi ""([^""]*)""$")]
    public async Task HasSession(string phase, string session)
    {
        AssertSaved();
        Assert.Contains((await sessions.NamedAsync(phase)).Sessions, s => s.Name == session);
    }

    // @BR-f05a-phase-buoi-tap-018
    [Then(@"^buổi ""([^""]*)"" có kiểu ""([^""]*)""$")]
    public async Task HasType(string session, string type)
    {
        AssertSaved();
        Assert.Equal(type, (await sessions.WithSessionAsync(session)).Sessions.Single(s => s.Name == session).Type);
    }

    // @BR-f05a-phase-buoi-tap-019
    [Then(@"^phase ""([^""]*)"" không còn buổi ""([^""]*)""$")]
    public async Task HasNoSession(string phase, string session)
    {
        AssertSaved();
        Assert.DoesNotContain((await sessions.NamedAsync(phase)).Sessions, s => s.Name == session);
    }

    // ---------- helpers ----------

    private async Task AppendAsync(SessionDraft draft)
    {
        var phase = await sessions.OnlyAsync();
        await sessions.TrySaveAsync(phase,
            [.. PhaseSessionApi.Ordered(phase).Select(s => PhaseSessionApi.Draft(s, s.Weekday)), draft]);
    }

    private async Task SaveOkAsync(PhaseDetailDto phase, IReadOnlyList<SessionDraft> drafts)
    {
        var response = await sessions.TrySaveAsync(phase, drafts);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private void AssertSaved() => Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);

    private static string? SessionOn(PhaseDetailDto phase, WeekRangeDto week, int weekday)
    {
        var day = Enumerable.Range(0, 7).Select(week.Start.AddDays).Single(d => PhaseSession.WeekdayOf(d) == weekday);
        Assert.InRange(day, week.Start, week.End);
        return phase.Sessions.SingleOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(day))?.Name;
    }
}
```

- [x] **Step 13: Chạy acceptance — kỳ vọng PASS cho phần Task 3**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05a-phase-buoi-tap-012|Category=BR-f05a-phase-buoi-tap-013|Category=BR-f05a-phase-buoi-tap-014|Category=BR-f05a-phase-buoi-tap-015|Category=BR-f05a-phase-buoi-tap-016|Category=BR-f05a-phase-buoi-tap-017|Category=BR-f05a-phase-buoi-tap-018|Category=BR-f05a-phase-buoi-tap-019)&Category!=web&Category!=manual"`
Expected: 13 scenario/example `Passed` (BR-012 ×3 — "Số buổi mỗi tuần hợp lệ được lưu" + outline 0, 8; BR-013 ×1; BR-014 ×2; BR-015 ×1 "Một buổi ở hai thứ thì không được lưu"; BR-016 ×2; BR-017 ×2; BR-018 ×1; BR-019 ×1), `Failed: 0`, không step `No matching step definition found` / `Ambiguous`.

Run (scenario `@web` BR-015 chạy cả lane Reqnroll): `cd backend && dotnet test tests/Coaching.Acceptance --filter "Category=BR-f05a-phase-buoi-tap-015"`
Expected: 2 `Passed` ("Chuyển buổi sang thứ khác", "Một buổi ở hai thứ thì không được lưu").

- [x] **Step 14: Verify tổng backend**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: Build thành công (0 warning). Mọi test `Passed` trừ đúng 17 scenario `@api` của `phase-buoi-tap.feature` fail `No matching step definition found` (interim rule — trước Task 3 là 30, Task 3 bind 13): BR-020 ×2, BR-021 ×1, BR-022 ×1, BR-023 ×1, BR-024 ×2, BR-025 ×1, BR-027 ×1, BR-028 ×1, BR-032 ×2, BR-034 ×3 (Task 4); BR-033 ×2 (Task 5). Không lỗi khác (không `Ambiguous step definitions`).

- [x] **Step 15: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/PhaseSession.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseSessionConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/src/Coaching.Infrastructure/Persistence/WeekdaySlots.cs backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseSessionTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSessionRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSessionApiTests.cs backend/tests/Coaching.Acceptance/Support/PhaseSessionApi.cs backend/tests/Coaching.Acceptance/Steps/PhaseSessionSteps.cs
git commit -F - <<'EOF'
feat(plans): buổi tập và lịch tuần mẫu của phase nháp (F05a Task 3)

Phase.ReplaceSessions thay trọn danh sách buổi (tên, kiểu, nhóm cơ, thời lượng,
ghi chú, thứ); mỗi thứ tối đa một buổi, mỗi buổi tối đa một thứ; bỏ buổi thì xoá
buổi và thứ thành ngày nghỉ. Lưu hai lượt để đổi chỗ thứ giữa các buổi không đụng
chỉ mục (PhaseId, Weekday). BR-f05a-phase-buoi-tap-012…019, ADR-f05a-phase-buoi-tap-002.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
```

---

---

### Task 4: Bài trong buổi — liều giáo án, RIR↔RPE, bản chụp, liều mặc định

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/PlanDose.cs`, `backend/src/Coaching.Domain/Plans/ExerciseSnapshot.cs`, `backend/src/Coaching.Domain/Plans/SessionExercise.cs`
- Modify: `backend/src/Coaching.Domain/Plans/PhaseSession.cs` (Task 3 — thêm `Exercises`, `ReplaceExercises`), `backend/src/Coaching.Domain/Plans/Phase.cs` (Task 3 — `ReplaceSessions` 3 tham số)
- Modify: `backend/src/Coaching.Domain/Exercises/IExerciseRepository.cs` + `backend/src/Coaching.Infrastructure/Persistence/Repositories/ExerciseRepository.cs` (`ListByIdsAsync`)
- Create: `backend/src/Coaching.Application/Plans/PlanExerciseLibrary.cs`, `backend/src/Coaching.Application/Plans/SessionExerciseMapping.cs`, `backend/src/Coaching.Application/Plans/PhaseExerciseDefaultsDto.cs`, `backend/src/Coaching.Application/Plans/Queries/GetPhaseExerciseDefaults.cs`
- Modify: `backend/src/Coaching.Application/Plans/PhaseDtos.cs` (Task 1/3 — map `Exercises`), `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` (Task 2/3 — nối thư viện), `backend/src/Coaching.Application/DependencyInjection.cs`
- Create: `backend/src/Coaching.Infrastructure/Persistence/Configurations/SessionExerciseConfiguration.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` (Task 1 — `ThenInclude(s => s.Exercises)`)
- Create: `backend/src/Coaching.Api/Controllers/Admin/PhaseExerciseDefaultsController.cs`
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PlanDoseTests.cs`, `backend/tests/Coaching.Domain.Tests/Plans/SessionExerciseTests.cs` (mới)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Plans/SessionExerciseRequests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/SessionExerciseApiTests.cs` (mới)
- Acceptance: Create `backend/tests/Coaching.Acceptance/Support/PlanExerciseApi.cs`, `backend/tests/Coaching.Acceptance/Steps/SessionExerciseSteps.cs`
- Living docs bind: mọi scenario `@api` của Rule `@BR-f05a-phase-buoi-tap-020`, `021`, `022`, `023`, `024`, `025`, `027`, `028`, `032`, `034` (Rule `026` chỉ có scenario `@web` — Task 9; ở đây kiểm bằng Domain + integration test). KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes (giả định đúng tên/chữ ký skeleton — Task 1–3):
  - Domain `Coaching.Domain.Plans`: `Phase.CreateDraft(Guid programId, Guid coachId, Guid studentId, PhaseInfo info)`, `Phase.Sessions` (`IReadOnlyList<PhaseSession>`), `PhaseInfo(Name, StartDate, Weeks, SessionsPerWeek, Goal, ScheduleNote)`, `PhaseSession` (`Entity<Guid>`, `Position`, `Name`, …), `SessionDraft(Guid? Id, string? Name, string? Type, string? MuscleGroups, int? DurationMinutes, string? Note, int? Weekday, IReadOnlyList<SessionExerciseDraft> Exercises)`, `SessionExerciseDraft(Guid? Id, Guid ExerciseId, int? Sets, string? Reps, string? Rir, string? Rpe, int? RestSeconds, string? Note)`.
  - **Giả định A (Task 3):** Task 3 giao `public void ReplaceSessions(IReadOnlyList<SessionDraft> sessions)` chỉ dựng buổi (bỏ qua `SessionDraft.Exercises`, vì `SessionExercise`/`ExerciseSnapshot`/`PlanDose` là của Task 4), đặt `PhaseSession.Position` theo thứ tự danh sách gửi lên (buổi thứ i của danh sách ↔ buổi có Position nhỏ thứ i), khớp buổi cũ theo `SessionDraft.Id`. Task 4 đổi tên method đó thành `private void ApplySessions(...)` (thân giữ nguyên) và thêm chữ ký 3 tham số đúng skeleton.
  - **Giả định B (Task 1):** bảng `SessionExercises` đã có từ Liquibase v0.7.0 (cột `Id, SessionId, Position int, ExerciseId, Name, MuscleGroup, Equipment, VideoUrl, Sets tinyint, Reps nvarchar(10), Rir nvarchar(5), RestSeconds smallint, Note`), FK `ExerciseId → Exercises` NO ACTION, nhưng Task 1 **chưa** map entity `SessionExercise` (class của Task 4) — Task 4 tạo `SessionExerciseConfiguration`. `PhaseSession` là entity thường (có `PhaseSessionConfiguration` riêng, không `OwnsMany`).
  - Application `Coaching.Application.Plans`: `PhaseDetailDto`, `PhaseSessionDto`, `SessionExerciseDto` (record của Task 1/3, đúng field skeleton), `PhaseListItemDto`; `PhaseSessionDto` được dựng trong `PhaseDtos.cs` với đối số `Exercises` tạm là danh sách rỗng. `Coaching.Application.Plans.Commands.SavePhaseHandler` có biến `coach` (từ `CurrentCoach`), tham số `ct`, và dòng `phase.ReplaceSessions(command.Sessions);` trong nhánh `command.Sessions is not null`.
  - Infrastructure: `PhaseRepository` (Task 1) nạp phase bằng `.Include(p => p.Sessions)`.
  - Api: `POST /api/admin/students/{studentId}/phases` (201 `PhaseDetailDto`), `GET/PUT /api/admin/phases/{id}`, `GET /api/admin/students/{studentId}/phases`; PUT nhận thân `{ name, startDate, weeks, sessionsPerWeek, goal, scheduleNote, sessions, version }`.
  - Acceptance: step Task 3 `học viên "…" có phase nháp "…" với buổi "…"` tạo học viên qua `StudentApi` (nên `StudentApi.Ids` có học viên) và phase qua API; có sẵn F03 `ExerciseApi`, `ExerciseListSteps.HasHidden` (`thư viện có bài "…" đang ẩn`), `StudentApi.EnsureAsync/AssertErrorAsync`, `StepText.Quoted`, `DoseText.ParseRange`; integration `ExerciseRequests.CreateAsync/UpdateAsync/GetAsync/NewCoachAsync/StudentClientAsync/UniqueName`, `StudentRequests.CreateAsync/ErrorCodeAsync`.
  - Không dùng `PhaseErrors.ExerciseUnavailable`: Domain ném `DomainException("plan.exercise_unavailable", …)` → 400 qua `GlobalExceptionHandler` (cùng mã với skeleton).
- Produces:
  - Domain: `PlanDose` (record, `SetsAllowed`, `RepsAllowed`, `RirAllowed`, `RestAllowed`, `Default`, `Rpe`, `RpeFromRir`, `Create`, `FromLibrary`), `ExerciseSnapshot(Name, MuscleGroup, Equipment, VideoUrl)`, `SessionExercise : Entity<Guid>` (`Position`, `ExerciseId`, `Snapshot`, `Dose`, `Note`, `NoteMaxLength = 500`), `PhaseSession.Exercises`, `Phase.ReplaceSessions(IReadOnlyList<SessionDraft>, Func<Guid, ExerciseSnapshot?>, Func<Guid, PlanDose>)` (+ overload 1 tham số = không có thư viện), `IExerciseRepository.ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, ct)`.
  - Application: `PlanExerciseLibrary` (`LoadAsync`, `ExerciseIdsOf`, `SnapshotFor`, `DefaultDoseFor`), `PhaseExerciseDefaultsDto`, `GetPhaseExerciseDefaultsHandler.HandleAsync(Guid exerciseId, ct)` → `Result<PhaseExerciseDefaultsDto>`; `SavePhaseHandler` lưu dòng bài.
  - Api: `GET /api/admin/phase-exercise-defaults/{exerciseId}` → 200 | 404 `exercise.not_found` | 403 (học viên).
  - Mã lỗi 400 (DomainException): `plan.sets_invalid`, `plan.reps_invalid`, `plan.rir_invalid`, `plan.rpe_mismatch`, `plan.rest_invalid`, `plan.note_too_long`, `plan.exercise_unavailable`.
  - Acceptance: `PlanExerciseApi` (Task 5 dùng lại), step `học viên "…" có phase nháp "…" với bài "…" trong buổi "…"` (Task 5 dùng lại).

**Owns:** `@BR-f05a-phase-buoi-tap-020`, `@BR-f05a-phase-buoi-tap-021`, `@BR-f05a-phase-buoi-tap-022`, `@BR-f05a-phase-buoi-tap-023`, `@BR-f05a-phase-buoi-tap-024`, `@BR-f05a-phase-buoi-tap-025`, `@BR-f05a-phase-buoi-tap-026`, `@BR-f05a-phase-buoi-tap-027`, `@BR-f05a-phase-buoi-tap-028`, `@BR-f05a-phase-buoi-tap-032`, `@BR-f05a-phase-buoi-tap-034` | `@ADR-f05a-phase-buoi-tap-004`, `@ADR-f05a-phase-buoi-tap-005`

Ghi chú bind step (đã soát `Steps/*.cs`: `ExerciseListSteps`, `ExerciseSteps`, `ExerciseDetailSteps`, `ExerciseVisibilitySteps` — mọi regex F03 đều neo `^…$`, nên `coach ẩn bài "…" trong thư viện` không khớp `^coach ẩn bài "([^"]*)"$`, `thư viện có bài "…" đang hiện` không khớp `^thư viện có bài "([^"]*)"$`; regex mới cũng neo `^…$`, không trùng mẫu của Task 1–3 vì khác đuôi "với bài … trong buổi", "có "…" n sets", "gồm …"):

| Step trong living doc | Binding |
|---|---|
| `thư viện có bài "Hack Squat" đang hiện` | **mới** `SessionExerciseSteps.LibraryHasVisible` |
| `thư viện có bài "Hack Squat" đang ẩn` | có sẵn F03 `ExerciseListSteps.HasHidden` |
| `thư viện có bài "Leg Extension" với liều mặc định "…"` | **mới** `LibraryHasDose` |
| `học viên "…" có phase nháp "…" với buổi "Legs"` | Task 3 |
| `học viên "…" có phase nháp "…" với bài "…" trong buổi "…"` | **mới** `PhaseWithExercise` (dòng khởi đầu 4 sets, 6–8, RIR 2, 60 giây) |
| `… với buổi "Legs" có "Barbell Back Squat" 3 sets 6–8` | **mới** `PhaseWithDosedExercise` |
| `… với buổi "Push" gồm "…", "…", "…"` | **mới** `PhaseWithExercises` |
| `coach thêm bài "…" vào buổi "…"` / `coach thêm "…" 2 sets 10–12 vào buổi "…"` | **mới** `AddExercise` / `AddDosedExercise` |
| `coach lưu phase với "…" ở vị trí thứ 2 của buổi "…"` | **mới** `Move` |
| `coach đặt Sets/Reps/RIR/thời gian nghỉ của "…" là …`, `coach ghi chú "…" cho "…"` | **mới** `SetSets`/`SetReps`/`SetRir`/`SetRest`/`SetNote` |
| `coach sửa bài "…" trong thư viện thành tên "…" với link video mới`, `coach ẩn bài "…" trong thư viện` | **mới** `EditLibrary`, `HideInLibrary` |
| Then của BR-020, 021, 022, 023, 024, 025, 027, 028, 032, 034 | **mới** (bảng regex trong Step 12) |
| BR-033 (`coach xoá bài "…" khỏi thư viện`, `đó là phase duy nhất …`, …) | Task 5 |

- [x] **Step 1: Viết Domain test cho `PlanDose`**

`backend/tests/Coaching.Domain.Tests/Plans/PlanDoseTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PlanDoseTests
{
    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    private static PlanDose Create(int? sets = null, string? reps = null, string? rir = null, string? rpe = null,
        int? rest = null) => PlanDose.Create(sets, reps, rir, rpe, rest, PlanDose.Default);

    // @ADR-f05a-phase-buoi-tap-004: phần không gửi lấy từ liều dự phòng
    [Fact]
    public void ADR004_Missing_values_come_from_the_fallback() =>
        Assert.Equal(new PlanDose(4, "6-8", "2", 60), PlanDose.Create(null, null, null, null, null, new PlanDose(4, "6-8", "2", 60)));

    // @BR-f05a-phase-buoi-tap-023
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void BR023_Sets_from_the_list_are_kept(int sets) => Assert.Equal(sets, Create(sets: sets).Sets);

    // @BR-f05a-phase-buoi-tap-023: 7 sets → không lưu
    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void BR023_Sets_outside_the_list_are_rejected(int sets) =>
        Assert.Equal("plan.sets_invalid", ErrorOf(() => Create(sets: sets)));

    // @BR-f05a-phase-buoi-tap-024 @ADR-f05a-phase-buoi-tap-004: nhận "–" hoặc "-", lưu mã "-"
    [Theory]
    [InlineData("8–10", "8-10")]
    [InlineData("8-10", "8-10")]
    [InlineData("5–6", "5-6")]
    [InlineData("20–30", "20-30")]
    [InlineData("AMRAP", "AMRAP")]
    [InlineData("amrap", "AMRAP")]
    public void BR024_Reps_from_the_list_are_kept(string reps, string code) => Assert.Equal(code, Create(reps: reps).Reps);

    // @BR-f05a-phase-buoi-tap-024: 10–15 → không lưu
    [Theory]
    [InlineData("10–15")]
    [InlineData("10")]
    [InlineData("8-10-12")]
    public void BR024_Reps_outside_the_list_are_rejected(string reps) =>
        Assert.Equal("plan.reps_invalid", ErrorOf(() => Create(reps: reps)));

    // @BR-f05a-phase-buoi-tap-025
    [Theory]
    [InlineData("0", "0")]
    [InlineData("4", "4")]
    [InlineData("1–2", "1-2")]
    [InlineData("2-3", "2-3")]
    public void BR025_Rir_from_the_list_is_kept(string rir, string code) => Assert.Equal(code, Create(rir: rir).Rir);

    // @BR-f05a-phase-buoi-tap-025: RIR 5 → không lưu
    [Theory]
    [InlineData("5")]
    [InlineData("3-4")]
    [InlineData("-1")]
    public void BR025_Rir_outside_the_list_is_rejected(string rir) =>
        Assert.Equal("plan.rir_invalid", ErrorOf(() => Create(rir: rir)));

    // @BR-f05a-phase-buoi-tap-026: RPE = 10 − RIR cho từng đầu khoảng
    [Theory]
    [InlineData("2", "8")]
    [InlineData("1-2", "8-9")]
    [InlineData("0-1", "9-10")]
    [InlineData("0", "10")]
    [InlineData("4", "6")]
    [InlineData("2-3", "7-8")]
    public void BR026_Rpe_is_ten_minus_rir(string rir, string rpe) => Assert.Equal(rpe, Create(rir: rir).Rpe);

    // @BR-f05a-phase-buoi-tap-026: chỉ gửi RPE → RIR tự tính (RPE 9–10 → RIR 0–1)
    [Theory]
    [InlineData("9–10", "0-1")]
    [InlineData("8", "2")]
    [InlineData("7-8", "2-3")]
    public void BR026_Rpe_alone_is_converted_to_rir(string rpe, string rir) => Assert.Equal(rir, Create(rpe: rpe).Rir);

    // @BR-f05a-phase-buoi-tap-026
    [Fact]
    public void BR026_Rir_with_matching_rpe_is_accepted() => Assert.Equal("1-2", Create(rir: "1–2", rpe: "8–9").Rir);

    // @BR-f05a-phase-buoi-tap-026: RIR 2 cùng RPE 9 → không lưu
    [Fact]
    public void BR026_Rir_with_mismatched_rpe_is_rejected() =>
        Assert.Equal("plan.rpe_mismatch", ErrorOf(() => Create(rir: "2", rpe: "9")));

    // @BR-f05a-phase-buoi-tap-026: RPE ngoài danh sách → RIR suy ra không hợp lệ
    [Theory]
    [InlineData("5")]
    [InlineData("11")]
    [InlineData("x")]
    public void BR026_Rpe_outside_the_list_is_rejected(string rpe) =>
        Assert.Equal("plan.rir_invalid", ErrorOf(() => Create(rpe: rpe)));

    // @BR-f05a-phase-buoi-tap-027
    [Theory]
    [InlineData(45)]
    [InlineData(60)]
    [InlineData(90)]
    [InlineData(120)]
    [InlineData(150)]
    [InlineData(180)]
    [InlineData(240)]
    public void BR027_Rest_from_the_list_is_kept(int rest) => Assert.Equal(rest, Create(rest: rest).RestSeconds);

    // @BR-f05a-phase-buoi-tap-027: 100 giây → không lưu
    [Theory]
    [InlineData(100)]
    [InlineData(30)]
    [InlineData(300)]
    public void BR027_Rest_outside_the_list_is_rejected(int rest) =>
        Assert.Equal("plan.rest_invalid", ErrorOf(() => Create(rest: rest)));

    // @BR-f05a-phase-buoi-tap-034 ví dụ 1: 3 sets, 10–12, RIR 1–2, 90 giây → giữ nguyên
    [Fact]
    public void BR034_Library_dose_inside_the_lists_is_kept() =>
        Assert.Equal(new PlanDose(3, "10-12", "1-2", 90), PlanDose.FromLibrary(ExerciseDose.Create(3, 10, 12, 1, 2, 90)));

    // @BR-f05a-phase-buoi-tap-034 ví dụ 2: 8 sets, 10–15, RIR 1, 100 giây → 3 sets, 8–10, RIR 1, 120 giây
    [Fact]
    public void BR034_Library_values_outside_the_lists_fall_back_one_by_one() =>
        Assert.Equal(new PlanDose(3, "8-10", "1", 120), PlanDose.FromLibrary(ExerciseDose.Create(8, 10, 15, 1, 1, 100)));

    // @BR-f05a-phase-buoi-tap-034 ví dụ 3: chưa có liều → 3 sets, 8–10, RIR 1–2, 120 giây
    [Fact]
    public void BR034_Exercise_without_dose_gets_the_plan_default()
    {
        Assert.Equal(new PlanDose(3, "8-10", "1-2", 120), PlanDose.FromLibrary(ExerciseDose.Empty));
        Assert.Equal(PlanDose.Default, PlanDose.FromLibrary(null));
    }

    // @BR-f05a-phase-buoi-tap-034: reps đơn lẻ (10) không thuộc danh sách → mặc định; các giá trị khác giữ
    [Fact]
    public void BR034_Each_value_is_checked_separately() =>
        Assert.Equal(new PlanDose(5, "8-10", "2-3", 60), PlanDose.FromLibrary(ExerciseDose.Create(5, 10, 10, 2, 3, 60)));
}
```

- [x] **Step 2: Chạy test — kỳ vọng FAIL (chưa có `PlanDose`)**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans.PlanDoseTests"`
Expected: build FAIL — `error CS0246: The type or namespace name 'PlanDose' could not be found`.

- [x] **Step 3: Viết `PlanDose` và `ExerciseSnapshot`**

`backend/src/Coaching.Domain/Plans/PlanDose.cs`:
```csharp
using System.Globalization;
using Coaching.Domain.Common;
using Coaching.Domain.Exercises;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-004: liều của bài trong giáo án là bộ giá trị cố định. Mã dùng dấu "-" ("8-10", "1-2"); web hiển thị
/// "–". Chỉ lưu RIR; RPE luôn suy ra = 10 − RIR cho từng đầu khoảng (BR-f05a-phase-buoi-tap-026).
/// </summary>
public sealed record PlanDose(int Sets, string Reps, string Rir, int RestSeconds)
{
    // @BR-f05a-phase-buoi-tap-023
    public static readonly int[] SetsAllowed = { 1, 2, 3, 4, 5, 6 };

    // @BR-f05a-phase-buoi-tap-024
    public static readonly string[] RepsAllowed = { "5-6", "6-8", "8-10", "8-12", "10-12", "12-15", "15-20", "20-30", "AMRAP" };

    // @BR-f05a-phase-buoi-tap-025
    public static readonly string[] RirAllowed = { "0", "1", "2", "3", "4", "0-1", "1-2", "2-3" };

    // @BR-f05a-phase-buoi-tap-027
    public static readonly int[] RestAllowed = { 45, 60, 90, 120, 150, 180, 240 };

    // @BR-f05a-phase-buoi-tap-034: 3 sets, 8–10 reps, RIR 1–2, nghỉ 120 giây
    public static PlanDose Default => new(3, "8-10", "1-2", 120);

    // @BR-f05a-phase-buoi-tap-026
    public string Rpe => RpeFromRir(Rir);

    /// <summary>@BR-f05a-phase-buoi-tap-026: "2" → "8", "1-2" → "8-9" (mỗi đầu 10 − x, giữ thứ tự thấp–cao).</summary>
    public static string RpeFromRir(string rir) =>
        Flip(rir) ?? throw new ArgumentException($"RIR \"{rir}\" không hợp lệ.", nameof(rir));

    /// <summary>
    /// Liều từ thân request. Phần null lấy từ <paramref name="fallback"/> (dòng mới: liều mặc định — BR-f05a-phase-buoi-tap-034;
    /// dòng cũ: liều đang có). Nhận "–" hoặc "-"; gửi cả RIR lẫn RPE mà lệch → plan.rpe_mismatch; chỉ gửi RPE → đổi ra RIR.
    /// </summary>
    public static PlanDose Create(int? sets, string? reps, string? rir, string? rpe, int? rest, PlanDose fallback)
    {
        ArgumentNullException.ThrowIfNull(fallback);

        // @BR-f05a-phase-buoi-tap-023
        var setsValue = sets ?? fallback.Sets;
        if (!SetsAllowed.Contains(setsValue))
            throw new DomainException("plan.sets_invalid", "Sets phải là 1, 2, 3, 4, 5 hoặc 6.");

        // @BR-f05a-phase-buoi-tap-024
        var repsValue = Code(reps) ?? fallback.Reps;
        if (!RepsAllowed.Contains(repsValue))
            throw new DomainException("plan.reps_invalid",
                "Reps phải là 5–6, 6–8, 8–10, 8–12, 10–12, 12–15, 15–20, 20–30 hoặc AMRAP.");

        // @BR-f05a-phase-buoi-tap-025 @BR-f05a-phase-buoi-tap-026
        var rirValue = RirOf(Code(rir), Code(rpe)) ?? fallback.Rir;

        // @BR-f05a-phase-buoi-tap-027
        var restValue = rest ?? fallback.RestSeconds;
        if (!RestAllowed.Contains(restValue))
            throw new DomainException("plan.rest_invalid", "Thời gian nghỉ phải là 45, 60, 90, 120, 150, 180 hoặc 240 giây.");

        return new PlanDose(setsValue, repsValue, rirValue, restValue);
    }

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-034: lấy từng giá trị Sets/Reps/RIR/nghỉ của liều thư viện nếu thuộc danh sách giáo án
    /// (reps/RIR "a-b", hoặc "a" khi thấp = cao); giá trị còn lại lấy <see cref="Default"/>.
    /// </summary>
    public static PlanDose FromLibrary(ExerciseDose? libraryDose)
    {
        var fallback = Default;
        if (libraryDose is null)
            return fallback;

        var sets = libraryDose.Sets is { } s && SetsAllowed.Contains(s) ? s : fallback.Sets;
        var reps = RangeCode(libraryDose.RepsMin, libraryDose.RepsMax) is { } r && RepsAllowed.Contains(r) ? r : fallback.Reps;
        var rir = RangeCode(libraryDose.RirMin, libraryDose.RirMax) is { } i && RirAllowed.Contains(i) ? i : fallback.Rir;
        var rest = libraryDose.RestSeconds is { } t && RestAllowed.Contains(t) ? t : fallback.RestSeconds;
        return new PlanDose(sets, reps, rir, rest);
    }

    private static string? RirOf(string? rir, string? rpe)
    {
        if (rir is null && rpe is null)
            return null;

        if (rir is not null)
        {
            if (!RirAllowed.Contains(rir))
                throw new DomainException("plan.rir_invalid", "RIR phải là 0, 1, 2, 3, 4, 0–1, 1–2 hoặc 2–3.");
            if (rpe is not null && Flip(rpe) != rir)
                throw new DomainException("plan.rpe_mismatch", "RIR và RPE phải cộng lại bằng 10.");
            return rir;
        }

        var converted = Flip(rpe!);
        if (converted is null || !RirAllowed.Contains(converted))
            throw new DomainException("plan.rir_invalid", "RPE phải là 6, 7, 8, 9, 10, 7–8, 8–9 hoặc 9–10.");
        return converted;
    }

    /// <summary>Đổi RIR ↔ RPE: mỗi đầu thành 10 − x, sắp lại thấp–cao. Không đọc được (hoặc &gt; 10) → null.</summary>
    private static string? Flip(string code)
    {
        var parts = code.Split('-');
        if (parts.Length > 2)
            return null;

        var values = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value > 10)
                return null;
            values[i] = 10 - value;
        }

        if (values.Length == 1)
            return values[0].ToString(CultureInfo.InvariantCulture);
        var (low, high) = values[0] <= values[1] ? (values[0], values[1]) : (values[1], values[0]);
        return string.Create(CultureInfo.InvariantCulture, $"{low}-{high}");
    }

    /// <summary>Chuẩn hoá chữ người dùng gõ: bỏ khoảng trắng, "–" → "-", chữ in hoa. Trống → null.</summary>
    private static string? Code(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        return string.Concat(text.Where(c => !char.IsWhiteSpace(c))).Replace('–', '-').ToUpperInvariant();
    }

    private static string? RangeCode(int? min, int? max) => (min, max) switch
    {
        (null, null) => null,
        ({ } low, { } high) when low != high => string.Create(CultureInfo.InvariantCulture, $"{low}-{high}"),
        _ => (min ?? max)!.Value.ToString(CultureInfo.InvariantCulture),
    };
}
```

`backend/src/Coaching.Domain/Plans/ExerciseSnapshot.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @BR-f05a-phase-buoi-tap-032 @ADR-f05a-phase-buoi-tap-005: bản chụp bài thư viện lúc thêm vào buổi (tên, nhóm cơ, dụng cụ, link video).
/// Sửa/đổi tên/ẩn bài trong thư viện không đổi bản chụp.
/// </summary>
public sealed record ExerciseSnapshot(string Name, string MuscleGroup, string Equipment, string? VideoUrl);
```

- [x] **Step 4: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans.PlanDoseTests"`
Expected: `Passed!  - Failed: 0, Passed: 53`.

- [x] **Step 5: Viết Domain test cho dòng bài trong buổi (`Phase.ReplaceSessions` 3 tham số)**

`backend/tests/Coaching.Domain.Tests/Plans/SessionExerciseTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class SessionExerciseTests
{
    private static readonly Guid HackSquat = Guid.NewGuid();
    private static readonly Guid LegPress = Guid.NewGuid();
    private static readonly Guid HiddenExercise = Guid.NewGuid();

    private static readonly ExerciseSnapshot HackSquatShot =
        new("Hack Squat", "Đùi trước", "Machine", "https://www.youtube.com/watch?v=hack1");

    private static readonly ExerciseSnapshot LegPressShot = new("Leg Press", "Đùi trước", "Machine", null);

    private static readonly PlanDose HackSquatDefault = new(4, "6-8", "2", 150);

    // Thư viện giả: bài ẩn/không có/của coach khác → không có bản chụp
    private static ExerciseSnapshot? Library(Guid id) =>
        id == HackSquat ? HackSquatShot : id == LegPress ? LegPressShot : null;

    private static PlanDose LibraryDose(Guid id) => id == HackSquat ? HackSquatDefault : PlanDose.Default;

    private static Phase NewPhase() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));

    private static SessionExerciseDraft Row(Guid exerciseId, Guid? id = null, int? sets = null, string? reps = null,
        string? rir = null, int? rest = null, string? note = null) => new(id, exerciseId, sets, reps, rir, null, rest, note);

    private static SessionDraft Legs(Guid? id, params SessionExerciseDraft[] rows) =>
        new(id, "Legs", null, null, null, null, null, rows);

    private static PhaseSession LegsOf(Phase phase) => Assert.Single(phase.Sessions);

    private static List<SessionExercise> RowsOf(Phase phase) => LegsOf(phase).Exercises.OrderBy(e => e.Position).ToList();

    private static void Save(Phase phase, params SessionDraft[] sessions) => phase.ReplaceSessions(sessions, Library, LibraryDose);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f05a-phase-buoi-tap-020: dòng mới phải là bài đang không ẩn của coach; từ chối thì phase không đổi
    [Fact]
    public void BR020_New_row_needs_a_visible_library_exercise()
    {
        var phase = NewPhase();

        Assert.Equal("plan.exercise_unavailable", ErrorOf(() => Save(phase, Legs(null, Row(HiddenExercise)))));
        Assert.Empty(phase.Sessions);
    }

    // @BR-f05a-phase-buoi-tap-032 @ADR-f05a-phase-buoi-tap-005: dòng mới chụp bản từ thư viện
    [Fact]
    public void BR032_New_row_takes_a_snapshot_of_the_library_exercise()
    {
        var phase = NewPhase();

        Save(phase, Legs(null, Row(HackSquat)));

        var row = Assert.Single(RowsOf(phase));
        Assert.Equal(HackSquat, row.ExerciseId);
        Assert.Equal(HackSquatShot, row.Snapshot);
        Assert.NotEqual(Guid.Empty, row.Id);
    }

    // @BR-f05a-phase-buoi-tap-034: không gửi liều → liều mặc định của bài; gửi một phần → phần còn lại từ liều mặc định
    [Fact]
    public void BR034_New_row_without_dose_gets_the_library_default_value_by_value()
    {
        var phase = NewPhase();

        Save(phase, Legs(null, Row(HackSquat), Row(HackSquat, sets: 3), Row(LegPress)));

        var rows = RowsOf(phase);
        Assert.Equal(HackSquatDefault, rows[0].Dose);
        Assert.Equal(HackSquatDefault with { Sets = 3 }, rows[1].Dose);
        Assert.Equal(PlanDose.Default, rows[2].Dose);
    }

    // @BR-f05a-phase-buoi-tap-021: cùng bài hai lần, mỗi lần liều và ghi chú riêng
    [Fact]
    public void BR021_Same_exercise_appears_twice_with_its_own_dose_and_note()
    {
        var phase = NewPhase();

        Save(phase, Legs(null, Row(HackSquat, sets: 3, reps: "6–8"), Row(HackSquat, sets: 2, reps: "10–12", note: "Back-off")));

        var rows = RowsOf(phase);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(HackSquat, r.ExerciseId));
        Assert.Equal((3, "6-8"), (rows[0].Dose.Sets, rows[0].Dose.Reps));
        Assert.Null(rows[0].Note);
        Assert.Equal((2, "10-12"), (rows[1].Dose.Sets, rows[1].Dose.Reps));
        Assert.Equal("Back-off", rows[1].Note);
        Assert.NotEqual(rows[0].Id, rows[1].Id);
    }

    // @BR-f05a-phase-buoi-tap-022: thứ tự theo danh sách gửi lên; lưu lại theo thứ tự mới giữ Id dòng
    [Fact]
    public void BR022_Rows_keep_the_order_sent_and_can_be_reordered()
    {
        var phase = NewPhase();
        Save(phase, Legs(null, Row(HackSquat), Row(LegPress), Row(HackSquat, sets: 2)));
        var first = RowsOf(phase);
        var ids = first.Select(r => r.Id).ToArray();
        Assert.Equal(new[] { 1, 2, 3 }, first.Select(r => r.Position));

        Save(phase, Legs(LegsOf(phase).Id, Row(HackSquat, ids[2], sets: 2), Row(HackSquat, ids[0]), Row(LegPress, ids[1])));

        var reordered = RowsOf(phase);
        Assert.Equal(new[] { ids[2], ids[0], ids[1] }, reordered.Select(r => r.Id));
        Assert.Equal(new[] { 1, 2, 3 }, reordered.Select(r => r.Position));
    }

    // @BR-f05a-phase-buoi-tap-032: dòng cũ giữ bản chụp kể cả khi thư viện nay không trả bài (đã ẩn)
    [Fact]
    public void BR032_Existing_row_keeps_its_snapshot_even_if_the_library_hid_the_exercise()
    {
        var phase = NewPhase();
        Save(phase, Legs(null, Row(HackSquat)));
        var row = Assert.Single(RowsOf(phase));

        phase.ReplaceSessions([Legs(LegsOf(phase).Id, Row(HackSquat, row.Id, sets: 5))], _ => null, _ => PlanDose.Default);

        var kept = Assert.Single(RowsOf(phase));
        Assert.Same(row, kept);
        Assert.Equal(HackSquatShot, kept.Snapshot);
        Assert.Equal(5, kept.Dose.Sets);
    }

    // @BR-f05a-phase-buoi-tap-034: liều mặc định chỉ cho dòng mới — dòng cũ không gửi liều thì giữ liều đang có
    [Fact]
    public void BR034_Existing_row_without_dose_keeps_its_current_dose()
    {
        var phase = NewPhase();
        Save(phase, Legs(null, Row(HackSquat, sets: 5, reps: "12–15", rir: "0", rest: 45)));
        var row = Assert.Single(RowsOf(phase));

        Save(phase, Legs(LegsOf(phase).Id, Row(HackSquat, row.Id)));

        Assert.Equal(new PlanDose(5, "12-15", "0", 45), Assert.Single(RowsOf(phase)).Dose);
    }

    // @BR-f05a-phase-buoi-tap-028: không bắt buộc, bỏ khoảng trắng đầu/cuối, tối đa 500 ký tự
    [Fact]
    public void BR028_Note_is_optional_trimmed_and_up_to_500_characters()
    {
        var phase = NewPhase();
        var longest = new string('x', 500);

        Save(phase, Legs(null, Row(HackSquat, note: "  Ghế dốc lên 30°  "), Row(HackSquat, note: "   "), Row(HackSquat, note: longest)));

        Assert.Equal(new[] { "Ghế dốc lên 30°", null, longest }, RowsOf(phase).Select(r => r.Note));
    }

    // @BR-f05a-phase-buoi-tap-028: 501 ký tự → không lưu
    [Fact]
    public void BR028_Note_longer_than_500_characters_is_rejected()
    {
        var phase = NewPhase();

        Assert.Equal("plan.note_too_long", ErrorOf(() => Save(phase, Legs(null, Row(HackSquat, note: new string('x', 501))))));
    }

    // @ADR-f05a-phase-buoi-tap-005: Id dòng không thuộc buổi đó, hoặc đổi sang bài khác → dòng mới, chụp bản từ thư viện
    [Fact]
    public void ADR005_Row_id_not_in_the_session_or_with_another_exercise_is_a_new_row()
    {
        var phase = NewPhase();
        Save(phase, Legs(null, Row(HackSquat)));
        var row = Assert.Single(RowsOf(phase));
        var stranger = Guid.NewGuid();

        Save(phase, Legs(LegsOf(phase).Id, Row(LegPress, row.Id), Row(HackSquat, stranger)));

        var rows = RowsOf(phase);
        Assert.Equal(new[] { LegPress, HackSquat }, rows.Select(r => r.ExerciseId));
        Assert.DoesNotContain(rows, r => r.Id == row.Id || r.Id == stranger);
        Assert.Equal(LegPressShot, rows[0].Snapshot);
    }

    // @BR-f05a-phase-buoi-tap-023: một dòng sai → cả lần lưu bị từ chối, dòng cũ giữ nguyên
    [Fact]
    public void BR023_Invalid_row_rejects_the_whole_save_and_changes_nothing()
    {
        var phase = NewPhase();
        Save(phase, Legs(null, Row(HackSquat, sets: 3)));
        var row = Assert.Single(RowsOf(phase));
        var legsId = LegsOf(phase).Id;

        Assert.Equal("plan.sets_invalid",
            ErrorOf(() => Save(phase, Legs(legsId, Row(HackSquat, row.Id, sets: 4), Row(LegPress, sets: 7)))));

        Assert.Equal(3, Assert.Single(RowsOf(phase)).Dose.Sets);
    }
}
```

- [x] **Step 6: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans.SessionExerciseTests"`
Expected: build FAIL — `error CS0246: The type or namespace name 'SessionExercise' could not be found` và `error CS1501: No overload for method 'ReplaceSessions' takes 3 arguments`.

- [x] **Step 7: Viết `SessionExercise`, mở rộng `PhaseSession` và `Phase`**

`backend/src/Coaching.Domain/Plans/SessionExercise.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Một dòng bài trong buổi. @BR-f05a-phase-buoi-tap-032 @ADR-f05a-phase-buoi-tap-005: giữ ExerciseId gốc + bản chụp bài lúc thêm,
/// không tham chiếu sống tới thư viện. @BR-f05a-phase-buoi-tap-021: cùng bài được lặp trong buổi, mỗi dòng liều/ghi chú riêng.
/// </summary>
public sealed class SessionExercise : Entity<Guid>
{
    public const int NoteMaxLength = 500;

    /// <summary>@BR-f05a-phase-buoi-tap-022: vị trí 1..n trong buổi.</summary>
    public int Position { get; private set; }

    public Guid ExerciseId { get; private set; }

    public ExerciseSnapshot Snapshot { get; private set; } = default!;

    public PlanDose Dose { get; private set; } = default!;

    public string? Note { get; private set; }

    private SessionExercise() { }

    private SessionExercise(Guid id) : base(id) { }

    /// <summary>
    /// Kiểm một dòng gửi lên, chưa ghi gì (Phase kiểm hết mọi dòng rồi mới đổi). Dòng cũ = Id thuộc chính buổi đó, cùng bài, chưa
    /// được dòng khác của lần lưu dùng → giữ bản chụp, liều thiếu lấy liều đang có. Còn lại là dòng mới.
    /// </summary>
    internal static Pending Check(SessionExerciseDraft draft, IReadOnlyDictionary<Guid, SessionExercise> current,
        ISet<Guid> claimed, Func<Guid, ExerciseSnapshot?> snapshotFor, Func<Guid, PlanDose> defaultDoseFor)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var note = CleanNote(draft.Note);

        if (draft.Id is { } id && current.TryGetValue(id, out var existing) && existing.ExerciseId == draft.ExerciseId
            && claimed.Add(id))
            return new Pending(existing, existing.ExerciseId, existing.Snapshot,
                PlanDose.Create(draft.Sets, draft.Reps, draft.Rir, draft.Rpe, draft.RestSeconds, existing.Dose), note);

        // @BR-f05a-phase-buoi-tap-020: bài ẩn / không có / của coach khác → thư viện không trả bản chụp
        var snapshot = snapshotFor(draft.ExerciseId)
            ?? throw new DomainException("plan.exercise_unavailable", "Bài tập không có trong thư viện hoặc đang ẩn.");

        // @BR-f05a-phase-buoi-tap-034: phần liều không gửi lấy từ liều mặc định của bài
        var dose = PlanDose.Create(draft.Sets, draft.Reps, draft.Rir, draft.Rpe, draft.RestSeconds,
            defaultDoseFor(draft.ExerciseId));
        return new Pending(null, draft.ExerciseId, snapshot, dose, note);
    }

    // @BR-f05a-phase-buoi-tap-028: không bắt buộc, ≤ 500 ký tự sau trim
    private static string? CleanNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
            return null;
        var trimmed = note.Trim();
        if (trimmed.Length > NoteMaxLength)
            throw new DomainException("plan.note_too_long", $"Ghi chú của bài tối đa {NoteMaxLength} ký tự.");
        return trimmed;
    }

    /// <summary>Dòng đã kiểm hợp lệ, chờ ghi vào buổi.</summary>
    internal sealed record Pending(SessionExercise? Existing, Guid ExerciseId, ExerciseSnapshot Snapshot, PlanDose Dose, string? Note)
    {
        public SessionExercise Apply(int position)
        {
            var row = Existing ?? new SessionExercise(Guid.CreateVersion7()) { ExerciseId = ExerciseId, Snapshot = Snapshot };
            row.Position = position;
            row.Dose = Dose;
            row.Note = Note;
            return row;
        }
    }
}
```

`backend/src/Coaching.Domain/Plans/PhaseSession.cs` (Task 3) — thêm vào thân class (sau các property hiện có):
```csharp
    private readonly List<SessionExercise> _exercises = [];

    /// <summary>@BR-f05a-phase-buoi-tap-022: các dòng bài, sắp theo Position khi đọc.</summary>
    public IReadOnlyList<SessionExercise> Exercises => _exercises.AsReadOnly();

    // @BR-f05a-phase-buoi-tap-022: ghi theo đúng thứ tự gửi lên, Position = 1..n
    internal void ReplaceExercises(IReadOnlyList<SessionExercise.Pending> rows)
    {
        var applied = rows.Select((row, index) => row.Apply(index + 1)).ToList();
        _exercises.Clear();
        _exercises.AddRange(applied);
    }
```

`backend/src/Coaching.Domain/Plans/Phase.cs` (Task 3) — (a) đổi dòng khai báo
```csharp
    public void ReplaceSessions(IReadOnlyList<SessionDraft> sessions)
```
thành
```csharp
    private void ApplySessions(IReadOnlyList<SessionDraft> sessions)
```
(thân method giữ nguyên); (b) thêm hai method public ngay trên `ApplySessions`:
```csharp
    /// <summary>
    /// Thay buổi (Task 3) và bài trong buổi. @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-021 @BR-f05a-phase-buoi-tap-022
    /// @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005: dòng mới chụp bản từ thư viện
    /// (<paramref name="snapshotFor"/> null = bài ẩn/không thuộc coach → từ chối) và nhận liều mặc định
    /// (<paramref name="defaultDoseFor"/>); dòng cũ giữ bản chụp. Mọi dòng được kiểm trước khi phase bị đổi.
    /// </summary>
    public void ReplaceSessions(IReadOnlyList<SessionDraft> sessions, Func<Guid, ExerciseSnapshot?> snapshotFor,
        Func<Guid, PlanDose> defaultDoseFor)
    {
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

        var ordered = Sessions.OrderBy(s => s.Position).ToList();
        if (ordered.Count != pending.Count)
            throw new InvalidOperationException("Số buổi sau khi thay không khớp số buổi gửi lên.");
        for (var i = 0; i < ordered.Count; i++)
            ordered[i].ReplaceExercises(pending[i]);
    }

    /// <summary>Thay buổi khi không có thư viện bài tập: dòng bài cũ giữ nguyên, mọi dòng bài mới bị từ chối.</summary>
    public void ReplaceSessions(IReadOnlyList<SessionDraft> sessions) =>
        ReplaceSessions(sessions, _ => null, _ => PlanDose.Default);
```

- [x] **Step 8: Chạy Domain test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: `Failed: 0`; `PlanDoseTests` 53 + `SessionExerciseTests` 11 Passed, test Plans của Task 1–3 vẫn Passed (overload 1 tham số giữ hành vi cũ cho buổi không có bài).

- [x] **Step 9: Viết integration test — lưu bài qua `PUT`, liều mặc định, phân quyền endpoint liều mặc định**

`backend/tests/Coaching.Api.IntegrationTests/Plans/SessionExerciseRequests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Phase nháp + lưu buổi/bài qua /api/admin/phases (F05a Task 4/5).</summary>
internal static class SessionExerciseRequests
{
    public const string PhasesUrl = "/api/admin/phases";
    public const string DefaultsUrl = "/api/admin/phase-exercise-defaults";

    /// <summary>Học viên mới + phase nháp "PPL + Upper" (10/11/2026, 4 tuần, 4 buổi/tuần), chưa có buổi.</summary>
    public static async Task<PhaseDetailDto> NewPhaseAsync(HttpClient admin)
    {
        var student = await StudentRequests.CreateAsync(admin, "Học viên Giáo án");
        var response = await admin.PostAsJsonAsync($"/api/admin/students/{student.Id}/phases",
            new { name = "PPL + Upper", startDate = new DateOnly(2026, 11, 10), weeks = 4, sessionsPerWeek = 4 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static SessionExerciseDraft Row(Guid exerciseId, int? sets = null, string? reps = null, string? rir = null,
        string? rpe = null, int? rest = null, string? note = null, Guid? id = null) =>
        new(id, exerciseId, sets, reps, rir, rpe, rest, note);

    public static SessionDraft Legs(params SessionExerciseDraft[] rows) => new(null, "Legs", null, null, null, null, null, rows);

    /// <summary>Buổi/bài hiện có của phase (giữ Id) — để lưu lại.</summary>
    public static List<SessionDraft> Drafts(PhaseDetailDto phase) => phase.Sessions
        .OrderBy(s => s.Position)
        .Select(s => new SessionDraft(s.Id, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday,
            s.Exercises.OrderBy(e => e.Position)
                .Select(e => new SessionExerciseDraft(e.Id, e.ExerciseId, e.Sets, e.Reps, e.Rir, null, e.RestSeconds, e.Note))
                .ToList()))
        .ToList();

    public static Task<HttpResponseMessage> SaveAsync(HttpClient admin, PhaseDetailDto phase, IReadOnlyList<SessionDraft> sessions) =>
        admin.PutAsJsonAsync($"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name,
            startDate = phase.StartDate,
            weeks = phase.Weeks,
            sessionsPerWeek = phase.SessionsPerWeek,
            goal = phase.Goal,
            scheduleNote = phase.ScheduleNote,
            sessions,
            version = phase.Version,
        });

    public static async Task<PhaseDetailDto> SaveOkAsync(HttpClient admin, PhaseDetailDto phase, IReadOnlyList<SessionDraft> sessions)
    {
        var response = await SaveAsync(admin, phase, sessions);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static async Task<PhaseDetailDto> GetAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<PhaseDetailDto>($"{PhasesUrl}/{id}"))!;

    public static List<SessionExerciseDto> Rows(PhaseDetailDto phase, string session = "Legs") =>
        phase.Sessions.Single(s => s.Name == session).Exercises.OrderBy(e => e.Position).ToList();

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await StudentRequests.ErrorCodeAsync(response));
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/SessionExerciseApiTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Plans;
using static Coaching.Api.IntegrationTests.Plans.SessionExerciseRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class SessionExerciseApiTests(ApiFactory factory)
{
    private const string OldVideo = "https://www.youtube.com/watch?v=hacksquat01";
    private const string NewVideo = "https://www.youtube.com/watch?v=hacksquat02";

    private static string Name(string label) => ExerciseRequests.UniqueName(label);

    private static Task<HttpResponseMessage> HideAsync(HttpClient admin, Guid id) =>
        admin.PostAsync($"{ExerciseRequests.Url}/{id}/hide", null);

    // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005:
    // dòng mới không gửi liều → server chụp bản từ thư viện và áp liều mặc định của bài
    [Fact]
    public async Task BR034_New_row_gets_a_snapshot_and_the_library_default_dose()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"), "Đùi trước", "Machine",
            c => c with { VideoUrl = OldVideo, Sets = 3, RepsMin = 10, RepsMax = 12, RirMin = 1, RirMax = 2, RestSeconds = 90 });
        var phase = await NewPhaseAsync(admin);

        var saved = await SaveOkAsync(admin, phase, [Legs(Row(exercise.Id))]);

        var row = Assert.Single(Rows(saved));
        Assert.Equal((exercise.Id, exercise.Name, "Đùi trước", "Machine"), (row.ExerciseId, row.Name, row.MuscleGroup, row.Equipment));
        Assert.Equal(OldVideo, row.VideoUrl);
        Assert.Equal((3, "10-12", "1-2", "8-9", 90), (row.Sets, row.Reps, row.Rir, row.Rpe, row.RestSeconds));
        Assert.Equal(1, row.Position);
    }

    // @BR-f05a-phase-buoi-tap-032: đổi tên/video rồi ẩn bài trong thư viện → giáo án giữ bản chụp; lưu lại dòng cũ vẫn được
    [Fact]
    public async Task BR032_Library_changes_do_not_change_the_plan()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"), "Đùi trước", "Machine",
            c => c with { VideoUrl = OldVideo });
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), [Legs(Row(exercise.Id))]);
        var original = Assert.Single(Rows(saved));

        var edited = await ExerciseRequests.UpdateAsync(admin, await ExerciseRequests.GetAsync(admin, exercise.Id),
            c => c with { Name = Name("Hack Squat Machine"), VideoUrl = NewVideo });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await HideAsync(admin, exercise.Id)).StatusCode);

        var reopened = await GetAsync(admin, saved.Id);
        var row = Assert.Single(Rows(reopened));
        Assert.Equal(exercise.Name, row.Name);
        Assert.Equal(OldVideo, row.VideoUrl);

        var again = await SaveOkAsync(admin, reopened, Drafts(reopened));
        var kept = Assert.Single(Rows(again));
        Assert.Equal((original.Id, exercise.Name), (kept.Id, kept.Name));
        Assert.Equal(OldVideo, kept.VideoUrl);
    }

    // @BR-f05a-phase-buoi-tap-020: bài đang ẩn, của coach khác hoặc không có → 400 plan.exercise_unavailable, phase không đổi
    [Fact]
    public async Task BR020_Hidden_foreign_or_unknown_exercise_cannot_be_added()
    {
        var admin = await factory.AdminClientAsync();
        var hidden = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"));
        Assert.Equal(HttpStatusCode.OK, (await HideAsync(admin, hidden.Id)).StatusCode);
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory);
        var foreign = await ExerciseRequests.CreateAsync(other, Name("Riêng"));
        var phase = await NewPhaseAsync(admin);

        foreach (var id in new[] { hidden.Id, foreign.Id, Guid.NewGuid() })
            await AssertProblemAsync(await SaveAsync(admin, phase, [Legs(Row(id))]), HttpStatusCode.BadRequest,
                "plan.exercise_unavailable");

        Assert.Empty((await GetAsync(admin, phase.Id)).Sessions);
    }

    // @BR-f05a-phase-buoi-tap-021 @BR-f05a-phase-buoi-tap-022: cùng bài hai lần, liều/ghi chú riêng; thứ tự giữ khi lưu và đổi được
    [Fact]
    public async Task BR021_BR022_Duplicates_are_allowed_and_order_is_kept()
    {
        var admin = await factory.AdminClientAsync();
        var squat = await ExerciseRequests.CreateAsync(admin, Name("Barbell Back Squat"), "Đùi trước", "Barbell");
        var press = await ExerciseRequests.CreateAsync(admin, Name("Leg Press"), "Đùi trước", "Machine");
        var phase = await NewPhaseAsync(admin);

        var saved = await SaveOkAsync(admin, phase,
            [Legs(Row(squat.Id, 3, "6–8"), Row(press.Id), Row(squat.Id, 2, "10–12", note: "Back-off"))]);

        Assert.Equal(
            new[] { $"{squat.Name}|3|6-8|", $"{press.Name}|3|8-10|", $"{squat.Name}|2|10-12|Back-off" },
            Rows(saved).Select(r => $"{r.Name}|{r.Sets}|{r.Reps}|{r.Note}"));

        var drafts = Drafts(saved);
        var rows = drafts[0].Exercises;
        var reordered = await SaveOkAsync(admin, saved, [drafts[0] with { Exercises = [rows[2], rows[0], rows[1]] }]);

        Assert.Equal(new[] { rows[2].Id!.Value, rows[0].Id!.Value, rows[1].Id!.Value }, Rows(reordered).Select(r => r.Id));
        Assert.Equal(new[] { 1, 2, 3 }, Rows(reordered).Select(r => r.Position));
    }

    // @BR-f05a-phase-buoi-tap-023 @BR-f05a-phase-buoi-tap-024 @BR-f05a-phase-buoi-tap-025 @BR-f05a-phase-buoi-tap-026
    // @BR-f05a-phase-buoi-tap-027 @BR-f05a-phase-buoi-tap-028: giá trị ngoài danh sách → 400 kèm mã, phase không đổi
    [Theory]
    [InlineData(7, null, null, null, null, 0, "plan.sets_invalid")]
    [InlineData(null, "10–15", null, null, null, 0, "plan.reps_invalid")]
    [InlineData(null, null, "5", null, null, 0, "plan.rir_invalid")]
    [InlineData(null, null, "2", "9", null, 0, "plan.rpe_mismatch")]
    [InlineData(null, null, null, null, 100, 0, "plan.rest_invalid")]
    [InlineData(null, null, null, null, null, 501, "plan.note_too_long")]
    public async Task BR023_BR028_Values_outside_the_lists_are_rejected(int? sets, string? reps, string? rir, string? rpe,
        int? rest, int noteLength, string code)
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"));
        var phase = await NewPhaseAsync(admin);
        var note = noteLength == 0 ? null : new string('x', noteLength);

        var response = await SaveAsync(admin, phase, [Legs(Row(exercise.Id, sets, reps, rir, rpe, rest, note))]);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
        Assert.Empty((await GetAsync(admin, phase.Id)).Sessions);
    }

    // @BR-f05a-phase-buoi-tap-023 … @BR-f05a-phase-buoi-tap-028: giá trị trong danh sách được lưu; chỉ gửi RPE 9–10 → RIR 0–1
    [Fact]
    public async Task BR026_Values_from_the_lists_are_saved_and_rpe_alone_sets_rir()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, Name("Incline Chest Press"));
        var phase = await NewPhaseAsync(admin);

        var saved = await SaveOkAsync(admin, phase, [Legs(Row(exercise.Id, 6, "AMRAP", null, "9–10", 240, "  Ghế dốc lên 30°  "))]);

        var row = Assert.Single(Rows(saved));
        Assert.Equal((6, "AMRAP", "0-1", "9-10", 240), (row.Sets, row.Reps, row.Rir, row.Rpe, row.RestSeconds));
        Assert.Equal("Ghế dốc lên 30°", row.Note);
    }

    // @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005: xem trước — 8 sets, 10–15, RIR 1, 100 giây → 3, 8–10, RIR 1, 120 giây
    [Fact]
    public async Task BR034_Defaults_endpoint_maps_the_library_dose_value_by_value()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, Name("Leg Extension"), "Đùi trước", "Machine",
            c => c with { VideoUrl = OldVideo, Sets = 8, RepsMin = 10, RepsMax = 15, RirMin = 1, RirMax = 1, RestSeconds = 100 });

        var response = await admin.GetAsync($"{DefaultsUrl}/{exercise.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new PhaseExerciseDefaultsDto(exercise.Id, exercise.Name, "Đùi trước", "Machine", OldVideo, 3, "8-10", "1", "9", 120),
            await response.Content.ReadFromJsonAsync<PhaseExerciseDefaultsDto>());
    }

    // @BR-f05a-phase-buoi-tap-020 NFR-f05a-phase-buoi-tap-002: bài ẩn / của coach khác / không có → 404; học viên → 403
    [Fact]
    public async Task BR020_Defaults_endpoint_is_404_for_unavailable_exercises_and_403_for_students()
    {
        var admin = await factory.AdminClientAsync();
        var hidden = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"));
        Assert.Equal(HttpStatusCode.OK, (await HideAsync(admin, hidden.Id)).StatusCode);
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory);
        var foreign = await ExerciseRequests.CreateAsync(other, Name("Riêng"));

        foreach (var id in new[] { hidden.Id, foreign.Id, Guid.NewGuid() })
            await AssertProblemAsync(await admin.GetAsync($"{DefaultsUrl}/{id}"), HttpStatusCode.NotFound, "exercise.not_found");

        var student = await ExerciseRequests.StudentClientAsync(factory);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync($"{DefaultsUrl}/{foreign.Id}")).StatusCode);
    }
}
```

- [x] **Step 10: Chạy integration test — kỳ vọng FAIL**

Run (cần Docker cho Testcontainers): `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.SessionExerciseApiTests"`
Expected: build FAIL — `error CS0246: The type or namespace name 'PhaseExerciseDefaultsDto' could not be found`.

- [x] **Step 11: Viết Application, Infrastructure, Api**

`backend/src/Coaching.Domain/Exercises/IExerciseRepository.cs` — thêm vào interface (sau `FindByKeyAsync`):
```csharp
    /// <summary>
    /// @ADR-f05a-phase-buoi-tap-005: các bài của coach theo Id (kể cả bài ẩn), không theo dõi — một truy vấn cho mọi dòng của lần
    /// lưu phase. Id không có hoặc của coach khác bị bỏ qua.
    /// </summary>
    Task<IReadOnlyList<Exercise>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/ExerciseRepository.cs` — thêm method (sau `FindByKeyAsync`):
```csharp
    // @ADR-f05a-phase-buoi-tap-005: NFR-f05a-phase-buoi-tap-001 — một truy vấn theo PK cho cả lần lưu
    public async Task<IReadOnlyList<Exercise>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default) =>
        ids.Count == 0
            ? []
            : await db.Exercises.AsNoTracking().Where(e => e.CoachId == coachId && ids.Contains(e.Id)).ToListAsync(ct);
```

`backend/src/Coaching.Application/Plans/PlanExerciseLibrary.cs`:
```csharp
using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-005: thư viện bài tập của coach cho một lần soạn — bản chụp + liều mặc định (PlanDose.FromLibrary)
/// chỉ cho bài đang không ẩn (@BR-f05a-phase-buoi-tap-020). Bài ẩn / không có / của coach khác → không có bản chụp.
/// </summary>
public sealed class PlanExerciseLibrary
{
    private readonly Dictionary<Guid, (ExerciseSnapshot Snapshot, PlanDose Dose)> _visible;

    private PlanExerciseLibrary(Dictionary<Guid, (ExerciseSnapshot Snapshot, PlanDose Dose)> visible) => _visible = visible;

    public static IEnumerable<Guid> ExerciseIdsOf(IEnumerable<SessionDraft> sessions) =>
        sessions.SelectMany(s => s.Exercises ?? []).Select(e => e.ExerciseId);

    // NFR-f05a-phase-buoi-tap-001: một truy vấn bài + một truy vấn danh mục
    public static async Task<PlanExerciseLibrary> LoadAsync(IExerciseRepository exercises, IExerciseCategoryRepository categories,
        Guid coachId, IEnumerable<Guid> exerciseIds, CancellationToken ct)
    {
        var visible = new Dictionary<Guid, (ExerciseSnapshot Snapshot, PlanDose Dose)>();
        var ids = exerciseIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0)
            return new PlanExerciseLibrary(visible);

        var shown = (await exercises.ListByIdsAsync(coachId, ids, ct)).Where(e => !e.IsHidden).ToList();
        if (shown.Count == 0)
            return new PlanExerciseLibrary(visible);

        // @BR-f05a-phase-buoi-tap-032: tên nhóm cơ/dụng cụ chụp lại lúc thêm (mục danh mục không xoá được nên luôn có)
        var names = (await categories.ListAsync(coachId, ct)).ToDictionary(c => c.Id, c => c.Name);
        foreach (var exercise in shown)
            visible[exercise.Id] = (
                new ExerciseSnapshot(exercise.Name, names[exercise.MuscleGroupId], names[exercise.EquipmentId], exercise.VideoUrl),
                PlanDose.FromLibrary(exercise.Dose));
        return new PlanExerciseLibrary(visible);
    }

    public ExerciseSnapshot? SnapshotFor(Guid exerciseId) =>
        _visible.TryGetValue(exerciseId, out var entry) ? entry.Snapshot : null;

    // @BR-f05a-phase-buoi-tap-034
    public PlanDose DefaultDoseFor(Guid exerciseId) =>
        _visible.TryGetValue(exerciseId, out var entry) ? entry.Dose : PlanDose.Default;
}
```

`backend/src/Coaching.Application/Plans/SessionExerciseMapping.cs`:
```csharp
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

internal static class SessionExerciseMapping
{
    /// <summary>
    /// @BR-f05a-phase-buoi-tap-022: theo Position. @BR-f05a-phase-buoi-tap-026: RPE luôn suy ra từ RIR.
    /// @BR-f05a-phase-buoi-tap-032: tên/nhóm cơ/dụng cụ/video lấy từ bản chụp. Mã reps/RIR/RPE dùng "-" (web hiển thị "–").
    /// </summary>
    public static IReadOnlyList<SessionExerciseDto> ToDtos(IEnumerable<SessionExercise> rows) => rows
        .OrderBy(r => r.Position)
        .Select(r => new SessionExerciseDto(r.Id, r.Position, r.ExerciseId, r.Snapshot.Name, r.Snapshot.MuscleGroup,
            r.Snapshot.Equipment, r.Snapshot.VideoUrl, r.Dose.Sets, r.Dose.Reps, r.Dose.Rir, r.Dose.Rpe, r.Dose.RestSeconds, r.Note))
        .ToList();
}
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` (Task 1/3) — trong chỗ dựng `PhaseSessionDto` từ `PhaseSession s`, thay đối số `Exercises` đang là danh sách rỗng (`[]` / `Array.Empty<SessionExerciseDto>()`) bằng:
```csharp
SessionExerciseMapping.ToDtos(s.Exercises)
```

`backend/src/Coaching.Application/Plans/PhaseExerciseDefaultsDto.cs`:
```csharp
namespace Coaching.Application.Plans;

/// <summary>@ADR-f05a-phase-buoi-tap-005: bản chụp + liều mặc định của bài nếu thêm vào buổi ngay bây giờ (mã reps/RIR/RPE dùng "-").</summary>
public sealed record PhaseExerciseDefaultsDto(
    Guid ExerciseId,
    string Name,
    string MuscleGroup,
    string Equipment,
    string? VideoUrl,
    int Sets,
    string Reps,
    string Rir,
    string Rpe,
    int RestSeconds);
```

`backend/src/Coaching.Application/Plans/Queries/GetPhaseExerciseDefaults.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Exercises;
using Coaching.Application.Students;
using Coaching.Domain.Exercises;

namespace Coaching.Application.Plans.Queries;

public sealed class GetPhaseExerciseDefaultsHandler(
    CurrentCoach currentCoach,
    IExerciseRepository exercises,
    IExerciseCategoryRepository categories)
{
    // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005: cùng hàm với lúc lưu;
    // bài ẩn / của coach khác / không có → 404 exercise.not_found (NFR-f05a-phase-buoi-tap-002)
    public async Task<Result<PhaseExerciseDefaultsDto>> HandleAsync(Guid exerciseId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        var library = await PlanExerciseLibrary.LoadAsync(exercises, categories, coach.Id, [exerciseId], ct);
        if (library.SnapshotFor(exerciseId) is not { } snapshot)
            return ExerciseErrors.NotFound;

        var dose = library.DefaultDoseFor(exerciseId);
        return new PhaseExerciseDefaultsDto(exerciseId, snapshot.Name, snapshot.MuscleGroup, snapshot.Equipment, snapshot.VideoUrl,
            dose.Sets, dose.Reps, dose.Rir, dose.Rpe, dose.RestSeconds);
    }
}
```

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` (Task 2/3) — (a) thêm `using Coaching.Domain.Exercises;`; (b) thêm hai tham số vào primary constructor của `SavePhaseHandler`: `IExerciseRepository exercises, IExerciseCategoryRepository categories`; (c) thay
```csharp
        if (command.Sessions is not null)
            phase.ReplaceSessions(command.Sessions);
```
bằng
```csharp
        if (command.Sessions is not null)
        {
            // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005:
            // server chụp bản + áp liều mặc định, không tin client; một truy vấn bài + một truy vấn danh mục (NFR-f05a-phase-buoi-tap-001)
            var library = await PlanExerciseLibrary.LoadAsync(exercises, categories, coach.Id,
                PlanExerciseLibrary.ExerciseIdsOf(command.Sessions), ct);
            phase.ReplaceSessions(command.Sessions, library.SnapshotFor, library.DefaultDoseFor);
        }
```

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm `using Coaching.Application.Plans.Queries;` (nếu chưa có) và dòng sau các handler Plans của Task 1–2:
```csharp
        services.AddScoped<GetPhaseExerciseDefaultsHandler>(); // @ADR-f05a-phase-buoi-tap-005
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/SessionExerciseConfiguration.cs`:
```csharp
using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng SessionExercises (Liquibase v0.7.0). @ADR-f05a-phase-buoi-tap-005: bản chụp là cột của chính dòng;
/// @ADR-f05a-phase-buoi-tap-004: liều là 4 cột (Sets tinyint, Reps, Rir, RestSeconds smallint) — RPE không lưu.
/// </summary>
internal sealed class SessionExerciseConfiguration : IEntityTypeConfiguration<SessionExercise>
{
    public void Configure(EntityTypeBuilder<SessionExercise> builder)
    {
        builder.ToTable("SessionExercises");
        builder.HasKey(e => e.Id);
        // Id do Domain sinh: dòng mới thêm qua navigation phải được EF coi là Added (không phải Modified)
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property<Guid>("SessionId");
        builder.HasOne<PhaseSession>()
            .WithMany(s => s.Exercises)
            .HasForeignKey("SessionId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(e => e.Note).HasMaxLength(SessionExercise.NoteMaxLength);

        builder.ComplexProperty(e => e.Snapshot, snapshot =>
        {
            snapshot.Property(s => s.Name).HasColumnName("Name").HasMaxLength(Exercise.NameMaxLength).IsRequired();
            snapshot.Property(s => s.MuscleGroup).HasColumnName("MuscleGroup").HasMaxLength(ExerciseCategory.NameMaxLength)
                .IsRequired();
            snapshot.Property(s => s.Equipment).HasColumnName("Equipment").HasMaxLength(ExerciseCategory.NameMaxLength)
                .IsRequired();
            snapshot.Property(s => s.VideoUrl).HasColumnName("VideoUrl").HasMaxLength(Exercise.VideoUrlMaxLength);
        });

        builder.ComplexProperty(e => e.Dose, dose =>
        {
            dose.Property(d => d.Sets).HasColumnName("Sets").HasConversion<byte>();
            dose.Property(d => d.Reps).HasColumnName("Reps").HasMaxLength(10).IsRequired();
            dose.Property(d => d.Rir).HasColumnName("Rir").HasMaxLength(5).IsRequired();
            dose.Property(d => d.RestSeconds).HasColumnName("RestSeconds").HasConversion<short>();
        });
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` (Task 1) — ngay sau MỌI `.Include(p => p.Sessions)` thêm `.ThenInclude(s => s.Exercises)` (GET/PUT/DELETE cùng nạp dòng bài; ≤ 7 × ~12 dòng, một truy vấn — NFR-f05a-phase-buoi-tap-001), ví dụ:
```csharp
        db.Phases.Include(p => p.Sessions).ThenInclude(s => s.Exercises)
```

`backend/src/Coaching.Api/Controllers/Admin/PhaseExerciseDefaultsController.cs`:
```csharp
using Coaching.Api.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>Xem trước bản chụp + liều mặc định khi thêm bài vào buổi (AdminOnly — NFR-f05a-phase-buoi-tap-002).</summary>
// Route riêng (kebab-case) thay [controller] của AdminControllerBase
[Route("api/admin/phase-exercise-defaults")]
public sealed class PhaseExerciseDefaultsController : AdminControllerBase
{
    // @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005
    [HttpGet("{exerciseId:guid}")]
    [ProducesResponseType<PhaseExerciseDefaultsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid exerciseId, [FromServices] GetPhaseExerciseDefaultsHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(exerciseId, cancellationToken)).ToActionResult(this);
}
```

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.SessionExerciseApiTests"`
Expected: `Passed!  - Failed: 0, Passed: 13`.

- [x] **Step 12: Bind step living doc — support + steps**

`backend/tests/Coaching.Acceptance/Support/PlanExerciseApi.cs`:
```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Buổi/bài trong phase nháp qua /api/admin/phases (F05a Task 4/5). Tìm phase theo tên/buổi/bài trong các học viên của scenario
/// (StudentApi.Ids) nên dùng được với phase do step Task 1–3 tạo. Đọc KHÔNG ghi đè ctx.LastResponse; lưu (PUT) thì có.
/// </summary>
public sealed class PlanExerciseApi(AcceptanceContext ctx, StudentApi coach, ExerciseApi exercises)
{
    public const string PhasesUrl = "/api/admin/phases";
    public static readonly DateOnly StartDate = new(2026, 11, 10);

    /// <summary>Link video lúc tạo bài trong scenario — BR-f05a-phase-buoi-tap-032 so "link video cũ".</summary>
    public Dictionary<string, string> Videos { get; } = new();

    public async Task<Guid> EnsureExerciseAsync(string name, string muscleGroup = "Đùi trước", string equipment = "Machine")
    {
        if (exercises.Ids.TryGetValue(name, out var id))
            return id;
        var video = $"https://www.youtube.com/watch?v={Guid.NewGuid():N}";
        var created = await exercises.CreateOkAsync(name, muscleGroup, equipment, c => c with { VideoUrl = video });
        Videos[name] = video;
        return created.Id;
    }

    /// <summary>Phase nháp (10/11/2026, 4 tuần, 4 buổi/tuần) cho học viên, lưu kèm <paramref name="sessions"/>.</summary>
    public async Task<PhaseDetailDto> CreateDraftAsync(string student, string phase, params SessionDraft[] sessions)
    {
        var studentId = await coach.EnsureAsync(student);
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"/api/admin/students/{studentId}/phases",
            new { name = phase, startDate = StartDate, weeks = 4, sessionsPerWeek = 4 }, coach.AdminToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;

        var saved = await TrySaveAsync(created, sessions);
        Assert.True(saved.StatusCode == HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        return (await saved.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public async Task<PhaseDetailDto> GetAsync(Guid id)
    {
        using var response = await SendGetAsync($"{PhasesUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>Mọi phase (chi tiết) của các học viên scenario đã tạo.</summary>
    public async Task<IReadOnlyList<PhaseDetailDto>> AllAsync()
    {
        var phases = new List<PhaseDetailDto>();
        foreach (var studentId in coach.Ids.Values)
        {
            using var response = await SendGetAsync($"/api/admin/students/{studentId}/phases");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            foreach (var item in (await response.Content.ReadFromJsonAsync<List<PhaseListItemDto>>())!)
                phases.Add(await GetAsync(item.Id));
        }
        return phases;
    }

    public async Task<PhaseDetailDto> WithSessionAsync(string session) =>
        (await AllAsync()).Single(p => p.Sessions.Any(s => s.Name == session));

    public async Task<PhaseDetailDto> WithExerciseAsync(string exercise) =>
        (await AllAsync()).Single(p => p.Sessions.Any(s => s.Exercises.Any(e => e.Name == exercise)));

    public async Task<PhaseDetailDto> NamedAsync(string phase) => (await AllAsync()).Single(p => p.Name == phase);

    public static SessionExerciseDraft NewRow(Guid exerciseId, int? sets = null, string? reps = null, string? rir = null,
        int? rest = null) => new(null, exerciseId, sets, reps, rir, null, rest, null);

    public static SessionDraft NewSession(string name, params SessionExerciseDraft[] rows) =>
        new(null, name, null, null, null, null, null, rows);

    public static IReadOnlyList<SessionExerciseDto> Ordered(PhaseSessionDto session) =>
        session.Exercises.OrderBy(e => e.Position).ToList();

    public static IReadOnlyList<SessionExerciseDto> Rows(PhaseDetailDto phase, string session) =>
        Ordered(phase.Sessions.Single(s => s.Name == session));

    /// <summary>Dòng hiện có giữ Id (dòng cũ giữ bản chụp — BR-f05a-phase-buoi-tap-032); chỉ gửi RIR.</summary>
    public static SessionExerciseDraft Keep(SessionExerciseDto row) =>
        new(row.Id, row.ExerciseId, row.Sets, row.Reps, row.Rir, null, row.RestSeconds, row.Note);

    /// <summary>Buổi hiện có (giữ Id); <paramref name="rowsOf"/> quyết định dòng của từng buổi (mặc định: giữ nguyên).</summary>
    public static IReadOnlyList<SessionDraft> Drafts(PhaseDetailDto phase,
        Func<PhaseSessionDto, IEnumerable<SessionExerciseDraft>>? rowsOf = null) => phase.Sessions
        .OrderBy(s => s.Position)
        .Select(s => new SessionDraft(s.Id, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday,
            (rowsOf?.Invoke(s) ?? Ordered(s).Select(Keep)).ToList()))
        .ToList();

    public Task<HttpResponseMessage> TrySaveAsync(PhaseDetailDto phase, IReadOnlyList<SessionDraft> sessions) =>
        ctx.SendJsonAsync(HttpMethod.Put, $"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name,
            startDate = phase.StartDate,
            weeks = phase.Weeks,
            sessionsPerWeek = phase.SessionsPerWeek,
            goal = phase.Goal,
            scheduleNote = phase.ScheduleNote,
            sessions,
            version = phase.Version,
        }, coach.AdminToken);

    /// <summary>Lưu phase có buổi <paramref name="session"/> với <paramref name="row"/> thêm vào cuối buổi đó.</summary>
    public async Task<HttpResponseMessage> TryAppendRowAsync(string session, SessionExerciseDraft row)
    {
        var phase = await WithSessionAsync(session);
        return await TrySaveAsync(phase, Drafts(phase, s => s.Name == session
            ? Ordered(s).Select(Keep).Append(row)
            : Ordered(s).Select(Keep)));
    }

    /// <summary>Lưu phase chứa bài <paramref name="exercise"/>, đổi dòng đầu tiên của bài đó bằng <paramref name="change"/>.</summary>
    public async Task<HttpResponseMessage> TryChangeRowAsync(string exercise, Func<SessionExerciseDraft, SessionExerciseDraft> change)
    {
        var phase = await WithExerciseAsync(exercise);
        var changed = false;
        return await TrySaveAsync(phase, Drafts(phase, s => Ordered(s).Select(row =>
        {
            var draft = Keep(row);
            if (changed || row.Name != exercise)
                return draft;
            changed = true;
            return change(draft);
        })));
    }

    /// <summary>Mã API ("8-10") → chữ trong living doc ("8–10").</summary>
    public static string Display(string code) => code.Replace('-', '–');

    private async Task<HttpResponseMessage> SendGetAsync(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coach.AdminToken);
        return await ctx.Client().SendAsync(request);
    }
}
```

`backend/tests/Coaching.Acceptance/Steps/SessionExerciseSteps.cs`:
```csharp
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Exercises.Commands;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class SessionExerciseSteps(AcceptanceContext ctx, PlanExerciseApi plans, ExerciseApi exercises, StudentApi coach)
{
    // @BR-f05a-phase-buoi-tap-020
    [Given(@"^thư viện có bài ""([^""]*)"" đang hiện$")]
    public Task LibraryHasVisible(string name) => plans.EnsureExerciseAsync(name);

    // @BR-f05a-phase-buoi-tap-034: "3 sets, 10–12 reps, RIR 1–2, 90s" hoặc "chưa có liều"
    [Given(@"^thư viện có bài ""([^""]*)"" với liều mặc định ""([^""]*)""$")]
    public Task LibraryHasDose(string name, string dose) =>
        exercises.CreateOkAsync(name, "Đùi trước", "Machine", c => WithLibraryDose(c, dose));

    // @BR-f05a-phase-buoi-tap-023 … @BR-f05a-phase-buoi-tap-028 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-033:
    // dòng khởi đầu 4 sets, 6–8, RIR 2, nghỉ 60 giây (khác giá trị các scenario đặt lại)
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với bài ""([^""]*)"" trong buổi ""([^""]*)""$")]
    public async Task PhaseWithExercise(string student, string phase, string exercise, string session)
    {
        var id = await plans.EnsureExerciseAsync(exercise);
        await plans.CreateDraftAsync(student, phase, PlanExerciseApi.NewSession(session, PlanExerciseApi.NewRow(id, 4, "6-8", "2", 60)));
    }

    // @BR-f05a-phase-buoi-tap-021
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)"" có ""([^""]*)"" (\d+) sets (\S+)$")]
    public async Task PhaseWithDosedExercise(string student, string phase, string session, string exercise, int sets, string reps)
    {
        var id = await plans.EnsureExerciseAsync(exercise);
        await plans.CreateDraftAsync(student, phase, PlanExerciseApi.NewSession(session, PlanExerciseApi.NewRow(id, sets, reps)));
    }

    // @BR-f05a-phase-buoi-tap-022
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với buổi ""([^""]*)"" gồm (""[^""]+""(?:, ""[^""]+"")*)$")]
    public async Task PhaseWithExercises(string student, string phase, string session, string list)
    {
        var rows = new List<SessionExerciseDraft>();
        foreach (var name in StepText.Quoted(list))
            rows.Add(PlanExerciseApi.NewRow(await plans.EnsureExerciseAsync(name, "Ngực")));
        await plans.CreateDraftAsync(student, phase, PlanExerciseApi.NewSession(session, [.. rows]));
    }

    // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-034: dòng mới không gửi liều
    [When(@"^coach thêm bài ""([^""]*)"" vào buổi ""([^""]*)""$")]
    public Task AddExercise(string exercise, string session) =>
        plans.TryAppendRowAsync(session, PlanExerciseApi.NewRow(exercises.IdOf(exercise)));

    // @BR-f05a-phase-buoi-tap-021
    [When(@"^coach thêm ""([^""]*)"" (\d+) sets (\S+) vào buổi ""([^""]*)""$")]
    public Task AddDosedExercise(string exercise, int sets, string reps, string session) =>
        plans.TryAppendRowAsync(session, PlanExerciseApi.NewRow(exercises.IdOf(exercise), sets, reps));

    // @BR-f05a-phase-buoi-tap-022
    [When(@"^coach lưu phase với ""([^""]*)"" ở vị trí thứ (\d+) của buổi ""([^""]*)""$")]
    public async Task Move(string exercise, int position, string session)
    {
        var phase = await plans.WithSessionAsync(session);
        await plans.TrySaveAsync(phase, PlanExerciseApi.Drafts(phase, s =>
        {
            var rows = PlanExerciseApi.Ordered(s).ToList();
            if (s.Name == session)
            {
                var moved = rows.First(r => r.Name == exercise);
                rows.Remove(moved);
                rows.Insert(position - 1, moved);
            }
            return rows.Select(PlanExerciseApi.Keep);
        }));
    }

    // @BR-f05a-phase-buoi-tap-023
    [When(@"^coach đặt Sets của ""([^""]*)"" là (\d+)$")]
    public Task SetSets(string exercise, int sets) => plans.TryChangeRowAsync(exercise, r => r with { Sets = sets });

    // @BR-f05a-phase-buoi-tap-024
    [When(@"^coach đặt Reps của ""([^""]*)"" là ""([^""]*)""$")]
    public Task SetReps(string exercise, string reps) => plans.TryChangeRowAsync(exercise, r => r with { Reps = reps });

    // @BR-f05a-phase-buoi-tap-025
    [When(@"^coach đặt RIR của ""([^""]*)"" là ""([^""]*)""$")]
    public Task SetRir(string exercise, string rir) => plans.TryChangeRowAsync(exercise, r => r with { Rir = rir, Rpe = null });

    // @BR-f05a-phase-buoi-tap-027
    [When(@"^coach đặt thời gian nghỉ của ""([^""]*)"" là (\d+) giây$")]
    public Task SetRest(string exercise, int seconds) =>
        plans.TryChangeRowAsync(exercise, r => r with { RestSeconds = seconds });

    // @BR-f05a-phase-buoi-tap-028
    [When(@"^coach ghi chú ""([^""]*)"" cho ""([^""]*)""$")]
    public Task SetNote(string note, string exercise) => plans.TryChangeRowAsync(exercise, r => r with { Note = note });

    // @BR-f05a-phase-buoi-tap-032
    [When(@"^coach sửa bài ""([^""]*)"" trong thư viện thành tên ""([^""]*)"" với link video mới$")]
    public async Task EditLibrary(string name, string newName)
    {
        var response = await exercises.TryUpdateAsync(name,
            c => c with { Name = newName, VideoUrl = $"https://www.youtube.com/watch?v={Guid.NewGuid():N}" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05a-phase-buoi-tap-032
    [When(@"^coach ẩn bài ""([^""]*)"" trong thư viện$")]
    public async Task HideInLibrary(string name) =>
        Assert.Equal(HttpStatusCode.OK, (await exercises.TryHideAsync(name)).StatusCode);

    // @BR-f05a-phase-buoi-tap-020
    [Then(@"^buổi ""([^""]*)"" có bài ""([^""]*)""$")]
    public async Task SessionHas(string session, string exercise)
    {
        AssertSaved();
        Assert.Contains(PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session), r => r.Name == exercise);
    }

    // @BR-f05a-phase-buoi-tap-020
    [Then(@"^bài không được thêm vì bài đang ẩn trong thư viện$")]
    public Task HiddenRejected() => coach.AssertErrorAsync(HttpStatusCode.BadRequest, "plan.exercise_unavailable");

    // @BR-f05a-phase-buoi-tap-021
    [Then(@"^buổi ""([^""]*)"" có hai dòng ""([^""]*)"": (\d+) sets (\S+) và (\d+) sets (\S+)$")]
    public async Task HasTwoRows(string session, string exercise, int firstSets, string firstReps, int secondSets, string secondReps)
    {
        AssertSaved();
        var rows = PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session).Where(r => r.Name == exercise);
        Assert.Equal(new[] { $"{firstSets}|{firstReps}", $"{secondSets}|{secondReps}" },
            rows.Select(r => $"{r.Sets}|{PlanExerciseApi.Display(r.Reps)}"));
    }

    // @BR-f05a-phase-buoi-tap-022
    [Then(@"^khi mở lại phase, buổi ""([^""]*)"" có thứ tự (.+)$")]
    public async Task OrderIs(string session, string list)
    {
        AssertSaved();
        var names = PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session).Select(r => r.Name).ToArray();
        Assert.Equal(StepText.Quoted(list).ToArray(), names);
    }

    // @BR-f05a-phase-buoi-tap-023
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" có (\d+) sets$")]
    public async Task HasSets(string exercise, string session, int sets) =>
        Assert.Equal(sets, (await SavedRowAsync(exercise, session)).Sets);

    // @BR-f05a-phase-buoi-tap-024
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" có Reps ""([^""]*)""$")]
    public async Task HasReps(string exercise, string session, string reps) =>
        Assert.Equal(reps, PlanExerciseApi.Display((await SavedRowAsync(exercise, session)).Reps));

    // @BR-f05a-phase-buoi-tap-025
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" có RIR ""([^""]*)""$")]
    public async Task HasRir(string exercise, string session, string rir) =>
        Assert.Equal(rir, PlanExerciseApi.Display((await SavedRowAsync(exercise, session)).Rir));

    // @BR-f05a-phase-buoi-tap-027
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" nghỉ (\d+) giây$")]
    public async Task HasRest(string exercise, string session, int seconds) =>
        Assert.Equal(seconds, (await SavedRowAsync(exercise, session)).RestSeconds);

    // @BR-f05a-phase-buoi-tap-028
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" có ghi chú ""([^""]*)""$")]
    public async Task HasNote(string exercise, string session, string note) =>
        Assert.Equal(note, (await SavedRowAsync(exercise, session)).Note);

    // @BR-f05a-phase-buoi-tap-034
    [Then(@"^""([^""]*)"" trong buổi ""([^""]*)"" có (\d+) sets, Reps ""([^""]*)"", RIR ""([^""]*)"", nghỉ (\d+) giây$")]
    public async Task HasDose(string exercise, string session, int sets, string reps, string rir, int seconds)
    {
        var row = await SavedRowAsync(exercise, session);
        Assert.Equal(sets, row.Sets);
        Assert.Equal(reps, PlanExerciseApi.Display(row.Reps));
        Assert.Equal(rir, PlanExerciseApi.Display(row.Rir));
        Assert.Equal(seconds, row.RestSeconds);
    }

    // @BR-f05a-phase-buoi-tap-032: tên và link video của bản chụp lúc thêm
    [Then(@"^bài trong buổi ""([^""]*)"" vẫn là ""([^""]*)"" với link video cũ$")]
    public async Task StillSnapshot(string session, string name)
    {
        var row = Assert.Single(PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session));
        Assert.Equal(name, row.Name);
        Assert.Equal(plans.Videos[name], row.VideoUrl);
    }

    // @BR-f05a-phase-buoi-tap-032
    [Then(@"^buổi ""([^""]*)"" vẫn có bài ""([^""]*)""$")]
    public async Task StillHas(string session, string exercise) =>
        Assert.Contains(PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session), r => r.Name == exercise);

    private void AssertSaved() => Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);

    private async Task<SessionExerciseDto> SavedRowAsync(string exercise, string session)
    {
        AssertSaved();
        return PlanExerciseApi.Rows(await plans.WithSessionAsync(session), session).First(r => r.Name == exercise);
    }

    private static SaveExerciseCommand WithLibraryDose(SaveExerciseCommand command, string text)
    {
        if (text == "chưa có liều")
            return command;
        var m = Regex.Match(text, @"^(\d+) sets, ([\d–-]+) reps, RIR ([\d–-]+), (\d+)s$");
        Assert.True(m.Success, $"Không đọc được liều \"{text}\".");
        var (repsMin, repsMax) = DoseText.ParseRange(m.Groups[2].Value);
        var (rirMin, rirMax) = DoseText.ParseRange(m.Groups[3].Value);
        return command with
        {
            Sets = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
            RepsMin = repsMin,
            RepsMax = repsMax,
            RirMin = rirMin,
            RirMax = rirMax,
            RestSeconds = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture),
        };
    }
}
```

- [x] **Step 13: Chạy acceptance — kỳ vọng PASS các Rule của Task 4**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05a-phase-buoi-tap-020|Category=BR-f05a-phase-buoi-tap-021|Category=BR-f05a-phase-buoi-tap-022|Category=BR-f05a-phase-buoi-tap-023|Category=BR-f05a-phase-buoi-tap-024|Category=BR-f05a-phase-buoi-tap-025|Category=BR-f05a-phase-buoi-tap-027|Category=BR-f05a-phase-buoi-tap-028|Category=BR-f05a-phase-buoi-tap-032|Category=BR-f05a-phase-buoi-tap-034)&Category!=web&Category!=manual"`
Expected: `Failed: 0, Passed: 16` (BR-020 ×2, 021 ×1, 022 ×1, 023 ×1, 024 ×2, 025 ×1, 027 ×1, 028 ×1, 032 ×2, 034 ×3). Không có `Ambiguous step definitions`.

- [x] **Step 14: Verify tổng backend**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: build 0 warning. Mọi test `Passed` trừ đúng **2** scenario `@api` của `phase-buoi-tap.feature` fail `No matching step definition found` (interim rule — Task 5): BR-033 "Bài đang có trong phase nháp không xoá được" (step `coach xoá bài "Hack Squat" khỏi thư viện`) và "Xoá phase nháp thì bài trong đó xoá được khỏi thư viện" (step `đó là phase duy nhất có bài "Hack Squat"`). Không lỗi khác (F03 `ADR004_Default_usage_is_never_used` vẫn Passed — chưa đổi đăng ký).

- [x] **Step 15: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/PlanDose.cs backend/src/Coaching.Domain/Plans/ExerciseSnapshot.cs backend/src/Coaching.Domain/Plans/SessionExercise.cs backend/src/Coaching.Domain/Plans/PhaseSession.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Exercises/IExerciseRepository.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/ExerciseRepository.cs backend/src/Coaching.Application/Plans/PlanExerciseLibrary.cs backend/src/Coaching.Application/Plans/SessionExerciseMapping.cs backend/src/Coaching.Application/Plans/PhaseExerciseDefaultsDto.cs backend/src/Coaching.Application/Plans/Queries/GetPhaseExerciseDefaults.cs backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/SessionExerciseConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/src/Coaching.Api/Controllers/Admin/PhaseExerciseDefaultsController.cs backend/tests/Coaching.Domain.Tests/Plans/PlanDoseTests.cs backend/tests/Coaching.Domain.Tests/Plans/SessionExerciseTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/SessionExerciseRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/SessionExerciseApiTests.cs backend/tests/Coaching.Acceptance/Support/PlanExerciseApi.cs backend/tests/Coaching.Acceptance/Steps/SessionExerciseSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): exercises in sessions with plan dose, RIR/RPE, library snapshot and default dose (BR-f05a-phase-buoi-tap-020..028, 032, 034)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

### Task 5: Bài đang dùng không xoá được (`PhaseExerciseUsage` + FK)

**Files:**
- Create: `backend/src/Coaching.Application/Common/ReferenceConstraintException.cs`, `backend/src/Coaching.Application/Plans/PhaseExerciseUsage.cs`
- Modify: `backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` (Task 1 — `UsesExerciseAsync`), `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs` (SQL 547 → `ReferenceConstraintException`)
- Modify: `backend/src/Coaching.Application/Exercises/IExerciseUsage.cs` (bỏ `NoExerciseUsage`), `backend/src/Coaching.Application/Exercises/Commands/DeleteExercise.cs` (bắt FK), `backend/src/Coaching.Application/DependencyInjection.cs` (đăng ký `PhaseExerciseUsage`)
- Test: Modify `backend/tests/Coaching.Api.IntegrationTests/Exercises/ExerciseHideDeleteTests.cs` (test F03 `ADR004_Default_usage_is_never_used` khẳng định `NoExerciseUsage` → đổi thành khẳng định `PhaseExerciseUsage`); Create `backend/tests/Coaching.Api.IntegrationTests/Plans/ExerciseInUseTests.cs`
- Acceptance: Create `backend/tests/Coaching.Acceptance/Steps/ExerciseInUseSteps.cs`; Modify comment ở `backend/tests/Coaching.Acceptance/Steps/ExerciseVisibilitySteps.cs`
- Living docs bind: 2 scenario `@api` của Rule `@BR-f05a-phase-buoi-tap-033`. KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes: Task 1 `IPhaseRepository` + `PhaseRepository` (lớp `internal sealed class PhaseRepository(AppDbContext db)`), FK `SessionExercises.ExerciseId → Exercises` NO ACTION (Liquibase v0.7.0); Task 2 `DELETE /api/admin/phases/{id}` → 204 (nạp phase qua `PhaseRepository` nên dòng bài bị xoá theo); Task 4 `SessionExercise` (entity đã map), `PlanExerciseApi` (`AllAsync`, `NamedAsync`, `PhasesUrl`), step `học viên "…" có phase nháp "…" với bài "…" trong buổi "…"`, integration `SessionExerciseRequests` (`NewPhaseAsync`, `SaveOkAsync`, `Legs`, `Row`, `PhasesUrl`); F03 `IExerciseUsage`, `DeleteExerciseHandler`, `ExerciseErrors.InUse` (409 `exercise.in_use` "Bài đang có trong giáo án, chỉ ẩn được."), `ExerciseApi.IdOf/TryDeleteAsync/TryGetAsync`, `ExerciseRequests.AdminClientAsync(factory, host)`.
- Produces:
  - Application: `ReferenceConstraintException` (cạnh `UniqueConstraintException`); `PhaseExerciseUsage(IPhaseRepository) : IExerciseUsage` đăng ký thay `NoExerciseUsage` (lớp `NoExerciseUsage` bị xoá); `DeleteExerciseHandler` bắt `ReferenceConstraintException` → `ExerciseErrors.InUse`.
  - Domain: `IPhaseRepository.UsesExerciseAsync(Guid exerciseId, CancellationToken ct = default)` (bổ sung vào interface skeleton).
  - Infrastructure: `IUnitOfWork.SaveChangesAsync` ném `ReferenceConstraintException` khi SQL 547 là vi phạm khoá ngoại (không bắt CHECK constraint).

**Owns:** `@BR-f05a-phase-buoi-tap-033` | `@ADR-f05a-phase-buoi-tap-006`

Ghi chú bind step (regex F03 neo `^…$`: `^coach xoá bài "([^"]*)"$`, `^thư viện không còn bài "([^"]*)" dụng cụ "([^"]*)"$` không khớp câu mới; Task 2 bind `When coach xoá phase "…"` — keyword khác `Given coach đã xoá phase "…"` nên không trùng):

| Step trong living doc | Binding |
|---|---|
| `học viên "…" có phase nháp "…" với bài "Hack Squat" trong buổi "Legs"` | Task 4 `SessionExerciseSteps.PhaseWithExercise` |
| `đó là phase duy nhất có bài "…"` | **mới** `ExerciseInUseSteps.OnlyPhaseWith` |
| `coach đã xoá phase "…"` | **mới** `PhaseDeleted` |
| `coach xoá bài "…" khỏi thư viện` | **mới** `DeleteFromLibrary` |
| `bài không bị xoá vì đang có trong giáo án` / `coach được gợi ý ẩn bài đó` / `thư viện không còn bài "…"` | **mới** `NotDeleted` / `SuggestedToHide` / `LibraryNoLongerHas` |

- [x] **Step 1: Viết integration test cho bài đang dùng + đổi test mặc định của F03**

`backend/tests/Coaching.Api.IntegrationTests/Plans/ExerciseInUseTests.cs`:
```csharp
using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Exercises;
using Coaching.Application.Plans;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static Coaching.Api.IntegrationTests.Plans.SessionExerciseRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class ExerciseInUseTests(ApiFactory factory)
{
    private static string Url(Guid id) => $"{ExerciseRequests.Url}/{id}";

    private static async Task<(ExerciseDetailDto Exercise, PhaseDetailDto Phase)> ExerciseInPhaseAsync(HttpClient admin)
    {
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"), "Đùi trước", "Machine");
        var phase = await SaveOkAsync(admin, await NewPhaseAsync(admin), [Legs(Row(exercise.Id))]);
        return (exercise, phase);
    }

    private static async Task AssertInUseAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("exercise.in_use", json.RootElement.GetProperty("code").GetString());
        Assert.Equal("Bài đang có trong giáo án, chỉ ẩn được.", json.RootElement.GetProperty("title").GetString());
    }

    // @BR-f05a-phase-buoi-tap-033: bài trong phase nháp → 409 exercise.in_use, bài vẫn còn, ẩn được
    [Fact]
    public async Task BR033_Exercise_in_a_draft_phase_cannot_be_deleted_only_hidden()
    {
        var admin = await factory.AdminClientAsync();
        var (exercise, _) = await ExerciseInPhaseAsync(admin);

        await AssertInUseAsync(await admin.DeleteAsync(Url(exercise.Id)));

        Assert.Equal(exercise.Name, (await ExerciseRequests.GetAsync(admin, exercise.Id)).Name);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Url(exercise.Id)}/hide", null)).StatusCode);
    }

    // @BR-f05a-phase-buoi-tap-033: xoá phase nháp duy nhất có bài → xoá được bài
    [Fact]
    public async Task BR033_Deleting_the_only_phase_frees_the_exercise()
    {
        var admin = await factory.AdminClientAsync();
        var (exercise, phase) = await ExerciseInPhaseAsync(admin);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{PhasesUrl}/{phase.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Url(exercise.Id))).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Url(exercise.Id))).StatusCode);
    }

    // @ADR-f05a-phase-buoi-tap-006: bước kiểm bị vượt (IExerciseUsage giả "chưa dùng" — như hai request đua) → FK (SQL 547)
    // vẫn chặn, map ReferenceConstraintException → 409 exercise.in_use; bài còn nguyên
    [Fact]
    public async Task ADR006_Foreign_key_blocks_the_delete_when_the_check_is_bypassed()
    {
        var admin = await factory.AdminClientAsync();
        var (exercise, _) = await ExerciseInPhaseAsync(admin);
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            services.RemoveAll<IExerciseUsage>();
            services.AddScoped<IExerciseUsage, NeverUsed>();
        }));
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        await AssertInUseAsync(await racing.DeleteAsync(Url(exercise.Id)));

        Assert.Equal(exercise.Name, (await ExerciseRequests.GetAsync(admin, exercise.Id)).Name);
    }

    // @ADR-f05a-phase-buoi-tap-006: cài đặt đăng ký là truy vấn giáo án — true chỉ khi có dòng bài trỏ tới bài
    [Fact]
    public async Task ADR006_Registered_usage_reports_exercises_in_phases()
    {
        var admin = await factory.AdminClientAsync();
        var (used, _) = await ExerciseInPhaseAsync(admin);
        var unused = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Leg Press"));

        await using var scope = factory.Services.CreateAsyncScope();
        var usage = scope.ServiceProvider.GetRequiredService<IExerciseUsage>();

        Assert.IsType<PhaseExerciseUsage>(usage);
        Assert.True(await usage.IsUsedAsync(used.Id));
        Assert.False(await usage.IsUsedAsync(unused.Id));
    }

    private sealed class NeverUsed : IExerciseUsage
    {
        public Task<bool> IsUsedAsync(Guid exerciseId, CancellationToken ct = default) => Task.FromResult(false);
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Exercises/ExerciseHideDeleteTests.cs` — test F03 khẳng định cài đặt mặc định là `NoExerciseUsage` nay sai theo thiết kế (ADR-f03-thu-vien-bai-tap-004: F05 đăng ký lại). Thêm `using Coaching.Application.Plans;` và thay nguyên method `ADR004_Default_usage_is_never_used` bằng:
```csharp
    // @ADR-f03-thu-vien-bai-tap-004 @ADR-f05a-phase-buoi-tap-006: F05a đăng ký lại bằng truy vấn giáo án thật —
    // bài chưa có trong phase nào là "chưa dùng"
    [Fact]
    public async Task ADR004_Default_usage_is_the_phase_query()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var usage = scope.ServiceProvider.GetRequiredService<IExerciseUsage>();

        Assert.IsType<PhaseExerciseUsage>(usage);
        Assert.False(await usage.IsUsedAsync(Guid.NewGuid()));
    }
```

- [x] **Step 2: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.ExerciseInUseTests|FullyQualifiedName~Coaching.Api.IntegrationTests.Exercises.ExerciseHideDeleteTests"`
Expected: build FAIL — `error CS0246: The type or namespace name 'PhaseExerciseUsage' could not be found`.

- [x] **Step 3: Viết `ReferenceConstraintException`, map SQL 547, `PhaseExerciseUsage`, DI, bắt FK khi xoá**

`backend/src/Coaching.Application/Common/ReferenceConstraintException.cs`:
```csharp
namespace Coaching.Application.Common;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-006: lần lưu vi phạm khoá ngoại (SQL 547) — vd. xoá bài thư viện mà dòng bài trong phase vẫn trỏ tới
/// (hai request đua qua bước kiểm "đang dùng"). IUnitOfWork ném lỗi này để use case trả lỗi nghiệp vụ (409) mà không phụ thuộc
/// EF/SqlClient.
/// </summary>
public sealed class ReferenceConstraintException(Exception innerException)
    : Exception("Dữ liệu đang được bản ghi khác tham chiếu.", innerException);
```

`backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs` — trong `IUnitOfWork.SaveChangesAsync`, thêm khối `catch` ngay sau khối `catch` của 2601/2627:
```csharp
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 } sql && IsReferenceViolation(sql))
        {
            // @ADR-f05a-phase-buoi-tap-006: FK chặn xoá bài đang có trong phase → use case trả 409 thay vì 500
            throw new ReferenceConstraintException(ex);
        }
```
và thêm method private trong class:
```csharp
    // SQL 547 gồm cả CHECK constraint; chỉ vi phạm khoá ngoại ("REFERENCE"/"FOREIGN KEY") mới là "đang được tham chiếu"
    private static bool IsReferenceViolation(SqlException sql) =>
        sql.Message.Contains("REFERENCE constraint", StringComparison.Ordinal)
        || sql.Message.Contains("FOREIGN KEY constraint", StringComparison.Ordinal);
```

`backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` (Task 1) — thêm vào interface:
```csharp
    /// <summary>@BR-f05a-phase-buoi-tap-033: có dòng bài nào (phase bất kỳ trạng thái, kể cả Nháp) trỏ tới bài thư viện này.</summary>
    Task<bool> UsesExerciseAsync(Guid exerciseId, CancellationToken ct = default);
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — thêm method:
```csharp
    // @BR-f05a-phase-buoi-tap-033 @ADR-f05a-phase-buoi-tap-006: EXISTS theo index (ExerciseId) của SessionExercises
    public Task<bool> UsesExerciseAsync(Guid exerciseId, CancellationToken ct = default) =>
        db.Set<SessionExercise>().AnyAsync(e => e.ExerciseId == exerciseId, ct);
```

`backend/src/Coaching.Application/Plans/PhaseExerciseUsage.cs`:
```csharp
using Coaching.Application.Exercises;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @BR-f05a-phase-buoi-tap-033 @ADR-f05a-phase-buoi-tap-006 @ADR-f03-thu-vien-bai-tap-004: bài đang dùng = có ít nhất một dòng bài
/// trong phase bất kỳ (kể cả Nháp). Bài chỉ thuộc một coach nên không cần lọc thêm theo coach.
/// </summary>
public sealed class PhaseExerciseUsage(IPhaseRepository phases) : IExerciseUsage
{
    public Task<bool> IsUsedAsync(Guid exerciseId, CancellationToken ct = default) => phases.UsesExerciseAsync(exerciseId, ct);
}
```

`backend/src/Coaching.Application/Exercises/IExerciseUsage.cs` — thay toàn bộ file:
```csharp
namespace Coaching.Application.Exercises;

/// <summary>
/// @ADR-f03-thu-vien-bai-tap-004: điểm cắm "bài đang được dùng trong giáo án". Cài đặt: Plans/PhaseExerciseUsage
/// (@ADR-f05a-phase-buoi-tap-006); luồng xoá không phải sửa.
/// </summary>
public interface IExerciseUsage
{
    Task<bool> IsUsedAsync(Guid exerciseId, CancellationToken ct = default);
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm `using Coaching.Application.Plans;` (nếu chưa có) và thay 2 dòng
```csharp
        // @ADR-f03-thu-vien-bai-tap-004: F05 đăng ký lại IExerciseUsage bằng truy vấn giáo án (đăng ký sau thắng)
        services.AddScoped<IExerciseUsage, NoExerciseUsage>();
```
bằng
```csharp
        // @ADR-f03-thu-vien-bai-tap-004 @ADR-f05a-phase-buoi-tap-006: bài đang có trong phase bất kỳ không xoá được
        services.AddScoped<IExerciseUsage, PhaseExerciseUsage>();
```

`backend/src/Coaching.Application/Exercises/Commands/DeleteExercise.cs` — thêm khối `catch` sau `catch (ConcurrencyConflictException)`:
```csharp
        catch (ReferenceConstraintException)
        {
            // @BR-f05a-phase-buoi-tap-033 @ADR-f05a-phase-buoi-tap-006: phase vừa thêm bài giữa bước kiểm và lệnh xoá → FK chặn
            return Result.Failure(ExerciseErrors.InUse);
        }
```

`backend/tests/Coaching.Acceptance/Steps/ExerciseVisibilitySteps.cs` — đổi dòng comment
```csharp
    // @BR-f03-thu-vien-bai-tap-017 @ADR-f03-thu-vien-bai-tap-004: P1 chưa có giáo án — NoExerciseUsage
```
thành
```csharp
    // @BR-f03-thu-vien-bai-tap-017 @ADR-f03-thu-vien-bai-tap-004: bài chưa nằm trong phase nào — PhaseExerciseUsage trả false
```

- [x] **Step 4: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.ExerciseInUseTests|FullyQualifiedName~Coaching.Api.IntegrationTests.Exercises.ExerciseHideDeleteTests"`
Expected: `Failed: 0, Passed: 11` (ExerciseInUseTests 4 + ExerciseHideDeleteTests 7, gồm `ADR004_Default_usage_is_the_phase_query`).

- [x] **Step 5: Bind step BR-033**

`backend/tests/Coaching.Acceptance/Steps/ExerciseInUseSteps.cs`:
```csharp
using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class ExerciseInUseSteps(AcceptanceContext ctx, PlanExerciseApi plans, ExerciseApi exercises, StudentApi coach)
{
    private readonly Dictionary<string, Guid> _deleted = new();

    // @BR-f05a-phase-buoi-tap-033: tiền đề — đúng một phase của scenario có bài này
    [Given(@"^đó là phase duy nhất có bài ""([^""]*)""$")]
    public async Task OnlyPhaseWith(string exercise)
    {
        var id = exercises.IdOf(exercise);
        Assert.Single(await plans.AllAsync(), p => p.Sessions.Any(s => s.Exercises.Any(e => e.ExerciseId == id)));
    }

    // @BR-f05a-phase-buoi-tap-033
    [Given(@"^coach đã xoá phase ""([^""]*)""$")]
    public async Task PhaseDeleted(string phase)
    {
        var found = await plans.NamedAsync(phase);
        var response = await ctx.SendJsonAsync(HttpMethod.Delete, $"{PlanExerciseApi.PhasesUrl}/{found.Id}", null, coach.AdminToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // @BR-f05a-phase-buoi-tap-033
    [When(@"^coach xoá bài ""([^""]*)"" khỏi thư viện$")]
    public async Task DeleteFromLibrary(string name)
    {
        _deleted[name] = exercises.IdOf(name);
        await exercises.TryDeleteAsync(name);
    }

    // @BR-f05a-phase-buoi-tap-033: 409 exercise.in_use, bài vẫn còn trong thư viện
    [Then(@"^bài không bị xoá vì đang có trong giáo án$")]
    public async Task NotDeleted()
    {
        await coach.AssertErrorAsync(HttpStatusCode.Conflict, "exercise.in_use");
        using var response = await exercises.TryGetAsync(_deleted.Values.Single());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05a-phase-buoi-tap-033: câu báo gợi ý ẩn bài
    [Then(@"^coach được gợi ý ẩn bài đó$")]
    public async Task SuggestedToHide()
    {
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        Assert.Equal("Bài đang có trong giáo án, chỉ ẩn được.", json.RootElement.GetProperty("title").GetString());
    }

    // @BR-f05a-phase-buoi-tap-033: bài đã xoá (Id lúc xoá) không còn
    [Then(@"^thư viện không còn bài ""([^""]*)""$")]
    public async Task LibraryNoLongerHas(string name)
    {
        Assert.Equal(HttpStatusCode.NoContent, ctx.LastResponse!.StatusCode);
        using var response = await exercises.TryGetAsync(_deleted[name]);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("exercise.not_found", await StudentApi.ErrorCodeAsync(response));
    }
}
```

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05a-phase-buoi-tap-033|Category=BR-f03-thu-vien-bai-tap-017)&Category!=web&Category!=manual"`
Expected: `Failed: 0`; BR-033 ×2 Passed, các scenario `@api` BR-f03-thu-vien-bai-tap-017 vẫn Passed.

- [x] **Step 6: Verify tổng backend**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: build 0 warning; **0 Failed** — mọi scenario `@api` của `features/giao-an/soan/phase-buoi-tap.feature` đã bind (không còn `No matching step definition found`), mọi Domain/Application/integration test Passed.

- [x] **Step 7: Commit**

```bash
git add backend/src/Coaching.Application/Common/ReferenceConstraintException.cs backend/src/Coaching.Application/Plans/PhaseExerciseUsage.cs backend/src/Coaching.Domain/Plans/IPhaseRepository.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs backend/src/Coaching.Application/Exercises/IExerciseUsage.cs backend/src/Coaching.Application/Exercises/Commands/DeleteExercise.cs backend/src/Coaching.Application/DependencyInjection.cs backend/tests/Coaching.Api.IntegrationTests/Exercises/ExerciseHideDeleteTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/ExerciseInUseTests.cs backend/tests/Coaching.Acceptance/Steps/ExerciseInUseSteps.cs backend/tests/Coaching.Acceptance/Steps/ExerciseVisibilitySteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): exercises used in any phase cannot be deleted from the library; FK violation maps to exercise.in_use (BR-f05a-phase-buoi-tap-033)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

---

### Task 6: [UI] Giáo án và khối "Đang xem học viên"

Màn hình (tech-design §3 "Thiết kế giao diện (UI)"):
- **Khối "Đang xem học viên" trên rail** — chép nguyên văn khối của prototype `AdSoanGiaoAn` (extract `.kv/sdd/proto/AdSoanGiaoAn.md`, khối nằm ngay dưới mục Dashboard): khung `margin: 4px 0 10px; border-radius: 14px; background: rgba(255,255,255,.05); padding: 10px 8px 8px; flex-direction: column; gap: 1px`; hàng tên `gap: 9px; padding: 0 4px 8px`; avatar 28px tròn nền `var(--sig)` chữ `var(--ink)` 700 11px; dòng "Đang xem học viên" 11px `var(--coverMuted)` (#C9A9B8 của prototype); tên 14px 700 `var(--coverInk)` (#FCEFF4), cắt `…`; mục con `a.sub` `gap: 8px; padding: 7px 10px 7px 14px; border-radius: 10px; font-size: 13.5px` (weight thường). F05a chỉ có "Hồ sơ" (`/hoc-vien/:id`, active khi khớp đúng) và "Giáo án" (`/hoc-vien/:id/giao-an`, active cho cả màn Soạn phase / Thêm buổi); Review tuần / Phát hành / Tổng kết thêm ở F06+. Khối hiện khi URL là `/hoc-vien/:id/**` (trừ `/hoc-vien/moi`); tên lấy từ `GET /api/admin/students/{id}` (chỉ gọi lại khi đổi học viên).
- **Giáo án** `/hoc-vien/:id/giao-an` (*suy ra*, PO duyệt 2026-12-01): khung main của `AdSoanGiaoAn` (`padding: 28px clamp(16px, 3vw, 44px) 48px; gap: 22px`), đường dẫn 14px `--muted` "{tên học viên} / Giáo án"; header `flex-wrap; space-between; gap: 16px; align-items: flex-end`; H1 "Giáo án" Barlow 800 43px line-height 1.05 (`< 880px` 38px) + dòng 14px `--ink2` "Giáo án của {tên}."; nút chính "Tạo phase mới" 44px padding `0 20px` 15px 600 (như "Xem trước và phát hành" của prototype). Bấm → card "Phase mới" (card `padding: 20px; gap: 16px; radius 12`, H2 Barlow 800 28px như "Thiết lập phase"), lưới `minmax(200px, 1fr)` gap 12: Tên phase, Ngày bắt đầu (mặc định hôm nay), Số tuần của phase (1–52, "n tuần"), Số buổi tập mỗi tuần (1–7, "n buổi") — control 44px radius 12 viền `--field` 15px; "Tạo phase" + "Huỷ". Tạo xong → vào Soạn phase. Danh sách: mỗi phase một card `padding: 16px 18px` (tên = link tới Soạn phase 16px 600, dòng 13px `--muted` "dd/MM–dd/MM · n tuần", nhãn trạng thái `dbx-status-badge` dense: Nháp `paused`), phase Nháp có nút "Xoá phase" (kiểu `.danger` F03, hỏi xác nhận). Học viên Đã kết thúc: hộp báo `--warnBg`, ẩn "Tạo phase mới" và "Xoá phase".
- **Hồ sơ học viên**: thêm link "Giáo án" kiểu nút phụ 44px đầu nhóm nút header.

Helper dùng chung cho Task 7–8 (giữ đúng tên): `plans.api.ts`, `plan.models.ts`, `dose.ts`. `problemCode`/`problemTitle` dùng lại từ `../exercises/exercises.api` (không nhân bản).

**Files:**
- Create: `frontend/projects/admin/src/app/plans/plan.models.ts`, `plan.models.spec.ts`
- Create: `frontend/projects/admin/src/app/plans/dose.ts`, `dose.spec.ts`
- Create: `frontend/projects/admin/src/app/plans/plans.api.ts`, `plans.api.spec.ts`
- Create: `frontend/projects/admin/src/app/plans/phase-list.component.ts`, `phase-list.component.spec.ts`
- Create: `frontend/projects/admin/src/app/shell/viewed-student.ts`, `viewed-student.spec.ts`
- Modify: `frontend/projects/admin/src/app/shell/admin-shell.component.ts`, `admin-shell.component.spec.ts`
- Modify: `frontend/projects/admin/src/app/students/student-profile.component.html`, `student-profile.component.scss`, `student-profile.component.spec.ts`
- Modify: `frontend/projects/admin/src/app/app.routes.ts`

**Interfaces:**
- Consumes: Task 1–4 — `GET /api/admin/students/{studentId}/phases` → `200 [{ id, name, startDate, endDate, weeks, status }]` (ngày `yyyy-MM-dd`, theo ngày bắt đầu), `404 student.not_found`; `POST /api/admin/students/{studentId}/phases` `{ name, startDate, weeks, sessionsPerWeek, goal?, scheduleNote? }` → `201 PhaseDetailDto`, `400 phase.*`, `409 phase.overlaps` "Trùng ngày với phase {tên} ({từ}–{đến}).", `409 phase.student_ended` "Học viên đã kết thúc coaching."; `GET /api/admin/phases/{id}` → `PhaseDetailDto`; `PUT /api/admin/phases/{id}` (+ `sessions`, `version`) → `200`; `DELETE /api/admin/phases/{id}` → `204`, `409 phase.not_draft|phase.student_ended`; `GET /api/admin/phase-exercise-defaults/{exerciseId}` → `200 { exerciseId, name, muscleGroup, equipment, videoUrl, sets, reps, rir, rpe, restSeconds }`. ProblemDetails có `code` + `title`. F02 — `StudentsApi.get`, `StudentDetail` (`fullName`, `coachingStatus`), `AdminShellComponent`, `StudentProfileComponent`; shared — `StatusBadgeComponent`, `initialsOf`, `AuthService.apiUrl`; F03 — `problemCode`, `problemTitle`.
- Produces (Task 7–8 dùng lại nguyên tên):
  - `PlansApi` — `listPhases(studentId)`, `createPhase(studentId, body)`, `getPhase(id)`, `savePhase(id, body)`, `deletePhase(id)`, `exerciseDefaults(exerciseId)`.
  - `plan.models.ts` — types `PhaseStatus`, `PhaseListItem`, `WeekRange`, `SessionExercise`, `PhaseSession`, `PhaseDetail`, `PhaseInfoBody`, `CreatePhaseBody`, `SessionExerciseBody`, `SessionBody`, `SavePhaseBody`, `PhaseExerciseDefaults`; hằng `SESSION_TYPES` (`{ code, muscles }` × 13), `SETS_OPTIONS`, `REPS_OPTIONS`, `RIR_OPTIONS`, `RPE_OPTIONS`, `REST_OPTIONS`, `DURATION_OPTIONS`, `WEEK_OPTIONS`, `SESSIONS_PER_WEEK_OPTIONS`, `WEEKDAY_LABELS` (`'Thứ 2'…'Chủ nhật'`, index 0 = Thứ Hai = `weekday` của API), `DEFAULT_DOSE`, `PHASE_STATUS_LABEL`, `PHASE_STATUS_TONE`, `STUDENT_ENDED_NOTICE`; hàm `defaultMuscles(code)`, `formatDayMonth`, `formatDateRange`, `addDays`, `phaseEndDate`, `todayIso`, `toSessionBody`, `toSaveBody` (Task 8: GET phase → `toSaveBody` → push buổi mới → PUT).
  - `dose.ts` — `rpeFromRir`, `rirFromRpe`, `displayRange` ("8-10" → "8–10"), `restLabel` (120 → "120s").
  - `viewedStudentId(url)`; route `/hoc-vien/:id/giao-an` (`PhaseListComponent`); rail `.viewing` với link "Hồ sơ", "Giáo án".
  - Selector cho Task 9: H1 "Giáo án", nút "Tạo phase mới", nhãn "Tên phase" / "Ngày bắt đầu" / "Số tuần của phase" / "Số buổi tập mỗi tuần", nút "Tạo phase"; `li.phase` có link tên phase.

- [x] **Step 1: Viết spec cho models, liều, API, viewedStudentId**

`frontend/projects/admin/src/app/plans/dose.spec.ts`:
```ts
import { describe, expect, it } from 'vitest';
import { displayRange, restLabel, rirFromRpe, rpeFromRir } from './dose';
import { RIR_OPTIONS, RPE_OPTIONS } from './plan.models';

// @BR-f05a-phase-buoi-tap-026: RPE = 10 − RIR cho từng đầu khoảng, giữ thứ tự thấp–cao
describe('rpeFromRir / rirFromRpe', () => {
  it.each([
    ['0', '10'], ['1', '9'], ['2', '8'], ['3', '7'], ['4', '6'],
    ['0-1', '9-10'], ['1-2', '8-9'], ['2-3', '7-8'],
  ])('RIR %s ↔ RPE %s', (rir, rpe) => {
    expect(rpeFromRir(rir)).toBe(rpe);
    expect(rirFromRpe(rpe)).toBe(rir);
  });

  it('maps every RIR option onto an RPE option and back', () => {
    for (const rir of RIR_OPTIONS) {
      expect(RPE_OPTIONS).toContain(rpeFromRir(rir));
      expect(rirFromRpe(rpeFromRir(rir))).toBe(rir);
    }
  });

  it.each(['', 'AMRAP', '1–2'])('returns empty for "%s" (not a hyphen code)', (code) => {
    expect(rpeFromRir(code)).toBe('');
  });
});

describe('displayRange / restLabel', () => {
  it.each([['8-10', '8–10'], ['1-2', '1–2'], ['AMRAP', 'AMRAP'], ['2', '2']])('shows %s as %s', (code, text) => {
    expect(displayRange(code)).toBe(text);
  });

  it('shows rest seconds like the prototype', () => {
    expect(restLabel(120)).toBe('120s');
  });
});
```

`frontend/projects/admin/src/app/plans/plan.models.spec.ts`:
```ts
import { describe, expect, it } from 'vitest';
import {
  PhaseDetail, SESSION_TYPES, WEEKDAY_LABELS, addDays, defaultMuscles, formatDateRange, formatDayMonth, phaseEndDate, toSaveBody, todayIso,
} from './plan.models';

describe('plan dates', () => {
  it('formats DateOnly as dd/MM and a range with an en dash', () => {
    expect(formatDayMonth('2026-11-30')).toBe('30/11');
    expect(formatDateRange('2026-11-30', '2026-12-27')).toBe('30/11–27/12');
  });

  // @BR-f05a-phase-buoi-tap-007: hiển thị ngày kết thúc trước khi lưu = bắt đầu + 7×số tuần − 1
  it('computes the end date across months and years', () => {
    expect(phaseEndDate('2026-11-30', 4)).toBe('2026-12-27');
    expect(phaseEndDate('2026-12-28', 1)).toBe('2027-01-03');
    expect(addDays('2026-12-30', 3)).toBe('2027-01-02');
  });

  it('gives today as yyyy-MM-dd in local time', () => {
    expect(todayIso(new Date(2026, 0, 5, 23, 30))).toBe('2026-01-05');
  });
});

describe('session types', () => {
  // @BR-f05a-phase-buoi-tap-018: 13 kiểu buổi; nhóm cơ gợi ý theo STYPES của prototype
  it('lists the 13 codes in prototype order with their default muscles', () => {
    expect(SESSION_TYPES.map((t) => t.code)).toEqual([
      'PUSH', 'PULL', 'LEGS', 'UPPER', 'LOWER', 'FULL BODY', 'POS', 'ANT', 'ARMS', 'CHEST + BACK', 'SHOULDERS + ARMS', 'GLUTES', 'QUADS',
    ]);
    expect(defaultMuscles('LEGS')).toBe('Đùi trước + Đùi sau + Mông + Bắp chân');
    expect(defaultMuscles('SHOULDERS + ARMS')).toBe('Vai + Tay');
    expect(defaultMuscles('')).toBeNull();
  });

  it('labels weekdays Monday first like the prototype', () => {
    expect(WEEKDAY_LABELS).toEqual(['Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7', 'Chủ nhật']);
  });
});

describe('toSaveBody', () => {
  it('turns a phase into a full PUT body, keeping ids and sending RIR only', () => {
    const detail: PhaseDetail = {
      id: 'p1', studentId: 's1', name: 'PPL', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 3,
      goal: null, scheduleNote: 'Nghỉ CN', status: 'Draft', weekRanges: [], version: 'AAAAAAAAB9E=',
      sessions: [{
        id: 'ss1', position: 1, name: 'Push A', type: 'PUSH', muscleGroups: 'Ngực', durationMinutes: 60, note: null, weekday: 0,
        exercises: [{
          id: 'se1', position: 1, exerciseId: 'x1', name: 'Bench', muscleGroup: 'Ngực', equipment: 'Barbell', videoUrl: null,
          sets: 3, reps: '6-8', rir: '1-2', rpe: '8-9', restSeconds: 150, note: 'Chậm',
        }],
      }],
    };

    expect(toSaveBody(detail)).toEqual({
      name: 'PPL', startDate: '2026-11-30', weeks: 4, sessionsPerWeek: 3, goal: null, scheduleNote: 'Nghỉ CN', version: 'AAAAAAAAB9E=',
      sessions: [{
        id: 'ss1', name: 'Push A', type: 'PUSH', muscleGroups: 'Ngực', durationMinutes: 60, note: null, weekday: 0,
        exercises: [{ id: 'se1', exerciseId: 'x1', sets: 3, reps: '6-8', rir: '1-2', restSeconds: 150, note: 'Chậm' }],
      }],
    });
  });
});
```

`frontend/projects/admin/src/app/plans/plans.api.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { PlansApi } from './plans.api';

describe('PlansApi', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    return { api: TestBed.inject(PlansApi), http: TestBed.inject(HttpTestingController) };
  }

  it('calls the contract routes', () => {
    const { api, http } = setup();
    const info = { name: 'PPL', startDate: '2026-11-30', weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null };

    api.listPhases('s1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/students/s1/phases' }).flush([]);

    api.createPhase('s1', info).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/students/s1/phases' }).request.body).toEqual(info);

    api.getPhase('p1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1' });

    const body = { ...info, sessions: [], version: 'v1' };
    api.savePhase('p1', body).subscribe();
    expect(http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' }).request.body).toEqual(body);

    api.deletePhase('p1').subscribe();
    http.expectOne({ method: 'DELETE', url: '/api/admin/phases/p1' });

    api.exerciseDefaults('x1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/phase-exercise-defaults/x1' });
    http.verify();
  });
});
```

`frontend/projects/admin/src/app/shell/viewed-student.spec.ts`:
```ts
import { describe, expect, it } from 'vitest';
import { viewedStudentId } from './viewed-student';

describe('viewedStudentId', () => {
  it.each([
    ['/hoc-vien/s1', 's1'],
    ['/hoc-vien/s1/sua', 's1'],
    ['/hoc-vien/s1/giao-an', 's1'],
    ['/hoc-vien/s1/giao-an/p1/them-buoi', 's1'],
    ['/hoc-vien/s1?tab=x', 's1'],
    ['/hoc-vien/s1#a', 's1'],
  ])('reads the student of %s', (url, id) => {
    expect(viewedStudentId(url)).toBe(id);
  });

  it.each(['/hoc-vien/moi', '/dashboard', '/thu-vien/bai-tap', '/', '/hoc-vien'])('has no student on %s', (url) => {
    expect(viewedStudentId(url)).toBeNull();
  });
});
```

- [x] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npm run test:ci`
Expected: FAIL — `Failed to resolve import "./dose"` / `"./plan.models"` / `"./plans.api"` / `"./viewed-student"`.

- [x] **Step 3: Viết models, liều, API, viewedStudentId**

`frontend/projects/admin/src/app/plans/plan.models.ts`:
```ts
import { BadgeTone } from '@coaching/shared';

/** F05a — khớp PhaseDtos (tech-design API Contracts). Ngày là DateOnly "yyyy-MM-dd"; reps/rir/rpe là mã dấu "-" ("8-10"), FE hiển thị "–". */
export type PhaseStatus = 'Draft' | 'Scheduled' | 'Running' | 'Ended';

/** GET /api/admin/students/{studentId}/phases — theo ngày bắt đầu rồi tên. */
export interface PhaseListItem {
  id: string;
  name: string;
  startDate: string;
  endDate: string;
  weeks: number;
  status: PhaseStatus;
}

export interface WeekRange {
  number: number;
  start: string;
  end: string;
}

/** Bài trong buổi = bản chụp thư viện lúc thêm (@BR-f05a-phase-buoi-tap-032) + liều. */
export interface SessionExercise {
  id: string;
  position: number;
  exerciseId: string;
  name: string;
  muscleGroup: string;
  equipment: string;
  videoUrl: string | null;
  sets: number;
  reps: string;
  rir: string;
  rpe: string;
  restSeconds: number;
  note: string | null;
}

/** `weekday`: 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp (@ADR-f05a-phase-buoi-tap-002). */
export interface PhaseSession {
  id: string;
  position: number;
  name: string;
  type: string | null;
  muscleGroups: string | null;
  durationMinutes: number | null;
  note: string | null;
  weekday: number | null;
  exercises: SessionExercise[];
}

/** GET /api/admin/phases/{id}. */
export interface PhaseDetail {
  id: string;
  studentId: string;
  name: string;
  startDate: string;
  endDate: string;
  weeks: number;
  sessionsPerWeek: number;
  goal: string | null;
  scheduleNote: string | null;
  status: PhaseStatus;
  weekRanges: WeekRange[];
  sessions: PhaseSession[];
  version: string;
}

/** Thông tin phase gửi lên (POST và phần đầu của PUT). `startDate` null → server báo phase.start_required. */
export interface PhaseInfoBody {
  name: string;
  startDate: string | null;
  weeks: number;
  sessionsPerWeek: number;
  goal: string | null;
  scheduleNote: string | null;
}

export type CreatePhaseBody = PhaseInfoBody;

/** Dòng không `id` = bài mới (server chụp thư viện). Chỉ gửi RIR — RPE suy ra ở server (@ADR-f05a-phase-buoi-tap-004). */
export interface SessionExerciseBody {
  id: string | null;
  exerciseId: string;
  sets: number | null;
  reps: string | null;
  rir: string | null;
  restSeconds: number | null;
  note: string | null;
}

export interface SessionBody {
  id: string | null;
  name: string;
  type: string | null;
  muscleGroups: string | null;
  durationMinutes: number | null;
  note: string | null;
  weekday: number | null;
  exercises: SessionExerciseBody[];
}

/** PUT /api/admin/phases/{id} — trọn phase + version (@ADR-f05a-phase-buoi-tap-003). */
export interface SavePhaseBody extends PhaseInfoBody {
  sessions: SessionBody[];
  version: string;
}

/** GET /api/admin/phase-exercise-defaults/{exerciseId} (@ADR-f05a-phase-buoi-tap-005). */
export interface PhaseExerciseDefaults {
  exerciseId: string;
  name: string;
  muscleGroup: string;
  equipment: string;
  videoUrl: string | null;
  sets: number;
  reps: string;
  rir: string;
  rpe: string;
  restSeconds: number;
}

// @BR-f05a-phase-buoi-tap-018: kiểu buổi + nhóm cơ gợi ý (STYPES của prototype AdSoanGiaoAn)
export const SESSION_TYPES: readonly { code: string; muscles: string }[] = [
  { code: 'PUSH', muscles: 'Ngực + Vai + Tay sau' },
  { code: 'PULL', muscles: 'Lưng + Vai sau + Tay trước' },
  { code: 'LEGS', muscles: 'Đùi trước + Đùi sau + Mông + Bắp chân' },
  { code: 'UPPER', muscles: 'Ngực + Lưng + Vai + Tay' },
  { code: 'LOWER', muscles: 'Đùi trước + Đùi sau + Mông' },
  { code: 'FULL BODY', muscles: 'Toàn thân' },
  { code: 'POS', muscles: 'Vai sau + Đùi sau + Mông' },
  { code: 'ANT', muscles: 'Ngực + Vai trước + Đùi trước' },
  { code: 'ARMS', muscles: 'Tay trước + Tay sau' },
  { code: 'CHEST + BACK', muscles: 'Ngực + Lưng' },
  { code: 'SHOULDERS + ARMS', muscles: 'Vai + Tay' },
  { code: 'GLUTES', muscles: 'Mông + Đùi sau' },
  { code: 'QUADS', muscles: 'Đùi trước + Bắp chân' },
];

export function defaultMuscles(code: string | null): string | null {
  return SESSION_TYPES.find((t) => t.code === code)?.muscles ?? null;
}

// Bộ giá trị liều (@BR-f05a-phase-buoi-tap-023 → 027), mã "-" như API
export const SETS_OPTIONS: readonly number[] = [1, 2, 3, 4, 5, 6];
export const REPS_OPTIONS: readonly string[] = ['5-6', '6-8', '8-10', '8-12', '10-12', '12-15', '15-20', '20-30', 'AMRAP'];
export const RIR_OPTIONS: readonly string[] = ['0', '1', '2', '3', '4', '0-1', '1-2', '2-3'];
export const RPE_OPTIONS: readonly string[] = ['6', '7', '8', '9', '10', '7-8', '8-9', '9-10'];
export const REST_OPTIONS: readonly number[] = [45, 60, 90, 120, 150, 180, 240];
export const DURATION_OPTIONS: readonly number[] = [45, 60, 75];
/** @BR-f05a-phase-buoi-tap-005: 1–52 tuần. */
export const WEEK_OPTIONS: readonly number[] = Array.from({ length: 52 }, (_, i) => i + 1);
/** @BR-f05a-phase-buoi-tap-012: 1–7 buổi mỗi tuần. */
export const SESSIONS_PER_WEEK_OPTIONS: readonly number[] = [1, 2, 3, 4, 5, 6, 7];
/** Index = `weekday` của API (0 = Thứ Hai). Nhãn theo DOW của prototype. */
export const WEEKDAY_LABELS: readonly string[] = ['Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7', 'Chủ nhật'];

/** @BR-f05a-phase-buoi-tap-034: liều mặc định khi thư viện không có giá trị hợp lệ (3 / 8–10 / 1–2 / 120). */
export const DEFAULT_DOSE = { sets: 3, reps: '8-10', rir: '1-2', restSeconds: 120 } as const;

export const PHASE_STATUS_LABEL: Record<PhaseStatus, string> = {
  Draft: 'Nháp',
  Scheduled: 'Đã lên lịch',
  Running: 'Đang chạy',
  Ended: 'Đã kết thúc',
};

export const PHASE_STATUS_TONE: Record<PhaseStatus, BadgeTone> = { Draft: 'paused', Scheduled: 'warn', Running: 'ok', Ended: 'ended' };

/** @BR-f05a-phase-buoi-tap-031: học viên Đã kết thúc thì chỉ xem. */
export const STUDENT_ENDED_NOTICE = 'Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase.';

const pad = (n: number) => String(n).padStart(2, '0');

/** "2026-11-30" → "30/11". */
export function formatDayMonth(date: string): string {
  const [, month, day] = date.split('-');
  return `${day}/${month}`;
}

/** "30/11–27/12" (định dạng tuần CLAUDE.md). */
export function formatDateRange(start: string, end: string): string {
  return `${formatDayMonth(start)}–${formatDayMonth(end)}`;
}

/** Cộng ngày trên DateOnly, không lệch múi giờ. */
export function addDays(date: string, days: number): string {
  const [y, m, d] = date.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10);
}

/** @BR-f05a-phase-buoi-tap-007 (hiển thị trước khi lưu; server là nguồn chuẩn). */
export function phaseEndDate(start: string, weeks: number): string {
  return addDays(start, 7 * weeks - 1);
}

export function todayIso(now: Date = new Date()): string {
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;
}

export function toSessionBody(s: PhaseSession): SessionBody {
  return {
    id: s.id, name: s.name, type: s.type, muscleGroups: s.muscleGroups, durationMinutes: s.durationMinutes, note: s.note, weekday: s.weekday,
    exercises: s.exercises.map((e) => ({
      id: e.id, exerciseId: e.exerciseId, sets: e.sets, reps: e.reps, rir: e.rir, restSeconds: e.restSeconds, note: e.note,
    })),
  };
}

/** Bản phase hiện tại thành body PUT (Task 8: thêm buổi = GET → toSaveBody → push → PUT). */
export function toSaveBody(d: PhaseDetail): SavePhaseBody {
  return {
    name: d.name, startDate: d.startDate, weeks: d.weeks, sessionsPerWeek: d.sessionsPerWeek, goal: d.goal, scheduleNote: d.scheduleNote,
    version: d.version, sessions: d.sessions.map(toSessionBody),
  };
}
```

`frontend/projects/admin/src/app/plans/dose.ts`:
```ts
const CODE = /^\d+(-\d+)?$/;

/** Mỗi đầu khoảng thành 10 − x, xếp thấp–cao: "1-2" ↔ "8-9". */
function flip(code: string): string {
  if (!CODE.test(code)) return '';
  return code.split('-').map((x) => 10 - Number(x)).sort((a, b) => a - b).join('-');
}

// @BR-f05a-phase-buoi-tap-026: nhập một chỉ số, chỉ số còn lại tự tính (RIR + RPE = 10)
export function rpeFromRir(rir: string): string {
  return flip(rir);
}

export function rirFromRpe(rpe: string): string {
  return flip(rpe);
}

/** Mã API "8-10" → "8–10" như prototype. */
export function displayRange(code: string): string {
  return code.replace('-', '–');
}

/** 120 → "120s" (REST của prototype). */
export function restLabel(seconds: number): string {
  return `${seconds}s`;
}
```

`frontend/projects/admin/src/app/plans/plans.api.ts`:
```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { CreatePhaseBody, PhaseDetail, PhaseExerciseDefaults, PhaseListItem, SavePhaseBody } from './plan.models';

/** F05a — PhasesController (AdminOnly, NFR-f05a-phase-buoi-tap-002). */
@Injectable({ providedIn: 'root' })
export class PlansApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  private url(path: string): string {
    return this.auth.apiUrl(`/api/admin${path}`);
  }

  listPhases(studentId: string): Observable<PhaseListItem[]> {
    return this.http.get<PhaseListItem[]>(this.url(`/students/${studentId}/phases`));
  }

  createPhase(studentId: string, body: CreatePhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/students/${studentId}/phases`), body);
  }

  getPhase(id: string): Observable<PhaseDetail> {
    return this.http.get<PhaseDetail>(this.url(`/phases/${id}`));
  }

  savePhase(id: string, body: SavePhaseBody): Observable<PhaseDetail> {
    return this.http.put<PhaseDetail>(this.url(`/phases/${id}`), body);
  }

  deletePhase(id: string): Observable<void> {
    return this.http.delete<void>(this.url(`/phases/${id}`));
  }

  exerciseDefaults(exerciseId: string): Observable<PhaseExerciseDefaults> {
    return this.http.get<PhaseExerciseDefaults>(this.url(`/phase-exercise-defaults/${exerciseId}`));
  }
}
```

`frontend/projects/admin/src/app/shell/viewed-student.ts`:
```ts
const STUDENT_URL = /^\/hoc-vien\/([^/?#]+)/;

/** Học viên đang xem theo URL `/hoc-vien/:id/**`; `/hoc-vien/moi` (tạo hồ sơ) và route khác → null. */
export function viewedStudentId(url: string): string | null {
  const match = STUDENT_URL.exec(url);
  if (!match || match[1] === 'moi') return null;
  return decodeURIComponent(match[1]);
}
```

- [x] **Step 4: Chạy — kỳ vọng PASS (helper)**

Run: `cd frontend && npm run test:ci`
Expected: PASS — `dose`, `plan dates`, `session types`, `toSaveBody`, `PlansApi`, `viewedStudentId` xanh; spec cũ không đổi.

- [x] **Step 5: Viết spec màn Giáo án, khối rail, nút Giáo án trên hồ sơ**

`frontend/projects/admin/src/app/plans/phase-list.component.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { CoachingStatus } from '../students/student.models';
import { PhaseListComponent } from './phase-list.component';
import { PhaseListItem } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const LIST = '/api/admin/students/s1/phases';

const draft: PhaseListItem = { id: 'p1', name: 'PPL + Upper', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, status: 'Draft' };
const draft2: PhaseListItem = { id: 'p2', name: 'Cut', startDate: '2026-12-28', endDate: '2027-02-21', weeks: 8, status: 'Draft' };

describe('PhaseListComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  async function setup(phases: PhaseListItem[] = [draft, draft2], coachingStatus: CoachingStatus = 'Active') {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(PhaseListComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(LIST).flush(phases);
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân', coachingStatus });
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const button = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const fill = (selector: string, value: string) => {
      const c = el.querySelector(selector) as HTMLInputElement | HTMLSelectElement;
      c.value = value;
      c.dispatchEvent(new Event(c instanceof HTMLSelectElement ? 'change' : 'input'));
      fixture.detectChanges();
    };
    return { fixture, http, el, render, button, fill, navigate };
  }

  it('lists the phases with date range, weeks and the draft label', async () => {
    const { el } = await setup();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Giáo án');
    expect(el.querySelector('.lead')?.textContent?.trim()).toBe('Giáo án của Phạm Hoàng Quân.');
    expect(el.querySelector('.crumbs a')?.textContent?.trim()).toBe('Phạm Hoàng Quân');
    const rows = [...el.querySelectorAll('li.phase')];
    expect(rows.map((r) => r.querySelector('a')?.textContent?.trim())).toEqual(['PPL + Upper', 'Cut']);
    expect(rows[0].querySelector('a')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/p1');
    expect(rows[0].querySelector('.meta')?.textContent?.trim()).toBe('30/11–27/12 · 4 tuần');
    expect(rows[1].querySelector('.meta')?.textContent?.trim()).toBe('28/12–21/02 · 8 tuần');
    expect(rows[0].querySelector('dbx-status-badge')?.textContent?.trim()).toBe('Nháp');
  });

  it('shows the empty state when the student has no phase', async () => {
    const { el } = await setup([]);

    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Chưa có phase nào. Bấm Tạo phase mới để bắt đầu.');
  });

  // @BR-f05a-phase-buoi-tap-002: phase mới là Nháp → vào Soạn phase
  it('creates a phase from the inline form then opens the editor', async () => {
    const { el, http, button, fill, render, navigate } = await setup();

    button('Tạo phase mới')!.click();
    await render();
    expect(el.querySelector('form h2')?.textContent?.trim()).toBe('Phase mới');
    expect(button('Tạo phase mới')).toBeUndefined();
    fill('#np-name', '  Phase 3  ');
    fill('#np-start', '2027-03-01');
    fill('#np-weeks', '6');
    fill('#np-n', '5');
    el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));

    const req = http.expectOne({ method: 'POST', url: LIST });
    expect(req.request.body).toEqual({ name: 'Phase 3', startDate: '2027-03-01', weeks: 6, sessionsPerWeek: 5, goal: null, scheduleNote: null });
    req.flush({ id: 'p9' });
    await render();
    expect(navigate).toHaveBeenCalledWith(['/hoc-vien', 's1', 'giao-an', 'p9']);
  });

  // @BR-f05a-phase-buoi-tap-008: câu báo của server giữ nguyên
  it('keeps the form open with the server message when creating fails', async () => {
    const { el, http, button, fill, render, navigate } = await setup();
    button('Tạo phase mới')!.click();
    await render();
    fill('#np-name', 'Phase 3');

    el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    http.expectOne({ method: 'POST', url: LIST }).flush(
      { code: 'phase.overlaps', title: 'Trùng ngày với phase Phase 1 (30/11–27/12).' },
      { status: 409, statusText: 'Conflict' },
    );
    await render();

    expect(el.querySelector('form [role="alert"]')?.textContent?.trim()).toBe('Trùng ngày với phase Phase 1 (30/11–27/12).');
    expect(navigate).not.toHaveBeenCalled();
    button('Huỷ')!.click();
    await render();
    expect(el.querySelector('form')).toBeNull();
  });

  // @BR-f05a-phase-buoi-tap-030
  it('deletes a draft after confirmation and reloads the list', async () => {
    const { el, http, button, render } = await setup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);

    button('Xoá phase')!.click();
    expect(confirm).toHaveBeenCalledWith('Xoá phase nháp "PPL + Upper"? Không hoàn tác được.');
    http.expectNone({ method: 'DELETE' });

    button('Xoá phase')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/admin/phases/p1' }).flush(null, { status: 204, statusText: 'No Content' });
    await render();
    http.expectOne(LIST).flush([draft2]);
    await render();

    expect(el.querySelector('.msg.ok')?.textContent?.trim()).toBe('Đã xoá phase PPL + Upper.');
    expect([...el.querySelectorAll('li.phase a')].map((a) => a.textContent?.trim())).toEqual(['Cut']);
  });

  // @BR-f05a-phase-buoi-tap-031
  it('is read-only for a student whose coaching has ended', async () => {
    const { el, button } = await setup([draft], 'Ended');

    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase.');
    expect(button('Tạo phase mới')).toBeUndefined();
    expect(button('Xoá phase')).toBeUndefined();
    expect(el.querySelector('li.phase a')).not.toBeNull();
  });

  it('offers a reload when the list cannot be loaded', async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhaseListComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(LIST).flush('boom', { status: 500, statusText: 'Server Error' });
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân', coachingStatus: 'Active' });
    await settle();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Không tải được giáo án.');
    ([...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Tải lại') as HTMLButtonElement).click();
    http.expectOne(LIST).flush([draft]);
    await settle();
    fixture.detectChanges();
    expect(el.querySelectorAll('li.phase').length).toBe(1);
  });
});
```

`frontend/projects/admin/src/app/shell/admin-shell.component.spec.ts` — thêm vào cuối `describe`:
```ts
  it('shows the viewed student block with Hồ sơ and Giáo án on student routes only', async () => {
    const { fixture, http, el } = setup([
      { path: 'dashboard', component: BlankPage },
      { path: 'hoc-vien/moi', component: BlankPage },
      { path: 'hoc-vien/:id', component: BlankPage },
      { path: 'hoc-vien/:id/giao-an', component: BlankPage },
      { path: 'hoc-vien/:id/giao-an/:phaseId', component: BlankPage },
    ]);
    const router = TestBed.inject(Router);
    const block = () => el.querySelector('nav[aria-label="Admin"] .viewing');
    const current = () => [...el.querySelectorAll('.viewing a[aria-current="page"]')].map((a) => a.textContent?.trim());

    await router.navigateByUrl('/hoc-vien/s1/giao-an');
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(block()?.querySelector('.cap')?.textContent?.trim()).toBe('Đang xem học viên');
    expect(block()?.querySelector('.name')?.textContent?.trim()).toBe('Phạm Hoàng Quân');
    expect(block()?.querySelector('.ava')?.textContent?.trim()).toBe('PQ');
    expect([...block()!.querySelectorAll('a')].map((a) => [a.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['Hồ sơ', '/hoc-vien/s1'],
      ['Giáo án', '/hoc-vien/s1/giao-an'],
    ]);
    expect(current()).toEqual(['Giáo án']);

    await router.navigateByUrl('/hoc-vien/s1/giao-an/p1');
    await fixture.whenStable();
    expect(current()).toEqual(['Giáo án']);

    await router.navigateByUrl('/hoc-vien/s1');
    await fixture.whenStable();
    http.expectNone('/api/admin/students/s1'); // cùng học viên → không tải lại tên
    expect(current()).toEqual(['Hồ sơ']);

    await router.navigateByUrl('/hoc-vien/moi');
    await fixture.whenStable();
    expect(block()).toBeNull();

    await router.navigateByUrl('/dashboard');
    await fixture.whenStable();
    expect(block()).toBeNull();
  });
```

`frontend/projects/admin/src/app/students/student-profile.component.spec.ts` — thêm vào cuối `describe`:
```ts
  it('links to the student plan from the header', async () => {
    const { el } = await setup();

    const link = [...el.querySelectorAll('.head-actions a')].find((a) => a.textContent?.trim() === 'Giáo án');
    expect(link?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an');
  });
```

- [x] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npm run test:ci`
Expected: FAIL — `Failed to resolve import "./phase-list.component"`; `AdminShellComponent` test mới fail (`.viewing` null); `StudentProfileComponent` test mới fail (không có link "Giáo án").

- [x] **Step 7: Viết màn Giáo án, khối rail, nút hồ sơ, route**

`frontend/projects/admin/src/app/plans/phase-list.component.ts`:
```ts
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { StatusBadgeComponent } from '@coaching/shared';
import { firstValueFrom } from 'rxjs';
import { problemTitle } from '../exercises/exercises.api';
import { StudentDetail } from '../students/student.models';
import { StudentsApi } from '../students/students.api';
import {
  PHASE_STATUS_LABEL, PHASE_STATUS_TONE, PhaseListItem, SESSIONS_PER_WEEK_OPTIONS, STUDENT_ENDED_NOTICE, WEEK_OPTIONS, formatDateRange, todayIso,
} from './plan.models';
import { PlansApi } from './plans.api';

/** Màn Giáo án (*suy ra*, tech-design UI): danh sách phase + tạo phase nháp + xoá nháp. */
@Component({
  selector: 'app-phase-list',
  imports: [RouterLink, StatusBadgeComponent],
  template: `
    <nav aria-label="Đường dẫn" class="crumbs">
      <a [routerLink]="['/hoc-vien', id()]">{{ student()?.fullName ?? 'Học viên' }}</a><span aria-hidden="true">/</span><span class="here">Giáo án</span>
    </nav>

    <header class="head">
      <div>
        <h1>Giáo án</h1>
        @if (student(); as s) {
          <p class="lead">Giáo án của {{ s.fullName }}.</p>
        }
      </div>
      @if (!readOnly() && !creating()) {
        <button type="button" class="primary" (click)="openCreate()">Tạo phase mới</button>
      }
    </header>

    @if (readOnly()) {
      <p class="msg" role="status">{{ endedNotice }}</p>
    }
    @if (notice(); as n) {
      <p class="msg" [class.ok]="n.ok" role="status">{{ n.text }}</p>
    }

    @if (creating()) {
      <form class="card" aria-labelledby="h-new" (submit)="$event.preventDefault(); create()">
        <h2 id="h-new">Phase mới</h2>
        <div class="grid">
          <div class="field">
            <label for="np-name">Tên phase</label>
            <input id="np-name" class="ctl" maxlength="100" [value]="name()" (input)="name.set($any($event.target).value)">
          </div>
          <div class="field">
            <label for="np-start">Ngày bắt đầu</label>
            <input id="np-start" class="ctl" type="date" [value]="startDate()" (input)="startDate.set($any($event.target).value)">
          </div>
          <div class="field">
            <label for="np-weeks">Số tuần của phase</label>
            <select id="np-weeks" class="ctl" (change)="weeks.set(+$any($event.target).value)">
              @for (w of weekOptions; track w) {
                <option [value]="w" [selected]="w === weeks()">{{ w }} tuần</option>
              }
            </select>
          </div>
          <div class="field">
            <label for="np-n">Số buổi tập mỗi tuần</label>
            <select id="np-n" class="ctl" (change)="sessionsPerWeek.set(+$any($event.target).value)">
              @for (n of sessionOptions; track n) {
                <option [value]="n" [selected]="n === sessionsPerWeek()">{{ n }} buổi</option>
              }
            </select>
          </div>
        </div>
        @if (formError(); as e) {
          <p class="msg" role="alert">{{ e }}</p>
        }
        <div class="actions">
          <button type="submit" class="primary" [disabled]="busy()">Tạo phase</button>
          <button type="button" class="secondary" (click)="creating.set(false)">Huỷ</button>
        </div>
      </form>
    }

    @if (failed()) {
      <p class="msg" role="alert">Không tải được giáo án. <button type="button" class="reload" (click)="load()">Tải lại</button></p>
    }
    @if (phases(); as list) {
      @if (list.length === 0) {
        <p class="empty">{{ readOnly() ? 'Chưa có phase nào.' : 'Chưa có phase nào. Bấm Tạo phase mới để bắt đầu.' }}</p>
      } @else {
        <ul class="list">
          @for (p of list; track p.id) {
            <li class="phase">
              <div class="info">
                <a class="pname" [routerLink]="['/hoc-vien', id(), 'giao-an', p.id]">{{ p.name }}</a>
                <span class="meta num">{{ range(p) }} · {{ p.weeks }} tuần</span>
              </div>
              <dbx-status-badge [tone]="statusTone[p.status]" [dense]="true">{{ statusLabel[p.status] }}</dbx-status-badge>
              @if (p.status === 'Draft' && !readOnly()) {
                <button type="button" class="danger" [disabled]="busy()" (click)="remove(p)">Xoá phase</button>
              }
            </li>
          }
        </ul>
      }
    }
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: 22px; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 44px) 48px; } // AdSoanGiaoAn main
    .crumbs { font-size: 14px; color: var(--muted); display: flex; gap: 8px; flex-wrap: wrap; }
    .crumbs a { color: var(--muted); }
    .crumbs .here { color: var(--ink); }
    .head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 16px; align-items: flex-end; }
    h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 43px; line-height: 1.05; }
    .lead { margin: 6px 0 0; font-size: 14px; color: var(--ink2); }
    .primary { display: inline-flex; align-items: center; height: 44px; padding: 0 20px; border-radius: 999px; border: 0; background: var(--primary);
      color: var(--onPrimary); font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .secondary { height: 44px; padding: 0 22px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
      font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .primary:disabled, .danger:disabled { opacity: .6; cursor: default; }
    .card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 20px; display: flex; flex-direction: column; gap: 16px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 28px; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px; }
    .field { display: flex; flex-direction: column; gap: 6px; }
    label { font-size: 14px; font-weight: 600; }
    .ctl { height: 44px; border-radius: 12px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 10px;
      font: inherit; font-size: 15px; box-sizing: border-box; width: 100%; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
    .msg.ok { background: var(--okBg); color: var(--okInk); }
    .reload { margin-left: 8px; height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
      color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
    .list { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 10px; }
    .phase { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; flex-wrap: wrap;
      align-items: center; gap: 12px; }
    .info { flex: 1 1 240px; min-width: 0; display: flex; flex-direction: column; gap: 4px; }
    .pname { font-size: 16px; font-weight: 600; text-decoration: none; }
    .meta { font-size: 13px; color: var(--muted); }
    .danger { height: 40px; padding: 0 12px; border: 0; background: transparent; color: var(--alert); font: inherit; font-weight: 600;
      font-size: 14px; text-decoration: underline; cursor: pointer; }
    @media (max-width: 879.98px) { h1 { font-size: 38px; } }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseListComponent implements OnInit {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();

  private readonly api = inject(PlansApi);
  private readonly students = inject(StudentsApi);
  private readonly router = inject(Router);

  protected readonly student = signal<StudentDetail | null>(null);
  protected readonly phases = signal<PhaseListItem[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);
  protected readonly creating = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly notice = signal<{ ok: boolean; text: string } | null>(null);
  // @BR-f05a-phase-buoi-tap-031
  protected readonly readOnly = computed(() => this.student()?.coachingStatus === 'Ended');

  protected readonly name = signal('');
  protected readonly startDate = signal(todayIso());
  protected readonly weeks = signal(4);
  protected readonly sessionsPerWeek = signal(4);

  protected readonly weekOptions = WEEK_OPTIONS;
  protected readonly sessionOptions = SESSIONS_PER_WEEK_OPTIONS;
  protected readonly statusLabel = PHASE_STATUS_LABEL;
  protected readonly statusTone = PHASE_STATUS_TONE;
  protected readonly endedNotice = STUDENT_ENDED_NOTICE;

  ngOnInit(): void {
    void this.load();
    void this.loadStudent();
  }

  protected range(p: PhaseListItem): string {
    return formatDateRange(p.startDate, p.endDate);
  }

  protected async load(): Promise<void> {
    try {
      this.phases.set(await firstValueFrom(this.api.listPhases(this.id())));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }

  protected openCreate(): void {
    this.name.set('');
    this.startDate.set(todayIso());
    this.weeks.set(4);
    this.sessionsPerWeek.set(4);
    this.formError.set(null);
    this.notice.set(null);
    this.creating.set(true);
  }

  // @BR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-004 @BR-f05a-phase-buoi-tap-005: kiểm ở server, câu báo nguyên văn
  protected async create(): Promise<void> {
    this.formError.set(null);
    this.busy.set(true);
    try {
      const created = await firstValueFrom(this.api.createPhase(this.id(), {
        name: this.name().trim(),
        startDate: this.startDate() || null,
        weeks: this.weeks(),
        sessionsPerWeek: this.sessionsPerWeek(),
        goal: null,
        scheduleNote: null,
      }));
      await this.router.navigate(['/hoc-vien', this.id(), 'giao-an', created.id]);
    } catch (error) {
      this.formError.set(problemTitle(error, 'Không tạo được phase. Vui lòng thử lại.'));
    } finally {
      this.busy.set(false);
    }
  }

  // @BR-f05a-phase-buoi-tap-030
  protected async remove(p: PhaseListItem): Promise<void> {
    if (!window.confirm(`Xoá phase nháp "${p.name}"? Không hoàn tác được.`)) return;
    this.busy.set(true);
    this.notice.set(null);
    try {
      await firstValueFrom(this.api.deletePhase(p.id));
      this.notice.set({ ok: true, text: `Đã xoá phase ${p.name}.` });
    } catch (error) {
      this.notice.set({ ok: false, text: problemTitle(error, 'Không xoá được phase. Vui lòng thử lại.') });
    } finally {
      this.busy.set(false);
    }
    await this.load();
  }

  private async loadStudent(): Promise<void> {
    try {
      this.student.set(await firstValueFrom(this.students.get(this.id())));
    } catch {
      // Không có tên vẫn dùng được màn; server vẫn chặn học viên Đã kết thúc (409 phase.student_ended).
    }
  }
}
```

`frontend/projects/admin/src/app/shell/admin-shell.component.ts` — thay toàn bộ:
```ts
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { DomSanitizer } from '@angular/platform-browser';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService, ICONS, UserMenuComponent, initialsOf } from '@coaching/shared';
import { catchError, distinctUntilChanged, filter, map, of, startWith, switchMap } from 'rxjs';
import { StudentsApi } from '../students/students.api';
import { viewedStudentId } from './viewed-student';

interface CoachProfile { id: string; displayName: string; email: string; }

@Component({
  selector: 'app-admin-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, UserMenuComponent],
  template: `
    <div class="root">
      <aside class="rail">
        <div class="brand">
          <p class="sig">duobexiuuu</p>
          <p class="area muted">Khu vực coach</p>
        </div>
        <nav aria-label="Admin">
          <a routerLink="/dashboard" routerLinkActive ariaCurrentWhenActive="page">
            <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="homeIcon"></svg>Dashboard</a>
          @if (viewed(); as v) {
            <!-- Khối "Đang xem học viên" — prototype AdSoanGiaoAn; F05a chỉ có Hồ sơ + Giáo án -->
            <div class="viewing">
              <div class="who">
                <span aria-hidden="true" class="ava">{{ initials(v.name) }}</span>
                <span class="who-text"><span class="cap">Đang xem học viên</span><span class="name">{{ v.name }}</span></span>
              </div>
              <a class="sub" [routerLink]="['/hoc-vien', v.id]" routerLinkActive [routerLinkActiveOptions]="{ exact: true }"
                 ariaCurrentWhenActive="page">Hồ sơ</a>
              <a class="sub" [routerLink]="['/hoc-vien', v.id, 'giao-an']" routerLinkActive ariaCurrentWhenActive="page">Giáo án</a>
            </div>
          }
          <a routerLink="/hoc-vien/moi" routerLinkActive ariaCurrentWhenActive="page">
            <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="userPlusIcon"></svg>Tạo hồ sơ học viên</a>
          <a routerLink="/thu-vien/bai-tap" routerLinkActive ariaCurrentWhenActive="page">
            <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="dumbbellIcon"></svg>Thư viện bài tập</a>
          <a routerLink="/thu-vien/thuc-pham" routerLinkActive ariaCurrentWhenActive="page">
            <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="bowlIcon"></svg>Thư viện thực phẩm</a>
        </nav>
        <div class="user-block">
          <dbx-user-menu [name]="coachName() ?? auth.user()?.fullName ?? ''" roleLabel="Quản trị viên" />
        </div>
      </aside>
      <main><router-outlet /></main>
    </div>
  `,
  styles: `
    .root { min-height: 100vh; box-sizing: border-box; background: var(--bg); color: var(--ink); font-family: var(--font-body); display: flex; flex-wrap: wrap; }
    .rail { flex: 1 1 220px; max-width: 260px; min-width: 220px; box-sizing: border-box; background: var(--chrome);
      border-right: 1px solid var(--line); padding: 24px 16px; display: flex; flex-direction: column; gap: 28px; }
    .brand { padding: 0 8px; }
    .sig { margin: 0; font-family: var(--font-sig); font-size: 34px; color: var(--sig); line-height: 1; }
    .area { margin: 4px 0 0; font-size: 13px; color: var(--muted); }
    nav { display: flex; flex-direction: column; gap: 2px; }
    nav a { text-decoration: none; display: flex; align-items: center; gap: 10px; padding: 11px 12px; border-radius: 12px; font-size: 15px; font-weight: 600; }
    /* Khối "Đang xem học viên" — giá trị nguyên văn prototype AdSoanGiaoAn (#C9A9B8 = --coverMuted, #FCEFF4 = --coverInk, #24121D = --ink) */
    .viewing { margin: 4px 0 10px; border-radius: 14px; background: rgba(255, 255, 255, .05); padding: 10px 8px 8px; display: flex;
      flex-direction: column; gap: 1px; }
    .who { display: flex; align-items: center; gap: 9px; padding: 0 4px 8px; }
    .ava { width: 28px; height: 28px; flex-shrink: 0; border-radius: 50%; background: var(--sig); color: var(--ink); display: flex;
      align-items: center; justify-content: center; font-weight: 700; font-size: 11px; }
    .who-text { min-width: 0; }
    .cap { display: block; font-size: 11px; color: var(--coverMuted); }
    .name { display: block; font-size: 14px; font-weight: 700; color: var(--coverInk); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    nav a.sub { gap: 8px; padding: 7px 10px 7px 14px; border-radius: 10px; font-size: 13.5px; font-weight: 400; }
    .user-block { margin-top: auto; }
    /* Khung thôi: padding + gap do từng trang đặt theo đúng page trong prototype (router-outlet là phần tử con, không được là flex item có gap). */
    main { flex: 999 1 560px; min-width: 0; box-sizing: border-box; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminShellComponent {
  private readonly sanitizer = inject(DomSanitizer);
  private readonly router = inject(Router);
  private readonly students = inject(StudentsApi);
  protected readonly auth = inject(AuthService);
  protected readonly homeIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.home);
  protected readonly userPlusIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.userPlus);
  protected readonly dumbbellIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.dumbbell);
  protected readonly bowlIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.bowl);
  protected readonly initials = initialsOf;
  /** Tên coach lấy từ hệ thống (hồ sơ coach). */
  protected readonly coachName = toSignal(
    inject(HttpClient).get<CoachProfile>(this.auth.apiUrl('/api/admin/profile')).pipe(
      map((p) => p.displayName),
      catchError(() => of(null)),
    ),
    { initialValue: null },
  );
  /** Học viên đang xem theo URL `/hoc-vien/:id/**`; tên tải lại chỉ khi đổi học viên. */
  protected readonly viewed = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => viewedStudentId(e.urlAfterRedirects)),
      startWith(viewedStudentId(this.router.url)),
      distinctUntilChanged(),
      switchMap((id) => id === null
        ? of(null)
        : this.students.get(id).pipe(
            map((s) => ({ id, name: s.fullName })),
            catchError(() => of({ id, name: '' })),
            startWith({ id, name: '' }),
          )),
    ),
    { initialValue: null },
  );
}
```

`frontend/projects/admin/src/app/students/student-profile.component.html` — trong `<div class="head-actions">`, thêm dòng đầu tiên:
```html
      <a class="secondary plan-link" [routerLink]="['/hoc-vien', d.id, 'giao-an']">Giáo án</a>
```

`frontend/projects/admin/src/app/students/student-profile.component.scss` — thêm sau `.secondary { … }`:
```scss
.plan-link { box-sizing: border-box; display: inline-flex; align-items: center; text-decoration: none; }
.plan-link:hover { color: var(--ink); }
```

`frontend/projects/admin/src/app/app.routes.ts` — thêm sau route `hoc-vien/:id/sua`:
```ts
      // F05a: màn theo học viên dưới /hoc-vien/:id/… (@ADR-f02-ho-so-hoc-vien-008)
      {
        path: 'hoc-vien/:id/giao-an',
        loadComponent: () => import('./plans/phase-list.component').then((m) => m.PhaseListComponent),
        title: 'Giáo án — Khu vực coach',
      },
```

- [x] **Step 8: Chạy — kỳ vọng PASS**

Run: `cd frontend && npm run test:ci`
Expected: PASS — `PhaseListComponent` 7 test, `AdminShellComponent` 6 test, `StudentProfileComponent` (+1), helper Step 4 xanh; shared, client không đổi; không test nào failed.
Run: `cd frontend && npx ng build admin`
Expected: build thành công, có lazy chunk `phase-list-component`.

Kiểm tay (compose chạy Task 1–5): `docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait`, mở hồ sơ một học viên → "Giáo án", ở **390px** và **1280px**, đặt cạnh `docs/duobexiuuu-coaching-design.html#AdSoanGiaoAn`:
- Rail: khối nền mờ radius 14 ngay dưới "Dashboard"; avatar 28px hồng `--sig` chữ đậm 11px; "Đang xem học viên" 11px màu `#C9A9B8`; tên 14px 700 `#FCEFF4` (tên dài bị cắt "…"); "Hồ sơ", "Giáo án" 13.5px padding trái 14px; ở `/hoc-vien/:id/giao-an` chỉ "Giáo án" active (nền `rgba(255,92,157,.16)` + vạch trái `#FF5C9D`); ở `/hoc-vien/:id` chỉ "Hồ sơ" active; ở `/hoc-vien/moi`, `/dashboard`, `/thu-vien/*` không có khối.
- Hồ sơ: link "Giáo án" 44px viền `--field` đứng đầu nhóm nút header, không gạch chân.
- Giáo án 1280px: đường dẫn "{tên} / Giáo án"; H1 43px; "Tạo phase mới" 44px nền `--primary`; bấm → card "Phase mới" (H2 28px) 4 ô 44px trên một hàng; tạo với tên trống → hộp vàng câu báo server; tạo hợp lệ → sang `/hoc-vien/:id/giao-an/:phaseId`. Danh sách: card trắng viền `--line`, tên 16px 600 màu `--primary`, dòng "dd/MM–dd/MM · n tuần" 13px, nhãn "Nháp" nền `--pausedBg`; "Xoá phase" chữ `--alert` gạch chân → hộp xác nhận → hộp xanh "Đã xoá phase …".
- 390px: H1 38px, nút "Tạo phase mới" xuống dưới tiêu đề, form 1 cột, card phase xuống dòng gọn, trang không cuộn ngang.
- Học viên "Đã kết thúc": hộp vàng câu báo, không có "Tạo phase mới"/"Xoá phase".
- Tab qua link/nút/ô: viền focus 2px `--primary` offset 2px (trên rail `#FF5C9D`).

- [x] **Step 9: Commit**
```bash
git add frontend/projects/admin/src/app/plans frontend/projects/admin/src/app/shell frontend/projects/admin/src/app/students/student-profile.component.html frontend/projects/admin/src/app/students/student-profile.component.scss frontend/projects/admin/src/app/students/student-profile.component.spec.ts frontend/projects/admin/src/app/app.routes.ts
git commit -F - <<'EOF'
feat(admin): plan screen with phase list, draft creation and the viewed-student rail block

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
```

---

### Task 7: [UI] Soạn phase

Màn hình **Soạn phase** `/hoc-vien/:id/giao-an/:phaseId` theo prototype `AdSoanGiaoAn` (extract `.kv/sdd/proto/AdSoanGiaoAn.md`, giá trị chép nguyên văn từ `tpl` + `factory`):
- Main `padding: 28px clamp(16px, 3vw, 44px) 48px; gap: 22px`; đường dẫn 14px `--muted` "{tên học viên} / Giáo án / Soạn {tên phase}"; header `flex-wrap; space-between; gap: 16px; align-items: flex-end`; H1 Barlow 800 **43px** line-height 1.05 "Soạn {tên phase}" (`< 880px` 38px) + dòng `margin: 6px 0 0` 14px `--ink2` ("Giáo án của {tên}." / "Đã lưu nháp lúc HH:mm."); nhóm phải `gap: 8px`: nhãn "Nháp" (`radius 999; padding: 4px 12px; 13px 600; nền --pausedBg; chữ --ink2`) + nút "Lưu nháp" (44px, `padding: 0 22px`, viền `--field`, nền `--surface`, 600 15px). Nút "Xem trước và phát hành" để F06.
- Tablist "Phần giáo án": chip 40px `padding: 0 16px` 14px radius 999 (bật: nền `--primary`, chữ `--onPrimary` 600, không viền; tắt: nền `--surface`, viền `--field`), gap 8. Chỉ "Tổng quan phase" và "Lịch và buổi tập" (mặc định "Lịch và buổi tập" như `state.step` của prototype); "Dinh dưỡng", "Check-in và chỉ tiêu" ẩn tới F05b.
- **Tổng quan phase**: section `padding: 22px; grid auto-fit minmax(220px, 1fr); gap: 14px`, card radius 12 viền `--line`; Tên phase, Ngày bắt đầu (date), Thời lượng (select "n tuần"), Mục tiêu phase (textarea 3 dòng, cả hàng) — control 48px radius 14 `padding: 0 14px` 15px; textarea `padding: 12px 14px; line-height: 1.5; resize: vertical`.
- **Lịch và buổi tập** (cột `gap: 18px`): card "Thiết lập phase" (`padding: 20px; gap: 16px`; H2 Barlow 800 28px + khoảng ngày 13px `--muted` "dd/MM đến dd/MM, n tuần, k buổi mỗi tuần"); lưới `minmax(200px, 1fr)` gap 12: "Số tuần của phase", "Số buổi tập mỗi tuần" (select 44px radius 12 `padding: 0 10px` 15px); "Ghi chú lịch tuần" (input 44px, placeholder nguyên văn); "Xếp buổi vào ngày" 14px 600 + lưới `auto-fill minmax(128px, 1fr)` gap 8, mỗi ô `padding: 10px; radius 12; gap: 6px` (OFF: nền `--bg` viền `--line`; có buổi: nền + viền `--soft`), tên thứ 13px `--muted`, select 38px radius 10 `padding: 0 6px` 14px 600 (OFF + nhãn buổi theo prototype); dòng đỏ 13px `--alert` "Chưa xếp ngày cho: …". Card buổi: tablist "Các buổi tập" chip "Buổi n: CODE"; H2 28px "Buổi n: CODE"; lưới `minmax(220px, 1fr)` gap 12 "Kiểu buổi" (chọn kiểu thì điền sẵn nhóm cơ — STYPES), "Nhóm cơ" (placeholder "Vd: Ngực + Vai + Tay sau"); bảng `min-width: 900px` trong khung `overflow-x: auto`, header `padding: 10px 8px` 500 13px `--muted` viền dưới `--line`, ô `padding: 8px` viền dưới `--rowLine`; cột # (A, B, …, 700 `--muted`), Bài tập (select 38px `min-width: 190px; max-width: 260px` 600, optgroup theo nhóm cơ, "Chọn bài tập"), Sets / Reps / RIR / RPE / Nghỉ (select 38px; hiển thị "–", nghỉ "120s"), Ghi chú (input 38px `min-width: 150px; padding: 0 10px`, placeholder "Viết ghi chú"), thao tác ↑ ↓ ✕ (32×32 radius 8 viền `--field` 700; ✕ chữ `--alert`); rỗng "Buổi này chưa có bài. Bấm Thêm bài để bắt đầu."; "+ Thêm bài" (44px `padding: 0 18px` viền nét đứt `--dashed`, chữ `--primary` 600 14px) + câu 13px `--muted` "Chọn RIR thì RPE tự nhảy theo (RIR + RPE = 10), và ngược lại."
- Lưu nháp = `PUT` trọn phase (thông tin + buổi + bài, chỉ gửi RIR) kèm `version`; 409 `phase.version_conflict` → hộp báo câu server + "Tải lại" (lấy bản mới nhất); lỗi khác → câu `title` của server. Rời trang khi còn thay đổi → hỏi (`CanDeactivate` + `beforeunload`) — NFR-f05a-phase-buoi-tap-003.

Chọn bài: thư viện = `GET /api/admin/exercises` (chỉ bài không ẩn) nhóm theo nhóm cơ, thứ tự nhóm theo `GET /api/admin/exercise-categories`; bài đã có trong buổi mà không còn trong danh sách (đã ẩn sau khi thêm) hiện trong nhóm "Khác" với tên bản chụp (như prototype). Chọn bài trên một dòng = dòng mới (bỏ `id`) + gọi `exerciseDefaults` để điền liều mặc định (BR-034) và tên bản chụp.

**Files:**
- Create: `frontend/projects/admin/src/app/plans/exercise-options.ts`, `exercise-options.spec.ts`
- Create: `frontend/projects/admin/src/app/plans/unsaved-changes.guard.ts`, `unsaved-changes.guard.spec.ts`
- Create: `frontend/projects/admin/src/app/plans/phase-editor.component.ts`, `phase-editor.component.html`, `phase-editor.component.scss`, `phase-editor.component.spec.ts`
- Modify: `frontend/projects/admin/src/app/app.routes.ts`

**Interfaces:**
- Consumes: Task 6 — `PlansApi` (`getPhase`, `savePhase`, `exerciseDefaults`), `PhaseDetail`, `SavePhaseBody`, `SESSION_TYPES`, `defaultMuscles`, `SETS_OPTIONS`, `REPS_OPTIONS`, `RIR_OPTIONS`, `RPE_OPTIONS`, `REST_OPTIONS`, `WEEK_OPTIONS`, `SESSIONS_PER_WEEK_OPTIONS`, `WEEKDAY_LABELS`, `DEFAULT_DOSE`, `PHASE_STATUS_LABEL`, `STUDENT_ENDED_NOTICE`, `formatDayMonth`, `phaseEndDate`, `rpeFromRir`, `rirFromRpe`, `displayRange`, `restLabel`, rail `.viewing` (link "Giáo án" active ở route này). Task 2–4 — `PUT /api/admin/phases/{id}` → `200 PhaseDetailDto`, `409 { code: "phase.version_conflict", title: "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất." }`, `409 phase.overlaps|phase.student_ended`, `400 phase.*|session.*|plan.*`; `GET /api/admin/phase-exercise-defaults/{exerciseId}`. F03 — `ExercisesApi.list()`, `ExercisesApi.categories()`, `ExerciseListItem`, `Categories`, `problemCode`, `problemTitle`. F02 — `StudentsApi.get`.
- Produces: `PhaseEditorComponent` (route `/hoc-vien/:id/giao-an/:phaseId`, `hasUnsavedChanges()`), `VERSION_CONFLICT`; `unsavedChangesGuard`, `HasUnsavedChanges`, `UNSAVED_CHANGES_PROMPT` (Task 8 dùng lại cho Thêm buổi); `groupLibrary`, `LibraryGroup`, `LibraryItem` (Task 8 dùng lại cho "Chọn từ thư viện"). Selector cho Task 9: tablist "Phần giáo án" tab "Lịch và buổi tập"; select `aria-label="Buổi tập Thứ 2"` … `"Buổi tập Chủ nhật"` (giá trị = index buổi, OFF = ""); tablist "Các buổi tập" tab "Buổi n: CODE"; bảng: select `aria-label` "Bài tập A", "Sets", "Reps", "RIR", "RPE", "Nghỉ"; nút "+ Thêm bài", "Lưu nháp". Điểm cắm Task 8: trong card buổi (cạnh "+ Thêm bài") và trong card rỗng "Phase chưa có buổi tập." — Task 8 thêm link "Thêm buổi tập" tới `them-buoi`.

- [x] **Step 1: Viết spec cho nhóm thư viện và guard**

`frontend/projects/admin/src/app/plans/exercise-options.spec.ts`:
```ts
import { describe, expect, it } from 'vitest';
import { Categories, ExerciseListItem } from '../exercises/exercise.models';
import { groupLibrary } from './exercise-options';

const item = (id: string, name: string, muscleGroup: string): ExerciseListItem =>
  ({ id, name, muscleGroup, equipment: 'Máy', hasVideo: false, isHidden: false });

describe('groupLibrary', () => {
  const items = [
    item('x1', 'Arnold Press', 'Vai'),
    item('x2', 'Barbell Bench Press', 'Ngực'),
    item('x3', 'Hip Thrust', 'Mông'),
    item('x4', 'Pec Deck', 'Ngực'),
    item('x5', 'Wrist Curl', 'Cẳng tay'),
  ];

  it('groups by muscle group in category order, groups the coach added later go last, items keep the name order', () => {
    const categories: Categories = {
      muscleGroups: [{ id: 'g1', name: 'Ngực' }, { id: 'g2', name: 'Vai' }, { id: 'g3', name: 'Mông' }],
      equipment: [],
    };

    expect(groupLibrary(items, categories)).toEqual([
      { group: 'Ngực', items: [{ id: 'x2', name: 'Barbell Bench Press' }, { id: 'x4', name: 'Pec Deck' }] },
      { group: 'Vai', items: [{ id: 'x1', name: 'Arnold Press' }] },
      { group: 'Mông', items: [{ id: 'x3', name: 'Hip Thrust' }] },
      { group: 'Cẳng tay', items: [{ id: 'x5', name: 'Wrist Curl' }] },
    ]);
  });

  it('falls back to alphabetical groups without categories', () => {
    expect(groupLibrary(items, null).map((g) => g.group)).toEqual(['Cẳng tay', 'Mông', 'Ngực', 'Vai']);
  });
});
```

`frontend/projects/admin/src/app/plans/unsaved-changes.guard.spec.ts`:
```ts
import { afterEach, describe, expect, it, vi } from 'vitest';
import { UNSAVED_CHANGES_PROMPT, unsavedChangesGuard } from './unsaved-changes.guard';

// NFR-f05a-phase-buoi-tap-003
describe('unsavedChangesGuard', () => {
  afterEach(() => vi.restoreAllMocks());
  const leave = (dirty: boolean) => unsavedChangesGuard({ hasUnsavedChanges: () => dirty }, null!, null!, null!);

  it('lets the coach leave without asking when nothing changed', () => {
    const confirm = vi.spyOn(window, 'confirm');
    expect(leave(false)).toBe(true);
    expect(confirm).not.toHaveBeenCalled();
  });

  it('asks before leaving with unsaved changes and stays when the coach cancels', () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    expect(leave(true)).toBe(false);
    expect(leave(true)).toBe(true);
    expect(confirm).toHaveBeenCalledWith(UNSAVED_CHANGES_PROMPT);
  });
});
```

- [x] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npm run test:ci`
Expected: FAIL — `Failed to resolve import "./exercise-options"` / `"./unsaved-changes.guard"`.

- [x] **Step 3: Viết nhóm thư viện và guard**

`frontend/projects/admin/src/app/plans/exercise-options.ts`:
```ts
import { Categories, ExerciseListItem } from '../exercises/exercise.models';

export interface LibraryItem {
  id: string;
  name: string;
}

/** Một `<optgroup>` của ô chọn bài (prototype LIBG: nhóm cơ → tên bài). */
export interface LibraryGroup {
  group: string;
  items: LibraryItem[];
}

/** Nhóm bài theo nhóm cơ; thứ tự nhóm theo danh mục (SortOrder), nhóm không có trong danh mục xếp cuối theo tên; bài giữ thứ tự tên của API. */
export function groupLibrary(items: readonly ExerciseListItem[], categories: Categories | null): LibraryGroup[] {
  const order = categories?.muscleGroups.map((c) => c.name) ?? [];
  const groups = new Map<string, LibraryItem[]>();
  for (const e of items) {
    const list = groups.get(e.muscleGroup) ?? [];
    list.push({ id: e.id, name: e.name });
    groups.set(e.muscleGroup, list);
  }
  const rank = (g: string) => {
    const i = order.indexOf(g);
    return i < 0 ? order.length : i;
  };
  return [...groups.entries()]
    .sort(([a], [b]) => rank(a) - rank(b) || a.localeCompare(b, 'vi'))
    .map(([group, list]) => ({ group, items: list }));
}
```

`frontend/projects/admin/src/app/plans/unsaved-changes.guard.ts`:
```ts
import { CanDeactivateFn } from '@angular/router';

export interface HasUnsavedChanges {
  hasUnsavedChanges(): boolean;
}

export const UNSAVED_CHANGES_PROMPT = 'Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?';

/** NFR-f05a-phase-buoi-tap-003: rời màn soạn khi còn thay đổi chưa lưu thì hỏi xác nhận (điều hướng trong app). */
export const unsavedChangesGuard: CanDeactivateFn<HasUnsavedChanges> = (component) =>
  !component.hasUnsavedChanges() || window.confirm(UNSAVED_CHANGES_PROMPT);
```

- [x] **Step 4: Chạy — kỳ vọng PASS (helper)**

Run: `cd frontend && npm run test:ci`
Expected: PASS — `groupLibrary` 2 test, `unsavedChangesGuard` 2 test; spec Task 6 và cũ vẫn xanh.

- [x] **Step 5: Viết spec màn Soạn phase**

`frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Categories, ExerciseListItem } from '../exercises/exercise.models';
import { CoachingStatus } from '../students/student.models';
import { PhaseEditorComponent, VERSION_CONFLICT } from './phase-editor.component';
import { PhaseDetail, SessionExercise } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const PHASE = '/api/admin/phases/p1';

const bench: SessionExercise = {
  id: 'se1', position: 1, exerciseId: 'x1', name: 'Barbell Bench Press', muscleGroup: 'Ngực', equipment: 'Barbell', videoUrl: null,
  sets: 3, reps: '6-8', rir: '1-2', rpe: '8-9', restSeconds: 150, note: null,
};
const arnold: SessionExercise = {
  id: 'se2', position: 2, exerciseId: 'x2', name: 'Arnold Press', muscleGroup: 'Vai', equipment: 'Dumbbell', videoUrl: null,
  sets: 3, reps: '8-10', rir: '2', rpe: '8', restSeconds: 90, note: 'Chậm',
};

function phase(overrides: Partial<PhaseDetail> = {}): PhaseDetail {
  return {
    id: 'p1', studentId: 's1', name: 'PPL + Upper', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 4,
    goal: 'Recomp · giảm mỡ, tăng cơ', scheduleNote: null, status: 'Draft', weekRanges: [], version: 'AAAAAAAAB9E=',
    sessions: [
      { id: 'ss1', position: 1, name: 'Push A', type: 'PUSH', muscleGroups: 'Ngực + Vai + Tay sau', durationMinutes: 60, note: null, weekday: 0,
        exercises: [bench, arnold] },
      { id: 'ss2', position: 2, name: 'Pull A', type: 'PULL', muscleGroups: 'Lưng + Vai sau + Tay trước', durationMinutes: null, note: null,
        weekday: 1, exercises: [] },
      { id: 'ss3', position: 3, name: 'Legs', type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: null, exercises: [] },
    ],
    ...overrides,
  };
}

const LIBRARY: ExerciseListItem[] = [
  { id: 'x2', name: 'Arnold Press', muscleGroup: 'Vai', equipment: 'Dumbbell', hasVideo: false, isHidden: false },
  { id: 'x1', name: 'Barbell Bench Press', muscleGroup: 'Ngực', equipment: 'Barbell', hasVideo: false, isHidden: false },
  { id: 'x3', name: 'Pec Deck', muscleGroup: 'Ngực', equipment: 'Máy', hasVideo: true, isHidden: false },
];
const CATEGORIES: Categories = { muscleGroups: [{ id: 'g1', name: 'Ngực' }, { id: 'g2', name: 'Vai' }], equipment: [] };

describe('PhaseEditorComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  async function setup(initial: PhaseDetail = phase(), coachingStatus: CoachingStatus = 'Active') {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhaseEditorComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(PHASE).flush(initial);
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân', coachingStatus });
    http.expectOne((r) => r.url === '/api/admin/exercises').flush(LIBRARY);
    http.expectOne('/api/admin/exercise-categories').flush(CATEGORIES);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const q = <T extends Element>(selector: string, root: ParentNode = el) => root.querySelector(selector) as T;
    const choose = (target: string | HTMLSelectElement, value: string) => {
      const c = typeof target === 'string' ? q<HTMLSelectElement>(target) : target;
      c.value = value;
      c.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };
    const type = (target: string | HTMLInputElement | HTMLTextAreaElement, value: string) => {
      const c = typeof target === 'string' ? q<HTMLInputElement>(target) : target;
      c.value = value;
      c.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };
    const button = (text: string, root: ParentNode = el) =>
      [...root.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const tabs = (list: string) => [...el.querySelectorAll(`[role="tablist"][aria-label="${list}"] [role="tab"]`)] as HTMLButtonElement[];
    const tab = (list: string, label: string) => tabs(list).find((t) => t.textContent?.trim() === label)!;
    const field = (label: string) =>
      [...el.querySelectorAll('label.lbl')].find((l) => l.textContent?.trim().startsWith(label))!
        .querySelector('input, select') as HTMLInputElement & HTMLSelectElement;
    const day = (label: string) => q<HTMLSelectElement>(`select[aria-label="Buổi tập ${label}"]`);
    const rows = () => [...el.querySelectorAll('tbody tr')];
    const rowValues = (n: number) => [...rows()[n].querySelectorAll('select')].map((s) => s.value);
    const cell = (n: number, label: string) => q<HTMLSelectElement>(`select[aria-label="${label}"]`, rows()[n]);
    const component = fixture.componentInstance;
    return { fixture, http, el, render, q, choose, type, button, tabs, tab, field, day, rows, rowValues, cell, component };
  }

  it('shows the header, the two plan tabs and opens on the schedule tab', async () => {
    const { el, q, tabs, button, component } = await setup();

    expect(q('h1').textContent?.trim()).toBe('Soạn PPL + Upper');
    expect(q('.lead').textContent?.trim()).toBe('Giáo án của Phạm Hoàng Quân.');
    expect(q('.draft-badge').textContent?.trim()).toBe('Nháp');
    expect(button('Lưu nháp')).toBeDefined();
    expect([...el.querySelectorAll('.crumbs a')].map((a) => [a.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['Phạm Hoàng Quân', '/hoc-vien/s1'],
      ['Giáo án', '/hoc-vien/s1/giao-an'],
    ]);
    expect(tabs('Phần giáo án').map((t) => [t.textContent?.trim(), t.getAttribute('aria-selected')])).toEqual([
      ['Tổng quan phase', 'false'],
      ['Lịch và buổi tập', 'true'],
    ]);
    expect(el.textContent).not.toContain('Dinh dưỡng');
    expect(component.hasUnsavedChanges()).toBe(false);
  });

  it('shows the overview fields of the phase', async () => {
    const { tab, q, fixture } = await setup();

    tab('Phần giáo án', 'Tổng quan phase').click();
    fixture.detectChanges();

    expect(q<HTMLInputElement>('#tp').value).toBe('PPL + Upper');
    expect(q<HTMLInputElement>('#bd').value).toBe('2026-11-30');
    expect(q<HTMLSelectElement>('#tl').value).toBe('4');
    expect(q<HTMLSelectElement>('#tl').selectedOptions[0].textContent?.trim()).toBe('4 tuần');
    expect(q<HTMLSelectElement>('#tl').options.length).toBe(52);
    expect(q<HTMLTextAreaElement>('#mtp').value).toBe('Recomp · giảm mỡ, tăng cơ');
  });

  // @BR-f05a-phase-buoi-tap-006 @BR-f05a-phase-buoi-tap-007 @BR-f05a-phase-buoi-tap-013 @BR-f05a-phase-buoi-tap-016
  it('shows the phase range, the weekly template and the sessions not placed yet', async () => {
    const { q, day, tabs } = await setup();

    expect(q('.range').textContent?.trim()).toBe('30/11 đến 27/12, 4 tuần, 4 buổi mỗi tuần');
    expect(['Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7', 'Chủ nhật'].map((d) => day(d).value)).toEqual(['0', '1', '', '', '', '', '']);
    expect(day('Thứ 2').selectedOptions[0].textContent?.trim()).toBe('PUSH');
    expect([...day('Thứ 4').options].map((o) => o.textContent?.trim())).toEqual(['OFF', 'PUSH', 'PULL', 'Buổi 3']);
    expect(q('.unplaced').textContent?.trim()).toBe('Chưa xếp ngày cho: Buổi 3 (Chưa chọn)');
    expect(tabs('Các buổi tập').map((t) => t.textContent?.trim())).toEqual(['Buổi 1: PUSH', 'Buổi 2: PULL', 'Buổi 3: Chưa chọn']);
    expect(q('#h-ed').textContent?.trim()).toBe('Buổi 1: PUSH');
  });

  // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 (@web "Chuyển buổi sang thứ khác")
  it('moves a session to another weekday and turns the old day off', async () => {
    const { el, day, choose, button, http, component } = await setup();

    choose(day('Thứ 4'), '0');

    expect(day('Thứ 2').value).toBe('');
    expect(day('Thứ 4').value).toBe('0');
    expect(el.querySelectorAll('.day.on').length).toBe(2);
    expect(component.hasUnsavedChanges()).toBe(true);

    choose(day('Thứ 4'), '1'); // buổi 2 rời Thứ 3, buổi 1 thành chưa xếp
    expect(day('Thứ 3').value).toBe('');
    expect(day('Thứ 4').value).toBe('1');

    button('Lưu nháp')!.click();
    const body = http.expectOne({ method: 'PUT', url: PHASE }).request.body;
    expect(body.sessions.map((s: { weekday: number | null }) => s.weekday)).toEqual([null, 2, null]);
  });

  // @BR-f05a-phase-buoi-tap-018
  it('prefills the muscle groups when a session type is chosen', async () => {
    const { tab, field, choose, tabs, q, fixture } = await setup();

    tab('Các buổi tập', 'Buổi 3: Chưa chọn').click();
    fixture.detectChanges();
    expect(field('Kiểu buổi').value).toBe('');
    expect(field('Tên buổi').value).toBe('Legs');

    choose(field('Kiểu buổi'), 'LEGS');

    expect(field('Nhóm cơ').value).toBe('Đùi trước + Đùi sau + Mông + Bắp chân');
    expect(tabs('Các buổi tập').map((t) => t.textContent?.trim())).toEqual(['Buổi 1: PUSH', 'Buổi 2: PULL', 'Buổi 3: LEGS']);
    expect(q('.unplaced').textContent?.trim()).toBe('Chưa xếp ngày cho: Buổi 3 (LEGS)');
    expect(q('#h-ed').textContent?.trim()).toBe('Buổi 3: LEGS');
  });

  // @BR-f05a-phase-buoi-tap-023 @BR-f05a-phase-buoi-tap-024 @BR-f05a-phase-buoi-tap-025 @BR-f05a-phase-buoi-tap-027
  it('lists the exercises with the plan dose values shown with en dashes', async () => {
    const { rows, rowValues, cell } = await setup();

    expect(rows().map((r) => r.querySelector('.letter')?.textContent?.trim())).toEqual(['A', 'B']);
    expect(rowValues(0)).toEqual(['x1', '3', '6-8', '1-2', '8-9', '150']);
    expect(rowValues(1)).toEqual(['x2', '3', '8-10', '2', '8', '90']);
    expect(cell(0, 'Reps').selectedOptions[0].textContent?.trim()).toBe('6–8');
    expect([...cell(0, 'Sets').options].map((o) => o.value)).toEqual(['1', '2', '3', '4', '5', '6']);
    expect([...cell(0, 'Reps').options].map((o) => o.textContent?.trim()))
      .toEqual(['5–6', '6–8', '8–10', '8–12', '10–12', '12–15', '15–20', '20–30', 'AMRAP']);
    expect([...cell(0, 'RIR').options].map((o) => o.textContent?.trim())).toEqual(['0', '1', '2', '3', '4', '0–1', '1–2', '2–3']);
    expect([...cell(0, 'RPE').options].map((o) => o.textContent?.trim())).toEqual(['6', '7', '8', '9', '10', '7–8', '8–9', '9–10']);
    expect([...cell(0, 'Nghỉ').options].map((o) => o.textContent?.trim())).toEqual(['45s', '60s', '90s', '120s', '150s', '180s', '240s']);
    expect((rows()[1].querySelector('input') as HTMLInputElement).value).toBe('Chậm');
  });

  // @BR-f05a-phase-buoi-tap-020: chỉ bài không ẩn, nhóm theo nhóm cơ; bài đã ẩn sau khi thêm vẫn hiện tên bản chụp
  it('offers the visible library grouped by muscle group and keeps a snapshot that left the library', async () => {
    const { cell } = await setup(phase({
      sessions: [{
        id: 'ss1', position: 1, name: 'Push A', type: 'PUSH', muscleGroups: null, durationMinutes: null, note: null, weekday: 0,
        exercises: [{ ...bench, exerciseId: 'x9', name: 'Old Fly' }],
      }],
    }));

    const select = cell(0, 'Bài tập A');
    expect([...select.querySelectorAll('optgroup')].map((g) => [g.label, [...g.querySelectorAll('option')].map((o) => o.textContent?.trim())]))
      .toEqual([
        ['Ngực', ['Barbell Bench Press', 'Pec Deck']],
        ['Vai', ['Arnold Press']],
        ['Khác', ['Old Fly']],
      ]);
    expect(select.value).toBe('x9');
    expect(select.options[0].textContent?.trim()).toBe('Chọn bài tập');
  });

  // @BR-f05a-phase-buoi-tap-026 (@web "Nhập một chỉ số, chỉ số còn lại tự tính")
  it.each([
    ['RIR', '2', 'RPE', '8'],
    ['RIR', '0-1', 'RPE', '9-10'],
    ['RPE', '7', 'RIR', '3'],
    ['RPE', '7-8', 'RIR', '2-3'],
  ])('choosing %s %s sets %s to %s', async (from, value, other, expected) => {
    const { cell, choose } = await setup();

    choose(cell(0, from), value);

    expect(cell(0, other).value).toBe(expected);
  });

  // @BR-f05a-phase-buoi-tap-021 @BR-f05a-phase-buoi-tap-034
  it('adds a row with the default dose, fills the library default dose once an exercise is chosen, and blocks saving a blank row', async () => {
    const { button, rows, rowValues, cell, choose, http, render, q } = await setup();

    button('+ Thêm bài')!.click();
    await render();
    expect(rows().length).toBe(3);
    expect(rowValues(2)).toEqual(['', '3', '8-10', '1-2', '8-9', '120']);

    button('Lưu nháp')!.click();
    await render();
    expect(q('[role="alert"]').textContent?.trim()).toBe('Chọn bài tập cho mọi dòng của Buổi 1 trước khi lưu.');
    http.expectNone({ method: 'PUT' });

    choose(cell(2, 'Bài tập C'), 'x1'); // cùng bài với dòng A — được lặp
    http.expectOne('/api/admin/phase-exercise-defaults/x1').flush({
      exerciseId: 'x1', name: 'Barbell Bench Press', muscleGroup: 'Ngực', equipment: 'Barbell', videoUrl: null,
      sets: 4, reps: '10-12', rir: '2', rpe: '8', restSeconds: 90,
    });
    await render();

    expect(rowValues(2)).toEqual(['x1', '4', '10-12', '2', '8', '90']);
  });

  // @BR-f05a-phase-buoi-tap-022
  it('reorders and removes exercises', async () => {
    const { rows, rowValues, button, fixture, q } = await setup();

    expect(button('↑', rows()[0])!.disabled).toBe(true);
    expect(button('↓', rows()[1])!.disabled).toBe(true);

    button('↓', rows()[0])!.click();
    fixture.detectChanges();
    expect([rowValues(0)[0], rowValues(1)[0]]).toEqual(['x2', 'x1']);

    button('✕', rows()[0])!.click();
    fixture.detectChanges();
    button('✕', rows()[0])!.click();
    fixture.detectChanges();
    expect(rows().length).toBe(0);
    expect(q('.empty').textContent?.trim()).toBe('Buổi này chưa có bài. Bấm Thêm bài để bắt đầu.');
  });

  // @BR-f05a-phase-buoi-tap-019
  it('removes a session after confirmation and frees its weekday', async () => {
    const { button, tabs, day, fixture } = await setup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);

    button('Xoá buổi')!.click();
    fixture.detectChanges();

    expect(confirm).toHaveBeenCalledWith('Xoá Buổi 1: PUSH? Các bài trong buổi cũng bị xoá.');
    expect(tabs('Các buổi tập').map((t) => t.textContent?.trim())).toEqual(['Buổi 1: PULL', 'Buổi 2: Chưa chọn']);
    expect(day('Thứ 2').value).toBe('');
    expect(day('Thứ 3').value).toBe('0');
  });

  // @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-010 @ADR-f05a-phase-buoi-tap-003: lưu trọn phase, chỉ gửi RIR
  it('saves the whole phase as a draft and shows the save time', async () => {
    const { tab, type, fixture, button, http, render, q, rows, component } = await setup();

    tab('Phần giáo án', 'Tổng quan phase').click();
    fixture.detectChanges();
    type('#tp', 'PPL + Upper v2');
    type('#mtp', '   ');
    tab('Phần giáo án', 'Lịch và buổi tập').click();
    fixture.detectChanges();
    type(rows()[0].querySelector('input') as HTMLInputElement, 'Siết bụng');

    button('Lưu nháp')!.click();
    fixture.detectChanges();
    const req = http.expectOne({ method: 'PUT', url: PHASE });
    expect(req.request.body).toEqual({
      name: 'PPL + Upper v2', startDate: '2026-11-30', weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null, version: 'AAAAAAAAB9E=',
      sessions: [
        {
          id: 'ss1', name: 'Push A', type: 'PUSH', muscleGroups: 'Ngực + Vai + Tay sau', durationMinutes: 60, note: null, weekday: 0,
          exercises: [
            { id: 'se1', exerciseId: 'x1', sets: 3, reps: '6-8', rir: '1-2', restSeconds: 150, note: 'Siết bụng' },
            { id: 'se2', exerciseId: 'x2', sets: 3, reps: '8-10', rir: '2', restSeconds: 90, note: 'Chậm' },
          ],
        },
        { id: 'ss2', name: 'Pull A', type: 'PULL', muscleGroups: 'Lưng + Vai sau + Tay trước', durationMinutes: null, note: null, weekday: 1, exercises: [] },
        { id: 'ss3', name: 'Legs', type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: null, exercises: [] },
      ],
    });
    expect(button('Lưu nháp')!.disabled).toBe(true);

    req.flush(phase({ name: 'PPL + Upper v2', goal: null, version: 'AAAAAAAAB9I=' }));
    await render();

    expect(q('h1').textContent?.trim()).toBe('Soạn PPL + Upper v2');
    expect(q('.lead').textContent?.trim()).toMatch(/^Đã lưu nháp lúc \d{2}:\d{2}\.$/);
    expect(component.hasUnsavedChanges()).toBe(false);
  });

  // @BR-f05a-phase-buoi-tap-029
  it('reports a version conflict and reloads the latest phase', async () => {
    const { button, type, rows, http, render, q, component } = await setup();
    type(rows()[0].querySelector('input') as HTMLInputElement, 'Siết bụng');

    button('Lưu nháp')!.click();
    http.expectOne({ method: 'PUT', url: PHASE }).flush(
      { code: 'phase.version_conflict', title: VERSION_CONFLICT },
      { status: 409, statusText: 'Conflict' },
    );
    await render();
    expect(q('[role="alert"]').textContent).toContain(VERSION_CONFLICT);
    expect(component.hasUnsavedChanges()).toBe(true);

    button('Tải lại')!.click();
    http.expectOne({ method: 'GET', url: PHASE }).flush(phase({ name: 'Bản mới', version: 'AAAAAAAAB9M=' }));
    await render();

    expect(q('h1').textContent?.trim()).toBe('Soạn Bản mới');
    expect(q('[role="alert"]')).toBeNull();
    expect(component.hasUnsavedChanges()).toBe(false);
  });

  // @BR-f05a-phase-buoi-tap-008: câu báo của server, không có "Tải lại"
  it('shows other save errors from the server', async () => {
    const { button, http, render, q } = await setup();

    button('Lưu nháp')!.click();
    http.expectOne({ method: 'PUT', url: PHASE }).flush(
      { code: 'phase.overlaps', title: 'Trùng ngày với phase Phase 1 (30/11–27/12).' },
      { status: 409, statusText: 'Conflict' },
    );
    await render();

    expect(q('[role="alert"]').textContent?.trim()).toBe('Trùng ngày với phase Phase 1 (30/11–27/12).');
    expect(button('Tải lại')).toBeUndefined();
  });

  // NFR-f05a-phase-buoi-tap-003
  it('asks the browser to confirm leaving only when there are unsaved changes', async () => {
    const { choose, cell } = await setup();
    const leave = () => {
      const event = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    };

    expect(leave()).toBe(false);
    choose(cell(0, 'Sets'), '5');
    expect(leave()).toBe(true);
  });

  // @BR-f05a-phase-buoi-tap-031
  it('is read-only for a student whose coaching has ended', async () => {
    const { q, button } = await setup(phase(), 'Ended');

    expect(q('.msg').textContent?.trim()).toBe('Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase.');
    expect(button('Lưu nháp')!.disabled).toBe(true);
    expect(button('Xoá buổi')).toBeUndefined();
  });

  it('shows the empty schedule when the phase has no session yet', async () => {
    const { q, el } = await setup(phase({ sessions: [] }));

    expect(q('.empty').textContent?.trim()).toBe('Phase chưa có buổi tập.');
    expect(el.querySelector('[role="tablist"][aria-label="Các buổi tập"]')).toBeNull();
    expect(q('.unplaced')).toBeNull();
  });
});
```

- [x] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npm run test:ci`
Expected: FAIL — `Failed to resolve import "./phase-editor.component"`.

- [x] **Step 7: Viết màn Soạn phase + route**

`frontend/projects/admin/src/app/plans/phase-editor.component.ts`:
```ts
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { catchError, firstValueFrom, forkJoin, of } from 'rxjs';
import { ExercisesApi, problemCode, problemTitle } from '../exercises/exercises.api';
import { StudentDetail } from '../students/student.models';
import { StudentsApi } from '../students/students.api';
import { displayRange, restLabel, rirFromRpe, rpeFromRir } from './dose';
import { LibraryGroup, groupLibrary } from './exercise-options';
import {
  DEFAULT_DOSE, PHASE_STATUS_LABEL, PhaseDetail, REPS_OPTIONS, REST_OPTIONS, RIR_OPTIONS, RPE_OPTIONS, SESSIONS_PER_WEEK_OPTIONS, SESSION_TYPES,
  SETS_OPTIONS, STUDENT_ENDED_NOTICE, SavePhaseBody, WEEKDAY_LABELS, WEEK_OPTIONS, defaultMuscles, formatDayMonth, phaseEndDate,
} from './plan.models';
import { PlansApi } from './plans.api';
import { HasUnsavedChanges } from './unsaved-changes.guard';

export const VERSION_CONFLICT = 'Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất.';

/** Bản đang soạn (chưa lưu). `key` chỉ để track trong @for, không so khi tính "có thay đổi". */
interface DraftExercise {
  key: number;
  id: string | null;
  exerciseId: string | null;
  name: string;
  sets: number;
  reps: string;
  rir: string;
  rpe: string;
  restSeconds: number;
  note: string;
}

interface DraftSession {
  key: number;
  id: string | null;
  name: string;
  type: string | null;
  muscleGroups: string;
  durationMinutes: number | null;
  note: string | null;
  weekday: number | null;
  exercises: DraftExercise[];
}

interface DraftPhase {
  name: string;
  startDate: string;
  weeks: number;
  sessionsPerWeek: number;
  goal: string;
  scheduleNote: string;
  sessions: DraftSession[];
}

type Tab = 'tong' | 'lich';
type DoseField = 'sets' | 'reps' | 'rir' | 'rpe' | 'restSeconds';

let nextKey = 0;
const pad = (n: number) => String(n).padStart(2, '0');
const serialize = (d: DraftPhase) => JSON.stringify(d, (k, v) => (k === 'key' ? undefined : v));

function toDraft(p: PhaseDetail): DraftPhase {
  return {
    name: p.name, startDate: p.startDate, weeks: p.weeks, sessionsPerWeek: p.sessionsPerWeek, goal: p.goal ?? '', scheduleNote: p.scheduleNote ?? '',
    sessions: p.sessions.map((s) => ({
      key: ++nextKey, id: s.id, name: s.name, type: s.type, muscleGroups: s.muscleGroups ?? '', durationMinutes: s.durationMinutes, note: s.note,
      weekday: s.weekday,
      exercises: s.exercises.map((e) => ({
        key: ++nextKey, id: e.id, exerciseId: e.exerciseId, name: e.name, sets: e.sets, reps: e.reps, rir: e.rir, rpe: e.rpe,
        restSeconds: e.restSeconds, note: e.note ?? '',
      })),
    })),
  };
}

/** @ADR-f05a-phase-buoi-tap-003: gửi trọn phase; dòng không `id` là bài mới; chỉ gửi RIR (@ADR-f05a-phase-buoi-tap-004). */
function toBody(d: DraftPhase, version: string): SavePhaseBody {
  return {
    name: d.name.trim(), startDate: d.startDate || null, weeks: d.weeks, sessionsPerWeek: d.sessionsPerWeek,
    goal: d.goal.trim() || null, scheduleNote: d.scheduleNote.trim() || null, version,
    sessions: d.sessions.map((s) => ({
      id: s.id, name: s.name.trim(), type: s.type, muscleGroups: s.muscleGroups.trim() || null, durationMinutes: s.durationMinutes, note: s.note,
      weekday: s.weekday,
      exercises: s.exercises.map((e) => ({
        id: e.id, exerciseId: e.exerciseId as string, sets: e.sets, reps: e.reps, rir: e.rir, restSeconds: e.restSeconds, note: e.note.trim() || null,
      })),
    })),
  };
}

/** Soạn phase — prototype AdSoanGiaoAn (tab Tổng quan phase, Lịch và buổi tập). */
@Component({
  selector: 'app-phase-editor',
  imports: [RouterLink],
  templateUrl: './phase-editor.component.html',
  styleUrl: './phase-editor.component.scss',
  host: { '(window:beforeunload)': 'onBeforeUnload($event)' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseEditorComponent implements OnInit, HasUnsavedChanges {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();
  /** Route param `:phaseId`. */
  readonly phaseId = input.required<string>();

  private readonly plans = inject(PlansApi);
  private readonly students = inject(StudentsApi);
  private readonly exercises = inject(ExercisesApi);

  protected readonly phase = signal<PhaseDetail | null>(null);
  protected readonly draft = signal<DraftPhase | null>(null);
  private readonly baseline = signal('');
  protected readonly student = signal<StudentDetail | null>(null);
  protected readonly library = signal<LibraryGroup[]>([]);
  protected readonly tab = signal<Tab>('lich');
  private readonly selected = signal(0);
  protected readonly busy = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly conflict = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  private readonly savedAt = signal<Date | null>(null);

  protected readonly weekOptions = WEEK_OPTIONS;
  protected readonly sessionsPerWeekOptions = SESSIONS_PER_WEEK_OPTIONS;
  protected readonly typeOptions = SESSION_TYPES;
  protected readonly setsOptions = SETS_OPTIONS;
  protected readonly repsOptions = REPS_OPTIONS;
  protected readonly rirOptions = RIR_OPTIONS;
  protected readonly rpeOptions = RPE_OPTIONS;
  protected readonly restOptions = REST_OPTIONS;
  protected readonly statusLabel = PHASE_STATUS_LABEL;
  protected readonly endedNotice = STUDENT_ENDED_NOTICE;
  protected readonly displayRange = displayRange;
  protected readonly restLabel = restLabel;

  // NFR-f05a-phase-buoi-tap-003
  protected readonly dirty = computed(() => {
    const d = this.draft();
    return d !== null && serialize(d) !== this.baseline();
  });
  // @BR-f05a-phase-buoi-tap-031: server vẫn chặn (409 phase.student_ended); màn chỉ tắt Lưu nháp
  protected readonly readOnly = computed(() => this.student()?.coachingStatus === 'Ended');
  protected readonly libraryIds = computed(() => new Set(this.library().flatMap((g) => g.items.map((i) => i.id))));

  protected readonly lead = computed(() => {
    const at = this.savedAt();
    if (at) return `Đã lưu nháp lúc ${pad(at.getHours())}:${pad(at.getMinutes())}.`;
    const s = this.student();
    return s ? `Giáo án của ${s.fullName}.` : '';
  });

  // @BR-f05a-phase-buoi-tap-006 @BR-f05a-phase-buoi-tap-007: hiển thị theo bản đang soạn
  protected readonly range = computed(() => {
    const d = this.draft();
    if (!d || !d.startDate) return '';
    return `${formatDayMonth(d.startDate)} đến ${formatDayMonth(phaseEndDate(d.startDate, d.weeks))}, ${d.weeks} tuần, ${d.sessionsPerWeek} buổi mỗi tuần`;
  });

  /** Nhãn buổi trong ô thứ (prototype): CODE, trùng CODE thì "CODE (n)", chưa có kiểu thì "Buổi n". */
  protected readonly sessionOptions = computed(() => {
    const sessions = this.draft()?.sessions ?? [];
    return sessions.map((s, index) => ({
      index,
      label: s.type
        ? (sessions.filter((x) => x.type === s.type).length > 1 ? `${s.type} (${index + 1})` : s.type)
        : `Buổi ${index + 1}`,
    }));
  });

  // @BR-f05a-phase-buoi-tap-013: một lịch tuần mẫu cho mọi tuần
  protected readonly days = computed(() => {
    const sessions = this.draft()?.sessions ?? [];
    return WEEKDAY_LABELS.map((label, day) => ({ day, label, session: sessions.findIndex((s) => s.weekday === day) }));
  });

  // @BR-f05a-phase-buoi-tap-016: chỉ nhắc, không chặn lưu
  protected readonly unplaced = computed(() => {
    const sessions = this.draft()?.sessions ?? [];
    const missing = sessions.map((s, i) => ({ s, i })).filter(({ s }) => s.weekday === null);
    return missing.length
      ? 'Chưa xếp ngày cho: ' + missing.map(({ s, i }) => `Buổi ${i + 1} (${s.type ?? 'Chưa chọn'})`).join(', ')
      : '';
  });

  protected readonly current = computed(() => {
    const sessions = this.draft()?.sessions ?? [];
    if (sessions.length === 0) return null;
    const index = Math.min(this.selected(), sessions.length - 1);
    return { index, session: sessions[index] };
  });

  ngOnInit(): void {
    void this.load();
    void this.loadStudent();
    void this.loadLibrary();
  }

  hasUnsavedChanges(): boolean {
    return this.dirty();
  }

  /** NFR-f05a-phase-buoi-tap-003: đóng tab / tải lại trang khi còn thay đổi → trình duyệt hỏi. */
  protected onBeforeUnload(event: BeforeUnloadEvent): void {
    if (!this.dirty()) return;
    event.preventDefault();
    event.returnValue = '';
  }

  protected sessionLabel(index: number, s: DraftSession): string {
    return `Buổi ${index + 1}: ${s.type ?? 'Chưa chọn'}`;
  }

  protected title(index: number, s: DraftSession): string {
    return `Buổi ${index + 1}${s.type ? `: ${s.type}` : ''}`;
  }

  protected letter(row: number): string {
    return String.fromCharCode(65 + row);
  }

  protected async load(): Promise<void> {
    try {
      this.apply(await firstValueFrom(this.plans.getPhase(this.phaseId())));
      this.loadFailed.set(false);
    } catch {
      this.loadFailed.set(true);
    }
  }

  protected setInfo(field: 'name' | 'startDate' | 'goal' | 'scheduleNote', value: string): void {
    this.edit((d) => {
      d[field] = value;
    });
  }

  protected setNumber(field: 'weeks' | 'sessionsPerWeek', value: string): void {
    this.edit((d) => {
      d[field] = Number(value);
    });
  }

  // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015
  protected placeSession(day: number, value: string): void {
    this.edit((d) => {
      for (const s of d.sessions) if (s.weekday === day) s.weekday = null; // thứ ≤ 1 buổi
      if (value !== '') d.sessions[Number(value)].weekday = day; // buổi ≤ 1 thứ: thứ cũ của buổi thành OFF
    });
  }

  protected pickSession(index: number): void {
    this.selected.set(index);
  }

  // @BR-f05a-phase-buoi-tap-018: chọn kiểu thì điền sẵn nhóm cơ (STYPES)
  protected setType(value: string): void {
    this.editSession((s) => {
      s.type = value || null;
      const muscles = defaultMuscles(s.type);
      if (muscles) s.muscleGroups = muscles;
    });
  }

  protected setSessionText(field: 'name' | 'muscleGroups', value: string): void {
    this.editSession((s) => {
      s[field] = value;
    });
  }

  // @BR-f05a-phase-buoi-tap-019
  protected removeSession(): void {
    const cur = this.current();
    if (!cur) return;
    if (!window.confirm(`Xoá ${this.title(cur.index, cur.session)}? Các bài trong buổi cũng bị xoá.`)) return;
    this.edit((d) => {
      d.sessions.splice(cur.index, 1);
    });
    this.selected.set(Math.max(0, cur.index - 1));
  }

  protected addExercise(): void {
    this.editSession((s) => {
      s.exercises.push({
        key: ++nextKey, id: null, exerciseId: null, name: '', sets: DEFAULT_DOSE.sets, reps: DEFAULT_DOSE.reps, rir: DEFAULT_DOSE.rir,
        rpe: rpeFromRir(DEFAULT_DOSE.rir), restSeconds: DEFAULT_DOSE.restSeconds, note: '',
      });
    });
  }

  // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-021 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034
  protected async pickExercise(row: number, exerciseId: string): Promise<void> {
    const key = this.current()!.session.exercises[row].key;
    const item = this.library().flatMap((g) => g.items).find((i) => i.id === exerciseId);
    this.editRow(key, (x) => {
      x.id = null; // bài khác = dòng mới, server chụp lại thư viện
      x.exerciseId = exerciseId || null;
      x.name = item?.name ?? '';
    });
    if (!exerciseId) return;
    try {
      const defaults = await firstValueFrom(this.plans.exerciseDefaults(exerciseId));
      this.editRow(key, (x) => {
        if (x.exerciseId !== exerciseId) return; // coach đã chọn bài khác trong lúc chờ
        x.name = defaults.name;
        x.sets = defaults.sets;
        x.reps = defaults.reps;
        x.rir = defaults.rir;
        x.rpe = defaults.rpe;
        x.restSeconds = defaults.restSeconds;
      });
    } catch {
      // Giữ liều đang hiện; bài ẩn/không tồn tại sẽ bị server từ chối khi lưu (plan.exercise_unavailable).
    }
  }

  // @BR-f05a-phase-buoi-tap-022
  protected moveExercise(row: number, delta: number): void {
    this.editSession((s) => {
      const target = row + delta;
      if (target < 0 || target >= s.exercises.length) return;
      [s.exercises[row], s.exercises[target]] = [s.exercises[target], s.exercises[row]];
    });
  }

  protected removeExercise(row: number): void {
    this.editSession((s) => {
      s.exercises.splice(row, 1);
    });
  }

  // @BR-f05a-phase-buoi-tap-026: nhập một chỉ số, chỉ số còn lại tự tính
  protected setDose(row: number, field: DoseField, value: string): void {
    this.editSession((s) => {
      const x = s.exercises[row];
      if (field === 'sets' || field === 'restSeconds') x[field] = Number(value);
      else if (field === 'reps') x.reps = value;
      else if (field === 'rir') {
        x.rir = value;
        x.rpe = rpeFromRir(value);
      } else {
        x.rpe = value;
        x.rir = rirFromRpe(value);
      }
    });
  }

  protected setExerciseNote(row: number, value: string): void {
    this.editSession((s) => {
      s.exercises[row].note = value;
    });
  }

  // @BR-f05a-phase-buoi-tap-016 @BR-f05a-phase-buoi-tap-029
  protected async save(): Promise<void> {
    const d = this.draft();
    const p = this.phase();
    if (!d || !p) return;
    this.error.set(null);
    this.conflict.set(null);
    const blank = d.sessions.findIndex((s) => s.exercises.some((e) => !e.exerciseId));
    if (blank >= 0) {
      this.tab.set('lich');
      this.selected.set(blank);
      this.error.set(`Chọn bài tập cho mọi dòng của Buổi ${blank + 1} trước khi lưu.`);
      return;
    }
    this.busy.set(true);
    try {
      this.apply(await firstValueFrom(this.plans.savePhase(p.id, toBody(d, p.version))));
      this.savedAt.set(new Date());
    } catch (error) {
      if (problemCode(error) === 'phase.version_conflict') this.conflict.set(problemTitle(error, VERSION_CONFLICT));
      else this.error.set(problemTitle(error, 'Không lưu được. Vui lòng thử lại.'));
    } finally {
      this.busy.set(false);
    }
  }

  /** "Tải lại" sau 409: lấy bản mới nhất (bỏ bản đang soạn — coach đã đọc câu báo). */
  protected async reload(): Promise<void> {
    await this.load();
  }

  private apply(p: PhaseDetail): void {
    const d = toDraft(p);
    this.phase.set(p);
    this.draft.set(d);
    this.baseline.set(serialize(d));
    this.conflict.set(null);
    this.error.set(null);
  }

  private edit(fn: (d: DraftPhase) => void): void {
    const d = JSON.parse(JSON.stringify(this.draft())) as DraftPhase;
    fn(d);
    this.draft.set(d);
  }

  private editSession(fn: (s: DraftSession) => void): void {
    const cur = this.current();
    if (!cur) return;
    this.edit((d) => fn(d.sessions[cur.index]));
  }

  private editRow(key: number, fn: (x: DraftExercise) => void): void {
    this.edit((d) => {
      for (const s of d.sessions) {
        const x = s.exercises.find((e) => e.key === key);
        if (x) fn(x);
      }
    });
  }

  private async loadStudent(): Promise<void> {
    try {
      this.student.set(await firstValueFrom(this.students.get(this.id())));
    } catch {
      // Không có tên vẫn soạn được.
    }
  }

  private async loadLibrary(): Promise<void> {
    try {
      const { items, categories } = await firstValueFrom(forkJoin({
        items: this.exercises.list(),
        categories: this.exercises.categories().pipe(catchError(() => of(null))),
      }));
      this.library.set(groupLibrary(items, categories));
    } catch {
      this.library.set([]);
    }
  }
}
```

`frontend/projects/admin/src/app/plans/phase-editor.component.html`:
```html
@if (loadFailed()) {
  <p class="msg" role="alert">Không tải được phase. <button type="button" class="reload" (click)="load()">Tải lại</button></p>
}
@if (draft(); as d) {
  <nav aria-label="Đường dẫn" class="crumbs">
    <a [routerLink]="['/hoc-vien', id()]">{{ student()?.fullName ?? 'Học viên' }}</a><span aria-hidden="true">/</span>
    <a [routerLink]="['/hoc-vien', id(), 'giao-an']">Giáo án</a><span aria-hidden="true">/</span>
    <span class="here">Soạn {{ phase()!.name }}</span>
  </nav>

  <header class="head">
    <div>
      <h1>Soạn {{ phase()!.name }}</h1>
      <p class="lead">{{ lead() }}</p>
    </div>
    <div class="head-actions">
      <span class="draft-badge">{{ statusLabel[phase()!.status] }}</span>
      <button type="button" class="secondary" [disabled]="busy() || readOnly()" (click)="save()">Lưu nháp</button>
    </div>
  </header>

  @if (readOnly()) {
    <p class="msg" role="status">{{ endedNotice }}</p>
  }
  @if (conflict(); as c) {
    <p class="msg" role="alert">{{ c }} <button type="button" class="reload" (click)="reload()">Tải lại</button></p>
  }
  @if (error(); as e) {
    <p class="msg" role="alert">{{ e }}</p>
  }

  <div role="tablist" aria-label="Phần giáo án" class="tabs">
    <button type="button" role="tab" class="chip" [attr.aria-selected]="tab() === 'tong'" (click)="tab.set('tong')">Tổng quan phase</button>
    <button type="button" role="tab" class="chip" [attr.aria-selected]="tab() === 'lich'" (click)="tab.set('lich')">Lịch và buổi tập</button>
  </div>

  @if (tab() === 'tong') {
    <section class="overview">
      <div class="field">
        <label for="tp">Tên phase</label>
        <input id="tp" class="big" maxlength="100" [value]="d.name" (input)="setInfo('name', $any($event.target).value)">
      </div>
      <div class="field">
        <label for="bd">Ngày bắt đầu</label>
        <input id="bd" class="big" type="date" [value]="d.startDate" (input)="setInfo('startDate', $any($event.target).value)">
      </div>
      <div class="field">
        <label for="tl">Thời lượng</label>
        <select id="tl" class="big" (change)="setNumber('weeks', $any($event.target).value)">
          @for (w of weekOptions; track w) {
            <option [value]="w" [selected]="w === d.weeks">{{ w }} tuần</option>
          }
        </select>
      </div>
      <div class="field wide">
        <label for="mtp">Mục tiêu phase</label>
        <textarea id="mtp" class="big area" rows="3" maxlength="200" [value]="d.goal" (input)="setInfo('goal', $any($event.target).value)"></textarea>
      </div>
    </section>
  }

  @if (tab() === 'lich') {
    <div class="schedule">
      <section class="card" aria-labelledby="h-tl">
        <div class="card-head"><h2 id="h-tl">Thiết lập phase</h2><span class="range">{{ range() }}</span></div>
        <div class="grid-setup">
          <label class="lbl">Số tuần của phase
            <select class="ctl" (change)="setNumber('weeks', $any($event.target).value)">
              @for (w of weekOptions; track w) {
                <option [value]="w" [selected]="w === d.weeks">{{ w }} tuần</option>
              }
            </select>
          </label>
          <label class="lbl">Số buổi tập mỗi tuần
            <select class="ctl" (change)="setNumber('sessionsPerWeek', $any($event.target).value)">
              @for (n of sessionsPerWeekOptions; track n) {
                <option [value]="n" [selected]="n === d.sessionsPerWeek">{{ n }} buổi</option>
              }
            </select>
          </label>
        </div>
        <label class="lbl">Ghi chú lịch tuần
          <input class="ctl text" maxlength="2000" [value]="d.scheduleNote" (input)="setInfo('scheduleNote', $any($event.target).value)"
                 placeholder="Vd: Nghỉ Thứ 4 và Chủ nhật, lệch lịch thì giữ đúng thứ tự buổi">
        </label>
        <div class="days-wrap">
          <p class="days-title">Xếp buổi vào ngày</p>
          <div class="days">
            @for (c of days(); track c.day) {
              <label class="day" [class.on]="c.session >= 0">
                <span class="dow">{{ c.label }}</span>
                <select class="cell" [attr.aria-label]="'Buổi tập ' + c.label" (change)="placeSession(c.day, $any($event.target).value)">
                  <option value="" [selected]="c.session < 0">OFF</option>
                  @for (o of sessionOptions(); track o.index) {
                    <option [value]="o.index" [selected]="o.index === c.session">{{ o.label }}</option>
                  }
                </select>
              </label>
            }
          </div>
          @if (unplaced()) {
            <p class="unplaced">{{ unplaced() }}</p>
          }
        </div>
      </section>

      @if (current(); as cur) {
        <section class="card" aria-labelledby="h-ed">
          <div role="tablist" aria-label="Các buổi tập" class="tabs">
            @for (s of d.sessions; track s.key; let i = $index) {
              <button type="button" role="tab" class="chip" [attr.aria-selected]="i === cur.index" (click)="pickSession(i)">{{ sessionLabel(i, s) }}</button>
            }
          </div>
          <div class="card-head">
            <h2 id="h-ed">{{ title(cur.index, cur.session) }}</h2>
            @if (!readOnly()) {
              <button type="button" class="danger" (click)="removeSession()">Xoá buổi</button>
            }
          </div>
          <div class="grid-session">
            <label class="lbl">Tên buổi
              <input class="ctl text" maxlength="100" [value]="cur.session.name" (input)="setSessionText('name', $any($event.target).value)">
            </label>
            <label class="lbl">Kiểu buổi
              <select class="ctl" (change)="setType($any($event.target).value)">
                <option value="" [selected]="!cur.session.type">Chọn kiểu buổi</option>
                @for (t of typeOptions; track t.code) {
                  <option [value]="t.code" [selected]="t.code === cur.session.type">{{ t.code }}</option>
                }
              </select>
            </label>
            <label class="lbl">Nhóm cơ
              <input class="ctl text" maxlength="200" [value]="cur.session.muscleGroups" placeholder="Vd: Ngực + Vai + Tay sau"
                     (input)="setSessionText('muscleGroups', $any($event.target).value)">
            </label>
          </div>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th scope="col">#</th><th scope="col">Bài tập</th><th scope="col">Sets</th><th scope="col">Reps</th><th scope="col">RIR</th>
                  <th scope="col">RPE</th><th scope="col">Nghỉ</th><th scope="col">Ghi chú</th><th scope="col"><span class="sr-only">Thao tác</span></th>
                </tr>
              </thead>
              <tbody>
                @for (e of cur.session.exercises; track e.key; let j = $index, first = $first, last = $last) {
                  <tr>
                    <td class="letter">{{ letter(j) }}</td>
                    <td>
                      <select class="cell ex" [attr.aria-label]="'Bài tập ' + letter(j)" (change)="pickExercise(j, $any($event.target).value)">
                        <option value="" [selected]="!e.exerciseId">Chọn bài tập</option>
                        @for (g of library(); track g.group) {
                          <optgroup [label]="g.group">
                            @for (o of g.items; track o.id) {
                              <option [value]="o.id" [selected]="o.id === e.exerciseId">{{ o.name }}</option>
                            }
                          </optgroup>
                        }
                        @if (e.exerciseId && !libraryIds().has(e.exerciseId)) {
                          <optgroup label="Khác"><option [value]="e.exerciseId" selected>{{ e.name }}</option></optgroup>
                        }
                      </select>
                    </td>
                    <td>
                      <select class="cell" aria-label="Sets" (change)="setDose(j, 'sets', $any($event.target).value)">
                        @for (o of setsOptions; track o) {
                          <option [value]="o" [selected]="o === e.sets">{{ o }}</option>
                        }
                      </select>
                    </td>
                    <td>
                      <select class="cell" aria-label="Reps" (change)="setDose(j, 'reps', $any($event.target).value)">
                        @for (o of repsOptions; track o) {
                          <option [value]="o" [selected]="o === e.reps">{{ displayRange(o) }}</option>
                        }
                      </select>
                    </td>
                    <td>
                      <select class="cell" aria-label="RIR" (change)="setDose(j, 'rir', $any($event.target).value)">
                        @for (o of rirOptions; track o) {
                          <option [value]="o" [selected]="o === e.rir">{{ displayRange(o) }}</option>
                        }
                      </select>
                    </td>
                    <td>
                      <select class="cell" aria-label="RPE" (change)="setDose(j, 'rpe', $any($event.target).value)">
                        @for (o of rpeOptions; track o) {
                          <option [value]="o" [selected]="o === e.rpe">{{ displayRange(o) }}</option>
                        }
                      </select>
                    </td>
                    <td>
                      <select class="cell" aria-label="Nghỉ" (change)="setDose(j, 'restSeconds', $any($event.target).value)">
                        @for (o of restOptions; track o) {
                          <option [value]="o" [selected]="o === e.restSeconds">{{ restLabel(o) }}</option>
                        }
                      </select>
                    </td>
                    <td>
                      <input class="note" maxlength="500" [value]="e.note" placeholder="Viết ghi chú" [attr.aria-label]="'Ghi chú ' + letter(j)"
                             (input)="setExerciseNote(j, $any($event.target).value)">
                    </td>
                    <td class="ops">
                      <button type="button" class="op" title="Lên" aria-label="Đưa bài lên" [disabled]="first" (click)="moveExercise(j, -1)">↑</button>
                      <button type="button" class="op" title="Xuống" aria-label="Đưa bài xuống" [disabled]="last" (click)="moveExercise(j, 1)">↓</button>
                      <button type="button" class="op del" title="Xoá bài" aria-label="Xoá bài" (click)="removeExercise(j)">✕</button>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (cur.session.exercises.length === 0) {
            <p class="empty">Buổi này chưa có bài. Bấm Thêm bài để bắt đầu.</p>
          }
          <div class="add-row">
            <button type="button" class="add" (click)="addExercise()">+ Thêm bài</button>
            <span class="hint">Chọn RIR thì RPE tự nhảy theo (RIR + RPE = 10), và ngược lại.</span>
          </div>
        </section>
      } @else {
        <section class="card">
          <p class="empty">Phase chưa có buổi tập.</p>
        </section>
      }
    </div>
  }
}
```

> Ghi chú test: `button('↑', row)` tìm theo `textContent` (nút ↑ ↓ ✕ có đúng một ký tự); `aria-label` dành cho trình đọc màn hình như prototype.

`frontend/projects/admin/src/app/plans/phase-editor.component.scss`:
```scss
// Giá trị nguyên văn prototype AdSoanGiaoAn (tpl + factory chip()).
:host { display: flex; flex-direction: column; gap: 22px; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 44px) 48px; }
.crumbs { font-size: 14px; color: var(--muted); display: flex; gap: 8px; flex-wrap: wrap; }
.crumbs a { color: var(--muted); }
.crumbs .here { color: var(--ink); }
.head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 16px; align-items: flex-end; }
h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 43px; line-height: 1.05; }
.lead { margin: 6px 0 0; font-size: 14px; color: var(--ink2); }
.head-actions { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; }
.draft-badge { border-radius: 999px; padding: 4px 12px; font-size: 13px; font-weight: 600; background: var(--pausedBg); color: var(--ink2); }
.secondary { height: 44px; padding: 0 22px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
  font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
.secondary:disabled { opacity: .6; cursor: default; }
.msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
.reload { margin-left: 8px; height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
  color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }

.tabs { display: flex; flex-wrap: wrap; gap: 8px; }
.chip { height: 40px; padding: 0 16px; border-radius: 999px; font: inherit; font-size: 14px; cursor: pointer; background: var(--surface);
  color: var(--ink); border: 1px solid var(--field); }
.chip[aria-selected="true"] { background: var(--primary); color: var(--onPrimary); border: 0; font-weight: 600; }

// Tổng quan phase
.overview { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 22px; display: grid;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 14px; }
.field { display: flex; flex-direction: column; gap: 6px; }
.field label { font-size: 14px; font-weight: 600; }
.wide { grid-column: 1 / -1; }
.big { box-sizing: border-box; width: 100%; height: 48px; border-radius: 14px; border: 1px solid var(--field); background: var(--surface);
  color: var(--ink); padding: 0 14px; font: inherit; font-size: 15px; }
.big.area { height: auto; padding: 12px 14px; line-height: 1.5; resize: vertical; }

// Lịch và buổi tập
.schedule { display: flex; flex-direction: column; gap: 18px; }
.card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 20px; display: flex; flex-direction: column; gap: 16px; }
.card-head { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: baseline; gap: 8px; }
h2 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 28px; }
.range { font-size: 13px; color: var(--muted); }
.grid-setup { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px; }
.grid-session { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 12px; }
.lbl { display: flex; flex-direction: column; gap: 6px; font-size: 14px; font-weight: 600; }
.ctl { height: 44px; border-radius: 12px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 10px;
  font: inherit; font-size: 15px; box-sizing: border-box; width: 100%; }
.ctl.text { font-weight: 400; }
.days-wrap { display: flex; flex-direction: column; gap: 8px; }
.days-title { margin: 0; font-size: 14px; font-weight: 600; }
.days { display: grid; grid-template-columns: repeat(auto-fill, minmax(128px, 1fr)); gap: 8px; }
.day { display: flex; flex-direction: column; gap: 6px; padding: 10px; border-radius: 12px; background: var(--bg); border: 1px solid var(--line); }
.day.on { background: var(--soft); border: 1px solid var(--soft); }
.dow { font-size: 13px; color: var(--muted); }
.cell { height: 38px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 6px;
  font: inherit; font-size: 14px; }
.day .cell { width: 100%; font-weight: 600; }
.unplaced { margin: 0; font-size: 13px; color: var(--alert); }

// Bảng bài
.table-wrap { overflow-x: auto; }
table { width: 100%; min-width: 900px; border-collapse: collapse; font-size: 14px; }
th { padding: 10px 8px; font-weight: 500; font-size: 13px; color: var(--muted); text-align: left; border-bottom: 1px solid var(--line); white-space: nowrap; }
td { padding: 8px; border-bottom: 1px solid var(--rowLine); vertical-align: middle; }
.letter { font-weight: 700; color: var(--muted); }
.cell.ex { min-width: 190px; max-width: 260px; width: 100%; font-weight: 600; }
.note { height: 38px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); font: inherit;
  font-size: 14px; min-width: 150px; width: 100%; padding: 0 10px; box-sizing: border-box; }
.ops { white-space: nowrap; }
.op { width: 32px; height: 32px; border-radius: 8px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
  cursor: pointer; font: inherit; font-weight: 700; }
.op + .op { margin-left: 4px; }
.op.del { color: var(--alert); }
.op:disabled { cursor: default; }
.sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
.empty { margin: 0; font-size: 14px; color: var(--muted); }
.add-row { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
.add { height: 44px; padding: 0 18px; border-radius: 999px; border: 1px dashed var(--dashed); background: var(--surface); color: var(--primary);
  font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
.hint { font-size: 13px; color: var(--muted); }
.danger { height: 40px; padding: 0 12px; border: 0; background: transparent; color: var(--alert); font: inherit; font-weight: 600;
  font-size: 14px; text-decoration: underline; cursor: pointer; }

@media (max-width: 879.98px) { h1 { font-size: 38px; } }
```
(`.op + .op { margin-left: 4px }` thay khoảng trắng giữa các nút của prototype — template Angular bỏ khoảng trắng giữa thẻ.)

`frontend/projects/admin/src/app/app.routes.ts` — thêm import ở đầu file:
```ts
import { unsavedChangesGuard } from './plans/unsaved-changes.guard';
```
và route ngay sau `hoc-vien/:id/giao-an` (Task 6):
```ts
      {
        path: 'hoc-vien/:id/giao-an/:phaseId',
        loadComponent: () => import('./plans/phase-editor.component').then((m) => m.PhaseEditorComponent),
        canDeactivate: [unsavedChangesGuard],
        title: 'Soạn phase — Khu vực coach',
      },
```

- [x] **Step 8: Chạy — kỳ vọng PASS**

Run: `cd frontend && npm run test:ci`
Expected: PASS — `PhaseEditorComponent` 20 test (16 `it` + `it.each` 4 dòng RIR↔RPE), `groupLibrary`, `unsavedChangesGuard`, spec Task 6 và cũ xanh; không test nào failed.
Run: `cd frontend && npx ng build admin`
Expected: build thành công, có lazy chunk `phase-editor-component`.

Kiểm tay (compose chạy Task 1–5; tạo phase ở màn Giáo án; Task 8 chưa có nên tạo 3 buổi bằng `PUT /api/admin/phases/{id}` qua `curl`, hoặc làm lại bước này sau Task 8), mở `/hoc-vien/:id/giao-an/:phaseId` ở **390px** và **1280px** cạnh `docs/duobexiuuu-coaching-design.html#AdSoanGiaoAn` (tab "Lịch và buổi tập"):
- 1280px: đường dẫn 3 mục; H1 43px "Soạn {tên}"; nhãn "Nháp" nền `--pausedBg` 13px; "Lưu nháp" 44px viền `--field`; tab chip 40px (tab bật nền `--primary`); không có "Dinh dưỡng", "Check-in và chỉ tiêu", "Xem trước và phát hành".
- Tổng quan phase: 3 ô 48px radius 14 trên một hàng, "Mục tiêu phase" cả hàng 3 dòng; "Thời lượng" có 1–52 tuần.
- Lịch: card "Thiết lập phase" H2 28px + khoảng ngày 13px `--muted` bên phải; 7 ô thứ ~128px (OFF nền `--bg`, có buổi nền `--soft`); chọn buổi đang ở Thứ 2 vào Thứ 4 → Thứ 2 về OFF ngay; dòng đỏ "Chưa xếp ngày cho: …" khi còn buổi chưa xếp.
- Card buổi: chip "Buổi n: CODE"; đổi "Kiểu buổi" → "Nhóm cơ" điền sẵn; bảng header 13px `--muted`, select 38px, cột Bài tập 190–260px có nhóm Ngực/Vai/…; Reps/RIR/RPE hiện "–"; chọn RIR "2" → RPE "8", chọn RPE "7–8" → RIR "2–3"; ↑ dòng đầu và ↓ dòng cuối bị tắt; ✕ chữ `--alert`; "+ Thêm bài" viền nét đứt `--dashed` → dòng mới 3 / 8–10 / 1–2 / 8–9 / 120s, chọn bài → liều mặc định của thư viện.
- Lưu nháp → dòng phụ "Đã lưu nháp lúc HH:mm."; F5 thấy đúng dữ liệu, thứ tự bài giữ nguyên. Mở cùng phase ở tab trình duyệt thứ hai, lưu ở tab 1 rồi lưu ở tab 2 → hộp vàng "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất." + "Tải lại".
- Sửa một ô rồi bấm "Giáo án" trên rail → hộp xác nhận "Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?"; sửa rồi F5 / đóng tab → trình duyệt hỏi rời trang.
- 390px: H1 38px; nhóm "Nháp" + "Lưu nháp" xuống dưới tiêu đề; chip xuống dòng; ô thứ 2 cột; bảng cuộn ngang trong card, trang không cuộn ngang.
- Tab qua chip/select/nút: viền focus 2px `--primary` offset 2px.

- [x] **Step 9: Commit**
```bash
git add frontend/projects/admin/src/app/plans frontend/projects/admin/src/app/app.routes.ts
git commit -F - <<'EOF'
feat(admin): phase editor with overview, weekly template, session exercises, RIR/RPE sync and unsaved-changes guard

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
```

---

## Câu chữ tự viết — cần PO duyệt (Task 6–7)

Màn Giáo án (*suy ra*, Task 6):
- Dòng phụ "Giáo án của {tên học viên}." (rút từ câu prototype "Giáo án của Phạm Hoàng Quân. Mọi thay đổi tự lưu nháp trên trình duyệt này." — bỏ vế lưu trình duyệt vì lưu ở server; dùng cả ở Soạn phase).
- Tiêu đề form "Phase mới"; nút "Tạo phase"; "Huỷ".
- Dòng phase "{dd/MM–dd/MM} · {n} tuần"; nhãn trạng thái "Nháp" / "Đã lên lịch" / "Đang chạy" / "Đã kết thúc".
- Nút "Xoá phase"; xác nhận `Xoá phase nháp "{tên}"? Không hoàn tác được.`; báo "Đã xoá phase {tên}."
- Rỗng "Chưa có phase nào. Bấm Tạo phase mới để bắt đầu." (chỉ xem: "Chưa có phase nào.").
- Lỗi "Không tải được giáo án." + "Tải lại"; dự phòng "Không tạo được phase. Vui lòng thử lại.", "Không xoá được phase. Vui lòng thử lại."
- Học viên Đã kết thúc: "Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase."

Soạn phase (Task 7):
- H1 "Soạn {tên phase}" (tech-design; prototype "Phase 1: {tên}"); đường dẫn thêm mục "Giáo án".
- "Đã lưu nháp lúc HH:mm." (prototype có thêm "trên trình duyệt này").
- "Chọn bài tập cho mọi dòng của Buổi {n} trước khi lưu."
- Nút "Xoá buổi" + xác nhận "Xoá Buổi {n}: {CODE}? Các bài trong buổi cũng bị xoá." (BR-019; prototype không có nút xoá buổi).
- "Phase chưa có buổi tập."
- "Không tải được phase." + "Tải lại"; dự phòng "Không lưu được. Vui lòng thử lại." (câu đang dùng ở hồ sơ F02).
- Rời trang: "Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?"
- Nhãn ô "Tên buổi" ở card buổi (chữ lấy từ prototype `AdThemBuoi`, vị trí mới).

## Lệch so với prototype / tech-design (Task 6–7)

1. Rail: mục con "Giáo án" thay "Giáo án và template" của prototype (theo tech-design); chỉ 2 mục Hồ sơ + Giáo án — "Review tuần", "Thêm buổi tập", "Phát hành phase", "Tổng kết và chuyển phase" để F06+ / Task 8 (Thêm buổi vào từ màn Soạn phase). Màu chữ khối dùng token `--coverMuted`/`--coverInk`/`--ink` (cùng giá trị hex của prototype). Tên học viên trên rail chỉ tải lại khi đổi học viên (sửa tên ở `/sua` rồi quay lại thì rail còn tên cũ tới khi rời học viên).
2. Màn Giáo án hoàn toàn *suy ra* (prototype không có): bố cục card danh sách + form inline lấy style từ card/select của `AdSoanGiaoAn`.
3. Soạn phase: H1 "Soạn {tên}" thay "Phase 1: {tên}"; không có nút "Xem trước và phát hành" (F06) và tab "Dinh dưỡng"/"Check-in và chỉ tiêu" (F05b).
4. Prototype tự lưu vào localStorage mỗi lần sửa; F05a lưu bằng nút "Lưu nháp" (PUT, version) + hỏi khi rời trang.
5. "Thời lượng"/"Số tuần của phase": 1–52 tuần (BR-005) thay 1–12 của prototype.
6. Đổi "Số buổi tập mỗi tuần" **không** tự thêm/bớt buổi như prototype (BR-016: số buổi đã xếp được khác số buổi mỗi tuần); buổi mới thêm ở màn Thêm buổi (Task 8).
7. Card buổi thêm ô "Tên buổi" (BR-017 bắt buộc, prototype không có ô sửa tên) và nút "Xoá buổi" (BR-019); lưới 3 ô thay 2.
8. Chọn bài: thư viện thật (`/api/admin/exercises`, chỉ bài không ẩn) nhóm theo danh mục nhóm cơ; bài ngoài danh sách hiện nhóm "Khác" như prototype. Chọn bài trên dòng đã lưu = dòng mới (bản chụp + liều mặc định mới, BR-032/034).
9. Lưu khi còn dòng chưa chọn bài bị chặn ở FE (server cần `exerciseId`); dòng trống không bị bỏ ngầm.
10. Học viên Đã kết thúc: Soạn phase vẫn hiện control nhưng tắt "Lưu nháp" + ẩn "Xoá buổi" (server vẫn 409 `phase.student_ended`).
11. Nút ↑ ↓ ✕ cách nhau bằng `margin-left: 4px` (prototype dùng khoảng trắng giữa thẻ).
12. `exercise-options.ts` (`groupLibrary`) và `unsaved-changes.guard.ts` là file thêm ngoài skeleton — Task 8 dùng lại.

---

### Task 8: [UI] Thêm buổi

> **Ghép plan (bắt buộc):**
> 1. Task 8 giữ bộ dựng body, spec và guard riêng như viết bên dưới (`bodyWithNewSession`, `leaveSessionAddGuard`, `SESSION_LEAVE_CONFIRM`) — KHÔNG thay bằng `toSaveBody`/`unsavedChangesGuard` của Task 6–7 (spec của Task 8 phụ thuộc). Chỉ dùng lại `groupLibrary` nếu khớp hành vi.
> 2. Task 8 sở hữu lối vào màn Thêm buổi: sửa thêm `frontend/projects/admin/src/app/plans/phase-editor.component.html` — đặt `<a class="add-session" [routerLink]="['/hoc-vien', id(), 'giao-an', phaseId(), 'them-buoi']">+ Thêm buổi</a>` ngay sau nút `+ Thêm bài` trong card buổi VÀ ngay sau `<p class="empty">Phase chưa có buổi tập.</p>` trong card rỗng (input `id`, `phaseId` của `PhaseEditorComponent` Task 7). Kiểu `.add-session` như nút `.add`: 44px, `padding: 0 18px`, radius 999px, viền nét đứt `var(--dashed)`, chữ `var(--primary)` 600 14px, `text-decoration: none`, `display: inline-flex; align-items: center`. Thêm vào `phase-editor.component.spec.ts` một test: phase không có buổi → có link "+ Thêm buổi" với `href` kết thúc bằng `/giao-an/<phaseId>/them-buoi`; phase có buổi → link cũng có trong card buổi. Đưa 2 file này vào commit của Task 8.

Màn hình **Thêm buổi** `/hoc-vien/:id/giao-an/:phaseId/them-buoi` theo prototype `AdThemBuoi` (extract `.kv/sdd/proto/AdThemBuoi.md`, tpl dòng 43–92, factory dòng 105–135). Chép nguyên văn giá trị inline:

- main (shell admin đã có) — `padding: 28px clamp(16px, 3vw, 44px) 48px; gap: 22px`; đường dẫn 14px `--muted` "{học viên} / Soạn {tên phase} / Thêm buổi"; H1 "Thêm buổi vào lịch tuần" Barlow 800 43px line-height 1.05 (`< 880px` 38px).
- Bố cục `flex-wrap; gap: 22px; align-items: flex-start`: form `flex: 999 1 540px` card viền `--line` radius 12 `padding: 24px; gap: 20px`; aside `flex: 1 1 300px; max-width: 400px; gap: 12px`.
- "Tên buổi" + "Thời lượng dự kiến": lưới `repeat(auto-fit, minmax(220px, 1fr)) gap 14`, ô 48px radius 14 `padding 0 14px` 15px; select theo đúng thứ tự prototype "Khoảng 60 phút / Khoảng 45 phút / Khoảng 75 phút" (giá trị 60/45/75).
- "Ngày trong tuần": legend 14px 600 `margin-bottom: 8px`; 7 nút `grid repeat(7, minmax(0,1fr)) gap 6`, nút `padding 8px 2px; radius 12; 14px`, dòng 1 thứ (T2…CN) 700, dòng 2 11px tên buổi đang ở thứ đó hoặc "Nghỉ". Đang chọn: nền `--primary` chữ `--onPrimary` không viền; ngày nghỉ: nền `--surface` chữ `--ink` viền đứt `--dashed`; ngày có buổi: nền `--bg` chữ `--ink2` viền `--line`. Câu dưới 13px: `--ok` (ngày nghỉ) / `--warn` (đã có buổi).
- Bỏ fieldset "Cách tạo nội dung buổi" (nhân bản buổi / template là Non-Goal của spec §5) — buổi mới luôn bắt đầu trống.
- "Nhóm cơ chính": chip 40px `padding 0 16px` 14px gap 6, bật nền `--primary` chữ `--onPrimary` 600 không viền, tắt nền `--surface` viền `--field`. Danh sách chip = nhóm cơ thật của thư viện F03 (`GET /api/admin/exercise-categories`, thứ tự server); lưu `muscleGroups` = các chip bật nối " + " theo thứ tự danh mục (khớp định dạng `SESSION_TYPES` "Đùi trước + Mông").
- "Bài tập trong buổi": H2 Barlow 700 24px + "Chọn từ thư viện" 14px 600 màu link (nút dáng link mở ô chọn bài ngay trên form, thay vì rời sang Thư viện như prototype); danh sách `ol` gap 6, `li` nền `--bg` radius 12 `padding 10px 12px` gap 12 14px — số thứ tự `width 20px` `--muted`, tên 600 `flex 1`, liều `--ink2` "3 × 8–10". Rỗng: "Buổi trống. Chọn bài từ thư viện để bắt đầu." `padding 16px; border 1px dashed --dashed; radius 12; 14px; --ink2; center`.
- "Ghi chú cho học viên": textarea `rows=2` radius 14 `padding 12px 14px` 15px line-height 1.5 `resize: vertical`.
- Thành công: `p role=status` `padding 12px 14px; radius 14; --okBg/--okInk; 14px` "Đã thêm buổi {tên} vào {thứ}." + link "Quay lại soạn giáo án" (`--okInk` 600).
- Nút "Thêm buổi vào lịch" 50px `padding 0 26px` radius 999 Barlow 700 20px nền `--primary`; "Huỷ" (link về Soạn phase) 50px `padding 0 22px` radius 999 viền `--field` 600 `--ink`.
- Aside "Lịch tuần sau khi thêm": section nền `--soft` radius 14 `padding 18px; gap 10px`, H2 16px 600 `--navInk`; `li` flex `gap 8; padding 8px 10px; radius 10; 14px` nền `--surface`; dòng của ngày buổi mới nền `--primary` chữ `--onPrimary`; cột thứ `width 32px` `--muted`, tên 600 `flex 1`, nhãn 12px ("Buổi mới" / "Thay {buổi cũ}"). Hộp tác động: nền `--warnBg` radius 12 `padding 14px 16px` 14px line-height 1.55.

Hành vi:
- **Lưu** = `GET /api/admin/phases/{phaseId}` (bản mới nhất, lấy `version`) → thêm buổi mới (không `id`, bài không `id`) vào cuối → `PUT` trọn phase (@ADR-f05a-phase-buoi-tap-003). Buổi/bài đã có gửi lại nguyên `id`, liều, ghi chú; FE gửi `rir`, `rpe: null`.
- **Chọn thứ đang có buổi khác**: buổi đó thành *chưa xếp ngày* (`weekday: null`), buổi mới nhận thứ đó — cùng quy tắc "Xếp buổi vào ngày" ở Soạn phase (@BR-f05a-phase-buoi-tap-014, @BR-f05a-phase-buoi-tap-015: mỗi thứ ≤ 1 buổi, mỗi buổi ≤ 1 thứ). Câu cảnh báo nói rõ điều này (prototype nói "thay buổi hiện có" — ở F05a buổi cũ **không bị xoá**, chỉ bỏ xếp ngày). Bấm lại thứ đang chọn → bỏ chọn, buổi mới chưa xếp ngày (@BR-f05a-phase-buoi-tap-016).
- Thứ mặc định = thứ nghỉ đầu tiên (Thứ 2 → CN); không còn thứ nghỉ thì chưa chọn.
- Bài chọn từ thư viện (danh sách không ẩn, nhóm theo nhóm cơ) → `GET /api/admin/phase-exercise-defaults/{id}` lấy liều mặc định (@BR-f05a-phase-buoi-tap-020, @BR-f05a-phase-buoi-tap-034); gửi lên `sets/reps/rir/restSeconds` đúng giá trị đó. Bỏ bài bằng nút ✕.
- Tên buổi bắt buộc ở FE (@BR-f05a-phase-buoi-tap-017, server kiểm lại). Lỗi server → `title` của ProblemDetails (vd. 409 `phase.student_ended`, `phase.version_conflict`).
- Sau khi thêm: dựng lại lịch từ response; nút "Thêm buổi vào lịch" khoá tới khi coach sửa tiếp (tránh thêm trùng). Đã nhập mà chưa thêm, rời trang → hỏi xác nhận (`canDeactivate` + `beforeunload`, NFR-f05a-phase-buoi-tap-003).

**Files:**
- Create: `frontend/projects/admin/src/app/plans/session-add.component.ts`, `session-add.component.html`, `session-add.component.scss`, `session-add.component.spec.ts`
- Modify: `frontend/projects/admin/src/app/app.routes.ts`

**Interfaces:**
- Consumes (Task 6 — `plans.api.ts`, `plan.models.ts`): `PlansApi.getPhase(id): Observable<PhaseDetail>`, `PlansApi.savePhase(id, body: SavePhaseBody): Observable<PhaseDetail>`, `PlansApi.exerciseDefaults(exerciseId): Observable<PhaseExerciseDefaults>`; type `PhaseDetail` (shape = `PhaseDetailDto`: `{ id, studentId, name, startDate, endDate, weeks, sessionsPerWeek, goal, scheduleNote, status, weekRanges, sessions: [{ id, position, name, type, muscleGroups, durationMinutes, note, weekday, exercises: [{ id, position, exerciseId, name, muscleGroup, equipment, videoUrl, sets, reps, rir, rpe, restSeconds, note }] }], version }`), `SavePhaseBody` (shape = body `PUT /api/admin/phases/{id}`: thông tin phase + `sessions: [{ id, name, type, muscleGroups, durationMinutes, note, weekday, exercises: [{ id, exerciseId, sets, reps, rir, rpe, restSeconds, note }] }]` + `version`), `PhaseExerciseDefaults` (shape = `PhaseExerciseDefaultsDto`). **Giả định:** nếu Task 6 đặt tên type khác, chỉ đổi import — shape theo API contract của tech-design. Task 8 **không** dùng helper nội bộ của Task 7 (model nháp, `assignDay`, guard) để hai task độc lập; ba hằng số hiển thị riêng của AdThemBuoi (`DAY_SHORT` "T2".."CN", `DAY_IN_SENTENCE`, `DURATIONS` theo thứ tự 60/45/75) và hàm `doseLine` khai báo trong `session-add.component.ts`.
- Consumes (Task 7): route `/hoc-vien/:id/giao-an/:phaseId` (Soạn phase) — đích của đường dẫn, "Huỷ", "Quay lại soạn giáo án"; Task 7 đặt link "+ Thêm buổi" trỏ về route của Task 8.
- Consumes (F03/F02): `ExercisesApi.list()` → `ExerciseListItem[]` (`{ id, name, muscleGroup, equipment, hasVideo, isHidden }`, mặc định không gồm bài ẩn), `ExercisesApi.categories()` → `{ muscleGroups: Category[], equipment }`, `problemTitle(error, fallback)` (`../exercises/exercises.api`); `StudentsApi.get(id)` → `StudentDetail.fullName`.
- Produces: `SessionAddComponent` (public `hasUnsavedChanges()`), `leaveSessionAddGuard: CanDeactivateFn<SessionAddComponent>`, `SESSION_LEAVE_CONFIRM`, `doseLine(sets, reps)`; route `hoc-vien/:id/giao-an/:phaseId/them-buoi`.

- [x] **Step 1: Viết spec màn Thêm buổi**

`frontend/projects/admin/src/app/plans/session-add.component.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ExerciseListItem } from '../exercises/exercise.models';
import { PhaseDetail, SavePhaseBody } from './plan.models';
import { SESSION_LEAVE_CONFIRM, SessionAddComponent, doseLine, leaveSessionAddGuard } from './session-add.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

function phase(overrides: Partial<PhaseDetail> = {}): PhaseDetail {
  return {
    id: 'p1', studentId: 's1', name: 'PPL + Upper', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 4,
    goal: null, scheduleNote: null, status: 'Draft', weekRanges: [], version: 'AAAAAAAAB9E=',
    sessions: [
      { id: 'ss1', position: 0, name: 'Push', type: 'PUSH', muscleGroups: 'Ngực + Vai + Tay sau', durationMinutes: 60, note: null, weekday: 0, exercises: [] },
      {
        id: 'ss2', position: 1, name: 'Legs', type: 'LEGS', muscleGroups: null, durationMinutes: null, note: 'Gối phải', weekday: 2,
        exercises: [{
          id: 'x1', position: 0, exerciseId: 'e2', name: 'Hack Squat', muscleGroup: 'Đùi trước', equipment: 'Machine', videoUrl: null,
          sets: 3, reps: '6-8', rir: '1-2', rpe: '8-9', restSeconds: 180, note: 'Chậm 3s',
        }],
      },
    ],
    ...overrides,
  } as PhaseDetail;
}

const LIBRARY: ExerciseListItem[] = [
  { id: 'e2', name: 'Hack Squat', muscleGroup: 'Đùi trước', equipment: 'Machine', hasVideo: true, isHidden: false },
  { id: 'e3', name: 'Leg Extension', muscleGroup: 'Đùi trước', equipment: 'Machine', hasVideo: false, isHidden: false },
  { id: 'e4', name: 'Hip Thrust', muscleGroup: 'Mông', equipment: 'Barbell', hasVideo: false, isHidden: false },
];

describe('SessionAddComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  async function setup() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(SessionAddComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/admin/phases/p1').flush(phase());
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân', coachingStatus: 'Active' });
    http.expectOne('/api/admin/exercises').flush(LIBRARY);
    http.expectOne('/api/admin/exercise-categories').flush({
      muscleGroups: [{ id: 'm1', name: 'Đùi trước' }, { id: 'm2', name: 'Đùi sau' }, { id: 'm3', name: 'Mông' }], equipment: [],
    });
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const button = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement;
    const dayButton = (dow: string) =>
      [...el.querySelectorAll('button.day')].find((b) => b.querySelector('.dow')?.textContent?.trim() === dow) as HTMLButtonElement;
    const fill = (selector: string, value: string) => {
      const c = el.querySelector(selector) as HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement;
      c.value = value;
      c.dispatchEvent(new Event(c instanceof HTMLSelectElement ? 'change' : 'input'));
      fixture.detectChanges();
    };
    const submit = () => {
      el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
      fixture.detectChanges();
    };
    const week = () => [...el.querySelectorAll('.preview li')].map((li) => [...li.querySelectorAll('span')].map((s) => s.textContent?.trim()));
    const text = (selector: string) => el.querySelector(selector)?.textContent?.trim();
    return { fixture, http, el, render, button, dayButton, fill, submit, week, text, page: fixture.componentInstance };
  }

  it('formats a dose line with an en dash', () => {
    expect(doseLine(3, '8-10')).toBe('3 × 8–10');
    expect(doseLine(4, 'AMRAP')).toBe('4 × AMRAP');
  });

  it('shows the current week, picks the first free day and starts with an empty session', async () => {
    const { el, dayButton, week, text } = await setup();

    expect(text('h1')).toBe('Thêm buổi vào lịch tuần');
    expect([...el.querySelectorAll('.crumbs a')].map((a) => [a.textContent?.trim(), a.getAttribute('href')]))
      .toEqual([['Phạm Hoàng Quân', '/hoc-vien/s1'], ['Soạn PPL + Upper', '/hoc-vien/s1/giao-an/p1']]);
    expect(text('.crumbs .here')).toBe('Thêm buổi');
    expect([...el.querySelectorAll('button.day')].map((b) => [b.querySelector('.dow')?.textContent?.trim(), b.querySelector('.now')?.textContent?.trim()]))
      .toEqual([['T2', 'Push'], ['T3', 'Nghỉ'], ['T4', 'Legs'], ['T5', 'Nghỉ'], ['T6', 'Nghỉ'], ['T7', 'Nghỉ'], ['CN', 'Nghỉ']]);
    expect(dayButton('T3').getAttribute('aria-pressed')).toBe('true');
    expect(dayButton('T3').classList).toContain('sel');
    expect(dayButton('T5').classList).toContain('free');
    expect(dayButton('T2').classList).not.toContain('free');
    expect(text('.day-note')).toBe('Ngày đang nghỉ, có thể thêm buổi.');
    expect(el.querySelector('.day-note')?.classList).toContain('ok');
    expect([...el.querySelectorAll('#tg option')].map((o) => o.textContent?.trim())).toEqual(['Khoảng 60 phút', 'Khoảng 45 phút', 'Khoảng 75 phút']);
    expect([...el.querySelectorAll('.chip')].map((c) => c.textContent?.trim())).toEqual(['Đùi trước', 'Đùi sau', 'Mông']);
    expect(text('#h-bt')).toBe('Bài tập trong buổi');
    expect(text('.empty')).toBe('Buổi trống. Chọn bài từ thư viện để bắt đầu.');
    expect(text('#h-week')).toBe('Lịch tuần sau khi thêm');
    expect(week()).toEqual([
      ['T2', 'Push', ''], ['T3', 'Buổi mới', 'Buổi mới'], ['T4', 'Legs', ''], ['T5', 'Nghỉ', ''],
      ['T6', 'Nghỉ', ''], ['T7', 'Nghỉ', ''], ['CN', 'Nghỉ', ''],
    ]);
    expect(el.querySelectorAll('.preview li.new')).toHaveLength(1);
    expect(text('.impact'))
      .toBe('PPL + Upper sẽ có 3 buổi đã xếp ngày mỗi tuần (số buổi mỗi tuần đang đặt: 4). Học viên chỉ thấy thay đổi sau khi phát hành.');
  });

  // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 @BR-f05a-phase-buoi-tap-017 @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-034
  it('adds a named session with library exercises on an occupied day, unplacing the session that was there', async () => {
    const { el, http, render, button, dayButton, fill, submit, week, text, page } = await setup();

    fill('#tb', 'Upper');
    fill('#tg', '75');
    dayButton('T2').click();
    await render();
    expect(text('.day-note')).toBe('Ngày này đã có Push. Thêm buổi sẽ đưa Push về mục chưa xếp ngày.');
    expect(el.querySelector('.day-note')?.classList).toContain('warn');
    expect(week()[0]).toEqual(['T2', 'Upper', 'Thay Push']);
    expect(week()[1]).toEqual(['T3', 'Nghỉ', '']);
    button('Mông').click();
    button('Đùi trước').click();
    await render();
    expect(button('Mông').getAttribute('aria-pressed')).toBe('true');

    button('Chọn từ thư viện').click();
    await render();
    const picker = el.querySelector('select[aria-label="Bài tập từ thư viện"]') as HTMLSelectElement;
    expect([...picker.querySelectorAll('optgroup')].map((g) => g.getAttribute('label'))).toEqual(['Đùi trước', 'Mông']);
    fill('select[aria-label="Bài tập từ thư viện"]', 'e3');
    button('Thêm vào buổi').click();
    http.expectOne('/api/admin/phase-exercise-defaults/e3').flush({
      exerciseId: 'e3', name: 'Leg Extension', muscleGroup: 'Đùi trước', equipment: 'Machine', videoUrl: null,
      sets: 3, reps: '12-15', rir: '0-1', rpe: '9-10', restSeconds: 60,
    });
    await render();
    expect(el.querySelector('.empty')).toBeNull();
    expect([...el.querySelectorAll('.list li span')].map((s) => s.textContent?.trim())).toEqual(['1', 'Leg Extension', '3 × 12–15']);
    fill('#gcb', 'Khởi động 5 phút đạp xe.');
    expect(page.hasUnsavedChanges()).toBe(true);

    submit();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1' }).flush(phase());
    await render();
    const req = http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' });
    const body = req.request.body as SavePhaseBody;
    expect(body).toMatchObject({
      name: 'PPL + Upper', startDate: '2026-11-30', weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null, version: 'AAAAAAAAB9E=',
    });
    expect(body.sessions.map((s) => [s.id, s.name, s.weekday])).toEqual([['ss1', 'Push', null], ['ss2', 'Legs', 2], [null, 'Upper', 0]]);
    expect(body.sessions[1].exercises).toEqual([
      { id: 'x1', exerciseId: 'e2', sets: 3, reps: '6-8', rir: '1-2', rpe: null, restSeconds: 180, note: 'Chậm 3s' },
    ]);
    expect(body.sessions[2]).toEqual({
      id: null, name: 'Upper', type: null, muscleGroups: 'Đùi trước + Mông', durationMinutes: 75, note: 'Khởi động 5 phút đạp xe.', weekday: 0,
      exercises: [{ id: null, exerciseId: 'e3', sets: 3, reps: '12-15', rir: '0-1', rpe: null, restSeconds: 60, note: null }],
    });
    const saved = phase({ version: 'AAAAAAAAB9I=' });
    saved.sessions[0].weekday = null;
    saved.sessions.push({
      id: 'ss3', position: 2, name: 'Upper', type: null, muscleGroups: 'Đùi trước + Mông', durationMinutes: 75,
      note: 'Khởi động 5 phút đạp xe.', weekday: 0, exercises: [],
    } as PhaseDetail['sessions'][number]);
    req.flush(saved);
    await render();

    const done = el.querySelector('.done')!;
    expect(done.getAttribute('role')).toBe('status');
    expect(done.textContent?.trim()).toBe('Đã thêm buổi Upper vào thứ Hai. Quay lại soạn giáo án');
    expect(done.querySelector('a')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/p1');
    expect(week()[0]).toEqual(['T2', 'Upper', '']);
    expect(el.querySelectorAll('.preview li.new')).toHaveLength(0);
    expect(button('Thêm buổi vào lịch').disabled).toBe(true);
    expect(page.hasUnsavedChanges()).toBe(false);
  });

  // @BR-f05a-phase-buoi-tap-016: buổi mới chưa xếp ngày, chưa có bài vẫn lưu được
  it('adds an empty session without a day when the chosen day is clicked again', async () => {
    const { http, render, dayButton, fill, submit, text } = await setup();

    fill('#tb', 'Upper');
    dayButton('T3').click();
    await render();
    expect(dayButton('T3').getAttribute('aria-pressed')).toBe('false');
    expect(text('.day-note')).toBe('Chưa chọn ngày. Buổi mới sẽ nằm ở mục chưa xếp ngày.');
    submit();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1' }).flush(phase());
    await render();
    const req = http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' });
    const body = req.request.body as SavePhaseBody;
    expect(body.sessions.map((s) => s.weekday)).toEqual([0, 2, null]);
    expect(body.sessions[2].exercises).toEqual([]);
    expect(body.sessions[2].durationMinutes).toBe(60);
    expect(body.sessions[2].muscleGroups).toBeNull();
    req.flush(phase());
    await render();
    expect(text('.done')).toBe('Đã thêm buổi Upper, chưa xếp ngày. Quay lại soạn giáo án');
  });

  // @BR-f05a-phase-buoi-tap-017
  it('requires a session name before calling the API', async () => {
    const { http, submit, text, el } = await setup();

    submit();

    http.expectNone({ method: 'GET', url: '/api/admin/phases/p1' });
    expect(text('.field-err')).toBe('Nhập tên buổi.');
    expect(el.querySelector('#tb')?.getAttribute('aria-invalid')).toBe('true');
  });

  it('removes a picked exercise', async () => {
    const { el, http, render, button, fill } = await setup();

    button('Chọn từ thư viện').click();
    await render();
    fill('select[aria-label="Bài tập từ thư viện"]', 'e4');
    button('Thêm vào buổi').click();
    http.expectOne('/api/admin/phase-exercise-defaults/e4').flush({
      exerciseId: 'e4', name: 'Hip Thrust', muscleGroup: 'Mông', equipment: 'Barbell', videoUrl: null,
      sets: 3, reps: '8-10', rir: '1-2', rpe: '8-9', restSeconds: 120,
    });
    await render();
    (el.querySelector('button[aria-label="Bỏ Hip Thrust"]') as HTMLButtonElement).click();
    await render();

    expect(el.querySelector('.empty')).not.toBeNull();
  });

  it('shows the server message when the phase cannot be saved', async () => {
    const { el, http, render, fill, submit, text, button } = await setup();

    fill('#tb', 'Upper');
    submit();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1' }).flush(phase());
    await render();
    http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' })
      .flush({ code: 'phase.student_ended', title: 'Học viên đã kết thúc coaching.' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(text('.msg')).toBe('Học viên đã kết thúc coaching.');
    expect(el.querySelector('.done')).toBeNull();
    expect(button('Thêm buổi vào lịch').disabled).toBe(false);
  });

  // NFR-f05a-phase-buoi-tap-003
  it('asks before leaving with unsaved input', async () => {
    const { fill, page } = await setup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const guard = (c: SessionAddComponent) => TestBed.runInInjectionContext(() => leaveSessionAddGuard(c, null!, null!, null!));

    expect(guard(page)).toBe(true);
    expect(confirm).not.toHaveBeenCalled();
    fill('#tb', 'Upper');
    expect(guard(page)).toBe(false);
    expect(confirm).toHaveBeenCalledWith(SESSION_LEAVE_CONFIRM);
  });
});
```

- [x] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — build lỗi `Cannot find module './session-add.component'` (spec Task 6–7 và F02–F04 vẫn xanh).

- [x] **Step 3: Viết component**

`frontend/projects/admin/src/app/plans/session-add.component.ts`:
```ts
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { CanDeactivateFn, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ExerciseListItem } from '../exercises/exercise.models';
import { ExercisesApi, problemTitle } from '../exercises/exercises.api';
import { StudentDetail } from '../students/student.models';
import { StudentsApi } from '../students/students.api';
import { PhaseDetail, PhaseExerciseDefaults, SavePhaseBody } from './plan.models';
import { PlansApi } from './plans.api';

/** Nhãn thứ của AdThemBuoi (nút + lịch tuần) — 0 = Thứ Hai … 6 = Chủ nhật (@ADR-f05a-phase-buoi-tap-002). */
const DAY_SHORT = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'] as const;
/** Thứ trong câu "Đã thêm buổi {tên} vào {thứ}." (prototype: "vào thứ Sáu"). */
const DAY_IN_SENTENCE = ['thứ Hai', 'thứ Ba', 'thứ Tư', 'thứ Năm', 'thứ Sáu', 'thứ Bảy', 'Chủ nhật'] as const;
/** Thứ tự option của prototype: "Khoảng 60 phút / 45 / 75". */
const DURATIONS = [60, 45, 75] as const;

export const SESSION_LEAVE_CONFIRM = 'Buổi mới chưa được thêm vào lịch. Rời trang và bỏ những gì đã nhập?';

/** "3 × 8–10" — mã liều dùng gạch nối, hiển thị gạch ngang (en dash). */
export function doseLine(sets: number, reps: string): string {
  return `${sets} × ${reps.replace('-', '–')}`;
}

interface DayCell { k: number; dow: string; now: string; sel: boolean; free: boolean; }
interface WeekRow { k: number; dow: string; n: string; tag: string; isNew: boolean; }
interface LibraryGroup { group: string; items: ExerciseListItem[]; }
type SaveSession = SavePhaseBody['sessions'][number];

/**
 * Thêm buổi (/hoc-vien/:id/giao-an/:phaseId/them-buoi) — prototype AdThemBuoi.
 * Thêm = GET phase mới nhất + buổi mới cuối danh sách + PUT trọn phase (@ADR-f05a-phase-buoi-tap-003).
 */
@Component({
  selector: 'app-session-add',
  imports: [RouterLink],
  templateUrl: './session-add.component.html',
  styleUrl: './session-add.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'onBeforeUnload($event)' },
})
export class SessionAddComponent implements OnInit {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();
  /** Route param `:phaseId`. */
  readonly phaseId = input.required<string>();

  private readonly plans = inject(PlansApi);
  private readonly students = inject(StudentsApi);
  private readonly exercises = inject(ExercisesApi);

  protected readonly student = signal<StudentDetail | null>(null);
  protected readonly phase = signal<PhaseDetail | null>(null);
  protected readonly library = signal<ExerciseListItem[]>([]);
  protected readonly muscleChoices = signal<string[]>([]);
  protected readonly loadFailed = signal(false);
  protected readonly name = signal('');
  protected readonly duration = signal<number>(DURATIONS[0]);
  protected readonly day = signal<number | null>(null);
  protected readonly groups = signal<string[]>([]);
  protected readonly items = signal<PhaseExerciseDefaults[]>([]);
  protected readonly note = signal('');
  protected readonly picking = signal(false);
  protected readonly pick = signal('');
  protected readonly touched = signal(false);
  protected readonly saving = signal(false);
  protected readonly done = signal<string | null>(null);
  protected readonly nameError = signal<string | null>(null);
  protected readonly message = signal<string | null>(null);

  protected readonly durations = DURATIONS;
  protected readonly doseLine = doseLine;
  protected readonly editorLink = computed(() => ['/hoc-vien', this.id(), 'giao-an', this.phaseId()]);

  /** Bài không ẩn, nhóm theo nhóm cơ (thứ tự xuất hiện), tên A→Z trong nhóm. */
  protected readonly libraryGroups = computed<LibraryGroup[]>(() => {
    const map = new Map<string, ExerciseListItem[]>();
    for (const e of this.library()) {
      if (e.isHidden) continue;
      map.set(e.muscleGroup, [...(map.get(e.muscleGroup) ?? []), e]);
    }
    return [...map].map(([group, items]) => ({ group, items: [...items].sort((a, b) => a.name.localeCompare(b.name, 'vi')) }));
  });

  protected readonly days = computed<DayCell[]>(() => DAY_SHORT.map((dow, k) => {
    const o = this.occupant(k);
    return { k, dow, now: o?.name ?? 'Nghỉ', sel: this.day() === k, free: !o };
  }));

  protected readonly dayNote = computed<{ text: string; tone: 'ok' | 'warn' | 'muted' } | null>(() => {
    if (this.done()) return null;
    const k = this.day();
    if (k === null) return { text: 'Chưa chọn ngày. Buổi mới sẽ nằm ở mục chưa xếp ngày.', tone: 'muted' };
    const o = this.occupant(k);
    return o
      ? { text: `Ngày này đã có ${o.name}. Thêm buổi sẽ đưa ${o.name} về mục chưa xếp ngày.`, tone: 'warn' }
      : { text: 'Ngày đang nghỉ, có thể thêm buổi.', tone: 'ok' };
  });

  protected readonly week = computed<WeekRow[]>(() => {
    const pending = !this.done();
    return DAY_SHORT.map((dow, k) => {
      const o = this.occupant(k);
      const isNew = pending && this.day() === k;
      return {
        k, dow, isNew,
        n: isNew ? this.name().trim() || 'Buổi mới' : o?.name ?? 'Nghỉ',
        tag: isNew ? (o ? `Thay ${o.name}` : 'Buổi mới') : '',
      };
    });
  });

  protected readonly impact = computed(() => {
    const p = this.phase();
    if (!p) return '';
    const placed = p.sessions.filter((s) => s.weekday !== null).length;
    const k = this.day();
    const after = !this.done() && k !== null && !this.occupant(k) ? placed + 1 : placed;
    return `${p.name} sẽ có ${after} buổi đã xếp ngày mỗi tuần (số buổi mỗi tuần đang đặt: ${p.sessionsPerWeek}). `
      + 'Học viên chỉ thấy thay đổi sau khi phát hành.';
  });

  async ngOnInit(): Promise<void> {
    try {
      const [phase, student, library, categories] = await Promise.all([
        firstValueFrom(this.plans.getPhase(this.phaseId())),
        firstValueFrom(this.students.get(this.id())),
        firstValueFrom(this.exercises.list()).catch(() => [] as ExerciseListItem[]),
        firstValueFrom(this.exercises.categories()).catch(() => null),
      ]);
      this.phase.set(phase);
      this.student.set(student);
      this.library.set(library);
      this.muscleChoices.set(categories?.muscleGroups.map((m) => m.name) ?? []);
      const free = [0, 1, 2, 3, 4, 5, 6].find((k) => !phase.sessions.some((s) => s.weekday === k));
      this.day.set(free ?? null);
    } catch {
      this.loadFailed.set(true);
    }
  }

  /** NFR-f05a-phase-buoi-tap-003: đã nhập mà chưa thêm. */
  hasUnsavedChanges(): boolean {
    return this.touched() && !this.done();
  }

  protected onBeforeUnload(event: BeforeUnloadEvent): void {
    if (!this.hasUnsavedChanges()) return;
    event.preventDefault();
    event.returnValue = '';
  }

  protected setName(value: string): void {
    this.name.set(value);
    this.nameError.set(null);
    this.touch();
  }

  protected setDuration(value: string): void {
    this.duration.set(Number(value));
    this.touch();
  }

  /** Bấm lại thứ đang chọn → bỏ chọn (@BR-f05a-phase-buoi-tap-016). */
  protected pickDay(k: number): void {
    this.day.set(this.day() === k ? null : k);
    this.touch();
  }

  protected toggleGroup(g: string): void {
    const cur = this.groups();
    this.groups.set(cur.includes(g) ? cur.filter((x) => x !== g) : [...cur, g]);
    this.touch();
  }

  protected setNote(value: string): void {
    this.note.set(value);
    this.touch();
  }

  // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-034: liều mặc định do server tính từ thư viện
  protected async addPicked(): Promise<void> {
    const exerciseId = this.pick();
    if (!exerciseId) return;
    try {
      const d = await firstValueFrom(this.plans.exerciseDefaults(exerciseId));
      this.items.set([...this.items(), d]);
      this.pick.set('');
      this.touch();
    } catch (error) {
      this.message.set(problemTitle(error, 'Không lấy được bài tập. Vui lòng thử lại.'));
    }
  }

  protected removeItem(i: number): void {
    this.items.set(this.items().filter((_, x) => x !== i));
    this.touch();
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving() || this.done()) return;
    const name = this.name().trim();
    // @BR-f05a-phase-buoi-tap-017: tên buổi bắt buộc (server kiểm lại)
    if (!name) {
      this.nameError.set('Nhập tên buổi.');
      return;
    }
    this.saving.set(true);
    this.message.set(null);
    try {
      const fresh = await firstValueFrom(this.plans.getPhase(this.phaseId()));
      const weekday = this.day();
      const saved = await firstValueFrom(this.plans.savePhase(fresh.id, this.bodyWithNewSession(fresh, name, weekday)));
      this.phase.set(saved);
      this.touched.set(false);
      this.done.set(weekday !== null ? `Đã thêm buổi ${name} vào ${DAY_IN_SENTENCE[weekday]}.` : `Đã thêm buổi ${name}, chưa xếp ngày.`);
    } catch (error) {
      this.message.set(problemTitle(error, 'Không thêm được buổi. Vui lòng thử lại.'));
    } finally {
      this.saving.set(false);
    }
  }

  /**
   * Trọn phase mới nhất + buổi mới cuối danh sách (@ADR-f05a-phase-buoi-tap-003).
   * Thứ đã có buổi khác → buổi đó thành chưa xếp ngày (@BR-f05a-phase-buoi-tap-014, @BR-f05a-phase-buoi-tap-015).
   * Chỉ gửi RIR, RPE để null (@BR-f05a-phase-buoi-tap-026: server tính RPE = 10 − RIR).
   */
  private bodyWithNewSession(fresh: PhaseDetail, name: string, weekday: number | null): SavePhaseBody {
    const kept: SaveSession[] = fresh.sessions.map((s) => ({
      id: s.id, name: s.name, type: s.type, muscleGroups: s.muscleGroups, durationMinutes: s.durationMinutes, note: s.note,
      weekday: weekday !== null && s.weekday === weekday ? null : s.weekday,
      exercises: s.exercises.map((e) => ({
        id: e.id, exerciseId: e.exerciseId, sets: e.sets, reps: e.reps, rir: e.rir, rpe: null, restSeconds: e.restSeconds, note: e.note,
      })),
    }));
    const chosen = this.muscleChoices().filter((m) => this.groups().includes(m));
    const added: SaveSession = {
      id: null, name, type: null,
      muscleGroups: chosen.length ? chosen.join(' + ') : null,
      durationMinutes: this.duration(),
      note: this.note().trim() || null,
      weekday,
      exercises: this.items().map((e) => ({
        id: null, exerciseId: e.exerciseId, sets: e.sets, reps: e.reps, rir: e.rir, rpe: null, restSeconds: e.restSeconds, note: null,
      })),
    };
    return {
      name: fresh.name, startDate: fresh.startDate, weeks: fresh.weeks, sessionsPerWeek: fresh.sessionsPerWeek,
      goal: fresh.goal, scheduleNote: fresh.scheduleNote, sessions: [...kept, added], version: fresh.version,
    };
  }

  private occupant(k: number) {
    return this.phase()?.sessions.find((s) => s.weekday === k) ?? null;
  }

  private touch(): void {
    this.touched.set(true);
    this.done.set(null);
    this.message.set(null);
  }
}

/** NFR-f05a-phase-buoi-tap-003: rời trang khi đã nhập mà chưa thêm → hỏi xác nhận. */
export const leaveSessionAddGuard: CanDeactivateFn<SessionAddComponent> = (component) =>
  !component.hasUnsavedChanges() || window.confirm(SESSION_LEAVE_CONFIRM);
```

`frontend/projects/admin/src/app/plans/session-add.component.html`:
```html
@if (loadFailed()) {
  <p class="msg" role="status">Không tải được phase. Vui lòng tải lại trang.</p>
} @else if (phase(); as p) {
  <nav aria-label="Đường dẫn" class="crumbs">
    <a [routerLink]="['/hoc-vien', id()]">{{ student()?.fullName }}</a><span aria-hidden="true">/</span>
    <a [routerLink]="editorLink()">Soạn {{ p.name }}</a><span aria-hidden="true">/</span>
    <span class="here">Thêm buổi</span>
  </nav>
  <h1>Thêm buổi vào lịch tuần</h1>

  <div class="layout">
    <form class="form" novalidate (submit)="submit($event)">
      <div class="grid">
        <div class="field">
          <label for="tb">Tên buổi</label>
          <input class="big" id="tb" type="text" maxlength="100" [value]="name()" [class.err]="!!nameError()"
                 [attr.aria-invalid]="!!nameError()" [attr.aria-describedby]="nameError() ? 'tb-err' : null"
                 (input)="setName($any($event.target).value)" />
          @if (nameError(); as e) {
            <span class="field-err" id="tb-err">{{ e }}</span>
          }
        </div>
        <div class="field">
          <label for="tg">Thời lượng dự kiến</label>
          <select class="big" id="tg" (change)="setDuration($any($event.target).value)">
            @for (m of durations; track m) {
              <option [value]="m" [selected]="m === duration()">Khoảng {{ m }} phút</option>
            }
          </select>
        </div>
      </div>

      <fieldset class="group">
        <legend>Ngày trong tuần</legend>
        <div class="days">
          @for (d of days(); track d.k) {
            <button type="button" class="day" [class.sel]="d.sel" [class.free]="d.free" [attr.aria-pressed]="d.sel" (click)="pickDay(d.k)">
              <span class="dow">{{ d.dow }}</span><span class="now">{{ d.now }}</span>
            </button>
          }
        </div>
        @if (dayNote(); as n) {
          <span class="day-note" [class.ok]="n.tone === 'ok'" [class.warn]="n.tone === 'warn'">{{ n.text }}</span>
        }
      </fieldset>

      <fieldset class="group">
        <legend>Nhóm cơ chính</legend>
        <div class="chips">
          @for (g of muscleChoices(); track g) {
            <button type="button" class="chip" [class.on]="groups().includes(g)" [attr.aria-pressed]="groups().includes(g)"
                    (click)="toggleGroup(g)">{{ g }}</button>
          }
        </div>
      </fieldset>

      <section class="exs" aria-labelledby="h-bt">
        <div class="exs-head">
          <h2 id="h-bt">Bài tập trong buổi</h2>
          <button type="button" class="link" [attr.aria-expanded]="picking()" (click)="picking.set(!picking())">Chọn từ thư viện</button>
        </div>
        @if (picking()) {
          <div class="picker">
            <select class="cell" aria-label="Bài tập từ thư viện" (change)="pick.set($any($event.target).value)">
              <option value="" [selected]="pick() === ''">Chọn bài tập</option>
              @for (g of libraryGroups(); track g.group) {
                <optgroup [label]="g.group">
                  @for (o of g.items; track o.id) {
                    <option [value]="o.id" [selected]="o.id === pick()">{{ o.name }}</option>
                  }
                </optgroup>
              }
            </select>
            <button type="button" class="small" [disabled]="!pick()" (click)="addPicked()">Thêm vào buổi</button>
          </div>
        }
        @if (items().length > 0) {
          <ol class="list">
            @for (e of items(); track $index; let i = $index) {
              <li>
                <span class="i">{{ i + 1 }}</span><span class="n">{{ e.name }}</span><span class="rx">{{ doseLine(e.sets, e.reps) }}</span>
                <button type="button" class="icon-btn" [attr.aria-label]="'Bỏ ' + e.name" (click)="removeItem(i)">✕</button>
              </li>
            }
          </ol>
        } @else {
          <p class="empty">Buổi trống. Chọn bài từ thư viện để bắt đầu.</p>
        }
      </section>

      <div class="field">
        <label for="gcb">Ghi chú cho học viên</label>
        <textarea class="big" id="gcb" rows="2" maxlength="2000" [value]="note()" (input)="setNote($any($event.target).value)"></textarea>
      </div>

      @if (done(); as m) {
        <p class="done" role="status">{{ m }} <a [routerLink]="editorLink()">Quay lại soạn giáo án</a></p>
      }
      @if (message(); as m) {
        <p class="msg" role="status">{{ m }}</p>
      }

      <div class="actions">
        <button type="submit" class="primary" [disabled]="saving() || !!done()">Thêm buổi vào lịch</button>
        <a class="cancel" [routerLink]="editorLink()">Huỷ</a>
      </div>
    </form>

    <aside class="side">
      <section class="preview" aria-labelledby="h-week">
        <h2 id="h-week">Lịch tuần sau khi thêm</h2>
        <ol>
          @for (w of week(); track w.k) {
            <li [class.new]="w.isNew"><span class="w-dow">{{ w.dow }}</span><span class="w-n">{{ w.n }}</span><span class="w-tag">{{ w.tag }}</span></li>
          }
        </ol>
      </section>
      <section class="impact">{{ impact() }}</section>
    </aside>
  </div>
}
```

`frontend/projects/admin/src/app/plans/session-add.component.scss`:
```scss
// AdThemBuoi — giá trị inline của prototype chép nguyên văn (tpl dòng 43–92, style trong factory dòng 105–135)
:host { display: flex; flex-direction: column; gap: 22px; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 44px) 48px; }
.crumbs { font-size: 14px; color: var(--muted); display: flex; gap: 8px; flex-wrap: wrap; }
.crumbs a { color: var(--muted); }
.crumbs .here { color: var(--ink); }
h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 43px; line-height: 1.05; }
h2 { margin: 0; }
.layout { display: flex; flex-wrap: wrap; gap: 22px; align-items: flex-start; }
.form { flex: 999 1 540px; min-width: 0; background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 24px;
  display: flex; flex-direction: column; gap: 20px; }
.grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 14px; }
.field { display: flex; flex-direction: column; gap: 6px; }
.field label { font-size: 14px; font-weight: 600; }
.big { box-sizing: border-box; width: 100%; height: 48px; border-radius: 14px; border: 1px solid var(--field); background: var(--surface);
  color: var(--ink); padding: 0 14px; font: inherit; font-size: 15px; }
.big.err { border-color: var(--alert); }
textarea.big { height: auto; padding: 12px 14px; line-height: 1.5; resize: vertical; }
.field-err { font-size: 12px; color: var(--alert); font-weight: 600; }
.group { margin: 0; padding: 0; border: 0; display: flex; flex-direction: column; gap: 8px; min-width: 0; }
legend { font-size: 14px; font-weight: 600; margin-bottom: 8px; padding: 0; }
.days { display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 6px; }
.day { padding: 8px 2px; border-radius: 12px; font: inherit; font-size: 14px; cursor: pointer; min-width: 0;
  background: var(--bg); color: var(--ink2); border: 1px solid var(--line); }
.day.free { background: var(--surface); color: var(--ink); border: 1px dashed var(--dashed); }
.day.sel { background: var(--primary); color: var(--onPrimary); border: 0; }
.dow { display: block; font-weight: 700; }
// tên buổi dài ở 390px: cắt "…" để 7 nút vẫn một hàng (prototype không có tên dài)
.now { display: block; font-size: 11px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.day-note { font-size: 13px; color: var(--muted); }
.day-note.ok { color: var(--ok); }
.day-note.warn { color: var(--warn); }
.chips { display: flex; flex-wrap: wrap; gap: 6px; }
.chip { height: 40px; padding: 0 16px; border-radius: 999px; font: inherit; font-size: 14px; cursor: pointer;
  background: var(--surface); color: var(--ink); border: 1px solid var(--field); }
.chip.on { background: var(--primary); color: var(--onPrimary); border: 0; font-weight: 600; }
.exs { display: flex; flex-direction: column; gap: 8px; }
.exs-head { display: flex; justify-content: space-between; align-items: baseline; gap: 10px; }
.exs-head h2 { font-family: var(--font-head); font-weight: 700; font-size: 24px; }
// "Chọn từ thư viện": link trong prototype → nút dáng link
.link { border: 0; background: transparent; padding: 0; color: var(--primary); font: inherit; font-size: 14px; font-weight: 600;
  text-decoration: underline; cursor: pointer; }
.link:hover { color: var(--linkHover); }
.picker { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; }
// ô chọn bài: kiểu select trong bảng của AdSoanGiaoAn (38px, radius 10, 14px 600)
.cell { height: 38px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 6px;
  font: inherit; font-size: 14px; font-weight: 600; min-width: 190px; max-width: 100%; }
.small { height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
  font: inherit; font-size: 13px; font-weight: 600; cursor: pointer; }
.small:disabled { opacity: .6; cursor: default; }
.list { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 6px; }
.list li { display: flex; align-items: center; gap: 12px; background: var(--bg); border-radius: 12px; padding: 10px 12px; font-size: 14px; }
.list .i { width: 20px; color: var(--muted); }
.list .n { flex: 1; font-weight: 600; }
.list .rx { color: var(--ink2); }
// nút ✕: kiểu nút "Xoá bài" 32px của bảng AdSoanGiaoAn
.icon-btn { width: 32px; height: 32px; border-radius: 8px; border: 1px solid var(--field); background: var(--surface); color: var(--alert);
  cursor: pointer; font: inherit; font-weight: 700; }
.empty { margin: 0; padding: 16px; border: 1px dashed var(--dashed); border-radius: 12px; font-size: 14px; color: var(--ink2); text-align: center; }
.done { margin: 0; padding: 12px 14px; border-radius: 14px; background: var(--okBg); color: var(--okInk); font-size: 14px; }
.done a { color: var(--okInk); font-weight: 600; }
.msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
.actions { display: flex; flex-wrap: wrap; gap: 10px; }
.primary { box-sizing: border-box; height: 50px; padding: 0 26px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary);
  font-family: var(--font-head); font-weight: 700; font-size: 20px; cursor: pointer; }
.primary:disabled { opacity: .6; cursor: default; }
.cancel { box-sizing: border-box; display: inline-flex; align-items: center; height: 50px; padding: 0 22px; border-radius: 999px;
  border: 1px solid var(--field); color: var(--ink); text-decoration: none; font-weight: 600; }
.cancel:hover { color: var(--ink); }
.side { flex: 1 1 300px; max-width: 400px; display: flex; flex-direction: column; gap: 12px; }
.preview { background: var(--soft); border-radius: 14px; padding: 18px; display: flex; flex-direction: column; gap: 10px; }
.preview h2 { font-size: 16px; font-weight: 600; color: var(--navInk); }
.preview ol { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 6px; }
.preview li { display: flex; align-items: center; gap: 8px; padding: 8px 10px; border-radius: 10px; font-size: 14px; background: var(--surface); }
.preview li.new { background: var(--primary); color: var(--onPrimary); }
.w-dow { width: 32px; color: var(--muted); }
.preview li.new .w-dow { color: inherit; }
.w-n { flex: 1; font-weight: 600; }
.w-tag { font-size: 12px; }
.impact { background: var(--warnBg); border-radius: 12px; padding: 14px 16px; font-size: 14px; line-height: 1.55; }
@media (max-width: 879.98px) { h1 { font-size: 38px; } }
```

- [x] **Step 4: Đăng ký route**

`frontend/projects/admin/src/app/app.routes.ts` — thêm ngay sau route `hoc-vien/:id/giao-an/:phaseId` của Task 7 (route cụ thể hơn, không xung đột vì Angular so khớp đủ đoạn):
```ts
      {
        path: 'hoc-vien/:id/giao-an/:phaseId/them-buoi',
        loadComponent: () => import('./plans/session-add.component').then((m) => m.SessionAddComponent),
        canDeactivate: [(c: import('./plans/session-add.component').SessionAddComponent) => !c.hasUnsavedChanges()
          || window.confirm('Buổi mới chưa được thêm vào lịch. Rời trang và bỏ những gì đã nhập?')],
        title: 'Thêm buổi — Khu vực coach',
      },
```
> Không import tĩnh `leaveSessionAddGuard` vào `app.routes.ts` (sẽ kéo component ra khỏi lazy chunk). Nếu Task 7 đã có `unsavedChangesGuard` generic dạng `CanDeactivateFn<{ hasUnsavedChanges(): boolean }>` thì dùng nó thay cho hàm inline trên — khi đó câu xác nhận là câu của Task 7 và `SESSION_LEAVE_CONFIRM` chỉ còn dùng trong `leaveSessionAddGuard` (giữ cho spec). Ghi lại lựa chọn trong commit message.

- [x] **Step 5: Chạy — kỳ vọng PASS**

Run: `cd frontend && npm run test:ci`
Expected: PASS — `SessionAddComponent` 8 test xanh; spec Task 6–7 và F01–F04 không đổi; `0 failed`.

Run: `cd frontend && npx ng build admin`
Expected: build thành công, có lazy chunk `session-add-component`; không cảnh báo budget mới.

Kiểm tay (compose chạy Task 1–7; từ Soạn phase bấm "+ Thêm buổi") ở **390px** và **1280px**, đặt cạnh `docs/duobexiuuu-coaching-design.html` page `AdThemBuoi`:
- 1280px: form trái + aside phải (≤ 400px); 2 ô 48px trên một hàng; 7 nút ngày đều nhau — ngày nghỉ viền đứt hồng, ngày có buổi nền `--bg`, ngày chọn nền `--primary`; câu dưới xanh (nghỉ) / vàng (có buổi); chip nhóm cơ 40px; "Chọn từ thư viện" mở select nhóm theo nhóm cơ + "Thêm vào buổi"; danh sách bài nền `--bg` "3 × 8–10"; nút "Thêm buổi vào lịch" 50px Barlow 20px + "Huỷ"; aside nền `--soft` "Lịch tuần sau khi thêm" (dòng ngày mới nền `--primary`, nhãn "Buổi mới"/"Thay …"), hộp vàng tác động.
- Thêm vào thứ đang có buổi → hộp xanh "Đã thêm buổi … vào thứ …" + link; về Soạn phase thấy buổi mới đúng thứ, buổi cũ của thứ đó ở mục chưa xếp ngày (câu "Chưa xếp ngày cho: …" của Task 7).
- Nhập tên rồi bấm "Huỷ" → hộp xác nhận; bấm Huỷ trong hộp → ở lại, dữ liệu còn nguyên. Tải lại trang (F5) khi đã nhập → trình duyệt hỏi.
- 390px: aside xuống dưới form; 7 nút ngày vẫn một hàng, tên buổi dài cắt "…"; H1 38px; trang không cuộn ngang.

- [x] **Step 6: Commit**
```bash
git add frontend/projects/admin/src/app/plans/session-add.component.ts frontend/projects/admin/src/app/plans/session-add.component.html \
  frontend/projects/admin/src/app/plans/session-add.component.scss frontend/projects/admin/src/app/plans/session-add.component.spec.ts \
  frontend/projects/admin/src/app/app.routes.ts
git commit -F - <<'EOF'
feat(admin): add-session screen (weekday picker, muscle chips, library exercises, week preview)

Saving re-reads the phase and PUTs it whole with the new session; picking an occupied weekday
moves the session already there to unscheduled (BR-f05a-phase-buoi-tap-014/015).

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
```

---
### Task 9: E2E @web soạn phase + route admin trong CLAUDE.md

Bind 2 scenario `@web` của `features/giao-an/soan/phase-buoi-tap.feature` (living doc đã khoá — KHÔNG sửa): **BR-f05a-phase-buoi-tap-015** "Chuyển buổi sang thứ khác" và outline **BR-f05a-phase-buoi-tap-026** "Nhập một chỉ số, chỉ số còn lại tự tính" (3 dòng Examples) → 4 pickle. Background `coach "Coach Duobexiuuu" đã đăng nhập` đã có ở `student-profile.steps.ts` — dùng lại, không định nghĩa lại. Feature-level `@api` vẫn có trên 2 scenario này (thừa kế) nhưng Reqnroll chạy với `Category!=web` nên không đụng; CucumberJS chỉ chạy `@web and not @manual`.

Dữ liệu có sẵn (Given) đi qua API, thao tác coach (When) đi qua UI Soạn phase, kiểm (Then) qua UI **và** API (lưu thật):
- Học viên "Phạm Hoàng Quân" tạo mới mỗi scenario qua `POST /api/admin/students` với email gắn hậu tố `+e2e<timestamp><rand>` (DB compose giữ dữ liệu giữa các lần chạy; email là duy nhất). Phase thuộc riêng học viên đó nên tên phase không cần hậu tố.
- Bài "Hack Squat" của BR-026 tạo mới qua `POST /api/admin/exercises` với tên gắn hậu tố ` e2e<timestamp><rand>` (tránh trùng bài nạp sẵn "Hack Squat" và bài của lần chạy trước — BR-f03-thu-vien-bai-tap-001). Liều ban đầu đặt RIR "3" để cả 3 dòng Examples đều *đổi* giá trị.
- Phase tạo bằng `POST /api/admin/students/{id}/phases` (ngày bắt đầu = hôm nay giờ VN, 4 tuần, 4 buổi/tuần) rồi `PUT /api/admin/phases/{id}` kèm `version` để có buổi/bài.

Mỗi lần chạy e2e để lại 4 học viên, 4 phase nháp và 3 bài có hậu tố trong DB compose (giống F02–F04). Bài trong phase không xoá được (BR-f05a-phase-buoi-tap-033) — chấp nhận, như F03 để lại bài.

Cập nhật `CLAUDE.md`: 2 dòng `AdSoanGiaoAn`/`AdThemBuoi` của bảng page key dùng route thật; thêm dòng màn Giáo án (suy ra); câu route web admin liệt kê 3 route mới + khối "Đang xem học viên".

**Files:**
- Create: `frontend/e2e/steps/plan-editor.steps.ts`
- Modify: `frontend/e2e/support/world.ts`
- Modify: `CLAUDE.md`

**Interfaces:**
- Consumes (Task 7 — Soạn phase `/hoc-vien/:id/giao-an/:phaseId`): H1 "Soạn {tên phase}"; tab (`role=tab`) "Lịch và buổi tập" có `aria-selected`; lưới "Xếp buổi vào ngày" có 7 `select` với `aria-label` "Buổi tập Thứ 2" … (đúng prototype `AdSoanGiaoAn`: `aria-label="Buổi tập {{ d.dow }}"`), option "OFF" + một option mỗi buổi mà **chữ của option chứa tên buổi hoặc mã kiểu buổi** (so không phân biệt hoa/thường: "Push"/"PUSH"); buổi đầu tiên đang được chọn khi mở tab; bảng bài có `thead th` "#", "Bài tập", "Sets", "Reps", "RIR", "RPE", "Nghỉ", "Ghi chú", "Thao tác" (prototype) và mỗi dòng `tbody tr` có `select[aria-label^="Bài tập "]` với option đang chọn = tên bài; ô RIR/RPE là `select` có option hiển thị gạch ngang ("1–2", "9–10"); nút "Lưu nháp" gửi `PUT /api/admin/phases/{id}` → 200. **Giả định:** step tìm ô RIR/RPE theo cột tiêu đề, không theo `aria-label` của ô, nên Task 7 đặt nhãn gì cũng chạy; nếu Task 7 đổi `aria-label` ô thứ hoặc chữ "OFF" thì sửa hằng `DAYS`/chuỗi "OFF" trong step.
- Consumes (API Task 1–4): `POST /api/admin/students/{studentId}/phases` → 201 `PhaseDetailDto`; `PUT /api/admin/phases/{id}` (body + `version`) → 200; `GET /api/admin/phases/{id}` → `sessions[].{ name, weekday, exercises[].{ name, rir, rpe } }` (mã liều gạch nối "1-2"). F02 — `POST /api/admin/students` `{ fullName, email }` → 201 `{ id }`; step `coach {string} đã đăng nhập`. F03 — `GET /api/admin/exercise-categories` (có nhóm cơ "Đùi trước", dụng cụ "Machine" của dữ liệu nạp sẵn), `POST /api/admin/exercises` `{ name, muscleGroupId, equipmentId }` → 201 `{ id }`. F00 — `POST /api/auth/login` (`app: 'admin'`), `ADMIN`, `ADMIN_URL`.
- Produces: `E2EWorld.plan`, `E2EWorld.planExercises`; step defs `@web`:
  - `/^học viên "([^"]*)" có phase nháp "([^"]*)" với buổi "([^"]*)" vào (thứ Hai|…|Chủ nhật)$/`
  - `/^coach xếp buổi "([^"]*)" sang (thứ Hai|…|Chủ nhật)$/`
  - `/^(thứ Hai|…|Chủ nhật) của phase "([^"]*)" là buổi "([^"]*)"$/`, `/^(thứ Hai|…|Chủ nhật) của phase "([^"]*)" là ngày nghỉ$/`
  - `học viên {string} có phase nháp {string} với bài {string} trong buổi {string}`
  - `/^coach đặt (RIR|RPE) của "([^"]*)" là "([^"]*)"$/`
  - `{string} có RIR {string} và RPE {string}`

  Không trùng step cũ (đã grep `frontend/e2e/steps`); regex neo `^…$` và chỉ nhận RIR|RPE nên không khớp "coach đặt thời gian nghỉ của …" (scenario `@api`, không chạy ở CucumberJS).

- [x] **Step 1: Chạy e2e soạn phase — kỳ vọng FAIL (undefined)**

Run (compose chạy Task 1–8; `deploy/.env` có `AUTH_PERMIT_PER_MINUTE=1000`):
```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
cd frontend && npm run e2e -- --tags "@web and not @manual and (@BR-f05a-phase-buoi-tap-015 or @BR-f05a-phase-buoi-tap-026)"
```
> Lọc bằng tag, không dùng `--name` (tên scenario có thể khớp scenario của feature khác); biểu thức ghi đủ `@web and not @manual` để kết quả không phụ thuộc cách cucumber-js gộp `tags` của CLI với `tags` trong `e2e/cucumber.mjs`. Tag Rule (`@BR-…`) được scenario bên trong thừa kế.

Expected: FAIL — `4 scenarios (4 undefined)`; Background đã bind; các step `học viên "Phạm Hoàng Quân" có phase nháp …`, `coach xếp buổi …`, `coach đặt RIR …`, `"Hack Squat" có RIR …` báo `Undefined`.

- [x] **Step 2: Thêm state vào world**

`frontend/e2e/support/world.ts` — thêm field trong `E2EWorld`, sau `foodSuffix`:
```ts
  /** F05a: học viên + phase nháp tạo qua API trong scenario soạn phase. */
  plan: { studentId: string; phaseId: string; phaseName: string } | null = null;
  /** F05a: tên bài viết trong feature → tên thật (có hậu tố " e2e…") trong thư viện. */
  planExercises: Record<string, string> = {};
```

- [x] **Step 3: Viết step definitions + cập nhật CLAUDE.md**

`frontend/e2e/steps/plan-editor.steps.ts`:
```ts
import { Given, Then, When } from '@cucumber/cucumber';
import type { Locator, Page } from 'playwright';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL } from '../support/env';
import { E2EWorld } from '../support/world';

/** Thứ viết trong feature → weekday của API (0 = Thứ Hai … 6 = Chủ nhật, @ADR-f05a-phase-buoi-tap-002) + nhãn ô của Soạn phase. */
const DAYS: Record<string, { weekday: number; label: string }> = {
  'thứ Hai': { weekday: 0, label: 'Thứ 2' }, 'thứ Ba': { weekday: 1, label: 'Thứ 3' }, 'thứ Tư': { weekday: 2, label: 'Thứ 4' },
  'thứ Năm': { weekday: 3, label: 'Thứ 5' }, 'thứ Sáu': { weekday: 4, label: 'Thứ 6' }, 'thứ Bảy': { weekday: 5, label: 'Thứ 7' },
  'Chủ nhật': { weekday: 6, label: 'Chủ nhật' },
};
const DAY = '(thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật)';
const re = (pattern: string) => new RegExp(`^${pattern}$`);

interface ApiExercise { name: string; rir: string; rpe: string; }
interface ApiSession { name: string; weekday: number | null; exercises: ApiExercise[]; }
interface ApiPhase { id: string; name: string; version: string; sessions: ApiSession[]; }
interface Category { id: string; name: string; }

const unique = () => `e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;
/** "1–2" (hiển thị) → "1-2" (mã API). */
const code = (shown: string) => shown.replace('–', '-');

async function authHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/auth/login`,
    { data: { email: ADMIN.email, password: ADMIN.password, app: 'admin' } });
  expect(res.ok()).toBe(true);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

/** Ngày nghiệp vụ hôm nay theo giờ Việt Nam (UTC+7), dạng yyyy-MM-dd. */
function todayVn(): string {
  return new Date(Date.now() + 7 * 3600_000).toISOString().slice(0, 10);
}

/** Tạo học viên (email duy nhất) + phase nháp, rồi lưu buổi/bài qua PUT (dữ liệu có sẵn của Given). */
async function givenPhase(world: E2EWorld, fullName: string, phaseName: string, sessions: unknown[]): Promise<void> {
  const headers = await authHeaders(world);
  const student = await world.page.request.post(`${ADMIN_URL}/api/admin/students`, {
    headers, data: { fullName, email: `quan.pham+${unique()}@example.com` },
  });
  expect(student.status()).toBe(201);
  const { id: studentId } = (await student.json()) as { id: string };
  const info = { name: phaseName, startDate: todayVn(), weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null };
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, { headers, data: info });
  expect(created.status()).toBe(201);
  const phase = (await created.json()) as ApiPhase;
  const saved = await world.page.request.put(`${ADMIN_URL}/api/admin/phases/${phase.id}`, {
    headers, data: { ...info, sessions, version: phase.version },
  });
  expect(saved.status()).toBe(200);
  world.plan = { studentId, phaseId: phase.id, phaseName };
}

async function readPhase(world: E2EWorld): Promise<ApiPhase> {
  const res = await world.page.request.get(`${ADMIN_URL}/api/admin/phases/${world.plan!.phaseId}`, { headers: await authHeaders(world) });
  expect(res.ok()).toBe(true);
  return (await res.json()) as ApiPhase;
}

/** Bài mới trong thư viện coach (tên có hậu tố), trả id. */
async function createExercise(world: E2EWorld, written: string): Promise<string> {
  const headers = await authHeaders(world);
  const cats = await world.page.request.get(`${ADMIN_URL}/api/admin/exercise-categories`, { headers });
  expect(cats.ok()).toBe(true);
  const { muscleGroups, equipment } = (await cats.json()) as { muscleGroups: Category[]; equipment: Category[] };
  const pick = (list: Category[], name: string) => {
    const found = list.find((c) => c.name === name);
    if (!found) throw new Error(`Danh mục không có "${name}"`);
    return found.id;
  };
  const name = `${written} ${unique()}`;
  const res = await world.page.request.post(`${ADMIN_URL}/api/admin/exercises`, {
    headers, data: { name, muscleGroupId: pick(muscleGroups, 'Đùi trước'), equipmentId: pick(equipment, 'Machine') },
  });
  expect(res.status()).toBe(201);
  world.planExercises[written] = name;
  return ((await res.json()) as { id: string }).id;
}

/** Mở Soạn phase của scenario, sang tab "Lịch và buổi tập". */
async function openSchedule(world: E2EWorld): Promise<Page> {
  const { studentId, phaseId, phaseName } = world.plan!;
  const page = world.page;
  await page.goto(`${ADMIN_URL}/hoc-vien/${studentId}/giao-an/${phaseId}`);
  await expect(page.getByRole('heading', { level: 1, name: `Soạn ${phaseName}`, exact: true })).toBeVisible();
  const tab = page.getByRole('tab', { name: 'Lịch và buổi tập', exact: true });
  await tab.click();
  await expect(tab).toHaveAttribute('aria-selected', 'true');
  return page;
}

/** Bấm "Lưu nháp" và chờ PUT phase trả 200. */
async function saveDraft(world: E2EWorld): Promise<void> {
  const path = `/api/admin/phases/${world.plan!.phaseId}`;
  const [res] = await Promise.all([
    world.page.waitForResponse((r) => r.request().method() === 'PUT' && new URL(r.url()).pathname === path),
    world.page.getByRole('button', { name: 'Lưu nháp', exact: true }).click(),
  ]);
  expect(res.status()).toBe(200);
}

const daySelect = (page: Page, day: string) => page.getByLabel(`Buổi tập ${DAYS[day].label}`, { exact: true });
const checked = (select: Locator) => select.locator('option:checked');

/** Dòng bảng bài có ô "Bài tập …" đang chọn đúng tên bài thật. */
function exerciseRow(page: Page, realName: string): Locator {
  return page.locator('tbody tr').filter({
    has: page.locator('select[aria-label^="Bài tập "]', { has: page.locator('option:checked', { hasText: realName }) }),
  });
}

/** Ô select ở cột có tiêu đề `header` của dòng bài (tìm theo cột, không phụ thuộc aria-label của ô). */
async function cellSelect(page: Page, row: Locator, header: string): Promise<Locator> {
  const headers = (await page.locator('thead th').allTextContents()).map((t) => t.trim());
  const index = headers.indexOf(header);
  if (index < 0) throw new Error(`Bảng bài không có cột "${header}" (có: ${headers.join(', ')})`);
  return row.locator('td').nth(index).locator('select');
}

// @BR-f05a-phase-buoi-tap-015
Given(re(`học viên "([^"]*)" có phase nháp "([^"]*)" với buổi "([^"]*)" vào ${DAY}`),
  async function (this: E2EWorld, fullName: string, phaseName: string, session: string, day: string) {
    await givenPhase(this, fullName, phaseName, [{
      id: null, name: session, type: session.toUpperCase(), muscleGroups: null, durationMinutes: null, note: null,
      weekday: DAYS[day].weekday, exercises: [],
    }]);
  });

// @BR-f05a-phase-buoi-tap-015: chọn buổi ở ô thứ mới → ô thứ cũ thành OFF, rồi Lưu nháp
When(re(`coach xếp buổi "([^"]*)" sang ${DAY}`), async function (this: E2EWorld, session: string, day: string) {
  const page = await openSchedule(this);
  const select = daySelect(page, day);
  const labels = (await select.locator('option').allTextContents()).map((t) => t.trim());
  const label = labels.find((l) => l !== 'OFF' && l.toLowerCase().includes(session.toLowerCase()));
  if (!label) throw new Error(`Ô ${day} không có buổi "${session}" (có: ${labels.join(', ')})`);
  await select.selectOption({ label });
  await saveDraft(this);
});

// @BR-f05a-phase-buoi-tap-015
Then(re(`${DAY} của phase "([^"]*)" là buổi "([^"]*)"`), async function (this: E2EWorld, day: string, phaseName: string, session: string) {
  const shown = (await checked(daySelect(this.page, day)).textContent())?.trim().toLowerCase() ?? '';
  expect(shown).toContain(session.toLowerCase());
  const phase = await readPhase(this);
  expect(phase.name).toBe(phaseName);
  expect(phase.sessions.filter((s) => s.weekday === DAYS[day].weekday).map((s) => s.name)).toEqual([session]);
});

// @BR-f05a-phase-buoi-tap-015
Then(re(`${DAY} của phase "([^"]*)" là ngày nghỉ`), async function (this: E2EWorld, day: string, phaseName: string) {
  await expect(checked(daySelect(this.page, day))).toHaveText('OFF');
  const phase = await readPhase(this);
  expect(phase.name).toBe(phaseName);
  expect(phase.sessions.filter((s) => s.weekday === DAYS[day].weekday)).toEqual([]);
});

// @BR-f05a-phase-buoi-tap-026 — RIR ban đầu "3" (RPE 7) để mỗi dòng Examples đều đổi giá trị
Given('học viên {string} có phase nháp {string} với bài {string} trong buổi {string}',
  async function (this: E2EWorld, fullName: string, phaseName: string, exercise: string, session: string) {
    const exerciseId = await createExercise(this, exercise);
    await givenPhase(this, fullName, phaseName, [{
      id: null, name: session, type: session.toUpperCase(), muscleGroups: null, durationMinutes: null, note: null, weekday: 2,
      exercises: [{ id: null, exerciseId, sets: 3, reps: '8-10', rir: '3', rpe: null, restSeconds: 120, note: null }],
    }]);
  });

// @BR-f05a-phase-buoi-tap-026: chọn RIR hoặc RPE trên bảng bài của Soạn phase (giá trị hiển thị có gạch ngang "1–2")
When(re('coach đặt (RIR|RPE) của "([^"]*)" là "([^"]*)"'), async function (this: E2EWorld, metric: string, exercise: string, value: string) {
  const page = await openSchedule(this);
  const row = exerciseRow(page, this.planExercises[exercise]);
  await expect(row).toHaveCount(1);
  await (await cellSelect(page, row, metric)).selectOption({ label: value });
});

// @BR-f05a-phase-buoi-tap-026: chỉ số còn lại tự tính trên màn; Lưu nháp thì server giữ đúng cặp
Then('{string} có RIR {string} và RPE {string}', async function (this: E2EWorld, exercise: string, rir: string, rpe: string) {
  const realName = this.planExercises[exercise];
  const row = exerciseRow(this.page, realName);
  await expect(checked(await cellSelect(this.page, row, 'RIR'))).toHaveText(rir);
  await expect(checked(await cellSelect(this.page, row, 'RPE'))).toHaveText(rpe);
  await saveDraft(this);
  const saved = (await readPhase(this)).sessions.flatMap((s) => s.exercises).find((e) => e.name === realName);
  expect(saved).toMatchObject({ rir: code(rir), rpe: code(rpe) });
});
```

`CLAUDE.md` — bảng page key: sửa 2 dòng và thêm dòng màn Giáo án ngay trước `AdSoanGiaoAn`:
```diff
-| `AdSoanGiaoAn` | AD04 Soạn giáo án | admin | `/students/:id/phases/:phaseId/edit` |
-| `AdThemBuoi` | AD04 Thêm buổi tập | admin | `/students/:id/phases/:phaseId/sessions/new` |
+| — (suy ra — F05a) | Giáo án (danh sách phase của học viên) | admin | `/hoc-vien/:id/giao-an` |
+| `AdSoanGiaoAn` | AD04 Soạn giáo án | admin | `/hoc-vien/:id/giao-an/:phaseId` |
+| `AdThemBuoi` | AD04 Thêm buổi tập | admin | `/hoc-vien/:id/giao-an/:phaseId/them-buoi` |
```
và câu route web admin (dòng 143 hiện tại):
```diff
-Route web admin dùng tiếng Việt (ADR-f02-ho-so-hoc-vien-008): đã có `/dashboard` (trang đích), `/hoc-vien/moi`, `/hoc-vien/:id`, `/hoc-vien/:id/sua`, `/thu-vien/bai-tap` (`?bai=<id>` chọn sẵn bài), `/thu-vien/bai-tap/moi`, `/thu-vien/bai-tap/:id/sua`, `/thu-vien/thuc-pham`, `/thu-vien/thuc-pham/moi`, `/thu-vien/thuc-pham/:id/sua`. Route của màn chưa làm trong bảng vẫn là gợi ý — khi làm, đặt tiếng Việt dưới tiền tố `/hoc-vien/:id/…` (màn theo học viên) hoặc `/thu-vien/…` (thư viện dùng chung).
+Route web admin dùng tiếng Việt (ADR-f02-ho-so-hoc-vien-008): đã có `/dashboard` (trang đích), `/hoc-vien/moi`, `/hoc-vien/:id`, `/hoc-vien/:id/sua`, `/hoc-vien/:id/giao-an`, `/hoc-vien/:id/giao-an/:phaseId`, `/hoc-vien/:id/giao-an/:phaseId/them-buoi`, `/thu-vien/bai-tap` (`?bai=<id>` chọn sẵn bài), `/thu-vien/bai-tap/moi`, `/thu-vien/bai-tap/:id/sua`, `/thu-vien/thuc-pham`, `/thu-vien/thuc-pham/moi`, `/thu-vien/thuc-pham/:id/sua`. Khi ở `/hoc-vien/:id/**`, rail có khối "Đang xem học viên" (Hồ sơ, Giáo án). Route của màn chưa làm trong bảng vẫn là gợi ý — khi làm, đặt tiếng Việt dưới tiền tố `/hoc-vien/:id/…` (màn theo học viên) hoặc `/thu-vien/…` (thư viện dùng chung).
```

- [x] **Step 4: Chạy — kỳ vọng PASS**

Run:
```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
cd frontend && npm run e2e -- --tags "@web and not @manual and (@BR-f05a-phase-buoi-tap-015 or @BR-f05a-phase-buoi-tap-026)"
```
Expected: PASS — `4 scenarios (4 passed)` (BR-015 + 3 dòng Examples BR-026), không `undefined`/`ambiguous`; scenario chỉ `@api` (vd. "Một buổi ở hai thứ thì không được lưu") và `@manual` không chạy.

Run (chạy lại ngay — kiểm email/tên bài có hậu tố, dữ liệu lần trước không làm hỏng): cùng lệnh `npm run e2e -- --tags …` trên.
Expected: `4 scenarios (4 passed)`.

Run (toàn bộ @web — không phá F00–F04): `cd frontend && npm run e2e`
Expected: mọi scenario `@web` passed, không step `ambiguous`.

Run: `cd frontend && npm run test:ci && npx ng build admin`
Expected: PASS; build thành công.

Run (máy ít RAM — dừng compose trước suite backend):
```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env stop
cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"
```
Expected: PASS — 0 failed; mọi scenario `@api` của `phase-buoi-tap.feature` đã bind ở Task 1–5 (không còn missing step); 2 scenario `@web` và 2 `@manual` bị lọc.

- [x] **Step 5: Kiểm tay (bắt buộc trước khi coi là xong)**

Bật lại compose: `docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --wait`.

1. **So giao diện** ở **390px** và **1280px** với prototype `docs/duobexiuuu-coaching-design.html` (page `AdSoanGiaoAn`, `AdThemBuoi`; giá trị tham chiếu trong `.kv/sdd/proto/AdSoanGiaoAn.md`, `.kv/sdd/proto/AdThemBuoi.md` — tạo lại bằng `node .kv/sdd/proto/extract.cjs docs/duobexiuuu-coaching-design.html AdSoanGiaoAn AdThemBuoi` nếu thiếu):
   - Rail: ở `/hoc-vien/:id`, `/hoc-vien/:id/giao-an`, `/hoc-vien/:id/giao-an/:phaseId`, `/hoc-vien/:id/giao-an/:phaseId/them-buoi` có khối "Đang xem học viên" (tên học viên, mục "Hồ sơ", "Giáo án"); mục active đúng (`aria-current="page"`, nền `rgba(255,92,157,.16)`, viền trái `#FF5C9D`); ở `/dashboard`, `/thu-vien/**` không có khối.
   - Giáo án (suy ra): H1, danh sách phase (tên, dd/MM–dd/MM, số tuần, nhãn "Nháp"), "Tạo phase mới", xoá nháp có hỏi xác nhận; học viên Đã kết thúc chỉ xem.
   - Soạn phase: checklist kiểm tay của Task 7 (2 tab, lưới "Xếp buổi vào ngày" `minmax(128px,1fr)`, bảng bài `min-width: 900px` cuộn ngang trong khung ở 390px, câu "Chọn RIR thì RPE tự nhảy theo (RIR + RPE = 10), và ngược lại.").
   - Thêm buổi: checklist Step 5 Task 8.
   - 390px: H1 38px, trang không cuộn ngang (chỉ bảng cuộn); 1280px: H1 43px.
   - Rời trang khi còn thay đổi (Soạn phase, Thêm buổi): bấm link rail → hộp xác nhận; F5 → trình duyệt hỏi (NFR-f05a-phase-buoi-tap-003).
2. **Đo p95** (`NFR-f05a-phase-buoi-tap-001`): phase 52 tuần × 7 buổi × 12 bài; gọi `GET` và `PUT` phase mỗi loại 50 lần; p95 (giá trị thứ 48/50 sau khi sắp) < 0,5 s. Script chỉ chạy tay, đặt ngoài repo (scratchpad), không commit — `perf-f05a.mjs`:
```js
// node perf-f05a.mjs   (Node ≥ 18; compose đang chạy; gọi API trực tiếp cổng 8080)
const API = 'http://localhost:8080';
const json = async (res) => {
  if (!res.ok) throw new Error(`${res.status} ${await res.text()}`);
  return res.status === 204 ? null : res.json();
};
const { accessToken } = await json(await fetch(`${API}/api/auth/login`, {
  method: 'POST', headers: { 'content-type': 'application/json' },
  body: JSON.stringify({ email: 'admin@coaching.local', password: 'Admin@12345', app: 'admin' }),
}));
const headers = { authorization: `Bearer ${accessToken}`, 'content-type': 'application/json' };
const call = (method, path, body) => fetch(`${API}${path}`, { method, headers, body: body && JSON.stringify(body) }).then(json);

const student = await call('POST', '/api/admin/students', { fullName: 'Perf F05a', email: `perf.f05a+${Date.now()}@example.com` });
const startDate = new Date(Date.now() + 7 * 3600_000).toISOString().slice(0, 10);
const info = { name: 'Perf 52 tuần', startDate, weeks: 52, sessionsPerWeek: 7, goal: null, scheduleNote: null };
let phase = await call('POST', `/api/admin/students/${student.id}/phases`, info);
const library = (await call('GET', '/api/admin/exercises')).slice(0, 12);
if (library.length < 12) throw new Error('Cần ≥ 12 bài không ẩn trong thư viện');
const sessions = Array.from({ length: 7 }, (_, d) => ({
  id: null, name: `Buổi ${d + 1}`, type: 'FULL BODY', muscleGroups: null, durationMinutes: 60, note: null, weekday: d,
  exercises: library.map((e) => ({
    id: null, exerciseId: e.id, sets: 3, reps: '8-10', rir: '1-2', rpe: null, restSeconds: 120, note: 'Ghi chú perf',
  })),
}));
phase = await call('PUT', `/api/admin/phases/${phase.id}`, { ...info, sessions, version: phase.version });

const report = (label, times) => {
  times.sort((a, b) => a - b);
  console.log(`${label} p50=${times[24].toFixed(0)}ms p95=${times[47].toFixed(0)}ms max=${times[49].toFixed(0)}ms`);
};
const gets = [];
for (let i = 0; i < 50; i++) {
  const t = performance.now();
  await call('GET', `/api/admin/phases/${phase.id}`);
  gets.push(performance.now() - t);
}
report('GET phase', gets);
const puts = [];
for (let i = 0; i < 50; i++) {
  const cur = await call('GET', `/api/admin/phases/${phase.id}`); // lấy version mới nhất, không tính vào thời gian PUT
  const body = {
    ...info, version: cur.version,
    sessions: cur.sessions.map((s) => ({ ...s, exercises: s.exercises.map((e) => ({ ...e, rpe: null })) })),
  };
  const t = performance.now();
  await call('PUT', `/api/admin/phases/${phase.id}`, body);
  puts.push(performance.now() - t);
}
report('PUT phase', puts);
```
   Expected: `GET phase … p95=` và `PUT phase … p95=` đều < `500ms`. Mở thêm Soạn phase của phase này ở 1280px: chuyển tab/buổi không giật, "Lưu nháp" xong không chờ lâu. Nếu p95 ≥ 500 ms thì dừng và báo lại (không đổi index/truy vấn ngoài Task 1–4 khi chưa bàn). Học viên "Perf F05a" để lại trong DB compose, không ảnh hưởng e2e.

- [x] **Step 6: Commit**
```bash
git add frontend/e2e/steps/plan-editor.steps.ts frontend/e2e/support/world.ts CLAUDE.md
git commit -F - <<'EOF'
test(e2e): phase editor @web scenarios (move session to another weekday, RIR/RPE auto-fill); document plan routes

Manual: visual 390/1280 vs AdSoanGiaoAn/AdThemBuoi checked; NFR-f05a-phase-buoi-tap-001
p95 GET=<..>ms PUT=<..>ms (52 weeks x 7 sessions x 12 exercises).

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
```
(Thay `<..>` bằng số đo thật ở Step 5.)

---

#### Lệch so với skeleton / prototype (Task 8–9)

- **Task 8 tự chứa**: không dùng helper nội bộ của Task 7 (model nháp, `assignDay`, `toSaveBody`, guard rời trang). Quy tắc "chọn thứ đang có buổi → buổi kia thành chưa xếp ngày" viết lại trong `bodyWithNewSession` (cùng BR-014/015 với lưới "Xếp buổi vào ngày" của Task 7). Nếu Task 7 đã có `unsavedChangesGuard` generic thì route Thêm buổi dùng nó (Step 4 Task 8).
- Nhãn thứ của Thêm buổi là "T2".."CN" (prototype `AdThemBuoi`), khác "Thứ 2".."CN" của Soạn phase → hằng riêng `DAY_SHORT`, `DAY_IN_SENTENCE`, `DURATIONS` trong `session-add.component.ts`; `doseLine` cũng khai báo tại chỗ (không giả định tên hàm hiển thị của `dose.ts`).
- Bỏ fieldset "Cách tạo nội dung buổi" (Nhân bản buổi / Từ template / Buổi trống) — nhân bản/template là Non-Goal (spec §5); buổi mới luôn trống.
- "Chọn từ thư viện" là nút mở ô chọn bài ngay trên form (prototype là link sang `AdThuVien`, rời trang sẽ mất phần đã nhập).
- Chip "Nhóm cơ chính" lấy từ danh mục nhóm cơ thật của thư viện F03, không phải 6 chip cứng của prototype; buổi mới không có "Kiểu buổi" (`type: null`, như prototype — chọn ở Soạn phase).
- Câu cảnh báo khi chọn thứ đã có buổi đổi từ "Thêm buổi sẽ thay buổi hiện có." (prototype) thành "…sẽ đưa {buổi} về mục chưa xếp ngày." vì F05a không xoá buổi cũ; câu tác động bỏ vế "Chỉ tiêu buổi hoàn thành trong review tuần tự đổi theo." (review là F06+) và nói số buổi *đã xếp ngày* so với số buổi mỗi tuần đang đặt.
- Thời lượng mặc định 60 phút (option đầu của prototype) → buổi tạo ở Thêm buổi luôn có thời lượng; Soạn phase vẫn cho để trống.
- Route Thêm buổi dùng `canDeactivate` inline (không import tĩnh component vào `app.routes.ts` để giữ lazy chunk).
- e2e: BR-015 Given đặt `type` = tên buổi viết hoa ("PUSH"); BR-026 tạo bài "Hack Squat e2e…" riêng (không dùng bài nạp sẵn) và đặt RIR ban đầu "3"; mỗi Then kiểm cả UI lẫn API (Then của BR-026 bấm "Lưu nháp" để chứng minh server giữ đúng cặp RIR/RPE).
- e2e lọc theo tag (ghi đủ `@web and not @manual and (…)`), không theo đường dẫn feature như F04 và không dùng `--name`.

#### Câu chữ tự viết — cần PO duyệt

Thêm buổi (Task 8):
- Câu dưới lưới ngày: "Ngày này đã có {buổi}. Thêm buổi sẽ đưa {buổi} về mục chưa xếp ngày." · "Chưa chọn ngày. Buổi mới sẽ nằm ở mục chưa xếp ngày." ("Ngày đang nghỉ, có thể thêm buổi." là của prototype.)
- Lịch tuần sau khi thêm: tên tạm "Buổi mới" khi chưa nhập tên (nhãn "Buổi mới"/"Thay {buổi}" là của prototype).
- Hộp tác động: "{phase} sẽ có {n} buổi đã xếp ngày mỗi tuần (số buổi mỗi tuần đang đặt: {k}). Học viên chỉ thấy thay đổi sau khi phát hành."
- Thành công khi chưa xếp ngày: "Đã thêm buổi {tên}, chưa xếp ngày." (câu có thứ là của tech-design/prototype; thứ viết "thứ Hai"…"thứ Bảy", "Chủ nhật").
- Lỗi: "Nhập tên buổi." · "Không lấy được bài tập. Vui lòng thử lại." · "Không thêm được buổi. Vui lòng thử lại." · "Không tải được phase. Vui lòng tải lại trang."
- Ô chọn bài: `aria-label` "Bài tập từ thư viện", option rỗng "Chọn bài tập" (của prototype `AdSoanGiaoAn`), nút "Thêm vào buổi", nút bỏ bài `aria-label` "Bỏ {tên bài}".
- Xác nhận rời trang: "Buổi mới chưa được thêm vào lịch. Rời trang và bỏ những gì đã nhập?"
- Tiêu đề tab trình duyệt: "Thêm buổi — Khu vực coach".
