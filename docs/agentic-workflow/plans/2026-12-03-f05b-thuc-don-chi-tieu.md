---
doc-id: 2026-12-03-f05b-thuc-don-chi-tieu
status: ready
---

# F05b — Thực đơn và chỉ tiêu: Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). User mark Ready sau khi review. PO đã chốt OQ-07…OQ-23 ngày 2026-12-03 (spec §6) — theo đề xuất, trừ OQ-08 (bữa được chỉ có giờ bắt đầu), OQ-12 (lượng món không có mức tối đa), OQ-16 (chỉ tiêu không có mức trần).

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Coach soạn được trong phase nháp thực đơn theo bữa (món từ thư viện thực phẩm có bản chụp, lượng, số liệu và tổng tự tính, đổi món tự quy đổi lượng), chốt / so / về thực đơn gốc, thực phẩm bổ sung, chỉ tiêu hoạt động và chỉ số check-in — lưu cùng "Lưu nháp" của F05a; thư viện không xoá được thực phẩm đang có trong thực đơn hoặc thực đơn gốc (BR-f05b-thuc-don-chi-tieu-001→049).

**Architecture:** Mở rộng aggregate `Phase` của F05a: `Meal`/`MealItem` (bản chụp `FoodSnapshot`, `FoodQuantity`), bản gốc `OriginalMeal`/`OriginalMealItem`, `PhaseSupplement`, value object `ActivityTargets` + `[Flags] CheckInMetric` trên dòng `Phases`; số liệu/tổng/khác gốc tính ở Domain, không lưu. Lưu qua `PUT /api/admin/phases/{id}` hiện có, phần mới null = giữ nguyên; `GetAsync` nạp bằng `AsSplitQuery`. FK `…FoodId → Foods` NO ACTION + `PhaseFoodUsage` thay `NoFoodUsage`. Web admin hiện tab "Dinh dưỡng" và "Check-in và chỉ tiêu" trong màn Soạn phase theo `AdSoanGiaoAn`; đổi món tự tính lượng và đọc/viết chữ chỉ tiêu chạy ở web.

**Tech Stack:** .NET 10, EF Core 10, Liquibase 4.33.0, Reqnroll.xUnit, Testcontainers.MsSql · Angular 22 (zoneless), Vitest · @cucumber/cucumber + Playwright.

## Global Constraints

- Làm trên nhánh `main`, không worktree (quyết định của user). Không push.
- Dependency rule: `Api → Application → Domain`; `Infrastructure → Application, Domain`; Domain không tham chiếu EF/ASP.NET.
- Không gọi `DateTime.Now`/`DateTime.UtcNow` trong Domain/Application; ngày nghiệp vụ `DateOnly`, giờ ăn `TimeOnly`.
- Schema chỉ đổi qua Liquibase `database/changelog/v0.8.0/`; KHÔNG dùng `dotnet ef migrations`. Không thêm package mới.
- Thực đơn: mỗi phase đúng một thực đơn dùng chung mọi ngày; tên bữa bắt buộc ≤ 100 (sau trim); giờ ăn không bắt buộc: có cả hai, không có, hoặc chỉ có giờ bắt đầu (chỉ có giờ kết thúc thì không lưu); có cả hai thì bắt đầu không sau kết thúc; bữa và món có thứ tự do coach sắp, giữ khi lưu; nháp lưu được khi thực đơn trống hoặc bữa chưa có món.
- Món: chỉ thực phẩm đang không ẩn trong thư viện của coach (thêm hoặc đổi sang); được lặp, kể cả cùng bữa; giữ bản chụp tên, nhóm, đơn vị, kcal/Carb/Fat/Protein (hoặc không tính macro) lúc thêm; lượng gram số nguyên > 0; quả/scoop/muỗng/thìa bội 0,5 và > 0; không có mức tối đa nghiệp vụ (cột decimal(9,1); giá trị > 99.999.999,9 vượt khả năng lưu → `menu.quantity_invalid`).
- Số liệu món: gram = số liệu 100g × lượng / 100; đơn vị đếm = số liệu 1 đơn vị × lượng; không tính macro góp 0; tổng bữa/ngày luôn tính lại, không sửa tay, cộng từ số chưa làm tròn; chỉ làm tròn 1 chữ số thập phân, dấu phẩy, khi trình bày.
- Đổi món (chỉ ở web): macro chính Đạm→Protein, Tinh bột/Trái cây/Rau→Carb, Chất béo→Fat, Khác→không có; cùng macro chính, cùng gram, hai bên macro chính > 0 và lượng ra (đã làm tròn) ≥ 1 gram thì lượng mới = lượng cũ × macro chính cũ / macro chính mới, làm tròn tới 1 gram (≥ 0,5 lên); còn lại không tự tính, coach nhập lượng.
- Thực đơn gốc: chốt = chép thực đơn hiện tại (chốt lại thay bản cũ); đã có gốc thì món đổi thực phẩm/đổi lượng/thêm và bữa có món bị bỏ được đánh dấu khác gốc; chưa có gốc không đánh dấu; về gốc = đúng bản gốc (bữa, giờ ăn, món, lượng, thứ tự, bản chụp lúc chốt).
- Thực phẩm bổ sung: tên chữ tự do bắt buộc ≤ 100 (sau trim); liều ≤ 100, thời điểm ≤ 100 không bắt buộc; nhóm bắt buộc ∈ Pre-workout, Post-workout, Vitamin, Vi chất; Pre/Post-workout chỉ ngày tập, Vitamin/Vi chất mỗi ngày; thứ tự giữ khi lưu.
- Chỉ tiêu: bước/ngủ/nước/muối/cân nặng đều không bắt buộc; bước/ngủ/nước/muối là một số, khoảng từ–đến, hoặc chỉ "từ"; không âm; từ ≤ đến; bước số nguyên; ngủ/nước/muối tối đa 1 chữ số thập phân; không có mức trần nghiệp vụ (giá trị > 99.999.999,9 vượt khả năng lưu của cột → `target.kind_invalid`); cân nặng chữ ≤ 200.
- Check-in: tập con (có thể rỗng) của Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn (mỗi ngày), Vòng eo (mỗi tuần); phase mới mặc định 4 chỉ số đầu.
- Lưu: dựa trên phiên bản cũ → 409 `phase.version_conflict`; học viên Đã kết thúc → 409 `phase.student_ended` (tạm dừng vẫn sửa được); thực phẩm có trong thực đơn hoặc thực đơn gốc của bất kỳ phase nào (kể cả Nháp) không xoá được (409 `food.in_use`).
- Mã lỗi và câu chữ theo bảng API Contracts của tech-design, nguyên văn.
- `NFR-f05b-thuc-don-chi-tieu-001`: mở/lưu phase F05a tối đa + 8 bữa × 15 món + gốc cùng cỡ + 20 thực phẩm bổ sung p95 < 500 ms (kiểm tay Task 9). `NFR-f05b-thuc-don-chi-tieu-002`: AdminOnly, lọc `CoachId` cho phase và thực phẩm, học viên 403. `NFR-f05b-thuc-don-chi-tieu-003`: phase có trước F05b mở/lưu được (thực đơn trống, gốc null, chỉ tiêu trống, check-in mặc định). `NFR-f05b-thuc-don-chi-tieu-004`: rời trang còn thay đổi ở 2 tab mới thì hỏi xác nhận.
- FE bám **chính xác** prototype `docs/duobexiuuu-coaching-design.html` page `AdSoanGiaoAn` nhánh `isDD` (Dinh dưỡng) và `isCI` (Check-in và chỉ tiêu); phần *suy ra* theo tech-design §3 UI (OQ-21). Số trình bày luôn 1 chữ số thập phân dấu phẩy ("46,0" — spec thắng `f1` của prototype). Breakpoint 880px; không hard-code màu; kiểm ở 390px và 1280px.
- Living doc `features/giao-an/soan/thuc-don-chi-tieu.feature` đã chốt — KHÔNG sửa. `@api` chạy Reqnroll, `@web` chạy CucumberJS.
- `reqnroll.json` `missingOrPendingStepsOutcome: Error`: scenario của task sau fail missing step cho tới khi được bind; mọi lỗi khác phải sửa.
- Annotation truy vết: `// @BR-f05b-thuc-don-chi-tieu-<số>` / `// @ADR-f05b-thuc-don-chi-tieu-<số>` tại code thực thi và trên test (SQL `-- @…`, TS `// @…`).
- Lệnh verify tổng: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"` và `cd frontend && npm run test:ci`. Máy ít RAM: dừng docker compose trước khi chạy suite backend.
- Commit message kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
  ```

## File Structure

```
database/changelog/
  db.changelog-master.xml                                  M  include v0.8.0/changelog.xml (Task 1)
  v0.8.0/changelog.xml, 0001-phase-menu.xml, 0002-phase-supplements.xml, 0003-phase-targets.xml   C (Task 1)
  v0.8.0/scripts/000{1,2,3}-*.sql, v0.8.0/rollback/000{1,2,3}-*.rollback.sql                     C (Task 1)
backend/src/Coaching.Domain/
  Plans/Phase.cs                                           M  Task 1,2,4,5,6
  Plans/IPhaseRepository.cs                                M  Task 7 (UsesFoodAsync)
  Plans/{Meal,MealTime,MealDraft}.cs                       C  Task 1
  Plans/{MealItem,FoodSnapshot,FoodQuantity}.cs            C  Task 2
  Plans/MacroAmounts.cs                                    C  Task 3
  Plans/{OriginalMeal,OriginalMealItem,MenuComparison}.cs  C  Task 4
  Plans/{PhaseSupplement,SupplementDraft,SupplementGroup}.cs                                     C  Task 5
  Plans/{ActivityTarget,TargetKind,TargetRule,ActivityTargets,CheckInMetric,CheckInMetrics}.cs   C  Task 6
  Foods/IFoodRepository.cs                                 M  Task 2 (ListByIdsAsync)
backend/src/Coaching.Application/
  Plans/Commands/SavePhase.cs                              M  Task 1,2,4,5,6,7
  Plans/{PhaseDtos,PhaseErrors}.cs                         M  Task 1–7
  Plans/PlanFoodLibrary.cs                                 C  Task 2
  Plans/MenuMapping.cs                                     C  Task 1 (Task 2,3,4 mở rộng)
  Plans/PhaseFoodUsage.cs                                  C  Task 7
  Foods/Commands/DeleteFood.cs, DependencyInjection.cs     M  Task 7
  Common/ReferenceConstraintException.cs                   M  Task 2 (ConstraintName)
backend/src/Coaching.Infrastructure/Persistence/
  Configurations/MealConfiguration.cs                      C  Task 1
  Configurations/MealItemConfiguration.cs                  C  Task 2
  Configurations/{OriginalMeal,OriginalMealItem}Configuration.cs   C  Task 4
  Configurations/PhaseSupplementConfiguration.cs           C  Task 5
  Configurations/PhaseConfiguration.cs                     M  Task 1,4,5,6
  Repositories/PhaseRepository.cs                          M  Task 1 (AsSplitQuery), 2,4,5 (Include), 7 (UsesFoodAsync)
  Repositories/FoodRepository.cs                           M  Task 2 (ListByIdsAsync)
  AppDbContext.cs                                          M  Task 2 (tên constraint 547)
backend/tests/
  Coaching.Domain.Tests/Plans/{PhaseMenuTests,MealItemTests,FoodQuantityTests,MacroAmountsTests,MenuComparisonTests,PhaseOriginalMenuTests,PhaseSupplementTests,ActivityTargetTests,CheckInMetricsTests}.cs   C
  Coaching.Api.IntegrationTests/Plans/{PhaseMenuRequests,PhaseNutritionSchemaTests,PhaseMenuApiTests,MealItemApiTests,MenuTotalsApiTests,OriginalMenuApiTests,PhaseSupplementApiTests,PhaseTargetApiTests,PhaseNutritionSaveTests,FoodInUseTests}.cs   C
  Coaching.Acceptance/Support/{MenuApi,MenuText}.cs        C  Task 1 (Task 2–7 mở rộng)
  Coaching.Acceptance/Steps/{PhaseMenuSteps,PhaseOriginalMenuSteps,PhaseSupplementSteps,PhaseTargetSteps,FoodInMenuSteps}.cs   C
frontend/projects/admin/src/app/plans/
  plan.models.ts, plans.api.ts                             M  Task 3 (model nutrition), 4, 6
  {nutrition-math,menu-diff,target-text}.ts + .spec.ts     C  Task 3, 4, 6
  food-swap.ts + .spec.ts                                  C  Task 8
  {menu-editor,supplements-editor}.component.{ts,html,scss,spec.ts}   C  Task 8
  targets-editor.component.{ts,html,scss,spec.ts}          C  Task 9
  phase-editor.component.{ts,html,scss,spec.ts}            M  Task 8, 9
frontend/e2e/steps/menu-editor.steps.ts                    C  Task 8
CLAUDE.md                                                  —  không đổi route (dùng `/hoc-vien/:id/giao-an/:phaseId`)
```

---

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Schema v0.8.0 + bữa trong thực đơn (PUT/GET mở rộng, tương thích F05a) | BR-001–007; ADR-001, 002, 013 |
| 2 | Món trong bữa: thư viện, bản chụp, lượng | BR-008–012; ADR-003 |
| 3 | Số liệu món, tổng bữa, tổng ngày (C# + `nutrition-math.ts`) | BR-013–018; ADR-004 |
| 4 | Thực đơn gốc: chốt, khác gốc, về gốc (C# + `menu-diff.ts`) | BR-023–027; ADR-006, 007, 008 |
| 5 | Thực phẩm bổ sung | BR-028–034; ADR-011 |
| 6 | Chỉ tiêu hoạt động + chỉ số check-in (C# + `target-text.ts`) | BR-035–046; ADR-009, 010 |
| 7 | Lưu an toàn, quyền, thực phẩm đang dùng | BR-047–049; ADR-012 |
| 8 | [UI] Tab "Dinh dưỡng" (thực đơn, đổi món, gốc, thực phẩm bổ sung) + e2e @web | BR-019–022; ADR-005 |
| 9 | [UI] Tab "Check-in và chỉ tiêu" + kiểm tay (prototype, p95) | — |

---

## Ghép plan (đọc trước khi chạy)

Plan do 4 người viết song song rồi ghép; các quyết định liên task dưới đây là **bản chốt** — task nào nói khác thì theo mục này.

- **`SavePhaseCommand` cuối cùng** (positional, mỗi task thêm đúng phần của mình, mọi tham số F05b `= null` để caller F05a `PhaseApi.ToCommand` / `PhaseRequests.SaveCommand` vẫn biên dịch; khi chèn tham số mới nhớ thêm dấu phẩy sau tham số trước, tham số cuối không có dấu phẩy):
  ```csharp
  public sealed record SavePhaseCommand(
      string? Name, DateOnly? StartDate, int? Weeks, int? SessionsPerWeek, string? Goal, string? ScheduleNote,
      IReadOnlyList<SessionDraft>? Sessions, string? Version,
      IReadOnlyList<MealCommand?>? Meals = null,              // Task 1
      bool? PinOriginalMenu = null,                           // Task 4
      IReadOnlyList<SupplementCommand?>? Supplements = null,  // Task 5
      TargetsCommand? Targets = null,                         // Task 6
      IReadOnlyList<string?>? CheckInMetrics = null);         // Task 6
  ```
  Code dùng `c with { … }` theo tên — không task nào gọi constructor positional đầy đủ.
- **`MenuMapping.cs`**: Task 4 viết lại trọn file nhưng PHẢI giữ `ToDrafts`/`TryParseTime` của Task 1 (handler gọi `MenuMapping.ToDrafts`). Bản trong Task 4 Step 7 đã gồm chúng.
- **Nhánh (b) của `Phase.ReplaceMenu`** (Task 4): sửa đúng lời gọi Task 2 `.Select(item => MealItem.Check(item, rows, claimedItems, snapshotFor))` trong vòng `foreach (var draft in meals)`; `meals = LinkToOriginal(meals);` là câu đầu tiên sau các `ThrowIfNull`.
- **Sở hữu step Reqnroll**: mỗi câu bind đúng một lần, ở task được ghi trong bảng "step dùng lại" của task đó; task sau KHÔNG bind lại (Task 7 dùng lại Given của Task 4; Task 3 sở hữu `^món "X" có (.+)$`; Task 2 sở hữu `^bữa "Z" (?:vẫn )?có món …$` và `^coach thêm <số> <đơn vị> "F" vào bữa "Z"$` với số `([\d,]+)`, không `.+`). Ngoại lệ duy nhất: `coach lưu phase với "A" đứng trước "B"` — Task 1 bind không scope (bữa), Task 5 bind bản `[Scope(Tag = "BR-f05b-thuc-don-chi-tieu-034")]` (thực phẩm bổ sung); Reqnroll chọn binding có scope khớp. Nếu bản Reqnroll đang dùng báo `Ambiguous`, làm theo phương án dự phòng ghi ở phần Expected của bước chạy acceptance Task 5 (bỏ `MoveBefore`, cho binding Task 1 xử lý cả thực phẩm bổ sung). Đã mô phỏng: 317 step `@api` của living doc mỗi step khớp đúng 1 binding sau Task 7; không tạo nhập nhằng mới cho 1100 step của các feature khác.
- **Số scenario `@api` còn thiếu step sau mỗi task** (97 pickle): 84 → 67 → 58 → 50 → 32 → 6 → 0 (sau Task 1…7).
- **Support dùng chung (acceptance)**: `MenuApi(StudentApi students, PhaseApi phases, FoodApi foods)`; `MenuApi.EnsureFoodAsync`, `SaveMenuAsync/TrySaveMenuAsync(…, pin)` (pin bật từ Task 4), `PinAsync` (Task 4), `SaveSupplementsAsync/TrySaveSupplementsAsync` (Task 5); trạng thái chia sẻ giữa lớp step: `PhaseApi.Opened`, `FoodApi.Deleted` (Task 7 dời từ `PhaseDraftSteps._places` / `FoodVisibilitySteps._deleted`).
- **Fixture TS `PhaseDetail`**: task nào thêm trường bắt buộc vào `PhaseDetail` (Task 3 `menu`, Task 4 `originalMenu`, Task 5 `supplements`, Task 6 `targets` + `checkInMetrics`) tự sửa fixture trong `plan.models.spec.ts`, `phase-editor.component.spec.ts`, `session-add.component.spec.ts` — CHỈ dòng `PhaseDetail` (nhận ra bằng `weekRanges: [], version: 'AAAAAAAAB9E=',` và literal `PhaseDetail` của test Task 3), KHÔNG sửa dòng body PUT kỳ vọng (cũng có `version: 'AAAAAAAAB9E=',`). Task 8/9 chỉ ghi đè qua `phase({ … })`. Body PUT TS bản cuối là `SavePhaseBody` của Task 8 Step 13.
- **`parseTarget`** (Task 6): đọc chữ VÀ kiểm luật số (âm, số nguyên, 1 chữ số thập phân, vượt khả năng lưu, từ > đến — không có mức trần nghiệp vụ, OQ-16) với câu báo trùng server, nhận cả `-` thường làm khoảng; Task 9 chỉ hiển thị `parsed.error`, server vẫn kiểm lại.
- **PO chốt OQ-07…OQ-23 (2026-12-03)** — đã áp vào mọi task, không còn đề xuất tạm: OQ-08 → bữa có cả hai giờ, không có giờ, hoặc chỉ có giờ bắt đầu; chỉ có giờ kết thúc → 400 `meal.time_incomplete` "Bữa có giờ kết thúc thì phải có giờ bắt đầu." (CHECK `CK_*Meals_Time_EndNeedsStart`). OQ-12/13 → lượng món không có mức tối đa (gram số nguyên > 0, đơn vị đếm bội 0,5 > 0; cột `decimal(9,1)`; `food-swap.ts` chỉ trả null khi làm tròn ra 0 gram). OQ-16 → chỉ tiêu không có mức trần (bỏ `target.too_large`; ngủ/nước/muối `decimal(9,1)`). Giá trị vượt khả năng lưu của cột (> 99.999.999,9) là dữ liệu không hợp lệ (`menu.quantity_invalid` / `target.kind_invalid`), không phải mức trần nghiệp vụ.

---

### Task 1: Schema v0.8.0 + bữa trong thực đơn (PUT/GET mở rộng, tương thích F05a)

**Files:**
- Create: `database/changelog/v0.8.0/changelog.xml`, `0001-phase-menu.xml`, `0002-phase-supplements.xml`, `0003-phase-targets.xml`, `scripts/0001-phase-menu.sql`, `scripts/0002-phase-supplements.sql`, `scripts/0003-phase-targets.sql`, `rollback/0001-phase-menu.rollback.sql`, `rollback/0002-phase-supplements.rollback.sql`, `rollback/0003-phase-targets.rollback.sql` (tag `v0.8.0` cuối) — TẤT CẢ bảng/cột của tech-design Data Model (4 bảng thực đơn, `PhaseSupplements`, 13 cột chỉ tiêu + `CheckInMetrics`).
- Modify: `database/changelog/db.changelog-master.xml`.
- Create: `backend/src/Coaching.Domain/Plans/{Meal,MealTime,MealDraft}.cs`; `backend/src/Coaching.Application/Plans/MenuMapping.cs`; `backend/src/Coaching.Infrastructure/Persistence/Configurations/MealConfiguration.cs`.
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs`, `backend/src/Coaching.Application/Plans/{PhaseDtos,PhaseErrors}.cs`, `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs`, `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs`, `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`.
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PhaseMenuTests.cs`; `backend/tests/Coaching.Api.IntegrationTests/Plans/{PhaseMenuRequests,PhaseNutritionSchemaTests,PhaseMenuApiTests}.cs`; `backend/tests/Coaching.Acceptance/Support/{MenuApi,MenuText}.cs`; `backend/tests/Coaching.Acceptance/Steps/PhaseMenuSteps.cs`; Modify `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSchemaTests.cs` (F05a — nới kiểm changelog/tag v0.8.0).

**Interfaces:**
- Consumes: F05a `Phase`, `SavePhaseCommand`, `SavePhaseHandler`, `PhaseDetailDto.From`, `PhaseApi.ToCommand/TrySaveAsync`, `PhaseErrors.VersionConflict/StudentEnded`.
- Produces:
  ```csharp
  // Domain/Plans
  public sealed record MealTime(TimeOnly Start, TimeOnly? End) { static MealTime? Create(TimeOnly? start, TimeOnly? end); } // meal.time_incomplete (chỉ có giờ kết thúc), meal.time_reversed
  public sealed record MealDraft(Guid? Id, Guid? OriginalMealId, string? Name, TimeOnly? StartTime, TimeOnly? EndTime, IReadOnlyList<MealItemDraft> Items);
  public sealed class Meal : Entity<Guid> { const int NameMaxLength = 100; int Position; string Name; MealTime? Time; Guid? OriginalMealId; IReadOnlyList<MealItem> Items; } // meal.name_required, meal.name_too_long
  // Phase: IReadOnlyList<Meal> Meals (ordered by Position)
  public sealed record MealItemDraft(Guid? Id, Guid? OriginalItemId, Guid FoodId, decimal? Quantity); // declared in MealDraft.cs by Task 1 (shape only); used from Task 2
  public void ReplaceMenu(IReadOnlyList<MealDraft> meals); // Task 1: validate-all-then-write, bữa only, Items of drafts are ignored (interim, no test asserts items).
  // Task 2 REPLACES it with ReplaceMenu(IReadOnlyList<MealDraft> meals, Func<Guid, FoodSnapshot?> snapshotFor) (one-arg overload removed; handler always passes PlanFoodLibrary.SnapshotFor) — same pattern as F05a ReplaceSessions.
  // Application
  public sealed record MealCommand(Guid? Id, Guid? OriginalMealId, string? Name, string? StartTime /*"HH:mm"*/, string? EndTime, IReadOnlyList<MealItemCommand?>? Items);
  // SavePhaseCommand += IReadOnlyList<MealCommand?>? Meals (null = giữ nguyên; phần tử null → 400 phase.menu_invalid)
  public sealed record MealItemCommand(Guid? Id, Guid? OriginalItemId, Guid FoodId, decimal? Quantity); // declared Task 1, mapped from Task 2
  public sealed record MealItemDto(Guid Id, int Position, Guid FoodId, Guid? OriginalItemId, string Name, string Group, string Unit, decimal Quantity, MacroDto? Per, MacroDto Amounts, bool DiffersFromOriginal); // declared Task 1 (Items = [] until Task 2); Group/Unit = enum names "Protein"/"Gram"…
  public sealed record MacroDto(decimal Kcal, decimal Carb, decimal Fat, decimal Protein);
  public sealed record MealDto(Guid Id, int Position, string Name, string? StartTime, string? EndTime, Guid? OriginalMealId, bool DiffersFromOriginal, MacroDto Totals, IReadOnlyList<MealItemDto> Items);
  public sealed record MenuDto(IReadOnlyList<MealDto> Meals, MacroDto Totals);
  // PhaseDetailDto += MenuDto Menu (Task 1), MenuDto? OriginalMenu (Task 4), IReadOnlyList<SupplementDto> Supplements (Task 5), TargetsDto Targets, IReadOnlyList<CheckInMetricDto> CheckInMetrics (Task 6) — appended at the END of the positional record, in this order
  public static class MenuMapping { static MenuDto ToMenu(Phase p); }   // Task 1: totals = 0, DiffersFromOriginal = false
  // PhaseErrors += MenuInvalid 400 "phase.menu_invalid"; meal.* codes come from DomainException
  ```
  Error codes: `phase.menu_invalid`, `meal.name_required`, `meal.name_too_long`, `meal.time_incomplete`, `meal.time_reversed` (câu chữ nguyên văn tech-design).
  Infra: `MealConfiguration` → `PhaseMeals` (`StartTime`/`EndTime` time(0), `OriginalMealId` không FK); `PhaseConfiguration` `HasMany(Meals)` cascade; `PhaseRepository.GetAsync` thêm `.Include(p => p.Meals)` và `.AsSplitQuery()`.

**Owns:** `@BR-f05b-thuc-don-chi-tieu-001`, `@BR-f05b-thuc-don-chi-tieu-002`, `@BR-f05b-thuc-don-chi-tieu-003`, `@BR-f05b-thuc-don-chi-tieu-004`, `@BR-f05b-thuc-don-chi-tieu-005`, `@BR-f05b-thuc-don-chi-tieu-006`, `@BR-f05b-thuc-don-chi-tieu-007` | `@ADR-f05b-thuc-don-chi-tieu-001`, `@ADR-f05b-thuc-don-chi-tieu-002`, `@ADR-f05b-thuc-don-chi-tieu-013`
Covers NFR: `NFR-f05b-thuc-don-chi-tieu-003` (body F05a vẫn hợp lệ, phase cũ mở được).

**Files (bổ sung so với skeleton — lệch có chủ đích):**
- Modify: `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSchemaTests.cs` — test F05a khẳng định đúng danh sách cột/CHECK của `Phases` và "v0.7.0-tag là changeset cuối"; v0.8.0 thêm 14 cột + 5 CHECK vào `Phases` và tag mới nên đổi sang "chứa đủ cột/CHECK v0.7.0" và "v0.7.0-tag là changeset cuối của v0.7.0" (như F05a đã làm với `FoodSchemaTests`).
- `Meal` của Task 1 **chưa có** `Items` (lớp `MealItem` do Task 2 tạo); `MealDto.Items` luôn `[]` tới Task 2. `MealCommand.Items` được map sang `MealItemDraft` ngay từ Task 1 (để chặn phần tử null bằng `phase.menu_invalid`); `ReplaceMenu` một tham số bỏ qua chúng.
- Giờ ăn sai định dạng (không phải "HH:mm", vd "25:00") → 400 `phase.menu_invalid` (thân request hỏng, không phải lỗi nghiệp vụ — không thêm mã ngoài bảng tech-design).
- `MenuApi.SaveMenuAsync/TrySaveMenuAsync(..., bool pin = false)`: Task 1 ném `NotSupportedException` khi `pin = true`; Task 4 thay bằng `PinOriginalMenu = pin ? true : null`.
- Living docs bind: 13 scenario `@api` của Rule BR-001…005, 007 (BR-006 cần món → Task 2). KHÔNG sửa `.feature`.

Ghi chú bind step (regex neo `^…$`; không trùng `PhaseSteps`/`PhaseSessionSteps`/`SessionExerciseSteps` vì phần đuôi khác — "với buổi …", "dài N tuần$", "được lưu$", "buổi … có thứ tự"):

| Step trong living doc | Binding (Task 1, `PhaseMenuSteps`) |
|---|---|
| `học viên "…" có phase nháp "…" dài 4 tuần, có cả ngày tập và ngày nghỉ` | `DraftWithTrainingAndRestDays` |
| `coach soạn thực đơn 5 bữa cho phase đó` | `ComposeMeals` |
| `phase "…" có một thực đơn 5 bữa dùng chung cho mọi ngày tập và ngày nghỉ của 4 tuần` | `OneSharedMenu` |
| `học viên "…" có phase nháp "…"` | F05a `PhaseSteps.HasDraft` (dùng lại) |
| `coach thêm bữa "…"[ không có giờ ăn \| chưa có món] vào thực đơn của phase đó` | `AddMeal` |
| `coach thêm một bữa với tên chỉ có khoảng trắng …` / `coach thêm bữa có tên dài 101 ký tự …` | `AddBlankMeal` / `AddLongMeal` |
| `coach thêm bữa "…" ăn từ HH:mm đến HH:mm …` / `… ăn từ HH:mm mà không có giờ kết thúc …` / `… ăn đến HH:mm mà không có giờ bắt đầu …` | `AddTimedMeal` / `AddMealWithStartOnly` / `AddMealWithEndOnly` |
| `thực đơn của phase "…" có bữa "…"` / `… có bữa "…" không có giờ ăn` | `MenuHasMeal` / `MenuHasMealWithoutTime` |
| `bữa "…" của phase "…" có giờ ăn HH:mm–HH:mm` / `… có giờ bắt đầu HH:mm và không có giờ kết thúc` | `MealHasTime` / `MealHasStartOnly` |
| `phase không được lưu vì thiếu tên bữa` / `… tên bữa quá 100 ký tự` / `… bữa có giờ kết thúc thì phải có giờ bắt đầu` / `… giờ bắt đầu của bữa sau giờ kết thúc` | `NameMissing` / `NameTooLong` / `TimeIncomplete` / `TimeReversed` |
| `học viên "…" có phase nháp "…" với thực đơn gồm "A", "B", "C"` | `DraftWithMeals` |
| `coach lưu phase với "A" đứng trước "B"` / `khi mở lại phase, thực đơn có thứ tự …` | `MoveMealBefore` / `MenuOrderIs` |
| `học viên "…" có phase nháp "…" chưa có thực đơn` / `coach lưu phase đó` | `DraftWithoutMenu` / `SavePhase` |
| `phase "…" được lưu với thực đơn chưa có bữa nào` / `phase "…" được lưu với bữa "…" chưa có món` | `SavedWithEmptyMenu` / `SavedWithEmptyMeal` |
| shared (dùng ở Task 2–8): `học viên "…" có phase nháp "…" với bữa "…"`, `… với thực đơn N bữa` | `DraftWithMeal`, `DraftWithMealCount` |

- [ ] **Step 1: Viết schema test cho v0.8.0**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseNutritionSchemaTests.cs`:

```csharp
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Liquibase v0.8.0 (F05b): thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu + chỉ số check-in trên Phases.</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseNutritionSchemaTests(ApiFactory factory)
{
    private static async Task<string[]> ListAsync(AppDbContext db, FormattableString sql) =>
        (await db.Database.SqlQuery<string>(sql).ToListAsync()).Order(StringComparer.Ordinal).ToArray();

    private static Task<string[]> ColumnsAsync(AppDbContext db, string table) =>
        ListAsync(db, $"SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {table}");

    /// <summary>"Bảng.Cột:kiểu(cỡ)" + "?" khi NULL, mọi cột trừ Id.</summary>
    private static Task<string[]> TypesAsync(AppDbContext db, string table) =>
        ListAsync(db, $"SELECT CONCAT(TABLE_NAME, '.', COLUMN_NAME, ':', DATA_TYPE, CASE WHEN DATA_TYPE = 'decimal' THEN CONCAT('(', NUMERIC_PRECISION, ',', NUMERIC_SCALE, ')') WHEN DATA_TYPE = 'time' THEN CONCAT('(', DATETIME_PRECISION, ')') WHEN DATA_TYPE = 'nvarchar' THEN CONCAT('(', CHARACTER_MAXIMUM_LENGTH, ')') ELSE '' END, CASE WHEN IS_NULLABLE = 'YES' THEN '?' ELSE '' END) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {table} AND COLUMN_NAME <> 'Id'");

    private static Task<int> CountAsync(AppDbContext db, FormattableString sql) => db.Database.SqlQuery<int>(sql).SingleAsync();

    // @ADR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-001: changeset v0.8.0-0001 tạo 4 bảng thực đơn; bữa/món xoá theo
    // phase (CASCADE); món trỏ thư viện bằng FK NO ACTION tên cố định (ADR-f05b-thuc-don-chi-tieu-012); lineage không FK (ADR-f05b-thuc-don-chi-tieu-008)
    [Fact]
    public async Task Changelog_v0_8_0_0001_creates_the_menu_tables()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await CountAsync(db,
            $"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.8.0-0001-phase-menu"}"));

        Assert.Equal(
            new[]
            {
                "PhaseMeals.EndTime:time(0)?", "PhaseMeals.Name:nvarchar(100)", "PhaseMeals.OriginalMealId:uniqueidentifier?",
                "PhaseMeals.PhaseId:uniqueidentifier", "PhaseMeals.Position:int", "PhaseMeals.StartTime:time(0)?",
            },
            await TypesAsync(db, "PhaseMeals"));
        Assert.Equal(
            new[]
            {
                "PhaseMealItems.Carb:decimal(9,2)?", "PhaseMealItems.Fat:decimal(9,2)?", "PhaseMealItems.FoodGroup:nvarchar(20)",
                "PhaseMealItems.FoodId:uniqueidentifier", "PhaseMealItems.Kcal:decimal(9,2)?", "PhaseMealItems.MealId:uniqueidentifier",
                "PhaseMealItems.Name:nvarchar(100)", "PhaseMealItems.OriginalItemId:uniqueidentifier?", "PhaseMealItems.Position:int",
                "PhaseMealItems.Protein:decimal(9,2)?", "PhaseMealItems.Quantity:decimal(9,1)", "PhaseMealItems.Unit:nvarchar(20)",
            },
            await TypesAsync(db, "PhaseMealItems"));
        Assert.Equal(
            new[]
            {
                "PhaseOriginalMeals.EndTime:time(0)?", "PhaseOriginalMeals.Name:nvarchar(100)", "PhaseOriginalMeals.PhaseId:uniqueidentifier",
                "PhaseOriginalMeals.Position:int", "PhaseOriginalMeals.StartTime:time(0)?",
            },
            await TypesAsync(db, "PhaseOriginalMeals"));
        Assert.Equal(
            new[]
            {
                "PhaseOriginalMealItems.Carb:decimal(9,2)?", "PhaseOriginalMealItems.Fat:decimal(9,2)?",
                "PhaseOriginalMealItems.FoodGroup:nvarchar(20)", "PhaseOriginalMealItems.FoodId:uniqueidentifier",
                "PhaseOriginalMealItems.Kcal:decimal(9,2)?", "PhaseOriginalMealItems.Name:nvarchar(100)",
                "PhaseOriginalMealItems.OriginalMealId:uniqueidentifier", "PhaseOriginalMealItems.Position:int",
                "PhaseOriginalMealItems.Protein:decimal(9,2)?", "PhaseOriginalMealItems.Quantity:decimal(9,1)",
                "PhaseOriginalMealItems.Unit:nvarchar(20)",
            },
            await TypesAsync(db, "PhaseOriginalMealItems"));

        Assert.Equal(
            new[]
            {
                "FK_PhaseMealItems_Foods_FoodId:NO_ACTION", "FK_PhaseMealItems_PhaseMeals_MealId:CASCADE",
                "FK_PhaseMeals_Phases_PhaseId:CASCADE", "FK_PhaseOriginalMealItems_Foods_FoodId:NO_ACTION",
                "FK_PhaseOriginalMealItems_PhaseOriginalMeals_OriginalMealId:CASCADE", "FK_PhaseOriginalMeals_Phases_PhaseId:CASCADE",
            },
            await ListAsync(db, $"SELECT CONCAT([name] COLLATE DATABASE_DEFAULT, ':', [delete_referential_action_desc] COLLATE DATABASE_DEFAULT) AS [Value] FROM sys.foreign_keys WHERE [parent_object_id] IN (OBJECT_ID(N'PhaseMeals'), OBJECT_ID(N'PhaseMealItems'), OBJECT_ID(N'PhaseOriginalMeals'), OBJECT_ID(N'PhaseOriginalMealItems'))"));

        Assert.Equal(
            new[]
            {
                "CK_PhaseMealItems_Nutrition_AllOrNone", "CK_PhaseMealItems_Quantity", "CK_PhaseMeals_Time_EndNeedsStart",
                "CK_PhaseMeals_Time_Order", "CK_PhaseOriginalMealItems_Nutrition_AllOrNone", "CK_PhaseOriginalMealItems_Quantity",
                "CK_PhaseOriginalMeals_Time_EndNeedsStart", "CK_PhaseOriginalMeals_Time_Order",
            },
            await ListAsync(db, $"SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN (OBJECT_ID(N'PhaseMeals'), OBJECT_ID(N'PhaseMealItems'), OBJECT_ID(N'PhaseOriginalMeals'), OBJECT_ID(N'PhaseOriginalMealItems'))"));

        Assert.Equal(
            new[]
            {
                "IX_PhaseMealItems_FoodId", "IX_PhaseMealItems_MealId", "IX_PhaseMeals_PhaseId", "IX_PhaseOriginalMealItems_FoodId",
                "IX_PhaseOriginalMealItems_OriginalMealId", "IX_PhaseOriginalMeals_PhaseId",
            },
            await ListAsync(db, $"SELECT [name] AS [Value] FROM sys.indexes WHERE [object_id] IN (OBJECT_ID(N'PhaseMeals'), OBJECT_ID(N'PhaseMealItems'), OBJECT_ID(N'PhaseOriginalMeals'), OBJECT_ID(N'PhaseOriginalMealItems')) AND [is_primary_key] = 0"));
    }

    // @ADR-f05b-thuc-don-chi-tieu-011 @ADR-f05b-thuc-don-chi-tieu-009 @ADR-f05b-thuc-don-chi-tieu-010: changeset 0002 tạo PhaseSupplements;
    // 0003 thêm 13 cột chỉ tiêu + CheckInMetrics tinyint NOT NULL DEFAULT 15 vào Phases (phase cũ nhận mặc định — NFR-f05b-thuc-don-chi-tieu-003)
    [Fact]
    public async Task Changelog_v0_8_0_0002_0003_create_supplements_targets_and_check_in_columns()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(2, await CountAsync(db,
            $"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] IN ({"v0.8.0-0002-phase-supplements"}, {"v0.8.0-0003-phase-targets"})"));

        Assert.Equal(
            new[]
            {
                "PhaseSupplements.Dose:nvarchar(100)?", "PhaseSupplements.Group:nvarchar(20)", "PhaseSupplements.Name:nvarchar(100)",
                "PhaseSupplements.PhaseId:uniqueidentifier", "PhaseSupplements.Position:int", "PhaseSupplements.Timing:nvarchar(100)?",
            },
            await TypesAsync(db, "PhaseSupplements"));
        Assert.Equal(new[] { "FK_PhaseSupplements_Phases_PhaseId:CASCADE" },
            await ListAsync(db, $"SELECT CONCAT([name] COLLATE DATABASE_DEFAULT, ':', [delete_referential_action_desc] COLLATE DATABASE_DEFAULT) AS [Value] FROM sys.foreign_keys WHERE [parent_object_id] = OBJECT_ID(N'PhaseSupplements')"));
        Assert.Equal(new[] { "IX_PhaseSupplements_PhaseId" },
            await ListAsync(db, $"SELECT [name] AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'PhaseSupplements') AND [is_primary_key] = 0"));

        var targetColumns = (await TypesAsync(db, "Phases"))
            .Where(c => c.Contains("Kind", StringComparison.Ordinal) || c.Contains("From", StringComparison.Ordinal)
                || c.Contains("To:", StringComparison.Ordinal) || c.Contains("WeightTarget", StringComparison.Ordinal)
                || c.Contains("CheckInMetrics", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(
            new[]
            {
                "Phases.CheckInMetrics:tinyint", "Phases.SaltFrom:decimal(9,1)?", "Phases.SaltKind:nvarchar(10)?",
                "Phases.SaltTo:decimal(9,1)?", "Phases.SleepFrom:decimal(9,1)?", "Phases.SleepKind:nvarchar(10)?",
                "Phases.SleepTo:decimal(9,1)?", "Phases.StepsFrom:int?", "Phases.StepsKind:nvarchar(10)?", "Phases.StepsTo:int?",
                "Phases.WaterFrom:decimal(9,1)?", "Phases.WaterKind:nvarchar(10)?", "Phases.WaterTo:decimal(9,1)?",
                "Phases.WeightTarget:nvarchar(200)?",
            },
            targetColumns);

        Assert.Equal("((15))", await db.Database.SqlQuery<string>(
                $"SELECT [definition] AS [Value] FROM sys.default_constraints WHERE [name] = {"DF_Phases_CheckInMetrics"}")
            .SingleAsync());
        Assert.Equal(
            new[]
            {
                "CK_PhaseSupplements_Group", "CK_Phases_CheckInMetrics", "CK_Phases_SaltKind", "CK_Phases_SleepKind",
                "CK_Phases_StepsKind", "CK_Phases_WaterKind",
            },
            await ListAsync(db, $"SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN (OBJECT_ID(N'PhaseSupplements'), OBJECT_ID(N'Phases')) AND [name] NOT IN ('CK_Phases_Weeks', 'CK_Phases_SessionsPerWeek')"));
    }

    // @ADR-f05b-thuc-don-chi-tieu-010 NFR-f05b-thuc-don-chi-tieu-003: dòng Phases ghi bởi code chưa biết cột mới nhận CheckInMetrics = 15
    [Fact]
    public async Task Phase_rows_written_without_the_new_columns_get_the_default_check_in_metrics()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseSessionRequests.NewPhaseAsync(admin);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(15, await CountAsync(db,
            $"SELECT CAST([CheckInMetrics] AS int) AS [Value] FROM [Phases] WHERE [Id] = {phase.Id}"));
    }

    // CHECK ở DB là lưới an toàn (luật đầy đủ ở Domain): chỉ có giờ kết thúc, giờ ngược, lượng 0 đều bị SQL Server từ chối
    [Theory]
    [InlineData("INSERT INTO [PhaseMeals] ([Id], [PhaseId], [Position], [Name], [StartTime], [EndTime]) VALUES (NEWID(), @phase, 1, N'Bữa sáng', NULL, '08:00')")]
    [InlineData("INSERT INTO [PhaseMeals] ([Id], [PhaseId], [Position], [Name], [StartTime], [EndTime]) VALUES (NEWID(), @phase, 1, N'Bữa sáng', '08:00', '07:00')")]
    public async Task Check_constraints_reject_invalid_meal_times(string sql)
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseSessionRequests.NewPhaseAsync(admin);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var error = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            db.Database.ExecuteSqlRawAsync(sql, new Microsoft.Data.SqlClient.SqlParameter("@phase", phase.Id)));
        Assert.Equal(547, error.Number);
    }

    [Fact]
    public async Task Changelog_ends_with_the_v0_8_0_tag()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var last = await db.Database
            .SqlQuery<string>($"SELECT TOP 1 [ID] AS [Value] FROM [DATABASECHANGELOG] ORDER BY [ORDEREXECUTED] DESC")
            .SingleAsync();
        Assert.Equal("v0.8.0-tag", last);
    }
}
```

Sửa `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSchemaTests.cs` (v0.8.0 thêm cột/CHECK vào `Phases` và tag mới):

- Thay khẳng định danh sách cột `Phases`

```csharp
        Assert.Equal(
            new[]
            {
                "CoachId", "Goal", "Id", "Name", "ProgramId", "ScheduleNote", "SessionsPerWeek", "StartDate", "Status", "StudentId",
                "Version", "Weeks",
            },
            await ColumnsAsync(db, "Phases"));
```

bằng

```csharp
        // v0.8.0 (F05b) thêm cột chỉ tiêu + CheckInMetrics → chỉ kiểm cột của v0.7.0 còn đủ
        Assert.Subset(
            (await ColumnsAsync(db, "Phases")).ToHashSet(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal)
            {
                "CoachId", "Goal", "Id", "Name", "ProgramId", "ScheduleNote", "SessionsPerWeek", "StartDate", "Status", "StudentId",
                "Version", "Weeks",
            });
```

- Thay khẳng định CHECK

```csharp
        var checks = (await db.Database.SqlQuery<string>(
                $"SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN (OBJECT_ID(N'Phases'), OBJECT_ID(N'PhaseSessions'))")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
```

bằng (lọc CHECK của v0.8.0, phần `Assert.Equal` ngay sau giữ nguyên)

```csharp
        var checks = (await db.Database.SqlQuery<string>(
                $"SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN (OBJECT_ID(N'Phases'), OBJECT_ID(N'PhaseSessions')) AND [name] NOT LIKE {"CK_Phases_%Kind"} AND [name] <> {"CK_Phases_CheckInMetrics"}")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
```

- Thay cả test `Changelog_ends_with_the_v0_7_0_tag` bằng

```csharp
    // tag v0.7.0 là changeset cuối của v0.7.0 (v0.8.0 trở đi chạy sau nó)
    [Fact]
    public async Task Changelog_v0_7_0_ends_with_its_tag()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var v070 = await db.Database
            .SqlQuery<string>($"SELECT [ID] AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] LIKE {"v0.7.0-%"} ORDER BY [ORDEREXECUTED]")
            .ToListAsync();
        Assert.Equal("v0.7.0-tag", v070[^1]);
    }
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseNutritionSchemaTests|FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseSchemaTests"`
Expected: FAIL — `Changelog_v0_8_0_0001_creates_the_menu_tables` (`Expected 1, Actual 0`), `Changelog_v0_8_0_0002_0003_…` (`Expected 2, Actual 0`), `Phase_rows_written_without_…` (`Invalid column name 'CheckInMetrics'`), `Check_constraints_reject_invalid_meal_times` ×2 (`Invalid object name 'PhaseMeals'`), `Changelog_ends_with_the_v0_8_0_tag` (`Expected "v0.8.0-tag", Actual "v0.7.0-tag"`); 2 test `PhaseSchemaTests` PASS.

- [ ] **Step 3: Liquibase v0.8.0 — 3 changeset + tag**

`database/changelog/db.changelog-master.xml` — thêm sau dòng v0.7.0:

```xml
  <include file="v0.8.0/changelog.xml" relativeToChangelogFile="true"/>
```

`database/changelog/v0.8.0/changelog.xml`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<!-- v0.8.0 = F05b thực đơn và chỉ tiêu. Thêm changeset mới TRƯỚC changeset tag. -->
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <include file="0001-phase-menu.xml" relativeToChangelogFile="true"/>
  <include file="0002-phase-supplements.xml" relativeToChangelogFile="true"/>
  <include file="0003-phase-targets.xml" relativeToChangelogFile="true"/>

  <changeSet id="v0.8.0-tag" author="duc.hm4@kiotviet.com">
    <tagDatabase tag="v0.8.0"/>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.8.0/0001-phase-menu.xml`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <!-- @ADR-f05b-thuc-don-chi-tieu-001 @ADR-f05b-thuc-don-chi-tieu-008 @ADR-f05b-thuc-don-chi-tieu-012: PhaseMeals, PhaseMealItems, PhaseOriginalMeals, PhaseOriginalMealItems -->
  <changeSet id="v0.8.0-0001-phase-menu" author="duc.hm4@kiotviet.com">
    <comment>F05b: thực đơn theo bữa (bản chụp món, lượng), thực đơn gốc; món trỏ thư viện thực phẩm bằng FK NO ACTION</comment>
    <sqlFile path="scripts/0001-phase-menu.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO" stripComments="false"/>
    <rollback>
      <sqlFile path="rollback/0001-phase-menu.rollback.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO"/>
    </rollback>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.8.0/0002-phase-supplements.xml` và `0003-phase-targets.xml` y hệt khuôn trên, khác:
- 0002: comment XML `<!-- @ADR-f05b-thuc-don-chi-tieu-011: PhaseSupplements -->`, `id="v0.8.0-0002-phase-supplements"`, `<comment>F05b: thực phẩm bổ sung của phase (chữ tự do, nhóm cố định)</comment>`, `scripts/0002-phase-supplements.sql`, `rollback/0002-phase-supplements.rollback.sql`.
- 0003: comment XML `<!-- @ADR-f05b-thuc-don-chi-tieu-009 @ADR-f05b-thuc-don-chi-tieu-010: cột chỉ tiêu + CheckInMetrics trên Phases -->`, `id="v0.8.0-0003-phase-targets"`, `<comment>F05b: chỉ tiêu bước/ngủ/nước/muối/cân nặng và chỉ số check-in (mặc định 15) của phase</comment>`, `scripts/0003-phase-targets.sql`, `rollback/0003-phase-targets.rollback.sql`.

`database/changelog/v0.8.0/scripts/0001-phase-menu.sql`:

```sql
-- v0.8.0-0001: thực đơn của phase + thực đơn gốc (F05b)
-- @ADR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-001: một thực đơn mỗi phase = các dòng PhaseMeals của phase, dùng chung mọi ngày
-- @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004: giờ ăn có cả hai đầu, không có, hoặc chỉ có giờ bắt đầu (OQ-08);
-- không có bữa chỉ có giờ kết thúc; có cả hai thì bắt đầu không sau kết thúc
-- @BR-f05b-thuc-don-chi-tieu-005: Position = thứ tự coach sắp. @ADR-f05b-thuc-don-chi-tieu-008: OriginalMealId không có FK
CREATE TABLE [PhaseMeals] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [StartTime] time(0) NULL,
    [EndTime] time(0) NULL,
    [OriginalMealId] uniqueidentifier NULL,
    CONSTRAINT [PK_PhaseMeals] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseMeals_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_PhaseMeals_Time_EndNeedsStart] CHECK ([EndTime] IS NULL OR [StartTime] IS NOT NULL),
    CONSTRAINT [CK_PhaseMeals_Time_Order] CHECK ([StartTime] IS NULL OR [EndTime] IS NULL OR [StartTime] <= [EndTime])
);
GO
CREATE INDEX [IX_PhaseMeals_PhaseId] ON [PhaseMeals] ([PhaseId]);
GO
-- @ADR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-010: bản chụp thực phẩm (tên, nhóm, đơn vị, 4 số liệu hoặc cả 4 NULL = không tính macro)
-- @ADR-f05b-thuc-don-chi-tieu-004 @BR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-012: lượng decimal(9,1), không có mức tối đa nghiệp vụ (OQ-12); luật đầy đủ ở Domain
-- @ADR-f05b-thuc-don-chi-tieu-012 @BR-f05b-thuc-don-chi-tieu-049: FK NO ACTION tới Foods — thực phẩm có trong thực đơn không xoá được
-- @BR-f05b-thuc-don-chi-tieu-006: Position = thứ tự món trong bữa
CREATE TABLE [PhaseMealItems] (
    [Id] uniqueidentifier NOT NULL,
    [MealId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [FoodId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [FoodGroup] nvarchar(20) NOT NULL,
    [Unit] nvarchar(20) NOT NULL,
    [Kcal] decimal(9,2) NULL,
    [Carb] decimal(9,2) NULL,
    [Fat] decimal(9,2) NULL,
    [Protein] decimal(9,2) NULL,
    [Quantity] decimal(9,1) NOT NULL,
    [OriginalItemId] uniqueidentifier NULL,
    CONSTRAINT [PK_PhaseMealItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseMealItems_PhaseMeals_MealId] FOREIGN KEY ([MealId]) REFERENCES [PhaseMeals] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_PhaseMealItems_Foods_FoodId] FOREIGN KEY ([FoodId]) REFERENCES [Foods] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [CK_PhaseMealItems_Quantity] CHECK ([Quantity] > 0),
    CONSTRAINT [CK_PhaseMealItems_Nutrition_AllOrNone] CHECK (([Kcal] IS NULL AND [Carb] IS NULL AND [Fat] IS NULL AND [Protein] IS NULL) OR ([Kcal] IS NOT NULL AND [Carb] IS NOT NULL AND [Fat] IS NOT NULL AND [Protein] IS NOT NULL))
);
GO
CREATE INDEX [IX_PhaseMealItems_MealId] ON [PhaseMealItems] ([MealId]);
GO
CREATE INDEX [IX_PhaseMealItems_FoodId] ON [PhaseMealItems] ([FoodId]);
GO
-- @ADR-f05b-thuc-don-chi-tieu-001 @ADR-f05b-thuc-don-chi-tieu-006: thực đơn gốc = bản sao bất biến lúc chốt (bảng riêng, không lineage)
CREATE TABLE [PhaseOriginalMeals] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [StartTime] time(0) NULL,
    [EndTime] time(0) NULL,
    CONSTRAINT [PK_PhaseOriginalMeals] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseOriginalMeals_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_PhaseOriginalMeals_Time_EndNeedsStart] CHECK ([EndTime] IS NULL OR [StartTime] IS NOT NULL),
    CONSTRAINT [CK_PhaseOriginalMeals_Time_Order] CHECK ([StartTime] IS NULL OR [EndTime] IS NULL OR [StartTime] <= [EndTime])
);
GO
CREATE INDEX [IX_PhaseOriginalMeals_PhaseId] ON [PhaseOriginalMeals] ([PhaseId]);
GO
-- @ADR-f05b-thuc-don-chi-tieu-012 @BR-f05b-thuc-don-chi-tieu-049: thực phẩm chỉ còn trong thực đơn gốc vẫn là đang dùng (FK NO ACTION)
CREATE TABLE [PhaseOriginalMealItems] (
    [Id] uniqueidentifier NOT NULL,
    [OriginalMealId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [FoodId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [FoodGroup] nvarchar(20) NOT NULL,
    [Unit] nvarchar(20) NOT NULL,
    [Kcal] decimal(9,2) NULL,
    [Carb] decimal(9,2) NULL,
    [Fat] decimal(9,2) NULL,
    [Protein] decimal(9,2) NULL,
    [Quantity] decimal(9,1) NOT NULL,
    CONSTRAINT [PK_PhaseOriginalMealItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseOriginalMealItems_PhaseOriginalMeals_OriginalMealId] FOREIGN KEY ([OriginalMealId]) REFERENCES [PhaseOriginalMeals] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_PhaseOriginalMealItems_Foods_FoodId] FOREIGN KEY ([FoodId]) REFERENCES [Foods] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [CK_PhaseOriginalMealItems_Quantity] CHECK ([Quantity] > 0),
    CONSTRAINT [CK_PhaseOriginalMealItems_Nutrition_AllOrNone] CHECK (([Kcal] IS NULL AND [Carb] IS NULL AND [Fat] IS NULL AND [Protein] IS NULL) OR ([Kcal] IS NOT NULL AND [Carb] IS NOT NULL AND [Fat] IS NOT NULL AND [Protein] IS NOT NULL))
);
GO
CREATE INDEX [IX_PhaseOriginalMealItems_OriginalMealId] ON [PhaseOriginalMealItems] ([OriginalMealId]);
GO
CREATE INDEX [IX_PhaseOriginalMealItems_FoodId] ON [PhaseOriginalMealItems] ([FoodId]);
GO
```

`database/changelog/v0.8.0/rollback/0001-phase-menu.rollback.sql`:

```sql
-- Rollback v0.8.0-0001 (thứ tự ngược)
DROP TABLE IF EXISTS [PhaseOriginalMealItems];
GO
DROP TABLE IF EXISTS [PhaseOriginalMeals];
GO
DROP TABLE IF EXISTS [PhaseMealItems];
GO
DROP TABLE IF EXISTS [PhaseMeals];
GO
```

`database/changelog/v0.8.0/scripts/0002-phase-supplements.sql`:

```sql
-- v0.8.0-0002: thực phẩm bổ sung của phase (F05b)
-- @ADR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-034:
-- chữ tự do, nhóm cố định (ngày áp dụng suy ra, không lưu), Position = thứ tự trên toàn phase
CREATE TABLE [PhaseSupplements] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Dose] nvarchar(100) NULL,
    [Group] nvarchar(20) NOT NULL,
    [Timing] nvarchar(100) NULL,
    CONSTRAINT [PK_PhaseSupplements] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseSupplements_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_PhaseSupplements_Group] CHECK ([Group] IN ('PreWorkout', 'PostWorkout', 'Vitamin', 'Micronutrient'))
);
GO
CREATE INDEX [IX_PhaseSupplements_PhaseId] ON [PhaseSupplements] ([PhaseId]);
GO
```

`database/changelog/v0.8.0/rollback/0002-phase-supplements.rollback.sql`:

```sql
-- Rollback v0.8.0-0002
DROP TABLE IF EXISTS [PhaseSupplements];
GO
```

`database/changelog/v0.8.0/scripts/0003-phase-targets.sql`:

```sql
-- v0.8.0-0003: chỉ tiêu hoạt động + chỉ số check-in trên Phases (F05b)
-- @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-036: mỗi chỉ tiêu = Kind (Exact/Range/AtLeast) + From + To,
-- đều NULL = chưa đặt; bước số nguyên (int), ngủ/nước/muối decimal(9,1) — không có mức trần nghiệp vụ (OQ-16); cân nặng là chữ ≤ 200 (BR-f05b-thuc-don-chi-tieu-042)
-- @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043 @BR-f05b-thuc-don-chi-tieu-046: tập cờ 5 chỉ số, DEFAULT 15 = Cân nặng|Bước|Ngủ|Tuân thủ
-- → phase có trước F05b nhận mặc định của phase mới (NFR-f05b-thuc-don-chi-tieu-003), không cần script dữ liệu
ALTER TABLE [Phases] ADD
    [StepsKind] nvarchar(10) NULL,
    [StepsFrom] int NULL,
    [StepsTo] int NULL,
    [SleepKind] nvarchar(10) NULL,
    [SleepFrom] decimal(9,1) NULL,
    [SleepTo] decimal(9,1) NULL,
    [WaterKind] nvarchar(10) NULL,
    [WaterFrom] decimal(9,1) NULL,
    [WaterTo] decimal(9,1) NULL,
    [SaltKind] nvarchar(10) NULL,
    [SaltFrom] decimal(9,1) NULL,
    [SaltTo] decimal(9,1) NULL,
    [WeightTarget] nvarchar(200) NULL,
    [CheckInMetrics] tinyint NOT NULL CONSTRAINT [DF_Phases_CheckInMetrics] DEFAULT 15;
GO
ALTER TABLE [Phases] ADD
    CONSTRAINT [CK_Phases_CheckInMetrics] CHECK ([CheckInMetrics] BETWEEN 0 AND 31),
    CONSTRAINT [CK_Phases_StepsKind] CHECK ([StepsKind] IN ('Exact', 'Range', 'AtLeast')),
    CONSTRAINT [CK_Phases_SleepKind] CHECK ([SleepKind] IN ('Exact', 'Range', 'AtLeast')),
    CONSTRAINT [CK_Phases_WaterKind] CHECK ([WaterKind] IN ('Exact', 'Range', 'AtLeast')),
    CONSTRAINT [CK_Phases_SaltKind] CHECK ([SaltKind] IN ('Exact', 'Range', 'AtLeast'));
GO
```

`database/changelog/v0.8.0/rollback/0003-phase-targets.rollback.sql`:

```sql
-- Rollback v0.8.0-0003: bỏ CHECK/DEFAULT có tên rồi mới bỏ cột
ALTER TABLE [Phases] DROP CONSTRAINT IF EXISTS [CK_Phases_SaltKind], [CK_Phases_WaterKind], [CK_Phases_SleepKind], [CK_Phases_StepsKind], [CK_Phases_CheckInMetrics], [DF_Phases_CheckInMetrics];
GO
ALTER TABLE [Phases] DROP COLUMN IF EXISTS [CheckInMetrics], [WeightTarget], [SaltTo], [SaltFrom], [SaltKind], [WaterTo], [WaterFrom], [WaterKind], [SleepTo], [SleepFrom], [SleepKind], [StepsTo], [StepsFrom], [StepsKind];
GO
```

- [ ] **Step 4: Chạy lại schema test — kỳ vọng PASS; kiểm rollback như CI**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseNutritionSchemaTests|FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseSchemaTests"`
Expected: PASS — 8 test (`PhaseNutritionSchemaTests` 6, `PhaseSchemaTests` 2).

Rollback từng changeset (SQL Server tạm, cổng 14339; trên Windows container Liquibase gọi `host.docker.internal`):

```bash
docker run -d --name f05b-lb -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='Lb_Strong#2026' -p 14339:1433 mcr.microsoft.com/mssql/server:2022-latest
until docker exec f05b-lb /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P 'Lb_Strong#2026' -Q "CREATE DATABASE Coaching;"; do sleep 3; done
lb() { docker run --rm -v "$PWD/database/changelog:/liquibase/changelog:ro" liquibase/liquibase:4.33.0 --search-path=/liquibase/changelog --changelog-file=db.changelog-master.xml --show-banner=false --url="jdbc:sqlserver://host.docker.internal:14339;databaseName=Coaching;encrypt=true;trustServerCertificate=true" --username=sa --password='Lb_Strong#2026' "$@"; }
lb validate && lb update
lb rollback-count 1 && lb rollback-count 1 && lb rollback-count 1 && lb rollback-count 1   # tag, 0003, 0002, 0001 — từng changeset
lb update && lb rollback-count 1000 && lb update                                          # như job db của CI
docker rm -f f05b-lb
```

Expected: mọi lệnh `Liquibase command '…' was executed successfully`; sau 4 lần `rollback-count 1`, `lb status` (tuỳ chọn) báo 4 changeset v0.8.0 chưa chạy.

- [ ] **Step 5: Viết Domain test cho bữa trong thực đơn**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseMenuTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseMenuTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);

    private static Phase NewPhase() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", Start, 4, 4, null, null));

    private static MealDraft Meal(string? name, string? start = null, string? end = null, Guid? id = null) =>
        new(id, null, name, start is null ? null : TimeOnly.Parse(start), end is null ? null : TimeOnly.Parse(end), []);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    private static string[] Names(Phase phase) => phase.Meals.Select(m => m.Name).ToArray();

    // @BR-f05b-thuc-don-chi-tieu-001: một thực đơn duy nhất trên phase, không gắn ngày — phase mới chưa có bữa
    [Fact]
    public void BR001_New_phase_has_one_empty_menu()
    {
        Assert.Empty(NewPhase().Meals);
    }

    // @BR-f05b-thuc-don-chi-tieu-002: tên bỏ khoảng trắng đầu/cuối, tối đa 100 ký tự
    [Fact]
    public void BR002_Meal_name_is_trimmed_and_100_characters_are_allowed()
    {
        var phase = NewPhase();
        var hundred = new string('a', 100);

        phase.ReplaceMenu([Meal("  Wake Up Meal  "), Meal(hundred)]);

        Assert.Equal(new[] { "Wake Up Meal", hundred }, Names(phase));
    }

    // @BR-f05b-thuc-don-chi-tieu-002
    [Theory]
    [InlineData(null, "meal.name_required")]
    [InlineData("", "meal.name_required")]
    [InlineData("   ", "meal.name_required")]
    public void BR002_Meal_without_name_is_rejected(string? name, string code)
    {
        Assert.Equal(code, ErrorOf(() => NewPhase().ReplaceMenu([Meal(name)])));
    }

    // @BR-f05b-thuc-don-chi-tieu-002
    [Fact]
    public void BR002_Meal_name_longer_than_100_is_rejected_with_the_message()
    {
        var error = Assert.Throws<DomainException>(() => NewPhase().ReplaceMenu([Meal(new string('a', 101))]));

        Assert.Equal(("meal.name_too_long", "Tên bữa tối đa 100 ký tự."), (error.Code, error.Message));
    }

    // @BR-f05b-thuc-don-chi-tieu-003: giờ ăn không bắt buộc; có cả hai, không có, hoặc chỉ có giờ bắt đầu (OQ-08)
    [Fact]
    public void BR003_Meal_with_both_times_none_or_start_only_is_saved()
    {
        var phase = NewPhase();

        phase.ReplaceMenu([Meal("Bữa sáng", "07:00", "08:00"), Meal("Wake Up Meal"), Meal("Bữa phụ", "15:00", null)]);

        Assert.Equal(new MealTime(new TimeOnly(7, 0), new TimeOnly(8, 0)), phase.Meals[0].Time);
        Assert.Null(phase.Meals[1].Time);
        Assert.Equal(new MealTime(new TimeOnly(15, 0), null), phase.Meals[2].Time);
    }

    // @BR-f05b-thuc-don-chi-tieu-003: chỉ có giờ kết thúc thì không lưu (OQ-08)
    [Fact]
    public void BR003_Meal_with_end_time_only_is_rejected()
    {
        var error = Assert.Throws<DomainException>(() => NewPhase().ReplaceMenu([Meal("Bữa sáng", null, "08:00")]));

        Assert.Equal(("meal.time_incomplete", "Bữa có giờ kết thúc thì phải có giờ bắt đầu."),
            (error.Code, error.Message));
    }

    // @BR-f05b-thuc-don-chi-tieu-004: bắt đầu trùng kết thúc được; bắt đầu sau kết thúc thì không
    [Fact]
    public void BR004_Start_equal_to_end_is_saved_and_start_after_end_is_rejected()
    {
        var phase = NewPhase();
        phase.ReplaceMenu([Meal("Bữa trưa", "12:00", "12:00")]);
        Assert.Equal(new MealTime(new TimeOnly(12, 0), new TimeOnly(12, 0)), Assert.Single(phase.Meals).Time);

        var error = Assert.Throws<DomainException>(() => phase.ReplaceMenu([Meal("Bữa sáng", "08:00", "07:00")]));
        Assert.Equal(("meal.time_reversed", "Giờ bắt đầu của bữa đang sau giờ kết thúc."), (error.Code, error.Message));
        Assert.Equal("Bữa trưa", Assert.Single(phase.Meals).Name);
    }

    // @BR-f05b-thuc-don-chi-tieu-005: thứ tự danh sách gửi lên là Position 1..n; gửi lại Id hiện có thì giữ bữa (Id) và đổi chỗ
    [Fact]
    public void BR005_Order_sent_is_kept_and_existing_meals_keep_their_ids()
    {
        var phase = NewPhase();
        phase.ReplaceMenu([Meal("Bữa sáng"), Meal("Bữa trưa"), Meal("Bữa phụ")]);
        var ids = phase.Meals.ToDictionary(m => m.Name, m => m.Id);

        phase.ReplaceMenu([
            Meal("Bữa sáng", id: ids["Bữa sáng"]), Meal("Bữa phụ", id: ids["Bữa phụ"]), Meal("Bữa trưa", id: ids["Bữa trưa"]),
        ]);

        Assert.Equal(new[] { "Bữa sáng", "Bữa phụ", "Bữa trưa" }, Names(phase));
        Assert.Equal(new[] { 1, 2, 3 }, phase.Meals.Select(m => m.Position));
        Assert.Equal(ids["Bữa phụ"], phase.Meals[1].Id);
    }

    // @ADR-f05b-thuc-don-chi-tieu-002: thay trọn — bữa vắng mặt bị bỏ, Id lạ là bữa mới, cùng Id gửi hai lần thì lần sau là bữa mới
    [Fact]
    public void ADR002_Replace_drops_missing_meals_and_treats_unknown_or_repeated_ids_as_new()
    {
        var phase = NewPhase();
        phase.ReplaceMenu([Meal("Bữa sáng"), Meal("Bữa tối")]);
        var breakfast = phase.Meals[0].Id;

        phase.ReplaceMenu([Meal("Bữa sáng", id: breakfast), Meal("Bữa phụ", id: breakfast), Meal("Bữa khuya", id: Guid.NewGuid())]);

        Assert.Equal(new[] { "Bữa sáng", "Bữa phụ", "Bữa khuya" }, Names(phase));
        Assert.Equal(breakfast, phase.Meals[0].Id);
        Assert.Equal(3, phase.Meals.Select(m => m.Id).Distinct().Count());
    }

    // @ADR-f05b-thuc-don-chi-tieu-002: kiểm hết rồi mới ghi — lỗi ở bữa thứ 3 thì thực đơn giữ nguyên
    [Fact]
    public void ADR002_Error_in_any_meal_leaves_the_menu_unchanged()
    {
        var phase = NewPhase();
        phase.ReplaceMenu([Meal("Bữa sáng")]);

        Assert.Equal("meal.time_reversed",
            ErrorOf(() => phase.ReplaceMenu([Meal("Bữa trưa"), Meal("Bữa phụ"), Meal("Bữa tối", "20:00", "19:00")])));

        Assert.Equal(new[] { "Bữa sáng" }, Names(phase));
        Assert.Equal(1, phase.Meals[0].Position);
    }

    // @BR-f05b-thuc-don-chi-tieu-007: nháp lưu được với thực đơn trống
    [Fact]
    public void BR007_Empty_menu_is_allowed()
    {
        var phase = NewPhase();
        phase.ReplaceMenu([Meal("Bữa tối")]);

        phase.ReplaceMenu([]);

        Assert.Empty(phase.Meals);
    }
}
```

- [ ] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans.PhaseMenuTests"`
Expected: FAIL — build error `CS0246: The type or namespace name 'MealDraft' could not be found`.

- [ ] **Step 7: Domain — `MealTime`, `MealDraft`/`MealItemDraft`, `Meal`, `Phase.Meals` + `ReplaceMenu`**

`backend/src/Coaching.Domain/Plans/MealTime.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Giờ ăn của bữa: có giờ bắt đầu, giờ kết thúc tuỳ chọn; có cả hai thì bắt đầu không sau kết thúc. Bữa không có giờ ăn = null.
/// </summary>
public sealed record MealTime(TimeOnly Start, TimeOnly? End)
{
    public static MealTime? Create(TimeOnly? start, TimeOnly? end)
    {
        // @BR-f05b-thuc-don-chi-tieu-003: không bắt buộc; có cả hai, không có, hoặc chỉ có giờ bắt đầu (OQ-08)
        if (start is null && end is null)
            return null;
        if (start is not { } from)
            throw new DomainException("meal.time_incomplete", "Bữa có giờ kết thúc thì phải có giờ bắt đầu.");

        // @BR-f05b-thuc-don-chi-tieu-004: có cả hai thì trùng nhau được, bắt đầu sau kết thúc thì không
        if (end is { } to && from > to)
            throw new DomainException("meal.time_reversed", "Giờ bắt đầu của bữa đang sau giờ kết thúc.");

        return new MealTime(from, end);
    }
}
```

`backend/src/Coaching.Domain/Plans/MealDraft.cs`:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-002: một bữa trong bản lưu nháp gửi trọn thực đơn. <see cref="Id"/> null = bữa mới;
/// <see cref="OriginalMealId"/> = bữa gốc đã ghép (ADR-f05b-thuc-don-chi-tieu-008).
/// </summary>
public sealed record MealDraft(
    Guid? Id,
    Guid? OriginalMealId,
    string? Name,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    IReadOnlyList<MealItemDraft> Items);

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-003: một món trong bữa của bản lưu nháp. <see cref="Id"/> null = món mới (server chụp bản từ thư viện);
/// <see cref="OriginalItemId"/> = món gốc (về thực đơn gốc). Lượng theo đơn vị của bản chụp.
/// </summary>
public sealed record MealItemDraft(Guid? Id, Guid? OriginalItemId, Guid FoodId, decimal? Quantity);
```

`backend/src/Coaching.Domain/Plans/Meal.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Bữa của thực đơn (bảng PhaseMeals); chỉ <see cref="Phase"/> tạo/sửa bữa.
/// @ADR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-001: các bữa của phase là thực đơn duy nhất, dùng chung mọi ngày
/// (không gắn ngày tập/nghỉ).
/// </summary>
public sealed class Meal : Entity<Guid>
{
    public const int NameMaxLength = 100;

    /// <summary>@BR-f05b-thuc-don-chi-tieu-005: vị trí 1..n trong thực đơn.</summary>
    public int Position { get; private set; }

    public string Name { get; private set; } = default!;

    // @ADR-f05b-thuc-don-chi-tieu-001: hai cột time(0) NULL; ngoài entity chỉ thấy Time
    private TimeOnly? StartTime { get; set; }

    private TimeOnly? EndTime { get; set; }

    /// <summary>@BR-f05b-thuc-don-chi-tieu-003: null = bữa không có giờ ăn.</summary>
    public MealTime? Time => StartTime is { } start ? new MealTime(start, EndTime) : null;

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-008: bữa gốc đã ghép (không FK); null = chưa ghép.</summary>
    public Guid? OriginalMealId { get; private set; }

    private Meal() { }

    private Meal(Guid id) : base(id) { }

    internal static Meal New() => new(Guid.CreateVersion7());

    /// <summary>Kiểm một bữa gửi lên; lỗi → DomainException và chưa bữa nào bị đổi.</summary>
    internal static Details Check(MealDraft? draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        // @BR-f05b-thuc-don-chi-tieu-002
        var name = draft.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new DomainException("meal.name_required", "Nhập tên bữa.");
        if (name.Length > NameMaxLength)
            throw new DomainException("meal.name_too_long", $"Tên bữa tối đa {NameMaxLength} ký tự.");

        // @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004
        return new Details(name, MealTime.Create(draft.StartTime, draft.EndTime));
    }

    internal void Apply(Details details, int position, Guid? originalMealId)
    {
        Position = position;
        Name = details.Name;
        StartTime = details.Time?.Start;
        EndTime = details.Time?.End;
        OriginalMealId = originalMealId;
    }

    /// <summary>Bữa đã kiểm hợp lệ, chờ ghi.</summary>
    internal sealed record Details(string Name, MealTime? Time);
}
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — thêm field cạnh `_sessions`:

```csharp
    private readonly List<Meal> _meals = [];
```

thêm property sau `Sessions`:

```csharp
    /// <summary>@BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005: thực đơn duy nhất của phase, theo Position.</summary>
    public IReadOnlyList<Meal> Meals => _meals.OrderBy(m => m.Position).ToList();
```

thêm method trước `SessionOn`:

```csharp
    /// <summary>
    /// @ADR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005 @BR-f05b-thuc-don-chi-tieu-007:
    /// thay trọn thực đơn theo danh sách gửi lên — thứ tự danh sách là Position 1..n; bữa có Id đang thuộc phase (chưa dòng nào nhận)
    /// được sửa tại chỗ, không Id / Id lạ / Id lặp là bữa mới, bữa vắng mặt bị bỏ; danh sách rỗng = thực đơn chưa có bữa.
    /// Kiểm hết rồi mới ghi. Task 1: chỉ dựng bữa, bỏ qua <see cref="MealDraft.Items"/>.
    /// </summary>
    public void ReplaceMenu(IReadOnlyList<MealDraft> meals)
    {
        ArgumentNullException.ThrowIfNull(meals);

        // @BR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004
        var details = meals.Select(Meal.Check).ToList();

        var current = _meals.ToDictionary(m => m.Id);
        var claimed = new HashSet<Guid>();
        var next = new List<Meal>(meals.Count);
        for (var i = 0; i < meals.Count; i++)
        {
            var meal = meals[i].Id is { } id && current.TryGetValue(id, out var existing) && claimed.Add(id) ? existing : Meal.New();
            meal.Apply(details[i], i + 1, meals[i].OriginalMealId);
            next.Add(meal);
        }

        var kept = next.Select(m => m.Id).ToHashSet();
        _meals.RemoveAll(m => !kept.Contains(m.Id));
        _meals.AddRange(next.Where(m => !current.ContainsKey(m.Id)));
    }
```

- [ ] **Step 8: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: PASS — `PhaseMenuTests` 14 test + mọi test Plans của F05a, build 0 warning.

- [ ] **Step 9: Viết integration test — lưu bữa qua `PUT`, đọc qua `GET`, body F05a vẫn chạy**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseMenuRequests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Thực đơn của phase nháp qua PUT /api/admin/phases/{id} (F05b). Bữa/món gửi lên là object ẩn danh.</summary>
internal static class PhaseMenuRequests
{
    /// <summary>Bữa mới (không Id). Giờ "HH:mm" hoặc null.</summary>
    public static object Meal(string name, string? start = null, string? end = null, params object[] items) =>
        new { name, startTime = start, endTime = end, items };

    /// <summary>Bữa đang có (giữ Id, lineage) với <paramref name="items"/>.</summary>
    public static object Keep(MealDto meal, params object[] items) =>
        new { id = meal.Id, originalMealId = meal.OriginalMealId, name = meal.Name, startTime = meal.StartTime, endTime = meal.EndTime, items };

    public static object Item(Guid foodId, decimal quantity, Guid? id = null, Guid? originalItemId = null) =>
        new { id, originalItemId, foodId, quantity };

    /// <summary>Thân PUT giữ nguyên thông tin phase (buổi null = giữ nguyên) + <paramref name="meals"/> (null = giữ nguyên thực đơn).</summary>
    public static object Body(PhaseDetailDto phase, object? meals) => new
    {
        name = phase.Name,
        startDate = phase.StartDate,
        weeks = phase.Weeks,
        sessionsPerWeek = phase.SessionsPerWeek,
        goal = phase.Goal,
        scheduleNote = phase.ScheduleNote,
        version = phase.Version,
        meals,
    };

    /// <summary>PUT thân bất kỳ, phải 200; trả JSON của PhaseDetailDto (để kiểm cả trường DTO chưa khai báo).</summary>
    public static async Task<JsonElement> PutAsync(HttpClient c, Guid phaseId, object body)
    {
        var response = await c.PutAsJsonAsync(PhaseRequests.PhaseUrl(phaseId), body);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    public static Task<HttpResponseMessage> TrySaveMenuAsync(HttpClient c, PhaseDetailDto phase, params object?[]? meals) =>
        c.PutAsJsonAsync(PhaseRequests.PhaseUrl(phase.Id), Body(phase, meals));

    public static async Task<PhaseDetailDto> SaveMenuOkAsync(HttpClient c, PhaseDetailDto phase, params object[] meals)
    {
        var response = await TrySaveMenuAsync(c, phase, meals);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static MealDto MealNamed(PhaseDetailDto phase, string name) => phase.Menu.Meals.Single(m => m.Name == name);
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseMenuApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using static Coaching.Api.IntegrationTests.Plans.PhaseMenuRequests;
using static Coaching.Api.IntegrationTests.Plans.PhaseSessionRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseMenuApiTests(ApiFactory factory)
{
    // @BR-f05b-thuc-don-chi-tieu-005 @BR-f05b-thuc-don-chi-tieu-003 @ADR-f05b-thuc-don-chi-tieu-002: thứ tự gửi lên là Position;
    // giờ "HH:mm"; GET đọc lại đúng như vậy
    [Fact]
    public async Task BR005_Meals_are_read_back_in_the_order_sent_with_HH_mm_times()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        var saved = await SaveMenuOkAsync(admin, phase,
            Meal("Wake Up Meal"), Meal("Bữa sáng", "07:00", "08:00"), Meal("Bữa trưa", "12:00", "12:00"));
        var read = await PhaseRequests.GetAsync(admin, phase.Id);

        foreach (var menu in new[] { saved.Menu, read.Menu })
        {
            Assert.Equal(new[] { "Wake Up Meal", "Bữa sáng", "Bữa trưa" }, menu.Meals.Select(m => m.Name));
            Assert.Equal(new[] { 1, 2, 3 }, menu.Meals.Select(m => m.Position));
            Assert.Equal(new (string?, string?)[] { (null, null), ("07:00", "08:00"), ("12:00", "12:00") },
                menu.Meals.Select(m => (m.StartTime, m.EndTime)));
            Assert.All(menu.Meals, m => Assert.Empty(m.Items));
        }
    }

    // @BR-f05b-thuc-don-chi-tieu-005: đổi chỗ bữa (gửi lại Id) → giữ Id, thứ tự mới
    [Fact]
    public async Task BR005_Reordering_keeps_meal_ids()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa sáng"), Meal("Bữa trưa"), Meal("Bữa phụ"));

        var saved = await SaveMenuOkAsync(admin, phase,
            Keep(MealNamed(phase, "Bữa sáng")), Keep(MealNamed(phase, "Bữa phụ")), Keep(MealNamed(phase, "Bữa trưa")));

        Assert.Equal(new[] { "Bữa sáng", "Bữa phụ", "Bữa trưa" }, saved.Menu.Meals.Select(m => m.Name));
        Assert.Equal(phase.Menu.Meals.Select(m => m.Id).Order(), saved.Menu.Meals.Select(m => m.Id).Order());
    }

    // @ADR-f05b-thuc-don-chi-tieu-002 NFR-f05b-thuc-don-chi-tieu-003: meals null / thân F05a không có "meals" → thực đơn giữ nguyên
    [Fact]
    public async Task ADR002_Missing_meals_keeps_the_menu_and_the_F05a_body_still_saves()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa sáng"), Meal("Bữa tối"));

        var renamed = await PhaseRequests.SaveOkAsync(admin, phase, c => c with { Name = "PPL + Upper 2" });
        Assert.Equal(new[] { "Bữa sáng", "Bữa tối" }, renamed.Menu.Meals.Select(m => m.Name));

        var f05aBody = await SaveOkAsync(admin, renamed, Session("Push A", 0));
        Assert.Equal(new[] { "Bữa sáng", "Bữa tối" }, f05aBody.Menu.Meals.Select(m => m.Name));
        Assert.Equal("Push A", Assert.Single(f05aBody.Sessions).Name);
    }

    // @BR-f05b-thuc-don-chi-tieu-007: thực đơn rỗng và bữa chưa có món đều lưu được ở nháp
    [Fact]
    public async Task BR007_Empty_menu_and_meal_without_items_are_saved()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa tối"));
        Assert.Empty(Assert.Single(phase.Menu.Meals).Items);

        var emptied = await SaveMenuOkAsync(admin, phase);

        Assert.Empty(emptied.Menu.Meals);
        Assert.Equal(0, await PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [PhaseMeals] WHERE [PhaseId] = {phase.Id}"));
    }

    // NFR-f05b-thuc-don-chi-tieu-003: phase chưa từng có dòng thực đơn (như phase tạo trước F05b) → menu rỗng, totals 0
    [Fact]
    public async Task NFR003_Phase_without_menu_rows_reads_an_empty_menu()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        var read = await PhaseRequests.GetAsync(admin, phase.Id);

        Assert.Empty(read.Menu.Meals);
        Assert.Equal(new MacroDto(0, 0, 0, 0), read.Menu.Totals);
    }

    // @BR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004: mã + câu chữ nguyên văn; thực đơn giữ nguyên
    [Theory]
    [InlineData("   ", null, null, "meal.name_required", "Nhập tên bữa.")]
    [InlineData("101", null, null, "meal.name_too_long", "Tên bữa tối đa 100 ký tự.")]
    [InlineData("Bữa sáng", null, "08:00", "meal.time_incomplete", "Bữa có giờ kết thúc thì phải có giờ bắt đầu.")]
    [InlineData("Bữa sáng", "08:00", "07:00", "meal.time_reversed", "Giờ bắt đầu của bữa đang sau giờ kết thúc.")]
    public async Task Invalid_meals_are_rejected_with_the_exact_message(string name, string? start, string? end, string code, string title)
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa"));

        var response = await TrySaveMenuAsync(admin, phase,
            Meal("Bữa phụ"), Meal(name == "101" ? new string('a', 101) : name, start, end));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
        Assert.Equal(title, await PhaseRequests.TitleAsync(response));
        Assert.Equal(new[] { "Bữa trưa" }, (await PhaseRequests.GetAsync(admin, phase.Id)).Menu.Meals.Select(m => m.Name));
    }

    // Thân hỏng: phần tử null trong meals / items, giờ không phải "HH:mm" → 400 phase.menu_invalid (không 500), thực đơn giữ nguyên
    [Fact]
    public async Task Null_entries_and_unparsable_times_are_rejected_with_menu_invalid()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa"));

        foreach (var meals in new object?[][]
                 {
                     [null],
                     [new { name = "Bữa sáng", items = new object?[] { null } }],
                     [Meal("Bữa sáng", "25:00", "26:00")],
                     [Meal("Bữa sáng", "7h", "8h")],
                 })
        {
            var response = await TrySaveMenuAsync(admin, phase, meals);
            await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.menu_invalid");
            Assert.Equal("Thực đơn không hợp lệ. Tải lại phase rồi thử lại.", await PhaseRequests.TitleAsync(response));
        }

        Assert.Equal("Bữa trưa", Assert.Single((await PhaseRequests.GetAsync(admin, phase.Id)).Menu.Meals).Name);
    }

    // @ADR-f05b-thuc-don-chi-tieu-001: bữa là con của phase — xoá phase nháp xoá luôn bữa (cascade)
    [Fact]
    public async Task ADR001_Deleting_a_draft_deletes_its_meals()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa sáng"), Meal("Bữa tối"));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id))).StatusCode);

        Assert.Equal(0, await PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [PhaseMeals] WHERE [PhaseId] = {phase.Id}"));
    }

    // @BR-f05b-thuc-don-chi-tieu-047 (khoá của F05a dùng chung): lưu thực đơn từ bản cũ → 409, thực đơn không đổi
    [Fact]
    public async Task Saving_the_menu_from_a_stale_version_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var opened = await NewPhaseAsync(admin);
        await SaveMenuOkAsync(admin, opened, Meal("Bữa sáng"));

        var response = await TrySaveMenuAsync(admin, opened, Meal("Bữa khuya"));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal("Bữa sáng", Assert.Single((await PhaseRequests.GetAsync(admin, opened.Id)).Menu.Meals).Name);
    }
}
```

- [ ] **Step 10: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseMenuApiTests"`
Expected: FAIL — build error `CS1061: 'PhaseDetailDto' does not contain a definition for 'Menu'`.

- [ ] **Step 11: Application + Infrastructure — DTO thực đơn, `MenuMapping`, `SavePhaseCommand.Meals`, map EF `PhaseMeals`, split query**

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` — thêm trước `PhaseDetailDto`:

```csharp
/// <summary>kcal/Carb/Fat/Protein, chưa làm tròn (@BR-f05b-thuc-don-chi-tieu-018 — web làm tròn khi trình bày).</summary>
public sealed record MacroDto(decimal Kcal, decimal Carb, decimal Fat, decimal Protein)
{
    public static readonly MacroDto Zero = new(0, 0, 0, 0);
}

/// <summary>
/// Món trong bữa = bản chụp thực phẩm + lượng (@ADR-f05b-thuc-don-chi-tieu-003). <see cref="Group"/>/<see cref="Unit"/> là tên enum
/// ("Protein", "Gram"…); <see cref="Per"/> = số liệu trên 100g / 1 đơn vị, null = không tính macro.
/// </summary>
public sealed record MealItemDto(
    Guid Id,
    int Position,
    Guid FoodId,
    Guid? OriginalItemId,
    string Name,
    string Group,
    string Unit,
    decimal Quantity,
    MacroDto? Per,
    MacroDto Amounts,
    bool DiffersFromOriginal);

/// <summary>Bữa. Giờ "HH:mm" hoặc null (@BR-f05b-thuc-don-chi-tieu-003).</summary>
public sealed record MealDto(
    Guid Id,
    int Position,
    string Name,
    string? StartTime,
    string? EndTime,
    Guid? OriginalMealId,
    bool DiffersFromOriginal,
    MacroDto Totals,
    IReadOnlyList<MealItemDto> Items);

/// <summary>@BR-f05b-thuc-don-chi-tieu-001: thực đơn duy nhất của phase; <see cref="Totals"/> = tổng ngày.</summary>
public sealed record MenuDto(IReadOnlyList<MealDto> Meals, MacroDto Totals);
```

`PhaseDetailDto` — thêm tham số cuối và tham số tương ứng trong `From`:

```csharp
    IReadOnlyList<PhaseSessionDto> Sessions,
    string Version,
    MenuDto Menu)
{
    public static PhaseDetailDto From(Phase p) => new(
        p.Id, p.StudentId, p.Name, p.StartDate, p.EndDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote, p.Status.ToString(),
        PhaseCalendar.Weeks(p.StartDate, p.Weeks).Select(w => new WeekRangeDto(w.Number, w.Start, w.End)).ToList(), // @BR-f05a-phase-buoi-tap-006
        p.Sessions.OrderBy(s => s.Position).Select(PhaseSessionDto.From).ToList(), // @ADR-f05a-phase-buoi-tap-002
        StudentVersion.Format(p.Version), // cùng định dạng version base64 với hồ sơ (ADR-f02-ho-so-hoc-vien-004)
        MenuMapping.ToMenu(p)); // @ADR-f05b-thuc-don-chi-tieu-002
}
```

`backend/src/Coaching.Application/Plans/MenuMapping.cs`:

```csharp
using System.Globalization;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-002: thực đơn trong thân PUT ↔ Domain, và Domain → DTO. Giờ ăn trên dây là "HH:mm".
/// Task 1: tổng = 0, không đánh dấu khác gốc, bữa chưa có món (Task 2 thêm món, Task 3 số liệu, Task 4 khác gốc).
/// </summary>
public static class MenuMapping
{
    private const string TimeFormat = "HH:mm";

    /// <summary>Thân PUT → bản nháp Domain. null = thân hỏng (phần tử null, giờ không phải "HH:mm") → 400 phase.menu_invalid.</summary>
    public static IReadOnlyList<MealDraft>? ToDrafts(IReadOnlyList<MealCommand?> meals)
    {
        var drafts = new List<MealDraft>(meals.Count);
        foreach (var meal in meals)
        {
            if (meal is null || meal.Items?.Any(i => i is null) == true)
                return null;
            if (!TryParseTime(meal.StartTime, out var start) || !TryParseTime(meal.EndTime, out var end))
                return null;
            drafts.Add(new MealDraft(meal.Id, meal.OriginalMealId, meal.Name, start, end,
                (meal.Items ?? []).Select(i => new MealItemDraft(i!.Id, i.OriginalItemId, i.FoodId, i.Quantity)).ToList()));
        }
        return drafts;
    }

    // @BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005: một thực đơn, bữa theo Position
    public static MenuDto ToMenu(Phase p) => new(p.Meals.Select(ToMeal).ToList(), MacroDto.Zero);

    private static MealDto ToMeal(Meal m) => new(
        m.Id, m.Position, m.Name, Format(m.Time?.Start), Format(m.Time?.End), m.OriginalMealId, false, MacroDto.Zero, []);

    private static string? Format(TimeOnly? time) => time?.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static bool TryParseTime(string? text, out TimeOnly? time)
    {
        time = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        if (!TimeOnly.TryParseExact(text.Trim(), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return false;
        time = parsed;
        return true;
    }
}
```

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — thêm sau `SessionsInvalid`:

```csharp
    // Thân lưu có phần tử null trong meals/items (Task 5: supplements) hoặc giờ ăn không phải "HH:mm"
    public static readonly Error MenuInvalid =
        new("phase.menu_invalid", "Thực đơn không hợp lệ. Tải lại phase rồi thử lại.");
```

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` — thêm record lệnh (cùng file, sau `SavePhaseCommand`) và tham số mới:

```csharp
/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-002: "Lưu nháp" gửi trọn phase + version lúc mở. null ở thông tin = coach chưa nhập (Domain báo lỗi
/// theo mã); <see cref="Sessions"/> / <see cref="Meals"/> null = giữ nguyên phần đó (thân F05a vẫn hợp lệ — NFR-f05b-thuc-don-chi-tieu-003).
/// </summary>
public sealed record SavePhaseCommand(
    string? Name,
    DateOnly? StartDate,
    int? Weeks,
    int? SessionsPerWeek,
    string? Goal,
    string? ScheduleNote,
    IReadOnlyList<SessionDraft>? Sessions,
    string? Version,
    IReadOnlyList<MealCommand?>? Meals = null)
{
    internal PhaseInfo ToInfo() => new(Name, StartDate, Weeks, SessionsPerWeek, Goal, ScheduleNote);
}

/// <summary>Bữa trong thân PUT. Giờ "HH:mm" hoặc null; <see cref="Id"/> null = bữa mới.</summary>
public sealed record MealCommand(
    Guid? Id,
    Guid? OriginalMealId,
    string? Name,
    string? StartTime,
    string? EndTime,
    IReadOnlyList<MealItemCommand?>? Items);

/// <summary>Món trong thân PUT. <see cref="Id"/> null = món mới (server chụp bản thư viện — Task 2).</summary>
public sealed record MealItemCommand(Guid? Id, Guid? OriginalItemId, Guid FoodId, decimal? Quantity);
```

Trong `SavePhaseHandler.HandleAsync`, ngay sau khối `StudentEnded` (trước `phase.UpdateInfo`):

```csharp
        // @ADR-f05b-thuc-don-chi-tieu-002: Meals null → giữ nguyên thực đơn; thân hỏng → 400 trước khi đổi gì
        IReadOnlyList<MealDraft>? menu = null;
        if (command.Meals is not null && (menu = MenuMapping.ToDrafts(command.Meals)) is null)
            return PhaseErrors.MenuInvalid;
```

và ngay sau khối `if (command.Sessions is not null) { … }` (trước `PhaseOverlap`):

```csharp
        // @BR-f05b-thuc-don-chi-tieu-001 … 005 @BR-f05b-thuc-don-chi-tieu-007 @ADR-f05b-thuc-don-chi-tieu-002: thay trọn thực đơn
        // (DomainException meal.* → 400, phase giữ nguyên)
        if (menu is not null)
            phase.ReplaceMenu(menu);
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/MealConfiguration.cs`:

```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng PhaseMeals (Liquibase v0.8.0-0001) — entity con của Phase (quan hệ ở PhaseConfiguration, FK bóng PhaseId).
/// @ADR-f05b-thuc-don-chi-tieu-001: giờ ăn là 2 thuộc tính private ↔ 2 cột time(0) NULL; Time chỉ là cách đọc.
/// @ADR-f05b-thuc-don-chi-tieu-008: OriginalMealId không có FK.
/// </summary>
internal sealed class MealConfiguration : IEntityTypeConfiguration<Meal>
{
    public void Configure(EntityTypeBuilder<Meal> builder)
    {
        builder.ToTable("PhaseMeals");
        builder.HasKey(m => m.Id);
        // Id do Domain sinh: bữa mới thêm qua navigation phải được EF coi là Added
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Name).HasMaxLength(Meal.NameMaxLength).IsRequired();
        builder.Property<TimeOnly?>("StartTime").HasColumnType("time(0)");
        builder.Property<TimeOnly?>("EndTime").HasColumnType("time(0)");
        builder.Ignore(m => m.Time);
        builder.Property(m => m.OriginalMealId);

        builder.Property<Guid>("PhaseId");
        builder.HasIndex("PhaseId");
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` — thêm sau dòng `Navigation(p => p.Sessions)`:

```csharp
        // @ADR-f05b-thuc-don-chi-tieu-001: bữa là entity con (bảng PhaseMeals, FK bóng PhaseId, xoá theo phase)
        builder.HasMany(p => p.Meals).WithOne().HasForeignKey("PhaseId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Meals).UsePropertyAccessMode(PropertyAccessMode.Field); // field _meals
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — thay `GetAsync`:

```csharp
    // NFR-f05a-phase-buoi-tap-002: lọc CoachId. @ADR-f05b-thuc-don-chi-tieu-013: buổi→bài và bữa nạp bằng split query (tránh tích
    // Descartes giữa các nhánh — NFR-f05b-thuc-don-chi-tieu-001); Task 2/4/5 thêm Include món, thực đơn gốc, thực phẩm bổ sung
    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        db.Phases
            .Include(p => p.Sessions).ThenInclude(s => s.Exercises)
            .Include(p => p.Meals)
            .AsSplitQuery()
            .SingleOrDefaultAsync(p => p.Id == id && p.CoachId == coachId, ct);
```

- [ ] **Step 12: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: PASS — `PhaseMenuApiTests` 12 test, `PhaseNutritionSchemaTests` 6, mọi test Plans của F05a (thêm trường `menu` vào DTO không vỡ test cũ), build 0 warning.

- [ ] **Step 13: Acceptance — `MenuApi`, `MenuText`**

`backend/tests/Coaching.Acceptance/Support/MenuText.cs`:

```csharp
using System.Globalization;
using System.Text.RegularExpressions;

namespace Coaching.Acceptance.Support;

/// <summary>Chữ của living doc thực đơn: lượng "250 gram", "2 quả", "1,5 scoop" ↔ (số, mã đơn vị API).</summary>
public static class MenuText
{
    /// <summary>Nhãn đơn vị trong living doc (dùng trong regex của step).</summary>
    public const string UnitPattern = "gram|quả|scoop|muỗng|thìa";

    /// <summary>"250 gram" → (250, "Gram"); "1,5 scoop" → (1.5, "Scoop").</summary>
    public static (decimal Quantity, string UnitCode) Amount(string text)
    {
        var m = Regex.Match(text.Trim(), @"^([\d,]+) (" + UnitPattern + ")$");
        Assert.True(m.Success, $"Không đọc được lượng \"{text}\".");
        return (FoodApi.Number(m.Groups[1].Value), FoodApi.Units[m.Groups[2].Value]);
    }

    /// <summary>(1.5, "Scoop") → "1,5 scoop"; (250.0, "Gram") → "250 gram".</summary>
    public static string Show(decimal q, string unitCode) =>
        $"{q.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',')} {FoodApi.Units.Single(u => u.Value == unitCode).Key}";
}
```

`backend/tests/Coaching.Acceptance/Support/MenuApi.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Thực đơn của phase nháp (F05b) dựng trên <see cref="PhaseApi"/> (tìm phase theo tên, PUT — lưu ghi ctx.LastResponse) và
/// <see cref="FoodApi"/> (thư viện thực phẩm của scenario). Đọc KHÔNG ghi đè ctx.LastResponse.
/// </summary>
public sealed class MenuApi(StudentApi students, PhaseApi phases, FoodApi foods)
{
    /// <summary>
    /// Thực phẩm mặc định khi scenario nhắc tên mà không tạo trước: (nhóm, đơn vị, kcal, Carb, Fat, Protein trên 100g / 1 đơn vị);
    /// số liệu null = không tính macro. Ức gà/Cá trắng theo ví dụ của spec (Protein 23 / 20).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (string Group, string Unit, decimal? Kcal, decimal? Carb, decimal? Fat, decimal? Protein)>
        Defaults = new Dictionary<string, (string, string, decimal?, decimal?, decimal?, decimal?)>
        {
            ["Ức gà"] = ("Đạm", "gram", 165m, 0m, 3.6m, 23m),
            ["Cá trắng"] = ("Đạm", "gram", 90m, 0m, 1.5m, 20m),
            ["Tôm"] = ("Đạm", "gram", 85m, 0m, 0.5m, 20.1m),
            ["Trứng gà"] = ("Đạm", "quả", 72m, 0.4m, 4.8m, 6.3m),
            ["Whey"] = ("Đạm", "scoop", 92m, 0m, 0m, 23m),
            ["Cơm trắng"] = ("Tinh bột", "gram", 130m, 28.2m, 0.3m, 2.7m),
            ["Yến mạch"] = ("Tinh bột", "gram", 389m, 66.3m, 6.9m, 16.9m),
            ["Khoai lang"] = ("Tinh bột", "gram", 86m, 20.1m, 0.1m, 1.6m),
            ["Hạnh nhân"] = ("Chất béo", "gram", 579m, 21.6m, 49.9m, 21.2m),
            ["Bơ đậu phộng"] = ("Chất béo", "muỗng", 94m, 3.2m, 8m, 4m),
            ["Dứa"] = ("Trái cây", "gram", 50m, 13.1m, 0.1m, 0.5m),
            ["Táo"] = ("Trái cây", "gram", 52m, 13.8m, 0.2m, 0.3m),
            ["Muối hồng"] = ("Khác", "gram", null, null, null, null),
        };

    /// <summary>Bữa mới (không Id); giờ "HH:mm" hoặc null.</summary>
    public static MealCommand NewMeal(string name, string? start = null, string? end = null, params MealItemCommand[] items) =>
        new(null, null, name, start, end, items);

    public static MealItemCommand NewItem(Guid foodId, decimal quantity) => new(null, null, foodId, quantity);

    /// <summary>"Bữa 1" … "Bữa N".</summary>
    public static IReadOnlyList<MealCommand> Meals(int count) =>
        Enumerable.Range(1, count).Select(i => NewMeal($"Bữa {i}")).ToList();

    /// <summary>Thực đơn đang có thành lệnh: giữ Id bữa/món, lineage, giờ, lượng (món cũ giữ bản chụp — BR-f05b-thuc-don-chi-tieu-010).</summary>
    public static IReadOnlyList<MealCommand> ToCommands(MenuDto menu) => menu.Meals
        .OrderBy(m => m.Position)
        .Select(m => new MealCommand(m.Id, m.OriginalMealId, m.Name, m.StartTime, m.EndTime,
            m.Items.OrderBy(i => i.Position).Select(i => (MealItemCommand?)new MealItemCommand(i.Id, i.OriginalItemId, i.FoodId, i.Quantity)).ToList()))
        .ToList();

    /// <summary>PUT phase <paramref name="phaseName"/> với thực đơn = <paramref name="change"/>(thực đơn hiện tại). Ghi ctx.LastResponse.</summary>
    public async Task<HttpResponseMessage> TrySaveMenuAsync(string phaseName,
        Func<IReadOnlyList<MealCommand>, IReadOnlyList<MealCommand>> change, bool pin = false)
    {
        if (pin)
            throw new NotSupportedException("Chốt thực đơn gốc có từ Task 4.");
        var opened = await phases.GetAsync(phaseName);
        var meals = change(ToCommands(opened.Menu));
        return await phases.TrySaveAsync(phaseName, c => c with { Meals = meals }, opened);
    }

    public async Task<PhaseDetailDto> SaveMenuAsync(string phaseName,
        Func<IReadOnlyList<MealCommand>, IReadOnlyList<MealCommand>> change, bool pin = false)
    {
        var response = await TrySaveMenuAsync(phaseName, change, pin);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>Lưu thực đơn hiện tại + <paramref name="meal"/> ở cuối. Ghi ctx.LastResponse.</summary>
    public Task<HttpResponseMessage> TryAppendMealAsync(string phaseName, MealCommand meal) =>
        TrySaveMenuAsync(phaseName, meals => [.. meals, meal]);

    /// <summary>Học viên (tạo nếu chưa có) + phase nháp mới, lưu kèm <paramref name="meals"/> nếu có.</summary>
    public async Task<PhaseDetailDto> CreateDraftAsync(string student, string phaseName, params MealCommand[] meals)
    {
        await students.EnsureAsync(student);
        var created = await phases.CreateOkAsync(student, PhaseApi.Command(phaseName));
        return meals.Length == 0 ? created : await SaveMenuAsync(phaseName, _ => meals);
    }

    public async Task<MealDto> MealAsync(string phaseName, string mealName) =>
        (await phases.GetAsync(phaseName)).Menu.Meals.Single(m => m.Name == mealName);

    /// <summary>
    /// Thực phẩm của scenario (tạo qua API nếu chưa có — FoodApi.Ids). Số liệu gửi một phần thì phần thiếu lấy từ
    /// <see cref="Defaults"/> (hoặc 0); không gửi số nào thì dùng số của <see cref="Defaults"/> (tên lạ → không tính macro).
    /// </summary>
    public async Task<Guid> EnsureFoodAsync(string name, string groupLabel, string unitLabel, decimal? kcal = null, decimal? carb = null,
        decimal? fat = null, decimal? protein = null, bool hidden = false)
    {
        if (foods.Ids.TryGetValue(name, out var id))
            return id;

        var preset = Defaults.TryGetValue(name, out var d) ? d : ("Khác", unitLabel, (decimal?)null, (decimal?)null, (decimal?)null, (decimal?)null);
        decimal?[] given = [kcal, carb, fat, protein];
        decimal?[] values = given.All(v => v is null)
            ? [preset.Item3, preset.Item4, preset.Item5, preset.Item6]
            : given.Zip(new decimal?[] { preset.Item3, preset.Item4, preset.Item5, preset.Item6 }, (g, p) => g ?? p ?? 0m).ToArray();

        var created = await foods.CreateOkAsync(name, groupLabel, unitLabel,
            c => c with { Kcal = values[0], Carb = values[1], Fat = values[2], Protein = values[3] });
        if (hidden)
            await foods.HideAsync(name);
        return created.Id;
    }

    /// <summary>Thực phẩm theo bảng <see cref="Defaults"/> (nhóm theo bảng, đơn vị theo step; tên lạ → nhóm Khác, không tính macro).</summary>
    public Task<Guid> EnsureFoodAsync(string name, string unitLabel) =>
        EnsureFoodAsync(name, Defaults.TryGetValue(name, out var d) ? d.Group : "Khác", unitLabel);
}
```

- [ ] **Step 14: Acceptance — `PhaseMenuSteps` (Rule BR-001…005, 007 + Given dùng chung)**

`backend/tests/Coaching.Acceptance/Steps/PhaseMenuSteps.cs`:

```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class PhaseMenuSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases, MenuApi menus)
{
    private const string QuotedList = @"(""[^""]+""(?:, ""[^""]+"")*)";

    private void AssertSaved() => Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);

    // @BR-f05b-thuc-don-chi-tieu-001: phase 4 tuần có buổi vào thứ Hai (ngày tập), các thứ khác là ngày nghỉ
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" dài (\d+) tuần, có cả ngày tập và ngày nghỉ$")]
    public async Task DraftWithTrainingAndRestDays(string student, string phase, int weeks)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student, PhaseApi.Command(phase) with { Weeks = weeks });
        var response = await phases.TrySaveAsync(phase,
            c => c with { Sessions = [new SessionDraft(null, "Push A", "PUSH", null, null, null, 0, [])] });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05b-thuc-don-chi-tieu-001
    [When(@"^coach soạn thực đơn (\d+) bữa cho phase đó$")]
    public Task ComposeMeals(int count) => menus.TrySaveMenuAsync(phases.Phase, _ => MenuApi.Meals(count));

    // @BR-f05b-thuc-don-chi-tieu-001: một danh sách bữa trên chính phase — không có thực đơn theo ngày/tuần hay ngày tập/nghỉ
    [Then(@"^phase ""([^""]*)"" có một thực đơn (\d+) bữa dùng chung cho mọi ngày tập và ngày nghỉ của (\d+) tuần$")]
    public async Task OneSharedMenu(string phase, int meals, int weeks)
    {
        AssertSaved();
        var read = await phases.GetAsync(phase);
        Assert.Equal(weeks, read.Weeks);
        Assert.InRange(read.Sessions.Count(s => s.Weekday is not null), 1, 6); // vừa có ngày tập vừa có ngày nghỉ
        Assert.Equal(Enumerable.Range(1, meals).Select(i => $"Bữa {i}"), read.Menu.Meals.Select(m => m.Name));
    }

    // @BR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-007
    [When(@"^coach thêm bữa ""([^""]*)""(?: không có giờ ăn| chưa có món)? vào thực đơn của phase đó$")]
    public Task AddMeal(string name) => menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal(name));

    // @BR-f05b-thuc-don-chi-tieu-002
    [When(@"^coach thêm một bữa với tên chỉ có khoảng trắng vào thực đơn của phase đó$")]
    public Task AddBlankMeal() => menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal("   "));

    // @BR-f05b-thuc-don-chi-tieu-002
    [When(@"^coach thêm bữa có tên dài (\d+) ký tự vào thực đơn của phase đó$")]
    public Task AddLongMeal(int length) => menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal(new string('a', length)));

    // @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004
    [When(@"^coach thêm bữa ""([^""]*)"" ăn từ (\d\d:\d\d) đến (\d\d:\d\d) vào thực đơn của phase đó$")]
    public Task AddTimedMeal(string name, string start, string end) =>
        menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal(name, start, end));

    // @BR-f05b-thuc-don-chi-tieu-003
    [When(@"^coach thêm bữa ""([^""]*)"" ăn từ (\d\d:\d\d) mà không có giờ kết thúc vào thực đơn của phase đó$")]
    public Task AddMealWithStartOnly(string name, string start) =>
        menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal(name, start));

    // @BR-f05b-thuc-don-chi-tieu-003: chỉ có giờ kết thúc → không lưu (OQ-08)
    [When(@"^coach thêm bữa ""([^""]*)"" ăn đến (\d\d:\d\d) mà không có giờ bắt đầu vào thực đơn của phase đó$")]
    public Task AddMealWithEndOnly(string name, string end) =>
        menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal(name, start: null, end: end));

    // @BR-f05b-thuc-don-chi-tieu-002
    [Then(@"^thực đơn của phase ""([^""]*)"" có bữa ""([^""]*)""$")]
    public async Task MenuHasMeal(string phase, string meal)
    {
        AssertSaved();
        Assert.Contains((await phases.GetAsync(phase)).Menu.Meals, m => m.Name == meal);
    }

    // @BR-f05b-thuc-don-chi-tieu-003
    [Then(@"^thực đơn của phase ""([^""]*)"" có bữa ""([^""]*)"" không có giờ ăn$")]
    public async Task MenuHasMealWithoutTime(string phase, string meal)
    {
        AssertSaved();
        var found = await menus.MealAsync(phase, meal);
        Assert.Equal(((string?)null, (string?)null), (found.StartTime, found.EndTime));
    }

    // @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004
    [Then(@"^bữa ""([^""]*)"" của phase ""([^""]*)"" có giờ ăn (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task MealHasTime(string meal, string phase, string start, string end)
    {
        AssertSaved();
        var found = await menus.MealAsync(phase, meal);
        Assert.Equal((start, end), (found.StartTime, found.EndTime));
    }

    // @BR-f05b-thuc-don-chi-tieu-003: chỉ có giờ bắt đầu vẫn lưu (OQ-08)
    [Then(@"^bữa ""([^""]*)"" của phase ""([^""]*)"" có giờ bắt đầu (\d\d:\d\d) và không có giờ kết thúc$")]
    public async Task MealHasStartOnly(string meal, string phase, string start)
    {
        AssertSaved();
        var found = await menus.MealAsync(phase, meal);
        Assert.Equal((start, (string?)null), (found.StartTime, found.EndTime));
    }

    // @BR-f05b-thuc-don-chi-tieu-002
    [Then("phase không được lưu vì thiếu tên bữa")]
    public Task NameMissing() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "meal.name_required");

    // @BR-f05b-thuc-don-chi-tieu-002
    [Then("phase không được lưu vì tên bữa quá 100 ký tự")]
    public Task NameTooLong() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "meal.name_too_long");

    // @BR-f05b-thuc-don-chi-tieu-003
    [Then("phase không được lưu vì bữa có giờ kết thúc thì phải có giờ bắt đầu")]
    public Task TimeIncomplete() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "meal.time_incomplete");

    // @BR-f05b-thuc-don-chi-tieu-004
    [Then("phase không được lưu vì giờ bắt đầu của bữa sau giờ kết thúc")]
    public Task TimeReversed() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "meal.time_reversed");

    // @BR-f05b-thuc-don-chi-tieu-005
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với thực đơn gồm " + QuotedList + "$")]
    public Task DraftWithMeals(string student, string phase, string list) =>
        menus.CreateDraftAsync(student, phase, StepText.Quoted(list).Select(n => MenuApi.NewMeal(n)).ToArray());

    // @BR-f05b-thuc-don-chi-tieu-005: gửi lại các bữa hiện có (giữ Id) theo thứ tự mới
    [When(@"^coach lưu phase với ""([^""]*)"" đứng trước ""([^""]*)""$")]
    public Task MoveMealBefore(string moved, string before) => menus.TrySaveMenuAsync(phases.Phase, meals =>
    {
        var list = meals.ToList();
        var meal = list.Single(m => m.Name == moved);
        list.Remove(meal);
        list.Insert(list.FindIndex(m => m.Name == before), meal);
        return list;
    });

    // @BR-f05b-thuc-don-chi-tieu-005
    [Then(@"^khi mở lại phase, thực đơn có thứ tự (.+)$")]
    public async Task MenuOrderIs(string list)
    {
        AssertSaved();
        Assert.Equal(StepText.Quoted(list), (await phases.GetAsync(phases.Phase)).Menu.Meals.Select(m => m.Name));
    }

    // @BR-f05b-thuc-don-chi-tieu-007 @BR-f05b-thuc-don-chi-tieu-017 (dùng lại)
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" chưa có thực đơn$")]
    public Task DraftWithoutMenu(string student, string phase) => menus.CreateDraftAsync(student, phase);

    // @BR-f05b-thuc-don-chi-tieu-007: lưu nháp gửi thực đơn hiện tại (rỗng)
    [When("coach lưu phase đó")]
    public Task SavePhase() => menus.TrySaveMenuAsync(phases.Phase, meals => meals);

    // @BR-f05b-thuc-don-chi-tieu-007
    [Then(@"^phase ""([^""]*)"" được lưu với thực đơn chưa có bữa nào$")]
    public async Task SavedWithEmptyMenu(string phase)
    {
        AssertSaved();
        Assert.Empty((await phases.GetAsync(phase)).Menu.Meals);
    }

    // @BR-f05b-thuc-don-chi-tieu-007
    [Then(@"^phase ""([^""]*)"" được lưu với bữa ""([^""]*)"" chưa có món$")]
    public async Task SavedWithEmptyMeal(string phase, string meal)
    {
        AssertSaved();
        Assert.Empty((await menus.MealAsync(phase, meal)).Items);
    }

    // shared (Task 2–8): phase nháp có một bữa chưa có món
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với bữa ""([^""]*)""$")]
    public Task DraftWithMeal(string student, string phase, string meal) =>
        menus.CreateDraftAsync(student, phase, MenuApi.NewMeal(meal));

    // shared: phase nháp có N bữa "Bữa 1" … "Bữa N" chưa có món
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với thực đơn (\d+) bữa$")]
    public Task DraftWithMealCount(string student, string phase, int count) =>
        menus.CreateDraftAsync(student, phase, [.. MenuApi.Meals(count)]);
}
```

- [ ] **Step 15: Chạy acceptance — kỳ vọng PASS cho phần Task 1**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05b-thuc-don-chi-tieu-001|Category=BR-f05b-thuc-don-chi-tieu-002|Category=BR-f05b-thuc-don-chi-tieu-003|Category=BR-f05b-thuc-don-chi-tieu-004|Category=BR-f05b-thuc-don-chi-tieu-005|Category=BR-f05b-thuc-don-chi-tieu-006|Category=BR-f05b-thuc-don-chi-tieu-007)&Category!=web&Category!=manual"`
Expected: 13 scenario `Passed` (BR-001 ×1, BR-002 ×3, BR-003 ×4, BR-004 ×2, BR-005 ×1, BR-007 ×2). Đúng 1 `Failed` `No matching step definition found`: BR-006 "Đổi thứ tự món trong bữa" (bind ở Task 2). Không lỗi khác.

- [ ] **Step 16: Verify tổng backend**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: Build thành công (0 warning). Mọi test `Passed` trừ 84 scenario `@api` của `thuc-don-chi-tieu.feature` fail `No matching step definition found` (interim rule): BR-006 ×1, BR-008 ×3, BR-009 ×1, BR-010 ×2, BR-011 ×5, BR-012 ×5 (Task 2); BR-013 ×2, BR-014 ×2, BR-015 ×1, BR-016 ×2, BR-017 ×2 (Task 3); BR-023 ×2, BR-024 ×3, BR-025 ×2, BR-026 ×1 (Task 4); BR-028 ×3, BR-029 ×4, BR-030 ×2, BR-031 ×4, BR-032 ×2, BR-033 ×2, BR-034 ×1 (Task 5); BR-035 ×2, BR-036 ×4, BR-037 ×2, BR-038 ×2, BR-039 ×1, BR-040 ×3, BR-041 ×3, BR-042 ×2, BR-043 ×2, BR-044 ×1, BR-045 ×1, BR-046 ×2 (Task 6); BR-047 ×1, BR-048 ×2, BR-049 ×4 (Task 7). Mọi scenario của `phase-buoi-tap.feature` và feature khác vẫn Passed.

- [ ] **Step 17: Commit**

```bash
git add database/changelog/db.changelog-master.xml database/changelog/v0.8.0 backend/src/Coaching.Domain/Plans/Meal.cs backend/src/Coaching.Domain/Plans/MealTime.cs backend/src/Coaching.Domain/Plans/MealDraft.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/Plans/PhaseErrors.cs backend/src/Coaching.Application/Plans/MenuMapping.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/MealConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseMenuTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseMenuRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseNutritionSchemaTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseMenuApiTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSchemaTests.cs backend/tests/Coaching.Acceptance/Support/MenuApi.cs backend/tests/Coaching.Acceptance/Support/MenuText.cs backend/tests/Coaching.Acceptance/Steps/PhaseMenuSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): schema v0.8.0 and meals in the phase menu saved through the draft PUT (BR-f05b-thuc-don-chi-tieu-001..007)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

### Task 2: Món trong bữa — thư viện, bản chụp, lượng

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/{MealItem,FoodSnapshot,FoodQuantity}.cs`; `backend/src/Coaching.Application/Plans/PlanFoodLibrary.cs`; `backend/src/Coaching.Infrastructure/Persistence/Configurations/MealItemConfiguration.cs`.
- Modify: `backend/src/Coaching.Domain/Plans/{Meal,Phase}.cs`, `backend/src/Coaching.Domain/Foods/IFoodRepository.cs`, `backend/src/Coaching.Infrastructure/Persistence/Repositories/{FoodRepository,PhaseRepository}.cs`, `backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs`, `backend/src/Coaching.Application/Common/ReferenceConstraintException.cs`, `backend/src/Coaching.Application/Plans/{PhaseErrors,MenuMapping}.cs`, `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs`.
- Test: `backend/tests/Coaching.Domain.Tests/Plans/{MealItemTests,FoodQuantityTests}.cs`; Modify `backend/tests/Coaching.Domain.Tests/Plans/PhaseMenuTests.cs` (`ReplaceMenu(…, NoLibrary)`); `backend/tests/Coaching.Api.IntegrationTests/Plans/MealItemApiTests.cs`; extend `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseMenuRequests.cs`, `backend/tests/Coaching.Acceptance/Support/{MenuApi,MenuText}.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseMenuSteps.cs`.

**Interfaces:**
- Consumes: Task 1 `Meal`, `MealDraft`, `MealItemDraft`, `MealItemCommand`, `MealItemDto`, `MenuMapping`; F04 `FoodGroup`, `FoodUnit`, `FoodNutrition`, `Food.IsHidden`.
- Produces:
  ```csharp
  public sealed record FoodSnapshot(string Name, FoodGroup Group, FoodUnit Unit, FoodNutrition? Nutrition); // ADR-f05b-thuc-don-chi-tieu-003
  public sealed record FoodQuantity { decimal Value; static FoodQuantity Create(FoodUnit unit, decimal? value); } // menu.quantity_invalid; Gram: integer > 0; others: multiple of 0.5 > 0; no business max (OQ-12), only storage guard > 99_999_999.9 (decimal(9,1))
  public sealed class MealItem : Entity<Guid> { int Position; Guid FoodId; FoodSnapshot Snapshot; FoodQuantity Quantity; Guid? OriginalItemId; }
  // Phase.ReplaceMenu(IReadOnlyList<MealDraft> meals, Func<Guid, FoodSnapshot?> snapshotFor) REPLACES Task 1's one-arg overload.
  //   Snapshot order (ADR-003): (a) Id = existing item of same meal, unclaimed, same FoodId → keep snapshot;
  //   (b) OriginalItemId → Task 4 inserts this branch (Task 2 stores OriginalItemId as given, no validation yet);
  //   (c) snapshotFor(foodId) ?? DomainException "plan.food_unavailable". (a) with changed FoodId keeps Id, re-snapshots via (c).
  // Domain/Foods/IFoodRepository += Task<IReadOnlyList<Food>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
  public sealed class PlanFoodLibrary {
    static IEnumerable<Guid> FoodIdsOf(IEnumerable<MealDraft> meals);
    static Task<PlanFoodLibrary> LoadAsync(IFoodRepository foods, Guid coachId, IEnumerable<Guid> ids, CancellationToken ct);
    FoodSnapshot? SnapshotFor(Guid foodId); // null when missing / hidden / other coach
  }
  // PhaseErrors += FoodUnavailable 400 "plan.food_unavailable" "Thực phẩm không có trong thư viện hoặc đang ẩn."
  public sealed class ReferenceConstraintException(Exception innerException, string? constraintName = null) { string? ConstraintName; } // AppDbContext parses constraint name from SQL 547 message
  // SavePhaseHandler catch ReferenceConstraintException e:
  //   e.ConstraintName ends with "_Foods_FoodId" → PhaseErrors.FoodUnavailable; else → PhaseErrors.ExerciseUnavailable (unchanged default)
  ```
  Error codes: `plan.food_unavailable`, `menu.quantity_invalid` (câu chữ theo đơn vị: gram / "{quả|scoop|muỗng|thìa}", nguyên văn tech-design).
  Infra: `MealItemConfiguration` → `PhaseMealItems` (snapshot cols `Name`, `FoodGroup`, `Unit` string; `Kcal/Carb/Fat/Protein` decimal(9,2) NULL — 4 cùng null = Nutrition null; `Quantity` decimal(9,1)); FK name `FK_PhaseMealItems_Foods_FoodId`; `PhaseRepository.GetAsync` `.Include(p => p.Meals).ThenInclude(m => m.Items)`.

**Owns:** `@BR-f05b-thuc-don-chi-tieu-008`, `@BR-f05b-thuc-don-chi-tieu-009`, `@BR-f05b-thuc-don-chi-tieu-010`, `@BR-f05b-thuc-don-chi-tieu-011`, `@BR-f05b-thuc-don-chi-tieu-012` | `@ADR-f05b-thuc-don-chi-tieu-003`
Covers NFR: `NFR-f05b-thuc-don-chi-tieu-002` (phần thực phẩm: `foodId` coach khác → `plan.food_unavailable`).

**Lệch/Giả định của task:**
- `MealItem` giữ bản chụp ở 7 thuộc tính private (`Name`, `FoodGroup`, `Unit`, `Kcal`, `Carb`, `Fat`, `Protein` ↔ cùng tên cột, như `Food` của F04); `Snapshot` chỉ là cách đọc (EF bỏ qua). Lý do: `FoodSnapshot.Nutrition` là phần tuỳ chọn (null = không tính macro) — tránh complex type tuỳ chọn lồng nhau. `FoodQuantity` là complex property một cột `Quantity`.
- Bản một tham số `ReplaceMenu(meals)` của Task 1 bị bỏ → Modify thêm `backend/tests/Coaching.Domain.Tests/Plans/PhaseMenuTests.cs` (gọi `ReplaceMenu(…, NoLibrary)`).
- EF **không** khai báo quan hệ `MealItem → Food` (như `SessionExercise → Exercise` của F05a); FK `FK_PhaseMealItems_Foods_FoodId` chỉ ở DB (Task 1) — đủ cho 547 và cho Task 7.
- Task 2 đã điền `MealItemDto.Per` (số liệu bản chụp, không phải phép tính) vì BR-010 kiểm "vẫn tính theo Protein 22,5"; `Amounts` = 0 và tổng = 0 tới Task 3.
- Living docs bind: 17 scenario `@api` — BR-006 ×1 (Rule của Task 1, cần món), BR-008 ×3, BR-009 ×1, BR-010 ×2, BR-011 ×5, BR-012 ×5. KHÔNG sửa `.feature`.

Ghi chú bind step (F04 `^coach ẩn thực phẩm "([^"]*)"$`, `^thư viện có thực phẩm "…" nhóm "…" tính theo "…"(?: đang ẩn)?$` và `^… với N kcal, Carb N, Fat N, Protein N$` neo `$` nên không khớp câu mới):

| Step trong living doc | Binding |
|---|---|
| `thư viện có thực phẩm "…" nhóm "…" tính theo "…"` / `… đang ẩn` | F04 `FoodSteps.LibraryHas` / `LibraryHasHidden` (dùng lại; tạo không số liệu) |
| `thư viện có thực phẩm "…" nhóm "…" tính theo "…" với Protein 22,5` | **mới** `PhaseMenuSteps.LibraryHasWithNutrient` |
| `học viên "…" có phase nháp "…" với bữa "…"` | Task 1 `DraftWithMeal` |
| `học viên "…" có phase nháp "…" với món "F" <q> <đơn vị> trong bữa "Z"` (shared) | **mới** `DraftWithItem` |
| `học viên "…" có phase nháp "…" với bữa "Z" gồm "A", "B", "C"` | **mới** `DraftWithItems` |
| `coach thêm <q> <đơn vị> "F" vào bữa "Z"` (shared) | **mới** `AddItem` |
| `coach đổi món "A" sang "B"` | **mới** `SwapFood` |
| `coach lưu phase với "F" là món đầu tiên của "Z"` / `khi mở lại phase, bữa "Z" có thứ tự …` | **mới** `MoveItemFirst` / `MealOrderIs` |
| `bữa "Z" [vẫn ]có món "F" <q> <đơn vị>` (shared) | **mới** `MealHasItem` |
| `bữa "Z" có hai món "F": <q> gram và <q> gram` | **mới** `MealHasTwoItems` |
| `món không được thêm|đổi vì thực phẩm đang ẩn trong thư viện` | **mới** `FoodUnavailable` |
| `coach sửa thực phẩm "F" trong thư viện thành tên "N" với Protein 23` / `coach ẩn thực phẩm "F" trong thư viện` | **mới** `EditFoodInLibrary` / `HideFoodInLibrary` |
| `món trong bữa "Z" vẫn là "F" tính theo Protein 22,5` | **mới** `ItemKeepsSnapshot` |
| `phase không được lưu vì lượng tính theo gram phải là số nguyên lớn hơn 0` / `… lượng theo đơn vị đếm phải là bội số của 0,5 lớn hơn 0` | **mới** `GramQuantityInvalid` / `CountQuantityInvalid` |

- [ ] **Step 1: Viết Domain test cho lượng và món**

`backend/tests/Coaching.Domain.Tests/Plans/FoodQuantityTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class FoodQuantityTests
{
    private const string GramMessage = "Lượng tính theo gram là số nguyên lớn hơn 0.";

    // @BR-f05b-thuc-don-chi-tieu-011: gram là số nguyên lớn hơn 0, không có mức tối đa (OQ-12)
    [Theory]
    [InlineData(1)]
    [InlineData(250)]
    [InlineData(6000)]
    [InlineData(99_999_999)]
    public void BR011_Whole_grams_above_zero_are_kept_without_a_maximum(int grams)
    {
        Assert.Equal(grams, FoodQuantity.Create(FoodUnit.Gram, grams).Value);
    }

    // @BR-f05b-thuc-don-chi-tieu-011
    [Theory]
    [InlineData("0")]
    [InlineData("150.5")]
    [InlineData("-1")]
    [InlineData(null)]
    [InlineData("100000000")] // vượt khả năng lưu của cột decimal(9,1) — dữ liệu không hợp lệ, không phải mức trần nghiệp vụ
    public void BR011_Other_gram_amounts_are_rejected_with_the_gram_message(string? text)
    {
        decimal? value = text is null ? null : decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        var error = Assert.Throws<DomainException>(() => FoodQuantity.Create(FoodUnit.Gram, value));

        Assert.Equal(("menu.quantity_invalid", GramMessage), (error.Code, error.Message));
    }

    // @BR-f05b-thuc-don-chi-tieu-012: quả/scoop/muỗng/thìa là bội số của 0,5 lớn hơn 0, không có mức tối đa (OQ-12)
    [Theory]
    [InlineData(FoodUnit.Piece, "0.5")]
    [InlineData(FoodUnit.Piece, "2")]
    [InlineData(FoodUnit.Scoop, "1.5")]
    [InlineData(FoodUnit.Spoon, "60.5")]
    [InlineData(FoodUnit.Teaspoon, "0.5")]
    public void BR012_Half_steps_above_zero_are_kept_without_a_maximum(FoodUnit unit, string text)
    {
        var value = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(value, FoodQuantity.Create(unit, value).Value);
    }

    // @BR-f05b-thuc-don-chi-tieu-012: câu chữ theo đúng đơn vị
    [Theory]
    [InlineData(FoodUnit.Piece, "0", "quả")]
    [InlineData(FoodUnit.Piece, "1.3", "quả")]
    [InlineData(FoodUnit.Spoon, "100000000", "muỗng")] // vượt khả năng lưu của cột decimal(9,1)
    [InlineData(FoodUnit.Scoop, null, "scoop")]
    [InlineData(FoodUnit.Teaspoon, "0.25", "thìa")]
    public void BR012_Other_count_amounts_are_rejected_with_the_unit_in_the_message(FoodUnit unit, string? text, string label)
    {
        decimal? value = text is null ? null : decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        var error = Assert.Throws<DomainException>(() => FoodQuantity.Create(unit, value));

        Assert.Equal(("menu.quantity_invalid", $"Lượng tính theo {label} là bội số của 0,5 lớn hơn 0."), (error.Code, error.Message));
    }
}
```

`backend/tests/Coaching.Domain.Tests/Plans/MealItemTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class MealItemTests
{
    private static readonly Guid Chicken = Guid.NewGuid();
    private static readonly Guid Fish = Guid.NewGuid();
    private static readonly Guid Egg = Guid.NewGuid();
    private static readonly Guid HiddenShrimp = Guid.NewGuid();

    private static readonly FoodSnapshot ChickenShot = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(165m, 0m, 3.6m, 22.5m));
    private static readonly FoodSnapshot FishShot = new("Cá trắng", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(90m, 0m, 1.5m, 20m));
    private static readonly FoodSnapshot EggShot = new("Trứng gà", FoodGroup.Protein, FoodUnit.Piece, new FoodNutrition(72m, 0.4m, 4.8m, 6.3m));

    /// <summary>Thư viện giả: thực phẩm ẩn / không có / coach khác → null.</summary>
    private static Dictionary<Guid, FoodSnapshot> Library() => new() { [Chicken] = ChickenShot, [Fish] = FishShot, [Egg] = EggShot };

    private static Phase NewPhase() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));

    private static MealItemDraft Item(Guid foodId, decimal? quantity, Guid? id = null) => new(id, null, foodId, quantity);

    private static MealDraft Lunch(Guid? id, params MealItemDraft[] items) => new(id, null, "Bữa trưa", null, null, items);

    private static void Save(Phase phase, Dictionary<Guid, FoodSnapshot> library, params MealDraft[] meals) =>
        phase.ReplaceMenu(meals, id => library.GetValueOrDefault(id));

    private static List<MealItem> ItemsOf(Phase phase) => Assert.Single(phase.Meals).Items.ToList();

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: món mới chụp tên, nhóm, đơn vị, số liệu từ thư viện
    [Fact]
    public void BR010_New_item_takes_a_snapshot_from_the_library()
    {
        var phase = NewPhase();

        Save(phase, Library(), Lunch(null, Item(Chicken, 200)));

        var item = Assert.Single(ItemsOf(phase));
        Assert.Equal((Chicken, ChickenShot, 200m, 1), (item.FoodId, item.Snapshot, item.Quantity.Value, item.Position));
    }

    // @BR-f05b-thuc-don-chi-tieu-008 NFR-f05b-thuc-don-chi-tieu-002: thực phẩm ẩn / không có / coach khác (thư viện không trả bản chụp) → từ chối
    [Fact]
    public void BR008_Unavailable_food_cannot_be_added()
    {
        var phase = NewPhase();

        var error = Assert.Throws<DomainException>(() => Save(phase, Library(), Lunch(null, Item(HiddenShrimp, 200))));

        Assert.Equal(("plan.food_unavailable", "Thực phẩm không có trong thư viện hoặc đang ẩn."), (error.Code, error.Message));
        Assert.Empty(phase.Meals);
    }

    // @BR-f05b-thuc-don-chi-tieu-008: đổi món (giữ Id, đổi foodId) sang thực phẩm ẩn → từ chối, món giữ nguyên
    [Fact]
    public void BR008_Item_cannot_be_swapped_to_an_unavailable_food()
    {
        var phase = NewPhase();
        Save(phase, Library(), Lunch(null, Item(Chicken, 200)));
        var meal = Assert.Single(phase.Meals);
        var row = Assert.Single(meal.Items);

        Assert.Equal("plan.food_unavailable",
            ErrorOf(() => Save(phase, Library(), Lunch(meal.Id, Item(HiddenShrimp, 200, row.Id)))));

        Assert.Equal((Chicken, ChickenShot), (Assert.Single(ItemsOf(phase)).FoodId, Assert.Single(ItemsOf(phase)).Snapshot));
    }

    // @BR-f05b-thuc-don-chi-tieu-009: cùng thực phẩm nhiều lần trong một bữa, lượng riêng
    [Fact]
    public void BR009_Same_food_can_repeat_in_a_meal_with_its_own_quantity()
    {
        var phase = NewPhase();

        Save(phase, Library(), Lunch(null, Item(Chicken, 10), Item(Chicken, 20)));

        Assert.Equal(new[] { 10m, 20m }, ItemsOf(phase).Select(i => i.Quantity.Value));
    }

    // @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003 (a): món giữ Id giữ bản chụp dù thư viện đã sửa hoặc ẩn
    [Fact]
    public void BR010_Kept_item_keeps_its_snapshot_after_the_library_changes_or_hides()
    {
        var phase = NewPhase();
        Save(phase, Library(), Lunch(null, Item(Chicken, 200)));
        var meal = Assert.Single(phase.Meals);
        var row = Assert.Single(meal.Items);

        var edited = Library();
        edited[Chicken] = ChickenShot with { Name = "Ức gà phi lê", Nutrition = new FoodNutrition(165m, 0m, 3.6m, 23m) };
        Save(phase, edited, Lunch(meal.Id, Item(Chicken, 250, row.Id)));
        Assert.Equal((row.Id, ChickenShot, 250m), (ItemsOf(phase)[0].Id, ItemsOf(phase)[0].Snapshot, ItemsOf(phase)[0].Quantity.Value));

        var hidden = Library();
        hidden.Remove(Chicken);
        Save(phase, hidden, Lunch(meal.Id, Item(Chicken, 250, row.Id)));
        Assert.Equal(ChickenShot, Assert.Single(ItemsOf(phase)).Snapshot);
    }

    // @ADR-f05b-thuc-don-chi-tieu-003: đổi foodId trên dòng có Id → giữ Id (lineage), chụp lại từ thư viện; lượng kiểm theo đơn vị mới
    [Fact]
    public void ADR003_Swapping_the_food_keeps_the_id_and_takes_a_new_snapshot()
    {
        var phase = NewPhase();
        Save(phase, Library(), Lunch(null, Item(Chicken, 200)));
        var meal = Assert.Single(phase.Meals);
        var row = Assert.Single(meal.Items);

        Save(phase, Library(), Lunch(meal.Id, Item(Fish, 230, row.Id)));
        Assert.Equal((row.Id, Fish, FishShot), (ItemsOf(phase)[0].Id, ItemsOf(phase)[0].FoodId, ItemsOf(phase)[0].Snapshot));

        Assert.Equal("menu.quantity_invalid", ErrorOf(() => Save(phase, Library(), Lunch(meal.Id, Item(Egg, 230, row.Id)))));
    }

    // @BR-f05b-thuc-don-chi-tieu-006: thứ tự gửi lên là Position 1..n; Id lạ hoặc Id của bữa khác là món mới
    [Fact]
    public void BR006_Item_order_is_kept_and_foreign_ids_make_new_rows()
    {
        var phase = NewPhase();
        Save(phase, Library(), Lunch(null, Item(Egg, 2), Item(Chicken, 100), Item(Fish, 100)));
        var meal = Assert.Single(phase.Meals);
        var rows = meal.Items;

        Save(phase, Library(), Lunch(meal.Id, Item(Fish, 100, rows[2].Id), Item(Egg, 2, rows[0].Id), Item(Chicken, 100, Guid.NewGuid())));

        var items = ItemsOf(phase);
        Assert.Equal(new[] { Fish, Egg, Chicken }, items.Select(i => i.FoodId));
        Assert.Equal(new[] { 1, 2, 3 }, items.Select(i => i.Position));
        Assert.Equal((rows[2].Id, rows[0].Id), (items[0].Id, items[1].Id));
        Assert.DoesNotContain(rows[1].Id, items.Select(i => i.Id));
    }

    // @ADR-f05b-thuc-don-chi-tieu-002: lỗi ở món của bữa sau → không bữa/món nào bị đổi
    [Fact]
    public void ADR002_Error_in_a_later_item_leaves_the_menu_unchanged()
    {
        var phase = NewPhase();
        Save(phase, Library(), Lunch(null, Item(Chicken, 200)));

        Assert.Equal("menu.quantity_invalid", ErrorOf(() => Save(phase, Library(),
            new MealDraft(null, null, "Bữa sáng", null, null, [Item(Egg, 2)]), Lunch(null, Item(Chicken, 0)))));

        var meal = Assert.Single(phase.Meals);
        Assert.Equal(("Bữa trưa", 200m), (meal.Name, Assert.Single(meal.Items).Quantity.Value));
    }

    // @BR-f05b-thuc-don-chi-tieu-007: bữa chưa có món lưu được
    [Fact]
    public void BR007_Meal_without_items_is_allowed()
    {
        var phase = NewPhase();

        Save(phase, Library(), Lunch(null));

        Assert.Empty(ItemsOf(phase));
    }
}
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: FAIL — build error `CS0246: The type or namespace name 'FoodQuantity' could not be found`.

- [ ] **Step 3: Domain — `FoodSnapshot`, `FoodQuantity`, `MealItem`, `Meal.Items`, `ReplaceMenu(meals, snapshotFor)`, `IFoodRepository.ListByIdsAsync`**

`backend/src/Coaching.Domain/Plans/FoodSnapshot.cs`:

```csharp
using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>
/// @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: bản chụp thực phẩm lúc thêm vào bữa (tên, nhóm macro chính, đơn vị,
/// kcal/Carb/Fat/Protein trên 100g / 1 đơn vị; <see cref="Nutrition"/> null = không tính macro). Sửa/ẩn trong thư viện không đổi bản chụp.
/// </summary>
public sealed record FoodSnapshot(string Name, FoodGroup Group, FoodUnit Unit, FoodNutrition? Nutrition);
```

`backend/src/Coaching.Domain/Plans/FoodQuantity.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>@ADR-f05b-thuc-don-chi-tieu-004: lượng của món theo đơn vị của bản chụp (cột decimal(9,1)).</summary>
public sealed record FoodQuantity(decimal Value)
{
    public const decimal MinCount = 0.5m;

    /// <summary>
    /// Khả năng lưu của cột decimal(9,1) — giới hạn kỹ thuật, KHÔNG phải mức trần nghiệp vụ (OQ-12: lượng không có mức tối đa).
    /// Vượt mức này là dữ liệu không hợp lệ, báo cùng câu chữ của đơn vị.
    /// </summary>
    public const decimal StorageMax = 99_999_999.9m;

    public static FoodQuantity Create(FoodUnit unit, decimal? value)
    {
        if (unit == FoodUnit.Gram)
        {
            // @BR-f05b-thuc-don-chi-tieu-011: số nguyên lớn hơn 0, không có mức tối đa (OQ-12)
            if (value is not { } grams || grams < 1 || grams > StorageMax || grams != decimal.Truncate(grams))
                throw new DomainException("menu.quantity_invalid", "Lượng tính theo gram là số nguyên lớn hơn 0.");
            return new FoodQuantity(grams);
        }

        // @BR-f05b-thuc-don-chi-tieu-012: quả/scoop/muỗng/thìa — bội số của 0,5 lớn hơn 0, không có mức tối đa (OQ-12)
        if (value is not { } count || count < MinCount || count > StorageMax || count * 2 != decimal.Truncate(count * 2))
            throw new DomainException("menu.quantity_invalid", $"Lượng tính theo {LabelOf(unit)} là bội số của 0,5 lớn hơn 0.");
        return new FoodQuantity(count);
    }

    private static string LabelOf(FoodUnit unit) => unit switch
    {
        FoodUnit.Piece => "quả",
        FoodUnit.Scoop => "scoop",
        FoodUnit.Spoon => "muỗng",
        FoodUnit.Teaspoon => "thìa",
        _ => "gram",
    };
}
```

`backend/src/Coaching.Domain/Plans/MealItem.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>
/// Một món trong bữa (bảng PhaseMealItems). @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: giữ FoodId gốc + bản
/// chụp thực phẩm lúc thêm, không tham chiếu sống tới thư viện. @BR-f05b-thuc-don-chi-tieu-009: cùng thực phẩm được lặp, lượng riêng.
/// </summary>
public sealed class MealItem : Entity<Guid>
{
    /// <summary>@BR-f05b-thuc-don-chi-tieu-006: vị trí 1..n trong bữa.</summary>
    public int Position { get; private set; }

    public Guid FoodId { get; private set; }

    // @ADR-f05b-thuc-don-chi-tieu-003: bản chụp là 7 cột của chính dòng; ngoài entity chỉ thấy Snapshot
    private string Name { get; set; } = default!;

    private FoodGroup FoodGroup { get; set; }

    private FoodUnit Unit { get; set; }

    private decimal? Kcal { get; set; }

    private decimal? Carb { get; set; }

    private decimal? Fat { get; set; }

    private decimal? Protein { get; set; }

    public FoodSnapshot Snapshot => new(Name, FoodGroup, Unit,
        Kcal is { } kcal ? new FoodNutrition(kcal, Carb!.Value, Fat!.Value, Protein!.Value) : null);

    public FoodQuantity Quantity { get; private set; } = default!;

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-008: món gốc tương ứng (không FK); null = chưa ghép.</summary>
    public Guid? OriginalItemId { get; private set; }

    private MealItem() { }

    private MealItem(Guid id) : base(id) { }

    /// <summary>
    /// Kiểm một món gửi lên, chưa ghi gì (Phase kiểm hết mọi món rồi mới đổi). Thứ tự quyết bản chụp (ADR-f05b-thuc-don-chi-tieu-003):
    /// (a) Id là món của chính bữa đó, chưa món khác của lần lưu nhận → giữ Id; cùng FoodId thì giữ bản chụp, khác FoodId (đổi món)
    /// thì chụp lại theo (c); (b) Task 4 chèn nhánh món gốc; (c) chụp từ thư viện — không có bản chụp thì từ chối.
    /// </summary>
    internal static Pending Check(MealItemDraft draft, IReadOnlyDictionary<Guid, MealItem> current, ISet<Guid> claimed,
        Func<Guid, FoodSnapshot?> snapshotFor)
    {
        ArgumentNullException.ThrowIfNull(draft);

        // (a)
        if (draft.Id is { } id && current.TryGetValue(id, out var existing) && claimed.Add(id))
        {
            var kept = existing.FoodId == draft.FoodId ? existing.Snapshot : FromLibrary(draft.FoodId, snapshotFor);
            return new Pending(existing, draft.FoodId, kept, FoodQuantity.Create(kept.Unit, draft.Quantity), draft.OriginalItemId);
        }

        // (c)
        var snapshot = FromLibrary(draft.FoodId, snapshotFor);
        // @BR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-012: lượng kiểm theo đơn vị của bản chụp
        return new Pending(null, draft.FoodId, snapshot, FoodQuantity.Create(snapshot.Unit, draft.Quantity), draft.OriginalItemId);
    }

    // @BR-f05b-thuc-don-chi-tieu-008: thực phẩm ẩn / không có / của coach khác → thư viện không trả bản chụp
    private static FoodSnapshot FromLibrary(Guid foodId, Func<Guid, FoodSnapshot?> snapshotFor) =>
        snapshotFor(foodId) ?? throw new DomainException("plan.food_unavailable", "Thực phẩm không có trong thư viện hoặc đang ẩn.");

    private void SetSnapshot(FoodSnapshot snapshot)
    {
        Name = snapshot.Name;
        FoodGroup = snapshot.Group;
        Unit = snapshot.Unit;
        Kcal = snapshot.Nutrition?.Kcal;
        Carb = snapshot.Nutrition?.Carb;
        Fat = snapshot.Nutrition?.Fat;
        Protein = snapshot.Nutrition?.Protein;
    }

    /// <summary>Món đã kiểm hợp lệ, chờ ghi vào bữa.</summary>
    internal sealed record Pending(MealItem? Existing, Guid FoodId, FoodSnapshot Snapshot, FoodQuantity Quantity, Guid? OriginalItemId)
    {
        public MealItem Apply(int position)
        {
            var row = Existing ?? new MealItem(Guid.CreateVersion7());
            row.FoodId = FoodId;
            row.SetSnapshot(Snapshot);
            row.Quantity = Quantity;
            row.OriginalItemId = OriginalItemId;
            row.Position = position;
            return row;
        }
    }
}
```

`backend/src/Coaching.Domain/Plans/Meal.cs` — thêm sau `OriginalMealId`:

```csharp
    private readonly List<MealItem> _items = [];

    /// <summary>@BR-f05b-thuc-don-chi-tieu-006: các món, sắp theo Position khi đọc.</summary>
    public IReadOnlyList<MealItem> Items => _items.OrderBy(i => i.Position).ToList();

    // @BR-f05b-thuc-don-chi-tieu-006: ghi theo đúng thứ tự gửi lên, Position = 1..n; món không còn bị bỏ khỏi bữa
    internal void ReplaceItems(IReadOnlyList<MealItem.Pending> rows)
    {
        var applied = rows.Select((row, index) => row.Apply(index + 1)).ToList();
        _items.Clear();
        _items.AddRange(applied);
    }
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — **thay** `ReplaceMenu(IReadOnlyList<MealDraft> meals)` của Task 1 bằng (bản một tham số bị bỏ; handler luôn truyền thư viện):

```csharp
    /// <summary>
    /// @ADR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005 @BR-f05b-thuc-don-chi-tieu-006
    /// @BR-f05b-thuc-don-chi-tieu-007: thay trọn thực đơn — thứ tự danh sách là Position 1..n của bữa và của món; bữa có Id đang thuộc phase
    /// (chưa dòng nào nhận) được sửa tại chỗ, không Id / Id lạ / Id lặp là bữa mới, bữa vắng mặt bị bỏ cùng món.
    /// @BR-f05b-thuc-don-chi-tieu-008 @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: món mới chụp bản từ
    /// <paramref name="snapshotFor"/> (null = thực phẩm ẩn / không có / coach khác → từ chối); món cũ giữ bản chụp.
    /// Mọi bữa và món được kiểm trước khi phase bị đổi.
    /// </summary>
    public void ReplaceMenu(IReadOnlyList<MealDraft> meals, Func<Guid, FoodSnapshot?> snapshotFor)
    {
        ArgumentNullException.ThrowIfNull(meals);
        ArgumentNullException.ThrowIfNull(snapshotFor);

        // @BR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004
        var details = meals.Select(Meal.Check).ToList();

        var current = _meals.ToDictionary(m => m.Id);
        var claimedMeals = new HashSet<Guid>();
        var targets = new List<Meal?>(meals.Count);
        var pending = new List<IReadOnlyList<MealItem.Pending>>(meals.Count);
        foreach (var draft in meals)
        {
            var existing = draft.Id is { } id && current.TryGetValue(id, out var meal) && claimedMeals.Add(id) ? meal : null;
            targets.Add(existing);
            IReadOnlyDictionary<Guid, MealItem> rows = existing?.Items.ToDictionary(i => i.Id) ?? new Dictionary<Guid, MealItem>();
            var claimedItems = new HashSet<Guid>();
            pending.Add((draft.Items ?? [])
                .Select(item => MealItem.Check(item, rows, claimedItems, snapshotFor))
                .ToList());
        }

        var next = new List<Meal>(meals.Count);
        for (var i = 0; i < meals.Count; i++)
        {
            var meal = targets[i] ?? Meal.New();
            meal.Apply(details[i], i + 1, meals[i].OriginalMealId);
            meal.ReplaceItems(pending[i]);
            next.Add(meal);
        }

        var kept = next.Select(m => m.Id).ToHashSet();
        _meals.RemoveAll(m => !kept.Contains(m.Id));
        _meals.AddRange(next.Where(m => !current.ContainsKey(m.Id)));
    }
```

`backend/tests/Coaching.Domain.Tests/Plans/PhaseMenuTests.cs` (Task 1) — bản một tham số đã bỏ: thêm

```csharp
    /// <summary>Thư viện rỗng — test bữa không có món nên không cần bản chụp.</summary>
    private static FoodSnapshot? NoLibrary(Guid foodId) => null;
```

và đổi mọi lời gọi `ReplaceMenu([…])` thành `ReplaceMenu([…], NoLibrary)` (mọi chỗ — 15 lời gọi; nội dung kiểm giữ nguyên).

`backend/src/Coaching.Domain/Foods/IFoodRepository.cs` — thêm sau `FindByKeyAsync`:

```csharp
    /// <summary>
    /// @ADR-f05b-thuc-don-chi-tieu-003: các thực phẩm của coach có Id trong <paramref name="ids"/> (kể cả đang ẩn — bên gọi lọc),
    /// một truy vấn, không theo dõi. Id của coach khác / không có thì vắng mặt.
    /// </summary>
    Task<IReadOnlyList<Food>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
```

- [ ] **Step 4: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: PASS — `FoodQuantityTests` 18, `MealItemTests` 9, `PhaseMenuTests` 14 + test Plans của F05a.

- [ ] **Step 5: Viết integration test — món qua `PUT`, bản chụp, thực phẩm không dùng được, FK 547 khi đua**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseMenuRequests.cs` — thêm (Task 2):

```csharp
    /// <summary>Thực phẩm mới của coach (tên duy nhất) với số liệu; group/unit là mã API ("Protein", "Gram").</summary>
    public static Task<Coaching.Application.Foods.FoodDetailDto> FoodAsync(HttpClient c, string label, string group = "Protein",
        string unit = "Gram", decimal? kcal = 165m, decimal? carb = 0m, decimal? fat = 3.6m, decimal? protein = 22.5m) =>
        Foods.FoodRequests.CreateAsync(c, Foods.FoodRequests.UniqueName(label), group, unit,
            x => x with { Kcal = kcal, Carb = carb, Fat = fat, Protein = protein });

    /// <summary>Món đang có (giữ Id, lineage) với lượng/thực phẩm có thể đổi.</summary>
    public static object KeepItem(MealItemDto item, Guid? foodId = null, decimal? quantity = null) =>
        Item(foodId ?? item.FoodId, quantity ?? item.Quantity, item.Id, item.OriginalItemId);
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/MealItemApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Coaching.Api.IntegrationTests.Plans.PhaseMenuRequests;
using static Coaching.Api.IntegrationTests.Plans.PhaseSessionRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class MealItemApiTests(ApiFactory factory)
{
    // @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: món mới — server chụp tên/nhóm/đơn vị/số liệu từ thư viện
    [Fact]
    public async Task BR010_New_item_is_returned_with_the_library_snapshot()
    {
        var admin = await factory.AdminClientAsync();
        var chicken = await FoodAsync(admin, "Ức gà");

        var saved = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa", null, null, Item(chicken.Id, 200)));

        var item = Assert.Single(MealNamed(saved, "Bữa trưa").Items);
        Assert.Equal((chicken.Id, chicken.Name, "Protein", "Gram", 200m, 1), (item.FoodId, item.Name, item.Group, item.Unit, item.Quantity, item.Position));
        Assert.Equal(new MacroDto(165m, 0m, 3.6m, 22.5m), item.Per);
    }

    // @BR-f05b-thuc-don-chi-tieu-010: sửa tên/Protein rồi ẩn thực phẩm trong thư viện → món đã có không đổi, vẫn còn trong thực đơn
    [Fact]
    public async Task BR010_Library_edits_and_hiding_do_not_change_the_menu()
    {
        var admin = await factory.AdminClientAsync();
        var chicken = await FoodAsync(admin, "Ức gà");
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa", null, null, Item(chicken.Id, 200)));

        Assert.Equal(HttpStatusCode.OK, (await FoodRequests.UpdateAsync(admin, chicken,
            c => c with { Name = FoodRequests.UniqueName("Ức gà phi lê"), Protein = 23m })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{chicken.Id}/hide", null)).StatusCode);

        var meal = MealNamed(phase, "Bữa trưa");
        var again = await SaveMenuOkAsync(admin, phase, Keep(meal, KeepItem(meal.Items[0])));
        var read = await PhaseRequests.GetAsync(admin, phase.Id);

        foreach (var item in new[] { MealNamed(again, "Bữa trưa").Items[0], MealNamed(read, "Bữa trưa").Items[0] })
        {
            Assert.Equal((meal.Items[0].Id, chicken.Name), (item.Id, item.Name));
            Assert.Equal(22.5m, item.Per!.Protein);
        }
    }

    // @BR-f05b-thuc-don-chi-tieu-008 NFR-f05b-thuc-don-chi-tieu-002: thực phẩm ẩn / của coach khác / không có → 400 plan.food_unavailable
    // (cả thêm mới và đổi món), thực đơn không đổi
    [Fact]
    public async Task BR008_Hidden_foreign_or_unknown_food_cannot_be_added_or_swapped_to()
    {
        var admin = await factory.AdminClientAsync();
        var chicken = await FoodAsync(admin, "Ức gà");
        var hidden = await FoodAsync(admin, "Tôm");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{hidden.Id}/hide", null)).StatusCode);
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory);
        var foreign = await FoodAsync(other, "Riêng");
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa", null, null, Item(chicken.Id, 200)));
        var meal = MealNamed(phase, "Bữa trưa");

        foreach (var id in new[] { hidden.Id, foreign.Id, Guid.NewGuid() })
        {
            var added = await TrySaveMenuAsync(admin, phase, Keep(meal, KeepItem(meal.Items[0]), Item(id, 100)));
            await PhaseRequests.AssertProblemAsync(added, HttpStatusCode.BadRequest, "plan.food_unavailable");
            Assert.Equal("Thực phẩm không có trong thư viện hoặc đang ẩn.", await PhaseRequests.TitleAsync(added));

            var swapped = await TrySaveMenuAsync(admin, phase, Keep(meal, KeepItem(meal.Items[0], foodId: id)));
            await PhaseRequests.AssertProblemAsync(swapped, HttpStatusCode.BadRequest, "plan.food_unavailable");
        }

        var item = Assert.Single(MealNamed(await PhaseRequests.GetAsync(admin, phase.Id), "Bữa trưa").Items);
        Assert.Equal((chicken.Id, 200m), (item.FoodId, item.Quantity));
    }

    // @BR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-006: cùng thực phẩm hai lần trong bữa; thứ tự món giữ khi lưu và đổi được
    [Fact]
    public async Task BR009_BR006_Repeated_food_and_item_order_are_kept()
    {
        var admin = await factory.AdminClientAsync();
        var almond = await FoodAsync(admin, "Hạnh nhân", "Fat");
        var egg = await FoodAsync(admin, "Trứng gà", "Protein", "Piece", 72m, 0.4m, 4.8m, 6.3m);
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin),
            Meal("Bữa sáng", null, null, Item(almond.Id, 10), Item(egg.Id, 2), Item(almond.Id, 20)));
        var items = MealNamed(phase, "Bữa sáng").Items;
        Assert.Equal(new[] { 10m, 2m, 20m }, items.Select(i => i.Quantity));

        var reordered = await SaveMenuOkAsync(admin, phase,
            Keep(MealNamed(phase, "Bữa sáng"), KeepItem(items[1]), KeepItem(items[2]), KeepItem(items[0])));

        var read = MealNamed(await PhaseRequests.GetAsync(admin, phase.Id), "Bữa sáng").Items;
        Assert.Equal(new[] { items[1].Id, items[2].Id, items[0].Id }, read.Select(i => i.Id));
        Assert.Equal(new[] { 1, 2, 3 }, read.Select(i => i.Position));
        Assert.Equal(MealNamed(reordered, "Bữa sáng").Items.Select(i => i.Id), read.Select(i => i.Id));
    }

    // @BR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-012: lượng kiểm theo đơn vị bản chụp, câu chữ theo đơn vị
    [Theory]
    [InlineData("Gram", "150.5", "Lượng tính theo gram là số nguyên lớn hơn 0.")]
    [InlineData("Gram", "0", "Lượng tính theo gram là số nguyên lớn hơn 0.")]
    [InlineData("Piece", "1.3", "Lượng tính theo quả là bội số của 0,5 lớn hơn 0.")]
    [InlineData("Spoon", "0", "Lượng tính theo muỗng là bội số của 0,5 lớn hơn 0.")]
    public async Task BR011_BR012_Invalid_quantity_is_rejected_with_the_unit_message(string unit, string quantity, string title)
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodAsync(admin, "Món", "Other", unit);
        var phase = await NewPhaseAsync(admin);

        var response = await TrySaveMenuAsync(admin, phase,
            Meal("Bữa sáng", null, null, Item(food.Id, decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture))));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "menu.quantity_invalid");
        Assert.Equal(title, await PhaseRequests.TitleAsync(response));
        Assert.Empty((await PhaseRequests.GetAsync(admin, phase.Id)).Menu.Meals);
    }

    // @BR-f05b-thuc-don-chi-tieu-010: thực phẩm không tính macro → per null
    [Fact]
    public async Task BR010_Food_without_nutrition_is_snapshotted_as_no_macro()
    {
        var admin = await factory.AdminClientAsync();
        var salt = await FoodAsync(admin, "Muối hồng", "Other", "Gram", null, null, null, null);

        var saved = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa", null, null, Item(salt.Id, 2)));

        Assert.Null(Assert.Single(MealNamed(saved, "Bữa trưa").Items).Per);
    }

    // @ADR-f05b-thuc-don-chi-tieu-012: thực phẩm bị xoá giữa lúc kiểm và lúc ghi → FK 547 FK_PhaseMealItems_Foods_FoodId → 400 plan.food_unavailable
    [Fact]
    public async Task ADR012_Food_deleted_while_saving_maps_to_food_unavailable()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodAsync(admin, "Cơm trắng", "Carb");
        var phase = await NewPhaseAsync(admin);
        await using var host = ExerciseRequests.WithRace<MealItem>(factory, new Race(), _ => true, (sp, item) =>
            sp.GetRequiredService<AppDbContext>().Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Foods] WHERE [Id] = {item.FoodId}"));
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        var response = await TrySaveMenuAsync(racing, phase, Meal("Bữa trưa", null, null, Item(food.Id, 250)));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "plan.food_unavailable");
        Assert.Empty((await PhaseRequests.GetAsync(admin, phase.Id)).Menu.Meals);
    }

    // @ADR-f05b-thuc-don-chi-tieu-012: FK tới Exercises vẫn map plan.exercise_unavailable (mặc định cũ không đổi)
    [Fact]
    public async Task ADR012_Exercise_deleted_while_saving_still_maps_to_exercise_unavailable()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"));
        var phase = await NewPhaseAsync(admin);
        await using var host = ExerciseRequests.WithRace<SessionExercise>(factory, new Race(), _ => true, (sp, row) =>
            sp.GetRequiredService<AppDbContext>().Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Exercises] WHERE [Id] = {row.ExerciseId}"));
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        var response = await SaveAsync(racing, phase,
            [new { name = "Legs", weekday = 0, exercises = new[] { new { exerciseId = exercise.Id } } }]);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "plan.exercise_unavailable");
    }
}
```

- [ ] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.MealItemApiTests"`
Expected: FAIL — build error `CS1501: No overload for method 'ReplaceMenu' takes 1 arguments` (SavePhase.cs) và `CS0535: 'FoodRepository' does not implement interface member 'IFoodRepository.ListByIdsAsync(…)'`.

- [ ] **Step 7: Application + Infrastructure — `PlanFoodLibrary`, map món, FK theo tên constraint, EF `PhaseMealItems`**

`backend/src/Coaching.Application/Plans/PlanFoodLibrary.cs`:

```csharp
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-003: thư viện thực phẩm của coach cho một lần lưu thực đơn — bản chụp chỉ cho thực phẩm đang không ẩn
/// (@BR-f05b-thuc-don-chi-tieu-008). Thực phẩm ẩn / không có / của coach khác (NFR-f05b-thuc-don-chi-tieu-002) → không có bản chụp.
/// </summary>
public sealed class PlanFoodLibrary
{
    private readonly Dictionary<Guid, FoodSnapshot> _visible;

    private PlanFoodLibrary(Dictionary<Guid, FoodSnapshot> visible) => _visible = visible;

    public static IEnumerable<Guid> FoodIdsOf(IEnumerable<MealDraft> meals) =>
        meals.SelectMany(m => m.Items ?? []).Select(i => i.FoodId);

    // NFR-f05b-thuc-don-chi-tieu-001: một truy vấn thực phẩm cho cả thực đơn
    public static async Task<PlanFoodLibrary> LoadAsync(IFoodRepository foods, Guid coachId, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var wanted = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        if (wanted.Count == 0)
            return new PlanFoodLibrary(new Dictionary<Guid, FoodSnapshot>());

        // @BR-f05b-thuc-don-chi-tieu-010: chụp tên, nhóm, đơn vị, số liệu (null = không tính macro) lúc thêm
        var visible = (await foods.ListByIdsAsync(coachId, wanted, ct))
            .Where(f => !f.IsHidden)
            .ToDictionary(f => f.Id, f => new FoodSnapshot(f.Name, f.Group, f.Unit, f.Nutrition));
        return new PlanFoodLibrary(visible);
    }

    public FoodSnapshot? SnapshotFor(Guid foodId) => _visible.GetValueOrDefault(foodId);
}
```

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — thêm sau `ExerciseUnavailable`:

```csharp
    // @BR-f05b-thuc-don-chi-tieu-008 @ADR-f05b-thuc-don-chi-tieu-012: thực phẩm vừa bị xoá khỏi thư viện trong lúc lưu (FK SQL 547
    // FK_…_Foods_FoodId) — cùng mã với thực phẩm ẩn/không có do Domain báo
    public static readonly Error FoodUnavailable =
        new("plan.food_unavailable", "Thực phẩm không có trong thư viện hoặc đang ẩn.");
```

`backend/src/Coaching.Application/Common/ReferenceConstraintException.cs` — thay cả file:

```csharp
namespace Coaching.Application.Common;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-006: lần lưu vi phạm khoá ngoại (SQL 547) — vd. xoá bài thư viện mà dòng bài trong phase vẫn trỏ tới
/// (hai request đua qua bước kiểm "đang dùng"). IUnitOfWork ném lỗi này để use case trả lỗi nghiệp vụ (409) mà không phụ thuộc
/// EF/SqlClient. @ADR-f05b-thuc-don-chi-tieu-012: <see cref="ConstraintName"/> = tên FK bị vi phạm (vd "FK_PhaseMealItems_Foods_FoodId")
/// để use case phân biệt bài tập với thực phẩm; null khi không đọc được.
/// </summary>
public sealed class ReferenceConstraintException(Exception innerException, string? constraintName = null)
    : Exception("Dữ liệu đang được bản ghi khác tham chiếu.", innerException)
{
    public string? ConstraintName { get; } = constraintName;
}
```

`backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs` — trong `catch (… Number: 547 …)` thay `throw new ReferenceConstraintException(ex);` bằng:

```csharp
            // @ADR-f05b-thuc-don-chi-tieu-012: kèm tên FK để use case biết bảng đích (Foods hay Exercises)
            throw new ReferenceConstraintException(ex, ConstraintNameOf(sql));
```

và thêm cạnh `IsReferenceViolation`:

```csharp
    // @ADR-f05b-thuc-don-chi-tieu-012: '… conflicted with the FOREIGN KEY constraint "FK_PhaseMealItems_Foods_FoodId". …'
    private static readonly Regex ConstraintPattern = new("constraint \"([^\"]+)\"", RegexOptions.CultureInvariant);

    private static string? ConstraintNameOf(SqlException sql) =>
        ConstraintPattern.Match(sql.Message) is { Success: true } m ? m.Groups[1].Value : null;
```

(thêm `using System.Text.RegularExpressions;` ở đầu file nếu chưa có).

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` — handler nhận thêm `IFoodRepository foods` (sau `IExerciseCategoryRepository categories`, thêm `using Coaching.Domain.Foods;`); thay khối thực đơn của Task 1:

```csharp
        // @BR-f05b-thuc-don-chi-tieu-001 … 012 @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-003: thay trọn thực đơn;
        // server chụp bản thực phẩm, không tin client; một truy vấn thực phẩm (NFR-f05b-thuc-don-chi-tieu-001)
        if (menu is not null)
        {
            var foodLibrary = await PlanFoodLibrary.LoadAsync(foods, coach.Id, PlanFoodLibrary.FoodIdsOf(menu), ct);
            phase.ReplaceMenu(menu, foodLibrary.SnapshotFor);
        }
```

và thay `catch (ReferenceConstraintException)` bằng:

```csharp
        catch (ReferenceConstraintException e) when (e.ConstraintName?.EndsWith("_Foods_FoodId", StringComparison.Ordinal) == true)
        {
            return PhaseErrors.FoodUnavailable; // @ADR-f05b-thuc-don-chi-tieu-012: thực phẩm bị xoá giữa lúc kiểm và lúc ghi
        }
        catch (ReferenceConstraintException)
        {
            return PhaseErrors.ExerciseUnavailable; // bài bị xoá khỏi thư viện giữa lúc kiểm và lúc ghi (FK SQL 547)
        }
```

`backend/src/Coaching.Application/Plans/MenuMapping.cs` — `ToMeal` trả món, thêm `ToItem`:

```csharp
    private static MealDto ToMeal(Meal m) => new(
        m.Id, m.Position, m.Name, Format(m.Time?.Start), Format(m.Time?.End), m.OriginalMealId, false, MacroDto.Zero,
        m.Items.Select(ToItem).ToList()); // @BR-f05b-thuc-don-chi-tieu-006: theo Position

    // @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: tên/nhóm/đơn vị/số liệu lấy từ bản chụp; Amounts = 0 tới Task 3
    private static MealItemDto ToItem(MealItem i)
    {
        var s = i.Snapshot;
        var per = s.Nutrition is { } n ? new MacroDto(n.Kcal, n.Carb, n.Fat, n.Protein) : null;
        return new MealItemDto(i.Id, i.Position, i.FoodId, i.OriginalItemId, s.Name, s.Group.ToString(), s.Unit.ToString(),
            i.Quantity.Value, per, MacroDto.Zero, false);
    }
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/MealItemConfiguration.cs`:

```csharp
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng PhaseMealItems (Liquibase v0.8.0-0001). @ADR-f05b-thuc-don-chi-tieu-003: bản chụp là 7 thuộc tính private ↔ 7 cột của chính
/// dòng (4 số liệu cùng NULL = không tính macro); @ADR-f05b-thuc-don-chi-tieu-004: lượng decimal(9,1). FK tới Foods chỉ ở DB
/// (FK_PhaseMealItems_Foods_FoodId, NO ACTION — ADR-f05b-thuc-don-chi-tieu-012), như SessionExercises của F05a.
/// </summary>
internal sealed class MealItemConfiguration : IEntityTypeConfiguration<MealItem>
{
    private const int CodeMaxLength = 20;

    public void Configure(EntityTypeBuilder<MealItem> builder)
    {
        builder.ToTable("PhaseMealItems");
        builder.HasKey(i => i.Id);
        // Id do Domain sinh: món mới thêm qua navigation phải được EF coi là Added
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property<Guid>("MealId");
        builder.HasOne<Meal>()
            .WithMany(m => m.Items)
            .HasForeignKey("MealId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property<string>("Name").HasMaxLength(Food.NameMaxLength).IsRequired();
        builder.Property<FoodGroup>("FoodGroup").HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();
        builder.Property<FoodUnit>("Unit").HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();
        foreach (var column in new[] { "Kcal", "Carb", "Fat", "Protein" })
            builder.Property<decimal?>(column).HasPrecision(9, 2);
        builder.Ignore(i => i.Snapshot);

        builder.ComplexProperty(i => i.Quantity, q => q.Property(x => x.Value).HasColumnName("Quantity").HasPrecision(9, 1));
        builder.Property(i => i.OriginalItemId);

        builder.HasIndex("MealId");
        builder.HasIndex(i => i.FoodId);
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs` — thêm sau `FindByKeyAsync`:

```csharp
    // @ADR-f05b-thuc-don-chi-tieu-003 NFR-f05b-thuc-don-chi-tieu-002: một truy vấn theo khoá chính, lọc CoachId
    public async Task<IReadOnlyList<Food>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        ids.Count == 0
            ? []
            : await db.Foods.AsNoTracking().Where(f => f.CoachId == coachId && ids.Contains(f.Id)).ToListAsync(ct);
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — trong `GetAsync` đổi `.Include(p => p.Meals)` thành:

```csharp
            .Include(p => p.Meals).ThenInclude(m => m.Items)
```

- [ ] **Step 8: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans|FullyQualifiedName~Coaching.Api.IntegrationTests.Foods"`
Expected: PASS — `MealItemApiTests` 11 test, `PhaseMenuApiTests` 12, `PhaseNutritionSchemaTests` 6, mọi test Plans/Foods của F04/F05a (F04 xoá thực phẩm vẫn 204 vì `NoFoodUsage` chưa đổi — Task 7), build 0 warning.

- [ ] **Step 9: Acceptance — mở rộng `MenuApi`; bind Rule BR-006, 008–012 trong `PhaseMenuSteps`**

`backend/tests/Coaching.Acceptance/Support/MenuApi.cs` — thêm (Task 2):

```csharp
    /// <summary>Lượng mặc định khi living doc chỉ nêu tên món: đơn vị theo <see cref="Defaults"/>, 100 gram hoặc 1 đơn vị đếm.</summary>
    public static (decimal Quantity, string UnitLabel) DefaultAmount(string food) =>
        Defaults.TryGetValue(food, out var d) ? (d.Unit == "gram" ? 100m : 1m, d.Unit) : (100m, "gram");

    /// <summary>Món mới của thực phẩm <paramref name="food"/> (tạo trong thư viện nếu scenario chưa tạo).</summary>
    public async Task<MealItemCommand> ItemAsync(string food, decimal quantity, string unitLabel) =>
        NewItem(await EnsureFoodAsync(food, unitLabel), quantity);

    /// <summary>Lưu thực đơn hiện tại + <paramref name="item"/> ở cuối bữa <paramref name="mealName"/>. Ghi ctx.LastResponse.</summary>
    public Task<HttpResponseMessage> TryAddItemAsync(string phaseName, string mealName, MealItemCommand item) =>
        TrySaveMenuAsync(phaseName, meals => meals
            .Select(m => m.Name == mealName ? m with { Items = (m.Items ?? []).Append(item).ToList() } : m)
            .ToList());

    /// <summary>
    /// Lưu thực đơn hiện tại, món của bữa <paramref name="mealName"/> = <paramref name="edit"/>(các cặp (món đọc được, lệnh giữ món))
    /// theo Position. Ghi ctx.LastResponse.
    /// </summary>
    public async Task<HttpResponseMessage> TryEditMealAsync(string phaseName, string mealName,
        Func<IReadOnlyList<(MealItemDto Item, MealItemCommand Command)>, IEnumerable<MealItemCommand>> edit)
    {
        var opened = await phases.GetAsync(phaseName);
        var meals = ToCommands(opened.Menu).Select(m =>
        {
            if (m.Name != mealName)
                return m;
            var rows = opened.Menu.Meals.Single(x => x.Id == m.Id).Items.OrderBy(i => i.Position)
                .Zip(m.Items!, (dto, cmd) => (Item: dto, Command: cmd!)).ToList();
            return m with { Items = edit(rows).Select(c => (MealItemCommand?)c).ToList() };
        }).ToList();
        return await phases.TrySaveAsync(phaseName, c => c with { Meals = meals }, opened);
    }

    /// <summary>Bữa đầu tiên có món tên <paramref name="food"/>.</summary>
    public async Task<MealDto> MealWithItemAsync(string phaseName, string food) =>
        (await phases.GetAsync(phaseName)).Menu.Meals.OrderBy(m => m.Position).First(m => m.Items.Any(i => i.Name == food));
```

`backend/tests/Coaching.Acceptance/Steps/PhaseMenuSteps.cs` — constructor thêm `FoodApi foods`:

```csharp
public sealed class PhaseMenuSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases, MenuApi menus, FoodApi foods)
```

thêm hằng + helper ở đầu class:

```csharp
    private const string Q = @"""([^""]*)""";
    private const string Amount = @"([\d,]+) (" + MenuText.UnitPattern + ")";

    private async Task<string?> TitleAsync()
    {
        using var json = System.Text.Json.JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }
```

và các binding:

```csharp
    // shared (BR-008, 009, 010, Task 3–8): phase nháp có một bữa với một món
    [Given("^học viên " + Q + " có phase nháp " + Q + " với món " + Q + " " + Amount + " trong bữa " + Q + "$")]
    public async Task DraftWithItem(string student, string phase, string food, string quantity, string unit, string meal) =>
        await menus.CreateDraftAsync(student, phase,
            MenuApi.NewMeal(meal, null, null, await menus.ItemAsync(food, FoodApi.Number(quantity), unit)));

    // @BR-f05b-thuc-don-chi-tieu-006: món theo thứ tự liệt kê, lượng mặc định
    [Given("^học viên " + Q + " có phase nháp " + Q + " với bữa " + Q + " gồm " + QuotedList + "$")]
    public async Task DraftWithItems(string student, string phase, string meal, string list)
    {
        var items = new List<MealItemCommand>();
        foreach (var food in StepText.Quoted(list))
        {
            var (quantity, unit) = MenuApi.DefaultAmount(food);
            items.Add(await menus.ItemAsync(food, quantity, unit));
        }
        await menus.CreateDraftAsync(student, phase, MenuApi.NewMeal(meal, null, null, [.. items]));
    }

    // shared @BR-f05b-thuc-don-chi-tieu-008 @BR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-012:
    // thực phẩm của scenario (kể cả đang ẩn) hoặc thực phẩm mặc định theo tên
    [When("^coach thêm " + Amount + " " + Q + " vào bữa " + Q + "$")]
    public async Task AddItem(string quantity, string unit, string food, string meal) =>
        await menus.TryAddItemAsync(phases.Phase, meal, await menus.ItemAsync(food, FoodApi.Number(quantity), unit));

    // @BR-f05b-thuc-don-chi-tieu-008: đổi món = giữ dòng (Id), đổi thực phẩm, giữ lượng
    [When("^coach đổi món " + Q + " sang " + Q + "$")]
    public async Task SwapFood(string from, string to)
    {
        var target = foods.Ids.TryGetValue(to, out var id) ? id : await menus.EnsureFoodAsync(to, MenuApi.DefaultAmount(to).UnitLabel);
        var meal = await menus.MealWithItemAsync(phases.Phase, from);
        var swapped = false;
        await menus.TryEditMealAsync(phases.Phase, meal.Name, rows => rows.Select(r =>
        {
            if (swapped || r.Item.Name != from)
                return r.Command;
            swapped = true;
            return r.Command with { FoodId = target };
        }));
    }

    // @BR-f05b-thuc-don-chi-tieu-006
    [When("^coach lưu phase với " + Q + " là món đầu tiên của " + Q + "$")]
    public Task MoveItemFirst(string food, string meal) => menus.TryEditMealAsync(phases.Phase, meal, rows =>
        rows.Where(r => r.Item.Name == food).Take(1).Concat(rows.Where(r => r.Item.Name != food)).Select(r => r.Command));

    // @BR-f05b-thuc-don-chi-tieu-006
    [Then("^khi mở lại phase, bữa " + Q + " có thứ tự (.+)$")]
    public async Task MealOrderIs(string meal, string list)
    {
        AssertSaved();
        Assert.Equal(StepText.Quoted(list), (await menus.MealAsync(phases.Phase, meal)).Items.Select(i => i.Name));
    }

    // shared @BR-f05b-thuc-don-chi-tieu-008 @BR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-012
    [Then("^bữa " + Q + " (?:vẫn )?có món " + Q + " " + Amount + "$")]
    public async Task MealHasItem(string meal, string food, string quantity, string unit)
    {
        AssertSaved();
        Assert.Contains((await menus.MealAsync(phases.Phase, meal)).Items, i =>
            i.Name == food && i.Quantity == FoodApi.Number(quantity) && i.Unit == FoodApi.Units[unit]);
    }

    // @BR-f05b-thuc-don-chi-tieu-009
    [Then("^bữa " + Q + " có hai món " + Q + @": ([\d,]+) gram và ([\d,]+) gram$")]
    public async Task MealHasTwoItems(string meal, string food, string first, string second)
    {
        AssertSaved();
        var quantities = (await menus.MealAsync(phases.Phase, meal)).Items.Where(i => i.Name == food).Select(i => i.Quantity);
        Assert.Equal(new[] { FoodApi.Number(first), FoodApi.Number(second) }, quantities);
    }

    // @BR-f05b-thuc-don-chi-tieu-008: 400 plan.food_unavailable; thực đơn không đổi
    [Then("^món không được (?:thêm|đổi) vì thực phẩm đang ẩn trong thư viện$")]
    public Task FoodUnavailable() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "plan.food_unavailable");

    // @BR-f05b-thuc-don-chi-tieu-010: số liệu thiếu lấy từ bảng mặc định của MenuApi
    [Given("^thư viện có thực phẩm " + Q + " nhóm " + Q + " tính theo " + Q + @" với (Protein|Carb|Fat) ([\d,]+)$")]
    public Task LibraryHasWithNutrient(string food, string group, string unit, string nutrient, string value)
    {
        var v = FoodApi.Number(value);
        return menus.EnsureFoodAsync(food, group, unit,
            carb: nutrient == "Carb" ? v : null, fat: nutrient == "Fat" ? v : null, protein: nutrient == "Protein" ? v : null);
    }

    // @BR-f05b-thuc-don-chi-tieu-010
    [When("^coach sửa thực phẩm " + Q + " trong thư viện thành tên " + Q + @" với Protein ([\d,]+)$")]
    public async Task EditFoodInLibrary(string food, string newName, string protein)
    {
        var response = await foods.TryUpdateAsync(food, c => c with { Name = newName, Protein = FoodApi.Number(protein) });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05b-thuc-don-chi-tieu-010
    [When("^coach ẩn thực phẩm " + Q + " trong thư viện$")]
    public Task HideFoodInLibrary(string food) => foods.HideAsync(food);

    // @BR-f05b-thuc-don-chi-tieu-010: bản chụp giữ tên + số liệu lúc thêm
    [Then("^món trong bữa " + Q + " vẫn là " + Q + @" tính theo Protein ([\d,]+)$")]
    public async Task ItemKeepsSnapshot(string meal, string food, string protein)
    {
        AssertSaved();
        var item = Assert.Single((await menus.MealAsync(phases.Phase, meal)).Items);
        Assert.Equal((food, FoodApi.Number(protein)), (item.Name, item.Per!.Protein));
    }

    // @BR-f05b-thuc-don-chi-tieu-011
    [Then("phase không được lưu vì lượng tính theo gram phải là số nguyên lớn hơn 0")]
    public async Task GramQuantityInvalid()
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "menu.quantity_invalid");
        Assert.Equal("Lượng tính theo gram là số nguyên lớn hơn 0.", await TitleAsync());
    }

    // @BR-f05b-thuc-don-chi-tieu-012
    [Then("phase không được lưu vì lượng theo đơn vị đếm phải là bội số của 0,5 lớn hơn 0")]
    public async Task CountQuantityInvalid()
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "menu.quantity_invalid");
        Assert.EndsWith("là bội số của 0,5 lớn hơn 0.", await TitleAsync());
    }
```

- [ ] **Step 10: Chạy acceptance — kỳ vọng PASS cho phần Task 1 + Task 2**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05b-thuc-don-chi-tieu-001|Category=BR-f05b-thuc-don-chi-tieu-002|Category=BR-f05b-thuc-don-chi-tieu-003|Category=BR-f05b-thuc-don-chi-tieu-004|Category=BR-f05b-thuc-don-chi-tieu-005|Category=BR-f05b-thuc-don-chi-tieu-006|Category=BR-f05b-thuc-don-chi-tieu-007|Category=BR-f05b-thuc-don-chi-tieu-008|Category=BR-f05b-thuc-don-chi-tieu-009|Category=BR-f05b-thuc-don-chi-tieu-010|Category=BR-f05b-thuc-don-chi-tieu-011|Category=BR-f05b-thuc-don-chi-tieu-012)&Category!=web&Category!=manual"`
Expected: 30 scenario/example `Passed` (BR-001…005, 007 ×13 của Task 1; BR-006 ×1, BR-008 ×3, BR-009 ×1, BR-010 ×2, BR-011 ×5, BR-012 ×5). 0 Failed. Các scenario F04 (`FoodSteps`, `FoodVisibilitySteps`) vẫn Passed — không trùng binding (`Ambiguous` = 0).

- [ ] **Step 11: Verify tổng backend**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: Build thành công (0 warning). Mọi test `Passed` trừ 67 scenario `@api` của `thuc-don-chi-tieu.feature` fail `No matching step definition found`: BR-013 ×2, BR-014 ×2, BR-015 ×1, BR-016 ×2, BR-017 ×2 (Task 3); BR-023…026 ×8 (Task 4); BR-028…034 ×18 (Task 5); BR-035…046 ×25 (Task 6); BR-047 ×1, BR-048 ×2, BR-049 ×4 (Task 7) — số cụ thể theo Step 16 của Task 1. Không lỗi khác.

- [ ] **Step 12: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/MealItem.cs backend/src/Coaching.Domain/Plans/FoodSnapshot.cs backend/src/Coaching.Domain/Plans/FoodQuantity.cs backend/src/Coaching.Domain/Plans/Meal.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Foods/IFoodRepository.cs backend/src/Coaching.Application/Plans/PlanFoodLibrary.cs backend/src/Coaching.Application/Plans/PhaseErrors.cs backend/src/Coaching.Application/Plans/MenuMapping.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/src/Coaching.Application/Common/ReferenceConstraintException.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/MealItemConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs backend/tests/Coaching.Domain.Tests/Plans/MealItemTests.cs backend/tests/Coaching.Domain.Tests/Plans/FoodQuantityTests.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseMenuTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/MealItemApiTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseMenuRequests.cs backend/tests/Coaching.Acceptance/Support/MenuApi.cs backend/tests/Coaching.Acceptance/Steps/PhaseMenuSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): meal items from the food library with snapshot and quantity rules; FK race maps by constraint name (BR-f05b-thuc-don-chi-tieu-006, 008..012)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

### Task 3: Số liệu món, tổng bữa, tổng ngày (C# + `nutrition-math.ts`)

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/MacroAmounts.cs`; `frontend/projects/admin/src/app/plans/nutrition-math.ts`, `frontend/projects/admin/src/app/plans/nutrition-math.spec.ts`.
- Modify: `backend/src/Coaching.Domain/Plans/{MealItem,Meal,Phase}.cs`, `backend/src/Coaching.Application/Plans/{MenuMapping,PhaseDtos}.cs` (`MacroDto.From`), `frontend/projects/admin/src/app/plans/plan.models.ts`; `frontend/projects/admin/src/app/plans/{plan.models,phase-editor.component,session-add.component}.spec.ts` (fixture `PhaseDetail`).
- Test: `backend/tests/Coaching.Domain.Tests/Plans/MacroAmountsTests.cs`; `backend/tests/Coaching.Api.IntegrationTests/Plans/MenuTotalsApiTests.cs`; extend `backend/tests/Coaching.Acceptance/Steps/PhaseMenuSteps.cs`, `backend/tests/Coaching.Acceptance/Support/MenuText.cs`.

**Interfaces:**
- Consumes: Task 2 `MealItem`, `FoodSnapshot`, `FoodQuantity`; Task 1 `MacroDto`, `MealDto`, `MenuDto`, `MealItemDto`.
- Produces:
  ```csharp
  public sealed record MacroAmounts(decimal Kcal, decimal Carb, decimal Fat, decimal Protein) {
    static readonly MacroAmounts Zero; MacroAmounts Add(MacroAmounts other);
    static MacroAmounts Of(FoodSnapshot snapshot, decimal quantity); // Gram: per100 × q / 100; others: per1 × q; Nutrition null → Zero. NO rounding.
  }
  // MealItem.Amounts => MacroAmounts.Of(Snapshot, Quantity.Value); Meal.Totals => Σ Items.Amounts; Phase.MenuTotals => Σ Meals.Totals
  // MenuMapping fills MealItemDto.Per (null when Nutrition null), Amounts, MealDto.Totals, MenuDto.Totals — unrounded decimals
  ```
  ```ts
  // plan.models.ts (added)
  export type FoodGroupCode = 'Protein' | 'Carb' | 'Fat' | 'Fruit' | 'Vegetable' | 'Other';
  export type FoodUnitCode = 'Gram' | 'Piece' | 'Scoop' | 'Spoon' | 'Teaspoon';
  export interface Macro { kcal: number; carb: number; fat: number; protein: number; }
  export interface MealItemModel { id?: string; originalItemId?: string | null; foodId: string; name: string; group: FoodGroupCode; unit: FoodUnitCode; quantity: number | null; per: Macro | null; amounts?: Macro; differsFromOriginal?: boolean; }
  export interface MealModel { id?: string; originalMealId?: string | null; name: string; startTime: string | null; endTime: string | null; items: MealItemModel[]; totals?: Macro; differsFromOriginal?: boolean; }
  export interface MenuModel { meals: MealModel[]; totals: Macro; }
  // PhaseDetail (TS) += menu: MenuModel; originalMenu: MenuModel | null; supplements; targets; checkInMetrics (Task 4/5/6 add their types)
  // nutrition-math.ts
  export const ZERO_MACRO: Macro;
  export function itemAmounts(item: Pick<MealItemModel, 'unit' | 'per' | 'quantity'>): Macro; // quantity null → ZERO_MACRO
  export function mealTotals(meal: MealModel): Macro;
  export function dayTotals(meals: MealModel[]): Macro;
  export function formatMacro(n: number): string; // 1 chữ số thập phân, dấu phẩy, luôn hiện ",0": 46 → "46,0", 0.12 → "0,1"
  ```

**Owns:** `@BR-f05b-thuc-don-chi-tieu-013`, `@BR-f05b-thuc-don-chi-tieu-014`, `@BR-f05b-thuc-don-chi-tieu-015`, `@BR-f05b-thuc-don-chi-tieu-016`, `@BR-f05b-thuc-don-chi-tieu-017`, `@BR-f05b-thuc-don-chi-tieu-018` | `@ADR-f05b-thuc-don-chi-tieu-004`

**Lệch/Giả định của task:**
- `PhaseDetail` (TS) thêm trường bắt buộc `menu` → ba fixture `PhaseDetail` trong spec F05a phải có `menu` để build type-check của `ng test` không vỡ: Modify thêm `frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts`, `frontend/projects/admin/src/app/plans/session-add.component.spec.ts` (chỉ thêm `menu: EMPTY_MENU` vào fixture). `toSaveBody` **không** gửi `meals` (null = server giữ nguyên — NFR-f05b-thuc-don-chi-tieu-003); Task 8 mới gửi thực đơn.
- `FoodGroupCode`/`FoodUnitCode` là alias của `FoodGroup`/`FoodUnit` ở `foods/food.models.ts` (không định nghĩa lại — Binding contracts §TS). `formatMacro` dùng lại `formatNutrition` của F04 (cùng cách làm tròn nửa lên, dấu phẩy).
- Living docs bind: 9 scenario `@api` — BR-013 ×2, BR-014 ×2, BR-015 ×1, BR-016 ×2, BR-017 ×2. BR-018 là `@web` (bind ở Task 8). KHÔNG sửa `.feature`.

Ghi chú bind step (Task 2 `^thư viện có thực phẩm "…" nhóm "…" tính theo "…" với (Protein|Carb|Fat) …$` cần "nhóm" — câu BR-013/014 không có "nhóm" nên không trùng; món "N kcal" là thực phẩm giả `Món N kcal` nhóm Khác, 100 kcal trong 100g, lượng N gram):

| Step trong living doc | Binding (`PhaseMenuSteps`) |
|---|---|
| `thư viện có thực phẩm "F" tính theo "gram" với Protein 23 trong 100g` / `… với 130 kcal trong 100g` / `… tính theo "quả" với Protein 6,3 mỗi quả` / `… "scoop" với 92 kcal mỗi scoop` | **mới** `LibraryHasNutrientPerBasis` |
| `coach thêm <q> <đơn vị> "F" vào bữa "Z"` | Task 2 `AddItem` |
| `món "F" có Protein 46g` / `… có 325 kcal` | **mới** `ItemHasAmount` |
| `thư viện có thực phẩm "Muối hồng" nhóm "Khác" tính theo "gram" không tính macro` | **mới** `LibraryHasNoMacroFood` |
| `học viên "…" có phase nháp "…" với bữa "Z" có tổng 650 kcal` / `… có một món 300 kcal` | **mới** `DraftWithMealKcal` |
| `học viên "…" có phase nháp "…" với bữa "Z" gồm một món 300 kcal và một món 150 kcal` | **mới** `DraftWithTwoKcalItems` |
| `học viên "…" có phase nháp "…" với ba bữa có tổng 700, 800 và 600 kcal` | **mới** `DraftWithThreeMeals` |
| `coach thêm một món 150 kcal vào bữa "Z"` / `coach bỏ món 150 kcal khỏi bữa "Z"` | **mới** `AddKcalItem` / `RemoveKcalItem` |
| `bữa "Z" [vẫn ]có tổng N kcal` | **mới** `MealTotalIs` |
| `học viên "…" có phase nháp "…" chưa có thực đơn` | Task 1 `DraftWithoutMenu` |
| `coach xem thực đơn của phase đó` | **mới** `ViewMenu` |
| `tổng ngày của thực đơn là N kcal` / `… là 0 kcal, Carb 0, Fat 0, Protein 0` | **mới** `DayTotalKcal` / `DayTotalAll` |

- [ ] **Step 1: Viết Domain test cho số liệu món, tổng bữa, tổng ngày**

`backend/tests/Coaching.Domain.Tests/Plans/MacroAmountsTests.cs`:

```csharp
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class MacroAmountsTests
{
    private static readonly Guid Chicken = Guid.NewGuid();
    private static readonly Guid Rice = Guid.NewGuid();
    private static readonly Guid Egg = Guid.NewGuid();
    private static readonly Guid Whey = Guid.NewGuid();
    private static readonly Guid Salt = Guid.NewGuid();
    private static readonly Guid Oil = Guid.NewGuid();

    private static readonly Dictionary<Guid, FoodSnapshot> Library = new()
    {
        [Chicken] = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(165m, 0m, 3.6m, 23m)),
        [Rice] = new("Cơm trắng", FoodGroup.Carb, FoodUnit.Gram, new FoodNutrition(130m, 28.2m, 0.3m, 2.7m)),
        [Egg] = new("Trứng gà", FoodGroup.Protein, FoodUnit.Piece, new FoodNutrition(72m, 0.4m, 4.8m, 6.3m)),
        [Whey] = new("Whey", FoodGroup.Protein, FoodUnit.Scoop, new FoodNutrition(92m, 0m, 0m, 23m)),
        [Salt] = new("Muối hồng", FoodGroup.Other, FoodUnit.Gram, null),
        [Oil] = new("Dầu", FoodGroup.Fat, FoodUnit.Gram, new FoodNutrition(0.36m, 0m, 0.04m, 0m)),
    };

    private static Phase PhaseWith(params MealDraft[] meals)
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));
        phase.ReplaceMenu(meals, id => Library.GetValueOrDefault(id));
        return phase;
    }

    private static MealDraft Meal(string name, params (Guid Food, decimal Quantity)[] items) =>
        new(null, null, name, null, null, items.Select(i => new MealItemDraft(null, null, i.Food, i.Quantity)).ToList());

    // @BR-f05b-thuc-don-chi-tieu-013: gram → số liệu 100g × lượng / 100 (Ức gà 200 g, Protein 23 → 46; Cơm 250 g, 130 kcal → 325)
    [Fact]
    public void BR013_Gram_item_amounts_are_per_100g_times_quantity_over_100()
    {
        Assert.Equal(new MacroAmounts(330m, 0m, 7.2m, 46m), MacroAmounts.Of(Library[Chicken], 200m));
        Assert.Equal(325m, MacroAmounts.Of(Library[Rice], 250m).Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-014: đơn vị đếm → số liệu 1 đơn vị × lượng (Trứng 2 quả, Protein 6,3 → 12,6; Whey 1,5 scoop, 92 kcal → 138)
    [Fact]
    public void BR014_Count_item_amounts_are_per_unit_times_quantity()
    {
        Assert.Equal(12.6m, MacroAmounts.Of(Library[Egg], 2m).Protein);
        Assert.Equal(138m, MacroAmounts.Of(Library[Whey], 1.5m).Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-015: không tính macro → góp 0 mọi số
    [Fact]
    public void BR015_No_macro_food_adds_zero()
    {
        Assert.Equal(MacroAmounts.Zero, MacroAmounts.Of(Library[Salt], 2m));

        var phase = PhaseWith(Meal("Bữa trưa", (Rice, 500m), (Salt, 2m)));

        Assert.Equal(650m, phase.Meals[0].Totals.Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-016: tổng bữa = tổng các món, tính lại khi bỏ món
    [Fact]
    public void BR016_Meal_totals_are_the_sum_of_its_items_and_follow_changes()
    {
        var phase = PhaseWith(Meal("Bữa sáng", (Chicken, 200m), (Egg, 2m)));
        Assert.Equal(new MacroAmounts(474m, 0.8m, 16.8m, 58.6m), phase.Meals[0].Totals);

        var meal = phase.Meals[0];
        phase.ReplaceMenu(
            [new MealDraft(meal.Id, null, meal.Name, null, null, [new MealItemDraft(meal.Items[0].Id, null, Chicken, 200m)])],
            id => Library.GetValueOrDefault(id));

        Assert.Equal(new MacroAmounts(330m, 0m, 7.2m, 46m), phase.Meals[0].Totals);
    }

    // @BR-f05b-thuc-don-chi-tieu-017: tổng ngày = mọi món của mọi bữa; thực đơn trống → 0
    [Fact]
    public void BR017_Day_totals_add_every_meal_and_an_empty_menu_is_zero()
    {
        var phase = PhaseWith(Meal("Bữa sáng", (Egg, 2m)), Meal("Bữa trưa", (Rice, 250m), (Chicken, 200m)), Meal("Bữa tối"));

        Assert.Equal(new MacroAmounts(144m + 325m + 330m, 0.8m + 70.5m, 9.6m + 0.75m + 7.2m, 12.6m + 6.75m + 46m), phase.MenuTotals);
        Assert.Equal(MacroAmounts.Zero, PhaseWith().MenuTotals);
    }

    // @BR-f05b-thuc-don-chi-tieu-018 @ADR-f05b-thuc-don-chi-tieu-004: cộng số chưa làm tròn — 3 món × 0,04 Fat = 0,12 (không phải 0)
    [Fact]
    public void BR018_Totals_add_unrounded_amounts()
    {
        var phase = PhaseWith(Meal("Bữa phụ", (Oil, 100m), (Oil, 100m), (Oil, 100m)));

        Assert.All(phase.Meals[0].Items, i => Assert.Equal(0.04m, i.Amounts.Fat));
        Assert.Equal(0.12m, phase.Meals[0].Totals.Fat);
        Assert.Equal(0.12m, phase.MenuTotals.Fat);
    }
}
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans.MacroAmountsTests"`
Expected: FAIL — build error `CS0246: The type or namespace name 'MacroAmounts' could not be found`.

- [ ] **Step 3: Domain — `MacroAmounts`, `MealItem.Amounts`, `Meal.Totals`, `Phase.MenuTotals`**

`backend/src/Coaching.Domain/Plans/MacroAmounts.cs`:

```csharp
using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-004: kcal/Carb/Fat/Protein của món, bữa hoặc ngày — luôn tính từ bản chụp + lượng, không lưu, không làm
/// tròn (@BR-f05b-thuc-don-chi-tieu-018: làm tròn chỉ khi trình bày).
/// </summary>
public sealed record MacroAmounts(decimal Kcal, decimal Carb, decimal Fat, decimal Protein)
{
    public static readonly MacroAmounts Zero = new(0m, 0m, 0m, 0m);

    // @BR-f05b-thuc-don-chi-tieu-016 @BR-f05b-thuc-don-chi-tieu-017: tổng cộng từ số chưa làm tròn
    public MacroAmounts Add(MacroAmounts other) =>
        new(Kcal + other.Kcal, Carb + other.Carb, Fat + other.Fat, Protein + other.Protein);

    public static MacroAmounts Of(FoodSnapshot snapshot, decimal quantity)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        // @BR-f05b-thuc-don-chi-tieu-015: không tính macro → góp 0
        if (snapshot.Nutrition is not { } n)
            return Zero;

        // @BR-f05b-thuc-don-chi-tieu-013: gram — số liệu trong 100g × lượng / 100
        // @BR-f05b-thuc-don-chi-tieu-014: quả/scoop/muỗng/thìa — số liệu 1 đơn vị × lượng
        return snapshot.Unit == FoodUnit.Gram
            ? new(n.Kcal * quantity / 100m, n.Carb * quantity / 100m, n.Fat * quantity / 100m, n.Protein * quantity / 100m)
            : new(n.Kcal * quantity, n.Carb * quantity, n.Fat * quantity, n.Protein * quantity);
    }

    public static MacroAmounts Sum(IEnumerable<MacroAmounts> amounts) => amounts.Aggregate(Zero, (total, a) => total.Add(a));
}
```

`backend/src/Coaching.Domain/Plans/MealItem.cs` — thêm sau `Quantity`:

```csharp
    /// <summary>@BR-f05b-thuc-don-chi-tieu-013 @BR-f05b-thuc-don-chi-tieu-014 @BR-f05b-thuc-don-chi-tieu-015: số liệu của món, chưa làm tròn.</summary>
    public MacroAmounts Amounts => MacroAmounts.Of(Snapshot, Quantity.Value);
```

`backend/src/Coaching.Domain/Plans/Meal.cs` — thêm sau `Items`:

```csharp
    /// <summary>@BR-f05b-thuc-don-chi-tieu-016: tổng bữa luôn tính lại từ các món (không có chỗ sửa tay).</summary>
    public MacroAmounts Totals => MacroAmounts.Sum(_items.Select(i => i.Amounts));
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — thêm sau `Meals`:

```csharp
    /// <summary>@BR-f05b-thuc-don-chi-tieu-017: tổng ngày = mọi món của mọi bữa (thực đơn dùng chung mọi ngày — BR-f05b-thuc-don-chi-tieu-001).</summary>
    public MacroAmounts MenuTotals => MacroAmounts.Sum(_meals.Select(m => m.Totals));
```

(`Amounts`, `Totals`, `MenuTotals` là property chỉ có getter, không backing field → EF không map, không cần sửa cấu hình.)

- [ ] **Step 4: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: PASS — `MacroAmountsTests` 6 test + mọi test Plans đã có, build 0 warning.

- [ ] **Step 5: Viết integration test — `GET`/`PUT` trả số liệu, tổng bữa, tổng ngày chưa làm tròn; `totals` gửi lên bị bỏ qua**

`backend/tests/Coaching.Api.IntegrationTests/Plans/MenuTotalsApiTests.cs`:

```csharp
using System.Net.Http.Json;
using Coaching.Application.Plans;
using static Coaching.Api.IntegrationTests.Plans.PhaseMenuRequests;
using static Coaching.Api.IntegrationTests.Plans.PhaseSessionRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class MenuTotalsApiTests(ApiFactory factory)
{
    // @BR-f05b-thuc-don-chi-tieu-013 @BR-f05b-thuc-don-chi-tieu-014 @BR-f05b-thuc-don-chi-tieu-015 @BR-f05b-thuc-don-chi-tieu-016
    // @BR-f05b-thuc-don-chi-tieu-017 @ADR-f05b-thuc-don-chi-tieu-004: per (bản chụp), amounts của món, totals của bữa và ngày
    [Fact]
    public async Task BR013_BR017_Amounts_and_totals_follow_the_spec_examples()
    {
        var admin = await factory.AdminClientAsync();
        var chicken = await FoodAsync(admin, "Ức gà", "Protein", "Gram", 165m, 0m, 3.6m, 23m);
        var rice = await FoodAsync(admin, "Cơm trắng", "Carb", "Gram", 130m, 28.2m, 0.3m, 2.7m);
        var egg = await FoodAsync(admin, "Trứng gà", "Protein", "Piece", 72m, 0.4m, 4.8m, 6.3m);
        var whey = await FoodAsync(admin, "Whey", "Protein", "Scoop", 92m, 0m, 0m, 23m);
        var salt = await FoodAsync(admin, "Muối hồng", "Other", "Gram", null, null, null, null);

        var saved = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin),
            Meal("Bữa sáng", null, null, Item(egg.Id, 2), Item(whey.Id, 1.5m)),
            Meal("Bữa trưa", null, null, Item(chicken.Id, 200), Item(rice.Id, 250), Item(salt.Id, 2)));
        var read = await PhaseRequests.GetAsync(admin, saved.Id);

        foreach (var menu in new[] { saved.Menu, read.Menu })
        {
            var breakfast = menu.Meals[0];
            Assert.Equal(new MacroDto(144m, 0.8m, 9.6m, 12.6m), breakfast.Items[0].Amounts);
            Assert.Equal(138m, breakfast.Items[1].Amounts.Kcal);
            Assert.Equal(new MacroDto(282m, 0.8m, 9.6m, 47.1m), breakfast.Totals);

            var lunch = menu.Meals[1];
            Assert.Equal(46m, lunch.Items[0].Amounts.Protein);
            Assert.Equal(325m, lunch.Items[1].Amounts.Kcal);
            Assert.Equal((null as MacroDto, MacroDto.Zero), (lunch.Items[2].Per, lunch.Items[2].Amounts));
            Assert.Equal(new MacroDto(655m, 70.5m, 7.95m, 52.75m), lunch.Totals);

            Assert.Equal(new MacroDto(937m, 71.3m, 17.55m, 99.85m), menu.Totals);
        }
    }

    // @BR-f05b-thuc-don-chi-tieu-018: DTO trả số chưa làm tròn (0,04 × 3 = 0,12) — làm tròn là việc của web
    [Fact]
    public async Task BR018_Totals_are_returned_unrounded()
    {
        var admin = await factory.AdminClientAsync();
        var oil = await FoodAsync(admin, "Dầu", "Fat", "Gram", 0.36m, 0m, 0.04m, 0m);

        var saved = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin),
            Meal("Bữa phụ", null, null, Item(oil.Id, 100), Item(oil.Id, 100), Item(oil.Id, 100)));

        Assert.All(saved.Menu.Meals[0].Items, i => Assert.Equal(0.04m, i.Amounts.Fat));
        Assert.Equal(0.12m, saved.Menu.Meals[0].Totals.Fat);
        Assert.Equal(0.12m, saved.Menu.Totals.Fat);
    }

    // @BR-f05b-thuc-don-chi-tieu-016 @ADR-f05b-thuc-don-chi-tieu-004: tổng không phải dữ liệu nhập — "totals"/"amounts" trong thân PUT bị bỏ qua
    [Fact]
    public async Task BR016_Totals_sent_by_the_client_are_ignored()
    {
        var admin = await factory.AdminClientAsync();
        var rice = await FoodAsync(admin, "Cơm trắng", "Carb", "Gram", 130m, 28.2m, 0.3m, 2.7m);
        var phase = await NewPhaseAsync(admin);

        var json = await PutAsync(admin, phase.Id, new
        {
            name = phase.Name, startDate = phase.StartDate, weeks = phase.Weeks, sessionsPerWeek = phase.SessionsPerWeek,
            version = phase.Version,
            meals = new[]
            {
                new
                {
                    name = "Bữa trưa",
                    totals = new { kcal = 9999, carb = 1, fat = 1, protein = 1 },
                    items = new[] { new { foodId = rice.Id, quantity = 500m, amounts = new { kcal = 1 } } },
                },
            },
        });

        Assert.Equal(650m, json.GetProperty("menu").GetProperty("meals")[0].GetProperty("totals").GetProperty("kcal").GetDecimal());
        Assert.Equal(650m, (await PhaseRequests.GetAsync(admin, phase.Id)).Menu.Totals.Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-017: thực đơn chưa có món → tổng ngày 0 mọi số
    [Fact]
    public async Task BR017_Menu_without_items_has_zero_day_totals()
    {
        var admin = await factory.AdminClientAsync();

        var saved = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa tối"));

        Assert.Equal(MacroDto.Zero, saved.Menu.Totals);
        Assert.Equal(MacroDto.Zero, saved.Menu.Meals[0].Totals);
    }
}
```

- [ ] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.MenuTotalsApiTests"`
Expected: FAIL — 3 test fail (`BR013_BR017_…`: `Assert.Equal() Failure: Expected MacroDto { Kcal = 144, … }, Actual MacroDto { Kcal = 0, … }`; `BR018_…`: `Expected 0.04, Actual 0`; `BR016_…`: `Expected 650, Actual 0`); `BR017_Menu_without_items_…` PASS.

- [ ] **Step 7: Application — `MenuMapping` điền số liệu và tổng**

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` — `MacroDto` thêm:

```csharp
    public static MacroDto From(MacroAmounts a) => new(a.Kcal, a.Carb, a.Fat, a.Protein);
```

`backend/src/Coaching.Application/Plans/MenuMapping.cs` — thay `ToMenu`, `ToMeal`, `ToItem`:

```csharp
    // @BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005 @BR-f05b-thuc-don-chi-tieu-017 @ADR-f05b-thuc-don-chi-tieu-004:
    // một thực đơn, bữa theo Position, tổng ngày chưa làm tròn
    public static MenuDto ToMenu(Phase p) => new(p.Meals.Select(ToMeal).ToList(), MacroDto.From(p.MenuTotals));

    // @BR-f05b-thuc-don-chi-tieu-016: tổng bữa tính lại từ món
    private static MealDto ToMeal(Meal m) => new(
        m.Id, m.Position, m.Name, Format(m.Time?.Start), Format(m.Time?.End), m.OriginalMealId, false, MacroDto.From(m.Totals),
        m.Items.Select(ToItem).ToList()); // @BR-f05b-thuc-don-chi-tieu-006: theo Position

    // @BR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-013 @BR-f05b-thuc-don-chi-tieu-014 @BR-f05b-thuc-don-chi-tieu-015:
    // per = số liệu bản chụp (null = không tính macro), amounts = số liệu của món theo lượng
    private static MealItemDto ToItem(MealItem i)
    {
        var s = i.Snapshot;
        var per = s.Nutrition is { } n ? new MacroDto(n.Kcal, n.Carb, n.Fat, n.Protein) : null;
        return new MealItemDto(i.Id, i.Position, i.FoodId, i.OriginalItemId, s.Name, s.Group.ToString(), s.Unit.ToString(),
            i.Quantity.Value, per, MacroDto.From(i.Amounts), false);
    }
```

(đổi tóm tắt đầu class thành "Task 1–3: tổng tính từ Domain; Task 4 thêm cờ khác gốc").

- [ ] **Step 8: Chạy lại — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: PASS — `MenuTotalsApiTests` 4 test + mọi test Plans (`NFR003_Phase_without_menu_rows_reads_an_empty_menu` vẫn `Totals = 0`), build 0 warning.

- [ ] **Step 9: Acceptance — `MenuText.Nutrient`; bind Rule BR-013…017 trong `PhaseMenuSteps`**

`backend/tests/Coaching.Acceptance/Support/MenuText.cs` — thêm (Task 3):

```csharp
    /// <summary>"Protein 22,5" / "Protein 46g" → ("Protein", 22.5 / 46); "130 kcal" → ("Kcal", 130).</summary>
    public static (string Field, decimal Value) Nutrient(string text)
    {
        var m = Regex.Match(text.Trim(), @"^(?:(?<v>[\d,]+) kcal|(?<f>Protein|Carb|Fat) (?<v>[\d,]+)g?)$");
        Assert.True(m.Success, $"Không đọc được số liệu \"{text}\".");
        return (m.Groups["f"].Success ? m.Groups["f"].Value : "Kcal", FoodApi.Number(m.Groups["v"].Value));
    }

    /// <summary>Giá trị của trường <paramref name="field"/> ("Kcal", "Carb", "Fat", "Protein") trong <paramref name="macro"/>.</summary>
    public static decimal Pick(Coaching.Application.Plans.MacroDto macro, string field) => field switch
    {
        "Kcal" => macro.Kcal,
        "Carb" => macro.Carb,
        "Fat" => macro.Fat,
        "Protein" => macro.Protein,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Không có trường số liệu này."),
    };
```

`backend/tests/Coaching.Acceptance/Steps/PhaseMenuSteps.cs` — thêm field + helper + binding:

```csharp
    private Coaching.Application.Plans.PhaseDetailDto? _viewed;

    /// <summary>Món giả "Món N kcal": nhóm Khác, 100 kcal / 0 Carb / 0 Fat / 0 Protein trong 100g, lượng N gram → đúng N kcal.</summary>
    private async Task<MealItemCommand> KcalItemAsync(int kcal) =>
        MenuApi.NewItem(await menus.EnsureFoodAsync($"Món {kcal} kcal", "Khác", "gram", 100m, 0m, 0m, 0m), kcal);

    // @BR-f05b-thuc-don-chi-tieu-013 @BR-f05b-thuc-don-chi-tieu-014: nhóm theo bảng mặc định; số liệu khác lấy từ bảng đó
    [Given("^thư viện có thực phẩm " + Q + " tính theo " + Q + @" với (.+?) (?:trong 100g|mỗi (?:" + MenuText.UnitPattern + "))$")]
    public Task LibraryHasNutrientPerBasis(string food, string unit, string nutrient)
    {
        var (field, value) = MenuText.Nutrient(nutrient);
        var group = MenuApi.Defaults.TryGetValue(food, out var d) ? d.Group : "Khác";
        return menus.EnsureFoodAsync(food, group, unit,
            kcal: field == "Kcal" ? value : null, carb: field == "Carb" ? value : null,
            fat: field == "Fat" ? value : null, protein: field == "Protein" ? value : null);
    }

    // @BR-f05b-thuc-don-chi-tieu-013 @BR-f05b-thuc-don-chi-tieu-014: "Protein 46g", "325 kcal", "Protein 12,6g", "138 kcal"
    [Then("^món " + Q + " có (.+)$")]
    public async Task ItemHasAmount(string food, string amount)
    {
        AssertSaved();
        var (field, value) = MenuText.Nutrient(amount);
        var item = (await phases.GetAsync(phases.Phase)).Menu.Meals.SelectMany(m => m.Items).First(i => i.Name == food);
        Assert.Equal(value, MenuText.Pick(item.Amounts, field));
    }

    // @BR-f05b-thuc-don-chi-tieu-015
    [Given("^thư viện có thực phẩm " + Q + " nhóm " + Q + " tính theo " + Q + " không tính macro$")]
    public async Task LibraryHasNoMacroFood(string food, string group, string unit)
    {
        var created = await foods.CreateOkAsync(food, group, unit);
        Assert.Null(created.Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-015 @BR-f05b-thuc-don-chi-tieu-016: bữa có một món đúng N kcal
    [Given("^học viên " + Q + " có phase nháp " + Q + " với bữa " + Q + @" có (?:tổng|một món) (\d+) kcal$")]
    public async Task DraftWithMealKcal(string student, string phase, string meal, int kcal) =>
        await menus.CreateDraftAsync(student, phase, MenuApi.NewMeal(meal, null, null, await KcalItemAsync(kcal)));

    // @BR-f05b-thuc-don-chi-tieu-016
    [Given("^học viên " + Q + " có phase nháp " + Q + " với bữa " + Q + @" gồm một món (\d+) kcal và một món (\d+) kcal$")]
    public async Task DraftWithTwoKcalItems(string student, string phase, string meal, int first, int second) =>
        await menus.CreateDraftAsync(student, phase,
            MenuApi.NewMeal(meal, null, null, await KcalItemAsync(first), await KcalItemAsync(second)));

    // @BR-f05b-thuc-don-chi-tieu-017: "Bữa 1" … "Bữa 3", mỗi bữa một món đúng số kcal
    [Given("^học viên " + Q + " có phase nháp " + Q + @" với ba bữa có tổng (\d+), (\d+) và (\d+) kcal$")]
    public async Task DraftWithThreeMeals(string student, string phase, int first, int second, int third)
    {
        var meals = new List<MealCommand>();
        foreach (var (kcal, i) in new[] { first, second, third }.Select((k, i) => (k, i)))
            meals.Add(MenuApi.NewMeal($"Bữa {i + 1}", null, null, await KcalItemAsync(kcal)));
        await menus.CreateDraftAsync(student, phase, [.. meals]);
    }

    // @BR-f05b-thuc-don-chi-tieu-016
    [When(@"^coach thêm một món (\d+) kcal vào bữa " + Q + "$")]
    public async Task AddKcalItem(int kcal, string meal) =>
        await menus.TryAddItemAsync(phases.Phase, meal, await KcalItemAsync(kcal));

    // @BR-f05b-thuc-don-chi-tieu-016
    [When(@"^coach bỏ món (\d+) kcal khỏi bữa " + Q + "$")]
    public Task RemoveKcalItem(int kcal, string meal) => menus.TryEditMealAsync(phases.Phase, meal,
        rows => rows.Where(r => r.Item.Name != $"Món {kcal} kcal").Select(r => r.Command));

    // @BR-f05b-thuc-don-chi-tieu-015 @BR-f05b-thuc-don-chi-tieu-016: tổng bữa đọc lại từ server (không sửa tay được)
    [Then("^bữa " + Q + @" (?:vẫn )?có tổng ([\d,]+) kcal$")]
    public async Task MealTotalIs(string meal, string kcal)
    {
        AssertSaved();
        Assert.Equal(FoodApi.Number(kcal), (await menus.MealAsync(phases.Phase, meal)).Totals.Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-017
    [When("coach xem thực đơn của phase đó")]
    public async Task ViewMenu() => _viewed = await phases.GetAsync(phases.Phase);

    // @BR-f05b-thuc-don-chi-tieu-017
    [Then(@"^tổng ngày của thực đơn là ([\d,]+) kcal$")]
    public void DayTotalKcal(string kcal) => Assert.Equal(FoodApi.Number(kcal), _viewed!.Menu.Totals.Kcal);

    // @BR-f05b-thuc-don-chi-tieu-017
    [Then(@"^tổng ngày của thực đơn là ([\d,]+) kcal, Carb ([\d,]+), Fat ([\d,]+), Protein ([\d,]+)$")]
    public void DayTotalAll(string kcal, string carb, string fat, string protein) =>
        Assert.Equal(
            new Coaching.Application.Plans.MacroDto(FoodApi.Number(kcal), FoodApi.Number(carb), FoodApi.Number(fat), FoodApi.Number(protein)),
            _viewed!.Menu.Totals);
```

Lưu ý regex: `^món "…" có (.+)$` không khớp `món không được …` (bắt buộc `"` sau "món "), cũng không khớp `món trong bữa "…" vẫn là …` (Task 2). `với bữa "Z" có (?:tổng|một món) N kcal$` khác `với bữa "Z"$` (Task 1) và `với bữa "Z" gồm …` (Task 2/3) vì đuôi neo `$`.

- [ ] **Step 10: Chạy acceptance — kỳ vọng PASS cho Task 1–3**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05b-thuc-don-chi-tieu-001|Category=BR-f05b-thuc-don-chi-tieu-002|Category=BR-f05b-thuc-don-chi-tieu-003|Category=BR-f05b-thuc-don-chi-tieu-004|Category=BR-f05b-thuc-don-chi-tieu-005|Category=BR-f05b-thuc-don-chi-tieu-006|Category=BR-f05b-thuc-don-chi-tieu-007|Category=BR-f05b-thuc-don-chi-tieu-008|Category=BR-f05b-thuc-don-chi-tieu-009|Category=BR-f05b-thuc-don-chi-tieu-010|Category=BR-f05b-thuc-don-chi-tieu-011|Category=BR-f05b-thuc-don-chi-tieu-012|Category=BR-f05b-thuc-don-chi-tieu-013|Category=BR-f05b-thuc-don-chi-tieu-014|Category=BR-f05b-thuc-don-chi-tieu-015|Category=BR-f05b-thuc-don-chi-tieu-016|Category=BR-f05b-thuc-don-chi-tieu-017)&Category!=web&Category!=manual"`
Expected: 38 scenario/example `Passed` (Task 1–2: 29; BR-013 ×2, BR-014 ×2, BR-015 ×1, BR-016 ×2, BR-017 ×2). 0 Failed, 0 Ambiguous.

- [ ] **Step 11: Viết test web cho số liệu và cách trình bày (cùng ví dụ với `MacroAmountsTests`)**

`frontend/projects/admin/src/app/plans/nutrition-math.spec.ts`:

```ts
import { describe, expect, it } from 'vitest';
import { ZERO_MACRO, dayTotals, formatMacro, itemAmounts, mealTotals } from './nutrition-math';
import { Macro, MealItemModel, MealModel } from './plan.models';

const chicken: MealItemModel = {
  foodId: 'f-chicken', name: 'Ức gà', group: 'Protein', unit: 'Gram', quantity: 200, per: { kcal: 165, carb: 0, fat: 3.6, protein: 23 },
};
const rice: MealItemModel = {
  foodId: 'f-rice', name: 'Cơm trắng', group: 'Carb', unit: 'Gram', quantity: 250, per: { kcal: 130, carb: 28.2, fat: 0.3, protein: 2.7 },
};
const egg: MealItemModel = {
  foodId: 'f-egg', name: 'Trứng gà', group: 'Protein', unit: 'Piece', quantity: 2, per: { kcal: 72, carb: 0.4, fat: 4.8, protein: 6.3 },
};
const whey: MealItemModel = { foodId: 'f-whey', name: 'Whey', group: 'Protein', unit: 'Scoop', quantity: 1.5, per: { kcal: 92, carb: 0, fat: 0, protein: 23 } };
const salt: MealItemModel = { foodId: 'f-salt', name: 'Muối hồng', group: 'Other', unit: 'Gram', quantity: 2, per: null };
const oil: MealItemModel = { foodId: 'f-oil', name: 'Dầu', group: 'Fat', unit: 'Gram', quantity: 100, per: { kcal: 0.36, carb: 0, fat: 0.04, protein: 0 } };

const meal = (name: string, ...items: MealItemModel[]): MealModel => ({ name, startTime: null, endTime: null, items });

function expectMacro(actual: Macro, expected: Macro): void {
  for (const key of ['kcal', 'carb', 'fat', 'protein'] as const) expect(actual[key]).toBeCloseTo(expected[key], 9);
}

// @BR-f05b-thuc-don-chi-tieu-013: gram — số liệu 100g × lượng / 100
describe('itemAmounts — gram', () => {
  it('Ức gà 200 g, Protein 23 → 46 g Protein', () => {
    expectMacro(itemAmounts(chicken), { kcal: 330, carb: 0, fat: 7.2, protein: 46 });
  });

  it('Cơm trắng 250 g, 130 kcal → 325 kcal', () => {
    expect(itemAmounts(rice).kcal).toBeCloseTo(325, 9);
  });
});

// @BR-f05b-thuc-don-chi-tieu-014: đơn vị đếm — số liệu 1 đơn vị × lượng
describe('itemAmounts — đơn vị đếm', () => {
  it('Trứng gà 2 quả, Protein 6,3 → 12,6', () => {
    expect(itemAmounts(egg).protein).toBeCloseTo(12.6, 9);
  });

  it('Whey 1,5 scoop, 92 kcal → 138 kcal', () => {
    expect(itemAmounts(whey).kcal).toBeCloseTo(138, 9);
  });
});

// @BR-f05b-thuc-don-chi-tieu-015: không tính macro → 0; lượng chưa nhập → 0
describe('itemAmounts — góp 0', () => {
  it('Muối hồng không tính macro', () => {
    expect(itemAmounts(salt)).toEqual(ZERO_MACRO);
  });

  it('lượng chưa nhập', () => {
    expect(itemAmounts({ ...chicken, quantity: null })).toEqual(ZERO_MACRO);
  });

  it('không đổi tổng bữa 650 kcal', () => {
    expect(mealTotals(meal('Bữa trưa', { ...rice, quantity: 500 }, salt)).kcal).toBeCloseTo(650, 9);
  });
});

// @BR-f05b-thuc-don-chi-tieu-016 @BR-f05b-thuc-don-chi-tieu-017: tổng bữa / tổng ngày tính lại từ món
describe('mealTotals / dayTotals', () => {
  it('tổng bữa = tổng các món', () => {
    expectMacro(mealTotals(meal('Bữa sáng', egg, whey)), { kcal: 282, carb: 0.8, fat: 9.6, protein: 47.1 });
  });

  it('bỏ món thì tổng tính lại', () => {
    expectMacro(mealTotals(meal('Bữa sáng', egg)), { kcal: 144, carb: 0.8, fat: 9.6, protein: 12.6 });
  });

  it('tổng ngày = mọi món của mọi bữa; thực đơn trống → 0', () => {
    expectMacro(dayTotals([meal('Bữa sáng', egg, whey), meal('Bữa trưa', chicken, rice, salt)]),
      { kcal: 937, carb: 71.3, fat: 17.55, protein: 99.85 });
    expect(dayTotals([])).toEqual(ZERO_MACRO);
    expect(dayTotals([meal('Bữa tối')])).toEqual(ZERO_MACRO);
  });
});

// @BR-f05b-thuc-don-chi-tieu-018: cộng số chưa làm tròn, chỉ làm tròn 1 chữ số khi trình bày, dấu phẩy
describe('formatMacro', () => {
  it('3 món × 0,04 Fat: mỗi món "0,0", tổng bữa 0,12 → "0,1"', () => {
    const snack = meal('Bữa phụ', oil, oil, oil);
    expect(snack.items.map((i) => formatMacro(itemAmounts(i).fat))).toEqual(['0,0', '0,0', '0,0']);
    expect(formatMacro(mealTotals(snack).fat)).toBe('0,1');
  });

  it.each([
    [46, '46,0'],
    [12.6, '12,6'],
    [0.12, '0,1'],
    [0.04, '0,0'],
    [2.65, '2,7'],
    [937, '937,0'],
  ])('%s → "%s"', (value, text) => {
    expect(formatMacro(value)).toBe(text);
  });
});
```

`frontend/projects/admin/src/app/plans/plan.models.spec.ts` — thêm `EMPTY_MENU` vào import từ `./plan.models`, thêm `menu: EMPTY_MENU,` vào fixture `detail` của `describe('toSaveBody')`, và thêm test:

```ts
  // NFR-f05b-thuc-don-chi-tieu-003 @ADR-f05b-thuc-don-chi-tieu-002: body F05a không gửi "meals" → server giữ nguyên thực đơn
  it('leaves the menu out of the PUT body until the menu editor sends it', () => {
    const detail: PhaseDetail = {
      id: 'p1', studentId: 's1', name: 'PPL', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 3,
      goal: null, scheduleNote: null, status: 'Draft', weekRanges: [], version: 'AAAAAAAAB9E=', sessions: [],
      menu: { meals: [{ id: 'm1', name: 'Bữa sáng', startTime: '07:00', endTime: '08:00', items: [] }], totals: EMPTY_MENU.totals },
    };

    expect('meals' in toSaveBody(detail)).toBe(false);
  });
```

`frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts` và `session-add.component.spec.ts` — thêm `EMPTY_MENU` vào import từ `./plan.models` và `menu: EMPTY_MENU,` vào fixture `PhaseDetail` (ngay sau `version: 'AAAAAAAAB9E=',` của dòng có `weekRanges: []` — KHÔNG sửa các dòng body PUT kỳ vọng cũng có `version: 'AAAAAAAAB9E=',`).

- [ ] **Step 12: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/{nutrition-math,plan.models}.spec.ts"`
Expected: FAIL — build error `TS2307: Cannot find module './nutrition-math'` và `TS2305: Module '"./plan.models"' has no exported member 'EMPTY_MENU'`.

- [ ] **Step 13: Web — model thực đơn + `nutrition-math.ts`**

`frontend/projects/admin/src/app/plans/plan.models.ts` — thêm import ở đầu file:

```ts
import { FoodGroup, FoodUnit } from '../foods/food.models';
```

thêm trước `/** GET /api/admin/phases/{id}. */`:

```ts
/** F05b — mã nhóm/đơn vị thực phẩm của F04 (không định nghĩa lại). */
export type FoodGroupCode = FoodGroup;
export type FoodUnitCode = FoodUnit;

/** kcal/Carb/Fat/Protein chưa làm tròn (@BR-f05b-thuc-don-chi-tieu-018 — làm tròn khi trình bày bằng formatMacro). */
export interface Macro {
  kcal: number;
  carb: number;
  fat: number;
  protein: number;
}

/**
 * Món = bản chụp thực phẩm lúc thêm (@BR-f05b-thuc-don-chi-tieu-010) + lượng. `per`: số liệu trên 100g (gram) / 1 đơn vị, null = không
 * tính macro. `quantity` null = coach chưa nhập (đổi món không tự tính được — Task 8). `amounts` do server trả, web tính lại bằng
 * itemAmounts khi đang sửa.
 */
export interface MealItemModel {
  id?: string;
  originalItemId?: string | null;
  foodId: string;
  name: string;
  group: FoodGroupCode;
  unit: FoodUnitCode;
  quantity: number | null;
  per: Macro | null;
  amounts?: Macro;
  differsFromOriginal?: boolean;
}

/** Bữa; giờ "HH:mm" hoặc null (@BR-f05b-thuc-don-chi-tieu-003). */
export interface MealModel {
  id?: string;
  originalMealId?: string | null;
  name: string;
  startTime: string | null;
  endTime: string | null;
  items: MealItemModel[];
  totals?: Macro;
  differsFromOriginal?: boolean;
}

/** @BR-f05b-thuc-don-chi-tieu-001: thực đơn duy nhất của phase; `totals` = tổng ngày. */
export interface MenuModel {
  meals: MealModel[];
  totals: Macro;
}

/** Thực đơn trống (phase mới, phase có trước F05b — NFR-f05b-thuc-don-chi-tieu-003). */
export const EMPTY_MENU: MenuModel = { meals: [], totals: { kcal: 0, carb: 0, fat: 0, protein: 0 } };
```

trong `interface PhaseDetail` thêm sau `version: string;`:

```ts
  /** @ADR-f05b-thuc-don-chi-tieu-002 (Task 4/5/6 thêm originalMenu, supplements, targets, checkInMetrics). */
  menu: MenuModel;
```

`frontend/projects/admin/src/app/plans/nutrition-math.ts`:

```ts
import { formatNutrition } from '../foods/nutrition-format';
import { Macro, MealItemModel, MealModel } from './plan.models';

/** @ADR-f05b-thuc-don-chi-tieu-004: cùng công thức với MacroAmounts (C#) — khoá bằng cùng ví dụ spec ở hai bên. */
export const ZERO_MACRO: Macro = Object.freeze({ kcal: 0, carb: 0, fat: 0, protein: 0 });

function add(a: Macro, b: Macro): Macro {
  return { kcal: a.kcal + b.kcal, carb: a.carb + b.carb, fat: a.fat + b.fat, protein: a.protein + b.protein };
}

/**
 * @BR-f05b-thuc-don-chi-tieu-013: gram — số liệu 100g × lượng / 100. @BR-f05b-thuc-don-chi-tieu-014: đơn vị đếm — số liệu 1 đơn vị × lượng.
 * @BR-f05b-thuc-don-chi-tieu-015: không tính macro (per null) hoặc chưa có lượng → 0. Không làm tròn.
 */
export function itemAmounts(item: Pick<MealItemModel, 'unit' | 'per' | 'quantity'>): Macro {
  const { per, quantity } = item;
  if (per === null || quantity === null) return { ...ZERO_MACRO };
  const of = (n: number) => (item.unit === 'Gram' ? (n * quantity) / 100 : n * quantity);
  return { kcal: of(per.kcal), carb: of(per.carb), fat: of(per.fat), protein: of(per.protein) };
}

/** @BR-f05b-thuc-don-chi-tieu-016: tổng bữa luôn tính lại từ các món. */
export function mealTotals(meal: MealModel): Macro {
  return meal.items.reduce((total, item) => add(total, itemAmounts(item)), { ...ZERO_MACRO });
}

/** @BR-f05b-thuc-don-chi-tieu-017: tổng ngày = mọi món của mọi bữa. */
export function dayTotals(meals: MealModel[]): Macro {
  return meals.reduce((total, meal) => add(total, mealTotals(meal)), { ...ZERO_MACRO });
}

/** @BR-f05b-thuc-don-chi-tieu-018: 1 chữ số thập phân (nửa lên), dấu phẩy, luôn có ",0": 46 → "46,0", 0.12 → "0,1". */
export function formatMacro(n: number): string {
  return formatNutrition(n);
}
```

- [ ] **Step 14: Chạy lại — kỳ vọng PASS**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/**/*.spec.ts"`
Expected: PASS — `nutrition-math.spec.ts` 17 test, `plan.models.spec.ts` (thêm 1 test), mọi spec `plans/` của F05a (fixture có `menu`), build không lỗi type.

- [ ] **Step 15: Verify tổng**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"` rồi `cd frontend && npm run test:ci`
Expected: backend build 0 warning; mọi test `Passed` trừ 58 scenario `@api` của `thuc-don-chi-tieu.feature` fail `No matching step definition found`: BR-023 ×2, BR-024 ×3, BR-025 ×2, BR-026 ×1 (Task 4); BR-028 ×3, BR-029 ×4, BR-030 ×2, BR-031 ×4, BR-032 ×2, BR-033 ×2, BR-034 ×1 (Task 5); BR-035 ×2, BR-036 ×4, BR-037 ×2, BR-038 ×2, BR-039 ×1, BR-040 ×3, BR-041 ×3, BR-042 ×2, BR-043 ×2, BR-044 ×1, BR-045 ×1, BR-046 ×2 (Task 6); BR-047 ×1, BR-048 ×2, BR-049 ×4 (Task 7). Frontend: `test:ci` xanh cả 3 project.

- [ ] **Step 16: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/MacroAmounts.cs backend/src/Coaching.Domain/Plans/MealItem.cs backend/src/Coaching.Domain/Plans/Meal.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/Plans/MenuMapping.cs backend/tests/Coaching.Domain.Tests/Plans/MacroAmountsTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/MenuTotalsApiTests.cs backend/tests/Coaching.Acceptance/Support/MenuText.cs backend/tests/Coaching.Acceptance/Steps/PhaseMenuSteps.cs frontend/projects/admin/src/app/plans/nutrition-math.ts frontend/projects/admin/src/app/plans/nutrition-math.spec.ts frontend/projects/admin/src/app/plans/plan.models.ts frontend/projects/admin/src/app/plans/plan.models.spec.ts frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts frontend/projects/admin/src/app/plans/session-add.component.spec.ts
git commit -m "$(cat <<'EOF'
feat(plans): item amounts, meal and day totals computed from snapshots, unrounded in the API and formatted on the web (BR-f05b-thuc-don-chi-tieu-013..018)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

### Task 4: Thực đơn gốc — chốt, khác gốc, về gốc (C# + `menu-diff.ts`)

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/{OriginalMeal,OriginalMealItem,MenuComparison}.cs`; `backend/src/Coaching.Infrastructure/Persistence/Configurations/{OriginalMealConfiguration,OriginalMealItemConfiguration}.cs`; `frontend/projects/admin/src/app/plans/menu-diff.ts`, `frontend/projects/admin/src/app/plans/menu-diff.spec.ts`.
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs`, `backend/src/Coaching.Application/Plans/{PhaseDtos,MenuMapping}.cs`, `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs`, `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs`, `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`, `frontend/projects/admin/src/app/plans/plan.models.ts`.
- Modify (thêm): `backend/src/Coaching.Domain/Plans/{Meal,MealItem}.cs` (`LinkOriginal`); `frontend/projects/admin/src/app/plans/{plan.models,phase-editor.component,session-add.component}.spec.ts` (fixture `PhaseDetail`).
- Test: `backend/tests/Coaching.Domain.Tests/Plans/{MenuComparisonTests,PhaseOriginalMenuTests}.cs`; `backend/tests/Coaching.Api.IntegrationTests/Plans/OriginalMenuApiTests.cs`; `backend/tests/Coaching.Acceptance/Steps/PhaseOriginalMenuSteps.cs`; extend `backend/tests/Coaching.Acceptance/Support/MenuApi.cs`.

**Interfaces:**
- Consumes: Task 2 `MealItem`, `FoodSnapshot`, `FoodQuantity`, `ReplaceMenu(meals, snapshotFor)` branch order; Task 3 `MacroAmounts`, `MenuMapping` totals; Task 1 `MealDto`, `MenuDto`.
- Produces:
  ```csharp
  public sealed class OriginalMeal : Entity<Guid> { int Position; string Name; MealTime? Time; IReadOnlyList<OriginalMealItem> Items; MacroAmounts Totals; }
  public sealed class OriginalMealItem : Entity<Guid> { int Position; Guid FoodId; FoodSnapshot Snapshot; FoodQuantity Quantity; MacroAmounts Amounts; }
  // Phase: IReadOnlyList<OriginalMeal> OriginalMeals; bool HasOriginalMenu => OriginalMeals.Count > 0
  //   DECISION (không có cột cờ riêng): chốt một thực đơn rỗng = chưa có gốc (originalMenu null). Writer ghi ở mục "Lệch/Giả định" của task.
  public void PinOriginalMenu(); // xoá bản gốc cũ, chép bữa/món hiện tại (bản chụp, lượng, thứ tự, giờ ăn), gán Meal.OriginalMealId / MealItem.OriginalItemId trỏ vào bản chép
  // ReplaceMenu branch (b): OriginalItemId trỏ món gốc thuộc bữa gốc đã ghép (MealDraft.OriginalMealId) và cùng FoodId → chép bản chụp gốc; OriginalMealId/OriginalItemId không khớp → coi như null (ADR-008)
  public static class MenuComparison {
    static MenuDiff Compare(IReadOnlyList<Meal> meals, IReadOnlyList<OriginalMeal> originals);
  }
  public sealed record MenuDiff(IReadOnlySet<Guid> DifferentMealIds, IReadOnlySet<Guid> DifferentItemIds, bool Identical);
  // SavePhaseCommand += bool? PinOriginalMenu (null/false = không chốt); handler: after ReplaceMenu → if true phase.PinOriginalMenu()
  // PhaseDetailDto += MenuDto? OriginalMenu (null = chưa chốt; DiffersFromOriginal false, OriginalMealId/OriginalItemId null)
  // MenuMapping.ToMenu(Phase p) now sets DiffersFromOriginal from MenuComparison; static MenuDto? ToOriginalMenu(Phase p)
  ```
  ```ts
  // plan.models.ts: PhaseDetail.originalMenu: MenuModel | null; SavePhaseBody.pinOriginalMenu?: boolean
  // menu-diff.ts — same algorithm as MenuComparison (ADR-007)
  export interface MenuDiffResult { mealDiffers: boolean[]; itemDiffers: boolean[][]; identical: boolean; }
  export function diffMenu(meals: MealModel[], original: MenuModel | null): MenuDiffResult; // original null → all false, identical false
  export function restoreOriginal(original: MenuModel): MealModel[]; // deep copy, mang originalMealId/originalItemId = id của bản gốc, bỏ id hiện tại
  ```
  Infra: `PhaseOriginalMeals`, `PhaseOriginalMealItems` (FK `FK_PhaseOriginalMealItems_Foods_FoodId` NO ACTION); `GetAsync` thêm `.Include(p => p.OriginalMeals).ThenInclude(m => m.Items)` (split query).

**Owns:** `@BR-f05b-thuc-don-chi-tieu-023`, `@BR-f05b-thuc-don-chi-tieu-024`, `@BR-f05b-thuc-don-chi-tieu-025`, `@BR-f05b-thuc-don-chi-tieu-026`, `@BR-f05b-thuc-don-chi-tieu-027` | `@ADR-f05b-thuc-don-chi-tieu-006`, `@ADR-f05b-thuc-don-chi-tieu-007`, `@ADR-f05b-thuc-don-chi-tieu-008`

**Lệch / Giả định (ghi rõ cho reviewer):**
- Chốt một thực đơn rỗng = chưa có gốc: không có cột cờ riêng, `HasOriginalMenu => _originalMeals.Count > 0`, DTO `originalMenu: null` (quyết định của skeleton).
- `Meal.cs` (Task 1) và `MealItem.cs` (Task 2) nhận thêm một hàm `internal LinkOriginal(Guid)` để `PinOriginalMenu` gán lineage (setter của `OriginalMealId`/`OriginalItemId` là private) — hai file này không có trong danh sách Modify của skeleton nhưng là chỗ duy nhất đặt được.
- `OriginalMeal`/`OriginalMealItem` lưu giờ ăn, bản chụp và lượng bằng **thuộc tính private** map từng cột (như `Food.Kcal…` của F04, ADR-f04-thu-vien-thuc-pham-004) và dựng `Time`/`Snapshot`/`Quantity`/`Amounts` khi đọc — không phụ thuộc cách Task 1/2 map `MealTime`/`FoodSnapshot` (complex type hay cột rời).
- `OriginalMealItem.Position`/`OriginalMeal.Position` chép từ bữa/món lúc chốt (1..n).
- Lineage gửi lên được làm sạch ở đầu `ReplaceMenu` (`LinkToOriginal`): mỗi bữa gốc chỉ ghép với bữa đầu tiên trỏ tới nó; mỗi món gốc chỉ được nhận bởi món đầu tiên trỏ tới nó trong bữa đã ghép; còn lại → null (ADR-008 "toàn vẹn lineage do Domain giữ").
- `OriginalItemId` hợp lệ được **giữ** kể cả khi `foodId` khác món gốc (đổi món sau khi chốt — để `MenuComparison` bước (1) đánh dấu "đổi"); bản chụp chỉ chép từ món gốc khi cùng `FoodId` (nhánh b).
- `MenuDiff.Identical` = có gốc, không cờ nào, và thực đơn giống bản gốc về số bữa, thứ tự bữa, tên bữa, giờ ăn, số món, thứ tự món, thực phẩm và lượng (bữa gốc bị xoá → `Identical = false`, không có cờ — OQ-22 (a)). Web dùng để tắt nút "Về thực đơn gốc".
- `MenuMapping.cs` được viết lại **trọn file** ở Step 7 (gồm phần Task 1–3: `ToDrafts`/`TryParseTime`, bữa, món, `Per`, `Amounts`, `Totals`) để thêm cờ khác gốc và `ToOriginalMenu`; chữ ký public `ToMenu(Phase)` giữ nguyên.
- Hook nhánh (b) trong `Phase.ReplaceMenu` của Task 2: giả định Task 2 kiểm từng dòng món giống `SessionExercise.Check` của F05a — một lời gọi `MealItem.Check(item, rows, claimedItems, snapshotFor)` cho từng `item` (`MealItemDraft`) trong vòng `foreach (var draft in meals)` (đã kiểm khớp Task 2 Step 3). Task 4 chỉ đổi đối số `snapshotFor` của lời gọi đó thành `foodId => OriginalSnapshotFor(item) ?? snapshotFor(foodId)`: nhánh (a) (giữ bản chụp dòng cũ cùng thực phẩm) vẫn chạy trước vì nó không gọi `snapshotFor`.

Ghi chú bind step (regex neo `^…$`; Task 1 bind `học viên "…" có phase nháp "…" với thực đơn N bữa`; Task 2 bind `coach đổi món "A" sang "B"` (When, không "đã") và `coach thêm <q> <unit> "F" vào bữa "Z"` — không khớp `coach thêm lại …` vì sau `thêm` là chữ "lại" chứ không phải lượng + đơn vị + ngoặc kép; Task 3 bind `coach bỏ món 150 kcal khỏi bữa "…"` — không có ngoặc kép nên không khớp regex bỏ món của task này):

| Step trong living doc | Binding |
|---|---|
| `học viên "…" có phase nháp "…" với thực đơn 5 bữa` | Task 1 `PhaseMenuSteps` |
| `học viên "…" có phase nháp "…" đã chốt thực đơn gốc có món "F" <q> gram[ trong bữa "Z"]` | **mới** `PhaseOriginalMenuSteps.PinnedWith` |
| `học viên "…" có phase nháp "…" chưa chốt thực đơn gốc[, với món "F" <q> gram trong bữa "Z"]` | **mới** `NotPinned` (Task 7 BR-049 dùng lại biến thể ", với món …") |
| `coach chốt thực đơn hiện tại làm thực đơn gốc của phase đó` / `coach chốt lại thực đơn gốc của phase đó` | **mới** `Pin` |
| `coach đã đổi món "A" sang "B"[ <q> gram]` / `coach đổi món "A" về lại "B" <q> gram` | **mới** `SwappedBefore` / `SwapBack` |
| `coach lưu phase với "A" đã đổi sang "B" và "C" mới thêm vào bữa "Z"` | **mới** `SwapAndAdd` |
| `coach đổi lượng "F" thành <q> gram` | **mới** `ChangeQuantity` |
| `coach [đã ]bỏ món "F" khỏi bữa "Z"` / `coach đã bỏ món "F" khỏi thực đơn của phase đó` | **mới** `Drop` (Task 7 BR-049 dùng lại) |
| `coach thêm lại <q> gram "F" vào bữa "Z"` | **mới** `AddBack` |
| `coach lưu phase với nhiều món đã đổi và món mới thêm` | **mới** `ChangeMany` |
| `thực đơn gốc của phase "…" là đúng N bữa đó với các món và lượng lúc chốt` / `… có món "B" <q> gram và không còn món "A"` | **mới** `OriginalIsMenu` / `OriginalHas` |
| `món "A"[ và món "B"…] được đánh dấu khác gốc` / `món "F" trong bữa "Z" không được đánh dấu khác gốc` | **mới** `ItemsMarked` / `ItemNotMarked` |
| `bữa "Z" [không ]được đánh dấu khác gốc` / `không món và bữa nào của thực đơn được đánh dấu khác gốc` | **mới** `MealMark` / `NothingMarked` |

- [ ] **Step 1: Viết Domain test cho chốt gốc, nhánh (b) và lineage**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseOriginalMenuTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseOriginalMenuTests
{
    private static readonly Guid UcGa = Guid.NewGuid();
    private static readonly Guid CaTrang = Guid.NewGuid();
    private static readonly Guid ComTrang = Guid.NewGuid();
    private static readonly Guid HanhNhan = Guid.NewGuid();

    // Thư viện giả của từng test (xUnit tạo instance mới mỗi test): sửa/ẩn thực phẩm = đổi/xoá khỏi từ điển
    private readonly Dictionary<Guid, FoodSnapshot> _library = new()
    {
        [UcGa] = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(120m, 0m, 2.6m, 22.5m)),
        [CaTrang] = new("Cá trắng", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(90m, 0m, 1m, 19.6m)),
        [ComTrang] = new("Cơm trắng", FoodGroup.Carb, FoodUnit.Gram, new FoodNutrition(130m, 28.7m, 0.3m, 2.7m)),
        [HanhNhan] = new("Hạnh nhân", FoodGroup.Fat, FoodUnit.Gram, new FoodNutrition(579m, 21.6m, 49.9m, 21.2m)),
    };

    private static Phase NewPhase() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));

    private static MealItemDraft Item(Guid food, decimal quantity, Guid? id = null, Guid? originalItemId = null) =>
        new(id, originalItemId, food, quantity);

    private static MealDraft Meal(string name, params MealItemDraft[] items) => new(null, null, name, null, null, items);

    private void Save(Phase phase, IEnumerable<MealDraft> meals) => phase.ReplaceMenu(meals.ToList(), _library.GetValueOrDefault);

    /// <summary>Thực đơn hiện tại thành bản nháp giữ Id + lineage (như web gửi lại khi "Lưu nháp").</summary>
    private static List<MealDraft> Current(Phase phase) => phase.Meals
        .Select(m => new MealDraft(m.Id, m.OriginalMealId, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new MealItemDraft(i.Id, i.OriginalItemId, i.FoodId, i.Quantity.Value)).ToList()))
        .ToList();

    /// <summary>"Về thực đơn gốc" như web: chép bản gốc, bỏ Id hiện tại, mang lineage của bản gốc.</summary>
    private static List<MealDraft> Restore(Phase phase) => phase.OriginalMeals
        .Select(m => new MealDraft(null, m.Id, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new MealItemDraft(null, i.Id, i.FoodId, i.Quantity.Value)).ToList()))
        .ToList();

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    private Phase PinnedPhase()
    {
        var phase = NewPhase();
        Save(phase, [
            new MealDraft(null, null, "Bữa sáng", new TimeOnly(7, 0), new TimeOnly(8, 0), [Item(HanhNhan, 20)]),
            Meal("Bữa trưa", Item(UcGa, 200), Item(ComTrang, 250)),
        ]);
        phase.PinOriginalMenu();
        return phase;
    }

    // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: bản gốc = đúng bữa, giờ ăn, món, lượng, thứ tự, bản chụp lúc chốt
    [Fact]
    public void BR023_Pin_copies_meals_times_items_quantities_order_and_snapshots()
    {
        var phase = PinnedPhase();

        Assert.True(phase.HasOriginalMenu);
        var originals = phase.OriginalMeals;
        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa" }, originals.Select(m => m.Name));
        Assert.Equal(new[] { 1, 2 }, originals.Select(m => m.Position));
        Assert.Equal(new MealTime(new TimeOnly(7, 0), new TimeOnly(8, 0)), originals[0].Time);
        Assert.Null(originals[1].Time);
        Assert.Equal(new[] { (UcGa, 200m, 1), (ComTrang, 250m, 2) },
            originals[1].Items.Select(i => (i.FoodId, i.Quantity.Value, i.Position)));
        Assert.Equal(_library[UcGa], originals[1].Items[0].Snapshot);
        Assert.Equal(45m, originals[1].Items[0].Amounts.Protein); // 22,5 × 200 / 100
    }

    // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: chốt gán lineage của bữa/món hiện tại vào bản chép
    [Fact]
    public void BR023_Pin_links_current_meals_and_items_to_the_copy()
    {
        var phase = PinnedPhase();

        foreach (var (meal, original) in phase.Meals.Zip(phase.OriginalMeals))
        {
            Assert.Equal(original.Id, meal.OriginalMealId);
            Assert.Equal(original.Items.Select(i => (Guid?)i.Id), meal.Items.Select(i => i.OriginalItemId));
        }
    }

    // @BR-f05b-thuc-don-chi-tieu-023: chốt lại thay bản cũ (Ức gà 200 → Cá trắng 230)
    [Fact]
    public void BR023_Pinning_again_replaces_the_previous_original()
    {
        var phase = PinnedPhase();
        var oldIds = phase.OriginalMeals.Select(m => m.Id).ToList();
        Save(phase, Current(phase).Select(m => m with
        {
            Items = m.Items.Select(i => i.FoodId == UcGa ? i with { FoodId = CaTrang, Quantity = 230 } : i).ToList(),
        }));

        phase.PinOriginalMenu();

        var lunch = phase.OriginalMeals[1];
        Assert.Equal(new[] { (CaTrang, 230m), (ComTrang, 250m) }, lunch.Items.Select(i => (i.FoodId, i.Quantity.Value)));
        Assert.DoesNotContain(phase.OriginalMeals.SelectMany(m => m.Items), i => i.FoodId == UcGa);
        Assert.Empty(phase.OriginalMeals.Select(m => m.Id).Intersect(oldIds));
    }

    // Lệch/Giả định của Task 4: chốt thực đơn rỗng = chưa có gốc
    [Fact]
    public void BR023_Pinning_an_empty_menu_leaves_no_original()
    {
        var phase = PinnedPhase();
        Save(phase, []);

        phase.PinOriginalMenu();

        Assert.False(phase.HasOriginalMenu);
        Assert.Empty(phase.OriginalMeals);
    }

    // @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-008: về gốc dùng bản chụp lúc chốt dù thư viện đã sửa số liệu
    // hoặc ẩn thực phẩm (nhánh b của ADR-f05b-thuc-don-chi-tieu-003)
    [Fact]
    public void BR027_Restore_keeps_the_pinned_snapshot_after_library_edit_or_hide()
    {
        var phase = PinnedPhase();
        var pinned = _library[UcGa];
        _library[UcGa] = pinned with { Nutrition = new FoodNutrition(124m, 0m, 2.6m, 23m) };
        _library.Remove(HanhNhan); // ẩn trong thư viện
        Save(phase, [Meal("Bữa khuya", Item(ComTrang, 100))]);

        Save(phase, Restore(phase));

        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa" }, phase.Meals.Select(m => m.Name));
        Assert.Equal(new MealTime(new TimeOnly(7, 0), new TimeOnly(8, 0)), phase.Meals[0].Time);
        Assert.Equal(pinned, phase.Meals[1].Items[0].Snapshot);
        Assert.Equal("Hạnh nhân", phase.Meals[0].Items[0].Snapshot.Name);
        var diff = MenuComparison.Compare(phase.Meals, phase.OriginalMeals);
        Assert.True(diff.Identical);
    }

    // @ADR-f05b-thuc-don-chi-tieu-008: lineage lạ hoặc thuộc bữa gốc khác coi như null → nhánh (c) thư viện
    [Fact]
    public void ADR008_Unknown_or_foreign_lineage_is_dropped_and_falls_back_to_the_library()
    {
        var phase = PinnedPhase();
        var breakfast = phase.OriginalMeals[0];
        var lunchItem = phase.OriginalMeals[1].Items[0]; // Ức gà của Bữa trưa gốc
        _library.Remove(UcGa);

        // món gốc thuộc bữa gốc khác → không được chép bản chụp gốc → thư viện không có → từ chối, phase giữ nguyên
        var foreign = new MealDraft(null, breakfast.Id, "Bữa sáng", null, null, [Item(UcGa, 200, originalItemId: lunchItem.Id)]);
        Assert.Equal("plan.food_unavailable", ErrorOf(() => Save(phase, [foreign])));
        Assert.Equal(2, phase.Meals.Count);

        // Id lạ → null; bữa gốc lạ → null
        Save(phase, [new MealDraft(null, Guid.NewGuid(), "Bữa sáng", null, null, [Item(ComTrang, 100, originalItemId: Guid.NewGuid())])]);
        Assert.Null(phase.Meals[0].OriginalMealId);
        Assert.Null(phase.Meals[0].Items[0].OriginalItemId);
    }

    // @ADR-f05b-thuc-don-chi-tieu-008: một bữa gốc chỉ ghép với một bữa, một món gốc chỉ được một món nhận
    [Fact]
    public void ADR008_Each_original_is_claimed_once()
    {
        var phase = PinnedPhase();
        var lunch = Current(phase)[1];
        var first = lunch.Items[0];

        Save(phase, [lunch with { Items = [first, first with { Id = null }] }, lunch with { Id = null, Items = [] }]);

        Assert.Equal(lunch.OriginalMealId, phase.Meals[0].OriginalMealId);
        Assert.Null(phase.Meals[1].OriginalMealId);
        Assert.Equal(new Guid?[] { first.OriginalItemId, null }, phase.Meals[0].Items.Select(i => i.OriginalItemId));
    }

    // @ADR-f05b-thuc-don-chi-tieu-003 @ADR-f05b-thuc-don-chi-tieu-008: đổi món giữ Id + lineage, chụp lại từ thư viện
    [Fact]
    public void ADR008_Swap_keeps_id_and_lineage()
    {
        var phase = PinnedPhase();
        var before = phase.Meals[1].Items[0];

        Save(phase, Current(phase).Select(m => m with
        {
            Items = m.Items.Select(i => i.FoodId == UcGa ? i with { FoodId = CaTrang } : i).ToList(),
        }));

        var after = phase.Meals[1].Items[0];
        Assert.Equal((before.Id, before.OriginalItemId, "Cá trắng"), (after.Id, after.OriginalItemId, after.Snapshot.Name));
    }
}
```

`backend/tests/Coaching.Domain.Tests/Plans/MenuComparisonTests.cs` (cùng bộ ví dụ với `menu-diff.spec.ts` ở Step 9):
```csharp
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class MenuComparisonTests
{
    private static readonly Guid UcGa = Guid.NewGuid();
    private static readonly Guid CaTrang = Guid.NewGuid();
    private static readonly Guid ComTrang = Guid.NewGuid();
    private static readonly Guid HanhNhan = Guid.NewGuid();
    private static readonly Guid Chuoi = Guid.NewGuid();

    private static readonly Dictionary<Guid, FoodSnapshot> Library = new()
    {
        [UcGa] = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(120m, 0m, 2.6m, 22.5m)),
        [CaTrang] = new("Cá trắng", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(90m, 0m, 1m, 19.6m)),
        [ComTrang] = new("Cơm trắng", FoodGroup.Carb, FoodUnit.Gram, new FoodNutrition(130m, 28.7m, 0.3m, 2.7m)),
        [HanhNhan] = new("Hạnh nhân", FoodGroup.Fat, FoodUnit.Gram, new FoodNutrition(579m, 21.6m, 49.9m, 21.2m)),
        [Chuoi] = new("Chuối (bỏ vỏ)", FoodGroup.Fruit, FoodUnit.Gram, new FoodNutrition(89m, 22.8m, 0.3m, 1.1m)),
    };

    private static MealItemDraft Item(Guid food, decimal quantity) => new(null, null, food, quantity);

    private static void Save(Phase phase, IEnumerable<MealDraft> meals) =>
        phase.ReplaceMenu(meals.ToList(), Library.GetValueOrDefault);

    private static List<MealDraft> Current(Phase phase) => phase.Meals
        .Select(m => new MealDraft(m.Id, m.OriginalMealId, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new MealItemDraft(i.Id, i.OriginalItemId, i.FoodId, i.Quantity.Value)).ToList()))
        .ToList();

    /// <summary>Đổi các dòng món của bữa <paramref name="meal"/> bằng <paramref name="change"/> rồi lưu.</summary>
    private static void Edit(Phase phase, string meal, Func<List<MealItemDraft>, IEnumerable<MealItemDraft>> change) =>
        Save(phase, Current(phase).Select(m => m.Name == meal ? m with { Items = change(m.Items.ToList()).ToList() } : m));

    /// <summary>Bữa sáng: Hạnh nhân 20 · Bữa trưa: Ức gà 200, Cơm trắng 250.</summary>
    private static Phase Menu(bool pin)
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));
        Save(phase, [
            new MealDraft(null, null, "Bữa sáng", null, null, [Item(HanhNhan, 20)]),
            new MealDraft(null, null, "Bữa trưa", null, null, [Item(UcGa, 200), Item(ComTrang, 250)]),
        ]);
        if (pin)
            phase.PinOriginalMenu();
        return phase;
    }

    private static MenuDiff Diff(Phase phase) => MenuComparison.Compare(phase.Meals, phase.OriginalMeals);

    private static Guid ItemId(Phase phase, string meal, Guid food) =>
        phase.Meals.Single(m => m.Name == meal).Items.First(i => i.FoodId == food).Id;

    private static Guid MealId(Phase phase, string meal) => phase.Meals.Single(m => m.Name == meal).Id;

    // @BR-f05b-thuc-don-chi-tieu-026: chưa chốt gốc → không đánh dấu gì, dù thực đơn đổi nhiều
    [Fact]
    public void BR026_Without_original_nothing_is_marked()
    {
        var phase = Menu(pin: false);
        Edit(phase, "Bữa trưa", items => [items[0] with { FoodId = CaTrang }, items[1] with { Quantity = 200 }, Item(Chuoi, 100)]);

        var diff = Diff(phase);

        Assert.Empty(diff.DifferentItemIds);
        Assert.Empty(diff.DifferentMealIds);
        Assert.False(diff.Identical);
    }

    // @BR-f05b-thuc-don-chi-tieu-023 @BR-f05b-thuc-don-chi-tieu-024: ngay sau khi chốt không đánh dấu gì
    [Fact]
    public void BR023_Right_after_pin_nothing_is_marked_and_menu_is_identical()
    {
        var diff = Diff(Menu(pin: true));

        Assert.Empty(diff.DifferentItemIds);
        Assert.Empty(diff.DifferentMealIds);
        Assert.True(diff.Identical);
    }

    // @BR-f05b-thuc-don-chi-tieu-024 @ADR-f05b-thuc-don-chi-tieu-007 (1)(3): đổi thực phẩm và món thêm được đánh dấu; bữa không đánh dấu
    [Fact]
    public void BR024_Swapped_and_added_items_are_marked()
    {
        var phase = Menu(pin: true);
        Edit(phase, "Bữa trưa", items => [items[0] with { FoodId = CaTrang }, items[1]]);
        Edit(phase, "Bữa sáng", items => [.. items, Item(Chuoi, 100)]);

        var diff = Diff(phase);

        Assert.Equal(
            new HashSet<Guid> { ItemId(phase, "Bữa trưa", CaTrang), ItemId(phase, "Bữa sáng", Chuoi) },
            diff.DifferentItemIds.ToHashSet());
        Assert.Empty(diff.DifferentMealIds);
        Assert.False(diff.Identical);
    }

    // @BR-f05b-thuc-don-chi-tieu-024: chỉ đổi lượng cũng đánh dấu
    [Fact]
    public void BR024_Changed_quantity_is_marked()
    {
        var phase = Menu(pin: true);
        Edit(phase, "Bữa trưa", items => [items[0], items[1] with { Quantity = 200 }]);

        Assert.Equal(new[] { ItemId(phase, "Bữa trưa", ComTrang) }, Diff(phase).DifferentItemIds);
    }

    // @BR-f05b-thuc-don-chi-tieu-024: đổi về lại như gốc → hết đánh dấu
    [Fact]
    public void BR024_Swapped_back_is_no_longer_marked()
    {
        var phase = Menu(pin: true);
        Edit(phase, "Bữa trưa", items => [items[0] with { FoodId = CaTrang }, items[1]]);
        Edit(phase, "Bữa trưa", items => [items[0] with { FoodId = UcGa, Quantity = 200 }, items[1]]);

        var diff = Diff(phase);

        Assert.Empty(diff.DifferentItemIds);
        Assert.True(diff.Identical);
    }

    // @BR-f05b-thuc-don-chi-tieu-025 @ADR-f05b-thuc-don-chi-tieu-007 (4): bỏ món → bữa chứa nó được đánh dấu
    [Fact]
    public void BR025_Dropped_item_marks_its_meal()
    {
        var phase = Menu(pin: true);
        Edit(phase, "Bữa sáng", _ => []);

        var diff = Diff(phase);

        Assert.Equal(new[] { MealId(phase, "Bữa sáng") }, diff.DifferentMealIds);
        Assert.Empty(diff.DifferentItemIds);
    }

    // @BR-f05b-thuc-don-chi-tieu-025 @ADR-f05b-thuc-don-chi-tieu-007 (2): thêm lại như gốc (Hạnh nhân 20) → bữa hết đánh dấu
    [Fact]
    public void BR025_Adding_back_like_the_original_clears_the_meal_mark()
    {
        var phase = Menu(pin: true);
        Edit(phase, "Bữa sáng", _ => []);
        Edit(phase, "Bữa sáng", _ => [Item(HanhNhan, 20)]);

        var diff = Diff(phase);

        Assert.Empty(diff.DifferentMealIds);
        Assert.Empty(diff.DifferentItemIds);
    }

    // OQ-14: bữa thêm sau khi chốt → mọi món của bữa là món thêm; bản thân bữa không đánh dấu
    [Fact]
    public void BR024_Items_of_a_meal_added_after_pin_are_marked()
    {
        var phase = Menu(pin: true);
        Save(phase, [.. Current(phase), new MealDraft(null, null, "Bữa khuya", null, null, [Item(Chuoi, 100), Item(HanhNhan, 10)])]);

        var diff = Diff(phase);

        Assert.Equal(phase.Meals.Single(m => m.Name == "Bữa khuya").Items.Select(i => i.Id).ToHashSet(),
            diff.DifferentItemIds.ToHashSet());
        Assert.Empty(diff.DifferentMealIds);
    }

    // OQ-22 (a): xoá cả một bữa sau khi chốt → không có cờ nào nhưng thực đơn không còn giống gốc
    [Fact]
    public void BR027_Dropping_a_whole_meal_has_no_mark_but_is_not_identical()
    {
        var phase = Menu(pin: true);
        Save(phase, Current(phase).Where(m => m.Name != "Bữa sáng"));

        var diff = Diff(phase);

        Assert.Empty(diff.DifferentMealIds);
        Assert.Empty(diff.DifferentItemIds);
        Assert.False(diff.Identical);
    }

    // Lệch/Giả định của Task 4: Identical tính cả tên bữa và thứ tự món
    [Fact]
    public void BR027_Renamed_meal_or_reordered_items_are_not_identical()
    {
        var renamed = Menu(pin: true);
        Save(renamed, Current(renamed).Select(m => m.Name == "Bữa sáng" ? m with { Name = "Ăn sáng" } : m));
        var reordered = Menu(pin: true);
        Edit(reordered, "Bữa trưa", items => [items[1], items[0]]);

        Assert.False(Diff(renamed).Identical);
        Assert.False(Diff(reordered).Identical);
        Assert.Empty(Diff(reordered).DifferentItemIds);
    }
}
```

- [ ] **Step 2: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: build FAIL — `error CS1061: 'Phase' does not contain a definition for 'PinOriginalMenu'` và `error CS0103: The name 'MenuComparison' does not exist in the current context`.

- [ ] **Step 3: Viết `OriginalMeal`, `OriginalMealItem`, `MenuComparison`, chốt gốc và nhánh (b) trong `Phase`**

`backend/src/Coaching.Domain/Plans/OriginalMealItem.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>
/// Món của thực đơn gốc (bảng PhaseOriginalMealItems). @ADR-f05b-thuc-don-chi-tieu-001: bản sao bất biến lúc chốt, không hành vi.
/// @BR-f05b-thuc-don-chi-tieu-027: giữ bản chụp số liệu lúc chốt để "về gốc" dùng lại. Cột lưu bằng thuộc tính private (như Food của F04),
/// ngoài aggregate chỉ thấy <see cref="Snapshot"/>, <see cref="Quantity"/>, <see cref="Amounts"/>.
/// </summary>
public sealed class OriginalMealItem : Entity<Guid>
{
    public int Position { get; private set; }

    public Guid FoodId { get; private set; }

    private string Name { get; set; } = default!;

    private FoodGroup FoodGroup { get; set; }

    private FoodUnit Unit { get; set; }

    private decimal? Kcal { get; set; }

    private decimal? Carb { get; set; }

    private decimal? Fat { get; set; }

    private decimal? Protein { get; set; }

    private decimal QuantityValue { get; set; }

    public FoodSnapshot Snapshot => new(Name, FoodGroup, Unit,
        Kcal is { } kcal ? new FoodNutrition(kcal, Carb!.Value, Fat!.Value, Protein!.Value) : null);

    public FoodQuantity Quantity => FoodQuantity.Create(Unit, QuantityValue);

    public MacroAmounts Amounts => MacroAmounts.Of(Snapshot, QuantityValue);

    private OriginalMealItem() { }

    private OriginalMealItem(Guid id) : base(id) { }

    // @BR-f05b-thuc-don-chi-tieu-023: chép đúng thực phẩm, bản chụp, lượng, vị trí của món lúc chốt
    internal static OriginalMealItem CopyOf(MealItem item) => new(Guid.CreateVersion7())
    {
        Position = item.Position,
        FoodId = item.FoodId,
        Name = item.Snapshot.Name,
        FoodGroup = item.Snapshot.Group,
        Unit = item.Snapshot.Unit,
        Kcal = item.Snapshot.Nutrition?.Kcal,
        Carb = item.Snapshot.Nutrition?.Carb,
        Fat = item.Snapshot.Nutrition?.Fat,
        Protein = item.Snapshot.Nutrition?.Protein,
        QuantityValue = item.Quantity.Value,
    };
}
```

`backend/src/Coaching.Domain/Plans/OriginalMeal.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Bữa của thực đơn gốc (bảng PhaseOriginalMeals). @ADR-f05b-thuc-don-chi-tieu-001 @ADR-f05b-thuc-don-chi-tieu-006: bản chép bất biến
/// của một bữa lúc chốt; không lineage. Giờ ăn lưu 2 cột private, đọc qua <see cref="Time"/>.
/// </summary>
public sealed class OriginalMeal : Entity<Guid>
{
    private readonly List<OriginalMealItem> _items = [];

    public int Position { get; private set; }

    public string Name { get; private set; } = default!;

    private TimeOnly? StartTime { get; set; }

    private TimeOnly? EndTime { get; set; }

    public MealTime? Time => StartTime is { } start ? new MealTime(start, EndTime) : null;

    public IReadOnlyList<OriginalMealItem> Items => _items.OrderBy(i => i.Position).ToList();

    public MacroAmounts Totals => Items.Aggregate(MacroAmounts.Zero, (sum, item) => sum.Add(item.Amounts));

    private OriginalMeal() { }

    private OriginalMeal(Guid id) : base(id) { }

    // @BR-f05b-thuc-don-chi-tieu-023: chép tên, giờ ăn, vị trí và mọi món (theo thứ tự) của bữa lúc chốt
    internal static OriginalMeal CopyOf(Meal meal)
    {
        var copy = new OriginalMeal(Guid.CreateVersion7())
        {
            Position = meal.Position,
            Name = meal.Name,
            StartTime = meal.Time?.Start,
            EndTime = meal.Time?.End,
        };
        copy._items.AddRange(meal.Items.Select(OriginalMealItem.CopyOf));
        return copy;
    }
}
```

`backend/src/Coaching.Domain/Plans/MenuComparison.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>Kết quả so thực đơn với thực đơn gốc: Id bữa/món đánh dấu khác gốc; <see cref="Identical"/> = giống hệt bản gốc.</summary>
public sealed record MenuDiff(IReadOnlySet<Guid> DifferentMealIds, IReadOnlySet<Guid> DifferentItemIds, bool Identical)
{
    public static MenuDiff None { get; } = new(new HashSet<Guid>(), new HashSet<Guid>(), false);
}

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-007: đánh dấu khác gốc tính lúc đọc, không lưu. Cùng thuật toán với web (menu-diff.ts).
/// </summary>
public static class MenuComparison
{
    public static MenuDiff Compare(IReadOnlyList<Meal> meals, IReadOnlyList<OriginalMeal> originals)
    {
        ArgumentNullException.ThrowIfNull(meals);
        ArgumentNullException.ThrowIfNull(originals);

        // @BR-f05b-thuc-don-chi-tieu-026: chưa có thực đơn gốc → không đánh dấu gì
        if (originals.Count == 0)
            return MenuDiff.None;

        var byId = originals.ToDictionary(m => m.Id);
        var matched = new HashSet<Guid>();
        var differentMeals = new HashSet<Guid>();
        var differentItems = new HashSet<Guid>();

        foreach (var meal in meals)
        {
            var original = meal.OriginalMealId is { } id && byId.TryGetValue(id, out var found) && matched.Add(id) ? found : null;
            if (original is null)
            {
                // OQ-14 @BR-f05b-thuc-don-chi-tieu-024: bữa không ghép được với bữa gốc → mọi món là món thêm
                differentItems.UnionWith(meal.Items.Select(i => i.Id));
                continue;
            }

            var unclaimed = original.Items.ToList();
            var rest = new List<MealItem>();
            foreach (var item in meal.Items)
            {
                // (1) @BR-f05b-thuc-don-chi-tieu-024: món mang lineage nhận món gốc đó — đổi thực phẩm hoặc đổi lượng → đánh dấu
                var claimed = item.OriginalItemId is { } originalItemId
                    ? unclaimed.FirstOrDefault(u => u.Id == originalItemId)
                    : null;
                if (claimed is null)
                {
                    rest.Add(item);
                    continue;
                }
                unclaimed.Remove(claimed);
                if (!SameAs(item, claimed))
                    differentItems.Add(item.Id);
            }

            foreach (var item in rest)
            {
                // (2) @BR-f05b-thuc-don-chi-tieu-025: thêm lại như gốc (cùng thực phẩm + lượng) → nhận món gốc chưa ai nhận, không đánh dấu
                var twin = unclaimed.FirstOrDefault(u => SameAs(item, u));
                if (twin is null)
                    differentItems.Add(item.Id); // (3) món thêm
                else
                    unclaimed.Remove(twin);
            }

            // (4) @BR-f05b-thuc-don-chi-tieu-025: bữa còn món gốc chưa được nhận = có món bị bỏ
            if (unclaimed.Count > 0)
                differentMeals.Add(meal.Id);
        }

        // OQ-22 (a): xoá cả bữa không có cờ, nhưng thực đơn không còn giống gốc (nút "Về thực đơn gốc" vẫn bật)
        var identical = differentMeals.Count == 0 && differentItems.Count == 0 && SameContent(meals, originals);
        return new MenuDiff(differentMeals, differentItems, identical);
    }

    private static bool SameAs(MealItem item, OriginalMealItem original) =>
        item.FoodId == original.FoodId && item.Quantity.Value == original.Quantity.Value;

    // @BR-f05b-thuc-don-chi-tieu-027: giống hệt = cùng bữa (thứ tự, tên, giờ ăn) và cùng món (thứ tự, thực phẩm, lượng)
    private static bool SameContent(IReadOnlyList<Meal> meals, IReadOnlyList<OriginalMeal> originals)
    {
        var ordered = originals.OrderBy(m => m.Position).ToList();
        if (meals.Count != ordered.Count)
            return false;
        for (var i = 0; i < meals.Count; i++)
        {
            var (meal, original) = (meals[i], ordered[i]);
            var (items, originalItems) = (meal.Items, original.Items);
            if (meal.Name != original.Name || meal.Time != original.Time || items.Count != originalItems.Count)
                return false;
            for (var k = 0; k < items.Count; k++)
                if (!SameAs(items[k], originalItems[k]))
                    return false;
        }
        return true;
    }
}
```

`backend/src/Coaching.Domain/Plans/Meal.cs` (Task 1) — thêm vào class:
```csharp
    /// <summary>@ADR-f05b-thuc-don-chi-tieu-006: chốt gốc trỏ bữa hiện tại vào bản chép của chính nó.</summary>
    internal void LinkOriginal(Guid originalMealId) => OriginalMealId = originalMealId;
```

`backend/src/Coaching.Domain/Plans/MealItem.cs` (Task 2) — thêm vào class:
```csharp
    /// <summary>@ADR-f05b-thuc-don-chi-tieu-006: chốt gốc trỏ món hiện tại vào bản chép của chính nó.</summary>
    internal void LinkOriginal(Guid originalItemId) => OriginalItemId = originalItemId;
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — (1) thêm field + thuộc tính cạnh `_meals` (Task 1):
```csharp
    private readonly List<OriginalMeal> _originalMeals = [];

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-001: thực đơn gốc đã chốt, theo Position; rỗng = chưa chốt.</summary>
    public IReadOnlyList<OriginalMeal> OriginalMeals => _originalMeals.OrderBy(m => m.Position).ToList();

    // @BR-f05b-thuc-don-chi-tieu-026: không cột cờ riêng — chốt thực đơn rỗng = chưa có gốc (Lệch/Giả định Task 4)
    public bool HasOriginalMenu => _originalMeals.Count > 0;
```

(2) thêm các method sau `ReplaceMenu`:
```csharp
    /// <summary>
    /// @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: chốt thực đơn hiện tại làm thực đơn gốc — xoá bản gốc cũ (FK cascade),
    /// chép bữa/món (bản chụp, lượng, thứ tự, giờ ăn) và trỏ lineage của bữa/món hiện tại vào bản chép.
    /// </summary>
    public void PinOriginalMenu()
    {
        var meals = Meals;
        var copies = meals.Select(OriginalMeal.CopyOf).ToList();
        _originalMeals.Clear();
        _originalMeals.AddRange(copies);
        foreach (var (meal, copy) in meals.Zip(copies))
        {
            meal.LinkOriginal(copy.Id);
            foreach (var (item, original) in meal.Items.Zip(copy.Items))
                item.LinkOriginal(original.Id);
        }
    }

    /// <summary>
    /// @ADR-f05b-thuc-don-chi-tieu-008: lineage client gửi chỉ được nhận khi trỏ đúng bữa gốc của phase (mỗi bữa gốc một bữa) và món gốc
    /// thuộc chính bữa gốc đã ghép (mỗi món gốc một món); còn lại coi như null.
    /// </summary>
    private IReadOnlyList<MealDraft> LinkToOriginal(IReadOnlyList<MealDraft> meals)
    {
        var originals = _originalMeals.ToDictionary(m => m.Id);
        var matched = new HashSet<Guid>();
        var linked = new List<MealDraft>(meals.Count);
        foreach (var meal in meals)
        {
            var original = meal.OriginalMealId is { } id && originals.TryGetValue(id, out var found) && matched.Add(id) ? found : null;
            var originalItems = original?.Items.Select(i => i.Id).ToHashSet() ?? new HashSet<Guid>();
            var claimed = new HashSet<Guid>();
            var items = (meal.Items ?? []).Select(item => item with
            {
                OriginalItemId = item.OriginalItemId is { } itemId && originalItems.Contains(itemId) && claimed.Add(itemId)
                    ? itemId
                    : null,
            }).ToList();
            linked.Add(meal with { OriginalMealId = original?.Id, Items = items });
        }
        return linked;
    }

    /// <summary>
    /// @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-003 nhánh (b): dòng mang lineage món gốc cùng thực phẩm → bản chụp lúc chốt
    /// (kể cả khi thư viện đã sửa số liệu hoặc ẩn thực phẩm). Lineage đã được <see cref="LinkToOriginal"/> làm sạch.
    /// </summary>
    private FoodSnapshot? OriginalSnapshotFor(MealItemDraft row) =>
        row.OriginalItemId is { } id
        && _originalMeals.SelectMany(m => m.Items).FirstOrDefault(i => i.Id == id) is { } original
        && original.FoodId == row.FoodId
            ? original.Snapshot
            : null;
```

(3) trong `ReplaceMenu(IReadOnlyList<MealDraft> meals, Func<Guid, FoodSnapshot?> snapshotFor)` (Task 2) — câu lệnh đầu tiên sau các `ArgumentNullException.ThrowIfNull(...)`:
```csharp
        // @ADR-f05b-thuc-don-chi-tieu-008: làm sạch lineage trước khi kiểm/ghi
        meals = LinkToOriginal(meals);
```
và ở lời gọi kiểm từng dòng món, thay đối số `snapshotFor` bằng bộ chọn nhánh (b) → (c) (nhánh (a) chạy trong `MealItem.Check` trước khi gọi hàm này):
```csharp
                // trước (Task 2):  .Select(item => MealItem.Check(item, rows, claimedItems, snapshotFor))
                // @ADR-f05b-thuc-don-chi-tieu-003: (b) bản chụp món gốc → (c) thư viện
                .Select(item => MealItem.Check(item, rows, claimedItems, foodId => OriginalSnapshotFor(item) ?? snapshotFor(foodId)))
```

- [ ] **Step 4: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: PASS — 18 test mới (`PhaseOriginalMenuTests` 8, `MenuComparisonTests` 10) cùng mọi test Plans của F05a và Task 1–3; build 0 warning.

- [ ] **Step 5: Viết integration test chốt gốc / cờ khác gốc / về gốc qua API**

`backend/tests/Coaching.Api.IntegrationTests/Plans/OriginalMenuApiTests.cs` (body PUT dựng tại chỗ vì cần `originalMealId`/`originalItemId`, không có trong `PhaseMenuRequests.Meal/Item` của Task 1):
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Application.Foods;
using Coaching.Application.Plans;
using static Coaching.Api.IntegrationTests.Plans.SessionExerciseRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class OriginalMenuApiTests(ApiFactory factory)
{
    private static string Name(string label) => FoodRequests.UniqueName(label);

    private static Task<FoodDetailDto> FoodAsync(HttpClient admin, string label, string group, decimal kcal, decimal carb,
        decimal fat, decimal protein) =>
        FoodRequests.CreateAsync(admin, Name(label), group, "Gram",
            c => c with { Kcal = kcal, Carb = carb, Fat = fat, Protein = protein });

    private static object NewItem(Guid foodId, decimal quantity) => new { foodId, quantity };

    private static object NewMeal(string name, params object[] items) => new { name, items };

    private static object KeepItem(MealItemDto i) =>
        new { id = i.Id, originalItemId = i.OriginalItemId, foodId = i.FoodId, quantity = i.Quantity };

    private static object KeepMeal(MealDto m, IEnumerable<object>? items = null) => new
    {
        id = m.Id, originalMealId = m.OriginalMealId, name = m.Name, startTime = m.StartTime, endTime = m.EndTime,
        items = items ?? m.Items.Select(KeepItem),
    };

    /// <summary>"Về thực đơn gốc" như web (restoreOriginal): không Id hiện tại, mang lineage = Id bản gốc.</summary>
    private static IEnumerable<object> Restore(MenuDto original) => original.Meals.Select(m => (object)new
    {
        originalMealId = m.Id, name = m.Name, startTime = m.StartTime, endTime = m.EndTime,
        items = m.Items.Select(i => new { originalItemId = i.Id, foodId = i.FoodId, quantity = i.Quantity }),
    });

    private static Task<HttpResponseMessage> PutAsync(HttpClient admin, PhaseDetailDto phase, IEnumerable<object>? meals,
        bool? pin = null) =>
        admin.PutAsJsonAsync($"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name, startDate = phase.StartDate, weeks = phase.Weeks, sessionsPerWeek = phase.SessionsPerWeek,
            goal = phase.Goal, scheduleNote = phase.ScheduleNote, version = phase.Version, meals, pinOriginalMenu = pin,
        });

    private static async Task<PhaseDetailDto> PutOkAsync(HttpClient admin, PhaseDetailDto phase, IEnumerable<object>? meals,
        bool? pin = null)
    {
        var response = await PutAsync(admin, phase, meals, pin);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    private sealed record Foods(FoodDetailDto UcGa, FoodDetailDto CaTrang, FoodDetailDto ComTrang, FoodDetailDto HanhNhan,
        FoodDetailDto Chuoi);

    private static async Task<Foods> FoodsAsync(HttpClient admin) => new(
        await FoodAsync(admin, "Ức gà", "Protein", 120m, 0m, 2.6m, 22.5m),
        await FoodAsync(admin, "Cá trắng", "Protein", 90m, 0m, 1m, 19.6m),
        await FoodAsync(admin, "Cơm trắng", "Carb", 130m, 28.7m, 0.3m, 2.7m),
        await FoodAsync(admin, "Hạnh nhân", "Fat", 579m, 21.6m, 49.9m, 21.2m),
        await FoodAsync(admin, "Chuối (bỏ vỏ)", "Fruit", 89m, 22.8m, 0.3m, 1.1m));

    /// <summary>Phase mới: Bữa sáng 07:00–08:00 (Hạnh nhân 20) · Bữa trưa (Ức gà 200, Cơm trắng 250), đã chốt gốc.</summary>
    private static async Task<PhaseDetailDto> PinnedAsync(HttpClient admin, Foods f) =>
        await PutOkAsync(admin, await NewPhaseAsync(admin), [
            new { name = "Bữa sáng", startTime = "07:00", endTime = "08:00", items = new[] { NewItem(f.HanhNhan.Id, 20) } },
            NewMeal("Bữa trưa", NewItem(f.UcGa.Id, 200), NewItem(f.ComTrang.Id, 250)),
        ], pin: true);

    private static IEnumerable<MealItemDto> Items(MenuDto menu) => menu.Meals.SelectMany(m => m.Items);

    // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: PUT pinOriginalMenu → originalMenu đúng bữa/giờ/món/lượng/thứ tự,
    // lineage trỏ vào bản chép, không đánh dấu gì
    [Fact]
    public async Task BR023_Pin_returns_the_original_menu_and_marks_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);

        var saved = await PinnedAsync(admin, f);

        var original = Assert.IsType<MenuDto>(saved.OriginalMenu);
        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa" }, original.Meals.Select(m => m.Name));
        Assert.Equal(("07:00", "08:00"), (original.Meals[0].StartTime, original.Meals[0].EndTime));
        Assert.Equal(new[] { (f.UcGa.Id, 200m, 1), (f.ComTrang.Id, 250m, 2) },
            original.Meals[1].Items.Select(i => (i.FoodId, i.Quantity, i.Position)));
        Assert.Equal(original.Meals.Select(m => (Guid?)m.Id), saved.Menu.Meals.Select(m => m.OriginalMealId));
        Assert.Equal(Items(original).Select(i => (Guid?)i.Id), Items(saved.Menu).Select(i => i.OriginalItemId));
        Assert.All(original.Meals, m => Assert.Null(m.OriginalMealId));
        Assert.All(Items(original), i => Assert.Null(i.OriginalItemId));
        Assert.DoesNotContain(saved.Menu.Meals, m => m.DiffersFromOriginal);
        Assert.DoesNotContain(Items(saved.Menu), i => i.DiffersFromOriginal);
        Assert.Equal(saved.Menu.Totals, original.Totals);
    }

    // @BR-f05b-thuc-don-chi-tieu-023: lưu không cờ giữ bản gốc; chốt lại thay bản cũ (Ức gà 200 → Cá trắng 230), dòng gốc cũ bị xoá
    [Fact]
    public async Task BR023_Save_without_pin_keeps_the_original_and_pinning_again_replaces_it()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var pinned = await PinnedAsync(admin, f);
        var swapped = pinned.Menu.Meals.Select(m => KeepMeal(m, m.Items.Select(i => i.FoodId == f.UcGa.Id
            ? new { id = i.Id, originalItemId = i.OriginalItemId, foodId = f.CaTrang.Id, quantity = 230m }
            : KeepItem(i))));

        var kept = await PutOkAsync(admin, pinned, swapped);
        Assert.Contains(Items(kept.OriginalMenu!), i => i.FoodId == f.UcGa.Id && i.Quantity == 200);
        Assert.True(Items(kept.Menu).Single(i => i.FoodId == f.CaTrang.Id).DiffersFromOriginal);

        var repinned = await PutOkAsync(admin, kept, null, pin: true);
        Assert.Equal(new[] { (f.CaTrang.Id, 230m), (f.ComTrang.Id, 250m) },
            repinned.OriginalMenu!.Meals[1].Items.Select(i => (i.FoodId, i.Quantity)));
        Assert.DoesNotContain(Items(repinned.OriginalMenu), i => i.FoodId == f.UcGa.Id);
        Assert.DoesNotContain(Items(repinned.Menu), i => i.DiffersFromOriginal);
        Assert.Equal(3, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhaseOriginalMealItems] i JOIN [PhaseOriginalMeals] m ON m.[Id] = i.[OriginalMealId] WHERE m.[PhaseId] = {pinned.Id}"));
    }

    // @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025 @ADR-f05b-thuc-don-chi-tieu-007: cờ do server tính khi GET/PUT
    [Fact]
    public async Task BR024_BR025_Server_marks_changed_added_and_dropped()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var pinned = await PinnedAsync(admin, f);
        var (breakfast, lunch) = (pinned.Menu.Meals[0], pinned.Menu.Meals[1]);

        var saved = await PutOkAsync(admin, pinned, [
            KeepMeal(breakfast, []),
            KeepMeal(lunch, lunch.Items.Select(i => i.FoodId == f.ComTrang.Id
                ? new { id = i.Id, originalItemId = i.OriginalItemId, foodId = i.FoodId, quantity = 200m }
                : KeepItem(i))),
            NewMeal("Bữa khuya", NewItem(f.Chuoi.Id, 100)),
        ]);

        var reopened = await PhaseRequests.GetAsync(admin, saved.Id);
        Assert.Equal(new[] { true, false, false }, reopened.Menu.Meals.Select(m => m.DiffersFromOriginal));
        Assert.Equal(new[] { (f.UcGa.Id, false), (f.ComTrang.Id, true), (f.Chuoi.Id, true) },
            Items(reopened.Menu).Select(i => (i.FoodId, i.DiffersFromOriginal)));
    }

    // @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-003 nhánh (b): về gốc sau khi thư viện sửa Protein và ẩn thực phẩm →
    // món dùng bản chụp lúc chốt, hết đánh dấu
    [Fact]
    public async Task BR027_Restore_uses_the_pinned_snapshot_after_library_edit_and_hide()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var pinned = await PinnedAsync(admin, f);
        var changed = await PutOkAsync(admin, pinned, [NewMeal("Bữa khuya", NewItem(f.CaTrang.Id, 230))]);
        var edited = await FoodRequests.UpdateAsync(admin, await FoodRequests.GetAsync(admin, f.UcGa.Id),
            c => c with { Kcal = 124m, Protein = 23m });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{f.UcGa.Id}/hide", null)).StatusCode);

        var restored = await PutOkAsync(admin, changed, Restore(changed.OriginalMenu!));

        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa" }, restored.Menu.Meals.Select(m => m.Name));
        var ucGa = Items(restored.Menu).Single(i => i.FoodId == f.UcGa.Id);
        Assert.Equal((f.UcGa.Name, 22.5m, 200m), (ucGa.Name, ucGa.Per!.Protein, ucGa.Quantity));
        Assert.DoesNotContain(restored.Menu.Meals, m => m.DiffersFromOriginal);
        Assert.DoesNotContain(Items(restored.Menu), i => i.DiffersFromOriginal);
    }

    // @ADR-f05b-thuc-don-chi-tieu-008: lineage lạ / thuộc bữa gốc khác coi như null → thực phẩm ẩn bị từ chối, phase giữ nguyên
    [Fact]
    public async Task ADR008_Foreign_lineage_falls_back_to_the_library()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var pinned = await PinnedAsync(admin, f);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{f.UcGa.Id}/hide", null)).StatusCode);
        var lunchUcGa = pinned.OriginalMenu!.Meals[1].Items[0];

        var foreign = new
        {
            originalMealId = pinned.OriginalMenu.Meals[0].Id, name = "Bữa sáng",
            items = new[] { new { originalItemId = lunchUcGa.Id, foodId = f.UcGa.Id, quantity = 200m } },
        };
        await PhaseRequests.AssertProblemAsync(await PutAsync(admin, pinned, [foreign]), HttpStatusCode.BadRequest,
            "plan.food_unavailable");

        var stray = new
        {
            originalMealId = Guid.NewGuid(), name = "Bữa sáng",
            items = new[] { new { originalItemId = Guid.NewGuid(), foodId = f.ComTrang.Id, quantity = 100m } },
        };
        var saved = await PutOkAsync(admin, await PhaseRequests.GetAsync(admin, pinned.Id), [stray]);
        Assert.Null(saved.Menu.Meals[0].OriginalMealId);
        Assert.Null(saved.Menu.Meals[0].Items[0].OriginalItemId);
        Assert.True(saved.Menu.Meals[0].Items[0].DiffersFromOriginal);
    }

    // @BR-f05b-thuc-don-chi-tieu-026 NFR-f05b-thuc-don-chi-tieu-003: phase chưa chốt → originalMenu null, không đánh dấu
    [Fact]
    public async Task BR026_Phase_without_original_has_null_original_and_no_marks()
    {
        var admin = await factory.AdminClientAsync();
        var f = await FoodsAsync(admin);
        var phase = await NewPhaseAsync(admin);
        Assert.Null(phase.OriginalMenu);

        var saved = await PutOkAsync(admin, phase, [NewMeal("Bữa trưa", NewItem(f.UcGa.Id, 200), NewItem(f.Chuoi.Id, 100))]);

        Assert.Null(saved.OriginalMenu);
        Assert.DoesNotContain(Items(saved.Menu), i => i.DiffersFromOriginal);
        Assert.DoesNotContain(saved.Menu.Meals, m => m.DiffersFromOriginal);
    }
}
```

- [ ] **Step 6: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.OriginalMenuApiTests"`
Expected: build FAIL — `error CS1061: 'PhaseDetailDto' does not contain a definition for 'OriginalMenu'`.

- [ ] **Step 7: Map bảng gốc (EF), cờ `pinOriginalMenu`, `OriginalMenu` trong DTO và cờ khác gốc trong `MenuMapping`**

`backend/src/Coaching.Infrastructure/Persistence/Configurations/OriginalMealConfiguration.cs`:
```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng PhaseOriginalMeals (Liquibase v0.8.0-0001). @ADR-f05b-thuc-don-chi-tieu-001: bản gốc là cặp bảng riêng, FK bóng PhaseId (quan hệ
/// ở PhaseConfiguration); giờ ăn là 2 cột time(0) map từ thuộc tính private.
/// </summary>
internal sealed class OriginalMealConfiguration : IEntityTypeConfiguration<OriginalMeal>
{
    public void Configure(EntityTypeBuilder<OriginalMeal> builder)
    {
        builder.ToTable("PhaseOriginalMeals");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Name).HasMaxLength(Meal.NameMaxLength).IsRequired();
        builder.Property<TimeOnly?>("StartTime").HasColumnType("time(0)");
        builder.Property<TimeOnly?>("EndTime").HasColumnType("time(0)");
        builder.Ignore(m => m.Time);
        builder.Ignore(m => m.Totals);

        builder.Property<Guid>("PhaseId");
        builder.HasIndex("PhaseId");

        builder.HasMany(m => m.Items).WithOne().HasForeignKey("OriginalMealId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(m => m.Items).UsePropertyAccessMode(PropertyAccessMode.Field); // field _items
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/OriginalMealItemConfiguration.cs`:
```csharp
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng PhaseOriginalMealItems (Liquibase v0.8.0-0001). @BR-f05b-thuc-don-chi-tieu-027: bản chụp lúc chốt là cột của chính dòng
/// (Name, FoodGroup, Unit, Kcal/Carb/Fat/Protein decimal(9,2) NULL, Quantity decimal(9,1)) — thuộc tính private như Food của F04.
/// FK FoodId → Foods NO ACTION (FK_PhaseOriginalMealItems_Foods_FoodId) do Liquibase tạo, EF không khai báo (như SessionExercises).
/// </summary>
internal sealed class OriginalMealItemConfiguration : IEntityTypeConfiguration<OriginalMealItem>
{
    private const int CodeMaxLength = 20;

    public void Configure(EntityTypeBuilder<OriginalMealItem> builder)
    {
        builder.ToTable("PhaseOriginalMealItems");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property<Guid>("OriginalMealId"); // FK bóng — quan hệ ở OriginalMealConfiguration
        builder.HasIndex("OriginalMealId");

        builder.Property<string>("Name").HasMaxLength(Food.NameMaxLength).IsRequired();
        builder.Property<FoodGroup>("FoodGroup").HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();
        builder.Property<FoodUnit>("Unit").HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();
        foreach (var column in new[] { "Kcal", "Carb", "Fat", "Protein" })
            builder.Property<decimal?>(column).HasPrecision(9, 2);
        builder.Property<decimal>("QuantityValue").HasColumnName("Quantity").HasPrecision(9, 1);

        builder.Ignore(i => i.Snapshot);
        builder.Ignore(i => i.Quantity);
        builder.Ignore(i => i.Amounts);
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` — thêm sau khai báo `Meals` (Task 1):
```csharp
        // @ADR-f05b-thuc-don-chi-tieu-001 @ADR-f05b-thuc-don-chi-tieu-006: thực đơn gốc xoá theo phase; chốt lại xoá bản cũ (orphan delete)
        builder.HasMany(p => p.OriginalMeals).WithOne().HasForeignKey("PhaseId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.OriginalMeals).UsePropertyAccessMode(PropertyAccessMode.Field); // field _originalMeals
        builder.Ignore(p => p.HasOriginalMenu);
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — trong `GetAsync`, thêm ngay trước `.AsSplitQuery()` (Task 1/2 đã có `.Include(p => p.Meals).ThenInclude(m => m.Items)`):
```csharp
            // @ADR-f05b-thuc-don-chi-tieu-013: bữa gốc → món gốc, truy vấn tách riêng
            .Include(p => p.OriginalMeals).ThenInclude(m => m.Items)
```

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` — (1) `SavePhaseCommand` thêm tham số ngay sau `Meals` (Task 1), cùng kiểu mặc định như các tham số F05b khác:
```csharp
    // @ADR-f05b-thuc-don-chi-tieu-006: true = chốt thực đơn (sau khi thay) làm thực đơn gốc; null/false = không chốt
    bool? PinOriginalMenu = null,
```
(2) trong `HandleAsync`, ngay sau khối thay thực đơn (`phase.ReplaceMenu(...)` của Task 1/2, ngoài `if (command.Meals is not null)`):
```csharp
        // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: chốt sau khi thay thực đơn — bản gốc là thực đơn của lần lưu này
        if (command.PinOriginalMenu == true)
            phase.PinOriginalMenu();
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` — `PhaseDetailDto` thêm tham số ngay sau `MenuDto Menu` (Task 1) và giá trị tương ứng trong `From`:
```csharp
    MenuDto Menu,
    MenuDto? OriginalMenu)   // @BR-f05b-thuc-don-chi-tieu-026 @BR-f05b-thuc-don-chi-tieu-027: null = chưa chốt
```
```csharp
        MenuMapping.ToMenu(p),
        MenuMapping.ToOriginalMenu(p));
```

`backend/src/Coaching.Application/Plans/MenuMapping.cs` — thay **trọn file** (giữ phần Task 1–3: `ToDrafts`/`TryParseTime` của Task 1 mà `SavePhaseHandler` gọi, bữa, món, `Per`, `Amounts`, `Totals` chưa làm tròn; thêm cờ khác gốc và bản gốc). Trước khi thay, đối chiếu file hiện có: mọi member `public`/`internal` của Task 1–3 phải còn (ngoài `ToMeal`/`ToItem` private được gộp vào `ToMenu`):
```csharp
using System.Globalization;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// Dựng DTO thực đơn. @ADR-f05b-thuc-don-chi-tieu-004: số liệu/tổng trả decimal chưa làm tròn (web làm tròn khi trình bày);
/// @ADR-f05b-thuc-don-chi-tieu-007: cờ khác gốc tính từ <see cref="MenuComparison"/>; bản gốc không cờ, không lineage.
/// </summary>
public static class MenuMapping
{
    private const string TimeFormat = "HH:mm";

    /// <summary>(Task 1, giữ nguyên) Thân PUT → bản nháp Domain. null = thân hỏng (phần tử null, giờ không phải "HH:mm") → 400 phase.menu_invalid.</summary>
    public static IReadOnlyList<MealDraft>? ToDrafts(IReadOnlyList<MealCommand?> meals)
    {
        var drafts = new List<MealDraft>(meals.Count);
        foreach (var meal in meals)
        {
            if (meal is null || meal.Items?.Any(i => i is null) == true)
                return null;
            if (!TryParseTime(meal.StartTime, out var start) || !TryParseTime(meal.EndTime, out var end))
                return null;
            drafts.Add(new MealDraft(meal.Id, meal.OriginalMealId, meal.Name, start, end,
                (meal.Items ?? []).Select(i => new MealItemDraft(i!.Id, i.OriginalItemId, i.FoodId, i.Quantity)).ToList()));
        }
        return drafts;
    }

    public static MenuDto ToMenu(Phase p)
    {
        // @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025 @BR-f05b-thuc-don-chi-tieu-026
        var diff = MenuComparison.Compare(p.Meals, p.OriginalMeals);
        var meals = p.Meals.Select(m => new MealDto(
            m.Id, m.Position, m.Name, Format(m.Time?.Start), Format(m.Time?.End), m.OriginalMealId,
            diff.DifferentMealIds.Contains(m.Id), ToMacro(m.Totals),
            m.Items.Select(i => new MealItemDto(
                i.Id, i.Position, i.FoodId, i.OriginalItemId, i.Snapshot.Name, i.Snapshot.Group.ToString(),
                i.Snapshot.Unit.ToString(), i.Quantity.Value, Per(i.Snapshot.Nutrition), ToMacro(i.Amounts),
                diff.DifferentItemIds.Contains(i.Id))).ToList())).ToList();
        return new MenuDto(meals, ToMacro(p.MenuTotals));
    }

    // @BR-f05b-thuc-don-chi-tieu-023 @BR-f05b-thuc-don-chi-tieu-027: bản gốc đã chốt (bản chụp lúc chốt); null = chưa chốt
    public static MenuDto? ToOriginalMenu(Phase p)
    {
        if (!p.HasOriginalMenu)
            return null;
        var originals = p.OriginalMeals;
        var meals = originals.Select(m => new MealDto(
            m.Id, m.Position, m.Name, Format(m.Time?.Start), Format(m.Time?.End), null, false, ToMacro(m.Totals),
            m.Items.Select(i => new MealItemDto(
                i.Id, i.Position, i.FoodId, null, i.Snapshot.Name, i.Snapshot.Group.ToString(), i.Snapshot.Unit.ToString(),
                i.Quantity.Value, Per(i.Snapshot.Nutrition), ToMacro(i.Amounts), false)).ToList())).ToList();
        return new MenuDto(meals, ToMacro(originals.Aggregate(MacroAmounts.Zero, (sum, m) => sum.Add(m.Totals))));
    }

    private static MacroDto ToMacro(MacroAmounts a) => new(a.Kcal, a.Carb, a.Fat, a.Protein);

    // @BR-f05b-thuc-don-chi-tieu-015: thực phẩm không tính macro → per null
    private static MacroDto? Per(FoodNutrition? n) => n is null ? null : new MacroDto(n.Kcal, n.Carb, n.Fat, n.Protein);

    private static string? Format(TimeOnly? time) => time?.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static bool TryParseTime(string? text, out TimeOnly? time)
    {
        time = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        if (!TimeOnly.TryParseExact(text.Trim(), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return false;
        time = parsed;
        return true;
    }
}
```

- [ ] **Step 8: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: PASS — 6 test `OriginalMenuApiTests` và mọi test Plans của F05a + Task 1–3 (`PhaseNutritionSchemaTests` vẫn xanh vì bảng gốc đã tạo ở Task 1); build 0 warning.

- [ ] **Step 9: Web — `menu-diff.ts` (cùng thuật toán + cùng ví dụ) và kiểu `originalMenu`/`pinOriginalMenu`**

`frontend/projects/admin/src/app/plans/menu-diff.spec.ts` (trước):
```ts
import { describe, expect, it } from 'vitest';
import { diffMenu, restoreOriginal } from './menu-diff';
import { MealItemModel, MealModel, MenuModel } from './plan.models';

const ZERO = { kcal: 0, carb: 0, fat: 0, protein: 0 };
const UC_GA = { kcal: 120, carb: 0, fat: 2.6, protein: 22.5 };

function item(id: string, foodId: string, quantity: number | null, originalItemId: string | null = null): MealItemModel {
  return { id, originalItemId, foodId, name: foodId, group: 'Protein', unit: 'Gram', quantity, per: foodId === 'uc-ga' ? UC_GA : null };
}

function meal(id: string, name: string, items: MealItemModel[], originalMealId: string | null = null): MealModel {
  return { id, originalMealId, name, startTime: null, endTime: null, items };
}

// Bản gốc: Bữa sáng (Hạnh nhân 20) · Bữa trưa (Ức gà 200, Cơm trắng 250) — cùng ví dụ MenuComparisonTests
const ORIGINAL: MenuModel = {
  meals: [
    { ...meal('ob', 'Bữa sáng', [item('oi1', 'hanh-nhan', 20)]), startTime: '07:00', endTime: '08:00' },
    meal('ol', 'Bữa trưa', [item('oi2', 'uc-ga', 200), item('oi3', 'com-trang', 250)]),
  ],
  totals: ZERO,
};

/** Thực đơn ngay sau khi chốt: Id riêng, lineage trỏ bản gốc. */
function pinned(): MealModel[] {
  return [
    { ...meal('b', 'Bữa sáng', [item('i1', 'hanh-nhan', 20, 'oi1')], 'ob'), startTime: '07:00', endTime: '08:00' },
    meal('l', 'Bữa trưa', [item('i2', 'uc-ga', 200, 'oi2'), item('i3', 'com-trang', 250, 'oi3')], 'ol'),
  ];
}

// @BR-f05b-thuc-don-chi-tieu-026: chưa có gốc → không cờ, identical false
describe('diffMenu — chưa có thực đơn gốc', () => {
  it('marks nothing and is never identical', () => {
    const meals = pinned();
    meals[1].items[0].foodId = 'ca-trang';
    expect(diffMenu(meals, null)).toEqual({ mealDiffers: [false, false], itemDiffers: [[false], [false, false]], identical: false });
  });
});

// @ADR-f05b-thuc-don-chi-tieu-007: cùng bộ ví dụ với MenuComparisonTests (C#)
describe('diffMenu — đã có thực đơn gốc', () => {
  // @BR-f05b-thuc-don-chi-tieu-023
  it('marks nothing right after pin and is identical', () => {
    expect(diffMenu(pinned(), ORIGINAL)).toEqual({ mealDiffers: [false, false], itemDiffers: [[false], [false, false]], identical: true });
  });

  // @BR-f05b-thuc-don-chi-tieu-024
  it('marks a swapped item and an added item, not the meal', () => {
    const meals = pinned();
    meals[1].items[0].foodId = 'ca-trang';
    meals[0].items.push(item('new', 'chuoi', 100));
    const diff = diffMenu(meals, ORIGINAL);
    expect(diff.itemDiffers).toEqual([[false, true], [true, false]]);
    expect(diff.mealDiffers).toEqual([false, false]);
    expect(diff.identical).toBe(false);
  });

  // @BR-f05b-thuc-don-chi-tieu-024
  it('marks an item whose quantity changed', () => {
    const meals = pinned();
    meals[1].items[1].quantity = 200;
    expect(diffMenu(meals, ORIGINAL).itemDiffers).toEqual([[false], [false, true]]);
  });

  // @BR-f05b-thuc-don-chi-tieu-024
  it('clears the mark when the item is swapped back like the original', () => {
    const meals = pinned();
    meals[1].items[0].foodId = 'ca-trang';
    meals[1].items[0].foodId = 'uc-ga';
    expect(diffMenu(meals, ORIGINAL).identical).toBe(true);
  });

  // @BR-f05b-thuc-don-chi-tieu-025
  it('marks the meal of a dropped item', () => {
    const meals = pinned();
    meals[0].items = [];
    const diff = diffMenu(meals, ORIGINAL);
    expect(diff.mealDiffers).toEqual([true, false]);
    expect(diff.itemDiffers).toEqual([[], [false, false]]);
  });

  // @BR-f05b-thuc-don-chi-tieu-025: thêm lại Hạnh nhân 20 (không lineage) → nhận món gốc chưa ai nhận
  it('clears the meal mark when the dropped item is added back like the original', () => {
    const meals = pinned();
    meals[0].items = [item('again', 'hanh-nhan', 20)];
    expect(diffMenu(meals, ORIGINAL)).toEqual({ mealDiffers: [false, false], itemDiffers: [[false], [false, false]], identical: true });
  });

  // OQ-14
  it('marks every item of a meal added after pin', () => {
    const meals = [...pinned(), meal('k', 'Bữa khuya', [item('k1', 'chuoi', 100), item('k2', 'hanh-nhan', 10)])];
    const diff = diffMenu(meals, ORIGINAL);
    expect(diff.itemDiffers[2]).toEqual([true, true]);
    expect(diff.mealDiffers[2]).toBe(false);
  });

  // OQ-22 (a)
  it('has no mark but is not identical when a whole meal is dropped', () => {
    const diff = diffMenu(pinned().slice(1), ORIGINAL);
    expect(diff).toEqual({ mealDiffers: [false], itemDiffers: [[false, false]], identical: false });
  });

  it('is not identical when a meal is renamed or items are reordered', () => {
    const renamed = pinned();
    renamed[0].name = 'Ăn sáng';
    const reordered = pinned();
    reordered[1].items.reverse();
    expect(diffMenu(renamed, ORIGINAL).identical).toBe(false);
    expect(diffMenu(reordered, ORIGINAL)).toEqual({ mealDiffers: [false, false], itemDiffers: [[false], [false, false]], identical: false });
  });

  it('treats an empty item quantity as changed', () => {
    const meals = pinned();
    meals[1].items[0].quantity = null;
    expect(diffMenu(meals, ORIGINAL).itemDiffers[1]).toEqual([true, false]);
  });
});

// @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-006
describe('restoreOriginal', () => {
  it('deep-copies the original with lineage to it and without current ids', () => {
    const restored = restoreOriginal(ORIGINAL);
    expect(restored.map((m) => [m.id, m.originalMealId, m.name, m.startTime, m.endTime])).toEqual([
      [undefined, 'ob', 'Bữa sáng', '07:00', '08:00'],
      [undefined, 'ol', 'Bữa trưa', null, null],
    ]);
    expect(restored[1].items.map((i) => [i.id, i.originalItemId, i.foodId, i.quantity])).toEqual([
      [undefined, 'oi2', 'uc-ga', 200],
      [undefined, 'oi3', 'com-trang', 250],
    ]);
    expect(restored[1].items[0].per).toEqual(UC_GA);
    restored[1].items[0].per!.protein = 23;
    restored[0].items.pop();
    expect(ORIGINAL.meals[1].items[0].per!.protein).toBe(22.5);
    expect(ORIGINAL.meals[0].items).toHaveLength(1);
    expect(diffMenu(restored, ORIGINAL).identical).toBe(false); // Bữa sáng vừa mất món
    expect(diffMenu(restoreOriginal(ORIGINAL), ORIGINAL).identical).toBe(true);
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — `menu-diff.spec.ts`: `Failed to resolve import "./menu-diff"`; các spec khác PASS.

`frontend/projects/admin/src/app/plans/menu-diff.ts`:
```ts
import { MealItemModel, MealModel, MenuModel } from './plan.models';

/** Cờ khác gốc theo vị trí: `itemDiffers[i][k]` = món k của bữa i. `identical` = giống hệt bản gốc (tắt "Về thực đơn gốc"). */
export interface MenuDiffResult {
  mealDiffers: boolean[];
  itemDiffers: boolean[][];
  identical: boolean;
}

const same = (a: MealItemModel, b: MealItemModel): boolean => a.foodId === b.foodId && a.quantity === b.quantity;

/**
 * @ADR-f05b-thuc-don-chi-tieu-007: cùng thuật toán với MenuComparison (C#) để tô hồng ngay khi sửa.
 * @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025 @BR-f05b-thuc-don-chi-tieu-026
 */
export function diffMenu(meals: MealModel[], original: MenuModel | null): MenuDiffResult {
  // @BR-f05b-thuc-don-chi-tieu-026: chưa có gốc → không đánh dấu
  if (!original || original.meals.length === 0) {
    return { mealDiffers: meals.map(() => false), itemDiffers: meals.map((m) => m.items.map(() => false)), identical: false };
  }

  const byId = new Map(original.meals.map((m) => [m.id, m] as const));
  const matched = new Set<string>();
  const mealDiffers: boolean[] = [];
  const itemDiffers: boolean[][] = [];

  for (const meal of meals) {
    const id = meal.originalMealId ?? undefined;
    const source = id !== undefined && !matched.has(id) ? byId.get(id) : undefined;
    if (!source) {
      // OQ-14: bữa không ghép được → mọi món là món thêm
      mealDiffers.push(false);
      itemDiffers.push(meal.items.map(() => true));
      continue;
    }
    matched.add(id!);

    const unclaimed = [...source.items];
    const flags = meal.items.map(() => false);
    const rest: number[] = [];
    // (1) món mang lineage nhận món gốc đó; khác thực phẩm/lượng → đánh dấu
    meal.items.forEach((it, k) => {
      const at = it.originalItemId ? unclaimed.findIndex((u) => u.id === it.originalItemId) : -1;
      if (at < 0) {
        rest.push(k);
        return;
      }
      const [claimed] = unclaimed.splice(at, 1);
      flags[k] = !same(it, claimed);
    });
    // (2) khớp món gốc chưa ai nhận theo (thực phẩm, lượng) → không đánh dấu; (3) còn lại = món thêm
    for (const k of rest) {
      const at = unclaimed.findIndex((u) => same(meal.items[k], u));
      if (at < 0) flags[k] = true;
      else unclaimed.splice(at, 1);
    }
    // (4) bữa còn món gốc chưa được nhận = có món bị bỏ
    mealDiffers.push(unclaimed.length > 0);
    itemDiffers.push(flags);
  }

  const flagged = mealDiffers.some(Boolean) || itemDiffers.some((row) => row.some(Boolean));
  return { mealDiffers, itemDiffers, identical: !flagged && sameContent(meals, original.meals) };
}

// @BR-f05b-thuc-don-chi-tieu-027 / OQ-22: giống hệt = cùng bữa (thứ tự, tên, giờ ăn) và cùng món (thứ tự, thực phẩm, lượng)
function sameContent(meals: MealModel[], originals: MealModel[]): boolean {
  return (
    meals.length === originals.length &&
    meals.every((m, i) => {
      const o = originals[i];
      return (
        m.name === o.name &&
        m.startTime === o.startTime &&
        m.endTime === o.endTime &&
        m.items.length === o.items.length &&
        m.items.every((it, k) => same(it, o.items[k]))
      );
    })
  );
}

/**
 * @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-006: "Về thực đơn gốc" — bản sao sâu của bản gốc, bỏ Id hiện tại, mang
 * lineage = Id của bản gốc để server chép bản chụp lúc chốt (nhánh b, ADR-f05b-thuc-don-chi-tieu-003).
 */
export function restoreOriginal(original: MenuModel): MealModel[] {
  return original.meals.map((m) => ({
    originalMealId: m.id ?? null,
    name: m.name,
    startTime: m.startTime,
    endTime: m.endTime,
    ...(m.totals ? { totals: { ...m.totals } } : {}),
    differsFromOriginal: false,
    items: m.items.map((i) => ({
      originalItemId: i.id ?? null,
      foodId: i.foodId,
      name: i.name,
      group: i.group,
      unit: i.unit,
      quantity: i.quantity,
      per: i.per ? { ...i.per } : null,
      ...(i.amounts ? { amounts: { ...i.amounts } } : {}),
      differsFromOriginal: false,
    })),
  }));
}
```

`frontend/projects/admin/src/app/plans/plan.models.ts` — trong `PhaseDetail`, thêm ngay sau `menu: MenuModel;` (Task 3):
```ts
  /** @BR-f05b-thuc-don-chi-tieu-026: null = chưa chốt thực đơn gốc (bản gốc không cờ, không lineage). */
  originalMenu: MenuModel | null;
```
và trong `SavePhaseBody`, ngay sau `meals?` (Task 3):
```ts
  /** @ADR-f05b-thuc-don-chi-tieu-006: true = chốt thực đơn của lần lưu này làm thực đơn gốc. */
  pinOriginalMenu?: boolean;
```

Fixture `PhaseDetail` của các spec F05a phải có trường bắt buộc mới — chạy (chỉ dòng fixture `PhaseDetail`, nhận ra bằng `weekRanges: [], version: 'AAAAAAAAB9E=',`; các dòng body PUT kỳ vọng cũng có `version: 'AAAAAAAAB9E=',` nhưng KHÔNG được thêm trường):
```bash
cd frontend/projects/admin/src/app/plans && sed -i "s/weekRanges: \[\], version: 'AAAAAAAAB9E=',/weekRanges: [], version: 'AAAAAAAAB9E=', originalMenu: null,/" phase-editor.component.spec.ts plan.models.spec.ts session-add.component.spec.ts
grep -c "originalMenu: null" phase-editor.component.spec.ts plan.models.spec.ts session-add.component.spec.ts   # kỳ vọng 1, 2, 1
```

Run: `cd frontend && npx ng test admin --watch=false`
Expected: PASS — 12 test `menu-diff.spec.ts` và mọi spec admin hiện có.

- [ ] **Step 10: Bind step BR-023…026 (Reqnroll) + `MenuApi.PinAsync`**

`backend/tests/Coaching.Acceptance/Support/MenuApi.cs` (Task 1) — thêm method:
```csharp
    /// <summary>@BR-f05b-thuc-don-chi-tieu-023: lưu thực đơn hiện tại (giữ nguyên) kèm pinOriginalMenu = true.</summary>
    public Task<PhaseDetailDto> PinAsync(string phaseName) => SaveMenuAsync(phaseName, meals => meals, pin: true);
```

`backend/tests/Coaching.Acceptance/Steps/PhaseOriginalMenuSteps.cs`:
```csharp
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>Thực đơn gốc: chốt, đánh dấu khác gốc (BR-f05b-thuc-don-chi-tieu-023…026). Mọi thực phẩm tính theo gram.</summary>
[Binding]
public sealed class PhaseOriginalMenuSteps(StudentApi students, PhaseApi phases, MenuApi menus)
{
    private const string DefaultMeal = "Bữa trưa";
    private const decimal AddedGrams = 100m;

    // Nhóm của thực phẩm trong ví dụ spec (số liệu mặc định lấy từ bảng của MenuApi.EnsureFoodAsync)
    private static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    {
        ["Ức gà"] = "Đạm",
        ["Cá trắng"] = "Đạm",
        ["Cơm trắng"] = "Tinh bột",
        ["Hạnh nhân"] = "Chất béo",
        ["Chuối (bỏ vỏ)"] = "Trái cây",
        ["Dứa"] = "Trái cây",
    };

    private Task<Guid> FoodAsync(string name) => menus.EnsureFoodAsync(name, Groups.GetValueOrDefault(name, "Khác"), "gram");

    private async Task DraftAsync(string student, string phase)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student, PhaseApi.Command(phase));
    }

    private static MealItemCommand NewItem(Guid foodId, decimal grams) => new(null, null, foodId, grams);

    private static MealCommand NewMeal(string name, params MealItemCommand[] items) => new(null, null, name, null, null, items);

    private static IEnumerable<MealItemCommand> ItemsOf(MealCommand meal) => (meal.Items ?? []).OfType<MealItemCommand>();

    /// <summary>Đổi (hoặc bỏ khi <paramref name="change"/> trả null) món đầu tiên là <paramref name="foodId"/>, giữ Id + lineage.</summary>
    private static IReadOnlyList<MealCommand> ChangeFirst(IReadOnlyList<MealCommand> meals, Guid foodId,
        Func<MealItemCommand, MealItemCommand?> change, string? mealName = null)
    {
        var done = false;
        var result = new List<MealCommand>(meals.Count);
        foreach (var meal in meals)
        {
            var items = new List<MealItemCommand?>();
            foreach (var item in ItemsOf(meal))
            {
                if (!done && item.FoodId == foodId && (mealName is null || meal.Name == mealName))
                {
                    done = true;
                    if (change(item) is { } next)
                        items.Add(next);
                    continue;
                }
                items.Add(item);
            }
            result.Add(meal with { Items = items });
        }
        Assert.True(done, "Thực đơn không có món cần đổi.");
        return result;
    }

    /// <summary>Thêm món vào cuối bữa <paramref name="mealName"/>; chưa có bữa đó thì thêm bữa mới ở cuối thực đơn.</summary>
    private static IReadOnlyList<MealCommand> AddTo(IReadOnlyList<MealCommand> meals, string mealName, MealItemCommand item) =>
        meals.Any(m => m.Name == mealName)
            ? meals.Select(m => m.Name == mealName ? m with { Items = [.. ItemsOf(m), item] } : m).ToList()
            : [.. meals, NewMeal(mealName, item)];

    private async Task<IReadOnlyList<MealCommand>> SwapAsync(IReadOnlyList<MealCommand> meals, string from, string to, decimal? grams)
    {
        var (fromId, toId) = (await FoodAsync(from), await FoodAsync(to));
        return ChangeFirst(meals, fromId, i => i with { FoodId = toId, Quantity = grams ?? i.Quantity });
    }

    private async Task<PhaseDetailDto> SaveAsync(Func<IReadOnlyList<MealCommand>, Task<IReadOnlyList<MealCommand>>> change)
    {
        var current = MenuApi.ToCommands((await phases.GetAsync(phases.Phase)).Menu);
        var next = await change(current);
        return await menus.SaveMenuAsync(phases.Phase, _ => next);
    }

    private Task<PhaseDetailDto> CurrentAsync(string? phase = null) => phases.GetAsync(phase ?? phases.Phase);

    private static IEnumerable<MealItemDto> Items(MenuDto menu) => menu.Meals.SelectMany(m => m.Items);

    // @BR-f05b-thuc-don-chi-tieu-023 @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025 (dùng lại ở BR-f05b-thuc-don-chi-tieu-049)
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" đã chốt thực đơn gốc có món ""([^""]*)"" (\S+) gram(?: trong bữa ""([^""]*)"")?$")]
    public async Task PinnedWith(string student, string phase, string food, string grams, string meal)
    {
        await DraftAsync(student, phase);
        var item = NewItem(await FoodAsync(food), FoodApi.Number(grams));
        await menus.SaveMenuAsync(phase, _ => [NewMeal(string.IsNullOrEmpty(meal) ? DefaultMeal : meal, item)], pin: true);
    }

    // @BR-f05b-thuc-don-chi-tieu-026 (dùng lại ở BR-f05b-thuc-don-chi-tieu-049 với ", với món …"): mặc định Bữa sáng (Hạnh nhân 20),
    // Bữa trưa (Ức gà 200, Cơm trắng 250), không chốt
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" chưa chốt thực đơn gốc(?:, với món ""([^""]*)"" (\S+) gram trong bữa ""([^""]*)"")?$")]
    public async Task NotPinned(string student, string phase, string food, string grams, string meal)
    {
        await DraftAsync(student, phase);
        IReadOnlyList<MealCommand> menu = string.IsNullOrEmpty(food)
            ? [
                NewMeal("Bữa sáng", NewItem(await FoodAsync("Hạnh nhân"), 20)),
                NewMeal(DefaultMeal, NewItem(await FoodAsync("Ức gà"), 200), NewItem(await FoodAsync("Cơm trắng"), 250)),
            ]
            : [NewMeal(meal, NewItem(await FoodAsync(food), FoodApi.Number(grams)))];
        await menus.SaveMenuAsync(phase, _ => menu);
    }

    // @BR-f05b-thuc-don-chi-tieu-023
    [When(@"^coach chốt (?:thực đơn hiện tại làm thực đơn gốc|lại thực đơn gốc) của phase đó$")]
    public Task Pin() => menus.PinAsync(phases.Phase);

    // @BR-f05b-thuc-don-chi-tieu-023 @BR-f05b-thuc-don-chi-tieu-024: đổi món giữ Id + lineage; không nêu lượng → giữ lượng cũ
    [Given(@"^coach đã đổi món ""([^""]*)"" sang ""([^""]*)""(?: (\S+) gram)?$")]
    public Task SwappedBefore(string from, string to, string grams) =>
        SaveAsync(meals => SwapAsync(meals, from, to, string.IsNullOrEmpty(grams) ? null : FoodApi.Number(grams)));

    // @BR-f05b-thuc-don-chi-tieu-024
    [When(@"^coach đổi món ""([^""]*)"" về lại ""([^""]*)"" (\S+) gram$")]
    public Task SwapBack(string from, string to, string grams) =>
        SaveAsync(meals => SwapAsync(meals, from, to, FoodApi.Number(grams)));

    // @BR-f05b-thuc-don-chi-tieu-024
    [When(@"^coach lưu phase với ""([^""]*)"" đã đổi sang ""([^""]*)"" và ""([^""]*)"" mới thêm vào bữa ""([^""]*)""$")]
    public Task SwapAndAdd(string from, string to, string added, string meal) =>
        SaveAsync(async meals => AddTo(await SwapAsync(meals, from, to, null), meal, NewItem(await FoodAsync(added), AddedGrams)));

    // @BR-f05b-thuc-don-chi-tieu-024
    [When(@"^coach đổi lượng ""([^""]*)"" thành (\S+) gram$")]
    public Task ChangeQuantity(string food, string grams) =>
        SaveAsync(async meals => ChangeFirst(meals, await FoodAsync(food), i => i with { Quantity = FoodApi.Number(grams) }));

    // @BR-f05b-thuc-don-chi-tieu-025 (dùng lại ở BR-f05b-thuc-don-chi-tieu-049 "khỏi thực đơn của phase đó")
    [Given(@"^coach đã bỏ món ""([^""]*)"" khỏi (?:bữa ""([^""]*)""|thực đơn của phase đó)$")]
    [When(@"^coach bỏ món ""([^""]*)"" khỏi (?:bữa ""([^""]*)""|thực đơn của phase đó)$")]
    public Task Drop(string food, string meal) =>
        SaveAsync(async meals => ChangeFirst(meals, await FoodAsync(food), _ => null, string.IsNullOrEmpty(meal) ? null : meal));

    // @BR-f05b-thuc-don-chi-tieu-025: thêm lại không lineage — khớp món gốc theo (thực phẩm, lượng)
    [When(@"^coach thêm lại (\S+) gram ""([^""]*)"" vào bữa ""([^""]*)""$")]
    public Task AddBack(string grams, string food, string meal) =>
        SaveAsync(async meals => AddTo(meals, meal, NewItem(await FoodAsync(food), FoodApi.Number(grams))));

    // @BR-f05b-thuc-don-chi-tieu-026: đổi thực phẩm, đổi lượng và thêm món
    [When(@"^coach lưu phase với nhiều món đã đổi và món mới thêm$")]
    public Task ChangeMany() => SaveAsync(async meals =>
    {
        var swapped = await SwapAsync(meals, "Ức gà", "Cá trắng", null);
        var changed = ChangeFirst(swapped, await FoodAsync("Cơm trắng"), i => i with { Quantity = 200 });
        return AddTo(changed, "Bữa sáng", NewItem(await FoodAsync("Chuối (bỏ vỏ)"), AddedGrams));
    });

    // @BR-f05b-thuc-don-chi-tieu-023: bản gốc = đúng các bữa (tên, giờ ăn) với món (tên, đơn vị, lượng) theo thứ tự lúc chốt
    [Then(@"^thực đơn gốc của phase ""([^""]*)"" là đúng (\d+) bữa đó với các món và lượng lúc chốt$")]
    public async Task OriginalIsMenu(string phase, int count)
    {
        var detail = await CurrentAsync(phase);
        var original = Assert.IsType<MenuDto>(detail.OriginalMenu);
        Assert.Equal(count, original.Meals.Count);
        Assert.Equal(
            detail.Menu.Meals.Select(m => (m.Name, m.StartTime, m.EndTime, string.Join("|", m.Items.Select(i => $"{i.Name} {i.Quantity} {i.Unit}")))),
            original.Meals.Select(m => (m.Name, m.StartTime, m.EndTime, string.Join("|", m.Items.Select(i => $"{i.Name} {i.Quantity} {i.Unit}")))));
    }

    // @BR-f05b-thuc-don-chi-tieu-023
    [Then(@"^thực đơn gốc của phase ""([^""]*)"" có món ""([^""]*)"" (\S+) gram và không còn món ""([^""]*)""$")]
    public async Task OriginalHas(string phase, string food, string grams, string gone)
    {
        var original = Assert.IsType<MenuDto>((await CurrentAsync(phase)).OriginalMenu);
        Assert.Contains(Items(original), i => i.Name == food && i.Quantity == FoodApi.Number(grams) && i.Unit == "Gram");
        Assert.DoesNotContain(Items(original), i => i.Name == gone);
    }

    // @BR-f05b-thuc-don-chi-tieu-024
    [Then(@"^món (""[^""]+""(?: và món ""[^""]+"")*) được đánh dấu khác gốc$")]
    public async Task ItemsMarked(string list)
    {
        var items = Items((await CurrentAsync()).Menu).ToList();
        foreach (var name in StepText.Quoted(list))
            Assert.True(items.Single(i => i.Name == name).DiffersFromOriginal, $"Món \"{name}\" chưa được đánh dấu khác gốc.");
    }

    // @BR-f05b-thuc-don-chi-tieu-024
    [Then(@"^món ""([^""]*)"" trong bữa ""([^""]*)"" không được đánh dấu khác gốc$")]
    public async Task ItemNotMarked(string food, string meal)
    {
        var item = (await CurrentAsync()).Menu.Meals.Single(m => m.Name == meal).Items.Single(i => i.Name == food);
        Assert.False(item.DiffersFromOriginal);
    }

    // @BR-f05b-thuc-don-chi-tieu-025
    [Then(@"^bữa ""([^""]*)"" (không )?được đánh dấu khác gốc$")]
    public async Task MealMark(string meal, string not)
    {
        var dto = (await CurrentAsync()).Menu.Meals.Single(m => m.Name == meal);
        Assert.Equal(string.IsNullOrEmpty(not), dto.DiffersFromOriginal);
        if (!string.IsNullOrEmpty(not))
            Assert.DoesNotContain(dto.Items, i => i.DiffersFromOriginal);
    }

    // @BR-f05b-thuc-don-chi-tieu-026
    [Then(@"^không món và bữa nào của thực đơn được đánh dấu khác gốc$")]
    public async Task NothingMarked()
    {
        var detail = await CurrentAsync();
        Assert.Null(detail.OriginalMenu);
        Assert.NotEmpty(Items(detail.Menu));
        Assert.DoesNotContain(detail.Menu.Meals, m => m.DiffersFromOriginal);
        Assert.DoesNotContain(Items(detail.Menu), i => i.DiffersFromOriginal);
    }
}
```

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05b-thuc-don-chi-tieu-023|Category=BR-f05b-thuc-don-chi-tieu-024|Category=BR-f05b-thuc-don-chi-tieu-025|Category=BR-f05b-thuc-don-chi-tieu-026)&Category!=web&Category!=manual"`
Expected: `Failed: 0` — 8 scenario Passed (BR-023 ×2, BR-024 ×3, BR-025 ×2, BR-026 ×1).

- [ ] **Step 11: Verify tổng**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"` rồi `cd frontend && npm run test:ci`
Expected: build 0 warning; Domain/Application/integration Passed; acceptance: mọi scenario `@api` của Rule BR-f05b-thuc-don-chi-tieu-001…026 Passed; chỉ còn lỗi `No matching step definition found` ở các Rule BR-f05b-thuc-don-chi-tieu-028…049 (đúng 50 scenario — BR-028…034: 18, BR-035…046: 25, BR-047…049: 7 — đã đối chiếu bằng mô phỏng binding; scenario "Học viên đang tạm dừng…" của BR-048 chỉ xanh từ Task 7); không lỗi nào khác (đặc biệt không `Ambiguous step definitions`). Frontend: mọi spec Passed.

- [ ] **Step 12: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/OriginalMeal.cs backend/src/Coaching.Domain/Plans/OriginalMealItem.cs backend/src/Coaching.Domain/Plans/MenuComparison.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Plans/Meal.cs backend/src/Coaching.Domain/Plans/MealItem.cs backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/Plans/MenuMapping.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/OriginalMealConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/OriginalMealItemConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/tests/Coaching.Domain.Tests/Plans/MenuComparisonTests.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseOriginalMenuTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/OriginalMenuApiTests.cs backend/tests/Coaching.Acceptance/Steps/PhaseOriginalMenuSteps.cs backend/tests/Coaching.Acceptance/Support/MenuApi.cs frontend/projects/admin/src/app/plans/menu-diff.ts frontend/projects/admin/src/app/plans/menu-diff.spec.ts frontend/projects/admin/src/app/plans/plan.models.ts frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts frontend/projects/admin/src/app/plans/plan.models.spec.ts frontend/projects/admin/src/app/plans/session-add.component.spec.ts
git commit -m "$(cat <<'EOF'
feat(plans): pin the original menu, mark items and meals that differ from it and restore from its snapshot (BR-f05b-thuc-don-chi-tieu-023..027)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

### Task 5: Thực phẩm bổ sung

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/{PhaseSupplement,SupplementDraft,SupplementGroup}.cs`; `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseSupplementConfiguration.cs`.
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs`, `backend/src/Coaching.Application/Plans/{PhaseDtos,PhaseErrors}.cs`, `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs`, `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs`, `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`, `frontend/projects/admin/src/app/plans/plan.models.ts`.
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PhaseSupplementTests.cs`; `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSupplementApiTests.cs`; `backend/tests/Coaching.Acceptance/Steps/PhaseSupplementSteps.cs`; extend `backend/tests/Coaching.Acceptance/Support/MenuApi.cs` (`TrySaveSupplementsAsync`/`SaveSupplementsAsync`); `frontend/projects/admin/src/app/plans/{plan.models,phase-editor.component,session-add.component}.spec.ts` (fixture `PhaseDetail`).

**Interfaces:**
- Consumes: Task 1 `SavePhaseCommand` extension pattern (null = giữ nguyên, phần tử null → `phase.menu_invalid`), `PhaseDetailDto` append order.
- Produces:
  ```csharp
  public enum SupplementGroup { PreWorkout, PostWorkout, Vitamin, Micronutrient }
  public enum SupplementSchedule { TrainingDays, EveryDay }   // declared in SupplementGroup.cs
  public static class SupplementGroups { static SupplementSchedule ScheduleOf(SupplementGroup g); } // Pre/Post → TrainingDays; Vitamin/Micronutrient → EveryDay
  public sealed record SupplementDraft(string? Name, string? Dose, string? Group, string? Timing);
  public sealed class PhaseSupplement : Entity<Guid> { const int NameMaxLength = 100, DoseMaxLength = 100, TimingMaxLength = 100; int Position; string Name; string? Dose; SupplementGroup Group; string? Timing; SupplementSchedule Schedule => …; }
  // Phase: IReadOnlyList<PhaseSupplement> Supplements; void ReplaceSupplements(IReadOnlyList<SupplementDraft> drafts); // validate-all-then-write, new Ids each save (ADR-011)
  public sealed record SupplementCommand(string? Name, string? Dose, string? Group, string? Timing);
  // SavePhaseCommand += IReadOnlyList<SupplementCommand?>? Supplements
  public sealed record SupplementDto(int Position, string Name, string? Dose, string Group, string? Timing, string Schedule); // Group "PreWorkout"…, Schedule "TrainingDays"|"EveryDay"
  // PhaseDetailDto += IReadOnlyList<SupplementDto> Supplements
  ```
  ```ts
  export type SupplementGroupCode = 'PreWorkout' | 'PostWorkout' | 'Vitamin' | 'Micronutrient';
  export interface SupplementModel { name: string; dose: string | null; group: SupplementGroupCode; timing: string | null; schedule?: 'TrainingDays' | 'EveryDay'; }
  export const SUPPLEMENT_GROUPS: { code: SupplementGroupCode; label: string; scheduleLabel: string }[]; // Pre-workout/Chỉ ngày tập, Post-workout/Chỉ ngày tập, Vitamin/Hằng ngày, Vi chất/Hằng ngày
  ```
  Error codes: `supplement.name_required`, `supplement.name_too_long`, `supplement.dose_too_long`, `supplement.timing_too_long`, `supplement.group_required`, `supplement.group_invalid`. Group parse: case-sensitive enum names only ("Protein" → `supplement.group_invalid`).

**Owns:** `@BR-f05b-thuc-don-chi-tieu-028`, `@BR-f05b-thuc-don-chi-tieu-029`, `@BR-f05b-thuc-don-chi-tieu-030`, `@BR-f05b-thuc-don-chi-tieu-031`, `@BR-f05b-thuc-don-chi-tieu-032`, `@BR-f05b-thuc-don-chi-tieu-033`, `@BR-f05b-thuc-don-chi-tieu-034` | `@ADR-f05b-thuc-don-chi-tieu-011`

**Lệch / Giả định (ghi rõ cho reviewer):**
- Thứ tự kiểm một dòng: tên → liều → nhóm → thời điểm; lỗi đầu tiên thắng. Liều/thời điểm trống hoặc chỉ khoảng trắng → null, có chữ thì bỏ khoảng trắng đầu/cuối rồi mới đo 100 (dùng `OptionalText.Normalize` của F05a).
- Nhóm: chỉ nhận đúng 4 tên enum (phân biệt hoa thường, không nhận số "1" hay "PreWorkout,Vitamin"); trống/chỉ khoảng trắng → `supplement.group_required`.
- `PhaseErrors` không thêm lỗi mới: phần tử null trong `supplements` dùng `PhaseErrors.MenuInvalid` (Task 1) như skeleton quy định; các mã `supplement.*` là `DomainException`.
- `SupplementCommand` khai báo trong `Commands/SavePhase.cs` cạnh `SavePhaseCommand`.
- `MenuApi` (Task 1) nhận thêm `TrySaveSupplementsAsync`/`SaveSupplementsAsync`, dựng trên `PhaseApi.TrySaveAsync` — giả định `MenuApi` được tiêm `PhaseApi` qua constructor với tên tham số `phases` (Task 1 cần nó để tra Id phase theo tên).
- Step `coach lưu phase với "A" đứng trước "B"` trùng nguyên văn với step BR-f05b-thuc-don-chi-tieu-005 (Task 1, đổi thứ tự bữa). Task 5 bind bản riêng có `[Scope(Tag = "BR-f05b-thuc-don-chi-tieu-034")]`: Reqnroll chọn binding có scope khớp nhiều hơn khi hai binding cùng khớp (tag của Rule được scenario kế thừa — cũng là lý do `--filter Category=BR-…` chạy được theo Rule), nên scenario BR-005 vẫn dùng binding của Task 1.

Ghi chú bind step (regex neo `^…$`; F04 `FoodSteps` chỉ có câu "thư viện có thực phẩm …"/"thực phẩm không được thêm vì …" — không trùng "thực phẩm bổ sung"; F05a `PhaseSteps` có `phase không được lưu vì thiếu tên phase` — lý do khác):

| Step trong living doc | Binding |
|---|---|
| `học viên "…" có phase nháp "…"` | F05a `PhaseSteps.HasDraft` |
| `thư viện thực phẩm không có "…"` | **mới** `PhaseSupplementSteps.LibraryLacks` |
| `coach thêm thực phẩm bổ sung "N" nhóm "G"[ với liều "L" / dùng lúc "T"] vào phase đó` | **mới** `Add` |
| `coach thêm thực phẩm bổ sung với tên trống nhóm "G" vào phase đó` / `… có tên dài N ký tự nhóm "G" …` / `… "N" chưa chọn nhóm …` / `… "N" nhóm "G" với (liều / thời điểm dùng) dài N ký tự …` | **mới** `AddBlankName` / `AddLongName` / `AddWithoutGroup` / `AddLongText` |
| `phase không được lưu vì …` (5 lý do: thiếu tên thực phẩm bổ sung / tên thực phẩm bổ sung quá 100 ký tự / liều dùng quá 100 ký tự / thiếu nhóm thực phẩm bổ sung / thời điểm dùng quá 100 ký tự) | **mới** `Rejected` |
| `phase "…" có thực phẩm bổ sung "N"` / `thực phẩm bổ sung "N" của phase "…" có liều "L"` / `… thuộc nhóm "G"` / `… có thời điểm dùng "T"` | **mới** `HasSupplement` / `HasDose` / `HasGroup` / `HasTiming` |
| `thực phẩm bổ sung "N" chỉ áp dụng vào ngày tập, không áp dụng ngày nghỉ` / `… áp dụng mỗi ngày, cả ngày tập và ngày nghỉ` | **mới** `TrainingDaysOnly` / `EveryDay` |
| `học viên "…" có phase nháp "…" với thực phẩm bổ sung nhóm "G" gồm "A", "B"` | **mới** `DraftWithSupplements` |
| `coach lưu phase với "A" đứng trước "B"` (chỉ trong Rule BR-034) | **mới** `MoveBefore` (`[Scope(Tag = "BR-f05b-thuc-don-chi-tieu-034")]`) |
| `khi mở lại phase, nhóm "G" có thứ tự "A", "B"` | **mới** `GroupOrder` |

- [ ] **Step 1: Viết Domain test cho thực phẩm bổ sung**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseSupplementTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseSupplementTests
{
    private static Phase NewPhase() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));

    private static SupplementDraft Draft(string? name = "Creatine", string? group = "PreWorkout", string? dose = null,
        string? timing = null) => new(name, dose, group, timing);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    private static PhaseSupplement Single(Phase phase) => Assert.Single(phase.Supplements);

    // @BR-f05b-thuc-don-chi-tieu-028: chữ tự do (không cần có trong thư viện thực phẩm), bỏ khoảng trắng đầu/cuối
    [Fact]
    public void BR028_Name_is_free_text_and_trimmed()
    {
        var phase = NewPhase();

        phase.ReplaceSupplements([Draft("  Vitamin D3 & K2  ", "Vitamin")]);

        Assert.Equal("Vitamin D3 & K2", Single(phase).Name);
    }

    // @BR-f05b-thuc-don-chi-tieu-028
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BR028_Name_is_required(string? name) =>
        Assert.Equal("supplement.name_required", ErrorOf(() => NewPhase().ReplaceSupplements([Draft(name)])));

    // @BR-f05b-thuc-don-chi-tieu-028: tối đa 100 ký tự sau khi trim
    [Fact]
    public void BR028_Name_is_at_most_100_characters()
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(" " + new string('a', 100) + " ")]);
        Assert.Equal(100, Single(phase).Name.Length);

        Assert.Equal("supplement.name_too_long", ErrorOf(() => phase.ReplaceSupplements([Draft(new string('a', 101))])));
    }

    // @BR-f05b-thuc-don-chi-tieu-029: liều tự do, không bắt buộc, ≤ 100
    [Theory]
    [InlineData("5 gram", "5 gram")]
    [InlineData("1 serving", "1 serving")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void BR029_Dose_is_optional_free_text(string? dose, string? expected)
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(dose: dose)]);
        Assert.Equal(expected, Single(phase).Dose);
    }

    // @BR-f05b-thuc-don-chi-tieu-029
    [Fact]
    public void BR029_Dose_is_at_most_100_characters()
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(dose: new string('d', 100))]);

        Assert.Equal("supplement.dose_too_long", ErrorOf(() => phase.ReplaceSupplements([Draft(dose: new string('d', 101))])));
    }

    // @BR-f05b-thuc-don-chi-tieu-031: thời điểm tự do, không bắt buộc, ≤ 100
    [Theory]
    [InlineData("Trước buổi tập", "Trước buổi tập")]
    [InlineData("Bữa sáng 07:00–08:00", "Bữa sáng 07:00–08:00")]
    [InlineData("", null)]
    public void BR031_Timing_is_optional_free_text(string? timing, string? expected)
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(timing: timing)]);
        Assert.Equal(expected, Single(phase).Timing);
    }

    // @BR-f05b-thuc-don-chi-tieu-031
    [Fact]
    public void BR031_Timing_is_at_most_100_characters()
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(timing: new string('t', 100))]);

        Assert.Equal("supplement.timing_too_long",
            ErrorOf(() => phase.ReplaceSupplements([Draft(timing: new string('t', 101))])));
    }

    // @BR-f05b-thuc-don-chi-tieu-030 OQ-18: nhóm bắt buộc
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BR030_Group_is_required(string? group) =>
        Assert.Equal("supplement.group_required", ErrorOf(() => NewPhase().ReplaceSupplements([Draft(group: group)])));

    // @BR-f05b-thuc-don-chi-tieu-030: chỉ đúng 4 mã nhóm
    [Theory]
    [InlineData("Protein")]
    [InlineData("preworkout")]
    [InlineData("1")]
    [InlineData("PreWorkout,Vitamin")]
    public void BR030_Group_outside_the_four_is_invalid(string group) =>
        Assert.Equal("supplement.group_invalid", ErrorOf(() => NewPhase().ReplaceSupplements([Draft(group: group)])));

    // @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033 @ADR-f05b-thuc-don-chi-tieu-011:
    // ngày áp dụng suy ra từ nhóm, không lưu
    [Theory]
    [InlineData("PreWorkout", SupplementGroup.PreWorkout, SupplementSchedule.TrainingDays)]
    [InlineData("PostWorkout", SupplementGroup.PostWorkout, SupplementSchedule.TrainingDays)]
    [InlineData("Vitamin", SupplementGroup.Vitamin, SupplementSchedule.EveryDay)]
    [InlineData("Micronutrient", SupplementGroup.Micronutrient, SupplementSchedule.EveryDay)]
    public void BR032_BR033_Schedule_follows_the_group(string code, SupplementGroup group, SupplementSchedule schedule)
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft(group: code)]);

        Assert.Equal((group, schedule), (Single(phase).Group, Single(phase).Schedule));
        Assert.Equal(schedule, SupplementGroups.ScheduleOf(group));
    }

    // @BR-f05b-thuc-don-chi-tieu-034 @ADR-f05b-thuc-don-chi-tieu-011: thứ tự gửi lên = Position 1..n; thay trọn danh sách, Id mới mỗi lần lưu
    [Fact]
    public void BR034_Order_is_kept_and_the_list_is_replaced_with_new_ids()
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft("Hydration Product"), Draft("Creatine"), Draft("Vitamin C", "Vitamin")]);
        var firstIds = phase.Supplements.Select(s => s.Id).ToList();

        phase.ReplaceSupplements([Draft("Creatine"), Draft("Hydration Product")]);

        Assert.Equal(new[] { ("Creatine", 1), ("Hydration Product", 2) }, phase.Supplements.Select(s => (s.Name, s.Position)));
        Assert.Empty(phase.Supplements.Select(s => s.Id).Intersect(firstIds));
    }

    // @BR-f05b-thuc-don-chi-tieu-034: kiểm hết rồi mới ghi — dòng thứ 3 lỗi thì danh sách cũ giữ nguyên; [] xoá hết
    [Fact]
    public void BR034_Invalid_row_leaves_the_list_unchanged_and_empty_list_clears_it()
    {
        var phase = NewPhase();
        phase.ReplaceSupplements([Draft("Omega 3", "Micronutrient")]);

        Assert.Equal("supplement.group_invalid",
            ErrorOf(() => phase.ReplaceSupplements([Draft("A"), Draft("B"), Draft("C", "Protein")])));
        Assert.Equal("Omega 3", Single(phase).Name);

        phase.ReplaceSupplements([]);
        Assert.Empty(phase.Supplements);
    }
}
```

- [ ] **Step 2: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans.PhaseSupplementTests"`
Expected: build FAIL — `error CS0246: The type or namespace name 'SupplementDraft' could not be found`.

- [ ] **Step 3: Viết `SupplementGroup`, `SupplementDraft`, `PhaseSupplement`, `Phase.ReplaceSupplements`**

`backend/src/Coaching.Domain/Plans/SupplementGroup.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>@BR-f05b-thuc-don-chi-tieu-030 @ADR-f05b-thuc-don-chi-tieu-011: Pre-workout, Post-workout, Vitamin, Vi chất.</summary>
public enum SupplementGroup
{
    PreWorkout,
    PostWorkout,
    Vitamin,
    Micronutrient,
}

/// <summary>Ngày áp dụng của thực phẩm bổ sung — suy ra từ nhóm, không lưu (@ADR-f05b-thuc-don-chi-tieu-011).</summary>
public enum SupplementSchedule
{
    TrainingDays,
    EveryDay,
}

public static class SupplementGroups
{
    // @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033
    public static SupplementSchedule ScheduleOf(SupplementGroup group) => group switch
    {
        SupplementGroup.PreWorkout or SupplementGroup.PostWorkout => SupplementSchedule.TrainingDays,
        _ => SupplementSchedule.EveryDay,
    };

    /// <summary>
    /// @BR-f05b-thuc-don-chi-tieu-030 OQ-18: bắt buộc; chỉ nhận đúng tên enum (phân biệt hoa thường — không nhận số hay tổ hợp cờ).
    /// </summary>
    internal static SupplementGroup Parse(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("supplement.group_required", "Chọn nhóm thực phẩm bổ sung.");
        if (!Enum.GetNames<SupplementGroup>().Contains(code, StringComparer.Ordinal))
            throw new DomainException("supplement.group_invalid", "Nhóm thực phẩm bổ sung không hợp lệ.");
        return Enum.Parse<SupplementGroup>(code);
    }
}
```

`backend/src/Coaching.Domain/Plans/SupplementDraft.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>Một thực phẩm bổ sung gửi lên (chưa kiểm). <see cref="Group"/> là mã enum "PreWorkout"…; không có Id (ADR-f05b-thuc-don-chi-tieu-011).</summary>
public sealed record SupplementDraft(string? Name, string? Dose, string? Group, string? Timing);
```

`backend/src/Coaching.Domain/Plans/PhaseSupplement.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Thực phẩm bổ sung của phase (bảng PhaseSupplements). @ADR-f05b-thuc-don-chi-tieu-011: chữ tự do, không bản chụp thư viện, thay trọn
/// danh sách mỗi lần lưu (Id mới).
/// </summary>
public sealed class PhaseSupplement : Entity<Guid>
{
    public const int NameMaxLength = 100;
    public const int DoseMaxLength = 100;
    public const int TimingMaxLength = 100;

    /// <summary>@BR-f05b-thuc-don-chi-tieu-034: vị trí 1..n trên toàn phase.</summary>
    public int Position { get; private set; }

    public string Name { get; private set; } = default!;

    public string? Dose { get; private set; }

    public SupplementGroup Group { get; private set; }

    public string? Timing { get; private set; }

    // @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033
    public SupplementSchedule Schedule => SupplementGroups.ScheduleOf(Group);

    private PhaseSupplement() { }

    private PhaseSupplement(Guid id) : base(id) { }

    /// <summary>Kiểm một dòng (tên → liều → nhóm → thời điểm); lỗi → DomainException, chưa ghi gì vào phase.</summary>
    internal static PhaseSupplement Create(SupplementDraft draft, int position)
    {
        ArgumentNullException.ThrowIfNull(draft);

        // @BR-f05b-thuc-don-chi-tieu-028: chữ tự do, không cần có trong thư viện thực phẩm
        var name = draft.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new DomainException("supplement.name_required", "Nhập tên thực phẩm bổ sung.");
        if (name.Length > NameMaxLength)
            throw new DomainException("supplement.name_too_long", $"Tên thực phẩm bổ sung tối đa {NameMaxLength} ký tự.");

        // @BR-f05b-thuc-don-chi-tieu-029
        var dose = OptionalText.Normalize(draft.Dose, DoseMaxLength, "supplement.dose_too_long",
            $"Liều dùng tối đa {DoseMaxLength} ký tự.");

        // @BR-f05b-thuc-don-chi-tieu-030
        var group = SupplementGroups.Parse(draft.Group);

        // @BR-f05b-thuc-don-chi-tieu-031
        var timing = OptionalText.Normalize(draft.Timing, TimingMaxLength, "supplement.timing_too_long",
            $"Thời điểm dùng tối đa {TimingMaxLength} ký tự.");

        return new PhaseSupplement(Guid.CreateVersion7())
        {
            Position = position,
            Name = name,
            Dose = dose,
            Group = group,
            Timing = timing,
        };
    }
}
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — thêm field + thuộc tính cạnh `_originalMeals` (Task 4):
```csharp
    private readonly List<PhaseSupplement> _supplements = [];

    /// <summary>@BR-f05b-thuc-don-chi-tieu-034: thực phẩm bổ sung theo Position.</summary>
    public IReadOnlyList<PhaseSupplement> Supplements => _supplements.OrderBy(s => s.Position).ToList();
```
và method sau `PinOriginalMenu`:
```csharp
    /// <summary>
    /// @BR-f05b-thuc-don-chi-tieu-028…034 @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-011: thay trọn danh sách thực phẩm bổ
    /// sung — thứ tự gửi lên là Position 1..n, Id mới mỗi lần lưu. Kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên.
    /// </summary>
    public void ReplaceSupplements(IReadOnlyList<SupplementDraft> drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        var next = drafts.Select((draft, index) => PhaseSupplement.Create(draft, index + 1)).ToList();
        _supplements.Clear();
        _supplements.AddRange(next);
    }
```

- [ ] **Step 4: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: PASS — 28 test `PhaseSupplementTests` (12 method, Theory tính từng InlineData) cùng mọi test Plans trước đó; build 0 warning.

- [ ] **Step 5: Viết integration test PUT/GET thực phẩm bổ sung**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSupplementApiTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using static Coaching.Api.IntegrationTests.Plans.SessionExerciseRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseSupplementApiTests(ApiFactory factory)
{
    private static object Supplement(string? name, string? group, string? dose = null, string? timing = null) =>
        new { name, dose, group, timing };

    private static Task<HttpResponseMessage> PutAsync(HttpClient admin, PhaseDetailDto phase, IEnumerable<object?>? supplements) =>
        admin.PutAsJsonAsync($"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name, startDate = phase.StartDate, weeks = phase.Weeks, sessionsPerWeek = phase.SessionsPerWeek,
            goal = phase.Goal, scheduleNote = phase.ScheduleNote, version = phase.Version, supplements,
        });

    private static async Task<PhaseDetailDto> PutOkAsync(HttpClient admin, PhaseDetailDto phase, IEnumerable<object?>? supplements)
    {
        var response = await PutAsync(admin, phase, supplements);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    // @BR-f05b-thuc-don-chi-tieu-028 … @BR-f05b-thuc-don-chi-tieu-034: lưu rồi mở lại đúng thứ tự, chữ đã trim, nhóm + ngày áp dụng
    [Fact]
    public async Task BR028_BR034_Supplements_round_trip_in_order()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        await PutOkAsync(admin, phase, [
            Supplement("Creatine", "PreWorkout", "5 gram", "Trước buổi tập"),
            Supplement("  Vitamin D3 & K2 ", "Vitamin", "", "Bữa sáng 07:00–08:00"),
            Supplement("Glutamine", "PostWorkout"),
            Supplement("Zinc", "Micronutrient", "1 viên", "  "),
        ]);

        var reopened = await PhaseRequests.GetAsync(admin, phase.Id);
        Assert.Equal(new[]
        {
            new SupplementDto(1, "Creatine", "5 gram", "PreWorkout", "Trước buổi tập", "TrainingDays"),
            new SupplementDto(2, "Vitamin D3 & K2", null, "Vitamin", "Bữa sáng 07:00–08:00", "EveryDay"),
            new SupplementDto(3, "Glutamine", null, "PostWorkout", null, "TrainingDays"),
            new SupplementDto(4, "Zinc", "1 viên", "Micronutrient", null, "EveryDay"),
        }, reopened.Supplements);
    }

    // @ADR-f05b-thuc-don-chi-tieu-002: supplements null = giữ nguyên; [] = xoá hết. NFR-f05b-thuc-don-chi-tieu-003: phase mới → []
    [Fact]
    public async Task ADR002_Null_keeps_and_empty_clears()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);
        Assert.Empty(phase.Supplements);
        var saved = await PutOkAsync(admin, phase, [Supplement("Omega 3", "Micronutrient")]);

        var kept = await PutOkAsync(admin, saved, null);
        Assert.Equal("Omega 3", Assert.Single(kept.Supplements).Name);

        var cleared = await PutOkAsync(admin, kept, []);
        Assert.Empty(cleared.Supplements);
    }

    // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-031:
    // 400 đúng mã + câu chữ nguyên văn tech-design, phase không đổi
    [Theory]
    [InlineData("", "Vitamin", null, null, "supplement.name_required", "Nhập tên thực phẩm bổ sung.")]
    [InlineData("101", "Vitamin", null, null, "supplement.name_too_long", "Tên thực phẩm bổ sung tối đa 100 ký tự.")]
    [InlineData("Creatine", "PreWorkout", "101", null, "supplement.dose_too_long", "Liều dùng tối đa 100 ký tự.")]
    [InlineData("Creatine", null, null, null, "supplement.group_required", "Chọn nhóm thực phẩm bổ sung.")]
    [InlineData("Creatine", "Protein", null, null, "supplement.group_invalid", "Nhóm thực phẩm bổ sung không hợp lệ.")]
    [InlineData("Creatine", "PreWorkout", null, "101", "supplement.timing_too_long", "Thời điểm dùng tối đa 100 ký tự.")]
    public async Task BR028_BR031_Invalid_supplement_is_rejected(string name, string? group, string? dose, string? timing,
        string code, string title)
    {
        static string? Expand(string? text) => text == "101" ? new string('x', 101) : text;
        var admin = await factory.AdminClientAsync();
        var phase = await PutOkAsync(admin, await NewPhaseAsync(admin), [Supplement("Omega 3", "Micronutrient")]);

        var response = await PutAsync(admin, phase, [Supplement(Expand(name), group, Expand(dose), Expand(timing))]);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
        Assert.Equal(title, await PhaseRequests.TitleAsync(response));
        Assert.Equal("Omega 3", Assert.Single((await PhaseRequests.GetAsync(admin, phase.Id)).Supplements).Name);
    }

    // Thân lưu có phần tử null trong supplements → 400 phase.menu_invalid (như meals/items)
    [Fact]
    public async Task Null_supplement_element_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        await PhaseRequests.AssertProblemAsync(await PutAsync(admin, phase, [Supplement("Creatine", "PreWorkout"), null]),
            HttpStatusCode.BadRequest, "phase.menu_invalid");
    }
}
```

- [ ] **Step 6: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseSupplementApiTests"`
Expected: build FAIL — `error CS0246: The type or namespace name 'SupplementDto' could not be found`.

- [ ] **Step 7: Map `PhaseSupplements`, lệnh lưu và DTO**

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseSupplementConfiguration.cs`:
```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// Bảng PhaseSupplements (Liquibase v0.8.0-0002). @ADR-f05b-thuc-don-chi-tieu-011: nhóm lưu tên enum (CHECK IN 4 mã ở DB), ngày áp dụng
/// không lưu; FK bóng PhaseId (quan hệ ở PhaseConfiguration).
/// </summary>
internal sealed class PhaseSupplementConfiguration : IEntityTypeConfiguration<PhaseSupplement>
{
    public void Configure(EntityTypeBuilder<PhaseSupplement> builder)
    {
        builder.ToTable("PhaseSupplements");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Name).HasMaxLength(PhaseSupplement.NameMaxLength).IsRequired();
        builder.Property(s => s.Dose).HasMaxLength(PhaseSupplement.DoseMaxLength);
        builder.Property(s => s.Timing).HasMaxLength(PhaseSupplement.TimingMaxLength);
        builder.Property(s => s.Group).HasColumnName("Group").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Ignore(s => s.Schedule);

        builder.Property<Guid>("PhaseId");
        builder.HasIndex("PhaseId");
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` — thêm sau khai báo `OriginalMeals` (Task 4):
```csharp
        // @ADR-f05b-thuc-don-chi-tieu-011: thay trọn danh sách → dòng cũ bị xoá (orphan delete), xoá theo phase
        builder.HasMany(p => p.Supplements).WithOne().HasForeignKey("PhaseId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Supplements).UsePropertyAccessMode(PropertyAccessMode.Field); // field _supplements
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — trong `GetAsync`, thêm ngay trước `.AsSplitQuery()`:
```csharp
            .Include(p => p.Supplements) // @ADR-f05b-thuc-don-chi-tieu-013
```

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` — (1) thêm record cạnh `SavePhaseCommand`:
```csharp
/// <summary>@ADR-f05b-thuc-don-chi-tieu-011: một thực phẩm bổ sung gửi lên — không Id; <see cref="Group"/> = "PreWorkout"|"PostWorkout"|"Vitamin"|"Micronutrient".</summary>
public sealed record SupplementCommand(string? Name, string? Dose, string? Group, string? Timing);
```
(2) `SavePhaseCommand` thêm tham số ngay sau `PinOriginalMenu` (Task 4):
```csharp
    // @ADR-f05b-thuc-don-chi-tieu-002: null = giữ nguyên; có = thay trọn danh sách
    IReadOnlyList<SupplementCommand?>? Supplements = null,
```
(3) trong `HandleAsync`, ở khối kiểm phần tử null của Task 1 (trước `phase.UpdateInfo(...)`) thêm:
```csharp
        // phần tử null trong supplements (thân JSON lỗi) → 400 thay vì NullReferenceException
        if (command.Supplements?.Any(s => s is null) ?? false)
            return PhaseErrors.MenuInvalid;
```
(4) ngay sau khối chốt gốc của Task 4 (`if (command.PinOriginalMenu == true) …`):
```csharp
        // @BR-f05b-thuc-don-chi-tieu-028…034 @ADR-f05b-thuc-don-chi-tieu-011: thay trọn danh sách (DomainException supplement.* → 400)
        if (command.Supplements is { } supplements)
            phase.ReplaceSupplements(supplements
                .Select(s => new SupplementDraft(s!.Name, s.Dose, s.Group, s.Timing))
                .ToList());
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` — thêm record (trước `PhaseDetailDto`):
```csharp
/// <summary>
/// Thực phẩm bổ sung. <see cref="Group"/>: "PreWorkout"|"PostWorkout"|"Vitamin"|"Micronutrient"; <see cref="Schedule"/>: "TrainingDays"|"EveryDay"
/// (@BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033).
/// </summary>
public sealed record SupplementDto(int Position, string Name, string? Dose, string Group, string? Timing, string Schedule)
{
    public static SupplementDto From(PhaseSupplement s) =>
        new(s.Position, s.Name, s.Dose, s.Group.ToString(), s.Timing, s.Schedule.ToString());
}
```
và `PhaseDetailDto` thêm tham số ngay sau `MenuDto? OriginalMenu` (Task 4) + giá trị trong `From`:
```csharp
    MenuDto? OriginalMenu,
    IReadOnlyList<SupplementDto> Supplements)   // @BR-f05b-thuc-don-chi-tieu-034: theo Position
```
```csharp
        MenuMapping.ToOriginalMenu(p),
        p.Supplements.Select(SupplementDto.From).ToList());
```

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — không thêm lỗi; sửa comment của `MenuInvalid` (Task 1) cho đúng phạm vi:
```csharp
    // Thân lưu có phần tử null trong meals / items / supplements (F05b)
```

- [ ] **Step 8: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: PASS — 9 test `PhaseSupplementApiTests` (Theory 6 case) và mọi test Plans trước đó; build 0 warning.

- [ ] **Step 9: Web — kiểu thực phẩm bổ sung trong `plan.models.ts`**

`frontend/projects/admin/src/app/plans/plan.models.spec.ts` — thêm dòng import ngay sau khối `} from './plan.models';` đầu file, và describe ở cuối file:
```ts
import { SUPPLEMENT_GROUPS } from './plan.models';
```
```ts
// @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033: 4 nhóm, đúng thứ tự + chữ phụ ngày áp dụng
describe('SUPPLEMENT_GROUPS', () => {
  it('lists the four groups in order with their schedule labels', () => {
    expect(SUPPLEMENT_GROUPS.map((g) => [g.code, g.label, g.scheduleLabel])).toEqual([
      ['PreWorkout', 'Pre-workout', 'Chỉ ngày tập'],
      ['PostWorkout', 'Post-workout', 'Chỉ ngày tập'],
      ['Vitamin', 'Vitamin', 'Hằng ngày'],
      ['Micronutrient', 'Vi chất', 'Hằng ngày'],
    ]);
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — `plan.models.spec.ts`: `SUPPLEMENT_GROUPS` is not exported (`expected undefined …` / `Cannot read properties of undefined (reading 'map')`).

`frontend/projects/admin/src/app/plans/plan.models.ts` — thêm sau các kiểu thực đơn của Task 3:
```ts
/** @ADR-f05b-thuc-don-chi-tieu-011: mã nhóm thực phẩm bổ sung (tên enum server). */
export type SupplementGroupCode = 'PreWorkout' | 'PostWorkout' | 'Vitamin' | 'Micronutrient';

/** Thực phẩm bổ sung (GET có `schedule` suy ra từ nhóm; PUT bỏ qua `schedule`). Không có Id — thay trọn danh sách mỗi lần lưu. */
export interface SupplementModel {
  name: string;
  dose: string | null;
  group: SupplementGroupCode;
  timing: string | null;
  schedule?: 'TrainingDays' | 'EveryDay';
}

/** @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033: thứ tự nhóm + chữ phụ ngày áp dụng. */
export const SUPPLEMENT_GROUPS: { code: SupplementGroupCode; label: string; scheduleLabel: string }[] = [
  { code: 'PreWorkout', label: 'Pre-workout', scheduleLabel: 'Chỉ ngày tập' },
  { code: 'PostWorkout', label: 'Post-workout', scheduleLabel: 'Chỉ ngày tập' },
  { code: 'Vitamin', label: 'Vitamin', scheduleLabel: 'Hằng ngày' },
  { code: 'Micronutrient', label: 'Vi chất', scheduleLabel: 'Hằng ngày' },
];
```
trong `PhaseDetail`, ngay sau `originalMenu` (Task 4):
```ts
  /** @BR-f05b-thuc-don-chi-tieu-034: theo thứ tự coach sắp. */
  supplements: SupplementModel[];
```
trong `SavePhaseBody`, ngay sau `pinOriginalMenu?` (Task 4):
```ts
  /** null/thiếu = giữ nguyên; có = thay trọn danh sách (@ADR-f05b-thuc-don-chi-tieu-011). */
  supplements?: SupplementModel[];
```
Fixture `PhaseDetail` trong spec có trường bắt buộc mới:
```bash
cd frontend/projects/admin/src/app/plans && sed -i "s/originalMenu: null,/originalMenu: null, supplements: [],/" phase-editor.component.spec.ts plan.models.spec.ts session-add.component.spec.ts
```

Run: `cd frontend && npx ng test admin --watch=false`
Expected: PASS — mọi spec admin (thêm 1 test `SUPPLEMENT_GROUPS`).

- [ ] **Step 10: Bind step BR-028…034 (Reqnroll) + `MenuApi.SaveSupplementsAsync`**

`backend/tests/Coaching.Acceptance/Support/MenuApi.cs` (Task 1; `phases` = `PhaseApi` tiêm qua constructor) — thêm `using Coaching.Application.Plans.Commands;` nếu chưa có, và các method:
```csharp
    /// <summary>@BR-f05b-thuc-don-chi-tieu-028…034: PUT phase với danh sách thực phẩm bổ sung thay trọn. Ghi ctx.LastResponse.</summary>
    public Task<HttpResponseMessage> TrySaveSupplementsAsync(string phaseName, IReadOnlyList<SupplementCommand> supplements) =>
        phases.TrySaveAsync(phaseName, c => c with { Supplements = supplements.Cast<SupplementCommand?>().ToList() });

    public async Task<PhaseDetailDto> SaveSupplementsAsync(string phaseName, IReadOnlyList<SupplementCommand> supplements)
    {
        var response = await TrySaveSupplementsAsync(phaseName, supplements);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }
```

`backend/tests/Coaching.Acceptance/Steps/PhaseSupplementSteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>Thực phẩm bổ sung của phase (BR-f05b-thuc-don-chi-tieu-028…034). "Thêm" = nối vào cuối danh sách hiện có rồi lưu.</summary>
[Binding]
public sealed class PhaseSupplementSteps(StudentApi students, PhaseApi phases, MenuApi menus, FoodApi foods)
{
    /// <summary>Nhãn nhóm trong living doc ↔ mã API (@BR-f05b-thuc-don-chi-tieu-030).</summary>
    private static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    {
        ["Pre-workout"] = "PreWorkout",
        ["Post-workout"] = "PostWorkout",
        ["Vitamin"] = "Vitamin",
        ["Vi chất"] = "Micronutrient",
    };

    private static string? CodeOf(string? label) => label is null ? null : Groups[label];

    private async Task<IReadOnlyList<SupplementCommand>> CurrentAsync() =>
        (await phases.GetAsync(phases.Phase)).Supplements
        .Select(s => new SupplementCommand(s.Name, s.Dose, s.Group, s.Timing))
        .ToList();

    private async Task AddAsync(string? name, string? groupLabel, string? dose = null, string? timing = null) =>
        await menus.TrySaveSupplementsAsync(phases.Phase,
            [.. await CurrentAsync(), new SupplementCommand(name, dose, CodeOf(groupLabel), timing)]);

    private async Task<SupplementDto> SupplementAsync(string name, string? phase = null) =>
        (await phases.GetAsync(phase ?? phases.Phase)).Supplements.Single(s => s.Name == name);

    // @BR-f05b-thuc-don-chi-tieu-028: tên thực phẩm bổ sung không cần có trong thư viện
    [Given(@"^thư viện thực phẩm không có ""([^""]*)""$")]
    public async Task LibraryLacks(string name)
    {
        Assert.DoesNotContain(await foods.ListAsync(name), f => f.Name == name);
        Assert.DoesNotContain(await foods.ListAsync(name, hidden: true), f => f.Name == name);
    }

    // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-031
    // @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033: liều/thời điểm "" trong Examples = để trống
    [When(@"^coach thêm thực phẩm bổ sung ""([^""]*)"" nhóm ""([^""]*)""(?: với liều ""([^""]*)""| dùng lúc ""([^""]*)"")? vào phase đó$")]
    public Task Add(string name, string group, string dose, string timing) => AddAsync(name, group, dose, timing);

    // @BR-f05b-thuc-don-chi-tieu-028
    [When(@"^coach thêm thực phẩm bổ sung với tên trống nhóm ""([^""]*)"" vào phase đó$")]
    public Task AddBlankName(string group) => AddAsync("", group);

    // @BR-f05b-thuc-don-chi-tieu-028
    [When(@"^coach thêm thực phẩm bổ sung có tên dài (\d+) ký tự nhóm ""([^""]*)"" vào phase đó$")]
    public Task AddLongName(int length, string group) => AddAsync(new string('a', length), group);

    // @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-031
    [When(@"^coach thêm thực phẩm bổ sung ""([^""]*)"" nhóm ""([^""]*)"" với (liều|thời điểm dùng) dài (\d+) ký tự vào phase đó$")]
    public Task AddLongText(string name, string group, string field, int length) =>
        field == "liều"
            ? AddAsync(name, group, dose: new string('d', length))
            : AddAsync(name, group, timing: new string('t', length));

    // @BR-f05b-thuc-don-chi-tieu-030
    [When(@"^coach thêm thực phẩm bổ sung ""([^""]*)"" chưa chọn nhóm vào phase đó$")]
    public Task AddWithoutGroup(string name) => AddAsync(name, null);

    // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-031
    [Then(@"^phase không được lưu vì (thiếu tên thực phẩm bổ sung|tên thực phẩm bổ sung quá 100 ký tự|liều dùng quá 100 ký tự|thiếu nhóm thực phẩm bổ sung|thời điểm dùng quá 100 ký tự)$")]
    public Task Rejected(string reason) => phases.AssertErrorAsync(HttpStatusCode.BadRequest, reason switch
    {
        "thiếu tên thực phẩm bổ sung" => "supplement.name_required",
        "tên thực phẩm bổ sung quá 100 ký tự" => "supplement.name_too_long",
        "liều dùng quá 100 ký tự" => "supplement.dose_too_long",
        "thiếu nhóm thực phẩm bổ sung" => "supplement.group_required",
        _ => "supplement.timing_too_long",
    });

    // @BR-f05b-thuc-don-chi-tieu-028
    [Then(@"^phase ""([^""]*)"" có thực phẩm bổ sung ""([^""]*)""$")]
    public async Task HasSupplement(string phase, string name) =>
        Assert.Contains((await phases.GetAsync(phase)).Supplements, s => s.Name == name);

    // @BR-f05b-thuc-don-chi-tieu-029
    [Then(@"^thực phẩm bổ sung ""([^""]*)"" của phase ""([^""]*)"" có liều ""([^""]*)""$")]
    public async Task HasDose(string name, string phase, string dose) =>
        Assert.Equal(dose, (await SupplementAsync(name, phase)).Dose ?? "");

    // @BR-f05b-thuc-don-chi-tieu-030
    [Then(@"^thực phẩm bổ sung ""([^""]*)"" của phase ""([^""]*)"" thuộc nhóm ""([^""]*)""$")]
    public async Task HasGroup(string name, string phase, string group) =>
        Assert.Equal(Groups[group], (await SupplementAsync(name, phase)).Group);

    // @BR-f05b-thuc-don-chi-tieu-031
    [Then(@"^thực phẩm bổ sung ""([^""]*)"" của phase ""([^""]*)"" có thời điểm dùng ""([^""]*)""$")]
    public async Task HasTiming(string name, string phase, string timing) =>
        Assert.Equal(timing, (await SupplementAsync(name, phase)).Timing ?? "");

    // @BR-f05b-thuc-don-chi-tieu-032
    [Then(@"^thực phẩm bổ sung ""([^""]*)"" chỉ áp dụng vào ngày tập, không áp dụng ngày nghỉ$")]
    public async Task TrainingDaysOnly(string name) =>
        Assert.Equal("TrainingDays", (await SupplementAsync(name)).Schedule);

    // @BR-f05b-thuc-don-chi-tieu-033
    [Then(@"^thực phẩm bổ sung ""([^""]*)"" áp dụng mỗi ngày, cả ngày tập và ngày nghỉ$")]
    public async Task EveryDay(string name) =>
        Assert.Equal("EveryDay", (await SupplementAsync(name)).Schedule);

    // @BR-f05b-thuc-don-chi-tieu-034
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với thực phẩm bổ sung nhóm ""([^""]*)"" gồm (""[^""]+""(?:, ""[^""]+"")*)$")]
    public async Task DraftWithSupplements(string student, string phase, string group, string list)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student, PhaseApi.Command(phase));
        await menus.SaveSupplementsAsync(phase,
            StepText.Quoted(list).Select(name => new SupplementCommand(name, null, Groups[group], null)).ToList());
    }

    // @BR-f05b-thuc-don-chi-tieu-034 — câu trùng nguyên văn step BR-f05b-thuc-don-chi-tieu-005 (Task 1, đổi thứ tự bữa): scope theo tag Rule
    // để Reqnroll chọn binding này trong Rule BR-034 và binding của Task 1 ở nơi khác
    [When(@"^coach lưu phase với ""([^""]*)"" đứng trước ""([^""]*)""$")]
    [Scope(Tag = "BR-f05b-thuc-don-chi-tieu-034")]
    public async Task MoveBefore(string moved, string anchor)
    {
        var list = (await CurrentAsync()).ToList();
        var item = list.Single(s => s.Name == moved);
        list.Remove(item);
        list.Insert(list.FindIndex(s => s.Name == anchor), item);
        await menus.SaveSupplementsAsync(phases.Phase, list);
    }

    // @BR-f05b-thuc-don-chi-tieu-034
    [Then(@"^khi mở lại phase, nhóm ""([^""]*)"" có thứ tự (""[^""]+""(?:, ""[^""]+"")*)$")]
    public async Task GroupOrder(string group, string list) =>
        Assert.Equal(StepText.Quoted(list),
            (await phases.GetAsync(phases.Phase)).Supplements
                .Where(s => s.Group == Groups[group])
                .OrderBy(s => s.Position)
                .Select(s => s.Name));
}
```

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05b-thuc-don-chi-tieu-028|Category=BR-f05b-thuc-don-chi-tieu-029|Category=BR-f05b-thuc-don-chi-tieu-030|Category=BR-f05b-thuc-don-chi-tieu-031|Category=BR-f05b-thuc-don-chi-tieu-032|Category=BR-f05b-thuc-don-chi-tieu-033|Category=BR-f05b-thuc-don-chi-tieu-034|Category=BR-f05b-thuc-don-chi-tieu-005)&Category!=web&Category!=manual"`
Expected: `Failed: 0` — 18 scenario BR-028…034 Passed (028 ×3, 029 ×4, 030 ×2, 031 ×4, 032 ×2, 033 ×2, 034 ×1) và scenario BR-005 của Task 1 vẫn Passed (không `Ambiguous step definitions`). Nếu Reqnroll báo `Ambiguous` cho câu "đứng trước" (scope không được ưu tiên ở phiên bản đang dùng), bỏ binding `MoveBefore` khỏi file này và sửa binding BR-005 của Task 1 (`PhaseMenuSteps`): nếu phase hiện tại có thực phẩm bổ sung tên `moved` thì gọi `menus.SaveSupplementsAsync` với danh sách đã đổi chỗ như trên, ngược lại giữ logic đổi bữa.

- [ ] **Step 11: Verify tổng**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"` rồi `cd frontend && npm run test:ci`
Expected: build 0 warning; Domain/Application/integration Passed; acceptance: mọi scenario `@api` của Rule BR-f05b-thuc-don-chi-tieu-001…034 Passed; chỉ còn lỗi `No matching step definition found` ở Rule BR-f05b-thuc-don-chi-tieu-035…049 (đúng 32 scenario — BR-035…046: 25, BR-047…049: 7); không lỗi nào khác. Frontend: mọi spec Passed.

- [ ] **Step 12: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/SupplementGroup.cs backend/src/Coaching.Domain/Plans/SupplementDraft.cs backend/src/Coaching.Domain/Plans/PhaseSupplement.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/Plans/PhaseErrors.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseSupplementConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseSupplementTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSupplementApiTests.cs backend/tests/Coaching.Acceptance/Steps/PhaseSupplementSteps.cs backend/tests/Coaching.Acceptance/Support/MenuApi.cs frontend/projects/admin/src/app/plans/plan.models.ts frontend/projects/admin/src/app/plans/plan.models.spec.ts frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts frontend/projects/admin/src/app/plans/session-add.component.spec.ts
git commit -m "$(cat <<'EOF'
feat(plans): phase supplements with group, dose, timing and derived schedule, kept in coach order (BR-f05b-thuc-don-chi-tieu-028..034)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

### Task 6: Chỉ tiêu hoạt động + chỉ số check-in (C# + `target-text.ts`)

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/{ActivityTarget,TargetKind,TargetRule,ActivityTargets,CheckInMetric,CheckInMetrics}.cs`; `frontend/projects/admin/src/app/plans/target-text.ts`, `frontend/projects/admin/src/app/plans/target-text.spec.ts`.
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (`CreateDraft` gán mặc định check-in), `backend/src/Coaching.Application/Plans/{PhaseDtos,PhaseErrors}.cs`, `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs`, `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs`, `frontend/projects/admin/src/app/plans/plan.models.ts`.
- Modify (thêm so với skeleton — skeleton giao "writer tìm chỗ map DomainException, thêm `Field` tối thiểu"): `backend/src/Coaching.Domain/Common/DomainException.cs` (tham số tuỳ chọn `field`), `backend/src/Coaching.Api/Common/GlobalExceptionHandler.cs` (`extensions.field`). Fixture `PhaseDetail` của `frontend/projects/admin/src/app/plans/{phase-editor.component,session-add.component,plan.models}.spec.ts` thêm `targets`/`checkInMetrics` (kiểu `PhaseDetail` đổi).
- Test: `backend/tests/Coaching.Domain.Tests/Plans/{ActivityTargetTests,CheckInMetricsTests}.cs`; `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseTargetApiTests.cs`; `backend/tests/Coaching.Acceptance/Steps/PhaseTargetSteps.cs`; `backend/tests/Coaching.Acceptance/Support/TargetText.cs` (đọc "10.000–12.000", "từ 7 giờ", "3 lít" của living doc → `TargetCommand`).
- Living docs bind: mọi scenario của Rule `@BR-f05b-thuc-don-chi-tieu-035` … `@BR-f05b-thuc-don-chi-tieu-046` (tất cả `@api`). KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes: Task 1 `SavePhaseCommand`/`PhaseDetailDto` extension pattern; F05a `Phase.CreateDraft`.
- Produces:
  ```csharp
  public enum TargetKind { Exact, Range, AtLeast }
  public enum TargetType { Steps, Sleep, Water, Salt }   // declared in TargetRule.cs
  public sealed record TargetRule(TargetType Type, string Label, int Decimals) {
    const decimal StorageMax = 99_999_999.9m; // khả năng lưu của cột (int / decimal(9,1)) — không phải mức trần nghiệp vụ (OQ-16)
    static TargetRule For(TargetType t); // Steps: "bước",0; Sleep: "ngủ",1; Water: "nước",1; Salt: "muối",1
  }
  public sealed record ActivityTarget(TargetKind Kind, decimal From, decimal? To) {
    static ActivityTarget? Create(TargetType type, string? kind, decimal? from, decimal? to); // null kind & null from & null to → null (không đặt)
  } // codes: target.kind_invalid, target.value_required, target.negative, target.range_reversed, target.not_integer, target.precision (vượt StorageMax → target.kind_invalid) — DomainException carries Field = "steps"|"sleep"|"water"|"salt"
  public sealed record ActivityTargets(ActivityTarget? Steps, ActivityTarget? Sleep, ActivityTarget? Water, ActivityTarget? Salt, string? Weight) {
    const int WeightMaxLength = 200; static readonly ActivityTargets Empty;
  } // target.weight_too_long (Field "weight")
  [Flags] public enum CheckInMetric : byte { None = 0, Weight = 1, Steps = 2, Sleep = 4, Adherence = 8, Waist = 16 }
  public enum CheckInFrequency { Daily, Weekly }
  public static class CheckInMetrics {
    const CheckInMetric Default = Weight | Steps | Sleep | Adherence;   // = 15
    static readonly CheckInMetric[] Order = { Weight, Steps, Sleep, Adherence, Waist };
    static CheckInFrequency FrequencyOf(CheckInMetric m);            // Waist → Weekly, others Daily
    static CheckInMetric Parse(IEnumerable<string?> codes);           // unknown/null → checkin.metric_invalid; duplicates OK
  }
  // Phase: ActivityTargets Targets; CheckInMetric CheckInMetrics; void SetTargets(ActivityTargets t); void SetCheckInMetrics(CheckInMetric m); CreateDraft sets CheckInMetrics.Default
  public sealed record TargetCommand(string? Kind, decimal? From, decimal? To);
  public sealed record TargetsCommand(TargetCommand? Steps, TargetCommand? Sleep, TargetCommand? Water, TargetCommand? Salt, string? Weight);
  // SavePhaseCommand += TargetsCommand? Targets, IReadOnlyList<string?>? CheckInMetrics
  public sealed record TargetDto(string Kind, decimal From, decimal? To);
  public sealed record TargetsDto(TargetDto? Steps, TargetDto? Sleep, TargetDto? Water, TargetDto? Salt, string? Weight);
  public sealed record CheckInMetricDto(string Code, string Frequency); // "Weight"…, "Daily"|"Weekly", in CheckInMetrics.Order
  ```
  Error mapping: `target.*` ProblemDetails gets `extensions.field` (`steps|sleep|water|salt|weight`) — extend the DomainException→ProblemDetails mapper minimally (writer: find where F05a maps DomainException, add optional `Field`).
  Infra: `PhaseConfiguration` maps `Targets` via `ComplexProperty` to columns `StepsKind/StepsFrom/StepsTo` (int), `SleepKind/SleepFrom/SleepTo`, `WaterKind/…`, `SaltKind/…` (decimal(9,1)), `WeightTarget`; `CheckInMetrics` tinyint.
  ```ts
  export type TargetKindCode = 'Exact' | 'Range' | 'AtLeast';
  export interface TargetModel { kind: TargetKindCode; from: number; to: number | null; }
  export interface TargetsModel { steps: TargetModel | null; sleep: TargetModel | null; water: TargetModel | null; salt: TargetModel | null; weight: string | null; }
  export type CheckInMetricCode = 'Weight' | 'Steps' | 'Sleep' | 'Adherence' | 'Waist';
  export const CHECKIN_METRICS: { code: CheckInMetricCode; label: string }[]; // Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn, Vòng eo (mỗi tuần)
  // target-text.ts
  export type TargetField = 'steps' | 'sleep' | 'water' | 'salt';
  export type ParseResult = { ok: true; value: TargetModel | null } | { ok: false; error: string };
  export function parseTarget(field: TargetField, text: string): ParseResult; // "" → null; "8000"/"10.000" (steps: "." nghìn), "10.000–12.000", "Từ 7 giờ", "2,5 lít"; "khoảng 5 gram"/"đến 12.000" → error
  export function formatTarget(field: TargetField, t: TargetModel | null): string;  // viết lại đúng mẫu
  ```

**Owns:** `@BR-f05b-thuc-don-chi-tieu-035`, `@BR-f05b-thuc-don-chi-tieu-036`, `@BR-f05b-thuc-don-chi-tieu-037`, `@BR-f05b-thuc-don-chi-tieu-038`, `@BR-f05b-thuc-don-chi-tieu-039`, `@BR-f05b-thuc-don-chi-tieu-040`, `@BR-f05b-thuc-don-chi-tieu-041`, `@BR-f05b-thuc-don-chi-tieu-042`, `@BR-f05b-thuc-don-chi-tieu-043`, `@BR-f05b-thuc-don-chi-tieu-044`, `@BR-f05b-thuc-don-chi-tieu-045`, `@BR-f05b-thuc-don-chi-tieu-046` | `@ADR-f05b-thuc-don-chi-tieu-009`, `@ADR-f05b-thuc-don-chi-tieu-010`

**Lệch / Giả định của task (giữ khi implement):**
- `PhaseErrors.cs` không thêm lỗi: mọi mã `target.*` / `checkin.*` là `DomainException` (400) như tech-design; file được liệt kê trong skeleton chỉ để giữ thứ tự sửa, Task 6 không chạm.
- `DomainException` thêm tham số tuỳ chọn `field` (mặc định null) — mọi chỗ gọi cũ giữ nguyên; `GlobalExceptionHandler` chỉ ghi `extensions.field` khi có.
- Tên property `Phase.CheckInMetrics` trùng tên lớp tĩnh `CheckInMetrics` ⇒ trong `Phase` gọi lớp tĩnh bằng `global::Coaching.Domain.Plans.CheckInMetrics`; trong Application dựng DTO ở `CheckInMetricDto.ListFrom` (record không có member trùng tên).
- EF: **không** `HasDefaultValue` cho `CheckInMetrics` (EF sẽ bỏ qua giá trị CLR mặc định `None = 0` ⇒ "bỏ chọn hết" thành 15). DB `DEFAULT 15` (Task 1) chỉ phục vụ dòng có trước F05b (NFR-003, OQ-20).
- `Targets` là complex type bắt buộc (luôn khác null, `ActivityTargets.Empty`), 4 chỉ tiêu con là complex type **tuỳ chọn** (EF Core 10, nhận theo nullable `ActivityTarget?`; cột `Kind`/`From` NULL ⇔ không đặt). `StepsFrom/StepsTo` cột `int` ⇒ `HasConversion<int>()`; còn lại `decimal(9,1)`.
- Acceptance không thêm `MenuApi.SaveTargetsAsync/SaveCheckInAsync` (skeleton gợi ý): step gọi thẳng `PhaseApi.TrySaveAsync(..., c => c with { Targets = … })` — không task nào khác dùng hai helper này.
- Chữ ↔ cấu trúc: bước không có chữ đơn vị ("10.000–12.000", "Từ 10.000"); ngủ/nước/muối có đơn vị ("Từ 7 giờ", "2–3 lít", "0 gram"); số dùng dấu phẩy thập phân, chỉ bước có dấu chấm nghìn (prototype `AdSoanGiaoAn` ô `#st` = "10.000–12.000", ô `#sl` = "Từ 7 giờ").

Ghi chú bind step (regex neo `^…$`; trường chỉ tiêu luôn là nhóm `(bước|ngủ|nước|muối)` để không đè câu "chỉ tiêu cân nặng …" và "chỉ tiêu chỉ được tối đa …"):

| Step trong living doc | Binding |
|---|---|
| `học viên "…" có phase nháp "…"` | F05a `PhaseSteps` (có sẵn) |
| `học viên "…" có phase nháp "…" chưa có chỉ tiêu` / `… với chỉ số check-in mặc định` | **mới** `PhaseTargetSteps.DraftWithoutTargets` / `DraftWithDefaultCheckIn` |
| `coach lưu phase đó` | Task 1 `PhaseMenuSteps` (BR-f05b-thuc-don-chi-tieu-007 dùng trước) — reuse |
| `học viên "…" đang coaching` / `coach tạo phase "…" cho học viên đó` | F05a `PhaseSteps` (có sẵn) |
| `coach chỉ đặt chỉ tiêu bước 10.000–12.000 cho phase đó`, `coach đặt chỉ tiêu <x> là "<v>" cho phase đó`, `coach đặt chỉ tiêu bước chỉ có "<v>" cho phase đó`, `coach đặt chỉ tiêu cân nặng "<v>" cho phase đó`, `… dài 201 ký tự …` | **mới** `OnlyStepsTarget`, `SetTarget`, `SetOnlyTo`, `SetWeight`, `SetLongWeight` |
| `coach chọn chỉ số check-in của phase đó là "A" và "B"`, `coach bỏ chọn mọi chỉ số check-in của phase đó`, `coach chọn chỉ số check-in "A" cho phase đó`, `coach lưu phase đó với "A" bỏ chọn và "B" được chọn thêm` | **mới** `ChooseTwo`, `ChooseNone`, `ChooseOne`, `SwapMetric` |
| `phase "…" có chỉ tiêu …` (5 câu Then), `phase không được lưu vì …` (6 câu) | **mới** |
| `học viên phải check-in đúng hai chỉ số …`, `… không phải check-in chỉ số nào`, `học viên check-in "…" mỗi (ngày|tuần) …`, `chỉ số check-in của phase "…" là …` | **mới** |
| `học viên đó đã kết thúc coaching` / `phase không được lưu vì học viên đã kết thúc coaching` (BR-048, Task 7) | F05a `PhaseDraftSteps` (có sẵn) |

- [ ] **Step 1: Viết domain test cho chỉ tiêu và chỉ số check-in**

`backend/tests/Coaching.Domain.Tests/Plans/ActivityTargetTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class ActivityTargetTests
{
    private static DomainException ErrorOf(Action action) => Assert.Throws<DomainException>(action);

    // @BR-f05b-thuc-don-chi-tieu-035: không đặt gì → không có chỉ tiêu; mọi chỉ tiêu đều không bắt buộc
    [Fact]
    public void BR035_Every_target_is_optional()
    {
        Assert.Null(ActivityTarget.Create(TargetType.Steps, null, null, null));
        var phase = PhaseTests.Draft();

        phase.SetTargets(ActivityTargets.Create(
            ActivityTarget.Create(TargetType.Steps, "Range", 10000, 12000), null, null, null, null));
        Assert.Equal(new ActivityTarget(TargetKind.Range, 10000, 12000), phase.Targets.Steps);
        Assert.True(phase.Targets is { Sleep: null, Water: null, Salt: null, Weight: null });

        phase.SetTargets(ActivityTargets.Empty);
        Assert.Equal(ActivityTargets.Empty, phase.Targets);
    }

    // @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-046: phase mới chưa có chỉ tiêu nào
    [Fact]
    public void BR035_New_phase_has_no_targets()
    {
        Assert.Equal(ActivityTargets.Empty, PhaseTests.Draft().Targets);
    }

    // @BR-f05b-thuc-don-chi-tieu-036 @ADR-f05b-thuc-don-chi-tieu-009: một số / khoảng từ–đến / chỉ có "từ"
    [Theory]
    [InlineData(TargetType.Water, "Exact", 3, null)]
    [InlineData(TargetType.Steps, "Range", 10000, 12000)]
    [InlineData(TargetType.Sleep, "AtLeast", 7, null)]
    public void BR036_Target_is_a_number_a_range_or_from_only(TargetType type, string kind, int from, int? to)
    {
        var target = ActivityTarget.Create(type, kind, from, to)!;

        Assert.Equal((Enum.Parse<TargetKind>(kind), (decimal)from, (decimal?)to), (target.Kind, target.From, target.To));
    }

    // @BR-f05b-thuc-don-chi-tieu-036: chỉ có "đến" (thiếu "từ"), khoảng thiếu "đến" → value_required; mã kiểu lạ, một số mà
    // có "đến" → kind_invalid; lỗi mang trường để web đặt cạnh ô
    [Theory]
    [InlineData(null, null, 12000, "target.value_required", "Chỉ tiêu bước: nhập giá trị \"từ\".")]
    [InlineData("Range", null, 12000, "target.value_required", "Chỉ tiêu bước: nhập giá trị \"từ\".")]
    [InlineData("Range", 10000, null, "target.value_required", "Chỉ tiêu bước: nhập giá trị \"từ\".")]
    [InlineData("AtLeast", null, null, "target.value_required", "Chỉ tiêu bước: nhập giá trị \"từ\".")]
    [InlineData("Exact", 8000, 9000, "target.kind_invalid", "Chỉ tiêu bước không hợp lệ.")]
    [InlineData("AtMost", 8000, null, "target.kind_invalid", "Chỉ tiêu bước không hợp lệ.")]
    [InlineData("exact", 8000, null, "target.kind_invalid", "Chỉ tiêu bước không hợp lệ.")]
    [InlineData("1", 8000, null, "target.kind_invalid", "Chỉ tiêu bước không hợp lệ.")]
    public void BR036_Malformed_target_is_rejected(string? kind, int? from, int? to, string code, string message)
    {
        var error = ErrorOf(() => ActivityTarget.Create(TargetType.Steps, kind, from, to));

        Assert.Equal((code, message, "steps"), (error.Code, error.Message, error.Field));
    }

    // @BR-f05b-thuc-don-chi-tieu-037: 0 được, âm (kể cả "đến" âm) không
    [Fact]
    public void BR037_Values_cannot_be_negative()
    {
        Assert.Equal(0m, ActivityTarget.Create(TargetType.Salt, "Exact", 0, null)!.From);

        var error = ErrorOf(() => ActivityTarget.Create(TargetType.Water, "Exact", -1, null));
        Assert.Equal(("target.negative", "Chỉ tiêu nước không được âm.", "water"), (error.Code, error.Message, error.Field));
        Assert.Equal("target.negative", ErrorOf(() => ActivityTarget.Create(TargetType.Sleep, "Range", -2, -1)).Code);
    }

    // @BR-f05b-thuc-don-chi-tieu-038: từ = đến được; từ > đến không
    [Fact]
    public void BR038_From_cannot_exceed_to()
    {
        Assert.Equal(new ActivityTarget(TargetKind.Range, 8, 8), ActivityTarget.Create(TargetType.Sleep, "Range", 8, 8));

        var error = ErrorOf(() => ActivityTarget.Create(TargetType.Steps, "Range", 12000, 10000));
        Assert.Equal(("target.range_reversed", "Chỉ tiêu bước: \"từ\" đang lớn hơn \"đến\"."), (error.Code, error.Message));
    }

    // @BR-f05b-thuc-don-chi-tieu-039: bước là số nguyên
    [Fact]
    public void BR039_Steps_must_be_whole()
    {
        var error = ErrorOf(() => ActivityTarget.Create(TargetType.Steps, "Exact", 8000.5m, null));

        Assert.Equal(("target.not_integer", "Chỉ tiêu bước là số nguyên.", "steps"), (error.Code, error.Message, error.Field));
        Assert.Equal("target.not_integer", ErrorOf(() => ActivityTarget.Create(TargetType.Steps, "Range", 8000, 9000.5m)).Code);
    }

    // @BR-f05b-thuc-don-chi-tieu-040: ngủ/nước/muối tối đa 1 chữ số thập phân (OQ-16)
    [Theory]
    [InlineData(TargetType.Sleep, "AtLeast", "7.5")]
    [InlineData(TargetType.Water, "Exact", "2.5")]
    public void BR040_One_decimal_place_is_accepted(TargetType type, string kind, string value)
    {
        var from = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(from, ActivityTarget.Create(type, kind, from, null)!.From);
    }

    // @BR-f05b-thuc-don-chi-tieu-040
    [Fact]
    public void BR040_Two_decimal_places_are_rejected()
    {
        var error = ErrorOf(() => ActivityTarget.Create(TargetType.Salt, "Exact", 2.25m, null));

        Assert.Equal(("target.precision", "Chỉ tiêu muối tối đa 1 chữ số thập phân.", "salt"), (error.Code, error.Message, error.Field));
    }

    // @BR-f05b-thuc-don-chi-tieu-041: không có mức trần nghiệp vụ (OQ-16) — giá trị lớn vẫn lưu được
    [Theory]
    [InlineData(TargetType.Steps, "150000")]
    [InlineData(TargetType.Sleep, "30")]
    [InlineData(TargetType.Water, "21")]
    [InlineData(TargetType.Salt, "60.5")]
    public void BR041_Large_values_are_accepted_without_a_cap(TargetType type, string value)
    {
        var to = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(to, ActivityTarget.Create(type, "Range", 0, to)!.To);
    }

    // Vượt khả năng lưu của cột (int / decimal(9,1)) là dữ liệu không hợp lệ, không phải mức trần nghiệp vụ
    [Theory]
    [InlineData(TargetType.Steps, "steps")]
    [InlineData(TargetType.Water, "water")]
    public void Values_beyond_storage_are_rejected_as_invalid(TargetType type, string field)
    {
        var error = ErrorOf(() => ActivityTarget.Create(type, "Exact", 100_000_000m, null));

        Assert.Equal(("target.kind_invalid", field), (error.Code, error.Field));
    }

    // @BR-f05b-thuc-don-chi-tieu-042: cân nặng chữ tự do, bỏ khoảng trắng đầu/cuối, trống = không đặt, tối đa 200
    [Fact]
    public void BR042_Weight_target_is_free_text_up_to_200_characters()
    {
        Assert.Equal("Giảm 0,2–0,3 kg/tuần", ActivityTargets.Create(null, null, null, null, "  Giảm 0,2–0,3 kg/tuần ").Weight);
        Assert.Null(ActivityTargets.Create(null, null, null, null, "   ").Weight);
        Assert.Equal(200, ActivityTargets.Create(null, null, null, null, new string('k', 200)).Weight!.Length);

        var error = ErrorOf(() => ActivityTargets.Create(null, null, null, null, new string('k', 201)));
        Assert.Equal(("target.weight_too_long", "Chỉ tiêu cân nặng tối đa 200 ký tự.", "weight"), (error.Code, error.Message, error.Field));
    }

    // @ADR-f05b-thuc-don-chi-tieu-009: Phase.SetTargets kiểm lại bất biến (giá trị dựng thẳng bằng constructor) — lỗi thì giữ cũ
    [Fact]
    public void ADR009_SetTargets_rechecks_and_keeps_the_old_targets_on_error()
    {
        var phase = PhaseTests.Draft();
        var kept = ActivityTargets.Create(ActivityTarget.Create(TargetType.Steps, "Exact", 8000, null), null, null, null, "Giữ cân");
        phase.SetTargets(kept);

        Assert.Equal("target.negative", ErrorOf(() => phase.SetTargets(
            new ActivityTargets(null, null, new ActivityTarget(TargetKind.Exact, -1, null), null, null))).Code);
        Assert.Equal("target.kind_invalid", ErrorOf(() => phase.SetTargets(
            new ActivityTargets(new ActivityTarget(TargetKind.AtLeast, 8000, 9000), null, null, null, null))).Code);
        Assert.Equal("target.weight_too_long", ErrorOf(() => phase.SetTargets(
            new ActivityTargets(null, null, null, null, new string('k', 201)))).Code);

        Assert.Equal(kept, phase.Targets);
    }
}
```

`backend/tests/Coaching.Domain.Tests/Plans/CheckInMetricsTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class CheckInMetricsTests
{
    // @BR-f05b-thuc-don-chi-tieu-043 @ADR-f05b-thuc-don-chi-tieu-010: tập con bất kỳ của 5 chỉ số, kể cả rỗng; mã trùng không sao
    [Fact]
    public void BR043_Metrics_are_any_subset_of_the_five()
    {
        Assert.Equal(CheckInMetric.Weight | CheckInMetric.Waist, CheckInMetrics.Parse(["Weight", "Waist", "Weight"]));
        Assert.Equal(CheckInMetric.None, CheckInMetrics.Parse([]));
        Assert.Equal((CheckInMetric)31, CheckInMetrics.Parse(["Weight", "Steps", "Sleep", "Adherence", "Waist"]));

        var phase = PhaseTests.Draft();
        phase.SetCheckInMetrics(CheckInMetric.None);
        Assert.Equal(CheckInMetric.None, phase.CheckInMetrics);
    }

    // @BR-f05b-thuc-don-chi-tieu-043: mã ngoài 5 mã (kể cả sai hoa/thường, null, số) → checkin.metric_invalid
    [Theory]
    [InlineData("Water")]
    [InlineData("weight")]
    [InlineData("1")]
    [InlineData(null)]
    public void BR043_Unknown_metric_is_rejected(string? code)
    {
        var error = Assert.Throws<DomainException>(() => CheckInMetrics.Parse(["Weight", code]));

        Assert.Equal(("checkin.metric_invalid", "Chỉ số check-in không hợp lệ."), (error.Code, error.Message));
    }

    // @BR-f05b-thuc-don-chi-tieu-043: giá trị cờ ngoài 5 bit cũng bị chặn trong aggregate, phase giữ cũ
    [Fact]
    public void BR043_Phase_rejects_flags_outside_the_five_metrics()
    {
        var phase = PhaseTests.Draft();

        Assert.Equal("checkin.metric_invalid",
            Assert.Throws<DomainException>(() => phase.SetCheckInMetrics((CheckInMetric)32)).Code);
        Assert.Equal(CheckInMetrics.Default, phase.CheckInMetrics);
    }

    // @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045: Vòng eo mỗi tuần, còn lại mỗi ngày
    [Theory]
    [InlineData(CheckInMetric.Weight, CheckInFrequency.Daily)]
    [InlineData(CheckInMetric.Steps, CheckInFrequency.Daily)]
    [InlineData(CheckInMetric.Sleep, CheckInFrequency.Daily)]
    [InlineData(CheckInMetric.Adherence, CheckInFrequency.Daily)]
    [InlineData(CheckInMetric.Waist, CheckInFrequency.Weekly)]
    public void BR044_BR045_Frequency_of_each_metric(CheckInMetric metric, CheckInFrequency frequency)
    {
        Assert.Equal(frequency, CheckInMetrics.FrequencyOf(metric));
    }

    // @BR-f05b-thuc-don-chi-tieu-046 @ADR-f05b-thuc-don-chi-tieu-010: phase mới = Cân nặng, Bước, Ngủ, Tuân thủ (15); Vòng eo chưa chọn
    [Fact]
    public void BR046_New_phase_has_the_four_default_metrics()
    {
        var phase = PhaseTests.Draft();

        Assert.Equal(CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Sleep | CheckInMetric.Adherence, phase.CheckInMetrics);
        Assert.Equal(15, (int)CheckInMetrics.Default);
        Assert.False(phase.CheckInMetrics.HasFlag(CheckInMetric.Waist));
        Assert.Equal(new[] { CheckInMetric.Weight, CheckInMetric.Steps, CheckInMetric.Sleep, CheckInMetric.Adherence, CheckInMetric.Waist },
            CheckInMetrics.Order);
    }
}
```

- [ ] **Step 2: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans.ActivityTargetTests|FullyQualifiedName~Coaching.Domain.Tests.Plans.CheckInMetricsTests"`
Expected: FAIL — build error `CS0246: The type or namespace name 'ActivityTarget' could not be found` (và `TargetType`, `CheckInMetric`, `CheckInMetrics`…).

- [ ] **Step 3: Viết value object chỉ tiêu, chỉ số check-in, `Field` của `DomainException`, sửa `Phase`**

`backend/src/Coaching.Domain/Common/DomainException.cs` — thay toàn bộ file:
```csharp
namespace Coaching.Domain.Common;

/// <summary>
/// Vi phạm business rule. <see cref="Code"/> nên gắn mã BR-xx khi có. <see cref="Field"/> (tuỳ chọn) là ô gây lỗi để web đặt
/// câu báo cạnh ô (vd. chỉ tiêu "steps" — @ADR-f05b-thuc-don-chi-tieu-009).
/// </summary>
public sealed class DomainException(string code, string message, string? field = null) : Exception(message)
{
    public string Code { get; } = code;

    public string? Field { get; } = field;
}
```

`backend/src/Coaching.Domain/Plans/TargetKind.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @BR-f05b-thuc-don-chi-tieu-036 @ADR-f05b-thuc-don-chi-tieu-009: một số (Exact), khoảng có cả "từ" và "đến" (Range), khoảng chỉ có
/// "từ" (AtLeast). Không có kiểu "chỉ có đến".
/// </summary>
public enum TargetKind
{
    Exact,
    Range,
    AtLeast,
}
```

`backend/src/Coaching.Domain/Plans/TargetRule.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>Bốn chỉ tiêu dạng số của phase.</summary>
public enum TargetType
{
    Steps,
    Sleep,
    Water,
    Salt,
}

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009: luật của từng loại chỉ tiêu — tên trong câu báo, số chữ số thập phân. Không có mức trần (OQ-16).
/// <see cref="Check"/> là nơi DUY NHẤT kiểm một <see cref="ActivityTarget"/> (khi tạo và khi Phase.SetTargets).
/// </summary>
public sealed record TargetRule(TargetType Type, string Label, int Decimals)
{
    /// <summary>
    /// Khả năng lưu của cột (bước int, ngủ/nước/muối decimal(9,1)) — giới hạn kỹ thuật, KHÔNG phải mức trần nghiệp vụ
    /// (@BR-f05b-thuc-don-chi-tieu-041: không có mức tối đa). Vượt mức này là dữ liệu không hợp lệ.
    /// </summary>
    public const decimal StorageMax = 99_999_999.9m;

    // @BR-f05b-thuc-don-chi-tieu-039 @BR-f05b-thuc-don-chi-tieu-040
    private static readonly TargetRule Steps = new(TargetType.Steps, "bước", 0);
    private static readonly TargetRule Sleep = new(TargetType.Sleep, "ngủ", 1);
    private static readonly TargetRule Water = new(TargetType.Water, "nước", 1);
    private static readonly TargetRule Salt = new(TargetType.Salt, "muối", 1);

    /// <summary>Tên trường trong <c>extensions.field</c> của ProblemDetails: steps | sleep | water | salt.</summary>
    public string Field => Type.ToString().ToLowerInvariant();

    public static TargetRule For(TargetType type) => type switch
    {
        TargetType.Steps => Steps,
        TargetType.Sleep => Sleep,
        TargetType.Water => Water,
        TargetType.Salt => Salt,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public DomainException Error(string code, string message) => new(code, message, Field);

    public DomainException ValueRequired() => Error("target.value_required", $"Chỉ tiêu {Label}: nhập giá trị \"từ\".");

    public DomainException KindInvalid() => Error("target.kind_invalid", $"Chỉ tiêu {Label} không hợp lệ.");

    /// <summary>Kiểm trọn một chỉ tiêu: dạng ↔ "đến", rồi từng giá trị (âm → số nguyên/thập phân → khả năng lưu), rồi "từ" ≤ "đến".</summary>
    public void Check(ActivityTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);

        // @BR-f05b-thuc-don-chi-tieu-036: khoảng phải có "đến"; một số / chỉ có "từ" thì không có "đến"
        switch (target.Kind)
        {
            case TargetKind.Range when target.To is null:
                throw ValueRequired();
            case TargetKind.Exact or TargetKind.AtLeast when target.To is not null:
                throw KindInvalid();
            case not (TargetKind.Exact or TargetKind.Range or TargetKind.AtLeast):
                throw KindInvalid();
        }

        CheckValue(target.From);
        if (target.To is { } to)
            CheckValue(to);

        // @BR-f05b-thuc-don-chi-tieu-038
        if (target.To is { } upper && target.From > upper)
            throw Error("target.range_reversed", $"Chỉ tiêu {Label}: \"từ\" đang lớn hơn \"đến\".");
    }

    private void CheckValue(decimal value)
    {
        // @BR-f05b-thuc-don-chi-tieu-037
        if (value < 0)
            throw Error("target.negative", $"Chỉ tiêu {Label} không được âm.");

        if (decimal.Round(value, Decimals) != value)
        {
            // @BR-f05b-thuc-don-chi-tieu-039
            if (Decimals == 0)
                throw Error("target.not_integer", "Chỉ tiêu bước là số nguyên.");
            // @BR-f05b-thuc-don-chi-tieu-040
            throw Error("target.precision", $"Chỉ tiêu {Label} tối đa 1 chữ số thập phân.");
        }

        // @BR-f05b-thuc-don-chi-tieu-041: không có mức trần nghiệp vụ; chỉ chặn giá trị vượt khả năng lưu của cột (dữ liệu không hợp lệ)
        if (value > StorageMax)
            throw KindInvalid();
    }
}
```

`backend/src/Coaching.Domain/Plans/ActivityTarget.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-036: chỉ tiêu bước/ngủ/nước/muối — một số (<see cref="To"/> null), khoảng
/// từ–đến, hoặc chỉ có "từ" (<see cref="To"/> null). Lưu thành cột {Loại}Kind/From/To trên Phases.
/// </summary>
public sealed record ActivityTarget(TargetKind Kind, decimal From, decimal? To)
{
    /// <summary>
    /// Dựng từ dữ liệu coach gửi. Kiểu, "từ", "đến" đều null = không đặt chỉ tiêu (@BR-f05b-thuc-don-chi-tieu-035).
    /// Kiểu là mã chính xác "Exact" | "Range" | "AtLeast" (phân biệt hoa/thường, không nhận số).
    /// </summary>
    public static ActivityTarget? Create(TargetType type, string? kind, decimal? from, decimal? to)
    {
        var rule = TargetRule.For(type);
        if (kind is null && from is null && to is null)
            return null; // @BR-f05b-thuc-don-chi-tieu-035

        // @BR-f05b-thuc-don-chi-tieu-036: thiếu "từ" (vd. chỉ có "đến 12.000") → nhập giá trị "từ"
        if (from is not { } start)
            throw rule.ValueRequired();

        var parsed = kind switch
        {
            "Exact" => TargetKind.Exact,
            "Range" => TargetKind.Range,
            "AtLeast" => TargetKind.AtLeast,
            _ => throw rule.KindInvalid(),
        };

        var target = new ActivityTarget(parsed, start, to);
        rule.Check(target);
        return target;
    }
}
```

`backend/src/Coaching.Domain/Plans/ActivityTargets.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035: chỉ tiêu hoạt động của phase — mọi phần không bắt buộc (null = chưa
/// đặt). Cân nặng là chữ tự do (@BR-f05b-thuc-don-chi-tieu-042). Complex type trên dòng Phases (EF).
/// </summary>
public sealed record ActivityTargets(ActivityTarget? Steps, ActivityTarget? Sleep, ActivityTarget? Water, ActivityTarget? Salt, string? Weight)
{
    public const int WeightMaxLength = 200;

    public static readonly ActivityTargets Empty = new(null, null, null, null, null);

    // EF dựng complex type qua constructor không tham số rồi gán thuộc tính (constructor vị trí nhận complex type con)
    private ActivityTargets() : this(null, null, null, null, null) { }

    /// <summary>Dựng từ dữ liệu coach gửi: cân nặng bỏ khoảng trắng đầu/cuối, trống → null; kiểm trọn trước khi trả.</summary>
    public static ActivityTargets Create(ActivityTarget? steps, ActivityTarget? sleep, ActivityTarget? water, ActivityTarget? salt,
        string? weight)
    {
        var text = string.IsNullOrWhiteSpace(weight) ? null : weight.Trim();
        var targets = new ActivityTargets(steps, sleep, water, salt, text);
        targets.Check();
        return targets;
    }

    /// <summary>Kiểm trọn: 4 chỉ tiêu số theo <see cref="TargetRule"/>, cân nặng ≤ 200.</summary>
    internal void Check()
    {
        foreach (var (type, target) in new[]
                 {
                     (TargetType.Steps, Steps), (TargetType.Sleep, Sleep), (TargetType.Water, Water), (TargetType.Salt, Salt),
                 })
        {
            if (target is not null)
                TargetRule.For(type).Check(target);
        }

        // @BR-f05b-thuc-don-chi-tieu-042
        if (Weight is { Length: > WeightMaxLength })
            throw new DomainException("target.weight_too_long", $"Chỉ tiêu cân nặng tối đa {WeightMaxLength} ký tự.", "weight");
    }
}
```

`backend/src/Coaching.Domain/Plans/CheckInMetric.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: chỉ số học viên phải check-in — tập cờ, lưu cột tinyint
/// Phases.CheckInMetrics (0…31).
/// </summary>
[Flags]
public enum CheckInMetric : byte
{
    None = 0,
    Weight = 1,
    Steps = 2,
    Sleep = 4,
    Adherence = 8,
    Waist = 16,
}

/// <summary>@BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045: tần suất check-in của một chỉ số.</summary>
public enum CheckInFrequency
{
    Daily,
    Weekly,
}
```

`backend/src/Coaching.Domain/Plans/CheckInMetrics.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>@ADR-f05b-thuc-don-chi-tieu-010: mặc định, thứ tự hiển thị, tần suất và đọc mã của chỉ số check-in.</summary>
public static class CheckInMetrics
{
    /// <summary>@BR-f05b-thuc-don-chi-tieu-046: phase mới — Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn (= 15, cũng là DEFAULT của cột).</summary>
    public const CheckInMetric Default = CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Sleep | CheckInMetric.Adherence;

    /// <summary>Mọi chỉ số hợp lệ (= 31).</summary>
    public const CheckInMetric All = Default | CheckInMetric.Waist;

    public static readonly CheckInMetric[] Order =
        [CheckInMetric.Weight, CheckInMetric.Steps, CheckInMetric.Sleep, CheckInMetric.Adherence, CheckInMetric.Waist];

    // @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045
    public static CheckInFrequency FrequencyOf(CheckInMetric metric) =>
        metric == CheckInMetric.Waist ? CheckInFrequency.Weekly : CheckInFrequency.Daily;

    /// <summary>@BR-f05b-thuc-don-chi-tieu-043: mảng mã ("Weight"…) → tập cờ; mã lạ/null → checkin.metric_invalid; trùng mã không sao.</summary>
    public static CheckInMetric Parse(IEnumerable<string?> codes)
    {
        ArgumentNullException.ThrowIfNull(codes);
        var result = CheckInMetric.None;
        foreach (var code in codes)
        {
            var metric = Order.FirstOrDefault(m => string.Equals(m.ToString(), code, StringComparison.Ordinal));
            if (metric == CheckInMetric.None)
                throw Invalid();
            result |= metric;
        }
        return result;
    }

    internal static DomainException Invalid() => new("checkin.metric_invalid", "Chỉ số check-in không hợp lệ.");
}
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — 4 chỗ sửa:

1. Thêm 2 thuộc tính ngay sau `public byte[] Version { get; private set; } = [];`:
```csharp
    /// <summary>@ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035: chỉ tiêu hoạt động; phase mới/phase cũ = chưa đặt gì.</summary>
    public ActivityTargets Targets { get; private set; } = ActivityTargets.Empty;

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: chỉ số học viên phải check-in.</summary>
    public CheckInMetric CheckInMetrics { get; private set; }
```

2. Trong `CreateDraft`, object initializer thêm dòng sau `Status = PhaseStatus.Draft,` (property `CheckInMetrics` trùng tên lớp tĩnh nên gọi lớp bằng tên đầy đủ):
```csharp
            // @BR-f05b-thuc-don-chi-tieu-046 @ADR-f05b-thuc-don-chi-tieu-010: Cân nặng, Bước, Ngủ, Tuân thủ; Vòng eo chưa chọn
            CheckInMetrics = global::Coaching.Domain.Plans.CheckInMetrics.Default,
```

3. Thêm 2 method ngay trước method `SessionOn`:
```csharp
    /// <summary>
    /// @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035 … @BR-f05b-thuc-don-chi-tieu-042:
    /// thay trọn chỉ tiêu; kiểm lại mọi luật (giá trị có thể dựng thẳng bằng constructor) rồi mới ghi — lỗi thì giữ cũ.
    /// </summary>
    public void SetTargets(ActivityTargets targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        targets.Check();
        Targets = targets;
    }

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: tập con (có thể rỗng) của 5 chỉ số; cờ lạ → lỗi, giữ cũ.</summary>
    public void SetCheckInMetrics(CheckInMetric metrics)
    {
        if ((metrics & ~global::Coaching.Domain.Plans.CheckInMetrics.All) != 0)
            throw global::Coaching.Domain.Plans.CheckInMetrics.Invalid();
        CheckInMetrics = metrics;
    }
```

- [ ] **Step 4: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Plans"`
Expected: PASS — `ActivityTargetTests` 29 test (8 Fact + Theory 3 + 8 + 2 + 4 + 4 dòng) và `CheckInMetricsTests` 12, cùng mọi test `Plans` của F05a/Task 1–5 vẫn Passed; build 0 warning.

- [ ] **Step 5: Viết integration test cho chỉ tiêu và chỉ số check-in qua API**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseTargetApiTests.cs`:
```csharp
using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseTargetApiTests(ApiFactory factory)
{
    private static readonly TargetsCommand Full = new(
        new TargetCommand("Range", 10000, 12000), new TargetCommand("AtLeast", 7.5m, null), new TargetCommand("Exact", 3, null),
        new TargetCommand("Exact", 0, null), "Giảm 0,2–0,3 kg/tuần");

    private async Task<(HttpClient Admin, PhaseDetailDto Phase)> NewPhaseAsync()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        return (admin, await PhaseRequests.CreateAsync(admin, student.Id));
    }

    private static async Task<string?> FieldAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("field", out var field) ? field.GetString() : null;
    }

    // @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-036 @BR-f05b-thuc-don-chi-tieu-042 @ADR-f05b-thuc-don-chi-tieu-009:
    // PUT targets → GET trả đúng dạng cấu trúc; cột trên Phases (StepsFrom int, Sleep decimal(9,1)); gửi targets rỗng → xoá hết
    [Fact]
    public async Task BR036_Targets_round_trip_as_structured_values()
    {
        var (admin, created) = await NewPhaseAsync();

        var saved = await PhaseRequests.SaveOkAsync(admin, created, c => c with { Targets = Full });

        Assert.Equal(new TargetsDto(new TargetDto("Range", 10000, 12000), new TargetDto("AtLeast", 7.5m, null),
            new TargetDto("Exact", 3, null), new TargetDto("Exact", 0, null), "Giảm 0,2–0,3 kg/tuần"), saved.Targets);
        Assert.Equivalent(saved, await PhaseRequests.GetAsync(admin, created.Id), strict: true);
        Assert.Equal(1, await PhaseRequests.CountAsync(factory, $"""
            SELECT COUNT(*) AS [Value] FROM [Phases] WHERE [Id] = {created.Id}
              AND [StepsKind] = 'Range' AND [StepsFrom] = 10000 AND [StepsTo] = 12000
              AND [SleepKind] = 'AtLeast' AND [SleepFrom] = 7.5 AND [SleepTo] IS NULL
              AND [WaterKind] = 'Exact' AND [WaterFrom] = 3 AND [SaltFrom] = 0 AND [WeightTarget] = N'Giảm 0,2–0,3 kg/tuần'
            """));

        var cleared = await PhaseRequests.SaveOkAsync(admin, saved, c => c with
        {
            Targets = new TargetsCommand(null, null, null, null, "  "),
        });
        Assert.Equal(new TargetsDto(null, null, null, null, null), cleared.Targets);
    }

    // @ADR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-035: targets/checkInMetrics null = giữ nguyên (body F05a vẫn hợp lệ)
    [Fact]
    public async Task ADR002_Null_targets_and_metrics_keep_what_is_saved()
    {
        var (admin, created) = await NewPhaseAsync();
        var saved = await PhaseRequests.SaveOkAsync(admin, created, c => c with { Targets = Full, CheckInMetrics = ["Waist"] });

        var again = await PhaseRequests.SaveOkAsync(admin, saved, c => c with { Goal = "Giảm mỡ" });

        Assert.Equal(saved.Targets, again.Targets);
        Assert.Equal(new[] { new CheckInMetricDto("Waist", "Weekly") }, again.CheckInMetrics);
        Assert.Equal("Giảm mỡ", again.Goal);
    }

    // @BR-f05b-thuc-don-chi-tieu-036 … @BR-f05b-thuc-don-chi-tieu-042: 400 đúng mã, câu chữ, extensions.field; phase giữ nguyên
    [Fact]
    public async Task BR036_BR042_Invalid_targets_are_rejected_with_the_field()
    {
        var (admin, created) = await NewPhaseAsync();
        var none = new TargetsCommand(null, null, null, null, null);
        var cases = new (TargetsCommand Targets, string Code, string Field, string Title)[]
        {
            (none with { Steps = new TargetCommand(null, null, 12000) }, "target.value_required", "steps", "Chỉ tiêu bước: nhập giá trị \"từ\"."),
            (none with { Sleep = new TargetCommand("Between", 7, 8) }, "target.kind_invalid", "sleep", "Chỉ tiêu ngủ không hợp lệ."),
            (none with { Water = new TargetCommand("Exact", -1, null) }, "target.negative", "water", "Chỉ tiêu nước không được âm."),
            (none with { Steps = new TargetCommand("Range", 12000, 10000) }, "target.range_reversed", "steps", "Chỉ tiêu bước: \"từ\" đang lớn hơn \"đến\"."),
            (none with { Steps = new TargetCommand("Exact", 8000.5m, null) }, "target.not_integer", "steps", "Chỉ tiêu bước là số nguyên."),
            (none with { Salt = new TargetCommand("Exact", 2.25m, null) }, "target.precision", "salt", "Chỉ tiêu muối tối đa 1 chữ số thập phân."),
            (none with { Water = new TargetCommand("Exact", 100_000_000m, null) }, "target.kind_invalid", "water", "Chỉ tiêu nước không hợp lệ."),
            (none with { Weight = new string('k', 201) }, "target.weight_too_long", "weight", "Chỉ tiêu cân nặng tối đa 200 ký tự."),
        };

        foreach (var (targets, code, field, title) in cases)
        {
            var response = await PhaseRequests.SaveAsync(admin, created.Id, PhaseRequests.SaveCommand(created) with { Targets = targets });
            await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
            Assert.Equal(title, await PhaseRequests.TitleAsync(response));
            Assert.Equal(field, await FieldAsync(response));
        }

        Assert.Equivalent(created, await PhaseRequests.GetAsync(admin, created.Id), strict: true);
    }

    // @BR-f05b-thuc-don-chi-tieu-043 @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045 @BR-f05b-thuc-don-chi-tieu-046
    // @ADR-f05b-thuc-don-chi-tieu-010: phase mới có 4 mặc định; tập con trả theo thứ tự cố định kèm tần suất; [] = không chỉ số nào
    [Fact]
    public async Task BR043_Check_in_metrics_are_a_subset_with_frequencies()
    {
        var (admin, created) = await NewPhaseAsync();
        Assert.Equal(new[] { new CheckInMetricDto("Weight", "Daily"), new CheckInMetricDto("Steps", "Daily"),
            new CheckInMetricDto("Sleep", "Daily"), new CheckInMetricDto("Adherence", "Daily") }, created.CheckInMetrics);

        var chosen = await PhaseRequests.SaveOkAsync(admin, created, c => c with { CheckInMetrics = ["Waist", "Weight"] });
        Assert.Equal(new[] { new CheckInMetricDto("Weight", "Daily"), new CheckInMetricDto("Waist", "Weekly") }, chosen.CheckInMetrics);

        var none = await PhaseRequests.SaveOkAsync(admin, chosen, c => c with { CheckInMetrics = [] });
        Assert.Empty(none.CheckInMetrics);
        Assert.Empty((await PhaseRequests.GetAsync(admin, created.Id)).CheckInMetrics);
    }

    // @BR-f05b-thuc-don-chi-tieu-043: mã ngoài 5 mã hoặc phần tử null → 400 checkin.metric_invalid, phase giữ nguyên
    [Fact]
    public async Task BR043_Unknown_metric_is_rejected()
    {
        var (admin, created) = await NewPhaseAsync();

        foreach (var codes in new List<string?>[] { ["Weight", "Water"], ["Weight", null] })
        {
            var response = await PhaseRequests.SaveAsync(admin, created.Id,
                PhaseRequests.SaveCommand(created) with { CheckInMetrics = codes });
            await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "checkin.metric_invalid");
            Assert.Equal("Chỉ số check-in không hợp lệ.", await PhaseRequests.TitleAsync(response));
        }

        Assert.Equal(4, (await PhaseRequests.GetAsync(admin, created.Id)).CheckInMetrics.Count);
    }

    // NFR-f05b-thuc-don-chi-tieu-003 (OQ-20): dòng Phases có trước F05b nhận DEFAULT 15 của cột → 4 chỉ số mặc định, chỉ tiêu trống
    [Fact]
    public async Task NFR003_Phase_created_before_F05b_gets_the_default_metrics()
    {
        var (admin, created) = await NewPhaseAsync();
        await PhaseRequests.SaveOkAsync(admin, created, c => c with { CheckInMetrics = [] });

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [Phases] SET [CheckInMetrics] = DEFAULT, [StepsKind] = NULL, [StepsFrom] = NULL, [StepsTo] = NULL WHERE [Id] = {created.Id}");
        }

        var old = await PhaseRequests.GetAsync(admin, created.Id);
        Assert.Equal(new[] { "Weight", "Steps", "Sleep", "Adherence" }, old.CheckInMetrics.Select(m => m.Code));
        Assert.Equal(new TargetsDto(null, null, null, null, null), old.Targets);
    }
}
```

- [ ] **Step 6: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseTargetApiTests"`
Expected: FAIL — build error `CS0246: The type or namespace name 'TargetsCommand' could not be found` (và `TargetCommand`, `TargetsDto`, `TargetDto`, `CheckInMetricDto`).

- [ ] **Step 7: Viết lệnh/DTO, handler, map EF, `extensions.field`**

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` — 3 chỗ sửa:

1. Thêm 2 tham số vào CUỐI record `SavePhaseCommand` (sau `IReadOnlyList<SupplementCommand?>? Supplements = null` của Task 5; mặc định null để `PhaseApi.ToCommand`/`PhaseRequests.SaveCommand` của F05a vẫn biên dịch):
```csharp
    TargetsCommand? Targets = null,
    IReadOnlyList<string?>? CheckInMetrics = null
```

2. Thêm 2 record ngay sau record `SavePhaseCommand` (trước `public sealed class SavePhaseHandler`):
```csharp
/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009: một chỉ tiêu dạng cấu trúc — Kind "Exact" | "Range" | "AtLeast"; cả ba null = không đặt
/// (@BR-f05b-thuc-don-chi-tieu-035).
/// </summary>
public sealed record TargetCommand(string? Kind, decimal? From, decimal? To);

/// <summary>@ADR-f05b-thuc-don-chi-tieu-002: chỉ tiêu của phase, gửi thì thay trọn; chỉ tiêu con null = chưa đặt.</summary>
public sealed record TargetsCommand(TargetCommand? Steps, TargetCommand? Sleep, TargetCommand? Water, TargetCommand? Salt, string? Weight)
{
    // @BR-f05b-thuc-don-chi-tieu-035 … @BR-f05b-thuc-don-chi-tieu-042: Domain kiểm từng luật, lỗi DomainException mang field
    internal ActivityTargets ToTargets() => ActivityTargets.Create(
        Target(TargetType.Steps, Steps), Target(TargetType.Sleep, Sleep), Target(TargetType.Water, Water),
        Target(TargetType.Salt, Salt), Weight);

    private static ActivityTarget? Target(TargetType type, TargetCommand? command) =>
        command is null ? null : ActivityTarget.Create(type, command.Kind, command.From, command.To);
}
```

3. Trong `SavePhaseHandler.HandleAsync`, chèn ngay TRƯỚC dòng `// @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009` (khối overlap; sau khối thực phẩm bổ sung của Task 5 — đúng thứ tự skeleton):
```csharp
        // @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-036
        // @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-039 @BR-f05b-thuc-don-chi-tieu-040
        // @BR-f05b-thuc-don-chi-tieu-041 @BR-f05b-thuc-don-chi-tieu-042: targets null = giữ nguyên; có = thay trọn (400 target.* kèm field)
        if (command.Targets is { } targets)
            phase.SetTargets(targets.ToTargets());

        // @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: checkInMetrics null = giữ nguyên; [] = không chỉ số nào;
        // mã lạ/null → 400 checkin.metric_invalid
        if (command.CheckInMetrics is { } metrics)
            phase.SetCheckInMetrics(CheckInMetrics.Parse(metrics));
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` — 3 chỗ sửa:

1. Thêm các record mới cuối file:
```csharp
/// <summary>@ADR-f05b-thuc-don-chi-tieu-009: một chỉ tiêu — Kind "Exact" | "Range" | "AtLeast"; To null khi không phải khoảng.</summary>
public sealed record TargetDto(string Kind, decimal From, decimal? To)
{
    public static TargetDto? Of(ActivityTarget? target) =>
        target is null ? null : new TargetDto(target.Kind.ToString(), target.From, target.To);
}

/// <summary>@BR-f05b-thuc-don-chi-tieu-035: chỉ tiêu hoạt động; null = chưa đặt.</summary>
public sealed record TargetsDto(TargetDto? Steps, TargetDto? Sleep, TargetDto? Water, TargetDto? Salt, string? Weight)
{
    public static TargetsDto Of(ActivityTargets t) =>
        new(TargetDto.Of(t.Steps), TargetDto.Of(t.Sleep), TargetDto.Of(t.Water), TargetDto.Of(t.Salt), t.Weight);
}

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045: chỉ số check-in đã chọn — Code
/// "Weight"…, Frequency "Daily" | "Weekly"; theo thứ tự cố định Cân nặng, Bước, Ngủ, Tuân thủ, Vòng eo.
/// </summary>
public sealed record CheckInMetricDto(string Code, string Frequency)
{
    public static IReadOnlyList<CheckInMetricDto> ListFrom(CheckInMetric metrics) =>
        CheckInMetrics.Order.Where(m => metrics.HasFlag(m))
            .Select(m => new CheckInMetricDto(m.ToString(), CheckInMetrics.FrequencyOf(m).ToString()))
            .ToList();
}
```

2. Record `PhaseDetailDto`: thêm 2 tham số vào CUỐI danh sách (sau `IReadOnlyList<SupplementDto> Supplements` của Task 5):
```csharp
    TargetsDto Targets,
    IReadOnlyList<CheckInMetricDto> CheckInMetrics
```

3. `PhaseDetailDto.From`: thêm 2 đối số vào CUỐI lời gọi `new(...)` (sau đối số thực phẩm bổ sung của Task 5):
```csharp
        , TargetsDto.Of(p.Targets) // @ADR-f05b-thuc-don-chi-tieu-009
        , CheckInMetricDto.ListFrom(p.CheckInMetrics)); // @ADR-f05b-thuc-don-chi-tieu-010
```
(dấu `);` cũ của đối số Task 5 chuyển thành dấu phẩy như trên.)

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` — thêm ngay sau `builder.Property(p => p.Version).IsRowVersion();`:
```csharp
        // @ADR-f05b-thuc-don-chi-tieu-009: chỉ tiêu là cột trên Phases (Liquibase v0.8.0-0003). Targets bắt buộc (luôn khác null);
        // 4 chỉ tiêu con là complex type tuỳ chọn — cột {Loại}Kind/From NULL = chưa đặt. Bước là int, còn lại decimal(9,1).
        builder.ComplexProperty(p => p.Targets, targets =>
        {
            MapTarget(targets.ComplexProperty(t => t.Steps), "Steps", whole: true);
            MapTarget(targets.ComplexProperty(t => t.Sleep), "Sleep", whole: false);
            MapTarget(targets.ComplexProperty(t => t.Water), "Water", whole: false);
            MapTarget(targets.ComplexProperty(t => t.Salt), "Salt", whole: false);
            targets.Property(t => t.Weight).HasColumnName("WeightTarget").HasMaxLength(ActivityTargets.WeightMaxLength);
        });

        // @ADR-f05b-thuc-don-chi-tieu-010: tinyint cờ. KHÔNG HasDefaultValue — EF sẽ bỏ qua None (0) khi chèn và DB đổi thành 15;
        // DEFAULT 15 của cột chỉ dành cho dòng có trước F05b (NFR-f05b-thuc-don-chi-tieu-003)
        builder.Property(p => p.CheckInMetrics).HasColumnType("tinyint").IsRequired();
```
và thêm method private trong class:
```csharp
    private static void MapTarget(ComplexPropertyBuilder<ActivityTarget> target, string prefix, bool whole)
    {
        target.Property(t => t.Kind).HasColumnName($"{prefix}Kind").HasConversion<string>().HasMaxLength(10);
        var from = target.Property(t => t.From).HasColumnName($"{prefix}From");
        var to = target.Property(t => t.To).HasColumnName($"{prefix}To");
        if (whole)
        {
            from.HasConversion<int>();
            to.HasConversion<int?>();
        }
        else
        {
            from.HasPrecision(9, 1);
            to.HasPrecision(9, 1);
        }
    }
```
(EF Core 10 nhận `ActivityTarget?` là complex type tuỳ chọn theo nullable reference; nếu model validation báo complex property bắt buộc, thêm `.IsRequired(false)` vào từng `targets.ComplexProperty(...)` — không đổi gì khác.)

`backend/src/Coaching.Api/Common/GlobalExceptionHandler.cs` — trong nhánh `if (exception is DomainException domain)`, ngay sau `problem.Extensions["code"] = domain.Code;`:
```csharp
            // @ADR-f05b-thuc-don-chi-tieu-009: lỗi chỉ tiêu mang ô gây lỗi (steps|sleep|water|salt|weight) để web đặt câu báo cạnh ô
            if (domain.Field is { } field)
                problem.Extensions["field"] = field;
```

- [ ] **Step 8: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: PASS — `PhaseTargetApiTests` 6 test; mọi test `Plans` của F05a và Task 1–5 vẫn Passed (`Assert.Equivalent(..., strict: true)` của F05a so cả `Targets`/`CheckInMetrics` mới — bằng nhau vì cùng nguồn).

- [ ] **Step 9: Viết support đọc chữ chỉ tiêu của living doc (`TargetText`)**

`backend/tests/Coaching.Acceptance/Support/TargetText.cs`:
```csharp
using System.Globalization;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Acceptance.Support;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009: chữ chỉ tiêu của living doc ↔ dạng cấu trúc của API. "3 lít" = Exact; "10.000–12.000" = Range;
/// "từ 7 giờ" = AtLeast; "đến 12.000" = thiếu "từ" (Kind null, From null, To 12000). Dấu "." phân cách nghìn, "," thập phân;
/// chữ đơn vị cuối (bước/giờ/lít/gram) không bắt buộc. Tên chỉ số check-in (nhãn living doc) ↔ mã API.
/// </summary>
public static class TargetText
{
    /// <summary>Nhóm regex cho tên chỉ tiêu số — KHÔNG gồm "cân nặng" để không đè câu chỉ tiêu cân nặng.</summary>
    public const string FieldPattern = "(bước|ngủ|nước|muối)";

    private static readonly IReadOnlyDictionary<string, string> Units = new Dictionary<string, string>
    {
        ["bước"] = "bước", ["ngủ"] = "giờ", ["nước"] = "lít", ["muối"] = "gram",
    };

    private static readonly IReadOnlyDictionary<string, string> ApiFields = new Dictionary<string, string>
    {
        ["bước"] = "steps", ["ngủ"] = "sleep", ["nước"] = "water", ["muối"] = "salt", ["cân nặng"] = "weight",
    };

    /// <summary>@BR-f05b-thuc-don-chi-tieu-043: nhãn chỉ số check-in trong living doc → mã API.</summary>
    public static readonly IReadOnlyDictionary<string, string> Metrics = new Dictionary<string, string>
    {
        ["Cân nặng"] = "Weight", ["Bước"] = "Steps", ["Ngủ"] = "Sleep", ["Tuân thủ tập và ăn"] = "Adherence", ["Vòng eo"] = "Waist",
    };

    /// <summary>Tên ô trong <c>extensions.field</c> của ProblemDetails (steps|sleep|water|salt|weight).</summary>
    public static string ApiField(string field) => ApiFields[field];

    public static TargetCommand Parse(string field, string text)
    {
        var value = text.Trim();
        var unit = Units[field];
        if (value.EndsWith(unit, StringComparison.Ordinal))
            value = value[..^unit.Length].TrimEnd();

        if (value.StartsWith("từ ", StringComparison.OrdinalIgnoreCase))
            return new TargetCommand("AtLeast", Number(value[3..]), null);
        if (value.StartsWith("đến ", StringComparison.OrdinalIgnoreCase))
            return new TargetCommand(null, null, Number(value[4..])); // @BR-f05b-thuc-don-chi-tieu-036: thiếu "từ"

        var dash = value.IndexOf('–'); // gạch nối en dash của khoảng; "-1" (dấu trừ) vẫn là một số
        return dash > 0
            ? new TargetCommand("Range", Number(value[..dash]), Number(value[(dash + 1)..]))
            : new TargetCommand("Exact", Number(value), null);
    }

    public static decimal Number(string text) =>
        decimal.Parse(text.Trim().Replace(".", "", StringComparison.Ordinal).Replace(',', '.'),
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    /// <summary>Chỉ tiêu API mong đợi cho chữ hợp lệ của living doc.</summary>
    public static TargetDto Expected(string field, string text)
    {
        var command = Parse(field, text);
        return new TargetDto(command.Kind!, command.From!.Value, command.To);
    }

    public static TargetDto? Of(TargetsDto targets, string field) => field switch
    {
        "bước" => targets.Steps,
        "ngủ" => targets.Sleep,
        "nước" => targets.Water,
        "muối" => targets.Salt,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    /// <summary>Chỉ tiêu đang lưu thành lệnh gửi lại nguyên vẹn (để "đặt chỉ tiêu X" chỉ đổi đúng một ô).</summary>
    public static TargetsCommand ToCommand(TargetsDto t) =>
        new(Command(t.Steps), Command(t.Sleep), Command(t.Water), Command(t.Salt), t.Weight);

    public static TargetsCommand With(TargetsCommand targets, string field, TargetCommand target) => field switch
    {
        "bước" => targets with { Steps = target },
        "ngủ" => targets with { Sleep = target },
        "nước" => targets with { Water = target },
        "muối" => targets with { Salt = target },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    private static TargetCommand? Command(TargetDto? d) => d is null ? null : new TargetCommand(d.Kind, d.From, d.To);
}
```

- [ ] **Step 10: Viết step definitions cho Rule BR-035 … BR-046**

`backend/tests/Coaching.Acceptance/Steps/PhaseTargetSteps.cs`:
```csharp
using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// Chỉ tiêu hoạt động và chỉ số check-in của phase — F05b Task 6. "phase đó" = <see cref="PhaseApi.Phase"/>; mọi lần lưu đi qua
/// <see cref="PhaseApi.TrySaveAsync"/> (ghi ctx.LastResponse) nên câu "phase không được lưu vì …" đọc đúng lần lưu vừa rồi.
/// </summary>
[Binding]
public sealed class PhaseTargetSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases)
{
    private const string Field = TargetText.FieldPattern;
    private const string QuotedList = @"(""[^""]+""(?:, ""[^""]+"")*)";

    private static readonly TargetsDto NoTargets = new(null, null, null, null, null);

    /// <summary>Ô vừa đặt ở câu When (bước/ngủ/nước/muối/cân nặng) — câu lỗi kiểm <c>extensions.field</c> theo ô này.</summary>
    private string? _field;

    // @BR-f05b-thuc-don-chi-tieu-035
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" chưa có chỉ tiêu$")]
    public async Task DraftWithoutTargets(string fullName, string phaseName)
    {
        await students.EnsureAsync(fullName);
        var created = await phases.CreateOkAsync(fullName, PhaseApi.Command(phaseName));
        Assert.Equal(NoTargets, created.Targets);
    }

    // @BR-f05b-thuc-don-chi-tieu-046
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với chỉ số check-in mặc định$")]
    public async Task DraftWithDefaultCheckIn(string fullName, string phaseName)
    {
        await students.EnsureAsync(fullName);
        var created = await phases.CreateOkAsync(fullName, PhaseApi.Command(phaseName));
        Assert.Equal(new[] { "Weight", "Steps", "Sleep", "Adherence" }, created.CheckInMetrics.Select(m => m.Code));
    }

    // @BR-f05b-thuc-don-chi-tieu-035: chỉ gửi chỉ tiêu bước, các ô khác null
    [When(@"^coach chỉ đặt chỉ tiêu bước ([\d.]+–[\d.]+) cho phase đó$")]
    public Task OnlyStepsTarget(string range)
    {
        _field = "bước";
        return phases.TrySaveAsync(phases.Phase,
            c => c with { Targets = new TargetsCommand(TargetText.Parse("bước", range), null, null, null, null) });
    }

    // @BR-f05b-thuc-don-chi-tieu-036 @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-039
    // @BR-f05b-thuc-don-chi-tieu-040 @BR-f05b-thuc-don-chi-tieu-041 (BR-f05b-thuc-don-chi-tieu-048 dùng lại): đổi đúng một ô, giữ các ô khác
    [When(@"^coach đặt chỉ tiêu " + Field + @" là ""([^""]*)"" cho phase đó$")]
    public Task SetTarget(string field, string text) => SaveTargetAsync(field, TargetText.Parse(field, text));

    // @BR-f05b-thuc-don-chi-tieu-036: "đến 12.000" → Kind null, From null
    [When(@"^coach đặt chỉ tiêu bước chỉ có ""([^""]*)"" cho phase đó$")]
    public Task SetOnlyTo(string text) => SaveTargetAsync("bước", TargetText.Parse("bước", text));

    // @BR-f05b-thuc-don-chi-tieu-042
    [When(@"^coach đặt chỉ tiêu cân nặng ""([^""]*)"" cho phase đó$")]
    public Task SetWeight(string text) => SaveWeightAsync(text);

    // @BR-f05b-thuc-don-chi-tieu-042
    [When(@"^coach đặt chỉ tiêu cân nặng dài (\d+) ký tự cho phase đó$")]
    public Task SetLongWeight(int length) => SaveWeightAsync(new string('k', length));

    // @BR-f05b-thuc-don-chi-tieu-035
    [Then(@"^phase ""([^""]*)"" có chỉ tiêu bước ([\d.]+–[\d.]+) và các chỉ tiêu khác để trống$")]
    public async Task HasOnlySteps(string phaseName, string range)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Equal(NoTargets with { Steps = TargetText.Expected("bước", range) }, (await phases.GetAsync(phaseName)).Targets);
    }

    // @BR-f05b-thuc-don-chi-tieu-035
    [Then(@"^phase ""([^""]*)"" được lưu không có chỉ tiêu hoạt động nào$")]
    public async Task SavedWithoutTargets(string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Equal(NoTargets, (await phases.GetAsync(phaseName)).Targets);
    }

    // @BR-f05b-thuc-don-chi-tieu-036 @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-040
    // @BR-f05b-thuc-don-chi-tieu-041: GET trả đúng dạng cấu trúc của chữ (Kind, From, To)
    [Then(@"^phase ""([^""]*)"" có chỉ tiêu " + Field + @" ""([^""]*)""$")]
    public async Task HasTarget(string phaseName, string field, string text)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Equal(TargetText.Expected(field, text), TargetText.Of((await phases.GetAsync(phaseName)).Targets, field));
    }

    // @BR-f05b-thuc-don-chi-tieu-042
    [Then(@"^phase ""([^""]*)"" có chỉ tiêu cân nặng ""([^""]*)""$")]
    public async Task HasWeight(string phaseName, string text)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Equal(text, (await phases.GetAsync(phaseName)).Targets.Weight);
    }

    // @BR-f05b-thuc-don-chi-tieu-036: "đến 12.000" — khoảng thiếu "từ"
    [Then(@"^phase không được lưu vì chỉ tiêu dạng khoảng phải có giá trị ""từ""$")]
    public Task ValueRequired() => RejectedAsync("target.value_required");

    // @BR-f05b-thuc-don-chi-tieu-037
    [Then(@"^phase không được lưu vì chỉ tiêu không được âm$")]
    public Task Negative() => RejectedAsync("target.negative");

    // @BR-f05b-thuc-don-chi-tieu-038
    [Then(@"^phase không được lưu vì giá trị ""từ"" lớn hơn giá trị ""đến""$")]
    public Task RangeReversed() => RejectedAsync("target.range_reversed");

    // @BR-f05b-thuc-don-chi-tieu-039
    [Then(@"^phase không được lưu vì chỉ tiêu bước phải là số nguyên$")]
    public Task NotInteger() => RejectedAsync("target.not_integer");

    // @BR-f05b-thuc-don-chi-tieu-040
    [Then(@"^phase không được lưu vì chỉ tiêu chỉ được tối đa 1 chữ số thập phân$")]
    public Task Precision() => RejectedAsync("target.precision");

    // @BR-f05b-thuc-don-chi-tieu-042
    [Then(@"^phase không được lưu vì chỉ tiêu cân nặng quá 200 ký tự$")]
    public Task WeightTooLong() => RejectedAsync("target.weight_too_long");

    // @BR-f05b-thuc-don-chi-tieu-043
    [When(@"^coach chọn chỉ số check-in của phase đó là ""([^""]*)"" và ""([^""]*)""$")]
    public Task ChooseTwo(string first, string second) => SaveMetricsAsync([TargetText.Metrics[first], TargetText.Metrics[second]]);

    // @BR-f05b-thuc-don-chi-tieu-043: [] = không chỉ số nào (khác null = giữ nguyên)
    [When(@"^coach bỏ chọn mọi chỉ số check-in của phase đó$")]
    public Task ChooseNone() => SaveMetricsAsync([]);

    // @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045: chọn thêm một chỉ số vào các chỉ số đang có
    [When(@"^coach chọn chỉ số check-in ""([^""]*)"" cho phase đó$")]
    public async Task ChooseOne(string label)
    {
        var codes = await CurrentMetricsAsync();
        await SaveMetricsAsync([.. codes.Append(TargetText.Metrics[label]).Distinct()]);
    }

    // @BR-f05b-thuc-don-chi-tieu-046: bỏ một chỉ số mặc định, chọn thêm một chỉ số khác
    [When(@"^coach lưu phase đó với ""([^""]*)"" bỏ chọn và ""([^""]*)"" được chọn thêm$")]
    public async Task SwapMetric(string removed, string added)
    {
        var codes = await CurrentMetricsAsync();
        await SaveMetricsAsync([.. codes.Where(c => c != TargetText.Metrics[removed]).Append(TargetText.Metrics[added])]);
    }

    // @BR-f05b-thuc-don-chi-tieu-043
    [Then(@"^học viên phải check-in đúng hai chỉ số ""([^""]*)"" và ""([^""]*)"" trong phase ""([^""]*)""$")]
    public async Task MustCheckInExactly(string first, string second, string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var codes = (await phases.GetAsync(phaseName)).CheckInMetrics.Select(m => m.Code).ToHashSet();
        Assert.True(codes.SetEquals([TargetText.Metrics[first], TargetText.Metrics[second]]), string.Join(", ", codes));
    }

    // @BR-f05b-thuc-don-chi-tieu-043
    [Then(@"^phase ""([^""]*)"" được lưu và học viên không phải check-in chỉ số nào$")]
    public async Task NoCheckIn(string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Empty((await phases.GetAsync(phaseName)).CheckInMetrics);
    }

    // @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045 @ADR-f05b-thuc-don-chi-tieu-010: tần suất suy ra từ chỉ số
    [Then(@"^học viên check-in ""([^""]*)"" mỗi (ngày|tuần) của phase ""([^""]*)""$")]
    public async Task ChecksInEvery(string label, string period, string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var metric = Assert.Single((await phases.GetAsync(phaseName)).CheckInMetrics, m => m.Code == TargetText.Metrics[label]);
        Assert.Equal(period == "ngày" ? "Daily" : "Weekly", metric.Frequency);
    }

    // @BR-f05b-thuc-don-chi-tieu-046: đúng các chỉ số, theo thứ tự cố định Cân nặng, Bước, Ngủ, Tuân thủ, Vòng eo
    // (câu trước có thể là tạo phase 201 hoặc lưu 200)
    [Then(@"^chỉ số check-in của phase ""([^""]*)"" là " + QuotedList + "$")]
    public async Task MetricsAre(string phaseName, string list)
    {
        Assert.True(ctx.LastResponse!.IsSuccessStatusCode, ctx.LastResponse.StatusCode.ToString());
        Assert.Equal(StepText.Quoted(list).Select(label => TargetText.Metrics[label]),
            (await phases.GetAsync(phaseName)).CheckInMetrics.Select(m => m.Code));
    }

    private async Task<HttpResponseMessage> SaveTargetAsync(string field, TargetCommand target)
    {
        _field = field;
        var opened = await phases.GetAsync(phases.Phase);
        return await phases.TrySaveAsync(phases.Phase,
            c => c with { Targets = TargetText.With(TargetText.ToCommand(opened.Targets), field, target) }, opened);
    }

    private async Task<HttpResponseMessage> SaveWeightAsync(string weight)
    {
        _field = "cân nặng";
        var opened = await phases.GetAsync(phases.Phase);
        return await phases.TrySaveAsync(phases.Phase,
            c => c with { Targets = TargetText.ToCommand(opened.Targets) with { Weight = weight } }, opened);
    }

    private async Task<IReadOnlyList<string>> CurrentMetricsAsync() =>
        (await phases.GetAsync(phases.Phase)).CheckInMetrics.Select(m => m.Code).ToList();

    private Task<HttpResponseMessage> SaveMetricsAsync(List<string?> codes) =>
        phases.TrySaveAsync(phases.Phase, c => c with { CheckInMetrics = codes });

    /// <summary>400 đúng mã, mang ô gây lỗi của câu When (@ADR-f05b-thuc-don-chi-tieu-009); phase không đổi.</summary>
    private async Task RejectedAsync(string code)
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, code);
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        Assert.Equal(TargetText.ApiField(_field!), json.RootElement.GetProperty("field").GetString());
        Assert.Equal(NoTargets, (await phases.GetAsync(phases.Phase)).Targets);
    }

    private async Task<string?> TitleAsync()
    {
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("title").GetString();
    }
}
```

Ghi chú: `SaveMetricsAsync([.. codes.Append(…)])` — `codes` là `IReadOnlyList<string>`, collection expression tạo `List<string?>` (chuyển ngầm `string` → `string?`). `RejectedAsync` khẳng định chỉ tiêu vẫn trống vì mọi scenario lỗi của Rule 036–042 bắt đầu từ phase nháp mới (chưa có chỉ tiêu).

- [ ] **Step 11: Chạy acceptance của Task 6 — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05b-thuc-don-chi-tieu-035|Category=BR-f05b-thuc-don-chi-tieu-036|Category=BR-f05b-thuc-don-chi-tieu-037|Category=BR-f05b-thuc-don-chi-tieu-038|Category=BR-f05b-thuc-don-chi-tieu-039|Category=BR-f05b-thuc-don-chi-tieu-040|Category=BR-f05b-thuc-don-chi-tieu-041|Category=BR-f05b-thuc-don-chi-tieu-042|Category=BR-f05b-thuc-don-chi-tieu-043|Category=BR-f05b-thuc-don-chi-tieu-044|Category=BR-f05b-thuc-don-chi-tieu-045|Category=BR-f05b-thuc-don-chi-tieu-046)&Category!=web&Category!=manual"`
Expected: `Failed: 0` — 25 scenario Passed (BR-035 ×2, 036 ×4, 037 ×2, 038 ×2, 039 ×1, 040 ×3, 041 ×3, 042 ×2, 043 ×2, 044 ×1, 045 ×1, 046 ×2); không có `Ambiguous step definitions` (câu `phase "…" có chỉ tiêu …` của task này không đè `phase "…" có mục tiêu …` của F05a, câu `coach lưu phase đó với …` không đè `coach lưu phase đó` của Task 1 vì neo `$`).

Run (missing step còn lại của living doc): `cd backend && dotnet test tests/Coaching.Acceptance --filter "Category=BR-f05b-thuc-don-chi-tieu-047|Category=BR-f05b-thuc-don-chi-tieu-048|Category=BR-f05b-thuc-don-chi-tieu-049"`
Expected: 6 scenario FAIL `No matching step definition found`, chờ Task 7 — BR-047 ×1 (`nơi thứ nhất đã lưu phase với chỉ tiêu bước …`), BR-048 "Học viên đang tạm dừng vẫn được soạn thực đơn" ×1 (`học viên đó đang tạm dừng coaching`), BR-049 ×4 (`coach xoá thực phẩm "…" khỏi thư viện`); BR-048 "Học viên đã kết thúc coaching thì không đổi được chỉ tiêu" đã **Passed** (câu `coach đặt chỉ tiêu ngủ là "từ 7 giờ" cho phase đó` của task này + câu F05a; handler kiểm Ended trước chỉ tiêu).

- [ ] **Step 12: Viết model và spec `target-text` (web) — chữ ↔ cấu trúc theo cùng ví dụ**

`frontend/projects/admin/src/app/plans/plan.models.ts` — 4 chỗ sửa:

1. Thêm ngay trước `/** GET /api/admin/phases/{id}. */`:
```ts
/** @ADR-f05b-thuc-don-chi-tieu-009: một chỉ tiêu — một số (Exact), khoảng từ–đến (Range), chỉ có "từ" (AtLeast); `to` null trừ Range. */
export type TargetKindCode = 'Exact' | 'Range' | 'AtLeast';

export interface TargetModel {
  kind: TargetKindCode;
  from: number;
  to: number | null;
}

/** @BR-f05b-thuc-don-chi-tieu-035: mọi chỉ tiêu không bắt buộc (null = chưa đặt); cân nặng là chữ tự do (@BR-f05b-thuc-don-chi-tieu-042). */
export interface TargetsModel {
  steps: TargetModel | null;
  sleep: TargetModel | null;
  water: TargetModel | null;
  salt: TargetModel | null;
  weight: string | null;
}

export const EMPTY_TARGETS: TargetsModel = { steps: null, sleep: null, water: null, salt: null, weight: null };

/** @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: 5 chỉ số check-in, mã API. */
export type CheckInMetricCode = 'Weight' | 'Steps' | 'Sleep' | 'Adherence' | 'Waist';

/** @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045: Vòng eo mỗi tuần, còn lại mỗi ngày (server trả theo thứ tự cố định). */
export interface CheckInMetricModel {
  code: CheckInMetricCode;
  frequency: 'Daily' | 'Weekly';
}

/** Nhãn checkbox của tab "Check-in và chỉ tiêu", đúng thứ tự prototype `AdSoanGiaoAn`. */
export const CHECKIN_METRICS: readonly { code: CheckInMetricCode; label: string }[] = [
  { code: 'Weight', label: 'Cân nặng' },
  { code: 'Steps', label: 'Bước' },
  { code: 'Sleep', label: 'Ngủ' },
  { code: 'Adherence', label: 'Tuân thủ tập và ăn' },
  { code: 'Waist', label: 'Vòng eo (mỗi tuần)' },
];

/** @BR-f05b-thuc-don-chi-tieu-046: phase mới có sẵn 4 chỉ số, Vòng eo chưa chọn. */
export const DEFAULT_CHECKIN_METRICS: readonly CheckInMetricModel[] = [
  { code: 'Weight', frequency: 'Daily' },
  { code: 'Steps', frequency: 'Daily' },
  { code: 'Sleep', frequency: 'Daily' },
  { code: 'Adherence', frequency: 'Daily' },
];
```

2. `interface PhaseDetail`: thêm ở CUỐI (sau các trường Task 3–5 thêm):
```ts
  targets: TargetsModel;
  checkInMetrics: CheckInMetricModel[];
```

3. `interface SavePhaseBody`: thêm ở CUỐI (không gửi = giữ nguyên, @ADR-f05b-thuc-don-chi-tieu-002):
```ts
  targets?: TargetsModel;
  checkInMetrics?: CheckInMetricCode[];
```
`toSaveBody` KHÔNG đổi (Thêm buổi của F05a không gửi chỉ tiêu ⇒ server giữ nguyên); Task 9 gửi hai trường này từ tab "Check-in và chỉ tiêu".

4. Fixture `PhaseDetail` trong 3 spec có sẵn (`phase-editor.component.spec.ts` hàm `phase()`, `session-add.component.spec.ts` hàm `phase()`, `plan.models.spec.ts` biến `detail` và literal `PhaseDetail` của test Task 3 'leaves the menu out…'): thêm ngay sau `supplements: [],` (cùng dòng fixture `weekRanges: [], version: 'AAAAAAAAB9E=', …` mà Task 3–5 đã thêm trường; KHÔNG sửa dòng body PUT kỳ vọng) và import `EMPTY_TARGETS`, `DEFAULT_CHECKIN_METRICS` từ `./plan.models`:
```ts
    targets: EMPTY_TARGETS, checkInMetrics: [...DEFAULT_CHECKIN_METRICS],
```

`frontend/projects/admin/src/app/plans/target-text.spec.ts`:
```ts
import { describe, expect, it } from 'vitest';
import { CHECKIN_METRICS, DEFAULT_CHECKIN_METRICS, TargetModel } from './plan.models';
import { formatTarget, parseTarget, TargetField } from './target-text';

const exact = (from: number): TargetModel => ({ kind: 'Exact', from, to: null });
const range = (from: number, to: number): TargetModel => ({ kind: 'Range', from, to });
const atLeast = (from: number): TargetModel => ({ kind: 'AtLeast', from, to: null });

// @BR-f05b-thuc-don-chi-tieu-035: ô trống = không đặt chỉ tiêu
describe('parseTarget — ô trống', () => {
  it.each<TargetField>(['steps', 'sleep', 'water', 'salt'])('%s: "" và khoảng trắng → null', (field) => {
    expect(parseTarget(field, '')).toEqual({ ok: true, value: null });
    expect(parseTarget(field, '   ')).toEqual({ ok: true, value: null });
  });
});

// @BR-f05b-thuc-don-chi-tieu-036 @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-040
// @BR-f05b-thuc-don-chi-tieu-041 @ADR-f05b-thuc-don-chi-tieu-009: một số / khoảng từ–đến / chỉ có "từ" (không có mức trần); bước dùng "." phân cách nghìn
describe('parseTarget — hợp lệ', () => {
  it.each<[TargetField, string, TargetModel]>([
    ['steps', '8000', exact(8000)],
    ['steps', '10.000', exact(10000)],
    ['steps', '10.000 bước', exact(10000)],
    ['steps', '10.000–12.000', range(10000, 12000)],
    ['steps', '10000-12000', range(10000, 12000)], // gạch nối thường giữa hai số cũng là khoảng (viết lại thành "–")
    ['steps', 'Từ 10.000', atLeast(10000)],
    ['steps', '150.000', exact(150000)], // BR-041: không có mức trần
    ['sleep', 'Từ 7 giờ', atLeast(7)],
    ['sleep', 'từ 7,5 giờ', atLeast(7.5)],
    ['sleep', '8–8 giờ', range(8, 8)],
    ['sleep', '30 giờ', exact(30)], // BR-041
    ['water', '3 lít', exact(3)],
    ['water', '2,5 lít', exact(2.5)],
    ['water', '2–3 lít', range(2, 3)],
    ['salt', '0 gram', exact(0)],
    ['salt', 'Từ 5 gram', atLeast(5)],
    ['salt', '60,5', exact(60.5)], // BR-041
    ['water', '21 lít', exact(21)], // BR-041
  ])('%s "%s"', (field, text, value) => {
    expect(parseTarget(field, text)).toEqual({ ok: true, value });
  });
});

// Ví dụ LOẠI của spec — câu báo nguyên văn như server (tech-design "Lỗi mới của PUT")
describe('parseTarget — bị từ chối', () => {
  it.each<[TargetField, string, string]>([
    ['steps', 'đến 12.000', 'Chỉ tiêu bước: nhập giá trị "từ".'], // BR-036
    ['steps', '–12.000', 'Chỉ tiêu bước: nhập giá trị "từ".'], // BR-036
    ['salt', 'khoảng 5 gram', 'Chỉ tiêu muối không hợp lệ.'], // BR-036: không phải một số / khoảng / "từ"
    ['sleep', '7 lít', 'Chỉ tiêu ngủ không hợp lệ.'], // sai đơn vị
    ['steps', '1.0000', 'Chỉ tiêu bước không hợp lệ.'], // nhóm nghìn sai
    ['water', '-1 lít', 'Chỉ tiêu nước không được âm.'], // BR-037
    ['steps', '12.000–10.000', 'Chỉ tiêu bước: "từ" đang lớn hơn "đến".'], // BR-038
    ['steps', '8.000,5', 'Chỉ tiêu bước là số nguyên.'], // BR-039
    ['salt', '2,25 gram', 'Chỉ tiêu muối tối đa 1 chữ số thập phân.'], // BR-040
    ['water', '100000000 lít', 'Chỉ tiêu nước không hợp lệ.'], // vượt khả năng lưu của cột — không phải mức trần (BR-041)
  ])('%s "%s" → %s', (field, text, error) => {
    expect(parseTarget(field, text)).toEqual({ ok: false, error });
  });
});

// @ADR-f05b-thuc-don-chi-tieu-009: viết lại đúng mẫu prototype ("10.000–12.000", "Từ 7 giờ"), số thập phân dấu phẩy
describe('formatTarget', () => {
  it.each<[TargetField, TargetModel | null, string]>([
    ['steps', null, ''],
    ['steps', exact(8000), '8.000'],
    ['steps', range(10000, 12000), '10.000–12.000'],
    ['steps', atLeast(10000), 'Từ 10.000'],
    ['sleep', atLeast(7), 'Từ 7 giờ'],
    ['sleep', atLeast(7.5), 'Từ 7,5 giờ'],
    ['water', exact(3), '3 lít'],
    ['water', range(2, 3), '2–3 lít'],
    ['salt', exact(0), '0 gram'],
  ])('%s %j → "%s"', (field, target, text) => {
    expect(formatTarget(field, target)).toBe(text);
  });

  it('round-trips: parseTarget(formatTarget(x)) = x', () => {
    const samples: [TargetField, TargetModel][] = [
      ['steps', exact(8000)], ['steps', range(10000, 12000)], ['steps', atLeast(100000)],
      ['sleep', range(7, 8.5)], ['water', atLeast(2.5)], ['salt', exact(50)],
    ];
    for (const [field, target] of samples) {
      expect(parseTarget(field, formatTarget(field, target))).toEqual({ ok: true, value: target });
    }
  });
});

// @BR-f05b-thuc-don-chi-tieu-043 @BR-f05b-thuc-don-chi-tieu-046: 5 nhãn đúng thứ tự prototype; mặc định 4 chỉ số, không có Vòng eo
describe('CHECKIN_METRICS', () => {
  it('lists the five metrics in prototype order and defaults to all but Vòng eo', () => {
    expect(CHECKIN_METRICS.map((m) => m.label)).toEqual(['Cân nặng', 'Bước', 'Ngủ', 'Tuân thủ tập và ăn', 'Vòng eo (mỗi tuần)']);
    expect(DEFAULT_CHECKIN_METRICS.map((m) => m.code)).toEqual(['Weight', 'Steps', 'Sleep', 'Adherence']);
  });
});
```

- [ ] **Step 13: Chạy spec web — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — `target-text.spec.ts`: `Failed to resolve import "./target-text"`; các spec khác vẫn xanh (fixture đã có `targets`/`checkInMetrics`).

- [ ] **Step 14: Viết `target-text.ts`**

`frontend/projects/admin/src/app/plans/target-text.ts`:
```ts
import { TargetKindCode, TargetModel } from './plan.models';

/**
 * @ADR-f05b-thuc-don-chi-tieu-009: ô chữ chỉ tiêu của tab "Check-in và chỉ tiêu" ↔ dạng cấu trúc của API.
 * Đọc "8000", "10.000–12.000" (bước: "." phân cách nghìn), "Từ 7 giờ", "2,5 lít" (bỏ chữ đơn vị cuối); viết lại đúng mẫu đó.
 * Kiểm cùng luật, cùng câu báo với `TargetRule` của server (@BR-f05b-thuc-don-chi-tieu-036 … @BR-f05b-thuc-don-chi-tieu-041)
 * để báo lỗi ngay dưới ô; server vẫn là nơi kiểm cuối.
 */
export type TargetField = 'steps' | 'sleep' | 'water' | 'salt';

export type ParseResult = { ok: true; value: TargetModel | null } | { ok: false; error: string };

interface TargetRule {
  label: string;
  unit: string;
  decimals: number;
}

// @BR-f05b-thuc-don-chi-tieu-039 @BR-f05b-thuc-don-chi-tieu-040; @BR-f05b-thuc-don-chi-tieu-041: không có mức trần (OQ-16)
const RULES: Record<TargetField, TargetRule> = {
  steps: { label: 'bước', unit: 'bước', decimals: 0 },
  sleep: { label: 'ngủ', unit: 'giờ', decimals: 1 },
  water: { label: 'nước', unit: 'lít', decimals: 1 },
  salt: { label: 'muối', unit: 'gram', decimals: 1 },
};

/** Khả năng lưu của cột (= `TargetRule.StorageMax` của server) — giới hạn kỹ thuật, không phải mức trần nghiệp vụ. */
const STORAGE_MAX = 99_999_999.9;

const STEPS_NUMBER = /^-?(?:\d{1,3}(?:\.\d{3})+|\d+)(?:,\d+)?$/;
const DECIMAL_NUMBER = /^-?\d+(?:,\d+)?$/;
const FROM_PREFIX = /^từ\s+/iu;
const TO_PREFIX = /^đến\s+/iu;
/** Khoảng: "–" hoặc "-" ngay sau một chữ số ("10.000–12.000", "10000-12000"); "-1" đứng đầu là dấu trừ, không phải khoảng. */
const RANGE = /^(.*?\d)\s*[–-]\s*(.+)$/u;

interface ReadNumber {
  value: number;
  fractionDigits: number;
}

function readNumber(field: TargetField, text: string): ReadNumber | null {
  const t = text.trim();
  if (!(field === 'steps' ? STEPS_NUMBER : DECIMAL_NUMBER).test(t)) return null;
  const [whole, fraction = ''] = t.replace(/\./g, '').split(',');
  return { value: Number(`${whole}.${fraction || '0'}`), fractionDigits: fraction.replace(/0+$/, '').length };
}

/** Kiểm một giá trị: âm → số nguyên/thập phân → khả năng lưu (cùng thứ tự `TargetRule.CheckValue` của server). */
function valueError(field: TargetField, n: ReadNumber): string | null {
  const rule = RULES[field];
  if (n.value < 0) return `Chỉ tiêu ${rule.label} không được âm.`; // @BR-f05b-thuc-don-chi-tieu-037
  if (n.fractionDigits > rule.decimals) {
    return rule.decimals === 0
      ? 'Chỉ tiêu bước là số nguyên.' // @BR-f05b-thuc-don-chi-tieu-039
      : `Chỉ tiêu ${rule.label} tối đa 1 chữ số thập phân.`; // @BR-f05b-thuc-don-chi-tieu-040
  }
  if (n.value > STORAGE_MAX) return `Chỉ tiêu ${rule.label} không hợp lệ.`; // vượt khả năng lưu — BR-041 không có mức trần
  return null;
}

export function parseTarget(field: TargetField, text: string): ParseResult {
  const rule = RULES[field];
  let t = text.trim();
  if (t === '') return { ok: true, value: null }; // @BR-f05b-thuc-don-chi-tieu-035
  if (t.toLowerCase().endsWith(rule.unit)) t = t.slice(0, -rule.unit.length).trim();

  const invalid: ParseResult = { ok: false, error: `Chỉ tiêu ${rule.label} không hợp lệ.` };
  const fromRequired: ParseResult = { ok: false, error: `Chỉ tiêu ${rule.label}: nhập giá trị "từ".` };
  if (TO_PREFIX.test(t)) return fromRequired; // @BR-f05b-thuc-don-chi-tieu-036: "đến 12.000"

  let kind: TargetKindCode;
  let parts: string[];
  if (FROM_PREFIX.test(t)) {
    kind = 'AtLeast';
    parts = [t.replace(FROM_PREFIX, '')];
  } else if (t.startsWith('–')) {
    return fromRequired; // "–12.000": khoảng thiếu "từ"
  } else if (RANGE.test(t)) {
    kind = 'Range';
    const [, a, b] = RANGE.exec(t)!;
    parts = [a, b];
  } else {
    kind = 'Exact';
    parts = [t];
  }

  const numbers = parts.map((p) => readNumber(field, p));
  if (numbers.some((n) => n === null)) return invalid; // vd. "khoảng 5 gram"
  for (const n of numbers as ReadNumber[]) {
    const error = valueError(field, n);
    if (error) return { ok: false, error };
  }

  const [from, to] = (numbers as ReadNumber[]).map((n) => n.value);
  if (kind === 'Range' && from > to) return { ok: false, error: `Chỉ tiêu ${rule.label}: "từ" đang lớn hơn "đến".` }; // @BR-f05b-thuc-don-chi-tieu-038
  return { ok: true, value: { kind, from, to: kind === 'Range' ? to : null } };
}

/** Số theo kiểu Việt: bước nhóm nghìn bằng ".", còn lại dấu phẩy thập phân. */
function formatNumber(field: TargetField, n: number): string {
  if (field === 'steps') return String(Math.round(n)).replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return String(n).replace('.', ',');
}

export function formatTarget(field: TargetField, t: TargetModel | null): string {
  if (!t) return '';
  const unit = field === 'steps' ? '' : ` ${RULES[field].unit}`;
  const from = formatNumber(field, t.from);
  switch (t.kind) {
    case 'Range':
      return `${from}–${formatNumber(field, t.to ?? t.from)}${unit}`;
    case 'AtLeast':
      return `Từ ${from}${unit}`;
    default:
      return `${from}${unit}`;
  }
}
```

- [ ] **Step 15: Chạy spec web — kỳ vọng PASS**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: PASS — `target-text.spec.ts` 45 test (ô trống 4, hợp lệ 17, bị từ chối 13, format 9, round-trip 1, `CHECKIN_METRICS` 1) xanh; mọi spec có sẵn (`phase-editor`, `session-add`, `plan.models`, `nutrition-math`, `menu-diff`) vẫn xanh; `npx ng build admin` 0 lỗi kiểu.

- [ ] **Step 16: Verify tổng backend**

Run: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: build 0 warning; Domain/Application/integration test Passed (gồm `ActivityTargetTests`, `CheckInMetricsTests`, `PhaseTargetApiTests` và mọi test F05a/Task 1–5); acceptance chỉ còn đúng 6 scenario FAIL `No matching step definition found` của BR-047/048/049 như Step 11 — không lỗi nào khác.

- [ ] **Step 17: Commit**

```bash
git add backend/src/Coaching.Domain/Common/DomainException.cs backend/src/Coaching.Domain/Plans/ActivityTarget.cs backend/src/Coaching.Domain/Plans/TargetKind.cs backend/src/Coaching.Domain/Plans/TargetRule.cs backend/src/Coaching.Domain/Plans/ActivityTargets.cs backend/src/Coaching.Domain/Plans/CheckInMetric.cs backend/src/Coaching.Domain/Plans/CheckInMetrics.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs backend/src/Coaching.Api/Common/GlobalExceptionHandler.cs backend/tests/Coaching.Domain.Tests/Plans/ActivityTargetTests.cs backend/tests/Coaching.Domain.Tests/Plans/CheckInMetricsTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseTargetApiTests.cs backend/tests/Coaching.Acceptance/Support/TargetText.cs backend/tests/Coaching.Acceptance/Steps/PhaseTargetSteps.cs frontend/projects/admin/src/app/plans/plan.models.ts frontend/projects/admin/src/app/plans/target-text.ts frontend/projects/admin/src/app/plans/target-text.spec.ts frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts frontend/projects/admin/src/app/plans/session-add.component.spec.ts frontend/projects/admin/src/app/plans/plan.models.spec.ts
git commit -m "$(cat <<'MSG'
feat(plans): activity targets and check-in metrics on phases, with structured targets and text parsing on the web (BR-f05b-thuc-don-chi-tieu-035..046)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
MSG
)"
```

---

### Task 7: Lưu an toàn, quyền, thực phẩm đang dùng

**Files:**
- Create: `backend/src/Coaching.Application/Plans/PhaseFoodUsage.cs`.
- Modify: `backend/src/Coaching.Domain/Plans/IPhaseRepository.cs`, `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/src/Coaching.Application/Foods/Commands/DeleteFood.cs`, `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` (chỉ xác nhận thứ tự kiểm: version + Ended trước mọi phần mới).
- Modify (thêm so với skeleton — chia sẻ trạng thái giữa các lớp step, xem Lệch): `backend/tests/Coaching.Acceptance/Support/PhaseApi.cs` (`Opened`), `backend/tests/Coaching.Acceptance/Steps/PhaseDraftSteps.cs` (dùng `phases.Opened`), `backend/tests/Coaching.Acceptance/Support/FoodApi.cs` (`Deleted`), `backend/tests/Coaching.Acceptance/Steps/FoodVisibilitySteps.cs` (dùng `foods.Deleted`, sửa chú thích "NoFoodUsage").
- Test: `backend/tests/Coaching.Api.IntegrationTests/Plans/{PhaseNutritionSaveTests,FoodInUseTests}.cs`; `backend/tests/Coaching.Acceptance/Steps/FoodInMenuSteps.cs`; update F04 test asserting `NoFoodUsage` is the default (`backend/tests/Coaching.Api.IntegrationTests/Foods/FoodHideDeleteTests.cs` `ADR005_Default_usage_is_never_used`) to the new behaviour.

**Interfaces:**
- Consumes: Task 2 FK `FK_PhaseMealItems_Foods_FoodId`, `ReferenceConstraintException.ConstraintName`; Task 4 `PhaseOriginalMealItems`, pin flow; Task 6 targets (BR-047 scenario saves steps target first); F04 `IFoodUsage`, `FoodErrors.InUse`, `DeleteFoodHandler`; F05a `PhaseErrors.VersionConflict`, `StudentEnded`.
- Produces:
  ```csharp
  // IPhaseRepository += Task<bool> UsesFoodAsync(Guid foodId, CancellationToken ct = default); // EXISTS PhaseMealItems.FoodId OR PhaseOriginalMealItems.FoodId
  public sealed class PhaseFoodUsage(IPhaseRepository phases) : IFoodUsage { Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct); }
  // DependencyInjection: services.AddScoped<IFoodUsage, PhaseFoodUsage>() registered AFTER NoFoodUsage (last wins, ADR-f04-thu-vien-thuc-pham-005)
  // DeleteFoodHandler: catch ReferenceConstraintException → FoodErrors.InUse (409 "food.in_use")
  ```

**Owns:** `@BR-f05b-thuc-don-chi-tieu-047`, `@BR-f05b-thuc-don-chi-tieu-048`, `@BR-f05b-thuc-don-chi-tieu-049` | `@ADR-f05b-thuc-don-chi-tieu-012`
Covers NFR: `NFR-f05b-thuc-don-chi-tieu-002` (học viên 403 PUT/GET phase; phase coach khác 404), `NFR-f05b-thuc-don-chi-tieu-003` (PUT body F05a không xoá phần mới đã có — test tổng hợp).

**Lệch / Giả định của task (giữ khi implement):**
- BR-047/048 không cần code mới: `PhaseRepository.GetForUpdateAsync` (F05a) luôn ghi dòng `Phases` nên `UPDATE … WHERE Version = …` chạy cả khi chỉ bảng con (bữa, món, gốc, bổ sung) đổi; `SavePhaseHandler` kiểm version/Ended trước mọi phần mới (thứ tự Binding contracts). Test của task **khoá** thứ tự đó (PASS ngay nếu Task 1–6 giữ đúng thứ tự) — chỉ thêm chú thích `@BR-…-047/048` vào hai chỗ kiểm.
- `OriginalMealItem.FoodId` (Task 4) có thể là thuộc tính private map cột ⇒ `UsesFoodAsync` đọc bằng `EF.Property<Guid>(i, "FoodId")` cho bảng gốc (không phụ thuộc cách Task 4 khai báo).
- Hai lớp step cần trạng thái của lớp step khác (version lúc "mở ở hai nơi" của `PhaseDraftSteps`, thực phẩm đã xoá của `FoodVisibilitySteps`) ⇒ chuyển trạng thái đó sang support DI theo scenario (`PhaseApi.Opened`, `FoodApi.Deleted`), không inject lớp step vào nhau.
- Câu `học viên đó đang tạm dừng coaching` (BR-048) chưa ai bind (F05a chỉ có `học viên "X" đang tạm dừng coaching`) ⇒ task này bind.
- `coach xoá thực phẩm "F" khỏi thư viện` khác regex F04 `^coach xoá thực phẩm "F"$` (neo `$`) — không Ambiguous.

Ghi chú bind step (regex neo `^…$`):

| Step trong living doc | Binding |
|---|---|
| `học viên "…" có phase nháp "…"` / `coach mở phase "…" ở hai nơi` / `thay đổi của nơi thứ hai bị từ chối vì phase vừa được lưu ở nơi khác` | F05a `PhaseSteps` / `PhaseDraftSteps` (có sẵn) |
| `nơi thứ nhất đã lưu phase với chỉ tiêu bước 10.000–12.000` / `nơi thứ hai lưu phase với một món mới thêm vào thực đơn` / `phase "…" có chỉ tiêu bước 10.000–12.000 và thực đơn không có món mới đó` | **mới** `FoodInMenuSteps.FirstPlaceSavedSteps` / `SecondPlaceAddsItem` / `StepsKeptWithoutNewItem` |
| `học viên "…" có phase nháp "…" với bữa "…"` | Task 1 `PhaseMenuSteps` |
| `học viên đó đang tạm dừng coaching` | **mới** `ThatStudentPaused` |
| `coach thêm 2 quả "Trứng gà" vào bữa "…"` / `bữa "…" có món "Trứng gà" 2 quả` | Task 2 `PhaseMenuSteps` |
| `học viên đó đã kết thúc coaching` / `phase không được lưu vì học viên đã kết thúc coaching` | F05a `PhaseDraftSteps` |
| `coach đặt chỉ tiêu ngủ là "từ 7 giờ" cho phase đó` | Task 6 `PhaseTargetSteps.SetTarget` |
| `học viên "…" có phase nháp "…" với món "…" 250 gram trong bữa "…"` | Task 2 |
| `học viên "…" có phase nháp "…" đã chốt thực đơn gốc có món "…" 20 gram` / `coach đã bỏ món "…" khỏi thực đơn của phase đó` / `… chưa chốt thực đơn gốc, với món "…" 100 gram trong bữa "…"` | Task 4 `PhaseOriginalMenuSteps` |
| `coach xoá thực phẩm "…" khỏi thư viện` / `thực phẩm không bị xoá vì đang có trong thực đơn` / `coach được gợi ý ẩn thực phẩm đó` | **mới** `DeleteFromLibrary` / `NotDeleted` / `SuggestedToHide` |
| `đó là phase duy nhất có "…"` / `đó là thực đơn duy nhất có "…"` / `coach đã lưu phase với món "…" bị bỏ khỏi bữa "…"` | **mới** `OnlyPhaseWith` / `OnlyMenuWith` / `SavedWithoutItem` |
| `coach đã xoá phase "…"` | F05a `ExerciseInUseSteps.PhaseDeleted` (có sẵn) |
| `thư viện không còn thực phẩm "…"` | F04 `FoodVisibilitySteps.LibraryNoLongerHas` (đọc `foods.Deleted`) |

- [ ] **Step 1: Viết integration test lưu an toàn và quyền cho các phần mới**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseNutritionSaveTests.cs`:
```csharp
using System.Net;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F05b Task 7: phiên bản cũ, học viên kết thúc/tạm dừng, quyền và body F05a — cho thực đơn, gốc, bổ sung, chỉ tiêu, check-in.</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseNutritionSaveTests(ApiFactory factory)
{
    private static readonly TargetsCommand StepsTarget = new(new TargetCommand("Range", 10000, 12000), null, null, null, null);

    private static MealCommand Meal(string name, params Guid[] foods) =>
        new(null, null, name, null, null, foods.Select(f => (MealItemCommand?)new MealItemCommand(null, null, f, 250)).ToList());

    private static SupplementCommand Creatine => new("Creatine", "5g", "PreWorkout", "Sau tập");

    private async Task<(HttpClient Admin, Guid StudentId, PhaseDetailDto Phase, Guid FoodId)> NewPhaseAsync()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var food = await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Cơm trắng"), "Carb");
        return (admin, student.Id, await PhaseRequests.CreateAsync(admin, student.Id), food.Id);
    }

    /// <summary>Mỗi phần mới của PUT, áp lên lệnh lưu nháp.</summary>
    public static TheoryData<string> Parts => ["meals", "pin", "supplements", "targets", "checkInMetrics"];

    private static SavePhaseCommand With(SavePhaseCommand c, string part, Guid foodId) => part switch
    {
        "meals" => c with { Meals = [Meal("Bữa trưa", foodId)] },
        "pin" => c with { Meals = [Meal("Bữa trưa", foodId)], PinOriginalMenu = true },
        "supplements" => c with { Supplements = [Creatine] },
        "targets" => c with { Targets = StepsTarget },
        "checkInMetrics" => c with { CheckInMetrics = ["Waist"] },
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null),
    };

    // @BR-f05b-thuc-don-chi-tieu-047: nơi 1 lưu (version mới), nơi 2 gửi version lúc mở → 409; phase giữ đúng bản của nơi 1
    [Theory]
    [MemberData(nameof(Parts))]
    public async Task BR047_Change_based_on_a_stale_version_is_rejected(string part)
    {
        var (admin, _, opened, foodId) = await NewPhaseAsync();
        var first = await PhaseRequests.SaveOkAsync(admin, opened, c => c with { Goal = "Nơi thứ nhất" });

        var stale = await PhaseRequests.SaveAsync(admin, opened.Id, With(PhaseRequests.SaveCommand(opened), part, foodId));

        await PhaseRequests.AssertProblemAsync(stale, HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equivalent(first, await PhaseRequests.GetAsync(admin, opened.Id), strict: true);
    }

    // @BR-f05b-thuc-don-chi-tieu-047: đúng scenario living doc — nơi 1 lưu chỉ tiêu bước, nơi 2 (bản cũ) thêm món → 409; còn chỉ tiêu, không có món
    [Fact]
    public async Task BR047_Steps_target_kept_and_stale_item_not_added()
    {
        var (admin, _, opened, foodId) = await NewPhaseAsync();
        await PhaseRequests.SaveOkAsync(admin, opened, c => c with { Targets = StepsTarget });

        var stale = await PhaseRequests.SaveAsync(admin, opened.Id, PhaseRequests.SaveCommand(opened) with { Meals = [Meal("Bữa sáng", foodId)] });

        await PhaseRequests.AssertProblemAsync(stale, HttpStatusCode.Conflict, "phase.version_conflict");
        var now = await PhaseRequests.GetAsync(admin, opened.Id);
        Assert.Equal(new TargetDto("Range", 10000, 12000), now.Targets.Steps);
        Assert.Empty(now.Menu.Meals);
        Assert.Equal(0, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhaseMealItems] WHERE [FoodId] = {foodId}"));
    }

    // @BR-f05b-thuc-don-chi-tieu-048: học viên Đã kết thúc → 409 phase.student_ended cho TỪNG phần mới; phase không đổi
    [Theory]
    [MemberData(nameof(Parts))]
    public async Task BR048_Ended_student_blocks_each_new_part(string part)
    {
        var (admin, studentId, opened, foodId) = await NewPhaseAsync();
        await PhaseRequests.ChangeCoachingStatusAsync(admin, studentId, "Ended");

        var response = await PhaseRequests.SaveAsync(admin, opened.Id, With(PhaseRequests.SaveCommand(opened), part, foodId));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equivalent(opened, await PhaseRequests.GetAsync(admin, opened.Id), strict: true);
    }

    // @BR-f05b-thuc-don-chi-tieu-048: học viên Tạm dừng vẫn soạn được mọi phần mới
    [Theory]
    [MemberData(nameof(Parts))]
    public async Task BR048_Paused_student_can_still_be_planned(string part)
    {
        var (admin, studentId, opened, foodId) = await NewPhaseAsync();
        await PhaseRequests.ChangeCoachingStatusAsync(admin, studentId, "Paused");

        var response = await PhaseRequests.SaveAsync(admin, opened.Id, With(PhaseRequests.SaveCommand(opened), part, foodId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // NFR-f05b-thuc-don-chi-tieu-002: học viên gọi PUT/GET phase → 403; coach khác → 404; phase không đổi
    [Fact]
    public async Task NFR002_Only_the_owning_coach_can_read_or_change_nutrition()
    {
        var (admin, _, opened, foodId) = await NewPhaseAsync();
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var studentClient = await ExerciseRequests.StudentClientAsync(factory);
        var command = PhaseRequests.SaveCommand(opened) with
        {
            Meals = [Meal("Bữa trưa", foodId)], Supplements = [Creatine], Targets = StepsTarget, CheckInMetrics = ["Waist"],
        };

        Assert.Equal(HttpStatusCode.Forbidden, (await PhaseRequests.SaveAsync(studentClient, opened.Id, command)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync(PhaseRequests.PhaseUrl(opened.Id))).StatusCode);
        await PhaseRequests.AssertProblemAsync(await PhaseRequests.SaveAsync(otherCoach, opened.Id, command),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await otherCoach.GetAsync(PhaseRequests.PhaseUrl(opened.Id)),
            HttpStatusCode.NotFound, "phase.not_found");

        Assert.Equivalent(opened, await PhaseRequests.GetAsync(admin, opened.Id), strict: true);
    }

    // NFR-f05b-thuc-don-chi-tieu-003 @ADR-f05b-thuc-don-chi-tieu-002: body F05a (không trường mới) sau khi đã có thực đơn, gốc,
    // bổ sung, chỉ tiêu, check-in → mọi phần mới giữ nguyên, chỉ thông tin F05a đổi
    [Fact]
    public async Task NFR003_F05a_body_keeps_every_new_part()
    {
        var (admin, _, opened, foodId) = await NewPhaseAsync();
        var full = await PhaseRequests.SaveOkAsync(admin, opened, c => c with
        {
            Meals = [Meal("Bữa trưa", foodId)], PinOriginalMenu = true, Supplements = [Creatine], Targets = StepsTarget,
            CheckInMetrics = ["Weight", "Waist"],
        });

        var f05a = await PhaseRequests.SaveOkAsync(admin, full, c => c with { Goal = "Chỉ đổi mục tiêu" });

        Assert.Equal("Chỉ đổi mục tiêu", f05a.Goal);
        Assert.Equivalent(full.Menu, f05a.Menu, strict: true);
        Assert.Equivalent(full.OriginalMenu, f05a.OriginalMenu, strict: true);
        Assert.Equal(full.Supplements, f05a.Supplements);
        Assert.Equal(full.Targets, f05a.Targets);
        Assert.Equal(full.CheckInMetrics, f05a.CheckInMetrics);
        Assert.NotNull(f05a.OriginalMenu);
    }
}
```
(`PhaseRequests.SaveCommand` của F05a không gửi trường mới ⇒ chính là "body F05a". `SupplementDto`/`TargetsDto`/`CheckInMetricDto` là record ⇒ `Assert.Equal` so giá trị; `MenuDto` lồng danh sách ⇒ `Assert.Equivalent`.)

`backend/tests/Coaching.Api.IntegrationTests/Plans/FoodInUseTests.cs`:
```csharp
using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Foods;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>@BR-f05b-thuc-don-chi-tieu-049 @ADR-f05b-thuc-don-chi-tieu-012: thực phẩm trong thực đơn hoặc thực đơn gốc chỉ ẩn được.</summary>
[Collection(ApiCollection.Name)]
public sealed class FoodInUseTests(ApiFactory factory)
{
    private static string Url(Guid id) => $"{FoodRequests.Url}/{id}";

    private static MealCommand Meal(string name, params Guid[] foods) =>
        new(null, null, name, null, null, foods.Select(f => (MealItemCommand?)new MealItemCommand(null, null, f, 250)).ToList());

    /// <summary>Thực đơn đang lưu, bỏ mọi món của <paramref name="foodId"/> (giữ Id bữa/món và lineage gốc).</summary>
    private static List<MealCommand?> Without(MenuDto menu, Guid foodId) =>
        menu.Meals.Select(m => (MealCommand?)new MealCommand(m.Id, m.OriginalMealId, m.Name, m.StartTime, m.EndTime,
            m.Items.Where(i => i.FoodId != foodId)
                .Select(i => (MealItemCommand?)new MealItemCommand(i.Id, i.OriginalItemId, i.FoodId, i.Quantity)).ToList()))
            .ToList();

    private async Task<(HttpClient Admin, FoodDetailDto Food, PhaseDetailDto Phase)> FoodInMenuAsync(bool pin = false)
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Cơm trắng"), "Carb");
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, student.Id),
            c => c with { Meals = [Meal("Bữa trưa", food.Id)], PinOriginalMenu = pin ? true : null });
        return (admin, food, phase);
    }

    private static async Task AssertInUseAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("food.in_use", json.RootElement.GetProperty("code").GetString());
        Assert.Equal("Thực phẩm đang có trong thực đơn, chỉ ẩn được.", json.RootElement.GetProperty("title").GetString());
    }

    // @BR-f05b-thuc-don-chi-tieu-049: món trong thực đơn phase nháp → 409 food.in_use, thực phẩm còn, ẩn được
    [Fact]
    public async Task BR049_Food_in_a_draft_menu_cannot_be_deleted_only_hidden()
    {
        var (admin, food, _) = await FoodInMenuAsync();

        await AssertInUseAsync(await admin.DeleteAsync(Url(food.Id)));

        Assert.Equal(food.Name, (await FoodRequests.GetAsync(admin, food.Id)).Name);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Url(food.Id)}/hide", null)).StatusCode);
    }

    // @BR-f05b-thuc-don-chi-tieu-049: đã bỏ khỏi thực đơn nhưng còn trong thực đơn gốc → vẫn 409
    [Fact]
    public async Task BR049_Food_only_in_the_original_menu_cannot_be_deleted()
    {
        var (admin, food, pinned) = await FoodInMenuAsync(pin: true);
        var dropped = await PhaseRequests.SaveOkAsync(admin, pinned, c => c with { Meals = Without(pinned.Menu, food.Id) });
        Assert.DoesNotContain(dropped.Menu.Meals.SelectMany(m => m.Items), i => i.FoodId == food.Id);
        Assert.Contains(dropped.OriginalMenu!.Meals.SelectMany(m => m.Items), i => i.FoodId == food.Id);

        await AssertInUseAsync(await admin.DeleteAsync(Url(food.Id)));

        Assert.Equal(food.Name, (await FoodRequests.GetAsync(admin, food.Id)).Name);
    }

    // @BR-f05b-thuc-don-chi-tieu-049: xoá phase nháp duy nhất có thực phẩm (thực đơn + gốc xoá theo cascade) → xoá được thực phẩm
    [Fact]
    public async Task BR049_Deleting_the_only_phase_frees_the_food()
    {
        var (admin, food, phase) = await FoodInMenuAsync(pin: true);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Url(food.Id))).StatusCode);

        await FoodRequests.AssertProblemAsync(await admin.GetAsync(Url(food.Id)), HttpStatusCode.NotFound, "food.not_found");
    }

    // @BR-f05b-thuc-don-chi-tieu-049: chưa chốt gốc, bỏ món khỏi thực đơn duy nhất có nó rồi lưu → xoá được
    [Fact]
    public async Task BR049_Removing_the_item_frees_the_food()
    {
        var (admin, food, phase) = await FoodInMenuAsync();
        await PhaseRequests.SaveOkAsync(admin, phase, c => c with { Meals = Without(phase.Menu, food.Id) });

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Url(food.Id))).StatusCode);
    }

    // @ADR-f05b-thuc-don-chi-tieu-012: bước kiểm bị vượt (IFoodUsage giả "chưa dùng" — như phase vừa thêm món giữa lúc kiểm và lúc
    // xoá) → FK NO ACTION (SQL 547) vẫn chặn, ReferenceConstraintException → 409 food.in_use; áp cho cả món thực đơn và món gốc
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ADR012_Foreign_key_blocks_the_delete_when_the_check_is_bypassed(bool onlyInOriginal)
    {
        var (admin, food, phase) = await FoodInMenuAsync(pin: onlyInOriginal);
        if (onlyInOriginal)
            await PhaseRequests.SaveOkAsync(admin, phase, c => c with { Meals = Without(phase.Menu, food.Id) });
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            services.RemoveAll<IFoodUsage>();
            services.AddScoped<IFoodUsage, NeverUsed>();
        }));
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        await AssertInUseAsync(await racing.DeleteAsync(Url(food.Id)));

        Assert.Equal(food.Name, (await FoodRequests.GetAsync(admin, food.Id)).Name);
    }

    // @ADR-f05b-thuc-don-chi-tieu-012 @ADR-f04-thu-vien-thuc-pham-005: cài đặt đăng ký sau cùng là truy vấn thực đơn
    [Fact]
    public async Task ADR012_Registered_usage_reports_foods_in_menus()
    {
        var (admin, used, _) = await FoodInMenuAsync();
        var unused = await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Khoai lang"), "Carb");

        await using var scope = factory.Services.CreateAsyncScope();
        var usage = scope.ServiceProvider.GetRequiredService<IFoodUsage>();

        Assert.IsType<PhaseFoodUsage>(usage);
        Assert.True(await usage.IsUsedAsync(used.Id));
        Assert.False(await usage.IsUsedAsync(unused.Id));
    }

    private sealed class NeverUsed : IFoodUsage
    {
        public Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default) => Task.FromResult(false);
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Foods/FoodHideDeleteTests.cs` — thay test `ADR005_Default_usage_is_never_used` (F05b đăng ký cài đặt thật, ADR-f04-thu-vien-thuc-pham-005 "đăng ký sau thắng"):
```csharp
    // @ADR-f04-thu-vien-thuc-pham-005 @ADR-f05b-thuc-don-chi-tieu-012: F05b đăng ký lại IFoodUsage bằng truy vấn thực đơn (đăng ký sau
    // thắng NoFoodUsage); thực phẩm chưa vào thực đơn nào → "chưa được dùng"
    [Fact]
    public async Task ADR005_Registered_usage_is_the_menu_query()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var usage = scope.ServiceProvider.GetRequiredService<IFoodUsage>();

        Assert.IsType<PhaseFoodUsage>(usage);
        Assert.False(await usage.IsUsedAsync(Guid.NewGuid()));
    }
```
và thêm `using Coaching.Application.Plans;` đầu file.

- [ ] **Step 2: Chạy test — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.PhaseNutritionSaveTests|FullyQualifiedName~Coaching.Api.IntegrationTests.Plans.FoodInUseTests|FullyQualifiedName~Coaching.Api.IntegrationTests.Foods.FoodHideDeleteTests"`
Expected: FAIL — build error `CS0246: The type or namespace name 'PhaseFoodUsage' could not be found`. (Sau Step 3, riêng `PhaseNutritionSaveTests` PASS ngay — xem Lệch: hành vi có sẵn từ F05a + thứ tự handler Task 1–6, test chỉ khoá lại.)

- [ ] **Step 3: Viết truy vấn "thực phẩm đang dùng", đăng ký, bắt FK khi xoá, chú thích thứ tự kiểm khi lưu**

`backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` — thêm ngay sau `Task<bool> UsesExerciseAsync(...)`:
```csharp

    /// <summary>
    /// @BR-f05b-thuc-don-chi-tieu-049 @ADR-f05b-thuc-don-chi-tieu-012: có món trong thực đơn HOẶC thực đơn gốc của phase bất kỳ
    /// (kể cả Nháp) trỏ tới thực phẩm. Thực phẩm chỉ thuộc một coach nên không cần lọc thêm theo coach.
    /// </summary>
    Task<bool> UsesFoodAsync(Guid foodId, CancellationToken ct = default);
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — thêm ngay sau `UsesExerciseAsync`:
```csharp

    // @BR-f05b-thuc-don-chi-tieu-049 @ADR-f05b-thuc-don-chi-tieu-012: hai EXISTS theo IX_PhaseMealItems_FoodId và
    // IX_PhaseOriginalMealItems_FoodId; cột FoodId của món gốc đọc theo tên cột (không phụ thuộc thuộc tính public/private của Task 4)
    public async Task<bool> UsesFoodAsync(Guid foodId, CancellationToken ct = default) =>
        await db.Set<MealItem>().AnyAsync(i => i.FoodId == foodId, ct)
        || await db.Set<OriginalMealItem>().AnyAsync(i => EF.Property<Guid>(i, "FoodId") == foodId, ct);
```

`backend/src/Coaching.Application/Plans/PhaseFoodUsage.cs`:
```csharp
using Coaching.Application.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @BR-f05b-thuc-don-chi-tieu-049 @ADR-f05b-thuc-don-chi-tieu-012 @ADR-f04-thu-vien-thuc-pham-005: thực phẩm đang dùng = có ít nhất
/// một món trong thực đơn hoặc thực đơn gốc của phase bất kỳ (kể cả Nháp). Thay <see cref="NoFoodUsage"/> của F04.
/// </summary>
public sealed class PhaseFoodUsage(IPhaseRepository phases) : IFoodUsage
{
    public Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default) => phases.UsesFoodAsync(foodId, ct);
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — ngay SAU dòng `services.AddScoped<IFoodUsage, NoFoodUsage>();` (giữ dòng cũ — đăng ký sau thắng, đúng ADR-f04-thu-vien-thuc-pham-005):
```csharp
        // @ADR-f05b-thuc-don-chi-tieu-012 @BR-f05b-thuc-don-chi-tieu-049: thực phẩm đang có trong thực đơn/thực đơn gốc chỉ ẩn được
        services.AddScoped<IFoodUsage, PhaseFoodUsage>();
```

`backend/src/Coaching.Application/Foods/Commands/DeleteFood.cs` — khối `try { await unitOfWork.SaveChangesAsync(ct); }` thêm nhánh `catch` sau `catch (ConcurrencyConflictException)`:
```csharp
        catch (ReferenceConstraintException)
        {
            // @BR-f05b-thuc-don-chi-tieu-049 @ADR-f05b-thuc-don-chi-tieu-012: phase vừa thêm món giữa bước kiểm và lệnh xoá →
            // FK NO ACTION của PhaseMealItems/PhaseOriginalMealItems chặn (SQL 547)
            return Result.Failure(FoodErrors.InUse);
        }
```
(`ReferenceConstraintException` ở `Coaching.Application.Common` — file đã `using Coaching.Application.Common;`.)

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` — KHÔNG đổi logic; xác nhận thứ tự (version → load for update → Ended → … → thực đơn → chốt → bổ sung → chỉ tiêu → check-in → overlap → SaveChanges) và thêm chú thích vào hai chỗ kiểm có sẵn:
- thay `// @BR-f05a-phase-buoi-tap-029: bắt buộc version lúc mở` bằng:
```csharp
        // @BR-f05a-phase-buoi-tap-029 @BR-f05b-thuc-don-chi-tieu-047: bắt buộc version lúc mở — GetForUpdateAsync luôn ghi dòng Phases
        // nên bản cũ bị từ chối cả khi chỉ thực đơn, gốc, bổ sung, chỉ tiêu hay check-in đổi
```
- thay `// @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: học viên đã kết thúc coaching → không sửa phase nào` bằng:
```csharp
        // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007 @BR-f05b-thuc-don-chi-tieu-048: học viên đã kết thúc coaching → không
        // sửa phase nào (kiểm TRƯỚC mọi phần mới); Tạm dừng vẫn soạn được
```

- [ ] **Step 4: Chạy test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans|FullyQualifiedName~Coaching.Api.IntegrationTests.Foods"`
Expected: PASS — `PhaseNutritionSaveTests` 18 test (BR047 Theory 5 + BR047 Fact 1 + BR048 Ended Theory 5 + BR048 Paused Theory 5 + NFR002 1 + NFR003 1), `FoodInUseTests` 7 test (BR-049 4 Fact + ADR012 Theory 2 + ADR012 Fact 1), `FoodHideDeleteTests.ADR005_Registered_usage_is_the_menu_query` Passed; mọi test Plans/Foods của F04, F05a, Task 1–6 vẫn Passed.

- [ ] **Step 5: Chuyển trạng thái dùng chung giữa các lớp step sang support (không đổi hành vi F04/F05a)**

`backend/tests/Coaching.Acceptance/Support/PhaseApi.cs` — thêm ngay sau property `CurrentPhase`:
```csharp

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-029 @BR-f05b-thuc-don-chi-tieu-047: bản phase lúc "coach mở phase … ở hai nơi" — [0] nơi thứ nhất,
    /// [1] nơi thứ hai. Ở support (DI theo scenario) để mọi lớp step dùng chung.
    /// </summary>
    public PhaseDetailDto?[] Opened { get; } = new PhaseDetailDto?[2];
```

`backend/tests/Coaching.Acceptance/Steps/PhaseDraftSteps.cs` — xoá dòng `private readonly PhaseDetailDto?[] _places = new PhaseDetailDto?[2];` và thay MỌI `_places[` bằng `phases.Opened[` (4 chỗ: `OpenTwice` ×2, `FirstPlaceSaved`, `SecondPlaceSaves`). Không đổi regex hay assert nào.

`backend/tests/Coaching.Acceptance/Support/FoodApi.cs` — thêm ngay sau property `Ids`:
```csharp

    /// <summary>
    /// @BR-f04-thu-vien-thuc-pham-009 @BR-f05b-thuc-don-chi-tieu-049: thực phẩm của lần xoá trong scenario (chụp trước khi xoá) —
    /// câu "thư viện không còn thực phẩm …" của F04 đọc lại theo Id lúc xoá, dù câu xoá nằm ở lớp step nào.
    /// </summary>
    public Dictionary<string, FoodDetailDto> Deleted { get; } = new();
```

`backend/tests/Coaching.Acceptance/Steps/FoodVisibilitySteps.cs` — xoá field `private readonly Dictionary<string, FoodDetailDto> _deleted = new();`, thay MỌI `_deleted` bằng `foods.Deleted` (3 chỗ: `Delete`, `LibraryNoLongerHas`, `NameIsFreeAgain`), và đổi chú thích của `Delete` thành:
```csharp
    // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005: thực phẩm chưa vào thực đơn nào (PhaseFoodUsage của F05b trả "chưa dùng")
```

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05a-phase-buoi-tap-029|Category=BR-f04-thu-vien-thuc-pham-009)&Category!=web&Category!=manual"`
Expected: `Failed: 0` — scenario F05a BR-029 và F04 BR-009 vẫn Passed sau khi dời trạng thái.

- [ ] **Step 6: Viết step definitions cho Rule BR-047, BR-048, BR-049**

`backend/tests/Coaching.Acceptance/Steps/FoodInMenuSteps.cs`:
```csharp
using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F05b Task 7: lưu an toàn (phiên bản cũ, học viên tạm dừng) và thực phẩm đang có trong thực đơn / thực đơn gốc. Câu chung của F05a
/// ("coach mở phase … ở hai nơi", "… bị từ chối vì phase vừa được lưu ở nơi khác", "học viên đó đã kết thúc coaching",
/// "coach đã xoá phase …") và F04 ("thư viện không còn thực phẩm …") dùng lại, không bind lại.
/// </summary>
[Binding]
public sealed class FoodInMenuSteps(
    AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseSessionApi allPhases, MenuApi menu, FoodApi foods)
{
    private Guid? _newItemFood;

    // @BR-f05b-thuc-don-chi-tieu-047: nơi thứ nhất lưu từ bản lúc mở (version mới sau lần lưu này)
    [Given(@"^nơi thứ nhất đã lưu phase với chỉ tiêu bước ([\d.]+–[\d.]+)$")]
    public async Task FirstPlaceSavedSteps(string range) =>
        Assert.Equal(HttpStatusCode.OK, (await phases.TrySaveAsync(phases.Phase,
            c => c with { Targets = new TargetsCommand(TargetText.Parse("bước", range), null, null, null, null) },
            phases.Opened[0])).StatusCode);

    // @BR-f05b-thuc-don-chi-tieu-047: nơi thứ hai vẫn gửi version lúc mở (đã cũ) kèm một món mới
    [When(@"^nơi thứ hai lưu phase với một món mới thêm vào thực đơn$")]
    public async Task SecondPlaceAddsItem()
    {
        var foodId = await menu.EnsureFoodAsync("Trứng gà", "Đạm", "quả");
        _newItemFood = foodId;
        await phases.TrySaveAsync(phases.Phase, c => c with
        {
            Meals = [new MealCommand(null, null, "Bữa sáng", null, null, [new MealItemCommand(null, null, foodId, 2)])],
        }, phases.Opened[1]);
    }

    // @BR-f05b-thuc-don-chi-tieu-047: phase giữ chỉ tiêu của nơi thứ nhất, không có món của nơi thứ hai
    [Then(@"^phase ""([^""]*)"" có chỉ tiêu bước ([\d.]+–[\d.]+) và thực đơn không có món mới đó$")]
    public async Task StepsKeptWithoutNewItem(string phaseName, string range)
    {
        var phase = await phases.GetAsync(phaseName);
        Assert.Equal(TargetText.Expected("bước", range), phase.Targets.Steps);
        Assert.DoesNotContain(phase.Menu.Meals.SelectMany(m => m.Items), i => i.FoodId == _newItemFood);
    }

    // @BR-f05b-thuc-don-chi-tieu-048: học viên Tạm dừng vẫn được soạn (khác Đã kết thúc)
    [Given(@"^học viên đó đang tạm dừng coaching$")]
    public async Task ThatStudentPaused() =>
        Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(phases.Student, "Paused", "Đi công tác")).StatusCode);

    // @BR-f05b-thuc-don-chi-tieu-049: tiền đề — đúng một phase của scenario có thực phẩm (thực đơn hoặc gốc)
    [Given(@"^đó là phase duy nhất có ""([^""]*)""$")]
    public async Task OnlyPhaseWith(string food)
    {
        var id = foods.IdOf(food);
        Assert.Single(await allPhases.AllAsync(), p => InMenu(p.Menu, id) || InMenu(p.OriginalMenu, id));
    }

    // @BR-f05b-thuc-don-chi-tieu-049: tiền đề — đúng một thực đơn có thực phẩm và không thực đơn gốc nào có nó
    [Given(@"^đó là thực đơn duy nhất có ""([^""]*)""$")]
    public async Task OnlyMenuWith(string food)
    {
        var id = foods.IdOf(food);
        var all = await allPhases.AllAsync();
        Assert.Single(all, p => InMenu(p.Menu, id));
        Assert.DoesNotContain(all, p => InMenu(p.OriginalMenu, id));
    }

    // @BR-f05b-thuc-don-chi-tieu-049: lưu thực đơn đang có, bỏ mọi món của thực phẩm khỏi bữa đó
    [Given(@"^coach đã lưu phase với món ""([^""]*)"" bị bỏ khỏi bữa ""([^""]*)""$")]
    public async Task SavedWithoutItem(string food, string meal)
    {
        var id = foods.IdOf(food);
        await menu.SaveMenuAsync(phases.Phase, meals => meals
            .Select(m => m.Name == meal ? m with { Items = m.Items!.Where(i => i is not null && i.FoodId != id).ToList() } : m)
            .ToList());
        Assert.DoesNotContain((await menu.MealAsync(phases.Phase, meal)).Items, i => i.FoodId == id);
    }

    // @BR-f05b-thuc-don-chi-tieu-049: chụp thực phẩm trước khi xoá (câu F04 "thư viện không còn thực phẩm …" đọc foods.Deleted)
    [When(@"^coach xoá thực phẩm ""([^""]*)"" khỏi thư viện$")]
    public async Task DeleteFromLibrary(string name)
    {
        foods.Deleted[name] = await foods.GetAsync(name);
        await foods.TryDeleteAsync(name);
    }

    // @BR-f05b-thuc-don-chi-tieu-049: 409 food.in_use, thực phẩm vẫn còn trong thư viện
    [Then(@"^thực phẩm không bị xoá vì đang có trong thực đơn$")]
    public async Task NotDeleted()
    {
        await foods.AssertErrorAsync(HttpStatusCode.Conflict, "food.in_use");
        using var response = await foods.TryGetAsync(foods.Deleted.Values.Single().Id);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05b-thuc-don-chi-tieu-049: câu báo gợi ý ẩn thực phẩm (FoodErrors.InUse của F04)
    [Then(@"^coach được gợi ý ẩn thực phẩm đó$")]
    public async Task SuggestedToHide()
    {
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        Assert.Equal("Thực phẩm đang có trong thực đơn, chỉ ẩn được.", json.RootElement.GetProperty("title").GetString());
    }

    private static bool InMenu(MenuDto? menu, Guid foodId) =>
        menu is not null && menu.Meals.Any(m => m.Items.Any(i => i.FoodId == foodId));
}
```
(`MenuApi.EnsureFoodAsync("Trứng gà", "Đạm", "quả")` tạo thực phẩm với số liệu mặc định của bảng trong `MenuApi` (Task 1/2) hoặc trả Id có sẵn; `MenuApi.SaveMenuAsync` gửi `ToCommands(menu)` đã giữ Id bữa/món và lineage gốc nên chỉ món bị lọc là đổi.)

- [ ] **Step 7: Chạy acceptance của Task 7 — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f05b-thuc-don-chi-tieu-047|Category=BR-f05b-thuc-don-chi-tieu-048|Category=BR-f05b-thuc-don-chi-tieu-049|Category=BR-f05a-phase-buoi-tap-029|Category=BR-f05a-phase-buoi-tap-033|Category=BR-f04-thu-vien-thuc-pham-009)&Category!=web&Category!=manual"`
Expected: `Failed: 0` — BR-047 ×1, BR-048 ×2, BR-049 ×4 Passed; scenario F05a BR-029/033 và F04 BR-009 (câu dùng chung, `foods.Deleted`/`phases.Opened`) vẫn Passed; không `Ambiguous step definitions` (`coach xoá thực phẩm "…" khỏi thư viện` ≠ `^coach xoá thực phẩm "…"$` của F04; `đó là phase duy nhất có "…"` ≠ `… có bài "…"` của F05a).

- [ ] **Step 8: Verify tổng backend**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: build 0 warning; **0 Failed** — mọi scenario `@api` của `features/giao-an/soan/thuc-don-chi-tieu.feature` đã bind (không còn `No matching step definition found`), mọi Domain/Application/integration/acceptance test của F02–F05a và Task 1–7 Passed.

- [ ] **Step 9: Commit**

```bash
git add backend/src/Coaching.Application/Plans/PhaseFoodUsage.cs backend/src/Coaching.Domain/Plans/IPhaseRepository.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Application/Foods/Commands/DeleteFood.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseNutritionSaveTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/FoodInUseTests.cs backend/tests/Coaching.Api.IntegrationTests/Foods/FoodHideDeleteTests.cs backend/tests/Coaching.Acceptance/Support/PhaseApi.cs backend/tests/Coaching.Acceptance/Support/FoodApi.cs backend/tests/Coaching.Acceptance/Steps/PhaseDraftSteps.cs backend/tests/Coaching.Acceptance/Steps/FoodVisibilitySteps.cs backend/tests/Coaching.Acceptance/Steps/FoodInMenuSteps.cs
git commit -m "$(cat <<'MSG'
feat(plans): foods in any menu or original menu cannot be deleted; stale or ended-student saves reject every nutrition part (BR-f05b-thuc-don-chi-tieu-047..049)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
MSG
)"
```

---

### Task 8: [UI] Tab "Dinh dưỡng" — thực đơn, đổi món, thực đơn gốc, thực phẩm bổ sung + e2e @web

Screen (tech-design §3 UI): màn **Soạn phase** `/hoc-vien/:id/giao-an/:phaseId`, tab **"Dinh dưỡng"** — prototype `AdSoanGiaoAn` nhánh `isDD`; phần *suy ra* (nút Chốt, ↑↓✕ bữa/món, "+ Thêm bữa", hàng bữa có món bị bỏ, section "Thực phẩm bổ sung") theo tech-design (OQ-21).

**Files:**
- Create: `frontend/projects/admin/src/app/plans/food-swap.ts`, `food-swap.spec.ts`; `frontend/projects/admin/src/app/plans/menu-editor.component.{ts,html,scss,spec.ts}`; `frontend/projects/admin/src/app/plans/supplements-editor.component.{ts,html,scss,spec.ts}`; `frontend/e2e/steps/menu-editor.steps.ts`.
- Modify: `frontend/projects/admin/src/app/plans/phase-editor.component.{ts,html,scss,spec.ts}` (hiện tab "Dinh dưỡng", `dirty` gồm meals/pin/supplements, body PUT gửi `meals`, `pinOriginalMenu`, `supplements`), `frontend/projects/admin/src/app/plans/plans.api.ts` (+ spec: kiểu body/DTO mới), `frontend/projects/admin/src/app/plans/plan.models.ts` (nếu thiếu `SavePhaseBody` fields).
- Consumes (no change): `frontend/projects/admin/src/app/foods/foods.api.ts` (`list()` → thực phẩm không ẩn, đủ số liệu).

**Interfaces:**
- Consumes: Task 3 `Macro`, `MealModel`, `MealItemModel`, `MenuModel`, `itemAmounts`, `mealTotals`, `dayTotals`, `formatMacro`; Task 4 `diffMenu`, `restoreOriginal`, `PhaseDetail.originalMenu`; Task 5 `SupplementModel`, `SUPPLEMENT_GROUPS`; F05a `PhaseEditorComponent` (`dirty`, save, 409 reload), `unsaved-changes.guard.ts`; F04 `FoodsApi.list()`.
- Produces:
  ```ts
  // food-swap.ts  (ADR-f05b-thuc-don-chi-tieu-005)
  export type MainMacro = 'protein' | 'carb' | 'fat' | null;
  export function mainMacroOf(group: FoodGroupCode): MainMacro;   // Protein→protein; Carb/Fruit/Vegetable→carb; Fat→fat; Other→null
  export interface SwapFood { group: FoodGroupCode; unit: FoodUnitCode; per: Macro | null; }
  export function swapQuantity(from: SwapFood, quantity: number, to: SwapFood): number | null; // round half up to 1 gram; null when khác macro chính / Khác / không tính macro / macro 0 / khác gram / kết quả làm tròn < 1 gram (không có mức tối đa — OQ-12, OQ-13)
  // menu-editor.component.ts
  @Component({ selector: 'app-menu-editor', standalone: true })
  export class MenuEditorComponent {
    meals = model.required<MealModel[]>(); original = input<MenuModel | null>(null); foods = input.required<FoodListItem[]>(); disabled = input(false);
    pinRequested = output<void>();   // phase-editor sets pinOriginalMenu = true, marks dirty, sets local original = current menu copy
  }
  // supplements-editor.component.ts
  @Component({ selector: 'app-supplements-editor', standalone: true })
  export class SupplementsEditorComponent { supplements = model.required<SupplementModel[]>(); disabled = input(false); }
  ```
  DOM contract for e2e (data-testid): `menu-kpi-{carb|fat|protein|kcal}`, `meal-row` (tbody, `data-meal-name`), `meal-total-{fat|carb|protein|kcal}`, `item-row` (`data-food-name`, class `differs` khi khác gốc), `item-quantity` (input), `item-food` (select), `item-{fat|carb|protein|kcal}`, buttons by accessible name "Chốt làm thực đơn gốc", "Về thực đơn gốc", "Lưu nháp".

**Owns:** `@BR-f05b-thuc-don-chi-tieu-019`, `@BR-f05b-thuc-don-chi-tieu-020`, `@BR-f05b-thuc-don-chi-tieu-021`, `@BR-f05b-thuc-don-chi-tieu-022` | `@ADR-f05b-thuc-don-chi-tieu-005`
Covers NFR: `NFR-f05b-thuc-don-chi-tieu-004` (rời trang khi còn thay đổi ở tab Dinh dưỡng → hỏi xác nhận).


Bind 8 scenario `@web` của `features/giao-an/soan/thuc-don-chi-tieu.feature` (living doc đã khoá — KHÔNG sửa): BR-018 ×1, BR-019 (outline 3 dòng), BR-020 ×1, BR-021 (outline 2 dòng), BR-022 (outline 4 dòng), BR-027 ×3 → **14 pickle**. Background `coach "Coach Duobexiuuu" đã đăng nhập` đã có ở `student-profile.steps.ts` — dùng lại, không định nghĩa lại. Feature-level `@api` vẫn có trên các scenario này (thừa kế) nhưng Reqnroll chạy `Category!=web`; CucumberJS chỉ chạy `@web and not @manual`.

Dữ liệu có sẵn (Given) đi qua API (học viên mới mỗi scenario, email có hậu tố `+e2e…`; thực phẩm tạo mới với tên có hậu tố ` e2e…` — DB compose có 95 thực phẩm nạp sẵn "Ức gà…", "Chuối…"), thao tác coach (When) qua UI tab "Dinh dưỡng", kiểm (Then) qua DOM theo `data-testid` **và** qua API sau "Lưu nháp" (lưu thật). Mỗi lần chạy để lại 14 học viên, 14 phase nháp và các thực phẩm có hậu tố trong DB compose (thực phẩm trong thực đơn không xoá được — BR-049; chấp nhận như F03/F04/F05a).

**Lệch/Giả định (giữ khi làm):**
- Hàng **"Tổng {tên bữa}"** cuối mỗi `<tbody>` (4 ô `meal-total-*`) là *suy ra* (OQ-21): prototype chỉ hiện kcal bữa ở hàng tiêu đề, nhưng BR-016/018 cần tổng Carb/Fat/Protein của bữa nhìn thấy được.
- Select thực phẩm: `<optgroup>` nhóm của món hiện tại trước, rồi các nhóm còn lại theo thứ tự `FOOD_GROUPS` (tech-design §3 UI — spec cho đổi khác nhóm, BR-022); luôn có option của món hiện tại kể cả khi thực phẩm đã ẩn (BR-010); cuối danh sách "✕ Không chọn (xoá dòng này)" như prototype.
- Chốt gốc trên web (ADR-006): `phase-editor` chép thực đơn đang soạn thành bản gốc cục bộ (id tạm `local-…`) và gắn `originalMealId/originalItemId` của bữa/món vào bản chép → hết đánh dấu ngay; khi `pinOriginalMenu` đang chờ lưu, body PUT gửi `originalMealId/originalItemId` = `null` (server ghép lại trong `PinOriginalMenu()`).
- Scenario "Về thực đơn gốc dùng số liệu lúc chốt": step `sau khi chốt, thư viện sửa Protein của "Ức gà" thành 23` ngoài sửa thư viện còn **thêm lại "Ức gà" từ thư viện** vào thực đơn qua API (món mới, không `originalItemId`, bản chụp Protein 23, thay món cũ) — để thực đơn đang soạn khác gốc (nút "Về thực đơn gốc" bật) và mang số liệu mới; Then kiểm sau khi về gốc món tính theo 22,5 (45,0g Protein cho 200 gram).
- Scenario "Phase chưa có thực đơn gốc": nút "Về thực đơn gốc" bị tắt → step When ghi nhận nút tắt (không bấm được), Then kiểm nút tắt + API `originalMenu` null + thực đơn không đổi.
- Fixture `phase()` trong `phase-editor.component.spec.ts` đã có `menu`, `originalMenu`, `supplements`, `targets`, `checkInMetrics` mặc định do Task 3–6 thêm khi đổi `PhaseDetail` (xem assumptions); test của Task 8/9 ghi đè qua `phase({ … })`.

- [ ] **Step 1: Viết spec `food-swap.spec.ts` (đổi món tự tính lượng)**

`frontend/projects/admin/src/app/plans/food-swap.spec.ts`:
```ts
import { describe, expect, it } from 'vitest';
import { SwapFood, mainMacroOf, swapQuantity } from './food-swap';
import { Macro } from './plan.models';

const per = (kcal: number, carb: number, fat: number, protein: number): Macro => ({ kcal, carb, fat, protein });
const gram = (group: SwapFood['group'], p: Macro | null): SwapFood => ({ group, unit: 'Gram', per: p });

const UC_GA = gram('Protein', per(120, 0, 2.6, 23));
const CA_TRANG = gram('Protein', per(90, 0, 1, 20));
const COM_TRANG = gram('Carb', per(130, 28.7, 0.3, 2.7));
const KHOAI_LANG = gram('Carb', per(86, 20.1, 0.1, 1.6));
const CHUOI = gram('Fruit', per(89, 22.8, 0.3, 1.1));
const TAO = gram('Fruit', per(52, 13.8, 0.2, 0.3));
const DAU_O_LIU = gram('Fat', per(884, 0, 100, 0));
const BO = gram('Fat', per(160, 8.5, 14.7, 2));
const CAI_BO_XOI = gram('Vegetable', per(23, 0.3, 0.4, 2.9));
const BONG_CAI = gram('Vegetable', per(34, 7, 0.4, 2.8));
const MUOI_HONG = gram('Other', null);
const BOT_QUE = gram('Other', per(247, 80.6, 1.2, 4));
const TRUNG_GA: SwapFood = { group: 'Protein', unit: 'Piece', per: per(72, 0.4, 4.8, 6.3) };

describe('mainMacroOf — @BR-f05b-thuc-don-chi-tieu-019', () => {
  it.each([
    ['Protein', 'protein'], ['Carb', 'carb'], ['Fruit', 'carb'], ['Vegetable', 'carb'], ['Fat', 'fat'], ['Other', null],
  ] as const)('%s → %s', (group, macro) => {
    expect(mainMacroOf(group)).toBe(macro);
  });
});

describe('swapQuantity — @ADR-f05b-thuc-don-chi-tieu-005', () => {
  // @BR-f05b-thuc-don-chi-tieu-020
  it('Ức gà 200 gram (46g Protein) → Cá trắng (Protein 20) = 230 gram', () => {
    expect(swapQuantity(UC_GA, 200, CA_TRANG)).toBe(230);
  });

  // @BR-f05b-thuc-don-chi-tieu-019: Tinh bột ↔ Trái cây ↔ Rau cùng macro chính Carb
  it.each([
    ['Cơm trắng → Khoai lang', COM_TRANG, 250, KHOAI_LANG, 357], // 250 × 28,7 / 20,1 = 356,97
    ['Chuối → Táo', CHUOI, 120, TAO, 198], // 120 × 22,8 / 13,8 = 198,26
    ['Cơm trắng → Chuối', COM_TRANG, 100, CHUOI, 126], // 100 × 28,7 / 22,8 = 125,88
    ['Bông cải → Khoai lang', BONG_CAI, 300, KHOAI_LANG, 104], // 300 × 7 / 20,1 = 104,48
    ['Dầu ô liu → Bơ', DAU_O_LIU, 10, BO, 68], // 10 × 100 / 14,7 = 68,03
  ])('%s', (_name, from, quantity, to, expected) => {
    expect(swapQuantity(from, quantity, to)).toBe(expected);
  });

  // @BR-f05b-thuc-don-chi-tieu-021: làm tròn tới 1 gram, ≥ 0,5 làm tròn lên
  it.each([
    [23.35, 234], // 200 × 23,35 / 20 = 233,5 → 234
    [23.34, 233], // 233,4 → 233
  ])('Protein %s trong 100g → %s gram', (protein, expected) => {
    expect(swapQuantity(gram('Protein', per(120, 0, 2.6, protein)), 200, CA_TRANG)).toBe(expected);
  });

  // @BR-f05b-thuc-don-chi-tieu-022
  it.each([
    ['khác macro chính (Ức gà → Cơm trắng)', UC_GA, 200, COM_TRANG],
    ['đổi sang nhóm Khác (Muối hồng → Bột quế)', MUOI_HONG, 2, BOT_QUE],
    ['đổi giữa hai món nhóm Khác có số liệu', BOT_QUE, 5, BOT_QUE],
    ['món mới không tính macro', CA_TRANG, 200, gram('Protein', null)],
    ['món cũ không tính macro', gram('Protein', null), 200, CA_TRANG],
    ['món mới có macro chính 0', UC_GA, 200, gram('Protein', per(10, 1, 1, 0))],
    ['món cũ có macro chính 0', gram('Protein', per(10, 1, 1, 0)), 200, CA_TRANG],
    ['khác đơn vị (Ức gà gram → Trứng gà quả)', UC_GA, 200, TRUNG_GA],
    ['ra dưới 1 gram (Cải bó xôi 1 gram → Bông cải: 0,04)', CAI_BO_XOI, 1, BONG_CAI],
  ])('%s → null (coach nhập lượng)', (_name, from, quantity, to) => {
    expect(swapQuantity(from, quantity, to)).toBeNull();
  });

  // @BR-f05b-thuc-don-chi-tieu-020: lượng không có mức tối đa (OQ-12, OQ-13) — lượng lớn vẫn tự tính
  it('Bông cải 5000 gram → Cải bó xôi = 116667 gram (5000 × 7 / 0,3 = 116666,67)', () => {
    expect(swapQuantity(BONG_CAI, 5000, CAI_BO_XOI)).toBe(116667);
  });

  it('lượng cũ chưa nhập (0) → null', () => {
    expect(swapQuantity(UC_GA, 0, CA_TRANG)).toBeNull();
  });
});
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — `Failed to resolve import "./food-swap"`.

- [ ] **Step 3: Viết `food-swap.ts`**

`frontend/projects/admin/src/app/plans/food-swap.ts`:
```ts
import { FoodGroupCode, FoodUnitCode, Macro } from './plan.models';

/**
 * @ADR-f05b-thuc-don-chi-tieu-005: đổi món tự tính lượng chỉ chạy ở trình soạn (như RIR↔RPE của F05a);
 * server chỉ nhận foodId + quantity và kiểm BR-008/011/012.
 */
export type MainMacro = 'protein' | 'carb' | 'fat' | null;

// @BR-f05b-thuc-don-chi-tieu-019: Đạm → Protein; Tinh bột, Trái cây, Rau → Carb; Chất béo → Fat; Khác → không có
const MAIN_MACRO: Record<FoodGroupCode, MainMacro> = {
  Protein: 'protein', Carb: 'carb', Fruit: 'carb', Vegetable: 'carb', Fat: 'fat', Other: null,
};

export function mainMacroOf(group: FoodGroupCode): MainMacro {
  return MAIN_MACRO[group];
}

export interface SwapFood {
  group: FoodGroupCode;
  unit: FoodUnitCode;
  /** Số liệu trong 100g (gram) / 1 đơn vị; null = không tính macro. */
  per: Macro | null;
}

const MIN_GRAM = 1;

/**
 * @BR-f05b-thuc-don-chi-tieu-020: cùng macro chính, cùng gram, hai bên macro chính > 0 → lượng mới = lượng cũ × macro cũ / macro mới.
 * @BR-f05b-thuc-don-chi-tieu-021: làm tròn tới 1 gram, phần lẻ ≥ 0,5 làm tròn lên.
 * @BR-f05b-thuc-don-chi-tieu-022: còn lại (khác macro chính, nhóm Khác, không tính macro, macro 0, khác đơn vị, làm tròn ra 0 gram) → null.
 * Không có mức tối đa (OQ-12, OQ-13).
 */
export function swapQuantity(from: SwapFood, quantity: number, to: SwapFood): number | null {
  const macro = mainMacroOf(from.group);
  if (macro === null || macro !== mainMacroOf(to.group)) return null;
  if (from.unit !== 'Gram' || to.unit !== 'Gram' || !from.per || !to.per) return null;
  const before = from.per[macro];
  const after = to.per[macro];
  if (!(before > 0) || !(after > 0) || !(quantity > 0)) return null;
  // toFixed(6) bỏ sai số dấu phẩy động (200 × 23,35 / 20 = 233,50000000000003) trước khi làm tròn nửa lên
  const exact = Number(((quantity * before) / after).toFixed(6));
  const rounded = Math.floor(exact + 0.5);
  return rounded >= MIN_GRAM ? rounded : null;
}
```

- [ ] **Step 4: Chạy — kỳ vọng PASS**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: PASS — `food-swap.spec.ts` 25 test (6 + 1 + 5 + 2 + 9 + 1 + 1) xanh; spec cũ và spec Task 3/4/6 (`nutrition-math`, `menu-diff`, `target-text`) vẫn xanh.

- [ ] **Step 5: Viết spec `menu-editor.component.spec.ts`**

`frontend/projects/admin/src/app/plans/menu-editor.component.spec.ts`:
```ts
import { TestBed } from '@angular/core/testing';
import { describe, expect, it, vi } from 'vitest';
import { FoodListItem } from '../foods/food.models';
import { MenuEditorComponent } from './menu-editor.component';
import { restoreOriginal } from './menu-diff';
import { MealItemModel, MealModel, MenuModel } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

const food = (id: string, name: string, group: FoodListItem['group'], unit: FoodListItem['unit'],
  n: [number, number, number, number] | null, isHidden = false): FoodListItem => ({
  id, name, group, unit, isHidden,
  kcal: n?.[0] ?? null, carb: n?.[1] ?? null, fat: n?.[2] ?? null, protein: n?.[3] ?? null,
});

// Thứ tự như GET /api/admin/foods (sắp theo tên); "Tôm" đang ẩn.
const FOODS: FoodListItem[] = [
  food('f-ca', 'Cá trắng', 'Protein', 'Gram', [90, 0, 1, 20]),
  food('f-com', 'Cơm trắng', 'Carb', 'Gram', [130, 28.7, 0.3, 2.7]),
  food('f-dau', 'Dầu mè', 'Fat', 'Gram', [36, 0, 4, 0]),
  food('f-muoi', 'Muối hồng', 'Other', 'Gram', null),
  food('f-tom', 'Tôm', 'Protein', 'Gram', [99, 0.2, 0.3, 24], true),
  food('f-trung', 'Trứng gà', 'Protein', 'Piece', [72, 0.4, 4.8, 6.3]),
  food('f-uc', 'Ức gà', 'Protein', 'Gram', [120, 0, 2.6, 23]),
];

function item(foodId: string, quantity: number | null, extra: Partial<MealItemModel> = {}): MealItemModel {
  const f = FOODS.find((x) => x.id === foodId)!;
  return {
    foodId, name: f.name, group: f.group, unit: f.unit, quantity,
    per: f.kcal === null ? null : { kcal: f.kcal, carb: f.carb!, fat: f.fat!, protein: f.protein! }, ...extra,
  };
}

const meal = (name: string, items: MealItemModel[], extra: Partial<MealModel> = {}): MealModel =>
  ({ name, startTime: null, endTime: null, items, ...extra });

describe('MenuEditorComponent', () => {
  async function setup(meals: MealModel[], original: MenuModel | null = null, disabled = false) {
    const fixture = TestBed.createComponent(MenuEditorComponent);
    fixture.componentRef.setInput('meals', meals);
    fixture.componentRef.setInput('original', original);
    fixture.componentRef.setInput('foods', FOODS);
    fixture.componentRef.setInput('disabled', disabled);
    fixture.detectChanges();
    await settle();
    const el = fixture.nativeElement as HTMLElement;
    const component = fixture.componentInstance;
    const render = async () => {
      fixture.detectChanges();
      await settle();
      fixture.detectChanges();
    };
    const t = (id: string, root: ParentNode = el) => root.querySelector(`[data-testid="${id}"]`)?.textContent?.trim();
    const rows = () => [...el.querySelectorAll<HTMLTableRowElement>('[data-testid="item-row"]')];
    const mealRow = (name: string) => el.querySelector<HTMLElement>(`[data-testid="meal-row"][data-meal-name="${name}"]`)!;
    const button = (text: string, root: ParentNode = el) =>
      [...root.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const choose = async (row: Element, value: string) => {
      const select = row.querySelector<HTMLSelectElement>('[data-testid="item-food"]')!;
      select.value = value;
      select.dispatchEvent(new Event('change'));
      await render();
    };
    const typeQuantity = async (row: Element, value: string) => {
      const input = row.querySelector<HTMLInputElement>('[data-testid="item-quantity"]')!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      await render();
    };
    return { fixture, el, component, render, t, rows, mealRow, button, choose, typeQuantity };
  }

  // @BR-f05b-thuc-don-chi-tieu-017 @BR-f05b-thuc-don-chi-tieu-018: KPI = tổng ngày, 1 chữ số thập phân, dấu phẩy
  it('shows the day totals as the four KPI tiles and the table footer', async () => {
    const { t, el } = await setup([
      meal('Bữa sáng', [item('f-trung', 2)]),
      meal('Bữa trưa', [item('f-uc', 200), item('f-com', 200)]),
    ]);

    expect([...el.querySelectorAll('dl dt')].map((d) => d.textContent?.trim())).toEqual(['Carb', 'Fat', 'Protein', 'Calo']);
    expect(t('menu-kpi-carb')).toBe('58,2'); // 0,8 + 0 + 57,4
    expect(t('menu-kpi-fat')).toBe('15,4'); // 9,6 + 5,2 + 0,6
    expect(t('menu-kpi-protein')).toBe('64,0'); // 12,6 + 46 + 5,4
    expect(t('menu-kpi-kcal')).toBe('644,0'); // 144 + 240 + 260
    expect(el.querySelector('tfoot')?.textContent).toContain('Tổng');
  });

  // @BR-f05b-thuc-don-chi-tieu-018
  it('rounds each item and the meal total only when displaying (3 × 0,04 Fat → 0,0 each, total 0,1)', async () => {
    const { rows, mealRow, t } = await setup([meal('Bữa phụ', [item('f-dau', 1), item('f-dau', 1), item('f-dau', 1)])]);

    expect(rows().map((r) => t('item-fat', r))).toEqual(['0,0', '0,0', '0,0']);
    expect(t('meal-total-fat', mealRow('Bữa phụ'))).toBe('0,1');
  });

  it('renders the prototype header, lead text and the meal header with meal times', async () => {
    const { el, button, mealRow } = await setup([meal('Bữa trưa', [item('f-uc', 200)], { startTime: '12:00', endTime: '13:00' })]);

    expect(el.querySelector('h2')?.textContent?.trim()).toBe('Thực đơn theo bữa');
    expect(el.querySelector('.lead')?.textContent?.trim()).toBe(
      'Đổi món thì lượng tự tính lại để giữ đúng lượng đạm, tinh bột hoặc chất béo như món cũ. Dòng tô hồng là món đã đổi hoặc món thêm.');
    expect(button('Chốt làm thực đơn gốc')).toBeDefined();
    expect(button('Về thực đơn gốc')).toBeDefined();
    const head = mealRow('Bữa trưa');
    expect(head.querySelector<HTMLInputElement>('input[aria-label="Giờ bắt đầu Bữa trưa"]')!.value).toBe('12:00');
    expect(head.querySelector<HTMLInputElement>('input[aria-label="Giờ kết thúc Bữa trưa"]')!.value).toBe('13:00');
    expect(head.textContent).toContain('240,0 kcal');
    expect([...el.querySelectorAll('thead th')].map((h) => h.textContent?.trim())).toEqual(['Lượng', 'Thực phẩm', 'Carb', 'Fat', 'Pro', 'Calo', 'Thao tác']);
  });

  // @BR-f05b-thuc-don-chi-tieu-020 @ADR-f05b-thuc-don-chi-tieu-005
  it('swaps Ức gà 200 gram to Cá trắng and recalculates the quantity to keep 46g Protein', async () => {
    const { rows, choose, t, component } = await setup([meal('Bữa trưa', [item('f-uc', 200, { id: 'i1' })])]);

    await choose(rows()[0], 'f-ca');

    const row = rows()[0];
    expect(row.getAttribute('data-food-name')).toBe('Cá trắng');
    expect(row.querySelector<HTMLInputElement>('[data-testid="item-quantity"]')!.value).toBe('230');
    expect(t('item-protein', row)).toBe('46,0');
    expect(component.meals()[0].items[0]).toMatchObject({ foodId: 'f-ca', name: 'Cá trắng', quantity: 230, per: { protein: 20 } });
    expect(component.meals()[0].items[0].id).toBeUndefined(); // món khác = dòng mới, server chụp lại thư viện
  });

  // @BR-f05b-thuc-don-chi-tieu-022
  it('leaves the quantity empty, focuses it and asks for a quantity when the swap cannot convert', async () => {
    const { rows, choose, typeQuantity, el, component } = await setup([meal('Bữa trưa', [item('f-uc', 200)])]);

    await choose(rows()[0], 'f-com');

    const input = rows()[0].querySelector<HTMLInputElement>('[data-testid="item-quantity"]')!;
    expect(input.value).toBe('');
    expect(document.activeElement).toBe(input);
    expect(el.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Nhập lượng cho món mới.');
    expect(component.meals()[0].items[0].quantity).toBeNull();

    await typeQuantity(rows()[0], '150');
    expect(component.meals()[0].items[0].quantity).toBe(150);
    expect(el.querySelector('[role="alert"]')).toBeNull();
  });

  it('accepts a decimal comma for counted units', async () => {
    const { rows, typeQuantity, component, t } = await setup([meal('Bữa sáng', [item('f-trung', 2)])]);

    await typeQuantity(rows()[0], '1,5');

    expect(component.meals()[0].items[0].quantity).toBe(1.5);
    expect(t('item-fat', rows()[0])).toBe('7,2'); // 4,8 × 1,5
  });

  // @BR-f05b-thuc-don-chi-tieu-008 @BR-f05b-thuc-don-chi-tieu-010
  it('offers only visible foods, same group first, but keeps the current item even if its food is hidden now', async () => {
    const { rows } = await setup([meal('Bữa trưa', [item('f-tom', 200), item('f-com', 100)])]);

    const tom = rows()[0].querySelector<HTMLSelectElement>('[data-testid="item-food"]')!;
    expect(tom.querySelector('option:checked')?.textContent?.trim()).toBe('Tôm');
    expect([...tom.querySelectorAll('optgroup')].map((g) => g.label)).toEqual(['Đạm', 'Tinh bột', 'Chất béo', 'Khác']);
    const com = rows()[1].querySelector<HTMLSelectElement>('[data-testid="item-food"]')!;
    expect(com.querySelector('optgroup')?.label).toBe('Tinh bột');
    expect([...com.querySelectorAll('option')].map((o) => o.textContent?.trim())).not.toContain('Tôm');
    expect([...com.querySelectorAll('option')].at(-1)?.textContent?.trim()).toBe('✕ Không chọn (xoá dòng này)');
  });

  it('removes an item when "✕ Không chọn" is chosen', async () => {
    const { rows, choose, component } = await setup([meal('Bữa trưa', [item('f-uc', 200), item('f-com', 100)])]);

    await choose(rows()[0], '__none');

    expect(component.meals()[0].items.map((i) => i.name)).toEqual(['Cơm trắng']);
  });

  it('"+ Đạm" adds the first visible Protein food with 100 gram; counted units start at 1', async () => {
    const { button, mealRow, component } = await setup([meal('Bữa trưa', [])]);

    button('+ Đạm', mealRow('Bữa trưa'))!.click();

    expect(component.meals()[0].items).toEqual([expect.objectContaining({ foodId: 'f-ca', quantity: 100, unit: 'Gram' })]);
    expect(button('+ Rau', mealRow('Bữa trưa'))!.disabled).toBe(true); // nhóm Rau không có thực phẩm hiện
  });

  // @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025
  it('highlights items that differ from the original menu and meals that lost an item', async () => {
    const original: MenuModel = {
      meals: [
        { id: 'om1', name: 'Bữa sáng', startTime: null, endTime: null, items: [item('f-trung', 2, { id: 'oi1' }), item('f-dau', 20, { id: 'oi2' })] },
        { id: 'om2', name: 'Bữa trưa', startTime: null, endTime: null, items: [item('f-uc', 200, { id: 'oi3' })] },
      ],
      totals: { kcal: 0, carb: 0, fat: 0, protein: 0 },
    };
    const { rows, mealRow } = await setup([
      meal('Bữa sáng', [item('f-trung', 2, { id: 'i1', originalItemId: 'oi1' })], { id: 'm1', originalMealId: 'om1' }),
      meal('Bữa trưa', [item('f-uc', 250, { id: 'i3', originalItemId: 'oi3' })], { id: 'm2', originalMealId: 'om2' }),
    ], original);

    expect(rows().map((r) => r.classList.contains('differs'))).toEqual([false, true]);
    expect(mealRow('Bữa sáng').textContent).toContain('Có món bị bỏ so với thực đơn gốc');
    expect(mealRow('Bữa trưa').textContent).not.toContain('Có món bị bỏ so với thực đơn gốc');
  });

  // @BR-f05b-thuc-don-chi-tieu-027
  it('disables "Về thực đơn gốc" without an original or when nothing differs, and restores the original when clicked', async () => {
    const none = await setup([meal('Bữa trưa', [item('f-uc', 200)])]);
    expect(none.button('Về thực đơn gốc')!.disabled).toBe(true);
    TestBed.resetTestingModule();

    const original: MenuModel = {
      meals: [{ id: 'om1', name: 'Bữa trưa', startTime: '12:00', endTime: '13:00', items: [item('f-uc', 200, { id: 'oi1' })] }],
      totals: { kcal: 240, carb: 0, fat: 5.2, protein: 46 },
    };
    const same = await setup([meal('Bữa trưa', [item('f-uc', 200, { id: 'i1', originalItemId: 'oi1' })],
      { id: 'm1', originalMealId: 'om1', startTime: '12:00', endTime: '13:00' })], original);
    expect(same.button('Về thực đơn gốc')!.disabled).toBe(true);
    TestBed.resetTestingModule();

    const changed = await setup([meal('Bữa trưa', [item('f-ca', 230, { id: 'i2', originalItemId: 'oi1' })],
      { id: 'm1', originalMealId: 'om1' }), meal('Bữa khuya', [])], original);
    changed.button('Về thực đơn gốc')!.click();
    await changed.render();
    expect(changed.component.meals()).toEqual(restoreOriginal(original));
    expect(changed.rows().some((r) => r.classList.contains('differs'))).toBe(false);
  });

  // @ADR-f05b-thuc-don-chi-tieu-006
  it('emits pinRequested from "Chốt làm thực đơn gốc", disabled while the menu is empty', async () => {
    const empty = await setup([]);
    expect(empty.button('Chốt làm thực đơn gốc')!.disabled).toBe(true);
    TestBed.resetTestingModule();

    const { button, component } = await setup([meal('Bữa trưa', [item('f-uc', 200)])]);
    const pinned = vi.fn();
    component.pinRequested.subscribe(pinned);
    button('Chốt làm thực đơn gốc')!.click();
    expect(pinned).toHaveBeenCalledTimes(1);
  });

  // @BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005 @BR-f05b-thuc-don-chi-tieu-006
  it('adds, renames, reorders and removes meals and items', async () => {
    const { el, button, render, component } = await setup([meal('Bữa sáng', [item('f-trung', 2), item('f-uc', 100)])]);
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);

    button('+ Thêm bữa')!.click();
    await render();
    expect(component.meals().map((m) => m.name)).toEqual(['Bữa sáng', 'Bữa 2']);

    const name = el.querySelector<HTMLInputElement>('input[aria-label="Tên bữa 2"]')!;
    name.value = 'Bữa trưa';
    name.dispatchEvent(new Event('input'));
    await render();
    el.querySelector<HTMLButtonElement>('button[aria-label="Đưa Bữa trưa lên"]')!.click();
    await render();
    expect(component.meals().map((m) => m.name)).toEqual(['Bữa trưa', 'Bữa sáng']);

    el.querySelector<HTMLButtonElement>('button[aria-label="Đưa Ức gà lên"]')!.click();
    await render();
    expect(component.meals()[1].items.map((i) => i.name)).toEqual(['Ức gà', 'Trứng gà']);

    el.querySelector<HTMLButtonElement>('button[aria-label="Xoá Bữa trưa"]')!.click();
    await render();
    expect(confirm).toHaveBeenCalledWith('Xoá Bữa trưa? Các món trong bữa cũng bị xoá.');
    expect(component.meals().map((m) => m.name)).toEqual(['Bữa sáng']);
    confirm.mockRestore();
  });

  // @BR-f05b-thuc-don-chi-tieu-003: chỉ có giờ bắt đầu là hợp lệ (OQ-08)
  it('stores an empty meal time as null', async () => {
    const { mealRow, render, component } = await setup([meal('Bữa trưa', [], { startTime: '12:00', endTime: '13:00' })]);

    const end = mealRow('Bữa trưa').querySelector<HTMLInputElement>('input[aria-label="Giờ kết thúc Bữa trưa"]')!;
    end.value = '';
    end.dispatchEvent(new Event('change'));
    await render();

    expect(component.meals()[0]).toMatchObject({ startTime: '12:00', endTime: null });
  });

  it('disables every control while disabled (học viên đã kết thúc / đang lưu)', async () => {
    const { el } = await setup([meal('Bữa trưa', [item('f-uc', 200)])], null, true);

    expect(el.querySelector('fieldset')!.disabled).toBe(true);
  });
});
```

> Số trong test KPI: Trứng gà 2 quả = 144 kcal / 0,8 C / 9,6 F / 12,6 P; Ức gà 200 g = 240 / 0 / 5,2 / 46; Cơm trắng 200 g = 260 / 57,4 / 0,6 / 5,4 (tránh số ,x5 để không phụ thuộc cách `formatMacro` xử lý sai số dấu phẩy động). Test "differs" dùng `diffMenu` thật của Task 4 (món `oi2` bị bỏ → bữa sáng đánh dấu; Ức gà 250 ≠ 200 → món đánh dấu).

- [ ] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — `Failed to resolve import "./menu-editor.component"`.

- [ ] **Step 7: Viết `menu-editor.component.{ts,html,scss}`**

`frontend/projects/admin/src/app/plans/menu-editor.component.ts`:
```ts
import {
  ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, model, output, signal,
} from '@angular/core';
import { FOOD_GROUPS, FoodListItem, groupLabel, unitLabel } from '../foods/food.models';
import { swapQuantity } from './food-swap';
import { diffMenu, restoreOriginal } from './menu-diff';
import { dayTotals, formatMacro, itemAmounts, mealTotals } from './nutrition-math';
import { FoodGroupCode, Macro, MealItemModel, MealModel, MenuModel } from './plan.models';

/** Lựa chọn cuối select thực phẩm (prototype: "✕ Không chọn (xoá dòng này)"). */
export const NO_FOOD = '__none';
export const NEED_QUANTITY = 'Nhập lượng cho món mới.';

/** Nút "Thêm món:" của prototype — 5 nhóm có macro chính, theo thứ tự prototype. */
const ADD_GROUPS: readonly FoodGroupCode[] = ['Protein', 'Carb', 'Fat', 'Fruit', 'Vegetable'];
const QUANTITY = /^\d+(?:[.,]\d*)?$/;

const perOf = (f: FoodListItem): Macro | null =>
  f.kcal === null ? null : { kcal: f.kcal, carb: f.carb ?? 0, fat: f.fat ?? 0, protein: f.protein ?? 0 };

/** "150" / "1,5" / "1," (đang gõ) → số; chữ khác → null (ô để trống, server chặn khi lưu — BR-011, 012). */
function parseQuantity(text: string): number | null {
  const t = text.trim();
  return QUANTITY.test(t) ? Number(t.replace(',', '.')) : null;
}

/** Tab "Dinh dưỡng" — thực đơn theo bữa (prototype AdSoanGiaoAn nhánh isDD; phần suy ra theo tech-design §3 UI, OQ-21). */
@Component({
  selector: 'app-menu-editor',
  templateUrl: './menu-editor.component.html',
  styleUrl: './menu-editor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MenuEditorComponent {
  readonly meals = model.required<MealModel[]>();
  readonly original = input<MenuModel | null>(null);
  readonly foods = input.required<FoodListItem[]>();
  readonly disabled = input(false);
  /** @ADR-f05b-thuc-don-chi-tieu-006: phase-editor chép thực đơn thành bản gốc, gửi `pinOriginalMenu: true` khi Lưu nháp. */
  readonly pinRequested = output<void>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  protected readonly addGroups = ADD_GROUPS;
  protected readonly noFood = NO_FOOD;
  protected readonly needQuantityText = NEED_QUANTITY;
  protected readonly groupLabel = groupLabel;
  protected readonly unitLabel = unitLabel;
  protected readonly format = formatMacro;
  protected readonly amounts = itemAmounts;
  protected readonly mealTotals = mealTotals;
  /** Dòng vừa đổi món mà lượng không tự tính được (BR-022). */
  protected readonly needQuantity = signal<{ meal: number; item: number } | null>(null);

  // @BR-f05b-thuc-don-chi-tieu-017: KPI = tổng ngày; @BR-f05b-thuc-don-chi-tieu-018: chỉ làm tròn khi trình bày
  protected readonly kpis = computed(() => {
    const t = dayTotals(this.meals());
    return [
      { key: 'carb', label: 'Carb', value: formatMacro(t.carb), unit: 'g' },
      { key: 'fat', label: 'Fat', value: formatMacro(t.fat), unit: 'g' },
      { key: 'protein', label: 'Protein', value: formatMacro(t.protein), unit: 'g' },
      { key: 'kcal', label: 'Calo', value: formatMacro(t.kcal), unit: 'kcal' },
    ];
  });
  protected readonly dayTotal = computed(() => dayTotals(this.meals()));

  // @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025 @BR-f05b-thuc-don-chi-tieu-026 (@ADR-f05b-thuc-don-chi-tieu-007)
  protected readonly diff = computed(() => diffMenu(this.meals(), this.original()));
  // @BR-f05b-thuc-don-chi-tieu-027: tắt khi chưa có gốc hoặc đang giống hệt gốc (tính cả bữa bị xoá — OQ-22)
  protected readonly canRestore = computed(() => this.original() !== null && !this.diff().identical);

  // @BR-f05b-thuc-don-chi-tieu-008: chỉ thực phẩm đang không ẩn được thêm/đổi sang
  private readonly visible = computed(() => {
    const byGroup = new Map<FoodGroupCode, FoodListItem[]>();
    for (const f of this.foods()) {
      if (f.isHidden) continue;
      byGroup.set(f.group, [...(byGroup.get(f.group) ?? []), f]);
    }
    return byGroup;
  });
  private readonly foodById = computed(() => new Map(this.foods().map((f) => [f.id, f])));

  /** Optgroup cùng nhóm với món trước, rồi các nhóm khác (BR-022 cho đổi khác nhóm); món hiện tại luôn có (BR-010). */
  protected optionGroups(item: MealItemModel): { label: string; options: { id: string; name: string }[] }[] {
    const visible = this.visible();
    const order = [item.group, ...FOOD_GROUPS.map((g) => g.value).filter((g) => g !== item.group)];
    const groups = order.map((g) => ({ label: groupLabel(g), options: (visible.get(g) ?? []).map((f) => ({ id: f.id, name: f.name })) }));
    if (!groups[0].options.some((o) => o.id === item.foodId)) groups[0].options.unshift({ id: item.foodId, name: item.name });
    return groups.filter((g) => g.options.length > 0);
  }

  protected firstOf(group: FoodGroupCode): FoodListItem | undefined {
    return this.visible().get(group)?.[0];
  }

  protected showQuantity(q: number | null): string {
    return q === null ? '' : `${q}`.replace('.', ',');
  }

  /** "món thêm" (prototype): đã có bản gốc mà món không nối với món gốc nào. */
  protected tag(item: MealItemModel): string {
    return groupLabel(item.group) + (this.original() && !item.originalItemId ? ', món thêm' : '');
  }

  protected pin(): void {
    this.pinRequested.emit();
  }

  // @BR-f05b-thuc-don-chi-tieu-027
  protected restore(): void {
    const original = this.original();
    if (!original) return;
    this.meals.set(restoreOriginal(original));
    this.needQuantity.set(null);
  }

  // @BR-f05b-thuc-don-chi-tieu-001: một thực đơn chung; bữa mới chưa có giờ ăn, chưa có món (BR-007)
  protected addMeal(): void {
    this.edit((meals) => {
      meals.push({ name: `Bữa ${meals.length + 1}`, startTime: null, endTime: null, items: [] });
    });
  }

  protected renameMeal(m: number, name: string): void {
    this.edit((meals) => {
      meals[m].name = name;
    });
  }

  // @BR-f05b-thuc-don-chi-tieu-003: ô trống → null; chỉ có giờ kết thúc và thứ tự do server kiểm (BR-003, 004)
  protected setTime(m: number, field: 'startTime' | 'endTime', value: string): void {
    this.edit((meals) => {
      meals[m][field] = value || null;
    });
  }

  // @BR-f05b-thuc-don-chi-tieu-005
  protected moveMeal(m: number, delta: number): void {
    this.edit((meals) => {
      const target = m + delta;
      if (target < 0 || target >= meals.length) return;
      [meals[m], meals[target]] = [meals[target], meals[m]];
    });
  }

  protected removeMeal(m: number): void {
    const name = this.meals()[m].name;
    if (!window.confirm(`Xoá ${name}? Các món trong bữa cũng bị xoá.`)) return;
    this.edit((meals) => {
      meals.splice(m, 1);
    });
    this.needQuantity.set(null);
  }

  // @BR-f05b-thuc-don-chi-tieu-009: cùng thực phẩm được thêm nhiều lần; gram bắt đầu 100, đơn vị đếm bắt đầu 1 (prototype)
  protected addItem(m: number, group: FoodGroupCode): void {
    const f = this.firstOf(group);
    if (!f) return;
    this.edit((meals) => {
      meals[m].items.push({ foodId: f.id, name: f.name, group: f.group, unit: f.unit, per: perOf(f), quantity: f.unit === 'Gram' ? 100 : 1 });
    });
  }

  // @BR-f05b-thuc-don-chi-tieu-006
  protected moveItem(m: number, i: number, delta: number): void {
    this.edit((meals) => {
      const items = meals[m].items;
      const target = i + delta;
      if (target < 0 || target >= items.length) return;
      [items[i], items[target]] = [items[target], items[i]];
    });
  }

  protected removeItem(m: number, i: number): void {
    this.edit((meals) => {
      meals[m].items.splice(i, 1);
    });
    this.needQuantity.set(null);
  }

  protected setQuantity(m: number, i: number, text: string): void {
    const quantity = parseQuantity(text);
    this.edit((meals) => {
      meals[m].items[i].quantity = quantity;
    });
    const need = this.needQuantity();
    if (quantity !== null && need?.meal === m && need.item === i) this.needQuantity.set(null);
  }

  /**
   * @BR-f05b-thuc-don-chi-tieu-019 @BR-f05b-thuc-don-chi-tieu-020 @BR-f05b-thuc-don-chi-tieu-021 @BR-f05b-thuc-don-chi-tieu-022
   * Đổi món: dòng mới (bỏ `id` → server chụp lại thư viện, BR-010), giữ `originalItemId` để so gốc (ADR-008);
   * lượng tự tính hoặc để trống + focus + "Nhập lượng cho món mới.".
   */
  protected swap(m: number, i: number, foodId: string): void {
    if (foodId === NO_FOOD) {
      this.removeItem(m, i);
      return;
    }
    const f = this.foodById().get(foodId);
    const old = this.meals()[m].items[i];
    if (!f || f.id === old.foodId) return;
    const per = perOf(f);
    const quantity = old.quantity === null ? null : swapQuantity(old, old.quantity, { group: f.group, unit: f.unit, per });
    this.edit((meals) => {
      meals[m].items[i] = {
        originalItemId: old.originalItemId ?? null, foodId: f.id, name: f.name, group: f.group, unit: f.unit, per, quantity,
      };
    });
    if (quantity !== null) {
      this.needQuantity.set(null);
      return;
    }
    this.needQuantity.set({ meal: m, item: i });
    afterNextRender(() => {
      this.host.nativeElement.querySelector<HTMLInputElement>(`input[data-meal="${m}"][data-item="${i}"]`)?.focus();
    }, { injector: this.injector });
  }

  private edit(fn: (meals: MealModel[]) => void): void {
    const meals = structuredClone(this.meals());
    fn(meals);
    this.meals.set(meals);
  }
}
```

`frontend/projects/admin/src/app/plans/menu-editor.component.html` (giá trị nguyên văn prototype nhánh `isDD`; `data-testid` là hợp đồng với e2e):
```html
<section class="card" aria-labelledby="h-td"><fieldset class="edit-area" [disabled]="disabled()">
  <div class="card-head">
    <h2 id="h-td">Thực đơn theo bữa</h2>
    <div class="head-actions">
      <button type="button" class="pill" [disabled]="meals().length === 0" (click)="pin()">Chốt làm thực đơn gốc</button>
      <button type="button" class="pill" [disabled]="!canRestore()" (click)="restore()">Về thực đơn gốc</button>
    </div>
  </div>
  <p class="lead">Đổi món thì lượng tự tính lại để giữ đúng lượng đạm, tinh bột hoặc chất béo như món cũ. Dòng tô hồng là món đã đổi hoặc món thêm.</p>
  <dl class="kpis">
    @for (k of kpis(); track k.key) {
      <div class="kpi">
        <dt>{{ k.label }}</dt>
        <dd class="kpi-value" [attr.data-testid]="'menu-kpi-' + k.key">{{ k.value }}</dd>
        <dd class="kpi-unit">{{ k.unit }}</dd>
      </div>
    }
  </dl>
  <div class="table-wrap">
    <table>
      <thead>
        <tr>
          <th scope="col">Lượng</th><th scope="col">Thực phẩm</th><th scope="col" class="num">Carb</th><th scope="col" class="num">Fat</th>
          <th scope="col" class="num">Pro</th><th scope="col" class="num">Calo</th><th scope="col"><span class="sr-only">Thao tác</span></th>
        </tr>
      </thead>
      @for (meal of meals(); track $index; let m = $index, firstMeal = $first, lastMeal = $last) {
        @let t = mealTotals(meal);
        <tbody data-testid="meal-row" [attr.data-meal-name]="meal.name">
          <tr>
            <th colspan="7" scope="colgroup" class="meal-head" [class.lost]="diff().mealDiffers[m]">
              <div class="meal-line">
                <input class="meal-name" maxlength="100" [value]="meal.name" [attr.aria-label]="'Tên bữa ' + (m + 1)"
                       (input)="renameMeal(m, $any($event.target).value)">
                <span class="times">Giờ ăn
                  <input type="time" class="time" [value]="meal.startTime ?? ''" [attr.aria-label]="'Giờ bắt đầu ' + meal.name"
                         (change)="setTime(m, 'startTime', $any($event.target).value)">
                  –
                  <input type="time" class="time" [value]="meal.endTime ?? ''" [attr.aria-label]="'Giờ kết thúc ' + meal.name"
                         (change)="setTime(m, 'endTime', $any($event.target).value)">
                </span>
                <span class="meal-kcal">{{ t.kcal ? format(t.kcal) + ' kcal' : '' }}</span>
                <span class="ops">
                  <button type="button" class="op" title="Lên" [attr.aria-label]="'Đưa ' + meal.name + ' lên'" [disabled]="firstMeal" (click)="moveMeal(m, -1)">↑</button>
                  <button type="button" class="op" title="Xuống" [attr.aria-label]="'Đưa ' + meal.name + ' xuống'" [disabled]="lastMeal" (click)="moveMeal(m, 1)">↓</button>
                  <button type="button" class="op del" title="Xoá bữa" [attr.aria-label]="'Xoá ' + meal.name" (click)="removeMeal(m)">✕</button>
                </span>
              </div>
              @if (diff().mealDiffers[m]) {
                <div class="lost-note">Có món bị bỏ so với thực đơn gốc</div>
              }
            </th>
          </tr>
          @for (item of meal.items; track $index; let i = $index, first = $first, last = $last) {
            @let a = amounts(item);
            @let shown = item.per !== null && item.quantity !== null;
            <tr data-testid="item-row" [attr.data-food-name]="item.name" [class.differs]="diff().itemDiffers[m]?.[i]">
              <td class="qty">
                <input data-testid="item-quantity" class="cell q" inputmode="decimal" [value]="showQuantity(item.quantity)"
                       [attr.data-meal]="m" [attr.data-item]="i" [attr.aria-label]="'Lượng ' + item.name"
                       (input)="setQuantity(m, i, $any($event.target).value)">
                <span class="unit">{{ unitLabel(item.unit) }}</span>
                @if (needQuantity()?.meal === m && needQuantity()?.item === i) {
                  <div class="need" role="alert">{{ needQuantityText }}</div>
                }
              </td>
              <td>
                <select data-testid="item-food" class="cell food" [attr.aria-label]="'Chọn món thay ' + item.name"
                        (change)="swap(m, i, $any($event.target).value)">
                  @for (g of optionGroups(item); track g.label) {
                    <optgroup [label]="g.label">
                      @for (o of g.options; track o.id) {
                        <option [value]="o.id" [selected]="o.id === item.foodId">{{ o.name }}</option>
                      }
                    </optgroup>
                  }
                  <option [value]="noFood">✕ Không chọn (xoá dòng này)</option>
                </select>
                <div class="tag">{{ tag(item) }}</div>
              </td>
              <td class="num" data-testid="item-carb">{{ shown ? format(a.carb) : '' }}</td>
              <td class="num" data-testid="item-fat">{{ shown ? format(a.fat) : '' }}</td>
              <td class="num" data-testid="item-protein">{{ shown ? format(a.protein) : '' }}</td>
              <td class="num strong" data-testid="item-kcal">{{ shown ? format(a.kcal) : '' }}</td>
              <td class="ops">
                <button type="button" class="op" title="Lên" [attr.aria-label]="'Đưa ' + item.name + ' lên'" [disabled]="first" (click)="moveItem(m, i, -1)">↑</button>
                <button type="button" class="op" title="Xuống" [attr.aria-label]="'Đưa ' + item.name + ' xuống'" [disabled]="last" (click)="moveItem(m, i, 1)">↓</button>
                <button type="button" class="op del" title="Xoá món" [attr.aria-label]="'Xoá ' + item.name" (click)="removeItem(m, i)">✕</button>
              </td>
            </tr>
          }
          <tr class="subtotal">
            <td colspan="2">Tổng {{ meal.name }}</td>
            <td class="num" data-testid="meal-total-carb">{{ format(t.carb) }}</td>
            <td class="num" data-testid="meal-total-fat">{{ format(t.fat) }}</td>
            <td class="num" data-testid="meal-total-protein">{{ format(t.protein) }}</td>
            <td class="num" data-testid="meal-total-kcal">{{ format(t.kcal) }}</td>
            <td></td>
          </tr>
          <tr>
            <td colspan="7">
              <div class="adds">
                <span class="adds-label">Thêm món:</span>
                @for (g of addGroups; track g) {
                  <button type="button" class="pill" [disabled]="!firstOf(g)" (click)="addItem(m, g)">+ {{ groupLabel(g) }}</button>
                }
              </div>
            </td>
          </tr>
        </tbody>
      }
      <tfoot>
        <tr>
          <td colspan="2" class="foot-label">Tổng</td>
          <td class="num foot">{{ format(dayTotal().carb) }}</td>
          <td class="num foot">{{ format(dayTotal().fat) }}</td>
          <td class="num foot">{{ format(dayTotal().protein) }}</td>
          <td class="num foot">{{ format(dayTotal().kcal) }}</td>
          <td class="foot"></td>
        </tr>
      </tfoot>
    </table>
  </div>
  @if (meals().length === 0) {
    <p class="empty">Thực đơn chưa có bữa. Bấm Thêm bữa để bắt đầu.</p>
  }
  <div class="add-row">
    <button type="button" class="add" (click)="addMeal()">+ Thêm bữa</button>
  </div>
</fieldset></section>
```

`frontend/projects/admin/src/app/plans/menu-editor.component.scss`:
```scss
// Giá trị nguyên văn prototype AdSoanGiaoAn nhánh isDD; phần suy ra (↑↓✕, + Thêm bữa, hàng Tổng bữa, bữa có món bị bỏ) theo tech-design §3 UI.
:host { display: block; }
.card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 20px; }
.edit-area { border: 0; padding: 0; margin: 0; min-width: 0; display: flex; flex-direction: column; gap: 16px; }
.card-head { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 10px; }
h2 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 28px; }
.head-actions { display: flex; flex-wrap: wrap; gap: 8px; }
.pill { height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
  font: inherit; font-size: 13px; font-weight: 600; cursor: pointer; }
.pill:disabled { opacity: .6; cursor: default; }
.lead { margin: 0; font-size: 14px; color: var(--ink2); }
.kpis { margin: 0; display: grid; grid-template-columns: repeat(auto-fit, minmax(140px, 1fr)); gap: 10px; }
.kpi { background: var(--bg); border-radius: 12px; padding: 12px 14px; }
.kpi dt { font-size: 13px; color: var(--muted); }
.kpi-value { margin: 2px 0 0; font-family: var(--font-head); font-weight: 800; font-size: 30px; line-height: 1.1; color: var(--navInk);
  font-variant-numeric: tabular-nums; }
.kpi-unit { margin: 0; font-size: 12px; color: var(--muted); }
.table-wrap { position: relative; overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; }
table { width: 100%; min-width: 760px; border-collapse: collapse; font-size: 14px; }
thead th { padding: 10px 8px; font-weight: 500; font-size: 13px; color: var(--muted); text-align: left; border-bottom: 1px solid var(--line);
  white-space: nowrap; }
thead th.num { text-align: right; }
td { padding: 8px; border-bottom: 1px solid var(--rowLine); vertical-align: middle; }
td.num { text-align: right; font-variant-numeric: tabular-nums; white-space: nowrap; }
td.strong { font-weight: 600; }
.meal-head { padding: 12px 8px; background: var(--bg); text-align: left; border-bottom: 1px solid var(--line); }
.meal-head.lost { background: var(--soft); }
.meal-line { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; }
.meal-name { height: 34px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 8px;
  font: inherit; font-size: 16px; font-weight: 700; min-width: 140px; }
.times { display: inline-flex; align-items: center; gap: 6px; font-weight: 500; color: var(--ink2); }
.time { height: 34px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 8px;
  font: inherit; font-size: 14px; }
.meal-kcal { font-weight: 600; color: var(--muted); }
.lost-note { margin-top: 4px; font-size: 12px; font-weight: 500; color: var(--navInk); }
tr.differs > td { background: var(--soft); }
.qty { white-space: nowrap; }
.cell { height: 38px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 8px;
  font: inherit; font-size: 14px; }
.cell.q { width: 64px; text-align: right; box-sizing: border-box; }
.cell.food { width: 100%; min-width: 240px; max-width: 360px; }
.unit { font-size: 13px; color: var(--muted); }
.need { margin-top: 3px; font-size: 12px; font-weight: 600; color: var(--alert); white-space: normal; }
.tag { font-size: 12px; color: var(--muted); margin-top: 3px; }
.subtotal td { font-weight: 600; }
.adds { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; }
.adds-label { font-size: 13px; color: var(--muted); }
.foot-label { padding: 12px 8px; font-weight: 700; border-bottom: 0; }
.foot { font-weight: 700; border-bottom: 0; }
.ops { white-space: nowrap; display: inline-flex; gap: 4px; }
td.ops { display: table-cell; }
.op { width: 32px; height: 32px; border-radius: 8px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
  cursor: pointer; font: inherit; font-weight: 700; }
td.ops .op + .op { margin-left: 4px; }
.op.del { color: var(--alert); }
.op:disabled { cursor: default; }
.sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
.empty { margin: 0; font-size: 14px; color: var(--muted); }
.add-row { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
.add { height: 44px; padding: 0 18px; border-radius: 999px; border: 1px dashed var(--dashed); background: var(--surface); color: var(--primary);
  font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
```

> `structuredClone` có sẵn ở Node ≥ 17 (Vitest/jsdom) và mọi trình duyệt mục tiêu. `swapQuantity(old, …)` nhận `MealItemModel` vì nó thoả `SwapFood` (`group`, `unit`, `per`).

- [ ] **Step 8: Chạy — kỳ vọng PASS (menu-editor)**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: PASS — `MenuEditorComponent` 15 test xanh; `food-swap` 25 test; spec cũ xanh.

- [ ] **Step 9: Viết spec `supplements-editor.component.spec.ts`**

`frontend/projects/admin/src/app/plans/supplements-editor.component.spec.ts`:
```ts
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { SupplementModel } from './plan.models';
import { SupplementsEditorComponent } from './supplements-editor.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const supp = (name: string, group: SupplementModel['group'], dose: string | null = null, timing: string | null = null): SupplementModel =>
  ({ name, dose, group, timing });

describe('SupplementsEditorComponent', () => {
  async function setup(list: SupplementModel[], disabled = false) {
    const fixture = TestBed.createComponent(SupplementsEditorComponent);
    fixture.componentRef.setInput('supplements', list);
    fixture.componentRef.setInput('disabled', disabled);
    fixture.detectChanges();
    await settle();
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      fixture.detectChanges();
      await settle();
      fixture.detectChanges();
    };
    const type = async (label: string, value: string) => {
      const input = el.querySelector<HTMLInputElement>(`input[aria-label="${label}"]`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      await render();
    };
    const click = async (label: string) => {
      el.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!.click();
      await render();
    };
    return { fixture, el, component: fixture.componentInstance, render, type, click };
  }

  // @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033
  it('shows the four groups in order with their schedule label', async () => {
    const { el } = await setup([]);

    expect(el.querySelector('h2')?.textContent?.trim()).toBe('Thực phẩm bổ sung');
    expect([...el.querySelectorAll('h3')].map((h) => h.textContent?.trim())).toEqual(['Pre-workout', 'Post-workout', 'Vitamin', 'Vi chất']);
    expect([...el.querySelectorAll('.schedule')].map((s) => s.textContent?.trim())).toEqual(['Chỉ ngày tập', 'Chỉ ngày tập', 'Hằng ngày', 'Hằng ngày']);
  });

  // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-031
  it('adds a row to a group and edits name, dose and timing (empty dose/timing → null)', async () => {
    const { click, type, component } = await setup([]);

    await click('Thêm thực phẩm bổ sung Vitamin');
    await type('Tên Vitamin 1', 'Vitamin D3 & K2');
    await type('Liều dùng Vitamin 1', '1 pill');
    await type('Thời điểm Vitamin 1', '');

    expect(component.supplements()).toEqual([{ name: 'Vitamin D3 & K2', dose: '1 pill', group: 'Vitamin', timing: null }]);
  });

  // @BR-f05b-thuc-don-chi-tieu-034: gửi lên = các nhóm nối theo thứ tự, giữ thứ tự trong nhóm
  it('keeps the list ordered by group, then by the coach order inside each group', async () => {
    const { click, component } = await setup([
      supp('Vitamin C', 'Vitamin', '1000mg'), supp('Creatine', 'PreWorkout', '5 gram'), supp('Vitamin D3 & K2', 'Vitamin'),
      supp('Glutamine', 'PostWorkout'),
    ]);

    await click('Đưa Vitamin D3 & K2 lên');

    expect(component.supplements().map((s) => s.name)).toEqual(['Creatine', 'Glutamine', 'Vitamin D3 & K2', 'Vitamin C']);
    await click('Xoá Glutamine');
    expect(component.supplements().map((s) => s.name)).toEqual(['Creatine', 'Vitamin D3 & K2', 'Vitamin C']);
  });

  it('shows "Chưa có." in an empty group and disables everything while disabled', async () => {
    const { el } = await setup([supp('Creatine', 'PreWorkout')], true);

    expect([...el.querySelectorAll('.none')].map((n) => n.textContent?.trim())).toEqual(['Chưa có.', 'Chưa có.', 'Chưa có.']);
    expect(el.querySelector('fieldset')!.disabled).toBe(true);
  });
});
```

- [ ] **Step 10: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — `Failed to resolve import "./supplements-editor.component"`.

- [ ] **Step 11: Viết `supplements-editor.component.{ts,html,scss}`**

`frontend/projects/admin/src/app/plans/supplements-editor.component.ts`:
```ts
import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { SUPPLEMENT_GROUPS, SupplementGroupCode, SupplementModel } from './plan.models';

type TextField = 'name' | 'dose' | 'timing';

/** @BR-f05b-thuc-don-chi-tieu-034: nối các nhóm theo thứ tự SUPPLEMENT_GROUPS, giữ thứ tự coach sắp trong nhóm. */
function ordered(list: SupplementModel[]): SupplementModel[] {
  return SUPPLEMENT_GROUPS.flatMap((g) => list.filter((s) => s.group === g.code));
}

/** Section "Thực phẩm bổ sung" của tab Dinh dưỡng — suy ra (OQ-21), khung nhóm theo `__CLIENT__.suppGroups` (HvDinhDuong). */
@Component({
  selector: 'app-supplements-editor',
  templateUrl: './supplements-editor.component.html',
  styleUrl: './supplements-editor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SupplementsEditorComponent {
  readonly supplements = model.required<SupplementModel[]>();
  readonly disabled = input(false);

  // @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033
  protected readonly groups = computed(() =>
    SUPPLEMENT_GROUPS.map((g) => ({ ...g, rows: this.supplements().filter((s) => s.group === g.code) })));

  protected add(group: SupplementGroupCode): void {
    this.edit(group, (rows) => rows.push({ name: '', dose: null, group, timing: null }));
  }

  // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-031: độ dài do maxlength + server kiểm
  protected set(group: SupplementGroupCode, row: number, field: TextField, value: string): void {
    this.edit(group, (rows) => {
      rows[row] = field === 'name' ? { ...rows[row], name: value } : { ...rows[row], [field]: value.trim() ? value : null };
    });
  }

  protected move(group: SupplementGroupCode, row: number, delta: number): void {
    this.edit(group, (rows) => {
      const target = row + delta;
      if (target < 0 || target >= rows.length) return;
      [rows[row], rows[target]] = [rows[target], rows[row]];
    });
  }

  protected remove(group: SupplementGroupCode, row: number): void {
    this.edit(group, (rows) => rows.splice(row, 1));
  }

  private edit(group: SupplementGroupCode, fn: (rows: SupplementModel[]) => void): void {
    const list = ordered(this.supplements());
    const rows = list.filter((s) => s.group === group);
    fn(rows);
    this.supplements.set(SUPPLEMENT_GROUPS.flatMap((g) => (g.code === group ? rows : list.filter((s) => s.group === g.code))));
  }
}
```

`frontend/projects/admin/src/app/plans/supplements-editor.component.html`:
```html
<section class="card" aria-labelledby="h-tpbs"><fieldset class="edit-area" [disabled]="disabled()">
  <h2 id="h-tpbs">Thực phẩm bổ sung</h2>
  @for (g of groups(); track g.code) {
    <section class="group" [attr.aria-label]="g.label">
      <div class="group-head">
        <h3>{{ g.label }}</h3>
        <span class="schedule">{{ g.scheduleLabel }}</span>
      </div>
      @for (s of g.rows; track $index; let i = $index, first = $first, last = $last) {
        <div class="row">
          <input class="cell" maxlength="100" placeholder="Tên" [value]="s.name" [attr.aria-label]="'Tên ' + g.label + ' ' + (i + 1)"
                 (input)="set(g.code, i, 'name', $any($event.target).value)">
          <input class="cell" maxlength="100" placeholder="Liều dùng" [value]="s.dose ?? ''" [attr.aria-label]="'Liều dùng ' + g.label + ' ' + (i + 1)"
                 (input)="set(g.code, i, 'dose', $any($event.target).value)">
          <input class="cell" maxlength="100" placeholder="Thời điểm" [value]="s.timing ?? ''" [attr.aria-label]="'Thời điểm ' + g.label + ' ' + (i + 1)"
                 (input)="set(g.code, i, 'timing', $any($event.target).value)">
          <span class="ops">
            <button type="button" class="op" title="Lên" [attr.aria-label]="'Đưa ' + (s.name || 'dòng ' + (i + 1)) + ' lên'" [disabled]="first" (click)="move(g.code, i, -1)">↑</button>
            <button type="button" class="op" title="Xuống" [attr.aria-label]="'Đưa ' + (s.name || 'dòng ' + (i + 1)) + ' xuống'" [disabled]="last" (click)="move(g.code, i, 1)">↓</button>
            <button type="button" class="op del" title="Xoá" [attr.aria-label]="'Xoá ' + (s.name || 'dòng ' + (i + 1))" (click)="remove(g.code, i)">✕</button>
          </span>
        </div>
      } @empty {
        <p class="none">Chưa có.</p>
      }
      <div><button type="button" class="pill" [attr.aria-label]="'Thêm thực phẩm bổ sung ' + g.label" (click)="add(g.code)">+ Thêm</button></div>
    </section>
  }
</fieldset></section>
```

`frontend/projects/admin/src/app/plans/supplements-editor.component.scss`:
```scss
// Suy ra (OQ-21): card + H2 như "Thực đơn theo bữa"; tiêu đề nhóm + nhãn ngày áp dụng theo HvDinhDuong (h3 17px/700, pill --soft/--navInk).
:host { display: block; }
.card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 20px; }
.edit-area { border: 0; padding: 0; margin: 0; min-width: 0; display: flex; flex-direction: column; gap: 16px; }
h2 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 28px; }
.group { display: flex; flex-direction: column; gap: 8px; padding: 16px 18px; border: 1px solid var(--line); border-radius: 12px; }
.group-head { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 8px; }
h3 { margin: 0; font-size: 17px; font-weight: 700; }
.schedule { display: inline-flex; align-items: center; border-radius: 999px; padding: 4px 10px; font-size: 12px; font-weight: 600;
  background: var(--soft); color: var(--navInk); }
.row { display: grid; grid-template-columns: minmax(0, 1.4fr) minmax(0, 1fr) minmax(0, 1fr) auto; gap: 8px; align-items: center; }
.cell { height: 38px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 8px;
  font: inherit; font-size: 14px; box-sizing: border-box; width: 100%; min-width: 0; }
.ops { white-space: nowrap; }
.op { width: 32px; height: 32px; border-radius: 8px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
  cursor: pointer; font: inherit; font-weight: 700; }
.op + .op { margin-left: 4px; }
.op.del { color: var(--alert); }
.op:disabled { cursor: default; }
.none { margin: 0; font-size: 13px; color: var(--muted); }
.pill { height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
  font: inherit; font-size: 13px; font-weight: 600; cursor: pointer; }
@media (max-width: 879.98px) {
  .row { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
  .row > .cell:first-child { grid-column: 1 / -1; }
}
```

- [ ] **Step 12: Chạy — kỳ vọng PASS (supplements-editor)**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: PASS — `SupplementsEditorComponent` 4 test, `MenuEditorComponent` 15, `food-swap` 25; spec cũ xanh.

- [ ] **Step 13: Kiểu body PUT + spec `plans.api.spec.ts`**

`frontend/projects/admin/src/app/plans/plan.models.ts` — thay trọn `interface SavePhaseBody` (Task 4/5/6 có thể đã thêm vài trường tuỳ chọn; bản dưới là bản cuối, gồm đủ 5 trường F05b) và thêm 3 kiểu body ngay trên nó:
```ts
/** PUT — một món: không `id` = món mới (server chụp lại thư viện, BR-010); `originalItemId` nối với món gốc (ADR-008). */
export interface MealItemBody {
  id: string | null;
  originalItemId: string | null;
  foodId: string;
  quantity: number;
}

/** PUT — một bữa; giờ "HH:mm" hoặc null (BR-003). */
export interface MealBody {
  id: string | null;
  originalMealId: string | null;
  name: string;
  startTime: string | null;
  endTime: string | null;
  items: MealItemBody[];
}

/** PUT — thực phẩm bổ sung; server suy ra `schedule` (ADR-f05b-thuc-don-chi-tieu-011). */
export type SupplementBody = Omit<SupplementModel, 'schedule'>;

/** Body PUT /api/admin/phases/{id}: F05a + phần F05b (null/thiếu = giữ nguyên). */
export interface SavePhaseBody extends PhaseInfoBody {
  sessions: SessionBody[];
  version: string;
  meals?: MealBody[];
  pinOriginalMenu?: boolean;
  supplements?: SupplementBody[];
  targets?: TargetsModel;
  checkInMetrics?: CheckInMetricCode[];
}
```

`frontend/projects/admin/src/app/plans/plans.api.spec.ts` — thêm test cuối `describe('PlansApi')`:
```ts
  it('sends the F05b parts of the phase body unchanged', () => {
    const { api, http } = setup();
    const body = {
      name: 'PPL', startDate: '2026-11-30', weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null, sessions: [], version: 'v1',
      meals: [{ id: null, originalMealId: null, name: 'Bữa trưa', startTime: '12:00', endTime: '13:00',
        items: [{ id: null, originalItemId: null, foodId: 'f-uc', quantity: 200 }] }],
      pinOriginalMenu: true,
      supplements: [{ name: 'Creatine', dose: '5 gram', group: 'PreWorkout' as const, timing: null }],
    };

    api.savePhase('p1', body).subscribe();

    expect(http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1' }).request.body).toEqual(body);
    http.verify();
  });
```

- [ ] **Step 14: Viết spec tab "Dinh dưỡng" trong `phase-editor.component.spec.ts`**

`frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts`:

1. Import (đầu file) — thêm:
```ts
import { FoodListItem } from '../foods/food.models';
import { MealModel, MenuModel } from './plan.models';
```
(gộp `MealModel, MenuModel` vào dòng `import { PhaseDetail, SessionExercise } from './plan.models';` hiện có).

2. Thêm hằng sau `CATEGORIES`:
```ts
const FOODS: FoodListItem[] = [
  { id: 'f-ca', name: 'Cá trắng', group: 'Protein', unit: 'Gram', kcal: 90, carb: 0, fat: 1, protein: 20, isHidden: false },
  { id: 'f-uc', name: 'Ức gà', group: 'Protein', unit: 'Gram', kcal: 120, carb: 0, fat: 2.6, protein: 23, isHidden: false },
];
const ZERO = { kcal: 0, carb: 0, fat: 0, protein: 0 };
const lunch = (quantity = 200): MealModel => ({
  id: 'm1', originalMealId: null, name: 'Bữa trưa', startTime: '12:00:00', endTime: '13:00:00',
  items: [{ id: 'i1', originalItemId: null, foodId: 'f-uc', name: 'Ức gà', group: 'Protein', unit: 'Gram', quantity,
    per: { kcal: 120, carb: 0, fat: 2.6, protein: 23 } }],
});
const menu = (meals: MealModel[]): MenuModel => ({ meals, totals: ZERO });
```

3. Trong `setup()`, sau dòng `http.expectOne('/api/admin/exercise-categories').flush(CATEGORIES);` thêm:
```ts
    http.expectOne((r) => r.url === '/api/admin/foods').flush(FOODS);
```

4. Test đầu tiên ('shows the header, the two plan tabs …') — đổi kỳ vọng tablist (tab "Dinh dưỡng" nay hiện; Task 9 thêm "Check-in và chỉ tiêu"):
```ts
    expect(tabs('Phần giáo án').map((t) => [t.textContent?.trim(), t.getAttribute('aria-selected')])).toEqual([
      ['Tổng quan phase', 'false'],
      ['Lịch và buổi tập', 'true'],
      ['Dinh dưỡng', 'false'],
    ]);
    expect(component.hasUnsavedChanges()).toBe(false);
```
(bỏ dòng `expect(el.textContent).not.toContain('Dinh dưỡng');`.)

5. Thêm cuối `describe('PhaseEditorComponent')`:
```ts
  describe('tab Dinh dưỡng', () => {
    const openNutrition = async (s: Awaited<ReturnType<typeof setup>>) => {
      s.tab('Phần giáo án', 'Dinh dưỡng').click();
      await s.render();
    };

    it('shows the menu and the supplements of the phase', async () => {
      const s = await setup(phase({ menu: menu([lunch()]), supplements: [{ name: 'Creatine', dose: '5 gram', group: 'PreWorkout', timing: null, schedule: 'TrainingDays' }] }));
      await openNutrition(s);

      expect(s.tab('Phần giáo án', 'Dinh dưỡng').getAttribute('aria-selected')).toBe('true');
      expect(s.q('app-menu-editor')).not.toBeNull();
      expect(s.q('app-supplements-editor')).not.toBeNull();
      expect(s.q<HTMLInputElement>('input[aria-label="Giờ bắt đầu Bữa trưa"]').value).toBe('12:00'); // "12:00:00" của API → "HH:mm"
      expect(s.q<HTMLInputElement>('input[aria-label="Tên Pre-workout 1"]').value).toBe('Creatine');
      expect(s.component.hasUnsavedChanges()).toBe(false);
    });

    // NFR-f05b-thuc-don-chi-tieu-004 + @BR-f05b-thuc-don-chi-tieu-001: menu/supplement edits make the phase dirty; PUT sends them
    it('marks the phase dirty and sends meals and supplements with "Lưu nháp"', async () => {
      const s = await setup(phase({ menu: menu([lunch()]) }));
      await openNutrition(s);

      const quantity = s.q<HTMLInputElement>('[data-testid="item-quantity"]');
      s.type(quantity, '250');
      s.q<HTMLButtonElement>('button[aria-label="Thêm thực phẩm bổ sung Vitamin"]').click();
      await s.render();
      s.type('input[aria-label="Tên Vitamin 1"]', ' Vitamin C ');
      expect(s.component.hasUnsavedChanges()).toBe(true);

      s.button('Lưu nháp')!.click();
      const req = s.http.expectOne({ method: 'PUT', url: PHASE });
      expect(req.request.body).toMatchObject({
        meals: [{ id: 'm1', originalMealId: null, name: 'Bữa trưa', startTime: '12:00', endTime: '13:00',
          items: [{ id: 'i1', originalItemId: null, foodId: 'f-uc', quantity: 250 }] }],
        pinOriginalMenu: false,
        supplements: [{ name: 'Vitamin C', dose: null, group: 'Vitamin', timing: null }],
      });
      req.flush(phase({ menu: menu([lunch(250)]), supplements: [{ name: 'Vitamin C', dose: null, group: 'Vitamin', timing: null, schedule: 'EveryDay' }], version: 'v2' }));
      await s.render();
      expect(s.component.hasUnsavedChanges()).toBe(false);
    });

    // @ADR-f05b-thuc-don-chi-tieu-006 @BR-f05b-thuc-don-chi-tieu-023
    it('pins the current menu locally: no marks, restore disabled, PUT sends pinOriginalMenu and no local lineage', async () => {
      const original = menu([{ ...lunch(), id: 'om1', items: [{ ...lunch().items[0], id: 'oi1' }] }]);
      const changed = { ...lunch(250), originalMealId: 'om1', items: [{ ...lunch(250).items[0], originalItemId: 'oi1' }] };
      const s = await setup(phase({ menu: menu([changed]), originalMenu: original }));
      await openNutrition(s);
      expect(s.q('[data-testid="item-row"]').classList.contains('differs')).toBe(true);

      s.button('Chốt làm thực đơn gốc')!.click();
      await s.render();

      expect(s.q('[data-testid="item-row"]').classList.contains('differs')).toBe(false);
      expect(s.button('Về thực đơn gốc')!.disabled).toBe(true);
      expect(s.component.hasUnsavedChanges()).toBe(true);
      s.button('Lưu nháp')!.click();
      expect(s.http.expectOne({ method: 'PUT', url: PHASE }).request.body).toMatchObject({
        pinOriginalMenu: true,
        meals: [{ id: 'm1', originalMealId: null, items: [{ id: 'i1', originalItemId: null, foodId: 'f-uc', quantity: 250 }] }],
      });
    });

    // @BR-f05b-thuc-don-chi-tieu-027: về gốc gửi lineage của bản gốc server (món không id, có originalItemId)
    it('restores the server original menu and sends it with its lineage', async () => {
      const original = menu([{ ...lunch(), id: 'om1', items: [{ ...lunch().items[0], id: 'oi1' }] }]);
      const changed = { ...lunch(), originalMealId: 'om1', items: [{ ...lunch().items[0], foodId: 'f-ca', name: 'Cá trắng', quantity: 230, originalItemId: 'oi1' }] };
      const s = await setup(phase({ menu: menu([changed]), originalMenu: original }));
      await openNutrition(s);

      s.button('Về thực đơn gốc')!.click();
      await s.render();
      s.button('Lưu nháp')!.click();

      expect(s.http.expectOne({ method: 'PUT', url: PHASE }).request.body).toMatchObject({
        pinOriginalMenu: false,
        meals: [{ originalMealId: 'om1', items: [{ originalItemId: 'oi1', foodId: 'f-uc', quantity: 200 }] }],
      });
    });

    // @BR-f05b-thuc-don-chi-tieu-022: món đổi chưa có lượng thì chưa lưu
    it('does not save while an item has no quantity and opens the nutrition tab', async () => {
      const s = await setup(phase({ menu: menu([lunch()]) }));
      await openNutrition(s);
      s.type(s.q<HTMLInputElement>('[data-testid="item-quantity"]'), '');
      s.tab('Phần giáo án', 'Lịch và buổi tập').click();
      await s.render();

      s.button('Lưu nháp')!.click();
      await s.render();

      s.http.expectNone({ method: 'PUT', url: PHASE });
      expect(s.tab('Phần giáo án', 'Dinh dưỡng').getAttribute('aria-selected')).toBe('true');
      expect(s.q('.msg[role="alert"]').textContent?.trim()).toBe('Nhập lượng cho mọi món trong thực đơn trước khi lưu.');
    });

    // @BR-f05b-thuc-don-chi-tieu-048: học viên đã kết thúc → tab chỉ xem
    it('disables the nutrition editors when the student has ended coaching', async () => {
      const s = await setup(phase({ menu: menu([lunch()]) }), 'Ended');
      await openNutrition(s);

      expect([...s.el.querySelectorAll<HTMLFieldSetElement>('app-menu-editor fieldset, app-supplements-editor fieldset')].map((f) => f.disabled))
        .toEqual([true, true]);
    });
  });
```

> `setup()` trả `{ q, type, tab, button, render, http, el, component, … }` như F05a; `s.type(selector | element, value)` bắn `input`.

- [ ] **Step 15: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — `PhaseEditorComponent` test cũ fail vì `Expected one matching request for criteria "Match by function: "` (`/api/admin/foods` chưa gọi); test tab "Dinh dưỡng" fail (không có tab).

- [ ] **Step 16: Nối tab "Dinh dưỡng" vào `phase-editor`**

`frontend/projects/admin/src/app/plans/phase-editor.component.ts`:

1. Import — thêm/đổi:
```ts
import { FoodListItem } from '../foods/food.models';
import { FoodsApi } from '../foods/foods.api';
import { MenuEditorComponent } from './menu-editor.component';
import { dayTotals } from './nutrition-math';
import { SupplementsEditorComponent } from './supplements-editor.component';
```
và gộp `MealModel, MenuModel, SupplementModel` vào khối import từ `'./plan.models'`.

2. `DraftPhase` — thêm 3 trường cuối:
```ts
  /** F05b — thực đơn đang soạn (chỉ trường sửa được; số liệu tính lại ở web). */
  meals: MealModel[];
  /** @ADR-f05b-thuc-don-chi-tieu-006: coach đã bấm "Chốt làm thực đơn gốc", chờ "Lưu nháp". */
  pin: boolean;
  supplements: SupplementModel[];
```

3. `type Tab` — đổi thành:
```ts
type Tab = 'tong' | 'lich' | 'dd';
```

4. Thêm sau `const serialize = …`:
```ts
let localId = 0;
/** "12:00:00" (TimeOnly của API) → "12:00" cho input type=time và body PUT. */
const hhmm = (t: string | null | undefined) => (t ? t.slice(0, 5) : null);

function toMeals(meals: MealModel[]): MealModel[] {
  return meals.map((m) => ({
    id: m.id, originalMealId: m.originalMealId ?? null, name: m.name, startTime: hhmm(m.startTime), endTime: hhmm(m.endTime),
    items: m.items.map((i) => ({
      id: i.id, originalItemId: i.originalItemId ?? null, foodId: i.foodId, name: i.name, group: i.group, unit: i.unit,
      quantity: i.quantity, per: i.per,
    })),
  }));
}

/**
 * @ADR-f05b-thuc-don-chi-tieu-006 @BR-f05b-thuc-don-chi-tieu-023: chốt trên web = chép thực đơn đang soạn thành bản gốc cục bộ
 * (id tạm) và nối bữa/món vào bản chép → hết đánh dấu khác gốc ngay; server chép lại thật khi lưu với `pinOriginalMenu: true`.
 */
function pinCopy(meals: MealModel[]): { meals: MealModel[]; original: MenuModel } {
  const copies = meals.map((m) => ({
    ...m, id: `local-${++localId}`, originalMealId: null,
    items: m.items.map((i) => ({ ...i, id: `local-${++localId}`, originalItemId: null })),
  }));
  return {
    original: { meals: copies, totals: dayTotals(copies) },
    meals: meals.map((m, mi) => ({
      ...m, originalMealId: copies[mi].id,
      items: m.items.map((i, ii) => ({ ...i, originalItemId: copies[mi].items[ii].id })),
    })),
  };
}
```

5. `toDraft` — thêm vào object trả về (sau `sessions: …`):
```ts
    meals: toMeals(p.menu.meals),
    pin: false,
    supplements: p.supplements.map((s) => ({ name: s.name, dose: s.dose, group: s.group, timing: s.timing })),
```

6. `toBody` — thêm vào object trả về (sau `sessions: …`):
```ts
    // @BR-f05b-thuc-don-chi-tieu-001 … 012: gửi trọn thực đơn; lineage cục bộ của lần chốt chưa lưu không gửi (server tự nối)
    meals: d.meals.map((m) => ({
      id: m.id ?? null, originalMealId: d.pin ? null : m.originalMealId ?? null, name: m.name.trim(),
      startTime: m.startTime, endTime: m.endTime,
      items: m.items.map((i) => ({
        id: i.id ?? null, originalItemId: d.pin ? null : i.originalItemId ?? null, foodId: i.foodId, quantity: i.quantity as number,
      })),
    })),
    pinOriginalMenu: d.pin,
    // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-031 @BR-f05b-thuc-don-chi-tieu-034
    supplements: d.supplements.map((s) => ({
      name: s.name.trim(), dose: s.dose?.trim() || null, group: s.group, timing: s.timing?.trim() || null,
    })),
```

7. `@Component` — `imports: [RouterLink, MenuEditorComponent, SupplementsEditorComponent],`.

8. Trong class — thêm field/signal (cạnh `library`):
```ts
  private readonly foodsApi = inject(FoodsApi);
  /** Thư viện thực phẩm (F04 `list()`: sắp theo tên, đủ số liệu; ẩn/không ẩn — editor chỉ cho chọn món không ẩn). */
  protected readonly foods = signal<FoodListItem[]>([]);
  /** Thực đơn gốc đang dùng để so: của server, hoặc bản chép cục bộ sau khi bấm Chốt. */
  protected readonly original = signal<MenuModel | null>(null);
```

9. `ngOnInit` — thêm `void this.loadFoods();` sau `void this.loadLibrary();`.

10. Thêm method (sau `setExerciseNote`):
```ts
  // NFR-f05b-thuc-don-chi-tieu-004: mọi thay đổi ở tab Dinh dưỡng đi qua draft → `dirty` → guard/beforeunload hỏi xác nhận
  protected setMeals(meals: MealModel[]): void {
    this.edit((d) => {
      d.meals = meals;
    });
  }

  protected setSupplements(supplements: SupplementModel[]): void {
    this.edit((d) => {
      d.supplements = supplements;
    });
  }

  protected pinMenu(): void {
    const d = this.draft();
    if (!d) return;
    const { meals, original } = pinCopy(d.meals);
    this.original.set(original);
    this.edit((x) => {
      x.meals = meals;
      x.pin = true;
    });
  }
```

11. `save()` — sau khối kiểm `blank` (bài chưa chọn) và trước `this.busy.set(true);` thêm:
```ts
    // @BR-f05b-thuc-don-chi-tieu-022: món vừa đổi mà chưa nhập lượng thì chưa lưu
    if (d.meals.some((m) => m.items.some((i) => i.quantity === null))) {
      this.tab.set('dd');
      this.error.set('Nhập lượng cho mọi món trong thực đơn trước khi lưu.');
      return;
    }
```

12. `apply(p)` — thêm `this.original.set(p.originalMenu);` sau `this.phase.set(p);` (sau lưu/tải lại, cờ khác gốc và bản gốc lấy từ DTO).

13. Thêm method riêng (cuối class):
```ts
  private async loadFoods(): Promise<void> {
    try {
      this.foods.set(await firstValueFrom(this.foodsApi.list()));
    } catch {
      this.foods.set([]); // thực đơn vẫn xem/sửa lượng được; không thêm/đổi món được
    }
  }
```

`frontend/projects/admin/src/app/plans/phase-editor.component.html`:

1. Trong `<div role="tablist" aria-label="Phần giáo án" class="tabs">`, thêm sau chip "Lịch và buổi tập" (nhãn đúng `steps` của prototype):
```html
    <button type="button" role="tab" class="chip" [attr.aria-selected]="tab() === 'dd'" (click)="tab.set('dd')">Dinh dưỡng</button>
```

2. Thêm khối sau khối `@if (tab() === 'lich') { … }` (trước `}` đóng `@if (draft(); as d)`):
```html
  @if (tab() === 'dd') {
    <div class="nutrition">
      <app-menu-editor [meals]="d.meals" (mealsChange)="setMeals($event)" [original]="original()" [foods]="foods()"
                       [disabled]="busy() || readOnly()" (pinRequested)="pinMenu()" />
      <app-supplements-editor [supplements]="d.supplements" (supplementsChange)="setSupplements($event)" [disabled]="busy() || readOnly()" />
    </div>
  }
```

`frontend/projects/admin/src/app/plans/phase-editor.component.scss` — thêm sau khối `// Lịch và buổi tập`:
```scss
// Dinh dưỡng (prototype isDD) — card thực đơn rồi card thực phẩm bổ sung
.nutrition { display: flex; flex-direction: column; gap: 18px; }
```

- [ ] **Step 17: Chạy — kỳ vọng PASS (unit)**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: PASS — `PhaseEditorComponent` F05a cũ + 6 test "tab Dinh dưỡng", `PlansApi` 2 test, `MenuEditorComponent` 15, `SupplementsEditorComponent` 4, `food-swap` 25; không test failed.
Run: `cd frontend && npx ng build admin`
Expected: build thành công (lazy chunk `phase-editor-component` có menu/supplements editor).

- [ ] **Step 18: Chạy e2e tab Dinh dưỡng — kỳ vọng FAIL (undefined)**

Run (compose chạy Task 1–8; `deploy/.env` có `AUTH_PERMIT_PER_MINUTE=1000`):
```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
cd frontend && npm run e2e -- --tags "@web and not @manual and (@BR-f05b-thuc-don-chi-tieu-018 or @BR-f05b-thuc-don-chi-tieu-019 or @BR-f05b-thuc-don-chi-tieu-020 or @BR-f05b-thuc-don-chi-tieu-021 or @BR-f05b-thuc-don-chi-tieu-022 or @BR-f05b-thuc-don-chi-tieu-027)"
```
Expected: FAIL — `14 scenarios (14 undefined)`; Background đã bind; các step `học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với …`, `coach đổi món …`, `coach đưa thực đơn …` báo `Undefined`.

- [ ] **Step 19: Viết step definitions `menu-editor.steps.ts`**

Không trùng step cũ (đã grep `frontend/e2e/steps`): `thư viện có thực phẩm {string} nhóm {string} tính theo {string}` của F04 là Cucumber expression (neo cả câu) nên không khớp câu có đuôi "với Protein 20"; mọi regex dưới neo `^…$` và `[^"]*` không vượt dấu nháy nên `coach đổi món "A" sang "B"` không khớp `coach đổi món "A" sang "B" cùng nhóm "G"`. State của scenario giữ trong `WeakMap<E2EWorld, MenuState>` (không đổi `world.ts`); dùng lại `world.plan` (F05a) và `world.foodSuffix` (F04).

`frontend/e2e/steps/menu-editor.steps.ts`:
```ts
import { Given, Then, When } from '@cucumber/cucumber';
import type { Locator, Page } from 'playwright';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL } from '../support/env';
import { E2EWorld } from '../support/world';

type GroupCode = 'Protein' | 'Carb' | 'Fat' | 'Fruit' | 'Vegetable' | 'Other';
type UnitCode = 'Gram' | 'Piece' | 'Scoop' | 'Spoon' | 'Teaspoon';
type MacroKey = 'kcal' | 'carb' | 'fat' | 'protein';
type Macro = Record<MacroKey, number>;

interface FoodSpec { group: GroupCode; unit: UnitCode; per: Macro | null; }
interface ApiItem { id: string; foodId: string; originalItemId: string | null; name: string; quantity: number; per: Macro | null; amounts: Macro; differsFromOriginal: boolean; }
interface ApiMeal { id: string; originalMealId: string | null; name: string; startTime: string | null; endTime: string | null; totals: Macro; differsFromOriginal: boolean; items: ApiItem[]; }
interface ApiMenu { meals: ApiMeal[]; totals: Macro; }
interface ApiPhase {
  id: string; name: string; startDate: string; weeks: number; sessionsPerWeek: number; goal: string | null; scheduleNote: string | null;
  version: string; menu: ApiMenu; originalMenu: ApiMenu | null;
}
interface ItemBody { id: string | null; originalItemId: string | null; foodId: string; quantity: number; }
interface MealBody { id: string | null; originalMealId: string | null; name: string; startTime: string | null; endTime: string | null; items: ItemBody[]; }
interface MenuState {
  /** Tên viết trong feature → thực phẩm thật (tên có hậu tố) trong thư viện. */
  foods: Record<string, { id: string; name: string; spec: FoodSpec }>;
  /** "Về thực đơn gốc" bị tắt khi coach định bấm (BR-027 — chưa có gốc). */
  restoreDisabled: boolean;
  /** Thực đơn lúc Given xong (để so "giữ nguyên"). */
  before: ApiMenu | null;
  /** Lượng macro chính của món cũ trước khi đổi (BR-019). */
  swapped: { from: string; macro: MacroKey; amount: number } | null;
}

const re = (pattern: string) => new RegExp(`^${pattern}$`);
const unique = () => `e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;
/** "0,04" / "46,68" / "22,5" của feature → số. */
const num = (text: string) => Number(text.replace(',', '.'));
/** Số liệu thư viện tối đa 2 chữ số thập phân (BR-f04-thu-vien-thuc-pham-006). */
const two = (n: number) => Math.round(n * 100) / 100;

const GROUPS: Record<string, GroupCode> = {
  'Đạm': 'Protein', 'Tinh bột': 'Carb', 'Chất béo': 'Fat', 'Trái cây': 'Fruit', 'Rau': 'Vegetable', 'Khác': 'Other',
};
const UNITS: Record<string, UnitCode> = { gram: 'Gram', 'quả': 'Piece', scoop: 'Scoop', 'muỗng': 'Spoon', 'thìa': 'Teaspoon' };
const MACRO: Record<string, MacroKey> = { Carb: 'carb', Fat: 'fat', Protein: 'protein' };
const MAIN: Record<GroupCode, MacroKey | null> = { Protein: 'protein', Carb: 'carb', Fruit: 'carb', Vegetable: 'carb', Fat: 'fat', Other: null };

const m4 = (kcal: number, carb: number, fat: number, protein: number): Macro => ({ kcal, carb, fat, protein });
/** Số liệu mặc định (trong 100g / 1 đơn vị) của thực phẩm viết trong feature — cùng bộ ví dụ spec (Ức gà Protein 23, Cơm trắng 130 kcal, Trứng gà 6,3/quả). */
const DEFAULT_FOODS: Record<string, FoodSpec> = {
  'Ức gà': { group: 'Protein', unit: 'Gram', per: m4(120, 0, 2.6, 23) },
  'Cá trắng': { group: 'Protein', unit: 'Gram', per: m4(90, 0, 1, 20) },
  'Trứng gà': { group: 'Protein', unit: 'Piece', per: m4(72, 0.4, 4.8, 6.3) },
  'Cơm trắng': { group: 'Carb', unit: 'Gram', per: m4(130, 28.7, 0.3, 2.7) },
  'Khoai lang': { group: 'Carb', unit: 'Gram', per: m4(86, 20.1, 0.1, 1.6) },
  'Chuối (bỏ vỏ)': { group: 'Fruit', unit: 'Gram', per: m4(89, 22.8, 0.3, 1.1) },
  'Táo': { group: 'Fruit', unit: 'Gram', per: m4(52, 13.8, 0.2, 0.3) },
  'Dầu ô liu': { group: 'Fat', unit: 'Gram', per: m4(884, 0, 100, 0) },
  'Bơ': { group: 'Fat', unit: 'Gram', per: m4(160, 8.5, 14.7, 2) },
  'Hạnh nhân': { group: 'Fat', unit: 'Gram', per: m4(579, 21.6, 49.9, 21.2) },
  'Cải bó xôi': { group: 'Vegetable', unit: 'Gram', per: m4(23, 3.6, 0.4, 2.9) },
  'Bông cải': { group: 'Vegetable', unit: 'Gram', per: m4(34, 7, 0.4, 2.8) },
  'Muối hồng': { group: 'Other', unit: 'Gram', per: null },
  'Bột quế': { group: 'Other', unit: 'Gram', per: m4(247, 80.6, 1.2, 4) },
};

const states = new WeakMap<E2EWorld, MenuState>();
function state(world: E2EWorld): MenuState {
  let s = states.get(world);
  if (!s) {
    s = { foods: {}, restoreDisabled: false, before: null, swapped: null };
    states.set(world, s);
  }
  return s;
}

/** Hậu tố chung của scenario (cùng cơ chế F04) — DB compose có thực phẩm nạp sẵn "Ức gà…" và dữ liệu lần chạy trước. */
function realName(world: E2EWorld, written: string): string {
  world.foodSuffix ||= ` e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;
  return `${written}${world.foodSuffix}`;
}

/** "Cải bó xôi (Carb 0,3 trong 100g)" → tên "Cải bó xôi" + Carb 0,3 ghi đè số liệu mặc định. */
function parseWritten(text: string): { name: string; override: Partial<Macro> } {
  const m = /^(.*) \((Carb|Fat|Protein) ([\d,]+) trong 100g\)$/.exec(text);
  return m ? { name: m[1], override: { [MACRO[m[2]]]: num(m[3]) } } : { name: text, override: {} };
}

async function authHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/auth/login`,
    { data: { email: ADMIN.email, password: ADMIN.password, app: 'admin' } });
  expect(res.ok()).toBe(true);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

function todayVn(): string {
  return new Date(Date.now() + 7 * 3600_000).toISOString().slice(0, 10);
}

/** Thực phẩm của scenario (tạo một lần qua POST /api/admin/foods); `written` có thể kèm "(Carb 0,3 trong 100g)". */
async function food(world: E2EWorld, written: string, patch: Partial<FoodSpec> & { override?: Partial<Macro> } = {}) {
  const { name, override } = parseWritten(written);
  const s = state(world);
  if (s.foods[name]) return s.foods[name];
  const base = DEFAULT_FOODS[name] ?? { group: patch.group ?? 'Protein', unit: patch.unit ?? 'Gram', per: m4(100, 0, 0, 20) };
  const spec: FoodSpec = {
    group: patch.group ?? base.group, unit: patch.unit ?? base.unit,
    per: base.per && { ...base.per, ...override, ...patch.override },
  };
  const res = await world.page.request.post(`${ADMIN_URL}/api/admin/foods`, {
    headers: await authHeaders(world),
    data: { name: realName(world, name), group: spec.group, unit: spec.unit, ...(spec.per ?? { kcal: null, carb: null, fat: null, protein: null }) },
  });
  expect(res.status()).toBe(201);
  s.foods[name] = { id: ((await res.json()) as { id: string }).id, name: realName(world, name), spec };
  return s.foods[name];
}

const toBody = (menu: ApiMenu): MealBody[] => menu.meals.map((m) => ({
  id: m.id, originalMealId: m.originalMealId, name: m.name, startTime: m.startTime?.slice(0, 5) ?? null, endTime: m.endTime?.slice(0, 5) ?? null,
  items: m.items.map((i) => ({ id: i.id, originalItemId: i.originalItemId, foodId: i.foodId, quantity: i.quantity })),
}));

async function readPhase(world: E2EWorld): Promise<ApiPhase> {
  const res = await world.page.request.get(`${ADMIN_URL}/api/admin/phases/${world.plan!.phaseId}`, { headers: await authHeaders(world) });
  expect(res.ok()).toBe(true);
  return (await res.json()) as ApiPhase;
}

/** PUT phase (dữ liệu có sẵn của Given): giữ thông tin, không buổi, thực đơn theo `change`. */
async function putMenu(world: E2EWorld, change: (meals: MealBody[], phase: ApiPhase) => MealBody[], pin = false): Promise<ApiPhase> {
  const p = await readPhase(world);
  const res = await world.page.request.put(`${ADMIN_URL}/api/admin/phases/${p.id}`, {
    headers: await authHeaders(world),
    data: {
      name: p.name, startDate: p.startDate, weeks: p.weeks, sessionsPerWeek: p.sessionsPerWeek, goal: p.goal, scheduleNote: p.scheduleNote,
      sessions: [], version: p.version, meals: change(toBody(p.menu), p), pinOriginalMenu: pin,
    },
  });
  expect(res.status()).toBe(200);
  return (await res.json()) as ApiPhase;
}

/** Học viên mới (email duy nhất) + phase nháp, rồi lưu thực đơn `meals`; `pin` = chốt luôn làm thực đơn gốc. */
async function givenMenu(world: E2EWorld, fullName: string, phaseName: string, meals: MealBody[], pin = false): Promise<ApiPhase> {
  const headers = await authHeaders(world);
  const student = await world.page.request.post(`${ADMIN_URL}/api/admin/students`, {
    headers, data: { fullName, email: `quan.pham+${unique()}@example.com` },
  });
  expect(student.status()).toBe(201);
  const { id: studentId } = (await student.json()) as { id: string };
  const info = { name: phaseName, startDate: todayVn(), weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null };
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, { headers, data: info });
  expect(created.status()).toBe(201);
  world.plan = { studentId, phaseId: ((await created.json()) as ApiPhase).id, phaseName };
  const saved = await putMenu(world, () => meals, pin);
  state(world).before = saved.menu;
  return saved;
}

const meal = (name: string, items: ItemBody[] = []): MealBody => ({ id: null, originalMealId: null, name, startTime: null, endTime: null, items });
const item = (foodId: string, quantity: number): ItemBody => ({ id: null, originalItemId: null, foodId, quantity });

/** Mở Soạn phase của scenario, sang tab "Dinh dưỡng" (chờ thư viện thực phẩm về để select có đủ option). */
async function openNutrition(world: E2EWorld): Promise<Page> {
  const { studentId, phaseId, phaseName } = world.plan!;
  const page = world.page;
  const foodsLoaded = page.waitForResponse((r) => r.request().method() === 'GET' && new URL(r.url()).pathname === '/api/admin/foods');
  await page.goto(`${ADMIN_URL}/hoc-vien/${studentId}/giao-an/${phaseId}`);
  await foodsLoaded;
  await expect(page.getByRole('heading', { level: 1, name: `Soạn ${phaseName}`, exact: true })).toBeVisible();
  const tab = page.getByRole('tab', { name: 'Dinh dưỡng', exact: true });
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

const mealBody = (page: Page, mealName: string): Locator => page.locator(`[data-testid="meal-row"][data-meal-name="${mealName}"]`);
const itemRow = (page: Page, realFoodName: string): Locator => page.locator(`[data-testid="item-row"][data-food-name="${realFoodName}"]`);
const restoreButton = (page: Page) => page.getByRole('button', { name: 'Về thực đơn gốc', exact: true });

/** Đổi món trên UI: chọn thực phẩm mới trong select của dòng món cũ (option value = id thực phẩm). */
async function swapInUi(world: E2EWorld, fromWritten: string, toWritten: string): Promise<void> {
  const from = state(world).foods[parseWritten(fromWritten).name];
  const to = await food(world, toWritten);
  const page = await openNutrition(world);
  const row = itemRow(page, from.name);
  await expect(row).toHaveCount(1);
  await row.getByTestId('item-food').selectOption(to.id);
  await expect(itemRow(page, to.name)).toHaveCount(1);
}

// @BR-f05b-thuc-don-chi-tieu-018 (Given dùng chung với @api của Task 1 — bản CucumberJS)
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" với bữa "([^"]*)"'),
  async function (this: E2EWorld, fullName: string, phaseName: string, mealName: string) {
    await givenMenu(this, fullName, phaseName, [meal(mealName)]);
  });

// @BR-f05b-thuc-don-chi-tieu-018: thêm 3 món qua "+ Chất béo", chọn thực phẩm có Fat 4 trong 100g, lượng 1 gram → 0,04g Fat mỗi món
When(re('coach thêm vào bữa "([^"]*)" ba món, mỗi món có ([\\d,]+)g Fat'), async function (this: E2EWorld, mealName: string, fat: string) {
  const f = await food(this, 'Dầu mè', { group: 'Fat', unit: 'Gram', override: { kcal: two(num(fat) * 900), carb: 0, fat: two(num(fat) * 100), protein: 0 } });
  const page = await openNutrition(this);
  const body = mealBody(page, mealName);
  for (let n = 0; n < 3; n++) {
    await body.getByRole('button', { name: '+ Chất béo', exact: true }).click();
    const row = body.getByTestId('item-row').nth(n);
    await row.getByTestId('item-food').selectOption(f.id);
    await expect(row).toHaveAttribute('data-food-name', f.name);
    await row.getByTestId('item-quantity').fill('1');
  }
  await expect(body.getByTestId('item-row')).toHaveCount(3);
  await saveDraft(this);
});

// @BR-f05b-thuc-don-chi-tieu-018: trình bày làm tròn 1 chữ số; API trả số chưa làm tròn (0,12)
Then(re('coach thấy mỗi món có Fat ([\\d,]+)g và bữa "([^"]*)" có tổng Fat ([\\d,]+)g'),
  async function (this: E2EWorld, itemFat: string, mealName: string, mealFat: string) {
    const body = mealBody(this.page, mealName);
    await expect(body.getByTestId('item-fat')).toHaveText([itemFat, itemFat, itemFat]);
    await expect(body.getByTestId('meal-total-fat')).toHaveText(mealFat);
    const saved = (await readPhase(this)).menu.meals.find((m) => m.name === mealName)!;
    expect(saved.totals.fat).toBeCloseTo(0.12, 9);
  });

// @BR-f05b-thuc-don-chi-tieu-019
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" với món "([^"]*)" nhóm "([^"]*)" tính theo gram trong bữa "([^"]*)"'),
  async function (this: E2EWorld, fullName: string, phaseName: string, written: string, group: string, mealName: string) {
    const f = await food(this, written, { group: GROUPS[group], unit: 'Gram' });
    expect(f.spec.group).toBe(GROUPS[group]);
    await givenMenu(this, fullName, phaseName, [meal(mealName, [item(f.id, 200)])]);
  });

// @BR-f05b-thuc-don-chi-tieu-019 @BR-f05b-thuc-don-chi-tieu-020
When(re('coach đổi món "([^"]*)" sang "([^"]*)" cùng nhóm "([^"]*)"'), async function (this: E2EWorld, from: string, to: string, group: string) {
  const old = state(this).foods[from];
  const macro = MAIN[GROUPS[group]]!;
  const target = await food(this, to, { group: GROUPS[group], unit: 'Gram' });
  expect(target.spec.group).toBe(GROUPS[group]);
  state(this).swapped = { from, macro, amount: (old.spec.per![macro] * 200) / 100 };
  await swapInUi(this, from, to);
  await saveDraft(this);
});

// @BR-f05b-thuc-don-chi-tieu-019: lượng mới (gram nguyên) cho cùng lượng macro chính, sai lệch chỉ do làm tròn tới 1 gram (BR-021)
Then(re('lượng "([^"]*)" được tự tính để có cùng lượng (Carb|Fat|Protein) với món "([^"]*)"'),
  async function (this: E2EWorld, to: string, macroLabel: string, from: string) {
    const { swapped, foods } = state(this);
    const macro = MACRO[macroLabel];
    expect(swapped).toMatchObject({ from, macro });
    const target = foods[to];
    const perMacro = target.spec.per![macro];
    const shown = await itemRow(this.page, target.name).getByTestId('item-quantity').inputValue();
    expect(shown).toMatch(/^\d+$/);
    expect(Math.abs((Number(shown) * perMacro) / 100 - swapped!.amount)).toBeLessThanOrEqual(perMacro / 200 + 1e-9);
    const saved = (await readPhase(this)).menu.meals.flatMap((m) => m.items).find((i) => i.foodId === target.id)!;
    expect(saved.quantity).toBe(Number(shown));
  });

// @BR-f05b-thuc-don-chi-tieu-020 @BR-f05b-thuc-don-chi-tieu-021
Given(re('thư viện có thực phẩm "([^"]*)" nhóm "([^"]*)" tính theo "([^"]*)" với Protein ([\\d,]+)'),
  async function (this: E2EWorld, written: string, group: string, unit: string, protein: string) {
    await food(this, written, { group: GROUPS[group], unit: UNITS[unit], override: { protein: num(protein) } });
  });

// @BR-f05b-thuc-don-chi-tieu-020 @BR-f05b-thuc-don-chi-tieu-021: Protein trong 100g = lượng Protein của món × 100 / lượng
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" với món "([^"]*)" (\\d+) gram có ([\\d,]+)g Protein trong bữa "([^"]*)"'),
  async function (this: E2EWorld, fullName: string, phaseName: string, written: string, quantity: string, protein: string, mealName: string) {
    const f = await food(this, written, { override: { protein: two((num(protein) * 100) / Number(quantity)) } });
    await givenMenu(this, fullName, phaseName, [meal(mealName, [item(f.id, Number(quantity))])]);
  });

// @BR-f05b-thuc-don-chi-tieu-022: lượng cũ "200 gram" / "2 gram" / "1 gram"; tên có thể kèm "(Carb 0,3 trong 100g)"
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" với món "([^"]*)" ([\\d,]+) (gram|quả|scoop|muỗng|thìa) trong bữa "([^"]*)"'),
  async function (this: E2EWorld, fullName: string, phaseName: string, written: string, quantity: string, unit: string, mealName: string) {
    const f = await food(this, written);
    expect(f.spec.unit).toBe(UNITS[unit]);
    await givenMenu(this, fullName, phaseName, [meal(mealName, [item(f.id, num(quantity))])]);
  });

// @BR-f05b-thuc-don-chi-tieu-020 @BR-f05b-thuc-don-chi-tieu-021 @BR-f05b-thuc-don-chi-tieu-022: chỉ đổi trên UI (chưa lưu — BR-022 chưa có lượng)
When(re('coach đổi món "([^"]*)" sang "([^"]*)"'), async function (this: E2EWorld, from: string, to: string) {
  await swapInUi(this, from, to);
});

// @BR-f05b-thuc-don-chi-tieu-020
Then(re('bữa "([^"]*)" có món "([^"]*)" (\\d+) gram với ([\\d,]+)g Protein'),
  async function (this: E2EWorld, mealName: string, written: string, quantity: string, protein: string) {
    const f = state(this).foods[written];
    const row = mealBody(this.page, mealName).locator(`[data-testid="item-row"][data-food-name="${f.name}"]`);
    await expect(row.getByTestId('item-quantity')).toHaveValue(quantity);
    await expect(row.getByTestId('item-protein')).toHaveText(`${protein},0`);
    await saveDraft(this);
    const saved = (await readPhase(this)).menu.meals.find((m) => m.name === mealName)!.items.find((i) => i.foodId === f.id)!;
    expect(saved.quantity).toBe(Number(quantity));
    expect(saved.amounts.protein).toBeCloseTo(num(protein), 9);
  });

// @BR-f05b-thuc-don-chi-tieu-021
Then(re('bữa "([^"]*)" có món "([^"]*)" (\\d+) gram'), async function (this: E2EWorld, mealName: string, written: string, quantity: string) {
  const f = state(this).foods[written];
  const row = mealBody(this.page, mealName).locator(`[data-testid="item-row"][data-food-name="${f.name}"]`);
  await expect(row.getByTestId('item-quantity')).toHaveValue(quantity);
  await saveDraft(this);
  const saved = (await readPhase(this)).menu.meals.find((m) => m.name === mealName)!.items.find((i) => i.foodId === f.id)!;
  expect(saved.quantity).toBe(Number(quantity));
});

// @BR-f05b-thuc-don-chi-tieu-022: ô lượng trống + focus + câu nhắc; "Lưu nháp" chưa gửi được cho tới khi coach nhập lượng
Then(re('lượng của món "([^"]*)" không được tự tính và coach phải tự nhập lượng'), async function (this: E2EWorld, written: string) {
  const f = state(this).foods[parseWritten(written).name];
  const page = this.page;
  const quantity = itemRow(page, f.name).getByTestId('item-quantity');
  await expect(quantity).toHaveValue('');
  await expect(quantity).toBeFocused();
  await expect(itemRow(page, f.name).getByRole('alert')).toHaveText('Nhập lượng cho món mới.');
  await page.getByRole('button', { name: 'Lưu nháp', exact: true }).click();
  await expect(page.getByText('Nhập lượng cho mọi món trong thực đơn trước khi lưu.', { exact: true })).toBeVisible();
  await quantity.fill(f.spec.unit === 'Gram' ? '100' : '1');
  await saveDraft(this);
});

/** Thực đơn chuẩn của các scenario BR-027: Bữa sáng (Trứng gà 2 quả, Hạnh nhân 20 gram), Bữa trưa (Ức gà 200 gram). */
async function standardMenu(world: E2EWorld): Promise<MealBody[]> {
  const trung = await food(world, 'Trứng gà');
  const hanh = await food(world, 'Hạnh nhân');
  const uc = await food(world, 'Ức gà');
  return [meal('Bữa sáng', [item(trung.id, 2), item(hanh.id, 20)]), meal('Bữa trưa', [item(uc.id, 200)])];
}

// @BR-f05b-thuc-don-chi-tieu-027
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" đã chốt thực đơn gốc'), async function (this: E2EWorld, fullName: string, phaseName: string) {
  const saved = await givenMenu(this, fullName, phaseName, await standardMenu(this), true);
  expect(saved.originalMenu?.meals.map((m) => m.name)).toEqual(['Bữa sáng', 'Bữa trưa']);
});

// @BR-f05b-thuc-don-chi-tieu-027
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" chưa chốt thực đơn gốc'), async function (this: E2EWorld, fullName: string, phaseName: string) {
  const saved = await givenMenu(this, fullName, phaseName, await standardMenu(this));
  expect(saved.originalMenu).toBeNull();
});

// @BR-f05b-thuc-don-chi-tieu-027: Ức gà 200 gram, Protein 22,5 trong 100g lúc chốt
Given(re('học viên "([^"]*)" có phase nháp "([^"]*)" đã chốt thực đơn gốc có món "([^"]*)" tính theo Protein ([\\d,]+)'),
  async function (this: E2EWorld, fullName: string, phaseName: string, written: string, protein: string) {
    const f = await food(this, written, { override: { protein: num(protein) } });
    await givenMenu(this, fullName, phaseName, [meal('Bữa trưa', [item(f.id, 200)])], true);
  });

// @BR-f05b-thuc-don-chi-tieu-027: thay đổi sau khi chốt (qua API) — đổi món, thêm món, bỏ món, thêm bữa
Given(re('sau khi chốt, coach đã đổi "([^"]*)" sang "([^"]*)", thêm "([^"]*)", bỏ "([^"]*)" và thêm bữa "([^"]*)"'),
  async function (this: E2EWorld, from: string, to: string, added: string, removed: string, newMeal: string) {
    const foods = state(this).foods;
    const target = await food(this, to);
    const extra = await food(this, added);
    const saved = await putMenu(this, (meals) => {
      for (const m of meals) {
        for (const i of m.items) {
          if (i.foodId === foods[from].id) Object.assign(i, { id: null, foodId: target.id, quantity: 230 }); // giữ originalItemId
        }
        m.items = m.items.filter((i) => i.foodId !== foods[removed].id);
      }
      meals[0].items.push(item(extra.id, 100));
      return [...meals, meal(newMeal)];
    });
    expect(saved.menu.meals.flatMap((m) => m.items).some((i) => i.differsFromOriginal)).toBe(true);
    expect(saved.menu.meals.some((m) => m.differsFromOriginal)).toBe(true);
  });

// @BR-f05b-thuc-don-chi-tieu-027 + @BR-f05b-thuc-don-chi-tieu-012 (bản chụp): sửa thư viện, rồi thực đơn có lại "Ức gà" lấy số liệu mới từ thư viện
Given(re('sau khi chốt, thư viện sửa Protein của "([^"]*)" thành ([\\d,]+)'), async function (this: E2EWorld, written: string, protein: string) {
  const f = state(this).foods[written];
  const headers = await authHeaders(this);
  const detail = await this.page.request.get(`${ADMIN_URL}/api/admin/foods/${f.id}`, { headers });
  expect(detail.ok()).toBe(true);
  const d = (await detail.json()) as { name: string; group: string; unit: string; kcal: number; carb: number; fat: number; version: string };
  const updated = await this.page.request.put(`${ADMIN_URL}/api/admin/foods/${f.id}`, {
    headers, data: { name: d.name, group: d.group, unit: d.unit, kcal: d.kcal, carb: d.carb, fat: d.fat, protein: num(protein), version: d.version },
  });
  expect(updated.status()).toBe(200);
  const saved = await putMenu(this, (meals) => meals.map((m) => ({
    ...m, items: m.items.map((i) => (i.foodId === f.id ? item(f.id, i.quantity) : i)), // món mới (không id, không gốc) → chụp số liệu mới
  })));
  const again = saved.menu.meals.flatMap((m) => m.items).find((i) => i.foodId === f.id)!;
  expect(again.per?.protein).toBe(num(protein));
});

// @BR-f05b-thuc-don-chi-tieu-027: bấm "Về thực đơn gốc" rồi "Lưu nháp"; nút tắt (chưa có gốc) → ghi nhận, không lưu
When(re('coach đưa thực đơn của phase đó về thực đơn gốc'), async function (this: E2EWorld) {
  const page = await openNutrition(this);
  const restore = restoreButton(page);
  await expect(restore).toBeVisible();
  if (await restore.isDisabled()) {
    state(this).restoreDisabled = true;
    return;
  }
  await restore.click();
  await expect(page.locator('[data-testid="item-row"].differs')).toHaveCount(0);
  await saveDraft(this);
});

// @BR-f05b-thuc-don-chi-tieu-027: thực đơn = bản gốc (bữa, giờ ăn, món, lượng, thứ tự, bản chụp), không còn đánh dấu
Then(re('thực đơn của phase "([^"]*)" giống hệt thực đơn gốc đã chốt và không còn đánh dấu khác gốc'), async function (this: E2EWorld, phaseName: string) {
  const page = this.page;
  await expect(page.locator('[data-testid="item-row"].differs')).toHaveCount(0);
  await expect(page.getByText('Có món bị bỏ so với thực đơn gốc')).toHaveCount(0);
  await expect(restoreButton(page)).toBeDisabled();
  const p = await readPhase(this);
  expect(p.name).toBe(phaseName);
  const shape = (menu: ApiMenu) => menu.meals.map((m) => ({
    name: m.name, startTime: m.startTime, endTime: m.endTime,
    items: m.items.map((i) => ({ foodId: i.foodId, name: i.name, quantity: i.quantity, per: i.per })),
  }));
  expect(shape(p.menu)).toEqual(shape(p.originalMenu!));
  expect(p.menu.meals.some((m) => m.differsFromOriginal || m.items.some((i) => i.differsFromOriginal))).toBe(false);
});

// @BR-f05b-thuc-don-chi-tieu-027: về gốc dùng bản chụp lúc chốt (22,5), không lấy số liệu thư viện mới (23)
Then(re('món "([^"]*)" trong thực đơn tính theo Protein ([\\d,]+)'), async function (this: E2EWorld, written: string, protein: string) {
  const f = state(this).foods[written];
  const row = itemRow(this.page, f.name);
  await expect(row.getByTestId('item-protein')).toHaveText(`${(num(protein) * 2).toFixed(1).replace('.', ',')}`); // 200 gram
  const saved = (await readPhase(this)).menu.meals.flatMap((m) => m.items).find((i) => i.foodId === f.id)!;
  expect(saved.per?.protein).toBe(num(protein));
});

// @BR-f05b-thuc-don-chi-tieu-027: chưa có gốc → nút tắt, thực đơn và trạng thái gốc không đổi
Then(re('thực đơn của phase "([^"]*)" giữ nguyên vì phase chưa có thực đơn gốc'), async function (this: E2EWorld, phaseName: string) {
  expect(state(this).restoreDisabled).toBe(true);
  await expect(restoreButton(this.page)).toBeDisabled();
  const p = await readPhase(this);
  expect(p.name).toBe(phaseName);
  expect(p.originalMenu).toBeNull();
  expect(toBody(p.menu)).toEqual(toBody(state(this).before!));
});
```

> `toBody` so cả id bữa/món: "giữ nguyên" nghĩa là không lần lưu nào xảy ra (step When không bấm "Lưu nháp" khi nút tắt).

- [ ] **Step 20: Chạy — kỳ vọng PASS**

Run:
```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
cd frontend && npm run e2e -- --tags "@web and not @manual and (@BR-f05b-thuc-don-chi-tieu-018 or @BR-f05b-thuc-don-chi-tieu-019 or @BR-f05b-thuc-don-chi-tieu-020 or @BR-f05b-thuc-don-chi-tieu-021 or @BR-f05b-thuc-don-chi-tieu-022 or @BR-f05b-thuc-don-chi-tieu-027)"
```
Expected: PASS — `14 scenarios (14 passed)`, không `undefined`/`ambiguous`; scenario chỉ `@api` của `thuc-don-chi-tieu.feature` không chạy.

Run (chạy lại ngay — hậu tố tên thực phẩm/email, dữ liệu lần trước không làm hỏng): cùng lệnh trên.
Expected: `14 scenarios (14 passed)`.

Run (toàn bộ @web — không phá F00–F05a): `cd frontend && npm run e2e`
Expected: mọi scenario `@web` passed, không step `ambiguous`.

Run: `cd frontend && npm run test:ci && npx ng build admin`
Expected: PASS; build thành công.

Run (máy ít RAM — dừng compose trước suite backend):
```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env stop
cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"
```
Expected: PASS — 0 failed; mọi scenario `@api` của `thuc-don-chi-tieu.feature` đã bind ở Task 1–7 (không còn missing step); 14 pickle `@web` bị lọc.

- [ ] **Step 21: Commit**

```bash
git add frontend/projects/admin/src/app/plans/food-swap.ts frontend/projects/admin/src/app/plans/food-swap.spec.ts \
  frontend/projects/admin/src/app/plans/menu-editor.component.ts frontend/projects/admin/src/app/plans/menu-editor.component.html \
  frontend/projects/admin/src/app/plans/menu-editor.component.scss frontend/projects/admin/src/app/plans/menu-editor.component.spec.ts \
  frontend/projects/admin/src/app/plans/supplements-editor.component.ts frontend/projects/admin/src/app/plans/supplements-editor.component.html \
  frontend/projects/admin/src/app/plans/supplements-editor.component.scss frontend/projects/admin/src/app/plans/supplements-editor.component.spec.ts \
  frontend/projects/admin/src/app/plans/phase-editor.component.ts frontend/projects/admin/src/app/plans/phase-editor.component.html \
  frontend/projects/admin/src/app/plans/phase-editor.component.scss frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts \
  frontend/projects/admin/src/app/plans/plan.models.ts frontend/projects/admin/src/app/plans/plans.api.spec.ts \
  frontend/e2e/steps/menu-editor.steps.ts
git commit -m "$(cat <<'EOF'
feat(admin): tab Dinh dưỡng — thực đơn theo bữa, đổi món tự tính lượng, thực đơn gốc, thực phẩm bổ sung + e2e @web

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```


### Task 9: [UI] Tab "Check-in và chỉ tiêu" + kiểm tay (prototype, p95)

Screen (tech-design §3 UI): màn **Soạn phase** `/hoc-vien/:id/giao-an/:phaseId`, tab **"Check-in và chỉ tiêu"** — prototype `AdSoanGiaoAn` nhánh `isCI`; ô "Nước", "Muối" là *suy ra* (OQ-21).

**Files:**
- Create: `frontend/projects/admin/src/app/plans/targets-editor.component.{ts,html,scss,spec.ts}`.
- Modify: `frontend/projects/admin/src/app/plans/phase-editor.component.{ts,html,spec.ts}` (hiện tab "Check-in và chỉ tiêu", `dirty` gồm targets/checkInMetrics, body PUT gửi `targets`, `checkInMetrics`; lỗi `target.*` đặt cạnh ô theo `extensions.field`).
- Manual: `docs/agentic-workflow/plans/2026-12-03-f05b-thuc-don-chi-tieu.md` không đổi; ghi kết quả kiểm tay vào báo cáo task (prototype 390/1280 cho cả 2 tab mới; p95 NFR-001; phase tạo trước v0.8.0 mở/lưu được).

**Interfaces:**
- Consumes: Task 6 `TargetsModel`, `TargetModel`, `CheckInMetricCode`, `CHECKIN_METRICS`, `parseTarget`, `formatTarget`; Task 8 `phase-editor` tab wiring pattern; F05a `unsaved-changes.guard.ts`.
- Produces:
  ```ts
  @Component({ selector: 'app-targets-editor', standalone: true })
  export class TargetsEditorComponent {
    targets = model.required<TargetsModel>(); checkInMetrics = model.required<CheckInMetricCode[]>(); disabled = input(false);
    serverErrors = input<Partial<Record<'steps' | 'sleep' | 'water' | 'salt' | 'weight', string>>>({});
    valid = output<boolean>(); // false while any text field cannot be parsed → phase-editor blocks "Lưu nháp"
  }
  ```

**Owns:** —
Covers NFR: `NFR-f05b-thuc-don-chi-tieu-001` (đo tay p95 GET/PUT phase cỡ tối đa), `NFR-f05b-thuc-don-chi-tieu-004` (tab Check-in và chỉ tiêu).

Không có scenario `@web` (BR-035…046 là `@api`, bind ở Task 6). Task này dựng tab và làm phần kiểm tay của cả F05b (prototype 390/1280 cho 2 tab mới, p95 NFR-001, phase có trước v0.8.0 — NFR-003, rời trang — NFR-004).

**Lệch/Giả định (giữ khi làm):**
- Thứ tự ô: 3 ô của prototype trước ("Chỉ tiêu bước mỗi ngày", "Giấc ngủ", "Cân nặng"), 2 ô *suy ra* ("Nước", "Muối") sau — không chen vào giữa lưới của prototype. Placeholder của 3 ô prototype lấy từ giá trị mẫu của prototype ("Vd: 10.000–12.000", "Vd: Từ 7 giờ", "Vd: Giảm 0,2–0,3 kg/tuần").
- Chữ chỉ tiêu được đọc khi ô đổi (`change` — rời ô/Enter), không đọc theo từng phím, để `formatTarget` viết lại chữ chuẩn mà không nhảy chữ khi đang gõ; ô đang lỗi giữ nguyên chữ coach gõ.
- Lỗi `target.*` từ server: ProblemDetails có `field` ở cấp gốc JSON (extensions của ASP.NET Core được làm phẳng) → web đọc `error.error.field`.

- [ ] **Step 1: Viết spec `targets-editor.component.spec.ts`**

`frontend/projects/admin/src/app/plans/targets-editor.component.spec.ts`:
```ts
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { CheckInMetricCode, TargetsModel } from './plan.models';
import { formatTarget, parseTarget } from './target-text';
import { TargetsEditorComponent } from './targets-editor.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const EMPTY: TargetsModel = { steps: null, sleep: null, water: null, salt: null, weight: null };
const DEFAULT_METRICS: CheckInMetricCode[] = ['Weight', 'Steps', 'Sleep', 'Adherence'];

describe('TargetsEditorComponent', () => {
  async function setup(targets: TargetsModel = EMPTY, metrics: CheckInMetricCode[] = DEFAULT_METRICS, disabled = false) {
    const fixture = TestBed.createComponent(TargetsEditorComponent);
    fixture.componentRef.setInput('targets', targets);
    fixture.componentRef.setInput('checkInMetrics', metrics);
    fixture.componentRef.setInput('disabled', disabled);
    const valid: boolean[] = [];
    fixture.componentInstance.valid.subscribe((v) => valid.push(v));
    fixture.detectChanges();
    await settle();
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      fixture.detectChanges();
      await settle();
      fixture.detectChanges();
    };
    const input = (label: string) => {
      const l = [...el.querySelectorAll('label')].find((x) => x.textContent?.trim() === label)!;
      return el.querySelector<HTMLInputElement>(`#${l.htmlFor}`)!;
    };
    const change = async (label: string, value: string) => {
      const i = input(label);
      i.value = value;
      i.dispatchEvent(new Event('change'));
      await render();
    };
    const errorOf = (label: string) => input(label).parentElement!.querySelector('[role="alert"]')?.textContent?.trim();
    const checkbox = (label: string) =>
      [...el.querySelectorAll('fieldset.checkin label')].find((x) => x.textContent?.trim() === label)!.querySelector('input') as HTMLInputElement;
    return { fixture, el, component: fixture.componentInstance, render, input, change, errorOf, checkbox, valid };
  }

  it('shows the five target fields (prototype + suy ra) with their placeholders', async () => {
    const { el, input } = await setup();

    expect([...el.querySelectorAll('.field > label')].map((l) => l.textContent?.trim()))
      .toEqual(['Chỉ tiêu bước mỗi ngày', 'Giấc ngủ', 'Cân nặng', 'Nước', 'Muối']);
    expect(['Chỉ tiêu bước mỗi ngày', 'Giấc ngủ', 'Cân nặng', 'Nước', 'Muối'].map((l) => input(l).placeholder))
      .toEqual(['Vd: 10.000–12.000', 'Vd: Từ 7 giờ', 'Vd: Giảm 0,2–0,3 kg/tuần', 'Vd: 3 lít', 'Vd: Từ 5 gram']);
    expect(input('Cân nặng').maxLength).toBe(200);
    expect(input('Nước').classList.contains('big')).toBe(true);
  });

  // @BR-f05b-thuc-don-chi-tieu-036: "10.000–12.000" → khoảng có cả từ và đến
  it('parses a typed target into the model and reports valid', async () => {
    const { change, component, valid } = await setup();

    await change('Chỉ tiêu bước mỗi ngày', '10.000–12.000');

    expect(component.targets().steps).toEqual({ kind: 'Range', from: 10000, to: 12000 });
    expect(valid.at(-1)).toBe(true);
  });

  // @BR-f05b-thuc-don-chi-tieu-036: chữ không đọc được → lỗi ngay dưới ô, không đổi model, chặn lưu
  it('shows the parse error under the field, keeps the typed text and reports invalid', async () => {
    const { change, component, valid, errorOf, input } = await setup();

    await change('Muối', 'khoảng 5 gram');

    const parsed = parseTarget('salt', 'khoảng 5 gram');
    expect(parsed.ok).toBe(false);
    expect(errorOf('Muối')).toBe(parsed.ok ? '' : parsed.error);
    expect(input('Muối').value).toBe('khoảng 5 gram');
    expect(component.targets().salt).toBeNull();
    expect(valid.at(-1)).toBe(false);

    await change('Muối', '');
    expect(errorOf('Muối')).toBeUndefined();
    expect(valid.at(-1)).toBe(true);
  });

  // @BR-f05b-thuc-don-chi-tieu-035: model → chữ theo đúng mẫu formatTarget
  it('writes the saved targets back as text', async () => {
    const sleep = { kind: 'AtLeast' as const, from: 7, to: null };
    const water = { kind: 'Exact' as const, from: 3, to: null };
    const { input } = await setup({ ...EMPTY, sleep, water, weight: 'Giảm 0,2–0,3 kg/tuần' });

    expect(input('Giấc ngủ').value).toBe(formatTarget('sleep', sleep));
    expect(input('Nước').value).toBe(formatTarget('water', water));
    expect(input('Cân nặng').value).toBe('Giảm 0,2–0,3 kg/tuần');
    expect(input('Chỉ tiêu bước mỗi ngày').value).toBe('');
  });

  // @BR-f05b-thuc-don-chi-tieu-042: cân nặng là chữ tự do; trống → null
  it('keeps the weight target as free text', async () => {
    const { change, component } = await setup();

    await change('Cân nặng', 'Giảm 0,2–0,3 kg/tuần');
    expect(component.targets().weight).toBe('Giảm 0,2–0,3 kg/tuần');
    await change('Cân nặng', '   ');
    expect(component.targets().weight).toBeNull();
  });

  // @BR-f05b-thuc-don-chi-tieu-043 @BR-f05b-thuc-don-chi-tieu-045 @BR-f05b-thuc-don-chi-tieu-046
  it('lists the five check-in metrics, ticks the chosen ones and keeps the fixed order when toggling', async () => {
    const { el, checkbox, render, component } = await setup();

    expect(el.querySelector('legend')?.textContent?.trim()).toBe('Học viên check-in hằng ngày');
    expect([...el.querySelectorAll('fieldset.checkin label')].map((l) => [l.textContent?.trim(), l.querySelector('input')!.checked])).toEqual([
      ['Cân nặng', true], ['Bước', true], ['Ngủ', true], ['Tuân thủ tập và ăn', true], ['Vòng eo (mỗi tuần)', false],
    ]);

    checkbox('Vòng eo (mỗi tuần)').click();
    await render();
    checkbox('Cân nặng').click();
    await render();
    expect(component.checkInMetrics()).toEqual(['Steps', 'Sleep', 'Adherence', 'Waist']);
  });

  it('shows a server error next to its field', async () => {
    const { fixture, render, errorOf } = await setup();

    fixture.componentRef.setInput('serverErrors', { water: 'Chỉ tiêu nước không được âm.' });
    await render();

    expect(errorOf('Nước')).toBe('Chỉ tiêu nước không được âm.');
  });

  it('disables every control while disabled', async () => {
    const { el } = await setup(EMPTY, DEFAULT_METRICS, true);

    expect(el.querySelector<HTMLFieldSetElement>('fieldset.edit-area')!.disabled).toBe(true);
  });
});
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — `Failed to resolve import "./targets-editor.component"`.

- [ ] **Step 3: Viết `targets-editor.component.{ts,html,scss}`**

`frontend/projects/admin/src/app/plans/targets-editor.component.ts`:
```ts
import { ChangeDetectionStrategy, Component, input, linkedSignal, model, output, signal } from '@angular/core';
import { CHECKIN_METRICS, CheckInMetricCode, TargetsModel } from './plan.models';
import { TargetField, formatTarget, parseTarget } from './target-text';

export type TargetsField = TargetField | 'weight';
type Texts = Record<TargetsField, string>;

interface FieldDef { key: TargetsField; id: string; label: string; placeholder: string; }
// Prototype AdSoanGiaoAn nhánh isCI: id st / sl / kgm; "Nước", "Muối" là suy ra (OQ-21)
const FIELDS: readonly FieldDef[] = [
  { key: 'steps', id: 'st', label: 'Chỉ tiêu bước mỗi ngày', placeholder: 'Vd: 10.000–12.000' },
  { key: 'sleep', id: 'sl', label: 'Giấc ngủ', placeholder: 'Vd: Từ 7 giờ' },
  { key: 'weight', id: 'kgm', label: 'Cân nặng', placeholder: 'Vd: Giảm 0,2–0,3 kg/tuần' },
  { key: 'water', id: 'nuoc', label: 'Nước', placeholder: 'Vd: 3 lít' },
  { key: 'salt', id: 'muoi', label: 'Muối', placeholder: 'Vd: Từ 5 gram' },
];

/** Tab "Check-in và chỉ tiêu" (prototype AdSoanGiaoAn nhánh isCI). Đọc/viết chữ chỉ tiêu bằng target-text.ts (Task 6: đọc chữ + kiểm luật số BR-036…041 cùng câu báo với server, nhận cả '-' thường giữa hai số); server kiểm lại BR-035…046. */
@Component({
  selector: 'app-targets-editor',
  templateUrl: './targets-editor.component.html',
  styleUrl: './targets-editor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TargetsEditorComponent {
  readonly targets = model.required<TargetsModel>();
  readonly checkInMetrics = model.required<CheckInMetricCode[]>();
  readonly disabled = input(false);
  /** Lỗi `target.*` của server theo `extensions.field`. */
  readonly serverErrors = input<Partial<Record<TargetsField, string>>>({});
  /** false khi còn ô chữ không đọc được → phase-editor chặn "Lưu nháp". */
  readonly valid = output<boolean>();

  protected readonly fields = FIELDS;
  protected readonly metrics = CHECKIN_METRICS;
  private readonly parseErrors = signal<Partial<Record<TargetField, string>>>({});

  /** Chữ trong ô: ô đang lỗi giữ chữ coach gõ; ô khác viết lại từ model theo đúng mẫu (formatTarget). */
  protected readonly texts = linkedSignal<{ t: TargetsModel; e: Partial<Record<TargetField, string>> }, Texts>({
    source: () => ({ t: this.targets(), e: this.parseErrors() }),
    computation: ({ t, e }, previous) => {
      const text = (f: TargetField) => (e[f] !== undefined && previous ? previous.value[f] : formatTarget(f, t[f]));
      return { steps: text('steps'), sleep: text('sleep'), water: text('water'), salt: text('salt'), weight: t.weight ?? '' };
    },
  });

  protected errorFor(key: TargetsField): string | undefined {
    return (key === 'weight' ? undefined : this.parseErrors()[key]) ?? this.serverErrors()[key];
  }

  protected onChange(key: TargetsField, value: string): void {
    if (key === 'weight') {
      // @BR-f05b-thuc-don-chi-tieu-042: chữ tự do (maxlength 200, server kiểm lại); @BR-f05b-thuc-don-chi-tieu-035: trống = không đặt
      this.targets.set({ ...this.targets(), weight: value.trim() || null });
      return;
    }
    // @BR-f05b-thuc-don-chi-tieu-036 … 041: đọc "8000", "10.000–12.000", "Từ 7 giờ", "2,5 lít"; chữ khác → lỗi dưới ô
    const parsed = parseTarget(key, value);
    this.texts.update((t) => ({ ...t, [key]: value }));
    const errors = { ...this.parseErrors() };
    if (parsed.ok) {
      delete errors[key];
      this.parseErrors.set(errors);
      this.targets.set({ ...this.targets(), [key]: parsed.value });
    } else {
      errors[key] = parsed.error;
      this.parseErrors.set(errors);
    }
    this.valid.emit(Object.keys(errors).length === 0);
  }

  // @BR-f05b-thuc-don-chi-tieu-043: tập con (có thể rỗng), giữ thứ tự cố định CHECKIN_METRICS
  protected toggle(code: CheckInMetricCode, checked: boolean): void {
    const chosen = new Set(this.checkInMetrics());
    if (checked) chosen.add(code);
    else chosen.delete(code);
    this.checkInMetrics.set(CHECKIN_METRICS.filter((m) => chosen.has(m.code)).map((m) => m.code));
  }
}
```

`frontend/projects/admin/src/app/plans/targets-editor.component.html`:
```html
<section class="ci" aria-label="Check-in và chỉ tiêu"><fieldset class="edit-area" [disabled]="disabled()">
  @for (f of fields; track f.key) {
    <div class="field">
      <label [for]="f.id">{{ f.label }}</label>
      <input [id]="f.id" class="big" [attr.maxlength]="f.key === 'weight' ? 200 : null" [placeholder]="f.placeholder" [value]="texts()[f.key]"
             [attr.aria-invalid]="errorFor(f.key) ? 'true' : null" (change)="onChange(f.key, $any($event.target).value)">
      @if (errorFor(f.key); as e) {
        <p class="err" role="alert">{{ e }}</p>
      }
    </div>
  }
  <fieldset class="checkin">
    <legend>Học viên check-in hằng ngày</legend>
    @for (m of metrics; track m.code) {
      <label><input type="checkbox" [checked]="checkInMetrics().includes(m.code)" (change)="toggle(m.code, $any($event.target).checked)">{{ m.label }}</label>
    }
  </fieldset>
</fieldset></section>
```

`frontend/projects/admin/src/app/plans/targets-editor.component.scss`:
```scss
// Giá trị nguyên văn prototype AdSoanGiaoAn nhánh isCI (padding 22 thắng 16px 18px vì khai báo sau).
:host { display: block; }
:host([hidden]) { display: none; } // phase-editor giữ editor sống khi ở tab khác (giữ chữ đang lỗi)
.ci { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 22px; }
.edit-area { border: 0; padding: 0; margin: 0; min-width: 0; display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 14px; }
.field { display: flex; flex-direction: column; gap: 6px; }
.field > label { font-size: 14px; font-weight: 600; }
.big { box-sizing: border-box; width: 100%; height: 48px; border-radius: 14px; border: 1px solid var(--field); background: var(--surface);
  color: var(--ink); padding: 0 14px; font: inherit; font-size: 15px; }
.big[aria-invalid="true"] { border-color: var(--alert); }
.err { margin: 0; font-size: 13px; color: var(--alert); }
.checkin { grid-column: 1 / -1; margin: 0; border: 1px solid var(--line); border-radius: 14px; padding: 12px 14px; display: flex; flex-wrap: wrap;
  gap: 14px; }
.checkin legend { font-size: 14px; font-weight: 600; padding: 0 6px; }
.checkin label { display: flex; gap: 8px; align-items: center; font-size: 14px; }
.checkin input { accent-color: var(--primary); width: 18px; height: 18px; }
```

- [ ] **Step 4: Chạy — kỳ vọng PASS (targets-editor)**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: PASS — `TargetsEditorComponent` 8 test xanh; spec Task 8 và cũ xanh.

- [ ] **Step 5: Viết spec tab "Check-in và chỉ tiêu" trong `phase-editor.component.spec.ts`**

`frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts`:

1. Import — thêm `import { formatTarget, parseTarget } from './target-text';`.

2. Test đầu tiên — tablist đủ 4 tab đúng `steps` của prototype:
```ts
    expect(tabs('Phần giáo án').map((t) => [t.textContent?.trim(), t.getAttribute('aria-selected')])).toEqual([
      ['Tổng quan phase', 'false'],
      ['Lịch và buổi tập', 'true'],
      ['Dinh dưỡng', 'false'],
      ['Check-in và chỉ tiêu', 'false'],
    ]);
```

3. Thêm cuối `describe('PhaseEditorComponent')`:
```ts
  describe('tab Check-in và chỉ tiêu', () => {
    type Setup = Awaited<ReturnType<typeof setup>>;
    const openCheckIn = async (s: Setup) => {
      s.tab('Phần giáo án', 'Check-in và chỉ tiêu').click();
      await s.render();
    };
    const field = (s: Setup, label: string) => {
      const l = [...s.el.querySelectorAll<HTMLLabelElement>('app-targets-editor .field > label')].find((x) => x.textContent?.trim() === label)!;
      return s.q<HTMLInputElement>(`#${l.htmlFor}`);
    };
    const change = async (s: Setup, label: string, value: string) => {
      const input = field(s, label);
      input.value = value;
      input.dispatchEvent(new Event('change'));
      await s.render();
    };
    const metric = (s: Setup, label: string) =>
      [...s.el.querySelectorAll('app-targets-editor fieldset.checkin label')].find((x) => x.textContent?.trim() === label)!
        .querySelector('input') as HTMLInputElement;
    const steps = { kind: 'Range' as const, from: 10000, to: 12000 };

    // @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-043 + NFR-f05b-thuc-don-chi-tieu-004
    it('shows the targets and check-in metrics, marks dirty and sends them with "Lưu nháp"', async () => {
      const s = await setup(phase({
        targets: { steps, sleep: null, water: null, salt: null, weight: null },
        checkInMetrics: [{ code: 'Weight', frequency: 'Daily' }, { code: 'Waist', frequency: 'Weekly' }],
      }));
      await openCheckIn(s);

      expect(field(s, 'Chỉ tiêu bước mỗi ngày').value).toBe(formatTarget('steps', steps));
      expect([metric(s, 'Cân nặng').checked, metric(s, 'Bước').checked, metric(s, 'Vòng eo (mỗi tuần)').checked]).toEqual([true, false, true]);
      expect(s.component.hasUnsavedChanges()).toBe(false);

      await change(s, 'Nước', '3 lít');
      metric(s, 'Vòng eo (mỗi tuần)').click();
      await s.render();
      expect(s.component.hasUnsavedChanges()).toBe(true);

      s.button('Lưu nháp')!.click();
      const water = parseTarget('water', '3 lít');
      expect(s.http.expectOne({ method: 'PUT', url: PHASE }).request.body).toMatchObject({
        targets: { steps, sleep: null, water: water.ok ? water.value : 'không đọc được', salt: null, weight: null },
        checkInMetrics: ['Weight'],
      });
    });

    // @BR-f05b-thuc-don-chi-tieu-036: chữ không đọc được thì chưa lưu
    it('does not save while a target cannot be read and opens the tab', async () => {
      const s = await setup();
      await openCheckIn(s);
      await change(s, 'Muối', 'khoảng 5 gram');
      s.tab('Phần giáo án', 'Lịch và buổi tập').click();
      await s.render();

      s.button('Lưu nháp')!.click();
      await s.render();

      s.http.expectNone({ method: 'PUT', url: PHASE });
      expect(s.tab('Phần giáo án', 'Check-in và chỉ tiêu').getAttribute('aria-selected')).toBe('true');
      expect(s.q('.msg[role="alert"]').textContent?.trim()).toBe('Sửa chỉ tiêu chưa hợp lệ trước khi lưu.');
    });

    // @BR-f05b-thuc-don-chi-tieu-037: lỗi target.* của server đặt cạnh ô theo extensions.field
    it('puts a target.* server error next to its field', async () => {
      const s = await setup();
      await openCheckIn(s);

      s.button('Lưu nháp')!.click(); // web đã kiểm (Task 6 parseTarget) nhưng server vẫn kiểm lại — giả lập server trả lỗi cho ô Nước
      s.http.expectOne({ method: 'PUT', url: PHASE }).flush(
        { title: 'Chỉ tiêu nước không được âm.', status: 400, code: 'target.negative', field: 'water' },
        { status: 400, statusText: 'Bad Request' });
      await s.render();

      expect(field(s, 'Nước').parentElement!.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Chỉ tiêu nước không được âm.');
      expect(s.tab('Phần giáo án', 'Check-in và chỉ tiêu').getAttribute('aria-selected')).toBe('true');
    });

    // NFR-f05b-thuc-don-chi-tieu-003: phase có trước F05b (chỉ tiêu trống, 4 chỉ số mặc định) mở được
    it('opens a phase without targets with the four default metrics ticked', async () => {
      const s = await setup(phase({
        targets: { steps: null, sleep: null, water: null, salt: null, weight: null },
        checkInMetrics: ['Weight', 'Steps', 'Sleep', 'Adherence'].map((code) => ({ code: code as 'Weight', frequency: 'Daily' as const })),
      }));
      await openCheckIn(s);

      expect(['Chỉ tiêu bước mỗi ngày', 'Giấc ngủ', 'Cân nặng', 'Nước', 'Muối'].map((l) => field(s, l).value)).toEqual(['', '', '', '', '']);
      expect(metric(s, 'Vòng eo (mỗi tuần)').checked).toBe(false);
      expect(metric(s, 'Tuân thủ tập và ăn').checked).toBe(true);
    });

    it('disables the tab when the student has ended coaching', async () => {
      const s = await setup(phase(), 'Ended');
      await openCheckIn(s);

      expect(s.q<HTMLFieldSetElement>('app-targets-editor fieldset.edit-area').disabled).toBe(true);
    });
  });
```

- [ ] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — test đầu (4 tab) và 5 test "tab Check-in và chỉ tiêu" fail: không có tab "Check-in và chỉ tiêu".

- [ ] **Step 7: Nối tab "Check-in và chỉ tiêu" vào `phase-editor`**

`frontend/projects/admin/src/app/plans/phase-editor.component.ts`:

1. Import — thêm:
```ts
import { HttpErrorResponse } from '@angular/common/http';
import { TargetsEditorComponent, TargetsField } from './targets-editor.component';
```
và gộp `CheckInMetricCode, TargetsModel` vào khối import từ `'./plan.models'`.

2. `DraftPhase` — thêm 2 trường cuối:
```ts
  targets: TargetsModel;
  checkInMetrics: CheckInMetricCode[];
```

3. `type Tab` — đổi thành:
```ts
type Tab = 'tong' | 'lich' | 'dd' | 'ci';
```

4. `toDraft` — thêm vào object trả về (sau `supplements: …`):
```ts
    targets: { ...p.targets },
    checkInMetrics: p.checkInMetrics.map((c) => c.code),
```

5. `toBody` — thêm vào object trả về (sau `supplements: …`):
```ts
    // @BR-f05b-thuc-don-chi-tieu-035 … 042 (server kiểm lại); @BR-f05b-thuc-don-chi-tieu-043: tập con theo thứ tự cố định
    targets: { ...d.targets, weight: d.targets.weight?.trim() || null },
    checkInMetrics: d.checkInMetrics,
```

6. `@Component` — `imports: [RouterLink, MenuEditorComponent, SupplementsEditorComponent, TargetsEditorComponent],`.

7. Trong class — thêm signal (cạnh `original`):
```ts
  /** false khi targets-editor còn ô chữ không đọc được. */
  protected readonly targetsValid = signal(true);
  /** Lỗi target.* của lần lưu gần nhất, theo extensions.field. */
  protected readonly targetErrors = signal<Partial<Record<TargetsField, string>>>({});
```

8. Thêm method (sau `pinMenu`):
```ts
  // NFR-f05b-thuc-don-chi-tieu-004: thay đổi ở tab Check-in và chỉ tiêu đi qua draft → dirty → guard/beforeunload hỏi
  protected setTargets(targets: TargetsModel): void {
    this.targetErrors.set({});
    this.edit((d) => {
      d.targets = targets;
    });
  }

  protected setCheckInMetrics(metrics: CheckInMetricCode[]): void {
    this.edit((d) => {
      d.checkInMetrics = metrics;
    });
  }
```

9. `save()` — sau khối kiểm lượng món (Task 8) và trước `this.busy.set(true);` thêm:
```ts
    if (!this.targetsValid()) {
      this.tab.set('ci');
      this.error.set('Sửa chỉ tiêu chưa hợp lệ trước khi lưu.');
      return;
    }
    this.targetErrors.set({});
```
và trong `catch (error)` của `save()`, thay nhánh `else this.error.set(…)` bằng:
```ts
      else {
        this.error.set(problemTitle(error, 'Không lưu được. Vui lòng thử lại.'));
        // @BR-f05b-thuc-don-chi-tieu-036 … 042: lỗi target.* đặt cạnh ô theo extensions.field
        const field = error instanceof HttpErrorResponse ? error.error?.field : undefined;
        if (problemCode(error)?.startsWith('target.') && typeof field === 'string') {
          this.targetErrors.set({ [field as TargetsField]: problemTitle(error, '') });
          this.tab.set('ci');
        }
      }
```

10. `apply(p)` — thêm `this.targetErrors.set({}); this.targetsValid.set(true);` (sau lưu/tải lại, ô đọc lại từ DTO).

`frontend/projects/admin/src/app/plans/phase-editor.component.html`:

1. Tablist — thêm sau chip "Dinh dưỡng":
```html
    <button type="button" role="tab" class="chip" [attr.aria-selected]="tab() === 'ci'" (click)="tab.set('ci')">Check-in và chỉ tiêu</button>
```

2. Thêm sau khối `@if (tab() === 'dd') { … }` (vẫn trong `@if (draft(); as d)`):
```html
  <app-targets-editor [hidden]="tab() !== 'ci'" [targets]="d.targets" (targetsChange)="setTargets($event)" [checkInMetrics]="d.checkInMetrics"
                      (checkInMetricsChange)="setCheckInMetrics($event)" [disabled]="busy() || readOnly()"
                      [serverErrors]="targetErrors()" (valid)="targetsValid.set($event)" />
```

> Khác 3 tab kia (`@if`), `targets-editor` luôn được dựng và chỉ ẩn bằng `[hidden]` (scss của nó có `:host([hidden]) { display: none; }`): chữ coach gõ sai và lỗi dưới ô phải còn khi coach đổi tab rồi bấm "Lưu nháp" (bị chặn, mở lại tab này) — nếu dựng lại, ô lỗi sẽ hiện chữ chuẩn của model và `targetsValid` kẹt ở false.

- [ ] **Step 8: Chạy — kỳ vọng PASS (unit + build)**

Run: `cd frontend && npm run test:ci`
Expected: PASS — `TargetsEditorComponent` 8, `PhaseEditorComponent` (F05a + 6 "tab Dinh dưỡng" + 5 "tab Check-in và chỉ tiêu"), `MenuEditorComponent` 15, `SupplementsEditorComponent` 4, `food-swap` 25, `target-text`/`nutrition-math`/`menu-diff` của Task 3/4/6; shared + client xanh.
Run: `cd frontend && npx ng build admin`
Expected: build thành công.
Run (không phá @web đã có):
```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
cd frontend && npm run e2e
```
Expected: mọi scenario `@web` passed (gồm 14 pickle F05b của Task 8 và 4 pickle F05a — tab "Lịch và buổi tập" không đổi), không `ambiguous`.

- [ ] **Step 9: Kiểm tay (bắt buộc trước khi coi là xong)**

Compose đang chạy (`docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --wait`). Ghi kết quả từng mục vào báo cáo task.

1. **So giao diện** ở **390px** và **1280px** với prototype `docs/duobexiuuu-coaching-design.html` page `AdSoanGiaoAn` (bấm tab "Dinh dưỡng" và "Check-in và chỉ tiêu" của prototype; giá trị tham chiếu trong `.kv/sdd/proto/AdSoanGiaoAn.md` — tạo lại bằng `node .kv/sdd/proto/extract.cjs docs/duobexiuuu-coaching-design.html AdSoanGiaoAn` nếu thiếu):
   - Tab "Dinh dưỡng": card radius 12 padding 20; H2 "Thực đơn theo bữa" Barlow 800 28px; nút "Chốt làm thực đơn gốc" / "Về thực đơn gốc" 36px viền `--field` 13px/600; câu dẫn 14px `--ink2` đúng chữ; 4 ô KPI nền `--bg` radius 12 padding 12px 14px, số Barlow 800 30px `--navInk`, đơn vị 12px; bảng `min-width: 760px` khung `--line` radius 12 cuộn ngang trong khung ở 390px (trang không cuộn ngang); `th` 13px/500 `--muted`; hàng bữa nền `--bg` (bữa có món bị bỏ: `--soft` + "Có món bị bỏ so với thực đơn gốc"); ô giờ 34px; ô lượng 64px canh phải; select 240–360px; dòng khác gốc nền `--soft`; "Thêm món:" + 5 nút "+ Đạm" … "+ Rau" 36px; hàng "Tổng {bữa}" và `tfoot` "Tổng" 700; số luôn 1 chữ số thập phân, dấu phẩy ("46,0").
   - Section "Thực phẩm bổ sung" (suy ra): 4 nhóm Pre-workout / Post-workout ("Chỉ ngày tập") / Vitamin / Vi chất ("Hằng ngày"), h3 17px/700, nhãn pill `--soft`/`--navInk`; ở 390px ô Tên chiếm cả dòng, Liều dùng / Thời điểm 2 cột.
   - Tab "Check-in và chỉ tiêu": card padding 22, lưới `repeat(auto-fit, minmax(220px, 1fr))` gap 14 (1 cột ở 390px); 5 ô 48px radius 14 font 15px nhãn 14px/600; fieldset "Học viên check-in hằng ngày" radius 14 padding 12px 14px, 5 checkbox 18px `accent-color: var(--primary)`; nhập "khoảng 5 gram" ở Muối rồi Tab → lỗi đỏ dưới ô; nhập "10000-12000" ở bước rồi Tab → ô viết lại theo mẫu `formatTarget`.
   - Học viên Đã kết thúc: mọi ô/nút ở 2 tab tắt (như tab F05a).
   - 390px: H1 38px; 1280px: H1 43px; 4 chip tab xuống dòng gọn, không cuộn ngang trang.
2. **Rời trang khi còn thay đổi** (`NFR-f05b-thuc-don-chi-tieu-004`): sửa một lượng ở tab "Dinh dưỡng" → bấm link rail "Hồ sơ" → hộp xác nhận "Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?"; huỷ → ở lại; F5 → trình duyệt hỏi. Lặp lại với một ô chỉ tiêu và một checkbox check-in; lặp lại sau khi bấm "Chốt làm thực đơn gốc" (chưa lưu).
3. **Phase có trước v0.8.0** (`NFR-f05b-thuc-don-chi-tieu-003`): mở một phase nháp do e2e F05a tạo trước khi Liquibase chạy v0.8.0 (hoặc tạo phase bằng image API cũ rồi nâng compose) → tab "Dinh dưỡng" hiện thực đơn trống ("Thực đơn chưa có bữa. Bấm Thêm bữa để bắt đầu."), "Về thực đơn gốc" tắt; tab "Check-in và chỉ tiêu" 5 ô trống, tick sẵn 4 chỉ số (không tick Vòng eo); "Lưu nháp" không đổi gì → 200.
4. **Đo p95** (`NFR-f05b-thuc-don-chi-tieu-001`): phase 52 tuần × 7 buổi × 12 bài + 8 bữa × 15 món + thực đơn gốc cùng cỡ + 20 thực phẩm bổ sung + đủ chỉ tiêu; `GET` và `PUT` phase mỗi loại 50 lần; p95 (giá trị thứ 48/50 sau khi sắp) < 0,5 s. Script chạy tay, đặt ngoài repo (scratchpad), không commit — `perf-f05b.mjs`:
```js
// node perf-f05b.mjs   (Node ≥ 18; compose đang chạy; gọi API trực tiếp cổng 8080)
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

const student = await call('POST', '/api/admin/students', { fullName: 'Perf F05b', email: `perf.f05b+${Date.now()}@example.com` });
const startDate = new Date(Date.now() + 7 * 3600_000).toISOString().slice(0, 10);
const info = { name: 'Perf 52 tuần + thực đơn', startDate, weeks: 52, sessionsPerWeek: 7, goal: null, scheduleNote: null };
let phase = await call('POST', `/api/admin/students/${student.id}/phases`, info);
const exercises = (await call('GET', '/api/admin/exercises')).slice(0, 12);
const foods = (await call('GET', '/api/admin/foods')).filter((f) => !f.isHidden && f.unit === 'Gram').slice(0, 15);
if (exercises.length < 12 || foods.length < 15) throw new Error('Cần ≥ 12 bài và ≥ 15 thực phẩm gram không ẩn trong thư viện');
const sessions = Array.from({ length: 7 }, (_, d) => ({
  id: null, name: `Buổi ${d + 1}`, type: 'FULL BODY', muscleGroups: null, durationMinutes: 60, note: null, weekday: d,
  exercises: exercises.map((e) => ({ id: null, exerciseId: e.id, sets: 3, reps: '8-10', rir: '1-2', rpe: null, restSeconds: 120, note: 'Ghi chú perf' })),
}));
const meals = Array.from({ length: 8 }, (_, m) => ({
  id: null, originalMealId: null, name: `Bữa ${m + 1}`, startTime: `${String(6 + 2 * m).padStart(2, '0')}:00`, endTime: `${String(6 + 2 * m).padStart(2, '0')}:30`,
  items: foods.map((f, i) => ({ id: null, originalItemId: null, foodId: f.id, quantity: 50 + i })),
}));
const groups = ['PreWorkout', 'PostWorkout', 'Vitamin', 'Micronutrient'];
const supplements = Array.from({ length: 20 }, (_, i) => ({ name: `Bổ sung ${i + 1}`, dose: '1 viên', group: groups[i % 4], timing: 'Sau bữa sáng' }));
const targets = {
  steps: { kind: 'Range', from: 10000, to: 12000 }, sleep: { kind: 'AtLeast', from: 7, to: null }, water: { kind: 'Exact', from: 3, to: null },
  salt: { kind: 'AtLeast', from: 5, to: null }, weight: 'Giảm 0,2–0,3 kg/tuần',
};
const checkInMetrics = ['Weight', 'Steps', 'Sleep', 'Adherence', 'Waist'];
phase = await call('PUT', `/api/admin/phases/${phase.id}`,
  { ...info, sessions, meals, pinOriginalMenu: true, supplements, targets, checkInMetrics, version: phase.version });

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
  const cur = await call('GET', `/api/admin/phases/${phase.id}`); // version mới nhất, không tính vào thời gian PUT
  const body = {
    ...info, version: cur.version, targets, checkInMetrics, pinOriginalMenu: false,
    sessions: cur.sessions.map((s) => ({ ...s, exercises: s.exercises.map((e) => ({ ...e, rpe: null })) })),
    meals: cur.menu.meals.map((m) => ({
      id: m.id, originalMealId: m.originalMealId, name: m.name, startTime: m.startTime.slice(0, 5), endTime: m.endTime.slice(0, 5),
      items: m.items.map((x) => ({ id: x.id, originalItemId: x.originalItemId, foodId: x.foodId, quantity: x.quantity })),
    })),
    supplements: cur.supplements.map(({ name, dose, group, timing }) => ({ name, dose, group, timing })),
  };
  const t = performance.now();
  await call('PUT', `/api/admin/phases/${phase.id}`, body);
  puts.push(performance.now() - t);
}
report('PUT phase', puts);
```
Expected: `GET phase … p95=<500ms` và `PUT phase … p95=<500ms`. Nếu vượt: ghi số đo vào báo cáo và mở follow-up (không đổi plan) — kiểm `AsSplitQuery` và index `IX_PhaseMealItems_MealId`, `IX_PhaseOriginalMealItems_OriginalMealId` trước.

- [ ] **Step 10: Commit**

```bash
git add frontend/projects/admin/src/app/plans/targets-editor.component.ts frontend/projects/admin/src/app/plans/targets-editor.component.html \
  frontend/projects/admin/src/app/plans/targets-editor.component.scss frontend/projects/admin/src/app/plans/targets-editor.component.spec.ts \
  frontend/projects/admin/src/app/plans/phase-editor.component.ts frontend/projects/admin/src/app/plans/phase-editor.component.html \
  frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts
git commit -m "$(cat <<'EOF'
feat(admin): tab Check-in và chỉ tiêu trong Soạn phase

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```
