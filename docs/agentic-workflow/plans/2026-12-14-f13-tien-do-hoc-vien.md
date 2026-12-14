---
doc-id: 2026-12-14-f13-tien-do-hoc-vien
status: ready
---

# F13 — Trang Tiến độ học viên (HV07), phần còn lại: Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). PO uỷ quyền chốt mọi câu hỏi theo đề xuất và tự mark Ready (14/12/2026 — spec OQ-01…OQ-12, tech-design OQ-01…OQ-03); plan hiện thực đúng spec + tech-design, không quyết lại.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Học viên thấy trên `/tien-do` ngày bắt đầu chương trình, các phase (đã qua, đang chạy, sắp tới), trung bình cân nặng/bước/giấc ngủ 6 tuần gần nhất kèm nhận xét, và các mốc thay đổi giáo án (BR-f13-tien-do-hoc-vien-001→019, NFR-f13-tien-do-hoc-vien-001→005).

**Architecture:** Ba domain service thuần (`ProgramPhases` — danh sách + số thứ tự + nhãn phase; `WeeklyTrend` — 6 tuần + làm tròn + nhận xét, ăn `PhaseProgress` của F08; `PlanMilestones` — mốc phát hành + mốc phiên bản). Một projection repository `ListVersionInfosAsync` (không kéo `Content`). Một endpoint học viên `GET /api/client/me/progress` dựng trên `StudentPlanReader` + `PhaseProgressLoader`. FE thêm ba khối vào `progress-page` theo prototype `HvTienDo`, biểu đồ HTML/CSS. Không đổi schema.

**Tech Stack:** .NET 10, EF Core 10, SQL Server 2022, xUnit, Reqnroll.xUnit, Testcontainers.MsSql · Angular (zoneless, standalone, Signals), Vitest · CucumberJS + Playwright (e2e `@web`).

## Global Constraints

Chép nguyên văn từ CLAUDE.md / spec / tech-design — mọi task ngầm bao gồm mục này.

- Làm trên nhánh `main`, không worktree, không JIRA. Không push. **Không bao giờ commit `.kv/`, `database/tools/`, `docs/FORM…xlsx`, `docs/testing/*`** (chỉ `git add` đúng các path của task).
- Dependency rule (CLAUDE.md): "`Api → Application → Domain`; `Infrastructure → Application, Domain`. Domain **không** tham chiếu EF Core, ASP.NET hay bất kỳ package hạ tầng nào." Không thêm package mới (backend và frontend — không thư viện chart: ADR-f13-tien-do-hoc-vien-006).
- DDD (CLAUDE.md): "Invariant nằm **trong aggregate** … Không dùng anemic model." · "Chỉ tham chiếu aggregate khác bằng Id."
- Thời gian (CLAUDE.md): "Mọi phép tính ngày/tuần dùng `IClock` theo **giờ Việt Nam (UTC+7)**." · "Tuyệt đối không gọi `DateTime.Now` trong Domain/Application." Domain nhận `DateOnly today`; handler dùng `StudentContext.Today` (một "hôm nay" cho cả request). `NFR-f13-tien-do-hoc-vien-005`: "Mọi phép tính ngày, tuần, "hôm nay" theo giờ Việt Nam (UTC+7)."
- Lịch phase chỉ tính qua `PhaseTimeline` (`Phase.TimelineOn(today)`), không tự cộng `7 × Weeks − 1`.
- Bảo mật (CLAUDE.md): "Học viên chỉ truy cập dữ liệu của mình. Kiểm tra ở tầng Application/query (lọc theo `StudentId` từ token), **không** chỉ ẩn trên UI." · "Ghi chú nội bộ của coach không bao giờ có trong DTO của `/api/client`." · `NFR-f13-tien-do-hoc-vien-001`: "Học viên chỉ xem được tiến độ, phase và mốc thay đổi giáo án của chính mình (xác định từ phiên đăng nhập, không nhận mã học viên từ yêu cầu); tài khoản coach không dùng được chức năng này." · `NFR-f13-tien-do-hoc-vien-002`: "Dữ liệu trả cho học viên không bao giờ chứa lý do, người sửa hay số của phiên bản giáo án, phiên bản đã huỷ hoặc không được áp dụng, bất kỳ thông tin nào của phase Nháp, thực đơn gốc, ghi chú hồ sơ nội bộ, lý do và mục tiêu phase tiếp theo."
- `NFR-f13-tien-do-hoc-vien-003`: "Trung bình tuần của học viên dùng đúng một cách tính với tab tiến độ của coach … cùng tuần, cùng chỉ số thì cùng con số." → chỉ lấy trung bình qua `PhaseProgressLoader.LoadAsync` (F08), không tự tính lại từ check-in.
- `NFR-f13-tien-do-hoc-vien-004`: "Dữ liệu trang Tiến độ trả về với p95 dưới 500 ms cho học viên có tới 10 phase." → dừng nạp phase khi đủ 6 tuần; phiên bản đọc bằng projection không `Content`.
- Schema: KHÔNG đổi (ADR-f13-tien-do-hoc-vien-007). Không Liquibase changeset, không `dotnet ef migrations`.
- API (tech-design §3): `GET /api/client/me/progress` trên `ClientControllerBase` (StudentOnly; coach → 403; chưa đăng nhập → 401), không tham số; JSON `{ today, programStart, phases[], trend { weeks[], remarks { weight, steps, sleep } }, milestones[] }`. Tên `remarks` (không `notes`) vì `ClientDtoTests` chặn property chứa "Note".
- Quy ước code (CLAUDE.md): "Use case theo CQRS nhẹ: `Commands/` và `Queries/`" · "Không dùng lazy loading." · Build bật `TreatWarningsAsErrors`.
- Test (CLAUDE.md): "Domain test cho mọi invariant/business rule; integration test cho phân quyền". Tên test bắt đầu bằng mã (`BR005_…`, `ADR004_…`, `NFR002_…`).
- Annotation truy vết: comment `// @` + id BR/ADR đầy đủ của F13 (vd. `// @BR-f13-tien-do-hoc-vien-014`, `// @ADR-f13-tien-do-hoc-vien-003`), id NFR không có `@` (vd. `NFR-f13-tien-do-hoc-vien-002`), tại code thực thi rule/quyết định và trên test (TS dùng `// @…`). Mỗi id do đúng một task "Owns"; task khác vẫn ghi comment id đó khi chạm.
- Living doc `features/hoc-vien/tien-do/tien-do-hoc-vien.feature`: KHÔNG đổi câu chữ scenario. Dòng 1 hiện là `@ignore @chua-lam-f13` (tag cả file). Task 6 xoá dòng 1 và đặt `    @ignore @chua-lam-f13` ngay TRÊN dòng `    @web` của 6 scenario `@web` (scenario `@api` chạy ngay ở Task 6); Task 9 xoá 6 dòng tag đó. Reqnroll `missingOrPendingStepsOutcome: Error`; binding neo `^…$`, mỗi câu step đúng một binding (kiểm trùng với binding sẵn có bằng `grep` trước khi thêm). Cucumber e2e lọc `not @ignore` (`frontend/e2e/cucumber.mjs`).
- FE (CLAUDE.md): "`docs/duobexiuuu-coaching-design.html` là **nguồn chuẩn duy nhất** về giao diện. Kích thước, màu sắc, font, cỡ chữ, khoảng cách, bo góc, chiều cao control, layout và câu chữ phải **giống prototype**." · "Không hard-code mã màu trong component. Luôn dùng `var(--…)`." · "**Breakpoint duy nhất: 880px**" · "Định dạng ngày `dd/MM`, … số thập phân dùng dấu phẩy (0,3 kg)." · "So sánh trực quan với prototype ở 2 độ rộng **390px** và **≥ 1280px** trước khi coi là xong." · "Accessibility giữ như prototype". Bản trích prototype `.kv/sdd/f09-prototype-HvTienDo.txt` (`.kv/` không commit — nếu thiếu, trích lại `docs/duobexiuuu-coaching-design.html` dòng 462–511). Phần không có trong prototype ghi *(suy ra)* trong comment. Lệch prototype được chấp nhận (tech-design §6 Manual): không dòng "Lý do", thẻ phase sắp tới hiện tên thay "Coach đang chuẩn bị", câu nhận xét theo BR-f13-tien-do-hoc-vien-014, câu tóm tắt theo `Changes` thật.
- Lệnh verify (máy ít RAM — chạy test **từng project một**, tuần tự, dừng docker compose trước khi chạy suite backend):
  - `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
  - FE: `cd frontend && npx ng test client --watch=false --include="**/progress/<spec>.spec.ts"`; tổng `npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client`.
  - e2e: `cd frontend && npm run e2e -- --name "<tên scenario>"` trên compose (`AUTH_PERMIT_PER_MINUTE=1000` trong `deploy/.env`).
  - Truy vết: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f13-tien-do-hoc-vien`.
- Commit message dạng `feat(domain): F13 T<N> …` (Task 1–3), `feat(api): F13 T<N> …` (Task 4–6), `feat(client-web): F13 T<N> …` (Task 7–9), kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
  ```

---

## File Structure

```
backend/src/Coaching.Domain/Plans/
  ProgramPhases.cs                 C  Task 1 (PhaseStage, ProgramPhase, ProgramPhases)
  PhaseVersionInfo.cs              C  Task 3
  PlanMilestones.cs                C  Task 3 (MilestoneKind, PlanMilestone, PlanMilestones)
  PhaseContentDiff.cs              M  Task 3 (hằng OriginalMenuLine)
  IPhaseRepository.cs              M  Task 4 (ListVersionInfosAsync)
backend/src/Coaching.Domain/Tracking/
  WeeklyTrend.cs                   C  Task 2 (TrendWeek, WeeklyTrend)
backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs   M Task 4
backend/src/Coaching.Application/Client/
  MyProgressDtos.cs                C  Task 5
  Queries/GetMyProgress.cs         C  Task 5
backend/src/Coaching.Application/DependencyInjection.cs                           M Task 5
backend/src/Coaching.Api/Controllers/Client/MyProgressController.cs              C Task 5
backend/tests/Coaching.Domain.Tests/Plans/ProgramPhasesTests.cs                   C Task 1
backend/tests/Coaching.Domain.Tests/Tracking/WeeklyTrendTests.cs                  C Task 2
backend/tests/Coaching.Domain.Tests/Plans/PlanMilestonesTests.cs                  C Task 3
backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionInfoQueryTests.cs   C Task 4
backend/tests/Coaching.Api.IntegrationTests/Client/MyProgressApiTests.cs          C Task 5
backend/tests/Coaching.Acceptance/Support/MyProgressApi.cs                        C Task 6
backend/tests/Coaching.Acceptance/Steps/StudentProgressSteps.cs                   C Task 6
features/hoc-vien/tien-do/tien-do-hoc-vien.feature                                M Task 6, 9 (chỉ tag)
frontend/projects/client/src/app/progress/
  my-progress.models.ts, my-progress.api.ts (+ .spec.ts)                          C Task 7
  progress-format.ts (+ .spec.ts)                                                 C Task 7 (M Task 8, 9)
  progress-page.component.{ts,html,scss,spec.ts}                                  M Task 7, 8, 9
frontend/e2e/support/feature-dates.ts                                             C Task 9
frontend/e2e/steps/student-progress.steps.ts                                      C Task 9
```

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Domain `ProgramPhases` (ngày bắt đầu chương trình, danh sách, số thứ tự, nhãn từng trạng thái) | BR 001–009 · ADR 002 |
| 2 | Domain `WeeklyTrend` (6 tuần, giá trị tuần, giữ chỗ, nhãn, nhận xét, làm tròn) | BR 010–015 · ADR 003 |
| 3 | Domain `PhaseVersionInfo` + `PlanMilestones` + `PhaseContentDiff.OriginalMenuLine` | BR 016–019 · ADR 004 |
| 4 | `IPhaseRepository.ListVersionInfosAsync` + `PhaseRepository` (projection không `Content`) | ADR 007 |
| 5 | `GET /api/client/me/progress`: DTO, handler, controller, DI, integration test (cô lập, nội bộ, khớp coach) | ADR 001, 005 · NFR 001–005 |
| 6 | Acceptance `@api`: step bindings + tách tag living doc | — |
| 7 | [UI] Model/API/format + dòng chương trình + dải thẻ phase | ADR 006 |
| 8 | [UI] Khối "Trung bình theo tuần" | — |
| 9 | [UI] Khối "Thay đổi giáo án" + e2e `@web` + gỡ tag + so ảnh | — |

Thứ tự: 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9 (tuần tự; mỗi task chạy test của chính nó).

---

### Task 1: Domain — `ProgramPhases` (chương trình, danh sách phase, số thứ tự, nhãn)

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/ProgramPhases.cs`
- Test: `backend/tests/Coaching.Domain.Tests/Plans/ProgramPhasesTests.cs`

**Interfaces:**
- Consumes: `Phase` (`Status`, `StartDate`, `Name`, `Id`, `EndedOn`, `PausedSince`, `TimelineOn(DateOnly)`), `PhaseTimeline.EndDate`, `PhaseTimeline.WeekOf(DateOnly)`, `StudentPhases.IsVisible/HasContent/WaitsForCurrent`, `PhaseStatus.IsLive()` (`PhaseStatusExtensions`).
- Produces:
  - `public enum PhaseStage { Ended, Running, Paused, Scheduled }`
  - `public sealed record ProgramPhase(int Number, Phase Phase, PhaseStage Stage, DateOnly Start, DateOnly? End, int? Week, int? OverdueDays, DateOnly? PausedSince, int? WaitsForNumber, bool IsCurrent)`
  - `public sealed record ProgramPhases(DateOnly? ProgramStart, IReadOnlyList<ProgramPhase> Items)` với `public static ProgramPhases Of(IReadOnlyList<Phase> visible, DateOnly today)`

**Owns:** `@BR-f13-tien-do-hoc-vien-001`, `@BR-f13-tien-do-hoc-vien-002`, `@BR-f13-tien-do-hoc-vien-003`, `@BR-f13-tien-do-hoc-vien-004`, `@BR-f13-tien-do-hoc-vien-005`, `@BR-f13-tien-do-hoc-vien-006`, `@BR-f13-tien-do-hoc-vien-007`, `@BR-f13-tien-do-hoc-vien-008`, `@BR-f13-tien-do-hoc-vien-009` | `@ADR-f13-tien-do-hoc-vien-002`

- [x] **Step 1: Write the failing test**

`backend/tests/Coaching.Domain.Tests/Plans/ProgramPhasesTests.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F13 Task 1: chương trình và các phase phía học viên. "Hôm nay" mặc định 23/11/2026.</summary>
public sealed class ProgramPhasesTests
{
    private static readonly DateOnly Today = D(11, 23);

    private static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    private static Phase Running(string name, DateOnly start, int weeks = 4)
    {
        var phase = PhaseFixtures.Publishable(start, weeks, name);
        phase.Publish(start, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Running, phase.Status);
        return phase;
    }

    private static Phase Ended(string name, DateOnly start, DateOnly endedOn)
    {
        var phase = Running(name, start);
        phase.End(endedOn, "Đạt mục tiêu");
        return phase;
    }

    private static Phase Scheduled(string name, DateOnly start, DateOnly publishedOn)
    {
        var phase = PhaseFixtures.Publishable(start, name: name);
        phase.Publish(publishedOn, programHasRunning: true, startToday: false);
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        return phase;
    }

    private static Phase Draft(string name, DateOnly start) => PhaseFixtures.Draft(start, 4, 5, name);

    // @BR-f13-tien-do-hoc-vien-001: ngày bắt đầu chương trình = ngày bắt đầu sớm nhất của phase Đang chạy / Tạm dừng / Đã kết thúc
    [Fact]
    public void BR001_Program_starts_with_the_earliest_phase_that_has_run()
    {
        var result = ProgramPhases.Of([Ended("Accumulation 1", D(10, 13), D(11, 9)), Running("Accumulation 2", D(11, 10)),
            Scheduled("Intensification", D(12, 8), Today)], Today);

        Assert.Equal(D(10, 13), result.ProgramStart);
    }

    // @BR-f13-tien-do-hoc-vien-001: chỉ có phase Đã lên lịch → chưa có ngày bắt đầu chương trình
    [Fact]
    public void BR001_Only_scheduled_phase_has_no_program_start()
    {
        Assert.Null(ProgramPhases.Of([Scheduled("Intensification", D(12, 8), Today)], Today).ProgramStart);
    }

    // @BR-f13-tien-do-hoc-vien-002 @BR-f13-tien-do-hoc-vien-009: phase Nháp không được đưa vào (handler đã lọc) — đưa vào là lỗi lập trình
    [Fact]
    public void BR002_Draft_phase_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => ProgramPhases.Of([Draft("Peak", D(9, 1))], Today));
    }

    // @BR-f13-tien-do-hoc-vien-002: xếp theo ngày bắt đầu tăng dần
    [Fact]
    public void BR002_Phases_are_ordered_by_start_date()
    {
        var result = ProgramPhases.Of([Scheduled("Intensification", D(12, 8), Today), Running("Accumulation 2", D(11, 10)),
            Ended("Accumulation 1", D(10, 13), D(11, 9))], Today);

        Assert.Equal(["Accumulation 1", "Accumulation 2", "Intensification"], result.Items.Select(i => i.Phase.Name));
    }

    // @BR-f13-tien-do-hoc-vien-003: "Phase n" = vị trí trong danh sách không có phase Nháp
    [Fact]
    public void BR003_Number_is_the_position_without_drafts()
    {
        var result = ProgramPhases.Of([Ended("Accumulation 1", D(10, 13), D(11, 9)), Running("Accumulation 2", D(11, 10))], Today);

        Assert.Equal([1, 2], result.Items.Select(i => i.Number));
    }

    // @BR-f13-tien-do-hoc-vien-004: phase kết thúc sớm → khoảng ngày tới ngày kết thúc thực tế
    [Fact]
    public void BR004_Ended_phase_spans_to_the_actual_end()
    {
        var item = ProgramPhases.Of([Ended("Accumulation 1", D(10, 13), D(11, 5))], Today).Items.Single();

        Assert.Equal((PhaseStage.Ended, D(10, 13), (DateOnly?)D(11, 5), false), (item.Stage, item.Start, item.End, item.IsCurrent));
    }

    // @BR-f13-tien-do-hoc-vien-005: tuần hiện tại / tổng số tuần, đổi đúng nửa đêm giờ VN, hôm nay đúng ngày kết thúc dự kiến vẫn là tuần cuối
    [Theory]
    [InlineData(11, 23, 2)]
    [InlineData(11, 24, 3)]
    [InlineData(12, 7, 4)]
    public void BR005_Running_phase_has_the_current_week(int month, int day, int week)
    {
        var item = ProgramPhases.Of([Running("Accumulation 2", D(11, 10))], D(month, day)).Items.Single();

        Assert.Equal((PhaseStage.Running, (DateOnly?)D(12, 7), (int?)week, (int?)null, true),
            (item.Stage, item.End, item.Week, item.OverdueDays, item.IsCurrent));
    }

    // @BR-f13-tien-do-hoc-vien-005: tạm dừng 12/11–15/11 rồi tiếp tục → kết thúc dự kiến lùi 3 ngày (10/12)
    [Fact]
    public void BR005_Expected_end_shifts_by_paused_days()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        phase.Pause(D(11, 12));
        phase.Resume(D(11, 15));

        var item = ProgramPhases.Of([phase], Today).Items.Single();

        Assert.Equal(((DateOnly?)D(12, 10), (int?)2), (item.End, item.Week));
    }

    // @BR-f13-tien-do-hoc-vien-006: qua ngày kết thúc dự kiến → số ngày quá hạn, không có tuần
    [Fact]
    public void BR006_Overdue_running_phase_has_overdue_days()
    {
        var item = ProgramPhases.Of([Running("Accumulation 2", D(11, 10))], D(12, 9)).Items.Single();

        Assert.Equal(((int?)null, (int?)2), (item.Week, item.OverdueDays));
    }

    // @BR-f13-tien-do-hoc-vien-007: phase Tạm dừng → ngày bắt đầu tạm dừng
    [Fact]
    public void BR007_Paused_phase_has_paused_since()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        phase.Pause(D(11, 20));

        var item = ProgramPhases.Of([phase], Today).Items.Single();

        Assert.Equal((PhaseStage.Paused, (DateOnly?)D(11, 20), (int?)null, true), (item.Stage, item.PausedSince, item.Week, item.IsCurrent));
    }

    // @BR-f13-tien-do-hoc-vien-008: phase Đã lên lịch nêu ngày hẹn; tới hẹn mà còn phase đang chạy → chờ phase đó (số của phase đó)
    [Theory]
    [InlineData(11, 23, null)]
    [InlineData(12, 10, 2)]
    public void BR008_Scheduled_phase_has_its_date_or_waits(int month, int day, int? waitsFor)
    {
        var today = D(month, day);
        var result = ProgramPhases.Of([Ended("Accumulation 1", D(10, 13), D(11, 9)), Running("Accumulation 2", D(11, 10)),
            Scheduled("Intensification", D(12, 8), Today)], today);
        var item = result.Items[2];

        Assert.Equal((PhaseStage.Scheduled, 3, D(12, 8), (DateOnly?)null, waitsFor, false),
            (item.Stage, item.Number, item.Start, item.End, item.WaitsForNumber, item.IsCurrent));
    }

    // @BR-f13-tien-do-hoc-vien-009: không có phase nào (chỉ Nháp đã bị lọc) → danh sách trống, không ngày bắt đầu
    [Fact]
    public void BR009_No_visible_phase_gives_an_empty_program()
    {
        var result = ProgramPhases.Of([], Today);

        Assert.Equal(((DateOnly?)null, 0), (result.ProgramStart, result.Items.Count));
    }
}
```

- [x] **Step 2: Run test to verify it fails**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~ProgramPhasesTests"`
Expected: FAIL — build error `The type or namespace name 'ProgramPhases' could not be found`.

- [x] **Step 3: Write minimal implementation**

`backend/src/Coaching.Domain/Plans/ProgramPhases.cs`:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>@ADR-f13-tien-do-hoc-vien-002: trạng thái phase phía học viên (không có Nháp — BR-f13-tien-do-hoc-vien-002).</summary>
public enum PhaseStage
{
    Ended,
    Running,
    Paused,
    Scheduled,
}

/// <summary>
/// Một phase trong danh sách của học viên. <see cref="End"/>: Ended = ngày kết thúc thực tế, Running/Paused = ngày kết thúc dự kiến (đã lùi theo tạm
/// dừng), Scheduled = null. <see cref="Week"/> chỉ có khi Running chưa quá hạn; <see cref="OverdueDays"/> khi Running đã qua ngày kết thúc dự kiến;
/// <see cref="WaitsForNumber"/> = số của phase đang chạy / tạm dừng mà phase Đã lên lịch (đã tới hẹn) đang chờ.
/// </summary>
public sealed record ProgramPhase(int Number, Phase Phase, PhaseStage Stage, DateOnly Start, DateOnly? End, int? Week, int? OverdueDays,
    DateOnly? PausedSince, int? WaitsForNumber, bool IsCurrent);

/// <summary>
/// @ADR-f13-tien-do-hoc-vien-002: chương trình của học viên trên trang Tiến độ — ngày bắt đầu + danh sách phase có số thứ tự. Danh sách vào là mọi phase
/// KHÔNG Nháp của chính học viên (StudentPlanReader đã lọc — @BR-f13-tien-do-hoc-vien-002).
/// </summary>
public sealed record ProgramPhases(DateOnly? ProgramStart, IReadOnlyList<ProgramPhase> Items)
{
    public static ProgramPhases Of(IReadOnlyList<Phase> visible, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(visible);
        // @BR-f13-tien-do-hoc-vien-002: phase Nháp không bao giờ vào danh sách của học viên
        if (visible.Any(p => !StudentPhases.IsVisible(p)))
            throw new ArgumentException("Danh sách phase của học viên không được có phase Nháp.", nameof(visible));

        // @BR-f13-tien-do-hoc-vien-002 @BR-f13-tien-do-hoc-vien-003: theo ngày bắt đầu (rồi tên, Id — cùng thứ tự ListByStudentAsync); số = vị trí
        var ordered = visible.OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal).ThenBy(p => p.Id).ToList();
        var numbers = ordered.Select((p, i) => (p.Id, Number: i + 1)).ToDictionary(x => x.Id, x => x.Number);
        var live = ordered.FirstOrDefault(p => p.Status.IsLive());
        var items = ordered.Select(p => Item(p, numbers[p.Id], live, numbers, today)).ToList();

        // @BR-f13-tien-do-hoc-vien-001: ngày bắt đầu sớm nhất của phase Đang chạy / Tạm dừng / Đã kết thúc
        var start = ordered.Where(StudentPhases.HasContent).Select(p => (DateOnly?)p.StartDate).Min();
        return new ProgramPhases(start, items);
    }

    private static ProgramPhase Item(Phase p, int number, Phase? live, IReadOnlyDictionary<Guid, int> numbers, DateOnly today)
    {
        switch (p.Status)
        {
            case PhaseStatus.Ended:
                // @BR-f13-tien-do-hoc-vien-004: tới ngày kết thúc thực tế
                return new ProgramPhase(number, p, PhaseStage.Ended, p.StartDate, p.EndedOn, null, null, null, null, false);
            case PhaseStatus.Running:
            {
                var timeline = p.TimelineOn(today);
                // @BR-f13-tien-do-hoc-vien-006: qua ngày kết thúc dự kiến → số ngày quá hạn thay tuần hiện tại
                if (today > timeline.EndDate)
                    return new ProgramPhase(number, p, PhaseStage.Running, p.StartDate, timeline.EndDate, null,
                        today.DayNumber - timeline.EndDate.DayNumber, null, null, true);
                // @BR-f13-tien-do-hoc-vien-005: tuần hiện tại theo mốc tuần đã lùi theo tạm dừng
                return new ProgramPhase(number, p, PhaseStage.Running, p.StartDate, timeline.EndDate, timeline.WeekOf(today), null, null, null, true);
            }
            case PhaseStatus.Paused:
                // @BR-f13-tien-do-hoc-vien-007: ngày bắt đầu tạm dừng
                return new ProgramPhase(number, p, PhaseStage.Paused, p.StartDate, p.TimelineOn(today).EndDate, null, null, p.PausedSince, null, true);
            case PhaseStatus.Scheduled:
            {
                // @BR-f13-tien-do-hoc-vien-008: đã tới hẹn mà còn phase sống → bắt đầu khi phase đó kết thúc
                int? waits = live is not null && StudentPhases.WaitsForCurrent(p, live, today) ? numbers[live.Id] : null;
                return new ProgramPhase(number, p, PhaseStage.Scheduled, p.StartDate, null, null, null, null, waits, false);
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(p), p.Status, "Phase Nháp không có trong danh sách của học viên.");
        }
    }
}
```

- [x] **Step 4: Run test to verify it passes**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~ProgramPhasesTests"`
Expected: PASS (15 test case). Nếu `Publish(publishedOn, programHasRunning: true, …)` của `Scheduled` không ra `Scheduled` (chữ ký F06a), xem `StudentPhasesTests.Scheduled` và dùng đúng cách đó — không sửa Domain F06a.

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/ProgramPhases.cs backend/tests/Coaching.Domain.Tests/Plans/ProgramPhasesTests.cs
git commit -m "feat(domain): F13 T1 ProgramPhases — chương trình và các phase phía học viên

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 2: Domain — `WeeklyTrend` (6 tuần, giá trị tuần, nhận xét, làm tròn)

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/WeeklyTrend.cs`
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/WeeklyTrendTests.cs`

**Interfaces:**
- Consumes: `PhaseProgress(IReadOnlyList<WeekProgress> Weeks, PhaseSummary Summary)`, `WeekProgress(int Number, DateOnly From, DateOnly To, bool Partial, int DaysPassed, SessionCount Sessions, IReadOnlyList<MetricProgress> Metrics, IReadOnlyList<ExerciseVolume> Volume)`, `MetricProgress(TrackedMetric Metric, MetricTarget Target, decimal? Average, int Days)`, `TrackedMetric.Weight/Steps/Sleep` (F08, `PhaseProgressCalculator.cs`).
- Produces:
  - `public sealed record TrendWeek(int PhaseNumber, int Week, DateOnly From, decimal? Weight, decimal? Steps, decimal? Sleep)` + `decimal? ValueOf(TrackedMetric metric)`
  - `public sealed class WeeklyTrend` — `const int MaxWeeks = 6`; `static WeeklyTrend Of(IReadOnlyList<(int PhaseNumber, PhaseProgress Progress)> phases)`; `IReadOnlyList<TrendWeek> Weeks`; `string? Remark(TrackedMetric metric)`

**Owns:** `@BR-f13-tien-do-hoc-vien-010`, `@BR-f13-tien-do-hoc-vien-011`, `@BR-f13-tien-do-hoc-vien-012`, `@BR-f13-tien-do-hoc-vien-013`, `@BR-f13-tien-do-hoc-vien-014`, `@BR-f13-tien-do-hoc-vien-015` | `@ADR-f13-tien-do-hoc-vien-003`

- [x] **Step 1: Write the failing test**

`backend/tests/Coaching.Domain.Tests/Tracking/WeeklyTrendTests.cs`:

```csharp
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>F13 Task 2: xu hướng tuần dựng từ PhaseProgress của F08 (tuần đã bắt đầu, trung bình trên ngày có giá trị đã tính sẵn).</summary>
public sealed class WeeklyTrendTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static readonly PhaseSummary NoSummary = new(0, 0, new SessionCount(0, 0), [], []);

    /// <summary>Một tuần: số tuần, ngày đầu, và trung bình các chỉ số phase theo dõi (null = theo dõi nhưng không có ngày nào có giá trị).</summary>
    private static WeekProgress Week(int number, DateOnly from, params (TrackedMetric Metric, decimal? Average)[] metrics) =>
        new(number, from, from.AddDays(6), false, 7, new SessionCount(0, 0),
            metrics.Select(m => new MetricProgress(m.Metric, MetricTarget.None, m.Average, m.Average is null ? 0 : 1)).ToList(), []);

    private static PhaseProgress Phase(params WeekProgress[] weeks) => new(weeks, NoSummary);

    private static (int, PhaseProgress) P(int number, params WeekProgress[] weeks) => (number, Phase(weeks));

    // @BR-f13-tien-do-hoc-vien-010: 6 tuần gần nhất qua hai phase, theo thứ tự thời gian
    [Fact]
    public void BR010_Keeps_the_six_latest_weeks_across_phases()
    {
        var phase1 = P(1, Week(1, D(10, 6)), Week(2, D(10, 13)), Week(3, D(10, 20)), Week(4, D(10, 27)));
        var phase2 = P(2, Week(1, D(11, 10)), Week(2, D(11, 17)), Week(3, D(11, 24)));

        var trend = WeeklyTrend.Of([phase2, phase1]);

        Assert.Equal(["1/2", "1/3", "1/4", "2/1", "2/2", "2/3"], trend.Weeks.Select(w => $"{w.PhaseNumber}/{w.Week}"));
    }

    // @BR-f13-tien-do-hoc-vien-010: ít hơn 6 tuần → không thêm tuần trống; không có tuần → rỗng
    [Fact]
    public void BR010_Fewer_weeks_are_not_padded()
    {
        Assert.Equal(2, WeeklyTrend.Of([P(1, Week(1, D(11, 16)), Week(2, D(11, 23)))]).Weeks.Count);
        Assert.Empty(WeeklyTrend.Of([]).Weeks);
    }

    // @BR-f13-tien-do-hoc-vien-011: giá trị tuần = trung bình tuần của F08 (không tính lại)
    [Fact]
    public void BR011_Week_value_is_the_progress_average()
    {
        var trend = WeeklyTrend.Of([P(1, Week(2, D(11, 17), (TrackedMetric.Weight, 72.4m), (TrackedMetric.Steps, 9300m), (TrackedMetric.Sleep, 6.9m)))]);

        Assert.Equal(((decimal?)72.4m, (decimal?)9300m, (decimal?)6.9m), (trend.Weeks[0].Weight, trend.Weeks[0].Steps, trend.Weeks[0].Sleep));
    }

    // @BR-f13-tien-do-hoc-vien-012: phase không theo dõi chỉ số, hoặc tuần không có giá trị → tuần vẫn có, giá trị null
    [Fact]
    public void BR012_Untracked_or_empty_metric_keeps_the_week_without_value()
    {
        var trend = WeeklyTrend.Of([P(1, Week(1, D(11, 10), (TrackedMetric.Weight, null)))]);

        Assert.Equal(((decimal?)null, (decimal?)null), (trend.Weeks[0].Weight, trend.Weeks[0].Sleep));
    }

    // @BR-f13-tien-do-hoc-vien-013: tuần mang số phase và số tuần (kể cả tuần quá hạn T5)
    [Fact]
    public void BR013_Week_carries_phase_number_and_week_number()
    {
        var week = WeeklyTrend.Of([P(2, Week(5, D(12, 8)))]).Weeks.Single();

        Assert.Equal((2, 5), (week.PhaseNumber, week.Week));
    }

    // @BR-f13-tien-do-hoc-vien-014: chênh lệch tuần có giá trị đầu–cuối, số tuần cách nhau, không đánh giá
    [Theory]
    [InlineData(TrackedMetric.Weight, 73.8, 72.4, "Giảm 1,4 kg so với 5 tuần trước.")]
    [InlineData(TrackedMetric.Steps, 8900.0, 10840.0, "Tăng 1.940 bước so với 5 tuần trước.")]
    [InlineData(TrackedMetric.Sleep, 7.0, 7.0, "Không đổi so với 5 tuần trước.")]
    public void BR014_Remark_states_the_change_between_first_and_last_valued_weeks(TrackedMetric metric, double first, double last, string remark)
    {
        var weeks = new List<WeekProgress> { Week(1, D(10, 13), (metric, (decimal)first)) };
        weeks.AddRange(Enumerable.Range(2, 4).Select(n => Week(n, D(10, 13).AddDays(7 * (n - 1)), (metric, null))));
        weeks.Add(Week(6, D(11, 17), (metric, (decimal)last)));

        Assert.Equal(remark, WeeklyTrend.Of([P(1, [.. weeks])]).Remark(metric));
    }

    // @BR-f13-tien-do-hoc-vien-014: ít hơn hai tuần có giá trị → không có nhận xét
    [Fact]
    public void BR014_No_remark_with_fewer_than_two_valued_weeks()
    {
        var trend = WeeklyTrend.Of([P(1, Week(1, D(11, 10), (TrackedMetric.Weight, null)), Week(2, D(11, 17), (TrackedMetric.Weight, 72.4m)))]);

        Assert.Null(trend.Remark(TrackedMetric.Weight));
    }

    // @BR-f13-tien-do-hoc-vien-015: cân / ngủ 1 số lẻ, bước số nguyên, số 5 làm tròn ra xa 0
    [Fact]
    public void BR015_Values_are_rounded_away_from_zero()
    {
        var week = WeeklyTrend.Of([P(1, Week(2, D(11, 17), (TrackedMetric.Weight, 73.84m), (TrackedMetric.Steps, 9296.6m), (TrackedMetric.Sleep, 6.95m)))])
            .Weeks.Single();

        Assert.Equal(((decimal?)73.8m, (decimal?)9297m, (decimal?)7.0m), (week.Weight, week.Steps, week.Sleep));
    }
}
```

- [x] **Step 2: Run test to verify it fails**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~WeeklyTrendTests"`
Expected: FAIL — build error `The type or namespace name 'WeeklyTrend' could not be found`.

- [x] **Step 3: Write minimal implementation**

`backend/src/Coaching.Domain/Tracking/WeeklyTrend.cs`:

```csharp
using System.Globalization;

namespace Coaching.Domain.Tracking;

/// <summary>Một tuần của biểu đồ: số phase (BR-f13-tien-do-hoc-vien-013), số tuần, ngày đầu tuần; giá trị đã làm tròn, null = không có giá trị.</summary>
public sealed record TrendWeek(int PhaseNumber, int Week, DateOnly From, decimal? Weight, decimal? Steps, decimal? Sleep)
{
    public decimal? ValueOf(TrackedMetric metric) => metric switch
    {
        TrackedMetric.Weight => Weight,
        TrackedMetric.Steps => Steps,
        TrackedMetric.Sleep => Sleep,
        _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Biểu đồ học viên chỉ có cân nặng, bước, giấc ngủ."),
    };
}

/// <summary>
/// @ADR-f13-tien-do-hoc-vien-003: xu hướng tuần phía học viên — dựng trên PhaseProgress của F08 (PhaseProgressLoader), không tự tính trung bình
/// (NFR-f13-tien-do-hoc-vien-003). Làm tròn + câu nhận xét ghép ở đây (định dạng vi-VN cố định, không phụ thuộc ICU của máy chủ).
/// </summary>
public sealed class WeeklyTrend
{
    public const int MaxWeeks = 6;

    private static readonly NumberFormatInfo Vi = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = ".", NumberGroupSizes = [3] };

    private WeeklyTrend(IReadOnlyList<TrendWeek> weeks) => Weeks = weeks;

    public IReadOnlyList<TrendWeek> Weeks { get; }

    /// <summary>Mỗi phần tử: số "Phase n" (ProgramPhases) + tiến độ phase đó. Thứ tự vào không quan trọng.</summary>
    public static WeeklyTrend Of(IReadOnlyList<(int PhaseNumber, PhaseProgress Progress)> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        // @BR-f13-tien-do-hoc-vien-010: mọi tuần đã bắt đầu (PhaseProgressCalculator đã gồm tuần đang dở + tuần quá hạn), theo thời gian, 6 tuần cuối
        var weeks = phases
            .SelectMany(x => x.Progress.Weeks.Select(w => new TrendWeek(x.PhaseNumber, w.Number, w.From,
                // @BR-f13-tien-do-hoc-vien-011 @BR-f13-tien-do-hoc-vien-015: trung bình tuần F08, làm tròn cân/ngủ 1 số lẻ, bước số nguyên
                Round(AverageOf(w, TrackedMetric.Weight), 1), Round(AverageOf(w, TrackedMetric.Steps), 0), Round(AverageOf(w, TrackedMetric.Sleep), 1))))
            .OrderBy(w => w.From)
            .ThenBy(w => w.PhaseNumber)
            .ToList();
        return new WeeklyTrend(weeks.Skip(Math.Max(0, weeks.Count - MaxWeeks)).ToList());
    }

    /// <summary>
    /// @BR-f13-tien-do-hoc-vien-014: chênh lệch (trên giá trị đã làm tròn) giữa tuần có giá trị sớm nhất và muộn nhất, kèm số tuần cách nhau (theo vị trí
    /// trong biểu đồ); &lt; 2 tuần có giá trị → null. Không đánh giá.
    /// </summary>
    public string? Remark(TrackedMetric metric)
    {
        var valued = Weeks.Select((w, i) => (Index: i, Value: w.ValueOf(metric))).Where(x => x.Value is not null).ToList();
        if (valued.Count < 2)
            return null;
        var diff = valued[^1].Value!.Value - valued[0].Value!.Value;
        var tail = $"so với {valued[^1].Index - valued[0].Index} tuần trước.";
        if (diff == 0)
            return $"Không đổi {tail}";
        return $"{(diff < 0 ? "Giảm" : "Tăng")} {Format(Math.Abs(diff), metric)} {Unit(metric)} {tail}";
    }

    // @BR-f13-tien-do-hoc-vien-012: phase không theo dõi chỉ số → không có MetricProgress → null (tuần vẫn giữ chỗ)
    private static decimal? AverageOf(WeekProgress week, TrackedMetric metric) =>
        week.Metrics.FirstOrDefault(m => m.Metric == metric)?.Average;

    private static decimal? Round(decimal? value, int decimals) =>
        value is { } v ? Math.Round(v, decimals, MidpointRounding.AwayFromZero) : null;

    private static string Format(decimal value, TrackedMetric metric) =>
        metric == TrackedMetric.Steps ? value.ToString("#,0", Vi) : value.ToString("#,0.0", Vi);

    private static string Unit(TrackedMetric metric) => metric switch
    {
        TrackedMetric.Weight => "kg",
        TrackedMetric.Steps => "bước",
        _ => "giờ",
    };
}
```

- [x] **Step 4: Run test to verify it passes**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~WeeklyTrendTests"`
Expected: PASS (10 test).

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/WeeklyTrend.cs backend/tests/Coaching.Domain.Tests/Tracking/WeeklyTrendTests.cs
git commit -m "feat(domain): F13 T2 WeeklyTrend — 6 tuần gần nhất, làm tròn, nhận xét

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 3: Domain — `PhaseVersionInfo` + `PlanMilestones` (mốc phát hành, mốc phiên bản)

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/PhaseVersionInfo.cs`, `backend/src/Coaching.Domain/Plans/PlanMilestones.cs`
- Modify: `backend/src/Coaching.Domain/Plans/PhaseContentDiff.cs:40` (literal → hằng)
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PlanMilestonesTests.cs`

**Interfaces:**
- Consumes: `ProgramPhases`, `ProgramPhase`, `PhaseStage` (Task 1); `PhaseVersionStatus` (F06b).
- Produces:
  - `public sealed record PhaseVersionInfo(Guid PhaseId, int Number, DateOnly EffectiveDate, IReadOnlyList<string> Changes, PhaseVersionStatus Status, DateTimeOffset CreatedAt)`
  - `public enum MilestoneKind { Published, Changed }`
  - `public sealed record PlanMilestone(DateOnly EffectiveDate, MilestoneKind Kind, IReadOnlyList<string> Lines, DateTimeOffset? CreatedAt)`
  - `public static class PlanMilestones` — `const string GenericChange = "Cập nhật giáo án."`; `static IReadOnlyList<PlanMilestone> Of(ProgramPhases phases, IReadOnlyList<PhaseVersionInfo> versions)`
  - `PhaseContentDiff.OriginalMenuLine` (`public const string`, giá trị `"Chốt lại thực đơn gốc"`)

**Owns:** `@BR-f13-tien-do-hoc-vien-016`, `@BR-f13-tien-do-hoc-vien-017`, `@BR-f13-tien-do-hoc-vien-018`, `@BR-f13-tien-do-hoc-vien-019` | `@ADR-f13-tien-do-hoc-vien-004`

- [x] **Step 1: Write the failing test**

`backend/tests/Coaching.Domain.Tests/Plans/PlanMilestonesTests.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F13 Task 3: mốc thay đổi giáo án phía học viên. "Hôm nay" 23/11/2026.</summary>
public sealed class PlanMilestonesTests
{
    private static readonly DateOnly Today = D(11, 23);

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static DateTimeOffset At(DateOnly day, int hour = 8) => new(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.FromHours(7));

    private static Phase Running(string name, DateOnly start)
    {
        var phase = PhaseFixtures.Publishable(start, name: name);
        phase.Publish(start, programHasRunning: false, startToday: false);
        return phase;
    }

    private static Phase Ended(string name, DateOnly start, DateOnly endedOn)
    {
        var phase = Running(name, start);
        phase.End(endedOn, "Đạt mục tiêu");
        return phase;
    }

    private static PhaseVersionInfo V(Phase phase, int number, DateOnly effective, PhaseVersionStatus status, DateTimeOffset createdAt,
        params string[] changes) => new(phase.Id, number, effective, changes, status, createdAt);

    // @BR-f13-tien-do-hoc-vien-016: bản chờ / đang áp dụng / đã được thay là mốc; bản huỷ, không áp dụng không là mốc
    [Fact]
    public void BR016_Only_pending_and_applied_versions_after_the_first_are_milestones()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        var program = ProgramPhases.Of([phase], Today);

        var milestones = PlanMilestones.Of(program,
        [
            V(phase, 1, D(11, 10), PhaseVersionStatus.Applied, At(D(11, 10))),
            V(phase, 2, D(11, 20), PhaseVersionStatus.Applied, At(D(11, 19)), "Incline dumbbell press: 3 → 4 set"),
            V(phase, 3, D(11, 24), PhaseVersionStatus.Pending, At(D(11, 23)), "Machine shoulder press: 3 → 4 set"),
            V(phase, 4, D(11, 26), PhaseVersionStatus.Cancelled, At(D(11, 23)), "Bỏ buổi Legs"),
            V(phase, 5, D(11, 28), PhaseVersionStatus.NotApplied, At(D(11, 23)), "Thêm buổi Arms"),
        ]);

        Assert.Equal([D(11, 24), D(11, 20), D(11, 10)], milestones.Select(m => m.EffectiveDate));
        Assert.Equal([MilestoneKind.Changed, MilestoneKind.Changed, MilestoneKind.Published], milestones.Select(m => m.Kind));
    }

    // @BR-f13-tien-do-hoc-vien-016: phiên bản của phase không có trong danh sách (Nháp đã lọc) hoặc Đã lên lịch → không là mốc
    [Fact]
    public void BR016_Versions_of_phases_without_content_are_ignored()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        var program = ProgramPhases.Of([phase], Today);

        var milestones = PlanMilestones.Of(program, [new PhaseVersionInfo(Guid.NewGuid(), 2, D(11, 24), ["Lạ"], PhaseVersionStatus.Pending, At(Today))]);

        Assert.Equal([MilestoneKind.Published], milestones.Select(m => m.Kind));
    }

    // @BR-f13-tien-do-hoc-vien-017: ngày hiệu lực mới nhất trước, qua nhiều phase (phiên bản tạo đúng ngày bắt đầu phase đứng trước mốc phát hành
    // cùng ngày — F06b không cho hai phiên bản chờ/áp dụng cùng ngày hiệu lực)
    [Fact]
    public void BR017_Newest_effective_date_first_across_phases()
    {
        var phase1 = Ended("Accumulation 1", D(10, 13), D(11, 9));
        var phase2 = Running("Accumulation 2", D(11, 10));
        var program = ProgramPhases.Of([phase1, phase2], D(11, 28));

        var milestones = PlanMilestones.Of(program,
        [
            V(phase2, 2, D(11, 24), PhaseVersionStatus.Applied, At(D(11, 23)), "Machine shoulder press: 3 → 4 set"),
            V(phase2, 3, D(11, 28), PhaseVersionStatus.Pending, At(D(11, 27)), "Incline dumbbell press: 3 → 4 set"),
            V(phase2, 4, D(11, 10), PhaseVersionStatus.Applied, At(D(11, 10)), "Đổi mục tiêu"),
        ]);

        Assert.Equal(["Incline dumbbell press: 3 → 4 set", "Machine shoulder press: 3 → 4 set", "Đổi mục tiêu", "Phát hành phase 2: Accumulation 2.",
            "Phát hành phase 1: Accumulation 1."], milestones.Select(m => m.Lines[0]));
    }

    // @BR-f13-tien-do-hoc-vien-018: mỗi phase có nội dung có mốc phát hành ở ngày bắt đầu, kể cả khi chưa có phiên bản nào
    [Fact]
    public void BR018_Every_phase_with_content_has_a_published_milestone()
    {
        var phase = Running("Accumulation 2", D(11, 10));

        var milestone = PlanMilestones.Of(ProgramPhases.Of([phase], Today), []).Single();

        Assert.Equal((D(11, 10), MilestoneKind.Published, "Phát hành phase 1: Accumulation 2.", (DateTimeOffset?)null),
            (milestone.EffectiveDate, milestone.Kind, milestone.Lines.Single(), milestone.CreatedAt));
    }

    // @BR-f13-tien-do-hoc-vien-019: mốc phiên bản = dòng tóm tắt + thời điểm tạo; bỏ dòng thực đơn gốc; rỗng → "Cập nhật giáo án."
    [Fact]
    public void BR019_Changed_milestone_drops_the_original_menu_line()
    {
        var phase = Running("Accumulation 2", D(11, 10));
        var created = At(D(11, 23));

        var milestones = PlanMilestones.Of(ProgramPhases.Of([phase], Today),
        [
            V(phase, 2, D(11, 24), PhaseVersionStatus.Pending, created, PhaseContentDiff.OriginalMenuLine),
        ]);

        Assert.Equal(([PlanMilestones.GenericChange], (DateTimeOffset?)created), (milestones[0].Lines, milestones[0].CreatedAt));
    }
}
```

- [x] **Step 2: Run test to verify it fails**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PlanMilestonesTests"`
Expected: FAIL — build error `'PlanMilestones' could not be found` / `'PhaseContentDiff' does not contain a definition for 'OriginalMenuLine'`.

- [x] **Step 3: Write minimal implementation**

`backend/src/Coaching.Domain/Plans/PhaseContentDiff.cs` — thêm hằng ngay đầu class và thay literal ở dòng 40:

```csharp
    /// <summary>@ADR-f13-tien-do-hoc-vien-004: dòng tóm tắt về thực đơn gốc — phía học viên bỏ dòng này (NFR-f13-tien-do-hoc-vien-002).</summary>
    public const string OriginalMenuLine = "Chốt lại thực đơn gốc";
```

```csharp
        if (!SameOriginals(before.OriginalMeals, after.OriginalMeals))
            lines.Add(OriginalMenuLine);
```

`backend/src/Coaching.Domain/Plans/PhaseVersionInfo.cs`:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f13-tien-do-hoc-vien-004: phần meta của một phiên bản (không có Content, lý do, người tạo) — đọc bằng projection cho mốc thay đổi giáo án phía
/// học viên.
/// </summary>
public sealed record PhaseVersionInfo(Guid PhaseId, int Number, DateOnly EffectiveDate, IReadOnlyList<string> Changes, PhaseVersionStatus Status,
    DateTimeOffset CreatedAt);
```

`backend/src/Coaching.Domain/Plans/PlanMilestones.cs`:

```csharp
namespace Coaching.Domain.Plans;

public enum MilestoneKind
{
    Published,
    Changed,
}

/// <summary>Một mốc: ngày hiệu lực, loại, các dòng hiển thị; <see cref="CreatedAt"/> = thời điểm coach tạo phiên bản (null với mốc phát hành).</summary>
public sealed record PlanMilestone(DateOnly EffectiveDate, MilestoneKind Kind, IReadOnlyList<string> Lines, DateTimeOffset? CreatedAt);

/// <summary>@ADR-f13-tien-do-hoc-vien-004: mốc thay đổi giáo án của học viên — mốc phát hành mỗi phase có nội dung + mốc mỗi phiên bản sau Bản 1.</summary>
public static class PlanMilestones
{
    public const string GenericChange = "Cập nhật giáo án.";

    public static IReadOnlyList<PlanMilestone> Of(ProgramPhases phases, IReadOnlyList<PhaseVersionInfo> versions)
    {
        ArgumentNullException.ThrowIfNull(phases);
        ArgumentNullException.ThrowIfNull(versions);
        var withContent = phases.Items.Where(i => i.Stage != PhaseStage.Scheduled).ToList();
        var ids = withContent.Select(i => i.Phase.Id).ToHashSet();

        // @BR-f13-tien-do-hoc-vien-018: mốc phát hành ở ngày bắt đầu phase, có cả khi chưa có phiên bản nào; không nêu ngày coach phát hành
        var published = withContent.Select(i =>
            new PlanMilestone(i.Start, MilestoneKind.Published, [$"Phát hành phase {i.Number}: {i.Phase.Name}."], null));

        // @BR-f13-tien-do-hoc-vien-016: phiên bản sau Bản 1, đang chờ / đang áp dụng / đã được thay (Applied) của phase có nội dung
        var changed = versions
            .Where(v => ids.Contains(v.PhaseId) && v.Number > 1 && v.Status is PhaseVersionStatus.Pending or PhaseVersionStatus.Applied)
            .Select(v => new PlanMilestone(v.EffectiveDate, MilestoneKind.Changed, LinesOf(v.Changes), v.CreatedAt));

        // @BR-f13-tien-do-hoc-vien-017: ngày hiệu lực mới nhất trước; cùng ngày (chỉ phiên bản tạo đúng ngày bắt đầu) mốc phiên bản trước mốc phát hành
        return changed.Concat(published)
            .OrderByDescending(m => m.EffectiveDate)
            .ThenBy(m => m.Kind == MilestoneKind.Published ? 1 : 0)
            .ThenByDescending(m => m.CreatedAt)
            .ToList();
    }

    /// <summary>@BR-f13-tien-do-hoc-vien-019: bỏ dòng thực đơn gốc; không còn dòng nào → "Cập nhật giáo án."</summary>
    private static IReadOnlyList<string> LinesOf(IReadOnlyList<string> changes)
    {
        var lines = changes.Where(c => c != PhaseContentDiff.OriginalMenuLine).ToList();
        return lines.Count == 0 ? [GenericChange] : lines;
    }
}
```

- [x] **Step 4: Run test to verify it passes**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PlanMilestonesTests|FullyQualifiedName~PhaseContentDiffTests"`
Expected: PASS (5 test mới + test `PhaseContentDiffTests` cũ vẫn xanh).

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/PhaseVersionInfo.cs backend/src/Coaching.Domain/Plans/PlanMilestones.cs backend/src/Coaching.Domain/Plans/PhaseContentDiff.cs backend/tests/Coaching.Domain.Tests/Plans/PlanMilestonesTests.cs
git commit -m "feat(domain): F13 T3 PlanMilestones — mốc phát hành và mốc phiên bản phía học viên

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 4: `IPhaseRepository.ListVersionInfosAsync` — projection phiên bản không `Content`

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` (thêm method sau `ListByStudentAsync`)
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` (thêm method sau `ListByStudentAsync`)
- Modify: mọi fake `IPhaseRepository` trong test (tìm bằng `grep -rln ": IPhaseRepository" backend/tests`) — thêm method trả `[]` để build xanh
- Test: `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionInfoQueryTests.cs`

**Interfaces:**
- Consumes: `PhaseVersionInfo` (Task 3).
- Produces: `Task<IReadOnlyList<PhaseVersionInfo>> ListVersionInfosAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default)` trên `IPhaseRepository`.

**Owns:** `@ADR-f13-tien-do-hoc-vien-007`

- [x] **Step 1: Write the failing test**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionInfoQueryTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F13 Task 4: meta phiên bản theo phase, không nạp Content — @ADR-f13-tien-do-hoc-vien-007 (không schema mới, đọc PhaseVersions sẵn có).</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseVersionInfoQueryTests(ApiFactory factory)
{
    // @ADR-f13-tien-do-hoc-vien-007 NFR-f13-tien-do-hoc-vien-004: một truy vấn, chỉ phase được hỏi
    [Fact]
    public async Task ADR007_Lists_version_meta_of_the_requested_phases()
    {
        var admin = await factory.AdminClientAsync();
        var (_, studentId) = await Client.ClientRequests.StudentAsync(factory);
        var running = await Client.ClientRequests.RunningTodayAsync(factory, admin, studentId, "Accumulation 2");

        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPhaseRepository>();

        var infos = await repository.ListVersionInfosAsync([running.Id]);
        var none = await repository.ListVersionInfosAsync([Guid.NewGuid()]);

        var first = Assert.Single(infos);
        Assert.Equal((running.Id, 1, PhaseVersionStatus.Applied), (first.PhaseId, first.Number, first.Status));
        Assert.Equal([PhaseVersion.InitialReason], first.Changes);
        Assert.Empty(none);
    }
}
```

(`ClientRequests.RunningTodayAsync` phát hành qua API publish nên phase có Bản 1 với `Changes = [PhaseVersion.InitialReason]` — đã kiểm khi soát plan.)

- [x] **Step 2: Run test to verify it fails**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseVersionInfoQueryTests"`
Expected: FAIL — build error `'IPhaseRepository' does not contain a definition for 'ListVersionInfosAsync'`.

- [x] **Step 3: Write minimal implementation**

`backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` (sau `ListByStudentAsync`):

```csharp
    /// <summary>
    /// @ADR-f13-tien-do-hoc-vien-004 @ADR-f13-tien-do-hoc-vien-007: meta mọi phiên bản của các phase (không Content, lý do, người tạo) — không kiểm quyền,
    /// handler truyền đúng phase của học viên.
    /// </summary>
    Task<IReadOnlyList<PhaseVersionInfo>> ListVersionInfosAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default);
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` (sau `ListByStudentAsync`):

```csharp
    // @ADR-f13-tien-do-hoc-vien-007: projection trên bảng PhaseVersions sẵn có (FK PhaseId), không chọn cột Content JSON — NFR-f13-tien-do-hoc-vien-004
    public async Task<IReadOnlyList<PhaseVersionInfo>> ListVersionInfosAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default)
    {
        if (phaseIds.Count == 0)
            return [];
        return await db.Set<PhaseVersion>().AsNoTracking()
            .Where(v => phaseIds.Contains(v.PhaseId))
            .Select(v => new PhaseVersionInfo(v.PhaseId, v.Number, v.EffectiveDate, v.Changes, v.Status, v.CreatedAt))
            .ToListAsync(ct);
    }
```

Mỗi fake `IPhaseRepository` trong `backend/tests` (danh sách từ `grep -rln ": IPhaseRepository" backend/tests`):

```csharp
    public Task<IReadOnlyList<PhaseVersionInfo>> ListVersionInfosAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PhaseVersionInfo>>([]);
```

`Changes` có value converter JSON — chọn trong `Select` dịch được (đã kiểm khi soát plan).

- [x] **Step 4: Run test to verify it passes**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseVersionInfoQueryTests"`
Expected: PASS. Sau đó `dotnet build backend/Coaching.slnx` xanh (mọi fake đã có method).

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/IPhaseRepository.cs backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionInfoQueryTests.cs
git add $(grep -rln ": IPhaseRepository" backend/tests)
git commit -m "feat(api): F13 T4 ListVersionInfosAsync — meta phiên bản không Content

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 5: `GET /api/client/me/progress` — DTO, handler, controller, integration test

**Files:**
- Create: `backend/src/Coaching.Application/Client/MyProgressDtos.cs`, `backend/src/Coaching.Application/Client/Queries/GetMyProgress.cs`, `backend/src/Coaching.Api/Controllers/Client/MyProgressController.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs` (cạnh dòng `services.AddScoped<GetMyNutritionHandler>();`)
- Test: `backend/tests/Coaching.Api.IntegrationTests/Client/MyProgressApiTests.cs`

**Interfaces:**
- Consumes: `StudentPlanReader.LoadAsync(ct)` → `Result<StudentContext>` (`StudentContext(Student, Phases, Current, Upcoming, Today)`); `ProgramPhases.Of` (Task 1); `WeeklyTrend.Of/Remark/MaxWeeks` (Task 2); `PlanMilestones.Of` (Task 3); `IPhaseRepository.GetAsync(id, coachId, ct)`, `ListVersionInfosAsync` (Task 4); `PhaseProgressLoader.LoadAsync(ITrackingRepository, Phase, DateOnly, ct)` (F08, internal trong Application); `IClock.ToVietnamTime(DateTimeOffset)`.
- Produces:
  - `MyProgressDto(DateOnly Today, DateOnly? ProgramStart, IReadOnlyList<MyProgressPhaseDto> Phases, MyTrendDto Trend, IReadOnlyList<MyMilestoneDto> Milestones)`
  - `MyProgressPhaseDto(int Number, string Name, string Stage, DateOnly Start, DateOnly? End, int Weeks, int? Week, int? OverdueDays, DateOnly? PausedSince, int? WaitsForNumber, bool IsCurrent)`
  - `MyTrendDto(IReadOnlyList<MyTrendWeekDto> Weeks, MyTrendRemarksDto Remarks)`, `MyTrendWeekDto(int PhaseNumber, int Week, decimal? Weight, decimal? Steps, decimal? Sleep)`, `MyTrendRemarksDto(string? Weight, string? Steps, string? Sleep)`
  - `MyMilestoneDto(DateOnly EffectiveDate, string Kind, IReadOnlyList<string> Lines, DateOnly? CreatedOn)`
  - `GetMyProgressHandler.HandleAsync(CancellationToken)` → `Result<MyProgressDto>`; route `GET /api/client/me/progress`

**Owns:** `@ADR-f13-tien-do-hoc-vien-001`, `@ADR-f13-tien-do-hoc-vien-005` · `NFR-f13-tien-do-hoc-vien-001`, `NFR-f13-tien-do-hoc-vien-002`, `NFR-f13-tien-do-hoc-vien-003`, `NFR-f13-tien-do-hoc-vien-004`, `NFR-f13-tien-do-hoc-vien-005`

- [x] **Step 1: Write the failing test**

`backend/tests/Coaching.Api.IntegrationTests/Client/MyProgressApiTests.cs`:

```csharp
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Client;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F13 Task 5: GET /api/client/me/progress — cô lập, không lộ nội bộ, khớp số với tab tiến độ của coach.</summary>
[Collection(ApiCollection.Name)]
public sealed class MyProgressApiTests(ApiFactory factory)
{
    private const string Url = "/api/client/me/progress";

    private static async Task<(MyProgressDto Dto, string Json)> ReadAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, json);
        return (JsonSerializer.Deserialize<MyProgressDto>(json, JsonSerializerOptions.Web)!, json);
    }

    // @ADR-f13-tien-do-hoc-vien-001 NFR-f13-tien-do-hoc-vien-001: học viên A không thấy phase của B; coach → 403; chưa đăng nhập → 401
    [Fact]
    public async Task NFR001_Student_sees_only_own_progress_and_coaches_are_forbidden()
    {
        var admin = await factory.AdminClientAsync();
        var (studentA, idA) = await ClientRequests.StudentAsync(factory);
        var (_, idB) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, idA, "Accumulation A");
        await ClientRequests.RunningTodayAsync(factory, admin, idB, "Accumulation B");

        var (dto, _) = await ReadAsync(await studentA.GetAsync(Url));

        Assert.Equal(["Accumulation A"], dto.Phases.Select(p => p.Name));
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Url)).StatusCode);
    }

    // @ADR-f13-tien-do-hoc-vien-005 NFR-f13-tien-do-hoc-vien-002: JSON không có lý do / người sửa / số bản phiên bản, mục tiêu phase tiếp theo, phase Nháp
    [Fact]
    public async Task NFR002_Progress_json_has_no_internal_data()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await ClientRequests.StudentAsync(factory);
        var running = await ClientRequests.RunningTodayAsync(factory, admin, studentId, "Accumulation 2");
        await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Peak bí mật", PhaseLifecycleRequests.Today(factory).AddDays(60)));
        await ClientRequests.CreateVersionAsync(factory, running.Id, "vai trái mỏi ở set cuối");

        var (dto, json) = await ReadAsync(await student.GetAsync(Url));

        Assert.Contains(dto.Milestones, m => m.Kind == "Changed");
        // JSON escape tiếng Việt thành \uXXXX → so trên chuỗi đã giải mã (ClientRequests.Strings), tên property so trên JSON thô
        var strings = ClientRequests.Strings(json);
        Assert.DoesNotContain(strings, s => s.Contains("vai trái mỏi ở set cuối", StringComparison.Ordinal) || s.Contains("Peak bí mật", StringComparison.Ordinal));
        foreach (var property in new[] { "reason", "createdBy", "nextPhaseNote", "versionId", "\"number\":2" })
            Assert.DoesNotContain(property, json, StringComparison.OrdinalIgnoreCase);
    }

    // NFR-f13-tien-do-hoc-vien-003: trung bình tuần = số coach thấy ở tab tiến độ (cùng PhaseProgressLoader)
    [Fact]
    public async Task NFR003_Week_average_matches_the_coach_progress_tab()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await ClientRequests.StudentAsync(factory);
        var running = await ClientRequests.RunningTodayAsync(factory, admin, studentId, "Accumulation 2");
        var today = PhaseLifecycleRequests.Today(factory);
        await ClientRequests.CheckInWeightAsync(student, today, 72.6m);

        var (dto, _) = await ReadAsync(await student.GetAsync(Url));
        var coachJson = await (await admin.GetAsync($"/api/admin/students/{studentId}/phases/{running.Id}/progress")).Content.ReadAsStringAsync();
        var coachWeek = JsonDocument.Parse(coachJson).RootElement.GetProperty("weeks")[0].GetProperty("metrics")
            .EnumerateArray().Single(m => m.GetProperty("code").GetString() == "weight").GetProperty("average").GetDecimal();

        Assert.Equal(Math.Round(coachWeek, 1, MidpointRounding.AwayFromZero), dto.Trend.Weeks.Single().Weight);
    }

    // NFR-f13-tien-do-hoc-vien-004 NFR-f13-tien-do-hoc-vien-005: 10 phase vẫn trả nhanh (đo thô trong test, mục tiêu p95 < 500 ms); "today" theo giờ VN
    [Fact]
    public async Task NFR004_Ten_phases_respond_fast_and_today_is_vietnam_date()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.EndedPhasesAsync(factory, admin, studentId, count: 9, weeksEach: 1);
        await ClientRequests.RunningTodayAsync(factory, admin, studentId, "Phase 10");
        await student.GetAsync(Url); // làm nóng

        var watch = Stopwatch.StartNew();
        var (dto, _) = await ReadAsync(await student.GetAsync(Url));
        watch.Stop();

        Assert.Equal(10, dto.Phases.Count);
        Assert.Equal(PhaseLifecycleRequests.Today(factory), dto.Today);
        Assert.True(watch.ElapsedMilliseconds < 1500, $"{watch.ElapsedMilliseconds} ms"); // ngưỡng nới cho Testcontainers; p95 500 ms đo ở staging
    }
}
```

Helper thêm vào `backend/tests/Coaching.Api.IntegrationTests/Client/ClientRequests.cs` (cùng file, cuối class) — dựng theo đúng helper sẵn có trong file; tra chữ ký bằng `grep -n "public static" backend/tests/Coaching.Api.IntegrationTests/Client/ClientRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseRequests.cs`:

```csharp
    /// <summary>F13: phiên bản hiệu lực ngày mai (bản chờ) của phase Đang chạy, lý do <paramref name="reason"/> — sửa qua Domain như F11 (DB scope).</summary>
    public static async Task CreateVersionAsync(ApiFactory factory, Guid phaseId, string reason)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var phase = (await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId))!;
        var today = sp.GetRequiredService<IClock>().Today;
        phase.CreateVersion(phase.CaptureContent() with { Goal = "Bản 2 F13" }, today.AddDays(1), reason, today, Guid.NewGuid(),
            new DateTimeOffset(today.ToDateTime(new TimeOnly(8, 0)), TimeSpan.FromHours(7)));
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    /// <summary>F13: check-in cân nặng của chính học viên qua API học viên (F12).</summary>
    public static async Task CheckInWeightAsync(HttpClient student, DateOnly day, decimal kg)
    {
        var response = await student.PutAsJsonAsync($"/api/client/me/check-ins/{day:yyyy-MM-dd}", new { weightKg = kg });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    /// <summary>F13: <paramref name="count"/> phase Đã kết thúc liền nhau trước hôm nay, mỗi phase <paramref name="weeksEach"/> tuần (dựng bằng DB).</summary>
    public static async Task EndedPhasesAsync(ApiFactory factory, HttpClient admin, Guid studentId, int count, int weeksEach)
    {
        var today = PhaseLifecycleRequests.Today(factory);
        for (var i = count; i >= 1; i--)
        {
            var start = today.AddDays(-7 * weeksEach * i);
            var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command($"Phase {count - i + 1}", start, weeksEach));
            await PhaseRequests.SetStatusAsync(factory, draft.Id, "Ended"); // EndedOn = ngày bắt đầu + 7 × số tuần − 1
        }
    }
```

(`PhaseRequests.Command(name, start, weeks)`: dùng đúng chữ ký sẵn có — `grep -n "public static" backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseRequests.cs`. `SetStatusAsync(factory, id, "Ended")` tự đặt `EndedOn = Start + 7×Weeks − 1`. Thêm `using`: `System.Net.Http.Json`, `Coaching.Application.Abstractions`.)

- [x] **Step 2: Run test to verify it fails**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyProgressApiTests"`
Expected: FAIL — build error `The type or namespace name 'MyProgressDto' could not be found`.

- [x] **Step 3: Write minimal implementation**

`backend/src/Coaching.Application/Client/MyProgressDtos.cs`:

```csharp
namespace Coaching.Application.Client;

// @ADR-f13-tien-do-hoc-vien-005: DTO RIÊNG phía học viên — không có lý do, người sửa, số bản, Id phiên bản, mục tiêu phase, phase Nháp
// (NFR-f13-tien-do-hoc-vien-002). Ngày nghiệp vụ là DateOnly (JSON "yyyy-MM-dd"). Không property nào chứa "Note" (ClientDtoTests).

/// <summary>Stage = "Ended" | "Running" | "Paused" | "Scheduled".</summary>
public sealed record MyProgressPhaseDto(int Number, string Name, string Stage, DateOnly Start, DateOnly? End, int Weeks, int? Week, int? OverdueDays,
    DateOnly? PausedSince, int? WaitsForNumber, bool IsCurrent);

public sealed record MyTrendWeekDto(int PhaseNumber, int Week, decimal? Weight, decimal? Steps, decimal? Sleep);

public sealed record MyTrendRemarksDto(string? Weight, string? Steps, string? Sleep);

public sealed record MyTrendDto(IReadOnlyList<MyTrendWeekDto> Weeks, MyTrendRemarksDto Remarks);

/// <summary>Kind = "Published" | "Changed"; CreatedOn = ngày (giờ VN) coach tạo phiên bản, null với mốc phát hành.</summary>
public sealed record MyMilestoneDto(DateOnly EffectiveDate, string Kind, IReadOnlyList<string> Lines, DateOnly? CreatedOn);

/// <summary>GET /api/client/me/progress — ADR-f13-tien-do-hoc-vien-001.</summary>
public sealed record MyProgressDto(DateOnly Today, DateOnly? ProgramStart, IReadOnlyList<MyProgressPhaseDto> Phases, MyTrendDto Trend,
    IReadOnlyList<MyMilestoneDto> Milestones);
```

`backend/src/Coaching.Application/Client/Queries/GetMyProgress.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @ADR-f13-tien-do-hoc-vien-001: trang Tiến độ của học viên đang đăng nhập — một lần nạp StudentPlanReader (học viên theo token, bỏ phase Nháp,
/// NFR-f13-tien-do-hoc-vien-001), rồi chương trình + xu hướng + mốc.
/// </summary>
public sealed class GetMyProgressHandler(StudentPlanReader reader, IPhaseRepository phases, ITrackingRepository tracking, IClock clock)
{
    public async Task<Result<MyProgressDto>> HandleAsync(CancellationToken ct = default)
    {
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var today = context.Today; // NFR-f13-tien-do-hoc-vien-005: một "hôm nay" giờ VN cho cả request

        var program = ProgramPhases.Of(context.Phases, today);
        var withContent = program.Items.Where(i => i.Stage != PhaseStage.Scheduled).ToList();

        // NFR-f13-tien-do-hoc-vien-003: trung bình tuần qua đúng PhaseProgressLoader của F08; NFR-f13-tien-do-hoc-vien-004: dừng khi đủ 6 tuần
        var progress = new List<(int PhaseNumber, PhaseProgress Progress)>();
        var weeks = 0;
        foreach (var item in withContent.OrderByDescending(i => i.Start).ThenByDescending(i => i.Number))
        {
            if (weeks >= WeeklyTrend.MaxWeeks)
                break;
            if (await phases.GetAsync(item.Phase.Id, context.Student.CoachId, ct) is not { } phase)
                continue;
            var phaseProgress = await PhaseProgressLoader.LoadAsync(tracking, phase, today, ct);
            progress.Add((item.Number, phaseProgress));
            weeks += phaseProgress.Weeks.Count;
        }
        var trend = WeeklyTrend.Of(progress);

        // NFR-f13-tien-do-hoc-vien-004: meta phiên bản một truy vấn, không Content
        IReadOnlyList<PhaseVersionInfo> versions = withContent.Count == 0
            ? []
            : await phases.ListVersionInfosAsync(withContent.Select(i => i.Phase.Id).ToList(), ct);
        var milestones = PlanMilestones.Of(program, versions);

        return new MyProgressDto(today, program.ProgramStart,
            program.Items.Select(i => new MyProgressPhaseDto(i.Number, i.Phase.Name, i.Stage.ToString(), i.Start, i.End, i.Phase.Weeks, i.Week,
                i.OverdueDays, i.PausedSince, i.WaitsForNumber, i.IsCurrent)).ToList(),
            new MyTrendDto(trend.Weeks.Select(w => new MyTrendWeekDto(w.PhaseNumber, w.Week, w.Weight, w.Steps, w.Sleep)).ToList(),
                new MyTrendRemarksDto(trend.Remark(TrackedMetric.Weight), trend.Remark(TrackedMetric.Steps), trend.Remark(TrackedMetric.Sleep))),
            // @ADR-f13-tien-do-hoc-vien-005: chỉ ngày tạo (giờ VN), không người tạo, không số bản
            milestones.Select(m => new MyMilestoneDto(m.EffectiveDate, m.Kind.ToString(), m.Lines,
                m.CreatedAt is { } at ? DateOnly.FromDateTime(clock.ToVietnamTime(at).DateTime) : null)).ToList());
    }
}
```

`backend/src/Coaching.Api/Controllers/Client/MyProgressController.cs`:

```csharp
using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F13 — trang Tiến độ của học viên đang đăng nhập (StudentOnly; coach → 403). @ADR-f13-tien-do-hoc-vien-001. NFR-f13-tien-do-hoc-vien-001: không nhận
/// StudentId từ request.
/// </summary>
public sealed class MyProgressController(GetMyProgressHandler handler) : ClientControllerBase
{
    [HttpGet("~/api/client/me/progress")]
    [ProducesResponseType<MyProgressDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` (dòng mới cạnh `GetMyNutritionHandler`):

```csharp
        services.AddScoped<GetMyProgressHandler>(); // @ADR-f13-tien-do-hoc-vien-001
```

- [x] **Step 4: Run test to verify it passes**

Run (tuần tự):
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyProgressApiTests|FullyQualifiedName~ClientDtoTests"`

Expected: PASS (4 test mới + `ClientDtoTests` quét `MyProgressController` không có property "Note").

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Application/Client/MyProgressDtos.cs backend/src/Coaching.Application/Client/Queries/GetMyProgress.cs backend/src/Coaching.Api/Controllers/Client/MyProgressController.cs backend/src/Coaching.Application/DependencyInjection.cs backend/tests/Coaching.Api.IntegrationTests/Client/MyProgressApiTests.cs backend/tests/Coaching.Api.IntegrationTests/Client/ClientRequests.cs
git commit -m "feat(api): F13 T5 GET /api/client/me/progress — chương trình, xu hướng tuần, mốc giáo án

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 6: Acceptance `@api` — step bindings + tách tag living doc

**Files:**
- Create: `backend/tests/Coaching.Acceptance/Support/MyProgressApi.cs`, `backend/tests/Coaching.Acceptance/Steps/StudentProgressSteps.cs`
- Modify: `features/hoc-vien/tien-do/tien-do-hoc-vien.feature` (chỉ dòng tag)

**Interfaces:**
- Consumes: `MyPlanApi` (`Me`, `GetAsync(url)`, `SeedAsync(student, phase, start, weeks, sessions, status, …, endedOn, pausedOn)`, `CreateVersionAsync(phaseId, effective, change, reason)`, `CancelVersionAsync`, `Today`), `PhaseApi` (`IdOf`, `Phase`), `StudentApi` (`MoveClockToAsync`, `EnsureAsync`), `TrackingSeeder.CheckInAsync(studentId, date, CheckInValues)`, `PhaseLifecycleApi.FullSessions`, `StepText.ParseDate/VietnamTime`; binding sẵn có: "học viên Q đã đăng nhập", "hôm nay là Q theo giờ Việt Nam", "bây giờ là Q theo giờ Việt Nam", "học viên đó có phase Q đang chạy từ Q, N tuần" (DashboardSteps.cs:117), "học viên đó có phase Q bắt đầu Q, N tuần, đã kết thúc ngày Q", "học viên đó có phase Q đã lên lịch bắt đầu Q", "học viên đó chỉ có phase nháp Q", "phase Q đã tạm dừng từ Q", "phase Q đã tạm dừng từ Q và tiếp tục ngày Q", "phase Q đã kết thúc ngày Q", "học viên Q có phase Q đang chạy từ Q, N tuần" (PhaseLifecycleSteps.cs:53), "coach Q đã đăng nhập".
- Produces: `MyProgressApi` (`ViewAsync()`, `Last` : `MyProgressDto`, `LastJson`), bindings mới (danh sách Step 3).

**Owns:** — (chỉ test tự động cho BR/NFR đã có chủ)

- [x] **Step 1: Tách tag living doc**

Xoá dòng 1 `@ignore @chua-lam-f13` của `features/hoc-vien/tien-do/tien-do-hoc-vien.feature`; thêm dòng `    @ignore @chua-lam-f13` ngay TRÊN mỗi dòng `    @web` (6 scenario):

```bash
f=features/hoc-vien/tien-do/tien-do-hoc-vien.feature
sed -i '1{/^@ignore @chua-lam-f13$/d}' "$f"
awk '/^    @web$/ { print "    @ignore @chua-lam-f13" } { print }' "$f" > "$f.tmp" && mv "$f.tmp" "$f"
grep -c "@chua-lam-f13" "$f"   # Expected: 6
```

- [x] **Step 2: Run acceptance to verify it fails**

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual&FullyQualifiedName~TienDoHocVien"`
Expected: FAIL — các scenario `@api` báo step undefined (`missingOrPendingStepsOutcome: Error`), vd. `No matching step definition found for … "When học viên xem trang tiến độ"`.

- [x] **Step 3: Write the bindings**

Trước khi thêm, với mỗi câu dưới đây chạy `grep -rn "<đoạn đầu câu>" backend/tests/Coaching.Acceptance/Steps` — câu đã có binding thì KHÔNG thêm (tránh ambiguous). Nếu binding sẵn có thuộc ngữ cảnh khác ("học viên đó" của DashboardSteps không phải học viên đăng nhập web học viên — DashboardSteps.cs:117 dùng `dashboard.ThatStudent`), sửa binding sẵn có để khi `myPlan.HasMe` thì dựng cho `myPlan.Me` bằng `myPlan.SeedAsync(..., PhaseLifecycleApi.FullSessions, PhaseStatus.Running)`, giữ nguyên nhánh cũ.

`backend/tests/Coaching.Acceptance/Support/MyProgressApi.cs`:

```csharp
using System.Net;
using System.Text.Json;
using Coaching.Application.Client;

namespace Coaching.Acceptance.Support;

/// <summary>F13: GET /api/client/me/progress của học viên đăng nhập web học viên (MyPlanApi.Me).</summary>
public sealed class MyProgressApi(MyPlanApi myPlan)
{
    public const string Url = "/api/client/me/progress";

    public MyProgressDto Last { get; private set; } = default!;

    public string LastJson { get; private set; } = "";

    public HttpStatusCode? LastStatus { get; private set; }

    public async Task ViewAsync(string? fullName = null)
    {
        var response = await myPlan.GetAsync(Url, fullName);
        LastStatus = response.StatusCode;
        LastJson = await response.Content.ReadAsStringAsync();
        if (response.StatusCode == HttpStatusCode.OK)
            Last = JsonSerializer.Deserialize<MyProgressDto>(LastJson, JsonSerializerOptions.Web)!;
    }
}
```

`backend/tests/Coaching.Acceptance/Steps/StudentProgressSteps.cs`:

```csharp
using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F13 Task 6 — trang Tiến độ phía học viên (@api). BR-f13-tien-do-hoc-vien-001…019, NFR-f13-tien-do-hoc-vien-001…003. Dựng phase bằng MyPlanApi.SeedAsync
/// (DB, không lịch sử), phiên bản bằng MyPlanApi.CreateVersionAsync (hôm nay của scenario), check-in bằng TrackingSeeder.
/// </summary>
[Binding]
public sealed class StudentProgressSteps(MyPlanApi myPlan, MyProgressApi progress, PhaseApi phases, StudentApi students, TrackingSeeder tracking)
{
    private const string Q = @"""([^""]*)""";
    private const string Metrics = "(cân nặng|cân nặng và giấc ngủ|cân nặng, bước và giấc ngủ)";
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    private Guid? _lastVersion;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static decimal Number(string text) => decimal.Parse(text.Trim(), NumberStyles.Number, Vi);

    private static CheckInMetric Tracked(string text) => text switch
    {
        "cân nặng" => CheckInMetric.Weight,
        "cân nặng và giấc ngủ" => CheckInMetric.Weight | CheckInMetric.Sleep,
        _ => CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Sleep,
    };

    private static TrackedMetric MetricOf(string text) => text switch
    {
        "cân nặng" => TrackedMetric.Weight,
        "bước" => TrackedMetric.Steps,
        "giấc ngủ" => TrackedMetric.Sleep,
        _ => throw new ArgumentOutOfRangeException(nameof(text), text, null),
    };

    private static CheckInValues Weight(decimal kg) => new(kg, null, null, null, null, null);

    private static CheckInValues ValueOf(TrackedMetric metric, decimal value) => metric switch
    {
        TrackedMetric.Weight => Weight(value),
        TrackedMetric.Steps => new CheckInValues(null, (int)value, null, null, null, null),
        _ => new CheckInValues(null, null, value, null, null, null),
    };

    /// <summary>Mọi chuỗi trong JSON đã giải mã (JSON escape tiếng Việt thành \uXXXX) + tên property.</summary>
    private static IReadOnlyList<string> Texts(string json)
    {
        var all = new List<string>();
        void Walk(System.Text.Json.JsonElement e)
        {
            switch (e.ValueKind)
            {
                case System.Text.Json.JsonValueKind.Object:
                    foreach (var p in e.EnumerateObject()) { all.Add(p.Name); Walk(p.Value); }
                    break;
                case System.Text.Json.JsonValueKind.Array:
                    foreach (var x in e.EnumerateArray()) Walk(x);
                    break;
                case System.Text.Json.JsonValueKind.String:
                    all.Add(e.GetString()!);
                    break;
            }
        }
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Walk(doc.RootElement);
        return all;
    }

    private void AssertHidden(string text) =>
        Assert.DoesNotContain(Texts(progress.LastJson), s => s.Contains(text, StringComparison.OrdinalIgnoreCase));

    private Guid MeId => students.Ids[myPlan.Me];

    private MyProgressPhaseDto PhaseNamed(string name) => progress.Last.Phases.Single(p => p.Name == name);

    private static string Dm(DateOnly d) => d.ToString("dd/MM", CultureInfo.InvariantCulture);

    /// <summary>Nhãn phase như UI (tech-design §3 UI) — so với câu của feature.</summary>
    private static string Label(MyProgressPhaseDto p) => p.Stage switch
    {
        "Ended" => $"{Dm(p.Start)}–{Dm(p.End!.Value)}|Đã kết thúc",
        "Running" when p.OverdueDays is { } d => $"{Dm(p.Start)}–{Dm(p.End!.Value)}|Đang chạy, quá hạn {d} ngày",
        "Running" => $"{Dm(p.Start)}–{Dm(p.End!.Value)}|Đang chạy, tuần {p.Week}/{p.Weeks}",
        "Paused" => $"Tạm dừng từ {Dm(p.PausedSince!.Value)}",
        _ => p.WaitsForNumber is { } n ? $"Phase {p.Number}, khi phase {n} kết thúc" : $"Phase {p.Number}, từ {Dm(p.Start)}",
    };

    private static string Week(MyTrendWeekDto w) => $"P{w.PhaseNumber} T{w.Week}";

    private static string Show(TrackedMetric metric, decimal? value) => value is not { } v ? "–"
        : metric == TrackedMetric.Steps ? v.ToString("#,0", Vi) : v.ToString("#,0.0", Vi);

    // ---------- Given ----------

    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, theo dõi " + Metrics + "$")]
    public Task RunningTracking(string phase, string start, int weeks, string metrics) =>
        SeedTrackingAsync(phase, Date(start), weeks, metrics, PhaseStatus.Running, null);

    [Given("^học viên đó có phase " + Q + " bắt đầu " + Q + @", (\d+) tuần, theo dõi " + Metrics + ", đã kết thúc ngày " + Q + "$")]
    public Task EndedTracking(string phase, string start, int weeks, string metrics, string endedOn) =>
        SeedTrackingAsync(phase, Date(start), weeks, metrics, PhaseStatus.Ended, Date(endedOn));

    private async Task SeedTrackingAsync(string phase, DateOnly start, int weeks, string metrics, PhaseStatus status, DateOnly? endedOn)
    {
        var id = await myPlan.SeedAsync(myPlan.Me, phase, start, weeks, PhaseLifecycleApi.FullSessions, status, endedOn: endedOn);
        await myPlan.SetCheckInMetricsAsync(id, Tracked(metrics));
    }

    [Given("^học viên đó có phase " + Q + @" đang chạy từ " + Q + @", (\d+) tuần, mục tiêu phase tiếp theo " + Q + "$")]
    public async Task RunningWithNextNote(string phase, string start, int weeks, string note)
    {
        var id = await myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, PhaseLifecycleApi.FullSessions, PhaseStatus.Running);
        await myPlan.SetNextPhaseNoteAsync(id, note);
    }

    [Given("^học viên đó có phase nháp " + Q + " bắt đầu " + Q + "$")]
    public Task DraftStarting(string phase, string start) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), 4, PhaseLifecycleApi.FullSessions, PhaseStatus.Draft);

    [Given("^học viên đó chưa có phase nào$")]
    public Task NoPhase() => Task.CompletedTask; // học viên Background đã đăng nhập, chưa dựng phase

    [Given("^học viên đã check-in cân nặng ngày " + Q + " là ([\\d.,]+) kg$")]
    public Task CheckedInWeight(string date, string kg) =>
        tracking.CheckInAsync(MeId, Date(date), Weight(Number(kg)));

    [Given("^học viên đã check-in cân nặng ở tuần 2 của phase " + Q + ":$")]
    public async Task CheckedInWeights(string phase, DataTable table)
    {
        foreach (var row in table.Rows)
            await tracking.CheckInAsync(MeId, Date(row["ngay"]), Weight(Number(row["can_nang"])));
    }

    [Given("^học viên đã check-in (cân nặng|bước|giấc ngủ) ngày " + Q + " là ([\\d.,]+)$")]
    public Task CheckedInMetric(string metric, string date, string value) =>
        tracking.CheckInAsync(MeId, Date(date), ValueOf(MetricOf(metric), Number(value)));

    /// <summary>Tuần 2 của phase bắt đầu 10/11/2026 = 17/11…; mỗi giá trị một ngày liên tiếp.</summary>
    [Given("^học viên đã check-in (cân nặng|bước|giấc ngủ) ở tuần 2 lần lượt là (.+)$")]
    public async Task CheckedInWeekTwo(string metric, string values)
    {
        var day = new DateOnly(2026, 11, 17);
        foreach (var value in values.Split(';'))
        {
            await tracking.CheckInAsync(MeId, day, ValueOf(MetricOf(metric), Number(value)));
            day = day.AddDays(1);
        }
    }

    [Given("^coach đã tạo phiên bản giáo án của phase " + Q + " ngày " + Q + " hiệu lực từ " + Q + ", đổi " + Q + @" từ (\d+) lên (\d+) set(?:, lý do " + Q + ")?$")]
    public async Task CreatedVersion(string phase, string createdOn, string effective, string exercise, int from, int to, string? reason)
    {
        var now = myPlan.Now; // "hôm nay" của scenario — khôi phục sau khi tạo phiên bản ở ngày createdOn
        await students.MoveClockToAsync(StepText.VietnamTime(createdOn, 8, 0, 0));
        _lastVersion = await myPlan.CreateVersionAsync(phases.IdOf(phase), Date(effective),
            c => MyPlanApi.SetSets(c, exercise, from, to), string.IsNullOrEmpty(reason) ? "Kịch bản F13" : reason);
        await students.MoveClockToAsync(now);
    }

    [Given("^coach đã tạo phiên bản giáo án của phase " + Q + " ngày " + Q + " hiệu lực từ " + Q + ", chỉ chốt lại thực đơn gốc$")]
    public async Task CreatedOriginalMenuVersion(string phase, string createdOn, string effective)
    {
        var now = myPlan.Now;
        await students.MoveClockToAsync(StepText.VietnamTime(createdOn, 8, 0, 0));
        _lastVersion = await myPlan.PinOriginalMenuVersionAsync(phases.IdOf(phase), Date(effective));
        await students.MoveClockToAsync(now);
    }

    [Given("^coach đã huỷ phiên bản đó$")]
    public Task CancelledThatVersion() => myPlan.CancelVersionAsync(phases.IdOf(phases.Phase), _lastVersion!.Value);

    [Given("^hồ sơ học viên đó có ghi chú nội bộ " + Q + "$")]
    public Task InternalNote(string note) => myPlan.SetProfileNoteAsync(myPlan.Me, note);

    // ---------- When ----------

    [When("^học viên xem trang tiến độ$")]
    public Task View() => progress.ViewAsync();

    [When("^coach gọi chức năng tiến độ của học viên$")]
    public Task CoachCalls() => progress.ViewAsync(fullName: StudentApi.CoachSentinel);

    // ---------- Then ----------

    [Then("^học viên thấy " + Q + "$")]
    public void SeesProgramLine(string text) =>
        Assert.Equal(text, $"Chương trình bắt đầu {progress.Last.ProgramStart!.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.");

    [Then("^chương trình của học viên chưa có ngày bắt đầu$")]
    public void NoProgramStart() => Assert.Null(progress.Last.ProgramStart);

    [Then("^danh sách phase của học viên lần lượt là (.+)$")]
    public void PhasesAre(string names) =>
        Assert.Equal(StepText.Quoted(names), progress.Last.Phases.Select(p => p.Name));

    [Then("^danh sách phase của học viên chỉ có " + Q + "$")]
    public void OnlyPhase(string name) => Assert.Equal([name], progress.Last.Phases.Select(p => p.Name));

    [Then("^danh sách phase của học viên trống và học viên thấy " + Q + "$")]
    public void EmptyPhases(string _) => Assert.Empty(progress.Last.Phases);

    [Then("^dữ liệu tiến độ không chứa (.+)$")]
    public void JsonHasNo(string list)
    {
        foreach (var secret in StepText.Quoted(list))
            AssertHidden(secret);
        if (list.EndsWith("hay tên coach", StringComparison.Ordinal))
            AssertHidden(myPlan.CoachDisplayName);
    }

    [Then("^phase " + Q + " là " + Q + "$")]
    public void PhaseNumber(string name, string label) => Assert.Equal(label, $"Phase {PhaseNamed(name).Number}");

    [Then("^phase " + Q + " được nêu là " + Q + ", " + Q + "$")]
    public void PhaseRangeAndStatus(string name, string range, string status) => Assert.Equal($"{range}|{status}", Label(PhaseNamed(name)));

    [Then("^phase " + Q + " được nêu là " + Q + "$")]
    public void PhaseLabel(string name, string label) => Assert.Equal(label, Label(PhaseNamed(name)));

    [Then("^biểu đồ trung bình theo tuần lần lượt có (.+)$")]
    public void ChartWeeks(string labels) => Assert.Equal(StepText.Quoted(labels), progress.Last.Trend.Weeks.Select(Week));

    [Then("^cân nặng tuần " + Q + " trên biểu đồ là ([\\d,]+)$")]
    public void WeightOf(string week, string kg) =>
        Assert.Equal(Number(kg), progress.Last.Trend.Weeks.Single(w => Week(w) == week).Weight);

    [Then("^tuần cuối của biểu đồ là " + Q + " với cân nặng ([\\d,]+)$")]
    public void LastWeek(string week, string kg)
    {
        var last = progress.Last.Trend.Weeks[^1];
        Assert.Equal((week, (decimal?)Number(kg)), (Week(last), last.Weight));
    }

    [Then("^biểu đồ giấc ngủ có tuần (.+) không có giá trị$")]
    public void SleepEmpty(string labels)
    {
        foreach (var label in StepText.Quoted(labels))
            Assert.Null(progress.Last.Trend.Weeks.Single(w => Week(w) == label).Sleep);
    }

    [Then("^biểu đồ cân nặng có tuần " + Q + " không có giá trị và tuần " + Q + " là " + Q + "$")]
    public void WeightEmptyAndValue(string empty, string valued, string kg)
    {
        Assert.Null(progress.Last.Trend.Weeks.Single(w => Week(w) == empty).Weight);
        Assert.Equal(kg, Show(TrackedMetric.Weight, progress.Last.Trend.Weeks.Single(w => Week(w) == valued).Weight));
    }

    [Then("^tuần (\\d+) của phase " + Q + " trên biểu đồ là " + Q + "$")]
    public void WeekLabel(int week, string phase, string label) =>
        Assert.Contains(progress.Last.Trend.Weeks, w => w.PhaseNumber == PhaseNamed(phase).Number && w.Week == week && Week(w) == label);

    [Then("^nhận xét biểu đồ (cân nặng|bước|giấc ngủ) là " + Q + "$")]
    public void Remark(string metric, string text)
    {
        var r = progress.Last.Trend.Remarks;
        Assert.Equal(text, MetricOf(metric) switch { TrackedMetric.Weight => r.Weight, TrackedMetric.Steps => r.Steps, _ => r.Sleep });
    }

    [Then("^biểu đồ cân nặng không có nhận xét$")]
    public void NoWeightRemark() => Assert.Null(progress.Last.Trend.Remarks.Weight);

    [Then("^(cân nặng|bước|giấc ngủ) tuần " + Q + " trên biểu đồ là " + Q + "$")]
    public void ShownValue(string metric, string week, string shown)
    {
        var m = MetricOf(metric);
        var w = progress.Last.Trend.Weeks.Single(x => Week(x) == week);
        Assert.Equal(shown, Show(m, m switch { TrackedMetric.Weight => w.Weight, TrackedMetric.Steps => w.Steps, _ => w.Sleep }));
    }

    [Then("^thay đổi giáo án có mốc " + Q + " với " + Q + "$")]
    public void MilestoneWith(string date, string line) =>
        Assert.Contains(progress.Last.Milestones, m => $"Hiệu lực từ {Dm(m.EffectiveDate)}" == date && m.Lines.Contains(line));

    [Then("^thay đổi giáo án chỉ có mốc phát hành phase " + Q + "$")]
    public void OnlyPublished(string phase) =>
        Assert.Equal([$"Phát hành phase {PhaseNamed(phase).Number}: {phase}."], progress.Last.Milestones.SelectMany(m => m.Lines));

    [Then("^các mốc thay đổi giáo án lần lượt hiệu lực từ (.+)$")]
    public void MilestoneOrder(string dates) =>
        Assert.Equal(StepText.Quoted(dates), progress.Last.Milestones.Select(m => Dm(m.EffectiveDate)));

    [Then("^mốc đầu tiên của thay đổi giáo án có " + Q + "$")]
    public void FirstMilestone(string line) => Assert.Contains(line, progress.Last.Milestones[0].Lines);

    [Then("^mốc phát hành không nêu ngày coach phát hành$")]
    public void PublishedHasNoDate() => Assert.All(progress.Last.Milestones.Where(m => m.Kind == "Published"), m => Assert.Null(m.CreatedOn));

    [Then("^mốc " + Q + " nêu " + Q + " và " + Q + "$")]
    public void MilestoneLines(string date, string line, string edited)
    {
        var m = progress.Last.Milestones.Single(x => $"Hiệu lực từ {Dm(x.EffectiveDate)}" == date);
        Assert.Equal((true, edited), (m.Lines.Contains(line), $"Coach sửa {Dm(m.CreatedOn!.Value)}."));
    }

    [Then("^học viên không thấy lý do " + Q + ", tên coach hay số phiên bản$")]
    public void NoReason(string reason)
    {
        AssertHidden(reason);
        AssertHidden(myPlan.CoachDisplayName);
        Assert.DoesNotContain("\"number\":2", progress.LastJson, StringComparison.Ordinal);
    }

    [Then("^coach bị từ chối vì không phải học viên$")]
    public void CoachForbidden() => Assert.Equal(HttpStatusCode.Forbidden, progress.LastStatus);

    [Then("^cân nặng tuần " + Q + " trên biểu đồ là ([\\d,]+), bằng trung bình cân nặng tuần (\\d+) coach thấy ở tab tiến độ của phase " + Q + "$")]
    public async Task MatchesCoach(string week, string kg, int coachWeek, string phase)
    {
        var mine = progress.Last.Trend.Weeks.Single(w => Week(w) == week).Weight;
        var coach = await myPlan.CoachWeekWeightAsync(phases.IdOf(phase), coachWeek);
        Assert.Equal((Number(kg), Number(kg)), (mine!.Value, Math.Round(coach!.Value, 1, MidpointRounding.AwayFromZero)));
    }
}
```

Helper bổ sung vào `backend/tests/Coaching.Acceptance/Support/MyPlanApi.cs` (dùng `ChangePhaseAsync`, `ctx.Host.Services` sẵn có trong file):
- `public Task SetCheckInMetricsAsync(Guid phaseId, CheckInMetric metrics)` — đặt cột `CheckInMetrics` của phase + `Content.Metrics` của mọi phiên bản bằng `ExecuteUpdateAsync`/`ChangePhaseAsync` (theo cách F08 `PhaseTargetSteps` đặt chỉ số — `grep -rn "CheckInMetrics" backend/tests/Coaching.Acceptance/Support`).
- `public Task SetNextPhaseNoteAsync(Guid phaseId, string note)` — `ExecuteUpdateAsync(p => p.NextPhaseNote, note)`.
- `public Task SetProfileNoteAsync(string student, string note)` — tái dùng binding sẵn "học viên đó có ghi chú hồ sơ nội bộ Q" (StudentPlanSteps.cs:226): gọi đúng helper mà binding đó gọi.
- `public static PhaseContent SetSets(PhaseContent c, string exercise, int from, int to)` — đổi `Dose.Sets` của bài có `Snapshot.Name == exercise` (thêm bài vào buổi đầu tiên bằng `PlanExerciseApi.EnsureExerciseAsync` trước khi tạo phiên bản nếu buổi chưa có bài đó — làm trong `CreatedVersion` trước `CreateVersionAsync`, hai lần gọi `CreateVersionAsync` không được tạo hai bản cho một Given).
- `public Task<Guid> PinOriginalMenuVersionAsync(Guid phaseId, DateOnly effective)` — `ChangePhaseAsync((phase, coach) => phase.PinOriginalMenu())` rồi `CreateVersionAsync(phaseId, effective, c => c with { OriginalMeals = … })` theo đúng `OriginalMenuAndRevisionAsync` (dòng 279): phiên bản chỉ có `Changes == [PhaseContentDiff.OriginalMenuLine]`; kiểm bằng `Assert.Equal`.
- `public DateTimeOffset Now => ctx.Clock.GetUtcNow();` (đồng hồ giả của scenario — `MyPlanApi.Today` đang đọc cùng nguồn).
- `public string CoachDisplayName` — tên hiển thị coach seed (`grep -rn "DisplayName" backend/tests/Coaching.Acceptance/Support/StudentApi.cs`).
- `public async Task<decimal?> CoachWeekWeightAsync(Guid phaseId, int week)` — `GET /api/admin/students/{studentId}/phases/{phaseId}/progress` bằng client coach (`PhaseApi`), đọc `weeks[week-1].metrics[metric=="weight"].average`.
- `StudentApi.CoachSentinel` + nhánh trong `MyPlanApi.TokenAsync`: `fullName == CoachSentinel` → token coach (cách `When coach xem trang hôm nay dành cho học viên` ở StudentPlanSteps.cs:290 đang làm — dùng lại đúng cách đó thay cho sentinel nếu có helper sẵn).
- `StepText.Quoted(string)` — nếu chưa có: `Regex.Matches(text, "\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToList()`.

Đăng ký `MyProgressApi` như các Support khác (Reqnroll DI tự tạo theo constructor — không cần đăng ký nếu các Support khác không đăng ký; kiểm `grep -rn "RegisterTypeAs\|BeforeScenario" backend/tests/Coaching.Acceptance/Support/AcceptanceContext.cs`).

- [x] **Step 4: Run acceptance to verify it passes**

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: PASS — mọi scenario `@api` của `tien-do-hoc-vien.feature` xanh; 6 scenario `@web` bị bỏ qua (`@ignore`); không scenario cũ nào đỏ (không ambiguous step).

- [x] **Step 5: Commit**

```bash
git add backend/tests/Coaching.Acceptance/Support/MyProgressApi.cs backend/tests/Coaching.Acceptance/Steps/StudentProgressSteps.cs backend/tests/Coaching.Acceptance/Support/MyPlanApi.cs features/hoc-vien/tien-do/tien-do-hoc-vien.feature
git add backend/tests/Coaching.Acceptance/Support/StudentApi.cs backend/tests/Coaching.Acceptance/Support/StepText.cs backend/tests/Coaching.Acceptance/Steps/DashboardSteps.cs backend/tests/Coaching.Acceptance/Steps/StudentPlanSteps.cs   # chỉ file đã sửa
git commit -m "feat(api): F13 T6 acceptance @api trang Tiến độ học viên, tách tag living doc

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

(Dòng `git add` thứ hai: chỉ giữ file thực sự đổi — `git status --short` trước khi add.)

---

### Task 7: [UI] Model/API/format + dòng chương trình + dải thẻ phase (HvTienDo)

Màn: **HvTienDo — `/tien-do`** (tech-design §3 "Thiết kế giao diện (UI)", mục 1–2).

**Files:**
- Create: `frontend/projects/client/src/app/progress/my-progress.models.ts`, `my-progress.api.ts`, `my-progress.api.spec.ts`, `progress-format.ts`, `progress-format.spec.ts`
- Modify: `frontend/projects/client/src/app/progress/progress-page.component.ts`, `.html`, `.scss`, `.spec.ts`

**Interfaces:**
- Consumes: `GET /api/client/me/progress` (Task 5, JSON camelCase); `AuthService.apiUrl` (`@coaching/shared`).
- Produces (TS):
  - `MyProgress`, `MyProgressPhase`, `MyTrendWeek`, `MyTrend`, `MyMilestone`, `TrendMetric = 'weight' | 'steps' | 'sleep'`
  - `MyProgressApi.get(): Observable<MyProgress>`
  - `progress-format.ts`: `dm(iso)`, `programLine(start)`, `phaseLine(p)`, `phaseChip(p)` → `{ text: string; tone: 'ended' | 'running' | 'paused' } | null`
  - Component: signal `progress = signal<MyProgress | null>(null)`, `progressError = signal('')`

**Owns:** `@ADR-f13-tien-do-hoc-vien-006`

- [x] **Step 1: Write the failing test**

`frontend/projects/client/src/app/progress/progress-format.spec.ts`:

```ts
import { describe, expect, it } from 'vitest';
import { MyProgressPhase } from './my-progress.models';
import { phaseChip, phaseLine, programLine } from './progress-format';

const base: MyProgressPhase = {
  number: 2, name: 'Accumulation 2', stage: 'Running', start: '2026-11-10', end: '2026-12-07', weeks: 4, week: 2,
  overdueDays: null, pausedSince: null, waitsForNumber: null, isCurrent: true,
};

// @BR-f13-tien-do-hoc-vien-001 @BR-f13-tien-do-hoc-vien-004 … @BR-f13-tien-do-hoc-vien-008: câu chữ prototype HvTienDo
describe('progress-format (HvTienDo thẻ phase)', () => {
  it('dòng chương trình', () => expect(programLine('2026-10-13')).toBe('Chương trình bắt đầu 13/10/2026.'));
  it('phase đang chạy', () => {
    expect(phaseLine(base)).toBe('Phase 2, 10/11–07/12');
    expect(phaseChip(base)).toEqual({ text: 'Đang chạy, tuần 2/4', tone: 'running' });
  });
  it('phase quá hạn', () => expect(phaseChip({ ...base, week: null, overdueDays: 2 })!.text).toBe('Đang chạy, quá hạn 2 ngày'));
  it('phase tạm dừng', () => expect(phaseChip({ ...base, stage: 'Paused', week: null, pausedSince: '2026-11-20' })).toEqual({ text: 'Tạm dừng từ 20/11', tone: 'paused' }));
  it('phase đã kết thúc', () => {
    const ended = { ...base, number: 1, stage: 'Ended' as const, start: '2026-10-13', end: '2026-11-09', week: null, isCurrent: false };
    expect(phaseLine(ended)).toBe('Phase 1, 13/10–09/11');
    expect(phaseChip(ended)).toEqual({ text: 'Đã kết thúc', tone: 'ended' });
  });
  it('phase đã lên lịch', () => {
    const scheduled = { ...base, number: 3, stage: 'Scheduled' as const, start: '2026-12-08', end: null, week: null, isCurrent: false };
    expect(phaseLine(scheduled)).toBe('Phase 3, từ 08/12');
    expect(phaseLine({ ...scheduled, waitsForNumber: 2 })).toBe('Phase 3, khi phase 2 kết thúc');
    expect(phaseChip(scheduled)).toBeNull();
  });
});
```

`frontend/projects/client/src/app/progress/my-progress.api.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { MyProgressApi } from './my-progress.api';

describe('MyProgressApi', () => {
  // @ADR-f13-tien-do-hoc-vien-001: một GET, không studentId
  it('gọi GET /api/client/me/progress', () => {
    TestBed.configureTestingModule({
      providers: [{ provide: APP_CONFIG, useValue: { apiBaseUrl: '' } }, { provide: CLIENT_APP, useValue: 'client' }, provideHttpClient(), provideHttpClientTesting()],
    });
    const http = TestBed.inject(HttpTestingController);
    let done = false;
    TestBed.inject(MyProgressApi).get().subscribe(() => (done = true));
    const req = http.expectOne('/api/client/me/progress');
    expect(req.request.method).toBe('GET');
    req.flush({ today: '2026-11-23', programStart: null, phases: [], trend: { weeks: [], remarks: { weight: null, steps: null, sleep: null } }, milestones: [] });
    expect(done).toBe(true);
    http.verify();
  });
});
```

Thêm vào `progress-page.component.spec.ts` (trong `describe` sẵn có; hàm `render` sẵn có flush `/api/client/me/reviews` + `/phase-conclusions` — mở rộng để flush thêm `/api/client/me/progress` với tham số `progress` mặc định `EMPTY_PROGRESS`, mọi test cũ truyền mặc định):

```ts
const EMPTY_PROGRESS = { today: '2026-11-23', programStart: null, phases: [], trend: { weeks: [], remarks: { weight: null, steps: null, sleep: null } }, milestones: [] };
const PROGRESS = {
  ...EMPTY_PROGRESS,
  programStart: '2026-10-13',
  phases: [
    { number: 1, name: 'Accumulation 1', stage: 'Ended', start: '2026-10-13', end: '2026-11-09', weeks: 4, week: null, overdueDays: null, pausedSince: null, waitsForNumber: null, isCurrent: false },
    { number: 2, name: 'Accumulation 2', stage: 'Running', start: '2026-11-10', end: '2026-12-07', weeks: 4, week: 2, overdueDays: null, pausedSince: null, waitsForNumber: null, isCurrent: true },
    { number: 3, name: 'Intensification', stage: 'Scheduled', start: '2026-12-08', end: null, weeks: 4, week: null, overdueDays: null, pausedSince: null, waitsForNumber: null, isCurrent: false },
  ],
};

// @BR-f13-tien-do-hoc-vien-001 @BR-f13-tien-do-hoc-vien-002 @BR-f13-tien-do-hoc-vien-008: dòng chương trình + ba thẻ phase
it('hiện dòng chương trình và thẻ các phase', () => {
  const el = render(LIST, [], PROGRESS);
  expect(el.querySelector('header p')!.textContent).toBe('Chương trình bắt đầu 13/10/2026.');
  const cards = [...el.querySelectorAll('ol[aria-label="Các phase"] > li')].map((li) => li.textContent!.replace(/\s+/g, ' ').trim());
  expect(cards).toEqual(['Phase 1, 13/10–09/11 Accumulation 1 Đã kết thúc', 'Phase 2, 10/11–07/12 Accumulation 2 Đang chạy, tuần 2/4', 'Phase 3, từ 08/12 Intensification']);
  expect(el.querySelector('ol[aria-label="Các phase"] > li.current')!.textContent).toContain('Accumulation 2');
});

// @BR-f13-tien-do-hoc-vien-009: chưa có phase → câu coach đang chuẩn bị, không dòng chương trình
it('chưa có phase → "Coach đang chuẩn bị giáo án."', () => {
  const el = render(LIST, [], EMPTY_PROGRESS);
  expect(el.querySelector('header p')).toBeNull();
  expect(el.querySelector('ol[aria-label="Các phase"]')).toBeNull();
  expect(el.textContent).toContain('Coach đang chuẩn bị giáo án.');
});
```

(`render(list, conclusions, progress = EMPTY_PROGRESS)`: thêm `http.expectOne('/api/client/me/progress').flush(progress)` cạnh hai `expectOne` cũ.)

- [x] **Step 2: Run test to verify it fails**

Run: `cd frontend && npx ng test client --watch=false --include="**/progress/*.spec.ts"`
Expected: FAIL — `Cannot find module './progress-format'` / `./my-progress.api`.

- [x] **Step 3: Write minimal implementation**

`frontend/projects/client/src/app/progress/my-progress.models.ts`:

```ts
/** GET /api/client/me/progress — @ADR-f13-tien-do-hoc-vien-005: không lý do / người sửa / số bản phiên bản. Ngày `yyyy-MM-dd`. */
export type PhaseStage = 'Ended' | 'Running' | 'Paused' | 'Scheduled';

export interface MyProgressPhase {
  number: number;
  name: string;
  stage: PhaseStage;
  start: string;
  end: string | null;
  weeks: number;
  week: number | null;
  overdueDays: number | null;
  pausedSince: string | null;
  waitsForNumber: number | null;
  isCurrent: boolean;
}

export type TrendMetric = 'weight' | 'steps' | 'sleep';

export interface MyTrendWeek {
  phaseNumber: number;
  week: number;
  weight: number | null;
  steps: number | null;
  sleep: number | null;
}

export interface MyTrend {
  weeks: MyTrendWeek[];
  remarks: Record<TrendMetric, string | null>;
}

export interface MyMilestone {
  effectiveDate: string;
  kind: 'Published' | 'Changed';
  lines: string[];
  createdOn: string | null;
}

export interface MyProgress {
  today: string;
  programStart: string | null;
  phases: MyProgressPhase[];
  trend: MyTrend;
  milestones: MyMilestone[];
}
```

`frontend/projects/client/src/app/progress/my-progress.api.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { MyProgress } from './my-progress.models';

/** @ADR-f13-tien-do-hoc-vien-001: trang Tiến độ của học viên đang đăng nhập — không gửi studentId (NFR-f13-tien-do-hoc-vien-001). */
@Injectable({ providedIn: 'root' })
export class MyProgressApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  get(): Observable<MyProgress> {
    return this.http.get<MyProgress>(this.auth.apiUrl('/api/client/me/progress'));
  }
}
```

`frontend/projects/client/src/app/progress/progress-format.ts`:

```ts
import { MyProgressPhase } from './my-progress.models';

/** `yyyy-MM-dd` → `dd/MM`. */
export const dm = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
const dmy = (iso: string) => `${dm(iso)}/${iso.slice(0, 4)}`;

/** @BR-f13-tien-do-hoc-vien-001 — chương trình không có tên (spec OQ-03). */
export const programLine = (start: string) => `Chương trình bắt đầu ${dmy(start)}.`;

/** Dòng nhỏ của thẻ phase (prototype "Phase 1, 13/10–09/11", "Phase 3, từ 08/12"); chờ phase hiện tại *(suy ra)*. */
export function phaseLine(p: MyProgressPhase): string {
  if (p.stage === 'Scheduled') {
    // @BR-f13-tien-do-hoc-vien-008
    return p.waitsForNumber != null ? `Phase ${p.number}, khi phase ${p.waitsForNumber} kết thúc` : `Phase ${p.number}, từ ${dm(p.start)}`;
  }
  // @BR-f13-tien-do-hoc-vien-004 @BR-f13-tien-do-hoc-vien-005
  return `Phase ${p.number}, ${dm(p.start)}–${dm(p.end!)}`;
}

export interface PhaseChip { text: string; tone: 'ended' | 'running' | 'paused' }

/** Chip trạng thái; phase Đã lên lịch không có chip (prototype). */
export function phaseChip(p: MyProgressPhase): PhaseChip | null {
  switch (p.stage) {
    case 'Ended': return { text: 'Đã kết thúc', tone: 'ended' };
    // @BR-f13-tien-do-hoc-vien-006 @BR-f13-tien-do-hoc-vien-005
    case 'Running': return { text: p.overdueDays != null ? `Đang chạy, quá hạn ${p.overdueDays} ngày` : `Đang chạy, tuần ${p.week}/${p.weeks}`, tone: 'running' };
    // @BR-f13-tien-do-hoc-vien-007 — màu *(suy ra)*, tech-design OQ-01
    case 'Paused': return { text: `Tạm dừng từ ${dm(p.pausedSince!)}`, tone: 'paused' };
    default: return null;
  }
}
```

`progress-page.component.ts` — thêm import + state + nạp (giữ nguyên phần F09):

```ts
import { MyProgressApi } from './my-progress.api';
import { MyProgress } from './my-progress.models';
import { phaseChip, phaseLine, programLine } from './progress-format';

const PROGRESS_FAILED = 'Không tải được tiến độ. Thử lại sau.'; // *(suy ra)*
```

```ts
  // F13 (HvTienDo phần còn lại) — @ADR-f13-tien-do-hoc-vien-001: một lần gọi /api/client/me/progress; lỗi không che phần F09
  readonly progress = signal<MyProgress | null>(null);
  readonly progressError = signal('');
  readonly program = computed(() => { const s = this.progress()?.programStart; return s ? programLine(s) : ''; });
  readonly phaseCards = computed(() => (this.progress()?.phases ?? []).map((p) => ({
    key: `${p.number}`, line: phaseLine(p), name: p.name, chip: phaseChip(p), current: p.isCurrent, scheduled: p.stage === 'Scheduled',
  })));
```

Trong `constructor()` (sau hai lời gọi F09):

```ts
    inject(MyProgressApi).get().pipe(takeUntilDestroyed()).subscribe({
      next: (p) => this.progress.set(p),
      error: (err: HttpErrorResponse) => this.progressError.set(problemText(err, PROGRESS_FAILED)),
    });
```

Sửa doc comment class: bỏ câu "thẻ phase, biểu đồ, thay đổi giáo án ngoài phạm vi", thêm `F13: dòng chương trình, thẻ phase (Task 7), biểu đồ (Task 8), thay đổi giáo án (Task 9). @ADR-f13-tien-do-hoc-vien-006`.

`progress-page.component.html` — thay dòng `<header class="head"><h1>Tiến độ</h1></header>` bằng:

```html
<header class="head">
  <h1>Tiến độ</h1>
  @if (program()) { <p class="sub">{{ program() }}</p> }
</header>
@if (progressError()) { <p role="alert" class="err">{{ progressError() }}</p> }
@if (progress(); as pr) {
  @if (phaseCards().length) {
    <ol aria-label="Các phase" class="phases">
      @for (c of phaseCards(); track c.key) {
        <li [class.current]="c.current" [class.scheduled]="c.scheduled">
          <span class="pl">{{ c.line }}</span><span class="pn">{{ c.name }}</span>
          @if (c.chip) { <span class="pc" [class]="'pc ' + c.chip.tone">{{ c.chip.text }}</span> }
        </li>
      }
    </ol>
  } @else {
    <!-- @BR-f13-tien-do-hoc-vien-009 *(suy ra — prototype không có trạng thái rỗng)* -->
    <p class="empty">Coach đang chuẩn bị giáo án.</p>
  }
}
```

`progress-page.component.scss` — thêm (giá trị nguyên văn từ tpl HvTienDo):

```scss
// F13 — @ADR-f13-tien-do-hoc-vien-006: giá trị lấy từ tpl prototype HvTienDo
.sub { margin: 0; font-size: 14px; color: var(--ink2); }
.phases {
  margin: 0; padding: 0; list-style: none; display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 10px;
  li {
    background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px;
    display: flex; flex-direction: column; gap: 4px;
    .pl { font-size: 12px; color: var(--muted); }
    .pn { font-weight: 600; font-size: 16px; }
    .pc { align-self: flex-start; border-radius: 999px; padding: 3px 10px; font-size: 12px; font-weight: 600; }
    .pc.ended { background: var(--pausedBg); color: var(--ink2); }
    .pc.running { background: var(--primary); color: var(--onPrimary); }
    .pc.paused { background: var(--warnBg); color: var(--warn); } // *(suy ra)* tech-design OQ-01
    &.current { background: var(--soft); border: 1.5px solid var(--primary); .pl { color: var(--navInk); } }
    &.scheduled { background: transparent; border: 1px dashed var(--dashed); color: var(--ink2); .pl { color: inherit; } }
  }
}
```

- [x] **Step 4: Run test to verify it passes**

Run: `cd frontend && npx ng test client --watch=false --include="**/progress/*.spec.ts"`
Expected: PASS (spec cũ F09 + spec mới). Rồi `npx tsc -p projects/client/tsconfig.app.json --noEmit` sạch.

- [x] **Step 5: Commit**

```bash
git add frontend/projects/client/src/app/progress/
git commit -m "feat(client-web): F13 T7 Tiến độ — dòng chương trình, thẻ các phase

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 8: [UI] Khối "Trung bình theo tuần" (HvTienDo)

Màn: **HvTienDo — `/tien-do`** (tech-design §3 UI, mục 3).

**Files:**
- Modify: `frontend/projects/client/src/app/progress/progress-format.ts`, `progress-format.spec.ts`, `progress-page.component.{ts,html,scss,spec.ts}`

**Interfaces:**
- Consumes: `MyProgress.trend` (Task 7 model).
- Produces: `METRICS: { key: TrendMetric; label: string }[]`, `formatValue(metric, v)`, `barHeights(values)`, `weekLabel(w)`; component signals `metric = signal<TrendMetric>('weight')`, `chart` (computed).

**Owns:** —

- [ ] **Step 1: Write the failing test**

Thêm vào `progress-format.spec.ts`:

```ts
import { barHeights, formatValue, weekLabel } from './progress-format';

// @ADR-f13-tien-do-hoc-vien-006 @BR-f13-tien-do-hoc-vien-015: định dạng vi-VN + chiều cao cột 15 + (v − min)/(max − min) × 70 %
describe('progress-format (biểu đồ)', () => {
  it('định dạng số', () => {
    expect(formatValue('weight', 73.8)).toBe('73,8');
    expect(formatValue('sleep', 7)).toBe('7,0');
    expect(formatValue('steps', 9297)).toBe('9.297');
    expect(formatValue('weight', null)).toBe('–');
  });
  it('chiều cao cột', () => {
    expect(barHeights([72, null, 74, 73])).toEqual([15, null, 85, 50]);
    expect(barHeights([7, 7])).toEqual([50, 50]);
  });
  it('nhãn tuần', () => expect(weekLabel({ phaseNumber: 2, week: 2, weight: null, steps: null, sleep: null })).toBe('P2 T2'));
});
```

Thêm vào `progress-page.component.spec.ts`:

```ts
const TREND = {
  ...EMPTY_PROGRESS,
  trend: {
    weeks: [
      { phaseNumber: 1, week: 1, weight: 73.8, steps: 8900, sleep: null },
      { phaseNumber: 2, week: 2, weight: 72.4, steps: 10840, sleep: 7.1 },
    ],
    remarks: { weight: 'Giảm 1,4 kg so với 1 tuần trước.', steps: 'Tăng 1.940 bước so với 1 tuần trước.', sleep: null },
  },
};

// @BR-f13-tien-do-hoc-vien-010 @BR-f13-tien-do-hoc-vien-012 @BR-f13-tien-do-hoc-vien-013 @BR-f13-tien-do-hoc-vien-014: cột, nhãn, nhận xét, đổi chỉ số
it('biểu đồ trung bình theo tuần', () => {
  const fixture = renderFixture(LIST, [], TREND);
  const el: HTMLElement = fixture.nativeElement;
  const sec = el.querySelector('section[aria-labelledby="h-chart"]')!;
  expect([...sec.querySelectorAll('.lbl span')].map((s) => s.textContent)).toEqual(['P1 T1', 'P2 T2']);
  expect([...sec.querySelectorAll('.bar .v')].map((s) => s.textContent)).toEqual(['73,8', '72,4']);
  expect(sec.querySelector('.note')!.textContent).toBe('Giảm 1,4 kg so với 1 tuần trước.');
  (sec.querySelectorAll('[role="tab"]')[2] as HTMLButtonElement).click();
  fixture.detectChanges();
  expect([...sec.querySelectorAll('.bar .v')].map((s) => s.textContent)).toEqual(['–', '7,1']);
  expect(sec.querySelector('.note')).toBeNull();
  expect(sec.querySelectorAll('[role="tab"]')[2].getAttribute('aria-selected')).toBe('true');
});

it('chưa có tuần → câu trống', () => {
  const el = render(LIST, [], EMPTY_PROGRESS);
  expect(el.querySelector('section[aria-labelledby="h-chart"]')!.textContent).toContain('Chưa có tuần tập nào để vẽ biểu đồ.');
});
```

(`renderFixture` = biến thể của `render` trả `fixture` thay vì `nativeElement`; viết `render` gọi `renderFixture(...).nativeElement`.)

- [ ] **Step 2: Run test to verify it fails**

Run: `cd frontend && npx ng test client --watch=false --include="**/progress/*.spec.ts"`
Expected: FAIL — `barHeights is not a function` / không tìm thấy `section[aria-labelledby="h-chart"]`.

- [ ] **Step 3: Write minimal implementation**

Thêm vào `progress-format.ts`:

```ts
import { MyTrendWeek, TrendMetric } from './my-progress.models';

/** Thứ tự tab của prototype: Cân nặng, Bước, Giấc ngủ. */
export const METRICS: { key: TrendMetric; label: string }[] = [
  { key: 'weight', label: 'Cân nặng' }, { key: 'steps', label: 'Bước' }, { key: 'sleep', label: 'Giấc ngủ' },
];

const ONE_DECIMAL = new Intl.NumberFormat('vi-VN', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
const INTEGER = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 });

/** @BR-f13-tien-do-hoc-vien-015: server đã làm tròn; ở đây chỉ định dạng. Không giá trị → "–" *(suy ra)*. */
export const formatValue = (metric: TrendMetric, v: number | null) =>
  v == null ? '–' : metric === 'steps' ? INTEGER.format(v) : ONE_DECIMAL.format(v);

/** @ADR-f13-tien-do-hoc-vien-006: % chiều cao cột; min = max → 50 %; null giữ null (không cột). */
export function barHeights(values: (number | null)[]): (number | null)[] {
  const vals = values.filter((v): v is number => v != null);
  const min = Math.min(...vals);
  const max = Math.max(...vals);
  return values.map((v) => (v == null ? null : max === min ? 50 : Math.round(15 + ((v - min) / (max - min)) * 70)));
}

/** @BR-f13-tien-do-hoc-vien-013 */
export const weekLabel = (w: MyTrendWeek) => `P${w.phaseNumber} T${w.week}`;
```

`progress-page.component.ts` — thêm:

```ts
import { TrendMetric } from './my-progress.models';
import { METRICS, barHeights, formatValue, weekLabel } from './progress-format';
```

```ts
  protected readonly metrics = METRICS;
  readonly metric = signal<TrendMetric>('weight');
  readonly chart = computed(() => {
    const trend = this.progress()?.trend;
    const m = this.metric();
    const weeks = trend?.weeks ?? [];
    const values = weeks.map((w) => w[m]);
    const heights = barHeights(values);
    const label = METRICS.find((x) => x.key === m)!.label;
    return {
      bars: weeks.map((w, i) => ({ key: weekLabel(w), label: weekLabel(w), value: formatValue(m, values[i]), height: heights[i], last: i === weeks.length - 1 })),
      remark: trend?.remarks[m] ?? null,
      aria: `${label} trung bình ${weeks.length} tuần: ${values.map((v) => formatValue(m, v)).join(', ')}`,
    };
  });
```

`progress-page.component.html` — trong `<div class="col">` đầu tiên, NGAY TRƯỚC `<section aria-labelledby="h-rv" …>`:

```html
    @if (progress()) {
      <section aria-labelledby="h-chart" class="chart">
        <div class="chart-head">
          <h2 id="h-chart">Trung bình theo tuần</h2>
          @if (chart().bars.length) {
            <div role="tablist" aria-label="Chỉ số" class="tabs">
              @for (m of metrics; track m.key) {
                <button type="button" role="tab" [attr.aria-selected]="metric() === m.key" [class.on]="metric() === m.key" (click)="metric.set(m.key)">{{ m.label }}</button>
              }
            </div>
          }
        </div>
        @if (chart().bars.length) {
          <div role="img" [attr.aria-label]="chart().aria" class="bars">
            @for (b of chart().bars; track b.key) {
              <div class="bar">
                <span class="v">{{ b.value }}</span>
                @if (b.height != null) { <span class="col-bar" [class.last]="b.last" [style.height.%]="b.height"></span> }
              </div>
            }
          </div>
          <div class="lbl">@for (b of chart().bars; track b.key) { <span>{{ b.label }}</span> }</div>
          @if (chart().remark) { <p class="note">{{ chart().remark }}</p> }
        } @else {
          <!-- *(suy ra)*: prototype không có trạng thái rỗng -->
          <p class="empty">Chưa có tuần tập nào để vẽ biểu đồ.</p>
        }
      </section>
    }
```

`progress-page.component.scss` — thêm:

```scss
// F13 — khối "Trung bình theo tuần" (tpl HvTienDo; chip = S.chip của factory)
.chart {
  background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px;
  display: flex; flex-direction: column; gap: 14px;
}
.chart-head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 10px; align-items: center; }
.tabs {
  display: flex; gap: 6px;
  button {
    height: 44px; padding: 0 16px; border-radius: 999px; font: inherit; font-size: 14px; cursor: pointer;
    background: var(--surface); color: var(--ink); border: 1px solid var(--field);
    &.on { background: var(--primary); color: var(--onPrimary); border: 0; font-weight: 600; }
  }
}
.bars {
  display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 10px; align-items: end; height: 200px; border-bottom: 1px solid var(--line);
  .bar { display: flex; flex-direction: column; align-items: center; gap: 6px; height: 100%; justify-content: flex-end; }
  .v { font-size: 12px; font-weight: 600; }
  .col-bar { display: block; width: 100%; max-width: 44px; border-radius: 10px 10px 4px 4px; background: var(--soft); &.last { background: var(--primary); } }
}
.lbl {
  display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 10px; margin-top: -6px;
  span { font-size: 11px; color: var(--muted); text-align: center; }
}
.note { margin: 0; font-size: 13px; color: var(--ink2); }
```

- [ ] **Step 4: Run test to verify it passes**

Run: `cd frontend && npx ng test client --watch=false --include="**/progress/*.spec.ts"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add frontend/projects/client/src/app/progress/
git commit -m "feat(client-web): F13 T8 Tiến độ — biểu đồ trung bình theo tuần

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 9: [UI] Khối "Thay đổi giáo án" + e2e `@web` + gỡ tag + so ảnh (HvTienDo)

Màn: **HvTienDo — `/tien-do`** (tech-design §3 UI, mục 4 + Lỗi + Responsive).

**Files:**
- Modify: `frontend/projects/client/src/app/progress/progress-format.ts`, `progress-format.spec.ts`, `progress-page.component.{ts,html,scss,spec.ts}`
- Create: `frontend/e2e/support/feature-dates.ts`, `frontend/e2e/steps/student-progress.steps.ts`
- Modify: `features/hoc-vien/tien-do/tien-do-hoc-vien.feature` (xoá 6 dòng `    @ignore @chua-lam-f13`)

**Interfaces:**
- Consumes: `MyProgress.milestones` (Task 7); e2e helpers sẵn có `adminHeaders`, `unique`, `vnDate` (export từ `frontend/e2e/steps/student-plan.steps.ts`), `ADMIN_URL`, `CLIENT_URL` (`e2e/support/env`), binding "học viên {string} đã đăng nhập", "hôm nay là {string} theo giờ Việt Nam" (no-op), "học viên đó chưa có phase nào".
- Produces: `milestoneDate(iso)`, `editedLine(iso)` (format); `shiftFeatureDate(featureVn: string, featureToday?: string): string` (`feature-dates.ts`, trả `yyyy-MM-dd` thật).

**Owns:** —

- [ ] **Step 1: Write the failing test**

Thêm vào `progress-format.spec.ts`:

```ts
import { editedLine, milestoneDate } from './progress-format';

// @BR-f13-tien-do-hoc-vien-019: "Hiệu lực từ dd/MM", "Coach sửa dd/MM."
describe('progress-format (mốc)', () => {
  it('ngày hiệu lực và ngày sửa', () => {
    expect(milestoneDate('2026-11-24')).toBe('Hiệu lực từ 24/11');
    expect(editedLine('2026-11-23')).toBe('Coach sửa 23/11.');
  });
});
```

Thêm vào `progress-page.component.spec.ts`:

```ts
const MILESTONES = {
  ...EMPTY_PROGRESS,
  milestones: [
    { effectiveDate: '2026-11-24', kind: 'Changed', lines: ['Machine shoulder press: 3 → 4 set'], createdOn: '2026-11-23' },
    { effectiveDate: '2026-11-10', kind: 'Published', lines: ['Phát hành phase 2: Accumulation 2.'], createdOn: null },
  ],
};

// @BR-f13-tien-do-hoc-vien-016 @BR-f13-tien-do-hoc-vien-018 @BR-f13-tien-do-hoc-vien-019: mốc mới nhất trước, không có "Lý do"
it('thay đổi giáo án', () => {
  const el = render(LIST, [], MILESTONES);
  const items = [...el.querySelectorAll('section[aria-labelledby="h-ch"] li')].map((li) => [...li.querySelectorAll('span')].map((s) => s.textContent));
  expect(items).toEqual([
    ['Hiệu lực từ 24/11', 'Machine shoulder press: 3 → 4 set', 'Coach sửa 23/11.'],
    ['Hiệu lực từ 10/11', 'Phát hành phase 2: Accumulation 2.'],
  ]);
  expect(el.textContent).not.toContain('Lý do');
});

it('lỗi tải tiến độ không che phần review', () => {
  const fixture = TestBed.createComponent(ProgressPageComponent);
  fixture.detectChanges();
  http.expectOne('/api/client/me/reviews').flush(LIST);
  http.expectOne('/api/client/me/phase-conclusions').flush([]);
  http.expectOne('/api/client/me/progress').flush({ title: 'x' }, { status: 500, statusText: 'x' });
  fixture.detectChanges();
  const el: HTMLElement = fixture.nativeElement;
  expect(el.querySelector('[role="alert"]')!.textContent).toBe('Không tải được tiến độ. Thử lại sau.');
  expect(el.textContent).toContain('Review các tuần');
});
```

- [ ] **Step 2: Run test to verify it fails**

Run: `cd frontend && npx ng test client --watch=false --include="**/progress/*.spec.ts"`
Expected: FAIL — `milestoneDate is not a function` / không có `section[aria-labelledby="h-ch"]`.

- [ ] **Step 3: Write minimal implementation**

Thêm vào `progress-format.ts`:

```ts
/** @BR-f13-tien-do-hoc-vien-017 */
export const milestoneDate = (iso: string) => `Hiệu lực từ ${dm(iso)}`;
/** @BR-f13-tien-do-hoc-vien-019: chỉ ngày coach tạo, không lý do (spec OQ-01). */
export const editedLine = (iso: string) => `Coach sửa ${dm(iso)}.`;
```

`progress-page.component.ts`:

```ts
import { editedLine, milestoneDate } from './progress-format';
```

```ts
  readonly milestones = computed(() => (this.progress()?.milestones ?? []).map((m) => ({
    date: milestoneDate(m.effectiveDate), lines: m.lines, edited: m.createdOn ? editedLine(m.createdOn) : null,
  })));
```

`progress-page.component.html` — trong `<div class="col">` thứ hai, SAU `</section>` của "Phản hồi của coach":

```html
    @if (progress()) {
      <section aria-labelledby="h-ch" class="sec">
        <h2 id="h-ch">Thay đổi giáo án</h2>
        @if (milestones().length) {
          <ol class="timeline">
            @for (m of milestones(); track $index) {
              <li>
                <span class="md">{{ m.date }}</span>
                <!-- *(suy ra — prototype một câu)*: mỗi dòng tóm tắt một span, tech-design OQ-02 -->
                @for (line of m.lines; track $index) { <span class="ml">{{ line }}</span> }
                @if (m.edited) { <span class="me">{{ m.edited }}</span> }
              </li>
            }
          </ol>
        } @else {
          <p class="empty">Chưa có thay đổi giáo án.</p> <!-- *(suy ra)* -->
        }
      </section>
    }
```

`progress-page.component.scss`:

```scss
// F13 — "Thay đổi giáo án" (tpl HvTienDo)
.timeline {
  margin: 0; padding: 0 0 0 16px; border-left: 2px solid var(--soft); list-style: none; display: flex; flex-direction: column; gap: 14px;
  li { display: flex; flex-direction: column; gap: 2px; }
  .md { font-size: 13px; color: var(--primary); font-weight: 600; }
  .ml { font-size: 14px; }
  .me { font-size: 12px; color: var(--muted); }
}
```

- [ ] **Step 4: Run unit test**

Run: `cd frontend && npx ng test client --watch=false --include="**/progress/*.spec.ts"`
Expected: PASS. Rồi `npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client` xanh.

- [ ] **Step 5: e2e `@web` — dời ngày feature về đồng hồ thật**

Compose chạy đồng hồ thật; "hôm nay" của feature là 23/11/2026 (Background). Mọi ngày "dd/MM/yyyy" trong step dời cùng khoảng `realToday − 23/11/2026` (như F09 `student-review.steps.ts`).

`frontend/e2e/support/feature-dates.ts`:

```ts
/** "Hôm nay" của feature F13 (Background) — mọi ngày feature dời cùng khoảng tới hôm nay thật (giờ Việt Nam). */
const FEATURE_TODAY = '23/11/2026';
const iso = (vn: string) => vn.split('/').reverse().join('-');
const dayNumber = (isoDate: string) => Date.parse(`${isoDate}T00:00:00Z`) / 86_400_000;
const addDays = (isoDate: string, days: number) => new Date((dayNumber(isoDate) + days) * 86_400_000).toISOString().slice(0, 10);
/** Hôm nay thật theo giờ Việt Nam, `yyyy-MM-dd`. */
export const realToday = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date());
/** "dd/MM/yyyy" của feature → `yyyy-MM-dd` thật. */
export const shiftFeatureDate = (featureVn: string, featureToday = FEATURE_TODAY) =>
  addDays(realToday(), dayNumber(iso(featureVn)) - dayNumber(iso(featureToday)));
/** `yyyy-MM-dd` → "dd/MM" (so với câu UI). */
export const ddMMOf = (isoDate: string) => `${isoDate.slice(8, 10)}/${isoDate.slice(5, 7)}`;
/** Câu feature có "dd/MM" (vd. "10/11–07/12", "Phase 2, từ 08/12", "Hiệu lực từ 24/11") → câu với ngày thật. */
export const shiftText = (text: string) =>
  text.replace(/(\d\d)\/(\d\d)(?!\/)/g, (_m, d: string, mo: string) => ddMMOf(shiftFeatureDate(`${d}/${mo}/2026`)));
```

`frontend/e2e/steps/student-progress.steps.ts` — bindings cho 6 scenario `@web` (kiểm trùng bằng `grep -rn "<câu>" frontend/e2e/steps` trước khi thêm; "học viên đó chưa có phase nào" đã có — không thêm):

```ts
import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN_URL, CLIENT_URL } from '../support/env';
import { E2EWorld } from '../support/world';
import { shiftFeatureDate, shiftText } from '../support/feature-dates';
import { adminHeaders, unique } from './student-plan.steps';

/**
 * F13 — Tiến độ học viên (HvTienDo, `/tien-do`), 6 scenario @web. Phase dựng qua API admin (tên + hậu tố duy nhất vì DB compose giữ dữ liệu),
 * ngày dời theo feature-dates. @BR-f13-tien-do-hoc-vien-005 @BR-f13-tien-do-hoc-vien-008 @BR-f13-tien-do-hoc-vien-009 @BR-f13-tien-do-hoc-vien-010
 * @BR-f13-tien-do-hoc-vien-016 @BR-f13-tien-do-hoc-vien-018
 */
const names = new WeakMap<E2EWorld, Record<string, { id: string; name: string }>>();
const phaseOf = (w: E2EWorld, name: string) => names.get(w)![name];
const re = (s: string) => new RegExp(`^${s}$`);

/** Tạo phase nháp (lịch đủ buổi) cho học viên đang đăng nhập rồi phát hành; ngày bắt đầu quá khứ → Đang chạy (PRD rule 36), tương lai → Đã lên lịch. */
async function publishPhase(world: E2EWorld, featureName: string, featureStart: string, weeks: number): Promise<void> {
  const headers = await adminHeaders(world);
  const studentId = world.student!.id; // E2EWorld.student — đặt bởi bước "học viên {string} đã đăng nhập"
  const name = `${featureName} ${unique()}`;
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, {
    headers, data: { name, startDate: shiftFeatureDate(featureStart), weeks, sessionsPerWeek: 1, goal: 'Recomp', scheduleNote: null },
  });
  expect(created.status()).toBe(201);
  const { id } = (await created.json()) as { id: string };
  await world.fillPublishablePhase(id); // helper sẵn có của F06a/F11 e2e: một buổi + một bài + chỉ tiêu — `grep -rn "Publishable\|publish" frontend/e2e/steps`
  const published = await world.page.request.post(`${ADMIN_URL}/api/admin/phases/${id}/publish`, { headers, data: { startToday: false } });
  expect(published.ok()).toBe(true);
  names.set(world, { ...(names.get(world) ?? {}), [featureName]: { id, name } });
}

Given(re('học viên đó có phase "([^"]*)" đang chạy từ "([^"]*)", (\\d+) tuần'), async function (this: E2EWorld, n: string, start: string, weeks: string) {
  await publishPhase(this, n, start, Number(weeks));
});

Given(re('học viên đó có phase "([^"]*)" đã lên lịch bắt đầu "([^"]*)"'), async function (this: E2EWorld, n: string, start: string) {
  await publishPhase(this, n, start, 4);
});

Given(re('học viên đó chỉ có phase nháp "([^"]*)"'), async function (this: E2EWorld, n: string) {
  const headers = await adminHeaders(this);
  const created = await this.page.request.post(`${ADMIN_URL}/api/admin/students/${this.student!.id}/phases`, {
    headers, data: { name: `${n} ${unique()}`, startDate: shiftFeatureDate('08/12/2026'), weeks: 4, sessionsPerWeek: 1, goal: 'Recomp', scheduleNote: null },
  });
  expect(created.status()).toBe(201);
});

Given(re('coach đã tạo phiên bản giáo án của phase "([^"]*)" ngày "([^"]*)" hiệu lực từ "([^"]*)", đổi "([^"]*)" từ (\\d+) lên (\\d+) set'),
  async function (this: E2EWorld, n: string, _createdOn: string, effective: string, exercise: string, from: string, to: string) {
    // tạo "hôm nay" thật (ngày feature 23/11 ↔ hôm nay thật); hiệu lực ngày mai thật — API phiên bản F06b
    await this.createSetsVersion(phaseOf(this, n).id, shiftFeatureDate(effective), exercise, Number(from), Number(to), 'Kịch bản F13');
  });

When('học viên xem trang tiến độ', async function (this: E2EWorld) {
  await this.page.goto(`${CLIENT_URL}/tien-do`);
  await expect(this.page.getByRole('heading', { level: 1, name: 'Tiến độ', exact: true })).toBeVisible();
});

Then(re('phase "([^"]*)" được nêu là "([^"]*)", "([^"]*)"'), async function (this: E2EWorld, n: string, range: string, status: string) {
  const card = this.page.getByRole('list', { name: 'Các phase' }).getByRole('listitem').filter({ hasText: phaseOf(this, n).name });
  await expect(card).toContainText(shiftText(range));
  await expect(card).toContainText(status);
});

Then(re('phase "([^"]*)" được nêu là "([^"]*)"'), async function (this: E2EWorld, n: string, line: string) {
  const card = this.page.getByRole('list', { name: 'Các phase' }).getByRole('listitem').filter({ hasText: phaseOf(this, n).name });
  await expect(card).toContainText(shiftText(line));
});

Then(re('danh sách phase của học viên trống và học viên thấy "([^"]*)"'), async function (this: E2EWorld, text: string) {
  await expect(this.page.getByRole('list', { name: 'Các phase' })).toHaveCount(0);
  await expect(this.page.getByText(text, { exact: true })).toBeVisible();
});

Then(re('biểu đồ trung bình theo tuần lần lượt có (.+)'), async function (this: E2EWorld, labels: string) {
  const expected = [...labels.matchAll(/"([^"]*)"/g)].map((m) => m[1]);
  const section = this.page.getByRole('region', { name: 'Trung bình theo tuần' });
  await expect(section.locator('.lbl span')).toHaveText(expected);
});

Then(re('thay đổi giáo án có mốc "([^"]*)" với "([^"]*)"'), async function (this: E2EWorld, date: string, line: string) {
  const item = this.page.getByRole('region', { name: 'Thay đổi giáo án' }).getByRole('listitem').filter({ hasText: shiftText(date) });
  // tên phase/bài có hậu tố duy nhất → so phần đầu câu
  await expect(item.first()).toContainText(line.replace(/\.$/, '').split(':')[0]);
});

Then('mốc phát hành không nêu ngày coach phát hành', async function (this: E2EWorld) {
  await expect(this.page.getByRole('region', { name: 'Thay đổi giáo án' })).not.toContainText('Coach phát hành');
});
```

`fillPublishablePhase(phaseId)` và `createSetsVersion(phaseId, effectiveIso, exercise, from, to, reason)` CHƯA có: thêm làm method của `E2EWorld` (`frontend/e2e/support/world.ts`) bằng cách TRÍCH đúng code đang dựng buổi + bài + publish ở `frontend/e2e/steps/student-review.steps.ts` (`ensurePhase`) / `student-plan.steps.ts` / `student-tracking.steps.ts` — gọi lại từ chỗ cũ để không nhân đôi logic, không viết lại logic khác. Phiên bản: `POST /api/admin/phases/{id}/versions` (F06b) — tra body bằng `grep -rn "versions" frontend/e2e/steps frontend/projects/admin/src/app --include=*.ts | head`.

Gỡ tag `@web`:

```bash
f=features/hoc-vien/tien-do/tien-do-hoc-vien.feature
sed -i '/^    @ignore @chua-lam-f13$/d' "$f"
grep -c "chua-lam-f13" "$f"   # Expected: 0
```

Run (compose đã `up`, `AUTH_PERMIT_PER_MINUTE=1000`):
`cd frontend && npm run e2e -- --name "Phase đang chạy nêu tuần hiện tại" --name "Phase sắp tới nêu tên và ngày hẹn" --name "Học viên chưa có phase nào được phát hành" --name "Biểu đồ chỉ giữ 6 tuần gần nhất" --name "Phiên bản đang chờ có mốc hiệu lực" --name "Mốc phát hành của phase"`
Expected: 7 scenario (Outline 2 dòng) PASS. Rồi `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"` vẫn xanh (scenario `@web` có Category=web).

- [ ] **Step 6: So ảnh với prototype (Manual verification — tech-design §6)**

Mở `/tien-do` (học viên có Accumulation 1 đã kết thúc + Accumulation 2 tuần 2 + Intensification đã lên lịch, dựng bằng API admin như Step 5) và prototype `HvTienDo` ở 390px và 1280px; đối chiếu px/màu/khoảng cách từng khối với tech-design §3 UI. Khác biệt được chấp nhận: không dòng "Lý do", thẻ phase 3 có tên phase, câu nhận xét theo BR-f13-tien-do-hoc-vien-014, câu tóm tắt theo `Changes` thật. Nếu repo có bước so ảnh tự động (`frontend/e2e/steps/visual.steps.ts`), chạy với page `HvTienDo` như F09 đã làm (`grep -n "HvTienDo\|tien-do" frontend/e2e/steps/visual.steps.ts`).

Truy vết: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f13-tien-do-hoc-vien` → mọi BR/ADR F13 có code + test.

- [ ] **Step 7: Commit**

```bash
git add frontend/projects/client/src/app/progress/ frontend/e2e/support/feature-dates.ts frontend/e2e/steps/student-progress.steps.ts features/hoc-vien/tien-do/tien-do-hoc-vien.feature
git add frontend/e2e/support/world.ts   # chỉ khi đã sửa
git commit -m "feat(client-web): F13 T9 Tiến độ — thay đổi giáo án, e2e @web, gỡ tag

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

## Self-review (to-plan)

- Spec coverage: BR 001–009 → Task 1; BR 010–015 → Task 2; BR 016–019 → Task 3; NFR 001–005 → Task 5 (+ acceptance Task 6); UI mọi khối tech-design §3 → Task 7–9; e2e `@web` → Task 9; living doc tag → Task 6, 9.
- Ownership: `check-plan-ownership 2026-12-14-f13-tien-do-hoc-vien` — chạy sau khi viết (kết quả ghi ở báo cáo).
- Kiểu nhất quán: `ProgramPhases/ProgramPhase/PhaseStage` (T1) dùng ở T3, T5; `WeeklyTrend.Remark` (T2) dùng ở T5; `PhaseVersionInfo` (T3) dùng ở T4, T5; DTO `remarks` (T5) = model TS `remarks` (T7).
- [UI] Task 7–9 cùng màn HvTienDo `/tien-do` có trong tech-design §3 UI.
