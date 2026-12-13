---
doc-id: 2026-12-14-f11-hom-nay-lich-dinh-duong
status: ready
---

# F11 — Hôm nay, Lịch và giáo án, Dinh dưỡng, Thuật ngữ (web học viên): Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). PO uỷ quyền chốt mọi câu hỏi theo đề xuất (14/12/2026 — spec OQ-02…OQ-09, tech-design OQ-01, OQ-02); plan hiện thực đúng spec + tech-design, không quyết lại.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Học viên xem được phase hiện tại, buổi và chỉ tiêu hôm nay, lịch từng tuần và chi tiết buổi theo phiên bản hiệu lực từng ngày, tự dời buổi trong tuần, xem thực đơn/macro/thực phẩm bổ sung và thuật ngữ; tạm dừng phase huỷ các lần dời từ ngày dừng (BR-f11-hom-nay-lich-dinh-duong-001→024, NFR-f11-hom-nay-lich-dinh-duong-001→004).

**Architecture:** Domain có ba mảnh mới: `Phase.ContentOn(day)` + `StudentSchedule` (lịch học viên dựng trên `PlannedSchedule.Placements`, biết ngày gốc của buổi dời và ngày tạm dừng — ADR-001), `StudentPhases` (chọn phase hiện tại / sắp tới — ADR-002), `SessionRescheduler` (kiểm dời buổi, trả Create/Retarget/Cancel — ADR-003). Application/Client có `StudentPlanReader` dùng chung cho 3 query (`GetMyToday`, `GetMyWeek`, `GetMyNutrition`) và lệnh `MoveMySession` chạy trong transaction + khoá chương trình (ADR-004); DTO học viên riêng (ADR-007); lịch tuần trả sẵn `moveTargets` (ADR-005); `PausePhaseHandler` xoá lần dời từ ngày dừng (ADR-006). Không đổi schema. Web client: 4 màn `/hom-nay`, `/lich-tap`, `/dinh-duong`, `/thuat-ngu` theo prototype, thuật ngữ tĩnh (ADR-008, ADR-009).

**Tech Stack:** .NET 10, EF Core 10, SQL Server 2022, Reqnroll.xUnit, Testcontainers.MsSql · Angular (zoneless, standalone, Signals), Vitest · CucumberJS + Playwright (e2e `@web`).

## Global Constraints

Chép nguyên văn từ CLAUDE.md / spec / tech-design — mọi task ngầm bao gồm mục này.

- Làm trên nhánh `main`, không worktree, không JIRA. Không push. **Không bao giờ commit `.kv/`, `database/tools/`, `docs/FORM…xlsx`, `docs/testing/*`** (chỉ `git add` đúng các path của task).
- Dependency rule (CLAUDE.md): "`Api → Application → Domain`; `Infrastructure → Application, Domain`. Domain **không** tham chiếu EF Core, ASP.NET hay bất kỳ package hạ tầng nào." Không thêm package mới.
- DDD (CLAUDE.md): "Invariant nằm **trong aggregate** (method có tên nghiệp vụ …). Không set property trực tiếp từ bên ngoài. Không dùng anemic model." · "Chỉ tham chiếu aggregate khác bằng Id."
- Thời gian (CLAUDE.md): "Mọi phép tính ngày/tuần dùng `IClock` theo **giờ Việt Nam (UTC+7)**. DB lưu `DateTimeOffset`/UTC; ngày nghiệp vụ dùng `DateOnly`." · "Tuần thứ n = 7 ngày bắt đầu từ `phaseStart + 7*(n-1)`." · "Tuyệt đối không gọi `DateTime.Now` trong Domain/Application." Domain nhận `DateOnly today`; handler lấy `IClock.Today`. Mọi phép tính trong một request dùng cùng một `today`.
- Quy ước chung (spec §1): "mọi ngày theo giờ Việt Nam; "hôm nay" là ngày Việt Nam hiện tại. Tuần n của phase là 7 ngày tập bắt đầu từ ngày bắt đầu + 7 × (n − 1), lùi theo số ngày đã tạm dừng trước đó. Ngày kết thúc dự kiến = ngày bắt đầu + số tuần × 7 − 1 + tổng số ngày đã tạm dừng. … "Nhật ký" của một ngày là bản ghi buổi tập của ngày đó ở bất kỳ trạng thái nào (lưu dở, hoàn thành, bỏ buổi)." Lịch phase chỉ tính qua `PhaseTimeline` (`Phase.TimelineOn(today)`), không tự cộng `7 × Weeks − 1`.
- Bảo mật (CLAUDE.md): "Học viên chỉ truy cập dữ liệu của mình. Kiểm tra ở tầng Application/query (lọc theo `StudentId` từ token), **không** chỉ ẩn trên UI." · "Ghi chú nội bộ của coach không bao giờ có trong DTO của `/api/client`." · `NFR-f11-hom-nay-lich-dinh-duong-001`: "Học viên chỉ xem và chỉ dời buổi trong giáo án của chính mình; phase, buổi, ngày của học viên khác coi như không tồn tại; tài khoản coach không dùng được chức năng dành cho học viên." · `NFR-f11-hom-nay-lich-dinh-duong-002`: "Dữ liệu trả cho học viên không bao giờ chứa ghi chú nội bộ của coach: ghi chú hồ sơ học viên, lý do và mục tiêu phase tiếp theo, thực đơn gốc, lý do và người sửa của phiên bản giáo án, các phiên bản đã huỷ hoặc không áp dụng."
- `NFR-f11-hom-nay-lich-dinh-duong-003`: "Hai lần dời buổi đồng thời trên cùng phase không bao giờ tạo ra một ngày có hai buổi hay một buổi xuất hiện hai lần; lần dời đến sau bị từ chối nếu không còn hợp lệ." → tech-design ADR-004: lệnh dời chạy trong `IUnitOfWork.ExecuteInTransactionAsync`, khoá `IPhaseRepository.LockProgramAsync` TRƯỚC khi nạp phase/moves/nhật ký.
- `NFR-f11-hom-nay-lich-dinh-duong-004`: "Trang Hôm nay hiển thị xong dưới 1 giây trên mạng 4G; API phía học viên p95 dưới 500 ms." → Hôm nay gọi đúng một API; route lazy.
- API (tech-design §3, nguyên văn): "Tất cả trên `ClientControllerBase` (StudentOnly; coach gọi → 403). Không nhận `studentId`; phase của học viên khác, phase Draft, phase Scheduled (với lịch/dinh dưỡng/dời) → 404 `phase.not_found`. Ngày dạng `yyyy-MM-dd`." Bốn endpoint: `GET /api/client/me/today`, `GET /api/client/me/phases/{phaseId}/weeks/{week}` (ngoài 1…số tuần → 400 `plan.week_invalid`), `GET /api/client/me/nutrition`, `POST /api/client/me/phases/{phaseId}/session-moves` `{from, to}` → 204.
- Mã lỗi dời (tech-design §3, nguyên văn): "409 `session_move.coaching_ended`, 409 `session_move.phase_not_running`, 404 `session_move.no_session`, 409 `session_move.logged`, 400 `session_move.past_day`, 400 `session_move.after_end`, 400 `session_move.other_week` (message "Chỉ dời trong cùng tuần. Muốn dời sang tuần khác, hãy liên hệ coach."), 409 `session_move.day_taken` ("Ngày đó đã có buổi tập."), 409 `session_move.day_logged` ("Ngày đó đã có nhật ký."), 400 `session_move.same_day` (from = to)." CLAUDE.md: "Lỗi nghiệp vụ → `DomainException`/Result, map ra `ProblemDetails` (400/404/409). Không trả stack trace."
- Schema: KHÔNG đổi (tech-design "Data Model: N/A"). Không Liquibase changeset, không `dotnet ef migrations`.
- Quy ước code (CLAUDE.md): "Use case theo CQRS nhẹ: `Commands/` và `Queries/`, mỗi use case gồm 1 handler + 1 validator." (validator = kiểm tham số đầu handler) · "Không dùng lazy loading." · Build bật `TreatWarningsAsErrors`.
- Test (CLAUDE.md): "Domain test cho mọi invariant/business rule; integration test cho phân quyền (học viên A không đọc được dữ liệu học viên B, học viên không gọi được `/api/admin`)." Tên test bắt đầu bằng mã (`BR011_…`, `ADR003_…`, `NFR003_…`).
- Annotation truy vết: comment `// @` + id BR/ADR đầy đủ của F11 (vd. `// @BR-f11-hom-nay-lich-dinh-duong-016`, `// @ADR-f11-hom-nay-lich-dinh-duong-003`), id NFR không có `@` (vd. `NFR-f11-hom-nay-lich-dinh-duong-003`), tại code thực thi rule/quyết định và trên test (TS dùng `// @…`). Mỗi id do đúng một task "Owns"; task khác vẫn ghi comment id đó khi chạm.
- Living doc `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`: KHÔNG đổi câu chữ scenario. Ngoại lệ duy nhất: Task 10 thêm MỘT scenario `@web` "Học viên dời buổi trên lịch tập" dưới Rule `@BR-f11-hom-nay-lich-dinh-duong-011` (tech-design §6: "Thêm một kịch bản `@web` e2e cho Hôm nay + dời buổi trên Lịch ở task UI"). Dòng 1 hiện là `@ignore @chua-lam-f11` (tag cả file). Task 4 đổi dòng 1 thành dòng trống-tag (xoá dòng 1) và thêm `    @ignore @chua-lam-f11` ngay TRÊN dòng tag lane (`    @api` / `    @web`) của mọi scenario; các task sau gỡ theo tiêu đề bằng hàm `untag` dưới đây (mục "Lịch tag"). Reqnroll `missingOrPendingStepsOutcome: Error`; binding neo `^…$`, không nhóm bắt tuỳ chọn, mỗi câu step đúng một binding. Cucumber e2e đã lọc `not @ignore` (`frontend/e2e/cucumber.mjs`).
  ```bash
  untag() { # $1 = file .feature, $2 = tiêu đề scenario đầy đủ (sau "Scenario: " / "Scenario Outline: ")
    awk -v t="$2" '
      /^    @ignore @chua-lam-f11$/ { held = $0; next }
      held != "" && /^    @(api|web)$/ { lane = $0; next }
      held != "" { title = $0; sub(/^    Scenario( Outline)?: /, "", title); if (title != t) print held; print lane; held = ""; lane = "" }
      { print }' "$1" > "$1.tmp" && mv "$1.tmp" "$1"; }
  ```
- FE (CLAUDE.md): "`docs/duobexiuuu-coaching-design.html` là **nguồn chuẩn duy nhất** về giao diện. Kích thước, màu sắc, font, cỡ chữ, khoảng cách, bo góc, chiều cao control, layout và câu chữ phải **giống prototype**. Không tự "cải tiến", không dùng giá trị mặc định của thư viện UI" · "Không hard-code mã màu trong component. Luôn dùng `var(--…)`." · "**Breakpoint duy nhất: 880px**" · "H1 trang: ≥ 880px lấy **đúng cỡ của từng page trong prototype** …; < 880px dùng **38px**." · "Client, rộng (≥ 880px): rail `flex: 0 0 240px; padding: 28px 16px; gap: 28px`, main `padding: 40px 48px 56px`." · "Client, hẹp (< 880px): layout cột, main `padding: 16px 20px 24px`, tab bar dưới đáy." · "Lưới 2 cột (rộng): `grid-template-columns: minmax(0,1.25fr) minmax(0,1fr); gap: 28px`. Hẹp: 1 cột, `gap: 20px`." · "Tiếng Việt là ngôn ngữ UI duy nhất ở MVP. Định dạng ngày `dd/MM`, tuần `dd/MM–dd/MM`, số thập phân dùng dấu phẩy (0,3 kg)." · "So sánh trực quan với prototype ở 2 độ rộng **390px** và **≥ 1280px** trước khi coi là xong." · "Accessibility giữ như prototype: `aria-current="page"` cho nav active, `aria-label` cho nav, `aria-hidden` cho icon trang trí." · "Standalone components, Signals, lazy-load theo feature route." Bản trích prototype: `.kv/sdd/f11-prototype-HvHomNay.txt`, `-HvLich.txt`, `-HvDinhDuong.txt`, `-HvThuatNgu.txt`, dữ liệu mẫu `.kv/sdd/f11-prototype-CLIENT-data.txt` (`.kv/` không commit — nếu thiếu, trích lại từ `docs/duobexiuuu-coaching-design.html` dòng 100–145, 146–210, 370–416, 417–461, dòng 65). Phần không có trong prototype ghi *(suy ra)* trong comment. Route client tiếng Việt (ADR-f01-p1-tai-khoan-hoc-vien-010).
- Lệnh verify (máy ít RAM — chạy test **từng project một**, dừng docker compose trước khi chạy suite backend):
  - `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
  - FE: `cd frontend && npx ng test client --watch=false --include="**/<thư mục>/<spec>.spec.ts"`; tổng `npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client`.
  - e2e: `cd frontend && npm run e2e -- --name "<tên scenario>"` trên compose (`AUTH_PERMIT_PER_MINUTE=1000` trong `deploy/.env`).
  - Truy vết: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f11-hom-nay-lich-dinh-duong`.
- Commit message dạng `feat(client): F11 T<N> …` (Task 1–3: `feat(domain): F11 T<N> …`; Task 9–11: `feat(client-web): F11 T<N> …`), kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
  ```

---

## File Structure

```
backend/src/Coaching.Domain/Plans/
  Phase.cs                         M  Task 1 (ContentOn)
  PhaseContent.cs                  M  Task 1 (SessionAt)
  StudentPhases.cs                 C  Task 2
backend/src/Coaching.Domain/Tracking/
  PlannedSchedule.cs               M  Task 1 (SessionPlacement, Placements)
  StudentSchedule.cs               C  Task 1 (StudentSchedule, StudentSession)
  SessionMove.cs                   M  Task 3 (Retarget)
  SessionRescheduler.cs            C  Task 3 (SessionRescheduler, SessionMoveChange, SessionMoveCodes); M Task 5 (TargetsFor)
  ISessionMoveRepository.cs        C  Task 6
backend/src/Coaching.Infrastructure/Tracking/
  SessionMoveRepository.cs         C  Task 6
backend/src/Coaching.Infrastructure/DependencyInjection.cs   M Task 6
backend/src/Coaching.Application/Client/
  StudentPlanReader.cs             C  Task 4
  MyPlanDtos.cs                    C  Task 4; M Task 5, 8
  MyPlanErrors.cs                  C  Task 4; M Task 5, 6
  Queries/GetMyToday.cs            C  Task 4
  Queries/GetMyWeek.cs             C  Task 5
  Queries/GetMyNutrition.cs        C  Task 8
  Commands/MoveMySession.cs        C  Task 6
backend/src/Coaching.Application/DependencyInjection.cs      M Task 4, 5, 6, 8
backend/src/Coaching.Application/Plans/Commands/PausePhase.cs M Task 7
backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs C Task 4; M Task 5, 6, 8
backend/tests/Coaching.Domain.Tests/Plans/StudentPhasesTests.cs, PhaseContentOnTests.cs          C Task 1, 2
backend/tests/Coaching.Domain.Tests/Tracking/StudentScheduleTests.cs, SessionReschedulerTests.cs C Task 1, 3 (M Task 5)
backend/tests/Coaching.Application.Tests/Client/*Tests.cs                                       C Task 4, 5, 6, 7, 8
backend/tests/Coaching.Api.IntegrationTests/Client/*ApiTests.cs                                 C Task 4, 5, 6, 7, 8
backend/tests/Coaching.Acceptance/Support/MyPlanApi.cs           C Task 4; M Task 5, 6, 8
backend/tests/Coaching.Acceptance/Steps/StudentPlanSteps.cs      C Task 4 (Given dựng phase, xem hôm nay)
backend/tests/Coaching.Acceptance/Steps/StudentWeekSteps.cs      C Task 5
backend/tests/Coaching.Acceptance/Steps/SessionMoveSteps.cs      C Task 6 (M Task 7)
backend/tests/Coaching.Acceptance/Steps/StudentNutritionSteps.cs C Task 8
features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature        M Task 4 (tách tag), 4–8, 11 (gỡ tag)
frontend/projects/shared/src/lib/ui/icons.ts                     M Task 9 (calendar, book)
frontend/projects/client/src/app/
  app.routes.ts                    M Task 9, 10, 11
  shell/client-shell.component.ts  M Task 9
  plan/my-plan.models.ts, my-plan.api.ts, plan-format.ts (+ .spec.ts)   C Task 9 (M Task 10, 11)
  home/client-home.component.{ts,html,scss,spec.ts}                     M/C Task 9
  schedule/schedule-page.component.{ts,html,scss,spec.ts}               C Task 10
  nutrition/nutrition-page.component.{ts,html,scss,spec.ts}             C Task 11
  glossary/glossary.data.ts, glossary-page.component.{ts,html,scss,spec.ts} C Task 11
frontend/e2e/steps/student-plan.steps.ts                         C Task 10 (M Task 11)
```

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Domain: `Phase.ContentOn`, `PhaseContent.SessionAt`, `PlannedSchedule.Placements`, `StudentSchedule` (buổi theo ngày, buổi dời giữ nội dung ngày gốc, ngày tạm dừng, quá hạn, sau kết thúc, buổi kế tiếp) | BR 005, 006, 007, 008, 009, 010 · ADR 001 |
| 2 | Domain: `StudentPhases` (phase thấy được, có nội dung, hiện tại, sắp tới, chờ phase hiện tại) | BR 001, 002, 003, 004 · ADR 002 |
| 3 | Domain: `SessionMove.Retarget`, `SessionRescheduler.Plan` (mọi kiểm tra dời, Create/Retarget/Cancel) | BR 011, 012, 013, 014, 015, 016, 017, 018, 020 · ADR 003 |
| 4 | `StudentPlanReader` + `GET /api/client/me/today` + `MyPlanController` + DTO học viên + test cô lập/ghi chú nội bộ + acceptance (tách tag; Given dựng phase dùng chung) | ADR 007 |
| 5 | `GET /api/client/me/phases/{phaseId}/weeks/{week}` + `SessionRescheduler.TargetsFor` (`moveTargets`) | ADR 005 |
| 6 | `ISessionMoveRepository` + `SessionMoveRepository` + `POST …/session-moves` (transaction + khoá chương trình) + test đồng thời + coach thấy buổi ở ngày mới | BR 019 · ADR 004 |
| 7 | Tạm dừng phase huỷ lần dời từ ngày dừng | BR 021 · ADR 006 |
| 8 | `GET /api/client/me/nutrition` (macro = tổng món tính được, thực phẩm bổ sung + ngày dùng) | BR 022, 023 |
| 9 | [UI] Shell 4 mục + route + `MyPlanApi`/`plan-format` + màn **HvHomNay** (`/hom-nay`) | ADR 009 |
| 10 | [UI] Màn **HvLich** (`/lich-tap`) + dời buổi + e2e `@web` (hôm nay + dời buổi) | — |
| 11 | [UI] Màn **HvDinhDuong** (`/dinh-duong`) + **HvThuatNgu** (`/thuat-ngu`, dữ liệu tĩnh) + gỡ tag scenario `@web` thuật ngữ | BR 024 · ADR 008 |

Thứ tự bắt buộc 1 → 2 → … → 11 (9–11 chỉ cần 4–8 đã xong).

---

## Ghép plan (đọc trước khi chạy)

1. **Chữ ký dùng chung (task định nghĩa ghi trong ngoặc — task sau KHÔNG định nghĩa lại):**
   - Domain (Task 1):
     ```csharp
     // Plans/Phase.cs
     public PhaseContent ContentOn(DateOnly day);            // VersionOn(day)?.Content ?? CaptureContent()
     // Plans/PhaseContent.cs (trong record PhaseContent)
     public SessionContent? SessionAt(int weekday);          // Sessions.FirstOrDefault(s => s.Weekday == weekday)
     // Tracking/PlannedSchedule.cs
     public sealed record SessionPlacement(DateOnly Date, DateOnly Origin, string Name);
     public IReadOnlyList<SessionPlacement> Placements(DateOnly from, DateOnly to); // Sessions(from,to) dựng từ đây, chữ ký giữ nguyên
     // Tracking/StudentSchedule.cs
     public sealed record StudentSession(DateOnly Date, DateOnly Origin, SessionContent Content);
     public sealed class StudentSchedule
     {
         public static StudentSchedule Of(Phase phase, IEnumerable<SessionMove> moves, DateOnly today); // phase Running/Paused/Ended
         public Phase Phase { get; }
         public DateOnly Today { get; }
         public PhaseTimeline Timeline { get; }                 // phase.TimelineOn(today)
         public DateOnly LastDay { get; }                       // PlannedSchedule.LastDayOf(...)
         public bool IsPausedOn(DateOnly day);                  // ngày dừng đã qua, hoặc day >= PausedSince khi phase Paused
         public IReadOnlyList<StudentSession> SessionsOn(DateOnly day);   // rỗng: ngày dừng, ngoài [Start, LastDay]
         public IReadOnlyList<StudentSession> Sessions(DateOnly from, DateOnly to);
         public StudentSession? Next();                         // buổi gần nhất có Date > Today, trong [Today+1, LastDay]
         public int? WeekOf(DateOnly day);                      // Timeline.WeekOf(day) khi 1..Weeks, ngoài → null
         public PhaseWeek Week(int number);                     // Timeline.WeekRange(number)
         public PhaseContent ContentOn(DateOnly day);           // Phase.ContentOn(day)
     }
     ```
   - Domain (Task 2) `Plans/StudentPhases.cs`:
     ```csharp
     public static class StudentPhases
     {
         public static bool IsVisible(Phase phase);       // Status != Draft
         public static bool HasContent(Phase phase);      // Running, Paused, Ended
         public static Phase? Current(IReadOnlyList<Phase> phases);                 // sống > Scheduled sớm nhất > Ended EndedOn muộn nhất; bỏ Draft
         public static Phase? Upcoming(IReadOnlyList<Phase> phases, Phase? current); // Scheduled sớm nhất khác current; null nếu không có
         public static bool WaitsForCurrent(Phase upcoming, Phase? current, DateOnly today); // upcoming.StartDate <= today && current?.Status.IsLive() == true
     }
     ```
   - Domain (Task 3) `Tracking/SessionMove.cs` + `Tracking/SessionRescheduler.cs`:
     ```csharp
     public void Retarget(DateOnly to);   // to != FromDate, else DomainException "session_move.same_day"
     public static class SessionMoveCodes { CoachingEnded, PhaseNotRunning, NoSession, Logged, PastDay, AfterEnd, OtherWeek, DayTaken, DayLogged, SameDay } // const string, giá trị = mã tech-design
     public abstract record SessionMoveChange
     {
         public sealed record Create(Guid PhaseId, DateOnly Origin, DateOnly To) : SessionMoveChange;
         public sealed record Retarget(SessionMove Move, DateOnly To) : SessionMoveChange;
         public sealed record Cancel(SessionMove Move) : SessionMoveChange;
     }
     public static class SessionRescheduler
     {
         public static SessionMoveChange Plan(StudentSchedule schedule, IReadOnlyList<SessionMove> moves, IReadOnlySet<DateOnly> loggedDays,
             CoachingStatus coaching, DateOnly from, DateOnly to);   // DomainException(code, message) khi từ chối
         // Task 5 thêm:
         public static IReadOnlyList<DateOnly> TargetsFor(StudentSchedule schedule, IReadOnlyList<SessionMove> moves, IReadOnlySet<DateOnly> loggedDays,
             CoachingStatus coaching, DateOnly from);               // mọi ngày d của tuần chứa from mà Plan(..., from, d) không ném
     }
     ```
   - Domain (Task 6) `Tracking/ISessionMoveRepository.cs`:
     ```csharp
     public interface ISessionMoveRepository
     {
         Task<IReadOnlyList<SessionMove>> ListForUpdateAsync(Guid phaseId, CancellationToken ct = default); // tracked
         void Add(SessionMove move);
         void Remove(SessionMove move);
         Task<int> RemoveFromAsync(Guid phaseId, DateOnly day, CancellationToken ct = default); // FromDate >= day || ToDate >= day; ExecuteDelete
     }
     ```
   - Application (Task 4) `Client/StudentPlanReader.cs` (public sealed — handler public nhận nó qua constructor, CS0051; DI scoped), `Client/MyPlanDtos.cs`, `Client/MyPlanErrors.cs`:
     ```csharp
     public sealed record StudentContext(Student Student, IReadOnlyList<Phase> Phases, Phase? Current, Phase? Upcoming, DateOnly Today);
     public sealed record StudentPhaseView(Phase Phase, StudentSchedule Schedule, IReadOnlyList<SessionMove> Moves, IReadOnlySet<DateOnly> LoggedDays);
     public sealed class StudentPlanReader(ICurrentUser currentUser, IStudentRepository students, IPhaseRepository phases,
         ITrackingRepository tracking, PhaseActivation activation, IClock clock)
     {
         public Task<Result<StudentContext>> LoadAsync(CancellationToken ct);                              // học viên theo token + phase thấy được (đã CatchUp)
         public Task<Result<StudentPhaseView>> LoadPhaseAsync(StudentContext context, Guid phaseId, CancellationToken ct); // 404 PhaseErrors.NotFound khi không thuộc học viên / không HasContent
         public Task<StudentPhaseView?> LoadCurrentAsync(StudentContext context, CancellationToken ct);  // null khi Current null hoặc không HasContent
     }
     public static class MyPlanErrors { public static readonly Error WeekInvalid; /* 400 plan.week_invalid */ public static Error Move(DomainException e); /* Task 6 */ }
     ```
     DTO (record, namespace `Coaching.Application.Client`): `MyTodayDto`, `MyPhaseDto`, `MyUpcomingDto`, `MyWeekStripDto`, `MyStripDayDto`, `MySessionDto`, `MyExerciseDto`, `MyTargetsDto`, `MyTargetDto`, `MyMenuSummaryDto`, `MyNextSessionDto` (Task 4); `MyWeekDto`, `MyDayDto` (Task 5; `MySessionDto.CanMove/MoveTargets` có từ Task 4, Task 4 trả `false`/`[]`); `MyNutritionDto`, `MyNutritionPhaseDto`, `MyMacroDto`, `MyMealDto`, `MyMealItemDto`, `MySupplementDto` (Task 8). Trường đúng như tech-design §3 API Contracts.
   - Handlers: `GetMyTodayHandler(StudentPlanReader reader)` (Task 4), `GetMyWeekHandler(StudentPlanReader reader)` (Task 5), `MoveMySessionHandler(StudentPlanReader reader, IPhaseRepository phases, ISessionMoveRepository moves, IUnitOfWork unitOfWork, ILogger<MoveMySessionHandler> logger)` + `MoveSessionCommand(DateOnly? From, DateOnly? To)` (Task 6), `GetMyNutritionHandler(StudentPlanReader reader)` (Task 8). `PausePhaseHandler` thêm tham số cuối `ISessionMoveRepository sessionMoves` (Task 7).
   - Api (Task 4): `Controllers/Client/MyPlanController.cs` — `sealed class MyPlanController(...) : ClientControllerBase`, route tuyệt đối `~/api/client/me/...`; Task 5, 6, 8 thêm tham số handler + action.
   - Frontend (Task 9): `plan/my-plan.models.ts` (interface TS khớp DTO, camelCase, ngày là chuỗi `yyyy-MM-dd`), `plan/my-plan.api.ts`:
     ```ts
     @Injectable({ providedIn: 'root' }) export class MyPlanApi {
       today(): Observable<MyToday>;
       week(phaseId: string, week: number): Observable<MyWeek>;          // Task 10 dùng
       nutrition(): Observable<MyNutrition>;                              // Task 11 dùng
       move(phaseId: string, from: string, to: string): Observable<void>; // Task 10 dùng
     }
     ```
     `plan/plan-format.ts`: `ddMM(iso)`, `weekRange(startIso, endIso)` ("dd/MM–dd/MM"), `weekdayLong(iso)` ("Thứ Hai" … "Chủ nhật"), `weekdayShort(iso)` ("T2" … "CN"), `formatNumber(n, digits = 0)` (vi-VN), `targetText(kind: 'steps'|'sleep'|'water'|'salt', t: MyTarget | null)`, `doseText(e: MyExercise)` ("3 sets × 8–10 reps · RIR 1–2 · nghỉ 2 phút"), `firstName(fullName)`.
2. **Acceptance — dựng dữ liệu.** Background: `học viên "Phạm Hoàng Quân" đã đăng nhập` (Task 4 bind: tạo học viên + kích hoạt + đăng nhập bằng token học viên, lưu làm "học viên đó"), `hôm nay là "30/11/2026" theo giờ Việt Nam` (binding có sẵn — StudentRegistrationSteps/StudentApi.MoveClockToAsync). Phase dựng bằng hạ tầng có sẵn (`PhaseApi`/`PhaseSessionApi`/`PhaseLifecycleApi.SeedRunningAsync`/`PhaseStateSeeder`/`PhaseVersionApi`/`TrackingSeeder`) — đọc các lớp đó trước khi viết step. Lần dời dựng sẵn (`buổi "…" … đã được dời sang …`) ghi thẳng bảng `SessionMoves` qua `TrackingSeeder` (Task 4 thêm method nếu chưa có), KHÔNG qua API dời (để Given không phụ thuộc Task 6).
3. **Step binding — chủ sở hữu** (task sau dùng lại, KHÔNG bind lại; trước khi bind, grep `backend/tests/Coaching.Acceptance/Steps` xem câu đã có binding chưa):
   - Task 4 `StudentPlanSteps`: `học viên "…" đã đăng nhập`; các Given `học viên đó có phase "…" …` / `học viên "…" có phase "…" đang chạy từ …` dạng CÓ đuôi (`thứ X tập "…"`, `N buổi mỗi tuần`, `buổi "…" thứ X có bài "…"`, `chỉ tiêu bước "…" đến "…"` — mỗi dạng một binding riêng, không dùng một binding đuôi chung vì sẽ trùng step F10). Dạng KHÔNG đuôi `… đang chạy từ "…", N tuần`, `… đã lên lịch bắt đầu "…"` và `phase "…" đã tạm dừng từ "…"` đã có (`DashboardSteps`, `PhaseLifecycleSteps`, `PhasePauseSteps`) — dùng lại, `học viên đó có phase "…" bắt đầu "…", N tuần, …, đã kết thúc ngày "…"`, `… đã lên lịch bắt đầu "…" với buổi "…" có bài "…"`, `học viên đó có phase nháp "…" bắt đầu "…"`, `học viên đó chỉ có phase nháp "…"`, `học viên đó chưa có phase nào`, `học viên đó có <cac_phase>` (các dòng Examples), `… và tiếp tục ngày "…"`, `Bản 2 của phase đó …` (4 câu), `bây giờ là "…" theo giờ Việt Nam`, `học viên đó có trạng thái coaching …`, `học viên đó có ghi chú hồ sơ nội bộ "…"`, `phase "…" có thực đơn gốc và Bản 2 với lý do sửa "…"`, `học viên đó có phase "…" đã kết thúc với lý do và mục tiêu phase tiếp theo "…"`, `buổi "…" thứ X "…" đã được dời sang thứ Y "…"`, `buổi "…" ngày "…" đã có nhật ký …` / `chưa có nhật ký`, `ngày nghỉ thứ X "…" đã có nhật ký`; When `học viên xem trang hôm nay`, `học viên xem giáo án phase "…"`, `học viên "…" xem giáo án phase "…" của học viên "…"`, `coach xem trang hôm nay dành cho học viên`; Then của hôm nay / phase hiện tại / sắp tới / buổi hôm nay / buổi kế tiếp / chỉ tiêu bước / tạm dừng / NFR-001 / NFR-002 / `coach bị từ chối`.
   - Task 5 `StudentWeekSteps`: `học viên xem lịch tuần N của phase "…"`, `học viên xem lịch phase "…" từ "…" tới "…"`, mọi Then `<thứ> "…" có buổi "…"` (một binding với thứ là nhóm bắt `(thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật)`), `… và thứ X "…" có buổi "…"`, `… có buổi "…" với bài "…"`, `các ngày từ "…" tới "…" không có buổi`, `<thứ> "…" là ngày nghỉ`, `tuần N của phase "…" vẫn có N buổi`, `tuần N của phase "…" có đúng một buổi "…", vào <thứ> "…"`, `lịch tuần của phase "…" giữ nguyên` (so với ảnh chụp lịch lấy ngay trước When — so các dòng `SessionMoves` của phase với ảnh chụp `MyPlanApi.SnapshotMovesAsync(phaseId)` mà When dời của Task 6 gọi ngay trước khi gửi lệnh).
   - Task 6 `SessionMoveSteps`: mọi When `học viên dời buổi …` (kể cả bản của học viên khác và `cùng lúc`), mọi Then `việc dời bị từ chối vì …`, `đúng một lần dời thành công, …`, `coach thấy buổi "…" của học viên đó dự kiến vào thứ X "…"`.
   - Task 7 (trong `SessionMoveSteps`; `coach tạm dừng phase "…"` đã có ở `PhasePauseSteps` — dùng lại, KHÔNG bind lại): `buổi "…" trở về thứ X "…" và thứ Y "…" không có buổi`, `buổi "…" của tuần N vẫn vào thứ X "…"`.
   - Task 8 `StudentNutritionSteps`: Given thực đơn / thực phẩm bổ sung, When `học viên xem dinh dưỡng`, Then dinh dưỡng.
   - Task 11 (e2e TS `frontend/e2e/steps/student-plan.steps.ts`): Given/When/Then của scenario thuật ngữ (`@web`).
4. **Lịch tag.** Task 4 tách tag file thành tag từng scenario (50 dòng `    @ignore @chua-lam-f11`), rồi gỡ theo bảng. Số dòng còn lại (`grep -c "@chua-lam-f11" features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`) do từng task ghi ở bước cuối; Task 11 kết thúc ở 0. Scenario cần step của task sau thì gỡ ở task sau (ghi rõ trong task).
5. **Giới hạn đã biết (cho F12):** `MoveMySessionHandler` đọc ngày có nhật ký trước khoá chương trình (khoá chỉ tuần tự hoá các lần dời — NFR-f11-hom-nay-lich-dinh-duong-003). Khi F12 có lệnh ghi nhật ký, F12 phải đọc lại ngày có nhật ký sau khoá (hoặc ghi nhật ký dưới cùng khoá).
6. **Fail tạm chấp nhận:** không có — scenario chưa chạy được bị `@ignore`. Sau mỗi task backend, suite acceptance (filter `Category!=web&Category!=manual`) phải xanh; sau mỗi task, mọi test project đã chạm phải xanh.

---
### Task 1: Domain — `Phase.ContentOn`, `PlannedSchedule.Placements`, `StudentSchedule` (buổi theo ngày, buổi dời giữ nội dung ngày gốc, ngày tạm dừng, quá hạn, sau kết thúc, buổi kế tiếp)

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (thêm `ContentOn` ngay sau `VersionOn`)
- Modify: `backend/src/Coaching.Domain/Plans/PhaseContent.cs` (thêm `SessionAt` trong record `PhaseContent`, ngay sau thuộc tính `Targets`)
- Modify: `backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs` (record `SessionPlacement`, method `Placements`, `Sessions` dựng từ `Placements`)
- Create: `backend/src/Coaching.Domain/Tracking/StudentSchedule.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Tracking/StudentPlanFixtures.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/PhaseContentOnTests.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Tracking/StudentScheduleTests.cs`

**Interfaces:**
- Consumes (có sẵn): `Phase.VersionOn(DateOnly) : PhaseVersion?`, `Phase.CaptureContent() : PhaseContent`, `Phase.TimelineOn(DateOnly) : PhaseTimeline`, `Phase.PausedSince : DateOnly?`, `Phase.Status`, `Phase.CreateVersion(PhaseContent, DateOnly effectiveDate, string? reason, DateOnly today, Guid actorUserId, DateTimeOffset now)`, `Phase.CancelPendingVersion(Guid, DateOnly, DateTimeOffset)`, `Phase.Pause(DateOnly)`, `Phase.Resume(DateOnly)`, `Phase.End(DateOnly, string?, …)`, `PlannedSchedule.Of(Phase, IEnumerable<SessionMove>, DateOnly)`, `PlannedSchedule.LastDay`, `PlannedSchedule.IsPausedOn(DateOnly)`, `PhaseTimeline.WeekOf/WeekRange/ScheduleDateOf/EndDate/Weeks`, `PhaseSession.WeekdayOf(DateOnly)`, `SessionMove.Create(Guid, DateOnly, DateOnly)`, test `PhaseFixtures.Draft/WithSessions/Snapshot`.
- Produces (task sau dùng nguyên chữ ký):
  ```csharp
  // Domain/Plans/Phase.cs
  public PhaseContent ContentOn(DateOnly day);
  // Domain/Plans/PhaseContent.cs (trong record PhaseContent)
  public SessionContent? SessionAt(int weekday);
  // Domain/Tracking/PlannedSchedule.cs
  public sealed record SessionPlacement(DateOnly Date, DateOnly Origin, string Name);
  public IReadOnlyList<SessionPlacement> Placements(DateOnly from, DateOnly to);   // trong PlannedSchedule
  // Domain/Tracking/StudentSchedule.cs
  public sealed record StudentSession(DateOnly Date, DateOnly Origin, SessionContent Content);
  public sealed class StudentSchedule
  {
      public static StudentSchedule Of(Phase phase, IEnumerable<SessionMove> moves, DateOnly today);
      public Phase Phase { get; }
      public DateOnly Today { get; }
      public PhaseTimeline Timeline { get; }
      public DateOnly LastDay { get; }
      public bool IsPausedOn(DateOnly day);
      public IReadOnlyList<StudentSession> SessionsOn(DateOnly day);
      public IReadOnlyList<StudentSession> Sessions(DateOnly from, DateOnly to);
      public StudentSession? Next();
      public int? WeekOf(DateOnly day);
      public PhaseWeek Week(int number);
      public PhaseContent ContentOn(DateOnly day);
  }
  // test: backend/tests/Coaching.Domain.Tests/Tracking/StudentPlanFixtures.cs (Task 3 dùng lại)
  internal static class StudentPlanFixtures
  {
      public static readonly Guid Coach;
      public static DateOnly D(int month, int day, int year = 2026);
      public static DateTimeOffset Now(DateOnly day);
      public static Phase Running(DateOnly? start = null, int weeks = 4);                       // Phase 1: Push T2, Pull T3, Legs T5, Upper T7
      public static Phase Running(DateOnly start, params (string Name, int Weekday)[] sessions); // lịch tuần tuỳ ý
      public static PhaseVersion Version(Phase phase, DateOnly effective, Func<PhaseContent, PhaseContent> change, DateOnly today);
      public static PhaseContent Rename(PhaseContent content, int weekday, string name);
      public static PhaseContent RenameExercise(PhaseContent content, int weekday, string exerciseName);
      public static string? NameOn(StudentSchedule schedule, DateOnly day);
  }
  ```

**Owns:** @BR-f11-hom-nay-lich-dinh-duong-005, @BR-f11-hom-nay-lich-dinh-duong-006, @BR-f11-hom-nay-lich-dinh-duong-007, @BR-f11-hom-nay-lich-dinh-duong-008, @BR-f11-hom-nay-lich-dinh-duong-009, @BR-f11-hom-nay-lich-dinh-duong-010 | @ADR-f11-hom-nay-lich-dinh-duong-001

- [x] **Step 1: Fixture dùng chung cho test lịch học viên**

`backend/tests/Coaching.Domain.Tests/Tracking/StudentPlanFixtures.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>
/// F11: phase mẫu của spec — Phase 1 bắt đầu thứ Hai 30/11/2026, 4 tuần (kết thúc dự kiến 27/12), lịch tuần Push thứ Hai, Pull thứ Ba, Legs thứ Năm,
/// Upper thứ Bảy, mỗi buổi 1 bài "Bench press" (<see cref="PhaseFixtures.Snapshot"/>). Phát hành ngày bắt đầu → Đang chạy kèm Bản 1.
/// </summary>
internal static class StudentPlanFixtures
{
    public static readonly Guid Coach = Guid.NewGuid();

    public static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    public static DateTimeOffset Now(DateOnly day) => new(day.ToDateTime(new TimeOnly(8, 0)), TimeSpan.FromHours(7));

    public static Phase Running(DateOnly? start = null, int weeks = 4)
    {
        var begin = start ?? D(11, 30);
        return Publish(PhaseFixtures.WithSessions(PhaseFixtures.Draft(begin, weeks, 4, "Phase 1"),
            ("Push", 0, 1), ("Pull", 1, 1), ("Legs", 3, 1), ("Upper", 5, 1)), begin);
    }

    /// <summary>Phase 1 Đang chạy từ <paramref name="start"/>, 4 tuần, lịch tuần là <paramref name="sessions"/> (0 = thứ Hai … 6 = Chủ nhật).</summary>
    public static Phase Running(DateOnly start, params (string Name, int Weekday)[] sessions) =>
        Publish(PhaseFixtures.WithSessions(PhaseFixtures.Draft(start, 4, sessions.Length, "Phase 1"),
            sessions.Select(s => (s.Name, (int?)s.Weekday, 1)).ToArray()), start);

    /// <summary>Phiên bản mới có hiệu lực <paramref name="effective"/>, tạo "hôm nay" <paramref name="today"/> (chờ nếu sau hôm nay).</summary>
    public static PhaseVersion Version(Phase phase, DateOnly effective, Func<PhaseContent, PhaseContent> change, DateOnly today) =>
        phase.CreateVersion(change(phase.CaptureContent()), effective, "đổi lịch tuần", today, Coach, Now(today));

    public static PhaseContent Rename(PhaseContent content, int weekday, string name) =>
        content with { Sessions = content.Sessions.Select(s => s.Weekday == weekday ? s with { Name = name } : s).ToList() };

    public static PhaseContent RenameExercise(PhaseContent content, int weekday, string exerciseName) =>
        content with
        {
            Sessions = content.Sessions
                .Select(s => s.Weekday == weekday
                    ? s with { Exercises = s.Exercises.Select(e => e with { Snapshot = e.Snapshot with { Name = exerciseName } }).ToList() }
                    : s)
                .ToList(),
        };

    public static string? NameOn(StudentSchedule schedule, DateOnly day) => schedule.SessionsOn(day).SingleOrDefault()?.Content.Name;

    private static Phase Publish(Phase phase, DateOnly start)
    {
        phase.Publish(start, programHasRunning: false, startToday: false, Now(start), Coach);
        return phase;
    }
}
```

- [x] **Step 2: Domain test `Phase.ContentOn` + `PhaseContent.SessionAt` (đỏ — chưa có method)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseContentOnTests.cs`:

```csharp
using Coaching.Domain.Plans;
using static Coaching.Domain.Tests.Tracking.StudentPlanFixtures;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F11: nội dung một ngày theo phiên bản có hiệu lực ngày đó (Phase 1 từ thứ Hai 30/11/2026, Legs thứ Năm).</summary>
public sealed class PhaseContentOnTests
{
    private const int Thursday = 3;

    private static ActivityTargets Steps(decimal from, decimal to) =>
        new(new ActivityTarget(TargetKind.Range, from, to), null, null, null, null);

    // @BR-f11-hom-nay-lich-dinh-duong-005: bản 2 chờ hiệu lực từ thứ Năm 03/12 (tạo hôm 30/11) → 02/12 theo bản 1, từ 03/12 theo bản 2 (buổi + chỉ tiêu)
    [Fact]
    public void BR005_Each_day_uses_the_version_effective_that_day()
    {
        var phase = Running();
        Version(phase, D(12, 3), c => Rename(c, Thursday, "Lower") with { Targets = Steps(10_000m, 12_000m) }, today: D(11, 30));

        Assert.Equal("Legs", phase.ContentOn(D(12, 2)).SessionAt(Thursday)!.Name);
        Assert.Equal("Lower", phase.ContentOn(D(12, 3)).SessionAt(Thursday)!.Name);
        Assert.Null(phase.ContentOn(D(12, 2)).Targets.Steps);
        Assert.Equal(new ActivityTarget(TargetKind.Range, 10_000m, 12_000m), phase.ContentOn(D(12, 10)).Targets.Steps);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005: hôm nay 24/11, bản 2 hiệu lực từ 24/11 → 24/11 theo bản 2; 23/11 (kể cả 23:59 giờ VN — handler truyền
    // IClock.Today) vẫn theo bản 1
    [Fact]
    public void BR005_Version_applies_from_its_effective_day_not_before()
    {
        var phase = Running(D(11, 16));
        Version(phase, D(11, 24), c => c with { Targets = Steps(10_000m, 12_000m) }, today: D(11, 23));

        Assert.Null(phase.ContentOn(D(11, 23)).Targets.Steps);
        Assert.Equal(10_000m, phase.ContentOn(D(11, 24)).Targets.Steps!.From);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005: bản đã huỷ không làm đổi buổi học viên thấy
    [Fact]
    public void BR005_Cancelled_version_never_changes_the_day()
    {
        var phase = Running();
        var v2 = Version(phase, D(12, 3), c => Rename(c, Thursday, "Lower"), today: D(11, 30));
        phase.CancelPendingVersion(v2.Id, D(11, 30), Now(D(11, 30)));

        Assert.Equal("Legs", phase.ContentOn(D(12, 3)).SessionAt(Thursday)!.Name);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005: phase kết thúc trước ngày hiệu lực → bản chờ "không áp dụng", không bao giờ là nội dung của ngày nào
    [Fact]
    public void BR005_Version_not_applied_after_end_never_changes_the_day()
    {
        var phase = Running();
        Version(phase, D(12, 10), c => Rename(c, Thursday, "Lower"), today: D(11, 30));
        phase.End(D(12, 5), "Đạt mục tiêu");

        Assert.Equal("Legs", phase.ContentOn(D(12, 10)).SessionAt(Thursday)!.Name);
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-001: phase chưa có phiên bản → nội dung hiện tại; thứ không có buổi → null
    [Fact]
    public void ADR001_Phase_without_versions_uses_current_content()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(12, 7), 4, 1, "Phase 2"), ("Push", 0, 1));

        Assert.True(phase.ContentOn(D(12, 8)).SameAs(phase.CaptureContent()));
        Assert.Equal("Push", phase.ContentOn(D(12, 8)).SessionAt(0)!.Name);
        Assert.Null(phase.ContentOn(D(12, 8)).SessionAt(2));
    }
}
```

- [x] **Step 3: Chạy — đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseContentOnTests"`
Expected: FAIL build — `'Phase' does not contain a definition for 'ContentOn'`, `'PhaseContent' does not contain a definition for 'SessionAt'`.

- [x] **Step 4: `Phase.ContentOn` và `PhaseContent.SessionAt`**

`backend/src/Coaching.Domain/Plans/Phase.cs` — thêm ngay sau method `VersionOn` (trước `LatestContent`):

```csharp
    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-005 @ADR-f11-hom-nay-lich-dinh-duong-001: nội dung (buổi, chỉ tiêu, thực đơn, thực phẩm bổ sung) của ngày
    /// <paramref name="day"/> — bản chụp của phiên bản áp dụng ngày đó (<see cref="VersionOn"/>, nguồn duy nhất), không có thì nội dung hiện tại. Bản đã huỷ
    /// / không áp dụng không bao giờ được dùng (VersionOn đã loại).
    /// </summary>
    public PhaseContent ContentOn(DateOnly day) => VersionOn(day)?.Content ?? CaptureContent();
```

`backend/src/Coaching.Domain/Plans/PhaseContent.cs` — trong record `PhaseContent`, thêm ngay sau dòng `public ActivityTargets Targets { get; init; } = Targets ?? ActivityTargets.Empty;`:

```csharp

    /// <summary>@ADR-f11-hom-nay-lich-dinh-duong-001: buổi xếp vào thứ <paramref name="weekday"/> (0 = Thứ Hai … 6 = Chủ nhật) của lịch tuần mẫu; null = ngày nghỉ.</summary>
    public SessionContent? SessionAt(int weekday) => Sessions.FirstOrDefault(s => s.Weekday == weekday);
```

- [x] **Step 5: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseContentOnTests"`
Expected: PASS (5 test).

- [x] **Step 6: Domain test `StudentSchedule` + `PlannedSchedule.Placements` (đỏ — chưa có lớp)**

`backend/tests/Coaching.Domain.Tests/Tracking/StudentScheduleTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.StudentPlanFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>
/// F11: lịch của học viên — Phase 1 bắt đầu thứ Hai 30/11/2026, 4 tuần (kết thúc dự kiến 27/12), Push thứ Hai, Pull thứ Ba, Legs thứ Năm, Upper thứ Bảy.
/// </summary>
public sealed class StudentScheduleTests
{
    private const int Monday = 0;
    private const int Tuesday = 1;
    private const int Thursday = 3;

    // @ADR-f11-hom-nay-lich-dinh-duong-001: Placements cho biết ngày gốc của buổi dời; Sessions (F08) giữ nguyên kết quả
    [Fact]
    public void ADR001_Placements_keep_the_origin_of_a_moved_session()
    {
        var phase = Running();
        var moves = new[] { SessionMove.Create(phase.Id, D(11, 30), D(12, 2)) };

        var planned = PlannedSchedule.Of(phase, moves, D(11, 30));

        Assert.Equal(new[]
        {
            new SessionPlacement(D(12, 1), D(12, 1), "Pull"),
            new SessionPlacement(D(12, 2), D(11, 30), "Push"),
            new SessionPlacement(D(12, 3), D(12, 3), "Legs"),
            new SessionPlacement(D(12, 5), D(12, 5), "Upper"),
        }, planned.Placements(D(11, 30), D(12, 6)));
        Assert.Equal(
            planned.Placements(D(11, 30), D(12, 6)).Select(p => new PlannedSession(p.Date, p.Name)),
            planned.Sessions(D(11, 30), D(12, 6)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005: bản 2 chờ hiệu lực từ thứ Năm 03/12 đổi thứ Ba → "Back", thứ Năm → "Lower"; xem hôm 30/11 → thứ Ba 01/12 vẫn
    // "Pull", thứ Năm 03/12 là "Lower", thứ Ba tuần 2 (08/12) là "Back"
    [Fact]
    public void BR005_Week_follows_the_pending_version_from_its_effective_day()
    {
        var phase = Running();
        Version(phase, D(12, 3), c => Rename(Rename(c, Tuesday, "Back"), Thursday, "Lower"), today: D(11, 30));

        var schedule = StudentSchedule.Of(phase, [], D(11, 30));

        Assert.Equal("Pull", NameOn(schedule, D(12, 1)));
        Assert.Equal("Lower", NameOn(schedule, D(12, 3)));
        Assert.Equal("Back", NameOn(schedule, D(12, 8)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-006: Push thứ Hai 30/11 (bản 1, bài "Bench press") dời sang thứ Tư 02/12; bản 2 hiệu lực từ 01/12 đổi bài của Push
    // thành "Chest Press" → thứ Tư 02/12 vẫn là bài của bản 1; Push thứ Hai 07/12 theo bản 2
    [Fact]
    public void BR006_Moved_session_keeps_the_content_of_its_origin_day()
    {
        var phase = Running();
        Version(phase, D(12, 1), c => RenameExercise(c, Monday, "Chest Press"), today: D(11, 30));
        var moves = new[] { SessionMove.Create(phase.Id, D(11, 30), D(12, 2)) };

        var schedule = StudentSchedule.Of(phase, moves, D(11, 30));

        var moved = Assert.Single(schedule.SessionsOn(D(12, 2)));
        Assert.Equal((D(12, 2), D(11, 30), "Push"), (moved.Date, moved.Origin, moved.Content.Name));
        Assert.Equal("Bench press", Assert.Single(moved.Content.Exercises).Snapshot.Name);
        Assert.Empty(schedule.SessionsOn(D(11, 30)));
        Assert.Equal("Chest Press", Assert.Single(Assert.Single(schedule.SessionsOn(D(12, 7))).Content.Exercises).Snapshot.Name);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-006: dời cùng phiên bản → thứ Tư có đúng bài của Push
    [Fact]
    public void BR006_Moved_session_in_the_same_version_keeps_its_exercises()
    {
        var phase = Running();
        var push = phase.ContentOn(D(11, 30)).SessionAt(Monday)!;
        var moves = new[] { SessionMove.Create(phase.Id, D(11, 30), D(12, 2)) };

        var moved = Assert.Single(StudentSchedule.Of(phase, moves, D(11, 30)).SessionsOn(D(12, 2)));

        Assert.Equal(push, moved.Content);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-007: phase tạm dừng từ 04/12, hôm nay 05/12 (thứ Bảy, Upper) → hôm nay và mọi ngày sau không có buổi, không có buổi
    // kế tiếp; ngày trước khi dừng vẫn có buổi
    [Fact]
    public void BR007_Paused_phase_has_no_session_from_the_pause_day()
    {
        var phase = Running();
        phase.Pause(D(12, 4));

        var schedule = StudentSchedule.Of(phase, [], D(12, 5));

        Assert.Empty(schedule.SessionsOn(D(12, 5)));
        Assert.True(schedule.IsPausedOn(D(12, 5)));
        Assert.True(schedule.IsPausedOn(D(12, 10)));
        Assert.Empty(schedule.Sessions(D(12, 4), D(12, 20)));
        Assert.Null(schedule.Next());
        Assert.Equal("Legs", NameOn(schedule, D(12, 3)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-007: đã dừng 04/12–08/12 rồi tiếp tục 09/12 → 04/12–08/12 không có buổi
    [Fact]
    public void BR007_Past_pause_days_have_no_session()
    {
        var phase = Running();
        phase.Pause(D(12, 4));
        phase.Resume(D(12, 9));

        var schedule = StudentSchedule.Of(phase, [], D(12, 10));

        Assert.Empty(schedule.Sessions(D(12, 4), D(12, 8)));
        Assert.True(schedule.IsPausedOn(D(12, 6)));
        Assert.False(schedule.IsPausedOn(D(12, 9)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-008: kết thúc dự kiến 27/12, hôm nay thứ Hai 28/12, phase vẫn Đang chạy → hôm nay có Push
    [Fact]
    public void BR008_Overdue_running_phase_still_has_a_session_today()
    {
        var schedule = StudentSchedule.Of(Running(), [], D(12, 28));

        Assert.Equal("Push", NameOn(schedule, D(12, 28)));
        Assert.Equal(D(12, 28), schedule.LastDay);
        Assert.Null(schedule.WeekOf(D(12, 28)));
        Assert.Equal(4, schedule.WeekOf(D(12, 27)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-009: phase kết thúc 20/12, hôm nay thứ Hai 21/12 → không có buổi; trước ngày kết thúc vẫn có
    [Fact]
    public void BR009_Ended_phase_has_no_session_after_the_actual_end()
    {
        var phase = Running();
        phase.End(D(12, 20), "Đạt mục tiêu");

        var schedule = StudentSchedule.Of(phase, [], D(12, 21));

        Assert.Empty(schedule.SessionsOn(D(12, 21)));
        Assert.Equal("Upper", NameOn(schedule, D(12, 19)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-010: hôm nay thứ Hai 30/11 → buổi kế tiếp Pull thứ Ba 01/12
    [Fact]
    public void BR010_Next_session_is_the_nearest_after_today()
    {
        var next = StudentSchedule.Of(Running(), [], D(11, 30)).Next();

        Assert.Equal((D(12, 1), "Pull"), (next!.Date, next.Content.Name));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-010: Pull dời từ thứ Ba 01/12 sang thứ Tư 02/12 → buổi kế tiếp Pull thứ Tư 02/12
    [Fact]
    public void BR010_Next_session_counts_moved_sessions()
    {
        var phase = Running();
        var moves = new[] { SessionMove.Create(phase.Id, D(12, 1), D(12, 2)) };

        var next = StudentSchedule.Of(phase, moves, D(11, 30)).Next();

        Assert.Equal((D(12, 2), D(12, 1), "Pull"), (next!.Date, next.Origin, next.Content.Name));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-010: phase kết thúc hôm nay 20/12 → không có buổi kế tiếp
    [Fact]
    public void BR010_No_next_session_when_the_phase_ended_today()
    {
        var phase = Running();
        phase.End(D(12, 20), "Đạt mục tiêu");

        Assert.Null(StudentSchedule.Of(phase, [], D(12, 20)).Next());
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-001: chỉ phase có nội dung cho học viên (Đang chạy, Tạm dừng, Đã kết thúc) mới có lịch
    [Fact]
    public void ADR001_Scheduled_phase_has_no_student_schedule()
    {
        var phase = PhaseFixtures.Publishable(D(12, 28), name: "Phase 2");
        phase.Publish(D(11, 30), programHasRunning: false, startToday: false);

        Assert.Throws<InvalidOperationException>(() => StudentSchedule.Of(phase, [], D(11, 30)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-001: tuần theo PhaseTimeline (tuần 1 = 30/11–06/12)
    [Fact]
    public void ADR001_Weeks_follow_the_phase_timeline()
    {
        var schedule = StudentSchedule.Of(Running(), [], D(11, 30));

        Assert.Equal(new PhaseWeek(1, D(11, 30), D(12, 6)), schedule.Week(1));
        Assert.Equal(1, schedule.WeekOf(D(12, 6)));
        Assert.Equal(2, schedule.WeekOf(D(12, 7)));
    }
}
```

- [x] **Step 7: Chạy — đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~StudentScheduleTests"`
Expected: FAIL build — `The type or namespace name 'StudentSchedule' could not be found`, `'SessionPlacement' could not be found`.

- [x] **Step 8: `PlannedSchedule.Placements`**

`backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs` — thêm record ngay sau dòng `public sealed record PlannedSession(DateOnly Date, string Name);`:

```csharp

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-001: một buổi dự kiến kèm ngày gốc — <see cref="Origin"/> = ngày theo lịch trước khi dời (= <see cref="Date"/> khi
/// không dời). Lịch học viên lấy nội dung buổi theo ngày gốc (@BR-f11-hom-nay-lich-dinh-duong-006).
/// </summary>
public sealed record SessionPlacement(DateOnly Date, DateOnly Origin, string Name);
```

Thay toàn bộ method `Sessions(DateOnly from, DateOnly to)` (kể cả summary phía trên) bằng:

```csharp
    /// <summary>
    /// @BR-f08-dashboard-tien-do-007 @BR-f08-dashboard-tien-do-019: buổi dự kiến có ngày (sau khi dời) trong [<paramref name="from"/>, <paramref name="to"/>] ∩
    /// phase. Mỗi buổi đúng một lần: ngày gốc đã dời đi không còn buổi; buổi dời tới được tính ở ngày mới.
    /// </summary>
    public IReadOnlyList<PlannedSession> Sessions(DateOnly from, DateOnly to) =>
        Placements(from, to).Select(p => new PlannedSession(p.Date, p.Name)).ToList();

    /// <summary>
    /// @ADR-f11-hom-nay-lich-dinh-duong-001: như <see cref="Sessions"/>, kèm ngày gốc của từng buổi — buổi theo lịch có Origin = Date, buổi dời có Origin =
    /// ngày gốc (tên buổi theo phiên bản của ngày gốc như F08).
    /// </summary>
    public IReadOnlyList<SessionPlacement> Placements(DateOnly from, DateOnly to)
    {
        var lo = from > Start ? from : Start;
        var hi = to < LastDay ? to : LastDay;
        var movedFrom = _moves.Select(m => m.FromDate).ToHashSet();
        var result = new List<SessionPlacement>();
        for (var day = lo; day <= hi; day = day.AddDays(1))
        {
            if (!movedFrom.Contains(day) && SessionOn(day) is { } name)
                result.Add(new SessionPlacement(day, day, name));
        }
        foreach (var move in _moves)
        {
            if (move.ToDate >= lo && move.ToDate <= hi && !IsPausedOn(move.ToDate) && Contains(move.FromDate) && SessionOn(move.FromDate) is { } name)
                result.Add(new SessionPlacement(move.ToDate, move.FromDate, name));
        }
        return result.OrderBy(p => p.Date).ToList();
    }
```

- [x] **Step 9: `StudentSchedule`**

`backend/src/Coaching.Domain/Tracking/StudentSchedule.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>Một buổi học viên thấy: ngày tập (sau khi dời), ngày gốc và nội dung buổi (bài, liều, ghi chú) theo phiên bản của ngày gốc.</summary>
public sealed record StudentSession(DateOnly Date, DateOnly Origin, SessionContent Content);

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-001: lịch của học viên cho một phase có nội dung (Đang chạy, Tạm dừng, Đã kết thúc) — dựng trên
/// <see cref="PlannedSchedule"/> (nguồn duy nhất của "ngày nào có buổi", đã áp dời buổi và ngày dừng), thêm nội dung buổi theo ngày gốc và các ngày từ
/// ngày tạm dừng của phase đang Tạm dừng. Trang Hôm nay, lịch tuần và kiểm dời buổi dùng chung lớp này. Mọi phép tính dùng cùng <see cref="Today"/>.
/// </summary>
public sealed class StudentSchedule
{
    private readonly PlannedSchedule _planned;

    private StudentSchedule(Phase phase, PlannedSchedule planned, DateOnly today)
    {
        Phase = phase;
        _planned = planned;
        Today = today;
        Timeline = phase.TimelineOn(today);
    }

    public Phase Phase { get; }

    public DateOnly Today { get; }

    /// <summary>Lịch phase tính tới hôm nay (khoảng dừng đang mở tính tới hôm qua — ADR-f10-chuyen-phase-002).</summary>
    public PhaseTimeline Timeline { get; }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-008 @BR-f11-hom-nay-lich-dinh-duong-009: ngày cuối có buổi — phase Đã kết thúc: ngày kết thúc thực tế; Đang chạy đã
    /// quá ngày kết thúc dự kiến: hôm nay; còn lại: ngày kết thúc dự kiến (PlannedSchedule.LastDayOf).
    /// </summary>
    public DateOnly LastDay => _planned.LastDay;

    public static StudentSchedule Of(Phase phase, IEnumerable<SessionMove> moves, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(moves);
        if (phase.Status is not (PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended))
            throw new InvalidOperationException("Chỉ phase Đang chạy, Tạm dừng hoặc Đã kết thúc có lịch cho học viên.");
        return new StudentSchedule(phase, PlannedSchedule.Of(phase, moves, today), today);
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-007: ngày phase đang hoặc đã tạm dừng — ngày trong khoảng dừng đã qua, và với phase đang Tạm dừng mọi ngày từ ngày tạm
    /// dừng trở đi (lịch sau đó chưa biết cho tới khi coach tiếp tục).
    /// </summary>
    public bool IsPausedOn(DateOnly day) =>
        _planned.IsPausedOn(day) || (Phase.Status == PhaseStatus.Paused && Phase.PausedSince is { } since && day >= since);

    public IReadOnlyList<StudentSession> SessionsOn(DateOnly day) => Sessions(day, day);

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-006 @BR-f11-hom-nay-lich-dinh-duong-007 @BR-f11-hom-nay-lich-dinh-duong-008
    /// @BR-f11-hom-nay-lich-dinh-duong-009: buổi có ngày trong [<paramref name="from"/>, <paramref name="to"/>] ∩ [ngày bắt đầu, <see cref="LastDay"/>], trừ
    /// ngày tạm dừng; nội dung buổi theo phiên bản của ngày gốc.
    /// </summary>
    public IReadOnlyList<StudentSession> Sessions(DateOnly from, DateOnly to) =>
        _planned.Placements(from, to)
            .Where(p => !IsPausedOn(p.Date))
            .Select(p => ContentOf(p.Origin) is { } content ? new StudentSession(p.Date, p.Origin, content) : null)
            .OfType<StudentSession>()
            .ToList();

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-010: buổi dự kiến gần nhất sau hôm nay trong phase (đã tính dời buổi); null = không còn buổi.</summary>
    public StudentSession? Next() =>
        Today >= LastDay ? null : Sessions(Today.AddDays(1), LastDay).FirstOrDefault();

    /// <summary>Tuần 1…số tuần chứa <paramref name="day"/>; ngày dừng, trước ngày bắt đầu hoặc sau tuần cuối (quá hạn) → null.</summary>
    public int? WeekOf(DateOnly day) => Timeline.WeekOf(day) is { } week && week <= Timeline.Weeks ? week : null;

    public PhaseWeek Week(int number) => Timeline.WeekRange(number);

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-005: chỉ tiêu, thực đơn, thực phẩm bổ sung của một ngày.</summary>
    public PhaseContent ContentOn(DateOnly day) => Phase.ContentOn(day);

    // @BR-f11-hom-nay-lich-dinh-duong-006: buổi = buổi xếp vào thứ của ngày "theo lịch gốc" của ngày gốc, trong phiên bản có hiệu lực ở ngày gốc
    private SessionContent? ContentOf(DateOnly origin) =>
        Phase.ContentOn(origin).SessionAt(PhaseSession.WeekdayOf(Timeline.ScheduleDateOf(origin) ?? origin));
}
```

- [x] **Step 10: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~StudentScheduleTests|FullyQualifiedName~PhaseContentOnTests|FullyQualifiedName~PlannedScheduleTests"`
Expected: PASS (13 + 5 test mới, test PlannedSchedule F08 giữ xanh).

- [x] **Step 11: Cả project Domain.Tests**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS toàn bộ (test F08/F10 dùng `PlannedSchedule.Sessions` không đổi kết quả).

- [x] **Step 12: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Plans/PhaseContent.cs \
  backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs backend/src/Coaching.Domain/Tracking/StudentSchedule.cs \
  backend/tests/Coaching.Domain.Tests/Tracking/StudentPlanFixtures.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseContentOnTests.cs \
  backend/tests/Coaching.Domain.Tests/Tracking/StudentScheduleTests.cs
git commit -m "$(cat <<'EOF'
feat(domain): F11 T1 nội dung theo ngày, Placements và lịch học viên StudentSchedule

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 2: Domain — `StudentPhases` (phase thấy được, có nội dung, hiện tại, sắp tới, chờ phase hiện tại)

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/StudentPhases.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/StudentPhasesTests.cs`

**Interfaces:**
- Consumes (có sẵn): `Phase.Status`, `Phase.StartDate`, `Phase.EndedOn`, `PhaseStatusExtensions.IsLive(this PhaseStatus)`, `Phase.Publish/Pause/End`, test `PhaseFixtures.Draft/Publishable`, `StudentPlanFixtures.D` (Task 1).
- Produces:
  ```csharp
  // Domain/Plans/StudentPhases.cs
  public static class StudentPhases
  {
      public static bool IsVisible(Phase phase);
      public static bool HasContent(Phase phase);
      public static Phase? Current(IReadOnlyList<Phase> phases);
      public static Phase? Upcoming(IReadOnlyList<Phase> phases, Phase? current);
      public static bool WaitsForCurrent(Phase upcoming, Phase? current, DateOnly today);
  }
  ```

**Owns:** @BR-f11-hom-nay-lich-dinh-duong-001, @BR-f11-hom-nay-lich-dinh-duong-002, @BR-f11-hom-nay-lich-dinh-duong-003, @BR-f11-hom-nay-lich-dinh-duong-004 | @ADR-f11-hom-nay-lich-dinh-duong-002

- [x] **Step 1: Domain test (đỏ — chưa có lớp)**

`backend/tests/Coaching.Domain.Tests/Plans/StudentPhasesTests.cs`:

```csharp
using Coaching.Domain.Plans;
using static Coaching.Domain.Tests.Tracking.StudentPlanFixtures;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F11: phase học viên thấy và phase hiện tại. "Hôm nay" mặc định 30/11/2026.</summary>
public sealed class StudentPhasesTests
{
    private static readonly DateOnly Today = D(11, 30);

    private static Phase Draft(string name, DateOnly start) => PhaseFixtures.Draft(start, 4, 5, name);

    private static Phase Scheduled(string name, DateOnly start)
    {
        var phase = PhaseFixtures.Publishable(start, name: name);
        phase.Publish(Today, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        return phase;
    }

    private static Phase Running(string name, DateOnly start)
    {
        var phase = PhaseFixtures.Publishable(start, name: name);
        phase.Publish(start, programHasRunning: false, startToday: false);
        return phase;
    }

    private static Phase Paused(string name, DateOnly start, DateOnly since)
    {
        var phase = Running(name, start);
        phase.Pause(since);
        return phase;
    }

    private static Phase Ended(string name, DateOnly start, DateOnly endedOn)
    {
        var phase = Running(name, start);
        phase.End(endedOn, "Đạt mục tiêu");
        return phase;
    }

    // @BR-f11-hom-nay-lich-dinh-duong-001: phase Đang chạy, Tạm dừng, Đã kết thúc có nội dung cho học viên
    [Fact]
    public void BR001_Running_paused_and_ended_phases_show_their_content()
    {
        Assert.True(StudentPhases.HasContent(Running("Phase 1", D(11, 30))));
        Assert.True(StudentPhases.HasContent(Paused("Phase 1", D(11, 30), D(11, 30))));
        Assert.True(StudentPhases.HasContent(Ended("Phase 1", D(11, 2), D(11, 29))));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch thấy được (tên, ngày hẹn) nhưng không có nội dung
    [Fact]
    public void BR002_Scheduled_phase_is_visible_without_content()
    {
        var phase = Scheduled("Phase 3", D(12, 8));

        Assert.True(StudentPhases.IsVisible(phase));
        Assert.False(StudentPhases.HasContent(phase));
        Assert.Same(phase, StudentPhases.Current([phase]));
        Assert.Equal(D(12, 8), phase.StartDate);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-002: phase 3 hẹn 08/12, hôm nay 10/12, phase 2 vẫn đang chạy → phase 3 bắt đầu khi phase hiện tại kết thúc
    [Fact]
    public void BR002_Scheduled_phase_past_its_date_waits_for_the_current_phase()
    {
        var phase2 = Running("Phase 2", D(11, 2));
        var phase3 = Scheduled("Phase 3", D(12, 8));
        var phases = new[] { phase2, phase3 };

        var current = StudentPhases.Current(phases);
        var upcoming = StudentPhases.Upcoming(phases, current);

        Assert.Same(phase2, current);
        Assert.Same(phase3, upcoming);
        Assert.True(StudentPhases.WaitsForCurrent(upcoming!, current, D(12, 10)));
        Assert.False(StudentPhases.WaitsForCurrent(upcoming!, current, D(12, 7)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-003: phase Nháp không hiện — không thấy được, không là phase hiện tại hay sắp tới
    [Fact]
    public void BR003_Draft_phase_never_shows()
    {
        var phase1 = Running("Phase 1", D(11, 30));
        var phase2 = Draft("Phase 2", D(12, 28));
        var phases = new[] { phase1, phase2 };

        Assert.False(StudentPhases.IsVisible(phase2));
        Assert.False(StudentPhases.HasContent(phase2));
        Assert.Same(phase1, StudentPhases.Current(phases));
        Assert.Null(StudentPhases.Upcoming(phases, phase1));
        Assert.Null(StudentPhases.Current([Draft("Phase 1", D(12, 7))]));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: phase sống trước — Phase 1 Đã kết thúc, Phase 2 Đang chạy, Phase 3 Đã lên lịch → Phase 2
    [Fact]
    public void BR004_Live_phase_is_current()
    {
        var phase2 = Running("Phase 2", D(11, 30));
        var phases = new[] { Ended("Phase 1", D(11, 2), D(11, 29)), phase2, Scheduled("Phase 3", D(12, 28)) };

        Assert.Same(phase2, StudentPhases.Current(phases));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: phase Tạm dừng cũng là phase hiện tại
    [Fact]
    public void BR004_Paused_phase_is_current()
    {
        var paused = Paused("Phase 2", D(11, 16), D(11, 30));

        Assert.Same(paused, StudentPhases.Current([Ended("Phase 1", D(10, 12), D(11, 15)), paused]));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: không có phase sống → phase Đã lên lịch hẹn sớm nhất (Phase 3 08/12 trước Phase 4 05/01); sắp tới là Phase 4
    [Fact]
    public void BR004_Earliest_scheduled_phase_is_current_without_a_live_phase()
    {
        var phase3 = Scheduled("Phase 3", D(12, 8));
        var phase4 = Scheduled("Phase 4", D(1, 5, 2027));
        var phases = new[] { Ended("Phase 2", D(11, 2), D(11, 29)), phase4, phase3 };

        var current = StudentPhases.Current(phases);

        Assert.Same(phase3, current);
        Assert.Same(phase4, StudentPhases.Upcoming(phases, current));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: chỉ còn phase Đã kết thúc → phase kết thúc gần nhất
    [Fact]
    public void BR004_Latest_ended_phase_is_current_when_nothing_else()
    {
        var latest = Ended("Phase 2", D(11, 2), D(11, 29));

        Assert.Same(latest, StudentPhases.Current([Ended("Phase 1", D(10, 5), D(11, 1)), latest]));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: chỉ có phase Nháp → không có phase hiện tại (học viên biết coach đang chuẩn bị giáo án)
    [Fact]
    public void BR004_No_current_phase_with_only_drafts()
    {
        Assert.Null(StudentPhases.Current([Draft("Phase 1", D(12, 7))]));
        Assert.Null(StudentPhases.Current([]));
    }
}
```

- [x] **Step 2: Chạy — đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~StudentPhasesTests"`
Expected: FAIL build — `The name 'StudentPhases' does not exist in the current context`.

- [x] **Step 3: `StudentPhases`**

`backend/src/Coaching.Domain/Plans/StudentPhases.cs`:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-002: quy tắc học viên thấy phase nào — một chỗ cho mọi query phía học viên. Danh sách truyền vào là mọi phase của
/// CHÍNH học viên (handler đã lọc theo học viên trong token).
/// </summary>
public static class StudentPhases
{
    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-003: phase Nháp không hiện dưới bất kỳ hình thức nào, kể cả tên và ngày bắt đầu.</summary>
    public static bool IsVisible(Phase phase)
    {
        ArgumentNullException.ThrowIfNull(phase);
        return phase.Status != PhaseStatus.Draft;
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-001: học viên xem được nội dung giáo án của phase Đang chạy, Tạm dừng hoặc Đã kết thúc.
    /// @BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch chỉ có tên và ngày hẹn — không có nội dung.
    /// </summary>
    public static bool HasContent(Phase phase)
    {
        ArgumentNullException.ThrowIfNull(phase);
        return phase.Status is PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended;
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-004: phase hiện tại = phase Đang chạy hoặc Tạm dừng; không có thì phase Đã lên lịch hẹn sớm nhất; không có nữa thì
    /// phase Đã kết thúc có ngày kết thúc thực tế muộn nhất; null = chỉ có phase Nháp hoặc chưa có phase nào.
    /// </summary>
    public static Phase? Current(IReadOnlyList<Phase> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        return phases.FirstOrDefault(p => p.Status.IsLive())
            ?? phases.Where(p => p.Status == PhaseStatus.Scheduled).OrderBy(p => p.StartDate).ThenBy(p => p.Id).FirstOrDefault()
            ?? phases.Where(p => p.Status == PhaseStatus.Ended).OrderByDescending(p => p.EndedOn).ThenByDescending(p => p.StartDate).FirstOrDefault();
    }

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch hẹn sớm nhất khác phase hiện tại — học viên biết tên và ngày bắt đầu đã hẹn.</summary>
    public static Phase? Upcoming(IReadOnlyList<Phase> phases, Phase? current)
    {
        ArgumentNullException.ThrowIfNull(phases);
        return phases.Where(p => p.Status == PhaseStatus.Scheduled && !ReferenceEquals(p, current))
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id).FirstOrDefault();
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-002: ngày hẹn đã tới mà phase hiện tại còn sống (Đang chạy/Tạm dừng) → phase sắp tới bắt đầu khi phase hiện tại kết
    /// thúc (phase không tự kết thúc — BR-37/BR-39 PRD).
    /// </summary>
    public static bool WaitsForCurrent(Phase upcoming, Phase? current, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(upcoming);
        return upcoming.StartDate <= today && current is not null && current.Status.IsLive();
    }
}
```

- [x] **Step 4: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~StudentPhasesTests"`
Expected: PASS (9 test).

- [x] **Step 5: Cả project Domain.Tests**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS toàn bộ.

- [x] **Step 6: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/StudentPhases.cs backend/tests/Coaching.Domain.Tests/Plans/StudentPhasesTests.cs
git commit -m "$(cat <<'EOF'
feat(domain): F11 T2 StudentPhases — phase học viên thấy, phase hiện tại và sắp tới

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 3: Domain — `SessionMove.Retarget`, `SessionRescheduler.Plan` (mọi kiểm tra dời, Create/Retarget/Cancel)

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/SessionMove.cs` (thêm `Retarget`, mã same_day dùng `SessionMoveCodes.SameDay`)
- Create: `backend/src/Coaching.Domain/Tracking/SessionRescheduler.cs` (`SessionMoveCodes`, `SessionMoveChange`, `SessionRescheduler`)
- Test (C): `backend/tests/Coaching.Domain.Tests/Tracking/SessionReschedulerTests.cs`

**Interfaces:**
- Consumes: `StudentSchedule` (Task 1: `Of`, `Phase`, `Today`, `Timeline`, `SessionsOn`), `StudentPlanFixtures` (Task 1: `D`, `Running(...)`, `NameOn`), `SessionMove.Create`, `CoachingStatus` (`Coaching.Domain.Students`), `DomainException(code, message)`.
- Produces:
  ```csharp
  // Domain/Tracking/SessionMove.cs
  public void Retarget(DateOnly to);
  // Domain/Tracking/SessionRescheduler.cs
  public static class SessionMoveCodes
  {
      public const string CoachingEnded = "session_move.coaching_ended";
      public const string PhaseNotRunning = "session_move.phase_not_running";
      public const string NoSession = "session_move.no_session";
      public const string Logged = "session_move.logged";
      public const string PastDay = "session_move.past_day";
      public const string AfterEnd = "session_move.after_end";
      public const string OtherWeek = "session_move.other_week";
      public const string DayTaken = "session_move.day_taken";
      public const string DayLogged = "session_move.day_logged";
      public const string SameDay = "session_move.same_day";
  }
  public abstract record SessionMoveChange
  {
      public sealed record Create(Guid PhaseId, DateOnly Origin, DateOnly To) : SessionMoveChange;
      public sealed record Retarget(SessionMove Move, DateOnly To) : SessionMoveChange;
      public sealed record Cancel(SessionMove Move) : SessionMoveChange;
  }
  public static class SessionRescheduler
  {
      public static SessionMoveChange Plan(StudentSchedule schedule, IReadOnlyList<SessionMove> moves, IReadOnlySet<DateOnly> loggedDays,
          CoachingStatus coaching, DateOnly from, DateOnly to);
  }
  ```
  Ghi chú cho Task 5/6: `schedule` PHẢI được dựng từ chính `moves` truyền vào (`StudentSchedule.Of(phase, moves, today)`); `from` là ngày hiện tại của buổi (ngày mới nếu đã dời). Handler áp kết quả: `Create` → `SessionMove.Create(PhaseId, Origin, To)` + Add; `Retarget` → `Move.Retarget(To)`; `Cancel` → Remove(`Move`).

**Owns:** @BR-f11-hom-nay-lich-dinh-duong-011, @BR-f11-hom-nay-lich-dinh-duong-012, @BR-f11-hom-nay-lich-dinh-duong-013, @BR-f11-hom-nay-lich-dinh-duong-014, @BR-f11-hom-nay-lich-dinh-duong-015, @BR-f11-hom-nay-lich-dinh-duong-016, @BR-f11-hom-nay-lich-dinh-duong-017, @BR-f11-hom-nay-lich-dinh-duong-018, @BR-f11-hom-nay-lich-dinh-duong-020 | @ADR-f11-hom-nay-lich-dinh-duong-003

- [x] **Step 1: Domain test (đỏ — chưa có lớp)**

`backend/tests/Coaching.Domain.Tests/Tracking/SessionReschedulerTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.StudentPlanFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>
/// F11: dời buổi — Phase 1 bắt đầu thứ Hai 30/11/2026, 4 tuần (kết thúc dự kiến 27/12), Push thứ Hai, Pull thứ Ba, Legs thứ Năm, Upper thứ Bảy. "Hôm
/// nay" mặc định 30/11.
/// </summary>
public sealed class SessionReschedulerTests
{
    private static readonly IReadOnlySet<DateOnly> NoLogs = new HashSet<DateOnly>();

    private static SessionMoveChange Plan(Phase phase, DateOnly today, DateOnly from, DateOnly to, List<SessionMove>? moves = null,
        IReadOnlySet<DateOnly>? logged = null, CoachingStatus coaching = CoachingStatus.Active)
    {
        var list = moves ?? [];
        return SessionRescheduler.Plan(StudentSchedule.Of(phase, list, today), list, logged ?? NoLogs, coaching, from, to);
    }

    private static string Rejected(Phase phase, DateOnly today, DateOnly from, DateOnly to, List<SessionMove>? moves = null,
        IReadOnlySet<DateOnly>? logged = null, CoachingStatus coaching = CoachingStatus.Active) =>
        Assert.Throws<DomainException>(() => Plan(phase, today, from, to, moves, logged, coaching)).Code;

    /// <summary>Áp kết quả như handler (Task 6): Create → thêm dòng, Retarget → sửa ngày mới, Cancel → xoá dòng.</summary>
    private static void Apply(List<SessionMove> moves, SessionMoveChange change)
    {
        switch (change)
        {
            case SessionMoveChange.Create create:
                moves.Add(SessionMove.Create(create.PhaseId, create.Origin, create.To));
                break;
            case SessionMoveChange.Retarget retarget:
                retarget.Move.Retarget(retarget.To);
                break;
            case SessionMoveChange.Cancel cancel:
                moves.Remove(cancel.Move);
                break;
        }
    }

    private static List<SessionMove> Moved(Phase phase, DateOnly from, DateOnly to) => [SessionMove.Create(phase.Id, from, to)];

    // @BR-f11-hom-nay-lich-dinh-duong-011: phase Đang chạy, dời Push thứ Hai sang thứ Tư cùng tuần → được (lần dời mới từ ngày gốc)
    [Fact]
    public void BR011_Session_of_a_running_phase_can_be_moved()
    {
        var phase = Running();

        var change = Plan(phase, D(11, 30), D(11, 30), D(12, 2));

        Assert.Equal(new SessionMoveChange.Create(phase.Id, D(11, 30), D(12, 2)), change);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-011: phase Tạm dừng hoặc Đã kết thúc → từ chối
    [Fact]
    public void BR011_Paused_or_ended_phase_rejects_moves()
    {
        var paused = Running();
        paused.Pause(D(12, 1));
        var ended = Running();
        ended.End(D(11, 30), "Đạt mục tiêu");

        Assert.Equal(SessionMoveCodes.PhaseNotRunning, Rejected(paused, D(12, 1), D(11, 30), D(12, 2)));
        Assert.Equal(SessionMoveCodes.PhaseNotRunning, Rejected(ended, D(11, 30), D(11, 30), D(12, 2)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-012: Push thứ Hai đã có nhật ký (hoàn thành, lưu dở hay bỏ buổi — mọi trạng thái đều là "có nhật ký") → từ chối
    [Fact]
    public void BR012_Session_with_a_log_cannot_be_moved()
    {
        var logged = new HashSet<DateOnly> { D(11, 30) };

        Assert.Equal(SessionMoveCodes.Logged, Rejected(Running(), D(12, 1), D(11, 30), D(12, 2), logged: logged));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-013: dời Push từ thứ Hai 30/11 sang Chủ nhật 06/12 (ngày cuối tuần 1) → được
    [Fact]
    public void BR013_Move_to_the_last_day_of_the_same_week()
    {
        var phase = Running();

        Assert.IsType<SessionMoveChange.Create>(Plan(phase, D(11, 30), D(11, 30), D(12, 6)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-013: dời Upper thứ Bảy 05/12 sang thứ Hai 07/12 (tuần 2) → từ chối, báo liên hệ coach
    [Fact]
    public void BR013_Move_to_another_week_is_rejected()
    {
        var error = Assert.Throws<DomainException>(() => Plan(Running(), D(12, 5), D(12, 5), D(12, 7)));

        Assert.Equal(SessionMoveCodes.OtherWeek, error.Code);
        Assert.Equal("Chỉ dời trong cùng tuần. Muốn dời sang tuần khác, hãy liên hệ coach.", error.Message);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-013: phase bắt đầu thứ Tư 02/12 → tuần 1 là 02/12–08/12; Legs thứ Sáu 04/12 sang thứ Ba 08/12 → được
    [Fact]
    public void BR013_Week_of_a_phase_starting_midweek_runs_to_the_next_tuesday()
    {
        var phase = Running(D(12, 2), ("Legs", 4));

        Assert.IsType<SessionMoveChange.Create>(Plan(phase, D(12, 4), D(12, 4), D(12, 8)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-014: Push thứ Hai 30/11 bị lỡ (chưa có nhật ký), hôm nay thứ Tư 02/12 → dời sang hôm nay được
    [Fact]
    public void BR014_Missed_session_can_be_moved_to_today()
    {
        var phase = Running();

        Assert.Equal(new SessionMoveChange.Create(phase.Id, D(11, 30), D(12, 2)), Plan(phase, D(12, 2), D(11, 30), D(12, 2)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-014: hôm nay 02/12, dời Legs thứ Năm 03/12 sang thứ Ba 01/12 → từ chối
    [Fact]
    public void BR014_Move_to_a_past_day_is_rejected()
    {
        Assert.Equal(SessionMoveCodes.PastDay, Rejected(Running(), D(12, 2), D(12, 3), D(12, 1)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-015: tuần cuối 21/12–27/12, dời Upper thứ Bảy 26/12 sang Chủ nhật 27/12 (ngày kết thúc dự kiến) → được
    [Fact]
    public void BR015_Move_up_to_the_planned_end_day()
    {
        Assert.IsType<SessionMoveChange.Create>(Plan(Running(), D(12, 26), D(12, 26), D(12, 27)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-015: phase đã quá ngày kết thúc dự kiến 27/12, hôm nay 28/12, dời Push sang 29/12 → từ chối
    [Fact]
    public void BR015_Move_after_the_planned_end_is_rejected()
    {
        Assert.Equal(SessionMoveCodes.AfterEnd, Rejected(Running(), D(12, 28), D(12, 28), D(12, 29)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-016: dời Push sang thứ Tư (ngày nghỉ) → được; Push đã dời sang thứ Tư, dời Pull thứ Ba sang thứ Hai (đã trống) → được
    [Fact]
    public void BR016_Move_to_a_free_day()
    {
        var phase = Running();

        Assert.IsType<SessionMoveChange.Create>(Plan(phase, D(11, 30), D(11, 30), D(12, 2)));
        Assert.Equal(new SessionMoveChange.Create(phase.Id, D(12, 1), D(11, 30)),
            Plan(phase, D(11, 30), D(12, 1), D(11, 30), Moved(phase, D(11, 30), D(12, 2))));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-016: Pull vào thứ Năm đã có Legs → "ngày đó đã có buổi"; Pull vào thứ Tư đã có Push dời tới → cũng từ chối
    [Fact]
    public void BR016_Move_to_a_day_with_a_session_is_rejected()
    {
        var phase = Running();
        var error = Assert.Throws<DomainException>(() => Plan(phase, D(11, 30), D(12, 1), D(12, 3)));

        Assert.Equal((SessionMoveCodes.DayTaken, "Ngày đó đã có buổi tập."), (error.Code, error.Message));
        Assert.Equal(SessionMoveCodes.DayTaken, Rejected(phase, D(11, 30), D(12, 1), D(12, 2), Moved(phase, D(11, 30), D(12, 2))));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-016: ngày nghỉ thứ Tư 02/12 đã có nhật ký → từ chối
    [Fact]
    public void BR016_Move_to_a_rest_day_with_a_log_is_rejected()
    {
        var error = Assert.Throws<DomainException>(() =>
            Plan(Running(), D(12, 2), D(12, 1), D(12, 2), logged: new HashSet<DateOnly> { D(12, 2) }));

        Assert.Equal((SessionMoveCodes.DayLogged, "Ngày đó đã có nhật ký."), (error.Code, error.Message));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-017: dời Push thứ Hai sang thứ Tư → tuần 1 vẫn 4 buổi, thứ Hai nghỉ, thứ Tư có Push
    [Fact]
    public void BR017_Move_keeps_the_number_of_sessions_in_the_week()
    {
        var phase = Running();
        var moves = new List<SessionMove>();

        Apply(moves, Plan(phase, D(11, 30), D(11, 30), D(12, 2), moves));

        var schedule = StudentSchedule.Of(phase, moves, D(11, 30));
        Assert.Equal(4, schedule.Sessions(D(11, 30), D(12, 6)).Count);
        Assert.Null(NameOn(schedule, D(11, 30)));
        Assert.Equal("Push", NameOn(schedule, D(12, 2)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-017: Push đã dời sang thứ Tư, dời tiếp sang thứ Sáu → sửa lần dời cũ (một dòng từ ngày gốc), đúng một Push ở thứ Sáu
    [Fact]
    public void BR017_Moving_a_moved_session_again_keeps_a_single_session()
    {
        var phase = Running();
        var moves = Moved(phase, D(11, 30), D(12, 2));

        var change = Plan(phase, D(11, 30), D(12, 2), D(12, 4), moves);
        Apply(moves, change);

        var retarget = Assert.IsType<SessionMoveChange.Retarget>(change);
        Assert.Equal(D(12, 4), retarget.To);
        var move = Assert.Single(moves);
        Assert.Equal((D(11, 30), D(12, 4)), (move.FromDate, move.ToDate));
        var schedule = StudentSchedule.Of(phase, moves, D(11, 30));
        Assert.Equal(D(12, 4), Assert.Single(schedule.Sessions(D(11, 30), D(12, 6)), s => s.Content.Name == "Push").Date);
        Assert.Null(NameOn(schedule, D(12, 2)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-018: Push đã dời sang thứ Tư, dời về thứ Hai → huỷ lần dời, lịch như ban đầu
    [Fact]
    public void BR018_Moving_back_to_the_origin_cancels_the_move()
    {
        var phase = Running();
        var moves = Moved(phase, D(11, 30), D(12, 2));

        var change = Plan(phase, D(11, 30), D(12, 2), D(11, 30), moves);
        Apply(moves, change);

        Assert.IsType<SessionMoveChange.Cancel>(change);
        Assert.Empty(moves);
        var schedule = StudentSchedule.Of(phase, moves, D(11, 30));
        Assert.Equal("Push", NameOn(schedule, D(11, 30)));
        Assert.Null(NameOn(schedule, D(12, 2)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-020: học viên Tạm dừng coaching vẫn dời được; Đã kết thúc coaching → từ chối
    [Fact]
    public void BR020_Ended_coaching_rejects_moves()
    {
        var phase = Running();

        Assert.IsType<SessionMoveChange.Create>(Plan(phase, D(11, 30), D(11, 30), D(12, 2), coaching: CoachingStatus.Paused));
        Assert.Equal(SessionMoveCodes.CoachingEnded, Rejected(phase, D(11, 30), D(11, 30), D(12, 2), coaching: CoachingStatus.Ended));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-003: ngày không có buổi → no_session; ngày mới trùng ngày hiện tại → same_day
    [Fact]
    public void ADR003_Rejects_a_day_without_session_and_the_same_day()
    {
        var phase = Running();

        Assert.Equal(SessionMoveCodes.NoSession, Rejected(phase, D(11, 30), D(12, 2), D(12, 4)));
        Assert.Equal(SessionMoveCodes.SameDay, Rejected(phase, D(11, 30), D(11, 30), D(11, 30)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-003: lần dời sửa ngày mới về đúng ngày gốc → từ chối (dời về gốc là xoá dòng, không phải Retarget)
    [Fact]
    public void ADR003_Retarget_to_the_origin_is_rejected()
    {
        var move = SessionMove.Create(Guid.NewGuid(), D(11, 30), D(12, 2));

        Assert.Equal(SessionMoveCodes.SameDay, Assert.Throws<DomainException>(() => move.Retarget(D(11, 30))).Code);
        move.Retarget(D(12, 4));
        Assert.Equal(D(12, 4), move.ToDate);
    }
}
```

- [x] **Step 2: Chạy — đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~SessionReschedulerTests"`
Expected: FAIL build — `The name 'SessionRescheduler' does not exist`, `'SessionMove' does not contain a definition for 'Retarget'`.

- [x] **Step 3: `SessionMoveCodes`, `SessionMoveChange`, `SessionRescheduler`**

`backend/src/Coaching.Domain/Tracking/SessionRescheduler.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>Mã lỗi dời buổi (tech-design §3 — Application map ra 400/404/409).</summary>
public static class SessionMoveCodes
{
    public const string CoachingEnded = "session_move.coaching_ended";
    public const string PhaseNotRunning = "session_move.phase_not_running";
    public const string NoSession = "session_move.no_session";
    public const string Logged = "session_move.logged";
    public const string PastDay = "session_move.past_day";
    public const string AfterEnd = "session_move.after_end";
    public const string OtherWeek = "session_move.other_week";
    public const string DayTaken = "session_move.day_taken";
    public const string DayLogged = "session_move.day_logged";
    public const string SameDay = "session_move.same_day";
}

/// <summary>@ADR-f11-hom-nay-lich-dinh-duong-003: thay đổi cần ghi sau một lần dời hợp lệ — mỗi ngày gốc tối đa một dòng SessionMoves.</summary>
public abstract record SessionMoveChange
{
    private SessionMoveChange() { }

    /// <summary>Buổi chưa dời lần nào → dòng mới từ ngày gốc.</summary>
    public sealed record Create(Guid PhaseId, DateOnly Origin, DateOnly To) : SessionMoveChange;

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-017: buổi đã dời → sửa ngày mới của dòng sẵn có (không thêm dòng).</summary>
    public sealed record Retarget(SessionMove Move, DateOnly To) : SessionMoveChange;

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-018: dời về đúng ngày gốc → xoá dòng, buổi về lịch ban đầu.</summary>
    public sealed record Cancel(SessionMove Move) : SessionMoveChange;
}

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-003: kiểm một lần học viên dời buổi đang ở ngày <c>from</c> (ngày mới nếu đã dời) sang ngày <c>to</c>, theo thứ tự cố
/// định; không hợp lệ → <see cref="DomainException"/> mã <see cref="SessionMoveCodes"/>. Không đổi gì — handler áp <see cref="SessionMoveChange"/>.
/// <c>schedule</c> phải dựng từ chính <c>moves</c> (StudentSchedule.Of(phase, moves, today)).
/// </summary>
public static class SessionRescheduler
{
    public static SessionMoveChange Plan(StudentSchedule schedule, IReadOnlyList<SessionMove> moves, IReadOnlySet<DateOnly> loggedDays,
        CoachingStatus coaching, DateOnly from, DateOnly to)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(moves);
        ArgumentNullException.ThrowIfNull(loggedDays);

        if (from == to)
            throw new DomainException(SessionMoveCodes.SameDay, "Ngày mới phải khác ngày hiện tại của buổi.");

        // @BR-f11-hom-nay-lich-dinh-duong-020: học viên Đã kết thúc coaching không dời được (Tạm dừng coaching không ảnh hưởng)
        if (coaching == CoachingStatus.Ended)
            throw new DomainException(SessionMoveCodes.CoachingEnded, "Bạn đã kết thúc coaching nên không dời được buổi.");

        // @BR-f11-hom-nay-lich-dinh-duong-011: chỉ phase Đang chạy
        if (schedule.Phase.Status != PhaseStatus.Running)
            throw new DomainException(SessionMoveCodes.PhaseNotRunning, "Chỉ dời được buổi của phase đang chạy.");

        var sessions = schedule.SessionsOn(from);
        if (sessions.Count != 1)
            throw new DomainException(SessionMoveCodes.NoSession, "Ngày này không có buổi để dời.");
        var session = sessions[0];

        // @BR-f11-hom-nay-lich-dinh-duong-012: nhật ký gắn ngày — buổi đã có nhật ký ở bất kỳ trạng thái nào không dời được
        if (loggedDays.Contains(from))
            throw new DomainException(SessionMoveCodes.Logged, "Buổi đã có nhật ký nên không dời được.");

        // @BR-f11-hom-nay-lich-dinh-duong-014: ngày mới không trước hôm nay (buổi đã lỡ vẫn dời được sang hôm nay hoặc sau)
        if (to < schedule.Today)
            throw new DomainException(SessionMoveCodes.PastDay, "Không dời buổi vào ngày đã qua.");

        // @BR-f11-hom-nay-lich-dinh-duong-015: ngày mới không sau ngày kết thúc dự kiến (đã tính ngày tạm dừng)
        if (to > schedule.Timeline.EndDate)
            throw new DomainException(SessionMoveCodes.AfterEnd, "Không dời buổi sang sau ngày kết thúc dự kiến của phase.");

        // @BR-f11-hom-nay-lich-dinh-duong-013: cùng tuần phase (tuần theo PhaseTimeline — lùi theo ngày dừng)
        if (schedule.Timeline.WeekOf(from) is not { } week || schedule.Timeline.WeekOf(to) != week)
            throw new DomainException(SessionMoveCodes.OtherWeek, "Chỉ dời trong cùng tuần. Muốn dời sang tuần khác, hãy liên hệ coach.");

        // @BR-f11-hom-nay-lich-dinh-duong-016: ngày mới chưa có buổi (theo lịch hoặc đã dời tới) và chưa có nhật ký
        if (schedule.SessionsOn(to).Count > 0)
            throw new DomainException(SessionMoveCodes.DayTaken, "Ngày đó đã có buổi tập.");
        if (loggedDays.Contains(to))
            throw new DomainException(SessionMoveCodes.DayLogged, "Ngày đó đã có nhật ký.");

        // @BR-f11-hom-nay-lich-dinh-duong-017 @BR-f11-hom-nay-lich-dinh-duong-018: mỗi ngày gốc một dòng — dời tiếp sửa dòng cũ, dời về gốc xoá dòng
        var existing = moves.SingleOrDefault(m => m.PhaseId == schedule.Phase.Id && m.FromDate == session.Origin);
        if (existing is null)
            return new SessionMoveChange.Create(schedule.Phase.Id, session.Origin, to);
        return to == existing.FromDate ? new SessionMoveChange.Cancel(existing) : new SessionMoveChange.Retarget(existing, to);
    }
}
```

- [x] **Step 4: `SessionMove.Retarget`**

`backend/src/Coaching.Domain/Tracking/SessionMove.cs` — trong `Create`, đổi chuỗi mã `"session_move.same_day"` thành `SessionMoveCodes.SameDay` (cùng giá trị); thêm method ngay sau `Create`:

```csharp
    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-017 @ADR-f11-hom-nay-lich-dinh-duong-003: dời tiếp buổi đã dời — sửa ngày mới, giữ ngày gốc (một dòng mỗi ngày gốc).
    /// Ngày mới trùng ngày gốc là huỷ dời (xoá dòng — BR-f11-hom-nay-lich-dinh-duong-018), không đi qua đây.
    /// </summary>
    public void Retarget(DateOnly to)
    {
        if (to == FromDate)
            throw new DomainException(SessionMoveCodes.SameDay, "Ngày mới phải khác ngày dự kiến.");
        ToDate = to;
    }
```

Dòng trong `Create` sau khi sửa:

```csharp
        if (from == to)
            throw new DomainException(SessionMoveCodes.SameDay, "Ngày mới phải khác ngày dự kiến.");
```

- [x] **Step 5: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~SessionReschedulerTests"`
Expected: PASS (21 test).

- [x] **Step 6: Cả project Domain.Tests**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS toàn bộ (test `TrackingEntityTests` của `SessionMove.Create` giữ nguyên mã `session_move.same_day`).

- [x] **Step 7: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/SessionMove.cs backend/src/Coaching.Domain/Tracking/SessionRescheduler.cs \
  backend/tests/Coaching.Domain.Tests/Tracking/SessionReschedulerTests.cs
git commit -m "$(cat <<'EOF'
feat(domain): F11 T3 SessionRescheduler — kiểm dời buổi, dời tiếp sửa dòng cũ, dời về gốc huỷ dời

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---
### Task 4: `StudentPlanReader` + `GET /api/client/me/today` + DTO học viên + cô lập dữ liệu; tách tag living doc; step dựng phase dùng chung

**Files:**
- Create: `backend/src/Coaching.Application/Client/StudentPlanReader.cs` (`StudentContext`, `StudentPhaseView`, `StudentPlanReader`)
- Create: `backend/src/Coaching.Application/Client/MyPlanDtos.cs` (DTO hôm nay + `MyPlanViews`)
- Create: `backend/src/Coaching.Application/Client/MyPlanErrors.cs`
- Create: `backend/src/Coaching.Application/Client/Queries/GetMyToday.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`
- Create: `backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs`
- Modify: `backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` (`FakeStudentRepository.GetByUserIdAsync`)
- Create: `backend/tests/Coaching.Application.Tests/Client/ClientFakes.cs`, `backend/tests/Coaching.Application.Tests/Client/GetMyTodayHandlerTests.cs`
- Create: `backend/tests/Coaching.Api.IntegrationTests/Client/ClientRequests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Client/MyTodayApiTests.cs`
- Create: `backend/tests/Coaching.Acceptance/Support/MyPlanApi.cs`, `backend/tests/Coaching.Acceptance/Steps/StudentPlanSteps.cs`
- Modify: `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` (tách tag cả file thành tag từng scenario, gỡ 13 scenario)

**Interfaces:**
- Consumes (Task 1–3, có sẵn): `Phase.ContentOn(DateOnly)`, `StudentSchedule.Of(Phase, IEnumerable<SessionMove>, DateOnly)` + `Today`, `Timeline`, `IsPausedOn`, `SessionsOn`, `Next()`, `WeekOf`, `ContentOn`; `StudentSession(DateOnly Date, DateOnly Origin, SessionContent Content)`; `StudentPhases.IsVisible/HasContent/Current/Upcoming/WaitsForCurrent`; `PhaseActivation.CatchUpAsync(Phase, Func<CancellationToken, Task<Phase?>>, CancellationToken)`; `IPhaseRepository.ListByStudentAsync/GetAsync`; `ITrackingRepository.ListMovesAsync/ListLogsAsync`; `IStudentRepository.GetByUserIdAsync`; `PhaseErrors.NotFound`, `StudentErrors.NotFound`; `MacroAmounts.Of(FoodSnapshot, decimal)`, `MacroAmounts.Sum`; `SessionTypes.ToCode(SessionType)`. Acceptance: `StudentApi` (`Ids`, `AdminToken`, `LoginCoachAsync`, `EnsureAsync`, `MoveClockToAsync`, `UpdateNoteOkAsync`), `PhaseApi` (`CreateOkAsync`, `TrySaveAsync`, `IdOf`, `CurrentStudent`, `CurrentPhase`, `Phase`), `PlanExerciseApi.EnsureExerciseAsync/NewRow`, `PhaseSessionApi.NewSession/Weekday/WeekdayPattern`, `PhaseLifecycleApi` (`SafeStart`, `DraftStart`, `Goal`, `FullSessions`, `DefaultConclusion`, `SeedEndedAsync`, `SeedRunningAsync`, `SeedScheduledAsync`), `PhaseStateSeeder` (`SetStartAsync`, `ScheduledAsync`, `RunningAsync`, `PausedAsync`, `EndedAsync`, `PastPauseAsync`, `ConclusionAsync`), `TrackingSeeder` (`MoveAsync`, `LogAsync`, `Vn`).
- Produces (task sau dùng — KHÔNG định nghĩa lại):
  ```csharp
  // Application/Client/StudentPlanReader.cs — public (handler public inject reader; internal sẽ lỗi CS0051)
  public sealed record StudentContext(Student Student, IReadOnlyList<Phase> Phases, Phase? Current, Phase? Upcoming, DateOnly Today);
  public sealed record StudentPhaseView(Phase Phase, StudentSchedule Schedule, IReadOnlyList<SessionMove> Moves, IReadOnlySet<DateOnly> LoggedDays);
  public sealed class StudentPlanReader(ICurrentUser currentUser, IStudentRepository students, IPhaseRepository phases,
      ITrackingRepository tracking, PhaseActivation activation, IClock clock)
  {
      public Task<Result<StudentContext>> LoadAsync(CancellationToken ct = default);
      public Task<Result<StudentPhaseView>> LoadPhaseAsync(StudentContext context, Guid phaseId, CancellationToken ct = default);
      public Task<StudentPhaseView?> LoadCurrentAsync(StudentContext context, CancellationToken ct = default);
  }
  // Application/Client/MyPlanDtos.cs
  public sealed record MyPhaseDto(Guid Id, string Name, string Status, DateOnly StartDate, DateOnly EndDate, int Weeks, int SessionsPerWeek,
      string? Goal, string? ScheduleNote, DateOnly? PausedSince, DateOnly? EndedOn, int? WeekNumber);
  public sealed record MyUpcomingDto(string Name, DateOnly StartDate, bool WaitsForCurrent);
  public sealed record MyStripDayDto(DateOnly Date, string? SessionName, bool IsToday, bool IsPaused);
  public sealed record MyWeekStripDto(int Number, DateOnly Start, DateOnly End, IReadOnlyList<MyStripDayDto> Days);
  public sealed record MyExerciseDto(string Name, string MuscleGroup, string Equipment, string? VideoUrl, int Sets, string Reps, string Rir,
      string Rpe, int RestSeconds, string? Note);
  public sealed record MySessionDto(string Name, DateOnly Date, DateOnly Origin, string? Type, string? MuscleGroups, int? DurationMinutes,
      string? Note, IReadOnlyList<MyExerciseDto> Exercises, bool CanMove, IReadOnlyList<DateOnly> MoveTargets);
  public sealed record MyTargetDto(string Kind, decimal From, decimal? To);
  public sealed record MyTargetsDto(MyTargetDto? Steps, MyTargetDto? Sleep, MyTargetDto? Water, MyTargetDto? Salt);
  public sealed record MyMenuSummaryDto(decimal Kcal, decimal Protein);
  public sealed record MyNextSessionDto(string Name, DateOnly Date);
  public sealed record MyTodayDto(DateOnly Today, string GreetingName, MyPhaseDto? Phase, MyUpcomingDto? Upcoming, MyWeekStripDto? Week,
      MySessionDto? Session, MyTargetsDto? Targets, MyMenuSummaryDto? Menu, MyNextSessionDto? NextSession);
  internal static class MyPlanViews   // GreetingName, Phase, Strip, Session, Targets, Menu — Task 5, 8 dùng lại
  {
      public static string GreetingName(string fullName);
      public static MyPhaseDto Phase(Phase phase, PhaseContent content, StudentSchedule schedule);
      public static MyWeekStripDto? Strip(StudentSchedule schedule);
      public static MySessionDto Session(StudentSession session, bool canMove, IReadOnlyList<DateOnly> moveTargets);
      public static MyTargetsDto Targets(ActivityTargets targets);
      public static MyMenuSummaryDto? Menu(PhaseContent content);
      public static PhaseContent ContentShown(StudentSchedule schedule);   // phase Đã kết thúc → nội dung ngày kết thúc, còn lại → hôm nay
  }
  public static class MyPlanErrors { public static readonly Error WeekInvalid; }   // 400 plan.week_invalid (Task 5 dùng); Task 6 thêm Move(...)
  public sealed class GetMyTodayHandler(StudentPlanReader reader) { public Task<Result<MyTodayDto>> HandleAsync(CancellationToken ct = default); }
  // Api: public sealed class MyPlanController(GetMyTodayHandler today) : ClientControllerBase — GET ~/api/client/me/today
  // Acceptance Support/MyPlanApi.cs (Task 5, 6, 8, 11 mở rộng):
  public sealed class MyPlanApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PlanExerciseApi planExercises, PhaseStateSeeder seeder)
  {
      public const string TodayUrl = "/api/client/me/today";
      public const string StudentPassword = "Student@123";
      public const string DefaultExercise = "Bench press";
      public string Me { get; }                                    // học viên đã đăng nhập web học viên ("học viên đó")
      public List<string> Received { get; }                        // body mọi GET phía học viên (NFR-002)
      public MyTodayDto? LastToday { get; }
      public DateOnly Today { get; }
      public Task<Guid> SignUpAsync(string fullName);
      public Task<string> TokenAsync(string? fullName = null);     // đăng nhập lại mỗi lần (đồng hồ scenario có thể đã tua)
      public Task<HttpResponseMessage> GetAsync(string url, string? fullName = null);
      public Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body, string? fullName = null); // Task 6 dùng cho POST dời
      public Task<MyTodayDto> TodayAsync();
      public Task<Guid> SeedAsync(string student, string phase, DateOnly start, int weeks,
          IReadOnlyList<(string Session, int Weekday, string Exercise)> sessions, PhaseStatus status, int? sessionsPerWeek = null,
          TargetsCommand? targets = null, DateOnly? endedOn = null, DateOnly? pausedOn = null);
      public Task<Guid> CreateVersionAsync(Guid phaseId, DateOnly effectiveDate, Func<PhaseContent, PhaseContent> change, string reason = "Kịch bản F11");
      public Task CancelVersionAsync(Guid phaseId, Guid versionId);
      public Task OriginalMenuAndRevisionAsync(Guid phaseId, string reason);
      public Task<CoachingStatus> CoachingStatusAsync(Guid studentId);
      public Task SetCoachingAsync(Guid studentId, CoachingStatus status);
      public Task<int> LogCountAsync(Guid phaseId, DateOnly date);
      public static IReadOnlyList<string> Strings(string json);    // mọi tên trường + chuỗi đã giải mã (JSON mặc định escape tiếng Việt)
  }
  ```

**Owns:** `@ADR-f11-hom-nay-lich-dinh-duong-007`

- [x] **Step 1: Tách tag living doc (tag cả file → tag từng scenario)**

File đang CRLF; lệnh dưới đổi sang LF, xoá dòng 1 `@ignore @chua-lam-f11` và thêm `    @ignore @chua-lam-f11` ngay trên mỗi dòng lane `    @api` / `    @web` (50 scenario):

```bash
f=features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
awk '{ sub(/\r$/, "") }
     NR == 1 && $0 == "@ignore @chua-lam-f11" { next }
     /^    @(api|web)$/ { print "    @ignore @chua-lam-f11" }
     { print }' "$f" > "$f.tmp" && mv "$f.tmp" "$f"
grep -c "^    @ignore @chua-lam-f11$" "$f"   # 50
head -1 "$f"                                   # Feature: Hôm nay, lịch và giáo án, dinh dưỡng, thuật ngữ của học viên
```

- [x] **Step 2: Fake cho handler học viên (Application tests)**

`backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` — trong `FakeStudentRepository`, thay dòng `GetByUserIdAsync` (đang `throw new NotImplementedException()`):

```csharp
    public Task<Student?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Students.SingleOrDefault(s => s.UserId == userId));
```

`backend/tests/Coaching.Application.Tests/Client/ClientFakes.cs`:

```csharp
using Coaching.Application.Client;
using Coaching.Application.Plans;
using Coaching.Application.Tests.Plans;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Client;

/// <summary>Nhật ký / dời buổi trong bộ nhớ (ITrackingRepository chỉ đọc).</summary>
internal sealed class FakeTrackingRepository : ITrackingRepository
{
    public List<SessionLog> Logs { get; } = [];

    public List<SessionMove> Moves { get; } = [];

    public Task<IReadOnlyList<SessionLog>> ListLogsAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SessionLog>>(Logs.Where(l => phaseIds.Contains(l.PhaseId)).OrderBy(l => l.Date).ToList());

    public Task<IReadOnlyList<CheckIn>> ListCheckInsAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CheckIn>>([]);

    public Task<IReadOnlyList<SessionMove>> ListMovesAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SessionMove>>(Moves.Where(m => phaseIds.Contains(m.PhaseId)).ToList());

    public Task<IReadOnlyList<WeeklyReview>> ListReviewsAsync(Guid studentId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<WeeklyReview>>([]);
}

/// <summary>
/// Học viên "Phạm Hoàng Quân" của một coach, chương trình của học viên, phase trong bộ nhớ (LifecyclePhaseRepository — phase dựng bằng method
/// nghiệp vụ: một buổi Push thứ Hai, bài Bench press 3 sets 8–10). <see cref="Reader"/> dựng StudentPlanReader với đồng hồ giả.
/// </summary>
internal sealed class ClientFixture
{
    public ClientFixture()
    {
        var (_, coachId) = PlanFakes.CurrentCoach();
        CoachId = coachId;
        Student = PlanFakes.Student(coachId, "Phạm Hoàng Quân");
        Students.Students.Add(Student);
        Program = Program.Create(coachId, Student.Id);
        Programs.Programs.Add(Program);
    }

    public LifecyclePhaseRepository Phases { get; } = new();

    public FakeStudentRepository Students { get; } = new();

    public FakeProgramRepository Programs { get; } = new();

    public FakeTrackingRepository Tracking { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public Guid CoachId { get; }

    public Student Student { get; }

    public Program Program { get; }

    public static DateOnly D(int month, int day) => new(2026, month, day);

    public Phase Add(Phase phase)
    {
        Phases.Program.Add(phase);
        return phase;
    }

    public StudentPlanReader Reader(DateOnly today, bool anonymous = false, Guid? userId = null)
    {
        var clock = new FakeClock(today);
        var activation = new PhaseActivation(clock, UnitOfWork, Programs, Students, Phases, new FakeAuditLog());
        return new StudentPlanReader(new FakeCurrentUser(anonymous ? null : userId ?? Student.UserId), Students, Phases, Tracking, activation, clock);
    }
}
```

- [x] **Step 3: Application test `GetMyTodayHandler` (đỏ — chưa có lớp)**

`backend/tests/Coaching.Application.Tests/Client/GetMyTodayHandlerTests.cs`:

```csharp
using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Client;

/// <summary>F11 Task 4 — GET /api/client/me/today (@ADR-f11-hom-nay-lich-dinh-duong-007): phase hiện tại, buổi hôm nay, dải tuần, buổi kế tiếp.</summary>
public sealed class GetMyTodayHandlerTests
{
    private readonly ClientFixture _f = new();

    private static DateOnly D(int month, int day) => ClientFixture.D(month, day);

    private Task<Result<MyTodayDto>> TodayAsync(DateOnly today, bool anonymous = false) =>
        new GetMyTodayHandler(_f.Reader(today, anonymous)).HandleAsync();

    // @ADR-f11-hom-nay-lich-dinh-duong-007 @BR-f11-hom-nay-lich-dinh-duong-004 @BR-f11-hom-nay-lich-dinh-duong-010: phase Đang chạy → tên, tuần, buổi hôm nay,
    // dải 7 ngày của tuần, buổi kế tiếp (thứ Hai tuần sau — phase chỉ có buổi Push thứ Hai); lời chào bằng tên gọi
    [Fact]
    public async Task ADR007_Running_phase_shows_today_week_and_next_session()
    {
        _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await TodayAsync(D(11, 30));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var today = result.Value;
        Assert.Equal(("Quân", "Phase 1", "Running", (int?)1), (today.GreetingName, today.Phase!.Name, today.Phase.Status, today.Phase.WeekNumber));
        Assert.Equal(("Push", D(11, 30), D(11, 30)), (today.Session!.Name, today.Session.Date, today.Session.Origin));
        Assert.Equal("Bench press", Assert.Single(today.Session.Exercises).Name);
        Assert.Equal(7, today.Week!.Days.Count);
        Assert.Equal((D(11, 30), true, "Push"), (today.Week.Days[0].Date, today.Week.Days[0].IsToday, today.Week.Days[0].SessionName));
        Assert.Equal(new MyNextSessionDto("Push", D(12, 7)), today.NextSession);
        Assert.Null(today.Upcoming);
        Assert.Null(today.Menu); // phase chưa có thực đơn
    }

    // @BR-f11-hom-nay-lich-dinh-duong-007: phase Tạm dừng từ 04/12 → hôm nay 07/12 không có buổi, không có buổi kế tiếp, biết ngày tạm dừng
    [Fact]
    public async Task ADR007_Paused_phase_has_no_session_today()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        phase.Pause(D(12, 4));

        var today = (await TodayAsync(D(12, 7))).Value;

        Assert.Equal(("Paused", (DateOnly?)D(12, 4)), (today.Phase!.Status, today.Phase.PausedSince));
        Assert.Null(today.Session);
        Assert.Null(today.NextSession);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-002 @ADR-f11-hom-nay-lich-dinh-duong-007: phase Đã lên lịch chỉ lộ tên + ngày hẹn, không nội dung
    [Fact]
    public async Task ADR007_Scheduled_phase_only_shows_name_and_start()
    {
        _f.Add(LifecyclePhases.Scheduled(_f.Program, "Phase 3", D(12, 8)));

        var today = (await TodayAsync(D(11, 30))).Value;

        Assert.Null(today.Phase);
        Assert.Null(today.Session);
        Assert.Null(today.Week);
        Assert.Equal(new MyUpcomingDto("Phase 3", D(12, 8), false), today.Upcoming);
    }

    // @ADR-f06a-phat-hanh-vong-doi-005 (dùng lại): phase Đã lên lịch tới hẹn, không có phase sống → tự chạy khi học viên đọc
    [Fact]
    public async Task ADR007_Due_scheduled_phase_starts_when_read()
    {
        _f.Add(LifecyclePhases.Scheduled(_f.Program, "Phase 1", D(11, 30)));

        var today = (await TodayAsync(D(11, 30))).Value;

        Assert.Equal(("Phase 1", "Running"), (today.Phase!.Name, today.Phase.Status));
        Assert.Equal("Push", today.Session!.Name);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-003 @BR-f11-hom-nay-lich-dinh-duong-004: chỉ có phase Nháp → không có phase hiện tại, không lộ phase Nháp
    [Fact]
    public async Task ADR007_Draft_phase_is_invisible()
    {
        _f.Add(LifecyclePhases.Draft(_f.Program, "Phase 1", D(12, 8)));

        var today = (await TodayAsync(D(11, 30))).Value;

        Assert.Equal(((MyPhaseDto?)null, (MyUpcomingDto?)null), (today.Phase, today.Upcoming));
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: phase của học viên khác (cùng coach) không bao giờ là phase của học viên đang đăng nhập
    [Fact]
    public async Task NFR001_Other_students_phases_are_not_visible()
    {
        var other = PlanFakes.Student(_f.CoachId, "Hoàng Minh Đức");
        _f.Students.Students.Add(other);
        _f.Add(LifecyclePhases.Running(Program.Create(_f.CoachId, other.Id), "Phase 1", D(11, 30)));

        var today = (await TodayAsync(D(11, 30))).Value;

        Assert.Null(today.Phase);
        Assert.Null(today.Session);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: không có học viên trong token → 401 auth.unauthenticated
    [Fact]
    public async Task NFR001_Anonymous_request_is_unauthorized()
    {
        var result = await TodayAsync(D(11, 30), anonymous: true);

        Assert.Equal(("auth.unauthenticated", ErrorKind.Unauthorized), (result.Error!.Code, result.Error.Kind));
    }
}
```

- [x] **Step 4: Chạy test — đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Client"`
Expected: build FAIL — `error CS0246: The type or namespace name 'StudentPlanReader' could not be found` (và `GetMyTodayHandler`, `MyTodayDto`).

- [x] **Step 5: `MyPlanErrors`, DTO + `MyPlanViews`, `StudentPlanReader`, `GetMyTodayHandler`**

`backend/src/Coaching.Application/Client/MyPlanErrors.cs`:

```csharp
using Coaching.Application.Common;

namespace Coaching.Application.Client;

/// <summary>Lỗi riêng của API học viên (tech-design §3). Phase không thuộc học viên / không có nội dung dùng PhaseErrors.NotFound (phase.not_found).</summary>
public static class MyPlanErrors
{
    /// <summary>Tuần ngoài 1…số tuần của phase → 400.</summary>
    public static readonly Error WeekInvalid = new("plan.week_invalid", "Tuần không thuộc phase này.", ErrorKind.Validation);
}
```

`backend/src/Coaching.Application/Client/MyPlanDtos.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client;

// @ADR-f11-hom-nay-lich-dinh-duong-007: DTO RIÊNG phía học viên — không có ghi chú hồ sơ, lý do và mục tiêu phase tiếp theo, thực đơn gốc, lý do / người
// sửa / số bản của phiên bản (NFR-f11-hom-nay-lich-dinh-duong-002). Ngày nghiệp vụ là DateOnly (JSON "yyyy-MM-dd").

/// <summary>Phase có nội dung (Đang chạy / Tạm dừng / Đã kết thúc). EndDate = ngày kết thúc dự kiến (PhaseTimeline); WeekNumber null khi ngoài 1…số tuần.</summary>
public sealed record MyPhaseDto(Guid Id, string Name, string Status, DateOnly StartDate, DateOnly EndDate, int Weeks, int SessionsPerWeek,
    string? Goal, string? ScheduleNote, DateOnly? PausedSince, DateOnly? EndedOn, int? WeekNumber);

/// <summary>@BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch — chỉ tên + ngày hẹn; WaitsForCurrent = đã tới hẹn nhưng chờ phase hiện tại kết thúc.</summary>
public sealed record MyUpcomingDto(string Name, DateOnly StartDate, bool WaitsForCurrent);

public sealed record MyStripDayDto(DateOnly Date, string? SessionName, bool IsToday, bool IsPaused);

public sealed record MyWeekStripDto(int Number, DateOnly Start, DateOnly End, IReadOnlyList<MyStripDayDto> Days);

/// <summary>Bài của buổi theo bản chụp (tên, nhóm cơ, dụng cụ, video) + liều (mã "8-10", RIR, RPE = 10 − RIR, nghỉ giây).</summary>
public sealed record MyExerciseDto(string Name, string MuscleGroup, string Equipment, string? VideoUrl, int Sets, string Reps, string Rir,
    string Rpe, int RestSeconds, string? Note);

/// <summary>Buổi của một ngày: Date = ngày tập (đã dời), Origin = ngày gốc. CanMove / MoveTargets do lịch tuần tính (ADR-005); trang hôm nay trả false / [].</summary>
public sealed record MySessionDto(string Name, DateOnly Date, DateOnly Origin, string? Type, string? MuscleGroups, int? DurationMinutes,
    string? Note, IReadOnlyList<MyExerciseDto> Exercises, bool CanMove, IReadOnlyList<DateOnly> MoveTargets);

/// <summary>Kind = "Exact" | "Range" | "AtLeast".</summary>
public sealed record MyTargetDto(string Kind, decimal From, decimal? To);

public sealed record MyTargetsDto(MyTargetDto? Steps, MyTargetDto? Sleep, MyTargetDto? Water, MyTargetDto? Salt);

public sealed record MyMenuSummaryDto(decimal Kcal, decimal Protein);

public sealed record MyNextSessionDto(string Name, DateOnly Date);

/// <summary>GET /api/client/me/today. Phase null = phase hiện tại không có nội dung (chưa có phase / chỉ Đã lên lịch).</summary>
public sealed record MyTodayDto(DateOnly Today, string GreetingName, MyPhaseDto? Phase, MyUpcomingDto? Upcoming, MyWeekStripDto? Week,
    MySessionDto? Session, MyTargetsDto? Targets, MyMenuSummaryDto? Menu, MyNextSessionDto? NextSession);

/// <summary>Dựng DTO học viên từ phase + lịch học viên (Task 5, 8 dùng lại).</summary>
internal static class MyPlanViews
{
    /// <summary>"Phạm Hoàng Quân" → "Quân".</summary>
    public static string GreetingName(string fullName) =>
        fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? string.Empty;

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-005: nội dung hiển thị của phase — phase Đã kết thúc theo ngày kết thúc thực tế, còn lại theo hôm nay.</summary>
    public static PhaseContent ContentShown(StudentSchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        var phase = schedule.Phase;
        return schedule.ContentOn(phase.Status == PhaseStatus.Ended && phase.EndedOn is { } ended ? ended : schedule.Today);
    }

    public static MyPhaseDto Phase(Phase phase, PhaseContent content, StudentSchedule schedule) => new(
        phase.Id, content.Name, phase.Status.ToString(), phase.StartDate, schedule.Timeline.EndDate, phase.Weeks, content.SessionsPerWeek,
        content.Goal, content.ScheduleNote, phase.PausedSince, phase.EndedOn, schedule.WeekOf(schedule.Today));

    /// <summary>Dải các ngày của tuần chứa hôm nay (phase quá hạn: tuần sau tuần cuối vẫn có số); null khi hôm nay chưa tới ngày bắt đầu.</summary>
    public static MyWeekStripDto? Strip(StudentSchedule schedule)
    {
        if (schedule.Timeline.WeekOf(schedule.Today) is not { } number)
            return null;
        var week = schedule.Timeline.WeekRange(number);
        var days = new List<MyStripDayDto>();
        for (var day = week.Start; day <= week.End; day = day.AddDays(1))
            days.Add(new MyStripDayDto(day, schedule.SessionsOn(day).FirstOrDefault()?.Content.Name, day == schedule.Today, schedule.IsPausedOn(day)));
        return new MyWeekStripDto(number, week.Start, week.End, days);
    }

    public static MySessionDto Session(StudentSession session, bool canMove, IReadOnlyList<DateOnly> moveTargets)
    {
        ArgumentNullException.ThrowIfNull(session);
        var content = session.Content;
        return new MySessionDto(content.Name, session.Date, session.Origin, content.Type is { } type ? SessionTypes.ToCode(type) : null,
            content.MuscleGroups, content.DurationMinutes, content.Note, content.Exercises.Select(Exercise).ToList(), canMove, moveTargets);
    }

    public static MyTargetsDto Targets(ActivityTargets targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        return new MyTargetsDto(Target(targets.Steps), Target(targets.Sleep), Target(targets.Water), Target(targets.Salt));
    }

    /// <summary>Thực đơn rỗng → null. Món không tính macro góp 0 (MacroAmounts.Of — BR-f05b-thuc-don-chi-tieu-015).</summary>
    public static MyMenuSummaryDto? Menu(PhaseContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Meals.Count == 0)
            return null;
        var total = MacroAmounts.Sum(content.Meals.SelectMany(m => m.Items).Select(i => MacroAmounts.Of(i.Snapshot, i.Quantity)));
        return new MyMenuSummaryDto(total.Kcal, total.Protein);
    }

    private static MyExerciseDto Exercise(SessionExerciseContent e) => new(e.Snapshot.Name, e.Snapshot.MuscleGroup, e.Snapshot.Equipment,
        e.Snapshot.VideoUrl, e.Dose.Sets, e.Dose.Reps, e.Dose.Rir, e.Dose.Rpe, e.Dose.RestSeconds, e.Note);

    private static MyTargetDto? Target(ActivityTarget? target) => target is null ? null : new MyTargetDto(target.Kind.ToString(), target.From, target.To);
}
```

`backend/src/Coaching.Application/Client/StudentPlanReader.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client;

/// <summary>Học viên đang đăng nhập + mọi phase thấy được (bỏ Nháp), phase hiện tại / sắp tới, "hôm nay" theo giờ VN của request.</summary>
public sealed record StudentContext(Student Student, IReadOnlyList<Phase> Phases, Phase? Current, Phase? Upcoming, DateOnly Today);

/// <summary>Một phase có nội dung đã nạp trọn + lịch học viên + lần dời + các ngày đã có nhật ký (mọi trạng thái).</summary>
public sealed record StudentPhaseView(Phase Phase, StudentSchedule Schedule, IReadOnlyList<SessionMove> Moves, IReadOnlySet<DateOnly> LoggedDays);

/// <summary>
/// NFR-f11-hom-nay-lich-dinh-duong-001: phần nạp chung của mọi API học viên F11 — học viên lấy từ token (không nhận StudentId từ request), phase lọc theo
/// học viên + coach của học viên; phase không thuộc học viên, Nháp, Đã lên lịch coi như không tồn tại (phase.not_found). Public vì handler public inject.
/// </summary>
public sealed class StudentPlanReader(ICurrentUser currentUser, IStudentRepository students, IPhaseRepository phases,
    ITrackingRepository tracking, PhaseActivation activation, IClock clock)
{
    private static readonly Error Unauthenticated = new("auth.unauthenticated", "Chưa đăng nhập.", ErrorKind.Unauthorized);

    public async Task<Result<StudentContext>> LoadAsync(CancellationToken ct = default)
    {
        if (currentUser.UserId is not { } userId)
            return Unauthenticated;
        // NFR-f11-hom-nay-lich-dinh-duong-001: học viên theo token
        if (await students.GetByUserIdAsync(userId, ct) is not { } student)
            return StudentErrors.NotFound;

        var today = clock.Today; // một "hôm nay" cho cả request
        var all = await phases.ListByStudentAsync(student.Id, student.CoachId, ct);
        // @ADR-f06a-phat-hanh-vong-doi-005: phase Đã lên lịch tới hẹn khi chương trình không có phase sống → tự chuyển khi đọc rồi đọc lại danh sách
        if (!all.Any(p => p.Status.IsLive())
            && all.FirstOrDefault(p => p.Status == PhaseStatus.Scheduled && p.StartDate <= today) is { } due
            && await phases.GetAsync(due.Id, student.CoachId, ct) is { } loaded)
        {
            await activation.CatchUpAsync(loaded, token => phases.GetAsync(due.Id, student.CoachId, token), ct);
            all = await phases.ListByStudentAsync(student.Id, student.CoachId, ct);
        }

        // @BR-f11-hom-nay-lich-dinh-duong-003 @BR-f11-hom-nay-lich-dinh-duong-004 @ADR-f11-hom-nay-lich-dinh-duong-002
        var visible = all.Where(StudentPhases.IsVisible).ToList();
        var current = StudentPhases.Current(visible);
        return new StudentContext(student, visible, current, StudentPhases.Upcoming(visible, current), today);
    }

    public async Task<Result<StudentPhaseView>> LoadPhaseAsync(StudentContext context, Guid phaseId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        // NFR-f11-hom-nay-lich-dinh-duong-001 @BR-f11-hom-nay-lich-dinh-duong-001 @BR-f11-hom-nay-lich-dinh-duong-002: chỉ phase của chính học viên và có
        // nội dung (Đang chạy / Tạm dừng / Đã kết thúc); còn lại 404 như không tồn tại
        if (context.Phases.FirstOrDefault(p => p.Id == phaseId) is not { } row || !StudentPhases.HasContent(row))
            return PhaseErrors.NotFound;
        if (await phases.GetAsync(phaseId, context.Student.CoachId, ct) is not { } phase || phase.StudentId != context.Student.Id)
            return PhaseErrors.NotFound;

        var moves = await tracking.ListMovesAsync([phase.Id], ct);
        var logs = await tracking.ListLogsAsync([phase.Id], ct);
        return new StudentPhaseView(phase, StudentSchedule.Of(phase, moves, context.Today), moves, logs.Select(l => l.Date).ToHashSet());
    }

    public async Task<StudentPhaseView?> LoadCurrentAsync(StudentContext context, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Current is not { } current || !StudentPhases.HasContent(current))
            return null;
        var view = await LoadPhaseAsync(context, current.Id, ct);
        return view.IsSuccess ? view.Value : null;
    }
}
```

`backend/src/Coaching.Application/Client/Queries/GetMyToday.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-007: GET /api/client/me/today — phase hiện tại (StudentPhases), phase sắp tới, dải tuần, buổi hôm nay, chỉ tiêu hôm nay
/// (chỉ phase Đang chạy), tóm tắt thực đơn, buổi kế tiếp. Không có tham số → validator rỗng.
/// </summary>
public sealed class GetMyTodayHandler(StudentPlanReader reader)
{
    public async Task<Result<MyTodayDto>> HandleAsync(CancellationToken ct = default)
    {
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var today = context.Today;
        var greeting = MyPlanViews.GreetingName(context.Student.FullName);

        // @BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch (là phase hiện tại hoặc phase sau phase hiện tại) chỉ lộ tên + ngày hẹn
        var current = context.Current;
        var upcoming = current?.Status == PhaseStatus.Scheduled ? current : context.Upcoming;
        var upcomingDto = upcoming is null
            ? null
            : new MyUpcomingDto(upcoming.Name, upcoming.StartDate, StudentPhases.WaitsForCurrent(upcoming, current, today));

        if (await reader.LoadCurrentAsync(context, ct) is not { } view)
            return new MyTodayDto(today, greeting, null, upcomingDto, null, null, null, null, null);

        var schedule = view.Schedule;
        var phase = view.Phase;
        var content = MyPlanViews.ContentShown(schedule);
        // @BR-f11-hom-nay-lich-dinh-duong-005: buổi hôm nay theo phiên bản hiệu lực hôm nay (StudentSchedule); @BR-f11-hom-nay-lich-dinh-duong-007 ngày dừng
        // không có buổi; @BR-f11-hom-nay-lich-dinh-duong-008 phase quá hạn vẫn có buổi; @BR-f11-hom-nay-lich-dinh-duong-009 sau kết thúc không có buổi
        var session = schedule.SessionsOn(today).FirstOrDefault();
        return new MyTodayDto(today, greeting,
            MyPlanViews.Phase(phase, content, schedule),
            upcomingDto,
            phase.Status.IsLive() ? MyPlanViews.Strip(schedule) : null,
            session is null ? null : MyPlanViews.Session(session, canMove: false, []),
            phase.Status == PhaseStatus.Running ? MyPlanViews.Targets(content.Targets) : null,
            MyPlanViews.Menu(content),
            // @BR-f11-hom-nay-lich-dinh-duong-010
            schedule.Next() is { } next ? new MyNextSessionDto(next.Content.Name, next.Date) : null);
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm `using Coaching.Application.Client;` (cạnh `using Coaching.Application.Client.Queries;`) và sau dòng `services.AddScoped<ListMyPhaseConclusionsHandler>(); …`:

```csharp
        services.AddScoped<StudentPlanReader>(); // NFR-f11-hom-nay-lich-dinh-duong-001
        services.AddScoped<GetMyTodayHandler>(); // @ADR-f11-hom-nay-lich-dinh-duong-007
```

- [x] **Step 6: Chạy test — xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Client"`
Expected: PASS 7/7.

- [x] **Step 7: Integration test (đỏ — chưa có endpoint)**

`backend/tests/Coaching.Api.IntegrationTests/Client/ClientRequests.cs`:

```csharp
using System.Net.Http.Headers;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Abstractions;
using Coaching.Application.Auth;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F11: học viên đăng nhập web học viên, phase Đang chạy từ hôm nay, URL API học viên, đọc mọi chuỗi trong JSON.</summary>
internal static class ClientRequests
{
    public const string TodayUrl = "/api/client/me/today";

    public static string WeekUrl(Guid phaseId, int week) => $"/api/client/me/phases/{phaseId}/weeks/{week}";

    public static async Task<(HttpClient Client, Guid StudentId)> StudentAsync(ApiFactory factory)
    {
        var (email, password) = await factory.CreateStudentAsync();
        Guid studentId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var mail = Email.Create(email);
            studentId = await db.Students.Where(s => s.Email == mail).Select(s => s.Id).SingleAsync();
        }
        var tokens = await factory.LoginAsync(email, password, ClientApp.Client);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return (client, studentId);
    }

    /// <summary>Phase 1 tuần bắt đầu hôm nay (đồng hồ thật), một buổi "Full body" đúng thứ của hôm nay, phát hành → Đang chạy.</summary>
    public static async Task<PhaseDetailDto> RunningTodayAsync(ApiFactory factory, HttpClient admin, Guid studentId, string name = "Phase 3")
    {
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, PhaseLifecycleRequests.Today(factory), 1, name);
        return await PhaseLifecycleRequests.PublishOkAsync(admin, draft);
    }

    /// <summary>Đổi phase bằng method nghiệp vụ (coach của phase là người sửa) rồi lưu — mỗi lần gọi một lần lưu.</summary>
    public static async Task ChangePhaseAsync(ApiFactory factory, Guid phaseId, Action<Phase, DateOnly, Guid, DateTimeOffset> change)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var coachUserId = await db.Coaches.Where(c => c.Id == coachId).Select(c => c.UserId).SingleAsync();
        var phase = await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phaseId}.");
        var clock = sp.GetRequiredService<IClock>();
        change(phase, clock.Today, coachUserId, clock.UtcNow);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    /// <summary>Mọi tên trường và chuỗi của JSON đã giải mã — body mặc định escape tiếng Việt (\uXXXX) nên so chuỗi thô dễ "qua" sai.</summary>
    public static IReadOnlyList<string> Strings(string json)
    {
        using var document = JsonDocument.Parse(json);
        var all = new List<string>();
        Walk(document.RootElement, all);
        return all;

        static void Walk(JsonElement element, List<string> all)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in element.EnumerateObject())
                    {
                        all.Add(property.Name);
                        Walk(property.Value, all);
                    }
                    break;
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                        Walk(item, all);
                    break;
                case JsonValueKind.String:
                    all.Add(element.GetString()!);
                    break;
            }
        }
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Client/MyTodayApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Client;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

[Collection(ApiCollection.Name)]
public sealed class MyTodayApiTests(ApiFactory factory)
{
    // @ADR-f11-hom-nay-lich-dinh-duong-007: học viên đọc trang hôm nay của phase Đang chạy của mình
    [Fact]
    public async Task ADR007_Student_reads_today_of_own_running_phase()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, studentId);

        var response = await client.GetAsync(ClientRequests.TodayUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var today = (await response.Content.ReadFromJsonAsync<MyTodayDto>(JsonSerializerOptions.Web))!;
        Assert.Equal(("Phase 3", "Running", "Full body"), (today.Phase!.Name, today.Phase.Status, today.Session!.Name));
        Assert.Equal(7, today.Week!.Days.Count);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: học viên khác không thấy phase của học viên này; coach gọi API học viên → 403
    [Fact]
    public async Task NFR001_Other_students_see_nothing_and_coach_is_forbidden()
    {
        var admin = await factory.AdminClientAsync();
        var (_, ownerId) = await ClientRequests.StudentAsync(factory);
        await ClientRequests.RunningTodayAsync(factory, admin, ownerId, "Phase riêng của A");
        var (other, _) = await ClientRequests.StudentAsync(factory);

        var response = await other.GetAsync(ClientRequests.TodayUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("Phase riêng của A", ClientRequests.Strings(await response.Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(ClientRequests.TodayUrl)).StatusCode);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-002 @ADR-f11-hom-nay-lich-dinh-duong-007: ghi chú hồ sơ, lý do và mục tiêu phase tiếp theo, lý do sửa / người sửa phiên
    // bản, nội dung bản đã huỷ không bao giờ có trong dữ liệu trả cho học viên
    [Fact]
    public async Task NFR002_Today_never_contains_coach_internal_notes()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, studentId);
        await ClientRequests.ChangePhaseAsync(factory, phase.Id, (p, today, coachUserId, now) =>
            p.CreateVersion(p.CaptureContent() with { Goal = "Mục tiêu bản 2" }, today, "Học viên than đói", today, coachUserId, now));
        Guid pendingId = default;
        await ClientRequests.ChangePhaseAsync(factory, phase.Id, (p, today, coachUserId, now) =>
            pendingId = p.CreateVersion(p.CaptureContent() with { Goal = "Bản đã huỷ" }, today.AddDays(1), "Đổi ý", today, coachUserId, now).Id);
        await ClientRequests.ChangePhaseAsync(factory, phase.Id, (p, today, _, now) => p.CancelPendingVersion(pendingId, today, now));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Students] SET [InternalNote] = {"Hay bỏ buổi chân"} WHERE [Id] = {studentId}");
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Phases] SET [NextPhaseNote] = {"Chuyển sang Lean bulk"} WHERE [Id] = {phase.Id}");
        }

        var response = await client.GetAsync(ClientRequests.TodayUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var strings = ClientRequests.Strings(await response.Content.ReadAsStringAsync());
        Assert.Contains("Mục tiêu bản 2", strings); // đối chứng: đọc được chuỗi tiếng Việt đã giải mã
        foreach (var hidden in new[] { "Hay bỏ buổi chân", "Chuyển sang Lean bulk", "Học viên than đói", "Bản đã huỷ", "Đổi ý" })
            Assert.DoesNotContain(hidden, strings);
        foreach (var key in new[] { "reason", "createdBy", "createdByUserId", "nextPhaseNote", "internalNote", "originalMeals", "versionNumber" })
            Assert.DoesNotContain(strings, s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyTodayApiTests"`
Expected: FAIL — `Assert.Equal() Failure: Expected: OK Actual: NotFound` (chưa có route).

- [x] **Step 8: Controller**

`backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs`:

```csharp
using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F11 — giáo án của học viên đang đăng nhập (StudentOnly; coach gọi → 403). NFR-f11-hom-nay-lich-dinh-duong-001: không nhận StudentId từ request.
/// @ADR-f11-hom-nay-lich-dinh-duong-007: DTO riêng phía học viên.
/// </summary>
public sealed class MyPlanController(GetMyTodayHandler today) : ClientControllerBase
{
    [HttpGet("~/api/client/me/today")]
    [ProducesResponseType<MyTodayDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Today(CancellationToken cancellationToken) =>
        (await today.HandleAsync(cancellationToken)).ToActionResult(this);
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyTodayApiTests|FullyQualifiedName~Architecture"`
Expected: PASS (3 test MyTodayApiTests + test kiến trúc hiện có).

- [x] **Step 9: Acceptance — `MyPlanApi`**

`backend/tests/Coaching.Acceptance/Support/MyPlanApi.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Infrastructure.Identity;
using Coaching.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F11: học viên dùng web học viên — tạo học viên đăng nhập được (tên do scenario đặt), gọi /api/client/me/* bằng token học viên (đăng nhập lại mỗi lần
/// vì "hôm nay là …" có thể tua lùi = dựng lại host, token cũ hết dùng), dựng phase cho học viên (API coach + PhaseStateSeeder), phiên bản qua method
/// nghiệp vụ. Nhớ body mọi GET phía học viên (NFR-f11-hom-nay-lich-dinh-duong-002).
/// </summary>
public sealed class MyPlanApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PlanExerciseApi planExercises, PhaseStateSeeder seeder)
{
    public const string TodayUrl = "/api/client/me/today";

    public const string StudentPassword = "Student@123";

    public const string DefaultExercise = "Bench press";

    private readonly Dictionary<string, string> _emails = new();

    private string? _me;

    /// <summary>"Học viên đó" của living doc F11 — học viên đã đăng nhập ở Background.</summary>
    public string Me => _me ?? throw new InvalidOperationException("Scenario chưa có học viên đăng nhập web học viên.");

    public List<string> Received { get; } = [];

    public MyTodayDto? LastToday { get; private set; }

    public DateOnly Today => StepText.VietnamDate(ctx.Clock.GetUtcNow());

    /// <summary>Tài khoản học viên (mật khẩu riêng, Đã kích hoạt) + hồ sơ Student của coach seed; ghi vào StudentApi.Ids; đăng nhập coach nếu chưa.</summary>
    public async Task<Guid> SignUpAsync(string fullName)
    {
        if (students.AdminToken is null)
            await students.LoginCoachAsync();
        var email = $"hv-{Guid.NewGuid():N}@acceptance.local";
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var users = sp.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = email, Email = email, FullName = fullName, EmailConfirmed = true };
        var created = await users.CreateAsync(user, StudentPassword);
        if (!created.Succeeded)
            throw new InvalidOperationException(string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, Roles.Student);

        var db = sp.GetRequiredService<AppDbContext>();
        var adminEmail = Email.Create(AcceptanceContext.AdminEmail);
        var coach = await db.Coaches.SingleAsync(c => c.Email == adminEmail);
        var now = sp.GetRequiredService<IClock>().UtcNow;
        var student = Student.Create(coach.Id, user.Id, fullName, Email.Create(email), now);
        student.Activate(now);
        db.Students.Add(student);
        await db.SaveChangesAsync();

        students.Ids[fullName] = student.Id;
        _emails[fullName] = email;
        _me = fullName;
        phases.CurrentStudent = fullName;
        return student.Id;
    }

    public async Task<string> TokenAsync(string? fullName = null)
    {
        var name = fullName ?? Me;
        if (!_emails.TryGetValue(name, out var email))
            throw new InvalidOperationException($"Học viên \"{name}\" chưa đăng nhập web học viên.");
        return (await ctx.LoginOkAsync(email, StudentPassword, "client")).AccessToken;
    }

    /// <summary>GET bằng token học viên (ghi ctx.LastResponse) và nhớ body.</summary>
    public async Task<HttpResponseMessage> GetAsync(string url, string? fullName = null)
    {
        var token = await TokenAsync(fullName);
        var response = await ctx.GetAsync(url, token);
        Received.Add(await response.Content.ReadAsStringAsync());
        return response;
    }

    /// <summary>Gửi lệnh bằng token học viên (ghi ctx.LastResponse) — Task 6 dùng cho POST dời buổi.</summary>
    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body, string? fullName = null) =>
        await ctx.SendJsonAsync(method, url, body, await TokenAsync(fullName));

    public async Task<MyTodayDto> TodayAsync()
    {
        var response = await GetAsync(TodayUrl);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LastToday = (await response.Content.ReadFromJsonAsync<MyTodayDto>())!;
        return LastToday;
    }

    /// <summary>
    /// Phase của <paramref name="student"/> với lịch tuần (buổi, thứ, một bài mỗi buổi) và chỉ tiêu: nháp ở ngày an toàn qua API coach rồi đặt ngày bắt đầu +
    /// trạng thái bằng DB (PhaseStateSeeder — không lịch sử, không phiên bản). Học viên không Đang coaching được tạm đưa về Đang coaching lúc dựng (API
    /// coach chặn tạo phase cho học viên Đã kết thúc) rồi trả lại trạng thái cũ. Đặt PhaseApi.CurrentStudent / CurrentPhase.
    /// </summary>
    public async Task<Guid> SeedAsync(string student, string phase, DateOnly start, int weeks,
        IReadOnlyList<(string Session, int Weekday, string Exercise)> sessions, PhaseStatus status, int? sessionsPerWeek = null,
        TargetsCommand? targets = null, DateOnly? endedOn = null, DateOnly? pausedOn = null)
    {
        var studentId = await students.EnsureAsync(student);
        var held = await CoachingStatusAsync(studentId);
        if (held != CoachingStatus.Active)
            await SetCoachingAsync(studentId, CoachingStatus.Active);
        try
        {
            var perWeek = sessionsPerWeek ?? Math.Clamp(sessions.Count, 1, 7);
            await phases.CreateOkAsync(student, new CreatePhaseCommand(phase, PhaseLifecycleApi.SafeStart, weeks, perWeek, PhaseLifecycleApi.Goal, null));
            var drafts = new List<SessionDraft>();
            foreach (var (session, weekday, exercise) in sessions)
                drafts.Add(PhaseSessionApi.NewSession(session, weekday,
                    exercises: [PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(exercise))]));
            var response = await phases.TrySaveAsync(phase, c => c with { Sessions = drafts, Targets = targets });
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());

            var phaseId = phases.IdOf(phase);
            await seeder.SetStartAsync(phaseId, start);
            switch (status)
            {
                case PhaseStatus.Draft:
                    break;
                case PhaseStatus.Scheduled:
                    await seeder.ScheduledAsync(phaseId, start);
                    break;
                case PhaseStatus.Running:
                    await seeder.RunningAsync(phaseId, start);
                    break;
                case PhaseStatus.Paused:
                    await seeder.RunningAsync(phaseId, start);
                    await seeder.PausedAsync(phaseId, pausedOn ?? throw new ArgumentNullException(nameof(pausedOn)));
                    break;
                case PhaseStatus.Ended:
                    await seeder.EndedAsync(phaseId, start, endedOn ?? throw new ArgumentNullException(nameof(endedOn)));
                    break;
            }
            phases.CurrentStudent = student;
            phases.CurrentPhase = phase;
            return phaseId;
        }
        finally
        {
            if (held != CoachingStatus.Active)
                await SetCoachingAsync(studentId, held);
        }
    }

    /// <summary>
    /// Phiên bản hiệu lực <paramref name="effectiveDate"/> tạo "hôm nay" của scenario qua Phase.CreateVersion (coach phụ trách là người sửa): hiệu lực hôm nay
    /// → áp dụng ngay; sau hôm nay → chờ. Phase dựng bằng DB chưa có phiên bản → Domain tự dựng Bản 1, bản mới là Bản 2. Không ghi lịch sử phase.
    /// </summary>
    public async Task<Guid> CreateVersionAsync(Guid phaseId, DateOnly effectiveDate, Func<PhaseContent, PhaseContent> change, string reason = "Kịch bản F11")
    {
        var created = Guid.Empty;
        var today = Today;
        await ChangePhaseAsync(phaseId, (phase, coachUserId) =>
            created = phase.CreateVersion(change(phase.CaptureContent()), effectiveDate, reason, today, coachUserId, TrackingSeeder.Vn(today, 8)).Id);
        return created;
    }

    public Task CancelVersionAsync(Guid phaseId, Guid versionId)
    {
        var today = Today;
        return ChangePhaseAsync(phaseId, (phase, _) => phase.CancelPendingVersion(versionId, today, ctx.Clock.GetUtcNow()));
    }

    /// <summary>
    /// NFR-f11-hom-nay-lich-dinh-duong-002: phase Đã kết thúc có thực đơn gốc và Bản 2 kèm lý do sửa — dựng lại đúng thứ tự đời thật bằng DB (Nháp → chốt
    /// thực đơn gốc → Đang chạy → Bản 2 hiệu lực ngày thứ 8 của phase → Đã kết thúc như cũ). Không lịch sử.
    /// </summary>
    public async Task OriginalMenuAndRevisionAsync(Guid phaseId, string reason)
    {
        DateOnly start;
        DateOnly endedOn;
        await using (var scope = ctx.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.Phases.Where(p => p.Id == phaseId).Select(p => new { p.StartDate, p.EndedOn, p.Status }).SingleAsync();
            Assert.Equal(PhaseStatus.Ended, row.Status);
            (start, endedOn) = (row.StartDate, row.EndedOn!.Value);
            await db.Phases.Where(p => p.Id == phaseId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PhaseStatus.Draft).SetProperty(p => p.EndedOn, (DateOnly?)null));
        }
        await ChangePhaseAsync(phaseId, (phase, _) => phase.PinOriginalMenu());
        await seeder.RunningAsync(phaseId, start);
        var inside = start.AddDays(7);
        await ChangePhaseAsync(phaseId, (phase, coachUserId) =>
            phase.CreateVersion(phase.CaptureContent() with { Goal = "Bản 2 sau khi học viên báo" }, inside, reason, inside, coachUserId,
                TrackingSeeder.Vn(inside, 8)));
        await seeder.EndedAsync(phaseId, start, endedOn);
    }

    public async Task<CoachingStatus> CoachingStatusAsync(Guid studentId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Students.Where(s => s.Id == studentId).Select(s => s.CoachingStatus).SingleAsync();
    }

    /// <summary>Trạng thái coaching ghi thẳng DB (không lịch sử) — dựng tiền đề, không phải hành vi đang kiểm.</summary>
    public async Task SetCoachingAsync(Guid studentId, CoachingStatus status)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Students.Where(s => s.Id == studentId).ExecuteUpdateAsync(s => s.SetProperty(x => x.CoachingStatus, status));
        Assert.Equal(1, rows);
    }

    public async Task<int> LogCountAsync(Guid phaseId, DateOnly date)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.SessionLogs.CountAsync(l => l.PhaseId == phaseId && l.Date == date);
    }

    /// <summary>Mọi tên trường và chuỗi của JSON đã giải mã (body mặc định escape tiếng Việt thành \uXXXX); body rỗng → rỗng.</summary>
    public static IReadOnlyList<string> Strings(string json)
    {
        var all = new List<string>();
        if (string.IsNullOrWhiteSpace(json))
            return all;
        using var document = JsonDocument.Parse(json);
        Walk(document.RootElement, all);
        return all;

        static void Walk(JsonElement element, List<string> all)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in element.EnumerateObject())
                    {
                        all.Add(property.Name);
                        Walk(property.Value, all);
                    }
                    break;
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                        Walk(item, all);
                    break;
                case JsonValueKind.String:
                    all.Add(element.GetString()!);
                    break;
            }
        }
    }

    private async Task ChangePhaseAsync(Guid phaseId, Action<Phase, Guid> change)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var coachUserId = await db.Coaches.Where(c => c.Id == coachId).Select(c => c.UserId).SingleAsync();
        var phase = await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phaseId}.");
        change(phase, coachUserId);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }
}
```

- [x] **Step 10: Acceptance — `StudentPlanSteps`**

Dùng lại (KHÔNG bind lại): `hôm nay là "…" theo giờ Việt Nam` (StudentRegistrationSteps), `coach "…" đã đăng nhập` (StudentCreateSteps), `học viên đó có phase "…" đang chạy từ "…", N tuần` (DashboardSteps — dựng lịch đủ buổi F06a cho "học viên đó" = PhaseApi.CurrentStudent), `học viên đó có phase "…" đã lên lịch bắt đầu "…"` (PhaseLifecycleSteps), `học viên "…" có phase "…" đang chạy từ "…", N tuần` (PhaseLifecycleSteps), `phase "…" đã tạm dừng từ "…"` (PhasePauseSteps). Mọi binding mới dưới đây đã grep không trùng câu nào trong `backend/tests/Coaching.Acceptance/Steps`; phần lịch tuần (`S`) bắt buộc bắt đầu bằng `thứ …`/`Chủ nhật` nên không đụng các binding `…, N tuần, chỉ tiêu ngủ …`, `…, có buổi tập thứ Sáu`, `…, bài "…" N set` có sẵn.

`backend/tests/Coaching.Acceptance/Steps/StudentPlanSteps.cs`:

```csharp
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F11 Task 4 — học viên đăng nhập web học viên, dựng phase / phiên bản / dời buổi / nhật ký cho "học viên đó" (dùng chung Task 5–8), trang Hôm nay,
/// cô lập dữ liệu (NFR-f11-hom-nay-lich-dinh-duong-001, NFR-f11-hom-nay-lich-dinh-duong-002). @ADR-f11-hom-nay-lich-dinh-duong-007.
/// </summary>
[Binding]
public sealed class StudentPlanSteps(AcceptanceContext ctx, MyPlanApi myPlan, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle,
    PhaseStateSeeder seeder, TrackingSeeder tracking, PlanExerciseApi planExercises)
{
    private const string Q = @"""([^""]*)""";
    private const string W = PhaseSessionApi.WeekdayPattern;
    private const string Day = "(?:thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật)";

    /// <summary>Lịch tuần: một hoặc nhiều `thứ X tập "Buổi"` cách nhau ", " (bắt buộc bắt đầu bằng thứ).</summary>
    private const string S = "(" + Day + @" tập ""[^""]*""(?:, " + Day + @" tập ""[^""]*"")*)";

    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static decimal Number(string text) => decimal.Parse(text, NumberStyles.Number, Vi);

    private Guid ThatPhase => phases.IdOf(phases.Phase);

    private Guid MeId => students.Ids[myPlan.Me];

    private static IReadOnlyList<(string Session, int Weekday, string Exercise)> Schedule(string text) =>
        Regex.Matches(text, "(" + Day + @") tập ""([^""]*)""")
            .Select(m => (m.Groups[2].Value, PhaseSessionApi.Weekday(m.Groups[1].Value), MyPlanApi.DefaultExercise))
            .ToList();

    private static void AssertWeekday(string weekday, DateOnly date) =>
        Assert.Equal(PhaseSessionApi.Weekday(weekday), PhaseSession.WeekdayOf(date));

    private static PhaseContent Rename(PhaseContent content, string weekday, string name)
    {
        var day = PhaseSessionApi.Weekday(weekday);
        Assert.Contains(content.Sessions, s => s.Weekday == day);
        return content with { Sessions = content.Sessions.Select(s => s.Weekday == day ? s with { Name = name } : s).ToList() };
    }

    private static string TargetText(MyTargetDto target) => target.Kind switch
    {
        "Range" => $"{target.From.ToString("#,0.##", Vi)}–{target.To!.Value.ToString("#,0.##", Vi)}",
        "AtLeast" => $"từ {target.From.ToString("#,0.##", Vi)}",
        _ => target.From.ToString("#,0.##", Vi),
    };

    private MyTodayDto LastToday => myPlan.LastToday ?? throw new InvalidOperationException("Scenario chưa xem trang hôm nay.");

    // ---------- Background / thời điểm ----------

    [Given("^học viên " + Q + " đã đăng nhập$")]
    public Task SignedIn(string fullName) => myPlan.SignUpAsync(fullName);

    // @BR-f11-hom-nay-lich-dinh-duong-005: "23/11/2026 23:59" giờ Việt Nam (vẫn là ngày 23/11 theo giờ VN, 16:59 UTC)
    [Given("^bây giờ là " + Q + " theo giờ Việt Nam$")]
    public Task NowIs(string text)
    {
        var parts = text.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        return students.MoveClockToAsync(StepText.VietnamTime(parts[0], time.Hour, time.Minute));
    }

    // ---------- Given: phase của "học viên đó" ----------

    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, " + S + "$")]
    public Task ThatRunningWith(string phase, string start, int weeks, string schedule) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, Schedule(schedule), PhaseStatus.Running);

    // @BR-f11-hom-nay-lich-dinh-duong-017: "N buổi mỗi tuần" — buổi nêu tên + buổi lấp từ lịch đủ buổi F06a (T3 Pull, T5 Upper, T6 Legs…) tới đủ N buổi
    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, (\d+) buổi mỗi tuần, " + S + "$")]
    public Task ThatRunningPerWeek(string phase, string start, int weeks, int perWeek, string schedule)
    {
        var sessions = Schedule(schedule).ToList();
        foreach (var full in PhaseLifecycleApi.FullSessions)
        {
            if (sessions.Count >= perWeek)
                break;
            if (sessions.All(s => s.Weekday != full.Weekday && s.Session != full.Session))
                sessions.Add(full);
        }
        Assert.Equal(perWeek, sessions.Count);
        return myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, sessions, PhaseStatus.Running, perWeek);
    }

    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, buổi " + Q + " " + W + " có bài " + Q + "$")]
    public Task ThatRunningSessionExercise(string phase, string start, int weeks, string session, string weekday, string exercise) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, [(session, PhaseSessionApi.Weekday(weekday), exercise)], PhaseStatus.Running);

    // @BR-f11-hom-nay-lich-dinh-duong-005: chỉ tiêu bước của nội dung phase (lịch đủ buổi F06a)
    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu bước " + Q + " đến " + Q + "$")]
    public Task ThatRunningStepsTarget(string phase, string start, int weeks, string from, string to) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, PhaseLifecycleApi.FullSessions, PhaseStatus.Running,
            targets: new TargetsCommand(new TargetCommand("Range", Number(from), Number(to)), null, null, null, null));

    [Given("^học viên đó có phase " + Q + " bắt đầu " + Q + @", (\d+) tuần, " + S + ", đã kết thúc ngày " + Q + "$")]
    public Task ThatEndedWith(string phase, string start, int weeks, string schedule, string endedOn) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, Schedule(schedule), PhaseStatus.Ended, endedOn: Date(endedOn));

    [Given("^học viên đó có phase " + Q + " bắt đầu " + Q + @", (\d+) tuần, đã kết thúc ngày " + Q + "$")]
    public Task ThatEnded(string phase, string start, int weeks, string endedOn) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, PhaseLifecycleApi.FullSessions, PhaseStatus.Ended, endedOn: Date(endedOn));

    [Given("^học viên đó có phase " + Q + " bắt đầu " + Q + @", (\d+) tuần, " + S + ", đang tạm dừng từ " + Q + "$")]
    public Task ThatPausedWith(string phase, string start, int weeks, string schedule, string pausedOn) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, Schedule(schedule), PhaseStatus.Paused, pausedOn: Date(pausedOn));

    // @BR-f11-hom-nay-lich-dinh-duong-001: buổi xếp đúng thứ của ngày bắt đầu (tuần 1 có buổi); tạm dừng: bắt đầu trước ngày dừng 7 ngày; đã kết thúc:
    // 4 tuần kết thúc đúng ngày nêu
    [Given("^học viên đó có phase " + Q + " (đang chạy từ|đang tạm dừng từ|đã kết thúc ngày) " + Q + " với buổi " + Q + " có bài " + Q + "$")]
    public Task ThatWithSession(string phase, string state, string date, string session, string exercise)
    {
        var day = Date(date);
        var (status, start) = state switch
        {
            "đang chạy từ" => (PhaseStatus.Running, day),
            "đang tạm dừng từ" => (PhaseStatus.Paused, day.AddDays(-7)),
            _ => (PhaseStatus.Ended, day.AddDays(-(7 * 4 - 1))),
        };
        return myPlan.SeedAsync(myPlan.Me, phase, start, 4, [(session, PhaseSession.WeekdayOf(start), exercise)], status,
            endedOn: status == PhaseStatus.Ended ? day : null, pausedOn: status == PhaseStatus.Paused ? day : null);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-002
    [Given("^học viên đó có phase " + Q + " đã lên lịch bắt đầu " + Q + " với buổi " + Q + " có bài " + Q + "$")]
    public Task ThatScheduledWithSession(string phase, string start, string session, string exercise) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), 4, [(session, PhaseSession.WeekdayOf(Date(start)), exercise)], PhaseStatus.Scheduled);

    // @BR-f11-hom-nay-lich-dinh-duong-003
    [Given("^học viên đó có phase nháp " + Q + " bắt đầu " + Q + "$")]
    public Task ThatDraft(string phase, string start) =>
        myPlan.SeedAsync(myPlan.Me, phase, Date(start), 4, PhaseLifecycleApi.FullSessions, PhaseStatus.Draft);

    // @BR-f11-hom-nay-lich-dinh-duong-004
    [Given("^học viên đó chỉ có phase nháp " + Q + "$")]
    public Task ThatOnlyDraft(string phase) =>
        myPlan.SeedAsync(myPlan.Me, phase, PhaseLifecycleApi.DraftStart, 4, PhaseLifecycleApi.FullSessions, PhaseStatus.Draft);

    // @BR-f11-hom-nay-lich-dinh-duong-004 (dòng Examples 1): kết thúc hôm qua, chạy từ hôm nay, lên lịch ngày nêu
    [Given("^học viên đó có phase " + Q + " đã kết thúc, phase " + Q + " đang chạy và phase " + Q + " đã lên lịch bắt đầu " + Q + "$")]
    public async Task ThatEndedRunningScheduled(string ended, string running, string scheduled, string start)
    {
        await lifecycle.SeedEndedAsync(myPlan.Me, ended, myPlan.Today.AddDays(-1));
        await lifecycle.SeedRunningAsync(myPlan.Me, running, myPlan.Today);
        await lifecycle.SeedScheduledAsync(myPlan.Me, scheduled, Date(start));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004 (dòng Examples 2)
    [Given("^học viên đó có phase " + Q + " đã kết thúc, phase " + Q + " đã lên lịch bắt đầu " + Q + " và " + Q + " bắt đầu " + Q + "$")]
    public async Task ThatEndedAndTwoScheduled(string ended, string first, string firstStart, string second, string secondStart)
    {
        await lifecycle.SeedEndedAsync(myPlan.Me, ended, myPlan.Today.AddDays(-1));
        await lifecycle.SeedScheduledAsync(myPlan.Me, first, Date(firstStart));
        await lifecycle.SeedScheduledAsync(myPlan.Me, second, Date(secondStart));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004 (dòng Examples 3)
    [Given("^học viên đó có chỉ phase " + Q + " đã kết thúc ngày " + Q + "$")]
    public Task ThatOnlyEnded(string phase, string endedOn) => lifecycle.SeedEndedAsync(myPlan.Me, phase, Date(endedOn));

    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, " + S + "$")]
    public Task NamedRunningWith(string student, string phase, string start, int weeks, string schedule) =>
        myPlan.SeedAsync(student, phase, Date(start), weeks, Schedule(schedule), PhaseStatus.Running);

    // @BR-f11-hom-nay-lich-dinh-duong-007: khoảng dừng đã đóng [từ, tiếp tục)
    [Given("^phase " + Q + " đã tạm dừng từ " + Q + " và tiếp tục ngày " + Q + "$")]
    public Task PausedAndResumed(string phase, string from, string resumedOn) =>
        seeder.PastPauseAsync(phases.IdOf(phase), Date(from), Date(resumedOn).DayNumber - Date(from).DayNumber);

    [Given("^học viên đó có trạng thái coaching (Tạm dừng|Đã kết thúc)$")]
    public Task ThatCoaching(string status) =>
        myPlan.SetCoachingAsync(MeId, status == "Tạm dừng" ? CoachingStatus.Paused : CoachingStatus.Ended);

    // ---------- Given: phiên bản giáo án (@BR-f11-hom-nay-lich-dinh-duong-005, @BR-f11-hom-nay-lich-dinh-duong-006) ----------

    [Given("^Bản 2 của phase đó hiệu lực từ " + Q + " đặt chỉ tiêu bước " + Q + " đến " + Q + "$")]
    public Task VersionStepsTarget(string effective, string from, string to) =>
        myPlan.CreateVersionAsync(ThatPhase, Date(effective),
            c => c with { Targets = c.Targets with { Steps = new ActivityTarget(TargetKind.Range, Number(from), Number(to)) } });

    [Given("^Bản 2 của phase đó chờ hiệu lực từ " + Q + " đổi buổi " + W + " thành " + Q + " và buổi " + W + " thành " + Q + "$")]
    public Task PendingVersionRename(string effective, string firstDay, string firstName, string secondDay, string secondName)
    {
        Assert.True(Date(effective) > myPlan.Today, "Bản chờ phải hiệu lực sau hôm nay.");
        return myPlan.CreateVersionAsync(ThatPhase, Date(effective), c => Rename(Rename(c, firstDay, firstName), secondDay, secondName));
    }

    [Given("^Bản 2 của phase đó hiệu lực từ " + Q + " đổi buổi " + W + " thành " + Q + " đã bị huỷ$")]
    public async Task CancelledVersion(string effective, string weekday, string name)
    {
        var versionId = await myPlan.CreateVersionAsync(ThatPhase, Date(effective), c => Rename(c, weekday, name));
        await myPlan.CancelVersionAsync(ThatPhase, versionId);
    }

    [Given("^Bản 2 của phase đó hiệu lực từ " + Q + " đổi bài của buổi " + Q + " thành " + Q + "$")]
    public async Task VersionExercise(string effective, string session, string exercise)
    {
        var exerciseId = await planExercises.EnsureExerciseAsync(exercise);
        await myPlan.CreateVersionAsync(ThatPhase, Date(effective), c =>
        {
            Assert.Contains(c.Sessions, s => s.Name == session);
            return c with
            {
                Sessions = c.Sessions.Select(s => s.Name != session ? s : s with
                {
                    Exercises = [new SessionExerciseContent(Guid.CreateVersion7(), exerciseId,
                        new ExerciseSnapshot(exercise, "Ngực", "Machine", null), PlanDose.Default, null)],
                }).ToList(),
            };
        });
    }

    // ---------- Given: ghi chú nội bộ (NFR-f11-hom-nay-lich-dinh-duong-002) ----------

    [Given("^học viên đó có ghi chú hồ sơ nội bộ " + Q + "$")]
    public Task ThatInternalNote(string note) => students.UpdateNoteOkAsync(myPlan.Me, note);

    [Given("^học viên đó có phase " + Q + " đã kết thúc với lý do và mục tiêu phase tiếp theo " + Q + "$")]
    public async Task ThatEndedWithNextNote(string phase, string note)
    {
        var phaseId = await lifecycle.SeedEndedAsync(myPlan.Me, phase, myPlan.Today.AddDays(-1));
        await seeder.ConclusionAsync(phaseId, PhaseLifecycleApi.DefaultConclusion, note);
    }

    [Given("^phase " + Q + " có thực đơn gốc và Bản 2 với lý do sửa " + Q + "$")]
    public Task OriginalMenuAndRevision(string phase, string reason) => myPlan.OriginalMenuAndRevisionAsync(phases.IdOf(phase), reason);

    // ---------- Given: dời buổi, nhật ký (ghi thẳng DB — không phụ thuộc API dời của Task 6) ----------

    [Given("^buổi " + Q + " " + W + " " + Q + " đã được dời sang " + W + " " + Q + "$")]
    public async Task Moved(string session, string fromDay, string from, string toDay, string to)
    {
        AssertWeekday(fromDay, Date(from));
        AssertWeekday(toDay, Date(to));
        Assert.False(string.IsNullOrWhiteSpace(session));
        await tracking.MoveAsync(ThatPhase, Date(from), Date(to));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-012: nhật ký mọi trạng thái
    [Given("^buổi " + Q + " ngày " + Q + " đã có nhật ký (Hoàn thành|Lưu dở|Bỏ buổi)$")]
    public Task SessionLogged(string session, string date, string status) =>
        tracking.LogAsync(MeId, ThatPhase, Date(date), session, status switch
        {
            "Hoàn thành" => SessionLogStatus.Completed,
            "Lưu dở" => SessionLogStatus.Draft,
            _ => SessionLogStatus.Skipped,
        });

    [Given("^buổi " + Q + " ngày " + Q + " chưa có nhật ký$")]
    public async Task SessionNotLogged(string session, string date)
    {
        Assert.False(string.IsNullOrWhiteSpace(session));
        Assert.Equal(0, await myPlan.LogCountAsync(ThatPhase, Date(date)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-016
    [Given("^ngày nghỉ " + W + " " + Q + " đã có nhật ký$")]
    public Task RestDayLogged(string weekday, string date)
    {
        AssertWeekday(weekday, Date(date));
        return tracking.LogAsync(MeId, ThatPhase, Date(date), "Buổi tự do", SessionLogStatus.Completed);
    }

    // ---------- When ----------

    [When("^học viên xem trang hôm nay$")]
    public Task ViewToday() => myPlan.TodayAsync();

    // NFR-f11-hom-nay-lich-dinh-duong-001
    [When("^coach xem trang hôm nay dành cho học viên$")]
    public Task CoachViewsToday() => ctx.GetAsync(MyPlanApi.TodayUrl, students.AdminToken);

    // ---------- Then: trang hôm nay ----------

    // @BR-f11-hom-nay-lich-dinh-duong-005
    [Then("^chỉ tiêu bước hôm nay là " + Q + "$")]
    public void StepsTargetIs(string expected) =>
        Assert.Equal(expected, TargetText(LastToday.Targets?.Steps ?? throw new InvalidOperationException("Hôm nay không có chỉ tiêu bước.")));

    [Then("^hôm nay học viên không có buổi tập$")]
    public void NoSessionToday() => Assert.Null(LastToday.Session);

    // @BR-f11-hom-nay-lich-dinh-duong-007
    [Then("^học viên biết phase " + Q + " đang tạm dừng từ " + Q + "$")]
    public void KnowsPaused(string phase, string from) =>
        Assert.Equal((phase, "Paused", (DateOnly?)Date(from)), (LastToday.Phase!.Name, LastToday.Phase.Status, LastToday.Phase.PausedSince));

    // đọc lại trang hôm nay (bước Then sau lệnh dời của Task 6 cũng dùng)
    [Then("^buổi hôm nay của học viên là " + Q + "$")]
    public async Task TodaySessionIs(string session) => Assert.Equal(session, (await myPlan.TodayAsync()).Session?.Name);

    // @BR-f11-hom-nay-lich-dinh-duong-010
    [Then("^buổi kế tiếp là " + Q + " ngày " + Q + "$")]
    public void NextSessionIs(string session, string date) => Assert.Equal(new MyNextSessionDto(session, Date(date)), LastToday.NextSession);

    [Then("^học viên không có buổi kế tiếp$")]
    public void NoNextSession() => Assert.Null(LastToday.NextSession);

    // @BR-f11-hom-nay-lich-dinh-duong-002
    [Then("^học viên biết " + Q + " bắt đầu khi phase hiện tại kết thúc$")]
    public void KnowsWaiting(string phase) =>
        Assert.Equal((phase, true), (LastToday.Upcoming!.Name, LastToday.Upcoming.WaitsForCurrent));

    // @BR-f11-hom-nay-lich-dinh-duong-004
    [Then("^học viên chưa có phase hiện tại và biết coach đang chuẩn bị giáo án$")]
    public void NoCurrentPhase() => Assert.Equal(((MyPhaseDto?)null, (MyUpcomingDto?)null), (LastToday.Phase, LastToday.Upcoming));

    // @BR-f11-hom-nay-lich-dinh-duong-003: phase Nháp không lộ tên, ngày, nội dung
    [Then("^học viên chỉ biết phase " + Q + "$")]
    public void KnowsOnly(string phase)
    {
        Assert.Equal(phase, LastToday.Phase?.Name);
        Assert.Null(LastToday.Upcoming);
        var names = phases.Ids.Keys.Where(n => n != phase).ToList();
        Assert.All(MyPlanApi.Strings(myPlan.Received[^1]), s => Assert.DoesNotContain(s, names));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-004: phase hiện tại = phase có nội dung, hoặc phase Đã lên lịch khi chưa có phase có nội dung
    [Then("^phase hiện tại của học viên là " + Q + "$")]
    public void CurrentPhaseIs(string phase) => Assert.Equal(phase, LastToday.Phase?.Name ?? LastToday.Upcoming?.Name);

    // ---------- Then: cô lập dữ liệu ----------

    // NFR-f11-hom-nay-lich-dinh-duong-001: phase của học viên khác → 404 phase.not_found (như không tồn tại); dùng cho cả xem (Task 5) và dời (Task 6)
    [Then("^phase đó coi như không tồn tại với học viên " + Q + "$")]
    public async Task PhaseNotFoundFor(string student)
    {
        Assert.True(students.Ids.ContainsKey(student));
        var response = ctx.LastResponse!;
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("phase.not_found", await StudentApi.ErrorCodeAsync(response));
    }

    [Then("^coach bị từ chối$")]
    public void CoachForbidden() => Assert.Equal(HttpStatusCode.Forbidden, ctx.LastResponse!.StatusCode);

    // NFR-f11-hom-nay-lich-dinh-duong-002 @ADR-f11-hom-nay-lich-dinh-duong-007: mọi body học viên nhận (hôm nay + lịch) — so trên chuỗi đã giải mã
    [Then("^dữ liệu học viên nhận không chứa " + Q + ", " + Q + ", " + Q + ", người sửa phiên bản hay thực đơn gốc$")]
    public void NoInternalNotes(string first, string second, string third)
    {
        var strings = myPlan.Received.SelectMany(MyPlanApi.Strings).ToList();
        Assert.Contains(phases.Phase, strings); // đối chứng: đã nhận nội dung phase
        foreach (var hidden in new[] { first, second, third, AcceptanceContext.AdminName })
            Assert.DoesNotContain(hidden, strings);
        foreach (var key in new[] { "reason", "createdBy", "createdByUserId", "updatedBy", "originalMeals", "nextPhaseNote", "internalNote" })
            Assert.DoesNotContain(strings, s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase));
    }
}
```

- [x] **Step 11: Gỡ tag scenario chạy được ở Task 4 và chạy acceptance**

```bash
f=features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
untag() { # $1 = file .feature, $2 = tiêu đề scenario đầy đủ (sau "Scenario: " / "Scenario Outline: ")
  awk -v t="$2" '
    /^    @ignore @chua-lam-f11$/ { held = $0; next }
    held != "" && /^    @(api|web)$/ { lane = $0; next }
    held != "" { title = $0; sub(/^    Scenario( Outline)?: /, "", title); if (title != t) print held; print lane; held = ""; lane = "" }
    { print }' "$1" > "$1.tmp" && mv "$1.tmp" "$1"; }
for t in \
  "Phase đã lên lịch chờ phase hiện tại kết thúc" \
  "Phase nháp không lộ ra với học viên" \
  "Chọn phase hiện tại theo trạng thái" \
  "Chưa có phase nào được phát hành" \
  "Hôm nay theo phiên bản có hiệu lực từ hôm nay" \
  "Cuối ngày trước ngày hiệu lực vẫn theo phiên bản cũ" \
  "Phase đang tạm dừng thì hôm nay không có buổi" \
  "Phase quá ngày kết thúc dự kiến vẫn có buổi hôm nay" \
  "Không có buổi sau ngày phase kết thúc" \
  "Buổi kế tiếp theo lịch tuần" \
  "Buổi kế tiếp tính theo ngày đã dời" \
  "Phase kết thúc hôm nay thì không có buổi kế tiếp" \
  "Tài khoản coach không dùng được chức năng của học viên"; do untag "$f" "$t"; done
grep -c "@chua-lam-f11" "$f"   # 37
git diff --stat -- "$f"
```

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: PASS toàn bộ, 13 scenario F11 mới chạy (BR-f11-hom-nay-lich-dinh-duong-002, 003, 004, 005, 007, 008, 009, 010, NFR-001 coach); scenario còn `@ignore` báo Skipped. Không có lỗi "ambiguous step" hay "No matching step definition".

- [x] **Step 12: Chạy lại các test project đã chạm**

Run (từng lệnh một):
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Client|FullyQualifiedName~MyPhaseConclusions|FullyQualifiedName~Architecture"`
Expected: PASS hết.

- [x] **Step 13: Commit**

```bash
git add backend/src/Coaching.Application/Client/StudentPlanReader.cs backend/src/Coaching.Application/Client/MyPlanDtos.cs \
  backend/src/Coaching.Application/Client/MyPlanErrors.cs backend/src/Coaching.Application/Client/Queries/GetMyToday.cs \
  backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs \
  backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs backend/tests/Coaching.Application.Tests/Client/ClientFakes.cs \
  backend/tests/Coaching.Application.Tests/Client/GetMyTodayHandlerTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Client/ClientRequests.cs backend/tests/Coaching.Api.IntegrationTests/Client/MyTodayApiTests.cs \
  backend/tests/Coaching.Acceptance/Support/MyPlanApi.cs backend/tests/Coaching.Acceptance/Steps/StudentPlanSteps.cs \
  features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "$(cat <<'EOF'
feat(client): F11 T4 GET /api/client/me/today, StudentPlanReader, DTO học viên riêng, tách tag living doc

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---

### Task 5: `GET /api/client/me/phases/{phaseId}/weeks/{week}` + `SessionRescheduler.TargetsFor` (`moveTargets`)

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/SessionRescheduler.cs` (thêm `TargetsFor` trong `SessionRescheduler`)
- Create: `backend/tests/Coaching.Domain.Tests/Tracking/SessionMoveTargetsTests.cs`
- Modify: `backend/src/Coaching.Application/Client/MyPlanDtos.cs` (thêm `MyDayDto`, `MyWeekDto`)
- Create: `backend/src/Coaching.Application/Client/Queries/GetMyWeek.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs`
- Create: `backend/tests/Coaching.Application.Tests/Client/GetMyWeekHandlerTests.cs`
- Create: `backend/tests/Coaching.Api.IntegrationTests/Client/MyWeekApiTests.cs`
- Modify: `backend/tests/Coaching.Acceptance/Support/MyPlanApi.cs` (lịch tuần, ngày, ảnh chụp lần dời)
- Create: `backend/tests/Coaching.Acceptance/Steps/StudentWeekSteps.cs`
- Modify: `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` (gỡ 8 scenario)

**Interfaces:**
- Consumes: Task 3 `SessionRescheduler.Plan(StudentSchedule, IReadOnlyList<SessionMove>, IReadOnlySet<DateOnly>, CoachingStatus, DateOnly from, DateOnly to)` (ném `DomainException` khi từ chối); Task 1 `StudentSchedule.WeekOf/Week/SessionsOn/IsPausedOn/Timeline`; Task 4 `StudentPlanReader`, `StudentContext`, `StudentPhaseView`, `MyPlanViews`, `MyPhaseDto`, `MySessionDto`, `MyPlanErrors.WeekInvalid`, `MyPlanApi`, `StudentPlanSteps` (Given).
- Produces:
  ```csharp
  // Domain/Tracking/SessionRescheduler.cs (trong static class SessionRescheduler)
  public static IReadOnlyList<DateOnly> TargetsFor(StudentSchedule schedule, IReadOnlyList<SessionMove> moves, IReadOnlySet<DateOnly> loggedDays,
      CoachingStatus coaching, DateOnly from);
  // Application/Client/MyPlanDtos.cs
  public sealed record MyDayDto(DateOnly Date, bool IsToday, bool IsPaused, IReadOnlyList<MySessionDto> Sessions);
  public sealed record MyWeekDto(MyPhaseDto Phase, int Number, DateOnly Start, DateOnly End, IReadOnlyList<MyDayDto> Days);
  public sealed class GetMyWeekHandler(StudentPlanReader reader) { public Task<Result<MyWeekDto>> HandleAsync(Guid phaseId, int week, CancellationToken ct = default); }
  // Api: MyPlanController(GetMyTodayHandler today, GetMyWeekHandler weeks) — GET ~/api/client/me/phases/{phaseId:guid}/weeks/{week:int}
  // Acceptance MyPlanApi thêm:
  public static string WeekUrl(Guid phaseId, int week);
  public MyWeekDto? LastWeek { get; }
  public HttpStatusCode? LastWeekStatus { get; }
  public Task<HttpResponseMessage> TryWeekAsync(Guid phaseId, int week, string? fullName = null);
  public Task<MyWeekDto> WeekAsync(Guid phaseId, int week);
  public Task<MyDayDto> DayAsync(Guid phaseId, DateOnly day);        // đọc lại các tuần tới khi gặp ngày
  public Task ViewPlanAsync(Guid phaseId);                            // hôm nay + tuần 1
  public Task RangeAsync(Guid phaseId, DateOnly from, DateOnly to);
  public IReadOnlyList<(DateOnly From, DateOnly To)>? MovesSnapshot { get; }
  public Task<IReadOnlyList<(DateOnly From, DateOnly To)>> MovesAsync(Guid phaseId);   // đọc DB SessionMoves theo FromDate
  public Task SnapshotMovesAsync(Guid phaseId);  // Task 6: GỌI NGAY TRƯỚC mỗi lệnh dời để Then "lịch tuần của phase … giữ nguyên" so được
  ```

**Owns:** `@ADR-f11-hom-nay-lich-dinh-duong-005`

- [ ] **Step 1: Domain test `TargetsFor` (đỏ — chưa có method)**

`backend/tests/Coaching.Domain.Tests/Tracking/SessionMoveTargetsTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-005: ngày dời hợp lệ của một buổi = mọi ngày của tuần chứa buổi mà SessionRescheduler.Plan chấp nhận. Phase 1 từ thứ Hai
/// 30/11, 4 tuần: T2 Push, T3 Pull, T5 Upper, T6 Legs, T7 Lower — thứ Tư 02/12 và Chủ nhật 06/12 nghỉ.
/// </summary>
public sealed class SessionMoveTargetsTests
{
    private static readonly Guid Coach = Guid.NewGuid();

    private static readonly IReadOnlySet<DateOnly> NoLogs = new HashSet<DateOnly>();

    private static Phase Running()
    {
        var phase = PhaseFixtures.Publishable(D(11, 30), name: "Phase 1");
        phase.Publish(D(11, 30), programHasRunning: false, startToday: false, new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.FromHours(7)), Coach);
        return phase;
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-005: Push thứ Hai → các ngày trống từ hôm nay trong tuần 1
    [Fact]
    public void ADR005_Targets_are_the_free_days_of_the_same_week()
    {
        var phase = Running();
        var schedule = StudentSchedule.Of(phase, [], D(11, 30));

        Assert.Equal(new[] { D(12, 2), D(12, 6) }, SessionRescheduler.TargetsFor(schedule, [], NoLogs, CoachingStatus.Active, D(11, 30)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-018: buổi đã dời (Push 30/11 → 02/12) dời về được ngày gốc
    [Fact]
    public void ADR005_A_moved_session_can_go_back_to_its_origin()
    {
        var phase = Running();
        var move = SessionMove.Create(phase.Id, D(11, 30), D(12, 2));
        var schedule = StudentSchedule.Of(phase, [move], D(11, 30));

        Assert.Equal(new[] { D(11, 30), D(12, 6) }, SessionRescheduler.TargetsFor(schedule, [move], NoLogs, CoachingStatus.Active, D(12, 2)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-016: ngày nghỉ đã có nhật ký không là ngày dời
    [Fact]
    public void ADR005_A_logged_rest_day_is_not_a_target()
    {
        var phase = Running();
        var schedule = StudentSchedule.Of(phase, [], D(11, 30));

        Assert.Equal(new[] { D(12, 6) },
            SessionRescheduler.TargetsFor(schedule, [], new HashSet<DateOnly> { D(12, 2) }, CoachingStatus.Active, D(11, 30)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-020: học viên Đã kết thúc coaching → không có ngày nào
    [Fact]
    public void ADR005_No_targets_when_moving_is_refused()
    {
        var phase = Running();
        var schedule = StudentSchedule.Of(phase, [], D(11, 30));

        Assert.Empty(SessionRescheduler.TargetsFor(schedule, [], NoLogs, CoachingStatus.Ended, D(11, 30)));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~SessionMoveTargets"`
Expected: build FAIL — `error CS0117: 'SessionRescheduler' does not contain a definition for 'TargetsFor'`.

- [ ] **Step 2: `SessionRescheduler.TargetsFor`**

`backend/src/Coaching.Domain/Tracking/SessionRescheduler.cs` — thêm vào cuối `public static class SessionRescheduler` (sau method `Plan`; file đã `using Coaching.Domain.Common;` từ Task 3 — thiếu thì thêm):

```csharp
    /// <summary>
    /// @ADR-f11-hom-nay-lich-dinh-duong-005: các ngày của tuần chứa <paramref name="from"/> mà <see cref="Plan"/> chấp nhận dời buổi tới — lịch tuần trả sẵn để
    /// web không nhân đôi luật dời; lệnh dời vẫn kiểm lại. Ngày ngoài tuần phase (trước ngày bắt đầu, sau số tuần) → không có ngày nào.
    /// </summary>
    public static IReadOnlyList<DateOnly> TargetsFor(StudentSchedule schedule, IReadOnlyList<SessionMove> moves, IReadOnlySet<DateOnly> loggedDays,
        CoachingStatus coaching, DateOnly from)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        if (schedule.WeekOf(from) is not { } number)
            return [];
        var week = schedule.Week(number);
        var targets = new List<DateOnly>();
        for (var day = week.Start; day <= week.End; day = day.AddDays(1))
        {
            if (day == from)
                continue;
            try
            {
                Plan(schedule, moves, loggedDays, coaching, from, day);
                targets.Add(day);
            }
            catch (DomainException)
            {
                // ngày bị từ chối — không là ngày dời
            }
        }
        return targets;
    }
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~SessionMoveTargets"`
Expected: PASS 4/4.

- [ ] **Step 3: Application test `GetMyWeekHandler` (đỏ)**

`backend/tests/Coaching.Application.Tests/Client/GetMyWeekHandlerTests.cs`:

```csharp
using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Client;

/// <summary>F11 Task 5 — GET /api/client/me/phases/{id}/weeks/{n}: các ngày của tuần, buổi theo ngày, ngày dời hợp lệ (@ADR-f11-hom-nay-lich-dinh-duong-005).</summary>
public sealed class GetMyWeekHandlerTests
{
    private readonly ClientFixture _f = new();

    private static DateOnly D(int month, int day) => ClientFixture.D(month, day);

    private Task<Result<MyWeekDto>> WeekAsync(Guid phaseId, int week, DateOnly today) =>
        new GetMyWeekHandler(_f.Reader(today)).HandleAsync(phaseId, week);

    // @ADR-f11-hom-nay-lich-dinh-duong-005: tuần 1 từ 30/11 — 7 ngày, buổi Push thứ Hai đủ bài + liều, dời được sang 6 ngày còn lại của tuần
    [Fact]
    public async Task ADR005_Week_lists_days_sessions_and_move_targets()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await WeekAsync(phase.Id, 1, D(11, 30));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var week = result.Value;
        Assert.Equal(("Phase 1", 1, D(11, 30), D(12, 6), 7), (week.Phase.Name, week.Number, week.Start, week.End, week.Days.Count));
        var push = Assert.Single(week.Days[0].Sessions);
        Assert.Equal(("Push", true), (push.Name, week.Days[0].IsToday));
        var exercise = Assert.Single(push.Exercises);
        Assert.Equal(("Bench press", 3, "8-10", "1-2", "8-9", 120), (exercise.Name, exercise.Sets, exercise.Reps, exercise.Rir, exercise.Rpe, exercise.RestSeconds));
        Assert.True(push.CanMove);
        Assert.Equal(Enumerable.Range(1, 6).Select(i => D(11, 30).AddDays(i)), push.MoveTargets);
        Assert.All(week.Days.Skip(1), d => Assert.Empty(d.Sessions));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-020: học viên Đã kết thúc coaching vẫn xem lịch nhưng không có ngày dời
    [Fact]
    public async Task ADR005_Ended_coaching_has_no_move_targets()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        PlanFakes.WithCoaching(_f.Student, CoachingStatus.Ended);

        var push = Assert.Single((await WeekAsync(phase.Id, 1, D(11, 30))).Value.Days[0].Sessions);

        Assert.False(push.CanMove);
        Assert.Empty(push.MoveTargets);
    }

    // tech-design §3: tuần ngoài 1…số tuần → 400 plan.week_invalid
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public async Task ADR007_Week_outside_the_phase_is_invalid(int week)
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await WeekAsync(phase.Id, week, D(11, 30));

        Assert.Equal(("plan.week_invalid", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001 @BR-f11-hom-nay-lich-dinh-duong-002 @BR-f11-hom-nay-lich-dinh-duong-003: phase Nháp, Đã lên lịch, của học viên khác
    // → 404 phase.not_found
    [Fact]
    public async Task NFR001_Draft_scheduled_and_other_students_phases_are_not_found()
    {
        var draft = _f.Add(LifecyclePhases.Draft(_f.Program, "Phase 2", D(12, 28)));
        var scheduled = _f.Add(LifecyclePhases.Scheduled(_f.Program, "Phase 3", D(12, 28)));
        var other = PlanFakes.Student(_f.CoachId, "Hoàng Minh Đức");
        _f.Students.Students.Add(other);
        var othersPhase = _f.Add(LifecyclePhases.Running(Program.Create(_f.CoachId, other.Id), "Phase 1", D(11, 30)));

        foreach (var id in new[] { draft.Id, scheduled.Id, othersPhase.Id })
        {
            var result = await WeekAsync(id, 1, D(11, 30));
            Assert.Equal(("phase.not_found", ErrorKind.NotFound), (result.Error!.Code, result.Error.Kind));
        }
    }
}
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~GetMyWeekHandler"`
Expected: build FAIL — `error CS0246: The type or namespace name 'GetMyWeekHandler' could not be found`.

- [ ] **Step 4: DTO tuần + `GetMyWeekHandler` + DI**

`backend/src/Coaching.Application/Client/MyPlanDtos.cs` — thêm sau `MyTodayDto`:

```csharp
/// <summary>Một ngày của lịch tuần: IsPaused = ngày phase đang / đã tạm dừng (@BR-f11-hom-nay-lich-dinh-duong-007). Nhiều buổi chỉ khi coach đổi lịch sau khi dời.</summary>
public sealed record MyDayDto(DateOnly Date, bool IsToday, bool IsPaused, IReadOnlyList<MySessionDto> Sessions);

/// <summary>GET /api/client/me/phases/{phaseId}/weeks/{week} — các ngày lịch của tuần (tuần có ngày dừng dài hơn 7 ngày lịch).</summary>
public sealed record MyWeekDto(MyPhaseDto Phase, int Number, DateOnly Start, DateOnly End, IReadOnlyList<MyDayDto> Days);
```

`backend/src/Coaching.Application/Client/Queries/GetMyWeek.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// GET /api/client/me/phases/{phaseId}/weeks/{week} — lịch một tuần của phase có nội dung: mỗi ngày các buổi (nội dung theo phiên bản ngày gốc — Task 1) và
/// @ADR-f11-hom-nay-lich-dinh-duong-005 ngày dời hợp lệ tính sẵn bằng Domain. Validator: tuần trong 1…số tuần (sau khi biết phase).
/// </summary>
public sealed class GetMyWeekHandler(StudentPlanReader reader)
{
    public async Task<Result<MyWeekDto>> HandleAsync(Guid phaseId, int week, CancellationToken ct = default)
    {
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var viewed = await reader.LoadPhaseAsync(context, phaseId, ct);
        if (!viewed.IsSuccess)
            return viewed.Error!;
        var view = viewed.Value;
        var schedule = view.Schedule;
        if (week < 1 || week > schedule.Timeline.Weeks)
            return MyPlanErrors.WeekInvalid;

        var range = schedule.Week(week);
        var coaching = context.Student.CoachingStatus;
        var days = new List<MyDayDto>();
        for (var day = range.Start; day <= range.End; day = day.AddDays(1))
        {
            var sessions = schedule.SessionsOn(day).Select(session =>
            {
                // @ADR-f11-hom-nay-lich-dinh-duong-005: web không nhân đôi luật dời — chỉ hiển thị các ngày này
                var targets = SessionRescheduler.TargetsFor(schedule, view.Moves, view.LoggedDays, coaching, session.Date);
                return MyPlanViews.Session(session, targets.Count > 0, targets);
            }).ToList();
            days.Add(new MyDayDto(day, day == context.Today, schedule.IsPausedOn(day), sessions));
        }

        return new MyWeekDto(MyPlanViews.Phase(view.Phase, MyPlanViews.ContentShown(schedule), schedule), week, range.Start, range.End, days);
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — sau dòng `services.AddScoped<GetMyTodayHandler>(); …`:

```csharp
        services.AddScoped<GetMyWeekHandler>(); // @ADR-f11-hom-nay-lich-dinh-duong-005
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Client"`
Expected: PASS (7 test hôm nay + 5 test tuần).

- [ ] **Step 5: Integration test (đỏ) rồi endpoint**

`backend/tests/Coaching.Api.IntegrationTests/Client/MyWeekApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Client;

namespace Coaching.Api.IntegrationTests.Client;

[Collection(ApiCollection.Name)]
public sealed class MyWeekApiTests(ApiFactory factory)
{
    // @ADR-f11-hom-nay-lich-dinh-duong-005: tuần 1 (bắt đầu hôm nay, 1 tuần) — 7 ngày, buổi hôm nay dời được sang 6 ngày còn lại
    [Fact]
    public async Task ADR005_Week_lists_days_with_move_targets()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, studentId);

        var response = await client.GetAsync(ClientRequests.WeekUrl(phase.Id, 1));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var week = (await response.Content.ReadFromJsonAsync<MyWeekDto>(JsonSerializerOptions.Web))!;
        Assert.Equal(7, week.Days.Count);
        var session = Assert.Single(week.Days[0].Sessions);
        Assert.Equal(("Full body", true, 6), (session.Name, session.CanMove, session.MoveTargets.Count));
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: lịch phase của học viên khác → 404 phase.not_found; coach gọi → 403
    [Fact]
    public async Task NFR001_Week_of_another_student_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var (_, ownerId) = await ClientRequests.StudentAsync(factory);
        var phase = await ClientRequests.RunningTodayAsync(factory, admin, ownerId);
        var (other, _) = await ClientRequests.StudentAsync(factory);

        await PhaseRequests.AssertProblemAsync(await other.GetAsync(ClientRequests.WeekUrl(phase.Id, 1)), HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(ClientRequests.WeekUrl(phase.Id, 1))).StatusCode);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-003 tech-design §3: phase Nháp → 404; tuần ngoài số tuần → 400 plan.week_invalid
    [Fact]
    public async Task ADR005_Draft_phase_and_week_out_of_range_are_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await ClientRequests.StudentAsync(factory);
        var running = await ClientRequests.RunningTodayAsync(factory, admin, studentId);
        var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase nháp", PhaseLifecycleRequests.Today(factory).AddDays(60)));

        await PhaseRequests.AssertProblemAsync(await client.GetAsync(ClientRequests.WeekUrl(draft.Id, 1)), HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await client.GetAsync(ClientRequests.WeekUrl(running.Id, 2)), HttpStatusCode.BadRequest, "plan.week_invalid");
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyWeekApiTests"`
Expected: FAIL — `Expected: OK Actual: NotFound` (chưa có route).

`backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs` — thay toàn bộ:

```csharp
using Coaching.Api.Common;
using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// F11 — giáo án của học viên đang đăng nhập (StudentOnly; coach gọi → 403). NFR-f11-hom-nay-lich-dinh-duong-001: không nhận StudentId từ request.
/// @ADR-f11-hom-nay-lich-dinh-duong-007: DTO riêng phía học viên.
/// </summary>
public sealed class MyPlanController(GetMyTodayHandler today, GetMyWeekHandler weeks) : ClientControllerBase
{
    [HttpGet("~/api/client/me/today")]
    [ProducesResponseType<MyTodayDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Today(CancellationToken cancellationToken) =>
        (await today.HandleAsync(cancellationToken)).ToActionResult(this);

    // @ADR-f11-hom-nay-lich-dinh-duong-005: buổi kèm ngày dời hợp lệ
    [HttpGet("~/api/client/me/phases/{phaseId:guid}/weeks/{week:int}")]
    [ProducesResponseType<MyWeekDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Week(Guid phaseId, int week, CancellationToken cancellationToken) =>
        (await weeks.HandleAsync(phaseId, week, cancellationToken)).ToActionResult(this);
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Client"`
Expected: PASS (3 MyToday + 3 MyWeek).

- [ ] **Step 6: Acceptance — `MyPlanApi` (lịch tuần) + `StudentWeekSteps`**

`backend/tests/Coaching.Acceptance/Support/MyPlanApi.cs` — thêm vào lớp `MyPlanApi` (sau `TodayAsync`):

```csharp
    public static string WeekUrl(Guid phaseId, int week) => $"/api/client/me/phases/{phaseId}/weeks/{week}";

    public MyWeekDto? LastWeek { get; private set; }

    public HttpStatusCode? LastWeekStatus { get; private set; }

    /// <summary>Ảnh chụp các lần dời của phase ngay trước lệnh dời (Task 6 gọi <see cref="SnapshotMovesAsync"/>).</summary>
    public IReadOnlyList<(DateOnly From, DateOnly To)>? MovesSnapshot { get; private set; }

    public async Task<HttpResponseMessage> TryWeekAsync(Guid phaseId, int week, string? fullName = null)
    {
        var response = await GetAsync(WeekUrl(phaseId, week), fullName);
        LastWeekStatus = response.StatusCode;
        LastWeek = response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync<MyWeekDto>() : null;
        return response;
    }

    public async Task<MyWeekDto> WeekAsync(Guid phaseId, int week)
    {
        var response = await TryWeekAsync(phaseId, week);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return LastWeek!;
    }

    /// <summary>Ngày <paramref name="day"/> trong lịch học viên — đọc lần lượt tuần 1, 2… tới tuần chứa ngày đó (luôn đọc mới).</summary>
    public async Task<MyDayDto> DayAsync(Guid phaseId, DateOnly day)
    {
        for (var week = 1; ; week++)
        {
            var response = await TryWeekAsync(phaseId, week);
            Assert.True(response.StatusCode == HttpStatusCode.OK,
                $"Không tuần nào của phase chứa ngày {day:dd/MM/yyyy}: {await response.Content.ReadAsStringAsync()}");
            if (LastWeek!.Days.FirstOrDefault(d => d.Date == day) is { } found)
                return found;
        }
    }

    /// <summary>"Xem giáo án": trang hôm nay + lịch tuần 1 của phase (phase không xem được → LastWeekStatus 404).</summary>
    public async Task ViewPlanAsync(Guid phaseId)
    {
        await TodayAsync();
        await TryWeekAsync(phaseId, 1);
    }

    public async Task RangeAsync(Guid phaseId, DateOnly from, DateOnly to)
    {
        for (var day = from; day <= to; day = day.AddDays(1))
            await DayAsync(phaseId, day);
    }

    public async Task<IReadOnlyList<(DateOnly From, DateOnly To)>> MovesAsync(Guid phaseId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.SessionMoves.Where(m => m.PhaseId == phaseId).OrderBy(m => m.FromDate)
            .Select(m => new { m.FromDate, m.ToDate }).ToListAsync();
        return rows.Select(r => (r.FromDate, r.ToDate)).ToList();
    }

    public async Task SnapshotMovesAsync(Guid phaseId) => MovesSnapshot = await MovesAsync(phaseId);
```

`backend/tests/Coaching.Acceptance/Steps/StudentWeekSteps.cs`:

```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F11 Task 5 — lịch tuần và giáo án phía học viên (@ADR-f11-hom-nay-lich-dinh-duong-005). Then theo ngày ("thứ Tư "02/12/2026" có buổi …") luôn đọc lại lịch
/// của "phase đó" (PhaseApi.CurrentPhase) nên dùng được sau lệnh dời của Task 6. "Lịch tuần … giữ nguyên" so các lần dời trong DB với ảnh chụp
/// MyPlanApi.SnapshotMovesAsync lấy NGAY TRƯỚC lệnh dời (Task 6).
/// </summary>
[Binding]
public sealed class StudentWeekSteps(MyPlanApi myPlan, PhaseApi phases, StudentApi students)
{
    private const string Q = @"""([^""]*)""";
    private const string W = PhaseSessionApi.WeekdayPattern;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private Guid ThatPhase => phases.IdOf(phases.Phase);

    private async Task<MyDayDto> DayAsync(string weekday, string date)
    {
        var day = Date(date);
        Assert.Equal(PhaseSessionApi.Weekday(weekday), PhaseSession.WeekdayOf(day));
        return await myPlan.DayAsync(ThatPhase, day);
    }

    // ---------- When ----------

    [When(@"^học viên xem lịch tuần (\d+) của phase " + Q + "$")]
    public Task ViewWeek(int week, string phase) => myPlan.WeekAsync(phases.IdOf(phase), week);

    [When("^học viên xem lịch phase " + Q + " từ " + Q + " tới " + Q + "$")]
    public Task ViewRange(string phase, string from, string to) => myPlan.RangeAsync(phases.IdOf(phase), Date(from), Date(to));

    // @BR-f11-hom-nay-lich-dinh-duong-001 @BR-f11-hom-nay-lich-dinh-duong-002
    [When("^học viên xem giáo án phase " + Q + "$")]
    public Task ViewPlan(string phase) => myPlan.ViewPlanAsync(phases.IdOf(phase));

    // NFR-f11-hom-nay-lich-dinh-duong-001: học viên đã đăng nhập xem phase (theo Id) của học viên khác
    [When("^học viên " + Q + " xem giáo án phase " + Q + " của học viên " + Q + "$")]
    public Task ViewOthersPlan(string viewer, string phase, string owner)
    {
        Assert.True(students.Ids.ContainsKey(owner));
        return myPlan.TryWeekAsync(phases.IdOf(phase), 1, viewer);
    }

    // ---------- Then: giáo án ----------

    // @BR-f11-hom-nay-lich-dinh-duong-001
    [Then("^học viên thấy buổi " + Q + " có bài " + Q + "$")]
    public void SeesSessionWithExercise(string session, string exercise)
    {
        Assert.Equal(HttpStatusCode.OK, myPlan.LastWeekStatus);
        Assert.Contains(myPlan.LastWeek!.Days.SelectMany(d => d.Sessions), s => s.Name == session && s.Exercises.Any(e => e.Name == exercise));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-002: chỉ tên + ngày hẹn; lịch của phase Đã lên lịch không xem được
    [Then("^học viên chỉ biết tên " + Q + " và ngày bắt đầu " + Q + ", không thấy buổi, bài hay thực đơn$")]
    public void OnlyNameAndStart(string phase, string start)
    {
        var today = myPlan.LastToday!;
        Assert.Equal((phase, Date(start)), (today.Upcoming!.Name, today.Upcoming.StartDate));
        Assert.Null(today.Phase);
        Assert.Null(today.Session);
        Assert.Null(today.Menu);
        Assert.Equal(HttpStatusCode.NotFound, myPlan.LastWeekStatus);
    }

    // ---------- Then: theo ngày (đọc lại lịch) ----------

    [Then("^" + W + " " + Q + " có buổi " + Q + "$")]
    public async Task DayHas(string weekday, string date, string session) =>
        Assert.Contains((await DayAsync(weekday, date)).Sessions, s => s.Name == session);

    // @BR-f11-hom-nay-lich-dinh-duong-005
    [Then("^" + W + " " + Q + " có buổi " + Q + " và " + W + " " + Q + " có buổi " + Q + "$")]
    public async Task TwoDaysHave(string firstDay, string firstDate, string first, string secondDay, string secondDate, string second)
    {
        Assert.Contains((await DayAsync(firstDay, firstDate)).Sessions, s => s.Name == first);
        Assert.Contains((await DayAsync(secondDay, secondDate)).Sessions, s => s.Name == second);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-006
    [Then("^" + W + " " + Q + " có buổi " + Q + " với bài " + Q + "$")]
    public async Task DayHasWithExercise(string weekday, string date, string session, string exercise)
    {
        var found = Assert.Single((await DayAsync(weekday, date)).Sessions, s => s.Name == session);
        Assert.Contains(found.Exercises, e => e.Name == exercise);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-007
    [Then("^các ngày từ " + Q + " tới " + Q + " không có buổi$")]
    public async Task NoSessionsBetween(string from, string to)
    {
        for (var day = Date(from); day <= Date(to); day = day.AddDays(1))
            Assert.Empty((await myPlan.DayAsync(ThatPhase, day)).Sessions);
    }

    [Then("^" + W + " " + Q + " là ngày nghỉ$")]
    public async Task IsRestDay(string weekday, string date) => Assert.Empty((await DayAsync(weekday, date)).Sessions);

    // @BR-f11-hom-nay-lich-dinh-duong-017
    [Then(@"^tuần (\d+) của phase " + Q + @" vẫn có (\d+) buổi$")]
    public async Task WeekStillHas(int week, string phase, int count) =>
        Assert.Equal(count, (await myPlan.WeekAsync(phases.IdOf(phase), week)).Days.Sum(d => d.Sessions.Count));

    // @BR-f11-hom-nay-lich-dinh-duong-017
    [Then(@"^tuần (\d+) của phase " + Q + " có đúng một buổi " + Q + ", vào " + W + " " + Q + "$")]
    public async Task WeekHasExactlyOne(int week, string phase, string session, string weekday, string date)
    {
        var day = Date(date);
        Assert.Equal(PhaseSessionApi.Weekday(weekday), PhaseSession.WeekdayOf(day));
        var placed = (await myPlan.WeekAsync(phases.IdOf(phase), week)).Days
            .SelectMany(d => d.Sessions.Select(s => (d.Date, s.Name))).Where(p => p.Name == session).ToList();
        Assert.Equal((day, session), Assert.Single(placed));
    }

    // lệnh dời bị từ chối thì các lần dời của phase y như ngay trước lệnh (ảnh chụp do When của Task 6 lấy)
    [Then("^lịch tuần của phase " + Q + " giữ nguyên$")]
    public async Task ScheduleUnchanged(string phase) =>
        Assert.Equal(myPlan.MovesSnapshot ?? throw new InvalidOperationException("When dời buổi phải gọi MyPlanApi.SnapshotMovesAsync trước lệnh."),
            await myPlan.MovesAsync(phases.IdOf(phase)));
}
```

- [ ] **Step 7: Gỡ tag scenario chạy được ở Task 5 và chạy acceptance**

```bash
f=features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
untag() { # $1 = file .feature, $2 = tiêu đề scenario đầy đủ (sau "Scenario: " / "Scenario Outline: ")
  awk -v t="$2" '
    /^    @ignore @chua-lam-f11$/ { held = $0; next }
    held != "" && /^    @(api|web)$/ { lane = $0; next }
    held != "" { title = $0; sub(/^    Scenario( Outline)?: /, "", title); if (title != t) print held; print lane; held = ""; lane = "" }
    { print }' "$1" > "$1.tmp" && mv "$1.tmp" "$1"; }
for t in \
  "Học viên xem được giáo án của phase đã phát hành" \
  "Phase đã lên lịch chỉ cho biết ngày bắt đầu" \
  "Lịch tuần đổi theo bản chờ từ ngày hiệu lực" \
  "Bản đã huỷ không làm đổi lịch" \
  "Buổi dời sang ngày của phiên bản khác giữ bài của ngày gốc" \
  "Những ngày đã dừng không có buổi trong lịch" \
  "Học viên không xem được giáo án của học viên khác" \
  "Giáo án học viên nhận không có ghi chú nội bộ"; do untag "$f" "$t"; done
grep -c "@chua-lam-f11" "$f"   # 29
```

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: PASS toàn bộ; thêm 8 scenario F11 (BR-f11-hom-nay-lich-dinh-duong-001 ×3 dòng, 002, 005 ×2, 006, 007, NFR-001 xem, NFR-002). Không "ambiguous step".

- [ ] **Step 8: Chạy lại test project đã chạm + truy vết**

Run (từng lệnh một):
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~Tracking"`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Client"`
- `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f11-hom-nay-lich-dinh-duong`
Expected: PASS; trace-coverage liệt kê `@ADR-f11-hom-nay-lich-dinh-duong-005` và `@ADR-f11-hom-nay-lich-dinh-duong-007` có ở code + test.

- [ ] **Step 9: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/SessionRescheduler.cs backend/tests/Coaching.Domain.Tests/Tracking/SessionMoveTargetsTests.cs \
  backend/src/Coaching.Application/Client/MyPlanDtos.cs backend/src/Coaching.Application/Client/Queries/GetMyWeek.cs \
  backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs \
  backend/tests/Coaching.Application.Tests/Client/GetMyWeekHandlerTests.cs backend/tests/Coaching.Api.IntegrationTests/Client/MyWeekApiTests.cs \
  backend/tests/Coaching.Acceptance/Support/MyPlanApi.cs backend/tests/Coaching.Acceptance/Steps/StudentWeekSteps.cs \
  features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "$(cat <<'EOF'
feat(client): F11 T5 GET lịch tuần của học viên kèm ngày dời hợp lệ (SessionRescheduler.TargetsFor)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
EOF
)"
```

---
### Task 6: Dời buổi — `ISessionMoveRepository`, `POST /api/client/me/phases/{phaseId}/session-moves` (transaction + khoá chương trình), coach thấy buổi ở ngày mới

**Files:**
- Create: `backend/src/Coaching.Domain/Tracking/ISessionMoveRepository.cs`
- Create: `backend/src/Coaching.Infrastructure/Tracking/SessionMoveRepository.cs`
- Modify: `backend/src/Coaching.Infrastructure/DependencyInjection.cs` (đăng ký repository)
- Create: `backend/src/Coaching.Application/Client/Commands/MoveMySession.cs`
- Modify: `backend/src/Coaching.Application/Client/MyPlanErrors.cs` (`MoveDatesRequired`, `Move(DomainException)`)
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs` (đăng ký handler)
- Modify: `backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs` (tham số + action POST)
- Test (C): `backend/tests/Coaching.Application.Tests/Client/MoveMySessionHandlerTests.cs`
- Test (C): `backend/tests/Coaching.Api.IntegrationTests/Client/SessionMoveRequests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Client/SessionMoveApiTests.cs`
- Test (C): `backend/tests/Coaching.Acceptance/Steps/SessionMoveSteps.cs`
- Modify: `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` (gỡ tag 21 scenario)

**Interfaces:**
- Consumes:
  - Task 1: `StudentSchedule.Of(Phase, IEnumerable<SessionMove>, DateOnly)`.
  - Task 3: `SessionRescheduler.Plan(StudentSchedule, IReadOnlyList<SessionMove>, IReadOnlySet<DateOnly>, CoachingStatus, DateOnly from, DateOnly to) : SessionMoveChange`; `SessionMoveChange.Create(Guid PhaseId, DateOnly Origin, DateOnly To)` / `.Retarget(SessionMove Move, DateOnly To)` / `.Cancel(SessionMove Move)`; `SessionMoveCodes.*`; `SessionMove.Create(Guid, DateOnly, DateOnly)`, `SessionMove.Retarget(DateOnly)`.
  - Task 4 (public): `StudentPlanReader.LoadAsync(CancellationToken) : Task<Result<StudentContext>>`, `LoadPhaseAsync(StudentContext, Guid, CancellationToken) : Task<Result<StudentPhaseView>>`; `StudentContext(Student, Phases, Current, Upcoming, Today)`; `StudentPhaseView(Phase, Schedule, Moves, LoggedDays)`; `MyPlanErrors` (static class có `WeekInvalid`); `MyTodayDto.Phase.Id`; `MyPlanController` (primary constructor); Application.Tests `ClientFixture` (`Phases`, `UnitOfWork`, `Reader(DateOnly today)`, `D(int, int)`); acceptance `MyPlanApi` — `string Me` (họ tên "học viên đó"), `DateOnly Today`, `GetAsync(string url, string? fullName = null)`, `SendAsync(HttpMethod, string url, object? body, string? fullName = null)` (đăng nhập lại mỗi lần, ghi `ctx.LastResponse`), `TodayAsync()`, `CreateVersionAsync(Guid, DateOnly, Func<PhaseContent, PhaseContent>, string)`; binding Task 4 có sẵn (KHÔNG bind lại): `phase đó coi như không tồn tại với học viên "…"` (đọc `ctx.LastResponse`), `buổi "…" thứ X "…" đã được dời sang …`, Given nhật ký, `học viên đó có trạng thái coaching …`, `coach bị từ chối`.
  - Task 5: `MyPlanApi.TryWeekAsync(Guid, int, string? fullName = null)`, `WeekAsync(Guid, int)`, `DayAsync(Guid, DateOnly) : Task<MyDayDto>`, `MovesSnapshot`, `SnapshotMovesAsync(Guid phaseId)` (ảnh chụp SessionMoves trong DB — GỌI NGAY TRƯỚC mỗi lệnh dời; Then `lịch tuần của phase "…" giữ nguyên` của Task 5 so với ảnh chụp này); `MyWeekDto`/`MyDayDto`/`MySessionDto` (`Days[].Date`, `Sessions[].Name`).
  - Có sẵn: `IPhaseRepository.LockProgramAsync/GetAsync` (`GetAsync` dựng lại đồ thị từ DB — `Forget(id)`), `IUnitOfWork.ExecuteInTransactionAsync`, `UniqueConstraintException`, `PhaseErrors.NotFound`, `ProgressApi.Url(Guid, Guid)`, `StudentApi.LoginCoachAsync/AdminToken/Ids/ErrorCodeAsync/MoveClockToAsync`, `TrackingSeeder.Vn(DateOnly, int)`, `PhaseApi.ListAsync(string)`, `StepText.ParseDate`.
- Produces:
  ```csharp
  // Domain/Tracking/ISessionMoveRepository.cs
  public interface ISessionMoveRepository
  {
      Task<IReadOnlyList<SessionMove>> ListForUpdateAsync(Guid phaseId, CancellationToken ct = default);
      void Add(SessionMove move);
      void Remove(SessionMove move);
      Task<int> RemoveFromAsync(Guid phaseId, DateOnly day, CancellationToken ct = default);
  }
  // Application/Client/Commands/MoveMySession.cs
  public sealed record MoveSessionCommand(DateOnly? From, DateOnly? To);
  public sealed class MoveMySessionHandler(StudentPlanReader reader, IPhaseRepository phases, ISessionMoveRepository moves, IUnitOfWork unitOfWork,
      ILogger<MoveMySessionHandler> logger)
  { public Task<Result> HandleAsync(Guid phaseId, MoveSessionCommand command, CancellationToken ct = default); }
  // Application/Client/MyPlanErrors.cs (thêm)
  public static readonly Error MoveDatesRequired;          // 400 session_move.dates_required
  public static Error Move(DomainException e);              // mã SessionMoveCodes → ErrorKind
  ```
  Acceptance `SessionMoveSteps(AcceptanceContext ctx, MyPlanApi myPlan, PhaseApi phases, StudentApi students)` — `public Guid? LastPhaseId`, `public string? LastStudent` (Task 7 dùng).


**Owns:** `@BR-f11-hom-nay-lich-dinh-duong-019` | `@ADR-f11-hom-nay-lich-dinh-duong-004`

- [ ] **Step 1: Application test (đỏ — chưa có lệnh)**

`backend/tests/Coaching.Application.Tests/Client/MoveMySessionHandlerTests.cs`:

```csharp
using Coaching.Application.Client;
using Coaching.Application.Client.Commands;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using Microsoft.Extensions.Logging.Abstractions;

namespace Coaching.Application.Tests.Client;

public sealed class MoveMySessionHandlerTests
{
    private readonly ClientFixture _f = new();
    private readonly FakeSessionMoveRepository _moves = new();

    private MoveMySessionHandler Handler() =>
        new(_f.Reader(ClientFixture.D(11, 30)), _f.Phases, _moves, _f.UnitOfWork, NullLogger<MoveMySessionHandler>.Instance);

    // CLAUDE.md "mỗi use case gồm 1 handler + 1 validator": thiếu ngày gốc hoặc ngày mới → 400 session_move.dates_required, không khoá, không lưu
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ADR004_Missing_dates_are_rejected_before_any_lock(bool hasFrom, bool hasTo)
    {
        var command = new MoveSessionCommand(hasFrom ? new DateOnly(2026, 11, 30) : null, hasTo ? new DateOnly(2026, 12, 2) : null);

        var result = await Handler().HandleAsync(Guid.NewGuid(), command);

        Assert.Equal(("session_move.dates_required", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal((0, 0, 0), (_f.Phases.LockCalls, _f.UnitOfWork.Transactions, _f.UnitOfWork.SaveCount));
        Assert.Empty(_moves.Added);
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-004: mã lỗi dời (tech-design §3) → loại lỗi ProblemDetails
    [Theory]
    [InlineData(SessionMoveCodes.CoachingEnded, ErrorKind.Conflict)]
    [InlineData(SessionMoveCodes.PhaseNotRunning, ErrorKind.Conflict)]
    [InlineData(SessionMoveCodes.NoSession, ErrorKind.NotFound)]
    [InlineData(SessionMoveCodes.Logged, ErrorKind.Conflict)]
    [InlineData(SessionMoveCodes.PastDay, ErrorKind.Validation)]
    [InlineData(SessionMoveCodes.AfterEnd, ErrorKind.Validation)]
    [InlineData(SessionMoveCodes.OtherWeek, ErrorKind.Validation)]
    [InlineData(SessionMoveCodes.DayTaken, ErrorKind.Conflict)]
    [InlineData(SessionMoveCodes.DayLogged, ErrorKind.Conflict)]
    [InlineData(SessionMoveCodes.SameDay, ErrorKind.Validation)]
    public void ADR004_Move_codes_map_to_problem_kinds(string code, ErrorKind kind)
    {
        var error = MyPlanErrors.Move(new DomainException(code, "câu báo"));

        Assert.Equal((code, "câu báo", kind), (error.Code, error.Message, error.Kind));
    }

}
```

`backend/tests/Coaching.Application.Tests/Plans/SessionMoveFakes.cs` (Task 7 dùng lại):

```csharp
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Plans;

/// <summary>@ADR-f11-hom-nay-lich-dinh-duong-004 @ADR-f11-hom-nay-lich-dinh-duong-006: lần dời giả — ghi lại Add/Remove/RemoveFromAsync.</summary>
internal sealed class FakeSessionMoveRepository : ISessionMoveRepository
{
    public List<SessionMove> Moves { get; } = [];

    public List<SessionMove> Added { get; } = [];

    public List<SessionMove> Removed { get; } = [];

    public List<(Guid PhaseId, DateOnly Day)> RemovedFrom { get; } = [];

    public Task<IReadOnlyList<SessionMove>> ListForUpdateAsync(Guid phaseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SessionMove>>(Moves.Where(m => m.PhaseId == phaseId).OrderBy(m => m.FromDate).ToList());

    public void Add(SessionMove move)
    {
        Added.Add(move);
        Moves.Add(move);
    }

    public void Remove(SessionMove move)
    {
        Removed.Add(move);
        Moves.Remove(move);
    }

    public Task<int> RemoveFromAsync(Guid phaseId, DateOnly day, CancellationToken ct = default)
    {
        RemovedFrom.Add((phaseId, day));
        return Task.FromResult(Moves.RemoveAll(m => m.PhaseId == phaseId && (m.FromDate >= day || m.ToDate >= day)));
    }
}
```

- [ ] **Step 2: Chạy — đỏ vì chưa có kiểu**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~MoveMySessionHandlerTests"`
Expected: build FAIL — `CS0246` `ISessionMoveRepository`, `MoveMySessionHandler`, `MoveSessionCommand` không tồn tại; `MyPlanErrors` không có `Move`.

- [ ] **Step 3: Domain + Infrastructure repository**

`backend/src/Coaching.Domain/Tracking/ISessionMoveRepository.cs`:

```csharp
namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-004: ghi lần dời buổi (bảng SessionMoves). Đọc chỉ-đọc cho tiến độ / lịch vẫn qua ITrackingRepository. Không kiểm
/// quyền — lệnh gọi đã kiểm phase thuộc học viên / coach và đã khoá chương trình.
/// </summary>
public interface ISessionMoveRepository
{
    /// <summary>Mọi lần dời của phase, được theo dõi để sửa ngày mới hoặc xoá; theo ngày gốc.</summary>
    Task<IReadOnlyList<SessionMove>> ListForUpdateAsync(Guid phaseId, CancellationToken ct = default);

    void Add(SessionMove move);

    void Remove(SessionMove move);

    /// <summary>
    /// @ADR-f11-hom-nay-lich-dinh-duong-006: xoá ngay (trong transaction đang mở) các lần dời có ngày gốc hoặc ngày mới từ <paramref name="day"/> trở
    /// đi; trả số dòng đã xoá.
    /// </summary>
    Task<int> RemoveFromAsync(Guid phaseId, DateOnly day, CancellationToken ct = default);
}
```

`backend/src/Coaching.Infrastructure/Tracking/SessionMoveRepository.cs`:

```csharp
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f11-hom-nay-lich-dinh-duong-004: ghi SessionMoves (UX_SessionMoves_PhaseId_FromDate — một dòng mỗi ngày gốc).</summary>
internal sealed class SessionMoveRepository(AppDbContext db) : ISessionMoveRepository
{
    public async Task<IReadOnlyList<SessionMove>> ListForUpdateAsync(Guid phaseId, CancellationToken ct = default) =>
        await db.SessionMoves
            .Where(m => m.PhaseId == phaseId)
            .OrderBy(m => m.FromDate)
            .ToListAsync(ct);

    public void Add(SessionMove move) => db.SessionMoves.Add(move);

    public void Remove(SessionMove move) => db.SessionMoves.Remove(move);

    // @ADR-f11-hom-nay-lich-dinh-duong-006: ExecuteDelete chạy trong transaction hiện tại của DbContext (lệnh tạm dừng bị từ chối → rollback)
    public Task<int> RemoveFromAsync(Guid phaseId, DateOnly day, CancellationToken ct = default) =>
        db.SessionMoves
            .Where(m => m.PhaseId == phaseId && (m.FromDate >= day || m.ToDate >= day))
            .ExecuteDeleteAsync(ct);
}
```

`backend/src/Coaching.Infrastructure/DependencyInjection.cs` — thêm ngay sau dòng `services.AddScoped<ITrackingRepository, TrackingRepository>(); // @ADR-f08-dashboard-tien-do-001`:

```csharp
        services.AddScoped<ISessionMoveRepository, SessionMoveRepository>(); // @ADR-f11-hom-nay-lich-dinh-duong-004
```

(`using Coaching.Domain.Tracking;` đã có nếu file đã dùng `ITrackingRepository` từ `Coaching.Application.Tracking` — nếu chưa, thêm `using Coaching.Domain.Tracking;` ở đầu file.)

- [ ] **Step 4: Mã lỗi và lệnh dời**

`backend/src/Coaching.Application/Client/MyPlanErrors.cs` — thêm vào `MyPlanErrors` (giữ `WeekInvalid` của Task 4; thêm `using Coaching.Domain.Common;` và `using Coaching.Domain.Tracking;` nếu chưa có):

```csharp
    /// <summary>Validator lệnh dời: thiếu ngày của buổi hoặc ngày muốn dời sang → 400.</summary>
    public static readonly Error MoveDatesRequired =
        new("session_move.dates_required", "Chọn ngày của buổi và ngày muốn dời sang.", ErrorKind.Validation);

    // @ADR-f11-hom-nay-lich-dinh-duong-004: tech-design §3 — mã lỗi dời → 400 / 404 / 409
    private static readonly IReadOnlyDictionary<string, ErrorKind> MoveKinds = new Dictionary<string, ErrorKind>
    {
        [SessionMoveCodes.CoachingEnded] = ErrorKind.Conflict,
        [SessionMoveCodes.PhaseNotRunning] = ErrorKind.Conflict,
        [SessionMoveCodes.NoSession] = ErrorKind.NotFound,
        [SessionMoveCodes.Logged] = ErrorKind.Conflict,
        [SessionMoveCodes.PastDay] = ErrorKind.Validation,
        [SessionMoveCodes.AfterEnd] = ErrorKind.Validation,
        [SessionMoveCodes.OtherWeek] = ErrorKind.Validation,
        [SessionMoveCodes.DayTaken] = ErrorKind.Conflict,
        [SessionMoveCodes.DayLogged] = ErrorKind.Conflict,
        [SessionMoveCodes.SameDay] = ErrorKind.Validation,
    };

    /// <summary>Lỗi dời từ Domain (SessionRescheduler / SessionMove) → Error giữ mã và câu báo của Domain.</summary>
    public static Error Move(DomainException e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return new Error(e.Code, e.Message, MoveKinds.TryGetValue(e.Code, out var kind) ? kind : ErrorKind.Validation);
    }

    /// <summary>NFR-f11-hom-nay-lich-dinh-duong-003: lưới an toàn khi UX_SessionMoves_PhaseId_FromDate vẫn bắn (đã khoá nên không xảy ra).</summary>
    public static readonly Error MoveConflict =
        new(SessionMoveCodes.DayTaken, "Ngày đó đã có buổi tập.", ErrorKind.Conflict);
```

`backend/src/Coaching.Application/Client/Commands/MoveMySession.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Microsoft.Extensions.Logging;

namespace Coaching.Application.Client.Commands;

/// <summary>Thân POST /api/client/me/phases/{phaseId}/session-moves: ngày hiện tại của buổi (đã dời thì là ngày mới) và ngày muốn dời sang.</summary>
public sealed record MoveSessionCommand(DateOnly? From, DateOnly? To);

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-004 NFR-f11-hom-nay-lich-dinh-duong-003: học viên dời buổi của chính mình — kiểm và ghi trong MỘT transaction,
/// khoá chương trình (UPDLOCK) TRƯỚC khi nạp phase / lần dời nên hai lần dời đồng thời, hoặc dời song song với coach tạm dừng / kết thúc phase,
/// chạy tuần tự. Mọi quy tắc dời ở Domain (SessionRescheduler — @ADR-f11-hom-nay-lich-dinh-duong-003).
/// </summary>
public sealed class MoveMySessionHandler(
    StudentPlanReader reader,
    IPhaseRepository phases,
    ISessionMoveRepository moves,
    IUnitOfWork unitOfWork,
    ILogger<MoveMySessionHandler> logger)
{
    public async Task<Result> HandleAsync(Guid phaseId, MoveSessionCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        // validator: đủ hai ngày
        if (command.From is not { } from || command.To is not { } to)
            return Result.Failure(MyPlanErrors.MoveDatesRequired);

        // NFR-f11-hom-nay-lich-dinh-duong-001: học viên theo token; phase không thuộc học viên / Nháp / Đã lên lịch → 404 phase.not_found.
        // Đọc ngoài transaction: LoadPhaseAsync có thể tự chuyển phase tới hạn (PhaseActivation mở transaction riêng).
        var context = await reader.LoadAsync(ct);
        if (!context.IsSuccess)
            return Result.Failure(context.Error!);
        var view = await reader.LoadPhaseAsync(context.Value, phaseId, ct);
        if (!view.IsSuccess)
            return Result.Failure(view.Error!);
        var student = context.Value.Student;
        var today = context.Value.Today;
        var programId = view.Value.Phase.ProgramId;

        Result<SessionMoveChange> moved;
        try
        {
            moved = await unitOfWork.ExecuteInTransactionAsync<SessionMoveChange>(async token =>
            {
                // @ADR-f11-hom-nay-lich-dinh-duong-004: khoá rồi mới nạp — thấy lần dời / trạng thái phase mới nhất
                await phases.LockProgramAsync(programId, token);
                if (await phases.GetAsync(phaseId, student.CoachId, token) is not { } phase || phase.StudentId != student.Id)
                    return PhaseErrors.NotFound;
                var current = await moves.ListForUpdateAsync(phaseId, token);
                SessionMoveChange change;
                try
                {
                    change = SessionRescheduler.Plan(StudentSchedule.Of(phase, current, today), current, view.Value.LoggedDays,
                        student.CoachingStatus, from, to);
                    Apply(change);
                }
                catch (DomainException e)
                {
                    return MyPlanErrors.Move(e);
                }
                await unitOfWork.SaveChangesAsync(token);
                return change;
            }, ct);
        }
        catch (UniqueConstraintException)
        {
            return Result.Failure(MyPlanErrors.MoveConflict); // NFR-f11-hom-nay-lich-dinh-duong-003
        }

        if (!moved.IsSuccess)
            return Result.Failure(moved.Error!);
        // tech-design §8: log Information (phaseId, ngày, loại thay đổi) — không log tên học viên
        logger.LogInformation("Dời buổi phase {PhaseId}: {From} → {To} ({Change})", phaseId, from, to, moved.Value.GetType().Name);
        return Result.Success();
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-003: dời lần đầu thêm dòng; dời tiếp sửa ngày mới của dòng sẵn có; dời về ngày gốc xoá dòng
    private void Apply(SessionMoveChange change)
    {
        switch (change)
        {
            case SessionMoveChange.Create create:
                moves.Add(SessionMove.Create(create.PhaseId, create.Origin, create.To));
                break;
            case SessionMoveChange.Retarget retarget:
                retarget.Move.Retarget(retarget.To);
                break;
            case SessionMoveChange.Cancel cancel:
                moves.Remove(cancel.Move);
                break;
            default:
                throw new InvalidOperationException($"Thay đổi dời buổi không hỗ trợ: {change.GetType().Name}.");
        }
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm cạnh các handler `Client` của Task 4/5 (thêm `using Coaching.Application.Client.Commands;`):

```csharp
        services.AddScoped<MoveMySessionHandler>(); // @ADR-f11-hom-nay-lich-dinh-duong-004
```

- [ ] **Step 5: Chạy test Application — xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~MoveMySessionHandlerTests"`
Expected: PASS (12 test: 2 validator + 10 mã lỗi).

- [ ] **Step 6: Endpoint**

`backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs` — thêm `MoveMySessionHandler move` làm tham số CUỐI của primary constructor (giữ nguyên các tham số Task 4/5), thêm `using Coaching.Application.Client.Commands;` và action:

```csharp
    /// <summary>
    /// @ADR-f11-hom-nay-lich-dinh-duong-004 @BR-f11-hom-nay-lich-dinh-duong-019: học viên dời buổi của chính mình, có hiệu lực ngay (không cần coach duyệt).
    /// 204; lỗi → ProblemDetails (mã session_move.* — tech-design §3); phase không thuộc học viên → 404 phase.not_found.
    /// </summary>
    [HttpPost("~/api/client/me/phases/{phaseId:guid}/session-moves")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MoveSession(Guid phaseId, [FromBody] MoveSessionCommand command, CancellationToken cancellationToken)
    {
        var result = await move.HandleAsync(phaseId, command, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(this);
    }
```

- [ ] **Step 7: Integration test (đỏ trước khi build — chạy sau bước 6 để xác nhận xanh)**

`backend/tests/Coaching.Api.IntegrationTests/Client/SessionMoveRequests.cs`:

```csharp
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Auth;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F11: học viên đăng nhập + phase Đang chạy của chính học viên đó, gọi lệnh dời (Task 6) và đọc bảng SessionMoves.</summary>
internal static class SessionMoveRequests
{
    public static string Url(Guid phaseId) => $"/api/client/me/phases/{phaseId}/session-moves";

    /// <summary>Học viên Đã kích hoạt (coach admin) đăng nhập web học viên; trả client mang token học viên và Id hồ sơ Student.</summary>
    public static async Task<(HttpClient Client, Guid StudentId)> StudentAsync(ApiFactory factory)
    {
        var (email, password) = await factory.CreateStudentAsync();
        Guid studentId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var mail = Email.Create(email);
            studentId = await db.Students.Where(s => s.Email == mail).Select(s => s.Id).SingleAsync();
        }
        var tokens = await factory.LoginAsync(email, password, ClientApp.Client);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return (client, studentId);
    }

    /// <summary>
    /// Phase "Phase 1" Đang chạy từ <paramref name="start"/> (4 tuần, không phiên bản): "Push" vào thứ của <paramref name="start"/>, "Pull" vào thứ của
    /// ngày hôm sau, còn lại nghỉ — mỗi buổi 1 bài mới trong thư viện. Trạng thái đặt thẳng DB.
    /// </summary>
    public static async Task<PhaseDetailDto> RunningAsync(ApiFactory factory, HttpClient admin, Guid studentId, DateOnly start)
    {
        var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase 1", start, 4, 2));
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Chest press"));
        await SessionExerciseRequests.SaveOkAsync(admin, draft,
        [
            new SessionDraft(null, "Push", null, null, null, null, PhaseSession.WeekdayOf(start), [SessionExerciseRequests.Row(exercise.Id)]),
            new SessionDraft(null, "Pull", null, null, null, null, PhaseSession.WeekdayOf(start.AddDays(1)), [SessionExerciseRequests.Row(exercise.Id)]),
        ]);
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");
        return await PhaseRequests.GetAsync(admin, draft.Id);
    }

    public static Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid phaseId, DateOnly from, DateOnly to) =>
        client.PostAsJsonAsync(Url(phaseId), new { from, to });

    /// <summary>Các lần dời đang lưu của phase (ngày gốc, ngày mới), theo ngày gốc.</summary>
    public static async Task<List<(DateOnly From, DateOnly To)>> MovesAsync(ApiFactory factory, Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.SessionMoves.AsNoTracking().Where(m => m.PhaseId == phaseId).OrderBy(m => m.FromDate)
            .Select(m => new { m.FromDate, m.ToDate }).ToListAsync();
        return rows.Select(r => (r.FromDate, r.ToDate)).ToList();
    }

    /// <summary>Ghi thẳng một lần dời (tiền đề có lần dời đã qua).</summary>
    public static async Task SeedMoveAsync(ApiFactory factory, Guid phaseId, DateOnly from, DateOnly to)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.SessionMoves.Add(SessionMove.Create(phaseId, from, to));
        await db.SaveChangesAsync();
    }

    /// <summary>Nhật ký Hoàn thành ngày <paramref name="date"/> (F12 chưa có lệnh ghi — dựng thẳng DB).</summary>
    public static async Task LogAsync(ApiFactory factory, Guid studentId, Guid phaseId, DateOnly date)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.SessionLogs.Add(SessionLog.Record(studentId, phaseId, date, "Push", SessionLogStatus.Completed, [], DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Client/SessionMoveApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Plans;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F11 Task 6: POST /api/client/me/phases/{phaseId}/session-moves — ghi đúng một dòng mỗi ngày gốc, khoá chương trình, cô lập học viên.</summary>
[Collection(ApiCollection.Name)]
public sealed class SessionMoveApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private async Task<(HttpClient Student, Guid StudentId, PhaseDetailDto Phase)> RunningFromTodayAsync()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await SessionMoveRequests.StudentAsync(factory);
        var phase = await SessionMoveRequests.RunningAsync(factory, admin, studentId, Today);
        return (student, studentId, phase);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-017 @ADR-f11-hom-nay-lich-dinh-duong-003: dời Push sang ngày nghỉ → 204, một dòng; dời tiếp → vẫn một dòng
    // (ngày gốc giữ nguyên, ngày mới đổi)
    [Fact]
    public async Task ADR003_A_second_move_retargets_the_same_row()
    {
        var (student, _, phase) = await RunningFromTodayAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await SessionMoveRequests.MoveAsync(student, phase.Id, Today, Today.AddDays(2))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SessionMoveRequests.MoveAsync(student, phase.Id, Today.AddDays(2), Today.AddDays(3))).StatusCode);

        Assert.Equal([(Today, Today.AddDays(3))], await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-018: dời về đúng ngày gốc → xoá dòng, lịch như ban đầu
    [Fact]
    public async Task BR018_Moving_back_to_the_original_day_deletes_the_row()
    {
        var (student, _, phase) = await RunningFromTodayAsync();
        await SessionMoveRequests.MoveAsync(student, phase.Id, Today, Today.AddDays(2));

        var response = await SessionMoveRequests.MoveAsync(student, phase.Id, Today.AddDays(2), Today);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }

    // NFR-f11-hom-nay-lich-dinh-duong-003 @ADR-f11-hom-nay-lich-dinh-duong-004: hai lần dời đồng thời vào cùng ngày nghỉ → một 204, một 409
    // session_move.day_taken; chỉ một dòng được lưu
    [Fact]
    public async Task NFR003_Concurrent_moves_into_the_same_rest_day_save_only_one()
    {
        var (student, _, phase) = await RunningFromTodayAsync();
        var target = Today.AddDays(2);

        var responses = await Task.WhenAll(
            SessionMoveRequests.MoveAsync(student, phase.Id, Today, target),
            SessionMoveRequests.MoveAsync(student, phase.Id, Today.AddDays(1), target));

        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).OrderBy(s => (int)s));
        var rejected = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "session_move.day_taken");
        var row = Assert.Single(await SessionMoveRequests.MovesAsync(factory, phase.Id));
        Assert.Equal(target, row.To);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: học viên khác → 404 phase.not_found (phase coi như không tồn tại), không có dòng nào; coach gọi → 403
    [Fact]
    public async Task NFR001_Other_students_and_coaches_cannot_move()
    {
        var (_, _, phase) = await RunningFromTodayAsync();
        var (other, _) = await SessionMoveRequests.StudentAsync(factory);
        var admin = await factory.AdminClientAsync();

        await PhaseRequests.AssertProblemAsync(await SessionMoveRequests.MoveAsync(other, phase.Id, Today, Today.AddDays(2)),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await SessionMoveRequests.MoveAsync(admin, phase.Id, Today, Today.AddDays(2))).StatusCode);
        Assert.Empty(await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-012: buổi đã có nhật ký → 409 session_move.logged
    [Fact]
    public async Task BR012_A_logged_session_cannot_move()
    {
        var (student, studentId, phase) = await RunningFromTodayAsync();
        await SessionMoveRequests.LogAsync(factory, studentId, phase.Id, Today);

        await PhaseRequests.AssertProblemAsync(await SessionMoveRequests.MoveAsync(student, phase.Id, Today, Today.AddDays(2)),
            HttpStatusCode.Conflict, "session_move.logged");
        Assert.Empty(await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-020: học viên Đã kết thúc coaching → 409 session_move.coaching_ended
    [Fact]
    public async Task BR020_A_student_who_ended_coaching_cannot_move()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId, phase) = await RunningFromTodayAsync();
        await PhaseRequests.ChangeCoachingStatusAsync(admin, studentId, "Ended");

        await PhaseRequests.AssertProblemAsync(await SessionMoveRequests.MoveAsync(student, phase.Id, Today, Today.AddDays(2)),
            HttpStatusCode.Conflict, "session_move.coaching_ended");
    }

    // validator: thiếu ngày → 400 session_move.dates_required
    [Fact]
    public async Task ADR004_Missing_dates_are_a_bad_request()
    {
        var (student, _, phase) = await RunningFromTodayAsync();

        var response = await student.PostAsJsonAsync(SessionMoveRequests.Url(phase.Id), new { from = Today });

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "session_move.dates_required");
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~SessionMoveApiTests"`
Expected: PASS (7 test). Nếu `BR020_…` đỏ vì `ChangeCoachingStatusAsync` cần lý do/version khác — đọc `PhaseRequests.ChangeCoachingStatusAsync` (đã dùng ở F10) và gọi đúng như các test F10.

- [ ] **Step 8: Acceptance — `SessionMoveSteps`**

Trước khi bind: `grep -rn "dời buổi\|việc dời\|coach thấy buổi\|vẫn xem được giáo án" backend/tests/Coaching.Acceptance/Steps` — không câu nào đã có binding (trừ binding Task 4/5 nêu ở Interfaces).

`backend/tests/Coaching.Acceptance/Steps/SessionMoveSteps.cs`:

```csharp
using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F11 Task 6 — học viên dời buổi (BR-f11-hom-nay-lich-dinh-duong-011…020, NFR-f11-hom-nay-lich-dinh-duong-001, NFR-f11-hom-nay-lich-dinh-duong-003).
/// Task 7 thêm Then sau khi coach tạm dừng phase (BR-f11-hom-nay-lich-dinh-duong-021). Phase của When = phase hiện tại của học viên
/// (GET /api/client/me/today → phase.id), trừ câu "của học viên …".
/// </summary>
[Binding]
public sealed class SessionMoveSteps(AcceptanceContext ctx, MyPlanApi myPlan, PhaseApi phases, StudentApi students)
{
    private const string Q = @"""([^""]*)""";
    private const string W = "(thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật)";

    private static readonly IReadOnlyDictionary<string, (HttpStatusCode Status, string Code)> Reasons =
        new Dictionary<string, (HttpStatusCode, string)>
        {
            ["phase không đang chạy"] = (HttpStatusCode.Conflict, "session_move.phase_not_running"),
            ["buổi đã có nhật ký"] = (HttpStatusCode.Conflict, "session_move.logged"),
            ["ngày mới khác tuần, cần liên hệ coach"] = (HttpStatusCode.BadRequest, "session_move.other_week"),
            ["ngày mới đã qua"] = (HttpStatusCode.BadRequest, "session_move.past_day"),
            ["ngày mới sau ngày kết thúc dự kiến của phase"] = (HttpStatusCode.BadRequest, "session_move.after_end"),
            ["ngày đó đã có buổi"] = (HttpStatusCode.Conflict, "session_move.day_taken"),
            ["ngày đó đã có nhật ký"] = (HttpStatusCode.Conflict, "session_move.day_logged"),
            ["học viên đã kết thúc coaching"] = (HttpStatusCode.Conflict, "session_move.coaching_ended"),
        };

    private HttpResponseMessage? _last;
    private IReadOnlyList<(HttpStatusCode Status, string? Code)> _concurrent = [];

    /// <summary>Phase của lần dời gần nhất (Task 7 dùng để xem lại lịch).</summary>
    public Guid? LastPhaseId { get; private set; }

    /// <summary>Học viên gửi lần dời gần nhất (null = "học viên đó").</summary>
    public string? LastStudent { get; private set; }

    // ---------- Given ----------

    // @BR-f11-hom-nay-lich-dinh-duong-016: ngày đích đã có buổi theo lịch — thêm buổi vào thứ của ngày đó bằng phiên bản hiệu lực từ hôm nay (Task 4/5
    // không bind câu này; dòng Examples: thứ Năm "03/12/2026" có buổi "Legs" theo lịch)
    [Given("^" + W + " " + Q + " có buổi " + Q + " theo lịch$")]
    public async Task ScheduledOn(string weekday, string date, string session)
    {
        var slot = PhaseSession.WeekdayOf(StepText.ParseDate(date));
        await myPlan.CreateVersionAsync(await CurrentPhaseIdAsync(), myPlan.Today, content =>
        {
            var template = content.Sessions.First(s => s.Weekday is not null);
            return content with
            {
                Sessions = [.. content.Sessions.Where(s => s.Weekday != slot), template with { Id = Guid.NewGuid(), Name = session, Weekday = slot }],
                SessionsPerWeek = Math.Min(7, content.SessionsPerWeek + 1),
            };
        });
    }

    // ---------- When ----------

    // @BR-f11-hom-nay-lich-dinh-duong-011 … @BR-f11-hom-nay-lich-dinh-duong-020: POST …/session-moves { from, to } bằng token học viên
    [When("^học viên dời buổi " + Q + " " + W + " " + Q + " sang " + W + " " + Q + "$")]
    public async Task Move(string session, string fromDay, string from, string toDay, string to)
    {
        var phaseId = await CurrentPhaseIdAsync();
        await myPlan.SnapshotMovesAsync(phaseId);
        _last = await PostMoveAsync(phaseId, StepText.ParseDate(from), StepText.ParseDate(to), null);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: học viên dời buổi trong phase của học viên khác → phase coi như không tồn tại (404)
    [When("^học viên " + Q + " dời buổi " + Q + " " + W + " " + Q + " của học viên " + Q + " sang " + W + " " + Q + "$")]
    public async Task MoveOthers(string actor, string session, string fromDay, string from, string owner, string toDay, string to)
    {
        var phaseId = (await phases.ListAsync(owner)).Single(p => p.Status is "Running" or "Paused").Id;
        await myPlan.SnapshotMovesAsync(phaseId);
        _last = await PostMoveAsync(phaseId, StepText.ParseDate(from), StepText.ParseDate(to), actor);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-003: hai lần dời gửi đồng thời vào cùng một ngày
    [When("^học viên cùng lúc dời buổi " + Q + " " + W + " và buổi " + Q + " " + W + " sang " + W + " " + Q + "$")]
    public async Task MoveConcurrently(string first, string firstDay, string second, string secondDay, string toDay, string to)
    {
        var target = StepText.ParseDate(to);
        var phaseId = await CurrentPhaseIdAsync();
        await myPlan.SnapshotMovesAsync(phaseId);
        var responses = await Task.WhenAll(
            PostMoveAsync(phaseId, DayOfSameWeek(target, firstDay), target, null),
            PostMoveAsync(phaseId, DayOfSameWeek(target, secondDay), target, null));
        var results = new List<(HttpStatusCode, string?)>();
        foreach (var response in responses)
            results.Add((response.StatusCode, response.IsSuccessStatusCode ? null : await StudentApi.ErrorCodeAsync(response)));
        _concurrent = results;
    }

    // ---------- Then ----------

    // @BR-f11-hom-nay-lich-dinh-duong-011 … @BR-f11-hom-nay-lich-dinh-duong-020: lệnh dời bị từ chối đúng lý do (mã tech-design §3)
    [Then("^việc dời bị từ chối vì (phase không đang chạy|buổi đã có nhật ký|ngày mới khác tuần, cần liên hệ coach|ngày mới đã qua|ngày mới sau ngày kết thúc dự kiến của phase|ngày đó đã có buổi|ngày đó đã có nhật ký|học viên đã kết thúc coaching)$")]
    public async Task Rejected(string reason)
    {
        var (status, code) = Reasons[reason];
        Assert.NotNull(_last);
        var body = await _last!.Content.ReadAsStringAsync();
        Assert.True(_last.StatusCode == status, $"{(int)_last.StatusCode}: {body}");
        Assert.Equal(code, await StudentApi.ErrorCodeAsync(_last));
    }

    // NFR-f11-hom-nay-lich-dinh-duong-003: đúng một 204, lần còn lại 409 session_move.day_taken
    [Then("^đúng một lần dời thành công, lần còn lại bị từ chối vì ngày đó đã có buổi$")]
    public void ExactlyOneMoved()
    {
        Assert.Equal(2, _concurrent.Count);
        Assert.Single(_concurrent, r => r.Status == HttpStatusCode.NoContent);
        Assert.Single(_concurrent, r => r.Status == HttpStatusCode.Conflict && r.Code == "session_move.day_taken");
    }

    // @BR-f11-hom-nay-lich-dinh-duong-020: học viên Đã kết thúc coaching vẫn xem được giáo án (GET lịch tuần 1 → 200)
    [Then("^học viên vẫn xem được giáo án phase " + Q + "$")]
    public async Task StillSeesPlan(string phase)
    {
        var phaseId = LastPhaseId ?? phases.IdOf(phase);
        var response = await myPlan.TryWeekAsync(phaseId, 1);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-019: coach thấy buổi ở ngày mới qua tiến độ phase (API admin) — tiến độ đếm buổi dự kiến tới HÔM QUA nên số buổi
    /// dự kiến khi hôm nay là ngày sau <paramref name="date"/> lớn hơn khi hôm nay là <paramref name="date"/> đúng 1 ⇔ có một buổi dự kiến vào
    /// <paramref name="date"/>. Tiến độ không trả tên buổi theo ngày; tên đã được kiểm ở lịch tuần của học viên (BR-f11-hom-nay-lich-dinh-duong-017).
    /// </summary>
    [Then("^coach thấy buổi " + Q + " của học viên đó dự kiến vào " + W + " " + Q + "$")]
    public async Task CoachSeesMovedSession(string session, string weekday, string date)
    {
        var day = StepText.ParseDate(date);
        Assert.NotNull(LastPhaseId);
        var studentId = students.Ids[myPlan.Me];
        var before = await PlannedUntilYesterdayAsync(studentId, LastPhaseId!.Value, day);
        var after = await PlannedUntilYesterdayAsync(studentId, LastPhaseId.Value, day.AddDays(1));
        Assert.Equal(1, after - before);
    }

    // ---------- helpers ----------

    private async Task<Guid> CurrentPhaseIdAsync()
    {
        var today = await myPlan.TodayAsync();
        Assert.NotNull(today.Phase);
        return today.Phase!.Id;
    }

    private async Task<HttpResponseMessage> PostMoveAsync(Guid phaseId, DateOnly from, DateOnly to, string? student)
    {
        LastPhaseId = phaseId;
        LastStudent = student;
        var response = await myPlan.SendAsync(HttpMethod.Post, $"/api/client/me/phases/{phaseId}/session-moves",
            new Dictionary<string, object?> { ["from"] = from, ["to"] = to }, student);
        ctx.LastResponse = response;
        return response;
    }

    /// <summary>Ngày có thứ <paramref name="weekday"/> trong tuần lịch (Thứ Hai → Chủ nhật) chứa <paramref name="anchor"/>.</summary>
    private static DateOnly DayOfSameWeek(DateOnly anchor, string weekday)
    {
        string[] names = ["thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu", "thứ Bảy", "Chủ nhật"];
        var monday = anchor.AddDays(-(((int)anchor.DayOfWeek + 6) % 7));
        return monday.AddDays(Array.IndexOf(names, weekday));
    }

    /// <summary>Tổng buổi dự kiến (tới hôm qua) của phase khi hôm nay là <paramref name="today"/> — tua đồng hồ tới đó (chỉ tiến) rồi đọc tiến độ.</summary>
    private async Task<int> PlannedUntilYesterdayAsync(Guid studentId, Guid phaseId, DateOnly today)
    {
        if (StepText.VietnamDate(ctx.Clock.GetUtcNow()) < today)
            await students.MoveClockToAsync(TrackingSeeder.Vn(today, 0));
        if (students.AdminToken is null)
            await students.LoginCoachAsync();
        var response = await ctx.GetAsync(ProgressApi.Url(studentId, phaseId), students.AdminToken);
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, json);
        var progress = JsonSerializer.Deserialize<PhaseProgressDto>(json, JsonSerializerOptions.Web)!;
        return progress.Weeks.Sum(w => w.Sessions.Planned);
    }
}
```

- [ ] **Step 9: Gỡ tag + chạy acceptance**

Chạy trong Git Bash (định nghĩa hàm `untag` ở Global Constraints trước):

```bash
F=features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
for t in "Dời buổi của phase đang chạy" "Không dời được buổi của phase không đang chạy" "Không dời được buổi đã có nhật ký" \
  "Dời sang ngày cuối cùng của tuần" "Không dời sang tuần sau" "Tuần của phase bắt đầu giữa tuần lịch" \
  "Dời buổi đã lỡ sang hôm nay" "Không dời vào ngày đã qua" "Dời trong tuần cuối tới ngày kết thúc dự kiến" \
  "Không dời khi phase đã quá ngày kết thúc dự kiến" "Dời vào ngày vừa được để trống" "Không dời vào ngày đã có buổi" \
  "Không dời vào ngày nghỉ đã có nhật ký" "Dời buổi giữ nguyên số buổi của tuần" "Dời tiếp một buổi đã dời vẫn chỉ có một buổi" \
  "Dời buổi về ngày gốc" "Coach thấy buổi ở ngày học viên đã dời tới" "Học viên tạm dừng coaching vẫn dời được buổi" \
  "Học viên đã kết thúc coaching không dời được buổi" "Học viên không dời được buổi của học viên khác" "Hai lần dời cùng lúc vào một ngày nghỉ"; do
  untag "$F" "$t"
done
grep -c "@chua-lam-f11" "$F"
```

Expected: `8` (Task 5 để lại 29, gỡ 21).

Run (dừng docker compose trước): `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: PASS toàn bộ; 21 scenario F11 mới gỡ tag chạy xanh.

- [ ] **Step 10: Toàn bộ test project đã chạm — xanh**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Client"`
Expected: PASS.

- [ ] **Step 11: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/ISessionMoveRepository.cs \
  backend/src/Coaching.Infrastructure/Tracking/SessionMoveRepository.cs backend/src/Coaching.Infrastructure/DependencyInjection.cs \
  backend/src/Coaching.Application/Client/Commands/MoveMySession.cs backend/src/Coaching.Application/Client/MyPlanErrors.cs \
  backend/src/Coaching.Application/DependencyInjection.cs \
  backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs \
  backend/tests/Coaching.Application.Tests/Client/MoveMySessionHandlerTests.cs backend/tests/Coaching.Application.Tests/Plans/SessionMoveFakes.cs \
  backend/tests/Coaching.Api.IntegrationTests/Client/SessionMoveRequests.cs backend/tests/Coaching.Api.IntegrationTests/Client/SessionMoveApiTests.cs \
  backend/tests/Coaching.Acceptance/Steps/SessionMoveSteps.cs features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "feat(client): F11 T6 học viên dời buổi trong tuần (khoá chương trình, một dòng mỗi ngày gốc)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```


---

### Task 7: Tạm dừng phase huỷ các lần dời từ ngày dừng

**Files:**
- Modify: `backend/src/Coaching.Application/Plans/Commands/PausePhase.cs`
- Modify: `backend/tests/Coaching.Application.Tests/Plans/PausePhaseHandlerTests.cs`
- Test (C): `backend/tests/Coaching.Api.IntegrationTests/Client/PauseCancelsMovesApiTests.cs`
- Modify: `backend/tests/Coaching.Acceptance/Steps/SessionMoveSteps.cs` (2 Then)
- Modify: `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` (gỡ tag 2 scenario)

**Interfaces:**
- Consumes: Task 6 `ISessionMoveRepository.RemoveFromAsync(Guid, DateOnly, CancellationToken)`, `FakeSessionMoveRepository` (`RemovedFrom`, `Moves`), `SessionMoveRequests.StudentAsync/RunningAsync/SeedMoveAsync/MovesAsync`, `SessionMoveSteps.LastPhaseId`; có sẵn `PhaseChangeRequests.PauseOkAsync(HttpClient, PhaseDetailDto, string?)`, binding F10 `coach tạm dừng phase "…"` (`PhasePauseSteps` — KHÔNG bind lại); Task 5 `MyPlanApi.DayAsync(Guid, DateOnly)`, `WeekAsync(Guid, int)`; `PhaseApi.IdOf/Phase`.
- Produces: `PausePhaseHandler(CurrentCoach, IStudentRepository, IPhaseRepository, IUnitOfWork, IAuditLog, IClock, PhaseActivation, ISessionMoveRepository)` (tham số mới ở CUỐI).

**Owns:** `@BR-f11-hom-nay-lich-dinh-duong-021` | `@ADR-f11-hom-nay-lich-dinh-duong-006`

- [ ] **Step 1: Application test (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/PausePhaseHandlerTests.cs`:
1. Thêm field `private readonly FakeSessionMoveRepository _moves = new();` cạnh `_audit`.
2. Trong `PauseAsync`, đổi dòng dựng handler thành:

```csharp
        return new PausePhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, clock, activation, _moves)
            .HandleAsync(phase.Id, new PausePhaseCommand(AnyVersion, reason));
```

3. Thêm hai test (cuối lớp; `using Coaching.Domain.Tracking;` ở đầu file):

```csharp
    // @BR-f11-hom-nay-lich-dinh-duong-021 @ADR-f11-hom-nay-lich-dinh-duong-006: tạm dừng hôm nay 08/12 → huỷ lần dời có ngày gốc hoặc ngày mới từ 08/12;
    // lần dời đã qua (30/11 → 02/12) giữ nguyên
    [Fact]
    public async Task BR021_Pausing_cancels_moves_from_the_pause_day()
    {
        var phase1 = Add(LifecyclePhases.Running(_program, "Phase 1", D(11, 30)));
        _moves.Moves.Add(SessionMove.Create(phase1.Id, D(11, 30), D(12, 2)));
        _moves.Moves.Add(SessionMove.Create(phase1.Id, D(12, 7), D(12, 9)));

        var result = await PauseAsync(phase1, D(12, 8));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal([(phase1.Id, D(12, 8))], _moves.RemovedFrom);
        var kept = Assert.Single(_moves.Moves);
        Assert.Equal((D(11, 30), D(12, 2)), (kept.FromDate, kept.ToDate));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-021: tạm dừng bị từ chối → không huỷ lần dời nào
    [Fact]
    public async Task BR021_A_rejected_pause_keeps_every_move()
    {
        var phase1 = Add(LifecyclePhases.Running(_program, "Phase 1", D(11, 30)));
        phase1.Pause(D(12, 1));
        _moves.Moves.Add(SessionMove.Create(phase1.Id, D(12, 7), D(12, 9)));

        var result = await PauseAsync(phase1, D(12, 8));

        Assert.False(result.IsSuccess);
        Assert.Empty(_moves.RemovedFrom);
        Assert.Single(_moves.Moves);
    }
```

Trước khi viết: `grep -rn "new PausePhaseHandler" backend/tests backend/src` — chỉ `PausePhaseHandlerTests.cs:42` (DI tự dựng ở Api). Có chỗ khác thì thêm `new FakeSessionMoveRepository()` làm tham số cuối.

- [ ] **Step 2: Chạy — đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PausePhaseHandlerTests"`
Expected: build FAIL — `CS1729` `PausePhaseHandler` không có constructor 8 tham số.

- [ ] **Step 3: Sửa `PausePhaseHandler`**

`backend/src/Coaching.Application/Plans/Commands/PausePhase.cs`:
1. Thêm `using Coaching.Domain.Tracking;`.
2. Thêm tham số cuối vào primary constructor:

```csharp
public sealed class PausePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock,
    PhaseActivation activation,
    ISessionMoveRepository sessionMoves)
```

3. Ngay sau khối

```csharp
                var paused = PhaseLifecycle.Try(() => phase.Pause(today));
                if (!paused.IsSuccess)
                    return paused.Error!;
```

thêm:

```csharp
                // @BR-f11-hom-nay-lich-dinh-duong-021 @ADR-f11-hom-nay-lich-dinh-duong-006: tạm dừng làm lùi "ngày theo lịch gốc" — huỷ lần dời có ngày gốc
                // hoặc ngày mới từ ngày tạm dừng (cùng transaction: lệnh bị từ chối về sau thì rollback)
                await sessionMoves.RemoveFromAsync(phase.Id, today, token);
```

- [ ] **Step 4: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PausePhaseHandlerTests"`
Expected: PASS (test F10 cũ + 2 test mới).

- [ ] **Step 5: Integration test**

`backend/tests/Coaching.Api.IntegrationTests/Client/PauseCancelsMovesApiTests.cs`:

```csharp
using Coaching.Api.IntegrationTests.Plans;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F11 Task 7: POST /api/admin/phases/{id}/pause xoá lần dời có ngày gốc hoặc ngày mới từ ngày tạm dừng (hôm nay).</summary>
[Collection(ApiCollection.Name)]
public sealed class PauseCancelsMovesApiTests(ApiFactory factory)
{
    // @BR-f11-hom-nay-lich-dinh-duong-021 @ADR-f11-hom-nay-lich-dinh-duong-006: lần dời đã qua giữ; lần dời tới ngày ≥ hôm nay và lần dời từ ngày ≥ hôm nay bị xoá
    [Fact]
    public async Task BR021_Pause_removes_moves_from_today()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, studentId) = await SessionMoveRequests.StudentAsync(factory);
        var phase = await SessionMoveRequests.RunningAsync(factory, admin, studentId, today.AddDays(-7));
        await SessionMoveRequests.SeedMoveAsync(factory, phase.Id, today.AddDays(-7), today.AddDays(-5));
        await SessionMoveRequests.SeedMoveAsync(factory, phase.Id, today.AddDays(-6), today.AddDays(1));
        await SessionMoveRequests.SeedMoveAsync(factory, phase.Id, today.AddDays(1), today.AddDays(3));

        await PhaseChangeRequests.PauseOkAsync(admin, phase);

        Assert.Equal([(today.AddDays(-7), today.AddDays(-5))], await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PauseCancelsMovesApiTests|FullyQualifiedName~PhasePause"`
Expected: PASS (test F10 tạm dừng vẫn xanh).

- [ ] **Step 6: Acceptance — Then sau khi tạm dừng**

Grep trước: `grep -rn "trở về\|vẫn vào" backend/tests/Coaching.Acceptance/Steps` — chưa có. Câu When `coach tạm dừng phase "…"` dùng binding F10 (`PhasePauseSteps.Pause`); coach đã đăng nhập từ Given dựng phase của Task 4 (`StudentApi.AdminToken`).

Thêm vào `SessionMoveSteps` (cuối vùng Then; `using Coaching.Application.Client;` đã có):

```csharp
    // @BR-f11-hom-nay-lich-dinh-duong-021: lần dời huỷ → buổi về ngày gốc, ngày mới không còn buổi (lịch học viên)
    [Then("^buổi " + Q + " trở về " + W + " " + Q + " và " + W + " " + Q + " không có buổi$")]
    public async Task SessionBackToOrigin(string session, string originDay, string origin, string movedDay, string moved)
    {
        var phaseId = PhaseOfStudent();
        Assert.Contains((await myPlan.DayAsync(phaseId, StepText.ParseDate(origin))).Sessions, s => s.Name == session);
        Assert.Empty((await myPlan.DayAsync(phaseId, StepText.ParseDate(moved))).Sessions);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-021: lần dời đã qua (trước ngày tạm dừng) giữ nguyên
    [Then("^buổi " + Q + " của tuần (\\d+) vẫn vào " + W + " " + Q + "$")]
    public async Task SessionStillMoved(string session, int weekNumber, string weekday, string date)
    {
        var view = await myPlan.WeekAsync(PhaseOfStudent(), weekNumber);
        var days = view.Days.Where(d => d.Sessions.Any(s => s.Name == session)).Select(d => d.Date).ToList();
        Assert.Equal([StepText.ParseDate(date)], days);
    }

    /// <summary>Hai scenario chỉ có lần dời dựng sẵn (Given Task 4) — LastPhaseId null nên lấy "phase đó" của PhaseApi.</summary>
    private Guid PhaseOfStudent() => LastPhaseId ?? phases.IdOf(phases.Phase);
```

(`MyPlanApi.DayAsync` của Task 5 đọc lại các tuần tới khi gặp ngày được hỏi.)

- [ ] **Step 7: Gỡ tag + acceptance**

```bash
F=features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
untag "$F" "Tạm dừng huỷ lần dời chưa tới"
untag "$F" "Tạm dừng giữ lần dời đã qua"
grep -c "@chua-lam-f11" "$F"
```

Expected: `6`.

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: PASS toàn bộ (kể cả scenario F10 tạm dừng).

- [ ] **Step 8: Commit**

```bash
git add backend/src/Coaching.Application/Plans/Commands/PausePhase.cs \
  backend/tests/Coaching.Application.Tests/Plans/PausePhaseHandlerTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Client/PauseCancelsMovesApiTests.cs \
  backend/tests/Coaching.Acceptance/Steps/SessionMoveSteps.cs features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "feat(client): F11 T7 tạm dừng phase huỷ lần dời buổi từ ngày dừng

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 8: Dinh dưỡng — `GET /api/client/me/nutrition`

**Files:**
- Modify: `backend/src/Coaching.Application/Client/MyPlanDtos.cs` (DTO dinh dưỡng)
- Create: `backend/src/Coaching.Application/Client/Queries/GetMyNutrition.cs`
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs` (tham số + action GET)
- Test (C): `backend/tests/Coaching.Application.Tests/Client/MyNutritionViewTests.cs`, `backend/tests/Coaching.Application.Tests/Client/ClientPhaseFixtures.cs`
- Test (C): `backend/tests/Coaching.Api.IntegrationTests/Client/MyNutritionApiTests.cs`
- Test (C): `backend/tests/Coaching.Acceptance/Steps/StudentNutritionSteps.cs`
- Modify: `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` (gỡ tag 5 scenario)

**Interfaces:**
- Consumes: Task 1 `Phase.ContentOn(DateOnly)`; Task 4 `StudentPlanReader.LoadAsync`, `LoadCurrentAsync(StudentContext, CancellationToken) : Task<StudentPhaseView?>`, `MyTargetDto(string Kind, decimal From, decimal? To)`, `MyPlanViews.Targets(ActivityTargets) : MyTargetsDto` (internal, cùng assembly), `MyPlanApi.Me/GetAsync`; Task 6 `SessionMoveRequests.StudentAsync`; có sẵn `MacroAmounts.Of/Sum`, `SupplementGroups.ScheduleOf`, `Phase.VersionOn`, `PhaseRequests.CreateAsync/SaveOkAsync/SetStatusAsync`, `PhaseMenuRequests.FoodAsync`, `MenuApi.CreateDraftAsync/EnsureFoodAsync/ItemAsync/TryAddItemAsync/SaveSupplementsAsync/NewMeal/NewItem`, `PhaseStateSeeder.RunningAsync`.
- Produces:
  ```csharp
  public sealed record MyNutritionDto(MyNutritionPhaseDto? Phase, DateOnly? EffectiveFrom, MyTargetDto? Water, MyTargetDto? Salt, MyMacroDto? Totals,
      IReadOnlyList<MyMealDto> Meals, IReadOnlyList<MySupplementDto> Supplements) { public static readonly MyNutritionDto Empty; }
  public sealed record MyNutritionPhaseDto(Guid Id, string Name, string Status);
  public sealed record MyMacroDto(decimal Kcal, decimal Carb, decimal Fat, decimal Protein);
  public sealed record MyMealDto(string Name, TimeOnly? StartTime, TimeOnly? EndTime, MyMacroDto Totals, IReadOnlyList<MyMealItemDto> Items);
  public sealed record MyMealItemDto(string Name, decimal Quantity, string Unit, bool CountsMacro);
  public sealed record MySupplementDto(string Name, string? Dose, string Group, string Schedule, string? Timing);
  public static class MyNutritionViews { public static MyNutritionDto From(Phase phase, DateOnly today); }
  public sealed class GetMyNutritionHandler(StudentPlanReader reader) { public Task<Result<MyNutritionDto>> HandleAsync(CancellationToken ct = default); }
  ```
  `Unit` = tên `FoodUnit` (`Gram`, `Piece`, `Scoop`, `Spoon`, `Teaspoon`); `Group` = tên `SupplementGroup`; `Schedule` = tên `SupplementSchedule` (`TrainingDays`, `EveryDay`). Task 11 (web) đọc đúng các chuỗi này.

**Owns:** `@BR-f11-hom-nay-lich-dinh-duong-022`, `@BR-f11-hom-nay-lich-dinh-duong-023`

- [ ] **Step 1: Application test của phép dựng DTO (đỏ)**

`backend/tests/Coaching.Application.Tests/Client/ClientPhaseFixtures.cs` (nếu Task 4 đã có fixture cùng vai trò với tên khác thì dùng fixture đó, bỏ file này):

```csharp
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Client;

/// <summary>Phase học viên dựng qua chính API Domain: nháp (1 buổi Push, thực đơn, thực phẩm bổ sung) → phát hành đúng ngày bắt đầu → Đang chạy.</summary>
internal static class ClientPhaseFixtures
{
    private static readonly Guid BenchId = Guid.NewGuid();

    public static Phase Running(DateOnly start,
        IReadOnlyList<(string Meal, TimeOnly? Time, (FoodSnapshot Food, decimal Quantity)[] Items)> meals,
        IReadOnlyList<SupplementDraft> supplements)
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new PhaseInfo("Phase 1", start, 4, 1, null, null));
        phase.ReplaceSessions(
            [new SessionDraft(null, "Push", "PUSH", null, null, null, PhaseSession.WeekdayOf(start),
                [new SessionExerciseDraft(null, BenchId, 3, "8-10", null, null, null, null)])],
            id => id == BenchId ? new ExerciseSnapshot("Bench press", "Ngực", "Barbell", null) : null, _ => PlanDose.Default);
        var foods = new Dictionary<Guid, FoodSnapshot>();
        phase.ReplaceMenu(meals.Select(m => new MealDraft(null, null, m.Meal, m.Time, null, m.Items.Select(i =>
        {
            var foodId = Guid.NewGuid();
            foods[foodId] = i.Food;
            return new MealItemDraft(null, null, foodId, i.Quantity);
        }).ToList())).ToList(), id => foods.GetValueOrDefault(id));
        phase.ReplaceSupplements(supplements);
        phase.Publish(start, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Running, phase.Status);
        return phase;
    }

    /// <summary>Phiên bản mới hiệu lực <paramref name="effective"/>, tạo đúng hôm đó (áp dụng ngay).</summary>
    public static void AddVersion(Phase phase, DateOnly effective, Func<PhaseContent, PhaseContent> change) =>
        phase.CreateVersion(change(phase.LatestContent()), effective, "Đổi thực đơn", effective, Guid.NewGuid(),
            new DateTimeOffset(effective.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)));
}
```

`backend/tests/Coaching.Application.Tests/Client/MyNutritionViewTests.cs`:

```csharp
using Coaching.Application.Client;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Client;

public sealed class MyNutritionViewTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static readonly FoodSnapshot Chicken = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(165m, 0m, 3.6m, 23m));
    private static readonly FoodSnapshot Coffee = new("Cà phê đen", FoodGroup.Other, FoodUnit.Gram, null);

    // @BR-f11-hom-nay-lich-dinh-duong-022: mục tiêu = tổng các món tính được macro; món không tính macro vẫn hiện, CountsMacro = false, góp 0
    [Fact]
    public void BR022_Totals_sum_only_items_with_macros()
    {
        var phase = ClientPhaseFixtures.Running(D(11, 30), [("Bữa sáng", new TimeOnly(7, 0), [(Chicken, 200m), (Coffee, 200m)])], []);

        var dto = MyNutritionViews.From(phase, D(12, 1));

        Assert.Equal(new MyMacroDto(330m, 0m, 7.2m, 46m), dto.Totals);
        var items = Assert.Single(dto.Meals).Items;
        Assert.Equal(new MyMealItemDto("Cà phê đen", 200m, "Gram", false), items[1]);
        Assert.True(items[0].CountsMacro);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-022: phase chưa có thực đơn → không có mục tiêu (Totals null), không có bữa
    [Fact]
    public void BR022_No_menu_means_no_totals()
    {
        var dto = MyNutritionViews.From(ClientPhaseFixtures.Running(D(11, 30), [], []), D(12, 1));

        Assert.Null(dto.Totals);
        Assert.Empty(dto.Meals);
        Assert.NotNull(dto.Phase);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-023: Pre/Post-workout → ngày tập; Vitamin/Vi chất → mỗi ngày; giữ thứ tự coach soạn
    [Fact]
    public void BR023_Supplement_schedule_follows_the_group()
    {
        var phase = ClientPhaseFixtures.Running(D(11, 30), [],
        [
            new SupplementDraft("Creatine", "5 g", "PostWorkout", "Sau tập"),
            new SupplementDraft("Vitamin D", "1 viên", "Vitamin", "Bữa sáng"),
            new SupplementDraft("Caffeine", null, "PreWorkout", null),
            new SupplementDraft("Kẽm", null, "Micronutrient", null),
        ]);

        var dto = MyNutritionViews.From(phase, D(12, 1));

        Assert.Equal(
            [("Creatine", "PostWorkout", "TrainingDays"), ("Vitamin D", "Vitamin", "EveryDay"), ("Caffeine", "PreWorkout", "TrainingDays"),
             ("Kẽm", "Micronutrient", "EveryDay")],
            dto.Supplements.Select(s => (s.Name, s.Group, s.Schedule)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-022: thực đơn theo phiên bản hiệu lực từng ngày; "áp dụng từ" = ngày hiệu lực
    [Fact]
    public void BR022_Menu_follows_the_version_effective_today()
    {
        var phase = ClientPhaseFixtures.Running(D(11, 30), [("Bữa sáng", null, [(Chicken, 100m)])], []);
        ClientPhaseFixtures.AddVersion(phase, D(12, 3), content => content with
        {
            Meals = [new MealContent(Guid.NewGuid(), "Bữa sáng", null, null, null, [new MealItemContent(Guid.NewGuid(), Guid.NewGuid(), Chicken, 200m, null)])],
        });

        var before = MyNutritionViews.From(phase, D(12, 2));
        var after = MyNutritionViews.From(phase, D(12, 3));

        Assert.Equal((165m, (DateOnly?)D(11, 30)), (before.Totals!.Kcal, before.EffectiveFrom));
        Assert.Equal((330m, (DateOnly?)D(12, 3)), (after.Totals!.Kcal, after.EffectiveFrom));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005: phase Đã kết thúc → thực đơn của ngày kết thúc thực tế
    [Fact]
    public void BR022_Ended_phase_uses_the_menu_on_its_end_date()
    {
        var phase = ClientPhaseFixtures.Running(D(11, 2), [("Bữa trưa", null, [(Chicken, 100m)])], []);
        phase.End(D(11, 20), "Đạt mục tiêu");

        var dto = MyNutritionViews.From(phase, D(12, 14));

        Assert.Equal(("Ended", 165m), (dto.Phase!.Status, dto.Totals!.Kcal));
    }
}
```

> Kiểm chữ ký thật trước khi viết: `grep -n "public PhaseTransition Publish\|public PhaseTransition End\|public void ReplaceMenu\|public void ReplaceSupplements\|public PhaseVersion CreateVersion" backend/src/Coaching.Domain/Plans/Phase.cs` (đúng như dùng ở trên tại thời điểm viết plan; `LifecyclePhases` trong `PhaseActivationTests.cs` dựng phase cùng cách). Phát hành đúng ngày bắt đầu → Đang chạy và có Bản 1 (F06b).

- [ ] **Step 2: Chạy — đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~MyNutritionViewTests"`
Expected: build FAIL — `MyNutritionViews`, `MyMacroDto`, `MyMealItemDto` không tồn tại.

- [ ] **Step 3: DTO + phép dựng + handler**

Thêm vào `backend/src/Coaching.Application/Client/MyPlanDtos.cs` (cuối file; `using Coaching.Domain.Plans;` đã có từ Task 4):

```csharp
/// <summary>
/// @BR-f11-hom-nay-lich-dinh-duong-022 @BR-f11-hom-nay-lich-dinh-duong-023 @ADR-f11-hom-nay-lich-dinh-duong-007: dinh dưỡng của phase hiện tại (có nội dung).
/// Không có thực đơn gốc (ghi chú nội bộ — NFR-f11-hom-nay-lich-dinh-duong-002). Totals null = phase chưa có thực đơn. Phase null = học viên chưa
/// có phase có nội dung.
/// </summary>
public sealed record MyNutritionDto(
    MyNutritionPhaseDto? Phase,
    DateOnly? EffectiveFrom,
    MyTargetDto? Water,
    MyTargetDto? Salt,
    MyMacroDto? Totals,
    IReadOnlyList<MyMealDto> Meals,
    IReadOnlyList<MySupplementDto> Supplements)
{
    public static readonly MyNutritionDto Empty = new(null, null, null, null, null, [], []);
}

public sealed record MyNutritionPhaseDto(Guid Id, string Name, string Status);

/// <summary>kcal / Carb / Fat / Protein chưa làm tròn (web làm tròn khi trình bày — BR-f05b-thuc-don-chi-tieu-018).</summary>
public sealed record MyMacroDto(decimal Kcal, decimal Carb, decimal Fat, decimal Protein)
{
    internal static MyMacroDto Of(MacroAmounts a) => new(a.Kcal, a.Carb, a.Fat, a.Protein);
}

public sealed record MyMealDto(string Name, TimeOnly? StartTime, TimeOnly? EndTime, MyMacroDto Totals, IReadOnlyList<MyMealItemDto> Items);

/// <summary>Món: tên + lượng theo đơn vị của bản chụp (FoodUnit); CountsMacro = false → "Không tính vào macro trong ngày".</summary>
public sealed record MyMealItemDto(string Name, decimal Quantity, string Unit, bool CountsMacro);

/// <summary>Group = SupplementGroup; Schedule = SupplementSchedule (TrainingDays | EveryDay).</summary>
public sealed record MySupplementDto(string Name, string? Dose, string Group, string Schedule, string? Timing);

/// <summary>Dựng dinh dưỡng học viên từ nội dung một ngày của phase (Phase.ContentOn — @ADR-f11-hom-nay-lich-dinh-duong-001).</summary>
public static class MyNutritionViews
{
    public static MyNutritionDto From(Phase phase, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        // @BR-f11-hom-nay-lich-dinh-duong-005: phase Đã kết thúc → nội dung ngày kết thúc thực tế; còn lại → hôm nay
        var day = phase.Status == PhaseStatus.Ended && phase.EndedOn is { } ended ? ended : today;
        var content = phase.ContentOn(day);
        var meals = content.Meals.Select(Meal).ToList();
        var targets = MyPlanViews.Targets(content.Targets); // Task 4 — cùng cách dựng chỉ tiêu với trang Hôm nay
        return new MyNutritionDto(
            new MyNutritionPhaseDto(phase.Id, phase.Name, phase.Status.ToString()),
            phase.VersionOn(day)?.EffectiveDate ?? phase.StartDate,
            targets.Water,
            targets.Salt,
            // @BR-f11-hom-nay-lich-dinh-duong-022: tổng các món tính được macro (món không tính macro góp 0); chưa có thực đơn → không có mục tiêu
            content.Meals.Count == 0
                ? null
                : MyMacroDto.Of(MacroAmounts.Sum(content.Meals.SelectMany(m => m.Items).Select(i => MacroAmounts.Of(i.Snapshot, i.Quantity)))),
            meals,
            content.Supplements.Select(Supplement).ToList());
    }

    private static MyMealDto Meal(MealContent meal) => new(
        meal.Name,
        meal.StartTime,
        meal.EndTime,
        MyMacroDto.Of(MacroAmounts.Sum(meal.Items.Select(i => MacroAmounts.Of(i.Snapshot, i.Quantity)))),
        meal.Items.Select(i => new MyMealItemDto(i.Snapshot.Name, i.Quantity, i.Snapshot.Unit.ToString(), i.Snapshot.Nutrition is not null)).ToList());

    // @BR-f11-hom-nay-lich-dinh-duong-023: ngày dùng suy ra từ nhóm (SupplementGroups.ScheduleOf)
    private static MySupplementDto Supplement(SupplementContent s) =>
        new(s.Name, s.Dose, s.Group.ToString(), SupplementGroups.ScheduleOf(s.Group).ToString(), s.Timing);

}
```

`backend/src/Coaching.Application/Client/Queries/GetMyNutrition.cs`:

```csharp
using Coaching.Application.Common;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @BR-f11-hom-nay-lich-dinh-duong-022 @BR-f11-hom-nay-lich-dinh-duong-023: GET /api/client/me/nutrition — dinh dưỡng của phase hiện tại của học viên trong
/// token (NFR-f11-hom-nay-lich-dinh-duong-001). Phase hiện tại chưa có nội dung (Đã lên lịch) hoặc chưa có phase → MyNutritionDto.Empty.
/// </summary>
public sealed class GetMyNutritionHandler(StudentPlanReader reader)
{
    public async Task<Result<MyNutritionDto>> HandleAsync(CancellationToken ct = default)
    {
        var context = await reader.LoadAsync(ct);
        if (!context.IsSuccess)
            return context.Error!;
        return await reader.LoadCurrentAsync(context.Value, ct) is { } view
            ? MyNutritionViews.From(view.Phase, context.Value.Today)
            : MyNutritionDto.Empty;
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs`:

```csharp
        services.AddScoped<GetMyNutritionHandler>(); // @BR-f11-hom-nay-lich-dinh-duong-022 @BR-f11-hom-nay-lich-dinh-duong-023
```

`backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs` — thêm `GetMyNutritionHandler nutrition` làm tham số CUỐI của primary constructor và action:

```csharp
    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-022 @BR-f11-hom-nay-lich-dinh-duong-023: thực đơn, macro, thực phẩm bổ sung của phase hiện tại.</summary>
    [HttpGet("~/api/client/me/nutrition")]
    [ProducesResponseType<MyNutritionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Nutrition(CancellationToken cancellationToken) =>
        (await nutrition.HandleAsync(cancellationToken)).ToActionResult(this);
```

- [ ] **Step 4: Chạy — xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~MyNutritionViewTests"`
Expected: PASS (5 test).

- [ ] **Step 5: Integration test**

`backend/tests/Coaching.Api.IntegrationTests/Client/MyNutritionApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Client;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F11 Task 8: GET /api/client/me/nutrition.</summary>
[Collection(ApiCollection.Name)]
public sealed class MyNutritionApiTests(ApiFactory factory)
{
    private const string Url = "/api/client/me/nutrition";

    private static async Task<MyNutritionDto> ReadAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, json);
        return JsonSerializer.Deserialize<MyNutritionDto>(json, JsonSerializerOptions.Web)!;
    }

    // @BR-f11-hom-nay-lich-dinh-duong-022 @BR-f11-hom-nay-lich-dinh-duong-023 NFR-f11-hom-nay-lich-dinh-duong-002: tổng chỉ gồm món tính được macro; thực phẩm
    // bổ sung kèm ngày dùng; không có thực đơn gốc trong JSON
    [Fact]
    public async Task BR022_BR023_Student_reads_menu_totals_and_supplements()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await SessionMoveRequests.StudentAsync(factory);
        var chicken = await PhaseMenuRequests.FoodAsync(admin, "Ức gà", "Protein", "Gram", 165m, 0m, 3.6m, 23m);
        var coffee = await PhaseMenuRequests.FoodAsync(admin, "Cà phê đen", "Other", "Gram", null, null, null, null);
        var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase 1", PhaseLifecycleRequests.Today(factory)));
        await PhaseRequests.SaveOkAsync(admin, draft, c => c with
        {
            Meals = [new MealCommand(null, null, "Bữa sáng", "07:00", null,
                [new MealItemCommand(null, null, chicken.Id, 200m), new MealItemCommand(null, null, coffee.Id, 200m)])],
            Supplements = [new SupplementCommand("Creatine", "5 g", "PostWorkout", "Sau tập"), new SupplementCommand("Vitamin D", "1 viên", "Vitamin", null)],
        });
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");

        var response = await student.GetAsync(Url);
        var json = await response.Content.ReadAsStringAsync();
        var dto = await ReadAsync(response);

        Assert.Equal((330m, 46m), (dto.Totals!.Kcal, dto.Totals.Protein));
        Assert.Equal([true, false], dto.Meals.Single().Items.Select(i => i.CountsMacro));
        Assert.Equal([("Creatine", "TrainingDays"), ("Vitamin D", "EveryDay")], dto.Supplements.Select(s => (s.Name, s.Schedule)));
        Assert.DoesNotContain("originalMeal", json, StringComparison.OrdinalIgnoreCase);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-022: phase chưa có thực đơn → totals null, không bữa nào
    [Fact]
    public async Task BR022_No_menu_returns_no_totals()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await SessionMoveRequests.StudentAsync(factory);
        var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase 1", PhaseLifecycleRequests.Today(factory)));
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");

        var dto = await ReadAsync(await student.GetAsync(Url));

        Assert.Equal(("Phase 1", (MyMacroDto?)null), (dto.Phase!.Name, dto.Totals));
        Assert.Empty(dto.Meals);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: học viên chưa có phase → phase null; coach gọi → 403
    [Fact]
    public async Task NFR001_No_phase_is_empty_and_coaches_are_forbidden()
    {
        var (student, _) = await SessionMoveRequests.StudentAsync(factory);
        var admin = await factory.AdminClientAsync();

        Assert.Null((await ReadAsync(await student.GetAsync(Url))).Phase);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Url)).StatusCode);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyNutritionApiTests"`
Expected: PASS (3 test). Mã nhóm thực phẩm "Other"/"Protein" và đơn vị "Gram" là mã API đã dùng ở `MenuTotalsApiTests`.

- [ ] **Step 6: Acceptance — `StudentNutritionSteps`**

Grep trước: `grep -rn "xem dinh dưỡng\|mục tiêu mỗi ngày\|thực phẩm bổ sung\|thực đơn tổng" backend/tests/Coaching.Acceptance/Steps` — chưa có binding cho các câu dưới (câu F05b về thực phẩm bổ sung đều bắt đầu bằng `học viên "…" có phase nháp`, không trùng).

`backend/tests/Coaching.Acceptance/Steps/StudentNutritionSteps.cs`:

```csharp
using System.Globalization;
using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F11 Task 8 — dinh dưỡng của học viên (BR-f11-hom-nay-lich-dinh-duong-022, BR-f11-hom-nay-lich-dinh-duong-023). Phase dựng bằng API admin ở dạng Nháp
/// (thực đơn, thực phẩm bổ sung) rồi đặt Đang chạy từ hôm nay thẳng DB (PhaseStateSeeder) — chưa có phiên bản nên nội dung = bảng nội dung phase.
/// </summary>
[Binding]
public sealed class StudentNutritionSteps(AcceptanceContext ctx, MyPlanApi myPlan, MenuApi menus, PhaseApi phases, PhaseStateSeeder seeder)
{
    private const string Q = @"""([^""]*)""";

    private static readonly IReadOnlyDictionary<string, string> GroupCodes = new Dictionary<string, string>
    {
        ["Pre-workout"] = "PreWorkout",
        ["Post-workout"] = "PostWorkout",
        ["Vitamin"] = "Vitamin",
        ["Vi chất"] = "Micronutrient",
    };

    private static readonly IReadOnlyDictionary<string, string> Schedules = new Dictionary<string, string>
    {
        ["ngày tập"] = "TrainingDays",
        ["mỗi ngày"] = "EveryDay",
    };

    private string? _phase;
    private MyNutritionDto? _nutrition;

    // ---------- Given ----------

    // @BR-f11-hom-nay-lich-dinh-duong-022: một bữa "Bữa sáng" có một món 100 g mang đúng tổng (kcal, protein trên 100 g)
    [Given("^học viên đó có phase " + Q + " đang chạy với thực đơn tổng " + Q + " kcal, protein " + Q + " g$")]
    public Task WithMenuTotals(string phase, string kcal, string protein) => RunningWithMenuAsync(phase, Number(kcal), Number(protein));

    [Given("^học viên đó có phase " + Q + " đang chạy với thực đơn tổng " + Q + " kcal$")]
    public Task WithMenuKcal(string phase, string kcal) => RunningWithMenuAsync(phase, Number(kcal), 0m);

    [Given("^học viên đó có phase " + Q + " đang chạy chưa có thực đơn$")]
    public Task WithoutMenu(string phase) => RunningAsync(phase, _ => Task.CompletedTask);

    [Given("^học viên đó có phase " + Q + " đang chạy không có thực phẩm bổ sung$")]
    public Task WithoutSupplements(string phase) => RunningAsync(phase, _ => Task.CompletedTask);

    // @BR-f11-hom-nay-lich-dinh-duong-023
    [Given("^học viên đó có phase " + Q + " đang chạy với thực phẩm bổ sung " + Q + " nhóm " + Q + "$")]
    public Task WithSupplement(string phase, string product, string group) =>
        RunningAsync(phase, name => menus.SaveSupplementsAsync(name, [new SupplementCommand(product, "5 g", GroupCodes[group], "Sau tập")]));

    // @BR-f11-hom-nay-lich-dinh-duong-022: món của thực phẩm không có số liệu (không tính macro) — sửa lúc phase còn Nháp rồi chạy lại từ hôm nay
    [Given("^bữa " + Q + " của phase đó có thêm món " + Q + " không tính được macro$")]
    public async Task AddNonMacroItem(string meal, string food)
    {
        Assert.NotNull(_phase);
        var id = phases.IdOf(_phase!);
        await SetDraftAsync(id);
        var response = await menus.TryAddItemAsync(_phase!, meal, await menus.ItemAsync(food, 200m, "gram"));
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        await seeder.RunningAsync(id, Today());
    }

    // ---------- When ----------

    [When("^học viên xem dinh dưỡng$")]
    public async Task View()
    {
        var response = await myPlan.GetAsync("/api/client/me/nutrition");
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, json);
        _nutrition = JsonSerializer.Deserialize<MyNutritionDto>(json, JsonSerializerOptions.Web)!;
    }

    // ---------- Then ----------

    // @BR-f11-hom-nay-lich-dinh-duong-022
    [Then("^mục tiêu mỗi ngày là " + Q + " kcal, protein " + Q + " g$")]
    public void TotalsAre(string kcal, string protein)
    {
        Assert.NotNull(_nutrition!.Totals);
        Assert.Equal((Number(kcal), Number(protein)), (Math.Round(_nutrition.Totals!.Kcal), Math.Round(_nutrition.Totals.Protein)));
    }

    [Then("^mục tiêu mỗi ngày vẫn là " + Q + " kcal$")]
    public void KcalStill(string kcal) => Assert.Equal(Number(kcal), Math.Round(_nutrition!.Totals!.Kcal));

    [Then("^bữa " + Q + " có món " + Q + " kèm lượng$")]
    public void MealHasItem(string meal, string food)
    {
        var item = _nutrition!.Meals.Single(m => m.Name == meal).Items.Single(i => i.Name == food);
        Assert.True(item.Quantity > 0m);
        Assert.False(item.CountsMacro);
    }

    [Then("^học viên không có mục tiêu kcal và biết coach chưa thêm thực đơn$")]
    public void NoMenu()
    {
        Assert.NotNull(_nutrition!.Phase);
        Assert.Null(_nutrition.Totals);
        Assert.Empty(_nutrition.Meals);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-023
    [Then("^" + Q + " được dùng vào " + Q + "$")]
    public void SupplementSchedule(string product, string schedule) =>
        Assert.Equal(Schedules[schedule], _nutrition!.Supplements.Single(s => s.Name == product).Schedule);

    [Then("^học viên biết phase này không có thực phẩm bổ sung$")]
    public void NoSupplements()
    {
        Assert.NotNull(_nutrition!.Phase);
        Assert.Empty(_nutrition.Supplements);
    }

    // ---------- helpers ----------

    private async Task RunningWithMenuAsync(string phase, decimal kcal, decimal protein)
    {
        var foodName = $"Thực đơn {phase} {Guid.NewGuid():N}";
        var food = await menus.EnsureFoodAsync(foodName, "Khác", "gram", kcal, 0m, 0m, protein);
        await RunningAsync(phase, name => menus.SaveMenuAsync(name, _ => [MenuApi.NewMeal("Bữa sáng", null, null, MenuApi.NewItem(food, 100m))]));
    }

    /// <summary>Phase nháp của "học viên đó" + <paramref name="fill"/> (lưu qua API admin) → Đang chạy từ hôm nay (DB).</summary>
    private async Task RunningAsync(string phase, Func<string, Task> fill)
    {
        _phase = phase;
        var created = await menus.CreateDraftAsync(myPlan.Me, phase);
        await fill(phase);
        await seeder.RunningAsync(created.Id, Today());
    }

    private async Task SetDraftAsync(Guid phaseId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PhaseStatus.Draft));
        Assert.Equal(1, rows);
    }

    private DateOnly Today() => StepText.VietnamDate(ctx.Clock.GetUtcNow());

    /// <summary>Số kiểu Việt Nam trong living doc: "2.204" = 2204, "0,5" = 0.5.</summary>
    private static decimal Number(string text) =>
        decimal.Parse(text.Replace(".", "", StringComparison.Ordinal).Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture);
}
```

(`menus.CreateDraftAsync` gọi `students.EnsureAsync(myPlan.Me)` — học viên đã có trong `StudentApi.Ids` từ Background của Task 4, nên phase gắn đúng học viên đăng nhập. Nhóm thực phẩm "Khác" và đơn vị "gram" là nhãn `FoodApi` đã dùng ở F04.)

- [ ] **Step 7: Gỡ tag + acceptance**

```bash
F=features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
for t in "Mục tiêu mỗi ngày là tổng thực đơn" "Món không tính được macro vẫn hiện nhưng không cộng vào mục tiêu" "Phase chưa có thực đơn" \
  "Ngày dùng của thực phẩm bổ sung theo nhóm" "Phase không có thực phẩm bổ sung"; do
  untag "$F" "$t"
done
grep -c "@chua-lam-f11" "$F"
```

Expected: `1` (scenario `@web` thuật ngữ — Task 11 gỡ).

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: PASS toàn bộ.

- [ ] **Step 8: Toàn bộ project đã chạm — xanh**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Client"`
- `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f11-hom-nay-lich-dinh-duong`
Expected: PASS; trace-coverage không báo BR 019, 021, 022, 023 / ADR 004, 006 thiếu.

- [ ] **Step 9: Commit**

```bash
git add backend/src/Coaching.Application/Client/MyPlanDtos.cs backend/src/Coaching.Application/Client/Queries/GetMyNutrition.cs \
  backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs \
  backend/tests/Coaching.Application.Tests/Client/MyNutritionViewTests.cs backend/tests/Coaching.Application.Tests/Client/ClientPhaseFixtures.cs \
  backend/tests/Coaching.Api.IntegrationTests/Client/MyNutritionApiTests.cs \
  backend/tests/Coaching.Acceptance/Steps/StudentNutritionSteps.cs features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "feat(client): F11 T8 dinh dưỡng học viên (macro, thực đơn theo bữa, thực phẩm bổ sung)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

(`ClientPhaseFixtures.cs` chỉ add khi task này tạo file đó.)

---
### Task 9: [UI] Shell 4 mục + route + `MyPlanApi` / `plan-format` + màn HvHomNay (`/hom-nay`)

**Files:**
- Modify: `frontend/projects/shared/src/lib/ui/icons.ts` (thêm `calendar`, `book`; Dinh dưỡng dùng lại `bowl` — path trùng nguyên văn prototype)
- Create: `frontend/projects/client/src/app/plan/my-plan.models.ts`
- Create: `frontend/projects/client/src/app/plan/my-plan.api.ts`, `my-plan.api.spec.ts`
- Create: `frontend/projects/client/src/app/plan/plan-format.ts`, `plan-format.spec.ts`
- Modify: `frontend/projects/client/src/app/shell/client-shell.component.ts`; Create: `client-shell.component.spec.ts`
- Modify (viết lại): `frontend/projects/client/src/app/home/client-home.component.ts`, `client-home.component.spec.ts`; Create: `client-home.component.html`, `client-home.component.scss`
- Modify: `frontend/projects/client/src/app/app.routes.ts` (`hom-nay` lazy)

**Interfaces:**
- Consumes: Task 4 `GET /api/client/me/today` → `MyTodayDto` (tech-design §3 API Contracts); Task 5/8 DTO tuần, dinh dưỡng (chỉ khai báo kiểu ở đây); có sẵn `AuthService.apiUrl(path)`, `APP_CONFIG`, `CLIENT_APP`, `ICONS`, `UserMenuComponent`, `authGuard` (`@coaching/shared`).
- Produces:
  ```ts
  // plan/my-plan.models.ts
  export type MyPhaseStatus = 'Scheduled' | 'Running' | 'Paused' | 'Ended';
  export type MyTargetKind = 'Exact' | 'Range' | 'AtLeast';
  export interface MyTarget { kind: MyTargetKind; from: number; to: number | null; }
  export interface MyTargets { steps: MyTarget | null; sleep: MyTarget | null; water: MyTarget | null; salt: MyTarget | null; }
  export interface MyPhase { id; name; status: MyPhaseStatus; startDate; endDate; weeks; sessionsPerWeek; goal; scheduleNote; pausedSince; endedOn; weekNumber; }
  export interface MyUpcoming { name; startDate; waitsForCurrent: boolean; }
  export interface MyStripDay { date; sessionName: string | null; isToday: boolean; isPaused: boolean; }
  export interface MyWeekStrip { number; start; end; days: MyStripDay[]; }
  export interface MyExercise { name; muscleGroup; equipment; videoUrl; sets; reps; rir; rpe; restSeconds; note; }
  export interface MySession { name; date; origin; type; muscleGroups; durationMinutes; note; exercises: MyExercise[]; canMove: boolean; moveTargets: string[]; }
  export interface MyMenuSummary { kcal: number; protein: number; }
  export interface MyNextSession { name: string; date: string; }
  export interface MyToday { today; greetingName; phase; upcoming; week; session; targets; menu; nextSession; }
  export interface MyDay { date; isToday; isPaused; sessions: MySession[]; }
  export interface MyWeek { phase: MyPhase; number; start; end; days: MyDay[]; }
  export type MyFoodUnit = 'Gram' | 'Piece' | 'Scoop' | 'Spoon' | 'Teaspoon';
  export type MySupplementGroup = 'PreWorkout' | 'PostWorkout' | 'Vitamin' | 'Micronutrient';
  export type MySupplementSchedule = 'TrainingDays' | 'EveryDay';
  export interface MyMacro { kcal; carb; fat; protein; }
  export interface MyMealItem { name; quantity; unit: MyFoodUnit; countsMacro: boolean; }
  export interface MyMeal { name; startTime; endTime; totals: MyMacro; items: MyMealItem[]; }
  export interface MySupplement { name; dose; group: MySupplementGroup; schedule: MySupplementSchedule; timing; }
  export interface MyNutritionPhase { id; name; status: MyPhaseStatus; }
  export interface MyNutrition { phase: MyNutritionPhase | null; effectiveFrom; water; salt; totals: MyMacro | null; meals: MyMeal[]; supplements: MySupplement[]; }
  // plan/my-plan.api.ts
  @Injectable({ providedIn: 'root' }) export class MyPlanApi {
    today(): Observable<MyToday>;
    week(phaseId: string, week: number): Observable<MyWeek>;
    nutrition(): Observable<MyNutrition>;
    move(phaseId: string, from: string, to: string): Observable<void>;
  }
  // plan/plan-format.ts
  export function ddMM(iso: string): string;                         // "2026-11-30" → "30/11"
  export function weekRange(startIso: string, endIso: string): string; // "30/11–06/12"
  export function weekdayLong(iso: string): string;                  // "Thứ Hai" … "Chủ nhật"
  export function weekdayShort(iso: string): string;                 // "T2" … "CN"
  export function formatNumber(n: number, digits?: number): string;  // vi-VN: 2204 → "2.204", 0.3 → "0,3"
  export type TargetField = 'steps' | 'sleep' | 'water' | 'salt';
  export function targetText(kind: TargetField, t: MyTarget | null): string; // "8.000–10.000", "3 lít", "5 g", "Từ 7 giờ"; null → ""
  export function doseText(e: MyExercise): string;                   // "3 sets × 8–10 reps · RIR 1–2 · nghỉ 2 phút"
  export function restText(seconds: number): string;                 // 120 → "2 phút", 90 → "90 giây"
  export function firstName(fullName: string): string;              // "Phạm Hoàng Quân" → "Quân"
  // shared/src/lib/ui/icons.ts: ICONS.calendar, ICONS.book
  // route: /hom-nay (loadComponent ClientHomeComponent)
  ```

**Owns:** `@ADR-f11-hom-nay-lich-dinh-duong-009`

**Ghi chú task:** Shell có đủ 4 mục `Hôm nay`, `Lịch tập`, `Dinh dưỡng`, `Thuật ngữ` ngay từ task này, nhưng route `lich-tap` (Task 10), `dinh-duong`, `thuat-ngu` (Task 11) chưa có — bấm vào trước khi hai task đó xong rơi vào `'**'` và về `/hom-nay`. Chấp nhận tạm (không e2e nào bấm các mục đó trước Task 10). Các link "Xem giáo án", "Xem lịch cả phase", "Thực đơn mỗi ngày", "Buổi kế tiếp" trên trang Hôm nay cũng vậy. Không có nút "Bắt đầu ghi buổi tập", nút "Check-in hôm nay" ở rail và mục "Tiến độ" (F12 — ADR-009).

- [ ] **Step 1: Test định dạng (đỏ)**

`frontend/projects/client/src/app/plan/plan-format.spec.ts`:

```ts
import { describe, expect, it } from 'vitest';
import { MyExercise } from './my-plan.models';
import { ddMM, doseText, firstName, formatNumber, restText, targetText, weekRange, weekdayLong, weekdayShort } from './plan-format';

const exercise = (over: Partial<MyExercise> = {}): MyExercise => ({
  name: 'Incline Chest Press', muscleGroup: 'Ngực', equipment: 'Máy', videoUrl: null, sets: 3, reps: '8-10', rir: '1-2', rpe: '8-9',
  restSeconds: 120, note: null, ...over,
});

describe('plan-format', () => {
  // CLAUDE.md: ngày dd/MM, tuần dd/MM–dd/MM; prototype HvHomNay "Thứ Hai, 30/11", "tuần 1/4 (30/11–06/12)", dải tuần "T2"…"CN"
  it('formats dates and weekdays like the prototype', () => {
    expect(ddMM('2026-11-30')).toBe('30/11');
    expect(weekRange('2026-11-30', '2026-12-06')).toBe('30/11–06/12');
    expect(weekdayLong('2026-11-30')).toBe('Thứ Hai');
    expect(weekdayLong('2026-12-06')).toBe('Chủ nhật');
    expect(weekdayShort('2026-12-01')).toBe('T3');
    expect(weekdayShort('2026-12-06')).toBe('CN');
  });

  // CLAUDE.md: số thập phân dấu phẩy; prototype "2.204 kcal"
  it('formats numbers the Vietnamese way', () => {
    expect(formatNumber(2204)).toBe('2.204');
    expect(formatNumber(166.4)).toBe('166');
    expect(formatNumber(0.3, 1)).toBe('0,3');
  });

  // prototype HvHomNay "Chỉ tiêu 8.000–10.000"; HvDinhDuong "3 lít nước, 5 g muối"
  it('writes targets like the prototype', () => {
    expect(targetText('steps', { kind: 'Range', from: 8000, to: 10000 })).toBe('8.000–10.000');
    expect(targetText('steps', { kind: 'Exact', from: 10000, to: null })).toBe('10.000');
    expect(targetText('water', { kind: 'Exact', from: 3, to: null })).toBe('3 lít');
    expect(targetText('salt', { kind: 'Exact', from: 5, to: null })).toBe('5 g');
    expect(targetText('sleep', { kind: 'AtLeast', from: 7.5, to: null })).toBe('Từ 7,5 giờ');
    expect(targetText('steps', null)).toBe('');
  });

  // tech-design §3 UI HvLich: "3 sets × 8–10 reps · RIR 1–2 · nghỉ 2 phút"
  it('writes the dose of an exercise', () => {
    expect(doseText(exercise())).toBe('3 sets × 8–10 reps · RIR 1–2 · nghỉ 2 phút');
    expect(doseText(exercise({ sets: 2, reps: 'AMRAP', rir: '0', restSeconds: 90 }))).toBe('2 sets × AMRAP reps · RIR 0 · nghỉ 90 giây');
    expect(restText(60)).toBe('1 phút');
  });

  it('takes the given name from the full name', () => {
    expect(firstName('Phạm Hoàng Quân')).toBe('Quân');
    expect(firstName('  ')).toBe('');
  });
});
```

Run: `cd frontend && npx ng test client --watch=false --include="**/plan/plan-format.spec.ts"`
Expected: FAIL — `Cannot find module './plan-format'` (và `./my-plan.models`).

- [ ] **Step 2: Model + định dạng**

`frontend/projects/client/src/app/plan/my-plan.models.ts`:

```ts
/**
 * @ADR-f11-hom-nay-lich-dinh-duong-007: kiểu TS khớp DTO học viên (`Coaching.Application.Client.MyPlanDtos`, camelCase). Ngày là chuỗi `yyyy-MM-dd`.
 * Không có trường ghi chú nội bộ của coach (NFR-f11-hom-nay-lich-dinh-duong-002) — server không trả. Enum C# (Status, Kind, Unit, Group, Schedule) server gửi
 * dạng chuỗi bằng `ToString()` — union dưới đây đúng các giá trị đó. Số `decimal` của API là `number`.
 */
export type MyPhaseStatus = 'Scheduled' | 'Running' | 'Paused' | 'Ended';
export type MyTargetKind = 'Exact' | 'Range' | 'AtLeast';

export interface MyTarget {
  kind: MyTargetKind;
  from: number;
  to: number | null;
}

export interface MyTargets {
  steps: MyTarget | null;
  sleep: MyTarget | null;
  water: MyTarget | null;
  salt: MyTarget | null;
}

export interface MyPhase {
  id: string;
  name: string;
  status: MyPhaseStatus;
  startDate: string;
  /** Ngày kết thúc dự kiến (đã cộng ngày tạm dừng). */
  endDate: string;
  weeks: number;
  sessionsPerWeek: number;
  goal: string | null;
  /** Ghi chú lịch tuần — "Lời dặn của coach". */
  scheduleNote: string | null;
  pausedSince: string | null;
  endedOn: string | null;
  /** null khi hôm nay ngoài phase hoặc đã qua ngày kết thúc dự kiến. */
  weekNumber: number | null;
}

export interface MyUpcoming {
  name: string;
  startDate: string;
  /** Ngày hẹn đã tới nhưng phase hiện tại chưa kết thúc. */
  waitsForCurrent: boolean;
}

export interface MyStripDay {
  date: string;
  sessionName: string | null;
  isToday: boolean;
  isPaused: boolean;
}

export interface MyWeekStrip {
  number: number;
  start: string;
  end: string;
  days: MyStripDay[];
}

export interface MyExercise {
  name: string;
  muscleGroup: string;
  equipment: string;
  videoUrl: string | null;
  sets: number;
  /** Mã API "8-10" / "AMRAP". */
  reps: string;
  rir: string;
  rpe: string;
  restSeconds: number;
  note: string | null;
}

export interface MySession {
  name: string;
  date: string;
  /** Ngày gốc trước khi dời (= date khi chưa dời). */
  origin: string;
  type: string | null;
  muscleGroups: string | null;
  durationMinutes: number | null;
  note: string | null;
  exercises: MyExercise[];
  canMove: boolean;
  moveTargets: string[];
}

export interface MyMenuSummary {
  kcal: number;
  protein: number;
}

export interface MyNextSession {
  name: string;
  date: string;
}

export interface MyToday {
  today: string;
  greetingName: string;
  phase: MyPhase | null;
  upcoming: MyUpcoming | null;
  week: MyWeekStrip | null;
  session: MySession | null;
  targets: MyTargets | null;
  menu: MyMenuSummary | null;
  nextSession: MyNextSession | null;
}

export interface MyDay {
  date: string;
  isToday: boolean;
  isPaused: boolean;
  sessions: MySession[];
}

export interface MyWeek {
  phase: MyPhase;
  number: number;
  start: string;
  end: string;
  days: MyDay[];
}

export type MyFoodUnit = 'Gram' | 'Piece' | 'Scoop' | 'Spoon' | 'Teaspoon';
export type MySupplementGroup = 'PreWorkout' | 'PostWorkout' | 'Vitamin' | 'Micronutrient';
export type MySupplementSchedule = 'TrainingDays' | 'EveryDay';

export interface MyMacro {
  kcal: number;
  carb: number;
  fat: number;
  protein: number;
}

export interface MyMealItem {
  name: string;
  quantity: number;
  unit: MyFoodUnit;
  countsMacro: boolean;
}

export interface MyMeal {
  name: string;
  /** TimeOnly của API — chuỗi "HH:mm:ss". */
  startTime: string | null;
  endTime: string | null;
  totals: MyMacro;
  items: MyMealItem[];
}

export interface MySupplement {
  name: string;
  dose: string | null;
  group: MySupplementGroup;
  schedule: MySupplementSchedule;
  timing: string | null;
}

export interface MyNutritionPhase {
  id: string;
  name: string;
  status: MyPhaseStatus;
}

export interface MyNutrition {
  phase: MyNutritionPhase | null;
  effectiveFrom: string | null;
  water: MyTarget | null;
  salt: MyTarget | null;
  /** null khi thực đơn trống (BR-f11-hom-nay-lich-dinh-duong-022). */
  totals: MyMacro | null;
  meals: MyMeal[];
  supplements: MySupplement[];
}
```

`frontend/projects/client/src/app/plan/plan-format.ts`:

```ts
import { MyExercise, MyTarget } from './my-plan.models';

/**
 * @ADR-f11-hom-nay-lich-dinh-duong-009: định dạng riêng của web học viên (không import từ projects/admin). CLAUDE.md: ngày `dd/MM`, tuần `dd/MM–dd/MM`,
 * số thập phân dấu phẩy. Ngày API là chuỗi `yyyy-MM-dd` (ngày Việt Nam) — đọc thẳng chuỗi, không qua múi giờ trình duyệt.
 */
const LONG = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
const SHORT = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];

function parts(iso: string): [number, number, number] {
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number);
  return [y, m, d];
}

function dayOfWeek(iso: string): number {
  const [y, m, d] = parts(iso);
  return new Date(Date.UTC(y, m - 1, d)).getUTCDay();
}

export function ddMM(iso: string): string {
  const [, m, d] = parts(iso);
  return `${String(d).padStart(2, '0')}/${String(m).padStart(2, '0')}`;
}

export function weekRange(startIso: string, endIso: string): string {
  return `${ddMM(startIso)}–${ddMM(endIso)}`;
}

export function weekdayLong(iso: string): string {
  return LONG[dayOfWeek(iso)];
}

export function weekdayShort(iso: string): string {
  return SHORT[dayOfWeek(iso)];
}

export function formatNumber(n: number, digits = 0): string {
  return n.toLocaleString('vi-VN', { maximumFractionDigits: digits });
}

export type TargetField = 'steps' | 'sleep' | 'water' | 'salt';

const UNIT: Record<TargetField, string> = { steps: '', sleep: ' giờ', water: ' lít', salt: ' g' };

/** Chỉ tiêu theo kiểu prototype: "8.000–10.000" (bước), "3 lít", "5 g", "Từ 7 giờ". */
export function targetText(kind: TargetField, t: MyTarget | null): string {
  if (!t) return '';
  const digits = kind === 'steps' ? 0 : 1;
  const from = formatNumber(t.from, digits);
  const unit = UNIT[kind];
  switch (t.kind) {
    case 'Range':
      return `${from}–${formatNumber(t.to ?? t.from, digits)}${unit}`;
    case 'AtLeast':
      return `Từ ${from}${unit}`;
    default:
      return `${from}${unit}`;
  }
}

export function restText(seconds: number): string {
  return seconds % 60 === 0 ? `${seconds / 60} phút` : `${seconds} giây`;
}

const range = (code: string) => code.replace('-', '–');

/** "3 sets × 8–10 reps · RIR 1–2 · nghỉ 2 phút" (tech-design §3 UI HvLich). */
export function doseText(e: MyExercise): string {
  return `${e.sets} sets × ${range(e.reps)} reps · RIR ${range(e.rir)} · nghỉ ${restText(e.restSeconds)}`;
}

export function firstName(fullName: string): string {
  return fullName.trim().split(/\s+/).at(-1) ?? '';
}
```

Run: `cd frontend && npx ng test client --watch=false --include="**/plan/plan-format.spec.ts"`
Expected: PASS (5 test).

- [ ] **Step 3: Test API (đỏ)**

`frontend/projects/client/src/app/plan/my-plan.api.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { firstValueFrom } from 'rxjs';
import { describe, expect, it } from 'vitest';
import { MyPlanApi } from './my-plan.api';

describe('MyPlanApi', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    return { api: TestBed.inject(MyPlanApi), http: TestBed.inject(HttpTestingController) };
  }

  // tech-design §3 API Contracts: 4 endpoint /api/client/me/*, không gửi studentId (NFR-f11-hom-nay-lich-dinh-duong-001)
  it('calls the student endpoints', async () => {
    const { api, http } = setup();

    const today = firstValueFrom(api.today());
    http.expectOne({ method: 'GET', url: '/api/client/me/today' }).flush({ today: '2026-11-30' });
    expect((await today).today).toBe('2026-11-30');

    const week = firstValueFrom(api.week('p1', 2));
    http.expectOne({ method: 'GET', url: '/api/client/me/phases/p1/weeks/2' }).flush({ number: 2 });
    expect((await week).number).toBe(2);

    const nutrition = firstValueFrom(api.nutrition());
    http.expectOne({ method: 'GET', url: '/api/client/me/nutrition' }).flush({ phase: null });
    expect((await nutrition).phase).toBeNull();

    const move = firstValueFrom(api.move('p1', '2026-11-30', '2026-12-02'));
    const req = http.expectOne({ method: 'POST', url: '/api/client/me/phases/p1/session-moves' });
    expect(req.request.body).toEqual({ from: '2026-11-30', to: '2026-12-02' });
    req.flush(null, { status: 204, statusText: 'No Content' });
    await move;
    http.verify();
  });
});
```

Run: `cd frontend && npx ng test client --watch=false --include="**/plan/my-plan.api.spec.ts"`
Expected: FAIL — `Cannot find module './my-plan.api'`.

- [ ] **Step 4: API**

`frontend/projects/client/src/app/plan/my-plan.api.ts`:

```ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { MyNutrition, MyToday, MyWeek } from './my-plan.models';

/**
 * @ADR-f11-hom-nay-lich-dinh-duong-007: API web học viên (`/api/client/me/*`). Không bao giờ gửi studentId — server lấy học viên từ token
 * (NFR-f11-hom-nay-lich-dinh-duong-001).
 */
@Injectable({ providedIn: 'root' })
export class MyPlanApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  today(): Observable<MyToday> {
    return this.http.get<MyToday>(this.auth.apiUrl('/api/client/me/today'));
  }

  week(phaseId: string, week: number): Observable<MyWeek> {
    return this.http.get<MyWeek>(this.auth.apiUrl(`/api/client/me/phases/${encodeURIComponent(phaseId)}/weeks/${week}`));
  }

  nutrition(): Observable<MyNutrition> {
    return this.http.get<MyNutrition>(this.auth.apiUrl('/api/client/me/nutrition'));
  }

  move(phaseId: string, from: string, to: string): Observable<void> {
    return this.http.post<void>(this.auth.apiUrl(`/api/client/me/phases/${encodeURIComponent(phaseId)}/session-moves`), { from, to });
  }
}
```

Run: `cd frontend && npx ng test client --watch=false --include="**/plan/my-plan.api.spec.ts"`
Expected: PASS.

- [ ] **Step 5: Test shell 4 mục (đỏ)**

`frontend/projects/client/src/app/shell/client-shell.component.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { ClientShellComponent } from './client-shell.component';

describe('ClientShellComponent', () => {
  // @ADR-f11-hom-nay-lich-dinh-duong-009: rail và tab bar có 4 mục theo thứ tự prototype (không "Tiến độ" tới F12), route tiếng Việt
  it('shows the four student sections in rail and tab bar', async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientShellComponent);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const links = (selector: string) =>
      [...el.querySelectorAll<HTMLAnchorElement>(`${selector} a`)].map((a) => [a.textContent?.trim(), a.getAttribute('href')]);

    const expected = [['Hôm nay', '/hom-nay'], ['Lịch tập', '/lich-tap'], ['Dinh dưỡng', '/dinh-duong'], ['Thuật ngữ', '/thuat-ngu']];
    expect(links('.rail nav')).toEqual(expected);
    expect(links('.tabbar')).toEqual(expected);
    expect(el.querySelectorAll('nav[aria-label="Điều hướng chính"]').length).toBe(2);
    expect(el.querySelector('.rail svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(el.textContent).not.toContain('Tiến độ');
    expect(el.textContent).not.toContain('Check-in hôm nay');
  });
});
```

Run: `cd frontend && npx ng test client --watch=false --include="**/shell/client-shell.component.spec.ts"`
Expected: FAIL — chỉ có mục "Hôm nay".

- [ ] **Step 6: Icon + shell**

`frontend/projects/shared/src/lib/ui/icons.ts` — thêm hai khoá vào cuối object `ICONS` (path nguyên văn HvHomNay "Lịch tập", "Thuật ngữ"; "Dinh dưỡng" dùng `bowl` đã có — trùng nguyên văn):

```ts
  bowl: '<path d="M12 21c-4.4 0-8-3.6-8-8h16c0 4.4-3.6 8-8 8z"></path><path d="M8 9c0-2 1-4 4-6M14 6c1-1 3-1 4 0"></path>',
  calendar: '<rect x="3" y="5" width="18" height="16" rx="3"></rect><path d="M3 10h18M8 3v4M16 3v4"></path>',
  book: '<path d="M4 19.5V5a2 2 0 0 1 2-2h13v16H6.5A2.5 2.5 0 0 0 4 21.5"></path><path d="M19 19v3H6.5"></path><path d="M9 8h6M9 12h4"></path>',
} as const;
```

`frontend/projects/client/src/app/shell/client-shell.component.ts` (thay toàn bộ):

```ts
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService, ICONS, UserMenuComponent } from '@coaching/shared';

interface NavItem {
  path: string;
  label: string;
  icon: SafeHtml;
}

/**
 * @ADR-f11-hom-nay-lich-dinh-duong-009: shell web học viên — prototype HvHomNay (rail ≥ 880px, tab bar < 880px). 4 mục theo thứ tự prototype
 * (Hôm nay, Lịch tập, Dinh dưỡng, Thuật ngữ); "Tiến độ" và nút "Check-in hôm nay" chờ F12. Tab bar giữ 5 cột: 4 mục + menu người dùng.
 */
@Component({
  selector: 'app-client-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, UserMenuComponent],
  template: `
    <div class="root">
      <aside class="rail">
        <p class="sig">duobexiuuu</p>
        <nav aria-label="Điều hướng chính">
          @for (item of items; track item.path) {
            <a [routerLink]="item.path" routerLinkActive #r="routerLinkActive" [attr.aria-current]="r.isActive ? 'page' : null">
              <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                   stroke-linecap="round" stroke-linejoin="round" [innerHTML]="item.icon"></svg>{{ item.label }}</a>
          }
        </nav>
        <div class="user-block">
          <dbx-user-menu [name]="auth.user()?.fullName ?? ''" roleLabel="Học viên" />
        </div>
      </aside>
      <main><router-outlet /></main>
      <nav class="tabbar" aria-label="Điều hướng chính">
        @for (item of items; track item.path) {
          <a [routerLink]="item.path" routerLinkActive #t="routerLinkActive" [attr.aria-current]="t.isActive ? 'page' : null">
            <svg aria-hidden="true" width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="item.icon"></svg>{{ item.label }}</a>
        }
        <dbx-user-menu class="tab-user" [name]="auth.user()?.fullName ?? ''" roleLabel="Học viên" variant="tab" />
      </nav>
    </div>
  `,
  styles: `
    .root { min-height: 100vh; box-sizing: border-box; background: var(--bg); color: var(--ink); font-family: var(--font-body);
      display: flex; flex-direction: column; }
    .rail { display: none; }
    main { flex: 1; min-width: 0; width: 100%; max-width: 1160px; box-sizing: border-box; display: flex; flex-direction: column;
      gap: 20px; padding: 16px 20px 24px; }
    .tabbar { position: sticky; bottom: 0; margin-top: auto; border-top: 1px solid var(--line); background: var(--chrome);
      display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); padding: 6px 4px 14px; z-index: 2; }
    .tabbar a { text-decoration: none; display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 8px 0;
      font-size: 12px; color: var(--muted); }
    .tabbar a[aria-current='page'] { color: var(--primary); font-weight: 600; }
    @media (min-width: 880px) {
      .root { flex-direction: row; }
      .rail { flex: 0 0 240px; box-sizing: border-box; background: var(--chrome); border-right: 1px solid var(--line);
        padding: 28px 16px; display: flex; flex-direction: column; gap: 28px; }
      .tabbar { display: none; }
      main { padding: 40px 48px 56px; }
    }
    .sig { margin: 0 8px; font-family: var(--font-sig); font-size: 34px; color: var(--sig); line-height: 1; }
    .rail nav { display: flex; flex-direction: column; gap: 4px; }
    .rail nav a { text-decoration: none; display: flex; align-items: center; gap: 12px; padding: 12px; border-radius: 12px; font-size: 15px; }
    .rail nav a[aria-current='page'] { font-weight: 600; }
    .user-block { margin-top: auto; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClientShellComponent {
  protected readonly auth = inject(AuthService);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly icon = (svg: string) => this.sanitizer.bypassSecurityTrustHtml(svg);

  // @ADR-f11-hom-nay-lich-dinh-duong-009: route tiếng Việt (ADR-f01-p1-tai-khoan-hoc-vien-010)
  protected readonly items: NavItem[] = [
    { path: '/hom-nay', label: 'Hôm nay', icon: this.icon(ICONS.today) },
    { path: '/lich-tap', label: 'Lịch tập', icon: this.icon(ICONS.calendar) },
    { path: '/dinh-duong', label: 'Dinh dưỡng', icon: this.icon(ICONS.bowl) },
    { path: '/thuat-ngu', label: 'Thuật ngữ', icon: this.icon(ICONS.book) },
  ];
}
```

Run: `cd frontend && npx ng test client --watch=false --include="**/shell/client-shell.component.spec.ts"`
Expected: PASS.

- [ ] **Step 7: Test màn Hôm nay (đỏ)**

`frontend/projects/client/src/app/home/client-home.component.spec.ts` (thay toàn bộ):

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { MySession, MyToday } from '../plan/my-plan.models';
import { ClientHomeComponent } from './client-home.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const TODAY = '/api/client/me/today';

const push: MySession = {
  name: 'Push', date: '2026-11-30', origin: '2026-11-30', type: null, muscleGroups: 'Ngực + Vai + Tay sau', durationMinutes: 60, note: null,
  exercises: ['Incline Chest Press', 'Chest Press', '45° Incline Chest Fly', 'Lateral Raise'].map((name) => ({
    name, muscleGroup: 'Ngực', equipment: 'Máy', videoUrl: null, sets: 3, reps: '8-10', rir: '1-2', rpe: '8-9', restSeconds: 120, note: null,
  })),
  canMove: false, moveTargets: [],
};

const days = ['2026-11-30', '2026-12-01', '2026-12-02', '2026-12-03', '2026-12-04', '2026-12-05', '2026-12-06'];
const names = ['Push', 'Pull', null, 'Legs', null, 'Upper', null];

const running: MyToday = {
  today: '2026-11-30', greetingName: 'Quân',
  phase: {
    id: 'p1', name: 'Phase 1: PPL + Upper', status: 'Running', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 4,
    goal: 'Recomp', scheduleNote: 'Nghỉ Thứ 4 và Chủ nhật.', pausedSince: null, endedOn: null, weekNumber: 1,
  },
  upcoming: null,
  week: { number: 1, start: '2026-11-30', end: '2026-12-06', days: days.map((date, i) => ({ date, sessionName: names[i], isToday: i === 0, isPaused: false })) },
  session: push,
  targets: { steps: { kind: 'Range', from: 8000, to: 10000 }, sleep: null, water: { kind: 'Exact', from: 3, to: null }, salt: { kind: 'Exact', from: 5, to: null } },
  menu: { kcal: 2204, protein: 166 },
  nextSession: { name: 'Pull', date: '2026-12-01' },
};

const empty: MyToday = { ...running, phase: null, upcoming: null, week: null, session: null, targets: null, menu: null, nextSession: null };

describe('ClientHomeComponent', () => {
  async function setup(today: MyToday) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientHomeComponent);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne(TODAY).flush(today);
    await settle();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const text = (selector: string) => el.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();
    return { el, text };
  }

  // prototype HvHomNay: "Thứ Hai, 30/11", "Chào Quân, hôm nay tập Push", "Phase 1: PPL + Upper, tuần 1/4 (30/11–06/12)", dải 7 ngày, thẻ buổi hôm nay,
  // lời dặn, buổi kế tiếp "Pull, thứ ba 01/12"; không có "Bắt đầu ghi buổi tập" (F12)
  it('renders today like the prototype', async () => {
    const { el, text } = await setup(running);

    expect(text('.date')).toBe('Thứ Hai, 30/11');
    expect(text('h1')).toBe('Chào Quân, hôm nay tập Push');
    expect(text('.phase-line')).toBe('Phase 1: PPL + Upper, tuần 1/4 (30/11–06/12)');
    expect(text('#h-lt')).toBe('Lịch tuần 1');
    const strip = [...el.querySelectorAll('.strip li')].map((li) => li.textContent?.replace(/\s+/g, ' ').trim());
    expect(strip).toEqual(['T2 30 Push', 'T3 01 Pull', 'T4 02 Nghỉ', 'T5 03 Legs', 'T6 04 Nghỉ', 'T7 05 Upper', 'CN 06 Nghỉ']);
    expect(el.querySelector('.strip li.today')?.textContent).toContain('30');
    expect(text('.hero .count')).toBe('Buổi hôm nay, 4 bài');
    expect(text('.hero .name')).toBe('Push');
    expect(text('.hero .desc')).toBe('Mở đầu bằng Incline Chest Press, Chest Press, 45° Incline Chest Fly.');
    expect(el.textContent).not.toContain('Bắt đầu ghi buổi tập');
    expect(text('.coach-note .label')).toBe('Lời dặn của coach cho Phase 1: PPL + Upper');
    expect(text('.coach-note .body')).toBe('Nghỉ Thứ 4 và Chủ nhật.');
    expect(text('.aside h2')).toBe('Chỉ tiêu hôm nay');
    const targets = [...el.querySelectorAll('.target')].map((t) => t.textContent?.replace(/\s+/g, ' ').trim());
    expect(targets).toEqual(['Bước chân hôm nay Chỉ tiêu 8.000–10.000', 'Nước hôm nay Chỉ tiêu 3 lít', 'Muối hôm nay Chỉ tiêu 5 g']);
    expect(el.querySelector('[role="img"]')).toBeNull(); // không thanh tiến độ khi chưa có số liệu thực tế (F12)
    expect(text('.menu')).toBe('Thực đơn mỗi ngày 2.204 kcal, protein 166 g');
    expect(text('.next')).toBe('Buổi kế tiếp Pull, thứ ba 01/12');
  });

  it('says rest day when today has no session', async () => {
    const { el, text } = await setup({ ...running, session: null });

    expect(text('h1')).toBe('Chào Quân, hôm nay nghỉ');
    expect(el.querySelector('.hero')).toBeNull();
  });

  // tech-design §3 UI (suy ra): chưa có phase, đã lên lịch, chờ phase hiện tại, tạm dừng, đã kết thúc, quá ngày kết thúc dự kiến
  it('explains every phase state', async () => {
    expect((await setup(empty)).text('.state')).toBe('Coach đang chuẩn bị giáo án cho bạn.');
    TestBed.resetTestingModule();

    const scheduled = await setup({
      ...empty, phase: { ...running.phase!, name: 'Phase 3', status: 'Scheduled', startDate: '2026-12-08', weekNumber: null },
    });
    expect(scheduled.text('.state')).toBe('Phase 3 bắt đầu 08/12.');
    expect(scheduled.text('h1')).toBe('Chào Quân');
    TestBed.resetTestingModule();

    const waiting = await setup({ ...running, upcoming: { name: 'Phase 2', startDate: '2026-11-30', waitsForCurrent: true } });
    expect(waiting.text('.upcoming')).toBe('Phase 2 bắt đầu khi phase hiện tại kết thúc.');
    TestBed.resetTestingModule();

    const later = await setup({ ...running, upcoming: { name: 'Phase 2', startDate: '2026-12-28', waitsForCurrent: false } });
    expect(later.text('.upcoming')).toBe('Phase 2 bắt đầu 28/12.');
    TestBed.resetTestingModule();

    const paused = await setup({ ...running, phase: { ...running.phase!, status: 'Paused', pausedSince: '2026-11-30' }, session: null, nextSession: null });
    expect(paused.text('.state')).toBe('Phase 1: PPL + Upper đang tạm dừng từ 30/11.');
    expect(paused.text('h1')).toBe('Chào Quân');
    TestBed.resetTestingModule();

    const ended = await setup({ ...running, phase: { ...running.phase!, status: 'Ended', endedOn: '2026-11-29', weekNumber: null }, week: null, session: null, nextSession: null });
    expect(ended.text('.state')).toBe('Phase 1: PPL + Upper đã kết thúc ngày 29/11.');
    TestBed.resetTestingModule();

    const overdue = await setup({ ...running, today: '2026-12-28', phase: { ...running.phase!, weekNumber: null } });
    expect(overdue.text('.phase-line')).toBe('Phase 1: PPL + Upper, đã qua ngày kết thúc dự kiến 27/12');
  });

  it('reports a load failure', async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientHomeComponent);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne(TODAY).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain('Không tải được trang hôm nay');
  });
});
```

Run: `cd frontend && npx ng test client --watch=false --include="**/home/client-home.component.spec.ts"`
Expected: FAIL — component cũ không gọi API, không có `.date` đúng định dạng / `.strip`.

- [ ] **Step 8: Màn Hôm nay**

`frontend/projects/client/src/app/home/client-home.component.ts` (thay toàn bộ):

```ts
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { MyPlanApi } from '../plan/my-plan.api';
import { MyToday } from '../plan/my-plan.models';
import { TargetField, ddMM, formatNumber, targetText, weekRange, weekdayLong, weekdayShort } from '../plan/plan-format';

interface TargetCard {
  title: string;
  text: string;
}

const TARGET_TITLE: Record<Exclude<TargetField, 'sleep'>, string> = {
  steps: 'Bước chân hôm nay',
  water: 'Nước hôm nay', // (suy ra) — prototype chỉ có thẻ bước
  salt: 'Muối hôm nay', // (suy ra)
};

/**
 * Prototype HvHomNay (`.kv/sdd/f11-prototype-HvHomNay.txt`) — @ADR-f11-hom-nay-lich-dinh-duong-009 `/hom-nay`. Gọi đúng một API
 * (NFR-f11-hom-nay-lich-dinh-duong-004). Mọi quyết định (phase hiện tại, buổi hôm nay theo phiên bản, buổi kế tiếp) ở server; màn chỉ trình bày.
 * Bỏ so với prototype (F12): nút "Bắt đầu ghi buổi tập", nhóm "Việc còn thiếu", số bước thực tế + thanh tiến độ.
 */
@Component({
  selector: 'app-client-home',
  imports: [RouterLink],
  templateUrl: './client-home.component.html',
  styleUrl: './client-home.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClientHomeComponent implements OnInit {
  private readonly api = inject(MyPlanApi);

  protected readonly data = signal<MyToday | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly ddMM = ddMM;
  protected readonly weekdayShort = weekdayShort;

  protected readonly dateLine = computed(() => {
    const d = this.data();
    return d ? `${weekdayLong(d.today)}, ${ddMM(d.today)}` : '';
  });

  /** "Chào Quân, hôm nay tập Push" / "…, hôm nay nghỉ" (phase Đang chạy, không có buổi) / "Chào Quân". */
  protected readonly greeting = computed(() => {
    const d = this.data();
    if (!d) return '';
    const hello = `Chào ${d.greetingName}`;
    if (d.session) return `${hello}, hôm nay tập ${d.session.name}`;
    return d.phase?.status === 'Running' ? `${hello}, hôm nay nghỉ` : hello;
  });

  /** Dòng phase cạnh lời chào — chỉ phase Đang chạy (prototype); quá ngày kết thúc dự kiến *(suy ra)*. */
  protected readonly phaseLine = computed(() => {
    const d = this.data();
    const p = d?.phase;
    if (!d || !p || p.status !== 'Running') return null;
    if (p.weekNumber !== null && d.week) return { name: p.name, rest: `, tuần ${p.weekNumber}/${p.weeks} (${weekRange(d.week.start, d.week.end)})` };
    if (d.today > p.endDate) return { name: p.name, rest: `, đã qua ngày kết thúc dự kiến ${ddMM(p.endDate)}` };
    return { name: p.name, rest: '' };
  });

  /** Câu trạng thái *(suy ra — tech-design §3 UI)*. */
  protected readonly state = computed(() => {
    const d = this.data();
    if (!d) return null;
    const p = d.phase;
    if (!p) return 'Coach đang chuẩn bị giáo án cho bạn.';
    if (p.status === 'Scheduled') return `${p.name} bắt đầu ${ddMM(p.startDate)}.`;
    if (p.status === 'Paused' && p.pausedSince) return `${p.name} đang tạm dừng từ ${ddMM(p.pausedSince)}.`;
    if (p.status === 'Ended' && p.endedOn) return `${p.name} đã kết thúc ngày ${ddMM(p.endedOn)}.`;
    return null;
  });

  /** Phase Đã lên lịch tiếp theo khi đã có phase hiện tại (BR-f11-hom-nay-lich-dinh-duong-002). */
  protected readonly upcoming = computed(() => {
    const u = this.data()?.upcoming;
    if (!u) return null;
    return u.waitsForCurrent ? `${u.name} bắt đầu khi phase hiện tại kết thúc.` : `${u.name} bắt đầu ${ddMM(u.startDate)}.`;
  });

  /** "Mở đầu bằng A, B, C." khi buổi không có ghi chú (prototype dùng 3 bài đầu). */
  protected readonly sessionText = computed(() => {
    const s = this.data()?.session;
    if (!s) return '';
    if (s.note) return s.note;
    const first = s.exercises.slice(0, 3).map((e) => e.name);
    return first.length ? `Mở đầu bằng ${first.join(', ')}.` : '';
  });

  protected readonly targets = computed<TargetCard[]>(() => {
    const t = this.data()?.targets;
    if (!t) return [];
    return (['steps', 'water', 'salt'] as const)
      .filter((k) => t[k])
      .map((k) => ({ title: TARGET_TITLE[k], text: `Chỉ tiêu ${targetText(k, t[k])}` }));
  });

  protected readonly menuText = computed(() => {
    const m = this.data()?.menu;
    return m ? `${formatNumber(m.kcal)} kcal, protein ${formatNumber(m.protein)} g` : null;
  });

  /** Prototype: "Pull, thứ ba 01/12" (thứ viết thường). */
  protected readonly nextText = computed(() => {
    const n = this.data()?.nextSession;
    return n ? `${n.name}, ${weekdayLong(n.date).toLowerCase()} ${ddMM(n.date)}` : null;
  });

  protected readonly stripColumns = computed(() => `repeat(${this.data()?.week?.days.length ?? 7}, minmax(0, 1fr))`);

  ngOnInit(): void {
    void this.load();
  }

  private async load(): Promise<void> {
    try {
      this.data.set(await firstValueFrom(this.api.today()));
      this.loadFailed.set(false);
    } catch {
      this.loadFailed.set(true);
    }
  }
}
```

`frontend/projects/client/src/app/home/client-home.component.html`:

```html
@if (loadFailed()) {
  <p class="state" role="alert">Không tải được trang hôm nay. Thử tải lại trang.</p>
}
@if (data(); as d) {
  <header class="head">
    <div>
      <p class="date">{{ dateLine() }}</p>
      <h1>{{ greeting() }}</h1>
    </div>
    @if (phaseLine(); as line) {
      <p class="phase-line"><strong>{{ line.name }}</strong>{{ line.rest }}</p>
    }
  </header>

  @if (state(); as message) {
    <p class="state">{{ message }}</p>
  }
  @if (upcoming(); as message) {
    <p class="upcoming">{{ message }}</p>
  }

  @if (d.phase && d.phase.status !== 'Scheduled') {
    <div class="cols">
      <div class="main-col">
        @if (d.week; as week) {
          <section aria-labelledby="h-lt" class="week">
            <div class="week-head">
              <h2 id="h-lt">Lịch tuần {{ week.number }}</h2>
              <a routerLink="/lich-tap">Xem giáo án</a>
            </div>
            <ol class="strip" [style.grid-template-columns]="stripColumns()">
              @for (day of week.days; track day.date) {
                <li [class.today]="day.isToday">
                  <span class="dow">{{ weekdayShort(day.date) }}</span>
                  <span class="num">{{ ddMM(day.date).slice(0, 2) }}</span>
                  <span class="label">{{ day.sessionName ?? (day.isPaused ? 'Tạm dừng' : 'Nghỉ') }}</span>
                  <span aria-hidden="true" class="dot"></span>
                </li>
              }
            </ol>
          </section>
        }

        @if (d.session; as s) {
          <section class="hero" aria-label="Buổi hôm nay">
            <span class="count">Buổi hôm nay, {{ s.exercises.length }} bài</span>
            <span class="name">{{ s.name }}</span>
            @if (sessionText()) {
              <span class="desc">{{ sessionText() }}</span>
            }
          </section>
        }

        @if (d.phase.scheduleNote) {
          <div class="coach-note">
            <span class="label">Lời dặn của coach cho {{ d.phase.name }}</span>
            <span class="body">{{ d.phase.scheduleNote }}</span>
            <a routerLink="/lich-tap">Xem lịch cả phase</a>
          </div>
        }
      </div>

      <div class="aside">
        @if (targets().length) {
          <!-- (suy ra) prototype "Việc còn thiếu" để F12; F11 chỉ có chỉ tiêu hôm nay -->
          <h2>Chỉ tiêu hôm nay</h2>
          @for (t of targets(); track t.title) {
            <div class="target">
              <span class="t-title">{{ t.title }}</span><span class="t-target">{{ t.text }}</span>
            </div>
          }
        }
        @if (menuText(); as menu) {
          <a class="menu" routerLink="/dinh-duong">
            <span class="grow"><span class="small">Thực đơn mỗi ngày</span><span class="strong">{{ menu }}</span></span>
            <span class="chev"><svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round"><path d="M9 6l6 6-6 6"></path></svg></span>
          </a>
        }
        @if (nextText(); as next) {
          <a class="next" routerLink="/lich-tap">
            <span class="small">Buổi kế tiếp</span>
            <span class="strong">{{ next }}</span>
          </a>
        }
      </div>
    </div>
  }
}
```

`frontend/projects/client/src/app/home/client-home.component.scss` (giá trị chép nguyên văn inline style của HvHomNay; khối `.state`/`.upcoming` *(suy ra)* theo thẻ `.target`):

```scss
:host { display: contents; }

.head { display: flex; flex-wrap: wrap; align-items: flex-end; justify-content: space-between; gap: 12px; }
.date { margin: 0; font-size: 14px; color: var(--muted); }
h1 { margin: 0; font-family: var(--font-head); font-weight: 800; line-height: 1; letter-spacing: -.01em; font-size: 38px; }
.phase-line { margin: 0; font-size: 14px; color: var(--ink2); }
.phase-line strong { color: var(--ink); }

// (suy ra) câu trạng thái / phase sắp tới
.state, .upcoming { margin: 0; background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px;
  font-size: 15px; line-height: 1.55; color: var(--ink); }

.cols { display: grid; align-items: start; gap: 20px; grid-template-columns: minmax(0, 1fr); }
.main-col { display: flex; flex-direction: column; gap: 20px; min-width: 0; }

.week { display: flex; flex-direction: column; gap: 10px; }
.week-head { display: flex; justify-content: space-between; align-items: baseline; }
.week-head h2 { margin: 0; font-size: 15px; font-weight: 600; }
.week-head a { font-size: 14px; }
.strip { margin: 0; padding: 0; list-style: none; display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 6px; }
.strip li { display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 10px 2px; border-radius: 14px;
  background: var(--surface); box-shadow: inset 0 0 0 1px var(--line); }
.strip li.today { background: var(--primary); color: var(--onPrimary); box-shadow: none; }
.strip .dow { font-size: 11px; color: var(--muted); }
.strip .num { font-family: var(--font-head); font-weight: 700; font-size: 23px; line-height: 1; font-variant-numeric: tabular-nums; }
.strip .label { font-size: 11px; line-height: 1.2; text-align: center; }
.strip .dot { width: 6px; height: 6px; border-radius: 50%; background: transparent; }

.hero { background: var(--primary); color: var(--onPrimary); border-radius: 12px; padding: 24px; display: flex; flex-direction: column; gap: 12px; }
.hero .count { font-size: 14px; font-weight: 600; }
.hero .name { font-family: var(--font-head); font-weight: 800; font-size: 41px; line-height: 1; }
.hero .desc { font-size: 15px; line-height: 1.55; max-width: 52ch; }

.coach-note { background: var(--soft); border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column; gap: 4px; }
.coach-note .label { font-size: 13px; color: var(--navInk); font-weight: 600; }
.coach-note .body { font-size: 15px; line-height: 1.55; }
.coach-note a { font-size: 14px; font-weight: 600; margin-top: 4px; }

.aside { display: flex; flex-direction: column; gap: 10px; min-width: 0; }
.aside h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
.target { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex;
  justify-content: space-between; align-items: baseline; gap: 8px; }
.t-title { font-weight: 600; font-size: 15px; }
.t-target { font-size: 13px; color: var(--muted); }

.menu { text-decoration: none; color: var(--ink); background: var(--surface); border: 1px solid var(--line); border-radius: 12px;
  padding: 16px 18px; display: flex; align-items: center; gap: 12px; }
.menu .grow { flex: 1; }
.small { display: block; font-size: 13px; color: var(--muted); }
.strong { display: block; font-weight: 600; font-size: 15px; }
.chev { color: var(--muted); display: inline-flex; }

.next { text-decoration: none; color: var(--ink); border: 1px dashed var(--dashed); border-radius: 12px; padding: 14px 18px;
  display: flex; flex-direction: column; gap: 2px; }

@media (min-width: 880px) {
  h1 { font-size: 54px; }
  .cols { gap: 28px; grid-template-columns: minmax(0, 1.25fr) minmax(0, 1fr); }
}
```

`frontend/projects/client/src/app/app.routes.ts` — bỏ import `ClientHomeComponent` (eager), route `hom-nay` thành lazy:

```ts
import { Routes } from '@angular/router';
import {
  ActivatePageComponent, ForgotPasswordPageComponent, LoginPageComponent, ResetPasswordPageComponent,
  activationGuard, authGuard, guestGuard,
} from '@coaching/shared';
import { ClientShellComponent } from './shell/client-shell.component';

// @ADR-f01-p1-tai-khoan-hoc-vien-010: route tiếng Việt; mã kích hoạt chỉ trong bộ nhớ, token đặt lại nằm sau '#t='.
// /dat-lai-mat-khau không dùng guestGuard: học viên đang đăng nhập trên máy này vẫn đặt lại được (phiên bị xoá sau khi lưu).
// @ADR-f11-hom-nay-lich-dinh-duong-009: màn học viên lazy theo route; /lich-tap (Task 10), /dinh-duong, /thuat-ngu (Task 11).
export const routes: Routes = [
  { path: 'login', component: LoginPageComponent, canActivate: [guestGuard], title: 'Đăng nhập — Duobexiuuu Coaching' },
  { path: 'kich-hoat', component: ActivatePageComponent, canActivate: [guestGuard, activationGuard], title: 'Kích hoạt tài khoản — Duobexiuuu Coaching' },
  { path: 'quen-mat-khau', component: ForgotPasswordPageComponent, canActivate: [guestGuard], title: 'Quên mật khẩu — Duobexiuuu Coaching' },
  { path: 'dat-lai-mat-khau', component: ResetPasswordPageComponent, title: 'Đặt lại mật khẩu — Duobexiuuu Coaching' },
  {
    path: '',
    component: ClientShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'hom-nay' },
      {
        path: 'hom-nay',
        loadComponent: () => import('./home/client-home.component').then((m) => m.ClientHomeComponent),
        title: 'Hôm nay — Duobexiuuu Coaching',
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
```

Run: `cd frontend && npx ng test client --watch=false --include="**/home/client-home.component.spec.ts"`
Expected: PASS (4 test).

- [ ] **Step 9: Chạy toàn bộ client + build**

Run: `cd frontend && npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client && npx ng test admin --watch=false --include="**/shell/*.spec.ts"`
Expected: PASS, build xanh (admin shell vẫn xanh sau khi thêm icon vào `shared`).

- [ ] **Step 10: So trực quan với prototype (390px và 1280px)**

Trên compose (`docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait`), đăng nhập học viên có phase Đang chạy bắt đầu thứ Hai tuần này (dựng bằng web admin: tạo hồ sơ, soạn phase lịch Push/Pull/Legs/Upper như `__CLIENT__` của prototype, phát hành ngay). Mở `http://localhost:4300/hom-nay` cạnh `docs/duobexiuuu-coaching-design.html` (trang "Hôm nay") ở 390px và 1280px; so: lời chào 38px/54px, dòng phase, dải 7 ngày (ô hôm nay nền primary, bo 14px), thẻ buổi hôm nay (padding 24px, tên 41px), thẻ lời dặn nền `--soft`, cột phải (tiêu đề 24px, thẻ bo 12px, thẻ "Buổi kế tiếp" viền dashed), rail tối 240px / tab bar 5 cột. Khác biệt có chủ đích: không có nút "Bắt đầu ghi buổi tập", "Check-in hôm nay", mục "Tiến độ", nhóm "Việc còn thiếu" (F12); tiêu đề cột phải "Chỉ tiêu hôm nay" (tech-design OQ-01). Sửa SCSS tới khi khớp phần còn lại.

- [ ] **Step 11: Commit**

```bash
git add frontend/projects/shared/src/lib/ui/icons.ts \
  frontend/projects/client/src/app/plan/my-plan.models.ts frontend/projects/client/src/app/plan/my-plan.api.ts \
  frontend/projects/client/src/app/plan/my-plan.api.spec.ts frontend/projects/client/src/app/plan/plan-format.ts \
  frontend/projects/client/src/app/plan/plan-format.spec.ts \
  frontend/projects/client/src/app/shell/client-shell.component.ts frontend/projects/client/src/app/shell/client-shell.component.spec.ts \
  frontend/projects/client/src/app/home/client-home.component.ts frontend/projects/client/src/app/home/client-home.component.html \
  frontend/projects/client/src/app/home/client-home.component.scss frontend/projects/client/src/app/home/client-home.component.spec.ts \
  frontend/projects/client/src/app/app.routes.ts
git commit -m "feat(client-web): F11 T9 shell 4 mục, API học viên và màn Hôm nay

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---
### Task 10: [UI] Màn HvLich "Lịch và giáo án" (`/lich-tap`) — chọn tuần, chi tiết buổi, dời buổi + e2e `@web`

**Files:**
- Create: `frontend/projects/client/src/app/schedule/schedule.models.ts`, `schedule.models.spec.ts`
- Create: `frontend/projects/client/src/app/schedule/schedule-page.component.ts`, `.html`, `.scss`, `.spec.ts`
- Modify: `frontend/projects/client/src/app/app.routes.ts` (route `lich-tap`)
- Modify: `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` (thêm MỘT scenario `@web` "Học viên dời buổi trên lịch tập" dưới Rule `@BR-f11-hom-nay-lich-dinh-duong-011` — ngoại lệ duy nhất được thêm vào living doc, Global Constraints)
- Create: `frontend/e2e/steps/student-plan.steps.ts`
- Modify: `frontend/e2e/support/world.ts` (trường `studentPlan`)

**Interfaces:**
- Consumes: Task 5 `GET /api/client/me/phases/{phaseId}/weeks/{week}` → `MyWeekDto`; Task 6 `POST /api/client/me/phases/{phaseId}/session-moves` `{from, to}` → 204, lỗi ProblemDetails (`title` = message tiếng Việt, `code`); Task 4 `GET /api/client/me/today` → `MyTodayDto` (phase hiện tại, `weekNumber`, `targets`); Task 9 `MyPlanApi.today()/week()/move()`, interface `MyToday, MyPhase, MyWeek, MyDay, MySession, MyExercise, MyTarget` (`plan/my-plan.models.ts`), `ddMM`, `weekdayLong`, `weekdayShort`, `doseText`, `targetText(kind: TargetField, t: MyTarget | null)` ("8.000–10.000", "3 lít", "5 g", "Từ 7 giờ"; null → "") (`plan/plan-format.ts`); shell đã có mục "Lịch tập" → `/lich-tap`.
- Produces:
  ```ts
  // schedule/schedule.models.ts
  export type DayBadge = 'today' | 'todo' | 'rest' | 'paused';
  export const BADGE_TEXT: Record<DayBadge, string>;
  export const REST_META: string;                                   // 'Nghỉ, đi bộ đủ số bước' (prototype __CLIENT__.restDay)
  export function phaseLine(p: MyPhase): string;
  export function weekStartOf(p: MyPhase, n: number): string;       // yyyy-MM-dd
  export function weekChipLabel(p: MyPhase, n: number, current: number | null): string;
  export function dayBadge(d: MyDay): DayBadge;
  export function dayName(d: MyDay): string;
  export function dayMeta(d: MyDay): string;
  export function sessionWhen(s: MySession, week: number): string;
  export function gearLine(s: MySession): string;
  export function movedFromText(s: MySession): string | null;
  export function moveOptionLabel(iso: string): string;
  export function restDayText(steps: MyTarget | null, water: MyTarget | null): string;
  export function defaultDay(days: MyDay[]): string | null;
  export function initialWeek(p: MyPhase, requested: string | undefined): number;
  // schedule/schedule-page.component.ts: SchedulePageComponent (input tuan — query ?tuan=)
  // route: /lich-tap (lazy)
  ```

**Owns:** — (UI; dùng chung các id của Task 1, 3, 5, 6 — comment `// @BR-…` tại chỗ hiển thị)

- [ ] **Step 1: Test hàm định dạng màn lịch (đỏ)**

`frontend/projects/client/src/app/schedule/schedule.models.spec.ts`:

```ts
import { describe, expect, it } from 'vitest';
import { MyDay, MyPhase, MySession } from '../plan/my-plan.models';
import {
  dayBadge, dayMeta, dayName, defaultDay, gearLine, initialWeek, moveOptionLabel, movedFromText, phaseLine, restDayText, sessionWhen, weekChipLabel,
} from './schedule.models';

export const PHASE: MyPhase = {
  id: 'p1', name: 'Phase 1: PPL + Upper', status: 'Running', startDate: '2026-11-30', endDate: '2026-12-27', weeks: 4, sessionsPerWeek: 4,
  goal: 'Recomp · giảm mỡ, tăng cơ', scheduleNote: 'Nghỉ Thứ 4 và Chủ nhật.', pausedSince: null, endedOn: null, weekNumber: 1,
};

export const PUSH: MySession = {
  name: 'Push', date: '2026-11-30', origin: '2026-11-30', type: null, muscleGroups: 'Ngực + Vai + Tay sau', durationMinutes: 60, note: null,
  exercises: [
    { name: 'Incline Chest Press', muscleGroup: 'Ngực', equipment: 'Machine', videoUrl: 'https://youtu.be/a', sets: 3, reps: '8-10', rir: '1-2',
      rpe: '8-9', restSeconds: 120, note: 'Ngồi sát lưng ghế' },
    { name: 'Cable Fly', muscleGroup: 'Ngực', equipment: 'Cable', videoUrl: null, sets: 3, reps: '12-15', rir: '1', rpe: '9', restSeconds: 90,
      note: null },
    { name: 'Chest Press', muscleGroup: 'Ngực', equipment: 'Machine', videoUrl: null, sets: 3, reps: '8-10', rir: '1-2', rpe: '8-9',
      restSeconds: 120, note: null },
  ],
  canMove: true, moveTargets: ['2026-12-02', '2026-12-04'],
};

const day = (date: string, over: Partial<MyDay> = {}): MyDay => ({ date, isToday: false, isPaused: false, sessions: [], ...over });

describe('schedule.models', () => {
  // prototype HvLich: "Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần. Mục tiêu: Recomp · giảm mỡ, tăng cơ."
  it('formats the phase line like the prototype', () => {
    expect(phaseLine(PHASE)).toBe('Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần. Mục tiêu: Recomp · giảm mỡ, tăng cơ.');
    expect(phaseLine({ ...PHASE, goal: null })).toBe('Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần.');
  });

  // prototype: "Tuần 1 (30/11), hiện tại", "Tuần 2 (07/12)"
  it('labels week chips with their start date and marks the current week', () => {
    expect(weekChipLabel(PHASE, 1, 1)).toBe('Tuần 1 (30/11), hiện tại');
    expect(weekChipLabel(PHASE, 2, 1)).toBe('Tuần 2 (07/12)');
  });

  // prototype: nhãn Hôm nay / Chưa tập / Nghỉ; *(suy ra)* Tạm dừng cho ngày dừng (@BR-f11-hom-nay-lich-dinh-duong-007)
  it('derives day badge, name and meta', () => {
    expect(dayBadge(day('2026-11-30', { isToday: true, sessions: [PUSH] }))).toBe('today');
    expect(dayBadge(day('2026-12-01', { sessions: [PUSH] }))).toBe('todo');
    expect(dayBadge(day('2026-12-02'))).toBe('rest');
    expect(dayBadge(day('2026-12-04', { isPaused: true }))).toBe('paused');
    expect(dayName(day('2026-11-30', { sessions: [PUSH] }))).toBe('Push');
    expect(dayName(day('2026-12-02'))).toBe('Nghỉ');
    expect(dayName(day('2026-12-04', { isPaused: true }))).toBe('Tạm dừng');
    expect(dayMeta(day('2026-11-30', { sessions: [PUSH] }))).toBe('3 bài, Ngực + Vai + Tay sau');
    expect(dayMeta(day('2026-12-02'))).toBe('Nghỉ, đi bộ đủ số bước');
  });

  // prototype: "Thứ Hai 30/11, tuần 1", "Ngực + Vai + Tay sau. Dụng cụ: Machine, Cable"
  it('formats the session header lines', () => {
    expect(sessionWhen(PUSH, 1)).toBe('Thứ Hai 30/11, tuần 1');
    expect(gearLine(PUSH)).toBe('Ngực + Vai + Tay sau. Dụng cụ: Machine, Cable');
    expect(gearLine({ ...PUSH, muscleGroups: null })).toBe('Dụng cụ: Machine, Cable');
    expect(movedFromText(PUSH)).toBeNull();
    // @BR-f11-hom-nay-lich-dinh-duong-006 *(suy ra)*: buổi đã dời cho biết ngày gốc
    expect(movedFromText({ ...PUSH, date: '2026-12-02' })).toBe('Dời từ Thứ Hai 30/11');
  });

  // prototype: option "Thứ Tư 02/12 (đang nghỉ)"; ngày nghỉ "Ngày nghỉ. Đi bộ đủ 8.000–10.000 bước, uống 3 lít nước, ăn theo thực đơn như ngày tập."
  it('formats move options and the rest-day text', () => {
    expect(moveOptionLabel('2026-12-02')).toBe('Thứ Tư 02/12 (đang nghỉ)');
    expect(restDayText({ kind: 'Range', from: 8000, to: 10000 }, { kind: 'Exact', from: 3, to: null }))
      .toBe('Ngày nghỉ. Đi bộ đủ 8.000–10.000 bước, uống 3 lít nước, ăn theo thực đơn như ngày tập.');
    expect(restDayText(null, null)).toBe('Ngày nghỉ. Ăn theo thực đơn như ngày tập.');
  });

  it('picks today, else the first training day, as the default day', () => {
    expect(defaultDay([day('2026-11-30', { sessions: [PUSH] }), day('2026-12-01', { isToday: true })])).toBe('2026-12-01');
    expect(defaultDay([day('2026-12-06'), day('2026-12-07', { sessions: [PUSH] })])).toBe('2026-12-07');
    expect(defaultDay([])).toBeNull();
  });

  it('starts on the requested week, else the current week, else week 1 (ended phase: last week)', () => {
    expect(initialWeek(PHASE, '3')).toBe(3);
    expect(initialWeek(PHASE, '9')).toBe(1);
    expect(initialWeek({ ...PHASE, weekNumber: 2 }, undefined)).toBe(2);
    expect(initialWeek({ ...PHASE, weekNumber: null, status: 'Ended' }, undefined)).toBe(4);
  });
});
```

- [ ] **Step 2: Chạy test, xác nhận đỏ**

Run: `cd frontend && npx ng test client --watch=false --include="**/schedule/schedule.models.spec.ts"`
Expected: FAIL — `Cannot find module './schedule.models'`.

- [ ] **Step 3: Viết `schedule.models.ts`**

`frontend/projects/client/src/app/schedule/schedule.models.ts`:

```ts
import { MyDay, MyPhase, MySession, MyTarget } from '../plan/my-plan.models';
import { ddMM, targetText, weekdayLong } from '../plan/plan-format';

export type DayBadge = 'today' | 'todo' | 'rest' | 'paused';

// prototype HvLich BADGE; 'paused' *(suy ra)* — @BR-f11-hom-nay-lich-dinh-duong-007
export const BADGE_TEXT: Record<DayBadge, string> = { today: 'Hôm nay', todo: 'Chưa tập', rest: 'Nghỉ', paused: 'Tạm dừng' };

/** prototype `window.__CLIENT__.restDay` — dòng phụ của ngày nghỉ trong danh sách ngày. */
export const REST_META = 'Nghỉ, đi bộ đủ số bước';

function addDays(iso: string, days: number): string {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10);
}

/** prototype: "Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần. Mục tiêu: …" */
export function phaseLine(p: MyPhase): string {
  const base = `${p.name}, ${ddMM(p.startDate)}–${ddMM(p.endDate)}. ${p.sessionsPerWeek} buổi mỗi tuần.`;
  return p.goal ? `${base} Mục tiêu: ${p.goal}.` : base;
}

/** Ngày đầu tuần n để gắn nhãn chip *(suy ra: nhãn chưa tính ngày tạm dừng; mốc tuần thật lấy từ API tuần)*. */
export function weekStartOf(p: MyPhase, n: number): string {
  return addDays(p.startDate, 7 * (n - 1));
}

/** prototype: "Tuần 1 (30/11), hiện tại". */
export function weekChipLabel(p: MyPhase, n: number, current: number | null): string {
  return `Tuần ${n} (${ddMM(weekStartOf(p, n))})${n === current ? ', hiện tại' : ''}`;
}

export function dayBadge(d: MyDay): DayBadge {
  if (d.isPaused) return 'paused';
  if (d.sessions.length === 0) return 'rest';
  return d.isToday ? 'today' : 'todo';
}

/** Tên ngày: các buổi (hai buổi chỉ khi coach đổi lịch sau khi dời — tech-design §7), "Tạm dừng", "Nghỉ". */
export function dayName(d: MyDay): string {
  if (d.isPaused) return 'Tạm dừng';
  return d.sessions.length ? d.sessions.map((s) => s.name).join(' + ') : 'Nghỉ';
}

/** prototype: "7 bài, Ngực + Vai + Tay sau" / restDay. */
export function dayMeta(d: MyDay): string {
  if (d.isPaused) return 'Phase đang tạm dừng'; // *(suy ra)*
  if (d.sessions.length === 0) return REST_META;
  const s = d.sessions[0];
  return s.muscleGroups ? `${s.exercises.length} bài, ${s.muscleGroups}` : `${s.exercises.length} bài`;
}

/** prototype: "Thứ Hai 30/11, tuần 1". */
export function sessionWhen(s: MySession, week: number): string {
  return `${weekdayLong(s.date)} ${ddMM(s.date)}, tuần ${week}`;
}

/** prototype: "{nhóm cơ}. Dụng cụ: {dụng cụ không lặp}". */
export function gearLine(s: MySession): string {
  const gear = [...new Set(s.exercises.map((e) => e.equipment))].join(', ');
  return s.muscleGroups ? `${s.muscleGroups}. Dụng cụ: ${gear}` : `Dụng cụ: ${gear}`;
}

/** @BR-f11-hom-nay-lich-dinh-duong-006 *(suy ra)*: buổi đã dời cho biết ngày gốc. */
export function movedFromText(s: MySession): string | null {
  return s.origin === s.date ? null : `Dời từ ${weekdayLong(s.origin)} ${ddMM(s.origin)}`;
}

/** prototype: option "Thứ Tư 02/12 (đang nghỉ)". */
export function moveOptionLabel(iso: string): string {
  return `${weekdayLong(iso)} ${ddMM(iso)} (đang nghỉ)`;
}

/** prototype: "Ngày nghỉ. Đi bộ đủ 8.000–10.000 bước, uống 3 lít nước, ăn theo thực đơn như ngày tập." — vế thiếu chỉ tiêu thì bỏ. */
export function restDayText(steps: MyTarget | null, water: MyTarget | null): string {
  const parts: string[] = [];
  const s = targetText('steps', steps).replace(/^Từ /, 'từ '); // "8.000–10.000" | "từ 8.000"
  const w = targetText('water', water).replace(/^Từ /, 'từ '); // "3 lít"
  if (s) parts.push(`đi bộ đủ ${s} bước`);
  if (w) parts.push(`uống ${w} nước`);
  parts.push('ăn theo thực đơn như ngày tập');
  const sentence = parts.join(', ');
  return `Ngày nghỉ. ${sentence.charAt(0).toUpperCase()}${sentence.slice(1)}.`;
}

/** Ngày chọn sẵn: hôm nay (nếu trong tuần), không thì ngày tập đầu tiên, không thì ngày đầu. */
export function defaultDay(days: MyDay[]): string | null {
  return (days.find((d) => d.isToday) ?? days.find((d) => d.sessions.length > 0) ?? days[0])?.date ?? null;
}

/** ?tuan= hợp lệ (1…số tuần) → tuần đó; không thì tuần của hôm nay; phase Đã kết thúc → tuần cuối; còn lại tuần 1. */
export function initialWeek(p: MyPhase, requested: string | undefined): number {
  const n = Number(requested);
  if (Number.isInteger(n) && n >= 1 && n <= p.weeks) return n;
  if (p.weekNumber != null) return p.weekNumber;
  return p.status === 'Ended' ? p.weeks : 1;
}
```

- [ ] **Step 4: Chạy test, xác nhận xanh**

Run: `cd frontend && npx ng test client --watch=false --include="**/schedule/schedule.models.spec.ts"`
Expected: PASS (7 test).

- [ ] **Step 5: Test component màn lịch (đỏ)**

`frontend/projects/client/src/app/schedule/schedule-page.component.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { MyDay, MyToday, MyWeek } from '../plan/my-plan.models';
import { SchedulePageComponent } from './schedule-page.component';
import { PHASE, PUSH } from './schedule.models.spec';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const TODAY = '/api/client/me/today';
const WEEK1 = '/api/client/me/phases/p1/weeks/1';
const MOVES = '/api/client/me/phases/p1/session-moves';

const today: MyToday = {
  today: '2026-11-30', greetingName: 'Quân', phase: PHASE, upcoming: null, week: null, session: null,
  targets: { steps: { kind: 'Range', from: 8000, to: 10000 }, sleep: null, water: { kind: 'Exact', from: 3, to: null }, salt: null },
  menu: null, nextSession: null,
};

const day = (date: string, over: Partial<MyDay> = {}): MyDay => ({ date, isToday: false, isPaused: false, sessions: [], ...over });

const week: MyWeek = {
  phase: PHASE, number: 1, start: '2026-11-30', end: '2026-12-06',
  days: [
    day('2026-11-30', { isToday: true, sessions: [PUSH] }),
    day('2026-12-01', { sessions: [{ ...PUSH, name: 'Pull', date: '2026-12-01', origin: '2026-12-01', canMove: true, moveTargets: ['2026-12-02'] }] }),
    day('2026-12-02'), day('2026-12-03'), day('2026-12-04'), day('2026-12-05'), day('2026-12-06'),
  ],
};

describe('SchedulePageComponent', () => {
  async function setup(todayBody: MyToday = today, tuan?: string) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(SchedulePageComponent);
    if (tuan) fixture.componentRef.setInput('tuan', tuan);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(TODAY).flush(todayBody);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    return { fixture, http, el, render };
  }

  // prototype HvLich: tiêu đề, dòng phase, chip tuần, danh sách ngày, chi tiết buổi hôm nay
  it('renders the week like the prototype with today selected', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush(week);
    await render();

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Lịch và giáo án');
    expect(el.querySelector('header p')?.textContent?.trim())
      .toBe('Phase 1: PPL + Upper, 30/11–27/12. 4 buổi mỗi tuần. Mục tiêu: Recomp · giảm mỡ, tăng cơ.');
    const chips = [...el.querySelectorAll('[role="tab"]')].map((c) => c.textContent?.trim());
    expect(chips).toEqual(['Tuần 1 (30/11), hiện tại', 'Tuần 2 (07/12)', 'Tuần 3 (14/12)', 'Tuần 4 (21/12)']);
    expect(el.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim()).toBe('Tuần 1 (30/11), hiện tại');
    const days = el.querySelectorAll('ol.days > li');
    expect(days.length).toBe(7);
    expect(days[0].textContent).toContain('T2');
    expect(days[0].textContent).toContain('Hôm nay');
    expect(days[2].textContent).toContain('Nghỉ, đi bộ đủ số bước');
    expect(el.querySelector('ol.days button[aria-pressed="true"]')?.textContent).toContain('Push');
    expect(el.querySelector('.when')?.textContent?.trim()).toBe('Thứ Hai 30/11, tuần 1');
    expect(el.querySelector('#h-buoi')?.textContent?.trim()).toBe('Push');
    expect(el.querySelector('.gear')?.textContent?.trim()).toBe('Ngực + Vai + Tay sau. Dụng cụ: Machine, Cable');
    const rows = el.querySelectorAll('ol.exercises > li');
    expect(rows.length).toBe(3);
    expect(rows[0].querySelector('a')?.textContent?.trim()).toBe('Video mẫu');
    expect(rows[1].querySelector('a')).toBeNull();
    expect(rows[0].textContent).toContain('Ngồi sát lưng ghế');
    // F12 mới có nhật ký: không có "Mở nhật ký buổi"
    expect(el.textContent).not.toContain('Mở nhật ký buổi');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-016 @ADR-f11-hom-nay-lich-dinh-duong-005: chỉ các ngày server cho phép, kèm "Giữ nguyên"
  it('offers keep + the allowed days and moves the session', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush(week);
    await render();

    const select = el.querySelector('select#move') as HTMLSelectElement;
    expect([...select.options].map((o) => o.textContent?.trim())).toEqual(['Giữ nguyên', 'Thứ Tư 02/12 (đang nghỉ)', 'Thứ Sáu 04/12 (đang nghỉ)']);
    expect(el.querySelector('.move .note')?.textContent?.trim()).toBe('Nghỉ Thứ 4 và Chủ nhật.');

    select.value = '2026-12-02';
    select.dispatchEvent(new Event('change'));
    const req = http.expectOne(MOVES);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ from: '2026-11-30', to: '2026-12-02' });
    req.flush(null, { status: 204, statusText: 'No Content' });
    await render();

    const moved: MyWeek = {
      ...week,
      days: week.days.map((d) => d.date === '2026-11-30' ? { ...d, sessions: [] }
        : d.date === '2026-12-02' ? { ...d, sessions: [{ ...PUSH, date: '2026-12-02', moveTargets: ['2026-11-30', '2026-12-04'] }] } : d),
    };
    http.expectOne(WEEK1).flush(moved);
    await render();

    expect(el.querySelector('[role="status"]')?.textContent?.trim()).toBe('Đã dời Push sang Thứ Tư 02/12.');
    expect(el.querySelector('.when')?.textContent?.trim()).toBe('Thứ Tư 02/12, tuần 1');
    expect(el.querySelector('.moved')?.textContent?.trim()).toBe('Dời từ Thứ Hai 30/11');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-016: lỗi từ server hiện nguyên câu tiếng Việt, lựa chọn trở về "Giữ nguyên"
  it('shows the server message when the move is refused', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush(week);
    await render();

    const select = el.querySelector('select#move') as HTMLSelectElement;
    select.value = '2026-12-04';
    select.dispatchEvent(new Event('change'));
    http.expectOne(MOVES).flush({ title: 'Ngày đó đã có buổi tập.', code: 'session_move.day_taken' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(el.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Ngày đó đã có buổi tập.');
    expect((el.querySelector('select#move') as HTMLSelectElement).value).toBe('');
  });

  // prototype: ngày nghỉ "Ngày nghỉ. Đi bộ đủ …"; buổi không dời được (đã có nhật ký) → không có khối dời
  it('shows the rest-day text and hides the move block for a session that cannot move', async () => {
    const { http, el, render } = await setup();
    http.expectOne(WEEK1).flush({ ...week, days: [day('2026-11-30', { isToday: true, sessions: [{ ...PUSH, canMove: false, moveTargets: [] }] }),
      day('2026-12-02')] });
    await render();
    expect(el.querySelector('select#move')).toBeNull();

    (el.querySelectorAll('ol.days button')[1] as HTMLButtonElement).click();
    await render();
    expect(el.querySelector('#h-buoi')?.textContent?.trim()).toBe('Ngày nghỉ');
    expect(el.querySelector('.rest')?.textContent?.trim())
      .toBe('Ngày nghỉ. Đi bộ đủ 8.000–10.000 bước, uống 3 lít nước, ăn theo thực đơn như ngày tập.');
  });

  // chip tuần khác → tải tuần đó; ?tuan=2 mở thẳng tuần 2
  it('loads another week from the chips and from ?tuan=', async () => {
    const { http, el, render } = await setup(today, '2');
    http.expectOne('/api/client/me/phases/p1/weeks/2').flush({ ...week, number: 2, start: '2026-12-07', end: '2026-12-13' });
    await render();
    (el.querySelectorAll('[role="tab"]')[2] as HTMLButtonElement).click();
    http.expectOne('/api/client/me/phases/p1/weeks/3').flush({ ...week, number: 3 });
    await render();
    expect(el.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim()).toBe('Tuần 3 (14/12)');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-002 @BR-f11-hom-nay-lich-dinh-duong-004 *(suy ra)*: chưa có phase / phase Đã lên lịch → không gọi API tuần
  it('shows the waiting text when there is no phase with content', async () => {
    const { http, el } = await setup({ ...today, phase: null });
    http.expectNone((r) => r.url.includes('/weeks/'));
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Coach đang chuẩn bị giáo án cho bạn.');
  });

  it('tells when a scheduled phase starts', async () => {
    const { http, el } = await setup({ ...today, phase: { ...PHASE, status: 'Scheduled', startDate: '2026-12-08', weekNumber: null } });
    http.expectNone((r) => r.url.includes('/weeks/'));
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Phase 1: PPL + Upper bắt đầu 08/12.');
  });
});
```

- [ ] **Step 6: Chạy test, xác nhận đỏ**

Run: `cd frontend && npx ng test client --watch=false --include="**/schedule/schedule-page.component.spec.ts"`
Expected: FAIL — `Cannot find module './schedule-page.component'`.

- [ ] **Step 7: Viết component màn lịch**

`frontend/projects/client/src/app/schedule/schedule-page.component.ts`:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MyPlanApi } from '../plan/my-plan.api';
import { MyPhase, MySession, MyToday, MyWeek } from '../plan/my-plan.models';
import { ddMM, doseText, weekdayLong, weekdayShort } from '../plan/plan-format';
import {
  BADGE_TEXT, dayBadge, dayMeta, dayName, defaultDay, gearLine, initialWeek, moveOptionLabel, movedFromText, phaseLine, restDayText, sessionWhen,
  weekChipLabel,
} from './schedule.models';

const LOAD_ERROR = 'Không tải được lịch tập. Thử lại sau.'; // *(suy ra)*
const MOVE_ERROR = 'Không dời được buổi. Thử lại sau.'; // *(suy ra)*

/**
 * HV02 "Lịch và giáo án" (prototype HvLich) — /lich-tap?tuan=n. Lịch tuần lấy từ API (@ADR-f11-hom-nay-lich-dinh-duong-001: buổi theo phiên bản
 * từng ngày, buổi dời giữ nội dung ngày gốc). Ngày dời được do server tính (@ADR-f11-hom-nay-lich-dinh-duong-005) — web không tự kiểm luật dời.
 */
@Component({
  selector: 'app-schedule-page',
  templateUrl: './schedule-page.component.html',
  styleUrl: './schedule-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SchedulePageComponent implements OnInit {
  private readonly api = inject(MyPlanApi);
  private readonly router = inject(Router);

  /** ?tuan= (withComponentInputBinding). */
  readonly tuan = input<string | undefined>();

  protected readonly todayData = signal<MyToday | null>(null);
  protected readonly week = signal<MyWeek | null>(null);
  protected readonly selected = signal<string | null>(null);
  protected readonly loaded = signal(false);
  protected readonly moving = signal(false);
  protected readonly status = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  protected readonly phase = computed<MyPhase | null>(() => this.week()?.phase ?? null);
  protected readonly weekNumbers = computed(() => {
    const p = this.phase();
    return p ? Array.from({ length: p.weeks }, (_, i) => i + 1) : [];
  });
  protected readonly currentWeek = computed(() => this.todayData()?.phase?.weekNumber ?? null);
  protected readonly selectedDay = computed(() => this.week()?.days.find((d) => d.date === this.selected()) ?? null);
  protected readonly restText = computed(() => {
    const t = this.todayData()?.targets;
    return restDayText(t?.steps ?? null, t?.water ?? null);
  });

  /** @BR-f11-hom-nay-lich-dinh-duong-002 @BR-f11-hom-nay-lich-dinh-duong-004 *(suy ra)*: câu khi chưa có phase xem được giáo án. */
  protected readonly emptyText = computed(() => {
    const p = this.todayData()?.phase;
    if (!p) return 'Coach đang chuẩn bị giáo án cho bạn.';
    return p.status === 'Scheduled' ? `${p.name} bắt đầu ${ddMM(p.startDate)}.` : null;
  });

  protected readonly badgeText = BADGE_TEXT;
  protected readonly dayBadge = dayBadge;
  protected readonly dayName = dayName;
  protected readonly dayMeta = dayMeta;
  protected readonly ddMM = ddMM;
  protected readonly weekdayShort = weekdayShort;
  protected readonly doseText = doseText;
  protected readonly gearLine = gearLine;
  protected readonly movedFromText = movedFromText;
  protected readonly moveOptionLabel = moveOptionLabel;
  protected readonly sessionWhen = sessionWhen;
  protected readonly phaseLine = phaseLine;
  protected readonly weekChipLabel = weekChipLabel;

  ngOnInit(): void {
    this.api.today().subscribe({
      next: (today) => {
        this.todayData.set(today);
        const p = today.phase;
        if (!p || p.status === 'Scheduled') {
          this.loaded.set(true);
          return;
        }
        this.load(p.id, initialWeek(p, this.tuan()));
      },
      error: () => {
        this.loaded.set(true);
        this.error.set(LOAD_ERROR);
      },
    });
  }

  protected pickWeek(n: number): void {
    const p = this.phase();
    if (!p || n === this.week()?.number) return;
    this.status.set(null);
    this.error.set(null);
    this.router.navigate([], { queryParams: { tuan: n }, queryParamsHandling: 'merge', replaceUrl: true }).catch(() => false);
    this.load(p.id, n);
  }

  protected pickDay(date: string): void {
    this.selected.set(date);
  }

  /** @BR-f11-hom-nay-lich-dinh-duong-017 @BR-f11-hom-nay-lich-dinh-duong-018: gửi lệnh dời, tải lại tuần, chọn ngày mới. */
  protected move(session: MySession, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const to = select.value;
    const p = this.phase();
    const w = this.week();
    if (!to || !p || !w || this.moving()) return;
    this.moving.set(true);
    this.status.set(null);
    this.error.set(null);
    this.api.move(p.id, session.date, to).subscribe({
      next: () => {
        this.moving.set(false);
        this.status.set(`Đã dời ${session.name} sang ${weekdayLong(to)} ${ddMM(to)}.`);
        this.load(p.id, w.number, to);
      },
      error: (e: unknown) => {
        this.moving.set(false);
        select.value = '';
        this.error.set(e instanceof HttpErrorResponse && typeof e.error?.title === 'string' ? e.error.title : MOVE_ERROR);
      },
    });
  }

  private load(phaseId: string, n: number, select?: string): void {
    this.api.week(phaseId, n).subscribe({
      next: (w) => {
        this.week.set(w);
        this.selected.set(select ?? defaultDay(w.days));
        this.loaded.set(true);
      },
      error: () => {
        this.loaded.set(true);
        this.error.set(LOAD_ERROR);
      },
    });
  }
}
```

`frontend/projects/client/src/app/schedule/schedule-page.component.html`:

```html
<!-- prototype HvLich — header -->
<header class="head">
  <h1>Lịch và giáo án</h1>
  @if (phase(); as p) {
    <p>{{ phaseLine(p) }}</p>
  }
</header>

@if (loaded() && emptyText(); as text) {
  <p class="empty">{{ text }}</p>
}

@if (phase(); as p) {
  <div role="tablist" aria-label="Chọn tuần" class="weeks">
    @for (n of weekNumbers(); track n) {
      <button type="button" role="tab" class="chip" [class.on]="n === week()?.number" [attr.aria-selected]="n === week()?.number"
              (click)="pickWeek(n)">{{ weekChipLabel(p, n, currentWeek()) }}</button>
    }
  </div>

  @if (week(); as w) {
    <div class="cols">
      <ol aria-label="Các ngày trong tuần" class="days">
        @for (d of w.days; track d.date) {
          <li>
            <button type="button" class="day" [class.on]="d.date === selected()" [attr.aria-pressed]="d.date === selected()" (click)="pickDay(d.date)">
              <span class="dcol"><span class="dow">{{ weekdayShort(d.date) }}</span><span class="dnum">{{ ddMM(d.date) }}</span></span>
              <span class="dmain"><span class="dname">{{ dayName(d) }}</span><span class="dmeta">{{ dayMeta(d) }}</span></span>
              <span class="badge" [class]="'badge ' + dayBadge(d)">{{ badgeText[dayBadge(d)] }}</span>
            </button>
          </li>
        }
      </ol>

      <section aria-labelledby="h-buoi" class="detail">
        @if (selectedDay(); as d) {
          @if (d.sessions.length === 0) {
            <div class="top">
              <div>
                <p class="when">{{ d.isPaused ? 'Tạm dừng' : 'Nghỉ' }}, {{ ddMM(d.date) }}</p>
                <h2 id="h-buoi">{{ d.isPaused ? 'Phase tạm dừng' : 'Ngày nghỉ' }}</h2>
              </div>
            </div>
            @if (!d.isPaused) {
              <p class="rest">{{ restText() }}</p>
            }
          }
          @for (s of d.sessions; track s.origin; let first = $first) {
            <div class="top">
              <div>
                <p class="when">{{ sessionWhen(s, w.number) }}</p>
                <h2 [attr.id]="first ? 'h-buoi' : null">{{ s.name }}</h2>
                @if (movedFromText(s); as moved) {
                  <p class="moved">{{ moved }}</p>
                }
              </div>
            </div>
            <div class="body">
              <p class="gear">{{ gearLine(s) }}</p>
              @if (s.note) {
                <p class="snote">{{ s.note }}</p>
              }
              <ol class="exercises">
                @for (e of s.exercises; track $index) {
                  <li>
                    <div class="erow">
                      <span class="ename">{{ e.name }}</span>
                      @if (e.videoUrl) {
                        <a [href]="e.videoUrl" target="_blank" rel="noopener"><svg aria-hidden="true" width="14" height="14" viewBox="0 0 24 24"
                          fill="currentColor"><path d="M8 5v14l11-7z"></path></svg>Video mẫu</a>
                      }
                    </div>
                    <span class="rx">{{ doseText(e) }}</span>
                    @if (e.note) {
                      <span class="enote">{{ e.note }}</span>
                    }
                  </li>
                }
              </ol>
              @if (s.canMove && s.moveTargets.length > 0) {
                <div class="move">
                  <label for="move">Dời buổi sang</label>
                  <select id="move" [disabled]="moving()" (change)="move(s, $event)">
                    <option value="">Giữ nguyên</option>
                    @for (t of s.moveTargets; track t) {
                      <option [value]="t">{{ moveOptionLabel(t) }}</option>
                    }
                  </select>
                  @if (p.scheduleNote) {
                    <span class="note">{{ p.scheduleNote }}</span>
                  }
                </div>
              }
            </div>
          }
          @if (status(); as msg) {
            <p role="status" class="ok">{{ msg }}</p>
          }
          @if (error(); as msg) {
            <p role="alert" class="err">{{ msg }}</p>
          }
        }
      </section>
    </div>
  }
} @else if (error(); as msg) {
  <p role="alert" class="err">{{ msg }}</p>
}
```

`frontend/projects/client/src/app/schedule/schedule-page.component.scss`:

```scss
// prototype HvLich — giá trị chép từ inline style của tpl/factory (.kv/sdd/f11-prototype-HvLich.txt)
:host { display: flex; flex-direction: column; gap: 20px; min-width: 0; }

.head { display: flex; flex-direction: column; gap: 6px; }
h1 { margin: 0; font-family: var(--font-head); font-weight: 800; line-height: 1; letter-spacing: -.01em; font-size: 38px; }
.head p { margin: 0; font-size: 14px; color: var(--ink2); }
.empty { margin: 0; font-size: 15px; line-height: 1.6; color: var(--ink2); } // *(suy ra)*

.weeks { display: flex; flex-wrap: wrap; gap: 8px; }
.chip { height: 44px; padding: 0 16px; border-radius: 999px; font: inherit; font-size: 14px; cursor: pointer;
  background: var(--surface); color: var(--ink); border: 1px solid var(--field); }
.chip.on { background: var(--primary); color: var(--onPrimary); border: 0; font-weight: 600; }

.cols { display: grid; align-items: start; gap: 20px; grid-template-columns: minmax(0, 1fr); }

.days { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 8px; min-width: 0; }
.day { width: 100%; display: flex; align-items: center; gap: 12px; padding: 12px 14px; border-radius: 12px; font: inherit; color: var(--ink);
  cursor: pointer; text-align: left; background: var(--surface); border: 1px solid var(--line); }
.day.on { background: var(--soft); border: 1.5px solid var(--primary); }
.dcol { width: 52px; flex-shrink: 0; display: flex; flex-direction: column; }
.dow { font-size: 12px; color: var(--muted); }
.dnum { font-family: var(--font-head); font-weight: 700; font-size: 24px; line-height: 1.1; font-variant-numeric: tabular-nums; }
.dmain { flex: 1; min-width: 0; text-align: left; }
.dname { display: block; font-weight: 600; font-size: 15px; }
.dmeta { display: block; font-size: 13px; color: var(--muted); }
.badge { flex-shrink: 0; border-radius: 999px; padding: 4px 10px; font-size: 12px; font-weight: 600; }
.badge.today { background: var(--primary); color: var(--onPrimary); }
.badge.todo { background: var(--soft); color: var(--navInk); }
.badge.rest, .badge.paused { background: var(--pausedBg); color: var(--ink2); } // paused *(suy ra)*

.detail { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 20px; display: flex; flex-direction: column;
  gap: 14px; min-width: 0; }
.top { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 10px; align-items: flex-start; }
.when { margin: 0; font-size: 13px; color: var(--primary); font-weight: 600; }
h2 { margin: 2px 0 0; font-family: var(--font-head); font-weight: 800; font-size: 34px; line-height: 1.1; }
.moved { margin: 4px 0 0; font-size: 13px; color: var(--muted); } // *(suy ra)*
.body { display: flex; flex-direction: column; gap: 10px; }
.gear { margin: 0; font-size: 14px; color: var(--ink2); }
.snote { margin: 0; font-size: 14px; line-height: 1.55; color: var(--ink2); } // *(suy ra — ghi chú buổi cho học viên)*
.exercises { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 8px; }
.exercises li { background: var(--bg); border-radius: 14px; padding: 12px 14px; display: flex; flex-direction: column; gap: 6px; }
.erow { display: flex; justify-content: space-between; gap: 10px; align-items: baseline; }
.ename { font-weight: 600; font-size: 15px; }
.erow a { display: inline-flex; align-items: center; gap: 4px; font-size: 13px; white-space: nowrap; }
.rx { font-size: 13px; color: var(--ink2); }
.enote { font-size: 13px; color: var(--muted); }
.move { border-top: 1px solid var(--line); padding-top: 12px; display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
.move label { font-size: 14px; font-weight: 600; }
.move select { height: 44px; border-radius: 12px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 10px;
  font: inherit; font-size: 14px; }
.move .note { font-size: 12px; color: var(--muted); }
.rest { margin: 0; font-size: 15px; line-height: 1.6; color: var(--ink2); }
.ok { margin: 0; font-size: 13px; color: var(--ok); } // *(suy ra)*
.err { margin: 0; font-size: 13px; color: var(--alert); } // *(suy ra)*

@media (min-width: 880px) {
  h1 { font-size: 54px; } // S.h1 của HvLich
  .cols { gap: 28px; grid-template-columns: minmax(0, 1.25fr) minmax(0, 1fr); }
}
```

- [ ] **Step 8: Thêm route `/lich-tap`**

`frontend/projects/client/src/app/app.routes.ts` — trong `children` của `ClientShellComponent`, ngay sau route `hom-nay`, thêm:

```ts
      {
        path: 'lich-tap',
        loadComponent: () => import('./schedule/schedule-page.component').then((m) => m.SchedulePageComponent),
        title: 'Lịch tập — Duobexiuuu Coaching',
      },
```

- [ ] **Step 9: Chạy test client, tsc, build**

Run: `cd frontend && npx ng test client --watch=false --include="**/schedule/*.spec.ts"`
Expected: PASS (7 + 7 test).
Run: `cd frontend && npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client`
Expected: mọi test xanh, tsc không lỗi, build OK (chunk lazy `schedule-page-component`).

- [ ] **Step 10: Thêm scenario `@web` và e2e steps (đỏ trước khi có step)**

Thêm vào `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` MỘT scenario dưới Rule `@BR-f11-hom-nay-lich-dinh-duong-011`, ngay trước dòng `  @BR-f11-hom-nay-lich-dinh-duong-012` (ngoại lệ duy nhất được thêm — Global Constraints; tech-design §6 "Thêm một kịch bản `@web` e2e cho Hôm nay + dời buổi trên Lịch ở task UI"). Không mang tag chờ:

```bash
f=features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
PYTHONIOENCODING=utf-8 python - "$f" <<'EOF'
import sys
p = sys.argv[1]
s = open(p, encoding='utf-8').read()
anchor = '  @BR-f11-hom-nay-lich-dinh-duong-012\n'
block = (
  '    @web\n'
  '    Scenario: Học viên dời buổi trên lịch tập\n'
  '      Given học viên đó có phase "Phase 1" đang chạy từ hôm nay, 4 tuần, hôm nay tập "Push"\n'
  '      When học viên dời buổi "Push" của hôm nay sang ngày mai\n'
  '      Then hôm nay học viên nghỉ và buổi kế tiếp là "Push" vào ngày mai\n'
  '\n')
assert s.count(anchor) == 1 and 'Học viên dời buổi trên lịch tập' not in s
open(p, 'w', encoding='utf-8', newline='\n').write(s.replace(anchor, block + anchor))
EOF
grep -n -B1 -A4 "Học viên dời buổi trên lịch tập" "$f"
```

Expected: scenario nằm sau Outline "Không dời được buổi của phase không đang chạy" (cùng Rule BR-011). Reqnroll chỉ sinh test cho `@web` nhưng filter acceptance `Category!=web` loại nó — suite `@api` không đổi.

`frontend/e2e/support/world.ts` — thêm trường sau `summaryPlan`:

```ts
  /** F11: phase Đang chạy (từ hôm nay) của học viên đăng nhập web học viên trong scenario lịch tập. */
  studentPlan: { phaseId: string; phaseName: string; sessionName: string } | null = null;
```

`frontend/e2e/steps/student-plan.steps.ts`:

```ts
import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL, CLIENT_URL } from '../support/env';
import { E2EWorld } from '../support/world';

/**
 * F11 — web học viên: Hôm nay, Lịch tập (prototype HvHomNay, HvLich), Thuật ngữ (HvThuatNgu). Compose chạy đồng hồ thật nên @web dùng "hôm nay"
 * thật (bước "hôm nay là … theo giờ Việt Nam" là no-op ở phase-summary.steps). DB compose giữ dữ liệu → email / tên bài có hậu tố duy nhất.
 */
interface Category { id: string; name: string; }
interface CapturedMail { to: string; subject: string; textBody: string; sentAt: string; }

const CREDENTIALS_SUBJECT = 'Thông tin đăng nhập Duobexiuuu Coaching';
const OWN_PASSWORD = 'Coach2025';
const WEEKDAYS = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];

const unique = () => `e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;

/** Ngày nghiệp vụ theo giờ Việt Nam (UTC+7) cộng `days`, dạng yyyy-MM-dd. */
function vnDate(days = 0): string {
  return new Date(Date.now() + 7 * 3600_000 + days * 86_400_000).toISOString().slice(0, 10);
}

/** weekday của API (0 = Thứ Hai … 6 = Chủ nhật). */
function apiWeekday(iso: string): number {
  const [y, m, d] = iso.split('-').map(Number);
  return (new Date(Date.UTC(y, m - 1, d)).getUTCDay() + 6) % 7;
}

const ddMM = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
const weekdayLong = (iso: string) => {
  const [y, m, d] = iso.split('-').map(Number);
  return WEEKDAYS[new Date(Date.UTC(y, m - 1, d)).getUTCDay()];
};

async function adminHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/auth/login`,
    { data: { email: ADMIN.email, password: ADMIN.password, app: 'admin' } });
  expect(res.ok()).toBe(true);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

async function tempPasswordFor(world: E2EWorld, email: string): Promise<string> {
  const deadline = Date.now() + 15_000;
  for (;;) {
    const res = await world.page.request.get(`${ADMIN_URL}/api/test/emails`, { params: { to: email.trim().toLowerCase() } });
    expect(res.ok()).toBe(true);
    const mail = ((await res.json()) as CapturedMail[]).find((m) => m.subject === CREDENTIALS_SUBJECT);
    const match = mail && /Mật khẩu tạm:\s*(\S+)/.exec(mail.textBody);
    if (match) return match[1];
    if (Date.now() > deadline) throw new Error(`Không thấy thư "${CREDENTIALS_SUBJECT}" gửi tới ${email}`);
    await new Promise((r) => setTimeout(r, 250));
  }
}

// Background F11: học viên mới (hồ sơ → gửi thông tin đăng nhập → kích hoạt bằng mật khẩu riêng qua API) rồi đăng nhập web học viên.
Given('học viên {string} đã đăng nhập', async function (this: E2EWorld, fullName: string) {
  const headers = await adminHeaders(this);
  const created = await this.page.request.post(`${ADMIN_URL}/api/admin/students`,
    { headers, data: { fullName, email: `f11+${unique()}@example.com` } });
  expect(created.status()).toBe(201);
  const student = (await created.json()) as { id: string; email: string };
  const sent = await this.page.request.post(`${ADMIN_URL}/api/admin/students/${student.id}/credentials`, { headers, data: {} });
  expect(sent.status()).toBe(200);
  const temp = await tempPasswordFor(this, student.email);
  const login = await this.page.request.post(`${CLIENT_URL}/api/auth/login`, { data: { email: student.email, password: temp, app: 'client' } });
  expect(login.status()).toBe(200);
  const { activationToken } = (await login.json()) as { activationToken: string };
  const activated = await this.page.request.post(`${CLIENT_URL}/api/auth/activate`,
    { data: { activationToken, password: OWN_PASSWORD, confirmPassword: OWN_PASSWORD } });
  expect(activated.status()).toBe(200);
  this.student = { id: student.id, fullName, email: student.email };

  await this.page.goto(`${CLIENT_URL}/login`);
  await this.login(this.page, student.email, OWN_PASSWORD);
  await expect(this.page).toHaveURL(/\/hom-nay$/);
});

// Phase Đang chạy dựng qua API admin: một bài mới, phase 1 buổi/tuần xếp đúng thứ hôm nay, phát hành (bắt đầu hôm nay → Đang chạy)
Given('học viên đó có phase {string} đang chạy từ hôm nay, {int} tuần, hôm nay tập {string}',
  async function (this: E2EWorld, phaseName: string, weeks: number, sessionName: string) {
    const headers = await adminHeaders(this);
    const cats = await this.page.request.get(`${ADMIN_URL}/api/admin/exercise-categories`, { headers });
    expect(cats.ok()).toBe(true);
    const { muscleGroups, equipment } = (await cats.json()) as { muscleGroups: Category[]; equipment: Category[] };
    const exercise = await this.page.request.post(`${ADMIN_URL}/api/admin/exercises`, {
      headers,
      data: {
        name: `Chest press ${unique()}`,
        muscleGroupId: muscleGroups.find((c) => c.name === 'Ngực')!.id,
        equipmentId: equipment.find((c) => c.name === 'Machine')!.id,
      },
    });
    expect(exercise.status()).toBe(201);
    const { id: exerciseId } = (await exercise.json()) as { id: string };

    const startDate = vnDate();
    const info = { name: phaseName, startDate, weeks, sessionsPerWeek: 1, goal: null, scheduleNote: null };
    const created = await this.page.request.post(`${ADMIN_URL}/api/admin/students/${this.student!.id}/phases`, { headers, data: info });
    expect(created.status()).toBe(201);
    const draft = (await created.json()) as { id: string; version: string };
    const sessions = [{
      id: null, name: sessionName, type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: apiWeekday(startDate),
      exercises: [{ id: null, exerciseId, sets: null, reps: null, rir: null, restSeconds: null, note: null }],
    }];
    const saved = await this.page.request.put(`${ADMIN_URL}/api/admin/phases/${draft.id}`,
      { headers, data: { ...info, sessions, version: draft.version } });
    expect(saved.status()).toBe(200);
    const { version } = (await saved.json()) as { version: string };
    const published = await this.page.request.post(`${ADMIN_URL}/api/admin/phases/${draft.id}/publish`,
      { headers, data: { version, startToday: false } });
    expect(published.status()).toBe(200);
    expect(((await published.json()) as { status: string }).status).toBe('Running');
    this.studentPlan = { phaseId: draft.id, phaseName, sessionName };
  });

// @BR-f11-hom-nay-lich-dinh-duong-011 @BR-f11-hom-nay-lich-dinh-duong-016: trên Lịch tập (prototype HvLich), buổi hôm nay chọn sẵn, dời sang ngày mai (đang nghỉ)
When('học viên dời buổi {string} của hôm nay sang ngày mai', async function (this: E2EWorld, sessionName: string) {
  const tomorrow = vnDate(1);
  await this.page.getByRole('link', { name: 'Lịch tập' }).first().click();
  await expect(this.page.getByRole('heading', { level: 1, name: 'Lịch và giáo án', exact: true })).toBeVisible();
  await expect(this.page.locator('#h-buoi')).toHaveText(sessionName);
  await this.page.getByLabel('Dời buổi sang', { exact: true }).selectOption({ label: `${weekdayLong(tomorrow)} ${ddMM(tomorrow)} (đang nghỉ)` });
  await expect(this.page.getByRole('status')).toHaveText(`Đã dời ${sessionName} sang ${weekdayLong(tomorrow)} ${ddMM(tomorrow)}.`);
});

// @BR-f11-hom-nay-lich-dinh-duong-010 @BR-f11-hom-nay-lich-dinh-duong-017: trang Hôm nay (prototype HvHomNay) — lời chào "hôm nay nghỉ", "Buổi kế tiếp"
Then('hôm nay học viên nghỉ và buổi kế tiếp là {string} vào ngày mai', async function (this: E2EWorld, sessionName: string) {
  const tomorrow = vnDate(1);
  await this.page.getByRole('link', { name: 'Hôm nay' }).first().click();
  await expect(this.page.getByRole('heading', { level: 1 })).toContainText('hôm nay nghỉ');
  const next = this.page.getByText('Buổi kế tiếp', { exact: true }).locator('..');
  await expect(next).toContainText(sessionName);
  await expect(next).toContainText(ddMM(tomorrow));
});
```

Run (compose đang chạy, `AUTH_PERMIT_PER_MINUTE=1000` trong `deploy/.env`, đã build lại image client): `cd frontend && npm run e2e -- --name "Học viên dời buổi trên lịch tập"`
Expected: 1 scenario passed. Nếu đỏ ở bước Then: đọc DOM màn Hôm nay của Task 9 (tiêu đề h1 có "hôm nay nghỉ", nhãn "Buổi kế tiếp" nằm trong khối chứa tên + ngày) — sửa locator, KHÔNG đổi câu chữ màn.

- [ ] **Step 11: So trực quan với prototype ở 390px và 1280px**

Chạy hệ thống local (`docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait`), dựng học viên có phase Đang chạy (API như step e2e), đăng nhập `http://localhost:4300`, mở `/lich-tap` cạnh trang `HvLich` của `docs/duobexiuuu-coaching-design.html` ở 390px và 1280px. Kiểm: h1 54px (38px dưới 880px), chip tuần cao 44px bo 999px (chip chọn nền primary chữ trắng 600), nút ngày padding 12px 14px bo 12px (ngày chọn nền `--soft` viền 1.5px primary), cột thứ 52px với số ngày Barlow 700 24px, nhãn trạng thái bo 999px 12px, khung chi tiết padding 20px bo 12px, tên buổi Barlow 800 34px, dòng bài nền `--bg` bo 14px, "Video mẫu" 13px kèm icon tam giác 14px, select "Dời buổi sang" cao 44px bo 12px, lưới 2 cột `1.25fr 1fr` gap 28px từ 880px. Chỉnh SCSS nếu lệch; ghi giá trị đã chỉnh vào comment `// prototype`.

- [ ] **Step 12: Commit**

```bash
git add \
  frontend/projects/client/src/app/schedule/schedule.models.ts frontend/projects/client/src/app/schedule/schedule.models.spec.ts \
  frontend/projects/client/src/app/schedule/schedule-page.component.ts frontend/projects/client/src/app/schedule/schedule-page.component.html \
  frontend/projects/client/src/app/schedule/schedule-page.component.scss frontend/projects/client/src/app/schedule/schedule-page.component.spec.ts \
  frontend/projects/client/src/app/app.routes.ts frontend/e2e/steps/student-plan.steps.ts frontend/e2e/support/world.ts \
  features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "feat(client-web): F11 T10 màn Lịch và giáo án, dời buổi + e2e

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

### Task 11: [UI] Màn HvDinhDuong "Dinh dưỡng" (`/dinh-duong`) + HvThuatNgu "Thuật ngữ" (`/thuat-ngu`, dữ liệu tĩnh); gỡ tag scenario `@web` thuật ngữ

**Files:**
- Create: `frontend/projects/client/src/app/nutrition/nutrition.models.ts`, `nutrition.models.spec.ts`
- Create: `frontend/projects/client/src/app/nutrition/nutrition-page.component.ts`, `.html`, `.scss`, `.spec.ts`
- Create: `frontend/projects/client/src/app/glossary/glossary.data.ts`
- Create: `frontend/projects/client/src/app/glossary/glossary-page.component.ts`, `.html`, `.scss`, `.spec.ts`
- Modify: `frontend/projects/client/src/app/app.routes.ts` (route `dinh-duong`, `thuat-ngu`)
- Modify: `frontend/e2e/steps/student-plan.steps.ts` (step thuật ngữ)
- Modify: `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` (gỡ tag "Học viên chưa có phase vẫn xem được thuật ngữ")

**Interfaces:**
- Consumes: Task 8 `GET /api/client/me/nutrition` → `MyNutritionDto`; Task 9 `MyPlanApi.nutrition()`, interface `MyNutrition, MyNutritionPhase, MyMacro, MyMeal, MyMealItem, MySupplement, MyTarget`, `ddMM`, `formatNumber`, `targetText` ("3 lít", "5 g"; `plan/plan-format.ts`), step e2e `học viên {string} đã đăng nhập` (`student-plan.steps.ts`); shell đã có mục "Dinh dưỡng" → `/dinh-duong`, "Thuật ngữ" → `/thuat-ngu`.
- Produces:
  ```ts
  // nutrition/nutrition.models.ts
  export const UNIT_TEXT: Record<MyFoodUnit, string>;            // Gram 'gram' · Piece 'quả' · Scoop 'scoop' · Spoon 'muỗng' · Teaspoon 'thìa'
  export const GROUP_TITLE: Record<MySupplementGroup, string>;          // PreWorkout 'Pre-workout' · PostWorkout 'Post-workout' · Vitamin 'Vitamin' · Micronutrient 'Vi chất'
  export const SCHEDULE_TEXT: Record<MySupplementSchedule, string>;        // TrainingDays 'Chỉ ngày tập' · EveryDay 'Mỗi ngày'
  export interface MacroBar { label: string; grams: string; width: number; }
  export interface SupplementGroupView { title: string; days: string; items: MySupplement[]; }
  export function leadText(n: MyNutrition): string;
  export function macroBars(t: MyMacro): MacroBar[];
  export function mealTime(m: MyMeal): string;
  export function quantityText(i: MyMealItem): string;
  export function mealNote(m: MyMeal): string;
  export function supplementGroups(list: MySupplement[]): SupplementGroupView[];
  // glossary/glossary.data.ts
  export type GlossaryTerm = readonly [term: string, meaning: string, example: string];
  export interface GlossaryGroup { readonly cat: string; readonly terms: readonly GlossaryTerm[]; }
  export const GLOSSARY: readonly GlossaryGroup[];
  // components: NutritionPageComponent, GlossaryPageComponent; routes /dinh-duong, /thuat-ngu (lazy)
  ```

**Owns:** `@BR-f11-hom-nay-lich-dinh-duong-024` | `@ADR-f11-hom-nay-lich-dinh-duong-008`

- [ ] **Step 1: Test hàm định dạng dinh dưỡng (đỏ)**

`frontend/projects/client/src/app/nutrition/nutrition.models.spec.ts`:

```ts
import { describe, expect, it } from 'vitest';
import { MyMeal, MyNutrition } from '../plan/my-plan.models';
import { leadText, macroBars, mealNote, mealTime, quantityText, supplementGroups } from './nutrition.models';

export const BREAKFAST: MyMeal = {
  name: 'Bữa sáng', startTime: '07:00:00', endTime: '08:00:00', totals: { kcal: 757.8, carb: 80, fat: 20, protein: 51 },
  items: [
    { name: 'Yến mạch cán (cân khô)', quantity: 80, unit: 'Gram', countsMacro: true },
    { name: 'Trứng gà (quả lớn ~50g)', quantity: 2, unit: 'Piece', countsMacro: true },
    { name: 'Cà phê đen', quantity: 1, unit: 'Teaspoon', countsMacro: false },
  ],
};

export const NUTRITION: MyNutrition = {
  phase: { id: 'p1', name: 'Phase 1', status: 'Running' }, effectiveFrom: '2026-11-30',
  water: { kind: 'Exact', from: 3, to: null }, salt: { kind: 'Exact', from: 5, to: null },
  totals: { kcal: 2204.2, carb: 262, fat: 55, protein: 165.7 },
  meals: [
    { name: 'Wake Up Meal', startTime: null, endTime: null, totals: { kcal: 0, carb: 0, fat: 0, protein: 0 },
      items: [{ name: 'Organic Lemon juice', quantity: 2.5, unit: 'Teaspoon', countsMacro: false }] },
    BREAKFAST,
  ],
  supplements: [
    { name: 'Creatine', dose: '5 gram', group: 'PreWorkout', schedule: 'TrainingDays', timing: 'Trước buổi tập' },
    { name: 'Vitamin C', dose: '1000mg', group: 'Vitamin', schedule: 'EveryDay', timing: 'Bữa sáng 07:00–08:00' },
    { name: 'Glutamine', dose: '1 serving', group: 'PostWorkout', schedule: 'TrainingDays', timing: 'Ngay sau buổi tập' },
  ],
};

describe('nutrition.models', () => {
  // prototype HvDinhDuong: "Áp dụng từ 30/11 trong phase 1, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: 3 lít nước, 5 g muối."
  it('formats the lead line like the prototype', () => {
    expect(leadText(NUTRITION)).toBe('Áp dụng từ 30/11 trong Phase 1, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: 3 lít nước, 5 g muối.');
    expect(leadText({ ...NUTRITION, salt: null })).toBe('Áp dụng từ 30/11 trong Phase 1, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: 3 lít nước.');
    expect(leadText({ ...NUTRITION, water: null, salt: null })).toBe('Áp dụng từ 30/11 trong Phase 1, ngày tập và ngày nghỉ ăn như nhau.');
  });

  // prototype: thanh macro theo tỉ lệ năng lượng (P×4, C×4, F×9), "165,7 g"
  it('builds macro bars by energy share', () => {
    expect(macroBars(NUTRITION.totals!)).toEqual([
      { label: 'Protein', grams: '165,7 g', width: 30 },
      { label: 'Carb', grams: '262 g', width: 48 },
      { label: 'Fat', grams: '55 g', width: 22 },
    ]);
  });

  // prototype: "07:00–08:00", "80 gram", "2 quả"; ghi chú bữa "Khoảng 758 kcal, protein 51 g" / "Không tính vào macro trong ngày"
  it('formats meal time, quantities and notes', () => {
    expect(mealTime(BREAKFAST)).toBe('07:00–08:00');
    expect(mealTime({ ...BREAKFAST, endTime: null })).toBe('07:00');
    expect(mealTime(NUTRITION.meals[0])).toBe('');
    expect(BREAKFAST.items.map(quantityText)).toEqual(['80 gram', '2 quả', '1 thìa']);
    expect(quantityText({ name: 'x', quantity: 2.5, unit: 'Teaspoon', countsMacro: false })).toBe('2,5 thìa');
    expect(mealNote(BREAKFAST)).toBe('Khoảng 758 kcal, protein 51 g');
    expect(mealNote(NUTRITION.meals[0])).toBe('Không tính vào macro trong ngày');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-023: nhóm theo thứ tự Pre-workout, Post-workout, Vitamin, Vi chất; ngày dùng theo nhóm
  it('groups supplements with their days of use', () => {
    expect(supplementGroups(NUTRITION.supplements).map((g) => [g.title, g.days, g.items.map((i) => i.name)])).toEqual([
      ['Pre-workout', 'Chỉ ngày tập', ['Creatine']],
      ['Post-workout', 'Chỉ ngày tập', ['Glutamine']],
      ['Vitamin', 'Mỗi ngày', ['Vitamin C']],
    ]);
    expect(supplementGroups([])).toEqual([]);
  });
});
```

- [ ] **Step 2: Chạy test, xác nhận đỏ**

Run: `cd frontend && npx ng test client --watch=false --include="**/nutrition/nutrition.models.spec.ts"`
Expected: FAIL — `Cannot find module './nutrition.models'`.

- [ ] **Step 3: Viết `nutrition.models.ts`**

`frontend/projects/client/src/app/nutrition/nutrition.models.ts`:

```ts
import { MyFoodUnit, MyMacro, MyMeal, MyMealItem, MyNutrition, MySupplement, MySupplementGroup, MySupplementSchedule } from '../plan/my-plan.models';
import { ddMM, formatNumber, targetText } from '../plan/plan-format';

/** @BR-f04-thu-vien-thuc-pham-004: 5 đơn vị tính — gram, quả, scoop, muỗng, thìa. */
export const UNIT_TEXT: Record<MyFoodUnit, string> = { Gram: 'gram', Piece: 'quả', Scoop: 'scoop', Spoon: 'muỗng', Teaspoon: 'thìa' };

/** prototype HvDinhDuong suppGroups.title. */
export const GROUP_TITLE: Record<MySupplementGroup, string> = {
  PreWorkout: 'Pre-workout', PostWorkout: 'Post-workout', Vitamin: 'Vitamin', Micronutrient: 'Vi chất',
};

/** @BR-f11-hom-nay-lich-dinh-duong-023: prototype suppGroups.days — "Chỉ ngày tập" / "Mỗi ngày". */
export const SCHEDULE_TEXT: Record<MySupplementSchedule, string> = { TrainingDays: 'Chỉ ngày tập', EveryDay: 'Mỗi ngày' };

const GROUP_ORDER: MySupplementGroup[] = ['PreWorkout', 'PostWorkout', 'Vitamin', 'Micronutrient'];

export interface MacroBar { label: string; grams: string; width: number; }
export interface SupplementGroupView { title: string; days: string; items: MySupplement[]; }

/** prototype: "Áp dụng từ 30/11 trong phase 1, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: 3 lít nước, 5 g muối." — vế thiếu chỉ tiêu thì bỏ. */
export function leadText(n: MyNutrition): string {
  const base = `Áp dụng từ ${ddMM(n.effectiveFrom)} trong ${n.phase?.name ?? ''}, ngày tập và ngày nghỉ ăn như nhau.`;
  const daily: string[] = [];
  const water = targetText('water', n.water); // "3 lít"
  const salt = targetText('salt', n.salt); // "5 g"
  if (water) daily.push(`${water} nước`);
  if (salt) daily.push(`${salt} muối`);
  return daily.length ? `${base} Mỗi ngày: ${daily.join(', ')}.` : base;
}

/** prototype: thanh mỗi macro = phần năng lượng (Protein ×4, Carb ×4, Fat ×9) trên tổng, làm tròn %. */
export function macroBars(t: MyMacro): MacroBar[] {
  const total = t.protein * 4 + t.carb * 4 + t.fat * 9;
  const width = (g: number, k: number) => (total > 0 ? Math.round((g * k / total) * 100) : 0);
  return [
    { label: 'Protein', grams: `${formatNumber(t.protein, 1)} g`, width: width(t.protein, 4) },
    { label: 'Carb', grams: `${formatNumber(t.carb, 1)} g`, width: width(t.carb, 4) },
    { label: 'Fat', grams: `${formatNumber(t.fat, 1)} g`, width: width(t.fat, 9) },
  ];
}

/** prototype: "07:00–08:00"; bữa không có giờ ăn → chuỗi rỗng *(suy ra)*. */
export function mealTime(m: MyMeal): string {
  if (!m.startTime) return '';
  const hhmm = (t: string) => t.slice(0, 5);
  return m.endTime ? `${hhmm(m.startTime)}–${hhmm(m.endTime)}` : hhmm(m.startTime);
}

/** prototype: "80 gram", "2 quả" (số thập phân dấu phẩy). */
export function quantityText(i: MyMealItem): string {
  return `${formatNumber(i.quantity, 1)} ${UNIT_TEXT[i.unit]}`;
}

/** prototype: "Khoảng 758 kcal, protein 51 g" / "Không tính vào macro trong ngày". */
export function mealNote(m: MyMeal): string {
  return m.totals.kcal > 0
    ? `Khoảng ${formatNumber(m.totals.kcal)} kcal, protein ${formatNumber(m.totals.protein)} g`
    : 'Không tính vào macro trong ngày';
}

/** @BR-f11-hom-nay-lich-dinh-duong-023: nhóm thực phẩm bổ sung theo thứ tự nhóm, kèm ngày dùng của nhóm. */
export function supplementGroups(list: MySupplement[]): SupplementGroupView[] {
  return GROUP_ORDER
    .map((group) => ({ group, items: list.filter((s) => s.group === group) }))
    .filter((g) => g.items.length > 0)
    .map((g) => ({ title: GROUP_TITLE[g.group], days: SCHEDULE_TEXT[g.items[0].schedule], items: g.items }));
}
```

- [ ] **Step 4: Chạy test, xác nhận xanh**

Run: `cd frontend && npx ng test client --watch=false --include="**/nutrition/nutrition.models.spec.ts"`
Expected: PASS (4 test).

- [ ] **Step 5: Test component Dinh dưỡng và Thuật ngữ (đỏ)**

`frontend/projects/client/src/app/nutrition/nutrition-page.component.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { MyNutrition } from '../plan/my-plan.models';
import { NutritionPageComponent } from './nutrition-page.component';
import { NUTRITION } from './nutrition.models.spec';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const URL = '/api/client/me/nutrition';

describe('NutritionPageComponent', () => {
  async function setup(body: MyNutrition) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(NutritionPageComponent);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne(URL).flush(body);
    await settle();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  // prototype HvDinhDuong: tiêu đề, dòng áp dụng, "Mục tiêu mỗi ngày" 2.204 kcal + 3 macro, thực đơn theo bữa, thực phẩm bổ sung theo nhóm
  it('renders targets, meals and supplements like the prototype', async () => {
    const el = await setup(NUTRITION);

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Dinh dưỡng');
    expect(el.querySelector('header p')?.textContent?.trim())
      .toBe('Áp dụng từ 30/11 trong Phase 1, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: 3 lít nước, 5 g muối.');
    // @BR-f11-hom-nay-lich-dinh-duong-022: mục tiêu = tổng các món tính được macro (server tính), "2.204 kcal"
    expect(el.querySelector('#h-macro')?.textContent?.trim()).toBe('Mục tiêu mỗi ngày');
    expect(el.querySelector('.kcal')?.textContent?.trim()).toBe('2.204 kcal');
    expect([...el.querySelectorAll('.macros dt')].map((d) => d.textContent?.trim())).toEqual(['Protein', 'Carb', 'Fat']);
    const meals = el.querySelectorAll('section.meal');
    expect(meals.length).toBe(2);
    expect(meals[1].querySelector('h3')?.textContent?.trim()).toBe('Bữa sáng');
    expect(meals[1].querySelector('.time')?.textContent?.trim()).toBe('07:00–08:00');
    // món không tính được macro vẫn hiện kèm lượng
    expect(meals[1].textContent).toContain('Cà phê đen');
    expect(meals[1].textContent).toContain('1 thìa');
    expect(meals[1].querySelector('.mnote')?.textContent?.trim()).toBe('Khoảng 758 kcal, protein 51 g');
    expect(meals[0].querySelector('.mnote')?.textContent?.trim()).toBe('Không tính vào macro trong ngày');
    const groups = el.querySelectorAll('section.supp');
    expect([...groups].map((g) => g.querySelector('h3')?.textContent?.trim())).toEqual(['Pre-workout', 'Post-workout', 'Vitamin']);
    expect(groups[0].querySelector('.when')?.textContent?.trim()).toBe('Chỉ ngày tập');
    expect(groups[2].querySelector('.when')?.textContent?.trim()).toBe('Mỗi ngày');
    expect([...groups[0].querySelectorAll('th')].map((t) => t.textContent?.trim())).toEqual(['Sản phẩm', 'Liều', 'Dùng lúc']);
    expect(groups[0].querySelector('tbody tr')?.textContent).toContain('Trước buổi tập');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-022 *(suy ra)*: thực đơn trống → không có mục tiêu kcal; @BR-f11-hom-nay-lich-dinh-duong-023: không có bổ sung
  it('shows the empty states', async () => {
    const el = await setup({ ...NUTRITION, totals: null, meals: [], supplements: [] });
    expect(el.querySelector('#h-macro')).toBeNull();
    expect(el.querySelector('.no-menu')?.textContent?.trim()).toBe('Coach chưa thêm thực đơn cho phase này.');
    expect(el.querySelector('.no-supp')?.textContent?.trim()).toBe('Phase này không có thực phẩm bổ sung.');
  });

  it('tells the coach is preparing when there is no phase with content', async () => {
    const el = await setup({ ...NUTRITION, phase: null, totals: null, meals: [], supplements: [] });
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Coach đang chuẩn bị giáo án cho bạn.');
    expect(el.querySelector('header p')).toBeNull();
  });
});
```

`frontend/projects/client/src/app/glossary/glossary-page.component.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { GLOSSARY } from './glossary.data';
import { GlossaryPageComponent } from './glossary-page.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

describe('GlossaryPageComponent', () => {
  async function setup() {
    const fixture = TestBed.createComponent(GlossaryPageComponent);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    return { el, render };
  }

  // @BR-f11-hom-nay-lich-dinh-duong-024 @ADR-f11-hom-nay-lich-dinh-duong-008: dữ liệu tĩnh của prototype, không gọi API, không cần phase
  it('renders every group of the prototype glossary', async () => {
    const { el } = await setup();
    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Thuật ngữ');
    expect(el.querySelector('header p')?.textContent?.trim()).toBe('Các từ coach dùng trong giáo án của bạn. Bấm vào một nhóm để xem nhanh.');
    const chips = [...el.querySelectorAll('[role="tab"]')].map((c) => c.textContent?.trim());
    expect(chips).toEqual(['Tất cả', ...GLOSSARY.map((g) => g.cat)]);
    expect(el.querySelectorAll('section.group').length).toBe(GLOSSARY.length);
    const rir = [...el.querySelectorAll('dt')].find((d) => d.textContent?.trim() === 'RIR')!;
    expect(rir.nextElementSibling?.textContent).toContain('Reps In Reserve');
    // điều khoản không có ví dụ → không có ô ví dụ
    const superset = [...el.querySelectorAll('dt')].find((d) => d.textContent?.trim() === 'SuperSet')!;
    expect(superset.parentElement?.querySelectorAll('dd').length).toBe(1);
  });

  // Lọc theo nhóm là thao tác UI thuần (to-bdd: LOẠI #2 → component test)
  it('filters by one group', async () => {
    const { el, render } = await setup();
    const tab = [...el.querySelectorAll('[role="tab"]')].find((c) => c.textContent?.trim() === 'Cường độ') as HTMLButtonElement;
    tab.click();
    await render();
    expect(tab.getAttribute('aria-selected')).toBe('true');
    expect([...el.querySelectorAll('section.group h2')].map((h) => h.textContent?.trim())).toEqual(['Cường độ']);
  });
});
```

- [ ] **Step 6: Chạy test, xác nhận đỏ**

Run: `cd frontend && npx ng test client --watch=false --include="**/nutrition/nutrition-page.component.spec.ts" --include="**/glossary/*.spec.ts"`
Expected: FAIL — `Cannot find module './nutrition-page.component'` / `'./glossary.data'`.

- [ ] **Step 7: Viết dữ liệu thuật ngữ (chép nguyên văn `window.__CLIENT__.glossary` của prototype)**

`frontend/projects/client/src/app/glossary/glossary.data.ts`:

```ts
/**
 * @BR-f11-hom-nay-lich-dinh-duong-024 @ADR-f11-hom-nay-lich-dinh-duong-008: thuật ngữ là nội dung chung cố định — chép NGUYÊN VĂN
 * `window.__CLIENT__.glossary` của docs/duobexiuuu-coaching-design.html (dòng 65). Không có API; đổi nội dung = sửa file này và deploy web client.
 * Phần tử thứ 3 là ví dụ ('' = không có ví dụ).
 */
export type GlossaryTerm = readonly [term: string, meaning: string, example: string];

export interface GlossaryGroup {
  readonly cat: string;
  readonly terms: readonly GlossaryTerm[];
}

export const GLOSSARY: readonly GlossaryGroup[] = [
  {
    cat: 'Cơ bản',
    terms: [
      ['Reps', 'Lần lặp', 'Ví dụ: Thực hiện 10 reps squat.'],
      ['Sets', 'Hiệp tập', 'Ví dụ: Thực hiện 3 sets squat.'],
      ['Rest', 'Nghỉ ngơi', 'Ví dụ: Nghỉ 30 giây giữa các sets.'],
      ['Form', 'Kỹ thuật tập luyện', 'Thực hiện động tác đúng kỹ thuật để tránh chấn thương.'],
      ['Tempo', 'Tốc độ, nhịp độ của chuyển động.', 'Ví dụ: 3010: Eccentric (xuống tạ) 3s - Pause (điểm dừng) 0s - Concentric (lên tạ) 1s - Pause (điểm dừng) 0s. 30X1: Trong đó, X có nghĩa là phát lực mạnh nhất có thể.'],
    ],
  },
  {
    cat: 'Cường độ',
    terms: [
      ['RPE', 'Rate of Perceived Exertion: Đây là thước đo chủ quan về mức độ khó khăn của một bài tập. RPE được đánh giá trên thang điểm từ 1 đến 10, với 1 là rất dễ và 10 là rất khó.', 'Mẹo: Bắt đầu bằng cách chọn một trọng lượng mà bạn cảm thấy thoải mái khi thực hiện 10 lần lặp. Đánh giá mức độ gắng sức của bạn trên thang điểm từ 1 đến 10. Điều chỉnh trọng lượng theo RPE mong muốn của bạn. Ví dụ: Nếu RPE của bạn là 7 và bạn muốn tăng cường độ tập luyện, hãy tăng trọng lượng. Nếu RPE của bạn là 9 và bạn muốn giảm cường độ tập luyện, hãy giảm trọng lượng.'],
      ['RIR', 'Reps In Reserve (Đây là thước đo mức độ khó khăn của một bài tập dựa trên số lần lặp mà bạn có thể thực hiện thêm với kỹ thuật tốt.)', 'Ví dụ: Nếu bạn có thể thực hiện 10 lần lặp squat với kỹ thuật tốt và bạn cảm thấy như bạn có thể thực hiện thêm 2 lần lặp nữa, thì RIR của bạn là 2. Nếu bạn có thể thực hiện 10 lần lặp bench press với kỹ thuật tốt và bạn cảm thấy như bạn không thể thực hiện thêm bất kỳ lần lặp nào nữa, thì RIR của bạn là 0.'],
      ['To Failure', 'Đến Thất bại', 'Không thể thực hiện thêm lần lặp nào với kỹ thuật tốt.'],
      ['AMRAP', 'As many reps as possible (with good form).', 'Khác với Until Failure là có thể break form, thì AMRAP thực hiện nhiều nhất số reps với form tốt.'],
    ],
  },
  {
    cat: 'Kỹ thuật hiệp',
    terms: [
      ['SuperSet', 'Tập luyện 2 bài tập liên tiếp nhau mà không nghỉ ngơi.', ''],
      ['Tri-Set', 'Tập luyện 3 bài tập liên tiếp nhau mà không nghỉ ngơi.', ''],
      ['Giant-Set', 'Tập luyện 4 bài tập liên tiếp nhau mà không nghỉ ngơi.', ''],
      ['Myo Reps', 'Là một Set lớn bao gồm nhiều Mini-Set.', 'Bạn chọn mức tạ 40-60% của 1 Rep Max, thực hiện 20-30 reps cho set đầu tiên, sau đó các bạn nghỉ 5-10s để bắt đầu thực hiện 5-6 Mini-set. Mỗi Mini-set các bạn thực hiện 1/3 số reps của Set đầu tiên (thường sẽ là khoảng 8 Reps cho 1 mini-set). Thực hiện đến khi thất bại.'],
      ['Partial Rep', 'Các rep tập đó các bạn sẽ tập 1 phần trên hoặc dưới.', ''],
    ],
  },
  {
    cat: 'Bài tập & mục tiêu',
    terms: [
      ['Cardio', 'Bài tập tim mạch', 'Ví dụ: Chạy bộ, đạp xe, bơi lội.'],
      ['Fasted Cardio', 'Cardio được thực hiện khi bụng đói', 'Nghĩa là bạn chưa ăn gì trong vòng 8-12 tiếng trước khi tập Cardio.'],
      ['Weak Point', 'Điểm yếu của cơ thể', 'Chọn một bài tập bất kì (thuộc thân trên hoặc thân dưới) mà bạn muốn cải thiện phần cơ đó. Ưu tiên các chuyển động cô lập. Thực hiện chậm, cảm nhận kỹ thuật.'],
      ['Hypertrophy', 'Tăng cường cơ bắp', 'Tập luyện với mức tạ nặng, số lần lặp thấp.'],
      ['Isolation', 'Bài tập cô lập', 'Tập trung vào một nhóm cơ cụ thể.'],
      ['Compound', 'Bài tập phối hợp', 'Tập trung vào nhiều nhóm cơ cùng lúc.'],
    ],
  },
  {
    cat: 'Dụng cụ',
    terms: [
      ['DB', 'Dumbbell (Tạ đơn)', ''],
      ['KB', 'Kettlebell (Tạ ấm)', ''],
      ['BB', 'Barbell (Đòn tạ)', ''],
    ],
  },
  {
    cat: 'Dinh dưỡng',
    terms: [
      ['Intra-workout', 'Bữa ăn hoặc thực phẩm bổ sung trong khi tập luyện', 'Uống nước điện giải trong khi tập gym.'],
      ['Post-workout', 'Bữa ăn hoặc thực phẩm bổ sung sau khi tập luyện', 'Uống protein shake và ăn thịt gà sau khi tập gym.'],
    ],
  },
];
```

- [ ] **Step 8: Viết component Dinh dưỡng**

`frontend/projects/client/src/app/nutrition/nutrition-page.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MyPlanApi } from '../plan/my-plan.api';
import { MyNutrition } from '../plan/my-plan.models';
import { formatNumber } from '../plan/plan-format';
import { leadText, macroBars, mealNote, mealTime, quantityText, supplementGroups } from './nutrition.models';

/**
 * HV06 "Dinh dưỡng" (prototype HvDinhDuong) — /dinh-duong. Một thực đơn dùng chung mọi ngày nên không có tab loại ngày (prototype `tabs: []`).
 * Số liệu do server tính theo phiên bản hiệu lực (@BR-f11-hom-nay-lich-dinh-duong-005, @BR-f11-hom-nay-lich-dinh-duong-022); web chỉ định dạng.
 */
@Component({
  selector: 'app-nutrition-page',
  templateUrl: './nutrition-page.component.html',
  styleUrl: './nutrition-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NutritionPageComponent {
  private readonly api = inject(MyPlanApi);

  protected readonly data = signal<MyNutrition | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly lead = computed(() => {
    const d = this.data();
    return d?.phase ? leadText(d) : null;
  });
  protected readonly bars = computed(() => {
    const t = this.data()?.totals;
    return t ? macroBars(t) : [];
  });
  protected readonly kcal = computed(() => {
    const t = this.data()?.totals;
    return t ? formatNumber(t.kcal) : '';
  });
  protected readonly groups = computed(() => supplementGroups(this.data()?.supplements ?? []));

  protected readonly mealTime = mealTime;
  protected readonly mealNote = mealNote;
  protected readonly quantityText = quantityText;

  constructor() {
    this.api.nutrition().subscribe({
      next: (d) => this.data.set(d),
      error: () => this.error.set('Không tải được dinh dưỡng. Thử lại sau.'), // *(suy ra)*
    });
  }
}
```

`frontend/projects/client/src/app/nutrition/nutrition-page.component.html`:

```html
<!-- prototype HvDinhDuong -->
<header class="head">
  <div>
    <h1>Dinh dưỡng</h1>
    @if (lead(); as text) {
      <p>{{ text }}</p>
    }
  </div>
</header>

@if (error(); as msg) {
  <p role="alert" class="err">{{ msg }}</p>
}

@if (data(); as d) {
  @if (!d.phase) {
    <p class="empty">Coach đang chuẩn bị giáo án cho bạn.</p>
  } @else {
    <div class="cols">
      <div class="col">
        @if (d.totals) {
          <section aria-labelledby="h-macro" class="macro">
            <div>
              <h2 id="h-macro">Mục tiêu mỗi ngày</h2>
              <p class="kcal">{{ kcal() }} kcal</p>
            </div>
            <dl class="macros">
              @for (m of bars(); track m.label) {
                <div>
                  <dt>{{ m.label }}</dt>
                  <dd class="g">{{ m.grams }}</dd>
                  <dd class="track"><span [style.width.%]="m.width"></span></dd>
                </div>
              }
            </dl>
          </section>
        }
        <h2 class="sec">Thực đơn theo bữa</h2>
        @for (ml of d.meals; track $index) {
          <section class="meal">
            <div class="mhead"><h3>{{ ml.name }}</h3><span class="time">{{ mealTime(ml) }}</span></div>
            <ul>
              @for (it of ml.items; track $index) {
                <li><span>{{ it.name }}</span><span class="q">{{ quantityText(it) }}</span></li>
              }
            </ul>
            <p class="mnote">{{ mealNote(ml) }}</p>
          </section>
        } @empty {
          <p class="no-menu">Coach chưa thêm thực đơn cho phase này.</p>
        }
      </div>
      <div class="col">
        <section aria-labelledby="h-bs" class="supps">
          <h2 id="h-bs" class="sec">Thực phẩm bổ sung</h2>
          @for (g of groups(); track g.title) {
            <section class="supp">
              <div class="shead">
                <h3>{{ g.title }}</h3>
                <span class="when"><svg aria-hidden="true" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor"
                  stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="9"></circle><path
                  d="M12 7v5l3 2"></path></svg>{{ g.days }}</span>
              </div>
              <table>
                <thead><tr><th scope="col">Sản phẩm</th><th scope="col">Liều</th><th scope="col">Dùng lúc</th></tr></thead>
                <tbody>
                  @for (it of g.items; track $index) {
                    <tr><td>{{ it.name }}</td><td>{{ it.dose }}</td><td>{{ it.timing }}</td></tr>
                  }
                </tbody>
              </table>
            </section>
          } @empty {
            <p class="no-supp">Phase này không có thực phẩm bổ sung.</p>
          }
        </section>
      </div>
    </div>
  }
}
```

`frontend/projects/client/src/app/nutrition/nutrition-page.component.scss`:

```scss
// prototype HvDinhDuong — giá trị chép từ inline style (.kv/sdd/f11-prototype-HvDinhDuong.txt)
:host { display: flex; flex-direction: column; gap: 20px; min-width: 0; }

.head { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: flex-end; gap: 12px; }
h1 { margin: 0; font-family: var(--font-head); font-weight: 800; line-height: 1; letter-spacing: -.01em; font-size: 38px; }
.head p { margin: 6px 0 0; font-size: 14px; color: var(--ink2); }
.empty, .no-menu, .no-supp { margin: 0; font-size: 15px; line-height: 1.6; color: var(--ink2); } // *(suy ra)*
.err { margin: 0; font-size: 13px; color: var(--alert); } // *(suy ra)*

.cols { display: grid; align-items: start; gap: 20px; grid-template-columns: minmax(0, 1fr); }
.col { display: flex; flex-direction: column; gap: 14px; min-width: 0; }

.macro { background: var(--primary); color: var(--onPrimary); border-radius: 12px; padding: 22px; display: flex; flex-direction: column; gap: 16px; }
.macro h2 { margin: 0; font-size: 14px; font-weight: 600; }
.kcal { margin: 4px 0 0; font-family: var(--font-head); font-weight: 800; font-size: 48px; line-height: 1; font-variant-numeric: tabular-nums; }
.macros { margin: 0; display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 10px; }
.macros > div { background: var(--onPrimary); color: var(--ink); border-radius: 14px; padding: 10px 12px; display: flex; flex-direction: column; gap: 6px; }
.macros dt { font-size: 12px; color: var(--muted); }
.macros .g { margin: 0; font-weight: 700; font-size: 18px; }
.macros .track { margin: 0; height: 6px; border-radius: 999px; background: var(--soft); overflow: hidden; }
.macros .track span { display: block; height: 100%; border-radius: 999px; background: var(--primary); }

.sec { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }

.meal { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column;
  gap: 10px; }
.mhead { display: flex; justify-content: space-between; align-items: baseline; gap: 10px; }
.mhead h3 { margin: 0; font-size: 16px; font-weight: 600; }
.time { font-size: 13px; color: var(--muted); }
.meal ul { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 6px; }
.meal li { display: flex; justify-content: space-between; gap: 12px; font-size: 14px; }
.meal .q { color: var(--ink2); white-space: nowrap; }
.mnote { margin: 0; font-size: 13px; color: var(--navInk); background: var(--soft); border-radius: 10px; padding: 8px 10px; }

.supps { display: flex; flex-direction: column; gap: 12px; }
.supp { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column;
  gap: 6px; }
.shead { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 8px; }
.shead h3 { margin: 0; font-size: 17px; font-weight: 700; }
// prototype "{when}, {days}"; dữ liệu chỉ có thời điểm theo từng dòng nên chip chỉ ghi ngày dùng *(suy ra)*
.when { display: inline-flex; align-items: center; gap: 6px; border-radius: 999px; padding: 4px 10px; font-size: 12px; font-weight: 600;
  background: var(--soft); color: var(--navInk); }
table { width: 100%; border-collapse: collapse; font-size: 14px; }
th { text-align: left; font-size: 12px; font-weight: 600; color: var(--muted); padding: 6px 8px; border-bottom: 1px solid var(--line); }
th:first-child { padding: 6px 8px 6px 0; }
th:last-child { padding: 6px 0 6px 8px; }
td { padding: 9px 8px; border-bottom: 1px solid var(--rowLine); white-space: nowrap; }
td:first-child { padding: 9px 8px 9px 0; font-weight: 600; white-space: normal; }
td:last-child { padding: 9px 0 9px 8px; color: var(--ink2); white-space: normal; }

@media (min-width: 880px) {
  h1 { font-size: 54px; } // S.h1 của HvDinhDuong
  .cols { gap: 28px; grid-template-columns: minmax(0, 1.25fr) minmax(0, 1fr); }
}
```

- [ ] **Step 9: Viết component Thuật ngữ**

`frontend/projects/client/src/app/glossary/glossary-page.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, signal } from '@angular/core';
import { GLOSSARY } from './glossary.data';

/**
 * Thuật ngữ (prototype HvThuatNgu) — /thuat-ngu. @BR-f11-hom-nay-lich-dinh-duong-024 @ADR-f11-hom-nay-lich-dinh-duong-008: nội dung tĩnh, xem được
 * khi chưa có phase; chip "Tất cả" + từng nhóm.
 */
@Component({
  selector: 'app-glossary-page',
  templateUrl: './glossary-page.component.html',
  styleUrl: './glossary-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GlossaryPageComponent {
  protected readonly cat = signal<string>('all');
  protected readonly cats = [{ key: 'all', label: 'Tất cả' }, ...GLOSSARY.map((g) => ({ key: g.cat, label: g.cat }))];
  protected readonly groups = computed(() => GLOSSARY.filter((g) => this.cat() === 'all' || g.cat === this.cat()));
}
```

`frontend/projects/client/src/app/glossary/glossary-page.component.html`:

```html
<!-- prototype HvThuatNgu -->
<header class="head">
  <h1>Thuật ngữ</h1>
  <p>Các từ coach dùng trong giáo án của bạn. Bấm vào một nhóm để xem nhanh.</p>
</header>
<div role="tablist" aria-label="Nhóm thuật ngữ" class="cats">
  @for (c of cats; track c.key) {
    <button type="button" role="tab" class="chip" [class.on]="cat() === c.key" [attr.aria-selected]="cat() === c.key"
            (click)="cat.set(c.key)">{{ c.label }}</button>
  }
</div>
<div class="grid">
  @for (g of groups(); track g.cat) {
    <section class="group">
      <h2>{{ g.cat }}</h2>
      <dl>
        @for (t of g.terms; track t[0]) {
          <div class="term">
            <dt>{{ t[0] }}</dt>
            <dd class="v">{{ t[1] }}</dd>
            @if (t[2]) {
              <dd class="ex">{{ t[2] }}</dd>
            }
          </div>
        }
      </dl>
    </section>
  }
</div>
```

`frontend/projects/client/src/app/glossary/glossary-page.component.scss`:

```scss
// prototype HvThuatNgu — giá trị chép từ inline style + S.grid (.kv/sdd/f11-prototype-HvThuatNgu.txt)
:host { display: flex; flex-direction: column; gap: 20px; min-width: 0; }

.head { display: flex; flex-direction: column; gap: 6px; }
h1 { margin: 0; font-family: var(--font-head); font-weight: 800; line-height: 1; letter-spacing: -.01em; font-size: 38px; }
.head p { margin: 0; font-size: 14px; color: var(--ink2); max-width: 62ch; }

.cats { display: flex; flex-wrap: wrap; gap: 8px; }
.chip { height: 44px; padding: 0 16px; border-radius: 999px; font: inherit; font-size: 14px; cursor: pointer;
  background: var(--surface); color: var(--ink); border: 1px solid var(--field); }
.chip.on { background: var(--primary); color: var(--onPrimary); border: 0; font-weight: 600; }

.grid { column-count: 1; }
.group { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 20px; display: flex; flex-direction: column;
  gap: 4px; break-inside: avoid; margin-bottom: 16px; }
.group h2 { margin: 0 0 4px; font-family: var(--font-head); font-weight: 700; font-size: 26px; }
dl { margin: 0; }
.term { padding: 12px 0; border-top: 1px solid var(--rowLine); display: flex; flex-direction: column; gap: 4px; }
dt { font-family: var(--font-head); font-weight: 700; font-size: 21px; color: var(--navInk); line-height: 1.1; } // prototype 21px
.v { margin: 0; font-size: 15px; line-height: 1.6; color: var(--ink); }
.ex { margin: 2px 0 0; font-size: 14px; line-height: 1.6; color: var(--ink2); background: var(--bg); border-radius: 10px; padding: 8px 12px; }

@media (min-width: 880px) {
  h1 { font-size: 54px; } // S.h1 của HvThuatNgu
  .grid { column-count: 2; column-gap: 16px; } // S.grid
}
```

- [ ] **Step 10: Thêm route `/dinh-duong`, `/thuat-ngu`**

`frontend/projects/client/src/app/app.routes.ts` — trong `children` của `ClientShellComponent`, ngay sau route `lich-tap` (Task 10), thêm:

```ts
      {
        path: 'dinh-duong',
        loadComponent: () => import('./nutrition/nutrition-page.component').then((m) => m.NutritionPageComponent),
        title: 'Dinh dưỡng — Duobexiuuu Coaching',
      },
      {
        path: 'thuat-ngu',
        loadComponent: () => import('./glossary/glossary-page.component').then((m) => m.GlossaryPageComponent),
        title: 'Thuật ngữ — Duobexiuuu Coaching',
      },
```

- [ ] **Step 11: Chạy test client, tsc, build**

Run: `cd frontend && npx ng test client --watch=false --include="**/nutrition/*.spec.ts" --include="**/glossary/*.spec.ts"`
Expected: PASS (4 + 3 + 2 test).
Run: `cd frontend && npx ng test client --watch=false && npx tsc -p projects/client/tsconfig.app.json --noEmit && npx ng build client`
Expected: mọi test xanh, tsc không lỗi, build OK (chunk lazy `nutrition-page-component`, `glossary-page-component`).

- [ ] **Step 12: e2e scenario thuật ngữ — thêm step, gỡ tag**

Thêm vào cuối `frontend/e2e/steps/student-plan.steps.ts`:

```ts
// ---- Thuật ngữ (prototype HvThuatNgu) ----

// @BR-f11-hom-nay-lich-dinh-duong-024: học viên vừa tạo ở Background chưa có phase nào (coach chưa soạn) — không cần dựng gì thêm
Given('học viên đó chưa có phase nào', function (this: E2EWorld) {
  expect(this.studentPlan).toBeNull();
});

When('học viên xem thuật ngữ', async function (this: E2EWorld) {
  await this.page.getByRole('link', { name: 'Thuật ngữ' }).first().click();
  await expect(this.page.getByRole('heading', { level: 1, name: 'Thuật ngữ', exact: true })).toBeVisible();
});

// @BR-f11-hom-nay-lich-dinh-duong-024 @ADR-f11-hom-nay-lich-dinh-duong-008: thuật ngữ tĩnh hiện kèm giải thích
Then('học viên thấy thuật ngữ {string} kèm giải thích', async function (this: E2EWorld, term: string) {
  const dt = this.page.locator('dt', { hasText: new RegExp(`^\\s*${term}\\s*$`) });
  await expect(dt).toHaveCount(1);
  await expect(dt.locator('xpath=following-sibling::dd[1]')).not.toBeEmpty();
});
```

Gỡ tag (hàm `untag` ở Global Constraints):

```bash
f=features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
untag "$f" "Học viên chưa có phase vẫn xem được thuật ngữ"
grep -c "@chua-lam-f11" "$f"
```

Expected: `0`.

Run (compose, image client đã build lại): `cd frontend && npm run e2e -- --name "Học viên chưa có phase vẫn xem được thuật ngữ"`
Expected: 1 scenario passed.
Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: xanh (scenario `@web` bị filter loại; không còn `@ignore` F11).

- [ ] **Step 13: So trực quan với prototype ở 390px và 1280px**

Như Task 10 Step 11, mở `/dinh-duong` cạnh `HvDinhDuong` và `/thuat-ngu` cạnh `HvThuatNgu`. Kiểm Dinh dưỡng: h1 54px (38px dưới 880px), dòng áp dụng 14px `--ink2`, khối mục tiêu nền primary bo 12px padding 22px, số kcal Barlow 800 48px, ba ô macro nền trắng bo 14px với thanh 6px, tiêu đề "Thực đơn theo bữa"/"Thực phẩm bổ sung" Barlow 700 24px, thẻ bữa padding 16px 18px bo 12px, ghi chú bữa nền `--soft` chữ `--navInk` bo 10px, bảng bổ sung đầu cột 12px `--muted`, dòng 14px viền `--rowLine`, lưới 2 cột từ 880px. Thuật ngữ: chip 44px, thẻ nhóm padding 16px 20px bo 12px, tên nhóm Barlow 700 26px, thuật ngữ Barlow 700 21px `--navInk`, ô ví dụ nền `--bg` bo 10px, 2 cột (column-count) từ 880px. Chỉnh SCSS nếu lệch; ghi giá trị đã chỉnh vào comment `// prototype`.

- [ ] **Step 14: Truy vết và commit**

Run: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f11-hom-nay-lich-dinh-duong`
Expected: `@BR-f11-hom-nay-lich-dinh-duong-024` và `@ADR-f11-hom-nay-lich-dinh-duong-008` có trong code + test (glossary.data.ts, glossary-page.component.ts/spec, student-plan.steps.ts).

```bash
git add frontend/projects/client/src/app/nutrition/nutrition.models.ts frontend/projects/client/src/app/nutrition/nutrition.models.spec.ts \
  frontend/projects/client/src/app/nutrition/nutrition-page.component.ts frontend/projects/client/src/app/nutrition/nutrition-page.component.html \
  frontend/projects/client/src/app/nutrition/nutrition-page.component.scss frontend/projects/client/src/app/nutrition/nutrition-page.component.spec.ts \
  frontend/projects/client/src/app/glossary/glossary.data.ts frontend/projects/client/src/app/glossary/glossary-page.component.ts \
  frontend/projects/client/src/app/glossary/glossary-page.component.html frontend/projects/client/src/app/glossary/glossary-page.component.scss \
  frontend/projects/client/src/app/glossary/glossary-page.component.spec.ts frontend/projects/client/src/app/app.routes.ts \
  frontend/e2e/steps/student-plan.steps.ts features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
git commit -m "feat(client-web): F11 T11 màn Dinh dưỡng và Thuật ngữ

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs"
```

---

---

## Self-review (to-plan)

1. **Spec coverage:** BR-f11-hom-nay-lich-dinh-duong-001→024 mỗi id có đúng một task Owns (`check-plan-ownership` exit 0); NFR-001/002 ở Task 4 (+ Task 5, 6 kiểm 404/403 cho lịch và dời), NFR-003 ở Task 6 (test đồng thời), NFR-004 ở Task 4/9 (một API cho Hôm nay, route lazy) + kiểm tay ở Task 9.
2. **Placeholder scan:** không còn TBD/TODO/"tương tự Task N"; mọi bước code có code đầy đủ.
3. **Type consistency:** chữ ký dùng chung ở "Ghép plan" §1 đã đối chiếu chéo giữa các phần (Task 4 `MyPlanApi`/`StudentPlanReader` public, Task 5 `SnapshotMovesAsync`, Task 9 model TS khớp DTO C#).
4. **UI marking:** Task 9, 10, 11 là `[UI]`, mỗi task nêu màn `HvHomNay`, `HvLich`, `HvDinhDuong`, `HvThuatNgu` có trong tech-design §3 "Thiết kế giao diện (UI)".
5. **Ownership:** `bash "D:/project/kv-engineering/kv-engineering/hooks/check-plan-ownership" 2026-12-14-f11-hom-nay-lich-dinh-duong` → OK.
6. **Lịch tag:** 50 → 37 (T4) → 29 (T5) → 8 (T6) → 6 (T7) → 1 (T8) → 0 (T11); Task 10 thêm 1 scenario `@web` không mang tag chờ.
