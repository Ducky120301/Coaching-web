---
doc-id: 2026-12-23-f15-import-giao-an-claude
status: ready
---

# F15 — Import giáo án từ file Claude: Implementation Plan

> Frontmatter `status: draft | ready` is the gate (exec-plan requires spec + tech-design + plan to all be `ready`). The user marks Ready after reviewing the plan.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Coach nạp trang HTML giáo án Claude vào hồ sơ một học viên, xem trước + tự quyết mọi tên chưa khớp thư viện và mọi giá trị hệ thống không nhận, rồi tạo các phase Nháp "tất cả hoặc không" (BR-f15-import-giao-an-claude-001→031, NFR-f15-import-giao-an-claude-001→003).

**Architecture:** Hai endpoint không trạng thái (`preview`, `create`) cùng nhận lại file + `decisions` (ADR-f15-import-giao-an-claude-001). Lõi dùng chung là các hàm thuần trong `backend/src/Coaching.Application/Plans/Import/`: `ClaudePlanReader` (đọc khối JSON `id="plan"`) → `ImportLibraryIndex` (3 truy vấn thư viện) → `PlanImportAnalyzer` (dựng `SavePhaseCommand` cho từng phase + tên chưa khớp + vấn đề cần xác nhận + vi phạm từ `ImportPhaseChecks`), gợi ý giá trị ở `ImportSuggestions`. `create` phân tích lại với thư viện mới nhất rồi tạo bằng `Phase.CreateDraft` + `PhaseContentWriter.ApplyAsync` trong một `ExecuteInTransactionAsync` (ADR-f15-import-giao-an-claude-002). Web admin có trang riêng `/hoc-vien/:id/giao-an/import` (ADR-f15-import-giao-an-claude-009). Không đổi schema.

**Tech Stack:** .NET 10, EF Core 10, SQL Server 2022, xUnit, Reqnroll.xUnit, System.Text.Json · Angular (zoneless, standalone, Signals), Vitest · CucumberJS + Playwright (e2e `@web`).

## Global Constraints

Chép nguyên văn từ CLAUDE.md / spec / tech-design — mọi task ngầm bao gồm mục này.

- Làm trên nhánh `main`, không worktree, không JIRA. Không push. **Không bao giờ commit `.kv/`, `database/tools/`, `docs/FORM…xlsx`, `docs/testing/*`** (chỉ `git add` đúng các path của task).
- Dependency rule (CLAUDE.md): "`Api → Application → Domain`; `Infrastructure → Application, Domain`. Domain **không** tham chiếu EF Core, ASP.NET hay bất kỳ package hạ tầng nào." Không thêm package NuGet/npm mới.
- `BR-f15-import-giao-an-claude-002`: "File import lớn hơn 5 MB bị từ chối toàn bộ." (`ClaudePlanReader.MaxBytes = 5 * 1024 * 1024`).
- `ADR-f15-import-giao-an-claude-003`: "Đọc file như văn bản UTF-8, lấy nội dung thẻ `<script type="application/json" id="plan">` đầu tiên bằng tìm chuỗi (không dùng thư viện HTML, không chạy gì), parse bằng `System.Text.Json` vào record `ClaudePlanFile`; trường lạ bỏ qua."
- `NFR-f15-import-giao-an-claude-001` (Security): "Nội dung file chỉ được đọc như dữ liệu: không chạy script, không tải tài nguyên ngoài nào ghi trong file; văn bản lấy từ file hiển thị lại cho coach không được thực thi như mã." Tech-design §5: "web hiển thị chuỗi qua binding Angular (escape mặc định), không `innerHTML`".
- `NFR-f15-import-giao-an-claude-002` (Security): "Coach chỉ import được cho học viên của mình và chỉ ánh xạ vào thư viện bài tập / thực phẩm của mình."
- `NFR-f15-import-giao-an-claude-003` (Performance): "Đọc và đối chiếu một file 5 MB, 2 phase, ~80 bài, ~50 món trả kết quả xem trước trong p95 < 3 giây; tạo phase p95 < 3 giây." → thư viện nạp 1 lần, 3 truy vấn (`ImportLibraryIndex.LoadAsync`).
- Tất cả hoặc không — `BR-f15-import-giao-an-claude-029`: "Import không tạo phase nào khi còn tên chưa khớp chưa xử lý, giá trị chưa xác nhận hoặc nhóm bổ sung chưa chọn ở bất kỳ phase được chọn nào." · `ADR-f15-import-giao-an-claude-002`: "… tất cả trong **một** `ExecuteInTransactionAsync`, một `SaveChanges`."
- Không tự tạo mục thư viện — `BR-f15-import-giao-an-claude-014`: "… import không tự tạo mục mới trong thư viện."
- Không lưu trạng thái — `ADR-f15-import-giao-an-claude-001`: "Hai bước không trạng thái: `preview` và `create` đều nhận lại **file + bản quyết định** (`decisions` JSON); `create` đọc lại file, áp quyết định, tính lại mọi vấn đề rồi mới tạo. Server không lưu bản import tạm." → KHÔNG Liquibase changeset, KHÔNG `dotnet ef migrations`.
- API (tech-design API Contracts): `POST /api/admin/students/{studentId}/phase-imports/preview` (200 `PlanImportPreviewDto`) và `POST /api/admin/students/{studentId}/phase-imports` (201 `{ phaseIds }`), `multipart/form-data`: `file` + `decisions` (JSON). Mã lỗi: `planimport.file_invalid` ("Không phải file giáo án Claude"), `planimport.file_too_large`, `planimport.phase_incomplete`, `planimport.no_phase_selected`, `planimport.start_required`, `planimport.unresolved`, `planimport.library_changed`, `planimport.invalid_content`; `student.not_found` (404), `phase.student_ended` (409).
- Id vấn đề (ADR-f15-import-giao-an-claude-004): đường dẫn ổn định `p{phase}.s{buổi}.e{bài}.sets|reps|rir|rest|note`, `p{phase}.m{bữa}.i{món}.qty`, `p{phase}.s{buổi}.type`, `p{phase}.target.steps|water|salt`, `p{phase}.sup.{thứ tự}.group` — chỉ số bắt đầu từ 0.
- Route web (ADR-f15-import-giao-an-claude-009): "Màn import là trang riêng `/hoc-vien/:id/giao-an/import` (không modal), mở từ nút thứ ba "Import file Claude" ở danh sách phase; file giữ trong bộ nhớ trình duyệt suốt các lần xem trước/tạo." Route đặt TRƯỚC `hoc-vien/:id/giao-an/:phaseId`.
- FE (CLAUDE.md): "Không hard-code mã màu trong component. Luôn dùng `var(--…)`." · "**Breakpoint duy nhất: 880px**" · "Tiếng Việt là ngôn ngữ UI duy nhất ở MVP. Định dạng ngày `dd/MM`" · "Accessibility giữ như prototype: `aria-current="page"` cho nav active, `aria-label` cho nav, `aria-hidden` cho icon trang trí." Prototype không có màn import → bố cục *(suy ra)* ghi trong comment, dùng token + pattern thẻ import F02 / danh sách phase.
- Quy ước code (CLAUDE.md): "Lỗi nghiệp vụ → `DomainException`/Result, map ra `ProblemDetails` (400/404/409). Không trả stack trace." · "Tuyệt đối không gọi `DateTime.Now` trong Domain/Application." Build bật `TreatWarningsAsErrors` + `Nullable` (cảnh báo nullable là lỗi).
- Annotation truy vết: comment `// @` + id BR/ADR đầy đủ của F15 (vd. `// @BR-f15-import-giao-an-claude-012`, `// @ADR-f15-import-giao-an-claude-005`), id NFR không có `@`, tại code thực thi rule/quyết định và trên test (TS dùng `// @…`). Mỗi id do đúng một task sở hữu (dòng Owns của task); task khác vẫn ghi comment id đó khi chạm.
- Tên test bắt đầu bằng mã (`BR012_…`, `ADR005_…`).
- Living doc `features/giao-an/soan/import-giao-an-claude.feature` đã khoá: KHÔNG đổi câu chữ scenario. Task 1 thêm dòng `    @ignore @chua-lam-f15` ngay trên mỗi dòng `Scenario`/`Scenario Outline` (54 dòng) để suite acceptance không đỏ khi chưa có step; Task 12/13/14 xoá dòng đó của scenario `@api` thuộc Rule mình phủ; Task 15 xoá dòng đó của 2 scenario `@web`. Reqnroll `missingOrPendingStepsOutcome: Error`; binding neo `^…$`, mỗi câu step đúng một binding. Cucumber e2e lọc `@web and not @manual and not @ignore`.
- Lệnh verify (máy ít RAM — chạy test **từng project một**, tuần tự; không chạy docker compose; integration/acceptance cần Docker cho Testcontainers):
  - `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import"`
  - `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseImport"`
  - `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "FullyQualifiedName~Giao_An.Soan.ImportGiao&Category!=web&Category!=manual"`
  - FE: `cd frontend && npx ng test admin --watch=false --include="**/plans/<spec>.spec.ts"`; tổng `npx ng test admin --watch=false && npx ng build admin`.
  - e2e: `cd frontend && npm run e2e -- --dry-run` (e2e thật chạy trên CI).
  - Truy vết: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-23-f15-import-giao-an-claude`.
- Commit message dạng `feat(api|admin-web|test): F15 T<N> …` (tiếng Việt), kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
  ```

### Điểm plan tự quyết khác / chi tiết hơn tech-design

1. Repository thiếu hàm liệt kê cả thư viện → thêm `IExerciseRepository.ListAllAsync` / `IFoodRepository.ListAllAsync` (kể cả mục ẩn, để biết lý do `hidden`) + implementation Infrastructure + fake test (Task 4).
2. `PlanImportIssueDto` thêm `phase`, `where`, `unit`, `confirmed`; `PlanImportViolationDto` thêm `message` (web cần nhóm theo phase và câu báo); thêm mã `planimport.decisions_invalid` (400) khi phần `decisions` không phải JSON đọc được.
3. Tên chưa quyết mà lúc tạo chỉ còn bản **ẩn** trong thư viện được báo là `planimport.library_changed` (BR-030: mục khớp lúc xem trước rồi bị ẩn); tên `missing`/`equipment`/`ambiguous` chưa quyết → `planimport.unresolved`. Thứ tự kiểm lúc tạo: `library_changed` → `unresolved` → `invalid_content`.
4. `PlanImportAnalyzer`, `ImportSuggestions`, `ImportPhaseChecks`, `ClaudePlanReader` là static (hàm thuần) → DI chỉ đăng ký 2 handler.
5. `ImportPhaseChecks` kiểm đúng danh sách ADR-007 (không kiểm tên/giờ bữa) — lỗi bữa vẫn do Domain chặn (DomainException 400, transaction huỷ) và chính lỗi đó dùng làm test "lỗi ở phase 2 thì không phase nào được tạo".
6. Ô chọn mục thư viện dùng `<select>` (gõ chữ để nhảy theo tên) với danh sách mục đang hiện; không có ô tìm riêng.
7. Ownership: BR-015 (bản chụp từ thư viện) và BR-029 (chặn tạo) thuộc task tạo phase (Task 9) — nơi rule được thực thi; Implementation Map gợi ý Task 3/5.

---

## File Structure

```
backend/src/Coaching.Domain/Exercises/IExerciseRepository.cs        M  Task 4 (ListAllAsync)
backend/src/Coaching.Domain/Foods/IFoodRepository.cs                M  Task 4 (ListAllAsync)
backend/src/Coaching.Infrastructure/Persistence/Repositories/
  ExerciseRepository.cs, FoodRepository.cs                          M  Task 4
backend/src/Coaching.Application/Plans/Import/
  ClaudePlanFile.cs            C  Task 1  (record + 2 converter)
  ClaudePlanReader.cs          C  Task 1
  PlanImportErrors.cs          C  Task 1; M Task 8, Task 9
  ImportSuggestions.cs         C  Task 2  (partial: liều, kiểu buổi, ghi chú)
  ImportSuggestions.Nutrition.cs C Task 3  (partial: lượng, chỉ tiêu, nhóm bổ sung, giờ ăn)
  ImportLibraryIndex.cs        C  Task 4
  PlanImportDtos.cs            C  Task 5 (violation); M Task 6 (mọi DTO + decisions)
  ImportPhaseChecks.cs         C  Task 5
  PlanImportAnalyzer.cs        C  Task 6; M Task 7
  PreviewPlanImport.cs         C  Task 8
  CreatePlanImport.cs          C  Task 9
backend/src/Coaching.Application/DependencyInjection.cs             M  Task 8, Task 9
backend/src/Coaching.Api/Controllers/Admin/PhaseImportsController.cs C Task 8; M Task 9
backend/tests/Coaching.TestSupport/ClaudePlanHtml.cs                C  Task 1
backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj M Task 1 (ref TestSupport)
backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs         M  Task 4
backend/tests/Coaching.Application.Tests/Plans/Import/*.cs          C  Task 1–9
backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseImport*.cs   C  Task 8, Task 9
backend/tests/Coaching.Acceptance/Support/PlanImportApi.cs          C  Task 12
backend/tests/Coaching.Acceptance/Steps/PlanImport*Steps.cs         C  Task 12, 13, 14
frontend/projects/admin/src/app/plans/plan.models.ts, plans.api.ts (+spec)   M Task 10
frontend/projects/admin/src/app/plans/phase-import.component.{ts,html,scss,spec.ts} C Task 11
frontend/projects/admin/src/app/plans/phase-list.component.ts (+spec)        M Task 11
frontend/projects/admin/src/app/app.routes.ts                                M Task 11
frontend/e2e/support/claude-plan.ts, e2e/support/world.ts, e2e/steps/phase-import.steps.ts  C/M Task 15
features/giao-an/soan/import-giao-an-claude.feature   M (chỉ thêm/xoá dòng `@ignore @chua-lam-f15`)
```

---

### Task 1: Đọc file giáo án Claude (khối JSON `id="plan"`)

**Files:**
- Create: `backend/src/Coaching.Application/Plans/Import/ClaudePlanFile.cs`
- Create: `backend/src/Coaching.Application/Plans/Import/ClaudePlanReader.cs`
- Create: `backend/src/Coaching.Application/Plans/Import/PlanImportErrors.cs`
- Create: `backend/tests/Coaching.TestSupport/ClaudePlanHtml.cs`
- Modify: `backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- Modify: `features/giao-an/soan/import-giao-an-claude.feature` (thêm dòng `@ignore @chua-lam-f15`)
- Test: `backend/tests/Coaching.Application.Tests/Plans/Import/ClaudePlanReaderTests.cs`

**Interfaces:**
- Consumes: `Coaching.Application.Common.Result<T>`, `Error`, `ErrorKind`; `Coaching.TestSupport.ImportWorkbook` (đã có).
- Produces:
  - `public static class ClaudePlanReader { public const long MaxBytes; public static Result<ClaudePlanFile> Read(byte[] content); }`
  - Records `ClaudePlanFile(ClaudePlanClient? Client, IReadOnlyList<ClaudePhase>? Phases)`, `ClaudePlanClient(string? StartDate)`, `ClaudePhase(string? Name, int? Weeks, int? N, string? Target, ClaudeSchedule? Schedule, IReadOnlyList<ClaudeSession>? Sessions, ClaudeTargets? Targets, ClaudeNutrition? Nutrition)`, `ClaudeSchedule(IReadOnlyList<string?>? Days, string? Note)`, `ClaudeSession(string? Key, string? Code, string? Name, string? Muscles, IReadOnlyList<ClaudeExercise>? Exercises)`, `ClaudeExercise(string? Name, string? Option, string? Sets, string? Reps, string? Rir, string? Rest, string? Bench, string? Grip, string? Note)`, `ClaudeTargets(string? Steps, string? Water, string? Salt)`, `ClaudeNutrition(IReadOnlyList<ClaudeMeal>? Meals, IReadOnlyList<ClaudeSupplementGroup>? SuppGroups)`, `ClaudeMeal(string? Name, IReadOnlyList<string?>? Time, IReadOnlyList<ClaudeMealItem>? Items)`, `ClaudeMealItem(string? Quantity, string? Name)`, `ClaudeSupplementGroup(string? Title, IReadOnlyList<ClaudeSupplement>? Items)`, `ClaudeSupplement(string? Name, string? Dose)`.
  - `PlanImportErrors.FileInvalid`, `PlanImportErrors.FileTooLarge`, `PlanImportErrors.PhaseIncomplete(int phase, string? phaseName, string reason)` (extensions `phase`, `phaseName`, `reason`); `PhaseIncompleteReasons.*`.
  - TestSupport `ClaudePlanHtml` (`Standard()`, `ClientName`, `StartDate`, `WithExtras`, `Phases`, `PhaseNames()`, `Exercises()`, `FoodsWithUnits()`, `ToJson()`, `ToHtml(string padding = "")`, `ToBytes()`, `ToBytes(int bytes)`, `WithoutPlanBlock()`, `BrokenPlanBlock()`) và static `ClaudePlan` (`StripOrder`, `Phase`, `Session`, `Exercise`, `Meal`, `SupplementGroup`, extension `AddSession`, `AddExercise`, `AddMeal`, `AddSupplementGroup`, `SetTargets`, `SessionNamed`, `ExerciseNamed`, `ClearMeals`, `ClearSupplementGroups`).

**Owns:** `@BR-f15-import-giao-an-claude-001`, `@BR-f15-import-giao-an-claude-002`, `@BR-f15-import-giao-an-claude-003`, `@BR-f15-import-giao-an-claude-004` | `@ADR-f15-import-giao-an-claude-003`

- [x] **Step 1: Đánh dấu living doc chưa làm (giữ suite acceptance xanh)**

Living doc đã có nhưng chưa có step → Reqnroll báo lỗi. Chạy (từ thư mục repo):

```bash
python -I - <<'EOF'
import re
path = 'features/giao-an/soan/import-giao-an-claude.feature'
with open(path, encoding='utf-8', newline='') as f:
    lines = f.read().split('\n')
out = []
for line in lines:
    if re.match(r'^    Scenario( Outline)?:', line):
        out.append('    @ignore @chua-lam-f15')
    out.append(line)
with open(path, 'w', encoding='utf-8', newline='') as f:
    f.write('\n'.join(out))
EOF
grep -c "^    @ignore @chua-lam-f15$" features/giao-an/soan/import-giao-an-claude.feature
```

Expected: `54`.

- [x] **Step 2: Thêm tham chiếu TestSupport cho Application.Tests**

Trong `backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`, thay khối:

```xml
  <ItemGroup>
    <ProjectReference Include="..\..\src\Coaching.Application\Coaching.Application.csproj" />
  </ItemGroup>
```

bằng:

```xml
  <ItemGroup>
    <ProjectReference Include="..\..\src\Coaching.Application\Coaching.Application.csproj" />
    <!-- F15: ClaudePlanHtml (file giáo án Claude rút gọn) dùng chung với integration + acceptance -->
    <ProjectReference Include="..\Coaching.TestSupport\Coaching.TestSupport.csproj" />
  </ItemGroup>
```

- [x] **Step 3: Tạo builder file mẫu `backend/tests/Coaching.TestSupport/ClaudePlanHtml.cs`**

```csharp
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Coaching.TestSupport;

/// <summary>
/// F15: trang HTML giáo án Claude cho test — khối &lt;script type="application/json" id="plan"&gt; rút gọn từ file mẫu thật 23/12/2026
/// (2 phase), tên học viên giả, không ảnh base64. <see cref="Standard"/> là file "sạch": mọi giá trị hệ thống nhận nguyên, mọi mã buổi là
/// kiểu buổi, mọi tiêu đề nhóm bổ sung xác định được, chỉ tiêu đọc rõ.
/// </summary>
public sealed class ClaudePlanHtml
{
    public string ClientName { get; set; } = "Nguyễn Văn Mẫu";

    /// <summary>"yyyy-MM-dd"; null = file không ghi ngày bắt đầu.</summary>
    public string? StartDate { get; set; } = "2026-11-10";

    /// <summary>true: kèm thuật ngữ, gói, cấp độ, tổng quan, thông tin coach (phần không thuộc phase).</summary>
    public bool WithExtras { get; set; } = true;

    public List<JsonObject> Phases { get; } = [];

    public static ClaudePlanHtml Standard()
    {
        var file = new ClaudePlanHtml();
        file.Phases.Add(ClaudePlan.Phase("Phase 2: Accumulation 2", 4, 5, "Recomposition", "Tập 5 buổi/tuần, nghỉ 2 ngày.")
            .AddSession(ClaudePlan.Session("p1_s1", "PULL", "Pull", "Back + Triceps")
                .AddExercise(ClaudePlan.Exercise("A. Rack Pull", "Barbell", 2, "6–8", "2", "120s")), 0)
            .AddSession(ClaudePlan.Session("p1_s2", "PUSH", "Push", "Chest + Shoulder + Biceps")
                .AddExercise(ClaudePlan.Exercise("A. Incline Chest Press", "Machine", 3, "8–10", "1", "120s")), 1)
            .AddSession(ClaudePlan.Session("p1_s3", "POS", "Posterior", "Reardelt + Hamstring + Abs")
                .AddExercise(ClaudePlan.Exercise("A. Romanian Deadlift", "Barbell", 3, "8–10", "2", "150s")), 2)
            .AddSession(ClaudePlan.Session("p1_s4", "PULL", "Pull 2", "Horizontal Pull + Traps + Triceps")
                .AddExercise(ClaudePlan.Exercise("A. T-Bar Row", "Machine", 3, "8–10", "1", "120s")), 4)
            .AddSession(ClaudePlan.Session("p1_s5", "PUSH", "Push 2", "Chest + Shoulder + Triceps")
                .AddExercise(ClaudePlan.Exercise("C1. Chest Dip", "Bodyweight", 2, "AMRAP", "1", "90s")), 5)
            .AddMeal(ClaudePlan.Meal("Wake Up Meal", "", "", ("25 gram", "Hạnh nhân")))
            .AddMeal(ClaudePlan.Meal("Meal 1", "07:00", "08:00", ("150 gram", "Cơm trắng"), ("3 quả", "Trứng gà (quả lớn ~50g)")))
            .AddSupplementGroup(ClaudePlan.SupplementGroup("Pre-workout", ("Creatine", "5 gram")))
            .AddSupplementGroup(ClaudePlan.SupplementGroup("Post-workout", ("Glutamine", "1 serving")))
            .AddSupplementGroup(ClaudePlan.SupplementGroup("Vitamin hằng ngày", ("Vitamin D3 & K2", "1 pill")))
            .AddSupplementGroup(ClaudePlan.SupplementGroup("Vi chất khác", ("Magnesium", "150mg")))
            .SetTargets("10,000–12,000", "3 lít", "5 gram"));
        file.Phases.Add(ClaudePlan.Phase("Phase 3: Intensification 1", 4, 5, "Weak point improvement", "Tập 5 buổi/tuần.")
            .AddSession(ClaudePlan.Session("p2_s1", "UPPER", "Upper 1", "Ngực + Lưng + Vai + Tay")
                .AddExercise(ClaudePlan.Exercise("A. Cable Crunch", "Cable", 3, "10–12", "1", "120s")), 0)
            .AddSession(ClaudePlan.Session("p2_s2", "LOWER", "Lower", "Chân")
                .AddExercise(ClaudePlan.Exercise("A. Leg Press", "Machine", 3, "8–10", "2", "150s")), 1)
            .AddSession(ClaudePlan.Session("p2_s3", "UPPER", "Upper 2", "Ngực + Vai")
                .AddExercise(ClaudePlan.Exercise("A. Incline Chest Press", "Machine", 3, "8–10", "1", "120s")), 2)
            .AddSession(ClaudePlan.Session("p2_s4", "UPPER", "Upper 3", "Xô + Tay trước")
                .AddExercise(ClaudePlan.Exercise("A. Lat Pulldown", "Cable", 3, "10–12", "1", "120s")), 3)
            .AddSession(ClaudePlan.Session("p2_s5", "UPPER", "Upper 4", "Ngực + Lưng")
                .AddExercise(ClaudePlan.Exercise("A. T-Bar Row", "Machine", 3, "8–10", "1", "120s")), 4)
            .AddMeal(ClaudePlan.Meal("Meal 1", "07:00", "08:00", ("150 gram", "Cơm trắng")))
            .AddSupplementGroup(ClaudePlan.SupplementGroup("Pre-workout", ("Creatine", "5 gram")))
            .SetTargets("12,000–15,000", "3.5 lít", "5 gram"));
        return file;
    }

    public IReadOnlyList<string> PhaseNames() => Phases.Select(p => p["name"]!.GetValue<string>()).ToList();

    /// <summary>Tên bài (đã bỏ tiền tố thứ tự "A.", "C1.") + dụng cụ của mọi bài trong file, không trùng.</summary>
    public IReadOnlyList<(string Name, string Equipment)> Exercises() => Phases
        .SelectMany(p => p["sessions"]!.AsArray())
        .SelectMany(s => s!["exercises"]!.AsArray())
        .Select(e => (ClaudePlan.StripOrder(e!["name"]!.GetValue<string>()), e!["option"]!.GetValue<string>()))
        .Distinct()
        .ToList();

    /// <summary>Tên thực phẩm trong thực đơn + mã đơn vị suy ra từ lượng ghi lần đầu ("Gram" | "Piece" | "Spoon" | "Scoop" | "Teaspoon").</summary>
    public IReadOnlyList<(string Name, string Unit)> FoodsWithUnits() => Phases
        .SelectMany(p => p["nutrition"]!["meals"]!.AsArray())
        .SelectMany(m => m!["items"]!.AsArray())
        .Select(i => (Name: i![1]!.GetValue<string>(), Unit: UnitCodeOf(i![0]!.GetValue<string>())))
        .DistinctBy(f => f.Name)
        .ToList();

    public string ToJson()
    {
        var root = new JsonObject
        {
            ["mode"] = "client",
            ["client"] = new JsonObject
            {
                ["name"] = ClientName, ["startDate"] = StartDate, ["totalWeeks"] = 4, ["package"] = "20", ["level"] = "Trung cấp (1–3 năm)",
            },
            ["phases"] = new JsonArray(Phases.Select(p => (JsonNode?)p.DeepClone()).ToArray()),
        };
        if (WithExtras)
        {
            root["coach"] = new JsonObject { ["brand"] = "Online Physique Coaching", ["contactLabel"] = "Zalo coach", ["contact"] = "0900000000" };
            root["overview"] = new JsonObject { ["restDayShort"] = "Đi bộ 10,000–12,000 bước", ["duties"] = new JsonArray("Ghi set", "Check-in", "Review") };
            root["glossary"] = new JsonArray(new JsonObject
            {
                ["category"] = "Cơ bản", ["terms"] = new JsonArray(new JsonArray("RIR", "Reps in reserve", "Số rep còn lại")),
            });
            root["packages"] = new JsonArray(new JsonArray("20", "20 tuần"));
            root["levels"] = new JsonArray("Mới tập", "Trung cấp (1–3 năm)");
        }
        return root.ToJsonString();
    }

    /// <summary>Trang như Claude xuất: có script ngoài + script chạy (reader không được chạy/tải), khối dữ liệu ở giữa.</summary>
    public string ToHtml(string padding = "") =>
        "<!doctype html>\n<html lang=\"vi\"><head><meta charset=\"utf-8\"><title>Giáo án · " + ClientName + "</title>\n" +
        "<script src=\"https://cdn.example.invalid/app.js\"></script></head>\n<body><div id=\"root\"></div>\n" +
        "<script type=\"application/json\" id=\"plan\">" + ToJson() + "</script>\n" +
        "<script>document.getElementById('root').textContent = 'Giáo án';</script>\n" + padding + "</body></html>\n";

    public byte[] ToBytes() => Encoding.UTF8.GetBytes(ToHtml());

    /// <summary>File dung lượng ≥ <paramref name="bytes"/> (đệm bằng chú thích HTML sau khối dữ liệu).</summary>
    public byte[] ToBytes(int bytes)
    {
        var pad = Math.Max(0, bytes - Encoding.UTF8.GetByteCount(ToHtml()));
        return Encoding.UTF8.GetBytes(ToHtml("<!--" + new string('x', pad) + "-->"));
    }

    public static byte[] WithoutPlanBlock() => Encoding.UTF8.GetBytes(
        "<!doctype html><html><head><title>Ghi chú</title></head><body><p>Không có giáo án.</p><script>var plan = {};</script></body></html>");

    public static byte[] BrokenPlanBlock() => Encoding.UTF8.GetBytes(
        "<!doctype html><html><body><script type=\"application/json\" id=\"plan\">{\"phases\": [ {\"name\": \"Phase 2\", </script></body></html>");

    private static string UnitCodeOf(string quantity)
    {
        var word = Regex.Replace(quantity, @"^[\d.,\s–-]+", "").Trim().ToLowerInvariant();
        return word switch
        {
            "quả" or "qua" or "piece" => "Piece",
            "muỗng" or "spoon" => "Spoon",
            "scoop" => "Scoop",
            "thìa" or "teaspoon" => "Teaspoon",
            _ => "Gram",
        };
    }
}

/// <summary>F15: dựng từng phần của khối dữ liệu giáo án Claude (JSON node) — đúng tên trường của file mẫu.</summary>
public static class ClaudePlan
{
    public const string FileVideo = "https://www.youtube.com/watch?v=filevideo01";

    private static readonly Regex OrderPrefix = new(@"^[A-Z]\d*\.\s*", RegexOptions.CultureInvariant);

    public static string StripOrder(string name) => OrderPrefix.Replace(name.Trim(), "", 1);

    public static JsonObject Phase(string name, int weeks = 4, int n = 5, string? target = "Recomposition",
        string? note = "Tập 5 buổi/tuần, nghỉ 2 ngày.") => new()
    {
        ["name"] = name,
        ["short"] = "Phase",
        ["weeks"] = weeks,
        ["target"] = target,
        ["n"] = n,
        ["schedule"] = new JsonObject
        {
            ["days"] = new JsonArray(Enumerable.Repeat<JsonNode?>(null, 7).ToArray()),
            ["note"] = note,
        },
        ["sessions"] = new JsonArray(),
        ["targets"] = new JsonObject(),
        ["nutrition"] = new JsonObject
        {
            ["title"] = "Thực đơn",
            ["meals"] = new JsonArray(),
            ["expectedTotal"] = new JsonArray(230.5, 69.8, 173.1, 2242.6),
            ["suppGroups"] = new JsonArray(),
        },
    };

    public static JsonObject Session(string key, string code, string name, string? muscles = null) => new()
    {
        ["key"] = key, ["code"] = code, ["name"] = name, ["title"] = $"Buổi — {code}", ["muscles"] = muscles, ["exercises"] = new JsonArray(),
    };

    public static JsonObject Exercise(string name, string option, int sets = 3, string reps = "8–10", string rir = "2", string rest = "120s",
        string bench = "", string grip = "", string note = "", string video = FileVideo) => new()
    {
        ["name"] = name, ["option"] = option, ["sets"] = sets, ["reps"] = reps, ["rir"] = rir, ["rpe"] = "8", ["rest"] = rest,
        ["bench"] = bench, ["grip"] = grip, ["note"] = note, ["video"] = video,
    };

    /// <summary>Bữa: giờ "" = không ghi giờ; món ghi dạng mảng [lượng, tên, C, F, P, kcal] như file thật (macro trong file bị bỏ qua).</summary>
    public static JsonObject Meal(string name, string start, string end, params (string Quantity, string Food)[] items) => new()
    {
        ["name"] = name,
        ["time"] = new JsonArray(start, end),
        ["items"] = new JsonArray(items.Select(i => (JsonNode?)new JsonArray(i.Quantity, i.Food, 1.0, 1.0, 1.0, 10.0)).ToArray()),
    };

    public static JsonObject SupplementGroup(string title, params (string Name, string Dose)[] items) => new()
    {
        ["title"] = title,
        ["items"] = new JsonArray(items.Select(i => (JsonNode?)new JsonObject { ["name"] = i.Name, ["dose"] = i.Dose }).ToArray()),
    };

    /// <summary>Thêm buổi và xếp nó vào các thứ <paramref name="weekdays"/> (0 = Thứ Hai … 6 = Chủ nhật).</summary>
    public static JsonObject AddSession(this JsonObject phase, JsonObject session, params int[] weekdays)
    {
        phase["sessions"]!.AsArray().Add(session);
        var days = phase["schedule"]!["days"]!.AsArray();
        foreach (var day in weekdays)
            days[day] = session["key"]!.GetValue<string>();
        return phase;
    }

    public static JsonObject AddExercise(this JsonObject session, JsonObject exercise)
    {
        session["exercises"]!.AsArray().Add(exercise);
        return session;
    }

    public static JsonObject AddMeal(this JsonObject phase, JsonObject meal)
    {
        phase["nutrition"]!["meals"]!.AsArray().Add(meal);
        return phase;
    }

    public static JsonObject AddSupplementGroup(this JsonObject phase, JsonObject group)
    {
        phase["nutrition"]!["suppGroups"]!.AsArray().Add(group);
        return phase;
    }

    public static JsonObject SetTargets(this JsonObject phase, string? steps, string? water, string? salt)
    {
        phase["targets"] = new JsonObject { ["steps"] = steps, ["water"] = water, ["salt"] = salt };
        return phase;
    }

    public static JsonObject ClearMeals(this JsonObject phase)
    {
        phase["nutrition"]!["meals"] = new JsonArray();
        return phase;
    }

    public static JsonObject ClearSupplementGroups(this JsonObject phase)
    {
        phase["nutrition"]!["suppGroups"] = new JsonArray();
        return phase;
    }

    public static JsonObject SessionNamed(this JsonObject phase, string name) =>
        phase["sessions"]!.AsArray().Select(s => s!.AsObject()).Single(s => s["name"]!.GetValue<string>() == name);

    /// <summary>Bài đầu tiên có tên (bỏ tiền tố thứ tự) = <paramref name="name"/>.</summary>
    public static JsonObject ExerciseNamed(this JsonObject phase, string name) => phase["sessions"]!.AsArray()
        .SelectMany(s => s!["exercises"]!.AsArray())
        .Select(e => e!.AsObject())
        .First(e => StripOrder(e["name"]!.GetValue<string>()) == name);
}
```

- [x] **Step 4: Viết test đỏ `backend/tests/Coaching.Application.Tests/Plans/Import/ClaudePlanReaderTests.cs`**

```csharp
using System.Text;
using Coaching.Application.Plans.Import;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class ClaudePlanReaderTests
{
    // @BR-f15-import-giao-an-claude-001
    [Fact]
    public void BR001_Claude_plan_page_with_two_phases_is_read()
    {
        var result = ClaudePlanReader.Read(ClaudePlanHtml.Standard().ToBytes());

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(new[] { "Phase 2: Accumulation 2", "Phase 3: Intensification 1" }, result.Value.Phases!.Select(p => p.Name));
    }

    // @BR-f15-import-giao-an-claude-001
    [Theory]
    [InlineData("xlsx")]
    [InlineData("html-without-plan")]
    [InlineData("broken-plan")]
    [InlineData("no-phase")]
    public void BR001_Other_files_are_rejected_as_not_a_Claude_plan(string kind)
    {
        var noPhase = ClaudePlanHtml.Standard();
        noPhase.Phases.Clear();
        var bytes = kind switch
        {
            "xlsx" => ImportWorkbook.Standard().ToBytes(),
            "html-without-plan" => ClaudePlanHtml.WithoutPlanBlock(),
            "broken-plan" => ClaudePlanHtml.BrokenPlanBlock(),
            _ => noPhase.ToBytes(),
        };

        var result = ClaudePlanReader.Read(bytes);

        Assert.Equal(PlanImportErrors.FileInvalid, result.Error);
        Assert.Equal("Không phải file giáo án Claude.", result.Error!.Message);
    }

    // @BR-f15-import-giao-an-claude-002
    [Fact]
    public void BR002_File_over_5_MB_is_rejected()
    {
        Assert.Equal(PlanImportErrors.FileTooLarge, ClaudePlanReader.Read(ClaudePlanHtml.Standard().ToBytes(6 * 1024 * 1024)).Error);
        Assert.True(ClaudePlanReader.Read(ClaudePlanHtml.Standard().ToBytes(200 * 1024)).IsSuccess);
    }

    // @BR-f15-import-giao-an-claude-003
    [Fact]
    public void BR003_Phase_without_schedule_rejects_the_whole_file_naming_the_phase()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].Remove("schedule");

        var error = ClaudePlanReader.Read(html.ToBytes()).Error!;

        Assert.Equal("planimport.phase_incomplete", error.Code);
        Assert.Equal(2, error.Extensions!["phase"]);
        Assert.Equal("Phase 3: Intensification 1", error.Extensions["phaseName"]);
        Assert.Equal(PhaseIncompleteReasons.Schedule, error.Extensions["reason"]);
        Assert.Equal("Phase \"Phase 3: Intensification 1\" trong file thiếu lịch tuần.", error.Message);
    }

    // @BR-f15-import-giao-an-claude-003
    [Fact]
    public void BR003_Schedule_pointing_to_a_missing_session_rejects_the_whole_file()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0]["schedule"]!["days"]![3] = "buoi_khong_co";

        var error = ClaudePlanReader.Read(html.ToBytes()).Error!;

        Assert.Equal("planimport.phase_incomplete", error.Code);
        Assert.Equal(1, error.Extensions!["phase"]);
        Assert.Equal(PhaseIncompleteReasons.UnknownSession, error.Extensions["reason"]);
    }

    // @BR-f15-import-giao-an-claude-003
    [Theory]
    [InlineData("name", PhaseIncompleteReasons.Name)]
    [InlineData("weeks", PhaseIncompleteReasons.Weeks)]
    [InlineData("n", PhaseIncompleteReasons.SessionsPerWeek)]
    [InlineData("sessions", PhaseIncompleteReasons.Sessions)]
    public void BR003_Phase_missing_a_required_part_is_rejected(string part, string reason)
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].Remove(part);

        var error = ClaudePlanReader.Read(html.ToBytes()).Error!;

        Assert.Equal("planimport.phase_incomplete", error.Code);
        Assert.Equal(reason, error.Extensions!["reason"]);
    }

    // @BR-f15-import-giao-an-claude-004
    [Fact]
    public void BR004_Parts_outside_phases_are_ignored_and_do_not_reject_the_file()
    {
        var html = ClaudePlanHtml.Standard();
        html.ClientName = "Hoang Minh Duc";
        Assert.True(html.WithExtras);

        var result = ClaudePlanReader.Read(html.ToBytes());

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal("2026-11-10", result.Value.Client!.StartDate);
        Assert.Equal(2, result.Value.Phases!.Count);
    }

    // @ADR-f15-import-giao-an-claude-003 NFR-f15-import-giao-an-claude-001: chỉ khối JSON id="plan" đầu tiên được đọc như dữ liệu
    [Fact]
    public void ADR003_Only_the_first_json_script_with_id_plan_is_read_and_numbers_are_read_as_text()
    {
        var html = "<script>var hint = 'id=\"plan\"';</script><script type=\"application/json\" id=\"other\">{\"phases\":[]}</script>"
            + ClaudePlanHtml.Standard().ToHtml();

        var result = ClaudePlanReader.Read(Encoding.UTF8.GetBytes(html));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var rackPull = result.Value.Phases![0].Sessions![0].Exercises![0];
        Assert.Equal<(string?, string?, string?, string?, string?)>(("A. Rack Pull", "Barbell", "2", "6–8", "120s"),
            (rackPull.Name, rackPull.Option, rackPull.Sets, rackPull.Reps, rackPull.Rest));
        var rice = result.Value.Phases[0].Nutrition!.Meals![1].Items![0];
        Assert.Equal(new ClaudeMealItem("150 gram", "Cơm trắng"), rice);
    }
}
```

- [x] **Step 5: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import"`
Expected: FAIL — build error `CS0246: The type or namespace name 'ClaudePlanReader' could not be found` (và `PlanImportErrors`, `PhaseIncompleteReasons`, `ClaudeMealItem`).

- [x] **Step 6: Tạo `backend/src/Coaching.Application/Plans/Import/PlanImportErrors.cs`**

```csharp
using Coaching.Application.Common;

namespace Coaching.Application.Plans.Import;

/// <summary>Mã lỗi planimport.* (tech-design F15 API Contracts) — theo mẫu ImportErrors F02. Lỗi cả file → không tạo gì (400).</summary>
public static class PlanImportErrors
{
    // @BR-f15-import-giao-an-claude-001
    public static readonly Error FileInvalid = new("planimport.file_invalid", "Không phải file giáo án Claude.");

    // @BR-f15-import-giao-an-claude-002
    public static readonly Error FileTooLarge = new("planimport.file_too_large", "File vượt giới hạn 5 MB.");

    /// <summary>@BR-f15-import-giao-an-claude-003: extensions phase (thứ tự 1..n trong file), phaseName, reason.</summary>
    public static Error PhaseIncomplete(int phase, string? phaseName, string reason)
    {
        var name = phaseName?.Trim();
        var message = string.IsNullOrEmpty(name)
            ? $"Phase thứ {phase} trong file {reason}."
            : $"Phase \"{name}\" trong file {reason}.";
        return new Error("planimport.phase_incomplete", message, ErrorKind.Validation,
            new Dictionary<string, object?> { ["phase"] = phase, ["phaseName"] = name, ["reason"] = reason });
    }
}

/// <summary>@BR-f15-import-giao-an-claude-003: lý do phase trong file thiếu phần bắt buộc (câu đặt sau "Phase … trong file").</summary>
public static class PhaseIncompleteReasons
{
    public const string Name = "thiếu tên";
    public const string Weeks = "thiếu số tuần";
    public const string SessionsPerWeek = "thiếu số buổi mỗi tuần";
    public const string Schedule = "thiếu lịch tuần";
    public const string ScheduleDays = "có lịch tuần không đủ 7 ngày";
    public const string Sessions = "thiếu danh sách buổi";
    public const string UnknownSession = "có lịch tuần trỏ tới buổi không tồn tại";
}
```

- [x] **Step 7: Tạo `backend/src/Coaching.Application/Plans/Import/ClaudePlanFile.cs`**

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-003: hình dạng khối JSON &lt;script type="application/json" id="plan"&gt; của trang giáo án Claude (không
/// có schema chính thức — theo file mẫu 23/12/2026). Chỉ khai báo phần được nhập; mọi trường khác (thuật ngữ, gói, cấp độ, tổng quan, coach,
/// tổng macro dự kiến, tên học viên) bị bỏ qua khi đọc (@BR-f15-import-giao-an-claude-004).
/// </summary>
public sealed record ClaudePlanFile(ClaudePlanClient? Client, IReadOnlyList<ClaudePhase>? Phases);

/// <summary>@BR-f15-import-giao-an-claude-004: chỉ đọc ngày bắt đầu ("yyyy-MM-dd") — tên học viên trong file không được đọc.</summary>
public sealed record ClaudePlanClient(string? StartDate);

/// <summary>Một phase trong file: <see cref="N"/> = số buổi mỗi tuần, <see cref="Target"/> = mục tiêu.</summary>
public sealed record ClaudePhase(
    string? Name,
    int? Weeks,
    int? N,
    string? Target,
    ClaudeSchedule? Schedule,
    IReadOnlyList<ClaudeSession>? Sessions,
    ClaudeTargets? Targets,
    ClaudeNutrition? Nutrition);

/// <summary>Lịch tuần: <see cref="Days"/>[0] = Thứ Hai … [6] = Chủ nhật; giá trị = key buổi, null = nghỉ.</summary>
public sealed record ClaudeSchedule(IReadOnlyList<string?>? Days, string? Note);

public sealed record ClaudeSession(string? Key, string? Code, string? Name, string? Muscles, IReadOnlyList<ClaudeExercise>? Exercises);

/// <summary>Sets/reps/RIR/nghỉ đọc như chữ (file ghi số hoặc chữ: 2, "6–8", "120s"). Video trong file bị bỏ qua (@BR-f15-import-giao-an-claude-015).</summary>
public sealed record ClaudeExercise(
    string? Name,
    string? Option,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Sets,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Reps,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Rir,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Rest,
    string? Bench,
    string? Grip,
    string? Note);

public sealed record ClaudeTargets(
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Steps,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Water,
    [property: JsonConverter(typeof(ClaudeTextConverter))] string? Salt);

public sealed record ClaudeNutrition(IReadOnlyList<ClaudeMeal>? Meals, IReadOnlyList<ClaudeSupplementGroup>? SuppGroups);

/// <summary><see cref="Time"/> = ["07:00", "08:00"] hoặc ["", ""].</summary>
public sealed record ClaudeMeal(string? Name, IReadOnlyList<string?>? Time, IReadOnlyList<ClaudeMealItem>? Items);

/// <summary>Món ghi dạng mảng [lượng, tên, C, F, P, kcal] — chỉ đọc lượng và tên (macro theo thư viện — @BR-f15-import-giao-an-claude-015).</summary>
[JsonConverter(typeof(ClaudeMealItemConverter))]
public sealed record ClaudeMealItem(string? Quantity, string? Name);

public sealed record ClaudeSupplementGroup(string? Title, IReadOnlyList<ClaudeSupplement>? Items);

public sealed record ClaudeSupplement(string? Name, string? Dose);

/// <summary>Đọc chuỗi hoặc số thành chữ ("2", "120s"); null / true / false / object / array → null.</summary>
public sealed class ClaudeTextConverter : JsonConverter<string?>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return reader.GetString();
            case JsonTokenType.Number:
                using (var number = JsonDocument.ParseValue(ref reader))
                    return number.RootElement.GetRawText();
            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}

/// <summary>Món [lượng, tên, …] → <see cref="ClaudeMealItem"/>; phần tử không phải mảng → JSON hỏng (file bị từ chối).</summary>
public sealed class ClaudeMealItemConverter : JsonConverter<ClaudeMealItem>
{
    public override ClaudeMealItem Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
            throw new JsonException("Món trong thực đơn phải là mảng [lượng, tên, …].");
        var parts = root.EnumerateArray().ToList();
        return new ClaudeMealItem(parts.Count > 0 ? Text(parts[0]) : null, parts.Count > 1 ? Text(parts[1]) : null);
    }

    public override void Write(Utf8JsonWriter writer, ClaudeMealItem value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        writer.WriteStartArray();
        writer.WriteStringValue(value.Quantity);
        writer.WriteStringValue(value.Name);
        writer.WriteEndArray();
    }

    private static string? Text(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.GetRawText(),
        _ => null,
    };
}
```

- [x] **Step 8: Tạo `backend/src/Coaching.Application/Plans/Import/ClaudePlanReader.cs`**

```csharp
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Coaching.Application.Common;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-003 NFR-f15-import-giao-an-claude-001: đọc file như văn bản UTF-8, lấy nội dung thẻ
/// &lt;script type="application/json" id="plan"&gt; đầu tiên bằng tìm chuỗi (không parse HTML, không chạy script, không tải tài nguyên nào ghi
/// trong file) rồi System.Text.Json → <see cref="ClaudePlanFile"/>; trường lạ bỏ qua.
/// </summary>
public static class ClaudePlanReader
{
    public const long MaxBytes = 5 * 1024 * 1024; // @BR-f15-import-giao-an-claude-002

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(2);
    private static readonly Regex OpeningTag = new(@"<script\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex PlanId = new(@"\bid\s*=\s*[""']plan[""']", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex JsonType = new(@"\btype\s*=\s*[""']application/json[""']", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        MatchTimeout);
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        MaxDepth = 64,
    };

    public static Result<ClaudePlanFile> Read(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        // @BR-f15-import-giao-an-claude-002
        if (content.Length > MaxBytes)
            return PlanImportErrors.FileTooLarge;

        // @BR-f15-import-giao-an-claude-001: không phải văn bản UTF-8 (.xlsx, .pdf…) / không có khối / JSON hỏng / không có phase → từ chối
        string text;
        try
        {
            text = StrictUtf8.GetString(content);
        }
        catch (DecoderFallbackException)
        {
            return PlanImportErrors.FileInvalid;
        }

        if (PlanJson(text) is not { } json)
            return PlanImportErrors.FileInvalid;

        ClaudePlanFile? file;
        try
        {
            file = JsonSerializer.Deserialize<ClaudePlanFile>(json, Options);
        }
        catch (JsonException)
        {
            return PlanImportErrors.FileInvalid;
        }

        if (file?.Phases is not { Count: > 0 } phases || phases.Any(p => p is null))
            return PlanImportErrors.FileInvalid;

        // @BR-f15-import-giao-an-claude-003: một phase thiếu phần hoặc lịch trỏ sai → từ chối toàn bộ file
        for (var i = 0; i < phases.Count; i++)
        {
            if (Incomplete(phases[i]) is { } reason)
                return PlanImportErrors.PhaseIncomplete(i + 1, phases[i].Name, reason);
        }

        return file;
    }

    /// <summary>Nội dung giữa thẻ mở script đầu tiên có id="plan" + type="application/json" và "&lt;/script" kế tiếp.</summary>
    private static string? PlanJson(string text)
    {
        foreach (Match tag in OpeningTag.Matches(text))
        {
            if (!PlanId.IsMatch(tag.Value) || !JsonType.IsMatch(tag.Value))
                continue;
            var start = tag.Index + tag.Length;
            var end = text.IndexOf("</script", start, StringComparison.OrdinalIgnoreCase);
            return end < 0 ? null : text[start..end];
        }
        return null;
    }

    // @BR-f15-import-giao-an-claude-003: tên, số tuần, số buổi mỗi tuần, lịch tuần 7 ngày, danh sách buổi; lịch chỉ trỏ tới buổi của phase
    private static string? Incomplete(ClaudePhase phase)
    {
        if (string.IsNullOrWhiteSpace(phase.Name))
            return PhaseIncompleteReasons.Name;
        if (phase.Weeks is null)
            return PhaseIncompleteReasons.Weeks;
        if (phase.N is null)
            return PhaseIncompleteReasons.SessionsPerWeek;
        if (phase.Schedule?.Days is not { } days)
            return PhaseIncompleteReasons.Schedule;
        if (days.Count != 7)
            return PhaseIncompleteReasons.ScheduleDays;
        if (phase.Sessions is not { Count: > 0 } sessions || sessions.Any(s => s is null))
            return PhaseIncompleteReasons.Sessions;

        var keys = sessions.Select(s => s.Key).OfType<string>().Where(k => k.Length > 0).ToHashSet(StringComparer.Ordinal);
        return days.Any(d => !string.IsNullOrEmpty(d) && !keys.Contains(d)) ? PhaseIncompleteReasons.UnknownSession : null;
    }
}
```

- [x] **Step 9: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import"`
Expected: PASS (13 test).

- [x] **Step 10: Commit**

```bash
git add features/giao-an/soan/import-giao-an-claude.feature backend/tests/Coaching.TestSupport/ClaudePlanHtml.cs \
  backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj \
  backend/tests/Coaching.Application.Tests/Plans/Import/ClaudePlanReaderTests.cs \
  backend/src/Coaching.Application/Plans/Import/ClaudePlanFile.cs backend/src/Coaching.Application/Plans/Import/ClaudePlanReader.cs \
  backend/src/Coaching.Application/Plans/Import/PlanImportErrors.cs
git commit -m "$(cat <<'EOF'
feat(api): F15 T1 đọc file giáo án Claude (khối JSON id="plan")

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 2: Gợi ý liều tập, kiểu buổi và ghi chú bài

**Files:**
- Create: `backend/src/Coaching.Application/Plans/Import/ImportSuggestions.cs`
- Test: `backend/tests/Coaching.Application.Tests/Plans/Import/ImportSuggestionsDoseTests.cs`

**Interfaces:**
- Consumes: `PlanDose.SetsAllowed/RepsAllowed/RirAllowed/RestAllowed`, `SessionTypes.AllCodes`, `SessionExercise.NoteMaxLength`.
- Produces:
  - `public sealed record ImportReading(bool IsValid, string? Value)` với `Ok(string?)`, `Suggest(string?)` — `IsValid` = nhận nguyên; không thì `Value` là gợi ý (null = không có gợi ý / để trống).
  - `public static partial class ImportSuggestions`: `ImportReading Sets(string? text, int fallback)`, `ImportReading Reps(string? text, string fallback)`, `ImportReading Rir(string? text, string fallback)`, `ImportReading Rest(string? text, int fallback)`, `ImportReading SessionType(string? code)`, `string? CombinedNote(string? bench, string? grip, string? note)`, `ImportReading ExerciseNote(string? combined)`, `internal static string? DoseCode(string? text)`; private helper dùng chung cho Task 3: `MatchTimeout` (property), `Parse(string)`, `Format(decimal)`.

**Owns:** `@BR-f15-import-giao-an-claude-016`, `@BR-f15-import-giao-an-claude-017`, `@BR-f15-import-giao-an-claude-020`, `@BR-f15-import-giao-an-claude-021`, `@BR-f15-import-giao-an-claude-027` | `@ADR-f15-import-giao-an-claude-008`

- [x] **Step 1: Viết test đỏ `backend/tests/Coaching.Application.Tests/Plans/Import/ImportSuggestionsDoseTests.cs`**

```csharp
using Coaching.Application.Plans.Import;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class ImportSuggestionsDoseTests
{
    // @BR-f15-import-giao-an-claude-016
    [Theory]
    [InlineData("8–10", "8-10")]
    [InlineData("AMRAP", "AMRAP")]
    [InlineData(" 6-8 ", "6-8")]
    public void BR016_Reps_in_the_list_are_taken_as_is(string text, string code) =>
        Assert.Equal(ImportReading.Ok(code), ImportSuggestions.Reps(text, "8-10"));

    // @BR-f15-import-giao-an-claude-016
    [Fact]
    public void BR016_Valid_sets_rir_and_rest_are_taken_as_is()
    {
        Assert.Equal(ImportReading.Ok("2"), ImportSuggestions.Sets("2", 3));
        Assert.Equal(ImportReading.Ok("1-2"), ImportSuggestions.Rir("1–2", "2"));
        Assert.Equal(ImportReading.Ok("120"), ImportSuggestions.Rest("120s", 90));
        Assert.Equal(ImportReading.Ok("120"), ImportSuggestions.Rest("2 phút", 90));
    }

    // @BR-f15-import-giao-an-claude-017 @ADR-f15-import-giao-an-claude-008: khoảng → so trung điểm; hoà → mức nhỏ hơn
    [Theory]
    [InlineData("4–6", "5-6")]
    [InlineData("7", "6-8")]
    [InlineData("10-15", "12-15")]
    [InlineData("8–11", "8-10")]
    [InlineData("", "8-12")]
    [InlineData("nhiều", "8-12")]
    public void BR017_Reps_outside_the_list_suggest_the_nearest_level(string text, string suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Reps(text, "8-12"));

    // @BR-f15-import-giao-an-claude-017 @ADR-f15-import-giao-an-claude-008
    [Theory]
    [InlineData("100s", "90")]
    [InlineData("75s", "60")]
    [InlineData("200s", "180")]
    [InlineData("", "120")]
    public void BR017_Rest_outside_the_list_suggests_the_nearest_level_smaller_on_tie(string text, string suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Rest(text, 120));

    // @BR-f15-import-giao-an-claude-017: RIR trống → RIR mặc định của bài trong thư viện
    [Theory]
    [InlineData("", "1-2")]
    [InlineData("1.5", "1-2")]
    [InlineData("5", "4")]
    public void BR017_Rir_blank_or_outside_the_list_suggests_the_library_default_or_nearest(string text, string suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Rir(text, "1-2"));

    // @BR-f15-import-giao-an-claude-017
    [Theory]
    [InlineData("0", "1")]
    [InlineData("8", "6")]
    [InlineData("2-3", "2")]
    [InlineData("", "3")]
    public void BR017_Sets_outside_the_list_suggest_the_nearest_level(string text, string suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Sets(text, 3));

    // @BR-f15-import-giao-an-claude-020
    [Theory]
    [InlineData("PULL", "PULL")]
    [InlineData("pos", "POS")]
    [InlineData("full  body", "FULL BODY")]
    [InlineData("", null)]
    public void BR020_Session_code_matching_a_type_is_taken(string code, string? type) =>
        Assert.Equal(ImportReading.Ok(type), ImportSuggestions.SessionType(code));

    // @BR-f15-import-giao-an-claude-021
    [Theory]
    [InlineData("PULL 2", "PULL")]
    [InlineData("UPPER 1", "UPPER")]
    [InlineData("LOWER + ARMS", null)]
    public void BR021_Unknown_code_suggests_the_type_without_number_suffix(string code, string? type) =>
        Assert.Equal(ImportReading.Suggest(type), ImportSuggestions.SessionType(code));

    // @BR-f15-import-giao-an-claude-027
    [Fact]
    public void BR027_Bench_grip_and_note_are_joined_in_that_order()
    {
        var combined = ImportSuggestions.CombinedNote("30°", "Neutral", "Chậm pha hạ");

        Assert.Equal("Bench 30° · Grip Neutral · Chậm pha hạ", combined);
        Assert.Equal(ImportReading.Ok("Bench 30° · Grip Neutral · Chậm pha hạ"), ImportSuggestions.ExerciseNote(combined));
        Assert.Null(ImportSuggestions.CombinedNote("", " ", null));
        Assert.Equal(ImportReading.Ok(null), ImportSuggestions.ExerciseNote(null));
    }

    // @BR-f15-import-giao-an-claude-027
    [Fact]
    public void BR027_Note_over_500_characters_suggests_the_first_500()
    {
        var note = new string('n', 620);

        Assert.Equal(ImportReading.Suggest(note[..500]), ImportSuggestions.ExerciseNote(note));
    }
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.ImportSuggestionsDose"`
Expected: FAIL — `CS0246: The type or namespace name 'ImportReading' could not be found`.

- [x] **Step 3: Tạo `backend/src/Coaching.Application/Plans/Import/ImportSuggestions.cs`**

```csharp
using System.Globalization;
using System.Text.RegularExpressions;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// Kết quả đọc một giá trị trong file: <see cref="IsValid"/> = hệ thống nhận nguyên giá trị (<see cref="Value"/>); không thì
/// <see cref="Value"/> là gợi ý (null = không có gợi ý / để trống) và coach phải xác nhận hoặc sửa.
/// </summary>
public sealed record ImportReading(bool IsValid, string? Value)
{
    public static ImportReading Ok(string? value) => new(true, value);

    public static ImportReading Suggest(string? value) => new(false, value);
}

/// <summary>
/// @ADR-f15-import-giao-an-claude-008: đọc + gợi ý giá trị (hàm thuần, tất định, dùng hằng số domain). Liều: mức hợp lệ gần nhất (khoảng →
/// so trung điểm; hoà → mức nhỏ hơn); RIR trống/lạ → RIR mặc định của bài thư viện; mã buổi → bỏ hậu tố số; ghi chú gộp &gt; 500 → cắt 500.
/// Phần thực đơn / chỉ tiêu / nhóm bổ sung ở ImportSuggestions.Nutrition.cs.
/// </summary>
public static partial class ImportSuggestions
{
    private static readonly Regex Number = new(@"\d+(?:[.,]\d+)?", RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex Range = new(@"^\s*(\d+(?:[.,]\d+)?)\s*[-–—]\s*(\d+(?:[.,]\d+)?)", RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex RestText = new(@"^(\d+)\s*(s|sec|giây|m|min|phút)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        MatchTimeout);
    private static readonly Regex TypeSuffix = new(@"\s+\d+$", RegexOptions.CultureInvariant, MatchTimeout);

    /// <summary>Property (không phải field) — field static của partial ở file khác có thể khởi tạo trước.</summary>
    private static TimeSpan MatchTimeout => TimeSpan.FromSeconds(1);

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017
    public static ImportReading Sets(string? text, int fallback)
    {
        var value = text?.Trim();
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var sets) && PlanDose.SetsAllowed.Contains(sets))
            return ImportReading.Ok(Invariant(sets));
        return ImportReading.Suggest(Invariant(Midpoint(value) is { } target ? Nearest(PlanDose.SetsAllowed, target) : fallback));
    }

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017
    public static ImportReading Reps(string? text, string fallback)
    {
        var code = DoseCode(text);
        if (code is not null && PlanDose.RepsAllowed.Contains(code))
            return ImportReading.Ok(code);
        return ImportReading.Suggest(Midpoint(code) is { } target
            ? NearestCode(PlanDose.RepsAllowed.Where(r => r != "AMRAP"), target)
            : fallback);
    }

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017: trống → RIR mặc định của bài thư viện (fallback)
    public static ImportReading Rir(string? text, string fallback)
    {
        var code = DoseCode(text);
        if (code is not null && PlanDose.RirAllowed.Contains(code))
            return ImportReading.Ok(code);
        return ImportReading.Suggest(Midpoint(code) is { } target ? NearestCode(PlanDose.RirAllowed, target) : fallback);
    }

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017: "120s" / "120" / "2 phút" → giây
    public static ImportReading Rest(string? text, int fallback)
    {
        var match = RestText.Match(text?.Trim() ?? "");
        if (!match.Success)
            return ImportReading.Suggest(Invariant(fallback));
        var unit = match.Groups[2].Value.ToLowerInvariant();
        var seconds = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * (unit is "m" or "min" or "phút" ? 60 : 1);
        return PlanDose.RestAllowed.Contains(seconds)
            ? ImportReading.Ok(Invariant(seconds))
            : ImportReading.Suggest(Invariant(Nearest(PlanDose.RestAllowed, seconds)));
    }

    // @BR-f15-import-giao-an-claude-020 @BR-f15-import-giao-an-claude-021: trùng kiểu → nhận; không → bỏ hậu tố số, không ra kiểu → không kiểu
    public static ImportReading SessionType(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return ImportReading.Ok(null);
        var normalized = string.Join(' ', code.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (KnownType(normalized) is { } exact)
            return ImportReading.Ok(exact);
        return ImportReading.Suggest(KnownType(TypeSuffix.Replace(normalized, "")));
    }

    // @BR-f15-import-giao-an-claude-027: ghế → kiểu cầm → ghi chú, ngăn bởi " · "; cả ba trống → null
    public static string? CombinedNote(string? bench, string? grip, string? note)
    {
        var parts = new List<string>(3);
        if (!string.IsNullOrWhiteSpace(bench))
            parts.Add($"Bench {bench.Trim()}");
        if (!string.IsNullOrWhiteSpace(grip))
            parts.Add($"Grip {grip.Trim()}");
        if (!string.IsNullOrWhiteSpace(note))
            parts.Add(note.Trim());
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    // @BR-f15-import-giao-an-claude-027: tối đa 500 ký tự; dài hơn → gợi ý 500 ký tự đầu, coach xác nhận
    public static ImportReading ExerciseNote(string? combined) =>
        combined is null || combined.Length <= SessionExercise.NoteMaxLength
            ? ImportReading.Ok(combined)
            : ImportReading.Suggest(combined[..SessionExercise.NoteMaxLength]);

    /// <summary>Mã liều như PlanDose: bỏ khoảng trắng, "–"/"—" → "-", chữ in hoa. Trống → null.</summary>
    internal static string? DoseCode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        return string.Concat(text.Where(c => !char.IsWhiteSpace(c))).Replace('–', '-').Replace('—', '-').ToUpperInvariant();
    }

    private static string? KnownType(string code) =>
        SessionTypes.AllCodes.FirstOrDefault(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));

    /// <summary>"a-b" → (a+b)/2; số đầu tiên đọc được; không có số → null.</summary>
    private static decimal? Midpoint(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var range = Range.Match(text);
        if (range.Success)
            return (Parse(range.Groups[1].Value) + Parse(range.Groups[2].Value)) / 2;
        var first = Number.Match(text);
        return first.Success ? Parse(first.Value) : null;
    }

    // @ADR-f15-import-giao-an-claude-008: gần nhất; hoà → mức nhỏ hơn
    private static int Nearest(IEnumerable<int> options, decimal target) =>
        options.OrderBy(o => Math.Abs(o - target)).ThenBy(o => o).First();

    private static string NearestCode(IEnumerable<string> codes, decimal target) => codes
        .Select(c => (Code: c, Mid: Midpoint(c)!.Value))
        .OrderBy(c => Math.Abs(c.Mid - target))
        .ThenBy(c => c.Mid)
        .First()
        .Code;

    private static decimal Parse(string number) =>
        decimal.Parse(number.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    private static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Invariant(int value) => value.ToString(CultureInfo.InvariantCulture);
}
```

- [x] **Step 4: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.ImportSuggestionsDose"`
Expected: PASS (31 test).

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Application/Plans/Import/ImportSuggestions.cs \
  backend/tests/Coaching.Application.Tests/Plans/Import/ImportSuggestionsDoseTests.cs
git commit -m "$(cat <<'EOF'
feat(api): F15 T2 gợi ý liều tập, kiểu buổi và ghi chú bài khi import

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 3: Gợi ý lượng thực phẩm, chỉ tiêu, nhóm bổ sung và giờ ăn

**Files:**
- Create: `backend/src/Coaching.Application/Plans/Import/ImportSuggestions.Nutrition.cs`
- Test: `backend/tests/Coaching.Application.Tests/Plans/Import/ImportSuggestionsNutritionTests.cs`

**Interfaces:**
- Consumes: Task 2 `ImportReading`, private `ImportSuggestions.Parse/Format/MatchTimeout`; Domain `FoodQuantity.Create/MinCount`, `FoodUnit`, `ActivityTarget.Create`, `TargetType`, `SupplementGroup`, `LibraryNameKey.For`; Application `TargetCommand(string? Kind, decimal? From, decimal? To)`.
- Produces (cùng `static partial class ImportSuggestions`): `ImportReading Quantity(string? text, FoodUnit unit)`, `decimal? TryQuantity(string? value, FoodUnit unit)`, `ImportReading Target(string? text, TargetType type)`, `bool IsValidTarget(TargetType type, string? value)`, `TargetCommand? ToTargetCommand(string? value)` (giá trị "từ" hoặc "từ-đến", số invariant), `SupplementGroup? SupplementGroupOf(string? title)`, `string? MealTime(string? text)` ("HH:mm" hoặc null).

**Owns:** `@BR-f15-import-giao-an-claude-018`, `@BR-f15-import-giao-an-claude-019`, `@BR-f15-import-giao-an-claude-022`, `@BR-f15-import-giao-an-claude-023`, `@BR-f15-import-giao-an-claude-025`, `@BR-f15-import-giao-an-claude-026`, `@BR-f15-import-giao-an-claude-028`

- [x] **Step 1: Viết test đỏ `backend/tests/Coaching.Application.Tests/Plans/Import/ImportSuggestionsNutritionTests.cs`**

```csharp
using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Import;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class ImportSuggestionsNutritionTests
{
    // @BR-f15-import-giao-an-claude-018
    [Theory]
    [InlineData("150 gram", FoodUnit.Gram, "150")]
    [InlineData("3 quả", FoodUnit.Piece, "3")]
    [InlineData("1 spoon", FoodUnit.Spoon, "1")]
    [InlineData("1 muỗng", FoodUnit.Scoop, "1")]
    [InlineData("1,5 thìa", FoodUnit.Teaspoon, "1.5")]
    public void BR018_Quantity_in_the_library_unit_is_taken_as_is(string text, FoodUnit unit, string value) =>
        Assert.Equal(ImportReading.Ok(value), ImportSuggestions.Quantity(text, unit));

    // @BR-f15-import-giao-an-claude-019: khoảng → trung điểm; gram làm tròn nguyên (nửa lên), đơn vị khác bội 0,5
    [Theory]
    [InlineData("80-90 gram", FoodUnit.Gram, "85")]
    [InlineData("1.5 gram", FoodUnit.Gram, "2")]
    [InlineData("2-3 thìa", FoodUnit.Teaspoon, "2.5")]
    [InlineData("0.2 quả", FoodUnit.Piece, "0.5")]
    public void BR019_Range_or_invalid_amount_suggests_a_valid_amount(string text, FoodUnit unit, string suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Quantity(text, unit));

    // @BR-f15-import-giao-an-claude-019: khác đơn vị thư viện → không gợi ý số, coach nhập
    [Theory]
    [InlineData("1 spoon", FoodUnit.Gram)]
    [InlineData("1 serving", FoodUnit.Gram)]
    [InlineData("150", FoodUnit.Gram)]
    public void BR019_Other_unit_has_no_suggestion(string text, FoodUnit unit) =>
        Assert.Equal(ImportReading.Suggest(null), ImportSuggestions.Quantity(text, unit));

    // @BR-f15-import-giao-an-claude-019
    [Fact]
    public void BR019_Confirmed_amount_is_checked_against_the_unit()
    {
        Assert.Equal(85m, ImportSuggestions.TryQuantity("85", FoodUnit.Gram));
        Assert.Null(ImportSuggestions.TryQuantity("1.5", FoodUnit.Gram));
        Assert.Equal(2.5m, ImportSuggestions.TryQuantity("2,5", FoodUnit.Teaspoon));
        Assert.Null(ImportSuggestions.TryQuantity(null, FoodUnit.Gram));
    }

    // @BR-f15-import-giao-an-claude-022
    [Theory]
    [InlineData("10,000–12,000", TargetType.Steps, "10000-12000")]
    [InlineData("3 lít", TargetType.Water, "3")]
    [InlineData("3.5 lít", TargetType.Water, "3.5")]
    [InlineData("5 gram", TargetType.Salt, "5")]
    [InlineData(null, TargetType.Steps, null)]
    public void BR022_Clear_target_is_taken(string? text, TargetType type, string? value) =>
        Assert.Equal(ImportReading.Ok(value), ImportSuggestions.Target(text, type));

    // @BR-f15-import-giao-an-claude-022: khoảng → chỉ tiêu trong khoảng, một số → đúng mức
    [Fact]
    public void BR022_Target_values_become_range_or_exact()
    {
        Assert.Equal(new TargetCommand("Range", 10000m, 12000m), ImportSuggestions.ToTargetCommand("10000-12000"));
        Assert.Equal(new TargetCommand("Exact", 3.5m, null), ImportSuggestions.ToTargetCommand("3.5"));
        Assert.Null(ImportSuggestions.ToTargetCommand(null));
    }

    // @BR-f15-import-giao-an-claude-023
    [Theory]
    [InlineData("12,000–15,000 · tuần 7–8: 13,500–16,500", TargetType.Steps, "12000-15000")]
    [InlineData("uống đủ", TargetType.Water, null)]
    [InlineData("10.5 bước", TargetType.Steps, null)]
    public void BR023_Unclear_target_is_suggested(string text, TargetType type, string? suggestion) =>
        Assert.Equal(ImportReading.Suggest(suggestion), ImportSuggestions.Target(text, type));

    // @BR-f15-import-giao-an-claude-023
    [Fact]
    public void BR023_Confirmed_target_is_checked()
    {
        Assert.True(ImportSuggestions.IsValidTarget(TargetType.Steps, "12000-15000"));
        Assert.True(ImportSuggestions.IsValidTarget(TargetType.Water, null));
        Assert.False(ImportSuggestions.IsValidTarget(TargetType.Steps, "15000-12000"));
        Assert.False(ImportSuggestions.IsValidTarget(TargetType.Water, "ba lít"));
    }

    // @BR-f15-import-giao-an-claude-025
    [Theory]
    [InlineData("Pre-workout", SupplementGroup.PreWorkout)]
    [InlineData("Post-workout", SupplementGroup.PostWorkout)]
    [InlineData("Vitamin hằng ngày", SupplementGroup.Vitamin)]
    [InlineData("Vi chất khác", SupplementGroup.Micronutrient)]
    public void BR025_Group_title_maps_to_a_supplement_group(string title, SupplementGroup group) =>
        Assert.Equal(group, ImportSuggestions.SupplementGroupOf(title));

    // @BR-f15-import-giao-an-claude-026
    [Theory]
    [InlineData("Intra-workout")]
    [InlineData("")]
    [InlineData(null)]
    public void BR026_Unknown_group_title_has_no_group(string? title) => Assert.Null(ImportSuggestions.SupplementGroupOf(title));

    // @BR-f15-import-giao-an-claude-028
    [Theory]
    [InlineData("07:00", "07:00")]
    [InlineData("7:00", "07:00")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void BR028_Meal_time_is_read_or_left_empty(string? text, string? time) => Assert.Equal(time, ImportSuggestions.MealTime(text));
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.ImportSuggestionsNutrition"`
Expected: FAIL — `CS0117: 'ImportSuggestions' does not contain a definition for 'Quantity'`.

- [x] **Step 3: Tạo `backend/src/Coaching.Application/Plans/Import/ImportSuggestions.Nutrition.cs`**

```csharp
using System.Globalization;
using System.Text.RegularExpressions;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Import;

/// <summary>@ADR-f15-import-giao-an-claude-008 (phần thực đơn): lượng, chỉ tiêu, nhóm bổ sung, giờ ăn.</summary>
public static partial class ImportSuggestions
{
    /// <summary>Số trong chỉ tiêu: nhóm nghìn "10,000" / "13.500" hoặc số thập phân "3.5".</summary>
    private const string TargetNumber = @"(?:\d{1,3}(?:[.,]\d{3})+(?!\d)|\d+(?:[.,]\d+)?)";

    private static readonly Regex QuantityText = new(@"^(\d+(?:[.,]\d+)?)(?:\s*[-–—]\s*(\d+(?:[.,]\d+)?))?\s*(\p{L}*)$",
        RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex TargetClear = new(@"^\s*(" + TargetNumber + @")(?:\s*[-–—]\s*(" + TargetNumber + @"))?\s*\p{L}*\s*$",
        RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex TargetFirst = new("(" + TargetNumber + @")(?:\s*[-–—]\s*(" + TargetNumber + "))?",
        RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex ThousandGroups = new(@"^\d{1,3}(?:[.,]\d{3})+$", RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex TargetValue = new(@"^\d+(?:\.\d+)?(?:-\d+(?:\.\d+)?)?$", RegexOptions.CultureInvariant, MatchTimeout);

    // @BR-f15-import-giao-an-claude-018 @BR-f15-import-giao-an-claude-019
    public static ImportReading Quantity(string? text, FoodUnit unit)
    {
        var match = QuantityText.Match(text?.Trim() ?? "");
        // khác đơn vị thư viện (hoặc không ghi đơn vị) → không gợi ý số, coach nhập lượng
        if (!match.Success || UnitOf(match.Groups[3].Value, unit) != unit)
            return ImportReading.Suggest(null);

        var low = Parse(match.Groups[1].Value);
        if (match.Groups[2].Success)
            return ImportReading.Suggest(Format(RoundFor(unit, (low + Parse(match.Groups[2].Value)) / 2)));
        return TryQuantity(Format(low), unit) is not null
            ? ImportReading.Ok(Format(low))
            : ImportReading.Suggest(Format(RoundFor(unit, low)));
    }

    /// <summary>@BR-f15-import-giao-an-claude-019: lượng coach xác nhận ("85", "2.5", "2,5") hợp lệ với đơn vị → số; không thì null.</summary>
    public static decimal? TryQuantity(string? value, FoodUnit unit)
    {
        if (string.IsNullOrWhiteSpace(value)
            || !decimal.TryParse(value.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
            return null;
        try
        {
            return FoodQuantity.Create(unit, amount).Value;
        }
        catch (DomainException)
        {
            return null;
        }
    }

    // @BR-f15-import-giao-an-claude-022 @BR-f15-import-giao-an-claude-023: rõ một khoảng / một số hợp lệ → nhận; không → gợi ý khoảng/số đầu
    // tiên đọc được, không có → gợi ý để trống
    public static ImportReading Target(string? text, TargetType type)
    {
        if (string.IsNullOrWhiteSpace(text))
            return ImportReading.Ok(null);
        var clear = TargetClear.Match(text);
        if (clear.Success)
        {
            var value = TargetText(clear);
            return IsValidTarget(type, value) ? ImportReading.Ok(value) : ImportReading.Suggest(null);
        }
        var first = TargetFirst.Match(text);
        if (!first.Success)
            return ImportReading.Suggest(null);
        var suggestion = TargetText(first);
        return ImportReading.Suggest(IsValidTarget(type, suggestion) ? suggestion : null);
    }

    /// <summary>Giá trị chỉ tiêu ("từ" | "từ-đến", null = để trống) thoả luật chỉ tiêu của domain.</summary>
    public static bool IsValidTarget(TargetType type, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;
        if (!TargetValue.IsMatch(value.Trim()))
            return false;
        var command = ToTargetCommand(value)!;
        try
        {
            ActivityTarget.Create(type, command.Kind, command.From, command.To);
            return true;
        }
        catch (DomainException)
        {
            return false;
        }
    }

    /// <summary>@BR-f15-import-giao-an-claude-022: "a-b" → chỉ tiêu trong khoảng; "a" → đúng mức; trống → không đặt.</summary>
    public static TargetCommand? ToTargetCommand(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var parts = value.Trim().Split('-');
        return parts.Length == 2
            ? new TargetCommand("Range", Parse(parts[0]), Parse(parts[1]))
            : new TargetCommand("Exact", Parse(parts[0]), null);
    }

    // @BR-f15-import-giao-an-claude-025 @BR-f15-import-giao-an-claude-026: Pre-workout / Post-workout / "Vitamin…" / "Vi chất…"; lạ → null
    public static SupplementGroup? SupplementGroupOf(string? title)
    {
        var key = LibraryNameKey.For(title);
        if (key is "pre-workout" or "pre workout" or "preworkout")
            return SupplementGroup.PreWorkout;
        if (key is "post-workout" or "post workout" or "postworkout")
            return SupplementGroup.PostWorkout;
        if (key.StartsWith("vitamin", StringComparison.Ordinal))
            return SupplementGroup.Vitamin;
        if (key.StartsWith("vi chat", StringComparison.Ordinal))
            return SupplementGroup.Micronutrient;
        return null;
    }

    // @BR-f15-import-giao-an-claude-028: "7:00" / "07:00" → "07:00"; trống → null (bữa không có giờ)
    public static string? MealTime(string? text) =>
        TimeOnly.TryParse(text?.Trim(), CultureInfo.InvariantCulture, out var time)
            ? time.ToString("HH:mm", CultureInfo.InvariantCulture)
            : null;

    // @ADR-f15-import-giao-an-claude-008: đồng nghĩa đơn vị — gram/g, quả/piece, muỗng/spoon/scoop theo đơn vị thư viện, thìa/teaspoon
    private static FoodUnit? UnitOf(string word, FoodUnit libraryUnit) => LibraryNameKey.For(word) switch
    {
        "gram" or "g" or "gr" or "gam" => FoodUnit.Gram,
        "qua" or "piece" or "pieces" or "pcs" => FoodUnit.Piece,
        "muong" or "spoon" or "scoop" => libraryUnit is FoodUnit.Spoon or FoodUnit.Scoop ? libraryUnit : FoodUnit.Spoon,
        "thia" or "teaspoon" or "tsp" => FoodUnit.Teaspoon,
        _ => null,
    };

    // @BR-f15-import-giao-an-claude-019: gram → số nguyên (nửa lên, ≥ 1); đơn vị khác → bội 0,5 (≥ 0,5)
    private static decimal RoundFor(FoodUnit unit, decimal value) => unit == FoodUnit.Gram
        ? Math.Max(1m, Math.Round(value, MidpointRounding.AwayFromZero))
        : Math.Max(FoodQuantity.MinCount, Math.Round(value * 2, MidpointRounding.AwayFromZero) / 2);

    private static string TargetText(Match match) => match.Groups[2].Success
        ? $"{Format(TargetNumberOf(match.Groups[1].Value))}-{Format(TargetNumberOf(match.Groups[2].Value))}"
        : Format(TargetNumberOf(match.Groups[1].Value));

    private static decimal TargetNumberOf(string text) => ThousandGroups.IsMatch(text)
        ? decimal.Parse(text.Replace(",", "", StringComparison.Ordinal).Replace(".", "", StringComparison.Ordinal), NumberStyles.None,
            CultureInfo.InvariantCulture)
        : Parse(text);
}
```

- [x] **Step 4: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.ImportSuggestions"`
Expected: PASS (cả ImportSuggestionsDoseTests và ImportSuggestionsNutritionTests).

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Application/Plans/Import/ImportSuggestions.Nutrition.cs \
  backend/tests/Coaching.Application.Tests/Plans/Import/ImportSuggestionsNutritionTests.cs
git commit -m "$(cat <<'EOF'
feat(api): F15 T3 gợi ý lượng thực phẩm, chỉ tiêu, nhóm bổ sung, giờ ăn

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 4: Chỉ mục thư viện của coach (khớp bài tập, thực phẩm)

**Files:**
- Modify: `backend/src/Coaching.Domain/Exercises/IExerciseRepository.cs`
- Modify: `backend/src/Coaching.Domain/Foods/IFoodRepository.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Repositories/ExerciseRepository.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs`
- Modify: `backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` (FakeExerciseRepository, FakeFoodRepository)
- Create: `backend/src/Coaching.Application/Plans/Import/ImportLibraryIndex.cs`
- Create: `backend/tests/Coaching.Application.Tests/Plans/Import/ImportTestLibrary.cs`
- Test: `backend/tests/Coaching.Application.Tests/Plans/Import/ImportLibraryIndexTests.cs`

**Interfaces:**
- Consumes: `LibraryNameKey.For`, `Exercise.NameKey/EquipmentId/IsHidden/Dose`, `ExerciseCategory.NameKey`, `Food.NameKey/Unit/IsHidden`, `PlanDose.FromLibrary`; Task 1 `ClaudePlanHtml.Exercises()/FoodsWithUnits()`.
- Produces:
  - `Task<IReadOnlyList<Exercise>> IExerciseRepository.ListAllAsync(Guid coachId, CancellationToken ct = default)`; `Task<IReadOnlyList<Food>> IFoodRepository.ListAllAsync(Guid coachId, CancellationToken ct = default)` (kể cả mục ẩn, không theo dõi).
  - `public sealed record LibraryExercise(Guid Id, string Name, string NameKey, string Equipment, string EquipmentKey, bool IsHidden, PlanDose DefaultDose)`; `public sealed record LibraryFood(Guid Id, string Name, string NameKey, FoodUnit Unit, bool IsHidden)`; `public sealed record LibraryMatch<T>(T? Item, string? Reason, T? HiddenItem) where T : class`; `public static class UnmatchedReasons { Missing="missing", Hidden="hidden", Ambiguous="ambiguous", Equipment="equipment" }`.
  - `public sealed class ImportLibraryIndex`: `static Task<ImportLibraryIndex> LoadAsync(IExerciseRepository, IExerciseCategoryRepository, IFoodRepository, Guid coachId, CancellationToken)`, `static string StripOrder(string?)`, `static string ExerciseKey(string? fileName, string? equipment)`, `static string FoodKey(string? fileName)`, `LibraryMatch<LibraryExercise> MatchExercise(string? fileName, string? equipment)`, `LibraryMatch<LibraryFood> MatchFood(string? fileName)`, `LibraryExercise? VisibleExercise(Guid id)`, `LibraryFood? VisibleFood(Guid id)`, `string? ExerciseName(Guid id)`, `string? FoodName(Guid id)`.
  - Test helper `internal sealed class ImportTestLibrary(Guid coachId)`: `CoachId`, `Exercises` (FakeExerciseRepository), `Categories` (FakeCategoryRepository), `Foods` (FakeFoodRepository), `Exercise AddExercise(string name, string equipment, bool hidden = false, ExerciseDose? dose = null, string? video = null)`, `Food AddFood(string name, FoodUnit unit = FoodUnit.Gram, bool hidden = false, FoodNutrition? nutrition = null)`, `void AddAll(ClaudePlanHtml file, params string[] except)`, `Task<ImportLibraryIndex> IndexAsync()`.

**Owns:** `@BR-f15-import-giao-an-claude-012`, `@BR-f15-import-giao-an-claude-013` | `@ADR-f15-import-giao-an-claude-005`

- [x] **Step 1: Thêm hàm liệt kê vào hai interface repository**

Trong `backend/src/Coaching.Domain/Exercises/IExerciseRepository.cs`, thêm ngay sau khai báo `ListByIdsAsync(...)`:

```csharp

    /// <summary>
    /// @ADR-f15-import-giao-an-claude-005: mọi bài của coach (kể cả bài ẩn — để biết lý do "đang ẩn"), không theo dõi — một truy vấn cho cả
    /// lần import (NFR-f15-import-giao-an-claude-003).
    /// </summary>
    Task<IReadOnlyList<Exercise>> ListAllAsync(Guid coachId, CancellationToken ct = default);
```

Trong `backend/src/Coaching.Domain/Foods/IFoodRepository.cs`, thêm ngay sau khai báo `ListByIdsAsync(...)`:

```csharp

    /// <summary>
    /// @ADR-f15-import-giao-an-claude-005: mọi thực phẩm của coach (kể cả đang ẩn), không theo dõi — một truy vấn cho cả lần import
    /// (NFR-f15-import-giao-an-claude-003).
    /// </summary>
    Task<IReadOnlyList<Food>> ListAllAsync(Guid coachId, CancellationToken ct = default);
```

- [x] **Step 2: Implementation Infrastructure**

Trong `backend/src/Coaching.Infrastructure/Persistence/Repositories/ExerciseRepository.cs`, thêm ngay sau method `ListByIdsAsync`:

```csharp

    // @ADR-f15-import-giao-an-claude-005 NFR-f15-import-giao-an-claude-003: một truy vấn theo index (CoachId, …) cho cả lần import
    public async Task<IReadOnlyList<Exercise>> ListAllAsync(Guid coachId, CancellationToken ct = default) =>
        await db.Exercises.AsNoTracking().Where(e => e.CoachId == coachId).ToListAsync(ct);
```

Trong `backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs`, thêm ngay sau method `ListByIdsAsync`:

```csharp

    // @ADR-f15-import-giao-an-claude-005 NFR-f15-import-giao-an-claude-003: một truy vấn cho cả lần import
    public async Task<IReadOnlyList<Food>> ListAllAsync(Guid coachId, CancellationToken ct = default) =>
        await db.Foods.AsNoTracking().Where(f => f.CoachId == coachId).ToListAsync(ct);
```

- [x] **Step 3: Cập nhật fake trong `backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs`**

Trong `FakeExerciseRepository`, thêm ngay sau method `ListByIdsAsync`:

```csharp

    // F15: như ExerciseRepository.ListAllAsync — mọi bài của coach, kể cả bài ẩn
    public Task<IReadOnlyList<Exercise>> ListAllAsync(Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Exercise>>(Exercises.Where(e => e.CoachId == coachId).ToList());
```

Trong `FakeFoodRepository`, thêm ngay sau method `ListByIdsAsync`:

```csharp

    // F15: như FoodRepository.ListAllAsync — mọi thực phẩm của coach, kể cả đang ẩn
    public Task<IReadOnlyList<Food>> ListAllAsync(Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Food>>(Foods.Where(f => f.CoachId == coachId).ToList());
```

- [x] **Step 4: Tạo helper `backend/tests/Coaching.Application.Tests/Plans/Import/ImportTestLibrary.cs`**

```csharp
using Coaching.Application.Plans.Import;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

/// <summary>F15: thư viện bài tập + danh mục + thực phẩm giả của một coach (nhóm cơ "Ngực"; dụng cụ tạo khi cần).</summary>
internal sealed class ImportTestLibrary
{
    private readonly ExerciseCategory _muscle;

    public ImportTestLibrary(Guid coachId)
    {
        CoachId = coachId;
        _muscle = ExerciseCategory.Create(coachId, CategoryKind.MuscleGroup, "Ngực", 1);
        Categories.Categories.Add(_muscle);
    }

    public Guid CoachId { get; }

    public FakeExerciseRepository Exercises { get; } = new();

    public FakeCategoryRepository Categories { get; } = new();

    public FakeFoodRepository Foods { get; } = new();

    public Exercise AddExercise(string name, string equipment, bool hidden = false, ExerciseDose? dose = null, string? video = null)
    {
        var category = Categories.Categories.FirstOrDefault(c => c.Kind == CategoryKind.Equipment && c.Name == equipment)
            ?? AddEquipment(equipment);
        var exercise = Exercise.Create(CoachId, name, _muscle.Id, category.Id);
        if (dose is not null)
            exercise.SetDose(dose);
        if (video is not null)
            exercise.SetVideo(video);
        if (hidden)
            exercise.Hide();
        Exercises.Exercises.Add(exercise);
        return exercise;
    }

    public Food AddFood(string name, FoodUnit unit = FoodUnit.Gram, bool hidden = false, FoodNutrition? nutrition = null)
    {
        var food = Food.Create(CoachId, name, FoodGroup.Carb, unit);
        if (nutrition is not null)
            food.SetNutrition(nutrition);
        if (hidden)
            food.Hide();
        Foods.Foods.Add(food);
        return food;
    }

    /// <summary>Thêm mọi bài / thực phẩm của file (đơn vị theo lượng ghi trong file), trừ tên trong <paramref name="except"/> và tên đã có.</summary>
    public void AddAll(ClaudePlanHtml file, params string[] except)
    {
        foreach (var (name, equipment) in file.Exercises())
        {
            if (!except.Contains(name) && !Exercises.Exercises.Any(e => e.Name == name))
                AddExercise(name, equipment);
        }
        foreach (var (name, unit) in file.FoodsWithUnits())
        {
            if (!except.Contains(name) && !Foods.Foods.Any(f => f.Name == name))
                AddFood(name, Enum.Parse<FoodUnit>(unit));
        }
    }

    public Task<ImportLibraryIndex> IndexAsync() =>
        ImportLibraryIndex.LoadAsync(Exercises, Categories, Foods, CoachId, CancellationToken.None);

    private ExerciseCategory AddEquipment(string name)
    {
        var category = ExerciseCategory.Create(CoachId, CategoryKind.Equipment, name, Categories.Categories.Count + 1);
        Categories.Categories.Add(category);
        return category;
    }
}
```

- [x] **Step 5: Viết test đỏ `backend/tests/Coaching.Application.Tests/Plans/Import/ImportLibraryIndexTests.cs`**

```csharp
using Coaching.Application.Plans.Import;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class ImportLibraryIndexTests
{
    private readonly ImportTestLibrary _library = new(Guid.NewGuid());

    // @BR-f15-import-giao-an-claude-012 @ADR-f15-import-giao-an-claude-005: bỏ tiền tố thứ tự, không phân biệt hoa thường, trùng dụng cụ
    [Theory]
    [InlineData("A. Rack Pull")]
    [InlineData("C1. Rack Pull")]
    [InlineData("rack pull")]
    [InlineData("Rack Pull")]
    public async Task BR012_Exercise_matches_by_name_without_order_prefix_and_same_equipment(string fileName)
    {
        var rack = _library.AddExercise("Rack Pull", "Barbell");

        var match = (await _library.IndexAsync()).MatchExercise(fileName, "barbell");

        Assert.Equal(rack.Id, match.Item!.Id);
        Assert.Null(match.Reason);
    }

    // @BR-f15-import-giao-an-claude-012: không phân biệt dấu
    [Fact]
    public async Task BR012_Vietnamese_name_matches_without_accents()
    {
        var press = _library.AddExercise("Đẩy ngực máy", "Máy");

        var match = (await _library.IndexAsync()).MatchExercise("B. day nguc may", "may");

        Assert.Equal(press.Id, match.Item!.Id);
    }

    // @BR-f15-import-giao-an-claude-012: khác dụng cụ / đang ẩn / gần giống → chưa khớp, không đoán
    [Fact]
    public async Task BR012_Other_equipment_hidden_or_near_name_does_not_match()
    {
        _library.AddExercise("Rack Pull", "Dumbbell");
        _library.AddExercise("Romanian Deadlift", "Barbell", hidden: true);
        var index = await _library.IndexAsync();

        var otherEquipment = index.MatchExercise("A. Rack Pull", "Barbell");
        var hidden = index.MatchExercise("A. Romanian Deadlift", "Barbell");
        var near = index.MatchExercise("A. Rack Pulls", "Dumbbell");

        Assert.Equal<(Guid?, string?)>((null, UnmatchedReasons.Equipment), (otherEquipment.Item?.Id, otherEquipment.Reason));
        Assert.Equal<(Guid?, string?, string?)>((null, UnmatchedReasons.Hidden, "Romanian Deadlift"),
            (hidden.Item?.Id, hidden.Reason, hidden.HiddenItem?.Name));
        Assert.Equal<(Guid?, string?)>((null, UnmatchedReasons.Missing), (near.Item?.Id, near.Reason));
    }

    // @BR-f15-import-giao-an-claude-013
    [Fact]
    public async Task BR013_Food_matches_by_name_case_and_accent_insensitive()
    {
        var rice = _library.AddFood("Cơm trắng");

        var match = (await _library.IndexAsync()).MatchFood("com TRANG");

        Assert.Equal((rice.Id, FoodUnit.Gram), (match.Item!.Id, match.Item.Unit));
    }

    // @BR-f15-import-giao-an-claude-013
    [Fact]
    public async Task BR013_Hidden_or_missing_food_does_not_match()
    {
        _library.AddFood("Cơm trắng", hidden: true);
        _library.AddFood("Ức gà (cân sống)");
        var index = await _library.IndexAsync();

        Assert.Equal(UnmatchedReasons.Hidden, index.MatchFood("Cơm trắng").Reason);
        Assert.Equal("Cơm trắng", index.MatchFood("Cơm trắng").HiddenItem!.Name);
        Assert.Equal(UnmatchedReasons.Missing, index.MatchFood("Ức gà đã nấu chín").Reason);
    }

    // @ADR-f15-import-giao-an-claude-005: chỉ mục đang hiện dùng được theo Id; tên vẫn đọc được để báo; liều mặc định thư viện giữ lại
    [Fact]
    public async Task ADR005_Only_visible_items_are_available_by_id()
    {
        var hidden = _library.AddExercise("Leg Press", "Machine", hidden: true);
        var dip = _library.AddExercise("Chest Dip", "Bodyweight", dose: ExerciseDose.Create(null, null, null, 1, 2, null));
        var rice = _library.AddFood("Cơm trắng", hidden: true);
        var index = await _library.IndexAsync();

        Assert.Null(index.VisibleExercise(hidden.Id));
        Assert.Equal("Leg Press", index.ExerciseName(hidden.Id));
        Assert.Equal("1-2", index.VisibleExercise(dip.Id)!.DefaultDose.Rir);
        Assert.Null(index.VisibleFood(rice.Id));
        Assert.Equal("Cơm trắng", index.FoodName(rice.Id));
        Assert.Equal("rack pull|barbell", ImportLibraryIndex.ExerciseKey("A. Rack Pull", "Barbell"));
        Assert.Equal("com trang", ImportLibraryIndex.FoodKey("Cơm Trắng"));
    }
}
```

- [x] **Step 6: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.ImportLibraryIndex"`
Expected: FAIL — `CS0246: The type or namespace name 'ImportLibraryIndex' could not be found`.

- [x] **Step 7: Tạo `backend/src/Coaching.Application/Plans/Import/ImportLibraryIndex.cs`**

```csharp
using System.Text.RegularExpressions;
using Coaching.Domain.Common;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Import;

/// <summary>Một bài trong thư viện của coach (kể cả bài ẩn), khoá tên + khoá dụng cụ theo LibraryNameKey.</summary>
public sealed record LibraryExercise(Guid Id, string Name, string NameKey, string Equipment, string EquipmentKey, bool IsHidden, PlanDose DefaultDose);

public sealed record LibraryFood(Guid Id, string Name, string NameKey, FoodUnit Unit, bool IsHidden);

/// <summary>Kết quả khớp một tên: <see cref="Item"/> = mục đang hiện khớp; không thì <see cref="Reason"/> (UnmatchedReasons) và, nếu lý do là
/// "hidden", <see cref="HiddenItem"/> = mục ẩn trùng tên.</summary>
public sealed record LibraryMatch<T>(T? Item, string? Reason, T? HiddenItem) where T : class;

/// <summary>Lý do tên trong file chưa khớp thư viện (mã gửi web).</summary>
public static class UnmatchedReasons
{
    public const string Missing = "missing";
    public const string Hidden = "hidden";
    public const string Ambiguous = "ambiguous";
    public const string Equipment = "equipment";
}

/// <summary>
/// @ADR-f15-import-giao-an-claude-005: thư viện bài + danh mục + thực phẩm của coach nạp MỘT lần (3 truy vấn — NFR-f15-import-giao-an-claude-003),
/// tra theo khoá. Khoá bài = LibraryNameKey(tên bỏ tiền tố ^[A-Z]\d*\.\s*) | LibraryNameKey(dụng cụ); khớp khi đúng một bài đang hiện cùng khoá.
/// Khoá thực phẩm = LibraryNameKey(tên). NFR-f15-import-giao-an-claude-002: chỉ thư viện của coach đang đăng nhập.
/// </summary>
public sealed class ImportLibraryIndex
{
    private static readonly Regex OrderPrefix = new(@"^[A-Z]\d*\.\s*", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private readonly Dictionary<Guid, LibraryExercise> _exercises;
    private readonly ILookup<string, LibraryExercise> _exercisesByName;
    private readonly Dictionary<Guid, LibraryFood> _foods;
    private readonly ILookup<string, LibraryFood> _foodsByName;

    private ImportLibraryIndex(IReadOnlyList<LibraryExercise> exercises, IReadOnlyList<LibraryFood> foods)
    {
        _exercises = exercises.ToDictionary(e => e.Id);
        _exercisesByName = exercises.ToLookup(e => e.NameKey, StringComparer.Ordinal);
        _foods = foods.ToDictionary(f => f.Id);
        _foodsByName = foods.ToLookup(f => f.NameKey, StringComparer.Ordinal);
    }

    public static async Task<ImportLibraryIndex> LoadAsync(IExerciseRepository exercises, IExerciseCategoryRepository categories,
        IFoodRepository foods, Guid coachId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(exercises);
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(foods);

        var allExercises = await exercises.ListAllAsync(coachId, ct);
        var catalog = (await categories.ListAsync(coachId, ct)).ToDictionary(c => c.Id);
        var allFoods = await foods.ListAllAsync(coachId, ct);

        var libraryExercises = allExercises.Select(e =>
        {
            var equipment = catalog.GetValueOrDefault(e.EquipmentId);
            return new LibraryExercise(e.Id, e.Name, e.NameKey, equipment?.Name ?? "", equipment?.NameKey ?? "", e.IsHidden,
                PlanDose.FromLibrary(e.Dose));
        }).ToList();
        var libraryFoods = allFoods.Select(f => new LibraryFood(f.Id, f.Name, f.NameKey, f.Unit, f.IsHidden)).ToList();
        return new ImportLibraryIndex(libraryExercises, libraryFoods);
    }

    /// <summary>"A. Rack Pull" / "C1. Cable Crossover" → "Rack Pull" / "Cable Crossover".</summary>
    public static string StripOrder(string? name) => OrderPrefix.Replace((name ?? "").Trim(), "", 1);

    public static string ExerciseKey(string? fileName, string? equipment) =>
        $"{LibraryNameKey.For(StripOrder(fileName))}|{LibraryNameKey.For(equipment)}";

    public static string FoodKey(string? fileName) => LibraryNameKey.For(fileName);

    // @BR-f15-import-giao-an-claude-012: trùng tên (bỏ tiền tố, không phân biệt hoa thường và dấu) và trùng dụng cụ, bài đang hiện
    public LibraryMatch<LibraryExercise> MatchExercise(string? fileName, string? equipment)
    {
        var sameName = _exercisesByName[LibraryNameKey.For(StripOrder(fileName))].ToList();
        var equipmentKey = LibraryNameKey.For(equipment);
        var sameEquipment = sameName.Where(e => e.EquipmentKey == equipmentKey).ToList();
        var visible = sameEquipment.Where(e => !e.IsHidden).ToList();
        if (visible.Count == 1)
            return new LibraryMatch<LibraryExercise>(visible[0], null, null);
        if (visible.Count > 1)
            return new LibraryMatch<LibraryExercise>(null, UnmatchedReasons.Ambiguous, null);
        if (sameEquipment.Count > 0)
            return new LibraryMatch<LibraryExercise>(null, UnmatchedReasons.Hidden, sameEquipment[0]);
        return new LibraryMatch<LibraryExercise>(null, sameName.Count > 0 ? UnmatchedReasons.Equipment : UnmatchedReasons.Missing, null);
    }

    // @BR-f15-import-giao-an-claude-013: trùng tên (không phân biệt hoa thường và dấu), thực phẩm đang hiện
    public LibraryMatch<LibraryFood> MatchFood(string? fileName)
    {
        var sameName = _foodsByName[FoodKey(fileName)].ToList();
        var visible = sameName.Where(f => !f.IsHidden).ToList();
        if (visible.Count == 1)
            return new LibraryMatch<LibraryFood>(visible[0], null, null);
        if (visible.Count > 1)
            return new LibraryMatch<LibraryFood>(null, UnmatchedReasons.Ambiguous, null);
        return sameName.Count > 0
            ? new LibraryMatch<LibraryFood>(null, UnmatchedReasons.Hidden, sameName[0])
            : new LibraryMatch<LibraryFood>(null, UnmatchedReasons.Missing, null);
    }

    /// <summary>Bài coach chọn tay — chỉ bài đang hiện của chính coach (NFR-f15-import-giao-an-claude-002).</summary>
    public LibraryExercise? VisibleExercise(Guid id) => _exercises.TryGetValue(id, out var e) && !e.IsHidden ? e : null;

    public LibraryFood? VisibleFood(Guid id) => _foods.TryGetValue(id, out var f) && !f.IsHidden ? f : null;

    public string? ExerciseName(Guid id) => _exercises.GetValueOrDefault(id)?.Name;

    public string? FoodName(Guid id) => _foods.GetValueOrDefault(id)?.Name;
}
```

- [x] **Step 8: Chạy test, xác nhận xanh (và không vỡ test plan cũ)**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans"`
Expected: PASS (mọi test `Plans.*`, kể cả `ImportLibraryIndexTests` 9 test).

Run: `dotnet build backend/src/Coaching.Infrastructure/Coaching.Infrastructure.csproj`
Expected: `Build succeeded. 0 Warning(s) 0 Error(s)`.

- [x] **Step 9: Commit**

```bash
git add backend/src/Coaching.Domain/Exercises/IExerciseRepository.cs backend/src/Coaching.Domain/Foods/IFoodRepository.cs \
  backend/src/Coaching.Infrastructure/Persistence/Repositories/ExerciseRepository.cs \
  backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs \
  backend/src/Coaching.Application/Plans/Import/ImportLibraryIndex.cs \
  backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs \
  backend/tests/Coaching.Application.Tests/Plans/Import/ImportTestLibrary.cs \
  backend/tests/Coaching.Application.Tests/Plans/Import/ImportLibraryIndexTests.cs
git commit -m "$(cat <<'EOF'
feat(api): F15 T4 chỉ mục thư viện khớp bài tập và thực phẩm khi import

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 5: Kiểm gom ràng buộc nội dung phase

> **Bổ sung sau plan review (bắt buộc):** kiểm gom thêm tên buổi trống (`session.name_required`), tên bữa trống (`meal.name_required`) và bữa có giờ kết thúc mà thiếu giờ bắt đầu (`meal.time_incomplete`), kèm unit test — để báo đủ một lần (BR-031).

**Files:**
- Create: `backend/src/Coaching.Application/Plans/Import/PlanImportDtos.cs`
- Create: `backend/src/Coaching.Application/Plans/Import/ImportPhaseChecks.cs`
- Test: `backend/tests/Coaching.Application.Tests/Plans/Import/ImportPhaseChecksTests.cs`

**Interfaces:**
- Consumes: `SavePhaseCommand`, `SessionDraft`, `SessionExerciseDraft`, `SupplementCommand`; hằng số `Phase.NameMaxLength/GoalMaxLength/NoteMaxLength/MinWeeks/MaxWeeks/MinSessions/MaxSessions`, `PhaseSession.NameMaxLength/MuscleGroupsMaxLength`, `SessionExercise.NoteMaxLength`, `PhaseSupplement.NameMaxLength/DoseMaxLength`.
- Produces: `public sealed record PlanImportViolationDto(int Phase, string Field, string Code, string Message)`; `public static class ImportPhaseChecks { public static IReadOnlyList<PlanImportViolationDto> Check(int phase, SavePhaseCommand command, IReadOnlyList<string?> scheduleDays, IReadOnlyDictionary<string, string?> sessionNames); }`.

**Owns:** `@BR-f15-import-giao-an-claude-031` | `@ADR-f15-import-giao-an-claude-007`

- [x] **Step 1: Viết test đỏ `backend/tests/Coaching.Application.Tests/Plans/Import/ImportPhaseChecksTests.cs`**

```csharp
using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Import;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class ImportPhaseChecksTests
{
    private static readonly IReadOnlyList<string?> Days = ["p1_s1", null, null, null, null, null, null];
    private static readonly IReadOnlyDictionary<string, string?> Names = new Dictionary<string, string?> { ["p1_s1"] = "Pull" };

    private static SavePhaseCommand Valid() => new("Phase 2: Accumulation 2", new DateOnly(2026, 11, 10), 4, 5, "Recomposition", null,
        [new SessionDraft(null, "Pull", "PULL", null, null, null, 0, [new SessionExerciseDraft(null, Guid.NewGuid(), 3, "8-10", "2", null, 120, null)])],
        null, Supplements: [new SupplementCommand("Creatine", "5 gram", "PreWorkout", null)]);

    // @BR-f15-import-giao-an-claude-031
    [Fact]
    public void BR031_Valid_phase_has_no_violation() => Assert.Empty(ImportPhaseChecks.Check(0, Valid(), Days, Names));

    // @BR-f15-import-giao-an-claude-031 @ADR-f15-import-giao-an-claude-007: báo đủ mọi vi phạm, không dừng ở lỗi đầu
    [Fact]
    public void BR031_Every_violation_is_reported_not_only_the_first()
    {
        var command = Valid() with
        {
            Name = new string('P', 120),
            Weeks = 60,
            SessionsPerWeek = 8,
            Goal = new string('g', 201),
            Sessions = [new SessionDraft(null, new string('s', 101), null, new string('m', 201), null, null, 0,
                [new SessionExerciseDraft(null, Guid.NewGuid(), 3, "8-10", "2", null, 120, new string('n', 501))])],
            Supplements = [new SupplementCommand("", new string('d', 101), "PreWorkout", null)],
        };

        var found = ImportPhaseChecks.Check(1, command, Days, Names).Select(v => (v.Phase, v.Code)).ToList();

        Assert.Equal(new[]
        {
            (1, "phase.name_too_long"), (1, "phase.weeks_out_of_range"), (1, "phase.sessions_per_week_out_of_range"),
            (1, "phase.goal_too_long"), (1, "session.name_too_long"), (1, "session.muscle_groups_too_long"), (1, "plan.note_too_long"),
            (1, "supplement.name_required"), (1, "supplement.dose_too_long"),
        }, found);
    }

    // @ADR-f15-import-giao-an-claude-007: câu báo dùng chính hằng số giới hạn của domain
    [Fact]
    public void ADR007_Messages_use_the_domain_limits()
    {
        var violation = Assert.Single(ImportPhaseChecks.Check(0, Valid() with { Name = new string('P', 120) }, Days, Names));

        Assert.Equal(("name", $"Tên phase tối đa {Phase.NameMaxLength} ký tự."), (violation.Field, violation.Message));
    }

    // @BR-f15-import-giao-an-claude-031: lịch tuần xếp một buổi vào hai thứ — mỗi buổi chỉ một thứ
    [Fact]
    public void BR031_Session_scheduled_on_two_days_is_a_violation()
    {
        IReadOnlyList<string?> days = ["p1_s1", null, null, "p1_s1", null, null, null];

        var violation = Assert.Single(ImportPhaseChecks.Check(0, Valid(), days, Names));

        Assert.Equal(("schedule", "session.duplicate", "Buổi \"Pull\" được xếp vào nhiều thứ; mỗi buổi chỉ xếp vào một thứ."),
            (violation.Field, violation.Code, violation.Message));
    }
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.ImportPhaseChecks"`
Expected: FAIL — `CS0103: The name 'ImportPhaseChecks' does not exist in the current context`.

- [x] **Step 3: Tạo `backend/src/Coaching.Application/Plans/Import/PlanImportDtos.cs`**

```csharp
namespace Coaching.Application.Plans.Import;

/// <summary>@BR-f15-import-giao-an-claude-031: một vi phạm ràng buộc nội dung — <see cref="Phase"/> = chỉ số phase trong file (0..n-1).</summary>
public sealed record PlanImportViolationDto(int Phase, string Field, string Code, string Message);
```

- [x] **Step 4: Tạo `backend/src/Coaching.Application/Plans/Import/ImportPhaseChecks.cs`**

```csharp
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-007 @BR-f15-import-giao-an-claude-031: kiểm gom (không dừng ở lỗi đầu) ràng buộc nội dung phase trước khi
/// ghi — tên phase ≤ 100, tuần 1–52, buổi/tuần 1–7, mục tiêu ≤ 200, ghi chú lịch ≤ 2000, tên buổi ≤ 100, nhóm cơ ≤ 200, ghi chú bài ≤ 500,
/// tên/liều bổ sung ≤ 100, mỗi thứ ≤ 1 buổi — dùng chính hằng số của domain. Domain vẫn là lưới an toàn (DomainException → 400).
/// </summary>
public static class ImportPhaseChecks
{
    public static IReadOnlyList<PlanImportViolationDto> Check(int phase, SavePhaseCommand command, IReadOnlyList<string?> scheduleDays,
        IReadOnlyDictionary<string, string?> sessionNames)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(scheduleDays);
        ArgumentNullException.ThrowIfNull(sessionNames);

        var found = new List<PlanImportViolationDto>();
        void Add(string field, string code, string message) => found.Add(new PlanImportViolationDto(phase, field, code, message));

        // @BR-f05a-phase-buoi-tap-003
        var name = command.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            Add("name", "phase.name_required", "Nhập tên phase.");
        else if (name.Length > Phase.NameMaxLength)
            Add("name", "phase.name_too_long", $"Tên phase tối đa {Phase.NameMaxLength} ký tự.");

        // @BR-f05a-phase-buoi-tap-005
        if (command.Weeks is not { } weeks || weeks is < Phase.MinWeeks or > Phase.MaxWeeks)
            Add("weeks", "phase.weeks_out_of_range", $"Số tuần phải từ {Phase.MinWeeks} đến {Phase.MaxWeeks}.");

        // @BR-f05a-phase-buoi-tap-012
        if (command.SessionsPerWeek is not { } perWeek || perWeek is < Phase.MinSessions or > Phase.MaxSessions)
            Add("sessionsPerWeek", "phase.sessions_per_week_out_of_range",
                $"Số buổi mỗi tuần phải từ {Phase.MinSessions} đến {Phase.MaxSessions}.");

        // @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011
        if (TooLong(command.Goal, Phase.GoalMaxLength))
            Add("goal", "phase.goal_too_long", $"Mục tiêu phase tối đa {Phase.GoalMaxLength} ký tự.");
        if (TooLong(command.ScheduleNote, Phase.NoteMaxLength))
            Add("scheduleNote", "phase.note_too_long", $"Ghi chú lịch tuần tối đa {Phase.NoteMaxLength} ký tự.");

        var sessions = command.Sessions ?? [];
        for (var i = 0; i < sessions.Count; i++)
        {
            var session = sessions[i];
            // @BR-f05a-phase-buoi-tap-017
            var sessionName = session.Name?.Trim();
            if (string.IsNullOrEmpty(sessionName))
                Add($"sessions[{i}].name", "session.name_required", "Nhập tên buổi.");
            else if (sessionName.Length > PhaseSession.NameMaxLength)
                Add($"sessions[{i}].name", "session.name_too_long", $"Tên buổi tối đa {PhaseSession.NameMaxLength} ký tự.");
            if (TooLong(session.MuscleGroups, PhaseSession.MuscleGroupsMaxLength))
                Add($"sessions[{i}].muscleGroups", "session.muscle_groups_too_long",
                    $"Nhóm cơ chính tối đa {PhaseSession.MuscleGroupsMaxLength} ký tự.");
            for (var j = 0; j < session.Exercises.Count; j++)
            {
                if (TooLong(session.Exercises[j].Note, SessionExercise.NoteMaxLength))
                    Add($"sessions[{i}].exercises[{j}].note", "plan.note_too_long",
                        $"Ghi chú của bài tối đa {SessionExercise.NoteMaxLength} ký tự.");
            }
        }

        // @BR-f05a-phase-buoi-tap-014: mỗi thứ ≤ 1 buổi
        if (sessions.Where(s => s.Weekday is not null).GroupBy(s => s.Weekday).Any(g => g.Count() > 1))
            Add("sessions.weekday", "session.weekday_taken", "Mỗi thứ chỉ có một buổi.");

        // @BR-f05a-phase-buoi-tap-015: buổi chỉ có một thứ — lịch tuần của file xếp cùng buổi vào hai thứ là vi phạm
        foreach (var key in scheduleDays.OfType<string>().Where(k => k.Length > 0).GroupBy(k => k, StringComparer.Ordinal)
                     .Where(g => g.Count() > 1).Select(g => g.Key))
        {
            var label = sessionNames.TryGetValue(key, out var sessionLabel) && sessionLabel is not null ? sessionLabel : key;
            Add("schedule", "session.duplicate", $"Buổi \"{label}\" được xếp vào nhiều thứ; mỗi buổi chỉ xếp vào một thứ.");
        }

        var supplements = command.Supplements ?? [];
        for (var k = 0; k < supplements.Count; k++)
        {
            if (supplements[k] is not { } supplement)
                continue;
            // @BR-f05b-thuc-don-chi-tieu-028
            var supplementName = supplement.Name?.Trim();
            if (string.IsNullOrEmpty(supplementName))
                Add($"supplements[{k}].name", "supplement.name_required", "Nhập tên thực phẩm bổ sung.");
            else if (supplementName.Length > PhaseSupplement.NameMaxLength)
                Add($"supplements[{k}].name", "supplement.name_too_long",
                    $"Tên thực phẩm bổ sung tối đa {PhaseSupplement.NameMaxLength} ký tự.");
            // @BR-f05b-thuc-don-chi-tieu-029
            if (TooLong(supplement.Dose, PhaseSupplement.DoseMaxLength))
                Add($"supplements[{k}].dose", "supplement.dose_too_long", $"Liều dùng tối đa {PhaseSupplement.DoseMaxLength} ký tự.");
        }

        return found;
    }

    private static bool TooLong(string? text, int maxLength) => !string.IsNullOrWhiteSpace(text) && text.Trim().Length > maxLength;
}
```

- [x] **Step 5: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.ImportPhaseChecks"`
Expected: PASS (4 test).

- [x] **Step 6: Commit**

```bash
git add backend/src/Coaching.Application/Plans/Import/PlanImportDtos.cs backend/src/Coaching.Application/Plans/Import/ImportPhaseChecks.cs \
  backend/tests/Coaching.Application.Tests/Plans/Import/ImportPhaseChecksTests.cs
git commit -m "$(cat <<'EOF'
feat(api): F15 T5 kiểm gom ràng buộc nội dung phase import

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---
### Task 6: Bộ phân tích import — phase, ngày, buổi, bài và quyết định của coach

> **Bổ sung sau plan review (bắt buộc):** lịch tuần trỏ **cùng một buổi** vào 2 thứ trở lên → không lặng lẽ bỏ thứ sau: thêm vi phạm `{ phase, field: "schedule", code: "session.weekday_duplicate" }` (chặn tạo, mỗi buổi tối đa 1 thứ — BR-031), kèm unit test.

**Files:**
- Modify: `backend/src/Coaching.Application/Plans/Import/PlanImportDtos.cs` (thêm mọi DTO + decisions)
- Create: `backend/src/Coaching.Application/Plans/Import/PlanImportAnalyzer.cs`
- Test: `backend/tests/Coaching.Application.Tests/Plans/Import/PlanImportAnalyzerTests.cs`

**Interfaces:**
- Consumes: Task 1 `ClaudePlanFile`/`ClaudePlanReader`; Task 2 `ImportSuggestions.Sets/Reps/Rir/Rest/SessionType/CombinedNote/ExerciseNote/DoseCode`, `ImportReading`; Task 4 `ImportLibraryIndex`, `LibraryExercise`, `LibraryFood`, `UnmatchedReasons`, `ImportTestLibrary`; Task 5 `ImportPhaseChecks.Check`, `PlanImportViolationDto`; `SavePhaseCommand`, `SessionDraft`, `SessionExerciseDraft`, `PhaseTimeline.Of`.
- Produces:
  - `public sealed record PlanImportDecisions(IReadOnlyList<int>? Phases, DateOnly? StartDate, IReadOnlyList<PlanImportExerciseChoice>? Exercises, IReadOnlyList<PlanImportFoodChoice>? Foods, IReadOnlyList<PlanImportConfirmation>? Confirmations)` + `static PlanImportDecisions None`; `PlanImportExerciseChoice(string Key, Guid? ExerciseId)`, `PlanImportFoodChoice(string Key, Guid? FoodId)`, `PlanImportConfirmation(string Id, string? Value)`.
  - DTO: `PlanImportPreviewDto(DateOnly? FileStartDate, DateOnly? SuggestedStartDate, IReadOnlyList<PlanImportPhaseDto> Phases, IReadOnlyList<PlanImportUnmatchedDto> Unmatched, IReadOnlyList<PlanImportIssueDto> Issues, IReadOnlyList<PlanImportViolationDto> Violations)`, `PlanImportPhaseDto(int Index, string? Name, int? Weeks, int? SessionsPerWeek, string? Goal, string? ScheduleNote, DateOnly? StartDate, DateOnly? EndDate, bool Selected, IReadOnlyList<PlanImportSessionDto> Sessions, IReadOnlyList<PlanImportMealDto> Meals, IReadOnlyList<PlanImportSupplementDto> Supplements, PlanImportTargetsDto Targets)`, `PlanImportSessionDto(string Id, string? Name, int? Weekday, string? Type, string? MuscleGroups, IReadOnlyList<PlanImportExerciseDto> Exercises)`, `PlanImportExerciseDto(string Id, string? FileName, string? Equipment, Guid? ExerciseId, string? LibraryName, int? Sets, string? Reps, string? Rir, int? RestSeconds, string? Note)`, `PlanImportMealDto(string? Name, string? StartTime, string? EndTime, IReadOnlyList<PlanImportMealItemDto> Items)`, `PlanImportMealItemDto(string Id, string? FileName, string? FileQuantity, Guid? FoodId, string? LibraryName, string? Unit, decimal? Quantity)`, `PlanImportSupplementDto(string Id, string? Name, string? Dose, string? Group)`, `PlanImportTargetsDto(string? Steps, string? Water, string? Salt)`, `PlanImportUnmatchedDto(string Key, string Kind, string FileName, string? Equipment, string Reason, int Usages)`, `PlanImportIssueDto(string Id, int Phase, string Where, string Kind, string? FileValue, string? Suggestion, IReadOnlyList<string>? Options, string? Unit, bool Confirmed)`, `PlanImportLibraryItemDto(string Kind, string Name)`, `PlanImportCreatedDto(IReadOnlyList<Guid> PhaseIds)`; `ImportIssueKinds` (Sets, Reps, Rir, Rest, Quantity, Type, Target, Group, Note).
  - `public sealed record PlanImportAnalysis(DateOnly? FileStartDate, DateOnly? StartDate, IReadOnlyList<AnalyzedPhase> Phases, IReadOnlyList<PlanImportUnmatchedDto> Unmatched, IReadOnlyList<PlanImportIssueDto> Issues, IReadOnlyList<PlanImportViolationDto> Violations, IReadOnlyList<PlanImportLibraryItemDto> LibraryChanged)` với `Selected`, `Pending`, `ToPreview()`; `public sealed record AnalyzedPhase(PlanImportPhaseDto View, SavePhaseCommand Command)`; `public static class PlanImportAnalyzer { public static PlanImportAnalysis Analyze(ClaudePlanFile file, PlanImportDecisions decisions, ImportLibraryIndex library); }`.

**Owns:** `@BR-f15-import-giao-an-claude-006`, `@BR-f15-import-giao-an-claude-008`, `@BR-f15-import-giao-an-claude-009`, `@BR-f15-import-giao-an-claude-010`, `@BR-f15-import-giao-an-claude-011`, `@BR-f15-import-giao-an-claude-014` | `@ADR-f15-import-giao-an-claude-004`

- [x] **Step 1: Viết test đỏ `backend/tests/Coaching.Application.Tests/Plans/Import/PlanImportAnalyzerTests.cs`**

```csharp
using Coaching.Application.Plans.Import;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class PlanImportAnalyzerTests
{
    private static readonly DateOnly Nov10 = new(2026, 11, 10);

    private readonly ImportTestLibrary _library = new(Guid.NewGuid());

    private async Task<PlanImportAnalysis> AnalyzeAsync(ClaudePlanHtml html, PlanImportDecisions? decisions = null) =>
        PlanImportAnalyzer.Analyze(ClaudePlanReader.Read(html.ToBytes()).Value, decisions ?? PlanImportDecisions.None, await _library.IndexAsync());

    // @BR-f15-import-giao-an-claude-006: mặc định mọi phase của file đều được chọn
    [Fact]
    public async Task BR006_Every_phase_is_selected_by_default()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var analysis = await AnalyzeAsync(html);

        Assert.Equal(new[] { true, true }, analysis.Phases.Select(p => p.View.Selected));
        Assert.Equal(2, analysis.Selected.Count);
        Assert.Empty(analysis.Unmatched);
        Assert.Empty(analysis.Issues);
        Assert.Empty(analysis.Violations);
    }

    // @BR-f15-import-giao-an-claude-006: chỉ phase được chọn được dựng; chọn rỗng = không phase nào
    [Fact]
    public async Task BR006_Only_chosen_phases_are_selected_and_an_empty_choice_selects_none()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var only = await AnalyzeAsync(html, PlanImportDecisions.None with { Phases = [1] });
        var none = await AnalyzeAsync(html, PlanImportDecisions.None with { Phases = [] });

        Assert.Equal(new[] { false, true }, only.Phases.Select(p => p.View.Selected));
        Assert.Equal("Phase 3: Intensification 1", Assert.Single(only.Selected).Command.Name);
        Assert.Empty(none.Selected);
    }

    // @BR-f15-import-giao-an-claude-008: phase đầu bắt đầu ngày coach chọn; gợi ý = ngày trong file
    [Fact]
    public async Task BR008_First_phase_starts_on_the_file_date_unless_the_coach_picks_one()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var fromFile = await AnalyzeAsync(html);
        var chosen = await AnalyzeAsync(html, PlanImportDecisions.None with { StartDate = new DateOnly(2027, 1, 4) });

        Assert.Equal<DateOnly?>(Nov10, fromFile.FileStartDate);
        Assert.Equal<DateOnly?>(Nov10, fromFile.Selected[0].Command.StartDate);
        Assert.Equal<DateOnly?>(new DateOnly(2027, 1, 4), chosen.Selected[0].Command.StartDate);
        Assert.Equal<DateOnly?>(Nov10, chosen.FileStartDate);
    }

    // @BR-f15-import-giao-an-claude-009: phase được chọn kế tiếp bắt đầu ngay sau ngày kết thúc của phase được chọn liền trước
    [Fact]
    public async Task BR009_Next_selected_phase_starts_the_day_after_the_previous_one_ends()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var both = await AnalyzeAsync(html);
        var onlySecond = await AnalyzeAsync(html, PlanImportDecisions.None with { Phases = [1] });

        Assert.Equal<(DateOnly?, DateOnly?)>((Nov10, new DateOnly(2026, 12, 7)), (both.Phases[0].View.StartDate, both.Phases[0].View.EndDate));
        Assert.Equal<DateOnly?>(new DateOnly(2026, 12, 8), both.Phases[1].Command.StartDate);
        Assert.Null(onlySecond.Phases[0].View.StartDate);
        Assert.Equal<DateOnly?>(Nov10, onlySecond.Phases[1].Command.StartDate);
    }

    // @BR-f15-import-giao-an-claude-010
    [Fact]
    public async Task BR010_Phase_info_comes_from_the_file()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var command = (await AnalyzeAsync(html)).Selected[0].Command;

        Assert.Equal<(string?, int?, int?, string?, string?)>(("Phase 2: Accumulation 2", 4, 5, "Recomposition", "Tập 5 buổi/tuần, nghỉ 2 ngày."),
            (command.Name, command.Weeks, command.SessionsPerWeek, command.Goal, command.ScheduleNote));
    }

    // @BR-f15-import-giao-an-claude-011: thứ theo lịch tuần; buổi không có trong lịch vẫn nhập, chưa xếp thứ
    [Fact]
    public async Task BR011_Sessions_take_their_weekday_from_the_schedule_and_unscheduled_sessions_have_none()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].AddSession(ClaudePlan.Session("p1_s9", "ARMS", "Arms").AddExercise(ClaudePlan.Exercise("A. Cable Curl", "Cable")));
        _library.AddAll(html);

        var sessions = (await AnalyzeAsync(html)).Selected[0].Command.Sessions!;

        Assert.Equal(new (string?, int?)[] { ("Pull", 0), ("Push", 1), ("Posterior", 2), ("Pull 2", 4), ("Push 2", 5), ("Arms", null) },
            sessions.Select(s => (s.Name, s.Weekday)));
    }

    // @BR-f15-import-giao-an-claude-012 @BR-f15-import-giao-an-claude-014: mục coach chọn áp cho mọi chỗ dùng tên đó; tên bị bỏ → bỏ mọi dòng
    [Fact]
    public async Task BR014_Chosen_library_item_applies_to_every_use_and_a_dropped_name_removes_its_rows()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].SessionNamed("Pull").AddExercise(ClaudePlan.Exercise("B. Nordic Curl", "Bodyweight"));
        html.Phases[0].SessionNamed("Push").AddExercise(ClaudePlan.Exercise("B. Pull Up", "Bodyweight"));
        html.Phases[1].SessionNamed("Upper 1").AddExercise(ClaudePlan.Exercise("C. Pull Up", "Bodyweight"));
        _library.AddAll(html, "Nordic Curl", "Pull Up");
        var chinUp = _library.AddExercise("Chin Up", "Bodyweight");

        var open = await AnalyzeAsync(html);
        var pullUp = open.Unmatched.Single(u => u.FileName == "B. Pull Up");
        var nordic = open.Unmatched.Single(u => u.FileName == "B. Nordic Curl");
        var decided = await AnalyzeAsync(html, PlanImportDecisions.None with
        {
            Exercises = [new PlanImportExerciseChoice(pullUp.Key, chinUp.Id), new PlanImportExerciseChoice(nordic.Key, null)],
        });

        Assert.Equal((2, UnmatchedReasons.Missing, "exercise"), (pullUp.Usages, pullUp.Reason, pullUp.Kind));
        Assert.Empty(decided.Unmatched);
        var rows = decided.Selected.SelectMany(p => p.Command.Sessions!).SelectMany(s => s.Exercises).ToList();
        Assert.Equal(2, rows.Count(r => r.ExerciseId == chinUp.Id));
        Assert.Single(decided.Selected[0].Command.Sessions!.Single(s => s.Name == "Pull").Exercises);
        Assert.DoesNotContain(decided.Selected[0].View.Sessions.Single(s => s.Name == "Pull").Exercises, e => e.FileName == "B. Nordic Curl");
    }

    // @ADR-f15-import-giao-an-claude-004: vấn đề có id theo đường dẫn; xác nhận hợp lệ thì dùng, không hợp lệ thì vẫn chờ
    [Fact]
    public async Task ADR004_Issues_have_stable_path_ids_and_a_valid_confirmation_resolves_them()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].ExerciseNamed("Incline Chest Press")["reps"] = "4–6";
        html.Phases[1].SessionNamed("Upper 1")["code"] = "UPPER 1";
        _library.AddAll(html);

        var open = await AnalyzeAsync(html);
        var invalid = await AnalyzeAsync(html, PlanImportDecisions.None with { Confirmations = [new PlanImportConfirmation("p0.s1.e0.reps", "4-6")] });
        var done = await AnalyzeAsync(html, PlanImportDecisions.None with
        {
            Confirmations = [new PlanImportConfirmation("p0.s1.e0.reps", "6-8"), new PlanImportConfirmation("p1.s0.type", "UPPER")],
        });

        Assert.Equal(new[] { "p0.s1.e0.reps", "p1.s0.type" }, open.Pending);
        var reps = open.Issues.Single(i => i.Id == "p0.s1.e0.reps");
        Assert.Equal<(string, string?, string?, bool, int)>(("reps", "4–6", "5-6", false, 0), (reps.Kind, reps.FileValue, reps.Suggestion, reps.Confirmed, reps.Phase));
        Assert.Contains("p0.s1.e0.reps", invalid.Pending);
        Assert.Empty(done.Pending);
        Assert.Equal("6-8", done.Selected[0].Command.Sessions![1].Exercises[0].Reps);
        Assert.Equal("UPPER", done.Selected[1].Command.Sessions![0].Type);
    }

    // @BR-f15-import-giao-an-claude-031 (Task 5): vi phạm chỉ tính cho phase được chọn
    [Fact]
    public async Task BR031_Violations_are_reported_for_selected_phases_only()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1]["weeks"] = 60;
        _library.AddAll(html);

        var both = await AnalyzeAsync(html);
        var firstOnly = await AnalyzeAsync(html, PlanImportDecisions.None with { Phases = [0] });

        Assert.Equal((1, "phase.weeks_out_of_range"), (Assert.Single(both.Violations).Phase, both.Violations[0].Code));
        Assert.Empty(firstOnly.Violations);
    }
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.PlanImportAnalyzer"`
Expected: FAIL — `CS0246: The type or namespace name 'PlanImportAnalysis' could not be found` (và `PlanImportDecisions`).

- [x] **Step 3: Thay toàn bộ `backend/src/Coaching.Application/Plans/Import/PlanImportDtos.cs`**

```csharp
namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-004 @ADR-f15-import-giao-an-claude-001: quyết định của coach gửi kèm file ở cả xem trước và tạo.
/// <see cref="Phases"/> = chỉ số phase được chọn (null = mọi phase — @BR-f15-import-giao-an-claude-006); <see cref="StartDate"/> null ở xem
/// trước = ngày trong file; ánh xạ tên theo khoá (Id null = bỏ mọi dòng tên đó); xác nhận theo id vấn đề (Value null = để trống).
/// </summary>
public sealed record PlanImportDecisions(
    IReadOnlyList<int>? Phases,
    DateOnly? StartDate,
    IReadOnlyList<PlanImportExerciseChoice>? Exercises,
    IReadOnlyList<PlanImportFoodChoice>? Foods,
    IReadOnlyList<PlanImportConfirmation>? Confirmations)
{
    public static readonly PlanImportDecisions None = new(null, null, null, null, null);
}

public sealed record PlanImportExerciseChoice(string Key, Guid? ExerciseId);

public sealed record PlanImportFoodChoice(string Key, Guid? FoodId);

public sealed record PlanImportConfirmation(string Id, string? Value);

/// <summary>Bản xem trước (tech-design API Contracts). Ngày "yyyy-MM-dd"; phase chưa chọn có StartDate/EndDate null.</summary>
public sealed record PlanImportPreviewDto(
    DateOnly? FileStartDate,
    DateOnly? SuggestedStartDate,
    IReadOnlyList<PlanImportPhaseDto> Phases,
    IReadOnlyList<PlanImportUnmatchedDto> Unmatched,
    IReadOnlyList<PlanImportIssueDto> Issues,
    IReadOnlyList<PlanImportViolationDto> Violations);

public sealed record PlanImportPhaseDto(
    int Index,
    string? Name,
    int? Weeks,
    int? SessionsPerWeek,
    string? Goal,
    string? ScheduleNote,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool Selected,
    IReadOnlyList<PlanImportSessionDto> Sessions,
    IReadOnlyList<PlanImportMealDto> Meals,
    IReadOnlyList<PlanImportSupplementDto> Supplements,
    PlanImportTargetsDto Targets);

public sealed record PlanImportSessionDto(string Id, string? Name, int? Weekday, string? Type, string? MuscleGroups,
    IReadOnlyList<PlanImportExerciseDto> Exercises);

/// <summary>Một dòng bài: <see cref="ExerciseId"/> null = tên chưa khớp thư viện.</summary>
public sealed record PlanImportExerciseDto(string Id, string? FileName, string? Equipment, Guid? ExerciseId, string? LibraryName, int? Sets,
    string? Reps, string? Rir, int? RestSeconds, string? Note);

public sealed record PlanImportMealDto(string? Name, string? StartTime, string? EndTime, IReadOnlyList<PlanImportMealItemDto> Items);

/// <summary>Một món: <see cref="Unit"/> = đơn vị thư viện ("Gram"…), <see cref="Quantity"/> null = chưa có lượng hợp lệ.</summary>
public sealed record PlanImportMealItemDto(string Id, string? FileName, string? FileQuantity, Guid? FoodId, string? LibraryName, string? Unit,
    decimal? Quantity);

/// <summary><see cref="Group"/> = "PreWorkout"|"PostWorkout"|"Vitamin"|"Micronutrient" hoặc null (chưa chọn).</summary>
public sealed record PlanImportSupplementDto(string Id, string? Name, string? Dose, string? Group);

/// <summary>Giá trị chỉ tiêu dạng "từ" hoặc "từ-đến"; null = để trống.</summary>
public sealed record PlanImportTargetsDto(string? Steps, string? Water, string? Salt);

/// <summary>Một tên trong file chưa khớp thư viện (gộp theo khoá). Kind "exercise"|"food"; Reason theo <see cref="UnmatchedReasons"/>.</summary>
public sealed record PlanImportUnmatchedDto(string Key, string Kind, string FileName, string? Equipment, string Reason, int Usages);

/// <summary>
/// Một giá trị cần coach xác nhận (@ADR-f15-import-giao-an-claude-004). <see cref="Phase"/> = chỉ số phase; <see cref="Where"/> = "phase ·
/// buổi/bữa · bài/món"; <see cref="Options"/> = các mức cho chọn (null = ô nhập); <see cref="Unit"/> = đơn vị thư viện của lượng.
/// </summary>
public sealed record PlanImportIssueDto(string Id, int Phase, string Where, string Kind, string? FileValue, string? Suggestion,
    IReadOnlyList<string>? Options, string? Unit, bool Confirmed);

/// <summary>@BR-f15-import-giao-an-claude-030: mục thư viện đã chọn / đã khớp nhưng không còn đang hiện. Kind "exercise"|"food".</summary>
public sealed record PlanImportLibraryItemDto(string Kind, string Name);

/// <summary>@BR-f15-import-giao-an-claude-031: một vi phạm ràng buộc nội dung — <see cref="Phase"/> = chỉ số phase trong file (0..n-1).</summary>
public sealed record PlanImportViolationDto(int Phase, string Field, string Code, string Message);

public sealed record PlanImportCreatedDto(IReadOnlyList<Guid> PhaseIds);

/// <summary>Loại vấn đề cần xác nhận (mã gửi web).</summary>
public static class ImportIssueKinds
{
    public const string Sets = "sets";
    public const string Reps = "reps";
    public const string Rir = "rir";
    public const string Rest = "rest";
    public const string Quantity = "quantity";
    public const string Type = "type";
    public const string Target = "target";
    public const string Group = "group";
    public const string Note = "note";
}
```

- [x] **Step 4: Tạo `backend/src/Coaching.Application/Plans/Import/PlanImportAnalyzer.cs`**

```csharp
using System.Globalization;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Import;

/// <summary>Kết quả phân tích một file + quyết định với thư viện hiện tại của coach.</summary>
public sealed record PlanImportAnalysis(
    DateOnly? FileStartDate,
    DateOnly? StartDate,
    IReadOnlyList<AnalyzedPhase> Phases,
    IReadOnlyList<PlanImportUnmatchedDto> Unmatched,
    IReadOnlyList<PlanImportIssueDto> Issues,
    IReadOnlyList<PlanImportViolationDto> Violations,
    IReadOnlyList<PlanImportLibraryItemDto> LibraryChanged)
{
    public IReadOnlyList<AnalyzedPhase> Selected => Phases.Where(p => p.View.Selected).ToList();

    /// <summary>@BR-f15-import-giao-an-claude-029: id vấn đề chưa xác nhận ở phase được chọn.</summary>
    public IReadOnlyList<string> Pending => Issues.Where(i => !i.Confirmed).Select(i => i.Id).ToList();

    public PlanImportPreviewDto ToPreview() =>
        new(FileStartDate, StartDate, Phases.Select(p => p.View).ToList(), Unmatched, Issues, Violations);
}

/// <summary>Một phase của file: <see cref="View"/> cho màn xem trước, <see cref="Command"/> = thân "Lưu phase" dựng từ file + quyết định.</summary>
public sealed record AnalyzedPhase(PlanImportPhaseDto View, SavePhaseCommand Command);

/// <summary>Kết quả tra một tên: <see cref="Item"/> = mục thư viện dùng; <see cref="IsDropped"/> = coach bỏ mọi dòng tên đó; cả hai trống = chưa khớp.</summary>
internal sealed record Resolution<T>(T? Item, bool IsDropped) where T : class
{
    public static readonly Resolution<T> Dropped = new(null, true);
    public static readonly Resolution<T> Open = new(null, false);
}

/// <summary>
/// @ADR-f15-import-giao-an-claude-001: lõi dùng chung cho xem trước và tạo — file + quyết định + thư viện → mỗi phase một
/// <see cref="SavePhaseCommand"/> (ánh xạ tên, giá trị đã xác nhận hoặc gợi ý), tên chưa khớp, vấn đề cần xác nhận, vi phạm. Hàm thuần.
/// </summary>
public static class PlanImportAnalyzer
{
    private static readonly IReadOnlyList<string> SetsOptions = PlanDose.SetsAllowed.Select(s => s.ToString(CultureInfo.InvariantCulture)).ToList();
    private static readonly IReadOnlyList<string> RestOptions = PlanDose.RestAllowed.Select(s => s.ToString(CultureInfo.InvariantCulture)).ToList();

    public static PlanImportAnalysis Analyze(ClaudePlanFile file, PlanImportDecisions decisions, ImportLibraryIndex library)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(decisions);
        ArgumentNullException.ThrowIfNull(library);

        var phases = file.Phases ?? [];
        // @BR-f15-import-giao-an-claude-006: vắng = mọi phase; [] = chưa chọn phase nào
        var selected = decisions.Phases is null
            ? Enumerable.Range(0, phases.Count).ToHashSet()
            : decisions.Phases.Where(i => i >= 0 && i < phases.Count).ToHashSet();
        // @BR-f15-import-giao-an-claude-008: phase đầu bắt đầu ngày coach chọn; gợi ý = ngày bắt đầu ghi trong file
        DateOnly? fileStart = DateOnly.TryParseExact(file.Client?.StartDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None,
            out var parsed) ? parsed : null;
        var start = decisions.StartDate ?? fileStart;

        var context = new Context(decisions, library);
        var analyzed = new List<AnalyzedPhase>(phases.Count);
        var next = start;
        for (var i = 0; i < phases.Count; i++)
        {
            var isSelected = selected.Contains(i);
            analyzed.Add(AnalyzePhase(i, phases[i], isSelected, isSelected ? next : null, context));
            // @BR-f15-import-giao-an-claude-009: phase được chọn kế tiếp bắt đầu ngay sau ngày kết thúc của phase được chọn liền trước
            if (isSelected && next is { } phaseStart && phases[i].Weeks is { } weeks && weeks > 0)
                next = phaseStart.AddDays(7 * weeks);
        }

        return new PlanImportAnalysis(fileStart, start, analyzed, context.Unmatched, context.Issues, context.Violations, context.LibraryChanged);
    }

    private static AnalyzedPhase AnalyzePhase(int index, ClaudePhase phase, bool selected, DateOnly? start, Context context)
    {
        var days = phase.Schedule?.Days ?? [];
        var fileSessions = phase.Sessions ?? [];
        var sessions = new List<SessionDraft>(fileSessions.Count);
        var sessionViews = new List<PlanImportSessionDto>(fileSessions.Count);
        for (var j = 0; j < fileSessions.Count; j++)
        {
            var (draft, sessionView) = AnalyzeSession(index, j, phase.Name, fileSessions[j], days, selected, context);
            sessions.Add(draft);
            sessionViews.Add(sessionView);
        }

        // @BR-f15-import-giao-an-claude-010
        var command = new SavePhaseCommand(phase.Name?.Trim(), start, phase.Weeks, phase.N, phase.Target, phase.Schedule?.Note, sessions, null);
        var view = new PlanImportPhaseDto(index, phase.Name, phase.Weeks, phase.N, phase.Target, phase.Schedule?.Note, start,
            EndOf(start, phase.Weeks), selected, sessionViews, [], [], new PlanImportTargetsDto(null, null, null));

        // @BR-f15-import-giao-an-claude-031 @ADR-f15-import-giao-an-claude-007: chỉ phase được chọn
        if (selected)
        {
            var names = fileSessions.Where(s => !string.IsNullOrEmpty(s.Key)).GroupBy(s => s.Key!, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.Ordinal);
            context.Violations.AddRange(ImportPhaseChecks.Check(index, command, days, names));
        }

        return new AnalyzedPhase(view, command);
    }

    private static (SessionDraft Draft, PlanImportSessionDto View) AnalyzeSession(int phaseIndex, int index, string? phaseName,
        ClaudeSession session, IReadOnlyList<string?> days, bool selected, Context context)
    {
        var id = $"p{phaseIndex}.s{index}";
        var where = $"{phaseName} · {session.Name}";

        // @BR-f15-import-giao-an-claude-011: thứ đầu tiên của lịch tuần trỏ tới buổi; không có → chưa xếp thứ
        int? weekday = null;
        for (var d = 0; d < days.Count && weekday is null; d++)
        {
            if (!string.IsNullOrEmpty(session.Key) && string.Equals(days[d], session.Key, StringComparison.Ordinal))
                weekday = d;
        }

        // @BR-f15-import-giao-an-claude-020 @BR-f15-import-giao-an-claude-021: tên buổi giữ theo file
        var type = context.Resolve($"{id}.type", phaseIndex, where, ImportIssueKinds.Type, session.Code, ImportSuggestions.SessionType(session.Code),
            v => v is null || SessionTypes.AllCodes.Contains(v, StringComparer.OrdinalIgnoreCase), SessionTypes.AllCodes, null, selected);

        var rows = new List<SessionExerciseDraft>();
        var rowViews = new List<PlanImportExerciseDto>();
        var exercises = session.Exercises ?? [];
        for (var k = 0; k < exercises.Count; k++)
        {
            var exercise = exercises[k];
            var rowId = $"{id}.e{k}";
            var rowWhere = $"{where} · {exercise.Name}";

            // @BR-f15-import-giao-an-claude-012 @BR-f15-import-giao-an-claude-014: thứ tự bài theo file; tên bị bỏ → bỏ dòng
            var resolved = context.Exercise(exercise.Name, exercise.Option, selected);
            if (resolved.IsDropped)
                continue;

            // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017: gợi ý theo liều mặc định của bài thư viện
            var fallback = resolved.Item?.DefaultDose ?? PlanDose.Default;
            var sets = context.Resolve($"{rowId}.sets", phaseIndex, rowWhere, ImportIssueKinds.Sets, exercise.Sets,
                ImportSuggestions.Sets(exercise.Sets, fallback.Sets), v => ToInt(v) is { } n && PlanDose.SetsAllowed.Contains(n),
                SetsOptions, null, selected);
            var reps = context.Resolve($"{rowId}.reps", phaseIndex, rowWhere, ImportIssueKinds.Reps, exercise.Reps,
                ImportSuggestions.Reps(exercise.Reps, fallback.Reps), v => ImportSuggestions.DoseCode(v) is { } c && PlanDose.RepsAllowed.Contains(c),
                PlanDose.RepsAllowed, null, selected);
            var rir = context.Resolve($"{rowId}.rir", phaseIndex, rowWhere, ImportIssueKinds.Rir, exercise.Rir,
                ImportSuggestions.Rir(exercise.Rir, fallback.Rir), v => ImportSuggestions.DoseCode(v) is { } c && PlanDose.RirAllowed.Contains(c),
                PlanDose.RirAllowed, null, selected);
            var rest = context.Resolve($"{rowId}.rest", phaseIndex, rowWhere, ImportIssueKinds.Rest, exercise.Rest,
                ImportSuggestions.Rest(exercise.Rest, fallback.RestSeconds), v => ToInt(v) is { } n && PlanDose.RestAllowed.Contains(n),
                RestOptions, null, selected);

            // @BR-f15-import-giao-an-claude-027
            var combined = ImportSuggestions.CombinedNote(exercise.Bench, exercise.Grip, exercise.Note);
            var note = context.Resolve($"{rowId}.note", phaseIndex, rowWhere, ImportIssueKinds.Note, combined, ImportSuggestions.ExerciseNote(combined),
                v => v is null || v.Trim().Length <= SessionExercise.NoteMaxLength, null, null, selected);

            var repsCode = ImportSuggestions.DoseCode(reps);
            var rirCode = ImportSuggestions.DoseCode(rir);
            if (resolved.Item is { } item)
                rows.Add(new SessionExerciseDraft(null, item.Id, ToInt(sets), repsCode, rirCode, null, ToInt(rest), note));
            rowViews.Add(new PlanImportExerciseDto(rowId, exercise.Name, exercise.Option, resolved.Item?.Id, resolved.Item?.Name, ToInt(sets),
                repsCode, rirCode, ToInt(rest), note));
        }

        return (new SessionDraft(null, session.Name, type, session.Muscles, null, null, weekday, rows),
            new PlanImportSessionDto(id, session.Name, weekday, type, session.Muscles, rowViews));
    }

    private static int? ToInt(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static DateOnly? EndOf(DateOnly? start, int? weeks) =>
        start is { } from && weeks is { } count && count > 0 ? PhaseTimeline.Of(from, count).EndDate : null;

    /// <summary>Trạng thái một lần phân tích: quyết định đã gửi, tên chưa khớp (gộp theo khoá), vấn đề, vi phạm, mục thư viện đổi.</summary>
    private sealed class Context
    {
        private readonly ImportLibraryIndex _library;
        private readonly Dictionary<string, Guid?> _exerciseChoices;
        private readonly Dictionary<string, Guid?> _foodChoices;
        private readonly Dictionary<string, string?> _confirmations;
        private readonly Dictionary<string, PlanImportUnmatchedDto> _unmatched = new(StringComparer.Ordinal);
        private readonly Dictionary<string, PlanImportLibraryItemDto> _changed = new(StringComparer.Ordinal);

        public Context(PlanImportDecisions decisions, ImportLibraryIndex library)
        {
            _library = library;
            _exerciseChoices = Last(decisions.Exercises, c => c.Key, c => c.ExerciseId);
            _foodChoices = Last(decisions.Foods, c => c.Key, c => c.FoodId);
            _confirmations = Last(decisions.Confirmations, c => c.Id, c => c.Value);
        }

        public List<PlanImportIssueDto> Issues { get; } = [];

        public List<PlanImportViolationDto> Violations { get; } = [];

        public IReadOnlyList<PlanImportUnmatchedDto> Unmatched => _unmatched.Values.ToList();

        public IReadOnlyList<PlanImportLibraryItemDto> LibraryChanged => _changed.Values.ToList();

        // @BR-f15-import-giao-an-claude-014 @BR-f15-import-giao-an-claude-030: mục coach chọn phải còn đang hiện; bài khớp lúc xem trước rồi
        // bị ẩn → "không còn trong thư viện"
        public Resolution<LibraryExercise> Exercise(string? fileName, string? equipment, bool counted)
        {
            var key = ImportLibraryIndex.ExerciseKey(fileName, equipment);
            if (_exerciseChoices.TryGetValue(key, out var chosen))
            {
                if (chosen is not { } id)
                    return Resolution<LibraryExercise>.Dropped;
                if (_library.VisibleExercise(id) is { } picked)
                    return new Resolution<LibraryExercise>(picked, false);
                if (counted)
                    _changed.TryAdd($"exercise|{id}", new PlanImportLibraryItemDto("exercise",
                        _library.ExerciseName(id) ?? ImportLibraryIndex.StripOrder(fileName)));
                return Resolution<LibraryExercise>.Open;
            }

            var match = _library.MatchExercise(fileName, equipment);
            if (match.Item is { } found)
                return new Resolution<LibraryExercise>(found, false);
            if (counted)
            {
                Count(key, "exercise", fileName, equipment, match.Reason ?? UnmatchedReasons.Missing);
                if (match.HiddenItem is { } hidden)
                    _changed.TryAdd($"exercise|{hidden.Id}", new PlanImportLibraryItemDto("exercise", hidden.Name));
            }
            return Resolution<LibraryExercise>.Open;
        }

        // @BR-f15-import-giao-an-claude-013 @BR-f15-import-giao-an-claude-014 @BR-f15-import-giao-an-claude-030
        public Resolution<LibraryFood> Food(string? fileName, bool counted)
        {
            var key = ImportLibraryIndex.FoodKey(fileName);
            if (_foodChoices.TryGetValue(key, out var chosen))
            {
                if (chosen is not { } id)
                    return Resolution<LibraryFood>.Dropped;
                if (_library.VisibleFood(id) is { } picked)
                    return new Resolution<LibraryFood>(picked, false);
                if (counted)
                    _changed.TryAdd($"food|{id}", new PlanImportLibraryItemDto("food", _library.FoodName(id) ?? fileName?.Trim() ?? ""));
                return Resolution<LibraryFood>.Open;
            }

            var match = _library.MatchFood(fileName);
            if (match.Item is { } found)
                return new Resolution<LibraryFood>(found, false);
            if (counted)
            {
                Count(key, "food", fileName, null, match.Reason ?? UnmatchedReasons.Missing);
                if (match.HiddenItem is { } hidden)
                    _changed.TryAdd($"food|{hidden.Id}", new PlanImportLibraryItemDto("food", hidden.Name));
            }
            return Resolution<LibraryFood>.Open;
        }

        /// <summary>
        /// @ADR-f15-import-giao-an-claude-004: giá trị hệ thống nhận nguyên → dùng; không → ghi vấn đề (id theo đường dẫn) và dùng giá trị coach
        /// đã xác nhận nếu hợp lệ (<paramref name="accepts"/>), không thì gợi ý (vẫn chờ xác nhận).
        /// </summary>
        public string? Resolve(string id, int phase, string where, string kind, string? fileValue, ImportReading reading,
            Func<string?, bool> accepts, IReadOnlyList<string>? options, string? unit, bool counted)
        {
            if (reading.IsValid)
                return reading.Value;
            var confirmed = _confirmations.TryGetValue(id, out var value) && accepts(value);
            if (counted)
                Issues.Add(new PlanImportIssueDto(id, phase, where, kind, fileValue, reading.Value, options, unit, confirmed));
            return confirmed ? value : reading.Value;
        }

        private void Count(string key, string kind, string? fileName, string? equipment, string reason) =>
            _unmatched[key] = _unmatched.TryGetValue(key, out var seen)
                ? seen with { Usages = seen.Usages + 1 }
                : new PlanImportUnmatchedDto(key, kind, fileName?.Trim() ?? "", equipment, reason, 1);

        private static Dictionary<string, TValue> Last<T, TValue>(IReadOnlyList<T?>? items, Func<T, string?> key, Func<T, TValue> value)
            where T : class
        {
            var result = new Dictionary<string, TValue>(StringComparer.Ordinal);
            foreach (var item in items ?? [])
            {
                if (item is not null && key(item) is { } k)
                    result[k] = value(item);
            }
            return result;
        }
    }
}
```

- [x] **Step 5: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import"`
Expected: PASS (mọi test `Plans.Import`, `PlanImportAnalyzerTests` 9 test).

- [x] **Step 6: Commit**

```bash
git add backend/src/Coaching.Application/Plans/Import/PlanImportDtos.cs backend/src/Coaching.Application/Plans/Import/PlanImportAnalyzer.cs \
  backend/tests/Coaching.Application.Tests/Plans/Import/PlanImportAnalyzerTests.cs
git commit -m "$(cat <<'EOF'
feat(api): F15 T6 phân tích import: chọn phase, ngày nối tiếp, buổi, ánh xạ bài, vấn đề cần xác nhận

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 7: Bộ phân tích import — thực đơn, thực phẩm bổ sung, chỉ tiêu, check-in

**Files:**
- Modify: `backend/src/Coaching.Application/Plans/Import/PlanImportAnalyzer.cs`
- Test: `backend/tests/Coaching.Application.Tests/Plans/Import/PlanImportAnalyzerNutritionTests.cs`

**Interfaces:**
- Consumes: Task 3 `ImportSuggestions.Quantity/TryQuantity/Target/IsValidTarget/ToTargetCommand/SupplementGroupOf/MealTime`; Task 6 `Context.Food`, `Context.Resolve`; `MealCommand`, `MealItemCommand`, `SupplementCommand`, `TargetsCommand`, `CheckInMetrics.Order/Default`, `SupplementGroup`, `TargetType`.
- Produces: `SavePhaseCommand` của mỗi phase có `Meals`, `PinOriginalMenu = true`, `Supplements`, `Targets` (ngủ, cân nặng null), `CheckInMetrics = ["Weight","Steps","Sleep","Adherence"]`; `PlanImportPhaseDto.Meals/Supplements/Targets` đầy đủ; vấn đề `p{i}.m{m}.i{n}.qty`, `p{i}.sup.{q}.group`, `p{i}.target.steps|water|salt`.

**Owns:** `@BR-f15-import-giao-an-claude-024` | `@ADR-f15-import-giao-an-claude-006`

- [x] **Step 1: Viết test đỏ `backend/tests/Coaching.Application.Tests/Plans/Import/PlanImportAnalyzerNutritionTests.cs`**

```csharp
using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Import;
using Coaching.Domain.Foods;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class PlanImportAnalyzerNutritionTests
{
    private readonly ImportTestLibrary _library = new(Guid.NewGuid());

    private async Task<PlanImportAnalysis> AnalyzeAsync(ClaudePlanHtml html, PlanImportDecisions? decisions = null) =>
        PlanImportAnalyzer.Analyze(ClaudePlanReader.Read(html.ToBytes()).Value, decisions ?? PlanImportDecisions.None, await _library.IndexAsync());

    // @ADR-f15-import-giao-an-claude-006 @BR-f15-import-giao-an-claude-024: chốt thực đơn gốc; check-in là bộ mặc định
    [Fact]
    public async Task ADR006_Imported_phase_pins_its_menu_and_uses_the_default_check_in()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var command = (await AnalyzeAsync(html)).Selected[0].Command;

        Assert.True(command.PinOriginalMenu);
        Assert.Equal(new string?[] { "Weight", "Steps", "Sleep", "Adherence" }, command.CheckInMetrics!);
    }

    // @BR-f15-import-giao-an-claude-028 @BR-f15-import-giao-an-claude-018: tên, giờ, thứ tự món theo file; lượng đúng đơn vị nhận nguyên
    [Fact]
    public async Task BR028_Meals_keep_their_name_times_and_item_order()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);
        var almond = _library.Foods.Foods.Single(f => f.Name == "Hạnh nhân");
        var rice = _library.Foods.Foods.Single(f => f.Name == "Cơm trắng");
        var egg = _library.Foods.Foods.Single(f => f.Name == "Trứng gà (quả lớn ~50g)");

        var meals = (await AnalyzeAsync(html)).Selected[0].Command.Meals!;

        Assert.Equal<(string?, string?, string?)>(("Wake Up Meal", null, null), (meals[0]!.Name, meals[0]!.StartTime, meals[0]!.EndTime));
        Assert.Equal<(string?, string?, string?)>(("Meal 1", "07:00", "08:00"), (meals[1]!.Name, meals[1]!.StartTime, meals[1]!.EndTime));
        Assert.Equal(new (Guid, decimal?)[] { (almond.Id, 25m) }, meals[0]!.Items!.Select(i => (i!.FoodId, i.Quantity)));
        Assert.Equal(new (Guid, decimal?)[] { (rice.Id, 150m), (egg.Id, 3m) }, meals[1]!.Items!.Select(i => (i!.FoodId, i.Quantity)));
    }

    // @BR-f15-import-giao-an-claude-019: lượng dạng khoảng chờ xác nhận, rồi dùng lượng coach xác nhận
    [Fact]
    public async Task BR019_Range_quantity_waits_for_confirmation_then_uses_the_confirmed_amount()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].ClearMeals().AddMeal(ClaudePlan.Meal("Meal 1", "", "", ("80-90 gram", "Rau xanh")));
        html.Phases.RemoveAt(1);
        _library.AddAll(html);

        var open = await AnalyzeAsync(html);
        var done = await AnalyzeAsync(html, PlanImportDecisions.None with { Confirmations = [new PlanImportConfirmation("p0.m0.i0.qty", "80")] });

        var issue = Assert.Single(open.Issues);
        Assert.Equal<(string, string, string?, string?, string?)>(("p0.m0.i0.qty", "quantity", "80-90 gram", "85", "Gram"),
            (issue.Id, issue.Kind, issue.FileValue, issue.Suggestion, issue.Unit));
        Assert.Empty(done.Pending);
        Assert.Equal(80m, done.Selected[0].Command.Meals![0]!.Items![0]!.Quantity);
    }

    // @BR-f15-import-giao-an-claude-013 @BR-f15-import-giao-an-claude-014: món chưa khớp → coach chọn thực phẩm thư viện cho tên đó
    [Fact]
    public async Task BR014_Food_chosen_for_an_unmatched_name_is_used_with_its_library_unit()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].ClearMeals().AddMeal(ClaudePlan.Meal("Meal 3", "", "", ("150 gram", "Ức gà đã nấu chín")));
        html.Phases.RemoveAt(1);
        _library.AddAll(html, "Ức gà đã nấu chín");
        var chicken = _library.AddFood("Ức gà (cân sống)");

        var open = await AnalyzeAsync(html);
        var name = Assert.Single(open.Unmatched);
        var done = await AnalyzeAsync(html, PlanImportDecisions.None with { Foods = [new PlanImportFoodChoice(name.Key, chicken.Id)] });

        Assert.Equal(("food", "Ức gà đã nấu chín", UnmatchedReasons.Missing), (name.Kind, name.FileName, name.Reason));
        var item = Assert.Single(done.Selected[0].Command.Meals![0]!.Items!)!;
        Assert.Equal((chicken.Id, (decimal?)150m), (item.FoodId, item.Quantity));
    }

    // @BR-f15-import-giao-an-claude-025 @BR-f15-import-giao-an-claude-026: nhóm theo tiêu đề; tiêu đề lạ → coach chọn
    [Fact]
    public async Task BR026_Unknown_supplement_group_needs_a_choice()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].AddSupplementGroup(ClaudePlan.SupplementGroup("Intra-workout", ("BCAA", "5 gram")));
        _library.AddAll(html);

        var open = await AnalyzeAsync(html);
        var done = await AnalyzeAsync(html, PlanImportDecisions.None with { Confirmations = [new PlanImportConfirmation("p0.sup.4.group", "PreWorkout")] });

        Assert.Equal(new string?[] { "PreWorkout", "PostWorkout", "Vitamin", "Micronutrient", null },
            open.Selected[0].Command.Supplements!.Select(s => s!.Group));
        var issue = Assert.Single(open.Issues);
        Assert.Equal(("p0.sup.4.group", "group", 4), (issue.Id, issue.Kind, issue.Options!.Count));
        Assert.Equal(new SupplementCommand("BCAA", "5 gram", "PreWorkout", null), done.Selected[0].Command.Supplements![4]);
    }

    // @BR-f15-import-giao-an-claude-022 @BR-f15-import-giao-an-claude-023: chỉ tiêu rõ được nhập; không rõ có gợi ý; ngủ, cân nặng để trống
    [Fact]
    public async Task BR023_Clear_targets_are_taken_and_unclear_ones_are_suggested()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].SetTargets("12,000–15,000 · tuần 7–8: 13,500–16,500", "3.5 lít", "5 gram");
        _library.AddAll(html);

        var analysis = await AnalyzeAsync(html);

        Assert.Equal(new TargetsCommand(new TargetCommand("Range", 10000m, 12000m), null, new TargetCommand("Exact", 3m, null),
            new TargetCommand("Exact", 5m, null), null), analysis.Selected[0].Command.Targets);
        var issue = Assert.Single(analysis.Issues);
        Assert.Equal<(string, string?)>(("p1.target.steps", "12000-15000"), (issue.Id, issue.Suggestion));
        Assert.Equal(new PlanImportTargetsDto("10000-12000", "3", "5"), analysis.Phases[0].View.Targets);
    }
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.PlanImportAnalyzerNutrition"`
Expected: FAIL — `Assert.True() Failure` ở `command.PinOriginalMenu` (null) và `Meals` null (`NullReferenceException`/assert fail) ở các test khác.

- [x] **Step 3: Dựng thực đơn, bổ sung, chỉ tiêu, check-in trong `PlanImportAnalyzer.cs`**

(a) Trong `AnalyzePhase`, thay đúng khối:

```csharp
        // @BR-f15-import-giao-an-claude-010
        var command = new SavePhaseCommand(phase.Name?.Trim(), start, phase.Weeks, phase.N, phase.Target, phase.Schedule?.Note, sessions, null);
        var view = new PlanImportPhaseDto(index, phase.Name, phase.Weeks, phase.N, phase.Target, phase.Schedule?.Note, start,
            EndOf(start, phase.Weeks), selected, sessionViews, [], [], new PlanImportTargetsDto(null, null, null));
```

bằng:

```csharp
        var nutrition = AnalyzeNutrition(index, phase, selected, context);

        // @BR-f15-import-giao-an-claude-010 @ADR-f15-import-giao-an-claude-006 @BR-f15-import-giao-an-claude-024: thông tin theo file; thực
        // đơn của file chốt làm thực đơn gốc; chỉ số check-in là bộ mặc định
        var command = new SavePhaseCommand(phase.Name?.Trim(), start, phase.Weeks, phase.N, phase.Target, phase.Schedule?.Note, sessions, null,
            Meals: nutrition.Meals, PinOriginalMenu: true, Supplements: nutrition.Supplements, Targets: nutrition.Targets,
            CheckInMetrics: DefaultCheckIn);
        var view = new PlanImportPhaseDto(index, phase.Name, phase.Weeks, phase.N, phase.Target, phase.Schedule?.Note, start,
            EndOf(start, phase.Weeks), selected, sessionViews, nutrition.MealViews, nutrition.SupplementViews, nutrition.TargetViews);
```

(b) Ngay dưới hai field `SetsOptions`/`RestOptions` ở đầu class `PlanImportAnalyzer`, thêm:

```csharp
    // @BR-f15-import-giao-an-claude-024: Cân nặng, Bước, Ngủ, Tuân thủ (CheckInMetrics.Default theo thứ tự hiển thị)
    private static readonly IReadOnlyList<string?> DefaultCheckIn =
        CheckInMetrics.Order.Where(m => CheckInMetrics.Default.HasFlag(m)).Select(m => (string?)m.ToString()).ToList();
    private static readonly IReadOnlyList<string> GroupOptions = Enum.GetNames<SupplementGroup>();
```

(c) Ngay TRƯỚC dòng `    /// <summary>Trạng thái một lần phân tích: quyết định đã gửi, tên chưa khớp (gộp theo khoá), vấn đề, vi phạm, mục thư viện đổi.</summary>`, thêm:

```csharp
    private sealed record Nutrition(
        IReadOnlyList<MealCommand?> Meals,
        IReadOnlyList<SupplementCommand?> Supplements,
        TargetsCommand Targets,
        IReadOnlyList<PlanImportMealDto> MealViews,
        IReadOnlyList<PlanImportSupplementDto> SupplementViews,
        PlanImportTargetsDto TargetViews);

    private static Nutrition AnalyzeNutrition(int phaseIndex, ClaudePhase phase, bool selected, Context context)
    {
        var meals = new List<MealCommand?>();
        var mealViews = new List<PlanImportMealDto>();
        var fileMeals = phase.Nutrition?.Meals ?? [];
        for (var m = 0; m < fileMeals.Count; m++)
        {
            var meal = fileMeals[m];
            var items = new List<MealItemCommand?>();
            var itemViews = new List<PlanImportMealItemDto>();
            var fileItems = meal.Items ?? [];
            for (var n = 0; n < fileItems.Count; n++)
            {
                var item = fileItems[n];
                var itemId = $"p{phaseIndex}.m{m}.i{n}";
                // @BR-f15-import-giao-an-claude-013 @BR-f15-import-giao-an-claude-014
                var resolved = context.Food(item.Name, selected);
                if (resolved.IsDropped)
                    continue;

                decimal? amount = null;
                if (resolved.Item is { } food)
                {
                    // @BR-f15-import-giao-an-claude-018 @BR-f15-import-giao-an-claude-019: lượng theo đơn vị của thực phẩm thư viện
                    var quantity = context.Resolve($"{itemId}.qty", phaseIndex, $"{phase.Name} · {meal.Name} · {item.Name}",
                        ImportIssueKinds.Quantity, item.Quantity, ImportSuggestions.Quantity(item.Quantity, food.Unit),
                        v => ImportSuggestions.TryQuantity(v, food.Unit) is not null, null, food.Unit.ToString(), selected);
                    amount = ImportSuggestions.TryQuantity(quantity, food.Unit);
                    items.Add(new MealItemCommand(null, null, food.Id, amount));
                }
                itemViews.Add(new PlanImportMealItemDto(itemId, item.Name, item.Quantity, resolved.Item?.Id, resolved.Item?.Name,
                    resolved.Item?.Unit.ToString(), amount));
            }

            // @BR-f15-import-giao-an-claude-028: giờ trống → bữa không có giờ
            var startTime = ImportSuggestions.MealTime(meal.Time is { Count: > 0 } startTimes ? startTimes[0] : null);
            var endTime = ImportSuggestions.MealTime(meal.Time is { Count: > 1 } endTimes ? endTimes[1] : null);
            meals.Add(new MealCommand(null, null, meal.Name, startTime, endTime, items));
            mealViews.Add(new PlanImportMealDto(meal.Name, startTime, endTime, itemViews));
        }

        var supplements = new List<SupplementCommand?>();
        var supplementViews = new List<PlanImportSupplementDto>();
        var position = 0;
        foreach (var group in phase.Nutrition?.SuppGroups ?? [])
        {
            var known = ImportSuggestions.SupplementGroupOf(group.Title)?.ToString();
            foreach (var supplement in group.Items ?? [])
            {
                var supplementId = $"p{phaseIndex}.sup.{position++}";
                // @BR-f15-import-giao-an-claude-025 @BR-f15-import-giao-an-claude-026: tên, liều theo file; nhóm theo tiêu đề, lạ → coach chọn
                var code = context.Resolve($"{supplementId}.group", phaseIndex, $"{phase.Name} · {supplement.Name} ({group.Title})",
                    ImportIssueKinds.Group, group.Title, known is null ? ImportReading.Suggest(null) : ImportReading.Ok(known),
                    v => v is not null && GroupOptions.Contains(v), GroupOptions, null, selected);
                supplements.Add(new SupplementCommand(supplement.Name, supplement.Dose, code, null));
                supplementViews.Add(new PlanImportSupplementDto(supplementId, supplement.Name, supplement.Dose, code));
            }
        }

        // @BR-f15-import-giao-an-claude-022 @BR-f15-import-giao-an-claude-023: ngủ và cân nặng không có trong file → để trống
        var steps = Target(phaseIndex, phase.Name, "steps", "bước chân", phase.Targets?.Steps, TargetType.Steps, selected, context);
        var water = Target(phaseIndex, phase.Name, "water", "nước", phase.Targets?.Water, TargetType.Water, selected, context);
        var salt = Target(phaseIndex, phase.Name, "salt", "muối", phase.Targets?.Salt, TargetType.Salt, selected, context);
        var targets = new TargetsCommand(ImportSuggestions.ToTargetCommand(steps), null, ImportSuggestions.ToTargetCommand(water),
            ImportSuggestions.ToTargetCommand(salt), null);

        return new Nutrition(meals, supplements, targets, mealViews, supplementViews, new PlanImportTargetsDto(steps, water, salt));
    }

    private static string? Target(int phaseIndex, string? phaseName, string field, string label, string? text, TargetType type, bool selected,
        Context context) =>
        context.Resolve($"p{phaseIndex}.target.{field}", phaseIndex, $"{phaseName} · Chỉ tiêu {label}", ImportIssueKinds.Target, text,
            ImportSuggestions.Target(text, type), v => ImportSuggestions.IsValidTarget(type, v), null, null, selected);

```

- [x] **Step 4: Chạy test, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import"`
Expected: PASS (mọi test `Plans.Import`, kể cả 6 test `PlanImportAnalyzerNutritionTests` và 9 test `PlanImportAnalyzerTests`).

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Application/Plans/Import/PlanImportAnalyzer.cs \
  backend/tests/Coaching.Application.Tests/Plans/Import/PlanImportAnalyzerNutritionTests.cs
git commit -m "$(cat <<'EOF'
feat(api): F15 T7 phân tích thực đơn, bổ sung, chỉ tiêu và check-in mặc định khi import

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 8: Xem trước import — handler + endpoint `POST …/phase-imports/preview`

**Files:**
- Create: `backend/src/Coaching.Application/Plans/Import/PreviewPlanImport.cs`
- Modify: `backend/src/Coaching.Application/Plans/Import/PlanImportErrors.cs` (thêm `DecisionsInvalid`)
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`
- Create: `backend/src/Coaching.Api/Controllers/Admin/PhaseImportsController.cs`
- Test: `backend/tests/Coaching.Application.Tests/Plans/Import/PreviewPlanImportHandlerTests.cs`
- Create: `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseImportRequests.cs`
- Test: `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseImportPreviewApiTests.cs`

**Interfaces:**
- Consumes: Task 1 `ClaudePlanReader`, Task 4 `ImportLibraryIndex.LoadAsync`, Task 6 `PlanImportAnalyzer.Analyze`, `PlanImportAnalysis.ToPreview()`; `CurrentCoach`, `IStudentRepository.GetAsync(id, coachId)`, `StudentErrors.NotFound/CoachNotFound`, `PhaseErrors.StudentEnded`, `CoachingStatus`; Api `ResultExtensions.ToActionResult/ToProblem`, `DisableFormValueModelBindingAttribute`; integration `ExerciseRequests.NewCoachAsync/CreateAsync/StudentClientAsync`, `FoodRequests.CreateAsync`, `StudentRequests.CreateAsync`, `PhaseRequests.ChangeCoachingStatusAsync/AssertProblemAsync`.
- Produces:
  - `public sealed class PreviewPlanImportHandler(CurrentCoach, IStudentRepository, IExerciseRepository, IExerciseCategoryRepository, IFoodRepository) { Task<Result<PlanImportPreviewDto>> HandleAsync(Guid studentId, byte[] file, PlanImportDecisions? decisions, CancellationToken ct = default); }`
  - `PlanImportErrors.DecisionsInvalid` (`planimport.decisions_invalid`).
  - `PhaseImportsController.Preview` tại `POST /api/admin/students/{studentId:guid}/phase-imports/preview`; private `ReadAsync` đọc multipart (`file`, `decisions`).
  - Integration helper `PhaseImportRequests` (`PreviewUrl`, `CreateUrl`, `PreviewAsync`, `CreateAsync`, `PostRawAsync`, `CoachWithLibraryAsync` → `ImportCoach(HttpClient Client, Guid StudentId, IReadOnlyDictionary<string, Guid> Exercises, IReadOnlyDictionary<string, Guid> Foods)`).

**Owns:** `@BR-f15-import-giao-an-claude-005`

- [x] **Step 1: Viết test đỏ `backend/tests/Coaching.Application.Tests/Plans/Import/PreviewPlanImportHandlerTests.cs`**

```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Import;
using Coaching.Application.Students;
using Coaching.Domain.Students;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class PreviewPlanImportHandlerTests
{
    private readonly (CurrentCoach Coach, Guid CoachId) _coach = PlanFakes.CurrentCoach();
    private readonly FakeStudentRepository _students = new();
    private readonly ImportTestLibrary _library;

    public PreviewPlanImportHandlerTests() => _library = new ImportTestLibrary(_coach.CoachId);

    private PreviewPlanImportHandler Handler() =>
        new(_coach.Coach, _students, _library.Exercises, _library.Categories, _library.Foods);

    private Student AddStudent(CoachingStatus status)
    {
        var student = PlanFakes.Student(_coach.CoachId);
        if (status != CoachingStatus.Active)
            PlanFakes.WithCoaching(student, status);
        _students.Students.Add(student);
        return student;
    }

    // @BR-f15-import-giao-an-claude-005: học viên đang coaching hoặc tạm dừng của chính coach → xem trước được
    [Theory]
    [InlineData(CoachingStatus.Active)]
    [InlineData(CoachingStatus.Paused)]
    public async Task BR005_Coaching_or_paused_student_gets_a_preview(CoachingStatus status)
    {
        var student = AddStudent(status);
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var result = await Handler().HandleAsync(student.Id, html.ToBytes(), null);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(2, result.Value.Phases.Count(p => p.Selected));
        Assert.Equal<DateOnly?>(new DateOnly(2026, 11, 10), result.Value.SuggestedStartDate);
    }

    // @BR-f15-import-giao-an-claude-005
    [Fact]
    public async Task BR005_Ended_student_is_rejected()
    {
        var student = AddStudent(CoachingStatus.Ended);

        var result = await Handler().HandleAsync(student.Id, ClaudePlanHtml.Standard().ToBytes(), null);

        Assert.Equal(PhaseErrors.StudentEnded, result.Error);
    }

    // NFR-f15-import-giao-an-claude-002: học viên của coach khác coi như không tồn tại
    [Fact]
    public async Task Student_of_another_coach_is_not_found()
    {
        var other = PlanFakes.Student(Guid.NewGuid());
        _students.Students.Add(other);

        var result = await Handler().HandleAsync(other.Id, ClaudePlanHtml.Standard().ToBytes(), null);

        Assert.Equal(StudentErrors.NotFound, result.Error);
    }

    // @BR-f15-import-giao-an-claude-001
    [Fact]
    public async Task BR001_File_error_is_returned()
    {
        var student = AddStudent(CoachingStatus.Active);

        var result = await Handler().HandleAsync(student.Id, ImportWorkbook.Standard().ToBytes(), null);

        Assert.Equal(PlanImportErrors.FileInvalid, result.Error);
    }
}
```

- [x] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.PreviewPlanImportHandler"`
Expected: FAIL — `CS0246: The type or namespace name 'PreviewPlanImportHandler' could not be found`.

- [x] **Step 3: Tạo `backend/src/Coaching.Application/Plans/Import/PreviewPlanImport.cs`**

```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-001: xem trước — đọc file, áp quyết định (nếu có), đối chiếu thư viện hiện tại của coach. Không ghi gì.
/// </summary>
public sealed class PreviewPlanImportHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IExerciseRepository exercises,
    IExerciseCategoryRepository categories,
    IFoodRepository foods)
{
    public async Task<Result<PlanImportPreviewDto>> HandleAsync(Guid studentId, byte[] file, PlanImportDecisions? decisions,
        CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f15-import-giao-an-claude-002: học viên của coach khác coi như không tồn tại
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        // @BR-f15-import-giao-an-claude-005: đang coaching / tạm dừng được, đã kết thúc thì không
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        var read = ClaudePlanReader.Read(file);
        if (!read.IsSuccess)
            return read.Error!;

        // NFR-f15-import-giao-an-claude-002 NFR-f15-import-giao-an-claude-003: thư viện của chính coach, nạp một lần
        var library = await ImportLibraryIndex.LoadAsync(exercises, categories, foods, coach.Id, ct);
        return PlanImportAnalyzer.Analyze(read.Value, decisions ?? PlanImportDecisions.None, library).ToPreview();
    }
}
```

- [x] **Step 4: Thêm `DecisionsInvalid` vào `PlanImportErrors`**

Trong `backend/src/Coaching.Application/Plans/Import/PlanImportErrors.cs`, thêm ngay sau field `FileTooLarge`:

```csharp

    // @ADR-f15-import-giao-an-claude-004: phần "decisions" của multipart không phải JSON quyết định đọc được
    public static readonly Error DecisionsInvalid =
        new("planimport.decisions_invalid", "Không đọc được lựa chọn import. Tải lại trang rồi thử lại.");
```

- [x] **Step 5: Đăng ký DI trong `backend/src/Coaching.Application/DependencyInjection.cs`**

Thay dòng `using Coaching.Application.Plans.Commands;` bằng:

```csharp
using Coaching.Application.Plans.Commands;
using Coaching.Application.Plans.Import;
```

Thay dòng `        services.AddScoped<ClonePhaseHandler>(); // @ADR-f05c-nhan-ban-phase-003` bằng:

```csharp
        services.AddScoped<ClonePhaseHandler>(); // @ADR-f05c-nhan-ban-phase-003
        services.AddScoped<PreviewPlanImportHandler>(); // @ADR-f15-import-giao-an-claude-001
```

- [x] **Step 6: Chạy test Application, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.PreviewPlanImportHandler"`
Expected: PASS (5 test).

- [x] **Step 7: Viết helper integration `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseImportRequests.cs`**

```csharp
using System.Net.Http.Headers;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans.Import;
using Coaching.TestSupport;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Coach mới (thư viện riêng) + học viên đang coaching + thư viện có mọi bài / thực phẩm của file, Id theo tên.</summary>
internal sealed record ImportCoach(HttpClient Client, Guid StudentId, IReadOnlyDictionary<string, Guid> Exercises,
    IReadOnlyDictionary<string, Guid> Foods);

/// <summary>F15: POST multipart /api/admin/students/{studentId}/phase-imports[/preview] (file + decisions).</summary>
internal static class PhaseImportRequests
{
    public static string PreviewUrl(Guid studentId) => $"/api/admin/students/{studentId}/phase-imports/preview";

    public static string CreateUrl(Guid studentId) => $"/api/admin/students/{studentId}/phase-imports";

    public static Task<HttpResponseMessage> PreviewAsync(HttpClient client, Guid studentId, byte[] file, PlanImportDecisions? decisions = null) =>
        PostRawAsync(client, PreviewUrl(studentId), file, decisions is null ? null : JsonSerializer.Serialize(decisions, JsonSerializerOptions.Web));

    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, Guid studentId, byte[] file, PlanImportDecisions decisions) =>
        PostRawAsync(client, CreateUrl(studentId), file, JsonSerializer.Serialize(decisions, JsonSerializerOptions.Web));

    public static async Task<HttpResponseMessage> PostRawAsync(HttpClient client, string url, byte[] file, string? decisionsJson)
    {
        using var content = new MultipartFormDataContent();
        var part = new ByteArrayContent(file);
        part.Headers.ContentType = new MediaTypeHeaderValue("text/html");
        content.Add(part, "file", "giao-an-claude.html");
        if (decisionsJson is not null)
            content.Add(new StringContent(decisionsJson), "decisions");
        return await client.PostAsync(url, content);
    }

    public static async Task<ImportCoach> CoachWithLibraryAsync(ApiFactory factory, ClaudePlanHtml file)
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory);
        var student = await StudentRequests.CreateAsync(coach, "Phạm Hoàng Quân");
        var exercises = new Dictionary<string, Guid>();
        foreach (var (name, equipment) in file.Exercises())
            exercises[name] = (await ExerciseRequests.CreateAsync(coach, name, "Ngực", equipment)).Id;
        var foods = new Dictionary<string, Guid>();
        foreach (var (name, unit) in file.FoodsWithUnits())
            foods[name] = (await FoodRequests.CreateAsync(coach, name, "Carb", unit)).Id;
        return new ImportCoach(coach, student.Id, exercises, foods);
    }
}
```

- [x] **Step 8: Viết test integration đỏ `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseImportPreviewApiTests.cs`**

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans.Import;
using Coaching.TestSupport;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseImportPreviewApiTests(ApiFactory factory)
{
    // @ADR-f15-import-giao-an-claude-001: file sạch → 200, mọi phase chọn sẵn, ngày gợi ý = ngày trong file, không còn mục mở
    [Fact]
    public async Task ADR001_Preview_of_a_clean_file_returns_every_phase_selected_and_nothing_open()
    {
        var html = ClaudePlanHtml.Standard();
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);

        var response = await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, html.ToBytes());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = (await response.Content.ReadFromJsonAsync<PlanImportPreviewDto>())!;
        Assert.Equal(new[] { true, true }, preview.Phases.Select(p => p.Selected));
        Assert.Equal<DateOnly?>(new DateOnly(2026, 11, 10), preview.SuggestedStartDate);
        Assert.Empty(preview.Unmatched);
        Assert.Empty(preview.Issues);
        Assert.Empty(preview.Violations);
    }

    // NFR-f15-import-giao-an-claude-002: học viên của coach khác → 404
    [Fact]
    public async Task Student_of_another_coach_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên của coach khác");
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory);

        var response = await PhaseImportRequests.PreviewAsync(other, student.Id, ClaudePlanHtml.Standard().ToBytes());

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.NotFound, "student.not_found");
    }

    // NFR-f15-import-giao-an-claude-002: chỉ coach (AdminOnly)
    [Fact]
    public async Task Student_account_cannot_import()
    {
        var student = await ExerciseRequests.StudentClientAsync(factory);

        var response = await PhaseImportRequests.PreviewAsync(student, Guid.NewGuid(), ClaudePlanHtml.Standard().ToBytes());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // @BR-f15-import-giao-an-claude-002
    [Fact]
    public async Task BR002_File_over_5_MB_is_rejected()
    {
        var html = ClaudePlanHtml.Standard();
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);

        var response = await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, html.ToBytes(6 * 1024 * 1024));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.file_too_large");
    }

    // @BR-f15-import-giao-an-claude-001
    [Fact]
    public async Task BR001_Excel_file_is_rejected()
    {
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, ClaudePlanHtml.Standard());

        var response = await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, ImportWorkbook.Standard().ToBytes());

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.file_invalid");
    }

    // @BR-f15-import-giao-an-claude-005
    [Fact]
    public async Task BR005_Ended_student_is_rejected()
    {
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, ClaudePlanHtml.Standard());
        await PhaseRequests.ChangeCoachingStatusAsync(coach.Client, coach.StudentId, "Ended");

        var response = await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, ClaudePlanHtml.Standard().ToBytes());

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.student_ended");
    }

    // @ADR-f15-import-giao-an-claude-004
    [Fact]
    public async Task ADR004_Unreadable_decisions_are_rejected()
    {
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, ClaudePlanHtml.Standard());

        var response = await PhaseImportRequests.PostRawAsync(coach.Client, PhaseImportRequests.PreviewUrl(coach.StudentId),
            ClaudePlanHtml.Standard().ToBytes(), "{");

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.decisions_invalid");
    }
}
```

- [x] **Step 9: Chạy test integration, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseImportPreview"`
Expected: FAIL — các test nhận `404 NotFound` (chưa có route) thay vì 200/400/409.

- [x] **Step 10: Tạo `backend/src/Coaching.Api/Controllers/Admin/PhaseImportsController.cs`**

```csharp
using System.Text.Json;
using Coaching.Api.Common;
using Coaching.Application.Common;
using Coaching.Application.Plans.Import;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>
/// @ADR-f15-import-giao-an-claude-001: import giáo án Claude — xem trước và tạo đều nhận lại file + quyết định (server không lưu bản tạm).
/// NFR-f15-import-giao-an-claude-002: AdminOnly (AdminControllerBase); học viên của coach khác → 404. File chỉ nằm trong bộ nhớ.
/// </summary>
public sealed class PhaseImportsController : AdminControllerBase
{
    /// <summary>Phần multipart ngoài nội dung file (ranh giới, tiêu đề phần, JSON quyết định).</summary>
    private const long OverheadBytes = 64 * 1024;

    private const long LimitBytes = ClaudePlanReader.MaxBytes + OverheadBytes;

    [HttpPost("~/api/admin/students/{studentId:guid}/phase-imports/preview")]
    [Consumes("multipart/form-data")]
    [DisableFormValueModelBinding]
    [RequestSizeLimit(LimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimitBytes, MemoryBufferThreshold = (int)LimitBytes)]
    [ProducesResponseType<PlanImportPreviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Preview(Guid studentId, [FromServices] PreviewPlanImportHandler handler,
        CancellationToken cancellationToken)
    {
        var form = await ReadAsync(cancellationToken);
        if (form.Error is { } error)
            return error.ToProblem(this);
        return (await handler.HandleAsync(studentId, form.File!, form.Decisions, cancellationToken)).ToActionResult(this);
    }

    /// <summary>Đọc multipart: phần "file" (bắt buộc, ≤ 5 MB) và phần "decisions" (JSON, tuỳ chọn).</summary>
    private async Task<(byte[]? File, PlanImportDecisions? Decisions, Error? Error)> ReadAsync(CancellationToken cancellationToken)
    {
        // @BR-f15-import-giao-an-claude-002: từ chối theo Content-Length trước khi đọc body (không để 413 thô của Kestrel)
        if (Request.ContentLength > LimitBytes)
            return (null, null, PlanImportErrors.FileTooLarge);

        IFormCollection form;
        try
        {
            form = await Request.ReadFormAsync(cancellationToken);
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return (null, null, PlanImportErrors.FileTooLarge);
        }
        catch (InvalidDataException)
        {
            return (null, null, PlanImportErrors.FileInvalid);
        }

        // @BR-f15-import-giao-an-claude-001
        if (form.Files.GetFile("file") is not { } file)
            return (null, null, PlanImportErrors.FileInvalid);
        if (file.Length > ClaudePlanReader.MaxBytes)
            return (null, null, PlanImportErrors.FileTooLarge);

        using var buffer = new MemoryStream((int)file.Length);
        await using (var stream = file.OpenReadStream())
            await stream.CopyToAsync(buffer, cancellationToken);

        PlanImportDecisions? decisions = null;
        if (form.TryGetValue("decisions", out var raw) && !string.IsNullOrWhiteSpace(raw.ToString()))
        {
            try
            {
                decisions = JsonSerializer.Deserialize<PlanImportDecisions>(raw.ToString(), JsonSerializerOptions.Web);
            }
            catch (JsonException)
            {
                return (null, null, PlanImportErrors.DecisionsInvalid); // @ADR-f15-import-giao-an-claude-004
            }
        }

        return (buffer.ToArray(), decisions, null);
    }
}
```

- [x] **Step 11: Chạy test integration, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseImportPreview"`
Expected: PASS (7 test).

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Architecture"`
Expected: PASS (endpoint mới không cho anonymous).

- [x] **Step 12: Commit**

```bash
git add backend/src/Coaching.Application/Plans/Import/PreviewPlanImport.cs backend/src/Coaching.Application/Plans/Import/PlanImportErrors.cs \
  backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/PhaseImportsController.cs \
  backend/tests/Coaching.Application.Tests/Plans/Import/PreviewPlanImportHandlerTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseImportRequests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseImportPreviewApiTests.cs
git commit -m "$(cat <<'EOF'
feat(api): F15 T8 xem trước import giáo án Claude (POST phase-imports/preview)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 9: Tạo phase nháp từ import — handler + endpoint `POST …/phase-imports` (tất cả hoặc không)

> **Bổ sung sau plan review (bắt buộc):** chỉ đưa vào `planimport.library_changed` những bài/thực phẩm mà lúc xem trước đã **khớp** hoặc coach đã **chọn** trong decisions (BR-030 "đã chọn"); tên chỉ khớp bản đang ẩn ngay từ đầu và chưa có quyết định → báo trong `planimport.unresolved`. Thêm 1 integration test cho trường hợp này.

**Files:**
- Create: `backend/src/Coaching.Application/Plans/Import/CreatePlanImport.cs`
- Modify: `backend/src/Coaching.Application/Plans/Import/PlanImportErrors.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Admin/PhaseImportsController.cs`
- Test: `backend/tests/Coaching.Application.Tests/Plans/Import/CreatePlanImportHandlerTests.cs`
- Test: `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseImportCreateApiTests.cs`

**Interfaces:**
- Consumes: Task 6/7 `PlanImportAnalysis.Selected/Pending/Unmatched/LibraryChanged/Violations`, `AnalyzedPhase.Command`; `IProgramRepository.FindByStudentAsync/Add`, `Program.Create`, `IPhaseRepository.Add`, `Phase.CreateDraft`, `PhaseInfo`, `PhaseContentWriter.ApplyAsync`, `IUnitOfWork.ExecuteInTransactionAsync/SaveChangesAsync`, `ReferenceConstraintException`, `PhaseWriteErrors.FromReferenceConstraint`; test fakes `FakeProgramRepository`, `FakePhaseRepository`, `FakeUnitOfWork`; Task 8 `PhaseImportRequests`, `PhaseImportsController.ReadAsync`.
- Produces:
  - `public sealed class CreatePlanImportHandler(CurrentCoach, IStudentRepository, IProgramRepository, IPhaseRepository, IExerciseRepository, IExerciseCategoryRepository, IFoodRepository, PhaseContentWriter, IUnitOfWork) { Task<Result<PlanImportCreatedDto>> HandleAsync(Guid studentId, byte[] file, PlanImportDecisions? decisions, CancellationToken ct = default); }`
  - `PlanImportErrors.NoPhaseSelected`, `StartRequired`, `Unresolved(IReadOnlyList<string> unmatched, IReadOnlyList<string> pending)` (extensions `unmatched`, `pending`), `LibraryChanged(IReadOnlyList<PlanImportLibraryItemDto>)` (extension `items`), `InvalidContent(IReadOnlyList<PlanImportViolationDto>)` (extension `violations`).
  - `PhaseImportsController.Create` tại `POST /api/admin/students/{studentId:guid}/phase-imports` → 201 `PlanImportCreatedDto`.

**Owns:** `@BR-f15-import-giao-an-claude-007`, `@BR-f15-import-giao-an-claude-015`, `@BR-f15-import-giao-an-claude-029`, `@BR-f15-import-giao-an-claude-030` | `@ADR-f15-import-giao-an-claude-001`, `@ADR-f15-import-giao-an-claude-002`

- [ ] **Step 1: Viết test đỏ `backend/tests/Coaching.Application.Tests/Plans/Import/CreatePlanImportHandlerTests.cs`**

```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Import;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class CreatePlanImportHandlerTests
{
    private static readonly DateOnly Nov10 = new(2026, 11, 10);

    private readonly (CurrentCoach Coach, Guid CoachId) _coach = PlanFakes.CurrentCoach();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakePhaseRepository _phases = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly ImportTestLibrary _library;
    private readonly Student _student;

    public CreatePlanImportHandlerTests()
    {
        _library = new ImportTestLibrary(_coach.CoachId);
        _student = PlanFakes.Student(_coach.CoachId);
        _students.Students.Add(_student);
    }

    private CreatePlanImportHandler Handler() => new(_coach.Coach, _students, _programs, _phases, _library.Exercises, _library.Categories,
        _library.Foods, new PhaseContentWriter(_library.Exercises, _library.Categories, _library.Foods), _unitOfWork);

    private static PlanImportDecisions From(DateOnly start) => PlanImportDecisions.None with { StartDate = start };

    // @ADR-f15-import-giao-an-claude-002 @BR-f15-import-giao-an-claude-007: mỗi phase được chọn → một phase Nháp; một transaction, một SaveChanges
    [Fact]
    public async Task ADR002_Every_selected_phase_becomes_a_draft_in_one_transaction()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(_phases.Added.Select(p => p.Id), result.Value.PhaseIds);
        Assert.Equal(new[] { ("Phase 2: Accumulation 2", PhaseStatus.Draft, Nov10), ("Phase 3: Intensification 1", PhaseStatus.Draft, new DateOnly(2026, 12, 8)) },
            _phases.Added.Select(p => (p.Name, p.Status, p.StartDate)));
        Assert.Equal((1, 1, 1), (_unitOfWork.Transactions, _unitOfWork.SaveCount, _programs.Programs.Count));
        Assert.All(_phases.Added, p => Assert.Equal((_programs.Programs[0].Id, _student.Id), (p.ProgramId, p.StudentId)));
    }

    // @BR-f15-import-giao-an-claude-007: import lại cùng file → thêm phase Nháp mới, dùng lại chương trình
    [Fact]
    public async Task BR007_Importing_the_same_file_again_adds_new_drafts()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));
        var again = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.True(again.IsSuccess, again.Error?.Code);
        Assert.Equal(4, _phases.Added.Select(p => p.Id).Distinct().Count());
        Assert.Single(_programs.Programs);
    }

    // @BR-f15-import-giao-an-claude-015: video, nhóm cơ, dụng cụ, macro lấy theo thư viện lúc tạo, không theo file
    [Fact]
    public async Task BR015_Exercise_and_food_snapshots_come_from_the_library()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases.RemoveAt(1);
        var rack = _library.AddExercise("Rack Pull", "Barbell", video: "https://www.youtube.com/watch?v=thuVien0001");
        var rice = _library.AddFood("Cơm trắng", nutrition: FoodNutrition.Create(130m, 28.2m, 0.3m, 2.7m));
        _library.AddAll(html);

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var phase = Assert.Single(_phases.Added);
        var row = phase.Sessions.Single(s => s.Name == "Pull").Exercises[0];
        Assert.Equal(new ExerciseSnapshot("Rack Pull", "Ngực", "Barbell", rack.VideoUrl), row.Snapshot);
        Assert.NotEqual(ClaudePlan.FileVideo, row.Snapshot.VideoUrl);
        var item = phase.Meals.Single(m => m.Name == "Meal 1").Items[0];
        Assert.Equal(new FoodSnapshot("Cơm trắng", rice.Group, FoodUnit.Gram, rice.Nutrition), item.Snapshot);
    }

    // @BR-f15-import-giao-an-claude-029: còn mục chưa xử lý ở một phase → không phase nào được tạo
    [Fact]
    public async Task BR029_An_open_item_in_any_selected_phase_creates_nothing()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].ExerciseNamed("Leg Press")["reps"] = "4–6";
        html.Phases[1].AddMeal(ClaudePlan.Meal("Meal 2", "", "", ("100 gram", "Thực phẩm lạ")));
        _library.AddAll(html, "Thực phẩm lạ");

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.Equal("planimport.unresolved", result.Error!.Code);
        Assert.Equal(new[] { "p1.s1.e0.reps" }, (IEnumerable<string>)result.Error.Extensions!["pending"]!);
        Assert.Equal(new[] { "thuc pham la" }, (IEnumerable<string>)result.Error.Extensions["unmatched"]!);
        Assert.Empty(_phases.Added);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    // @BR-f15-import-giao-an-claude-029: mọi mục đã xử lý / xác nhận → tạo đủ trong một lần
    [Fact]
    public async Task BR029_Resolved_items_let_every_phase_be_created()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].ExerciseNamed("Leg Press")["reps"] = "4–6";
        html.Phases[1].AddMeal(ClaudePlan.Meal("Meal 2", "", "", ("100 gram", "Thực phẩm lạ")));
        _library.AddAll(html, "Thực phẩm lạ");

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10) with
        {
            Confirmations = [new PlanImportConfirmation("p1.s1.e0.reps", "6-8")],
            Foods = [new PlanImportFoodChoice("thuc pham la", null)],
        });

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal("6-8", _phases.Added[1].Sessions.Single(s => s.Name == "Lower").Exercises[0].Dose.Reps);
        Assert.Empty(_phases.Added[1].Meals.Single(m => m.Name == "Meal 2").Items);
    }

    // @BR-f15-import-giao-an-claude-030: lúc tạo kiểm lại thư viện — mục bị ẩn sau xem trước → không tạo gì, báo đủ mọi mục
    [Fact]
    public async Task BR030_Items_hidden_after_preview_create_nothing_and_are_all_reported()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);
        _library.Exercises.Exercises.Single(e => e.Name == "Rack Pull").Hide();
        _library.Foods.Foods.Single(f => f.Name == "Cơm trắng").Hide();

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.Equal("planimport.library_changed", result.Error!.Code);
        var items = (IEnumerable<PlanImportLibraryItemDto>)result.Error.Extensions!["items"]!;
        Assert.Equal(new[] { ("exercise", "Rack Pull"), ("food", "Cơm trắng") }, items.Select(i => (i.Kind, i.Name)));
        Assert.Empty(_phases.Added);
    }

    // @BR-f15-import-giao-an-claude-030: mục coach đã chọn tay nhưng bị ẩn trước lúc tạo
    [Fact]
    public async Task BR030_Library_item_chosen_by_the_coach_that_is_now_hidden_is_reported()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases.RemoveAt(1);
        html.Phases[0].SessionNamed("Pull").AddExercise(ClaudePlan.Exercise("B. Nordic Curl", "Bodyweight"));
        _library.AddAll(html, "Nordic Curl");
        var hamstring = _library.AddExercise("Lying Leg Curl", "Machine", hidden: true);

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10) with
        {
            Exercises = [new PlanImportExerciseChoice("nordic curl|bodyweight", hamstring.Id)],
        });

        Assert.Equal("planimport.library_changed", result.Error!.Code);
        Assert.Equal("Lying Leg Curl", Assert.Single((IEnumerable<PlanImportLibraryItemDto>)result.Error.Extensions!["items"]!).Name);
    }

    // @BR-f15-import-giao-an-claude-006 @BR-f15-import-giao-an-claude-008: chưa chọn phase / chưa có ngày bắt đầu → không tạo
    [Fact]
    public async Task No_phase_or_no_start_date_creates_nothing()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var noPhase = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10) with { Phases = [] });
        var noStart = await Handler().HandleAsync(_student.Id, html.ToBytes(), PlanImportDecisions.None);

        Assert.Equal(PlanImportErrors.NoPhaseSelected, noPhase.Error);
        Assert.Equal(PlanImportErrors.StartRequired, noStart.Error);
        Assert.Empty(_phases.Added);
    }

    // @BR-f15-import-giao-an-claude-031: vi phạm → không tạo, báo đủ mọi vi phạm
    [Fact]
    public async Task BR031_Violations_create_nothing_and_are_all_listed()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0]["name"] = new string('P', 120);
        html.Phases[0]["weeks"] = 60;
        _library.AddAll(html);

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.Equal("planimport.invalid_content", result.Error!.Code);
        var codes = ((IEnumerable<PlanImportViolationDto>)result.Error.Extensions!["violations"]!).Select(v => v.Code).ToList();
        Assert.Contains("phase.name_too_long", codes);
        Assert.Contains("phase.weeks_out_of_range", codes);
        Assert.Empty(_phases.Added);
    }

    // @BR-f15-import-giao-an-claude-005
    [Fact]
    public async Task BR005_Ended_student_gets_nothing()
    {
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);

        var result = await Handler().HandleAsync(_student.Id, ClaudePlanHtml.Standard().ToBytes(), From(Nov10));

        Assert.Equal(PhaseErrors.StudentEnded, result.Error);
    }
}
```

- [ ] **Step 2: Chạy test, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import.CreatePlanImportHandler"`
Expected: FAIL — `CS0246: The type or namespace name 'CreatePlanImportHandler' could not be found`.

- [ ] **Step 3: Thêm mã lỗi tạo vào `PlanImportErrors`**

Trong `backend/src/Coaching.Application/Plans/Import/PlanImportErrors.cs`, thêm ngay sau field `DecisionsInvalid`:

```csharp

    // @BR-f15-import-giao-an-claude-006
    public static readonly Error NoPhaseSelected = new("planimport.no_phase_selected", "Chọn ít nhất một phase để import.");

    // @BR-f15-import-giao-an-claude-008
    public static readonly Error StartRequired = new("planimport.start_required", "Chọn ngày bắt đầu phase đầu.");

    /// <summary>@BR-f15-import-giao-an-claude-029: extensions unmatched (khoá tên chưa khớp), pending (id vấn đề chưa xác nhận).</summary>
    public static Error Unresolved(IReadOnlyList<string> unmatched, IReadOnlyList<string> pending) =>
        new("planimport.unresolved", "Còn tên chưa khớp thư viện hoặc giá trị chưa xác nhận. Xử lý hết rồi tạo lại.", ErrorKind.Validation,
            new Dictionary<string, object?> { ["unmatched"] = unmatched, ["pending"] = pending });

    /// <summary>@BR-f15-import-giao-an-claude-030: extension items — mọi bài / thực phẩm không còn đang hiện.</summary>
    public static Error LibraryChanged(IReadOnlyList<PlanImportLibraryItemDto> items) =>
        new("planimport.library_changed", "Có bài tập hoặc thực phẩm không còn trong thư viện.", ErrorKind.Validation,
            new Dictionary<string, object?> { ["items"] = items });

    /// <summary>@BR-f15-import-giao-an-claude-031: extension violations — mọi vi phạm ràng buộc nội dung.</summary>
    public static Error InvalidContent(IReadOnlyList<PlanImportViolationDto> violations) =>
        new("planimport.invalid_content", "Phase trong file vi phạm ràng buộc soạn phase.", ErrorKind.Validation,
            new Dictionary<string, object?> { ["violations"] = violations });
```

- [ ] **Step 4: Tạo `backend/src/Coaching.Application/Plans/Import/CreatePlanImport.cs`**

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-001: tạo — đọc lại file, áp quyết định, phân tích lại với thư viện MỚI NHẤT (không tin bản xem trước của client),
/// còn vấn đề thì không tạo gì; đủ thì @ADR-f15-import-giao-an-claude-002 mỗi phase được chọn = Phase.CreateDraft + PhaseContentWriter.ApplyAsync,
/// tất cả trong một ExecuteInTransactionAsync, một SaveChanges.
/// </summary>
public sealed class CreatePlanImportHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IProgramRepository programs,
    IPhaseRepository phases,
    IExerciseRepository exercises,
    IExerciseCategoryRepository categories,
    IFoodRepository foods,
    PhaseContentWriter writer,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PlanImportCreatedDto>> HandleAsync(Guid studentId, byte[] file, PlanImportDecisions? decisions,
        CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f15-import-giao-an-claude-002
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        // @BR-f15-import-giao-an-claude-005
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        var read = ClaudePlanReader.Read(file);
        if (!read.IsSuccess)
            return read.Error!;

        var chosen = decisions ?? PlanImportDecisions.None;
        var phaseCount = read.Value.Phases!.Count;

        // @BR-f15-import-giao-an-claude-006: phải chọn ít nhất một phase của file
        if (chosen.Phases is { } indexes && !indexes.Any(i => i >= 0 && i < phaseCount))
            return PlanImportErrors.NoPhaseSelected;

        // @BR-f15-import-giao-an-claude-008: lúc tạo bắt buộc ngày coach chọn
        if (chosen.StartDate is null)
            return PlanImportErrors.StartRequired;

        var library = await ImportLibraryIndex.LoadAsync(exercises, categories, foods, coach.Id, ct);
        var analysis = PlanImportAnalyzer.Analyze(read.Value, chosen, library);

        // @BR-f15-import-giao-an-claude-030: bài / thực phẩm đã chọn hoặc đã khớp mà không còn đang hiện → báo đủ mọi mục
        if (analysis.LibraryChanged.Count > 0)
            return PlanImportErrors.LibraryChanged(analysis.LibraryChanged);

        // @BR-f15-import-giao-an-claude-029: còn tên chưa khớp chưa xử lý / giá trị chưa xác nhận / nhóm chưa chọn ở bất kỳ phase được chọn nào
        var unmatched = analysis.Unmatched.Where(u => u.Reason != UnmatchedReasons.Hidden).Select(u => u.Key).ToList();
        if (unmatched.Count > 0 || analysis.Pending.Count > 0)
            return PlanImportErrors.Unresolved(unmatched, analysis.Pending);

        // @BR-f15-import-giao-an-claude-031
        if (analysis.Violations.Count > 0)
            return PlanImportErrors.InvalidContent(analysis.Violations);

        // @ADR-f15-import-giao-an-claude-002
        return await unitOfWork.ExecuteInTransactionAsync(innerCt => CreateAsync(coach.Id, student.Id, analysis.Selected, innerCt), ct);
    }

    private async Task<Result<PlanImportCreatedDto>> CreateAsync(Guid coachId, Guid studentId, IReadOnlyList<AnalyzedPhase> selected,
        CancellationToken ct)
    {
        // @BR-f05a-phase-buoi-tap-001: chương trình tạo ngầm ở phase đầu tiên, phase sau dùng lại
        var program = await programs.FindByStudentAsync(studentId, coachId, ct);
        if (program is null)
        {
            program = Program.Create(coachId, studentId);
            programs.Add(program);
        }

        var ids = new List<Guid>(selected.Count);
        foreach (var phase in selected)
        {
            var command = phase.Command;
            // @BR-f15-import-giao-an-claude-007: luôn là phase Nháp MỚI — không phát hành, không chạm phase đã có; Nháp được chồng ngày nên
            // không kiểm PhaseOverlap (chặn ở lúc phát hành)
            var draft = Phase.CreateDraft(program.Id, coachId, studentId,
                new PhaseInfo(command.Name, command.StartDate, command.Weeks, command.SessionsPerWeek, command.Goal, command.ScheduleNote));

            // @BR-f15-import-giao-an-claude-015: PhaseContentWriter chụp bản bài / thực phẩm từ thư viện LÚC TẠO (video, nhóm cơ, dụng cụ,
            // nhóm, đơn vị, macro theo thư viện, không theo file); lỗi nội dung → DomainException 400, transaction huỷ trọn
            var written = await writer.ApplyAsync(draft, command, coachId, ct);
            if (!written.IsSuccess)
                return written.Error!;

            phases.Add(draft);
            ids.Add(draft.Id);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ReferenceConstraintException e)
        {
            // bài / thực phẩm bị xoá giữa lúc kiểm và lúc ghi (FK SQL 547) → 400, không phase nào được tạo
            return PhaseWriteErrors.FromReferenceConstraint(e);
        }

        return new PlanImportCreatedDto(ids);
    }
}
```

- [ ] **Step 5: Đăng ký DI**

Trong `backend/src/Coaching.Application/DependencyInjection.cs`, thay dòng:

```csharp
        services.AddScoped<PreviewPlanImportHandler>(); // @ADR-f15-import-giao-an-claude-001
```

bằng:

```csharp
        services.AddScoped<PreviewPlanImportHandler>(); // @ADR-f15-import-giao-an-claude-001
        services.AddScoped<CreatePlanImportHandler>(); // @ADR-f15-import-giao-an-claude-002
```

- [ ] **Step 6: Chạy test Application, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Plans.Import"`
Expected: PASS (mọi test `Plans.Import`, `CreatePlanImportHandlerTests` 10 test).

- [ ] **Step 7: Viết test integration đỏ `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseImportCreateApiTests.cs`**

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Application.Plans.Import;
using Coaching.TestSupport;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseImportCreateApiTests(ApiFactory factory)
{
    private static readonly PlanImportDecisions FromNov10 = PlanImportDecisions.None with { StartDate = new DateOnly(2026, 11, 10) };

    // @ADR-f15-import-giao-an-claude-001 @ADR-f15-import-giao-an-claude-002: xem trước rồi tạo → 201 + Id các phase Nháp
    [Fact]
    public async Task ADR001_Create_after_preview_returns_201_with_the_new_draft_ids()
    {
        var html = ClaudePlanHtml.Standard();
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);
        Assert.Equal(HttpStatusCode.OK, (await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, html.ToBytes())).StatusCode);

        var response = await PhaseImportRequests.CreateAsync(coach.Client, coach.StudentId, html.ToBytes(), FromNov10);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<PlanImportCreatedDto>())!;
        var list = await PhaseRequests.ListAsync(coach.Client, coach.StudentId);
        Assert.Equal(created.PhaseIds.Order(), list.Select(p => p.Id).Order());
        Assert.All(list, p => Assert.Equal("Draft", p.Status));
        var first = await PhaseRequests.GetAsync(coach.Client, created.PhaseIds[0]);
        Assert.Equal(new[] { "Weight", "Steps", "Sleep", "Adherence" }, first.CheckInMetrics.Select(m => m.Code));
        Assert.NotNull(first.OriginalMenu);
    }

    // @ADR-f15-import-giao-an-claude-002: lỗi khi ghi phase thứ hai (giờ bữa ngược — Domain chặn) → transaction huỷ, không phase nào được tạo
    [Fact]
    public async Task ADR002_Failure_while_writing_the_second_phase_creates_no_phase()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].ClearMeals().AddMeal(ClaudePlan.Meal("Meal 1", "09:00", "08:00", ("150 gram", "Cơm trắng")));
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);

        var response = await PhaseImportRequests.CreateAsync(coach.Client, coach.StudentId, html.ToBytes(), FromNov10);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "meal.time_reversed");
        Assert.Empty(await PhaseRequests.ListAsync(coach.Client, coach.StudentId));
    }

    // @BR-f15-import-giao-an-claude-030: bài + thực phẩm bị ẩn giữa xem trước và tạo → 400 kèm đủ hai mục, không tạo gì
    [Fact]
    public async Task BR030_Items_hidden_between_preview_and_create_block_every_phase()
    {
        var html = ClaudePlanHtml.Standard();
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);
        Assert.Equal(HttpStatusCode.OK, (await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, html.ToBytes())).StatusCode);
        await ExerciseRequests.HideInDatabaseAsync(factory, coach.Exercises["Rack Pull"]);
        await FoodRequests.HideInDatabaseAsync(factory, coach.Foods["Cơm trắng"]);

        var response = await PhaseImportRequests.CreateAsync(coach.Client, coach.StudentId, html.ToBytes(), FromNov10);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.library_changed");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var names = problem.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).ToList();
        Assert.Equal(new[] { "Rack Pull", "Cơm trắng" }, names);
        Assert.Empty(await PhaseRequests.ListAsync(coach.Client, coach.StudentId));
    }

    // @BR-f15-import-giao-an-claude-029: 400 unresolved liệt kê id vấn đề chưa xác nhận
    [Fact]
    public async Task BR029_Unconfirmed_value_blocks_every_phase()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].ExerciseNamed("Leg Press")["reps"] = "4–6";
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);

        var response = await PhaseImportRequests.CreateAsync(coach.Client, coach.StudentId, html.ToBytes(), FromNov10);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.unresolved");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("p1.s1.e0.reps", Assert.Single(problem.RootElement.GetProperty("pending").EnumerateArray()).GetString());
        Assert.Empty(await PhaseRequests.ListAsync(coach.Client, coach.StudentId));
    }
}
```

- [ ] **Step 8: Chạy test integration, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseImportCreate"`
Expected: FAIL — create trả `404 NotFound` (chưa có action) thay vì 201/400.

- [ ] **Step 9: Thêm action `Create` vào `PhaseImportsController`**

Trong `backend/src/Coaching.Api/Controllers/Admin/PhaseImportsController.cs`, thêm ngay TRƯỚC dòng `    /// <summary>Đọc multipart: phần "file" (bắt buộc, ≤ 5 MB) và phần "decisions" (JSON, tuỳ chọn).</summary>`:

```csharp
    // @ADR-f15-import-giao-an-claude-001 @ADR-f15-import-giao-an-claude-002: đọc lại file + quyết định, phân tích lại rồi tạo các phase Nháp
    // trong một transaction; 201 { phaseIds }
    [HttpPost("~/api/admin/students/{studentId:guid}/phase-imports")]
    [Consumes("multipart/form-data")]
    [DisableFormValueModelBinding]
    [RequestSizeLimit(LimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimitBytes, MemoryBufferThreshold = (int)LimitBytes)]
    [ProducesResponseType<PlanImportCreatedDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(Guid studentId, [FromServices] CreatePlanImportHandler handler,
        [FromServices] ILogger<PhaseImportsController> logger, CancellationToken cancellationToken)
    {
        var form = await ReadAsync(cancellationToken);
        if (form.Error is { } error)
            return error.ToProblem(this);

        var result = await handler.HandleAsync(studentId, form.File!, form.Decisions, cancellationToken);
        if (!result.IsSuccess)
            return result.Error!.ToProblem(this);

        // Monitoring: chỉ số phase, không log nội dung file
        logger.LogInformation("Import giáo án Claude: tạo {Count} phase nháp", result.Value.PhaseIds.Count);
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

```

- [ ] **Step 10: Chạy test integration, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseImport"`
Expected: PASS (7 test preview + 4 test create).

- [ ] **Step 11: Commit**

```bash
git add backend/src/Coaching.Application/Plans/Import/CreatePlanImport.cs backend/src/Coaching.Application/Plans/Import/PlanImportErrors.cs \
  backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/PhaseImportsController.cs \
  backend/tests/Coaching.Application.Tests/Plans/Import/CreatePlanImportHandlerTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseImportCreateApiTests.cs
git commit -m "$(cat <<'EOF'
feat(api): F15 T9 tạo phase nháp từ import giáo án Claude (tất cả hoặc không)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---
### Task 10: Web admin — model và API import giáo án

**Files:**
- Modify: `frontend/projects/admin/src/app/plans/plan.models.ts`
- Modify: `frontend/projects/admin/src/app/plans/plans.api.ts`
- Test: `frontend/projects/admin/src/app/plans/plans.api.spec.ts`

**Interfaces:**
- Consumes: Task 8/9 endpoint `POST /api/admin/students/{id}/phase-imports/preview` (200 `PlanImportPreviewDto`), `POST /api/admin/students/{id}/phase-imports` (201 `{ phaseIds }`); `FoodUnitCode`, `SupplementGroupCode` (đã có trong `plan.models.ts`).
- Produces (TS): `PlanImportDecisions`, `ImportIssueKind`, `ImportUnmatchedReason`, `ImportExerciseRow`, `ImportSessionRow`, `ImportMealItemRow`, `ImportMealRow`, `ImportSupplementRow`, `ImportPhase`, `ImportUnmatched`, `ImportIssue`, `ImportViolation`, `PlanImportPreview`, `PlanImportCreated`, `IMPORT_REASON_LABEL`, `IMPORT_ISSUE_LABEL`; `PlansApi.previewImport(studentId: string, file: File, decisions: PlanImportDecisions | null): Observable<PlanImportPreview>`, `PlansApi.createImport(studentId: string, file: File, decisions: PlanImportDecisions): Observable<PlanImportCreated>`.

- [ ] **Step 1: Viết test đỏ — thêm vào `frontend/projects/admin/src/app/plans/plans.api.spec.ts`**

Thêm test sau vào trong `describe('PlansApi', …)`, ngay trước dấu `});` cuối cùng của file:

```ts
  // @ADR-f15-import-giao-an-claude-001: xem trước và tạo đều gửi lại file (+ quyết định) dạng multipart
  it('posts the Claude plan file and the decisions as multipart for preview and create', () => {
    const { api, http } = setup();
    const file = new File(['<html></html>'], 'giao-an.html', { type: 'text/html' });
    const decisions = { phases: [0], startDate: '2026-11-10', exercises: [], foods: [{ key: 'com trang', foodId: 'f1' }], confirmations: [] };

    api.previewImport('s1', file, null).subscribe();
    const first = http.expectOne({ method: 'POST', url: '/api/admin/students/s1/phase-imports/preview' });
    expect((first.request.body as FormData).get('file')).toBeInstanceOf(File);
    expect(((first.request.body as FormData).get('file') as File).name).toBe('giao-an.html');
    expect((first.request.body as FormData).has('decisions')).toBe(false);

    api.previewImport('s1', file, decisions).subscribe();
    const second = http.expectOne({ method: 'POST', url: '/api/admin/students/s1/phase-imports/preview' });
    expect(JSON.parse((second.request.body as FormData).get('decisions') as string)).toEqual(decisions);

    api.createImport('s1', file, decisions).subscribe();
    const created = http.expectOne({ method: 'POST', url: '/api/admin/students/s1/phase-imports' });
    expect(JSON.parse((created.request.body as FormData).get('decisions') as string)).toEqual(decisions);
    http.verify();
  });
```

- [ ] **Step 2: Chạy test, xác nhận đỏ**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/plans.api.spec.ts"`
Expected: FAIL — `api.previewImport is not a function` (TS: `Property 'previewImport' does not exist on type 'PlansApi'`).

- [ ] **Step 3: Thêm model vào cuối `frontend/projects/admin/src/app/plans/plan.models.ts`**

```ts

/**
 * F15 — import giáo án Claude (@ADR-f15-import-giao-an-claude-001 @ADR-f15-import-giao-an-claude-004): quyết định gửi kèm file ở mỗi lần
 * xem trước / tạo. `phases` null = mọi phase (@BR-f15-import-giao-an-claude-006); id null ở ánh xạ = bỏ mọi dòng tên đó; value null = để trống.
 */
export interface PlanImportDecisions {
  phases: number[] | null;
  startDate: string | null;
  exercises: { key: string; exerciseId: string | null }[];
  foods: { key: string; foodId: string | null }[];
  confirmations: { id: string; value: string | null }[];
}

export type ImportIssueKind = 'sets' | 'reps' | 'rir' | 'rest' | 'quantity' | 'type' | 'target' | 'group' | 'note';
export type ImportUnmatchedReason = 'missing' | 'hidden' | 'ambiguous' | 'equipment';

export interface ImportExerciseRow {
  id: string;
  fileName: string | null;
  equipment: string | null;
  exerciseId: string | null;
  libraryName: string | null;
  sets: number | null;
  reps: string | null;
  rir: string | null;
  restSeconds: number | null;
  note: string | null;
}

export interface ImportSessionRow {
  id: string;
  name: string | null;
  weekday: number | null;
  type: string | null;
  muscleGroups: string | null;
  exercises: ImportExerciseRow[];
}

export interface ImportMealItemRow {
  id: string;
  fileName: string | null;
  fileQuantity: string | null;
  foodId: string | null;
  libraryName: string | null;
  unit: FoodUnitCode | null;
  quantity: number | null;
}

export interface ImportMealRow {
  name: string | null;
  startTime: string | null;
  endTime: string | null;
  items: ImportMealItemRow[];
}

export interface ImportSupplementRow {
  id: string;
  name: string | null;
  dose: string | null;
  group: SupplementGroupCode | null;
}

/** Một phase trong file; phase chưa chọn có startDate/endDate null. */
export interface ImportPhase {
  index: number;
  name: string | null;
  weeks: number | null;
  sessionsPerWeek: number | null;
  goal: string | null;
  scheduleNote: string | null;
  startDate: string | null;
  endDate: string | null;
  selected: boolean;
  sessions: ImportSessionRow[];
  meals: ImportMealRow[];
  supplements: ImportSupplementRow[];
  targets: { steps: string | null; water: string | null; salt: string | null };
}

/** Tên trong file chưa khớp thư viện (gộp theo khoá). */
export interface ImportUnmatched {
  key: string;
  kind: 'exercise' | 'food';
  fileName: string;
  equipment: string | null;
  reason: ImportUnmatchedReason;
  usages: number;
}

/** Giá trị cần coach xác nhận; `options` null = ô nhập; `unit` = đơn vị thư viện của lượng. */
export interface ImportIssue {
  id: string;
  phase: number;
  where: string;
  kind: ImportIssueKind;
  fileValue: string | null;
  suggestion: string | null;
  options: string[] | null;
  unit: FoodUnitCode | null;
  confirmed: boolean;
}

export interface ImportViolation {
  phase: number;
  field: string;
  code: string;
  message: string;
}

/** POST /api/admin/students/{id}/phase-imports/preview. */
export interface PlanImportPreview {
  fileStartDate: string | null;
  suggestedStartDate: string | null;
  phases: ImportPhase[];
  unmatched: ImportUnmatched[];
  issues: ImportIssue[];
  violations: ImportViolation[];
}

/** POST /api/admin/students/{id}/phase-imports → 201. */
export interface PlanImportCreated {
  phaseIds: string[];
}

/** Lý do tên chưa khớp (*suy ra* — prototype không có màn import). */
export const IMPORT_REASON_LABEL: Record<ImportUnmatchedReason, string> = {
  missing: 'Không có trong thư viện',
  hidden: 'Đang ẩn trong thư viện',
  ambiguous: 'Trùng nhiều mục',
  equipment: 'Thư viện chỉ có dụng cụ khác',
};

export const IMPORT_ISSUE_LABEL: Record<ImportIssueKind, string> = {
  sets: 'Sets',
  reps: 'Reps',
  rir: 'RIR',
  rest: 'Nghỉ',
  quantity: 'Lượng',
  type: 'Kiểu buổi',
  target: 'Chỉ tiêu',
  group: 'Nhóm bổ sung',
  note: 'Ghi chú bài',
};
```

- [ ] **Step 4: Thêm hai hàm vào `frontend/projects/admin/src/app/plans/plans.api.ts`**

(a) Trong khối import từ `'./plan.models'`, thay dòng:

```ts
  CancelVersionBody, ClonePhaseBody, CreatePhaseBody, EndPhaseBody, EndPhaseResult, PhaseDetail, PhaseExerciseDefaults, PhaseListItem, PhaseSearchItem, PhaseVersionBody, PhaseVersionItem, PhaseVersionDetail, PublishBody, PublishCheck, SavePhaseBody, UnschedulePhaseBody,
```

bằng:

```ts
  CancelVersionBody, ClonePhaseBody, CreatePhaseBody, EndPhaseBody, EndPhaseResult, PhaseDetail, PhaseExerciseDefaults, PhaseListItem, PhaseSearchItem, PhaseVersionBody, PhaseVersionItem, PhaseVersionDetail, PlanImportCreated, PlanImportDecisions, PlanImportPreview, PublishBody, PublishCheck, SavePhaseBody, UnschedulePhaseBody,
```

(b) Ngay sau method `clonePhase(...) { … }`, thêm:

```ts

  /** @ADR-f15-import-giao-an-claude-001: xem trước — mỗi lần gửi lại file (+ quyết định nếu có); server không lưu bản tạm. */
  previewImport(studentId: string, file: File, decisions: PlanImportDecisions | null): Observable<PlanImportPreview> {
    return this.http.post<PlanImportPreview>(this.url(`/students/${studentId}/phase-imports/preview`), importBody(file, decisions));
  }

  /** @ADR-f15-import-giao-an-claude-002: 201 = các phase nháp vừa tạo (tất cả hoặc không). */
  createImport(studentId: string, file: File, decisions: PlanImportDecisions): Observable<PlanImportCreated> {
    return this.http.post<PlanImportCreated>(this.url(`/students/${studentId}/phase-imports`), importBody(file, decisions));
  }
```

(c) Ở cuối file `plans.api.ts` (sau dấu `}` đóng class `PlansApi`), thêm:

```ts

/** Multipart: "file" + "decisions" (JSON, chỉ khi có). */
function importBody(file: File, decisions: PlanImportDecisions | null): FormData {
  const body = new FormData();
  body.append('file', file, file.name);
  if (decisions) body.append('decisions', JSON.stringify(decisions));
  return body;
}
```

- [ ] **Step 5: Chạy test, xác nhận xanh**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/plans.api.spec.ts"`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add frontend/projects/admin/src/app/plans/plan.models.ts frontend/projects/admin/src/app/plans/plans.api.ts \
  frontend/projects/admin/src/app/plans/plans.api.spec.ts
git commit -m "$(cat <<'EOF'
feat(admin-web): F15 T10 model và API import giáo án Claude

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 11: [UI] Import giáo án Claude — trang `/hoc-vien/:id/giao-an/import` + nút ở danh sách phase

Màn hình (tech-design §3 "Thiết kế giao diện (UI)"): **Import giáo án Claude** (`/hoc-vien/:id/giao-an/import`, mới) và **Danh sách phase** (`/hoc-vien/:id/giao-an`, đã có — thêm nút phụ "Import file Claude"). Prototype không có màn này → bố cục *(suy ra)*, dùng token CLAUDE.md và pattern thẻ import F02 (`students/import-card.component.ts`) + danh sách phase.

**Files:**
- Create: `frontend/projects/admin/src/app/plans/phase-import.component.ts`
- Create: `frontend/projects/admin/src/app/plans/phase-import.component.html`
- Create: `frontend/projects/admin/src/app/plans/phase-import.component.scss`
- Test: `frontend/projects/admin/src/app/plans/phase-import.component.spec.ts`
- Modify: `frontend/projects/admin/src/app/plans/phase-list.component.ts` (nút + câu báo chuyển sang)
- Test: `frontend/projects/admin/src/app/plans/phase-list.component.spec.ts`
- Modify: `frontend/projects/admin/src/app/app.routes.ts`

**Interfaces:**
- Consumes: Task 10 `PlansApi.previewImport/createImport`, model `PlanImportPreview`, `ImportIssue`, `ImportPhase`, `ImportUnmatched`, `PlanImportDecisions`, `IMPORT_REASON_LABEL`, `IMPORT_ISSUE_LABEL`; `SUPPLEMENT_GROUPS`, `formatDateRange` (plan.models); `ExercisesApi.list()`, `FoodsApi.list()`, `unitLabel` (foods/food.models); `StudentsApi.get`.
- Produces: `PhaseImportComponent` (input `id`), hằng `PLAN_IMPORT_HINT`, `PLAN_IMPORT_TOO_LARGE`, `PLAN_IMPORT_FAILED`, `PLAN_IMPORT_CREATE_FAILED`; route `hoc-vien/:id/giao-an/import`; nhãn/aria dùng ở e2e: link "Import file Claude", heading cấp 1 "Import giáo án Claude", label "Chọn file .html", checkbox mỗi phase có tên = tên phase, ô ngày label "Ngày bắt đầu phase đầu"; điều hướng thành công `['/hoc-vien', id, 'giao-an']` với `state.notice = 'Đã tạo N phase nháp'`.

**Owns:** `@ADR-f15-import-giao-an-claude-009`

- [ ] **Step 1: Viết test đỏ `frontend/projects/admin/src/app/plans/phase-import.component.spec.ts`**

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PhaseImportComponent } from './phase-import.component';
import { ImportIssue, ImportPhase, PlanImportPreview } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const PREVIEW = '/api/admin/students/s1/phase-imports/preview';
const CREATE = '/api/admin/students/s1/phase-imports';

function phase(index: number, name: string, startDate: string | null, endDate: string | null, selected = true): ImportPhase {
  return {
    index, name, weeks: 4, sessionsPerWeek: 5, goal: null, scheduleNote: null, startDate, endDate, selected,
    sessions: [], meals: [], supplements: [], targets: { steps: null, water: null, salt: null },
  };
}

const clean: PlanImportPreview = {
  fileStartDate: '2026-11-10',
  suggestedStartDate: '2026-11-10',
  phases: [phase(0, 'Phase 2: Accumulation 2', '2026-11-10', '2026-12-07'), phase(1, 'Phase 3: Intensification 1', '2026-12-08', '2027-01-04')],
  unmatched: [],
  issues: [],
  violations: [],
};

const repsIssue: ImportIssue = {
  id: 'p0.s1.e0.reps', phase: 0, where: 'Phase 2: Accumulation 2 · Push · A. Incline Chest Press', kind: 'reps', fileValue: '4–6',
  suggestion: '5-6', options: ['5-6', '6-8', '8-10'], unit: null, confirmed: false,
};

describe('PhaseImportComponent', () => {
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
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(PhaseImportComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân', coachingStatus: 'Active' });
    http.expectOne('/api/admin/exercises').flush([{ id: 'e1', name: 'Incline Chest Press', muscleGroup: 'Ngực', equipment: 'Machine', hasVideo: false, isHidden: false }]);
    http.expectOne('/api/admin/foods').flush([{ id: 'f1', name: 'Ức gà (cân sống)', group: 'Protein', unit: 'Gram', kcal: null, carb: null, fat: null, protein: null, isHidden: false }]);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    /** Chọn file → trả request xem trước đầu tiên (chưa flush). */
    const pickFile = (): TestRequest => {
      const input = el.querySelector('#import-plan-file') as HTMLInputElement;
      Object.defineProperty(input, 'files', { value: [new File(['<html></html>'], 'giao-an.html', { type: 'text/html' })] });
      input.dispatchEvent(new Event('change'));
      return http.expectOne({ method: 'POST', url: PREVIEW });
    };
    const button = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const decisionsOf = (req: TestRequest) => JSON.parse((req.request.body as FormData).get('decisions') as string);
    return { fixture, http, el, render, pickFile, button, decisionsOf, navigate };
  }

  // @BR-f15-import-giao-an-claude-006 @BR-f15-import-giao-an-claude-008 @ADR-f15-import-giao-an-claude-009: mọi phase chọn sẵn, gợi ý ngày file
  it('selects every phase of the file and suggests the file start date', async () => {
    const { el, render, pickFile, button } = await setup();

    const first = pickFile();
    expect((first.request.body as FormData).has('decisions')).toBe(false);
    first.flush(clean);
    await render();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Import giáo án Claude');
    const boxes = [...el.querySelectorAll('.phases input[type="checkbox"]')] as HTMLInputElement[];
    expect(boxes.map((b) => b.checked)).toEqual([true, true]);
    expect((el.querySelector('#import-start') as HTMLInputElement).value).toBe('2026-11-10');
    expect(el.querySelectorAll('.phases .meta')[1].textContent?.trim()).toBe('4 tuần · 5 buổi/tuần · 08/12–04/01');
    expect(button('Tạo 2 phase nháp')?.disabled).toBe(false);
  });

  // @BR-f15-import-giao-an-claude-009: đổi ngày → server tính lại ngày các phase
  it('asks the server again with the new start date', async () => {
    const { el, http, render, pickFile, decisionsOf } = await setup();
    pickFile().flush(clean);
    await render();

    const date = el.querySelector('#import-start') as HTMLInputElement;
    date.value = '2027-01-04';
    date.dispatchEvent(new Event('change'));
    const again = http.expectOne({ method: 'POST', url: PREVIEW });

    expect(decisionsOf(again)).toEqual({ phases: [0, 1], startDate: '2027-01-04', exercises: [], foods: [], confirmations: [] });
    again.flush(clean);
  });

  // @BR-f15-import-giao-an-claude-014 @BR-f15-import-giao-an-claude-017 @BR-f15-import-giao-an-claude-029: còn tên chưa khớp / giá trị
  // chưa xác nhận thì không tạo được; xử lý xong → gửi quyết định, tạo, về danh sách phase kèm câu báo
  it('keeps "Tạo" disabled until names are handled and values confirmed, then creates and goes back', async () => {
    const { el, http, render, pickFile, button, decisionsOf, navigate } = await setup();
    pickFile().flush({
      ...clean,
      unmatched: [{ key: 'uc ga da nau chin', kind: 'food', fileName: 'Ức gà đã nấu chín', equipment: null, reason: 'missing', usages: 2 }],
      issues: [repsIssue],
    });
    await render();

    expect(button('Tạo 2 phase nháp')?.disabled).toBe(true);
    expect(el.querySelector('.remaining')?.textContent?.trim()).toBe('Còn 1 tên chưa khớp, 1 giá trị chưa xác nhận.');

    const pick = el.querySelector('select[aria-label="Mục thư viện cho Ức gà đã nấu chín"]') as HTMLSelectElement;
    pick.value = 'f1';
    pick.dispatchEvent(new Event('change'));
    const mapped = http.expectOne({ method: 'POST', url: PREVIEW });
    expect(decisionsOf(mapped).foods).toEqual([{ key: 'uc ga da nau chin', foodId: 'f1' }]);
    mapped.flush({ ...clean, issues: [repsIssue] });
    await render();

    expect(el.querySelector('select[aria-label="Mục thư viện cho Ức gà đã nấu chín"]')).not.toBeNull();
    (el.querySelector('.issue input[type="checkbox"]') as HTMLInputElement).click();
    await render();
    expect(button('Tạo 2 phase nháp')?.disabled).toBe(false);

    button('Tạo 2 phase nháp')!.click();
    const created = http.expectOne({ method: 'POST', url: CREATE });
    expect(decisionsOf(created)).toEqual({
      phases: [0, 1], startDate: '2026-11-10', exercises: [], foods: [{ key: 'uc ga da nau chin', foodId: 'f1' }],
      confirmations: [{ id: 'p0.s1.e0.reps', value: '5-6' }],
    });
    created.flush({ phaseIds: ['n1', 'n2'] }, { status: 201, statusText: 'Created' });
    await render();

    expect(navigate).toHaveBeenCalledWith(['/hoc-vien', 's1', 'giao-an'], { state: { notice: 'Đã tạo 2 phase nháp' } });
  });

  // @BR-f15-import-giao-an-claude-030: lúc tạo bị từ chối vì mục thư viện đã ẩn → liệt kê đủ mọi mục
  it('lists every library item that is no longer available when creating is rejected', async () => {
    const { el, http, render, pickFile, button } = await setup();
    pickFile().flush(clean);
    await render();

    button('Tạo 2 phase nháp')!.click();
    http.expectOne({ method: 'POST', url: CREATE }).flush({
      code: 'planimport.library_changed', title: 'Có bài tập hoặc thực phẩm không còn trong thư viện.',
      items: [{ kind: 'exercise', name: 'Rack Pull' }, { kind: 'food', name: 'Cơm trắng' }],
    }, { status: 400, statusText: 'Bad Request' });
    await render();

    const alert = el.querySelector('.create-error') as HTMLElement;
    expect(alert.getAttribute('role')).toBe('alert');
    expect(alert.querySelector('p')?.textContent?.trim()).toBe('Có bài tập hoặc thực phẩm không còn trong thư viện.');
    expect([...alert.querySelectorAll('li')].map((li) => li.textContent?.trim())).toEqual([
      '"Rack Pull" không còn trong thư viện.', '"Cơm trắng" không còn trong thư viện.',
    ]);
  });

  // @BR-f15-import-giao-an-claude-001 NFR-f15-import-giao-an-claude-001: lý do từ chối file hiện như chữ thường
  it('shows why the file is rejected', async () => {
    const { el, render, pickFile } = await setup();

    pickFile().flush({ code: 'planimport.file_invalid', title: 'Không phải file giáo án Claude.' }, { status: 400, statusText: 'Bad Request' });
    await render();

    expect(el.querySelector('.file-error')?.textContent?.trim()).toBe('Không phải file giáo án Claude.');
    expect(el.querySelector('.phases')).toBeNull();
  });
});
```

- [ ] **Step 2: Thêm test đỏ cho danh sách phase — trong `frontend/projects/admin/src/app/plans/phase-list.component.spec.ts`**

Thêm các test sau vào trong `describe('PhaseListComponent', …)`, ngay trước dấu `});` cuối cùng của file:

```ts
  // @ADR-f15-import-giao-an-claude-009: nút thứ ba "Import file Claude" mở trang import
  it('links "Import file Claude" to the import page', async () => {
    const { el } = await setup();

    const link = [...el.querySelectorAll('a')].find((a) => a.textContent?.trim() === 'Import file Claude');
    expect(link?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/import');
  });

  // @BR-f15-import-giao-an-claude-005: học viên đã kết thúc coaching → không có nút import (như hai nút kia)
  it('hides "Import file Claude" when the student has ended coaching', async () => {
    const { el } = await setup([draft], 'Ended');

    expect([...el.querySelectorAll('a')].some((a) => a.textContent?.trim() === 'Import file Claude')).toBe(false);
  });

  // @BR-f15-import-giao-an-claude-007: câu báo do trang import chuyển sang, F5 không hiện lại
  it('shows the notice handed over by the import page once', async () => {
    history.replaceState({ notice: 'Đã tạo 2 phase nháp' }, '');

    const { el } = await setup();

    expect(el.querySelector('.msg.ok')?.textContent?.trim()).toBe('Đã tạo 2 phase nháp');
    expect((history.state as { notice?: unknown } | null)?.notice).toBeUndefined();
  });
```

- [ ] **Step 3: Chạy test, xác nhận đỏ**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-import.component.spec.ts" --include="**/plans/phase-list.component.spec.ts"`
Expected: FAIL — `Cannot find module './phase-import.component'` và 3 test mới của phase-list fail (không thấy link / câu báo).

- [ ] **Step 4: Tạo `frontend/projects/admin/src/app/plans/phase-import.component.ts`**

```ts
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ExerciseListItem } from '../exercises/exercise.models';
import { ExercisesApi } from '../exercises/exercises.api';
import { FoodListItem, unitLabel } from '../foods/food.models';
import { FoodsApi } from '../foods/foods.api';
import { StudentDetail } from '../students/student.models';
import { StudentsApi } from '../students/students.api';
import {
  IMPORT_ISSUE_LABEL, IMPORT_REASON_LABEL, ImportIssue, ImportPhase, ImportUnmatched, PlanImportDecisions, PlanImportPreview, SUPPLEMENT_GROUPS,
  formatDateRange,
} from './plan.models';
import { PlansApi } from './plans.api';

export const PLAN_IMPORT_HINT =
  'Chọn trang HTML giáo án do Claude tạo (tối đa 5 MB). Mỗi phase được chọn thành một phase nháp; bài tập và thực phẩm lấy từ thư viện của bạn.';
/** 413 của Kestrel/nginx không có ProblemDetails → cùng câu với `planimport.file_too_large` (@BR-f15-import-giao-an-claude-002). */
export const PLAN_IMPORT_TOO_LARGE = 'File vượt giới hạn 5 MB.';
export const PLAN_IMPORT_FAILED = 'Không đọc được file. Vui lòng thử lại.';
export const PLAN_IMPORT_CREATE_FAILED = 'Không tạo được phase. Vui lòng thử lại.';

/** Giá trị "Bỏ" của ô chọn mục thư viện (@BR-f15-import-giao-an-claude-014). */
const DROP = 'drop';

interface IssueGroup {
  phase: number;
  name: string;
  issues: ImportIssue[];
}

interface CreateError {
  title: string;
  lines: string[];
}

/**
 * @ADR-f15-import-giao-an-claude-009: màn "Import giáo án Claude" (`/hoc-vien/:id/giao-an/import`, *suy ra* — prototype không có màn import).
 * File giữ trong bộ nhớ trình duyệt; mỗi lần đổi phase / ngày / ánh xạ thì gửi lại file + quyết định để server tính lại
 * (@ADR-f15-import-giao-an-claude-001). NFR-f15-import-giao-an-claude-001: mọi chữ lấy từ file hiển thị qua binding Angular, không innerHTML.
 */
@Component({
  selector: 'app-phase-import',
  imports: [RouterLink],
  templateUrl: './phase-import.component.html',
  styleUrl: './phase-import.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseImportComponent implements OnInit {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();

  private readonly api = inject(PlansApi);
  private readonly studentsApi = inject(StudentsApi);
  private readonly exercisesApi = inject(ExercisesApi);
  private readonly foodsApi = inject(FoodsApi);
  private readonly router = inject(Router);

  protected readonly hint = PLAN_IMPORT_HINT;
  protected readonly reasonLabel = IMPORT_REASON_LABEL;
  protected readonly issueLabel = IMPORT_ISSUE_LABEL;
  protected readonly student = signal<StudentDetail | null>(null);
  protected readonly exerciseOptions = signal<ExerciseListItem[]>([]);
  protected readonly foodOptions = signal<FoodListItem[]>([]);
  protected readonly file = signal<File | null>(null);
  protected readonly preview = signal<PlanImportPreview | null>(null);
  protected readonly busy = signal(false);
  protected readonly fileError = signal<string | null>(null);
  protected readonly createError = signal<CreateError | null>(null);
  protected readonly selected = signal<number[]>([]);
  protected readonly startDate = signal('');
  /** Tên chưa khớp đã gặp ở các lần xem trước — tên đã chọn mục / bỏ không còn trong bản xem trước mới nhưng vẫn hiện để đổi. */
  protected readonly names = signal<ImportUnmatched[]>([]);
  /** khoá tên → id mục thư viện; null = bỏ; vắng = chưa xử lý. */
  protected readonly choices = signal<Record<string, string | null>>({});
  /** id vấn đề → giá trị coach sửa (vắng = dùng gợi ý). */
  protected readonly values = signal<Record<string, string | null>>({});
  protected readonly confirmed = signal<ReadonlySet<string>>(new Set<string>());

  protected readonly unmatchedLeft = computed(() => (this.preview()?.unmatched ?? []).filter((u) => !(u.key in this.choices())).length);
  protected readonly issuesLeft = computed(() => (this.preview()?.issues ?? []).filter((i) => !this.confirmed().has(i.id)).length);
  protected readonly violationCount = computed(() => this.preview()?.violations.length ?? 0);
  // @BR-f15-import-giao-an-claude-029: chỉ tạo được khi không còn tên chưa khớp, giá trị chưa xác nhận, vi phạm
  protected readonly canCreate = computed(() => !this.busy() && !!this.preview() && this.selected().length > 0 && !!this.startDate()
    && this.unmatchedLeft() === 0 && this.issuesLeft() === 0 && this.violationCount() === 0);
  protected readonly remainingText = computed(() => {
    const parts = [
      this.unmatchedLeft() ? `${this.unmatchedLeft()} tên chưa khớp` : '',
      this.issuesLeft() ? `${this.issuesLeft()} giá trị chưa xác nhận` : '',
      this.violationCount() ? `${this.violationCount()} vi phạm` : '',
    ].filter((part) => part !== '');
    return parts.length ? `Còn ${parts.join(', ')}.` : null;
  });
  protected readonly issueGroups = computed<IssueGroup[]>(() => {
    const pv = this.preview();
    if (!pv) return [];
    return pv.phases
      .filter((p) => p.selected)
      .map((p) => ({ phase: p.index, name: p.name ?? `Phase ${p.index + 1}`, issues: pv.issues.filter((i) => i.phase === p.index) }))
      .filter((g) => g.issues.length > 0);
  });

  ngOnInit(): void {
    void this.loadStudent();
    void this.loadLibrary();
  }

  protected async pick(event: Event): Promise<void> {
    const file = (event.target as HTMLInputElement).files?.[0] ?? null;
    this.file.set(file);
    this.preview.set(null);
    this.fileError.set(null);
    this.createError.set(null);
    this.names.set([]);
    this.choices.set({});
    this.values.set({});
    this.confirmed.set(new Set<string>());
    this.selected.set([]);
    this.startDate.set('');
    if (file) await this.refresh(true);
  }

  // @BR-f15-import-giao-an-claude-006
  protected togglePhase(index: number, checked: boolean): void {
    const rest = this.selected().filter((i) => i !== index);
    this.selected.set(checked ? [...rest, index].sort((a, b) => a - b) : rest);
    void this.refresh(false);
  }

  // @BR-f15-import-giao-an-claude-008 @BR-f15-import-giao-an-claude-009: ngày các phase sau do server tính lại
  protected changeStart(value: string): void {
    this.startDate.set(value);
    void this.refresh(false);
  }

  // @BR-f15-import-giao-an-claude-014: mục chọn áp cho mọi chỗ dùng tên đó; "Bỏ" = bỏ mọi dòng tên đó
  protected choose(name: ImportUnmatched, value: string): void {
    const next = { ...this.choices() };
    if (value === '') delete next[name.key];
    else next[name.key] = value === DROP ? null : value;
    this.choices.set(next);
    void this.refresh(false);
  }

  protected choiceValue(name: ImportUnmatched): string {
    const current = this.choices();
    if (!(name.key in current)) return '';
    return current[name.key] ?? DROP;
  }

  protected valueOf(issue: ImportIssue): string | null {
    const current = this.values();
    return issue.id in current ? current[issue.id] : issue.suggestion;
  }

  protected setValue(issue: ImportIssue, raw: string): void {
    const value = raw.trim();
    this.values.set({ ...this.values(), [issue.id]: value === '' ? null : value });
  }

  protected isConfirmed(issue: ImportIssue): boolean {
    return this.confirmed().has(issue.id);
  }

  // @BR-f15-import-giao-an-claude-017 @BR-f15-import-giao-an-claude-019 @BR-f15-import-giao-an-claude-021: coach xác nhận từng giá trị
  protected confirm(issue: ImportIssue, checked: boolean): void {
    const next = new Set(this.confirmed());
    if (checked) next.add(issue.id);
    else next.delete(issue.id);
    this.confirmed.set(next);
  }

  protected controlOf(issue: ImportIssue): 'select' | 'number' | 'textarea' | 'text' {
    if (issue.kind === 'quantity') return 'number';
    if (issue.kind === 'note') return 'textarea';
    return issue.options ? 'select' : 'text';
  }

  protected optionLabel(issue: ImportIssue, option: string): string {
    if (issue.kind === 'group') return SUPPLEMENT_GROUPS.find((g) => g.code === option)?.label ?? option;
    if (issue.kind === 'rest') return `${option} giây`;
    return option.replace('-', '–');
  }

  protected emptyLabel(issue: ImportIssue): string {
    return issue.kind === 'type' ? 'Không có kiểu' : '— Chọn —';
  }

  protected unitText(issue: ImportIssue): string {
    return issue.unit ? unitLabel(issue.unit) : '';
  }

  protected phaseMeta(p: ImportPhase): string {
    const base = `${p.weeks ?? '—'} tuần · ${p.sessionsPerWeek ?? '—'} buổi/tuần`;
    return p.startDate && p.endDate ? `${base} · ${formatDateRange(p.startDate, p.endDate)}` : base;
  }

  protected phaseName(index: number): string {
    return this.preview()?.phases.find((p) => p.index === index)?.name ?? `Phase ${index + 1}`;
  }

  protected decisions(): PlanImportDecisions {
    const choices = this.choices();
    const decided = this.names().filter((n) => n.key in choices);
    return {
      phases: this.selected(),
      startDate: this.startDate() || null,
      exercises: decided.filter((n) => n.kind === 'exercise').map((n) => ({ key: n.key, exerciseId: choices[n.key] })),
      foods: decided.filter((n) => n.kind === 'food').map((n) => ({ key: n.key, foodId: choices[n.key] })),
      confirmations: (this.preview()?.issues ?? [])
        .filter((i) => this.confirmed().has(i.id))
        .map((i) => ({ id: i.id, value: this.valueOf(i) })),
    };
  }

  // @BR-f15-import-giao-an-claude-007: tạo xong về danh sách phase, câu báo "Đã tạo N phase nháp"
  protected async create(): Promise<void> {
    const file = this.file();
    if (!file || !this.canCreate()) return;
    this.busy.set(true);
    this.createError.set(null);
    try {
      const created = await firstValueFrom(this.api.createImport(this.id(), file, this.decisions()));
      await this.router.navigate(['/hoc-vien', this.id(), 'giao-an'], { state: { notice: `Đã tạo ${created.phaseIds.length} phase nháp` } });
    } catch (error) {
      this.createError.set(createErrorOf(error));
    } finally {
      this.busy.set(false);
    }
  }

  private async refresh(first: boolean): Promise<void> {
    const file = this.file();
    if (!file) return;
    this.busy.set(true);
    this.createError.set(null);
    try {
      const preview = await firstValueFrom(this.api.previewImport(this.id(), file, first ? null : this.decisions()));
      this.preview.set(preview);
      this.selected.set(preview.phases.filter((p) => p.selected).map((p) => p.index));
      if (first) this.startDate.set(preview.suggestedStartDate ?? '');
      const known = new Map(this.names().map((n) => [n.key, n] as const));
      for (const name of preview.unmatched) known.set(name.key, name);
      this.names.set([...known.values()]);
      this.fileError.set(null);
    } catch (error) {
      if (first) this.preview.set(null);
      this.fileError.set(fileErrorOf(error));
    } finally {
      this.busy.set(false);
    }
  }

  private async loadStudent(): Promise<void> {
    try {
      this.student.set(await firstValueFrom(this.studentsApi.get(this.id())));
    } catch {
      // Không có tên vẫn dùng được màn; server vẫn chặn học viên Đã kết thúc (409 phase.student_ended).
    }
  }

  /** Mục đang hiện của thư viện (@BR-f15-import-giao-an-claude-014: chỉ chọn được mục đang hiện). */
  private async loadLibrary(): Promise<void> {
    try {
      const [exercises, foods] = await Promise.all([firstValueFrom(this.exercisesApi.list()), firstValueFrom(this.foodsApi.list())]);
      this.exerciseOptions.set(exercises);
      this.foodOptions.set(foods);
    } catch {
      // Thiếu danh sách thì chỉ chọn được "Bỏ"; tải lại trang để thử lại.
    }
  }
}

/** Lỗi đọc file (@BR-f15-import-giao-an-claude-001/002/003): `title` của ProblemDetails; 413 không có body JSON. */
function fileErrorOf(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 413) return PLAN_IMPORT_TOO_LARGE;
    if (typeof error.error?.title === 'string') return error.error.title;
  }
  return PLAN_IMPORT_FAILED;
}

/** Lỗi lúc tạo — liệt kê đủ (@BR-f15-import-giao-an-claude-029/030/031). */
function createErrorOf(error: unknown): CreateError {
  if (!(error instanceof HttpErrorResponse)) return { title: PLAN_IMPORT_CREATE_FAILED, lines: [] };
  const body = error.error ?? {};
  const title = typeof body.title === 'string' ? body.title : PLAN_IMPORT_CREATE_FAILED;
  switch (body.code) {
    case 'planimport.library_changed':
      return { title, lines: (body.items ?? []).map((item: { name: string }) => `"${item.name}" không còn trong thư viện.`) };
    case 'planimport.invalid_content':
      return { title, lines: (body.violations ?? []).map((v: { message: string }) => v.message) };
    case 'planimport.unresolved':
      return { title, lines: [`Còn ${(body.unmatched ?? []).length} tên chưa khớp, ${(body.pending ?? []).length} giá trị chưa xác nhận.`] };
    default:
      return { title, lines: [] };
  }
}
```

- [ ] **Step 5: Tạo `frontend/projects/admin/src/app/plans/phase-import.component.html`**

```html
<nav aria-label="Đường dẫn" class="crumbs">
  <a [routerLink]="['/hoc-vien', id()]">{{ student()?.fullName ?? 'Học viên' }}</a><span aria-hidden="true">/</span>
  <a [routerLink]="['/hoc-vien', id(), 'giao-an']">Giáo án</a><span aria-hidden="true">/</span>
  <span class="here">Import file Claude</span>
</nav>

<header class="head">
  <h1>Import giáo án Claude</h1>
  <p class="lead">{{ hint }}</p>
</header>

<section class="card" aria-labelledby="h-file">
  <h2 id="h-file">File giáo án</h2>
  <div class="row">
    <input id="import-plan-file" class="sr-only" type="file" accept=".html,.htm,text/html" (change)="pick($event)" />
    <label class="choose" for="import-plan-file">Chọn file .html</label>
    <span class="file">{{ file()?.name ?? 'Chưa chọn file' }}</span>
    @if (busy()) {
      <span class="file" role="status">Đang đọc file…</span>
    }
  </div>
  @if (fileError(); as e) {
    <p class="msg file-error" role="alert">{{ e }}</p>
  }
</section>

@if (preview(); as pv) {
  <section class="card" aria-labelledby="h-phases">
    <h2 id="h-phases">Phase trong file</h2>
    <ul class="phases">
      @for (p of pv.phases; track p.index) {
        <li>
          <label class="check">
            <input type="checkbox" [checked]="p.selected" (change)="togglePhase(p.index, $any($event.target).checked)" />
            <span>{{ p.name }}</span>
          </label>
          <span class="meta num">{{ phaseMeta(p) }}</span>
        </li>
      }
    </ul>
    <div class="field">
      <label for="import-start">Ngày bắt đầu phase đầu</label>
      <input id="import-start" class="ctl" type="date" [value]="startDate()" (change)="changeStart($any($event.target).value)" />
    </div>
  </section>

  @if (names().length > 0) {
    <section class="card" aria-labelledby="h-unmatched">
      <h2 id="h-unmatched">Chưa khớp thư viện</h2>
      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th scope="col" class="first">Tên trong file</th>
              <th scope="col">Dụng cụ</th>
              <th scope="col">Lý do</th>
              <th scope="col">Số chỗ dùng</th>
              <th scope="col" class="last">Mục thư viện</th>
            </tr>
          </thead>
          <tbody>
            @for (u of names(); track u.key) {
              <tr>
                <td class="first">{{ u.fileName }}</td>
                <td>{{ u.equipment ?? '—' }}</td>
                <td>{{ reasonLabel[u.reason] }}</td>
                <td class="num">{{ u.usages }}</td>
                <td class="last">
                  <select class="ctl" [attr.aria-label]="'Mục thư viện cho ' + u.fileName" (change)="choose(u, $any($event.target).value)">
                    <option value="" [selected]="choiceValue(u) === ''">— Chọn —</option>
                    <option value="drop" [selected]="choiceValue(u) === 'drop'">Bỏ</option>
                    @if (u.kind === 'exercise') {
                      @for (e of exerciseOptions(); track e.id) {
                        <option [value]="e.id" [selected]="choiceValue(u) === e.id">{{ e.name }} · {{ e.equipment }}</option>
                      }
                    } @else {
                      @for (f of foodOptions(); track f.id) {
                        <option [value]="f.id" [selected]="choiceValue(u) === f.id">{{ f.name }}</option>
                      }
                    }
                  </select>
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  }

  @if (issueGroups().length > 0) {
    <section class="card" aria-labelledby="h-issues">
      <h2 id="h-issues">Cần xác nhận</h2>
      @for (group of issueGroups(); track group.phase) {
        <h3>{{ group.name }}</h3>
        <ul class="issues">
          @for (i of group.issues; track i.id) {
            <li class="issue">
              <div class="where">{{ i.where }} — {{ issueLabel[i.kind] }}: <span class="file-value">{{ i.fileValue || '(trống)' }}</span></div>
              <div class="row">
                @switch (controlOf(i)) {
                  @case ('select') {
                    <select class="ctl" [attr.aria-label]="issueLabel[i.kind] + ' — ' + i.where" (change)="setValue(i, $any($event.target).value)">
                      <option value="" [selected]="valueOf(i) === null">{{ emptyLabel(i) }}</option>
                      @for (o of i.options ?? []; track o) {
                        <option [value]="o" [selected]="valueOf(i) === o">{{ optionLabel(i, o) }}</option>
                      }
                    </select>
                  }
                  @case ('number') {
                    <input class="ctl qty num" type="number" min="0" [step]="i.unit === 'Gram' ? 1 : 0.5" [value]="valueOf(i) ?? ''"
                           [attr.aria-label]="issueLabel[i.kind] + ' — ' + i.where" (input)="setValue(i, $any($event.target).value)" />
                    <span class="unit">{{ unitText(i) }}</span>
                  }
                  @case ('textarea') {
                    <textarea class="ctl area" maxlength="500" [value]="valueOf(i) ?? ''" [attr.aria-label]="issueLabel[i.kind] + ' — ' + i.where"
                              (input)="setValue(i, $any($event.target).value)"></textarea>
                  }
                  @default {
                    <input class="ctl" type="text" placeholder="Để trống" [value]="valueOf(i) ?? ''"
                           [attr.aria-label]="issueLabel[i.kind] + ' — ' + i.where" (input)="setValue(i, $any($event.target).value)" />
                  }
                }
                <label class="check">
                  <input type="checkbox" [checked]="isConfirmed(i)" (change)="confirm(i, $any($event.target).checked)" />
                  <span>Đã xác nhận</span>
                </label>
              </div>
            </li>
          }
        </ul>
      }
    </section>
  }

  @if (pv.violations.length > 0) {
    <section class="card alert" aria-labelledby="h-violations">
      <h2 id="h-violations">Vi phạm</h2>
      <ul class="violations">
        @for (v of pv.violations; track $index) {
          <li>{{ phaseName(v.phase) }}: {{ v.message }}</li>
        }
      </ul>
    </section>
  }

  @if (createError(); as ce) {
    <div class="msg create-error" role="alert">
      <p>{{ ce.title }}</p>
      @if (ce.lines.length > 0) {
        <ul>
          @for (line of ce.lines; track $index) {
            <li>{{ line }}</li>
          }
        </ul>
      }
    </div>
  }

  <div class="actionbar">
    <button type="button" class="primary" [disabled]="!canCreate()" (click)="create()">Tạo {{ selected().length }} phase nháp</button>
    @if (remainingText(); as r) {
      <span class="remaining">{{ r }}</span>
    }
  </div>
}
```

- [ ] **Step 6: Tạo `frontend/projects/admin/src/app/plans/phase-import.component.scss`**

```scss
/* Màn import (*suy ra* — prototype không có): khung như AdSoanGiaoAn main, thẻ như "Import từ Excel" F02, chỉ dùng token. */
:host { display: flex; flex-direction: column; gap: 22px; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 44px) 48px; }
.crumbs { font-size: 14px; color: var(--muted); display: flex; gap: 8px; flex-wrap: wrap; }
.crumbs a { color: var(--muted); }
.crumbs .here { color: var(--ink); }
.head { display: flex; flex-direction: column; gap: 6px; }
h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 43px; line-height: 1.05; }
.lead { margin: 0; font-size: 14px; line-height: 1.5; color: var(--ink2); }
.card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column; gap: 12px; }
.card.alert { border-color: var(--alert); }
h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 22px; }
h3 { margin: 4px 0 0; font-size: 15px; font-weight: 600; }
.row { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; }
.choose { box-sizing: border-box; height: 44px; padding: 0 22px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
  color: var(--ink); font-weight: 600; font-size: 14px; display: inline-flex; align-items: center; cursor: pointer; }
.sr-only:focus-visible + .choose { outline: 2px solid var(--primary); outline-offset: 2px; }
.file { min-width: 0; font-size: 14px; color: var(--ink2); overflow-wrap: anywhere; }
.phases, .issues, .violations { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 10px; }
.phases li { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; }
.check { display: inline-flex; align-items: center; gap: 8px; font-size: 14px; font-weight: 600; cursor: pointer; }
.check input { width: 18px; height: 18px; margin: 0; accent-color: var(--primary); }
.meta { font-size: 13px; color: var(--muted); }
.num { font-variant-numeric: tabular-nums; }
.field { display: flex; flex-direction: column; gap: 6px; max-width: 260px; }
.field label { font-size: 14px; font-weight: 600; }
.ctl { height: 44px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 10px;
  font: inherit; font-size: 14px; box-sizing: border-box; }
.ctl::placeholder { color: var(--faint); }
.ctl.qty { width: 120px; }
textarea.ctl.area { height: auto; min-height: 88px; width: 100%; padding: 11px 12px; line-height: 1.5; resize: vertical; }
.table-wrap { overflow-x: auto; border: 1px solid var(--line); border-radius: 14px; background: var(--tableBg); }
table { width: 100%; min-width: 720px; border-collapse: collapse; font-size: 14px; }
thead tr { text-align: left; color: var(--muted); font-size: 13px; }
th { padding: 14px 12px; font-weight: 500; border-bottom: 1px solid var(--line); }
td { padding: 7px 12px; border-bottom: 1px solid var(--rowLine); vertical-align: middle; }
tbody tr:last-child td { border-bottom: 0; }
tbody tr:hover { background: var(--rowHover); }
th.first, td.first { padding-left: 18px; }
th.last, td.last { padding-right: 18px; }
td select.ctl { height: 40px; width: 100%; min-width: 220px; }
.issue { border-top: 1px solid var(--rowLine); padding-top: 10px; display: flex; flex-direction: column; gap: 8px; }
.where { font-size: 14px; line-height: 1.5; color: var(--ink2); }
.file-value { font-weight: 600; color: var(--ink); }
.unit { font-size: 14px; color: var(--muted); }
.violations li { font-size: 14px; font-weight: 600; color: var(--alert); }
.msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
.msg p { margin: 0; }
.msg ul { margin: 6px 0 0; padding-left: 18px; font-weight: 500; }
.actionbar { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; }
.primary { height: 44px; padding: 0 22px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary); font: inherit;
  font-weight: 600; font-size: 14px; cursor: pointer; }
.primary:disabled { opacity: .6; cursor: default; }
.remaining { font-size: 14px; color: var(--muted); }
.sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
@media (max-width: 879.98px) { h1 { font-size: 38px; } }
```

- [ ] **Step 7: Thêm route trong `frontend/projects/admin/src/app/app.routes.ts`**

Thay đoạn:

```ts
      {
        path: 'hoc-vien/:id/giao-an/:phaseId',
```

bằng:

```ts
      // F15: @ADR-f15-import-giao-an-claude-009 — trang import riêng, đặt TRƯỚC `:phaseId` để "import" không bị hiểu là id phase
      {
        path: 'hoc-vien/:id/giao-an/import',
        loadComponent: () => import('./plans/phase-import.component').then((m) => m.PhaseImportComponent),
        title: 'Import giáo án Claude — Khu vực coach',
      },
      {
        path: 'hoc-vien/:id/giao-an/:phaseId',
```

- [ ] **Step 8: Nút + câu báo ở `frontend/projects/admin/src/app/plans/phase-list.component.ts`**

(a) Trong template, thay:

```html
          <button type="button" class="secondary" (click)="openClone()">Nhân bản phase cũ</button>
        </div>
```

bằng:

```html
          <button type="button" class="secondary" (click)="openClone()">Nhân bản phase cũ</button>
          <!-- @ADR-f15-import-giao-an-claude-009: nút thứ ba, ẩn khi học viên Ended như hai nút kia -->
          <a class="secondary link" [routerLink]="['/hoc-vien', id(), 'giao-an', 'import']">Import file Claude</a>
        </div>
```

(b) Trong `styles`, ngay sau dòng bắt đầu bằng `    .secondary.end {`, thêm:

```css
    .secondary.link { box-sizing: border-box; display: inline-flex; align-items: center; text-decoration: none; } /* link dạng nút phụ 44px */
```

(c) Thay:

```ts
  ngOnInit(): void {
    void this.load();
    void this.loadStudent();
  }
```

bằng:

```ts
  ngOnInit(): void {
    // @BR-f15-import-giao-an-claude-007: câu báo do trang import chuyển sang ("Đã tạo N phase nháp")
    const notice = (history.state as { notice?: unknown } | null)?.notice;
    if (typeof notice === 'string') {
      this.notice.set({ ok: true, text: notice });
      history.replaceState({ ...history.state, notice: undefined }, ''); // F5/Back không hiện lại câu báo cũ
    }
    void this.load();
    void this.loadStudent();
  }
```

- [ ] **Step 9: Chạy test, xác nhận xanh**

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-import.component.spec.ts" --include="**/plans/phase-list.component.spec.ts"`
Expected: PASS (5 test phase-import + mọi test phase-list).

Run: `cd frontend && npx ng build admin`
Expected: build thành công, không lỗi template/TS.

- [ ] **Step 10: So trực quan (*suy ra*) ở 390px và ≥ 1280px**

Chạy `cd frontend && npm run start:admin` (proxy `/api` → API local đang chạy), mở `/hoc-vien/<id>/giao-an` → bấm "Import file Claude" → chọn file mẫu `artifact.html`. Kiểm ở 390px và 1280px: không cuộn ngang trang (bảng "Chưa khớp thư viện" cuộn trong khung), h1 38px dưới 880px, mọi màu từ token, tab bar/rail như các màn admin khác.

- [ ] **Step 11: Commit**

```bash
git add frontend/projects/admin/src/app/plans/phase-import.component.ts frontend/projects/admin/src/app/plans/phase-import.component.html \
  frontend/projects/admin/src/app/plans/phase-import.component.scss frontend/projects/admin/src/app/plans/phase-import.component.spec.ts \
  frontend/projects/admin/src/app/plans/phase-list.component.ts frontend/projects/admin/src/app/plans/phase-list.component.spec.ts \
  frontend/projects/admin/src/app/app.routes.ts
git commit -m "$(cat <<'EOF'
feat(admin-web): F15 T11 trang import giáo án Claude và nút ở danh sách phase

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---
### Task 12: Acceptance @api — nhận file, học viên, chọn phase, ngày, thông tin phase, lịch tuần (Rule 001–011)

**Files:**
- Create: `backend/tests/Coaching.Acceptance/Support/PlanImportApi.cs`
- Create: `backend/tests/Coaching.Acceptance/Steps/PlanImportFileSteps.cs`
- Modify: `features/giao-an/soan/import-giao-an-claude.feature` (xoá `@ignore @chua-lam-f15` của scenario `@api` thuộc Rule 001–011)

**Interfaces:**
- Consumes: Task 8/9 endpoint; Task 1 `ClaudePlanHtml`, `ClaudePlan`; DTO `PlanImportPreviewDto`, `PlanImportIssueDto`, `PlanImportDecisions`, `PlanImportCreatedDto`, `PhaseDetailDto`; support sẵn có `AcceptanceContext`, `StudentApi` (`Ids`, `AdminToken`, `EnsureAsync`), `ExerciseApi` (`CreateOkAsync`, `HideAsync`, `IdOf`), `FoodApi` (`CreateOkAsync`, `HideAsync`, `IdOf`, `Number`, `Units`), `PhaseApi` (`CreateOkAsync`, `Command`, `ListAsync`, `Student`), `PhaseStateSeeder.RunningAsync`, `StepText.ParseDate`, `PlanText.Weekday/WeekdayPattern`; step sẵn có cho Background (`coach "…" đã đăng nhập`, `học viên "…" đang coaching | đang tạm dừng coaching | đã kết thúc coaching`).
- Produces: support `PlanImportApi` — `File`, `RawFile`, `Phases`, `StartDate`, `WithoutStartDate`, `NotInLibrary`, `ExerciseChoices`, `FoodChoices`, `Confirmations`, `Earlier`, `Student`, `PhasesBefore`, `ExercisesBefore`, `FoodsBefore`, `FirstPhaseOnly()`, `AddExerciseAsync(name, equipment, hidden, change)`, `AddFoodAsync(name, unitLabel, hidden, change)`, `EnsureLibraryAsync()`, `PreviewAsync(student)`, `ImportAsync(student)`, `OkPreview()`, `Problem(HttpStatusCode, string code)`, `GetPhaseAsync(Guid)`, `CreatedPhasesAsync()`, `OnlyCreatedAsync()`, `PhaseCountAsync(student)`, `ExerciseCountAsync()`, `FoodCountAsync()`.

- [ ] **Step 1: Bỏ đánh dấu chưa làm của Rule 001–011 (scenario @api)**

```bash
python -I - 1 2 3 4 5 6 7 8 9 10 11 <<'EOF'
import re, sys
rules = {int(a) for a in sys.argv[1:]}
path = 'features/giao-an/soan/import-giao-an-claude.feature'
with open(path, encoding='utf-8', newline='') as f:
    lines = f.read().split('\n')
out, rule = [], None
for line in lines:
    m = re.match(r'^  @(?:BR)-f15-import-giao-an-claude-(\d{3})$', line)
    if m:
        rule = int(m.group(1))
    if line == '    @ignore @chua-lam-f15' and rule in rules and (not out or out[-1] != '    @web'):
        continue
    out.append(line)
with open(path, 'w', encoding='utf-8', newline='') as f:
    f.write('\n'.join(out))
EOF
grep -c "^    @ignore @chua-lam-f15$" features/giao-an/soan/import-giao-an-claude.feature
```

Expected: `33`.

- [ ] **Step 2: Chạy acceptance, xác nhận đỏ (thiếu step)**

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "FullyQualifiedName~Giao_An.Soan.ImportGiao&Category!=web&Category!=manual"`
Expected: FAIL — Reqnroll báo `No matching step definition found for one or more steps` (vd. `coach có file giáo án Claude với hai phase "Phase 2: Accumulation 2" và "Phase 3: Intensification 1"`).

- [ ] **Step 3: Tạo `backend/tests/Coaching.Acceptance/Support/PlanImportApi.cs`**

```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Coaching.Application.Exercises.Commands;
using Coaching.Application.Foods.Commands;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Import;
using Coaching.Infrastructure.Persistence;
using Coaching.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F15 — import giáo án Claude trong một scenario: file đang soạn (<see cref="File"/>, hoặc <see cref="RawFile"/>), quyết định đã định
/// (phase, ngày, ánh xạ tên, xác nhận giá trị — khớp với bản xem trước theo tên trong file), bản xem trước và kết quả lần gọi gần nhất.
/// "Import" = thêm vào thư viện mọi bài / thực phẩm của file mà scenario không muốn vắng → xem trước → tạo với quyết định đã định.
/// </summary>
public sealed class PlanImportApi(AcceptanceContext ctx, StudentApi students, ExerciseApi exercises, FoodApi foods)
{
    public const string MuscleGroup = "Ngực";
    public const string FoodGroup = "Tinh bột";

    /// <summary>Mã đơn vị (ClaudePlanHtml.FoodsWithUnits) → nhãn đơn vị living doc (FoodApi.Units).</summary>
    public static readonly IReadOnlyDictionary<string, string> UnitLabels = new Dictionary<string, string>
    {
        ["Gram"] = "gram", ["Piece"] = "quả", ["Scoop"] = "scoop", ["Spoon"] = "muỗng", ["Teaspoon"] = "thìa",
    };

    private readonly HashSet<string> _exercises = new(StringComparer.Ordinal);
    private readonly HashSet<string> _foods = new(StringComparer.Ordinal);

    public ClaudePlanHtml File { get; set; } = ClaudePlanHtml.Standard();

    /// <summary>File không dựng từ <see cref="File"/> (Excel, HTML không có khối, khối hỏng, 6 MB); null = dùng File.</summary>
    public byte[]? RawFile { get; set; }

    /// <summary>Chỉ số phase được chọn; null = mọi phase.</summary>
    public IReadOnlyList<int>? Phases { get; set; }

    /// <summary>Ngày coach chọn; null = giữ ngày gợi ý của bản xem trước.</summary>
    public DateOnly? StartDate { get; set; }

    public bool WithoutStartDate { get; set; }

    /// <summary>Tên bài / thực phẩm (đã bỏ tiền tố) scenario muốn vắng khỏi thư viện.</summary>
    public HashSet<string> NotInLibrary { get; } = new(StringComparer.Ordinal);

    /// <summary>(tên trong file, tên thư viện chọn | null = bỏ).</summary>
    public List<(string FileName, string? LibraryName)> ExerciseChoices { get; } = [];

    public List<(string FileName, string? LibraryName)> FoodChoices { get; } = [];

    /// <summary>(vấn đề nào trong bản xem trước, giá trị coach xác nhận).</summary>
    public List<(Func<PlanImportIssueDto, bool> Match, string? Value)> Confirmations { get; } = [];

    /// <summary>@BR-f15-import-giao-an-claude-007: JSON các phase của lần import trước (để so "không đổi").</summary>
    public Dictionary<Guid, string> Earlier { get; } = new();

    public string? CurrentStudent { get; private set; }

    public string Student => CurrentStudent ?? throw new InvalidOperationException("Scenario chưa nạp / import file nào.");

    public HttpStatusCode? LastStatus { get; private set; }

    public string LastBody { get; private set; } = "";

    public PlanImportPreviewDto? Preview { get; private set; }

    public IReadOnlyList<Guid> Created { get; private set; } = [];

    public int PhasesBefore { get; private set; }

    public int ExercisesBefore { get; private set; }

    public int FoodsBefore { get; private set; }

    /// <summary>File một phase để step chỉnh — lần đầu: phase đầu của file chuẩn; các step sau của scenario chỉnh tiếp cùng phase đó.</summary>
    public JsonObject FirstPhaseOnly()
    {
        if (File.Phases.Count != 1)
        {
            File = ClaudePlanHtml.Standard();
            File.Phases.RemoveAt(1);
        }
        return File.Phases[0];
    }

    public async Task AddExerciseAsync(string name, string equipment, bool hidden = false,
        Func<SaveExerciseCommand, SaveExerciseCommand>? change = null)
    {
        await exercises.CreateOkAsync(name, MuscleGroup, equipment, change);
        _exercises.Add($"{name}|{equipment}");
        if (hidden)
            await exercises.HideAsync(name);
    }

    public async Task AddFoodAsync(string name, string unitLabel, bool hidden = false, Func<SaveFoodCommand, SaveFoodCommand>? change = null)
    {
        await foods.CreateOkAsync(name, FoodGroup, unitLabel, change);
        _foods.Add(name);
        if (hidden)
            await foods.HideAsync(name);
    }

    /// <summary>Thêm vào thư viện mọi bài / thực phẩm của file chưa có — trừ tên scenario muốn vắng và tên đã định ánh xạ / bỏ.</summary>
    public async Task EnsureLibraryAsync()
    {
        foreach (var (name, equipment) in File.Exercises())
        {
            if (!_exercises.Contains($"{name}|{equipment}") && !NotInLibrary.Contains(name)
                && !ExerciseChoices.Any(c => ClaudePlan.StripOrder(c.FileName) == name))
                await AddExerciseAsync(name, equipment);
        }
        foreach (var (name, unit) in File.FoodsWithUnits())
        {
            if (!_foods.Contains(name) && !NotInLibrary.Contains(name) && !FoodChoices.Any(c => c.FileName == name))
                await AddFoodAsync(name, UnitLabels[unit]);
        }
    }

    /// <summary>"Coach nạp file": xem trước với phase / ngày đã định (chưa có ánh xạ, xác nhận).</summary>
    public async Task<HttpResponseMessage> PreviewAsync(string student)
    {
        CurrentStudent = student;
        PhasesBefore = await PhaseCountAsync(student);
        var response = await PostAsync($"/api/admin/students/{students.Ids[student]}/phase-imports/preview",
            new PlanImportDecisions(Phases, WithoutStartDate ? null : StartDate, null, null, null));
        Preview = response.StatusCode == HttpStatusCode.OK
            ? JsonSerializer.Deserialize<PlanImportPreviewDto>(LastBody, JsonSerializerOptions.Web)
            : null;
        return response;
    }

    /// <summary>"Coach import": thư viện đủ → xem trước → tạo với quyết định đã định (khớp theo bản xem trước).</summary>
    public async Task<HttpResponseMessage> ImportAsync(string student)
    {
        await EnsureLibraryAsync();
        ExercisesBefore = await ExerciseCountAsync();
        FoodsBefore = await FoodCountAsync();
        await PreviewAsync(student);
        var response = await PostAsync($"/api/admin/students/{students.Ids[student]}/phase-imports", DecisionsFor(Preview));
        Created = response.StatusCode == HttpStatusCode.Created
            ? JsonSerializer.Deserialize<PlanImportCreatedDto>(LastBody, JsonSerializerOptions.Web)!.PhaseIds
            : [];
        return response;
    }

    public PlanImportPreviewDto OkPreview()
    {
        Assert.True(Preview is not null, $"Xem trước không thành công: {(int?)LastStatus} {LastBody}");
        return Preview!;
    }

    /// <summary>Lần gọi gần nhất trả ProblemDetails đúng mã HTTP + mã lỗi; trả bản sao JSON để đọc extensions.</summary>
    public JsonElement Problem(HttpStatusCode status, string code)
    {
        Assert.Equal(status, LastStatus);
        using var json = JsonDocument.Parse(LastBody);
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        return json.RootElement.Clone();
    }

    public async Task<PhaseDetailDto> GetPhaseAsync(Guid id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/admin/phases/{id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public async Task<IReadOnlyList<PhaseDetailDto>> CreatedPhasesAsync()
    {
        Assert.True(LastStatus == HttpStatusCode.Created, $"Import không tạo được phase: {(int?)LastStatus} {LastBody}");
        var created = new List<PhaseDetailDto>(Created.Count);
        foreach (var id in Created)
            created.Add(await GetPhaseAsync(id));
        return created;
    }

    public async Task<PhaseDetailDto> OnlyCreatedAsync() => Assert.Single(await CreatedPhasesAsync());

    public Task<int> PhaseCountAsync(string student) =>
        ScalarAsync($"SELECT COUNT(*) AS [Value] FROM [Phases] WHERE [StudentId] = {students.Ids[student]}");

    public Task<int> ExerciseCountAsync() => ScalarAsync($"SELECT COUNT(*) AS [Value] FROM [Exercises]");

    public Task<int> FoodCountAsync() => ScalarAsync($"SELECT COUNT(*) AS [Value] FROM [Foods]");

    private PlanImportDecisions DecisionsFor(PlanImportPreviewDto? preview)
    {
        DateOnly? start = WithoutStartDate ? null : StartDate ?? preview?.SuggestedStartDate;
        if (preview is null)
            return new PlanImportDecisions(Phases, start, null, null, null);
        return new PlanImportDecisions(Phases, start,
            ExerciseChoices.Select(c => new PlanImportExerciseChoice(KeyOf(preview, "exercise", c.FileName),
                c.LibraryName is null ? null : exercises.IdOf(c.LibraryName))).ToList(),
            FoodChoices.Select(c => new PlanImportFoodChoice(KeyOf(preview, "food", c.FileName),
                c.LibraryName is null ? null : foods.IdOf(c.LibraryName))).ToList(),
            Confirmations.Select(c => new PlanImportConfirmation(Assert.Single(preview.Issues, i => c.Match(i)).Id, c.Value)).ToList());
    }

    private static string KeyOf(PlanImportPreviewDto preview, string kind, string fileName) =>
        Assert.Single(preview.Unmatched, u => u.Kind == kind && u.FileName == fileName).Key;

    private async Task<HttpResponseMessage> PostAsync(string url, PlanImportDecisions decisions)
    {
        using var content = new MultipartFormDataContent();
        var part = new ByteArrayContent(RawFile ?? File.ToBytes());
        part.Headers.ContentType = new MediaTypeHeaderValue("text/html");
        content.Add(part, "file", "giao-an-claude.html");
        content.Add(new StringContent(JsonSerializer.Serialize(decisions, JsonSerializerOptions.Web)), "decisions");
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        var response = await ctx.Client().SendAsync(request);
        ctx.LastResponse = response;
        LastStatus = response.StatusCode;
        LastBody = await response.Content.ReadAsStringAsync();
        return response;
    }

    private async Task<int> ScalarAsync(FormattableString sql)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.SqlQuery<int>(sql).SingleAsync();
    }
}
```

- [ ] **Step 4: Tạo `backend/tests/Coaching.Acceptance/Steps/PlanImportFileSteps.cs`**

```csharp
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.TestSupport;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F15 — nhận file, học viên, chọn phase, ngày, thông tin phase, lịch tuần (Rule BR-f15-import-giao-an-claude-001…011).</summary>
[Binding]
public sealed class PlanImportFileSteps(PlanImportApi import, PhaseApi phases, StudentApi students, PhaseStateSeeder seeder)
{
    private const string Date = @"(\d\d/\d\d/\d{4})";

    private JsonObject OnePhase()
    {
        import.File = ClaudePlanHtml.Standard();
        return import.FirstPhaseOnly();
    }

    // @BR-f15-import-giao-an-claude-001 (dùng lại ở BR-006, 007)
    [Given(@"^coach có file giáo án Claude với hai phase ""([^""]*)"" và ""([^""]*)""$")]
    public void TwoPhases(string first, string second)
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.Equal(new[] { first, second }, import.File.PhaseNames());
    }

    // @BR-f15-import-giao-an-claude-006
    [Given(@"^coach có file giáo án Claude với hai phase$")]
    public void TwoPhasesUnnamed() => import.File = ClaudePlanHtml.Standard();

    // @BR-f15-import-giao-an-claude-001
    [Given(@"^coach có (một file bảng tính Excel|một trang HTML không có dữ liệu giáo án|một trang giáo án Claude có dữ liệu giáo án bị hỏng|một trang giáo án Claude không có phase nào)$")]
    public void OtherFile(string kind)
    {
        switch (kind)
        {
            case "một file bảng tính Excel":
                import.RawFile = ImportWorkbook.Standard().ToBytes();
                break;
            case "một trang HTML không có dữ liệu giáo án":
                import.RawFile = ClaudePlanHtml.WithoutPlanBlock();
                break;
            case "một trang giáo án Claude có dữ liệu giáo án bị hỏng":
                import.RawFile = ClaudePlanHtml.BrokenPlanBlock();
                break;
            default:
                import.File = ClaudePlanHtml.Standard();
                import.File.Phases.Clear();
                break;
        }
    }

    // @BR-f15-import-giao-an-claude-002
    [Given(@"^coach có file giáo án Claude dung lượng (\d+) MB$")]
    public void LargeFile(int megabytes) => import.RawFile = ClaudePlanHtml.Standard().ToBytes(megabytes * 1024 * 1024 + 1);

    // @BR-f15-import-giao-an-claude-003
    [Given(@"^coach có file giáo án Claude với hai phase, phase thứ hai không có lịch tuần$")]
    public void SecondPhaseWithoutSchedule()
    {
        import.File = ClaudePlanHtml.Standard();
        import.File.Phases[1].Remove("schedule");
    }

    // @BR-f15-import-giao-an-claude-003
    [Given(@"^coach có file giáo án Claude có phase ""([^""]*)"" với lịch thứ Năm trỏ tới một buổi không có trong phase$")]
    public void ScheduleToMissingSession(string phaseName)
    {
        import.File = ClaudePlanHtml.Standard();
        var phase = import.File.Phases.Single(p => p["name"]!.GetValue<string>() == phaseName);
        phase["schedule"]!["days"]![PlanText.Weekday("thứ Năm")] = "buoi_khong_co";
    }

    // @BR-f15-import-giao-an-claude-004
    [Given(@"^coach có file giáo án Claude hợp lệ một phase kèm danh sách thuật ngữ và gói tập$")]
    public void OnePhaseWithExtras()
    {
        OnePhase();
        Assert.True(import.File.WithExtras);
    }

    // @BR-f15-import-giao-an-claude-004
    [Given(@"^coach có file giáo án Claude hợp lệ ghi tên học viên ""([^""]*)""$")]
    public void FileNamedFor(string clientName)
    {
        import.File = ClaudePlanHtml.Standard();
        import.File.ClientName = clientName;
    }

    // @BR-f15-import-giao-an-claude-005 (dùng lại ở BR-024)
    [Given(@"^coach có file giáo án Claude hợp lệ một phase$")]
    public void ValidOnePhase() => OnePhase();

    // @BR-f15-import-giao-an-claude-007
    [Given(@"^coach có file giáo án Claude hợp lệ một phase (\d+) tuần$")]
    public void ValidOnePhaseWeeks(int weeks) => Assert.Equal(weeks, OnePhase()["weeks"]!.GetValue<int>());

    // @BR-f15-import-giao-an-claude-008
    [Given(@"^coach có file giáo án Claude hợp lệ$")]
    public void ValidFile() => import.File = ClaudePlanHtml.Standard();

    // @BR-f15-import-giao-an-claude-007
    [Given(@"^học viên ""([^""]*)"" đã có hai phase nháp import từ một file giáo án Claude$")]
    public async Task AlreadyImported(string student)
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.Equal(HttpStatusCode.Created, (await import.ImportAsync(student)).StatusCode);
        foreach (var id in import.Created)
            import.Earlier[id] = JsonSerializer.Serialize(await import.GetPhaseAsync(id));
    }

    // @BR-f15-import-giao-an-claude-007
    [Given(@"^học viên ""([^""]*)"" có phase đang chạy từ " + Date + " đến " + Date + "$")]
    public async Task RunningPhase(string student, string from, string to)
    {
        var start = StepText.ParseDate(from);
        var weeks = (StepText.ParseDate(to).DayNumber - start.DayNumber + 1) / 7;
        await students.EnsureAsync(student);
        var phase = await phases.CreateOkAsync(student, PhaseApi.Command("Phase đang chạy") with { StartDate = start, Weeks = weeks });
        await seeder.RunningAsync(phase.Id, start);
    }

    // @BR-f15-import-giao-an-claude-008
    [Given(@"^coach có file giáo án Claude ghi ngày bắt đầu " + Date + "$")]
    public void FileStart(string date)
    {
        import.File = ClaudePlanHtml.Standard();
        import.File.StartDate = StepText.ParseDate(date).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    // @BR-f15-import-giao-an-claude-009
    [Given(@"^coach có file giáo án Claude với ""([^""]*)"" (\d+) tuần và ""([^""]*)"" (\d+) tuần$")]
    public void TwoPhasesWithWeeks(string first, int firstWeeks, string second, int secondWeeks)
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.Equal(new[] { first, second }, import.File.PhaseNames());
        import.File.Phases[0]["weeks"] = firstWeeks;
        import.File.Phases[1]["weeks"] = secondWeeks;
    }

    // @BR-f15-import-giao-an-claude-010
    [Given(@"^coach có file giáo án Claude có phase ""([^""]*)"" (\d+) tuần, (\d+) buổi mỗi tuần, mục tiêu ""([^""]*)"" và ghi chú lịch ""([^""]*)""$")]
    public void FilePhaseInfo(string name, int weeks, int perWeek, string goal, string note)
    {
        var phase = OnePhase();
        phase["name"] = name;
        phase["weeks"] = weeks;
        phase["n"] = perWeek;
        phase["target"] = goal;
        phase["schedule"]!["note"] = note;
    }

    // @BR-f15-import-giao-an-claude-011
    [Given(@"^coach có file giáo án Claude có phase với lịch (.+), thứ Năm và Chủ nhật nghỉ$")]
    public void Schedule(string days)
    {
        var phase = OnePhase();
        var schedule = phase["schedule"]!["days"]!.AsArray();
        for (var d = 0; d < 7; d++)
            schedule[d] = null;
        foreach (Match m in Regex.Matches(days, "(" + PlanText.WeekdayPattern + @") ""([^""]+)"""))
            schedule[PlanText.Weekday(m.Groups[1].Value)] = phase.SessionNamed(m.Groups[2].Value)["key"]!.GetValue<string>();
    }

    // @BR-f15-import-giao-an-claude-011
    [Given(@"^coach có file giáo án Claude có phase với buổi ""([^""]*)"" không xuất hiện trong lịch tuần$")]
    public void UnscheduledSession(string name) =>
        OnePhase().AddSession(ClaudePlan.Session("p1_s9", "ARMS", name, "Tay trước + Tay sau")
            .AddExercise(ClaudePlan.Exercise("A. Cable Curl", "Cable", 3, "10–12", "1", "90s")));

    // @BR-f15-import-giao-an-claude-001 (dùng lại ở mọi Rule có bước xem trước)
    [When(@"^coach nạp file đó cho học viên ""([^""]*)""$")]
    public Task Load(string student) => import.PreviewAsync(student);

    // @BR-f15-import-giao-an-claude-004 @BR-f15-import-giao-an-claude-005 @BR-f15-import-giao-an-claude-007 (dùng lại ở nhiều Rule)
    [When(@"^coach import (?:phase đó|file đó|cả hai phase|lại file đó) cho học viên ""([^""]*)""$")]
    public Task Import(string student) => import.ImportAsync(student);

    // @BR-f15-import-giao-an-claude-006
    [When(@"^coach import file đó cho học viên ""([^""]*)"" chỉ với phase ""([^""]*)""$")]
    public Task ImportOnly(string student, string phaseName)
    {
        var index = import.File.PhaseNames().ToList().IndexOf(phaseName);
        Assert.True(index >= 0, $"File không có phase \"{phaseName}\".");
        import.Phases = [index];
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-006
    [When(@"^coach import file đó cho học viên ""([^""]*)"" mà không chọn phase nào$")]
    public Task ImportNone(string student)
    {
        import.Phases = [];
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-007 @BR-f15-import-giao-an-claude-008 @BR-f15-import-giao-an-claude-009
    [When(@"^coach import (?:phase đó|file đó|cả hai phase) cho học viên ""([^""]*)"" (?:bắt đầu|với ngày bắt đầu) " + Date + "$")]
    public Task ImportFrom(string student, string date)
    {
        import.StartDate = StepText.ParseDate(date);
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-008
    [When(@"^coach import file đó cho học viên ""([^""]*)"" mà không có ngày bắt đầu$")]
    public Task ImportWithoutStart(string student)
    {
        import.WithoutStartDate = true;
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-001
    [Then(@"^bản xem trước có hai phase ""([^""]*)"" và ""([^""]*)""$")]
    public void PreviewHasPhases(string first, string second) =>
        Assert.Equal(new string?[] { first, second }, import.OkPreview().Phases.Select(p => p.Name));

    // @BR-f15-import-giao-an-claude-001
    [Then(@"^file bị từ chối với lý do ""([^""]*)""$")]
    public void RejectedWithReason(string reason) =>
        Assert.Contains(reason, import.Problem(HttpStatusCode.BadRequest, "planimport.file_invalid").GetProperty("title").GetString(),
            StringComparison.Ordinal);

    // @BR-f15-import-giao-an-claude-001 (dùng lại ở BR-006, 029, 030, 031)
    [Then(@"^học viên không có thêm phase nào$")]
    public async Task NoNewPhase() => Assert.Equal(import.PhasesBefore, await import.PhaseCountAsync(import.Student));

    // @BR-f15-import-giao-an-claude-005
    [Then(@"^học viên ""([^""]*)"" không có thêm phase nào$")]
    public async Task NoNewPhaseFor(string student)
    {
        Assert.Equal(student, import.Student);
        Assert.Equal(import.PhasesBefore, await import.PhaseCountAsync(student));
    }

    // @BR-f15-import-giao-an-claude-002
    [Then(@"^file bị từ chối vì vượt 5 MB$")]
    public void TooLarge() => import.Problem(HttpStatusCode.BadRequest, "planimport.file_too_large");

    // @BR-f15-import-giao-an-claude-003
    [Then(@"^file bị từ chối toàn bộ$")]
    public void RejectedWhole() => import.Problem(HttpStatusCode.BadRequest, "planimport.phase_incomplete");

    // @BR-f15-import-giao-an-claude-003
    [Then(@"^lý do nêu phase thứ hai thiếu lịch tuần$")]
    public void MissingScheduleReason()
    {
        var problem = import.Problem(HttpStatusCode.BadRequest, "planimport.phase_incomplete");
        Assert.Equal(2, problem.GetProperty("phase").GetInt32());
        Assert.Equal("thiếu lịch tuần", problem.GetProperty("reason").GetString());
    }

    // @BR-f15-import-giao-an-claude-003
    [Then(@"^lý do nêu lịch tuần của ""([^""]*)"" trỏ tới buổi không tồn tại$")]
    public void MissingSessionReason(string phaseName)
    {
        var problem = import.Problem(HttpStatusCode.BadRequest, "planimport.phase_incomplete");
        Assert.Equal(phaseName, problem.GetProperty("phaseName").GetString());
        Assert.Equal("có lịch tuần trỏ tới buổi không tồn tại", problem.GetProperty("reason").GetString());
    }

    // @BR-f15-import-giao-an-claude-004 (dùng lại ở BR-024)
    [Then(@"^học viên có thêm một phase nháp$")]
    public async Task OneMoreDraft()
    {
        Assert.Equal("Draft", (await import.OnlyCreatedAsync()).Status);
        Assert.Equal(import.PhasesBefore + 1, await import.PhaseCountAsync(import.Student));
    }

    // @BR-f15-import-giao-an-claude-005
    [Then(@"^học viên ""([^""]*)"" có thêm một phase nháp$")]
    public async Task OneMoreDraftFor(string student)
    {
        var phase = await import.OnlyCreatedAsync();
        Assert.Equal((students.Ids[student], "Draft"), (phase.StudentId, phase.Status));
        Assert.Equal(import.PhasesBefore + 1, await import.PhaseCountAsync(student));
    }

    // @BR-f15-import-giao-an-claude-004
    [Then(@"^các phase mới thuộc học viên ""([^""]*)""$")]
    public async Task BelongTo(string student)
    {
        var created = await import.CreatedPhasesAsync();
        Assert.NotEmpty(created);
        Assert.All(created, p => Assert.Equal(students.Ids[student], p.StudentId));
    }

    // @BR-f15-import-giao-an-claude-005
    [Then(@"^import bị từ chối vì học viên đã kết thúc coaching$")]
    public void StudentEnded() => import.Problem(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f15-import-giao-an-claude-006
    [Then(@"^học viên có thêm đúng một phase nháp ""([^""]*)""$")]
    public async Task ExactlyOneDraft(string name)
    {
        var phase = await import.OnlyCreatedAsync();
        Assert.Equal((name, "Draft"), (phase.Name, phase.Status));
        Assert.Equal(import.PhasesBefore + 1, await import.PhaseCountAsync(import.Student));
    }

    // @BR-f15-import-giao-an-claude-006
    [Then(@"^import bị từ chối vì chưa chọn phase nào$")]
    public void NoPhaseSelected() => import.Problem(HttpStatusCode.BadRequest, "planimport.no_phase_selected");

    // @BR-f15-import-giao-an-claude-007
    [Then(@"^học viên có thêm hai phase ở trạng thái Nháp ""([^""]*)"" và ""([^""]*)""$")]
    public async Task TwoDrafts(string first, string second) =>
        Assert.Equal(new[] { (first, "Draft"), (second, "Draft") }, (await import.CreatedPhasesAsync()).Select(p => (p.Name, p.Status)));

    // @BR-f15-import-giao-an-claude-007
    [Then(@"^không phase nào của học viên được phát hành$")]
    public async Task NonePublished() => Assert.All(await phases.ListAsync(import.Student), p => Assert.Equal("Draft", p.Status));

    // @BR-f15-import-giao-an-claude-007
    [Then(@"^học viên có bốn phase nháp$")]
    public async Task FourDrafts()
    {
        var list = await phases.ListAsync(import.Student);
        Assert.Equal(4, list.Count);
        Assert.All(list, p => Assert.Equal("Draft", p.Status));
    }

    // @BR-f15-import-giao-an-claude-007
    [Then(@"^hai phase nháp cũ không đổi$")]
    public async Task OldDraftsUnchanged()
    {
        Assert.Equal(2, import.Earlier.Count);
        foreach (var (id, json) in import.Earlier)
            Assert.Equal(json, JsonSerializer.Serialize(await import.GetPhaseAsync(id)));
    }

    // @BR-f15-import-giao-an-claude-007
    [Then(@"^học viên có thêm một phase nháp bắt đầu " + Date + "$")]
    public async Task OneDraftStarting(string date)
    {
        var phase = await import.OnlyCreatedAsync();
        Assert.Equal(("Draft", StepText.ParseDate(date)), (phase.Status, phase.StartDate));
    }

    // @BR-f15-import-giao-an-claude-008
    [Then(@"^phase đầu tiên bắt đầu " + Date + "$")]
    public async Task FirstStarts(string date) => Assert.Equal(StepText.ParseDate(date), (await import.CreatedPhasesAsync())[0].StartDate);

    // @BR-f15-import-giao-an-claude-008
    [Then(@"^import bị từ chối vì thiếu ngày bắt đầu$")]
    public void StartRequired() => import.Problem(HttpStatusCode.BadRequest, "planimport.start_required");

    // @BR-f15-import-giao-an-claude-009
    [Then(@"^""([^""]*)"" chạy từ " + Date + " đến " + Date + "$")]
    public async Task Runs(string name, string from, string to)
    {
        var phase = (await import.CreatedPhasesAsync()).Single(p => p.Name == name);
        Assert.Equal((StepText.ParseDate(from), StepText.ParseDate(to)), (phase.StartDate, phase.EndDate));
    }

    // @BR-f15-import-giao-an-claude-009
    [Then(@"^""([^""]*)"" bắt đầu " + Date + "$")]
    public async Task Starts(string name, string date) =>
        Assert.Equal(StepText.ParseDate(date), (await import.CreatedPhasesAsync()).Single(p => p.Name == name).StartDate);

    // @BR-f15-import-giao-an-claude-010
    [Then(@"^phase nháp ""([^""]*)"" có (\d+) tuần, (\d+) buổi mỗi tuần, mục tiêu ""([^""]*)"" và ghi chú lịch ""([^""]*)""$")]
    public async Task Info(string name, int weeks, int perWeek, string goal, string note)
    {
        var phase = await import.OnlyCreatedAsync();
        Assert.Equal<(string, int, int, string?, string?)>((name, weeks, perWeek, goal, note),
            (phase.Name, phase.Weeks, phase.SessionsPerWeek, phase.Goal, phase.ScheduleNote));
    }

    // @BR-f15-import-giao-an-claude-011
    [Then(@"^phase nháp có buổi ((?:""[^""]+"" (?:" + PlanText.WeekdayPattern + @")(?:, )?)+)$")]
    public async Task SessionsOnDays(string list)
    {
        var sessions = (await import.OnlyCreatedAsync()).Sessions;
        foreach (Match m in Regex.Matches(list, @"""([^""]+)"" (" + PlanText.WeekdayPattern + ")"))
            Assert.Equal(PlanText.Weekday(m.Groups[2].Value), sessions.Single(s => s.Name == m.Groups[1].Value).Weekday);
    }

    // @BR-f15-import-giao-an-claude-011
    [Then(@"^phase nháp có buổi ""([^""]*)"" chưa xếp thứ$")]
    public async Task Unscheduled(string name) => Assert.Null((await import.OnlyCreatedAsync()).Sessions.Single(s => s.Name == name).Weekday);
}
```

- [ ] **Step 5: Chạy acceptance, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "FullyQualifiedName~Giao_An.Soan.ImportGiao&Category!=web&Category!=manual"`
Expected: PASS (scenario Rule 001–011 không @web chạy xanh; scenario còn `@ignore` bị bỏ qua).

Run (kiểm không trùng binding với step cũ): `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: PASS (không có lỗi `Ambiguous step definitions`).

- [ ] **Step 6: Commit**

```bash
git add features/giao-an/soan/import-giao-an-claude.feature backend/tests/Coaching.Acceptance/Support/PlanImportApi.cs \
  backend/tests/Coaching.Acceptance/Steps/PlanImportFileSteps.cs
git commit -m "$(cat <<'EOF'
test(api): F15 T12 acceptance import giáo án Claude — nhận file, học viên, phase, ngày, lịch tuần

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 13: Acceptance @api — khớp thư viện, liều tập, lượng thực phẩm, kiểu buổi (Rule 012–021)

**Files:**
- Create: `backend/tests/Coaching.Acceptance/Steps/PlanImportLibrarySteps.cs`
- Modify: `features/giao-an/soan/import-giao-an-claude.feature` (xoá `@ignore @chua-lam-f15` của scenario thuộc Rule 012–021)

**Interfaces:**
- Consumes: Task 12 `PlanImportApi` (`FirstPhaseOnly`, `AddExerciseAsync`, `AddFoodAsync`, `NotInLibrary`, `ExerciseChoices`, `FoodChoices`, `Confirmations`, `PreviewAsync`, `ImportAsync`, `OkPreview`, `OnlyCreatedAsync`, `ExercisesBefore`, `FoodsBefore`, `ExerciseCountAsync`, `FoodCountAsync`); `ClaudePlan.Exercise/Meal/SessionNamed/ExerciseNamed/ClearMeals/AddMeal/AddExercise`; `ExerciseApi.IdOf/GetAsync`, `FoodApi.IdOf/Number/Units`; `MacroDto`.
- Produces: binding cho mọi câu step của Rule 012–021.

- [ ] **Step 1: Bỏ đánh dấu chưa làm của Rule 012–021**

```bash
python -I - 12 13 14 15 16 17 18 19 20 21 <<'EOF'
import re, sys
rules = {int(a) for a in sys.argv[1:]}
path = 'features/giao-an/soan/import-giao-an-claude.feature'
with open(path, encoding='utf-8', newline='') as f:
    lines = f.read().split('\n')
out, rule = [], None
for line in lines:
    m = re.match(r'^  @(?:BR)-f15-import-giao-an-claude-(\d{3})$', line)
    if m:
        rule = int(m.group(1))
    if line == '    @ignore @chua-lam-f15' and rule in rules and (not out or out[-1] != '    @web'):
        continue
    out.append(line)
with open(path, 'w', encoding='utf-8', newline='') as f:
    f.write('\n'.join(out))
EOF
grep -c "^    @ignore @chua-lam-f15$" features/giao-an/soan/import-giao-an-claude.feature
```

Expected: `14`.

- [ ] **Step 2: Chạy acceptance, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "FullyQualifiedName~Giao_An.Soan.ImportGiao&Category!=web&Category!=manual"`
Expected: FAIL — `No matching step definition found` (vd. `thư viện của coach có bài "Rack Pull" dụng cụ Barbell đang hiện`).

- [ ] **Step 3: Tạo `backend/tests/Coaching.Acceptance/Steps/PlanImportLibrarySteps.cs`**

```csharp
using System.Globalization;
using System.Text.Json.Nodes;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.TestSupport;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F15 — khớp thư viện, liều tập, lượng thực phẩm, kiểu buổi (Rule BR-f15-import-giao-an-claude-012…021).</summary>
[Binding]
public sealed class PlanImportLibrarySteps(PlanImportApi import, ExerciseApi exercises, FoodApi foods)
{
    private const string LibraryVideo = "https://www.youtube.com/watch?v=thuVien0001";

    /// <summary>Nhãn trường liều trong living doc → kind vấn đề / trường JSON của file.</summary>
    private static readonly IReadOnlyDictionary<string, string> DoseFields = new Dictionary<string, string>
    {
        ["reps"] = "reps", ["nghỉ"] = "rest", ["RIR"] = "rir", ["sets"] = "sets",
    };

    private string? _renamedCode;

    private static string EquipmentOf(string name) => ClaudePlanHtml.Standard().Exercises().Single(e => e.Name == name).Equipment;

    private JsonObject FileMeal(string food, string quantity, string meal = "Meal 1") =>
        import.FirstPhaseOnly().ClearMeals().AddMeal(ClaudePlan.Meal(meal, "", "", (quantity, food)));

    // @BR-f15-import-giao-an-claude-012
    [Given(@"^thư viện của coach có bài ""([^""]*)"" (chỉ với dụng cụ|dụng cụ) (\S+)( đang ẩn| đang hiện|)$")]
    public Task LibraryExercise(string name, string wording, string equipment, string state) =>
        import.AddExerciseAsync(name, equipment, hidden: state == " đang ẩn");

    // @BR-f15-import-giao-an-claude-012
    [Given(@"^file giáo án Claude có buổi ""([^""]*)"" với bài ""([^""]*)"" dụng cụ (\S+)$")]
    public void SessionWithExercise(string session, string exercise, string equipment) =>
        import.FirstPhaseOnly().SessionNamed(session)["exercises"] = new JsonArray(ClaudePlan.Exercise(exercise, equipment));

    // @BR-f15-import-giao-an-claude-012
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" dụng cụ (\S+)$")]
    public void FileExercise(string exercise, string equipment) => SessionWithExercise("Pull", exercise, equipment);

    // @BR-f15-import-giao-an-claude-012
    [Then(@"^bài ""([^""]*)"" khớp bài thư viện ""([^""]*)"" dụng cụ (\S+), đứng đầu buổi ""([^""]*)""$")]
    public void ExerciseMatched(string fileName, string library, string equipment, string session)
    {
        var row = import.OkPreview().Phases[0].Sessions.Single(s => s.Name == session).Exercises[0];
        Assert.Equal<(string?, string?, Guid?, string?)>((fileName, equipment, exercises.IdOf(library), library),
            (row.FileName, row.Equipment, row.ExerciseId, row.LibraryName));
    }

    // @BR-f15-import-giao-an-claude-012
    [Then(@"^bài ""([^""]*)"" chưa khớp thư viện$")]
    public void ExerciseUnmatched(string fileName) =>
        Assert.Contains(import.OkPreview().Unmatched, u => u.Kind == "exercise" && u.FileName == fileName);

    // @BR-f15-import-giao-an-claude-013 @BR-f15-import-giao-an-claude-014
    [Given(@"^thư viện của coach có thực phẩm ""([^""]*)"" (đang hiện|đang ẩn)$")]
    public Task LibraryFood(string name, string state) => import.AddFoodAsync(name, "gram", hidden: state == "đang ẩn");

    // @BR-f15-import-giao-an-claude-013
    [Given(@"^thư viện của coach có thực phẩm ""([^""]*)"" nhưng không có ""([^""]*)""$")]
    public Task LibraryFoodWithout(string name, string missing)
    {
        import.NotInLibrary.Add(missing);
        return import.AddFoodAsync(name, "gram");
    }

    // @BR-f15-import-giao-an-claude-013
    [Given(@"^file giáo án Claude có món ""([^""]*)"" trong ""([^""]*)""$")]
    public void FoodInMeal(string food, string meal) => FileMeal(food, "150 gram", meal);

    // @BR-f15-import-giao-an-claude-013
    [Given(@"^file giáo án Claude có món ""([^""]*)""$")]
    public void Food(string food) => FileMeal(food, "150 gram");

    // @BR-f15-import-giao-an-claude-013
    [Then(@"^món ""([^""]*)"" khớp thực phẩm thư viện ""([^""]*)""$")]
    public void FoodMatched(string fileName, string library)
    {
        var item = import.OkPreview().Phases[0].Meals.SelectMany(m => m.Items).First(i => i.FileName == fileName);
        Assert.Equal<(Guid?, string?)>((foods.IdOf(library), library), (item.FoodId, item.LibraryName));
    }

    // @BR-f15-import-giao-an-claude-013
    [Then(@"^món ""([^""]*)"" chưa khớp thư viện$")]
    public void FoodUnmatched(string fileName) => Assert.Contains(import.OkPreview().Unmatched, u => u.Kind == "food" && u.FileName == fileName);

    // @BR-f15-import-giao-an-claude-014
    [Given(@"^file giáo án Claude có món ""([^""]*)"" trong ""([^""]*)"" và ""([^""]*)""$")]
    public void FoodInTwoMeals(string food, string first, string second) =>
        FileMeal(food, "150 gram", first).AddMeal(ClaudePlan.Meal(second, "", "", ("150 gram", food)));

    // @BR-f15-import-giao-an-claude-014
    [When(@"^coach import file đó cho học viên ""([^""]*)"", chọn ""([^""]*)"" cho ""([^""]*)""$")]
    public Task ImportChoosingFood(string student, string library, string fileName)
    {
        import.FoodChoices.Add((fileName, library));
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-014
    [Then(@"^""([^""]*)"" và ""([^""]*)"" của phase nháp đều có món ""([^""]*)""$")]
    public async Task MealsHaveFood(string first, string second, string food)
    {
        var meals = (await import.OnlyCreatedAsync()).Menu.Meals;
        foreach (var name in new[] { first, second })
            Assert.Contains(meals.Single(m => m.Name == name).Items, i => i.Name == food && i.FoodId == foods.IdOf(food));
    }

    // @BR-f15-import-giao-an-claude-014
    [Then(@"^thư viện thực phẩm của coach không có thêm mục nào$")]
    public async Task NoNewFood() => Assert.Equal(import.FoodsBefore, await import.FoodCountAsync());

    // @BR-f15-import-giao-an-claude-014
    [Given(@"^thư viện của coach không có bài ""([^""]*)""$")]
    public void NoExercise(string name) => import.NotInLibrary.Add(name);

    // @BR-f15-import-giao-an-claude-014
    [Given(@"^file giáo án Claude có buổi ""([^""]*)"" với bài ""([^""]*)""$")]
    public void SessionWithUnknownExercise(string session, string exercise) =>
        import.FirstPhaseOnly().SessionNamed(session).AddExercise(ClaudePlan.Exercise(exercise, "Bodyweight"));

    // @BR-f15-import-giao-an-claude-014
    [When(@"^coach import file đó cho học viên ""([^""]*)"", bỏ ""([^""]*)""$")]
    public Task ImportDropping(string student, string fileName)
    {
        import.ExerciseChoices.Add((fileName, null));
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-014
    [Then(@"^buổi ""([^""]*)"" của phase nháp không có bài ""([^""]*)""$")]
    public async Task SessionLacks(string session, string exercise)
    {
        var rows = (await import.OnlyCreatedAsync()).Sessions.Single(s => s.Name == session).Exercises;
        Assert.NotEmpty(rows);
        Assert.DoesNotContain(rows, e => e.Name == exercise);
    }

    // @BR-f15-import-giao-an-claude-014
    [Then(@"^thư viện bài tập của coach không có thêm bài nào$")]
    public async Task NoNewExercise() => Assert.Equal(import.ExercisesBefore, await import.ExerciseCountAsync());

    // @BR-f15-import-giao-an-claude-015
    [Given(@"^bài ""([^""]*)"" dụng cụ (\S+) trong thư viện có video khác video ghi trong file giáo án Claude$")]
    public Task LibraryVideoDiffers(string name, string equipment)
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.NotEqual(LibraryVideo, import.FirstPhaseOnly().ExerciseNamed(name)["video"]!.GetValue<string>());
        return import.AddExerciseAsync(name, equipment, change: c => c with { VideoUrl = LibraryVideo });
    }

    // @BR-f15-import-giao-an-claude-015
    [Then(@"^bài ""([^""]*)"" trong phase nháp có video của thư viện$")]
    public async Task UsesLibraryVideo(string name)
    {
        var row = (await import.OnlyCreatedAsync()).Sessions.SelectMany(s => s.Exercises).Single(e => e.Name == name);
        Assert.Equal((await exercises.GetAsync(name)).VideoUrl, row.VideoUrl);
        Assert.NotEqual(ClaudePlan.FileVideo, row.VideoUrl);
    }

    // @BR-f15-import-giao-an-claude-015
    [Given(@"^thực phẩm ""([^""]*)"" trong thư viện có macro khác macro ghi trong file giáo án Claude$")]
    public Task LibraryMacroDiffers(string name)
    {
        import.File = ClaudePlanHtml.Standard();
        import.FirstPhaseOnly();
        return import.AddFoodAsync(name, "gram", change: c => c with { Kcal = 130m, Carb = 28.2m, Fat = 0.3m, Protein = 2.7m });
    }

    // @BR-f15-import-giao-an-claude-015
    [Then(@"^món ""([^""]*)"" trong phase nháp tính theo macro của thư viện$")]
    public async Task UsesLibraryMacro(string name)
    {
        var item = (await import.OnlyCreatedAsync()).Menu.Meals.SelectMany(m => m.Items).First(i => i.Name == name);
        Assert.Equal(new MacroDto(130m, 28.2m, 0.3m, 2.7m), item.Per);
    }

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" với (reps|nghỉ|RIR|sets) ""([^""]*)""$")]
    public void ExerciseValue(string name, string field, string value) => import.FirstPhaseOnly().ExerciseNamed(name)[DoseFields[field]] = value;

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017
    [Then(@"^bài ""([^""]*)"" trong phase nháp có (reps|nghỉ|RIR|sets) (.+)$")]
    public async Task HasDose(string name, string field, string expected)
    {
        var row = (await import.OnlyCreatedAsync()).Sessions.SelectMany(s => s.Exercises).Single(e => e.Name == name);
        var actual = field switch
        {
            "reps" => row.Reps,
            "RIR" => row.Rir,
            "sets" => row.Sets.ToString(CultureInfo.InvariantCulture),
            _ => $"{row.RestSeconds.ToString(CultureInfo.InvariantCulture)} giây",
        };
        Assert.Equal(expected, actual);
    }

    // @BR-f15-import-giao-an-claude-017
    [Then(@"^(reps|nghỉ|RIR|sets) của bài ""([^""]*)"" cần coach xác nhận, gợi ý (.+)$")]
    public void DoseIssue(string field, string name, string suggestion)
    {
        var issue = Assert.Single(import.OkPreview().Issues, i => i.Kind == DoseFields[field] && i.Where.EndsWith(name, StringComparison.Ordinal));
        Assert.Equal(suggestion.Replace(" giây", "", StringComparison.Ordinal), issue.Suggestion);
        Assert.False(issue.Confirmed);
    }

    // @BR-f15-import-giao-an-claude-017
    [Given(@"^thư viện có bài ""([^""]*)"" với RIR mặc định (\d)-(\d)$")]
    public Task LibraryRir(string name, int low, int high) =>
        import.AddExerciseAsync(name, EquipmentOf(name), change: c => c with { RirMin = low, RirMax = high });

    // @BR-f15-import-giao-an-claude-017
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" với RIR để trống$")]
    public void BlankRir(string name) => import.FirstPhaseOnly().ExerciseNamed(name)["rir"] = "";

    // @BR-f15-import-giao-an-claude-017
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" với RIR để trống, gợi ý (\d)-(\d)$")]
    public async Task BlankRirWithLibraryDefault(string name, int low, int high)
    {
        await LibraryRir(name, low, high);
        BlankRir(name);
    }

    // @BR-f15-import-giao-an-claude-017
    [When(@"^coach import file đó cho học viên ""([^""]*)"", sửa RIR của ""([^""]*)"" thành (\S+)$")]
    public Task ImportWithRir(string student, string name, string rir)
    {
        import.Confirmations.Add((i => i.Kind == "rir" && i.Where.EndsWith(name, StringComparison.Ordinal), rir));
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-018 @BR-f15-import-giao-an-claude-019
    [Given(@"^thư viện có thực phẩm ""([^""]*)"" tính theo (gram|quả|muỗng|thìa|scoop)$")]
    public Task LibraryFoodUnit(string name, string unit) => import.AddFoodAsync(name, unit);

    // @BR-f15-import-giao-an-claude-018 @BR-f15-import-giao-an-claude-019
    [Given(@"^file giáo án Claude có món ""([^""]*)"" (?:với lượng|lượng) ""([^""]*)""$")]
    public void FoodQuantity(string food, string quantity) => FileMeal(food, quantity);

    // @BR-f15-import-giao-an-claude-018 @BR-f15-import-giao-an-claude-019
    [Then(@"^món ""([^""]*)"" trong phase nháp có lượng ([\d,]+) (gram|quả|muỗng|thìa|scoop)$")]
    public async Task HasQuantity(string food, string amount, string unit)
    {
        var item = (await import.OnlyCreatedAsync()).Menu.Meals.SelectMany(m => m.Items).Single(i => i.Name == food);
        Assert.Equal((FoodApi.Number(amount), FoodApi.Units[unit]), (item.Quantity, item.Unit));
    }

    // @BR-f15-import-giao-an-claude-019
    [Then(@"^lượng món ""([^""]*)"" cần coach xác nhận, gợi ý ([\d,]+) (gram|quả|muỗng|thìa|scoop)$")]
    public void QuantityIssue(string food, string amount, string unit)
    {
        var issue = Assert.Single(import.OkPreview().Issues, i => i.Kind == "quantity" && i.Where.EndsWith(food, StringComparison.Ordinal));
        Assert.Equal<(decimal, string?)>((FoodApi.Number(amount), FoodApi.Units[unit]),
            (decimal.Parse(issue.Suggestion!, CultureInfo.InvariantCulture), issue.Unit));
    }

    // @BR-f15-import-giao-an-claude-019
    [Given(@"^file giáo án Claude có món ""([^""]*)"" lượng ""([^""]*)"", gợi ý (?:[\d,]+) gram$")]
    public async Task FoodWithSuggestion(string food, string quantity)
    {
        await import.AddFoodAsync(food, "gram");
        FileMeal(food, quantity);
    }

    // @BR-f15-import-giao-an-claude-019
    [When(@"^coach import file đó cho học viên ""([^""]*)"", sửa lượng ""([^""]*)"" thành ([\d,]+) gram$")]
    public Task ImportFixingQuantity(string student, string food, string amount) => ImportWithQuantity(student, food, amount);

    // @BR-f15-import-giao-an-claude-019
    [When(@"^coach import file đó cho học viên ""([^""]*)"", nhập lượng ""([^""]*)"" là ([\d,]+) gram$")]
    public Task ImportEnteringQuantity(string student, string food, string amount) => ImportWithQuantity(student, food, amount);

    // @BR-f15-import-giao-an-claude-020
    [Given(@"^file giáo án Claude có buổi ""([^""]*)"" mã ""([^""]*)""$")]
    public void SessionCode(string session, string code) => import.FirstPhaseOnly().SessionNamed(session)["code"] = code;

    // @BR-f15-import-giao-an-claude-020 @BR-f15-import-giao-an-claude-021
    [Then(@"^phase nháp có buổi ""([^""]*)"" kiểu (.+)$")]
    public async Task SessionType(string session, string type) =>
        Assert.Equal(type, (await import.OnlyCreatedAsync()).Sessions.Single(s => s.Name == session).Type);

    // @BR-f15-import-giao-an-claude-021
    [Given(@"^file giáo án Claude có buổi mã ""([^""]*)""$")]
    public void UnknownCode(string code) => import.FirstPhaseOnly().SessionNamed("Pull 2")["code"] = code;

    // @BR-f15-import-giao-an-claude-021
    [Then(@"^kiểu buổi của buổi mã ""([^""]*)"" cần coach xác nhận, gợi ý (.+)$")]
    public void TypeIssue(string code, string suggestion)
    {
        var issue = Assert.Single(import.OkPreview().Issues, i => i.Kind == "type" && i.FileValue == code);
        Assert.Equal(suggestion == "không có kiểu" ? null : suggestion, issue.Suggestion);
    }

    // @BR-f15-import-giao-an-claude-021
    [Given(@"^file giáo án Claude có buổi ""([^""]*)"" mã ""([^""]*)"", gợi ý không có kiểu$")]
    public void RenamedSession(string session, string code)
    {
        var target = import.FirstPhaseOnly().SessionNamed("Pull 2");
        target["name"] = session;
        target["code"] = code;
        _renamedCode = code;
    }

    // @BR-f15-import-giao-an-claude-021
    [When(@"^coach import file đó cho học viên ""([^""]*)"", chọn kiểu (\S+) cho buổi đó$")]
    public Task ImportWithType(string student, string type)
    {
        var code = _renamedCode ?? throw new InvalidOperationException("Scenario chưa nêu buổi nào.");
        import.Confirmations.Add((i => i.Kind == "type" && i.FileValue == code, type));
        return import.ImportAsync(student);
    }

    private Task ImportWithQuantity(string student, string food, string amount)
    {
        var value = FoodApi.Number(amount).ToString(CultureInfo.InvariantCulture);
        import.Confirmations.Add((i => i.Kind == "quantity" && i.Where.EndsWith(food, StringComparison.Ordinal), value));
        return import.ImportAsync(student);
    }
}
```

- [ ] **Step 4: Chạy acceptance, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "FullyQualifiedName~Giao_An.Soan.ImportGiao&Category!=web&Category!=manual"`
Expected: PASS.

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: PASS (không `Ambiguous step definitions`).

- [ ] **Step 5: Commit**

```bash
git add features/giao-an/soan/import-giao-an-claude.feature backend/tests/Coaching.Acceptance/Steps/PlanImportLibrarySteps.cs
git commit -m "$(cat <<'EOF'
test(api): F15 T13 acceptance import — khớp thư viện, liều tập, lượng thực phẩm, kiểu buổi

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 14: Acceptance @api — chỉ tiêu, check-in, bổ sung, ghi chú, bữa, tất cả hoặc không (Rule 022–031)

**Files:**
- Create: `backend/tests/Coaching.Acceptance/Steps/PlanImportOutcomeSteps.cs`
- Modify: `features/giao-an/soan/import-giao-an-claude.feature` (xoá `@ignore @chua-lam-f15` của scenario `@api` thuộc Rule 022–031)

**Interfaces:**
- Consumes: Task 12 `PlanImportApi`, `PhaseApi.Student`; `ClaudePlan.SetTargets/ClearSupplementGroups/AddSupplementGroup/SupplementGroup/Exercise/Meal/SessionNamed/ExerciseNamed/ClearMeals/AddMeal`; `TargetDto`; `ExerciseApi.HideAsync`, `FoodApi.HideAsync/Number`; `LibraryNameKey.For`.
- Produces: binding cho mọi câu step của Rule 022–031 (`@api`).

- [ ] **Step 1: Bỏ đánh dấu chưa làm của Rule 022–031**

```bash
python -I - 22 23 24 25 26 27 28 29 30 31 <<'EOF'
import re, sys
rules = {int(a) for a in sys.argv[1:]}
path = 'features/giao-an/soan/import-giao-an-claude.feature'
with open(path, encoding='utf-8', newline='') as f:
    lines = f.read().split('\n')
out, rule = [], None
for line in lines:
    m = re.match(r'^  @(?:BR)-f15-import-giao-an-claude-(\d{3})$', line)
    if m:
        rule = int(m.group(1))
    if line == '    @ignore @chua-lam-f15' and rule in rules and (not out or out[-1] != '    @web'):
        continue
    out.append(line)
with open(path, 'w', encoding='utf-8', newline='') as f:
    f.write('\n'.join(out))
EOF
grep -c "^    @ignore @chua-lam-f15$" features/giao-an/soan/import-giao-an-claude.feature
```

Expected: `2` (chỉ còn hai scenario `@web`).

- [ ] **Step 2: Chạy acceptance, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "FullyQualifiedName~Giao_An.Soan.ImportGiao&Category!=web&Category!=manual"`
Expected: FAIL — `No matching step definition found` (vd. `file giáo án Claude có phase với chỉ tiêu bước chân "10,000–12,000", nước "3 lít", muối "5 gram"`).

- [ ] **Step 3: Tạo `backend/tests/Coaching.Acceptance/Steps/PlanImportOutcomeSteps.cs`**

```csharp
using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.TestSupport;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F15 — chỉ tiêu, check-in, bổ sung, ghi chú, bữa, tất cả hoặc không (Rule BR-f15-import-giao-an-claude-022…031).</summary>
[Binding]
public sealed class PlanImportOutcomeSteps(PlanImportApi import, PhaseApi phases, ExerciseApi exercises, FoodApi foods)
{
    private const string StrangeFood = "Thực phẩm lạ";

    private static readonly IReadOnlyDictionary<string, string> TargetFields = new Dictionary<string, string>
    {
        ["bước chân"] = "steps", ["nước"] = "water", ["muối"] = "salt",
    };

    private static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    {
        ["Trước tập"] = "PreWorkout", ["Sau tập"] = "PostWorkout", ["Vitamin"] = "Vitamin", ["Vi chất"] = "Micronutrient",
    };

    /// <summary>"12.000" (dấu chấm nhóm nghìn của living doc) → 12000.</summary>
    private static decimal Thousands(string text) =>
        decimal.Parse(text.Replace(".", "", StringComparison.Ordinal), NumberStyles.None, CultureInfo.InvariantCulture);

    // @BR-f15-import-giao-an-claude-022
    [Given(@"^file giáo án Claude có phase với chỉ tiêu bước chân ""([^""]*)"", nước ""([^""]*)"", muối ""([^""]*)""$")]
    public void Targets(string steps, string water, string salt) => import.FirstPhaseOnly().SetTargets(steps, water, salt);

    // @BR-f15-import-giao-an-claude-022
    [Then(@"^phase nháp có chỉ tiêu bước chân ([\d.]+)–([\d.]+) bước, nước ([\d,]+) lít, muối ([\d,]+) gram$")]
    public async Task HasTargets(string from, string to, string water, string salt)
    {
        var targets = (await import.OnlyCreatedAsync()).Targets;
        Assert.Equal(new TargetDto("Range", Thousands(from), Thousands(to)), targets.Steps);
        Assert.Equal(new TargetDto("Exact", FoodApi.Number(water), null), targets.Water);
        Assert.Equal(new TargetDto("Exact", FoodApi.Number(salt), null), targets.Salt);
    }

    // @BR-f15-import-giao-an-claude-022
    [Given(@"^file giáo án Claude có phase không có chỉ tiêu ngủ$")]
    public void NoSleepTarget()
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.Null(import.FirstPhaseOnly()["targets"]!["sleep"]);
    }

    // @BR-f15-import-giao-an-claude-022
    [Then(@"^phase nháp không có chỉ tiêu ngủ$")]
    public async Task HasNoSleepTarget() => Assert.Null((await import.OnlyCreatedAsync()).Targets.Sleep);

    // @BR-f15-import-giao-an-claude-023
    [Given(@"^file giáo án Claude có phase với chỉ tiêu (bước chân|nước|muối) ""([^""]*)""$")]
    public void OneTarget(string field, string value) => import.FirstPhaseOnly()["targets"]![TargetFields[field]] = value;

    // @BR-f15-import-giao-an-claude-023
    [Then(@"^chỉ tiêu (bước chân|nước|muối) cần coach xác nhận, gợi ý (.+)$")]
    public void TargetIssue(string field, string suggestion)
    {
        var issue = Assert.Single(import.OkPreview().Issues,
            i => i.Kind == "target" && i.Id.EndsWith("." + TargetFields[field], StringComparison.Ordinal));
        var range = Regex.Match(suggestion, @"^([\d.]+)–([\d.]+) bước$");
        var expected = suggestion == "để trống"
            ? null
            : range.Success
                ? $"{Thousands(range.Groups[1].Value).ToString(CultureInfo.InvariantCulture)}-{Thousands(range.Groups[2].Value).ToString(CultureInfo.InvariantCulture)}"
                : suggestion;
        Assert.Equal(expected, issue.Suggestion);
    }

    // @BR-f15-import-giao-an-claude-024
    [Then(@"^phase nháp yêu cầu check-in cân nặng, bước chân, giấc ngủ và mức tuân thủ$")]
    public async Task DefaultCheckIn() =>
        Assert.Equal(new[] { "Weight", "Steps", "Sleep", "Adherence" }, (await import.OnlyCreatedAsync()).CheckInMetrics.Select(m => m.Code));

    // @BR-f15-import-giao-an-claude-025
    [Given(@"^file giáo án Claude có thực phẩm bổ sung ""([^""]*)"" liều ""([^""]*)"" trong nhóm ""([^""]*)""$")]
    public void Supplement(string name, string dose, string title) =>
        import.FirstPhaseOnly().ClearSupplementGroups().AddSupplementGroup(ClaudePlan.SupplementGroup(title, (name, dose)));

    // @BR-f15-import-giao-an-claude-025
    [Then(@"^phase nháp có thực phẩm bổ sung ""([^""]*)"" liều ""([^""]*)"" thuộc nhóm (.+)$")]
    public async Task HasSupplement(string name, string dose, string group)
    {
        var supplement = Assert.Single((await import.OnlyCreatedAsync()).Supplements);
        Assert.Equal<(string, string?, string)>((name, dose, Groups[group]), (supplement.Name, supplement.Dose, supplement.Group));
    }

    // @BR-f15-import-giao-an-claude-026
    [Given(@"^file giáo án Claude có thực phẩm bổ sung ""([^""]*)"" trong nhóm ""([^""]*)""$")]
    public void SupplementWithoutDose(string name, string title) => Supplement(name, "1 serving", title);

    // @BR-f15-import-giao-an-claude-026
    [When(@"^coach import file đó cho học viên ""([^""]*)"", chọn nhóm (.+) cho ""([^""]*)""$")]
    public Task ImportWithGroup(string student, string group, string name)
    {
        var code = Groups[group];
        import.Confirmations.Add((i => i.Kind == "group" && i.Where.Contains(name, StringComparison.Ordinal), code));
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-026
    [Then(@"^phase nháp có thực phẩm bổ sung ""([^""]*)"" thuộc nhóm (.+)$")]
    public async Task SupplementGroup(string name, string group) =>
        Assert.Equal(Groups[group], (await import.OnlyCreatedAsync()).Supplements.Single(s => s.Name == name).Group);

    // @BR-f15-import-giao-an-claude-027
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" với ghế ""([^""]*)"", kiểu cầm ""([^""]*)"", ghi chú ""([^""]*)""$")]
    public void ExerciseNotes(string name, string bench, string grip, string note) =>
        import.FirstPhaseOnly().SessionNamed("Push")["exercises"] =
            new JsonArray(ClaudePlan.Exercise($"A. {name}", "Dumbbell", bench: bench, grip: grip, note: note));

    // @BR-f15-import-giao-an-claude-027
    [Then(@"^bài ""([^""]*)"" trong phase nháp có ghi chú ""([^""]*)""$")]
    public async Task HasNote(string name, string note) =>
        Assert.Equal(note, (await import.OnlyCreatedAsync()).Sessions.SelectMany(s => s.Exercises).Single(e => e.Name == name).Note);

    // @BR-f15-import-giao-an-claude-027
    [Given(@"^file giáo án Claude có bài ""([^""]*)"" với ghi chú gộp dài (\d+) ký tự$")]
    public void LongNote(string name, int length) => import.FirstPhaseOnly().ExerciseNamed(name)["note"] = new string('n', length);

    // @BR-f15-import-giao-an-claude-027
    [Then(@"^ghi chú bài ""([^""]*)"" cần coach xác nhận, gợi ý 500 ký tự đầu$")]
    public void NoteIssue(string name)
    {
        var issue = Assert.Single(import.OkPreview().Issues, i => i.Kind == "note" && i.Where.EndsWith(name, StringComparison.Ordinal));
        Assert.Equal(issue.FileValue![..500], issue.Suggestion);
    }

    // @BR-f15-import-giao-an-claude-028
    [Given(@"^file giáo án Claude có thực đơn ""([^""]*)"" không ghi giờ và ""([^""]*)"" (\d\d:\d\d)–(\d\d:\d\d)$")]
    public void Meals(string untimed, string timed, string start, string end) =>
        import.FirstPhaseOnly().ClearMeals()
            .AddMeal(ClaudePlan.Meal(untimed, "", "", ("25 gram", "Hạnh nhân")))
            .AddMeal(ClaudePlan.Meal(timed, start, end, ("150 gram", "Cơm trắng")));

    // @BR-f15-import-giao-an-claude-028
    [Then(@"^thực đơn phase nháp có bữa ""([^""]*)"" không có giờ và bữa ""([^""]*)"" (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task HasMeals(string untimed, string timed, string start, string end) =>
        Assert.Equal(new (string, string?, string?)[] { (untimed, null, null), (timed, start, end) },
            (await import.OnlyCreatedAsync()).Menu.Meals.Select(m => (m.Name, m.StartTime, m.EndTime)));

    // @BR-f15-import-giao-an-claude-029
    [Given(@"^coach có file giáo án Claude với ""([^""]*)"" đã xử lý xong$")]
    public void FirstPhaseReady(string name)
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.Equal(name, import.File.PhaseNames()[0]);
    }

    // @BR-f15-import-giao-an-claude-029
    [Given(@"^""([^""]*)"" còn (một tên thực phẩm chưa khớp chưa xử lý|một lượng thực phẩm chưa xác nhận|một kiểu buổi chưa xác nhận|một nhóm bổ sung chưa chọn)$")]
    public void PhaseStillOpen(string name, string item)
    {
        var phase = import.File.Phases.Single(p => p["name"]!.GetValue<string>() == name);
        switch (item)
        {
            case "một tên thực phẩm chưa khớp chưa xử lý":
                import.NotInLibrary.Add(StrangeFood);
                phase.AddMeal(ClaudePlan.Meal("Meal 2", "", "", ("100 gram", StrangeFood)));
                break;
            case "một lượng thực phẩm chưa xác nhận":
                phase.AddMeal(ClaudePlan.Meal("Meal 2", "", "", ("80-90 gram", "Cơm trắng")));
                break;
            case "một kiểu buổi chưa xác nhận":
                phase.SessionNamed("Upper 1")["code"] = "UPPER 1";
                break;
            default:
                phase.AddSupplementGroup(ClaudePlan.SupplementGroup("Intra-workout", ("BCAA", "5 gram")));
                break;
        }
    }

    // @BR-f15-import-giao-an-claude-029
    [Then(@"^import bị từ chối, nêu mục chưa xử lý của ""([^""]*)""$")]
    public void RejectedWithOpenItems(string name)
    {
        var problem = import.Problem(HttpStatusCode.BadRequest, "planimport.unresolved");
        var index = import.File.PhaseNames().ToList().IndexOf(name);
        var pending = problem.GetProperty("pending").EnumerateArray().Select(e => e.GetString()!).ToList();
        var unmatched = problem.GetProperty("unmatched").EnumerateArray().Select(e => e.GetString()!).ToList();
        Assert.NotEmpty(pending.Concat(unmatched));
        Assert.All(pending, id => Assert.StartsWith($"p{index}.", id, StringComparison.Ordinal));
        Assert.All(unmatched, key => Assert.Equal(LibraryNameKey.For(StrangeFood), key));
    }

    // @BR-f15-import-giao-an-claude-030
    [Given(@"^coach đã nạp file giáo án Claude có bài ""([^""]*)"" và món ""([^""]*)"" khớp thư viện$")]
    public async Task LoadedWithMatches(string exercise, string food)
    {
        import.File = ClaudePlanHtml.Standard();
        import.FirstPhaseOnly();
        await import.EnsureLibraryAsync();
        Assert.Equal(HttpStatusCode.OK, (await import.PreviewAsync(phases.Student)).StatusCode);
        var preview = import.OkPreview().Phases[0];
        Assert.Contains(preview.Sessions.SelectMany(s => s.Exercises), e => e.LibraryName == exercise);
        Assert.Contains(preview.Meals.SelectMany(m => m.Items), i => i.LibraryName == food);
    }

    // @BR-f15-import-giao-an-claude-030
    [Given(@"^sau đó bài ""([^""]*)"" và thực phẩm ""([^""]*)"" bị ẩn trong thư viện$")]
    public async Task HiddenAfterPreview(string exercise, string food)
    {
        await exercises.HideAsync(exercise);
        await foods.HideAsync(food);
    }

    // @BR-f15-import-giao-an-claude-030
    [Then(@"^import bị từ chối, báo cả ""([^""]*)"" và ""([^""]*)"" không còn trong thư viện$")]
    public void LibraryChanged(string first, string second)
    {
        var names = import.Problem(HttpStatusCode.BadRequest, "planimport.library_changed")
            .GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).ToList();
        Assert.Contains(first, names);
        Assert.Contains(second, names);
    }

    // @BR-f15-import-giao-an-claude-031
    [Given(@"^coach có file giáo án Claude có phase tên dài (\d+) ký tự và (\d+) tuần$")]
    public void LongNameManyWeeks(int length, int weeks)
    {
        import.File = ClaudePlanHtml.Standard();
        var phase = import.FirstPhaseOnly();
        phase["name"] = new string('P', length);
        phase["weeks"] = weeks;
    }

    // @BR-f15-import-giao-an-claude-031
    [Then(@"^import bị từ chối, báo cả tên phase quá 100 ký tự và số tuần ngoài 1–52$")]
    public void Violations()
    {
        var codes = import.Problem(HttpStatusCode.BadRequest, "planimport.invalid_content")
            .GetProperty("violations").EnumerateArray().Select(v => v.GetProperty("code").GetString()).ToList();
        Assert.Contains("phase.name_too_long", codes);
        Assert.Contains("phase.weeks_out_of_range", codes);
    }
}
```

- [ ] **Step 4: Chạy acceptance, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "FullyQualifiedName~Giao_An.Soan.ImportGiao&Category!=web&Category!=manual"`
Expected: PASS (mọi scenario `@api` của F15).

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: PASS (cả suite, không `Ambiguous step definitions`).

- [ ] **Step 5: Commit**

```bash
git add features/giao-an/soan/import-giao-an-claude.feature backend/tests/Coaching.Acceptance/Steps/PlanImportOutcomeSteps.cs
git commit -m "$(cat <<'EOF'
test(api): F15 T14 acceptance import — chỉ tiêu, check-in, bổ sung, ghi chú, bữa, tất cả hoặc không

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 15: E2E @web — phase chọn sẵn và ngày bắt đầu gợi ý

**Files:**
- Create: `frontend/e2e/support/claude-plan.ts`
- Modify: `frontend/e2e/support/world.ts`
- Create: `frontend/e2e/steps/phase-import.steps.ts`
- Modify: `features/giao-an/soan/import-giao-an-claude.feature` (xoá 2 dòng `@ignore @chua-lam-f15` còn lại của scenario `@web`)

**Interfaces:**
- Consumes: Task 11 UI (link "Import file Claude", heading "Import giáo án Claude", label "Chọn file .html", checkbox tên phase, label "Ngày bắt đầu phase đầu"); step e2e sẵn có `coach {string} đã đăng nhập` (student-profile.steps.ts) và `học viên {string} đang coaching` (phase-clone.steps.ts — ghi `world.cloneStudents`).
- Produces: `claudePlanHtml(phases: { name: string; weeks: number }[], startDate?: string): ClaudePlanFile`; world `claudePlan`, `claudePlanPhases`; step `coach có file giáo án Claude với hai phase {string} và {string}`, `coach có file giáo án Claude ghi ngày bắt đầu dd/MM/yyyy`, `coach nạp file đó cho học viên {string}`, `cả hai phase đều đang được chọn để import`, `ngày bắt đầu được gợi ý là dd/MM/yyyy`.

- [ ] **Step 1: Bỏ đánh dấu chưa làm của 2 scenario @web**

```bash
python -I - <<'EOF'
path = 'features/giao-an/soan/import-giao-an-claude.feature'
with open(path, encoding='utf-8', newline='') as f:
    lines = f.read().split('\n')
with open(path, 'w', encoding='utf-8', newline='') as f:
    f.write('\n'.join(l for l in lines if l != '    @ignore @chua-lam-f15'))
EOF
grep -c "chua-lam-f15" features/giao-an/soan/import-giao-an-claude.feature
```

Expected: `0`.

- [ ] **Step 2: Chạy dry-run, xác nhận đỏ**

Run: `cd frontend && npm run e2e -- --dry-run`
Expected: FAIL — 2 scenario F15 có step `undefined` (`coach có file giáo án Claude với hai phase …`, `coach nạp file đó cho học viên …`, `cả hai phase đều đang được chọn để import`, `coach có file giáo án Claude ghi ngày bắt đầu 10/11/2026`, `ngày bắt đầu được gợi ý là 10/11/2026`).

- [ ] **Step 3: Tạo `frontend/e2e/support/claude-plan.ts`**

```ts
/**
 * F15 — trang HTML giáo án Claude cho e2e: khối <script type="application/json" id="plan"> rút gọn (tên học viên giả, không ảnh base64),
 * mỗi phase một buổi "Pull" xếp thứ Hai.
 */
export interface ClaudePlanFile {
  name: string;
  mimeType: string;
  buffer: Buffer;
}

export function claudePlanHtml(phases: { name: string; weeks: number }[], startDate = '2026-11-10'): ClaudePlanFile {
  const plan = {
    mode: 'client',
    client: { name: 'Nguyễn Văn Mẫu', startDate, totalWeeks: 4, package: '20', level: 'Trung cấp (1–3 năm)' },
    glossary: [{ category: 'Cơ bản', terms: [['RIR', 'Reps in reserve', 'Số rep còn lại']] }],
    phases: phases.map((p, i) => ({
      name: p.name,
      short: `Phase ${i + 1}`,
      weeks: p.weeks,
      n: 1,
      target: 'Recomposition',
      schedule: { days: [`p${i}_s1`, null, null, null, null, null, null], note: 'Tập 1 buổi/tuần.' },
      sessions: [{
        key: `p${i}_s1`, code: 'PULL', name: 'Pull', title: 'Buổi 1 — PULL', muscles: 'Back',
        exercises: [{ name: 'A. Rack Pull', option: 'Barbell', sets: 3, reps: '8–10', rir: '2', rpe: '8', rest: '120s', bench: '', grip: '', note: '', video: '' }],
      }],
      targets: { steps: '10,000–12,000', water: '3 lít', salt: '5 gram' },
      nutrition: { title: 'Thực đơn', meals: [], expectedTotal: [0, 0, 0, 0], suppGroups: [] },
    })),
  };
  const json = JSON.stringify(plan).replace(/</g, '\\u003c');
  const html = '<!doctype html><html lang="vi"><head><meta charset="utf-8"><title>Giáo án · Nguyễn Văn Mẫu</title></head><body>'
    + `<div id="root"></div><script type="application/json" id="plan">${json}</script></body></html>`;
  return { name: 'giao-an-claude.html', mimeType: 'text/html', buffer: Buffer.from(html, 'utf8') };
}
```

- [ ] **Step 4: Thêm trạng thái vào `frontend/e2e/support/world.ts`**

(a) Ngay dưới dòng `import type { ImportedLearner, ImportFile, ImportResultBody, SkippedLine } from '../steps/import.steps';`, thêm:

```ts
import type { ClaudePlanFile } from './claude-plan';
```

(b) Ngay dưới dòng `  studentPlan: { phaseId: string; phaseName: string; sessionName: string } | null = null;`, thêm:

```ts
  /** F15: file giáo án Claude dựng trong scenario + tên các phase trong file. */
  claudePlan: ClaudePlanFile | null = null;
  claudePlanPhases: string[] = [];
```

- [ ] **Step 5: Tạo `frontend/e2e/steps/phase-import.steps.ts`**

```ts
import { Given, Then, When } from '@cucumber/cucumber';
import { claudePlanHtml } from '../support/claude-plan';
import { ADMIN_URL } from '../support/env';
import { expect } from '../support/expect';
import { E2EWorld } from '../support/world';

/**
 * F15 — import giáo án Claude (@ADR-f15-import-giao-an-claude-009). Học viên của scenario do step "học viên {string} đang coaching"
 * (phase-clone.steps.ts) tạo qua API và ghi vào `world.cloneStudents`.
 */
const DEFAULT_PHASES = ['Phase 2: Accumulation 2', 'Phase 3: Intensification 1'];

function useFile(world: E2EWorld, phases: string[], startDate = '2026-11-10'): void {
  world.claudePlanPhases = phases;
  world.claudePlan = claudePlanHtml(phases.map((name) => ({ name, weeks: 4 })), startDate);
}

// @BR-f15-import-giao-an-claude-006 (Given)
Given('coach có file giáo án Claude với hai phase {string} và {string}', function (this: E2EWorld, first: string, second: string) {
  useFile(this, [first, second]);
});

// @BR-f15-import-giao-an-claude-008 (Given)
Given(/^coach có file giáo án Claude ghi ngày bắt đầu (\d\d)\/(\d\d)\/(\d{4})$/,
  function (this: E2EWorld, day: string, month: string, year: string) {
    useFile(this, DEFAULT_PHASES, `${year}-${month}-${day}`);
  });

// @ADR-f15-import-giao-an-claude-009: danh sách phase → "Import file Claude" → chọn file → chờ bản xem trước
When('coach nạp file đó cho học viên {string}', async function (this: E2EWorld, fullName: string) {
  const studentId = this.cloneStudents[fullName];
  if (!studentId) throw new Error(`Scenario chưa tạo học viên "${fullName}".`);
  await this.page.goto(`${ADMIN_URL}/hoc-vien/${studentId}/giao-an`);
  await this.page.getByRole('link', { name: 'Import file Claude', exact: true }).click();
  await expect(this.page.getByRole('heading', { name: 'Import giáo án Claude', level: 1 })).toBeVisible();
  const [response] = await Promise.all([
    this.page.waitForResponse((r) => r.url().endsWith('/phase-imports/preview') && r.request().method() === 'POST'),
    this.page.getByLabel('Chọn file .html').setInputFiles(this.claudePlan!),
  ]);
  expect(response.status()).toBe(200);
});

// @BR-f15-import-giao-an-claude-006: mặc định mọi phase của file đều được chọn
Then('cả hai phase đều đang được chọn để import', async function (this: E2EWorld) {
  expect(this.claudePlanPhases).toHaveLength(2);
  for (const name of this.claudePlanPhases) {
    await expect(this.page.getByRole('checkbox', { name, exact: true })).toBeChecked();
  }
});

// @BR-f15-import-giao-an-claude-008: ngày gợi ý = ngày bắt đầu ghi trong file
Then(/^ngày bắt đầu được gợi ý là (\d\d)\/(\d\d)\/(\d{4})$/, async function (this: E2EWorld, day: string, month: string, year: string) {
  await expect(this.page.getByLabel('Ngày bắt đầu phase đầu')).toHaveValue(`${year}-${month}-${day}`);
});
```

- [ ] **Step 6: Chạy dry-run, xác nhận xanh**

Run: `cd frontend && npm run e2e -- --dry-run`
Expected: PASS — không có step `undefined` hay `ambiguous`; 2 scenario F15 nằm trong danh sách (trạng thái `skipped` do dry-run). E2E thật chạy trên CI (compose).

Run: `cd frontend && npx ng test admin --watch=false && npx ng build admin`
Expected: PASS + build thành công.

- [ ] **Step 7: Kiểm truy vết**

Run: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-23-f15-import-giao-an-claude`
Expected: mọi `@BR-f15-import-giao-an-claude-001…031` và `@ADR-f15-import-giao-an-claude-001…009` có trong code + test; exit 0.

- [ ] **Step 8: Commit**

```bash
git add features/giao-an/soan/import-giao-an-claude.feature frontend/e2e/support/claude-plan.ts frontend/e2e/support/world.ts \
  frontend/e2e/steps/phase-import.steps.ts
git commit -m "$(cat <<'EOF'
test(admin-web): F15 T15 e2e import giáo án Claude — phase chọn sẵn, ngày gợi ý

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

## Self-Review

- **Spec coverage:** BR-001…004 → Task 1; BR-005 → Task 8 (+ chặn lại ở Task 9); BR-006, 008, 009, 010, 011, 014 → Task 6; BR-007, 015, 029, 030 → Task 9; BR-012, 013 → Task 4; BR-016, 017, 020, 021, 027 → Task 2; BR-018, 019, 022, 023, 025, 026, 028 → Task 3; BR-024 → Task 7; BR-031 → Task 5. NFR-001 → Task 1 (reader chỉ đọc dữ liệu) + Task 11 (binding, không innerHTML); NFR-002 → Task 8 (học viên coach khác 404, AdminOnly 403, thư viện của coach); NFR-003 → Task 4 (3 truy vấn) — đo p95 bằng file mẫu 5 MB ở Manual verification của tech-design. Living doc: 52 scenario `@api` → Task 12/13/14; 2 scenario `@web` → Task 15.
- **Placeholder scan:** không có TBD/TODO; mọi bước sửa code có code đầy đủ hoặc khối thay thế nguyên văn.
- **Type consistency:** `ImportReading`, `PlanImportDecisions` (+ `PlanImportExerciseChoice/FoodChoice/Confirmation`), `PlanImportAnalysis.Selected/Pending/LibraryChanged`, `AnalyzedPhase.View/Command`, `ImportLibraryIndex.ExerciseKey/FoodKey/MatchExercise/MatchFood/VisibleExercise/VisibleFood/ExerciseName/FoodName`, `ClaudePlanHtml.Exercises/FoodsWithUnits/PhaseNames`, `ClaudePlan.FileVideo` dùng thống nhất giữa Task 1–15; TS `PlanImportPreview`, `ImportIssue`, `ImportUnmatched`, `PlanImportDecisions` thống nhất giữa Task 10, 11.
- **UI marking:** Task 11 là task `[UI]` duy nhất, màn "Import giáo án Claude" + "Danh sách phase" lấy từ tech-design §3 "Thiết kế giao diện (UI)". Task 15 (e2e) chỉ thêm test, không đổi giao diện.
- **Ownership:** mỗi `@BR-f15-import-giao-an-claude-001…031` và `@ADR-f15-import-giao-an-claude-001…009` có đúng một dòng Owns (kiểm bằng `check-plan-ownership`).
