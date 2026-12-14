---
doc-id: 2026-12-15-f14-chinh-hanh-vi-nho
status: ready
---

# F14 — Chỉnh hành vi nhỏ sau chạy thử: Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). PO uỷ quyền chốt mọi câu hỏi theo đề xuất và tự mark Ready (15/12/2026 — spec OQ-01…OQ-09, tech-design OQ-01…OQ-03); plan hiện thực đúng spec + tech-design, không quyết lại.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Sửa 12 lệch hành vi nhỏ sau chạy thử (BR-f14-chinh-hanh-vi-nho-001→023, NFR-f14-chinh-hanh-vi-nho-001→004) ở nhật ký, lịch, dời buổi, dinh dưỡng, review, dashboard, tiến độ phase và xem trước F10.

**Architecture:** Mỗi mục là thay đổi cục bộ trong component sẵn có (tech-design §3, ADR-f14-chinh-hanh-vi-nho-001→011): hai mã lỗi mới + đổi câu (Domain/Application), `StudentSchedule.VisibleWeeks` mở tuần quá hạn, `MyDayDto.Targets`, `Summarize` theo tuần theo dõi, xem trước F10 dùng lại `RejectEndedCoaching`; phần còn lại ở web client/admin. Không đổi schema, không thêm endpoint.

**Tech Stack:** .NET 10, EF Core 10, SQL Server 2022, xUnit, Reqnroll.xUnit · Angular (zoneless, standalone, Signals), Vitest · CucumberJS + Playwright (e2e `@web`).

## Global Constraints

Chép nguyên văn từ CLAUDE.md / spec / tech-design — mọi task ngầm bao gồm mục này.

- Làm trên nhánh `main`, không worktree, không JIRA. Không push. **Không bao giờ commit `.kv/`, `database/tools/`, `docs/FORM…xlsx`, `docs/testing/*`** (chỉ `git add` đúng các path của task).
- Dependency rule (CLAUDE.md): "`Api → Application → Domain`; `Infrastructure → Application, Domain`. Domain **không** tham chiếu EF Core, ASP.NET hay bất kỳ package hạ tầng nào." Không thêm package mới (backend, frontend).
- DDD (CLAUDE.md): "Invariant nằm **trong aggregate** … Không dùng anemic model."
- Thời gian (CLAUDE.md): "Mọi phép tính ngày/tuần dùng `IClock` theo **giờ Việt Nam (UTC+7)**." · "Tuyệt đối không gọi `DateTime.Now` trong Domain/Application." `NFR-f14-chinh-hanh-vi-nho-004`: "Mọi phép tính ngày, tuần, "hôm nay" theo giờ Việt Nam (UTC+7)." Lịch phase chỉ tính qua `PhaseTimeline` (`Phase.TimelineOn(today)`), không tự cộng `7 × Weeks − 1`.
- Bảo mật (CLAUDE.md): "Học viên chỉ truy cập dữ liệu của mình. Kiểm tra ở tầng Application/query (lọc theo `StudentId` từ token), **không** chỉ ẩn trên UI." · "Ghi chú nội bộ của coach không bao giờ có trong DTO của `/api/client`." · `NFR-f14-chinh-hanh-vi-nho-002`: "Học viên chỉ xem lịch, kể cả tuần quá hạn, của chính mình; dữ liệu trả cho học viên vẫn không chứa ghi chú nội bộ của coach (giữ yêu cầu F11)."
- `NFR-f14-chinh-hanh-vi-nho-001`: "Không đổi dữ liệu lưu trữ; dữ liệu đã có (nhật ký, lần dời, phiên bản, check-in) cho kết quả mới mà không cần chuyển đổi." → KHÔNG Liquibase changeset, KHÔNG `dotnet ef migrations`.
- `NFR-f14-chinh-hanh-vi-nho-003`: "Các nhóm việc kèm số đếm trên mọi trang khu vực coach không làm số lần tải việc cần xử lý vượt một lần mỗi lần mở dashboard hoặc mở khu vực coach; API giữ p95 < 500 ms."
- Câu chữ nguyên văn (spec §3): "Phase đã kết thúc, không ghi được buổi mới." · "Phase đang tạm dừng, không ghi được buổi mới." · "Lịch vừa thay đổi, tải lại để xem mới nhất." · "Ngày này đã có buổi." · "Không tải được lịch tập. Thử lại sau." · "Ghi tạ và reps từng set ngay sau mỗi bài." · "Đã nhận xét: " · "Đang tải việc cần xử lý…" · "Không tìm thấy học viên phù hợp." · "Học viên đã kết thúc coaching.".
- Câu chữ khác (spec §3): "Bạn đã kết thúc coaching." · "Không còn việc trong nhóm này. Chọn nhóm khác để xem tiếp." · "Chưa có hồ sơ học viên nào." · nhãn nhóm thực phẩm bổ sung "{tên nhóm}, {Chỉ ngày tập | Mỗi ngày}" · lời nhắc ngày nghỉ "Ngày nghỉ. Đi bộ đủ {bước} bước, uống {nước} nước, ăn theo thực đơn như ngày tập." (vế thiếu chỉ tiêu thì bỏ) · tiêu đề "Chỉ tiêu và thực tế {phase}" · số "8,0", "7,0 giờ", "72,7 kg", "4,8", "9.620", "—".
- Mã lỗi (tech-design §3 API Contracts): `training_log.phase_ended` (409), `session_move.schedule_changed` (409), `session_move.day_taken` (409, giữ mã), `phase.student_ended` (409), `plan.week_invalid` (400, giữ).
- Quy ước code (CLAUDE.md): "Use case theo CQRS nhẹ: `Commands/` và `Queries/`" · "Lỗi nghiệp vụ → `DomainException`/Result, map ra `ProblemDetails` (400/404/409)." · "Không dùng lazy loading." · Build bật `TreatWarningsAsErrors`.
- Test (CLAUDE.md): "Domain test cho mọi invariant/business rule; integration test cho phân quyền". Tên test bắt đầu bằng mã (`BR004_…`, `ADR003_…`).
- Annotation truy vết: comment `// @` + id BR/ADR đầy đủ của F14 (vd. `// @BR-f14-chinh-hanh-vi-nho-004`, `// @ADR-f14-chinh-hanh-vi-nho-003`), id NFR không có `@`, tại code thực thi rule/quyết định và trên test (TS dùng `// @…`). Mỗi id do đúng một task "Owns"; task khác vẫn ghi comment id đó khi chạm.
- Living doc: Rule F14 đã thêm ở 6 file `features/**` (tech-design Meta); mọi scenario F14 có dòng `    @ignore @chua-lam-f14` ngay trên dòng tag lane. KHÔNG đổi câu chữ scenario. Task sở hữu BR xoá dòng `@ignore @chua-lam-f14` của scenario `@api` và `@manual` thuộc Rule đó (scenario `@manual` giữ `@manual`); Task 14 xoá dòng đó của mọi scenario `@web`. Reqnroll `missingOrPendingStepsOutcome: Error`; binding neo `^…$`, mỗi câu step đúng một binding — `grep` binding sẵn có trong `backend/tests/Coaching.Acceptance/Steps/` trước khi thêm. Cucumber e2e lọc `@web and not @manual and not @ignore` (`frontend/e2e/cucumber.mjs`).
- FE (CLAUDE.md): "`docs/duobexiuuu-coaching-design.html` là **nguồn chuẩn duy nhất** về giao diện." · "Không hard-code mã màu trong component. Luôn dùng `var(--…)`." · "**Breakpoint duy nhất: 880px**" · "Định dạng ngày `dd/MM`, … số thập phân dùng dấu phẩy (0,3 kg)." · "So sánh trực quan với prototype ở 2 độ rộng **390px** và **≥ 1280px** trước khi coi là xong." Phần không có trong prototype ghi *(suy ra)* trong comment.
- Lệnh verify (máy ít RAM — chạy test **từng project một**, tuần tự, dừng docker compose trước khi chạy suite backend):
  - `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
  - FE: `cd frontend && npx ng test client --watch=false --include="**/<thư mục>/<spec>.spec.ts"` (admin: `npx ng test admin …`); tổng `npx ng test <app> --watch=false && npx ng build <app>`.
  - e2e: `cd frontend && npx cucumber-js --config e2e/cucumber.mjs --dry-run` (e2e thật chạy trên CI).
  - Truy vết: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-15-f14-chinh-hanh-vi-nho`.
- Commit message dạng `feat(domain|api|client-web|admin-web): F14 T<N> …`, kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
  ```

---

## File Structure

```
backend/src/Coaching.Domain/Tracking/
  TrainingLogPolicy.cs          M  Task 1 (PhaseEnded)
  SessionRescheduler.cs         M  Task 2 (câu DayTaken)
  StudentSchedule.cs            M  Task 3 (VisibleWeeks)
  PhaseProgressCalculator.cs    M  Task 9 (Summarize theo tuần theo dõi)
backend/src/Coaching.Application/Client/
  MyTrackingErrors.cs           M  Task 1
  MyPlanErrors.cs               M  Task 2 (ScheduleChanged, MoveConflict)
  Commands/MoveMySession.cs     M  Task 2
  Queries/GetMyWeek.cs          M  Task 3 (khoảng tuần), Task 4 (ExpectedSessionsOn), Task 5 (Targets)
  MyPlanDtos.cs                 M  Task 4 (WeekStarts), Task 5 (MyDayDto.Targets)
backend/src/Coaching.Application/Plans/Queries/
  PreviewExtend.cs, PreviewResume.cs   M Task 10
backend/tests/Coaching.Domain.Tests/Tracking/
  TrainingLogPolicyTests.cs, SessionReschedulerTests.cs, StudentScheduleTests.cs, PhaseProgressCalculatorTests.cs  M
backend/tests/Coaching.Api.IntegrationTests/  (file test sẵn có của MyPlan / Preview — xem từng task)
backend/tests/Coaching.Acceptance/Steps/
  SessionLogSteps.cs, SessionMoveSteps.cs, StudentWeekSteps.cs, PhaseExtendSteps.cs, PhaseResumeSteps.cs, PhaseCompareSteps.cs  M
frontend/projects/client/src/app/
  session-log/session-log-page.component.ts (+spec)   M Task 1 (BLOCKED), Task 7
  plan/my-plan.models.ts                               M Task 5
  schedule/schedule.models.ts, schedule-page.component.{ts,html} (+spec)  M Task 6
  home/client-home.component.ts (+spec), nutrition/nutrition.models.ts (+spec)  M Task 8
frontend/projects/admin/src/app/
  dashboard/dashboard-groups.store.ts (+spec C), dashboard.component.{ts,html} (+spec), shell/admin-shell.component.ts (+spec)  M Task 11
  students/progress-format.ts (+spec), phase-progress.component.ts (+spec)  M Task 12
  reviews/review-page.component.{ts,html,scss} (+spec)  M Task 13
frontend/e2e/steps/*.ts         M Task 14
features/**.feature             M (chỉ xoá dòng tag `@ignore @chua-lam-f14`)
```

---

### Task 1: [UI] Phase Đã kết thúc báo lý do riêng khi ghi buổi mới

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/TrainingLogPolicy.cs`
- Modify: `backend/src/Coaching.Application/Client/MyTrackingErrors.cs`
- Modify: `frontend/projects/client/src/app/session-log/session-log-page.component.ts` (bảng `BLOCKED`)
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/TrainingLogPolicyTests.cs`, `frontend/projects/client/src/app/session-log/session-log-page.component.spec.ts`
- Acceptance: `backend/tests/Coaching.Acceptance/Steps/SessionLogSteps.cs`, `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature`

**Interfaces:**
- Produces: `TrainingLogCodes.PhaseEnded = "training_log.phase_ended"`.

**Owns:** `@BR-f14-chinh-hanh-vi-nho-002` | `@ADR-f14-chinh-hanh-vi-nho-001`

- [x] **Step 1: Sửa test Domain cũ + thêm test (đỏ)**

Trong `TrainingLogPolicyTests.cs`, test `BR003_PausedOrEndedPhase_CannotStart` và `ADR005_PausedPhaseAndFutureDay_RejectsPhaseNotRunning`: đổi assert của nhánh `ended` từ `TrainingLogCodes.PhaseNotRunning` sang `TrainingLogCodes.PhaseEnded` (nhánh `paused` giữ). Thêm:

```csharp
    // @BR-f14-chinh-hanh-vi-nho-002: phase Đã kết thúc có lý do riêng; tạm dừng giữ lý do cũ; coaching Đã kết thúc thắng
    [Fact]
    public void BR002_EndedPhase_RejectsWithPhaseEnded_CoachingEndedWins()
    {
        var ended = Phase1();
        ended.End(D(11, 21), "Đạt mục tiêu");
        var error = Assert.Throws<DomainException>(() =>
            TrainingLogPolicy.CheckStart(Schedule(ended, D(11, 23)), D(11, 16), CoachingStatus.Active));
        Assert.Equal((TrainingLogCodes.PhaseEnded, "Phase đã kết thúc, không ghi được buổi mới."), (error.Code, error.Message));

        Assert.Equal(TrainingLogCodes.CoachingEnded,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(ended, D(11, 23)), D(11, 16), CoachingStatus.Ended)));
    }
```

- [x] **Step 2: Chạy, xác nhận đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~TrainingLogPolicy"`
Expected: FAIL — `TrainingLogCodes.PhaseEnded` không tồn tại (lỗi build).

- [x] **Step 3: Cài đặt**

`TrainingLogPolicy.cs` — thêm hằng vào `TrainingLogCodes`:

```csharp
    // @ADR-f14-chinh-hanh-vi-nho-001
    public const string PhaseEnded = "training_log.phase_ended";
```

Trong `CheckStart`, thay khối kiểm phase:

```csharp
        // @BR-f14-chinh-hanh-vi-nho-002 @ADR-f14-chinh-hanh-vi-nho-001: phase Đã kết thúc có lý do riêng (tạm dừng giữ lý do cũ)
        if (schedule.Phase.Status == PhaseStatus.Ended)
            throw new DomainException(TrainingLogCodes.PhaseEnded, "Phase đã kết thúc, không ghi được buổi mới.");
        // @BR-f12-nhat-ky-checkin-003
        if (schedule.Phase.Status != PhaseStatus.Running)
            throw new DomainException(TrainingLogCodes.PhaseNotRunning, "Phase không đang chạy, không ghi được buổi mới.");
```

`MyTrackingErrors.cs` — thêm vào `Kinds`: `[TrainingLogCodes.PhaseEnded] = ErrorKind.Conflict, // @ADR-f14-chinh-hanh-vi-nho-001`.

- [x] **Step 4: Chạy lại, xác nhận xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~TrainingLogPolicy"`
Expected: PASS.

- [x] **Step 5: Web — câu chặn (test đỏ rồi xanh)**

Thêm vào `session-log-page.component.spec.ts` (trong `describe`):

```ts
  // @BR-f14-chinh-hanh-vi-nho-002
  it('says the phase has ended when the log is blocked by an ended phase', async () => {
    const api = fakeApi({ ...structuredClone(LOG), canEdit: false, blockedCode: 'training_log.phase_ended' });
    const { el } = await setup(api);
    expect(el.querySelector('.blocked')?.textContent?.trim()).toBe('Phase đã kết thúc, không ghi được buổi mới.');
  });
```

Run: `cd frontend && npx ng test client --watch=false --include="**/session-log/*.spec.ts"` → FAIL. Thêm vào `BLOCKED` trong `session-log-page.component.ts`:

```ts
  'training_log.phase_ended': 'Phase đã kết thúc, không ghi được buổi mới.', // @BR-f14-chinh-hanh-vi-nho-002
```

Chạy lại → PASS.

- [x] **Step 6: Acceptance**

`SessionLogSteps.cs`: thêm `phase đã kết thúc` vào nhóm lựa chọn của binding `^học viên bị từ chối vì (…)$` (ngay sau `phase không đang chạy`) và thêm vào từ điển `Reasons` (cạnh `["phase không đang chạy"]`):

```csharp
        ["phase đã kết thúc"] = (HttpStatusCode.Conflict, "training_log.phase_ended"), // @BR-f14-chinh-hanh-vi-nho-002
```

Trong `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature`, Rule `@BR-f14-chinh-hanh-vi-nho-002`: xoá dòng `@ignore @chua-lam-f14` của hai scenario `@api` (giữ dòng đó ở scenario `@web`).

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: PASS (0 failed; Outline `@BR-f12-nhat-ky-checkin-003` chỉ còn dòng tạm dừng).

- [x] **Step 7: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/TrainingLogPolicy.cs backend/src/Coaching.Application/Client/MyTrackingErrors.cs backend/tests/Coaching.Domain.Tests/Tracking/TrainingLogPolicyTests.cs backend/tests/Coaching.Acceptance/Steps/SessionLogSteps.cs frontend/projects/client/src/app/session-log/session-log-page.component.ts frontend/projects/client/src/app/session-log/session-log-page.component.spec.ts features/hoc-vien/nhat-ky/nhat-ky-checkin.feature
git commit -m "feat(domain): F14 T1 phase đã kết thúc báo lý do riêng khi ghi buổi mới

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 2: Câu báo phía học viên khi dời buổi (xung đột đồng thời, ngày đã có buổi)

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/SessionRescheduler.cs:85`
- Modify: `backend/src/Coaching.Application/Client/MyPlanErrors.cs`
- Modify: `backend/src/Coaching.Application/Client/Commands/MoveMySession.cs:81-85`
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/SessionReschedulerTests.cs`; integration test dời buổi sẵn có (`grep -rln "session-moves" backend/tests/Coaching.Api.IntegrationTests`) — sửa assert `phase.conflict` của lệnh dời (nếu có) thành `session_move.schedule_changed`
- Acceptance: `backend/tests/Coaching.Acceptance/Steps/SessionMoveSteps.cs`, `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`

**Interfaces:**
- Produces: `MyPlanErrors.ScheduleChanged` (`session_move.schedule_changed`, 409).

**Owns:** `@BR-f14-chinh-hanh-vi-nho-003`, `@BR-f14-chinh-hanh-vi-nho-007` | `@ADR-f14-chinh-hanh-vi-nho-002`

- [x] **Step 1: Test Domain (đỏ)**

Thêm vào `SessionReschedulerTests.cs` (dùng helper sẵn có của file để dựng lịch Push thứ Hai/Pull thứ Ba/Legs thứ Năm từ 30/11 — đọc đầu file):

```csharp
    // @BR-f14-chinh-hanh-vi-nho-007: dời vào ngày đã có buổi → "Ngày này đã có buổi."
    [Fact]
    public void BR007_Day_taken_message()
    {
        var phase = StudentPlanFixtures.Running();
        var schedule = StudentSchedule.Of(phase, [], StudentPlanFixtures.D(11, 30));

        var error = Assert.Throws<DomainException>(() => SessionRescheduler.Plan(schedule, [], new HashSet<DateOnly>(), CoachingStatus.Active,
            StudentPlanFixtures.D(12, 1), StudentPlanFixtures.D(12, 3)));

        Assert.Equal((SessionMoveCodes.DayTaken, "Ngày này đã có buổi."), (error.Code, error.Message));
    }
```

(Nếu chữ ký `SessionRescheduler.Plan` khác — xem `MoveMySession.cs` dòng gọi `SessionRescheduler.Plan(StudentSchedule.Of(phase, current, today), current, loggedDays, fresh.CoachingStatus, from, to)` — truyền đúng kiểu `loggedDays` như ở đó.)

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~SessionRescheduler"` → FAIL (câu cũ "Ngày đó đã có buổi tập.").

- [x] **Step 2: Cài đặt Domain + Application**

`SessionRescheduler.cs:85`:

```csharp
            throw new DomainException(SessionMoveCodes.DayTaken, "Ngày này đã có buổi."); // @BR-f14-chinh-hanh-vi-nho-007
```

`MyPlanErrors.cs`:

```csharp
    /// <summary>NFR-f11-hom-nay-lich-dinh-duong-003: lưới an toàn khi UX_SessionMoves_PhaseId_FromDate vẫn bắn (đã khoá nên không xảy ra).</summary>
    // @BR-f14-chinh-hanh-vi-nho-007
    public static readonly Error MoveConflict =
        new(SessionMoveCodes.DayTaken, "Ngày này đã có buổi.", ErrorKind.Conflict);

    // @BR-f14-chinh-hanh-vi-nho-003 @ADR-f14-chinh-hanh-vi-nho-002: xung đột đồng thời phía học viên — câu riêng, không dùng câu của coach
    public static readonly Error ScheduleChanged =
        new("session_move.schedule_changed", "Lịch vừa thay đổi, tải lại để xem mới nhất.", ErrorKind.Conflict);
```

`MoveMySession.cs` nhánh `catch (ConcurrencyConflictException)`:

```csharp
        catch (ConcurrencyConflictException)
        {
            // @BR-f14-chinh-hanh-vi-nho-003 @ADR-f14-chinh-hanh-vi-nho-002: dòng dời vừa bị sửa / xoá ở nơi khác (vd. coach tạm dừng huỷ lần dời)
            return Result.Failure(MyPlanErrors.ScheduleChanged);
        }
```

Thêm unit test Application (file test của `MoveMySessionHandler` nếu có trong `backend/tests/Coaching.Application.Tests` — `grep -rln MoveMySession backend/tests`): giả lập `unitOfWork.ExecuteInTransactionAsync` ném `ConcurrencyConflictException` → `Result.Error.Code == "session_move.schedule_changed"`, tên `BR003_Concurrency_conflict_returns_schedule_changed`. Nếu không có test Application cho handler này, thêm vào integration test dời buổi sẵn có một assert hằng: `Assert.Equal("session_move.schedule_changed", MyPlanErrors.ScheduleChanged.Code)` là KHÔNG đủ — khi đó viết test Application mới `backend/tests/Coaching.Application.Tests/Client/MoveMySessionConflictTests.cs` theo cách các test handler khác trong thư mục đó dựng fake (đọc một file mẫu cùng thư mục).

- [x] **Step 3: Chạy test**

Run lần lượt: Domain (`~SessionRescheduler`), Application (`~MoveMySession`), Integration (`~SessionMove|~MyPlan`).
Expected: PASS.

- [x] **Step 4: Acceptance**

`SessionMoveSteps.cs` thêm binding (kiểm `title` của ProblemDetails của lệnh dời cuối):

```csharp
    // @BR-f14-chinh-hanh-vi-nho-007
    [Then("^học viên được báo " + Q + "$")]
    public async Task Told(string message)
    {
        Assert.NotNull(_last);
        var problem = await _last!.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(message, problem.GetProperty("title").GetString());
    }
```

(trước khi thêm: `grep -rn "học viên được báo" backend/tests/Coaching.Acceptance/Steps` — nếu đã có binding cùng câu ở file khác, dùng lại và bảo đảm nó đọc phản hồi lệnh dời; thêm `using System.Net.Http.Json; using System.Text.Json;` nếu thiếu.)

`features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`: xoá dòng `@ignore @chua-lam-f14` của scenario Rule `@BR-f14-chinh-hanh-vi-nho-007` và scenario `@manual` Rule `@BR-f14-chinh-hanh-vi-nho-003`.

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"` → PASS.

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/SessionRescheduler.cs backend/src/Coaching.Application/Client/MyPlanErrors.cs backend/src/Coaching.Application/Client/Commands/MoveMySession.cs backend/tests features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "feat(api): F14 T2 câu báo dời buổi phía học viên (lịch vừa thay đổi, ngày này đã có buổi)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 3: Khoảng tuần xem được của lịch (`StudentSchedule.VisibleWeeks`)

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/StudentSchedule.cs`
- Modify: `backend/src/Coaching.Application/Client/Queries/GetMyWeek.cs:23`
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/StudentScheduleTests.cs`

**Interfaces:**
- Produces: `public int StudentSchedule.VisibleWeeks { get; }` — ≥ `Timeline.Weeks`.

**Owns:** `@BR-f14-chinh-hanh-vi-nho-004` | `@ADR-f14-chinh-hanh-vi-nho-003`

- [x] **Step 1: Test Domain (đỏ)**

Thêm vào `StudentScheduleTests.cs` (fixture `Running()` = Phase 1 từ 30/11/2026, 4 tuần, Push T2, Pull T3, Legs T5, Upper T7; kết thúc dự kiến 27/12):

```csharp
    // @BR-f14-chinh-hanh-vi-nho-004: chưa quá hạn, buổi kế tiếp ≤ ngày kết thúc dự kiến → N tuần
    [Fact]
    public void BR004_Not_overdue_shows_planned_weeks() =>
        Assert.Equal(4, StudentSchedule.Of(Running(), [], D(12, 16)).VisibleWeeks);

    // @BR-f14-chinh-hanh-vi-nho-004: hôm nay 26/12 (Upper), buổi kế tiếp Push 28/12 thuộc tuần 5
    [Fact]
    public void BR004_Next_session_after_planned_end_opens_week_5() =>
        Assert.Equal(5, StudentSchedule.Of(Running(), [], D(12, 26)).VisibleWeeks);

    // @BR-f14-chinh-hanh-vi-nho-004: quá hạn, hôm nay 28/12 tuần 5; buổi kế tiếp Pull 29/12 cũng tuần 5
    [Fact]
    public void BR004_Overdue_running_phase_shows_the_week_of_today() =>
        Assert.Equal(5, StudentSchedule.Of(Running(), [], D(12, 28)).VisibleWeeks);

    // @BR-f14-chinh-hanh-vi-nho-004: Chủ nhật 03/01 (cuối tuần 5), buổi kế tiếp Push 04/01 → tuần 6
    [Fact]
    public void BR004_Overdue_next_session_in_the_following_week_opens_it() =>
        Assert.Equal(6, StudentSchedule.Of(Running(), [], D(1, 3, 2027)).VisibleWeeks);

    // @BR-f14-chinh-hanh-vi-nho-004: Đã kết thúc 29/12 (sau dự kiến) → tuần chứa ngày kết thúc
    [Fact]
    public void BR004_Ended_after_planned_end_shows_the_week_of_the_actual_end()
    {
        var phase = Running();
        phase.End(D(12, 29), "Đạt mục tiêu");
        Assert.Equal(5, StudentSchedule.Of(phase, [], D(12, 30)).VisibleWeeks);
    }

    // @BR-f14-chinh-hanh-vi-nho-004: Đã kết thúc sớm → vẫn N tuần
    [Fact]
    public void BR004_Ended_early_keeps_planned_weeks()
    {
        var phase = Running();
        phase.End(D(12, 10), "Đạt mục tiêu");
        Assert.Equal(4, StudentSchedule.Of(phase, [], D(12, 11)).VisibleWeeks);
    }

    // @BR-f14-chinh-hanh-vi-nho-004: Tạm dừng từ 29/12 (đang quá hạn) → tuần chứa 28/12
    [Fact]
    public void BR004_Paused_shows_the_week_before_the_pause()
    {
        var phase = Running();
        phase.Pause(D(12, 29));
        Assert.Equal(5, StudentSchedule.Of(phase, [], D(12, 31)).VisibleWeeks);
    }
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~StudentSchedule"` → FAIL (`VisibleWeeks` không tồn tại).

- [x] **Step 2: Cài đặt**

`StudentSchedule.cs` — thêm sau `WeekOf`:

```csharp
    /// <summary>
    /// @BR-f14-chinh-hanh-vi-nho-004 @ADR-f14-chinh-hanh-vi-nho-003: số tuần lịch học viên xem được — max(số tuần dự kiến, tuần chứa ngày mốc). Mốc: Đang chạy
    /// → ngày muộn hơn giữa hôm nay và buổi kế tiếp; Tạm dừng → ngày liền trước ngày tạm dừng; Đã kết thúc → ngày kết thúc thực tế.
    /// </summary>
    public int VisibleWeeks
    {
        get
        {
            DateOnly? anchor = Phase.Status switch
            {
                PhaseStatus.Running => Next() is { } next && next.Date > Today ? next.Date : Today,
                PhaseStatus.Paused => Phase.PausedSince is { } since && since > Phase.StartDate ? since.AddDays(-1) : null,
                PhaseStatus.Ended => Phase.EndedOn,
                _ => null,
            };
            var week = anchor is { } day ? Timeline.WeekOf(day) : null;
            return Math.Max(Timeline.Weeks, week ?? 0);
        }
    }
```

`GetMyWeek.cs`:

```csharp
        // @BR-f14-chinh-hanh-vi-nho-004: tuần 1 … tuần xem được (có thể quá số tuần dự kiến)
        if (week < 1 || week > schedule.VisibleWeeks)
            return MyPlanErrors.WeekInvalid;
```

- [x] **Step 3: Chạy test**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~StudentSchedule"` → PASS.
Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyPlan"` → PASS (test cũ "tuần 5 → 400" của phase chưa quá hạn vẫn đúng; nếu có test cũ dựng phase quá hạn và kỳ vọng 400 ở tuần N+1, đổi kỳ vọng theo BR-f14-chinh-hanh-vi-nho-004 và ghi comment `// @BR-f14-chinh-hanh-vi-nho-004`).

- [x] **Step 4: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/StudentSchedule.cs backend/src/Coaching.Application/Client/Queries/GetMyWeek.cs backend/tests/Coaching.Domain.Tests/Tracking/StudentScheduleTests.cs backend/tests/Coaching.Api.IntegrationTests
git commit -m "feat(domain): F14 T3 lịch học viên xem được tuần quá hạn (VisibleWeeks)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 4: Tuần quá hạn có buổi mọi ngày + `weekStarts` theo tuần xem được

**Files:**
- Modify: `backend/src/Coaching.Application/Client/Queries/GetMyWeek.cs:30`
- Modify: `backend/src/Coaching.Application/Client/MyPlanDtos.cs:71-74` (`MyPlanViews.Phase`)
- Test: integration test lịch tuần học viên sẵn có (`grep -rln "weeks/" backend/tests/Coaching.Api.IntegrationTests/Client`)
- Acceptance: `backend/tests/Coaching.Acceptance/Steps/StudentWeekSteps.cs`, `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`

**Interfaces:**
- Consumes: `StudentSchedule.VisibleWeeks` (Task 3).
- Produces: `MyPhaseDto.WeekStarts.Count == schedule.VisibleWeeks`.

**Owns:** `@BR-f14-chinh-hanh-vi-nho-006`

- [x] **Step 1: Integration test (đỏ)**

Trong file integration test lịch tuần học viên, thêm (dùng helper dựng phase Đang chạy từ 30/11/2026, 4 tuần, Push T2, Pull T3 và đặt đồng hồ 28/12/2026 như các test cùng file):

```csharp
    // @BR-f14-chinh-hanh-vi-nho-006 @BR-f14-chinh-hanh-vi-nho-004: tuần 5 quá hạn có Pull 29/12 (sau hôm nay), không dời được; weekStarts có 5 tuần
    [Fact]
    public async Task BR006_Overdue_week_has_template_sessions_after_today()
    {
        // dựng: phase "Phase 1" Đang chạy từ 30/11/2026, 4 tuần, Push thứ Hai, Pull thứ Ba; hôm nay 28/12/2026 (helper sẵn có của file)
        var week = await GetWeekAsync(phaseId, 5); // helper GET /api/client/me/phases/{id}/weeks/5 của file
        var pull = week.Days.Single(d => d.Date == new DateOnly(2026, 12, 29)).Sessions.Single();
        Assert.Equal("Pull", pull.Name);
        Assert.False(pull.CanMove);
        Assert.Equal(5, week.Phase.WeekStarts.Count);
        Assert.Equal(4, week.Phase.Weeks);
        Assert.Equal(HttpStatusCode.BadRequest, (await TryGetWeekAsync(phaseId, 7)).StatusCode);
    }
```

(Đặt tên helper theo đúng helper có sẵn trong file; nếu file chưa có helper đọc tuần thì gọi thẳng `client.GetAsync($"/api/client/me/phases/{phaseId}/weeks/5")` + `ReadFromJsonAsync<MyWeekDto>()`.)

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~BR006_Overdue_week"` → FAIL (29/12 không có buổi; `WeekStarts.Count == 4`).

- [x] **Step 2: Cài đặt**

`GetMyWeek.cs` vòng lặp ngày:

```csharp
            // @BR-f14-chinh-hanh-vi-nho-006: tuần quá hạn của phase Đang chạy có buổi theo lịch tuần cả sau hôm nay (cùng nguồn với dải 7 ngày)
            var sessions = schedule.ExpectedSessionsOn(day).Select(session =>
```

(giữ nguyên phần thân lambda: `TargetsFor`, `MyPlanViews.Session(...)`).

`MyPlanDtos.cs` `MyPlanViews.Phase`:

```csharp
    public static MyPhaseDto Phase(Phase phase, PhaseContent content, StudentSchedule schedule) => new(
        phase.Id, content.Name, phase.Status.ToString(), phase.StartDate, schedule.Timeline.EndDate, phase.Weeks, content.SessionsPerWeek,
        content.Goal, content.ScheduleNote, phase.PausedSince, phase.EndedOn, schedule.WeekOf(schedule.Today),
        // @BR-f14-chinh-hanh-vi-nho-004: mốc các tuần xem được (có thể > số tuần dự kiến)
        Enumerable.Range(1, schedule.VisibleWeeks).Select(n => schedule.Week(n).Start).ToList());
```

Sửa summary XML của `MyPhaseDto`: "WeekStarts = ngày bắt đầu các tuần xem được (1…VisibleWeeks) theo PhaseTimeline".

- [x] **Step 3: Chạy test**

Run: Integration `--filter "FullyQualifiedName~MyPlan|FullyQualifiedName~ClientDtoTests"` → PASS. Nếu `SessionRescheduler.TargetsFor` ném cho buổi sau `LastDay` (500), bọc ở `GetMyWeek`: chỉ gọi `TargetsFor` khi `session.Date <= schedule.LastDay`, ngược lại `targets = []` (comment `// @BR-f11-hom-nay-lich-dinh-duong-015: không dời tới sau ngày kết thúc dự kiến`).

- [x] **Step 4: Acceptance**

Kiểm binding: `^học viên xem lịch tuần (\d+) của phase …$`, `^{W} {Q} có buổi {Q}$` đã có (`StudentWeekSteps.cs`). Thêm vào `StudentWeekSteps.cs`:

```csharp
    // @BR-f14-chinh-hanh-vi-nho-004
    [Then(@"^tuần (\d+) của phase " + Q + " từ " + Q + " tới " + Q + "$")]
    public void WeekRange(int week, string phase, string from, string to)
    {
        var shown = myPlan.LastWeek ?? throw new InvalidOperationException("Chưa xem lịch tuần.");
        Assert.Equal((week, Date(from), Date(to)), (shown.Number, shown.Start, shown.End));
    }

    // @BR-f14-chinh-hanh-vi-nho-004
    [Then(@"^phase " + Q + @" vẫn có (\d+) tuần dự kiến$")]
    public void PlannedWeeks(string phase, int weeks) => Assert.Equal(weeks, myPlan.LastWeek!.Phase.Weeks);

    // @BR-f14-chinh-hanh-vi-nho-004
    [Then("^việc xem lịch bị từ chối vì tuần không thuộc phase$")]
    public void WeekRejected() => Assert.Equal(HttpStatusCode.BadRequest, myPlan.LastWeekStatus);
```

Đổi `When` `^học viên xem lịch tuần (\d+) của phase …$` thành gọi `myPlan.TryWeekAsync(phases.IdOf(phase), week)` (không assert 200) để scenario bị từ chối chạy được; các scenario cũ đọc `myPlan.LastWeek` vẫn chạy (khi 200). Kiểm `^phase {Q} vẫn có (\d+) tuần$` ở `PhaseExtendSteps.cs` không trùng regex với binding mới (câu mới có "tuần dự kiến" ở cuối, neo `$`).

`features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`: xoá `@ignore @chua-lam-f14` của mọi scenario `@api` thuộc Rule `@BR-f14-chinh-hanh-vi-nho-004` và `@BR-f14-chinh-hanh-vi-nho-006`.

Run: Acceptance `--filter "Category!=web&Category!=manual"` → PASS.

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Application/Client backend/tests features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "feat(api): F14 T4 tuần quá hạn có buổi theo lịch tuần, weekStarts theo tuần xem được

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 5: Chỉ tiêu của từng ngày trong lịch tuần (`MyDayDto.Targets`)

**Files:**
- Modify: `backend/src/Coaching.Application/Client/MyPlanDtos.cs:52` (`MyDayDto`)
- Modify: `backend/src/Coaching.Application/Client/Queries/GetMyWeek.cs:38`
- Modify: `frontend/projects/client/src/app/plan/my-plan.models.ts` (`MyDay`)
- Test: integration test lịch tuần (file như Task 4)
- Acceptance: `backend/tests/Coaching.Acceptance/Steps/StudentWeekSteps.cs`, `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`

**Interfaces:**
- Produces: `MyDayDto(DateOnly Date, bool IsToday, bool IsPaused, IReadOnlyList<MySessionDto> Sessions, MyTargetsDto? Targets)`; TS `MyDay.targets: MyTargets | null`.

**Owns:** `@BR-f14-chinh-hanh-vi-nho-010` | `@ADR-f14-chinh-hanh-vi-nho-005`

- [x] **Step 1: Integration test (đỏ)**

```csharp
    // @BR-f14-chinh-hanh-vi-nho-010: ngày nghỉ 06/12 theo bản 1 (8.000–10.000 bước, 3 lít) dù hôm nay 16/12 đã theo bản 2
    [Fact]
    public async Task BR010_Rest_day_carries_the_targets_of_its_own_version()
    {
        // dựng: phase Đang chạy từ 30/11/2026, chỉ tiêu bước Range 8000–10000, nước Exact 3; bản 2 hiệu lực 14/12 bước Min 10000; hôm nay 16/12
        var week = await GetWeekAsync(phaseId, 1);
        var sunday = week.Days.Single(d => d.Date == new DateOnly(2026, 12, 6));
        Assert.Equal(new MyTargetDto("Range", 8000m, 10000m), sunday.Targets!.Steps);
        Assert.Equal(3m, sunday.Targets.Water!.From);
    }
```

Run → FAIL (thuộc tính `Targets` không có).

- [x] **Step 2: Cài đặt**

`MyPlanDtos.cs`:

```csharp
/// <summary>@BR-f14-chinh-hanh-vi-nho-010: Targets = chỉ tiêu của phiên bản có hiệu lực vào chính ngày đó; ngày tạm dừng → null.</summary>
public sealed record MyDayDto(DateOnly Date, bool IsToday, bool IsPaused, IReadOnlyList<MySessionDto> Sessions, MyTargetsDto? Targets);
```

`GetMyWeek.cs`:

```csharp
            var paused = schedule.IsPausedOn(day);
            // @BR-f14-chinh-hanh-vi-nho-010 @ADR-f14-chinh-hanh-vi-nho-005
            var targets = paused ? null : MyPlanViews.Targets(schedule.ContentOn(day).Targets);
            days.Add(new MyDayDto(day, day == context.Today, paused, sessions, targets));
```

Sửa mọi chỗ khác dựng `MyDayDto` (`grep -rn "new MyDayDto" backend`) — truyền `Targets` tương ứng (test fixtures: `null`).

`my-plan.models.ts`:

```ts
export interface MyDay {
  date: string;
  isToday: boolean;
  isPaused: boolean;
  sessions: MySession[];
  /** @BR-f14-chinh-hanh-vi-nho-010: chỉ tiêu của phiên bản ngày đó; ngày tạm dừng → null. */
  targets: MyTargets | null;
}
```

Sửa các `day(...)` helper trong spec client (`grep -rln "isPaused: false" frontend/projects/client/src`) thêm `targets: null`.

- [x] **Step 3: Chạy test**

Integration `~MyPlan|~ClientDtoTests` → PASS. `cd frontend && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng test client --watch=false --include="**/schedule/*.spec.ts"` → PASS.

- [x] **Step 4: Acceptance**

Mọi binding của BR-f14-chinh-hanh-vi-nho-010 đặt trong `Steps/StudentPlanSteps.cs` (có sẵn `myPlan`, `Date`, `Number`, và hàm private `TargetText(MyTargetDto)` trả "8.000–10.000" / "từ 10.000" / "3" — hàm này che lớp `Support.TargetText`, nên KHÔNG gọi `TargetText.Parse` trong file này; dùng `Support.TargetText.Parse(...)` đủ tên nếu cần). Mẫu theo binding sẵn có `ThatRunningStepsTarget` (dòng ~100). Kiểm trùng binding trước khi thêm.

```csharp
    // @BR-f14-chinh-hanh-vi-nho-010
    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu bước " + Q + " và nước " + Q + "$")]
    public Task ThatRunningStepsAndWater(string phase, string start, int weeks, string steps, string water) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, PhaseLifecycleApi.FullSessions, PhaseStatus.Running,
            targets: new TargetsCommand(Coaching.Acceptance.Support.TargetText.Parse("bước", steps), null,
                Coaching.Acceptance.Support.TargetText.Parse("nước", water), null, null));

    // @BR-f14-chinh-hanh-vi-nho-010
    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu bước " + Q + ", không có chỉ tiêu nước$")]
    public Task ThatRunningStepsNoWater(string phase, string start, int weeks, string steps) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, PhaseLifecycleApi.FullSessions, PhaseStatus.Running,
            targets: new TargetsCommand(Coaching.Acceptance.Support.TargetText.Parse("bước", steps), null, null, null, null));

    // @BR-f14-chinh-hanh-vi-nho-010: bản 2 tạo ngay ngày hiệu lực (createdOn) — tạo "hôm nay" 16/12 với hiệu lực 14/12 bị Phase.CheckEffectiveDate từ chối
    [Given("^phase đó có bản 2 hiệu lực từ " + Q + " với chỉ tiêu bước " + Q + "$")]
    public Task Version2Steps(string effective, string steps) =>
        myPlan.CreateVersionAsync(ThatPhase, Date(effective),
            c => c with { Targets = c.Targets with { Steps = new ActivityTarget(TargetKind.AtLeast, Number(steps.Replace("từ ", "")), null) } },
            createdOn: Date(effective));

    // @BR-f14-chinh-hanh-vi-nho-010
    [Then("^ngày nghỉ " + W + " " + Q + " nhắc chỉ tiêu bước " + Q + " và nước " + Q + "$")]
    public void RestDayTargets(string weekday, string date, string steps, string water)
    {
        var day = myPlan.LastWeek!.Days.Single(d => d.Date == Date(date));
        Assert.Equal(steps, TargetText(day.Targets!.Steps!));
        Assert.Equal(water, $"{TargetText(day.Targets.Water!)} lít");
    }

    // @BR-f14-chinh-hanh-vi-nho-010
    [Then("^ngày nghỉ " + W + " " + Q + " nhắc chỉ tiêu bước " + Q + " và không nhắc nước$")]
    public void RestDayNoWater(string weekday, string date, string steps)
    {
        var day = myPlan.LastWeek!.Days.Single(d => d.Date == Date(date));
        Assert.Equal(steps, TargetText(day.Targets!.Steps!));
        Assert.Null(day.Targets.Water);
    }
```

Ghi chú: `Support.TargetText.Parse(field, text)` nhận khoá tiếng Việt (`"bước"`, `"ngủ"`, `"nước"`, `"muối"`) và tự bỏ đơn vị ("3 lít" → Exact 3; "từ 10.000" → AtLeast 10000). `ThatPhase` = thuộc tính phase hiện tại sẵn có của `StudentPlanSteps` (dùng như binding "Bản 2 của phase đó …"); nếu tên khác, dùng `PhaseApi.CurrentPhase`. Kiểu `ActivityTarget`, `TargetKind` (Domain) cần `using Coaching.Domain.Plans;`. Câu bước "học viên xem lịch tuần (\d+) của phase …" (When, `StudentWeekSteps`) đặt `myPlan.LastWeek`.

Xoá `@ignore @chua-lam-f14` của hai scenario Rule `@BR-f14-chinh-hanh-vi-nho-010` trong `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`. Run: Acceptance `--filter "Category!=web&Category!=manual"` → PASS.

- [x] **Step 5: Commit**

```bash
git add backend/src/Coaching.Application/Client backend/tests frontend/projects/client/src/app features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "feat(api): F14 T5 chỉ tiêu theo ngày trong lịch tuần học viên

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 6: [UI] Lịch học viên — tuần mặc định, tuần quá hạn, lỗi tải tuần, lời nhắc ngày nghỉ

Màn: `HvLich` `/lich-tap?tuan=n` (tech-design §3 UI).

**Files:**
- Modify: `frontend/projects/client/src/app/schedule/schedule.models.ts`
- Modify: `frontend/projects/client/src/app/schedule/schedule-page.component.ts`, `schedule-page.component.html`
- Test: `schedule.models.spec.ts`, `schedule-page.component.spec.ts`

**Interfaces:**
- Consumes: `MyPhase.weekStarts` (dài `VisibleWeeks` — Task 4), `MyDay.targets` (Task 5).
- Produces: `currentWeekOf(p: MyPhase, today: string): number | null`; `initialWeek(p: MyPhase, requested: string | undefined, today: string): number`.

**Owns:** `@BR-f14-chinh-hanh-vi-nho-005`, `@BR-f14-chinh-hanh-vi-nho-008`, `@BR-f14-chinh-hanh-vi-nho-009` | `@ADR-f14-chinh-hanh-vi-nho-004`

- [x] **Step 1: Test models (đỏ)**

Trong `schedule.models.spec.ts`: đổi mọi lời gọi `initialWeek(x, y)` thành `initialWeek(x, y, '2026-11-30')` và thêm:

```ts
  // @BR-f14-chinh-hanh-vi-nho-005: phase Đang chạy quá hạn mở tuần chứa hôm nay
  it('opens the week of today for an overdue running phase', () => {
    const overdue = { ...PHASE, weekNumber: null, weekStarts: [...PHASE.weekStarts, '2026-12-28'] };
    expect(initialWeek(overdue, undefined, '2026-12-29')).toBe(5);
    expect(initialWeek(overdue, '5', '2026-12-29')).toBe(5);
    expect(initialWeek(overdue, '6', '2026-12-29')).toBe(5); // ngoài khoảng → mặc định
    expect(currentWeekOf(overdue, '2026-12-29')).toBe(5);
    expect(currentWeekOf(PHASE, '2026-12-01')).toBe(1);
    expect(currentWeekOf(PHASE, '2026-11-29')).toBeNull();
  });

  // @BR-f14-chinh-hanh-vi-nho-008: phase Đã kết thúc mở tuần chứa ngày kết thúc, kể cả tuần sau số tuần dự kiến
  it('opens the week of the actual end for an ended phase', () => {
    const ended = { ...PHASE, status: 'Ended' as const, weekNumber: null, endedOn: '2026-12-29', weekStarts: [...PHASE.weekStarts, '2026-12-28'] };
    expect(initialWeek(ended, undefined, '2026-12-30')).toBe(5);
  });
```

Import thêm `currentWeekOf`. Run: `cd frontend && npx ng test client --watch=false --include="**/schedule/schedule.models.spec.ts"` → FAIL.

- [x] **Step 2: Cài đặt models**

`schedule.models.ts` — thay `initialWeek` và thêm `currentWeekOf`:

```ts
/** Số tuần xem được = số mốc tuần server gửi (@BR-f14-chinh-hanh-vi-nho-004 — có thể quá số tuần dự kiến). */
export const visibleWeeks = (p: MyPhase): number => Math.max(p.weekStarts.length, p.weeks);

/**
 * @ADR-f14-chinh-hanh-vi-nho-004: tuần chứa `today` theo mốc tuần của server (đã lùi theo tạm dừng) — tuần có mốc ≤ today lớn nhất, khi today chưa quá
 * 6 ngày sau mốc đó (ngày dừng có thể kéo dài tuần, server mới biết chắc — chỉ dùng để chọn mặc định và gắn nhãn "hiện tại").
 */
export function currentWeekOf(p: MyPhase, today: string): number | null {
  let found: number | null = null;
  for (let n = 1; n <= visibleWeeks(p); n++) {
    if (weekStartOf(p, n) <= today) found = n; // ngày ISO so sánh được dạng chuỗi
  }
  return found;
}

/**
 * ?tuan= hợp lệ (1…số tuần xem được) → tuần đó; phase Đã kết thúc → tuần chứa ngày kết thúc thực tế (@BR-f14-chinh-hanh-vi-nho-008); phase Đang chạy quá
 * hạn → tuần chứa hôm nay (@BR-f14-chinh-hanh-vi-nho-005); còn lại tuần của hôm nay hoặc tuần cuối.
 */
export function initialWeek(p: MyPhase, requested: string | undefined, today: string): number {
  const n = Number(requested);
  const last = visibleWeeks(p);
  if (Number.isInteger(n) && n >= 1 && n <= last) return n;
  if (p.status === 'Ended' && p.endedOn) return currentWeekOf(p, p.endedOn) ?? 1;
  if (p.weekNumber !== null) return p.weekNumber;
  if (p.status === 'Running' && today > p.endDate) return currentWeekOf(p, today) ?? last;
  return last;
}
```

Run models spec → PASS (các assert cũ của `initialWeek` Ended vẫn đúng: `currentWeekOf(p, endedOn)`).

- [x] **Step 3: Test component (đỏ)**

Thêm vào `schedule-page.component.spec.ts`:

```ts
  // @BR-f14-chinh-hanh-vi-nho-009: tải tuần mới lỗi → báo lỗi, không còn lịch tuần cũ; chip đang chọn là tuần mới
  it('does not keep the previous week when the newly picked week fails to load', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush(week);
    await render();
    [...el.querySelectorAll<HTMLButtonElement>('[role="tab"]')][1].click();
    await render();
    http.expectOne('/api/client/me/phases/p1/weeks/2').flush({}, { status: 500, statusText: 'Error' });
    await render();
    expect(el.querySelector('[role="alert"], .error')?.textContent?.trim()).toBe('Không tải được lịch tập. Thử lại sau.');
    expect(el.querySelectorAll('ol.days > li').length).toBe(0);
    expect(el.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim()).toBe('Tuần 2 (07/12)');
  });

  // @BR-f14-chinh-hanh-vi-nho-010: lời nhắc ngày nghỉ theo chỉ tiêu của chính ngày đó
  it('reminds rest-day targets of that day', async () => {
    const { http, el, render } = await setup();
    const restDay = day('2026-12-02', { targets: { steps: { kind: 'Range', from: 6000, to: 8000 }, sleep: null, water: null, salt: null } });
    http.expectOne(WEEK1).flush({ ...week, days: week.days.map((d) => (d.date === '2026-12-02' ? restDay : d)) });
    await render();
    [...el.querySelectorAll<HTMLButtonElement>('ol.days button')][2].click();
    await render();
    expect(el.querySelector('.rest')?.textContent?.trim()).toBe('Ngày nghỉ. Đi bộ đủ 6.000–8.000 bước, ăn theo thực đơn như ngày tập.');
  });

  // @BR-f14-chinh-hanh-vi-nho-005: phase quá hạn → chip tuần 5 "hiện tại" và mở sẵn tuần 5
  it('shows overdue week chips and opens the week of today', async () => {
    const overdue = { ...PHASE, weekNumber: null, weekStarts: [...PHASE.weekStarts, '2026-12-28'] };
    const { http, el, render } = await setup({ ...today, today: '2026-12-29', phase: overdue });
    http.expectOne('/api/client/me/phases/p1/weeks/5').flush({ ...week, phase: overdue, number: 5, start: '2026-12-28', end: '2027-01-03' });
    await render();
    expect([...el.querySelectorAll('[role="tab"]')].at(-1)?.textContent?.trim()).toBe('Tuần 5 (28/12), hiện tại');
  });
```

Đổi helper `day` đầu file: `({ date, isToday: false, isPaused: false, sessions: [], targets: null, ...over })`. Run → FAIL.

- [x] **Step 4: Cài đặt component**

`schedule-page.component.ts`:

```ts
  /** @ADR-f14-chinh-hanh-vi-nho-004: tuần học viên vừa chọn (chip đang chọn theo đây, không theo tuần đã tải). */
  protected readonly requested = signal<number | null>(null);

  constructor() {
    this.weekLoad.pipe(
      switchMap(({ phaseId, n, select }) => this.api.week(phaseId, n).pipe(
        tap((w) => {
          this.week.set(w);
          this.selected.set(select ?? defaultDay(w.days));
          this.loaded.set(true);
        }),
        catchError(() => {
          // @BR-f14-chinh-hanh-vi-nho-009: không giữ lịch tuần cũ dưới nhãn tuần mới
          this.week.set(null);
          this.loaded.set(true);
          this.error.set(LOAD_ERROR);
          return EMPTY;
        }),
      )),
      takeUntilDestroyed(inject(DestroyRef)),
    ).subscribe();
  }
```

```ts
  protected readonly phase = computed<MyPhase | null>(() => this.week()?.phase ?? this.todayData()?.phase ?? null);
  protected readonly weekNumbers = computed(() => {
    const p = this.phase();
    return p ? Array.from({ length: visibleWeeks(p) }, (_, i) => i + 1) : [];
  });
  /** @BR-f14-chinh-hanh-vi-nho-005: tuần hiện tại kể cả tuần quá hạn (weekNumber null). */
  protected readonly currentWeek = computed(() => {
    const d = this.todayData();
    const p = this.phase();
    return d?.phase?.weekNumber ?? (p && d ? currentWeekOf(p, d.today) : null);
  });
  /** @BR-f14-chinh-hanh-vi-nho-010: chỉ tiêu của chính ngày nghỉ đang chọn. */
  protected readonly restText = computed(() => {
    const t = this.selectedDay()?.targets;
    return restDayText(t?.steps ?? null, t?.water ?? null);
  });
```

`ngOnInit`: `this.load(p.id, initialWeek(p, this.tuan(), today.today));`. `pickWeek`: so với `this.requested()` thay `this.week()?.number`. `load()`:

```ts
  private load(phaseId: string, n: number, select?: string): void {
    this.requested.set(n);
    this.weekLoad.next({ phaseId, n, select });
  }
```

Import `currentWeekOf`, `visibleWeeks` từ `./schedule.models`.

`schedule-page.component.html` chip:

```html
      <button type="button" role="tab" class="chip" [class.on]="n === requested()" [attr.aria-selected]="n === requested()"
              (click)="pickWeek(n)">{{ weekChipLabel(p, n, currentWeek()) }}</button>
```

Dòng lỗi hiện chỉ nằm trong `@if (week(); as w) { … }` (dòng ~105) và nhánh `} @else if (error(); as msg)` của `@if (phase(); as p)` — khi có phase mà `week()` null thì không có. Thêm nhánh `@else` cho khối tuần, ngay sau dấu `}` đóng `@if (week(); as w) { … }` (trước `}` đóng `@if (phase(); as p)`):

```html
  } @else if (error(); as msg) {
    <!-- @BR-f14-chinh-hanh-vi-nho-009: tải tuần vừa chọn lỗi — không còn lịch tuần cũ -->
    <p role="alert" class="err">{{ msg }}</p>
  }
```

Test BR-009 ở Step 3 tìm `[role="alert"]`.

- [x] **Step 5: Chạy test**

Run: `cd frontend && npx ng test client --watch=false --include="**/schedule/*.spec.ts"` → PASS. Rồi `npx ng build client` → OK.

- [x] **Step 6: Living doc + commit**

`features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`: xoá `@ignore @chua-lam-f14` của scenario `@manual` Rule `@BR-f14-chinh-hanh-vi-nho-009` (giữ `@manual`; scenario `@web` của Rule 005, 008 gỡ ở Task 14).

```bash
git add frontend/projects/client/src/app/schedule features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "feat(client-web): F14 T6 lịch — tuần quá hạn, tuần mặc định, lỗi tải tuần, lời nhắc ngày nghỉ theo ngày

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 7: [UI] Nhật ký — tự gửi lại ghi chú chưa lưu

Màn: `HvNhatKy` `/nhat-ky/:ngay`.

**Files:**
- Modify: `frontend/projects/client/src/app/session-log/session-log-page.component.ts`
- Test: `frontend/projects/client/src/app/session-log/session-log-page.component.spec.ts`
- Living doc: `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature`

**Owns:** `@BR-f14-chinh-hanh-vi-nho-001` | `@ADR-f14-chinh-hanh-vi-nho-006`

- [ ] **Step 1: Test (đỏ)**

```ts
  // @BR-f14-chinh-hanh-vi-nho-001: ghi chú lưu lỗi → gửi lại khi lưu set kế tiếp thành công
  it('resends an unsaved note after the next successful write', async () => {
    const api = fakeApi();
    api.saveExercise.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })) as never);
    const { el, render, type } = await setup(api);
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    type(note, 'Đau vai');
    note.dispatchEvent(new Event('blur'));
    await render();
    const row = el.querySelectorAll('[role="table"] [role="row"]')[1];
    type(row.querySelector<HTMLInputElement>('input[inputmode="numeric"]')!, '15');
    row.querySelector<HTMLButtonElement>('button[aria-label="Đánh dấu set 1 xong"]')!.click();
    await render();
    expect(api.saveSet).toHaveBeenCalledTimes(1);
    expect(api.saveExercise).toHaveBeenCalledTimes(2);
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 4, { actualRir: null, note: 'Đau vai' });
  });

  // @BR-f14-chinh-hanh-vi-nho-001: lần ghi kế tiếp cũng lỗi → không gửi lại; lần thành công sau mới gửi
  it('waits for a successful write before resending', async () => {
    const api = fakeApi();
    api.saveExercise.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })) as never);
    api.setStatus.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })) as never);
    const { el, render, type, button } = await setup(api);
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    type(note, 'Đau vai');
    note.dispatchEvent(new Event('blur'));
    await render();
    button('Lưu dở')!.click();
    await render();
    expect(api.saveExercise).toHaveBeenCalledTimes(1);
    button('Lưu dở')!.click();
    await render();
    expect(api.saveExercise).toHaveBeenCalledTimes(2);
  });

  // @BR-f14-chinh-hanh-vi-nho-001: lệnh RIR mang ghi chú thành công → không gửi lại thêm lần nào (không đè RIR mới)
  it('does not resend over a newer RIR that already carried the note', async () => {
    const api = fakeApi();
    api.saveExercise.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })) as never);
    const { el, render, type, button } = await setup(api);
    const note = el.querySelector<HTMLTextAreaElement>('textarea#note')!;
    type(note, 'Đau vai');
    note.dispatchEvent(new Event('blur'));
    await render();
    button('2')!.click();
    await render();
    expect(api.saveExercise).toHaveBeenCalledTimes(2);
    expect(api.saveExercise).toHaveBeenLastCalledWith(DATE, 4, { actualRir: '2', note: 'Đau vai' });
  });
```

(Nút RIR: kiểm text nút RIR trong template — nếu là "RIR 2" thì dùng đúng text đó.) Run: `npx ng test client --watch=false --include="**/session-log/*.spec.ts"` → test 1, 2 FAIL.

- [ ] **Step 2: Cài đặt**

Trong `session-log-page.component.ts`:

```ts
  private saveExercise(e: MyLogExercise, actualRir: string | null, note: string | null, resend = true): void {
    const rirBefore = this.pendingRir();
    if (actualRir != null) this.pendingRir.update((p) => ({ ...p, [e.slot]: actualRir }));
    this.pendingNote.update((p) => ({ ...p, [e.slot]: note }));
    this.run(this.api.saveExercise(this.date, e.slot, { actualRir, note }), undefined, () => {
      this.pendingRir.set(rirBefore);
      this.unsavedNote.add(e.slot);
    }, () => this.unsavedNote.delete(e.slot), resend);
  }

  /**
   * @BR-f14-chinh-hanh-vi-nho-001 @ADR-f14-chinh-hanh-vi-nho-006: sau một lần ghi thành công, gửi lại mọi ghi chú còn chưa lưu với ghi chú mới nhất và RIR
   * mới nhất máy chủ đã nhận. Lần gửi lại không tự kích hoạt vòng gửi lại khác; hỏng thì chờ lần thành công sau.
   */
  private resendUnsavedNotes(): void {
    for (const slot of [...this.unsavedNote]) {
      const e = this.log()?.exercises.find((x) => x.slot === slot);
      if (e) this.saveExercise(e, this.currentRir(e), this.currentNote(e), false);
    }
  }
```

`run` thêm tham số `resend = true` và gọi sau `ok?.()`:

```ts
  private run(call: Observable<MySessionLogSummary>, done?: () => void, failed?: () => void, ok?: () => void, resend = true): void {
    this.error.set(null);
    this.inflight++;
    call.subscribe({
      next: (summary) => {
        this.inflight--;
        ok?.();
        this.savedAt.set(summary.savedAt);
        if (done) this.afterReload.push(done);
        if (resend) this.resendUnsavedNotes();
        this.load(false);
      },
      error: (err: HttpErrorResponse) => {
        this.inflight--;
        failed?.();
        this.error.set(this.message(err));
      },
    });
  }
```

Cập nhật doc comment của `unsavedNote`: "giữ chữ đang gõ; lần ghi thành công kế tiếp (bất kỳ) hoặc lần rời ô sau gửi lại".

- [ ] **Step 3: Chạy test**

Run session-log spec → PASS (gồm test cũ "resends a note whose save failed on the next blur").

- [ ] **Step 4: Living doc**

`features/hoc-vien/nhat-ky/nhat-ky-checkin.feature` Rule `@BR-f14-chinh-hanh-vi-nho-001`: xoá dòng `@ignore @chua-lam-f14` của 3 scenario (giữ `@manual`).

- [ ] **Step 5: Commit**

```bash
git add frontend/projects/client/src/app/session-log features/hoc-vien/nhat-ky/nhat-ky-checkin.feature
git commit -m "feat(client-web): F14 T7 nhật ký tự gửi lại ghi chú chưa lưu sau lần ghi thành công

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 8: [UI] Hôm nay và Dinh dưỡng — câu hướng dẫn ghi set, nhãn nhóm thực phẩm bổ sung

Màn: `HvHomNay` `/hom-nay`, `HvDinhDuong` `/dinh-duong`.

**Files:**
- Modify: `frontend/projects/client/src/app/home/client-home.component.ts:95-101`
- Modify: `frontend/projects/client/src/app/nutrition/nutrition.models.ts:66-71`
- Test: `home/client-home.component.spec.ts`, nutrition spec (`grep -rln supplementGroups frontend/projects/client/src --include=*.spec.ts`; nếu chưa có thì tạo `nutrition/nutrition.models.spec.ts`)

**Owns:** `@BR-f14-chinh-hanh-vi-nho-022`, `@BR-f14-chinh-hanh-vi-nho-011`

- [ ] **Step 1: Test (đỏ)**

`client-home.component.spec.ts` — thêm (dùng dữ liệu `today` sẵn có của spec có `session`):

```ts
  // @BR-f14-chinh-hanh-vi-nho-022: buổi Hoàn thành/Bỏ buổi không còn câu hướng dẫn ghi set
  it.each(['Completed', 'Skipped'] as const)('drops the logging hint for a %s session', async (status) => {
    const { el } = await setup({ ...TODAY_DATA, session: { ...TODAY_DATA.session!, logStatus: status } });
    expect(el.querySelector('.hero .desc')?.textContent ?? '').not.toContain('Ghi tạ và reps từng set ngay sau mỗi bài.');
  });

  // @BR-f14-chinh-hanh-vi-nho-022
  it('keeps the logging hint for a draft session', async () => {
    const { el } = await setup({ ...TODAY_DATA, session: { ...TODAY_DATA.session!, logStatus: 'Draft' } });
    expect(el.querySelector('.hero .desc')?.textContent).toContain('Ghi tạ và reps từng set ngay sau mỗi bài.');
  });
```

(`TODAY_DATA`/`setup` = tên hằng và helper dữ liệu hôm nay sẵn có trong spec; dùng đúng tên trong file.)

`nutrition/nutrition.models.spec.ts` (đã có — KHÔNG ghi đè file): sửa assert của test `'groups supplements with their days of use'` (dòng ~43) và thêm annotation:

```ts
  // @BR-f11-hom-nay-lich-dinh-duong-023 @BR-f14-chinh-hanh-vi-nho-011: nhãn nhóm "{tên nhóm}, {Chỉ ngày tập | Mỗi ngày}"
  it('groups supplements with their days of use', () => {
    expect(supplementGroups(NUTRITION.supplements).map((g) => [g.title, g.days, g.items.map((i) => i.name)])).toEqual([
      ['Pre-workout', 'Pre-workout, Chỉ ngày tập', ['Creatine']],
      ['Post-workout', 'Post-workout, Chỉ ngày tập', ['Glutamine']],
      ['Vitamin', 'Vitamin, Mỗi ngày', ['Vitamin C']],
    ]);
    expect(supplementGroups([])).toEqual([]);
```

(giữ phần còn lại của test như cũ). Run hai spec → FAIL.

- [ ] **Step 2: Cài đặt**

`client-home.component.ts` `sessionText`:

```ts
  protected readonly sessionText = computed(() => {
    const s = this.data()?.session;
    if (!s) return '';
    const first = s.exercises.slice(0, 3).map((e) => e.name);
    const intro = s.note ? s.note.trim() : first.length ? `Mở đầu bằng ${first.join(', ')}.` : '';
    // @BR-f14-chinh-hanh-vi-nho-022: chỉ hướng dẫn ghi set khi buổi Chưa ghi hoặc Lưu dở
    const hint = s.logStatus === 'Completed' || s.logStatus === 'Skipped' ? '' : LOG_HINT;
    return [intro, hint].filter(Boolean).join(' ');
  });
```

`nutrition.models.ts` trong `supplementGroups`:

```ts
    // @BR-f14-chinh-hanh-vi-nho-011: tech-design F11 "{nhóm}, {ngày}"
    .map((g) => ({ title: GROUP_TITLE[g.group], days: `${GROUP_TITLE[g.group]}, ${SCHEDULE_TEXT[g.items[0].schedule]}`, items: g.items }));
```

- [ ] **Step 3: Chạy test**

Run: `npx ng test client --watch=false --include="**/home/*.spec.ts" --include="**/nutrition/*.spec.ts"` → PASS; sửa assert cũ nếu có spec kiểm chip "Chỉ ngày tập" đứng một mình.

- [ ] **Step 4: Commit**

```bash
git add frontend/projects/client/src/app/home frontend/projects/client/src/app/nutrition
git commit -m "feat(client-web): F14 T8 bỏ câu hướng dẫn ở buổi đã xong, nhãn nhóm thực phẩm bổ sung

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 9: Trung bình phase theo những tuần theo dõi chỉ số

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs:57-110`
- Test: `backend/tests/Coaching.Domain.Tests/Tracking/PhaseProgressCalculatorTests.cs`
- Acceptance: `backend/tests/Coaching.Acceptance/Steps/PhaseCompareSteps.cs` (hoặc file chứa `^cân nặng trung bình của phase … là …$`), `features/theo-doi/tien-do/tien-do-phase.feature`

**Owns:** `@BR-f14-chinh-hanh-vi-nho-019`, `@BR-f14-chinh-hanh-vi-nho-020`, `@BR-f14-chinh-hanh-vi-nho-021` | `@ADR-f14-chinh-hanh-vi-nho-007`

- [ ] **Step 1: Test Domain (đỏ)**

Thêm vào `PhaseProgressCalculatorTests.cs` (helper sẵn có: `Running(start, sessions, publishedOn, weeks, metrics, targets)`, `CheckInOn`, `Vn`, `Coach`, `D`):

```csharp
    private static CheckInValues Waist(decimal cm) => new(null, null, null, null, null, cm);

    private static Phase DropWaistFrom(DateOnly effective, DateOnly createdOn)
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10), metrics: CheckInMetrics.All);
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { CheckInMetrics = CheckInMetrics.Default }, effective, "Bỏ vòng eo", createdOn, Coach, Vn(createdOn, 9));
        return phase;
    }

    private static IEnumerable<CheckIn> Daily(Phase phase, DateOnly from, DateOnly to, decimal cm)
    {
        for (var day = from; day <= to; day = day.AddDays(1))
            yield return CheckInOn(phase, day, Waist(cm));
    }

    // @BR-f14-chinh-hanh-vi-nho-019 @BR-f14-chinh-hanh-vi-nho-020: vòng eo theo dõi tuần 1–2 (10–23/11), bỏ từ tuần 3; tuần 3 vẫn nhập 70 → TB 79,5
    [Fact]
    public void BR020_Dropped_metric_averages_over_the_weeks_that_tracked_it()
    {
        var phase = DropWaistFrom(D(11, 24), D(11, 23));
        var checkIns = Daily(phase, D(11, 10), D(11, 16), 80m).Concat(Daily(phase, D(11, 17), D(11, 23), 79m))
            .Concat(Daily(phase, D(11, 24), D(11, 30), 70m)).ToList();

        var summary = PhaseProgressCalculator.Calculate(phase, [], [], checkIns, D(12, 1)).Summary;

        var waist = summary.Averages.Single(m => m.Metric == TrackedMetric.Waist);
        Assert.Equal((79.5m, 14), (waist.Average, waist.Days));
    }

    // @BR-f14-chinh-hanh-vi-nho-020: phiên bản bỏ vòng eo hiệu lực giữa tuần 2 (Thứ Năm 19/11) → cả tuần 2 không tính
    [Fact]
    public void BR020_Version_dropping_mid_week_excludes_the_whole_week()
    {
        var phase = DropWaistFrom(D(11, 19), D(11, 18));
        var checkIns = Daily(phase, D(11, 10), D(11, 16), 80m).Concat(Daily(phase, D(11, 17), D(11, 18), 76m)).ToList();

        var summary = PhaseProgressCalculator.Calculate(phase, [], [], checkIns, D(11, 25)).Summary;

        Assert.Equal(80m, summary.Averages.Single(m => m.Metric == TrackedMetric.Waist).Average);
    }

    // @BR-f14-chinh-hanh-vi-nho-019: chưa tuần nào theo dõi vòng eo → không có
    [Fact]
    public void BR019_Never_tracked_metric_is_left_out()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var summary = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 25)).Summary;
        Assert.DoesNotContain(summary.Averages, m => m.Metric == TrackedMetric.Waist);
    }

    // @BR-f14-chinh-hanh-vi-nho-021: chỉ tiêu ngủ lấy từ tuần cuối còn theo dõi ngủ
    [Fact]
    public void BR021_Target_of_a_dropped_metric_comes_from_its_last_tracked_week()
    {
        var sleep = new ActivityTarget(TargetKind.AtLeast, 7m, null);
        var phase = Running(D(11, 10), TueToSat, D(11, 10), targets: ActivityTargets.Create(null, sleep, null, null, null));
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { CheckInMetrics = CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Adherence,
            Targets = content.Targets with { Sleep = null } }, D(12, 1), "Bỏ ngủ", D(11, 30), Coach, Vn(D(11, 30), 9));

        var summary = PhaseProgressCalculator.Calculate(phase, [], [], [], D(12, 3)).Summary;

        Assert.Equal(sleep, summary.Averages.Single(m => m.Metric == TrackedMetric.Sleep).Target.Range);
    }
```

(`TargetKind` là `Exact | Range | AtLeast`; kiểm `ActivityTarget` có thật — `grep -n "enum TargetKind" -A5 backend/src/Coaching.Domain`; dùng giá trị tương ứng cho "từ 7 giờ".) Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseProgressCalculator"` → FAIL.

- [ ] **Step 2: Cài đặt**

`PhaseProgressCalculator.cs` — trong `Calculate`, giữ nội dung của mỗi tuần:

```csharp
        var weeks = new List<WeekProgress>();
        var tracked = new List<(DateOnly From, DateOnly To, PlanContent Content)>(); // @ADR-f14-chinh-hanh-vi-nho-007
```

trong vòng lặp tuần, sau `var content = schedule.ContentOn(countedTo);`: `tracked.Add((from, countedTo, content));`. Đổi lời gọi: `Summarize(phase, weeks, tracked, phaseLogs, checkIns, lastCounted)`. Thay `Summarize`:

```csharp
    private static PhaseSummary Summarize(Phase phase, IReadOnlyList<WeekProgress> weeks,
        IReadOnlyList<(DateOnly From, DateOnly To, PlanContent Content)> tracked, IReadOnlyList<SessionLog> logs,
        IReadOnlyList<CheckIn> checkIns, DateOnly lastCounted)
    {
        var sessions = new SessionCount(weeks.Sum(w => w.Sessions.Planned), weeks.Sum(w => w.Sessions.Completed));
        if (weeks.Count == 0)
            return new PhaseSummary(0, 0, sessions, [], []);
        // @BR-f14-chinh-hanh-vi-nho-019 @BR-f14-chinh-hanh-vi-nho-020 @BR-f14-chinh-hanh-vi-nho-021 @ADR-f14-chinh-hanh-vi-nho-007: chỉ số có khi ít nhất một
        // tuần theo dõi; trung bình trên ngày có giá trị của các tuần theo dõi; chỉ tiêu của tuần cuối theo dõi
        var union = tracked.Aggregate(default(CheckInMetric), (all, w) => all | w.Content.Metrics);
        var averages = TrackedMetrics.Of(union)
            .Select(metric =>
            {
                var weeksTracking = tracked.Where(w => TrackedMetrics.Of(w.Content.Metrics).Contains(metric)).ToList();
                var values = checkIns
                    .Where(c => weeksTracking.Any(w => c.Date >= w.From && c.Date <= w.To))
                    .Select(c => TrackedMetrics.ValueOf(c, metric)).OfType<decimal>().ToList();
                return new MetricProgress(metric, TargetOf(weeksTracking[^1].Content.Targets, metric), ProgressMath.Average(values), values.Count);
            })
            .ToList();
        // Quyết định PO 07/12: volume mỗi tuần để so sánh = tổng volume / số tuần đã bắt đầu (không phải / số tuần của phase)
        var perWeek = Volumes(logs.Where(l => l.Date <= lastCounted).ToList())
            .Select(v => v with { Kg = Math.Round(v.Kg / weeks.Count, 2, MidpointRounding.AwayFromZero) })
            .ToList();
        return new PhaseSummary(weeks.Count, lastCounted.DayNumber - phase.StartDate.DayNumber + 1, sessions, averages, perWeek);
    }
```

Thêm `using Coaching.Domain.Plans;` nếu `CheckInMetric` chưa được import (file đã import). Tham số `schedule` của `Summarize` cũ bỏ đi.

- [ ] **Step 3: Chạy test**

Domain `~PhaseProgressCalculator|~PhaseResultEvaluator|~WeeklyTrend` → PASS (test cũ `BR026`/`BR025` vẫn đúng vì mọi tuần cùng bộ chỉ số).

- [ ] **Step 4: Acceptance**

Bindings đặt trong `Steps/PhaseCompareSteps.cs` (cùng chỗ binding `@BR-f08-dashboard-tien-do-026` "cân nặng trung bình của phase … là …"; constructor hiện nhận `ProgressApi progress, DashboardApi dashboard, StudentApi students, PlanExerciseApi planExercises, TrackingSeeder tracking` — thêm `MyPlanApi myPlan, PhaseStateSeeder seeder`, Reqnroll tự inject). DTO tiến độ dùng `Code` (không phải `Metric`): `"weight" | "steps" | "sleep" | "waist" | …`.

**Thứ tự dựng dữ liệu (bắt buộc — `Phase.CreateVersion` chỉ cho phase Đang chạy):**
1. `await dashboard.StudentAsync(student)`; `var p1 = await dashboard.RunningAsync(student, "Phase 1", ProgressApi.FirstStart, 4, MonWedToSat, CheckInMetrics.All);` (dùng hằng lịch tuần sẵn có trong file/ProgressApi — `TwoPhasesAsync` dùng `MonWedToSat`).
2. Phiên bản bỏ chỉ số: `await myPlan.CreateVersionAsync(p1, effective, c => c with { CheckInMetrics = <bộ mới> }, createdOn: effective.AddDays(-1));` với `effective` = ngày đầu tuần 3 (`FirstStart.AddDays(14)`) cho "từ tuần 3", ngày đầu tuần 4 (`FirstStart.AddDays(21)`) cho "từ tuần 4", thứ Tư tuần 2 (`FirstStart.AddDays(9)` khi `FirstStart` là thứ Hai — kiểm thứ của `FirstStart`) cho "thứ Tư của tuần 2". `createdOn` đủ để qua `CheckEffectiveDate` — KHÔNG lùi đồng hồ kịch bản.
3. `await seeder.EndedAsync(p1, ProgressApi.FirstStart, ProgressApi.FirstStart.AddDays(27));`
4. `await dashboard.RunningAsync(student, "Phase 2", ProgressApi.SecondStart, 4, MonWedToSat, CheckInMetrics.Default);` rồi `await progress.EnsureTodayAsync(ProgressApi.SecondStart.AddDays(14));`
   (Nếu `FirstStart.AddDays(27) >= SecondStart` thì kết thúc Phase 1 trước `SecondStart` theo cách `TwoPhasesAsync` làm — đọc `Support/ProgressApi.cs` dòng ~75–95 và dùng đúng mốc ở đó.)
5. Chỉ tiêu ngủ "từ 7 giờ" (Rule 021): bước 1 truyền `targets: new TargetsCommand(null, Coaching.Acceptance.Support.TargetText.Parse("ngủ", "từ 7 giờ"), null, null, null)` cho `dashboard.RunningAsync(…, CheckInMetrics.All, targets)` (chữ ký: `RunningAsync(student, phase, start, weeks, sessions, CheckInMetric metrics, TargetsCommand? targets = null)`).

Phase dựng bằng `dashboard.RunningAsync` chưa có phiên bản; `Phase.CreateVersion` (qua `MyPlanApi.CreateVersionAsync`) tự chụp Bản 1 từ cột hiện tại rồi tạo bản mới — cùng cách F13 dùng (`MyPlanApi.SetCheckInMetricsAsync` + `CreateVersionAsync`).

Check-in vòng eo: dùng `tracking` (`TrackingSeeder`) như các bước check-in của file (`grep -n "check-in cân" Steps/PhaseCompareSteps.cs`), ghi `WaistCm` từng ngày của tuần 1/2/3 (tuần n = `FirstStart.AddDays(7*(n-1))` … `+6`).

```csharp
    // @BR-f14-chinh-hanh-vi-nho-019
    [Given("^phase " + Q + " của học viên " + Q + " theo dõi vòng eo ở tuần 1 và 2, phiên bản từ tuần 3 không theo dõi vòng eo$")]
    public Task WaistWeeks1And2(string phase, string student) =>
        SeedFirstPhaseWithVersionAsync(student, ProgressApi.FirstStart.AddDays(14), c => c with { CheckInMetrics = CheckInMetrics.Default });

    // @BR-f14-chinh-hanh-vi-nho-020
    [Given("^phase " + Q + " của học viên " + Q + " theo dõi vòng eo, phiên bản bỏ vòng eo có hiệu lực thứ Tư của tuần 2$")]
    public Task WaistDroppedMidWeek2(string phase, string student) =>
        SeedFirstPhaseWithVersionAsync(student, ProgressApi.FirstStart.AddDays(9), c => c with { CheckInMetrics = CheckInMetrics.Default });

    // @BR-f14-chinh-hanh-vi-nho-019
    [Given("^phase " + Q + " của học viên " + Q + " không tuần nào theo dõi vòng eo$")]
    public Task NeverWaist(string phase, string student) => progress.TwoPhasesAsync(student);

    // @BR-f14-chinh-hanh-vi-nho-021
    [Given("^phase " + Q + " của học viên " + Q + " theo dõi ngủ với chỉ tiêu " + Q + " ở tuần 1 đến 3, phiên bản từ tuần 4 không theo dõi ngủ$")]
    public Task SleepDroppedWeek4(string phase, string student, string target) =>
        SeedFirstPhaseWithVersionAsync(student, ProgressApi.FirstStart.AddDays(21),
            c => c with { CheckInMetrics = CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Adherence | CheckInMetric.Waist },
            sleepTarget: target);

    // @BR-f14-chinh-hanh-vi-nho-020
    [Given(@"^học viên đó check-in vòng eo đều (\d+) cm ở tuần 1, đều (\d+) cm ở tuần 2 và đều (\d+) cm ở tuần 3$")]
    public async Task WaistThreeWeeks(int w1, int w2, int w3)
    {
        await WaistDaysAsync(ProgressApi.FirstStart, 7, w1);
        await WaistDaysAsync(ProgressApi.FirstStart.AddDays(7), 7, w2);
        await WaistDaysAsync(ProgressApi.FirstStart.AddDays(14), 7, w3);
    }

    // @BR-f14-chinh-hanh-vi-nho-020
    [Given(@"^học viên đó check-in vòng eo đều (\d+) cm ở tuần 1 và (\d+) cm ở thứ Hai, thứ Ba tuần 2$")]
    public async Task WaistWeek1AndStartOfWeek2(int w1, int w2)
    {
        await WaistDaysAsync(ProgressApi.FirstStart, 7, w1);
        await WaistDaysAsync(ProgressApi.FirstStart.AddDays(7), 2, w2);
    }

    // @BR-f14-chinh-hanh-vi-nho-019
    [Then("^trung bình của phase " + Q + " (có|không có) vòng eo$")]
    public void SummaryHasWaist(string phase, string has) =>
        Assert.Equal(has == "có", SummaryOf(phase).Averages.Any(m => m.Code == "waist"));

    // @BR-f14-chinh-hanh-vi-nho-020
    [Then("^vòng eo trung bình của phase " + Q + " là " + Q + "$")]
    public void WaistAverage(string phase, string text) =>
        Assert.Equal(text, ProgressText.OneDecimal("waist", SummaryOf(phase).Averages.Single(m => m.Code == "waist").Average));

    // @BR-f14-chinh-hanh-vi-nho-021
    [Then("^ngủ trung bình của phase " + Q + " đi kèm chỉ tiêu " + Q + "$")]
    public void SleepTarget(string phase, string text) =>
        Assert.Equal(text, ProgressText.SleepTarget(SummaryOf(phase).Averages.Single(m => m.Code == "sleep")));

    private PhaseSummaryDto SummaryOf(string phase)
    {
        var last = progress.Last ?? throw new InvalidOperationException("Chưa xem tiến độ phase.");
        var summary = last.Summary.Name == phase ? last.Summary : last.Previous!;
        Assert.Equal(phase, summary.Name);
        return summary;
    }
```

Viết trong file hai helper private:
- `SeedFirstPhaseWithVersionAsync(string student, DateOnly effective, Func<PhaseContent, PhaseContent> change, string? sleepTarget = null)` — đúng bước 1–5 ở trên (Phase 1 `CheckInMetrics.All`; `sleepTarget` ≠ null → `targets` của bước 1 đặt chỉ tiêu ngủ bằng `TargetText.Parse("ngủ", sleepTarget)`).
- `WaistDaysAsync(DateOnly from, int days, int cm)` — check-in `WaistCm = cm` cho `days` ngày liên tiếp từ `from`, qua `tracking` như các bước check-in cân của file.

(Kiểu trả về của `SummaryOf`: đúng kiểu của `progress.Last.Summary` — mở DTO tiến độ admin trong `backend/src/Coaching.Application` (`grep -rn "Averages" backend/src/Coaching.Application --include=*Dto*.cs`) và dùng tên thật; KHÔNG nhầm với `PhaseSummaryDto` của tổng kết F10 — dùng bản trong `Coaching.Application.Tracking` (`Tracking/TrackingDtos.cs`).)

`Support/ProgressText.cs` thêm (KHÔNG sửa `Value` — kịch bản F08 dùng "73,5 kg"):

```csharp
    /// <summary>@BR-f14-chinh-hanh-vi-nho-020: giá trị một chữ số thập phân ("79,5 cm", "80,0 cm").</summary>
    public static string OneDecimal(string code, decimal? value) => value is not { } v
        ? "—"
        : code switch
        {
            "weight" => $"{Number(v, "#,##0.0")} kg",
            "sleep" => $"{Number(v, "#,##0.0")} giờ",
            "waist" => $"{Number(v, "#,##0.0")} cm",
            _ => Number(v, "#,##0.0"),
        };

    /// <summary>@BR-f14-chinh-hanh-vi-nho-021: chỉ tiêu ngủ "từ 7 giờ" / "7–8 giờ".</summary>
    public static string SleepTarget(ProgressMetricDto metric) => metric.Target switch
    {
        null => "—",
        { Kind: "AtLeast" } t => $"từ {Number(t.From)} giờ",
        { Kind: "Range" } t => $"{Number(t.From)}–{Number(t.To!.Value)} giờ",
        var t => $"{Number(t.From)} giờ",
    };
```

Xoá `@ignore @chua-lam-f14` của 5 scenario `@api` thuộc Rule `@BR-f14-chinh-hanh-vi-nho-019/020/021` trong `features/theo-doi/tien-do/tien-do-phase.feature`. Run: Acceptance `--filter "Category!=web&Category!=manual"` → PASS (gồm `Theo_Doi.Tien_Do` và tổng kết F10).

- [ ] **Step 5: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs backend/tests features/theo-doi/tien-do/tien-do-phase.feature
git commit -m "feat(domain): F14 T9 trung bình phase theo những tuần theo dõi chỉ số

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 10: Xem trước gia hạn/tiếp tục từ chối học viên đã kết thúc coaching

**Files:**
- Modify: `backend/src/Coaching.Application/Plans/Queries/PreviewExtend.cs`, `PreviewResume.cs`
- Test: integration test xem trước sẵn có (`grep -rln "extend-preview\|resume-preview" backend/tests/Coaching.Api.IntegrationTests`)
- Acceptance: `backend/tests/Coaching.Acceptance/Steps/PhaseExtendSteps.cs`, `PhaseResumeSteps.cs`, `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature`

**Owns:** `@BR-f14-chinh-hanh-vi-nho-023` | `@ADR-f14-chinh-hanh-vi-nho-008`

- [ ] **Step 1: Integration test (đỏ)**

Trong file test xem trước (theo cách file đó dựng phase Đang chạy/Tạm dừng và đổi trạng thái coaching học viên):

```csharp
    // @BR-f14-chinh-hanh-vi-nho-023: học viên Đã kết thúc coaching → 409 phase.student_ended cho cả hai xem trước; Tạm dừng coaching → 200
    [Fact]
    public async Task BR023_Previews_reject_a_student_whose_coaching_ended()
    {
        // dựng: phase Đang chạy (extend) và phase Tạm dừng (resume) của một học viên; đặt coaching Đã kết thúc (helper sẵn có)
        var extend = await admin.GetAsync($"/api/admin/phases/{runningId}/extend-preview?weeks=1");
        var resume = await admin.GetAsync($"/api/admin/phases/{pausedId}/resume-preview");
        Assert.Equal(HttpStatusCode.Conflict, extend.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, resume.StatusCode);
        Assert.Contains("phase.student_ended", await extend.Content.ReadAsStringAsync());
    }
```

Run `--filter "FullyQualifiedName~BR023_Previews"` → FAIL (200).

- [ ] **Step 2: Cài đặt**

`PreviewExtend.cs`:

```csharp
public sealed class PreviewExtendHandler(CurrentCoach currentCoach, IPhaseRepository phases, IStudentRepository students, IClock clock)
{
    public async Task<Result<ShiftPreviewDto>> HandleAsync(Guid id, int? weeks, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (weeks is not { } count || count is < Phase.MinWeeks or > Phase.MaxWeeks)
            return PhaseErrors.ExtendWeeksInvalid;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;
        // @BR-f14-chinh-hanh-vi-nho-023 @ADR-f14-chinh-hanh-vi-nho-008: từ chối như lệnh gia hạn
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return PhaseErrors.NotFound;
        if (LivePhaseLoader.RejectEndedCoaching(student) is { } ended)
            return ended;
        var newEnd = ExtendPhaseHandler.NewEnd(phase, count, clock.Today);
        if (!newEnd.IsSuccess)
            return newEnd.Error!;
        var programPhases = await phases.ListByStudentAsync(phase.StudentId, coach.Id, ct);
        return new ShiftPreviewDto(newEnd.Value,
            PhaseChangeViews.Shifts(ScheduleShift.Plan(programPhases, phase.Id, newEnd.Value), programPhases));
    }
}
```

`PreviewResume.cs`: thêm `IStudentRepository students` vào constructor và ngay sau khối `phases.GetAsync(...)` → `PhaseErrors.NotFound`:

```csharp
        // @BR-f14-chinh-hanh-vi-nho-023 @ADR-f14-chinh-hanh-vi-nho-008: từ chối như lệnh tiếp tục
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return PhaseErrors.NotFound;
        if (LivePhaseLoader.RejectEndedCoaching(student) is { } ended)
            return ended;
```

(`students.GetAsync(id, coachId, ct)` — dùng đúng chữ ký `IStudentRepository` như `ExtendPhaseHandler`/`LivePhaseLoader`; thêm `using Coaching.Application.Students;` nếu cần.) DI tự resolve (handler đăng ký sẵn).

- [ ] **Step 3: Chạy test**

Integration `~Preview|~PhaseChangeAccess` → PASS; Application `~Preview` → PASS (sửa fake constructor nếu có test Application dựng handler trực tiếp).

- [ ] **Step 4: Acceptance**

`PhaseExtendSteps.cs`:

```csharp
    // @BR-f14-chinh-hanh-vi-nho-023
    [When("^coach xem trước gia hạn phase " + Q + " thêm " + Q + " tuần$")]
    public Task PreviewExtend(string phase, string weeks) =>
        ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/extend-preview?weeks={weeks}", students.AdminToken);

    // @BR-f14-chinh-hanh-vi-nho-023
    [Then("^việc xem trước bị từ chối vì học viên đã kết thúc coaching$")]
    public async Task PreviewRejected()
    {
        Assert.Equal(HttpStatusCode.Conflict, ctx.LastResponse!.StatusCode);
        Assert.Equal("phase.student_ended", await StudentApi.ErrorCodeAsync(ctx.LastResponse));
    }

    // @BR-f14-chinh-hanh-vi-nho-023
    [Then("^xem trước cho ngày kết thúc dự kiến mới " + Q + "$")]
    public async Task PreviewNewEnd(string date)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var preview = await ctx.LastResponse.Content.ReadFromJsonAsync<ShiftPreviewDto>();
        Assert.Equal(Date(date), preview!.NewEndDate);
    }
```

`PhaseResumeSteps.cs`:

```csharp
    // @BR-f14-chinh-hanh-vi-nho-023
    [When("^coach xem trước tiếp tục phase " + Q + "$")]
    public Task PreviewResume(string phase) =>
        ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/resume-preview", students.AdminToken);
```

(Dùng đúng tên field/inject sẵn có trong hai file: `ctx`, `phases`, `students`; kiểm `ctx.GetAsync` có gán `ctx.LastResponse` — nếu không, lưu phản hồi vào field `_last` của file và dùng nó; tên thuộc tính ngày của `ShiftPreviewDto` theo DTO thật.) Kiểm Given "học viên đó đang tạm dừng coaching" có binding dùng được ở ngữ cảnh F10 (`FoodInMenuSteps.cs:50` — nếu nó chỉ áp cho học viên của bối cảnh thực đơn, thêm binding vào `PhaseExtendSteps.cs` với câu `^học viên đó đang tạm dừng coaching$` chỉ khi không trùng; trùng thì sửa binding cũ cho dùng học viên hiện tại của `students`). Xoá `@ignore @chua-lam-f14` của 3 scenario Rule `@BR-f14-chinh-hanh-vi-nho-023`. Acceptance → PASS.

- [ ] **Step 5: Commit**

```bash
git add backend/src/Coaching.Application/Plans/Queries backend/tests features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
git commit -m "feat(api): F14 T10 xem trước gia hạn/tiếp tục từ chối học viên đã kết thúc coaching

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 11: [UI] Dashboard — đang tải, câu rỗng, nhóm việc ở rail không chờ dashboard, tên là link

Màn: `Admin-Dashboard` `/dashboard` và rail của mọi trang admin.

**Files:**
- Modify: `frontend/projects/admin/src/app/dashboard/dashboard-groups.store.ts`
- Create: `frontend/projects/admin/src/app/dashboard/dashboard-groups.store.spec.ts`
- Modify: `frontend/projects/admin/src/app/dashboard/dashboard.component.html`, `dashboard.component.ts` (annotation)
- Modify: `frontend/projects/admin/src/app/shell/admin-shell.component.ts`
- Test: `dashboard.component.spec.ts`, `shell/admin-shell.component.spec.ts`
- Living doc: `features/theo-doi/dashboard/viec-can-xu-ly.feature`

**Interfaces:**
- Produces: `DashboardGroupsStore.ensureLoaded(): void`, `DashboardGroupsStore.failed: Signal<boolean>`.

**Owns:** `@BR-f14-chinh-hanh-vi-nho-013`, `@BR-f14-chinh-hanh-vi-nho-014`, `@BR-f14-chinh-hanh-vi-nho-015`, `@BR-f14-chinh-hanh-vi-nho-016` | `@ADR-f14-chinh-hanh-vi-nho-009`

- [ ] **Step 1: Test store (đỏ)**

`dashboard-groups.store.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { DashboardGroupsStore } from './dashboard-groups.store';

describe('DashboardGroupsStore', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [{ provide: APP_CONFIG, useValue: { apiBaseUrl: '' } }, { provide: CLIENT_APP, useValue: 'admin' }, provideHttpClient(), provideHttpClientTesting()],
    });
    return { store: TestBed.inject(DashboardGroupsStore), http: TestBed.inject(HttpTestingController) };
  }

  // @BR-f14-chinh-hanh-vi-nho-015 @ADR-f14-chinh-hanh-vi-nho-009: tải một lần, không lọc
  it('loads unfiltered counts once', () => {
    const { store, http } = setup();
    store.ensureLoaded();
    store.ensureLoaded();
    const req = http.expectOne((r) => r.url === '/api/admin/dashboard');
    expect(req.request.params.keys()).toEqual([]);
    req.flush({ today: '2026-11-23', groups: [{ key: 'all', count: 2 }], rows: [] });
    expect(store.groups()).toEqual([{ key: 'all', count: 2 }]);
    store.ensureLoaded();
    http.verify();
  });

  // @BR-f14-chinh-hanh-vi-nho-015: lỗi → failed, không có số
  it('marks failure without counts', () => {
    const { store, http } = setup();
    store.ensureLoaded();
    http.expectOne((r) => r.url === '/api/admin/dashboard').flush({}, { status: 500, statusText: 'Error' });
    expect(store.groups()).toBeNull();
    expect(store.failed()).toBe(true);
  });
});
```

(Kiểm `CLIENT_APP` giá trị admin đúng như các spec admin khác dùng.) Run: `cd frontend && npx ng test admin --watch=false --include="**/dashboard/dashboard-groups.store.spec.ts"` → FAIL.

- [ ] **Step 2: Cài đặt store**

```ts
import { Injectable, inject, signal } from '@angular/core';
import { DashboardApi } from './dashboard.api';
import { DashboardGroup } from './dashboard.models';

/**
 * Số đếm nhóm việc — rail (AdminShell) luôn hiện mục con theo prototype Admin-Dashboard.
 * @BR-f14-chinh-hanh-vi-nho-015 @ADR-f14-chinh-hanh-vi-nho-009: rail tự tải số không lọc một lần khi chưa có; dashboard ghi đè sau mỗi lần tải của nó.
 */
@Injectable({ providedIn: 'root' })
export class DashboardGroupsStore {
  private readonly api = inject(DashboardApi);
  private loading = false;
  readonly groups = signal<DashboardGroup[] | null>(null);
  readonly failed = signal(false);

  ensureLoaded(): void {
    if (this.groups() || this.loading) return;
    this.loading = true;
    this.api.get({ q: '', status: 'all', phase: 'all', group: 'all' }).subscribe({
      next: (d) => {
        this.loading = false;
        this.failed.set(false);
        this.groups.set(d.groups);
      },
      error: () => {
        this.loading = false;
        this.failed.set(true);
      },
    });
  }
}
```

Run store spec → PASS.

- [ ] **Step 3: Test shell + dashboard (đỏ)**

`admin-shell.component.spec.ts`:

```ts
  // @BR-f14-chinh-hanh-vi-nho-015: trang khác dashboard → rail tự tải và luôn có 7 nhóm
  it('shows the task groups on other pages without opening the dashboard', async () => {
    const { fixture, el } = setup([{ path: 'thu-vien/bai-tap', component: BlankPage }]);
    await TestBed.inject(Router).navigateByUrl('/thu-vien/bai-tap');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(el.querySelectorAll('.subnav a.sub').length).toBe(7);
    TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/admin/dashboard').flush({
      today: '2026-11-23', groups: [{ key: 'all', count: 4 }, { key: 'review', count: 2 }], rows: [],
    });
    fixture.detectChanges();
    expect(el.querySelector('.subnav a.sub .cnt')?.textContent?.trim()).toBe('4');
  });
```

Các test shell cũ có `http.verify()`/không mong đợi request dashboard: flush hoặc `match` request `/api/admin/dashboard` trong `setup` (giữ hành vi test cũ).

`dashboard.component.spec.ts`:

```ts
  // @BR-f14-chinh-hanh-vi-nho-013: chưa có dữ liệu → đang tải, không câu rỗng
  it('says it is loading before data arrives', async () => {
    const { el } = await setupWithoutFlush(); // tạo component, KHÔNG flush GET dashboard
    expect(el.querySelector('.table-wrap [aria-busy="true"]')?.textContent?.trim()).toBe('Đang tải việc cần xử lý…');
    expect(el.textContent).not.toContain('Không còn việc trong nhóm này');
  });

  // @BR-f14-chinh-hanh-vi-nho-016: tên học viên dẫn tới hồ sơ
  it('links the student name to the profile', async () => {
    const { el } = await setup();
    expect(el.querySelector('a.name')?.getAttribute('href')).toBe('/hoc-vien/a');
  });
```

(`setupWithoutFlush` = biến thể của helper `setup` sẵn có trong spec bỏ bước `expectOne(...).flush(DATA)`; viết trong spec.) Test BR-014 đã có ("Không tìm thấy học viên phù hợp.") — thêm comment `// @BR-f14-chinh-hanh-vi-nho-014` lên hai test đó. Run admin dashboard + shell specs → FAIL.

- [ ] **Step 4: Cài đặt shell + dashboard**

`admin-shell.component.ts` template: thay `@if (groups(); as list) { … }` bằng khối luôn hiện:

```html
          <!-- Nhóm việc — nguyên văn subnav của prototype Admin-Dashboard (@BR-f08-dashboard-tien-do-014); @BR-f14-chinh-hanh-vi-nho-015 luôn hiện -->
          <div class="subnav">
            @for (g of groupList; track g.key) {
              <a class="sub" routerLink="/dashboard" [queryParams]="g.key === 'all' ? {} : { nhom: g.key }"
                 [attr.aria-current]="currentGroup() === g.key ? 'page' : null">{{ g.label }}@if (countOf(g.key); as c) {<span class="cnt" [class.hot]="g.key === 'review'">{{ c.count }}</span>}</a>
            }
          </div>
```

Lớp:

```ts
  protected readonly groupList = GROUPS;
  protected countOf(key: string): { count: number } | null {
    const g = this.groups()?.find((x) => x.key === key);
    return g ? { count: g.count } : null;
  }

  constructor() {
    // @BR-f14-chinh-hanh-vi-nho-015 @ADR-f14-chinh-hanh-vi-nho-009 NFR-f14-chinh-hanh-vi-nho-003: /dashboard tự đặt số đếm — trang khác thì rail tự tải một lần
    if (!this.router.url.startsWith('/dashboard')) this.groupStore.ensureLoaded();
  }
```

(Giữ `groupLabel` nếu chỗ khác dùng; nếu lớp đã có constructor thì thêm dòng vào đó. Nếu `router.url` lúc khởi tạo là `/` (chưa điều hướng) thì cũng gọi — dashboard sẽ đặt lại khi nó tải.)

`dashboard.component.html` khối `.table-wrap`:

```html
  } @else if (failed()) {
    <p class="empty" role="alert">Không tải được việc cần xử lý. Vui lòng tải lại trang.</p>
  } @else {
    <!-- @BR-f14-chinh-hanh-vi-nho-013 *(suy ra)* đang tải -->
    <p class="empty" aria-busy="true">Đang tải việc cần xử lý…</p>
  }
```

`dashboard.component.ts`: comment `// @BR-f14-chinh-hanh-vi-nho-014` trên `emptyText`; `dashboard.component.html` comment `<!-- @BR-f14-chinh-hanh-vi-nho-016 -->` trên link tên.

- [ ] **Step 5: Chạy test**

`npx ng test admin --watch=false --include="**/dashboard/*.spec.ts" --include="**/shell/*.spec.ts"` → PASS; `npx ng build admin` → OK.

- [ ] **Step 6: Living doc + commit**

`features/theo-doi/dashboard/viec-can-xu-ly.feature`: xoá `@ignore @chua-lam-f14` của scenario `@manual` Rule `@BR-f14-chinh-hanh-vi-nho-013`.

```bash
git add frontend/projects/admin/src/app/dashboard frontend/projects/admin/src/app/shell features/theo-doi/dashboard/viec-can-xu-ly.feature
git commit -m "feat(admin-web): F14 T11 dashboard đang tải, nhóm việc ở rail không chờ dashboard

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 12: [UI] Hồ sơ — tiêu đề theo phase đang chọn, số một chữ số thập phân

Màn: `AdHoSo` `/hoc-vien/:id`.

**Files:**
- Modify: `frontend/projects/admin/src/app/students/progress-format.ts`
- Modify: `frontend/projects/admin/src/app/students/phase-progress.component.ts:15`
- Test: `progress-format.spec.ts`, `phase-progress.component.spec.ts` (+ spec khác kiểm số "7 giờ"/"8": `grep -rn "giờ'\|'8'" frontend/projects/admin/src/app/students/*.spec.ts`)
- Living doc: `features/theo-doi/tien-do/tien-do-phase.feature`

**Owns:** `@BR-f14-chinh-hanh-vi-nho-017`, `@BR-f14-chinh-hanh-vi-nho-018` | `@ADR-f14-chinh-hanh-vi-nho-010`

- [ ] **Step 1: Test (đỏ)**

`progress-format.spec.ts`:

```ts
  // @BR-f14-chinh-hanh-vi-nho-018: đúng một chữ số thập phân (prototype AdHoSo "8,0", "7,0 giờ", "4,8"); bước số nguyên
  it('shows averages with exactly one decimal', () => {
    expect(metricValue('dietAdherence', 8)).toBe('8,0');
    expect(metricValue('sleep', 7)).toBe('7,0 giờ');
    expect(metricValue('weight', 72.66)).toBe('72,7 kg');
    expect(metricValue('steps', 9620)).toBe('9.620');
    expect(metricValue('weight', null)).toBe('—');
    expect(perWeek({ completed: 24, planned: 25 }, 5)).toBe('4,8');
    expect(perWeek({ completed: 20, planned: 20 }, 5)).toBe('4,0');
    expect(changeText(0.2, 'hours')).toBe('+0,2 giờ');
    expect(changeText(1, 'kg')).toBe('+1 kg'); // thay đổi giữ quy tắc cũ (spec OQ-07)
  });
```

`phase-progress.component.spec.ts`:

```ts
  // @BR-f14-chinh-hanh-vi-nho-017: tiêu đề theo phase vừa chọn khi số liệu chưa về / lỗi
  it('titles the progress with the selected phase while loading or failed', async () => {
    const { fixture, el } = setup(); // helper sẵn có: progress của "Phase 2", phases [Phase 1, Phase 2]
    fixture.componentRef.setInput('selectedId', 'p1');
    fixture.componentRef.setInput('failed', true);
    fixture.detectChanges();
    expect(el.querySelector('#h-ss')?.textContent?.trim()).toBe('Chỉ tiêu và thực tế phase 1');
  });
```

(Dùng id/tên phase đúng dữ liệu mẫu của spec — `lower(name)`.) Run admin `**/students/progress-format.spec.ts` và `phase-progress` → FAIL.

- [ ] **Step 2: Cài đặt**

`progress-format.ts`:

```ts
/** @BR-f14-chinh-hanh-vi-nho-018 @ADR-f14-chinh-hanh-vi-nho-010: giá trị trung bình luôn một chữ số thập phân ("8,0", "7,0 giờ"). */
const ONE_FIXED = new Intl.NumberFormat('vi-VN', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
```

Trong `metricValue` đổi mọi `ONE.format(value)` thành `ONE_FIXED.format(value)` (giữ `WHOLE` cho `steps`); `perWeek`: `weeks > 0 ? ONE_FIXED.format(s.completed / weeks) : '—'`. `changeText`, `volumeKg` giữ `ONE`.

`phase-progress.component.ts`:

```ts
  /** @BR-f14-chinh-hanh-vi-nho-017 @ADR-f14-chinh-hanh-vi-nho-010: tên theo phase coach vừa chọn, không theo số liệu đã tải. */
  protected readonly title = computed(() => {
    const id = this.selectedId();
    return this.phases().find((p) => p.id === id)?.name ?? this.progress().phase.name;
  });
```

Template: `<h2 id="h-ss">Chỉ tiêu và thực tế {{ lower(title()) }}</h2>`. (Kiểm tên input `phases` là `input<…>()` — dùng đúng signal.)

- [ ] **Step 3: Chạy test**

`npx ng test admin --watch=false` (toàn bộ admin — sửa assert cũ "7 giờ"/"8"/"4" ở spec so sánh/tổng kết thành "7,0 giờ"/"8,0"/"4,0" và ghi `// @BR-f14-chinh-hanh-vi-nho-018`) → PASS; `npx ng build admin` → OK.

- [ ] **Step 4: Living doc + commit**

`features/theo-doi/tien-do/tien-do-phase.feature`: xoá `@ignore @chua-lam-f14` của scenario `@manual` Rule `@BR-f14-chinh-hanh-vi-nho-017`.

```bash
git add frontend/projects/admin/src/app/students features/theo-doi/tien-do/tien-do-phase.feature
git commit -m "feat(admin-web): F14 T12 tiêu đề tiến độ theo phase chọn, số một chữ số thập phân

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 13: [UI] AD06 — danh sách "Đã nhận xét", nút đánh dấu cạnh link

Màn: `Admin-Review` `/hoc-vien/:id/review/:phaseId/:tuan`.

**Files:**
- Modify: `frontend/projects/admin/src/app/reviews/review-page.component.ts`, `.html` (khối select bài dòng ~186-195; khối link dòng ~145-160), `.scss:54-58`
- Test: `frontend/projects/admin/src/app/reviews/review-page.component.spec.ts`

**Owns:** `@BR-f14-chinh-hanh-vi-nho-012` | `@ADR-f14-chinh-hanh-vi-nho-011`

- [ ] **Step 1: Test (đỏ)**

```ts
  // @BR-f14-chinh-hanh-vi-nho-012: "Đã nhận xét: …" theo thứ tự bài của tuần, bỏ nhận xét trống
  it('lists exercises that already have a comment', async () => {
    const { el, render, fixture } = await setup(); // helper sẵn có: review mới nhất có ≥ 2 bài
    el.querySelector<HTMLButtonElement>('[role="tab"]:nth-child(2)')!.click(); // "Theo bài"
    await render();
    const select = el.querySelector<HTMLSelectElement>('#exs')!;
    const text = el.querySelector<HTMLTextAreaElement>('#fbe')!;
    const names = [...select.options].map((o) => o.textContent?.trim());
    select.value = select.options[1].value; select.dispatchEvent(new Event('change')); await render();
    text.value = 'Tốt'; text.dispatchEvent(new Event('input')); await render();
    select.value = select.options[0].value; select.dispatchEvent(new Event('change')); await render();
    el.querySelector<HTMLTextAreaElement>('#fbe')!.value = '   ';
    el.querySelector<HTMLTextAreaElement>('#fbe')!.dispatchEvent(new Event('input'));
    await render();
    fixture.detectChanges();
    expect(el.querySelector('.commented')?.textContent?.trim()).toBe(`Đã nhận xét: ${names[1]}`);
  });

  // @ADR-f14-chinh-hanh-vi-nho-011: nút đánh dấu nằm cùng hàng với link
  it('puts the mark buttons on the same row as the link', async () => {
    const { el } = await setup();
    const row = el.querySelector('.link-row')!;
    expect(row.querySelector(':scope > a.link')).not.toBeNull();
    expect(row.querySelector(':scope > .marks')).not.toBeNull();
  });
```

Run: `npx ng test admin --watch=false --include="**/reviews/review-page.component.spec.ts"` → FAIL (không có `.commented`).

- [ ] **Step 2: Cài đặt**

`review-page.component.ts`:

```ts
  /** @BR-f14-chinh-hanh-vi-nho-012 @ADR-f14-chinh-hanh-vi-nho-011: bài đã có nhận xét không trống trong phản hồi đang soạn, theo thứ tự bài của tuần. */
  readonly commentedText = computed(() => {
    const comments = this.exerciseComments();
    const names = (this.review()?.exercises ?? []).filter((e) => (comments[e.exerciseId] ?? '').trim()).map((e) => e.name);
    return names.length ? `Đã nhận xét: ${names.join(', ')}` : null;
  });
```

(`this.review()?.exercises` — dùng đúng nguồn danh sách bài mà template dùng cho `r.exercises`.)

`review-page.component.html` ngay sau `</select>`:

```html
          @if (commentedText(); as c) {
            <p class="commented">{{ c }}</p> <!-- *(suy ra)* tech-design F09 §UI -->
          }
```

`review-page.component.scss`:

```scss
.link-row { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; } // @ADR-f14-chinh-hanh-vi-nho-011 *(suy ra)* nút đánh dấu cạnh link
.link-row > .link { flex: 1 1 260px; }
.commented { margin: 6px 0 0; font-size: 13px; color: var(--muted); } // *(suy ra)*
```

(Thay dòng `.link-row { display: flex; flex-direction: column; gap: 6px; }` cũ.)

- [ ] **Step 3: Chạy test**

Review spec → PASS; `npx ng build admin` → OK (budget SCSS chỉ cảnh báo).

- [ ] **Step 4: Commit**

```bash
git add frontend/projects/admin/src/app/reviews
git commit -m "feat(admin-web): F14 T13 AD06 danh sách đã nhận xét, nút đánh dấu cạnh link

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 14: e2e `@web` của F14 + gỡ tag + truy vết

**Files:**
- Modify/Create: `frontend/e2e/steps/*.steps.ts` (file steps học viên/admin sẵn có: `grep -rln "học viên xem lịch tập\|coach xem việc cần xử lý" frontend/e2e/steps`)
- Modify: `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature`, `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`, `features/theo-doi/review/xu-ly-review-tuan.feature`, `features/theo-doi/dashboard/viec-can-xu-ly.feature`, `features/theo-doi/tien-do/tien-do-phase.feature`

**Interfaces:**
- Consumes: mọi thay đổi Task 1–13.

- [ ] **Step 1: Liệt kê step thiếu**

Xoá dòng `@ignore @chua-lam-f14` của mọi scenario `@web` F14 (13 scenario: BR 002, 022 ×2, 005, 008, 011, 012 ×2, 014 ×2, 015, 016, 018). Run: `cd frontend && npx cucumber-js --config e2e/cucumber.mjs --dry-run` → liệt kê step `Undefined`.

- [ ] **Step 2: Viết step**

Với mỗi step Undefined, viết binding trong file steps cùng màn (Playwright `page` từ world sẵn có; dữ liệu dựng qua `support/*-api.ts` sẵn có — đọc các step F11/F12/F08/F09 cùng file để dùng lại helper dựng phase, nhật ký, review; ngày tương đối qua `support/feature-dates`):
- "học viên có phase đã kết thúc hôm qua với một buổi chưa có nhật ký trước đó" → dựng phase bắt đầu 7 ngày trước có buổi mỗi ngày, kết thúc hôm qua; "học viên mở nhật ký của buổi đó" → `page.goto('/nhat-ky/<ngày>')`; Then → `expect(page.locator('.blocked')).toHaveText(...)`.
- "buổi hôm nay có câu …" / "không có câu …" → `expect(page.locator('.hero .desc')).(not.)toContainText(...)`; "học viên đã hoàn thành buổi {Q} hôm nay" → API ghi set + trạng thái Completed.
- "học viên đó có phase {Q} đang chạy, 4 tuần, đã qua ngày kết thúc dự kiến 2 ngày" → phase bắt đầu 29 ngày trước; "lịch đang mở tuần 5, tuần hiện tại" → `[role="tab"][aria-selected="true"]` có text bắt đầu "Tuần 5 (" và kết thúc ", hiện tại".
- "học viên đó có phase {Q} 4 tuần bắt đầu 8 ngày trước, đã kết thúc hôm qua" → "lịch đang mở tuần 2".
- "nhóm {Q} được nêu {Q}" → `section.supp:has(h3:text("Post-workout")) .when` toHaveText.
- Admin: "coach viết nhận xét cho hai bài đầu của tuần 2", "coach đã viết …", "coach xoá hết nhận xét của bài thứ hai", "coach thấy "Đã nhận xét" gồm …" → thao tác tab "Theo bài", `#exs`, `#fbe`, kiểm `.commented`.
- "coach có ít nhất một học viên", "coach tìm học viên {Q}", "coach thấy {Q}", "coach có học viên nhưng không review nào chờ xem", "coach xem nhóm việc {Q}", "học viên {Q} có một review tuần chờ xem", "coach mở thẳng hồ sơ của học viên {Q}", "coach thấy nhóm việc {Q} kèm số đếm không nhỏ hơn 1", "coach có học viên {Q}", "coach chọn tên {Q} trong việc cần xử lý", "coach đang xem hồ sơ của học viên {Q}".
- "học viên {Q} có phase đang chạy theo dõi tuân thủ ăn và ngủ, tuần 1 check-in tuân thủ ăn 8 và ngủ 7 giờ mỗi ngày đã qua", "coach xem tiến độ phase đó trên hồ sơ học viên", "tuần 1 có tuân thủ ăn {Q} và ngủ {Q}".

Mỗi step ghi comment `// @BR-f14-chinh-hanh-vi-nho-0xx` của Rule. Kiểm không trùng biểu thức với step sẵn có (dry-run báo `Ambiguous`).

- [ ] **Step 3: Kiểm**

Run: `cd frontend && npx tsc -p e2e/tsconfig.json --noEmit` (hoặc tsconfig e2e sẵn có) → OK; `npx cucumber-js --config e2e/cucumber.mjs --dry-run` → 0 undefined, 0 ambiguous. e2e thật chạy trên CI.

- [ ] **Step 4: Truy vết + tổng verify**

Run: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-15-f14-chinh-hanh-vi-nho` → mọi BR/ADR có annotation code + test.
Run tuần tự: Domain tests, Application tests, Integration tests, Acceptance `Category!=web&Category!=manual`, `npx ng test client --watch=false`, `npx ng test admin --watch=false`, `npx ng build client`, `npx ng build admin` → tất cả PASS. `grep -rn "chua-lam-f14" features` → không còn dòng nào.

- [ ] **Step 5: Commit**

```bash
git add frontend/e2e features
git commit -m "test(e2e): F14 T14 step @web, gỡ tag chua-lam-f14

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```
