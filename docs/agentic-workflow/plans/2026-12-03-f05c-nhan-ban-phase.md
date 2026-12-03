---
doc-id: 2026-12-03-f05c-nhan-ban-phase
status: ready
---

# F05c — Nhân bản phase: Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). User mark Ready sau khi review. PO đã chốt OQ-01…OQ-10 ngày 2026-12-03 (spec §6) — tất cả theo đề xuất; OQ-10 chọn (a): quy tắc 004 cũ gộp vào `NFR-f05c-nhan-ban-phase-003`, phủ bằng integration test phân quyền.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Coach tìm được phase cũ của bất kỳ học viên nào của mình theo tên phase / tên học viên (không phân biệt hoa thường và dấu) và nhân bản nó thành một phase Nháp mới cho một học viên đích, chỉ nhập ngày bắt đầu; bản nhân bản chép trọn nội dung đã lưu (thông tin, buổi → bài, thực đơn, thực đơn gốc + đánh dấu khác gốc, thực phẩm bổ sung, chỉ tiêu, chỉ số check-in) đúng bản chụp, độc lập hai chiều với phase nguồn; thư viện không xoá được bài/thực phẩm còn trong bản nhân bản (BR-f05c-nhan-ban-phase-001→030, trừ 004).

**Architecture:** Method nghiệp vụ `Phase.CloneTo(programId, coachId, studentId, startDate)` trên aggregate nguồn dựng phase mới qua `CreateDraft` + `UpdateInfo` rồi chép từng dòng con bằng factory `internal static CopyOf(...)` (Id mới, giữ bản chụp/liều/lượng/thứ tự); thực đơn gốc chép trước để remap lineage `OriginalMealId`/`OriginalItemId`. `POST /api/admin/students/{studentId}/phases/clone` (`ClonePhaseHandler`, cùng thứ tự kiểm của `CreatePhaseHandler`, đọc nguồn "đã lưu gần nhất" bằng so `Version`, một `SaveChanges`) và `GET /api/admin/phases?q=` (`SearchPhasesHandler`, 2 truy vấn chỉ-đọc + lọc `SearchText` trong bộ nhớ). Không có changeset Liquibase. Web admin thêm panel `phase-clone` trên màn Giáo án của học viên đích (phần *suy ra*, OQ-09).

**Tech Stack:** .NET 10, EF Core 10, Reqnroll.xUnit, Testcontainers.MsSql · Angular 22 (zoneless), Vitest · @cucumber/cucumber + Playwright.

## Global Constraints

- Làm trên nhánh `main`, không worktree (quyết định của user). Không push.
- Dependency rule: `Api → Application → Domain`; `Infrastructure → Application, Domain`; Domain không tham chiếu EF/ASP.NET.
- Không gọi `DateTime.Now`/`DateTime.UtcNow` trong Domain/Application; ngày nghiệp vụ `DateOnly`.
- KHÔNG có changeset Liquibase (không có `database/changelog/v0.9.0`, `ADR-f05c-nhan-ban-phase-008`); KHÔNG dùng `dotnet ef migrations`. Không thêm package mới.
- Tìm phase nguồn: phase của mọi học viên thuộc coach, mọi trạng thái phase (kể cả Nháp, đã kết thúc) và mọi trạng thái coaching của học viên (đang coaching, tạm dừng, đã kết thúc); khớp khi tên phase HOẶC tên học viên chứa từ khoá, không phân biệt hoa/thường và dấu tiếng Việt ("đ" = "d" qua `SearchText.Normalize`); không khớp email, tên buổi; từ khoá trống = mọi phase của coach (OQ-03). Kết quả phẳng sắp theo ngày bắt đầu giảm dần, rồi tên học viên, tên phase, `PhaseId`; không phân trang (ADR-005).
- Nhân bản: học viên đích phải là học viên của coach (khác coach = không tồn tại, 404) và đang coaching hoặc tạm dừng (đã kết thúc → 409); mỗi lần nhân bản tạo đúng một phase cho đúng một học viên đích; học viên đích được là chính chủ phase nguồn; bản nhân bản là phase Nháp mới trong chương trình của học viên đích (tạo ngầm nếu chưa có), bất kể trạng thái phase nguồn.
- Ngày bắt đầu: bắt buộc, coach nhập khi nhân bản, được là ngày quá khứ (OQ-04); không lấy ngày của phase nguồn. Coach CHỈ nhập ngày bắt đầu; tên/số tuần/mọi thứ khác sửa sau trên phase nháp (OQ-02). Tên ban đầu = tên phase nguồn, cho phép trùng tên (OQ-01).
- Chồng ngày: khoảng ngày bản nhân bản (ngày mới + số tuần nguồn) không chồng phase Đã lên lịch / Đang chạy của chương trình đích (409 `phase.overlaps`); được chồng phase Nháp; dùng đúng `PhaseOverlap` hiện có — Tạm dừng chốt ở F06 (OQ-05).
- Nội dung chép: số tuần, số buổi mỗi tuần, mục tiêu (kể cả null), ghi chú lịch tuần; mọi buổi theo thứ tự với tên, kiểu, nhóm cơ chính, thời lượng, ghi chú, thứ trong lịch tuần mẫu (chưa xếp vẫn chưa xếp); mọi bài theo thứ tự (kể cả bài lặp) với Sets, Reps, RIR/RPE, nghỉ, ghi chú và **bản chụp** bài (tên, nhóm cơ, dụng cụ, link video); thực đơn: bữa theo thứ tự (tên, giờ ăn), món theo thứ tự (lượng, **bản chụp** thực phẩm: tên, nhóm macro chính, đơn vị, kcal/Carb/Fat/Protein hoặc không tính macro); thực đơn gốc y hệt (hoặc không có); đánh dấu khác gốc đúng các món/bữa như nguồn (OQ-07 — lineage remap); thực phẩm bổ sung theo thứ tự (tên, liều, nhóm, thời điểm); chỉ tiêu hoạt động; tập chỉ số check-in (kể cả rỗng — không nhận mặc định). Bài/thực phẩm đang ẩn hoặc đã sửa trong thư viện vẫn giữ bản chụp cũ, KHÔNG lấy lại từ thư viện (OQ-06).
- Nguồn lấy nội dung đã lưu gần nhất tại thời điểm nhân bản; thay đổi chưa lưu ở nơi khác không được chép (OQ-08, so `Version` — ADR-006). Nhân bản trọn vẹn: một `SaveChanges`, lỗi thì không còn dòng `Phases`/`Programs` mới (NFR-004).
- Độc lập hai chiều: sửa bản nhân bản không đổi nguồn hay bản nhân bản khác; sửa/xoá nguồn không đổi bản nhân bản. Không lưu nguồn gốc bản nhân bản, không audit log cho nhân bản (spec §5).
- Đang dùng: bài/thực phẩm có trong bản nhân bản (thực đơn hoặc thực đơn gốc, kể cả Nháp) không xoá được khỏi thư viện (409 `exercise.in_use` / `food.in_use` — mã sẵn có của F05a/F05b), chỉ ẩn được; KHÔNG đổi `PhaseExerciseUsage`/`PhaseFoodUsage` (ADR-007).
- Mã lỗi và câu chữ theo bảng "Lỗi của `POST …/phases/clone`" của tech-design §3, nguyên văn; F05c KHÔNG thêm mã lỗi mới.
- `NFR-f05c-nhan-ban-phase-001`: nhân bản phase cỡ tối đa F05a+F05b (52 tuần, 7 buổi × 12 bài, 8 bữa × 15 món, gốc cùng cỡ, 20 thực phẩm bổ sung) p95 < 500 ms (kiểm tay Task 6). `NFR-f05c-nhan-ban-phase-002`: tìm trên 200 học viên × 10 phase p95 < 500 ms (kiểm tay Task 6). `NFR-f05c-nhan-ban-phase-003`: AdminOnly cho 2 endpoint (học viên 403); phase nguồn / học viên đích của coach khác = không tồn tại (404 `phase.not_found` / `student.not_found`, không tạo phase); tìm không trả phase của coach khác — integration test với coach thứ hai (OQ-10). `NFR-f05c-nhan-ban-phase-004`: trọn vẹn hoặc không tạo gì.
- FE: prototype `docs/duobexiuuu-coaching-design.html` KHÔNG có màn nhân bản; panel là *suy ra* theo tech-design §3 UI (OQ-09), dựng từ token/pattern của `phase-list.component.ts` (card "Phase mới"). Câu chữ UI nguyên văn tech-design. Breakpoint 880px; không hard-code màu; kiểm ở 390px và 1280px.
- Living doc `features/giao-an/soan/nhan-ban-phase.feature` đã chốt — KHÔNG sửa. `@api` chạy Reqnroll, `@web` chạy CucumberJS; 5 `@manual` không bind bắt buộc.
- `reqnroll.json` `missingOrPendingStepsOutcome: Error`: scenario của task sau fail missing step cho tới khi được bind; mọi lỗi khác phải sửa. DB acceptance KHÔNG reset giữa scenario (chỉ `[BeforeTestRun]`) và DB compose của e2e giữ dữ liệu giữa các lần chạy → kiểm kết quả tìm theo Id phase tạo trong scenario, không theo "đúng N dòng".
- Annotation truy vết: `// @` + id BR/ADR đầy đủ của F05c (vd. `// @BR-f05c-nhan-ban-phase-014`, `// @ADR-f05c-nhan-ban-phase-002`) tại code thực thi và trên test (TS `// @…`). Không dùng dạng rút gọn hay để trống số — hook check-code-tracing báo orphan.
- Lệnh verify tổng: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"` và `cd frontend && npm run test:ci && npx ng build admin`; e2e `npm run e2e` trên compose (Task 6). Máy ít RAM: dừng docker compose trước khi chạy suite backend.
- Commit message kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
  ```

## File Structure

```
backend/src/Coaching.Domain/Plans/
  Phase.cs                                                 M  Task 1 (CloneTo: thông tin), 2 (buổi + bài), 3 (thực đơn, gốc, bổ sung, chỉ tiêu, check-in)
  PhaseSession.cs, SessionExercise.cs                      M  Task 2 (CopyOf)
  Meal.cs, MealItem.cs, OriginalMeal.cs, OriginalMealItem.cs, PhaseSupplement.cs   M  Task 3 (CopyOf)
  IPhaseRepository.cs                                      M  Task 4 (GetVersionAsync), Task 5 (ListByCoachAsync)
backend/src/Coaching.Application/
  Plans/Commands/ClonePhase.cs                             C  Task 1 (Task 4 thêm kiểm Version + PhaseWriteErrors)
  Plans/PhaseWriteErrors.cs                                C  Task 4
  Plans/Commands/SavePhase.cs                              M  Task 4 (chỉ đổi chỗ map FK 547 → PhaseWriteErrors, không đổi hành vi)
  Plans/Queries/SearchPhases.cs                            C  Task 5
  Plans/PhaseDtos.cs                                       M  Task 5 (PhaseSearchItemDto)
  DependencyInjection.cs                                   M  Task 1 (ClonePhaseHandler), Task 5 (SearchPhasesHandler)
backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs   M  Task 4, Task 5
backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs                   M  Task 1 (POST …/phases/clone), Task 5 (GET ~/api/admin/phases)
backend/tests/
  Coaching.Domain.Tests/Plans/PhaseCloneTests.cs           C  Task 1 (Task 2, 3 mở rộng)
  Coaching.Application.Tests/Plans/PlanFakes.cs            C  Task 4 (Task 5 mở rộng)
  Coaching.Application.Tests/Plans/ClonePhaseHandlerTests.cs     C  Task 4
  Coaching.Application.Tests/Plans/SearchPhasesHandlerTests.cs  C  Task 5
  Coaching.Api.IntegrationTests/Plans/PhaseCloneRequests.cs      C  Task 1 (Task 5 thêm SearchAsync)
  Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs      C  Task 1 (Task 2, 3, 4 mở rộng)
  Coaching.Api.IntegrationTests/Plans/PhaseSearchApiTests.cs     C  Task 5
  Coaching.Acceptance/Support/PhaseCloneApi.cs             C  Task 1 (Task 2, 3, 5 mở rộng)
  Coaching.Acceptance/Steps/PhaseCloneSteps.cs             C  Task 1
  Coaching.Acceptance/Steps/PhaseCloneSessionSteps.cs      C  Task 2
  Coaching.Acceptance/Steps/PhaseCloneMenuSteps.cs         C  Task 3
  Coaching.Acceptance/Steps/PhaseSearchSteps.cs            C  Task 5
frontend/projects/admin/src/app/plans/
  plan.models.ts, plans.api.ts, plans.api.spec.ts          M  Task 6 (PhaseSearchItem, ClonePhaseBody, searchPhases, clonePhase)
  phase-clone.component.ts, phase-clone.component.spec.ts  C  Task 6
  phase-list.component.ts, phase-list.component.spec.ts    M  Task 6
frontend/e2e/steps/phase-clone.steps.ts                    C  Task 6
frontend/e2e/support/world.ts                              M  Task 6 (cloneStudents, clonePhases)
database/changelog/                                        —  không đổi (ADR-008)
CLAUDE.md                                                  —  không đổi route (panel nằm trên `/hoc-vien/:id/giao-an`)
```

---

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Nhân bản cơ bản: `Phase.CloneTo` (thông tin phase) + `POST …/phases/clone` + học viên đích, ngày bắt đầu, chồng ngày | BR-005–015; ADR-001, 003, 008 |
| 2 | Chép buổi + bài (bản chụp bài), độc lập khi sửa bản nhân bản, bài đang dùng | BR-016–019, 027, 029; ADR-007 |
| 3 | Chép thực đơn, thực đơn gốc + remap lineage, thực phẩm bổ sung, chỉ tiêu, check-in; độc lập khi sửa/xoá nguồn; thực phẩm đang dùng | BR-020–025, 028, 030; ADR-002 |
| 4 | Đọc nguồn đã lưu gần nhất (Version), ghi trọn vẹn, map FK dùng chung, phân quyền nhân bản | BR-026; ADR-006 |
| 5 | Tìm phase nguồn: `GET /api/admin/phases?q=` | BR-001–003; ADR-004, 005 |
| 6 | [UI] Panel "Nhân bản phase cũ" trên màn Giáo án + e2e @web + kiểm tay (390/1280, p95) | ADR-009 |

Số scenario `@api` còn thiếu step (42 pickle chạy trong Reqnroll): trước Task 1 = 42 → sau Task 1 = 28 → Task 2 = 18 (+ 1 scenario BR-030 fail assert tạm thời, xem Task 2 Step 9) → Task 3 = 5 → Task 4 = 5 → Task 5 = 0 → Task 6 = 0 (+ 2 @web xanh trong CucumberJS).

## Ghép plan (đọc trước khi chạy)

Plan do 3 writer viết song song (Task 1–2, 3–4, 5–6) rồi ghép; reviewer đã đối chiếu các điểm nối với code thật trên `main` và sửa ngay trong plan. Implementer cần biết:

1. **Thứ tự bắt buộc 1 → 2 → 3 → 4 → 5 → 6.** Task 4 sửa `ClonePhase.cs` của Task 1; Task 5 mở rộng `PlanFakes` (Task 4), `IPhaseRepository`/`PhaseRepository` (sau `GetVersionAsync` + `Forget` của Task 4), `PhasesController`/`DependencyInjection` (sau `Clone` của Task 1); Task 6 cần cả hai endpoint.
2. **`ClonePhaseHandler`**: Task 1 viết bản đầy đủ thứ tự kiểm (coach → học viên đích → nguồn → học viên đã kết thúc → chương trình → `CloneTo` → chồng ngày → `Add` → `SaveChanges`). Task 4 Step 6 **thay trọn thân `HandleAsync`** bằng bản có `LatestSavedAsync` + `try/catch (ReferenceConstraintException)` → `PhaseWriteErrors.FromReferenceConstraint`, và thêm private `LatestSavedAsync` — không phải vá từng dòng. `ReferenceConstraintException` nằm ở `Coaching.Application.Common` (Task 1 đã `using`).
3. **`Phase.CloneTo` lớn dần, chữ ký không đổi** `(Guid programId, Guid coachId, Guid studentId, DateOnly? startDate)`: Task 2 thay khối `var clone = CreateDraft(…); return clone;` của Task 1 (thêm dòng `clone._sessions.AddRange(_sessions.OrderBy(s => s.Position).Select(PhaseSession.CopyOf));`); Task 3 chèn ngay SAU đúng dòng đó (anchor đã sửa cho khớp Task 2) và trước `return clone;`. `CopyOf` đều `internal static`, Id mới: `PhaseSession.CopyOf(PhaseSession)`, `SessionExercise.CopyOf(SessionExercise)` (T2); overload mới `OriginalMeal.CopyOf(OriginalMeal, IDictionary<Guid, Guid>)`, `OriginalMealItem.CopyOf(OriginalMealItem)` bên cạnh overload F05b `CopyOf(Meal)`/`CopyOf(MealItem)` (giữ nguyên), `Meal.CopyOf(Meal, Func<Guid, Guid?>)`, `MealItem.CopyOf(MealItem, Func<Guid, Guid?>)`, `PhaseSupplement.CopyOf(PhaseSupplement)` (T3).
4. **`PlanFakes` (Task 4, tên thật)**: `FakePhaseRepository` có `Phases` (lần nạp thứ k của `GetAsync` trả `Phases[k-1]`), `Added` (`Add(Phase)` ghi vào đây), `Versions` (queue cho `GetVersionAsync`), `Published`, `GetCalls`; `FakeStudentRepository` có `Students` + `Summaries`; `FakeCoachRepository(params Coach[])`, `FakeCurrentUser(Guid?)`, `FakeUnitOfWork` (`SaveCount`, `Throw`). Task 5 đã được sửa để dùng `Added` (không phải `Stored`) cho `ListByCoachAsync` và chỉ thay thân `ListAsync` — KHÔNG khai báo lại `Summaries`.
5. **Acceptance `PhaseCloneApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases)`** — Task 1: `DefaultStart`, `Clones`, `CountsBefore`, `Yesterday`, `SourceIdAsync`, `ThatSourceAsync`, `TryCloneAsync`, `CloneOkAsync`, `CloneOfAsync`, `TrySaveCloneAsync`; Task 2: `CloneSessionAsync`, `DeleteSourceAsync`, `DeleteClonesAsync`; Task 3: `CloneMealAsync`; Task 5: `LastSearch`, `SearchAsync`. Nguồn tra bằng `SourceIdAsync(tên)` (`PhaseApi.Ids` trước, không có thì tìm theo tên trong phase của các học viên scenario — vì nguồn dựng bằng `PhaseSessionApi`/`PlanExerciseApi`/`MenuApi` không ghi `PhaseApi.Ids`); "phase đó" = `ThatSourceAsync()`. Bản nhân bản chỉ ở `Clones[học viên đích]`, KHÔNG ghi vào `PhaseApi.Ids`, không đổi `PhaseApi.CurrentPhase`; `DeleteSourceAsync` không xoá tên khỏi `PhaseApi.Ids`.
6. **Integration**: `PhaseCloneRequests` là `internal static` (`CloneStart`, `CloneUrl`, `CloneAsync(client, studentId, Guid?, DateOnly?)`, `CloneOkAsync`; Task 5 thêm `SearchAsync`); `PhaseCloneApiTests(ApiFactory factory)` có helper private `SourceAsync(admin)`, `PhasesOfAsync`, `ProgramsOfAsync` — Task 2/3/4 thêm member với tiền tố riêng (`Menu…`, `Atomic…`/`NFR…`/`ADR006_…`). `POST …/phases/clone` trả 201 + body `PhaseDetailDto` (có `id`) + Location như `Create`; lỗi là ProblemDetails `title` = câu chữ, `type` = mã (Task 6 dùng `problemTitle`).
7. **Step binding (Reqnroll)** — chủ sở hữu bước dùng chung: Task 1 `PhaseCloneSteps` bind Given `coach đã nhân bản phase đó cho học viên "…"`; Task 2 `PhaseCloneSessionSteps` bind `… cho học viên "…", rồi nhân bản lần nữa cho học viên "…"` và `… cho học viên "…", rồi xoá phase "…" của học viên "…"` (BR-029 và BR-030 dùng chung); Task 3 `PhaseCloneMenuSteps` bind When `coach xoá phase "…" của học viên "…"`. Reviewer đã chạy script node so mọi step của `nhan-ban-phase.feature` với mọi binding (repo + plan, theo đúng từ khoá Given/When/Then): 0 step khớp ≥ 2 binding, không nhóm bắt tuỳ chọn nào rỗng (không có "Parameter count mismatch"), số nhóm bắt = số tham số của mọi method mới, và binding mới không gây step trùng (ambiguous) ở bất kỳ `.feature` nào khác.
8. **Số scenario thiếu step** (đếm bằng script trên): 42 → 28 → **18** → 5 → 5 → 0 → 0. Sau Task 2, scenario BR-030 "Thực phẩm còn trong thực đơn bản nhân bản không xoá được" đã đủ binding nhưng FAIL assert (chưa chép thực đơn → xoá thực phẩm trả 204) — chấp nhận tạm thời, Task 3 làm xanh; mọi lỗi khác phải sửa.
9. **`PhaseRepository.GetAsync` + `Forget(id)` (Task 4)**: chỉ có tác dụng khi cùng `DbContext` nạp lại cùng phase (nạp lại nguồn trong `LatestSavedAsync`). Caller hiện có — `DeletePhaseHandler`, `GetPhaseHandler`, `SavePhaseHandler` (qua `GetForUpdateAsync` → `GetAsync`) — mỗi request nạp đúng một lần → no-op, không đổi hành vi F05a/F05b.

---


### Task 1: Nhân bản cơ bản — `Phase.CloneTo` (thông tin phase) + `POST …/phases/clone`

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (+ `CloneTo`, chỉ phần thông tin ở task này).
- Create: `backend/src/Coaching.Application/Plans/Commands/ClonePhase.cs`.
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs` (`services.AddScoped<ClonePhaseHandler>();` cạnh `CreatePhaseHandler`), `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` (action `Clone`).
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PhaseCloneTests.cs`; `backend/tests/Coaching.Api.IntegrationTests/Plans/{PhaseCloneRequests,PhaseCloneApiTests}.cs`; `backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs`; `backend/tests/Coaching.Acceptance/Steps/PhaseCloneSteps.cs`.
- Verify-only: `database/changelog/` không đổi (ADR-008) — bước verify ghi `git status database/` sạch.

**Interfaces:**
- Consumes: F05a `Phase.CreateDraft`, `Phase.UpdateInfo`, `PhaseInfo`, `Program.Create`, `IProgramRepository.FindByStudentAsync`, `IStudentRepository.GetAsync`, `CurrentCoach`, `PhaseOverlap.FindAsync`, `PhaseErrors.NotFound/StudentEnded`, `StudentErrors.NotFound/CoachNotFound`, `PhaseDetailDto.From`, `IUnitOfWork`; acceptance `PhaseApi`, `StudentApi.EnsureAsync`, `StepText.ParseDate/VietnamDate`; integration `PhaseRequests`, `ExerciseRequests.NewCoachAsync/StudentClientAsync`.
- Produces:
  ```csharp
  // Domain/Plans/Phase.cs — @ADR-f05c-nhan-ban-phase-001
  public Phase CloneTo(Guid programId, Guid coachId, Guid studentId, DateOnly? startDate);
  // Task 1: CreateDraft(programId, coachId, studentId, new PhaseInfo(Name, startDate, Weeks, SessionsPerWeek, Goal, ScheduleNote))
  //         (null startDate → DomainException "phase.start_required" "Chọn ngày bắt đầu phase." từ CreateDraft). Status = Draft, Version rỗng.
  //         Task 2 thêm chép buổi, Task 3 thêm thực đơn/gốc/bổ sung/chỉ tiêu/check-in — thân method mở rộng, chữ ký KHÔNG đổi.

  // Application/Plans/Commands/ClonePhase.cs — @ADR-f05c-nhan-ban-phase-003
  public sealed record ClonePhaseCommand(Guid? SourcePhaseId, DateOnly? StartDate);
  public sealed class ClonePhaseHandler(CurrentCoach currentCoach, IStudentRepository students, IProgramRepository programs,
      IPhaseRepository phases, IUnitOfWork unitOfWork)
  {
      public Task<Result<PhaseDetailDto>> HandleAsync(Guid studentId, ClonePhaseCommand command, CancellationToken ct = default);
  }
  // Thứ tự kiểm (Task 1): coach (StudentErrors.CoachNotFound) → students.GetAsync(studentId, coach.Id) null → 404 student.not_found
  //   → SourcePhaseId null hoặc phases.GetAsync(id, coach.Id) null → 404 phase.not_found → student Ended → 409 phase.student_ended
  //   → programs.FindByStudentAsync ?? Program.Create + programs.Add → source.CloneTo(program.Id, coach.Id, student.Id, StartDate)
  //   → PhaseOverlap.FindAsync → 409 phase.overlaps → phases.Add(clone) → unitOfWork.SaveChangesAsync → PhaseDetailDto.From(clone).
  //   Task 4 chèn kiểm Version ngay sau khi nạp nguồn và bọc SaveChanges bằng PhaseWriteErrors (không đổi chữ ký).

  // Api/Controllers/Admin/PhasesController.cs
  [HttpPost("~/api/admin/students/{studentId:guid}/phases/clone")]
  public Task<IActionResult> Clone(Guid studentId, [FromBody] ClonePhaseCommand command, [FromServices] ClonePhaseHandler handler,
      CancellationToken cancellationToken);   // 201 PhaseDetailDto, Location = /api/admin/phases/{id} — giống action Create
  ```
  Error codes (đều sẵn có, câu chữ nguyên văn): 404 `student.not_found`, 404 `phase.not_found`, 409 `phase.student_ended`, 400 `phase.start_required`, 409 `phase.overlaps`.

  Test helpers:
  ```csharp
  // IntegrationTests/Plans/PhaseCloneRequests.cs
  public static class PhaseCloneRequests
  {
      public static string CloneUrl(Guid studentId);   // $"/api/admin/students/{studentId}/phases/clone"
      public static Task<HttpResponseMessage> CloneAsync(HttpClient client, Guid studentId, Guid? sourcePhaseId, DateOnly? startDate);
      public static Task<PhaseDetailDto> CloneOkAsync(HttpClient client, Guid studentId, Guid sourcePhaseId, DateOnly startDate); // Assert 201
  }
  // Acceptance/Support/PhaseCloneApi.cs (DI theo scenario như PhaseApi)
  public sealed class PhaseCloneApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases)
  {
      public static readonly DateOnly DefaultStart;     // = new(2026, 12, 8) — cho Given "coach đã nhân bản phase đó cho học viên …"
      public Dictionary<string, Guid> Clones { get; }    // học viên đích → Id bản nhân bản gần nhất (KHÔNG ghi vào PhaseApi.Ids: nguồn và bản có thể trùng tên)
      public Dictionary<string, int> CountsBefore { get; } // học viên đích → số phase ngay trước lần nhân bản gần nhất
      public DateOnly Yesterday { get; }                 // = StepText.VietnamDate(ctx.Clock.GetUtcNow()).AddDays(-1), như PhaseSteps
      public Task<HttpResponseMessage> TryCloneAsync(string sourcePhase, string targetStudent, DateOnly? startDate);
      //   EnsureAsync(target), ghi CountsBefore[target], POST với phases.IdOf(sourcePhase); ghi ctx.LastResponse; 201 → Clones[target]
      public Task<PhaseDetailDto> CloneOkAsync(string sourcePhase, string targetStudent, DateOnly? startDate = null); // Assert 201, trả GET bản nhân bản
      public Task<PhaseDetailDto> CloneOfAsync(string targetStudent);      // GET /api/admin/phases/{Clones[target]}
      public Task<HttpResponseMessage> TrySaveCloneAsync(string targetStudent, Func<SavePhaseCommand, SavePhaseCommand> change);
      //   PUT bản nhân bản từ PhaseApi.ToCommand(GET mới nhất); Task 2/3 dùng
  }
  ```

**Owns:** `@BR-f05c-nhan-ban-phase-005`, `@BR-f05c-nhan-ban-phase-006`, `@BR-f05c-nhan-ban-phase-007`, `@BR-f05c-nhan-ban-phase-008`, `@BR-f05c-nhan-ban-phase-009`, `@BR-f05c-nhan-ban-phase-010`, `@BR-f05c-nhan-ban-phase-011`, `@BR-f05c-nhan-ban-phase-012`, `@BR-f05c-nhan-ban-phase-013`, `@BR-f05c-nhan-ban-phase-014`, `@BR-f05c-nhan-ban-phase-015` | `@ADR-f05c-nhan-ban-phase-001`, `@ADR-f05c-nhan-ban-phase-003`, `@ADR-f05c-nhan-ban-phase-008`
Covers NFR: `NFR-f05c-nhan-ban-phase-003` (phần cơ bản: học viên đích của coach khác → 404 `student.not_found`; client học viên gọi POST clone → 403) — Task 4 hoàn tất phần phase nguồn của coach khác.

**Lệch / Giả định (ghi rõ cho reviewer):**
- Domain không có lối đặt `Status` khác Nháp (F05 chỉ tạo Nháp — `ADR-f05a-phase-buoi-tap-007`), nên test "nguồn không phải Nháp → bản vẫn Nháp" nằm ở integration (`PhaseRequests.SetStatusAsync`), không ở `PhaseCloneTests`.
- `PhaseCloneApi.TryCloneAsync` tra Id nguồn bằng `PhaseApi.Ids` trước; phase nguồn dựng bằng step F05a/F05b dùng `PhaseSessionApi`/`PlanExerciseApi` (vd. `… với bài "X" trong buổi "Y"`) KHÔNG ghi vào `PhaseApi.Ids`, nên khi không có tên trong `PhaseApi.Ids` thì tìm trong mọi phase của các học viên scenario (`StudentApi.Ids`) theo tên, trừ các bản nhân bản (`Clones`) — đúng một phase (`SourceIdAsync`). "phase đó" = `PhaseApi.CurrentPhase`, không có thì là phase duy nhất không phải bản nhân bản của scenario (`ThatSourceAsync`).
- `PhaseCloneApi.TryCloneAsync` gọi POST sau cùng (sau `EnsureAsync` và đếm `CountsBefore` — đọc bằng request riêng, không ghi `ctx.LastResponse`) để `ctx.LastResponse` là kết quả nhân bản: các Then dùng lại của F05a (`học viên "X" có phase nháp "Y"`, `học viên "X" có hai phase nháp`) kiểm `ctx.LastResponse` 201.
- Học viên có sẵn 1 phase (BR-007): tạo phase "Phase sẵn có" (16/11/2026, 4 tuần — Nháp nên chồng ngày bản nhân bản vẫn được, BR-013) qua `PhaseApi.TryCreateAsync`, rồi trả lại `PhaseApi.CurrentStudent/CurrentPhase` như trước để "phase đó" của scenario không đổi.

Ghi chú bind step (regex neo `^…$`, `Q = @"""([^""]*)"""`; đã kiểm `PhaseSteps`, `PhaseDraftSteps` — các câu mới đều có đuôi khác sau dấu nháy nên không trùng):

| Step trong living doc (Rule) | Binding |
|---|---|
| `học viên "…" có phase nháp "…"` (006, 007, 009, 010, 013, 014) | F05a `PhaseSteps.HasDraft` |
| `học viên "…" đang coaching` / `đang tạm dừng coaching` / `đã kết thúc coaching` (006) | F05a `PhaseSteps.IsCoaching/IsPaused/HasEnded` |
| `học viên "…" có phase nháp "…" bắt đầu dd/MM/yyyy` (011, 013 — Given) | F05a `PhaseDraftSteps.HasDraftFrom` |
| `học viên "…" có phase nháp "…"` (006 — Then) | F05a `PhaseSteps.HasPhase` |
| `học viên "…" có hai phase nháp` (013) | F05a `PhaseSteps.HasTwoDrafts` |
| `coach nhân bản phase "…" của học viên "…" cho học viên "…", bắt đầu dd/MM/yyyy` / `… bắt đầu từ hôm qua` / `… mà không có ngày bắt đầu` / `… cho chính học viên đó, bắt đầu dd/MM/yyyy` | **mới** `PhaseCloneSteps.CloneOn` / `CloneYesterday` / `CloneWithoutStart` / `CloneToSelf` |
| `coach đã nhân bản phase đó cho học viên "…"` (007; Task 2/3 dùng lại) | **mới** `ClonedThat` |
| `học viên "…" đang coaching với N phase` / `… đang coaching và chưa có phase nào` (007, 009) | **mới** `CoachingWithPhases` / `CoachingWithoutPhases` |
| `học viên "…" có phase nháp "…" dài N tuần, N buổi mỗi tuần, mục tiêu "…" và ghi chú lịch tuần "…"` / `… không có mục tiêu` (015) | **mới** `DraftWithInfo` / `DraftWithoutGoal` |
| `học viên "…" có phase nháp "…" bắt đầu dd/MM/yyyy` (005 @web, 012 @manual — Then) / `… bắt đầu từ hôm qua` (010) | **mới** `HasCloneStartingOn` / `HasCloneStartingYesterday` |
| `phase nháp "…" của học viên "…" bắt đầu dd/MM/yyyy` (011) | **mới** `CloneStartsOn` |
| `học viên "…" có N phase` / `… vẫn chỉ có phase "…"` / `học viên "…" và học viên "…" mỗi người có đúng một phase nháp "…"` (007) | **mới** `HasCount` / `StillOnly` / `EachHasOne` |
| `học viên "…" có thêm một phase nháp bắt đầu dd/MM/yyyy` / `phase "…" vẫn còn trong chương trình của học viên đó` (008) | **mới** `HasOneMoreDraft` / `SourceStillInProgram` |
| `chương trình của học viên "…" có đúng 1 phase, ở trạng thái Nháp` (009) | **mới** `ProgramHasOneDraft` |
| `phase không được nhân bản vì (học viên đã kết thúc coaching\|thiếu ngày bắt đầu\|trùng ngày với phase đã lên lịch)` (006, 010, 012 @manual) | **mới** `NotCloned` |
| `học viên "…" không có thêm phase nào` (006, 010, 012 @manual) | **mới** `NoNewPhase` |
| `phase mới của học viên "…" có tên "…"` / `học viên "…" có hai phase cùng tên "…"` (014) | **mới** `CloneNamed` / `TwoWithSameName` |
| `phase nháp "…" của học viên "…" dài N tuần, N buổi mỗi tuần, mục tiêu "…" và ghi chú lịch tuần "…"` / `… không có mục tiêu` (015) | **mới** `CloneHasInfo` / `CloneHasNoGoal` |
| `học viên "…" có phase "…" ở trạng thái Nháp` (009 @manual, bind tuỳ chọn) | **mới** `HasPhaseInDraft` |

- [ ] **Step 1: Viết Domain test cho `Phase.CloneTo` (thông tin phase)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseCloneTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseCloneTests
{
    /// <summary>Thứ Ba 03/11/2026 — ngày bắt đầu của phase nguồn.</summary>
    private static readonly DateOnly SourceStart = new(2026, 11, 3);

    /// <summary>Thứ Ba 08/12/2026 — ngày coach nhập khi nhân bản.</summary>
    private static readonly DateOnly CloneStart = new(2026, 12, 8);

    private static readonly Guid TargetProgram = Guid.NewGuid();
    private static readonly Guid TargetCoach = Guid.NewGuid();
    private static readonly Guid TargetStudent = Guid.NewGuid();

    private static Phase Source(string? goal = "Recomp · giảm mỡ, tăng cơ", string? note = "Nghỉ Thứ 4 và Chủ nhật.") =>
        Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("PPL + Upper", SourceStart, 4, 4, goal, note));

    private static Phase CloneOf(Phase source, DateOnly? start = null) =>
        source.CloneTo(TargetProgram, TargetCoach, TargetStudent, start ?? CloneStart);

    // @ADR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-009: bản nhân bản là phase mới (Id mới), Nháp, thuộc chương trình +
    // học viên đích (tham số), chưa có version
    [Fact]
    public void BR009_Clone_is_a_new_draft_owned_by_the_target()
    {
        var source = Source();

        var clone = CloneOf(source);

        Assert.NotEqual(source.Id, clone.Id);
        Assert.NotEqual(Guid.Empty, clone.Id);
        Assert.Equal((TargetProgram, TargetCoach, TargetStudent), (clone.ProgramId, clone.CoachId, clone.StudentId));
        Assert.Equal(PhaseStatus.Draft, clone.Status);
        Assert.Empty(clone.Version);
    }

    // @BR-f05c-nhan-ban-phase-010 @BR-f05c-nhan-ban-phase-011: ngày bắt đầu là ngày coach nhập, không phải ngày của nguồn;
    // ngày kết thúc tính lại theo số tuần chép từ nguồn
    [Fact]
    public void BR011_Clone_starts_on_the_entered_date_not_the_source_date()
    {
        var clone = CloneOf(Source());

        Assert.Equal(CloneStart, clone.StartDate);
        Assert.Equal(new DateOnly(2027, 1, 4), clone.EndDate);
    }

    // @BR-f05c-nhan-ban-phase-010: ngày quá khứ vẫn được
    [Fact]
    public void BR010_Clone_may_start_in_the_past()
    {
        var past = new DateOnly(2026, 10, 31);

        Assert.Equal(past, CloneOf(Source(), past).StartDate);
    }

    // @BR-f05c-nhan-ban-phase-010: thiếu ngày bắt đầu → phase.start_required, nguồn không đổi
    [Fact]
    public void BR010_Clone_without_start_date_is_rejected()
    {
        var source = Source();

        var error = Assert.Throws<DomainException>(() => source.CloneTo(TargetProgram, TargetCoach, TargetStudent, null));

        Assert.Equal("phase.start_required", error.Code);
        Assert.Equal("Chọn ngày bắt đầu phase.", error.Message);
        Assert.Equal(SourceStart, source.StartDate);
    }

    // @BR-f05c-nhan-ban-phase-014 @BR-f05c-nhan-ban-phase-015: tên, số tuần, số buổi mỗi tuần, mục tiêu, ghi chú lịch tuần bằng nguồn
    [Fact]
    public void BR015_Clone_keeps_name_weeks_sessions_goal_and_schedule_note()
    {
        var clone = CloneOf(Source());

        Assert.Equal(("PPL + Upper", 4, 4), (clone.Name, clone.Weeks, clone.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật."), (clone.Goal, clone.ScheduleNote));
    }

    // @BR-f05c-nhan-ban-phase-015: nguồn không có mục tiêu / ghi chú → bản cũng không có
    [Fact]
    public void BR015_Clone_of_source_without_goal_has_no_goal()
    {
        var clone = CloneOf(Source(goal: null, note: null));

        Assert.Null(clone.Goal);
        Assert.Null(clone.ScheduleNote);
    }

    // @BR-f05c-nhan-ban-phase-008 @ADR-f05c-nhan-ban-phase-001: nhân bản không đổi nguồn (kể cả khi đích là chính chủ nguồn)
    [Fact]
    public void BR008_Cloning_leaves_the_source_unchanged()
    {
        var source = Source();
        var before = (source.Id, source.ProgramId, source.StudentId, source.Name, source.StartDate, source.Weeks, source.Status);

        var clone = source.CloneTo(source.ProgramId, source.CoachId, source.StudentId, CloneStart);

        Assert.Equal(before, (source.Id, source.ProgramId, source.StudentId, source.Name, source.StartDate, source.Weeks, source.Status));
        Assert.Equal((source.ProgramId, source.StudentId, source.Name), (clone.ProgramId, clone.StudentId, clone.Name));
        Assert.NotEqual(source.Id, clone.Id);
    }

    // @BR-f05c-nhan-ban-phase-007: mỗi lần gọi là một phase mới, hai lần → hai Id khác nhau
    [Fact]
    public void BR007_Each_clone_is_a_separate_phase()
    {
        var source = Source();

        Assert.NotEqual(CloneOf(source).Id, CloneOf(source).Id);
    }
}
```

- [ ] **Step 2: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~PhaseCloneTests"`
Expected: FAIL — build error `CS1061: 'Phase' does not contain a definition for 'CloneTo'`.

- [ ] **Step 3: Viết `Phase.CloneTo` (thông tin phase)**

`backend/src/Coaching.Domain/Plans/Phase.cs` — thêm ngay sau `UpdateInfo` (trước khối comment `/// Thay buổi (Task 3) …`):
```csharp
    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-001: nhân bản phase này thành một phase Nháp MỚI thuộc chương trình/học viên đích. Phase này
    /// (nguồn) không đổi. Chỉ <paramref name="startDate"/> do coach nhập; mọi thứ khác chép từ nguồn đã lưu. Thứ tự trong thân:
    /// thông tin → buổi (+ bài) → thực đơn gốc + bảng ánh xạ → thực đơn → thực phẩm bổ sung → chỉ tiêu → chỉ số check-in.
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

        return clone;
    }
```

- [ ] **Step 4: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~PhaseCloneTests|FullyQualifiedName~PhaseTests"`
Expected: PASS — 8 test `PhaseCloneTests` Passed, `PhaseTests` vẫn Passed.

- [ ] **Step 5: Viết integration test `POST …/phases/clone` (cơ bản)**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneRequests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Nhân bản phase qua POST /api/admin/students/{studentId}/phases/clone (F05c).</summary>
internal static class PhaseCloneRequests
{
    /// <summary>Thứ Ba 08/12/2026.</summary>
    public static readonly DateOnly CloneStart = new(2026, 12, 8);

    public static string CloneUrl(Guid studentId) => $"/api/admin/students/{studentId}/phases/clone";

    public static Task<HttpResponseMessage> CloneAsync(HttpClient client, Guid studentId, Guid? sourcePhaseId, DateOnly? startDate) =>
        client.PostAsJsonAsync(CloneUrl(studentId), new ClonePhaseCommand(sourcePhaseId, startDate));

    public static async Task<PhaseDetailDto> CloneOkAsync(HttpClient client, Guid studentId, Guid sourcePhaseId, DateOnly startDate)
    {
        var response = await CloneAsync(client, studentId, sourcePhaseId, startDate);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseCloneApiTests(ApiFactory factory)
{
    private static readonly DateOnly Start = PhaseCloneRequests.CloneStart;

    /// <summary>Học viên nguồn + phase nháp "PPL + Upper" (03/11/2026, 4 tuần, 4 buổi, có mục tiêu + ghi chú).</summary>
    private static async Task<PhaseDetailDto> SourceAsync(HttpClient admin)
    {
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        return await PhaseRequests.CreateAsync(admin, owner.Id,
            new CreatePhaseCommand("PPL + Upper", new DateOnly(2026, 11, 3), 4, 4, "Recomp · giảm mỡ, tăng cơ",
                "Nghỉ Thứ 4 và Chủ nhật."));
    }

    private Task<int> PhasesOfAsync(Guid studentId) =>
        PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [Phases] WHERE [StudentId] = {studentId}");

    private Task<int> ProgramsOfAsync(Guid studentId) =>
        PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] = {studentId}");

    // @ADR-f05c-nhan-ban-phase-003 @ADR-f05c-nhan-ban-phase-008 @BR-f05c-nhan-ban-phase-009 @BR-f05c-nhan-ban-phase-011
    // @BR-f05c-nhan-ban-phase-014 @BR-f05c-nhan-ban-phase-015: (schema sẵn có đủ chỗ cho bản nhân bản) 201 + Location, body là phase Nháp mới của học viên đích, ngày coach nhập, thông tin như nguồn
    [Fact]
    public async Task ADR003_Clone_creates_a_draft_for_the_target_student()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var clone = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        Assert.Equal(PhaseRequests.PhaseUrl(clone.Id), response.Headers.Location!.AbsolutePath, ignoreCase: true);
        Assert.NotEqual(source.Id, clone.Id);
        Assert.Equal((target.Id, "PPL + Upper", "Draft"), (clone.StudentId, clone.Name, clone.Status));
        Assert.Equal((Start, new DateOnly(2027, 1, 4), 4, 4), (clone.StartDate, clone.EndDate, clone.Weeks, clone.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật."), (clone.Goal, clone.ScheduleNote));
        Assert.NotEmpty(clone.Version);
        Assert.Equivalent(clone, await PhaseRequests.GetAsync(admin, clone.Id), strict: true);
        Assert.Equivalent(source, await PhaseRequests.GetAsync(admin, source.Id), strict: true);
    }

    // @BR-f05c-nhan-ban-phase-009 @ADR-f05c-nhan-ban-phase-003: học viên đích chưa có chương trình → tạo ngầm đúng 1 chương trình
    [Fact]
    public async Task BR009_Target_without_program_gets_one_program_with_the_clone()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(1, await ProgramsOfAsync(target.Id));
        var only = Assert.Single(await PhaseRequests.ListAsync(admin, target.Id));
        Assert.Equal(("PPL + Upper", "Draft"), (only.Name, only.Status));
    }

    // @BR-f05c-nhan-ban-phase-007: học viên đích đã có chương trình → dùng lại chương trình đó, thêm đúng 1 phase; nguồn vẫn chỉ
    // có phase của mình
    [Fact]
    public async Task BR007_Clone_adds_exactly_one_phase_to_the_existing_program()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        await PhaseRequests.CreateAsync(admin, target.Id, PhaseRequests.Command("Phase sẵn có"));

        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(2, await PhasesOfAsync(target.Id));
        Assert.Equal(1, await ProgramsOfAsync(target.Id));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(DISTINCT [ProgramId]) AS [Value] FROM [Phases] WHERE [StudentId] = {target.Id}"));
        Assert.Equal(1, await PhasesOfAsync(source.StudentId));
    }

    // @BR-f05c-nhan-ban-phase-008 @BR-f05c-nhan-ban-phase-014: đích = chủ nguồn → hai phase cùng tên, nguồn còn nguyên
    [Fact]
    public async Task BR008_Clone_for_the_source_owner_gives_two_phases_with_the_same_name()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, source.StudentId, source.Id, new DateOnly(2027, 1, 5));

        var list = await PhaseRequests.ListAsync(admin, source.StudentId);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal(("PPL + Upper", "Draft"), (p.Name, p.Status)));
        Assert.Contains(list, p => p.Id == source.Id && p.StartDate == new DateOnly(2026, 11, 3));
        Assert.Contains(list, p => p.Id == clone.Id && p.StartDate == new DateOnly(2027, 1, 5));
        Assert.Equal(1, await ProgramsOfAsync(source.StudentId));
    }

    // @BR-f05c-nhan-ban-phase-009: nguồn ở trạng thái khác Nháp (Đã kết thúc — đặt thẳng trong DB) → bản vẫn là Nháp
    [Fact]
    public async Task BR009_Clone_of_an_ended_phase_is_a_draft()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        await PhaseRequests.SetStatusAsync(factory, source.Id, "Ended");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal("Draft", clone.Status);
        Assert.Equal("Ended", (await PhaseRequests.GetAsync(admin, source.Id)).Status);
    }

    // @ADR-f05c-nhan-ban-phase-003: thiếu nguồn hoặc Id nguồn lạ → 404 phase.not_found, không tạo gì
    [Fact]
    public async Task ADR003_Missing_or_unknown_source_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, target.Id, null, Start),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, target.Id, Guid.NewGuid(), Start),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-005: học viên đích không tồn tại → 404 student.not_found
    [Fact]
    public async Task BR005_Unknown_target_student_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);

        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, Guid.NewGuid(), source.Id, Start),
            HttpStatusCode.NotFound, "student.not_found");
    }

    // @BR-f05c-nhan-ban-phase-005 NFR-f05c-nhan-ban-phase-003: học viên đích của coach khác → như không tồn tại, không tạo phase
    [Fact]
    public async Task BR005_Target_student_of_another_coach_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var foreign = await StudentRequests.CreateAsync(otherCoach, "Học viên coach khác");

        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, foreign.Id, source.Id, Start),
            HttpStatusCode.NotFound, "student.not_found");
        Assert.Equal(0, await PhasesOfAsync(foreign.Id));
        Assert.Equal(0, await ProgramsOfAsync(foreign.Id));
    }

    // NFR-f05c-nhan-ban-phase-003: AdminOnly — học viên gọi POST clone → 403, không tạo phase
    [Fact]
    public async Task NFR003_Student_cannot_clone()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        var response = await PhaseCloneRequests.CloneAsync(student, target.Id, source.Id, Start);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await PhasesOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-006: học viên đích đã kết thúc coaching → 409 phase.student_ended, không có phase/chương trình mới
    [Fact]
    public async Task BR006_Target_who_ended_coaching_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Đỗ Gia Huy");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, target.Id, "Ended");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, Start);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equal("Học viên đã kết thúc coaching.", await PhaseRequests.TitleAsync(response));
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-006: học viên đích đang tạm dừng → nhân bản được
    [Fact]
    public async Task BR006_Paused_target_gets_the_clone()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Lê Minh Khoa");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, target.Id, "Paused");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal((target.Id, "Draft"), (clone.StudentId, clone.Status));
    }

    // @BR-f05c-nhan-ban-phase-010: thiếu ngày bắt đầu → 400 phase.start_required, không có phase/chương trình mới (lỗi Domain
    // ném trước Add/SaveChanges — ADR-f05c-nhan-ban-phase-003)
    [Fact]
    public async Task BR010_Clone_without_start_date_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, null);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.start_required");
        Assert.Equal("Chọn ngày bắt đầu phase.", await PhaseRequests.TitleAsync(response));
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-010: ngày quá khứ vẫn được
    [Fact]
    public async Task BR010_Clone_may_start_in_the_past()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, new DateOnly(2025, 1, 6));

        Assert.Equal(new DateOnly(2025, 1, 6), clone.StartDate);
    }

    // @BR-f05c-nhan-ban-phase-012: khoảng ngày bản (ngày mới + số tuần nguồn) chồng phase Đã lên lịch / Đang chạy của đích →
    // 409 phase.overlaps đúng câu chữ, không có phase mới; bắt đầu sau ngày kết thúc phase đó thì được
    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Running")]
    public async Task BR012_Clone_overlapping_a_published_phase_is_rejected(string status)
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var published = await PhaseRequests.CreateAsync(admin, target.Id,
            PhaseRequests.Command("Phase đã lên lịch", new DateOnly(2026, 11, 10)));   // 10/11–07/12
        await PhaseRequests.SetStatusAsync(factory, published.Id, status);

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, new DateOnly(2026, 12, 5));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal("Trùng ngày với phase Phase đã lên lịch (10/11–07/12).", await PhaseRequests.TitleAsync(response));
        Assert.Equal(1, await PhasesOfAsync(target.Id));

        var after = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);   // 08/12 > 07/12
        Assert.Equal(Start, after.StartDate);
        Assert.Equal(2, await PhasesOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-013: chồng phase Nháp của đích thì được
    [Fact]
    public async Task BR013_Clone_may_overlap_a_draft_of_the_target()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        await PhaseRequests.CreateAsync(admin, target.Id, PhaseRequests.Command("Thử Full body", Start));

        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        var list = await PhaseRequests.ListAsync(admin, target.Id);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal(("Draft", Start), (p.Status, p.StartDate)));
    }
}
```

- [ ] **Step 6: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~PhaseCloneApiTests"`
Expected: FAIL — build error `CS0246: The type or namespace name 'ClonePhaseCommand' could not be found`.

- [ ] **Step 7: Viết `ClonePhaseHandler`, đăng ký DI, action `Clone`**

`backend/src/Coaching.Application/Plans/Commands/ClonePhase.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f05c-nhan-ban-phase-003: nhân bản phase <see cref="SourcePhaseId"/> (phase bất kỳ của coach) thành phase Nháp mới cho
/// học viên ở route. Coach chỉ nhập <see cref="StartDate"/>; null = chưa nhập (Domain báo phase.start_required).
/// </summary>
public sealed record ClonePhaseCommand(Guid? SourcePhaseId, DateOnly? StartDate);

public sealed class ClonePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IProgramRepository programs,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork)
{
    // @ADR-f05c-nhan-ban-phase-003: cùng thứ tự kiểm với CreatePhaseHandler, thêm bước nạp nguồn; một SaveChanges
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid studentId, ClonePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05c-nhan-ban-phase-005: học viên đích phải là học viên của coach — của coach khác coi như không tồn tại
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        // NFR-f05c-nhan-ban-phase-003: phase nguồn của coach khác coi như không tồn tại; nguồn ở mọi trạng thái (BR-f05c-nhan-ban-phase-009)
        if (command.SourcePhaseId is not { } sourceId || await phases.GetAsync(sourceId, coach.Id, ct) is not { } source)
            return PhaseErrors.NotFound;

        // @BR-f05c-nhan-ban-phase-006: học viên đích đang coaching hoặc tạm dừng; đã kết thúc → 409
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @BR-f05c-nhan-ban-phase-009: bản thuộc chương trình của học viên đích — tạo ngầm nếu chưa có (như CreatePhaseHandler)
        var program = await programs.FindByStudentAsync(student.Id, coach.Id, ct);
        if (program is null)
        {
            program = Program.Create(coach.Id, student.Id);
            programs.Add(program);
        }

        // @BR-f05c-nhan-ban-phase-007 @BR-f05c-nhan-ban-phase-008: đúng một phase mới cho đúng một học viên đích (được là chủ nguồn)
        // @BR-f05c-nhan-ban-phase-010 → 400 phase.start_required (DomainException, chưa Add gì vào UoW nên không ghi gì)
        var clone = source.CloneTo(program.Id, coach.Id, student.Id, command.StartDate);

        // @BR-f05c-nhan-ban-phase-012 @BR-f05c-nhan-ban-phase-013: không chồng phase Đã lên lịch / Đang chạy của chương trình đích;
        // phase Nháp thì được — dùng đúng PhaseOverlap của F05a (Tạm dừng chốt ở F06, OQ-05)
        if (await PhaseOverlap.FindAsync(phases, clone, ct) is { } overlap)
            return overlap;

        // @ADR-f05c-nhan-ban-phase-008: ghi vào bảng sẵn có (Programs, Phases, PhaseSessions, …) — không có changeset mới,
        // không lưu nguồn gốc bản nhân bản
        phases.Add(clone);
        await unitOfWork.SaveChangesAsync(ct);

        return PhaseDetailDto.From(clone);
    }
}
```

> Ghi chú: khi `CloneTo` ném `DomainException` (thiếu ngày), chương trình mới tạo ngầm đã được `programs.Add` nhưng `SaveChangesAsync` không chạy và `DbContext` theo scope request bị bỏ — không còn dòng `Programs` (test `BR010_Clone_without_start_date_is_rejected` kiểm `ProgramsOfAsync == 0`). Lỗi chồng ngày cũng `return` trước `SaveChangesAsync`.

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm ngay sau dòng `services.AddScoped<CreatePhaseHandler>(); …`:
```csharp
        services.AddScoped<ClonePhaseHandler>(); // @ADR-f05c-nhan-ban-phase-003
```

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — thêm ngay sau action `Create`:
```csharp
    // @ADR-f05c-nhan-ban-phase-003 @BR-f05c-nhan-ban-phase-005 @BR-f05c-nhan-ban-phase-009: nhân bản phase nguồn thành phase Nháp
    // mới cho học viên đích; 201 + Location như action Create
    [HttpPost("~/api/admin/students/{studentId:guid}/phases/clone")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Clone(Guid studentId, [FromBody] ClonePhaseCommand command,
        [FromServices] ClonePhaseHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(studentId, command, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : result.Error!.ToProblem(this);
    }
```

> Route `~/api/admin/students/{studentId:guid}/phases/clone` không va route `POST ~/api/admin/students/{studentId:guid}/phases` (khác đoạn cuối) và không trùng action nào của `StudentsController` (các route con của `/api/admin/students/{id}` là `internal-note`, `coaching-status`, `credentials`, `email`, `password-reset-link`).

- [ ] **Step 8: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~PhaseCloneApiTests|FullyQualifiedName~PhaseCrudTests|FullyQualifiedName~PhaseOverlapApiTests"`
Expected: PASS — 16 test `PhaseCloneApiTests` Passed (14 Fact + Theory 2 dòng); `PhaseCrudTests`, `PhaseOverlapApiTests` vẫn Passed.

- [ ] **Step 9: Acceptance support `PhaseCloneApi`**

`backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs`:
```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Nhân bản phase qua POST /api/admin/students/{studentId}/phases/clone (F05c). Nguồn tra theo TÊN phase; bản nhân bản tra theo
/// học viên đích (<see cref="Clones"/>) — KHÔNG ghi vào <see cref="PhaseApi.Ids"/> vì nguồn và bản có thể cùng tên, cùng học viên
/// (BR-f05c-nhan-ban-phase-008/014). Chỉ lần POST nhân bản (và PUT bản nhân bản) ghi ctx.LastResponse; đọc thì không.
/// </summary>
public sealed class PhaseCloneApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases)
{
    /// <summary>Thứ Ba 08/12/2026 — ngày bắt đầu cho Given "coach đã nhân bản phase đó cho học viên …".</summary>
    public static readonly DateOnly DefaultStart = new(2026, 12, 8);

    /// <summary>Học viên đích → Id bản nhân bản gần nhất.</summary>
    public Dictionary<string, Guid> Clones { get; } = new();

    /// <summary>Học viên đích → số phase ngay trước lần nhân bản gần nhất (BR-f05c-nhan-ban-phase-006/010 "không có thêm phase nào").</summary>
    public Dictionary<string, int> CountsBefore { get; } = new();

    /// <summary>Hôm qua theo giờ Việt Nam của đồng hồ scenario — như PhaseSteps (BR-f05c-nhan-ban-phase-010).</summary>
    public DateOnly Yesterday => StepText.VietnamDate(ctx.Clock.GetUtcNow()).AddDays(-1);

    /// <summary>
    /// Id phase nguồn theo tên: <see cref="PhaseApi.Ids"/> trước; phase dựng bằng step F05a/F05b khác (PhaseSessionApi,
    /// PlanExerciseApi, MenuApi…) không có ở đó → tìm trong mọi phase của các học viên scenario, trừ bản nhân bản — đúng một phase.
    /// </summary>
    public async Task<Guid> SourceIdAsync(string sourcePhase)
    {
        if (phases.Ids.TryGetValue(sourcePhase, out var id))
            return id;
        var found = new List<Guid>();
        foreach (var student in students.Ids.Keys)
            found.AddRange((await phases.ListAsync(student))
                .Where(p => p.Name == sourcePhase && !Clones.ContainsValue(p.Id))
                .Select(p => p.Id));
        return Assert.Single(found);
    }

    /// <summary>"phase đó": <see cref="PhaseApi.CurrentPhase"/>, không có thì phase duy nhất không phải bản nhân bản của scenario.</summary>
    public async Task<string> ThatSourceAsync()
    {
        if (phases.CurrentPhase is { } name)
            return name;
        var names = new List<string>();
        foreach (var student in students.Ids.Keys)
            names.AddRange((await phases.ListAsync(student)).Where(p => !Clones.ContainsValue(p.Id)).Select(p => p.Name));
        return Assert.Single(names);
    }

    // @ADR-f05c-nhan-ban-phase-003: POST sau cùng để ctx.LastResponse là kết quả nhân bản
    public async Task<HttpResponseMessage> TryCloneAsync(string sourcePhase, string targetStudent, DateOnly? startDate)
    {
        var sourceId = await SourceIdAsync(sourcePhase);
        var targetId = await students.EnsureAsync(targetStudent);
        CountsBefore[targetStudent] = (await phases.ListAsync(targetStudent)).Count;
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"/api/admin/students/{targetId}/phases/clone",
            new ClonePhaseCommand(sourceId, startDate), students.AdminToken);
        await response.Content.LoadIntoBufferAsync();
        if (response.StatusCode == HttpStatusCode.Created)
            Clones[targetStudent] = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!.Id;
        return response;
    }

    public async Task<PhaseDetailDto> CloneOkAsync(string sourcePhase, string targetStudent, DateOnly? startDate = null)
    {
        var response = await TryCloneAsync(sourcePhase, targetStudent, startDate ?? DefaultStart);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await CloneOfAsync(targetStudent);
    }

    /// <summary>Bản nhân bản gần nhất của <paramref name="targetStudent"/>, bản mới nhất trong DB.</summary>
    public async Task<PhaseDetailDto> CloneOfAsync(string targetStudent)
    {
        if (!Clones.TryGetValue(targetStudent, out var id))
            throw new InvalidOperationException($"Scenario chưa nhân bản phase nào cho học viên \"{targetStudent}\".");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{PhaseApi.Url}/{id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>PUT bản nhân bản của <paramref name="targetStudent"/> từ bản mới nhất, áp <paramref name="change"/>. Ghi ctx.LastResponse.</summary>
    public async Task<HttpResponseMessage> TrySaveCloneAsync(string targetStudent, Func<SavePhaseCommand, SavePhaseCommand> change)
    {
        var current = await CloneOfAsync(targetStudent);
        return await ctx.SendJsonAsync(HttpMethod.Put, $"{PhaseApi.Url}/{current.Id}", change(PhaseApi.ToCommand(current)),
            students.AdminToken);
    }
}
```

- [ ] **Step 10: Bind step BR-005…015 (Reqnroll)**

`backend/tests/Coaching.Acceptance/Steps/PhaseCloneSteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>Nhân bản phase — thông tin phase, học viên đích, ngày bắt đầu, chồng ngày (F05c Task 1).</summary>
[Binding]
public sealed class PhaseCloneSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseCloneApi clones)
{
    private const string Q = @"""([^""]*)""";
    private const string Date = @"(\d\d/\d\d/\d{4})";
    private const string CloneOf = "^coach nhân bản phase " + Q + " của học viên " + Q;

    private void AssertCreated() => Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);

    private async Task CoachingAsync(string fullName)
    {
        await students.EnsureAsync(fullName);
        if ((await students.GetAsync(fullName)).CoachingStatus != "Active")
            Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(fullName, "Active", "Chuẩn bị kịch bản")).StatusCode);
    }

    // ---- When ----

    // @BR-f05c-nhan-ban-phase-005 @BR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-007 @BR-f05c-nhan-ban-phase-011
    [When(CloneOf + " cho học viên " + Q + ", bắt đầu " + Date + "$")]
    public async Task CloneOn(string phase, string owner, string target, string date)
    {
        await students.EnsureAsync(owner);
        await clones.TryCloneAsync(phase, target, StepText.ParseDate(date));
    }

    // @BR-f05c-nhan-ban-phase-010: ngày quá khứ
    [When(CloneOf + " cho học viên " + Q + ", bắt đầu từ hôm qua$")]
    public async Task CloneYesterday(string phase, string owner, string target)
    {
        await students.EnsureAsync(owner);
        await clones.TryCloneAsync(phase, target, clones.Yesterday);
    }

    // @BR-f05c-nhan-ban-phase-010: thiếu ngày bắt đầu
    [When(CloneOf + " cho học viên " + Q + " mà không có ngày bắt đầu$")]
    public async Task CloneWithoutStart(string phase, string owner, string target)
    {
        await students.EnsureAsync(owner);
        await clones.TryCloneAsync(phase, target, null);
    }

    // @BR-f05c-nhan-ban-phase-008 @BR-f05c-nhan-ban-phase-014: học viên đích là chủ phase nguồn
    [When(CloneOf + " cho chính học viên đó, bắt đầu " + Date + "$")]
    public Task CloneToSelf(string phase, string owner, string date) =>
        clones.TryCloneAsync(phase, owner, StepText.ParseDate(date));

    // ---- Given ----

    // @BR-f05c-nhan-ban-phase-007 (Task 2/3 dùng lại): nhân bản "phase đó" bắt đầu 08/12/2026
    [Given("^coach đã nhân bản phase đó cho học viên " + Q + "$")]
    public async Task ClonedThat(string target) => await clones.CloneOkAsync(await clones.ThatSourceAsync(), target);

    // @BR-f05c-nhan-ban-phase-007: học viên đích có sẵn N phase nháp; giữ "học viên đó"/"phase đó" của scenario
    [Given("^học viên " + Q + @" đang coaching với (\d+) phase$")]
    public async Task CoachingWithPhases(string fullName, int count)
    {
        await CoachingAsync(fullName);
        var (student, phase) = (phases.CurrentStudent, phases.CurrentPhase);
        for (var i = 1; i <= count; i++)
            Assert.Equal(HttpStatusCode.Created,
                (await phases.TryCreateAsync(fullName, PhaseApi.Command(count == 1 ? "Phase sẵn có" : $"Phase sẵn có {i}"))).StatusCode);
        (phases.CurrentStudent, phases.CurrentPhase) = (student, phase);
        Assert.Equal(count, (await phases.ListAsync(fullName)).Count);
    }

    // @BR-f05c-nhan-ban-phase-009
    [Given("^học viên " + Q + " đang coaching và chưa có phase nào$")]
    public async Task CoachingWithoutPhases(string fullName)
    {
        await CoachingAsync(fullName);
        Assert.Empty(await phases.ListAsync(fullName));
    }

    // @BR-f05c-nhan-ban-phase-015
    [Given("^học viên " + Q + " có phase nháp " + Q + @" dài (\d+) tuần, (\d+) buổi mỗi tuần, mục tiêu " + Q
        + " và ghi chú lịch tuần " + Q + "$")]
    public async Task DraftWithInfo(string fullName, string phase, int weeks, int sessionsPerWeek, string goal, string note)
    {
        await students.EnsureAsync(fullName);
        await phases.CreateOkAsync(fullName,
            new CreatePhaseCommand(phase, PhaseApi.DefaultStart, weeks, sessionsPerWeek, goal, note));
    }

    // @BR-f05c-nhan-ban-phase-015
    [Given("^học viên " + Q + " có phase nháp " + Q + " không có mục tiêu$")]
    public async Task DraftWithoutGoal(string fullName, string phase)
    {
        await students.EnsureAsync(fullName);
        Assert.Null((await phases.CreateOkAsync(fullName, PhaseApi.Command(phase))).Goal);
    }

    // ---- Then ----

    // @BR-f05c-nhan-ban-phase-005 (@web — e2e bind ở Task 6) @BR-f05c-nhan-ban-phase-012 (@manual): bản nhân bản Nháp, đúng
    // tên, bắt đầu ngày coach nhập
    [Then("^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Date + "$")]
    public async Task HasCloneStartingOn(string fullName, string phase, string date)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal((phase, StepText.ParseDate(date), "Draft"), (clone.Name, clone.StartDate, clone.Status));
    }

    // @BR-f05c-nhan-ban-phase-010
    [Then("^học viên " + Q + " có phase nháp " + Q + " bắt đầu từ hôm qua$")]
    public async Task HasCloneStartingYesterday(string fullName, string phase)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal((phase, clones.Yesterday, "Draft"), (clone.Name, clone.StartDate, clone.Status));
    }

    // @BR-f05c-nhan-ban-phase-011: ngày coach nhập, không phải ngày của nguồn
    [Then("^phase nháp " + Q + " của học viên " + Q + " bắt đầu " + Date + "$")]
    public async Task CloneStartsOn(string phase, string fullName, string date)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal((phase, StepText.ParseDate(date)), (clone.Name, clone.StartDate));
        Assert.NotEqual((await phases.GetAsync(phase)).StartDate, clone.StartDate);
    }

    // @BR-f05c-nhan-ban-phase-007
    [Then("^học viên " + Q + @" có (\d+) phase$")]
    public async Task HasCount(string fullName, int count)
    {
        AssertCreated();
        var list = await phases.ListAsync(fullName);
        Assert.Equal(count, list.Count);
        Assert.Contains(list, p => p.Id == clones.Clones[fullName]);
    }

    // @BR-f05c-nhan-ban-phase-007: nguồn không nhận thêm phase
    [Then("^học viên " + Q + " vẫn chỉ có phase " + Q + "$")]
    public async Task StillOnly(string fullName, string phase)
    {
        var only = Assert.Single(await phases.ListAsync(fullName));
        Assert.Equal((await clones.SourceIdAsync(phase), phase), (only.Id, only.Name));
    }

    // @BR-f05c-nhan-ban-phase-007: hai lần nhân bản → mỗi học viên đích đúng một phase
    [Then("^học viên " + Q + " và học viên " + Q + " mỗi người có đúng một phase nháp " + Q + "$")]
    public async Task EachHasOne(string first, string second, string phase)
    {
        AssertCreated();
        foreach (var fullName in new[] { first, second })
        {
            var only = Assert.Single(await phases.ListAsync(fullName));
            Assert.Equal((clones.Clones[fullName], phase, "Draft"), (only.Id, only.Name, only.Status));
        }
        Assert.NotEqual(clones.Clones[first], clones.Clones[second]);
    }

    // @BR-f05c-nhan-ban-phase-008
    [Then("^học viên " + Q + " có thêm một phase nháp bắt đầu " + Date + "$")]
    public async Task HasOneMoreDraft(string fullName, string date)
    {
        AssertCreated();
        var list = await phases.ListAsync(fullName);
        Assert.Equal(clones.CountsBefore[fullName] + 1, list.Count);
        var clone = Assert.Single(list, p => p.Id == clones.Clones[fullName]);
        Assert.Equal(("Draft", StepText.ParseDate(date)), (clone.Status, clone.StartDate));
    }

    // @BR-f05c-nhan-ban-phase-008: nguồn còn nguyên trong cùng chương trình với bản
    [Then("^phase " + Q + " vẫn còn trong chương trình của học viên đó$")]
    public async Task SourceStillInProgram(string phase)
    {
        var sourceId = await clones.SourceIdAsync(phase);
        Assert.Contains(await phases.ListAsync(phases.Student), p => p.Id == sourceId && p.Name == phase);
        Assert.Equal((1, 1), await phases.ProgramCountsAsync(phases.Student));
    }

    // @BR-f05c-nhan-ban-phase-009: chương trình tạo ngầm, chứa đúng bản nhân bản ở trạng thái Nháp
    [Then("^chương trình của học viên " + Q + " có đúng 1 phase, ở trạng thái Nháp$")]
    public async Task ProgramHasOneDraft(string fullName)
    {
        AssertCreated();
        var only = Assert.Single(await phases.ListAsync(fullName));
        Assert.Equal((clones.Clones[fullName], "Draft"), (only.Id, only.Status));
        Assert.Equal((1, 1), await phases.ProgramCountsAsync(fullName));
    }

    // @BR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-010 @BR-f05c-nhan-ban-phase-012 (@manual)
    [Then("^phase không được nhân bản vì (học viên đã kết thúc coaching|thiếu ngày bắt đầu|trùng ngày với phase đã lên lịch)$")]
    public Task NotCloned(string reason) => reason switch
    {
        "học viên đã kết thúc coaching" => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended"),
        "thiếu ngày bắt đầu" => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.start_required"),
        _ => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.overlaps"),
    };

    // @BR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-010
    [Then("^học viên " + Q + " không có thêm phase nào$")]
    public async Task NoNewPhase(string fullName)
    {
        Assert.False(clones.Clones.ContainsKey(fullName));
        Assert.Equal(clones.CountsBefore[fullName], (await phases.ListAsync(fullName)).Count);
    }

    // @BR-f05c-nhan-ban-phase-014
    [Then("^phase mới của học viên " + Q + " có tên " + Q + "$")]
    public async Task CloneNamed(string fullName, string phase)
    {
        AssertCreated();
        Assert.Equal(phase, (await clones.CloneOfAsync(fullName)).Name);
    }

    // @BR-f05c-nhan-ban-phase-014 @BR-f05c-nhan-ban-phase-008: trùng tên được
    [Then("^học viên " + Q + " có hai phase cùng tên " + Q + "$")]
    public async Task TwoWithSameName(string fullName, string phase)
    {
        AssertCreated();
        var list = await phases.ListAsync(fullName);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal(phase, p.Name));
        Assert.Equal(new[] { await clones.SourceIdAsync(phase), clones.Clones[fullName] }.Order(), list.Select(p => p.Id).Order());
    }

    // @BR-f05c-nhan-ban-phase-015
    [Then("^phase nháp " + Q + " của học viên " + Q + @" dài (\d+) tuần, (\d+) buổi mỗi tuần, mục tiêu " + Q
        + " và ghi chú lịch tuần " + Q + "$")]
    public async Task CloneHasInfo(string phase, string fullName, int weeks, int sessionsPerWeek, string goal, string note)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal((phase, weeks, sessionsPerWeek, goal, note),
            (clone.Name, clone.Weeks, clone.SessionsPerWeek, clone.Goal, clone.ScheduleNote));
    }

    // @BR-f05c-nhan-ban-phase-015
    [Then("^phase nháp " + Q + " của học viên " + Q + " không có mục tiêu$")]
    public async Task CloneHasNoGoal(string phase, string fullName)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal(phase, clone.Name);
        Assert.Null(clone.Goal);
    }

    // @BR-f05c-nhan-ban-phase-009 (@manual — bind sẵn)
    [Then("^học viên " + Q + " có phase " + Q + " ở trạng thái Nháp$")]
    public async Task HasPhaseInDraft(string fullName, string phase)
    {
        AssertCreated();
        var clone = await clones.CloneOfAsync(fullName);
        Assert.Equal((phase, "Draft"), (clone.Name, clone.Status));
    }
}
```

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05c-nhan-ban-phase-006|Category=BR-f05c-nhan-ban-phase-007|Category=BR-f05c-nhan-ban-phase-008|Category=BR-f05c-nhan-ban-phase-009|Category=BR-f05c-nhan-ban-phase-010|Category=BR-f05c-nhan-ban-phase-011|Category=BR-f05c-nhan-ban-phase-013|Category=BR-f05c-nhan-ban-phase-014|Category=BR-f05c-nhan-ban-phase-015)&Category!=web&Category!=manual"`
Expected: `Failed: 0`, `Passed: 14` — BR-006 ×2, 007 ×2, 008 ×1, 009 ×1 (scenario @manual bị lọc), 010 ×2, 011 ×1, 013 ×1, 014 ×2, 015 ×2; không `Ambiguous step definitions` (nếu Reqnroll báo Ambiguous giữa `PhaseCloneSteps.HasCloneStartingOn` (Then) và `PhaseDraftSteps.HasDraftFrom` (Given) thì đó là lỗi bind theo từ khoá — kiểm lại thuộc tính `[Then]`, không đổi câu chữ).

- [ ] **Step 11: Verify tổng**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"` rồi `git status --short database/`
Expected: build 0 warning; Domain/Application/integration Passed; acceptance: mọi scenario `@api` của F05a/F05b vẫn Passed, 14 scenario F05c của Task 1 Passed; chỉ còn lỗi `No matching step definition found` ở đúng 28 scenario F05c (BR-001/002/003: 5 pickle; BR-016…030 trừ 026: 23) — không lỗi nào khác. `git status --short database/` không in gì (ADR-f05c-nhan-ban-phase-008: không có changeset).

- [ ] **Step 12: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Application/Plans/Commands/ClonePhase.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseCloneTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs backend/tests/Coaching.Acceptance/Steps/PhaseCloneSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): clone a phase into a new draft for a target student with a new start date (BR-f05c-nhan-ban-phase-005..015)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```

---

### Task 2: Chép buổi + bài (bản chụp bài), độc lập khi sửa bản nhân bản, bài đang dùng

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/PhaseSession.cs` (+ `CopyOf`), `backend/src/Coaching.Domain/Plans/SessionExercise.cs` (+ `CopyOf`), `backend/src/Coaching.Domain/Plans/Phase.cs` (`CloneTo` chép `_sessions`).
- Test: extend `backend/tests/Coaching.Domain.Tests/Plans/PhaseCloneTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs`, `backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs`; Create `backend/tests/Coaching.Acceptance/Steps/PhaseCloneSessionSteps.cs`.
- Không đổi: `backend/src/Coaching.Application/Plans/PhaseExerciseUsage.cs`, `PhaseRepository.UsesExerciseAsync` (ADR-007 — chỉ test hồi quy).

**Interfaces:**
- Consumes: Task 1 `Phase.CloneTo`, `PhaseCloneApi` (`CloneOkAsync`, `CloneOfAsync`, `TrySaveCloneAsync`, `Clones`, `DefaultStart`); F05a `PhaseSession` (Name, Type, MuscleGroups, DurationMinutes, Note, Weekday, Position, Exercises), `SessionExercise` (ExerciseId, `ExerciseSnapshot` Snapshot, `PlanDose` Dose, Note, Position), `PhaseSessionDto`, `SessionExerciseDto`, `SessionDraft`/`SessionExerciseDraft`; acceptance `PlanExerciseApi`, `ExerciseApi`, `DoseText`, `PlanText`, `SessionExerciseSteps` (Given `… với bài "X" trong buổi "Y"`), `ExerciseInUseSteps` (When `coach xoá bài "X" khỏi thư viện`, Then `bài không bị xoá vì đang có trong giáo án`, `coach được gợi ý ẩn bài đó`, `thư viện không còn bài "X"`), `PhaseApi.TryDeleteAsync`.
- Produces:
  ```csharp
  // Domain/Plans/PhaseSession.cs — @ADR-f05c-nhan-ban-phase-001 (chép), không đi qua Check/Apply
  internal static PhaseSession CopyOf(PhaseSession source);
  //   Id mới; Name, Type, MuscleGroups, DurationMinutes, Note, Weekday (null giữ null), Position; bài = source.Exercises.Select(SessionExercise.CopyOf)
  // Domain/Plans/SessionExercise.cs
  internal static SessionExercise CopyOf(SessionExercise source);
  //   Id mới; ExerciseId, Snapshot (cùng giá trị, KHÔNG gọi thư viện), Dose, Note, Position
  // Phase.CloneTo: clone._sessions.AddRange(_sessions.OrderBy(s => s.Position).Select(PhaseSession.CopyOf)) — không đi qua ReplaceSessions (bài đang ẩn vẫn giữ, BR-019 / OQ-06)

  // Acceptance support (PhaseCloneApi, Task 2 thêm)
  public Task<PhaseSessionDto> CloneSessionAsync(string targetStudent, string sessionName);   // buổi theo tên trong bản nhân bản
  public Task DeleteSourceAsync(string sourcePhase);                                          // DELETE phase nguồn, Assert 204 (dùng cho Given "…rồi xoá phase …")
  ```

**Owns:** `@BR-f05c-nhan-ban-phase-016`, `@BR-f05c-nhan-ban-phase-017`, `@BR-f05c-nhan-ban-phase-018`, `@BR-f05c-nhan-ban-phase-019`, `@BR-f05c-nhan-ban-phase-027`, `@BR-f05c-nhan-ban-phase-029` | `@ADR-f05c-nhan-ban-phase-007`
Covers NFR: —

**Lệch / Giả định (ghi rõ cho reviewer):**
- `SessionExercise.CopyOf` nằm ở `SessionExercise.cs` (file riêng có sẵn), không ở `PhaseSession.cs` như Implementation Map của tech-design.
- `ExerciseSnapshot` và `PlanDose` là record bất biến, map bằng `ComplexProperty` (`SessionExerciseConfiguration`) — bản nhân bản dùng chung đúng instance record của nguồn là an toàn (EF chép giá trị cột, không theo dõi danh tính).
- Domain test "sửa bản không đổi nguồn" dùng `Phase.ReplaceSessions(sessions)` một tham số (dòng bài cũ giữ bản chụp, không cần thư viện).
- Nguồn của BR-019 / BR-029 dựng bằng step F05a `SessionExerciseSteps` (`PhaseSessionApi`, không có trong `PhaseApi.Ids`, `PhaseApi.CurrentPhase` null) → `PhaseCloneApi.SourceIdAsync` / `ThatSourceAsync` (Task 1) tìm theo tên trong các học viên scenario. Nguồn của các Given mới ở task này dựng bằng `PhaseApi.CreateOkAsync` + `PhaseApi.TrySaveAsync` (có trong `PhaseApi.Ids`, đặt `CurrentPhase`).
- "Có nhóm cơ chính, thời lượng dự kiến và ghi chú" (BR-016) dựng giá trị khác nhau theo buổi: nhóm cơ `Nhóm cơ {tên}`, thời lượng 45/60/75/45…, ghi chú `Ghi chú {tên}`; Then so từng buổi của bản với buổi cùng vị trí của nguồn.
- Liều "hai liều khác nhau" (BR-018): `3 sets 5–6 reps RIR 1–2 nghỉ 180 giây` và `2 sets 12–15 reps RIR 2–3 nghỉ 90 giây` (đều trong danh sách cho phép của `PlanDose`).
- "Hai phase đó" (BR-029) = phase nguồn ("phase đó") + mọi bản nhân bản trong `PhaseCloneApi.Clones`; xoá bản nhân bản bằng DELETE trực tiếp trong step (skeleton chỉ cho `DeleteSourceAsync`).

Ghi chú bind step (regex neo `^…$`; đã kiểm `SessionExerciseSteps` `… với buổi Q gồm ("…"(, "…")*)$`, `… với buổi Q có Q (\d+) sets (\S+)$`, `… với bài Q trong buổi Q$`, `PhaseSessionSteps` `… với buổi Q và buổi Q$`, `PhaseMenuSteps` `… với bữa Q gồm …$` — không khớp câu mới vì khác chữ ngay sau dấu nháy):

| Step trong living doc (Rule) | Binding |
|---|---|
| `coach nhân bản phase "…" của học viên "…" cho học viên "…", bắt đầu dd/MM/yyyy` (mọi Rule) | Task 1 `PhaseCloneSteps.CloneOn` |
| `coach đã nhân bản phase đó cho học viên "…"` (029) | Task 1 `PhaseCloneSteps.ClonedThat` |
| `học viên "…" có phase nháp "…" với bài "…" trong buổi "…"` (019, 029) | F05a `SessionExerciseSteps.PhaseWithExercise` |
| `coach xoá bài "…" khỏi thư viện` / `bài không bị xoá vì đang có trong giáo án` / `coach được gợi ý ẩn bài đó` / `thư viện không còn bài "…"` (029) | F05a `ExerciseInUseSteps` |
| `học viên "…" có phase nháp "…" với các buổi "Push" (PUSH), … theo thứ tự đó, mỗi buổi có nhóm cơ chính, thời lượng dự kiến và ghi chú` (016) | **mới** `PhaseCloneSessionSteps.DraftWithSessions` |
| `phase nháp của học viên "…" có N buổi "…", … theo thứ tự đó với cùng kiểu buổi, nhóm cơ chính, thời lượng dự kiến và ghi chú` (016) | **mới** `CloneHasSessions` |
| `học viên "…" có phase nháp "…" với "Push" thứ Hai, … và "Upper" chưa xếp ngày` / `lịch tuần của phase nháp của học viên "…" có … và "…" chưa xếp ngày` (017) | **mới** `DraftWithSchedule` / `CloneHasSchedule` |
| `học viên "…" có phase nháp "…" với buổi "…" gồm "…" N sets a–b reps RIR c–d nghỉ N giây ghi chú "…", rồi "…" N sets a–b reps` / Then `buổi "…" của phase nháp của học viên "…" có …` (018) | **mới** `DraftWithDosedRows` / `CloneHasDosedRows` |
| `học viên "…" có phase nháp "…" với buổi "…" có bài "…" hai lần với liều khác nhau` / `buổi "…" của phase nháp của học viên "…" có bài "…" hai lần với đúng hai liều đó` (018) | **mới** `DraftWithRepeatedExercise` / `CloneHasRepeatedExercise` |
| `sau đó coach đã sửa bài "…" trong thư viện thành tên "…" với link video mới` / `bài "…" đang ẩn trong thư viện` (019) | **mới** `LibraryEdited` / `LibraryHidden` |
| `buổi "…" của phase nháp của học viên "…" có bài "…" với link video cũ` / `… có bài "…"` (019) | **mới** `CloneKeepsSnapshot` / `CloneHasExercise` |
| `học viên "…" có phase nháp "…" với bài "…" N sets trong buổi "…"` (027) | **mới** `DraftWithSets` |
| `coach đã nhân bản phase đó cho học viên "…", rồi nhân bản lần nữa cho học viên "…"` (027) | **mới** `ClonedTwice` |
| `coach đổi "…" trong bản của học viên "…" thành N sets` / `"…" trong bản của học viên "…" và trong phase của học viên "…" vẫn là N sets` (027) | **mới** `ChangeSetsInClone` / `OthersStillHaveSets` |
| `coach đã nhân bản phase đó cho học viên "…", rồi xoá phase "…" của học viên "…"` (029; Task 3 dùng lại) | **mới** `ClonedThenSourceDeleted` |
| `đó là hai phase duy nhất có bài "…"` / `coach đã xoá cả hai phase đó` (029) | **mới** `OnlyTwoPhasesWith` / `BothDeleted` |

- [ ] **Step 1: Viết Domain test chép buổi + bài**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseCloneTests.cs` — thêm vào lớp `PhaseCloneTests` (sau test `BR007_Each_clone_is_a_separate_phase`):
```csharp
    private static readonly Guid HackSquatId = Guid.NewGuid();
    private static readonly Guid LegCurlId = Guid.NewGuid();

    private static readonly ExerciseSnapshot HackSquat =
        new("Hack Squat", "Đùi trước", "Machine", "https://www.youtube.com/watch?v=hack-squat-cu");

    private static readonly ExerciseSnapshot LegCurl = new("Leg Curl", "Đùi sau", "Machine", null);

    /// <summary>
    /// Nguồn có 4 buổi: Push (thứ Hai), Pull (thứ Ba), Legs (thứ Sáu — Hack Squat, Leg Curl, Hack Squat lần hai), Upper (chưa xếp).
    /// </summary>
    private static Phase SourceWithSessions()
    {
        var source = Source();
        var library = new Dictionary<Guid, ExerciseSnapshot> { [HackSquatId] = HackSquat, [LegCurlId] = LegCurl };
        source.ReplaceSessions(
        [
            new SessionDraft(null, "Push", "PUSH", "Ngực, vai trước", 60, "Khởi động vai", 0, []),
            new SessionDraft(null, "Pull", "PULL", "Lưng xô", 45, null, 1, []),
            new SessionDraft(null, "Legs", "LEGS", "Đùi trước, mông", 75, "Giữ lưng thẳng", 4,
            [
                new SessionExerciseDraft(null, HackSquatId, 3, "6-8", "1-2", null, 150, "Chân hẹp"),
                new SessionExerciseDraft(null, LegCurlId, 3, "10-12", null, null, null, null),
                new SessionExerciseDraft(null, HackSquatId, 2, "12-15", "2-3", null, 90, "Back-off"),
            ]),
            new SessionDraft(null, "Upper", "UPPER", null, null, null, null, []),
        ], id => library.GetValueOrDefault(id), _ => PlanDose.Default);
        return source;
    }

    private static object SessionShape(PhaseSession s) =>
        (s.Position, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday);

    private static object RowShape(SessionExercise e) => (e.Position, e.ExerciseId, e.Snapshot, e.Dose, e.Note);

    /// <summary>Lệnh lưu giữ mọi buổi/dòng (giữ Id, dòng cũ giữ bản chụp), đổi Sets của dòng <paramref name="exercise"/>.</summary>
    private static IReadOnlyList<SessionDraft> KeepWithSets(Phase phase, string exercise, int sets) => phase.Sessions
        .Select(s => new SessionDraft(s.Id, s.Name, s.Type is { } type ? SessionTypes.ToCode(type) : null, s.MuscleGroups,
            s.DurationMinutes, s.Note, s.Weekday,
            s.Exercises.Select(e => new SessionExerciseDraft(e.Id, e.ExerciseId,
                e.Snapshot.Name == exercise ? sets : e.Dose.Sets, e.Dose.Reps, e.Dose.Rir, null, e.Dose.RestSeconds, e.Note)).ToList()))
        .ToList();

    // @BR-f05c-nhan-ban-phase-016 @ADR-f05c-nhan-ban-phase-001: đủ buổi, đúng thứ tự, giữ tên, kiểu, nhóm cơ, thời lượng, ghi chú
    [Fact]
    public void BR016_Clone_has_every_session_in_order_with_its_details()
    {
        var source = SourceWithSessions();

        var clone = CloneOf(source);

        Assert.Equal(new[] { "Push", "Pull", "Legs", "Upper" }, clone.Sessions.Select(s => s.Name));
        Assert.Equal(source.Sessions.Select(SessionShape), clone.Sessions.Select(SessionShape));
    }

    // @ADR-f05c-nhan-ban-phase-001: buổi và bài của bản đều có Id mới, không Id nào trùng nguồn
    [Fact]
    public void ADR001_Copied_sessions_and_rows_get_new_ids()
    {
        var source = SourceWithSessions();

        var clone = CloneOf(source);

        var sourceIds = source.Sessions.Select(s => s.Id).Concat(source.Sessions.SelectMany(s => s.Exercises).Select(e => e.Id)).ToHashSet();
        var cloneIds = clone.Sessions.Select(s => s.Id).Concat(clone.Sessions.SelectMany(s => s.Exercises).Select(e => e.Id)).ToList();
        Assert.Equal(7, cloneIds.Count);
        Assert.Equal(cloneIds.Count, cloneIds.Distinct().Count());
        Assert.DoesNotContain(cloneIds, sourceIds.Contains);
        Assert.DoesNotContain(Guid.Empty, cloneIds);
    }

    // @BR-f05c-nhan-ban-phase-017: cùng thứ trong lịch tuần mẫu; buổi chưa xếp ngày vẫn chưa xếp
    [Fact]
    public void BR017_Clone_keeps_the_weekly_template()
    {
        var clone = CloneOf(SourceWithSessions());

        Assert.Equal(new int?[] { 0, 1, 4, null }, clone.Sessions.Select(s => s.Weekday));
        Assert.Null(clone.Sessions.Single(s => s.Name == "Upper").Weekday);
    }

    // @BR-f05c-nhan-ban-phase-018: đủ bài theo thứ tự, mỗi bài giữ Sets, Reps, RIR/RPE, nghỉ, ghi chú; bài lặp được chép cả hai
    [Fact]
    public void BR018_Clone_keeps_rows_doses_and_repeated_exercises()
    {
        var source = SourceWithSessions();

        var legs = CloneOf(source).Sessions.Single(s => s.Name == "Legs");

        Assert.Equal(source.Sessions.Single(s => s.Name == "Legs").Exercises.Select(RowShape), legs.Exercises.Select(RowShape));
        Assert.Equal(new[] { HackSquatId, LegCurlId, HackSquatId }, legs.Exercises.Select(e => e.ExerciseId));
        Assert.Equal(new PlanDose(3, "6-8", "1-2", 150), legs.Exercises[0].Dose);
        Assert.Equal(("Chân hẹp", new PlanDose(2, "12-15", "2-3", 90), "Back-off"),
            (legs.Exercises[0].Note, legs.Exercises[2].Dose, legs.Exercises[2].Note));
        Assert.All(CloneOf(source).Sessions.Where(s => s.Name != "Legs"), s => Assert.Empty(s.Exercises));
    }

    // @BR-f05c-nhan-ban-phase-019: bản chụp bài (tên, nhóm cơ, dụng cụ, link video) chép nguyên từ nguồn — CloneTo không nhận
    // thư viện nên bài đã sửa/ẩn trong thư viện không ảnh hưởng (OQ-06)
    [Fact]
    public void BR019_Clone_keeps_the_exercise_snapshot_of_the_source()
    {
        var legs = CloneOf(SourceWithSessions()).Sessions.Single(s => s.Name == "Legs");

        Assert.Equal(new[] { HackSquat, LegCurl, HackSquat }, legs.Exercises.Select(e => e.Snapshot));
        Assert.Equal("https://www.youtube.com/watch?v=hack-squat-cu", legs.Exercises[0].Snapshot.VideoUrl);
    }

    // @BR-f05c-nhan-ban-phase-027: sửa bài trong bản A không đổi nguồn và bản B
    [Fact]
    public void BR027_Editing_a_clone_changes_neither_the_source_nor_another_clone()
    {
        var source = SourceWithSessions();
        var cloneA = CloneOf(source);
        var cloneB = CloneOf(source);

        cloneA.ReplaceSessions(KeepWithSets(cloneA, "Hack Squat", 4));

        static int FirstHackSquatSets(Phase p) =>
            p.Sessions.Single(s => s.Name == "Legs").Exercises.First(e => e.Snapshot.Name == "Hack Squat").Dose.Sets;
        Assert.Equal(4, FirstHackSquatSets(cloneA));
        Assert.Equal(3, FirstHackSquatSets(source));
        Assert.Equal(3, FirstHackSquatSets(cloneB));
    }

    // @BR-f05c-nhan-ban-phase-027 @ADR-f05c-nhan-ban-phase-001: bỏ buổi ở nguồn sau khi nhân bản không đổi bản (không dùng chung
    // đối tượng buổi/bài)
    [Fact]
    public void BR027_Editing_the_source_after_cloning_leaves_the_clone_unchanged()
    {
        var source = SourceWithSessions();
        var clone = CloneOf(source);

        source.ReplaceSessions(KeepWithSets(source, "Hack Squat", 5).Where(s => s.Name != "Legs").ToList());

        Assert.DoesNotContain(source.Sessions, s => s.Name == "Legs");
        var legs = clone.Sessions.Single(s => s.Name == "Legs");
        Assert.Equal(3, legs.Exercises.Count);
        Assert.Equal(3, legs.Exercises[0].Dose.Sets);
    }
```

- [ ] **Step 2: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~PhaseCloneTests"`
Expected: FAIL — 7 test mới fail (`BR016_…`: `Assert.Equal() Failure: Collections differ` — bản chưa có buổi; `ADR001_Copied_sessions_and_rows_get_new_ids`: `Expected: 7 Actual: 0`; `BR017/018/019_…` và 2 test `BR027_…`: `Sequence contains no matching element`); 8 test của Task 1 vẫn Passed.

- [ ] **Step 3: Viết integration test chép buổi + bài qua API**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs` — thêm `using Coaching.Domain.Plans;` vào khối `using`, rồi thêm vào lớp `PhaseCloneApiTests`:
```csharp
    /// <summary>
    /// Phase nguồn có Push (thứ Hai) + Legs (thứ Sáu: <paramref name="hackSquat"/> 3 sets 6–8 RIR 1–2 nghỉ 150 ghi chú, rồi
    /// <paramref name="legCurl"/> 3 sets 10–12) + Upper (chưa xếp ngày, chưa có bài).
    /// </summary>
    private static async Task<PhaseDetailDto> SourceWithSessionsAsync(HttpClient admin, Guid hackSquat, Guid legCurl)
    {
        var source = await SourceAsync(admin);
        return await SessionExerciseRequests.SaveOkAsync(admin, source,
        [
            new SessionDraft(null, "Push", "PUSH", "Ngực, vai trước", 60, "Khởi động vai", 0, []),
            new SessionDraft(null, "Legs", "LEGS", "Đùi trước, mông", 75, "Giữ lưng thẳng", 4,
            [
                SessionExerciseRequests.Row(hackSquat, 3, "6-8", "1-2", rest: 150, note: "Chân hẹp"),
                SessionExerciseRequests.Row(legCurl, 3, "10-12"),
            ]),
            new SessionDraft(null, "Upper", "UPPER", null, null, null, null, []),
        ]);
    }

    private static object SessionShape(PhaseSessionDto s) =>
        (s.Position, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday, s.Exercises.Count);

    private static object RowShape(SessionExerciseDto e) =>
        (e.Position, e.ExerciseId, e.Name, e.MuscleGroup, e.Equipment, e.VideoUrl, e.Sets, e.Reps, e.Rir, e.Rpe, e.RestSeconds, e.Note);

    private static List<SessionExerciseDto> Rows(PhaseDetailDto phase, string session) =>
        phase.Sessions.Single(s => s.Name == session).Exercises.OrderBy(e => e.Position).ToList();

    // @BR-f05c-nhan-ban-phase-016 @BR-f05c-nhan-ban-phase-017 @BR-f05c-nhan-ban-phase-018 @ADR-f05c-nhan-ban-phase-001: buổi theo
    // thứ tự với kiểu, nhóm cơ, thời lượng, ghi chú, thứ (chưa xếp vẫn null); bài theo thứ tự với liều + ghi chú; Id mới hết
    [Fact]
    public async Task BR016_BR017_BR018_Clone_copies_sessions_schedule_and_rows()
    {
        var admin = await factory.AdminClientAsync();
        var hackSquat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"), "Đùi trước");
        var legCurl = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Leg Curl"), "Đùi sau");
        var source = await SourceWithSessionsAsync(admin, hackSquat.Id, legCurl.Id);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        var sourceSessions = source.Sessions.OrderBy(s => s.Position).ToList();
        var cloneSessions = clone.Sessions.OrderBy(s => s.Position).ToList();
        Assert.Equal(new[] { "Push", "Legs", "Upper" }, cloneSessions.Select(s => s.Name));
        Assert.Equal(sourceSessions.Select(SessionShape), cloneSessions.Select(SessionShape));
        Assert.Equal(new int?[] { 0, 4, null }, cloneSessions.Select(s => s.Weekday));
        Assert.Equal(Rows(source, "Legs").Select(RowShape), Rows(clone, "Legs").Select(RowShape));
        Assert.Equal(("6-8", "1-2", 150, "Chân hẹp"),
            (Rows(clone, "Legs")[0].Reps, Rows(clone, "Legs")[0].Rir, Rows(clone, "Legs")[0].RestSeconds, Rows(clone, "Legs")[0].Note));
        Assert.Empty(sourceSessions.Select(s => s.Id).Intersect(cloneSessions.Select(s => s.Id)));
        Assert.Empty(Rows(source, "Legs").Select(r => r.Id).Intersect(Rows(clone, "Legs").Select(r => r.Id)));
        Assert.Equivalent(clone, await PhaseRequests.GetAsync(admin, clone.Id), strict: true);
    }

    // @BR-f05c-nhan-ban-phase-018: bài lặp hai lần trong buổi → chép cả hai dòng với liều riêng
    [Fact]
    public async Task BR018_Clone_copies_a_repeated_exercise_twice()
    {
        var admin = await factory.AdminClientAsync();
        var squat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Squat"), "Đùi trước");
        var source = await SessionExerciseRequests.SaveOkAsync(admin, await SourceAsync(admin),
        [
            SessionExerciseRequests.Legs(
                SessionExerciseRequests.Row(squat.Id, 3, "5-6", "1-2", rest: 180),
                SessionExerciseRequests.Row(squat.Id, 2, "12-15", "2-3", rest: 90)),
        ]);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        var rows = Rows(clone, "Legs");
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(squat.Id, r.ExerciseId));
        Assert.Equal(new[] { (3, "5-6", "1-2", 180), (2, "12-15", "2-3", 90) }, rows.Select(r => (r.Sets, r.Reps, r.Rir, r.RestSeconds)));
    }

    // @BR-f05c-nhan-ban-phase-019 @ADR-f05c-nhan-ban-phase-001: bài đã sửa tên/link video trong thư viện và bài đang ẩn → bản giữ
    // bản chụp cũ của nguồn (tên, nhóm cơ, dụng cụ, link video), không lấy lại từ thư viện, không bị từ chối vì bài ẩn (OQ-06)
    [Fact]
    public async Task BR019_Clone_keeps_old_snapshots_of_edited_and_hidden_exercises()
    {
        var admin = await factory.AdminClientAsync();
        var oldVideo = $"https://www.youtube.com/watch?v={Guid.NewGuid():N}";
        var hackSquat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"), "Đùi trước",
            change: c => c with { VideoUrl = oldVideo });
        var sissy = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Sissy Squat"), "Đùi trước");
        var source = await SourceWithSessionsAsync(admin, hackSquat.Id, sissy.Id);
        var renamed = await ExerciseRequests.UpdateAsync(admin, hackSquat,
            c => c with { Name = ExerciseRequests.UniqueName("Hack Squat máy"), VideoUrl = "https://www.youtube.com/watch?v=moi" });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{ExerciseRequests.Url}/{sissy.Id}/hide", null)).StatusCode);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        var rows = Rows(clone, "Legs");
        Assert.Equal((hackSquat.Name, oldVideo), (rows[0].Name, rows[0].VideoUrl));
        Assert.Equal(sissy.Id, rows[1].ExerciseId);
        Assert.Equal(sissy.Name, rows[1].Name);
        Assert.Equal(Rows(source, "Legs").Select(r => (r.Name, r.MuscleGroup, r.Equipment, r.VideoUrl)),
            rows.Select(r => (r.Name, r.MuscleGroup, r.Equipment, r.VideoUrl)));
    }

    // @BR-f05c-nhan-ban-phase-027: PUT bản A (Hack Squat 4 sets) → nguồn và bản B vẫn 3 sets
    [Fact]
    public async Task BR027_Saving_one_clone_changes_neither_the_source_nor_another_clone()
    {
        var admin = await factory.AdminClientAsync();
        var hackSquat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"), "Đùi trước");
        var legCurl = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Leg Curl"), "Đùi sau");
        var source = await SourceWithSessionsAsync(admin, hackSquat.Id, legCurl.Id);
        var cloneA = await PhaseCloneRequests.CloneOkAsync(admin, (await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân")).Id,
            source.Id, Start);
        var cloneB = await PhaseCloneRequests.CloneOkAsync(admin, (await StudentRequests.CreateAsync(admin, "Lê Minh Khoa")).Id,
            source.Id, Start);

        var drafts = SessionExerciseRequests.Drafts(cloneA)
            .Select(s => s with { Exercises = s.Exercises.Select(e => e.ExerciseId == hackSquat.Id ? e with { Sets = 4 } : e).ToList() })
            .ToList();
        var savedA = await SessionExerciseRequests.SaveOkAsync(admin, cloneA, drafts);

        Assert.Equal(4, Rows(savedA, "Legs")[0].Sets);
        Assert.Equal(3, Rows(await PhaseRequests.GetAsync(admin, source.Id), "Legs")[0].Sets);
        Assert.Equal(3, Rows(await PhaseRequests.GetAsync(admin, cloneB.Id), "Legs")[0].Sets);
        Assert.Equivalent(source, await PhaseRequests.GetAsync(admin, source.Id), strict: true);
    }

    // @BR-f05c-nhan-ban-phase-029 @ADR-f05c-nhan-ban-phase-007 (hồi quy PhaseExerciseUsage, không đổi code): bài còn trong bản
    // nhân bản Nháp không xoá được dù nguồn đã xoá (409 exercise.in_use); xoá cả nguồn và bản thì xoá được
    [Fact]
    public async Task BR029_Exercise_in_a_clone_cannot_be_deleted_until_both_phases_are_gone()
    {
        var admin = await factory.AdminClientAsync();
        var hackSquat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"), "Đùi trước");
        var legCurl = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Leg Curl"), "Đùi sau");
        var source = await SourceWithSessionsAsync(admin, hackSquat.Id, legCurl.Id);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(source.Id))).StatusCode);
        var blocked = await admin.DeleteAsync($"{ExerciseRequests.Url}/{hackSquat.Id}");
        await PhaseRequests.AssertProblemAsync(blocked, HttpStatusCode.Conflict, "exercise.in_use");
        Assert.Equal("Bài đang có trong giáo án, chỉ ẩn được.", await PhaseRequests.TitleAsync(blocked));
        Assert.Equal(hackSquat.Id, (await ExerciseRequests.GetAsync(admin, hackSquat.Id)).Id);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(clone.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{ExerciseRequests.Url}/{hackSquat.Id}")).StatusCode);
    }
```

- [ ] **Step 4: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~PhaseCloneApiTests"`
Expected: FAIL — 5 test mới fail vì bản nhân bản chưa có buổi (`BR016_BR017_BR018_…`: `Collections differ`; `BR018_Clone_copies_a_repeated_exercise_twice`, `BR019_…`, `BR027_…`: `Sequence contains no matching element`; `BR029_…`: `Expected: Conflict Actual: NoContent` — bản chưa có bài nên xoá được bài); 16 test của Task 1 vẫn Passed.

- [ ] **Step 5: Viết `PhaseSession.CopyOf`, `SessionExercise.CopyOf`, chép buổi trong `CloneTo`**

`backend/src/Coaching.Domain/Plans/SessionExercise.cs` — thêm ngay trước `CleanNote`:
```csharp
    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-018 @BR-f05c-nhan-ban-phase-019: chép một dòng bài sang bản nhân bản —
    /// Id mới; giữ bài gốc, bản chụp (KHÔNG chụp lại từ thư viện, bài đang ẩn vẫn giữ), liều, ghi chú, vị trí. Không kiểm lại.
    /// @ADR-f05c-nhan-ban-phase-007 @BR-f05c-nhan-ban-phase-029: giữ ExerciseId nên PhaseExerciseUsage (UsesExerciseAsync) thấy bài
    /// trong bản nhân bản Nháp như mọi phase khác — bài không xoá được khỏi thư viện, không cần đổi code đếm "đang dùng".
    /// </summary>
    internal static SessionExercise CopyOf(SessionExercise source) => new(Guid.CreateVersion7())
    {
        Position = source.Position,
        ExerciseId = source.ExerciseId,
        Snapshot = source.Snapshot,
        Dose = source.Dose,
        Note = source.Note,
    };
```

`backend/src/Coaching.Domain/Plans/PhaseSession.cs` — thêm ngay sau `internal static PhaseSession New() => …;`:
```csharp
    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-001: chép một buổi sang bản nhân bản — Id mới, không đi qua Check/Apply (nguồn đã hợp lệ).
    /// @BR-f05c-nhan-ban-phase-016: tên, kiểu, nhóm cơ chính, thời lượng, ghi chú, vị trí. @BR-f05c-nhan-ban-phase-017: thứ trong
    /// lịch tuần mẫu (null = chưa xếp vẫn null). @BR-f05c-nhan-ban-phase-018: mọi dòng bài theo thứ tự, kể cả bài lặp.
    /// @BR-f05c-nhan-ban-phase-027: đối tượng buổi/dòng mới hoàn toàn — sửa bản không chạm nguồn hay bản khác.
    /// </summary>
    internal static PhaseSession CopyOf(PhaseSession source)
    {
        var copy = new PhaseSession(Guid.CreateVersion7())
        {
            Position = source.Position,
            Name = source.Name,
            Type = source.Type,
            MuscleGroups = source.MuscleGroups,
            DurationMinutes = source.DurationMinutes,
            Note = source.Note,
            Weekday = source.Weekday,
        };
        copy._exercises.AddRange(source._exercises.OrderBy(e => e.Position).Select(SessionExercise.CopyOf));
        return copy;
    }
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — trong `CloneTo` (Task 1), thay
```csharp
        var clone = CreateDraft(programId, coachId, studentId,
            new PhaseInfo(Name, startDate, Weeks, SessionsPerWeek, Goal, ScheduleNote));

        return clone;
```
bằng
```csharp
        var clone = CreateDraft(programId, coachId, studentId,
            new PhaseInfo(Name, startDate, Weeks, SessionsPerWeek, Goal, ScheduleNote));

        // @BR-f05c-nhan-ban-phase-016 @BR-f05c-nhan-ban-phase-017 @BR-f05c-nhan-ban-phase-018 @BR-f05c-nhan-ban-phase-019: chép
        // thẳng buổi + bài (Id mới, giữ bản chụp) — không qua ReplaceSessions nên bài đang ẩn/đã sửa trong thư viện vẫn giữ (OQ-06)
        clone._sessions.AddRange(_sessions.OrderBy(s => s.Position).Select(PhaseSession.CopyOf));

        return clone;
```

- [ ] **Step 6: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~PhaseCloneTests|FullyQualifiedName~PhaseSessionTests|FullyQualifiedName~SessionExerciseTests"` rồi `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~PhaseCloneApiTests|FullyQualifiedName~ExerciseInUseTests"`
Expected: PASS — Domain: 15 test `PhaseCloneTests` Passed, `PhaseSessionTests`/`SessionExerciseTests` vẫn Passed; integration: 21 test `PhaseCloneApiTests` Passed, `ExerciseInUseTests` vẫn Passed (ADR-007: không đổi `PhaseExerciseUsage`).

- [ ] **Step 7: Mở rộng `PhaseCloneApi` (buổi của bản, xoá nguồn)**

`backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs` — thêm vào lớp `PhaseCloneApi` (sau `TrySaveCloneAsync`):
```csharp
    /// <summary>Buổi <paramref name="sessionName"/> trong bản nhân bản gần nhất của <paramref name="targetStudent"/>.</summary>
    public async Task<PhaseSessionDto> CloneSessionAsync(string targetStudent, string sessionName) =>
        Assert.Single((await CloneOfAsync(targetStudent)).Sessions, s => s.Name == sessionName);

    /// <summary>
    /// DELETE phase nguồn <paramref name="sourcePhase"/> (Nháp), Assert 204. Ghi ctx.LastResponse. Id cũ vẫn ở PhaseApi.Ids (GET → 404).
    /// </summary>
    public async Task DeleteSourceAsync(string sourcePhase)
    {
        var id = await SourceIdAsync(sourcePhase);
        var response = await ctx.SendJsonAsync(HttpMethod.Delete, $"{PhaseApi.Url}/{id}", null, students.AdminToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>DELETE mọi bản nhân bản của scenario (Nháp), Assert 204.</summary>
    public async Task DeleteClonesAsync()
    {
        foreach (var id in Clones.Values.Distinct().ToList())
        {
            var response = await ctx.SendJsonAsync(HttpMethod.Delete, $"{PhaseApi.Url}/{id}", null, students.AdminToken);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
    }
```

- [ ] **Step 8: Bind step BR-016…019, 027, 029 (Reqnroll)**

`backend/tests/Coaching.Acceptance/Steps/PhaseCloneSessionSteps.cs`:
```csharp
using System.Net;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>Nhân bản phase — buổi, lịch tuần mẫu, bài + liều, bản chụp bài, độc lập, bài đang dùng (F05c Task 2).</summary>
[Binding]
public sealed class PhaseCloneSessionSteps(
    AcceptanceContext ctx,
    StudentApi students,
    PhaseApi phases,
    PhaseCloneApi clones,
    PlanExerciseApi plans,
    ExerciseApi exercises,
    PhaseSessionApi sessions)
{
    private const string Q = @"""([^""]*)""";
    private const string Day = "(" + PlanText.WeekdayPattern + ")";
    private const string Dosed = Q + @" (\d+) sets (\S+) reps RIR (\S+) nghỉ (\d+) giây ghi chú " + Q + ", rồi " + Q + @" (\d+) sets (\S+) reps";

    /// <summary>BR-f05c-nhan-ban-phase-018: hai liều khác nhau của cùng một bài (Sets, Reps, RIR, nghỉ).</summary>
    private static readonly (int Sets, string Reps, string Rir, int Rest)[] TwoDoses = [(3, "5-6", "1-2", 180), (2, "12-15", "2-3", 90)];

    private (string Student, int Sets)? _edited;

    /// <summary>"6–8" trong living doc → mã "6-8" của API.</summary>
    private static string Code(string text) => text.Replace('–', '-');

    private void AssertCloned() => Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);

    /// <summary>Phase nguồn (16/11/2026, 4 tuần, 4 buổi) qua PhaseApi — có trong PhaseApi.Ids, là "phase đó" — rồi lưu buổi.</summary>
    private async Task SourceAsync(string student, string phase, IReadOnlyList<SessionDraft> drafts)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student, PhaseApi.Command(phase));
        var response = await phases.TrySaveAsync(phase, c => c with { Sessions = drafts });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private async Task<IReadOnlyList<SessionExerciseDto>> CloneRowsAsync(string student, string session) =>
        PlanExerciseApi.Ordered(await clones.CloneSessionAsync(student, session));

    // ---- BR-016 ----

    // @BR-f05c-nhan-ban-phase-016: "Push" (PUSH), … — nhóm cơ "Nhóm cơ {tên}", thời lượng 45/60/75 xoay vòng, ghi chú "Ghi chú {tên}"
    [Given("^học viên " + Q + " có phase nháp " + Q
        + " với các buổi (.+) theo thứ tự đó, mỗi buổi có nhóm cơ chính, thời lượng dự kiến và ghi chú$")]
    public Task DraftWithSessions(string student, string phase, string list)
    {
        int[] durations = [45, 60, 75];
        var drafts = Regex.Matches(list, @"""([^""]+)"" \(([^)]+)\)")
            .Select((m, i) => new SessionDraft(null, m.Groups[1].Value, m.Groups[2].Value, $"Nhóm cơ {m.Groups[1].Value}",
                durations[i % durations.Length], $"Ghi chú {m.Groups[1].Value}", null, []))
            .ToList();
        Assert.NotEmpty(drafts);
        return SourceAsync(student, phase, drafts);
    }

    // @BR-f05c-nhan-ban-phase-016: đủ buổi, đúng thứ tự, cùng kiểu, nhóm cơ, thời lượng, ghi chú với nguồn
    [Then("^phase nháp của học viên " + Q + @" có (\d+) buổi (.+) theo thứ tự đó với cùng kiểu buổi, nhóm cơ chính, thời lượng dự kiến và ghi chú$")]
    public async Task CloneHasSessions(string student, int count, string list)
    {
        AssertCloned();
        var clone = PhaseSessionApi.Ordered(await clones.CloneOfAsync(student));
        var source = PhaseSessionApi.Ordered(await phases.GetAsync(phases.Phase));
        Assert.Equal(count, clone.Count);
        Assert.Equal(StepText.Quoted(list), clone.Select(s => s.Name));
        Assert.Equal(source.Select(s => (s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note)),
            clone.Select(s => (s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note)));
        Assert.All(clone, s => Assert.NotNull(s.Note));
    }

    // ---- BR-017 ----

    // @BR-f05c-nhan-ban-phase-017: "Push" thứ Hai, "Pull" thứ Ba, "Legs" thứ Sáu và "Upper" chưa xếp ngày
    [Given("^học viên " + Q + " có phase nháp " + Q + " với (.+) và " + Q + " chưa xếp ngày$")]
    public Task DraftWithSchedule(string student, string phase, string scheduled, string unscheduled)
    {
        var drafts = Regex.Matches(scheduled, @"""([^""]+)"" " + Day)
            .Select(m => PhaseSessionApi.NewSession(m.Groups[1].Value, PlanText.Weekday(m.Groups[2].Value)))
            .Append(PhaseSessionApi.NewSession(unscheduled))
            .ToList();
        Assert.True(drafts.Count > 1, $"Không đọc được lịch tuần \"{scheduled}\".");
        return SourceAsync(student, phase, drafts);
    }

    // @BR-f05c-nhan-ban-phase-017
    [Then("^lịch tuần của phase nháp của học viên " + Q + " có (.+) và " + Q + " chưa xếp ngày$")]
    public async Task CloneHasSchedule(string student, string scheduled, string unscheduled)
    {
        AssertCloned();
        var clone = await clones.CloneOfAsync(student);
        var expected = Regex.Matches(scheduled, @"""([^""]+)"" " + Day).ToList();
        Assert.NotEmpty(expected);
        foreach (var m in expected)
            Assert.Equal(PlanText.Weekday(m.Groups[2].Value), clone.Sessions.Single(s => s.Name == m.Groups[1].Value).Weekday);
        Assert.Null(clone.Sessions.Single(s => s.Name == unscheduled).Weekday);
        Assert.Equal(expected.Count + 1, clone.Sessions.Count);
    }

    // ---- BR-018 ----

    // @BR-f05c-nhan-ban-phase-018: hai bài theo thứ tự, bài đầu đủ liều + ghi chú, bài sau Sets + Reps (phần còn lại mặc định)
    [Given("^học viên " + Q + " có phase nháp " + Q + " với buổi " + Q + " gồm " + Dosed + "$")]
    public async Task DraftWithDosedRows(string student, string phase, string session, string first, int sets1, string reps1,
        string rir1, int rest1, string note1, string second, int sets2, string reps2)
    {
        var firstId = await plans.EnsureExerciseAsync(first);
        var secondId = await plans.EnsureExerciseAsync(second);
        await SourceAsync(student, phase,
        [
            PlanExerciseApi.NewSession(session,
                PlanExerciseApi.NewRow(firstId, sets1, Code(reps1), Code(rir1), rest1) with { Note = note1 },
                PlanExerciseApi.NewRow(secondId, sets2, Code(reps2))),
        ]);
    }

    // @BR-f05c-nhan-ban-phase-018: cùng bài, cùng thứ tự, cùng liều + ghi chú (so cả với dòng của nguồn)
    [Then("^buổi " + Q + " của phase nháp của học viên " + Q + " có " + Dosed + "$")]
    public async Task CloneHasDosedRows(string session, string student, string first, int sets1, string reps1, string rir1,
        int rest1, string note1, string second, int sets2, string reps2)
    {
        AssertCloned();
        var rows = await CloneRowsAsync(student, session);
        Assert.Equal(2, rows.Count);
        Assert.Equal((first, sets1, Code(reps1), Code(rir1), rest1, note1),
            (rows[0].Name, rows[0].Sets, rows[0].Reps, rows[0].Rir, rows[0].RestSeconds, rows[0].Note));
        Assert.Equal((second, sets2, Code(reps2)), (rows[1].Name, rows[1].Sets, rows[1].Reps));
        var source = PlanExerciseApi.Rows(await phases.GetAsync(phases.Phase), session);
        Assert.Equal(source.Select(r => (r.Position, r.ExerciseId, r.Sets, r.Reps, r.Rir, r.Rpe, r.RestSeconds, r.Note)),
            rows.Select(r => (r.Position, r.ExerciseId, r.Sets, r.Reps, r.Rir, r.Rpe, r.RestSeconds, r.Note)));
    }

    // @BR-f05c-nhan-ban-phase-018: cùng bài hai dòng, liều khác nhau (TwoDoses)
    [Given("^học viên " + Q + " có phase nháp " + Q + " với buổi " + Q + " có bài " + Q + " hai lần với liều khác nhau$")]
    public async Task DraftWithRepeatedExercise(string student, string phase, string session, string exercise)
    {
        var id = await plans.EnsureExerciseAsync(exercise);
        await SourceAsync(student, phase,
        [
            PlanExerciseApi.NewSession(session,
                [.. TwoDoses.Select(d => PlanExerciseApi.NewRow(id, d.Sets, d.Reps, d.Rir, d.Rest))]),
        ]);
    }

    // @BR-f05c-nhan-ban-phase-018
    [Then("^buổi " + Q + " của phase nháp của học viên " + Q + " có bài " + Q + " hai lần với đúng hai liều đó$")]
    public async Task CloneHasRepeatedExercise(string session, string student, string exercise)
    {
        AssertCloned();
        var rows = (await CloneRowsAsync(student, session)).Where(r => r.Name == exercise).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(TwoDoses, rows.Select(r => (r.Sets, r.Reps, r.Rir, r.RestSeconds)));
    }
```

```csharp
    // ---- BR-019 ----

    // @BR-f05c-nhan-ban-phase-019: thư viện đổi tên + link video SAU khi bài đã vào phase nguồn
    [Given("^sau đó coach đã sửa bài " + Q + " trong thư viện thành tên " + Q + " với link video mới$")]
    public async Task LibraryEdited(string name, string newName)
    {
        var response = await exercises.TryUpdateAsync(name,
            c => c with { Name = newName, VideoUrl = $"https://www.youtube.com/watch?v={Guid.NewGuid():N}" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05c-nhan-ban-phase-019 (OQ-06): bài trong phase nguồn bị ẩn trước khi nhân bản
    [Given("^bài " + Q + " đang ẩn trong thư viện$")]
    public async Task LibraryHidden(string name) =>
        Assert.Equal(HttpStatusCode.OK, (await exercises.TryHideAsync(name)).StatusCode);

    // @BR-f05c-nhan-ban-phase-019: bản chụp cũ (tên, nhóm cơ, dụng cụ, link video lúc thêm), khác bài hiện tại trong thư viện
    [Then("^buổi " + Q + " của phase nháp của học viên " + Q + " có bài " + Q + " với link video cũ$")]
    public async Task CloneKeepsSnapshot(string session, string student, string exercise)
    {
        AssertCloned();
        var row = Assert.Single(await CloneRowsAsync(student, session), r => r.Name == exercise);
        Assert.Equal((plans.Videos[exercise], "Đùi trước", "Machine"), (row.VideoUrl, row.MuscleGroup, row.Equipment));
        var library = await exercises.GetAsync(exercise);   // Ids giữ khoá tên cũ → bài đã đổi tên
        Assert.Equal(library.Id, row.ExerciseId);
        Assert.NotEqual(library.Name, row.Name);
        Assert.NotEqual(library.VideoUrl, row.VideoUrl);
    }

    // @BR-f05c-nhan-ban-phase-019: bài đang ẩn vẫn có trong bản (không bị từ chối, không bị bỏ)
    [Then("^buổi " + Q + " của phase nháp của học viên " + Q + " có bài " + Q + "$")]
    public async Task CloneHasExercise(string session, string student, string exercise)
    {
        AssertCloned();
        Assert.Contains(await CloneRowsAsync(student, session), r => r.Name == exercise && r.ExerciseId == exercises.IdOf(exercise));
    }

    // ---- BR-027 ----

    // @BR-f05c-nhan-ban-phase-027
    [Given("^học viên " + Q + " có phase nháp " + Q + @" với bài " + Q + @" (\d+) sets trong buổi " + Q + "$")]
    public async Task DraftWithSets(string student, string phase, string exercise, int sets, string session)
    {
        var id = await plans.EnsureExerciseAsync(exercise);
        await SourceAsync(student, phase, [PlanExerciseApi.NewSession(session, PlanExerciseApi.NewRow(id, sets))]);
    }

    // @BR-f05c-nhan-ban-phase-027: hai bản nhân bản từ cùng "phase đó"
    [Given("^coach đã nhân bản phase đó cho học viên " + Q + ", rồi nhân bản lần nữa cho học viên " + Q + "$")]
    public async Task ClonedTwice(string first, string second)
    {
        var source = await clones.ThatSourceAsync();
        await clones.CloneOkAsync(source, first);
        await clones.CloneOkAsync(source, second);
    }

    // @BR-f05c-nhan-ban-phase-027: lưu bản của học viên (PUT trọn buổi, giữ Id) với Sets mới cho mọi dòng của bài
    [When("^coach đổi " + Q + " trong bản của học viên " + Q + @" thành (\d+) sets$")]
    public async Task ChangeSetsInClone(string exercise, string student, int sets)
    {
        var drafts = PlanExerciseApi.Drafts(await clones.CloneOfAsync(student), s => PlanExerciseApi.Ordered(s)
            .Select(r => r.Name == exercise ? PlanExerciseApi.Keep(r) with { Sets = sets } : PlanExerciseApi.Keep(r)));
        await clones.TrySaveCloneAsync(student, c => c with { Sessions = drafts });
        _edited = (student, sets);
    }

    // @BR-f05c-nhan-ban-phase-027: bản đã sửa có liều mới; bản khác và nguồn giữ liều cũ
    [Then("^" + Q + " trong bản của học viên " + Q + " và trong phase của học viên " + Q + @" vẫn là (\d+) sets$")]
    public async Task OthersStillHaveSets(string exercise, string otherClone, string owner, int sets)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var (edited, newSets) = _edited ?? throw new InvalidOperationException("Scenario chưa sửa bản nhân bản nào.");
        static int SetsOf(PhaseDetailDto phase, string exercise) =>
            phase.Sessions.SelectMany(s => s.Exercises).Single(e => e.Name == exercise).Sets;

        Assert.Equal(newSets, SetsOf(await clones.CloneOfAsync(edited), exercise));
        Assert.Equal(sets, SetsOf(await clones.CloneOfAsync(otherClone), exercise));
        var source = await phases.GetAsync(phases.Phase);
        Assert.Equal(students.Ids[owner], source.StudentId);
        Assert.Equal(sets, SetsOf(source, exercise));
    }

    // ---- BR-029 ----

    // @BR-f05c-nhan-ban-phase-029 (Task 3 dùng lại cho BR-028): nhân bản "phase đó" rồi xoá nguồn
    [Given("^coach đã nhân bản phase đó cho học viên " + Q + ", rồi xoá phase " + Q + " của học viên " + Q + "$")]
    public async Task ClonedThenSourceDeleted(string target, string phase, string owner)
    {
        var source = await clones.ThatSourceAsync();
        Assert.Equal(phase, source);
        Assert.True(students.Ids.ContainsKey(owner), $"Scenario chưa có học viên \"{owner}\".");
        await clones.CloneOkAsync(source, target);
        await clones.DeleteSourceAsync(phase);
    }

    // @BR-f05c-nhan-ban-phase-029: tiền đề — bài chỉ có ở phase nguồn và bản nhân bản của scenario
    [Given("^đó là hai phase duy nhất có bài " + Q + "$")]
    public async Task OnlyTwoPhasesWith(string exercise)
    {
        var id = exercises.IdOf(exercise);
        var withExercise = (await sessions.AllAsync())
            .Where(p => p.Sessions.Any(s => s.Exercises.Any(e => e.ExerciseId == id)))
            .Select(p => p.Id)
            .Order();
        var expected = clones.Clones.Values.Append(await clones.SourceIdAsync(await clones.ThatSourceAsync())).Order();
        Assert.Equal(expected, withExercise);
        Assert.Equal(2, withExercise.Count());
    }

    // @BR-f05c-nhan-ban-phase-029: xoá phase nguồn và bản nhân bản (đều Nháp)
    [Given("^coach đã xoá cả hai phase đó$")]
    public async Task BothDeleted()
    {
        await clones.DeleteSourceAsync(await clones.ThatSourceAsync());
        await clones.DeleteClonesAsync();
    }
}
```

> `PhaseSessionApi.AllAsync()` đi qua mọi học viên trong `StudentApi.Ids` (Trần Thu Hà, Phạm Hoàng Quân) và GET từng phase — chỉ đọc, không ghi `ctx.LastResponse`. "phase đó" của BR-029 (`SessionExerciseSteps` không đặt `PhaseApi.CurrentPhase`) được `ThatSourceAsync` giải thành phase duy nhất không phải bản nhân bản; ở `BothDeleted` phải gọi trước `DeleteClonesAsync`.

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05c-nhan-ban-phase-016|Category=BR-f05c-nhan-ban-phase-017|Category=BR-f05c-nhan-ban-phase-018|Category=BR-f05c-nhan-ban-phase-019|Category=BR-f05c-nhan-ban-phase-027|Category=BR-f05c-nhan-ban-phase-029|Category=BR-f05a-phase-buoi-tap-032|Category=BR-f05a-phase-buoi-tap-033)&Category!=web&Category!=manual"`
Expected: `Failed: 0` — 9 scenario F05c Passed (016 ×1, 017 ×1, 018 ×2, 019 ×2, 027 ×1, 029 ×2) và scenario F05a BR-032/033 (dùng chung `SessionExerciseSteps`/`ExerciseInUseSteps`) vẫn Passed; không `Ambiguous step definitions`.

- [ ] **Step 9: Verify tổng**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: build 0 warning; Domain/Application/integration Passed; acceptance: mọi scenario `@api` của F05a/F05b Passed, 23 scenario F05c của Task 1–2 Passed; lỗi `No matching step definition found` ở đúng 18 scenario F05c (BR-001/002/003: 5 pickle; BR-020…025, 028: 12; BR-030 "Thực phẩm chỉ còn trong thực đơn gốc…": 1) và **đúng 1 scenario FAIL do assert, được phép tạm thời**: BR-030 "Thực phẩm còn trong thực đơn bản nhân bản không xoá được" — mọi step của nó đã có binding (F05b `PhaseMenuSteps`/`FoodInMenuSteps` + Given `…, rồi xoá phase …` của task này) nhưng `CloneTo` chưa chép thực đơn nên xoá "Cơm trắng" trả 204 thay vì 409 (`thực phẩm không bị xoá vì đang có trong thực đơn` fail). Task 3 làm nó xanh. Không lỗi nào khác.

- [ ] **Step 10: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/PhaseSession.cs backend/src/Coaching.Domain/Plans/SessionExercise.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseCloneTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs backend/tests/Coaching.Acceptance/Steps/PhaseCloneSessionSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): clone copies sessions, weekly template and exercise rows with their snapshots (BR-f05c-nhan-ban-phase-016..019, 027, 029)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```

---

### Task 3: Chép thực đơn, thực đơn gốc + remap lineage, thực phẩm bổ sung, chỉ tiêu, check-in

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/{Meal,MealItem,OriginalMeal,OriginalMealItem,PhaseSupplement}.cs` (+ `CopyOf`), `backend/src/Coaching.Domain/Plans/Phase.cs` (`CloneTo` chép thực đơn gốc TRƯỚC → bảng ánh xạ Id → thực đơn → thực phẩm bổ sung → `Targets` → `CheckInMetrics`).
- Test: extend `backend/tests/Coaching.Domain.Tests/Plans/PhaseCloneTests.cs` (+ test "so trọn mọi thuộc tính public" nguồn ↔ bản), `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs`, `backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs`; Create `backend/tests/Coaching.Acceptance/Steps/PhaseCloneMenuSteps.cs`.
- Không đổi: `PhaseFoodUsage`, `PhaseRepository.UsesFoodAsync`, `MenuComparison` (ADR-007, ADR-002 — cờ khác gốc tự tính lại).

**Interfaces:**
- Consumes: Task 1 `Phase.CloneTo`, `PhaseCloneApi`; Task 2 `PhaseCloneApi.DeleteSourceAsync`, Given `coach đã nhân bản phase đó cho học viên "X", rồi xoá phase "P" của học viên "C"`; F05b `Meal` (Position, Name, Time `MealTime?`, OriginalMealId, Items), `MealItem` (Position, FoodId, Snapshot `FoodSnapshot` — thuộc tính private, Quantity `FoodQuantity`, OriginalItemId), `OriginalMeal` (Position, Name, StartTime/EndTime, Items), `OriginalMealItem` (bản chụp private), `PhaseSupplement` (Position, Name, Dose, Group, Timing), `ActivityTargets`, `CheckInMetric`, `MenuComparison`, `MenuDto`/`MealDto`/`MealItemDto.DiffersFromOriginal`, `SupplementDto`, `TargetsDto`, `CheckInMetricDto`; acceptance `MenuApi` (`EnsureFoodAsync`, `SaveMenuAsync`, `TrySaveMenuAsync`, `PinAsync`, `SaveSupplementsAsync`, `ToCommands`), `MenuText`, `TargetText`, `FoodApi`, `PhaseMenuSteps`/`PhaseOriginalMenuSteps`/`PhaseTargetSteps`/`FoodInMenuSteps` (step dùng lại ở Binding §Steps).
- Produces:
  ```csharp
  // Domain — @ADR-f05c-nhan-ban-phase-002 (remap lineage), @ADR-f05c-nhan-ban-phase-001 (CopyOf)
  internal static OriginalMeal CopyOf(OriginalMeal source, IDictionary<Guid, Guid> idMap);  // overload mới (CopyOf(Meal) của F05b giữ nguyên);
  //   Id mới; Position, Name, StartTime, EndTime; Items = OriginalMealItem.CopyOf(item) theo thứ tự; ghi idMap[source.Id] = copy.Id và idMap[item.Id] = itemCopy.Id
  internal static OriginalMealItem CopyOf(OriginalMealItem source);  // overload mới; Id mới; Position, FoodId, bản chụp (Name, FoodGroup, Unit, Kcal/Carb/Fat/Protein), Quantity
  internal static Meal CopyOf(Meal source, Func<Guid, Guid?> remap);  // Id mới; Position, Name, Time; OriginalMealId = source.OriginalMealId is { } o ? remap(o) : null; Items = MealItem.CopyOf(i, remap)
  internal static MealItem CopyOf(MealItem source, Func<Guid, Guid?> remap); // Id mới; Position, FoodId, Snapshot, Quantity; OriginalItemId = remap(old) (không có trong bảng → null)
  internal static PhaseSupplement CopyOf(PhaseSupplement source);     // Id mới; Position, Name, Dose, Group, Timing
  // Phase.CloneTo (thêm, sau buổi của Task 2):
  //   var idMap = new Dictionary<Guid, Guid>(); clone._originalMeals.AddRange(_originalMeals.Select(m => OriginalMeal.CopyOf(m, idMap)));
  //   Func<Guid, Guid?> remap = id => idMap.TryGetValue(id, out var n) ? n : null;
  //   clone._meals.AddRange(_meals.Select(m => Meal.CopyOf(m, remap))); clone._supplements.AddRange(_supplements.Select(PhaseSupplement.CopyOf));
  //   clone.Targets = Targets; clone.CheckInMetrics = CheckInMetrics;   // gán thẳng, kể cả tập rỗng (không nhận mặc định của CreateDraft)

  // Acceptance support (PhaseCloneApi, Task 3 thêm)
  public Task<MealDto> CloneMealAsync(string targetStudent, string mealName);
  ```

**Owns:** `@BR-f05c-nhan-ban-phase-020`, `@BR-f05c-nhan-ban-phase-021`, `@BR-f05c-nhan-ban-phase-022`, `@BR-f05c-nhan-ban-phase-023`, `@BR-f05c-nhan-ban-phase-024`, `@BR-f05c-nhan-ban-phase-025`, `@BR-f05c-nhan-ban-phase-028`, `@BR-f05c-nhan-ban-phase-030` | `@ADR-f05c-nhan-ban-phase-002`
Covers NFR: —

**Lệch / Giả định (ghi rõ cho reviewer):**
- `CopyOf` của task này đọc thẳng cột private của dòng nguồn (cùng class nên C# cho phép) — KHÔNG đi qua `Meal.Check`/`MealItem.Check`/`PhaseSupplement.Create`/`ReplaceMenu`: không gọi thư viện, không kiểm lại (nguồn đã hợp lệ lúc lưu), thực phẩm đang ẩn vẫn chép được (BR-021, OQ-06).
- `FoodQuantity`, `ActivityTargets` là record bất biến map bằng EF `ComplexProperty` → gán lại cùng instance cho bản nhân bản là an toàn (F05b đã dùng chung `ActivityTargets.Empty` cho mọi phase).
- Lineage hỏng ở nguồn (bữa/món trỏ Id gốc không còn) không dựng được qua API Domain (`ReplaceMenu` → `LinkToOriginal` luôn làm sạch); `remap` trả `null` cho Id lạ — phủ bằng đọc code + test "lineage của bản trỏ vào gốc của bản", không có test riêng.
- `PhaseCloneTests` do Task 1 tạo (Task 2 mở rộng): task này chỉ THÊM member vào cuối class, tên helper có tiền tố `Menu…` để không trùng helper của Task 1/2. Test reflection "so mọi thuộc tính public" đặt ở task này (task cuối chạm `CloneTo`), dựng nguồn có đủ buổi + bài để phủ luôn phần của Task 2.
- `PhaseCloneMenuSteps` đọc bản nhân bản bằng `PhaseCloneApi.CloneOfAsync` / `Clones` (Task 1) — KHÔNG dùng `PhaseApi.GetAsync(tên)` (nguồn và bản cùng tên phase). Then BR-028 "xoá phase nguồn" so với bản đọc ngay TRƯỚC khi xoá (step When lưu lại), không so với nguồn.
- Given BR-022/023 "đã chốt thực đơn gốc" (không nêu món) dựng thực đơn cố định: "Bữa sáng" 07:00–08:00 = "Trứng gà" 2 quả + "Hạnh nhân" 20 gram; "Bữa trưa" = "Ức gà" 200 gram + "Cơm trắng" 250 gram; rồi chốt. Step BR-023 "đổi Ức gà sang Cá trắng" giữ Id + lineage của món (chỉ đổi `FoodId`) như web làm → món "Cá trắng" khác gốc; "Bữa sáng" thiếu "Hạnh nhân" → bữa khác gốc; "Bữa trưa" không khác gốc (món đổi thực phẩm vẫn nhận món gốc qua lineage → không còn món gốc chưa nhận; đã đọc `MenuComparison` bước (1)/(4)) — khớp câu Then "chỉ món Cá trắng và bữa Bữa sáng". Step Then còn so cờ của bản với cờ của nguồn (theo vị trí) để chốt "đúng như nguồn".
- Then BR-022 "giống hệt" so `OriginalMenu` của bản với nguồn sau khi bỏ Id (bữa: Position, Name, giờ, Totals; món: Position, FoodId, Name, Group, Unit, Quantity, Per, Amounts).

Ghi chú bind step (regex neo `^…$`; `Q = @"""([^""]*)"""`; `Amount = @"([\d,]+) (" + MenuText.UnitPattern + ")"` — 2 nhóm bắt (số, đơn vị) như `PhaseMenuSteps`):

| Step trong living doc | Binding |
|---|---|
| `coach nhân bản phase "…" của học viên "…" cho học viên "…", bắt đầu dd/MM/yyyy`, `coach đã nhân bản phase đó cho học viên "…"` | Task 1 `PhaseCloneSteps` |
| `coach đã nhân bản phase đó cho học viên "…", rồi xoá phase "…" của học viên "…"` | Task 2 `PhaseCloneSessionSteps` |
| `học viên "…" có phase nháp "…" chưa có thực đơn`, `… với món "F" N gram trong bữa "M"` | F05b `PhaseMenuSteps` |
| `học viên "…" có phase nháp "…" chưa chốt thực đơn gốc`, `… đã chốt thực đơn gốc có món "F" N gram` | F05b `PhaseOriginalMenuSteps` |
| `học viên "…" có phase nháp "…"` | F05a `PhaseSteps` |
| `coach xoá thực phẩm "…" khỏi thư viện`, `thực phẩm không bị xoá vì đang có trong thực đơn`, `coach được gợi ý ẩn thực phẩm đó` | F05b `FoodInMenuSteps` |
| `học viên Q có phase nháp Q với thực đơn N bữa, trong đó Q ăn từ HH:mm đến HH:mm gồm Q Amount rồi Q Amount` | **mới** `DraftWithMenu` |
| `học viên Q có phase nháp Q với món Q Amount tính theo Protein N` | **mới** `DraftWithProtein` |
| `sau đó coach đã sửa Protein của Q trong thư viện thành N` | **mới** `EditProtein` |
| `thực phẩm Q đang ẩn trong thư viện` | **mới** `FoodHidden` |
| `học viên Q có phase nháp Q đã chốt thực đơn gốc` | **mới** `DraftPinned` |
| `sau khi chốt, coach đã đổi Q sang Q và bỏ Q khỏi Q` | **mới** `SwapAndDrop` |
| `học viên Q có phase nháp Q với thực phẩm bổ sung Q liều Q nhóm Q dùng Q, rồi Q nhóm Q` | **mới** `DraftWithSupplements` |
| `học viên Q có phase nháp Q với chỉ tiêu bước …, ngủ từ N giờ, cân nặng Q và chỉ số check-in Q, Q` | **mới** `DraftWithTargets` |
| `học viên Q có phase nháp Q không chọn chỉ số check-in nào` | **mới** `DraftWithoutMetrics` |
| `học viên Q có phase nháp Q với món Q Amount` | **mới** `DraftWithItem` |
| `coach đã xoá phase Q của học viên Q và bỏ món Q khỏi thực đơn của bản nhân bản` | **mới** `DeleteSourceAndDropFromClone` |
| `coach đổi món Q trong phase của học viên Q sang Q` | **mới** `SwapInSource` |
| `coach xoá phase Q của học viên Q` | **mới** `DeleteSource` |
| `thực đơn phase nháp của học viên Q có N bữa theo cùng thứ tự, trong đó Q ăn từ … gồm Q Amount rồi Q Amount` | **mới** `CloneMenuIs` |
| `thực đơn phase nháp của học viên Q chưa có bữa nào` | **mới** `CloneMenuEmpty` |
| `món Q trong phase nháp của học viên Q tính theo Protein N` | **mới** `CloneItemProtein` |
| `tổng kcal, Carb, Fat, Protein của ngày bằng đúng của phase nguồn` | **mới** `CloneTotalsEqualSource` |
| `bữa Q của phase nháp của học viên Q có món Q Amount` | **mới** `CloneMealHasItem` |
| `thực đơn gốc của phase nháp của học viên Q giống hệt thực đơn gốc của phase Q của học viên Q` | **mới** `CloneOriginalEqualsSource` |
| `phase nháp của học viên Q chưa có thực đơn gốc` | **mới** `CloneHasNoOriginal` |
| `trong phase nháp của học viên Q chỉ món Q và bữa Q được đánh dấu khác gốc` | **mới** `CloneDiffFlags` |
| `phase nháp của học viên Q có thực phẩm bổ sung Q liều Q nhóm Q dùng Q, rồi Q nhóm Q` | **mới** `CloneSupplements` |
| `phase nháp của học viên Q có chỉ tiêu bước …, ngủ từ N giờ, cân nặng Q và chỉ số check-in Q, Q` | **mới** `CloneTargets` |
| `phase nháp của học viên Q không có chỉ số check-in nào` | **mới** `CloneNoMetrics` |
| `bản của học viên Q vẫn có món Q Amount` | **mới** `CloneStillHasItem` |
| `học viên Q vẫn có phase nháp Q với đủ nội dung đã nhân bản` | **mới** `CloneIntactAfterSourceDeleted` |

- [ ] **Step 1: Viết Domain test chép thực đơn, thực đơn gốc (RED)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseCloneTests.cs` — thêm `using System.Reflection;` và `using Coaching.Domain.Foods;` vào đầu file (nếu Task 1/2 chưa có), rồi THÊM các member sau vào cuối class `PhaseCloneTests`:
```csharp
    // ===== Task 3: thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu, check-in =====

    private static readonly Guid MenuUcGa = Guid.NewGuid();
    private static readonly Guid MenuCaTrang = Guid.NewGuid();
    private static readonly Guid MenuComTrang = Guid.NewGuid();
    private static readonly Guid MenuHanhNhan = Guid.NewGuid();
    private static readonly Guid MenuTrungGa = Guid.NewGuid();
    private static readonly Guid MenuMuoi = Guid.NewGuid();
    private static readonly Guid MenuHackSquat = Guid.NewGuid();
    private static readonly DateOnly MenuCloneStart = new(2026, 12, 8);

    // Thư viện giả của từng test (xUnit tạo instance mới mỗi test): sửa/ẩn thực phẩm = đổi/xoá khỏi từ điển
    private readonly Dictionary<Guid, FoodSnapshot> _menuLibrary = new()
    {
        [MenuUcGa] = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(120m, 0m, 2.6m, 22.5m)),
        [MenuCaTrang] = new("Cá trắng", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(90m, 0m, 1m, 19.6m)),
        [MenuComTrang] = new("Cơm trắng", FoodGroup.Carb, FoodUnit.Gram, new FoodNutrition(130m, 28.7m, 0.3m, 2.7m)),
        [MenuHanhNhan] = new("Hạnh nhân", FoodGroup.Fat, FoodUnit.Gram, new FoodNutrition(579m, 21.6m, 49.9m, 21.2m)),
        [MenuTrungGa] = new("Trứng gà", FoodGroup.Protein, FoodUnit.Piece, new FoodNutrition(72m, 0.4m, 4.8m, 6.3m)),
        [MenuMuoi] = new("Muối hồng", FoodGroup.Other, FoodUnit.Gram, null), // không tính macro
    };

    private static Phase MenuSource() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, "Giảm mỡ", "Nghỉ thứ Tư"));

    private static Phase MenuCloneOf(Phase source) =>
        source.CloneTo(Guid.NewGuid(), source.CoachId, Guid.NewGuid(), MenuCloneStart);

    private static MealItemDraft MenuItem(Guid food, decimal quantity) => new(null, null, food, quantity);

    private void MenuSave(Phase phase, params MealDraft[] meals) => phase.ReplaceMenu(meals, _menuLibrary.GetValueOrDefault);

    /// <summary>Thực đơn hiện tại thành bản nháp giữ Id + lineage (như web gửi lại khi "Lưu nháp").</summary>
    private static List<MealDraft> MenuCurrent(Phase phase) => phase.Meals
        .Select(m => new MealDraft(m.Id, m.OriginalMealId, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new MealItemDraft(i.Id, i.OriginalItemId, i.FoodId, i.Quantity.Value)).ToList()))
        .ToList();

    /// <summary>"Về thực đơn gốc" như web: chép bản gốc, bỏ Id hiện tại, mang lineage của bản gốc.</summary>
    private static List<MealDraft> MenuRestore(Phase phase) => phase.OriginalMeals
        .Select(m => new MealDraft(null, m.Id, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new MealItemDraft(null, i.Id, i.FoodId, i.Quantity.Value)).ToList()))
        .ToList();

    /// <summary>Nguồn chuẩn: 2 bữa (bữa sáng có giờ), chốt gốc, rồi đổi Ức gà → Cá trắng (giữ Id + lineage) và bỏ Hạnh nhân khỏi Bữa sáng.</summary>
    private Phase MenuPinnedAndEdited()
    {
        var source = MenuSource();
        MenuSave(source,
            new MealDraft(null, null, "Bữa sáng", new TimeOnly(7, 0), new TimeOnly(8, 0),
                [MenuItem(MenuTrungGa, 2m), MenuItem(MenuHanhNhan, 20m)]),
            new MealDraft(null, null, "Bữa trưa", null, null, [MenuItem(MenuUcGa, 200m), MenuItem(MenuComTrang, 250m)]));
        source.PinOriginalMenu();
        var edited = MenuCurrent(source);
        edited[0] = edited[0] with { Items = [edited[0].Items[0]] };
        edited[1] = edited[1] with { Items = [edited[1].Items[0] with { FoodId = MenuCaTrang }, edited[1].Items[1]] };
        source.ReplaceMenu(edited, _menuLibrary.GetValueOrDefault);
        return source;
    }

    private static string MenuShape(Meal m) =>
        $"{m.Position}|{m.Name}|{m.Time}|" + string.Join(";", m.Items.Select(i => $"{i.Position}:{i.FoodId}:{i.Snapshot}:{i.Quantity.Value}"));

    private static string MenuShape(OriginalMeal m) =>
        $"{m.Position}|{m.Name}|{m.Time}|" + string.Join(";", m.Items.Select(i => $"{i.Position}:{i.FoodId}:{i.Snapshot}:{i.Quantity.Value}"));

    // @BR-f05c-nhan-ban-phase-020: đủ bữa, đúng thứ tự, tên, giờ ăn, món theo thứ tự với lượng; Id mới ở mọi dòng
    [Fact]
    public void BR020_Clone_copies_meals_in_order_with_time_items_and_quantities()
    {
        var source = MenuSource();
        MenuSave(source,
            new MealDraft(null, null, "Bữa sáng", new TimeOnly(7, 0), new TimeOnly(8, 0),
                [MenuItem(MenuTrungGa, 2m), MenuItem(MenuComTrang, 50m)]),
            new MealDraft(null, null, "Bữa trưa", new TimeOnly(12, 0), null, [MenuItem(MenuUcGa, 200m)]),
            new MealDraft(null, null, "Bữa phụ", null, null, []));

        var clone = MenuCloneOf(source);

        Assert.Equal(source.Meals.Select(MenuShape), clone.Meals.Select(MenuShape));
        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa", "Bữa phụ" }, clone.Meals.Select(m => m.Name));
        Assert.Equal(new MealTime(new TimeOnly(7, 0), new TimeOnly(8, 0)), clone.Meals[0].Time);
        Assert.Equal(new MealTime(new TimeOnly(12, 0), null), clone.Meals[1].Time);
        Assert.Null(clone.Meals[2].Time);
        Assert.Empty(clone.Meals[2].Items);
        Assert.Empty(clone.Meals.Select(m => m.Id).Intersect(source.Meals.Select(m => m.Id)));
        Assert.Empty(clone.Meals.SelectMany(m => m.Items).Select(i => i.Id)
            .Intersect(source.Meals.SelectMany(m => m.Items).Select(i => i.Id)));
    }

    // @BR-f05c-nhan-ban-phase-020: nguồn chưa có thực đơn → bản chưa có bữa nào
    [Fact]
    public void BR020_Clone_of_phase_without_menu_has_no_meals()
    {
        var clone = MenuCloneOf(MenuSource());

        Assert.Empty(clone.Meals);
        Assert.Equal(MacroAmounts.Zero, clone.MenuTotals);
    }

    // @BR-f05c-nhan-ban-phase-021 @ADR-f05c-nhan-ban-phase-001: bản chụp chép từ nguồn — thư viện đã sửa Protein và đã ẩn thực phẩm
    // không ảnh hưởng (CloneTo không nhận thư viện nên không thể đọc lại)
    [Fact]
    public void BR021_Clone_keeps_food_snapshots_even_after_library_changed_or_hidden()
    {
        var source = MenuSource();
        MenuSave(source, new MealDraft(null, null, "Bữa trưa", null, null, [MenuItem(MenuUcGa, 200m), MenuItem(MenuMuoi, 2m)]));
        _menuLibrary[MenuUcGa] = _menuLibrary[MenuUcGa] with { Nutrition = new FoodNutrition(120m, 0m, 2.6m, 23m) };
        _menuLibrary.Remove(MenuMuoi);

        var clone = MenuCloneOf(source);

        var items = clone.Meals[0].Items;
        Assert.Equal(22.5m, items[0].Snapshot.Nutrition!.Protein);
        Assert.Equal(source.Meals[0].Items[0].Snapshot, items[0].Snapshot);
        Assert.Equal(new FoodSnapshot("Muối hồng", FoodGroup.Other, FoodUnit.Gram, null), items[1].Snapshot);
        Assert.Equal(source.MenuTotals, clone.MenuTotals);
        Assert.Equal(45m, clone.MenuTotals.Protein); // 22,5 × 200 / 100; muối không tính macro
    }

    // @BR-f05c-nhan-ban-phase-022: thực đơn gốc y hệt (bữa, giờ ăn, món, lượng, thứ tự, bản chụp), Id mới
    [Fact]
    public void BR022_Clone_copies_original_menu_identically()
    {
        var source = MenuPinnedAndEdited();

        var clone = MenuCloneOf(source);

        Assert.True(clone.HasOriginalMenu);
        Assert.Equal(source.OriginalMeals.Select(MenuShape), clone.OriginalMeals.Select(MenuShape));
        Assert.Equal(source.OriginalMeals.Select(m => m.Totals), clone.OriginalMeals.Select(m => m.Totals));
        Assert.Empty(clone.OriginalMeals.Select(m => m.Id).Intersect(source.OriginalMeals.Select(m => m.Id)));
        Assert.Empty(clone.OriginalMeals.SelectMany(m => m.Items).Select(i => i.Id)
            .Intersect(source.OriginalMeals.SelectMany(m => m.Items).Select(i => i.Id)));
    }

    // @BR-f05c-nhan-ban-phase-022: nguồn chưa chốt → bản chưa có thực đơn gốc, không lineage
    [Fact]
    public void BR022_Clone_of_unpinned_phase_has_no_original_menu()
    {
        var source = MenuSource();
        MenuSave(source, new MealDraft(null, null, "Bữa trưa", null, null, [MenuItem(MenuUcGa, 200m)]));

        var clone = MenuCloneOf(source);

        Assert.False(clone.HasOriginalMenu);
        Assert.All(clone.Meals, m => Assert.Null(m.OriginalMealId));
        Assert.All(clone.Meals.SelectMany(m => m.Items), i => Assert.Null(i.OriginalItemId));
    }

    // @BR-f05c-nhan-ban-phase-023 @ADR-f05c-nhan-ban-phase-002: lineage của bản trỏ vào thực đơn gốc CỦA BẢN (remap), không trỏ về nguồn
    [Fact]
    public void BR023_Clone_lineage_points_to_the_clone_original_menu()
    {
        var source = MenuPinnedAndEdited();

        var clone = MenuCloneOf(source);

        var originalMealIds = clone.OriginalMeals.Select(m => m.Id).ToHashSet();
        var originalItemIds = clone.OriginalMeals.SelectMany(m => m.Items).Select(i => i.Id).ToHashSet();
        Assert.All(clone.Meals, m => Assert.Contains(m.OriginalMealId!.Value, originalMealIds));
        Assert.All(clone.Meals.SelectMany(m => m.Items), i => Assert.Contains(i.OriginalItemId!.Value, originalItemIds));
        // cùng vị trí: bữa/món của bản trỏ bữa/món gốc ở cùng vị trí như nguồn
        Assert.Equal(
            source.Meals.Select(m => source.OriginalMeals.Single(o => o.Id == m.OriginalMealId).Position),
            clone.Meals.Select(m => clone.OriginalMeals.Single(o => o.Id == m.OriginalMealId).Position));
        Assert.Equal(
            source.Meals.SelectMany(m => m.Items).Select(i => source.OriginalMeals.SelectMany(o => o.Items).Single(o => o.Id == i.OriginalItemId).FoodId),
            clone.Meals.SelectMany(m => m.Items).Select(i => clone.OriginalMeals.SelectMany(o => o.Items).Single(o => o.Id == i.OriginalItemId).FoodId));
    }

    // @BR-f05c-nhan-ban-phase-023 @ADR-f05c-nhan-ban-phase-002: MenuComparison trên bản cho đúng các cờ khác gốc như nguồn —
    // chỉ món "Cá trắng" (đổi từ Ức gà) và bữa "Bữa sáng" (bỏ Hạnh nhân)
    [Fact]
    public void BR023_Clone_marks_the_same_items_and_meals_as_differing_from_original()
    {
        var source = MenuPinnedAndEdited();

        var clone = MenuCloneOf(source);

        var sourceDiff = MenuComparison.Compare(source.Meals, source.OriginalMeals);
        var cloneDiff = MenuComparison.Compare(clone.Meals, clone.OriginalMeals);
        Assert.Equal(new[] { "Bữa sáng" }, clone.Meals.Where(m => cloneDiff.DifferentMealIds.Contains(m.Id)).Select(m => m.Name));
        Assert.Equal(new[] { "Cá trắng" },
            clone.Meals.SelectMany(m => m.Items).Where(i => cloneDiff.DifferentItemIds.Contains(i.Id)).Select(i => i.Snapshot.Name));
        Assert.Equal(
            source.Meals.Select(m => sourceDiff.DifferentMealIds.Contains(m.Id)),
            clone.Meals.Select(m => cloneDiff.DifferentMealIds.Contains(m.Id)));
        Assert.Equal(
            source.Meals.SelectMany(m => m.Items).Select(i => sourceDiff.DifferentItemIds.Contains(i.Id)),
            clone.Meals.SelectMany(m => m.Items).Select(i => cloneDiff.DifferentItemIds.Contains(i.Id)));
        Assert.Equal(sourceDiff.Identical, cloneDiff.Identical);
    }

    // @BR-f05c-nhan-ban-phase-022 @BR-f05c-nhan-ban-phase-023: "về thực đơn gốc" trên bản cho ra đúng thực đơn gốc của nguồn — kể cả
    // khi thư viện trống (bản chụp lấy từ thực đơn gốc của BẢN qua lineage đã remap)
    [Fact]
    public void BR023_Restoring_the_clone_gives_the_source_original_menu()
    {
        var source = MenuPinnedAndEdited();
        var clone = MenuCloneOf(source);

        clone.ReplaceMenu(MenuRestore(clone), _ => null);

        Assert.Equal(source.OriginalMeals.Select(MenuShape), clone.Meals.Select(m => MenuShape(m)));
        Assert.True(MenuComparison.Compare(clone.Meals, clone.OriginalMeals).Identical);
    }

    // @BR-f05c-nhan-ban-phase-024: thực phẩm bổ sung theo thứ tự, đủ tên, liều, nhóm, thời điểm
    [Fact]
    public void BR024_Clone_copies_supplements_in_order()
    {
        var source = MenuSource();
        source.ReplaceSupplements([
            new SupplementDraft("Creatine", "5 gram", "PreWorkout", "Trước buổi tập"),
            new SupplementDraft("Omega 3", null, "Micronutrient", null),
        ]);

        var clone = MenuCloneOf(source);

        Assert.Equal(
            new (int, string, string?, SupplementGroup, string?)[]
            {
                (1, "Creatine", "5 gram", SupplementGroup.PreWorkout, "Trước buổi tập"),
                (2, "Omega 3", null, SupplementGroup.Micronutrient, null),
            },
            clone.Supplements.Select(s => (s.Position, s.Name, s.Dose, s.Group, s.Timing)));
        Assert.Empty(clone.Supplements.Select(s => s.Id).Intersect(source.Supplements.Select(s => s.Id)));
    }

    // @BR-f05c-nhan-ban-phase-025: cùng chỉ tiêu hoạt động và cùng tập chỉ số check-in
    [Fact]
    public void BR025_Clone_copies_targets_and_check_in_metrics()
    {
        var source = MenuSource();
        source.SetTargets(ActivityTargets.Create(
            ActivityTarget.Create(TargetType.Steps, "Range", 10000, 12000),
            ActivityTarget.Create(TargetType.Sleep, "AtLeast", 7, null),
            null, null, "Giảm 0,2–0,3 kg/tuần"));
        source.SetCheckInMetrics(CheckInMetric.Weight | CheckInMetric.Waist);

        var clone = MenuCloneOf(source);

        Assert.Equal(source.Targets, clone.Targets);
        Assert.Equal(new ActivityTarget(TargetKind.Range, 10000, 12000), clone.Targets.Steps);
        Assert.Equal("Giảm 0,2–0,3 kg/tuần", clone.Targets.Weight);
        Assert.Equal(CheckInMetric.Weight | CheckInMetric.Waist, clone.CheckInMetrics);
    }

    // @BR-f05c-nhan-ban-phase-025: nguồn không chọn chỉ số check-in nào → bản cũng không, KHÔNG nhận mặc định của CreateDraft
    [Fact]
    public void BR025_Clone_keeps_empty_check_in_metrics_instead_of_the_default()
    {
        var source = MenuSource();
        source.SetCheckInMetrics(CheckInMetric.None);

        var clone = MenuCloneOf(source);

        Assert.Equal(CheckInMetric.None, clone.CheckInMetrics);
        Assert.Equal(ActivityTargets.Empty, clone.Targets);
    }

    // @BR-f05c-nhan-ban-phase-028: sửa thực đơn / thực phẩm bổ sung của nguồn sau khi nhân bản không đổi bản, và ngược lại
    [Fact]
    public void BR028_Editing_source_menu_does_not_change_the_clone_and_vice_versa()
    {
        var source = MenuPinnedAndEdited();
        source.ReplaceSupplements([new SupplementDraft("Creatine", "5 gram", "PreWorkout", null)]);
        var clone = MenuCloneOf(source);
        var cloneBefore = clone.Meals.Select(MenuShape).ToList();
        var sourceBefore = source.Meals.Select(MenuShape).ToList();

        var swapped = MenuCurrent(source);
        swapped[1] = swapped[1] with { Items = [swapped[1].Items[0] with { FoodId = MenuUcGa }] };
        source.ReplaceMenu(swapped, _menuLibrary.GetValueOrDefault);
        source.ReplaceSupplements([]);

        Assert.Equal(cloneBefore, clone.Meals.Select(MenuShape));
        Assert.Equal("Creatine", Assert.Single(clone.Supplements).Name);

        clone.ReplaceMenu([new MealDraft(null, null, "Bữa mới", null, null, [MenuItem(MenuComTrang, 100m)])], _menuLibrary.GetValueOrDefault);
        clone.PinOriginalMenu();

        Assert.NotEqual(sourceBefore, source.Meals.Select(MenuShape)); // nguồn đã đổi ở bước trên…
        Assert.Equal(2, source.Meals.Count);                            // …nhưng không nhận thay đổi của bản
        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa" }, source.OriginalMeals.Select(m => m.Name));
    }

    private static readonly HashSet<string> MenuCloneIdentity =
    [
        "Id", "ProgramId", "CoachId", "StudentId", "StartDate", "EndDate", "Status", "Version", "DomainEvents",
        "OriginalMealId", "OriginalItemId",
    ];

    /// <summary>So mọi thuộc tính public (đệ quy vào dòng con) trừ định danh / ngày / trạng thái / lineage; dòng con phải có Id mới.</summary>
    private static void MenuAssertSameContent(object source, object copy, string path)
    {
        Assert.Equal(source.GetType(), copy.GetType());
        foreach (var property in source.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (MenuCloneIdentity.Contains(property.Name) || property.GetIndexParameters().Length > 0)
                continue;
            var (a, b) = (property.GetValue(source), property.GetValue(copy));
            var where = $"{path}.{property.Name}";
            if (a is System.Collections.IEnumerable listA and not string && b is System.Collections.IEnumerable listB)
            {
                var (rowsA, rowsB) = (listA.Cast<object>().ToList(), listB.Cast<object>().ToList());
                Assert.True(rowsA.Count == rowsB.Count, $"{where}: {rowsA.Count} ≠ {rowsB.Count} dòng");
                for (var i = 0; i < rowsA.Count; i++)
                {
                    if (rowsA[i] is Coaching.Domain.Common.Entity<Guid> rowA && rowsB[i] is Coaching.Domain.Common.Entity<Guid> rowB)
                    {
                        Assert.True(rowA.Id != rowB.Id, $"{where}[{i}]: bản nhân bản dùng lại Id của nguồn");
                        MenuAssertSameContent(rowA, rowB, $"{where}[{i}]");
                    }
                    else
                    {
                        Assert.True(Equals(rowsA[i], rowsB[i]), $"{where}[{i}]: {rowsA[i]} ≠ {rowsB[i]}");
                    }
                }
            }
            else
            {
                Assert.True(Equals(a, b), $"{where}: {a} ≠ {b}");
            }
        }
    }

    // @BR-f05c-nhan-ban-phase-020 … @BR-f05c-nhan-ban-phase-025 @ADR-f05c-nhan-ban-phase-001: chốt chống quên trường (Risk §7) —
    // mọi thuộc tính public của Phase và mọi dòng con (buổi, bài, bữa, món, bữa/món gốc, thực phẩm bổ sung) bằng nguồn
    [Fact]
    public void BR020_BR025_Clone_copies_every_public_content_property()
    {
        var source = MenuPinnedAndEdited();
        source.ReplaceSessions(
            [
                new SessionDraft(null, "Legs", "LEGS", "Đùi trước, mông", 60, "Khởi động 10 phút", 0,
                    [new SessionExerciseDraft(null, MenuHackSquat, 4, "6-8", "1-2", null, 150, "Xuống chậm 3 giây")]),
                new SessionDraft(null, "Cardio", null, null, null, null, null, []),
            ],
            id => id == MenuHackSquat ? new ExerciseSnapshot("Hack Squat", "Đùi trước", "Máy", "https://youtu.be/hack") : null,
            _ => PlanDose.Default);
        source.ReplaceSupplements([new SupplementDraft("Creatine", "5 gram", "PreWorkout", "Trước buổi tập")]);
        source.SetTargets(ActivityTargets.Create(ActivityTarget.Create(TargetType.Steps, "Range", 10000, 12000), null, null, null, "Giữ cân"));
        source.SetCheckInMetrics(CheckInMetric.Waist);

        var clone = MenuCloneOf(source);

        MenuAssertSameContent(source, clone, nameof(Phase));
        Assert.Equal(MenuCloneStart, clone.StartDate);
        Assert.Equal(PhaseStatus.Draft, clone.Status);
    }
```

- [ ] **Step 2: Chạy Domain test — thấy FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~PhaseCloneTests"`
Expected: FAIL — `BR020_Clone_copies_meals_…`, `BR021_…`, `BR022_Clone_copies_original_menu_identically`, `BR023_…` (×3), `BR024_…`, `BR025_Clone_copies_targets_…`, `BR025_Clone_keeps_empty_…` (bản nhận mặc định 4 chỉ số), `BR028_…`, `BR020_BR025_Clone_copies_every_public_content_property` (bản chưa có bữa/gốc/bổ sung). Hai test "nguồn rỗng" (`BR020_Clone_of_phase_without_menu_…`, `BR022_Clone_of_unpinned_…`) đã xanh; test của Task 1/2 vẫn xanh.

- [ ] **Step 3: Thêm `CopyOf` cho bữa gốc, món gốc, bữa, món, thực phẩm bổ sung**

`backend/src/Coaching.Domain/Plans/OriginalMealItem.cs` — thêm overload mới ngay dưới `CopyOf(MealItem item)` (overload F05b giữ nguyên):
```csharp
    // @BR-f05c-nhan-ban-phase-022 @ADR-f05c-nhan-ban-phase-001: chép món gốc của phase nguồn sang thực đơn gốc của bản nhân bản —
    // Id mới; giữ vị trí, thực phẩm, bản chụp (kể cả không tính macro) và lượng; không đọc thư viện
    internal static OriginalMealItem CopyOf(OriginalMealItem source) => new(Guid.CreateVersion7())
    {
        Position = source.Position,
        FoodId = source.FoodId,
        Name = source.Name,
        FoodGroup = source.FoodGroup,
        Unit = source.Unit,
        Kcal = source.Kcal,
        Carb = source.Carb,
        Fat = source.Fat,
        Protein = source.Protein,
        QuantityValue = source.QuantityValue,
    };
```

`backend/src/Coaching.Domain/Plans/OriginalMeal.cs` — thêm overload mới ngay dưới `CopyOf(Meal meal)`:
```csharp
    /// <summary>
    /// @BR-f05c-nhan-ban-phase-022 @ADR-f05c-nhan-ban-phase-002: chép bữa gốc của phase nguồn (Id mới, vị trí, tên, giờ ăn, món theo thứ tự)
    /// và ghi bảng ánh xạ Id gốc của nguồn → Id gốc của bản (bữa và từng món) để bữa/món hiện tại của bản trỏ lại đúng dòng gốc của bản.
    /// </summary>
    internal static OriginalMeal CopyOf(OriginalMeal source, IDictionary<Guid, Guid> idMap)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(idMap);

        var copy = new OriginalMeal(Guid.CreateVersion7())
        {
            Position = source.Position,
            Name = source.Name,
            StartTime = source.StartTime,
            EndTime = source.EndTime,
        };
        idMap[source.Id] = copy.Id;
        foreach (var item in source.Items)
        {
            var itemCopy = OriginalMealItem.CopyOf(item);
            idMap[item.Id] = itemCopy.Id;
            copy._items.Add(itemCopy);
        }
        return copy;
    }
```

`backend/src/Coaching.Domain/Plans/MealItem.cs` — thêm ngay dưới `LinkOriginal`:
```csharp
    /// <summary>
    /// @BR-f05c-nhan-ban-phase-020 @BR-f05c-nhan-ban-phase-021 @ADR-f05c-nhan-ban-phase-001: chép món của phase nguồn — Id mới; giữ vị trí,
    /// thực phẩm, bản chụp (không lấy lại từ thư viện, kể cả thực phẩm đang ẩn) và lượng.
    /// @ADR-f05c-nhan-ban-phase-002: lineage trỏ món gốc của BẢN qua <paramref name="remap"/> (không có trong bảng ánh xạ → null).
    /// </summary>
    internal static MealItem CopyOf(MealItem source, Func<Guid, Guid?> remap)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(remap);

        return new MealItem(Guid.CreateVersion7())
        {
            Position = source.Position,
            FoodId = source.FoodId,
            Name = source.Name,
            FoodGroup = source.FoodGroup,
            Unit = source.Unit,
            Kcal = source.Kcal,
            Carb = source.Carb,
            Fat = source.Fat,
            Protein = source.Protein,
            Quantity = source.Quantity, // record bất biến (EF complex type) — dùng chung instance an toàn
            OriginalItemId = source.OriginalItemId is { } original ? remap(original) : null,
        };
    }
```

`backend/src/Coaching.Domain/Plans/Meal.cs` — thêm ngay dưới `LinkOriginal`:
```csharp
    /// <summary>
    /// @BR-f05c-nhan-ban-phase-020 @ADR-f05c-nhan-ban-phase-001: chép bữa của phase nguồn — Id mới; giữ vị trí, tên, giờ ăn và mọi món theo
    /// thứ tự. @ADR-f05c-nhan-ban-phase-002 @BR-f05c-nhan-ban-phase-023: lineage bữa/món trỏ vào thực đơn gốc của BẢN qua
    /// <paramref name="remap"/> để đánh dấu khác gốc (tính lúc đọc) ra đúng như nguồn.
    /// </summary>
    internal static Meal CopyOf(Meal source, Func<Guid, Guid?> remap)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(remap);

        var copy = new Meal(Guid.CreateVersion7())
        {
            Position = source.Position,
            Name = source.Name,
            StartTime = source.StartTime,
            EndTime = source.EndTime,
            OriginalMealId = source.OriginalMealId is { } original ? remap(original) : null,
        };
        copy._items.AddRange(source._items.Select(item => MealItem.CopyOf(item, remap)));
        return copy;
    }
```

`backend/src/Coaching.Domain/Plans/PhaseSupplement.cs` — thêm ngay dưới `Create`:
```csharp
    // @BR-f05c-nhan-ban-phase-024 @ADR-f05c-nhan-ban-phase-001: chép thực phẩm bổ sung của phase nguồn — Id mới; giữ vị trí, tên, liều,
    // nhóm, thời điểm dùng (không kiểm lại: nguồn đã hợp lệ lúc lưu)
    internal static PhaseSupplement CopyOf(PhaseSupplement source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new PhaseSupplement(Guid.CreateVersion7())
        {
            Position = source.Position,
            Name = source.Name,
            Dose = source.Dose,
            Group = source.Group,
            Timing = source.Timing,
        };
    }
```

- [ ] **Step 4: Mở rộng thân `Phase.CloneTo` — thực đơn gốc trước, rồi thực đơn, thực phẩm bổ sung, chỉ tiêu, check-in**

`backend/src/Coaching.Domain/Plans/Phase.cs` — trong `CloneTo` (chữ ký của Task 1 KHÔNG đổi), chèn khối sau ngay sau dòng chép buổi của Task 2 (`clone._sessions.AddRange(_sessions.OrderBy(s => s.Position).Select(PhaseSession.CopyOf));`) và trước `return clone;`:
```csharp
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
```
Sau bước này thân `CloneTo` có thứ tự: `CreateDraft` (thông tin — Task 1) → buổi (Task 2) → thực đơn gốc + `idMap` → thực đơn → thực phẩm bổ sung → `Targets` → `CheckInMetrics` → `return clone;`. Bổ sung `@BR-f05c-nhan-ban-phase-020`…`025` vào `<summary>` của `CloneTo` (giữ phần chữ của Task 1/2).

- [ ] **Step 5: Chạy Domain test — thấy PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests`
Expected: PASS — toàn bộ `PhaseCloneTests` (Task 1/2/3) và mọi test Domain F05a/F05b (`PhaseOriginalMenuTests`, `MenuComparisonTests`, `PhaseSupplementTests`…) vẫn xanh (overload `CopyOf(Meal)`/`CopyOf(MealItem)` của F05b không đổi).

- [ ] **Step 6: Viết integration test chép thực đơn qua API, độc lập khi xoá nguồn, thực phẩm đang dùng (RED → GREEN)**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs` — thêm `using System.Text.Json;`, `using Coaching.Api.IntegrationTests.Foods;`, `using Coaching.Application.Foods;`, `using Coaching.Application.Plans.Commands;` (nếu Task 1/2 chưa có), rồi THÊM các member sau vào cuối class `PhaseCloneApiTests(ApiFactory factory)` của Task 1:
```csharp
    // ===== Task 3: thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu; độc lập khi xoá nguồn; thực phẩm đang dùng =====

    private static readonly DateOnly MenuCloneStart = new(2026, 12, 8);

    private static MealCommand MenuMeal(string name, string? start, string? end, params (Guid Food, decimal Quantity)[] items) =>
        new(null, null, name, start, end, items.Select(i => (MealItemCommand?)new MealItemCommand(null, null, i.Food, i.Quantity)).ToList());

    /// <summary>Thực đơn đang lưu thành lệnh giữ Id bữa/món + lineage (như web "Lưu nháp"); <paramref name="edit"/> sửa từng món.</summary>
    private static List<MealCommand?> MenuKeep(MenuDto menu, Func<MealItemDto, MealItemCommand?>? edit = null) =>
        menu.Meals.OrderBy(m => m.Position).Select(m => (MealCommand?)new MealCommand(m.Id, m.OriginalMealId, m.Name, m.StartTime, m.EndTime,
            m.Items.OrderBy(i => i.Position)
                .Select(i => edit is null ? new MealItemCommand(i.Id, i.OriginalItemId, i.FoodId, i.Quantity) : edit(i))
                .Where(c => c is not null).ToList()))
            .ToList();

    private static Task<FoodDetailDto> MenuFoodAsync(HttpClient admin, string label, string group, decimal kcal, decimal carb, decimal fat,
        decimal protein) =>
        FoodRequests.CreateAsync(admin, FoodRequests.UniqueName(label), group, "Gram",
            c => c with { Kcal = kcal, Carb = carb, Fat = fat, Protein = protein });

    /// <summary>Cờ khác gốc theo vị trí: (bữa, khác gốc, [món khác gốc]).</summary>
    private static List<string> MenuFlags(PhaseDetailDto phase) => phase.Menu.Meals.OrderBy(m => m.Position)
        .Select(m => $"{m.Position}:{m.DiffersFromOriginal}:" + string.Join(",", m.Items.OrderBy(i => i.Position).Select(i => i.DiffersFromOriginal)))
        .ToList();

    /// <summary>Nội dung phase không kể định danh (Id dòng, lineage, version, ngày, học viên) — để so nguồn ↔ bản qua JSON.</summary>
    private static string MenuContent(PhaseDetailDto p) => JsonSerializer.Serialize(new
    {
        p.Name, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote,
        Sessions = p.Sessions.Select(s => s with { Id = Guid.Empty, Exercises = s.Exercises.Select(e => e with { Id = Guid.Empty }).ToList() }),
        Meals = p.Menu.Meals.Select(m => new { m.Position, m.Name, m.StartTime, m.EndTime, m.DiffersFromOriginal, m.Totals,
            Items = m.Items.Select(i => i with { Id = Guid.Empty, OriginalItemId = null }) }),
        p.Menu.Totals,
        Original = p.OriginalMenu?.Meals.Select(m => new { m.Position, m.Name, m.StartTime, m.EndTime, m.Totals,
            Items = m.Items.Select(i => i with { Id = Guid.Empty, OriginalItemId = null }) }),
        p.Supplements, p.Targets, p.CheckInMetrics,
    });

    // @BR-f05c-nhan-ban-phase-021: thực phẩm đã sửa Protein + thực phẩm đang ẩn trong thư viện → bản giữ bản chụp cũ, tổng ngày bằng nguồn
    [Fact]
    public async Task BR021_Clone_keeps_old_food_snapshots_after_library_edit_and_hide()
    {
        var admin = await factory.AdminClientAsync();
        var ucGa = await MenuFoodAsync(admin, "Ức gà", "Protein", 120m, 0m, 2.6m, 22.5m);
        var dua = await MenuFoodAsync(admin, "Dứa", "Fruit", 50m, 13.1m, 0.1m, 0.5m);
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id),
            c => c with { Meals = [MenuMeal("Bữa trưa", null, null, (ucGa.Id, 200m)), MenuMeal("Bữa phụ", null, null, (dua.Id, 100m))] });
        Assert.Equal(HttpStatusCode.OK, (await FoodRequests.UpdateAsync(admin, ucGa, c => c with { Protein = 23m })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{dua.Id}/hide", null)).StatusCode);

        var created = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);

        var clone = await PhaseRequests.GetAsync(admin, created.Id);
        var chicken = clone.Menu.Meals.Single(m => m.Name == "Bữa trưa").Items.Single();
        Assert.Equal(22.5m, chicken.Per!.Protein);
        Assert.Equal(ucGa.Name, chicken.Name);
        var pineapple = clone.Menu.Meals.Single(m => m.Name == "Bữa phụ").Items.Single();
        Assert.Equal((dua.Id, dua.Name, 100m), (pineapple.FoodId, pineapple.Name, pineapple.Quantity));
        Assert.Equal(source.Menu.Totals, clone.Menu.Totals);
    }

    // @BR-f05c-nhan-ban-phase-022 @BR-f05c-nhan-ban-phase-023 @ADR-f05c-nhan-ban-phase-002: GET bản ngay sau khi tạo có đúng thực đơn gốc
    // và đúng cờ khác gốc như nguồn; lưu lại bản không đổi gì (giữ Id + lineage) thì cờ vẫn y nguyên
    [Fact]
    public async Task BR023_Clone_shows_the_same_differs_from_original_flags_as_the_source()
    {
        var admin = await factory.AdminClientAsync();
        var trung = await MenuFoodAsync(admin, "Trứng gà", "Protein", 72m, 0.4m, 4.8m, 6.3m);
        var hanhNhan = await MenuFoodAsync(admin, "Hạnh nhân", "Fat", 579m, 21.6m, 49.9m, 21.2m);
        var ucGa = await MenuFoodAsync(admin, "Ức gà", "Protein", 120m, 0m, 2.6m, 22.5m);
        var caTrang = await MenuFoodAsync(admin, "Cá trắng", "Protein", 90m, 0m, 1m, 19.6m);
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var pinned = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id), c => c with
        {
            Meals = [MenuMeal("Bữa sáng", "07:00", "08:00", (trung.Id, 100m), (hanhNhan.Id, 20m)), MenuMeal("Bữa trưa", null, null, (ucGa.Id, 200m))],
            PinOriginalMenu = true,
        });
        var source = await PhaseRequests.SaveOkAsync(admin, pinned, c => c with
        {
            Meals = MenuKeep(pinned.Menu, i => i.FoodId == hanhNhan.Id ? null
                : i.FoodId == ucGa.Id ? new MealItemCommand(i.Id, i.OriginalItemId, caTrang.Id, i.Quantity)
                : new MealItemCommand(i.Id, i.OriginalItemId, i.FoodId, i.Quantity)),
        });
        Assert.Equal(new[] { "1:True:False", "2:False:True" }, MenuFlags(source));

        var created = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);

        var clone = await PhaseRequests.GetAsync(admin, created.Id);
        Assert.Equal(MenuFlags(source), MenuFlags(clone));
        Assert.Equal(MenuContent(source), MenuContent(clone));
        Assert.All(clone.Menu.Meals, m => Assert.Contains(m.OriginalMealId!.Value, clone.OriginalMenu!.Meals.Select(o => o.Id)));
        Assert.DoesNotContain(clone.OriginalMenu!.Meals.Select(o => o.Id), id => source.OriginalMenu!.Meals.Any(o => o.Id == id));

        var resaved = await PhaseRequests.SaveOkAsync(admin, clone, c => c with { Meals = MenuKeep(clone.Menu) });
        Assert.Equal(MenuFlags(source), MenuFlags(resaved));
    }

    // @BR-f05c-nhan-ban-phase-024 @BR-f05c-nhan-ban-phase-025: thực phẩm bổ sung, chỉ tiêu, tập chỉ số check-in rỗng chép qua API
    [Fact]
    public async Task BR025_Clone_copies_supplements_targets_and_empty_check_in_metrics()
    {
        var admin = await factory.AdminClientAsync();
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id), c => c with
        {
            Supplements = [new SupplementCommand("Creatine", "5 gram", "PreWorkout", "Trước buổi tập"), new SupplementCommand("Omega 3", null, "Micronutrient", null)],
            Targets = new TargetsCommand(new TargetCommand("Range", 10000, 12000), new TargetCommand("AtLeast", 7, null), null, null, "Giảm 0,2–0,3 kg/tuần"),
            CheckInMetrics = [],
        });
        Assert.Empty(source.CheckInMetrics);

        var created = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);

        var clone = await PhaseRequests.GetAsync(admin, created.Id);
        Assert.Equal(source.Supplements, clone.Supplements);
        Assert.Equal(source.Targets, clone.Targets);
        Assert.Empty(clone.CheckInMetrics);
    }

    // @BR-f05c-nhan-ban-phase-028: xoá phase nguồn → bản còn nguyên (GET 200, nội dung bằng lúc vừa nhân bản)
    [Fact]
    public async Task BR028_Deleting_the_source_leaves_the_clone_intact()
    {
        var admin = await factory.AdminClientAsync();
        var com = await MenuFoodAsync(admin, "Cơm trắng", "Carb", 130m, 28.7m, 0.3m, 2.7m);
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id), c => c with
        {
            Meals = [MenuMeal("Bữa trưa", "12:00", null, (com.Id, 250m))],
            PinOriginalMenu = true,
            Supplements = [new SupplementCommand("Creatine", "5 gram", "PreWorkout", null)],
        });
        var created = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);
        var before = await PhaseRequests.GetAsync(admin, created.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(source.Id))).StatusCode);

        var after = await PhaseRequests.GetAsync(admin, created.Id);
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(after));
        Assert.Equal(MenuContent(source), MenuContent(after));
    }

    private static async Task MenuAssertFoodInUseAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("food.in_use", await StudentRequests.ErrorCodeAsync(response));
        Assert.Equal("Thực phẩm đang có trong thực đơn, chỉ ẩn được.", await PhaseRequests.TitleAsync(response));
    }

    // @BR-f05c-nhan-ban-phase-030 @ADR-f05c-nhan-ban-phase-007: thực phẩm còn trong thực đơn bản nhân bản (Nháp) → 409 dù nguồn đã xoá
    [Fact]
    public async Task BR030_Food_in_the_clone_menu_cannot_be_deleted_after_source_deleted()
    {
        var admin = await factory.AdminClientAsync();
        var com = await MenuFoodAsync(admin, "Cơm trắng", "Carb", 130m, 28.7m, 0.3m, 2.7m);
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id),
            c => c with { Meals = [MenuMeal("Bữa trưa", null, null, (com.Id, 250m))] });
        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(source.Id))).StatusCode);

        await MenuAssertFoodInUseAsync(await admin.DeleteAsync($"{FoodRequests.Url}/{com.Id}"));

        Assert.Equal(com.Name, (await FoodRequests.GetAsync(admin, com.Id)).Name);
    }

    // @BR-f05c-nhan-ban-phase-030: thực phẩm chỉ còn trong thực đơn GỐC của bản nhân bản → vẫn 409
    [Fact]
    public async Task BR030_Food_only_in_the_clone_original_menu_cannot_be_deleted()
    {
        var admin = await factory.AdminClientAsync();
        var hanhNhan = await MenuFoodAsync(admin, "Hạnh nhân", "Fat", 579m, 21.6m, 49.9m, 21.2m);
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id),
            c => c with { Meals = [MenuMeal("Bữa sáng", null, null, (hanhNhan.Id, 20m))], PinOriginalMenu = true });
        var created = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(source.Id))).StatusCode);
        var clone = await PhaseRequests.GetAsync(admin, created.Id);
        var dropped = await PhaseRequests.SaveOkAsync(admin, clone,
            c => c with { Meals = MenuKeep(clone.Menu, i => i.FoodId == hanhNhan.Id ? null : new MealItemCommand(i.Id, i.OriginalItemId, i.FoodId, i.Quantity)) });
        Assert.DoesNotContain(dropped.Menu.Meals.SelectMany(m => m.Items), i => i.FoodId == hanhNhan.Id);
        Assert.Contains(dropped.OriginalMenu!.Meals.SelectMany(m => m.Items), i => i.FoodId == hanhNhan.Id);

        await MenuAssertFoodInUseAsync(await admin.DeleteAsync($"{FoodRequests.Url}/{hanhNhan.Id}"));
    }
```
Ghi chú: `MenuKeep(…, edit)` trả `MealItemCommand?` — kiểu phần tử của `MealCommand.Items` là `IReadOnlyList<MealItemCommand?>` (F05b); `.Where(c => c is not null)` bỏ món bị bỏ.

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~PhaseCloneApiTests"`
Expected: PASS (Domain đã xong ở Step 4; nếu chạy trước Step 3–4 thì `BR021_…`, `BR023_…`, `BR025_…`, `BR028_…` (bản rỗng) và `BR030_Food_only_in_the_clone_original_menu_…` FAIL). Test Task 1/2 trong file vẫn xanh. Hồi quy: `--filter "FullyQualifiedName~FoodInUseTests|FullyQualifiedName~OriginalMenuApiTests|FullyQualifiedName~PhaseMenuApiTests"` → PASS (không đổi `PhaseFoodUsage`/`UsesFoodAsync`).

- [ ] **Step 7: Thêm `CloneMealAsync` vào `PhaseCloneApi`**

`backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs` — thêm vào class `PhaseCloneApi` của Task 1 (sau `CloneSessionAsync` của Task 2):
```csharp
    /// <summary>@BR-f05c-nhan-ban-phase-020: bữa theo tên trong bản nhân bản gần nhất của <paramref name="targetStudent"/> (không ghi ctx.LastResponse).</summary>
    public async Task<MealDto> CloneMealAsync(string targetStudent, string mealName) =>
        (await CloneOfAsync(targetStudent)).Menu.Meals.Single(m => m.Name == mealName);
```
(`using Coaching.Application.Plans;` đã có từ Task 1 vì `CloneOfAsync` trả `PhaseDetailDto`.)

- [ ] **Step 8: Bind step Reqnroll của Rule BR-020…025, 028, 030**

Create `backend/tests/Coaching.Acceptance/Steps/PhaseCloneMenuSteps.cs`:
```csharp
using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// Nhân bản phase — thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu, check-in, độc lập khi sửa/xoá nguồn, thực phẩm đang dùng
/// (BR-f05c-nhan-ban-phase-020…025, 028, 030). Nguồn tra theo tên phase (<see cref="PhaseApi.IdOf"/>); bản nhân bản tra theo học viên
/// đích (<see cref="PhaseCloneApi.Clones"/>) — nguồn và bản cùng tên phase.
/// </summary>
[Binding]
public sealed class PhaseCloneMenuSteps(PhaseApi phases, MenuApi menus, FoodApi foods, PhaseCloneApi clones)
{
    private const string Q = @"""([^""]*)""";
    private const string Amount = @"([\d,]+) (" + MenuText.UnitPattern + ")";

    /// <summary>Nhãn nhóm thực phẩm bổ sung trong living doc ↔ mã API (như PhaseSupplementSteps — F05b).</summary>
    private static readonly IReadOnlyDictionary<string, string> SupplementGroups = new Dictionary<string, string>
    {
        ["Pre-workout"] = "PreWorkout", ["Post-workout"] = "PostWorkout", ["Vitamin"] = "Vitamin", ["Vi chất"] = "Micronutrient",
    };

    /// <summary>Bản nhân bản đọc ngay trước khi xoá phase nguồn (BR-028) — theo học viên đích.</summary>
    private readonly Dictionary<string, PhaseDetailDto> _beforeSourceDeleted = new();

    private static string TargetOf(PhaseCloneApi clones) =>
        Assert.Single(clones.Clones.Keys); // các scenario dùng câu không nêu học viên đích chỉ nhân bản cho một học viên

    private async Task<MealItemCommand> ItemAsync(string food, string quantity, string unit) =>
        await menus.ItemAsync(food, FoodApi.Number(quantity), unit);

    private static string Shape(MenuDto? menu) => menu is null ? "null" : JsonSerializer.Serialize(menu.Meals.OrderBy(m => m.Position)
        .Select(m => new
        {
            m.Position, m.Name, m.StartTime, m.EndTime, m.Totals,
            Items = m.Items.OrderBy(i => i.Position).Select(i => new { i.Position, i.FoodId, i.Name, i.Group, i.Unit, i.Quantity, i.Per, i.Amounts }),
        }));

    // ---------- Given ----------

    // @BR-f05c-nhan-ban-phase-020: bữa thứ nhất có tên + giờ + 2 món; các bữa còn lại "Bữa 2" … "Bữa N"
    [Given("^học viên " + Q + " có phase nháp " + Q + @" với thực đơn (\d+) bữa, trong đó " + Q + @" ăn từ (\d\d:\d\d) đến (\d\d:\d\d) gồm " + Q + " " + Amount + " rồi " + Q + " " + Amount + "$")]
    public async Task DraftWithMenu(string student, string phase, int count, string meal, string start, string end,
        string food1, string quantity1, string unit1, string food2, string quantity2, string unit2)
    {
        var first = MenuApi.NewMeal(meal, start, end, await ItemAsync(food1, quantity1, unit1), await ItemAsync(food2, quantity2, unit2));
        await menus.CreateDraftAsync(student, phase, [first, .. Enumerable.Range(2, count - 1).Select(i => MenuApi.NewMeal($"Bữa {i}"))]);
    }

    // @BR-f05c-nhan-ban-phase-021: thực phẩm tạo với Protein của câu, phần số liệu còn lại theo MenuApi.Defaults
    [Given("^học viên " + Q + " có phase nháp " + Q + " với món " + Q + " " + Amount + @" tính theo Protein ([\d,]+)$")]
    public async Task DraftWithProtein(string student, string phase, string food, string quantity, string unit, string protein)
    {
        var group = MenuApi.Defaults.TryGetValue(food, out var d) ? d.Group : "Khác";
        var id = await menus.EnsureFoodAsync(food, group, unit, protein: FoodApi.Number(protein));
        await menus.CreateDraftAsync(student, phase, MenuApi.NewMeal("Bữa trưa", null, null, MenuApi.NewItem(id, FoodApi.Number(quantity))));
    }

    // @BR-f05c-nhan-ban-phase-021
    [Given(@"^sau đó coach đã sửa Protein của " + Q + @" trong thư viện thành ([\d,]+)$")]
    public async Task EditProtein(string food, string protein) =>
        Assert.Equal(HttpStatusCode.OK, (await foods.TryUpdateAsync(food, c => c with { Protein = FoodApi.Number(protein) })).StatusCode);

    // @BR-f05c-nhan-ban-phase-021
    [Given("^thực phẩm " + Q + " đang ẩn trong thư viện$")]
    public Task FoodHidden(string food) => foods.HideAsync(food);

    // @BR-f05c-nhan-ban-phase-022 @BR-f05c-nhan-ban-phase-023: Bữa sáng 07:00–08:00 (Trứng gà 2 quả, Hạnh nhân 20 gram),
    // Bữa trưa (Ức gà 200 gram, Cơm trắng 250 gram), rồi chốt làm thực đơn gốc
    [Given("^học viên " + Q + " có phase nháp " + Q + " đã chốt thực đơn gốc$")]
    public async Task DraftPinned(string student, string phase)
    {
        await menus.CreateDraftAsync(student, phase,
            MenuApi.NewMeal("Bữa sáng", "07:00", "08:00", await ItemAsync("Trứng gà", "2", "quả"), await ItemAsync("Hạnh nhân", "20", "gram")),
            MenuApi.NewMeal("Bữa trưa", null, null, await ItemAsync("Ức gà", "200", "gram"), await ItemAsync("Cơm trắng", "250", "gram")));
        await menus.PinAsync(phase);
    }

    // @BR-f05c-nhan-ban-phase-023: đổi thực phẩm giữ Id + lineage của món (như web), bỏ món khỏi bữa giữ các món khác
    [Given("^sau khi chốt, coach đã đổi " + Q + " sang " + Q + " và bỏ " + Q + " khỏi " + Q + "$")]
    public async Task SwapAndDrop(string from, string to, string dropped, string meal)
    {
        var (fromId, droppedId) = (foods.IdOf(from), foods.IdOf(dropped));
        var toId = await menus.EnsureFoodAsync(to, "gram");
        await menus.SaveMenuAsync(phases.Phase, meals => meals.Select(m => m with
        {
            Items = m.Items!
                .Where(i => !(m.Name == meal && i!.FoodId == droppedId))
                .Select(i => i!.FoodId == fromId ? i! with { FoodId = toId } : i)
                .ToList(),
        }).ToList());
    }

    // @BR-f05c-nhan-ban-phase-024
    [Given("^học viên " + Q + " có phase nháp " + Q + " với thực phẩm bổ sung " + Q + " liều " + Q + " nhóm " + Q + " dùng " + Q + ", rồi " + Q + " nhóm " + Q + "$")]
    public async Task DraftWithSupplements(string student, string phase, string name1, string dose1, string group1, string timing1,
        string name2, string group2)
    {
        await menus.CreateDraftAsync(student, phase);
        await menus.SaveSupplementsAsync(phase,
        [
            new SupplementCommand(name1, dose1, SupplementGroups[group1], timing1),
            new SupplementCommand(name2, null, SupplementGroups[group2], null),
        ]);
    }

    // @BR-f05c-nhan-ban-phase-025
    [Given("^học viên " + Q + " có phase nháp " + Q + @" với chỉ tiêu bước ([\d.]+–[\d.]+), ngủ từ (\d+) giờ, cân nặng " + Q + " và chỉ số check-in " + Q + ", " + Q + "$")]
    public async Task DraftWithTargets(string student, string phase, string steps, string sleep, string weight, string metric1, string metric2)
    {
        await menus.CreateDraftAsync(student, phase);
        var response = await phases.TrySaveAsync(phase, c => c with
        {
            Targets = new TargetsCommand(TargetText.Parse("bước", steps), TargetText.Parse("ngủ", $"từ {sleep}"), null, null, weight),
            CheckInMetrics = [TargetText.Metrics[metric1], TargetText.Metrics[metric2]],
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05c-nhan-ban-phase-025
    [Given("^học viên " + Q + " có phase nháp " + Q + " không chọn chỉ số check-in nào$")]
    public async Task DraftWithoutMetrics(string student, string phase)
    {
        await menus.CreateDraftAsync(student, phase);
        var response = await phases.TrySaveAsync(phase, c => c with { CheckInMetrics = [] });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05c-nhan-ban-phase-028: món trong "Bữa trưa"
    [Given("^học viên " + Q + " có phase nháp " + Q + " với món " + Q + " " + Amount + "$")]
    public async Task DraftWithItem(string student, string phase, string food, string quantity, string unit) =>
        await menus.CreateDraftAsync(student, phase, MenuApi.NewMeal("Bữa trưa", null, null, await ItemAsync(food, quantity, unit)));

    // @BR-f05c-nhan-ban-phase-030: xoá nguồn (Assert 204), rồi lưu bản nhân bản không còn món đó (thực đơn gốc của bản giữ nguyên)
    [Given("^coach đã xoá phase " + Q + " của học viên " + Q + " và bỏ món " + Q + " khỏi thực đơn của bản nhân bản$")]
    public async Task DeleteSourceAndDropFromClone(string phase, string owner, string food)
    {
        await clones.DeleteSourceAsync(phase);
        var target = TargetOf(clones);
        var clone = await clones.CloneOfAsync(target);
        var foodId = foods.IdOf(food);
        var meals = MenuApi.ToCommands(clone.Menu)
            .Select(m => (MealCommand?)(m with { Items = m.Items!.Where(i => i!.FoodId != foodId).ToList() }))
            .ToList();
        var response = await clones.TrySaveCloneAsync(target, c => c with { Meals = meals });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var saved = await clones.CloneOfAsync(target);
        Assert.Contains(saved.OriginalMenu!.Meals.SelectMany(m => m.Items), i => i.FoodId == foodId);
    }

    // ---------- When ----------

    // @BR-f05c-nhan-ban-phase-028: đổi thực phẩm của món trong phase nguồn (phase duy nhất của học viên nguồn), giữ Id + lineage
    [When("^coach đổi món " + Q + " trong phase của học viên " + Q + " sang " + Q + "$")]
    public async Task SwapInSource(string from, string owner, string to)
    {
        var source = Assert.Single(await phases.ListAsync(owner)).Name;
        var (fromId, toId) = (foods.IdOf(from), await menus.EnsureFoodAsync(to, "gram"));
        await menus.SaveMenuAsync(source, meals => meals
            .Select(m => m with { Items = m.Items!.Select(i => i!.FoodId == fromId ? i! with { FoodId = toId } : i).ToList() })
            .ToList());
    }

    // @BR-f05c-nhan-ban-phase-028: đọc mọi bản nhân bản ngay trước khi xoá nguồn (Then so lại với bản này)
    [When("^coach xoá phase " + Q + " của học viên " + Q + "$")]
    public async Task DeleteSource(string phase, string owner)
    {
        foreach (var target in clones.Clones.Keys)
            _beforeSourceDeleted[target] = await clones.CloneOfAsync(target);
        await clones.DeleteSourceAsync(phase);
    }

    // ---------- Then ----------

    // @BR-f05c-nhan-ban-phase-020: cùng số bữa, cùng thứ tự tên bữa như nguồn; bữa nêu tên có đúng giờ ăn và 2 món theo thứ tự
    [Then("^thực đơn phase nháp của học viên " + Q + @" có (\d+) bữa theo cùng thứ tự, trong đó " + Q + @" ăn từ (\d\d:\d\d) đến (\d\d:\d\d) gồm " + Q + " " + Amount + " rồi " + Q + " " + Amount + "$")]
    public async Task CloneMenuIs(string target, int count, string meal, string start, string end,
        string food1, string quantity1, string unit1, string food2, string quantity2, string unit2)
    {
        var clone = await clones.CloneOfAsync(target);
        var source = await phases.GetAsync(phases.Phase);
        Assert.Equal(count, clone.Menu.Meals.Count);
        Assert.Equal(source.Menu.Meals.OrderBy(m => m.Position).Select(m => m.Name), clone.Menu.Meals.OrderBy(m => m.Position).Select(m => m.Name));
        var named = clone.Menu.Meals.Single(m => m.Name == meal);
        Assert.Equal((start, end), (named.StartTime, named.EndTime));
        Assert.Equal(
            new[] { (foods.IdOf(food1), FoodApi.Number(quantity1), FoodApi.Units[unit1]), (foods.IdOf(food2), FoodApi.Number(quantity2), FoodApi.Units[unit2]) },
            named.Items.OrderBy(i => i.Position).Select(i => (i.FoodId, i.Quantity, i.Unit)));
        Assert.Equal(Shape(source.Menu), Shape(clone.Menu));
    }

    // @BR-f05c-nhan-ban-phase-020
    [Then("^thực đơn phase nháp của học viên " + Q + " chưa có bữa nào$")]
    public async Task CloneMenuEmpty(string target) => Assert.Empty((await clones.CloneOfAsync(target)).Menu.Meals);

    // @BR-f05c-nhan-ban-phase-021: bản chụp cũ (Per.Protein), không phải số liệu thư viện hiện tại
    [Then("^món " + Q + " trong phase nháp của học viên " + Q + @" tính theo Protein ([\d,]+)$")]
    public async Task CloneItemProtein(string food, string target, string protein)
    {
        var item = (await clones.CloneOfAsync(target)).Menu.Meals.SelectMany(m => m.Items).Single(i => i.FoodId == foods.IdOf(food));
        Assert.Equal(FoodApi.Number(protein), item.Per!.Protein);
        Assert.NotEqual(item.Per.Protein, (await foods.GetAsync(food)).Protein); // thư viện đã sửa sang số khác
    }

    // @BR-f05c-nhan-ban-phase-021
    [Then("^tổng kcal, Carb, Fat, Protein của ngày bằng đúng của phase nguồn$")]
    public async Task CloneTotalsEqualSource() =>
        Assert.Equal((await phases.GetAsync(phases.Phase)).Menu.Totals, (await clones.CloneOfAsync(TargetOf(clones))).Menu.Totals);

    // @BR-f05c-nhan-ban-phase-021: thực phẩm đang ẩn vẫn có trong bản nhân bản (không bị từ chối như món mới)
    [Then("^bữa " + Q + " của phase nháp của học viên " + Q + " có món " + Q + " " + Amount + "$")]
    public async Task CloneMealHasItem(string meal, string target, string food, string quantity, string unit)
    {
        var items = (await clones.CloneMealAsync(target, meal)).Items;
        Assert.Contains(items, i => i.FoodId == foods.IdOf(food) && i.Quantity == FoodApi.Number(quantity) && i.Unit == FoodApi.Units[unit]);
    }

    // @BR-f05c-nhan-ban-phase-022: so thực đơn gốc sau khi bỏ Id (bữa, giờ ăn, món, lượng, thứ tự, bản chụp)
    [Then("^thực đơn gốc của phase nháp của học viên " + Q + " giống hệt thực đơn gốc của phase " + Q + " của học viên " + Q + "$")]
    public async Task CloneOriginalEqualsSource(string target, string phase, string owner)
    {
        var source = await phases.GetAsync(phase);
        Assert.Contains(await phases.ListAsync(owner), p => p.Id == source.Id); // nguồn đúng là phase của học viên này
        var clone = await clones.CloneOfAsync(target);
        Assert.NotNull(source.OriginalMenu);
        Assert.Equal(Shape(source.OriginalMenu), Shape(clone.OriginalMenu));
        Assert.Equal(source.OriginalMenu.Totals, clone.OriginalMenu!.Totals);
    }

    // @BR-f05c-nhan-ban-phase-022
    [Then("^phase nháp của học viên " + Q + " chưa có thực đơn gốc$")]
    public async Task CloneHasNoOriginal(string target) => Assert.Null((await clones.CloneOfAsync(target)).OriginalMenu);

    // @BR-f05c-nhan-ban-phase-023: đúng một món và một bữa khác gốc, và cờ theo vị trí bằng nguồn
    [Then("^trong phase nháp của học viên " + Q + " chỉ món " + Q + " và bữa " + Q + " được đánh dấu khác gốc$")]
    public async Task CloneDiffFlags(string target, string food, string meal)
    {
        var clone = await clones.CloneOfAsync(target);
        var source = await phases.GetAsync(phases.Phase);
        Assert.Equal(new[] { foods.IdOf(food) },
            clone.Menu.Meals.SelectMany(m => m.Items).Where(i => i.DiffersFromOriginal).Select(i => i.FoodId));
        Assert.Equal(new[] { meal }, clone.Menu.Meals.Where(m => m.DiffersFromOriginal).Select(m => m.Name));

        static IEnumerable<string> Flags(PhaseDetailDto p) => p.Menu.Meals.OrderBy(m => m.Position).Select(m =>
            $"{m.Position}:{m.DiffersFromOriginal}:" + string.Join(",", m.Items.OrderBy(i => i.Position).Select(i => i.DiffersFromOriginal)));
        Assert.Equal(Flags(source), Flags(clone));
    }

    // @BR-f05c-nhan-ban-phase-024
    [Then("^phase nháp của học viên " + Q + " có thực phẩm bổ sung " + Q + " liều " + Q + " nhóm " + Q + " dùng " + Q + ", rồi " + Q + " nhóm " + Q + "$")]
    public async Task CloneSupplements(string target, string name1, string dose1, string group1, string timing1, string name2, string group2)
    {
        var supplements = (await clones.CloneOfAsync(target)).Supplements;
        Assert.Equal(
            new[] { (1, name1, (string?)dose1, SupplementGroups[group1], (string?)timing1), (2, name2, null, SupplementGroups[group2], null) },
            supplements.OrderBy(s => s.Position).Select(s => (s.Position, s.Name, s.Dose, s.Group, s.Timing)));
    }

    // @BR-f05c-nhan-ban-phase-025
    [Then("^phase nháp của học viên " + Q + @" có chỉ tiêu bước ([\d.]+–[\d.]+), ngủ từ (\d+) giờ, cân nặng " + Q + " và chỉ số check-in " + Q + ", " + Q + "$")]
    public async Task CloneTargets(string target, string steps, string sleep, string weight, string metric1, string metric2)
    {
        var clone = await clones.CloneOfAsync(target);
        Assert.Equal(TargetText.Expected("bước", steps), clone.Targets.Steps);
        Assert.Equal(TargetText.Expected("ngủ", $"từ {sleep}"), clone.Targets.Sleep);
        Assert.Null(clone.Targets.Water);
        Assert.Null(clone.Targets.Salt);
        Assert.Equal(weight, clone.Targets.Weight);
        Assert.Equal(new[] { TargetText.Metrics[metric1], TargetText.Metrics[metric2] }.Order(), clone.CheckInMetrics.Select(m => m.Code).Order());
    }

    // @BR-f05c-nhan-ban-phase-025: không nhận 4 chỉ số mặc định của phase mới
    [Then("^phase nháp của học viên " + Q + " không có chỉ số check-in nào$")]
    public async Task CloneNoMetrics(string target) => Assert.Empty((await clones.CloneOfAsync(target)).CheckInMetrics);

    // @BR-f05c-nhan-ban-phase-028
    [Then("^bản của học viên " + Q + " vẫn có món " + Q + " " + Amount + "$")]
    public async Task CloneStillHasItem(string target, string food, string quantity, string unit)
    {
        var items = (await clones.CloneOfAsync(target)).Menu.Meals.SelectMany(m => m.Items).ToList();
        Assert.Contains(items, i => i.FoodId == foods.IdOf(food) && i.Quantity == FoodApi.Number(quantity) && i.Unit == FoodApi.Units[unit]);
        Assert.DoesNotContain(items, i => i.Name != food); // món đã đổi ở nguồn không lan sang bản
    }

    // @BR-f05c-nhan-ban-phase-028: bản vẫn đọc được (200) và trọn nội dung như ngay trước khi xoá nguồn
    [Then("^học viên " + Q + " vẫn có phase nháp " + Q + " với đủ nội dung đã nhân bản$")]
    public async Task CloneIntactAfterSourceDeleted(string target, string phase)
    {
        var after = await clones.CloneOfAsync(target);
        Assert.Equal((phase, "Draft"), (after.Name, after.Status));
        Assert.Equal(JsonSerializer.Serialize(_beforeSourceDeleted[target]), JsonSerializer.Serialize(after));
        Assert.Equal(HttpStatusCode.NotFound, await phases.GetStatusAsync(phase)); // nguồn đã bị xoá thật
    }
}
```

- [ ] **Step 9: Chạy acceptance — 14 pickle của Task 3 xanh, còn 5 thiếu step**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "Category=BR-f05c-nhan-ban-phase-020|Category=BR-f05c-nhan-ban-phase-021|Category=BR-f05c-nhan-ban-phase-022|Category=BR-f05c-nhan-ban-phase-023|Category=BR-f05c-nhan-ban-phase-024|Category=BR-f05c-nhan-ban-phase-025|Category=BR-f05c-nhan-ban-phase-028|Category=BR-f05c-nhan-ban-phase-030"`
Expected: PASS — 14 test (BR-020 ×2, 021 ×2, 022 ×2, 023, 024, 025 ×2, 028 ×2, 030 ×2).

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "Category!=web&Category!=manual"`
Expected: FAIL đúng 5 scenario `@api` với lỗi missing step (`coach tìm phase để nhân bản với từ khoá …`, `kết quả tìm …`, `không phase nào và không học viên nào …`) của BR-001 (1), BR-002 (2), BR-003 (2) — Task 5 bind; mọi scenario khác (F01…F05b + F05c Task 1/2/3) PASS. Lỗi khác "missing step" phải sửa trước khi đi tiếp.

- [ ] **Step 10: Chạy suite backend (trừ acceptance thiếu step của Task 5)**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests && dotnet test tests/Coaching.Application.Tests && dotnet test tests/Coaching.Api.IntegrationTests`
Expected: PASS toàn bộ (gồm hồi quy `FoodInUseTests`, `OriginalMenuApiTests`, `PhaseMenuApiTests`, `PhaseSupplementApiTests`, `PhaseTargetApiTests`, `ExerciseInUseTests`). `git status database/` sạch (ADR-008 — không changeset).

- [ ] **Step 11: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Plans/Meal.cs backend/src/Coaching.Domain/Plans/MealItem.cs \
  backend/src/Coaching.Domain/Plans/OriginalMeal.cs backend/src/Coaching.Domain/Plans/OriginalMealItem.cs backend/src/Coaching.Domain/Plans/PhaseSupplement.cs \
  backend/tests/Coaching.Domain.Tests/Plans/PhaseCloneTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs \
  backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs backend/tests/Coaching.Acceptance/Steps/PhaseCloneMenuSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): F05c nhân bản phase — chép thực đơn, thực đơn gốc (remap lineage), thực phẩm bổ sung, chỉ tiêu, check-in

BR-f05c-nhan-ban-phase-020…025, 028, 030; ADR-f05c-nhan-ban-phase-002.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```


### Task 4: Đọc nguồn "đã lưu gần nhất", ghi trọn vẹn, map FK dùng chung, phân quyền nhân bản

**Files:**
- Create: `backend/src/Coaching.Application/Plans/PhaseWriteErrors.cs`.
- Modify: `backend/src/Coaching.Application/Plans/Commands/ClonePhase.cs` (kiểm Version + catch FK), `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` (dùng `PhaseWriteErrors`, không đổi hành vi), `backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` (+ `GetVersionAsync`), `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` (+ `GetVersionAsync`).
- Test: Create `backend/tests/Coaching.Application.Tests/Plans/{PlanFakes,ClonePhaseHandlerTests}.cs`; extend `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs`. Hồi quy: `PhaseSaveTests`, `PhaseNutritionSaveTests`, `FoodInUseTests`, `ExerciseInUseTests` vẫn xanh (map FK 547 của `SavePhaseHandler`).

**Interfaces:**
- Consumes: Task 1 `ClonePhaseHandler` (thứ tự kiểm), `PhaseCloneRequests`; F05a `IPhaseRepository.GetAsync` (split query, lọc CoachId), `Phase.Version` (`byte[]`, rowversion), `PhaseErrors.VersionConflict/ExerciseUnavailable/FoodUnavailable/NotFound`, `ReferenceConstraintException.ConstraintName`; integration `ExerciseRequests.NewCoachAsync`, `ExerciseRequests.StudentClientAsync`, `PhaseRequests.CountAsync`.
- Produces:
  ```csharp
  // Domain/Plans/IPhaseRepository.cs — @ADR-f05c-nhan-ban-phase-006
  Task<byte[]?> GetVersionAsync(Guid id, Guid coachId, CancellationToken ct = default);   // Select(p => p.Version), lọc CoachId, AsNoTracking; null = không còn / coach khác
  // Application/Plans/PhaseWriteErrors.cs — @ADR-f05c-nhan-ban-phase-006
  internal static class PhaseWriteErrors
  {
      public static Error FromReferenceConstraint(ReferenceConstraintException e); // ConstraintName kết thúc "_Foods_FoodId" → PhaseErrors.FoodUnavailable; còn lại → PhaseErrors.ExerciseUnavailable
  }
  // ClonePhaseHandler (Task 4 chèn, chữ ký không đổi):
  //   sau phases.GetAsync(source): v = phases.GetVersionAsync(id, coach.Id); v null → 404 phase.not_found;
  //   v khác source.Version → nạp lại nguồn MỘT lần (không dùng lại entity đã track — writer kiểm identity resolution của PhaseRepository.GetAsync, ghi lệch nếu phải detach) rồi so lại; vẫn khác → 409 phase.version_conflict
  //   SaveChanges: catch ReferenceConstraintException e → PhaseWriteErrors.FromReferenceConstraint(e)
  // Application.Tests/Plans/PlanFakes.cs (internal, dùng chung Task 4 + Task 5)
  internal sealed class FakePhaseRepository : IPhaseRepository   // Phases list; Queue<byte[]?> Versions cho GetVersionAsync; GetCalls đếm số lần GetAsync; Added
  internal sealed class FakeStudentRepository : IStudentRepository // Students list + Summaries; member không dùng → NotImplementedException
  internal sealed class FakeProgramRepository : IProgramRepository
  internal sealed class FakeCoachRepository : ICoachRepository; internal sealed class FakeCurrentUser(Guid? userId) : ICurrentUser
  internal sealed class FakeUnitOfWork : IUnitOfWork            // SaveCount; Throw = exception ép lỗi
  internal static class PlanFakes { static (CurrentCoach Coach, Guid CoachId) CurrentCoach(); }
  ```

**Owns:** `@BR-f05c-nhan-ban-phase-026` | `@ADR-f05c-nhan-ban-phase-006`
Covers NFR: `NFR-f05c-nhan-ban-phase-003` (phase nguồn của coach khác → 404 `phase.not_found`, không tạo phase; học viên đích của coach khác → 404; client học viên → 403 — OQ-10), `NFR-f05c-nhan-ban-phase-004` (trọn vẹn).

Ghi chú bind step: task này không bind step Reqnroll mới — BR-026 chỉ có scenario `@manual` ("Thay đổi chưa lưu của phase nguồn không được chép"), phủ bằng `ClonePhaseHandlerTests` + `BR026_Clone_copies_the_latest_saved_version_of_the_source`. Số scenario `@api` thiếu step giữ nguyên 5.

**Lệch / Giả định (ghi rõ cho reviewer):**
- **Identity resolution (đã kiểm `PhaseRepository.GetAsync`):** truy vấn có tracking; nạp lại cùng phase trong cùng `DbContext` sẽ KHÔNG ghi đè giá trị của entity đang track (EF giữ bản cũ, chỉ gắn thêm dòng con mới, không bỏ dòng đã xoá) → nạp lại sẽ ra đồ thị lẫn cũ/mới. Lệch: `PhaseRepository.GetAsync` bỏ theo dõi (Detached) đồ thị của chính phase đó nếu đang được track trước khi truy vấn (`Forget(id)`), để lần nạp lại dựng entity mới từ DB. Với mọi lời gọi hiện có (`SavePhase`, `DeletePhase`, `GetPhase` — mỗi request nạp một lần) đây là no-op. Không thêm member nào vào `IPhaseRepository` ngoài `GetVersionAsync`.
- Kiểm Version (ADR-006) đặt trong private method `LatestSavedAsync` của `ClonePhaseHandler`, chèn ngay sau khi nạp nguồn (trước kiểm học viên Ended) — thứ tự ADR-003 giữ nguyên với các lỗi đã có: học viên lạ → nguồn lạ (gồm `GetVersionAsync` null = nguồn vừa bị xoá) → Version (409 `phase.version_conflict` chỉ khi khác 2 lần liên tiếp) → Ended → … So Version bằng `SequenceEqual` (rowversion `byte[]`).
- `FakePhaseRepository` (Application.Tests) trả phase theo **lần nạp** chứ không theo Id: lần nạp thứ k trả `Phases[k-1]` (hết danh sách → phần tử cuối), khác coach → null — để test "tạo bản từ lần nạp 2" dùng hai `Phase` khác tên (Domain không cho đặt Id). `GetVersionAsync` lấy lần lượt từ `Versions` (hết → `[]`, bằng `Version` rỗng của phase dựng bằng `CreateDraft`).
- FK 547 lúc ghi được dựng THẬT ở integration bằng `ExerciseRequests.WithRace<T>` (như `MealItemApiTests` F05b): ngay trước khi lưu dòng `MealItem`/`SessionExercise` mới của bản nhân bản, một kết nối khác xoá phase nguồn (cascade) rồi xoá thực phẩm/bài → INSERT của bản đụng FK → 400 `plan.food_unavailable` / `plan.exercise_unavailable`, không còn dòng `Phases`/`Programs` mới (NFR-004). Application test với `FakeUnitOfWork.Throw` phủ nhánh map lỗi.
- Phân quyền: Task 1 đã có test "học viên đích của coach thứ hai → 404" và "client học viên → 403"; task này thêm "phase nguồn của coach thứ hai → 404 `phase.not_found`" và kiểm KHÔNG có dòng `Phases`/`Programs` mới cho cả hai ca coach khác (NFR-003, OQ-10).
- `PhaseCloneApiTests` do Task 1 tạo (`[Collection(ApiCollection.Name)] public sealed class PhaseCloneApiTests(ApiFactory factory)`); task này THÊM member có tiền tố `Atomic…`/`NFR…`.

- [ ] **Step 1: Tạo fake dùng chung cho Application test của Plans**

Create `backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Domain.Coaches;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

/// <summary>
/// Kho phase giả (F05c Task 4, Task 5 mở rộng). Lần nạp thứ k (<see cref="GetAsync"/>) trả <see cref="Phases"/>[k-1] (hết danh sách → phần
/// tử cuối) — không so Id vì Domain không cho đặt Id; phase của coach khác → null. <see cref="Versions"/>: kết quả lần lượt của
/// <see cref="GetVersionAsync"/> (hết → <c>[]</c> = Version rỗng của phase dựng bằng CreateDraft).
/// </summary>
internal sealed class FakePhaseRepository : IPhaseRepository
{
    public List<Phase> Phases { get; } = [];

    public Queue<byte[]?> Versions { get; } = new();

    public List<Phase> Added { get; } = [];

    /// <summary>Phase Đã lên lịch / Đang chạy của chương trình đích (cho PhaseOverlap); mặc định rỗng.</summary>
    public List<Phase> Published { get; } = [];

    public int GetCalls { get; private set; }

    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default)
    {
        GetCalls++;
        var phase = Phases.Count == 0 ? null : Phases[Math.Min(GetCalls, Phases.Count) - 1];
        return Task.FromResult(phase is not null && phase.CoachId == coachId ? phase : null);
    }

    public Task<byte[]?> GetVersionAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<byte[]?>(Versions.Count > 0 ? Versions.Dequeue() : []);

    public Task<IReadOnlyList<Phase>> ListPublishedInProgramAsync(Guid programId, Guid exceptPhaseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(Published.Where(p => p.ProgramId == programId && p.Id != exceptPhaseId).ToList());

    public void Add(Phase p) => Added.Add(p);

    public Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<bool> UsesExerciseAsync(Guid exerciseId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<bool> UsesFoodAsync(Guid foodId, CancellationToken ct = default) => throw new NotImplementedException();

    public void Remove(Phase p) => throw new NotImplementedException();
}

/// <summary>Học viên giả: <see cref="Students"/> cho GetAsync (lọc coach), <see cref="Summaries"/> cho ListAsync (Task 5).</summary>
internal sealed class FakeStudentRepository : IStudentRepository
{
    public List<Student> Students { get; } = [];

    public List<StudentSummary> Summaries { get; } = [];

    public Task<Student?> GetAsync(Guid id, Guid coachId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Students.SingleOrDefault(s => s.Id == id && s.CoachId == coachId));

    public Task<IReadOnlyList<StudentSummary>> ListAsync(Guid coachId, string normalizedQuery, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StudentSummary>>(Summaries.ToList());

    public Task<Student?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    public Task<Student?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();

    public Task<Student?> GetTrackedByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    public void Add(Student student) => throw new NotImplementedException();
}

internal sealed class FakeProgramRepository : IProgramRepository
{
    public List<Program> Programs { get; } = [];

    public Task<Program?> FindByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        Task.FromResult(Programs.SingleOrDefault(p => p.StudentId == studentId && p.CoachId == coachId));

    public void Add(Program p) => Programs.Add(p);
}

internal sealed class FakeCoachRepository(params Coach[] coaches) : ICoachRepository
{
    private readonly List<Coach> _coaches = [.. coaches];

    public Task<Coach?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_coaches.SingleOrDefault(c => c.UserId == userId));

    public void Add(Coach coach) => _coaches.Add(coach);
}

internal sealed class FakeCurrentUser(Guid? userId) : ICurrentUser
{
    public bool IsAuthenticated => userId is not null;
    public Guid? UserId => userId;
    public string? Email => null;
    public string? FullName => null;
    public bool IsInRole(string role) => false;
}

/// <summary>Đếm số lần SaveChanges; <see cref="Throw"/> khác null → ném lỗi đó thay vì lưu (ép lỗi FK 547…).</summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Exception? Throw { get; set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (Throw is not null)
            throw Throw;
        SaveCount++;
        return Task.FromResult(1);
    }

    public Task<Result<T>> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken = default) => operation(cancellationToken);
}

internal static class PlanFakes
{
    /// <summary>Coach đang đăng nhập (seed giả) — trả kèm Id coach để dựng học viên / phase của coach đó.</summary>
    public static (CurrentCoach Coach, Guid CoachId) CurrentCoach()
    {
        var userId = Guid.NewGuid();
        var coach = Coach.Create(userId, "Coach Duobexiuuu", Email.Create("coach@duobexiuuu.vn"));
        return (new CurrentCoach(new FakeCoachRepository(coach), new FakeCurrentUser(userId)), coach.Id);
    }

    public static Student Student(Guid coachId, string fullName = "Phạm Hoàng Quân") =>
        Coaching.Domain.Students.Student.Create(coachId, Guid.NewGuid(), fullName,
            Email.Create($"s{Guid.NewGuid():N}@test.local"), DateTimeOffset.UnixEpoch);

    public static Phase Phase(Guid coachId, string name = "PPL + Upper") =>
        Coaching.Domain.Plans.Phase.CreateDraft(Guid.NewGuid(), coachId, Guid.NewGuid(),
            new PhaseInfo(name, new DateOnly(2026, 11, 10), 4, 4, null, null));
}
```
(`PhaseOverlap.FindAsync` của F05a gọi `ListPublishedInProgramAsync` — fake trả `Published`. Task 5 thêm `ListByCoachAsync` vào `FakePhaseRepository` khi thêm member vào interface.)

- [ ] **Step 2: Viết Application test cho đọc nguồn "đã lưu gần nhất", map FK, thứ tự kiểm (RED)**

Create `backend/tests/Coaching.Application.Tests/Plans/ClonePhaseHandlerTests.cs`:
```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class ClonePhaseHandlerTests
{
    private static readonly DateOnly Start = new(2026, 12, 8);

    private readonly FakePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Guid _coachId;
    private readonly ClonePhaseHandler _handler;

    public ClonePhaseHandlerTests()
    {
        var (coach, coachId) = PlanFakes.CurrentCoach();
        _coachId = coachId;
        _handler = new ClonePhaseHandler(coach, _students, _programs, _phases, _unitOfWork);
    }

    private Student Target()
    {
        var student = PlanFakes.Student(_coachId);
        _students.Students.Add(student);
        return student;
    }

    private Phase Source(string name = "PPL + Upper")
    {
        var phase = PlanFakes.Phase(_coachId, name);
        _phases.Phases.Add(phase);
        return phase;
    }

    private Task<Result<Coaching.Application.Plans.PhaseDetailDto>> CloneAsync(Guid studentId, Guid? sourceId, DateOnly? start = null) =>
        _handler.HandleAsync(studentId, new ClonePhaseCommand(sourceId, start ?? Start));

    // @BR-f05c-nhan-ban-phase-026 @ADR-f05c-nhan-ban-phase-006: Version vừa nạp bằng Version đang lưu → nạp nguồn đúng một lần, tạo bản
    [Fact]
    public async Task ADR006_Same_version_loads_the_source_once_and_creates_the_clone()
    {
        var target = Target();
        var source = Source();

        var result = await CloneAsync(target.Id, source.Id);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(1, _phases.GetCalls);
        Assert.Equal(1, _unitOfWork.SaveCount);
        var clone = Assert.Single(_phases.Added);
        Assert.Equal((target.Id, "PPL + Upper", PhaseStatus.Draft), (clone.StudentId, clone.Name, clone.Status));
    }

    // @BR-f05c-nhan-ban-phase-026 @ADR-f05c-nhan-ban-phase-006: nguồn vừa được lưu ở nơi khác giữa lúc nạp (Version khác) → nạp lại
    // một lần; Version bằng sau khi nạp lại → bản nhân bản dựng từ lần nạp thứ hai (nội dung đã lưu gần nhất)
    [Fact]
    public async Task BR026_Changed_version_reloads_once_and_clones_the_latest_saved_source()
    {
        var target = Target();
        var first = Source("PPL + Upper");
        Source("PPL + Upper (lưu lần 2)");
        _phases.Versions.Enqueue([1]);
        _phases.Versions.Enqueue([]);

        var result = await CloneAsync(target.Id, first.Id);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(2, _phases.GetCalls);
        Assert.Equal("PPL + Upper (lưu lần 2)", Assert.Single(_phases.Added).Name);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    // @BR-f05c-nhan-ban-phase-026 @ADR-f05c-nhan-ban-phase-006: Version vẫn khác sau khi nạp lại → 409, không tạo gì
    [Fact]
    public async Task BR026_Version_still_changing_after_reload_returns_conflict_and_creates_nothing()
    {
        var target = Target();
        var source = Source();
        _phases.Versions.Enqueue([1]);
        _phases.Versions.Enqueue([2]);

        var result = await CloneAsync(target.Id, source.Id);

        Assert.Equal("phase.version_conflict", result.Error!.Code);
        Assert.Equal(ErrorKind.Conflict, result.Error.Kind);
        Assert.Equal(2, _phases.GetCalls);
        Assert.Empty(_phases.Added);
        Assert.Empty(_programs.Programs);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    // @ADR-f05c-nhan-ban-phase-006: nguồn vừa bị xoá (không còn Version) → 404 phase.not_found
    [Fact]
    public async Task ADR006_Source_deleted_after_loading_returns_not_found()
    {
        var target = Target();
        var source = Source();
        _phases.Versions.Enqueue(null);

        var result = await CloneAsync(target.Id, source.Id);

        Assert.Equal("phase.not_found", result.Error!.Code);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    // @ADR-f05c-nhan-ban-phase-006 NFR-f05c-nhan-ban-phase-004: thực phẩm bị xoá giữa lúc đọc và lúc ghi (FK …_Foods_FoodId) → 400
    // plan.food_unavailable (lần lưu duy nhất bị huỷ trọn)
    [Fact]
    public async Task ADR006_Food_reference_violation_maps_to_food_unavailable()
    {
        var target = Target();
        var source = Source();
        _unitOfWork.Throw = new ReferenceConstraintException(new InvalidOperationException("547"), "FK_PhaseMealItems_Foods_FoodId");

        var result = await CloneAsync(target.Id, source.Id);

        Assert.Equal("plan.food_unavailable", result.Error!.Code);
    }

    // @ADR-f05c-nhan-ban-phase-006: FK khác (bài tập) hoặc không đọc được tên FK → plan.exercise_unavailable
    [Theory]
    [InlineData("FK_PhaseSessionExercises_Exercises_ExerciseId")]
    [InlineData(null)]
    public async Task ADR006_Other_reference_violation_maps_to_exercise_unavailable(string? constraint)
    {
        var target = Target();
        var source = Source();
        _unitOfWork.Throw = new ReferenceConstraintException(new InvalidOperationException("547"), constraint);

        var result = await CloneAsync(target.Id, source.Id);

        Assert.Equal("plan.exercise_unavailable", result.Error!.Code);
    }

    // @ADR-f05c-nhan-ban-phase-003: học viên lạ báo trước nguồn lạ
    [Fact]
    public async Task ADR003_Unknown_student_is_reported_before_unknown_source()
    {
        var result = await CloneAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal("student.not_found", result.Error!.Code);
    }

    // @ADR-f05c-nhan-ban-phase-003: nguồn lạ (kể cả sourcePhaseId null) báo trước học viên đã kết thúc
    [Fact]
    public async Task ADR003_Unknown_source_is_reported_before_ended_student()
    {
        var target = Target();
        target.ChangeCoachingStatus(CoachingStatus.Ended, "Kết thúc chương trình", Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        Assert.Equal("phase.not_found", (await CloneAsync(target.Id, Guid.NewGuid())).Error!.Code);
        Assert.Equal("phase.not_found", (await _handler.HandleAsync(target.Id, new ClonePhaseCommand(null, Start))).Error!.Code);
    }

    // @ADR-f05c-nhan-ban-phase-003: học viên đã kết thúc báo trước thiếu ngày bắt đầu; thiếu ngày → DomainException phase.start_required
    [Fact]
    public async Task ADR003_Ended_student_is_reported_before_missing_start_date()
    {
        var ended = Target();
        ended.ChangeCoachingStatus(CoachingStatus.Ended, "Kết thúc chương trình", Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        var active = Target();
        var source = Source();

        var endedResult = await _handler.HandleAsync(ended.Id, new ClonePhaseCommand(source.Id, null));
        var missing = await Assert.ThrowsAsync<DomainException>(() =>
            _handler.HandleAsync(active.Id, new ClonePhaseCommand(source.Id, null)));

        Assert.Equal("phase.student_ended", endedResult.Error!.Code);
        Assert.Equal("phase.start_required", missing.Code);
        Assert.Empty(_phases.Added);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }
}
```

- [ ] **Step 3: Chạy Application test — thấy FAIL**

Run: `cd backend && dotnet test tests/Coaching.Application.Tests --filter "FullyQualifiedName~ClonePhaseHandlerTests"`
Expected: FAIL — `BR026_Changed_version_…` (GetCalls = 1, bản mang tên lần nạp 1), `BR026_Version_still_changing_…` (tạo bản thay vì 409), `ADR006_Source_deleted_…` (tạo bản thay vì 404), `ADR006_Food_reference_…` và `ADR006_Other_reference_…` ×2 (`ReferenceConstraintException` không được bắt). PASS sẵn (hành vi Task 1): `ADR006_Same_version_…`, ba test `ADR003_…`. (`FakePhaseRepository.GetVersionAsync` là method thừa so với interface lúc này — vẫn biên dịch; Step 4 đưa nó vào `IPhaseRepository`.)

- [ ] **Step 4: Thêm `GetVersionAsync` vào kho phase**

`backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` — thêm ngay dưới `GetForUpdateAsync`:
```csharp
    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-026: Version (rowversion) đang lưu của phase, chỉ đọc một cột; null = phase
    /// không còn hoặc thuộc coach khác. Nhân bản so với Version của nguồn vừa nạp để chắc nội dung chép là bản đã lưu gần nhất.
    /// </summary>
    Task<byte[]?> GetVersionAsync(Guid id, Guid coachId, CancellationToken ct = default);
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — (1) thay `GetAsync` bằng bản có `Forget(id)` ở đầu, (2) thêm `GetVersionAsync` và `Forget` ngay dưới `GetForUpdateAsync`:
```csharp
    // NFR-f05a-phase-buoi-tap-002: lọc CoachId. @ADR-f05b-thuc-don-chi-tieu-013: buổi→bài và bữa nạp bằng split query (tránh tích
    // Descartes giữa các nhánh — NFR-f05b-thuc-don-chi-tieu-001); Task 2 thêm món; Task 4/5 thêm thực đơn gốc, thực phẩm bổ sung
    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default)
    {
        Forget(id); // @ADR-f05c-nhan-ban-phase-006: nạp lại = dựng đồ thị mới từ DB, không dùng lại entity đang track
        return db.Phases
            .Include(p => p.Sessions).ThenInclude(s => s.Exercises)
            .Include(p => p.Meals).ThenInclude(m => m.Items)
            // @ADR-f05b-thuc-don-chi-tieu-013: bữa gốc → món gốc, truy vấn tách riêng
            .Include(p => p.OriginalMeals).ThenInclude(m => m.Items)
            .Include(p => p.Supplements) // @ADR-f05b-thuc-don-chi-tieu-013
            .AsSplitQuery()
            .SingleOrDefaultAsync(p => p.Id == id && p.CoachId == coachId, ct);
    }
```
```csharp
    // @ADR-f05c-nhan-ban-phase-006: một cột, không track, lọc CoachId (NFR-f05c-nhan-ban-phase-003)
    public async Task<byte[]?> GetVersionAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.Id == id && p.CoachId == coachId)
            .Select(p => p.Version)
            .SingleOrDefaultAsync(ct);

    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-006: phase đang được track trong DbContext này (đã nạp trước đó) thì bỏ theo dõi cả đồ thị — identity
    /// resolution của EF giữ nguyên giá trị cũ của entity đang track khi truy vấn lại, nên nạp lại nguồn (Version vừa đổi) sẽ ra bản lẫn
    /// cũ/mới. Mỗi request khác (lưu, xoá, đọc) chỉ nạp một lần → no-op.
    /// </summary>
    private void Forget(Guid id)
    {
        var phase = db.ChangeTracker.Entries<Phase>().Select(e => e.Entity).FirstOrDefault(p => p.Id == id);
        if (phase is null)
            return;

        IEnumerable<object> graph =
        [
            .. phase.Sessions.SelectMany(s => s.Exercises), .. phase.Sessions,
            .. phase.Meals.SelectMany(m => m.Items), .. phase.Meals,
            .. phase.OriginalMeals.SelectMany(m => m.Items), .. phase.OriginalMeals,
            .. phase.Supplements, phase,
        ];
        foreach (var entity in graph)
            db.Entry(entity).State = EntityState.Detached;
    }
```

- [ ] **Step 5: Gom map lỗi FK 547 vào `PhaseWriteErrors` (dùng chung lưu nháp và nhân bản)**

Create `backend/src/Coaching.Application/Plans/PhaseWriteErrors.cs`:
```csharp
using Coaching.Application.Common;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f05c-nhan-ban-phase-006 @ADR-f05b-thuc-don-chi-tieu-012: lần ghi phase (lưu nháp, nhân bản) vi phạm khoá ngoại (SQL 547) vì
/// bài / thực phẩm bị xoá khỏi thư viện giữa lúc đọc và lúc ghi → lỗi nghiệp vụ 400, lần ghi bị huỷ trọn (NFR-f05c-nhan-ban-phase-004).
/// </summary>
internal static class PhaseWriteErrors
{
    public static Error FromReferenceConstraint(ReferenceConstraintException e)
    {
        ArgumentNullException.ThrowIfNull(e);
        // FK_PhaseMealItems_Foods_FoodId / FK_PhaseOriginalMealItems_Foods_FoodId → thực phẩm; còn lại (bài tập, không đọc được tên) → bài tập
        return e.ConstraintName?.EndsWith("_Foods_FoodId", StringComparison.Ordinal) == true
            ? PhaseErrors.FoodUnavailable
            : PhaseErrors.ExerciseUnavailable;
    }
}
```

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` — thay hai khối `catch (ReferenceConstraintException …)` cuối `HandleAsync` bằng một khối (không đổi hành vi — F05a/F05b test hồi quy giữ nguyên):
```csharp
        catch (ReferenceConstraintException e)
        {
            // @ADR-f05b-thuc-don-chi-tieu-012 @ADR-f05c-nhan-ban-phase-006: bài / thực phẩm bị xoá giữa lúc kiểm và lúc ghi (FK SQL 547)
            return PhaseWriteErrors.FromReferenceConstraint(e);
        }
```

- [ ] **Step 6: `ClonePhaseHandler` — đọc nguồn "đã lưu gần nhất" và bọc lần ghi**

`backend/src/Coaching.Application/Plans/Commands/ClonePhase.cs` — `ClonePhaseCommand`, chữ ký handler và các bước của Task 1 giữ nguyên; thêm (1) gọi `LatestSavedAsync` ngay sau khi nạp nguồn, (2) `try/catch` quanh `SaveChangesAsync`, (3) private method `LatestSavedAsync`. `HandleAsync` sau bước này:
```csharp
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid studentId, ClonePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05c-nhan-ban-phase-005 NFR-f05c-nhan-ban-phase-003: học viên của coach khác coi như không tồn tại
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        // NFR-f05c-nhan-ban-phase-003 @ADR-f05c-nhan-ban-phase-003: phase nguồn của coach khác coi như không tồn tại
        if (command.SourcePhaseId is not { } sourceId || await phases.GetAsync(sourceId, coach.Id, ct) is not { } loaded)
            return PhaseErrors.NotFound;

        // @BR-f05c-nhan-ban-phase-026 @ADR-f05c-nhan-ban-phase-006: nội dung đã lưu gần nhất tại thời điểm nhân bản
        var latest = await LatestSavedAsync(loaded, coach.Id, ct);
        if (!latest.IsSuccess)
            return latest.Error!;
        var source = latest.Value;

        // @BR-f05c-nhan-ban-phase-006
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @BR-f05c-nhan-ban-phase-009: bản nhân bản thuộc chương trình của học viên đích (tạo ngầm nếu chưa có)
        var program = await programs.FindByStudentAsync(student.Id, coach.Id, ct);
        if (program is null)
        {
            program = Program.Create(coach.Id, student.Id);
            programs.Add(program);
        }

        // @BR-f05c-nhan-ban-phase-010 → 400 phase.start_required (DomainException), chưa ghi gì
        var clone = source.CloneTo(program.Id, coach.Id, student.Id, command.StartDate);

        // @BR-f05c-nhan-ban-phase-012 @BR-f05c-nhan-ban-phase-013
        if (await PhaseOverlap.FindAsync(phases, clone, ct) is { } overlap)
            return overlap;

        phases.Add(clone);
        try
        {
            // NFR-f05c-nhan-ban-phase-004: một SaveChanges (một transaction) — lỗi thì không còn dòng Programs / Phases mới
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ReferenceConstraintException e)
        {
            return PhaseWriteErrors.FromReferenceConstraint(e); // @ADR-f05c-nhan-ban-phase-006
        }

        return PhaseDetailDto.From(clone);
    }

    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-026: Version đang lưu (đọc một cột) bằng Version của nguồn vừa nạp → nguồn là
    /// bản đã lưu gần nhất (các truy vấn split không lẫn lần lưu khác). Khác → nạp lại một lần rồi so lại; vẫn khác → 409
    /// phase.version_conflict. Không còn Version (nguồn vừa bị xoá) → 404 phase.not_found.
    /// </summary>
    private async Task<Result<Phase>> LatestSavedAsync(Phase loaded, Guid coachId, CancellationToken ct)
    {
        var current = loaded;
        for (var attempt = 1; ; attempt++)
        {
            if (await phases.GetVersionAsync(current.Id, coachId, ct) is not { } saved)
                return PhaseErrors.NotFound;
            if (saved.AsSpan().SequenceEqual(current.Version))
                return current;
            if (attempt == 2)
                return PhaseErrors.VersionConflict;
            if (await phases.GetAsync(current.Id, coachId, ct) is not { } reloaded)
                return PhaseErrors.NotFound;
            current = reloaded;
        }
    }
```
Thêm `@ADR-f05c-nhan-ban-phase-006` vào `<summary>` của class (giữ chữ của Task 1). Các `using` của Task 1 (`Coaching.Application.Common`, `Coaching.Domain.Plans`, `Coaching.Domain.Students`, …) đã đủ cho `ReferenceConstraintException`, `Program`, `CoachingStatus`.

- [ ] **Step 7: Chạy Application test + hồi quy lưu nháp — thấy PASS**

Run: `cd backend && dotnet test tests/Coaching.Application.Tests`
Expected: PASS — 10 test `ClonePhaseHandlerTests` (Theory 2 dòng) và mọi test Application cũ.

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~PhaseSaveTests|FullyQualifiedName~PhaseNutritionSaveTests|FullyQualifiedName~FoodInUseTests|FullyQualifiedName~ExerciseInUseTests|FullyQualifiedName~MealItemApiTests|FullyQualifiedName~PhaseCrudTests"`
Expected: PASS — map FK 547 của `SavePhaseHandler` không đổi (`ADR012_Food_deleted_while_saving_maps_to_food_unavailable`, `ADR012_Exercise_deleted_while_saving_still_maps_to_exercise_unavailable`), `Forget` là no-op với lưu/đọc/xoá.

- [ ] **Step 8: Integration test — phân quyền coach khác, trọn vẹn khi bị từ chối / lỗi FK lúc ghi, nội dung đã lưu gần nhất**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs` — thêm `using Coaching.Api.IntegrationTests.Exercises;`, `using Coaching.Api.IntegrationTests.Foods;`, `using Coaching.Domain.Plans;`, `using Coaching.Infrastructure.Persistence;`, `using Microsoft.EntityFrameworkCore;`, `using Microsoft.Extensions.DependencyInjection;` (nếu chưa có), rồi THÊM vào cuối class:
```csharp
    // ===== Task 4: phân quyền, trọn vẹn, nội dung đã lưu gần nhất =====

    private static readonly DateOnly AtomicStart = new(2026, 12, 8);

    private Task<int> AtomicPhasesOfAsync(Guid studentId) =>
        PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [Phases] WHERE [StudentId] = {studentId}");

    private Task<int> AtomicProgramsOfAsync(Guid studentId) =>
        PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] = {studentId}");

    // NFR-f05c-nhan-ban-phase-003 (OQ-10): phase nguồn của coach khác = không tồn tại → 404 phase.not_found, không tạo chương trình/phase
    [Fact]
    public async Task NFR003_Source_phase_of_another_coach_is_not_found_and_nothing_is_created()
    {
        var admin = await factory.AdminClientAsync();
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var foreignStudent = await StudentRequests.CreateAsync(otherCoach, "Học viên coach khác");
        var foreignPhase = await PhaseRequests.CreateAsync(otherCoach, foreignStudent.Id);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, foreignPhase.Id, AtomicStart);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(0, await AtomicPhasesOfAsync(target.Id));
        Assert.Equal(0, await AtomicProgramsOfAsync(target.Id));
        Assert.Equal(1, await AtomicPhasesOfAsync(foreignStudent.Id)); // nguồn của coach khác không bị đụng tới
    }

    // NFR-f05c-nhan-ban-phase-003: học viên đích của coach khác → 404 student.not_found, học viên đó không có chương trình/phase mới
    [Fact]
    public async Task NFR003_Target_of_another_coach_gets_no_program_or_phase()
    {
        var admin = await factory.AdminClientAsync();
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var foreignStudent = await StudentRequests.CreateAsync(otherCoach, "Học viên coach khác");
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var source = await PhaseRequests.CreateAsync(admin, owner.Id);

        var response = await PhaseCloneRequests.CloneAsync(admin, foreignStudent.Id, source.Id, AtomicStart);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.NotFound, "student.not_found");
        Assert.Equal(0, await AtomicPhasesOfAsync(foreignStudent.Id));
        Assert.Equal(0, await AtomicProgramsOfAsync(foreignStudent.Id));
    }

    // NFR-f05c-nhan-ban-phase-004: bị từ chối sau khi chương trình đã được dựng trong bộ nhớ (thiếu ngày bắt đầu) hoặc trước đó (đã kết
    // thúc coaching) → học viên chưa có chương trình vẫn không có dòng Programs / Phases nào
    [Theory]
    [InlineData(false, HttpStatusCode.BadRequest, "phase.start_required")]
    [InlineData(true, HttpStatusCode.Conflict, "phase.student_ended")]
    public async Task NFR004_Rejected_clone_leaves_no_program_or_phase(bool ended, HttpStatusCode status, string code)
    {
        var admin = await factory.AdminClientAsync();
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var source = await PhaseRequests.CreateAsync(admin, owner.Id);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        if (ended)
            await PhaseRequests.ChangeCoachingStatusAsync(admin, target.Id, "Ended");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, ended ? AtomicStart : null);

        await PhaseRequests.AssertProblemAsync(response, status, code);
        Assert.Equal(0, await AtomicPhasesOfAsync(target.Id));
        Assert.Equal(0, await AtomicProgramsOfAsync(target.Id));
    }

    // NFR-f05c-nhan-ban-phase-004: chồng ngày phase Đã lên lịch → 409, học viên đích vẫn chỉ có phase đó
    [Fact]
    public async Task NFR004_Overlapping_clone_adds_no_phase()
    {
        var admin = await factory.AdminClientAsync();
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var source = await PhaseRequests.CreateAsync(admin, owner.Id);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var scheduled = await PhaseRequests.CreateAsync(admin, target.Id, PhaseRequests.Command("Đang lên lịch", AtomicStart));
        await PhaseRequests.SetStatusAsync(factory, scheduled.Id, "Scheduled");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, AtomicStart.AddDays(7));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal(1, await AtomicPhasesOfAsync(target.Id));
        Assert.Equal(1, await AtomicProgramsOfAsync(target.Id));
    }

    // @ADR-f05c-nhan-ban-phase-006 NFR-f05c-nhan-ban-phase-004: thực phẩm bị xoá giữa lúc đọc nguồn và lúc ghi bản (FK 547
    // …_Foods_FoodId) → 400 plan.food_unavailable, không còn dòng Programs / Phases mới của học viên đích
    [Fact]
    public async Task ADR006_Food_deleted_while_cloning_maps_to_food_unavailable_and_writes_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Cơm trắng"), "Carb");
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id), c => c with
        {
            Meals = [new MealCommand(null, null, "Bữa trưa", null, null, [new MealItemCommand(null, null, food.Id, 250)])],
        });
        // đối thủ: xoá phase nguồn (cascade bỏ món của nguồn) rồi xoá thực phẩm — ngay trước khi lưu món của bản nhân bản
        await using var host = ExerciseRequests.WithRace<MealItem>(factory, new Race(), _ => true, async (sp, _) =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Phases] WHERE [Id] = {source.Id}");
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Foods] WHERE [Id] = {food.Id}");
        });
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        var response = await PhaseCloneRequests.CloneAsync(racing, target.Id, source.Id, AtomicStart);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "plan.food_unavailable");
        Assert.Equal(0, await AtomicPhasesOfAsync(target.Id));
        Assert.Equal(0, await AtomicProgramsOfAsync(target.Id));
    }

    // @ADR-f05c-nhan-ban-phase-006: bài bị xoá giữa lúc đọc nguồn và lúc ghi bản → 400 plan.exercise_unavailable, không ghi gì
    [Fact]
    public async Task ADR006_Exercise_deleted_while_cloning_maps_to_exercise_unavailable_and_writes_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"));
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var created = await PhaseRequests.CreateAsync(admin, owner.Id);
        var source = await PhaseRequests.SaveOkAsync(admin, created, c => c with
        {
            Sessions = [new SessionDraft(null, "Legs", null, null, null, null, 0,
                [new SessionExerciseDraft(null, exercise.Id, null, null, null, null, null, null)])],
        });
        await using var host = ExerciseRequests.WithRace<SessionExercise>(factory, new Race(), _ => true, async (sp, _) =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Phases] WHERE [Id] = {source.Id}");
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Exercises] WHERE [Id] = {exercise.Id}");
        });
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        var response = await PhaseCloneRequests.CloneAsync(racing, target.Id, source.Id, AtomicStart);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "plan.exercise_unavailable");
        Assert.Equal(0, await AtomicPhasesOfAsync(target.Id));
        Assert.Equal(0, await AtomicProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-026: nhân bản chép bản đã lưu gần nhất của nguồn (lần lưu thứ hai), không phải bản lúc tạo
    [Fact]
    public async Task BR026_Clone_copies_the_latest_saved_version_of_the_source()
    {
        var admin = await factory.AdminClientAsync();
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var created = await PhaseRequests.CreateAsync(admin, owner.Id);
        var saved = await PhaseRequests.SaveOkAsync(admin, created, c => c with
        {
            Goal = "Giảm mỡ giữ cơ",
            Sessions = [.. Enumerable.Range(1, 5).Select(i => new SessionDraft(null, $"Buổi {i}", null, null, null, null, null, []))],
        });

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, saved.Id, AtomicStart);

        Assert.Equal("Giảm mỡ giữ cơ", clone.Goal);
        Assert.Equal(Enumerable.Range(1, 5).Select(i => $"Buổi {i}"), clone.Sessions.Select(s => s.Name));
    }
```
Ghi chú: Task 1 đã phủ "client học viên → 403" và "học viên đích coach khác → 404" (mã lỗi); hai test `NFR003_…` ở đây thêm phần "không tạo gì" và ca phase nguồn của coach khác (OQ-10).

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~PhaseCloneApiTests"`
Expected: PASS (Step 4–6 đã xong). Nếu chạy trước Step 6: `ADR006_Food_deleted_while_cloning_…` và `ADR006_Exercise_deleted_while_cloning_…` FAIL (500 — `ReferenceConstraintException` chưa được bắt); các test `NFR003_…`, `NFR004_…`, `BR026_…` PASS ngay với hành vi Task 1 (test chốt, không đổi code).

- [ ] **Step 9: Chạy suite backend — 5 scenario thiếu step (không đổi)**

Run: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: FAIL đúng 5 scenario `@api` missing step của BR-001/002/003 (Task 5); mọi test khác PASS (Domain, Application gồm `ClonePhaseHandlerTests`, Integration gồm `PhaseCloneApiTests`, hồi quy `PhaseSaveTests`/`PhaseNutritionSaveTests`/`FoodInUseTests`/`ExerciseInUseTests`/`MealItemApiTests`). BR-026 chỉ có scenario `@manual` → không có pickle mới. `git status database/` sạch.

- [ ] **Step 10: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/IPhaseRepository.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs \
  backend/src/Coaching.Application/Plans/PhaseWriteErrors.cs backend/src/Coaching.Application/Plans/Commands/ClonePhase.cs \
  backend/src/Coaching.Application/Plans/Commands/SavePhase.cs \
  backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs backend/tests/Coaching.Application.Tests/Plans/ClonePhaseHandlerTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneApiTests.cs
git commit -m "$(cat <<'EOF'
feat(plans): F05c nhân bản phase — đọc nguồn đã lưu gần nhất (Version), ghi trọn vẹn, map FK dùng chung, phân quyền

BR-f05c-nhan-ban-phase-026; ADR-f05c-nhan-ban-phase-006; NFR-f05c-nhan-ban-phase-003, NFR-f05c-nhan-ban-phase-004.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```


### Task 5: Tìm phase nguồn — `GET /api/admin/phases?q=`

**Files:**
- Create: `backend/src/Coaching.Application/Plans/Queries/SearchPhases.cs`.
- Modify: `backend/src/Coaching.Application/Plans/PhaseDtos.cs` (+ `PhaseSearchItemDto`), `backend/src/Coaching.Application/DependencyInjection.cs` (`services.AddScoped<SearchPhasesHandler>();`), `backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` (+ `ListByCoachAsync`), `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`, `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` (action `Search`).
- Test: Create `backend/tests/Coaching.Application.Tests/Plans/SearchPhasesHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSearchApiTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseSearchSteps.cs`; extend `backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` (`FakePhaseRepository.ListByCoachAsync`), `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneRequests.cs` (`SearchAsync`), `backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs` (`SearchAsync`, `LastSearch`).

**Interfaces:**
- Consumes: `SearchText.Normalize` (`Coaching.Domain/Students/SearchText.cs`), `IStudentRepository.ListAsync(coachId, "")` → `StudentSummary(Id, FullName, …)`, `CurrentCoach`, `StudentErrors.CoachNotFound`, `PhaseStatus`; Task 4 `PlanFakes`; acceptance `PhaseApi.Ids`, `PhaseSteps` Givens (`học viên "X" có phase nháp "Y"`, `học viên "X" có phase nháp "Y" với buổi "Z"` của `PhaseSessionSteps`), `PhaseDraftSteps` `học viên đó đã kết thúc coaching`, `FoodInMenuSteps` `học viên đó đang tạm dừng coaching`.
- Produces:
  ```csharp
  // Domain/Plans/IPhaseRepository.cs — @ADR-f05c-nhan-ban-phase-004
  Task<IReadOnlyList<Phase>> ListByCoachAsync(Guid coachId, CancellationToken ct = default); // chỉ dòng Phases (không Include con), AsNoTracking, lọc CoachId
  // Application/Plans/PhaseDtos.cs — @ADR-f05c-nhan-ban-phase-005
  public sealed record PhaseSearchItemDto(Guid PhaseId, string PhaseName, string Status, DateOnly StartDate, DateOnly EndDate, int Weeks,
      Guid StudentId, string StudentName);   // Status = PhaseStatus.ToString() như PhaseListItemDto
  // Application/Plans/Queries/SearchPhases.cs — @ADR-f05c-nhan-ban-phase-004 @ADR-f05c-nhan-ban-phase-005
  public sealed class SearchPhasesHandler(CurrentCoach currentCoach, IPhaseRepository phases, IStudentRepository students)
  {
      public Task<Result<IReadOnlyList<PhaseSearchItemDto>>> HandleAsync(string? q, CancellationToken ct = default);
      // key = SearchText.Normalize(q ?? ""); rỗng → mọi phase; khác rỗng → Normalize(phase.Name).Contains(key) || Normalize(student.FullName).Contains(key)
      // ghép theo StudentId; sắp StartDate desc, StudentName, PhaseName (StringComparer.Ordinal), PhaseId; không lọc trạng thái phase / coaching
  }
  // Api/Controllers/Admin/PhasesController.cs
  [HttpGet("~/api/admin/phases")]
  public Task<IActionResult> Search([FromQuery] string? q, [FromServices] SearchPhasesHandler handler, CancellationToken cancellationToken); // 200 PhaseSearchItemDto[]
  // IntegrationTests PhaseCloneRequests (Task 5 thêm)
  public static Task<List<PhaseSearchItemDto>> SearchAsync(HttpClient client, string? q);
  // Acceptance PhaseCloneApi (Task 5 thêm)
  public IReadOnlyList<PhaseSearchItemDto> LastSearch { get; }
  public Task<IReadOnlyList<PhaseSearchItemDto>> SearchAsync(string q);   // GET, Assert 200, lưu LastSearch
  ```

**Owns:** `@BR-f05c-nhan-ban-phase-001`, `@BR-f05c-nhan-ban-phase-002`, `@BR-f05c-nhan-ban-phase-003` | `@ADR-f05c-nhan-ban-phase-004`, `@ADR-f05c-nhan-ban-phase-005`
Covers NFR: `NFR-f05c-nhan-ban-phase-002` (2 truy vấn chỉ-đọc, lọc O(n) — đo tay ở Task 6), `NFR-f05c-nhan-ban-phase-003` (tìm không trả phase của coach khác; client học viên → 403).

**Lệch / Giả định (ghi rõ cho reviewer):**
- `PlanFakes` do Task 4 tạo (đã đối chiếu khi ghép plan): `FakePhaseRepository.Add(Phase)` ghi vào `public List<Phase> Added`; `FakeStudentRepository` ĐÃ có `public List<StudentSummary> Summaries` và `ListAsync` trả `Summaries` (Task 5 chỉ thay thân `ListAsync`, KHÔNG khai báo lại `Summaries`); `FakeCoachRepository(params Coach[])` + `FakeCurrentUser(Guid? userId)` dựng `CurrentCoach` như `GetMyCoachProfileHandlerTests`.
- Handler lấy học viên bằng `IStudentRepository.ListAsync(coachId, "")` hiện có (1 truy vấn, mọi trạng thái coaching) — không thêm method repository học viên; phase có `StudentId` không nằm trong danh sách (không thể xảy ra vì cùng `CoachId`) bị bỏ qua thay vì ném lỗi.
- F05 chưa có method domain để phase thành Đã lên lịch/Đang chạy/Đã kết thúc (F06) — test Application đặt `Status` bằng reflection (`Phase.Status` private set), integration đặt bằng `PhaseRequests.SetStatusAsync`.
- Tie-break theo tên dùng `StringComparer.Ordinal` (đúng skeleton).
- Acceptance: DB dùng chung cả lần chạy, mọi Then so theo Id phase của scenario (`PhaseApi.Ids`) + Id học viên (`StudentApi.Ids`), không đếm số dòng.

Ghi chú bind step (regex neo `^…$`; đã kiểm `StudentListSteps` có `coach tìm học viên …` — khác chữ, không va):

| Step trong living doc | Binding |
|---|---|
| `học viên "…" có phase nháp "…"` | F05a `PhaseSteps.HasDraft` |
| `học viên đó đã kết thúc coaching` / `học viên đó đang tạm dừng coaching` (outline BR-002) | F05a `PhaseDraftSteps.ThatStudentEnded` / F05b `FoodInMenuSteps.ThatStudentPaused` |
| `học viên "…" có phase nháp "…" với buổi "…"` | F05a `PhaseSessionSteps.PhaseWithSession` |
| `coach tìm phase để nhân bản với từ khoá "…"` | **mới** `PhaseSearchSteps.Search` |
| `không phase nào và không học viên nào có "…" trong tên` | **mới** `PhaseSearchSteps.NoNameContains` |
| `kết quả tìm có phase "…" của học viên "…"` | **mới** `PhaseSearchSteps.HasResult` |
| `kết quả tìm có phase "…" của học viên "…" và phase "…" của học viên "…"` | **mới** `PhaseSearchSteps.HasTwoResults` |
| `kết quả tìm không có phase nào` | **mới** `PhaseSearchSteps.NoResult` |

- [ ] **Step 1: Viết Application test cho `SearchPhasesHandler` (fake)**

Mở rộng `backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` — trong `FakePhaseRepository` thêm:
```csharp
    // @ADR-f05c-nhan-ban-phase-004: như PhaseRepository — chỉ phase của coach, không sắp (handler sắp)
    public Task<IReadOnlyList<Phase>> ListByCoachAsync(Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(Added.Where(p => p.CoachId == coachId).ToList());
```
và trong `FakeStudentRepository` thay `ListAsync` của Task 4 bằng bản dưới (giữ nguyên `Summaries` của Task 4, không khai báo lại):
```csharp
    public Task<IReadOnlyList<StudentSummary>> ListAsync(Guid coachId, string normalizedQuery,
        CancellationToken cancellationToken = default) =>
        normalizedQuery.Length == 0
            ? Task.FromResult<IReadOnlyList<StudentSummary>>(Summaries.ToList())
            : throw new NotSupportedException("SearchPhasesHandler chỉ gọi ListAsync với từ khoá rỗng.");
```

`backend/tests/Coaching.Application.Tests/Plans/SearchPhasesHandlerTests.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Queries;
using Coaching.Application.Students;
using Coaching.Domain.Coaches;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class SearchPhasesHandlerTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Coach Me = Coach.Create(UserId, "Coach Duobexiuuu", Email.Create("coach@duobexiuuu.vn"));
    private static readonly DateOnly Start = new(2026, 11, 2);

    private readonly FakePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();

    private SearchPhasesHandler Handler(Guid? userId = null) =>
        new(new CurrentCoach(new FakeCoachRepository(Me), new FakeCurrentUser(userId ?? UserId)), _phases, _students);

    private Guid NewStudent(string fullName, string email = "hv@test.local", CoachingStatus status = CoachingStatus.Active)
    {
        var id = Guid.CreateVersion7();
        _students.Summaries.Add(new StudentSummary(id, fullName, email, status, AccountStatus.Activated,
            new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero)));
        return id;
    }

    private Phase NewPhase(Guid studentId, string name, DateOnly? start = null, Guid? coachId = null,
        PhaseStatus status = PhaseStatus.Draft)
    {
        var phase = Phase.CreateDraft(Guid.CreateVersion7(), coachId ?? Me.Id, studentId,
            new PhaseInfo(name, start ?? Start, 4, 4, null, null));
        if (status != PhaseStatus.Draft) // F05 chưa có phát hành/kết thúc (F06) — đặt thẳng để kiểm "mọi trạng thái phase"
            typeof(Phase).GetProperty(nameof(Phase.Status))!.SetValue(phase, status);
        _phases.Add(phase);
        return phase;
    }

    private async Task<IReadOnlyList<PhaseSearchItemDto>> SearchAsync(string? q)
    {
        var result = await Handler().HandleAsync(q);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    // @BR-f05c-nhan-ban-phase-003: một phần tên phase, không phân biệt hoa thường
    [Fact]
    public async Task BR003_Matches_part_of_phase_name_ignoring_case()
    {
        var ha = NewStudent("Trần Thu Hà");
        var upper = NewPhase(ha, "PPL + Upper");
        NewPhase(ha, "Cut 6 tuần");

        var found = await SearchAsync("upper");

        Assert.Equal(new[] { upper.Id }, found.Select(f => f.PhaseId));
    }

    // @BR-f05c-nhan-ban-phase-003: tên học viên không cần gõ dấu
    [Fact]
    public async Task BR003_Matches_student_name_without_diacritics()
    {
        var an = NewStudent("Nguyễn Văn An");
        var first = NewPhase(an, "PPL + Upper");
        var second = NewPhase(an, "Cut 6 tuần", Start.AddDays(28));
        NewPhase(NewStudent("Trần Thu Hà"), "Bulk 12 tuần");

        var found = await SearchAsync("nguyen");

        Assert.Equal(new[] { second.Id, first.Id }, found.Select(f => f.PhaseId));
        Assert.All(found, f => Assert.Equal("Nguyễn Văn An", f.StudentName));
    }

    // @BR-f05c-nhan-ban-phase-003: "đ" khớp "d" (SearchText.Normalize)
    [Fact]
    public async Task BR003_D_with_stroke_matches_plain_d()
    {
        var huy = NewPhase(NewStudent("Đỗ Gia Huy"), "Bulk 12 tuần");

        Assert.Equal(new[] { huy.Id }, (await SearchAsync("do gia")).Select(f => f.PhaseId));
    }

    // @BR-f05c-nhan-ban-phase-003: chỉ tên phase và tên học viên — email không được dùng
    [Fact]
    public async Task BR003_Email_is_not_searched()
    {
        NewPhase(NewStudent("Trần Thu Hà", email: "legs.lover@test.local"), "PPL + Upper");

        Assert.Empty(await SearchAsync("legs"));
    }

    // @BR-f05c-nhan-ban-phase-003: tên buổi không được dùng (handler chỉ đọc dòng Phases)
    [Fact]
    public async Task BR003_Session_name_is_not_searched()
    {
        var phase = NewPhase(NewStudent("Trần Thu Hà"), "PPL + Upper");
        phase.ReplaceSessions([new SessionDraft(null, "Legs", null, null, null, null, null, [])]);

        Assert.Empty(await SearchAsync("Legs"));
    }

    // @BR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-002: từ khoá trống = mọi phase của coach (OQ-03), mọi trạng thái
    // phase và mọi trạng thái coaching
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BR001_Blank_query_returns_every_phase_of_every_status(string? q)
    {
        var draft = NewPhase(NewStudent("Trần Thu Hà"), "PPL + Upper");
        var ended = NewPhase(NewStudent("Lê Minh Khoa"), "Cut 8 tuần", status: PhaseStatus.Ended);
        var running = NewPhase(NewStudent("Phạm Hoàng Quân"), "Recomp", status: PhaseStatus.Running);
        var scheduled = NewPhase(NewStudent("Đỗ Gia Huy", status: CoachingStatus.Ended), "Bulk 12 tuần",
            status: PhaseStatus.Scheduled);
        var paused = NewPhase(NewStudent("Vũ Thảo Phương", status: CoachingStatus.Paused), "Full body 3 buổi");

        var found = await SearchAsync(q);

        Assert.Equal(
            new[] { draft.Id, ended.Id, running.Id, scheduled.Id, paused.Id }.Order(),
            found.Select(f => f.PhaseId).Order());
        Assert.Equal("Ended", found.Single(f => f.PhaseId == ended.Id).Status);
        Assert.Equal("Scheduled", found.Single(f => f.PhaseId == scheduled.Id).Status);
    }

    // @BR-f05c-nhan-ban-phase-001: phase đã kết thúc khớp từ khoá (scenario @manual của living doc phủ ở đây)
    [Fact]
    public async Task BR001_Ended_phase_is_found_by_keyword()
    {
        var cut = NewPhase(NewStudent("Lê Minh Khoa"), "Cut 8 tuần", status: PhaseStatus.Ended);

        Assert.Equal(new[] { cut.Id }, (await SearchAsync("Cut")).Select(f => f.PhaseId));
    }

    // @BR-f05c-nhan-ban-phase-002: học viên đã kết thúc / tạm dừng coaching vẫn tìm được theo từ khoá
    [Fact]
    public async Task BR002_Students_not_coaching_are_searchable()
    {
        var huy = NewPhase(NewStudent("Đỗ Gia Huy", status: CoachingStatus.Ended), "Bulk 12 tuần");
        var phuong = NewPhase(NewStudent("Vũ Thảo Phương", status: CoachingStatus.Paused), "Full body 3 buổi");

        Assert.Equal(new[] { huy.Id }, (await SearchAsync("Bulk")).Select(f => f.PhaseId));
        Assert.Equal(new[] { phuong.Id }, (await SearchAsync("Phương")).Select(f => f.PhaseId));
    }

    // @ADR-f05c-nhan-ban-phase-005: StartDate giảm dần → tên học viên → tên phase → PhaseId; DTO phẳng đủ trường
    [Fact]
    public async Task ADR005_Results_are_sorted_and_flat()
    {
        var an = NewStudent("An");
        var binh = NewStudent("Bình");
        var late = NewPhase(binh, "Z phase", Start.AddDays(14));
        var anB = NewPhase(an, "B phase");
        var anA = NewPhase(an, "A phase");
        var binhA = NewPhase(binh, "A phase");
        var binhA2 = NewPhase(binh, "A phase");

        var found = await SearchAsync(null);

        Assert.Equal(
            new[] { late.Id, anA.Id, anB.Id }.Concat(new[] { binhA.Id, binhA2.Id }.Order()),
            found.Select(f => f.PhaseId));
        Assert.Equal(
            new PhaseSearchItemDto(late.Id, "Z phase", "Draft", Start.AddDays(14), late.EndDate, 4, binh, "Bình"),
            found[0]);
    }

    // NFR-f05c-nhan-ban-phase-003: không bao giờ trả phase của coach khác
    [Fact]
    public async Task NFR003_Phases_of_another_coach_are_never_returned()
    {
        var mine = NewPhase(NewStudent("Trần Thu Hà"), "PPL + Upper");
        NewPhase(Guid.CreateVersion7(), "PPL + Upper", coachId: Guid.CreateVersion7());

        Assert.Equal(new[] { mine.Id }, (await SearchAsync("PPL")).Select(f => f.PhaseId));
    }

    [Fact]
    public async Task Account_without_coach_profile_is_rejected()
    {
        var result = await Handler(Guid.NewGuid()).HandleAsync("PPL");

        Assert.Equal(StudentErrors.CoachNotFound, result.Error);
    }
}
```

- [ ] **Step 2: Chạy test — phải FAIL**

Run: `cd backend && dotnet test tests/Coaching.Application.Tests --filter "FullyQualifiedName~SearchPhasesHandlerTests"`
Expected: FAIL — build lỗi `CS0246: The type or namespace name 'SearchPhasesHandler' could not be found`, `'PhaseSearchItemDto' could not be found`.

- [ ] **Step 3: Cài đặt DTO, repository, handler, endpoint**

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` — thêm ngay sau `PhaseListItemDto`:
```csharp
/// <summary>
/// @ADR-f05c-nhan-ban-phase-005 @BR-f05c-nhan-ban-phase-001: một dòng kết quả tìm phase nguồn (danh sách phẳng, mọi học viên của
/// coach). Status = tên <see cref="PhaseStatus"/> như <see cref="PhaseListItemDto"/>.
/// </summary>
public sealed record PhaseSearchItemDto(Guid PhaseId, string PhaseName, string Status, DateOnly StartDate, DateOnly EndDate, int Weeks,
    Guid StudentId, string StudentName);
```

`backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` — thêm sau `ListByStudentAsync`:
```csharp
    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-004 @BR-f05c-nhan-ban-phase-001: mọi phase của coach (mọi học viên, mọi trạng thái), chỉ dòng
    /// Phases — không nạp buổi/thực đơn (chỉ đọc).
    /// </summary>
    Task<IReadOnlyList<Phase>> ListByCoachAsync(Guid coachId, CancellationToken ct = default);
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — thêm sau `ListByStudentAsync`:
```csharp
    // @ADR-f05c-nhan-ban-phase-004 @BR-f05c-nhan-ban-phase-001: 1 SELECT chỉ-đọc trên dòng Phases của coach (không Include con —
    // NFR-f05c-nhan-ban-phase-002); NFR-f05c-nhan-ban-phase-003: lọc CoachId nên phase của coach khác không bao giờ ra
    public async Task<IReadOnlyList<Phase>> ListByCoachAsync(Guid coachId, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.CoachId == coachId)
            .ToListAsync(ct);
```

`backend/src/Coaching.Application/Plans/Queries/SearchPhases.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @ADR-f05c-nhan-ban-phase-004 @ADR-f05c-nhan-ban-phase-005: tìm phase nguồn để nhân bản — 2 truy vấn chỉ-đọc (phase của coach,
/// học viên của coach) rồi ghép theo StudentId và lọc trong bộ nhớ bằng <see cref="SearchText"/>.
/// </summary>
public sealed class SearchPhasesHandler(CurrentCoach currentCoach, IPhaseRepository phases, IStudentRepository students)
{
    public async Task<Result<IReadOnlyList<PhaseSearchItemDto>>> HandleAsync(string? q, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-002: mọi phase, mọi trạng thái phase, học viên ở mọi trạng thái
        // coaching — không lọc trạng thái nào. NFR-f05c-nhan-ban-phase-003: cả hai truy vấn lọc theo coach đang đăng nhập.
        var names = (await students.ListAsync(coach.Id, string.Empty, ct)).ToDictionary(s => s.Id, s => s.FullName);
        var all = await phases.ListByCoachAsync(coach.Id, ct);

        // @BR-f05c-nhan-ban-phase-003: tên phase HOẶC tên học viên chứa từ khoá, không phân biệt hoa thường và dấu ("đ" = "d");
        // không dùng email hay tên buổi. Từ khoá trống/chỉ khoảng trắng = mọi phase (OQ-03).
        var key = SearchText.Normalize(q);
        var items = all
            .Where(p => names.ContainsKey(p.StudentId))
            .Select(p => (Phase: p, StudentName: names[p.StudentId]))
            .Where(x => key.Length == 0
                || SearchText.Normalize(x.Phase.Name).Contains(key, StringComparison.Ordinal)
                || SearchText.Normalize(x.StudentName).Contains(key, StringComparison.Ordinal))
            // @ADR-f05c-nhan-ban-phase-005: ngày bắt đầu giảm dần, rồi tên học viên, tên phase, PhaseId; không phân trang
            .OrderByDescending(x => x.Phase.StartDate)
            .ThenBy(x => x.StudentName, StringComparer.Ordinal)
            .ThenBy(x => x.Phase.Name, StringComparer.Ordinal)
            .ThenBy(x => x.Phase.Id)
            .Select(x => new PhaseSearchItemDto(x.Phase.Id, x.Phase.Name, x.Phase.Status.ToString(), x.Phase.StartDate,
                x.Phase.EndDate, x.Phase.Weeks, x.Phase.StudentId, x.StudentName))
            .ToList();
        return Result<IReadOnlyList<PhaseSearchItemDto>>.Success(items);
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — ngay sau `services.AddScoped<ListPhasesHandler>();`:
```csharp
        services.AddScoped<SearchPhasesHandler>(); // @ADR-f05c-nhan-ban-phase-004 @BR-f05c-nhan-ban-phase-001
```

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — thêm sau action `List`:
```csharp
    // @ADR-f05c-nhan-ban-phase-004 @ADR-f05c-nhan-ban-phase-005 @BR-f05c-nhan-ban-phase-003: tìm phase nguồn của mọi học viên
    // của coach (AdminOnly — NFR-f05c-nhan-ban-phase-003)
    [HttpGet("~/api/admin/phases")]
    [ProducesResponseType<IReadOnlyList<PhaseSearchItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery] string? q, [FromServices] SearchPhasesHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(q, cancellationToken)).ToActionResult(this);
```

- [ ] **Step 4: Chạy test Application — phải PASS**

Run: `cd backend && dotnet test tests/Coaching.Application.Tests --filter "FullyQualifiedName~SearchPhasesHandlerTests"`
Expected: PASS — 13 kết quả (10 `[Fact]` + 1 `[Theory]` × 3 dòng), 0 failed.

- [ ] **Step 5: Viết integration test cho `GET /api/admin/phases`**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneRequests.cs` — thêm vào class (Task 1 tạo):
```csharp
    public const string SearchUrl = "/api/admin/phases";

    // @ADR-f05c-nhan-ban-phase-004
    public static async Task<List<PhaseSearchItemDto>> SearchAsync(HttpClient client, string? q) =>
        (await client.GetFromJsonAsync<List<PhaseSearchItemDto>>(
            q is null ? SearchUrl : $"{SearchUrl}?q={Uri.EscapeDataString(q)}"))!;
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSearchApiTests.cs`:
```csharp
using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>DB dùng chung trong collection — mọi kiểm tra theo Id tạo trong test, không theo số dòng.</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseSearchApiTests(ApiFactory factory)
{
    // @BR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-002: không q = mọi phase của coach, mọi trạng thái phase / coaching
    [Fact]
    public async Task BR001_Without_query_returns_phases_of_every_status_and_student()
    {
        var admin = await factory.AdminClientAsync();
        var active = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var ended = await StudentRequests.CreateAsync(admin, "Đỗ Gia Huy");
        var draft = await PhaseRequests.CreateAsync(admin, active.Id, PhaseRequests.Command("PPL + Upper"));
        var finished = await PhaseRequests.CreateAsync(admin, active.Id,
            PhaseRequests.Command("Cut 8 tuần", new DateOnly(2026, 9, 1)));
        await PhaseRequests.SetStatusAsync(factory, finished.Id, "Ended");
        var ofEnded = await PhaseRequests.CreateAsync(admin, ended.Id, PhaseRequests.Command("Bulk 12 tuần"));
        await PhaseRequests.ChangeCoachingStatusAsync(admin, ended.Id, "Ended");

        var found = await PhaseCloneRequests.SearchAsync(admin, null);

        Assert.Contains(found, f => f.PhaseId == draft.Id && f.Status == "Draft" && f.StudentName == "Trần Thu Hà");
        Assert.Contains(found, f => f.PhaseId == finished.Id && f.Status == "Ended");
        Assert.Contains(found, f => f.PhaseId == ofEnded.Id && f.StudentId == ended.Id);
        Assert.Equal(found.OrderByDescending(f => f.StartDate).Select(f => f.StartDate), found.Select(f => f.StartDate));
    }

    // @BR-f05c-nhan-ban-phase-003: tên học viên không dấu; từ khoá không khớp tên phase khác
    [Fact]
    public async Task BR003_Query_without_diacritics_matches_student_name()
    {
        var admin = await factory.AdminClientAsync();
        var token = $"{Guid.NewGuid():N}"[..8];
        var an = await StudentRequests.CreateAsync(admin, $"Nguyễn Văn An {token}");
        var upper = await PhaseRequests.CreateAsync(admin, an.Id, PhaseRequests.Command("PPL + Upper"));
        var cut = await PhaseRequests.CreateAsync(admin, an.Id, PhaseRequests.Command("Cut 6 tuần", new DateOnly(2026, 12, 8)));

        var found = await PhaseCloneRequests.SearchAsync(admin, $"nguyen van an {token}");

        Assert.Equal(new[] { cut.Id, upper.Id }, found.Select(f => f.PhaseId));
        Assert.All(await PhaseCloneRequests.SearchAsync(admin, "nguyen"),
            f => Assert.Contains("nguyen", Coaching.Domain.Students.SearchText.Normalize(f.StudentName + " " + f.PhaseName)));
    }

    // NFR-f05c-nhan-ban-phase-003: phase của coach khác không bao giờ có trong kết quả
    [Fact]
    public async Task NFR003_Phases_of_another_coach_are_never_returned()
    {
        var admin = await factory.AdminClientAsync();
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var theirs = await StudentRequests.CreateAsync(other, "Trần Thu Hà");
        var token = $"Nhân bản {Guid.NewGuid():N}";
        var theirPhase = await PhaseRequests.CreateAsync(other, theirs.Id, PhaseRequests.Command(token));

        Assert.DoesNotContain(await PhaseCloneRequests.SearchAsync(admin, null), f => f.PhaseId == theirPhase.Id);
        Assert.Empty(await PhaseCloneRequests.SearchAsync(admin, token));
        Assert.Equal(new[] { theirPhase.Id }, (await PhaseCloneRequests.SearchAsync(other, token)).Select(f => f.PhaseId));
    }

    // NFR-f05c-nhan-ban-phase-003: AdminOnly
    [Fact]
    public async Task NFR003_Student_cannot_search_phases()
    {
        var student = await ExerciseRequests.StudentClientAsync(factory);

        var response = await student.GetAsync(PhaseCloneRequests.SearchUrl);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // @ADR-f05c-nhan-ban-phase-005: shape JSON phẳng đúng tên trường
    [Fact]
    public async Task ADR005_Json_shape_is_flat()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Lê Minh Khoa");
        var name = $"Shape {Guid.NewGuid():N}";
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command(name));

        var response = await admin.GetAsync($"{PhaseCloneRequests.SearchUrl}?q={Uri.EscapeDataString(name)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var row = Assert.Single(json.RootElement.EnumerateArray());
        Assert.Equal(
            new[] { "endDate", "phaseId", "phaseName", "startDate", "status", "studentId", "studentName", "weeks" },
            row.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal((phase.Id.ToString(), name, "Draft", "2026-11-10", "2026-12-07", 4, "Lê Minh Khoa"),
            (row.GetProperty("phaseId").GetString(), row.GetProperty("phaseName").GetString(),
                row.GetProperty("status").GetString(), row.GetProperty("startDate").GetString(),
                row.GetProperty("endDate").GetString(), row.GetProperty("weeks").GetInt32(),
                row.GetProperty("studentName").GetString()));
    }
}
```

- [ ] **Step 6: Chạy integration test — phải PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~PhaseSearchApiTests"`
Expected: PASS — 5 test, 0 failed.

- [ ] **Step 7: Bind step acceptance tìm phase**

`backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs` — thêm vào class (Task 1 tạo; `ctx`, `students` là tham số constructor):
```csharp
    /// <summary>@ADR-f05c-nhan-ban-phase-005: kết quả lần tìm gần nhất của scenario.</summary>
    public IReadOnlyList<PhaseSearchItemDto> LastSearch { get; private set; } = [];

    // @BR-f05c-nhan-ban-phase-003 @ADR-f05c-nhan-ban-phase-004
    public async Task<IReadOnlyList<PhaseSearchItemDto>> SearchAsync(string q)
    {
        var response = await ctx.GetAsync($"/api/admin/phases?q={Uri.EscapeDataString(q)}", students.AdminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        LastSearch = (await response.Content.ReadFromJsonAsync<List<PhaseSearchItemDto>>())!;
        return LastSearch;
    }
```
(`using System.Net; using System.Net.Http.Json; using Coaching.Application.Plans;` — thêm nếu Task 1 chưa có.)

`backend/tests/Coaching.Acceptance/Steps/PhaseSearchSteps.cs`:
```csharp
using Coaching.Acceptance.Support;
using Coaching.Domain.Students;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// Tìm phase nguồn để nhân bản. DB acceptance dùng chung cả lần chạy: Then so theo Id phase / học viên của scenario, không theo
/// số dòng.
/// </summary>
[Binding]
public sealed class PhaseSearchSteps(StudentApi students, PhaseApi phases, PhaseCloneApi clones)
{
    private const string Q = @"""([^""]*)""";

    private string? _keyword;

    // @BR-f05c-nhan-ban-phase-003 @ADR-f05c-nhan-ban-phase-004
    [When("^coach tìm phase để nhân bản với từ khoá " + Q + "$")]
    public async Task Search(string keyword)
    {
        _keyword = keyword;
        await clones.SearchAsync(keyword);
    }

    // @BR-f05c-nhan-ban-phase-003: tiền đề — chỉ kiểm dữ liệu của scenario (không xoá dữ liệu chung của lần chạy)
    [Given("^không phase nào và không học viên nào có " + Q + " trong tên$")]
    public void NoNameContains(string keyword)
    {
        var key = SearchText.Normalize(keyword);
        Assert.All(phases.Ids.Keys, name => Assert.DoesNotContain(key, SearchText.Normalize(name)));
        Assert.All(students.Ids.Keys, name => Assert.DoesNotContain(key, SearchText.Normalize(name)));
    }

    // @BR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-002 @BR-f05c-nhan-ban-phase-003
    [Then("^kết quả tìm có phase " + Q + " của học viên " + Q + "$")]
    public void HasResult(string phase, string student) => AssertFound(phase, student);

    // @BR-f05c-nhan-ban-phase-001
    [Then("^kết quả tìm có phase " + Q + " của học viên " + Q + " và phase " + Q + " của học viên " + Q + "$")]
    public void HasTwoResults(string firstPhase, string firstStudent, string secondPhase, string secondStudent)
    {
        AssertFound(firstPhase, firstStudent);
        AssertFound(secondPhase, secondStudent);
    }

    // @BR-f05c-nhan-ban-phase-003: không phase nào của scenario, và mọi dòng (dữ liệu của scenario khác) đều thật sự khớp từ khoá
    // ở tên phase hoặc tên học viên — tức tên buổi / email không làm phát sinh kết quả
    [Then("^kết quả tìm không có phase nào$")]
    public void NoResult()
    {
        var key = SearchText.Normalize(_keyword ?? throw new InvalidOperationException("Scenario chưa tìm phase."));
        Assert.DoesNotContain(clones.LastSearch, r => phases.Ids.ContainsValue(r.PhaseId));
        Assert.All(clones.LastSearch, r => Assert.True(
            SearchText.Normalize(r.PhaseName).Contains(key) || SearchText.Normalize(r.StudentName).Contains(key),
            $"Phase \"{r.PhaseName}\" của \"{r.StudentName}\" không chứa \"{_keyword}\" trong tên."));
    }

    private void AssertFound(string phase, string student)
    {
        var phaseId = phases.IdOf(phase);
        var studentId = students.Ids[student];
        var row = Assert.Single(clones.LastSearch, r => r.PhaseId == phaseId);
        Assert.Equal((phase, studentId, student), (row.PhaseName, row.StudentId, row.StudentName));
    }
}
```

- [ ] **Step 8: Chạy acceptance của Task 5 — phải PASS**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05c-nhan-ban-phase-001|Category=BR-f05c-nhan-ban-phase-002|Category=BR-f05c-nhan-ban-phase-003)&Category!=web&Category!=manual"`
Expected: PASS — 5 pickle (BR-001 "Tìm thấy phase nháp của mọi học viên của coach", BR-002 outline ×2, BR-003 "Tìm theo một phần tên phase không phân biệt hoa thường" và "Tên buổi không được dùng để tìm phase"), 0 failed, 0 undefined.

- [ ] **Step 9: Chạy toàn suite backend — phải PASS, 0 scenario thiếu step**

Run: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: PASS — toàn bộ Domain/Application/Integration/Acceptance xanh; 42 pickle `@api` của `nhan-ban-phase.feature` đều có step (không còn lỗi "No matching step definition"). Máy ít RAM: `docker compose -f deploy/docker-compose.yml down` trước khi chạy.

- [ ] **Step 10: Commit**

```bash
git add backend/src/Coaching.Application/Plans/Queries/SearchPhases.cs backend/src/Coaching.Application/Plans/PhaseDtos.cs \
  backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Domain/Plans/IPhaseRepository.cs \
  backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs \
  backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs \
  backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs backend/tests/Coaching.Application.Tests/Plans/SearchPhasesHandlerTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseCloneRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSearchApiTests.cs \
  backend/tests/Coaching.Acceptance/Support/PhaseCloneApi.cs backend/tests/Coaching.Acceptance/Steps/PhaseSearchSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): F05c tìm phase nguồn để nhân bản — GET /api/admin/phases?q=

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```

### Task 6: [UI] Panel "Nhân bản phase cũ" trên màn Giáo án + e2e @web + kiểm tay

Screen (tech-design §3 UI, *suy ra* — OQ-09): màn **Giáo án** `/hoc-vien/:id/giao-an` (`phase-list.component.ts`); prototype không có màn nhân bản — dựng theo card "Phase mới" và token CLAUDE.md.

**Files:**
- Create: `frontend/projects/admin/src/app/plans/phase-clone.component.ts` (template + styles inline như `phase-list.component.ts`), `frontend/projects/admin/src/app/plans/phase-clone.component.spec.ts`, `frontend/e2e/steps/phase-clone.steps.ts`.
- Modify: `frontend/projects/admin/src/app/plans/plan.models.ts`, `frontend/projects/admin/src/app/plans/plans.api.ts`, `frontend/projects/admin/src/app/plans/plans.api.spec.ts`, `frontend/projects/admin/src/app/plans/phase-list.component.ts`, `frontend/projects/admin/src/app/plans/phase-list.component.spec.ts`, `frontend/e2e/support/world.ts`.
- Manual: ghi kết quả kiểm tay vào báo cáo task (390/1280 px; p95 NFR-001/002).

**Interfaces:**
- Consumes: Task 1 `POST /api/admin/students/{studentId}/phases/clone` (`ClonePhaseCommand` JSON `{ sourcePhaseId, startDate }`, 201 `PhaseDetailDto`, lỗi `problemTitle`); Task 5 `GET /api/admin/phases?q=` (`PhaseSearchItemDto[]`); F05a `PlansApi`, `PhaseStatus`, `PHASE_STATUS_LABEL/TONE`, `formatDateRange`, `phaseEndDate`, `PhaseDetail`; shared `StatusBadgeComponent` (`[dense]`), `problemTitle`; e2e `plan-editor.steps.ts` helpers (`authHeaders`, `unique`, `todayVn` — copy hoặc export, không bind lại step), `student-profile.steps.ts` Background `coach {string} đã đăng nhập`.
- Produces:
  ```ts
  // plan.models.ts — @ADR-f05c-nhan-ban-phase-009
  export interface PhaseSearchItem { phaseId: string; phaseName: string; status: PhaseStatus; startDate: string; endDate: string; weeks: number; studentId: string; studentName: string; }
  export interface ClonePhaseBody { sourcePhaseId: string | null; startDate: string | null; }   // startDate "yyyy-MM-dd"
  export const CLONE_RESULT_LIMIT = 50;
  // plans.api.ts
  searchPhases(q: string): Observable<PhaseSearchItem[]>;                         // GET /api/admin/phases?q=<q.trim()>
  clonePhase(studentId: string, body: ClonePhaseBody): Observable<PhaseDetail>;  // POST /api/admin/students/{studentId}/phases/clone
  // phase-clone.component.ts
  @Component({ selector: 'app-phase-clone', standalone: true })
  export class PhaseCloneComponent {
    studentId = input.required<string>(); studentName = input.required<string>();
    cancelled = output<void>();   // "Huỷ"; thành công thì component tự router.navigate(['/hoc-vien', studentId, 'giao-an', created.id])
  }
  // phase-list.component.ts: cloning = signal(false); openClone() (đóng card "Phase mới"); nút "Nhân bản phase cũ" .secondary sau "Tạo phase mới",
  //   ẩn khi readOnly() || creating() || cloning(); openCreate() đóng panel nhân bản.
  // e2e/support/world.ts (E2EWorld thêm)
  cloneStudents: Record<string, string> = {};   // họ tên viết trong feature → studentId tạo trong scenario
  clonePhases: Record<string, string> = {};     // `${họ tên}|${tên phase}` → phaseId
  ```
  DOM contract (Playwright, theo accessible name/role): nút "Nhân bản phase cũ"; `region`/section `aria-labelledby` H2 "Nhân bản phase cũ"; ô `searchbox` nhãn "Tìm theo tên phase hoặc tên học viên"; `listbox` "Phase nguồn" với `option` (`data-phase-id`, `aria-selected`), text gồm tên phase + "{tên học viên} · {dd/MM–dd/MM} · {n} tuần"; ô ngày nhãn "Ngày bắt đầu"; nút "Nhân bản", "Huỷ"; lỗi `role=alert`; câu "Không tìm thấy phase nào.", "Có {n} phase. Gõ từ khoá để thu hẹp kết quả.", "Không tải được danh sách phase." + "Tải lại", "Phase nháp mới: {dd/MM–dd/MM} · {n} tuần".

**Owns:** `@ADR-f05c-nhan-ban-phase-009`
Covers NFR: `NFR-f05c-nhan-ban-phase-001` (đo tay p95 POST clone với nguồn cỡ tối đa), `NFR-f05c-nhan-ban-phase-002` (đo tay p95 `GET /api/admin/phases` trống và có từ khoá, 200 học viên × 10 phase).

**Lệch / Giả định (ghi rõ cho reviewer):**
- `searchPhases(q)` theo đúng pattern `StudentsApi.list`: `q.trim()` rỗng → gọi `/api/admin/phases` không có tham số (server coi thiếu = trống = mọi phase, OQ-03); khác rỗng → `?q=<đã trim>`.
- Luồng tìm dựng như `student-list.component.ts`: `merge(of(''), typed$.pipe(debounceTime(300)), reload$)` → `switchMap` (huỷ request cũ) → `catchError` → `null` = lỗi tải. Không dùng `distinctUntilChanged` để "Tải lại" luôn gọi lại.
- Kết quả mới không còn phase đang chọn → bỏ chọn (tránh nhân bản một phase không còn hiển thị).
- Câu dự phòng khi lỗi không có `title` (mạng rớt): "Không nhân bản được phase. Vui lòng thử lại." — cùng khuôn "Không tạo được phase. Vui lòng thử lại." của form "Phase mới"; tech-design không ghi câu này.
- Hai nút đầu trang nằm chung một `div.head-actions` (flex, gap 8, wrap) — `.head` là `justify-content: space-between` nên để rời hai nút sẽ bị dàn ra hai phía.
- Dòng kết quả là `li[role=option]` có `tabindex=0`, chọn bằng click / Enter / Space (giữ accessibility như prototype; không có điều hướng mũi tên — danh sách ngắn, ≤ 50 dòng).
- E2E: helper `authHeaders`, `unique`, `todayVn` của `plan-editor.steps.ts` là hàm private của module → chép sang `phase-clone.steps.ts` (không export để không đụng file F05a). Phase nguồn của scenario đặt `startDate` = ngày bắt đầu lớn nhất hiện có + 7 ngày để nằm trong 50 dòng đầu; When chọn đúng `option[data-phase-id=<id của scenario>]` (chặt hơn "option đầu tiên có cả hai tên" — tên học viên có thể trùng với dữ liệu lần chạy trước).
- Màn mở panel trong scenario BR-003 @web: Giáo án của chính học viên "Nguyễn Văn An" (scenario không nêu học viên đích; panel chỉ có trên màn Giáo án của một học viên).

| Step @web trong living doc | Binding (`frontend/e2e/steps/phase-clone.steps.ts`) |
|---|---|
| `coach "Coach Duobexiuuu" đã đăng nhập` | F02 `student-profile.steps.ts` (có sẵn) |
| `học viên "…" có phase nháp "…" và phase nháp "…"` | **mới** |
| `học viên "…" có phase nháp "…"` | **mới** (không trùng các `re()` của `menu-editor`/`plan-editor` — chúng neo `$` và có thêm chữ sau tên phase) |
| `học viên "…" đang coaching` | **mới** |
| `coach tìm phase để nhân bản với từ khoá "…"` | **mới** |
| `kết quả tìm có cả hai phase "…" và "…" của học viên "…"` | **mới** |
| `coach nhân bản phase "…" của học viên "…" cho học viên "…", bắt đầu dd/MM/yyyy` | **mới** (`re()`) |
| `học viên "…" có phase nháp "…" bắt đầu dd/MM/yyyy` | **mới** (`re()`) |

- [ ] **Step 1: Viết test cho `PlansApi.searchPhases` / `clonePhase`**

`frontend/projects/admin/src/app/plans/plans.api.spec.ts` — thêm vào cuối `describe('PlansApi', …)`:
```ts
  // @ADR-f05c-nhan-ban-phase-009: tìm phase nguồn (từ khoá đã trim; trống = không gửi q) + nhân bản cho học viên đích
  it('searches source phases and clones one for the target student', () => {
    const { api, http } = setup();

    api.searchPhases('  ').subscribe();
    const all = http.expectOne((r) => r.method === 'GET' && r.url === '/api/admin/phases');
    expect(all.request.params.has('q')).toBe(false);
    all.flush([]);

    api.searchPhases('  nguyen ').subscribe();
    http.expectOne((r) => r.method === 'GET' && r.url === '/api/admin/phases' && r.params.get('q') === 'nguyen').flush([]);

    const body = { sourcePhaseId: 'p1', startDate: '2026-12-08' };
    api.clonePhase('s2', body).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/students/s2/phases/clone' }).request.body).toEqual(body);

    api.clonePhase('s2', { sourcePhaseId: 'p1', startDate: null }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/students/s2/phases/clone' }).request.body)
      .toEqual({ sourcePhaseId: 'p1', startDate: null });
    http.verify();
  });
```

- [ ] **Step 2: Chạy test — phải FAIL**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/plans.api.spec.ts"`
Expected: FAIL — `Property 'searchPhases' does not exist on type 'PlansApi'` (TS2339) và `Property 'clonePhase' does not exist`.

- [ ] **Step 3: Thêm model + 2 method API**

`frontend/projects/admin/src/app/plans/plan.models.ts` — thêm ngay sau `interface PhaseListItem`:
```ts
/**
 * @ADR-f05c-nhan-ban-phase-009: GET /api/admin/phases?q= — một dòng phase nguồn (mọi học viên của coach), đã sắp theo ngày bắt đầu
 * giảm dần rồi tên học viên, tên phase (server).
 */
export interface PhaseSearchItem {
  phaseId: string;
  phaseName: string;
  status: PhaseStatus;
  startDate: string;
  endDate: string;
  weeks: number;
  studentId: string;
  studentName: string;
}

/** @ADR-f05c-nhan-ban-phase-009: POST /api/admin/students/{studentId}/phases/clone — startDate "yyyy-MM-dd", null khi chưa nhập. */
export interface ClonePhaseBody {
  sourcePhaseId: string | null;
  startDate: string | null;
}

/** @ADR-f05c-nhan-ban-phase-009: panel nhân bản chỉ hiện 50 dòng đầu, nhiều hơn thì gợi ý gõ từ khoá. */
export const CLONE_RESULT_LIMIT = 50;
```

`frontend/projects/admin/src/app/plans/plans.api.ts` — đổi dòng import model thành:
```ts
import {
  ClonePhaseBody, CreatePhaseBody, PhaseDetail, PhaseExerciseDefaults, PhaseListItem, PhaseSearchItem, SavePhaseBody,
} from './plan.models';
```
và thêm sau `deletePhase`:
```ts
  /** @ADR-f05c-nhan-ban-phase-004: phase nguồn của mọi học viên; từ khoá trống = mọi phase (OQ-03). */
  searchPhases(q: string): Observable<PhaseSearchItem[]> {
    const query = q.trim();
    return this.http.get<PhaseSearchItem[]>(this.url('/phases'), query ? { params: { q: query } } : {});
  }

  /** @ADR-f05c-nhan-ban-phase-009: 201 = phase Nháp mới của học viên đích. */
  clonePhase(studentId: string, body: ClonePhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/students/${studentId}/phases/clone`), body);
  }
```

- [ ] **Step 4: Chạy test — phải PASS**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/plans.api.spec.ts"`
Expected: PASS — 3 test, 0 failed.

- [ ] **Step 5: Viết spec cho `PhaseCloneComponent`**

`frontend/projects/admin/src/app/plans/phase-clone.component.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PhaseCloneComponent } from './phase-clone.component';
import { PhaseSearchItem } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const SEARCH = '/api/admin/phases';
const CLONE = '/api/admin/students/s2/phases/clone';

const upper: PhaseSearchItem = {
  phaseId: 'p1', phaseName: 'PPL + Upper', status: 'Draft', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4,
  studentId: 's1', studentName: 'Trần Thu Hà',
};
const cut: PhaseSearchItem = {
  phaseId: 'p2', phaseName: 'Cut 8 tuần', status: 'Ended', startDate: '2026-09-07', endDate: '2026-11-01', weeks: 8,
  studentId: 's3', studentName: 'Lê Minh Khoa',
};
const many = (n: number): PhaseSearchItem[] =>
  Array.from({ length: n }, (_, i) => ({ ...upper, phaseId: `m${i}`, phaseName: `Phase ${i}` }));

describe('PhaseCloneComponent', () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  function setup() {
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
    const fixture = TestBed.createComponent(PhaseCloneComponent);
    fixture.componentRef.setInput('studentId', 's2');
    fixture.componentRef.setInput('studentName', 'Phạm Hoàng Quân');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    const button = (text: string) =>
      [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const options = () => [...el.querySelectorAll('[role="option"]')] as HTMLElement[];
    const type = (selector: string, value: string) => {
      const input = el.querySelector(selector) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };
    const searchReq = (q: string | null): TestRequest =>
      http.expectOne((r) => r.method === 'GET' && r.url === SEARCH && r.params.get('q') === q);
    return { fixture, http, el, render, button, options, type, searchReq, navigate };
  }

  // @ADR-f05c-nhan-ban-phase-009 @BR-f05c-nhan-ban-phase-001: mở panel là tải ngay mọi phase (từ khoá trống — OQ-03)
  it('loads every phase as soon as it opens and lists them with student, dates, weeks and status', () => {
    const { fixture, el, options, searchReq } = setup();

    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();

    expect(el.querySelector('section')?.getAttribute('aria-labelledby')).toBe('h-clone');
    expect(el.querySelector('#h-clone')?.textContent?.trim()).toBe('Nhân bản phase cũ');
    expect(el.querySelector('.intro')?.textContent?.trim()).toBe(
      'Chọn một phase đã soạn của bất kỳ học viên nào. Bản nhân bản là phase nháp mới của Phạm Hoàng Quân, giữ đủ buổi tập, thực đơn và chỉ tiêu.');
    const search = el.querySelector('input[type="search"]') as HTMLInputElement;
    expect(el.querySelector(`label[for="${search.id}"]`)?.textContent?.trim()).toBe('Tìm theo tên phase hoặc tên học viên');
    expect(search.placeholder).toBe('Vd: PPL, Nguyễn Văn An');
    expect(el.querySelector('[role="listbox"]')?.getAttribute('aria-label')).toBe('Phase nguồn');
    expect(options().map((o) => o.getAttribute('data-phase-id'))).toEqual(['p1', 'p2']);
    expect(options()[0].querySelector('.pname')?.textContent?.trim()).toBe('PPL + Upper');
    expect(options()[0].querySelector('.meta')?.textContent?.trim()).toBe('Trần Thu Hà · 30/11–27/12 · 4 tuần');
    expect(options()[1].querySelector('dbx-status-badge')?.textContent?.trim()).toBe('Đã kết thúc');
    expect(options().every((o) => o.getAttribute('aria-selected') === 'false')).toBe(true);
  });

  // @ADR-f05c-nhan-ban-phase-009: debounce 300 ms
  it('searches 300 ms after typing stops', () => {
    vi.useFakeTimers();
    const { http, type, searchReq } = setup();
    searchReq(null).flush([upper, cut]);

    type('input[type="search"]', 'ngu');
    vi.advanceTimersByTime(299);
    http.expectNone((r) => r.params.get('q') === 'ngu');
    vi.advanceTimersByTime(1);
    searchReq('ngu').flush([]);
  });

  // @ADR-f05c-nhan-ban-phase-009: chỉ lấy phản hồi của từ khoá mới nhất (switchMap huỷ request cũ)
  it('drops the response of an older keyword', () => {
    vi.useFakeTimers();
    const { fixture, type, searchReq, options } = setup();
    searchReq(null).flush([upper, cut]);

    type('input[type="search"]', 'ng');
    vi.advanceTimersByTime(300);
    const older = searchReq('ng');
    type('input[type="search"]', 'nguyen');
    vi.advanceTimersByTime(300);
    const latest = searchReq('nguyen');

    expect(older.cancelled).toBe(true);
    latest.flush([cut]);
    fixture.detectChanges();
    expect(options().map((o) => o.getAttribute('data-phase-id'))).toEqual(['p2']);
  });

  // @ADR-f05c-nhan-ban-phase-005: tối đa 50 dòng + gợi ý thu hẹp
  it('shows only the first 50 phases with a hint to narrow the search', () => {
    const { fixture, el, options, searchReq } = setup();

    searchReq(null).flush(many(51));
    fixture.detectChanges();

    expect(options()).toHaveLength(50);
    expect(el.querySelector('.more')?.textContent?.trim()).toBe('Có 51 phase. Gõ từ khoá để thu hẹp kết quả.');
  });

  it('does not show the hint for 50 phases or fewer', () => {
    const { fixture, el, options, searchReq } = setup();

    searchReq(null).flush(many(50));
    fixture.detectChanges();

    expect(options()).toHaveLength(50);
    expect(el.querySelector('.more')).toBeNull();
  });

  it('shows the empty state', () => {
    const { fixture, el, searchReq } = setup();

    searchReq(null).flush([]);
    fixture.detectChanges();

    expect(el.querySelector('[role="listbox"]')).toBeNull();
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Không tìm thấy phase nào.');
  });

  it('offers a reload when the phases cannot be loaded', () => {
    const { fixture, el, button, options, searchReq } = setup();

    searchReq(null).flush('boom', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const msg = el.querySelector('.msg[role="alert"]');
    expect(msg?.textContent).toContain('Không tải được danh sách phase.');

    button('Tải lại')!.click();
    searchReq(null).flush([upper]);
    fixture.detectChanges();
    expect(el.querySelector('.msg')).toBeNull();
    expect(options()).toHaveLength(1);
  });

  // @ADR-f05c-nhan-ban-phase-009: chọn một dòng; "Nhân bản" tắt khi chưa chọn
  it('selects one source phase and only then enables Nhân bản', () => {
    const { fixture, button, options, searchReq } = setup();
    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();
    expect(button('Nhân bản')!.disabled).toBe(true);

    options()[1].click();
    fixture.detectChanges();
    expect(options().map((o) => o.getAttribute('aria-selected'))).toEqual(['false', 'true']);
    expect(options()[1].classList.contains('selected')).toBe(true);
    expect(button('Nhân bản')!.disabled).toBe(false);

    options()[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();
    expect(options().map((o) => o.getAttribute('aria-selected'))).toEqual(['true', 'false']);
  });

  // @BR-f05c-nhan-ban-phase-010 (Task 1) hiển thị: ngày mặc định trống; câu "Phase nháp mới" theo số tuần của nguồn
  it('previews the new draft range once a source and a start date are chosen', () => {
    const { fixture, el, type, options, searchReq } = setup();
    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();
    const start = el.querySelector('input[type="date"]') as HTMLInputElement;
    expect(start.value).toBe('');
    expect(el.querySelector(`label[for="${start.id}"]`)?.textContent?.trim()).toBe('Ngày bắt đầu');

    options()[0].click();
    fixture.detectChanges();
    expect(el.querySelector('.hint')).toBeNull();

    type('input[type="date"]', '2026-12-08');
    expect(el.querySelector('.hint')?.textContent?.trim()).toBe('Phase nháp mới: 08/12–04/01 · 4 tuần');
  });

  // @ADR-f05c-nhan-ban-phase-009: 201 → mở trình soạn phase nháp vừa tạo của học viên đích
  it('clones the selected phase then opens the new draft in the editor', async () => {
    const { fixture, button, type, options, searchReq, http, render, navigate } = setup();
    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();
    options()[0].click();
    type('input[type="date"]', '2026-12-08');

    button('Nhân bản')!.click();
    fixture.detectChanges();
    expect(button('Nhân bản')!.disabled).toBe(true);
    const req = http.expectOne({ method: 'POST', url: CLONE });
    expect(req.request.body).toEqual({ sourcePhaseId: 'p1', startDate: '2026-12-08' });
    req.flush({ id: 'p-new' }, { status: 201, statusText: 'Created' });
    await render();

    expect(navigate).toHaveBeenCalledWith(['/hoc-vien', 's2', 'giao-an', 'p-new']);
  });

  // @BR-f05c-nhan-ban-phase-010 (Task 1): không nhập ngày → gửi null, câu báo của server giữ nguyên văn
  it('sends a missing start date as null and shows the server message', async () => {
    const { fixture, el, button, options, searchReq, http, render, navigate } = setup();
    searchReq(null).flush([upper]);
    fixture.detectChanges();
    options()[0].click();
    fixture.detectChanges();

    button('Nhân bản')!.click();
    const req = http.expectOne({ method: 'POST', url: CLONE });
    expect(req.request.body).toEqual({ sourcePhaseId: 'p1', startDate: null });
    req.flush({ code: 'phase.start_required', title: 'Chọn ngày bắt đầu phase.' }, { status: 400, statusText: 'Bad Request' });
    await render();

    expect(el.querySelector('.msg[role="alert"]')?.textContent?.trim()).toBe('Chọn ngày bắt đầu phase.');
    expect(navigate).not.toHaveBeenCalled();
    expect(button('Nhân bản')!.disabled).toBe(false);
  });

  // @BR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-012 (Task 1): 409 hiện nguyên văn
  it.each([
    ['phase.overlaps', 'Trùng ngày với phase Cut (01/12–28/12).'],
    ['phase.student_ended', 'Học viên đã kết thúc coaching.'],
  ])('shows the %s conflict verbatim', async (code, title) => {
    const { fixture, el, button, type, options, searchReq, http, render } = setup();
    searchReq(null).flush([upper]);
    fixture.detectChanges();
    options()[0].click();
    type('input[type="date"]', '2026-12-08');

    button('Nhân bản')!.click();
    http.expectOne({ method: 'POST', url: CLONE }).flush({ code, title }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('.msg[role="alert"]')?.textContent?.trim()).toBe(title);
  });

  it('falls back to a generic message when the server sends no title', async () => {
    const { fixture, el, button, type, options, searchReq, http, render } = setup();
    searchReq(null).flush([upper]);
    fixture.detectChanges();
    options()[0].click();
    type('input[type="date"]', '2026-12-08');

    button('Nhân bản')!.click();
    http.expectOne({ method: 'POST', url: CLONE }).error(new ProgressEvent('error'));
    await render();

    expect(el.querySelector('.msg[role="alert"]')?.textContent?.trim()).toBe('Không nhân bản được phase. Vui lòng thử lại.');
  });

  it('drops the selection when a new search no longer contains it', () => {
    vi.useFakeTimers();
    const { fixture, button, type, options, searchReq } = setup();
    searchReq(null).flush([upper, cut]);
    fixture.detectChanges();
    options()[0].click();
    fixture.detectChanges();

    type('input[type="search"]', 'cut');
    vi.advanceTimersByTime(300);
    searchReq('cut').flush([cut]);
    fixture.detectChanges();

    expect(options().map((o) => o.getAttribute('aria-selected'))).toEqual(['false']);
    expect(button('Nhân bản')!.disabled).toBe(true);
  });

  it('emits cancelled on Huỷ', () => {
    const { fixture, button, searchReq } = setup();
    searchReq(null).flush([]);
    const cancelled = vi.fn();
    fixture.componentInstance.cancelled.subscribe(cancelled);

    button('Huỷ')!.click();

    expect(cancelled).toHaveBeenCalledTimes(1);
  });
});
```

> `searchReq(null)` khớp request không có tham số `q` (`params.get('q')` trả `null`) — đúng hợp đồng "trống = không gửi q" của Step 3.

- [ ] **Step 6: Chạy spec — phải FAIL**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-clone.component.spec.ts"`
Expected: FAIL — `Cannot find module './phase-clone.component'` (TS2307).

- [ ] **Step 7: Dựng `PhaseCloneComponent`**

`frontend/projects/admin/src/app/plans/phase-clone.component.ts` (token/pattern lấy từ card "Phase mới" + dòng `.phase` của `phase-list.component.ts`; không hard-code màu):
```ts
import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { StatusBadgeComponent } from '@coaching/shared';
import { Subject, catchError, debounceTime, firstValueFrom, map, merge, of, switchMap } from 'rxjs';
import { problemTitle } from '../exercises/exercises.api';
import {
  CLONE_RESULT_LIMIT, PHASE_STATUS_LABEL, PHASE_STATUS_TONE, PhaseSearchItem, formatDateRange, phaseEndDate,
} from './plan.models';
import { PlansApi } from './plans.api';

/**
 * @ADR-f05c-nhan-ban-phase-009: panel "Nhân bản phase cũ" trên màn Giáo án của học viên đích (*suy ra* — prototype không có màn
 * này, OQ-09). Tìm phase nguồn của mọi học viên (debounce 300 ms), chọn một dòng, nhập ngày bắt đầu, "Nhân bản" → mở trình soạn
 * phase nháp vừa tạo. Mọi kiểm tra nghiệp vụ ở server; câu báo lỗi hiện nguyên văn.
 */
@Component({
  selector: 'app-phase-clone',
  imports: [StatusBadgeComponent],
  template: `
    <section class="card" aria-labelledby="h-clone">
      <h2 id="h-clone">Nhân bản phase cũ</h2>
      <p class="intro">Chọn một phase đã soạn của bất kỳ học viên nào. Bản nhân bản là phase nháp mới của {{ studentName() }}, giữ đủ buổi tập, thực đơn và chỉ tiêu.</p>

      <div class="field">
        <label for="cl-q">Tìm theo tên phase hoặc tên học viên</label>
        <input id="cl-q" class="ctl" type="search" placeholder="Vd: PPL, Nguyễn Văn An" autocomplete="off"
          [value]="query()" (input)="onSearch($any($event.target).value)">
      </div>

      @if (failed()) {
        <p class="msg" role="alert">Không tải được danh sách phase. <button type="button" class="reload" (click)="reload()">Tải lại</button></p>
      } @else if (results(); as list) {
        @if (list.length === 0) {
          <p class="empty">Không tìm thấy phase nào.</p>
        } @else {
          <ul class="results" role="listbox" aria-label="Phase nguồn">
            @for (p of shown(); track p.phaseId) {
              <li role="option" class="option" tabindex="0" [attr.data-phase-id]="p.phaseId"
                [attr.aria-selected]="p.phaseId === selected()?.phaseId" [class.selected]="p.phaseId === selected()?.phaseId"
                (click)="select(p)" (keydown.enter)="select(p)" (keydown.space)="$event.preventDefault(); select(p)">
                <div class="info">
                  <span class="pname">{{ p.phaseName }}</span>
                  <span class="meta num">{{ p.studentName }} · {{ range(p) }} · {{ p.weeks }} tuần</span>
                </div>
                <dbx-status-badge [tone]="statusTone[p.status]" [dense]="true">{{ statusLabel[p.status] }}</dbx-status-badge>
              </li>
            }
          </ul>
          @if (list.length > limit) {
            <p class="more">Có {{ list.length }} phase. Gõ từ khoá để thu hẹp kết quả.</p>
          }
        }
      }

      <div class="field">
        <label for="cl-start">Ngày bắt đầu</label>
        <input id="cl-start" class="ctl date" type="date" [value]="startDate()" (input)="startDate.set($any($event.target).value)">
        @if (preview(); as text) {
          <p class="hint num">Phase nháp mới: {{ text }}</p>
        }
      </div>

      @if (error(); as e) {
        <p class="msg" role="alert">{{ e }}</p>
      }
      <div class="actions">
        <button type="button" class="primary" [disabled]="!selected() || busy()" (click)="clone()">Nhân bản</button>
        <button type="button" class="secondary" (click)="cancelled.emit()">Huỷ</button>
      </div>
    </section>
  `,
  styles: `
    :host { display: block; }
    .card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 20px; display: flex; flex-direction: column; gap: 16px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 28px; line-height: 1; letter-spacing: -.01em; }
    .intro { margin: 0; font-size: 14px; line-height: 1.5; color: var(--ink2); }
    .field { display: flex; flex-direction: column; gap: 6px; }
    label { font-size: 14px; font-weight: 600; }
    .ctl { height: 44px; border-radius: 12px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 10px;
      font: inherit; font-size: 15px; box-sizing: border-box; width: 100%; }
    .ctl::placeholder { color: var(--faint); }
    .date { max-width: 240px; }
    .results { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 8px; max-height: 360px; overflow-y: auto; }
    .option { border: 1px solid var(--line); border-radius: 12px; padding: 12px 14px; display: flex; flex-wrap: wrap; align-items: center; gap: 12px;
      background: var(--surface); cursor: pointer; }
    .option:hover { background: var(--rowHover); }
    .option.selected { border-color: var(--primary); background: var(--soft); }
    .option:focus-visible { outline: 2px solid var(--primary); outline-offset: 2px; }
    .info { flex: 1 1 220px; min-width: 0; display: flex; flex-direction: column; gap: 4px; }
    .pname { font-size: 15px; font-weight: 600; color: var(--ink); }
    .meta, .more, .hint { margin: 0; font-size: 13px; color: var(--muted); }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
    .msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
    .reload { margin-left: 8px; height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
      color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .primary { display: inline-flex; align-items: center; height: 44px; padding: 0 20px; border-radius: 999px; border: 0; background: var(--primary);
      color: var(--onPrimary); font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .secondary { height: 44px; padding: 0 22px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
      font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .primary:disabled { opacity: .6; cursor: default; }
    @media (max-width: 879.98px) { .date { max-width: none; } }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseCloneComponent {
  /** Học viên đích (route `:id` của màn Giáo án). */
  readonly studentId = input.required<string>();
  readonly studentName = input.required<string>();
  /** "Huỷ" — màn Giáo án đóng panel. */
  readonly cancelled = output<void>();

  private readonly api = inject(PlansApi);
  private readonly router = inject(Router);
  private readonly typed$ = new Subject<string>();
  private readonly reload$ = new Subject<void>();

  protected readonly query = signal('');
  protected readonly results = signal<PhaseSearchItem[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly selected = signal<PhaseSearchItem | null>(null);
  protected readonly startDate = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly limit = CLONE_RESULT_LIMIT;
  protected readonly statusLabel = PHASE_STATUS_LABEL;
  protected readonly statusTone = PHASE_STATUS_TONE;
  // @ADR-f05c-nhan-ban-phase-005: server không phân trang — panel chỉ vẽ 50 dòng đầu
  protected readonly shown = computed(() => (this.results() ?? []).slice(0, CLONE_RESULT_LIMIT));
  // BR-f05c-nhan-ban-phase-014 (Task 1): số tuần lấy từ phase nguồn; cùng công thức PhaseCalendar.EndDate
  protected readonly preview = computed(() => {
    const source = this.selected();
    const start = this.startDate();
    return source && start ? `${formatDateRange(start, phaseEndDate(start, source.weeks))} · ${source.weeks} tuần` : null;
  });

  constructor() {
    // @ADR-f05c-nhan-ban-phase-009: mở panel → tìm ngay với từ khoá trống (OQ-03); gõ → chờ 300 ms; switchMap bỏ phản hồi cũ
    merge(of(''), this.typed$.pipe(debounceTime(300)), this.reload$.pipe(map(() => this.query())))
      .pipe(
        switchMap((q) => this.api.searchPhases(q).pipe(catchError(() => of(null)))),
        takeUntilDestroyed(),
      )
      .subscribe((list) => {
        this.results.set(list);
        this.failed.set(list === null);
        const current = this.selected();
        if (current && !list?.some((p) => p.phaseId === current.phaseId)) this.selected.set(null);
      });
  }

  protected onSearch(value: string): void {
    this.query.set(value);
    this.typed$.next(value);
  }

  protected reload(): void {
    this.reload$.next();
  }

  protected select(p: PhaseSearchItem): void {
    this.selected.set(p);
    this.error.set(null);
  }

  protected range(p: PhaseSearchItem): string {
    return formatDateRange(p.startDate, p.endDate);
  }

  // @ADR-f05c-nhan-ban-phase-009: kiểm học viên đích / ngày / chồng ngày ở server (Task 1), câu báo nguyên văn qua problemTitle
  protected async clone(): Promise<void> {
    const source = this.selected();
    if (!source) return;
    this.error.set(null);
    this.busy.set(true);
    try {
      const created = await firstValueFrom(this.api.clonePhase(this.studentId(), {
        sourcePhaseId: source.phaseId,
        startDate: this.startDate() || null,
      }));
      await this.router.navigate(['/hoc-vien', this.studentId(), 'giao-an', created.id]);
    } catch (error) {
      this.error.set(problemTitle(error, 'Không nhân bản được phase. Vui lòng thử lại.'));
    } finally {
      this.busy.set(false);
    }
  }
}
```

- [ ] **Step 8: Chạy spec — phải PASS**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-clone.component.spec.ts"`
Expected: PASS — 16 kết quả (14 `it` + `it.each` 2 dòng), 0 failed.

- [ ] **Step 9: Viết spec màn Giáo án cho lối vào nhân bản**

`frontend/projects/admin/src/app/plans/phase-list.component.spec.ts` — thêm hằng ngay dưới `const LIST = …`:
```ts
const SEARCH = '/api/admin/phases';
```
và thêm vào cuối `describe('PhaseListComponent', …)`:
```ts
  // @ADR-f05c-nhan-ban-phase-009: nút "Nhân bản phase cũ" đứng sau "Tạo phase mới"
  it('offers Nhân bản phase cũ next to Tạo phase mới', async () => {
    const { el } = await setup();

    const actions = [...el.querySelectorAll('.head-actions button')].map((b) => b.textContent?.trim());
    expect(actions).toEqual(['Tạo phase mới', 'Nhân bản phase cũ']);
    expect(el.querySelector('.head-actions button.secondary')?.textContent?.trim()).toBe('Nhân bản phase cũ');
  });

  // @ADR-f05c-nhan-ban-phase-009 @BR-f05c-nhan-ban-phase-006 (Task 1): học viên đích đã kết thúc coaching → không có lối vào
  it('hides Nhân bản phase cũ for a student whose coaching has ended', async () => {
    const { button } = await setup([draft], 'Ended');

    expect(button('Nhân bản phase cũ')).toBeUndefined();
  });

  // @ADR-f05c-nhan-ban-phase-009: mở panel nhân bản cho đúng học viên đích; hai panel không mở cùng lúc
  it('opens the clone panel for this student and never together with the new phase form', async () => {
    const { el, http, button, render } = await setup();

    button('Nhân bản phase cũ')!.click();
    await render();
    http.expectOne((r) => r.method === 'GET' && r.url === SEARCH).flush([]);
    await render();
    expect(el.querySelector('app-phase-clone #h-clone')?.textContent?.trim()).toBe('Nhân bản phase cũ');
    expect(el.querySelector('app-phase-clone .intro')?.textContent).toContain('phase nháp mới của Phạm Hoàng Quân');
    expect(el.querySelector('form')).toBeNull();
    expect(button('Tạo phase mới')).toBeUndefined();
    expect(button('Nhân bản phase cũ')).toBeUndefined();

    button('Huỷ')!.click();
    await render();
    expect(el.querySelector('app-phase-clone')).toBeNull();

    button('Tạo phase mới')!.click();
    await render();
    expect(el.querySelector('form h2')?.textContent?.trim()).toBe('Phase mới');
    expect(el.querySelector('app-phase-clone')).toBeNull();
    expect(button('Nhân bản phase cũ')).toBeUndefined();

    button('Huỷ')!.click();
    await render();
    button('Nhân bản phase cũ')!.click();
    await render();
    http.expectOne((r) => r.method === 'GET' && r.url === SEARCH).flush([]);
    await render();
    expect(el.querySelector('form')).toBeNull();
    expect(el.querySelector('app-phase-clone')).not.toBeNull();
  });
```

- [ ] **Step 10: Chạy spec — phải FAIL**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-list.component.spec.ts"`
Expected: FAIL — 2 test mới đỏ (`offers Nhân bản phase cũ…`, `opens the clone panel…`: `expected [ 'Tạo phase mới' ] … toEqual [ 'Tạo phase mới', 'Nhân bản phase cũ' ]` vì chưa có `.head-actions`; `button('Nhân bản phase cũ')` là `undefined` → `TypeError: Cannot read properties of undefined (reading 'click')`); `hides Nhân bản phase cũ…` xanh ngay (chốt hành vi ẩn, giữ làm hồi quy); 8 test cũ vẫn xanh.

- [ ] **Step 11: Gắn lối vào + panel vào màn Giáo án**

`frontend/projects/admin/src/app/plans/phase-list.component.ts`:

1. Import và đăng ký component con:
```ts
import { PhaseCloneComponent } from './phase-clone.component';
```
```ts
  imports: [RouterLink, StatusBadgeComponent, PhaseCloneComponent],
```

2. Thay khối nút trong `<header class="head">`:
```html
      @if (!readOnly() && !creating()) {
        <button type="button" class="primary" (click)="openCreate()">Tạo phase mới</button>
      }
```
bằng:
```html
      <!-- @ADR-f05c-nhan-ban-phase-009: "Nhân bản phase cũ" sau "Tạo phase mới"; ẩn khi học viên Ended hoặc đang mở một panel -->
      @if (!readOnly() && !creating() && !cloning()) {
        <div class="head-actions">
          <button type="button" class="primary" (click)="openCreate()">Tạo phase mới</button>
          <button type="button" class="secondary" (click)="openClone()">Nhân bản phase cũ</button>
        </div>
      }
```

3. Ngay sau khối `@if (creating()) { <form …> … </form> }` thêm:
```html
    @if (cloning()) {
      <app-phase-clone [studentId]="id()" [studentName]="student()?.fullName ?? 'học viên này'" (cancelled)="cloning.set(false)" />
    }
```

4. Trong `styles`, thêm sau dòng `.head { … }`:
```css
    .head-actions { display: flex; flex-wrap: wrap; gap: 8px; }
```

5. Trong class: thêm signal cạnh `creating` và method mới; `openCreate()` đóng panel nhân bản:
```ts
  // @ADR-f05c-nhan-ban-phase-009
  protected readonly cloning = signal(false);
```
```ts
  protected openCreate(): void {
    this.cloning.set(false); // @ADR-f05c-nhan-ban-phase-009: không mở cùng panel nhân bản
    this.name.set('');
    this.startDate.set(todayIso());
    this.weeks.set(4);
    this.sessionsPerWeek.set(4);
    this.formError.set(null);
    this.notice.set(null);
    this.creating.set(true);
  }

  // @ADR-f05c-nhan-ban-phase-009: mở panel nhân bản (đóng card "Phase mới" nếu đang mở)
  protected openClone(): void {
    this.creating.set(false);
    this.notice.set(null);
    this.cloning.set(true);
  }
```

- [ ] **Step 12: Chạy toàn bộ test admin + build — phải PASS**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/**/*.spec.ts" && npm run test:ci && npx ng build admin`
Expected: PASS — `phase-list.component.spec.ts` 11/11, `phase-clone.component.spec.ts` 16/16, `plans.api.spec.ts` 3/3, toàn bộ `test:ci` (shared + admin + client) xanh; `ng build admin` thành công, không cảnh báo budget mới.

- [ ] **Step 13: Viết step @web cho 2 scenario của living doc**

`frontend/e2e/support/world.ts` — thêm vào `E2EWorld`, ngay sau `planExercises`:
```ts
  /** F05c: họ tên viết trong feature → studentId tạo trong scenario (email duy nhất). */
  cloneStudents: Record<string, string> = {};
  /** F05c: `${họ tên}|${tên phase}` → phaseId (phase nguồn tạo trong Given, bản nhân bản tạo trong When). */
  clonePhases: Record<string, string> = {};
```

`frontend/e2e/steps/phase-clone.steps.ts`:
```ts
import { Given, Then, When } from '@cucumber/cucumber';
import type { Locator, Page } from 'playwright';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL } from '../support/env';
import { E2EWorld } from '../support/world';

/**
 * F05c — Nhân bản phase (@ADR-f05c-nhan-ban-phase-009). DB compose giữ dữ liệu giữa các lần chạy và panel chỉ hiện 50 dòng đầu
 * (sắp ngày bắt đầu giảm dần): phase nguồn của scenario luôn bắt đầu sau mọi phase đang có, và mọi kiểm tra theo Id của scenario.
 */
const re = (pattern: string) => new RegExp(`^${pattern}$`);
const SEARCH = '/api/admin/phases';

interface SearchRow { phaseId: string; startDate: string; }
interface ListRow { id: string; name: string; startDate: string; status: string; }

// Chép từ plan-editor.steps.ts (hàm private của module F05a).
const unique = () => `e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;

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

function addDays(date: string, days: number): string {
  const [y, m, d] = date.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10);
}

/** "08/12/2026" → "2026-12-08". */
function isoOf(shown: string): string {
  const [day, month, year] = shown.split('/');
  return `${year}-${month}-${day}`;
}

/** Học viên của scenario (tạo một lần, email duy nhất); học viên mới tạo luôn Đang coaching. */
async function ensureStudent(world: E2EWorld, fullName: string): Promise<string> {
  const known = world.cloneStudents[fullName];
  if (known) return known;
  const res = await world.page.request.post(`${ADMIN_URL}/api/admin/students`, {
    headers: await authHeaders(world), data: { fullName, email: `clone+${unique()}@example.com` },
  });
  expect(res.status()).toBe(201);
  const { id } = (await res.json()) as { id: string };
  world.cloneStudents[fullName] = id;
  return id;
}

/** Ngày bắt đầu lớn nhất trong kết quả tìm (đứng đầu vì sắp giảm dần) + 7 ngày; chưa có phase nào thì hôm nay. */
async function nextTopStart(world: E2EWorld, headers: Record<string, string>): Promise<string> {
  const res = await world.page.request.get(`${ADMIN_URL}${SEARCH}`, { headers });
  expect(res.ok()).toBe(true);
  const rows = (await res.json()) as SearchRow[];
  return rows.length ? addDays(rows[0].startDate, 7) : todayVn();
}

async function givenDrafts(world: E2EWorld, fullName: string, phaseNames: string[]): Promise<void> {
  const studentId = await ensureStudent(world, fullName);
  const headers = await authHeaders(world);
  for (const name of phaseNames) {
    const startDate = await nextTopStart(world, headers);
    const res = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, {
      headers, data: { name, startDate, weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null },
    });
    expect(res.status()).toBe(201);
    world.clonePhases[`${fullName}|${name}`] = ((await res.json()) as { id: string }).id;
  }
}

const panelOf = (page: Page): Locator => page.getByRole('region', { name: 'Nhân bản phase cũ', exact: true });
const optionOf = (panel: Locator, phaseId: string): Locator => panel.locator(`[role="option"][data-phase-id="${phaseId}"]`);

/** Mở màn Giáo án của học viên đích, bấm "Nhân bản phase cũ", chờ lần tìm đầu (từ khoá trống). */
async function openClonePanel(world: E2EWorld, targetName: string): Promise<Locator> {
  const page = world.page;
  await page.goto(`${ADMIN_URL}/hoc-vien/${world.cloneStudents[targetName]}/giao-an`);
  await expect(page.getByRole('heading', { level: 1, name: 'Giáo án', exact: true })).toBeVisible();
  const [res] = await Promise.all([
    page.waitForResponse((r) => r.request().method() === 'GET' && new URL(r.url()).pathname === SEARCH),
    page.getByRole('button', { name: 'Nhân bản phase cũ', exact: true }).click(),
  ]);
  expect(res.status()).toBe(200);
  const panel = panelOf(page);
  await expect(panel).toBeVisible();
  return panel;
}

/** Gõ từ khoá và chờ đúng phản hồi của từ khoá đó (sau debounce 300 ms) — không ngủ cố định. */
async function search(world: E2EWorld, panel: Locator, keyword: string): Promise<void> {
  const [res] = await Promise.all([
    world.page.waitForResponse((r) => {
      const url = new URL(r.url());
      return r.request().method() === 'GET' && url.pathname === SEARCH && url.searchParams.get('q') === keyword.trim();
    }),
    panel.getByRole('searchbox', { name: 'Tìm theo tên phase hoặc tên học viên', exact: true }).fill(keyword),
  ]);
  expect(res.status()).toBe(200);
}

// @BR-f05c-nhan-ban-phase-003 (Given)
Given('học viên {string} có phase nháp {string} và phase nháp {string}',
  async function (this: E2EWorld, fullName: string, first: string, second: string) {
    await givenDrafts(this, fullName, [first, second]);
  });

// @BR-f05c-nhan-ban-phase-005 (Given — phase nguồn)
Given('học viên {string} có phase nháp {string}', async function (this: E2EWorld, fullName: string, phaseName: string) {
  await givenDrafts(this, fullName, [phaseName]);
});

// @BR-f05c-nhan-ban-phase-005 (Given — học viên đích)
Given('học viên {string} đang coaching', async function (this: E2EWorld, fullName: string) {
  const id = await ensureStudent(this, fullName);
  const res = await this.page.request.get(`${ADMIN_URL}/api/admin/students/${id}`, { headers: await authHeaders(this) });
  expect(res.ok()).toBe(true);
  expect(((await res.json()) as { coachingStatus: string }).coachingStatus).toBe('Active');
});

// @BR-f05c-nhan-ban-phase-003: panel mở trên màn Giáo án của học viên vừa tạo trong scenario
When('coach tìm phase để nhân bản với từ khoá {string}', async function (this: E2EWorld, keyword: string) {
  const target = Object.keys(this.cloneStudents).at(-1);
  if (!target) throw new Error('Scenario chưa tạo học viên nào.');
  const panel = await openClonePanel(this, target);
  await search(this, panel, keyword);
});

// @BR-f05c-nhan-ban-phase-003: cả hai phase của scenario có trong listbox "Phase nguồn", mỗi dòng có tên phase và tên học viên
Then('kết quả tìm có cả hai phase {string} và {string} của học viên {string}',
  async function (this: E2EWorld, first: string, second: string, fullName: string) {
    const listbox = panelOf(this.page).getByRole('listbox', { name: 'Phase nguồn', exact: true });
    for (const phaseName of [first, second]) {
      const option = optionOf(listbox, this.clonePhases[`${fullName}|${phaseName}`]);
      await expect(option).toBeVisible();
      await expect(option.locator('.pname')).toHaveText(phaseName);
      await expect(option.locator('.meta')).toContainText(`${fullName} · `);
    }
  });

// @BR-f05c-nhan-ban-phase-005 @ADR-f05c-nhan-ban-phase-009: tìm theo tên phase, chọn đúng phase nguồn của scenario, nhập ngày, Nhân bản
When(re('coach nhân bản phase "([^"]*)" của học viên "([^"]*)" cho học viên "([^"]*)", bắt đầu (\\d\\d/\\d\\d/\\d{4})'),
  async function (this: E2EWorld, phaseName: string, sourceName: string, targetName: string, date: string) {
    const panel = await openClonePanel(this, targetName);
    await search(this, panel, phaseName);
    const option = optionOf(panel, this.clonePhases[`${sourceName}|${phaseName}`]);
    await option.click();
    await expect(option).toHaveAttribute('aria-selected', 'true');
    await panel.getByLabel('Ngày bắt đầu', { exact: true }).fill(isoOf(date));
    await expect(panel.getByText(/^Phase nháp mới: /)).toBeVisible();
    const path = `/api/admin/students/${this.cloneStudents[targetName]}/phases/clone`;
    const [res] = await Promise.all([
      this.page.waitForResponse((r) => r.request().method() === 'POST' && new URL(r.url()).pathname === path),
      panel.getByRole('button', { name: 'Nhân bản', exact: true }).click(),
    ]);
    expect(res.status()).toBe(201);
    this.clonePhases[`${targetName}|${phaseName}`] = ((await res.json()) as { id: string }).id;
  });

// @BR-f05c-nhan-ban-phase-005: mở trình soạn phase nháp mới của học viên đích; API xác nhận Nháp, đúng tên, đúng ngày bắt đầu
Then(re('học viên "([^"]*)" có phase nháp "([^"]*)" bắt đầu (\\d\\d/\\d\\d/\\d{4})'),
  async function (this: E2EWorld, fullName: string, phaseName: string, date: string) {
    const studentId = this.cloneStudents[fullName];
    const phaseId = this.clonePhases[`${fullName}|${phaseName}`];
    await expect(this.page).toHaveURL(new RegExp(`/hoc-vien/${studentId}/giao-an/${phaseId}$`));
    await expect(this.page.getByRole('heading', { level: 1, name: `Soạn ${phaseName}`, exact: true })).toBeVisible();
    const res = await this.page.request.get(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, { headers: await authHeaders(this) });
    expect(res.ok()).toBe(true);
    const row = ((await res.json()) as ListRow[]).find((p) => p.id === phaseId);
    expect(row).toMatchObject({ name: phaseName, status: 'Draft', startDate: isoOf(date) });
  });
```

- [ ] **Step 14: Chạy e2e trên compose — phải PASS**

Run:
```bash
cp -n deploy/.env.example deploy/.env   # AUTH_PERMIT_PER_MINUTE=1000, EMAIL_PROVIDER=Capture
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
cd frontend && npm run e2e
```
Expected: PASS — mọi scenario `@web and not @manual` xanh, gồm 2 scenario mới "Tìm theo tên học viên không cần gõ dấu" và "Nhân bản phase của học viên khác cho học viên của mình"; không có step `undefined`/`ambiguous`. Chạy lại lần hai (DB giữ dữ liệu) vẫn xanh. Sau đó `docker compose -f deploy/docker-compose.yml down` (máy ít RAM) và `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"` vẫn 0 scenario `@api` thiếu step.

- [ ] **Step 15: Kiểm tay — giao diện 390/1280 px và p95 (NFR-001, NFR-002)**

1. Giao diện (compose đang chạy, `http://localhost:4200`, đăng nhập admin): mở `/hoc-vien/<id>/giao-an` của một học viên Đang coaching, bấm "Nhân bản phase cũ". Ở **1280 px** và **390 px** (DevTools device toolbar) đối chiếu với card "Phase mới" và dòng `.phase` cùng màn (prototype không có màn này — OQ-09): card nền `--surface`, viền `--line`, radius 12, padding 20, gap 16; H2 Barlow 800 28px; ô tìm/ô ngày cao 44px radius 12 viền `--field`; dòng kết quả radius 12, padding 12px 14px, hover nền `--rowHover`, dòng chọn viền `--primary` + nền `--soft`; badge trạng thái dense; khung kết quả cuộn khi > 360px; "Nhân bản" 44px pill `--primary`, "Huỷ" 44px pill viền `--field`. Ở 390 px: panel full width, các bước xếp dọc, badge xuống dòng khi tên dài, không cuộn ngang trang; H1 "Giáo án" 38px. Kiểm học viên Đã kết thúc: không có nút "Nhân bản phase cũ". Kiểm Tab/Enter/Space chọn được dòng, focus outline `--primary`. Ghi kết quả + ảnh chụp 2 độ rộng vào báo cáo task.
2. p95: lưu script sau ở **scratchpad** (không commit) thành `perf-f05c.mjs` và chạy `node perf-f05c.mjs` (Node ≥ 18, compose chạy, API cổng 8080):
```js
// node perf-f05c.mjs — NFR-f05c-nhan-ban-phase-001 (POST clone, nguồn cỡ tối đa) + NFR-f05c-nhan-ban-phase-002 (tìm, 200 HV × 10 phase)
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
const report = (label, times) => {
  times.sort((a, b) => a - b);
  console.log(`${label} p50=${times[24].toFixed(0)}ms p95=${times[47].toFixed(0)}ms max=${times[49].toFixed(0)}ms`);
};
const stamp = Date.now();
const today = new Date(Date.now() + 7 * 3600_000).toISOString().slice(0, 10);

// Nguồn cỡ tối đa F05a+F05b: 52 tuần, 7 buổi × 12 bài, 8 bữa × 15 món, thực đơn gốc cùng cỡ, 20 thực phẩm bổ sung
const owner = await call('POST', '/api/admin/students', { fullName: 'Perf F05c nguồn', email: `perf.f05c+${stamp}@example.com` });
const info = { name: 'Perf 52 tuần nhân bản', startDate: today, weeks: 52, sessionsPerWeek: 7, goal: 'Recomp', scheduleNote: 'Nghỉ Chủ nhật.' };
let source = await call('POST', `/api/admin/students/${owner.id}/phases`, info);
const exercises = (await call('GET', '/api/admin/exercises')).slice(0, 12);
const foods = (await call('GET', '/api/admin/foods')).filter((f) => !f.isHidden && f.unit === 'Gram').slice(0, 15);
if (exercises.length < 12 || foods.length < 15) throw new Error('Cần ≥ 12 bài và ≥ 15 thực phẩm gram không ẩn trong thư viện');
const sessions = Array.from({ length: 7 }, (_, d) => ({
  id: null, name: `Buổi ${d + 1}`, type: 'FULL BODY', muscleGroups: null, durationMinutes: 60, note: null, weekday: d,
  exercises: exercises.map((e) => ({ id: null, exerciseId: e.id, sets: 3, reps: '8-10', rir: '1-2', rpe: null, restSeconds: 120, note: 'Ghi chú perf' })),
}));
const meals = Array.from({ length: 8 }, (_, m) => ({
  id: null, originalMealId: null, name: `Bữa ${m + 1}`, startTime: `${String(6 + 2 * m).padStart(2, '0')}:00`,
  endTime: `${String(6 + 2 * m).padStart(2, '0')}:30`,
  items: foods.map((f, i) => ({ id: null, originalItemId: null, foodId: f.id, quantity: 50 + i })),
}));
const groups = ['PreWorkout', 'PostWorkout', 'Vitamin', 'Micronutrient'];
const supplements = Array.from({ length: 20 }, (_, i) => ({ name: `Bổ sung ${i + 1}`, dose: '1 viên', group: groups[i % 4], timing: 'Sau bữa sáng' }));
const targets = {
  steps: { kind: 'Range', from: 10000, to: 12000 }, sleep: { kind: 'AtLeast', from: 7, to: null }, water: { kind: 'Exact', from: 3, to: null },
  salt: { kind: 'AtLeast', from: 5, to: null }, weight: 'Giảm 0,2–0,3 kg/tuần',
};
source = await call('PUT', `/api/admin/phases/${source.id}`, {
  ...info, sessions, meals, pinOriginalMenu: true, supplements, targets,
  checkInMetrics: ['Weight', 'Steps', 'Sleep', 'Adherence', 'Waist'], version: source.version,
});

// NFR-001: 50 lần POST clone cho một học viên đích (bản nhân bản là Nháp nên được chồng ngày nhau — BR-013)
const target = await call('POST', '/api/admin/students', { fullName: 'Perf F05c đích', email: `perf.f05c.dich+${stamp}@example.com` });
const clones = [];
for (let i = 0; i < 50; i++) {
  const t = performance.now();
  await call('POST', `/api/admin/students/${target.id}/phases/clone`, { sourcePhaseId: source.id, startDate: today });
  clones.push(performance.now() - t);
}
report('POST clone (52 tuần, tối đa)', clones);

// NFR-002: 200 học viên × 10 phase (cộng dữ liệu sẵn có của coach), đo GET tìm trống và có từ khoá
for (let s = 0; s < 200; s++) {
  const st = await call('POST', '/api/admin/students', { fullName: `Nguyễn Perf ${s}`, email: `perf.f05c.${s}+${stamp}@example.com` });
  for (let p = 0; p < 10; p++) {
    await call('POST', `/api/admin/students/${st.id}/phases`, { ...info, name: `PPL perf ${s}-${p}`, weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null });
  }
}
for (const q of ['', 'nguyen', 'ppl']) {
  const times = [];
  for (let i = 0; i < 50; i++) {
    const t = performance.now();
    await call('GET', `/api/admin/phases${q ? `?q=${q}` : ''}`);
    times.push(performance.now() - t);
  }
  report(`GET /api/admin/phases?q=${q}`, times);
}
```
Expected: in ra p95 của `POST clone` < 500 ms và của cả 3 dòng `GET /api/admin/phases…` < 500 ms. Nếu vượt: ghi số đo + execution plan của `SELECT … FROM Phases WHERE CoachId = …` (SSMS / `SET STATISTICS TIME ON`) vào báo cáo task và báo controller — KHÔNG tự đổi thiết kế (ADR-004/005 là quyết định đã duyệt). Dữ liệu perf để lại trong DB compose (không ảnh hưởng e2e vì e2e kiểm theo Id).

- [ ] **Step 16: Commit**

```bash
git add frontend/projects/admin/src/app/plans/plan.models.ts frontend/projects/admin/src/app/plans/plans.api.ts \
  frontend/projects/admin/src/app/plans/plans.api.spec.ts frontend/projects/admin/src/app/plans/phase-clone.component.ts \
  frontend/projects/admin/src/app/plans/phase-clone.component.spec.ts frontend/projects/admin/src/app/plans/phase-list.component.ts \
  frontend/projects/admin/src/app/plans/phase-list.component.spec.ts frontend/e2e/steps/phase-clone.steps.ts frontend/e2e/support/world.ts
git commit -m "$(cat <<'EOF'
feat(admin): F05c panel "Nhân bản phase cũ" trên màn Giáo án + e2e @web

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```

