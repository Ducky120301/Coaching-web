---
doc-id: 2026-12-13-f10-chuyen-phase
status: ready
---

# F10 — Tổng kết, gia hạn, tạm dừng và chuyển phase (admin): Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). User mark Ready sau khi review. PO đã chốt OQ-01, OQ-02 của spec và OQ-01 của tech-design ngày 13/12/2026; plan hiện thực đúng spec + tech-design, không quyết lại.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Coach tổng kết phase (kết quả so với chỉ tiêu, kết luận bắt buộc, lý do và mục tiêu phase tiếp theo), gia hạn, tạm dừng, tiếp tục phase mà lịch còn lại không mất và các phase đã lên lịch phía sau chỉ bị lùi khi coach xác nhận; học viên đọc được kết luận của mình; dashboard và tiến độ F08 hiểu phase Tạm dừng (BR-f10-chuyen-phase-001→032, NFR-f10-chuyen-phase-001→003).

**Architecture:** Một nguồn tính lịch phase là value object `PhaseTimeline` (Domain/Plans) — ngày kết thúc dự kiến = bắt đầu + 7×số tuần − 1 + tổng ngày dừng, tuần n và "ngày tập" bỏ qua ngày dừng (ADR-002). `PhaseStatus.Paused` + khái niệm "phase sống" `IsLive()` thay cho Running ở mọi chỗ "chiếm chỗ" chương trình, index `UX_Phases_ProgramId_Live` (ADR-001). Khoảng dừng là entity con `PhasePause` (bảng `PhasePauses`, Liquibase v0.12.0). Đề xuất lùi tính bởi domain service `ScheduleShift.Plan`, có endpoint xem trước, lệnh ghi gửi lại `shifts` đã xác nhận và server tính lại dưới khoá chương trình (ADR-003). Kết luận lưu trên `Phases` (ADR-004), lịch sử dùng `AuditLogs` với action mới (ADR-005), Đạt/Chưa đạt do `PhaseResultEvaluator` từ `PhaseProgressCalculator` (ADR-006), học viên đọc qua `GET /api/client/me/phase-conclusions` (ADR-007), bản giáo án chờ lùi theo số ngày dừng (ADR-008). Web admin: màn AD07 `AdChuyenPhase` tại `/hoc-vien/:id/giao-an/:phaseId/tong-ket`.

**Tech Stack:** .NET 10, EF Core 10, SQL Server 2022, Liquibase 4.33, Reqnroll.xUnit, Testcontainers.MsSql · Angular (zoneless, standalone, Signals), Vitest · CucumberJS + Playwright (e2e `@web`).

## Global Constraints

Chép nguyên văn từ CLAUDE.md / spec / tech-design — mọi task ngầm bao gồm mục này.

- Làm trên nhánh `main`, không worktree, không JIRA. Không push. **Không bao giờ commit `.kv/`** (chỉ `git add` đúng các path của task).
- Dependency rule (CLAUDE.md): "`Api → Application → Domain`; `Infrastructure → Application, Domain`. Domain **không** tham chiếu EF Core, ASP.NET hay bất kỳ package hạ tầng nào." Không thêm package mới.
- DDD (CLAUDE.md): "Invariant nằm **trong aggregate** (method có tên nghiệp vụ: `Publish()`, `Pause()`, `CreateVersion(effectiveDate, reason)`…). Không set property trực tiếp từ bên ngoài. Không dùng anemic model." · "Chỉ tham chiếu aggregate khác bằng Id." · "Phase: `Draft → Scheduled → Running → Ended`, cộng thêm `Paused` ↔ `Running`. Mỗi chương trình có tối đa 1 phase `Running`. Phase **không tự kết thúc**: coach bấm Kết thúc. Phase `Scheduled` chỉ tự chạy khi không còn phase `Running`/`Paused`."
- Thời gian (CLAUDE.md): "Mọi phép tính ngày/tuần dùng `IClock` theo **giờ Việt Nam (UTC+7)**. DB lưu `DateTimeOffset`/UTC; ngày nghiệp vụ dùng `DateOnly`." · "Tuần thứ n = 7 ngày bắt đầu từ `phaseStart + 7*(n-1)`." · "Tuyệt đối không gọi `DateTime.Now` trong Domain/Application." (cũng không `DateTime.UtcNow`/`DateTimeOffset.Now`). Domain nhận `DateOnly today`; handler lấy `IClock.Today`.
- Quy ước chung (spec §1): "Quy ước chung: mọi ngày theo giờ Việt Nam; "hôm nay" là ngày Việt Nam hiện tại. Ngày kết thúc dự kiến của phase = ngày bắt đầu + số tuần × 7 − 1, cộng thêm tổng số ngày đã tạm dừng. Phase trong ví dụ: phase 2 bắt đầu 10/11, 4 tuần, kết thúc dự kiến 07/12."
- `ADR-f10-chuyen-phase-002` (tech-design): "ngày kết thúc dự kiến = `StartDate + 7×Weeks − 1 + tổng ngày dừng`; ngày `d` là ngày dừng nếu nằm trong một khoảng dừng; ngày tập thứ k = `d − số ngày dừng trước d`; tuần n và buổi trong ngày suy từ ngày tập. Khoảng đang mở tính tới hôm qua khi cần ngày kết thúc dự kiến tạm thời." → `Phase.Timeline` (khoảng mở chưa tính ngày nào) và `Phase.TimelineOn(today)` (khoảng mở tính tới hôm qua). Không chỗ nào ngoài `PhaseTimeline` tự cộng `7 × Weeks − 1`.
- `NFR-f10-chuyen-phase-001` (spec): "(Security) — Chỉ coach phụ trách học viên thực hiện được kết thúc, gia hạn, tạm dừng, tiếp tục, xác nhận lùi phase và sửa kết luận; học viên và coach khác bị từ chối, phase không đổi." · tech-design §3: "Tất cả admin route dưới `api/admin/phases/{id}`, phase của coach khác → 404 `phase.not_found`, học viên gọi → 403." · CLAUDE.md: "Học viên chỉ truy cập dữ liệu của mình. Kiểm tra ở tầng Application/query (lọc theo `StudentId` từ token), **không** chỉ ẩn trên UI." · "Ghi chú nội bộ của coach không bao giờ có trong DTO của `/api/client`."
- `NFR-f10-chuyen-phase-002` (spec): "(Consistency) — Mỗi thao tác kết thúc, gia hạn, tiếp tục kèm lùi phase là một đơn vị: hoặc mọi thay đổi (phase hiện tại, các phase bị lùi, kết luận, dòng lịch sử) cùng được lưu, hoặc không thay đổi nào được lưu; hai thao tác đồng thời trên cùng chương trình không tạo ra hai phase chồng ngày hay hai phase Đang chạy/Tạm dừng." · tech-design: "Lùi phase làm từ phase xa nhất về gần để không chồng ở bước trung gian; tất cả trong một transaction." Mọi lệnh ghi F10 chạy trong `IUnitOfWork.ExecuteInTransactionAsync` + `IPhaseRepository.LockProgramAsync`.
- `NFR-f10-chuyen-phase-003` (spec): "(Consistency) — Đề xuất lùi được tính lại tại thời điểm coach xác nhận; nếu các phase Đã lên lịch đã đổi so với đề xuất coach thấy thì thao tác bị từ chối và coach phải xem đề xuất mới."
- Mã lỗi (tech-design §3, nguyên văn): "409: `phase.pause_not_running`, `phase.resume_not_paused`, `phase.extend_not_running`, `phase.shift_confirmation_required` (extensions `shifts[]`), `phase.shift_stale` (extensions `shifts[]`), `phase.student_ended` (đã có). 400: `phase.conclusion_required`, `phase.conclusion_too_long`, `phase.next_note_too_long`, `phase.extend_weeks_invalid`, `phase.extend_over_max`, `phase.extend_end_past`, `phase.resume_schedule_unconfirmed`. `phase.end_not_running` giữ mã, message đổi thành "Chỉ kết thúc được phase đang chạy hoặc tạm dừng"." Mã 409 mới thêm vào `PhaseErrors.StateConflictCodes`. CLAUDE.md: "Lỗi nghiệp vụ → `DomainException`/Result, map ra `ProblemDetails` (400/404/409). Không trả stack trace." Plan thêm hai mã suy ra (không có trong bảng tech-design): `phase.reason_too_long` (400, lý do tạm dừng/tiếp tục/gia hạn > 500 ký tự) và `phase.conclusion_not_ended` (409, sửa kết luận phase chưa kết thúc).
- Schema (CLAUDE.md): "thêm changeset vào database/changelog/<version>/ (xml + scripts/*.sql + rollback/*.sql), KHÔNG dùng dotnet ef migrations". Changeset `database/changelog/v0.12.0/` theo khuôn `v0.11.0` (+ changeset tag `v0.12.0`, include vào `db.changelog-master.xml`). EF configuration chỉ map cột + quan hệ, không khai index.
- Quy ước code (CLAUDE.md): "Use case theo CQRS nhẹ: `Commands/` và `Queries/`, mỗi use case gồm 1 handler + 1 validator." (validator = kiểm tham số đầu handler) · "EF Core: mỗi entity 1 `IEntityTypeConfiguration`… Không dùng lazy loading." · "Target hiệu năng: API p95 < 500ms."
- Test (CLAUDE.md): "Domain test cho mọi invariant/business rule; integration test cho phân quyền (học viên A không đọc được dữ liệu học viên B, học viên không gọi được `/api/admin`)." Tên test bắt đầu bằng mã (`BR014_…`, `ADR003_…`, `NFR002_…`).
- Annotation truy vết: comment `// @` + id BR/ADR đầy đủ của F10 (vd. `// @BR-f10-chuyen-phase-014`, `// @ADR-f10-chuyen-phase-003`), id NFR không có `@` (vd. `NFR-f10-chuyen-phase-002`), tại code thực thi rule/quyết định và trên test (TS dùng `// @…`). Mỗi id do đúng một task "Owns"; task khác vẫn ghi comment id đó khi chạm.
- Living doc `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature`, `features/theo-doi/dashboard/viec-can-xu-ly.feature`: KHÔNG đổi câu chữ của scenario có sẵn; chỉ dời/xoá dòng tag `    @ignore @chua-lam-f10` (lịch ở mục "Ghép plan"). Ngoại lệ duy nhất: Task 10 thêm MỘT scenario `@web` theo tech-design §6 ("Một kịch bản e2e `@web` cho AD07 (tạm dừng rồi tiếp tục, kết thúc kèm kết luận)"). Reqnroll `missingOrPendingStepsOutcome: Error`; binding neo `^…$`, không nhóm bắt tuỳ chọn, mỗi câu step đúng một binding.
- Gỡ tag theo tiêu đề scenario — dùng hàm shell này (Git Bash), mỗi lần một tiêu đề đầy đủ:
  ```bash
  untag() { # $1 = file .feature, $2 = tiêu đề scenario đầy đủ (sau "Scenario: " / "Scenario Outline: ")
    awk -v t="$2" '/^    @ignore @chua-lam-f10$/ { held = $0; next }
      held != "" { title = $0; sub(/^    Scenario( Outline)?: /, "", title); if (title != t) print held; held = "" }
      { print }' "$1" > "$1.tmp" && mv "$1.tmp" "$1"; }
  ```
- FE (CLAUDE.md): "`docs/duobexiuuu-coaching-design.html` là **nguồn chuẩn duy nhất** về giao diện. Kích thước, màu sắc, font, cỡ chữ, khoảng cách, bo góc, chiều cao control, layout và câu chữ phải **giống prototype**. Không tự "cải tiến", không dùng giá trị mặc định của thư viện UI" · "Không hard-code mã màu trong component. Luôn dùng `var(--…)`." · "**Breakpoint duy nhất: 880px** (`wide = innerWidth >= 880`)." · "H1 trang: ≥ 880px lấy **đúng cỡ của từng page trong prototype** …; < 880px dùng **38px**." · "Thang cỡ chữ đang dùng: 11 · 11.5 · 12 · 13 · 13.5 · **14 (mặc định)** · 15 · 16 · 20 · 22 · 24 · 26 · 34 · 48px." · "Tiếng Việt là ngôn ngữ UI duy nhất ở MVP. Định dạng ngày `dd/MM`, tuần `dd/MM–dd/MM`, số thập phân dùng dấu phẩy (0,3 kg)." · "So sánh trực quan với prototype ở 2 độ rộng **390px** và **≥ 1280px** trước khi coi là xong." · "Accessibility giữ như prototype: `aria-current="page"` cho nav active, `aria-label` cho nav, `aria-hidden` cho icon trang trí." Page key `AdChuyenPhase` (bản trích `.kv/sdd/f10-prototype-AdChuyenPhase.txt`): chép đúng giá trị inline style + câu chữ. Phần không có trong prototype ghi *(suy ra)* trong comment.
- Lệnh verify (máy ít RAM — chạy test **từng project một**, dừng docker compose trước khi chạy suite backend):
  - `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
  - FE: `cd frontend && npx ng test admin --watch=false --include="**/plans/<spec>.spec.ts"`; tổng `npx ng test admin --watch=false && npx tsc -p projects/admin/tsconfig.app.json --noEmit && npx ng build admin`.
  - e2e (Task 10): `cd frontend && npm run e2e -- --name "Coach tạm dừng, tiếp tục rồi kết thúc phase trên màn tổng kết"` trên compose (`AUTH_PERMIT_PER_MINUTE=1000` trong `deploy/.env`).
  - Truy vết: `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-13-f10-chuyen-phase`.
- Commit message dạng `feat(plans): F10 T<N> …` (Task 9–10: `feat(admin-web): F10 T<N> …`, Task 1: `refactor(plans): F10 T1 …`), kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
  ```

---

## File Structure

```
database/changelog/
  v0.12.0/changelog.xml, 0001-phase-pause-conclusion.xml                          C  Task 2
  v0.12.0/scripts/0001-phase-pause-conclusion.sql                                 C  Task 2
  v0.12.0/rollback/0001-phase-pause-conclusion.rollback.sql                       C  Task 2
  db.changelog-master.xml                                                         M  Task 2
backend/src/Coaching.Domain/Plans/
  PhaseTimeline.cs (PhaseWeek, PhaseTimeline)                                     C  Task 1; thay toàn bộ Task 3 (+PausePeriod)
  PhaseCalendar.cs                                                                M  Task 1 (uỷ quyền cho PhaseTimeline)
  PhaseStatus.cs, PhaseStatusExtensions.cs, PhasePause.cs                         M/C Task 2; PhasePause M Task 3
  PhaseTransition.cs (PhaseStateCodes)                                            M  Task 2, 3, 4, 5, 6
  Phase.cs                                                                        M  Task 1, 2, 3, 4, 5, 6
  PhaseResume.cs (PhaseResume, ResumePlan, ResumeSession)                         C  Task 3
  PhaseVersion.cs                                                                 M  Task 3 (ShiftEffectiveDate)
  ScheduleShift.cs (PlannedShift, ScheduleShift)                                  C  Task 4
  PhaseExtension.cs                                                               C  Task 5
  PhaseSchedule.cs                                                                M  Task 2
  ActivityTarget.cs                                                               M  Task 8 (IsMetBy)
backend/src/Coaching.Domain/Tracking/
  DashboardSnapshot.cs, PlannedSchedule.cs, CoachTaskRules.cs, PhaseProgressCalculator.cs   M Task 1, 7
  PhaseResultEvaluator.cs (PhaseVerdict, PhaseResult, PhaseResultEvaluator)       C  Task 8
backend/src/Coaching.Application/
  Plans/LivePhaseLoader.cs (LivePhaseLoader, LivePhaseContext, PhaseChangeReason) C  Task 2
  Plans/PhaseChangeDtos.cs                                                        C  Task 3; M Task 4, 5, 6, 8
  Plans/PhaseChangeViews.cs, ShiftConfirmation.cs                                 C  Task 4
  Plans/PhaseAudit.cs, PhaseErrors.cs, PhaseDtos.cs, PhaseOverlap.cs              M  Task 1–6
  Plans/Commands/PausePhase.cs                                                    C  Task 2
  Plans/Commands/ResumePhase.cs                                                   C  Task 3; M Task 4
  Plans/Commands/ExtendPhase.cs                                                   C  Task 5
  Plans/Commands/EndPhase.cs, PublishPhase.cs                                     M  Task 6 / Task 2
  Plans/Commands/ReviseConclusion.cs                                              C  Task 6
  Plans/Queries/PreviewResume.cs                                                  C  Task 3; M Task 4
  Plans/Queries/PreviewExtend.cs                                                  C  Task 5
  Plans/Queries/GetPhaseSummary.cs                                                C  Task 8
  Plans/Queries/GetPublishCheck.cs                                                M  Task 2
  Client/Queries/ListMyPhaseConclusions.cs                                        C  Task 6
  Tracking/PhaseProgressLoader.cs                                                 C  Task 8
  Tracking/Queries/GetPhaseProgress.cs                                            M  Task 1, 7, 8
  DependencyInjection.cs                                                          M  Task 2, 3, 5, 6, 8
backend/src/Coaching.Infrastructure/
  Persistence/Configurations/PhasePauseConfiguration.cs                           C  Task 2
  Persistence/Configurations/PhaseConfiguration.cs                                M  Task 1, 2, 6
  Persistence/Repositories/PhaseRepository.cs                                     M  Task 2
  Audit/PhaseHistoryReader.cs                                                     M  Task 2
  Tracking/DashboardSnapshotReader.cs                                             M  Task 1, 7
backend/src/Coaching.Api/Controllers/
  Admin/PhasesController.cs                                                       M  Task 2, 3, 5, 6, 8
  Client/PhaseConclusionsController.cs                                            C  Task 6
backend/tests/ (C = tạo, M = sửa)
  Coaching.Domain.Tests/Plans/PhaseTimelineTests.cs                               C  Task 1; M Task 3
  Coaching.Domain.Tests/Plans/PhasePauseTests.cs                                  C  Task 2
  Coaching.Domain.Tests/Plans/PhaseResumeTests.cs                                 C  Task 3
  Coaching.Domain.Tests/Plans/ScheduleShiftTests.cs                               C  Task 4
  Coaching.Domain.Tests/Plans/PhaseExtendTests.cs                                 C  Task 5
  Coaching.Domain.Tests/Plans/PhaseConclusionTests.cs                             C  Task 6
  Coaching.Domain.Tests/Tracking/PhasePauseTrackingTests.cs                       C  Task 7
  Coaching.Domain.Tests/Tracking/PhaseResultEvaluatorTests.cs                     C  Task 8
  Coaching.Application.Tests/Plans/PausePhaseHandlerTests.cs, PhaseChangeAuditTests.cs  C Task 2
  Coaching.Application.Tests/Plans/ResumePhaseHandlerTests.cs                     C  Task 3; M Task 4
  Coaching.Application.Tests/Plans/ExtendPhaseHandlerTests.cs                     C  Task 5
  Coaching.Application.Tests/Plans/EndPhaseConclusionHandlerTests.cs              C  Task 6
  Coaching.Api.IntegrationTests/Plans/PhaseChangeRequests.cs                      C  Task 2; M Task 3, 4
  Coaching.Api.IntegrationTests/Plans/PhasePauseApiTests.cs                       C  Task 2
  Coaching.Api.IntegrationTests/Plans/PhaseResumeApiTests.cs                      C  Task 3
  Coaching.Api.IntegrationTests/Plans/PhaseShiftApiTests.cs                       C  Task 4
  Coaching.Api.IntegrationTests/Plans/PhaseExtendApiTests.cs                      C  Task 5
  Coaching.Api.IntegrationTests/Plans/PhaseChangeAccessTests.cs, MyPhaseConclusionsApiTests.cs  C Task 6
  Coaching.Api.IntegrationTests/Plans/PhaseSummaryApiTests.cs                     C  Task 8
  Coaching.Acceptance/Support/PhaseChangeApi.cs                                   C  Task 2; M Task 3, 5, 6, 8
  Coaching.Acceptance/Support/PhaseStateSeeder.cs                                 M  Task 2, 3, 6, 8
  Coaching.Acceptance/Support/PhaseLifecycleApi.cs                                M  Task 6 (kết luận mặc định)
  Coaching.Acceptance/Steps/PhasePauseSteps.cs                                    C  Task 2
  Coaching.Acceptance/Steps/PhaseResumeSteps.cs                                   C  Task 3
  Coaching.Acceptance/Steps/PhaseShiftSteps.cs                                    C  Task 4
  Coaching.Acceptance/Steps/PhaseExtendSteps.cs                                   C  Task 5
  Coaching.Acceptance/Steps/PhaseConclusionSteps.cs                               C  Task 6; M Task 8
  Coaching.Acceptance/Steps/PhasePauseTrackingSteps.cs                            C  Task 7
  Coaching.Acceptance/Steps/PhaseSummarySteps.cs                                  C  Task 8
features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature                          M  Task 1 (dời tag), Task 2–8 (gỡ tag), Task 10 (+1 scenario @web)
features/theo-doi/dashboard/viec-can-xu-ly.feature                                M  Task 7 (gỡ tag)
frontend/projects/admin/src/app/
  plans/plan.models.ts (+spec), plans/plans.api.ts                                M  Task 9, 10
  plans/phase-summary.component.{ts,html,scss,spec.ts}                            C  Task 9; M Task 10
  plans/phase-list.component.{ts,spec.ts}                                         M  Task 9
  plans/phase-end-panel.component.{ts,spec.ts}                                    D  Task 9
  shell/admin-shell.component.{ts,spec.ts}, shell/viewed-student.{ts,spec.ts}     M  Task 9
  app.routes.ts                                                                   M  Task 9
frontend/e2e/steps/phase-summary.steps.ts, frontend/e2e/support/world.ts          C/M Task 10
```

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Prefactor `PhaseTimeline`: mọi phép tính ngày kết thúc / tuần / buổi theo ngày đi qua nó; dời tag living doc xuống từng scenario | — |
| 2 | Liquibase v0.12.0 (toàn bộ schema F10) + `PhaseStatus.Paused` + `IsLive()` + `PhasePause` + `Phase.Pause` + `POST …/pause` + Running→IsLive + chặn học viên Đã kết thúc + hạ tầng audit F10 | BR 014, 015, 016, 017, 025, 026, 029 · ADR 001, 002, 005 |
| 3 | Tiếp tục: `PhaseTimeline` có khoảng dừng, xác nhận lịch, lùi bản chờ, `GET …/resume-preview` (chưa có đề xuất lùi) | BR 018, 019, 020, 021, 022 · ADR 008 |
| 4 | `ScheduleShift.Plan` + xác nhận lùi khi tiếp tục (`shift_confirmation_required` / `shift_stale`, lùi từ xa về gần trong một transaction, `phase.shifted`) + test đồng thời | BR 013, 024, 030 · NFR 002, 003 · ADR 003 |
| 5 | Gia hạn + `GET …/extend-preview` (dùng lại `ScheduleShift`) | BR 008, 009, 010, 011, 012 |
| 6 | Kết thúc kèm kết luận (từ Running/Paused, đóng khoảng dừng), `PUT …/conclusion`, `GET /api/client/me/phase-conclusions`, step F06a gửi kết luận mặc định | BR 001–007 · NFR 001 · ADR 004, 007 |
| 7 | Dashboard / tiến độ hiểu phase Tạm dừng (không Sắp hết/Quá hạn, CurrentPhase, vị trí, ngày dừng không là buổi dự kiến) | BR 023, 031, 032 |
| 8 | `PhaseResultEvaluator` + `ActivityTarget.IsMetBy` + `GET …/summary` | BR 027, 028 · ADR 006 |
| 9 | [UI] Màn AD07 "Tổng kết và chuyển phase" (đọc, kết thúc kèm kết luận, sửa kết luận, lịch sử), phase-list bỏ panel kết thúc, rail | — |
| 10 | [UI] AD07: gia hạn, tạm dừng, tiếp tục (xem trước + xác nhận lịch / đề xuất lùi) + e2e `@web` | — |

Thứ tự bắt buộc 1 → 2 → … → 10.

---

## Ghép plan (đọc trước khi chạy)

1. **Ranh giới đã chốt (không lệch cấu trúc PO đưa), ghi chú:**
   - `PhaseTimeline` có ở Task 1 (chưa có khoảng dừng — kết quả y hệt `PhaseCalendar`); Task 3 thay toàn bộ file để có `PausePeriod`. Task 2 đã lưu khoảng dừng mở nhưng mọi phép tính lúc đó coi khoảng mở là 0 ngày (đúng với Task 2: chưa có tiếp tục).
   - Scenario chỉ chạy được khi đủ step của nhiều task nên có scenario gỡ tag ở task KHÁC task sở hữu BR (bảng mục 4). Ví dụ "Tiếp tục không chồng phase sau thì không cần xác nhận lùi" (BR-024, Task 4 sở hữu) gỡ tag ở Task 3; "Phase trước đã tiếp tục rồi kết thúc…" (BR-016, Task 2) gỡ ở Task 6.
   - Từ Task 6 đến hết Task 9, panel "Kết thúc phase" cũ trên màn Giáo án (`phase-end-panel`) không gửi kết luận nên nhận 400 `phase.conclusion_required` — chấp nhận tạm (không e2e nào dùng panel đó); Task 9 xoá panel và chuyển kết thúc sang AD07.
   - BR-017 (phase Tạm dừng): câu từ chối "đang có phase tạm dừng" thắng cả lỗi chồng ngày; với phase Đang chạy giữ thứ tự F06a (chồng ngày trước) để không đổi kịch bản F06a.
   - `PositionKind.Paused` có sẵn từ F08 (học viên tạm dừng coaching, câu "Tạm dừng từ dd/MM") được dùng lại cho phase Tạm dừng (Date = ngày tạm dừng phase) — đây là "vị trí Paused" của tech-design, frontend không cần mã mới.
   - Khoảng dừng mở (ADR-002): phase đang Tạm dừng hiển thị ngày kết thúc GỐC ở danh sách/chi tiết (khoảng mở tính 0 ngày) cho tới khi tiếp tục; chỉ màn tổng kết, xem trước tiếp tục và tiến độ tính khoảng mở tới hôm qua. Đây là thiết kế, không phải lỗi khi review UI Task 9.
2. **Chữ ký dùng chung (task định nghĩa ghi trong ngoặc — task sau KHÔNG định nghĩa lại):**
   - Domain (Task 1): `sealed record PhaseWeek(int Number, DateOnly Start, DateOnly End)` (Task 3 thêm `int PausedDays = 0`); `sealed class PhaseTimeline` — `static Of(DateOnly start, int weeks)`, `Start`, `Weeks`, `EndDate`, `DateOfTrainingDay(int)`, `TrainingDayOf(DateOnly) : int?`, `ScheduleDateOf(DateOnly) : DateOnly?`, `WeekOf(DateOnly) : int?`, `WeekRange(int) : PhaseWeek`, `WeekRanges() : IReadOnlyList<PhaseWeek>`; `Phase.Timeline`; `PhaseSnapshot.Timeline`; `PlannedSchedule.LastDayOf(PhaseStatus, PhaseTimeline, DateOnly?, DateOnly)`.
   - Domain (Task 2): `PhaseStatus.Paused`; `PhaseStatusExtensions.IsLive(this PhaseStatus)`; `PhasePause : Entity<Guid>` (`PhaseId, PausedOn, ResumedOn, IsOpen`, `internal static Start(Guid, DateOnly)`); `Phase.Pauses`, `Phase.PausedSince`, `Phase.Pause(DateOnly today) : PhaseTransition`; `PhaseStateCodes.PauseNotRunning`.
   - Application (Task 2): `LivePhaseLoader.LoadAsync(IPhaseRepository, IStudentRepository, Guid coachId, Guid id, byte[] version, CancellationToken) : Task<Result<LivePhaseContext>>`, `LivePhaseLoader.RejectEndedCoaching(Student) : Error?`; `record LivePhaseContext(Phase Phase, Student Student, IReadOnlyList<Phase> ProgramPhases)`; `PhaseChangeReason.MaxLength`, `PhaseChangeReason.Trim(string?) : string?`; `PhaseAudit.Paused/Resumed/Extended/Shifted`, `record PhaseChange(...)`, `PhaseAudit.ChangeDetails(PhaseChange)`, `PhaseAudit.RecordChange(IAuditLog, string, Guid, PhaseChange)`; `PhaseAuditDetails` + `PhaseHistoryItemDto` thêm `WeeksAdded, PreviousEnd, NewEnd, PausedDays, PreviousStart, NewStart`; `PhaseErrors.PauseNotRunning`, `ReasonTooLong`, `LiveExists(Phase)`; `PausePhaseCommand(string? Version, string? Reason = null)`, `PausePhaseHandler`; `PhaseDetailDto.PausedSince`.
   - Domain (Task 3): `record PausePeriod(DateOnly From, DateOnly? Until)`; `PhaseTimeline.Of(DateOnly, int, IEnumerable<PausePeriod>, DateOnly? openUntil = null)`, `PausedDays`, `IsPausedOn(DateOnly)`; `Phase.PausePeriods`, `Phase.TimelineOn(DateOnly)`, `Phase.PlanResume(DateOnly) : ResumePlan`, `Phase.Resume(DateOnly) : PhaseResume`; `record PhaseResume(PhaseTransition Transition, int PausedDays, DateOnly PreviousEnd, DateOnly NewEnd)`; `record ResumePlan(DateOnly ResumeOn, int PausedDays, DateOnly NewEndDate, IReadOnlyList<ResumeSession> Sessions)`; `record ResumeSession(DateOnly Date, string Name)`; `PhaseVersion.ShiftEffectiveDate(int)`.
   - Application (Task 3): `ResumePhaseCommand(string? Version, bool? ScheduleConfirmed, string? Reason = null)` (Task 4 thêm `IReadOnlyList<ConfirmedShiftDto>? Shifts = null`); `ResumePhaseHandler`; `PreviewResumeHandler`; DTO `ShiftItemDto(Guid PhaseId, string Name, DateOnly PreviousStart, DateOnly NewStart)`, `ResumeSessionDto(DateOnly Date, string Name)`, `ResumePreviewDto(DateOnly ResumeOn, int PausedDays, DateOnly NewEndDate, IReadOnlyList<ResumeSessionDto> RemainingSessions, IReadOnlyList<ShiftItemDto> Shifts)`, `PausePeriodDto(DateOnly PausedOn, DateOnly? ResumedOn)`; `WeekRangeDto` thêm `int PausedDays = 0`; `PhaseDetailDto.Pauses`.
   - Domain (Task 4): `record PlannedShift(Guid PhaseId, DateOnly PreviousStart, DateOnly NewStart)`; `ScheduleShift.Plan(IReadOnlyList<Phase>, Guid livePhaseId, DateOnly newEnd)`; `Phase.ShiftStart(DateOnly) : DateOnly`.
   - Application (Task 4): `ConfirmedShiftDto(Guid PhaseId, DateOnly NewStart)`; `ShiftConfirmation.Verify(IReadOnlyList<PlannedShift>, IReadOnlyList<ConfirmedShiftDto>?, IReadOnlyList<Phase>) : Error?`, `ShiftConfirmation.Apply(IAuditLog, IReadOnlyList<PlannedShift>, IReadOnlyList<Phase>)`; `PhaseChangeViews.Shifts(...)`; `PhaseErrors.ShiftConfirmationRequired(...)`, `ShiftStale(...)`.
   - Domain (Task 5): `record PhaseExtension(int WeeksAdded, DateOnly PreviousEnd, DateOnly NewEnd)`; `Phase.ExtendedEnd(int weeks, DateOnly today)`, `Phase.Extend(int weeks, DateOnly today)`.
   - Application (Task 5): `ExtendPhaseCommand(string? Version, int? Weeks, string? Reason = null, IReadOnlyList<ConfirmedShiftDto>? Shifts = null)`, `ExtendPhaseHandler`, `PreviewExtendHandler`, `ShiftPreviewDto(DateOnly NewEndDate, IReadOnlyList<ShiftItemDto> Shifts)`.
   - Domain (Task 6): `Phase.ConclusionMaxLength`, `Conclusion`, `NextPhaseNote`, `ConclusionUpdatedAt`, `ConclusionUpdatedByUserId`; `Phase.End(DateOnly today, string? conclusion, string? nextPhaseNote = null, Guid? actorUserId = null, DateTimeOffset? now = null)`; `Phase.ReviseConclusion(string?, Guid, DateTimeOffset)`.
   - Application (Task 6): `EndPhaseCommand(string? Version, string? NextStart = null, string? Reason = null, string? Conclusion = null, string? NextPhaseNote = null)`; `ReviseConclusionCommand(string? Conclusion)`, `ReviseConclusionHandler`; `PhaseConclusionDto(string Conclusion, DateTimeOffset? UpdatedAt, string? UpdatedBy)`; `MyPhaseConclusionDto(string PhaseName, DateOnly StartDate, DateOnly EndedOn, string Conclusion)`; `ListMyPhaseConclusionsHandler`; `PhaseDetailDto.Conclusion/NextPhaseNote/ConclusionUpdatedAt`.
   - Domain (Task 7): `PhaseSnapshot(..., IReadOnlyList<PausePeriod>? Pauses = null)` + `PausedSince`; `PlannedSchedule.Fixed(..., PhaseTimeline? timeline = null)`, `PlannedSchedule.IsPausedOn(DateOnly)`.
   - Domain (Task 8): `ActivityTarget.IsMetBy(decimal)`; `enum PhaseVerdict { Met, NotMet, NotEvaluated, NoData }`; `record PhaseResult(TrackedMetric? Metric, MetricTarget Target, decimal? Start, decimal? End, SessionCount? Sessions, PhaseVerdict Verdict)`; `PhaseResultEvaluator.Evaluate(PhaseProgress)`.
   - Application (Task 8): `PhaseProgressLoader.LoadAsync(ITrackingRepository, Phase, DateOnly, CancellationToken)`; DTO `PhaseResultDto`, `NextPhaseSummaryDto`, `PhaseSummaryDto` (namespace `Coaching.Application.Plans` — KHÁC `Coaching.Application.Tracking.PhaseSummaryDto` của F08; file nào import cả hai namespace thì ghi đầy đủ namespace); `GetPhaseSummaryHandler`.
3. **Constructor cuối cùng** (test dựng tay đúng thứ tự):
   - `PausePhaseHandler(CurrentCoach, IStudentRepository, IPhaseRepository, IUnitOfWork, IAuditLog, IClock, PhaseActivation)` (Task 2).
   - `ResumePhaseHandler(CurrentCoach, IStudentRepository, IPhaseRepository, IUnitOfWork, IAuditLog, IClock, PhaseActivation)` (Task 3, giữ ở Task 4); `PreviewResumeHandler(CurrentCoach, IPhaseRepository, IClock)` (Task 3, giữ).
   - `ExtendPhaseHandler(CurrentCoach, IStudentRepository, IPhaseRepository, IUnitOfWork, IAuditLog, IClock, PhaseActivation)`; `PreviewExtendHandler(CurrentCoach, IPhaseRepository, IClock)` (Task 5).
   - `EndPhaseHandler` giữ chữ ký F06a; `ReviseConclusionHandler(CurrentCoach, IPhaseRepository, IUnitOfWork, IClock)`; `ListMyPhaseConclusionsHandler(IStudentRepository, IPhaseRepository, ICurrentUser)` (Task 6).
   - `GetPhaseSummaryHandler(CurrentCoach, IStudentRepository, IPhaseRepository, ITrackingRepository, IPhaseHistoryReader, ICoachRepository, IClock)` (Task 8).
   - Acceptance: `PhaseChangeApi(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, AccountApi accounts)` (Task 2) → `PhaseChangeApi(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, AccountApi accounts, PhaseApi phases, StudentApi students)` (Task 3, giữ đến hết). Build bật `TreatWarningsAsErrors` nên tham số constructor chưa dùng (CS9113) làm đỏ build — chỉ thêm tham số ở task bắt đầu dùng nó.
4. **Lịch tag living doc.** Task 1 đổi dòng 1 `@api @ignore @chua-lam-f10` → `@api` và thêm dòng `    @ignore @chua-lam-f10` ngay trên mọi `    Scenario:` / `    Scenario Outline:` (71 dòng). `viec-can-xu-ly.feature` đã có tag ở từng scenario (5 dòng). Task sau gỡ bằng `untag`. Số dòng còn lại (`grep -c "@chua-lam-f10" <file>`):

   | Sau task | `tong-ket-chuyen-phase.feature` | `viec-can-xu-ly.feature` |
   |---|---|---|
   | 1 | 71 | 5 |
   | 2 | 60 (gỡ 11) | 5 |
   | 3 | 47 (gỡ 13) | 5 |
   | 4 | 42 (gỡ 5) | 5 |
   | 5 | 21 (gỡ 21) | 5 |
   | 6 | 4 (gỡ 17) | 5 |
   | 7 | 3 (gỡ 1) | 0 (gỡ 5) |
   | 8 | 0 (gỡ 3) | 0 |

   Task 10 thêm scenario `@web` (không mang tag chờ). NFR-002 mang `@integration` ở Rule → vẫn chạy trong filter `Category!=web&Category!=manual`.
5. **"Hôm nay" của acceptance.** Background đặt 04/12/2026 00:00 giờ VN; "hôm nay là …" sau đó dùng `StudentApi.MoveClockToAsync` (tua lùi = dựng lại host trên cùng DB). Phase "đang chạy từ 10/11/2026, 4 tuần" dựng bằng `PhaseLifecycleApi.SeedRunningAsync` (DB, không phiên bản). Trạng thái Tạm dừng và khoảng dừng dựng bằng `PhaseStateSeeder` (ghi thẳng `Phases` + `PhasePauses`, không ghi AuditLogs) — nên "lịch sử có thêm đúng một dòng" chỉ thấy dòng do When tạo.
6. **Step binding — chủ sở hữu:** Task 2 `PhasePauseSteps`, Task 3 `PhaseResumeSteps`, Task 4 `PhaseShiftSteps`, Task 5 `PhaseExtendSteps`, Task 6 `PhaseConclusionSteps`, Task 7 `PhasePauseTrackingSteps`, Task 8 `PhaseSummarySteps` (Task 8 sửa thân một method của `PhaseConclusionSteps`). Dùng lại binding có sẵn (KHÔNG bind lại): `coach "…" đã đăng nhập`, `hôm nay là "…" theo giờ Việt Nam` (StudentRegistrationSteps), `học viên "…" có phase "…" đang chạy từ "…", N tuần` / `… đã lên lịch bắt đầu "…"` (+`, N tuần`) / `… đã kết thúc ngày "…"` / `… ở dạng nháp`, `học viên đó có phase "…" đã lên lịch bắt đầu "…"` (+`, N tuần`), `thời điểm hiện tại là "…" theo giờ Việt Nam`, `phase "…" đang chạy` / `vẫn đang chạy` / `vẫn đã lên lịch` / `vẫn là nháp` / `vẫn đã kết thúc` / `đã lên lịch bắt đầu "…"` / `vẫn đã lên lịch bắt đầu "…"` (PhaseLifecycleSteps), `coach phát hành phase "…"` (PhasePublishSteps), `phase "…" đã kết thúc` / `đã kết thúc, ngày kết thúc "…"` / `việc kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ` (PhaseEndSteps), `phase "…" có N tuần` (PhaseSteps), `học viên "…" có phase đang chạy từ "…", N tuần`, `coach xem việc cần xử lý`, `học viên "…" thuộc nhóm "…"` / `không thuộc nhóm "…"` (DashboardSteps).
7. **Fail tạm chấp nhận:** không có — scenario chưa chạy được bị `@ignore`. Sau mỗi task backend, suite acceptance (filter `Category!=web&Category!=manual`) phải xanh; sau mỗi task, mọi test project đã chạm phải xanh.

---
### Task 1: Prefactor — `PhaseTimeline` là nguồn duy nhất của ngày kết thúc, tuần, buổi theo ngày; dời tag living doc

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/PhaseTimeline.cs`
- Modify: `backend/src/Coaching.Domain/Plans/PhaseCalendar.cs`, `backend/src/Coaching.Domain/Plans/Phase.cs` (`EndDate`, `Timeline`, `SessionOn`)
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` (Ignore `Timeline`)
- Modify: `backend/src/Coaching.Application/Plans/PhaseOverlap.cs`, `backend/src/Coaching.Application/Plans/PhaseDtos.cs`, `backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs`
- Modify: `backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs`, `DashboardSnapshot.cs`, `CoachTaskRules.cs`, `PhaseProgressCalculator.cs`; `backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/PhaseTimelineTests.cs`
- Modify: `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` (dời tag)

**Interfaces:**
- Consumes (có sẵn): `Phase.StartDate/Weeks/_sessions`, `PhaseSession.WeekdayOf(DateOnly)`, `PhaseFixtures.Draft/WithSessions`, `PlannedSchedule.LastDayOf(PhaseStatus, DateOnly, int, DateOnly?, DateOnly)`, `PhaseSnapshot`, `CoachTaskRules.PositionOf`.
- Produces:
  ```csharp
  // Domain/Plans/PhaseTimeline.cs
  public sealed record PhaseWeek(int Number, DateOnly Start, DateOnly End);
  public sealed class PhaseTimeline
  {
      public static PhaseTimeline Of(DateOnly start, int weeks);
      public DateOnly Start { get; }  public int Weeks { get; }  public DateOnly EndDate { get; }
      public DateOnly DateOfTrainingDay(int index);
      public int? TrainingDayOf(DateOnly day);
      public DateOnly? ScheduleDateOf(DateOnly day);
      public int? WeekOf(DateOnly day);
      public PhaseWeek WeekRange(int number);
      public IReadOnlyList<PhaseWeek> WeekRanges();
  }
  // Phase: public PhaseTimeline Timeline { get; }   EndDate => Timeline.EndDate
  // PhaseSnapshot: public PhaseTimeline Timeline { get; }
  // PlannedSchedule: public static DateOnly LastDayOf(PhaseStatus status, PhaseTimeline timeline, DateOnly? endedOn, DateOnly today)
  ```

**Owns:** — (prefactor giữ nguyên hành vi)

- [x] **Step 1: Domain test `PhaseTimeline` (đỏ — chưa có lớp)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseTimelineTests.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>
/// F10 Task 1 (prefactor): PhaseTimeline là nguồn duy nhất của ngày kết thúc dự kiến, tuần n, ngày tập — chưa có khoảng tạm dừng nên kết quả y
/// hệt PhaseCalendar (@ADR-f10-chuyen-phase-002, Task 3 thêm khoảng dừng).
/// </summary>
public sealed class PhaseTimelineTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    // @BR-f05a-phase-buoi-tap-007 @ADR-f10-chuyen-phase-002: 10/11 + 4 tuần → 07/12
    [Fact]
    public void ADR002_End_date_is_start_plus_7_weeks_minus_1()
    {
        var timeline = PhaseTimeline.Of(D(11, 10), 4);

        Assert.Equal(D(12, 7), timeline.EndDate);
        Assert.Equal(PhaseCalendar.EndDate(D(11, 10), 4), timeline.EndDate);
    }

    // @BR-f05a-phase-buoi-tap-006: tuần n = 7 ngày từ ngày bắt đầu + 7×(n−1)
    [Fact]
    public void ADR002_Week_ranges_follow_the_start_date()
    {
        var weeks = PhaseTimeline.Of(D(11, 10), 4).WeekRanges();

        Assert.Equal(new[]
        {
            new PhaseWeek(1, D(11, 10), D(11, 16)),
            new PhaseWeek(2, D(11, 17), D(11, 23)),
            new PhaseWeek(3, D(11, 24), D(11, 30)),
            new PhaseWeek(4, D(12, 1), D(12, 7)),
        }, weeks);
    }

    // CoachTaskRules / tiến độ F08: ngày quá hạn vẫn có tuần (tuần 5 của phase 4 tuần — BR-f08-dashboard-tien-do-029)
    [Theory]
    [InlineData(11, 10, 1)]
    [InlineData(11, 16, 1)]
    [InlineData(11, 17, 2)]
    [InlineData(12, 7, 4)]
    [InlineData(12, 8, 5)]
    public void ADR002_Week_of_a_day(int month, int day, int week) =>
        Assert.Equal(week, PhaseTimeline.Of(D(11, 10), 4).WeekOf(D(month, day)));

    // Ngày trước ngày bắt đầu không là ngày tập; chưa có ngày dừng thì ngày tập k = bắt đầu + k (ngày lịch giữ nguyên)
    [Fact]
    public void ADR002_Training_day_of_a_calendar_day()
    {
        var timeline = PhaseTimeline.Of(D(11, 10), 4);

        Assert.Null(timeline.TrainingDayOf(D(11, 9)));
        Assert.Null(timeline.WeekOf(D(11, 9)));
        Assert.Null(timeline.ScheduleDateOf(D(11, 9)));
        Assert.Equal(5, timeline.TrainingDayOf(D(11, 15)));
        Assert.Equal(D(11, 15), timeline.ScheduleDateOf(D(11, 15)));
        Assert.Equal(D(11, 15), timeline.DateOfTrainingDay(5));
    }

    // Phase.EndDate và Phase.SessionOn đi qua Timeline — kết quả như trước prefactor
    [Fact]
    public void ADR002_Phase_end_date_and_session_by_day_use_the_timeline()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(11, 10)), ("Push", 0, 1)); // Push thứ Hai

        Assert.Equal(phase.Timeline.EndDate, phase.EndDate);
        Assert.Equal("Push", phase.SessionOn(D(11, 16))?.Name); // 16/11/2026 là thứ Hai
        Assert.Null(phase.SessionOn(D(11, 17)));
        Assert.Null(phase.SessionOn(D(12, 14))); // thứ Hai sau ngày kết thúc dự kiến 07/12
        Assert.Null(phase.SessionOn(D(11, 9))); // trước ngày bắt đầu
    }
}
```

- [x] **Step 2: Chạy — FAIL (biên dịch: `PhaseTimeline`, `PhaseWeek`, `Phase.Timeline` chưa có)**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseTimelineTests"`
Expected: FAIL — `error CS0246: The type or namespace name 'PhaseTimeline' could not be found`.

- [x] **Step 3: Tạo `PhaseTimeline`, `Phase.Timeline`, `PhaseCalendar` uỷ quyền**

`backend/src/Coaching.Domain/Plans/PhaseTimeline.cs`:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>Một tuần của phase: 7 ngày tập, từ <see cref="Start"/> tới <see cref="End"/> (ngày lịch).</summary>
public sealed record PhaseWeek(int Number, DateOnly Start, DateOnly End);

/// <summary>
/// @ADR-f10-chuyen-phase-002: NGUỒN DUY NHẤT của lịch phase — ngày kết thúc dự kiến, tuần n, ngày tập của một ngày lịch. Mọi chỗ cần các giá trị
/// này (Phase, PhaseOverlap, PlannedSchedule, PhaseSnapshot, DTO, CoachTaskRules, PhaseProgressCalculator) đi qua lớp này. Task 1 (prefactor) chưa
/// có khoảng tạm dừng: ngày tập thứ k (đếm từ 0) là ngày bắt đầu + k.
/// </summary>
public sealed class PhaseTimeline
{
    private PhaseTimeline(DateOnly start, int weeks)
    {
        Start = start;
        Weeks = weeks;
    }

    public static PhaseTimeline Of(DateOnly start, int weeks) => new(start, weeks);

    public DateOnly Start { get; }

    public int Weeks { get; }

    // @BR-f05a-phase-buoi-tap-007: ngày kết thúc dự kiến = bắt đầu + 7×số tuần − 1
    public DateOnly EndDate => Start.AddDays(7 * Weeks - 1);

    /// <summary>Ngày lịch của ngày tập thứ <paramref name="index"/> (đếm từ 0).</summary>
    public DateOnly DateOfTrainingDay(int index) => Start.AddDays(index);

    /// <summary>Ngày tập thứ mấy (đếm từ 0) của ngày lịch <paramref name="day"/>; trước ngày bắt đầu → null. Ngày quá hạn vẫn có số.</summary>
    public int? TrainingDayOf(DateOnly day) => day < Start ? null : day.DayNumber - Start.DayNumber;

    /// <summary>Ngày "theo lịch gốc" của <paramref name="day"/> (= bắt đầu + ngày tập) — lịch tuần mẫu xếp buổi theo thứ của ngày này.</summary>
    public DateOnly? ScheduleDateOf(DateOnly day) => TrainingDayOf(day) is { } index ? Start.AddDays(index) : null;

    /// <summary>@BR-f05a-phase-buoi-tap-006: tuần chứa ngày <paramref name="day"/> (tuần 1 từ ngày bắt đầu); trước ngày bắt đầu → null.</summary>
    public int? WeekOf(DateOnly day) => TrainingDayOf(day) is { } index ? index / 7 + 1 : null;

    /// <summary>@BR-f05a-phase-buoi-tap-006: tuần n gồm ngày tập 7(n−1) … 7n−1.</summary>
    public PhaseWeek WeekRange(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        return new PhaseWeek(number, DateOfTrainingDay(7 * (number - 1)), DateOfTrainingDay(7 * number - 1));
    }

    public IReadOnlyList<PhaseWeek> WeekRanges() => Enumerable.Range(1, Weeks).Select(WeekRange).ToList();
}
```

`backend/src/Coaching.Domain/Plans/PhaseCalendar.cs` — thay toàn bộ file:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// Lịch của phase theo ngày nghiệp vụ — giữ cho test F05a; code nghiệp vụ dùng <see cref="PhaseTimeline"/> (@ADR-f10-chuyen-phase-002).
/// </summary>
public static class PhaseCalendar
{
    // @BR-f05a-phase-buoi-tap-007
    public static DateOnly EndDate(DateOnly start, int weeks) => PhaseTimeline.Of(start, weeks).EndDate;

    // @BR-f05a-phase-buoi-tap-006
    public static IReadOnlyList<(int Number, DateOnly Start, DateOnly End)> Weeks(DateOnly start, int weeks) =>
        PhaseTimeline.Of(start, weeks).WeekRanges().Select(w => (w.Number, w.Start, w.End)).ToList();
}
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — thay hai dòng

```csharp
    // @BR-f05a-phase-buoi-tap-007
    public DateOnly EndDate => PhaseCalendar.EndDate(StartDate, Weeks);
```

bằng

```csharp
    /// <summary>@ADR-f10-chuyen-phase-002: lịch của phase (ngày kết thúc dự kiến, tuần, ngày tập) — một nguồn cho mọi phép tính ngày.</summary>
    public PhaseTimeline Timeline => PhaseTimeline.Of(StartDate, Weeks);

    // @BR-f05a-phase-buoi-tap-007
    public DateOnly EndDate => Timeline.EndDate;
```

và thay method `SessionOn` (gần cuối file):

```csharp
    /// <summary>@BR-f05a-phase-buoi-tap-013: lịch tuần mẫu áp y hệt mọi tuần — ngày trong phase có buổi xếp vào thứ của ngày đó.</summary>
    public PhaseSession? SessionOn(DateOnly date) =>
        date < StartDate || date > EndDate
            ? null
            : _sessions.SingleOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(date));
```

bằng

```csharp
    /// <summary>
    /// @BR-f05a-phase-buoi-tap-013 @ADR-f10-chuyen-phase-002: lịch tuần mẫu áp y hệt mọi tuần — buổi của một ngày là buổi xếp vào thứ của ngày
    /// "theo lịch gốc" (<see cref="PhaseTimeline.ScheduleDateOf"/>); ngoài phase → null.
    /// </summary>
    public PhaseSession? SessionOn(DateOnly date)
    {
        var timeline = Timeline;
        if (date > timeline.EndDate || timeline.ScheduleDateOf(date) is not { } scheduleDate)
            return null;
        return _sessions.SingleOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(scheduleDate));
    }
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` — ngay sau `builder.Ignore(p => p.EndDate);` thêm:

```csharp
        builder.Ignore(p => p.Timeline); // @ADR-f10-chuyen-phase-002: tính từ StartDate/Weeks (+ khoảng dừng từ Task 2), không lưu
```

- [x] **Step 4: Chạy test mới — PASS**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseTimelineTests"`
Expected: PASS.

- [x] **Step 5: Đưa mọi phép tính ngày còn lại qua `PhaseTimeline` (không đổi hành vi)**

`backend/src/Coaching.Application/Plans/PhaseOverlap.cs` — trong `FirstClash` thay

```csharp
        var to = start is null ? phase.EndDate : PhaseCalendar.EndDate(from, phase.Weeks);
```

bằng

```csharp
        // @ADR-f10-chuyen-phase-002: khoảng thử của phase chưa chạy (không có ngày dừng)
        var to = start is null ? phase.EndDate : PhaseTimeline.Of(from, phase.Weeks).EndDate;
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` — trong `PhaseDetailDto.From` thay

```csharp
        PhaseCalendar.Weeks(p.StartDate, p.Weeks).Select(w => new WeekRangeDto(w.Number, w.Start, w.End)).ToList(), // @BR-f05a-phase-buoi-tap-006
```

bằng

```csharp
        p.Timeline.WeekRanges().Select(w => new WeekRangeDto(w.Number, w.Start, w.End)).ToList(), // @BR-f05a-phase-buoi-tap-006 @ADR-f10-chuyen-phase-002
```

`backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs` — thay method `LastDayOf` bằng hai overload:

```csharp
    /// <summary>
    /// @BR-f08-dashboard-tien-do-029: phase Đang chạy giữ các ngày quá hạn tới hôm nay (coach chưa kết thúc); phase Đã kết thúc dừng ở ngày kết thúc
    /// thực tế; phase chưa chạy = ngày kết thúc dự kiến. Giữ cho test F08 — code nghiệp vụ gọi overload nhận <see cref="PhaseTimeline"/>.
    /// </summary>
    public static DateOnly LastDayOf(PhaseStatus status, DateOnly start, int weeks, DateOnly? endedOn, DateOnly today) =>
        LastDayOf(status, PhaseTimeline.Of(start, weeks), endedOn, today);

    /// <summary>@ADR-f10-chuyen-phase-002: như trên, ngày kết thúc dự kiến lấy từ <paramref name="timeline"/>.</summary>
    public static DateOnly LastDayOf(PhaseStatus status, PhaseTimeline timeline, DateOnly? endedOn, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        var planned = timeline.EndDate;
        return status switch
        {
            PhaseStatus.Ended => endedOn ?? planned,
            PhaseStatus.Running => today > planned ? today : planned,
            _ => planned,
        };
    }
```

và trong `PlannedSchedule.Of` thay `LastDayOf(phase.Status, phase.StartDate, phase.Weeks, phase.EndedOn, today)` bằng `LastDayOf(phase.Status, phase.Timeline, phase.EndedOn, today)`.

`backend/src/Coaching.Domain/Tracking/DashboardSnapshot.cs` — thay record `PhaseSnapshot`:

```csharp
/// <summary>@ADR-f08-dashboard-tien-do-004: một phase trong snapshot dashboard — chỉ cột Phases, không nạp nội dung.</summary>
public sealed record PhaseSnapshot(Guid Id, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn)
{
    /// <summary>@ADR-f10-chuyen-phase-002: lịch phase — một nguồn với Phase.</summary>
    public PhaseTimeline Timeline => PhaseTimeline.Of(StartDate, Weeks);

    /// <summary>Ngày kết thúc dự kiến (spec F08 §1, spec F10 §1).</summary>
    public DateOnly EndDate => Timeline.EndDate;
}
```

`backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs` — trong `ScheduleOf` thay

```csharp
                PlannedSchedule.LastDayOf(running.Status, running.StartDate, running.Weeks, running.EndedOn, today),
```

bằng

```csharp
                PlannedSchedule.LastDayOf(running.Status, PhaseTimeline.Of(running.StartDate, running.Weeks), running.EndedOn, today),
```

`backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs` — thay `PlannedSchedule.LastDayOf(phase.Status, phase.StartDate, phase.Weeks, phase.EndedOn, today)` bằng `PlannedSchedule.LastDayOf(phase.Status, phase.Timeline, phase.EndedOn, today)`.

`backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs` — trong `PositionOf` thay năm dòng cuối

```csharp
        var week = Math.Max(0, today.DayNumber - current.StartDate.DayNumber) / 7 + 1;
        if (week >= current.Weeks)
            return new PhasePosition(PositionKind.LastWeek, current.Weeks, current.Weeks, Date: current.EndDate);
        var from = current.StartDate.AddDays(7 * (week - 1));
        return new PhasePosition(PositionKind.Week, week, current.Weeks, from, from.AddDays(6));
```

bằng

```csharp
        // @ADR-f10-chuyen-phase-002: tuần theo lịch phase (trước ngày bắt đầu → tuần 1)
        var timeline = current.Timeline;
        var week = timeline.WeekOf(today) ?? 1;
        if (week >= current.Weeks)
            return new PhasePosition(PositionKind.LastWeek, current.Weeks, current.Weeks, Date: current.EndDate);
        var range = timeline.WeekRange(week);
        return new PhasePosition(PositionKind.Week, week, current.Weeks, range.Start, range.End);
```

`backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs` — trong `Calculate` thay

```csharp
            for (var number = 1; ; number++)
            {
                var from = phase.StartDate.AddDays(7 * (number - 1));
                // @BR-f08-dashboard-tien-do-023: chỉ tuần đã bắt đầu (phase quá hạn sang tuần 5 vẫn có tuần 5 — BR-f08-dashboard-tien-do-029)
                if (from > lastCounted)
                    break;
                var to = from.AddDays(6);
```

bằng

```csharp
            var timeline = phase.Timeline; // @ADR-f10-chuyen-phase-002
            for (var number = 1; ; number++)
            {
                var range = timeline.WeekRange(number);
                var from = range.Start;
                // @BR-f08-dashboard-tien-do-023: chỉ tuần đã bắt đầu (phase quá hạn sang tuần 5 vẫn có tuần 5 — BR-f08-dashboard-tien-do-029)
                if (from > lastCounted)
                    break;
                var to = range.End;
```

Kiểm không còn chỗ nào trong `backend/src` tự tính số tuần × 7:

Run: `grep -rn "PhaseCalendar\.\|7 \* (number\|7 \* (week\|7 \* weeks\|7 \* Weeks" backend/src --include=*.cs`
Expected: chỉ còn dòng trong `backend/src/Coaching.Domain/Plans/PhaseTimeline.cs` và `PhaseCalendar.cs`.

- [x] **Step 6: Dời tag chờ của living doc xuống từng scenario**

```bash
f=features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
sed -i '1s/^@api @ignore @chua-lam-f10$/@api/' "$f"
sed -i -E 's/^(    Scenario( Outline)?:)/    @ignore @chua-lam-f10\n\1/' "$f"
head -1 "$f"; grep -c "^    @ignore @chua-lam-f10$" "$f"
```
Expected: dòng 1 là `@api`; đếm được `71`.

- [x] **Step 7: Chạy lại toàn bộ — không đổi hành vi (từng project một)**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Plans|FullyQualifiedName~Tracking"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`

Expected: tất cả PASS (scenario F10 bị `@ignore`).

- [x] **Step 8: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/PhaseTimeline.cs backend/src/Coaching.Domain/Plans/PhaseCalendar.cs backend/src/Coaching.Domain/Plans/Phase.cs \
  backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs backend/src/Coaching.Application/Plans/PhaseOverlap.cs \
  backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs \
  backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs backend/src/Coaching.Domain/Tracking/DashboardSnapshot.cs \
  backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs \
  backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseTimelineTests.cs \
  features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
git commit -F - <<'MSG'
refactor(plans): F10 T1 PhaseTimeline là nguồn duy nhất của lịch phase

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
MSG
```

---

### Task 2: Schema v0.12.0 + phase Tạm dừng — `PhaseStatus.Paused`, `IsLive()`, `PhasePause`, `POST …/pause`, Running → phase sống, chặn học viên Đã kết thúc, hạ tầng lịch sử F10

**Files:**
- Create: `database/changelog/v0.12.0/changelog.xml`, `database/changelog/v0.12.0/0001-phase-pause-conclusion.xml`, `database/changelog/v0.12.0/scripts/0001-phase-pause-conclusion.sql`, `database/changelog/v0.12.0/rollback/0001-phase-pause-conclusion.rollback.sql`
- Modify: `database/changelog/db.changelog-master.xml`
- Create: `backend/src/Coaching.Domain/Plans/PhaseStatusExtensions.cs`, `backend/src/Coaching.Domain/Plans/PhasePause.cs`
- Modify: `backend/src/Coaching.Domain/Plans/PhaseStatus.cs`, `Phase.cs`, `PhaseTransition.cs`, `PhaseSchedule.cs`
- Create: `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhasePauseConfiguration.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs`, `Persistence/Repositories/PhaseRepository.cs`, `Audit/PhaseHistoryReader.cs`
- Create: `backend/src/Coaching.Application/Plans/LivePhaseLoader.cs`, `backend/src/Coaching.Application/Plans/Commands/PausePhase.cs`
- Modify: `backend/src/Coaching.Application/Plans/PhaseOverlap.cs`, `PhaseErrors.cs`, `PhaseAudit.cs`, `PhaseDtos.cs`, `Commands/PublishPhase.cs`, `Queries/GetPublishCheck.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/PhasePauseTests.cs`, `backend/tests/Coaching.Application.Tests/Plans/PausePhaseHandlerTests.cs`, `backend/tests/Coaching.Application.Tests/Plans/PhaseChangeAuditTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeRequests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhasePauseApiTests.cs`, `backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs`, `backend/tests/Coaching.Acceptance/Steps/PhasePauseSteps.cs`
- Test (M): `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSchemaTests.cs`, `PhaseLifecycleConcurrencyTests.cs`, `backend/tests/Coaching.Application.Tests/Plans/PhaseActivationTests.cs` (LifecyclePhaseRepository), `backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs`
- Modify: `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` (gỡ 11 tag)

**Interfaces:**
- Consumes: Task 1 `PhaseTimeline`; có sẵn `PhaseLifecycle.Try/Check/Attempt`, `PhaseActivation.ApplyDueVersion(Phase, DateOnly)`, `IPhaseRepository.GetProgramIdAsync/LockProgramAsync/GetForUpdateAsync/ListInProgramForUpdateAsync`, `StudentVersion.Parse`, `PhaseLifecycleFixtures` (Domain tests), `LifecyclePhases`/`LifecyclePhaseRepository`/`PlanFakes` (Application tests), `PhaseLifecycleApi.PostAsync/HistoryAsync/SeedRunningAsync/CreateDraftAsync`, `AccountApi.CreateCoachAccountAsync`.
- Produces:
  ```csharp
  // Domain
  public enum PhaseStatus { Draft, Scheduled, Running, Paused, Ended }
  public static class PhaseStatusExtensions { public static bool IsLive(this PhaseStatus status); }
  public sealed class PhasePause : Entity<Guid> { Guid PhaseId; DateOnly PausedOn; DateOnly? ResumedOn; bool IsOpen;
      internal static PhasePause Start(Guid phaseId, DateOnly pausedOn); }
  // Phase: IReadOnlyList<PhasePause> Pauses; DateOnly? PausedSince; PhaseTransition Pause(DateOnly today)
  // PhaseStateCodes.PauseNotRunning = "phase.pause_not_running"
  // Application
  internal static class PhaseChangeReason { const int MaxLength = 500; static string? Trim(string?); }
  internal sealed record LivePhaseContext(Phase Phase, Student Student, IReadOnlyList<Phase> ProgramPhases);
  internal static class LivePhaseLoader { static Task<Result<LivePhaseContext>> LoadAsync(IPhaseRepository, IStudentRepository, Guid coachId, Guid id, byte[] version, CancellationToken);
      static Error? RejectEndedCoaching(Student); }
  public sealed record PhaseChange(PhaseStatus? From = null, PhaseStatus? To = null, DateOnly? StartDate = null, string? Reason = null,
      int? WeeksAdded = null, DateOnly? PreviousEnd = null, DateOnly? NewEnd = null, int? PausedDays = null, DateOnly? PreviousStart = null, DateOnly? NewStart = null);
  // PhaseAudit.Paused/Resumed/Extended/Shifted; ChangeDetails(PhaseChange); RecordChange(IAuditLog, string, Guid, PhaseChange)
  // PhaseAuditDetails + PhaseHistoryItemDto: + WeeksAdded, PreviousEnd, NewEnd, PausedDays, PreviousStart, NewStart
  // PhaseErrors.PauseNotRunning, ReasonTooLong, LiveExists(Phase); PhaseDetailDto.PausedSince
  public sealed record PausePhaseCommand(string? Version, string? Reason = null);
  public sealed class PausePhaseHandler { Task<Result<PhaseDetailDto>> HandleAsync(Guid id, PausePhaseCommand command, CancellationToken ct = default); }
  // API: POST /api/admin/phases/{id}/pause → 200 PhaseDetailDto
  // Acceptance: PhaseStateSeeder.PausedAsync(Guid, DateOnly); PhaseChangeApi(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, AccountApi accounts)
  //   .HistoryBefore, .RememberHistoryAsync(string), .PauseAsync(string, string? reason = null, string? accessToken = null), .OtherCoachTokenAsync()
  // Integration: PhaseChangeRequests.Url/RunningAsync/PauseOkAsync/StudentClientAsync/OtherCoachClientAsync
  ```

**Owns:** `@BR-f10-chuyen-phase-014`, `@BR-f10-chuyen-phase-015`, `@BR-f10-chuyen-phase-016`, `@BR-f10-chuyen-phase-017`, `@BR-f10-chuyen-phase-025`, `@BR-f10-chuyen-phase-026`, `@BR-f10-chuyen-phase-029`, `@ADR-f10-chuyen-phase-001`, `@ADR-f10-chuyen-phase-002`, `@ADR-f10-chuyen-phase-005`

- [x] **Step 1: Domain test tạm dừng (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhasePauseTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhasePauseTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015 @ADR-f10-chuyen-phase-002: Đang chạy → Tạm dừng; ngày tạm dừng là hôm nay; mở một khoảng dừng
    [Fact]
    public void BR014_Pausing_a_running_phase_opens_a_pause_from_today()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        var transition = phase2.Pause(D(12, 4));

        Assert.Equal(new PhaseTransition(PhaseStatus.Running, PhaseStatus.Paused, D(11, 10), null), transition);
        Assert.Equal((PhaseStatus.Paused, (DateOnly?)D(12, 4)), (phase2.Status, phase2.PausedSince));
        var pause = Assert.Single(phase2.Pauses);
        Assert.Equal((D(12, 4), (DateOnly?)null, true), (pause.PausedOn, pause.ResumedOn, pause.IsOpen));
        Assert.Equal(D(12, 7), phase2.EndDate); // khoảng đang mở chưa tính ngày nào (Task 3 tính khi tiếp tục)
    }

    // @BR-f10-chuyen-phase-014: chỉ phase Đang chạy — Tạm dừng / Nháp / Đã lên lịch → phase.pause_not_running, phase giữ nguyên
    [Fact]
    public void BR014_Only_running_phases_can_be_paused()
    {
        var draft = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 8));
        var scheduled = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var paused = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        paused.Pause(D(12, 1));

        Assert.Equal("phase.pause_not_running", ErrorOf(() => draft.Pause(D(12, 4))));
        Assert.Equal("phase.pause_not_running", ErrorOf(() => scheduled.Pause(D(12, 4))));
        Assert.Equal("phase.pause_not_running", ErrorOf(() => paused.Pause(D(12, 4))));
        Assert.Equal((PhaseStatus.Draft, PhaseStatus.Scheduled), (draft.Status, scheduled.Status));
        Assert.Equal(D(12, 1), Assert.Single(paused.Pauses).PausedOn);
    }

    // @ADR-f10-chuyen-phase-001: phase sống = Đang chạy hoặc Tạm dừng
    [Theory]
    [InlineData(PhaseStatus.Draft, false)]
    [InlineData(PhaseStatus.Scheduled, false)]
    [InlineData(PhaseStatus.Running, true)]
    [InlineData(PhaseStatus.Paused, true)]
    [InlineData(PhaseStatus.Ended, false)]
    public void ADR001_Live_means_running_or_paused(PhaseStatus status, bool live) => Assert.Equal(live, status.IsLive());

    // @BR-f10-chuyen-phase-016: chương trình có phase Tạm dừng → phase Đã lên lịch đã tới (quá) ngày hẹn không tự chạy
    [Fact]
    public void BR016_Scheduled_phase_does_not_start_while_another_phase_is_paused()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        phase2.Pause(D(12, 1));

        Assert.Null(PhaseSchedule.NextToActivate([phase2, phase3], D(12, 9)));
    }

    // @BR-f10-chuyen-phase-017: phòng thủ Domain — bắt đầu từ hôm nay trở về trước khi chương trình có phase sống → publish_running_exists
    [Fact]
    public void BR017_Publishing_from_today_is_rejected_while_the_program_has_a_live_phase()
    {
        var phase3 = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 4));

        Assert.Equal("phase.publish_running_exists", ErrorOf(() => phase3.Publish(D(12, 4), programHasRunning: true, startToday: false)));
        Assert.Equal(PhaseStatus.Draft, phase3.Status);
    }

    // @ADR-f10-chuyen-phase-001: phase Tạm dừng khoá sửa trực tiếp như phase Đang chạy
    [Fact]
    public void ADR001_Paused_phase_is_not_editable()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase2.Pause(D(12, 1));

        Assert.Equal("phase.not_editable", ErrorOf(phase2.EnsureEditable));
    }
}
```

- [x] **Step 2: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhasePauseTests"`
Expected: FAIL — `error CS0117: 'PhaseStatus' does not contain a definition for 'Paused'` (và `Pause`, `IsLive`, `PausedSince`, `Pauses`).

- [x] **Step 3: Domain — trạng thái Tạm dừng, phase sống, khoảng dừng**

`backend/src/Coaching.Domain/Plans/PhaseStatus.cs` — thay enum:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-007: trạng thái phase, lưu dạng chuỗi. @ADR-f10-chuyen-phase-001: thêm <see cref="Paused"/> (Tạm dừng ↔ Đang chạy);
/// "phase sống" = <see cref="Running"/> hoặc <see cref="Paused"/> (<see cref="PhaseStatusExtensions.IsLive"/>).
/// </summary>
public enum PhaseStatus
{
    Draft,
    Scheduled,
    Running,
    Paused,
    Ended,
}
```

`backend/src/Coaching.Domain/Plans/PhaseStatusExtensions.cs`:

```csharp
namespace Coaching.Domain.Plans;

public static class PhaseStatusExtensions
{
    /// <summary>
    /// @ADR-f10-chuyen-phase-001: phase "sống" chiếm chương trình — mỗi chương trình tối đa một (UX_Phases_ProgramId_Live); phase Đã lên lịch không tự
    /// chạy, phát hành từ hôm nay trở về trước bị từ chối, chồng ngày được kiểm khi chương trình có phase sống (@BR-f10-chuyen-phase-016
    /// @BR-f10-chuyen-phase-017).
    /// </summary>
    public static bool IsLive(this PhaseStatus status) => status is PhaseStatus.Running or PhaseStatus.Paused;
}
```

`backend/src/Coaching.Domain/Plans/PhasePause.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f10-chuyen-phase-002: một khoảng tạm dừng của phase (entity con, bảng PhasePauses) — từ <see cref="PausedOn"/> (gồm) tới
/// <see cref="ResumedOn"/> (không gồm); <see cref="ResumedOn"/> null = đang dừng. Chỉ <see cref="Phase"/> tạo / đóng khoảng dừng.
/// </summary>
public sealed class PhasePause : Entity<Guid>
{
    public Guid PhaseId { get; private set; }

    public DateOnly PausedOn { get; private set; }

    public DateOnly? ResumedOn { get; private set; }

    public bool IsOpen => ResumedOn is null;

    private PhasePause() { }

    private PhasePause(Guid id) : base(id) { }

    // @BR-f10-chuyen-phase-015: ngày tạm dừng là hôm nay
    internal static PhasePause Start(Guid phaseId, DateOnly pausedOn) =>
        new(Guid.CreateVersion7()) { PhaseId = phaseId, PausedOn = pausedOn };
}
```

`backend/src/Coaching.Domain/Plans/PhaseTransition.cs` — trong `PhaseStateCodes` thêm sau `NextStartInvalid`:

```csharp

    // F10 — tổng kết, gia hạn, tạm dừng (tech-design §3 API Contracts)
    public const string PauseNotRunning = "phase.pause_not_running"; // @BR-f10-chuyen-phase-014 — 409
```

`backend/src/Coaching.Domain/Plans/Phase.cs`:
- Ngay sau dòng `private readonly List<Meal> _meals = [];` thêm `private readonly List<PhasePause> _pauses = [];`
- Ngay sau dòng `public PhaseVersion? PendingVersion => _versions.FirstOrDefault(v => v.Status == PhaseVersionStatus.Pending);` thêm:

```csharp

    /// <summary>@ADR-f10-chuyen-phase-002: các khoảng tạm dừng theo ngày dừng; khoảng mở (ResumedOn null) = phase đang Tạm dừng.</summary>
    public IReadOnlyList<PhasePause> Pauses => _pauses.OrderBy(p => p.PausedOn).ToList();

    /// <summary>@BR-f10-chuyen-phase-015: ngày tạm dừng của khoảng đang mở; null = phase không tạm dừng.</summary>
    public DateOnly? PausedSince => _pauses.FirstOrDefault(p => p.IsOpen)?.PausedOn;
```

- Trong `Publish`, đổi chú thích `<summary>` câu đầu thành: `@ADR-f06a-phat-hanh-vong-doi-001: phát hành phase Nháp. <paramref name="programHasRunning"/> = chương trình đang có phase SỐNG khác (Đang chạy hoặc Tạm dừng — @BR-f10-chuyen-phase-017 @ADR-f10-chuyen-phase-001), handler đọc sau khi khoá chương trình (ADR-f06a-phat-hanh-vong-doi-003).` (giữ nguyên phần còn lại và thân method).
- Thay method `EnsureEditable`:

```csharp
    public void EnsureEditable()
    {
        if (Status == PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.NotEditable, "Phase đang chạy chỉ xem được, chưa sửa được.");
        // @ADR-f10-chuyen-phase-001: phase Tạm dừng khoá như phase Đang chạy (chỉnh bằng phiên bản sau khi tiếp tục — spec §5)
        if (Status == PhaseStatus.Paused)
            throw new DomainException(PhaseStateCodes.NotEditable, "Phase đang tạm dừng chỉ xem được, chưa sửa được.");
        if (Status == PhaseStatus.Ended)
            throw new DomainException(PhaseStateCodes.NotEditable, "Phase đã kết thúc, không sửa được.");
    }
```

- Ngay sau method `End(DateOnly today)` thêm:

```csharp

    /// <summary>
    /// @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015 @ADR-f10-chuyen-phase-002: tạm dừng phase Đang chạy từ <paramref name="today"/> (IClock.Today,
    /// giờ VN) — mở một khoảng dừng. Không đổi trạng thái coaching của học viên (@BR-f10-chuyen-phase-026). Kiểm rồi mới ghi.
    /// </summary>
    public PhaseTransition Pause(DateOnly today)
    {
        if (Status != PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.PauseNotRunning, "Chỉ tạm dừng được phase đang chạy.");
        _pauses.Add(PhasePause.Start(Id, today));
        Status = PhaseStatus.Paused;
        return new PhaseTransition(PhaseStatus.Running, PhaseStatus.Paused, StartDate, null);
    }
```

`backend/src/Coaching.Domain/Plans/PhaseSchedule.cs` — thay

```csharp
        // @BR-f06a-phat-hanh-vong-doi-016: chương trình đang có phase chạy → không phase nào tự chạy, kể cả đã quá hẹn
        if (programPhases.Any(p => p.Status == PhaseStatus.Running))
            return null;
```

bằng

```csharp
        // @BR-f06a-phat-hanh-vong-doi-016 @BR-f10-chuyen-phase-016 @ADR-f10-chuyen-phase-001: chương trình đang có phase sống (Đang chạy hoặc Tạm
        // dừng) → không phase nào tự chạy, kể cả đã quá hẹn
        if (programPhases.Any(p => p.Status.IsLive()))
            return null;
```

- [x] **Step 4: Chạy Domain test — PASS**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhasePauseTests"`
Expected: PASS.

- [x] **Step 5: Application test tạm dừng, phát hành khi có phase Tạm dừng, chi tiết lịch sử (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/PausePhaseHandlerTests.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class PausePhaseHandlerTests
{
    private const string AnyVersion = "AQ=="; // base64 hợp lệ; LifecyclePhaseRepository không so version

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Student _student;
    private readonly Program _program;

    public PausePhaseHandlerTests()
    {
        (_coach, var coachId) = PlanFakes.CurrentCoach();
        _student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        _students.Students.Add(_student);
        _program = Program.Create(coachId, _student.Id);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private Phase Add(Phase phase)
    {
        _phases.Program.Add(phase);
        return phase;
    }

    private Task<Result<PhaseDetailDto>> PauseAsync(Phase phase, DateOnly today, string? reason = null)
    {
        var clock = new FakeClock(today);
        var activation = new PhaseActivation(clock, _unitOfWork, _programs, _students, _phases, _audit);
        return new PausePhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, clock, activation)
            .HandleAsync(phase.Id, new PausePhaseCommand(AnyVersion, reason));
    }

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015 @BR-f10-chuyen-phase-029 @ADR-f10-chuyen-phase-005: tạm dừng từ hôm nay; một dòng phase.paused
    // do coach, lý do đã trim, ngày kết thúc dự kiến sau thao tác; khoá chương trình; lưu một lần
    [Fact]
    public async Task BR014_Pausing_saves_the_phase_and_one_history_row()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await PauseAsync(phase2, D(12, 4), "  Chấn thương nhẹ  ");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Paused", (DateOnly?)D(12, 4)), (result.Value.Status, result.Value.PausedSince));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(("phase.paused", phase2.Id.ToString(), false), (entry.Action, entry.EntityId, entry.System));
        var details = PhaseAudit.ParseDetails(entry.Details)!;
        Assert.Equal(("Running", "Paused", "Chấn thương nhẹ", (DateOnly?)D(12, 7)), (details.From, details.To, details.Reason, details.NewEnd));
        Assert.Equal((1, 1), (_unitOfWork.SaveCount, _phases.LockCalls));
    }

    // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-029: phase đã Tạm dừng → 409 phase.pause_not_running; không lưu, không lịch sử
    [Fact]
    public async Task BR014_Pausing_a_paused_phase_is_rejected()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        phase2.Pause(D(12, 1));

        var result = await PauseAsync(phase2, D(12, 4));

        Assert.Equal(("phase.pause_not_running", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(D(12, 1), phase2.PausedSince);
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-025: học viên Đã kết thúc coaching → 409 phase.student_ended; phase vẫn Đang chạy
    [Fact]
    public async Task BR025_Pausing_is_rejected_when_the_student_ended_coaching()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);

        var result = await PauseAsync(phase2, D(12, 4));

        Assert.Equal(("phase.student_ended", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(PhaseStatus.Running, phase2.Status);
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-026: tạm dừng phase không đổi trạng thái coaching của học viên
    [Fact]
    public async Task BR026_Pausing_a_phase_keeps_the_coaching_status()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await PauseAsync(phase2, D(12, 4));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(CoachingStatus.Active, _student.CoachingStatus);
    }

    // @BR-f10-chuyen-phase-029: lý do tuỳ chọn tối đa 500 ký tự → 400 phase.reason_too_long, không khoá, không lưu
    [Fact]
    public async Task BR029_Reason_longer_than_500_is_rejected()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await PauseAsync(phase2, D(12, 4), new string('x', 501));

        Assert.Equal(("phase.reason_too_long", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(0, _phases.LockCalls);
        AssertNothingSaved();
    }
}
```

`backend/tests/Coaching.Application.Tests/Plans/PhaseChangeAuditTests.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PhaseChangeAuditTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    // @ADR-f10-chuyen-phase-005: Details JSON của dòng F10 đọc lại đủ trường mới
    [Fact]
    public void ADR005_Change_details_round_trip()
    {
        var json = PhaseAudit.ChangeDetails(new PhaseChange(PhaseStatus.Paused, PhaseStatus.Running, D(11, 10), "Đi công tác",
            WeeksAdded: 1, PreviousEnd: D(12, 7), NewEnd: D(12, 14), PausedDays: 5, PreviousStart: D(12, 8), NewStart: D(12, 15)));

        var details = PhaseAudit.ParseDetails(json)!;

        Assert.Equal(("Paused", "Running", (DateOnly?)D(11, 10), "Đi công tác"), (details.From, details.To, details.StartDate, details.Reason));
        Assert.Equal(((int?)1, (DateOnly?)D(12, 7), (DateOnly?)D(12, 14), (int?)5, (DateOnly?)D(12, 8), (DateOnly?)D(12, 15)),
            (details.WeeksAdded, details.PreviousEnd, details.NewEnd, details.PausedDays, details.PreviousStart, details.NewStart));
    }

    // @ADR-f10-chuyen-phase-005: trường không có thì không ghi vào Details
    [Fact]
    public void ADR005_Unset_fields_are_left_out()
    {
        var json = PhaseAudit.ChangeDetails(new PhaseChange(StartDate: D(12, 15), PreviousStart: D(12, 8), NewStart: D(12, 15)));

        Assert.DoesNotContain("\"from\"", json);
        Assert.DoesNotContain("\"reason\"", json);
        Assert.DoesNotContain("\"weeksAdded\"", json);
        Assert.Null(PhaseAudit.ParseDetails(json)!.From);
    }

    // @ADR-f10-chuyen-phase-005: nhãn tiếng Việt của bốn action mới
    [Theory]
    [InlineData("phase.paused", "Tạm dừng phase")]
    [InlineData("phase.resumed", "Tiếp tục phase")]
    [InlineData("phase.extended", "Gia hạn phase")]
    [InlineData("phase.shifted", "Lùi ngày bắt đầu")]
    public void ADR005_Labels_of_the_new_actions(string action, string label) => Assert.Equal(label, PhaseAudit.Label(action));

    // @BR-f10-chuyen-phase-017 @ADR-f10-chuyen-phase-001: chương trình có phase Tạm dừng → phát hành phase bắt đầu hôm nay bị 409
    // phase.running_exists nêu phase đang tạm dừng (kiểm TRƯỚC chồng ngày); phát hành bắt đầu sau ngày kết thúc dự kiến → Đã lên lịch
    [Fact]
    public async Task BR017_Publishing_while_a_phase_is_paused()
    {
        var today = D(12, 4);
        var (coach, coachId) = PlanFakes.CurrentCoach();
        var students = new FakeStudentRepository();
        var student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        students.Students.Add(student);
        var phases = new FakePhaseRepository();
        var programId = Guid.NewGuid();
        var phase2 = PlanFakes.PublishablePhase(coachId, programId, student.Id, D(11, 10), name: "Phase 2");
        phase2.Publish(D(11, 10), programHasRunning: false, startToday: false);
        phase2.Pause(D(12, 1));
        var startingToday = PlanFakes.PublishablePhase(coachId, programId, student.Id, today, name: "Phase 3");
        var later = PlanFakes.PublishablePhase(coachId, programId, student.Id, D(12, 20), name: "Phase 4");
        phases.InProgram.AddRange([phase2, startingToday, later]);
        phases.Phases.AddRange([startingToday, later]);
        var audit = new FakeAuditLog();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new PublishPhaseHandler(coach, students, phases, new FakeExerciseRepository(), audit, new FakeClock(today), unitOfWork,
            new PhaseActivation(new FakeClock(today), unitOfWork, new FakeProgramRepository(), students, phases, audit));
        const string version = "AQ==";

        var rejected = await handler.HandleAsync(startingToday.Id, new PublishPhaseCommand(version, null));
        var scheduled = await handler.HandleAsync(later.Id, new PublishPhaseCommand(version, null));

        Assert.Equal(("phase.running_exists", ErrorKind.Conflict), (rejected.Error!.Code, rejected.Error.Kind));
        Assert.Equal("Phase Phase 2 đang tạm dừng. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.", rejected.Error.Message);
        Assert.Equal(PhaseStatus.Draft, startingToday.Status);
        Assert.True(scheduled.IsSuccess, scheduled.Error?.Code);
        Assert.Equal(("Scheduled", D(12, 20)), (scheduled.Value.Status, scheduled.Value.StartDate));
    }
}
```

> `FakePhaseRepository.InProgram` / `Phases` là `List<Phase>` có sẵn (PublishPhaseHandlerTests dùng). `PlanFakes.PublishablePhase` có tham số tên `name`.

- [x] **Step 6: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PausePhaseHandlerTests|FullyQualifiedName~PhaseChangeAuditTests"`
Expected: FAIL — biên dịch: `PausePhaseHandler`, `PausePhaseCommand`, `PhaseChange`, `PhaseAudit.ChangeDetails`, `PhaseDetailDto.PausedSince`, `PhaseAuditDetails.NewEnd` chưa có.

- [x] **Step 7: Application — lịch sử F10, lỗi, loader, lệnh tạm dừng, phát hành với phase sống**

`backend/src/Coaching.Application/Plans/PhaseAudit.cs`:
- Sau `public const string VersionCancelled = "phase.version_cancelled";` thêm:

```csharp
    // @ADR-f10-chuyen-phase-005 @BR-f10-chuyen-phase-029 @BR-f10-chuyen-phase-030: tạm dừng / tiếp tục / gia hạn / lùi ngày bắt đầu
    public const string Paused = "phase.paused";
    public const string Resumed = "phase.resumed";
    public const string Extended = "phase.extended";
    public const string Shifted = "phase.shifted";
```

- Trong `Labels` thêm bốn dòng sau `[VersionCancelled] = "Huỷ phiên bản",`:

```csharp
        [Paused] = "Tạm dừng phase",
        [Resumed] = "Tiếp tục phase",
        [Extended] = "Gia hạn phase",
        [Shifted] = "Lùi ngày bắt đầu",
```

- Trong `ParseDetails` thay

```csharp
                : new PhaseAuditDetails(Text(root, "from"), Text(root, "to"), Date(root, "startDate"), Date(root, "endedOn"),
                    Text(root, "reason"), Int(root, "number"), Date(root, "effectiveDate"));
```

bằng

```csharp
                : new PhaseAuditDetails(Text(root, "from"), Text(root, "to"), Date(root, "startDate"), Date(root, "endedOn"),
                    Text(root, "reason"), Int(root, "number"), Date(root, "effectiveDate"),
                    // @ADR-f10-chuyen-phase-005
                    Int(root, "weeksAdded"), Date(root, "previousEnd"), Date(root, "newEnd"), Int(root, "pausedDays"),
                    Date(root, "previousStart"), Date(root, "newStart"));
```

- Trước method `private static int? Int(` thêm:

```csharp
    /// <summary>
    /// @ADR-f10-chuyen-phase-005: Details của dòng F10 — chỉ ghi khoá có giá trị: from/to (tên PhaseStatus), startDate, reason, weeksAdded, previousEnd,
    /// newEnd, pausedDays, previousStart, newStart (ngày yyyy-MM-dd).
    /// </summary>
    public static string ChangeDetails(PhaseChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var details = new Dictionary<string, object?>();
        void Put(string key, object? value)
        {
            if (value is not null)
                details[key] = value;
        }

        Put("from", change.From?.ToString());
        Put("to", change.To?.ToString());
        Put("startDate", Format(change.StartDate));
        Put("reason", change.Reason);
        Put("weeksAdded", change.WeeksAdded);
        Put("previousEnd", Format(change.PreviousEnd));
        Put("newEnd", Format(change.NewEnd));
        Put("pausedDays", change.PausedDays);
        Put("previousStart", Format(change.PreviousStart));
        Put("newStart", Format(change.NewStart));
        return JsonSerializer.Serialize(details);
    }

    // @BR-f10-chuyen-phase-029 @BR-f10-chuyen-phase-030: người thực hiện = coach đang đăng nhập (IAuditLog lấy từ ICurrentUser), thời điểm = IClock
    public static void RecordChange(IAuditLog audit, string action, Guid phaseId, PhaseChange change) =>
        audit.Record(action, EntityType, phaseId.ToString(), ChangeDetails(change));

    private static string? Format(DateOnly? day) => day?.ToString(DateFormat, CultureInfo.InvariantCulture);

```

- Thay record `PhaseAuditDetails` cuối file bằng:

```csharp
/// <summary>
/// Details của một dòng lịch sử phase; From/To là tên <see cref="PhaseStatus"/>; Reason ở phase.ended (khi coach ghi), dòng phiên bản và dòng F10;
/// Number/EffectiveDate chỉ ở dòng phiên bản (@BR-f06b-phien-ban-giao-an-020). @ADR-f10-chuyen-phase-005: WeeksAdded/PreviousEnd/NewEnd (gia hạn,
/// tạm dừng, tiếp tục), PausedDays (tiếp tục), PreviousStart/NewStart (lùi ngày bắt đầu).
/// </summary>
public sealed record PhaseAuditDetails(string? From, string? To, DateOnly? StartDate, DateOnly? EndedOn, string? Reason = null,
    int? Number = null, DateOnly? EffectiveDate = null, int? WeeksAdded = null, DateOnly? PreviousEnd = null, DateOnly? NewEnd = null,
    int? PausedDays = null, DateOnly? PreviousStart = null, DateOnly? NewStart = null);

/// <summary>@ADR-f10-chuyen-phase-005: nội dung một dòng lịch sử F10 (mọi trường tuỳ chọn — chỉ trường có giá trị vào Details).</summary>
public sealed record PhaseChange(PhaseStatus? From = null, PhaseStatus? To = null, DateOnly? StartDate = null, string? Reason = null,
    int? WeeksAdded = null, DateOnly? PreviousEnd = null, DateOnly? NewEnd = null, int? PausedDays = null, DateOnly? PreviousStart = null,
    DateOnly? NewStart = null);
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs`:
- Thay record `PhaseHistoryItemDto` bằng:

```csharp
/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: một dòng lịch sử phase (cũ → mới). <see cref="OccurredAt"/> theo giờ VN
/// (+07:00); <see cref="ActorName"/> = tên hiển thị coach, hoặc "Hệ thống" khi <see cref="BySystem"/>. Không có email.
/// @BR-f06a-phat-hanh-vong-doi-023: <see cref="Reason"/> = lý do kết thúc (phase.ended), lý do phiên bản hoặc lý do F10.
/// @BR-f06b-phien-ban-giao-an-020: <see cref="VersionNumber"/> / <see cref="EffectiveDate"/> chỉ ở dòng phase.version_*.
/// @ADR-f10-chuyen-phase-005 @BR-f10-chuyen-phase-029 @BR-f10-chuyen-phase-030: số tuần gia hạn, ngày kết thúc dự kiến trước / sau, số ngày dừng,
/// ngày bắt đầu cũ / mới (phase.paused / resumed / extended / shifted).
/// </summary>
public sealed record PhaseHistoryItemDto(
    DateTimeOffset OccurredAt,
    string Action,
    string? From,
    string? To,
    DateOnly? StartDate,
    DateOnly? EndedOn,
    bool BySystem,
    string ActorName,
    string? Reason = null,
    int? VersionNumber = null,
    DateOnly? EffectiveDate = null,
    string? Label = null,
    int? WeeksAdded = null,
    DateOnly? PreviousEnd = null,
    DateOnly? NewEnd = null,
    int? PausedDays = null,
    DateOnly? PreviousStart = null,
    DateOnly? NewStart = null);
```

- Trong record `PhaseDetailDto` thay dòng tham số cuối `PendingVersionDto? PendingVersion = null) // @BR-f06b-phien-ban-giao-an-012` bằng

```csharp
    PendingVersionDto? PendingVersion = null, // @BR-f06b-phien-ban-giao-an-012
    DateOnly? PausedSince = null) // @BR-f10-chuyen-phase-015: ngày tạm dừng (null = không tạm dừng)
```

  và trong `PhaseDetailDto.From` thay dòng cuối `p.PendingVersion is { } pending ? new PendingVersionDto(pending.Id, pending.Number, pending.EffectiveDate, pending.Reason) : null);` bằng

```csharp
        p.PendingVersion is { } pending ? new PendingVersionDto(pending.Id, pending.Number, pending.EffectiveDate, pending.Reason) : null,
        p.PausedSince);
```

`backend/src/Coaching.Application/Plans/PhaseErrors.cs`:
- Sau khối `RunningExists(...)` thêm:

```csharp

    // @BR-f10-chuyen-phase-017 @ADR-f10-chuyen-phase-001: phase sống khác đang chiếm chương trình — câu theo trạng thái (cùng mã phase.running_exists)
    public static Error LiveExists(Phase live)
    {
        ArgumentNullException.ThrowIfNull(live);
        return live.Status == PhaseStatus.Paused
            ? new Error("phase.running_exists",
                $"Phase {live.Name} đang tạm dừng. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.", ErrorKind.Conflict)
            : RunningExists(live.Name);
    }

    // @BR-f10-chuyen-phase-014
    public static readonly Error PauseNotRunning =
        new(PhaseStateCodes.PauseNotRunning, "Chỉ tạm dừng được phase đang chạy.", ErrorKind.Conflict);

    // @BR-f10-chuyen-phase-029 (suy ra như lý do kết thúc F06a): lý do tạm dừng / tiếp tục / gia hạn tuỳ chọn, tối đa 500 ký tự sau trim
    public static readonly Error ReasonTooLong = new("phase.reason_too_long", "Lý do tối đa 500 ký tự.");
```

- Trong `StateConflictCodes` thêm dòng cuối `PhaseStateCodes.PauseNotRunning, // @BR-f10-chuyen-phase-014`.

`backend/src/Coaching.Application/Plans/LivePhaseLoader.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans;

/// <summary>@BR-f10-chuyen-phase-029: lý do tuỳ chọn của tạm dừng / tiếp tục / gia hạn — trim, chỉ khoảng trắng → null, tối đa 500 ký tự.</summary>
internal static class PhaseChangeReason
{
    public const int MaxLength = 500;

    public static string? Trim(string? reason) => string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
}

/// <summary>Phase (trọn nội dung, version lúc mở) + học viên + mọi phase của chương trình (dòng Phases, tracked) đã nạp SAU khoá chương trình.</summary>
internal sealed record LivePhaseContext(Phase Phase, Student Student, IReadOnlyList<Phase> ProgramPhases);

/// <summary>
/// NFR-f10-chuyen-phase-002: phần nạp chung của lệnh tạm dừng / tiếp tục / gia hạn — gọi TRONG IUnitOfWork.ExecuteInTransactionAsync: khoá chương
/// trình (UPDLOCK) rồi mới nạp phase, nên hai lệnh đồng thời trên cùng chương trình chạy tuần tự.
/// </summary>
internal static class LivePhaseLoader
{
    public static async Task<Result<LivePhaseContext>> LoadAsync(IPhaseRepository phases, IStudentRepository students, Guid coachId, Guid id,
        byte[] version, CancellationToken ct)
    {
        // NFR-f10-chuyen-phase-001: phase của coach khác coi như không tồn tại (404)
        if (await phases.GetProgramIdAsync(id, coachId, ct) is not { } programId)
            return PhaseErrors.NotFound;
        await phases.LockProgramAsync(programId, ct);
        if (await phases.GetForUpdateAsync(id, coachId, version, ct) is not { } phase)
            return PhaseErrors.NotFound;
        if (await students.GetAsync(phase.StudentId, coachId, ct) is not { } student)
            return StudentErrors.NotFound;
        var programPhases = await phases.ListInProgramForUpdateAsync(programId, ct);
        return new LivePhaseContext(phase, student, programPhases);
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-025: học viên Đã kết thúc coaching → không gia hạn / tạm dừng / tiếp tục (kết thúc vẫn được). @BR-f10-chuyen-phase-026:
    /// chỉ đọc trạng thái coaching, không đổi.
    /// </summary>
    public static Error? RejectEndedCoaching(Student student)
    {
        ArgumentNullException.ThrowIfNull(student);
        return student.CoachingStatus == CoachingStatus.Ended ? PhaseErrors.StudentEnded : null;
    }
}
```

`backend/src/Coaching.Application/Plans/Commands/PausePhase.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>@ADR-f10-chuyen-phase-001: thân POST …/pause — version (rowversion lúc mở) + lý do tuỳ chọn (@BR-f10-chuyen-phase-029).</summary>
public sealed record PausePhaseCommand(string? Version, string? Reason = null);

/// <summary>
/// @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015: tạm dừng phase Đang chạy từ hôm nay (giờ VN) — một transaction dưới khoá chương trình;
/// bị từ chối thì không đổi gì, không ghi lịch sử (@BR-f10-chuyen-phase-029).
/// </summary>
public sealed class PausePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock,
    PhaseActivation activation)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, PausePhaseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;
        var reason = PhaseChangeReason.Trim(command.Reason);
        if (reason is { Length: > PhaseChangeReason.MaxLength })
            return PhaseErrors.ReasonTooLong;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<PhaseDetailDto>(async token =>
            {
                var loaded = await LivePhaseLoader.LoadAsync(phases, students, coach.Id, id, version, token);
                if (!loaded.IsSuccess)
                    return loaded.Error!;
                var (phase, student, _) = loaded.Value;
                if (LivePhaseLoader.RejectEndedCoaching(student) is { } ended)
                    return ended;
                // @BR-f10-chuyen-phase-015: ngày tạm dừng = hôm nay theo giờ Việt Nam (IClock)
                var today = clock.Today;
                // @ADR-f10-chuyen-phase-008: bản chờ đã tới hạn áp dụng trước khi dừng (trong lúc dừng không áp dụng bản nào)
                activation.ApplyDueVersion(phase, today);
                var paused = PhaseLifecycle.Try(() => phase.Pause(today));
                if (!paused.IsSuccess)
                    return paused.Error!;
                // @BR-f10-chuyen-phase-029 @ADR-f10-chuyen-phase-005: một dòng lịch sử kèm ngày kết thúc dự kiến sau thao tác
                PhaseAudit.RecordChange(audit, PhaseAudit.Paused, phase.Id,
                    new PhaseChange(PhaseStatus.Running, PhaseStatus.Paused, phase.StartDate, reason, NewEnd: phase.EndDate));
                await unitOfWork.SaveChangesAsync(token);
                return PhaseDetailDto.From(phase);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict;
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.Conflict; // NFR-f10-chuyen-phase-002: UX_Phases_ProgramId_Live
        }
    }
}
```

`backend/src/Coaching.Application/Plans/PhaseOverlap.cs` — trong `FirstClash` thay `&& p.Status is PhaseStatus.Scheduled or PhaseStatus.Running)` bằng

```csharp
                && (p.Status == PhaseStatus.Scheduled || p.Status.IsLive())) // @ADR-f10-chuyen-phase-001: phase Tạm dừng vẫn chiếm ngày
```

`backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs` — thay khối

```csharp
        var running = programPhases.FirstOrDefault(p => p.Id != phase.Id && p.Status == PhaseStatus.Running);
        var hasRunning = running is not null;
```

bằng

```csharp
        // @ADR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-017: phase SỐNG khác (Đang chạy hoặc Tạm dừng)
        var running = programPhases.FirstOrDefault(p => p.Id != phase.Id && p.Status.IsLive());
        var hasRunning = running is not null;
```

  và thay

```csharp
        var start = phase.StartDateOnPublish(today, startToday);
        if (running is not null && start <= today)
            return PhaseOverlap.Find(phase, programPhases, start: start) ?? PhaseErrors.RunningExists(running.Name);
```

bằng

```csharp
        var start = phase.StartDateOnPublish(today, startToday);
        if (running is not null && start <= today)
            // @BR-f10-chuyen-phase-017: phase Tạm dừng → luôn báo "đang tạm dừng" (trước cả chồng ngày); phase Đang chạy giữ thứ tự F06a
            return running.Status == PhaseStatus.Paused
                ? PhaseErrors.LiveExists(running)
                : PhaseOverlap.Find(phase, programPhases, start: start) ?? PhaseErrors.LiveExists(running);
```

  và đổi comment `return PhaseErrors.Conflict; // NFR-f06a-phat-hanh-vong-doi-002: UX_Phases_ProgramId_Running` thành `… UX_Phases_ProgramId_Live (@ADR-f10-chuyen-phase-001)`.

`backend/src/Coaching.Application/Plans/Queries/GetPublishCheck.cs` — thay

```csharp
        var running = published.FirstOrDefault(p => p.Status == PhaseStatus.Running);
```

bằng

```csharp
        var running = published.FirstOrDefault(p => p.Status.IsLive()); // @ADR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-017
```

  và thay `items.Add(Block(PublishCheckCodes.RunningExists, PhaseErrors.RunningExists(running.Name).Message));` bằng `items.Add(Block(PublishCheckCodes.RunningExists, PhaseErrors.LiveExists(running).Message));`.

`backend/src/Coaching.Application/DependencyInjection.cs` — sau `services.AddScoped<EndPhaseHandler>(); …` thêm:

```csharp
        services.AddScoped<PausePhaseHandler>(); // @BR-f10-chuyen-phase-014
```

- [x] **Step 8: Infrastructure — map `PhasePauses`, nạp khoảng dừng mọi nơi, phase Tạm dừng là "đã phát hành", lịch sử F10**

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhasePauseConfiguration.cs`:

```csharp
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// @ADR-f10-chuyen-phase-002: bảng PhasePauses (Liquibase v0.12.0-0001 — FK cascade, CHECK ResumedOn ≥ PausedOn, index và unique lọc khoảng mở do
/// Liquibase quản, không khai ở đây).
/// </summary>
internal sealed class PhasePauseConfiguration : IEntityTypeConfiguration<PhasePause>
{
    public void Configure(EntityTypeBuilder<PhasePause> builder)
    {
        builder.ToTable("PhasePauses");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.PhaseId).IsRequired();
        builder.Property(p => p.PausedOn).IsRequired();
        builder.Property(p => p.ResumedOn);
        builder.Ignore(p => p.IsOpen);
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` — trước `builder.Ignore(p => p.DomainEvents);` thêm:

```csharp
        // @ADR-f10-chuyen-phase-002: khoảng tạm dừng là entity con (bảng PhasePauses, FK PhaseId, xoá theo phase). Luôn nạp cùng phase (AutoInclude)
        // vì mọi phép tính ngày kết thúc / tuần / buổi cần chúng — kể cả danh sách chỉ dòng Phases
        builder.HasMany(p => p.Pauses).WithOne().HasForeignKey(x => x.PhaseId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Pauses).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude(); // field _pauses
        builder.Ignore(p => p.PausedSince);
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`:
- Trong `Forget`, thay dòng `.. phase.Versions,` bằng `.. phase.Versions, .. phase.Pauses,`.
- Trong `ListPublishedInProgramAsync` thay `&& (p.Status == PhaseStatus.Scheduled || p.Status == PhaseStatus.Running))` bằng

```csharp
                && (p.Status == PhaseStatus.Scheduled || p.Status == PhaseStatus.Running || p.Status == PhaseStatus.Paused)) // @ADR-f10-chuyen-phase-001
```

`backend/src/Coaching.Infrastructure/Audit/PhaseHistoryReader.cs` — thay khối `return new PhaseHistoryItemDto(...)` bằng:

```csharp
            return new PhaseHistoryItemDto(clock.ToVietnamTime(row.OccurredAt), row.Action, details?.From, details?.To,
                details?.StartDate, details?.EndedOn, bySystem,
                bySystem ? PhaseAudit.SystemActorName : row.CoachName ?? string.Empty,
                details?.Reason, // @BR-f06a-phat-hanh-vong-doi-023 lý do kết thúc; @BR-f06b-phien-ban-giao-an-020 lý do phiên bản; F10 lý do thao tác
                details?.Number, details?.EffectiveDate, // @BR-f06b-phien-ban-giao-an-020: số bản, ngày hiệu lực
                PhaseAudit.Label(row.Action), // nhãn tiếng Việt của action
                // @ADR-f10-chuyen-phase-005 @BR-f10-chuyen-phase-029 @BR-f10-chuyen-phase-030
                details?.WeeksAdded, details?.PreviousEnd, details?.NewEnd, details?.PausedDays, details?.PreviousStart, details?.NewStart);
```

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — sau action `End` thêm:

```csharp

    // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015 NFR-f10-chuyen-phase-001: tạm dừng phase đang chạy từ hôm nay (AdminOnly; phase coach khác → 404)
    [HttpPost("{id:guid}/pause")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Pause(Guid id, [FromBody] PausePhaseCommand command, [FromServices] PausePhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);
```

`backend/tests/Coaching.Application.Tests/Plans/PhaseActivationTests.cs` — trong `LifecyclePhaseRepository.ListPublishedInProgramAsync` thay `&& p.Status is PhaseStatus.Scheduled or PhaseStatus.Running).ToList());` bằng `&& p.Status is PhaseStatus.Scheduled or PhaseStatus.Running or PhaseStatus.Paused).ToList());`.

- [x] **Step 9: Chạy Application test — PASS**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PausePhaseHandlerTests|FullyQualifiedName~PhaseChangeAuditTests"`
Expected: PASS.

- [x] **Step 10: Liquibase v0.12.0 — toàn bộ schema F10**

`database/changelog/v0.12.0/scripts/0001-phase-pause-conclusion.sql`:

```sql
-- v0.12.0-0001: F10 tổng kết, tạm dừng, gia hạn, chuyển phase
-- @ADR-f10-chuyen-phase-004: kết luận + lý do và mục tiêu phase tiếp theo lưu trên Phases (1–1 với phase), người / lúc sửa kết luận cuối
ALTER TABLE [Phases] ADD
    [Conclusion] nvarchar(2000) NULL,
    [NextPhaseNote] nvarchar(2000) NULL,
    [ConclusionUpdatedAt] datetimeoffset NULL,
    [ConclusionUpdatedByUserId] uniqueidentifier NULL;
GO
-- @ADR-f10-chuyen-phase-002: khoảng tạm dừng của phase (aggregate Phase sở hữu); ResumedOn NULL = đang dừng; [PausedOn, ResumedOn) là ngày dừng
CREATE TABLE [PhasePauses] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [PausedOn] date NOT NULL,
    [ResumedOn] date NULL,
    CONSTRAINT [PK_PhasePauses] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhasePauses_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_PhasePauses_ResumedOn] CHECK ([ResumedOn] IS NULL OR [ResumedOn] >= [PausedOn])
);
GO
CREATE INDEX [IX_PhasePauses_PhaseId] ON [PhasePauses] ([PhaseId]) INCLUDE ([PausedOn], [ResumedOn]);
GO
-- @ADR-f10-chuyen-phase-002: mỗi phase tối đa một khoảng dừng đang mở
CREATE UNIQUE INDEX [UX_PhasePauses_PhaseId_Open] ON [PhasePauses] ([PhaseId]) WHERE [ResumedOn] IS NULL;
GO
-- @ADR-f10-chuyen-phase-001 NFR-f10-chuyen-phase-002: tối đa một phase sống (Đang chạy hoặc Tạm dừng) mỗi chương trình — thay index v0.9.0
DROP INDEX [UX_Phases_ProgramId_Running] ON [Phases];
GO
CREATE UNIQUE INDEX [UX_Phases_ProgramId_Live] ON [Phases] ([ProgramId]) WHERE [Status] IN ('Running', 'Paused');
GO
```

`database/changelog/v0.12.0/rollback/0001-phase-pause-conclusion.rollback.sql`:

```sql
-- Rollback v0.12.0-0001: chỉ an toàn khi không còn phase Paused (UX_Phases_ProgramId_Running không phủ Paused — tech-design §8)
DROP INDEX IF EXISTS [UX_Phases_ProgramId_Live] ON [Phases];
GO
CREATE UNIQUE INDEX [UX_Phases_ProgramId_Running] ON [Phases] ([ProgramId]) WHERE [Status] = 'Running';
GO
DROP TABLE IF EXISTS [PhasePauses];
GO
ALTER TABLE [Phases] DROP COLUMN IF EXISTS [Conclusion], [NextPhaseNote], [ConclusionUpdatedAt], [ConclusionUpdatedByUserId];
GO
```

`database/changelog/v0.12.0/0001-phase-pause-conclusion.xml`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <!-- @ADR-f10-chuyen-phase-001 @ADR-f10-chuyen-phase-002 @ADR-f10-chuyen-phase-004: kết luận, khoảng tạm dừng, index phase sống -->
  <changeSet id="v0.12.0-0001-phase-pause-conclusion" author="duc.hm4@kiotviet.com">
    <comment>F10: Phases.Conclusion/NextPhaseNote/ConclusionUpdatedAt/ConclusionUpdatedByUserId, bảng PhasePauses, UX_Phases_ProgramId_Live thay UX_Phases_ProgramId_Running</comment>
    <sqlFile path="scripts/0001-phase-pause-conclusion.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO" stripComments="false"/>
    <rollback>
      <sqlFile path="rollback/0001-phase-pause-conclusion.rollback.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO"/>
    </rollback>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.12.0/changelog.xml`:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<!-- v0.12.0 = F10 tổng kết, tạm dừng, gia hạn, chuyển phase. Thêm changeset mới TRƯỚC changeset tag. -->
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <include file="0001-phase-pause-conclusion.xml" relativeToChangelogFile="true"/>

  <changeSet id="v0.12.0-tag" author="duc.hm4@kiotviet.com">
    <tagDatabase tag="v0.12.0"/>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/db.changelog-master.xml` — sau `<include file="v0.11.0/changelog.xml" relativeToChangelogFile="true"/>` thêm `  <include file="v0.12.0/changelog.xml" relativeToChangelogFile="true"/>`.

- [x] **Step 11: Integration test schema + `POST …/pause` (đỏ trước khi build lại template DB)**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeRequests.cs`:

```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Auth;
using Coaching.Application.Plans;
using Coaching.Domain.Coaches;
using Coaching.Domain.Common;
using Coaching.Infrastructure.Identity;
using Coaching.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F10: dựng phase Đang chạy / Tạm dừng và gọi các lệnh F10 (Task 2: pause; Task 3: resume; Task 4: shifted; Task 5: extend).</summary>
internal static class PhaseChangeRequests
{
    public static string Url(Guid id, string action) => $"{PhaseRequests.PhaseUrl(id)}/{action}";

    /// <summary>Phase Đang chạy từ <paramref name="start"/> của một học viên mới: nháp đủ điều kiện (1 buổi/tuần) rồi đặt Running thẳng DB.</summary>
    public static async Task<(Guid StudentId, PhaseDetailDto Phase)> RunningAsync(ApiFactory factory, HttpClient admin, DateOnly start,
        int weeks = 4, string name = "Phase 2")
    {
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, start, weeks, name);
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");
        return (student.Id, await PhaseRequests.GetAsync(admin, draft.Id));
    }

    public static async Task<PhaseDetailDto> PauseOkAsync(HttpClient admin, PhaseDetailDto phase, string? reason = null)
    {
        var response = await admin.PostAsJsonAsync(Url(phase.Id, "pause"), new { version = phase.Version, reason });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>NFR-f10-chuyen-phase-001: phiên học viên (role Student) đăng nhập web học viên.</summary>
    public static async Task<HttpClient> StudentClientAsync(ApiFactory factory)
    {
        var (email, password) = await factory.CreateStudentAsync();
        var tokens = await factory.LoginAsync(email, password, ClientApp.Client);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }

    /// <summary>NFR-f10-chuyen-phase-001: phiên của một coach khác (role Admin + hồ sơ Coach riêng).</summary>
    public static async Task<HttpClient> OtherCoachClientAsync(ApiFactory factory)
    {
        var email = $"coach-{Guid.NewGuid():N}@test.local";
        const string password = "Coach@12345";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var users = sp.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, FullName = "Coach khác", EmailConfirmed = true };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, Roles.Admin)).Succeeded);
            var db = sp.GetRequiredService<AppDbContext>();
            db.Coaches.Add(Coach.Create(user.Id, "Coach khác", Email.Create(email)));
            await db.SaveChangesAsync();
        }
        var tokens = await factory.LoginAsync(email, password, ClientApp.Admin);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }
}
```

> `ClientApp` nằm ở `Coaching.Application.Auth` như trong `CoachIsolationTests`; nếu trình biên dịch báo `ClientApp` ở namespace khác, dùng đúng `using` của `CoachIsolationTests.cs`.

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhasePauseApiTests.cs`:

```csharp
using Coaching.Api.IntegrationTests.Students;
using Coaching.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhasePauseApiTests(ApiFactory factory)
{
    private async Task<string> ScalarAsync(FormattableString sql)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database.SqlQuery<string>(sql).SingleAsync();
    }

    // @ADR-f10-chuyen-phase-001 @ADR-f10-chuyen-phase-002 @ADR-f10-chuyen-phase-004: changeset v0.12.0-0001 — 4 cột kết luận trên Phases, bảng
    // PhasePauses (unique lọc khoảng mở), UX_Phases_ProgramId_Live thay UX_Phases_ProgramId_Running
    [Fact]
    public async Task ADR002_Changelog_v0_12_0_adds_pauses_conclusion_columns_and_the_live_index()
    {
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] IN ('v0.12.0-0001-phase-pause-conclusion')"));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = 'v0.12.0-tag'"));
        foreach (var (column, expected) in new[]
                 {
                     ("Conclusion", "nvarchar:2000:YES"), ("NextPhaseNote", "nvarchar:2000:YES"),
                     ("ConclusionUpdatedAt", "datetimeoffset::YES"), ("ConclusionUpdatedByUserId", "uniqueidentifier::YES"),
                 })
            Assert.Equal(expected, await ScalarAsync(
                $"SELECT CONCAT(DATA_TYPE, ':', CHARACTER_MAXIMUM_LENGTH, ':', IS_NULLABLE) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Phases' AND COLUMN_NAME = {column}"));

        Assert.Equal(1, await PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] = 'PhasePauses'"));
        var open = await ScalarAsync(
            $"SELECT CONCAT(CAST([is_unique] AS int), ':', CAST([has_filter] AS int), ':', [filter_definition]) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'PhasePauses') AND [name] = 'UX_PhasePauses_PhaseId_Open'");
        Assert.StartsWith("1:1:", open);
        Assert.Contains("[ResumedOn] IS NULL", open);

        var live = await ScalarAsync(
            $"SELECT CONCAT(CAST([is_unique] AS int), ':', CAST([has_filter] AS int), ':', [filter_definition]) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'Phases') AND [name] = 'UX_Phases_ProgramId_Live'");
        Assert.StartsWith("1:1:", live);
        Assert.Contains("'Running'", live);
        Assert.Contains("'Paused'", live);
        Assert.Equal(0, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'Phases') AND [name] = 'UX_Phases_ProgramId_Running'"));
    }

    // @ADR-f10-chuyen-phase-001 NFR-f10-chuyen-phase-002: ghi tay phase Tạm dừng thứ hai bên cạnh phase Đang chạy cùng chương trình → SQL 2601
    [Fact]
    public async Task ADR001_Unique_index_rejects_a_second_live_phase()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var first = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 1"));
        var second = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 2"));
        await PhaseRequests.SetStatusAsync(factory, first.Id, "Running");

        var error = await Assert.ThrowsAsync<SqlException>(() => PhaseRequests.SetStatusAsync(factory, second.Id, "Paused"));

        Assert.Contains(error.Number, new[] { 2601, 2627 });
        Assert.Contains("UX_Phases_ProgramId_Live", error.Message);
    }

    // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015 @ADR-f10-chuyen-phase-005: POST …/pause → Tạm dừng từ hôm nay; một khoảng dừng mở; lịch sử
    // có dòng "Tạm dừng phase" kèm lý do và ngày kết thúc dự kiến
    [Fact]
    public async Task BR014_Pause_endpoint_pauses_from_today_and_writes_history()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-7));

        var paused = await PhaseChangeRequests.PauseOkAsync(admin, running, "Đi công tác");

        Assert.Equal(("Paused", (DateOnly?)today), (paused.Status, paused.PausedSince));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhasePauses] WHERE [PhaseId] = {running.Id} AND [ResumedOn] IS NULL"));
        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, running.Id), r => r.Action == "phase.paused");
        Assert.Equal(("Running", "Paused", "Đi công tác", "Tạm dừng phase", (DateOnly?)running.EndDate),
            (row.From, row.To, row.Reason, row.Label, row.NewEnd));
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSchemaTests.cs` — trong `Changelog_v0_9_0_adds_the_phase_lifecycle_schema` thay khối

```csharp
        var running = await db.Database.SqlQuery<string>(
                $"SELECT CONCAT(CAST([is_unique] AS int), ':', CAST([has_filter] AS int), ':', [filter_definition]) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'Phases') AND [name] = 'UX_Phases_ProgramId_Running'")
            .SingleAsync();
        Assert.StartsWith("1:1:", running);                    // unique + có filter
        Assert.Contains("[Status]", running);
        Assert.Contains("'Running'", running);                  // SQL Server lưu dạng ([Status]='Running') hoặc ([Status]=N'Running')
```

bằng

```csharp
        // @ADR-f10-chuyen-phase-001: v0.12.0-0001 thay UX_Phases_ProgramId_Running bằng UX_Phases_ProgramId_Live (kiểm ở PhasePauseApiTests)
        Assert.Equal(0, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'Phases') AND [name] = 'UX_Phases_ProgramId_Running'")
            .SingleAsync());
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseLifecycleConcurrencyTests.cs` — thay `Assert.Contains("UX_Phases_ProgramId_Running", error.Message);` bằng `Assert.Contains("UX_Phases_ProgramId_Live", error.Message); // @ADR-f10-chuyen-phase-001`.

- [x] **Step 12: Chạy integration (template DB dựng lại từ Liquibase) — PASS**

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhasePauseApiTests|FullyQualifiedName~PhaseSchemaTests|FullyQualifiedName~PhaseLifecycleConcurrencyTests"`
Expected: PASS (trước Step 10 test schema FAIL vì chưa có v0.12.0).

- [x] **Step 13: Acceptance — seeder, `PhaseChangeApi`, `PhasePauseSteps`**

`backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs`:
- Trong `<summary>` của lớp đổi `UX_Phases_ProgramId_Running (mỗi chương trình tối đa một phase Running)` thành `UX_Phases_ProgramId_Live (mỗi chương trình tối đa một phase Đang chạy hoặc Tạm dừng — @ADR-f10-chuyen-phase-001)`.
- Thêm method trước `RunningCountAsync`:

```csharp
    /// <summary>
    /// F10 @ADR-f10-chuyen-phase-002: phase Đang chạy → Tạm dừng từ <paramref name="pausedOn"/> (một khoảng dừng mở trong PhasePauses). Không ghi
    /// AuditLogs, không gọi API.
    /// </summary>
    public async Task PausedAsync(Guid phaseId, DateOnly pausedOn)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId && p.Status == PhaseStatus.Running)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PhaseStatus.Paused));
        Assert.Equal(1, rows);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [PhasePauses] ([Id], [PhaseId], [PausedOn], [ResumedOn]) VALUES ({Guid.NewGuid()}, {phaseId}, {pausedOn.ToDateTime(TimeOnly.MinValue)}, NULL)");
    }
```

`backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs`:

```csharp
namespace Coaching.Acceptance.Support;

/// <summary>
/// F10: lệnh tạm dừng / tiếp tục / gia hạn / kết thúc kèm kết luận bằng phiên coach (hoặc token khác). Lệnh ghi ctx.LastResponse (qua
/// PhaseLifecycleApi.PostAsync); trước lệnh nhớ số dòng lịch sử của phase để Then "không có dòng mới".
/// </summary>
public sealed class PhaseChangeApi(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, AccountApi accounts)
{
    private string? _otherCoachToken;

    /// <summary>Số dòng lịch sử của phase vừa nhận lệnh, đọc ngay trước lệnh.</summary>
    public int HistoryBefore { get; private set; }

    public async Task RememberHistoryAsync(string phase) => HistoryBefore = (await lifecycle.HistoryAsync(phase)).Count;

    // @BR-f10-chuyen-phase-014: POST …/pause { version, reason }
    public async Task<HttpResponseMessage> PauseAsync(string phase, string? reason = null, string? accessToken = null)
    {
        await RememberHistoryAsync(phase);
        return await lifecycle.PostAsync(phase, "pause", new Dictionary<string, object?> { ["reason"] = reason }, accessToken);
    }

    /// <summary>NFR-f10-chuyen-phase-001: token của một coach không phụ trách học viên (tạo một lần mỗi scenario).</summary>
    public async Task<string> OtherCoachTokenAsync()
    {
        if (_otherCoachToken is not null)
            return _otherCoachToken;
        var email = $"coach-{Guid.NewGuid():N}@acceptance.local";
        await accounts.CreateCoachAccountAsync(email);
        _otherCoachToken = (await ctx.LoginOkAsync(email, "Coach@12345", "admin")).AccessToken;
        return _otherCoachToken;
    }
}
```

`backend/tests/Coaching.Acceptance/Steps/PhasePauseSteps.cs`:

```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 2 — tạm dừng phase, phase sống chặn tự chạy / phát hành, trạng thái coaching (BR-f10-chuyen-phase-014…017, 025, 026, NFR-001 coach
/// khác). Tiền đề trạng thái dựng bằng PhaseStateSeeder (không ghi lịch sử).
/// </summary>
[Binding]
public sealed class PhasePauseSteps(AcceptanceContext ctx, PhaseApi phases, StudentApi students, PhaseLifecycleApi lifecycle,
    PhaseStateSeeder seeder, PhaseChangeApi change)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // ---------- Given ----------

    // @BR-f10-chuyen-phase-014 (tiền đề BR-001, 008, 013, 016…025, NFR-002): phase Đang chạy đã dựng → Tạm dừng từ ngày nêu
    [Given("^phase " + Q + " đã tạm dừng từ " + Q + "$")]
    [Given("^phase " + Q + " đã tạm dừng từ " + Q + " và chưa tiếp tục$")]
    public Task PausedFrom(string phase, string from) => seeder.PausedAsync(phases.IdOf(phase), Date(from));

    // @BR-f10-chuyen-phase-025: chuyển học viên đó sang Đã kết thúc coaching qua API F02
    [Given("^học viên đó đã kết thúc coaching$")]
    public async Task ThatStudentEnded()
    {
        var response = await students.TryChangeStatusAsync(phases.Student, "Ended", "Học viên ngừng tập");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    // @BR-f10-chuyen-phase-026
    [Given("^học viên " + Q + " đang coaching, có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần$")]
    public async Task ActiveWithRunning(string student, string phase, string start, int weeks)
    {
        await lifecycle.SeedRunningAsync(student, phase, Date(start), weeks);
        Assert.Equal("Active", (await students.GetAsync(student)).CoachingStatus);
    }

    // tiền đề BR-012, BR-017, NFR-002: phase nháp đủ buổi và bài của học viên đó, bắt đầu ngày nêu
    [Given("^học viên đó có phase " + Q + " ở dạng nháp bắt đầu " + Q + "$")]
    public Task ThatHasDraftFrom(string phase, string start) => lifecycle.CreateDraftAsync(phases.Student, phase, Date(start), 4);

    // ---------- When ----------

    // @BR-f10-chuyen-phase-014
    [When("^coach tạm dừng phase " + Q + "$")]
    public Task Pause(string phase) => change.PauseAsync(phase);

    // NFR-f10-chuyen-phase-001: coach khác → 404 phase.not_found
    [When("^một coach không phụ trách học viên đó tạm dừng phase " + Q + "$")]
    public async Task OtherCoachPauses(string phase) => await change.PauseAsync(phase, accessToken: await change.OtherCoachTokenAsync());

    // @BR-f10-chuyen-phase-026
    [When("^coach đổi trạng thái coaching của học viên đó sang " + Q + " với lý do " + Q + "$")]
    public async Task ChangeCoaching(string status, string reason)
    {
        var response = await students.TryChangeStatusAsync(phases.Student, StudentApi.CoachingStatuses[status], reason);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    // ---------- Then ----------

    [Then("^phase " + Q + " đang tạm dừng$")]
    [Then("^phase " + Q + " vẫn đang tạm dừng$")]
    public async Task IsPaused(string phase) => Assert.Equal("Paused", (await phases.GetAsync(phase)).Status);

    // @BR-f10-chuyen-phase-015
    [Then("^phase " + Q + " tạm dừng từ " + Q + "$")]
    [Then("^phase " + Q + " vẫn tạm dừng từ " + Q + "$")]
    public async Task PausedSince(string phase, string from)
    {
        var detail = await phases.GetAsync(phase);
        Assert.Equal(("Paused", (DateOnly?)Date(from)), (detail.Status, detail.PausedSince));
    }

    [Then("^việc tạm dừng bị từ chối vì phase không đang chạy$")]
    public Task RejectedNotRunning() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.pause_not_running");

    // @BR-f10-chuyen-phase-025
    [Then("^việc tạm dừng bị từ chối vì học viên đã kết thúc coaching$")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f10-chuyen-phase-026
    [Then("^học viên đó vẫn ở trạng thái coaching " + Q + "$")]
    public async Task CoachingStatusIs(string label) =>
        Assert.Equal(StudentApi.CoachingStatuses[label], (await students.GetAsync(phases.Student)).CoachingStatus);

    // NFR-f10-chuyen-phase-001
    [Then("^phase " + Q + " không tìm thấy với coach đó$")]
    public Task NotFoundForOtherCoach(string phase) => phases.AssertErrorAsync(HttpStatusCode.NotFound, "phase.not_found");

    // @BR-f10-chuyen-phase-017: 409 phase.running_exists, câu chữ nêu phase đang tạm dừng
    [Then("^việc phát hành bị từ chối vì chương trình đang có phase tạm dừng$")]
    public async Task PublishRejectedPaused()
    {
        await phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.running_exists");
        Assert.Contains("đang tạm dừng", await PhaseLifecycleApi.TitleAsync(ctx.LastResponse!));
    }
}
```

> Tham số `phase` của `NotFoundForOtherCoach` là tên phase trong câu; chỉ kiểm phản hồi cuối (`ctx.LastResponse`). Mọi tham số constructor đều được dùng (build bật `TreatWarningsAsErrors`).

- [x] **Step 14: Gỡ tag 11 scenario chạy được**

```bash
f=features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
for t in "Tạm dừng phase đang chạy" "Không tạm dừng lại phase đang tạm dừng" "Không tạm dừng được phase chưa chạy hoặc đã kết thúc" \
  "Phase tạm dừng từ hôm nay" "Phase đã lên lịch không tự chạy khi phase trước đang tạm dừng" \
  "Không phát hành phase bắt đầu hôm nay khi có phase tạm dừng" "Phát hành phase bắt đầu sau ngày kết thúc dự kiến khi có phase tạm dừng" \
  "Không tạm dừng phase của học viên đã kết thúc coaching" "Tạm dừng coaching không tạm dừng phase" \
  "Tạm dừng phase không đổi trạng thái coaching" "Coach khác không tạm dừng được phase của học viên"; do untag "$f" "$t"; done
grep -c "@chua-lam-f10" "$f"
```
Expected: `60`.

- [x] **Step 15: Chạy toàn bộ (từng project một) — PASS**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Plans|FullyQualifiedName~Tracking"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`

Expected: PASS (11 scenario F10 mới chạy; scenario F06a phát hành/kết thúc không đổi).

- [x] **Step 16: Commit**

```bash
git add database/changelog/v0.12.0 database/changelog/db.changelog-master.xml \
  backend/src/Coaching.Domain/Plans/PhaseStatus.cs backend/src/Coaching.Domain/Plans/PhaseStatusExtensions.cs backend/src/Coaching.Domain/Plans/PhasePause.cs \
  backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Plans/PhaseTransition.cs backend/src/Coaching.Domain/Plans/PhaseSchedule.cs \
  backend/src/Coaching.Infrastructure/Persistence/Configurations/PhasePauseConfiguration.cs backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs \
  backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs backend/src/Coaching.Infrastructure/Audit/PhaseHistoryReader.cs \
  backend/src/Coaching.Application/Plans/LivePhaseLoader.cs backend/src/Coaching.Application/Plans/Commands/PausePhase.cs \
  backend/src/Coaching.Application/Plans/PhaseOverlap.cs backend/src/Coaching.Application/Plans/PhaseErrors.cs backend/src/Coaching.Application/Plans/PhaseAudit.cs \
  backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs \
  backend/src/Coaching.Application/Plans/Queries/GetPublishCheck.cs backend/src/Coaching.Application/DependencyInjection.cs \
  backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs \
  backend/tests/Coaching.Domain.Tests/Plans/PhasePauseTests.cs backend/tests/Coaching.Application.Tests/Plans/PausePhaseHandlerTests.cs \
  backend/tests/Coaching.Application.Tests/Plans/PhaseChangeAuditTests.cs backend/tests/Coaching.Application.Tests/Plans/PhaseActivationTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhasePauseApiTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSchemaTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseLifecycleConcurrencyTests.cs \
  backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs \
  backend/tests/Coaching.Acceptance/Steps/PhasePauseSteps.cs features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
git commit -F - <<'MSG'
feat(plans): F10 T2 phase Tạm dừng, phase sống và schema v0.12.0

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
MSG
```

---

### Task 3: Tiếp tục phase — `PhaseTimeline` có khoảng dừng, xác nhận lịch, lùi bản chờ, `GET …/resume-preview`

**Files:**
- Modify (thay toàn bộ): `backend/src/Coaching.Domain/Plans/PhaseTimeline.cs`
- Create: `backend/src/Coaching.Domain/Plans/PhaseResume.cs`
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs`, `PhasePause.cs`, `PhaseVersion.cs`, `PhaseTransition.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` (Ignore `PausePeriods`)
- Create: `backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs`, `backend/src/Coaching.Application/Plans/Commands/ResumePhase.cs`, `backend/src/Coaching.Application/Plans/Queries/PreviewResume.cs`
- Modify: `backend/src/Coaching.Application/Plans/PhaseErrors.cs`, `PhaseDtos.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/PhaseResumeTests.cs`, `backend/tests/Coaching.Application.Tests/Plans/ResumePhaseHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseResumeApiTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseResumeSteps.cs`
- Test (M): `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeRequests.cs`, `backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs`, `backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs`
- Modify: `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` (gỡ 13 tag)

**Interfaces:**
- Consumes: Task 1 `PhaseTimeline`/`PhaseWeek`; Task 2 `PhasePause`, `Phase.Pause/PausedSince/Pauses`, `LivePhaseLoader`, `PhaseChangeReason`, `PhaseAudit.RecordChange/Resumed`, `PhaseChange`, `PhaseChangeApi`, `PhaseStateSeeder.PausedAsync`, `PhaseChangeRequests`.
- Produces:
  ```csharp
  // Domain
  public sealed record PausePeriod(DateOnly From, DateOnly? Until);
  public sealed record PhaseWeek(int Number, DateOnly Start, DateOnly End, int PausedDays = 0);
  // PhaseTimeline: static Of(DateOnly start, int weeks, IEnumerable<PausePeriod> pauses, DateOnly? openUntil = null); int PausedDays; bool IsPausedOn(DateOnly)
  public sealed record PhaseResume(PhaseTransition Transition, int PausedDays, DateOnly PreviousEnd, DateOnly NewEnd);
  public sealed record ResumeSession(DateOnly Date, string Name);
  public sealed record ResumePlan(DateOnly ResumeOn, int PausedDays, DateOnly NewEndDate, IReadOnlyList<ResumeSession> Sessions);
  // Phase: IReadOnlyList<PausePeriod> PausePeriods; PhaseTimeline TimelineOn(DateOnly today); ResumePlan PlanResume(DateOnly today); PhaseResume Resume(DateOnly today)
  // PhasePause: internal int Close(DateOnly resumedOn); internal PhasePause CopyFor(Guid phaseId)
  // PhaseVersion: internal void ShiftEffectiveDate(int days)
  // PhaseStateCodes.ResumeNotPaused = "phase.resume_not_paused"
  // Application
  public sealed record ShiftItemDto(Guid PhaseId, string Name, DateOnly PreviousStart, DateOnly NewStart);
  public sealed record ResumeSessionDto(DateOnly Date, string Name);
  public sealed record ResumePreviewDto(DateOnly ResumeOn, int PausedDays, DateOnly NewEndDate, IReadOnlyList<ResumeSessionDto> RemainingSessions, IReadOnlyList<ShiftItemDto> Shifts);
  public sealed record PausePeriodDto(DateOnly PausedOn, DateOnly? ResumedOn);
  // WeekRangeDto(int Number, DateOnly Start, DateOnly End, int PausedDays = 0); PhaseDetailDto(..., IReadOnlyList<PausePeriodDto>? Pauses = null)
  public sealed record ResumePhaseCommand(string? Version, bool? ScheduleConfirmed, string? Reason = null);
  public sealed class ResumePhaseHandler { Task<Result<PhaseDetailDto>> HandleAsync(Guid id, ResumePhaseCommand command, CancellationToken ct = default); }
  public sealed class PreviewResumeHandler { Task<Result<ResumePreviewDto>> HandleAsync(Guid id, CancellationToken ct = default); }
  // PhaseErrors.ResumeNotPaused (409), ResumeScheduleUnconfirmed (400)
  // API: GET /api/admin/phases/{id}/resume-preview; POST /api/admin/phases/{id}/resume
  // Acceptance: PhaseChangeApi(ctx, lifecycle, accounts, PhaseApi phases, StudentApi students) + LastResumePreview, ResumeAsync, ResumePreviewAsync, SessionDatesAsync
  //   PhaseStateSeeder.PastPauseAsync(Guid, DateOnly, int), VersionAsync(Guid, DateOnly effectiveDate, DateOnly createdOn)
  // Integration: PhaseChangeRequests.PausedSinceAsync, ResumeAsync
  ```

**Owns:** `@BR-f10-chuyen-phase-018`, `@BR-f10-chuyen-phase-019`, `@BR-f10-chuyen-phase-020`, `@BR-f10-chuyen-phase-021`, `@BR-f10-chuyen-phase-022`, `@ADR-f10-chuyen-phase-008`

- [ ] **Step 1: Domain test tiếp tục (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseResumeTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseResumeTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    /// <summary>Phase 2 (10/11, 4 tuần, buổi Push thứ Hai) Đang chạy rồi Tạm dừng từ <paramref name="pausedOn"/>.</summary>
    private static Phase PausedOn(DateOnly pausedOn)
    {
        var phase = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase.Pause(pausedOn);
        return phase;
    }

    /// <summary>Phase 2 (10/11, 4 tuần) chỉ có buổi "Full body" thứ Sáu, Đang chạy.</summary>
    private static Phase RunningWithFriday()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(11, 10), 4, 1, "Phase 2"), ("Full body", 4, 1));
        phase.Publish(D(11, 10), programHasRunning: false, startToday: false);
        return phase;
    }

    // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-020: dừng 04/12, tiếp tục 09/12 → dừng 5 ngày, kết thúc dự kiến 07/12 → 12/12; Đang chạy,
    // khoảng dừng đóng ở ngày tiếp tục
    [Fact]
    public void BR020_Resuming_moves_the_planned_end_by_the_paused_days()
    {
        var phase = PausedOn(D(12, 4));

        var resumed = phase.Resume(D(12, 9));

        Assert.Equal(new PhaseTransition(PhaseStatus.Paused, PhaseStatus.Running, D(11, 10), null), resumed.Transition);
        Assert.Equal((5, D(12, 7), D(12, 12)), (resumed.PausedDays, resumed.PreviousEnd, resumed.NewEnd));
        Assert.Equal((PhaseStatus.Running, D(12, 12), (DateOnly?)null), (phase.Status, phase.EndDate, phase.PausedSince));
        var pause = Assert.Single(phase.Pauses);
        Assert.Equal((D(12, 4), (DateOnly?)D(12, 9)), (pause.PausedOn, pause.ResumedOn));
    }

    // @BR-f10-chuyen-phase-020: dừng và tiếp tục cùng ngày → 0 ngày, kết thúc dự kiến giữ 07/12
    [Fact]
    public void BR020_Pausing_and_resuming_the_same_day_moves_nothing()
    {
        var phase = PausedOn(D(12, 4));

        var resumed = phase.Resume(D(12, 4));

        Assert.Equal((0, D(12, 7)), (resumed.PausedDays, phase.EndDate));
    }

    // @BR-f10-chuyen-phase-020: dừng 3 ngày rồi lần sau dừng 2 ngày → kết thúc dự kiến lùi tổng 5 ngày
    [Fact]
    public void BR020_Pauses_add_up()
    {
        var phase = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase.Pause(D(11, 20));
        phase.Resume(D(11, 23));
        phase.Pause(D(12, 8));

        phase.Resume(D(12, 10));

        Assert.Equal((5, D(12, 12)), (phase.Timeline.PausedDays, phase.EndDate));
    }

    // @BR-f10-chuyen-phase-018: chỉ phase Tạm dừng — Đang chạy / Đã lên lịch / Nháp → phase.resume_not_paused (cả khi xem trước)
    [Fact]
    public void BR018_Only_paused_phases_can_be_resumed()
    {
        var running = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var scheduled = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var draft = PhaseLifecycleFixtures.Draft("Phase 4", D(12, 8));

        Assert.Equal("phase.resume_not_paused", ErrorOf(() => running.Resume(D(12, 9))));
        Assert.Equal("phase.resume_not_paused", ErrorOf(() => running.PlanResume(D(12, 9))));
        Assert.Equal("phase.resume_not_paused", ErrorOf(() => scheduled.Resume(D(12, 9))));
        Assert.Equal("phase.resume_not_paused", ErrorOf(() => draft.Resume(D(12, 9))));
        Assert.Equal(PhaseStatus.Running, running.Status);
    }

    // @BR-f10-chuyen-phase-021: buổi thứ Sáu 04/12 (ngày dừng) chuyển sang 09/12; buổi trước ngày dừng giữ nguyên; ngày sau lùi theo lịch gốc
    [Fact]
    public void BR021_Remaining_sessions_move_by_the_paused_days()
    {
        var phase = RunningWithFriday();
        phase.Pause(D(12, 4));

        phase.Resume(D(12, 9));

        Assert.Equal("Full body", phase.SessionOn(D(11, 27))?.Name);
        Assert.Null(phase.SessionOn(D(12, 4)));
        Assert.Equal("Full body", phase.SessionOn(D(12, 9))?.Name);
        Assert.Null(phase.SessionOn(D(12, 11))); // 11/12 theo lịch gốc là 06/12 (Chủ nhật)
        Assert.Null(phase.SessionOn(D(12, 13))); // sau ngày kết thúc dự kiến mới 12/12
    }

    // @BR-f10-chuyen-phase-021: dừng 20/11 → 25/11 giữa tuần 2 → tuần 2 vẫn đủ 7 ngày tập, kết thúc 28/11; tuần 3 bắt đầu 29/11
    [Fact]
    public void BR021_A_week_with_a_pause_still_has_7_training_days()
    {
        var phase = PausedOn(D(11, 20));

        phase.Resume(D(11, 25));

        Assert.Equal(new PhaseWeek(2, D(11, 17), D(11, 28), 5), phase.Timeline.WeekRange(2));
        Assert.Equal(D(11, 29), phase.Timeline.WeekRange(3).Start);
        Assert.Equal(new PhaseWeek(1, D(11, 10), D(11, 16)), phase.Timeline.WeekRange(1));
    }

    // @BR-f10-chuyen-phase-022 @ADR-f10-chuyen-phase-008: bản chờ hiệu lực 06/12 (từ ngày dừng 04/12 trở đi) → tiếp tục 09/12 → 11/12; trong lúc
    // dừng không bản chờ nào được áp dụng; Bản 1 không đổi
    [Fact]
    public void BR022_Pending_version_from_the_pause_day_moves_by_the_paused_days()
    {
        var phase = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase.CreateVersion(phase.CaptureContent() with { Goal = "Bản chờ" }, D(12, 6), "Đổi mục tiêu", D(12, 3), Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.FromHours(7)));
        phase.Pause(D(12, 4));

        Assert.Null(phase.ApplyDueVersion(D(12, 7)));
        phase.Resume(D(12, 9));

        Assert.Equal(D(12, 11), phase.PendingVersion!.EffectiveDate);
        Assert.Equal(D(11, 10), phase.CurrentVersion!.EffectiveDate);
    }

    // @BR-f10-chuyen-phase-022: bản đã áp dụng trước khi dừng (03/12) không đổi
    [Fact]
    public void BR022_Version_applied_before_the_pause_is_unchanged()
    {
        var phase = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase.CreateVersion(phase.CaptureContent() with { Goal = "Bản mới" }, D(12, 3), "Đổi mục tiêu", D(12, 3), Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.FromHours(7)));
        phase.Pause(D(12, 4));

        phase.Resume(D(12, 9));

        var applied = phase.Versions.Single(v => v.Number == 2);
        Assert.Equal((PhaseVersionStatus.Applied, D(12, 3)), (applied.Status, applied.EffectiveDate));
    }

    // @BR-f10-chuyen-phase-019: xem trước lịch nếu tiếp tục hôm nay — ngày kết thúc mới + buổi còn lại; phase không đổi
    [Fact]
    public void BR019_Plan_resume_shows_the_new_end_and_remaining_sessions_without_changing_the_phase()
    {
        var phase = RunningWithFriday();
        phase.Pause(D(12, 4));

        var plan = phase.PlanResume(D(12, 9));

        Assert.Equal((D(12, 9), 5, D(12, 12)), (plan.ResumeOn, plan.PausedDays, plan.NewEndDate));
        Assert.Equal(new[] { new ResumeSession(D(12, 9), "Full body") }, plan.Sessions);
        Assert.Equal((PhaseStatus.Paused, D(12, 7)), (phase.Status, phase.EndDate));
    }

    // @ADR-f10-chuyen-phase-002: khoảng đang mở chưa tính ngày nào trong Timeline; TimelineOn(hôm nay) tính tới hôm qua
    [Fact]
    public void ADR002_Open_pause_counts_up_to_yesterday_when_asked_for_today()
    {
        var phase = PausedOn(D(12, 4));

        Assert.Equal(D(12, 7), phase.EndDate);
        var asOf = phase.TimelineOn(D(12, 9));
        Assert.Equal(D(12, 12), asOf.EndDate);
        Assert.True(asOf.IsPausedOn(D(12, 8)));
        Assert.False(asOf.IsPausedOn(D(12, 9)));
        Assert.Null(phase.SessionOn(D(12, 7))); // ngày đang dừng không có buổi
    }
}
```

- [ ] **Step 2: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseResumeTests"`
Expected: FAIL — biên dịch: `Phase.Resume`, `PlanResume`, `TimelineOn`, `ResumeSession`, `PhaseWeek` 4 tham số, `PhaseTimeline.PausedDays/IsPausedOn` chưa có.

- [ ] **Step 3: Domain — lịch có khoảng dừng, tiếp tục, lùi bản chờ**

`backend/src/Coaching.Domain/Plans/PhaseTimeline.cs` — thay toàn bộ file:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>@ADR-f10-chuyen-phase-002: một khoảng tạm dừng [<see cref="From"/>, <see cref="Until"/>) theo ngày lịch; <see cref="Until"/> null = đang dừng.</summary>
public sealed record PausePeriod(DateOnly From, DateOnly? Until);

/// <summary>
/// Một tuần của phase: 7 ngày tập, từ <see cref="Start"/> tới <see cref="End"/> (ngày lịch). <see cref="PausedDays"/> = số ngày dừng nằm giữa hai mốc
/// — tuần vẫn có đủ 7 ngày tập (@BR-f10-chuyen-phase-021).
/// </summary>
public sealed record PhaseWeek(int Number, DateOnly Start, DateOnly End, int PausedDays = 0);

/// <summary>
/// @ADR-f10-chuyen-phase-002: NGUỒN DUY NHẤT của lịch phase. Ngày kết thúc dự kiến = bắt đầu + 7×số tuần − 1 + tổng ngày dừng; ngày <c>d</c> là ngày
/// dừng nếu nằm trong một khoảng dừng; ngày tập thứ k = <c>d − bắt đầu − số ngày dừng trước d</c>; tuần n và buổi trong ngày suy từ ngày tập.
/// </summary>
public sealed class PhaseTimeline
{
    private readonly IReadOnlyList<(DateOnly From, DateOnly Until)> _pauses;

    private PhaseTimeline(DateOnly start, int weeks, IReadOnlyList<(DateOnly From, DateOnly Until)> pauses)
    {
        Start = start;
        Weeks = weeks;
        _pauses = pauses;
    }

    public static PhaseTimeline Of(DateOnly start, int weeks) => new(start, weeks, []);

    /// <summary>
    /// <paramref name="openUntil"/>: khoảng đang mở được tính tới ngày này (không gồm) — truyền hôm nay = "tính tới hôm qua" (ADR-f10-chuyen-phase-002);
    /// null = khoảng mở chưa tính ngày nào (như thể tiếp tục ngay ngày dừng).
    /// </summary>
    public static PhaseTimeline Of(DateOnly start, int weeks, IEnumerable<PausePeriod> pauses, DateOnly? openUntil = null)
    {
        ArgumentNullException.ThrowIfNull(pauses);
        var closed = pauses
            .Select(p => (p.From, Until: p.Until ?? (openUntil is { } until && until > p.From ? until : p.From)))
            .Where(p => p.Until > p.From)
            .OrderBy(p => p.From)
            .ToList();
        return new PhaseTimeline(start, weeks, closed);
    }

    public DateOnly Start { get; }

    public int Weeks { get; }

    /// <summary>@BR-f10-chuyen-phase-020: tổng số ngày đã dừng (mỗi khoảng = ngày tiếp tục − ngày tạm dừng).</summary>
    public int PausedDays => _pauses.Sum(p => p.Until.DayNumber - p.From.DayNumber);

    // @BR-f05a-phase-buoi-tap-007 @BR-f10-chuyen-phase-020: spec §1 — bắt đầu + số tuần × 7 − 1, cộng thêm tổng số ngày đã tạm dừng
    public DateOnly EndDate => Start.AddDays(7 * Weeks - 1 + PausedDays);

    /// <summary>@BR-f10-chuyen-phase-023: ngày nằm trong một khoảng dừng.</summary>
    public bool IsPausedOn(DateOnly day) => _pauses.Any(p => day >= p.From && day < p.Until);

    /// <summary>@BR-f10-chuyen-phase-021: ngày lịch của ngày tập thứ <paramref name="index"/> — mỗi khoảng dừng bắt đầu từ ngày đó trở về trước đẩy lùi.</summary>
    public DateOnly DateOfTrainingDay(int index)
    {
        var day = Start.AddDays(index);
        foreach (var (from, until) in _pauses)
        {
            if (from <= day)
                day = day.AddDays(until.DayNumber - from.DayNumber);
        }
        return day;
    }

    /// <summary>Ngày tập thứ mấy (đếm từ 0) của ngày lịch <paramref name="day"/>; trước ngày bắt đầu hoặc ngày dừng → null. Ngày quá hạn vẫn có số.</summary>
    public int? TrainingDayOf(DateOnly day)
    {
        if (day < Start || IsPausedOn(day))
            return null;
        var pausedBefore = _pauses.Where(p => p.Until <= day).Sum(p => p.Until.DayNumber - p.From.DayNumber);
        return day.DayNumber - Start.DayNumber - pausedBefore;
    }

    /// <summary>@BR-f10-chuyen-phase-021: ngày "theo lịch gốc" (= bắt đầu + ngày tập) — lịch tuần mẫu xếp buổi theo thứ của ngày này.</summary>
    public DateOnly? ScheduleDateOf(DateOnly day) => TrainingDayOf(day) is { } index ? Start.AddDays(index) : null;

    /// <summary>@BR-f05a-phase-buoi-tap-006: tuần chứa ngày <paramref name="day"/>; trước ngày bắt đầu hoặc ngày dừng → null.</summary>
    public int? WeekOf(DateOnly day) => TrainingDayOf(day) is { } index ? index / 7 + 1 : null;

    /// <summary>@BR-f10-chuyen-phase-021: tuần n gồm ngày tập 7(n−1) … 7n−1; mốc tuần còn lại lùi đúng số ngày dừng trước nó.</summary>
    public PhaseWeek WeekRange(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        var start = DateOfTrainingDay(7 * (number - 1));
        var end = DateOfTrainingDay(7 * number - 1);
        var paused = _pauses.Sum(p =>
            Math.Max(0, Math.Min(p.Until.DayNumber, end.DayNumber + 1) - Math.Max(p.From.DayNumber, start.DayNumber)));
        return new PhaseWeek(number, start, end, paused);
    }

    public IReadOnlyList<PhaseWeek> WeekRanges() => Enumerable.Range(1, Weeks).Select(WeekRange).ToList();
}
```

`backend/src/Coaching.Domain/Plans/PhaseResume.cs`:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>@BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-029: kết quả tiếp tục — số ngày đã dừng, ngày kết thúc dự kiến trước / sau.</summary>
public sealed record PhaseResume(PhaseTransition Transition, int PausedDays, DateOnly PreviousEnd, DateOnly NewEnd);

/// <summary>Một buổi còn lại sau khi lùi lịch.</summary>
public sealed record ResumeSession(DateOnly Date, string Name);

/// <summary>@BR-f10-chuyen-phase-019: lịch nếu tiếp tục vào <see cref="ResumeOn"/> — ngày kết thúc dự kiến mới và các buổi còn lại.</summary>
public sealed record ResumePlan(DateOnly ResumeOn, int PausedDays, DateOnly NewEndDate, IReadOnlyList<ResumeSession> Sessions);
```

`backend/src/Coaching.Domain/Plans/PhasePause.cs` — thêm vào cuối lớp:

```csharp

    // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-020: ngày tiếp tục là hôm nay; số ngày dừng = ngày tiếp tục − ngày tạm dừng
    internal int Close(DateOnly resumedOn)
    {
        if (resumedOn < PausedOn)
            throw new DomainException(PhaseStateCodes.ResumeNotPaused, "Ngày tiếp tục không được trước ngày tạm dừng.");
        ResumedOn = resumedOn;
        return resumedOn.DayNumber - PausedOn.DayNumber;
    }

    /// <summary>Bản sao cho bản làm việc (Phase.CreateWorkingCopy) — không thuộc DbContext.</summary>
    internal PhasePause CopyFor(Guid phaseId) => new(Id) { PhaseId = phaseId, PausedOn = PausedOn, ResumedOn = ResumedOn };
```

`backend/src/Coaching.Domain/Plans/PhaseVersion.cs` — sau method `MarkNotApplied()` thêm:

```csharp

    /// <summary>@BR-f10-chuyen-phase-022 @ADR-f10-chuyen-phase-008: bản chờ lùi ngày hiệu lực đúng số ngày phase đã dừng.</summary>
    internal void ShiftEffectiveDate(int days) => EffectiveDate = EffectiveDate.AddDays(days);
```

`backend/src/Coaching.Domain/Plans/PhaseTransition.cs` — sau dòng `PauseNotRunning` thêm:

```csharp
    public const string ResumeNotPaused = "phase.resume_not_paused"; // @BR-f10-chuyen-phase-018 — 409
```

`backend/src/Coaching.Domain/Plans/Phase.cs`:
- Thay khối Task 1

```csharp
    /// <summary>@ADR-f10-chuyen-phase-002: lịch của phase (ngày kết thúc dự kiến, tuần, ngày tập) — một nguồn cho mọi phép tính ngày.</summary>
    public PhaseTimeline Timeline => PhaseTimeline.Of(StartDate, Weeks);
```

bằng

```csharp
    /// <summary>@ADR-f10-chuyen-phase-002: khoảng tạm dừng dạng giá trị (theo ngày dừng) cho <see cref="PhaseTimeline"/>.</summary>
    public IReadOnlyList<PausePeriod> PausePeriods =>
        _pauses.OrderBy(p => p.PausedOn).Select(p => new PausePeriod(p.PausedOn, p.ResumedOn)).ToList();

    /// <summary>
    /// @ADR-f10-chuyen-phase-002: lịch của phase — một nguồn cho mọi phép tính ngày. Khoảng đang mở chưa tính ngày nào (ngày kết thúc dự kiến như thể
    /// tiếp tục ngay ngày dừng); cần "tới hôm qua" thì dùng <see cref="TimelineOn"/>.
    /// </summary>
    public PhaseTimeline Timeline => PhaseTimeline.Of(StartDate, Weeks, PausePeriods);

    /// <summary>@ADR-f10-chuyen-phase-002: "Khoảng đang mở tính tới hôm qua khi cần ngày kết thúc dự kiến tạm thời" — <paramref name="today"/> = IClock.Today.</summary>
    public PhaseTimeline TimelineOn(DateOnly today) => PhaseTimeline.Of(StartDate, Weeks, PausePeriods, today);
```

- Thay method `SessionOn` (Task 1) bằng:

```csharp
    /// <summary>
    /// @BR-f05a-phase-buoi-tap-013 @BR-f10-chuyen-phase-021: buổi của một ngày là buổi xếp vào thứ của ngày "theo lịch gốc"; ngày dừng (khoảng đang mở
    /// tính tới hết ngày được hỏi) và ngày ngoài phase → null.
    /// </summary>
    public PhaseSession? SessionOn(DateOnly date)
    {
        var timeline = TimelineOn(date.AddDays(1));
        if (date > timeline.EndDate || timeline.ScheduleDateOf(date) is not { } scheduleDate)
            return null;
        return _sessions.SingleOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(scheduleDate));
    }
```

- Sau method `Pause(DateOnly today)` (Task 2) thêm:

```csharp

    /// <summary>
    /// @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-021: lịch nếu tiếp tục hôm nay — ngày kết thúc dự kiến mới và các buổi còn
    /// lại (từ hôm nay tới ngày kết thúc mới, theo nội dung đang áp dụng). Không đổi gì: dùng để coach xác nhận và để tính đề xuất lùi.
    /// </summary>
    public ResumePlan PlanResume(DateOnly today)
    {
        var since = EnsurePausedSince();
        var timeline = TimelineOn(today);
        var sessions = new List<ResumeSession>();
        for (var day = today; day <= timeline.EndDate; day = day.AddDays(1))
        {
            if (timeline.ScheduleDateOf(day) is { } scheduleDate
                && _sessions.SingleOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(scheduleDate)) is { } session)
                sessions.Add(new ResumeSession(day, session.Name));
        }
        return new ResumePlan(today, today.DayNumber - since.DayNumber, timeline.EndDate, sessions);
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-022 @ADR-f10-chuyen-phase-008: tiếp tục phase Tạm dừng từ
    /// <paramref name="today"/> — đóng khoảng dừng (số ngày dừng = hôm nay − ngày tạm dừng), ngày kết thúc dự kiến và mốc tuần còn lại lùi theo; bản chờ
    /// có ngày hiệu lực từ ngày tạm dừng trở đi lùi đúng số ngày đã dừng. Xác nhận lịch (BR-019) và đề xuất lùi (BR-024) do handler kiểm trước.
    /// </summary>
    public PhaseResume Resume(DateOnly today)
    {
        EnsurePausedSince();
        var previousEnd = EndDate;
        var open = _pauses.Single(p => p.IsOpen);
        var days = open.Close(today);
        foreach (var pending in _versions.Where(v => v.Status == PhaseVersionStatus.Pending && v.EffectiveDate >= open.PausedOn))
            pending.ShiftEffectiveDate(days);
        Status = PhaseStatus.Running;
        return new PhaseResume(new PhaseTransition(PhaseStatus.Paused, PhaseStatus.Running, StartDate, null), days, previousEnd, EndDate);
    }

    // @BR-f10-chuyen-phase-018: chỉ phase Tạm dừng tiếp tục được
    private DateOnly EnsurePausedSince() =>
        Status == PhaseStatus.Paused && PausedSince is { } since
            ? since
            : throw new DomainException(PhaseStateCodes.ResumeNotPaused, "Chỉ tiếp tục được phase đang tạm dừng.");
```

- Trong `CreateWorkingCopy` ngay trước `copy.ApplyContent(content ?? CaptureContent());` thêm:

```csharp
        copy._pauses.AddRange(_pauses.Select(p => p.CopyFor(Id))); // @ADR-f10-chuyen-phase-002: bản làm việc cùng lịch (ngày dừng) với phase thật
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` — sau `builder.Ignore(p => p.PausedSince);` thêm `builder.Ignore(p => p.PausePeriods);`.

- [ ] **Step 4: Chạy Domain test — PASS (cả bộ Domain vẫn xanh)**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS (`PhaseTimelineTests` của Task 1 vẫn đúng vì không có khoảng dừng; `PhaseWeek` 3 tham số dùng giá trị mặc định `PausedDays = 0`).

- [ ] **Step 5: Application test tiếp tục (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/ResumePhaseHandlerTests.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class ResumePhaseHandlerTests
{
    private const string AnyVersion = "AQ==";

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Student _student;
    private readonly Program _program;

    public ResumePhaseHandlerTests()
    {
        (_coach, var coachId) = PlanFakes.CurrentCoach();
        _student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        _students.Students.Add(_student);
        _program = Program.Create(coachId, _student.Id);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private Phase PausedOn(DateOnly pausedOn)
    {
        var phase = LifecyclePhases.Running(_program, "Phase 2", D(11, 10));
        phase.Pause(pausedOn);
        _phases.Program.Add(phase);
        return phase;
    }

    private Task<Result<PhaseDetailDto>> ResumeAsync(Phase phase, DateOnly today, bool? confirmed = true)
    {
        var clock = new FakeClock(today);
        var activation = new PhaseActivation(clock, _unitOfWork, _programs, _students, _phases, _audit);
        return new ResumePhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, clock, activation)
            .HandleAsync(phase.Id, new ResumePhaseCommand(AnyVersion, confirmed));
    }

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-029: dừng 04/12, tiếp tục 09/12 → Đang chạy, kết thúc 12/12; một dòng
    // phase.resumed "Tạm dừng → Đang chạy", dừng 5 ngày, kết thúc 07/12 → 12/12; khoá chương trình, lưu một lần
    [Fact]
    public async Task BR018_Resuming_a_paused_phase()
    {
        var phase2 = PausedOn(D(12, 4));

        var result = await ResumeAsync(phase2, D(12, 9));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Running", D(12, 12)), (result.Value.Status, result.Value.EndDate));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(("phase.resumed", false), (entry.Action, entry.System));
        var details = PhaseAudit.ParseDetails(entry.Details)!;
        Assert.Equal(("Paused", "Running", (int?)5, (DateOnly?)D(12, 7), (DateOnly?)D(12, 12)),
            (details.From, details.To, details.PausedDays, details.PreviousEnd, details.NewEnd));
        Assert.Equal((1, 1), (_unitOfWork.SaveCount, _phases.LockCalls));
    }

    // @BR-f10-chuyen-phase-019: chưa xác nhận lịch → 400 phase.resume_schedule_unconfirmed trước khi khoá; phase vẫn Tạm dừng, ngày kết thúc không đổi
    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task BR019_Resuming_without_schedule_confirmation_is_rejected(bool? confirmed)
    {
        var phase2 = PausedOn(D(12, 4));

        var result = await ResumeAsync(phase2, D(12, 9), confirmed);

        Assert.Equal(("phase.resume_schedule_unconfirmed", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal((PhaseStatus.Paused, D(12, 7), 0), (phase2.Status, phase2.EndDate, _phases.LockCalls));
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-018: phase Đang chạy → 409 phase.resume_not_paused
    [Fact]
    public async Task BR018_Resuming_a_running_phase_is_rejected()
    {
        var phase2 = LifecyclePhases.Running(_program, "Phase 2", D(11, 10));
        _phases.Program.Add(phase2);

        var result = await ResumeAsync(phase2, D(12, 9));

        Assert.Equal(("phase.resume_not_paused", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-025: học viên Đã kết thúc coaching → 409 phase.student_ended; phase vẫn Tạm dừng
    [Fact]
    public async Task BR025_Resuming_is_rejected_when_the_student_ended_coaching()
    {
        var phase2 = PausedOn(D(12, 1));
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);

        var result = await ResumeAsync(phase2, D(12, 4));

        Assert.Equal(("phase.student_ended", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(PhaseStatus.Paused, phase2.Status);
        AssertNothingSaved();
    }

    // @ADR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-022: bản chờ hiệu lực đúng ngày tạm dừng 04/12 → tiếp tục 06/12 lùi sang 06/12 = hôm nay → được áp
    // dụng ngay sau khi tiếp tục (Hệ thống ghi phase.version_applied)
    [Fact]
    public async Task ADR008_Pending_version_shifted_to_today_is_applied_after_resuming()
    {
        var phase2 = LifecyclePhases.Running(_program, "Phase 2", D(11, 10));
        phase2.CreateVersion(phase2.CaptureContent() with { Goal = "Bản chờ" }, D(12, 4), "Đổi mục tiêu", D(12, 3), Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.FromHours(7)));
        phase2.Pause(D(12, 4));
        _phases.Program.Add(phase2);

        var result = await ResumeAsync(phase2, D(12, 6));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((2, D(12, 6)), (phase2.CurrentVersion!.Number, phase2.CurrentVersion.EffectiveDate));
        Assert.Contains(_audit.Entries, e => e.Action == "phase.version_applied" && e.System);
        Assert.Contains(_audit.Entries, e => e.Action == "phase.resumed" && !e.System);
    }
}
```

- [ ] **Step 6: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~ResumePhaseHandlerTests"`
Expected: FAIL — biên dịch: `ResumePhaseHandler`, `ResumePhaseCommand` chưa có.

- [ ] **Step 7: Application — lệnh tiếp tục, xem trước, DTO, lỗi; API**

`backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs`:

```csharp
namespace Coaching.Application.Plans;

/// <summary>@ADR-f10-chuyen-phase-003: một phase Đã lên lịch bị lùi trong đề xuất (tên để coach đọc).</summary>
public sealed record ShiftItemDto(Guid PhaseId, string Name, DateOnly PreviousStart, DateOnly NewStart);

/// <summary>@BR-f10-chuyen-phase-019: một buổi còn lại sau khi lùi lịch.</summary>
public sealed record ResumeSessionDto(DateOnly Date, string Name);

/// <summary>
/// @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-021: GET …/resume-preview — lịch nếu tiếp tục hôm nay (giờ VN). Shifts: đề
/// xuất lùi các phase Đã lên lịch bị chồng (Task 4 điền; Task 3 luôn rỗng).
/// </summary>
public sealed record ResumePreviewDto(DateOnly ResumeOn, int PausedDays, DateOnly NewEndDate, IReadOnlyList<ResumeSessionDto> RemainingSessions,
    IReadOnlyList<ShiftItemDto> Shifts);

/// <summary>@ADR-f10-chuyen-phase-002: một khoảng tạm dừng của phase (ResumedOn null = đang dừng).</summary>
public sealed record PausePeriodDto(DateOnly PausedOn, DateOnly? ResumedOn);
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs`:
- Thay `public sealed record WeekRangeDto(int Number, DateOnly Start, DateOnly End);` bằng

```csharp
public sealed record WeekRangeDto(int Number, DateOnly Start, DateOnly End, int PausedDays = 0); // @BR-f10-chuyen-phase-021: tuần vẫn đủ 7 ngày tập
```

- Trong `PhaseDetailDto` thay `DateOnly? PausedSince = null) // @BR-f10-chuyen-phase-015: ngày tạm dừng (null = không tạm dừng)` bằng

```csharp
    DateOnly? PausedSince = null, // @BR-f10-chuyen-phase-015: ngày tạm dừng (null = không tạm dừng)
    IReadOnlyList<PausePeriodDto>? Pauses = null) // @ADR-f10-chuyen-phase-002: các khoảng tạm dừng theo ngày dừng
```

- Trong `PhaseDetailDto.From` thay `p.Timeline.WeekRanges().Select(w => new WeekRangeDto(w.Number, w.Start, w.End)).ToList(), // @BR-f05a-phase-buoi-tap-006 @ADR-f10-chuyen-phase-002` bằng

```csharp
        p.Timeline.WeekRanges().Select(w => new WeekRangeDto(w.Number, w.Start, w.End, w.PausedDays)).ToList(), // @BR-f05a-phase-buoi-tap-006 @BR-f10-chuyen-phase-021
```

  và thay dòng cuối `p.PausedSince);` bằng

```csharp
        p.PausedSince,
        p.Pauses.Select(x => new PausePeriodDto(x.PausedOn, x.ResumedOn)).ToList());
```

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — sau `ReasonTooLong` thêm:

```csharp

    // @BR-f10-chuyen-phase-018
    public static readonly Error ResumeNotPaused =
        new(PhaseStateCodes.ResumeNotPaused, "Chỉ tiếp tục được phase đang tạm dừng.", ErrorKind.Conflict);

    // @BR-f10-chuyen-phase-019
    public static readonly Error ResumeScheduleUnconfirmed =
        new("phase.resume_schedule_unconfirmed", "Xem và xác nhận lịch sau khi lùi trước khi tiếp tục phase.");
```

  và trong `StateConflictCodes` thêm `PhaseStateCodes.ResumeNotPaused, // @BR-f10-chuyen-phase-018`.

`backend/src/Coaching.Application/Plans/Commands/ResumePhase.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @BR-f10-chuyen-phase-019: thân POST …/resume — <see cref="ScheduleConfirmed"/> phải là true (coach đã xem lịch sau khi lùi — GET …/resume-preview);
/// lý do tuỳ chọn (@BR-f10-chuyen-phase-029).
/// </summary>
public sealed record ResumePhaseCommand(string? Version, bool? ScheduleConfirmed, string? Reason = null);

/// <summary>
/// @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-020: tiếp tục phase Tạm dừng từ hôm nay — một transaction dưới khoá chương trình; bị từ chối thì không
/// đổi gì, không ghi lịch sử.
/// </summary>
public sealed class ResumePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock,
    PhaseActivation activation)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, ResumePhaseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;
        // @BR-f10-chuyen-phase-019: kiểm trước khi khoá / đổi gì
        if (command.ScheduleConfirmed != true)
            return PhaseErrors.ResumeScheduleUnconfirmed;
        var reason = PhaseChangeReason.Trim(command.Reason);
        if (reason is { Length: > PhaseChangeReason.MaxLength })
            return PhaseErrors.ReasonTooLong;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<PhaseDetailDto>(async token =>
            {
                var loaded = await LivePhaseLoader.LoadAsync(phases, students, coach.Id, id, version, token);
                if (!loaded.IsSuccess)
                    return loaded.Error!;
                var (phase, student, _) = loaded.Value;
                if (LivePhaseLoader.RejectEndedCoaching(student) is { } ended)
                    return ended;
                // @BR-f10-chuyen-phase-018: ngày tiếp tục = hôm nay theo giờ Việt Nam (IClock)
                var today = clock.Today;
                var resumed = PhaseLifecycle.Attempt(() => phase.Resume(today));
                if (!resumed.IsSuccess)
                    return resumed.Error!;
                // @ADR-f10-chuyen-phase-008: bản chờ (đã lùi) tới hạn hôm nay → áp dụng ngay, Hệ thống ghi lịch sử phiên bản
                activation.ApplyDueVersion(phase, today);
                // @BR-f10-chuyen-phase-029: một dòng "Tạm dừng → Đang chạy", số ngày dừng, ngày kết thúc dự kiến trước / sau
                PhaseAudit.RecordChange(audit, PhaseAudit.Resumed, phase.Id,
                    new PhaseChange(PhaseStatus.Paused, PhaseStatus.Running, phase.StartDate, reason,
                        PreviousEnd: resumed.Value.PreviousEnd, NewEnd: resumed.Value.NewEnd, PausedDays: resumed.Value.PausedDays));
                await unitOfWork.SaveChangesAsync(token);
                return PhaseDetailDto.From(phase);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict;
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.Conflict; // NFR-f10-chuyen-phase-002: UX_Phases_ProgramId_Live
        }
    }
}
```

`backend/src/Coaching.Application/Plans/Queries/PreviewResume.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @BR-f10-chuyen-phase-019: GET …/resume-preview — lịch sau khi lùi nếu tiếp tục hôm nay (ngày kết thúc dự kiến mới, buổi còn lại). Không ghi gì.
/// NFR-f10-chuyen-phase-001: phase của coach khác → 404.
/// </summary>
public sealed class PreviewResumeHandler(CurrentCoach currentCoach, IPhaseRepository phases, IClock clock)
{
    public async Task<Result<ResumePreviewDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;
        var plan = PhaseLifecycle.Attempt(() => phase.PlanResume(clock.Today));
        if (!plan.IsSuccess)
            return plan.Error!;
        return new ResumePreviewDto(plan.Value.ResumeOn, plan.Value.PausedDays, plan.Value.NewEndDate,
            plan.Value.Sessions.Select(s => new ResumeSessionDto(s.Date, s.Name)).ToList(), []);
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — sau `services.AddScoped<PausePhaseHandler>(); …` thêm:

```csharp
        services.AddScoped<ResumePhaseHandler>(); // @BR-f10-chuyen-phase-018
        services.AddScoped<PreviewResumeHandler>(); // @BR-f10-chuyen-phase-019
```

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — sau action `Pause` thêm:

```csharp

    // @BR-f10-chuyen-phase-019 NFR-f10-chuyen-phase-001: lịch sau khi lùi nếu tiếp tục hôm nay (không ghi gì)
    [HttpGet("{id:guid}/resume-preview")]
    [ProducesResponseType<ResumePreviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ResumePreview(Guid id, [FromServices] PreviewResumeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-019 NFR-f10-chuyen-phase-001: tiếp tục phase Tạm dừng (cần scheduleConfirmed = true)
    [HttpPost("{id:guid}/resume")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Resume(Guid id, [FromBody] ResumePhaseCommand command, [FromServices] ResumePhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);
```

- [ ] **Step 8: Chạy Application test — PASS**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~ResumePhaseHandlerTests"`
Expected: PASS.

- [ ] **Step 9: Integration test tiếp tục (đỏ → xanh)**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeRequests.cs` — thêm `using Microsoft.EntityFrameworkCore;` vào đầu file và thêm hai method:

```csharp
    /// <summary>@ADR-f10-chuyen-phase-002: phase Đang chạy → Tạm dừng từ <paramref name="pausedOn"/> (ngày dừng ở quá khứ) thẳng DB.</summary>
    public static async Task PausedSinceAsync(ApiFactory factory, Guid phaseId, DateOnly pausedOn)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Phases] SET [Status] = 'Paused' WHERE [Id] = {phaseId}");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [PhasePauses] ([Id], [PhaseId], [PausedOn], [ResumedOn]) VALUES ({Guid.NewGuid()}, {phaseId}, {pausedOn.ToDateTime(TimeOnly.MinValue)}, NULL)");
    }

    /// <summary>POST …/resume { version, scheduleConfirmed, shifts }.</summary>
    public static Task<HttpResponseMessage> ResumeAsync(HttpClient admin, PhaseDetailDto phase, bool scheduleConfirmed = true,
        object[]? shifts = null) =>
        admin.PostAsJsonAsync(Url(phase.Id, "resume"), new { version = phase.Version, scheduleConfirmed, shifts = shifts ?? [] });
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseResumeApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseResumeApiTests(ApiFactory factory)
{
    // @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-020 @BR-f10-chuyen-phase-021: dừng từ 5 ngày trước → xem trước: dừng 5 ngày, kết thúc lùi 5 ngày, buổi
    // còn lại từ hôm nay; tiếp tục → Đang chạy, tuần có ngày dừng vẫn đủ 7 ngày tập; lịch sử phase.resumed
    [Fact]
    public async Task BR020_Resume_after_5_days_moves_the_end_and_keeps_7_training_days_a_week()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-10));
        await PhaseChangeRequests.PausedSinceAsync(factory, running.Id, today.AddDays(-5));
        var paused = await PhaseRequests.GetAsync(admin, running.Id);

        var preview = (await admin.GetFromJsonAsync<ResumePreviewDto>(PhaseChangeRequests.Url(running.Id, "resume-preview")))!;

        Assert.Equal((today, 5, running.EndDate.AddDays(5)), (preview.ResumeOn, preview.PausedDays, preview.NewEndDate));
        Assert.NotEmpty(preview.RemainingSessions);
        Assert.All(preview.RemainingSessions, s => Assert.True(s.Date >= today));
        Assert.Empty(preview.Shifts);

        var response = await PhaseChangeRequests.ResumeAsync(admin, paused);

        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var resumed = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        Assert.Equal(("Running", running.EndDate.AddDays(5), (DateOnly?)null), (resumed.Status, resumed.EndDate, resumed.PausedSince));
        var week = Assert.Single(resumed.WeekRanges, w => w.PausedDays > 0);
        Assert.Equal(7, week.End.DayNumber - week.Start.DayNumber + 1 - week.PausedDays);
        Assert.Equal((today.AddDays(-5), (DateOnly?)today), (resumed.Pauses!.Single().PausedOn, resumed.Pauses!.Single().ResumedOn));
        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, running.Id), r => r.Action == "phase.resumed");
        Assert.Equal(((int?)5, (DateOnly?)running.EndDate, (DateOnly?)running.EndDate.AddDays(5), "Tiếp tục phase"),
            (row.PausedDays, row.PreviousEnd, row.NewEnd, row.Label));
    }

    // @BR-f10-chuyen-phase-019: tiếp tục khi chưa xác nhận lịch → 400 phase.resume_schedule_unconfirmed; phase vẫn Tạm dừng
    [Fact]
    public async Task BR019_Resume_without_schedule_confirmation_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-10));
        var paused = await PhaseChangeRequests.PauseOkAsync(admin, running);

        var response = await PhaseChangeRequests.ResumeAsync(admin, paused, scheduleConfirmed: false);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.resume_schedule_unconfirmed");
        Assert.Equal("Paused", (await PhaseRequests.GetAsync(admin, running.Id)).Status);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseResumeApiTests"`
Expected: PASS (chạy trước Step 7 thì FAIL — route chưa có, 404/405).

- [ ] **Step 10: Acceptance — seeder, `PhaseChangeApi`, `PhaseResumeSteps`**

`backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs` — thêm `using Coaching.Application.Abstractions;` và hai method:

```csharp
    /// <summary>
    /// F10 @BR-f10-chuyen-phase-020: một khoảng dừng ĐÃ ĐÓNG [<paramref name="pausedOn"/>, <paramref name="pausedOn"/> + <paramref name="days"/>) của phase
    /// (giữ trạng thái phase). Không ghi lịch sử.
    /// </summary>
    public async Task PastPauseAsync(Guid phaseId, DateOnly pausedOn, int days)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [PhasePauses] ([Id], [PhaseId], [PausedOn], [ResumedOn]) VALUES ({Guid.NewGuid()}, {phaseId}, {pausedOn.ToDateTime(TimeOnly.MinValue)}, {pausedOn.AddDays(days).ToDateTime(TimeOnly.MinValue)})");
    }

    /// <summary>
    /// F10 @BR-f10-chuyen-phase-022: phiên bản (đổi mục tiêu) của phase Đang chạy hiệu lực <paramref name="effectiveDate"/>, tạo ngày
    /// <paramref name="createdOn"/> qua Phase.CreateVersion — sau ngày tạo → Chờ; cùng ngày → Áp dụng ngay. Phase dựng bằng DB chưa có Bản 1 thì Domain tự
    /// dựng Bản 1 (OQ-T3 F06b). Không ghi lịch sử.
    /// </summary>
    public async Task VersionAsync(Guid phaseId, DateOnly effectiveDate, DateOnly createdOn)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var phase = await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phaseId}.");
        phase.CreateVersion(phase.CaptureContent() with { Goal = $"Bản hiệu lực {effectiveDate:dd/MM}" }, effectiveDate, "Kịch bản F10", createdOn,
            Guid.NewGuid(), TrackingSeeder.Vn(createdOn, 8));
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }
```

`backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs` — đổi khai báo lớp thành

```csharp
public sealed class PhaseChangeApi(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, AccountApi accounts, PhaseApi phases, StudentApi students)
```

  thêm các `using` ở đầu file:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
```

  và thêm vào thân lớp:

```csharp
    /// <summary>@BR-f10-chuyen-phase-019: lịch xem trước của lần tiếp tục gần nhất (null nếu phase không tạm dừng).</summary>
    public ResumePreviewDto? LastResumePreview { get; private set; }

    /// <summary>GET …/resume-preview bằng phiên coach; phase không tạm dừng (409) → null.</summary>
    public async Task<ResumePreviewDto?> ResumePreviewAsync(string phase)
    {
        var response = await ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/resume-preview", students.AdminToken);
        return response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync<ResumePreviewDto>() : null;
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-024: xem trước lịch rồi POST …/resume { scheduleConfirmed, shifts } — shifts = đề xuất lùi vừa
    /// xem khi <paramref name="confirmShifts"/>, ngược lại rỗng. Ghi ctx.LastResponse.
    /// </summary>
    public async Task<HttpResponseMessage> ResumeAsync(string phase, bool scheduleConfirmed, bool confirmShifts = false)
    {
        LastResumePreview = await ResumePreviewAsync(phase);
        await RememberHistoryAsync(phase);
        var shifts = confirmShifts && LastResumePreview is not null
            ? LastResumePreview.Shifts.Select(s => (object)new { phaseId = s.PhaseId, newStart = s.NewStart }).ToList()
            : [];
        return await lifecycle.PostAsync(phase, "resume",
            new Dictionary<string, object?> { ["scheduleConfirmed"] = scheduleConfirmed, ["shifts"] = shifts });
    }

    /// <summary>@BR-f10-chuyen-phase-021: ngày có buổi của phase theo Phase.SessionOn (đọc aggregate qua repository của host, không qua API).</summary>
    public async Task<IReadOnlyList<DateOnly>> SessionDatesAsync(string phase)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var id = phases.IdOf(phase);
        var coachId = await sp.GetRequiredService<AppDbContext>().Phases.Where(p => p.Id == id).Select(p => p.CoachId).SingleAsync();
        var loaded = await sp.GetRequiredService<IPhaseRepository>().GetAsync(id, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phase}.");
        var days = new List<DateOnly>();
        for (var day = loaded.StartDate; day <= loaded.EndDate; day = day.AddDays(1))
        {
            if (loaded.SessionOn(day) is not null)
                days.Add(day);
        }
        return days;
    }
```

`backend/tests/Coaching.Acceptance/Steps/PhaseResumeSteps.cs`:

```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 3 — tiếp tục phase, lịch lùi theo ngày dừng, bản giáo án chờ (BR-f10-chuyen-phase-018…022, BR-025 tiếp tục, BR-029 dòng tiếp tục).
/// Khoảng dừng đã đóng dựng bằng PhaseStateSeeder bắt đầu từ ngày đầu tuần 2 của phase.
/// </summary>
[Binding]
public sealed class PhaseResumeSteps(PhaseApi phases, PhaseLifecycleApi lifecycle, PhaseStateSeeder seeder, PhaseChangeApi change,
    PhaseVersionApi versions, PlanExerciseApi planExercises)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // ---------- Given ----------

    // @BR-f10-chuyen-phase-020 (tiền đề BR-010, 016, 020): một khoảng dừng đã đóng N ngày từ ngày đầu tuần 2
    [Given("^phase " + Q + @" đã từng tạm dừng (\d+) ngày$")]
    public async Task PausedBefore(string phase, int days)
    {
        var detail = await phases.GetAsync(phase);
        await seeder.PastPauseAsync(detail.Id, detail.StartDate.AddDays(7), days);
    }

    [Given("^phase " + Q + @" đã từng tạm dừng (\d+) ngày, ngày kết thúc dự kiến " + Q + "$")]
    public async Task PausedBeforeWithEnd(string phase, int days, string end)
    {
        await PausedBefore(phase, days);
        Assert.Equal(Date(end), (await phases.GetAsync(phase)).EndDate);
    }

    // @BR-f10-chuyen-phase-021 (tiền đề BR-023): một buổi "Full body" thứ Sáu mỗi tuần
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, có buổi tập thứ Sáu$")]
    public async Task RunningWithFriday(string student, string phase, string start, int weeks)
    {
        var draft = await lifecycle.CreateDraftAsync(student, phase, Date(start), weeks, full: false, sessionsPerWeek: 1);
        await lifecycle.SaveSessionsAsync(phase,
            [PhaseSessionApi.NewSession("Full body", 4, exercises: [PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync("Back squat"))])]);
        await seeder.RunningAsync(draft.Id, Date(start));
    }

    // @BR-f10-chuyen-phase-022: bản chờ tạo hôm trước ngày hiệu lực
    [Given("^phase " + Q + " có bản giáo án chờ áp dụng từ " + Q + "$")]
    public Task PendingVersion(string phase, string from) => seeder.VersionAsync(phases.IdOf(phase), Date(from), Date(from).AddDays(-1));

    // @BR-f10-chuyen-phase-022: bản tạo đúng ngày hiệu lực → áp dụng ngay
    [Given("^phase " + Q + " có bản giáo án đã áp dụng từ " + Q + "$")]
    public Task AppliedVersion(string phase, string from) => seeder.VersionAsync(phases.IdOf(phase), Date(from), Date(from));

    // ---------- When ----------

    // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-019
    [When("^coach tiếp tục phase " + Q + " và xác nhận lịch$")]
    public Task Resume(string phase) => change.ResumeAsync(phase, scheduleConfirmed: true);

    [When("^coach tiếp tục phase " + Q + " mà chưa xác nhận lịch$")]
    public Task ResumeUnconfirmed(string phase) => change.ResumeAsync(phase, scheduleConfirmed: false);

    // ---------- Then ----------

    // @BR-f10-chuyen-phase-019: 400 và coach đã nhận lịch đã lùi (xem trước)
    [Then("^coach nhận lịch đã lùi với ngày kết thúc dự kiến " + Q + "$")]
    public async Task GotShiftedSchedule(string end)
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.resume_schedule_unconfirmed");
        Assert.Equal(Date(end), change.LastResumePreview!.NewEndDate);
    }

    // @BR-f10-chuyen-phase-018
    [Then("^phase " + Q + " đang chạy, tiếp tục từ " + Q + "$")]
    public async Task RunningResumedOn(string phase, string on)
    {
        var detail = await phases.GetAsync(phase);
        Assert.Equal("Running", detail.Status);
        Assert.Equal((DateOnly?)Date(on), detail.Pauses!.Last().ResumedOn);
    }

    [Then("^việc tiếp tục bị từ chối vì phase không tạm dừng$")]
    public Task RejectedNotPaused() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.resume_not_paused");

    // @BR-f10-chuyen-phase-025
    [Then("^việc tiếp tục bị từ chối vì học viên đã kết thúc coaching$")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f10-chuyen-phase-020 (dùng lại ở BR-010, 011, 012, NFR-002, NFR-003)
    [Then("^phase " + Q + " có ngày kết thúc dự kiến " + Q + "$")]
    [Then("^phase " + Q + " vẫn có ngày kết thúc dự kiến " + Q + "$")]
    public async Task EndDateIs(string phase, string end) => Assert.Equal(Date(end), (await phases.GetAsync(phase)).EndDate);

    // @BR-f10-chuyen-phase-024 (kịch bản không chồng)
    [Then("^phase " + Q + " đang chạy, ngày kết thúc dự kiến " + Q + "$")]
    public async Task RunningUntil(string phase, string end)
    {
        var detail = await phases.GetAsync(phase);
        Assert.Equal(("Running", Date(end)), (detail.Status, detail.EndDate));
    }

    // @BR-f10-chuyen-phase-021
    [Then("^buổi tập hẹn " + Q + " của phase " + Q + " chuyển sang " + Q + "$")]
    public async Task SessionMoved(string from, string phase, string to)
    {
        var days = await change.SessionDatesAsync(phase);
        Assert.DoesNotContain(Date(from), days);
        Assert.Contains(Date(to), days);
    }

    // @BR-f10-chuyen-phase-021: buổi theo lịch gốc từ ngày tạm dừng trở đi lùi đúng N ngày; buổi trước ngày dừng giữ nguyên
    [Then("^các buổi tập sau đó của phase " + Q + @" lùi (\d+) ngày$")]
    public async Task LaterSessionsMoved(string phase, int days)
    {
        var detail = await phases.GetAsync(phase);
        var pause = Assert.Single(detail.Pauses!);
        Assert.Equal(days, pause.ResumedOn!.Value.DayNumber - pause.PausedOn.DayNumber);
        var weekdays = detail.Sessions.Where(s => s.Weekday is not null).Select(s => s.Weekday!.Value).ToHashSet();
        var original = new List<DateOnly>();
        for (var day = detail.StartDate; day <= detail.StartDate.AddDays(7 * detail.Weeks - 1); day = day.AddDays(1))
        {
            if (weekdays.Contains(PhaseSession.WeekdayOf(day)))
                original.Add(day);
        }
        var expected = original.Select(d => d < pause.PausedOn ? d : d.AddDays(days)).ToList();
        Assert.Equal(expected, await change.SessionDatesAsync(phase));
    }

    // @BR-f10-chuyen-phase-021
    [Then("^tuần " + @"(\d+)" + " của phase " + Q + " gồm 7 ngày tập, kết thúc " + Q + "$")]
    public async Task WeekHasSevenTrainingDays(int number, string phase, string end)
    {
        var week = (await phases.GetAsync(phase)).WeekRanges.Single(w => w.Number == number);
        Assert.Equal((7, Date(end)), (week.End.DayNumber - week.Start.DayNumber + 1 - week.PausedDays, week.End));
    }

    [Then("^tuần " + @"(\d+)" + " của phase " + Q + " bắt đầu " + Q + "$")]
    public async Task WeekStarts(int number, string phase, string start) =>
        Assert.Equal(Date(start), (await phases.GetAsync(phase)).WeekRanges.Single(w => w.Number == number).Start);

    // @BR-f10-chuyen-phase-022
    [Then("^bản giáo án chờ của phase " + Q + " có hiệu lực từ " + Q + "$")]
    public async Task PendingFrom(string phase, string from) =>
        Assert.Equal(Date(from), Assert.Single(await versions.ListAsync(phase), v => v.Status == "pending").EffectiveDate);

    [Then("^bản giáo án đó của phase " + Q + " vẫn có hiệu lực từ " + Q + "$")]
    public async Task AppliedStill(string phase, string from) =>
        Assert.Contains(await versions.ListAsync(phase), v => v.Number == 2 && v.EffectiveDate == Date(from) && v.Status != "pending");

    // @BR-f10-chuyen-phase-029: đúng một dòng mới sau lệnh
    [Then("^lịch sử phase " + Q + @" có thêm đúng một dòng ""Tạm dừng → Đang chạy"", dừng (\d+) ngày, kết thúc mới " + Q + "$")]
    public async Task ResumedRow(string phase, int days, string end)
    {
        var row = Assert.Single((await lifecycle.HistoryAsync(phase)).Skip(change.HistoryBefore));
        Assert.Equal(("phase.resumed", "Paused", "Running", (int?)days, (DateOnly?)Date(end)),
            (row.Action, row.From, row.To, row.PausedDays, row.NewEnd));
    }
}
```

- [ ] **Step 11: Gỡ tag 13 scenario chạy được**

```bash
f=features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
for t in "Tiếp tục phase đang tạm dừng từ hôm nay" "Không tiếp tục được phase đang chạy" "Không tiếp tục được phase đã kết thúc" \
  "Không tiếp tục khi coach chưa xác nhận lịch" "Ngày kết thúc dự kiến lùi theo số ngày dừng" "Nhiều lần tạm dừng cộng dồn số ngày lùi" \
  "Buổi và mốc tuần còn lại lùi theo số ngày dừng" "Tạm dừng giữa tuần 2 thì tuần 2 vẫn đủ 7 ngày tập" \
  "Bản giáo án chờ áp dụng lùi theo số ngày dừng" "Bản giáo án đã áp dụng trước khi dừng không đổi" \
  "Tiếp tục không chồng phase sau thì không cần xác nhận lùi" "Không tiếp tục phase của học viên đã kết thúc coaching" \
  "Tiếp tục ghi một dòng lịch sử"; do untag "$f" "$t"; done
grep -c "@chua-lam-f10" "$f"
```
Expected: `47`.

- [ ] **Step 12: Chạy toàn bộ (từng project một) — PASS**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Plans|FullyQualifiedName~Tracking"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`

Expected: PASS.

- [ ] **Step 13: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/PhaseTimeline.cs backend/src/Coaching.Domain/Plans/PhaseResume.cs backend/src/Coaching.Domain/Plans/Phase.cs \
  backend/src/Coaching.Domain/Plans/PhasePause.cs backend/src/Coaching.Domain/Plans/PhaseVersion.cs backend/src/Coaching.Domain/Plans/PhaseTransition.cs \
  backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs \
  backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs backend/src/Coaching.Application/Plans/Commands/ResumePhase.cs \
  backend/src/Coaching.Application/Plans/Queries/PreviewResume.cs backend/src/Coaching.Application/Plans/PhaseErrors.cs \
  backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/DependencyInjection.cs \
  backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs \
  backend/tests/Coaching.Domain.Tests/Plans/PhaseResumeTests.cs backend/tests/Coaching.Application.Tests/Plans/ResumePhaseHandlerTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseResumeApiTests.cs \
  backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs \
  backend/tests/Coaching.Acceptance/Steps/PhaseResumeSteps.cs features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
git commit -F - <<'MSG'
feat(plans): F10 T3 tiếp tục phase, lịch lùi theo ngày dừng, xem trước lịch

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
MSG
```

---

### Task 4: Đề xuất lùi — `ScheduleShift.Plan`, xác nhận lùi khi tiếp tục, `phase.shifted`, đồng thời

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/ScheduleShift.cs`
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (`ShiftStart`), `PhaseTransition.cs`
- Create: `backend/src/Coaching.Application/Plans/ShiftConfirmation.cs`, `backend/src/Coaching.Application/Plans/PhaseChangeViews.cs`
- Modify: `backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs`, `PhaseErrors.cs`, `Commands/ResumePhase.cs`, `Queries/PreviewResume.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/ScheduleShiftTests.cs`, `backend/tests/Coaching.Application.Tests/Plans/ResumeShiftHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseShiftApiTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseShiftSteps.cs`
- Test (M): `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeRequests.cs`, `backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs`
- Modify: `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` (gỡ 5 tag)

**Interfaces:**
- Consumes: Task 2 `LivePhaseContext.ProgramPhases`, `PhaseAudit.Shifted`, `PhaseChange`; Task 3 `Phase.PlanResume`, `ResumePlan.NewEndDate`, `ShiftItemDto`, `ResumePreviewDto`, `ResumePhaseHandler`, `PreviewResumeHandler`, `PhaseChangeApi.ResumeAsync`, `PhaseChangeRequests.ResumeAsync/PausedSinceAsync`.
- Produces:
  ```csharp
  // Domain
  public sealed record PlannedShift(Guid PhaseId, DateOnly PreviousStart, DateOnly NewStart);
  public static class ScheduleShift { public static IReadOnlyList<PlannedShift> Plan(IReadOnlyList<Phase> programPhases, Guid livePhaseId, DateOnly newEnd); }
  // Phase: public DateOnly ShiftStart(DateOnly newStart)   (trả ngày bắt đầu cũ); PhaseStateCodes.ShiftNotScheduled
  // Application
  public sealed record ConfirmedShiftDto(Guid PhaseId, DateOnly NewStart);
  internal static class ShiftConfirmation { static Error? Verify(IReadOnlyList<PlannedShift>, IReadOnlyList<ConfirmedShiftDto>?, IReadOnlyList<Phase>);
      static void Apply(IAuditLog, IReadOnlyList<PlannedShift>, IReadOnlyList<Phase>); }
  internal static class PhaseChangeViews { static IReadOnlyList<ShiftItemDto> Shifts(IReadOnlyList<PlannedShift>, IReadOnlyList<Phase>); }
  // PhaseErrors.ShiftConfirmationRequired(IReadOnlyList<ShiftItemDto>), ShiftStale(IReadOnlyList<ShiftItemDto>) — 409, extensions "shifts"
  public sealed record ResumePhaseCommand(string? Version, bool? ScheduleConfirmed, string? Reason = null, IReadOnlyList<ConfirmedShiftDto>? Shifts = null);
  // Acceptance: PhaseChangeApi.ConcurrentStatuses, ResumeConcurrentlyAsync(string), static ShiftsAsync(HttpResponseMessage)
  // Integration: PhaseChangeRequests.ShiftsAsync(HttpResponseMessage)
  ```

**Owns:** `@BR-f10-chuyen-phase-013`, `@BR-f10-chuyen-phase-024`, `@BR-f10-chuyen-phase-030`, `@NFR-f10-chuyen-phase-002`, `@NFR-f10-chuyen-phase-003`, `@ADR-f10-chuyen-phase-003`

- [ ] **Step 1: Domain test đề xuất lùi (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/ScheduleShiftTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class ScheduleShiftTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static readonly Phase Phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

    // @BR-f10-chuyen-phase-013 @ADR-f10-chuyen-phase-003: không chồng → không đề xuất gì
    [Fact]
    public void ADR003_No_overlap_needs_no_shift()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 15));

        Assert.Empty(ScheduleShift.Plan([Phase2, phase3], Phase2.Id, D(12, 14)));
    }

    // @BR-f10-chuyen-phase-013: phase 3 hẹn 10/12, phase 2 kéo dài tới 12/12 → phase 3 lùi 3 ngày sang 13/12 (đúng số ngày cần)
    [Fact]
    public void BR013_Shift_only_by_the_overlapping_days()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 10));

        var shift = Assert.Single(ScheduleShift.Plan([Phase2, phase3], Phase2.Id, D(12, 12)));

        Assert.Equal(new PlannedShift(phase3.Id, D(12, 10), D(12, 13)), shift);
    }

    // @BR-f10-chuyen-phase-013: phase 3 (08/12, 4 tuần) lùi sang 15/12 làm chồng phase 4 (05/01) → phase 4 cũng lùi trong cùng đề xuất (12/01)
    [Fact]
    public void BR013_Shifts_chain_through_later_scheduled_phases()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var phase4 = PhaseLifecycleFixtures.Scheduled("Phase 4", new DateOnly(2027, 1, 5));

        var shifts = ScheduleShift.Plan([Phase2, phase4, phase3], Phase2.Id, D(12, 14));

        Assert.Equal(new[]
        {
            new PlannedShift(phase3.Id, D(12, 8), D(12, 15)),
            new PlannedShift(phase4.Id, new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 12)),
        }, shifts);
    }

    // @BR-f10-chuyen-phase-012 (dùng ở Task 5): phase kế tiếp còn Nháp không tính chồng
    [Fact]
    public void BR013_Draft_phases_are_never_shifted()
    {
        var draft = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 8));

        Assert.Empty(ScheduleShift.Plan([Phase2, draft], Phase2.Id, D(12, 14)));
    }

    // @BR-f10-chuyen-phase-013: lùi giữ số tuần; chỉ phase Đã lên lịch, chỉ lùi về sau
    [Fact]
    public void BR013_Shift_start_keeps_the_weeks_and_only_moves_scheduled_phases_later()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var running = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        var previous = phase3.ShiftStart(D(12, 15));

        Assert.Equal((D(12, 8), D(12, 15), 4, D(1, 11).AddYears(1)), (previous, phase3.StartDate, phase3.Weeks, phase3.EndDate));
        Assert.Equal("phase.shift_not_scheduled", Assert.Throws<DomainException>(() => running.ShiftStart(D(12, 15))).Code);
        Assert.Equal("phase.shift_not_scheduled", Assert.Throws<DomainException>(() => phase3.ShiftStart(D(12, 1))).Code);
    }
}
```

- [ ] **Step 2: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~ScheduleShiftTests"`
Expected: FAIL — biên dịch: `ScheduleShift`, `PlannedShift`, `Phase.ShiftStart` chưa có.

- [ ] **Step 3: Domain — `ScheduleShift`, `Phase.ShiftStart`**

`backend/src/Coaching.Domain/Plans/ScheduleShift.cs`:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>@ADR-f10-chuyen-phase-003: một phase Đã lên lịch bị lùi — ngày bắt đầu cũ → mới (số tuần giữ nguyên).</summary>
public sealed record PlannedShift(Guid PhaseId, DateOnly PreviousStart, DateOnly NewStart);

/// <summary>
/// @ADR-f10-chuyen-phase-003 @BR-f10-chuyen-phase-013: đề xuất lùi khi phase sống kéo dài tới <c>newEnd</c> — lần lượt theo ngày bắt đầu, phase Đã lên
/// lịch nào có ngày bắt đầu ≤ ngày kết thúc của phase đứng trước thì lùi tới ngày kế tiếp, giữ số tuần (dây chuyền). Không lưu: lệnh ghi tính lại dưới
/// khoá chương trình (NFR-f10-chuyen-phase-003).
/// </summary>
public static class ScheduleShift
{
    public static IReadOnlyList<PlannedShift> Plan(IReadOnlyList<Phase> programPhases, Guid livePhaseId, DateOnly newEnd)
    {
        ArgumentNullException.ThrowIfNull(programPhases);
        var live = programPhases.Single(p => p.Id == livePhaseId);
        var shifts = new List<PlannedShift>();
        var previousEnd = newEnd;
        // @BR-f10-chuyen-phase-012: phase Nháp không tính chồng; chỉ phase Đã lên lịch phía sau phase sống
        foreach (var phase in programPhases
                     .Where(p => p.Id != livePhaseId && p.Status == PhaseStatus.Scheduled && p.StartDate > live.StartDate)
                     .OrderBy(p => p.StartDate).ThenBy(p => p.Id))
        {
            if (phase.StartDate > previousEnd)
            {
                previousEnd = phase.EndDate;
                continue;
            }
            var newStart = previousEnd.AddDays(1);
            shifts.Add(new PlannedShift(phase.Id, phase.StartDate, newStart));
            previousEnd = PhaseTimeline.Of(newStart, phase.Weeks).EndDate;
        }
        return shifts;
    }
}
```

`backend/src/Coaching.Domain/Plans/PhaseTransition.cs` — sau dòng `ResumeNotPaused` thêm:

```csharp
    public const string ShiftNotScheduled = "phase.shift_not_scheduled"; // @BR-f10-chuyen-phase-013 — phòng thủ (handler chỉ lùi theo ScheduleShift)
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — sau method `Resume` thêm:

```csharp

    /// <summary>
    /// @BR-f10-chuyen-phase-013 @ADR-f10-chuyen-phase-003: lùi ngày bắt đầu của phase Đã lên lịch theo đề xuất coach đã xác nhận — số tuần giữ nguyên;
    /// chỉ lùi về sau. Trả ngày bắt đầu cũ (cho dòng lịch sử phase.shifted).
    /// </summary>
    public DateOnly ShiftStart(DateOnly newStart)
    {
        if (Status != PhaseStatus.Scheduled || newStart <= StartDate)
            throw new DomainException(PhaseStateCodes.ShiftNotScheduled, "Chỉ lùi được ngày bắt đầu của phase đã lên lịch về sau.");
        var previous = StartDate;
        StartDate = newStart;
        return previous;
    }
```

- [ ] **Step 4: Chạy Domain test — PASS**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~ScheduleShiftTests"`
Expected: PASS.

- [ ] **Step 5: Application test xác nhận lùi khi tiếp tục (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/ResumeShiftHandlerTests.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class ResumeShiftHandlerTests
{
    private const string AnyVersion = "AQ==";
    private static readonly DateOnly Jan5 = new(2027, 1, 5);

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Program _program;
    private readonly Phase _phase2;

    public ResumeShiftHandlerTests()
    {
        (_coach, var coachId) = PlanFakes.CurrentCoach();
        var student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        _students.Students.Add(student);
        _program = Program.Create(coachId, student.Id);
        _phase2 = LifecyclePhases.Running(_program, "Phase 2", D(11, 10));
        _phase2.Pause(D(12, 4));
        _phases.Program.Add(_phase2);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private Phase Scheduled(string name, DateOnly start)
    {
        var phase = LifecyclePhases.Scheduled(_program, name, start);
        _phases.Program.Add(phase);
        return phase;
    }

    private Task<Result<PhaseDetailDto>> ResumeAsync(IReadOnlyList<ConfirmedShiftDto>? shifts)
    {
        var clock = new FakeClock(D(12, 9));
        var activation = new PhaseActivation(clock, _unitOfWork, _programs, _students, _phases, _audit);
        return new ResumePhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, clock, activation)
            .HandleAsync(_phase2.Id, new ResumePhaseCommand(AnyVersion, true, null, shifts));
    }

    private static IReadOnlyList<ShiftItemDto> ShiftsOf(Error error) => (IReadOnlyList<ShiftItemDto>)error.Extensions!["shifts"]!;

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @BR-f10-chuyen-phase-024: dừng 5 ngày (04/12 → 09/12) làm chồng phase 3 hẹn 08/12 mà coach chưa xác nhận → 409 shift_confirmation_required kèm đề xuất
    // phase 3 → 13/12; phase 2 vẫn Tạm dừng, phase 3 giữ 08/12, không lưu gì
    [Fact]
    public async Task BR024_Resume_overlapping_a_scheduled_phase_needs_confirmation()
    {
        var phase3 = Scheduled("Phase 3", D(12, 8));

        var result = await ResumeAsync(null);

        Assert.Equal(("phase.shift_confirmation_required", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(new[] { new ShiftItemDto(phase3.Id, "Phase 3", D(12, 8), D(12, 13)) }, ShiftsOf(result.Error));
        Assert.Equal((PhaseStatus.Paused, D(12, 8)), (_phase2.Status, phase3.StartDate));
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-013 @BR-f10-chuyen-phase-024 @BR-f10-chuyen-phase-030 @ADR-f10-chuyen-phase-003 NFR-f10-chuyen-phase-002: xác nhận → phase 2
    // Đang chạy, phase 3 → 13/12, phase 4 dây chuyền 05/01 → 10/01; mọi thay đổi một lần lưu; mỗi phase lùi một dòng phase.shifted (lùi phase xa trước)
    [Fact]
    public async Task BR024_Confirmed_shifts_are_applied_farthest_first_in_one_save()
    {
        var phase3 = Scheduled("Phase 3", D(12, 8));
        var phase4 = Scheduled("Phase 4", Jan5);

        var result = await ResumeAsync([new ConfirmedShiftDto(phase3.Id, D(12, 13)), new ConfirmedShiftDto(phase4.Id, new DateOnly(2027, 1, 10))]);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((PhaseStatus.Running, D(12, 13), 4, new DateOnly(2027, 1, 10)),
            (_phase2.Status, phase3.StartDate, phase3.Weeks, phase4.StartDate));
        Assert.Equal(1, _unitOfWork.SaveCount);
        var shifted = _audit.Entries.Where(e => e.Action == "phase.shifted").ToList();
        Assert.Equal(new[] { phase4.Id.ToString(), phase3.Id.ToString() }, shifted.Select(e => e.EntityId));
        var details = PhaseAudit.ParseDetails(shifted[1].Details)!;
        Assert.Equal(((DateOnly?)D(12, 8), (DateOnly?)D(12, 13)), (details.PreviousStart, details.NewStart));
        Assert.Single(_audit.Entries, e => e.Action == "phase.resumed");
    }

    // NFR-f10-chuyen-phase-003: xác nhận một đề xuất khác đề xuất tính lại → 409 shift_stale kèm đề xuất mới; không lưu gì
    [Fact]
    public async Task NFR003_Stale_confirmation_is_rejected_with_the_new_proposal()
    {
        var phase3 = Scheduled("Phase 3", D(12, 8));

        var result = await ResumeAsync([new ConfirmedShiftDto(phase3.Id, D(12, 15))]);

        Assert.Equal(("phase.shift_stale", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(D(12, 13), Assert.Single(ShiftsOf(result.Error)).NewStart);
        Assert.Equal(PhaseStatus.Paused, _phase2.Status);
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-024: không chồng (phase 3 hẹn 20/12) → tiếp tục ngay, không cần xác nhận, không dòng phase.shifted
    [Fact]
    public async Task BR024_Resume_without_overlap_needs_no_confirmation()
    {
        var phase3 = Scheduled("Phase 3", D(12, 20));

        var result = await ResumeAsync([]);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(D(12, 20), phase3.StartDate);
        Assert.DoesNotContain(_audit.Entries, e => e.Action == "phase.shifted");
    }
}
```

- [ ] **Step 6: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~ResumeShiftHandlerTests"`
Expected: FAIL — biên dịch: `ConfirmedShiftDto`, tham số `Shifts` của `ResumePhaseCommand` chưa có.

- [ ] **Step 7: Application — xác nhận lùi, lùi từ xa về gần, xem trước có đề xuất**

`backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs` — thêm:

```csharp

/// <summary>@ADR-f10-chuyen-phase-003: một dòng của đề xuất lùi coach đã xem và xác nhận (gửi lại trong lệnh gia hạn / tiếp tục).</summary>
public sealed record ConfirmedShiftDto(Guid PhaseId, DateOnly NewStart);
```

`backend/src/Coaching.Application/Plans/PhaseChangeViews.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>@ADR-f10-chuyen-phase-003: Domain → DTO của đề xuất lùi (kèm tên phase để coach đọc).</summary>
internal static class PhaseChangeViews
{
    public static IReadOnlyList<ShiftItemDto> Shifts(IReadOnlyList<PlannedShift> shifts, IReadOnlyList<Phase> programPhases) =>
        shifts.Select(s => new ShiftItemDto(s.PhaseId, programPhases.Single(p => p.Id == s.PhaseId).Name, s.PreviousStart, s.NewStart)).ToList();
}
```

`backend/src/Coaching.Application/Plans/ShiftConfirmation.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f10-chuyen-phase-003 NFR-f10-chuyen-phase-003: đề xuất lùi tính lại dưới khoá chương trình rồi so với danh sách coach đã xác nhận — khớp mới
/// được ghi; chưa xác nhận → phase.shift_confirmation_required, đã đổi → phase.shift_stale (cả hai kèm đề xuất mới trong extension "shifts").
/// </summary>
internal static class ShiftConfirmation
{
    public static Error? Verify(IReadOnlyList<PlannedShift> planned, IReadOnlyList<ConfirmedShiftDto>? confirmed, IReadOnlyList<Phase> programPhases)
    {
        ArgumentNullException.ThrowIfNull(planned);
        var sent = (confirmed ?? []).Where(s => s is not null).Select(s => (s.PhaseId, s.NewStart)).ToHashSet();
        var expected = planned.Select(s => (s.PhaseId, s.NewStart)).ToHashSet();
        if (sent.SetEquals(expected))
            return null;
        var proposal = PhaseChangeViews.Shifts(planned, programPhases);
        // @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-024: chưa xác nhận → không thực hiện, trả đề xuất; NFR-f10-chuyen-phase-003: đề xuất đã cũ
        return sent.Count == 0 ? PhaseErrors.ShiftConfirmationRequired(proposal) : PhaseErrors.ShiftStale(proposal);
    }

    /// <summary>
    /// @ADR-f10-chuyen-phase-003 NFR-f10-chuyen-phase-002: lùi từ phase xa nhất về gần để không chồng ở bước trung gian; cùng unit of work với lệnh gọi.
    /// @BR-f10-chuyen-phase-030: mỗi phase bị lùi một dòng phase.shifted (ngày bắt đầu cũ → mới, người xác nhận = coach, thời điểm = IClock).
    /// </summary>
    public static void Apply(IAuditLog audit, IReadOnlyList<PlannedShift> shifts, IReadOnlyList<Phase> programPhases)
    {
        ArgumentNullException.ThrowIfNull(shifts);
        foreach (var shift in shifts.OrderByDescending(s => s.PreviousStart))
        {
            var phase = programPhases.Single(p => p.Id == shift.PhaseId);
            var previous = phase.ShiftStart(shift.NewStart);
            PhaseAudit.RecordChange(audit, PhaseAudit.Shifted, phase.Id,
                new PhaseChange(StartDate: shift.NewStart, PreviousStart: previous, NewStart: shift.NewStart));
        }
    }
}
```

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — sau `ResumeScheduleUnconfirmed` thêm:

```csharp

    // @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-024 @ADR-f10-chuyen-phase-003: thao tác chồng phase Đã lên lịch — chỉ thực hiện khi coach xác nhận
    public static Error ShiftConfirmationRequired(IReadOnlyList<ShiftItemDto> shifts) =>
        new("phase.shift_confirmation_required",
            "Thao tác làm chồng ngày phase đã lên lịch. Xem và xác nhận đề xuất lùi các phase đó.", ErrorKind.Conflict,
            new Dictionary<string, object?> { ["shifts"] = shifts });

    // NFR-f10-chuyen-phase-003: các phase Đã lên lịch đã đổi so với đề xuất coach thấy
    public static Error ShiftStale(IReadOnlyList<ShiftItemDto> shifts) =>
        new("phase.shift_stale", "Lịch các phase đã lên lịch vừa thay đổi. Xem đề xuất lùi mới rồi xác nhận lại.", ErrorKind.Conflict,
            new Dictionary<string, object?> { ["shifts"] = shifts });
```

`backend/src/Coaching.Application/Plans/Commands/ResumePhase.cs`:
- Thay `public sealed record ResumePhaseCommand(string? Version, bool? ScheduleConfirmed, string? Reason = null);` bằng

```csharp
public sealed record ResumePhaseCommand(string? Version, bool? ScheduleConfirmed, string? Reason = null,
    IReadOnlyList<ConfirmedShiftDto>? Shifts = null); // @BR-f10-chuyen-phase-024: đề xuất lùi coach đã xác nhận (rỗng = chưa / không cần)
```

- Thay khối

```csharp
                var (phase, student, _) = loaded.Value;
                if (LivePhaseLoader.RejectEndedCoaching(student) is { } ended)
                    return ended;
                // @BR-f10-chuyen-phase-018: ngày tiếp tục = hôm nay theo giờ Việt Nam (IClock)
                var today = clock.Today;
                var resumed = PhaseLifecycle.Attempt(() => phase.Resume(today));
                if (!resumed.IsSuccess)
                    return resumed.Error!;
```

bằng

```csharp
                var (phase, student, programPhases) = loaded.Value;
                if (LivePhaseLoader.RejectEndedCoaching(student) is { } ended)
                    return ended;
                // @BR-f10-chuyen-phase-018: ngày tiếp tục = hôm nay theo giờ Việt Nam (IClock)
                var today = clock.Today;
                // @BR-f10-chuyen-phase-024 NFR-f10-chuyen-phase-003 @ADR-f10-chuyen-phase-003: đề xuất lùi tính lại dưới khoá từ ngày kết thúc mới
                var plan = PhaseLifecycle.Attempt(() => phase.PlanResume(today));
                if (!plan.IsSuccess)
                    return plan.Error!;
                var shifts = ScheduleShift.Plan(programPhases, phase.Id, plan.Value.NewEndDate);
                if (ShiftConfirmation.Verify(shifts, command.Shifts, programPhases) is { } unconfirmed)
                    return unconfirmed;
                var resumed = PhaseLifecycle.Attempt(() => phase.Resume(today));
                if (!resumed.IsSuccess)
                    return resumed.Error!;
                // @BR-f10-chuyen-phase-013 @BR-f10-chuyen-phase-030: lùi các phase đã xác nhận (xa → gần), mỗi phase một dòng lịch sử
                ShiftConfirmation.Apply(audit, shifts, programPhases);
```

`backend/src/Coaching.Application/Plans/Queries/PreviewResume.cs` — thay

```csharp
        return new ResumePreviewDto(plan.Value.ResumeOn, plan.Value.PausedDays, plan.Value.NewEndDate,
            plan.Value.Sessions.Select(s => new ResumeSessionDto(s.Date, s.Name)).ToList(), []);
```

bằng

```csharp
        // @BR-f10-chuyen-phase-024 @ADR-f10-chuyen-phase-003: đề xuất lùi các phase Đã lên lịch bị chồng (không lưu — lệnh ghi tính lại dưới khoá)
        var programPhases = await phases.ListByStudentAsync(phase.StudentId, coach.Id, ct);
        var shifts = PhaseChangeViews.Shifts(ScheduleShift.Plan(programPhases, phase.Id, plan.Value.NewEndDate), programPhases);
        return new ResumePreviewDto(plan.Value.ResumeOn, plan.Value.PausedDays, plan.Value.NewEndDate,
            plan.Value.Sessions.Select(s => new ResumeSessionDto(s.Date, s.Name)).ToList(), shifts);
```

- [ ] **Step 8: Chạy Application test — PASS (kể cả `ResumePhaseHandlerTests` của Task 3)**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~ResumeShiftHandlerTests|FullyQualifiedName~ResumePhaseHandlerTests"`
Expected: PASS.

- [ ] **Step 9: Integration — lùi dây chuyền khi tiếp tục, đề xuất cũ, hai lần tiếp tục đồng thời**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeRequests.cs` — thêm `using System.Text.Json;` và method:

```csharp
    /// <summary>@ADR-f10-chuyen-phase-003: extension "shifts" của ProblemDetails phase.shift_confirmation_required / phase.shift_stale.</summary>
    public static async Task<List<ShiftItemDto>> ShiftsAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("shifts", out var shifts)
            ? shifts.Deserialize<List<ShiftItemDto>>(JsonSerializerOptions.Web)!
            : [];
    }
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseShiftApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseShiftApiTests(ApiFactory factory)
{
    /// <summary>Phase 2 Đang chạy từ 10 ngày trước (4 tuần, kết thúc E), phase 3 Đã lên lịch E+1, phase 4 Đã lên lịch E+29; phase 2 Tạm dừng từ 5 ngày trước.</summary>
    private async Task<(HttpClient Admin, Guid StudentId, PhaseDetailDto Paused, Guid Phase3, Guid Phase4, DateOnly End)> ArrangeAsync()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (studentId, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-10));
        var end = running.EndDate;
        var phase3 = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, end.AddDays(1), 4, "Phase 3");
        var phase4 = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, end.AddDays(29), 4, "Phase 4");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        await PhaseRequests.SetStatusAsync(factory, phase4.Id, "Scheduled");
        await PhaseChangeRequests.PausedSinceAsync(factory, running.Id, today.AddDays(-5));
        return (admin, studentId, await PhaseRequests.GetAsync(admin, running.Id), phase3.Id, phase4.Id, end);
    }

    // @BR-f10-chuyen-phase-013 @BR-f10-chuyen-phase-024 @BR-f10-chuyen-phase-030 @ADR-f10-chuyen-phase-003 NFR-f10-chuyen-phase-002: dừng 5 ngày → chưa xác
    // nhận: 409 kèm đề xuất (phase 3 E+6, phase 4 dây chuyền E+34), không đổi gì; xem trước trả cùng đề xuất; xác nhận → cả hai phase lùi cùng lần lưu,
    // mỗi phase một dòng "Lùi ngày bắt đầu"
    [Fact]
    public async Task BR024_Resume_shifts_chained_scheduled_phases_only_after_confirmation()
    {
        var (admin, studentId, paused, phase3, phase4, end) = await ArrangeAsync();

        var unconfirmed = await PhaseChangeRequests.ResumeAsync(admin, paused);

        await PhaseRequests.AssertProblemAsync(unconfirmed, HttpStatusCode.Conflict, "phase.shift_confirmation_required");
        var proposal = await PhaseChangeRequests.ShiftsAsync(unconfirmed);
        Assert.Equal(new[] { (phase3, end.AddDays(6)), (phase4, end.AddDays(34)) }, proposal.Select(s => (s.PhaseId, s.NewStart)));
        Assert.Equal("Paused", (await PhaseRequests.GetAsync(admin, paused.Id)).Status);
        var preview = (await admin.GetFromJsonAsync<ResumePreviewDto>(PhaseChangeRequests.Url(paused.Id, "resume-preview")))!;
        Assert.Equal(proposal.Select(s => (s.PhaseId, s.NewStart)), preview.Shifts.Select(s => (s.PhaseId, s.NewStart)));

        var confirmed = await PhaseChangeRequests.ResumeAsync(admin, paused,
            shifts: preview.Shifts.Select(s => (object)new { phaseId = s.PhaseId, newStart = s.NewStart }).ToArray());

        Assert.True(confirmed.StatusCode == HttpStatusCode.OK, await confirmed.Content.ReadAsStringAsync());
        var list = await PhaseRequests.ListAsync(admin, studentId);
        Assert.Equal((end.AddDays(6), end.AddDays(34)), (list.Single(p => p.Id == phase3).StartDate, list.Single(p => p.Id == phase4).StartDate));
        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, phase3), r => r.Action == "phase.shifted");
        Assert.Equal(((DateOnly?)end.AddDays(1), (DateOnly?)end.AddDays(6), "Lùi ngày bắt đầu"), (row.PreviousStart, row.NewStart, row.Label));
    }

    // NFR-f10-chuyen-phase-003: xác nhận một đề xuất khác đề xuất tính lại → 409 phase.shift_stale; phase 2 vẫn Tạm dừng, phase 3 giữ ngày
    [Fact]
    public async Task NFR003_Stale_proposal_is_rejected()
    {
        var (admin, studentId, paused, phase3, _, end) = await ArrangeAsync();

        var response = await PhaseChangeRequests.ResumeAsync(admin, paused,
            shifts: [new { phaseId = phase3, newStart = end.AddDays(20) }]);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.shift_stale");
        Assert.Equal("Paused", (await PhaseRequests.GetAsync(admin, paused.Id)).Status);
        Assert.Equal(end.AddDays(1), (await PhaseRequests.ListAsync(admin, studentId)).Single(p => p.Id == phase3).StartDate);
    }

    // NFR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-018: hai lần tiếp tục song song (cùng version) → đúng một 200, lần kia 409; khoảng dừng đóng một
    // lần, một dòng phase.resumed
    [Fact]
    public async Task NFR002_Parallel_resumes_succeed_once()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-10));
        var paused = await PhaseChangeRequests.PauseOkAsync(admin, running);

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => PhaseChangeRequests.ResumeAsync(admin, paused)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        var phase = await PhaseRequests.GetAsync(admin, running.Id);
        Assert.Equal(("Running", running.EndDate), (phase.Status, phase.EndDate));
        Assert.Single(phase.Pauses!);
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityId] = {running.Id.ToString()} AND [Action] = 'phase.resumed'"));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseShiftApiTests"`
Expected: PASS.

- [ ] **Step 10: Acceptance — `PhaseChangeApi` (đồng thời, đọc đề xuất) + `PhaseShiftSteps`**

`backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs` — thêm `using System.Net.Http.Headers;`, `using System.Text.Json;` và vào thân lớp:

```csharp
    /// <summary>NFR-f10-chuyen-phase-002: mã HTTP của các lệnh song song gần nhất.</summary>
    public IReadOnlyList<HttpStatusCode> ConcurrentStatuses { get; private set; } = [];

    /// <summary>NFR-f10-chuyen-phase-002: hai lệnh tiếp tục song song cùng version (đã xác nhận lịch, không lùi phase nào).</summary>
    public async Task ResumeConcurrentlyAsync(string phase)
    {
        var current = await phases.GetAsync(phase);
        ConcurrentStatuses = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/resume")
            {
                Content = JsonContent.Create(new { version = current.Version, scheduleConfirmed = true, shifts = Array.Empty<object>() }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
            using var response = await ctx.Client().SendAsync(request);
            return response.StatusCode;
        }));
    }

    /// <summary>@ADR-f10-chuyen-phase-003: extension "shifts" của ProblemDetails (đề xuất lùi).</summary>
    public static async Task<IReadOnlyList<ShiftItemDto>> ShiftsAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("shifts", out var shifts)
            ? shifts.Deserialize<List<ShiftItemDto>>(JsonSerializerOptions.Web)!
            : [];
    }
```

`backend/tests/Coaching.Acceptance/Steps/PhaseShiftSteps.cs`:

```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 4 — đề xuất lùi khi tiếp tục, lịch sử phase bị lùi, hai lần tiếp tục đồng thời (BR-f10-chuyen-phase-013, 024, 030, NFR-002). Bước
/// "coach nhận đề xuất lùi …" và "phase … đã lên lịch bắt đầu …, N tuần" Task 5 dùng lại cho gia hạn.
/// </summary>
[Binding]
public sealed class PhaseShiftSteps(AcceptanceContext ctx, PhaseApi phases, PhaseLifecycleApi lifecycle, PhaseChangeApi change)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // @BR-f10-chuyen-phase-013 @BR-f10-chuyen-phase-024: xem trước rồi gửi lại đúng đề xuất vừa xem
    [When("^coach tiếp tục phase " + Q + ", xác nhận lịch và xác nhận đề xuất lùi$")]
    public Task ResumeConfirmingShifts(string phase) => change.ResumeAsync(phase, scheduleConfirmed: true, confirmShifts: true);

    // @BR-f10-chuyen-phase-024
    [When("^coach tiếp tục phase " + Q + " và xác nhận lịch mà không xác nhận đề xuất lùi$")]
    public Task ResumeWithoutShifts(string phase) => change.ResumeAsync(phase, scheduleConfirmed: true);

    // NFR-f10-chuyen-phase-002
    [When("^hai coach cùng lúc tiếp tục phase " + Q + " và xác nhận lịch$")]
    public Task ResumeTwice(string phase) => change.ResumeConcurrentlyAsync(phase);

    // @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-024: 409 kèm đề xuất lùi
    [Then("^coach nhận đề xuất lùi phase " + Q + " sang " + Q + "$")]
    public async Task GotProposal(string phase, string newStart)
    {
        await phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.shift_confirmation_required");
        Assert.Contains(await PhaseChangeApi.ShiftsAsync(ctx.LastResponse!), s => s.Name == phase && s.NewStart == Date(newStart));
    }

    // @BR-f10-chuyen-phase-013: số tuần giữ nguyên
    [Then("^phase " + Q + " đã lên lịch bắt đầu " + Q + @", (\d+) tuần$")]
    public async Task ScheduledWithWeeks(string phase, string start, int weeks)
    {
        var detail = await phases.GetAsync(phase);
        Assert.Equal(("Scheduled", Date(start), weeks), (detail.Status, detail.StartDate, detail.Weeks));
    }

    // @BR-f10-chuyen-phase-030
    [Then("^lịch sử phase " + Q + " có thêm đúng một dòng lùi ngày bắt đầu " + Q + " → " + Q + ", người xác nhận " + Q + "$")]
    public async Task ShiftedRow(string phase, string from, string to, string actor)
    {
        var row = Assert.Single(await lifecycle.HistoryAsync(phase), r => r.Action == "phase.shifted");
        Assert.Equal(((DateOnly?)Date(from), (DateOnly?)Date(to), actor), (row.PreviousStart, row.NewStart, row.ActorName));
    }

    // NFR-f10-chuyen-phase-002
    [Then("^đúng một lần tiếp tục thành công$")]
    public void ExactlyOneResumed()
    {
        Assert.Single(change.ConcurrentStatuses, s => s == HttpStatusCode.OK);
        Assert.All(change.ConcurrentStatuses.Where(s => s != HttpStatusCode.OK), s => Assert.Equal(HttpStatusCode.Conflict, s));
    }
}
```

- [ ] **Step 11: Gỡ tag 5 scenario**

```bash
f=features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
for t in "Phase kế tiếp chỉ lùi đúng số ngày bị chồng" "Coach xác nhận đề xuất lùi khi tiếp tục" \
  "Coach không xác nhận đề xuất lùi thì phase vẫn tạm dừng" "Phase bị lùi khi tiếp tục có dòng lịch sử" \
  "Hai lần tiếp tục đồng thời chỉ một lần thành công"; do untag "$f" "$t"; done
grep -c "@chua-lam-f10" "$f"
```
Expected: `42`.

- [ ] **Step 12: Chạy toàn bộ (từng project một) — PASS**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Plans"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`

Expected: PASS.

- [ ] **Step 13: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/ScheduleShift.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Plans/PhaseTransition.cs \
  backend/src/Coaching.Application/Plans/ShiftConfirmation.cs backend/src/Coaching.Application/Plans/PhaseChangeViews.cs \
  backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs backend/src/Coaching.Application/Plans/PhaseErrors.cs \
  backend/src/Coaching.Application/Plans/Commands/ResumePhase.cs backend/src/Coaching.Application/Plans/Queries/PreviewResume.cs \
  backend/tests/Coaching.Domain.Tests/Plans/ScheduleShiftTests.cs backend/tests/Coaching.Application.Tests/Plans/ResumeShiftHandlerTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseShiftApiTests.cs \
  backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs backend/tests/Coaching.Acceptance/Steps/PhaseShiftSteps.cs \
  features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
git commit -F - <<'MSG'
feat(plans): F10 T4 đề xuất lùi phase đã lên lịch khi tiếp tục, xác nhận và lịch sử

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
MSG
```

---

### Task 5: Gia hạn phase + `GET …/extend-preview` (dùng lại `ScheduleShift`)

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/PhaseExtension.cs`
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (`ExtendedEnd`, `Extend`), `PhaseTransition.cs`
- Create: `backend/src/Coaching.Application/Plans/Commands/ExtendPhase.cs`, `backend/src/Coaching.Application/Plans/Queries/PreviewExtend.cs`
- Modify: `backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs`, `PhaseErrors.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/PhaseExtendTests.cs`, `backend/tests/Coaching.Application.Tests/Plans/ExtendPhaseHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseExtendApiTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseExtendSteps.cs`
- Test (M): `backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs`
- Modify: `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` (gỡ 21 tag)

**Interfaces:**
- Consumes: Task 2 `LivePhaseLoader`, `PhaseChangeReason`, `PhaseAudit.Extended/RecordChange`; Task 3 `PhaseTimeline.Of(…, pauses)`, `Phase.PausePeriods`; Task 4 `ScheduleShift.Plan`, `ShiftConfirmation.Verify/Apply`, `PhaseChangeViews.Shifts`, `ConfirmedShiftDto`, `ShiftItemDto`, `PhaseChangeApi.ConcurrentStatuses/ShiftsAsync`, `PhaseChangeRequests.ShiftsAsync`.
- Produces:
  ```csharp
  public sealed record PhaseExtension(int WeeksAdded, DateOnly PreviousEnd, DateOnly NewEnd);
  // Phase: public DateOnly ExtendedEnd(int weeks, DateOnly today); public PhaseExtension Extend(int weeks, DateOnly today)
  // PhaseStateCodes.ExtendNotRunning (409), ExtendWeeksInvalid, ExtendOverMax, ExtendEndPast (400)
  public sealed record ShiftPreviewDto(DateOnly NewEndDate, IReadOnlyList<ShiftItemDto> Shifts);
  public sealed record ExtendPhaseCommand(string? Version, int? Weeks, string? Reason = null, IReadOnlyList<ConfirmedShiftDto>? Shifts = null);
  public sealed class ExtendPhaseHandler { Task<Result<PhaseDetailDto>> HandleAsync(Guid id, ExtendPhaseCommand command, CancellationToken ct = default); }
  public sealed class PreviewExtendHandler { Task<Result<ShiftPreviewDto>> HandleAsync(Guid id, int? weeks, CancellationToken ct = default); }
  // PhaseErrors.ExtendNotRunning (409), ExtendWeeksInvalid (400)
  // API: GET /api/admin/phases/{id}/extend-preview?weeks=; POST /api/admin/phases/{id}/extend
  // Acceptance: PhaseChangeApi.LastExtendPreview, ExtendPreviewAsync, ExtendAsync, ConfirmLastExtendPreviewAsync, ExtendAndPublishConcurrentlyAsync
  ```

**Owns:** `@BR-f10-chuyen-phase-008`, `@BR-f10-chuyen-phase-009`, `@BR-f10-chuyen-phase-010`, `@BR-f10-chuyen-phase-011`, `@BR-f10-chuyen-phase-012`

- [ ] **Step 1: Domain test gia hạn (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseExtendTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseExtendTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-009 @BR-f10-chuyen-phase-010: phase 4 tuần Đang chạy gia hạn 1 tuần → 5 tuần, kết thúc 07/12 → 14/12
    [Fact]
    public void BR010_Extending_adds_whole_weeks_to_the_planned_end()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        var extension = phase2.Extend(1, D(12, 4));

        Assert.Equal(new PhaseExtension(1, D(12, 7), D(12, 14)), extension);
        Assert.Equal((5, D(12, 14)), (phase2.Weeks, phase2.EndDate));
    }

    // @BR-f10-chuyen-phase-010: phase đã tạm dừng 5 ngày (kết thúc 12/12) gia hạn 1 tuần → 19/12
    [Fact]
    public void BR010_Extending_counts_from_the_end_moved_by_pauses()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase2.Pause(D(11, 17));
        phase2.Resume(D(11, 22));

        Assert.Equal(D(12, 19), phase2.Extend(1, D(12, 4)).NewEnd);
    }

    // @BR-f10-chuyen-phase-008: Tạm dừng / Nháp / Đã lên lịch → phase.extend_not_running, số tuần giữ nguyên
    [Fact]
    public void BR008_Only_running_phases_can_be_extended()
    {
        var paused = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        paused.Pause(D(12, 1));
        var draft = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 8));
        var scheduled = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        Assert.Equal("phase.extend_not_running", ErrorOf(() => paused.Extend(1, D(12, 4))));
        Assert.Equal("phase.extend_not_running", ErrorOf(() => draft.Extend(1, D(12, 4))));
        Assert.Equal("phase.extend_not_running", ErrorOf(() => scheduled.Extend(1, D(12, 4))));
        Assert.Equal((4, 4, 4), (paused.Weeks, draft.Weeks, scheduled.Weeks));
    }

    // @BR-f10-chuyen-phase-009: 50 + 2 = 52 được; 51 + 2 = 53 → phase.extend_over_max; 0 hoặc âm → phase.extend_weeks_invalid
    [Fact]
    public void BR009_Extension_is_1_to_52_weeks_and_at_most_52_in_total()
    {
        var fifty = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10), 50);
        var fiftyOne = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10), 51);
        var four = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        fifty.Extend(2, D(12, 4));

        Assert.Equal(52, fifty.Weeks);
        Assert.Equal("phase.extend_over_max", ErrorOf(() => fiftyOne.Extend(2, D(12, 4))));
        Assert.Equal("phase.extend_weeks_invalid", ErrorOf(() => four.Extend(0, D(12, 4))));
        Assert.Equal("phase.extend_weeks_invalid", ErrorOf(() => four.Extend(-1, D(12, 4))));
        Assert.Equal((51, 4), (fiftyOne.Weeks, four.Weeks));
    }

    // @BR-f10-chuyen-phase-011: kết thúc 07/12; hôm nay 10/12 gia hạn 1 tuần → 14/12 được; hôm nay 20/12 → 14/12 trước hôm nay → phase.extend_end_past
    [Fact]
    public void BR011_New_end_must_not_be_before_today()
    {
        var overdue = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var tooLate = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        Assert.Equal(D(12, 14), overdue.Extend(1, D(12, 10)).NewEnd);
        Assert.Equal("phase.extend_end_past", ErrorOf(() => tooLate.Extend(1, D(12, 20))));
        Assert.Equal((4, D(12, 7)), (tooLate.Weeks, tooLate.EndDate));
    }
}
```

- [ ] **Step 2: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseExtendTests"`
Expected: FAIL — biên dịch: `Phase.Extend`, `PhaseExtension` chưa có.

- [ ] **Step 3: Domain — gia hạn**

`backend/src/Coaching.Domain/Plans/PhaseExtension.cs`:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>@BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-029: kết quả gia hạn — số tuần thêm, ngày kết thúc dự kiến trước / sau.</summary>
public sealed record PhaseExtension(int WeeksAdded, DateOnly PreviousEnd, DateOnly NewEnd);
```

`backend/src/Coaching.Domain/Plans/PhaseTransition.cs` — sau dòng `ShiftNotScheduled` thêm:

```csharp
    public const string ExtendNotRunning = "phase.extend_not_running"; // @BR-f10-chuyen-phase-008 — 409
    public const string ExtendWeeksInvalid = "phase.extend_weeks_invalid"; // @BR-f10-chuyen-phase-009
    public const string ExtendOverMax = "phase.extend_over_max"; // @BR-f10-chuyen-phase-009
    public const string ExtendEndPast = "phase.extend_end_past"; // @BR-f10-chuyen-phase-011
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — sau method `ShiftStart` thêm:

```csharp

    /// <summary>
    /// @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-009 @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-011: ngày kết thúc dự kiến nếu gia hạn
    /// <paramref name="weeks"/> tuần hôm nay — kiểm mọi điều kiện, không đổi gì (xem trước và tính đề xuất lùi trước khi gia hạn).
    /// </summary>
    public DateOnly ExtendedEnd(int weeks, DateOnly today)
    {
        if (Status != PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.ExtendNotRunning, "Chỉ gia hạn được phase đang chạy.");
        if (weeks is < MinWeeks or > MaxWeeks)
            throw new DomainException(PhaseStateCodes.ExtendWeeksInvalid, $"Số tuần gia hạn phải từ {MinWeeks} đến {MaxWeeks}.");
        if (Weeks + weeks > MaxWeeks)
            throw new DomainException(PhaseStateCodes.ExtendOverMax,
                $"Phase tối đa {MaxWeeks} tuần. Phase đang có {Weeks} tuần nên chỉ gia hạn thêm được tối đa {MaxWeeks - Weeks} tuần.");
        // @BR-f10-chuyen-phase-010 @ADR-f10-chuyen-phase-002: lùi đúng N × 7 ngày so với ngày kết thúc dự kiến hiện tại (đã gồm ngày dừng)
        var newEnd = PhaseTimeline.Of(StartDate, Weeks + weeks, PausePeriods).EndDate;
        if (newEnd < today)
            throw new DomainException(PhaseStateCodes.ExtendEndPast,
                $"Ngày kết thúc mới {newEnd.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} trước hôm nay. Gia hạn thêm tuần hoặc kết thúc phase.");
        return newEnd;
    }

    /// <summary>@BR-f10-chuyen-phase-008 … 011: gia hạn phase Đang chạy thêm <paramref name="weeks"/> tuần. Đề xuất lùi phase sau (BR-012) do handler kiểm trước.</summary>
    public PhaseExtension Extend(int weeks, DateOnly today)
    {
        var newEnd = ExtendedEnd(weeks, today);
        var previousEnd = EndDate;
        Weeks += weeks;
        return new PhaseExtension(weeks, previousEnd, newEnd);
    }
```

- [ ] **Step 4: Chạy Domain test — PASS**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseExtendTests"`
Expected: PASS.

- [ ] **Step 5: Application test gia hạn (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/ExtendPhaseHandlerTests.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class ExtendPhaseHandlerTests
{
    private const string AnyVersion = "AQ==";

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Student _student;
    private readonly Program _program;
    private readonly Phase _phase2;

    public ExtendPhaseHandlerTests()
    {
        (_coach, var coachId) = PlanFakes.CurrentCoach();
        _student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        _students.Students.Add(_student);
        _program = Program.Create(coachId, _student.Id);
        _phase2 = LifecyclePhases.Running(_program, "Phase 2", D(11, 10));
        _phases.Program.Add(_phase2);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private Phase Add(Phase phase)
    {
        _phases.Program.Add(phase);
        return phase;
    }

    private Task<Result<PhaseDetailDto>> ExtendAsync(int? weeks, DateOnly today, IReadOnlyList<ConfirmedShiftDto>? shifts = null,
        string? reason = null)
    {
        var clock = new FakeClock(today);
        var activation = new PhaseActivation(clock, _unitOfWork, _programs, _students, _phases, _audit);
        return new ExtendPhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, clock, activation)
            .HandleAsync(_phase2.Id, new ExtendPhaseCommand(AnyVersion, weeks, reason, shifts));
    }

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-029: gia hạn 1 tuần kèm lý do → 5 tuần, kết thúc 14/12; một dòng
    // phase.extended (1 tuần, 07/12 → 14/12, lý do)
    [Fact]
    public async Task BR008_Extending_a_running_phase()
    {
        var result = await ExtendAsync(1, D(12, 4), reason: "Chấn thương nhẹ");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((5, D(12, 14)), (result.Value.Weeks, result.Value.EndDate));
        var entry = Assert.Single(_audit.Entries);
        var details = PhaseAudit.ParseDetails(entry.Details)!;
        Assert.Equal(("phase.extended", (int?)1, (DateOnly?)D(12, 7), (DateOnly?)D(12, 14), "Chấn thương nhẹ"),
            (entry.Action, details.WeeksAdded, details.PreviousEnd, details.NewEnd, details.Reason));
        Assert.Equal((1, 1), (_unitOfWork.SaveCount, _phases.LockCalls));
    }

    // @BR-f10-chuyen-phase-012: chồng phase 3 Đã lên lịch 08/12 mà chưa xác nhận → 409 kèm đề xuất 15/12; phase 2 giữ 4 tuần, không lịch sử
    [Fact]
    public async Task BR012_Extension_overlapping_a_scheduled_phase_needs_confirmation()
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));

        var result = await ExtendAsync(1, D(12, 4));

        Assert.Equal(("phase.shift_confirmation_required", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        var proposal = (IReadOnlyList<ShiftItemDto>)result.Error.Extensions!["shifts"]!;
        Assert.Equal(new[] { new ShiftItemDto(phase3.Id, "Phase 3", D(12, 8), D(12, 15)) }, proposal);
        Assert.Equal((4, D(12, 8)), (_phase2.Weeks, phase3.StartDate));
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-013 @BR-f10-chuyen-phase-030: xác nhận → phase 3 15/12, phase 4 dây chuyền 12/01; một lần lưu
    [Fact]
    public async Task BR012_Confirmed_extension_shifts_the_scheduled_phases()
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));
        var phase4 = Add(LifecyclePhases.Scheduled(_program, "Phase 4", new DateOnly(2027, 1, 5)));

        var result = await ExtendAsync(1, D(12, 4),
            [new ConfirmedShiftDto(phase3.Id, D(12, 15)), new ConfirmedShiftDto(phase4.Id, new DateOnly(2027, 1, 12))]);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((D(12, 14), D(12, 15), new DateOnly(2027, 1, 12)), (_phase2.EndDate, phase3.StartDate, phase4.StartDate));
        Assert.Equal(2, _audit.Entries.Count(e => e.Action == "phase.shifted"));
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    // @BR-f10-chuyen-phase-012: phase kế tiếp còn Nháp không tính chồng → gia hạn ngay
    [Fact]
    public async Task BR012_Draft_next_phase_does_not_block_the_extension()
    {
        Add(LifecyclePhases.Draft(_program, "Phase 3", D(12, 8)));

        var result = await ExtendAsync(1, D(12, 4));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(D(12, 14), result.Value.EndDate);
    }

    // @BR-f10-chuyen-phase-009: 0 tuần → 400 phase.extend_weeks_invalid trước khi khoá
    [Fact]
    public async Task BR009_Zero_weeks_is_rejected_before_locking()
    {
        var result = await ExtendAsync(0, D(12, 4));

        Assert.Equal(("phase.extend_weeks_invalid", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(0, _phases.LockCalls);
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-011: hôm nay 20/12, gia hạn 1 tuần → 14/12 trước hôm nay → 400 phase.extend_end_past; không lưu
    [Fact]
    public async Task BR011_Extension_ending_before_today_is_rejected()
    {
        var result = await ExtendAsync(1, D(12, 20));

        Assert.Equal(("phase.extend_end_past", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal(4, _phase2.Weeks);
        AssertNothingSaved();
    }

    // @BR-f10-chuyen-phase-025: học viên Đã kết thúc coaching → 409 phase.student_ended
    [Fact]
    public async Task BR025_Extension_is_rejected_when_the_student_ended_coaching()
    {
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);

        var result = await ExtendAsync(1, D(12, 4));

        Assert.Equal(("phase.student_ended", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        AssertNothingSaved();
    }
}
```

- [ ] **Step 6: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~ExtendPhaseHandlerTests"`
Expected: FAIL — biên dịch: `ExtendPhaseHandler`, `ExtendPhaseCommand` chưa có.

- [ ] **Step 7: Application — lệnh gia hạn, xem trước; API**

`backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs` — thêm:

```csharp

/// <summary>@BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012: GET …/extend-preview — ngày kết thúc mới và đề xuất lùi các phase Đã lên lịch bị chồng.</summary>
public sealed record ShiftPreviewDto(DateOnly NewEndDate, IReadOnlyList<ShiftItemDto> Shifts);
```

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — sau `ShiftStale(...)` thêm:

```csharp

    // @BR-f10-chuyen-phase-008
    public static readonly Error ExtendNotRunning =
        new(PhaseStateCodes.ExtendNotRunning, "Chỉ gia hạn được phase đang chạy.", ErrorKind.Conflict);

    // @BR-f10-chuyen-phase-009: thiếu số tuần / không phải 1–52
    public static readonly Error ExtendWeeksInvalid =
        new(PhaseStateCodes.ExtendWeeksInvalid, $"Số tuần gia hạn phải từ {Phase.MinWeeks} đến {Phase.MaxWeeks}.");
```

  và trong `StateConflictCodes` thêm `PhaseStateCodes.ExtendNotRunning, // @BR-f10-chuyen-phase-008`.

`backend/src/Coaching.Application/Plans/Commands/ExtendPhase.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @BR-f10-chuyen-phase-009 @BR-f10-chuyen-phase-012: thân POST …/extend — số tuần (1–52), lý do tuỳ chọn, đề xuất lùi coach đã xác nhận (GET
/// …/extend-preview; rỗng = chưa / không cần).
/// </summary>
public sealed record ExtendPhaseCommand(string? Version, int? Weeks, string? Reason = null, IReadOnlyList<ConfirmedShiftDto>? Shifts = null);

/// <summary>
/// @BR-f10-chuyen-phase-008 … 012 NFR-f10-chuyen-phase-002: gia hạn phase Đang chạy — một transaction dưới khoá chương trình: kiểm, tính lại đề xuất
/// lùi, so với xác nhận, lùi các phase Đã lên lịch (xa → gần), gia hạn, ghi lịch sử, lưu một lần. Bị từ chối → không đổi gì, không lịch sử.
/// </summary>
public sealed class ExtendPhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock,
    PhaseActivation activation)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, ExtendPhaseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;
        // @BR-f10-chuyen-phase-009: kiểm trước khi khoá
        if (command.Weeks is not { } weeks || weeks is < Phase.MinWeeks or > Phase.MaxWeeks)
            return PhaseErrors.ExtendWeeksInvalid;
        var reason = PhaseChangeReason.Trim(command.Reason);
        if (reason is { Length: > PhaseChangeReason.MaxLength })
            return PhaseErrors.ReasonTooLong;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<PhaseDetailDto>(async token =>
            {
                var loaded = await LivePhaseLoader.LoadAsync(phases, students, coach.Id, id, version, token);
                if (!loaded.IsSuccess)
                    return loaded.Error!;
                var (phase, student, programPhases) = loaded.Value;
                if (LivePhaseLoader.RejectEndedCoaching(student) is { } ended)
                    return ended;
                var today = clock.Today; // @BR-f10-chuyen-phase-011: "hôm nay" theo giờ Việt Nam
                // @ADR-f06b-phien-ban-giao-an-003: bản chờ đã tới hạn áp dụng trước lệnh (chỉ phase Đang chạy)
                activation.ApplyDueVersion(phase, today);
                var newEnd = NewEnd(phase, weeks, today);
                if (!newEnd.IsSuccess)
                    return newEnd.Error!;
                // @BR-f10-chuyen-phase-012 NFR-f10-chuyen-phase-003: đề xuất tính lại dưới khoá, phải khớp xác nhận của coach
                var shifts = ScheduleShift.Plan(programPhases, phase.Id, newEnd.Value);
                if (ShiftConfirmation.Verify(shifts, command.Shifts, programPhases) is { } unconfirmed)
                    return unconfirmed;
                ShiftConfirmation.Apply(audit, shifts, programPhases);
                var extension = phase.Extend(weeks, today);
                // @BR-f10-chuyen-phase-029: số tuần, ngày kết thúc dự kiến trước → sau, lý do
                PhaseAudit.RecordChange(audit, PhaseAudit.Extended, phase.Id,
                    new PhaseChange(StartDate: phase.StartDate, Reason: reason, WeeksAdded: extension.WeeksAdded,
                        PreviousEnd: extension.PreviousEnd, NewEnd: extension.NewEnd));
                await unitOfWork.SaveChangesAsync(token);
                return PhaseDetailDto.From(phase);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict;
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.Conflict;
        }
    }

    /// <summary>@BR-f10-chuyen-phase-008 → 409; @BR-f10-chuyen-phase-009 @BR-f10-chuyen-phase-011 → 400 (mã Domain).</summary>
    internal static Result<DateOnly> NewEnd(Phase phase, int weeks, DateOnly today)
    {
        try
        {
            return PhaseLifecycle.Attempt(() => phase.ExtendedEnd(weeks, today));
        }
        catch (DomainException e)
        {
            return new Error(e.Code, e.Message);
        }
    }
}
```

`backend/src/Coaching.Application/Plans/Queries/PreviewExtend.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012 @ADR-f10-chuyen-phase-003: GET …/extend-preview?weeks= — ngày kết thúc mới và đề xuất lùi; không ghi gì.
/// NFR-f10-chuyen-phase-001: phase của coach khác → 404.
/// </summary>
public sealed class PreviewExtendHandler(CurrentCoach currentCoach, IPhaseRepository phases, IClock clock)
{
    public async Task<Result<ShiftPreviewDto>> HandleAsync(Guid id, int? weeks, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (weeks is not { } count || count is < Phase.MinWeeks or > Phase.MaxWeeks)
            return PhaseErrors.ExtendWeeksInvalid;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;
        var newEnd = ExtendPhaseHandler.NewEnd(phase, count, clock.Today);
        if (!newEnd.IsSuccess)
            return newEnd.Error!;
        var programPhases = await phases.ListByStudentAsync(phase.StudentId, coach.Id, ct);
        return new ShiftPreviewDto(newEnd.Value,
            PhaseChangeViews.Shifts(ScheduleShift.Plan(programPhases, phase.Id, newEnd.Value), programPhases));
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — sau `services.AddScoped<PreviewResumeHandler>(); …` thêm:

```csharp
        services.AddScoped<ExtendPhaseHandler>(); // @BR-f10-chuyen-phase-008
        services.AddScoped<PreviewExtendHandler>(); // @BR-f10-chuyen-phase-012
```

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — sau action `Resume` thêm:

```csharp

    // @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012 NFR-f10-chuyen-phase-001: ngày kết thúc mới + đề xuất lùi nếu gia hạn ?weeks= tuần (không ghi gì)
    [HttpGet("{id:guid}/extend-preview")]
    [ProducesResponseType<ShiftPreviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExtendPreview(Guid id, [FromQuery] int? weeks, [FromServices] PreviewExtendHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, weeks, cancellationToken)).ToActionResult(this);

    // @BR-f10-chuyen-phase-008 … 012 NFR-f10-chuyen-phase-001: gia hạn phase đang chạy (+ lùi phase đã lên lịch theo đề xuất đã xác nhận)
    [HttpPost("{id:guid}/extend")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Extend(Guid id, [FromBody] ExtendPhaseCommand command, [FromServices] ExtendPhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);
```

- [ ] **Step 8: Chạy Application test — PASS**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~ExtendPhaseHandlerTests"`
Expected: PASS.

- [ ] **Step 9: Integration — xem trước + xác nhận gia hạn, gia hạn đồng thời với phát hành**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseExtendApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseExtendApiTests(ApiFactory factory)
{
    // @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-029: phase 2 kết thúc E, phase 3 Đã lên lịch E+1 → xem trước gia hạn 1 tuần:
    // kết thúc E+7, đề xuất phase 3 → E+8; gửi không xác nhận → 409; gửi kèm đề xuất → 5 tuần, phase 3 lùi, lịch sử "Gia hạn phase"
    [Fact]
    public async Task BR012_Extend_with_a_confirmed_shift()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (studentId, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-14));
        var end = running.EndDate;
        var phase3 = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, end.AddDays(1), 4, "Phase 3");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");

        var preview = (await admin.GetFromJsonAsync<ShiftPreviewDto>($"{PhaseChangeRequests.Url(running.Id, "extend-preview")}?weeks=1"))!;
        var unconfirmed = await admin.PostAsJsonAsync(PhaseChangeRequests.Url(running.Id, "extend"),
            new { version = running.Version, weeks = 1, shifts = Array.Empty<object>() });
        var confirmed = await admin.PostAsJsonAsync(PhaseChangeRequests.Url(running.Id, "extend"),
            new { version = running.Version, weeks = 1, reason = "Chấn thương nhẹ", shifts = preview.Shifts.Select(s => new { phaseId = s.PhaseId, newStart = s.NewStart }) });

        Assert.Equal(end.AddDays(7), preview.NewEndDate);
        Assert.Equal(new[] { (phase3.Id, end.AddDays(8)) }, preview.Shifts.Select(s => (s.PhaseId, s.NewStart)));
        await PhaseRequests.AssertProblemAsync(unconfirmed, HttpStatusCode.Conflict, "phase.shift_confirmation_required");
        Assert.True(confirmed.StatusCode == HttpStatusCode.OK, await confirmed.Content.ReadAsStringAsync());
        var extended = (await confirmed.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        Assert.Equal((5, end.AddDays(7)), (extended.Weeks, extended.EndDate));
        Assert.Equal(end.AddDays(8), (await PhaseRequests.GetAsync(admin, phase3.Id)).StartDate);
        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, running.Id), r => r.Action == "phase.extended");
        Assert.Equal(((int?)1, (DateOnly?)end, (DateOnly?)end.AddDays(7), "Chấn thương nhẹ", "Gia hạn phase"),
            (row.WeeksAdded, row.PreviousEnd, row.NewEnd, row.Reason, row.Label));
    }

    // @BR-f10-chuyen-phase-009: ?weeks=0 → 400 phase.extend_weeks_invalid
    [Fact]
    public async Task BR009_Preview_rejects_zero_weeks()
    {
        var admin = await factory.AdminClientAsync();
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, PhaseLifecycleRequests.Today(factory).AddDays(-7));

        var response = await admin.GetAsync($"{PhaseChangeRequests.Url(running.Id, "extend-preview")}?weeks=0");

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.extend_weeks_invalid");
    }

    // NFR-f10-chuyen-phase-002: gia hạn (không xác nhận lùi) đồng thời với phát hành phase nháp bắt đầu sau ngày kết thúc cũ → đúng một thao tác thành công;
    // hai phase không chồng ngày
    [Fact]
    public async Task NFR002_Extend_and_publish_at_the_same_time_never_both_succeed()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (studentId, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-14));
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, running.EndDate.AddDays(3), 4, "Phase 3");

        var responses = await Task.WhenAll(
            admin.PostAsJsonAsync(PhaseChangeRequests.Url(running.Id, "extend"), new { version = running.Version, weeks = 1, shifts = Array.Empty<object>() }),
            PhaseLifecycleRequests.PublishAsync(admin, draft));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var phase2 = await PhaseRequests.GetAsync(admin, running.Id);
        var phase3 = await PhaseRequests.GetAsync(admin, draft.Id);
        if (phase3.Status != "Draft")
            Assert.True(phase2.EndDate < phase3.StartDate);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseExtendApiTests"`
Expected: PASS.

- [ ] **Step 10: Acceptance — `PhaseChangeApi` gia hạn + `PhaseExtendSteps`**

`backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs` — thêm vào thân lớp:

```csharp
    private (string Phase, int Weeks)? _previewed;

    /// <summary>@BR-f10-chuyen-phase-012: đề xuất gia hạn coach vừa xem (GET …/extend-preview).</summary>
    public ShiftPreviewDto? LastExtendPreview { get; private set; }

    public async Task<ShiftPreviewDto> ExtendPreviewAsync(string phase, int weeks)
    {
        var response = await ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/extend-preview?weeks={weeks}", students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LastExtendPreview = (await response.Content.ReadFromJsonAsync<ShiftPreviewDto>())!;
        _previewed = (phase, weeks);
        return LastExtendPreview;
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-012: POST …/extend { weeks, reason, shifts } — <paramref name="confirmShifts"/> = xem trước rồi gửi lại
    /// đúng đề xuất; ngược lại shifts rỗng. Ghi ctx.LastResponse.
    /// </summary>
    public async Task<HttpResponseMessage> ExtendAsync(string phase, int weeks, string? reason = null, bool confirmShifts = false,
        string? accessToken = null)
    {
        var shifts = confirmShifts ? (await ExtendPreviewAsync(phase, weeks)).Shifts : [];
        return await PostExtendAsync(phase, weeks, reason, shifts, accessToken);
    }

    /// <summary>NFR-f10-chuyen-phase-003: gửi lại đúng đề xuất đã xem trước đó (kể cả khi lịch đã đổi).</summary>
    public Task<HttpResponseMessage> ConfirmLastExtendPreviewAsync() =>
        PostExtendAsync(_previewed!.Value.Phase, _previewed.Value.Weeks, null, LastExtendPreview!.Shifts, null);

    /// <summary>NFR-f10-chuyen-phase-002: gia hạn (không xác nhận lùi) và phát hành song song, cùng version đọc trước.</summary>
    public async Task ExtendAndPublishConcurrentlyAsync(string live, int weeks, string draft)
    {
        var extendTarget = await phases.GetAsync(live);
        var publishTarget = await phases.GetAsync(draft);
        ConcurrentStatuses = await Task.WhenAll(
            SendAsync($"{PhaseApi.Url}/{extendTarget.Id}/extend", new { version = extendTarget.Version, weeks, shifts = Array.Empty<object>() }),
            SendAsync($"{PhaseApi.Url}/{publishTarget.Id}/publish", new { version = publishTarget.Version }));
    }

    private async Task<HttpStatusCode> SendAsync(string url, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        return response.StatusCode;
    }

    private async Task<HttpResponseMessage> PostExtendAsync(string phase, int weeks, string? reason, IReadOnlyList<ShiftItemDto> shifts,
        string? accessToken)
    {
        await RememberHistoryAsync(phase);
        return await lifecycle.PostAsync(phase, "extend", new Dictionary<string, object?>
        {
            ["weeks"] = weeks,
            ["reason"] = reason,
            ["shifts"] = shifts.Select(s => new { phaseId = s.PhaseId, newStart = s.NewStart }).ToList(),
        }, accessToken);
    }
```

`backend/tests/Coaching.Acceptance/Steps/PhaseExtendSteps.cs`:

```csharp
using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 5 — gia hạn phase (BR-f10-chuyen-phase-008…013, 025, 029, 030, NFR-001 học viên, NFR-002 gia hạn + phát hành, NFR-003 đề xuất cũ).
/// "coach nhận đề xuất lùi …", "phase … đã lên lịch bắt đầu …, N tuần" là step của Task 4; "phase … có ngày kết thúc dự kiến …" của Task 3.
/// </summary>
[Binding]
public sealed class PhaseExtendSteps(AcceptanceContext ctx, PhaseApi phases, PhaseLifecycleApi lifecycle, PhaseChangeApi change)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static int Weeks(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    // ---------- Given ----------

    // NFR-f10-chuyen-phase-003: coach đã xem đề xuất gia hạn
    [Given("^coach đã nhận đề xuất lùi phase " + Q + " sang " + Q + " khi gia hạn phase " + Q + " thêm " + Q + " tuần$")]
    public async Task ReceivedProposal(string shifted, string newStart, string phase, string weeks) =>
        Assert.Contains((await change.ExtendPreviewAsync(phase, Weeks(weeks))).Shifts, s => s.Name == shifted && s.NewStart == Date(newStart));

    // NFR-f10-chuyen-phase-003: lịch đổi sau khi coach xem đề xuất (thu hồi qua API F06a)
    [Given("^phase " + Q + " đã được thu hồi về nháp$")]
    public async Task Unscheduled(string phase)
    {
        var response = await lifecycle.TryUnscheduleAsync(phase);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // ---------- When ----------

    [When("^coach gia hạn phase " + Q + " thêm " + Q + " tuần$")]
    public Task Extend(string phase, string weeks) => change.ExtendAsync(phase, Weeks(weeks));

    // @BR-f10-chuyen-phase-029
    [When("^coach gia hạn phase " + Q + " thêm " + Q + " tuần với lý do " + Q + "$")]
    public Task ExtendWithReason(string phase, string weeks, string reason) => change.ExtendAsync(phase, Weeks(weeks), reason);

    // @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-013
    [When("^coach gia hạn phase " + Q + " thêm " + Q + " tuần và xác nhận đề xuất lùi$")]
    public Task ExtendConfirming(string phase, string weeks) => change.ExtendAsync(phase, Weeks(weeks), confirmShifts: true);

    [When("^coach gia hạn phase " + Q + " thêm " + Q + " tuần mà không xác nhận đề xuất lùi$")]
    public Task ExtendWithoutConfirming(string phase, string weeks) => change.ExtendAsync(phase, Weeks(weeks));

    // NFR-f10-chuyen-phase-001: phiên học viên gọi API admin → 403
    [When("^học viên " + Q + " gia hạn phase " + Q + " thêm " + Q + " tuần$")]
    public async Task StudentExtends(string student, string phase, string weeks)
    {
        await lifecycle.LoginStudentAsync();
        await change.ExtendAsync(phase, Weeks(weeks), accessToken: lifecycle.StudentToken);
    }

    // NFR-f10-chuyen-phase-003
    [When("^coach xác nhận đề xuất lùi đã nhận$")]
    public Task ConfirmReceived() => change.ConfirmLastExtendPreviewAsync();

    // NFR-f10-chuyen-phase-002
    [When("^coach cùng lúc gia hạn phase " + Q + " thêm " + Q + " tuần và phát hành phase " + Q + "$")]
    public Task ExtendAndPublish(string live, string weeks, string draft) => change.ExtendAndPublishConcurrentlyAsync(live, Weeks(weeks), draft);

    // ---------- Then ----------

    [Then("^phase " + Q + @" vẫn có (\d+) tuần$")]
    public async Task StillWeeks(string phase, int weeks) => Assert.Equal(weeks, (await phases.GetAsync(phase)).Weeks);

    [Then("^việc gia hạn bị từ chối vì phase không đang chạy$")]
    public Task RejectedNotRunning() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.extend_not_running");

    [Then("^việc gia hạn bị từ chối vì phase vượt 52 tuần$")]
    public Task RejectedOverMax() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.extend_over_max");

    [Then("^việc gia hạn bị từ chối vì ngày kết thúc mới trước hôm nay$")]
    public Task RejectedEndPast() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.extend_end_past");

    // @BR-f10-chuyen-phase-025
    [Then("^việc gia hạn bị từ chối vì học viên đã kết thúc coaching$")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // NFR-f10-chuyen-phase-001
    [Then("^việc gia hạn bị từ chối vì không có quyền$")]
    public void RejectedForbidden() => Assert.Equal(HttpStatusCode.Forbidden, ctx.LastResponse!.StatusCode);

    // NFR-f10-chuyen-phase-003
    [Then("^việc gia hạn bị từ chối vì đề xuất đã cũ$")]
    public Task RejectedStale() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.shift_stale");

    // NFR-f10-chuyen-phase-002
    [Then("^đúng một trong hai thao tác thành công$")]
    public void ExactlyOneSucceeded() => Assert.Single(change.ConcurrentStatuses, s => s == HttpStatusCode.OK);

    [Then("^phase " + Q + " và phase " + Q + " không chồng ngày nhau$")]
    public async Task NoOverlap(string first, string second)
    {
        var a = await phases.GetAsync(first);
        var b = await phases.GetAsync(second);
        if (b.Status != "Draft")
            Assert.True(a.EndDate < b.StartDate || b.EndDate < a.StartDate, $"{a.StartDate}–{a.EndDate} chồng {b.StartDate}–{b.EndDate}");
    }

    // @BR-f10-chuyen-phase-029
    [Then("^lịch sử phase " + Q + @" có thêm đúng một dòng gia hạn (\d+) tuần, kết thúc " + Q + " → " + Q + ", lý do " + Q + ", người thực hiện " + Q + "$")]
    public async Task ExtendedRow(string phase, int weeks, string from, string to, string reason, string actor)
    {
        var row = Assert.Single((await lifecycle.HistoryAsync(phase)).Skip(change.HistoryBefore));
        Assert.Equal(("phase.extended", (int?)weeks, (DateOnly?)Date(from), (DateOnly?)Date(to), reason, actor),
            (row.Action, row.WeeksAdded, row.PreviousEnd, row.NewEnd, row.Reason, row.ActorName));
    }

    // @BR-f10-chuyen-phase-029: thao tác bị từ chối / không được xác nhận không ghi dòng nào
    [Then("^lịch sử phase " + Q + " không có dòng mới$")]
    public async Task NoNewHistory(string phase) => Assert.Equal(change.HistoryBefore, (await lifecycle.HistoryAsync(phase)).Count);
}
```

> `StudentExtends` nhận tên học viên trong câu nhưng dùng một phiên học viên mới (`PhaseLifecycleApi.LoginStudentAsync`) — role Student bị chặn ở `AdminOnly` như nhau (NFR-f06a-phat-hanh-vong-doi-005 đã làm vậy).

- [ ] **Step 11: Gỡ tag 21 scenario**

```bash
f=features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
for t in "Gia hạn phase đang chạy" "Không gia hạn được phase đang tạm dừng" "Không gia hạn được phase chưa chạy hoặc đã kết thúc" \
  "Gia hạn vừa đủ 52 tuần" "Gia hạn vượt 52 tuần bị từ chối" "Gia hạn một tuần lùi ngày kết thúc dự kiến 7 ngày" \
  "Gia hạn phase đã từng tạm dừng tính từ ngày kết thúc dự kiến đã lùi" "Gia hạn phase quá hạn vẫn tới sau hôm nay" \
  "Gia hạn không đủ để tới hôm nay bị từ chối" "Coach xác nhận đề xuất lùi khi gia hạn" "Coach không xác nhận đề xuất lùi thì không gia hạn" \
  "Gia hạn không chồng phase sau thì không cần xác nhận" "Phase kế tiếp còn nháp không chặn gia hạn" "Lùi dây chuyền các phase đã lên lịch phía sau" \
  "Không gia hạn phase của học viên đã kết thúc coaching" "Gia hạn ghi một dòng lịch sử" "Gia hạn không được xác nhận không ghi lịch sử" \
  "Mỗi phase bị lùi có một dòng lịch sử riêng" "Học viên không gia hạn được phase của mình" \
  "Gia hạn đồng thời với phát hành phase chồng ngày không cùng thành công" "Phase kế tiếp đổi ngày sau khi coach nhận đề xuất"; do untag "$f" "$t"; done
grep -c "@chua-lam-f10" "$f"
```
Expected: `21`.

- [ ] **Step 12: Chạy toàn bộ (từng project một) — PASS**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Plans"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`

Expected: PASS.

- [ ] **Step 13: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/PhaseExtension.cs backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Plans/PhaseTransition.cs \
  backend/src/Coaching.Application/Plans/Commands/ExtendPhase.cs backend/src/Coaching.Application/Plans/Queries/PreviewExtend.cs \
  backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs backend/src/Coaching.Application/Plans/PhaseErrors.cs \
  backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs \
  backend/tests/Coaching.Domain.Tests/Plans/PhaseExtendTests.cs backend/tests/Coaching.Application.Tests/Plans/ExtendPhaseHandlerTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseExtendApiTests.cs backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs \
  backend/tests/Coaching.Acceptance/Steps/PhaseExtendSteps.cs features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
git commit -F - <<'MSG'
feat(plans): F10 T5 gia hạn phase kèm đề xuất lùi phase đã lên lịch

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
MSG
```

---

### Task 6: Kết thúc kèm kết luận, sửa kết luận, kết luận cho học viên

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (kết luận, `End` mới, `ReviseConclusion`), `PhaseTransition.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs`
- Modify: `backend/src/Coaching.Application/Plans/Commands/EndPhase.cs`, `PhaseErrors.cs`, `PhaseChangeDtos.cs`, `PhaseDtos.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`
- Create: `backend/src/Coaching.Application/Plans/Commands/ReviseConclusion.cs`, `backend/src/Coaching.Application/Client/Queries/ListMyPhaseConclusions.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`; Create: `backend/src/Coaching.Api/Controllers/Client/PhaseConclusionsController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/PhaseConclusionTests.cs`, `backend/tests/Coaching.Application.Tests/Plans/EndPhaseConclusionHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeAccessTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/MyPhaseConclusionsApiTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseConclusionSteps.cs`
- Test (M — gửi kết luận cho chữ ký `End` mới): `backend/tests/Coaching.Domain.Tests/Plans/{PhaseCreateVersionTests,PhaseEditLockTests,PhaseEndTests,PhaseLatestContentTests,PhaseVersionEditTests}.cs`, `backend/tests/Coaching.Domain.Tests/Tracking/{PhaseComparisonTests,PhaseProgressCalculatorTests}.cs`, `backend/tests/Coaching.Application.Tests/Plans/{EndPhaseHandlerTests,EditPhaseVersionHandlerTests,PhaseFirstVersionHandlerTests}.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/{PhaseEndApiTests,PhaseVersionEditApiTests,PhaseVersionRaceTests,PhaseVersionReadModelTests}.cs`, `backend/tests/Coaching.Acceptance/Support/{PhaseLifecycleApi,PhaseStateSeeder,PhaseChangeApi}.cs`
- Modify: `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` (gỡ 17 tag)

**Interfaces:**
- Consumes: Task 2 `PhaseStatusExtensions.IsLive`, `PhasePause.IsOpen`; Task 3 `PhasePause.Close`; có sẵn `EndPhaseHandler`, `PhaseLifecycle.Try/Check`, `IStudentRepository.GetByUserIdAsync`, `ICurrentUser`, `ClientControllerBase`, `PhaseLifecycleApi.TryEndAsync/SeedEndedAsync`.
- Produces:
  ```csharp
  // Domain — Phase
  public const int ConclusionMaxLength = 2000;
  public string? Conclusion { get; }  public string? NextPhaseNote { get; }  public DateTimeOffset? ConclusionUpdatedAt { get; }  public Guid? ConclusionUpdatedByUserId { get; }
  public PhaseTransition End(DateOnly today, string? conclusion, string? nextPhaseNote = null, Guid? actorUserId = null, DateTimeOffset? now = null);
  public void ReviseConclusion(string? conclusion, Guid actorUserId, DateTimeOffset at);
  public static string ConclusionText(string? conclusion);  public static string? NextPhaseNoteText(string? note);
  // PhaseStateCodes.ConclusionRequired, ConclusionTooLong, NextNoteTooLong (400), ConclusionNotEnded (409)
  // Application
  public sealed record EndPhaseCommand(string? Version, string? NextStart = null, string? Reason = null, string? Conclusion = null, string? NextPhaseNote = null);
  public sealed record PhaseConclusionDto(string Conclusion, DateTimeOffset? UpdatedAt, string? UpdatedBy);
  public sealed record ReviseConclusionCommand(string? Conclusion);
  public sealed class ReviseConclusionHandler { Task<Result<PhaseConclusionDto>> HandleAsync(Guid id, ReviseConclusionCommand command, CancellationToken ct = default); }
  public sealed record MyPhaseConclusionDto(string PhaseName, DateOnly StartDate, DateOnly EndedOn, string Conclusion);   // Coaching.Application.Client.Queries
  public sealed class ListMyPhaseConclusionsHandler { Task<Result<IReadOnlyList<MyPhaseConclusionDto>>> HandleAsync(CancellationToken ct = default); }
  // PhaseErrors.ConclusionRequired, ConclusionTooLong, NextNoteTooLong, ConclusionNotEnded
  // PhaseDetailDto(..., string? Conclusion = null, string? NextPhaseNote = null, DateTimeOffset? ConclusionUpdatedAt = null)
  // API: PUT /api/admin/phases/{id}/conclusion; GET /api/client/me/phase-conclusions; POST …/end thêm conclusion (bắt buộc), nextPhaseNote
  // Acceptance: PhaseLifecycleApi.DefaultConclusion + TryEndAsync(phase, nextStart, reason, conclusion = DefaultConclusion, nextPhaseNote = null)
  //   PhaseStateSeeder.ConclusionAsync(Guid, string?, string?); PhaseChangeApi.EnsureLoginStudentAsync, StudentTokenAsync, MyConclusionsAsync,
  //   LastConclusions, LastConclusionsJson, EndAsync, ReviseConclusionAsync
  ```

**Owns:** `@BR-f10-chuyen-phase-001`, `@BR-f10-chuyen-phase-002`, `@BR-f10-chuyen-phase-003`, `@BR-f10-chuyen-phase-004`, `@BR-f10-chuyen-phase-005`, `@BR-f10-chuyen-phase-006`, `@BR-f10-chuyen-phase-007`, `@NFR-f10-chuyen-phase-001`, `@ADR-f10-chuyen-phase-004`, `@ADR-f10-chuyen-phase-007`

- [ ] **Step 1: Domain test kết thúc kèm kết luận, sửa kết luận (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseConclusionTests.cs`:

```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseConclusionTests
{
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly DateTimeOffset At = new(2026, 12, 4, 9, 0, 0, TimeSpan.FromHours(7));

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007 @ADR-f10-chuyen-phase-004: kết thúc kèm kết luận (trim) + lý do / mục tiêu phase tiếp theo, người và lúc lưu
    [Fact]
    public void BR002_Ending_saves_the_conclusion_with_the_end()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        var transition = phase2.End(D(12, 4), "  Giảm 0,8 kg và 2 cm vòng eo, ngủ chưa đạt  ", "Chuyển sang Lean bulk 6 tuần, +150 kcal", Coach, At);

        Assert.Equal(new PhaseTransition(PhaseStatus.Running, PhaseStatus.Ended, D(11, 10), D(12, 4)), transition);
        Assert.Equal(("Giảm 0,8 kg và 2 cm vòng eo, ngủ chưa đạt", "Chuyển sang Lean bulk 6 tuần, +150 kcal", (DateTimeOffset?)At, (Guid?)Coach),
            (phase2.Conclusion, phase2.NextPhaseNote, phase2.ConclusionUpdatedAt, phase2.ConclusionUpdatedByUserId));
    }

    // @BR-f10-chuyen-phase-001: phase Tạm dừng từ 01/12 kết thúc hôm nay 05/12 → Đã kết thúc 05/12, khoảng dừng đóng ở ngày kết thúc
    [Fact]
    public void BR001_A_paused_phase_can_be_ended()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase2.Pause(D(12, 1));

        var transition = phase2.End(D(12, 5), "Học viên nghỉ hẳn vì chấn thương");

        Assert.Equal((PhaseStatus.Paused, PhaseStatus.Ended), (transition.From, transition.To));
        Assert.Equal((PhaseStatus.Ended, (DateOnly?)D(12, 5), (DateOnly?)null), (phase2.Status, phase2.EndedOn, phase2.PausedSince));
        Assert.Equal((DateOnly?)D(12, 5), Assert.Single(phase2.Pauses).ResumedOn);
    }

    // @BR-f10-chuyen-phase-001: Nháp / Đã lên lịch / Đã kết thúc → phase.end_not_running, phase giữ nguyên, không lưu kết luận
    [Fact]
    public void BR001_Only_running_or_paused_phases_can_be_ended()
    {
        var draft = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 8));
        var scheduled = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var ended = PhaseLifecycleFixtures.Running("Phase 1", D(11, 3));
        ended.End(D(12, 1), "Hoàn thành phase");

        Assert.Equal("phase.end_not_running", ErrorOf(() => draft.End(D(12, 4), "Chưa bắt đầu")));
        Assert.Equal("phase.end_not_running", ErrorOf(() => scheduled.End(D(12, 4), "Chưa bắt đầu")));
        Assert.Equal("phase.end_not_running", ErrorOf(() => ended.End(D(12, 4), "Chưa bắt đầu")));
        Assert.Equal((PhaseStatus.Draft, (string?)null), (draft.Status, draft.Conclusion));
        Assert.Equal(("Hoàn thành phase", (DateOnly?)D(12, 1)), (ended.Conclusion, ended.EndedOn));
    }

    // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-003: kết luận trống / chỉ khoảng trắng / 2001 ký tự → từ chối, phase vẫn Đang chạy, chưa có kết luận
    [Theory]
    [InlineData(null, "phase.conclusion_required")]
    [InlineData("", "phase.conclusion_required")]
    [InlineData("   ", "phase.conclusion_required")]
    [InlineData("2001", "phase.conclusion_too_long")]
    public void BR002_Conclusion_is_required_and_at_most_2000_characters(string? conclusion, string code)
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var text = conclusion == "2001" ? new string('x', 2001) : conclusion;

        Assert.Equal(code, ErrorOf(() => phase2.End(D(12, 4), text)));
        Assert.Equal((PhaseStatus.Running, (string?)null, (DateOnly?)null), (phase2.Status, phase2.Conclusion, phase2.EndedOn));
    }

    // @BR-f10-chuyen-phase-007: lý do và mục tiêu tuỳ chọn (trống → không lưu), tối đa 2000 ký tự
    [Fact]
    public void BR007_Next_phase_note_is_optional_and_at_most_2000_characters()
    {
        var withoutNote = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var tooLong = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        withoutNote.End(D(12, 4), "Đạt mục tiêu", "   ");

        Assert.Equal((PhaseStatus.Ended, (string?)null), (withoutNote.Status, withoutNote.NextPhaseNote));
        Assert.Equal("phase.next_note_too_long", ErrorOf(() => tooLong.End(D(12, 4), "Đạt mục tiêu", new string('x', 2001))));
        Assert.Equal(PhaseStatus.Running, tooLong.Status);
    }

    // @BR-f10-chuyen-phase-006: sửa / bổ sung kết luận phase đã kết thúc — lưu người sửa và thời điểm; trống → từ chối, giữ kết luận cũ; phase chưa kết thúc → 409
    [Fact]
    public void BR006_Conclusion_of_an_ended_phase_can_be_revised()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var running = PhaseLifecycleFixtures.Running("Phase 3", D(11, 10));
        phase2.End(D(12, 4), "Đạt cân nặng");
        var revisedAt = new DateTimeOffset(2026, 12, 10, 8, 30, 0, TimeSpan.FromHours(7));

        phase2.ReviseConclusion("Đạt cân nặng và vòng eo", Coach, revisedAt);

        Assert.Equal(("Đạt cân nặng và vòng eo", (DateTimeOffset?)revisedAt, (Guid?)Coach),
            (phase2.Conclusion, phase2.ConclusionUpdatedAt, phase2.ConclusionUpdatedByUserId));
        Assert.Equal("phase.conclusion_required", ErrorOf(() => phase2.ReviseConclusion("  ", Coach, At)));
        Assert.Equal("Đạt cân nặng và vòng eo", phase2.Conclusion);
        Assert.Equal("phase.conclusion_not_ended", ErrorOf(() => running.ReviseConclusion("Kết luận", Coach, At)));
    }
}
```

- [ ] **Step 2: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseConclusionTests"`
Expected: FAIL — biên dịch: `End` 5 tham số, `Conclusion`, `ReviseConclusion` chưa có.

- [ ] **Step 3: Domain — kết luận trên phase, kết thúc từ Đang chạy hoặc Tạm dừng**

`backend/src/Coaching.Domain/Plans/PhaseTransition.cs` — sau dòng `ExtendEndPast` thêm:

```csharp
    public const string ConclusionRequired = "phase.conclusion_required"; // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-006
    public const string ConclusionTooLong = "phase.conclusion_too_long"; // @BR-f10-chuyen-phase-002
    public const string NextNoteTooLong = "phase.next_note_too_long"; // @BR-f10-chuyen-phase-007
    public const string ConclusionNotEnded = "phase.conclusion_not_ended"; // @BR-f10-chuyen-phase-006 — 409 (suy ra)
```

`backend/src/Coaching.Domain/Plans/Phase.cs`:
- Sau `public const int MaxSessions = 7;` thêm `public const int ConclusionMaxLength = 2000; // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007`.
- Sau property `EndedOn` thêm:

```csharp

    /// <summary>@ADR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-004: kết luận mới nhất (học viên xem được); null = chưa có (phase chưa kết thúc / kết thúc trước F10).</summary>
    public string? Conclusion { get; private set; }

    /// <summary>@ADR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-005: lý do và mục tiêu phase tiếp theo — chỉ coach xem.</summary>
    public string? NextPhaseNote { get; private set; }

    /// <summary>@BR-f10-chuyen-phase-006: thời điểm lưu kết luận cuối.</summary>
    public DateTimeOffset? ConclusionUpdatedAt { get; private set; }

    /// <summary>@BR-f10-chuyen-phase-006: người lưu kết luận cuối (UserId của coach).</summary>
    public Guid? ConclusionUpdatedByUserId { get; private set; }
```

- Thay toàn bộ method `End(DateOnly today)` (cả khối `<summary>` phía trên) bằng:

```csharp
    /// <summary>
    /// @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-022 @ADR-f06a-phat-hanh-vong-doi-001
    /// @BR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007 @ADR-f10-chuyen-phase-004: coach kết thúc phase Đang chạy hoặc Tạm dừng
    /// kèm kết luận (bắt buộc) và lý do / mục tiêu phase tiếp theo (tuỳ chọn). <paramref name="today"/> = IClock.Today (giờ VN) = ngày kết thúc thực tế.
    /// Phase Tạm dừng: khoảng dừng đóng ở ngày kết thúc. Kiểm hết rồi mới ghi — bị từ chối thì không lưu kết luận (@BR-f10-chuyen-phase-003). Kết thúc
    /// là trạng thái cuối (BR-f06a-022); phase kế tiếp do handler chọn (ADR-f06a-phat-hanh-vong-doi-010).
    /// </summary>
    public PhaseTransition End(DateOnly today, string? conclusion, string? nextPhaseNote = null, Guid? actorUserId = null,
        DateTimeOffset? now = null)
    {
        if (!Status.IsLive())
            throw new DomainException(PhaseStateCodes.EndNotRunning, "Chỉ kết thúc được phase đang chạy hoặc tạm dừng.");
        var text = ConclusionText(conclusion);
        var note = NextPhaseNoteText(nextPhaseNote);

        var from = Status;
        // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-024: bản chờ đã tới hạn mà chưa áp dụng → áp dụng trước khi kết thúc (chỉ Đang chạy)
        ApplyDueVersion(today);
        // @BR-f10-chuyen-phase-001: kết thúc phase Tạm dừng → đóng khoảng dừng ở ngày kết thúc
        _pauses.SingleOrDefault(p => p.IsOpen)?.Close(today);
        Status = PhaseStatus.Ended;
        EndedOn = today;
        // @BR-f06b-phien-ban-giao-an-016: bản chờ còn lại không bao giờ được áp dụng
        foreach (var pending in _versions.Where(v => v.Status == PhaseVersionStatus.Pending))
            pending.MarkNotApplied();
        // @ADR-f10-chuyen-phase-004: kết luận lưu cùng lần kết thúc (một SaveChanges)
        Conclusion = text;
        NextPhaseNote = note;
        ConclusionUpdatedAt = now ?? PhaseVersion.StartOfDay(today);
        ConclusionUpdatedByUserId = actorUserId;
        return new PhaseTransition(from, PhaseStatus.Ended, StartDate, today);
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-006: sửa / bổ sung kết luận phase Đã kết thúc (kể cả phase kết thúc trước F10) — nội dung không trống, ghi người sửa và thời
    /// điểm. Không ghi lịch sử (ADR-f10-chuyen-phase-005).
    /// </summary>
    public void ReviseConclusion(string? conclusion, Guid actorUserId, DateTimeOffset at)
    {
        if (Status != PhaseStatus.Ended)
            throw new DomainException(PhaseStateCodes.ConclusionNotEnded, "Chỉ sửa được kết luận của phase đã kết thúc.");
        Conclusion = ConclusionText(conclusion);
        ConclusionUpdatedAt = at;
        ConclusionUpdatedByUserId = actorUserId;
    }

    /// <summary>@BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-006: kết luận sau trim — trống (kể cả chỉ khoảng trắng) hoặc quá 2000 ký tự → lỗi.</summary>
    public static string ConclusionText(string? conclusion)
    {
        var text = conclusion?.Trim();
        if (string.IsNullOrEmpty(text))
            throw new DomainException(PhaseStateCodes.ConclusionRequired, "Nhập kết luận phase.");
        if (text.Length > ConclusionMaxLength)
            throw new DomainException(PhaseStateCodes.ConclusionTooLong, $"Kết luận phase tối đa {ConclusionMaxLength} ký tự.");
        return text;
    }

    /// <summary>@BR-f10-chuyen-phase-007: lý do và mục tiêu phase tiếp theo tuỳ chọn — trống → null; quá 2000 ký tự → lỗi.</summary>
    public static string? NextPhaseNoteText(string? note)
    {
        var text = note?.Trim();
        if (string.IsNullOrEmpty(text))
            return null;
        if (text.Length > ConclusionMaxLength)
            throw new DomainException(PhaseStateCodes.NextNoteTooLong, $"Lý do và mục tiêu phase tiếp theo tối đa {ConclusionMaxLength} ký tự.");
        return text;
    }
```

- [ ] **Step 4: Cập nhật lời gọi `End` cũ trong test (chữ ký mới bắt buộc kết luận)**

```bash
sed -i -E 's/\.End\((D\([0-9]+, [0-9]+\)|Today|endedOn)\)/.End(\1, "Hoàn thành phase")/g' \
  backend/tests/Coaching.Domain.Tests/Plans/PhaseCreateVersionTests.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseEditLockTests.cs \
  backend/tests/Coaching.Domain.Tests/Plans/PhaseEndTests.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseLatestContentTests.cs \
  backend/tests/Coaching.Domain.Tests/Plans/PhaseVersionEditTests.cs backend/tests/Coaching.Domain.Tests/Tracking/PhaseComparisonTests.cs \
  backend/tests/Coaching.Domain.Tests/Tracking/PhaseProgressCalculatorTests.cs backend/tests/Coaching.Application.Tests/Plans/EndPhaseHandlerTests.cs
grep -rn "\.End(" backend/tests/Coaching.Domain.Tests backend/tests/Coaching.Application.Tests --include=*.cs | grep -v "Hoàn thành phase\|PhaseConclusionTests\|/obj/"
```
Expected: lệnh `grep` cuối không in dòng nào.

- [ ] **Step 5: Chạy Domain test — PASS**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS (cả `PhaseEndTests` F06a — mã `phase.end_not_running` giữ nguyên).

- [ ] **Step 6: Application test kết thúc kèm kết luận, sửa kết luận (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/EndPhaseConclusionHandlerTests.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class EndPhaseConclusionHandlerTests
{
    private const string AnyVersion = "AQ==";

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Student _student;
    private readonly Program _program;

    public EndPhaseConclusionHandlerTests()
    {
        (_coach, var coachId) = PlanFakes.CurrentCoach();
        _student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        _students.Students.Add(_student);
        _program = Program.Create(coachId, _student.Id);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private Phase Add(Phase phase)
    {
        _phases.Program.Add(phase);
        return phase;
    }

    private Task<Result<EndPhaseResultDto>> EndAsync(Phase phase, DateOnly today, string? conclusion, string? nextPhaseNote = null,
        string? nextStart = null) =>
        new EndPhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, new FakeClock(today))
            .HandleAsync(phase.Id, new EndPhaseCommand(AnyVersion, nextStart, null, conclusion, nextPhaseNote));

    // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007 @ADR-f10-chuyen-phase-004: kết luận + lý do lưu cùng lần kết thúc, kèm trong DTO admin
    [Fact]
    public async Task BR002_Ending_saves_conclusion_and_next_phase_note()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await EndAsync(phase2, D(12, 4), "Đạt mục tiêu", "Chuyển sang Lean bulk 6 tuần, +150 kcal");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Ended", "Đạt mục tiêu", "Chuyển sang Lean bulk 6 tuần, +150 kcal"),
            (result.Value.Phase.Status, result.Value.Phase.Conclusion, result.Value.Phase.NextPhaseNote));
    }

    // @BR-f10-chuyen-phase-002: thiếu kết luận → 400 phase.conclusion_required trước khi khoá; phase vẫn Đang chạy
    [Fact]
    public async Task BR002_Missing_conclusion_is_rejected_before_locking()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await EndAsync(phase2, D(12, 4), "   ");

        Assert.Equal(("phase.conclusion_required", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal((PhaseStatus.Running, 0, 0), (phase2.Status, _phases.LockCalls, _unitOfWork.SaveCount));
    }

    // @BR-f10-chuyen-phase-003: kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ → kết luận không được lưu, phase vẫn Đang chạy
    [Fact]
    public async Task BR003_Rejected_end_does_not_store_the_conclusion()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));

        var result = await EndAsync(phase2, D(12, 10), "Đạt mục tiêu", nextStart: "2026-12-09");

        Assert.Equal("phase.next_start_invalid", result.Error!.Code);
        Assert.Equal((PhaseStatus.Running, (string?)null), (phase2.Status, phase2.Conclusion));
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    // @BR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-025: phase Tạm dừng kết thúc được, kể cả khi học viên đã kết thúc coaching
    [Fact]
    public async Task BR001_A_paused_phase_of_a_student_who_ended_coaching_can_be_ended()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        phase2.Pause(D(12, 1));
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);

        var result = await EndAsync(phase2, D(12, 4), "Học viên nghỉ hẳn vì chấn thương");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((PhaseStatus.Ended, (DateOnly?)D(12, 4)), (phase2.Status, phase2.EndedOn));
        var details = PhaseAudit.ParseDetails(Assert.Single(_audit.Entries).Details)!;
        Assert.Equal(("Paused", "Ended"), (details.From, details.To));
    }

    // @BR-f10-chuyen-phase-006: PUT …/conclusion — sửa kết luận phase đã kết thúc, ghi người sửa (tên coach) và thời điểm; phase chưa kết thúc → 409;
    // trống → 400, giữ kết luận cũ
    [Fact]
    public async Task BR006_Revising_the_conclusion_of_an_ended_phase()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var running = Add(LifecyclePhases.Running(_program, "Phase 3", D(11, 10)));
        phase2.End(D(12, 4), "Đạt cân nặng");
        var handler = new ReviseConclusionHandler(_coach, _phases, _unitOfWork, new FakeClock(D(12, 10), new TimeOnly(8, 30)));

        var revised = await handler.HandleAsync(phase2.Id, new ReviseConclusionCommand("Đạt cân nặng và vòng eo"));
        var blank = await handler.HandleAsync(phase2.Id, new ReviseConclusionCommand("  "));
        var notEnded = await handler.HandleAsync(running.Id, new ReviseConclusionCommand("Kết luận"));

        Assert.True(revised.IsSuccess, revised.Error?.Code);
        Assert.Equal(("Đạt cân nặng và vòng eo", "Coach Duobexiuuu", new DateTimeOffset(2026, 12, 10, 8, 30, 0, TimeSpan.FromHours(7))),
            (revised.Value.Conclusion, revised.Value.UpdatedBy, revised.Value.UpdatedAt!.Value));
        Assert.Equal(("phase.conclusion_required", ErrorKind.Validation), (blank.Error!.Code, blank.Error.Kind));
        Assert.Equal(("phase.conclusion_not_ended", ErrorKind.Conflict), (notEnded.Error!.Code, notEnded.Error.Kind));
        Assert.Equal("Đạt cân nặng và vòng eo", phase2.Conclusion);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }
}
```

> `LifecyclePhases.Running` đều thuộc `_program` — hai phase Đang chạy cùng chương trình chỉ có trong bộ nhớ (test sửa kết luận không khoá chương trình), DB có `UX_Phases_ProgramId_Live` chặn trường hợp thật.

- [ ] **Step 7: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~EndPhaseConclusionHandlerTests"`
Expected: FAIL — biên dịch: tham số `Conclusion` của `EndPhaseCommand`, `ReviseConclusionHandler`, `PhaseDetailDto.Conclusion` chưa có.

- [ ] **Step 8: Application + API — kết thúc kèm kết luận, sửa kết luận, kết luận cho học viên**

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — sau `ExtendWeeksInvalid` thêm:

```csharp

    // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-006
    public static readonly Error ConclusionRequired = new(PhaseStateCodes.ConclusionRequired, "Nhập kết luận phase.");

    // @BR-f10-chuyen-phase-002
    public static readonly Error ConclusionTooLong =
        new(PhaseStateCodes.ConclusionTooLong, $"Kết luận phase tối đa {Phase.ConclusionMaxLength} ký tự.");

    // @BR-f10-chuyen-phase-007
    public static readonly Error NextNoteTooLong =
        new(PhaseStateCodes.NextNoteTooLong, $"Lý do và mục tiêu phase tiếp theo tối đa {Phase.ConclusionMaxLength} ký tự.");
```

  và trong `StateConflictCodes` thêm `PhaseStateCodes.ConclusionNotEnded, // @BR-f10-chuyen-phase-006`.

`backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs` — thêm:

```csharp

/// <summary>
/// @BR-f10-chuyen-phase-006 @ADR-f10-chuyen-phase-004: kết luận mới nhất + lúc sửa cuối (giờ VN) + tên coach sửa cuối (admin — PUT …/conclusion, tổng kết).
/// </summary>
public sealed record PhaseConclusionDto(string Conclusion, DateTimeOffset? UpdatedAt, string? UpdatedBy);
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` — trong `PhaseDetailDto` thay `IReadOnlyList<PausePeriodDto>? Pauses = null) // @ADR-f10-chuyen-phase-002: các khoảng tạm dừng theo ngày dừng` bằng

```csharp
    IReadOnlyList<PausePeriodDto>? Pauses = null, // @ADR-f10-chuyen-phase-002: các khoảng tạm dừng theo ngày dừng
    string? Conclusion = null, // @ADR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-002: DTO admin (học viên đọc MyPhaseConclusionDto)
    string? NextPhaseNote = null, // @BR-f10-chuyen-phase-005: chỉ coach
    DateTimeOffset? ConclusionUpdatedAt = null) // @BR-f10-chuyen-phase-006
```

  và trong `From` thay dòng cuối `p.Pauses.Select(x => new PausePeriodDto(x.PausedOn, x.ResumedOn)).ToList());` bằng

```csharp
        p.Pauses.Select(x => new PausePeriodDto(x.PausedOn, x.ResumedOn)).ToList(),
        p.Conclusion,
        p.NextPhaseNote,
        p.ConclusionUpdatedAt);
```

`backend/src/Coaching.Application/Plans/Commands/EndPhase.cs`:
- Thay khai báo command:

```csharp
/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011: thân POST …/end. <see cref="NextStart"/>: "today" | "scheduled" | null (= "today") — ngày bắt đầu của
/// phase kế tiếp nếu nó chạy trong cùng lần kết thúc (BR-f06a-phat-hanh-vong-doi-025). <see cref="Reason"/>: lý do kết thúc tuỳ chọn, tối đa
/// 500 ký tự sau trim (@BR-f06a-phat-hanh-vong-doi-023, OQ-07). @ADR-f10-chuyen-phase-004: <see cref="Conclusion"/> bắt buộc
/// (@BR-f10-chuyen-phase-002), <see cref="NextPhaseNote"/> tuỳ chọn (@BR-f10-chuyen-phase-007).
/// </summary>
public sealed record EndPhaseCommand(string? Version, string? NextStart = null, string? Reason = null, string? Conclusion = null,
    string? NextPhaseNote = null);
```

- Sau khối kiểm `reason` (`if (reason is { Length: > ReasonMaxLength }) return PhaseErrors.EndReasonTooLong;`) thêm:

```csharp

        // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007 @BR-f10-chuyen-phase-003: kết luận bắt buộc, lý do / mục tiêu tuỳ chọn — kiểm trước khi khoá
        var conclusion = command.Conclusion?.Trim();
        if (string.IsNullOrEmpty(conclusion))
            return PhaseErrors.ConclusionRequired;
        if (conclusion.Length > Phase.ConclusionMaxLength)
            return PhaseErrors.ConclusionTooLong;
        var nextPhaseNote = string.IsNullOrWhiteSpace(command.NextPhaseNote) ? null : command.NextPhaseNote.Trim();
        if (nextPhaseNote is { Length: > Phase.ConclusionMaxLength })
            return PhaseErrors.NextNoteTooLong;
```

- Thay

```csharp
                // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-022: chỉ Running; sai → 409
                var ended = PhaseLifecycle.Try(() => phase.End(today));
```

bằng

```csharp
                // @BR-f06a-phat-hanh-vong-doi-019 @BR-f10-chuyen-phase-001: chỉ Đang chạy / Tạm dừng; sai → 409. @ADR-f10-chuyen-phase-004: kết luận ghi
                // cùng lần kết thúc (người = coach, thời điểm = IClock) — bị từ chối ở bất kỳ bước nào sau đây thì transaction rollback (BR-003)
                var ended = PhaseLifecycle.Try(() => phase.End(today, conclusion, nextPhaseNote, coach.UserId, clock.UtcNow));
```

- Đổi hai comment `UX_Phases_ProgramId_Running` trong file thành `UX_Phases_ProgramId_Live (@ADR-f10-chuyen-phase-001)`.

`backend/src/Coaching.Application/Plans/Commands/ReviseConclusion.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Commands;

/// <summary>@BR-f10-chuyen-phase-006: thân PUT …/conclusion.</summary>
public sealed record ReviseConclusionCommand(string? Conclusion);

/// <summary>
/// @BR-f10-chuyen-phase-006 @ADR-f10-chuyen-phase-004: sửa / bổ sung kết luận phase Đã kết thúc — người sửa = coach đang đăng nhập, thời điểm = IClock.
/// Không ghi lịch sử (ADR-f10-chuyen-phase-005). NFR-f10-chuyen-phase-001: phase coach khác → 404.
/// </summary>
public sealed class ReviseConclusionHandler(CurrentCoach currentCoach, IPhaseRepository phases, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<PhaseConclusionDto>> HandleAsync(Guid id, ReviseConclusionCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        var conclusion = command.Conclusion?.Trim();
        if (string.IsNullOrEmpty(conclusion))
            return PhaseErrors.ConclusionRequired;
        if (conclusion.Length > Phase.ConclusionMaxLength)
            return PhaseErrors.ConclusionTooLong;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;

        var now = clock.UtcNow;
        if (PhaseLifecycle.Check(() => phase.ReviseConclusion(conclusion, coach.UserId, now)) is { } notEnded)
            return notEnded;
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict;
        }
        return new PhaseConclusionDto(phase.Conclusion!, clock.ToVietnamTime(now), coach.DisplayName);
    }
}
```

`backend/src/Coaching.Application/Client/Queries/ListMyPhaseConclusions.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @ADR-f10-chuyen-phase-007 @BR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-005: DTO riêng phía học viên — chỉ tên phase, ngày bắt đầu, ngày kết thúc thực
/// tế, kết luận mới nhất; KHÔNG có lý do và mục tiêu phase tiếp theo (ghi chú nội bộ của coach).
/// </summary>
public sealed record MyPhaseConclusionDto(string PhaseName, DateOnly StartDate, DateOnly EndedOn, string Conclusion);

/// <summary>@ADR-f10-chuyen-phase-007: GET /api/client/me/phase-conclusions — lọc theo học viên trong token (không nhận StudentId từ request).</summary>
public sealed class ListMyPhaseConclusionsHandler(IStudentRepository students, IPhaseRepository phases, ICurrentUser currentUser)
{
    public async Task<Result<IReadOnlyList<MyPhaseConclusionDto>>> HandleAsync(CancellationToken ct = default)
    {
        if (currentUser.UserId is not { } userId)
            return new Error("auth.unauthenticated", "Chưa đăng nhập.", ErrorKind.Unauthorized);
        // @BR-f10-chuyen-phase-004: chỉ phase của chính học viên đang đăng nhập
        if (await students.GetByUserIdAsync(userId, ct) is not { } student)
            return StudentErrors.NotFound;
        var list = await phases.ListByStudentAsync(student.Id, student.CoachId, ct);
        return Result<IReadOnlyList<MyPhaseConclusionDto>>.Success(list
            .Where(p => p.Status == PhaseStatus.Ended && p.EndedOn is not null && p.Conclusion is not null)
            .OrderByDescending(p => p.EndedOn)
            .Select(p => new MyPhaseConclusionDto(p.Name, p.StartDate, p.EndedOn!.Value, p.Conclusion!))
            .ToList());
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm `using Coaching.Application.Client.Queries;` và sau `services.AddScoped<PreviewExtendHandler>(); …`:

```csharp
        services.AddScoped<ReviseConclusionHandler>(); // @BR-f10-chuyen-phase-006
        services.AddScoped<ListMyPhaseConclusionsHandler>(); // @ADR-f10-chuyen-phase-007
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` — sau `builder.Property(p => p.EndedOn);` thêm:

```csharp
        // @ADR-f10-chuyen-phase-004: kết luận + lý do / mục tiêu phase tiếp theo + người / lúc sửa cuối (Liquibase v0.12.0-0001)
        builder.Property(p => p.Conclusion).HasMaxLength(Phase.ConclusionMaxLength);
        builder.Property(p => p.NextPhaseNote).HasMaxLength(Phase.ConclusionMaxLength);
        builder.Property(p => p.ConclusionUpdatedAt);
        builder.Property(p => p.ConclusionUpdatedByUserId);
```

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — đổi comment trên action `End` thêm `@BR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-002` và sau action `Extend` thêm:

```csharp

    // @BR-f10-chuyen-phase-006 NFR-f10-chuyen-phase-001: sửa / bổ sung kết luận phase đã kết thúc
    [HttpPut("{id:guid}/conclusion")]
    [ProducesResponseType<PhaseConclusionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReviseConclusion(Guid id, [FromBody] ReviseConclusionCommand command,
        [FromServices] ReviseConclusionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);
```

`backend/src/Coaching.Api/Controllers/Client/PhaseConclusionsController.cs`:

```csharp
using Coaching.Api.Common;
using Coaching.Application.Client.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.Controllers.Client;

/// <summary>
/// @ADR-f10-chuyen-phase-007 @BR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-005: kết luận các phase đã kết thúc của học viên đang đăng nhập (StudentOnly —
/// admin gọi → 403). DTO không có lý do và mục tiêu phase tiếp theo.
/// </summary>
public sealed class PhaseConclusionsController(ListMyPhaseConclusionsHandler handler) : ClientControllerBase
{
    [HttpGet("~/api/client/me/phase-conclusions")]
    [ProducesResponseType<IReadOnlyList<MyPhaseConclusionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
```

Cập nhật lời gọi `EndPhaseCommand` / `POST …/end` có sẵn trong test:

```bash
sed -i 's/new EndPhaseCommand(version, nextStart, reason)/new EndPhaseCommand(version, nextStart, reason, "Hoàn thành phase")/' \
  backend/tests/Coaching.Application.Tests/Plans/EndPhaseHandlerTests.cs
sed -i 's/new EndPhaseCommand(AnyVersion))/new EndPhaseCommand(AnyVersion, Conclusion: "Hoàn thành phase"))/' \
  backend/tests/Coaching.Application.Tests/Plans/EditPhaseVersionHandlerTests.cs
sed -i 's/new EndPhaseCommand(AnyVersion, EndPhaseHandler.NextStartScheduled)/new EndPhaseCommand(AnyVersion, EndPhaseHandler.NextStartScheduled, Conclusion: "Hoàn thành phase")/' \
  backend/tests/Coaching.Application.Tests/Plans/PhaseFirstVersionHandlerTests.cs
sed -i 's/new { version = current.Version, nextStart, reason }/new { version = current.Version, nextStart, reason, conclusion = "Hoàn thành phase" }/' \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseEndApiTests.cs
sed -i 's|/end", new { version = phase.Version })|/end", new { version = phase.Version, conclusion = "Hoàn thành phase" })|' \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionEditApiTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionRaceTests.cs
sed -i 's/new { version = beforeEnd.Version }/new { version = beforeEnd.Version, conclusion = "Hoàn thành phase" }/' \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionReadModelTests.cs
grep -rn "EndPhaseCommand(\|/end\"" backend/tests --include=*.cs | grep -v "/obj/\|Hoàn thành phase\|EndPhaseConclusionHandlerTests\|EndUrl"
```
Expected: lệnh `grep` cuối chỉ in `PhaseVersionReadModelTests.cs:68` (URL ở dòng 68, thân `new { version = beforeEnd.Version, conclusion = … }` ở dòng 69 đã được sửa).

- [ ] **Step 9: Chạy Application test — PASS**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS.

- [ ] **Step 10: Integration — phân quyền mọi lệnh F10, kết luận phía học viên**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseChangeAccessTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseChangeAccessTests(ApiFactory factory)
{
    // NFR-f10-chuyen-phase-001: học viên gọi lệnh / xem trước F10 của admin → 403; coach không phụ trách → 404; phase không đổi, không lịch sử
    [Fact]
    public async Task NFR001_Only_the_students_coach_can_change_a_phase()
    {
        var admin = await factory.AdminClientAsync();
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, PhaseLifecycleRequests.Today(factory).AddDays(-7));
        var student = await PhaseChangeRequests.StudentClientAsync(factory);
        var other = await PhaseChangeRequests.OtherCoachClientAsync(factory);
        var body = new { version = running.Version, conclusion = "Kết luận", weeks = 1, scheduleConfirmed = true, shifts = Array.Empty<object>() };

        foreach (var (client, expected) in new[] { (student, HttpStatusCode.Forbidden), (other, HttpStatusCode.NotFound) })
        {
            foreach (var action in new[] { "end", "pause", "resume", "extend" })
                Assert.Equal(expected, (await client.PostAsJsonAsync(PhaseChangeRequests.Url(running.Id, action), body)).StatusCode);
            Assert.Equal(expected, (await client.PutAsJsonAsync(PhaseChangeRequests.Url(running.Id, "conclusion"), new { conclusion = "x" })).StatusCode);
            Assert.Equal(expected, (await client.GetAsync($"{PhaseChangeRequests.Url(running.Id, "extend-preview")}?weeks=1")).StatusCode);
            Assert.Equal(expected, (await client.GetAsync(PhaseChangeRequests.Url(running.Id, "resume-preview"))).StatusCode);
        }

        var unchanged = await PhaseRequests.GetAsync(admin, running.Id);
        Assert.Equal(("Running", 4, running.Version, (string?)null), (unchanged.Status, unchanged.Weeks, unchanged.Version, unchanged.Conclusion));
        Assert.Equal(0, await PhaseLifecycleRequests.AuditRowsAsync(factory, running.Id));
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/MyPhaseConclusionsApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Coaching.Application.Auth;
using Coaching.Application.Client.Queries;
using Coaching.Domain.Common;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class MyPhaseConclusionsApiTests(ApiFactory factory)
{
    private const string Url = "/api/client/me/phase-conclusions";

    private async Task<(HttpClient Client, Guid StudentId)> StudentAsync()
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

    /// <summary>Phase "Phase 2" Đã kết thúc của học viên, kết luận + lý do / mục tiêu phase tiếp theo ghi thẳng DB.</summary>
    private async Task<Guid> EndedWithConclusionAsync(HttpClient admin, Guid studentId)
    {
        var phase = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase 2"));
        await PhaseRequests.SetStatusAsync(factory, phase.Id, "Ended");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [Conclusion] = {"Đạt cân nặng"}, [NextPhaseNote] = {"Chuyển sang Lean bulk"} WHERE [Id] = {phase.Id}");
        return phase.Id;
    }

    // @BR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-005 @ADR-f10-chuyen-phase-007: học viên đọc kết luận phase đã kết thúc của mình; phase chưa kết thúc
    // không có; dữ liệu trả về không có lý do và mục tiêu phase tiếp theo
    [Fact]
    public async Task ADR007_Student_reads_own_conclusions_without_the_coach_note()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await StudentAsync();
        await EndedWithConclusionAsync(admin, studentId);
        await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase 3", PhaseRequests.Start.AddDays(28)));

        var response = await client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("nextPhaseNote", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Chuyển sang Lean bulk", json);
        var item = Assert.Single(JsonSerializer.Deserialize<List<MyPhaseConclusionDto>>(json, JsonSerializerOptions.Web)!);
        Assert.Equal(("Phase 2", "Đạt cân nặng"), (item.PhaseName, item.Conclusion));
    }

    // @BR-f10-chuyen-phase-004: học viên khác không thấy kết luận của học viên này; admin gọi route học viên → 403
    [Fact]
    public async Task BR004_Other_students_and_admins_cannot_read_them()
    {
        var admin = await factory.AdminClientAsync();
        var (_, ownerId) = await StudentAsync();
        await EndedWithConclusionAsync(admin, ownerId);
        var (other, _) = await StudentAsync();

        var response = await other.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(JsonSerializer.Deserialize<List<MyPhaseConclusionDto>>(await response.Content.ReadAsStringAsync(), JsonSerializerOptions.Web)!);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Url)).StatusCode);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Plans"`
Expected: PASS (gồm `PhaseEndApiTests` F06a đã gửi kết luận).

- [ ] **Step 11: Acceptance — kết luận mặc định cho bước kết thúc F06a, seeder, `PhaseChangeApi`, `PhaseConclusionSteps`**

`backend/tests/Coaching.Acceptance/Support/PhaseLifecycleApi.cs` — thay method `TryEndAsync` (cả `<summary>`) bằng:

```csharp
    /// <summary>@BR-f10-chuyen-phase-002: kết luận mặc định các bước kết thúc F06a gửi (F10 bắt buộc kết luận — tech-design §7).</summary>
    public const string DefaultConclusion = "Hoàn thành phase";

    /// <summary>
    /// POST …/end { version, nextStart, reason, conclusion, nextPhaseNote } — nextStart null = không chọn; reason null = không ghi lý do
    /// (BR-f06a-phat-hanh-vong-doi-023); conclusion mặc định <see cref="DefaultConclusion"/> (null = không gửi — BR-f10-chuyen-phase-002).
    /// </summary>
    public Task<HttpResponseMessage> TryEndAsync(string phase, string? nextStart, string? reason = null, string? conclusion = DefaultConclusion,
        string? nextPhaseNote = null) =>
        PostAsync(phase, "end", new Dictionary<string, object?>
        {
            ["nextStart"] = nextStart,
            ["reason"] = reason,
            ["conclusion"] = conclusion,
            ["nextPhaseNote"] = nextPhaseNote,
        });
```

`backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs` — thêm method:

```csharp
    /// <summary>F10 @ADR-f10-chuyen-phase-004: kết luận / lý do và mục tiêu phase tiếp theo của phase (Đã kết thúc) ghi thẳng DB.</summary>
    public async Task ConclusionAsync(Guid phaseId, string? conclusion, string? nextPhaseNote)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        DateTimeOffset? at = conclusion is null ? null : ctx.Clock.GetUtcNow();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Conclusion, conclusion)
            .SetProperty(p => p.NextPhaseNote, nextPhaseNote)
            .SetProperty(p => p.ConclusionUpdatedAt, at));
        Assert.Equal(1, rows);
    }
```

`backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs` — thêm các `using`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Auth;
using Coaching.Application.Client.Queries;
using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
```

  và vào thân lớp:

```csharp
    private readonly Dictionary<string, (string Email, string Password)> _logins = new();

    /// <summary>@ADR-f10-chuyen-phase-007: phản hồi thô (JSON) và danh sách kết luận của lần GET /api/client/me/phase-conclusions gần nhất.</summary>
    public string? LastConclusionsJson { get; private set; }

    public IReadOnlyList<MyPhaseConclusionDto> LastConclusions { get; private set; } = [];

    /// <summary>
    /// @BR-f10-chuyen-phase-004: học viên đăng nhập được mang đúng họ tên (StudentApi.Ids[họ tên]) — gọi TRƯỚC khi tạo phase cho học viên đó.
    /// Tạo như AcceptanceContext.CreateStudentAsync (tài khoản có mật khẩu + hồ sơ Student Đã kích hoạt của coach admin).
    /// </summary>
    public async Task EnsureLoginStudentAsync(string fullName)
    {
        if (_logins.ContainsKey(fullName))
            return;
        Assert.False(students.Ids.ContainsKey(fullName), $"Học viên {fullName} đã được tạo mà không có mật khẩu.");
        var email = $"hv-{Guid.NewGuid():N}@acceptance.local";
        const string password = "Student@123";
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var users = sp.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = email, Email = email, FullName = fullName, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, Roles.Student)).Succeeded);
        var db = sp.GetRequiredService<AppDbContext>();
        var adminEmail = Email.Create(AcceptanceContext.AdminEmail);
        var coach = await db.Coaches.SingleAsync(c => c.Email == adminEmail);
        var now = sp.GetRequiredService<IClock>().UtcNow;
        var student = Student.Create(coach.Id, user.Id, fullName, Email.Create(email), now);
        student.Activate(now);
        db.Students.Add(student);
        await db.SaveChangesAsync();
        students.Ids[fullName] = student.Id;
        _logins[fullName] = (email, password);
    }

    public async Task<string> StudentTokenAsync(string fullName)
    {
        await EnsureLoginStudentAsync(fullName);
        var (email, password) = _logins[fullName];
        return (await ctx.LoginOkAsync(email, password, "client")).AccessToken;
    }

    // @ADR-f10-chuyen-phase-007 @BR-f10-chuyen-phase-004
    public async Task MyConclusionsAsync(string fullName)
    {
        var response = await ctx.GetAsync("/api/client/me/phase-conclusions", await StudentTokenAsync(fullName));
        LastConclusionsJson = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, LastConclusionsJson);
        LastConclusions = JsonSerializer.Deserialize<List<MyPhaseConclusionDto>>(LastConclusionsJson, JsonSerializerOptions.Web)!;
    }

    // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007: POST …/end kèm kết luận (null = không gửi) và lý do / mục tiêu phase tiếp theo
    public Task<HttpResponseMessage> EndAsync(string phase, string? conclusion, string? nextPhaseNote = null, string? nextStart = null) =>
        lifecycle.TryEndAsync(phase, nextStart, conclusion: conclusion, nextPhaseNote: nextPhaseNote);

    // @BR-f10-chuyen-phase-006: PUT …/conclusion
    public Task<HttpResponseMessage> ReviseConclusionAsync(string phase, string? conclusion) =>
        ctx.SendJsonAsync(HttpMethod.Put, $"{PhaseApi.Url}/{phases.IdOf(phase)}/conclusion", new { conclusion }, students.AdminToken);
```

`backend/tests/Coaching.Acceptance/Steps/PhaseConclusionSteps.cs`:

```csharp
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 6 — kết thúc kèm kết luận, sửa kết luận, kết luận phía học viên (BR-f10-chuyen-phase-001…007, BR-016 kết thúc sau khi tiếp tục, BR-025).
/// "phase … đã kết thúc", "… đã kết thúc, ngày kết thúc …", "việc kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ" là step F06a.
/// </summary>
[Binding]
public sealed class PhaseConclusionSteps(AcceptanceContext ctx, PhaseApi phases, PhaseLifecycleApi lifecycle, PhaseStateSeeder seeder,
    PhaseChangeApi change)
{
    private const string Q = @"""([^""]*)""";

    private string? _seededNote;
    private string? _coachNote;
    private string? _readPhase;
    private HttpStatusCode? _adminReadStatus;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // ---------- Given ----------

    // @BR-f10-chuyen-phase-004 (tiền đề BR-005, BR-006): học viên đăng nhập được, phase Đã kết thúc hôm nay kèm kết luận
    [Given("^học viên " + Q + " có phase " + Q + " đã kết thúc với kết luận " + Q + "$")]
    public async Task EndedWithConclusion(string student, string phase, string conclusion)
    {
        await change.EnsureLoginStudentAsync(student);
        await seeder.ConclusionAsync(await lifecycle.SeedEndedAsync(student, phase, lifecycle.Today), conclusion, null);
    }

    // @BR-f10-chuyen-phase-005
    [Given("^học viên " + Q + " có phase " + Q + " đã kết thúc với lý do và mục tiêu phase tiếp theo " + Q + "$")]
    public async Task EndedWithNote(string student, string phase, string note)
    {
        await change.EnsureLoginStudentAsync(student);
        await seeder.ConclusionAsync(await lifecycle.SeedEndedAsync(student, phase, lifecycle.Today), PhaseLifecycleApi.DefaultConclusion, note);
        _seededNote = note;
    }

    // @BR-f10-chuyen-phase-006: phase kết thúc trước F10
    [Given("^học viên " + Q + " có phase " + Q + " đã kết thúc ngày " + Q + " chưa có kết luận$")]
    public Task EndedWithoutConclusion(string student, string phase, string endedOn) =>
        lifecycle.SeedEndedAsync(student, phase, Date(endedOn));

    // @BR-f10-chuyen-phase-004
    [Given("^coach đã sửa kết luận phase " + Q + " thành " + Q + "$")]
    public async Task AlreadyRevised(string phase, string conclusion)
    {
        var response = await change.ReviseConclusionAsync(phase, conclusion);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // ---------- When ----------

    // @BR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-002
    [When("^coach kết thúc phase " + Q + " với kết luận " + Q + "$")]
    [When("^coach kết thúc phase " + Q + " với kết luận " + Q + " mà không ghi lý do và mục tiêu phase tiếp theo$")]
    public Task End(string phase, string conclusion) => change.EndAsync(phase, conclusion);

    [When("^coach kết thúc phase " + Q + " mà không có kết luận$")]
    public Task EndWithoutConclusion(string phase) => change.EndAsync(phase, null);

    // @BR-f10-chuyen-phase-003: ngày cụ thể (không phải "today"/"scheduled") cho phase kế tiếp
    [When("^coach kết thúc phase " + Q + " với kết luận " + Q + " và chọn ngày " + Q + " cho phase kế tiếp$")]
    public Task EndWithNextDate(string phase, string conclusion, string date) =>
        change.EndAsync(phase, conclusion, nextStart: Date(date).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    // @BR-f10-chuyen-phase-007
    [When("^coach kết thúc phase " + Q + " với kết luận " + Q + " và lý do, mục tiêu phase tiếp theo " + Q + "$")]
    public Task EndWithNote(string phase, string conclusion, string note) => change.EndAsync(phase, conclusion, note);

    // @BR-f10-chuyen-phase-006
    [When("^coach lưu kết luận phase " + Q + " là " + Q + "$")]
    public Task Revise(string phase, string conclusion) => change.ReviseConclusionAsync(phase, conclusion);

    [When("^coach lưu kết luận phase " + Q + " là nội dung trống$")]
    public Task ReviseBlank(string phase) => change.ReviseConclusionAsync(phase, "   ");

    // @BR-f10-chuyen-phase-004 @ADR-f10-chuyen-phase-007
    [When("^học viên " + Q + " xem tiến độ của mình$")]
    public Task StudentViewsOwn(string student) => change.MyConclusionsAsync(student);

    // @BR-f10-chuyen-phase-004: học viên khác thử đọc phase của A qua API admin (403) và chỉ nhận kết luận của chính mình
    [When("^học viên " + Q + " xem kết luận phase " + Q + " của học viên " + Q + "$")]
    public async Task OtherStudentReads(string reader, string phase, string owner)
    {
        Assert.NotEqual(reader, owner);
        _readPhase = phase;
        _adminReadStatus = (await ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}", await change.StudentTokenAsync(reader))).StatusCode;
        await change.MyConclusionsAsync(reader);
    }

    // @BR-f10-chuyen-phase-005: coach đọc lý do và mục tiêu phase tiếp theo (Task 8 đổi sang màn tổng kết GET …/summary)
    [When("^coach xem tổng kết phase " + Q + "$")]
    public async Task CoachViewsSummary(string phase) => _coachNote = (await phases.GetAsync(phase)).NextPhaseNote;

    // ---------- Then ----------

    // @BR-f10-chuyen-phase-001
    [Then("^việc kết thúc bị từ chối vì phase không đang chạy hay tạm dừng$")]
    public Task RejectedNotLive() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.end_not_running");

    // @BR-f10-chuyen-phase-002
    [Then("^việc kết thúc bị từ chối vì thiếu kết luận$")]
    public Task RejectedNoConclusion() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.conclusion_required");

    // @BR-f10-chuyen-phase-003
    [Then("^phase " + Q + " vẫn đang chạy và chưa có kết luận$")]
    public async Task StillRunningWithoutConclusion(string phase)
    {
        var detail = await phases.GetAsync(phase);
        Assert.Equal(("Running", (string?)null), (detail.Status, detail.Conclusion));
    }

    [Then("^kết luận của phase " + Q + " là " + Q + "$")]
    [Then("^kết luận của phase " + Q + " vẫn là " + Q + "$")]
    public async Task ConclusionIs(string phase, string conclusion) => Assert.Equal(conclusion, (await phases.GetAsync(phase)).Conclusion);

    // @BR-f10-chuyen-phase-007
    [Then("^lý do và mục tiêu phase tiếp theo của phase " + Q + " là " + Q + "$")]
    public async Task NoteIs(string phase, string note) => Assert.Equal(note, (await phases.GetAsync(phase)).NextPhaseNote);

    // @BR-f10-chuyen-phase-004
    [Then("^học viên đó thấy kết luận " + Q + " của phase " + Q + "$")]
    public void StudentSees(string conclusion, string phase) =>
        Assert.Contains(change.LastConclusions, c => c.PhaseName == phase && c.Conclusion == conclusion);

    [Then("^việc xem bị từ chối$")]
    public void ReadRejected()
    {
        Assert.Equal(HttpStatusCode.Forbidden, _adminReadStatus);
        Assert.DoesNotContain(change.LastConclusions, c => c.PhaseName == _readPhase);
    }

    // @BR-f10-chuyen-phase-005
    [Then("^coach thấy lý do và mục tiêu phase tiếp theo " + Q + "$")]
    public void CoachSeesNote(string note) => Assert.Equal(note, _coachNote);

    [Then("^học viên đó không thấy lý do và mục tiêu phase tiếp theo của phase " + Q + "$")]
    public void StudentDoesNotSeeNote(string phase)
    {
        Assert.Contains(change.LastConclusions, c => c.PhaseName == phase);
        Assert.DoesNotContain("nextPhaseNote", change.LastConclusionsJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(_seededNote!, change.LastConclusionsJson!);
    }

    // @BR-f10-chuyen-phase-006: phản hồi PUT …/conclusion vừa gửi
    [Then("^kết luận đó ghi người sửa " + Q + " và thời điểm sửa$")]
    public async Task RevisedBy(string coach)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        var saved = (await ctx.LastResponse.Content.ReadFromJsonAsync<PhaseConclusionDto>())!;
        Assert.Equal(coach, saved.UpdatedBy);
        Assert.NotNull(saved.UpdatedAt);
    }

    [Then("^kết luận đó ghi người sửa " + Q + " và thời điểm sửa ngày " + Q + "$")]
    public async Task RevisedByOn(string coach, string date)
    {
        var saved = (await ctx.LastResponse!.Content.ReadFromJsonAsync<PhaseConclusionDto>())!;
        Assert.Equal((coach, Date(date)), (saved.UpdatedBy, StepText.VietnamDate(saved.UpdatedAt!.Value)));
    }

    [Then("^việc lưu bị từ chối vì thiếu kết luận$")]
    public Task ReviseRejected() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.conclusion_required");
}
```

- [ ] **Step 12: Gỡ tag 17 scenario**

```bash
f=features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
for t in "Kết thúc phase đang tạm dừng" "Không kết thúc được phase chưa chạy hoặc đã kết thúc" "Kết thúc phase kèm kết luận" \
  "Không kết thúc được khi thiếu kết luận" "Kết thúc bị từ chối thì kết luận không được lưu" "Học viên xem kết luận phase đã kết thúc" \
  "Học viên xem bản kết luận đã được coach sửa" "Học viên không xem được kết luận phase của học viên khác" \
  "Coach thấy lý do và mục tiêu phase tiếp theo" "Học viên không nhận được lý do và mục tiêu phase tiếp theo" \
  "Bổ sung kết luận cho phase đã kết thúc chưa có kết luận" "Sửa kết luận phase đã kết thúc" "Không sửa kết luận thành trống" \
  "Kết thúc không ghi lý do và mục tiêu phase tiếp theo" "Lý do và mục tiêu phase tiếp theo được lưu cùng tổng kết" \
  "Phase trước đã tiếp tục rồi kết thúc thì phase đã lên lịch chạy như thường" "Học viên đã kết thúc coaching vẫn kết thúc được phase"; do untag "$f" "$t"; done
grep -c "@chua-lam-f10" "$f"
```
Expected: `4`.

- [ ] **Step 13: Chạy toàn bộ (từng project một) — PASS**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`

Expected: PASS (kịch bản F06a kết thúc phase gửi kết luận mặc định).

- [ ] **Step 14: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Plans/PhaseTransition.cs \
  backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs \
  backend/src/Coaching.Application/Plans/Commands/EndPhase.cs backend/src/Coaching.Application/Plans/Commands/ReviseConclusion.cs \
  backend/src/Coaching.Application/Plans/PhaseErrors.cs backend/src/Coaching.Application/Plans/PhaseChangeDtos.cs backend/src/Coaching.Application/Plans/PhaseDtos.cs \
  backend/src/Coaching.Application/Client/Queries/ListMyPhaseConclusions.cs backend/src/Coaching.Application/DependencyInjection.cs \
  backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs backend/src/Coaching.Api/Controllers/Client/PhaseConclusionsController.cs \
  backend/tests/Coaching.Domain.Tests backend/tests/Coaching.Application.Tests/Plans \
  backend/tests/Coaching.Api.IntegrationTests/Plans backend/tests/Coaching.Acceptance/Support backend/tests/Coaching.Acceptance/Steps/PhaseConclusionSteps.cs \
  features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
git commit -F - <<'MSG'
feat(plans): F10 T6 kết thúc phase kèm kết luận, sửa kết luận, kết luận cho học viên

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
MSG
```

> Trước `git add` thư mục, chạy `git status --short backend/tests` và chắc chỉ có file của task này (không có `bin/`, `obj/`, không có `.kv/`).

---

### Task 7: Dashboard và tiến độ hiểu phase Tạm dừng

**Files:**
- Modify: `backend/src/Coaching.Domain/Tracking/DashboardSnapshot.cs`, `CoachTaskRules.cs`, `PlannedSchedule.cs`, `PhaseProgressCalculator.cs`
- Modify: `backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs`, `backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Tracking/PhasePauseTrackingTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhasePauseTrackingSteps.cs`
- Test (M): `backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs` (`WeeksAsync`)
- Modify: `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` (gỡ 1 tag), `features/theo-doi/dashboard/viec-can-xu-ly.feature` (gỡ 5 tag)

**Interfaces:**
- Consumes: Task 1 `PhaseSnapshot.Timeline`, `PlannedSchedule.LastDayOf(PhaseStatus, PhaseTimeline, …)`; Task 2 `IsLive`, `PhasePause`; Task 3 `PausePeriod`, `PhaseTimeline.Of(…, pauses, openUntil)`, `IsPausedOn`, `Phase.TimelineOn`; `PhaseStateSeeder.PausedAsync/PastPauseAsync`; có sẵn `DashboardApi.Row/Today`, `ProgressApi.ViewAsync`.
- Produces:
  ```csharp
  public sealed record PhaseSnapshot(Guid Id, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn,
      IReadOnlyList<PausePeriod>? Pauses = null) { PhaseTimeline Timeline; DateOnly EndDate; DateOnly? PausedSince; }
  // PlannedSchedule.Fixed(Guid phaseId, DateOnly start, DateOnly lastDay, PlanContent content, IEnumerable<SessionMove> moves, PhaseTimeline? timeline = null)
  // PlannedSchedule.IsPausedOn(DateOnly)
  // CoachTask Ending mang Days = số ngày còn lại
  // Acceptance: PhaseStateSeeder.WeeksAsync(Guid phaseId, int added)
  ```

**Owns:** `@BR-f10-chuyen-phase-023`, `@BR-f10-chuyen-phase-031`, `@BR-f10-chuyen-phase-032`

- [ ] **Step 1: Domain test (đỏ)**

`backend/tests/Coaching.Domain.Tests/Tracking/PhasePauseTrackingTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Coaching.Domain.Tests.Plans;

namespace Coaching.Domain.Tests.Tracking;

public sealed class PhasePauseTrackingTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static StudentSnapshot Student(params PhaseSnapshot[] phases) => new()
    {
        Id = Guid.NewGuid(),
        FullName = "Hoàng Minh Đức",
        Email = "duc@example.com",
        SearchKey = "hoang minh duc duc@example.com",
        CoachingStatus = CoachingStatus.Active,
        AccountStatus = AccountStatus.Activated,
        Phases = phases,
    };

    private static PhaseSnapshot Phase2(PhaseStatus status, int weeks = 4, params PausePeriod[] pauses) =>
        new(Guid.NewGuid(), "Phase 2", status, D(11, 10), weeks, null, pauses);

    /// <summary>Phase 2 (10/11, 4 tuần) chỉ có buổi thứ Sáu, Đang chạy rồi Tạm dừng từ 04/12.</summary>
    private static Phase PausedFridayPhase()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(11, 10), 4, 1, "Phase 2"), ("Full body", 4, 1));
        phase.Publish(D(11, 10), programHasRunning: false, startToday: false);
        phase.Pause(D(12, 4));
        return phase;
    }

    // @BR-f10-chuyen-phase-031: phase Tạm dừng (theo lịch còn 3 ngày, hoặc đã qua ngày kết thúc gốc) không vào "Sắp hết phase" / "Phase quá hạn"; vẫn là
    // phase hiện tại, vị trí "Tạm dừng từ 01/12"
    [Theory]
    [InlineData(12, 4)]
    [InlineData(12, 10)]
    public void BR031_Paused_phase_is_neither_ending_nor_overdue(int month, int day)
    {
        var phase = Phase2(PhaseStatus.Paused, 4, new PausePeriod(D(12, 1), null));

        var tasks = CoachTaskRules.Evaluate(Student(phase), D(month, day));

        Assert.DoesNotContain(tasks.Tasks, t => t.Kind is CoachTaskKind.Ending or CoachTaskKind.Overdue);
        Assert.Same(phase, tasks.CurrentPhase);
        Assert.Equal(new PhasePosition(PositionKind.Paused, Date: D(12, 1)), tasks.Position);
    }

    // @BR-f10-chuyen-phase-032: gia hạn tới 14/12, hôm nay 08/12 → "Sắp hết phase" còn 6 ngày
    [Fact]
    public void BR032_Days_left_follow_the_extended_end()
    {
        var tasks = CoachTaskRules.Evaluate(Student(Phase2(PhaseStatus.Running, 5)), D(12, 8));

        Assert.Equal(6, Assert.Single(tasks.Tasks, t => t.Kind == CoachTaskKind.Ending).Days);
    }

    // @BR-f10-chuyen-phase-031 @BR-f10-chuyen-phase-032: đã dừng 5 ngày (kết thúc 12/12), hôm nay 10/12 → còn 2 ngày, không quá hạn; hôm nay 07/12 → còn 5
    [Theory]
    [InlineData(10, 2)]
    [InlineData(7, 5)]
    public void BR032_Days_left_follow_the_end_moved_by_pauses(int day, int left)
    {
        var phase = Phase2(PhaseStatus.Running, 4, new PausePeriod(D(11, 17), D(11, 22)));

        var tasks = CoachTaskRules.Evaluate(Student(phase), D(12, day));

        Assert.Equal(D(12, 12), phase.EndDate);
        Assert.Equal(left, Assert.Single(tasks.Tasks, t => t.Kind == CoachTaskKind.Ending).Days);
        Assert.DoesNotContain(tasks.Tasks, t => t.Kind == CoachTaskKind.Overdue);
    }

    // @BR-f10-chuyen-phase-023: phase dừng từ 04/12, hôm nay 09/12 → lịch dự kiến không có buổi nào trong 04/12–08/12 (buổi thứ Sáu 04/12 không bị tính),
    // không theo dõi chỉ số ngày dừng; tiến độ tuần 4 không có buổi dự kiến
    [Fact]
    public void BR023_Paused_days_have_no_planned_session()
    {
        var phase = PausedFridayPhase();

        var schedule = PlannedSchedule.Of(phase, [], D(12, 9));
        var progress = PhaseProgressCalculator.Calculate(phase, [], [], [], D(12, 9));

        Assert.Empty(schedule.Sessions(D(12, 4), D(12, 8)));
        Assert.True(schedule.IsPausedOn(D(12, 5)));
        Assert.Equal(CheckInMetric.None, schedule.DailyMetricsOn(D(12, 5)));
        Assert.Equal(new[] { 1, 1, 1, 0 }, progress.Weeks.Select(w => w.Sessions.Planned));
        Assert.Equal((D(12, 1), D(12, 12)), (progress.Weeks[3].From, progress.Weeks[3].To));
    }
}
```

- [ ] **Step 2: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhasePauseTrackingTests"`
Expected: FAIL — biên dịch: `PhaseSnapshot` chưa có tham số `Pauses`, `PlannedSchedule.IsPausedOn` chưa có.

- [ ] **Step 3: Domain — snapshot có khoảng dừng, việc cần xử lý, lịch dự kiến, tiến độ**

`backend/src/Coaching.Domain/Tracking/DashboardSnapshot.cs` — thay record `PhaseSnapshot` (bản Task 1) bằng:

```csharp
/// <summary>
/// @ADR-f08-dashboard-tien-do-004: một phase trong snapshot dashboard — chỉ cột Phases (+ khoảng tạm dừng của phase sống — @ADR-f10-chuyen-phase-002),
/// không nạp nội dung.
/// </summary>
public sealed record PhaseSnapshot(Guid Id, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn,
    IReadOnlyList<PausePeriod>? Pauses = null)
{
    /// <summary>@ADR-f10-chuyen-phase-002: lịch phase — một nguồn với Phase (khoảng đang mở chưa tính ngày nào).</summary>
    public PhaseTimeline Timeline => PhaseTimeline.Of(StartDate, Weeks, Pauses ?? []);

    /// <summary>@BR-f10-chuyen-phase-032: ngày kết thúc dự kiến sau mọi lần gia hạn và tạm dừng.</summary>
    public DateOnly EndDate => Timeline.EndDate;

    /// <summary>@BR-f10-chuyen-phase-031: ngày tạm dừng của khoảng đang mở; null = không tạm dừng.</summary>
    public DateOnly? PausedSince => Pauses?.FirstOrDefault(p => p.Until is null)?.From;
}
```

`backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs`:
- Thay `var running = phases.FirstOrDefault(p => p.Status == PhaseStatus.Running);` bằng

```csharp
        // @BR-f10-chuyen-phase-031: "Sắp hết phase" / "Phase quá hạn" / thiếu log chỉ xét phase Đang chạy — phase Tạm dừng không vào các nhóm này
        var running = phases.FirstOrDefault(p => p.Status == PhaseStatus.Running);
```

- Thay

```csharp
            // @BR-f08-dashboard-tien-do-001: còn 0…7 ngày (kể cả học viên Tạm dừng)
            else if (daysLeft <= EndingWindowDays)
                tasks.Add(new CoachTask(CoachTaskKind.Ending));
```

bằng

```csharp
            // @BR-f08-dashboard-tien-do-001: còn 0…7 ngày (kể cả học viên Tạm dừng). @BR-f10-chuyen-phase-032: số ngày còn lại theo ngày kết thúc dự kiến
            // sau mọi lần gia hạn và tạm dừng (PhaseSnapshot.EndDate)
            else if (daysLeft <= EndingWindowDays)
                tasks.Add(new CoachTask(CoachTaskKind.Ending, Days: daysLeft));
```

- Thay method `CurrentPhase`:

```csharp
    /// <summary>
    /// @BR-f08-dashboard-tien-do-017 (BR-f08-dashboard-tien-do-013) @BR-f10-chuyen-phase-031: phase sống (Đang chạy hoặc Tạm dừng), nếu không có thì Nháp/Đã
    /// lên lịch bắt đầu sớm nhất.
    /// </summary>
    public static PhaseSnapshot? CurrentPhase(IReadOnlyList<PhaseSnapshot> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        return phases.FirstOrDefault(p => p.Status.IsLive())
            ?? phases.Where(IsUpcoming).OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault();
    }
```

- Trong `PositionOf` ngay sau `if (current is null) return new PhasePosition(PositionKind.None);` thêm:

```csharp
        // @BR-f10-chuyen-phase-031: phase Tạm dừng → "Tạm dừng từ dd/MM" (ngày tạm dừng phase — cùng câu với học viên tạm dừng coaching); không tính tuần
        if (current.Status == PhaseStatus.Paused)
            return new PhasePosition(PositionKind.Paused, Date: current.PausedSince);
```

`backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs`:
- Thay khối field + constructor:

```csharp
    private readonly Func<DateOnly, PlanContent> _contentOn;
    private readonly IReadOnlyList<SessionMove> _moves;

    private PlannedSchedule(DateOnly start, DateOnly lastDay, Func<DateOnly, PlanContent> contentOn, IEnumerable<SessionMove> moves)
    {
        Start = start;
        LastDay = lastDay;
        _contentOn = contentOn;
        _moves = moves.ToList();
    }
```

bằng

```csharp
    private readonly Func<DateOnly, PlanContent> _contentOn;
    private readonly IReadOnlyList<SessionMove> _moves;
    private readonly PhaseTimeline? _timeline;

    private PlannedSchedule(DateOnly start, DateOnly lastDay, Func<DateOnly, PlanContent> contentOn, IEnumerable<SessionMove> moves,
        PhaseTimeline? timeline)
    {
        Start = start;
        LastDay = lastDay;
        _contentOn = contentOn;
        _moves = moves.ToList();
        _timeline = timeline; // @ADR-f10-chuyen-phase-002: null = không có ngày dừng (ngày tập = ngày lịch)
    }
```

- Trong overload `LastDayOf(PhaseStatus status, PhaseTimeline timeline, …)` thay `PhaseStatus.Running => today > planned ? today : planned,` bằng

```csharp
            // @BR-f10-chuyen-phase-023: phase Tạm dừng giữ các ngày tới hôm nay như phase Đang chạy (ngày dừng bị loại ở SessionOn)
            PhaseStatus.Running or PhaseStatus.Paused => today > planned ? today : planned,
```

- Thay method `Of`:

```csharp
    /// <summary>
    /// @BR-f08-dashboard-tien-do-019: lịch theo phiên bản có hiệu lực từng ngày; phase chưa có phiên bản → nội dung hiện tại. @ADR-f10-chuyen-phase-002: ngày
    /// dừng (khoảng đang mở tính tới hôm qua) không có buổi, buổi theo thứ của ngày "theo lịch gốc".
    /// </summary>
    public static PlannedSchedule Of(Phase phase, IEnumerable<SessionMove> moves, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(moves);
        var current = PlanContent.Of(phase);
        var timeline = phase.TimelineOn(today);
        return new PlannedSchedule(phase.StartDate, LastDayOf(phase.Status, timeline, phase.EndedOn, today),
            day => phase.VersionOn(day) is { } version ? PlanContent.Of(version.Content) : current,
            moves.Where(m => m.PhaseId == phase.Id), timeline);
    }
```

- Thay method `Fixed`:

```csharp
    /// <summary>
    /// @ADR-f08-dashboard-tien-do-004: một nội dung cho mọi ngày — dashboard dùng khi không có phiên bản nào hiệu lực trong (hôm kia, hôm nay]. @ADR-f10-chuyen-phase-002:
    /// <paramref name="timeline"/> có khoảng dừng của phase (null = không có).
    /// </summary>
    public static PlannedSchedule Fixed(Guid phaseId, DateOnly start, DateOnly lastDay, PlanContent content, IEnumerable<SessionMove> moves,
        PhaseTimeline? timeline = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(moves);
        return new PlannedSchedule(start, lastDay, _ => content, moves.Where(m => m.PhaseId == phaseId), timeline);
    }

    /// <summary>@BR-f10-chuyen-phase-023: ngày phase đang / đã tạm dừng — không có buổi dự kiến, không theo dõi chỉ số.</summary>
    public bool IsPausedOn(DateOnly day) => _timeline?.IsPausedOn(day) ?? false;
```

- Thay method `DailyMetricsOn`:

```csharp
    /// <summary>@BR-f08-dashboard-tien-do-006: chỉ số hằng ngày (trừ vòng eo — hằng tuần) theo dõi vào ngày đó; ngày ngoài phase hoặc ngày dừng → None.</summary>
    public CheckInMetric DailyMetricsOn(DateOnly day) =>
        Contains(day) && !IsPausedOn(day)
            ? CheckInMetrics.Order
                .Where(m => ContentOn(day).Metrics.HasFlag(m) && CheckInMetrics.FrequencyOf(m) == CheckInFrequency.Daily)
                .Aggregate(CheckInMetric.None, (all, m) => all | m)
            : CheckInMetric.None;
```

- Thay method riêng `SessionOn`:

```csharp
    // @BR-f10-chuyen-phase-021 @BR-f10-chuyen-phase-023: ngày dừng không có buổi; buổi theo thứ của ngày "theo lịch gốc" (lùi theo số ngày đã dừng)
    private string? SessionOn(DateOnly day)
    {
        if (IsPausedOn(day))
            return null;
        var weekday = PhaseSession.WeekdayOf(_timeline?.ScheduleDateOf(day) ?? day);
        return ContentOn(day).Sessions.FirstOrDefault(s => s.Weekday == weekday)?.Name;
    }
```

`backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs` — thay `if (phase.Status is PhaseStatus.Running or PhaseStatus.Ended)` bằng `if (phase.Status is PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended) // @BR-f10-chuyen-phase-023`, và thay `var timeline = phase.Timeline; // @ADR-f10-chuyen-phase-002` bằng `var timeline = phase.TimelineOn(today); // @ADR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-021: tuần có ngày dừng vẫn đủ 7 ngày tập`.

`backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs` — trong `ProgressOfAsync` thay

```csharp
        if (phase.Status is not (PhaseStatus.Running or PhaseStatus.Ended))
            return PhaseProgressCalculator.Calculate(phase, [], [], [], today);
        var lastDay = PlannedSchedule.LastDayOf(phase.Status, phase.Timeline, phase.EndedOn, today);
```

bằng

```csharp
        // @BR-f10-chuyen-phase-023: phase Tạm dừng vẫn có tiến độ (ngày dừng không có buổi dự kiến)
        if (phase.Status is not (PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended))
            return PhaseProgressCalculator.Calculate(phase, [], [], [], today);
        var lastDay = PlannedSchedule.LastDayOf(phase.Status, phase.TimelineOn(today), phase.EndedOn, today);
```

`backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs`:
- Ngay sau truy vấn `// 3. phase — chỉ dòng Phases` (sau `.ToListAsync(ct);` của `phases`) thêm:

```csharp

        // 3b. @ADR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-032: khoảng tạm dừng của phase sống — MỘT truy vấn cho mọi học viên (NFR-f08-dashboard-tien-do-001)
        var phasePauses = (await (from pause in db.Set<PhasePause>().AsNoTracking()
                                  join p in db.Phases on pause.PhaseId equals p.Id
                                  where p.CoachId == coachId && (p.Status == PhaseStatus.Running || p.Status == PhaseStatus.Paused)
                                  select new { pause.PhaseId, pause.PausedOn, pause.ResumedOn })
                .ToListAsync(ct))
            .ToLookup(x => x.PhaseId, x => new PausePeriod(x.PausedOn, x.ResumedOn));
```

- Thay `Phases = own.Select(p => p.ToSnapshot()).ToList(),` bằng `Phases = own.Select(p => p.ToSnapshot(phasePauses[p.Id].ToList())).ToList(),`
- Thay `RunningSchedule = running is null ? null : ScheduleOf(running, templates, versioned, moves, today),` bằng `RunningSchedule = running is null ? null : ScheduleOf(running, templates, versioned, moves, phasePauses[running.Id].ToList(), today),`
- Thay method `ScheduleOf`:

```csharp
    /// <summary>
    /// @ADR-f08-dashboard-tien-do-003 @ADR-f08-dashboard-tien-do-004: aggregate (phiên bản từng ngày) khi có phiên bản mới trong cửa sổ, ngược lại lịch cố định
    /// từ bảng. @ADR-f10-chuyen-phase-002: lịch cố định mang khoảng dừng của phase (ngày dừng không có buổi).
    /// </summary>
    private static PlannedSchedule ScheduleOf(PhaseRow running, ILookup<Guid, WeeklySession> templates, IReadOnlyDictionary<Guid, Phase> versioned,
        ILookup<Guid, SessionMove> moves, IReadOnlyList<PausePeriod> pauses, DateOnly today)
    {
        if (versioned.TryGetValue(running.Id, out var aggregate))
            return PlannedSchedule.Of(aggregate, moves[running.Id], today);
        var timeline = PhaseTimeline.Of(running.StartDate, running.Weeks, pauses, today);
        return PlannedSchedule.Fixed(running.Id, running.StartDate,
            PlannedSchedule.LastDayOf(running.Status, timeline, running.EndedOn, today),
            new PlanContent(templates[running.Id].ToList(), running.CheckInMetrics, ActivityTargets.Empty), moves[running.Id], timeline);
    }
```

- Trong record `PhaseRow` thay `public PhaseSnapshot ToSnapshot() => new(Id, Name, Status, StartDate, Weeks, EndedOn);` bằng

```csharp
        public PhaseSnapshot ToSnapshot(IReadOnlyList<PausePeriod> pauses) => new(Id, Name, Status, StartDate, Weeks, EndedOn, pauses);
```

- [ ] **Step 4: Chạy Domain test + bộ Tracking — PASS**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~Tracking"`
Expected: PASS (test F08 dựng `PhaseSnapshot` 6 tham số vẫn chạy — `Pauses` mặc định null; `CoachTaskRulesPhaseTests` / `CoachTaskRulesTrackingTests` chỉ so `Kind` nên việc Ending có thêm `Days` không làm đỏ; frontend `dashboard.models.ts` ghép "Sắp hết phase" không dùng `days`).

- [ ] **Step 5: Acceptance — seeder gia hạn, `PhasePauseTrackingSteps`**

`backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs` — thêm method:

```csharp
    /// <summary>F10 @BR-f10-chuyen-phase-032: phase đã được gia hạn <paramref name="added"/> tuần (ghi thẳng Weeks, không ghi lịch sử).</summary>
    public async Task WeeksAsync(Guid phaseId, int added)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Weeks, p => p.Weeks + added));
        Assert.Equal(1, rows);
    }
```

`backend/tests/Coaching.Acceptance/Steps/PhasePauseTrackingSteps.cs`:

```csharp
using Coaching.Acceptance.Support;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 7 — phase Tạm dừng / đã lùi trong việc cần xử lý (BR-f10-chuyen-phase-031, 032) và tiến độ (BR-023). "Phase đó" = phase dựng bởi
/// `học viên "…" có phase đang chạy từ "…", N tuần` của F08 (PhaseApi.CurrentPhase).
/// </summary>
[Binding]
public sealed class PhasePauseTrackingSteps(PhaseApi phases, PhaseStateSeeder seeder, DashboardApi dashboard, ProgressApi progress)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // ---------- Given (dashboard) ----------

    // @BR-f10-chuyen-phase-031
    [Given("^phase đó đã tạm dừng từ " + Q + "$")]
    public Task ThatPausedFrom(string from) => seeder.PausedAsync(phases.IdOf(phases.Phase), Date(from));

    // @BR-f10-chuyen-phase-032: khoảng dừng đã đóng N ngày từ ngày đầu tuần 2
    [Given("^phase đó đã từng tạm dừng " + @"(\d+)" + " ngày, ngày kết thúc dự kiến " + Q + "$")]
    public async Task ThatPausedBefore(int days, string end)
    {
        var detail = await phases.GetAsync(phases.Phase);
        await seeder.PastPauseAsync(detail.Id, detail.StartDate.AddDays(7), days);
        Assert.Equal(Date(end), (await phases.GetAsync(phases.Phase)).EndDate);
    }

    // @BR-f10-chuyen-phase-032
    [Given("^phase đó đã được gia hạn " + @"(\d+)" + " tuần, ngày kết thúc dự kiến " + Q + "$")]
    public async Task ThatExtended(int weeks, string end)
    {
        await seeder.WeeksAsync(phases.IdOf(phases.Phase), weeks);
        Assert.Equal(Date(end), (await phases.GetAsync(phases.Phase)).EndDate);
    }

    // ---------- tiến độ ----------

    // @BR-f10-chuyen-phase-023
    [When("^coach xem tiến độ phase " + Q + "$")]
    public Task ViewProgress(string phase) => progress.ViewAsync(phase, phases.Student);

    // @BR-f10-chuyen-phase-023: với mọi tuần chạm khoảng [từ, đến], số buổi dự kiến (tới hôm qua) = số ngày có buổi theo lịch tuần NGOÀI khoảng đó → không
    // buổi nào trong khoảng bị coi là dự kiến (nên không thể bị tính bỏ lỡ)
    [Then("^tiến độ phase " + Q + " không có buổi bỏ lỡ nào trong " + Q + " đến " + Q + "$")]
    public async Task NoMissedSessionsIn(string phase, string from, string to)
    {
        var detail = await phases.GetAsync(phase);
        var weekdays = detail.Sessions.Where(s => s.Weekday is not null).Select(s => s.Weekday!.Value).ToHashSet();
        var yesterday = progress.Today.AddDays(-1);
        var (lo, hi) = (Date(from), Date(to));
        var touched = progress.Last!.Weeks.Where(w => w.From <= hi && w.To >= lo).ToList();
        Assert.NotEmpty(touched);
        foreach (var week in touched)
        {
            var expected = 0;
            for (var day = week.From; day <= (week.To < yesterday ? week.To : yesterday); day = day.AddDays(1))
            {
                if ((day < lo || day > hi) && weekdays.Contains(PhaseSession.WeekdayOf(day)))
                    expected++;
            }
            Assert.Equal(expected, week.Sessions.Planned);
        }
    }

    // ---------- Then (dashboard) ----------

    // @BR-f10-chuyen-phase-032
    [Then("^việc sắp hết phase của học viên " + Q + " nêu còn " + Q + " ngày$")]
    public void EndingDays(string student, string days) =>
        Assert.Equal(int.Parse(days, System.Globalization.CultureInfo.InvariantCulture),
            Assert.Single(dashboard.Row(student).Tasks, t => t.Kind == "ending").Days);
}
```

- [ ] **Step 6: Gỡ tag**

```bash
untag features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature "Tiến độ không đếm buổi trong lúc tạm dừng là bỏ lỡ"
f=features/theo-doi/dashboard/viec-can-xu-ly.feature
for t in "Phase đang tạm dừng không thuộc nhóm sắp hết phase" "Phase tạm dừng qua ngày kết thúc dự kiến gốc không thuộc nhóm phase quá hạn" \
  "Phase đã tiếp tục và còn 5 ngày thuộc nhóm sắp hết phase" "Phase đã gia hạn tính ngày còn lại theo ngày kết thúc mới" \
  "Phase đã tạm dừng chưa bị coi là quá hạn trước ngày kết thúc đã lùi"; do untag "$f" "$t"; done
grep -c "@chua-lam-f10" features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature "$f"
```
Expected: `tong-ket-chuyen-phase.feature:3`, `viec-can-xu-ly.feature:0`.

- [ ] **Step 7: Chạy toàn bộ (từng project một) — PASS**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Tracking"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`

Expected: PASS (NFR-f08-dashboard-tien-do-001: số truy vấn dashboard vẫn như nhau cho 5 và 50 học viên — thêm đúng một truy vấn cố định).

- [ ] **Step 8: Commit**

```bash
git add backend/src/Coaching.Domain/Tracking/DashboardSnapshot.cs backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs \
  backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs \
  backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs \
  backend/tests/Coaching.Domain.Tests/Tracking backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs \
  backend/tests/Coaching.Acceptance/Steps/PhasePauseTrackingSteps.cs \
  features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature features/theo-doi/dashboard/viec-can-xu-ly.feature
git commit -F - <<'MSG'
feat(tracking): F10 T7 dashboard và tiến độ hiểu phase tạm dừng, gia hạn

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
MSG
```

---

### Task 8: Kết quả so với chỉ tiêu — `PhaseResultEvaluator`, `ActivityTarget.IsMetBy`, `GET …/summary`

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/ActivityTarget.cs` (`IsMetBy`)
- Create: `backend/src/Coaching.Domain/Tracking/PhaseResultEvaluator.cs`
- Create: `backend/src/Coaching.Application/Tracking/PhaseProgressLoader.cs`, `backend/src/Coaching.Application/Plans/PhaseSummaryDtos.cs`, `backend/src/Coaching.Application/Plans/Queries/GetPhaseSummary.cs`
- Modify: `backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`, `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Tracking/PhaseResultEvaluatorTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSummaryApiTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseSummarySteps.cs`
- Test (M): `backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs` (`SummaryAsync`), `PhaseStateSeeder.cs` (chỉ tiêu, đếm check-in), `backend/tests/Coaching.Acceptance/Steps/PhaseConclusionSteps.cs` (bước "coach xem tổng kết phase" đọc `…/summary`)
- Modify: `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` (gỡ 3 tag cuối)

**Interfaces:**
- Consumes: F08 `PhaseProgressCalculator.Calculate`, `PhaseProgress`, `PhaseSummary`, `WeekProgress`, `MetricProgress`, `MetricTarget`, `SessionCount`, `TrackedMetrics.Code`, `ITrackingRepository`, `TargetDto.Of`; Task 2 `IPhaseHistoryReader` (+ trường F10); Task 3 `Phase.TimelineOn`; Task 6 `PhaseConclusionDto`, `Phase.Conclusion/NextPhaseNote/ConclusionUpdatedAt/ConclusionUpdatedByUserId`; Task 7 `PlannedSchedule.LastDayOf` cho Paused.
- Produces:
  ```csharp
  // Domain
  // ActivityTarget: public bool IsMetBy(decimal value)
  public enum PhaseVerdict { Met, NotMet, NotEvaluated, NoData }
  public sealed record PhaseResult(TrackedMetric? Metric, MetricTarget Target, decimal? Start, decimal? End, SessionCount? Sessions, PhaseVerdict Verdict);
  public static class PhaseResultEvaluator { public static IReadOnlyList<PhaseResult> Evaluate(PhaseProgress progress); }
  // Application
  internal static class PhaseProgressLoader { static Task<PhaseProgress> LoadAsync(ITrackingRepository, Phase, DateOnly today, CancellationToken); }
  public sealed record PhaseResultDto(string Metric, TargetDto? Target, string? TargetText, decimal? Start, decimal? End, int? Planned, int? Completed, string Verdict);
  public sealed record NextPhaseSummaryDto(Guid Id, string Name, string Status, DateOnly StartDate, int Weeks, int SessionsPerWeek);
  public sealed record PhaseSummaryDto(Guid Id, Guid StudentId, string StudentName, string CoachingStatus, string Name, string Status, string Version,
      DateOnly Today, DateOnly StartDate, DateOnly EndDate, int Weeks, int? WeekOf, DateOnly? PausedSince, DateOnly? EndedOn,
      IReadOnlyList<PhaseResultDto> Results, PhaseConclusionDto? Conclusion, string? NextPhaseNote, NextPhaseSummaryDto? NextPhase,
      IReadOnlyList<PhaseHistoryItemDto> History);   // namespace Coaching.Application.Plans
  public sealed class GetPhaseSummaryHandler { Task<Result<PhaseSummaryDto>> HandleAsync(Guid id, CancellationToken ct = default); }
  // API: GET /api/admin/phases/{id}/summary
  // Acceptance: PhaseChangeApi.SummaryAsync(string) / LastSummary; PhaseStateSeeder.SleepTargetAsync, WeightTargetAsync, CheckInCountAsync
  ```

**Owns:** `@BR-f10-chuyen-phase-027`, `@BR-f10-chuyen-phase-028`, `@ADR-f10-chuyen-phase-006`

- [ ] **Step 1: Domain test đánh giá kết quả (đỏ)**

`backend/tests/Coaching.Domain.Tests/Tracking/PhaseResultEvaluatorTests.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

public sealed class PhaseResultEvaluatorTests
{
    private static readonly MetricTarget SleepFrom7 = new(new ActivityTarget(TargetKind.AtLeast, 7, null), null);

    private static WeekProgress Week(int number, SessionCount sessions, params MetricProgress[] metrics)
    {
        var from = new DateOnly(2026, 11, 10).AddDays(7 * (number - 1));
        return new WeekProgress(number, from, from.AddDays(6), false, 7, sessions, metrics, []);
    }

    private static PhaseProgress Progress(SessionCount sessions, MetricProgress[] averages, params WeekProgress[] weeks) =>
        new(weeks, new PhaseSummary(weeks.Length, 7 * weeks.Length, sessions, averages, []));

    // @BR-f10-chuyen-phase-027 @ADR-f10-chuyen-phase-006: ngủ chỉ tiêu từ 7 giờ — đầu phase = TB tuần 1 (6,5), cuối phase = TB tuần cuối có số liệu (6,7),
    // TB cả phase 6,56 không đạt → Chưa đạt
    [Fact]
    public void BR027_Sleep_below_target_is_not_met()
    {
        var progress = Progress(new SessionCount(15, 15),
            [new MetricProgress(TrackedMetric.Sleep, SleepFrom7, 6.56m, 10)],
            Week(1, new SessionCount(5, 5), new MetricProgress(TrackedMetric.Sleep, SleepFrom7, 6.5m, 7)),
            Week(2, new SessionCount(5, 5), new MetricProgress(TrackedMetric.Sleep, SleepFrom7, null, 0)),
            Week(3, new SessionCount(5, 5), new MetricProgress(TrackedMetric.Sleep, SleepFrom7, 6.7m, 3)));

        var sleep = Assert.Single(PhaseResultEvaluator.Evaluate(progress), r => r.Metric == TrackedMetric.Sleep);

        Assert.Equal((6.5m, 6.7m, PhaseVerdict.NotMet), (sleep.Start, sleep.End, sleep.Verdict));
    }

    // @BR-f10-chuyen-phase-027: buổi hoàn thành theo cùng số liệu tiến độ — hoàn thành ≥ dự kiến → Đạt; 19/20 → Chưa đạt
    [Theory]
    [InlineData(20, 20, PhaseVerdict.Met)]
    [InlineData(20, 21, PhaseVerdict.Met)]
    [InlineData(20, 19, PhaseVerdict.NotMet)]
    public void BR027_Completed_sessions_follow_the_progress_counts(int planned, int completed, PhaseVerdict verdict)
    {
        var row = Assert.Single(PhaseResultEvaluator.Evaluate(Progress(new SessionCount(planned, completed), [])), r => r.Metric is null);

        Assert.Equal((new SessionCount(planned, completed), verdict), (row.Sessions, row.Verdict));
    }

    // @BR-f10-chuyen-phase-028 @ADR-f10-chuyen-phase-006: chưa có số liệu → Chưa có số liệu; cân nặng / vòng eo / tuân thủ có số liệu → không tự chấm
    [Fact]
    public void BR028_Metrics_without_data_and_coach_judged_metrics()
    {
        var weight = new MetricTarget(null, "Giảm 0,5–1 kg");
        var progress = Progress(new SessionCount(0, 0),
            [
                new MetricProgress(TrackedMetric.Weight, weight, null, 0),
                new MetricProgress(TrackedMetric.Waist, MetricTarget.None, 70m, 2),
                new MetricProgress(TrackedMetric.Steps, new MetricTarget(new ActivityTarget(TargetKind.Range, 8000, 10000), null), 9200m, 10),
            ],
            Week(1, new SessionCount(0, 0)));

        var results = PhaseResultEvaluator.Evaluate(progress);

        Assert.Equal(new[] { TrackedMetric.Weight, TrackedMetric.Waist, TrackedMetric.Steps, (TrackedMetric?)null },
            results.Select(r => r.Metric)); // thứ tự prototype: Cân nặng, Vòng eo, Bước, Buổi hoàn thành, Ngủ
        Assert.Equal(new[] { PhaseVerdict.NoData, PhaseVerdict.NotEvaluated, PhaseVerdict.Met, PhaseVerdict.NoData },
            results.Select(r => r.Verdict));
    }

    // @ADR-f10-chuyen-phase-006: trung bình thoả chỉ tiêu — một số / "từ": từ giá trị đó trở lên; khoảng: trong khoảng
    [Theory]
    [InlineData(TargetKind.Exact, 10000, null, 10400, true)]
    [InlineData(TargetKind.Exact, 10000, null, 9999, false)]
    [InlineData(TargetKind.AtLeast, 7, null, 7, true)]
    [InlineData(TargetKind.AtLeast, 7, null, 6.9, false)]
    [InlineData(TargetKind.Range, 7, 9, 8, true)]
    [InlineData(TargetKind.Range, 7, 9, 9.1, false)]
    [InlineData(TargetKind.Range, 7, 9, 6.9, false)]
    public void ADR006_Activity_target_is_met_by_an_average(TargetKind kind, double from, double? to, double value, bool met) =>
        Assert.Equal(met, new ActivityTarget(kind, (decimal)from, (decimal?)to).IsMetBy((decimal)value));
}
```

- [ ] **Step 2: Chạy — FAIL**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseResultEvaluatorTests"`
Expected: FAIL — biên dịch: `PhaseResultEvaluator`, `PhaseVerdict`, `ActivityTarget.IsMetBy` chưa có.

- [ ] **Step 3: Domain — `IsMetBy`, `PhaseResultEvaluator`**

`backend/src/Coaching.Domain/Plans/ActivityTarget.cs` — thêm vào thân record (sau method `Create`):

```csharp

    /// <summary>
    /// @ADR-f10-chuyen-phase-006: trung bình cả phase thoả chỉ tiêu — một số (Exact) và "từ" (AtLeast): từ <see cref="From"/> trở lên; khoảng (Range):
    /// trong [<see cref="From"/>, <see cref="To"/>].
    /// </summary>
    public bool IsMetBy(decimal value) => Kind switch
    {
        TargetKind.Range => value >= From && (To is not { } to || value <= to),
        _ => value >= From,
    };
```

`backend/src/Coaching.Domain/Tracking/PhaseResultEvaluator.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>@BR-f10-chuyen-phase-027 @BR-f10-chuyen-phase-028: đánh giá một chỉ tiêu trên màn tổng kết.</summary>
public enum PhaseVerdict
{
    Met,
    NotMet,
    NotEvaluated,
    NoData,
}

/// <summary>
/// Một dòng "Kết quả so với chỉ tiêu": <see cref="Metric"/> null = dòng "Buổi hoàn thành" (<see cref="Sessions"/> = dự kiến / hoàn thành); chỉ số
/// check-in có đầu phase (TB tuần 1) và cuối phase (TB tuần cuối có số liệu).
/// </summary>
public sealed record PhaseResult(TrackedMetric? Metric, MetricTarget Target, decimal? Start, decimal? End, SessionCount? Sessions, PhaseVerdict Verdict);

/// <summary>
/// @ADR-f10-chuyen-phase-006 @BR-f10-chuyen-phase-027: Đạt / Chưa đạt tính từ CÙNG kết quả PhaseProgressCalculator của tiến độ F08 (số liệu khớp tab tiến
/// độ): bước, ngủ → trung bình cả phase thoả chỉ tiêu; buổi → hoàn thành ≥ dự kiến; cân nặng, vòng eo, tuân thủ → không tự chấm; không số liệu → "Chưa có
/// số liệu" (@BR-f10-chuyen-phase-028, không chặn kết thúc). Chỉ dùng cho màn tổng kết — tab tiến độ F08 vẫn không có nhãn đánh giá.
/// </summary>
public static class PhaseResultEvaluator
{
    // thứ tự dòng theo prototype AdChuyenPhase: Cân nặng, Vòng eo, Bước, Buổi hoàn thành, Ngủ (tuân thủ suy ra ở cuối)
    private static readonly TrackedMetric?[] Order =
    [
        TrackedMetric.Weight, TrackedMetric.Waist, TrackedMetric.Steps, null, TrackedMetric.Sleep, TrackedMetric.TrainingAdherence,
        TrackedMetric.DietAdherence,
    ];

    public static IReadOnlyList<PhaseResult> Evaluate(PhaseProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var rows = progress.Summary.Averages
            .Select(average => new PhaseResult(average.Metric, average.Target,
                FirstWithData(progress.Weeks.Take(1), average.Metric),
                FirstWithData(progress.Weeks.Reverse(), average.Metric),
                null, VerdictOf(average)))
            .ToList();
        var sessions = progress.Summary.Sessions;
        rows.Add(new PhaseResult(null, MetricTarget.None, null, null, sessions,
            sessions.Planned == 0 ? PhaseVerdict.NoData
            : sessions.Completed >= sessions.Planned ? PhaseVerdict.Met
            : PhaseVerdict.NotMet));
        return rows.OrderBy(r => Array.IndexOf(Order, r.Metric)).ToList();
    }

    // OQ-01 tech-design (PO 13/12): đầu phase = TB tuần 1; cuối phase = TB tuần cuối có số liệu
    private static decimal? FirstWithData(IEnumerable<WeekProgress> weeks, TrackedMetric metric) =>
        weeks.Select(w => w.Metrics.FirstOrDefault(m => m.Metric == metric)).FirstOrDefault(m => m is { Days: > 0 })?.Average;

    private static PhaseVerdict VerdictOf(MetricProgress average)
    {
        if (average.Average is not { } value || average.Days == 0)
            return PhaseVerdict.NoData;
        return average.Metric is TrackedMetric.Steps or TrackedMetric.Sleep && average.Target.Range is { } target
            ? target.IsMetBy(value) ? PhaseVerdict.Met : PhaseVerdict.NotMet
            : PhaseVerdict.NotEvaluated;
    }
}
```

- [ ] **Step 4: Chạy Domain test — PASS**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseResultEvaluatorTests"`
Expected: PASS.

- [ ] **Step 5: Integration test `GET …/summary` (đỏ)**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSummaryApiTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseSummaryApiTests(ApiFactory factory)
{
    // @BR-f10-chuyen-phase-027 @BR-f10-chuyen-phase-028 @ADR-f10-chuyen-phase-006: phase Tạm dừng chưa có check-in — dòng chỉ tiêu theo chỉ số phase theo dõi
    // (mặc định cân nặng, bước, ngủ, tuân thủ) + buổi hoàn thành; cân nặng "Chưa có số liệu"; phase kế tiếp; lịch sử có dòng tạm dừng; tuần hiện tại
    [Fact]
    public async Task BR027_Summary_of_a_paused_phase()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (studentId, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-10));
        var next = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, running.EndDate.AddDays(1), 4, "Phase 3");
        await PhaseRequests.SetStatusAsync(factory, next.Id, "Scheduled");
        await PhaseChangeRequests.PauseOkAsync(admin, running);

        var summary = (await admin.GetFromJsonAsync<PhaseSummaryDto>(PhaseChangeRequests.Url(running.Id, "summary")))!;

        Assert.Equal(("Paused", (DateOnly?)today, today, running.EndDate, (int?)2),
            (summary.Status, summary.PausedSince, summary.Today, summary.EndDate, summary.WeekOf));
        Assert.Equal(new[] { "weight", "steps", "sessions", "sleep", "trainingAdherence", "dietAdherence" }, summary.Results.Select(r => r.Metric));
        Assert.Equal("NoData", summary.Results.Single(r => r.Metric == "weight").Verdict);
        Assert.Equal(("Phase 3", "Scheduled", running.EndDate.AddDays(1)), (summary.NextPhase!.Name, summary.NextPhase.Status, summary.NextPhase.StartDate));
        Assert.Contains(summary.History, h => h.Action == "phase.paused");
        Assert.Null(summary.Conclusion);
    }

    // @BR-f10-chuyen-phase-005 @BR-f10-chuyen-phase-006: phase Đã kết thúc — kết luận (người sửa, thời điểm) và lý do / mục tiêu phase tiếp theo cho coach
    [Fact]
    public async Task BR005_Summary_of_an_ended_phase_shows_the_conclusion_to_the_coach()
    {
        var admin = await factory.AdminClientAsync();
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, PhaseLifecycleRequests.Today(factory).AddDays(-10));
        var ended = await admin.PostAsJsonAsync(PhaseChangeRequests.Url(running.Id, "end"),
            new { version = running.Version, conclusion = "Đạt mục tiêu", nextPhaseNote = "Chuyển sang Lean bulk" });
        Assert.True(ended.StatusCode == HttpStatusCode.OK, await ended.Content.ReadAsStringAsync());

        var summary = (await admin.GetFromJsonAsync<PhaseSummaryDto>(PhaseChangeRequests.Url(running.Id, "summary")))!;

        Assert.Equal(("Ended", (int?)null, "Đạt mục tiêu", "Chuyển sang Lean bulk"),
            (summary.Status, summary.WeekOf, summary.Conclusion!.Conclusion, summary.NextPhaseNote));
        Assert.False(string.IsNullOrEmpty(summary.Conclusion.UpdatedBy));
        Assert.NotNull(summary.Conclusion.UpdatedAt);
    }

    // NFR-f10-chuyen-phase-001: coach khác → 404; học viên → 403
    [Fact]
    public async Task NFR001_Summary_is_only_for_the_students_coach()
    {
        var admin = await factory.AdminClientAsync();
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, PhaseLifecycleRequests.Today(factory).AddDays(-10));
        var url = PhaseChangeRequests.Url(running.Id, "summary");

        Assert.Equal(HttpStatusCode.NotFound, (await (await PhaseChangeRequests.OtherCoachClientAsync(factory)).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await PhaseChangeRequests.StudentClientAsync(factory)).GetAsync(url)).StatusCode);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseSummaryApiTests"`
Expected: FAIL — biên dịch `PhaseSummaryDto` (namespace `Coaching.Application.Plans`) chưa có.

- [ ] **Step 6: Application — nạp tiến độ dùng chung, DTO, handler tổng kết; API**

`backend/src/Coaching.Application/Tracking/PhaseProgressLoader.cs`:

```csharp
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-005 @ADR-f10-chuyen-phase-006: nạp dữ liệu theo dõi và tính tiến độ một phase — MỘT chỗ cho tab tiến độ (F08) và màn tổng kết
/// (F10) nên số liệu hai màn khớp nhau (@BR-f10-chuyen-phase-027). Phase chưa chạy: không đọc dữ liệu theo dõi.
/// </summary>
internal static class PhaseProgressLoader
{
    public static async Task<PhaseProgress> LoadAsync(ITrackingRepository tracking, Phase phase, DateOnly today, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tracking);
        ArgumentNullException.ThrowIfNull(phase);
        // @BR-f10-chuyen-phase-023: phase Tạm dừng vẫn có tiến độ (ngày dừng không có buổi dự kiến)
        if (phase.Status is not (PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended))
            return PhaseProgressCalculator.Calculate(phase, [], [], [], today);
        var lastDay = PlannedSchedule.LastDayOf(phase.Status, phase.TimelineOn(today), phase.EndedOn, today);
        var logs = await tracking.ListLogsAsync([phase.Id], ct);
        var moves = await tracking.ListMovesAsync([phase.Id], ct);
        var checkIns = await tracking.ListCheckInsAsync(phase.StudentId, phase.StartDate, lastDay, ct);
        return PhaseProgressCalculator.Calculate(phase, moves, logs, checkIns, today);
    }
}
```

`backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs` — thay toàn bộ method `ProgressOfAsync` bằng:

```csharp
    // @ADR-f10-chuyen-phase-006: cùng một cách nạp + tính với màn tổng kết F10
    private Task<PhaseProgress> ProgressOfAsync(Phase phase, DateOnly today, CancellationToken ct) =>
        PhaseProgressLoader.LoadAsync(tracking, phase, today, ct);
```

`backend/src/Coaching.Application/Plans/PhaseSummaryDtos.cs`:

```csharp
using Coaching.Domain.Tracking;

namespace Coaching.Application.Plans;

/// <summary>
/// @BR-f10-chuyen-phase-027 @BR-f10-chuyen-phase-028: một dòng "Kết quả so với chỉ tiêu". Metric: weight | waist | steps | sleep | trainingAdherence |
/// dietAdherence | sessions. Target (bước / ngủ) hoặc TargetText (cân nặng nguyên văn); Start/End = TB tuần đầu / tuần cuối có số liệu; Planned/Completed
/// chỉ ở "sessions". Verdict: Met | NotMet | NotEvaluated | NoData.
/// </summary>
public sealed record PhaseResultDto(string Metric, TargetDto? Target, string? TargetText, decimal? Start, decimal? End, int? Planned, int? Completed,
    string Verdict);

/// <summary>Phase kế tiếp (Nháp / Đã lên lịch bắt đầu sớm nhất sau phase này).</summary>
public sealed record NextPhaseSummaryDto(Guid Id, string Name, string Status, DateOnly StartDate, int Weeks, int SessionsPerWeek);

/// <summary>
/// @ADR-f10-chuyen-phase-006: GET …/summary — dữ liệu màn AD07 "Tổng kết và chuyển phase". EndDate = ngày kết thúc dự kiến tính tới hôm qua nếu đang dừng
/// (ADR-f10-chuyen-phase-002); WeekOf = tuần hiện tại (Đang chạy) / tuần lúc dừng (Tạm dừng), tối đa số tuần; null khi chưa / đã hết chạy. Version =
/// rowversion cho các lệnh F10. Chỉ admin (NFR-f10-chuyen-phase-001) — có NextPhaseNote (@BR-f10-chuyen-phase-005).
/// </summary>
public sealed record PhaseSummaryDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    string CoachingStatus,
    string Name,
    string Status,
    string Version,
    DateOnly Today,
    DateOnly StartDate,
    DateOnly EndDate,
    int Weeks,
    int? WeekOf,
    DateOnly? PausedSince,
    DateOnly? EndedOn,
    IReadOnlyList<PhaseResultDto> Results,
    PhaseConclusionDto? Conclusion,
    string? NextPhaseNote,
    NextPhaseSummaryDto? NextPhase,
    IReadOnlyList<PhaseHistoryItemDto> History);

internal static class PhaseSummaryViews
{
    public static PhaseResultDto Result(PhaseResult r) => new(
        r.Metric is { } metric ? TrackedMetrics.Code(metric) : "sessions",
        TargetDto.Of(r.Target.Range), r.Target.Text, r.Start, r.End, r.Sessions?.Planned, r.Sessions?.Completed, r.Verdict.ToString());
}
```

`backend/src/Coaching.Application/Plans/Queries/GetPhaseSummary.cs`:

```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Application.Tracking;
using Coaching.Domain.Coaches;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @ADR-f10-chuyen-phase-006 @BR-f10-chuyen-phase-027 @BR-f10-chuyen-phase-028: dữ liệu màn tổng kết — kết quả so với chỉ tiêu (cùng số liệu tiến độ F08),
/// kết luận, lý do / mục tiêu phase tiếp theo, phase kế tiếp, lịch sử trạng thái. NFR-f10-chuyen-phase-001: phase coach khác → 404.
/// </summary>
public sealed class GetPhaseSummaryHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    ITrackingRepository tracking,
    IPhaseHistoryReader history,
    ICoachRepository coaches,
    IClock clock)
{
    public async Task<Result<PhaseSummaryDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        var today = clock.Today; // giờ Việt Nam
        var progress = await PhaseProgressLoader.LoadAsync(tracking, phase, today, ct);
        var programPhases = await phases.ListByStudentAsync(phase.StudentId, coach.Id, ct);
        var next = programPhases
            .Where(p => p.Id != phase.Id && p.Status is PhaseStatus.Draft or PhaseStatus.Scheduled && p.StartDate > phase.StartDate)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal)
            .FirstOrDefault();
        var updatedBy = phase.ConclusionUpdatedByUserId is { } userId ? (await coaches.GetByUserIdAsync(userId, ct))?.DisplayName : null;
        // @ADR-f10-chuyen-phase-002: khoảng đang mở tính tới hôm qua khi cần ngày kết thúc dự kiến tạm thời
        var timeline = phase.TimelineOn(today);
        int? week = phase.Status switch
        {
            PhaseStatus.Running => timeline.WeekOf(today),
            PhaseStatus.Paused => timeline.WeekOf(phase.PausedSince!.Value.AddDays(-1)) ?? 1,
            _ => null,
        };

        return new PhaseSummaryDto(phase.Id, student.Id, student.FullName, student.CoachingStatus.ToString(), phase.Name, phase.Status.ToString(),
            StudentVersion.Format(phase.Version), today, phase.StartDate, timeline.EndDate, phase.Weeks,
            week is { } w ? Math.Min(w, phase.Weeks) : null, phase.PausedSince, phase.EndedOn,
            PhaseResultEvaluator.Evaluate(progress).Select(PhaseSummaryViews.Result).ToList(),
            phase.Conclusion is { } text
                ? new PhaseConclusionDto(text, phase.ConclusionUpdatedAt is { } at ? clock.ToVietnamTime(at) : null, updatedBy)
                : null,
            phase.NextPhaseNote,
            next is null ? null : new NextPhaseSummaryDto(next.Id, next.Name, next.Status.ToString(), next.StartDate, next.Weeks, next.SessionsPerWeek),
            await history.ListAsync(phase.Id, ct));
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — sau `services.AddScoped<ListMyPhaseConclusionsHandler>(); …` thêm `services.AddScoped<GetPhaseSummaryHandler>(); // @ADR-f10-chuyen-phase-006`.

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — sau action `History` thêm:

```csharp

    // @ADR-f10-chuyen-phase-006 @BR-f10-chuyen-phase-027 NFR-f10-chuyen-phase-001: dữ liệu màn AD07 "Tổng kết và chuyển phase"
    [HttpGet("{id:guid}/summary")]
    [ProducesResponseType<PhaseSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(Guid id, [FromServices] GetPhaseSummaryHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);
```

- [ ] **Step 7: Chạy — PASS**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseSummaryApiTests|FullyQualifiedName~PhaseProgressApiTests"`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Tracking"`

Expected: PASS (tab tiến độ F08 không đổi kết quả).

- [ ] **Step 8: Acceptance — seeder chỉ tiêu, `SummaryAsync`, `PhaseSummarySteps`, bước "coach xem tổng kết" đọc `…/summary`**

`backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs` — thêm:

```csharp
    /// <summary>F10 @BR-f10-chuyen-phase-027: chỉ tiêu ngủ "từ <paramref name="from"/> giờ" (cột SleepKind/SleepFrom/SleepTo — ADR-f05b-thuc-don-chi-tieu-009).</summary>
    public async Task SleepTargetAsync(Guid phaseId, decimal from)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [SleepKind] = 'AtLeast', [SleepFrom] = {from}, [SleepTo] = NULL WHERE [Id] = {phaseId}"));
    }

    /// <summary>F10 @BR-f10-chuyen-phase-028: chỉ tiêu cân nặng dạng chữ của coach.</summary>
    public async Task WeightTargetAsync(Guid phaseId, string text)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Phases] SET [WeightTarget] = {text} WHERE [Id] = {phaseId}"));
    }

    /// <summary>F10 @BR-f10-chuyen-phase-028: số check-in của học viên (đọc thẳng DB).</summary>
    public async Task<int> CheckInCountAsync(Guid studentId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().CheckIns.CountAsync(c => c.StudentId == studentId);
    }
```

`backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs` — thêm vào thân lớp:

```csharp
    /// <summary>@ADR-f10-chuyen-phase-006: dữ liệu màn tổng kết lần đọc gần nhất.</summary>
    public PhaseSummaryDto? LastSummary { get; private set; }

    public async Task<PhaseSummaryDto> SummaryAsync(string phase)
    {
        var response = await ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/summary", students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LastSummary = (await response.Content.ReadFromJsonAsync<PhaseSummaryDto>())!;
        return LastSummary;
    }
```

`backend/tests/Coaching.Acceptance/Steps/PhaseConclusionSteps.cs` — thay

```csharp
    // @BR-f10-chuyen-phase-005: coach đọc lý do và mục tiêu phase tiếp theo (Task 8 đổi sang màn tổng kết GET …/summary)
    [When("^coach xem tổng kết phase " + Q + "$")]
    public async Task CoachViewsSummary(string phase) => _coachNote = (await phases.GetAsync(phase)).NextPhaseNote;
```

bằng

```csharp
    // @BR-f10-chuyen-phase-005 @ADR-f10-chuyen-phase-006: coach đọc lý do và mục tiêu phase tiếp theo trên màn tổng kết (GET …/summary)
    [When("^coach xem tổng kết phase " + Q + "$")]
    public async Task CoachViewsSummary(string phase) => _coachNote = (await change.SummaryAsync(phase)).NextPhaseNote;
```

`backend/tests/Coaching.Acceptance/Steps/PhaseSummarySteps.cs`:

```csharp
using System.Globalization;
using Coaching.Acceptance.Support;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 8 — kết quả so với chỉ tiêu (BR-f10-chuyen-phase-027, 028). Số liệu học viên dựng bằng TrackingSeeder (F12 chưa có API ghi); tiến độ F08 đọc
/// qua ProgressApi để so cùng một nguồn.
/// </summary>
[Binding]
public sealed class PhaseSummarySteps(PhaseApi phases, StudentApi students, PhaseLifecycleApi lifecycle, PhaseStateSeeder seeder,
    TrackingSeeder tracking, ProgressApi progress, PhaseChangeApi change)
{
    private const string Q = @"""([^""]*)""";

    private static readonly IReadOnlyDictionary<string, string> Verdicts = new Dictionary<string, string>
    {
        ["Đạt"] = "Met",
        ["Chưa đạt"] = "NotMet",
        ["Chưa có số liệu"] = "NoData",
    };

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // ---------- Given ----------

    // @BR-f10-chuyen-phase-027
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu ngủ từ " + Q + " giờ$")]
    public async Task RunningWithSleepTarget(string student, string phase, string start, int weeks, string hours) =>
        await seeder.SleepTargetAsync(await lifecycle.SeedRunningAsync(student, phase, Date(start), weeks), ProgressApi.Number(hours));

    // @BR-f10-chuyen-phase-027: mọi ngày tuần 1 ngủ X giờ; mọi ngày đã qua của tuần đang chạy (tới hôm qua) ngủ Y giờ; các tuần giữa không nhập
    [Given("^học viên đó có giấc ngủ trung bình " + Q + " giờ tuần đầu và " + Q + " giờ tuần cuối của phase " + Q + "$")]
    public async Task SleepFirstAndLastWeek(string first, string last, string phase)
    {
        var detail = await phases.GetAsync(phase);
        var studentId = students.Ids[phases.Student];
        var yesterday = lifecycle.Today.AddDays(-1);
        var week1 = detail.WeekRanges.Single(w => w.Number == 1);
        var current = detail.WeekRanges.Last(w => w.Start <= yesterday);
        for (var day = week1.Start; day <= week1.End; day = day.AddDays(1))
            await tracking.CheckInAsync(studentId, day, new CheckInValues(null, null, ProgressApi.Number(first), null, null, null));
        for (var day = current.Start; day <= (current.End < yesterday ? current.End : yesterday); day = day.AddDays(1))
            await tracking.CheckInAsync(studentId, day, new CheckInValues(null, null, ProgressApi.Number(last), null, null, null));
    }

    // @BR-f10-chuyen-phase-027: "chỉ tiêu N buổi" = số tuần × 5 buổi/tuần của lịch đủ buổi (PhaseLifecycleApi.FullSessions)
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu " + Q + " buổi hoàn thành$")]
    public async Task RunningWithSessionTarget(string student, string phase, string start, int weeks, string sessions)
    {
        await lifecycle.SeedRunningAsync(student, phase, Date(start), weeks);
        Assert.Equal(int.Parse(sessions, CultureInfo.InvariantCulture), weeks * PhaseLifecycleApi.FullSessionsPerWeek);
    }

    // @BR-f10-chuyen-phase-027: nhật ký Hoàn thành ở N ngày có buổi đầu tiên của phase
    [Given("^học viên đó đã hoàn thành " + Q + " buổi của phase " + Q + "$")]
    public async Task CompletedSessions(string count, string phase)
    {
        var detail = await phases.GetAsync(phase);
        var sessions = PhaseLifecycleApi.FullSessions.Select(s => (s.Session, s.Weekday)).ToList();
        foreach (var day in ProgressApi.PlannedDays(sessions, detail.StartDate, detail.EndDate).Take(int.Parse(count, CultureInfo.InvariantCulture)))
            await tracking.LogAsync(students.Ids[phases.Student], detail.Id, day,
                sessions.Single(s => s.Weekday == PhaseSession.WeekdayOf(day)).Session, SessionLogStatus.Completed);
    }

    // @BR-f10-chuyen-phase-028
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu cân nặng giảm " + Q + " đến " + Q + " kg$")]
    public async Task RunningWithWeightTarget(string student, string phase, string start, int weeks, string from, string to) =>
        await seeder.WeightTargetAsync(await lifecycle.SeedRunningAsync(student, phase, Date(start), weeks), $"Giảm {from}–{to} kg");

    [Given("^học viên đó chưa có check-in nào trong phase " + Q + "$")]
    public async Task NoCheckIns(string phase)
    {
        Assert.Equal(phases.Student, lifecycle.Owners[phase]);
        Assert.Equal(0, await seeder.CheckInCountAsync(students.Ids[phases.Student]));
    }

    // ---------- When ----------

    [When("^coach xem kết quả so với chỉ tiêu của phase " + Q + "$")]
    public Task ViewResults(string phase) => change.SummaryAsync(phase);

    // ---------- Then ----------

    // @BR-f10-chuyen-phase-027
    [Then("^chỉ tiêu ngủ có đầu phase " + Q + ", cuối phase " + Q + ", đánh giá " + Q + "$")]
    public void SleepResult(string start, string end, string verdict)
    {
        var row = change.LastSummary!.Results.Single(r => r.Metric == "sleep");
        Assert.Equal(((decimal?)ProgressApi.Number(start), (decimal?)ProgressApi.Number(end), Verdicts[verdict]), (row.Start, row.End, row.Verdict));
    }

    // @BR-f10-chuyen-phase-027 @ADR-f10-chuyen-phase-006: cùng số buổi dự kiến / hoàn thành với tiến độ F08, đánh giá theo cùng số đó
    [Then("^đánh giá chỉ tiêu buổi hoàn thành trùng với đánh giá trong tiến độ phase " + Q + "$")]
    public async Task SessionsMatchProgress(string phase)
    {
        var sessions = (await progress.ViewAsync(phase, phases.Student)).Summary.Sessions;
        var expected = sessions.Planned == 0 ? "NoData" : sessions.Completed >= sessions.Planned ? "Met" : "NotMet";
        var row = change.LastSummary!.Results.Single(r => r.Metric == "sessions");
        Assert.Equal(((int?)sessions.Planned, (int?)sessions.Completed, expected), (row.Planned, row.Completed, row.Verdict));
    }

    // @BR-f10-chuyen-phase-028
    [Then("^chỉ tiêu cân nặng của phase " + Q + " được đánh giá " + Q + "$")]
    public async Task WeightVerdict(string phase, string verdict) =>
        Assert.Equal(Verdicts[verdict], (await change.SummaryAsync(phase)).Results.Single(r => r.Metric == "weight").Verdict);
}
```

- [ ] **Step 9: Gỡ 3 tag cuối**

```bash
f=features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
for t in "Chỉ tiêu ngủ chưa đạt" "Chỉ tiêu buổi hoàn thành đánh giá theo cùng quy tắc tiến độ phase" "Chỉ tiêu chưa có số liệu không chặn kết thúc"; do untag "$f" "$t"; done
grep -rc "@chua-lam-f10" features
```
Expected: mọi file `:0`.

- [ ] **Step 10: Chạy toàn bộ backend (từng project một) + truy vết — PASS**

Run lần lượt:
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
- `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-13-f10-chuyen-phase`

Expected: PASS; trace-coverage báo đủ BR-f10-chuyen-phase-001…032 và ADR-f10-chuyen-phase-001…008 có ở code + test.

- [ ] **Step 11: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/ActivityTarget.cs backend/src/Coaching.Domain/Tracking/PhaseResultEvaluator.cs \
  backend/src/Coaching.Application/Tracking/PhaseProgressLoader.cs backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs \
  backend/src/Coaching.Application/Plans/PhaseSummaryDtos.cs backend/src/Coaching.Application/Plans/Queries/GetPhaseSummary.cs \
  backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs \
  backend/tests/Coaching.Domain.Tests/Tracking/PhaseResultEvaluatorTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSummaryApiTests.cs \
  backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs backend/tests/Coaching.Acceptance/Support/PhaseChangeApi.cs \
  backend/tests/Coaching.Acceptance/Steps/PhaseConclusionSteps.cs backend/tests/Coaching.Acceptance/Steps/PhaseSummarySteps.cs \
  features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
git commit -F - <<'MSG'
feat(plans): F10 T8 kết quả so với chỉ tiêu và API tổng kết phase

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
MSG
```

---

### Task 9: [UI] Màn AD07 "Tổng kết và chuyển phase" — xem, kết thúc kèm kết luận, sửa kết luận, lịch sử; màn Giáo án và rail

**Files:**
- Create: `frontend/projects/admin/src/app/plans/phase-summary.models.ts`, `phase-summary.models.spec.ts`
- Create: `frontend/projects/admin/src/app/plans/phase-summary.component.ts`, `.html`, `.scss`, `.spec.ts`
- Modify: `frontend/projects/admin/src/app/plans/plan.models.ts` (`Paused`, `EndPhaseBody`), `plans.api.ts`
- Modify: `frontend/projects/admin/src/app/plans/phase-list.component.ts`, `phase-list.component.spec.ts`
- Delete: `frontend/projects/admin/src/app/plans/phase-end-panel.component.ts`, `phase-end-panel.component.spec.ts`
- Modify: `frontend/projects/admin/src/app/app.routes.ts`, `shell/admin-shell.component.ts`, `shell/admin-shell.component.spec.ts`, `shell/viewed-student.ts`, `shell/viewed-student.spec.ts`

**Interfaces:**
- Consumes: Task 6 `POST …/end` (`conclusion`, `nextPhaseNote`), `PUT …/conclusion` → `PhaseConclusionDto`; Task 8 `GET …/summary` → `PhaseSummaryDto`; có sẵn `formatTarget` (target-text), `METRIC_LABEL`/`metricValue` (students/progress-format), `formatVnDayTime` (students/format), `problemCode`/`problemTitle` (exercises.api), `StatusBadgeComponent`.
- Produces:
  ```ts
  // plan.models.ts
  export type PhaseStatus = 'Draft' | 'Scheduled' | 'Running' | 'Paused' | 'Ended';
  export interface EndPhaseBody { version: string; nextStart: 'today' | 'scheduled' | null; reason: string | null; conclusion: string; nextPhaseNote: string | null; }
  // phase-summary.models.ts
  export type PhaseVerdict = 'Met' | 'NotMet' | 'NotEvaluated' | 'NoData';
  export type PhaseResultMetric = MetricCode | 'sessions';
  export interface PhaseResult, PhaseConclusion, NextPhaseSummary, PhaseHistoryItem, PhaseSummaryView, ReviseConclusionBody;
  export const RESULT_LABEL, VERDICT_LABEL;
  export function daysBetween(from: string, to: string): number;
  export function resultTarget(r: PhaseResult): string;  resultStart(r): string;  resultEnd(r): string;
  export function summaryLead(s: PhaseSummaryView): string;  summaryBadge(s): { text: string; tone: SummaryTone };  nextPhaseText(n): string;  historyText(h): string;
  // plans.api.ts: phaseSummary(id): Observable<PhaseSummaryView>; reviseConclusion(id, body): Observable<PhaseConclusion>
  // phase-summary.component.ts: export type PhaseAction = 'ket' | 'gia' | 'dung' | 'tiep'; PhaseSummaryComponent (inputs id, phaseId)
  // shell/viewed-student.ts: export function viewedSection(url: string): 'giao-an' | 'tong-ket' | null
  // route: /hoc-vien/:id/giao-an/:phaseId/tong-ket
  ```

**Owns:** — (UI)

- [ ] **Step 1: Test hàm định dạng màn tổng kết (đỏ)**

`frontend/projects/admin/src/app/plans/phase-summary.models.spec.ts`:

```ts
import { describe, expect, it } from 'vitest';
import {
  PhaseHistoryItem, PhaseResult, PhaseSummaryView, historyText, nextPhaseText, resultEnd, resultStart, resultTarget, summaryBadge, summaryLead,
} from './phase-summary.models';

const base: PhaseSummaryView = {
  id: 'p2', studentId: 's1', studentName: 'Đỗ Khánh Linh', coachingStatus: 'Active', name: 'Phase 2', status: 'Running', version: 'v1',
  today: '2026-11-23', startDate: '2026-10-29', endDate: '2026-11-26', weeks: 4, weekOf: 4, pausedSince: null, endedOn: null, results: [],
  conclusion: null, nextPhaseNote: null, nextPhase: null, history: [],
};

const row = (over: Partial<PhaseResult>): PhaseResult => ({
  metric: 'weight', target: null, targetText: null, start: null, end: null, planned: null, completed: null, verdict: 'NoData', ...over,
});

const history = (over: Partial<PhaseHistoryItem>): PhaseHistoryItem => ({
  occurredAt: '2026-10-28T17:00:00+00:00', action: 'phase.activated', from: 'Scheduled', to: 'Running', actorName: 'Hệ thống', bySystem: true,
  reason: null, versionNumber: null, effectiveDate: null, label: null, weeksAdded: null, previousEnd: null, newEnd: null, pausedDays: null,
  previousStart: null, newStart: null, ...over,
});

describe('phase-summary.models', () => {
  // prototype AdChuyenPhase: "Đỗ Khánh Linh, 29/10–26/11. Còn 3 ngày." + "Đang chạy, tuần 4/4"
  it('formats the header line and badge like the prototype', () => {
    expect(summaryLead(base)).toBe('Đỗ Khánh Linh, 29/10–26/11. Còn 3 ngày.');
    expect(summaryBadge(base)).toEqual({ text: 'Đang chạy, tuần 4/4', tone: 'ok' });
  });

  // *(suy ra)*: quá hạn, tạm dừng, đã kết thúc
  it('formats overdue, paused and ended phases', () => {
    expect(summaryLead({ ...base, today: '2026-11-28' })).toBe('Đỗ Khánh Linh, 29/10–26/11. Quá hạn 2 ngày.');
    expect(summaryLead({ ...base, status: 'Paused', pausedSince: '2026-11-20', weekOf: 4 })).toBe('Đỗ Khánh Linh, 29/10–26/11. Tạm dừng từ 20/11.');
    expect(summaryBadge({ ...base, status: 'Paused' })).toEqual({ text: 'Tạm dừng, tuần 4/4', tone: 'paused' });
    expect(summaryLead({ ...base, status: 'Ended', endedOn: '2026-11-25', weekOf: null })).toBe('Đỗ Khánh Linh, 29/10–25/11. Đã kết thúc 25/11.');
    expect(summaryBadge({ ...base, status: 'Ended', weekOf: null })).toEqual({ text: 'Đã kết thúc', tone: 'ended' });
  });

  // prototype: "Cân nặng TB | Giảm 0,5–1 kg | 58,4 kg | 57,6 kg", "Bước TB | 10.000 | 9.200 | 10.400", "Buổi hoàn thành | 20 buổi | | 19/20"
  it('formats result cells like the prototype', () => {
    const weight = row({ targetText: 'Giảm 0,5–1 kg', start: 58.4, end: 57.6 });
    const steps = row({ metric: 'steps', target: { kind: 'Exact', from: 10000, to: null }, start: 9200, end: 10400 });
    const sessions = row({ metric: 'sessions', planned: 20, completed: 19 });

    expect([resultTarget(weight), resultStart(weight), resultEnd(weight)]).toEqual(['Giảm 0,5–1 kg', '58,4 kg', '57,6 kg']);
    expect([resultTarget(steps), resultStart(steps), resultEnd(steps)]).toEqual(['10.000', '9.200', '10.400']);
    expect([resultTarget(sessions), resultStart(sessions), resultEnd(sessions)]).toEqual(['20 buổi', '', '19/20']);
    expect(resultStart(row({ metric: 'sleep' }))).toBe('—');
  });

  // prototype: "Đã lên lịch, bắt đầu 27/11. 6 tuần, 4 buổi mỗi tuần."
  it('describes the next phase like the prototype', () => {
    expect(nextPhaseText({ id: 'p3', name: 'Phase 3', status: 'Scheduled', startDate: '2026-11-27', weeks: 6, sessionsPerWeek: 4 }))
      .toBe('Đã lên lịch, bắt đầu 27/11. 6 tuần, 4 buổi mỗi tuần.');
  });

  // prototype: "29/10 00:00 Đang chạy", "27/10 15:20 Đã lên lịch, coach phát hành"; F10 *(suy ra)*
  it('writes one history line per row', () => {
    expect(historyText(history({}))).toBe('29/10 00:00 Đang chạy');
    expect(historyText(history({ occurredAt: '2026-10-27T08:20:00+00:00', action: 'phase.published', from: 'Draft', to: 'Scheduled' })))
      .toBe('27/10 15:20 Đã lên lịch, coach phát hành');
    expect(historyText(history({ action: 'phase.extended', from: null, to: null, weeksAdded: 1, previousEnd: '2026-12-07', newEnd: '2026-12-14', reason: 'Chấn thương nhẹ' })))
      .toBe('29/10 00:00 Gia hạn 1 tuần, kết thúc 07/12 → 14/12, lý do: Chấn thương nhẹ');
    expect(historyText(history({ action: 'phase.resumed', from: 'Paused', to: 'Running', pausedDays: 5, newEnd: '2026-12-12' })))
      .toBe('29/10 00:00 Đang chạy lại sau 5 ngày tạm dừng, kết thúc 12/12');
    expect(historyText(history({ action: 'phase.shifted', from: null, to: null, previousStart: '2026-12-08', newStart: '2026-12-15' })))
      .toBe('29/10 00:00 Lùi ngày bắt đầu 08/12 → 15/12');
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-summary.models.spec.ts"`
Expected: FAIL — `Cannot find module './phase-summary.models'`.

- [ ] **Step 2: Model + API**

`frontend/projects/admin/src/app/plans/plan.models.ts`:
- Thay `export type PhaseStatus = 'Draft' | 'Scheduled' | 'Running' | 'Ended';` bằng `export type PhaseStatus = 'Draft' | 'Scheduled' | 'Running' | 'Paused' | 'Ended'; // @ADR-f10-chuyen-phase-001`
- Trong `PHASE_STATUS_LABEL` thêm `Paused: 'Tạm dừng',` sau `Running: 'Đang chạy',`.
- Thay `export const PHASE_STATUS_TONE: Record<PhaseStatus, BadgeTone> = { Draft: 'paused', Scheduled: 'warn', Running: 'ok', Ended: 'ended' };` bằng

```ts
// @ADR-f10-chuyen-phase-001: Tạm dừng dùng nền --pausedBg (tech-design §3 UI)
export const PHASE_STATUS_TONE: Record<PhaseStatus, BadgeTone> = { Draft: 'paused', Scheduled: 'warn', Running: 'ok', Paused: 'paused', Ended: 'ended' };
```

- Thay interface `EndPhaseBody` bằng

```ts
/** @ADR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-025: nextStart null = hôm nay (server mặc định). @ADR-f10-chuyen-phase-004: kết luận bắt buộc. */
export interface EndPhaseBody {
  version: string;
  nextStart: 'today' | 'scheduled' | null;
  /** @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn, đã trim; null = không ghi. */
  reason: string | null;
  /** @BR-f10-chuyen-phase-002 */
  conclusion: string;
  /** @BR-f10-chuyen-phase-007: null = không ghi. */
  nextPhaseNote: string | null;
}
```

`frontend/projects/admin/src/app/plans/phase-summary.models.ts`:

```ts
import { formatVnDayTime } from '../students/format';
import { METRIC_LABEL, metricValue } from '../students/progress-format';
import { MetricCode } from '../students/student.models';
import { PHASE_STATUS_LABEL, PhaseStatus, TargetModel, formatDateRange, formatDayMonth } from './plan.models';
import { formatTarget } from './target-text';

/** F10 — khớp PhaseSummaryDtos / PhaseChangeDtos (tech-design §3 API Contracts). Ngày "yyyy-MM-dd"; thời điểm ISO có offset. */
export type PhaseVerdict = 'Met' | 'NotMet' | 'NotEvaluated' | 'NoData';

export type PhaseResultMetric = MetricCode | 'sessions';

/** @BR-f10-chuyen-phase-027 @BR-f10-chuyen-phase-028: một dòng "Kết quả so với chỉ tiêu". */
export interface PhaseResult {
  metric: PhaseResultMetric;
  target: TargetModel | null;
  targetText: string | null;
  start: number | null;
  end: number | null;
  planned: number | null;
  completed: number | null;
  verdict: PhaseVerdict;
}

/** @BR-f10-chuyen-phase-006: kết luận mới nhất + lúc / người sửa cuối. */
export interface PhaseConclusion {
  conclusion: string;
  updatedAt: string | null;
  updatedBy: string | null;
}

export interface NextPhaseSummary {
  id: string;
  name: string;
  status: PhaseStatus;
  startDate: string;
  weeks: number;
  sessionsPerWeek: number;
}

/** @ADR-f10-chuyen-phase-005: một dòng "Lịch sử trạng thái" (GET …/summary → history, cũ → mới). */
export interface PhaseHistoryItem {
  occurredAt: string;
  action: string;
  from: PhaseStatus | null;
  to: PhaseStatus | null;
  actorName: string;
  bySystem: boolean;
  reason: string | null;
  versionNumber: number | null;
  effectiveDate: string | null;
  label: string | null;
  weeksAdded: number | null;
  previousEnd: string | null;
  newEnd: string | null;
  pausedDays: number | null;
  previousStart: string | null;
  newStart: string | null;
}

/** @ADR-f10-chuyen-phase-006: GET /api/admin/phases/{id}/summary. */
export interface PhaseSummaryView {
  id: string;
  studentId: string;
  studentName: string;
  coachingStatus: string;
  name: string;
  status: PhaseStatus;
  version: string;
  today: string;
  startDate: string;
  endDate: string;
  weeks: number;
  weekOf: number | null;
  pausedSince: string | null;
  endedOn: string | null;
  results: PhaseResult[];
  conclusion: PhaseConclusion | null;
  nextPhaseNote: string | null;
  nextPhase: NextPhaseSummary | null;
  history: PhaseHistoryItem[];
}

/** @BR-f10-chuyen-phase-006: PUT …/conclusion. */
export interface ReviseConclusionBody {
  conclusion: string;
}

export type SummaryTone = 'ok' | 'paused' | 'ended' | 'warn';

/** Nhãn dòng — nguyên văn prototype AdChuyenPhase ("Cân nặng TB", "Vòng eo", "Bước TB", "Buổi hoàn thành", "Ngủ TB"); tuân thủ *(suy ra)* theo AdHoSo. */
export const RESULT_LABEL: Record<PhaseResultMetric, string> = {
  weight: 'Cân nặng TB',
  waist: 'Vòng eo',
  steps: 'Bước TB',
  sessions: 'Buổi hoàn thành',
  sleep: 'Ngủ TB',
  trainingAdherence: METRIC_LABEL.trainingAdherence,
  dietAdherence: METRIC_LABEL.dietAdherence,
};

/** "Đạt" / "Chưa đạt" nguyên văn prototype; "Chưa có số liệu" theo spec BR-f10-chuyen-phase-028; không tự chấm → "—" *(suy ra)*. */
export const VERDICT_LABEL: Record<PhaseVerdict, string> = { Met: 'Đạt', NotMet: 'Chưa đạt', NoData: 'Chưa có số liệu', NotEvaluated: '—' };

/** Số ngày từ <from> tới <to> trên DateOnly (không lệch múi giờ). */
export function daysBetween(from: string, to: string): number {
  const utc = (d: string) => {
    const [y, m, day] = d.split('-').map(Number);
    return Date.UTC(y, m - 1, day);
  };
  return Math.round((utc(to) - utc(from)) / 86_400_000);
}

/** Cột "Chỉ tiêu": chữ cân nặng nguyên văn; bước / ngủ theo mẫu ô chỉ tiêu; buổi = "N buổi"; không có → "—". */
export function resultTarget(r: PhaseResult): string {
  if (r.metric === 'sessions') return r.planned === null ? '—' : `${r.planned} buổi`;
  if (r.targetText) return r.targetText;
  if (!r.target) return '—';
  return formatTarget(r.metric === 'steps' ? 'steps' : 'sleep', r.target);
}

/** Cột "Đầu phase" — buổi hoàn thành để trống như prototype. */
export function resultStart(r: PhaseResult): string {
  return r.metric === 'sessions' ? '' : metricValue(r.metric, r.start);
}

/** Cột "Cuối phase" — buổi hoàn thành "19/20" như prototype. */
export function resultEnd(r: PhaseResult): string {
  return r.metric === 'sessions' ? `${r.completed ?? 0}/${r.planned ?? 0}` : metricValue(r.metric, r.end);
}

/** Dòng dưới tiêu đề — prototype "Đỗ Khánh Linh, 29/10–26/11. Còn 3 ngày."; quá hạn / tạm dừng / đã kết thúc *(suy ra)*. */
export function summaryLead(s: PhaseSummaryView): string {
  const end = s.status === 'Ended' && s.endedOn ? s.endedOn : s.endDate;
  const base = `${s.studentName}, ${formatDateRange(s.startDate, end)}.`;
  switch (s.status) {
    case 'Running': {
      const left = daysBetween(s.today, s.endDate);
      return left >= 0 ? `${base} Còn ${left} ngày.` : `${base} Quá hạn ${-left} ngày.`;
    }
    case 'Paused':
      return s.pausedSince ? `${base} Tạm dừng từ ${formatDayMonth(s.pausedSince)}.` : base;
    case 'Ended':
      return s.endedOn ? `${base} Đã kết thúc ${formatDayMonth(s.endedOn)}.` : base;
    default:
      return base;
  }
}

/** Chip trạng thái — prototype "Đang chạy, tuần 4/4" (okBg/okInk); Tạm dừng / Đã kết thúc *(suy ra)* theo PHASE_STATUS_TONE. */
export function summaryBadge(s: PhaseSummaryView): { text: string; tone: SummaryTone } {
  const week = s.weekOf ? `, tuần ${s.weekOf}/${s.weeks}` : '';
  switch (s.status) {
    case 'Running':
      return { text: `Đang chạy${week}`, tone: 'ok' };
    case 'Paused':
      return { text: `Tạm dừng${week}`, tone: 'paused' };
    case 'Ended':
      return { text: 'Đã kết thúc', tone: 'ended' };
    default:
      return { text: PHASE_STATUS_LABEL[s.status], tone: 'warn' };
  }
}

/** Thẻ "Phase kế tiếp" — prototype "Đã lên lịch, bắt đầu 27/11. 6 tuần, 4 buổi mỗi tuần."; Nháp *(suy ra)*. */
export function nextPhaseText(n: NextPhaseSummary): string {
  return `${PHASE_STATUS_LABEL[n.status]}, bắt đầu ${formatDayMonth(n.startDate)}. ${n.weeks} tuần, ${n.sessionsPerWeek} buổi mỗi tuần.`;
}

/** "Lịch sử trạng thái" — prototype "29/10 00:00 Đang chạy", "27/10 15:20 Đã lên lịch, coach phát hành"; dòng F10 / phiên bản *(suy ra)*. */
export function historyText(h: PhaseHistoryItem): string {
  const at = formatVnDayTime(h.occurredAt);
  const status = h.to ? PHASE_STATUS_LABEL[h.to] : null;
  const reason = h.reason && !h.action.startsWith('phase.version') ? `, lý do: ${h.reason}` : '';
  const day = (d: string | null) => (d ? formatDayMonth(d) : '—');
  switch (h.action) {
    case 'phase.published':
      return `${at} ${status}, coach phát hành`;
    case 'phase.paused':
      return `${at} Tạm dừng${reason}`;
    case 'phase.resumed':
      return `${at} Đang chạy lại sau ${h.pausedDays ?? 0} ngày tạm dừng, kết thúc ${day(h.newEnd)}${reason}`;
    case 'phase.extended':
      return `${at} Gia hạn ${h.weeksAdded ?? 0} tuần, kết thúc ${day(h.previousEnd)} → ${day(h.newEnd)}${reason}`;
    case 'phase.shifted':
      return `${at} Lùi ngày bắt đầu ${day(h.previousStart)} → ${day(h.newStart)}`;
    case 'phase.version_created':
    case 'phase.version_applied':
    case 'phase.version_updated':
    case 'phase.version_cancelled':
      return `${at} ${h.label ?? h.action} Bản ${h.versionNumber ?? ''}`.trimEnd();
    default:
      return `${at} ${status ?? h.label ?? h.action}${reason}`;
  }
}
```

`frontend/projects/admin/src/app/plans/plans.api.ts`:
- Thêm import `import { PhaseConclusion, PhaseSummaryView, ReviseConclusionBody } from './phase-summary.models';`
- Sau method `endPhase` thêm:

```ts
  /** @ADR-f10-chuyen-phase-006: dữ liệu màn AD07 "Tổng kết và chuyển phase". */
  phaseSummary(id: string): Observable<PhaseSummaryView> {
    return this.http.get<PhaseSummaryView>(this.url(`/phases/${id}/summary`));
  }

  /** @BR-f10-chuyen-phase-006: sửa / bổ sung kết luận phase đã kết thúc. */
  reviseConclusion(id: string, body: ReviseConclusionBody): Observable<PhaseConclusion> {
    return this.http.put<PhaseConclusion>(this.url(`/phases/${id}/conclusion`), body);
  }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-summary.models.spec.ts"`
Expected: PASS.

- [ ] **Step 3: Test component AD07 (đỏ)**

`frontend/projects/admin/src/app/plans/phase-summary.component.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { PhaseSummaryComponent } from './phase-summary.component';
import { PhaseSummaryView } from './phase-summary.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const SUMMARY = '/api/admin/phases/p2/summary';

const running: PhaseSummaryView = {
  id: 'p2', studentId: 's1', studentName: 'Đỗ Khánh Linh', coachingStatus: 'Active', name: 'Phase 2', status: 'Running', version: 'v1',
  today: '2026-11-23', startDate: '2026-10-29', endDate: '2026-11-26', weeks: 4, weekOf: 4, pausedSince: null, endedOn: null,
  results: [
    { metric: 'weight', target: null, targetText: 'Giảm 0,5–1 kg', start: 58.4, end: 57.6, planned: null, completed: null, verdict: 'NotEvaluated' },
    { metric: 'sessions', target: null, targetText: null, start: null, end: null, planned: 20, completed: 19, verdict: 'NotMet' },
    { metric: 'sleep', target: { kind: 'AtLeast', from: 7, to: null }, targetText: null, start: 6.5, end: 6.7, planned: null, completed: null, verdict: 'NotMet' },
  ],
  conclusion: null, nextPhaseNote: null,
  nextPhase: { id: 'p3', name: 'Phase 3', status: 'Scheduled', startDate: '2026-11-27', weeks: 6, sessionsPerWeek: 4 },
  history: [
    { occurredAt: '2026-10-27T08:20:00+00:00', action: 'phase.published', from: 'Draft', to: 'Scheduled', actorName: 'Coach', bySystem: false,
      reason: null, versionNumber: null, effectiveDate: null, label: 'Phát hành', weeksAdded: null, previousEnd: null, newEnd: null, pausedDays: null,
      previousStart: null, newStart: null },
    { occurredAt: '2026-10-28T17:00:00+00:00', action: 'phase.activated', from: 'Scheduled', to: 'Running', actorName: 'Hệ thống', bySystem: true,
      reason: null, versionNumber: null, effectiveDate: null, label: 'Bắt đầu chạy', weeksAdded: null, previousEnd: null, newEnd: null, pausedDays: null,
      previousStart: null, newStart: null },
  ],
};

describe('PhaseSummaryComponent', () => {
  async function setup(summary: PhaseSummaryView = running) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhaseSummaryComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p2');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(SUMMARY).flush(summary);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const text = (selector: string) => el.querySelector(selector)?.textContent?.trim();
    return { fixture, http, el, render, text };
  }

  // prototype AdChuyenPhase: tiêu đề, dòng phụ, chip, bảng kết quả, ô kết luận + ghi chú, phase kế tiếp, xử lý phase, lịch sử (mới → cũ)
  it('renders the summary like the prototype', async () => {
    const { el, text } = await setup();

    expect(text('h1')).toBe('Tổng kết Phase 2');
    expect(text('.lead')).toBe('Đỗ Khánh Linh, 29/10–26/11. Còn 3 ngày.');
    expect(text('.badge')).toBe('Đang chạy, tuần 4/4');
    expect([...el.querySelectorAll('thead th')].map((th) => th.textContent?.trim())).toEqual(['Chỉ số', 'Chỉ tiêu', 'Đầu phase', 'Cuối phase', 'Đánh giá']);
    expect([...el.querySelectorAll('tbody tr')].map((tr) => [...tr.children].map((c) => c.textContent?.trim()))).toEqual([
      ['Cân nặng TB', 'Giảm 0,5–1 kg', '58,4 kg', '57,6 kg', '—'],
      ['Buổi hoàn thành', '20 buổi', '', '19/20', 'Chưa đạt'],
      ['Ngủ TB', 'Từ 7 giờ', '6,5 giờ', '6,7 giờ', 'Chưa đạt'],
    ]);
    expect(el.querySelector('label[for="kl"]')?.textContent?.trim()).toBe('Kết luận phase');
    expect(text('.hint')).toBe('Học viên thấy kết luận này trên trang Tiến độ.');
    expect(el.querySelector('label[for="ly"]')?.textContent?.trim()).toBe('Lý do và mục tiêu phase tiếp theo');
    expect(text('.next .next-name')).toBe('Phase 3');
    expect(text('.next .next-meta')).toBe('Đã lên lịch, bắt đầu 27/11. 6 tuần, 4 buổi mỗi tuần.');
    expect(text('legend')).toBe('Xử lý Phase 2');
    expect([...el.querySelectorAll('.opt-title')].map((t) => t.textContent?.trim())[0]).toBe('Kết thúc hôm nay 23/11');
    expect([...el.querySelectorAll('.opt-desc')].map((t) => t.textContent?.trim())[0]).toBe('Phase 3 tự chạy từ 27/11.');
    expect(text('button.cta')).toBe('Lưu tổng kết và kết thúc phase');
    expect([...el.querySelectorAll('.history li')].map((li) => li.textContent?.trim())).toEqual([
      '29/10 00:00 Đang chạy', '27/10 15:20 Đã lên lịch, coach phát hành',
    ]);
  });

  // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007: gửi kết luận + lý do / mục tiêu; câu báo theo prototype; nạp lại
  it('ends the phase with the conclusion and the next phase note', async () => {
    const { el, http, render, text } = await setup();
    const kl = el.querySelector('#kl') as HTMLTextAreaElement;
    kl.value = '  Giảm 0,8 kg và 2 cm vòng eo  ';
    kl.dispatchEvent(new Event('input'));
    const ly = el.querySelector('#ly') as HTMLTextAreaElement;
    ly.value = 'Chuyển sang Lean bulk 6 tuần';
    ly.dispatchEvent(new Event('input'));

    (el.querySelector('button.cta') as HTMLButtonElement).click();
    const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' });
    expect(req.request.body).toEqual({
      version: 'v1', nextStart: null, reason: null, conclusion: 'Giảm 0,8 kg và 2 cm vòng eo', nextPhaseNote: 'Chuyển sang Lean bulk 6 tuần',
    });
    req.flush({
      phase: { id: 'p2', status: 'Ended', endedOn: '2026-11-23' },
      next: { phaseId: 'p3', phaseName: 'Phase 3', startDate: '2026-11-24', keptScheduledStart: false, overlapsPhaseName: null },
    });
    await render();
    http.expectOne(SUMMARY).flush({ ...running, status: 'Ended', endedOn: '2026-11-23', weekOf: null,
      conclusion: { conclusion: 'Giảm 0,8 kg và 2 cm vòng eo', updatedAt: '2026-11-23T02:00:00+00:00', updatedBy: 'Coach' } });
    await render();

    expect(text('[role="status"]')).toBe('Đã lưu tổng kết. Phase 2 kết thúc 23/11, Phase 3 chạy từ 24/11.');
    expect(el.querySelector('fieldset')).toBeNull();
    expect((el.querySelector('#kl') as HTMLTextAreaElement).value).toBe('Giảm 0,8 kg và 2 cm vòng eo');
  });

  // @BR-f10-chuyen-phase-002: câu báo lỗi của server hiện nguyên văn
  it('shows the server message when ending is rejected', async () => {
    const { el, http, render, text } = await setup();

    (el.querySelector('button.cta') as HTMLButtonElement).click();
    http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' })
      .flush({ code: 'phase.conclusion_required', title: 'Nhập kết luận phase.' }, { status: 400, statusText: 'Bad Request' });
    await render();

    expect(text('[role="alert"]')).toBe('Nhập kết luận phase.');
  });

  // @BR-f10-chuyen-phase-006: phase Đã kết thúc — chỉ kết quả, kết luận (sửa được), lịch sử
  it('lets the coach revise the conclusion of an ended phase', async () => {
    const ended: PhaseSummaryView = { ...running, status: 'Ended', endedOn: '2026-11-25', weekOf: null, nextPhaseNote: 'Lean bulk',
      conclusion: { conclusion: 'Đạt cân nặng', updatedAt: null, updatedBy: null } };
    const { el, http, render, text } = await setup(ended);
    expect(el.querySelector('fieldset')).toBeNull();
    expect(el.querySelector('.next')).toBeNull();
    expect(text('.note-text')).toBe('Lean bulk');
    const kl = el.querySelector('#kl') as HTMLTextAreaElement;
    expect(kl.value).toBe('Đạt cân nặng');
    kl.value = 'Đạt cân nặng và vòng eo';
    kl.dispatchEvent(new Event('input'));

    (el.querySelector('button.save') as HTMLButtonElement).click();
    const req = http.expectOne({ method: 'PUT', url: '/api/admin/phases/p2/conclusion' });
    expect(req.request.body).toEqual({ conclusion: 'Đạt cân nặng và vòng eo' });
    req.flush({ conclusion: 'Đạt cân nặng và vòng eo', updatedAt: '2026-12-10T01:30:00+00:00', updatedBy: 'Coach' });
    await render();
    http.expectOne(SUMMARY).flush({ ...ended, conclusion: { conclusion: 'Đạt cân nặng và vòng eo', updatedAt: null, updatedBy: 'Coach' } });
    await render();

    expect(text('[role="status"]')).toBe('Đã lưu kết luận.');
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-summary.component.spec.ts"`
Expected: FAIL — `Cannot find module './phase-summary.component'`.

- [ ] **Step 4: Component AD07**

`frontend/projects/admin/src/app/plans/phase-summary.component.ts`:

```ts
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { problemCode, problemTitle } from '../exercises/exercises.api';
import { formatDayMonth } from './plan.models';
import {
  PhaseSummaryView, RESULT_LABEL, VERDICT_LABEL, historyText, nextPhaseText, resultEnd, resultStart, resultTarget, summaryBadge, summaryLead,
} from './phase-summary.models';
import { PlansApi } from './plans.api';

/** Lựa chọn "Xử lý phase" — khoá như `action` của prototype AdChuyenPhase (ket | gia | dung); `tiep` (tiếp tục phase Tạm dừng) *(suy ra)*. */
export type PhaseAction = 'ket' | 'gia' | 'dung' | 'tiep';

interface ActionOption {
  key: PhaseAction;
  title: string;
  description: string;
}

/**
 * @ADR-f10-chuyen-phase-006 (tech-design §3 UI): màn AD07 "Tổng kết và chuyển phase" — prototype AdChuyenPhase. Phase sống: kết quả so với chỉ tiêu, kết luận,
 * lý do và mục tiêu phase tiếp theo, phase kế tiếp, xử lý phase, lịch sử. Phase Đã kết thúc: kết quả, kết luận (sửa được), lịch sử. Mọi kiểm tra ở server;
 * câu báo lỗi hiện nguyên văn.
 */
@Component({
  selector: 'app-phase-summary',
  imports: [RouterLink],
  templateUrl: './phase-summary.component.html',
  styleUrl: './phase-summary.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseSummaryComponent implements OnInit {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();
  /** Route param `:phaseId`. */
  readonly phaseId = input.required<string>();

  private readonly plans = inject(PlansApi);

  protected readonly summary = signal<PhaseSummaryView | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly conclusion = signal('');
  protected readonly nextNote = signal('');
  protected readonly action = signal<PhaseAction>('ket');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly done = signal<string | null>(null);

  protected readonly resultLabel = RESULT_LABEL;
  protected readonly verdictLabel = VERDICT_LABEL;
  protected readonly resultTarget = resultTarget;
  protected readonly resultStart = resultStart;
  protected readonly resultEnd = resultEnd;
  protected readonly nextPhaseText = nextPhaseText;

  /** @ADR-f10-chuyen-phase-001: phase sống (Đang chạy / Tạm dừng) mới có khối "Xử lý phase". */
  protected readonly live = computed(() => {
    const status = this.summary()?.status;
    return status === 'Running' || status === 'Paused';
  });
  protected readonly ended = computed(() => this.summary()?.status === 'Ended');
  protected readonly lead = computed(() => {
    const s = this.summary();
    return s ? summaryLead(s) : '';
  });
  protected readonly badge = computed(() => {
    const s = this.summary();
    return s ? summaryBadge(s) : null;
  });
  /** Prototype liệt kê mới → cũ. */
  protected readonly history = computed(() => [...(this.summary()?.history ?? [])].reverse().map(historyText));
  protected readonly options = computed<ActionOption[]>(() => {
    const s = this.summary();
    return s ? this.optionsFor(s) : [];
  });
  protected readonly cta = computed(() => {
    const s = this.summary();
    return s ? this.ctaFor(this.action(), s) : '';
  });

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    try {
      const s = await firstValueFrom(this.plans.phaseSummary(this.phaseId()));
      this.summary.set(s);
      this.conclusion.set(s.conclusion?.conclusion ?? '');
      this.nextNote.set(s.nextPhaseNote ?? '');
      if (!this.options().some((o) => o.key === this.action())) this.action.set('ket');
      this.loadFailed.set(false);
    } catch {
      this.loadFailed.set(true);
    }
  }

  protected pick(key: PhaseAction): void {
    this.action.set(key);
    this.done.set(null);
    this.error.set(null);
  }

  protected async confirm(): Promise<void> {
    const s = this.summary();
    if (!s || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.done.set(null);
    try {
      this.done.set(await this.run(this.action(), s));
      await this.load();
    } catch (error) {
      this.error.set(problemTitle(error, 'Không lưu được thao tác. Vui lòng thử lại.'));
      if (problemCode(error) === 'phase.version_conflict') await this.load();
    } finally {
      this.busy.set(false);
    }
  }

  // @BR-f10-chuyen-phase-006: sửa / bổ sung kết luận phase đã kết thúc (*suy ra* — prototype chỉ có ô kết luận)
  protected async saveConclusion(): Promise<void> {
    const s = this.summary();
    if (!s || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.done.set(null);
    try {
      await firstValueFrom(this.plans.reviseConclusion(s.id, { conclusion: this.conclusion().trim() }));
      this.done.set('Đã lưu kết luận.');
      await this.load();
    } catch (error) {
      this.error.set(problemTitle(error, 'Không lưu được kết luận. Vui lòng thử lại.'));
    } finally {
      this.busy.set(false);
    }
  }

  /** Thực hiện lựa chọn đang chọn; trả câu báo thành công (prototype `doneText`). */
  private async run(_action: PhaseAction, s: PhaseSummaryView): Promise<string> {
    return this.end(s);
  }

  // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007: kết luận bắt buộc (server kiểm), lý do / mục tiêu tuỳ chọn; nextStart null = hôm nay (F06a)
  private async end(s: PhaseSummaryView): Promise<string> {
    const result = await firstValueFrom(this.plans.endPhase(s.id, {
      version: s.version,
      nextStart: null,
      reason: null,
      conclusion: this.conclusion().trim(),
      nextPhaseNote: this.nextNote().trim() || null,
    }));
    const endedOn = result.phase.endedOn ?? s.today;
    const next = result.next ? `, ${result.next.phaseName} chạy từ ${formatDayMonth(result.next.startDate)}` : '';
    return `Đã lưu tổng kết. ${s.name} kết thúc ${formatDayMonth(endedOn)}${next}.`;
  }

  // @BR-f10-chuyen-phase-001: phase Đang chạy hoặc Tạm dừng kết thúc được
  private optionsFor(s: PhaseSummaryView): ActionOption[] {
    return [this.endOption(s)];
  }

  /** Prototype: "Kết thúc đúng hạn 26/11" / "Phase 3 tự chạy từ 27/11."; kết thúc sớm / muộn, phase kế tiếp nháp hoặc không có *(suy ra)*. */
  private endOption(s: PhaseSummaryView): ActionOption {
    const title = s.today === s.endDate ? `Kết thúc đúng hạn ${formatDayMonth(s.endDate)}` : `Kết thúc hôm nay ${formatDayMonth(s.today)}`;
    const n = s.nextPhase;
    const description = !n
      ? 'Chưa có phase kế tiếp.'
      : n.status === 'Scheduled'
        ? `${n.name} tự chạy từ ${formatDayMonth(n.startDate > s.today ? n.startDate : s.today)}.`
        : `${n.name} còn là nháp, chưa tự chạy.`;
    return { key: 'ket', title, description };
  }

  /** Nguyên văn prototype: "Lưu tổng kết và kết thúc phase", "Gia hạn {phase}", "Tạm dừng {phase}"; "Tiếp tục {phase}" *(suy ra)*. */
  private ctaFor(action: PhaseAction, s: PhaseSummaryView): string {
    switch (action) {
      case 'gia':
        return `Gia hạn ${s.name}`;
      case 'dung':
        return `Tạm dừng ${s.name}`;
      case 'tiep':
        return `Tiếp tục ${s.name}`;
      default:
        return 'Lưu tổng kết và kết thúc phase';
    }
  }
}
```

`frontend/projects/admin/src/app/plans/phase-summary.component.html`:

```html
@if (loadFailed()) {
  <p class="msg" role="alert">Không tải được tổng kết phase. <button type="button" class="reload" (click)="load()">Tải lại</button></p>
}
@if (summary(); as s) {
  <nav aria-label="Đường dẫn" class="crumbs">
    <a routerLink="/dashboard">Dashboard</a><span aria-hidden="true">/</span><span class="here">{{ s.studentName }}</span>
  </nav>
  <header class="head">
    <div>
      <h1>Tổng kết {{ s.name }}</h1>
      <p class="lead">{{ lead() }}</p>
    </div>
    @if (badge(); as b) {
      <span class="badge" [class.ok]="b.tone === 'ok'" [class.paused]="b.tone === 'paused'" [class.ended]="b.tone === 'ended'"
            [class.warn]="b.tone === 'warn'">{{ b.text }}</span>
    }
  </header>

  <div class="body">
    <div class="main-col">
      <section class="results" aria-labelledby="h-kq">
        <h2 id="h-kq" class="sec">Kết quả so với chỉ tiêu</h2>
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Chỉ số</th><th scope="col">Chỉ tiêu</th><th scope="col">Đầu phase</th><th scope="col">Cuối phase</th><th scope="col">Đánh giá</th>
              </tr>
            </thead>
            <tbody>
              @for (r of s.results; track r.metric) {
                <tr>
                  <th scope="row">{{ resultLabel[r.metric] }}</th>
                  <td class="target">{{ resultTarget(r) }}</td>
                  <td>{{ resultStart(r) }}</td>
                  <td class="end">{{ resultEnd(r) }}</td>
                  <td>
                    <span class="verdict" [class.ok]="r.verdict === 'Met'" [class.warn]="r.verdict === 'NotMet'"
                          [class.none]="r.verdict === 'NoData' || r.verdict === 'NotEvaluated'">{{ verdictLabel[r.verdict] }}</span>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>

      <div class="field">
        <label for="kl">Kết luận phase</label>
        <textarea id="kl" rows="4" maxlength="2000" [value]="conclusion()" [disabled]="busy()"
                  (input)="conclusion.set($any($event.target).value)"></textarea>
        <span class="hint">Học viên thấy kết luận này trên trang Tiến độ.</span>
      </div>

      @if (ended()) {
        @if (s.nextPhaseNote) {
          <!-- *(suy ra)*: phase đã kết thúc — lý do / mục tiêu chỉ đọc (spec chỉ cho sửa kết luận — BR-f10-chuyen-phase-006) -->
          <div class="field">
            <span class="label-like">Lý do và mục tiêu phase tiếp theo</span>
            <p class="note-text">{{ s.nextPhaseNote }}</p>
          </div>
        }
        @if (error(); as e) {
          <p class="msg" role="alert">{{ e }}</p>
        }
        @if (done(); as d) {
          <p class="done" role="status">{{ d }}</p>
        }
        <button type="button" class="save" [disabled]="busy()" (click)="saveConclusion()">Lưu kết luận</button>
      } @else {
        <div class="field">
          <label for="ly">Lý do và mục tiêu phase tiếp theo</label>
          <textarea id="ly" rows="3" maxlength="2000" [value]="nextNote()" [disabled]="busy()"
                    (input)="nextNote.set($any($event.target).value)"></textarea>
        </div>
      }
    </div>

    <aside class="side">
      @if (live()) {
        @if (s.nextPhase; as n) {
          <section class="next" aria-labelledby="h-next">
            <h2 id="h-next">Phase kế tiếp</h2>
            <span class="next-name">{{ n.name }}</span>
            <span class="next-meta">{{ nextPhaseText(n) }}</span>
            <a [routerLink]="['/hoc-vien', id(), 'giao-an', n.id]">Mở giáo án {{ n.name }}</a>
          </section>
        }
        <fieldset class="act">
          <legend>Xử lý {{ s.name }}</legend>
          @for (o of options(); track o.key) {
            <label class="opt" [class.on]="action() === o.key">
              <input type="radio" name="act" [checked]="action() === o.key" [disabled]="busy()" (change)="pick(o.key)">
              <span><span class="opt-title">{{ o.title }}</span><span class="opt-desc">{{ o.description }}</span></span>
            </label>
          }
          @if (error(); as e) {
            <p class="msg" role="alert">{{ e }}</p>
          }
          @if (done(); as d) {
            <p class="done" role="status">{{ d }}</p>
          }
          <button type="button" class="cta" [disabled]="busy()" (click)="confirm()">{{ cta() }}</button>
        </fieldset>
      }
      <section class="history" aria-labelledby="h-ls">
        <h2 id="h-ls">Lịch sử trạng thái</h2>
        <ol>
          @for (line of history(); track $index) {
            <li>{{ line }}</li>
          }
        </ol>
      </section>
    </aside>
  </div>
}
```

`frontend/projects/admin/src/app/plans/phase-summary.component.scss`:

```scss
// Giá trị nguyên văn prototype AdChuyenPhase (tpl + factory page()) — .kv/sdd/f10-prototype-AdChuyenPhase.txt. Phần *(suy ra)* ghi rõ.
:host { display: flex; flex-direction: column; gap: 22px; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 44px) 48px; }
.crumbs { font-size: 14px; color: var(--muted); display: flex; gap: 8px; flex-wrap: wrap; }
.crumbs a { color: var(--muted); }
.crumbs .here { color: var(--ink); }
.head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 12px; align-items: flex-end; }
h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 43px; line-height: 1.05; }
.lead { margin: 6px 0 0; font-size: 14px; color: var(--ink2); }
.badge { border-radius: 999px; padding: 4px 12px; font-size: 13px; font-weight: 600; }
.badge.ok { background: var(--okBg); color: var(--okInk); }
.badge.paused { background: var(--pausedBg); color: var(--ink2); } // *(suy ra)* theo StatusBadge "paused"
.badge.ended { background: var(--pausedBg); color: var(--muted); } // *(suy ra)* theo StatusBadge "ended"
.badge.warn { background: var(--warnBg); color: var(--warn); } // *(suy ra)*

.body { display: flex; flex-wrap: wrap; gap: 22px; align-items: flex-start; }
.main-col { flex: 999 1 520px; min-width: 0; display: flex; flex-direction: column; gap: 18px; }
.results { display: flex; flex-direction: column; gap: 10px; }
.sec { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
.table-wrap { overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; background: var(--tableBg); }
table { width: 100%; min-width: 600px; border-collapse: collapse; font-size: 14px; font-variant-numeric: tabular-nums; }
thead th { padding: 12px 14px; font-weight: 500; font-size: 13px; color: var(--muted); text-align: left; border-bottom: 1px solid var(--line); }
tbody th, tbody td { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); }
tbody th { text-align: left; font-weight: 500; }
td.target { color: var(--ink2); }
td.end { font-weight: 600; }
.verdict { border-radius: 999px; padding: 3px 10px; font-size: 12px; font-weight: 600; }
.verdict.ok { background: var(--okBg); color: var(--okInk); }
.verdict.warn { background: var(--warnBg); color: var(--warn); }
.verdict.none { padding: 0; font-weight: 400; color: var(--muted); } // *(suy ra)*: "Chưa có số liệu" / "—"

.field { display: flex; flex-direction: column; gap: 6px; }
.field label, .label-like { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
textarea { box-sizing: border-box; width: 100%; border-radius: 14px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
  padding: 12px 14px; font: inherit; font-size: 15px; line-height: 1.5; resize: vertical; }
textarea::placeholder { color: var(--faint); }
.hint { font-size: 12px; color: var(--muted); }
.note-text { margin: 0; font-size: 15px; line-height: 1.5; color: var(--ink2); white-space: pre-line; } // *(suy ra)*

.side { flex: 1 1 320px; max-width: 420px; display: flex; flex-direction: column; gap: 12px; }
.next { background: var(--soft); border-radius: 14px; padding: 18px; display: flex; flex-direction: column; gap: 8px; }
.next h2 { margin: 0; font-size: 16px; font-weight: 600; color: var(--navInk); }
.next-name { font-family: var(--font-head); font-weight: 800; font-size: 26px; }
.next-meta { font-size: 14px; }
.next a { font-weight: 600; font-size: 14px; }
.act { margin: 0; min-width: 0; background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex;
  flex-direction: column; gap: 8px; }
legend { margin: 0; font-size: 16px; font-weight: 600; padding: 0 6px; }
.opt { display: flex; gap: 12px; align-items: flex-start; padding: 12px; border-radius: 14px; cursor: pointer; font-size: 15px; border: 1px solid var(--line); }
.opt.on { background: var(--soft); border: 1.5px solid var(--primary); }
.opt input { width: 18px; height: 18px; accent-color: var(--primary); margin: 2px 0 0; }
.opt-title { display: block; font-weight: 600; }
.opt-desc { display: block; font-size: 13px; color: var(--ink2); }
.done { margin: 0; padding: 10px 12px; border-radius: 12px; background: var(--okBg); color: var(--okInk); font-size: 14px; }
.msg { margin: 0; padding: 10px 12px; border-radius: 12px; background: var(--warnBg); color: var(--warn); font-size: 14px; } // *(suy ra)*
.cta { height: 50px; padding: 0 26px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary);
  font-family: var(--font-head); font-weight: 700; font-size: 20px; cursor: pointer; }
.cta:disabled, .save:disabled { opacity: .6; cursor: default; }
// *(suy ra)*: nút chính CLAUDE.md — 44px, bo 999px, nền primary, 14px / 600
.save { align-self: flex-start; height: 44px; padding: 0 22px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary);
  font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
.reload { margin-left: 8px; height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
  color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }

.history { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column; gap: 8px; }
.history h2 { margin: 0; font-size: 15px; font-weight: 600; }
.history ol { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 6px; font-size: 13px; color: var(--ink2); }

@media (max-width: 879.98px) { h1 { font-size: 38px; } }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-summary.component.spec.ts"`
Expected: PASS.

- [ ] **Step 5: Route, màn Giáo án bỏ panel kết thúc, rail "Tổng kết và chuyển phase"**

`frontend/projects/admin/src/app/app.routes.ts` — sau route `hoc-vien/:id/giao-an/:phaseId/phat-hanh` thêm:

```ts
      // F10: màn AdChuyenPhase (tech-design §3 UI — route tiếng Việt dưới /hoc-vien/:id/giao-an/:phaseId/…)
      {
        path: 'hoc-vien/:id/giao-an/:phaseId/tong-ket',
        loadComponent: () => import('./plans/phase-summary.component').then((m) => m.PhaseSummaryComponent),
        title: 'Tổng kết và chuyển phase — Khu vực coach',
      },
```

Xoá `frontend/projects/admin/src/app/plans/phase-end-panel.component.ts` và `phase-end-panel.component.spec.ts`:

```bash
git rm frontend/projects/admin/src/app/plans/phase-end-panel.component.ts frontend/projects/admin/src/app/plans/phase-end-panel.component.spec.ts
```

`frontend/projects/admin/src/app/plans/phase-list.component.ts`:
- Thay khối import

```ts
import {
  EndPhaseResult, PHASE_STATUS_LABEL, PHASE_STATUS_TONE, PhaseListItem, SESSIONS_PER_WEEK_OPTIONS, STUDENT_ENDED_NOTICE, WEEK_OPTIONS, formatDateRange, formatDayMonth, todayIso, vietnamTodayIso,
} from './plan.models';
import { PhaseCloneComponent } from './phase-clone.component';
import { PhaseEndPanelComponent } from './phase-end-panel.component';
import { PlansApi } from './plans.api';
```

bằng

```ts
import {
  PHASE_STATUS_LABEL, PHASE_STATUS_TONE, PhaseListItem, SESSIONS_PER_WEEK_OPTIONS, STUDENT_ENDED_NOTICE, WEEK_OPTIONS, formatDateRange, formatDayMonth, todayIso,
} from './plan.models';
import { PhaseCloneComponent } from './phase-clone.component';
import { PlansApi } from './plans.api';
```

- Thay `imports: [RouterLink, StatusBadgeComponent, PhaseCloneComponent, PhaseEndPanelComponent],` bằng `imports: [RouterLink, StatusBadgeComponent, PhaseCloneComponent],`
- Thay khối template

```html
              <!-- @BR-f06a-phat-hanh-vong-doi-019 @ADR-f06a-phat-hanh-vong-doi-009: cả khi học viên đã kết thúc coaching -->
              @if (p.status === 'Running' && ending() !== p.id) {
                <button type="button" class="secondary end" [disabled]="busy()" (click)="openEnd(p)">Kết thúc phase</button>
              }
              @if (ending() === p.id) {
                <app-phase-end-panel [phase]="p" [next]="nextDue()" [today]="today()" (ended)="onEnded(p, $event)" (cancelled)="ending.set(null)" />
              }
```

bằng

```html
              <!-- @ADR-f10-chuyen-phase-006 (tech-design §3 UI): kết thúc / gia hạn / tạm dừng / tiếp tục ở màn AD07; phase Đã kết thúc → xem, sửa kết luận
                   (BR-f10-chuyen-phase-006) — cả khi học viên đã kết thúc coaching (BR-f10-chuyen-phase-025) -->
              @if (p.status === 'Running' || p.status === 'Paused' || p.status === 'Ended') {
                <a class="secondary end" [routerLink]="['/hoc-vien', id(), 'giao-an', p.id, 'tong-ket']">{{ p.status === 'Ended' ? 'Xem tổng kết' : 'Tổng kết và chuyển phase' }}</a>
              }
```

- Trong `styles` thay `.secondary.end { height: 40px; } /* nút phụ trong dòng — 40px như control trong bảng */` bằng

```css
    .secondary.end { height: 40px; box-sizing: border-box; display: inline-flex; align-items: center; text-decoration: none; } /* nút phụ trong dòng — 40px như control trong bảng */
```

- Xoá các thành viên: `ending`, `today`, `nextDue` (cả comment phía trên mỗi cái), method `openEnd`, method `onEnded` (cả comment).

`frontend/projects/admin/src/app/plans/phase-list.component.spec.ts` — xoá toàn bộ khối `describe('kết thúc phase', …)` (từ dòng `  // @ADR-f06a-phat-hanh-vong-doi-013: kết thúc phase từ màn Giáo án (*suy ra*)` tới `  });` ngay trước `});` cuối file) và thay bằng:

```ts
  // @ADR-f10-chuyen-phase-006 (tech-design §3 UI): không còn panel kết thúc — dòng phase sống / đã kết thúc dẫn tới màn AD07
  describe('tổng kết phase', () => {
    const running: PhaseListItem = { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Running' };
    const paused: PhaseListItem = { id: 'p4', name: 'Phase 4', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Paused' };
    const ended: PhaseListItem = {
      id: 'p1', name: 'Phase 1', startDate: '2026-10-13', endDate: '2026-11-09', weeks: 4, status: 'Ended', endedOn: '2026-11-05',
    };

    // @BR-f06a-phat-hanh-vong-doi-020: dòng phase Kết thúc ghi ngày kết thúc thực tế
    it('shows the actual end date of an ended phase', async () => {
      const { el } = await setup([ended, running]);

      expect(el.querySelectorAll('li.phase .meta')[0].textContent?.trim()).toBe('13/10–09/11 · 4 tuần · kết thúc 05/11');
    });

    it('links live and ended phases to the summary screen', async () => {
      const { el } = await setup([ended, running, draft]);

      const rows = [...el.querySelectorAll('li.phase')];
      expect(rows.map((r) => r.querySelector('a.end')?.getAttribute('href') ?? null))
        .toEqual(['/hoc-vien/s1/giao-an/p1/tong-ket', '/hoc-vien/s1/giao-an/p2/tong-ket', null]);
      expect(rows.map((r) => r.querySelector('a.end')?.textContent?.trim() ?? null)).toEqual(['Xem tổng kết', 'Tổng kết và chuyển phase', null]);
      expect(el.querySelector('app-phase-end-panel')).toBeNull();
    });

    // @ADR-f10-chuyen-phase-001: badge "Tạm dừng" (nền --pausedBg)
    it('labels a paused phase Tạm dừng and links it to the summary', async () => {
      const { el } = await setup([paused]);

      expect(el.querySelector('li.phase dbx-status-badge')?.textContent?.trim()).toBe('Tạm dừng');
      expect(el.querySelector('li.phase a.end')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/p4/tong-ket');
    });
  });
```

  Nếu sau khi xoá `beforeEach` không còn dùng trong file, bỏ `beforeEach` khỏi dòng `import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';`.

`frontend/projects/admin/src/app/shell/viewed-student.ts` — thêm:

```ts
const SUMMARY_URL = /^\/hoc-vien\/[^/?#]+\/giao-an\/[^/?#]+\/tong-ket(?:[/?#]|$)/;
const PLAN_URL = /^\/hoc-vien\/[^/?#]+\/giao-an(?:[/?#]|$)/;

/** Mục đang mở trong khối "Đang xem học viên": màn tổng kết (AD07), Giáo án (mọi màn dưới /giao-an) hoặc không mục nào. */
export function viewedSection(url: string): 'giao-an' | 'tong-ket' | null {
  if (SUMMARY_URL.test(url)) return 'tong-ket';
  return PLAN_URL.test(url) ? 'giao-an' : null;
}
```

`frontend/projects/admin/src/app/shell/viewed-student.spec.ts` — thêm test (giữ test cũ):

```ts
  // @ADR-f10-chuyen-phase-006: rail đánh dấu "Tổng kết và chuyển phase" trên màn AD07, "Giáo án" trên các màn giáo án khác
  it('tells which student item is open', () => {
    expect(viewedSection('/hoc-vien/s1/giao-an/p2/tong-ket')).toBe('tong-ket');
    expect(viewedSection('/hoc-vien/s1/giao-an/p2')).toBe('giao-an');
    expect(viewedSection('/hoc-vien/s1/giao-an')).toBe('giao-an');
    expect(viewedSection('/hoc-vien/s1/giao-an?x=1')).toBe('giao-an');
    expect(viewedSection('/hoc-vien/s1')).toBeNull();
  });
```

  và thêm `viewedSection` vào dòng import của spec (`import { viewedSection, viewedStudentId } from './viewed-student';`).

`frontend/projects/admin/src/app/shell/admin-shell.component.ts`:
- Thêm import `import { PlansApi } from '../plans/plans.api';` và đổi `import { viewedStudentId } from './viewed-student';` thành `import { viewedSection, viewedStudentId } from './viewed-student';`.
- Trong template thay

```html
              <a class="sub" [routerLink]="['/hoc-vien', v.id, 'giao-an']" routerLinkActive ariaCurrentWhenActive="page">Giáo án</a>
```

bằng

```html
              <a class="sub" [routerLink]="['/hoc-vien', v.id, 'giao-an']" [attr.aria-current]="section() === 'giao-an' ? 'page' : null">Giáo án</a>
              <!-- @ADR-f10-chuyen-phase-006: mục prototype AdChuyenPhase — trỏ tới phase sống (Đang chạy / Tạm dừng); không có → ẩn -->
              @if (livePhaseId(); as phaseId) {
                <a class="sub" [routerLink]="['/hoc-vien', v.id, 'giao-an', phaseId, 'tong-ket']"
                   [attr.aria-current]="section() === 'tong-ket' ? 'page' : null">Tổng kết và chuyển phase</a>
              }
```

- Trong lớp, sau `private readonly students = inject(StudentsApi);` thêm `private readonly plans = inject(PlansApi);`, và sau property `viewed` thêm:

```ts
  /** Mục đang mở trong khối "Đang xem học viên" (Giáo án / Tổng kết và chuyển phase) — chỉ một mục mang aria-current. */
  protected readonly section = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => viewedSection(e.urlAfterRedirects)),
      startWith(viewedSection(this.router.url)),
    ),
    { initialValue: null },
  );

  /** @ADR-f10-chuyen-phase-001: phase sống (Đang chạy / Tạm dừng) của học viên đang xem; tải lại khi đổi học viên. */
  protected readonly livePhaseId = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => viewedStudentId(e.urlAfterRedirects)),
      startWith(viewedStudentId(this.router.url)),
      distinctUntilChanged(),
      switchMap((id) => id === null
        ? of(null)
        : this.plans.listPhases(id).pipe(
            map((list) => list.find((p) => p.status === 'Running' || p.status === 'Paused')?.id ?? null),
            catchError(() => of(null)),
            startWith(null),
          )),
    ),
    { initialValue: null },
  );
```

`frontend/projects/admin/src/app/shell/admin-shell.component.spec.ts` — thêm test sau test "shows the viewed student block…":

```ts
  // @ADR-f10-chuyen-phase-006: mục "Tổng kết và chuyển phase" trỏ tới phase sống; chỉ mục đang mở mang aria-current
  it('adds Tổng kết và chuyển phase for the live phase of the viewed student', async () => {
    const { fixture, http, el } = setup([
      { path: 'hoc-vien/:id/giao-an', component: BlankPage },
      { path: 'hoc-vien/:id/giao-an/:phaseId/tong-ket', component: BlankPage },
    ]);
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/hoc-vien/s1/giao-an/p2/tong-ket');
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Phạm Hoàng Quân' });
    http.expectOne('/api/admin/students/s1/phases').flush([
      { id: 'p1', name: 'Phase 1', startDate: '2026-10-13', endDate: '2026-11-09', weeks: 4, status: 'Ended' },
      { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Paused' },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    const links = [...el.querySelectorAll('.viewing a')];
    expect(links.map((a) => [a.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['Hồ sơ', '/hoc-vien/s1'],
      ['Giáo án', '/hoc-vien/s1/giao-an'],
      ['Tổng kết và chuyển phase', '/hoc-vien/s1/giao-an/p2/tong-ket'],
    ]);
    expect(links.filter((a) => a.getAttribute('aria-current') === 'page').map((a) => a.textContent?.trim())).toEqual(['Tổng kết và chuyển phase']);
  });
```

- [ ] **Step 6: Chạy toàn bộ FE admin + kiểu + build — PASS**

Run: `cd frontend && npx ng test admin --watch=false && npx tsc -p projects/admin/tsconfig.app.json --noEmit && npx ng build admin`
Expected: PASS (test cũ của shell vẫn chỉ thấy Hồ sơ + Giáo án vì request danh sách phase không được trả lời).

- [ ] **Step 7: So trực quan với prototype ở 390px và 1280px**

Chạy hệ thống local (`docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait`), dựng một học viên có phase Đang chạy (API như e2e Task 10), mở `http://localhost:4200/hoc-vien/<id>/giao-an/<phaseId>/tong-ket` cạnh trang `AdChuyenPhase` của `docs/duobexiuuu-coaching-design.html` ở độ rộng 390px và 1280px. Kiểm: cỡ h1 43px (38px dưới 880px), bảng 5 cột cuộn ngang trong khung bo 12px, ô kết luận bo 14px chữ 15px, thẻ "Phase kế tiếp" nền `--soft`, nhãn lựa chọn đang chọn viền 1.5px primary, nút CTA cao 50px chữ Barlow 20px, khối lịch sử chữ 13px. Chỉnh SCSS cho khớp nếu lệch; ghi giá trị đã chỉnh vào comment `// prototype`.

- [ ] **Step 8: Commit**

```bash
git add frontend/projects/admin/src/app/plans/phase-summary.models.ts frontend/projects/admin/src/app/plans/phase-summary.models.spec.ts \
  frontend/projects/admin/src/app/plans/phase-summary.component.ts frontend/projects/admin/src/app/plans/phase-summary.component.html \
  frontend/projects/admin/src/app/plans/phase-summary.component.scss frontend/projects/admin/src/app/plans/phase-summary.component.spec.ts \
  frontend/projects/admin/src/app/plans/plan.models.ts frontend/projects/admin/src/app/plans/plans.api.ts \
  frontend/projects/admin/src/app/plans/phase-list.component.ts frontend/projects/admin/src/app/plans/phase-list.component.spec.ts \
  frontend/projects/admin/src/app/app.routes.ts frontend/projects/admin/src/app/shell/admin-shell.component.ts \
  frontend/projects/admin/src/app/shell/admin-shell.component.spec.ts frontend/projects/admin/src/app/shell/viewed-student.ts \
  frontend/projects/admin/src/app/shell/viewed-student.spec.ts
git commit -F - <<'MSG'
feat(admin-web): F10 T9 màn tổng kết và chuyển phase (AdChuyenPhase)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
MSG
```

---

### Task 10: [UI] AD07 — gia hạn, tạm dừng, tiếp tục (xem trước, xác nhận lịch / đề xuất lùi) + e2e `@web`

**Files:**
- Modify: `frontend/projects/admin/src/app/plans/phase-summary.models.ts`, `phase-summary.models.spec.ts`, `plans.api.ts`
- Modify: `frontend/projects/admin/src/app/plans/phase-summary.component.ts`, `.html`, `.scss`, `.spec.ts`
- Modify: `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` (+1 scenario `@web`)
- Create: `frontend/e2e/steps/phase-summary.steps.ts`; Modify: `frontend/e2e/support/world.ts`

**Interfaces:**
- Consumes: Task 3 `GET …/resume-preview`, `POST …/resume`; Task 4 extension `shifts`; Task 5 `GET …/extend-preview?weeks=`, `POST …/extend`; Task 2 `POST …/pause`; Task 9 `PhaseSummaryComponent`, `PhaseAction`, `phase-summary.models.ts`; e2e có sẵn `E2EWorld`, `ADMIN`, `ADMIN_URL`, `expect`, bước `coach {string} đã đăng nhập`.
- Produces:
  ```ts
  // phase-summary.models.ts
  export interface ShiftItem { phaseId: string; name: string; previousStart: string; newStart: string; }
  export interface ShiftPreview { newEndDate: string; shifts: ShiftItem[]; }
  export interface ResumeSession { date: string; name: string; }
  export interface ResumePreview { resumeOn: string; pausedDays: number; newEndDate: string; remainingSessions: ResumeSession[]; shifts: ShiftItem[]; }
  export interface ConfirmedShift { phaseId: string; newStart: string; }
  export interface ExtendPhaseBody { version: string; weeks: number; reason: string | null; shifts: ConfirmedShift[]; }
  export interface PausePhaseBody { version: string; reason: string | null; }
  export interface ResumePhaseBody { version: string; scheduleConfirmed: boolean; reason: string | null; shifts: ConfirmedShift[]; }
  export function shiftText(shifts: ShiftItem[]): string;
  // plans.api.ts: extendPreview(id, weeks), extendPhase(id, body), pausePhase(id, body), resumePreview(id), resumePhase(id, body)
  // e2e: E2EWorld.summaryPlan; bước "hôm nay là {string} theo giờ Việt Nam", "học viên {string} có phase {string} đang chạy từ hôm nay, {int} tuần", …
  ```

**Owns:** — (UI)

- [ ] **Step 1: Test model + component cho gia hạn / tạm dừng / tiếp tục (đỏ)**

`frontend/projects/admin/src/app/plans/phase-summary.models.spec.ts` — thêm `shiftText` vào import và thêm test trong `describe`:

```ts
  // prototype: "Kết thúc 03/12. Phase 3 dời sang 04/12."
  it('describes each shifted phase like the prototype', () => {
    expect(shiftText([{ phaseId: 'p3', name: 'Phase 3', previousStart: '2026-11-27', newStart: '2026-12-04' }])).toBe(' Phase 3 dời sang 04/12.');
    expect(shiftText([])).toBe('');
  });
```

`frontend/projects/admin/src/app/plans/phase-summary.component.spec.ts` — thêm vào cuối `describe('PhaseSummaryComponent', …)`:

```ts
  const option = (el: HTMLElement, title: string) =>
    [...el.querySelectorAll('label.opt')].find((l) => l.querySelector('.opt-title')?.textContent?.trim().startsWith(title))!;

  // @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012: chọn gia hạn → xem trước (kết thúc mới + phase bị lùi, câu prototype); gửi lại đúng đề xuất đã xem
  it('extends with the shift proposal the coach saw', async () => {
    const { el, http, render, text } = await setup();

    (option(el, 'Gia hạn').querySelector('input') as HTMLInputElement).click();
    await render();
    http.expectOne('/api/admin/phases/p2/extend-preview?weeks=1').flush({
      newEndDate: '2026-12-03', shifts: [{ phaseId: 'p3', name: 'Phase 3', previousStart: '2026-11-27', newStart: '2026-12-04' }],
    });
    await render();
    expect(option(el, 'Gia hạn').querySelector('.opt-title')?.textContent?.trim()).toBe('Gia hạn thêm 1 tuần');
    expect(option(el, 'Gia hạn').querySelector('.opt-desc')?.textContent?.trim()).toBe('Kết thúc 03/12. Phase 3 dời sang 04/12.');
    expect(text('button.cta')).toBe('Gia hạn Phase 2');

    (el.querySelector('button.cta') as HTMLButtonElement).click();
    const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/extend' });
    expect(req.request.body).toEqual({ version: 'v1', weeks: 1, reason: null, shifts: [{ phaseId: 'p3', newStart: '2026-12-04' }] });
    req.flush({ id: 'p2', endDate: '2026-12-03' });
    await render();
    http.expectOne(SUMMARY).flush({ ...running, weeks: 5, endDate: '2026-12-03' });
    await render();
    http.expectOne('/api/admin/phases/p2/extend-preview?weeks=1').flush({ newEndDate: '2026-12-10', shifts: [] });
    await render();

    expect(text('[role="status"]')).toBe('Đã gia hạn Phase 2 đến 03/12.');
  });

  // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-029: tạm dừng kèm lý do tuỳ chọn; câu prototype
  it('pauses the phase', async () => {
    const { el, http, render, text } = await setup();

    (option(el, 'Tạm dừng').querySelector('input') as HTMLInputElement).click();
    await render();
    expect(option(el, 'Tạm dừng').querySelector('.opt-desc')?.textContent?.trim()).toBe('Giữ lịch còn lại, coach xác nhận lịch khi tiếp tục.');
    const reason = el.querySelector('#reason') as HTMLTextAreaElement;
    reason.value = 'Chấn thương nhẹ';
    reason.dispatchEvent(new Event('input'));
    (el.querySelector('button.cta') as HTMLButtonElement).click();
    const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/pause' });
    expect(req.request.body).toEqual({ version: 'v1', reason: 'Chấn thương nhẹ' });
    req.flush({ id: 'p2', status: 'Paused' });
    await render();
    http.expectOne(SUMMARY).flush({ ...running, status: 'Paused', pausedSince: '2026-11-23' });
    await render();

    expect(text('[role="status"]')).toBe('Đã tạm dừng Phase 2.');
    expect([...el.querySelectorAll('.opt-title')].map((t) => t.textContent?.trim()))
      .toEqual(['Kết thúc hôm nay 23/11', 'Tiếp tục hôm nay 23/11']);
  });

  // @BR-f10-chuyen-phase-019: tiếp tục chỉ gửi được sau khi coach tick đã xem lịch sau khi lùi
  it('resumes only after the coach confirms the shifted schedule', async () => {
    const { el, http, render, text } = await setup({ ...running, status: 'Paused', pausedSince: '2026-11-20' });

    (option(el, 'Tiếp tục').querySelector('input') as HTMLInputElement).click();
    await render();
    http.expectOne('/api/admin/phases/p2/resume-preview').flush({
      resumeOn: '2026-11-23', pausedDays: 3, newEndDate: '2026-11-29', remainingSessions: [{ date: '2026-11-24', name: 'Push' }], shifts: [],
    });
    await render();
    expect(option(el, 'Tiếp tục').querySelector('.opt-desc')?.textContent?.trim()).toBe('Dừng 3 ngày. Kết thúc 29/11, còn 1 buổi.');
    expect([...el.querySelectorAll('.schedule li')].map((li) => li.textContent?.trim())).toEqual(['24/11 · Push']);
    expect((el.querySelector('button.cta') as HTMLButtonElement).disabled).toBe(true);

    (el.querySelector('label.confirm input') as HTMLInputElement).click();
    await render();
    (el.querySelector('button.cta') as HTMLButtonElement).click();
    const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/resume' });
    expect(req.request.body).toEqual({ version: 'v1', scheduleConfirmed: true, reason: null, shifts: [] });
    req.flush({ id: 'p2', status: 'Running', endDate: '2026-11-29' });
    await render();
    http.expectOne(SUMMARY).flush({ ...running, endDate: '2026-11-29' });
    await render();

    expect(text('[role="status"]')).toBe('Đã tiếp tục Phase 2, kết thúc 29/11.');
  });
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-summary.*.spec.ts"`
Expected: FAIL — `shiftText` chưa có; component chưa có lựa chọn Gia hạn / Tạm dừng / Tiếp tục.

- [ ] **Step 2: Model + API**

`frontend/projects/admin/src/app/plans/phase-summary.models.ts` — thêm cuối file:

```ts
/** @ADR-f10-chuyen-phase-003: một phase Đã lên lịch bị lùi trong đề xuất (server tính). */
export interface ShiftItem {
  phaseId: string;
  name: string;
  previousStart: string;
  newStart: string;
}

/** @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012: GET …/extend-preview?weeks=. */
export interface ShiftPreview {
  newEndDate: string;
  shifts: ShiftItem[];
}

export interface ResumeSession {
  date: string;
  name: string;
}

/** @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-024: GET …/resume-preview. */
export interface ResumePreview {
  resumeOn: string;
  pausedDays: number;
  newEndDate: string;
  remainingSessions: ResumeSession[];
  shifts: ShiftItem[];
}

/** Một dòng đề xuất lùi coach đã xem và xác nhận (gửi lại nguyên văn — NFR-f10-chuyen-phase-003). */
export interface ConfirmedShift {
  phaseId: string;
  newStart: string;
}

export interface ExtendPhaseBody {
  version: string;
  weeks: number;
  reason: string | null;
  shifts: ConfirmedShift[];
}

export interface PausePhaseBody {
  version: string;
  reason: string | null;
}

export interface ResumePhaseBody {
  version: string;
  scheduleConfirmed: boolean;
  reason: string | null;
  shifts: ConfirmedShift[];
}

/** Prototype "Phase 3 dời sang 04/12." — mỗi phase bị lùi một câu (mở đầu bằng dấu cách để nối sau câu trước). */
export function shiftText(shifts: ShiftItem[]): string {
  return shifts.map((s) => ` ${s.name} dời sang ${formatDayMonth(s.newStart)}.`).join('');
}
```

`frontend/projects/admin/src/app/plans/plans.api.ts`:
- Đổi import phase-summary thành `import { ExtendPhaseBody, PausePhaseBody, PhaseConclusion, PhaseSummaryView, ResumePhaseBody, ResumePreview, ReviseConclusionBody, ShiftPreview } from './phase-summary.models';`
- Sau method `reviseConclusion` thêm:

```ts
  /** @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012: ngày kết thúc mới + đề xuất lùi nếu gia hạn `weeks` tuần. */
  extendPreview(id: string, weeks: number): Observable<ShiftPreview> {
    return this.http.get<ShiftPreview>(this.url(`/phases/${id}/extend-preview`), { params: { weeks } });
  }

  /** @BR-f10-chuyen-phase-008: 200 = phase sau khi gia hạn (version mới). */
  extendPhase(id: string, body: ExtendPhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/extend`), body);
  }

  /** @BR-f10-chuyen-phase-014 */
  pausePhase(id: string, body: PausePhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/pause`), body);
  }

  /** @BR-f10-chuyen-phase-019: lịch sau khi lùi nếu tiếp tục hôm nay. */
  resumePreview(id: string): Observable<ResumePreview> {
    return this.http.get<ResumePreview>(this.url(`/phases/${id}/resume-preview`));
  }

  /** @BR-f10-chuyen-phase-018 */
  resumePhase(id: string, body: ResumePhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/resume`), body);
  }
```

- [ ] **Step 3: Component — ba lựa chọn mới**

`frontend/projects/admin/src/app/plans/phase-summary.component.ts`:
- Thay dòng import `import { formatDayMonth } from './plan.models';` bằng `import { addDays, formatDayMonth } from './plan.models';`
- Thay khối import phase-summary.models bằng:

```ts
import {
  PhaseSummaryView, RESULT_LABEL, ResumePreview, ShiftPreview, VERDICT_LABEL, historyText, nextPhaseText, resultEnd, resultStart, resultTarget, shiftText,
  summaryBadge, summaryLead,
} from './phase-summary.models';
```

- Sau `protected readonly done = signal<string | null>(null);` thêm:

```ts
  // @BR-f10-chuyen-phase-009: số tuần gia hạn (mặc định 1 như prototype "Gia hạn thêm 1 tuần")
  protected readonly extendWeeks = signal(1);
  // @BR-f10-chuyen-phase-029: lý do tuỳ chọn của tạm dừng / tiếp tục / gia hạn
  protected readonly reason = signal('');
  protected readonly extendPreview = signal<ShiftPreview | null>(null);
  protected readonly resumePreview = signal<ResumePreview | null>(null);
  // @BR-f10-chuyen-phase-019: coach đã xem lịch sau khi lùi
  protected readonly scheduleConfirmed = signal(false);
  protected readonly day = formatDayMonth;
  /** @BR-f10-chuyen-phase-009: 1 … (52 − số tuần hiện tại). */
  protected readonly weekChoices = computed(() => Array.from({ length: Math.max(0, 52 - (this.summary()?.weeks ?? 52)) }, (_, i) => i + 1));
```

- Thay method `pick` bằng:

```ts
  protected pick(key: PhaseAction): void {
    this.action.set(key);
    this.done.set(null);
    this.error.set(null);
    this.reason.set('');
    this.scheduleConfirmed.set(false);
    if (key === 'gia') void this.loadExtendPreview();
    if (key === 'tiep') void this.loadResumePreview();
  }

  protected setWeeks(weeks: number): void {
    this.extendWeeks.set(weeks);
    void this.loadExtendPreview();
  }
```

- Thay method `confirm` bằng:

```ts
  protected async confirm(): Promise<void> {
    const s = this.summary();
    if (!s || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.done.set(null);
    try {
      this.done.set(await this.run(this.action(), s));
      this.scheduleConfirmed.set(false);
      this.reason.set('');
      await this.load();
      if (this.action() === 'gia') await this.loadExtendPreview();
    } catch (error) {
      this.error.set(problemTitle(error, 'Không lưu được thao tác. Vui lòng thử lại.'));
      const code = problemCode(error);
      if (code === 'phase.version_conflict') await this.load();
      // NFR-f10-chuyen-phase-003: đề xuất đã cũ / chưa xác nhận → xem đề xuất mới (câu báo của server giữ nguyên)
      if (code === 'phase.shift_stale' || code === 'phase.shift_confirmation_required') {
        if (this.action() === 'gia') await this.loadExtendPreview();
        if (this.action() === 'tiep') await this.loadResumePreview();
      }
    } finally {
      this.busy.set(false);
    }
  }
```

- Thay method `run` bằng:

```ts
  /** Thực hiện lựa chọn đang chọn; trả câu báo thành công (prototype `doneText`; tiếp tục *(suy ra)*). */
  private async run(action: PhaseAction, s: PhaseSummaryView): Promise<string> {
    switch (action) {
      case 'gia':
        return this.extend(s);
      case 'dung':
        return this.pause(s);
      case 'tiep':
        return this.resume(s);
      default:
        return this.end(s);
    }
  }

  // @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-012: gửi lại đúng đề xuất lùi coach đang thấy (server tính lại — NFR-f10-chuyen-phase-003)
  private async extend(s: PhaseSummaryView): Promise<string> {
    const shifts = (this.extendPreview()?.shifts ?? []).map((x) => ({ phaseId: x.phaseId, newStart: x.newStart }));
    const phase = await firstValueFrom(this.plans.extendPhase(s.id, {
      version: s.version, weeks: this.extendWeeks(), reason: this.reason().trim() || null, shifts,
    }));
    return `Đã gia hạn ${s.name} đến ${formatDayMonth(phase.endDate)}.`;
  }

  // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015
  private async pause(s: PhaseSummaryView): Promise<string> {
    await firstValueFrom(this.plans.pausePhase(s.id, { version: s.version, reason: this.reason().trim() || null }));
    return `Đã tạm dừng ${s.name}.`;
  }

  // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-024
  private async resume(s: PhaseSummaryView): Promise<string> {
    const shifts = (this.resumePreview()?.shifts ?? []).map((x) => ({ phaseId: x.phaseId, newStart: x.newStart }));
    const phase = await firstValueFrom(this.plans.resumePhase(s.id, {
      version: s.version, scheduleConfirmed: this.scheduleConfirmed(), reason: this.reason().trim() || null, shifts,
    }));
    return `Đã tiếp tục ${s.name}, kết thúc ${formatDayMonth(phase.endDate)}.`;
  }

  // @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012: ngày kết thúc mới + đề xuất lùi (server tính)
  private async loadExtendPreview(): Promise<void> {
    const s = this.summary();
    if (!s) return;
    this.extendPreview.set(null);
    try {
      this.extendPreview.set(await firstValueFrom(this.plans.extendPreview(s.id, this.extendWeeks())));
    } catch (error) {
      this.error.set(problemTitle(error, 'Không xem trước được gia hạn. Vui lòng thử lại.'));
    }
  }

  // @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-024: lịch sau khi lùi + đề xuất lùi
  private async loadResumePreview(): Promise<void> {
    const s = this.summary();
    if (!s) return;
    this.resumePreview.set(null);
    try {
      this.resumePreview.set(await firstValueFrom(this.plans.resumePreview(s.id)));
    } catch (error) {
      this.error.set(problemTitle(error, 'Không xem trước được lịch. Vui lòng thử lại.'));
    }
  }
```

- Thay method `optionsFor` bằng:

```ts
  // @BR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-018: Đang chạy → kết thúc / gia hạn / tạm dừng
  // (prototype); Tạm dừng → kết thúc / tiếp tục *(suy ra)*
  private optionsFor(s: PhaseSummaryView): ActionOption[] {
    return s.status === 'Paused'
      ? [this.endOption(s), this.resumeOption(s)]
      : [this.endOption(s), this.extendOption(s), this.pauseOption()];
  }

  /** Prototype: "Gia hạn thêm 1 tuần" / "Kết thúc 03/12. Phase 3 dời sang 04/12." — trước khi có xem trước: ngày kết thúc theo số tuần. */
  private extendOption(s: PhaseSummaryView): ActionOption {
    const weeks = this.extendWeeks();
    const preview = this.extendPreview();
    const description = preview
      ? `Kết thúc ${formatDayMonth(preview.newEndDate)}.${shiftText(preview.shifts)}`
      : `Kết thúc ${formatDayMonth(addDays(s.endDate, 7 * weeks))}.`;
    return { key: 'gia', title: `Gia hạn thêm ${weeks} tuần`, description };
  }

  /** Nguyên văn prototype. */
  private pauseOption(): ActionOption {
    return { key: 'dung', title: 'Tạm dừng', description: 'Giữ lịch còn lại, coach xác nhận lịch khi tiếp tục.' };
  }

  /** *(suy ra)*: "Tiếp tục hôm nay dd/MM" / "Dừng N ngày. Kết thúc dd/MM, còn K buổi." + phase bị lùi. */
  private resumeOption(s: PhaseSummaryView): ActionOption {
    const preview = this.resumePreview();
    const description = preview
      ? `Dừng ${preview.pausedDays} ngày. Kết thúc ${formatDayMonth(preview.newEndDate)}, còn ${preview.remainingSessions.length} buổi.${shiftText(preview.shifts)}`
      : 'Xem lịch sau khi lùi rồi xác nhận.';
    return { key: 'tiep', title: `Tiếp tục hôm nay ${formatDayMonth(s.today)}`, description };
  }
```

`frontend/projects/admin/src/app/plans/phase-summary.component.html` — thay toàn bộ khối `<fieldset class="act">…</fieldset>` bằng:

```html
        <fieldset class="act">
          <legend>Xử lý {{ s.name }}</legend>
          @for (o of options(); track o.key) {
            <label class="opt" [class.on]="action() === o.key">
              <input type="radio" name="act" [checked]="action() === o.key" [disabled]="busy()" (change)="pick(o.key)">
              <span><span class="opt-title">{{ o.title }}</span><span class="opt-desc">{{ o.description }}</span></span>
            </label>
          }
          @if (action() === 'gia') {
            <!-- @BR-f10-chuyen-phase-009 *(suy ra)*: số tuần gia hạn — select kiểu "Số tuần của phase" màn Giáo án -->
            <div class="sub-field">
              <label for="weeks">Số tuần gia hạn</label>
              <select id="weeks" class="ctl" [disabled]="busy()" (change)="setWeeks(+$any($event.target).value)">
                @for (w of weekChoices(); track w) {
                  <option [value]="w" [selected]="w === extendWeeks()">{{ w }} tuần</option>
                }
              </select>
            </div>
          }
          @if (action() === 'tiep') {
            @if (resumePreview(); as p) {
              <!-- @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-021 *(suy ra)*: lịch sau khi lùi — buổi còn lại -->
              <div class="schedule">
                <span class="schedule-title">Lịch sau khi lùi</span>
                <ul>
                  @for (x of p.remainingSessions; track x.date) {
                    <li>{{ day(x.date) }} · {{ x.name }}</li>
                  } @empty {
                    <li>Không còn buổi nào.</li>
                  }
                </ul>
              </div>
              <label class="confirm">
                <input type="checkbox" [checked]="scheduleConfirmed()" [disabled]="busy()" (change)="scheduleConfirmed.set($any($event.target).checked)">
                Tôi đã xem lịch sau khi lùi
              </label>
            }
          }
          @if (action() !== 'ket') {
            <!-- @BR-f10-chuyen-phase-029 *(suy ra)*: lý do tuỳ chọn -->
            <div class="sub-field">
              <label for="reason">Lý do (không bắt buộc)</label>
              <textarea id="reason" rows="2" maxlength="500" [value]="reason()" [disabled]="busy()"
                        (input)="reason.set($any($event.target).value)"></textarea>
            </div>
          }
          @if (error(); as e) {
            <p class="msg" role="alert">{{ e }}</p>
          }
          @if (done(); as d) {
            <p class="done" role="status">{{ d }}</p>
          }
          <button type="button" class="cta" [disabled]="busy() || (action() === 'tiep' && !scheduleConfirmed())" (click)="confirm()">{{ cta() }}</button>
        </fieldset>
```

`frontend/projects/admin/src/app/plans/phase-summary.component.scss` — thêm trước `@media`:

```scss
// *(suy ra)*: ô trong khối "Xử lý phase" — nhãn 13px/600 ink2, control 44px bo 12px, ô lý do bo 10px padding 11px 12px (kiểu màn Giáo án / Soạn)
.sub-field { display: flex; flex-direction: column; gap: 6px; }
.sub-field label { font-size: 13px; font-weight: 600; color: var(--ink2); }
.ctl { height: 44px; border-radius: 12px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 10px; font: inherit;
  font-size: 15px; box-sizing: border-box; width: 100%; }
.sub-field textarea { border-radius: 10px; padding: 11px 12px; font-size: 14px; }
.schedule { display: flex; flex-direction: column; gap: 6px; border: 1px solid var(--line); border-radius: 12px; padding: 12px; }
.schedule-title { font-size: 13px; font-weight: 600; color: var(--ink2); }
.schedule ul { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 4px; font-size: 13px; color: var(--ink2);
  font-variant-numeric: tabular-nums; }
.confirm { display: flex; gap: 10px; align-items: center; font-size: 14px; cursor: pointer; }
.confirm input { width: 18px; height: 18px; accent-color: var(--primary); margin: 0; }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-summary.*.spec.ts"`
Expected: PASS (test Task 9 vẫn đúng: lựa chọn đầu vẫn là "Kết thúc hôm nay 23/11").

- [ ] **Step 4: Thêm kịch bản e2e `@web` vào living doc (tech-design §6)**

`features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` — thay

```gherkin
      And phase "Phase 1" vẫn đã kết thúc

  @BR-f10-chuyen-phase-019
```

bằng

```gherkin
      And phase "Phase 1" vẫn đã kết thúc

    @web
    Scenario: Coach tạm dừng, tiếp tục rồi kết thúc phase trên màn tổng kết
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ hôm nay, 4 tuần
      When coach tạm dừng phase "Phase 2" trên màn tổng kết
      And coach tiếp tục phase "Phase 2" trên màn tổng kết và xác nhận lịch
      And coach kết thúc phase "Phase 2" trên màn tổng kết với kết luận "Hoàn thành giai đoạn làm quen"
      Then màn tổng kết phase "Phase 2" báo đã kết thúc với kết luận "Hoàn thành giai đoạn làm quen"

  @BR-f10-chuyen-phase-019
```

> Reqnroll vẫn biên dịch scenario này nhưng filter `Category!=web&Category!=manual` bỏ qua (như các scenario `@web` khác trong file `@api`, vd. `nhan-ban-phase.feature`). CucumberJS chạy theo `tags: '@web and not @manual'` (`frontend/e2e/cucumber.mjs`).

- [ ] **Step 5: Step e2e**

`frontend/e2e/support/world.ts` — sau field `clonePhases` thêm:

```ts
  /** F10: học viên + phase Đang chạy (từ hôm nay) của scenario màn tổng kết AD07. */
  summaryPlan: { studentId: string; phaseId: string; phaseName: string } | null = null;
```

`frontend/e2e/steps/phase-summary.steps.ts`:

```ts
import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL } from '../support/env';
import { E2EWorld } from '../support/world';

/**
 * F10 — màn AD07 "Tổng kết và chuyển phase" (prototype AdChuyenPhase). Compose chạy đồng hồ thật: phase bắt đầu hôm nay (giờ VN) và mọi thao tác trong
 * cùng ngày (tạm dừng rồi tiếp tục cùng ngày = dừng 0 ngày — BR-f10-chuyen-phase-020). DB compose giữ dữ liệu → học viên / bài có hậu tố duy nhất.
 */
interface Category { id: string; name: string; }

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

/** weekday của API (0 = Thứ Hai … 6 = Chủ nhật) của ngày yyyy-MM-dd. */
function weekdayOf(date: string): number {
  const [y, m, d] = date.split('-').map(Number);
  return (new Date(Date.UTC(y, m - 1, d)).getUTCDay() + 6) % 7;
}

async function openSummary(world: E2EWorld): Promise<void> {
  const { studentId, phaseId, phaseName } = world.summaryPlan!;
  await world.page.goto(`${ADMIN_URL}/hoc-vien/${studentId}/giao-an/${phaseId}/tong-ket`);
  await expect(world.page.getByRole('heading', { level: 1, name: `Tổng kết ${phaseName}`, exact: true })).toBeVisible();
}

// Background F10: ngày cụ thể kiểm ở @api (Reqnroll, đồng hồ giả); @web dùng hôm nay thật (như bước "hôm nay là {string}" của account.steps)
Given('hôm nay là {string} theo giờ Việt Nam', function (this: E2EWorld, _date: string) { /* xem chú thích trên */ });

// Phase Đang chạy dựng qua API: học viên mới, một bài mới trong thư viện, phase nháp 1 buổi/tuần xếp đúng thứ hôm nay, phát hành (bắt đầu hôm nay → Đang chạy)
Given('học viên {string} có phase {string} đang chạy từ hôm nay, {int} tuần',
  async function (this: E2EWorld, fullName: string, phaseName: string, weeks: number) {
    const headers = await authHeaders(this);
    const student = await this.page.request.post(`${ADMIN_URL}/api/admin/students`,
      { headers, data: { fullName, email: `f10+${unique()}@example.com` } });
    expect(student.status()).toBe(201);
    const { id: studentId } = (await student.json()) as { id: string };

    const cats = await this.page.request.get(`${ADMIN_URL}/api/admin/exercise-categories`, { headers });
    expect(cats.ok()).toBe(true);
    const { muscleGroups, equipment } = (await cats.json()) as { muscleGroups: Category[]; equipment: Category[] };
    const exercise = await this.page.request.post(`${ADMIN_URL}/api/admin/exercises`, {
      headers,
      data: {
        name: `Goblet squat ${unique()}`,
        muscleGroupId: muscleGroups.find((c) => c.name === 'Đùi trước')!.id,
        equipmentId: equipment.find((c) => c.name === 'Machine')!.id,
      },
    });
    expect(exercise.status()).toBe(201);
    const { id: exerciseId } = (await exercise.json()) as { id: string };

    const startDate = todayVn();
    const info = { name: phaseName, startDate, weeks, sessionsPerWeek: 1, goal: null, scheduleNote: null };
    const created = await this.page.request.post(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, { headers, data: info });
    expect(created.status()).toBe(201);
    const draft = (await created.json()) as { id: string; version: string };
    const sessions = [{
      id: null, name: 'Full body', type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: weekdayOf(startDate),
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
    this.summaryPlan = { studentId, phaseId: draft.id, phaseName };
  });

// @BR-f10-chuyen-phase-014
When('coach tạm dừng phase {string} trên màn tổng kết', async function (this: E2EWorld, phaseName: string) {
  await openSummary(this);
  await this.page.getByRole('radio', { name: /^Tạm dừng/ }).check();
  await this.page.getByRole('button', { name: `Tạm dừng ${phaseName}`, exact: true }).click();
  await expect(this.page.getByRole('status')).toHaveText(`Đã tạm dừng ${phaseName}.`);
});

// @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-019
When('coach tiếp tục phase {string} trên màn tổng kết và xác nhận lịch', async function (this: E2EWorld, phaseName: string) {
  await this.page.getByRole('radio', { name: /^Tiếp tục/ }).check();
  await expect(this.page.getByText('Lịch sau khi lùi', { exact: true })).toBeVisible();
  await this.page.getByRole('checkbox', { name: 'Tôi đã xem lịch sau khi lùi' }).check();
  await this.page.getByRole('button', { name: `Tiếp tục ${phaseName}`, exact: true }).click();
  await expect(this.page.getByRole('status')).toHaveText(new RegExp(`^Đã tiếp tục ${phaseName}, kết thúc \\d\\d/\\d\\d\\.$`));
});

// @BR-f10-chuyen-phase-002
When('coach kết thúc phase {string} trên màn tổng kết với kết luận {string}',
  async function (this: E2EWorld, phaseName: string, conclusion: string) {
    await this.page.getByRole('radio', { name: /^Kết thúc/ }).check();
    await this.page.getByLabel('Kết luận phase', { exact: true }).fill(conclusion);
    await this.page.getByRole('button', { name: 'Lưu tổng kết và kết thúc phase', exact: true }).click();
    await expect(this.page.getByRole('status')).toHaveText(new RegExp(`^Đã lưu tổng kết\\. ${phaseName} kết thúc \\d\\d/\\d\\d\\.$`));
  });

// @BR-f10-chuyen-phase-006: mở lại màn — phase Đã kết thúc, kết luận đã lưu, lịch sử có các dòng vừa làm
Then('màn tổng kết phase {string} báo đã kết thúc với kết luận {string}',
  async function (this: E2EWorld, _phaseName: string, conclusion: string) {
    await openSummary(this);
    await expect(this.page.locator('.badge')).toHaveText('Đã kết thúc');
    await expect(this.page.getByLabel('Kết luận phase', { exact: true })).toHaveValue(conclusion);
    const history = this.page.locator('.history li');
    await expect(history.first()).toContainText('Đã kết thúc');
    await expect(history.filter({ hasText: /\d\d:\d\d Tạm dừng$/ })).toHaveCount(1);
    await expect(history.filter({ hasText: 'Đang chạy lại sau 0 ngày tạm dừng' })).toHaveCount(1);
  });
```

- [ ] **Step 6: Chạy FE + e2e — PASS**

Run lần lượt:
- `cd frontend && npx ng test admin --watch=false && npx tsc -p projects/admin/tsconfig.app.json --noEmit && npx ng build admin`
- `docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait` (đặt `AUTH_PERMIT_PER_MINUTE=1000` trong `deploy/.env`)
- `cd frontend && npm run e2e -- --name "Coach tạm dừng, tiếp tục rồi kết thúc phase trên màn tổng kết"`
- `docker compose -f deploy/docker-compose.yml --env-file deploy/.env down` (giải phóng RAM trước khi chạy suite backend)
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`

Expected: FE PASS; e2e `1 scenario (1 passed)`; acceptance PASS (scenario `@web` mới không chạy trong filter).

- [ ] **Step 7: So trực quan khối "Xử lý phase" với prototype ở 390px và 1280px**

Như Task 9 Step 7: ba lựa chọn Kết thúc / Gia hạn / Tạm dừng (nhãn radio 15px, mô tả 13px `--ink2`, chọn → nền `--soft` viền 1.5px primary), câu "Kết thúc 03/12. Phase 3 dời sang 04/12." dưới lựa chọn gia hạn khi có phase bị lùi, CTA 50px; phần *(suy ra)* (ô số tuần, ô lý do, lịch sau khi lùi, ô xác nhận) không làm vỡ bố cục ở 390px.

- [ ] **Step 8: Commit**

```bash
git add frontend/projects/admin/src/app/plans/phase-summary.models.ts frontend/projects/admin/src/app/plans/phase-summary.models.spec.ts \
  frontend/projects/admin/src/app/plans/plans.api.ts frontend/projects/admin/src/app/plans/phase-summary.component.ts \
  frontend/projects/admin/src/app/plans/phase-summary.component.html frontend/projects/admin/src/app/plans/phase-summary.component.scss \
  frontend/projects/admin/src/app/plans/phase-summary.component.spec.ts frontend/e2e/steps/phase-summary.steps.ts frontend/e2e/support/world.ts \
  features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature
git commit -F - <<'MSG'
feat(admin-web): F10 T10 gia hạn, tạm dừng, tiếp tục trên màn tổng kết + e2e

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_017b7Z6S6aRRfSSpDxz9iGBs
MSG
```

---

## Self-review (to-plan)

1. **Spec coverage:** BR-014…017, 025, 026, 029 → Task 2; BR-018…022 → Task 3; BR-013, 024, 030 + NFR-002, 003 → Task 4; BR-008…012 → Task 5; BR-001…007 + NFR-001 → Task 6; BR-023, 031, 032 → Task 7; BR-027, 028 → Task 8. ADR-001, 002, 005 → Task 2; ADR-008 → Task 3; ADR-003 → Task 4; ADR-004, 007 → Task 6; ADR-006 → Task 8. Màn AD07 → Task 9 (xem, kết thúc, sửa kết luận, lịch sử, rail, màn Giáo án) + Task 10 (gia hạn, tạm dừng, tiếp tục, e2e). Ngoài phạm vi spec §5 (gợi ý phase sau, giới hạn ngày dừng, sửa lịch khi tiếp tục, thông báo học viên, màn HV07, mở lại phase, tạo phase trong bước tổng kết) không có task.
2. **Placeholder scan:** không TBD/TODO; mọi bước có code đầy đủ; bước sửa nêu đúng đoạn cũ → mới; lệnh `sed` thay chữ ký `End` có lệnh `grep` kiểm kết quả.
3. **Type consistency:** `PhaseTimeline` (Task 1) → thay file ở Task 3 giữ chữ ký cũ + thêm overload; `PhaseWeek` thêm `PausedDays = 0`; `PhaseSnapshot` thêm tham số tuỳ chọn cuối; `ResumePhaseCommand` / `EndPhaseCommand` thêm tham số có mặc định ở cuối; `PhaseDetailDto` thêm tham số có mặc định ở cuối (Task 2, 3, 6); `PhaseChangeApi` constructor `(ctx, lifecycle, accounts)` Task 2 → `+ phases, students` Task 3 (mọi tham số đều dùng — build bật TreatWarningsAsErrors); hai `PhaseSummaryDto` khác namespace (Plans / Tracking) không cùng import trong một file.
4. **UI marking:** Task 9 ↔ màn "AD07 Tổng kết và chuyển phase" + "Danh sách giáo án" + "Rail Đang xem học viên"; Task 10 ↔ "Đề xuất lùi (trong AD07)" — đều có trong tech-design §3 "Thiết kế giao diện (UI)".
5. **Ownership:** `bash "D:/project/kv-engineering/kv-engineering/hooks/check-plan-ownership" 2026-12-13-f10-chuyen-phase` → exit 0 (32 BR + 8 ADR, mỗi id đúng một task; NFR ghi trên Owns của Task 4, 6 để truy vết).
