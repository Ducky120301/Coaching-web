---
doc-id: 2026-11-30-f04-thu-vien-thuc-pham
status: ready
---

# F04 — Thư viện thực phẩm: Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). User mark Ready sau khi review.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Coach có thư viện thực phẩm riêng (thêm, sửa, ẩn, xoá, tìm, lọc; nhóm macro, đơn vị tính, số liệu dinh dưỡng) để thực đơn ở F05 chọn món (BR-f04-thu-vien-thuc-pham-001→014).

**Architecture:** Aggregate `Food` theo coach, chặn trùng bằng `NameKey` chuẩn hoá (hàm dùng chung `LibraryNameKey`) + unique index, nhóm/đơn vị là enum cố định, số liệu là value object 4 số `decimal(9,2)` có đủ hoặc trống cả 4. Xoá đi qua điểm cắm `IFoodUsage` (P1 luôn "chưa dùng", F05 nối vào). Web admin thêm màn Thư viện thực phẩm (bảng đầy đủ, khung `AdThuVien`) và màn Thêm/Sửa; 95 thực phẩm của coach nạp sẵn ở mọi môi trường.

**Tech Stack:** .NET 10, EF Core 10, Liquibase 4.33.0, Reqnroll.xUnit, Testcontainers.MsSql · Angular 22 (zoneless), Vitest · @cucumber/cucumber + Playwright.

## Global Constraints

- Làm trên nhánh `main`, không worktree (quyết định của user). Không push.
- Dependency rule: `Api → Application → Domain`; `Infrastructure → Application, Domain`; Domain không tham chiếu EF/ASP.NET.
- Không gọi `DateTime.Now`/`DateTime.UtcNow` trong Domain/Application; thời gian qua `IClock`.
- Schema chỉ đổi qua Liquibase `database/changelog/v0.6.0/`; KHÔNG dùng `dotnet ef migrations`. Không thêm package mới.
- Tên thực phẩm bắt buộc, ≤ 100 ký tự sau khi bỏ khoảng trắng đầu/cuối.
- Trùng thực phẩm chỉ theo tên trong thư viện của coach, kể cả thực phẩm đang ẩn và bất kể đơn vị tính; bỏ qua hoa/thường, dấu tiếng Việt, khoảng trắng thừa, kiểu dấu gạch (‐ - – —).
- 6 nhóm cố định: Đạm, Tinh bột, Chất béo, Trái cây, Rau, Khác (`Protein, Carb, Fat, Fruit, Vegetable, Other`). 5 đơn vị cố định: gram, quả, scoop, muỗng, thìa (`Gram, Piece, Scoop, Spoon, Teaspoon`). Coach không thêm nhóm/đơn vị.
- Số liệu (kcal, Carb, Fat, Protein): món gram tính trên 100g, đơn vị khác tính trên 1 đơn vị; mỗi số ≥ 0, tối đa 2 chữ số thập phân, không chặn tối đa; có đủ cả 4 hoặc trống cả 4 (không tính macro); kcal lưu đúng số nhập, không tự tính.
- Thực phẩm đã ẩn: không có trong danh sách/tìm mặc định; xem được khi chọn "Đã ẩn". Xoá thực phẩm đang được dùng (qua `IFoodUsage`) → 409 `food.in_use`.
- Mã lỗi và câu chữ theo bảng API Contracts của tech-design, nguyên văn.
- 95 thực phẩm prototype (theo Phụ lục tech-design, `foods.seed.json`) là thư viện thật của coach: nạp ở mọi môi trường, chỉ khi thư viện của coach trống và chưa có dấu đã nạp (không nạp lại, không ghi đè); host test tắt bằng `Seed:FoodLibrary=false`.
- `NFR-f04-thu-vien-thuc-pham-001`: danh sách/tìm/lọc p95 < 500 ms với 500 thực phẩm (kiểm tay ở Task 8). `NFR-f04-thu-vien-thuc-pham-002`: AdminOnly, lọc theo `CoachId`, học viên 403.
- Route admin tiếng Việt: `/thu-vien/thuc-pham`, `/thu-vien/thuc-pham/moi`, `/thu-vien/thuc-pham/:id/sua`; rail có mục riêng "Thư viện thực phẩm" ngay dưới "Thư viện bài tập".
- FE: prototype chưa có màn này — dựng theo khung `AdThuVien` (H1 46px) và form kiểu `AdTaoHoSo` như F03, theo mục "Thiết kế giao diện (UI)" của tech-design (PO duyệt: bảng đầy đủ, không aside). Số liệu hiển thị 1 chữ số thập phân, dấu phẩy, "—" khi không tính macro. Breakpoint 880px; không hard-code màu; kiểm ở 390px và 1280px.
- Living doc `features/thu-vien/thuc-pham/thu-vien-thuc-pham.feature` đã chốt — KHÔNG sửa. `@api` chạy Reqnroll, `@web` chạy CucumberJS, `@manual` không chạy.
- `reqnroll.json` `missingOrPendingStepsOutcome: Error`: scenario của task sau fail `MissingStepDefinition` cho tới khi được bind; mọi lỗi khác phải sửa.
- Annotation truy vết: `// @BR-f04-thu-vien-thuc-pham-<số>` / `// @ADR-f04-thu-vien-thuc-pham-<số>` tại code thực thi và trên test (SQL `-- @…`, TS `// @…`).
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
| 1 | Prefactor: `ExerciseNameKey` → `LibraryNameKey` dùng chung | ADR-002 |
| 2 | Thực phẩm: schema v0.6.0, thêm/xem/sửa, chặn trùng, tên/nhóm/đơn vị, phiên bản | BR-001–004, 013, 014; ADR-001, 003 |
| 3 | Số liệu dinh dưỡng | BR-005–007, 012; ADR-004 |
| 4 | Ẩn, bỏ ẩn, xoá + điểm cắm "đang dùng" | BR-008, 009; ADR-005 |
| 5 | Danh sách, tìm, lọc + nạp 95 thực phẩm | BR-010, 011; ADR-006 |
| 6 | [UI] Thư viện thực phẩm | — |
| 7 | [UI] Thêm / Sửa thực phẩm | — |
| 8 | e2e `@web` + CLAUDE.md | — |

---

### Task 1: Prefactor — `ExerciseNameKey` → `LibraryNameKey` dùng chung (`Coaching.Domain/Common`)

**Files:**
- Create: `backend/src/Coaching.Domain/Common/LibraryNameKey.cs`
- Delete: `backend/src/Coaching.Domain/Exercises/ExerciseNameKey.cs`
- Modify (thuần đổi tên, không đổi hành vi): `backend/src/Coaching.Domain/Exercises/Exercise.cs`, `backend/src/Coaching.Domain/Exercises/ExerciseCategory.cs`, `backend/src/Coaching.Domain/Exercises/ExerciseFilter.cs`, `backend/src/Coaching.Application/Exercises/Queries/ListExercises.cs`
- Test (Create): `backend/tests/Coaching.Domain.Tests/Common/LibraryNameKeyTests.cs`
- Test (Modify — thuần đổi tên): `backend/tests/Coaching.Domain.Tests/Exercises/ExerciseCatalogTests.cs`, `backend/tests/Coaching.Domain.Tests/Exercises/ExerciseTests.cs` (comment), `backend/tests/Coaching.Api.IntegrationTests/Exercises/ExerciseLibrarySeedTests.cs`, `backend/tests/Coaching.Acceptance/Steps/ExerciseCategorySteps.cs`
- Living docs bind: không có scenario mới (prefactor). KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes: `Coaching.Domain.Students.SearchText.Normalize(string?)` (F02); `ExerciseNameKey.For` (F03, bị xoá).
- Produces: `namespace Coaching.Domain.Common; public static class LibraryNameKey { public static string For(string? name); }` — hành vi giống hệt `ExerciseNameKey.For` (bỏ dấu, `đ → d`, lowercase, trim, gộp khoảng trắng, mọi kiểu gạch `‐ ‑ ‒ – — ― −` → `-`). Task 2 (`Food.Rename`) và Task 5 (`ListFoodsHandler`, `FoodLibrarySeeder` test) dùng.

**Owns:** `@ADR-f04-thu-vien-thuc-pham-002`

Ghi chú: toàn bộ test F03 phải xanh nguyên, chỉ đổi tên lời gọi `ExerciseNameKey.For` → `LibraryNameKey.For` (9 file như ADR-002 tính, gồm file bị xoá). Lane `@api` của `thu-vien-thuc-pham.feature` đã có trong repo (living doc đã commit) nên ngay từ Task 1 suite backend có 29 scenario F04 fail `No matching step definition found` (interim rule).

- [ ] **Step 1: Viết test `LibraryNameKey` + đổi tên lời gọi trong test F03 (đỏ vì chưa có kiểu)**

`backend/tests/Coaching.Domain.Tests/Common/LibraryNameKeyTests.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Tests.Common;

public sealed class LibraryNameKeyTests
{
    // @ADR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-002: một định nghĩa "trùng tên" cho mọi thư viện —
    // hoa/thường, dấu tiếng Việt, khoảng trắng thừa, kiểu dấu gạch không làm khác khoá
    [Theory]
    [InlineData("Ức gà (cân sống)", "uc ga (can song)")]
    [InlineData("uc ga (CÂN  SỐNG)", "uc ga (can song)")]
    [InlineData("  Ức   gà (cân sống) ", "uc ga (can song)")]
    [InlineData("Cá ngừ – hộp", "ca ngu - hop")]
    [InlineData("ca ngu - hop", "ca ngu - hop")]
    [InlineData("Cá ngừ — hộp", "ca ngu - hop")]
    [InlineData("Cá ngừ ‐ hộp", "ca ngu - hop")]
    [InlineData("Đậu hũ", "dau hu")]
    [InlineData("Ép ngực", "ep nguc")]
    [InlineData("T–Bar Row", "t-bar row")]
    [InlineData("Lat\tPulldown", "lat pulldown")]
    public void ADR002_Library_name_key_ignores_case_marks_extra_spaces_and_dash_style(string name, string key) =>
        Assert.Equal(key, LibraryNameKey.For(name));

    // @ADR-f04-thu-vien-thuc-pham-002
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ADR002_Library_name_key_of_blank_is_empty(string? name) => Assert.Equal(string.Empty, LibraryNameKey.For(name));

    // @ADR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-002: tên khác nhau thật sự cho khoá khác nhau
    [Theory]
    [InlineData("Khoai lang luộc (cân chín)", "Khoai lang (cân sống)")]
    [InlineData("Cơm trắng", "Cơm gạo lứt (cân chín)")]
    public void ADR002_Different_names_have_different_keys(string first, string second) =>
        Assert.NotEqual(LibraryNameKey.For(first), LibraryNameKey.For(second));
}
```

`backend/tests/Coaching.Domain.Tests/Exercises/ExerciseCatalogTests.cs` — 2 chỗ (file đã `using Coaching.Domain.Common;`):
```csharp
    public void ADR002_Name_key_ignores_case_marks_extra_spaces_and_dash_style(string name, string key) =>
        Assert.Equal(key, LibraryNameKey.For(name));
```
```csharp
    public void ADR002_Name_key_of_blank_is_empty(string? name) => Assert.Equal(string.Empty, LibraryNameKey.For(name));
```

`backend/tests/Coaching.Domain.Tests/Exercises/ExerciseTests.cs` — dòng comment 18:
```csharp
    // @ADR-f03-thu-vien-bai-tap-001 @BR-f03-thu-vien-bai-tap-002: tên đã trim; NameKey/SearchKey theo LibraryNameKey; bài mới chưa ẩn, chưa có video/liều/hướng dẫn
```

`backend/tests/Coaching.Api.IntegrationTests/Exercises/ExerciseLibrarySeedTests.cs` — thêm `using Coaching.Domain.Common;` (sau `using Coaching.Application.Exercises.Queries;`) và dòng 53:
```csharp
        Assert.Equal(99, seeds.Select(s => (LibraryNameKey.For(s.Name), s.Equipment)).Distinct().Count());
```

`backend/tests/Coaching.Acceptance/Steps/ExerciseCategorySteps.cs` — thêm `using Coaching.Domain.Common;` (trước `using Coaching.Domain.Exercises;`) và trong `MuscleGroupDuplicate`:
```csharp
        var sameKey = (await catalog.GetAsync()).MuscleGroups
            .Where(c => LibraryNameKey.For(c.Name) == LibraryNameKey.For(existing))
            .Select(c => c.Name)
            .ToList();
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Common.LibraryNameKeyTests"`
Expected: FAIL — build error `CS0103: The name 'LibraryNameKey' does not exist in the current context` (LibraryNameKeyTests.cs, ExerciseCatalogTests.cs).

- [ ] **Step 3: Tạo `LibraryNameKey`, xoá `ExerciseNameKey`, đổi lời gọi trong src**

`backend/src/Coaching.Domain/Common/LibraryNameKey.cs`:
```csharp
using System.Text;
using Coaching.Domain.Students;

namespace Coaching.Domain.Common;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-002 (chuyển từ ExerciseNameKey — @ADR-f03-thu-vien-bai-tap-002): một định nghĩa "trùng tên" cho
/// mọi thư viện của coach — SearchText.Normalize (bỏ dấu, đ → d, lowercase, trim) + đồng nhất mọi kiểu dấu gạch
/// (‐ ‑ ‒ – — ― −) thành "-" + gộp khoảng trắng liên tiếp thành một.
/// Dùng cho Exercise.NameKey/SearchKey, ExerciseCategory.NameKey và Food.NameKey/SearchKey.
/// </summary>
public static class LibraryNameKey
{
    public static string For(string? name)
    {
        var normalized = SearchText.Normalize(name);
        var builder = new StringBuilder(normalized.Length);
        var pendingSpace = false;
        foreach (var c in normalized)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }
            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }
            builder.Append(IsDash(c) ? '-' : c);
        }
        return builder.ToString();
    }

    private static bool IsDash(char c) => c is '‐' or '‑' or '‒' or '–' or '—' or '―' or '−';
}
```

Xoá file: `git rm backend/src/Coaching.Domain/Exercises/ExerciseNameKey.cs`

`backend/src/Coaching.Domain/Exercises/Exercise.cs` — trong `Rename` (file đã `using Coaching.Domain.Common;`):
```csharp
        Name = trimmed;
        NameKey = LibraryNameKey.For(trimmed);
        SearchKey = NameKey;
```

`backend/src/Coaching.Domain/Exercises/ExerciseCategory.cs` — comment của `NameKey` và lời gọi trong `Create` (file đã `using Coaching.Domain.Common;`):
```csharp
    /// <summary>@ADR-f03-thu-vien-bai-tap-002 @ADR-f04-thu-vien-thuc-pham-002: khoá so trùng (LibraryNameKey).</summary>
    public string NameKey { get; private set; } = default!;
```
```csharp
            NameKey = LibraryNameKey.For(trimmed),
```

`backend/src/Coaching.Domain/Exercises/ExerciseFilter.cs` — comment:
```csharp
/// <paramref name="NormalizedQuery"/> đã qua LibraryNameKey.For (rỗng = không lọc tên); <paramref name="Hidden"/> = true chỉ bài đã ẩn.
```

`backend/src/Coaching.Application/Exercises/Queries/ListExercises.cs` — thêm `using Coaching.Domain.Common;` (trước `using Coaching.Domain.Exercises;`) và:
```csharp
        var filter = new ExerciseFilter(LibraryNameKey.For(query.Q), query.MuscleGroupId, query.EquipmentId, query.Hidden);
```

Kiểm không còn chỗ nào dùng tên cũ: `git grep -n "ExerciseNameKey" -- backend` → không có kết quả.

- [ ] **Step 4: Chạy Domain test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests`
Expected: PASS — `LibraryNameKeyTests` (16 case) và toàn bộ test F03 trong `Exercises/*` xanh, `Failed: 0`.

- [ ] **Step 5: Verify tổng backend**

Run: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: Build thành công (0 warning). Mọi test F00–F03 `Passed` (gồm `ExerciseLibrarySeedTests.ADR007_Seed_file_has_99_exercises_mapped_to_the_default_catalog`, acceptance `@BR-f03-thu-vien-bai-tap-006`). Chỉ 29 scenario `@api` của `thu-vien-thuc-pham.feature` (BR-f04-thu-vien-thuc-pham-001…012, 014) fail `No matching step definition found` (interim rule — bind ở Task 2/3/4/5). Không lỗi khác.

- [ ] **Step 6: Commit**

```bash
git add backend/src/Coaching.Domain/Common/LibraryNameKey.cs backend/src/Coaching.Domain/Exercises/ExerciseNameKey.cs backend/src/Coaching.Domain/Exercises/Exercise.cs backend/src/Coaching.Domain/Exercises/ExerciseCategory.cs backend/src/Coaching.Domain/Exercises/ExerciseFilter.cs backend/src/Coaching.Application/Exercises/Queries/ListExercises.cs backend/tests/Coaching.Domain.Tests/Common/LibraryNameKeyTests.cs backend/tests/Coaching.Domain.Tests/Exercises/ExerciseCatalogTests.cs backend/tests/Coaching.Domain.Tests/Exercises/ExerciseTests.cs backend/tests/Coaching.Api.IntegrationTests/Exercises/ExerciseLibrarySeedTests.cs backend/tests/Coaching.Acceptance/Steps/ExerciseCategorySteps.cs
git commit -m "$(cat <<'EOF'
refactor(domain): share library name key between exercise and food libraries (ADR-f04-thu-vien-thuc-pham-002)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```
(`git add` đường dẫn file đã `git rm` ghi nhận việc xoá.)

---

### Task 2: Thực phẩm — schema v0.6.0, thêm/xem/sửa, chặn trùng, tên/nhóm/đơn vị, phiên bản

**Files:**
- Create: `database/changelog/v0.6.0/changelog.xml`, `database/changelog/v0.6.0/0001-food-library.xml`, `database/changelog/v0.6.0/scripts/0001-food-library.sql`, `database/changelog/v0.6.0/rollback/0001-food-library.rollback.sql`
- Modify: `database/changelog/db.changelog-master.xml`
- Create: `backend/src/Coaching.Domain/Foods/FoodGroup.cs`, `FoodUnit.cs`, `FoodNutrition.cs` (khung — `Create` ở Task 3), `Food.cs`, `IFoodRepository.cs`
- Create: `backend/src/Coaching.Application/Foods/FoodErrors.cs`, `Foods/FoodDtos.cs`, `Foods/FoodClassification.cs`, `Foods/Commands/SaveFoodCommand.cs`, `Foods/Commands/CreateFood.cs`, `Foods/Commands/UpdateFood.cs`, `Foods/Queries/GetFood.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`
- Create: `backend/src/Coaching.Infrastructure/Persistence/Configurations/FoodConfiguration.cs`, `backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs`, `backend/src/Coaching.Infrastructure/DependencyInjection.cs`
- Create: `backend/src/Coaching.Api/Controllers/Admin/FoodsController.cs`
- Test: `backend/tests/Coaching.Domain.Tests/Foods/FoodTests.cs` (mới)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Foods/FoodRequests.cs`, `Foods/FoodSchemaTests.cs`, `Foods/FoodCrudTests.cs` (mới)
- Acceptance: `backend/tests/Coaching.Acceptance/Support/FoodApi.cs`, `backend/tests/Coaching.Acceptance/Steps/FoodSteps.cs` (mới)
- Living docs bind: Rule `@BR-f04-thu-vien-thuc-pham-001`, `003`, `004` + 5/6 scenario `@api` của `@BR-f04-thu-vien-thuc-pham-002`. KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes (Task 1): `LibraryNameKey.For`. F02/F03: `AggregateRoot<Guid>`, `DomainException`, `Result<T>`/`Error(Code, Message, Kind, Extensions)`, `CurrentCoach.GetAsync`, `StudentErrors.CoachNotFound`, `StudentVersion.Parse/Format` (internal, cùng assembly Application), `IUnitOfWork.SaveChangesAsync`, `UniqueConstraintException`, `ConcurrencyConflictException`, `AdminControllerBase`, `ResultExtensions.ToActionResult/ToProblem`; test: `ApiFactory`, `ExerciseRequests.NewCoachAsync/StudentClientAsync/AdminClientAsync/WithRace<T>`, `Race`, `StudentRequests.ErrorCodeAsync`; acceptance: `AcceptanceContext`, `StudentApi.AdminToken/AssertErrorAsync`, Background `coach "Coach Duobexiuuu" đã đăng nhập` (đã bind — `StudentCreateSteps.CoachLoggedIn`).
- Produces:
  - Domain (`Coaching.Domain.Foods`): `enum FoodGroup { Protein, Carb, Fat, Fruit, Vegetable, Other }`; `enum FoodUnit { Gram, Piece, Scoop, Spoon, Teaspoon }`; `sealed record FoodNutrition(decimal Kcal, decimal Carb, decimal Fat, decimal Protein)` (khung); `Food : AggregateRoot<Guid>` (`CoachId`, `Name`, `NameKey`, `SearchKey`, `Group`, `Unit`, `Nutrition` (`FoodNutrition?`, chỉ đọc — lưu bằng 4 thuộc tính private `Kcal/Carb/Fat/Protein`), `IsHidden`, `Version`; `NameMaxLength = 100`, `KeyMaxLength = 200`; `static Food Create(Guid coachId, string? name, FoodGroup group, FoodUnit unit)`, `void Rename(string? name)`, `void Classify(FoodGroup group, FoodUnit unit)`); `IFoodRepository { GetAsync, GetForUpdateAsync, FindByKeyAsync, Add, Remove }` (`ListAsync` thêm ở Task 5).
  - Application (`Coaching.Application.Foods`): `FoodErrors.NotFound/Duplicate(Guid?)/VersionRequired/VersionConflict/GroupRequired/UnitRequired/GroupInvalid/UnitInvalid`; `FoodDetailDto` (đúng skeleton) + `From(Food)`; `SaveFoodCommand` (đúng skeleton); `CreateFoodHandler.HandleAsync(SaveFoodCommand, ct)`, `UpdateFoodHandler.HandleAsync(Guid id, SaveFoodCommand, ct)`, `GetFoodHandler.HandleAsync(Guid id, ct)` → `Result<FoodDetailDto>`; `FoodClassification.Resolve(string? group, string? unit)` / `FoodClassification.TryParseGroup(string?, out FoodGroup)` (internal, Task 5 dùng lại).
  - Api: `POST /api/admin/foods` → 201 (+ Location) | 400 | 409 `food.duplicate` (+ `hiddenFoodId` khi thực phẩm trùng đang ẩn); `GET /api/admin/foods/{id}` → 200 | 404 `food.not_found`; `PUT /api/admin/foods/{id}` → 200 | 400 `food.version_required` | 404 | 409 `food.duplicate` / `food.version_conflict`.
  - DB: Liquibase `v0.6.0-0001-food-library` (bảng `Foods` đủ cột kể cả 4 cột dinh dưỡng `decimal(9,2) NULL`, check constraint `CK_Foods_Nutrition`, unique `IX_Foods_CoachId_NameKey`, index `IX_Foods_CoachId_IsHidden`), tag `v0.6.0`.
  - Test support: `FoodRequests` (`Url`, `UniqueName`, `Command`, `CreateAsync`, `GetAsync`, `ToCommand`, `UpdateAsync`, `HideInDatabaseAsync`, `AssertProblemAsync`); acceptance `FoodApi` (`Url`, `Groups`, `Units`, `Ids`, `IdOf`, `Command`, `TryCreateAsync`, `CreateOkAsync`, `TryGetAsync`, `GetAsync`, `ToCommand`, `TryUpdateAsync`, `HideAsync` (SQL — Task 4 đổi sang API), `AssertErrorAsync`).

Quyết định (ghi lại cho Task 3/4/5):
- Theo pattern thật của `Exercise`: KHÔNG có `CreatedAt`/`UpdatedAt` và các method không nhận `DateTimeOffset now` (khác skeleton/tech-design — xem mục lệch ở cuối Part A).
- Mã nhóm/đơn vị không thuộc danh sách (vd. `"Drinks"`, `"Trai"`, `"1"`) → 400 `request.invalid` qua `FoodErrors.GroupInvalid/UnitInvalid` (Application chưa có helper `request.invalid`; theo kiểu `ExerciseErrors.CategoryKindInvalid`, chỉ khác mã là `request.invalid` cho khớp API Contracts). Domain vẫn tự chặn giá trị enum không định nghĩa (`food.group_invalid`/`food.unit_invalid` — chốt chặn trong aggregate, API không chạm tới).
- Task 2 chưa có danh sách: bước kiểm "thư viện có thực phẩm …" đọc `GET /api/admin/foods/{id}` theo Id nhớ trong scenario; danh sách làm ở Task 5.
- 4 cột dinh dưỡng có từ Task 2 (schema 1 changeset); Task 2 bỏ qua `Kcal…Protein` trong lệnh lưu (luôn `null`), Task 3 nối vào.

**Owns:** `@BR-f04-thu-vien-thuc-pham-001`, `@BR-f04-thu-vien-thuc-pham-002`, `@BR-f04-thu-vien-thuc-pham-003`, `@BR-f04-thu-vien-thuc-pham-004`, `@BR-f04-thu-vien-thuc-pham-013`, `@BR-f04-thu-vien-thuc-pham-014` | `@ADR-f04-thu-vien-thuc-pham-001`, `@ADR-f04-thu-vien-thuc-pham-003`

Ghi chú bind step (đã soát mọi `Steps/*.cs` — không trùng regex; mọi regex neo `^…$`; Given/Then cùng chữ là hai binding khác loại):
| Step trong living doc | Binding |
|---|---|
| Background `coach "Coach Duobexiuuu" đã đăng nhập` | có sẵn `StudentCreateSteps.CoachLoggedIn` |
| `thư viện có thực phẩm "…" nhóm "…" tính theo "…"` (Given) | **mới** `FoodSteps.LibraryHas` (dùng lại ở BR-008, 009, 010) |
| `thư viện có thực phẩm "…" nhóm "…" tính theo "…" đang ẩn` | **mới** `FoodSteps.LibraryHasHidden` (đặt ẩn bằng SQL; Task 4 đổi `FoodApi.HideAsync` sang API) |
| `coach thêm thực phẩm "…" nhóm "…" tính theo "…"` | **mới** `Add` |
| `coach thêm thực phẩm với tên chỉ có khoảng trắng nhóm "…" tính theo "…"` / `coach thêm thực phẩm có tên dài 101 ký tự nhóm "…" tính theo "…"` | **mới** `AddBlankName` / `AddLongName` |
| `coach thêm thực phẩm "…" chưa chọn nhóm tính theo "…"` / `coach thêm thực phẩm "…" nhóm "…" chưa chọn đơn vị` | **mới** `AddWithoutGroup` / `AddWithoutUnit` |
| `coach đổi tên "…" thành "…"` | **mới** `Rename` |
| `thư viện có thực phẩm "…"` / `… thuộc nhóm "…"` / `… tính theo "…"` (Then) | **mới** `LibraryContains` / `HasGroup` / `HasUnit` |
| `thực phẩm không được thêm vì đã có thực phẩm cùng tên` / `thay đổi không được lưu vì đã có thực phẩm cùng tên` | **mới** `Duplicate` (một regex) |
| `coach được gợi ý bỏ ẩn thực phẩm "…"` | **mới** `SuggestedToUnhide` |
| `thực phẩm không được thêm vì thiếu (tên\|nhóm macro\|đơn vị tính)` / `thực phẩm không được thêm vì tên quá 100 ký tự` | **mới** `Missing` / `NameTooLong` |
| `thư viện vẫn có thực phẩm "…"` | **mới** `StillHas` |
| `@web` scenario "Tên khác nhau là hai thực phẩm khác nhau" (step `thư viện có cả …`) | không chạy ở Reqnroll (`Category!=web`) — bind Playwright ở Task 8 |
| BR-002 scenario "Sửa số liệu và giữ nguyên tên của chính thực phẩm đó" (Given `… với 120 kcal, Carb 0, Fat 2,6, Protein 22,5`, When `coach sửa Protein của "…" thành 23`, Then `"…" có Protein 23`) | bind ở **Task 3** (cần số liệu dinh dưỡng); tới lúc đó fail `No matching step definition found` (interim rule) |
| BR-014 scenario "Lưu dựa trên bản cũ bị từ chối" (Given có số liệu, `coach mở "…" ở hai nơi`, `nơi thứ nhất đã lưu "…" với 130 kcal`, …) | bind ở **Task 3** (mọi step đều nói về kcal); Task 2 kiểm BR-014 bằng integration test (đổi tên/nhóm). Tới Task 3 fail `No matching step definition found` |
| BR-013 (chỉ có scenario `@manual`, chờ F05) | không bind; Task 2 ghi `@BR-f04-thu-vien-thuc-pham-013` ở doc comment `Food` + domain test `BR013_Editing_a_food_changes_only_that_food` (theo cách F03 xử lý BR-f03-thu-vien-bai-tap-021) |

- [ ] **Step 1: Viết Domain test cho `Food`**

`backend/tests/Coaching.Domain.Tests/Foods/FoodTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Tests.Foods;

public sealed class FoodTests
{
    private static readonly Guid CoachId = Guid.NewGuid();

    private static Food Create(string? name = "Cơm trắng", FoodGroup group = FoodGroup.Carb, FoodUnit unit = FoodUnit.Gram) =>
        Food.Create(CoachId, name, group, unit);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @ADR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-001: tên đã trim; NameKey/SearchKey theo LibraryNameKey;
    // thực phẩm mới chưa ẩn, chưa có số liệu
    [Fact]
    public void ADR001_Create_keeps_trimmed_name_group_unit_and_keys()
    {
        var food = Create("  Ức gà   (cân sống) ", FoodGroup.Protein, FoodUnit.Gram);

        Assert.NotEqual(Guid.Empty, food.Id);
        Assert.Equal(CoachId, food.CoachId);
        Assert.Equal("Ức gà   (cân sống)", food.Name);
        Assert.Equal("uc ga (can song)", food.NameKey);
        Assert.Equal(food.NameKey, food.SearchKey);
        Assert.Equal(FoodGroup.Protein, food.Group);
        Assert.Equal(FoodUnit.Gram, food.Unit);
        Assert.Null(food.Nutrition);
        Assert.False(food.IsHidden);
    }

    [Fact]
    public void ADR001_Food_belongs_to_a_coach() =>
        Assert.Equal("food.coach_required", ErrorOf(() => Food.Create(Guid.Empty, "Cơm trắng", FoodGroup.Carb, FoodUnit.Gram)));

    // @BR-f04-thu-vien-thuc-pham-001: tên trống hoặc chỉ có khoảng trắng → báo thiếu tên
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BR001_Name_is_required(string? name) => Assert.Equal("food.name_required", ErrorOf(() => Create(name)));

    // @BR-f04-thu-vien-thuc-pham-001: đúng 100 ký tự sau trim lưu được; 101 → không lưu
    [Fact]
    public void BR001_Name_is_at_most_100_characters_after_trim()
    {
        Assert.Equal(100, Create($"  {new string('a', 100)}  ").Name.Length);
        Assert.Equal("food.name_too_long", ErrorOf(() => Create(new string('a', 101))));
    }

    // @BR-f04-thu-vien-thuc-pham-002: tên chỉ khác hoa/thường, dấu, khoảng trắng thừa, kiểu gạch → cùng khoá; bất kể đơn vị tính
    [Theory]
    [InlineData("Ức gà (cân sống)", "uc ga (CÂN  SỐNG)")]
    [InlineData("Cá ngừ – hộp", "ca ngu - hop")]
    [InlineData("Tôm", "tom")]
    public void BR002_Names_written_differently_share_the_name_key(string existing, string candidate) =>
        Assert.Equal(Create(existing, FoodGroup.Protein, FoodUnit.Gram).NameKey,
            Create(candidate, FoodGroup.Protein, FoodUnit.Scoop).NameKey);

    // @BR-f04-thu-vien-thuc-pham-002: tên khác nhau thật sự → khoá khác nhau
    [Fact]
    public void BR002_Different_names_have_different_keys() =>
        Assert.NotEqual(Create("Khoai lang luộc (cân chín)").NameKey, Create("Khoai lang (cân sống)").NameKey);

    // @BR-f04-thu-vien-thuc-pham-002: đổi tên → khoá trùng/tìm kiếm đi theo tên mới
    [Fact]
    public void BR002_Rename_updates_the_keys()
    {
        var food = Create("Cá tuyết", FoodGroup.Protein);

        food.Rename("Cá rô phi (cân sống)");

        Assert.Equal("Cá rô phi (cân sống)", food.Name);
        Assert.Equal("ca ro phi (can song)", food.NameKey);
        Assert.Equal(food.NameKey, food.SearchKey);
        Assert.Equal("food.name_required", ErrorOf(() => food.Rename(" ")));
        Assert.Equal("Cá rô phi (cân sống)", food.Name);
    }

    // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: đúng một nhóm trong 6, một đơn vị trong 5
    [Fact]
    public void BR003_BR004_Classify_sets_one_group_and_one_unit()
    {
        var food = Create("Chuối (bỏ vỏ)", FoodGroup.Carb, FoodUnit.Gram);

        food.Classify(FoodGroup.Fruit, FoodUnit.Piece);

        Assert.Equal((FoodGroup.Fruit, FoodUnit.Piece), (food.Group, food.Unit));
        Assert.Equal(6, Enum.GetValues<FoodGroup>().Length);
        Assert.Equal(5, Enum.GetValues<FoodUnit>().Length);
    }

    // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004: giá trị ngoài danh sách cố định → không lưu
    [Fact]
    public void BR003_BR004_Group_and_unit_outside_the_fixed_lists_are_rejected()
    {
        var food = Create();

        Assert.Equal("food.group_invalid", ErrorOf(() => food.Classify((FoodGroup)99, FoodUnit.Gram)));
        Assert.Equal("food.unit_invalid", ErrorOf(() => food.Classify(FoodGroup.Carb, (FoodUnit)99)));
        Assert.Equal((FoodGroup.Carb, FoodUnit.Gram), (food.Group, food.Unit));
    }

    // @BR-f04-thu-vien-thuc-pham-013: sửa thực phẩm chỉ đổi bản trong thư viện — thực phẩm khác (và bản chụp ở thực đơn F05) không đổi
    [Fact]
    public void BR013_Editing_a_food_changes_only_that_food()
    {
        var chicken = Create("Ức gà (cân sống)", FoodGroup.Protein);
        var rice = Create("Cơm trắng", FoodGroup.Carb);

        chicken.Rename("Ức gà bỏ da (cân sống)");
        chicken.Classify(FoodGroup.Protein, FoodUnit.Piece);

        Assert.Equal(("Ức gà bỏ da (cân sống)", FoodUnit.Piece), (chicken.Name, chicken.Unit));
        Assert.Equal(("Cơm trắng", FoodGroup.Carb, FoodUnit.Gram), (rice.Name, rice.Group, rice.Unit));
    }
}
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Foods.FoodTests"`
Expected: FAIL — build error `CS0234: The type or namespace name 'Foods' does not exist in the namespace 'Coaching.Domain'`.

- [ ] **Step 3: Domain — `FoodGroup`, `FoodUnit`, `FoodNutrition` (khung), `Food`, `IFoodRepository`**

`backend/src/Coaching.Domain/Foods/FoodGroup.cs`:
```csharp
namespace Coaching.Domain.Foods;

/// <summary>
/// @BR-f04-thu-vien-thuc-pham-003 @ADR-f04-thu-vien-thuc-pham-003: 6 nhóm macro chính cố định — Đạm, Tinh bột, Chất béo,
/// Trái cây, Rau, Khác. Lưu dạng chuỗi; web admin đổi sang nhãn tiếng Việt.
/// </summary>
public enum FoodGroup
{
    Protein,
    Carb,
    Fat,
    Fruit,
    Vegetable,
    Other,
}
```

`backend/src/Coaching.Domain/Foods/FoodUnit.cs`:
```csharp
namespace Coaching.Domain.Foods;

/// <summary>
/// @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: 5 đơn vị tính cố định — gram, quả, scoop, muỗng, thìa.
/// Gram: số liệu trên 100g; đơn vị khác: trên 1 đơn vị (BR-f04-thu-vien-thuc-pham-005).
/// </summary>
public enum FoodUnit
{
    Gram,
    Piece,
    Scoop,
    Spoon,
    Teaspoon,
}
```

`backend/src/Coaching.Domain/Foods/FoodNutrition.cs`:
```csharp
namespace Coaching.Domain.Foods;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-004: số liệu dinh dưỡng đủ 4 số (kcal, Carb, Fat, Protein) trên 100g (gram) hoặc trên 1 đơn vị.
/// Thực phẩm không tính macro: Food.Nutrition = null. Kiểm giá trị ở Create (Task 3).
/// </summary>
public sealed record FoodNutrition(decimal Kcal, decimal Carb, decimal Fat, decimal Protein);
```

`backend/src/Coaching.Domain/Foods/Food.cs`:
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Foods;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-001: một thực phẩm trong thư viện của coach. Duy nhất theo (CoachId, NameKey) — kể cả thực phẩm
/// đang ẩn và bất kể đơn vị tính (chỉ mục duy nhất trong DB).
/// @BR-f04-thu-vien-thuc-pham-013: thực đơn (F05) lưu bản chụp số liệu lúc thêm món — sửa ở đây chỉ đổi bản trong thư viện.
/// </summary>
public sealed class Food : AggregateRoot<Guid>
{
    public const int NameMaxLength = 100;
    public const int KeyMaxLength = 200;

    public Guid CoachId { get; private set; }

    public string Name { get; private set; } = default!;

    /// <summary>@ADR-f04-thu-vien-thuc-pham-002: khoá so trùng (LibraryNameKey) — chỉ aggregate ghi.</summary>
    public string NameKey { get; private set; } = default!;

    /// <summary>@ADR-f04-thu-vien-thuc-pham-002: khoá tìm kiếm, cùng chuẩn hoá với NameKey.</summary>
    public string SearchKey { get; private set; } = default!;

    public FoodGroup Group { get; private set; }

    public FoodUnit Unit { get; private set; }

    // @ADR-f04-thu-vien-thuc-pham-004: 4 cột decimal(9,2) NULL (cả 4 cùng null = không tính macro); ngoài aggregate chỉ thấy Nutrition
    private decimal? Kcal { get; set; }

    private decimal? Carb { get; set; }

    private decimal? Fat { get; set; }

    private decimal? Protein { get; set; }

    /// <summary>@ADR-f04-thu-vien-thuc-pham-004: null = thực phẩm không tính macro (BR-f04-thu-vien-thuc-pham-007).</summary>
    public FoodNutrition? Nutrition =>
        Kcal is { } kcal ? new FoodNutrition(kcal, Carb!.Value, Fat!.Value, Protein!.Value) : null;

    public bool IsHidden { get; private set; }

    /// <summary>@BR-f04-thu-vien-thuc-pham-014: rowversion do SQL Server sinh, dùng chặn ghi đè.</summary>
    public byte[] Version { get; private set; } = [];

    private Food() { }

    private Food(Guid id) : base(id) { }

    public static Food Create(Guid coachId, string? name, FoodGroup group, FoodUnit unit)
    {
        if (coachId == Guid.Empty)
            throw new DomainException("food.coach_required", "Thực phẩm phải thuộc một coach.");

        var food = new Food(Guid.CreateVersion7()) { CoachId = coachId };
        food.Rename(name);
        food.Classify(group, unit);
        return food;
    }

    // @BR-f04-thu-vien-thuc-pham-001: bắt buộc, ≤ 100 ký tự sau trim
    // @BR-f04-thu-vien-thuc-pham-002 @ADR-f04-thu-vien-thuc-pham-002: khoá trùng/tìm kiếm luôn đi theo tên
    public void Rename(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            throw new DomainException("food.name_required", "Nhập tên thực phẩm.");
        if (trimmed.Length > NameMaxLength)
            throw new DomainException("food.name_too_long", $"Tên thực phẩm tối đa {NameMaxLength} ký tự.");

        Name = trimmed;
        NameKey = LibraryNameKey.For(trimmed);
        SearchKey = NameKey;
    }

    // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: đúng một nhóm trong 6,
    // đúng một đơn vị trong 5 (mã sai từ API bị chặn trước ở Application → 400 request.invalid)
    public void Classify(FoodGroup group, FoodUnit unit)
    {
        if (!Enum.IsDefined(group))
            throw new DomainException("food.group_invalid", "Nhóm thực phẩm không hợp lệ.");
        if (!Enum.IsDefined(unit))
            throw new DomainException("food.unit_invalid", "Đơn vị tính không hợp lệ.");

        Group = group;
        Unit = unit;
    }
}
```

`backend/src/Coaching.Domain/Foods/IFoodRepository.cs`:
```csharp
namespace Coaching.Domain.Foods;

public interface IFoodRepository
{
    /// <summary>Thực phẩm thuộc coach (được theo dõi để sửa/xoá); thực phẩm của coach khác coi như không tồn tại.</summary>
    Task<Food?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default);

    /// <summary>@BR-f04-thu-vien-thuc-pham-014: thực phẩm để sửa; khi lưu so Version trong DB với <paramref name="expectedVersion"/>.</summary>
    Task<Food?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default);

    /// <summary>@BR-f04-thu-vien-thuc-pham-002: thực phẩm cùng khoá tên (kể cả đang ẩn, bất kể đơn vị), không theo dõi.</summary>
    Task<Food?> FindByKeyAsync(Guid coachId, string nameKey, CancellationToken ct = default);

    void Add(Food f);

    void Remove(Food f);
}
```

- [ ] **Step 4: Chạy Domain test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Foods.FoodTests"`
Expected: PASS — 14 test (gồm theory case) `Passed`, `Failed: 0`.

- [ ] **Step 5: Viết integration test — schema, thêm/xem/sửa, trùng, nhóm/đơn vị, version, phân quyền**

`backend/tests/Coaching.Api.IntegrationTests/Foods/FoodRequests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Foods;
using Coaching.Application.Foods.Commands;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Foods;

internal static class FoodRequests
{
    public const string Url = "/api/admin/foods";

    /// <summary>Tên duy nhất trong DB dùng chung của collection (các test cùng coach admin).</summary>
    public static string UniqueName(string label) => $"{label} {Guid.NewGuid():N}";

    public static SaveFoodCommand Command(string? name, string? group = "Protein", string? unit = "Gram") =>
        new(name, group, unit, null, null, null, null, null);

    public static async Task<FoodDetailDto> CreateAsync(HttpClient client, string name, string group = "Protein",
        string unit = "Gram", Func<SaveFoodCommand, SaveFoodCommand>? change = null)
    {
        var command = Command(name, group, unit);
        var response = await client.PostAsJsonAsync(Url, change is null ? command : change(command));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
    }

    public static async Task<FoodDetailDto> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<FoodDetailDto>($"{Url}/{id}"))!;

    public static SaveFoodCommand ToCommand(FoodDetailDto d) =>
        new(d.Name, d.Group, d.Unit, d.Kcal, d.Carb, d.Fat, d.Protein, d.Version);

    public static Task<HttpResponseMessage> UpdateAsync(HttpClient client, FoodDetailDto current,
        Func<SaveFoodCommand, SaveFoodCommand> change) =>
        client.PutAsJsonAsync($"{Url}/{current.Id}", change(ToCommand(current)));

    /// <summary>Đặt thực phẩm ở trạng thái ẩn thẳng trong DB (API ẩn có ở Task 4).</summary>
    public static async Task HideInDatabaseAsync(ApiFactory factory, Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Foods] SET [IsHidden] = 1 WHERE [Id] = {id}");
    }

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await StudentRequests.ErrorCodeAsync(response));
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Foods/FoodSchemaTests.cs`:
```csharp
using System.Net.Http.Json;
using Coaching.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodSchemaTests(ApiFactory factory)
{
    // @ADR-f04-thu-vien-thuc-pham-001 @ADR-f04-thu-vien-thuc-pham-004: changeset v0.6.0-0001 tạo bảng Foods đủ cột,
    // chỉ mục duy nhất (CoachId, NameKey) — không gồm Unit — và check constraint số liệu
    [Fact]
    public async Task Changelog_v0_6_0_creates_the_foods_table()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.6.0-0001-food-library"}")
            .SingleAsync());

        var columns = (await db.Database
            .SqlQuery<string>($"SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {"Foods"}")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(
            new[]
            {
                "Carb", "CoachId", "Fat", "Group", "Id", "IsHidden", "Kcal", "Name", "NameKey", "Protein", "SearchKey", "Unit",
                "Version",
            },
            columns);

        var nutritionTypes = await db.Database.SqlQuery<string>(
                $"SELECT CONCAT(DATA_TYPE, '(', NUMERIC_PRECISION, ',', NUMERIC_SCALE, ')', IS_NULLABLE) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {"Foods"} AND COLUMN_NAME IN ('Kcal', 'Carb', 'Fat', 'Protein')")
            .ToListAsync();
        Assert.Equal(4, nutritionTypes.Count);
        Assert.All(nutritionTypes, t => Assert.Equal("decimal(9,2)YES", t));

        var indexes = (await db.Database.SqlQuery<string>(
                $"SELECT CONCAT([name], ':', [is_unique]) AS [Value] FROM sys.indexes WHERE [is_primary_key] = 0 AND [name] IS NOT NULL AND [object_id] = OBJECT_ID(N'Foods')")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "IX_Foods_CoachId_IsHidden:0", "IX_Foods_CoachId_NameKey:1" }, indexes);

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.check_constraints WHERE [name] = {"CK_Foods_Nutrition"}")
            .SingleAsync());
    }

    // @ADR-f04-thu-vien-thuc-pham-004 @BR-f04-thu-vien-thuc-pham-007 @BR-f04-thu-vien-thuc-pham-006: DB tự chặn số liệu
    // thiếu một phần hoặc âm (chốt chặn cuối, ngoài aggregate)
    [Theory]
    [InlineData("UPDATE [Foods] SET [Kcal] = 120 WHERE [Id] = @id")]
    [InlineData("UPDATE [Foods] SET [Kcal] = -1, [Carb] = 0, [Fat] = 0, [Protein] = 0 WHERE [Id] = @id")]
    public async Task Check_constraint_rejects_partial_or_negative_nutrition(string sql)
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Kiểm ràng buộc"));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            db.Database.ExecuteSqlRawAsync(sql, new SqlParameter("@id", food.Id)));

        Assert.Equal(547, error.Number); // vi phạm CHECK constraint
        Assert.Null((await admin.GetFromJsonAsync<Coaching.Application.Foods.FoodDetailDto>($"{FoodRequests.Url}/{food.Id}"))!.Kcal);
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Foods/FoodCrudTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Foods;
using Coaching.Domain.Foods;
using Coaching.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodCrudTests(ApiFactory factory)
{
    private static string Name(string label) => FoodRequests.UniqueName(label);

    private static Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code) =>
        FoodRequests.AssertProblemAsync(response, status, code);

    // @ADR-f04-thu-vien-thuc-pham-001 @ADR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-001: thêm → 201 + Location,
    // tên đã trim, nhóm/đơn vị trả mã enum, chưa có số liệu, có version; GET trả đúng bản đó
    [Fact]
    public async Task ADR001_Created_food_round_trips_with_group_unit_and_version()
    {
        var admin = await factory.AdminClientAsync();
        var name = Name("Cơm trắng");

        var response = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command($"  {name} ", "Carb", "Gram"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
        Assert.Equal($"{FoodRequests.Url}/{created.Id}", response.Headers.Location!.AbsolutePath, ignoreCase: true);
        Assert.Equal(name, created.Name);
        Assert.Equal(("Carb", "Gram"), (created.Group, created.Unit));
        Assert.Equal(new decimal?[] { null, null, null, null }, new[] { created.Kcal, created.Carb, created.Fat, created.Protein });
        Assert.False(created.IsHidden);
        Assert.NotEmpty(created.Version);
        Assert.Equal(created, await FoodRequests.GetAsync(admin, created.Id));
    }

    // @BR-f04-thu-vien-thuc-pham-001: đúng 100 ký tự lưu được; 101 ký tự → không lưu
    [Fact]
    public async Task BR001_Name_of_101_characters_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var name100 = $"{Guid.NewGuid():N}{new string('x', 68)}";

        Assert.Equal(100, (await FoodRequests.CreateAsync(admin, name100)).Name.Length);
        var response = await admin.PostAsJsonAsync(FoodRequests.Url,
            FoodRequests.Command($"{Guid.NewGuid():N}{new string('x', 69)}"));
        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "food.name_too_long");
    }

    // @BR-f04-thu-vien-thuc-pham-001: tên trống hoặc chỉ khoảng trắng → báo thiếu tên
    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task BR001_Blank_name_is_rejected(string? name)
    {
        var admin = await factory.AdminClientAsync();

        var response = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(name));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "food.name_required");
    }

    // @BR-f04-thu-vien-thuc-pham-003 @ADR-f04-thu-vien-thuc-pham-003: không có nhóm → food.group_required; nhóm ngoài 6 nhóm
    // (kể cả số) → request.invalid; mã nhóm không phân biệt hoa/thường
    [Fact]
    public async Task BR003_Group_is_required_and_must_be_one_of_the_six()
    {
        var admin = await factory.AdminClientAsync();

        foreach (var missing in new[] { null, "", "  " })
            await AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(Name("Chuối"), missing)),
                HttpStatusCode.BadRequest, "food.group_required");
        foreach (var wrong in new[] { "Drinks", "Đồ uống", "1", "-1" })
            await AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(Name("Chuối"), wrong)),
                HttpStatusCode.BadRequest, "request.invalid");
        Assert.Equal("Fruit", (await FoodRequests.CreateAsync(admin, Name("Chuối (bỏ vỏ)"), "fruit")).Group);
    }

    // @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: không có đơn vị → food.unit_required; đơn vị ngoài 5 → request.invalid
    [Fact]
    public async Task BR004_Unit_is_required_and_must_be_one_of_the_five()
    {
        var admin = await factory.AdminClientAsync();

        await AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(Name("Trứng gà"), unit: null)),
            HttpStatusCode.BadRequest, "food.unit_required");
        foreach (var wrong in new[] { "Trai", "trái", "Kg", "2" })
            await AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(Name("Trứng gà"), unit: wrong)),
                HttpStatusCode.BadRequest, "request.invalid");
        foreach (var unit in Enum.GetNames<FoodUnit>())
            Assert.Equal(unit, (await FoodRequests.CreateAsync(admin, Name($"Đơn vị {unit}"), unit: unit)).Unit);
    }

    // @BR-f04-thu-vien-thuc-pham-002: tên viết khác (hoa/thường, dấu, khoảng trắng, gạch) → 409, không gợi ý bỏ ẩn
    [Fact]
    public async Task BR002_Same_name_written_differently_is_duplicate()
    {
        var admin = await factory.AdminClientAsync();
        var tag = Guid.NewGuid().ToString("N");
        await FoodRequests.CreateAsync(admin, $"Cá ngừ – hộp {tag}");

        var duplicate = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command($"  CA   ngu - HOP {tag} "));

        await AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "food.duplicate");
        using var json = JsonDocument.Parse(await duplicate.Content.ReadAsStringAsync());
        Assert.Equal("Đã có thực phẩm cùng tên.", json.RootElement.GetProperty("title").GetString());
        Assert.False(json.RootElement.TryGetProperty("hiddenFoodId", out _));
    }

    // @BR-f04-thu-vien-thuc-pham-002: trùng chỉ theo tên — khác đơn vị tính vẫn là trùng ("Whey" scoop vs gram)
    [Fact]
    public async Task BR002_Same_name_with_another_unit_is_duplicate()
    {
        var admin = await factory.AdminClientAsync();
        var whey = await FoodRequests.CreateAsync(admin, Name("Whey"), "Protein", "Scoop");

        var response = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(whey.Name, "Protein", "Gram"));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "food.duplicate");
    }

    // @BR-f04-thu-vien-thuc-pham-002: trùng một thực phẩm đang ẩn → 409 kèm Id thực phẩm đó để gợi ý bỏ ẩn
    [Fact]
    public async Task BR002_Duplicate_of_a_hidden_food_points_to_it()
    {
        var admin = await factory.AdminClientAsync();
        var hidden = await FoodRequests.CreateAsync(admin, Name("Tôm"));
        await FoodRequests.HideInDatabaseAsync(factory, hidden.Id);

        var response = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(hidden.Name.Replace("Tôm", "tom")));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "food.duplicate");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(hidden.Id, json.RootElement.GetProperty("hiddenFoodId").GetGuid());
    }

    // @BR-f04-thu-vien-thuc-pham-002: đổi tên A thành tên của B → 409, A giữ tên cũ; đổi hoa/thường tên của chính nó → lưu được
    [Fact]
    public async Task BR002_Renaming_onto_another_food_is_rejected_but_own_case_change_is_kept()
    {
        var admin = await factory.AdminClientAsync();
        var tilapia = await FoodRequests.CreateAsync(admin, Name("cá rô phi"));
        var cod = await FoodRequests.CreateAsync(admin, Name("Cá tuyết"));

        var clash = await FoodRequests.UpdateAsync(admin, cod, c => c with { Name = tilapia.Name.ToUpperInvariant() });
        await AssertProblemAsync(clash, HttpStatusCode.Conflict, "food.duplicate");
        Assert.Equal(cod.Name, (await FoodRequests.GetAsync(admin, cod.Id)).Name);

        var own = await FoodRequests.UpdateAsync(admin, tilapia, c => c with { Name = tilapia.Name.Replace("cá rô phi", "Cá rô phi") });
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.StartsWith("Cá rô phi ", (await own.Content.ReadFromJsonAsync<FoodDetailDto>())!.Name);
    }

    // @BR-f04-thu-vien-thuc-pham-002: coach B thêm "Ức gà" khi coach A đã có "Ức gà" → được (trùng chỉ trong thư viện của coach)
    [Fact]
    public async Task BR002_Another_coach_may_use_the_same_name()
    {
        var admin = await factory.AdminClientAsync();
        var mine = await FoodRequests.CreateAsync(admin, Name("Ức gà"));
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);

        var theirs = await FoodRequests.CreateAsync(other, mine.Name);

        Assert.NotEqual(mine.Id, theirs.Id);
    }

    // @BR-f04-thu-vien-thuc-pham-002 @ADR-f04-thu-vien-thuc-pham-001: hai request cùng tên đua nhau qua bước kiểm trùng →
    // chỉ mục duy nhất chặn, 409 thay vì 500
    [Fact]
    public async Task BR002_Create_losing_the_unique_race_returns_409()
    {
        var race = new Race();
        await using var host = ExerciseRequests.WithRace<Food>(factory, race,
            f => f.Name.StartsWith("Race ", StringComparison.Ordinal),
            async (sp, f) =>
            {
                var db = sp.GetRequiredService<AppDbContext>();
                db.Foods.Add(Food.Create(f.CoachId, f.Name, f.Group, f.Unit));
                await db.SaveChangesAsync();
            });
        var admin = await ExerciseRequests.AdminClientAsync(factory, host);

        var response = await admin.PostAsJsonAsync(FoodRequests.Url, FoodRequests.Command(Name("Race")));

        Assert.True(race.Happened, "Giả lập đua không chạy");
        await AssertProblemAsync(response, HttpStatusCode.Conflict, "food.duplicate");
    }

    // @BR-f04-thu-vien-thuc-pham-002: 2 request song song → 1 tạo, 1 bị báo trùng
    [Fact]
    public async Task BR002_Two_parallel_creates_produce_one_food()
    {
        var admin = await factory.AdminClientAsync();
        var command = FoodRequests.Command(Name("Song song"));

        var responses = await Task.WhenAll(
            admin.PostAsJsonAsync(FoodRequests.Url, command),
            admin.PostAsJsonAsync(FoodRequests.Url, command));

        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict },
            responses.Select(r => r.StatusCode).OrderBy(s => (int)s).ToArray());
    }

    // @BR-f04-thu-vien-thuc-pham-014: lưu dựa trên phiên bản cũ → 409 food.version_conflict, giữ bản của lần lưu trước
    [Fact]
    public async Task BR014_Stale_version_is_rejected_and_keeps_the_previous_save()
    {
        var admin = await factory.AdminClientAsync();
        var original = await FoodRequests.CreateAsync(admin, Name("Cơm trắng"), "Carb");

        var first = await FoodRequests.UpdateAsync(admin, original, c => c with { Group = "Other" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.NotEqual(original.Version, (await first.Content.ReadFromJsonAsync<FoodDetailDto>())!.Version);

        var stale = await FoodRequests.UpdateAsync(admin, original, c => c with { Group = "Protein" });

        await AssertProblemAsync(stale, HttpStatusCode.Conflict, "food.version_conflict");
        using (var json = JsonDocument.Parse(await stale.Content.ReadAsStringAsync()))
            Assert.Equal("Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất.",
                json.RootElement.GetProperty("title").GetString());
        Assert.Equal("Other", (await FoodRequests.GetAsync(admin, original.Id)).Group);
    }

    // @BR-f04-thu-vien-thuc-pham-014
    [Fact]
    public async Task BR014_Update_without_version_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Cơm trắng"), "Carb");

        var response = await FoodRequests.UpdateAsync(admin, food, c => c with { Version = null });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "food.version_required");
    }

    // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004: PUT đổi nhóm/đơn vị; thiếu nhóm khi sửa → 400
    [Fact]
    public async Task BR003_BR004_Update_reclassifies_the_food()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Trứng gà"), "Other", "Gram");

        var response = await FoodRequests.UpdateAsync(admin, food, c => c with { Group = "Protein", Unit = "Piece" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
        Assert.Equal(("Protein", "Piece"), (saved.Group, saved.Unit));
        await AssertProblemAsync(await FoodRequests.UpdateAsync(admin, saved, c => c with { Group = null }),
            HttpStatusCode.BadRequest, "food.group_required");
    }

    [Fact]
    public async Task Unknown_food_is_404()
    {
        var response = await (await factory.AdminClientAsync()).GetAsync($"{FoodRequests.Url}/{Guid.NewGuid()}");

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "food.not_found");
    }

    // NFR-f04-thu-vien-thuc-pham-002: học viên không gọi được API thư viện thực phẩm
    [Fact]
    public async Task Student_cannot_use_the_food_api()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Cơm trắng"), "Carb");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync($"{FoodRequests.Url}/{food.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsJsonAsync(FoodRequests.Url, FoodRequests.ToCommand(food))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await student.PutAsJsonAsync($"{FoodRequests.Url}/{food.Id}", FoodRequests.ToCommand(food))).StatusCode);
    }

    // NFR-f04-thu-vien-thuc-pham-002: thực phẩm của coach khác → 404, không bị đổi
    [Fact]
    public async Task Coach_cannot_read_or_change_another_coachs_food()
    {
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var theirs = await FoodRequests.CreateAsync(other, Name("Riêng"));
        var admin = await factory.AdminClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{FoodRequests.Url}/{theirs.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{FoodRequests.Url}/{theirs.Id}",
            FoodRequests.Command("Bị sửa") with { Version = theirs.Version })).StatusCode);
        Assert.Equal(theirs.Name, (await FoodRequests.GetAsync(other, theirs.Id)).Name);
    }
}
```

- [ ] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Foods"`
Expected: FAIL — build error `CS0234: The type or namespace name 'Foods' does not exist in the namespace 'Coaching.Application'` (FoodRequests.cs, FoodCrudTests.cs).

- [ ] **Step 7: Liquibase `v0.6.0-0001` — bảng `Foods`, tag `v0.6.0`**

`database/changelog/v0.6.0/scripts/0001-food-library.sql`:
```sql
-- v0.6.0-0001: thư viện thực phẩm (F04)
-- @ADR-f04-thu-vien-thuc-pham-001: thực phẩm của coach; [Group]/[Unit] lưu mã enum dạng chuỗi (@ADR-f04-thu-vien-thuc-pham-003);
-- số liệu dinh dưỡng là 4 cột decimal(9,2) NULL (@ADR-f04-thu-vien-thuc-pham-004); Version chặn ghi đè (@BR-f04-thu-vien-thuc-pham-014)
CREATE TABLE [Foods] (
    [Id] uniqueidentifier NOT NULL,
    [CoachId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [NameKey] nvarchar(200) NOT NULL,
    [SearchKey] nvarchar(200) NOT NULL,
    [Group] nvarchar(20) NOT NULL,
    [Unit] nvarchar(20) NOT NULL,
    [Kcal] decimal(9,2) NULL,
    [Carb] decimal(9,2) NULL,
    [Fat] decimal(9,2) NULL,
    [Protein] decimal(9,2) NULL,
    [IsHidden] bit NOT NULL CONSTRAINT [DF_Foods_IsHidden] DEFAULT 0,
    [Version] rowversion NOT NULL,
    CONSTRAINT [PK_Foods] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Foods_Coaches_CoachId] FOREIGN KEY ([CoachId]) REFERENCES [Coaches] ([Id]) ON DELETE NO ACTION,
    -- @BR-f04-thu-vien-thuc-pham-007 @BR-f04-thu-vien-thuc-pham-006 @ADR-f04-thu-vien-thuc-pham-004: đủ cả 4 số (≥ 0) hoặc trống cả 4
    CONSTRAINT [CK_Foods_Nutrition] CHECK (
        ([Kcal] IS NULL AND [Carb] IS NULL AND [Fat] IS NULL AND [Protein] IS NULL)
        OR ([Kcal] IS NOT NULL AND [Carb] IS NOT NULL AND [Fat] IS NOT NULL AND [Protein] IS NOT NULL
            AND [Kcal] >= 0 AND [Carb] >= 0 AND [Fat] >= 0 AND [Protein] >= 0))
);
GO
-- @BR-f04-thu-vien-thuc-pham-002 @ADR-f04-thu-vien-thuc-pham-001: duy nhất theo tên chuẩn hoá trong thư viện của coach,
-- kể cả thực phẩm đang ẩn và bất kể đơn vị tính (không gồm Unit)
CREATE UNIQUE INDEX [IX_Foods_CoachId_NameKey] ON [Foods] ([CoachId], [NameKey]);
GO
-- Danh sách thực phẩm: 1 truy vấn theo (CoachId, IsHidden) + LIKE trên SearchKey (NFR-f04-thu-vien-thuc-pham-001)
CREATE INDEX [IX_Foods_CoachId_IsHidden] ON [Foods] ([CoachId], [IsHidden]);
GO
```

`database/changelog/v0.6.0/rollback/0001-food-library.rollback.sql`:
```sql
-- Rollback v0.6.0-0001
DROP TABLE IF EXISTS [Foods];
GO
```

`database/changelog/v0.6.0/0001-food-library.xml`:
```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <!-- @ADR-f04-thu-vien-thuc-pham-001 @ADR-f04-thu-vien-thuc-pham-004: bảng Foods -->
  <changeSet id="v0.6.0-0001-food-library" author="duc.hm4@kiotviet.com">
    <comment>F04: thư viện thực phẩm — Foods (nhóm, đơn vị tính, 4 số liệu dinh dưỡng có đủ hoặc trống cả 4, rowversion)</comment>
    <sqlFile path="scripts/0001-food-library.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO" stripComments="false"/>
    <rollback>
      <sqlFile path="rollback/0001-food-library.rollback.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO"/>
    </rollback>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.6.0/changelog.xml`:
```xml
<?xml version="1.0" encoding="UTF-8"?>
<!-- v0.6.0 = F04 thư viện thực phẩm. Thêm changeset mới TRƯỚC changeset tag. -->
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <include file="0001-food-library.xml" relativeToChangelogFile="true"/>

  <changeSet id="v0.6.0-tag" author="duc.hm4@kiotviet.com">
    <tagDatabase tag="v0.6.0"/>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/db.changelog-master.xml` — thêm sau dòng include `v0.5.0`:
```xml
  <include file="v0.6.0/changelog.xml" relativeToChangelogFile="true"/>
```

- [ ] **Step 8: Application — lỗi, DTO, lệnh lưu, phân loại nhóm/đơn vị**

`backend/src/Coaching.Application/Foods/FoodErrors.cs`:
```csharp
using Coaching.Application.Common;

namespace Coaching.Application.Foods;

/// <summary>Lỗi của thư viện thực phẩm (mã + câu chữ theo bảng API Contracts của tech-design F04).</summary>
public static class FoodErrors
{
    public static readonly Error NotFound =
        new("food.not_found", "Không tìm thấy thực phẩm.", ErrorKind.NotFound);

    // @BR-f04-thu-vien-thuc-pham-002: thực phẩm trùng đang ẩn → kèm Id để web admin gợi ý "Bỏ ẩn thực phẩm đó"
    public static Error Duplicate(Guid? hiddenFoodId) =>
        new("food.duplicate", "Đã có thực phẩm cùng tên.", ErrorKind.Conflict,
            hiddenFoodId is { } id ? new Dictionary<string, object?> { ["hiddenFoodId"] = id } : null);

    // @BR-f04-thu-vien-thuc-pham-014
    public static readonly Error VersionRequired =
        new("food.version_required", "Thiếu phiên bản thực phẩm. Tải lại thực phẩm rồi thử lại.");

    // @BR-f04-thu-vien-thuc-pham-014
    public static readonly Error VersionConflict =
        new("food.version_conflict", "Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất.", ErrorKind.Conflict);

    // @BR-f04-thu-vien-thuc-pham-003
    public static readonly Error GroupRequired = new("food.group_required", "Chọn nhóm thực phẩm.");

    // @BR-f04-thu-vien-thuc-pham-004
    public static readonly Error UnitRequired = new("food.unit_required", "Chọn đơn vị tính.");

    // @BR-f04-thu-vien-thuc-pham-003 @ADR-f04-thu-vien-thuc-pham-003: mã nhóm ngoài 6 nhóm (API Contracts: request.invalid)
    public static readonly Error GroupInvalid = new("request.invalid", "Nhóm thực phẩm không hợp lệ.");

    // @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: mã đơn vị ngoài 5 đơn vị (API Contracts: request.invalid)
    public static readonly Error UnitInvalid = new("request.invalid", "Đơn vị tính không hợp lệ.");
}
```

`backend/src/Coaching.Application/Foods/FoodDtos.cs`:
```csharp
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods;

/// <summary>
/// Chi tiết thực phẩm. <see cref="Group"/>/<see cref="Unit"/>: mã enum (ADR-f04-thu-vien-thuc-pham-003); Kcal…Protein null =
/// không tính macro; <see cref="Version"/>: base64 của rowversion (BR-f04-thu-vien-thuc-pham-014).
/// </summary>
public sealed record FoodDetailDto(
    Guid Id,
    string Name,
    string Group,
    string Unit,
    decimal? Kcal,
    decimal? Carb,
    decimal? Fat,
    decimal? Protein,
    bool IsHidden,
    string Version)
{
    public static FoodDetailDto From(Food f) => new(
        f.Id, f.Name, f.Group.ToString(), f.Unit.ToString(),
        f.Nutrition?.Kcal, f.Nutrition?.Carb, f.Nutrition?.Fat, f.Nutrition?.Protein,
        f.IsHidden,
        StudentVersion.Format(f.Version)); // cùng định dạng version base64 với hồ sơ (ADR-f02-ho-so-hoc-vien-004)
}
```

`backend/src/Coaching.Application/Foods/Commands/SaveFoodCommand.cs`:
```csharp
namespace Coaching.Application.Foods.Commands;

/// <summary>
/// Thân POST/PUT thực phẩm (thay toàn bộ nội dung). <paramref name="Group"/>/<paramref name="Unit"/>: mã enum, không phân biệt
/// hoa/thường (ADR-f04-thu-vien-thuc-pham-003). Kcal…Protein: đủ 4 hoặc trống cả 4 (ADR-f04-thu-vien-thuc-pham-004, nối ở Task 3).
/// <paramref name="Version"/> bắt buộc khi sửa, bị bỏ qua khi thêm.
/// </summary>
public sealed record SaveFoodCommand(
    string? Name,
    string? Group,
    string? Unit,
    decimal? Kcal,
    decimal? Carb,
    decimal? Fat,
    decimal? Protein,
    string? Version);
```

`backend/src/Coaching.Application/Foods/FoodClassification.cs`:
```csharp
using Coaching.Application.Common;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods;

internal static class FoodClassification
{
    /// <summary>
    /// @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: thiếu nhóm/đơn vị → 400 riêng;
    /// mã không thuộc danh sách cố định (kể cả số) → 400 request.invalid. Mã so theo TÊN enum, không phân biệt hoa/thường.
    /// </summary>
    public static Result<(FoodGroup Group, FoodUnit Unit)> Resolve(string? group, string? unit)
    {
        if (string.IsNullOrWhiteSpace(group))
            return FoodErrors.GroupRequired;
        if (!TryParseGroup(group, out var foodGroup))
            return FoodErrors.GroupInvalid;
        if (string.IsNullOrWhiteSpace(unit))
            return FoodErrors.UnitRequired;
        if (!TryParse<FoodUnit>(unit, out var foodUnit))
            return FoodErrors.UnitInvalid;

        return Result<(FoodGroup Group, FoodUnit Unit)>.Success((foodGroup, foodUnit));
    }

    public static bool TryParseGroup(string? text, out FoodGroup group) => TryParse(text, out group);

    private static bool TryParse<T>(string? text, out T value) where T : struct, Enum
    {
        var name = Enum.GetNames<T>().FirstOrDefault(n => string.Equals(n, text?.Trim(), StringComparison.OrdinalIgnoreCase));
        value = name is null ? default : Enum.Parse<T>(name);
        return name is not null;
    }
}
```

- [ ] **Step 9: Application — thêm, sửa, xem thực phẩm + DI**

`backend/src/Coaching.Application/Foods/Commands/CreateFood.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Commands;

public sealed class CreateFoodHandler(
    CurrentCoach currentCoach,
    IFoodRepository foods,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<FoodDetailDto>> HandleAsync(SaveFoodCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        var classified = FoodClassification.Resolve(command.Group, command.Unit); // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004
        if (!classified.IsSuccess)
            return classified.Error!;
        var (group, unit) = classified.Value;

        // @BR-f04-thu-vien-thuc-pham-001 → 400 food.name_required / food.name_too_long
        var food = Food.Create(coach.Id, command.Name, group, unit);

        // @BR-f04-thu-vien-thuc-pham-002: trùng tên chuẩn hoá (kể cả đang ẩn, bất kể đơn vị) → 409; trùng thực phẩm đang ẩn → gợi ý bỏ ẩn
        if (await foods.FindByKeyAsync(coach.Id, food.NameKey, ct) is { } existing)
            return FoodErrors.Duplicate(existing.IsHidden ? existing.Id : null);

        foods.Add(food);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (UniqueConstraintException)
        {
            return FoodErrors.Duplicate(null); // @BR-f04-thu-vien-thuc-pham-002 @ADR-f04-thu-vien-thuc-pham-001: hai request đua nhau
        }

        return FoodDetailDto.From(food);
    }
}
```

`backend/src/Coaching.Application/Foods/Commands/UpdateFood.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Commands;

public sealed class UpdateFoodHandler(
    CurrentCoach currentCoach,
    IFoodRepository foods,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<FoodDetailDto>> HandleAsync(Guid id, SaveFoodCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return FoodErrors.VersionRequired; // @BR-f04-thu-vien-thuc-pham-014

        // NFR-f04-thu-vien-thuc-pham-002: thực phẩm không tồn tại hoặc của coach khác → 404
        if (await foods.GetForUpdateAsync(id, coach.Id, version, ct) is not { } food)
            return FoodErrors.NotFound;

        var classified = FoodClassification.Resolve(command.Group, command.Unit);
        if (!classified.IsSuccess)
            return classified.Error!;
        var (group, unit) = classified.Value;

        food.Rename(command.Name); // @BR-f04-thu-vien-thuc-pham-001
        food.Classify(group, unit); // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004

        // @BR-f04-thu-vien-thuc-pham-002: đổi thành tên của thực phẩm KHÁC → 409 (giữ tên cũ); trùng chính nó (đổi hoa/thường) → lưu được
        if (await foods.FindByKeyAsync(coach.Id, food.NameKey, ct) is { } other && other.Id != food.Id)
            return FoodErrors.Duplicate(other.IsHidden ? other.Id : null);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return FoodErrors.VersionConflict; // @BR-f04-thu-vien-thuc-pham-014
        }
        catch (UniqueConstraintException)
        {
            return FoodErrors.Duplicate(null); // @BR-f04-thu-vien-thuc-pham-002: hai request đua nhau
        }

        // @BR-f04-thu-vien-thuc-pham-013: chỉ bản trong thư viện đổi; thực đơn (F05) giữ bản chụp số liệu
        return FoodDetailDto.From(food);
    }
}
```

`backend/src/Coaching.Application/Foods/Queries/GetFood.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Queries;

public sealed class GetFoodHandler(CurrentCoach currentCoach, IFoodRepository foods)
{
    public async Task<Result<FoodDetailDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f04-thu-vien-thuc-pham-002: thực phẩm của coach khác coi như không tồn tại
        if (await foods.GetAsync(id, coach.Id, ct) is not { } food)
            return FoodErrors.NotFound;

        return FoodDetailDto.From(food);
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm `using Coaching.Application.Foods.Commands;` và `using Coaching.Application.Foods.Queries;` (sau các `using Coaching.Application.Exercises…`), rồi trước dòng comment `// @ADR-f03-thu-vien-bai-tap-004: F05 đăng ký lại IExerciseUsage …`:
```csharp
        services.AddScoped<CreateFoodHandler>(); // @ADR-f04-thu-vien-thuc-pham-001
        services.AddScoped<UpdateFoodHandler>(); // @BR-f04-thu-vien-thuc-pham-014
        services.AddScoped<GetFoodHandler>();
```

- [ ] **Step 10: Infrastructure — cấu hình EF `Food`, repository, DbSet, DI**

`backend/src/Coaching.Infrastructure/Persistence/Configurations/FoodConfiguration.cs`:
```csharp
using Coaching.Domain.Coaches;
using Coaching.Domain.Foods;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f04-thu-vien-thuc-pham-001: bảng Foods (Liquibase v0.6.0-0001).</summary>
internal sealed class FoodConfiguration : IEntityTypeConfiguration<Food>
{
    private const int CodeMaxLength = 20;

    public void Configure(EntityTypeBuilder<Food> builder)
    {
        builder.ToTable("Foods");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.Name).HasMaxLength(Food.NameMaxLength).IsRequired();
        builder.Property(f => f.NameKey).HasMaxLength(Food.KeyMaxLength).IsRequired();
        builder.Property(f => f.SearchKey).HasMaxLength(Food.KeyMaxLength).IsRequired();

        // @ADR-f04-thu-vien-thuc-pham-003: nhóm/đơn vị lưu mã enum dạng chuỗi
        builder.Property(f => f.Group).HasColumnName("Group").HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();
        builder.Property(f => f.Unit).HasConversion<string>().HasMaxLength(CodeMaxLength).IsRequired();

        // @ADR-f04-thu-vien-thuc-pham-004: 4 thuộc tính private của aggregate ↔ 4 cột decimal(9,2) NULL; Nutrition chỉ là cách đọc
        foreach (var column in new[] { "Kcal", "Carb", "Fat", "Protein" })
            builder.Property<decimal?>(column).HasPrecision(9, 2);
        builder.Ignore(f => f.Nutrition);

        // @BR-f04-thu-vien-thuc-pham-002 @ADR-f04-thu-vien-thuc-pham-001: chốt chặn cuối khi hai request đua (không gồm Unit)
        builder.HasIndex(f => new { f.CoachId, f.NameKey }).IsUnique();
        builder.HasIndex(f => new { f.CoachId, f.IsHidden });
        builder.HasOne<Coach>().WithMany().HasForeignKey(f => f.CoachId).OnDelete(DeleteBehavior.Restrict);

        // @BR-f04-thu-vien-thuc-pham-014: rowversion là concurrency token của mọi lệnh sửa
        builder.Property(f => f.Version).IsRowVersion();
        builder.Ignore(f => f.DomainEvents);
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs`:
```csharp
using Coaching.Domain.Foods;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Persistence.Repositories;

internal sealed class FoodRepository(AppDbContext db) : IFoodRepository
{
    public Task<Food?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        db.Foods.SingleOrDefaultAsync(f => f.Id == id && f.CoachId == coachId, ct);

    public async Task<Food?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default)
    {
        var food = await GetAsync(id, coachId, ct);
        if (food is not null)
            db.Entry(food).Property(f => f.Version).OriginalValue = expectedVersion; // @BR-f04-thu-vien-thuc-pham-014
        return food;
    }

    // @BR-f04-thu-vien-thuc-pham-002: theo chỉ mục duy nhất (CoachId, NameKey) — gồm cả thực phẩm đang ẩn, mọi đơn vị
    public Task<Food?> FindByKeyAsync(Guid coachId, string nameKey, CancellationToken ct = default) =>
        db.Foods.AsNoTracking().SingleOrDefaultAsync(f => f.CoachId == coachId && f.NameKey == nameKey, ct);

    public void Add(Food f) => db.Foods.Add(f);

    public void Remove(Food f) => db.Foods.Remove(f);
}
```

`backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs` — thêm `using Coaching.Domain.Foods;` và sau `public DbSet<Exercise> Exercises => Set<Exercise>();`:
```csharp

    public DbSet<Food> Foods => Set<Food>();
```

`backend/src/Coaching.Infrastructure/DependencyInjection.cs` — thêm `using Coaching.Domain.Foods;` và sau dòng đăng ký `IExerciseRepository`:
```csharp
        services.AddScoped<IFoodRepository, FoodRepository>(); // @ADR-f04-thu-vien-thuc-pham-001
```

- [ ] **Step 11: Api — `FoodsController` (POST, GET {id}, PUT {id})**

`backend/src/Coaching.Api/Controllers/Admin/FoodsController.cs`:
```csharp
using Coaching.Api.Common;
using Coaching.Application.Foods;
using Coaching.Application.Foods.Commands;
using Coaching.Application.Foods.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Admin;

/// <summary>Thư viện thực phẩm của coach đang đăng nhập (AdminOnly — NFR-f04-thu-vien-thuc-pham-002).</summary>
public sealed class FoodsController : AdminControllerBase
{
    // @ADR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-002
    [HttpPost]
    [ProducesResponseType<FoodDetailDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] SaveFoodCommand command, [FromServices] CreateFoodHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : result.Error!.ToProblem(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<FoodDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, [FromServices] GetFoodHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @BR-f04-thu-vien-thuc-pham-014: bắt buộc version
    [HttpPut("{id:guid}")]
    [ProducesResponseType<FoodDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveFoodCommand command, [FromServices] UpdateFoodHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);
}
```

- [ ] **Step 12: Chạy integration test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Foods"`
Expected: PASS — `FoodSchemaTests` (1 + 2 case) và `FoodCrudTests` (19 test/case) `Passed`, `Failed: 0`. Nếu `Changelog_v0_6_0_creates_the_foods_table` báo thiếu cột `Kcal…` trong model EF (shadow property thay vì thuộc tính private): kiểm lại tên chuỗi trong `FoodConfiguration` trùng đúng tên thuộc tính private của `Food`.

- [ ] **Step 13: Acceptance — `FoodApi` + bind Rule BR-001, 003, 004 và 5 scenario `@api` của BR-002**

`backend/tests/Coaching.Acceptance/Support/FoodApi.cs`:
```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Foods;
using Coaching.Application.Foods.Commands;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>Gọi /api/admin/foods bằng phiên coach; nhớ Id thực phẩm theo tên trong scenario. Đọc KHÔNG ghi đè ctx.LastResponse.</summary>
public sealed class FoodApi(AcceptanceContext ctx, StudentApi coach)
{
    public const string Url = "/api/admin/foods";

    /// <summary>@ADR-f04-thu-vien-thuc-pham-003: nhãn nhóm trong living doc → mã enum API.</summary>
    public static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    {
        ["Đạm"] = "Protein",
        ["Tinh bột"] = "Carb",
        ["Chất béo"] = "Fat",
        ["Trái cây"] = "Fruit",
        ["Rau"] = "Vegetable",
        ["Khác"] = "Other",
    };

    /// <summary>@ADR-f04-thu-vien-thuc-pham-003: nhãn đơn vị trong living doc → mã enum API.</summary>
    public static readonly IReadOnlyDictionary<string, string> Units = new Dictionary<string, string>
    {
        ["gram"] = "Gram",
        ["quả"] = "Piece",
        ["scoop"] = "Scoop",
        ["muỗng"] = "Spoon",
        ["thìa"] = "Teaspoon",
    };

    public Dictionary<string, Guid> Ids { get; } = new();

    public Guid IdOf(string name) =>
        Ids.TryGetValue(name, out var id) ? id : throw new InvalidOperationException($"Scenario chưa tạo thực phẩm \"{name}\".");

    public static SaveFoodCommand Command(string? name, string? group, string? unit) =>
        new(name, group is null ? null : Groups[group], unit is null ? null : Units[unit], null, null, null, null, null);

    public async Task<HttpResponseMessage> TryCreateAsync(SaveFoodCommand command)
    {
        var response = await ctx.SendJsonAsync(HttpMethod.Post, Url, command, coach.AdminToken);
        if (response.StatusCode == HttpStatusCode.Created)
        {
            var created = (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
            Ids[created.Name] = created.Id;
        }
        return response;
    }

    public Task<HttpResponseMessage> TryCreateAsync(string? name, string? group, string? unit) =>
        TryCreateAsync(Command(name, group, unit));

    public async Task<FoodDetailDto> CreateOkAsync(string name, string group, string unit,
        Func<SaveFoodCommand, SaveFoodCommand>? change = null)
    {
        var command = Command(name, group, unit);
        var response = await TryCreateAsync(change is null ? command : change(command));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await GetAsync(name);
    }

    public async Task<HttpResponseMessage> TryGetAsync(Guid id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Url}/{id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coach.AdminToken);
        return await ctx.Client().SendAsync(request);
    }

    public async Task<FoodDetailDto> GetAsync(string name)
    {
        using var response = await TryGetAsync(IdOf(name));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
    }

    public static SaveFoodCommand ToCommand(FoodDetailDto d) =>
        new(d.Name, d.Group, d.Unit, d.Kcal, d.Carb, d.Fat, d.Protein, d.Version);

    /// <summary>PUT thực phẩm: đọc bản hiện tại, áp <paramref name="change"/>, gửi kèm version (mặc định: bản vừa đọc).</summary>
    public async Task<HttpResponseMessage> TryUpdateAsync(string name, Func<SaveFoodCommand, SaveFoodCommand> change,
        string? version = null)
    {
        var current = await GetAsync(name);
        var command = change(ToCommand(current)) with { Version = version ?? current.Version };
        var response = await ctx.SendJsonAsync(HttpMethod.Put, $"{Url}/{current.Id}", command, coach.AdminToken);
        if (response.IsSuccessStatusCode)
        {
            var saved = (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
            Ids[saved.Name] = saved.Id;
        }
        return response;
    }

    /// <summary>Đặt thực phẩm ở trạng thái đã ẩn thẳng trong DB (API ẩn có ở Task 4).</summary>
    public async Task HideAsync(string name)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Foods] SET [IsHidden] = 1 WHERE [Id] = {IdOf(name)}");
    }

    public Task AssertErrorAsync(HttpStatusCode status, string code) => coach.AssertErrorAsync(status, code);
}
```

`backend/tests/Coaching.Acceptance/Steps/FoodSteps.cs`:
```csharp
using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class FoodSteps(AcceptanceContext ctx, FoodApi foods)
{
    // @BR-f04-thu-vien-thuc-pham-002 (dùng lại ở BR-008, 009, 010, 014)
    [Given(@"^thư viện có thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)""$")]
    public Task LibraryHas(string name, string group, string unit) => foods.CreateOkAsync(name, group, unit);

    // @BR-f04-thu-vien-thuc-pham-002 (dùng lại ở BR-008)
    [Given(@"^thư viện có thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)"" đang ẩn$")]
    public async Task LibraryHasHidden(string name, string group, string unit)
    {
        await foods.CreateOkAsync(name, group, unit);
        await foods.HideAsync(name);
    }

    // @BR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004
    [When(@"^coach thêm thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)""$")]
    public Task Add(string name, string group, string unit) => foods.TryCreateAsync(name, group, unit);

    // @BR-f04-thu-vien-thuc-pham-001
    [When(@"^coach thêm thực phẩm với tên chỉ có khoảng trắng nhóm ""([^""]*)"" tính theo ""([^""]*)""$")]
    public Task AddBlankName(string group, string unit) => foods.TryCreateAsync("   ", group, unit);

    // @BR-f04-thu-vien-thuc-pham-001
    [When(@"^coach thêm thực phẩm có tên dài (\d+) ký tự nhóm ""([^""]*)"" tính theo ""([^""]*)""$")]
    public Task AddLongName(int length, string group, string unit) => foods.TryCreateAsync(new string('a', length), group, unit);

    // @BR-f04-thu-vien-thuc-pham-003
    [When(@"^coach thêm thực phẩm ""([^""]*)"" chưa chọn nhóm tính theo ""([^""]*)""$")]
    public Task AddWithoutGroup(string name, string unit) => foods.TryCreateAsync(name, null, unit);

    // @BR-f04-thu-vien-thuc-pham-004
    [When(@"^coach thêm thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" chưa chọn đơn vị$")]
    public Task AddWithoutUnit(string name, string group) => foods.TryCreateAsync(name, group, null);

    // @BR-f04-thu-vien-thuc-pham-002
    [When(@"^coach đổi tên ""([^""]*)"" thành ""([^""]*)""$")]
    public Task Rename(string name, string newName) => foods.TryUpdateAsync(name, c => c with { Name = newName });

    // @BR-f04-thu-vien-thuc-pham-001
    [Then(@"^thư viện có thực phẩm ""([^""]*)""$")]
    public async Task LibraryContains(string name)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        Assert.Equal(name, (await foods.GetAsync(name)).Name);
    }

    // @BR-f04-thu-vien-thuc-pham-003
    [Then(@"^thư viện có thực phẩm ""([^""]*)"" thuộc nhóm ""([^""]*)""$")]
    public async Task HasGroup(string name, string group) =>
        Assert.Equal(FoodApi.Groups[group], (await foods.GetAsync(name)).Group);

    // @BR-f04-thu-vien-thuc-pham-004
    [Then(@"^thư viện có thực phẩm ""([^""]*)"" tính theo ""([^""]*)""$")]
    public async Task HasUnit(string name, string unit) =>
        Assert.Equal(FoodApi.Units[unit], (await foods.GetAsync(name)).Unit);

    // @BR-f04-thu-vien-thuc-pham-002
    [Then(@"^(?:thực phẩm không được thêm|thay đổi không được lưu) vì đã có thực phẩm cùng tên$")]
    public Task Duplicate() => foods.AssertErrorAsync(HttpStatusCode.Conflict, "food.duplicate");

    // @BR-f04-thu-vien-thuc-pham-002: lỗi trùng chỉ tới thực phẩm đang ẩn
    [Then(@"^coach được gợi ý bỏ ẩn thực phẩm ""([^""]*)""$")]
    public async Task SuggestedToUnhide(string name)
    {
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        Assert.Equal(foods.IdOf(name), json.RootElement.GetProperty("hiddenFoodId").GetGuid());
        Assert.True((await foods.GetAsync(name)).IsHidden);
    }

    // @BR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004
    [Then(@"^thực phẩm không được thêm vì thiếu (tên|nhóm macro|đơn vị tính)$")]
    public Task Missing(string what) => foods.AssertErrorAsync(HttpStatusCode.BadRequest, what switch
    {
        "tên" => "food.name_required",
        "nhóm macro" => "food.group_required",
        _ => "food.unit_required",
    });

    // @BR-f04-thu-vien-thuc-pham-001
    [Then(@"^thực phẩm không được thêm vì tên quá 100 ký tự$")]
    public Task NameTooLong() => foods.AssertErrorAsync(HttpStatusCode.BadRequest, "food.name_too_long");

    // @BR-f04-thu-vien-thuc-pham-002: lần đổi tên bị từ chối → giữ tên cũ
    [Then(@"^thư viện vẫn có thực phẩm ""([^""]*)""$")]
    public async Task StillHas(string name) => Assert.Equal(name, (await foods.GetAsync(name)).Name);
}
```

- [ ] **Step 14: Chạy acceptance — kỳ vọng PASS cho Rule BR-001, 003, 004 và 5/6 scenario `@api` của BR-002**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f04-thu-vien-thuc-pham-001|Category=BR-f04-thu-vien-thuc-pham-002|Category=BR-f04-thu-vien-thuc-pham-003|Category=BR-f04-thu-vien-thuc-pham-004)&Category!=web&Category!=manual"`
Expected: 12 scenario/example `Passed` (BR-001 ×3, BR-002 ×5 — outline 3 example + "Thực phẩm trùng với một thực phẩm đang ẩn" + "Đổi tên trùng với thực phẩm khác thì giữ tên cũ", BR-003 ×2, BR-004 ×2). Đúng 1 `Failed` với `No matching step definition found`: BR-002 "Sửa số liệu và giữ nguyên tên của chính thực phẩm đó" (bind ở Task 3). Không lỗi khác.

- [ ] **Step 15: Verify tổng backend**

Run: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: Build thành công (0 warning). Mọi test `Passed` trừ 17 scenario `@api` của `thu-vien-thuc-pham.feature` fail `No matching step definition found` (interim rule): BR-002 "Sửa số liệu và giữ nguyên tên của chính thực phẩm đó" và BR-014 "Lưu dựa trên bản cũ bị từ chối" (Task 3); BR-005 ×3, BR-006 ×3, BR-007 ×3, BR-012 ×1 (Task 3); BR-008 ×2, BR-009 ×1 (Task 4/5); BR-010 "Từ khoá không khớp thực phẩm nào", BR-011 ×1 (Task 5). Không lỗi khác.

- [ ] **Step 16: Commit**

```bash
git add database/changelog/db.changelog-master.xml database/changelog/v0.6.0 backend/src/Coaching.Domain/Foods backend/src/Coaching.Application/Foods backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/FoodConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs backend/src/Coaching.Infrastructure/Persistence/AppDbContext.cs backend/src/Coaching.Infrastructure/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/FoodsController.cs backend/tests/Coaching.Domain.Tests/Foods/FoodTests.cs backend/tests/Coaching.Api.IntegrationTests/Foods backend/tests/Coaching.Acceptance/Support/FoodApi.cs backend/tests/Coaching.Acceptance/Steps/FoodSteps.cs
git commit -m "$(cat <<'EOF'
feat(foods): food library schema v0.6.0, create/read/versioned update, duplicate name incl. hidden, fixed groups and units (BR-f04-thu-vien-thuc-pham-001..004, 013, 014)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

### Task 3: Số liệu dinh dưỡng (kcal, Carb, Fat, Protein)

**Files:**
- Modify: `backend/src/Coaching.Domain/Foods/FoodNutrition.cs` (`Create` + giới hạn), `backend/src/Coaching.Domain/Foods/Food.cs` (`SetNutrition`)
- Modify: `backend/src/Coaching.Application/Foods/Commands/CreateFood.cs`, `backend/src/Coaching.Application/Foods/Commands/UpdateFood.cs`
- Test: `backend/tests/Coaching.Domain.Tests/Foods/FoodNutritionTests.cs` (mới)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Foods/FoodNutritionApiTests.cs` (mới)
- Acceptance: Modify `backend/tests/Coaching.Acceptance/Support/FoodApi.cs` (`Number`, `BasisOf`); Create `backend/tests/Coaching.Acceptance/Steps/FoodNutritionSteps.cs`
- Living docs bind: Rule `@BR-f04-thu-vien-thuc-pham-005`, `006`, `007`, `012` + scenario `@api` của `@BR-f04-thu-vien-thuc-pham-002` "Sửa số liệu và giữ nguyên tên của chính thực phẩm đó" và của `@BR-f04-thu-vien-thuc-pham-014` "Lưu dựa trên bản cũ bị từ chối" (chờ từ Task 2). KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes (Task 2): `Food` (4 thuộc tính private `Kcal/Carb/Fat/Protein`, `Nutrition`), `FoodNutrition` (khung), `SaveFoodCommand.Kcal/Carb/Fat/Protein`, `CreateFoodHandler`, `UpdateFoodHandler`, `FoodDetailDto`, `FoodRequests.Command/CreateAsync/GetAsync/UpdateAsync/AssertProblemAsync/UniqueName`, `FoodApi.Command/TryCreateAsync/CreateOkAsync/GetAsync/TryUpdateAsync/AssertErrorAsync/Groups/Units`, `FoodSteps` (không trùng regex).
- Produces:
  - Domain: `FoodNutrition.Create(decimal? kcal, decimal? carb, decimal? fat, decimal? protein)` → `FoodNutrition?` (cả 4 null → `null`; thiếu một phần → `food.nutrition_incomplete`; có số < 0 → `food.nutrition_negative`; quá 2 chữ số thập phân → `food.nutrition_precision`; > 9 999 999,99 (sức chứa `decimal(9,2)`) → `food.nutrition_too_large`); `FoodNutrition.MaxValue`; `Food.SetNutrition(FoodNutrition? nutrition)`.
  - Application: POST/PUT ghi số liệu từ `SaveFoodCommand` (thay toàn bộ: cả 4 null = xoá số liệu → không tính macro).
  - Acceptance: `FoodApi.Number(string)` ("2,6" → 2.6m), `FoodApi.BasisOf(string unitCode)` ("100g", "1 quả", "1 scoop", "1 muỗng", "1 thìa").

**Owns:** `@BR-f04-thu-vien-thuc-pham-005`, `@BR-f04-thu-vien-thuc-pham-006`, `@BR-f04-thu-vien-thuc-pham-007`, `@BR-f04-thu-vien-thuc-pham-012` | `@ADR-f04-thu-vien-thuc-pham-004`

Ghi chú bind step (đã soát `Steps/*.cs` gồm `FoodSteps` của Task 2 — không trùng; mọi regex neo `^…$`; số trong living doc dùng dấu phẩy thập phân, regex `(-?[\d,]+)`):
| Step trong living doc | Binding |
|---|---|
| `coach thêm thực phẩm "…" nhóm "…" tính theo "…" với N kcal, Carb N, Fat N, Protein N` | **mới** `FoodNutritionSteps.AddWithNutrition` (BR-005, 006, 007, 012) |
| `coach thêm thực phẩm "…" nhóm "…" tính theo "…" không có số liệu dinh dưỡng` | **mới** `AddWithoutNutrition` |
| `coach thêm thực phẩm "…" nhóm "…" tính theo "…" chỉ có N kcal, Carb N, Fat N và thiếu Protein` | **mới** `AddWithoutProtein` |
| `thư viện có thực phẩm "…" nhóm "…" tính theo "…" với N kcal, Carb N, Fat N, Protein N` (Given) | **mới** `LibraryHasWithNutrition` (BR-002, BR-014) |
| `coach sửa Protein của "…" thành N` | **mới** `UpdateProtein` (BR-002) |
| `coach mở "…" ở hai nơi` / `nơi thứ nhất đã lưu "…" với N kcal` / `nơi thứ hai lưu "…" với N kcal` | **mới** `OpenTwice` / `FirstPlaceSaved` / `SecondPlaceSaves` (BR-014) |
| `"…" được ghi là số liệu trên …` | **mới** `RecordedPer` (BR-005) |
| `"…" có N kcal, Carb N, Fat N, Protein N` / `"…" có N kcal` / `"…" có Protein N` | **mới** `HasNutrition` / `HasKcal` / `HasProtein` |
| `thực phẩm không được thêm vì số liệu không được âm` / `… vì số liệu chỉ được tối đa 2 chữ số thập phân` / `… vì phải có đủ cả bốn số liệu hoặc không có số liệu nào` | **mới** `Negative` / `Precision` / `Incomplete` |
| `thư viện có "…" là thực phẩm không tính macro` / `thư viện có "…" là thực phẩm có số liệu dinh dưỡng bằng 0` | **mới** `NoMacros` / `ZeroNutrition` |
| `thay đổi của nơi thứ hai bị từ chối vì thực phẩm vừa được sửa ở nơi khác` | **mới** `SecondPlaceRejected` (BR-014) |
| `@manual` BR-013 (`thư viện có thực phẩm "…" với Protein 22,5`, `thực đơn của một học viên …`) | không bind (`Category!=manual`, chờ F05). Step `coach sửa Protein của "…" thành 23` của scenario này trùng chữ với `UpdateProtein` — dùng chung khi F05 bật |

- [ ] **Step 1: Viết Domain test cho số liệu dinh dưỡng**

`backend/tests/Coaching.Domain.Tests/Foods/FoodNutritionTests.cs`:
```csharp
using System.Globalization;
using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Tests.Foods;

public sealed class FoodNutritionTests
{
    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    /// <summary>InlineData không chứa được decimal — truyền chuỗi bất biến văn hoá ("2.6").</summary>
    private static decimal? D(string? text) => text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);

    // @BR-f04-thu-vien-thuc-pham-007 @ADR-f04-thu-vien-thuc-pham-004: không có số liệu nào → thực phẩm không tính macro (null)
    [Fact]
    public void BR007_No_values_means_no_macros() => Assert.Null(FoodNutrition.Create(null, null, null, null));

    // @BR-f04-thu-vien-thuc-pham-007: cả bốn bằng 0 là CÓ số liệu — khác với không tính macro
    [Fact]
    public void BR007_All_zero_is_nutrition_not_absence() =>
        Assert.Equal(new FoodNutrition(0, 0, 0, 0), FoodNutrition.Create(0, 0, 0, 0));

    // @BR-f04-thu-vien-thuc-pham-007: thiếu bất kỳ số nào trong bốn → không lưu
    [Theory]
    [InlineData(null, "0", "2.6", "22.5")]
    [InlineData("120", null, "2.6", "22.5")]
    [InlineData("120", "0", null, "22.5")]
    [InlineData("120", "0", "2.6", null)]
    public void BR007_Partial_values_are_rejected(string? kcal, string? carb, string? fat, string? protein) =>
        Assert.Equal("food.nutrition_incomplete", ErrorOf(() => FoodNutrition.Create(D(kcal), D(carb), D(fat), D(protein))));

    // @BR-f04-thu-vien-thuc-pham-006: số không âm, giữ đúng số nhập (21,13), không giới hạn tối đa theo nghiệp vụ
    [Fact]
    public void BR006_Non_negative_values_are_kept_exactly()
    {
        Assert.Equal(new FoodNutrition(654m, 0m, 65.2m, 21.13m), FoodNutrition.Create(654m, 0m, 65.2m, 21.13m));
        Assert.Equal(1_000_000m, FoodNutrition.Create(1_000_000m, 0m, 0m, 0m)!.Kcal);
        Assert.Equal(2.6m, FoodNutrition.Create(120m, 0m, 2.600m, 22.5m)!.Fat); // 2.600 = 2,6: vẫn ≤ 2 chữ số thập phân
    }

    // @BR-f04-thu-vien-thuc-pham-006: bất kỳ số nào âm → không lưu
    [Theory]
    [InlineData("-1", "0", "0", "0")]
    [InlineData("588", "-0.01", "50.4", "25.1")]
    [InlineData("588", "19.6", "-1", "25.1")]
    [InlineData("588", "19.6", "50.4", "-25.1")]
    public void BR006_Negative_values_are_rejected(string kcal, string carb, string fat, string protein) =>
        Assert.Equal("food.nutrition_negative", ErrorOf(() => FoodNutrition.Create(D(kcal), D(carb), D(fat), D(protein))));

    // @BR-f04-thu-vien-thuc-pham-006: quá 2 chữ số thập phân → không lưu
    [Fact]
    public void BR006_More_than_two_decimals_is_rejected()
    {
        Assert.Equal("food.nutrition_precision", ErrorOf(() => FoodNutrition.Create(120m, 0m, 2.6m, 23.456m)));
        Assert.Equal("food.nutrition_precision", ErrorOf(() => FoodNutrition.Create(120.001m, 0m, 2.6m, 22.5m)));
    }

    // @ADR-f04-thu-vien-thuc-pham-004: chặn kỹ thuật theo sức chứa decimal(9,2) — tránh lỗi 500 khi ghi DB
    [Fact]
    public void ADR004_Values_beyond_column_capacity_are_rejected()
    {
        Assert.Equal(FoodNutrition.MaxValue, FoodNutrition.Create(FoodNutrition.MaxValue, 0m, 0m, 0m)!.Kcal);
        Assert.Equal("food.nutrition_too_large", ErrorOf(() => FoodNutrition.Create(10_000_000m, 0m, 0m, 0m)));
    }

    // @BR-f04-thu-vien-thuc-pham-012: kcal là đúng số coach nhập — không tính lại theo 4C + 9F + 4P
    [Fact]
    public void BR012_Kcal_is_kept_as_entered()
    {
        Assert.Equal(121m, FoodNutrition.Create(121m, 0m, 13.5m, 0m)!.Kcal); // công thức ra 121,5
        Assert.Equal(120m, FoodNutrition.Create(120m, 0m, 2.6m, 22.5m)!.Kcal); // công thức ra 113,4
    }

    // @BR-f04-thu-vien-thuc-pham-005 @ADR-f04-thu-vien-thuc-pham-004: số liệu của thực phẩm là số trên cơ sở của đơn vị
    // (100g / 1 đơn vị) — aggregate giữ nguyên số, không quy đổi khi đổi đơn vị; null = không tính macro
    [Fact]
    public void BR005_Food_keeps_nutrition_per_its_unit_basis_and_can_clear_it()
    {
        var food = Food.Create(Guid.NewGuid(), "Trứng gà (quả lớn ~50g)", FoodGroup.Protein, FoodUnit.Piece);

        food.SetNutrition(FoodNutrition.Create(72m, 0.4m, 4.8m, 6.3m));
        Assert.Equal(new FoodNutrition(72m, 0.4m, 4.8m, 6.3m), food.Nutrition);

        food.Classify(FoodGroup.Protein, FoodUnit.Gram);
        Assert.Equal(new FoodNutrition(72m, 0.4m, 4.8m, 6.3m), food.Nutrition);

        food.SetNutrition(null);
        Assert.Null(food.Nutrition);
    }
}
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Foods.FoodNutritionTests"`
Expected: FAIL — build error `CS0117: 'FoodNutrition' does not contain a definition for 'Create'` và `'Food' does not contain a definition for 'SetNutrition'`.

- [ ] **Step 3: Domain — `FoodNutrition.Create`, `Food.SetNutrition`**

`backend/src/Coaching.Domain/Foods/FoodNutrition.cs` (thay toàn bộ):
```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Foods;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-004: số liệu dinh dưỡng đủ 4 số (kcal, Carb, Fat, Protein) trên 100g (gram) hoặc trên 1 đơn vị
/// (@BR-f04-thu-vien-thuc-pham-005). Thực phẩm không tính macro: Food.Nutrition = null.
/// </summary>
public sealed record FoodNutrition(decimal Kcal, decimal Carb, decimal Fat, decimal Protein)
{
    /// <summary>Sức chứa của cột decimal(9,2) — chặn kỹ thuật, không phải giới hạn nghiệp vụ (spec: không giới hạn tối đa).</summary>
    public const decimal MaxValue = 9_999_999.99m;

    public static FoodNutrition? Create(decimal? kcal, decimal? carb, decimal? fat, decimal? protein)
    {
        decimal?[] values = [kcal, carb, fat, protein];

        // @BR-f04-thu-vien-thuc-pham-007: trống cả 4 = không tính macro; thiếu một phần → không lưu
        if (values.All(v => v is null))
            return null;
        if (values.Any(v => v is null))
            throw new DomainException("food.nutrition_incomplete",
                "Nhập đủ cả 4 số kcal, Carb, Fat, Protein hoặc để trống cả 4.");

        // @BR-f04-thu-vien-thuc-pham-006: không âm, tối đa 2 chữ số thập phân
        if (values.Any(v => v < 0))
            throw new DomainException("food.nutrition_negative", "Số liệu dinh dưỡng không được âm.");
        if (values.Any(v => v is { } value && value != Math.Round(value, 2)))
            throw new DomainException("food.nutrition_precision", "Số liệu dinh dưỡng tối đa 2 chữ số thập phân.");
        if (values.Any(v => v > MaxValue))
            throw new DomainException("food.nutrition_too_large", "Số liệu dinh dưỡng quá lớn.");

        // @BR-f04-thu-vien-thuc-pham-012: kcal giữ đúng số nhập, không tính lại từ macro
        return new FoodNutrition(kcal!.Value, carb!.Value, fat!.Value, protein!.Value);
    }
}
```

`backend/src/Coaching.Domain/Foods/Food.cs` — thêm sau method `Classify`:
```csharp

    // @ADR-f04-thu-vien-thuc-pham-004: số liệu đã kiểm bởi FoodNutrition.Create (BR-f04-thu-vien-thuc-pham-006, 007, 012);
    // null = không tính macro (cả 4 cột null)
    public void SetNutrition(FoodNutrition? nutrition)
    {
        Kcal = nutrition?.Kcal;
        Carb = nutrition?.Carb;
        Fat = nutrition?.Fat;
        Protein = nutrition?.Protein;
    }
```

- [ ] **Step 4: Chạy Domain test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Foods"`
Expected: PASS — `FoodNutritionTests` (15 test/case) và `FoodTests` (14) `Passed`, `Failed: 0`.

- [ ] **Step 5: Viết integration test — POST/PUT ghi số liệu, lỗi số liệu qua API**

`backend/tests/Coaching.Api.IntegrationTests/Foods/FoodNutritionApiTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Foods;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodNutritionApiTests(ApiFactory factory)
{
    private static string Name(string label) => FoodRequests.UniqueName(label);

    private static decimal?[] Values(FoodDetailDto d) => [d.Kcal, d.Carb, d.Fat, d.Protein];

    // @BR-f04-thu-vien-thuc-pham-006 @BR-f04-thu-vien-thuc-pham-005 @ADR-f04-thu-vien-thuc-pham-004: số không âm giữ đúng
    // như nhập (21,13 không sai số) và là số trên cơ sở của đơn vị (gram: 100g; quả: 1 quả)
    [Fact]
    public async Task BR006_Nutrition_round_trips_exactly()
    {
        var admin = await factory.AdminClientAsync();

        var walnut = await FoodRequests.CreateAsync(admin, Name("Óc chó"), "Fat", "Gram",
            c => c with { Kcal = 654m, Carb = 0m, Fat = 65.2m, Protein = 21.13m });
        var egg = await FoodRequests.CreateAsync(admin, Name("Trứng gà (quả lớn ~50g)"), "Protein", "Piece",
            c => c with { Kcal = 72m, Carb = 0.4m, Fat = 4.8m, Protein = 6.3m });

        Assert.Equal(new decimal?[] { 654m, 0m, 65.2m, 21.13m }, Values(walnut));
        Assert.Equal(new decimal?[] { 654m, 0m, 65.2m, 21.13m }, Values(await FoodRequests.GetAsync(admin, walnut.Id)));
        Assert.Equal(("Piece", 72m), (egg.Unit, egg.Kcal!.Value));
    }

    // @BR-f04-thu-vien-thuc-pham-007: không có số liệu nào → không tính macro (null); cả 4 bằng 0 → có số liệu bằng 0
    [Fact]
    public async Task BR007_No_values_and_all_zero_are_different()
    {
        var admin = await factory.AdminClientAsync();

        var salt = await FoodRequests.CreateAsync(admin, Name("Muối hồng"), "Other", "Gram");
        var water = await FoodRequests.CreateAsync(admin, Name("Nước lọc"), "Other", "Gram",
            c => c with { Kcal = 0m, Carb = 0m, Fat = 0m, Protein = 0m });

        Assert.Equal(new decimal?[] { null, null, null, null }, Values(await FoodRequests.GetAsync(admin, salt.Id)));
        Assert.Equal(new decimal?[] { 0m, 0m, 0m, 0m }, Values(await FoodRequests.GetAsync(admin, water.Id)));
    }

    // @BR-f04-thu-vien-thuc-pham-007 @BR-f04-thu-vien-thuc-pham-006: lỗi số liệu → 400 kèm mã, không tạo
    [Fact]
    public async Task BR006_BR007_Invalid_nutrition_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var command = FoodRequests.Command(Name("Ức gà (cân sống)")) with { Kcal = 120m, Carb = 0m, Fat = 2.6m, Protein = 22.5m };

        await FoodRequests.AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, command with { Protein = null }),
            HttpStatusCode.BadRequest, "food.nutrition_incomplete");
        await FoodRequests.AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, command with { Fat = -1m }),
            HttpStatusCode.BadRequest, "food.nutrition_negative");
        await FoodRequests.AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, command with { Protein = 23.456m }),
            HttpStatusCode.BadRequest, "food.nutrition_precision");
        await FoodRequests.AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, command with { Kcal = 10_000_000m }),
            HttpStatusCode.BadRequest, "food.nutrition_too_large");

        // đúng lệnh hợp lệ vẫn tạo được → các lần trên không để lại bản ghi trùng tên
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(FoodRequests.Url, command)).StatusCode);
    }

    // @BR-f04-thu-vien-thuc-pham-006: số liệu không phải số ("abc") → 400 request.invalid (model binding)
    [Fact]
    public async Task BR006_Non_numeric_value_is_rejected()
    {
        var admin = await factory.AdminClientAsync();

        var response = await admin.PostAsJsonAsync(FoodRequests.Url,
            new { name = Name("Whey"), group = "Protein", unit = "Scoop", kcal = 92, carb = 0, fat = 0, protein = "abc" });

        await FoodRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "request.invalid");
    }

    // @BR-f04-thu-vien-thuc-pham-012: kcal lưu đúng số coach nhập dù lệch 4C + 9F + 4P
    [Fact]
    public async Task BR012_Kcal_is_not_recomputed()
    {
        var admin = await factory.AdminClientAsync();

        var oil = await FoodRequests.CreateAsync(admin, Name("Dầu dừa (1 muỗng canh)"), "Fat", "Spoon",
            c => c with { Kcal = 121m, Carb = 0m, Fat = 13.5m, Protein = 0m });

        Assert.Equal(121m, (await FoodRequests.GetAsync(admin, oil.Id)).Kcal);
    }

    // @BR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-007: PUT thay số liệu (giữ tên của chính nó); gửi cả 4 null →
    // thành không tính macro
    [Fact]
    public async Task BR007_Update_replaces_or_clears_nutrition()
    {
        var admin = await factory.AdminClientAsync();
        var chicken = await FoodRequests.CreateAsync(admin, Name("Ức gà (cân sống)"), "Protein", "Gram",
            c => c with { Kcal = 120m, Carb = 0m, Fat = 2.6m, Protein = 22.5m });

        var changed = await FoodRequests.UpdateAsync(admin, chicken, c => c with { Protein = 23m });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var saved = (await changed.Content.ReadFromJsonAsync<FoodDetailDto>())!;
        Assert.Equal(new decimal?[] { 120m, 0m, 2.6m, 23m }, Values(saved));

        var cleared = await FoodRequests.UpdateAsync(admin, saved, c => c with { Kcal = null, Carb = null, Fat = null, Protein = null });
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        Assert.Equal(new decimal?[] { null, null, null, null }, Values(await FoodRequests.GetAsync(admin, chicken.Id)));

        await FoodRequests.AssertProblemAsync(
            await FoodRequests.UpdateAsync(admin, await FoodRequests.GetAsync(admin, chicken.Id), c => c with { Kcal = 1m }),
            HttpStatusCode.BadRequest, "food.nutrition_incomplete");
    }
}
```

- [ ] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Foods.FoodNutritionApiTests"`
Expected: FAIL — `BR006_Nutrition_round_trips_exactly`, `BR007_No_values_and_all_zero_are_different` (bản "Nước lọc" trả null), `BR006_BR007_Invalid_nutrition_is_rejected` (nhận 201 thay vì 400), `BR012_Kcal_is_not_recomputed`, `BR007_Update_replaces_or_clears_nutrition` fail vì handler Task 2 bỏ qua `Kcal…Protein`. `BR006_Non_numeric_value_is_rejected` đã PASS (model binding có sẵn).

- [ ] **Step 7: Application — ghi số liệu ở thêm/sửa**

`backend/src/Coaching.Application/Foods/Commands/CreateFood.cs` — ngay sau dòng `var food = Food.Create(coach.Id, command.Name, group, unit);`:
```csharp
        // @BR-f04-thu-vien-thuc-pham-005…007, 012 @ADR-f04-thu-vien-thuc-pham-004 → 400 food.nutrition_*
        food.SetNutrition(FoodNutrition.Create(command.Kcal, command.Carb, command.Fat, command.Protein));
```

`backend/src/Coaching.Application/Foods/Commands/UpdateFood.cs` — ngay sau dòng `food.Classify(group, unit); …`:
```csharp
        // @BR-f04-thu-vien-thuc-pham-005…007, 012 @ADR-f04-thu-vien-thuc-pham-004: thay toàn bộ; cả 4 null → không tính macro
        food.SetNutrition(FoodNutrition.Create(command.Kcal, command.Carb, command.Fat, command.Protein));
```

(Cả hai file đã `using Coaching.Domain.Foods;`. `DomainException` ném ra TRƯỚC `SaveChangesAsync` → `GlobalExceptionHandler` trả 400 kèm mã; entity đã sửa trong DbContext của request không được lưu.)

- [ ] **Step 8: Chạy integration test — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Foods"`
Expected: PASS — `FoodNutritionApiTests` (6), `FoodCrudTests` (19), `FoodSchemaTests` (3) `Passed`, `Failed: 0`.

- [ ] **Step 9: Acceptance — `FoodApi.Number/BasisOf` + bind Rule BR-005, 006, 007, 012 và scenario chờ của BR-002, BR-014**

`backend/tests/Coaching.Acceptance/Support/FoodApi.cs` — thêm `using System.Globalization;` và ngay sau khối `Units`:
```csharp

    /// <summary>Số trong living doc dùng dấu phẩy thập phân: "2,6" → 2.6, "-1" → -1.</summary>
    public static decimal Number(string text) =>
        decimal.Parse(text.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture);

    /// <summary>@BR-f04-thu-vien-thuc-pham-005: cơ sở tính số liệu theo mã đơn vị — gram trên 100g, đơn vị khác trên 1 đơn vị.</summary>
    public static string BasisOf(string unitCode) => unitCode switch
    {
        "Gram" => "100g",
        "Piece" => "1 quả",
        "Scoop" => "1 scoop",
        "Spoon" => "1 muỗng",
        "Teaspoon" => "1 thìa",
        _ => throw new ArgumentOutOfRangeException(nameof(unitCode), unitCode, "Mã đơn vị không có trong living doc."),
    };
```

`backend/tests/Coaching.Acceptance/Steps/FoodNutritionSteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Foods.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class FoodNutritionSteps(AcceptanceContext ctx, FoodApi foods)
{
    private const string N = @"(-?[\d,]+)";

    private readonly Dictionary<string, decimal[]> _entered = new();
    private string? _openedVersion;

    private static Func<SaveFoodCommand, SaveFoodCommand> With(string kcal, string carb, string fat, string protein) =>
        c => c with
        {
            Kcal = FoodApi.Number(kcal),
            Carb = FoodApi.Number(carb),
            Fat = FoodApi.Number(fat),
            Protein = FoodApi.Number(protein),
        };

    // @BR-f04-thu-vien-thuc-pham-005 @BR-f04-thu-vien-thuc-pham-006 @BR-f04-thu-vien-thuc-pham-007 @BR-f04-thu-vien-thuc-pham-012
    [When(@"^coach thêm thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)"" với " + N + " kcal, Carb " + N + ", Fat " + N + ", Protein " + N + "$")]
    public Task AddWithNutrition(string name, string group, string unit, string kcal, string carb, string fat, string protein)
    {
        _entered[name] = [FoodApi.Number(kcal), FoodApi.Number(carb), FoodApi.Number(fat), FoodApi.Number(protein)];
        return foods.TryCreateAsync(With(kcal, carb, fat, protein)(FoodApi.Command(name, group, unit)));
    }

    // @BR-f04-thu-vien-thuc-pham-007
    [When(@"^coach thêm thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)"" không có số liệu dinh dưỡng$")]
    public Task AddWithoutNutrition(string name, string group, string unit) => foods.TryCreateAsync(name, group, unit);

    // @BR-f04-thu-vien-thuc-pham-007
    [When(@"^coach thêm thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)"" chỉ có " + N + " kcal, Carb " + N + ", Fat " + N + " và thiếu Protein$")]
    public Task AddWithoutProtein(string name, string group, string unit, string kcal, string carb, string fat) =>
        foods.TryCreateAsync(FoodApi.Command(name, group, unit) with
        {
            Kcal = FoodApi.Number(kcal),
            Carb = FoodApi.Number(carb),
            Fat = FoodApi.Number(fat),
        });

    // @BR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-014
    [Given(@"^thư viện có thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)"" với " + N + " kcal, Carb " + N + ", Fat " + N + ", Protein " + N + "$")]
    public Task LibraryHasWithNutrition(string name, string group, string unit, string kcal, string carb, string fat, string protein) =>
        foods.CreateOkAsync(name, group, unit, With(kcal, carb, fat, protein));

    // @BR-f04-thu-vien-thuc-pham-002: sửa số liệu, giữ nguyên tên của chính thực phẩm đó
    [When(@"^coach sửa Protein của ""([^""]*)"" thành " + N + "$")]
    public Task UpdateProtein(string name, string protein) =>
        foods.TryUpdateAsync(name, c => c with { Protein = FoodApi.Number(protein) });

    // @BR-f04-thu-vien-thuc-pham-014: hai nơi cùng giữ version lúc mở
    [Given(@"^coach mở ""([^""]*)"" ở hai nơi$")]
    public async Task OpenTwice(string name) => _openedVersion = (await foods.GetAsync(name)).Version;

    // @BR-f04-thu-vien-thuc-pham-014
    [Given(@"^nơi thứ nhất đã lưu ""([^""]*)"" với " + N + " kcal$")]
    public async Task FirstPlaceSaved(string name, string kcal) =>
        Assert.Equal(HttpStatusCode.OK,
            (await foods.TryUpdateAsync(name, c => c with { Kcal = FoodApi.Number(kcal) }, _openedVersion)).StatusCode);

    // @BR-f04-thu-vien-thuc-pham-014: nơi thứ hai vẫn gửi version lúc mở (đã cũ)
    [When(@"^nơi thứ hai lưu ""([^""]*)"" với " + N + " kcal$")]
    public Task SecondPlaceSaves(string name, string kcal) =>
        foods.TryUpdateAsync(name, c => c with { Kcal = FoodApi.Number(kcal) }, _openedVersion);

    // @BR-f04-thu-vien-thuc-pham-005: số đã lưu đúng số nhập và hiểu theo cơ sở của đơn vị
    [Then(@"^""([^""]*)"" được ghi là số liệu trên (.+)$")]
    public async Task RecordedPer(string name, string basis)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        var food = await foods.GetAsync(name);
        Assert.Equal(basis, FoodApi.BasisOf(food.Unit));
        Assert.Equal(_entered[name].Cast<decimal?>(), new[] { food.Kcal, food.Carb, food.Fat, food.Protein });
    }

    // @BR-f04-thu-vien-thuc-pham-006
    [Then(@"^""([^""]*)"" có " + N + " kcal, Carb " + N + ", Fat " + N + ", Protein " + N + "$")]
    public async Task HasNutrition(string name, string kcal, string carb, string fat, string protein)
    {
        var food = await foods.GetAsync(name);
        Assert.Equal(
            new decimal?[] { FoodApi.Number(kcal), FoodApi.Number(carb), FoodApi.Number(fat), FoodApi.Number(protein) },
            new[] { food.Kcal, food.Carb, food.Fat, food.Protein });
    }

    // @BR-f04-thu-vien-thuc-pham-012 @BR-f04-thu-vien-thuc-pham-014
    [Then(@"^""([^""]*)"" có " + N + " kcal$")]
    public async Task HasKcal(string name, string kcal) => Assert.Equal(FoodApi.Number(kcal), (await foods.GetAsync(name)).Kcal);

    // @BR-f04-thu-vien-thuc-pham-002
    [Then(@"^""([^""]*)"" có Protein " + N + "$")]
    public async Task HasProtein(string name, string protein)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var food = await foods.GetAsync(name);
        Assert.Equal(name, food.Name);
        Assert.Equal(FoodApi.Number(protein), food.Protein);
    }

    // @BR-f04-thu-vien-thuc-pham-006
    [Then(@"^thực phẩm không được thêm vì số liệu không được âm$")]
    public Task Negative() => foods.AssertErrorAsync(HttpStatusCode.BadRequest, "food.nutrition_negative");

    // @BR-f04-thu-vien-thuc-pham-006
    [Then(@"^thực phẩm không được thêm vì số liệu chỉ được tối đa 2 chữ số thập phân$")]
    public Task Precision() => foods.AssertErrorAsync(HttpStatusCode.BadRequest, "food.nutrition_precision");

    // @BR-f04-thu-vien-thuc-pham-007
    [Then(@"^thực phẩm không được thêm vì phải có đủ cả bốn số liệu hoặc không có số liệu nào$")]
    public Task Incomplete() => foods.AssertErrorAsync(HttpStatusCode.BadRequest, "food.nutrition_incomplete");

    // @BR-f04-thu-vien-thuc-pham-007
    [Then(@"^thư viện có ""([^""]*)"" là thực phẩm không tính macro$")]
    public async Task NoMacros(string name)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        var food = await foods.GetAsync(name);
        Assert.Equal(new decimal?[] { null, null, null, null }, new[] { food.Kcal, food.Carb, food.Fat, food.Protein });
    }

    // @BR-f04-thu-vien-thuc-pham-007
    [Then(@"^thư viện có ""([^""]*)"" là thực phẩm có số liệu dinh dưỡng bằng 0$")]
    public async Task ZeroNutrition(string name)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        var food = await foods.GetAsync(name);
        Assert.Equal(new decimal?[] { 0m, 0m, 0m, 0m }, new[] { food.Kcal, food.Carb, food.Fat, food.Protein });
    }

    // @BR-f04-thu-vien-thuc-pham-014
    [Then(@"^thay đổi của nơi thứ hai bị từ chối vì thực phẩm vừa được sửa ở nơi khác$")]
    public Task SecondPlaceRejected() => foods.AssertErrorAsync(HttpStatusCode.Conflict, "food.version_conflict");
}
```

- [ ] **Step 10: Chạy acceptance — kỳ vọng PASS cho Rule BR-002, 005, 006, 007, 012, 014**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f04-thu-vien-thuc-pham-001|Category=BR-f04-thu-vien-thuc-pham-002|Category=BR-f04-thu-vien-thuc-pham-003|Category=BR-f04-thu-vien-thuc-pham-004|Category=BR-f04-thu-vien-thuc-pham-005|Category=BR-f04-thu-vien-thuc-pham-006|Category=BR-f04-thu-vien-thuc-pham-007|Category=BR-f04-thu-vien-thuc-pham-012|Category=BR-f04-thu-vien-thuc-pham-014)&Category!=web&Category!=manual"`
Expected: PASS — 24 scenario/example `Passed` (BR-001 ×3, BR-002 ×6, BR-003 ×2, BR-004 ×2, BR-005 ×3, BR-006 ×3, BR-007 ×3, BR-012 ×1, BR-014 ×1), `Failed: 0`. Không có `No matching step definition found`.

- [ ] **Step 11: Verify tổng backend**

Run: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: Build thành công (0 warning). Mọi test `Passed` trừ 5 scenario `@api` của `thu-vien-thuc-pham.feature` fail `No matching step definition found` (interim rule): BR-008 "Thực phẩm đã ẩn chỉ thấy khi xem thực phẩm đã ẩn", "Bỏ ẩn thì thực phẩm trở lại danh sách mặc định" (Task 4/5); BR-009 "Xoá thực phẩm chưa dùng thì thêm lại được tên đó" (Task 4); BR-010 "Từ khoá không khớp thực phẩm nào", BR-011 "Lọc theo nhóm và từ khoá cùng lúc" (Task 5). Không lỗi khác.

- [ ] **Step 12: Commit**

```bash
git add backend/src/Coaching.Domain/Foods/FoodNutrition.cs backend/src/Coaching.Domain/Foods/Food.cs backend/src/Coaching.Application/Foods/Commands/CreateFood.cs backend/src/Coaching.Application/Foods/Commands/UpdateFood.cs backend/tests/Coaching.Domain.Tests/Foods/FoodNutritionTests.cs backend/tests/Coaching.Api.IntegrationTests/Foods/FoodNutritionApiTests.cs backend/tests/Coaching.Acceptance/Support/FoodApi.cs backend/tests/Coaching.Acceptance/Steps/FoodNutritionSteps.cs
git commit -m "$(cat <<'EOF'
feat(foods): nutrition per 100g or per unit, all-or-none, non-negative, max 2 decimals, kcal kept as entered (BR-f04-thu-vien-thuc-pham-005..007, 012)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

### Task 4: Ẩn, bỏ ẩn, xoá thực phẩm + điểm cắm "đang dùng" (`IFoodUsage`)

**Files:**
- Modify: `backend/src/Coaching.Domain/Foods/Food.cs` (`Hide`, `Unhide`)
- Create: `backend/src/Coaching.Application/Foods/IFoodUsage.cs`, `backend/src/Coaching.Application/Foods/Commands/HideFood.cs`, `backend/src/Coaching.Application/Foods/Commands/DeleteFood.cs`
- Modify: `backend/src/Coaching.Application/Foods/FoodErrors.cs` (`InUse`), `backend/src/Coaching.Application/DependencyInjection.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Admin/FoodsController.cs` (hide, unhide, delete)
- Test: `backend/tests/Coaching.Domain.Tests/Foods/FoodVisibilityTests.cs` (mới)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Foods/FoodHideDeleteTests.cs` (mới)
- Acceptance: Modify `backend/tests/Coaching.Acceptance/Support/FoodApi.cs` (`TryHideAsync`, `TryUnhideAsync`, `TryDeleteAsync`; `HideAsync` đổi sang API); Create `backend/tests/Coaching.Acceptance/Steps/FoodVisibilitySteps.cs`
- Living docs bind: Rule `@BR-f04-thu-vien-thuc-pham-009` (scenario `@api`) + step When của Rule `@BR-f04-thu-vien-thuc-pham-008` (step Then đọc danh sách — bind ở Task 5). KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes (Task 2/3): `Food`, `IFoodRepository.GetAsync/Remove`, `FoodErrors`, `FoodDetailDto.From`, `CurrentCoach`, `StudentErrors.CoachNotFound`, `IUnitOfWork`, `ConcurrencyConflictException`; test: `FoodRequests.CreateAsync/GetAsync/UniqueName/AssertProblemAsync`, `ExerciseRequests.NewCoachAsync/StudentClientAsync/AdminClientAsync`; acceptance `FoodApi`, `FoodSteps.LibraryHas/LibraryHasHidden`.
- Produces:
  - Domain: `Food.Hide()`, `Food.Unhide()` (lặp lại không lỗi).
  - Application: `IFoodUsage { Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default); }` + `NoFoodUsage` (luôn `false`, đăng ký Scoped — F05 đăng ký lại); `FoodErrors.InUse` (409 `food.in_use` "Thực phẩm đang có trong thực đơn, chỉ ẩn được."); `HideFoodHandler`, `UnhideFoodHandler` `.HandleAsync(Guid id, ct)` → `Result<FoodDetailDto>`; `DeleteFoodHandler.HandleAsync(Guid id, ct)` → `Result`.
  - Api: `POST /api/admin/foods/{id}/hide`, `POST /api/admin/foods/{id}/unhide` → 200 `FoodDetailDto` | 404; `DELETE /api/admin/foods/{id}` → 204 | 404 | 409 `food.in_use`.
  - Acceptance: `FoodApi.TryHideAsync/TryUnhideAsync/TryDeleteAsync`; `FoodApi.HideAsync` qua API.

**Owns:** `@BR-f04-thu-vien-thuc-pham-008`, `@BR-f04-thu-vien-thuc-pham-009` | `@ADR-f04-thu-vien-thuc-pham-005`

Ghi chú bind step (đã soát `Steps/*.cs` gồm `FoodSteps`, `FoodNutritionSteps`, `ExerciseVisibilitySteps` — regex `^coach ẩn bài …`/`^coach xoá bài …` không khớp chữ "thực phẩm"; không trùng):
| Step trong living doc | Binding |
|---|---|
| `thư viện có thực phẩm "…" nhóm "…" tính theo "…"` / `… đang ẩn` | có sẵn `FoodSteps.LibraryHas` / `LibraryHasHidden` (Task 2; `HideAsync` nay đi qua API) |
| `coach ẩn thực phẩm "…"` / `coach bỏ ẩn thực phẩm "…"` | **mới** `FoodVisibilitySteps.Hide` / `Unhide` (BR-008) |
| `coach xoá thực phẩm "…"` | **mới** `Delete` (BR-009) |
| `thư viện không còn thực phẩm "…"` / `tên "…" không còn bị trùng với thực phẩm nào trong thư viện` | **mới** `LibraryNoLongerHas` / `NameIsFreeAgain` (BR-009) |
| BR-008 `danh sách thực phẩm mặc định không có "…"` / `danh sách thực phẩm đã ẩn có "…"` / `danh sách thực phẩm mặc định có "…"` | bind ở **Task 5** (cần `GET /api/admin/foods`); hai scenario BR-008 fail `No matching step definition found` tới lúc đó (interim rule). BR-008 ở Task 4 được kiểm bằng Domain test + integration test ẩn/bỏ ẩn qua API |
| `@manual` BR-009 "Thực phẩm đang có trong thực đơn không xoá được" | không bind (chờ F05); hành vi 409 kiểm bằng integration test với `IFoodUsage` giả trả `true` |

- [ ] **Step 1: Viết Domain test cho ẩn/bỏ ẩn**

`backend/tests/Coaching.Domain.Tests/Foods/FoodVisibilityTests.cs`:
```csharp
using Coaching.Domain.Foods;

namespace Coaching.Domain.Tests.Foods;

public sealed class FoodVisibilityTests
{
    private static Food Create() => Food.Create(Guid.NewGuid(), "Táo", FoodGroup.Fruit, FoodUnit.Gram);

    // @BR-f04-thu-vien-thuc-pham-008: ẩn → đang ẩn; ẩn lại không lỗi; bỏ ẩn → hết ẩn; tên/nhóm/số liệu không đổi
    [Fact]
    public void BR008_Hide_and_unhide_toggle_only_visibility()
    {
        var food = Create();
        food.SetNutrition(FoodNutrition.Create(52m, 13.8m, 0.2m, 0.3m));

        food.Hide();
        food.Hide();
        Assert.True(food.IsHidden);

        food.Unhide();
        food.Unhide();
        Assert.False(food.IsHidden);
        Assert.Equal(("Táo", FoodGroup.Fruit, 52m), (food.Name, food.Group, food.Nutrition!.Kcal));
    }
}
```

- [ ] **Step 2: Viết integration test — ẩn/bỏ ẩn/xoá qua API, điểm cắm "đang dùng", phân quyền**

`backend/tests/Coaching.Api.IntegrationTests/Foods/FoodHideDeleteTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Foods;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodHideDeleteTests(ApiFactory factory)
{
    private static string Name(string label) => FoodRequests.UniqueName(label);

    private static string Url(Guid id, string? action = null) =>
        action is null ? $"{FoodRequests.Url}/{id}" : $"{FoodRequests.Url}/{id}/{action}";

    // @BR-f04-thu-vien-thuc-pham-008: ẩn → đã ẩn; bỏ ẩn → hết ẩn; gọi lại không lỗi
    [Fact]
    public async Task BR008_Hide_and_unhide_through_the_api()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Táo"), "Fruit");

        var hidden = await admin.PostAsync(Url(food.Id, "hide"), null);
        Assert.Equal(HttpStatusCode.OK, hidden.StatusCode);
        Assert.True((await hidden.Content.ReadFromJsonAsync<FoodDetailDto>())!.IsHidden);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync(Url(food.Id, "hide"), null)).StatusCode);
        Assert.True((await FoodRequests.GetAsync(admin, food.Id)).IsHidden);

        var shown = await admin.PostAsync(Url(food.Id, "unhide"), null);
        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        Assert.False((await shown.Content.ReadFromJsonAsync<FoodDetailDto>())!.IsHidden);
        Assert.False((await FoodRequests.GetAsync(admin, food.Id)).IsHidden);
    }

    // @BR-f04-thu-vien-thuc-pham-009: thực phẩm chưa dùng xoá được; tên dùng lại được
    [Fact]
    public async Task BR009_Unused_food_is_deleted_and_its_name_can_be_reused()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Khế"), "Fruit");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Url(food.Id))).StatusCode);

        await FoodRequests.AssertProblemAsync(await admin.GetAsync(Url(food.Id)), HttpStatusCode.NotFound, "food.not_found");
        var again = await FoodRequests.CreateAsync(admin, food.Name, "Fruit");
        Assert.NotEqual(food.Id, again.Id);
    }

    // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005: thực phẩm đang dùng (bản giả trả true) → 409, vẫn còn, ẩn vẫn được
    [Fact]
    public async Task BR009_Food_in_use_cannot_be_deleted_only_hidden()
    {
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            services.RemoveAll<IFoodUsage>();
            services.AddScoped<IFoodUsage, AlwaysUsed>();
        }));
        var admin = await ExerciseRequests.AdminClientAsync(factory, host);
        var food = await FoodRequests.CreateAsync(admin, Name("Ức gà (cân sống)"));

        var response = await admin.DeleteAsync(Url(food.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using (var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
        {
            Assert.Equal("food.in_use", json.RootElement.GetProperty("code").GetString());
            Assert.Equal("Thực phẩm đang có trong thực đơn, chỉ ẩn được.", json.RootElement.GetProperty("title").GetString());
        }
        Assert.Equal(food.Name, (await FoodRequests.GetAsync(admin, food.Id)).Name);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync(Url(food.Id, "hide"), null)).StatusCode);
    }

    // @ADR-f04-thu-vien-thuc-pham-005: P1 chưa có thực đơn — cài đặt mặc định luôn "chưa được dùng"
    [Fact]
    public async Task ADR005_Default_usage_is_never_used()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var usage = scope.ServiceProvider.GetRequiredService<IFoodUsage>();

        Assert.IsType<NoFoodUsage>(usage);
        Assert.False(await usage.IsUsedAsync(Guid.NewGuid()));
    }

    // NFR-f04-thu-vien-thuc-pham-002: thực phẩm của coach khác → 404 cho ẩn/bỏ ẩn/xoá, không bị đổi
    [Fact]
    public async Task Coach_cannot_hide_or_delete_another_coachs_food()
    {
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var theirs = await FoodRequests.CreateAsync(other, Name("Riêng"));
        var admin = await factory.AdminClientAsync();

        await FoodRequests.AssertProblemAsync(await admin.PostAsync(Url(theirs.Id, "hide"), null), HttpStatusCode.NotFound, "food.not_found");
        await FoodRequests.AssertProblemAsync(await admin.PostAsync(Url(theirs.Id, "unhide"), null), HttpStatusCode.NotFound, "food.not_found");
        await FoodRequests.AssertProblemAsync(await admin.DeleteAsync(Url(theirs.Id)), HttpStatusCode.NotFound, "food.not_found");
        Assert.False((await FoodRequests.GetAsync(other, theirs.Id)).IsHidden);
    }

    // NFR-f04-thu-vien-thuc-pham-002: học viên không ẩn/xoá được
    [Fact]
    public async Task Student_cannot_hide_or_delete_foods()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Táo"), "Fruit");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsync(Url(food.Id, "hide"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsync(Url(food.Id, "unhide"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.DeleteAsync(Url(food.Id))).StatusCode);
    }

    private sealed class AlwaysUsed : IFoodUsage
    {
        public Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default) => Task.FromResult(true);
    }
}
```

- [ ] **Step 3: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Foods.FoodVisibilityTests"` và `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Foods.FoodHideDeleteTests"`
Expected: FAIL — build error `CS1061: 'Food' does not contain a definition for 'Hide'` (Domain.Tests) và `CS0246: The type or namespace name 'IFoodUsage' could not be found` (IntegrationTests).

- [ ] **Step 4: Domain — `Hide`, `Unhide`**

`backend/src/Coaching.Domain/Foods/Food.cs` — thêm sau method `SetNutrition`:
```csharp

    // @BR-f04-thu-vien-thuc-pham-008: coach ẩn/bỏ ẩn được bất kỳ thực phẩm nào của mình; lặp lại không lỗi
    public void Hide() => IsHidden = true;

    // @BR-f04-thu-vien-thuc-pham-008
    public void Unhide() => IsHidden = false;
```

- [ ] **Step 5: Application — `IFoodUsage`, `InUse`, ẩn/bỏ ẩn/xoá, DI**

`backend/src/Coaching.Application/Foods/IFoodUsage.cs`:
```csharp
namespace Coaching.Application.Foods;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-005: điểm cắm "thực phẩm đang có trong thực đơn". F05 thay đăng ký bằng truy vấn thực đơn thật;
/// luồng xoá không phải sửa.
/// </summary>
public interface IFoodUsage
{
    Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default);
}

/// <summary>@ADR-f04-thu-vien-thuc-pham-005: P1 chưa có thực đơn → không thực phẩm nào đang được dùng.</summary>
public sealed class NoFoodUsage : IFoodUsage
{
    public Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default) => Task.FromResult(false);
}
```

`backend/src/Coaching.Application/Foods/FoodErrors.cs` — thêm cuối class:
```csharp

    // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005
    public static readonly Error InUse =
        new("food.in_use", "Thực phẩm đang có trong thực đơn, chỉ ẩn được.", ErrorKind.Conflict);
```

`backend/src/Coaching.Application/Foods/Commands/HideFood.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Commands;

/// <summary>@BR-f04-thu-vien-thuc-pham-008: ẩn thực phẩm (không cần version — chỉ đổi cờ ẩn).</summary>
public sealed class HideFoodHandler(CurrentCoach currentCoach, IFoodRepository foods, IUnitOfWork unitOfWork)
{
    public Task<Result<FoodDetailDto>> HandleAsync(Guid id, CancellationToken ct = default) =>
        FoodVisibility.ChangeAsync(currentCoach, foods, unitOfWork, id, f => f.Hide(), ct);
}

/// <summary>@BR-f04-thu-vien-thuc-pham-008: bỏ ẩn thực phẩm.</summary>
public sealed class UnhideFoodHandler(CurrentCoach currentCoach, IFoodRepository foods, IUnitOfWork unitOfWork)
{
    public Task<Result<FoodDetailDto>> HandleAsync(Guid id, CancellationToken ct = default) =>
        FoodVisibility.ChangeAsync(currentCoach, foods, unitOfWork, id, f => f.Unhide(), ct);
}

internal static class FoodVisibility
{
    public static async Task<Result<FoodDetailDto>> ChangeAsync(CurrentCoach currentCoach, IFoodRepository foods,
        IUnitOfWork unitOfWork, Guid id, Action<Food> change, CancellationToken ct)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        // NFR-f04-thu-vien-thuc-pham-002: thực phẩm của coach khác → 404
        if (await foods.GetAsync(id, coach.Id, ct) is not { } food)
            return FoodErrors.NotFound;

        change(food);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return FoodErrors.VersionConflict; // thực phẩm bị sửa ở nơi khác giữa lúc đọc và lúc lưu
        }

        return FoodDetailDto.From(food);
    }
}
```

`backend/src/Coaching.Application/Foods/Commands/DeleteFood.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Commands;

public sealed class DeleteFoodHandler(
    CurrentCoach currentCoach,
    IFoodRepository foods,
    IFoodUsage usage,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return Result.Failure(StudentErrors.CoachNotFound);
        if (await foods.GetAsync(id, coach.Id, ct) is not { } food)
            return Result.Failure(FoodErrors.NotFound); // NFR-f04-thu-vien-thuc-pham-002

        // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005: thực phẩm đang có trong thực đơn chỉ ẩn được
        if (await usage.IsUsedAsync(food.Id, ct))
            return Result.Failure(FoodErrors.InUse);

        // @BR-f04-thu-vien-thuc-pham-009: xoá thật → tên rời chỉ mục duy nhất, thêm lại được
        foods.Remove(food);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure(FoodErrors.VersionConflict);
        }
        return Result.Success();
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm `using Coaching.Application.Foods;` và ngay sau `services.AddScoped<GetFoodHandler>();`:
```csharp
        services.AddScoped<HideFoodHandler>(); // @BR-f04-thu-vien-thuc-pham-008
        services.AddScoped<UnhideFoodHandler>();
        services.AddScoped<DeleteFoodHandler>(); // @BR-f04-thu-vien-thuc-pham-009
```
và ngay sau dòng `services.AddScoped<IExerciseUsage, NoExerciseUsage>();`:
```csharp
        // @ADR-f04-thu-vien-thuc-pham-005: F05 đăng ký lại IFoodUsage bằng truy vấn thực đơn (đăng ký sau thắng)
        services.AddScoped<IFoodUsage, NoFoodUsage>();
```

- [ ] **Step 6: Api — hide, unhide, delete**

`backend/src/Coaching.Api/Controllers/Admin/FoodsController.cs` — thêm sau action `Update`:
```csharp

    // @BR-f04-thu-vien-thuc-pham-008
    [HttpPost("{id:guid}/hide")]
    [ProducesResponseType<FoodDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Hide(Guid id, [FromServices] HideFoodHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @BR-f04-thu-vien-thuc-pham-008
    [HttpPost("{id:guid}/unhide")]
    [ProducesResponseType<FoodDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Unhide(Guid id, [FromServices] UnhideFoodHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeleteFoodHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(this);
    }
```

- [ ] **Step 7: Chạy Domain + integration — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests --filter "FullyQualifiedName~Coaching.Domain.Tests.Foods"` rồi `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Foods"`
Expected: PASS — Domain: `FoodTests` (14), `FoodNutritionTests` (15), `FoodVisibilityTests` (1); Integration: `FoodHideDeleteTests` (6) cùng `FoodCrudTests`, `FoodNutritionApiTests`, `FoodSchemaTests` — `Failed: 0`.

- [ ] **Step 8: Acceptance — `FoodApi` ẩn/xoá qua API + bind Rule BR-009 và step When của BR-008**

`backend/tests/Coaching.Acceptance/Support/FoodApi.cs` — thay method `HideAsync` (bản SQL của Task 2) bằng:
```csharp
    // @BR-f04-thu-vien-thuc-pham-008
    public Task<HttpResponseMessage> TryHideAsync(string name) =>
        ctx.SendJsonAsync(HttpMethod.Post, $"{Url}/{IdOf(name)}/hide", null, coach.AdminToken);

    // @BR-f04-thu-vien-thuc-pham-008
    public Task<HttpResponseMessage> TryUnhideAsync(string name) =>
        ctx.SendJsonAsync(HttpMethod.Post, $"{Url}/{IdOf(name)}/unhide", null, coach.AdminToken);

    // @BR-f04-thu-vien-thuc-pham-009
    public Task<HttpResponseMessage> TryDeleteAsync(string name) =>
        ctx.SendJsonAsync(HttpMethod.Delete, $"{Url}/{IdOf(name)}", null, coach.AdminToken);

    /// <summary>Đặt thực phẩm ở trạng thái đã ẩn qua API ẩn.</summary>
    public async Task HideAsync(string name) =>
        Assert.Equal(HttpStatusCode.OK, (await TryHideAsync(name)).StatusCode);
```
và xoá 3 dòng using không còn dùng: `using Coaching.Infrastructure.Persistence;`, `using Microsoft.EntityFrameworkCore;`, `using Microsoft.Extensions.DependencyInjection;`.

`backend/tests/Coaching.Acceptance/Steps/FoodVisibilitySteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Foods;
using Coaching.Application.Foods.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class FoodVisibilitySteps(AcceptanceContext ctx, FoodApi foods)
{
    private readonly Dictionary<string, FoodDetailDto> _deleted = new();

    // @BR-f04-thu-vien-thuc-pham-008
    [When(@"^coach ẩn thực phẩm ""([^""]*)""$")]
    public Task Hide(string name) => foods.TryHideAsync(name);

    // @BR-f04-thu-vien-thuc-pham-008
    [When(@"^coach bỏ ẩn thực phẩm ""([^""]*)""$")]
    public Task Unhide(string name) => foods.TryUnhideAsync(name);

    // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005: P1 chưa có thực đơn — NoFoodUsage
    [When(@"^coach xoá thực phẩm ""([^""]*)""$")]
    public async Task Delete(string name)
    {
        _deleted[name] = await foods.GetAsync(name);
        await foods.TryDeleteAsync(name);
    }

    // @BR-f04-thu-vien-thuc-pham-009: thực phẩm đã xoá (Id lúc xoá) không còn
    [Then(@"^thư viện không còn thực phẩm ""([^""]*)""$")]
    public async Task LibraryNoLongerHas(string name)
    {
        Assert.Equal(HttpStatusCode.NoContent, ctx.LastResponse!.StatusCode);
        using var response = await foods.TryGetAsync(_deleted[name].Id);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("food.not_found", await StudentApi.ErrorCodeAsync(response));
    }

    // @BR-f04-thu-vien-thuc-pham-009: thêm lại đúng tên đó (cùng nhóm, đơn vị) → tạo được
    [Then(@"^tên ""([^""]*)"" không còn bị trùng với thực phẩm nào trong thư viện$")]
    public async Task NameIsFreeAgain(string name)
    {
        var deleted = _deleted[name];
        var response = await foods.TryCreateAsync(new SaveFoodCommand(name, deleted.Group, deleted.Unit, null, null, null, null, null));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotEqual(deleted.Id, foods.IdOf(name));
    }
}
```

- [ ] **Step 9: Chạy acceptance — kỳ vọng PASS cho BR-009 (và BR-002 với "đang ẩn" nay đi qua API)**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f04-thu-vien-thuc-pham-002|Category=BR-f04-thu-vien-thuc-pham-008|Category=BR-f04-thu-vien-thuc-pham-009)&Category!=web&Category!=manual"`
Expected: 7 scenario/example `Passed` (BR-002 ×6, BR-009 ×1). Đúng 2 `Failed` với `No matching step definition found`: BR-008 "Thực phẩm đã ẩn chỉ thấy khi xem thực phẩm đã ẩn" (step `danh sách thực phẩm mặc định không có "Táo"`) và "Bỏ ẩn thì thực phẩm trở lại danh sách mặc định" (step `danh sách thực phẩm mặc định có "Táo"`) — bind ở Task 5. Không lỗi khác.

- [ ] **Step 10: Verify tổng backend**

Run: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: Build thành công (0 warning). Mọi test `Passed` trừ 4 scenario `@api` của `thu-vien-thuc-pham.feature` fail `No matching step definition found` (interim rule — Task 5): BR-008 ×2, BR-010 "Từ khoá không khớp thực phẩm nào", BR-011 "Lọc theo nhóm và từ khoá cùng lúc". Không lỗi khác.

- [ ] **Step 11: Commit**

```bash
git add backend/src/Coaching.Domain/Foods/Food.cs backend/src/Coaching.Application/Foods/IFoodUsage.cs backend/src/Coaching.Application/Foods/FoodErrors.cs backend/src/Coaching.Application/Foods/Commands/HideFood.cs backend/src/Coaching.Application/Foods/Commands/DeleteFood.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/FoodsController.cs backend/tests/Coaching.Domain.Tests/Foods/FoodVisibilityTests.cs backend/tests/Coaching.Api.IntegrationTests/Foods/FoodHideDeleteTests.cs backend/tests/Coaching.Acceptance/Support/FoodApi.cs backend/tests/Coaching.Acceptance/Steps/FoodVisibilitySteps.cs
git commit -m "$(cat <<'EOF'
feat(foods): hide, unhide and delete foods; in-use seam IFoodUsage blocks deleting foods used in meal plans (BR-f04-thu-vien-thuc-pham-008, 009)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

### Task 5: Danh sách, tìm, lọc thực phẩm + nạp 95 thực phẩm ban đầu cho coach (mọi môi trường, một lần)

**Files:**
- Create: `backend/src/Coaching.Domain/Foods/FoodFilter.cs`
- Modify: `backend/src/Coaching.Domain/Foods/IFoodRepository.cs` (`ListAsync`)
- Create: `backend/src/Coaching.Application/Foods/Queries/ListFoods.cs`
- Modify: `backend/src/Coaching.Application/Foods/FoodDtos.cs` (`FoodListItemDto`), `backend/src/Coaching.Application/DependencyInjection.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs` (`ListAsync`)
- Modify: `backend/src/Coaching.Api/Controllers/Admin/FoodsController.cs` (`GET` danh sách)
- Create: `database/changelog/v0.6.0/0002-food-library-seeds.xml`, `database/changelog/v0.6.0/scripts/0002-food-library-seeds.sql`, `database/changelog/v0.6.0/rollback/0002-food-library-seeds.rollback.sql`
- Modify: `database/changelog/v0.6.0/changelog.xml` (include 0002 TRƯỚC changeset tag)
- Create: `backend/src/Coaching.Infrastructure/Seeding/FoodLibrarySeed.cs`, `Seeding/FoodLibrarySeeder.cs`, `Seeding/foods.seed.json`, `Persistence/Configurations/FoodLibrarySeedConfiguration.cs`
- Modify: `backend/src/Coaching.Infrastructure/Coaching.Infrastructure.csproj` (EmbeddedResource), `backend/src/Coaching.Infrastructure/Seeding/DatabaseInitializer.cs`, `backend/src/Coaching.Api/appsettings.json` (`Seed:FoodLibrary`)
- Modify: `backend/tests/Coaching.Api.IntegrationTests/ApiFactory.cs`, `backend/tests/Coaching.Acceptance/Support/AcceptanceContext.cs` (`Seed:FoodLibrary=false`)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Foods/FoodListTests.cs`, `Foods/FoodLibrarySeedTests.cs` (mới); Modify `Foods/FoodSchemaTests.cs` (changeset 0002 + tag)
- Acceptance: Create `backend/tests/Coaching.Acceptance/Support/LibrarySearch.cs`, `backend/tests/Coaching.Acceptance/Steps/FoodListSteps.cs`; Modify `backend/tests/Coaching.Acceptance/Support/FoodApi.cs` (`ListAsync`), `backend/tests/Coaching.Acceptance/Steps/ExerciseListSteps.cs` (step chung `kết quả tìm rỗng`)
- Living docs bind: scenario `@api` của Rule `@BR-f04-thu-vien-thuc-pham-010`, `@BR-f04-thu-vien-thuc-pham-011` + step Then còn lại của `@BR-f04-thu-vien-thuc-pham-008` (chờ từ Task 4). KHÔNG sửa `.feature`.

**Interfaces:**
- Consumes (Task 1–4): `LibraryNameKey.For`, `Food`, `FoodGroup`, `FoodUnit`, `FoodNutrition.Create`, `Food.SetNutrition`, `IFoodRepository`, `FoodErrors.GroupInvalid`, `FoodClassification.TryParseGroup`, `FoodDetailDto`, `FoodRequests.*`, `ExerciseRequests.NewCoachAsync/StudentClientAsync`, `FoodApi.*` (`Groups`, `CreateOkAsync`, `TryHideAsync`), `FoodSteps.LibraryHas/LibraryHasHidden`, `FoodVisibilitySteps.Hide/Unhide`; F03: `ExerciseLibrarySeeder` (mẫu), `ExerciseListSteps`, `DatabaseInitializer`.
- Produces:
  - Domain: `sealed record FoodFilter(string NormalizedQuery, FoodGroup? Group, bool Hidden)`; `IFoodRepository.ListAsync(Guid coachId, FoodFilter filter, CancellationToken ct = default)` → `Task<IReadOnlyList<Food>>` (sắp theo tên).
  - Application: `sealed record ListFoodsQuery(string? Q, string? Group, bool Hidden)`; `FoodListItemDto(Guid Id, string Name, string Group, string Unit, decimal? Kcal, decimal? Carb, decimal? Fat, decimal? Protein, bool IsHidden)` + `From(Food)`; `ListFoodsHandler.HandleAsync(ListFoodsQuery, ct)` → `Result<IReadOnlyList<FoodListItemDto>>` (`group` sai → 400 `request.invalid`).
  - Api: `GET /api/admin/foods?q=&group=&hidden=` → 200 `[FoodListItemDto]` sắp theo tên | 400 `request.invalid`.
  - DB: Liquibase `v0.6.0-0002-food-library-seeds` — bảng `FoodLibrarySeeds(CoachId PK → Coaches, SeededAt, FoodsAdded)`; tag `v0.6.0` vẫn là changeset cuối.
  - Infrastructure: `FoodLibrarySeeder.EnabledKey = "Seed:FoodLibrary"`, `FoodLibrarySeeder.SeedAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct = default)`; internal `Load()`, `SeedCoachAsync(...)`, `SeedFood`; resource nhúng `Coaching.Infrastructure.Seeding.foods.seed.json` (95 dòng, đúng file sinh theo Phụ lục tech-design).
  - Test support: acceptance `FoodApi.ListAsync(string? q, string? group, bool hidden)`; `LibrarySearch.LastNames` (kết quả tìm gần nhất — step chung `kết quả tìm rỗng` của F03 và F04).

**Owns:** `@BR-f04-thu-vien-thuc-pham-010`, `@BR-f04-thu-vien-thuc-pham-011` | `@ADR-f04-thu-vien-thuc-pham-006`

`NFR-f04-thu-vien-thuc-pham-003` (95 thực phẩm là thư viện thật của coach) hiện thực ở task này theo `@ADR-f04-thu-vien-thuc-pham-006`. `NFR-f04-thu-vien-thuc-pham-001` (p95 < 500 ms với 500 thực phẩm): 1 truy vấn theo index `(CoachId, IsHidden)` + `LIKE` trên `SearchKey`, đo tay ở Task 8.

Ghi chú bind step (đã soát `Steps/*.cs`; regex F03 `^kết quả chỉ có ""([^""]*)""$`, `^coach lọc nhóm cơ …`, `^danh sách có …` không khớp chữ của F04):
| Step trong living doc | Binding |
|---|---|
| `thư viện có thực phẩm "…" nhóm "…" tính theo "…"` / `… đang ẩn` | có sẵn `FoodSteps.LibraryHas` / `LibraryHasHidden` |
| `coach ẩn thực phẩm "…"` / `coach bỏ ẩn thực phẩm "…"` | có sẵn `FoodVisibilitySteps.Hide` / `Unhide` (Task 4) |
| `thư viện có các thực phẩm:` (bảng `ten`, `nhom`, `don_vi`) | **mới** `FoodListSteps.HasMany` |
| `coach tìm thực phẩm với từ khoá "…"` / `coach lọc nhóm "…" với từ khoá "…"` | **mới** `Search` / `FilterGroupAndKeyword` |
| `kết quả tìm rỗng` | **ĐÃ CÓ** `ExerciseListSteps.ResultsEmpty` (F03 BR-018) — Reqnroll chỉ cho một binding mỗi câu, nên đổi binding này đọc `LibrarySearch.LastNames` (do cả `ExerciseListSteps.Search` và `FoodListSteps.Search` ghi) |
| `kết quả chỉ có "…" và "…"` | **mới** `ResultsOnlyTwo` |
| `danh sách thực phẩm mặc định (có\|không có) "…"` / `danh sách thực phẩm đã ẩn có "…"` | **mới** `DefaultList` / `HiddenListHas` (BR-008) |
| `@web` outline BR-010 "Tìm theo một phần tên, không dấu" (step `kết quả tìm có thực phẩm "…"`) | không chạy ở Reqnroll (`Category!=web`) — bind Playwright ở Task 8 |

- [ ] **Step 1: Viết integration test danh sách/tìm/lọc/thực phẩm đã ẩn**

`backend/tests/Coaching.Api.IntegrationTests/Foods/FoodListTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Foods;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodListTests(ApiFactory factory)
{
    private static string Tag() => Guid.NewGuid().ToString("N");

    private static async Task<List<FoodListItemDto>> ListAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<List<FoodListItemDto>>($"{FoodRequests.Url}{query}"))!;

    private static string[] Names(IEnumerable<FoodListItemDto> rows) => rows.Select(r => r.Name).ToArray();

    // @BR-f04-thu-vien-thuc-pham-008: danh sách/tìm mặc định không có thực phẩm đã ẩn; hidden=true chỉ có thực phẩm đã ẩn
    [Fact]
    public async Task BR008_Hidden_food_is_only_in_the_hidden_list()
    {
        var admin = await factory.AdminClientAsync();
        var tag = Tag();
        await FoodRequests.CreateAsync(admin, $"Cam {tag}", "Fruit");
        var apple = await FoodRequests.CreateAsync(admin, $"Táo {tag}", "Fruit");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{apple.Id}/hide", null)).StatusCode);

        Assert.Equal(new[] { $"Cam {tag}" }, Names(await ListAsync(admin, $"?q={tag}")));
        var hidden = Assert.Single(await ListAsync(admin, $"?q={tag}&hidden=true"));
        Assert.Equal(($"Táo {tag}", true), (hidden.Name, hidden.IsHidden));

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{apple.Id}/unhide", null)).StatusCode);
        Assert.Equal(new[] { $"Cam {tag}", $"Táo {tag}" }, Names(await ListAsync(admin, $"?q={tag}")));
    }

    // @BR-f04-thu-vien-thuc-pham-010 @ADR-f04-thu-vien-thuc-pham-002: một phần tên, không phân biệt hoa/thường và dấu
    [Fact]
    public async Task BR010_Search_by_part_of_the_name_ignores_case_and_marks()
    {
        var admin = await factory.AdminClientAsync();
        var tag = Tag();
        await FoodRequests.CreateAsync(admin, $"Ức gà {tag} (cân sống)");
        await FoodRequests.CreateAsync(admin, $"Ức gà bỏ da – USDA {tag}");
        await FoodRequests.CreateAsync(admin, $"Chuối {tag} (bỏ vỏ)", "Fruit");

        Assert.Equal(new[] { $"Ức gà {tag} (cân sống)" }, Names(await ListAsync(admin, $"?q={Uri.EscapeDataString($"UC GA {tag}")}")));
        Assert.Equal(new[] { $"Chuối {tag} (bỏ vỏ)" }, Names(await ListAsync(admin, $"?q={Uri.EscapeDataString($"chuoi {tag}")}")));
        Assert.Equal(new[] { $"Ức gà bỏ da – USDA {tag}" },
            Names(await ListAsync(admin, $"?q={Uri.EscapeDataString($"bo da - usda {tag}")}")));
        Assert.Equal(3, (await ListAsync(admin, $"?q={tag}")).Count);
    }

    // @BR-f04-thu-vien-thuc-pham-010: từ khoá không khớp → rỗng
    [Fact]
    public async Task BR010_Keyword_without_match_returns_empty()
    {
        var admin = await factory.AdminClientAsync();

        Assert.Empty(await ListAsync(admin, $"?q={Uri.EscapeDataString($"sầu riêng xyz {Tag()}")}"));
    }

    // @BR-f04-thu-vien-thuc-pham-011: nhóm + từ khoá kết hợp (AND); mã nhóm không phân biệt hoa/thường
    [Fact]
    public async Task BR011_Group_and_keyword_combine()
    {
        var admin = await factory.AdminClientAsync();
        var tag = Tag();
        await FoodRequests.CreateAsync(admin, $"Cá hồi nuôi {tag}", "Protein");
        await FoodRequests.CreateAsync(admin, $"Cá rô phi {tag}", "Protein");
        await FoodRequests.CreateAsync(admin, $"Cam {tag}", "Fruit");
        await FoodRequests.CreateAsync(admin, $"Cải bó xôi {tag}", "Vegetable");

        Assert.Equal(new[] { $"Cá hồi nuôi {tag}", $"Cá rô phi {tag}" }, Names(await ListAsync(admin, $"?group=Protein&q={tag}")));
        Assert.Equal(new[] { $"Cải bó xôi {tag}" }, Names(await ListAsync(admin, $"?group=vegetable&q={tag}")));
        Assert.Empty(await ListAsync(admin, $"?group=Fat&q={tag}"));
    }

    // @BR-f04-thu-vien-thuc-pham-010: sắp theo tên; mỗi dòng có nhóm, đơn vị, số liệu (null = không tính macro)
    [Fact]
    public async Task BR010_List_is_sorted_by_name_and_carries_nutrition()
    {
        var admin = await factory.AdminClientAsync();
        var tag = Tag();
        await FoodRequests.CreateAsync(admin, $"B Whey {tag}", "Protein", "Scoop",
            c => c with { Kcal = 92m, Carb = 0m, Fat = 0m, Protein = 23m });
        await FoodRequests.CreateAsync(admin, $"A Muối hồng {tag}", "Other", "Gram");

        var rows = await ListAsync(admin, $"?q={tag}");

        Assert.Equal(new[] { $"A Muối hồng {tag}", $"B Whey {tag}" }, Names(rows));
        Assert.Equal(("Other", "Gram", (decimal?)null), (rows[0].Group, rows[0].Unit, rows[0].Kcal));
        Assert.Equal(("Protein", "Scoop", 92m, 23m, false),
            (rows[1].Group, rows[1].Unit, rows[1].Kcal!.Value, rows[1].Protein!.Value, rows[1].IsHidden));
    }

    // @BR-f04-thu-vien-thuc-pham-011 @ADR-f04-thu-vien-thuc-pham-003: nhóm ngoài 6 nhóm → 400 request.invalid
    [Fact]
    public async Task BR011_Unknown_group_is_rejected()
    {
        var response = await (await factory.AdminClientAsync()).GetAsync($"{FoodRequests.Url}?group=Drinks");

        await FoodRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "request.invalid");
    }

    // NFR-f04-thu-vien-thuc-pham-002: danh sách chỉ có thực phẩm của coach đang đăng nhập; học viên 403
    [Fact]
    public async Task List_contains_only_the_coachs_own_foods()
    {
        var tag = Tag();
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        await FoodRequests.CreateAsync(other, $"Riêng {tag}");
        var admin = await factory.AdminClientAsync();
        await FoodRequests.CreateAsync(admin, $"Của admin {tag}");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(new[] { $"Của admin {tag}" }, Names(await ListAsync(admin, $"?q={tag}")));
        Assert.Equal(new[] { $"Riêng {tag}" }, Names(await ListAsync(other, $"?q={tag}")));
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync($"{FoodRequests.Url}?q={tag}")).StatusCode);
    }
}
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Foods.FoodListTests"`
Expected: FAIL — build error `CS0246: The type or namespace name 'FoodListItemDto' could not be found`.

- [ ] **Step 3: Domain + Application + Infrastructure + Api — danh sách có lọc**

`backend/src/Coaching.Domain/Foods/FoodFilter.cs`:
```csharp
namespace Coaching.Domain.Foods;

/// <summary>
/// @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011: điều kiện danh sách thực phẩm.
/// <paramref name="NormalizedQuery"/> đã qua LibraryNameKey.For (rỗng = không lọc tên); <paramref name="Group"/> null = mọi nhóm;
/// <paramref name="Hidden"/> = true chỉ thực phẩm đã ẩn, false chỉ thực phẩm đang hiện.
/// </summary>
public sealed record FoodFilter(string NormalizedQuery, FoodGroup? Group, bool Hidden);
```

`backend/src/Coaching.Domain/Foods/IFoodRepository.cs` — thêm trước `void Add(Food f);`:
```csharp
    /// <summary>
    /// @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011: thực phẩm của coach thoả MỌI
    /// điều kiện của <paramref name="filter"/>, sắp theo tên, không theo dõi.
    /// </summary>
    Task<IReadOnlyList<Food>> ListAsync(Guid coachId, FoodFilter filter, CancellationToken ct = default);

```

`backend/src/Coaching.Application/Foods/FoodDtos.cs` — thêm cuối file:
```csharp

/// <summary>Một dòng của bảng Thư viện thực phẩm (đủ số liệu để hiện cột kcal/Carb/Fat/Pro — tech-design UI).</summary>
public sealed record FoodListItemDto(
    Guid Id,
    string Name,
    string Group,
    string Unit,
    decimal? Kcal,
    decimal? Carb,
    decimal? Fat,
    decimal? Protein,
    bool IsHidden)
{
    public static FoodListItemDto From(Food f) => new(
        f.Id, f.Name, f.Group.ToString(), f.Unit.ToString(),
        f.Nutrition?.Kcal, f.Nutrition?.Carb, f.Nutrition?.Fat, f.Nutrition?.Protein,
        f.IsHidden);
}
```

`backend/src/Coaching.Application/Foods/Queries/ListFoods.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods.Queries;

/// <summary>
/// @BR-f04-thu-vien-thuc-pham-008: <paramref name="Hidden"/> mặc định false — danh sách không gồm thực phẩm đã ẩn.
/// <paramref name="Group"/>: mã nhóm (ADR-f04-thu-vien-thuc-pham-003), trống = mọi nhóm.
/// </summary>
public sealed record ListFoodsQuery(string? Q, string? Group, bool Hidden);

public sealed class ListFoodsHandler(CurrentCoach currentCoach, IFoodRepository foods)
{
    public async Task<Result<IReadOnlyList<FoodListItemDto>>> HandleAsync(ListFoodsQuery query, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        FoodGroup? group = null;
        if (!string.IsNullOrWhiteSpace(query.Group))
        {
            if (!FoodClassification.TryParseGroup(query.Group, out var parsed))
                return FoodErrors.GroupInvalid; // 400 request.invalid
            group = parsed;
        }

        // @BR-f04-thu-vien-thuc-pham-010 @ADR-f04-thu-vien-thuc-pham-002: từ khoá chuẩn hoá giống SearchKey
        // @BR-f04-thu-vien-thuc-pham-011: nhóm + từ khoá kết hợp (AND)
        var filter = new FoodFilter(LibraryNameKey.For(query.Q), group, query.Hidden);
        var rows = await foods.ListAsync(coach.Id, filter, ct);

        IReadOnlyList<FoodListItemDto> items = rows.Select(FoodListItemDto.From).ToList();
        return Result<IReadOnlyList<FoodListItemDto>>.Success(items);
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — ngay sau `services.AddScoped<DeleteFoodHandler>(); …`:
```csharp
        services.AddScoped<ListFoodsHandler>(); // @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs` — thêm trước `public void Add(Food f)`:
```csharp
    // @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011 @ADR-f04-thu-vien-thuc-pham-002:
    // 1 truy vấn theo index (CoachId, IsHidden) + LIKE '%q%' trên SearchKey (EF escape ký tự đặc biệt của LIKE) — NFR-f04-thu-vien-thuc-pham-001
    public async Task<IReadOnlyList<Food>> ListAsync(Guid coachId, FoodFilter filter, CancellationToken ct = default)
    {
        var query = db.Foods.AsNoTracking().Where(f => f.CoachId == coachId && f.IsHidden == filter.Hidden);
        if (filter.NormalizedQuery.Length > 0)
            query = query.Where(f => f.SearchKey.Contains(filter.NormalizedQuery));
        if (filter.Group is { } group)
            query = query.Where(f => f.Group == group);

        return await query.OrderBy(f => f.Name).ThenBy(f => f.Id).ToListAsync(ct);
    }

```

`backend/src/Coaching.Api/Controllers/Admin/FoodsController.cs` — thêm action đầu class (trước `Create`):
```csharp
    // @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<FoodListItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? q, [FromQuery] string? group, [FromQuery] bool hidden,
        [FromServices] ListFoodsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(new ListFoodsQuery(q, group, hidden), cancellationToken)).ToActionResult(this);

```

- [ ] **Step 4: Chạy — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Foods.FoodListTests"`
Expected: PASS — 7 test `Passed`, `Failed: 0`.

- [ ] **Step 5: Tắt nạp thực phẩm ở host test + viết integration test nạp 95 thực phẩm và schema 0002**

`backend/tests/Coaching.Api.IntegrationTests/ApiFactory.cs` — trong `ConfigureWebHost`, sau dòng `builder.UseSetting("Seed:ExerciseLibrary", "false");`:
```csharp
        // @ADR-f04-thu-vien-thuc-pham-006: host test bắt đầu với thư viện thực phẩm trống (test nạp 95 thực phẩm tự bật lại)
        builder.UseSetting("Seed:FoodLibrary", "false");
```

`backend/tests/Coaching.Acceptance/Support/AcceptanceContext.cs` — thêm vào `Settings` (sau `["Seed:ExerciseLibrary"] = "false",`):
```csharp
        // @ADR-f04-thu-vien-thuc-pham-006: scenario BDD bắt đầu với thư viện thực phẩm trống
        ["Seed:FoodLibrary"] = "false",
```

`backend/tests/Coaching.Api.IntegrationTests/Foods/FoodSchemaTests.cs` — thêm test vào class:
```csharp

    // @ADR-f04-thu-vien-thuc-pham-006: changeset v0.6.0-0002 tạo bảng đánh dấu FoodLibrarySeeds; tag v0.6.0 vẫn là changeset cuối
    [Fact]
    public async Task Changelog_v0_6_0_creates_the_food_library_seed_marker_and_ends_with_the_tag()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.6.0-0002-food-library-seeds"}")
            .SingleAsync());
        var columns = (await db.Database
            .SqlQuery<string>($"SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {"FoodLibrarySeeds"}")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "CoachId", "FoodsAdded", "SeededAt" }, columns);

        var last = await db.Database
            .SqlQuery<string>($"SELECT TOP 1 [ID] AS [Value] FROM [DATABASECHANGELOG] ORDER BY [ORDEREXECUTED] DESC")
            .SingleAsync();
        Assert.Equal("v0.6.0-tag", last);
    }
```

`backend/tests/Coaching.Api.IntegrationTests/Foods/FoodLibrarySeedTests.cs`:
```csharp
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Foods;
using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Infrastructure.Persistence;
using Coaching.Infrastructure.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodLibrarySeedTests(ApiFactory factory)
{
    private static readonly string[] NoMacroFoods = ["Organic Lemon juice + 50ml", "Bột quế", "Muối hồng"];

    /// <summary>Khởi động (rồi tắt) một host trên cùng DB → DatabaseInitializer chạy lại.</summary>
    private async Task StartAsync(string environment, bool seedLibrary)
    {
        await using var host = factory.WithWebHostBuilder(b =>
        {
            b.UseEnvironment(environment);
            b.UseSetting("Email:Provider", "Log"); // Capture bị cấm ngoài dev/e2e (ADR-f01-p1-tai-khoan-hoc-vien-007)
            b.UseSetting(FoodLibrarySeeder.EnabledKey, seedLibrary ? "true" : "false");
        });
        _ = host.Services;
    }

    private async Task<int> CountAsync(Guid coachId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Foods.CountAsync(f => f.CoachId == coachId);
    }

    private static async Task<FoodListItemDto> FindAsync(HttpClient client, string name, bool hidden = false) =>
        Assert.Single((await client.GetFromJsonAsync<List<FoodListItemDto>>(
                $"{FoodRequests.Url}?q={Uri.EscapeDataString(name)}{(hidden ? "&hidden=true" : "")}"))!, r => r.Name == name);

    // @ADR-f04-thu-vien-thuc-pham-006 NFR-f04-thu-vien-thuc-pham-003: file nhúng có đủ 95 thực phẩm prototype, không trùng tên
    // chuẩn hoá, mọi số liệu hợp lệ theo luật nhập tay; "spoon" → Spoon (muỗng); 3 thực phẩm không tính macro
    [Fact]
    public void ADR006_Seed_file_has_the_95_prototype_foods()
    {
        var seeds = FoodLibrarySeeder.Load();

        Assert.Equal(95, seeds.Count);
        Assert.Equal(95, seeds.Select(s => LibraryNameKey.For(s.Name)).Distinct().Count());
        Assert.All(seeds, s => FoodNutrition.Create(s.Kcal, s.Carb, s.Fat, s.Protein)); // không ném lỗi
        Assert.Equal(
            new Dictionary<FoodGroup, int>
            {
                [FoodGroup.Protein] = 15, [FoodGroup.Carb] = 10, [FoodGroup.Fat] = 9,
                [FoodGroup.Fruit] = 34, [FoodGroup.Vegetable] = 24, [FoodGroup.Other] = 3,
            },
            seeds.GroupBy(s => s.Group).ToDictionary(g => g.Key, g => g.Count()));
        Assert.Equal(
            new Dictionary<FoodUnit, int>
            {
                [FoodUnit.Gram] = 89, [FoodUnit.Piece] = 1, [FoodUnit.Scoop] = 1, [FoodUnit.Spoon] = 3, [FoodUnit.Teaspoon] = 1,
            },
            seeds.GroupBy(s => s.Unit).ToDictionary(g => g.Key, g => g.Count()));
        Assert.Equal(NoMacroFoods.Order(StringComparer.Ordinal),
            seeds.Where(s => s.Kcal is null).Select(s => s.Name).Order(StringComparer.Ordinal));
        Assert.All(new[] { "HIGH Quality Organic Extra Virgin Olive Oil", "Dầu dừa (1 muỗng canh)" },
            name => Assert.Equal(FoodUnit.Spoon, seeds.Single(s => s.Name == name).Unit));
    }

    // @ADR-f04-thu-vien-thuc-pham-006 NFR-f04-thu-vien-thuc-pham-003: (a) coach thư viện trống nhận 95 thực phẩm ở host Production;
    // (b) khởi động lại không nhân đôi; (c) coach đã có ≥ 1 thực phẩm không được nạp; coach đã xoá hết sau khi nạp cũng không được nạp lại
    [Fact]
    public async Task ADR006_Empty_library_gets_95_foods_once_in_every_environment()
    {
        var admin = await factory.AdminClientAsync();
        await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Giữ thư viện admin")); // admin không trống → không bị nạp
        var (emptyCoach, emptyClient) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var (busyCoach, busyClient) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        await FoodRequests.CreateAsync(busyClient, "Thực phẩm riêng của coach");

        await StartAsync("Production", seedLibrary: true);

        Assert.Equal(95, await CountAsync(emptyCoach)); // (a)
        Assert.Equal(1, await CountAsync(busyCoach)); // (c)
        var whey = await FindAsync(emptyClient, "Whey");
        Assert.Equal(("Protein", "Scoop", 92m, 0m, 0m, 23m),
            (whey.Group, whey.Unit, whey.Kcal!.Value, whey.Carb!.Value, whey.Fat!.Value, whey.Protein!.Value));
        var coconut = await FindAsync(emptyClient, "Dầu dừa (1 muỗng canh)");
        Assert.Equal(("Fat", "Spoon", 121m, 13.5m), (coconut.Group, coconut.Unit, coconut.Kcal!.Value, coconut.Fat!.Value));
        Assert.Equal("Spoon", (await FindAsync(emptyClient, "HIGH Quality Organic Extra Virgin Olive Oil")).Unit);
        var chicken = await FindAsync(emptyClient, "Ức gà hoặc Cá trắng (cân sống)");
        Assert.Equal((103.6m, 0.87m, 1.73m, 21.13m), (chicken.Kcal!.Value, chicken.Carb!.Value, chicken.Fat!.Value, chicken.Protein!.Value));
        foreach (var name in NoMacroFoods)
        {
            var food = await FindAsync(emptyClient, name);
            Assert.Equal(("Other", (decimal?)null, (decimal?)null), (food.Group, food.Kcal, food.Protein));
        }
        var egg = await FindAsync(emptyClient, "Trứng gà (quả lớn ~50g)");
        Assert.Equal(("Piece", 72m), (egg.Unit, egg.Kcal!.Value));

        await StartAsync("Production", seedLibrary: true);
        Assert.Equal(95, await CountAsync(emptyCoach)); // (b)

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Foods] WHERE [CoachId] = {emptyCoach}");
        }
        await StartAsync("Staging", seedLibrary: true); // không dùng Development: appsettings.Development.json bật DemoSeed
        Assert.Equal(0, await CountAsync(emptyCoach)); // đã nạp một lần → không bao giờ nạp lại
        Assert.Equal(1, await CountAsync(busyCoach));
    }

    // @ADR-f04-thu-vien-thuc-pham-006: Seed:FoodLibrary=false (host test) → không nạp, không đánh dấu
    [Fact]
    public async Task ADR006_Seed_is_skipped_when_disabled_by_configuration()
    {
        var (coachId, _) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);

        await StartAsync("Production", seedLibrary: false);

        Assert.Equal(0, await CountAsync(coachId));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Set<FoodLibrarySeed>().AnyAsync(s => s.CoachId == coachId));
    }
}
```

- [ ] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Foods.FoodLibrarySeedTests|FullyQualifiedName~Coaching.Api.IntegrationTests.Foods.FoodSchemaTests"`
Expected: FAIL — build error `CS0103: The name 'FoodLibrarySeeder' does not exist in the current context` và `CS0246: The type or namespace name 'FoodLibrarySeed' could not be found`.

- [ ] **Step 7: Liquibase `v0.6.0-0002` — bảng đánh dấu đã nạp thư viện thực phẩm**

`database/changelog/v0.6.0/scripts/0002-food-library-seeds.sql`:
```sql
-- v0.6.0-0002: đánh dấu coach đã được nạp thư viện thực phẩm ban đầu
-- @ADR-f04-thu-vien-thuc-pham-006: mỗi coach chỉ nạp một lần — coach đã sửa/xoá thực phẩm không bao giờ bị nạp lại hay nhân đôi
CREATE TABLE [FoodLibrarySeeds] (
    [CoachId] uniqueidentifier NOT NULL,
    [SeededAt] datetimeoffset NOT NULL,
    [FoodsAdded] int NOT NULL,
    CONSTRAINT [PK_FoodLibrarySeeds] PRIMARY KEY ([CoachId]),
    CONSTRAINT [FK_FoodLibrarySeeds_Coaches_CoachId] FOREIGN KEY ([CoachId]) REFERENCES [Coaches] ([Id]) ON DELETE NO ACTION
);
GO
```

`database/changelog/v0.6.0/rollback/0002-food-library-seeds.rollback.sql`:
```sql
-- Rollback v0.6.0-0002
DROP TABLE IF EXISTS [FoodLibrarySeeds];
GO
```

`database/changelog/v0.6.0/0002-food-library-seeds.xml`:
```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <!-- @ADR-f04-thu-vien-thuc-pham-006: thư viện thực phẩm ban đầu nạp một lần mỗi coach -->
  <changeSet id="v0.6.0-0002-food-library-seeds" author="duc.hm4@kiotviet.com">
    <comment>F04: FoodLibrarySeeds — đánh dấu coach đã được nạp 95 thực phẩm ban đầu</comment>
    <sqlFile path="scripts/0002-food-library-seeds.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO" stripComments="false"/>
    <rollback>
      <sqlFile path="rollback/0002-food-library-seeds.rollback.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO"/>
    </rollback>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.6.0/changelog.xml` — include TRƯỚC changeset tag:
```xml
  <include file="0001-food-library.xml" relativeToChangelogFile="true"/>
  <include file="0002-food-library-seeds.xml" relativeToChangelogFile="true"/>
```

- [ ] **Step 8: Infrastructure — `FoodLibrarySeed`, `FoodLibrarySeeder`, file `foods.seed.json` nhúng, initializer, cấu hình**

`backend/src/Coaching.Infrastructure/Seeding/FoodLibrarySeed.cs`:
```csharp
namespace Coaching.Infrastructure.Seeding;

/// <summary>@ADR-f04-thu-vien-thuc-pham-006: coach đã được xét nạp thư viện thực phẩm ban đầu (FoodsAdded = 0 khi thư viện đã có thực phẩm).</summary>
internal sealed class FoodLibrarySeed(Guid coachId, DateTimeOffset seededAt, int foodsAdded)
{
    public Guid CoachId { get; private set; } = coachId;

    public DateTimeOffset SeededAt { get; private set; } = seededAt;

    public int FoodsAdded { get; private set; } = foodsAdded;
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/FoodLibrarySeedConfiguration.cs`:
```csharp
using Coaching.Domain.Coaches;
using Coaching.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>@ADR-f04-thu-vien-thuc-pham-006: bảng FoodLibrarySeeds (Liquibase v0.6.0-0002).</summary>
internal sealed class FoodLibrarySeedConfiguration : IEntityTypeConfiguration<FoodLibrarySeed>
{
    public void Configure(EntityTypeBuilder<FoodLibrarySeed> builder)
    {
        builder.ToTable("FoodLibrarySeeds");
        builder.HasKey(s => s.CoachId);
        builder.Property(s => s.CoachId).ValueGeneratedNever();
        builder.HasOne<Coach>().WithOne().HasForeignKey<FoodLibrarySeed>(s => s.CoachId).OnDelete(DeleteBehavior.Restrict);
    }
}
```

`backend/src/Coaching.Infrastructure/Seeding/FoodLibrarySeeder.cs`:
```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Coaching.Domain.Foods;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Seeding;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-006 NFR-f04-thu-vien-thuc-pham-003: thư viện thực phẩm ban đầu của coach — 95 thực phẩm prototype
/// (Phụ lục tech-design: giữ nguyên tên, nhóm, số liệu; spoon → Spoon (muỗng); 3 món không tính macro). Chạy lúc khởi động ở MỌI
/// môi trường; mỗi coach được xét đúng một lần (bảng FoodLibrarySeeds): thư viện trống → nạp 95 thực phẩm; đã có thực phẩm → chỉ
/// đánh dấu. Không bao giờ nạp lại, ghi đè hay nhân đôi. Host test tắt bằng Seed:FoodLibrary=false.
/// </summary>
public static class FoodLibrarySeeder
{
    public const string EnabledKey = "Seed:FoodLibrary";
    internal const string ResourceName = "Coaching.Infrastructure.Seeding.foods.seed.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerOptions.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task SeedAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct = default)
    {
        var coachIds = await db.Coaches
            .Where(coach => !db.Set<FoodLibrarySeed>().Any(s => s.CoachId == coach.Id))
            .Select(coach => coach.Id)
            .ToListAsync(ct);
        if (coachIds.Count == 0)
            return;

        var seeds = Load();
        foreach (var coachId in coachIds)
            await SeedCoachAsync(db, coachId, seeds, now, ct);
    }

    internal static async Task<int> SeedCoachAsync(AppDbContext db, Guid coachId, IReadOnlyList<SeedFood> seeds,
        DateTimeOffset now, CancellationToken ct)
    {
        var added = 0;
        if (!await db.Foods.AnyAsync(f => f.CoachId == coachId, ct))
        {
            foreach (var seed in seeds)
            {
                // cùng luật với coach nhập tay (BR-f04-thu-vien-thuc-pham-001, 003, 004, 006, 007, 012)
                var food = Food.Create(coachId, seed.Name, seed.Group, seed.Unit);
                food.SetNutrition(FoodNutrition.Create(seed.Kcal, seed.Carb, seed.Fat, seed.Protein));
                db.Foods.Add(food);
            }
            added = seeds.Count;
        }

        db.Set<FoodLibrarySeed>().Add(new FoodLibrarySeed(coachId, now, added));
        await db.SaveChangesAsync(ct);
        return added;
    }

    internal static IReadOnlyList<SeedFood> Load()
    {
        using var stream = typeof(FoodLibrarySeeder).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Thiếu resource nhúng {ResourceName}.");
        return JsonSerializer.Deserialize<List<SeedFood>>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"{ResourceName} rỗng.");
    }

    /// <summary>Một dòng của foods.seed.json: nhóm/đơn vị là mã enum; số liệu null cả 4 = không tính macro.</summary>
    internal sealed record SeedFood(
        string Name, FoodGroup Group, FoodUnit Unit, decimal? Kcal, decimal? Carb, decimal? Fat, decimal? Protein);
}
```

`backend/src/Coaching.Infrastructure/Seeding/foods.seed.json` — nội dung NGUYÊN VĂN dưới đây (95 dòng, sinh từ `FOODS` của prototype theo Phụ lục tech-design; không sửa tay):
```json
[
  {
    "name": "Ức gà hoặc Cá trắng (cân sống)",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 103.6,
    "carb": 0.87,
    "fat": 1.73,
    "protein": 21.13
  },
  {
    "name": "Ức gà (cân sống)",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 103.6,
    "carb": 0.87,
    "fat": 1.73,
    "protein": 21.13
  },
  {
    "name": "Thịt bò xay nạc 95% (cân sống)",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 137,
    "carb": 0,
    "fat": 5,
    "protein": 21.4
  },
  {
    "name": "Thăn heo nạc (cân sống)",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 109,
    "carb": 0,
    "fat": 2.2,
    "protein": 21
  },
  {
    "name": "Cá hồi nuôi (cân sống)",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 208,
    "carb": 0,
    "fat": 13.4,
    "protein": 20.4
  },
  {
    "name": "Tôm (cân sống, bỏ vỏ)",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 85,
    "carb": 0,
    "fat": 0.5,
    "protein": 20.1
  },
  {
    "name": "Trứng gà (quả lớn ~50g)",
    "group": "Protein",
    "unit": "Piece",
    "kcal": 72,
    "carb": 0.4,
    "fat": 4.8,
    "protein": 6.3
  },
  {
    "name": "Lòng trắng trứng",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 52,
    "carb": 0.7,
    "fat": 0.2,
    "protein": 10.9
  },
  {
    "name": "Whey",
    "group": "Protein",
    "unit": "Scoop",
    "kcal": 92,
    "carb": 0,
    "fat": 0,
    "protein": 23
  },
  {
    "name": "Đậu hũ",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 76,
    "carb": 1.9,
    "fat": 4.8,
    "protein": 8.1
  },
  {
    "name": "Ức gà bỏ da – USDA (cân sống)",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 120,
    "carb": 0,
    "fat": 2.6,
    "protein": 22.5
  },
  {
    "name": "Cá rô phi (cân sống)",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 96,
    "carb": 0,
    "fat": 1.7,
    "protein": 20.1
  },
  {
    "name": "Cá tuyết (cân sống)",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 82,
    "carb": 0,
    "fat": 0.7,
    "protein": 17.8
  },
  {
    "name": "Cá ngừ hộp ngâm nước (đã chắt)",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 116,
    "carb": 0,
    "fat": 0.8,
    "protein": 25.5
  },
  {
    "name": "Sữa chua Hy Lạp không đường 0% béo",
    "group": "Protein",
    "unit": "Gram",
    "kcal": 59,
    "carb": 3.6,
    "fat": 0.4,
    "protein": 10.2
  },
  {
    "name": "Cơm trắng",
    "group": "Carb",
    "unit": "Gram",
    "kcal": 123.5,
    "carb": 27.6,
    "fat": 0.27,
    "protein": 2.67
  },
  {
    "name": "Cream of Rice",
    "group": "Carb",
    "unit": "Gram",
    "kcal": 109.6,
    "carb": 25.93,
    "fat": 0,
    "protein": 1.47
  },
  {
    "name": "Cơm gạo lứt (cân chín)",
    "group": "Carb",
    "unit": "Gram",
    "kcal": 111,
    "carb": 23,
    "fat": 0.9,
    "protein": 2.6
  },
  {
    "name": "Khoai lang luộc (cân chín)",
    "group": "Carb",
    "unit": "Gram",
    "kcal": 76,
    "carb": 17.7,
    "fat": 0.1,
    "protein": 1.4
  },
  {
    "name": "Khoai tây luộc (cân chín)",
    "group": "Carb",
    "unit": "Gram",
    "kcal": 86,
    "carb": 20,
    "fat": 0.1,
    "protein": 1.7
  },
  {
    "name": "Bún / phở gạo (cân chín)",
    "group": "Carb",
    "unit": "Gram",
    "kcal": 108,
    "carb": 24,
    "fat": 0.2,
    "protein": 1.8
  },
  {
    "name": "Yến mạch cán (cân khô)",
    "group": "Carb",
    "unit": "Gram",
    "kcal": 379,
    "carb": 67.7,
    "fat": 6.5,
    "protein": 13.2
  },
  {
    "name": "Bánh mì nguyên cám",
    "group": "Carb",
    "unit": "Gram",
    "kcal": 247,
    "carb": 41.3,
    "fat": 3.4,
    "protein": 13
  },
  {
    "name": "Mì Ý (cân chín)",
    "group": "Carb",
    "unit": "Gram",
    "kcal": 158,
    "carb": 30.9,
    "fat": 0.9,
    "protein": 5.8
  },
  {
    "name": "Bắp ngọt luộc (cân hạt)",
    "group": "Carb",
    "unit": "Gram",
    "kcal": 96,
    "carb": 21,
    "fat": 1.5,
    "protein": 3.4
  },
  {
    "name": "HIGH Quality Organic Extra Virgin Olive Oil",
    "group": "Fat",
    "unit": "Spoon",
    "kcal": 121.5,
    "carb": 0,
    "fat": 13.5,
    "protein": 0
  },
  {
    "name": "Hạnh nhân",
    "group": "Fat",
    "unit": "Gram",
    "kcal": 648,
    "carb": 6.8,
    "fat": 60.8,
    "protein": 18.4
  },
  {
    "name": "Hạt điều",
    "group": "Fat",
    "unit": "Gram",
    "kcal": 553,
    "carb": 30.2,
    "fat": 43.9,
    "protein": 18.2
  },
  {
    "name": "Bơ đậu phộng",
    "group": "Fat",
    "unit": "Gram",
    "kcal": 588,
    "carb": 19.6,
    "fat": 50.4,
    "protein": 25.1
  },
  {
    "name": "Quả bơ (bỏ vỏ, hạt)",
    "group": "Fat",
    "unit": "Gram",
    "kcal": 160,
    "carb": 8.5,
    "fat": 14.7,
    "protein": 2
  },
  {
    "name": "Óc chó",
    "group": "Fat",
    "unit": "Gram",
    "kcal": 654,
    "carb": 13.7,
    "fat": 65.2,
    "protein": 15.2
  },
  {
    "name": "Hạt chia",
    "group": "Fat",
    "unit": "Gram",
    "kcal": 486,
    "carb": 42.1,
    "fat": 30.7,
    "protein": 16.5
  },
  {
    "name": "Đậu phộng",
    "group": "Fat",
    "unit": "Gram",
    "kcal": 567,
    "carb": 16.1,
    "fat": 49.2,
    "protein": 25.8
  },
  {
    "name": "Dầu dừa (1 muỗng canh)",
    "group": "Fat",
    "unit": "Spoon",
    "kcal": 121,
    "carb": 0,
    "fat": 13.5,
    "protein": 0
  },
  {
    "name": "Dứa",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 49.8,
    "carb": 11.6,
    "fat": 0.2,
    "protein": 0.4
  },
  {
    "name": "Frozen Blueberries",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 37,
    "carb": 9.25,
    "fat": 0,
    "protein": 0
  },
  {
    "name": "Chuối (bỏ vỏ)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 89,
    "carb": 22.8,
    "fat": 0.3,
    "protein": 1.1
  },
  {
    "name": "Táo",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 52,
    "carb": 13.8,
    "fat": 0.2,
    "protein": 0.3
  },
  {
    "name": "Dưa hấu (bỏ vỏ)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 30,
    "carb": 7.6,
    "fat": 0.2,
    "protein": 0.6
  },
  {
    "name": "Cam (bỏ vỏ)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 47,
    "carb": 11.8,
    "fat": 0.1,
    "protein": 0.9
  },
  {
    "name": "Xoài (bỏ vỏ, hạt)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 60,
    "carb": 15,
    "fat": 0.4,
    "protein": 0.8
  },
  {
    "name": "Đu đủ (bỏ vỏ, hạt)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 43,
    "carb": 10.8,
    "fat": 0.3,
    "protein": 0.5
  },
  {
    "name": "Ổi",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 68,
    "carb": 14.3,
    "fat": 1,
    "protein": 2.6
  },
  {
    "name": "Nho",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 69,
    "carb": 18.1,
    "fat": 0.2,
    "protein": 0.7
  },
  {
    "name": "Kiwi xanh (bỏ vỏ)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 61,
    "carb": 14.7,
    "fat": 0.5,
    "protein": 1.1
  },
  {
    "name": "Dâu tây",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 32,
    "carb": 7.7,
    "fat": 0.3,
    "protein": 0.7
  },
  {
    "name": "Rau xanh tùy chọn",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 18.7,
    "carb": 3.5,
    "fat": 0,
    "protein": 1.17
  },
  {
    "name": "Bông cải xanh",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 34,
    "carb": 7,
    "fat": 0.4,
    "protein": 2.8
  },
  {
    "name": "Cải bó xôi",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 23,
    "carb": 3.6,
    "fat": 0.4,
    "protein": 2.9
  },
  {
    "name": "Organic Lemon juice + 50ml",
    "group": "Other",
    "unit": "Teaspoon",
    "kcal": null,
    "carb": null,
    "fat": null,
    "protein": null
  },
  {
    "name": "Bột quế",
    "group": "Other",
    "unit": "Spoon",
    "kcal": null,
    "carb": null,
    "fat": null,
    "protein": null
  },
  {
    "name": "Muối hồng",
    "group": "Other",
    "unit": "Gram",
    "kcal": null,
    "carb": null,
    "fat": null,
    "protein": null
  },
  {
    "name": "Rau muống (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 19,
    "carb": 3.13,
    "fat": 0.2,
    "protein": 2.6
  },
  {
    "name": "Cải thảo (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 16,
    "carb": 3.23,
    "fat": 0.2,
    "protein": 1.2
  },
  {
    "name": "Cải thìa (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 13,
    "carb": 2.2,
    "fat": 0.2,
    "protein": 1.5
  },
  {
    "name": "Bắp cải (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 25,
    "carb": 5.8,
    "fat": 0.1,
    "protein": 1.3
  },
  {
    "name": "Cà rốt (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 41,
    "carb": 9.58,
    "fat": 0.2,
    "protein": 0.9
  },
  {
    "name": "Dưa leo (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 16,
    "carb": 2.95,
    "fat": 0.2,
    "protein": 0.6
  },
  {
    "name": "Cà chua (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 18,
    "carb": 3.89,
    "fat": 0.2,
    "protein": 0.9
  },
  {
    "name": "Đậu que (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 31,
    "carb": 6.97,
    "fat": 0.22,
    "protein": 1.8
  },
  {
    "name": "Bí đao (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 13,
    "carb": 3,
    "fat": 0.2,
    "protein": 0.4
  },
  {
    "name": "Su su (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 19,
    "carb": 4.51,
    "fat": 0.1,
    "protein": 0.8
  },
  {
    "name": "Bí đỏ (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 26,
    "carb": 6.5,
    "fat": 0.1,
    "protein": 1
  },
  {
    "name": "Nấm mỡ trắng (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 22,
    "carb": 3.26,
    "fat": 0.34,
    "protein": 3.09
  },
  {
    "name": "Nấm bào ngư (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 33,
    "carb": 6.1,
    "fat": 0.4,
    "protein": 3.3
  },
  {
    "name": "Súp lơ trắng (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 25,
    "carb": 4.97,
    "fat": 0.28,
    "protein": 1.92
  },
  {
    "name": "Măng tây (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 20,
    "carb": 3.88,
    "fat": 0.12,
    "protein": 2.2
  },
  {
    "name": "Ớt chuông đỏ (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 26,
    "carb": 6.03,
    "fat": 0.3,
    "protein": 0.99
  },
  {
    "name": "Cà tím (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 25,
    "carb": 5.88,
    "fat": 0.18,
    "protein": 0.98
  },
  {
    "name": "Mướp đắng (khổ qua) (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 17,
    "carb": 3.7,
    "fat": 0.17,
    "protein": 1
  },
  {
    "name": "Đậu bắp (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 33,
    "carb": 7.45,
    "fat": 0.19,
    "protein": 1.93
  },
  {
    "name": "Cải bẹ xanh (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 27,
    "carb": 4.67,
    "fat": 0.42,
    "protein": 2.86
  },
  {
    "name": "Giá đỗ (cân sống)",
    "group": "Vegetable",
    "unit": "Gram",
    "kcal": 30,
    "carb": 5.9,
    "fat": 0.2,
    "protein": 3
  },
  {
    "name": "Bưởi (bỏ vỏ, tép)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 38,
    "carb": 9.62,
    "fat": 0.04,
    "protein": 0.76
  },
  {
    "name": "Quýt (bỏ vỏ)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 53,
    "carb": 13.34,
    "fat": 0.31,
    "protein": 0.81
  },
  {
    "name": "Thanh long (bỏ vỏ)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 66,
    "carb": 13.2,
    "fat": 1,
    "protein": 1
  },
  {
    "name": "Lê",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 57,
    "carb": 15.23,
    "fat": 0.14,
    "protein": 0.36
  },
  {
    "name": "Việt quất tươi",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 57,
    "carb": 14.49,
    "fat": 0.33,
    "protein": 0.74
  },
  {
    "name": "Mít (múi, bỏ hạt)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 95,
    "carb": 23.25,
    "fat": 0.64,
    "protein": 1.72
  },
  {
    "name": "Sầu riêng (múi, bỏ hạt)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 147,
    "carb": 27.09,
    "fat": 5.33,
    "protein": 1.47
  },
  {
    "name": "Chôm chôm (cùi)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 69,
    "carb": 16.3,
    "fat": 0.4,
    "protein": 1
  },
  {
    "name": "Nhãn (cùi)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 60,
    "carb": 15.14,
    "fat": 0.1,
    "protein": 1.31
  },
  {
    "name": "Vải (cùi)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 66,
    "carb": 16.53,
    "fat": 0.44,
    "protein": 0.83
  },
  {
    "name": "Mận",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 46,
    "carb": 11.42,
    "fat": 0.28,
    "protein": 0.7
  },
  {
    "name": "Chanh dây (ruột cả hạt)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 97,
    "carb": 23.38,
    "fat": 0.7,
    "protein": 2.2
  },
  {
    "name": "Hồng xiêm (bỏ vỏ, hạt)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 83,
    "carb": 19.96,
    "fat": 1.1,
    "protein": 0.44
  },
  {
    "name": "Mãng cầu ta / na (cùi)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 94,
    "carb": 23.64,
    "fat": 0.29,
    "protein": 2.06
  },
  {
    "name": "Mãng cầu xiêm (cùi)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 66,
    "carb": 16.84,
    "fat": 0.3,
    "protein": 1
  },
  {
    "name": "Dưa lưới ruột cam (bỏ vỏ)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 34,
    "carb": 8.16,
    "fat": 0.19,
    "protein": 0.84
  },
  {
    "name": "Dưa vàng ruột xanh (bỏ vỏ)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 36,
    "carb": 9.09,
    "fat": 0.14,
    "protein": 0.54
  },
  {
    "name": "Khế",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 31,
    "carb": 6.73,
    "fat": 0.33,
    "protein": 1.04
  },
  {
    "name": "Lựu (hạt)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 83,
    "carb": 18.7,
    "fat": 1.17,
    "protein": 1.67
  },
  {
    "name": "Đào",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 39,
    "carb": 9.54,
    "fat": 0.25,
    "protein": 0.91
  },
  {
    "name": "Hồng giòn",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 70,
    "carb": 18.59,
    "fat": 0.19,
    "protein": 0.58
  },
  {
    "name": "Cherry (bỏ hạt)",
    "group": "Fruit",
    "unit": "Gram",
    "kcal": 63,
    "carb": 16.01,
    "fat": 0.2,
    "protein": 1.06
  }
]
```

`backend/src/Coaching.Infrastructure/Coaching.Infrastructure.csproj` — trong `ItemGroup` có `exercises.seed.json`, thêm:
```xml
    <!-- @ADR-f04-thu-vien-thuc-pham-006: thư viện thực phẩm ban đầu (95 món), nạp ở mọi môi trường -->
    <EmbeddedResource Include="Seeding\foods.seed.json" LogicalName="Coaching.Infrastructure.Seeding.foods.seed.json" />
```

`backend/src/Coaching.Infrastructure/Seeding/DatabaseInitializer.cs` — ngay sau khối nạp thư viện bài tập (`if (… ExerciseLibrarySeeder.EnabledKey …) await ExerciseLibrarySeeder.SeedAsync(…);`):
```csharp

        // @ADR-f04-thu-vien-thuc-pham-006 NFR-f04-thu-vien-thuc-pham-003: thư viện thực phẩm ban đầu 95 món — mọi môi trường,
        // một lần mỗi coach; host test đặt Seed:FoodLibrary=false để bắt đầu với thư viện trống
        if (sp.GetRequiredService<IConfiguration>().GetValue(FoodLibrarySeeder.EnabledKey, true))
            await FoodLibrarySeeder.SeedAsync(db, clock.UtcNow, cancellationToken);
```

`backend/src/Coaching.Api/appsettings.json` — mục `Seed`:
```json
  "Seed": {
    "ExerciseLibrary": true,
    "FoodLibrary": true
  },
```

- [ ] **Step 9: Chạy integration test nạp thư viện + schema — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Foods|FullyQualifiedName~Coaching.Api.IntegrationTests.Exercises.ExerciseLibrarySeedTests"`
Expected: PASS — `FoodLibrarySeedTests` (3), `FoodSchemaTests` (4), `FoodListTests` (7), các test Foods khác và `ExerciseLibrarySeedTests` (3 — host phụ thừa hưởng `Seed:FoodLibrary=false` nên không nạp thực phẩm) `Passed`, `Failed: 0`.

- [ ] **Step 10: Acceptance — `FoodApi.ListAsync`, `LibrarySearch` + bind Rule BR-010, 011 và Then còn lại của BR-008**

`backend/tests/Coaching.Acceptance/Support/LibrarySearch.cs`:
```csharp
namespace Coaching.Acceptance.Support;

/// <summary>
/// Kết quả tìm gần nhất của scenario (Reqnroll tạo mới mỗi scenario). Step chung "kết quả tìm rỗng" dùng cho cả thư viện bài tập
/// (BR-f03-thu-vien-bai-tap-018) và thư viện thực phẩm (BR-f04-thu-vien-thuc-pham-010) — một câu chỉ có một binding.
/// </summary>
public sealed class LibrarySearch
{
    public IReadOnlyList<string>? LastNames { get; set; }
}
```

`backend/tests/Coaching.Acceptance/Support/FoodApi.cs` — thêm method trước `AssertErrorAsync` (file đã `using Coaching.Application.Foods;` cho `FoodListItemDto`):
```csharp
    // @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011: group là nhãn trong living doc
    public async Task<IReadOnlyList<FoodListItemDto>> ListAsync(string? q = null, string? group = null, bool hidden = false)
    {
        var query = new List<string>();
        if (q is not null)
            query.Add($"q={Uri.EscapeDataString(q)}");
        if (group is not null)
            query.Add($"group={Groups[group]}");
        if (hidden)
            query.Add("hidden=true");

        var response = await ctx.GetAsync(query.Count == 0 ? Url : $"{Url}?{string.Join('&', query)}", coach.AdminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<FoodListItemDto>>())!;
    }

```

`backend/tests/Coaching.Acceptance/Steps/ExerciseListSteps.cs` — constructor nhận thêm `LibrarySearch`, `Search` ghi kết quả chung, `ResultsEmpty` đọc kết quả chung:
```csharp
public sealed class ExerciseListSteps(ExerciseApi exercises, LibrarySearch search)
```
```csharp
    // @BR-f03-thu-vien-bai-tap-018
    [When(@"^coach tìm bài với từ khoá ""([^""]*)""$")]
    public async Task Search(string keyword)
    {
        _results = await exercises.ListAsync(q: keyword);
        search.LastNames = Names;
    }
```
```csharp
    // @BR-f03-thu-vien-bai-tap-018 @BR-f04-thu-vien-thuc-pham-010: dùng chung cho thư viện bài tập và thực phẩm (LibrarySearch)
    [Then(@"^kết quả tìm rỗng$")]
    public void ResultsEmpty() =>
        Assert.Empty(search.LastNames ?? throw new InvalidOperationException("Scenario chưa tìm trong thư viện nào."));
```

`backend/tests/Coaching.Acceptance/Steps/FoodListSteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Foods;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class FoodListSteps(AcceptanceContext ctx, FoodApi foods, LibrarySearch search)
{
    private IReadOnlyList<FoodListItemDto> _results = [];

    private string[] Names => _results.Select(r => r.Name).ToArray();

    // @BR-f04-thu-vien-thuc-pham-011: bảng | ten | nhom | don_vi |
    [Given(@"^thư viện có các thực phẩm:$")]
    public async Task HasMany(Table table)
    {
        foreach (var row in table.Rows)
            await foods.CreateOkAsync(row["ten"], row["nhom"], row["don_vi"]);
    }

    // @BR-f04-thu-vien-thuc-pham-010
    [When(@"^coach tìm thực phẩm với từ khoá ""([^""]*)""$")]
    public async Task Search(string keyword)
    {
        _results = await foods.ListAsync(q: keyword);
        search.LastNames = Names;
    }

    // @BR-f04-thu-vien-thuc-pham-011
    [When(@"^coach lọc nhóm ""([^""]*)"" với từ khoá ""([^""]*)""$")]
    public async Task FilterGroupAndKeyword(string group, string keyword) => _results = await foods.ListAsync(keyword, group);

    // @BR-f04-thu-vien-thuc-pham-011: đúng hai thực phẩm thoả đồng thời nhóm và từ khoá, không có thực phẩm nhóm khác
    [Then(@"^kết quả chỉ có ""([^""]*)"" và ""([^""]*)""$")]
    public void ResultsOnlyTwo(string first, string second) =>
        Assert.Equal(new[] { first, second }.Order(StringComparer.Ordinal), Names.Order(StringComparer.Ordinal));

    // @BR-f04-thu-vien-thuc-pham-008: danh sách mặc định (không gồm thực phẩm đã ẩn); lệnh ẩn/bỏ ẩn trước đó phải thành công
    [Then(@"^danh sách thực phẩm mặc định (có|không có) ""([^""]*)""$")]
    public async Task DefaultList(string presence, string name)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var names = (await foods.ListAsync()).Select(r => r.Name).ToArray();
        if (presence == "có")
            Assert.Contains(name, names);
        else
            Assert.DoesNotContain(name, names);
    }

    // @BR-f04-thu-vien-thuc-pham-008
    [Then(@"^danh sách thực phẩm đã ẩn có ""([^""]*)""$")]
    public async Task HiddenListHas(string name) =>
        Assert.Contains(await foods.ListAsync(hidden: true), r => r.Name == name && r.IsHidden);
}
```

- [ ] **Step 11: Chạy acceptance Rule BR-008, 010, 011 (+ BR-018 của F03 dùng step chung) — kỳ vọng PASS**

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f04-thu-vien-thuc-pham-008|Category=BR-f04-thu-vien-thuc-pham-010|Category=BR-f04-thu-vien-thuc-pham-011|Category=BR-f03-thu-vien-bai-tap-018)&Category!=web&Category!=manual"`
Expected: PASS — BR-f04-008 ×2, BR-f04-010 ×1 ("Từ khoá không khớp thực phẩm nào"), BR-f04-011 ×1 và toàn bộ scenario `@api` của BR-f03-thu-vien-bai-tap-018 (gồm "Từ khoá không khớp bài nào") `Passed`, `Failed: 0`. Không có `No matching step definition found`, không có `Ambiguous step definitions`.

- [ ] **Step 12: Verify tổng backend — toàn bộ living doc F04 `@api` xanh**

Run: `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: Build thành công (0 warning). Mọi test `Passed`, `Failed: 0`: 29 scenario/example `@api` của `thu-vien-thuc-pham.feature` (BR-001 ×3, 002 ×6, 003 ×2, 004 ×2, 005 ×3, 006 ×3, 007 ×3, 008 ×2, 009 ×1, 010 ×1, 011 ×1, 012 ×1, 014 ×1), toàn bộ F00–F03 (gồm acceptance BR-f03-thu-vien-bai-tap-018 qua `LibrarySearch`). Không còn `No matching step definition found`. (`@web` BR-002 "Tên khác nhau là hai thực phẩm khác nhau" và outline BR-010 "Tìm theo một phần tên, không dấu" bind ở Task 8; `@manual` BR-009/BR-013 chờ F05.)

- [ ] **Step 13: Commit**

```bash
git add database/changelog/v0.6.0 backend/src/Coaching.Domain/Foods/FoodFilter.cs backend/src/Coaching.Domain/Foods/IFoodRepository.cs backend/src/Coaching.Application/Foods/Queries/ListFoods.cs backend/src/Coaching.Application/Foods/FoodDtos.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/FoodRepository.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/FoodLibrarySeedConfiguration.cs backend/src/Coaching.Infrastructure/Seeding/FoodLibrarySeed.cs backend/src/Coaching.Infrastructure/Seeding/FoodLibrarySeeder.cs backend/src/Coaching.Infrastructure/Seeding/foods.seed.json backend/src/Coaching.Infrastructure/Seeding/DatabaseInitializer.cs backend/src/Coaching.Infrastructure/Coaching.Infrastructure.csproj backend/src/Coaching.Api/Controllers/Admin/FoodsController.cs backend/src/Coaching.Api/appsettings.json backend/tests/Coaching.Api.IntegrationTests/ApiFactory.cs backend/tests/Coaching.Api.IntegrationTests/Foods backend/tests/Coaching.Acceptance/Support/AcceptanceContext.cs backend/tests/Coaching.Acceptance/Support/FoodApi.cs backend/tests/Coaching.Acceptance/Support/LibrarySearch.cs backend/tests/Coaching.Acceptance/Steps/FoodListSteps.cs backend/tests/Coaching.Acceptance/Steps/ExerciseListSteps.cs
git commit -m "$(cat <<'EOF'
feat(foods): list, search and filter foods; seed the coach's 95 prototype foods once in every environment (BR-f04-thu-vien-thuc-pham-010, 011; ADR-f04-thu-vien-thuc-pham-006)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
)"
```

---

#### Lệch so với skeleton / tech-design (Part A — Task 1–5)

| # | Skeleton / tech-design | Plan (theo code thật F03) | Lý do |
|---|---|---|---|
| 1 | `Food` có `CreatedAt`/`UpdatedAt`; `Create/Rename/Classify/SetNutrition/Hide/Unhide` nhận `DateTimeOffset now`; bảng `Foods` có cột `CreatedAt`, `UpdatedAt` | Bỏ cả hai cột và tham số `now` | `Exercise`/bảng `Exercises` thật không có (skeleton cho phép theo pattern thật) |
| 2 | `Food.Nutrition` là thuộc tính lưu trực tiếp | `Nutrition` chỉ đọc, dựng từ 4 thuộc tính private `Kcal/Carb/Fat/Protein` ↔ 4 cột `decimal(9,2) NULL`; `SetNutrition` ghi cả 4 | Tránh phụ thuộc complex type tuỳ chọn của EF; ngoài aggregate vẫn chỉ thấy `FoodNutrition?` |
| 3 | `request.invalid` cho mã nhóm/đơn vị sai | `FoodErrors.GroupInvalid` / `UnitInvalid` mang mã `request.invalid` (Application chưa có helper `request.invalid`, theo kiểu `ExerciseErrors.CategoryKindInvalid`); Domain thêm chốt `food.group_invalid`/`food.unit_invalid` (API không chạm tới) | Theo skeleton: nói rõ cách làm |
| 4 | `FoodNutrition.Create` chỉ có 3 lỗi | Thêm chặn kỹ thuật `food.nutrition_too_large` (> 9 999 999,99) | Cột `decimal(9,2)` tràn → 500; spec "không giới hạn tối đa" là nghiệp vụ, đây là sức chứa cột |
| 5 | BR-002, BR-014 thuộc Task 2 | Scenario BR-002 "Sửa số liệu và giữ nguyên tên…" và BR-014 "Lưu dựa trên bản cũ bị từ chối" bind ở Task 3 (step đều dùng số liệu); Task 2 kiểm BR-014 bằng integration test | Task 2 chưa nối số liệu (skeleton) |
| 6 | BR-008 thuộc Task 4 | Task 4 bind step When (ẩn/bỏ ẩn); step Then đọc danh sách bind ở Task 5 | `GET /api/admin/foods` thuộc Task 5 |
| 7 | — | Task 5 sửa `ExerciseListSteps` (F03): step `kết quả tìm rỗng` trùng chữ giữa F03 và F04 → một binding đọc `LibrarySearch` dùng chung | Reqnroll báo ambiguous nếu bind hai lần |
| 8 | `IFoodRepository.ListAsync` trả `IReadOnlyList<Food>` | Giữ đúng skeleton (khác F03 dùng `ExerciseListRow`) | Thực phẩm không cần tra tên danh mục |

---

### Task 6: [UI] Thư viện thực phẩm

Màn hình (tech-design §3 "Thiết kế giao diện (UI)"): **Thư viện thực phẩm** `/thu-vien/thuc-pham` + mục rail "Thư viện thực phẩm" ngay dưới "Thư viện bài tập". Prototype **chưa có** màn này (*Suy ra*, PO chọn 2026-11-30): khung `AdThuVien` (extract `.kv/sdd/proto/AdThuVien.md`), giá trị chép nguyên văn như `exercise-library.component.ts` của F03 đang dùng: main `padding: 28px clamp(16px, 3vw, 44px) 48px; gap: 22px`; header `flex-wrap; justify-content: space-between; gap: 16px; align-items: flex-end`; H1 Barlow 800 46px line-height 1.05 (`< 880px` 38px) + dòng tóm tắt `margin: 6px 0 0` 14px `--ink2`; nút chính "Thêm thực phẩm" 50px padding `0 26px` Barlow 700 20px + icon cộng 16px stroke 2.5; ô tìm 48px radius 14 viền `--field` 15px; chip 40px padding `0 16px` 14px (bật: nền `--primary`, chữ `--onPrimary` 600, không viền; tắt: nền `--surface`, viền `--field`) gap 8; khung bảng `overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; background: var(--tableBg)`; header bảng 13px 500 `--muted` padding `12px 14px` viền dưới `--line`; ô `11px 14px` viền dưới `--rowLine`; hover dòng `--rowHover`; cột số căn phải `--ink2` (như cột cuối của bảng `AdThuVien`). Hộp báo `--okBg/--okInk` hoặc `--warnBg/--warn` 14px 600 radius 12 padding `10px 14px` như F03.

**Bảng đầy đủ, không aside** (PO chọn): cột Thực phẩm (`th scope=row`), Nhóm, Tính trên ("100g", "1 quả", "1 scoop", "1 muỗng", "1 thìa"), kcal, Carb, Fat, Pro (1 chữ số thập phân, dấu phẩy, Barlow Condensed 600 16px `tabular-nums`, căn phải; thực phẩm không tính macro hiện "—"), cột thao tác (tiêu đề chỉ cho trình đọc màn hình) với "Sửa" (link tới `/thu-vien/thuc-pham/:id/sua`), "Ẩn"/"Bỏ ẩn", "Xoá" (hỏi xác nhận) — nút trong bảng 36px (chiều cao control trong bảng 36–40px của CLAUDE.md), kiểu nút phụ viền `--field` như `.small-btn` của form F03; "Xoá" kiểu `.danger` của F03 (chữ `--alert` gạch chân). Dòng đang ẩn (khi xem "Đã ẩn") có nhãn `dbx-status-badge` tone `paused` dense "Đã ẩn" cạnh tên. Bảng `min-width: 760px` (7 cột + thao tác); **dưới 880px** cột tên dính trái (`position: sticky; left: 0`, nền `--tableBg`, hover `--rowHover`, vạch phải `--line`) để cuộn ngang 390px vẫn thấy tên (tech-design §7).

Chip: "Tất cả (n)" + 6 nhóm theo thứ tự Đạm, Tinh bột, Chất béo, Trái cây, Rau, Khác kèm số (đếm trên danh sách mặc định — không ẩn, không lọc) + "Đã ẩn". Lọc nhóm và tìm đều ở server (`group`, `q`, `hidden`) — kết hợp đồng thời (BR-f04-thu-vien-thuc-pham-011 ở server); chip "Đã ẩn" gửi `hidden=true` + từ khoá, không gửi nhóm. Ô tìm nhãn ẩn "Tìm thực phẩm", tìm khi Enter hoặc rời ô (như F03).

Tạo luôn helper dùng chung cho Task 7: `food.models.ts`, `foods.api.ts`, `nutrition-format.ts`. `problemCode`/`problemTitle` dùng lại từ `../exercises/exercises.api` (không nhân bản).

**Files:**
- Create: `frontend/projects/admin/src/app/foods/food.models.ts`
- Create: `frontend/projects/admin/src/app/foods/foods.api.ts`, `foods.api.spec.ts`
- Create: `frontend/projects/admin/src/app/foods/nutrition-format.ts`, `nutrition-format.spec.ts`
- Create: `frontend/projects/admin/src/app/foods/food-library.component.ts`, `food-library.component.spec.ts`
- Modify: `frontend/projects/shared/src/lib/ui/icons.ts` (thêm `bowl`, path nguyên văn icon "Dinh dưỡng" của prototype `HvDinhDuong`)
- Modify: `frontend/projects/admin/src/app/shell/admin-shell.component.ts`, `admin-shell.component.spec.ts`
- Modify: `frontend/projects/admin/src/app/app.routes.ts`

**Interfaces:**
- Consumes: Task 2–5 — `GET /api/admin/foods?q&group&hidden` → `200 [{ id, name, group, unit, kcal, carb, fat, protein, isHidden }]` sắp theo tên (`group` ∈ `Protein|Carb|Fat|Fruit|Vegetable|Other`, `unit` ∈ `Gram|Piece|Scoop|Spoon|Teaspoon`, số liệu `number | null`); `GET /api/admin/foods/{id}` → `FoodDetailDto` (các trường trên + `version`); `POST /api/admin/foods` → `201 FoodDetailDto`; `PUT /api/admin/foods/{id}` (+ `version`) → `200 FoodDetailDto`; `POST /api/admin/foods/{id}/hide|unhide` → `200 FoodDetailDto`; `DELETE /api/admin/foods/{id}` → `204`, `409 { code: "food.in_use", title: "Thực phẩm đang có trong thực đơn, chỉ ẩn được." }`, `404 food.not_found`. ProblemDetails có `code` + `title` (`ResultExtensions.ToProblem`). F03 — `problemCode`, `problemTitle` (`exercises/exercises.api.ts`), `AdminShellComponent`, `ICONS`, `StatusBadgeComponent`, `AuthService.apiUrl`.
- Produces: `FoodsApi` (`list(filter)`, `get(id)`, `create(body)`, `update(id, body)`, `hide(id)`, `unhide(id)`, `remove(id)`); models `FoodGroup`, `FoodUnit`, `FOOD_GROUPS`, `FOOD_UNITS`, `groupLabel`, `unitLabel`, `basisLabel`, `FoodListItem`, `FoodDetail`, `FoodFilter`, `SaveFoodBody`; `formatNutrition`, `formatNutritionInput`, `parseNutrition`, `NutritionProblem`, `NutritionInput`; `FoodLibraryComponent`, route `/thu-vien/thuc-pham`; `ICONS.bowl`. Selector cho Task 8: H1 "Thư viện thực phẩm", ô tìm nhãn "Tìm thực phẩm" (Enter để tìm), link "Thêm thực phẩm", `tbody tr` với `th[scope=row]` (rowheader = tên thực phẩm) + `td` Nhóm / Tính trên / số liệu.

- [ ] **Step 1: Viết spec cho helper số liệu và API**

`frontend/projects/admin/src/app/foods/nutrition-format.spec.ts`:
```ts
import { describe, expect, it } from 'vitest';
import { formatNutrition, formatNutritionInput, parseNutrition } from './nutrition-format';

// @BR-f04-thu-vien-thuc-pham-006 @BR-f04-thu-vien-thuc-pham-007: hiển thị 1 chữ số thập phân, dấu phẩy; không tính macro → "—"
describe('formatNutrition', () => {
  it.each([
    [120, '120,0'],
    [0, '0,0'],
    [2.6, '2,6'],
    [21.13, '21,1'],
    [0.27, '0,3'],
    [2.65, '2,7'],
    [0.05, '0,1'],
    [654, '654,0'],
  ])('shows %s as "%s"', (value, text) => {
    expect(formatNutrition(value)).toBe(text);
  });

  it('shows — when the food has no nutrition', () => {
    expect(formatNutrition(null)).toBe('—');
  });
});

describe('formatNutritionInput', () => {
  it.each([
    [22.5, '22,5'],
    [21.13, '21,13'],
    [120, '120'],
    [0, '0'],
    [null, ''],
  ])('puts %s in the box as "%s"', (value, text) => {
    expect(formatNutritionInput(value)).toBe(text);
  });
});

// @BR-f04-thu-vien-thuc-pham-006: số ≥ 0, tối đa 2 chữ số thập phân, nhận dấu phẩy hoặc chấm; giá trị tối đa không chặn
describe('parseNutrition', () => {
  it.each([
    ['120', 120],
    ['0', 0],
    ['2,6', 2.6],
    ['2.6', 2.6],
    [' 22,5 ', 22.5],
    ['21,13', 21.13],
    ['12345678', 12345678],
    ['', null],
    ['   ', null],
  ])('reads "%s"', (text, expected) => {
    expect(parseNutrition(text)).toBe(expected);
  });

  it.each(['abc', '2,6 g', '1.2.3', ',5', '5,', '- abc'])('rejects "%s" as not a number', (text) => {
    expect(parseNutrition(text)).toBe('invalid');
  });

  it.each(['-1', '-0,5', '-23,456'])('rejects "%s" as negative', (text) => {
    expect(parseNutrition(text)).toBe('negative');
  });

  it.each(['23,456', '0.125'])('rejects "%s" for more than 2 decimal places', (text) => {
    expect(parseNutrition(text)).toBe('precision');
  });
});
```

`frontend/projects/admin/src/app/foods/foods.api.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { basisLabel, groupLabel, unitLabel } from './food.models';
import { FoodsApi } from './foods.api';

describe('FoodsApi', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    return { api: TestBed.inject(FoodsApi), http: TestBed.inject(HttpTestingController) };
  }

  // @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011: tìm/lọc ở server, chỉ gửi điều kiện đã chọn
  it('lists without parameters by default and sends only the filters that are set', () => {
    const { api, http } = setup();
    api.list().subscribe();
    http.expectOne((r) => r.url === '/api/admin/foods' && r.params.keys().length === 0).flush([]);

    api.list({ q: '  uc ga ', group: 'Protein', hidden: false }).subscribe();
    const req = http.expectOne((r) => r.url === '/api/admin/foods' && r.params.keys().length > 0);
    expect(req.request.params.get('q')).toBe('uc ga');
    expect(req.request.params.get('group')).toBe('Protein');
    expect(req.request.params.has('hidden')).toBe(false);
    req.flush([]);

    api.list({ q: '   ', group: null, hidden: true }).subscribe();
    const hidden = http.expectOne((r) => r.url === '/api/admin/foods' && r.params.has('hidden'));
    expect(hidden.request.params.keys()).toEqual(['hidden']);
    expect(hidden.request.params.get('hidden')).toBe('true');
    hidden.flush([]);
  });

  it('calls the contract routes for get, create, update, hide, unhide and delete', () => {
    const { api, http } = setup();
    const body = { name: 'Ức gà (cân sống)', group: 'Protein' as const, unit: 'Gram' as const, kcal: 120, carb: 0, fat: 2.6, protein: 22.5 };

    api.get('f1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/foods/f1' });
    api.create(body).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/foods' }).request.body).toEqual(body);
    api.update('f1', { ...body, version: 'AAAAAAAAB9E=' }).subscribe();
    expect(http.expectOne({ method: 'PUT', url: '/api/admin/foods/f1' }).request.body).toEqual({ ...body, version: 'AAAAAAAAB9E=' });
    api.hide('f1').subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/foods/f1/hide' }).request.body).toEqual({});
    api.unhide('f1').subscribe();
    http.expectOne({ method: 'POST', url: '/api/admin/foods/f1/unhide' });
    api.remove('f1').subscribe();
    http.expectOne({ method: 'DELETE', url: '/api/admin/foods/f1' });
  });
});

// @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @BR-f04-thu-vien-thuc-pham-005: nhãn nhóm, đơn vị, cơ sở số liệu
describe('food labels', () => {
  it('names the 6 groups and 5 units in Vietnamese', () => {
    expect(['Protein', 'Carb', 'Fat', 'Fruit', 'Vegetable', 'Other'].map(groupLabel))
      .toEqual(['Đạm', 'Tinh bột', 'Chất béo', 'Trái cây', 'Rau', 'Khác']);
    expect(['Gram', 'Piece', 'Scoop', 'Spoon', 'Teaspoon'].map(unitLabel)).toEqual(['gram', 'quả', 'scoop', 'muỗng', 'thìa']);
  });

  it('reads nutrition per 100g for gram foods and per 1 unit otherwise', () => {
    expect(['Gram', 'Piece', 'Scoop', 'Spoon', 'Teaspoon'].map(basisLabel)).toEqual(['100g', '1 quả', '1 scoop', '1 muỗng', '1 thìa']);
  });
});
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — build lỗi `Cannot find module './nutrition-format'`, `'./food.models'`, `'./foods.api'`.

- [ ] **Step 3: Viết models, API, helper số liệu**

`frontend/projects/admin/src/app/foods/food.models.ts`:
```ts
/** 6 nhóm cố định (@BR-f04-thu-vien-thuc-pham-003) — tên enum của API. */
export type FoodGroup = 'Protein' | 'Carb' | 'Fat' | 'Fruit' | 'Vegetable' | 'Other';
/** 5 đơn vị cố định (@BR-f04-thu-vien-thuc-pham-004) — tên enum của API. */
export type FoodUnit = 'Gram' | 'Piece' | 'Scoop' | 'Spoon' | 'Teaspoon';

export const FOOD_GROUPS: readonly { value: FoodGroup; label: string }[] = [
  { value: 'Protein', label: 'Đạm' },
  { value: 'Carb', label: 'Tinh bột' },
  { value: 'Fat', label: 'Chất béo' },
  { value: 'Fruit', label: 'Trái cây' },
  { value: 'Vegetable', label: 'Rau' },
  { value: 'Other', label: 'Khác' },
];

export const FOOD_UNITS: readonly { value: FoodUnit; label: string }[] = [
  { value: 'Gram', label: 'gram' },
  { value: 'Piece', label: 'quả' },
  { value: 'Scoop', label: 'scoop' },
  { value: 'Spoon', label: 'muỗng' },
  { value: 'Teaspoon', label: 'thìa' },
];

export function groupLabel(group: string): string {
  return FOOD_GROUPS.find((g) => g.value === group)?.label ?? group;
}

export function unitLabel(unit: string): string {
  return FOOD_UNITS.find((u) => u.value === unit)?.label ?? unit;
}

/** @BR-f04-thu-vien-thuc-pham-005: gram → số liệu trong 100g; đơn vị khác → trong 1 đơn vị. */
export function basisLabel(unit: string): string {
  return unit === 'Gram' ? '100g' : `1 ${unitLabel(unit)}`;
}

/** GET /api/admin/foods — sắp theo tên; số liệu null = không tính macro (@BR-f04-thu-vien-thuc-pham-007). */
export interface FoodListItem {
  id: string;
  name: string;
  group: FoodGroup;
  unit: FoodUnit;
  kcal: number | null;
  carb: number | null;
  fat: number | null;
  protein: number | null;
  isHidden: boolean;
}

/** GET/POST/PUT /api/admin/foods/{id} (FoodDetailDto) — thêm `version` (@BR-f04-thu-vien-thuc-pham-014). */
export interface FoodDetail extends FoodListItem {
  version: string;
}

export interface FoodFilter {
  q?: string;
  group?: FoodGroup | null;
  /** true = chỉ thực phẩm đã ẩn (@BR-f04-thu-vien-thuc-pham-008). */
  hidden?: boolean;
}

/** Body POST /api/admin/foods; PUT thêm `version`. */
export interface SaveFoodBody {
  name: string;
  group: FoodGroup;
  unit: FoodUnit;
  kcal: number | null;
  carb: number | null;
  fat: number | null;
  protein: number | null;
  version?: string;
}
```

`frontend/projects/admin/src/app/foods/foods.api.ts`:
```ts
import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { FoodDetail, FoodFilter, FoodListItem, SaveFoodBody } from './food.models';

@Injectable({ providedIn: 'root' })
export class FoodsApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  private url(path = ''): string {
    return this.auth.apiUrl(`/api/admin/foods${path}`);
  }

  /** Tìm không dấu ở server (@BR-f04-thu-vien-thuc-pham-010); lọc kết hợp (@BR-f04-thu-vien-thuc-pham-011). */
  list(filter: FoodFilter = {}): Observable<FoodListItem[]> {
    let params = new HttpParams();
    const q = filter.q?.trim();
    if (q) params = params.set('q', q);
    if (filter.group) params = params.set('group', filter.group);
    if (filter.hidden) params = params.set('hidden', 'true');
    return this.http.get<FoodListItem[]>(this.url(), { params });
  }

  get(id: string): Observable<FoodDetail> {
    return this.http.get<FoodDetail>(this.url(`/${id}`));
  }

  create(body: SaveFoodBody): Observable<FoodDetail> {
    return this.http.post<FoodDetail>(this.url(), body);
  }

  update(id: string, body: SaveFoodBody): Observable<FoodDetail> {
    return this.http.put<FoodDetail>(this.url(`/${id}`), body);
  }

  hide(id: string): Observable<FoodDetail> {
    return this.http.post<FoodDetail>(this.url(`/${id}/hide`), {});
  }

  unhide(id: string): Observable<FoodDetail> {
    return this.http.post<FoodDetail>(this.url(`/${id}/unhide`), {});
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(this.url(`/${id}`));
  }
}
```

`frontend/projects/admin/src/app/foods/nutrition-format.ts`:
```ts
/** Lỗi định dạng ô số liệu phía FE; còn lại (đủ 4 / trống 4, ≥ 0, 2 chữ số) Domain kiểm lại (BR-006, 007). */
export type NutritionProblem = 'invalid' | 'negative' | 'precision';
export type NutritionInput = number | null | NutritionProblem;

const NUMBER = /^\d+(?:[.,](\d+))?$/;

/**
 * @BR-f04-thu-vien-thuc-pham-006: "2,6" / "2.6" → 2.6; trống → null; âm → 'negative'; > 2 chữ số thập phân → 'precision';
 * khác → 'invalid'. Không chặn giá trị tối đa.
 */
export function parseNutrition(text: string): NutritionInput {
  const t = text.trim();
  if (!t) return null;
  const negative = t.startsWith('-');
  const body = negative ? t.slice(1).trim() : t;
  const m = NUMBER.exec(body);
  if (!m) return 'invalid';
  if (negative) return 'negative';
  if (m[1] !== undefined && m[1].length > 2) return 'precision';
  return Number(body.replace(',', '.'));
}

/** Hiển thị trong bảng: 1 chữ số thập phân (làm tròn nửa lên), dấu phẩy; không tính macro → "—". */
export function formatNutrition(value: number | null): string {
  if (value === null) return '—';
  // Làm tròn theo số mũ thập phân để 2.65 → 2.7 (tránh 2.65 * 10 = 26.499…)
  const rounded = Number(`${Math.round(Number(`${value}e1`))}e-1`);
  return rounded.toFixed(1).replace('.', ',');
}

/** Đổ vào ô nhập khi sửa: giữ đúng số đã lưu (tối đa 2 chữ số), dấu phẩy; null → "". */
export function formatNutritionInput(value: number | null): string {
  return value === null ? '' : `${value}`.replace('.', ',');
}
```

- [ ] **Step 4: Chạy — kỳ vọng PASS (helper)**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: PASS — `nutrition-format` và `FoodsApi`/`food labels` xanh; spec F02/F03 cũ không đổi.

- [ ] **Step 5: Viết spec màn Thư viện thực phẩm và mục rail**

`frontend/projects/admin/src/app/foods/food-library.component.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { FoodLibraryComponent } from './food-library.component';
import { FoodDetail, FoodListItem } from './food.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const URL = '/api/admin/foods';

const ROWS: FoodListItem[] = [
  { id: 'f1', name: 'Chuối (bỏ vỏ)', group: 'Fruit', unit: 'Gram', kcal: 89, carb: 22.84, fat: 0.33, protein: 1.09, isHidden: false },
  { id: 'f2', name: 'Muối hồng', group: 'Other', unit: 'Gram', kcal: null, carb: null, fat: null, protein: null, isHidden: false },
  { id: 'f3', name: 'Trứng gà (quả lớn ~50g)', group: 'Protein', unit: 'Piece', kcal: 72, carb: 0.4, fat: 4.8, protein: 6.3, isHidden: false },
  { id: 'f4', name: 'Ức gà (cân sống)', group: 'Protein', unit: 'Gram', kcal: 120, carb: 0, fat: 2.6, protein: 22.5, isHidden: false },
];
const TOM: FoodListItem = { id: 'h1', name: 'Tôm', group: 'Protein', unit: 'Gram', kcal: 99, carb: 0.2, fat: 0.3, protein: 24, isHidden: true };

const detail = (row: FoodListItem, overrides: Partial<FoodDetail> = {}): FoodDetail => ({ ...row, version: 'AAAAAAAAB9E=', ...overrides });
const noParams = (r: { url: string; params: { keys(): string[] } }) => r.url === URL && r.params.keys().length === 0;

describe('FoodLibraryComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  function mount() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(FoodLibraryComponent);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    const chip = (label: string) =>
      [...el.querySelectorAll('button.chip')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement;
    const row = (name: string) =>
      [...el.querySelectorAll('tbody tr')].find((tr) => tr.querySelector('th .name')?.textContent?.trim() === name) as HTMLTableRowElement | undefined;
    const rowButton = (name: string, label: string) =>
      [...row(name)!.querySelectorAll('button')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement | undefined;
    const chips = () => [...el.querySelectorAll('[role=tablist] button')].map((b) => b.textContent?.trim());
    return { fixture, el, http: TestBed.inject(HttpTestingController), render, chip, row, rowButton, chips };
  }

  /** Danh sách mặc định (không lọc, không ẩn). */
  async function setup(rows: FoodListItem[] = ROWS) {
    const m = mount();
    m.http.expectOne(noParams).flush(rows);
    await m.render();
    return m;
  }

  // @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-005 @BR-f04-thu-vien-thuc-pham-007
  it('shows the title, group chips with counts, and the full table with basis and 1-decimal nutrition', async () => {
    const { el, chips, row } = await setup();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Thư viện thực phẩm');
    expect(el.querySelector('.summary')?.textContent?.trim()).toBe('4 thực phẩm.');
    expect(chips()).toEqual(['Tất cả (4)', 'Đạm (2)', 'Tinh bột (0)', 'Chất béo (0)', 'Trái cây (1)', 'Rau (0)', 'Khác (1)', 'Đã ẩn']);
    expect(el.querySelector('[role=tab][aria-selected=true]')?.textContent?.trim()).toBe('Tất cả (4)');
    expect(el.querySelector('label[for=q]')?.textContent?.trim()).toBe('Tìm thực phẩm');
    expect((el.querySelector('#q') as HTMLInputElement).placeholder).toBe('Tìm theo tên thực phẩm, gõ xong bấm Enter');
    expect(el.querySelector('a.create')?.textContent?.trim()).toBe('Thêm thực phẩm');
    expect(el.querySelector('a.create')?.getAttribute('href')).toBe('/thu-vien/thuc-pham/moi');

    expect([...el.querySelectorAll('thead th')].map((th) => th.textContent?.trim()))
      .toEqual(['Thực phẩm', 'Nhóm', 'Tính trên', 'kcal', 'Carb', 'Fat', 'Pro', 'Thao tác']);
    const cells = (name: string) => [...row(name)!.querySelectorAll('th, td')].slice(0, 7).map((c) => c.textContent?.trim());
    expect(cells('Chuối (bỏ vỏ)')).toEqual(['Chuối (bỏ vỏ)', 'Trái cây', '100g', '89,0', '22,8', '0,3', '1,1']);
    expect(cells('Muối hồng')).toEqual(['Muối hồng', 'Khác', '100g', '—', '—', '—', '—']);
    expect(cells('Trứng gà (quả lớn ~50g)')).toEqual(['Trứng gà (quả lớn ~50g)', 'Đạm', '1 quả', '72,0', '0,4', '4,8', '6,3']);
    expect(cells('Ức gà (cân sống)')).toEqual(['Ức gà (cân sống)', 'Đạm', '100g', '120,0', '0,0', '2,6', '22,5']);

    const actions = row('Ức gà (cân sống)')!.querySelector('.row-actions')!;
    expect([...actions.querySelectorAll('a, button')].map((a) => a.textContent?.trim())).toEqual(['Sửa', 'Ẩn', 'Xoá']);
    expect(actions.querySelector('a')?.getAttribute('href')).toBe('/thu-vien/thuc-pham/f4/sua');
    expect(el.querySelector('tbody dbx-status-badge')).toBeNull();
  });

  // @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011 @BR-f04-thu-vien-thuc-pham-008
  it('combines group and keyword on the server and lists hidden foods only under "Đã ẩn"', async () => {
    const { el, http, render, chip } = await setup();

    chip('Đạm (2)').click();
    http.expectOne((r) => r.url === URL && r.params.get('group') === 'Protein' && !r.params.has('hidden') && !r.params.has('q'))
      .flush([ROWS[2], ROWS[3]]);
    await render();
    expect(chip('Đạm (2)').getAttribute('aria-selected')).toBe('true');
    expect(chip('Đạm (2)').classList.contains('on')).toBe(true);

    const q = el.querySelector('#q') as HTMLInputElement;
    q.value = 'uc ga';
    q.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    http.expectOne((r) => r.url === URL && r.params.get('q') === 'uc ga' && r.params.get('group') === 'Protein').flush([ROWS[3]]);
    await render();
    expect(el.querySelectorAll('tbody tr')).toHaveLength(1);
    expect(el.querySelector('.summary')?.textContent?.trim()).toBe('4 thực phẩm. Đang hiện 1 thực phẩm.');

    q.dispatchEvent(new Event('change'));
    http.expectNone((r) => r.url === URL);

    chip('Đã ẩn').click();
    http.expectOne((r) => r.url === URL && r.params.get('hidden') === 'true' && !r.params.has('group') && r.params.get('q') === 'uc ga')
      .flush([]);
    await render();
    expect(el.querySelector('table')).toBeNull();
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Không tìm thấy thực phẩm phù hợp.');
  });

  // @BR-f04-thu-vien-thuc-pham-008
  it('hides a food: it leaves the default list and the counts', async () => {
    const { el, http, render, rowButton, chips, row } = await setup();

    rowButton('Ức gà (cân sống)', 'Ẩn')!.click();
    http.expectOne({ method: 'POST', url: `${URL}/f4/hide` }).flush(detail(ROWS[3], { isHidden: true }));
    await settle();
    http.expectOne(noParams).flush([ROWS[0], ROWS[1], ROWS[2]]);
    await render();

    expect(row('Ức gà (cân sống)')).toBeUndefined();
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Đã ẩn thực phẩm "Ức gà (cân sống)". Xem lại ở mục Đã ẩn.');
    expect(el.querySelector('.msg')?.classList.contains('ok')).toBe(true);
    expect(chips()[0]).toBe('Tất cả (3)');
    expect(chips()[1]).toBe('Đạm (1)');
  });

  // @BR-f04-thu-vien-thuc-pham-008
  it('shows hidden foods with an "Đã ẩn" label and brings one back with "Bỏ ẩn"', async () => {
    const { el, http, render, chip, row, rowButton, chips } = await setup();

    chip('Đã ẩn').click();
    http.expectOne((r) => r.url === URL && r.params.keys().length === 1 && r.params.get('hidden') === 'true').flush([TOM]);
    await render();
    expect(row('Tôm')!.querySelector('th dbx-status-badge')?.textContent?.trim()).toBe('Đã ẩn');
    expect(rowButton('Tôm', 'Bỏ ẩn')).toBeDefined();
    expect(rowButton('Tôm', 'Ẩn')).toBeUndefined();

    rowButton('Tôm', 'Bỏ ẩn')!.click();
    http.expectOne({ method: 'POST', url: `${URL}/h1/unhide` }).flush(detail(TOM, { isHidden: false }));
    await settle();
    http.expectOne((r) => r.url === URL && r.params.get('hidden') === 'true').flush([]);
    http.expectOne(noParams).flush([...ROWS, { ...TOM, isHidden: false }]);
    await render();

    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Đã bỏ ẩn thực phẩm "Tôm".');
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Chưa có thực phẩm nào đang ẩn.');
    expect(chips()[0]).toBe('Tất cả (5)');
  });

  // @BR-f04-thu-vien-thuc-pham-009
  it('deletes a food after confirmation', async () => {
    const { el, http, render, rowButton, row } = await setup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);

    rowButton('Muối hồng', 'Xoá')!.click();
    expect(confirm).toHaveBeenCalledWith('Xoá thực phẩm "Muối hồng" khỏi thư viện? Không hoàn tác được.');
    http.expectOne({ method: 'DELETE', url: `${URL}/f2` }).flush(null, { status: 204, statusText: 'No Content' });
    await settle();
    http.expectOne(noParams).flush([ROWS[0], ROWS[2], ROWS[3]]);
    await render();

    expect(row('Muối hồng')).toBeUndefined();
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Đã xoá thực phẩm "Muối hồng".');
    expect(el.querySelector('.msg')?.classList.contains('ok')).toBe(true);
  });

  // @BR-f04-thu-vien-thuc-pham-009: huỷ xác nhận → không gọi API; 409 food.in_use → câu của server (gợi ý ẩn)
  it('keeps the food when deletion is cancelled or refused because it is in use', async () => {
    const { el, http, render, rowButton } = await setup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);

    rowButton('Ức gà (cân sống)', 'Xoá')!.click();
    http.expectNone({ method: 'DELETE', url: `${URL}/f4` });

    confirm.mockReturnValue(true);
    rowButton('Ức gà (cân sống)', 'Xoá')!.click();
    http.expectOne({ method: 'DELETE', url: `${URL}/f4` })
      .flush({ code: 'food.in_use', title: 'Thực phẩm đang có trong thực đơn, chỉ ẩn được.' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Thực phẩm đang có trong thực đơn, chỉ ẩn được.');
    expect(el.querySelector('.msg')?.classList.contains('ok')).toBe(false);
    expect(el.querySelectorAll('tbody tr')).toHaveLength(4);
  });

  it('invites the coach to add the first food when the library is empty', async () => {
    const { el } = await setup([]);

    expect(el.querySelector('.summary')?.textContent?.trim()).toBe('0 thực phẩm.');
    expect(el.querySelector('table')).toBeNull();
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Chưa có thực phẩm nào trong thư viện. Bấm Thêm thực phẩm để thêm thực phẩm đầu tiên.');
  });

  it('shows an error line when the library cannot be loaded', async () => {
    const { el, http, render } = mount();
    http.expectOne(noParams).flush('boom', { status: 500, statusText: 'Server Error' });
    await render();

    expect(el.querySelector('[role=alert]')?.textContent?.trim()).toBe('Không tải được thư viện thực phẩm. Vui lòng tải lại trang.');
  });
});
```

`frontend/projects/admin/src/app/shell/admin-shell.component.spec.ts` — thay test `lists the library in the rail after the student items` và thêm 1 test cuối `describe`:
```ts
  it('lists the libraries in the rail after the student items, foods right under exercises', () => {
    const { el } = setup();

    const links = [...el.querySelectorAll('nav[aria-label="Admin"] a')].map((a) => [a.textContent?.trim(), a.getAttribute('href')]);
    expect(links).toEqual([
      ['Dashboard', '/dashboard'],
      ['Tạo hồ sơ học viên', '/hoc-vien/moi'],
      ['Thư viện bài tập', '/thu-vien/bai-tap'],
      ['Thư viện thực phẩm', '/thu-vien/thuc-pham'],
    ]);
  });
```
```ts
  it('marks only the food library current on the food list and the add form', async () => {
    const { fixture, el } = setup([
      { path: 'thu-vien/thuc-pham', component: BlankPage },
      { path: 'thu-vien/thuc-pham/moi', component: BlankPage },
    ]);
    const router = TestBed.inject(Router);
    const current = () => [...el.querySelectorAll('nav[aria-label="Admin"] a[aria-current="page"]')].map((a) => a.textContent?.trim());

    await router.navigateByUrl('/thu-vien/thuc-pham');
    await fixture.whenStable();
    expect(current()).toEqual(['Thư viện thực phẩm']);

    await router.navigateByUrl('/thu-vien/thuc-pham/moi');
    await fixture.whenStable();
    expect(current()).toEqual(['Thư viện thực phẩm']);
  });
```

- [ ] **Step 6: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — `Cannot find module './food-library.component'`; sau khi tạm bỏ file spec đó, `AdminShellComponent > lists the libraries in the rail…` fail (chỉ có 3 link) và `marks only the food library current…` fail (`[]`).

- [ ] **Step 7: Viết màn Thư viện thực phẩm, icon, rail, route**

`frontend/projects/shared/src/lib/ui/icons.ts` — thêm khoá cuối object `ICONS` (path nguyên văn icon "Dinh dưỡng" ở tab bar/rail của prototype `HvDinhDuong`; không có icon thực phẩm nào trong rail admin):
```ts
  bowl: '<path d="M12 21c-4.4 0-8-3.6-8-8h16c0 4.4-3.6 8-8 8z"></path><path d="M8 9c0-2 1-4 4-6M14 6c1-1 3-1 4 0"></path>',
```

`frontend/projects/admin/src/app/shell/admin-shell.component.ts` — trong `<nav aria-label="Admin">`, ngay sau link "Thư viện bài tập" (icon 18×18 stroke 2 như các mục rail admin của prototype):
```html
          <a routerLink="/thu-vien/thuc-pham" routerLinkActive ariaCurrentWhenActive="page">
            <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="bowlIcon"></svg>Thư viện thực phẩm</a>
```
và trong class, sau `dumbbellIcon`:
```ts
  protected readonly bowlIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.bowl);
```

`frontend/projects/admin/src/app/foods/food-library.component.ts`:
```ts
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { DomSanitizer } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { ICONS, StatusBadgeComponent } from '@coaching/shared';
import { firstValueFrom } from 'rxjs';
import { problemTitle } from '../exercises/exercises.api';
import { FOOD_GROUPS, FoodGroup, FoodListItem, basisLabel, groupLabel } from './food.models';
import { FoodsApi } from './foods.api';
import { formatNutrition } from './nutrition-format';

const ALL = 'all';
const HIDDEN = 'hidden';
type ChipId = typeof ALL | typeof HIDDEN | FoodGroup;
type Tone = 'ok' | 'warn';

/**
 * Thư viện thực phẩm — prototype chưa có màn này; khung AdThuVien như F03, bảng đầy đủ không aside (PO chọn 2026-11-30).
 * Chip "Đã ẩn" xem thực phẩm đã ẩn (@BR-f04-thu-vien-thuc-pham-008); tìm/lọc ở server (@BR-f04-thu-vien-thuc-pham-010, 011).
 */
@Component({
  selector: 'app-food-library',
  imports: [RouterLink, StatusBadgeComponent],
  template: `
    <header class="head">
      <div>
        <h1>Thư viện thực phẩm</h1>
        <p class="summary">{{ summary() }}</p>
      </div>
      <a class="create" routerLink="/thu-vien/thuc-pham/moi">
        <svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"
             stroke-linecap="round" [innerHTML]="plusIcon"></svg>Thêm thực phẩm</a>
    </header>

    <div class="search-row">
      <div class="search">
        <label for="q" class="sr-only">Tìm thực phẩm</label>
        <input id="q" type="search" placeholder="Tìm theo tên thực phẩm, gõ xong bấm Enter"
               (keydown.enter)="onSearch($any($event.target).value)" (change)="onSearch($any($event.target).value)" />
      </div>
    </div>

    <div role="tablist" aria-label="Nhóm thực phẩm" class="groups">
      @for (c of chips(); track c.id) {
        <button type="button" role="tab" class="chip" [class.on]="chip() === c.id" [attr.aria-selected]="chip() === c.id"
                (click)="pickChip(c.id)">{{ c.label }}</button>
      }
    </div>

    @if (message(); as m) {
      <p class="msg" [class.ok]="m.tone === 'ok'" role="status">{{ m.text }}</p>
    }

    <div class="table-wrap">
      @if (table(); as list) {
        @if (list.length > 0) {
          <table>
            <thead>
              <tr>
                <th scope="col">Thực phẩm</th>
                <th scope="col">Nhóm</th>
                <th scope="col">Tính trên</th>
                <th scope="col" class="num">kcal</th>
                <th scope="col" class="num">Carb</th>
                <th scope="col" class="num">Fat</th>
                <th scope="col" class="num">Pro</th>
                <th scope="col"><span class="sr-only">Thao tác</span></th>
              </tr>
            </thead>
            <tbody>
              @for (r of list; track r.id) {
                <tr>
                  <th scope="row">
                    <span class="name">{{ r.name }}</span>
                    @if (r.isHidden) {
                      <dbx-status-badge class="hidden-badge" tone="paused" [dense]="true">Đã ẩn</dbx-status-badge>
                    }
                  </th>
                  <td class="text">{{ r.groupText }}</td>
                  <td class="text">{{ r.basis }}</td>
                  <td class="num">{{ r.kcalText }}</td>
                  <td class="num">{{ r.carbText }}</td>
                  <td class="num">{{ r.fatText }}</td>
                  <td class="num">{{ r.proteinText }}</td>
                  <td>
                    <div class="row-actions">
                      <a class="row-btn" [routerLink]="['/thu-vien/thuc-pham', r.id, 'sua']">Sửa</a>
                      <button type="button" class="row-btn" [disabled]="busy()" (click)="toggleHidden(r)">{{ r.isHidden ? 'Bỏ ẩn' : 'Ẩn' }}</button>
                      <button type="button" class="danger" [disabled]="busy()" (click)="remove(r)">Xoá</button>
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p class="empty">{{ emptyText() }}</p>
        }
      } @else if (failed()) {
        <p class="empty" role="alert">Không tải được thư viện thực phẩm. Vui lòng tải lại trang.</p>
      }
    </div>
  `,
  styles: `
    /* Khung AdThuVien (giá trị nguyên văn như exercise-library.component.ts F03) */
    :host { display: flex; flex-direction: column; gap: 22px; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 44px) 48px; }
    .head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 16px; align-items: flex-end; }
    h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 46px; line-height: 1.05; }
    .summary { margin: 6px 0 0; font-size: 14px; color: var(--ink2); }
    .create { height: 50px; padding: 0 26px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary);
      font-family: var(--font-head); font-weight: 700; font-size: 20px; cursor: pointer; display: inline-flex; align-items: center; gap: 8px;
      text-decoration: none; box-sizing: border-box; }
    .create:hover { color: var(--onPrimary); }
    .search-row { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
    .search { flex: 1 1 280px; }
    .sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
    #q { box-sizing: border-box; width: 100%; height: 48px; border-radius: 14px; border: 1px solid var(--field); background: var(--surface);
      color: var(--ink); padding: 0 14px; font: inherit; font-size: 15px; }
    .groups { display: flex; flex-wrap: wrap; gap: 8px; }
    .chip { height: 40px; padding: 0 16px; border-radius: 999px; font: inherit; font-size: 14px; cursor: pointer;
      background: var(--surface); color: var(--ink); border: 1px solid var(--field); }
    .chip.on { background: var(--primary); color: var(--onPrimary); border: 0; font-weight: 600; }
    .msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
    .msg.ok { background: var(--okBg); color: var(--okInk); }
    .table-wrap { min-width: 0; overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; background: var(--tableBg); }
    table { width: 100%; min-width: 760px; border-collapse: collapse; font-size: 14px; }
    thead th { padding: 12px 14px; font-weight: 500; font-size: 13px; color: var(--muted); text-align: left; border-bottom: 1px solid var(--line); }
    tbody th, tbody td { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); }
    tbody th { text-align: left; font-weight: 600; color: var(--ink); }
    tbody tr:hover { background: var(--rowHover); }
    .hidden-badge { display: inline-block; margin-left: 8px; vertical-align: middle; }
    td.text { color: var(--ink2); white-space: nowrap; }
    /* Số liệu: Barlow Condensed tabular-nums, căn phải như cột cuối bảng AdThuVien */
    th.num { text-align: right; }
    td.num { text-align: right; color: var(--ink2); white-space: nowrap; font-family: var(--font-head); font-weight: 600; font-size: 16px;
      font-variant-numeric: tabular-nums; }
    .row-actions { display: flex; justify-content: flex-end; align-items: center; gap: 6px; }
    .row-btn { box-sizing: border-box; display: inline-flex; align-items: center; height: 36px; padding: 0 14px; border-radius: 999px;
      border: 1px solid var(--field); background: var(--surface); color: var(--ink); font: inherit; font-weight: 600; font-size: 14px;
      cursor: pointer; text-decoration: none; white-space: nowrap; }
    .row-btn:hover { color: var(--ink); }
    .danger { height: 36px; padding: 0 8px; border: 0; background: transparent; color: var(--alert); font: inherit; font-weight: 600;
      font-size: 14px; text-decoration: underline; cursor: pointer; }
    .row-btn:disabled, .danger:disabled { opacity: .6; cursor: default; }
    .empty { margin: 0; padding: 32px; text-align: center; color: var(--muted); }
    @media (max-width: 879.98px) {
      h1 { font-size: 38px; }
      /* 390px: bảng cuộn ngang trong khung, cột tên dính trái (tech-design §7) */
      thead th:first-child, tbody th { position: sticky; left: 0; z-index: 1; background: var(--tableBg); box-shadow: inset -1px 0 0 var(--line); }
      tbody tr:hover th { background: var(--rowHover); }
      tbody th { min-width: 150px; }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FoodLibraryComponent implements OnInit {
  private readonly api = inject(FoodsApi);
  private readonly sanitizer = inject(DomSanitizer);
  /** Chống trả lời đến trễ khi coach bấm chip/tìm liên tiếp. */
  private listSeq = 0;

  protected readonly plusIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.plus);

  /** Thực phẩm không ẩn, không lọc — để đếm theo nhóm và dòng tóm tắt. */
  protected readonly all = signal<FoodListItem[]>([]);
  protected readonly rows = signal<FoodListItem[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly chip = signal<ChipId>(ALL);
  protected readonly query = signal('');
  protected readonly message = signal<{ tone: Tone; text: string } | null>(null);
  protected readonly busy = signal(false);

  protected readonly filtered = computed(() => this.chip() !== ALL || this.query() !== '');

  protected readonly chips = computed(() => {
    const all = this.all();
    return [
      { id: ALL as ChipId, label: `Tất cả (${all.length})` },
      ...FOOD_GROUPS.map((g) => ({ id: g.value as ChipId, label: `${g.label} (${all.filter((x) => x.group === g.value).length})` })),
      { id: HIDDEN as ChipId, label: 'Đã ẩn' },
    ];
  });

  /** @BR-f04-thu-vien-thuc-pham-005 @BR-f04-thu-vien-thuc-pham-007: "100g"/"1 quả"; số 1 chữ số thập phân; không tính macro "—". */
  protected readonly table = computed(() => this.rows()?.map((r) => ({
    ...r,
    groupText: groupLabel(r.group),
    basis: basisLabel(r.unit),
    kcalText: formatNutrition(r.kcal),
    carbText: formatNutrition(r.carb),
    fatText: formatNutrition(r.fat),
    proteinText: formatNutrition(r.protein),
  })) ?? null);

  protected readonly summary = computed(() => {
    let text = `${this.all().length} thực phẩm.`;
    const rows = this.rows();
    if (this.filtered() && rows) text += ` Đang hiện ${rows.length} thực phẩm.`;
    return text;
  });

  protected readonly emptyText = computed(() => {
    if (this.chip() === HIDDEN && !this.query()) return 'Chưa có thực phẩm nào đang ẩn.';
    return this.filtered()
      ? 'Không tìm thấy thực phẩm phù hợp.'
      : 'Chưa có thực phẩm nào trong thư viện. Bấm Thêm thực phẩm để thêm thực phẩm đầu tiên.';
  });

  async ngOnInit(): Promise<void> {
    await this.reload();
  }

  protected pickChip(id: ChipId): void {
    this.chip.set(id);
    void this.reload();
  }

  protected onSearch(value: string): void {
    const q = value.trim();
    if (q === this.query()) return; // Enter rồi rời ô cùng từ khoá: không tìm lại
    this.query.set(q);
    void this.reload();
  }

  // @BR-f04-thu-vien-thuc-pham-008: ẩn / bỏ ẩn rồi tải lại danh sách đang xem và số đếm
  protected async toggleHidden(r: FoodListItem): Promise<void> {
    this.busy.set(true);
    this.message.set(null);
    try {
      const updated = await firstValueFrom(r.isHidden ? this.api.unhide(r.id) : this.api.hide(r.id));
      this.message.set({
        tone: 'ok',
        text: updated.isHidden
          ? `Đã ẩn thực phẩm "${updated.name}". Xem lại ở mục Đã ẩn.`
          : `Đã bỏ ẩn thực phẩm "${updated.name}".`,
      });
      await this.refresh();
    } catch (error) {
      this.message.set({ tone: 'warn', text: problemTitle(error, 'Không lưu được. Vui lòng thử lại.') });
    } finally {
      this.busy.set(false);
    }
  }

  // @BR-f04-thu-vien-thuc-pham-009: hỏi xác nhận; 409 food.in_use → câu của server (gợi ý ẩn)
  protected async remove(r: FoodListItem): Promise<void> {
    if (!window.confirm(`Xoá thực phẩm "${r.name}" khỏi thư viện? Không hoàn tác được.`)) return;
    this.busy.set(true);
    this.message.set(null);
    try {
      await firstValueFrom(this.api.remove(r.id));
      this.message.set({ tone: 'ok', text: `Đã xoá thực phẩm "${r.name}".` });
      await this.refresh();
    } catch (error) {
      this.message.set({ tone: 'warn', text: problemTitle(error, 'Không xoá được thực phẩm. Vui lòng thử lại.') });
    } finally {
      this.busy.set(false);
    }
  }

  /** Tải lại danh sách đang xem; khi đang lọc thì tải thêm danh sách mặc định để đếm. */
  private async refresh(): Promise<void> {
    await Promise.all([this.reload(), this.filtered() ? this.reloadCounts() : Promise.resolve()]);
  }

  private async reloadCounts(): Promise<void> {
    try {
      this.all.set(await firstValueFrom(this.api.list()));
    } catch {
      /* giữ số đếm cũ */
    }
  }

  private async reload(): Promise<void> {
    const seq = ++this.listSeq;
    const chip = this.chip();
    let rows: FoodListItem[];
    try {
      rows = await firstValueFrom(this.api.list({
        q: this.query(),
        group: chip === ALL || chip === HIDDEN ? null : chip,
        hidden: chip === HIDDEN,
      }));
    } catch {
      if (seq === this.listSeq) {
        this.rows.set(null);
        this.failed.set(true);
      }
      return;
    }
    if (seq !== this.listSeq) return;
    this.failed.set(false);
    this.rows.set(rows);
    if (!this.filtered()) this.all.set(rows);
  }
}
```

`frontend/projects/admin/src/app/app.routes.ts` — thêm sau route `thu-vien/bai-tap/:id/sua`:
```ts
      // F04: route tiếng Việt theo @ADR-f02-ho-so-hoc-vien-008
      {
        path: 'thu-vien/thuc-pham',
        loadComponent: () => import('./foods/food-library.component').then((m) => m.FoodLibraryComponent),
        title: 'Thư viện thực phẩm — Khu vực coach',
      },
```

- [ ] **Step 8: Chạy — kỳ vọng PASS**

Run: `cd frontend && npm run test:ci`
Expected: PASS — `FoodLibraryComponent` 8 test, `nutrition-format`/`FoodsApi`/`food labels` xanh, `AdminShellComponent` 5 test; spec F02/F03, shared, client không đổi; không test nào failed.
Run: `cd frontend && npx ng build admin`
Expected: build thành công, có lazy chunk `food-library-component`.

Kiểm tay (compose chạy Task 1–5 → thư viện coach có sẵn 95 thực phẩm nạp lúc khởi động): `docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait`, mở `http://localhost:4200/thu-vien/thuc-pham` ở **390px** và **1280px**, đặt cạnh `docs/duobexiuuu-coaching-design.html#AdThuVien` (khung) và màn Thư viện bài tập của F03 cùng độ rộng:
- Rail: mục "Thư viện thực phẩm" (icon bát 18px) ngay dưới "Thư viện bài tập"; active nền `rgba(255,92,157,.16)` + vạch trái `#FF5C9D`, `aria-current="page"`; ở `/thu-vien/thuc-pham` chỉ mục này active.
- 1280px: H1 46px Barlow 800 "Thư viện thực phẩm", dòng "95 thực phẩm." 14px `--ink2`; nút "Thêm thực phẩm" 50px góc phải; ô tìm 48px radius 14; chip 40px "Tất cả (95)", "Đạm (…)", "Tinh bột (…)", "Chất béo (…)", "Trái cây (…)", "Rau (…)", "Khác (…)", "Đã ẩn"; bảng full width không aside, header 13px `--muted`; cột kcal/Carb/Fat/Pro căn phải, Barlow tabular-nums (các dấu phẩy thẳng hàng), 3 món không tính macro hiện "—"; dầu ô-liu/dầu dừa "Tính trên" = "1 muỗng"; nút "Sửa"/"Ẩn" 36px viền `--field`, "Xoá" chữ `--alert` gạch chân; hover dòng `--rowHover`.
- 390px: H1 38px; nút "Thêm thực phẩm" xuống dưới tiêu đề; chip xuống nhiều dòng; bảng cuộn ngang trong khung radius 12, trang không cuộn ngang; khi cuộn bảng, cột "Thực phẩm" đứng yên bên trái (nền trắng, vạch phải `--line`), hover dòng phủ cả cột dính.
- Gõ "uc ga" + Enter → các món "Ức gà…"; chọn "Đạm" + "ca" → chỉ món Đạm có "ca" (dòng tóm tắt thêm "Đang hiện {k} thực phẩm."); "Ẩn" một món → biến khỏi danh sách, hộp xanh "Đã ẩn thực phẩm …", số "Tất cả" giảm 1; chip "Đã ẩn" thấy món đó với nhãn "Đã ẩn" + nút "Bỏ ẩn"; "Xoá" → hộp xác nhận, xoá xong hộp xanh "Đã xoá thực phẩm …".
- Tab qua chip/nút/link: viền focus 2px `--primary` offset 2px.

- [ ] **Step 9: Commit**
```bash
git add frontend/projects/admin/src/app/foods frontend/projects/admin/src/app/shell frontend/projects/admin/src/app/app.routes.ts frontend/projects/shared/src/lib/ui/icons.ts
git commit -F - <<'EOF'
feat(admin): food library screen with group chips, search, hidden view and full nutrition table

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
```

---

### Task 7: [UI] Thêm / Sửa thực phẩm

Màn hình (tech-design §3 "Thiết kế giao diện (UI)"): **Thêm / Sửa thực phẩm** `/thu-vien/thuc-pham/moi`, `/thu-vien/thuc-pham/:id/sua`. Prototype chưa có màn này (*Suy ra*, PO chọn 2026-11-30) — kiểu form `AdTaoHoSo` như `exercise-form.component.scss` của F03 (giá trị nguyên văn): main `padding: 28px clamp(16px, 3vw, 44px) 48px; gap: 22px`, đường dẫn 14px `--muted`, H1 Barlow 800 46px (`< 880px` 38px), form `max-width: 760px`, card `--surface` viền `--line` radius 12 padding `20px 22px` gap 14, h2 Barlow 700 26px, lưới `repeat(auto-fill, minmax(220px, 1fr))` gap `14px 16px`, nhãn 14px 600 line-height 1.35, ô 46px viền `--field` radius 14 (giá trị `FIELD` của prototype — tech-design ghi "ô 46 px, viền --field"), lỗi ô viền `--alert` + chữ 12px 600 `--alert`, gợi ý 13px `--muted`, nút chính 50px Barlow 700 20px `--primary`, nút phụ 50px viền `--field` 15px 600, hộp báo `--warnBg`/`--warn` 14px 600 radius 12 padding `10px 14px` + nút "Tải lại"/"Bỏ ẩn thực phẩm đó" 36px.

Ô theo tech-design: Tên thực phẩm * (maxlength 100), Nhóm * (chọn 6 nhóm), Đơn vị tính * (chọn 5 đơn vị); card "Dinh dưỡng trên {cơ sở}" (cơ sở đổi theo đơn vị đang chọn: "100g", "1 quả", "1 scoop", "1 muỗng", "1 thìa"; chưa chọn đơn vị → "Dinh dưỡng") với 4 ô kcal, Carb (g), Fat (g), Protein (g) nhận dấu phẩy hoặc chấm (`inputmode="decimal"`) + gợi ý "Để trống cả 4 ô nếu là gia vị không tính macro."; lưới 4 ô số dùng `minmax(140px, 1fr)` để đủ 4 cột ở 1280px và 2 cột ở 390px. Nút "Lưu thực phẩm" và "Huỷ". FE kiểm bắt buộc + định dạng số (âm, > 2 chữ số thập phân, không phải số) + "đủ 4 hoặc trống 4"; Domain kiểm lại (BR-001, 003–007) — lỗi 400 gắn vào đúng ô/khối theo `code`, chữ là `title` của server. Trùng với thực phẩm đang ẩn → `title` của server + " Thực phẩm đó đang ẩn." + nút "Bỏ ẩn thực phẩm đó" (bỏ ẩn rồi về thư viện). 409 phiên bản → "Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất." + "Tải lại". Lưu xong → `/thu-vien/thuc-pham` (không chọn sẵn — bảng không có aside). "Huỷ" → `/thu-vien/thuc-pham`.

**Files:**
- Create: `frontend/projects/admin/src/app/foods/food-form.component.ts`, `food-form.component.html`, `food-form.component.scss`, `food-form.component.spec.ts`
- Modify: `frontend/projects/admin/src/app/app.routes.ts`

**Interfaces:**
- Consumes: Task 6 — `FoodsApi` (`get`, `create`, `update`, `unhide`), `FOOD_GROUPS`, `FOOD_UNITS`, `basisLabel`, `FoodDetail`, `FoodGroup`, `FoodUnit`, `SaveFoodBody`, `parseNutrition`, `formatNutritionInput`, `NutritionProblem`; F03 `problemCode`, `problemTitle`. Task 2–4 — `POST /api/admin/foods` `{ name, group, unit, kcal, carb, fat, protein }` → `201 FoodDetailDto`; `PUT /api/admin/foods/{id}` (+ `version`) → `200`; `409 { code: "food.duplicate", title: "Đã có thực phẩm cùng tên.", hiddenFoodId?: "<guid>" }` (extension ở gốc ProblemDetails); `409 { code: "food.version_conflict", title: "Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất." }`; `400` với `code` `food.name_required|name_too_long|group_required|unit_required|nutrition_negative|nutrition_precision|nutrition_incomplete|version_required|request.invalid`; `GET /api/admin/foods/{id}` → `404 food.not_found`; `POST /api/admin/foods/{id}/unhide` → `200`.
- Produces: `FoodFormComponent` (inputs `mode: 'create' | 'edit'`, `id`), hằng `VERSION_CONFLICT`, `FIX_FIELDS`, `PARTIAL_NUTRITION`; route `thu-vien/thuc-pham/moi` (`data.mode = 'create'`), `thu-vien/thuc-pham/:id/sua` (`data.mode = 'edit'`); selector cho Task 8: H1 "Thêm thực phẩm"/"Sửa thực phẩm", nhãn "Tên thực phẩm", "Nhóm", "Đơn vị tính" (select theo nhãn), nút "Lưu thực phẩm"; sau lưu URL `/thu-vien/thuc-pham`.

- [ ] **Step 1: Viết spec form**

`frontend/projects/admin/src/app/foods/food-form.component.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it, vi } from 'vitest';
import { FIX_FIELDS, FoodFormComponent, PARTIAL_NUTRITION, VERSION_CONFLICT } from './food-form.component';
import { FoodDetail } from './food.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const URL = '/api/admin/foods';

function detail(overrides: Partial<FoodDetail> = {}): FoodDetail {
  return {
    id: 'f4', name: 'Ức gà (cân sống)', group: 'Protein', unit: 'Gram', kcal: 120, carb: 0, fat: 2.6, protein: 22.5,
    isHidden: false, version: 'AAAAAAAAB9E=', ...overrides,
  };
}

describe('FoodFormComponent', () => {
  function setup(mode: 'create' | 'edit', id?: string) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(FoodFormComponent);
    fixture.componentRef.setInput('mode', mode);
    if (id) fixture.componentRef.setInput('id', id);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    const fill = (selector: string, value: string) => {
      const c = el.querySelector(selector) as HTMLInputElement | HTMLSelectElement;
      c.value = value;
      c.dispatchEvent(new Event(c instanceof HTMLSelectElement ? 'change' : 'input'));
      fixture.detectChanges();
    };
    const value = (selector: string) => (el.querySelector(selector) as HTMLInputElement).value;
    const button = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
    const save = () => {
      el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
      fixture.detectChanges();
    };
    const fillValid = () => {
      fill('#food-name', 'Ức gà (cân sống)');
      fill('#food-group', 'Protein');
      fill('#food-unit', 'Gram');
    };
    return { fixture, el, http, render, fill, value, button, save, fillValid, navigate };
  }

  async function created() {
    const s = setup('create');
    await s.render();
    return s;
  }

  async function edited() {
    const s = setup('edit', 'f4');
    s.http.expectOne(`${URL}/f4`).flush(detail());
    await s.render();
    return s;
  }

  // @BR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @BR-f04-thu-vien-thuc-pham-005 @BR-f04-thu-vien-thuc-pham-006
  it('creates a food with its group, unit and nutrition typed with comma or dot, then returns to the library', async () => {
    const { el, http, render, fill, save, navigate } = await created();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Thêm thực phẩm');
    expect(el.querySelector('.crumbs a')?.getAttribute('href')).toBe('/thu-vien/thuc-pham');
    expect([...el.querySelectorAll('label')].map((l) => l.textContent?.replace(' *', '').trim()))
      .toEqual(['Tên thực phẩm', 'Nhóm', 'Đơn vị tính', 'kcal', 'Carb (g)', 'Fat (g)', 'Protein (g)']);
    expect([...el.querySelectorAll('#food-group option')].map((o) => o.textContent?.trim()))
      .toEqual(['Chọn…', 'Đạm', 'Tinh bột', 'Chất béo', 'Trái cây', 'Rau', 'Khác']);
    expect([...el.querySelectorAll('#food-unit option')].map((o) => o.textContent?.trim()))
      .toEqual(['Chọn…', 'gram', 'quả', 'scoop', 'muỗng', 'thìa']);
    expect(el.querySelector('#food-name')?.getAttribute('maxlength')).toBe('100');
    expect(el.querySelector('#sec-nutrition')?.textContent?.trim()).toBe('Dinh dưỡng');
    expect(el.querySelector('.hint')?.textContent?.trim()).toBe('Để trống cả 4 ô nếu là gia vị không tính macro.');

    // @BR-f04-thu-vien-thuc-pham-005: tiêu đề khối đổi theo đơn vị
    fill('#food-unit', 'Piece');
    expect(el.querySelector('#sec-nutrition')?.textContent?.trim()).toBe('Dinh dưỡng trên 1 quả');
    fill('#food-unit', 'Gram');
    expect(el.querySelector('#sec-nutrition')?.textContent?.trim()).toBe('Dinh dưỡng trên 100g');

    fill('#food-name', '  Ức gà (cân sống) ');
    fill('#food-group', 'Protein');
    fill('#food-kcal', '120');
    fill('#food-carb', '0');
    fill('#food-fat', '2,6');
    fill('#food-protein', '22.5');
    save();

    const req = http.expectOne({ method: 'POST', url: URL });
    expect(req.request.body).toEqual({
      name: 'Ức gà (cân sống)', group: 'Protein', unit: 'Gram', kcal: 120, carb: 0, fat: 2.6, protein: 22.5,
    });
    req.flush(detail({ id: 'new1' }), { status: 201, statusText: 'Created' });
    await render();

    expect(navigate).toHaveBeenCalledWith('/thu-vien/thuc-pham');
  });

  // @BR-f04-thu-vien-thuc-pham-007: trống cả 4 → không tính macro (null), khác với 0
  it('sends no nutrition when all four boxes are empty', async () => {
    const { http, fill, save } = await created();
    fill('#food-name', 'Muối hồng');
    fill('#food-group', 'Other');
    fill('#food-unit', 'Gram');
    save();

    expect(http.expectOne({ method: 'POST', url: URL }).request.body).toEqual({
      name: 'Muối hồng', group: 'Other', unit: 'Gram', kcal: null, carb: null, fat: null, protein: null,
    });
  });

  // @BR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @BR-f04-thu-vien-thuc-pham-006
  it('marks missing name, group, unit and unreadable, negative or too precise numbers without calling the API', async () => {
    const { el, http, fill, save } = await created();

    fill('#food-name', '   ');
    fill('#food-kcal', '120');
    fill('#food-carb', 'abc');
    fill('#food-fat', '-1');
    fill('#food-protein', '23,456');
    save();

    http.expectNone({ method: 'POST', url: URL });
    expect([...el.querySelectorAll('.field-err')].map((e) => e.textContent?.trim())).toEqual([
      'Nhập tên thực phẩm.', 'Chọn nhóm.', 'Chọn đơn vị tính.', 'Nhập một số, VD: 2,6.', 'Số liệu không được âm.', 'Tối đa 2 chữ số thập phân.',
    ]);
    expect(el.querySelector('#food-name')?.getAttribute('aria-invalid')).toBe('true');
    expect(el.querySelector('#food-fat')?.classList.contains('err')).toBe(true);
    expect(el.querySelector('#food-kcal')?.classList.contains('err')).toBe(false);
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe(FIX_FIELDS);

    fill('#food-fat', '2,6');
    expect(el.querySelector('#food-fat')?.classList.contains('err')).toBe(false);
  });

  // @BR-f04-thu-vien-thuc-pham-007: thiếu một phần số liệu → không lưu
  it('asks for all four numbers or none when only some are filled', async () => {
    const { el, http, fill, save, fillValid } = await created();
    fillValid();
    fill('#food-kcal', '120');
    fill('#food-carb', '0');
    fill('#food-fat', '2,6');
    save();

    http.expectNone({ method: 'POST', url: URL });
    expect(el.querySelector('.nutrition-err')?.textContent?.trim()).toBe(PARTIAL_NUTRITION);
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe(FIX_FIELDS);

    fill('#food-protein', '22,5');
    expect(el.querySelector('.nutrition-err')).toBeNull();
  });

  // @BR-f04-thu-vien-thuc-pham-006: lỗi 400 của API gắn vào đúng ô/khối theo code, chữ là title của server
  it('puts the server message under the field or the nutrition block named by the error code', async () => {
    const { el, http, render, save, fillValid } = await created();
    fillValid();
    save();
    http.expectOne({ method: 'POST', url: URL })
      .flush({ code: 'food.name_too_long', title: 'Tên dài quá.' }, { status: 400, statusText: 'Bad Request' });
    await render();
    expect(el.querySelector('#food-name')!.closest('.field')!.querySelector('.field-err')?.textContent?.trim()).toBe('Tên dài quá.');
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe(FIX_FIELDS);

    save();
    http.expectOne({ method: 'POST', url: URL })
      .flush({ code: 'food.nutrition_negative', title: 'Số âm.' }, { status: 400, statusText: 'Bad Request' });
    await render();
    expect(el.querySelector('.nutrition-err')?.textContent?.trim()).toBe('Số âm.');
  });

  // @BR-f04-thu-vien-thuc-pham-002: trùng thực phẩm đang ẩn → gợi ý bỏ ẩn thực phẩm đó
  it('offers to unhide the hidden duplicate and returns to the library after unhiding', async () => {
    const { el, http, render, save, fillValid, button, navigate } = await created();
    fillValid();
    save();
    http.expectOne({ method: 'POST', url: URL }).flush(
      { code: 'food.duplicate', title: 'Đã có thực phẩm cùng tên.', hiddenFoodId: 'h1' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('.msg')?.textContent).toContain('Đã có thực phẩm cùng tên. Thực phẩm đó đang ẩn.');
    button('Bỏ ẩn thực phẩm đó')!.click();
    http.expectOne({ method: 'POST', url: `${URL}/h1/unhide` }).flush(detail({ id: 'h1', name: 'Tôm' }));
    await render();

    expect(navigate).toHaveBeenCalledWith('/thu-vien/thuc-pham');
  });

  // @BR-f04-thu-vien-thuc-pham-002
  it('shows the duplicate message without an unhide action when the duplicate is visible', async () => {
    const { el, http, render, save, fillValid, button } = await created();
    fillValid();
    save();
    http.expectOne({ method: 'POST', url: URL }).flush(
      { code: 'food.duplicate', title: 'Đã có thực phẩm cùng tên.' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Đã có thực phẩm cùng tên.');
    expect(button('Bỏ ẩn thực phẩm đó')).toBeUndefined();
  });

  // @BR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-014: sửa số liệu, giữ tên, gửi kèm version
  it('loads the food into the form and saves it with its version', async () => {
    const { el, http, render, fill, value, save, navigate } = await edited();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Sửa thực phẩm');
    expect(value('#food-name')).toBe('Ức gà (cân sống)');
    expect(value('#food-group')).toBe('Protein');
    expect(value('#food-unit')).toBe('Gram');
    expect(value('#food-kcal')).toBe('120');
    expect(value('#food-carb')).toBe('0');
    expect(value('#food-fat')).toBe('2,6');
    expect(value('#food-protein')).toBe('22,5');
    expect(el.querySelector('#sec-nutrition')?.textContent?.trim()).toBe('Dinh dưỡng trên 100g');
    expect(el.querySelector('a.cancel')?.getAttribute('href')).toBe('/thu-vien/thuc-pham');

    fill('#food-protein', '23');
    save();
    const req = http.expectOne({ method: 'PUT', url: `${URL}/f4` });
    expect(req.request.body).toEqual({
      name: 'Ức gà (cân sống)', group: 'Protein', unit: 'Gram', kcal: 120, carb: 0, fat: 2.6, protein: 23, version: 'AAAAAAAAB9E=',
    });
    req.flush(detail({ protein: 23, version: 'AAAAAAAAB9I=' }));
    await render();

    expect(navigate).toHaveBeenCalledWith('/thu-vien/thuc-pham');
  });

  // @BR-f04-thu-vien-thuc-pham-014
  it('reports a version conflict and reloads the latest food on "Tải lại"', async () => {
    const { el, http, render, fill, value, save, button } = await edited();
    fill('#food-kcal', '125');
    save();
    http.expectOne({ method: 'PUT', url: `${URL}/f4` }).flush(
      { code: 'food.version_conflict', title: VERSION_CONFLICT }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('.msg')?.textContent).toContain('Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất.');
    button('Tải lại')!.click();
    http.expectOne(`${URL}/f4`).flush(detail({ kcal: 130, version: 'AAAAAAAAB9I=' }));
    await render();

    expect(value('#food-kcal')).toBe('130');
    expect(el.querySelector('.msg')).toBeNull();
  });

  // @BR-f04-thu-vien-thuc-pham-007
  it('leaves the four boxes empty for a food without nutrition', async () => {
    const s = setup('edit', 'f2');
    s.http.expectOne(`${URL}/f2`).flush(detail({ id: 'f2', name: 'Muối hồng', group: 'Other', kcal: null, carb: null, fat: null, protein: null }));
    await s.render();

    expect(['#food-kcal', '#food-carb', '#food-fat', '#food-protein'].map(s.value)).toEqual(['', '', '', '']);
  });

  it('shows a load error instead of the form when the food cannot be loaded', async () => {
    const { el, http, render } = setup('edit', 'zz');
    http.expectOne(`${URL}/zz`).flush({ code: 'food.not_found', title: 'Không tìm thấy thực phẩm.' }, { status: 404, statusText: 'Not Found' });
    await render();

    expect(el.querySelector('form')).toBeNull();
    expect(el.querySelector('.msg')?.textContent?.trim()).toBe('Không tải được thực phẩm. Vui lòng tải lại trang.');
  });
});
```

- [ ] **Step 2: Chạy — kỳ vọng FAIL**

Run: `cd frontend && npx ng test admin --watch=false`
Expected: FAIL — build lỗi `Cannot find module './food-form.component'`.

- [ ] **Step 3: Viết form + route**

`frontend/projects/admin/src/app/foods/food-form.component.ts`:
```ts
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { problemCode, problemTitle } from '../exercises/exercises.api';
import { FOOD_GROUPS, FOOD_UNITS, FoodDetail, FoodGroup, FoodUnit, SaveFoodBody, basisLabel } from './food.models';
import { FoodsApi } from './foods.api';
import { NutritionProblem, formatNutritionInput, parseNutrition } from './nutrition-format';

/** Câu 409 phiên bản nguyên văn tech-design (@BR-f04-thu-vien-thuc-pham-014). */
export const VERSION_CONFLICT = 'Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất.';
export const FIX_FIELDS = 'Có ô chưa đúng. Sửa các ô được đánh dấu đỏ.';
export const PARTIAL_NUTRITION = 'Nhập đủ cả 4 số liệu hoặc để trống cả 4.';

const NUTRIENTS = ['kcal', 'carb', 'fat', 'protein'] as const;
type Nutrient = (typeof NUTRIENTS)[number];
type FieldKey = 'name' | 'group' | 'unit' | Nutrient;
type Values = Record<FieldKey, string>;
type Errors = Partial<Record<FieldKey | 'nutrition', string>>;

const EMPTY: Values = { name: '', group: '', unit: '', kcal: '', carb: '', fat: '', protein: '' };

const NUMBER_ERROR: Record<NutritionProblem, string> = {
  invalid: 'Nhập một số, VD: 2,6.',
  negative: 'Số liệu không được âm.',
  precision: 'Tối đa 2 chữ số thập phân.',
};

/** Lỗi 400 của API → ô/khối hiển thị `title` (BR-001, 003–007). */
const FIELD_BY_CODE: Record<string, FieldKey | 'nutrition'> = {
  'food.name_required': 'name',
  'food.name_too_long': 'name',
  'food.group_required': 'group',
  'food.unit_required': 'unit',
  'food.nutrition_negative': 'nutrition',
  'food.nutrition_precision': 'nutrition',
  'food.nutrition_incomplete': 'nutrition',
  'food.nutrition_too_large': 'nutrition',
};

/**
 * Thêm thực phẩm (thu-vien/thuc-pham/moi) / Sửa thực phẩm (thu-vien/thuc-pham/:id/sua) — kiểu form AdTaoHoSo như F03
 * (prototype chưa có màn này). Số liệu nhập chữ "2,6"/"2.6", gửi API số; trống cả 4 → null (@BR-f04-thu-vien-thuc-pham-007).
 */
@Component({
  selector: 'app-food-form',
  imports: [RouterLink],
  templateUrl: './food-form.component.html',
  styleUrl: './food-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FoodFormComponent implements OnInit {
  /** Route data: 'create' | 'edit'. */
  readonly mode = input<'create' | 'edit'>('create');
  /** Route param `:id` (chế độ sửa). */
  readonly id = input<string>();

  private readonly api = inject(FoodsApi);
  private readonly router = inject(Router);

  protected readonly groups = FOOD_GROUPS;
  protected readonly units = FOOD_UNITS;
  protected readonly values = signal<Values>({ ...EMPTY });
  protected readonly errors = signal<Errors>({});
  protected readonly loaded = signal<FoodDetail | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly saving = signal(false);
  protected readonly message = signal<string | null>(null);
  protected readonly conflict = signal(false);
  protected readonly hiddenDuplicateId = signal<string | null>(null);
  protected readonly versionConflict = VERSION_CONFLICT;

  protected readonly isEdit = computed(() => this.mode() === 'edit');
  protected readonly title = computed(() => (this.isEdit() ? 'Sửa thực phẩm' : 'Thêm thực phẩm'));
  /** @BR-f04-thu-vien-thuc-pham-005: số liệu trên 100g (gram) hoặc trên 1 đơn vị. */
  protected readonly nutritionTitle = computed(() => {
    const unit = this.values().unit;
    return unit ? `Dinh dưỡng trên ${basisLabel(unit)}` : 'Dinh dưỡng';
  });

  async ngOnInit(): Promise<void> {
    if (!this.isEdit()) return;
    try {
      this.fill(await firstValueFrom(this.api.get(this.id()!)));
    } catch {
      this.loadFailed.set(true);
    }
  }

  protected setValue(key: FieldKey, value: string): void {
    this.values.set({ ...this.values(), [key]: value });
    const errors = this.errors();
    const isNutrient = (NUTRIENTS as readonly string[]).includes(key);
    if (errors[key] || (isNutrient && errors.nutrition)) {
      const rest = { ...errors };
      delete rest[key];
      if (isNutrient) delete rest.nutrition;
      this.errors.set(rest);
    }
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving() || (this.isEdit() && !this.loaded())) return;
    const body = this.toBody();
    if (!body) return;
    this.saving.set(true);
    this.message.set(null);
    this.conflict.set(false);
    this.hiddenDuplicateId.set(null);
    try {
      const current = this.loaded();
      await firstValueFrom(current
        ? this.api.update(current.id, { ...body, version: current.version })
        : this.api.create(body));
      await this.router.navigateByUrl('/thu-vien/thuc-pham');
    } catch (error) {
      this.showError(error);
    } finally {
      this.saving.set(false);
    }
  }

  // @BR-f04-thu-vien-thuc-pham-002: trùng thực phẩm đang ẩn → bỏ ẩn thực phẩm đó rồi về thư viện
  protected async unhideDuplicate(): Promise<void> {
    const id = this.hiddenDuplicateId();
    if (!id || this.saving()) return;
    this.saving.set(true);
    try {
      await firstValueFrom(this.api.unhide(id));
      await this.router.navigateByUrl('/thu-vien/thuc-pham');
    } catch (error) {
      this.hiddenDuplicateId.set(null);
      this.message.set(problemTitle(error, 'Không bỏ ẩn được thực phẩm. Vui lòng thử lại.'));
    } finally {
      this.saving.set(false);
    }
  }

  // @BR-f04-thu-vien-thuc-pham-014: tải bản mới nhất (bỏ phần đang sửa)
  protected async reload(): Promise<void> {
    try {
      this.fill(await firstValueFrom(this.api.get(this.id()!)));
      this.conflict.set(false);
      this.message.set(null);
    } catch {
      this.message.set('Không tải được thực phẩm. Vui lòng thử lại.');
    }
  }

  private fill(d: FoodDetail): void {
    this.loaded.set(d);
    this.values.set({
      name: d.name,
      group: d.group,
      unit: d.unit,
      kcal: formatNutritionInput(d.kcal),
      carb: formatNutritionInput(d.carb),
      fat: formatNutritionInput(d.fat),
      protein: formatNutritionInput(d.protein),
    });
    this.errors.set({});
  }

  /** FE kiểm bắt buộc, định dạng số và "đủ 4 hoặc trống 4"; Domain kiểm lại (BR-001, 003–007). */
  private toBody(): SaveFoodBody | null {
    const v = this.values();
    const errors: Errors = {};
    const name = v.name.trim();
    if (!name) errors.name = 'Nhập tên thực phẩm.';
    if (!v.group) errors.group = 'Chọn nhóm.';
    if (!v.unit) errors.unit = 'Chọn đơn vị tính.';
    const numbers: Partial<Record<Nutrient, number | null>> = {};
    for (const key of NUTRIENTS) {
      const parsed = parseNutrition(v[key]);
      if (typeof parsed === 'string') errors[key] = NUMBER_ERROR[parsed];
      else numbers[key] = parsed;
    }
    if (NUTRIENTS.every((k) => k in numbers)) {
      const filled = NUTRIENTS.filter((k) => numbers[k] !== null).length;
      if (filled > 0 && filled < NUTRIENTS.length) errors.nutrition = PARTIAL_NUTRITION;
    }
    this.errors.set(errors);
    if (Object.keys(errors).length > 0) {
      this.message.set(FIX_FIELDS);
      this.hiddenDuplicateId.set(null);
      this.conflict.set(false);
      return null;
    }
    return {
      name,
      group: v.group as FoodGroup,
      unit: v.unit as FoodUnit,
      kcal: numbers.kcal ?? null,
      carb: numbers.carb ?? null,
      fat: numbers.fat ?? null,
      protein: numbers.protein ?? null,
    };
  }

  private showError(error: unknown): void {
    const code = problemCode(error);
    if (code === 'food.version_conflict') {
      this.conflict.set(true);
      return;
    }
    const title = problemTitle(error, 'Không lưu được thực phẩm. Vui lòng thử lại.');
    if (code === 'food.duplicate') {
      const hidden = (error as { error?: { hiddenFoodId?: unknown } }).error?.hiddenFoodId;
      this.hiddenDuplicateId.set(typeof hidden === 'string' ? hidden : null);
      this.message.set(typeof hidden === 'string' ? `${title} Thực phẩm đó đang ẩn.` : title);
      return;
    }
    const field = code ? FIELD_BY_CODE[code] : undefined;
    if (field) {
      this.errors.set({ ...this.errors(), [field]: title });
      this.message.set(FIX_FIELDS);
      return;
    }
    this.message.set(title);
  }
}
```

`frontend/projects/admin/src/app/foods/food-form.component.html`:
```html
<nav aria-label="Đường dẫn" class="crumbs">
  <a routerLink="/thu-vien/thuc-pham">Thư viện thực phẩm</a><span aria-hidden="true">/</span>
  <span class="here">{{ title() }}</span>
</nav>
<h1>{{ title() }}</h1>

@if (loadFailed()) {
  <p class="msg" role="status">Không tải được thực phẩm. Vui lòng tải lại trang.</p>
} @else {
  <form novalidate (submit)="submit($event)">
    <p class="intro">Mục có dấu <span class="star">*</span> là bắt buộc. Mỗi thực phẩm là duy nhất theo tên.</p>

    <section class="card" aria-labelledby="sec-info">
      <h2 id="sec-info">Thông tin thực phẩm</h2>
      <div class="grid">
        <div class="field wide">
          <label for="food-name">Tên thực phẩm<span aria-hidden="true" class="req"> *</span></label>
          <input class="ctl" id="food-name" type="text" maxlength="100" placeholder="VD: Ức gà (cân sống)" [value]="values().name"
                 [class.err]="!!errors().name" [attr.aria-invalid]="!!errors().name"
                 (input)="setValue('name', $any($event.target).value)" />
          @if (errors().name; as e) {
            <span class="field-err">{{ e }}</span>
          }
        </div>

        <div class="field">
          <label for="food-group">Nhóm<span aria-hidden="true" class="req"> *</span></label>
          <select class="ctl" id="food-group" [class.err]="!!errors().group" [attr.aria-invalid]="!!errors().group"
                  (change)="setValue('group', $any($event.target).value)">
            <option value="">Chọn…</option>
            @for (g of groups; track g.value) {
              <option [value]="g.value" [selected]="values().group === g.value">{{ g.label }}</option>
            }
          </select>
          @if (errors().group; as e) {
            <span class="field-err">{{ e }}</span>
          }
        </div>

        <div class="field">
          <label for="food-unit">Đơn vị tính<span aria-hidden="true" class="req"> *</span></label>
          <select class="ctl" id="food-unit" [class.err]="!!errors().unit" [attr.aria-invalid]="!!errors().unit"
                  (change)="setValue('unit', $any($event.target).value)">
            <option value="">Chọn…</option>
            @for (u of units; track u.value) {
              <option [value]="u.value" [selected]="values().unit === u.value">{{ u.label }}</option>
            }
          </select>
          @if (errors().unit; as e) {
            <span class="field-err">{{ e }}</span>
          }
        </div>
      </div>
    </section>

    <section class="card" aria-labelledby="sec-nutrition">
      <h2 id="sec-nutrition">{{ nutritionTitle() }}</h2>
      <p class="hint">Để trống cả 4 ô nếu là gia vị không tính macro.</p>
      <div class="grid nums">
        <div class="field">
          <label for="food-kcal">kcal</label>
          <input class="ctl" id="food-kcal" type="text" inputmode="decimal" placeholder="VD: 120" [value]="values().kcal"
                 [class.err]="!!errors().kcal" [attr.aria-invalid]="!!errors().kcal"
                 (input)="setValue('kcal', $any($event.target).value)" />
          @if (errors().kcal; as e) {
            <span class="field-err">{{ e }}</span>
          }
        </div>
        <div class="field">
          <label for="food-carb">Carb (g)</label>
          <input class="ctl" id="food-carb" type="text" inputmode="decimal" placeholder="VD: 0" [value]="values().carb"
                 [class.err]="!!errors().carb" [attr.aria-invalid]="!!errors().carb"
                 (input)="setValue('carb', $any($event.target).value)" />
          @if (errors().carb; as e) {
            <span class="field-err">{{ e }}</span>
          }
        </div>
        <div class="field">
          <label for="food-fat">Fat (g)</label>
          <input class="ctl" id="food-fat" type="text" inputmode="decimal" placeholder="VD: 2,6" [value]="values().fat"
                 [class.err]="!!errors().fat" [attr.aria-invalid]="!!errors().fat"
                 (input)="setValue('fat', $any($event.target).value)" />
          @if (errors().fat; as e) {
            <span class="field-err">{{ e }}</span>
          }
        </div>
        <div class="field">
          <label for="food-protein">Protein (g)</label>
          <input class="ctl" id="food-protein" type="text" inputmode="decimal" placeholder="VD: 22,5" [value]="values().protein"
                 [class.err]="!!errors().protein" [attr.aria-invalid]="!!errors().protein"
                 (input)="setValue('protein', $any($event.target).value)" />
          @if (errors().protein; as e) {
            <span class="field-err">{{ e }}</span>
          }
        </div>
      </div>
      @if (errors().nutrition; as e) {
        <span class="field-err nutrition-err" role="alert">{{ e }}</span>
      }
    </section>

    @if (conflict()) {
      <p class="msg" role="status">{{ versionConflict }}<button type="button" class="reload" (click)="reload()">Tải lại</button></p>
    } @else if (message(); as m) {
      <p class="msg" role="status">{{ m }}@if (hiddenDuplicateId()) {<button type="button" class="reload" [disabled]="saving()" (click)="unhideDuplicate()">Bỏ ẩn thực phẩm đó</button>}</p>
    }

    <div class="actions">
      <button type="submit" class="primary" [disabled]="saving()">Lưu thực phẩm</button>
      <a class="cancel" routerLink="/thu-vien/thuc-pham">Huỷ</a>
    </div>
  </form>
}
```

`frontend/projects/admin/src/app/foods/food-form.component.scss`:
```scss
// Kiểu form AdTaoHoSo (giá trị nguyên văn như exercise-form.component.scss F03); prototype chưa có màn Thêm/Sửa thực phẩm
:host { display: flex; flex-direction: column; gap: 22px; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 44px) 48px; }
.crumbs { font-size: 14px; color: var(--muted); display: flex; gap: 8px; }
.crumbs a { color: var(--muted); }
.crumbs .here { color: var(--ink); }
h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 46px; line-height: 1.05; }
form { max-width: 760px; min-width: 0; display: flex; flex-direction: column; gap: 16px; }
.intro { margin: 0; font-size: 14px; color: var(--muted); }
.star { color: var(--primary); font-weight: 700; }
.card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 20px 22px; display: flex; flex-direction: column; gap: 14px; }
.card h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 26px; line-height: 1.1; }
.hint { margin: -6px 0 0; font-size: 13px; color: var(--muted); }
.grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); gap: 14px 16px; }
// 4 ô số liệu: 4 cột ở form 760px, 2 cột ở 390px (suy ra)
.grid.nums { grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); }
.field { display: flex; flex-direction: column; gap: 6px; min-width: 0; }
.field.wide { grid-column: 1 / -1; }
label { font-size: 14px; font-weight: 600; line-height: 1.35; }
.req { color: var(--primary); }
.ctl { box-sizing: border-box; width: 100%; border-radius: 14px; background: var(--surface); color: var(--ink); font: inherit; font-size: 15px; border: 1px solid var(--field); }
.ctl.err { border-color: var(--alert); }
input.ctl, select.ctl { height: 46px; padding: 0 12px; }
input.ctl { padding: 0 14px; }
.field-err { font-size: 12px; color: var(--alert); font-weight: 600; }
.reload { height: 36px; padding: 0 14px; margin-left: 8px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
  color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
.msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
.actions { display: flex; flex-wrap: wrap; gap: 10px; }
.primary, .cancel { box-sizing: border-box; height: 50px; border-radius: 999px; cursor: pointer; }
.primary:disabled { opacity: .6; cursor: default; }
.primary { padding: 0 26px; border: 0; background: var(--primary); color: var(--onPrimary); font-family: var(--font-head); font-weight: 700; font-size: 20px; }
.cancel { display: inline-flex; align-items: center; padding: 0 22px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
  font-weight: 600; font-size: 15px; text-decoration: none; }
.cancel:hover { color: var(--ink); }
@media (max-width: 879.98px) { h1 { font-size: 38px; } }
```

`frontend/projects/admin/src/app/app.routes.ts` — thêm sau route `thu-vien/thuc-pham` (Task 6):
```ts
      {
        path: 'thu-vien/thuc-pham/moi',
        loadComponent: () => import('./foods/food-form.component').then((m) => m.FoodFormComponent),
        data: { mode: 'create' },
        title: 'Thêm thực phẩm — Khu vực coach',
      },
      {
        path: 'thu-vien/thuc-pham/:id/sua',
        loadComponent: () => import('./foods/food-form.component').then((m) => m.FoodFormComponent),
        data: { mode: 'edit' },
        title: 'Sửa thực phẩm — Khu vực coach',
      },
```

- [ ] **Step 4: Chạy — kỳ vọng PASS**

Run: `cd frontend && npm run test:ci`
Expected: PASS — `FoodFormComponent` 11 test; spec Task 6 và spec cũ vẫn xanh; không test nào failed.
Run: `cd frontend && npx ng build admin`
Expected: build thành công, có lazy chunk `food-form-component`.

Kiểm tay (compose chạy Task 1–6): `docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait`, mở `http://localhost:4200/thu-vien/thuc-pham/moi` và `/thu-vien/thuc-pham/<id>/sua` ở **390px** và **1280px**, đặt cạnh `docs/duobexiuuu-coaching-design.html#AdTaoHoSo` và form Thêm bài của F03 cùng độ rộng:
- Đường dẫn "Thư viện thực phẩm / Thêm thực phẩm" 14px `--muted`; H1 46px (390px: 38px); 2 card trắng viền `--line` radius 12 padding `20px 22px`, h2 Barlow 700 26px; ô 46px radius 14 viền `--field`, nhãn 14px 600, sao `--primary`; 1280px: form rộng tối đa 760px, "Nhóm" và "Đơn vị tính" 2 cột, 4 ô số liệu 1 hàng; 390px: Nhóm/Đơn vị 1 cột, 4 ô số liệu 2×2, không tràn ngang.
- Chọn đơn vị "quả" → tiêu đề "Dinh dưỡng trên 1 quả"; "gram" → "Dinh dưỡng trên 100g"; "muỗng" → "Dinh dưỡng trên 1 muỗng". Trên điện thoại ô số mở bàn phím số có dấu thập phân.
- Lưu trống → viền `--alert` ở Tên/Nhóm/Đơn vị + chữ đỏ dưới ô + hộp vàng "Có ô chưa đúng…"; Fat "-1" → "Số liệu không được âm."; Protein "23,456" → "Tối đa 2 chữ số thập phân."; chỉ nhập 3 số → "Nhập đủ cả 4 số liệu hoặc để trống cả 4." dưới khối số liệu.
- Thêm "tom" (Đạm, gram) khi "Tôm" đang ẩn → hộp vàng "Đã có thực phẩm cùng tên. Thực phẩm đó đang ẩn." + nút "Bỏ ẩn thực phẩm đó" 36px → về thư viện, "Tôm" có lại trong danh sách mặc định.
- Mở trang sửa "Cơm trắng" ở 2 tab, lưu tab 1 rồi lưu tab 2 → hộp vàng "Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất." + "Tải lại" → form nhận bản mới.
- Sửa món "Ức gà (cân sống)" → ô hiện "2,6"/"22,5" (dấu phẩy); lưu → về `/thu-vien/thuc-pham`, bảng hiện số mới; "Huỷ" về thư viện.
- Tab qua ô/nút: viền focus 2px `--primary`; placeholder màu `--faint`.

- [ ] **Step 5: Commit**
```bash
git add frontend/projects/admin/src/app/foods frontend/projects/admin/src/app/app.routes.ts
git commit -F - <<'EOF'
feat(admin): add/edit food form with group, unit, per-basis nutrition, hidden-duplicate unhide and version reload

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
```

---

### Task 8: E2E @web thư viện thực phẩm + route admin trong CLAUDE.md

Bind 2 scenario `@web` của `features/thu-vien/thuc-pham/thu-vien-thuc-pham.feature`: **BR-f04-thu-vien-thuc-pham-002** "Tên khác nhau là hai thực phẩm khác nhau" và outline **BR-f04-thu-vien-thuc-pham-010** "Tìm theo một phần tên, không dấu" (2 dòng Examples). Background `coach "Coach Duobexiuuu" đã đăng nhập` đã có ở `student-profile.steps.ts` — dùng lại, không định nghĩa lại. Step texts mới không trùng step cũ (Cucumber Expression neo đầu/cuối: `kết quả tìm có thực phẩm {string}` ≠ `kết quả có {string}` của F03; `coach tìm thực phẩm với từ khoá {string}` ≠ `coach tìm bài với từ khoá {string}`; `thư viện có thực phẩm … nhóm … tính theo …` ≠ `thư viện có bài …`). Các step cùng chữ trong scenario `@api` được Reqnroll bind ở Task 2/5 — CucumberJS chỉ chạy `@web and not @manual` nên không đụng.

DB của compose giữ dữ liệu giữa các lần chạy và API nạp sẵn 95 thực phẩm cho coach ở mọi môi trường (Task 5, `Seed:FoodLibrary` mặc định true — e2e KHÔNG tắt cờ này), trong đó có sẵn các món "Ức gà…", "Chuối…", "Khoai lang…" → mỗi tên thực phẩm viết trong feature được gắn hậu tố ` e2e<timestamp><rand>` cố định trong scenario (như `exerciseSuffix` của F03), để BR-002 không chặn lần chạy sau và không lẫn với món nạp sẵn. Hậu tố không đổi ý nghĩa: "uc ga"/"chuoi" vẫn là một phần tên. **Kiểm theo đúng dòng** (rowheader trùng khớp tên thật có hậu tố), **không bao giờ đếm số dòng** của kết quả tìm (kết quả còn có món nạp sẵn và món của lần chạy trước). BR-002 tìm bằng chính hậu tố (duy nhất trong scenario) để cả hai món hiện cùng lúc. Thực phẩm tạo sẵn (Given) đi qua API; bước coach thao tác (When/Then) đi qua UI. Mỗi lần chạy e2e để lại 4 thực phẩm có hậu tố trong thư viện coach của compose (giống F03).

Cập nhật `CLAUDE.md`: bảng page key thêm dòng màn Thư viện thực phẩm (khung `AdThuVien`, suy ra) với route thật; câu route web admin liệt kê thêm 3 route thư viện thực phẩm.

**Files:**
- Create: `frontend/e2e/steps/food-library.steps.ts`
- Modify: `frontend/e2e/support/world.ts`
- Modify: `CLAUDE.md`

**Interfaces:**
- Consumes: Task 6 — `/thu-vien/thuc-pham`: H1 "Thư viện thực phẩm", ô "Tìm thực phẩm" (Enter), link "Thêm thực phẩm", `tbody tr` có rowheader = tên thực phẩm, ô Nhóm. Task 7 — H1 "Thêm thực phẩm", nhãn "Tên thực phẩm"/"Nhóm"/"Đơn vị tính" (select theo nhãn "Tinh bột", "gram"…), nút "Lưu thực phẩm", URL sau lưu `/thu-vien/thuc-pham`. Task 2 — `POST /api/admin/foods` `{ name, group, unit }` → `201`. F02 — step `coach {string} đã đăng nhập`; `POST /api/auth/login` (`app: 'admin'`), `ADMIN`, `ADMIN_URL`.
- Produces: `E2EWorld.foodSuffix`; step defs `@web`: `thư viện có thực phẩm {string} nhóm {string} tính theo {string}`, `coach thêm thực phẩm {string} nhóm {string} tính theo {string}`, `thư viện có cả {string} và {string}`, `coach tìm thực phẩm với từ khoá {string}`, `kết quả tìm có thực phẩm {string}`.

- [ ] **Step 1: Chạy e2e thư viện thực phẩm — kỳ vọng FAIL (undefined)**

Run (compose chạy Task 1–7; `deploy/.env` có `AUTH_PERMIT_PER_MINUTE=1000`):
```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
cd frontend && npm run e2e -- ../features/thu-vien/thuc-pham/thu-vien-thuc-pham.feature
```
Expected: FAIL — `3 scenarios (3 undefined)`; Background `coach "Coach Duobexiuuu" đã đăng nhập` đã bind, các step `thư viện có thực phẩm …`, `coach thêm thực phẩm …`, `coach tìm thực phẩm với từ khoá …` báo `Undefined`.

- [ ] **Step 2: Viết step definitions**

`frontend/e2e/support/world.ts` — thêm field trong `E2EWorld`, sau `exerciseSuffix`:
```ts
  /** F04: hậu tố " e2e…" gắn vào mọi tên thực phẩm trong scenario (DB compose giữ dữ liệu + có 95 thực phẩm nạp sẵn). */
  foodSuffix = '';
```

`frontend/e2e/steps/food-library.steps.ts`:
```ts
import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL } from '../support/env';
import { E2EWorld } from '../support/world';

/** Nhãn trong feature → tên enum của API (BR-f04-thu-vien-thuc-pham-003, 004). */
const GROUPS: Record<string, string> = {
  'Đạm': 'Protein', 'Tinh bột': 'Carb', 'Chất béo': 'Fat', 'Trái cây': 'Fruit', 'Rau': 'Vegetable', 'Khác': 'Other',
};
const UNITS: Record<string, string> = { gram: 'Gram', 'quả': 'Piece', scoop: 'Scoop', 'muỗng': 'Spoon', 'thìa': 'Teaspoon' };

function enumOf(map: Record<string, string>, label: string): string {
  const value = map[label];
  if (!value) throw new Error(`Không có "${label}" trong danh sách cố định`);
  return value;
}

/**
 * DB của compose giữ dữ liệu giữa các lần chạy và có 95 thực phẩm nạp sẵn ("Ức gà…", "Chuối…", "Khoai lang…")
 * → mỗi tên viết trong feature được gắn một hậu tố cố định trong scenario để không bị chặn trùng (BR-f04-thu-vien-thuc-pham-002).
 */
function suffix(world: E2EWorld): string {
  world.foodSuffix ||= ` e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;
  return world.foodSuffix;
}

function realName(world: E2EWorld, written: string): string {
  return `${written}${suffix(world)}`;
}

async function authHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/auth/login`,
    { data: { email: ADMIN.email, password: ADMIN.password, app: 'admin' } });
  expect(res.ok()).toBe(true);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

/** Tạo thực phẩm qua API (dữ liệu có sẵn của Given). */
async function createFood(world: E2EWorld, name: string, group: string, unit: string): Promise<void> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/admin/foods`, {
    headers: await authHeaders(world),
    data: { name, group: enumOf(GROUPS, group), unit: enumOf(UNITS, unit) },
  });
  expect(res.status()).toBe(201);
}

/** Mở Thư viện thực phẩm, gõ từ khoá rồi Enter (ô tìm khung AdThuVien tìm khi gõ xong bấm Enter). */
async function searchLibrary(world: E2EWorld, keyword: string): Promise<void> {
  await world.page.goto(`${ADMIN_URL}/thu-vien/thuc-pham`);
  await expect(world.page.getByRole('heading', { level: 1, name: 'Thư viện thực phẩm' })).toBeVisible();
  const box = world.page.getByLabel('Tìm thực phẩm', { exact: true });
  await box.fill(keyword);
  await box.press('Enter');
}

/** Dòng bảng có đúng tên thực phẩm (rowheader, khớp nguyên văn) — không đếm cả bảng vì có món nạp sẵn. */
function libraryRow(world: E2EWorld, name: string) {
  return world.page.locator('tbody tr').filter({ has: world.page.getByRole('rowheader', { name, exact: true }) });
}

// @BR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-010
Given('thư viện có thực phẩm {string} nhóm {string} tính theo {string}',
  async function (this: E2EWorld, name: string, group: string, unit: string) {
    await createFood(this, realName(this, name), group, unit);
  });

// @BR-f04-thu-vien-thuc-pham-002
When('coach thêm thực phẩm {string} nhóm {string} tính theo {string}',
  async function (this: E2EWorld, name: string, group: string, unit: string) {
    await this.page.goto(`${ADMIN_URL}/thu-vien/thuc-pham`);
    await this.page.getByRole('link', { name: 'Thêm thực phẩm' }).click();
    await expect(this.page.getByRole('heading', { level: 1, name: 'Thêm thực phẩm' })).toBeVisible();
    await this.page.getByLabel('Tên thực phẩm').fill(realName(this, name));
    await this.page.getByLabel('Nhóm', { exact: true }).selectOption({ label: group });
    await this.page.getByLabel('Đơn vị tính').selectOption({ label: unit });
    await this.page.getByRole('button', { name: 'Lưu thực phẩm' }).click();
    await expect(this.page).toHaveURL(/\/thu-vien\/thuc-pham$/);
  });

// @BR-f04-thu-vien-thuc-pham-002 — tìm bằng hậu tố của scenario để hai món hiện cùng lúc, kiểm từng dòng
Then('thư viện có cả {string} và {string}', async function (this: E2EWorld, name1: string, name2: string) {
  await searchLibrary(this, suffix(this).trim());
  await expect(libraryRow(this, realName(this, name1))).toHaveCount(1);
  await expect(libraryRow(this, realName(this, name2))).toHaveCount(1);
});

// @BR-f04-thu-vien-thuc-pham-010 — tìm ở server (bỏ dấu, không phân biệt hoa/thường, một phần tên)
When('coach tìm thực phẩm với từ khoá {string}', async function (this: E2EWorld, keyword: string) {
  await searchLibrary(this, keyword);
});

// @BR-f04-thu-vien-thuc-pham-010
Then('kết quả tìm có thực phẩm {string}', async function (this: E2EWorld, name: string) {
  await expect(this.page.getByRole('rowheader', { name: realName(this, name), exact: true })).toBeVisible();
});
```

`CLAUDE.md` — bảng page key, thêm dòng ngay sau dòng `AdThuVien`:
```diff
 | `AdThuVien` | Thư viện bài tập | admin | `/thu-vien/bai-tap` (thêm: `/thu-vien/bai-tap/moi`, sửa: `/thu-vien/bai-tap/:id/sua`) |
+| `AdThuVien` (khung, suy ra — F04) | Thư viện thực phẩm | admin | `/thu-vien/thuc-pham` (thêm: `/thu-vien/thuc-pham/moi`, sửa: `/thu-vien/thuc-pham/:id/sua`) |
```
và câu route web admin:
```diff
-Route web admin dùng tiếng Việt (ADR-f02-ho-so-hoc-vien-008): đã có `/dashboard` (trang đích), `/hoc-vien/moi`, `/hoc-vien/:id`, `/hoc-vien/:id/sua`, `/thu-vien/bai-tap` (`?bai=<id>` chọn sẵn bài), `/thu-vien/bai-tap/moi`, `/thu-vien/bai-tap/:id/sua`. Route của màn chưa làm trong bảng vẫn là gợi ý — khi làm, đặt tiếng Việt dưới tiền tố `/hoc-vien/:id/…` (màn theo học viên) hoặc `/thu-vien/…` (thư viện dùng chung).
+Route web admin dùng tiếng Việt (ADR-f02-ho-so-hoc-vien-008): đã có `/dashboard` (trang đích), `/hoc-vien/moi`, `/hoc-vien/:id`, `/hoc-vien/:id/sua`, `/thu-vien/bai-tap` (`?bai=<id>` chọn sẵn bài), `/thu-vien/bai-tap/moi`, `/thu-vien/bai-tap/:id/sua`, `/thu-vien/thuc-pham`, `/thu-vien/thuc-pham/moi`, `/thu-vien/thuc-pham/:id/sua`. Route của màn chưa làm trong bảng vẫn là gợi ý — khi làm, đặt tiếng Việt dưới tiền tố `/hoc-vien/:id/…` (màn theo học viên) hoặc `/thu-vien/…` (thư viện dùng chung).
```

- [ ] **Step 3: Chạy — kỳ vọng PASS**

Run:
```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait
cd frontend && npm run e2e -- ../features/thu-vien/thuc-pham/thu-vien-thuc-pham.feature
```
Expected: PASS — `3 scenarios (3 passed)` (BR-002 + 2 dòng Examples của BR-010), không `undefined`/`ambiguous`; `@manual` và scenario chỉ `@api` không được chạy.

Run (chạy lại ngay, kiểm hậu tố chống trùng và món nạp sẵn không làm hỏng kiểm tra): `cd frontend && npm run e2e -- ../features/thu-vien/thuc-pham/thu-vien-thuc-pham.feature`
Expected: `3 scenarios (3 passed)`.

Run (toàn bộ @web — không phá F00–F03): `cd frontend && npm run e2e`
Expected: mọi scenario `@web` passed, không step `ambiguous`.

Run: `cd frontend && npm run test:ci && npx ng build admin`
Expected: PASS; build thành công.

Run (dừng compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: PASS (Task 8 không đổi backend; 2 scenario `@web` bị lọc khỏi Reqnroll).

Kiểm tay lần cuối (manual verification của tech-design §6):
1. **So giao diện** màn Thư viện thực phẩm và Thêm/Sửa thực phẩm ở **390px** và **1280px** với khung `AdThuVien`/`AdTaoHoSo` của prototype và màn F03 tương ứng, theo checklist Step 8 Task 6 và Step 4 Task 7; rail active đúng mục "Thư viện thực phẩm" ở cả 3 route `/thu-vien/thuc-pham…` và đúng mục "Thư viện bài tập" ở 3 route `/thu-vien/bai-tap…`; ở 390px trang không cuộn ngang, chỉ bảng cuộn và cột tên dính trái.
2. **Đo p95** (`NFR-f04-thu-vien-thuc-pham-001`): thêm thực phẩm qua API cho đủ 500 món trong thư viện coach của compose, rồi gọi danh sách không lọc, có `q`, có `group` mỗi kiểu 50 lần; p95 (giá trị thứ 48/50 sau khi sắp) phải < 0,5 s:
```bash
API=http://localhost:8080
TOKEN=$(curl -s -X POST "$API/api/auth/login" -H 'content-type: application/json' \
  -d '{"email":"admin@coaching.local","password":"Admin@12345","app":"admin"}' | sed -E 's/.*"accessToken":"([^"]+)".*/\1/')
COUNT=$(curl -s -H "authorization: Bearer $TOKEN" "$API/api/admin/foods" | grep -o '"id"' | wc -l)
for i in $(seq 1 $((500 - COUNT))); do
  curl -s -o /dev/null -X POST "$API/api/admin/foods" -H "authorization: Bearer $TOKEN" -H 'content-type: application/json' \
    -d "{\"name\":\"Perf food $(date +%s)-$i\",\"group\":\"Carb\",\"unit\":\"Gram\",\"kcal\":100,\"carb\":20,\"fat\":1,\"protein\":3}"
done
for path in "/api/admin/foods" "/api/admin/foods?q=ga" "/api/admin/foods?group=Protein"; do
  printf '%s p95=' "$path"
  for i in $(seq 1 50); do curl -s -o /dev/null -w '%{time_total}\n' -H "authorization: Bearer $TOKEN" "$API$path"; done | sort -n | sed -n '48p'
done
```
Expected: 3 dòng `p95=` đều < `0.5`. Ghi kết quả vào mô tả commit/MR; nếu ≥ 0,5 s thì dừng và báo lại (không đổi index ngoài Task 2/5 khi chưa bàn). Sau khi đo, xoá các món "Perf food …" khỏi DB compose nếu cần giữ thư viện gọn (`DELETE /api/admin/foods/{id}`), không bắt buộc.

- [ ] **Step 4: Commit**
```bash
git add frontend/e2e/steps/food-library.steps.ts frontend/e2e/support/world.ts CLAUDE.md
git commit -F - <<'EOF'
test(e2e): food library @web scenarios (different names are different foods, accent-insensitive search); document food library routes

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6NqFqiU4t4EbdWs9by
EOF
```

---

#### Lệch so với skeleton (theo code thật)

- Icon rail: skeleton ghi "20×20 stroke 2"; rail admin thật (`admin-shell.component.ts`, prototype `AdThuVien`) dùng svg **18×18** stroke 2 → giữ 18×18. Không có icon thực phẩm trong `ICONS` → thêm `ICONS.bowl` chép nguyên văn path icon "Dinh dưỡng" của prototype `HvDinhDuong` (không tự vẽ).
- `problemCode`/`problemTitle` không tạo mới trong `foods.api.ts`; import từ `../exercises/exercises.api` (code F03 thật) để không nhân bản.
- Step e2e viết "từ khoá" đúng chữ living doc F04 (step F02 là "từ khóa") — hai step khác nhau, không ambiguous.
- `authHeaders` của e2e được viết lại cục bộ trong `food-library.steps.ts` (bản F03 không export; không sửa file F03).
- Form: ô số liệu dùng lưới riêng `minmax(140px, 1fr)` (suy ra, không có trong prototype/F03) để 4 ô nằm 1 hàng ở 1280px và 2×2 ở 390px; mọi giá trị khác chép từ `exercise-form.component.scss`.
- Bảng: `min-width: 760px` (F03 là 600px cho 4 cột) vì có 8 cột; cột dính trái chỉ bật dưới 880px để màn rộng giữ nguyên style F03.
- Nút trong dòng bảng 36px (chiều cao control trong bảng của CLAUDE.md), kiểu `.small-btn` của form F03 — bảng F03 không có nút trong dòng.
- Sau lưu/bỏ ẩn trùng → `/thu-vien/thuc-pham` không kèm query (không có aside để chọn sẵn), khác F03 `?bai=<id>`.

#### Câu chữ tự viết — cần PO duyệt

Thư viện thực phẩm (Task 6):
- Dòng tóm tắt: "{n} thực phẩm." + " Đang hiện {k} thực phẩm." khi đang lọc/tìm/xem Đã ẩn.
- Placeholder ô tìm: "Tìm theo tên thực phẩm, gõ xong bấm Enter".
- `aria-label` nhóm chip: "Nhóm thực phẩm"; tiêu đề cột thao tác (chỉ trình đọc màn hình): "Thao tác".
- Nút trong dòng: "Sửa", "Ẩn", "Bỏ ẩn", "Xoá"; nhãn dòng ẩn "Đã ẩn".
- Báo: "Đã ẩn thực phẩm "{tên}". Xem lại ở mục Đã ẩn." · "Đã bỏ ẩn thực phẩm "{tên}"." · "Đã xoá thực phẩm "{tên}"."
- Xác nhận xoá: "Xoá thực phẩm "{tên}" khỏi thư viện? Không hoàn tác được."
- Lỗi dự phòng: "Không lưu được. Vui lòng thử lại." · "Không xoá được thực phẩm. Vui lòng thử lại."
- Rỗng/lỗi tải: "Chưa có thực phẩm nào đang ẩn." · "Không tìm thấy thực phẩm phù hợp." · "Chưa có thực phẩm nào trong thư viện. Bấm Thêm thực phẩm để thêm thực phẩm đầu tiên." · "Không tải được thư viện thực phẩm. Vui lòng tải lại trang."
- Tiêu đề tab trình duyệt: "Thư viện thực phẩm — Khu vực coach", "Thêm thực phẩm — Khu vực coach", "Sửa thực phẩm — Khu vực coach".

Thêm / Sửa thực phẩm (Task 7):
- H1/đường dẫn: "Thêm thực phẩm", "Sửa thực phẩm".
- Câu dẫn: "Mục có dấu * là bắt buộc. Mỗi thực phẩm là duy nhất theo tên."
- Tiêu đề card 1: "Thông tin thực phẩm"; tiêu đề card 2 khi chưa chọn đơn vị: "Dinh dưỡng".
- Placeholder: "VD: Ức gà (cân sống)", "VD: 120", "VD: 0", "VD: 2,6", "VD: 22,5"; lựa chọn rỗng "Chọn…".
- Lỗi FE: "Nhập tên thực phẩm." · "Chọn nhóm." · "Chọn đơn vị tính." · "Nhập một số, VD: 2,6." · "Số liệu không được âm." · "Tối đa 2 chữ số thập phân." · "Nhập đủ cả 4 số liệu hoặc để trống cả 4." · "Có ô chưa đúng. Sửa các ô được đánh dấu đỏ." (câu chung như F03).
- Trùng món đang ẩn: phần thêm " Thực phẩm đó đang ẩn." (sau title của server).
- Lỗi dự phòng: "Không lưu được thực phẩm. Vui lòng thử lại." · "Không bỏ ẩn được thực phẩm. Vui lòng thử lại." · "Không tải được thực phẩm. Vui lòng thử lại." · "Không tải được thực phẩm. Vui lòng tải lại trang."
