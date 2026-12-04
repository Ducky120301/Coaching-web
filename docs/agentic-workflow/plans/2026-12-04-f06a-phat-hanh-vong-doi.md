---
doc-id: 2026-12-04-f06a-phat-hanh-vong-doi
status: ready
---

# F06a — Phát hành phase và vòng đời phase: Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). User mark Ready sau khi review. PO đã chốt OQ-01…OQ-11 (spec §6) và OQ-T1…OQ-T4 (tech-design §9) ngày 04/12/2026 — plan đã cập nhật theo các câu khác đề xuất ban đầu: OQ-04 (phase đã qua ngày kết thúc dự kiến vẫn phát hành được), OQ-05 (phát hành ngày bắt đầu ≤ hôm nay khi còn phase Đang chạy → 409 `phase.running_exists`), OQ-07 (lý do kết thúc tuỳ chọn, lưu vào lịch sử), OQ-08 (phase kế tiếp bắt đầu hôm nay mà chồng phase sau nữa → giữ ngày hẹn và báo coach), OQ-T4 (ẩn "Phát hành ngay" khi còn phase Đang chạy); chỗ phụ thuộc OQ ghi mã OQ tại chỗ.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Coach kiểm tra phase Nháp trước khi phát hành (lỗi chặn + cảnh báo + xem trước), phát hành ngay hoặc lên lịch; phase Đã lên lịch tự chạy từ 00:00 giờ Việt Nam khi chương trình không có phase Đang chạy (worker nền + tính lại khi đọc, idempotent); coach kết thúc phase Đang chạy (lý do tuỳ chọn; kèm chọn ngày bắt đầu cho phase kế tiếp đã quá hẹn — bắt đầu hôm nay mà chồng phase hẹn sau nữa thì giữ ngày hẹn và báo coach), thu hồi phase Đã lên lịch về Nháp, sửa phase Đã lên lịch (vẫn đủ điều kiện + không chồng ngày), không sửa được phase Đang chạy/Kết thúc; mọi lần đổi trạng thái và mọi lần sửa phase Đã lên lịch có một dòng lịch sử (BR-f06a-phat-hanh-vong-doi-001→035, NFR-f06a-phat-hanh-vong-doi-001→006).

**Architecture:** Vòng đời là method nghiệp vụ của aggregate `Phase` (`Publish`, `Activate`, `End`, `Unschedule`, `EnsureEditable`, `PublishBlockers`, `FillMissingVideos`) ném `DomainException` mã `phase.*`; handler gọi qua `PhaseLifecycle.Try` để mã "sai trạng thái" ra 409 (ADR-001). Bất biến liên aggregate (≤ 1 phase Đang chạy / chương trình, không chồng ngày) kiểm trong `IUnitOfWork.ExecuteInTransactionAsync` sau `IPhaseRepository.LockProgramAsync` (`UPDLOCK, HOLDLOCK` dòng `Programs`), lưới DB là filtered unique index `UX_Phases_ProgramId_Running` (ADR-003). Tự chuyển dùng một hàm chọn `PhaseSchedule.NextToActivate` cho worker 15 phút (`PeriodicTimer` + `TimeProvider`), khi đọc (list/detail) và trong lệnh (ADR-004/005). Lịch sử dùng `IAuditLog` sẵn có (+ `RecordSystem` cho "Hệ thống") và đọc bằng `IPhaseHistoryReader` (ADR-007). 5 endpoint mới dưới `/api/admin/phases/{id}` (ADR-011), một changeset Liquibase `v0.9.0` (ADR-012). Web admin: màn mới "Xem trước và phát hành" `/hoc-vien/:id/giao-an/:phaseId/phat-hanh`, màn Soạn theo trạng thái, panel "Kết thúc phase" trên màn Giáo án (ADR-013).

**Tech Stack:** .NET 10, EF Core 10, SQL Server 2022, Liquibase 4.33, Reqnroll.xUnit, Testcontainers.MsSql · Angular (zoneless, standalone, Signals), Vitest.

## Global Constraints

- Làm trên nhánh `main`, không worktree. Không push.
- Dependency rule: `Api → Application → Domain`; `Infrastructure → Application, Domain`; Domain không tham chiếu EF Core/ASP.NET/package hạ tầng. Không thêm package mới.
- Không gọi `DateTime.Now`/`DateTime.UtcNow`/`DateTimeOffset.Now` trong Domain/Application. Mọi "hôm nay", "đã tới ngày bắt đầu", ngày kết thúc thực tế lấy từ `IClock.Today` (ngày theo giờ Việt Nam UTC+7, `VietnamClock`) — NFR-f06a-phat-hanh-vong-doi-004; Domain nhận `DateOnly today` làm tham số. DB lưu `DateTimeOffset` (UTC) cho thời điểm, `date` cho ngày nghiệp vụ.
- Lỗi nghiệp vụ trả `Result`/`Error` → `ProblemDetails` (`title` = câu chữ, `type` = `code` = mã, extension `issues` khi có) qua `ResultExtensions.ToProblem`. Mọi `DomainException` lọt ra ngoài thành 400 (`GlobalExceptionHandler`) — mã "sai trạng thái" phải đi qua `PhaseLifecycle.Try`/`PhaseLifecycle.Check` để ra 409 (ADR-f06a-phat-hanh-vong-doi-001). Không trả stack trace.
- Mã lỗi + câu chữ theo bảng "Lỗi" của tech-design §3 API Contracts, nguyên văn: 400 `phase.version_required`, 400 `phase.next_start_invalid` "Ngày bắt đầu phase kế tiếp chỉ có thể là hôm nay hoặc ngày đã hẹn.", 404 `phase.not_found`, 409 `phase.publish_not_draft` "Chỉ phát hành được phase Nháp.", 409 `phase.end_not_running` "Chỉ kết thúc được phase đang chạy.", 409 `phase.unschedule_not_scheduled` "Chỉ thu hồi được phase đã lên lịch.", 409 `phase.not_editable` "Phase đang chạy chỉ xem được, chưa sửa được." / "Phase đã kết thúc, không sửa được.", 409 `phase.student_ended`, 400 `phase.not_publishable` "Phase chưa đủ điều kiện phát hành." + `issues: [{ code, text, sessions[] }]`, 409 `phase.overlaps` (câu chữ F05a), 409 `phase.running_exists` "Phase {tên} đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay." (publish, kiểm sau `phase.overlaps` — BR-013, OQ-05), 400 `phase.end_reason_too_long` "Lý do kết thúc tối đa 500 ký tự." (end — BR-023, OQ-07), 409 `phase.version_conflict`, 409 `phase.conflict` "Trạng thái phase của học viên vừa thay đổi ở nơi khác. Tải lại rồi thử lại.".
- Khoá lạc quan: mọi lệnh vòng đời (`publish`, `end`, `unschedule`, `PUT`) bắt buộc `version` (base64 rowversion, thiếu → 400 `phase.version_required`), nạp phase bằng `IPhaseRepository.GetForUpdateAsync(id, coachId, version)`; `ConcurrencyConflictException` → 409 `phase.version_conflict`; `UniqueConstraintException` (vi phạm `UX_Phases_ProgramId_Running`) → 409 `phase.conflict`. Mọi bước nạp dữ liệu nằm TRONG delegate của `ExecuteInTransactionAsync` (execution strategy có thể chạy lại delegate sau `ChangeTracker.Clear()`); lỗi trả `Error` từ delegate → rollback, không ghi gì (BR-034 ví dụ 4, NFR-003).
- Mọi đường ghi phase sang `Scheduled`/`Running` bắt buộc khoá chương trình trước (`LockProgramAsync` ném `InvalidOperationException` nếu không có transaction) rồi mới đọc các phase khác bằng `ListInProgramForUpdateAsync` (ADR-003).
- Schema chỉ bằng Liquibase: changeset `database/changelog/v0.9.0/` theo khuôn `v0.8.0` (xml + `scripts/*.sql` + `rollback/*.rollback.sql` + changeset tag `v0.9.0`, include vào `db.changelog-master.xml`). KHÔNG dùng `dotnet ef migrations`. EF configuration chỉ map cột, không khai index.
- Học viên chỉ đọc dữ liệu của mình; 5 endpoint mới thuộc `PhasesController` (AdminOnly) → học viên 403; phase của coach khác = 404 `phase.not_found` (NFR-f06a-phat-hanh-vong-doi-005). Truy vấn không lọc coach (`ListProgramsWithDueScheduledAsync`, `IProgramRepository.GetAsync`) chỉ dùng trong worker/`PhaseActivation.RunAsync`. Không có dữ liệu mới trong `/api/client`. Lịch sử chỉ trả tên hiển thị coach, không email.
- Audit (`AuditLogs`): `EntityType = "Phase"`, `EntityId = phase.Id`, `Action` ∈ `phase.published | phase.activated | phase.ended | phase.unscheduled | phase.scheduled_edited`, `Details` JSON `{"from","to","startDate","endedOn"}` (ngày `yyyy-MM-dd`; `phase.ended` thêm `"reason"` khi coach ghi lý do — BR-023); actor null = "Hệ thống" (chỉ `IAuditLog.RecordSystem` ghi actor null) — ADR-f06a-phat-hanh-vong-doi-007.
- Kết thúc phase + chạy phase kế tiếp + 2 dòng lịch sử là MỘT transaction (NFR-f06a-phat-hanh-vong-doi-003). Tự chuyển idempotent (NFR-f06a-phat-hanh-vong-doi-001). Không có gì tự gọi `End` (BR-021).
- Performance: `publish-check`, `publish`, `end`, `unschedule` p95 < 500 ms ở phase cỡ tối đa F05a/F05b (NFR-f06a-phat-hanh-vong-doi-006) — kiểm tay ở Task 7.
- FE: bám chính xác prototype `docs/duobexiuuu-coaching-design.html` page key `AdPhatHanh` (copy đúng inline style: px, `var(--…)`, font-weight, gap, padding, radius); phần không có trong prototype ghi *(suy ra)* và dựng từ token/pattern của `phase-editor`/`phase-list`. Không hard-code mã màu (chỉ `var(--…)`), breakpoint duy nhất 880px (< 880px H1 38px), kiểm ở 390px và ≥ 1280px. Câu chữ UI tiếng Việt nguyên văn tech-design §3 UI. Ngày `dd/MM`, `dd/MM/yyyy`. Route tiếng Việt dưới `/hoc-vien/:id/giao-an/:phaseId/…` (ADR-f06a-phat-hanh-vong-doi-013, ADR-f02-ho-so-hoc-vien-008).
- Annotation truy vết: comment `// @` + id BR/ADR đầy đủ của F06a (vd. `// @BR-f06a-phat-hanh-vong-doi-012`, `// @ADR-f06a-phat-hanh-vong-doi-003`) và id NFR không có `@` (vd. `NFR-f06a-phat-hanh-vong-doi-002`) — không rút gọn, không để trống số — tại code thực thi rule/quyết định và trên test (TS dùng `// @…`). Mỗi id được "Owns" bởi đúng một task (bảng Task map); task khác vẫn được ghi comment id đó khi chạm.
- Living doc `features/giao-an/phat-hanh/phat-hanh-vong-doi.feature` đã chốt — KHÔNG sửa. Reqnroll `missingOrPendingStepsOutcome: Error`: scenario của task sau fail "missing step" cho tới khi được bind; mọi lỗi khác phải sửa. Step binding neo `^…$`, KHÔNG dùng nhóm bắt tuỳ chọn (gây "Parameter count mismatch") — tách binding. Mỗi câu step chỉ một binding (không ambiguous) — chủ sở hữu bước dùng chung ghi ở mục Task 1 "Step binding".
- Acceptance: DB mỗi scenario dùng `AcceptanceContext.ConnectionString`; đồng hồ `FakeTimeProvider` chỉ tiến (`StudentApi.MoveClockToAsync`). Trạng thái không đi được bằng API ở "hôm nay" dựng bằng `PhaseStateSeeder` (ghi DB trực tiếp, không ghi `AuditLogs`). Acceptance đặt `PhaseActivation:Enabled=false` (Task 3).
- Lệnh verify: backend từng project `dotnet test backend/tests/<Project>/<Project>.csproj --filter "FullyQualifiedName~X"`; tổng `dotnet test backend/Coaching.slnx --filter "Category!=web&Category!=manual"`; FE `cd frontend && npx ng test admin --watch=false --include="**/plans/<spec>.spec.ts"` (builder `@angular/build:unit-test`, Vitest) / `npm run test:ci && npx ng build admin`. Máy ít RAM: chạy test từng project, dừng docker compose trước khi chạy suite backend.
- Commit message dạng `feat(plans): F06a T<N> …`, kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
  ```

## File Structure

```
database/changelog/
  v0.9.0/changelog.xml                                           C  Task 1
  v0.9.0/0001-phase-lifecycle.xml                                C  Task 1
  v0.9.0/scripts/0001-phase-lifecycle.sql                        C  Task 1 (EndedOn, CK_Phases_EndedOn, UX_Phases_ProgramId_Running, IX_Phases_Status_StartDate)
  v0.9.0/rollback/0001-phase-lifecycle.rollback.sql              C  Task 1
  db.changelog-master.xml                                        M  Task 1 (include v0.9.0)
backend/src/Coaching.Domain/Plans/
  Phase.cs                                                       M  Task 1 (EndedOn, Publish, StartDateOnPublish, PublishBlockers, SessionBlockers, EnsureEditable), Task 2 (FillMissingVideos),
                                                                    Task 3 (Activate), Task 4 (End), Task 5 (Unschedule + gọi EnsureEditable trong mọi mutator)
  PhaseTransition.cs                                             C  Task 1 (record PhaseTransition + PhaseStateCodes)
  PublishBlocker.cs                                              C  Task 1 (record PublishBlocker + PhaseBlockers.ForScheduledSave)
  SessionExercise.cs                                             M  Task 2 (internal FillVideo)
  PhaseSchedule.cs                                               C  Task 3 (NextToActivate)
  IPhaseRepository.cs                                            M  Task 1 (LockProgramAsync, ListInProgramForUpdateAsync), Task 3 (ListProgramsWithDueScheduledAsync)
  IProgramRepository.cs                                          M  Task 3 (GetAsync)
backend/src/Coaching.Application/
  Abstractions/IAuditLog.cs                                      M  Task 1 (RecordSystem)
  Plans/PhaseErrors.cs                                           M  Task 1 (PublishNotDraft, NotPublishable, Conflict, RunningExists, StateConflictCodes), Task 4 (NextStartInvalid, EndReasonTooLong)
  Plans/PhaseLifecycle.cs                                        C  Task 1 (Try, Check — Task 4/5 dùng, KHÔNG thêm overload)
  Plans/PhaseAudit.cs                                            C  Task 1 (hằng action + Details JSON (+ reason tuỳ chọn) + Record/RecordSystem/RecordScheduledEdit + ParseDetails)
  Plans/IPhaseHistoryReader.cs                                   C  Task 1
  Plans/PhaseOverlap.cs                                          M  Task 1 (overload Find trên danh sách + exceptIds + start thử), Task 4 (FirstClash có start thử; Find gọi lại FirstClash)
  Plans/PhaseDtos.cs                                             M  Task 1 (EndedOn, PublishCheckDto + item/preview, PhaseHistoryItemDto (+ Reason), PublishIssueDto)
  Plans/PublishReadiness.cs                                      C  Task 2
  Plans/PhaseActivation.cs                                       C  Task 3
  Plans/Commands/PublishPhase.cs                                 C  Task 1 (Task 2 thêm IExerciseRepository + FillMissingVideos, Task 3 thêm PhaseActivation + ActivateDue TRƯỚC Publish)
  Plans/Commands/EndPhase.cs                                     C  Task 4 (EndPhaseCommand + EndPhaseResultDto/EndPhaseNextDto + EndPhaseHandler)
  Plans/Commands/UnschedulePhase.cs                              C  Task 5
  Plans/Commands/SavePhase.cs                                    M  Task 5 (nhánh Scheduled / Running / Ended)
  Plans/Commands/DeletePhase.cs                                  —  không đổi (Task 5 chỉ kiểm bằng test, BR-029)
  Plans/Queries/GetPublishCheck.cs                               C  Task 1 (Task 2 thêm cảnh báo + mục đạt)
  Plans/Queries/GetPhaseHistory.cs                               C  Task 1
  Plans/Queries/ListPhases.cs, Plans/Queries/GetPhase.cs         M  Task 3 (activation-on-read)
  DependencyInjection.cs                                         M  Task 1 (PublishPhaseHandler, GetPublishCheckHandler, GetPhaseHistoryHandler), Task 3 (PhaseActivation),
                                                                    Task 4 (EndPhaseHandler), Task 5 (UnschedulePhaseHandler)
backend/src/Coaching.Infrastructure/
  Audit/AuditLog.cs                                              M  Task 1 (RecordSystem)
  Audit/PhaseHistoryReader.cs                                    C  Task 1
  Persistence/Repositories/PhaseRepository.cs                    M  Task 1 (LockProgramAsync, ListInProgramForUpdateAsync), Task 3 (ListProgramsWithDueScheduledAsync)
  Persistence/Repositories/ProgramRepository.cs                  M  Task 3 (GetAsync)
  Persistence/Configurations/PhaseConfiguration.cs               M  Task 1 (map EndedOn)
  Plans/PhaseActivationWorker.cs, Plans/PhaseActivationOptions.cs C Task 3
  DependencyInjection.cs                                         M  Task 1 (IPhaseHistoryReader), Task 3 (worker + options)
backend/src/Coaching.Api/
  Controllers/Admin/PhasesController.cs                          M  Task 1 (publish-check, publish, history), Task 4 (end), Task 5 (unschedule)
  appsettings.json                                               M  Task 3 (khối PhaseActivation)
backend/tests/
  Coaching.Domain.Tests/Plans/PhaseFixtures.cs                   C  Task 1 (Draft, WithSessions, Publishable — Task 2–5 dùng lại)
  Coaching.Domain.Tests/Plans/PhaseLifecycleTests.cs             C  Task 1 (Publish, EnsureEditable)
  Coaching.Domain.Tests/Plans/PhaseScheduleTests.cs              C  Task 3 (NextToActivate, Activate + fixture PhaseLifecycleFixtures — Task 4 dùng lại)
  Coaching.Domain.Tests/Plans/PhaseEndTests.cs                   C  Task 4
  Coaching.Domain.Tests/Plans/PhaseEditLockTests.cs              C  Task 5 (Unschedule, EnsureEditable trong 7 mutator)
  Coaching.Domain.Tests/Plans/PhasePublishBlockerTests.cs        C  Task 1
  Coaching.Domain.Tests/Plans/PhaseVideoFillTests.cs             C  Task 2
  Coaching.Application.Tests/Plans/PlanFakes.cs                  M  Task 1 (FakeAuditLog, FakeClock — bộ fake đồng hồ/audit DUY NHẤT của F06a; FakePhaseRepository: Lock/ListInProgram + Seed), Task 2 (FakeExerciseRepository),
                                                                    Task 3 (ListProgramsWithDueScheduledAsync, FakeProgramRepository.GetAsync)
  Coaching.Application.Tests/Plans/PhaseLifecycleMappingTests.cs C  Task 1
  Coaching.Application.Tests/Plans/PublishPhaseHandlerTests.cs   C  Task 1 (Task 2 thêm video, Task 3 thêm activation)
  Coaching.Application.Tests/Plans/PublishReadinessTests.cs      C  Task 2
  Coaching.Application.Tests/Plans/PhaseActivationTests.cs       C  Task 3 (+ LifecyclePhaseRepository, LifecyclePhases — Task 4 dùng lại)
  Coaching.Application.Tests/Plans/EndPhaseHandlerTests.cs       C  Task 4
  Coaching.Api.IntegrationTests/Plans/PhaseLifecycleRequests.cs  C  Task 1 (Task 4 thêm EndAsync, Task 5 thêm UnscheduleAsync)
  Coaching.Api.IntegrationTests/Plans/PhaseLifecycleApiTests.cs  C  Task 1 (Task 2–5 thêm test theo tiền tố BR)
  Coaching.Api.IntegrationTests/Plans/PhaseLifecycleConcurrencyTests.cs C Task 1 (publish ∥ publish, index, khoá ngoài transaction)
  Coaching.Api.IntegrationTests/Plans/PhaseActivationApiTests.cs C Task 3 (activation-on-read, BR017 publish)
  Coaching.Api.IntegrationTests/Plans/PhaseActivationWorkerTests.cs C Task 3
  Coaching.Api.IntegrationTests/Plans/PhaseEndApiTests.cs        C  Task 4 (gồm end ∥ RunAsync — NFR-002)
  Coaching.Api.IntegrationTests/Plans/PhaseEditLifecycleRequests.cs, PhaseEditLifecycleTests.cs C Task 5 (gồm BR-029 xoá)
  Coaching.Api.IntegrationTests/Plans/PhaseRequests.cs           M  Task 1 (SetStatusAsync ghi EndedOn khi Ended — CK_Phases_EndedOn)
  Coaching.Api.IntegrationTests/Plans/PhaseSchemaTests.cs        M  Task 1 (v0.9.0)
  Coaching.Acceptance/Support/PhaseStateSeeder.cs                C  Task 1
  Coaching.Acceptance/Support/PhaseLifecycleApi.cs               C  Task 1
  Coaching.Acceptance/Steps/StudentRegistrationSteps.cs          M  Task 1 ("hôm nay là … theo giờ Việt Nam" = 00:00 giờ VN thay vì 09:00 — xem Task 1 "Lệch")
  Coaching.Acceptance/Steps/PhasePublishSteps.cs                 C  Task 1 (Task 2 thêm cảnh báo)
  Coaching.Acceptance/Steps/PhaseLifecycleSteps.cs               C  Task 1 (Given/Then trạng thái dùng chung, thời điểm, phân quyền, đồng thời)
  Coaching.Acceptance/Steps/PhaseHistorySteps.cs                 C  Task 1
  Coaching.Acceptance/Steps/PhaseReadinessSteps.cs               C  Task 2
  Coaching.Acceptance/Steps/PhaseActivationSteps.cs              C  Task 3
  Coaching.Acceptance/Steps/PhaseEndSteps.cs                     C  Task 4
  Coaching.Acceptance/Steps/PhaseEditLifecycleSteps.cs           C  Task 5
frontend/projects/admin/src/app/
  plans/plan.models.ts, plans/plans.api.ts, plans/*.spec.ts      M  Task 6 (PublishCheck, PublishBody, weekdayName, publishCheck, publishPhase),
                                                                    Task 7 (endedOn, EndPhaseBody, UnschedulePhaseBody, vietnamTodayIso, phaseStatusNotice, endPhase, unschedulePhase)
  plans/phase-publish.component.{ts,html,scss,spec.ts}           C  Task 6
  app.routes.ts                                                  M  Task 6 (route phat-hanh)
  plans/phase-editor.component.{ts,html,scss,spec.ts}            M  Task 6 (nút "Xem trước và phát hành"), Task 7 (Scheduled/Running/Ended)
  plans/phase-end-panel.component.{ts,spec.ts}                   C  Task 7
  plans/phase-list.component.{ts,spec.ts}                        M  Task 7
```

---

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Phát hành cơ bản (backend): Liquibase v0.9.0, `Phase.Publish` + `PublishBlockers` + `EnsureEditable` (khung), `LockProgramAsync`/`ListInProgramForUpdateAsync`, `PhaseLifecycle`, `IAuditLog.RecordSystem` + `PhaseAudit`, `IPhaseHistoryReader` + `GET …/history`, `GET …/publish-check` (lỗi chặn + xem trước), `POST …/publish` (+ 409 `phase.running_exists`); acceptance support `PhaseStateSeeder` + `PhaseLifecycleApi` + step dùng chung | BR-001, 002, 003, 004, 005, 006, 007, 012, 013, 014, 034 · ADR-001, 002, 003, 007, 011, 012 · NFR-002, 004, 005 |
| 2 | Cảnh báo + video: `PublishReadiness` (cảnh báo video/lịch/thực đơn/check-in + mục đạt) vào `publish-check`, `Phase.FillMissingVideos` khi phát hành | BR-008, 009, 010, 011 · ADR-006 |
| 3 | Tự chạy: `PhaseSchedule.NextToActivate`, `Phase.Activate`, `PhaseActivation` (`ActivateDue` + `RunAsync`), `PhaseActivationWorker`, activation-on-read, gọi trong lệnh phát hành TRƯỚC `Publish` (BR-017) | BR-015, 016, 017, 018 · ADR-004, 005 · NFR-001 |
| 4 | Kết thúc + phase kế tiếp: `Phase.End`, `POST …/end {version,nextStart,reason}` → `EndPhaseResultDto`, lý do tuỳ chọn, giữ ngày hẹn khi bắt đầu hôm nay chồng phase sau nữa, một transaction, 2 dòng audit | BR-019→027 · ADR-010 · NFR-003, 006 |
| 5 | Thu hồi, xoá, sửa theo trạng thái: `Phase.Unschedule` + `POST …/unschedule`, `DeletePhase` (kiểm), `SavePhase` theo trạng thái, `EnsureEditable` trong mutator | BR-028→033, 035 · ADR-008, 009 |
| 6 | [UI] Màn "Xem trước và phát hành" + nút trên màn Soạn | ADR-013 |
| 7 | [UI] Màn Soạn theo trạng thái + panel "Kết thúc phase" trên màn Giáo án + kiểm tay | — |

Thứ tự bắt buộc 1 → 2 → 3 → 4 → 5 → 6 → 7.

---

## Ghép plan (đọc trước khi chạy)

Plan do 3 writer viết song song (Task 1–2, 3–4, 5–7) rồi ghép; reviewer (doer≠judge) đã đối chiếu mọi điểm nối với Task 1 (chuẩn) và code thật trên `main`, sửa ngay trong plan. Implementer cần biết:

1. **Thứ tự bắt buộc 1 → 2 → 3 → 4 → 5 → 6 → 7.** Task 2 sửa `PublishPhase.cs`/`GetPublishCheck.cs`/`PublishPhaseHandlerTests` của Task 1; Task 3 chèn `ActivateDue` vào `PublishPhase.cs` SAU khối `FillMissingVideos` của Task 2; Task 4 dùng `PhaseLifecycleFixtures` (Domain.Tests) + `LifecyclePhaseRepository`/`LifecyclePhases` (Application.Tests) của Task 3 và sửa `PhaseOverlap.Find` của Task 1; Task 5 dùng `PhaseActivation` (Task 3) và `Phase.End` (Task 4, Domain test); Task 6–7 cần các endpoint của Task 1–5.
2. **Chữ ký dùng chung (Task 1 định nghĩa — task sau KHÔNG định nghĩa lại, KHÔNG thêm overload):**
   - `PhaseStateCodes` (Domain, `PhaseTransition.cs`): `PublishNotDraft`, `PublishRunningExists`, `EndNotRunning`, `UnscheduleNotScheduled`, `NotEditable`, `NotPublishable`, `NextStartInvalid`. `Phase.End` (Task 4), `Phase.Unschedule` (Task 5), `Phase.Activate` (Task 3, mã `next_start_invalid`) ném bằng các hằng này. `PhaseErrors.StateConflictCodes` (`public static readonly IReadOnlySet<string>`, ở **`PhaseErrors`**, không ở `PhaseLifecycle`) = { publish_not_draft, publish_running_exists, end_not_running, unschedule_not_scheduled, not_editable } — đủ mọi mã trạng thái Task 1–5 cần ra 409 (`publish_running_exists` chỉ là phòng thủ: `PublishPhaseHandler` kiểm trước và trả `PhaseErrors.RunningExists` có tên phase đang chạy). `phase.activate_not_scheduled` / `phase.activate_not_due` (Task 3) cố ý KHÔNG thuộc tập này: chỉ là bất biến nội bộ (`PhaseSchedule.NextToActivate` luôn chọn phase Đã lên lịch đã tới hẹn), lọt ra thì 400.
   - `PhaseLifecycle.Try(Func<PhaseTransition>) : Result<PhaseTransition>` và `PhaseLifecycle.Check(Action) : Error?` — Task 5 gọi `PhaseLifecycle.Check(phase.EnsureEditable)`; không có `Try(Action)`.
   - `PhaseAudit` là `public static class`: `Record(IAuditLog, string action, Phase phase, PhaseTransition, string? reason = null)` (Task 4 truyền lý do kết thúc vào `phase.ended`), `RecordSystem(IAuditLog, string, Phase, PhaseTransition)`, `RecordScheduledEdit(IAuditLog, Phase)` (Task 5 dùng cho `phase.scheduled_edited`). Không có overload nhận `Guid phaseId`.
   - `PhaseBlockers.ForScheduledSave(Phase)` ở **Domain** (`PublishBlocker.cs`, Task 1) — Task 5 chỉ gọi, KHÔNG tạo `Application/Plans/PhaseBlockers.cs` (trùng tên type giữa hai namespace → CS0104).
   - `PhaseOverlap.Find(Phase, IReadOnlyList<Phase>, IReadOnlyCollection<Guid>? exceptIds = null, DateOnly? start = null) : Error?` (Task 1, publish — `start` = ngày bắt đầu thử, để kiểm chồng ngày TRƯỚC `Publish` khi xét `phase.running_exists`) và `PhaseOverlap.FirstClash(Phase, IReadOnlyList<Phase>, IReadOnlyCollection<Guid>, DateOnly? start = null) : Phase?` (Task 4 — `end` thử khoảng `[hôm nay, …]` của phase kế tiếp và cần tên phase bị chồng cho `overlapsPhaseName`, BR-026). Task 4 cho `Find` gọi lại `FirstClash` (một định nghĩa chồng ngày trên danh sách đã nạp). `SavePhaseHandler` (Task 5) vẫn dùng `FindAsync` của F05a (gọi sau khoá).
   - `Phase.EndedOn` + map EF + `endedOn` trong `PhaseListItemDto`/`PhaseDetailDto` + `PhaseRequests.SetStatusAsync` ghi `EndedOn` khi `"Ended"` (thoả `CK_Phases_EndedOn`) — tất cả ở Task 1; Task 4 chỉ gán `EndedOn` trong `Phase.End`, không thêm property/mapping/DTO.
   - `PhaseHistoryItemDto(OccurredAt, Action, string? From, string? To, StartDate, EndedOn, BySystem, ActorName, string? Reason = null)` — From/To là tên `PhaseStatus` dạng chuỗi; `Reason` đọc từ `Details.reason` (chỉ `phase.ended` có — Task 4 ghi, BR-023); Task 6–7 không có màn lịch sử nên không dùng.
3. **Constructor cuối cùng** (mọi test/factory dựng tay theo đúng thứ tự này):
   - `PublishPhaseHandler(CurrentCoach, IStudentRepository, IPhaseRepository, IExerciseRepository, IAuditLog, IClock, IUnitOfWork, PhaseActivation)` — Task 2 chèn `IExerciseRepository` sau `phases`; Task 3 thêm `PhaseActivation` cuối và **sửa factory `Handler()` trong `PublishPhaseHandlerTests`** (Task 3 Step 7, bắt buộc).
   - `GetPublishCheckHandler(CurrentCoach, IStudentRepository, IPhaseRepository, IExerciseRepository, IClock)` (sau Task 2).
   - `PhaseActivation(IClock, IUnitOfWork, IProgramRepository, IStudentRepository, IPhaseRepository, IAuditLog)`; `EndPhaseHandler(CurrentCoach, IStudentRepository, IPhaseRepository, IUnitOfWork, IAuditLog, IClock)`; `SavePhaseHandler(…7 tham số F05…, IClock, IAuditLog, PhaseActivation)`; `GetPhaseHandler(CurrentCoach, IPhaseRepository, PhaseActivation, IClock)`; `ListPhasesHandler(CurrentCoach, IStudentRepository, IPhaseRepository, PhaseActivation)`; `UnschedulePhaseHandler(CurrentCoach, IStudentRepository, IPhaseRepository, IAuditLog, IUnitOfWork)`.
4. **Thứ tự `ActivateDue` trong `PublishPhaseHandler` (reviewer chốt):** gọi **TRƯỚC** `phase.Publish(...)` — ngay trước dòng tính `hasRunning` (sau khoá + nạp `programPhases`, sau lỗi chặn, sau `FillMissingVideos`). Lý do nghiệp vụ (BR-017 + BR-013): phase Đã lên lịch quá hẹn có ngày bắt đầu sớm hơn phải chạy trước; nếu tính `hasRunning` trước khi tự chuyển, phase vừa phát hành bắt đầu hôm nay thành Đang chạy và giành chỗ. Đúng thứ tự thì phase hẹn sớm hơn thành Đang chạy và lần phát hành phase bắt đầu ≤ hôm nay bị từ chối 409 `phase.running_exists` nêu tên phase đó (BR-013, OQ-05) — transaction rollback cả việc tự chuyển trong bộ nhớ; lần đọc sau tự chuyển lại (activation-on-read). Gọi sau `Publish` không bao giờ đổi gì. Lỗi ở bước sau (chồng ngày, version) → transaction rollback, việc tự chuyển trong bộ nhớ không được lưu. Khoá bằng integration test `BR017_Publish_first_runs_the_overdue_scheduled_phase` (Task 3). Mục "Thứ tự" ở Interfaces Task 1 đã sửa theo.
5. **Một bộ fake cho Application.Tests:** đồng hồ/audit giả DUY NHẤT là `FakeClock(DateOnly)` (00:00 giờ VN) và `FakeAuditLog` (`Entries: FakeAuditEntry(Action, EntityType, EntityId, Details, System)`) của `PlanFakes` (Task 1). Task 3/4 KHÔNG tạo `FixedClock`/`RecordingAuditLog` (đã sửa: dùng `FakeClock`, `.System` thay `.BySystem`). Kho phase: `FakePhaseRepository` (Task 1 — `Phases` theo lần nạp, `InProgram`, `Locks`) cho test phát hành; `LifecyclePhaseRepository` (Task 3, trong `PhaseActivationTests.cs` — mọi Get…/List… trả đúng object trong `Program`, như identity resolution của EF) cho test tự chuyển/kết thúc. Hai tên khác nhau, không trùng type. Domain.Tests: `PhaseFixtures` (Task 1) và `PhaseLifecycleFixtures` (Task 3, có `Scheduled`/`Running` dựng bằng `Publish`) cùng tồn tại.
6. **Đồng hồ acceptance:** Task 1 đổi Background `hôm nay là "…" theo giờ Việt Nam` (binding F02 `StudentRegistrationSteps.TodayIs`) sang **00:00 giờ VN** (ngoài F06a chỉ `ho-so-hoc-vien.feature` dùng câu này và chỉ so NGÀY). `thời điểm hiện tại là "dd/MM/yyyy HH:mm" theo giờ Việt Nam` (Task 1 `NowIs`, Given + When) gọi `StudentApi.MoveClockToAsync` — **chỉ tiến** (lùi → `InvalidOperationException`) — rồi coach GET danh sách phase của mọi học viên scenario (đường tự chuyển khi đọc). Mọi mốc trong feature (07/12 23:59, 08/12 00:00, 04/12 08:00…) đều ≥ 04/12 00:00 nên BR-017 tiến được tới "04/12/2026 08:00". `hệ thống không hoạt động từ … đến …` (Task 3) cũng chỉ tua tiến.
7. **Activation-on-read và test F05:** từ Task 3, GET chi tiết phase Đã lên lịch đã tới hẹn / GET danh sách tự chuyển phase. `PhaseDeleteTests.BR030_Only_draft_phases_can_be_deleted` (đặt Scheduled ở 10/11/2026 rồi đọc lại `Status`) sẽ đỏ → Task 3 Step 11 đổi ngày bắt đầu của test đó sang 07/01/2030. Các test F05 còn lại gọi `SetStatusAsync` (`PhaseOverlapApiTests`, `PhaseCloneApiTests`, `PhaseSearchApiTests`) không đổi kết quả. Acceptance F05 không dựng phase Đã lên lịch (scenario cần F06 vẫn `@manual`).
8. **Acceptance/integration support:** chỉ Task 1 tạo `PhaseStateSeeder` + `PhaseLifecycleApi`; Task 4 dùng `PhaseLifecycleApi.TryEndAsync(phase, nextStart, reason)` (KHÔNG tạo `PhaseEndApi`); Task 5 dùng `PhaseLifecycleApi`/`PhaseApi`/`PhaseCloneApi`. Integration: Task 5 có helper riêng `PhaseEditLifecycleRequests` (`SetStateAsync` ghi `EndedOn` cho Ended) — trùng chức năng với `PhaseRequests.SetStatusAsync`/`PhaseLifecycleRequests` nhưng khác tên class, không xung đột. NFR-002 "kết thúc song song tự chuyển" (tech-design §6) do Task 4 kiểm (`PhaseEndApiTests.NFR002_End_in_parallel_with_activation_runs_the_next_phase_once`).
9. **Step binding (Reqnroll) — chủ sở hữu:** Task 1 sở hữu mọi Given/Then dùng chung (bảng "Step binding" ở Task 1), gồm `học viên "…" có phase "…" ở dạng nháp` và `phase "…" vẫn đã kết thúc` — **Task 4 đã xoá binding trùng** (`HasPlainDraft`, `StillEnded`). Given `coach đã kết thúc phase "…"` (BR-013 — tiền đề) do **Task 1** bind (`PhaseLifecycleSteps.AlreadyEnded`, dựng Kết thúc bằng `PhaseStateSeeder`, không gọi `POST …/end` của Task 4); When `coach kết thúc phase "…"` (+ biến thể) và Then lý do trong lịch sử / giữ ngày hẹn do Task 4 bind. When `coach đổi ngày bắt đầu của phase "…" thành "…"` (BR-015 + BR-032) **chỉ Task 5** bind (`PhaseEditLifecycleSteps.ChangeStart`, cần `RememberAsync`) — **Task 3 đã xoá binding trùng**. Reviewer chạy script node so mọi step của mọi `.feature` (Background + Outline đã thế Examples, đúng từ khoá Given/When/Then, And/But kế thừa) với mọi binding trong `backend/tests/Coaching.Acceptance/Steps` + mọi attribute `[Given/When/Then]` trong plan (giải hằng `Q`, `Day`, `Date`, `D`, `PlanText.WeekdayPattern`…): sau Task 7 mỗi step của `phat-hanh-vong-doi.feature` khớp đúng 1 binding; binding mới không gây trùng ở `.feature` khác (2 step trùng còn lại ở `thuc-don-chi-tieu.feature` có sẵn trên `main`, phân xử bằng `[Scope(Tag=…)]`); 0 nhóm bắt tuỳ chọn; số nhóm bắt = số tham số ở cả 107 method binding trong plan.
10. **Số scenario `phat-hanh-vong-doi.feature` thiếu step** (70 = 63 scenario, Outline đã bung theo Examples — living doc sau khi PO chốt OQ-04/05/07/08): trước Task 1 **70** → sau Task 1 **39** → Task 2 **34** → Task 3 **32** → Task 4 **15** → Task 5 **0** → Task 6 **0** → Task 7 **0**.
11. **Fail tạm được chấp nhận (mọi lỗi khác phải sửa):**
    - Sau Task 1 → trước Task 3 (đủ binding nhưng FAIL assert vì chưa có tự chuyển): BR-015 ví dụ `08/12/2026 00:00`, BR-017, BR-018 ví dụ `đang tạm dừng coaching`, BR-034 "Tự chạy ghi một dòng lịch sử của Hệ thống".
    - Sau Task 3 → trước Task 5: BR-015 "Đổi ngày bắt đầu của phase đã lên lịch về hôm nay thì phase chạy" thiếu step `coach đổi ngày bắt đầu …` (Task 5 bind).
    - Scenario của Rule do task sau sở hữu báo thiếu step (Undefined) cho tới khi task đó bind — đúng số ở mục 10.

---

### Task 1: Phát hành cơ bản — Liquibase v0.9.0, `Phase.Publish`, khoá chương trình, lịch sử, `publish-check` (chặn + xem trước), `POST …/publish`

**Files:**
- Create: `database/changelog/v0.9.0/{changelog.xml, 0001-phase-lifecycle.xml, scripts/0001-phase-lifecycle.sql, rollback/0001-phase-lifecycle.rollback.sql}`.
- Modify: `database/changelog/db.changelog-master.xml`.
- Create: `backend/src/Coaching.Domain/Plans/{PhaseTransition.cs, PublishBlocker.cs}`.
- Modify: `backend/src/Coaching.Domain/Plans/{Phase.cs, IPhaseRepository.cs}`.
- Modify: `backend/src/Coaching.Application/Abstractions/IAuditLog.cs`, `backend/src/Coaching.Application/Plans/{PhaseErrors.cs, PhaseOverlap.cs, PhaseDtos.cs}`, `backend/src/Coaching.Application/DependencyInjection.cs`.
- Create: `backend/src/Coaching.Application/Plans/{PhaseLifecycle.cs, PhaseAudit.cs, IPhaseHistoryReader.cs}`, `backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs`, `backend/src/Coaching.Application/Plans/Queries/{GetPublishCheck.cs, GetPhaseHistory.cs}`.
- Modify: `backend/src/Coaching.Infrastructure/Audit/AuditLog.cs`, `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`, `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs`, `backend/src/Coaching.Infrastructure/DependencyInjection.cs`.
- Create: `backend/src/Coaching.Infrastructure/Audit/PhaseHistoryReader.cs`.
- Modify: `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`.
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/{PhaseFixtures.cs, PhaseLifecycleTests.cs, PhasePublishBlockerTests.cs}`; `backend/tests/Coaching.Application.Tests/Plans/{PhaseLifecycleMappingTests.cs, PublishPhaseHandlerTests.cs}`; `backend/tests/Coaching.Api.IntegrationTests/Plans/{PhaseLifecycleRequests.cs, PhaseLifecycleApiTests.cs, PhaseLifecycleConcurrencyTests.cs}`; `backend/tests/Coaching.Acceptance/Support/{PhaseStateSeeder.cs, PhaseLifecycleApi.cs}`; `backend/tests/Coaching.Acceptance/Steps/{PhasePublishSteps.cs, PhaseLifecycleSteps.cs, PhaseHistorySteps.cs}`.
- Test (M): `backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs`; `backend/tests/Coaching.Api.IntegrationTests/Plans/{PhaseRequests.cs, PhaseSchemaTests.cs}`; `backend/tests/Coaching.Acceptance/Steps/StudentRegistrationSteps.cs`.

**Interfaces:**
- Consumes (có sẵn trên `main`): `Phase` (`CreateDraft`, `UpdateInfo`, `ReplaceSessions(IReadOnlyList<SessionDraft>, Func<Guid, ExerciseSnapshot?>, Func<Guid, PlanDose>)`, `Sessions`, `SessionOn`, `OverlapsWith`, `EndDate`, `Status`, `Version`), `PhaseStatus`, `PhaseCalendar`, `PlanDose.Default`, `IPhaseRepository.GetAsync/GetForUpdateAsync/GetVersionAsync/ListPublishedInProgramAsync`, `IStudentRepository.GetAsync`, `CoachingStatus`, `CurrentCoach`, `StudentVersion.Parse/Format`, `StudentErrors.CoachNotFound/NotFound`, `PhaseErrors.NotFound/StudentEnded/Overlaps/VersionRequired/VersionConflict`, `IUnitOfWork.ExecuteInTransactionAsync/SaveChangesAsync`, `ConcurrencyConflictException`, `UniqueConstraintException`, `IClock.Today/ToVietnamTime`, `IAuditLog.Record`, `AppDbContext.AuditLogs/Coaches/Phases`, `ResultExtensions.ToActionResult`; test: `PlanFakes`, `PhaseRequests`, `SessionExerciseRequests`, `ExerciseRequests.CreateAsync/NewCoachAsync/StudentClientAsync/UniqueName`, `StudentRequests.CreateAsync`; acceptance `AcceptanceContext`, `StudentApi` (`EnsureAsync`, `MoveClockToAsync`, `AdminToken`, `Ids`, `AssertErrorAsync`), `PhaseApi` (`CreateOkAsync`, `GetAsync`, `ListAsync`, `TrySaveAsync`, `IdOf`, `Student`, `Phase`, `CurrentStudent`), `PhaseSessionApi.NewSession/Weekday`, `PlanExerciseApi.EnsureExerciseAsync/NewRow/Drafts/Ordered/Keep`, `MenuApi.NewMeal/NewItem/EnsureFoodAsync`, `StepText`.
- Produces (chữ ký chính xác — Task 2–7 dùng đúng tên này):
  ```csharp
  // ── Domain/Plans/PhaseTransition.cs ─────────────────────────────────────────────────────────────
  public sealed record PhaseTransition(PhaseStatus From, PhaseStatus To, DateOnly StartDate, DateOnly? EndedOn);
  public static class PhaseStateCodes
  {
      public const string PublishNotDraft = "phase.publish_not_draft";            // 409 (Task 1)
      public const string PublishRunningExists = "phase.publish_running_exists";  // 409 (Task 1 — phòng thủ; handler kiểm trước, trả phase.running_exists)
      public const string EndNotRunning = "phase.end_not_running";                // 409 (Task 4 ném trong Phase.End)
      public const string UnscheduleNotScheduled = "phase.unschedule_not_scheduled"; // 409 (Task 5 ném trong Phase.Unschedule)
      public const string NotEditable = "phase.not_editable";                     // 409 (Task 1 EnsureEditable)
      public const string NotPublishable = "phase.not_publishable";               // 400
      public const string NextStartInvalid = "phase.next_start_invalid";          // 400 (Task 3 ném trong Phase.Activate, Task 4 kiểm nextStart)
  }

  // ── Domain/Plans/PublishBlocker.cs ──────────────────────────────────────────────────────────────
  public sealed record PublishBlocker(string Code, string Message, IReadOnlyList<string> Sessions)
  {
      public const string NoSessions = "no_sessions";                             // "Phase chưa có buổi tập nào được xếp vào lịch tuần."
      public const string SessionWithoutExercises = "session_without_exercises";  // "Buổi Pull, Legs chưa có bài."
      public const string SessionUnscheduled = "session_unscheduled";             // "Buổi Cardio chưa xếp vào thứ nào."
      // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): KHÔNG có mã "đã qua ngày kết thúc dự kiến" — phase đó vẫn phát hành được
  }
  public static class PhaseBlockers
  {
      // @BR-f06a-phat-hanh-vong-doi-031 (Task 5 dùng): cùng 3 mã về buổi của PublishBlockers()
      public static IReadOnlyList<PublishBlocker> ForScheduledSave(Phase phase);
  }

  // ── Domain/Plans/Phase.cs (thêm) ────────────────────────────────────────────────────────────────
  public DateOnly? EndedOn { get; private set; }                                  // null trừ khi Ended (Task 4 gán)
  public IReadOnlyList<PublishBlocker> PublishBlockers();                          // mọi vi phạm, thứ tự: no_sessions, session_without_exercises, session_unscheduled
  //   KHÔNG nhận "hôm nay": EndDate < today không chặn (BR-006, OQ-04)
  internal IReadOnlyList<PublishBlocker> SessionBlockers();                        // 3 mã về buổi (PublishBlockers trả lại đúng danh sách này)
  public DateOnly StartDateOnPublish(DateOnly today, bool startToday);            // startToday && StartDate > today ? today : StartDate (không đổi gì)
  public PhaseTransition Publish(DateOnly today, bool programHasRunning, bool startToday);
  //   Không Draft → DomainException(PhaseStateCodes.PublishNotDraft, "Chỉ phát hành được phase Nháp.").
  //   Còn lỗi chặn → DomainException(PhaseStateCodes.NotPublishable, "Phase chưa đủ điều kiện phát hành.").
  //   start = StartDateOnPublish(today, startToday); start <= today && programHasRunning → DomainException(
  //   PhaseStateCodes.PublishRunningExists, …) TRƯỚC khi đổi gì (BR-013, OQ-05).
  //   StartDate = start; start <= today → Running (BR-012, kể cả EndDate < today — BR-006); start > today → Scheduled (BR-014).
  //   Trả PhaseTransition(Draft, To, StartDate, null).
  public void EnsureEditable();
  //   Running → DomainException(NotEditable, "Phase đang chạy chỉ xem được, chưa sửa được.");
  //   Ended   → DomainException(NotEditable, "Phase đã kết thúc, không sửa được."). Draft/Scheduled: không làm gì.
  //   Task 1 CHỈ thêm method; Task 5 gọi nó ở đầu UpdateInfo, ReplaceSessions, ReplaceMenu, PinOriginalMenu,
  //   ReplaceSupplements, SetTargets, SetCheckInMetrics.

  // ── Domain/Plans/IPhaseRepository.cs (thêm) ─────────────────────────────────────────────────────
  /// @ADR-f06a-phat-hanh-vong-doi-003: SELECT [Id] FROM [Programs] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = @id; không có transaction → InvalidOperationException
  Task LockProgramAsync(Guid programId, CancellationToken ct = default);
  /// mọi phase của chương trình (mọi trạng thái), CHỈ dòng Phases (không Include con), tracked, theo StartDate rồi Id; gọi SAU LockProgramAsync
  Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default);
  // (ListProgramsWithDueScheduledAsync do Task 3 thêm.)

  // ── Application/Abstractions/IAuditLog.cs (thêm) ────────────────────────────────────────────────
  void RecordSystem(string action, string entityType, string entityId, string? details = null); // ActorUserId = ActorEmail = null = "Hệ thống"

  // ── Application/Plans/PhaseErrors.cs (thêm) ─────────────────────────────────────────────────────
  public static readonly Error PublishNotDraft;                                   // 409 phase.publish_not_draft "Chỉ phát hành được phase Nháp."
  public static Error NotPublishable(IReadOnlyList<PublishBlocker> blockers);     // 400 phase.not_publishable + Extensions["issues"] = List<PublishIssueDto>
  public static readonly Error Conflict;                                          // 409 phase.conflict "Trạng thái phase của học viên vừa thay đổi ở nơi khác. Tải lại rồi thử lại."
  public static Error RunningExists(string runningPhaseName);                     // 409 phase.running_exists "Phase {tên} đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay." (BR-013)
  public static readonly IReadOnlySet<string> StateConflictCodes;                 // { publish_not_draft, publish_running_exists, end_not_running, unschedule_not_scheduled, not_editable }
  // (NextStartInvalid, EndReasonTooLong do Task 4 thêm.)

  // ── Application/Plans/PhaseLifecycle.cs ─────────────────────────────────────────────────────────
  internal static class PhaseLifecycle
  {
      // DomainException có mã ∈ StateConflictCodes → Error(code, message, ErrorKind.Conflict); mã khác → ném lại (400)
      public static Result<PhaseTransition> Try(Func<PhaseTransition> transition);
      public static Error? Check(Action action);                                  // cho EnsureEditable (Task 5)
  }

  // ── Application/Plans/PhaseAudit.cs ─────────────────────────────────────────────────────────────
  public static class PhaseAudit
  {
      public const string EntityType = "Phase";
      public const string Published = "phase.published";
      public const string Activated = "phase.activated";
      public const string Ended = "phase.ended";
      public const string Unscheduled = "phase.unscheduled";
      public const string ScheduledEdited = "phase.scheduled_edited";
      public const string SystemActorName = "Hệ thống";
      public static string Details(PhaseTransition transition, string? reason = null); // {"from":"Draft","to":"Scheduled","startDate":"2026-12-08","endedOn":null}
      //   (+ "reason" khi reason != null — chỉ phase.ended, Task 4, BR-023)
      public static PhaseAuditDetails? ParseDetails(string? details);
      public static void Record(IAuditLog audit, string action, Phase phase, PhaseTransition transition, string? reason = null); // actor = coach
      public static void RecordSystem(IAuditLog audit, string action, Phase phase, PhaseTransition transition); // actor = Hệ thống
      public static void RecordScheduledEdit(IAuditLog audit, Phase phase);       // phase.scheduled_edited, from = to = Scheduled (Task 5)
  }
  public sealed record PhaseAuditDetails(string? From, string? To, DateOnly? StartDate, DateOnly? EndedOn, string? Reason = null);

  // ── Application/Plans/PhaseOverlap.cs (thêm overload) ───────────────────────────────────────────
  // @ADR-f06a-phat-hanh-vong-doi-010: so trên danh sách đã nạp (sau khoá): chỉ phase Scheduled/Running khác `phase`,
  // bỏ các Id trong exceptIds (Task 4 bỏ phase vừa kết thúc); sắp StartDate rồi Id; null = không chồng.
  // start != null → so khoảng thử [start, start + 7×Weeks − 1] thay cho khoảng hiện tại của `phase` (publish kiểm chồng ngày TRƯỚC Publish)
  public static Error? Find(Phase phase, IReadOnlyList<Phase> programPhases, IReadOnlyCollection<Guid>? exceptIds = null,
      DateOnly? start = null);

  // ── Application/Plans/IPhaseHistoryReader.cs ────────────────────────────────────────────────────
  public interface IPhaseHistoryReader
  {
      Task<IReadOnlyList<PhaseHistoryItemDto>> ListAsync(Guid phaseId, CancellationToken ct = default); // cũ → mới
  }

  // ── Application/Plans/PhaseDtos.cs (thêm/sửa) ───────────────────────────────────────────────────
  public sealed record PhaseListItemDto(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, int Weeks, string Status,
      DateOnly? EndedOn = null);                                                  // From(p) điền p.EndedOn
  public sealed record PhaseDetailDto(…18 tham số cũ…, DateOnly? EndedOn = null); // From(p) điền p.EndedOn
  public sealed record PublishIssueDto(string Code, string Text, IReadOnlyList<string> Sessions);
  public static class PublishCheckLevels { public const string Ok = "ok"; public const string Warn = "warn"; public const string Block = "block"; }
  public static class PublishCheckCodes
  {   // block ngoài 3 mã PublishBlocker: PublishNotDraft = "publish_not_draft", StudentEnded = "student_ended", Overlaps = "overlaps",
      //   RunningExists = "running_exists" (BR-013);
      // warn: ExerciseWithoutVideo = "exercise_without_video", SessionsMismatch = "sessions_mismatch", MenuEmpty = "menu_empty",
      //       CheckInNone = "checkin_none"; ok: ScheduleOk = "schedule_ok", MenuOk = "menu_ok", CheckInOk = "checkin_ok"  (const string)
  }
  public sealed record PublishCheckItemDto(string Level, string Code, string Text, IReadOnlyList<string> Sessions, Guid? ExerciseId);
  public sealed record PublishPreviewSessionDto(string Name, int ExerciseCount, int? DurationMinutes);
  public sealed record PublishPreviewDto(DateOnly Date, PublishPreviewSessionDto? Session, string? Goal);
  public sealed record PublishCheckDto(Guid PhaseId, string PhaseName, string Status, string Version, DateOnly Today,
      DateOnly StartDate, DateOnly EndDate, int Weeks, int SessionsPerWeek, bool ProgramHasRunning, string? RunningPhaseName,
      bool CanPublish, IReadOnlyList<PublishCheckItemDto> Items, PublishPreviewDto Preview);
  public sealed record PhaseHistoryItemDto(DateTimeOffset OccurredAt, string Action, string? From, string? To, DateOnly? StartDate,
      DateOnly? EndedOn, bool BySystem, string ActorName, string? Reason = null); // OccurredAt offset +07:00; Reason chỉ ở phase.ended (BR-023)

  // ── Application/Plans/Commands/PublishPhase.cs ──────────────────────────────────────────────────
  public sealed record PublishPhaseCommand(string? Version, bool? StartToday);
  public sealed class PublishPhaseHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
      IAuditLog audit, IClock clock, IUnitOfWork unitOfWork)
  {   // Task 2 thêm tham số IExerciseRepository exercises (sau phases); Task 3 thêm PhaseActivation activation (cuối, sau unitOfWork)
      // và PHẢI sửa factory Handler(...) trong PublishPhaseHandlerTests. Constructor cuối cùng (sau Task 3):
      // (CurrentCoach, IStudentRepository, IPhaseRepository, IExerciseRepository, IAuditLog, IClock, IUnitOfWork, PhaseActivation)
      public Task<Result<PhaseDetailDto>> HandleAsync(Guid id, PublishPhaseCommand command, CancellationToken ct = default);
  }
  // Thứ tự: coach → version (400) → [transaction] GetForUpdateAsync (404) → Status ≠ Draft (409 publish_not_draft)
  //   → học viên Ended (409 student_ended) → LockProgramAsync → ListInProgramForUpdateAsync → PublishBlockers() (400 + issues)
  //   → [Task 2: FillMissingVideos] → [Task 3: activation.ActivateDue(programPhases, today, student.CoachingStatus) — TRƯỚC khi tính
  //   hasRunning, để phase Đã lên lịch quá hẹn chạy trước phase vừa phát hành (BR-017)] → running = phase Running khác;
  //   start = StartDateOnPublish(today, startToday) <= today && running != null → PhaseOverlap.Find(…, start) (409 overlaps)
  //   ?? 409 phase.running_exists (BR-013, OQ-05) → PhaseLifecycle.Try(Publish) → PhaseOverlap.Find (409 overlaps)
  //   → PhaseAudit.Record(published) → SaveChanges
  //   (ConcurrencyConflict → 409 version_conflict; UniqueConstraint → 409 phase.conflict) → PhaseDetailDto.From(phase)

  // ── Application/Plans/Queries/GetPublishCheck.cs ────────────────────────────────────────────────
  public sealed class GetPublishCheckHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases, IClock clock)
  {   // Task 2 thêm IExerciseRepository exercises (sau phases)
      public Task<Result<PublishCheckDto>> HandleAsync(Guid id, CancellationToken ct = default);
  }
  // items (Task 1): block publish_not_draft → student_ended → PublishBlockers() → overlaps → running_exists (StartDate <= today và
  // chương trình có phase Running — BR-013); Task 2 nối thêm mục đạt/cảnh báo.
  // preview.Date = max(StartDate, today); preview.Session = SessionOn(preview.Date); Goal = phase.Goal. Không khoá, không ghi.

  // ── Application/Plans/Queries/GetPhaseHistory.cs ────────────────────────────────────────────────
  public sealed class GetPhaseHistoryHandler(CurrentCoach currentCoach, IPhaseRepository phases, IPhaseHistoryReader history)
  {
      public Task<Result<IReadOnlyList<PhaseHistoryItemDto>>> HandleAsync(Guid id, CancellationToken ct = default);
  }

  // ── Infrastructure ──────────────────────────────────────────────────────────────────────────────
  internal sealed class PhaseHistoryReader(AppDbContext db, IClock clock) : IPhaseHistoryReader;   // AuditLogs ⟕ Coaches(UserId)
  // AuditLog.RecordSystem; PhaseRepository.LockProgramAsync/ListInProgramForUpdateAsync; PhaseConfiguration map EndedOn.

  // ── Api/Controllers/Admin/PhasesController.cs (thêm) ───────────────────────────────────────────
  [HttpGet("{id:guid}/publish-check")]  Task<IActionResult> PublishCheck(Guid id, [FromServices] GetPublishCheckHandler handler, CancellationToken cancellationToken); // 200 PublishCheckDto
  [HttpPost("{id:guid}/publish")]       Task<IActionResult> Publish(Guid id, [FromBody] PublishPhaseCommand command, [FromServices] PublishPhaseHandler handler, CancellationToken cancellationToken); // 200 PhaseDetailDto
  [HttpGet("{id:guid}/history")]        Task<IActionResult> History(Guid id, [FromServices] GetPhaseHistoryHandler handler, CancellationToken cancellationToken); // 200 PhaseHistoryItemDto[]
  ```
  Test helpers (Task 2–5 dùng/mở rộng):
  ```csharp
  // Domain.Tests/Plans/PhaseFixtures.cs
  internal static class PhaseFixtures
  {
      public static readonly ExerciseSnapshot Snapshot;   // ("Bench press", "Ngực", "Barbell", "https://www.youtube.com/watch?v=fixture")
      public static Phase Draft(DateOnly start, int weeks = 4, int sessionsPerWeek = 5, string name = "Phase 3", Guid? programId = null);
      public static Phase WithSessions(Phase phase, params (string Name, int? Weekday, int Exercises)[] sessions); // ReplaceSessions, bài Id mới, bản chụp Snapshot
      public static Phase Publishable(DateOnly start, int weeks = 4, string name = "Phase 3", Guid? programId = null);
      //   5 buổi: Push(0) Pull(1) Upper(3) Legs(4) Lower(5), mỗi buổi 1 bài
  }
  // Application.Tests/Plans/PlanFakes.cs (thêm)
  FakePhaseRepository: List<Phase> InProgram; List<Guid> Locks; GetForUpdateAsync(...) = GetAsync(...) (ghi ExpectedVersions);
                       LockProgramAsync ghi Locks; ListInProgramForUpdateAsync trả InProgram theo ProgramId.
  internal sealed class FakeAuditLog : IAuditLog { public List<FakeAuditEntry> Entries { get; } }
  internal sealed record FakeAuditEntry(string Action, string EntityType, string EntityId, string? Details, bool System);
  internal sealed class FakeClock(DateOnly today) : IClock;                       // UtcNow = today 00:00 giờ VN
  FakeUnitOfWork: + int Transactions (đếm ExecuteInTransactionAsync)
  PlanFakes.PublishablePhase(Guid coachId, Guid programId, Guid studentId, DateOnly start, int weeks = 4, string name = "Phase 3"); // 5 buổi × 1 bài (Id mới)
  PlanFakes.WithCoaching(Student student, CoachingStatus status)                 // đổi CoachingStatus (Paused / Ended), trả lại student
  // IntegrationTests/Plans/PhaseLifecycleRequests.cs
  internal static class PhaseLifecycleRequests
  {
      public static string PublishUrl(Guid id); public static string PublishCheckUrl(Guid id); public static string HistoryUrl(Guid id);
      public static DateOnly Today(ApiFactory factory);                          // IClock.Today của host
      public static Task<PhaseDetailDto> PublishableDraftAsync(HttpClient admin, Guid studentId, DateOnly start, int weeks = 1,
          string name = "Phase 3");                                              // 1 buổi "Full body" xếp thứ của ngày bắt đầu + 1 bài mới
      public static Task<HttpResponseMessage> PublishAsync(HttpClient client, PhaseDetailDto phase, bool? startToday = null);
      public static Task<PhaseDetailDto> PublishOkAsync(HttpClient client, PhaseDetailDto phase, bool? startToday = null);
      public static Task<PublishCheckDto> CheckAsync(HttpClient client, Guid id);
      public static Task<List<PhaseHistoryItemDto>> HistoryAsync(HttpClient client, Guid id);
      public static Task<int> AuditRowsAsync(ApiFactory factory, Guid phaseId);
      public static Task<List<PublishIssueDto>> IssuesAsync(HttpResponseMessage response);
  }
  // PhaseRequests.SetStatusAsync(factory, id, status): giữ chữ ký; "Ended" thì EndedOn = ngày kết thúc dự kiến (CK_Phases_EndedOn)

  // Acceptance/Support/PhaseStateSeeder.cs — ghi DB trực tiếp, KHÔNG ghi AuditLogs
  public sealed class PhaseStateSeeder(AcceptanceContext ctx)
  {
      public Task SetStartAsync(Guid phaseId, DateOnly start);
      public Task ScheduledAsync(Guid phaseId, DateOnly start);
      public Task RunningAsync(Guid phaseId, DateOnly start);
      public Task EndedAsync(Guid phaseId, DateOnly start, DateOnly endedOn);
      public Task<int> RunningCountAsync(Guid studentId);                        // đọc DB, không qua API (không kích hoạt khi đọc)
  }
  // Acceptance/Support/PhaseLifecycleApi.cs — lệnh Try… ghi ctx.LastResponse; đọc KHÔNG ghi
  public sealed class PhaseLifecycleApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PlanExerciseApi planExercises,
      MenuApi menus, PhaseStateSeeder seeder)
  {
      public const int FullSessionsPerWeek = 5;
      public const string Goal = "Recomp · giảm mỡ, tăng cơ";
      public static readonly DateOnly SafeStart;                                 // 07/01/2030 — ngày tạo/soạn nháp trước khi đặt ngày thật bằng DB
      public static readonly DateOnly DraftStart;                                // 08/12/2026 — Given "… ở dạng nháp"
      public static readonly IReadOnlyList<(string Session, int Weekday, string Exercise)> FullSessions;
      //   ("Push",0,"Bench press"), ("Pull",1,"Lat pulldown"), ("Upper",3,"Overhead press"), ("Legs",4,"Back squat"), ("Lower",5,"Romanian deadlift")
      public Dictionary<string, string> Owners { get; }                          // phase → học viên
      public PublishCheckDto? LastCheck { get; }
      public string? StudentToken { get; }
      public IReadOnlyList<HttpStatusCode> ConcurrentStatuses { get; }
      public DateOnly Today { get; }                                             // ngày VN của đồng hồ scenario
      public Task<PhaseDetailDto> CreateDraftAsync(string student, string phase, DateOnly start, int weeks, bool full = true,
          int sessionsPerWeek = FullSessionsPerWeek);                            // nháp (đủ buổi+bài+1 bữa nếu full); đặt PhaseApi.CurrentStudent/CurrentPhase
      public Task SaveFullContentAsync(string phase);
      public Task SaveSessionsAsync(string phase, IReadOnlyList<SessionDraft> sessions);   // PUT, Assert 200
      public Task<PhaseDetailDto> SeedScheduledAsync(string student, string phase, DateOnly start, int weeks = 4);
      public Task<PhaseDetailDto> SeedRunningAsync(string student, string phase, DateOnly start, int weeks = 4);
      public Task<PhaseDetailDto> SeedEndedAsync(string student, string phase, DateOnly endedOn, int weeks = 4); // EndDate = endedOn
      public Task<HttpResponseMessage> PostAsync(string phase, string action, Dictionary<string, object?>? extra = null, string? accessToken = null);
      public Task<HttpResponseMessage> TryPublishAsync(string phase, bool? startToday = null, string? accessToken = null);
      public Task<PhaseDetailDto> PublishOkAsync(string phase);
      public Task<HttpResponseMessage> TryEndAsync(string phase, string? nextStart, string? reason = null); // POST …/end { version, nextStart, reason } (endpoint của Task 4)
      public Task<HttpResponseMessage> TryUnscheduleAsync(string phase);                   // POST …/unschedule { version } (endpoint của Task 5)
      public Task<IReadOnlyList<HttpStatusCode>> PublishConcurrentlyAsync(params string[] phaseNames);
      public Task<PublishCheckDto> CheckAsync(string phase);                    // ghi ctx.LastResponse + LastCheck, Assert 200
      public Task<IReadOnlyList<PhaseHistoryItemDto>> HistoryAsync(string phase);
      public Task<PhaseDetailDto> StateAsync(string phase);                     // GET chi tiết (đường activation-on-read của Task 3)
      public Task ReadAllAsync();                                               // GET danh sách phase của mọi học viên scenario
      public Task LoginStudentAsync();                                          // học viên mới, app "client" → StudentToken
      public static Task<IReadOnlyList<PublishIssueDto>> IssuesAsync(HttpResponseMessage response);
      public static Task<string?> TitleAsync(HttpResponseMessage response);
  }
  ```

**Owns:** `@BR-f06a-phat-hanh-vong-doi-001`, `@BR-f06a-phat-hanh-vong-doi-002`, `@BR-f06a-phat-hanh-vong-doi-003`, `@BR-f06a-phat-hanh-vong-doi-004`, `@BR-f06a-phat-hanh-vong-doi-005`, `@BR-f06a-phat-hanh-vong-doi-006`, `@BR-f06a-phat-hanh-vong-doi-007`, `@BR-f06a-phat-hanh-vong-doi-012`, `@BR-f06a-phat-hanh-vong-doi-013`, `@BR-f06a-phat-hanh-vong-doi-014`, `@BR-f06a-phat-hanh-vong-doi-034` | `@ADR-f06a-phat-hanh-vong-doi-001`, `@ADR-f06a-phat-hanh-vong-doi-002`, `@ADR-f06a-phat-hanh-vong-doi-003`, `@ADR-f06a-phat-hanh-vong-doi-007`, `@ADR-f06a-phat-hanh-vong-doi-011`, `@ADR-f06a-phat-hanh-vong-doi-012`
Covers NFR: `NFR-f06a-phat-hanh-vong-doi-002` (khoá chương trình + `UX_Phases_ProgramId_Running`, test đồng thời), `NFR-f06a-phat-hanh-vong-doi-004` (mọi "hôm nay" = `IClock.Today`), `NFR-f06a-phat-hanh-vong-doi-005` (403 học viên / 404 coach khác cho publish-check, publish, history).

**Lệch / Giả định (ghi rõ cho reviewer):**
- Step Background `hôm nay là "04/12/2026" theo giờ Việt Nam` ĐÃ có binding (`StudentRegistrationSteps.TodayIs`, 09:00 giờ VN, F02). Không thêm binding mới được (trùng câu → ambiguous) nên Task 1 sửa binding đó thành **00:00 giờ VN** (đúng ý tech-design §6 "04/12/2026 00:00 +07:00") để scenario BR-017 đi được tới "04/12/2026 08:00". F02 chỉ dùng câu này để so NGÀY (BR-f02-ho-so-hoc-vien-010/014) — Step 25 chạy lại `ho-so-hoc-vien.feature` để chắc không vỡ.
- Tech-design §6 cho phép dựng Given bằng API khi đi được ở "hôm nay"; plan chọn **luôn dựng phase Đã lên lịch / Đang chạy / Kết thúc bằng `PhaseStateSeeder`** (Given là tiền đề, không phải hành vi) — tất định, không phụ thuộc BR-013/chồng ngày/tự chuyển, và không sinh dòng `AuditLogs` (scenario lịch sử "đúng một dòng" chỉ thấy dòng của `When`). Given `coach đã phát hành phase "…"` (BR-007) vẫn đi bằng API vì là hành động.
- Phase nháp của Given luôn được tạo + soạn ở `SafeStart` (07/01/2030) rồi đặt ngày thật bằng DB (`PhaseStateSeeder.SetStartAsync`): F05a chặn tạo/lưu nháp chồng ngày phase Đã lên lịch/Đang chạy (`phase.overlaps`), mà BR-007 cần nháp "Phase 3" 01/12 chồng phase 2 đang chạy. Step sửa nội dung sau đó (BR-003/004/005) lưu ở ngày thật — các scenario đó không có phase đã phát hành.
- `học viên "Hoàng Minh Đức" đã đăng nhập` (NFR-005) đăng nhập bằng một học viên MỚI (`AcceptanceContext.CreateStudentAsync`, app `client`) — học viên tạo qua API coach chưa có mật khẩu riêng; mọi học viên đều nhận 403 ở `/api/admin/*` nên kết quả không phụ thuộc là ai.
- Given `coach đã kết thúc phase "…"` (BR-013 ví dụ "Kết thúc phase đang chạy rồi phát hành thì phase mới chạy") là tiền đề → Task 1 bind bằng `PhaseStateSeeder.EndedAsync(id, ngày bắt đầu, hôm nay)` (không gọi `POST …/end` của Task 4, không ghi lịch sử) để scenario xanh ngay ở Task 1.
- BR-013 (OQ-05): `PublishPhaseHandler` kiểm "đang có phase chạy" SAU chồng ngày (so trên khoảng ngày phase sẽ có sau "Phát hành ngay" — `PhaseOverlap.Find(…, start)`) và TRƯỚC `Phase.Publish`, để trả 409 `phase.running_exists` có tên phase đang chạy; `Phase.Publish` ném `phase.publish_running_exists` cùng điều kiện chỉ để phòng thủ (map 409 qua `StateConflictCodes`). `StartDateOnPublish` là method Domain mới (tech-design chưa đặt tên) — một định nghĩa "ngày bắt đầu sau Phát hành ngay" cho handler và `Publish`.
- `PhaseStateCodes` (Domain) là tên mới tech-design chưa đặt — gom mã lỗi trạng thái để Domain ném và `PhaseErrors.StateConflictCodes` liệt kê cùng một hằng.
- `EnsureEditable` ở Task 1 chỉ là method + test; gắn vào 7 mutator là việc của Task 5 (owner BR-032/033) — tránh làm `PUT` phase Đang chạy ra 400 trước khi Task 5 map 409.
- Tech-design §7 đề xuất `Debug.Assert(UserId != null)` trong `AuditLog.Record`: KHÔNG làm (Debug.Assert lỗi trong .NET kết thúc tiến trình test); quy ước "actor null = Hệ thống" khoá bằng test `RecordSystem` + chỉ `RecordSystem` truyền null.
- `GetPhaseHistoryHandler` kiểm quyền bằng `IPhaseRepository.GetVersionAsync(id, coachId)` (một cột, có sẵn F05c) thay vì nạp cả phase.
- Sau Task 1, các scenario sau đã đủ binding nhưng **FAIL assert tạm thời** (chưa có tự chuyển — Task 3 làm xanh): BR-015 ví dụ `08/12/2026 00:00`, BR-017, BR-018 ví dụ `đang tạm dừng coaching`, BR-034 "Tự chạy ghi một dòng lịch sử của Hệ thống". Mọi lỗi khác phải sửa; scenario còn lại thiếu step tới khi task sở hữu bind.

**Step binding (Reqnroll)** — `Q = @"""([^""]*)"""`, neo `^…$`. Task 1 là chủ sở hữu mọi bước dùng chung dưới đây; Task 2–5 KHÔNG bind lại các câu này (đã chạy script so khớp với mọi binding hiện có trong `backend/tests/Coaching.Acceptance/Steps`: 0 trùng, 0 nhóm tuỳ chọn):

| File | Keyword | Regex (nguyên văn trong attribute) | Method |
|---|---|---|---|
| StudentRegistrationSteps (M) | Given | `^hôm nay là ""([^""]*)"" theo giờ Việt Nam$` (giữ regex, đổi giờ → 00:00) | `TodayIs` |
| PhaseLifecycleSteps | Given | `"^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + "$"` | `HasScheduled` |
| PhaseLifecycleSteps | Given | `"^học viên đó có phase " + Q + " đã lên lịch bắt đầu " + Q + "$"` | `ThatStudentHasScheduled` |
| PhaseLifecycleSteps | Given | `"^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + @", (\d+) tuần$"` | `HasScheduledWeeks` |
| PhaseLifecycleSteps | Given | `"^học viên đó có phase " + Q + " đã lên lịch bắt đầu " + Q + @", (\d+) tuần$"` | `ThatStudentHasScheduledWeeks` |
| PhaseLifecycleSteps | Given | `"^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + " và không có phase nào đang chạy$"` | `HasScheduledAlone` |
| PhaseLifecycleSteps | Given | `"^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần$"` | `HasRunning` |
| PhaseLifecycleSteps | Given | `"^học viên " + Q + " có phase " + Q + " đã kết thúc ngày " + Q + "$"` | `HasEnded` |
| PhaseLifecycleSteps | Given | `"^học viên " + Q + " có phase " + Q + " ở dạng nháp$"` | `HasDraftPhase` |
| PhaseLifecycleSteps | Given | `"^học viên " + Q + " chưa có phase nào đang chạy$"` | `NoRunningYet` |
| PhaseLifecycleSteps | Given | `"^học viên đó không có phase nào đang chạy$"` | `ThatStudentNoRunning` |
| PhaseLifecycleSteps | Given | `"^coach đã kết thúc phase " + Q + "$"` | `AlreadyEnded` (BR-013 — PhaseStateSeeder) |
| PhaseLifecycleSteps | Given + When | `"^thời điểm hiện tại là " + Q + " theo giờ Việt Nam$"` | `NowIs` (tua đồng hồ rồi GET danh sách phase của mọi học viên scenario) |
| PhaseLifecycleSteps | Then | `"^phase " + Q + " được phát hành$"` | `Published` |
| PhaseLifecycleSteps | Then | `"^phase " + Q + " đã lên lịch bắt đầu " + Q + "$"` và `"^phase " + Q + " vẫn đã lên lịch bắt đầu " + Q + "$"` | `ScheduledFrom` |
| PhaseLifecycleSteps | Then | `"^phase " + Q + " vẫn đã lên lịch$"` | `StillScheduled` |
| PhaseLifecycleSteps | Then | `"^phase " + Q + " đang chạy$"` và `"^phase " + Q + " vẫn đang chạy$"` | `Running` |
| PhaseLifecycleSteps | Then | `"^phase " + Q + " vẫn là nháp$"` | `StillDraft` |
| PhaseLifecycleSteps | Then | `"^phase " + Q + " vẫn đã kết thúc$"` | `StillEnded` |
| PhaseLifecycleSteps | Then | `"^phase " + Q + @" đang chạy, hôm nay thuộc tuần (\d+)$"` | `RunningInWeek` |
| PhaseLifecycleSteps | Then | `"^phase " + Q + @" đang chạy, hôm nay thuộc tuần (\d+) từ " + Q + " đến " + Q + "$"` | `RunningInWeekRange` |
| PhaseLifecycleSteps | Given | `"^học viên " + Q + " đã đăng nhập$"` | `StudentLoggedIn` |
| PhaseLifecycleSteps | When | `"^học viên đó gọi thao tác phát hành phase " + Q + "$"` | `StudentPublishes` |
| PhaseLifecycleSteps | Then | `"^thao tác bị từ chối vì không có quyền$"` | `Forbidden` |
| PhaseLifecycleSteps | When | `"^coach phát hành đồng thời phase " + Q + " và phase " + Q + "$"` | `PublishConcurrently` |
| PhaseLifecycleSteps | Then | `"^chương trình của học viên " + Q + " có tối đa một phase đang chạy$"` | `AtMostOneRunning` |
| PhasePublishSteps | Given | `"^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần, đủ buổi và bài$"` | `FullDraft` |
| PhasePublishSteps | Given | `"^học viên đó có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần, đủ buổi và bài$"` | `ThatStudentFullDraft` |
| PhasePublishSteps | Given | `"^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần$"` | `EmptyDraft` |
| PhasePublishSteps | Given | `"^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + " chưa có buổi nào$"` | `DraftWithoutSessions` |
| PhasePublishSteps | Given | `"^phase đó chỉ có buổi " + Q + " xếp vào " + Day + @" với (\d+) bài$"` (`Day = "(Thứ Hai\|Thứ Ba\|Thứ Tư\|Thứ Năm\|Thứ Sáu\|Thứ Bảy\|Chủ nhật)"`) | `OnlySession` |
| PhasePublishSteps | Given | `"^buổi " + Q + " xếp " + Day + " và buổi " + Q + " xếp " + Day + " của phase đó chưa có bài nào$"` | `SessionsWithoutExercises` |
| PhasePublishSteps | Given | `"^phase đó có buổi " + Q + " có bài nhưng chưa xếp vào thứ nào$"` | `UnscheduledSession` |
| PhasePublishSteps | Given | `"^coach đã phát hành phase " + Q + "$"` | `AlreadyPublished` |
| PhasePublishSteps | When | `"^coach phát hành phase " + Q + "$"` | `Publish` |
| PhasePublishSteps | Then | `"^việc phát hành bị từ chối vì phase không còn là nháp$"` | `RejectedNotDraft` |
| PhasePublishSteps | Then | `"^việc phát hành bị từ chối vì học viên đã kết thúc coaching$"` | `RejectedStudentEnded` |
| PhasePublishSteps | Then | `"^việc phát hành bị từ chối vì phase chưa có buổi tập$"` | `RejectedNoSessions` |
| PhasePublishSteps | Then | `"^việc phát hành bị từ chối, nêu các buổi thiếu bài " + Q + " và " + Q + "$"` | `RejectedEmptySessions` |
| PhasePublishSteps | Then | `"^việc phát hành bị từ chối, nêu buổi chưa xếp thứ " + Q + "$"` | `RejectedUnscheduled` |
| PhasePublishSteps | Then | `"^việc phát hành bị từ chối vì phase " + Q + " đang chạy$"` | `RejectedRunningExists` |
| PhasePublishSteps | Then | `"^việc phát hành bị từ chối vì chồng ngày phase " + Q + " từ " + Q + " đến " + Q + "$"` | `RejectedOverlap` |
| PhaseHistorySteps | Then | `"^lịch sử của phase " + Q + " có đúng một dòng " + Q + " do coach " + Q + " lúc " + Q + ", bắt đầu " + Q + "$"` | `OneRowByCoachAt` |
| PhaseHistorySteps | Then | `"^lịch sử của phase " + Q + " có đúng một dòng " + Q + " do Hệ thống$"` | `OneRowBySystem` |
| PhaseHistorySteps | Then | `"^lịch sử của phase " + Q + " có đúng một dòng " + Q + "$"` | `OneRow` |
| PhaseHistorySteps | Then | `"^lịch sử của phase " + Q + " có dòng " + Q + " do coach " + Q + ", ngày kết thúc " + Q + "$"` | `RowByCoachEndedOn` |
| PhaseHistorySteps | Then | `"^lịch sử của phase " + Q + " có dòng " + Q + " do coach " + Q + ", bắt đầu " + Q + "$"` | `RowByCoachStarting` |
| PhaseHistorySteps | Then | `"^lịch sử của phase " + Q + " không có dòng nào$"` | `NoRows` |

Dùng lại binding có sẵn (KHÔNG bind lại): `coach "…" đã đăng nhập` (StudentCreateSteps), `học viên đó đang tạm dừng coaching` (FoodInMenuSteps — dùng `PhaseApi.Student`), `học viên đó đã kết thúc coaching` (PhaseDraftSteps — dùng `PhaseApi.Student`), `coach xoá phase "…"` (PhaseDraftSteps). Mọi Given của Task 1 đặt `PhaseApi.CurrentStudent`/`CurrentPhase` (qua `PhaseApi.CreateOkAsync`) để các binding "học viên đó"/"phase đó" này chạy đúng.

Câu dành cho task sau (Task 1 KHÔNG bind): Task 2 — `coach kiểm tra phase "…" trước khi phát hành`, `kết quả kiểm tra …`, `phase "…" đủ điều kiện phát hành`, `bài "…" chưa có video mẫu trong thư viện và có ở 3 buổi của phase đó`, `coach đã thêm video mẫu cho "…" trong thư viện`, `học viên "…" có phase nháp "…" bắt đầu "…", N tuần, khai báo N buổi mỗi tuần`, `phase đó mới xếp N buổi, buổi nào cũng có bài`, `thực đơn của phase đó chưa có món nào`, `phase đó không theo dõi chỉ số check-in nào`. Task 3 — `hệ thống không hoạt động từ "…" đến "…" theo giờ Việt Nam`, `cơ chế tự chuyển trạng thái chạy hai lần liên tiếp`. Task 4 — `coach kết thúc phase "…"` (+ các biến thể "và …", "mà không ghi lý do", "với lý do "…""), `phase "…" đã kết thúc`, `phase "…" đã kết thúc, ngày kết thúc "…"`, `phase "…" đang chạy, bắt đầu "…"`, `phase "…" đang chạy, tuần 1 từ "…" đến "…"`, `việc kết thúc bị từ chối …`, `dòng lịch sử "…" của phase "…" không có lý do` / `… có lý do "…"`, `coach được báo đã giữ ngày hẹn "…" vì chồng phase "…"`, `coach không nhận thông báo giữ ngày hẹn`. Task 5 — `coach thu hồi phase "…"`, `coach đã thu hồi phase "…"`, `phase "…" là nháp, bắt đầu "…", nội dung không đổi`, `việc thu hồi bị từ chối …`, `việc xoá bị từ chối …`, `phase "…" vẫn còn trong chương trình`, `phase "…" không còn trong chương trình`, `học viên "…" có phase "…" đã lên lịch bắt đầu "…" có bài "…" trong buổi "…"`, `coach lưu phase "…" với …`, `coach đổi ngày bắt đầu của phase "…" thành "…"`, `việc lưu bị từ chối …`, `buổi "…" của phase đó có bài "…"`, `phase "…" giữ nội dung cũ`, `phase "…" được lưu và vẫn đã lên lịch`, `phase "…" không đổi`, `phase "…" vẫn bắt đầu "…"`, `phase "…" giữ tên cũ`, `coach có học viên "…"`, `coach nhân bản phase "…" cho học viên "…" với ngày bắt đầu "…"`, `học viên "…" có thêm phase nháp "…"`, `phase "…" của học viên "…" vẫn đã kết thúc`, `lịch sử của phase "…" có thêm một dòng "sửa phase đã lên lịch" do coach "…" lúc "…"`.

- [x] **Step 1: Viết integration test schema v0.9.0 (đỏ)**

Thêm vào cuối class `PhaseSchemaTests` (`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseSchemaTests.cs`, trước dấu `}` đóng class):
```csharp
    // @ADR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-020: changeset v0.9.0-0001 thêm Phases.EndedOn (date NULL) và CHECK
    // "chỉ Ended mới có EndedOn"; @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: filtered unique index tối đa một
    // phase Running mỗi chương trình; @ADR-f06a-phat-hanh-vong-doi-005: index (Status, StartDate) INCLUDE (ProgramId) cho worker
    [Fact]
    public async Task Changelog_v0_9_0_adds_the_phase_lifecycle_schema()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.9.0-0001-phase-lifecycle"}")
            .SingleAsync());
        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.9.0-tag"}")
            .SingleAsync());

        Assert.Equal("date:YES", await db.Database.SqlQuery<string>(
                $"SELECT CONCAT(DATA_TYPE, ':', IS_NULLABLE) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Phases' AND COLUMN_NAME = 'EndedOn'")
            .SingleAsync());

        Assert.Equal(1, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.check_constraints WHERE [name] = 'CK_Phases_EndedOn' AND [parent_object_id] = OBJECT_ID(N'Phases')")
            .SingleAsync());

        var running = await db.Database.SqlQuery<string>(
                $"SELECT CONCAT(CAST([is_unique] AS int), ':', CAST([has_filter] AS int), ':', [filter_definition]) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'Phases') AND [name] = 'UX_Phases_ProgramId_Running'")
            .SingleAsync();
        Assert.StartsWith("1:1:", running);                    // unique + có filter
        Assert.Contains("[Status]", running);
        Assert.Contains("'Running'", running);                  // SQL Server lưu dạng ([Status]='Running') hoặc ([Status]=N'Running')

        Assert.Equal(1, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'Phases') AND [name] = 'IX_Phases_Status_StartDate'")
            .SingleAsync());
    }

    // @ADR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-020: Ended thiếu EndedOn (hoặc Draft có EndedOn) bị CHECK chặn
    [Fact]
    public async Task CK_Phases_EndedOn_requires_ended_on_only_for_ended_phases()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var endedWithoutDate = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [Status] = 'Ended', [EndedOn] = NULL WHERE [Id] = {phase.Id}"));
        Assert.Equal(547, endedWithoutDate.Number);

        var draftWithDate = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [EndedOn] = '2026-12-04' WHERE [Id] = {phase.Id}"));
        Assert.Equal(547, draftWithDate.Number);
    }
```
Thêm `using`:
```csharp
using Coaching.Api.IntegrationTests.Students;
using Microsoft.Data.SqlClient;
```
(nếu `Coaching.Api.IntegrationTests.Students` đã có thì bỏ qua dòng đó).

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseSchemaTests"`
Expected: FAIL — `Changelog_v0_9_0_adds_the_phase_lifecycle_schema` (`Assert.Equal() Failure: Expected 1, Actual 0`) và `CK_Phases_EndedOn_…` (`Invalid column name 'EndedOn'` / không ném `SqlException` 547); các test schema cũ vẫn Passed.

- [x] **Step 2: Changeset Liquibase v0.9.0 + sửa `PhaseRequests.SetStatusAsync` (xanh)**

`database/changelog/v0.9.0/scripts/0001-phase-lifecycle.sql`:
```sql
-- v0.9.0-0001: vòng đời phase (F06a)
-- @BR-f06a-phat-hanh-vong-doi-020 @ADR-f06a-phat-hanh-vong-doi-012: ngày kết thúc thực tế (giờ VN), chỉ có khi Ended.
-- Mọi phase có trước F06a là Draft (F05 chưa có đường đổi trạng thái) nên không cần script dữ liệu.
ALTER TABLE [Phases] ADD [EndedOn] date NULL;
GO
ALTER TABLE [Phases] ADD CONSTRAINT [CK_Phases_EndedOn]
    CHECK (([Status] = 'Ended' AND [EndedOn] IS NOT NULL) OR ([Status] <> 'Ended' AND [EndedOn] IS NULL));
GO
-- @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: tối đa một phase Đang chạy mỗi chương trình (lưới an toàn dưới khoá
-- UPDLOCK trên Programs). F10 thêm Paused phải đổi filter thành [Status] IN ('Running','Paused').
CREATE UNIQUE INDEX [UX_Phases_ProgramId_Running] ON [Phases] ([ProgramId]) WHERE [Status] = 'Running';
GO
-- @ADR-f06a-phat-hanh-vong-doi-005: worker tìm chương trình có phase Đã lên lịch đến hạn
CREATE INDEX [IX_Phases_Status_StartDate] ON [Phases] ([Status], [StartDate]) INCLUDE ([ProgramId]);
GO
```

`database/changelog/v0.9.0/rollback/0001-phase-lifecycle.rollback.sql`:
```sql
-- Rollback v0.9.0-0001: bỏ index, CHECK rồi mới bỏ cột
DROP INDEX IF EXISTS [IX_Phases_Status_StartDate] ON [Phases];
GO
DROP INDEX IF EXISTS [UX_Phases_ProgramId_Running] ON [Phases];
GO
ALTER TABLE [Phases] DROP CONSTRAINT IF EXISTS [CK_Phases_EndedOn];
GO
ALTER TABLE [Phases] DROP COLUMN IF EXISTS [EndedOn];
GO
```

`database/changelog/v0.9.0/0001-phase-lifecycle.xml`:
```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <!-- @ADR-f06a-phat-hanh-vong-doi-012 @ADR-f06a-phat-hanh-vong-doi-003: EndedOn, CHECK, filtered unique index, index cho worker -->
  <changeSet id="v0.9.0-0001-phase-lifecycle" author="duc.hm4@kiotviet.com">
    <comment>F06a: ngày kết thúc thực tế của phase, tối đa một phase Đang chạy mỗi chương trình, index tìm phase Đã lên lịch đến hạn</comment>
    <sqlFile path="scripts/0001-phase-lifecycle.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO" stripComments="false"/>
    <rollback>
      <sqlFile path="rollback/0001-phase-lifecycle.rollback.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO"/>
    </rollback>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.9.0/changelog.xml`:
```xml
<?xml version="1.0" encoding="UTF-8"?>
<!-- v0.9.0 = F06a phát hành phase và vòng đời phase. Thêm changeset mới TRƯỚC changeset tag. -->
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <include file="0001-phase-lifecycle.xml" relativeToChangelogFile="true"/>

  <changeSet id="v0.9.0-tag" author="duc.hm4@kiotviet.com">
    <tagDatabase tag="v0.9.0"/>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/db.changelog-master.xml` — thêm sau dòng `<include file="v0.8.0/changelog.xml" relativeToChangelogFile="true"/>`:
```xml
  <include file="v0.9.0/changelog.xml" relativeToChangelogFile="true"/>
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseRequests.cs` — thay thân `SetStatusAsync` (CK_Phases_EndedOn bắt Ended phải có EndedOn; test cũ `PhaseDeleteTests`/`PhaseSearchApiTests`/`PhaseCloneApiTests` đặt "Ended"):
```csharp
    /// <summary>
    /// @ADR-f05a-phase-buoi-tap-007: đặt trạng thái thẳng trong DB (dựng tiền đề cho test). @ADR-f06a-phat-hanh-vong-doi-012: "Ended" kèm
    /// EndedOn = ngày kết thúc dự kiến (CK_Phases_EndedOn), trạng thái khác thì EndedOn = NULL.
    /// </summary>
    public static async Task SetStatusAsync(ApiFactory factory, Guid id, string status)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [Status] = {status}, [EndedOn] = CASE WHEN {status} = 'Ended' THEN DATEADD(day, 7 * [Weeks] - 1, [StartDate]) ELSE NULL END WHERE [Id] = {id}");
    }
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseSchemaTests|FullyQualifiedName~PhaseDeleteTests|FullyQualifiedName~PhaseSearchApiTests|FullyQualifiedName~PhaseCloneApiTests|FullyQualifiedName~PhaseOverlapApiTests"`
Expected: PASS — 2 test schema mới Passed, test cũ vẫn Passed (EF chưa map `EndedOn` nhưng cột NULL nên chèn phase vẫn được).

Kiểm changelog như CI (cần Docker; bỏ qua nếu máy không có Docker — CI job `db` chạy đúng chuỗi này):
```bash
docker run -d --name f06a-lb-sql -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='Ci_Passw0rd!x9' -p 14333:1433 mcr.microsoft.com/mssql/server:2022-latest
sleep 25 && docker exec f06a-lb-sql /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P 'Ci_Passw0rd!x9' -Q "CREATE DATABASE Coaching;"
for cmd in validate update "rollback-count 1000" update; do docker run --rm --network host -v "$PWD/database/changelog:/liquibase/changelog:ro" -e LIQUIBASE_COMMAND_URL='jdbc:sqlserver://localhost:14333;databaseName=Coaching;encrypt=true;trustServerCertificate=true' -e LIQUIBASE_COMMAND_USERNAME=sa -e LIQUIBASE_COMMAND_PASSWORD='Ci_Passw0rd!x9' liquibase/liquibase:4.33.0 --search-path=/liquibase/changelog --changelog-file=db.changelog-master.xml --show-banner=false $cmd || break; done
docker rm -f f06a-lb-sql
```
Expected: cả 4 lệnh `Liquibase command '…' was executed successfully.`

- [x] **Step 3: Domain test cho điều kiện chặn phát hành (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseFixtures.cs`:
```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F06a: phase dựng sẵn cho test vòng đời (Task 1 tạo; Task 2–5 dùng lại). Mỗi lần gọi là coach/học viên mới.</summary>
internal static class PhaseFixtures
{
    public static readonly ExerciseSnapshot Snapshot =
        new("Bench press", "Ngực", "Barbell", "https://www.youtube.com/watch?v=fixture");

    public static Phase Draft(DateOnly start, int weeks = 4, int sessionsPerWeek = 5, string name = "Phase 3", Guid? programId = null) =>
        Phase.CreateDraft(programId ?? Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo(name, start, weeks, sessionsPerWeek, "Recomp · giảm mỡ, tăng cơ", null));

    /// <summary>Thay buổi theo thứ tự; mỗi buổi có <c>Exercises</c> dòng bài (bài thư viện Id mới, bản chụp <see cref="Snapshot"/>).</summary>
    public static Phase WithSessions(Phase phase, params (string Name, int? Weekday, int Exercises)[] sessions)
    {
        phase.ReplaceSessions(
            sessions.Select(s => new SessionDraft(null, s.Name, null, null, null, null, s.Weekday,
                    Enumerable.Range(0, s.Exercises)
                        .Select(_ => new SessionExerciseDraft(null, Guid.NewGuid(), null, null, null, null, null, null))
                        .ToList()))
                .ToList(),
            _ => Snapshot, _ => PlanDose.Default);
        return phase;
    }

    /// <summary>Phase Nháp đủ điều kiện phát hành: 5 buổi Push(T2) Pull(T3) Upper(T5) Legs(T6) Lower(T7), mỗi buổi 1 bài.</summary>
    public static Phase Publishable(DateOnly start, int weeks = 4, string name = "Phase 3", Guid? programId = null) =>
        WithSessions(Draft(start, weeks, 5, name, programId),
            ("Push", 0, 1), ("Pull", 1, 1), ("Upper", 3, 1), ("Legs", 4, 1), ("Lower", 5, 1));
}
```

`backend/tests/Coaching.Domain.Tests/Plans/PhasePublishBlockerTests.cs`:
```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhasePublishBlockerTests
{
    private static readonly DateOnly Dec8 = new(2026, 12, 8);

    // @BR-f06a-phat-hanh-vong-doi-003: phase chưa có buổi nào → chặn no_sessions
    [Fact]
    public void BR003_Phase_without_sessions_is_blocked()
    {
        var blockers = PhaseFixtures.Draft(Dec8).PublishBlockers();

        var blocker = Assert.Single(blockers);
        Assert.Equal(PublishBlocker.NoSessions, blocker.Code);
        Assert.Equal("Phase chưa có buổi tập nào được xếp vào lịch tuần.", blocker.Message);
        Assert.Empty(blocker.Sessions);
    }

    // @BR-f06a-phat-hanh-vong-doi-003: phase 1 tuần chỉ có buổi Full body xếp Chủ nhật, đủ bài → không chặn
    [Fact]
    public void BR003_A_single_sunday_session_with_exercises_is_enough()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(new DateOnly(2026, 12, 9), weeks: 1), ("Full body", 6, 5));

        Assert.Empty(phase.PublishBlockers());
    }

    // @BR-f06a-phat-hanh-vong-doi-004: Pull (Thứ Ba) và Legs (Thứ Sáu) cùng thiếu bài → MỘT lỗi nêu cả hai buổi theo thứ tự buổi
    [Fact]
    public void BR004_Every_scheduled_session_without_exercises_is_named()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(Dec8),
            ("Push", 0, 2), ("Pull", 1, 0), ("Upper", 3, 1), ("Legs", 4, 0), ("Lower", 5, 1));

        var blocker = Assert.Single(phase.PublishBlockers());
        Assert.Equal(PublishBlocker.SessionWithoutExercises, blocker.Code);
        Assert.Equal(new[] { "Pull", "Legs" }, blocker.Sessions);
        Assert.Equal("Buổi Pull, Legs chưa có bài.", blocker.Message);
    }

    // @BR-f06a-phat-hanh-vong-doi-005 (OQ-01): buổi Cardio có bài nhưng chưa xếp thứ → chặn, nêu Cardio
    [Fact]
    public void BR005_Unscheduled_session_is_blocked_and_named()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(Dec8), ("Push", 0, 1), ("Cardio", null, 2));

        var blocker = Assert.Single(phase.PublishBlockers());
        Assert.Equal(PublishBlocker.SessionUnscheduled, blocker.Code);
        Assert.Equal(new[] { "Cardio" }, blocker.Sessions);
        Assert.Equal("Buổi Cardio chưa xếp vào thứ nào.", blocker.Message);
    }

    // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): ngày kết thúc dự kiến 07/12, đúng hôm nay 04/12 hay đã qua (28/10) đều KHÔNG chặn —
    // phase đủ buổi và bài phát hành được, coach tự kết thúc sau
    [Theory]
    [InlineData(2026, 11, 10)] // 10/11–07/12
    [InlineData(2026, 11, 7)]  // 07/11–04/12 (đúng hôm nay)
    [InlineData(2026, 10, 1)]  // 01/10–28/10 (đã qua toàn bộ)
    public void BR006_Phase_ending_before_today_is_not_blocked(int year, int month, int day)
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(year, month, day));

        Assert.Empty(phase.PublishBlockers());
    }

    // @ADR-f06a-phat-hanh-vong-doi-002: trả MỌI vi phạm cùng lúc, thứ tự cố định no_sessions → thiếu bài → chưa xếp thứ (phase đã qua
    // ngày kết thúc dự kiến không thêm lỗi nào — BR-f06a-phat-hanh-vong-doi-006)
    [Fact]
    public void ADR002_All_violations_are_reported_together()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(new DateOnly(2026, 10, 1)), ("Cardio", null, 0));

        Assert.Equal(
            new[] { PublishBlocker.NoSessions, PublishBlocker.SessionUnscheduled },
            phase.PublishBlockers().Select(b => b.Code));
    }

    // @ADR-f06a-phat-hanh-vong-doi-002 @BR-f06a-phat-hanh-vong-doi-031: lưu phase Đã lên lịch xét đúng 3 điều kiện về buổi (không xét ngày)
    [Fact]
    public void ADR002_Scheduled_save_blockers_ignore_the_end_date()
    {
        var expired = PhaseFixtures.Publishable(new DateOnly(2026, 10, 1));
        var legsEmpty = PhaseFixtures.WithSessions(PhaseFixtures.Draft(Dec8), ("Push", 0, 1), ("Legs", 4, 0));

        Assert.Empty(PhaseBlockers.ForScheduledSave(expired));
        Assert.Equal(new[] { "Legs" }, Assert.Single(PhaseBlockers.ForScheduledSave(legsEmpty)).Sessions);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhasePublishBlockerTests"`
Expected: FAIL — build error `CS1061: 'Phase' does not contain a definition for 'PublishBlockers'` / `CS0103: The name 'PublishBlocker' does not exist`.

- [x] **Step 4: `PublishBlocker`, `PhaseTransition`, `Phase.PublishBlockers` (xanh)**

`backend/src/Coaching.Domain/Plans/PhaseTransition.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-007: kết quả một lần đổi trạng thái — handler ghi lịch sử (from, to, ngày
/// bắt đầu, ngày kết thúc thực tế) từ đây.
/// </summary>
public sealed record PhaseTransition(PhaseStatus From, PhaseStatus To, DateOnly StartDate, DateOnly? EndedOn);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-001: mã lỗi vòng đời phase do Domain ném. Application liệt kê 5 mã "sai trạng thái" trong
/// PhaseErrors.StateConflictCodes để map 409; mã còn lại ra 400.
/// </summary>
public static class PhaseStateCodes
{
    public const string PublishNotDraft = "phase.publish_not_draft";
    public const string PublishRunningExists = "phase.publish_running_exists"; // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05)
    public const string EndNotRunning = "phase.end_not_running";
    public const string UnscheduleNotScheduled = "phase.unschedule_not_scheduled";
    public const string NotEditable = "phase.not_editable";
    public const string NotPublishable = "phase.not_publishable";
    public const string NextStartInvalid = "phase.next_start_invalid";
}
```

`backend/src/Coaching.Domain/Plans/PublishBlocker.cs`:
```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-002: một điều kiện CHẶN phát hành. <see cref="Sessions"/> = tên các buổi liên quan (theo thứ tự buổi), rỗng
/// khi lỗi không về buổi. Câu chữ là câu web hiện trong "Kiểm tra trước khi phát hành" và trong issues của phase.not_publishable.
/// </summary>
public sealed record PublishBlocker(string Code, string Message, IReadOnlyList<string> Sessions)
{
    public const string NoSessions = "no_sessions";
    public const string SessionWithoutExercises = "session_without_exercises";
    public const string SessionUnscheduled = "session_unscheduled";

    // @BR-f06a-phat-hanh-vong-doi-003
    internal static PublishBlocker NoScheduledSessions() =>
        new(NoSessions, "Phase chưa có buổi tập nào được xếp vào lịch tuần.", []);

    // @BR-f06a-phat-hanh-vong-doi-004: nêu MỌI buổi thiếu bài
    internal static PublishBlocker WithoutExercises(IReadOnlyList<string> sessions) =>
        new(SessionWithoutExercises, $"Buổi {string.Join(", ", sessions)} chưa có bài.", sessions);

    // @BR-f06a-phat-hanh-vong-doi-005
    internal static PublishBlocker Unscheduled(IReadOnlyList<string> sessions) =>
        new(SessionUnscheduled, $"Buổi {string.Join(", ", sessions)} chưa xếp vào thứ nào.", sessions);

    // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): không có điều kiện chặn theo ngày kết thúc dự kiến — phase đã qua toàn bộ ngày dự kiến vẫn
    // phát hành được (Đang chạy nếu chương trình không có phase chạy), coach tự kết thúc
}

/// <summary>@ADR-f06a-phat-hanh-vong-doi-002 @ADR-f06a-phat-hanh-vong-doi-008: cùng một định nghĩa "đủ buổi để phát hành" cho lưu phase Đã lên lịch.</summary>
public static class PhaseBlockers
{
    // @BR-f06a-phat-hanh-vong-doi-031: không buổi nào xếp thứ / buổi đã xếp thứ thiếu bài / buổi chưa xếp thứ — không xét ngày
    public static IReadOnlyList<PublishBlocker> ForScheduledSave(Phase phase)
    {
        ArgumentNullException.ThrowIfNull(phase);
        return phase.SessionBlockers();
    }
}
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — thêm ngay TRƯỚC method `SessionOn` (dòng `/// <summary>@BR-f05a-phase-buoi-tap-013: lịch tuần mẫu áp y hệt mọi tuần …`):
```csharp
    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-002: MỌI điều kiện chặn phát hành (không dừng ở lỗi đầu) theo thứ tự no_sessions → buổi thiếu bài →
    /// buổi chưa xếp thứ. Dùng chung cho kiểm tra trước phát hành, phát hành và lưu phase Đã lên lịch.
    /// @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): ngày kết thúc dự kiến trước hôm nay KHÔNG chặn — vì vậy không nhận "hôm nay".
    /// </summary>
    public IReadOnlyList<PublishBlocker> PublishBlockers() => SessionBlockers();

    /// <summary>@ADR-f06a-phat-hanh-vong-doi-002: 3 điều kiện về buổi (PublishBlockers và PhaseBlockers.ForScheduledSave dùng chung).</summary>
    internal IReadOnlyList<PublishBlocker> SessionBlockers()
    {
        var sessions = Sessions; // theo Position
        var scheduled = sessions.Where(s => s.Weekday is not null).ToList();
        var blockers = new List<PublishBlocker>();

        // @BR-f06a-phat-hanh-vong-doi-003: ít nhất một buổi xếp vào một thứ
        if (scheduled.Count == 0)
            blockers.Add(PublishBlocker.NoScheduledSessions());

        // @BR-f06a-phat-hanh-vong-doi-004: mỗi buổi đã xếp thứ có ít nhất một bài — nêu mọi buổi thiếu
        var withoutExercises = scheduled.Where(s => s.Exercises.Count == 0).Select(s => s.Name).ToList();
        if (withoutExercises.Count > 0)
            blockers.Add(PublishBlocker.WithoutExercises(withoutExercises));

        // @BR-f06a-phat-hanh-vong-doi-005 (OQ-01): không còn buổi chưa xếp thứ
        var unscheduled = sessions.Where(s => s.Weekday is null).Select(s => s.Name).ToList();
        if (unscheduled.Count > 0)
            blockers.Add(PublishBlocker.Unscheduled(unscheduled));

        return blockers;
    }

```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhasePublishBlockerTests"`
Expected: PASS — 9 kết quả Passed (6 Fact + Theory `BR006…` 3 dòng).

- [x] **Step 5: Domain test cho `Publish` và `EnsureEditable` (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseLifecycleTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F06a vòng đời phase. Task 1: Publish + EnsureEditable; Task 3 thêm Activate, Task 4 End, Task 5 Unschedule + mutator.</summary>
public sealed class PhaseLifecycleTests
{
    /// <summary>Thứ Sáu 04/12/2026 — "hôm nay" của spec F06a.</summary>
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static DomainException ErrorOf(Action action) => Assert.Throws<DomainException>(action);

    // @BR-f06a-phat-hanh-vong-doi-012: bắt đầu hôm nay / trong quá khứ, chương trình không có phase chạy → Đang chạy ngay
    [Theory]
    [InlineData(2026, 12, 4)]
    [InlineData(2026, 11, 10)]
    public void BR012_Start_today_or_past_without_running_phase_runs_now(int year, int month, int day)
    {
        var start = new DateOnly(year, month, day);
        var phase = PhaseFixtures.Publishable(start);

        var transition = phase.Publish(Today, programHasRunning: false, startToday: false);

        Assert.Equal(PhaseStatus.Running, phase.Status);
        Assert.Equal(new PhaseTransition(PhaseStatus.Draft, PhaseStatus.Running, start, null), transition);
        Assert.Equal(start, phase.StartDate);
    }

    // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): phase 01/10–28/10 đã qua toàn bộ ngày dự kiến, chương trình chưa có phase chạy → không
    // lỗi chặn, phát hành → Đang chạy (coach tự kết thúc sau)
    [Fact]
    public void BR006_Phase_ending_before_today_publishes_and_runs()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 10, 1));
        Assert.True(phase.EndDate < Today);
        Assert.Empty(phase.PublishBlockers());

        var transition = phase.Publish(Today, programHasRunning: false, startToday: false);

        Assert.Equal(PhaseStatus.Running, phase.Status);
        Assert.Equal(new PhaseTransition(PhaseStatus.Draft, PhaseStatus.Running, new DateOnly(2026, 10, 1), null), transition);
    }

    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): ngày bắt đầu (sau "Phát hành ngay") từ hôm nay trở về trước mà chương trình còn phase
    // chạy → phase.publish_running_exists; phase vẫn Nháp, ngày bắt đầu không đổi
    [Theory]
    [InlineData(2026, 12, 1, false)]
    [InlineData(2026, 12, 4, false)]
    [InlineData(2026, 12, 8, true)]
    public void BR013_Start_from_today_or_past_while_another_phase_runs_is_rejected(int year, int month, int day, bool startToday)
    {
        var start = new DateOnly(year, month, day);
        var phase = PhaseFixtures.Publishable(start);

        var error = ErrorOf(() => phase.Publish(Today, programHasRunning: true, startToday));

        Assert.Equal(PhaseStateCodes.PublishRunningExists, error.Code);
        Assert.Equal((PhaseStatus.Draft, start), (phase.Status, phase.StartDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-014: bắt đầu sau hôm nay → Đã lên lịch dù chương trình còn phase chạy
    // (lên lịch phase kế tiếp trong lúc phase trước còn chạy)
    [Fact]
    public void BR013_Future_start_while_another_phase_runs_is_scheduled()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));

        var transition = phase.Publish(Today, programHasRunning: true, startToday: false);

        Assert.Equal((PhaseStatus.Scheduled, PhaseStatus.Scheduled), (phase.Status, transition.To));
        Assert.Equal(new DateOnly(2026, 12, 8), phase.StartDate);
    }

    // @BR-f06a-phat-hanh-vong-doi-014: bắt đầu sau hôm nay → Đã lên lịch, kể cả khi chương trình không có phase chạy
    [Fact]
    public void BR014_Future_start_is_scheduled()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));

        phase.Publish(Today, programHasRunning: false, startToday: false);

        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        Assert.Equal(new DateOnly(2026, 12, 8), phase.StartDate);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001 (ADR-f06a-phat-hanh-vong-doi-013): "Phát hành ngay" với ngày bắt đầu tương lai → bắt đầu hôm nay;
    // ngày bắt đầu không ở tương lai thì giữ nguyên. StartDateOnPublish cho cùng ngày đó mà không đổi gì. (Còn phase chạy → BR013 ở trên.)
    [Theory]
    [InlineData(2026, 12, 8, 2026, 12, 4)]
    [InlineData(2026, 11, 10, 2026, 11, 10)]
    public void ADR001_Start_today_moves_only_a_future_start(int y, int m, int d, int ey, int em, int ed)
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(y, m, d));
        Assert.Equal(new DateOnly(ey, em, ed), phase.StartDateOnPublish(Today, startToday: true));
        Assert.Equal(new DateOnly(y, m, d), phase.StartDate);

        var transition = phase.Publish(Today, programHasRunning: false, startToday: true);

        Assert.Equal(new DateOnly(ey, em, ed), phase.StartDate);
        Assert.Equal(new DateOnly(ey, em, ed), transition.StartDate);
        Assert.Equal(PhaseStatus.Running, phase.Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-001: chỉ phase Nháp phát hành được — phát hành lần hai → phase.publish_not_draft, giữ nguyên
    [Fact]
    public void BR001_Only_a_draft_can_be_published()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));
        phase.Publish(Today, false, false);

        var error = ErrorOf(() => phase.Publish(Today, false, false));

        Assert.Equal(PhaseStateCodes.PublishNotDraft, error.Code);
        Assert.Equal("Chỉ phát hành được phase Nháp.", error.Message);
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-002: Publish tự kiểm lại điều kiện chặn (phòng thủ) — còn lỗi → phase.not_publishable, vẫn Nháp
    [Fact]
    public void ADR002_Publish_rechecks_blockers()
    {
        var phase = PhaseFixtures.Draft(new DateOnly(2026, 12, 8));

        var error = ErrorOf(() => phase.Publish(Today, false, startToday: true));

        Assert.Equal(PhaseStateCodes.NotPublishable, error.Code);
        Assert.Equal(PhaseStatus.Draft, phase.Status);
        Assert.Equal(new DateOnly(2026, 12, 8), phase.StartDate);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001: phase mới chưa có ngày kết thúc thực tế
    [Fact]
    public void ADR001_New_and_published_phases_have_no_ended_on()
    {
        var phase = PhaseFixtures.Publishable(Today);
        Assert.Null(phase.EndedOn);

        phase.Publish(Today, false, false);

        Assert.Null(phase.EndedOn);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001: Nháp và Đã lên lịch sửa được; Đang chạy → phase.not_editable (câu chữ bảng lỗi).
    // Task 5 gắn EnsureEditable vào mọi mutator và thêm ca Kết thúc (BR-f06a-phat-hanh-vong-doi-032/033).
    [Fact]
    public void ADR001_Draft_and_scheduled_are_editable_running_is_not()
    {
        var draft = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));
        draft.EnsureEditable();

        draft.Publish(Today, false, false); // Scheduled
        draft.EnsureEditable();

        var running = PhaseFixtures.Publishable(Today);
        running.Publish(Today, false, false);
        var error = ErrorOf(running.EnsureEditable);
        Assert.Equal(PhaseStateCodes.NotEditable, error.Code);
        Assert.Equal("Phase đang chạy chỉ xem được, chưa sửa được.", error.Message);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseLifecycleTests"`
Expected: FAIL — build error `CS1061: 'Phase' does not contain a definition for 'Publish'` (và `EndedOn`, `EnsureEditable`, `StartDateOnPublish`) / `CS0117: 'PhaseStateCodes' does not contain a definition for 'PublishRunningExists'`.

- [x] **Step 6: `Phase.EndedOn`, `Phase.Publish`, `Phase.EnsureEditable` (xanh)**

`backend/src/Coaching.Domain/Plans/Phase.cs`:

1) Thêm property ngay SAU dòng `public PhaseStatus Status { get; private set; }`:
```csharp

    /// <summary>
    /// @BR-f06a-phat-hanh-vong-doi-020 @ADR-f06a-phat-hanh-vong-doi-012: ngày kết thúc thực tế (giờ VN) — chỉ có khi Ended
    /// (CK_Phases_EndedOn); khác <see cref="EndDate"/> (kết thúc dự kiến).
    /// </summary>
    public DateOnly? EndedOn { get; private set; }
```

2) Thêm ngay SAU method `PublishBlockers`/`SessionBlockers` vừa thêm ở Step 4 (trước `SessionOn`):
```csharp
    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-001: phát hành phase Nháp. <paramref name="programHasRunning"/> = chương trình đang có phase Đang
    /// chạy khác (handler đọc sau khi khoá chương trình — ADR-f06a-phat-hanh-vong-doi-003). <paramref name="startToday"/> = lựa chọn
    /// "Phát hành ngay" của web (ADR-f06a-phat-hanh-vong-doi-013, OQ-T4).
    /// </summary>
    public PhaseTransition Publish(DateOnly today, bool programHasRunning, bool startToday)
    {
        // @BR-f06a-phat-hanh-vong-doi-001 @BR-f06a-phat-hanh-vong-doi-022: chỉ từ Nháp
        if (Status != PhaseStatus.Draft)
            throw new DomainException(PhaseStateCodes.PublishNotDraft, "Chỉ phát hành được phase Nháp.");

        // @ADR-f06a-phat-hanh-vong-doi-002: phòng thủ — handler đã trả danh sách lỗi chặn trước khi gọi
        if (PublishBlockers().Count > 0)
            throw new DomainException(PhaseStateCodes.NotPublishable, "Phase chưa đủ điều kiện phát hành.");

        // @ADR-f06a-phat-hanh-vong-doi-013: "Phát hành ngay" khi ngày bắt đầu ở tương lai → bắt đầu hôm nay (tuần 1 từ hôm nay)
        var start = StartDateOnPublish(today, startToday);

        // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): bắt đầu từ hôm nay trở về trước mà chương trình còn phase Đang chạy → từ chối TRƯỚC khi
        // đổi gì (handler kiểm trước để trả 409 phase.running_exists có tên phase đang chạy — đây là phòng thủ)
        if (start <= today && programHasRunning)
            throw new DomainException(PhaseStateCodes.PublishRunningExists,
                "Chương trình đang có phase chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.");

        var from = Status;
        StartDate = start;
        // @BR-f06a-phat-hanh-vong-doi-012: tới ngày bắt đầu (chương trình không có phase chạy) → Đang chạy ngay
        // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): kể cả khi ngày kết thúc dự kiến đã qua — coach tự kết thúc
        // @BR-f06a-phat-hanh-vong-doi-014: bắt đầu sau hôm nay → Đã lên lịch (kể cả khi còn phase chạy — BR-013)
        // NFR-f06a-phat-hanh-vong-doi-004: today là ngày giờ VN do handler lấy từ IClock
        Status = start <= today ? PhaseStatus.Running : PhaseStatus.Scheduled;
        return new PhaseTransition(from, Status, StartDate, null);
    }

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-013: ngày bắt đầu phase sẽ có nếu phát hành hôm nay — "Phát hành ngay" (<paramref name="startToday"/>)
    /// với ngày bắt đầu ở tương lai thì là hôm nay, ngược lại giữ ngày đã soạn. Không đổi gì (handler dùng để kiểm chồng ngày và BR-013
    /// trước khi gọi <see cref="Publish"/>).
    /// </summary>
    public DateOnly StartDateOnPublish(DateOnly today, bool startToday) => startToday && StartDate > today ? today : StartDate;

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-001: phase Đang chạy (đến F06b — OQ-11) và phase Kết thúc không sửa được. Task 5 gọi ở đầu mọi mutator
    /// (UpdateInfo, ReplaceSessions, ReplaceMenu, PinOriginalMenu, ReplaceSupplements, SetTargets, SetCheckInMetrics).
    /// </summary>
    public void EnsureEditable()
    {
        if (Status == PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.NotEditable, "Phase đang chạy chỉ xem được, chưa sửa được.");
        if (Status == PhaseStatus.Ended)
            throw new DomainException(PhaseStateCodes.NotEditable, "Phase đã kết thúc, không sửa được.");
    }

```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS — `PhaseLifecycleTests` 14 kết quả Passed (Theory `BR012` 2 + Theory `BR013_Start…` 3 + Theory `ADR001_Start_today…` 2 + 7 Fact), `PhasePublishBlockerTests` Passed, mọi test Domain cũ (`PhaseTests`, `PhaseCloneTests`, …) vẫn Passed.

- [x] **Step 7: Application test cho `PhaseLifecycle` và `PublishPhaseHandler` (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs`:

1) Trong `FakePhaseRepository`, thay
```csharp
    public Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default) =>
        throw new NotImplementedException();
```
bằng
```csharp
    /// <summary>F06a: như <see cref="GetAsync"/>; ghi version client gửi vào <see cref="ExpectedVersions"/>.</summary>
    public async Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default)
    {
        ExpectedVersions.Add(expectedVersion);
        return await GetAsync(id, coachId, ct);
    }

    public List<byte[]> ExpectedVersions { get; } = [];

    /// <summary>@ADR-f06a-phat-hanh-vong-doi-003: mọi phase của chương trình (mọi trạng thái) cho ListInProgramForUpdateAsync.</summary>
    public List<Phase> InProgram { get; } = [];

    /// <summary>@ADR-f06a-phat-hanh-vong-doi-003: chương trình đã bị khoá (theo thứ tự gọi).</summary>
    public List<Guid> Locks { get; } = [];

    public Task LockProgramAsync(Guid programId, CancellationToken ct = default)
    {
        Locks.Add(programId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(InProgram
            .Where(p => p.ProgramId == programId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .ToList());
```

2) Trong `FakeUnitOfWork`, thay
```csharp
    public Task<Result<T>> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken = default) => operation(cancellationToken);
```
bằng
```csharp
    /// <summary>F06a: số lần mở transaction (lệnh vòng đời luôn chạy trong transaction — ADR-f06a-phat-hanh-vong-doi-003).</summary>
    public int Transactions { get; private set; }

    public Task<Result<T>> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken = default)
    {
        Transactions++;
        return operation(cancellationToken);
    }
```

3) Thêm ngay TRƯỚC dòng `internal static class PlanFakes`:
```csharp
/// <summary>@ADR-f06a-phat-hanh-vong-doi-007: audit giả — <see cref="FakeAuditEntry.System"/> = ghi bằng RecordSystem (actor null).</summary>
internal sealed class FakeAuditLog : IAuditLog
{
    public List<FakeAuditEntry> Entries { get; } = [];

    public void Record(string action, string entityType, string entityId, string? details = null) =>
        Entries.Add(new FakeAuditEntry(action, entityType, entityId, details, false));

    public void RecordSystem(string action, string entityType, string entityId, string? details = null) =>
        Entries.Add(new FakeAuditEntry(action, entityType, entityId, details, true));
}

internal sealed record FakeAuditEntry(string Action, string EntityType, string EntityId, string? Details, bool System);

/// <summary>NFR-f06a-phat-hanh-vong-doi-004: đồng hồ giả — "hôm nay" theo giờ VN, bây giờ = 00:00 giờ VN của ngày đó.</summary>
internal sealed class FakeClock(DateOnly today) : IClock
{
    public DateTimeOffset VietnamNow { get; } = new(today.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7));

    public DateTimeOffset UtcNow => VietnamNow.ToUniversalTime();

    public DateOnly Today => today;

    public DateTimeOffset ToVietnamTime(DateTimeOffset instant) => instant.ToOffset(TimeSpan.FromHours(7));
}

```

4) Trong `internal static class PlanFakes`, thêm ngay SAU method `Phase(Guid coachId, string name = "PPL + Upper")`:
```csharp

    /// <summary>
    /// F06a: phase Nháp đủ điều kiện phát hành trong chương trình <paramref name="programId"/> — 5 buổi/tuần Push(T2) Pull(T3) Upper(T5)
    /// Legs(T6) Lower(T7), mỗi buổi 1 bài (bài thư viện Id mới, bản chụp có video).
    /// </summary>
    public static Phase PublishablePhase(Guid coachId, Guid programId, Guid studentId, DateOnly start, int weeks = 4,
        string name = "Phase 3")
    {
        var phase = Coaching.Domain.Plans.Phase.CreateDraft(programId, coachId, studentId,
            new PhaseInfo(name, start, weeks, 5, "Recomp · giảm mỡ, tăng cơ", null));
        var snapshot = new ExerciseSnapshot("Bench press", "Ngực", "Barbell", "https://www.youtube.com/watch?v=fake");
        (string Name, int Weekday)[] sessions = [("Push", 0), ("Pull", 1), ("Upper", 3), ("Legs", 4), ("Lower", 5)];
        phase.ReplaceSessions(
            sessions.Select(s => new SessionDraft(null, s.Name, null, null, null, null, s.Weekday,
                [new SessionExerciseDraft(null, Guid.NewGuid(), null, null, null, null, null, null)])).ToList(),
            _ => snapshot, _ => PlanDose.Default);
        return phase;
    }

    /// <summary>@BR-f06a-phat-hanh-vong-doi-002 @BR-f06a-phat-hanh-vong-doi-018: đổi trạng thái coaching của học viên giả.</summary>
    public static Student WithCoaching(Student student, CoachingStatus status)
    {
        student.ChangeCoachingStatus(status, "Kiểm thử vòng đời phase", Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        return student;
    }
```

`backend/tests/Coaching.Application.Tests/Plans/PhaseLifecycleMappingTests.cs`:
```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PhaseLifecycleMappingTests
{
    // @ADR-f06a-phat-hanh-vong-doi-001: mỗi mã "sai trạng thái" của Domain → Error 409 giữ nguyên mã + câu chữ (Try và Check)
    [Theory]
    [InlineData(PhaseStateCodes.PublishNotDraft)]
    [InlineData(PhaseStateCodes.PublishRunningExists)]
    [InlineData(PhaseStateCodes.EndNotRunning)]
    [InlineData(PhaseStateCodes.UnscheduleNotScheduled)]
    [InlineData(PhaseStateCodes.NotEditable)]
    public void ADR001_State_codes_map_to_409(string code)
    {
        var tried = PhaseLifecycle.Try(() => throw new DomainException(code, "Câu chữ Domain."));
        var checkedError = PhaseLifecycle.Check(() => throw new DomainException(code, "Câu chữ Domain."));

        Assert.False(tried.IsSuccess);
        Assert.Equal((code, "Câu chữ Domain.", ErrorKind.Conflict), (tried.Error!.Code, tried.Error.Message, tried.Error.Kind));
        Assert.Equal((code, ErrorKind.Conflict), (checkedError!.Code, checkedError.Kind));
    }

    // @ADR-f06a-phat-hanh-vong-doi-001: mã khác (vd. phase.not_publishable, phase.next_start_invalid) vẫn ném → 400 qua GlobalExceptionHandler
    [Theory]
    [InlineData(PhaseStateCodes.NotPublishable)]
    [InlineData(PhaseStateCodes.NextStartInvalid)]
    public void ADR001_Other_domain_codes_still_throw(string code)
    {
        Assert.Equal(code, Assert.Throws<DomainException>(() => PhaseLifecycle.Try(() => throw new DomainException(code, "x"))).Code);
        Assert.Equal(code, Assert.Throws<DomainException>(() => PhaseLifecycle.Check(() => throw new DomainException(code, "x"))).Code);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001: thành công → Try trả transition, Check trả null
    [Fact]
    public void ADR001_Success_passes_through()
    {
        var transition = new PhaseTransition(PhaseStatus.Draft, PhaseStatus.Scheduled, new DateOnly(2026, 12, 8), null);

        Assert.Equal(transition, PhaseLifecycle.Try(() => transition).Value);
        Assert.Null(PhaseLifecycle.Check(() => { }));
    }

    // @ADR-f06a-phat-hanh-vong-doi-001: đúng 5 mã map 409 — thêm mã trạng thái mới phải thêm vào đây (trade-off của ADR)
    [Fact]
    public void ADR001_State_conflict_codes_are_exactly_the_five_state_codes()
    {
        Assert.Equal(
            new[]
            {
                PhaseStateCodes.EndNotRunning, PhaseStateCodes.NotEditable, PhaseStateCodes.PublishNotDraft,
                PhaseStateCodes.PublishRunningExists, PhaseStateCodes.UnscheduleNotScheduled,
            },
            PhaseErrors.StateConflictCodes.Order(StringComparer.Ordinal));
    }

    // @ADR-f06a-phat-hanh-vong-doi-007: Details JSON {"from","to","startDate","endedOn"} đọc lại được; @BR-f06a-phat-hanh-vong-doi-023:
    // "reason" chỉ có khi truyền lý do (phase.ended), đọc lại nguyên văn
    [Fact]
    public void ADR007_Audit_details_round_trip()
    {
        var transition = new PhaseTransition(PhaseStatus.Running, PhaseStatus.Ended, new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 9));

        var details = PhaseAudit.Details(transition);

        Assert.Equal("""{"from":"Running","to":"Ended","startDate":"2026-11-10","endedOn":"2026-12-09"}""", details);
        Assert.Equal(new PhaseAuditDetails("Running", "Ended", new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 9)),
            PhaseAudit.ParseDetails(details));
        Assert.Null(PhaseAudit.ParseDetails(null));
        Assert.Null(PhaseAudit.ParseDetails("Active→Ended")); // dòng audit không phải JSON (coaching_status.changed) → null
        Assert.Equal("Học viên chấn thương vai",
            PhaseAudit.ParseDetails(PhaseAudit.Details(transition, "Học viên chấn thương vai"))!.Reason);
    }
}
```

`backend/tests/Coaching.Application.Tests/Plans/PublishPhaseHandlerTests.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class PublishPhaseHandlerTests
{
    /// <summary>Thứ Sáu 04/12/2026 — "hôm nay" của spec F06a (giờ VN).</summary>
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static readonly string Version = Convert.ToBase64String(new byte[] { 0, 0, 0, 0, 0, 0, 7, 209 });

    private readonly (CurrentCoach Coach, Guid CoachId) _coach = PlanFakes.CurrentCoach();
    private readonly FakePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeAuditLog _audit = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Guid _programId = Guid.NewGuid();
    private readonly Student _student;

    public PublishPhaseHandlerTests()
    {
        _student = PlanFakes.Student(_coach.CoachId);
        _students.Students.Add(_student);
    }

    // Task 2 thêm IExerciseRepository, Task 3 thêm PhaseActivation — sửa đúng factory này
    private PublishPhaseHandler Handler() =>
        new(_coach.Coach, _students, _phases, _audit, new FakeClock(Today), _unitOfWork);

    /// <summary>Phase của chương trình (có trong ListInProgramForUpdateAsync); <paramref name="target"/> = phase được nạp để phát hành.</summary>
    private Phase InProgram(DateOnly start, string name = "Phase 3", bool target = true, int weeks = 4)
    {
        var phase = PlanFakes.PublishablePhase(_coach.CoachId, _programId, _student.Id, start, weeks, name);
        _phases.InProgram.Add(phase);
        if (target)
            _phases.Phases.Add(phase);
        return phase;
    }

    private Task<Result<PhaseDetailDto>> PublishAsync(Phase phase, bool? startToday = null, string? version = null) =>
        Handler().HandleAsync(phase.Id, new PublishPhaseCommand(version ?? Version, startToday));

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @ADR-f06a-phat-hanh-vong-doi-011: thiếu version → 400 phase.version_required, không mở transaction
    [Fact]
    public async Task ADR011_Missing_version_is_rejected_before_anything()
    {
        var phase = InProgram(Today);

        var result = await Handler().HandleAsync(phase.Id, new PublishPhaseCommand(null, null));

        Assert.Equal("phase.version_required", result.Error!.Code);
        Assert.Equal(0, _unitOfWork.Transactions);
        Assert.Equal(PhaseStatus.Draft, phase.Status);
    }

    // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác → 404 phase.not_found
    [Fact]
    public async Task NFR005_Phase_of_another_coach_is_not_found()
    {
        var foreign = PlanFakes.PublishablePhase(Guid.NewGuid(), _programId, _student.Id, Today);
        _phases.Phases.Add(foreign);

        var result = await PublishAsync(foreign);

        Assert.Equal((ErrorKind.NotFound, "phase.not_found"), (result.Error!.Kind, result.Error.Code));
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-034 @ADR-f06a-phat-hanh-vong-doi-003: bắt đầu hôm nay, chương trình chưa có
    // phase chạy → Đang chạy; khoá chương trình trong transaction; đúng một dòng phase.published của coach; một SaveChanges
    [Fact]
    public async Task BR012_Draft_starting_today_runs_with_one_history_row_by_the_coach()
    {
        var phase = InProgram(Today);

        var result = await PublishAsync(phase);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("Running", result.Value.Status);
        Assert.Equal(new[] { _programId }, _phases.Locks);
        Assert.Equal((1, 1), (_unitOfWork.Transactions, _unitOfWork.SaveCount));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal((PhaseAudit.Published, PhaseAudit.EntityType, phase.Id.ToString(), false),
            (entry.Action, entry.EntityType, entry.EntityId, entry.System));
        Assert.Equal(new PhaseAuditDetails("Draft", "Running", Today, null), PhaseAudit.ParseDetails(entry.Details));
    }

    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): phase 2 Đang chạy (03/11–30/11, quá hạn); phase 3 bắt đầu 01/12 ≤ hôm nay, hoặc 08/12 với
    // "Phát hành ngay" (→ 04/12) → 409 phase.running_exists nêu phase 2; phase 3 vẫn Nháp, ngày giữ nguyên, không ghi gì
    [Theory]
    [InlineData(1, false)]
    [InlineData(8, true)]
    public async Task BR013_Start_from_today_while_phase_2_runs_is_rejected(int startDay, bool startToday)
    {
        var phase2 = InProgram(new DateOnly(2026, 11, 3), "Phase 2", target: false);
        phase2.Publish(new DateOnly(2026, 11, 3), programHasRunning: false, startToday: false); // Đang chạy, quá hạn 30/11
        var phase3 = InProgram(new DateOnly(2026, 12, startDay));

        var result = await PublishAsync(phase3, startToday);

        Assert.Equal((ErrorKind.Conflict, "phase.running_exists",
                "Phase Phase 2 đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay."),
            (result.Error!.Kind, result.Error.Code, result.Error.Message));
        Assert.Equal((PhaseStatus.Draft, new DateOnly(2026, 12, startDay)), (phase3.Status, phase3.StartDate));
        Assert.Equal(PhaseStatus.Running, phase2.Status);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-013: phase 3 bắt đầu 01/12 chồng phase 2 Đang chạy 10/11–07/12 → báo
    // chồng ngày (409 phase.overlaps) trước "đang có phase chạy"
    [Fact]
    public async Task BR007_Overlap_is_reported_before_the_running_phase()
    {
        var phase2 = InProgram(new DateOnly(2026, 11, 10), "Phase 2", target: false);
        phase2.Publish(Today, false, false);
        var phase3 = InProgram(new DateOnly(2026, 12, 1));

        var result = await PublishAsync(phase3);

        Assert.Equal((ErrorKind.Conflict, "phase.overlaps", "Trùng ngày với phase Phase 2 (10/11–07/12)."),
            (result.Error!.Kind, result.Error.Code, result.Error.Message));
        Assert.Equal(PhaseStatus.Draft, phase3.Status);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-014: bắt đầu 08/12 > hôm nay → Đã lên lịch, giữ ngày
    [Fact]
    public async Task BR014_Future_start_is_scheduled()
    {
        var phase = InProgram(new DateOnly(2026, 12, 8));

        var result = await PublishAsync(phase);

        Assert.Equal(("Scheduled", new DateOnly(2026, 12, 8)), (result.Value.Status, result.Value.StartDate));
        Assert.Equal(new PhaseAuditDetails("Draft", "Scheduled", new DateOnly(2026, 12, 8), null),
            PhaseAudit.ParseDetails(Assert.Single(_audit.Entries).Details));
    }

    // @ADR-f06a-phat-hanh-vong-doi-011 (ADR-f06a-phat-hanh-vong-doi-013, OQ-T4): startToday = true với ngày tương lai → bắt đầu hôm nay, Đang chạy
    [Fact]
    public async Task ADR011_Start_today_publishes_a_future_phase_from_today()
    {
        var phase = InProgram(new DateOnly(2026, 12, 8));

        var result = await PublishAsync(phase, startToday: true);

        Assert.Equal(("Running", Today), (result.Value.Status, result.Value.StartDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-001: phase đã lên lịch → 409 phase.publish_not_draft, không ghi gì
    [Fact]
    public async Task BR001_Publishing_a_scheduled_phase_is_a_conflict()
    {
        var phase = InProgram(new DateOnly(2026, 12, 8));
        phase.Publish(Today, false, false);

        var result = await PublishAsync(phase);

        Assert.Equal((ErrorKind.Conflict, "phase.publish_not_draft", "Chỉ phát hành được phase Nháp."),
            (result.Error!.Kind, result.Error.Code, result.Error.Message));
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-002: học viên đã kết thúc coaching → 409 phase.student_ended, phase vẫn Nháp, không khoá, không ghi
    [Fact]
    public async Task BR002_Phase_of_an_ended_student_is_not_published()
    {
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);
        var phase = InProgram(new DateOnly(2026, 12, 8));

        var result = await PublishAsync(phase);

        Assert.Equal((ErrorKind.Conflict, "phase.student_ended"), (result.Error!.Kind, result.Error.Code));
        Assert.Equal(PhaseStatus.Draft, phase.Status);
        Assert.Empty(_phases.Locks);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-002: học viên tạm dừng coaching vẫn phát hành được (học viên Chờ kích hoạt: mọi test khác — PlanFakes.Student
    // chưa kích hoạt)
    [Fact]
    public async Task BR002_Paused_student_can_be_published()
    {
        PlanFakes.WithCoaching(_student, CoachingStatus.Paused);
        var phase = InProgram(new DateOnly(2026, 12, 8));

        var result = await PublishAsync(phase);

        Assert.Equal("Scheduled", result.Value.Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-003 @BR-f06a-phat-hanh-vong-doi-034 @ADR-f06a-phat-hanh-vong-doi-002: phase chưa có buổi → 400
    // phase.not_publishable kèm issues; không đổi trạng thái, không có dòng lịch sử
    [Fact]
    public async Task BR003_Blocked_publish_returns_issues_and_writes_no_history()
    {
        var phase = Phase.CreateDraft(_programId, _coach.CoachId, _student.Id,
            new PhaseInfo("Phase 1", new DateOnly(2026, 12, 9), 4, 5, null, null));
        _phases.InProgram.Add(phase);
        _phases.Phases.Add(phase);

        var result = await PublishAsync(phase);

        Assert.Equal((ErrorKind.Validation, "phase.not_publishable", "Phase chưa đủ điều kiện phát hành."),
            (result.Error!.Kind, result.Error.Code, result.Error.Message));
        var issue = Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<PublishIssueDto>>(result.Error.Extensions!["issues"]));
        Assert.Equal(PublishBlocker.NoSessions, issue.Code);
        Assert.Equal(PhaseStatus.Draft, phase.Status);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-007: 3A đã lên lịch 08/12–04/01; phát hành 3B cùng ngày → 409 phase.overlaps nêu 3A + khoảng ngày
    [Fact]
    public async Task BR007_Overlapping_a_scheduled_phase_is_rejected()
    {
        var phase3A = InProgram(new DateOnly(2026, 12, 8), "Phase 3A", target: false);
        phase3A.Publish(Today, false, false);
        var phase3B = InProgram(new DateOnly(2026, 12, 8), "Phase 3B");

        var result = await PublishAsync(phase3B);

        Assert.Equal((ErrorKind.Conflict, "phase.overlaps", "Trùng ngày với phase Phase 3A (08/12–04/01)."),
            (result.Error!.Kind, result.Error.Code, result.Error.Message));
        AssertNothingSaved(); // transaction thật rollback (ExecuteInTransactionAsync) — trạng thái trong bộ nhớ không được lưu
    }

    // @BR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-013: phase 3 bắt đầu 08/12 nối tiếp phase 2 Đang chạy 10/11–07/12 → được
    // (Đã lên lịch)
    [Fact]
    public async Task BR007_Phase_right_after_the_running_one_is_published()
    {
        var phase2 = InProgram(new DateOnly(2026, 11, 10), "Phase 2", target: false);
        phase2.Publish(Today, false, false);
        var phase3 = InProgram(new DateOnly(2026, 12, 8));

        var result = await PublishAsync(phase3);

        Assert.Equal("Scheduled", result.Value.Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-003: lưu đụng rowversion → 409 phase.version_conflict; đụng UX_Phases_ProgramId_Running → 409 phase.conflict
    [Theory]
    [InlineData(false, "phase.version_conflict")]
    [InlineData(true, "phase.conflict")]
    public async Task ADR003_Write_conflicts_map_to_409(bool unique, string code)
    {
        var phase = InProgram(Today);
        _unitOfWork.Throw = unique
            ? new UniqueConstraintException(new InvalidOperationException("2601"))
            : new ConcurrencyConflictException(new InvalidOperationException("rowversion"));

        var result = await PublishAsync(phase);

        Assert.Equal((ErrorKind.Conflict, code), (result.Error!.Kind, result.Error.Code));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PhaseLifecycleMappingTests|FullyQualifiedName~PublishPhaseHandlerTests"`
Expected: FAIL — build error `CS0246: The type or namespace name 'PublishPhaseHandler' could not be found` (tương tự `PhaseLifecycle`, `PhaseAudit`, `PublishIssueDto`, `PhaseAuditDetails`, `PublishPhaseCommand`) và `CS0117: 'PhaseErrors' does not contain a definition for 'StateConflictCodes'`.

- [x] **Step 8: Application — `RecordSystem`, mã lỗi, `PhaseLifecycle`, `PhaseAudit`, overlap trên danh sách, DTO, port repository/lịch sử, 3 handler (xanh)**

`backend/src/Coaching.Application/Abstractions/IAuditLog.cs` — thêm vào interface, sau `Record`:
```csharp

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-007: ghi vết do Hệ thống thực hiện (job nền, tự chuyển khi đọc) — ActorUserId/ActorEmail = null.
    /// Quy ước: actor null = "Hệ thống"; chỉ method này được ghi actor null.
    /// </summary>
    void RecordSystem(string action, string entityType, string entityId, string? details = null);
```

`backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` — thêm ngay SAU khai báo `ListPublishedInProgramAsync(...)`:
```csharp

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: khoá dòng Programs (UPDLOCK, HOLDLOCK) tới hết transaction hiện tại —
    /// tuần tự hoá mọi thao tác vòng đời của một chương trình. Không có transaction → InvalidOperationException.
    /// </summary>
    Task LockProgramAsync(Guid programId, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-003: mọi phase của chương trình (mọi trạng thái), chỉ dòng Phases (không nạp buổi/thực đơn), được theo
    /// dõi để đổi trạng thái; theo ngày bắt đầu rồi Id. Gọi SAU <see cref="LockProgramAsync"/>.
    /// </summary>
    Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default);
```

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — thêm `using Coaching.Domain.Plans;` (sau `using Coaching.Application.Common;`) và thêm vào cuối class (trước `}` đóng class, sau `NotDraft`):
```csharp

    // @BR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-001
    public static readonly Error PublishNotDraft =
        new(PhaseStateCodes.PublishNotDraft, "Chỉ phát hành được phase Nháp.", ErrorKind.Conflict);

    // @ADR-f06a-phat-hanh-vong-doi-002 @BR-f06a-phat-hanh-vong-doi-003 @BR-f06a-phat-hanh-vong-doi-004 @BR-f06a-phat-hanh-vong-doi-005:
    // MỌI lỗi chặn trong extension "issues" = [{ code, text, sessions[] }]
    public static Error NotPublishable(IReadOnlyList<PublishBlocker> blockers) =>
        new(PhaseStateCodes.NotPublishable, "Phase chưa đủ điều kiện phát hành.", ErrorKind.Validation,
            new Dictionary<string, object?>
            {
                ["issues"] = blockers.Select(b => new PublishIssueDto(b.Code, b.Message, b.Sessions)).ToList(),
            });

    // @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: lần ghi vi phạm UX_Phases_ProgramId_Running (lưới an toàn dưới khoá)
    public static readonly Error Conflict =
        new("phase.conflict", "Trạng thái phase của học viên vừa thay đổi ở nơi khác. Tải lại rồi thử lại.", ErrorKind.Conflict);

    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): phát hành với ngày bắt đầu từ hôm nay trở về trước khi chương trình còn phase Đang chạy
    public static Error RunningExists(string runningPhaseName) =>
        new("phase.running_exists",
            $"Phase {runningPhaseName} đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.", ErrorKind.Conflict);

    // @ADR-f06a-phat-hanh-vong-doi-001: mã Domain "sai trạng thái" PhaseLifecycle map 409 — thêm mã mới thì thêm ở đây
    public static readonly IReadOnlySet<string> StateConflictCodes = new HashSet<string>(StringComparer.Ordinal)
    {
        PhaseStateCodes.PublishNotDraft,
        PhaseStateCodes.PublishRunningExists, // @BR-f06a-phat-hanh-vong-doi-013 — phòng thủ (handler kiểm trước)
        PhaseStateCodes.EndNotRunning,
        PhaseStateCodes.UnscheduleNotScheduled,
        PhaseStateCodes.NotEditable,
    };
```

`backend/src/Coaching.Application/Plans/PhaseLifecycle.cs`:
```csharp
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-001: GlobalExceptionHandler biến mọi DomainException thành 400, còn lỗi "sai trạng thái" của vòng đời phase
/// phải ra 409 — handler gọi method chuyển trạng thái của Phase qua đây. Mã ngoài <see cref="PhaseErrors.StateConflictCodes"/> (vd.
/// phase.not_publishable, phase.next_start_invalid) ném lại để ra 400 như mọi lỗi Domain.
/// </summary>
internal static class PhaseLifecycle
{
    public static Result<PhaseTransition> Try(Func<PhaseTransition> transition)
    {
        ArgumentNullException.ThrowIfNull(transition);
        try
        {
            return transition();
        }
        catch (DomainException e) when (PhaseErrors.StateConflictCodes.Contains(e.Code))
        {
            return new Error(e.Code, e.Message, ErrorKind.Conflict);
        }
    }

    /// <summary>Như <see cref="Try"/> cho thao tác không đổi trạng thái (vd. Phase.EnsureEditable — Task 5); null = hợp lệ.</summary>
    public static Error? Check(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        try
        {
            action();
            return null;
        }
        catch (DomainException e) when (PhaseErrors.StateConflictCodes.Contains(e.Code))
        {
            return new Error(e.Code, e.Message, ErrorKind.Conflict);
        }
    }
}
```

`backend/src/Coaching.Application/Plans/PhaseAudit.cs`:
```csharp
using System.Globalization;
using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: lịch sử đổi trạng thái phase dùng AuditLogs sẵn có — EntityType "Phase",
/// EntityId = Id phase, Details = JSON {"from","to","startDate","endedOn"} (ngày yyyy-MM-dd) + "reason" khi coach ghi lý do kết thúc
/// (@BR-f06a-phat-hanh-vong-doi-023). Actor null = "Hệ thống".
/// </summary>
public static class PhaseAudit
{
    public const string EntityType = "Phase";
    public const string Published = "phase.published";
    public const string Activated = "phase.activated";
    public const string Ended = "phase.ended";
    public const string Unscheduled = "phase.unscheduled";
    public const string ScheduledEdited = "phase.scheduled_edited";
    public const string SystemActorName = "Hệ thống";

    private const string DateFormat = "yyyy-MM-dd";

    /// <summary><paramref name="reason"/> != null → thêm khoá "reason" (chỉ phase.ended — BR-f06a-phat-hanh-vong-doi-023).</summary>
    public static string Details(PhaseTransition transition, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(transition);
        var details = new Dictionary<string, string?>
        {
            ["from"] = transition.From.ToString(),
            ["to"] = transition.To.ToString(),
            ["startDate"] = transition.StartDate.ToString(DateFormat, CultureInfo.InvariantCulture),
            ["endedOn"] = transition.EndedOn?.ToString(DateFormat, CultureInfo.InvariantCulture),
        };
        if (reason is not null)
            details["reason"] = reason;
        return JsonSerializer.Serialize(details);
    }

    /// <summary>null khi không có / không phải JSON object (dòng audit cũ của thực thể khác).</summary>
    public static PhaseAuditDetails? ParseDetails(string? details)
    {
        if (string.IsNullOrWhiteSpace(details))
            return null;
        try
        {
            using var json = JsonDocument.Parse(details);
            var root = json.RootElement;
            return root.ValueKind != JsonValueKind.Object
                ? null
                : new PhaseAuditDetails(Text(root, "from"), Text(root, "to"), Date(root, "startDate"), Date(root, "endedOn"),
                    Text(root, "reason"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // @BR-f06a-phat-hanh-vong-doi-034: người thực hiện = coach đang đăng nhập (IAuditLog lấy từ ICurrentUser);
    // @BR-f06a-phat-hanh-vong-doi-023: Task 4 truyền lý do kết thúc (đã trim, null = không ghi)
    public static void Record(IAuditLog audit, string action, Phase phase, PhaseTransition transition, string? reason = null) =>
        audit.Record(action, EntityType, phase.Id.ToString(), Details(transition, reason));

    // @BR-f06a-phat-hanh-vong-doi-034: tự chuyển ghi "Hệ thống"
    public static void RecordSystem(IAuditLog audit, string action, Phase phase, PhaseTransition transition) =>
        audit.RecordSystem(action, EntityType, phase.Id.ToString(), Details(transition));

    // @BR-f06a-phat-hanh-vong-doi-035 (Task 5): sửa phase Đã lên lịch — from = to = Scheduled
    public static void RecordScheduledEdit(IAuditLog audit, Phase phase) =>
        audit.Record(ScheduledEdited, EntityType, phase.Id.ToString(),
            Details(new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Scheduled, phase.StartDate, null)));

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateOnly? Date(JsonElement root, string name) =>
        Text(root, name) is { } text
        && DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}

/// <summary>Details của một dòng lịch sử phase; From/To là tên <see cref="PhaseStatus"/>; Reason chỉ có ở phase.ended khi coach ghi lý do.</summary>
public sealed record PhaseAuditDetails(string? From, string? To, DateOnly? StartDate, DateOnly? EndedOn, string? Reason = null);
```

`backend/src/Coaching.Application/Plans/PhaseOverlap.cs` — thêm method vào class `PhaseOverlap`, sau `FindAsync`:
```csharp

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-003 @ADR-f06a-phat-hanh-vong-doi-010: như <see cref="FindAsync"/> nhưng so trên danh sách phase của chương
    /// trình đã nạp SAU khoá (thấy cả thay đổi chưa lưu): bỏ chính <paramref name="phase"/> và các Id trong <paramref name="exceptIds"/>; chỉ
    /// phase Đã lên lịch / Đang chạy; theo ngày bắt đầu rồi Id. <paramref name="start"/> != null → so khoảng thử [start, start + 7×Weeks − 1]
    /// thay cho khoảng hiện tại (publish kiểm chồng ngày TRƯỚC Phase.Publish khi xét BR-f06a-phat-hanh-vong-doi-013).
    /// </summary>
    public static Error? Find(Phase phase, IReadOnlyList<Phase> programPhases, IReadOnlyCollection<Guid>? exceptIds = null,
        DateOnly? start = null)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(programPhases);
        var from = start ?? phase.StartDate;
        var to = start is null ? phase.EndDate : PhaseCalendar.EndDate(from, phase.Weeks);
        var clash = programPhases
            .Where(p => p.Id != phase.Id
                && p.ProgramId == phase.ProgramId
                && (exceptIds is null || !exceptIds.Contains(p.Id))
                && (p.Status == PhaseStatus.Scheduled || p.Status == PhaseStatus.Running))
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .FirstOrDefault(p => p.OverlapsWith(from, to)); // chồng ngày đối xứng
        return clash is null ? null : PhaseErrors.Overlaps(clash.Name, clash.StartDate, clash.EndDate);
    }
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs`:

1) Thay record `PhaseListItemDto` (2 dòng `public sealed record PhaseListItemDto(…)` … `}`) bằng:
```csharp
/// <summary>Một dòng của màn Giáo án. @BR-f06a-phat-hanh-vong-doi-020: <see cref="EndedOn"/> = ngày kết thúc thực tế (null trừ khi Ended).</summary>
public sealed record PhaseListItemDto(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, int Weeks, string Status,
    DateOnly? EndedOn = null)
{
    public static PhaseListItemDto From(Phase p) =>
        new(p.Id, p.Name, p.StartDate, p.EndDate, p.Weeks, p.Status.ToString(), p.EndedOn);
}
```
(xoá dòng `/// <summary>Một dòng của màn Giáo án.</summary>` cũ ngay trên record.)

2) Trong `PhaseDetailDto`, thay
```csharp
    IReadOnlyList<CheckInMetricDto> CheckInMetrics)
{
```
bằng
```csharp
    IReadOnlyList<CheckInMetricDto> CheckInMetrics,
    DateOnly? EndedOn = null) // @BR-f06a-phat-hanh-vong-doi-020 @ADR-f06a-phat-hanh-vong-doi-011
{
```
và thay
```csharp
        CheckInMetricDto.ListFrom(p.CheckInMetrics)); // @ADR-f05b-thuc-don-chi-tieu-010
```
bằng
```csharp
        CheckInMetricDto.ListFrom(p.CheckInMetrics), // @ADR-f05b-thuc-don-chi-tieu-010
        p.EndedOn);
```

3) Thêm vào cuối file:
```csharp

/// <summary>@ADR-f06a-phat-hanh-vong-doi-002: một lỗi chặn trong extension "issues" của phase.not_publishable.</summary>
public sealed record PublishIssueDto(string Code, string Text, IReadOnlyList<string> Sessions);

/// <summary>@ADR-f06a-phat-hanh-vong-doi-011: mức của một dòng "Kiểm tra trước khi phát hành".</summary>
public static class PublishCheckLevels
{
    public const string Ok = "ok";
    public const string Warn = "warn";
    public const string Block = "block";
}

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011: mã dòng kiểm tra ngoài 3 mã của PublishBlocker. block: publish_not_draft (BR-001), student_ended
/// (BR-002), overlaps (BR-007), running_exists (BR-013, OQ-05); warn/ok do Task 2 dùng (BR-008…011).
/// </summary>
public static class PublishCheckCodes
{
    public const string PublishNotDraft = "publish_not_draft";
    public const string StudentEnded = "student_ended";
    public const string Overlaps = "overlaps";
    public const string RunningExists = "running_exists";
    public const string ExerciseWithoutVideo = "exercise_without_video";
    public const string SessionsMismatch = "sessions_mismatch";
    public const string MenuEmpty = "menu_empty";
    public const string CheckInNone = "checkin_none";
    public const string ScheduleOk = "schedule_ok";
    public const string MenuOk = "menu_ok";
    public const string CheckInOk = "checkin_ok";
}

/// <summary>Một dòng kiểm tra: <see cref="ExerciseId"/> chỉ có ở exercise_without_video (web dựng link "Thêm video").</summary>
public sealed record PublishCheckItemDto(string Level, string Code, string Text, IReadOnlyList<string> Sessions, Guid? ExerciseId);

/// <summary>Buổi học viên thấy ngày đầu tiên; <see cref="DurationMinutes"/> null = chưa đặt thời lượng.</summary>
public sealed record PublishPreviewSessionDto(string Name, int ExerciseCount, int? DurationMinutes);

/// <summary><see cref="Date"/> = max(ngày bắt đầu, hôm nay); <see cref="Session"/> null = ngày nghỉ.</summary>
public sealed record PublishPreviewDto(DateOnly Date, PublishPreviewSessionDto? Session, string? Goal);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011 @ADR-f06a-phat-hanh-vong-doi-002: kết quả GET …/publish-check. <see cref="Today"/> = IClock.Today (giờ VN) để
/// web chọn lựa chọn "Khi nào phát hành"; <see cref="CanPublish"/> = không có dòng block.
/// </summary>
public sealed record PublishCheckDto(
    Guid PhaseId,
    string PhaseName,
    string Status,
    string Version,
    DateOnly Today,
    DateOnly StartDate,
    DateOnly EndDate,
    int Weeks,
    int SessionsPerWeek,
    bool ProgramHasRunning,
    string? RunningPhaseName,
    bool CanPublish,
    IReadOnlyList<PublishCheckItemDto> Items,
    PublishPreviewDto Preview);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: một dòng lịch sử phase (cũ → mới). <see cref="OccurredAt"/> theo giờ VN
/// (+07:00); <see cref="ActorName"/> = tên hiển thị coach, hoặc "Hệ thống" khi <see cref="BySystem"/>. Không có email.
/// @BR-f06a-phat-hanh-vong-doi-023: <see cref="Reason"/> = lý do kết thúc coach ghi (chỉ dòng phase.ended; null = không ghi).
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
    string? Reason = null);
```

`backend/src/Coaching.Application/Plans/IPhaseHistoryReader.cs`:
```csharp
namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-007: đọc lịch sử đổi trạng thái của một phase từ AuditLogs (cũ → mới). Không kiểm quyền — handler kiểm
/// phase thuộc coach trước khi gọi.
/// </summary>
public interface IPhaseHistoryReader
{
    Task<IReadOnlyList<PhaseHistoryItemDto>> ListAsync(Guid phaseId, CancellationToken ct = default);
}
```

`backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011: thân POST /api/admin/phases/{id}/publish. <see cref="Version"/> bắt buộc (base64 rowversion lúc mở);
/// <see cref="StartToday"/> true = "Phát hành ngay" (ADR-f06a-phat-hanh-vong-doi-013); null/false = theo ngày bắt đầu đã soạn.
/// </summary>
public sealed record PublishPhaseCommand(string? Version, bool? StartToday);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-003: phát hành phase Nháp — một transaction có khoá chương trình; lỗi ở bất
/// kỳ bước nào → rollback, không đổi trạng thái, không có dòng lịch sử (BR-f06a-phat-hanh-vong-doi-034 ví dụ 4).
/// </summary>
public sealed class PublishPhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IAuditLog audit,
    IClock clock,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, PublishPhaseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @ADR-f06a-phat-hanh-vong-doi-011: version bắt buộc như PUT
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // @ADR-f06a-phat-hanh-vong-doi-003: mọi bước nạp nằm TRONG delegate (execution strategy có thể chạy lại sau ChangeTracker.Clear)
        return await unitOfWork.ExecuteInTransactionAsync(
            token => PublishAsync(coach.Id, id, version, command.StartToday == true, token), ct);
    }

    private async Task<Result<PhaseDetailDto>> PublishAsync(Guid coachId, Guid id, byte[] version, bool startToday,
        CancellationToken ct)
    {
        // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác coi như không tồn tại
        if (await phases.GetForUpdateAsync(id, coachId, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @BR-f06a-phat-hanh-vong-doi-001: chỉ Nháp — kiểm trước học viên (thứ tự bảng lỗi); Phase.Publish kiểm lại
        if (phase.Status != PhaseStatus.Draft)
            return PhaseErrors.PublishNotDraft;

        // @BR-f06a-phat-hanh-vong-doi-002 (OQ-06): học viên đã kết thúc coaching → không phát hành; Tạm dừng / Chờ kích hoạt vẫn được
        if (await students.GetAsync(phase.StudentId, coachId, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: khoá chương trình rồi mới đọc các phase khác (tracked)
        await phases.LockProgramAsync(phase.ProgramId, ct);
        var programPhases = await phases.ListInProgramForUpdateAsync(phase.ProgramId, ct);

        // NFR-f06a-phat-hanh-vong-doi-004: "hôm nay" theo giờ Việt Nam, không theo giờ máy chủ
        var today = clock.Today;

        // @ADR-f06a-phat-hanh-vong-doi-002 @BR-f06a-phat-hanh-vong-doi-003 @BR-f06a-phat-hanh-vong-doi-004 @BR-f06a-phat-hanh-vong-doi-005:
        // mọi lỗi chặn trong một lần trả, không đổi gì. @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): ngày kết thúc dự kiến đã qua không chặn
        var blockers = phase.PublishBlockers();
        if (blockers.Count > 0)
            return PhaseErrors.NotPublishable(blockers);

        // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-014: trạng thái theo ngày bắt đầu và
        // việc chương trình đang có phase Đang chạy (đọc sau khoá)
        var running = programPhases.FirstOrDefault(p => p.Id != phase.Id && p.Status == PhaseStatus.Running);
        var hasRunning = running is not null;

        // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): ngày bắt đầu (sau "Phát hành ngay") từ hôm nay trở về trước mà chương trình còn phase
        // Đang chạy → 409 phase.running_exists nêu tên phase đó, không đổi gì. Kiểm SAU chồng ngày (@BR-f06a-phat-hanh-vong-doi-007 báo
        // trước, so trên khoảng ngày phase sẽ có) và TRƯỚC Phase.Publish (Domain ném phase.publish_running_exists cùng điều kiện — phòng thủ)
        var start = phase.StartDateOnPublish(today, startToday);
        if (running is not null && start <= today)
            return PhaseOverlap.Find(phase, programPhases, start: start) ?? PhaseErrors.RunningExists(running.Name);

        var transition = PhaseLifecycle.Try(() => phase.Publish(today, hasRunning, startToday));
        if (!transition.IsSuccess)
            return transition.Error!;

        // @BR-f06a-phat-hanh-vong-doi-007: khoảng ngày (sau "Phát hành ngay") không chồng phase Đã lên lịch / Đang chạy cùng chương trình;
        // chồng → trả lỗi, transaction rollback nên trạng thái vừa đổi trong bộ nhớ không được lưu
        if (PhaseOverlap.Find(phase, programPhases) is { } overlap)
            return overlap;

        // @BR-f06a-phat-hanh-vong-doi-034 @ADR-f06a-phat-hanh-vong-doi-007: một dòng lịch sử của coach, lưu cùng unit of work
        PhaseAudit.Record(audit, PhaseAudit.Published, phase, transition.Value);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict;
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.Conflict; // NFR-f06a-phat-hanh-vong-doi-002: UX_Phases_ProgramId_Running
        }

        return PhaseDetailDto.From(phase);
    }
}
```

`backend/src/Coaching.Application/Plans/Queries/GetPublishCheck.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011 @ADR-f06a-phat-hanh-vong-doi-002: kiểm tra trước khi phát hành — chỉ đọc (không khoá, không tự chuyển),
/// nên "chương trình đang có phase chạy" có thể trễ so với lúc bấm phát hành; POST …/publish luôn tính lại sau khoá.
/// </summary>
public sealed class GetPublishCheckHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IClock clock)
{
    public async Task<Result<PublishCheckDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f06a-phat-hanh-vong-doi-005
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        var today = clock.Today; // NFR-f06a-phat-hanh-vong-doi-004
        var published = await phases.ListPublishedInProgramAsync(phase.ProgramId, phase.Id, ct);
        var running = published.FirstOrDefault(p => p.Status == PhaseStatus.Running);

        var items = new List<PublishCheckItemDto>();
        // @BR-f06a-phat-hanh-vong-doi-001
        if (phase.Status != PhaseStatus.Draft)
            items.Add(Block(PublishCheckCodes.PublishNotDraft, PhaseErrors.PublishNotDraft.Message));
        // @BR-f06a-phat-hanh-vong-doi-002
        if (student.CoachingStatus == CoachingStatus.Ended)
            items.Add(Block(PublishCheckCodes.StudentEnded, PhaseErrors.StudentEnded.Message));
        // @BR-f06a-phat-hanh-vong-doi-003 @BR-f06a-phat-hanh-vong-doi-004 @BR-f06a-phat-hanh-vong-doi-005 (@BR-f06a-phat-hanh-vong-doi-006:
        // ngày kết thúc dự kiến đã qua không chặn)
        items.AddRange(phase.PublishBlockers().Select(b => Block(b.Code, b.Message, b.Sessions)));
        // @BR-f06a-phat-hanh-vong-doi-007
        if (PhaseOverlap.Find(phase, published) is { } overlap)
            items.Add(Block(PublishCheckCodes.Overlaps, overlap.Message));
        // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): ngày bắt đầu từ hôm nay trở về trước mà chương trình còn phase Đang chạy — cùng câu chữ
        // với 409 phase.running_exists của POST …/publish
        if (running is not null && phase.StartDate <= today)
            items.Add(Block(PublishCheckCodes.RunningExists, PhaseErrors.RunningExists(running.Name).Message));

        // Xem trước như học viên: ngày đầu tiên học viên mở app = max(ngày bắt đầu, hôm nay)
        var previewDate = phase.StartDate > today ? phase.StartDate : today;
        var session = phase.SessionOn(previewDate);
        var preview = new PublishPreviewDto(previewDate,
            session is null ? null : new PublishPreviewSessionDto(session.Name, session.Exercises.Count, session.DurationMinutes),
            phase.Goal);

        return new PublishCheckDto(phase.Id, phase.Name, phase.Status.ToString(), StudentVersion.Format(phase.Version), today,
            phase.StartDate, phase.EndDate, phase.Weeks, phase.SessionsPerWeek, running is not null, running?.Name,
            items.All(i => i.Level != PublishCheckLevels.Block), items, preview);
    }

    private static PublishCheckItemDto Block(string code, string text, IReadOnlyList<string>? sessions = null) =>
        new(PublishCheckLevels.Block, code, text, sessions ?? [], null);
}
```

`backend/src/Coaching.Application/Plans/Queries/GetPhaseHistory.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>@ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: lịch sử đổi trạng thái của phase (F10 mới có màn xem).</summary>
public sealed class GetPhaseHistoryHandler(CurrentCoach currentCoach, IPhaseRepository phases, IPhaseHistoryReader history)
{
    public async Task<Result<IReadOnlyList<PhaseHistoryItemDto>>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác coi như không tồn tại — kiểm bằng một cột (không nạp cả phase)
        if (await phases.GetVersionAsync(id, coach.Id, ct) is null)
            return PhaseErrors.NotFound;

        return Result<IReadOnlyList<PhaseHistoryItemDto>>.Success(await history.ListAsync(id, ct));
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm ngay SAU dòng `        services.AddScoped<DeletePhaseHandler>(); // @BR-f05a-phase-buoi-tap-030`:
```csharp
        services.AddScoped<PublishPhaseHandler>(); // @ADR-f06a-phat-hanh-vong-doi-011
        services.AddScoped<GetPublishCheckHandler>(); // @ADR-f06a-phat-hanh-vong-doi-002 @ADR-f06a-phat-hanh-vong-doi-011
        services.AddScoped<GetPhaseHistoryHandler>(); // @ADR-f06a-phat-hanh-vong-doi-007
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS — `PhaseLifecycleMappingTests` 10 kết quả (Theory 5 dòng + Theory 2 dòng + 3 Fact) Passed, `PublishPhaseHandlerTests` 16 kết quả (12 Fact + Theory `BR013` 2 + Theory `ADR003` 2) Passed; `ClonePhaseHandlerTests`, `SearchPhasesHandlerTests` vẫn Passed. (`Coaching.Infrastructure` chưa build lại được ở bước này — `AuditLog`/`PhaseRepository` chưa cài method mới — nên KHÔNG chạy solution; Step 10 làm xanh.)

- [x] **Step 9: Integration test cho publish / publish-check / history / đồng thời (đỏ)**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseLifecycleRequests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F06a: lời gọi vòng đời phase (Task 1: publish, publish-check, history; Task 4 thêm end; Task 5 thêm unschedule).</summary>
internal static class PhaseLifecycleRequests
{
    public static string PublishUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/publish";

    public static string PublishCheckUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/publish-check";

    public static string HistoryUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/history";

    /// <summary>NFR-f06a-phat-hanh-vong-doi-004: "hôm nay" theo giờ VN của host test (đồng hồ thật).</summary>
    public static DateOnly Today(ApiFactory factory) => factory.Services.GetRequiredService<IClock>().Today;

    /// <summary>Phase nháp đủ điều kiện phát hành: 1 buổi/tuần "Full body" xếp đúng thứ của ngày bắt đầu, 1 bài mới trong thư viện.</summary>
    public static async Task<PhaseDetailDto> PublishableDraftAsync(HttpClient admin, Guid studentId, DateOnly start, int weeks = 1,
        string name = "Phase 3")
    {
        var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command(name, start, weeks, 1));
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Goblet squat"));
        return await SessionExerciseRequests.SaveOkAsync(admin, draft,
        [
            new SessionDraft(null, "Full body", null, null, null, null, PhaseSession.WeekdayOf(start),
                [SessionExerciseRequests.Row(exercise.Id)]),
        ]);
    }

    public static Task<HttpResponseMessage> PublishAsync(HttpClient client, PhaseDetailDto phase, bool? startToday = null) =>
        client.PostAsJsonAsync(PublishUrl(phase.Id), new { version = phase.Version, startToday });

    public static async Task<PhaseDetailDto> PublishOkAsync(HttpClient client, PhaseDetailDto phase, bool? startToday = null)
    {
        var response = await PublishAsync(client, phase, startToday);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static async Task<PublishCheckDto> CheckAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<PublishCheckDto>(PublishCheckUrl(id)))!;

    public static async Task<List<PhaseHistoryItemDto>> HistoryAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<List<PhaseHistoryItemDto>>(HistoryUrl(id)))!;

    /// <summary>Số dòng AuditLogs của phase (BR-f06a-phat-hanh-vong-doi-034: lệnh bị từ chối không có dòng nào).</summary>
    public static Task<int> AuditRowsAsync(ApiFactory factory, Guid phaseId) =>
        PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()}");

    /// <summary>Extension "issues" của ProblemDetails phase.not_publishable.</summary>
    public static async Task<List<PublishIssueDto>> IssuesAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("issues", out var issues)
            ? issues.Deserialize<List<PublishIssueDto>>(JsonSerializerOptions.Web)!
            : [];
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseLifecycleApiTests.cs`:
```csharp
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseLifecycleApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private static string DayMonth(DateOnly date) => date.ToString("dd/MM", CultureInfo.InvariantCulture);

    // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-034 @ADR-f06a-phat-hanh-vong-doi-011: bắt đầu hôm nay, chưa có phase chạy →
    // 200 Đang chạy kèm version mới; lịch sử đúng một dòng "Nháp → Đang chạy" của coach, giờ VN
    [Fact]
    public async Task BR012_Publishing_a_draft_starting_today_runs_it_with_one_history_row()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today);

        var published = await PhaseLifecycleRequests.PublishOkAsync(admin, draft);

        Assert.Equal(("Running", Today, (DateOnly?)null), (published.Status, published.StartDate, published.EndedOn));
        Assert.NotEqual(draft.Version, published.Version);
        Assert.Equal("Running", Assert.Single(await PhaseRequests.ListAsync(admin, student.Id)).Status);
        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, draft.Id));
        Assert.Equal((PhaseAudit.Published, "Draft", "Running", (DateOnly?)Today, false),
            (row.Action, row.From, row.To, row.StartDate, row.BySystem));
        Assert.False(string.IsNullOrEmpty(row.ActorName));
        Assert.NotEqual(PhaseAudit.SystemActorName, row.ActorName);
        Assert.Equal(TimeSpan.FromHours(7), row.OccurredAt.Offset);
    }

    // @BR-f06a-phat-hanh-vong-doi-014: bắt đầu sau hôm nay → Đã lên lịch giữ ngày; @ADR-f06a-phat-hanh-vong-doi-011 (ADR-013):
    // startToday = true → bắt đầu hôm nay, Đang chạy
    [Fact]
    public async Task BR014_Future_start_is_scheduled_and_start_today_runs_from_today()
    {
        var admin = await factory.AdminClientAsync();
        var first = await StudentRequests.CreateAsync(admin);
        var second = await StudentRequests.CreateAsync(admin);
        var later = Today.AddDays(7);

        var scheduled = await PhaseLifecycleRequests.PublishOkAsync(admin,
            await PhaseLifecycleRequests.PublishableDraftAsync(admin, first.Id, later));
        var now = await PhaseLifecycleRequests.PublishOkAsync(admin,
            await PhaseLifecycleRequests.PublishableDraftAsync(admin, second.Id, later), startToday: true);

        Assert.Equal(("Scheduled", later), (scheduled.Status, scheduled.StartDate));
        Assert.Equal(("Running", Today), (now.Status, now.StartDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-003 @BR-f06a-phat-hanh-vong-doi-034 @ADR-f06a-phat-hanh-vong-doi-002: chưa có buổi → 400
    // phase.not_publishable + issues; phase vẫn Nháp, không có dòng AuditLogs
    [Fact]
    public async Task BR003_Blocked_publish_returns_issues_and_writes_no_history()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 1", Today.AddDays(5)));

        var response = await PhaseLifecycleRequests.PublishAsync(admin, draft);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.not_publishable");
        Assert.Equal("Phase chưa đủ điều kiện phát hành.", await PhaseRequests.TitleAsync(response));
        var issue = Assert.Single(await PhaseLifecycleRequests.IssuesAsync(response));
        Assert.Equal(("no_sessions", "Phase chưa có buổi tập nào được xếp vào lịch tuần."), (issue.Code, issue.Text));
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
        Assert.Equal(0, await PhaseLifecycleRequests.AuditRowsAsync(factory, draft.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-007: hai nháp cùng ngày — phát hành 3A rồi 3B → 409 phase.overlaps nêu 3A + khoảng ngày; 3B vẫn Nháp
    [Fact]
    public async Task BR007_Second_draft_over_the_same_dates_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var start = Today.AddDays(7);
        var phase3A = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, start, name: "Phase 3A");
        var phase3B = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, start, name: "Phase 3B");
        await PhaseLifecycleRequests.PublishOkAsync(admin, phase3A);

        var response = await PhaseLifecycleRequests.PublishAsync(admin, phase3B);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal($"Trùng ngày với phase Phase 3A ({DayMonth(phase3A.StartDate)}–{DayMonth(phase3A.EndDate)}).",
            await PhaseRequests.TitleAsync(response));
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, phase3B.Id)).Status);
        Assert.Equal(0, await PhaseLifecycleRequests.AuditRowsAsync(factory, phase3B.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-001: phát hành lần hai (version mới) → 409 phase.publish_not_draft, lịch sử vẫn một dòng
    [Fact]
    public async Task BR001_Publishing_twice_is_a_conflict()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var published = await PhaseLifecycleRequests.PublishOkAsync(admin,
            await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7)));

        var response = await PhaseLifecycleRequests.PublishAsync(admin, published);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.publish_not_draft");
        Assert.Equal("Chỉ phát hành được phase Nháp.", await PhaseRequests.TitleAsync(response));
        Assert.Equal(1, await PhaseLifecycleRequests.AuditRowsAsync(factory, published.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): phase đã qua toàn bộ ngày dự kiến (T-7…T-1) vẫn phát hành được → Đang chạy;
    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): còn phase đó Đang chạy, nháp bắt đầu hôm nay → publish-check có dòng block running_exists,
    // POST …/publish → 409 phase.running_exists nêu tên phase đang chạy; nháp vẫn Nháp, không có dòng lịch sử
    [Fact]
    public async Task BR013_Publishing_from_today_while_a_phase_runs_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var past = await PhaseLifecycleRequests.PublishOkAsync(admin,
            await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(-7), name: "Phase 2"));
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today, name: "Phase 3");

        var check = await PhaseLifecycleRequests.CheckAsync(admin, draft.Id);
        var response = await PhaseLifecycleRequests.PublishAsync(admin, draft);

        const string title = "Phase Phase 2 đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.";
        Assert.Equal(("Running", Today.AddDays(-7)), (past.Status, past.StartDate));
        Assert.Equal((false, true, "Phase 2"), (check.CanPublish, check.ProgramHasRunning, check.RunningPhaseName));
        Assert.Contains(check.Items, i => (i.Level, i.Code, i.Text) == ("block", "running_exists", title));
        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.running_exists");
        Assert.Equal(title, await PhaseRequests.TitleAsync(response));
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
        Assert.Equal(0, await PhaseLifecycleRequests.AuditRowsAsync(factory, draft.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-002: học viên đã kết thúc coaching → 409 phase.student_ended, phase vẫn Nháp
    [Fact]
    public async Task BR002_Phase_of_an_ended_student_is_not_published()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7));
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, "Ended");

        var response = await PhaseLifecycleRequests.PublishAsync(admin, draft);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-011: thiếu version → 400 phase.version_required; version cũ → 409 phase.version_conflict
    [Fact]
    public async Task ADR011_Publish_requires_the_current_version()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7));

        await PhaseRequests.AssertProblemAsync(
            await admin.PostAsJsonAsync(PhaseLifecycleRequests.PublishUrl(draft.Id), new { startToday = (bool?)null }),
            HttpStatusCode.BadRequest, "phase.version_required");

        await PhaseRequests.SaveOkAsync(admin, draft, c => c with { Goal = "Tăng cơ" });
        await PhaseRequests.AssertProblemAsync(await PhaseLifecycleRequests.PublishAsync(admin, draft),
            HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-002 @ADR-f06a-phat-hanh-vong-doi-011: publish-check — phase chưa có buổi: canPublish = false, dòng block
    // no_sessions; phase đủ điều kiện: không dòng block, xem trước = ngày đầu tiên học viên thấy (max(bắt đầu, hôm nay)) + buổi hôm đó
    [Fact]
    public async Task ADR002_Publish_check_lists_blockers_and_previews_the_first_day()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var empty = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase trống", Today.AddDays(30)));
        var ready = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today, name: "Phase hôm nay");
        var future = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(3), name: "Phase sau");

        var blocked = await PhaseLifecycleRequests.CheckAsync(admin, empty.Id);
        var now = await PhaseLifecycleRequests.CheckAsync(admin, ready.Id);
        var later = await PhaseLifecycleRequests.CheckAsync(admin, future.Id);

        Assert.False(blocked.CanPublish);
        Assert.Contains(blocked.Items, i => (i.Level, i.Code) == ("block", "no_sessions"));
        Assert.Equal((empty.Id, "Phase trống", "Draft", empty.Version, Today), (blocked.PhaseId, blocked.PhaseName, blocked.Status, blocked.Version, blocked.Today));

        Assert.True(now.CanPublish);
        Assert.DoesNotContain(now.Items, i => i.Level == "block");
        Assert.Equal((Today, "Full body", 1), (now.Preview.Date, now.Preview.Session!.Name, now.Preview.Session.ExerciseCount));
        Assert.False(now.ProgramHasRunning);

        Assert.Equal((Today.AddDays(3), "Full body"), (later.Preview.Date, later.Preview.Session!.Name));
    }

    // NFR-f06a-phat-hanh-vong-doi-005: học viên gọi publish-check / publish / history → 403; phase không đổi
    [Fact]
    public async Task NFR005_Student_cannot_check_publish_or_read_history()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7));
        var client = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(PhaseLifecycleRequests.PublishCheckUrl(draft.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PhaseLifecycleRequests.PublishAsync(client, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(PhaseLifecycleRequests.HistoryUrl(draft.Id))).StatusCode);
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
    }

    // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác → 404 phase.not_found ở cả ba endpoint; phase không đổi
    [Fact]
    public async Task NFR005_Phase_of_another_coach_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7));
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory);

        await PhaseRequests.AssertProblemAsync(await other.GetAsync(PhaseLifecycleRequests.PublishCheckUrl(draft.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await PhaseLifecycleRequests.PublishAsync(other, draft),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await other.GetAsync(PhaseLifecycleRequests.HistoryUrl(draft.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, draft.Id)).Status);
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseLifecycleConcurrencyTests.cs`:
```csharp
using System.Net;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseLifecycleConcurrencyTests(ApiFactory factory)
{
    // NFR-f06a-phat-hanh-vong-doi-002 @ADR-f06a-phat-hanh-vong-doi-003: N nháp cùng bắt đầu hôm nay (chồng ngày nhau) của MỘT chương trình
    // phát hành song song → đúng một 200 (Đang chạy), còn lại 409; chương trình không có hai phase Đang chạy và không có phase đã phát hành
    // chồng ngày
    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public async Task NFR002_Parallel_publishes_leave_exactly_one_running_phase(int count)
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var today = PhaseLifecycleRequests.Today(factory);
        var drafts = new List<PhaseDetailDto>();
        for (var i = 1; i <= count; i++)
            drafts.Add(await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, today, name: $"Phase {i}"));

        var responses = await Task.WhenAll(drafts.Select(d => PhaseLifecycleRequests.PublishAsync(admin, d)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        var list = await PhaseRequests.ListAsync(admin, student.Id);
        Assert.Single(list, p => p.Status == "Running");
        Assert.Equal(count - 1, list.Count(p => p.Status == "Draft"));
    }

    // NFR-f06a-phat-hanh-vong-doi-002 @ADR-f06a-phat-hanh-vong-doi-012: ghi tay phase Running thứ hai của cùng chương trình → SQL 2601 trên
    // UX_Phases_ProgramId_Running (lưới an toàn kể cả đường ghi quên khoá)
    [Fact]
    public async Task NFR002_Unique_index_rejects_a_second_running_phase()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var first = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 1"));
        var second = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 2"));
        await PhaseRequests.SetStatusAsync(factory, first.Id, "Running");

        var error = await Assert.ThrowsAsync<SqlException>(() => PhaseRequests.SetStatusAsync(factory, second.Id, "Running"));

        Assert.Contains(error.Number, new[] { 2601, 2627 });
        Assert.Contains("UX_Phases_ProgramId_Running", error.Message);
    }

    // @ADR-f06a-phat-hanh-vong-doi-003: khoá chương trình chỉ có nghĩa trong transaction — gọi ngoài transaction → InvalidOperationException
    [Fact]
    public async Task ADR003_Locking_a_program_requires_a_transaction()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var phases = scope.ServiceProvider.GetRequiredService<IPhaseRepository>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => phases.LockProgramAsync(Guid.NewGuid()));
    }
}
```

Run: `dotnet build backend/Coaching.slnx`
Expected: FAIL — `CS0535: 'AuditLog' does not implement interface member 'IAuditLog.RecordSystem(...)'` và `CS0535: 'PhaseRepository' does not implement interface member 'IPhaseRepository.LockProgramAsync(...)'` / `ListInProgramForUpdateAsync(...)`.

- [x] **Step 10: Infrastructure + Api — `RecordSystem`, khoá chương trình, map `EndedOn`, đọc lịch sử, 3 endpoint (xanh)**

`backend/src/Coaching.Infrastructure/Audit/AuditLog.cs` — thêm method vào class, sau `Record`:
```csharp

    // @ADR-f06a-phat-hanh-vong-doi-007: actor null = "Hệ thống" (job nền / tự chuyển khi đọc); chỉ method này ghi actor null
    public void RecordSystem(string action, string entityType, string entityId, string? details = null)
    {
        db.AuditLogs.Add(new AuditLogEntry
        {
            OccurredAt = clock.UtcNow,
            ActorUserId = null,
            ActorEmail = null,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details,
        });
    }
```

`backend/src/Coaching.Infrastructure/Audit/PhaseHistoryReader.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Audit;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: lịch sử phase = AuditLogs theo index (EntityType, EntityId), left join Coaches
/// theo UserId để lấy tên hiển thị; actor null → "Hệ thống". Thời điểm trả theo giờ VN. Không trả email. Lý do kết thúc đọc từ Details.reason.
/// </summary>
internal sealed class PhaseHistoryReader(AppDbContext db, IClock clock) : IPhaseHistoryReader
{
    public async Task<IReadOnlyList<PhaseHistoryItemDto>> ListAsync(Guid phaseId, CancellationToken ct = default)
    {
        var entityId = phaseId.ToString();
        var rows = await (
                from entry in db.AuditLogs.AsNoTracking()
                where entry.EntityType == PhaseAudit.EntityType && entry.EntityId == entityId
                join coach in db.Coaches.AsNoTracking() on entry.ActorUserId equals (Guid?)coach.UserId into coaches
                from coach in coaches.DefaultIfEmpty()
                orderby entry.OccurredAt, entry.Id
                select new
                {
                    entry.OccurredAt,
                    entry.ActorUserId,
                    entry.Action,
                    entry.Details,
                    CoachName = coach == null ? null : coach.DisplayName,
                })
            .ToListAsync(ct);

        return rows.Select(row =>
        {
            var details = PhaseAudit.ParseDetails(row.Details);
            var bySystem = row.ActorUserId is null;
            return new PhaseHistoryItemDto(clock.ToVietnamTime(row.OccurredAt), row.Action, details?.From, details?.To,
                details?.StartDate, details?.EndedOn, bySystem,
                bySystem ? PhaseAudit.SystemActorName : row.CoachName ?? string.Empty,
                details?.Reason); // @BR-f06a-phat-hanh-vong-doi-023: lý do kết thúc (chỉ phase.ended)
        }).ToList();
    }
}
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — thêm sau method `ListPublishedInProgramAsync`:
```csharp

    // @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: khoá dòng Programs tới hết transaction — thao tác vòng đời thứ hai
    // của cùng chương trình chờ ở đây rồi mới đọc các phase khác
    public async Task LockProgramAsync(Guid programId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException(
                "LockProgramAsync phải chạy trong transaction (IUnitOfWork.ExecuteInTransactionAsync).");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT [Id] FROM [Programs] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {programId}", ct);
    }

    // @ADR-f06a-phat-hanh-vong-doi-003: chỉ dòng Phases (không Include con), tracked để đổi trạng thái; phase đang track (vd. phase vừa
    // GetForUpdateAsync) giữ nguyên instance (identity resolution)
    public async Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default) =>
        await db.Phases
            .Where(p => p.ProgramId == programId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .ToListAsync(ct);
```

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs` — thêm ngay SAU dòng `builder.Ignore(p => p.EndDate);`:
```csharp
        // @ADR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-020: ngày kết thúc thực tế (date NULL, Liquibase v0.9.0-0001 — CHECK
        // CK_Phases_EndedOn và index do Liquibase quản, không khai ở đây)
        builder.Property(p => p.EndedOn);
```

`backend/src/Coaching.Infrastructure/DependencyInjection.cs` — thêm `using Coaching.Application.Plans;` (sau `using Coaching.Application.Auth;`) và thêm ngay SAU dòng `        services.AddScoped<IAuditLog, AuditLog>();`:
```csharp
        services.AddScoped<IPhaseHistoryReader, PhaseHistoryReader>(); // @ADR-f06a-phat-hanh-vong-doi-007
```

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — thêm ngay TRƯỚC dòng `    // @BR-f05a-phase-buoi-tap-030` (đứng trên `[HttpDelete("{id:guid}")]`):
```csharp
    // @ADR-f06a-phat-hanh-vong-doi-011 @ADR-f06a-phat-hanh-vong-doi-002: kiểm tra trước khi phát hành (chỉ đọc) — AdminOnly,
    // NFR-f06a-phat-hanh-vong-doi-005
    [HttpGet("{id:guid}/publish-check")]
    [ProducesResponseType<PublishCheckDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> PublishCheck(Guid id, [FromServices] GetPublishCheckHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @ADR-f06a-phat-hanh-vong-doi-011 @BR-f06a-phat-hanh-vong-doi-001 @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-013
    // @BR-f06a-phat-hanh-vong-doi-014: phát hành → 200 PhaseDetailDto (version mới); còn phase chạy mà bắt đầu ≤ hôm nay → 409 running_exists
    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Publish(Guid id, [FromBody] PublishPhaseCommand command, [FromServices] PublishPhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

    // @ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: lịch sử đổi trạng thái của phase (cũ → mới)
    [HttpGet("{id:guid}/history")]
    [ProducesResponseType<IReadOnlyList<PhaseHistoryItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> History(Guid id, [FromServices] GetPhaseHistoryHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

```

Run: `dotnet build backend/Coaching.slnx` rồi `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseLifecycle|FullyQualifiedName~PhaseSchemaTests|FullyQualifiedName~PhaseCrudTests|FullyQualifiedName~PhaseSaveTests|FullyQualifiedName~PhaseDeleteTests|FullyQualifiedName~PhaseOverlapApiTests|FullyQualifiedName~PhaseCloneApiTests|FullyQualifiedName~PhaseSearchApiTests"`
Expected: build 0 error 0 warning; PASS — `PhaseLifecycleApiTests` 11 Passed, `PhaseLifecycleConcurrencyTests` 4 kết quả Passed (Theory 2 + 2 Fact), `PhaseSchemaTests` (kể cả 2 test v0.9.0) và các test phase F05 cũ vẫn Passed (`PhaseCrudTests` so `PhaseListItemDto` 6 tham số vẫn bằng vì `EndedOn` mặc định null).

- [x] **Step 11: Acceptance support — `PhaseStateSeeder`, `PhaseLifecycleApi`; "hôm nay là …" = 00:00 giờ VN**

`backend/tests/Coaching.Acceptance/Steps/StudentRegistrationSteps.cs` — thay
```csharp
    // @BR-f02-ho-so-hoc-vien-010 (dùng lại ở BR-014): "hôm nay" = 09:00 giờ VN của ngày đó
    [Given(@"^hôm nay là ""([^""]*)"" theo giờ Việt Nam$")]
    public Task TodayIs(string date) => api.MoveClockToAsync(StepText.VietnamTime(date, 9, 0));
```
bằng
```csharp
    // @BR-f02-ho-so-hoc-vien-010 (dùng lại ở BR-014 và Background F06a): "hôm nay" = 00:00 giờ VN của ngày đó. F02 chỉ so NGÀY; F06a cần
    // đầu ngày để các step "thời điểm hiện tại là "dd/MM/yyyy HH:mm" theo giờ Việt Nam" sau đó luôn tua tiến (NFR-f06a-phat-hanh-vong-doi-004)
    [Given(@"^hôm nay là ""([^""]*)"" theo giờ Việt Nam$")]
    public Task TodayIs(string date) => api.MoveClockToAsync(StepText.VietnamTime(date, 0, 0));
```

`backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs`:
```csharp
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F06a: dựng trạng thái phase mà API không đi được ở "hôm nay" của scenario (phase Đang chạy đã quá ngày dự kiến, phase Đã lên lịch quá
/// hẹn khi còn phase chạy, phase đã kết thúc ngày …) bằng cách ghi thẳng dòng Phases qua AppDbContext của host. KHÔNG ghi AuditLogs (scenario
/// lịch sử chỉ thấy dòng do When tạo), KHÔNG gọi API (không kích hoạt "tự chuyển khi đọc" của Task 3). Tôn trọng CK_Phases_EndedOn
/// và UX_Phases_ProgramId_Running (mỗi chương trình tối đa một phase Running).
/// </summary>
public sealed class PhaseStateSeeder(AcceptanceContext ctx)
{
    public async Task SetStartAsync(Guid phaseId, DateOnly start)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.StartDate, start));
        Assert.Equal(1, rows);
    }

    public Task ScheduledAsync(Guid phaseId, DateOnly start) => SetAsync(phaseId, PhaseStatus.Scheduled, start, null);

    public Task RunningAsync(Guid phaseId, DateOnly start) => SetAsync(phaseId, PhaseStatus.Running, start, null);

    public Task EndedAsync(Guid phaseId, DateOnly start, DateOnly endedOn) => SetAsync(phaseId, PhaseStatus.Ended, start, endedOn);

    /// <summary>Số phase Đang chạy của học viên, đọc thẳng DB (không qua API → không kích hoạt khi đọc).</summary>
    public async Task<int> RunningCountAsync(Guid studentId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Phases.CountAsync(p => p.StudentId == studentId && p.Status == PhaseStatus.Running);
    }

    private async Task SetAsync(Guid phaseId, PhaseStatus status, DateOnly start, DateOnly? endedOn)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Status, status)
            .SetProperty(p => p.StartDate, start)
            .SetProperty(p => p.EndedOn, endedOn));
        Assert.Equal(1, rows);
    }
}
```

`backend/tests/Coaching.Acceptance/Support/PhaseLifecycleApi.cs`:
```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F06a: dựng phase cho scenario vòng đời và gọi các lệnh vòng đời (POST …/publish, …/end, …/unschedule) bằng phiên coach. Lệnh Try… ghi
/// ctx.LastResponse; đọc (StateAsync, HistoryAsync, ReadAllAsync) KHÔNG ghi. Phase nháp luôn được tạo + soạn ở <see cref="SafeStart"/> rồi
/// đặt ngày thật bằng DB — F05a chặn tạo/lưu nháp chồng ngày phase đã phát hành, mà Given của F06a cần (BR-f06a-phat-hanh-vong-doi-007).
/// </summary>
public sealed class PhaseLifecycleApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PlanExerciseApi planExercises,
    MenuApi menus, PhaseStateSeeder seeder)
{
    public const int FullSessionsPerWeek = 5;

    public const string Goal = "Recomp · giảm mỡ, tăng cơ";

    public static readonly DateOnly SafeStart = new(2030, 1, 7);

    public static readonly DateOnly DraftStart = new(2026, 12, 8);

    /// <summary>"đủ buổi và bài": 5 buổi/tuần, mỗi buổi một bài thư viện có video (PlanExerciseApi.EnsureExerciseAsync).</summary>
    public static readonly IReadOnlyList<(string Session, int Weekday, string Exercise)> FullSessions =
    [
        ("Push", 0, "Bench press"),
        ("Pull", 1, "Lat pulldown"),
        ("Upper", 3, "Overhead press"),
        ("Legs", 4, "Back squat"),
        ("Lower", 5, "Romanian deadlift"),
    ];

    private readonly List<HttpStatusCode> _concurrent = [];

    /// <summary>Tên phase → tên học viên sở hữu.</summary>
    public Dictionary<string, string> Owners { get; } = new();

    public PublishCheckDto? LastCheck { get; private set; }

    public string? StudentToken { get; private set; }

    public IReadOnlyList<HttpStatusCode> ConcurrentStatuses => _concurrent;

    /// <summary>NFR-f06a-phat-hanh-vong-doi-004: ngày giờ VN của đồng hồ scenario.</summary>
    public DateOnly Today => StepText.VietnamDate(ctx.Clock.GetUtcNow());

    /// <summary>
    /// Học viên (tạo nếu chưa có) + phase nháp <paramref name="phase"/> bắt đầu <paramref name="start"/>; <paramref name="full"/> = đủ buổi và
    /// bài (<see cref="FullSessions"/>) + một bữa "Bữa sáng" (Ức gà 150 g). Đặt PhaseApi.CurrentStudent / CurrentPhase.
    /// </summary>
    public async Task<PhaseDetailDto> CreateDraftAsync(string student, string phase, DateOnly start, int weeks, bool full = true,
        int sessionsPerWeek = FullSessionsPerWeek)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student, new CreatePhaseCommand(phase, SafeStart, weeks, sessionsPerWeek, Goal, null));
        Owners[phase] = student;
        if (full)
            await SaveFullContentAsync(phase);
        await seeder.SetStartAsync(phases.IdOf(phase), start);
        return await phases.GetAsync(phase);
    }

    public async Task SaveFullContentAsync(string phase)
    {
        var sessions = new List<SessionDraft>();
        foreach (var (session, weekday, exercise) in FullSessions)
            sessions.Add(PhaseSessionApi.NewSession(session, weekday,
                exercises: [PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(exercise))]));
        var meal = MenuApi.NewMeal("Bữa sáng", "07:00", "08:00", MenuApi.NewItem(await menus.EnsureFoodAsync("Ức gà", "gram"), 150m));
        var response = await phases.TrySaveAsync(phase, c => c with { Sessions = sessions, Meals = [meal] });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    /// <summary>PUT phase với danh sách buổi mới (giữ thông tin khác), Assert 200.</summary>
    public async Task SaveSessionsAsync(string phase, IReadOnlyList<SessionDraft> sessions)
    {
        var response = await phases.TrySaveAsync(phase, c => c with { Sessions = sessions });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // Seed…: tạo nháp đủ buổi rồi đặt trạng thái bằng DB; KHÔNG đọc lại qua API (tránh kích hoạt khi đọc trong Given)
    public async Task<Guid> SeedScheduledAsync(string student, string phase, DateOnly start, int weeks = 4)
    {
        var draft = await CreateDraftAsync(student, phase, start, weeks);
        await seeder.ScheduledAsync(draft.Id, start);
        return draft.Id;
    }

    public async Task<Guid> SeedRunningAsync(string student, string phase, DateOnly start, int weeks = 4)
    {
        var draft = await CreateDraftAsync(student, phase, start, weeks);
        await seeder.RunningAsync(draft.Id, start);
        return draft.Id;
    }

    /// <summary>Phase đã kết thúc ngày <paramref name="endedOn"/>; ngày bắt đầu lùi sao cho kết thúc dự kiến = <paramref name="endedOn"/>.</summary>
    public async Task<Guid> SeedEndedAsync(string student, string phase, DateOnly endedOn, int weeks = 4)
    {
        var start = endedOn.AddDays(-(7 * weeks - 1));
        var draft = await CreateDraftAsync(student, phase, start, weeks);
        await seeder.EndedAsync(draft.Id, start, endedOn);
        return draft.Id;
    }

    /// <summary>POST …/phases/{id}/{action} với version mới nhất (đọc bằng phiên coach) + <paramref name="extra"/>. Ghi ctx.LastResponse.</summary>
    public async Task<HttpResponseMessage> PostAsync(string phase, string action, Dictionary<string, object?>? extra = null,
        string? accessToken = null)
    {
        var current = await phases.GetAsync(phase);
        var body = new Dictionary<string, object?> { ["version"] = current.Version };
        foreach (var (key, value) in extra ?? new Dictionary<string, object?>())
            body[key] = value;
        return await ctx.SendJsonAsync(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/{action}", body,
            accessToken ?? students.AdminToken);
    }

    public Task<HttpResponseMessage> TryPublishAsync(string phase, bool? startToday = null, string? accessToken = null) =>
        PostAsync(phase, "publish", new Dictionary<string, object?> { ["startToday"] = startToday }, accessToken);

    public async Task<PhaseDetailDto> PublishOkAsync(string phase)
    {
        var response = await TryPublishAsync(phase);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>
    /// POST …/end { version, nextStart, reason } — endpoint do Task 4 thêm; nextStart null = không chọn; reason null = không ghi lý do
    /// (BR-f06a-phat-hanh-vong-doi-023).
    /// </summary>
    public Task<HttpResponseMessage> TryEndAsync(string phase, string? nextStart, string? reason = null) =>
        PostAsync(phase, "end", new Dictionary<string, object?> { ["nextStart"] = nextStart, ["reason"] = reason });

    /// <summary>POST …/unschedule { version } — endpoint do Task 5 thêm.</summary>
    public Task<HttpResponseMessage> TryUnscheduleAsync(string phase) => PostAsync(phase, "unschedule");

    /// <summary>NFR-f06a-phat-hanh-vong-doi-002: phát hành song song (version đọc trước), trả mã HTTP theo thứ tự tên.</summary>
    public async Task<IReadOnlyList<HttpStatusCode>> PublishConcurrentlyAsync(params string[] phaseNames)
    {
        var targets = new List<PhaseDetailDto>();
        foreach (var name in phaseNames)
            targets.Add(await phases.GetAsync(name));

        var statuses = await Task.WhenAll(targets.Select(async target =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{PhaseApi.Url}/{target.Id}/publish")
            {
                Content = JsonContent.Create(new { version = target.Version }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
            using var response = await ctx.Client().SendAsync(request);
            return response.StatusCode;
        }));
        _concurrent.Clear();
        _concurrent.AddRange(statuses);
        return statuses;
    }

    /// <summary>GET …/publish-check (When) — ghi ctx.LastResponse và <see cref="LastCheck"/>.</summary>
    public async Task<PublishCheckDto> CheckAsync(string phase)
    {
        var response = await ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/publish-check", students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LastCheck = (await response.Content.ReadFromJsonAsync<PublishCheckDto>())!;
        return LastCheck;
    }

    public async Task<IReadOnlyList<PhaseHistoryItemDto>> HistoryAsync(string phase)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{PhaseApi.Url}/{phases.IdOf(phase)}/history");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<PhaseHistoryItemDto>>())!;
    }

    /// <summary>Trạng thái phase như coach thấy khi mở phase (GET chi tiết — đường activation-on-read của Task 3).</summary>
    public Task<PhaseDetailDto> StateAsync(string phase) => phases.GetAsync(phase);

    /// <summary>@ADR-f06a-phat-hanh-vong-doi-005: coach mở màn Giáo án của mọi học viên scenario (GET danh sách — tự chuyển khi đọc, Task 3).</summary>
    public async Task ReadAllAsync()
    {
        foreach (var student in students.Ids.Keys.ToList())
            await phases.ListAsync(student);
    }

    /// <summary>NFR-f06a-phat-hanh-vong-doi-005: đăng nhập web học viên bằng một học viên mới (có mật khẩu riêng).</summary>
    public async Task LoginStudentAsync()
    {
        var (email, password) = await ctx.CreateStudentAsync();
        StudentToken = (await ctx.LoginOkAsync(email, password, "client")).AccessToken;
    }

    /// <summary>Extension "issues" của ProblemDetails phase.not_publishable (rỗng nếu không có).</summary>
    public static async Task<IReadOnlyList<PublishIssueDto>> IssuesAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("issues", out var issues)
            ? issues.Deserialize<List<PublishIssueDto>>(JsonSerializerOptions.Web)!
            : [];
    }

    /// <summary>ProblemDetails.title (câu chữ lỗi).</summary>
    public static async Task<string?> TitleAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }
}
```

Run: `dotnet build backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj`
Expected: build 0 error 0 warning.

- [x] **Step 12: Acceptance step bindings của Task 1 + chạy scenario (xanh)**

`backend/tests/Coaching.Acceptance/Steps/PhaseLifecycleSteps.cs`:
```csharp
using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F06a (Task 1 sở hữu): tiền đề trạng thái phase dùng chung (dựng bằng PhaseStateSeeder), kiểm trạng thái, thời điểm hiện tại, phân quyền,
/// phát hành đồng thời. Task 2–5 KHÔNG bind lại các câu ở đây.
/// </summary>
[Binding]
public sealed class PhaseLifecycleSteps(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, PhaseApi phases, StudentApi students,
    PhaseStateSeeder seeder)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private async Task AssertStatusAsync(string phase, string status) =>
        Assert.Equal(status, (await lifecycle.StateAsync(phase)).Status);

    // ---------- Given: trạng thái dựng sẵn ----------

    // @BR-f06a-phat-hanh-vong-doi-001 (tiền đề dùng chung — BR-001, 016, 019, 024…030, 034, 035): phase Đã lên lịch 4 tuần
    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + "$")]
    public Task HasScheduled(string student, string phase, string start) =>
        lifecycle.SeedScheduledAsync(student, phase, Date(start));

    [Given("^học viên đó có phase " + Q + " đã lên lịch bắt đầu " + Q + "$")]
    public Task ThatStudentHasScheduled(string phase, string start) =>
        lifecycle.SeedScheduledAsync(phases.Student, phase, Date(start));

    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + @", (\d+) tuần$")]
    public Task HasScheduledWeeks(string student, string phase, string start, int weeks) =>
        lifecycle.SeedScheduledAsync(student, phase, Date(start), weeks);

    [Given("^học viên đó có phase " + Q + " đã lên lịch bắt đầu " + Q + @", (\d+) tuần$")]
    public Task ThatStudentHasScheduledWeeks(string phase, string start, int weeks) =>
        lifecycle.SeedScheduledAsync(phases.Student, phase, Date(start), weeks);

    // tiền đề BR-015/018/034/NFR-001: chương trình chưa có phase chạy (đọc DB — không qua API)
    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + " và không có phase nào đang chạy$")]
    public async Task HasScheduledAlone(string student, string phase, string start)
    {
        await lifecycle.SeedScheduledAsync(student, phase, Date(start));
        Assert.Equal(0, await seeder.RunningCountAsync(students.Ids[student]));
    }

    // tiền đề BR-007/013/016/019…028/032: phase Đang chạy (kể cả đã quá ngày dự kiến) — dựng bằng DB cho tất định, không phụ thuộc
    // khoá/chồng ngày/BR-013
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần$")]
    public Task HasRunning(string student, string phase, string start, int weeks) =>
        lifecycle.SeedRunningAsync(student, phase, Date(start), weeks);

    // tiền đề BR-019/022/029/033
    [Given("^học viên " + Q + " có phase " + Q + " đã kết thúc ngày " + Q + "$")]
    public Task HasEnded(string student, string phase, string endedOn) =>
        lifecycle.SeedEndedAsync(student, phase, Date(endedOn));

    // tiền đề BR-019 (Scenario Outline "ở dạng nháp")
    [Given("^học viên " + Q + " có phase " + Q + " ở dạng nháp$")]
    public Task HasDraftPhase(string student, string phase) =>
        lifecycle.CreateDraftAsync(student, phase, PhaseLifecycleApi.DraftStart, 4);

    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): tiền đề "coach đã kết thúc phase …" — đặt Kết thúc từ hôm nay (giữ ngày bắt đầu) bằng
    // PhaseStateSeeder; không gọi POST …/end của Task 4, không ghi lịch sử
    [Given("^coach đã kết thúc phase " + Q + "$")]
    public async Task AlreadyEnded(string phase)
    {
        var current = await lifecycle.StateAsync(phase);
        Assert.Equal("Running", current.Status);
        await seeder.EndedAsync(current.Id, current.StartDate, lifecycle.Today);
    }

    // tiền đề BR-006/012/014/NFR-002
    [Given("^học viên " + Q + " chưa có phase nào đang chạy$")]
    public async Task NoRunningYet(string student)
    {
        await students.EnsureAsync(student);
        phases.CurrentStudent = student;
        Assert.Equal(0, await seeder.RunningCountAsync(students.Ids[student]));
    }

    // tiền đề BR-017
    [Given("^học viên đó không có phase nào đang chạy$")]
    public async Task ThatStudentNoRunning() =>
        Assert.Equal(0, await seeder.RunningCountAsync(students.Ids[phases.Student]));

    // ---------- thời điểm hiện tại ----------

    // @ADR-f06a-phat-hanh-vong-doi-005 NFR-f06a-phat-hanh-vong-doi-004: tua đồng hồ tới giờ VN rồi coach mở màn Giáo án của mọi học viên
    // scenario — đường "tính lại khi đọc" (Task 3); trước Task 3 chỉ là GET
    [Given("^thời điểm hiện tại là " + Q + " theo giờ Việt Nam$")]
    [When("^thời điểm hiện tại là " + Q + " theo giờ Việt Nam$")]
    public async Task NowIs(string dateTime)
    {
        var parts = dateTime.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        await students.MoveClockToAsync(StepText.VietnamTime(parts[0], time.Hour, time.Minute));
        await lifecycle.ReadAllAsync();
    }

    // ---------- Then: trạng thái ----------

    // @BR-f06a-phat-hanh-vong-doi-001 @BR-f06a-phat-hanh-vong-doi-003: phát hành thành công → Đã lên lịch hoặc Đang chạy
    [Then("^phase " + Q + " được phát hành$")]
    public async Task Published(string phase)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        Assert.Contains((await lifecycle.StateAsync(phase)).Status, new[] { "Scheduled", "Running" });
    }

    // @BR-f06a-phat-hanh-vong-doi-002 @BR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-014
    [Then("^phase " + Q + " đã lên lịch bắt đầu " + Q + "$")]
    [Then("^phase " + Q + " vẫn đã lên lịch bắt đầu " + Q + "$")]
    public async Task ScheduledFrom(string phase, string start)
    {
        var state = await lifecycle.StateAsync(phase);
        Assert.Equal(("Scheduled", Date(start)), (state.Status, state.StartDate));
    }

    [Then("^phase " + Q + " vẫn đã lên lịch$")]
    public Task StillScheduled(string phase) => AssertStatusAsync(phase, "Scheduled");

    // @BR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-013 (+ BR-015…018, 021, 024, 028 của task sau)
    [Then("^phase " + Q + " đang chạy$")]
    [Then("^phase " + Q + " vẫn đang chạy$")]
    public Task Running(string phase) => AssertStatusAsync(phase, "Running");

    [Then("^phase " + Q + " vẫn là nháp$")]
    public Task StillDraft(string phase) => AssertStatusAsync(phase, "Draft");

    [Then("^phase " + Q + " vẫn đã kết thúc$")]
    public Task StillEnded(string phase) => AssertStatusAsync(phase, "Ended");

    // @BR-f06a-phat-hanh-vong-doi-012: Đang chạy và hôm nay (giờ VN) thuộc tuần n
    [Then("^phase " + Q + @" đang chạy, hôm nay thuộc tuần (\d+)$")]
    public Task RunningInWeek(string phase, int week) => AssertRunningWeekAsync(phase, week);

    [Then("^phase " + Q + @" đang chạy, hôm nay thuộc tuần (\d+) từ " + Q + " đến " + Q + "$")]
    public async Task RunningInWeekRange(string phase, int week, string from, string to)
    {
        var range = await AssertRunningWeekAsync(phase, week);
        Assert.Equal((Date(from), Date(to)), (range.Start, range.End));
    }

    private async Task<WeekRangeDto> AssertRunningWeekAsync(string phase, int number)
    {
        var state = await lifecycle.StateAsync(phase);
        Assert.Equal("Running", state.Status);
        var today = lifecycle.Today;
        var week = Assert.Single(state.WeekRanges, w => w.Start <= today && today <= w.End);
        Assert.Equal(number, week.Number);
        return week;
    }

    // ---------- NFR-f06a-phat-hanh-vong-doi-005: học viên không gọi được thao tác của coach ----------

    [Given("^học viên " + Q + " đã đăng nhập$")]
    public async Task StudentLoggedIn(string student)
    {
        await students.EnsureAsync(student);
        await lifecycle.LoginStudentAsync();
    }

    [When("^học viên đó gọi thao tác phát hành phase " + Q + "$")]
    public Task StudentPublishes(string phase) => lifecycle.TryPublishAsync(phase, accessToken: lifecycle.StudentToken);

    [Then("^thao tác bị từ chối vì không có quyền$")]
    public void Forbidden() => Assert.Equal(HttpStatusCode.Forbidden, ctx.LastResponse!.StatusCode);

    // ---------- NFR-f06a-phat-hanh-vong-doi-002: phát hành đồng thời ----------

    [When("^coach phát hành đồng thời phase " + Q + " và phase " + Q + "$")]
    public Task PublishConcurrently(string first, string second) => lifecycle.PublishConcurrentlyAsync(first, second);

    [Then("^chương trình của học viên " + Q + " có tối đa một phase đang chạy$")]
    public async Task AtMostOneRunning(string student)
    {
        Assert.All(lifecycle.ConcurrentStatuses,
            status => Assert.Contains(status, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        Assert.True(await seeder.RunningCountAsync(students.Ids[student]) <= 1);
    }
}
```

`backend/tests/Coaching.Acceptance/Steps/PhasePublishSteps.cs`:
```csharp
using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06a (Task 1): dựng phase nháp, phát hành, lý do từ chối phát hành. Task 2 thêm cảnh báo ở PhaseReadinessSteps.</summary>
[Binding]
public sealed class PhasePublishSteps(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, PhaseApi phases, PlanExerciseApi planExercises)
{
    private const string Q = @"""([^""]*)""";
    private const string Day = "(Thứ Hai|Thứ Ba|Thứ Tư|Thứ Năm|Thứ Sáu|Thứ Bảy|Chủ nhật)";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static string DayMonth(string ddMMyyyy) => Date(ddMMyyyy).ToString("dd/MM", CultureInfo.InvariantCulture);

    // ---------- Given: phase nháp ----------

    // @BR-f06a-phat-hanh-vong-doi-001 (tiền đề dùng chung mọi Rule): nháp đủ buổi và bài (5 buổi × 1 bài + 1 bữa)
    [Given("^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần, đủ buổi và bài$")]
    public Task FullDraft(string student, string phase, string start, int weeks) =>
        lifecycle.CreateDraftAsync(student, phase, Date(start), weeks);

    [Given("^học viên đó có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần, đủ buổi và bài$")]
    public Task ThatStudentFullDraft(string phase, string start, int weeks) =>
        lifecycle.CreateDraftAsync(phases.Student, phase, Date(start), weeks);

    // @BR-f06a-phat-hanh-vong-doi-003: nháp chưa có buổi (buổi do step sau thêm)
    [Given("^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần$")]
    public Task EmptyDraft(string student, string phase, string start, int weeks) =>
        lifecycle.CreateDraftAsync(student, phase, Date(start), weeks, full: false);

    [Given("^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + " chưa có buổi nào$")]
    public Task DraftWithoutSessions(string student, string phase, string start) =>
        lifecycle.CreateDraftAsync(student, phase, Date(start), 4, full: false);

    // @BR-f06a-phat-hanh-vong-doi-003: phase chỉ có một buổi xếp vào một thứ, đủ N bài
    [Given("^phase đó chỉ có buổi " + Q + " xếp vào " + Day + @" với (\d+) bài$")]
    public async Task OnlySession(string session, string weekday, int count)
    {
        var rows = new List<SessionExerciseDraft>();
        for (var i = 1; i <= count; i++)
            rows.Add(PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync($"{session} {i}")));
        await lifecycle.SaveSessionsAsync(phases.Phase,
            [PhaseSessionApi.NewSession(session, PhaseSessionApi.Weekday(weekday), exercises: rows)]);
    }

    // @BR-f06a-phat-hanh-vong-doi-004: hai buổi đã xếp thứ bị bỏ hết bài
    [Given("^buổi " + Q + " xếp " + Day + " và buổi " + Q + " xếp " + Day + " của phase đó chưa có bài nào$")]
    public async Task SessionsWithoutExercises(string first, string firstDay, string second, string secondDay)
    {
        var opened = await phases.GetAsync(phases.Phase);
        Assert.Equal(PhaseSessionApi.Weekday(firstDay), opened.Sessions.Single(s => s.Name == first).Weekday);
        Assert.Equal(PhaseSessionApi.Weekday(secondDay), opened.Sessions.Single(s => s.Name == second).Weekday);
        var drafts = PlanExerciseApi.Drafts(opened, s => s.Name == first || s.Name == second
            ? Enumerable.Empty<SessionExerciseDraft>()
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep));
        await lifecycle.SaveSessionsAsync(phases.Phase, drafts);
    }

    // @BR-f06a-phat-hanh-vong-doi-005: thêm buổi có bài nhưng chưa xếp thứ
    [Given("^phase đó có buổi " + Q + " có bài nhưng chưa xếp vào thứ nào$")]
    public async Task UnscheduledSession(string session)
    {
        var opened = await phases.GetAsync(phases.Phase);
        var drafts = PlanExerciseApi.Drafts(opened).ToList();
        drafts.Add(PhaseSessionApi.NewSession(session, null,
            exercises: [PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync("Rowing machine"))]));
        await lifecycle.SaveSessionsAsync(phases.Phase, drafts);
    }

    // @BR-f06a-phat-hanh-vong-doi-007: tiền đề — phát hành qua API (hành động thật, có lịch sử)
    [Given("^coach đã phát hành phase " + Q + "$")]
    public Task AlreadyPublished(string phase) => lifecycle.PublishOkAsync(phase);

    // ---------- When ----------

    // @BR-f06a-phat-hanh-vong-doi-001 … 007, 012 … 014, 022, 034
    [When("^coach phát hành phase " + Q + "$")]
    public Task Publish(string phase) => lifecycle.TryPublishAsync(phase);

    // ---------- Then: từ chối ----------

    // @BR-f06a-phat-hanh-vong-doi-001 @BR-f06a-phat-hanh-vong-doi-022
    [Then("^việc phát hành bị từ chối vì phase không còn là nháp$")]
    public Task RejectedNotDraft() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.publish_not_draft");

    // @BR-f06a-phat-hanh-vong-doi-002
    [Then("^việc phát hành bị từ chối vì học viên đã kết thúc coaching$")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f06a-phat-hanh-vong-doi-003
    [Then("^việc phát hành bị từ chối vì phase chưa có buổi tập$")]
    public Task RejectedNoSessions() => AssertBlockedAsync(PublishBlocker.NoSessions);

    // @BR-f06a-phat-hanh-vong-doi-004: một lỗi nêu MỌI buổi thiếu bài
    [Then("^việc phát hành bị từ chối, nêu các buổi thiếu bài " + Q + " và " + Q + "$")]
    public async Task RejectedEmptySessions(string first, string second)
    {
        var issue = await AssertBlockedAsync(PublishBlocker.SessionWithoutExercises);
        Assert.Contains(first, issue.Sessions);
        Assert.Contains(second, issue.Sessions);
    }

    // @BR-f06a-phat-hanh-vong-doi-005
    [Then("^việc phát hành bị từ chối, nêu buổi chưa xếp thứ " + Q + "$")]
    public async Task RejectedUnscheduled(string session) =>
        Assert.Contains(session, (await AssertBlockedAsync(PublishBlocker.SessionUnscheduled)).Sessions);

    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): 409 phase.running_exists, câu chữ nêu tên phase đang chạy
    [Then("^việc phát hành bị từ chối vì phase " + Q + " đang chạy$")]
    public async Task RejectedRunningExists(string running)
    {
        await phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.running_exists");
        Assert.Equal($"Phase {running} đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.",
            await PhaseLifecycleApi.TitleAsync(ctx.LastResponse!));
    }

    // @BR-f06a-phat-hanh-vong-doi-007: 409 phase.overlaps, câu chữ F05a nêu tên + khoảng ngày (dd/MM) của phase bị chồng
    [Then("^việc phát hành bị từ chối vì chồng ngày phase " + Q + " từ " + Q + " đến " + Q + "$")]
    public async Task RejectedOverlap(string phase, string from, string to)
    {
        await phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal($"Trùng ngày với phase {phase} ({DayMonth(from)}–{DayMonth(to)}).",
            await PhaseLifecycleApi.TitleAsync(ctx.LastResponse!));
    }

    private async Task<PublishIssueDto> AssertBlockedAsync(string code)
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.not_publishable");
        return Assert.Single(await PhaseLifecycleApi.IssuesAsync(ctx.LastResponse!), issue => issue.Code == code);
    }
}
```

`backend/tests/Coaching.Acceptance/Steps/PhaseHistorySteps.cs`:
```csharp
using System.Globalization;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F06a (Task 1): lịch sử đổi trạng thái phase qua GET …/history. "Nháp → Đã lên lịch" = (from, to) theo tên PhaseStatus. Dòng
/// "sửa phase đã lên lịch" (BR-f06a-phat-hanh-vong-doi-035) do Task 5 bind ở PhaseEditLifecycleSteps.
/// </summary>
[Binding]
public sealed class PhaseHistorySteps(PhaseLifecycleApi lifecycle)
{
    private const string Q = @"""([^""]*)""";

    private static readonly IReadOnlyDictionary<string, string> Statuses = new Dictionary<string, string>
    {
        ["Nháp"] = "Draft",
        ["Đã lên lịch"] = "Scheduled",
        ["Đang chạy"] = "Running",
        ["Kết thúc"] = "Ended",
    };

    private async Task<IReadOnlyList<PhaseHistoryItemDto>> RowsAsync(string phase, string transition)
    {
        var parts = transition.Split(" → ");
        Assert.Equal(2, parts.Length);
        var (from, to) = (Statuses[parts[0]], Statuses[parts[1]]);
        return (await lifecycle.HistoryAsync(phase)).Where(r => r.From == from && r.To == to).ToList();
    }

    /// <summary>"dd/MM/yyyy HH:mm" giờ VN.</summary>
    private static DateTimeOffset At(string dateTime)
    {
        var parts = dateTime.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        return StepText.VietnamTime(parts[0], time.Hour, time.Minute);
    }

    private static DateTimeOffset ToMinute(DateTimeOffset instant) =>
        new(instant.Ticks - instant.Ticks % TimeSpan.TicksPerMinute, instant.Offset);

    // @BR-f06a-phat-hanh-vong-doi-034: đúng một dòng của coach, thời điểm (giờ VN, tới phút) và ngày bắt đầu liên quan
    [Then("^lịch sử của phase " + Q + " có đúng một dòng " + Q + " do coach " + Q + " lúc " + Q + ", bắt đầu " + Q + "$")]
    public async Task OneRowByCoachAt(string phase, string transition, string coach, string at, string start)
    {
        var row = Assert.Single(await RowsAsync(phase, transition));
        Assert.Equal((false, coach), (row.BySystem, row.ActorName));
        Assert.Equal(At(at), ToMinute(row.OccurredAt));
        Assert.Equal(StepText.ParseDate(start), row.StartDate);
    }

    // @BR-f06a-phat-hanh-vong-doi-034 (tự chạy — Task 3 làm xanh): người thực hiện là "Hệ thống"
    [Then("^lịch sử của phase " + Q + " có đúng một dòng " + Q + " do Hệ thống$")]
    public async Task OneRowBySystem(string phase, string transition)
    {
        var row = Assert.Single(await RowsAsync(phase, transition));
        Assert.Equal((true, PhaseAudit.SystemActorName), (row.BySystem, row.ActorName));
    }

    // NFR-f06a-phat-hanh-vong-doi-001 (Task 3): đúng một dòng, bất kể ai
    [Then("^lịch sử của phase " + Q + " có đúng một dòng " + Q + "$")]
    public async Task OneRow(string phase, string transition) => Assert.Single(await RowsAsync(phase, transition));

    // @BR-f06a-phat-hanh-vong-doi-034 (kết thúc — Task 4): dòng của coach kèm ngày kết thúc thực tế
    [Then("^lịch sử của phase " + Q + " có dòng " + Q + " do coach " + Q + ", ngày kết thúc " + Q + "$")]
    public async Task RowByCoachEndedOn(string phase, string transition, string coach, string endedOn) =>
        Assert.Contains(await RowsAsync(phase, transition),
            r => !r.BySystem && r.ActorName == coach && r.EndedOn == StepText.ParseDate(endedOn));

    // @BR-f06a-phat-hanh-vong-doi-034 (phase kế tiếp chạy khi kết thúc — Task 4, OQ-T3): dòng của coach kèm ngày bắt đầu
    [Then("^lịch sử của phase " + Q + " có dòng " + Q + " do coach " + Q + ", bắt đầu " + Q + "$")]
    public async Task RowByCoachStarting(string phase, string transition, string coach, string start) =>
        Assert.Contains(await RowsAsync(phase, transition),
            r => !r.BySystem && r.ActorName == coach && r.StartDate == StepText.ParseDate(start));

    // @BR-f06a-phat-hanh-vong-doi-034 (lệnh bị từ chối) @BR-f06a-phat-hanh-vong-doi-035 (lưu nháp — Task 5): không có dòng nào
    [Then("^lịch sử của phase " + Q + " không có dòng nào$")]
    public async Task NoRows(string phase) => Assert.Empty(await lifecycle.HistoryAsync(phase));
}
```

Đã kiểm khi viết plan (script so mọi `[Given/When/Then(...)]` — ghép hằng `Q`, `Day` — với mọi step của `features/**/*.feature`, theo đúng từ khoá): mỗi step Task 1 sở hữu khớp đúng 1 binding, step của Task 2–5 khớp 0 (missing — đúng dự kiến), binding mới không làm step nào ở feature khác khớp ≥ 2, không nhóm bắt tuỳ chọn, số nhóm bắt = số tham số. Khi chạy, Reqnroll báo `Ambiguous step definitions` / `Parameter count mismatch` nếu lệch — gặp thì sửa attribute, KHÔNG sửa `.feature`.

Run (scenario Task 1 làm xanh + scenario chỉ cần step của Task 1):
`dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "(Category=BR-f06a-phat-hanh-vong-doi-001|Category=BR-f06a-phat-hanh-vong-doi-002|Category=BR-f06a-phat-hanh-vong-doi-003|Category=BR-f06a-phat-hanh-vong-doi-004|Category=BR-f06a-phat-hanh-vong-doi-005|Category=BR-f06a-phat-hanh-vong-doi-006|Category=BR-f06a-phat-hanh-vong-doi-007|Category=BR-f06a-phat-hanh-vong-doi-012|Category=BR-f06a-phat-hanh-vong-doi-013|Category=BR-f06a-phat-hanh-vong-doi-014|Category=BR-f06a-phat-hanh-vong-doi-016|Category=BR-f06a-phat-hanh-vong-doi-021|Category=BR-f06a-phat-hanh-vong-doi-022|Category=NFR-f06a-phat-hanh-vong-doi-002|Category=NFR-f06a-phat-hanh-vong-doi-005)&Category!=web&Category!=manual"`
Expected: `Failed: 0`, `Passed: 23` — BR-001 ×2, 002 ×2, 003 ×2, 004 ×1, 005 ×1, 006 ×1, 007 ×3, 012 ×2, 013 ×3, 014 ×1, 016 ×1, 021 ×1, 022 ×1, NFR-002 ×1, NFR-005 ×1; không `Ambiguous step definitions`, không `Parameter count mismatch`.

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category=BR-f06a-phat-hanh-vong-doi-034"`
Expected: `Passed: 2` ("Phát hành ghi một dòng lịch sử của coach", "Phát hành bị từ chối không ghi lịch sử"), `Failed: 2` — "Tự chạy ghi một dòng lịch sử của Hệ thống" fail ở `Assert.Single` (chưa có tự chuyển — Task 3), "Kết thúc kèm chạy phase kế tiếp…" thiếu step `coach kết thúc phase "…"` (Task 4). Không lỗi nào khác.

Run (hồi quy F02 vì đổi giờ "hôm nay là …"): `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category=BR-f02-ho-so-hoc-vien-010|Category=BR-f02-ho-so-hoc-vien-014"`
Expected: `Failed: 0`, `Passed: 5`.

- [x] **Step 13: Verify toàn bộ + commit**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj` ; `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj` ; `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj` ; `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
Expected: Domain/Application/Integration `Failed: 0`. Acceptance: mọi feature khác F06a Passed; trong `phat-hanh-vong-doi.feature` chỉ còn fail các scenario thiếu step của Task 2–5 và 4 scenario fail assert tạm thời đã liệt kê ở "Lệch" (BR-015 ví dụ 00:00, BR-017, BR-018 ví dụ tạm dừng, BR-034 tự chạy).

```bash
git add database/changelog/v0.9.0 database/changelog/db.changelog-master.xml \
  backend/src/Coaching.Domain/Plans backend/src/Coaching.Application backend/src/Coaching.Infrastructure \
  backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs \
  backend/tests/Coaching.Domain.Tests/Plans backend/tests/Coaching.Application.Tests/Plans \
  backend/tests/Coaching.Api.IntegrationTests/Plans backend/tests/Coaching.Acceptance/Support backend/tests/Coaching.Acceptance/Steps
git commit -m "$(cat <<'EOF'
feat(plans): F06a T1 phát hành phase — kiểm tra, publish, khoá chương trình, lịch sử

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```

---

### Task 2: Cảnh báo không chặn + video — `PublishReadiness`, `Phase.FillMissingVideos`

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/{Phase.cs, SessionExercise.cs}`.
- Create: `backend/src/Coaching.Application/Plans/PublishReadiness.cs`.
- Modify: `backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs`, `backend/src/Coaching.Application/Plans/Queries/GetPublishCheck.cs`.
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/PhaseVideoFillTests.cs`, `backend/tests/Coaching.Application.Tests/Plans/PublishReadinessTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseReadinessSteps.cs`.
- Test (M): `backend/tests/Coaching.Application.Tests/Plans/{PlanFakes.cs, PublishPhaseHandlerTests.cs}`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseLifecycleApiTests.cs`.

**Interfaces:**
- Consumes: Task 1 — `PublishPhaseHandler`, `GetPublishCheckHandler`, `PublishCheckDto`/`PublishCheckItemDto`/`PublishCheckLevels`/`PublishCheckCodes`, `PhaseStateCodes.PublishNotDraft`, `PhaseFixtures`, `PlanFakes.PublishablePhase/WithCoaching`, `FakeAuditLog`, `FakeClock`, `PhaseLifecycleApi` (`CreateDraftAsync`, `SaveSessionsAsync`, `CheckAsync`, `LastCheck`), `PhaseLifecycleRequests`; có sẵn — `IExerciseRepository.ListByIdsAsync(coachId, ids)` (gồm bài ẩn), `Exercise` (`Id`, `Name`, `VideoUrl`, `SetVideo`), `SessionExercise.Snapshot` (`ExerciseSnapshot` là complex property — gán record mới là EF cập nhật cột `VideoUrl`), `Phase.Meals`/`Meal.Items`, `CheckInMetric`, `ExerciseApi` (`CreateOkAsync`, `TryUpdateAsync`, `IdOf`), `MenuApi.TrySaveMenuAsync`, `ExerciseRequests.CreateAsync/UpdateAsync/GetAsync`.
- Produces:
  ```csharp
  // Domain/Plans/SessionExercise.cs
  internal void FillVideo(string url);                       // chỉ khi Snapshot.VideoUrl == null; không đổi trường khác của bản chụp
  // Domain/Plans/Phase.cs
  public void FillMissingVideos(Func<Guid, string?> libraryVideo);
  //   chỉ ở Draft (khác → DomainException(PhaseStateCodes.PublishNotDraft)); mọi dòng bài có bản chụp VideoUrl null mà libraryVideo(ExerciseId)
  //   trả chuỗi khác rỗng → chép sang

  // Application/Plans/PublishReadiness.cs
  internal sealed class PublishReadiness
  {
      public IReadOnlyList<PublishCheckItemDto> Items { get; }   // thứ tự: lịch (schedule_ok | sessions_mismatch), thực đơn (menu_ok | menu_empty),
                                                                  // check-in (checkin_ok | checkin_none), rồi exercise_without_video theo thứ tự xuất hiện
      public string? LibraryVideo(Guid exerciseId);               // video hiện tại của bài trong thư viện (kể cả bài ẩn); null = không còn / chưa có
      public static Task<PublishReadiness> LoadAsync(IExerciseRepository exercises, Guid coachId, Phase phase, CancellationToken ct);
  }
  // Câu chữ: "Lịch đủ {n} buổi mỗi tuần, {w} tuần" · "Lịch mới xếp {k}/{n} buổi mỗi tuần" · "Thực đơn {m} bữa" · "Thực đơn chưa có món nào"
  //   · "Chỉ tiêu check-in: bước, ngủ, cân nặng" (theo thứ tự bước, ngủ, cân nặng, tuân thủ, vòng eo) · "Chưa theo dõi chỉ số check-in nào"
  //   · "{tên bài} chưa có video mẫu." (ExerciseId = bài)

  // Application/Plans/Commands/PublishPhase.cs — constructor đổi (Task 3 thêm PhaseActivation ở CUỐI danh sách):
  public sealed class PublishPhaseHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
      IExerciseRepository exercises, IAuditLog audit, IClock clock, IUnitOfWork unitOfWork);
  // Application/Plans/Queries/GetPublishCheck.cs — constructor đổi:
  public sealed class GetPublishCheckHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
      IExerciseRepository exercises, IClock clock);

  // Application.Tests/Plans/PlanFakes.cs
  internal sealed class FakeExerciseRepository : IExerciseRepository { public List<Exercise> Exercises { get; } }   // chỉ ListByIdsAsync
  ```

**Owns:** `@BR-f06a-phat-hanh-vong-doi-008`, `@BR-f06a-phat-hanh-vong-doi-009`, `@BR-f06a-phat-hanh-vong-doi-010`, `@BR-f06a-phat-hanh-vong-doi-011` | `@ADR-f06a-phat-hanh-vong-doi-006`

**Lệch / Giả định:**
- "Thực đơn trống" (BR-010) = không bữa nào có món (bữa rỗng vẫn tính là trống); mục đạt đếm số bữa. Dòng lịch (BR-009) chỉ hiện khi đã có ít nhất một buổi xếp thứ — khi chưa có, dòng block `no_sessions` (Task 1) đã nói đủ.
- Câu chữ mục đạt/cảnh báo ngoài prototype (`sessions_mismatch`, `menu_empty`, `checkin_none`) theo tech-design §3 ("Lịch mới xếp 4/5 buổi mỗi tuần") và *(suy ra)* cho hai câu còn lại; thứ tự nhãn chỉ số check-in theo câu prototype "bước, ngủ, cân nặng".
- Bài còn trong thư viện nhưng thư viện KHÔNG có video thì cảnh báo dù bản chụp cũ có video (ADR-006: "bài còn → dùng Exercise.VideoUrl").

**Step binding (Reqnroll)** — file mới `PhaseReadinessSteps.cs`, `Q = @"""([^""]*)"""`; đã so khớp với mọi binding hiện có + của Task 1: mỗi câu đúng 1 binding.

| Keyword | Regex | Method |
|---|---|---|
| Given | `"^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần, khai báo (\d+) buổi mỗi tuần$"` | `DraftDeclaring` |
| Given | `@"^phase đó mới xếp (\d+) buổi, buổi nào cũng có bài$"` | `OnlyScheduled` |
| Given | `"^bài " + Q + @" chưa có video mẫu trong thư viện và có ở (\d+) buổi của phase đó$"` | `ExerciseWithoutVideoIn` |
| Given | `"^coach đã thêm video mẫu cho " + Q + " trong thư viện$"` | `AddLibraryVideo` |
| Given | `"^thực đơn của phase đó chưa có món nào$"` | `EmptyMenu` |
| Given | `"^phase đó không theo dõi chỉ số check-in nào$"` | `NoCheckInMetrics` |
| When | `"^coach kiểm tra phase " + Q + " trước khi phát hành$"` | `Check` |
| Then | `"^kết quả kiểm tra có đúng một cảnh báo thiếu video cho " + Q + "$"` | `OneVideoWarning` |
| Then | `"^kết quả kiểm tra không có cảnh báo thiếu video$"` | `NoVideoWarning` |
| Then | `@"^kết quả kiểm tra có cảnh báo đã xếp (\d+) trên (\d+) buổi mỗi tuần$"` | `SessionsWarning` |
| Then | `"^kết quả kiểm tra có cảnh báo thực đơn trống$"` | `MenuWarning` |
| Then | `"^kết quả kiểm tra có cảnh báo chưa theo dõi chỉ số check-in nào$"` | `CheckInWarning` |
| Then | `"^phase " + Q + " đủ điều kiện phát hành$"` | `Publishable` |

- [ ] **Step 1: Domain test cho `FillMissingVideos` (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseVideoFillTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseVideoFillTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static readonly Guid Landmine = Guid.NewGuid();
    private static readonly Guid Bench = Guid.NewGuid();

    private static readonly ExerciseSnapshot LandmineSnapshot = new("Landmine press", "Vai", "Barbell", null);
    private static readonly ExerciseSnapshot BenchSnapshot = new("Bench press", "Ngực", "Barbell", "https://www.youtube.com/watch?v=old");

    /// <summary>Phase 3 buổi: Landmine press (không video) ở cả 3 buổi, Bench press (có video) ở buổi đầu.</summary>
    private static Phase PhaseWithLandmineInThreeSessions()
    {
        var phase = PhaseFixtures.Draft(new DateOnly(2026, 12, 8), sessionsPerWeek: 3);
        SessionExerciseDraft Row(Guid id) => new(null, id, null, null, null, null, null, null);
        phase.ReplaceSessions(
        [
            new SessionDraft(null, "Push", null, null, null, null, 0, [Row(Bench), Row(Landmine)]),
            new SessionDraft(null, "Upper", null, null, null, null, 2, [Row(Landmine)]),
            new SessionDraft(null, "Full", null, null, null, null, 4, [Row(Landmine)]),
        ], id => id == Landmine ? LandmineSnapshot : BenchSnapshot, _ => PlanDose.Default);
        return phase;
    }

    private static IEnumerable<SessionExercise> Rows(Phase phase, Guid exerciseId) =>
        phase.Sessions.SelectMany(s => s.Exercises).Where(e => e.ExerciseId == exerciseId);

    // @ADR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-008: bản chụp thiếu video nhận video thư viện ở MỌI buổi; chỉ đổi VideoUrl
    // (tên, nhóm cơ, dụng cụ giữ nguyên); bản chụp đã có video không bị thay
    [Fact]
    public void ADR006_Only_empty_snapshot_videos_are_filled_from_the_library()
    {
        var phase = PhaseWithLandmineInThreeSessions();

        phase.FillMissingVideos(_ => "https://www.youtube.com/watch?v=new");

        Assert.All(Rows(phase, Landmine), row =>
            Assert.Equal(LandmineSnapshot with { VideoUrl = "https://www.youtube.com/watch?v=new" }, row.Snapshot));
        Assert.Equal(BenchSnapshot, Assert.Single(Rows(phase, Bench)).Snapshot);
    }

    // @ADR-f06a-phat-hanh-vong-doi-006: bài không còn trong thư viện / thư viện chưa có video → bản chụp giữ nguyên (rỗng)
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ADR006_Missing_library_video_keeps_the_snapshot(string? libraryVideo)
    {
        var phase = PhaseWithLandmineInThreeSessions();

        phase.FillMissingVideos(_ => libraryVideo);

        Assert.All(Rows(phase, Landmine), row => Assert.Equal(LandmineSnapshot, row.Snapshot));
    }

    // @ADR-f06a-phat-hanh-vong-doi-006: chỉ gọi được ở Nháp (trước Publish) — phase đã phát hành → phase.publish_not_draft, không đổi
    [Fact]
    public void ADR006_Only_a_draft_can_take_library_videos()
    {
        var phase = PhaseWithLandmineInThreeSessions();
        phase.Publish(Today, programHasRunning: false, startToday: false);

        var error = Assert.Throws<DomainException>(() => phase.FillMissingVideos(_ => "https://www.youtube.com/watch?v=new"));

        Assert.Equal(PhaseStateCodes.PublishNotDraft, error.Code);
        Assert.All(Rows(phase, Landmine), row => Assert.Null(row.Snapshot.VideoUrl));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseVideoFillTests"`
Expected: FAIL — build error `CS1061: 'Phase' does not contain a definition for 'FillMissingVideos'`.

- [ ] **Step 2: `SessionExercise.FillVideo`, `Phase.FillMissingVideos` (xanh)**

`backend/src/Coaching.Domain/Plans/SessionExercise.cs` — thêm ngay SAU method `CopyOf(...)` (trước `// @BR-f05a-phase-buoi-tap-028: không bắt buộc, ≤ 500 ký tự sau trim`):
```csharp

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-008: lần DUY NHẤT bản chụp lấy lại dữ liệu từ thư viện — chỉ trường
    /// VideoUrl, chỉ khi bản chụp chưa có video (khi phát hành). Tên, nhóm cơ, dụng cụ giữ nguyên.
    /// </summary>
    internal void FillVideo(string url)
    {
        if (Snapshot.VideoUrl is null)
            Snapshot = Snapshot with { VideoUrl = url };
    }
```

`backend/src/Coaching.Domain/Plans/Phase.cs` — thêm ngay SAU method `EnsureEditable()` (Task 1):
```csharp

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-008 (OQ-02): khi phát hành, dòng bài có bản chụp chưa có video nhận
    /// video hiện tại của bài trong thư viện (<paramref name="libraryVideo"/>: null/rỗng = bài không còn hoặc thư viện chưa có video).
    /// Chỉ ở Nháp, trước <see cref="Publish"/>.
    /// </summary>
    public void FillMissingVideos(Func<Guid, string?> libraryVideo)
    {
        ArgumentNullException.ThrowIfNull(libraryVideo);
        if (Status != PhaseStatus.Draft)
            throw new DomainException(PhaseStateCodes.PublishNotDraft, "Chỉ phát hành được phase Nháp.");

        foreach (var row in _sessions.SelectMany(s => s.Exercises))
        {
            if (row.Snapshot.VideoUrl is null && libraryVideo(row.ExerciseId) is { Length: > 0 } url)
                row.FillVideo(url);
        }
    }
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS — `PhaseVideoFillTests` 4 kết quả (2 Fact + Theory 2 dòng) Passed; mọi test Domain khác vẫn Passed.

- [ ] **Step 3: Application test cho `PublishReadiness` + điền video khi phát hành (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` — thêm `using Coaching.Domain.Exercises;` và thêm class ngay TRƯỚC `internal static class PlanFakes`:
```csharp
/// <summary>@ADR-f06a-phat-hanh-vong-doi-006: thư viện bài giả — chỉ ListByIdsAsync (kể cả bài ẩn, lọc coach) như ExerciseRepository.</summary>
internal sealed class FakeExerciseRepository : IExerciseRepository
{
    public List<Exercise> Exercises { get; } = [];

    public Task<IReadOnlyList<Exercise>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Exercise>>(Exercises.Where(e => e.CoachId == coachId && ids.Contains(e.Id)).ToList());

    public Task<Exercise?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<Exercise?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<Exercise?> FindByKeyAsync(Guid coachId, string nameKey, Guid equipmentId, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<IReadOnlyList<ExerciseListRow>> ListAsync(Guid coachId, ExerciseFilter filter, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public void Add(Exercise e) => throw new NotImplementedException();

    public void Remove(Exercise e) => throw new NotImplementedException();
}

```
(Nếu `ExerciseListRow`/`ExerciseFilter` nằm ở namespace khác `Coaching.Domain.Exercises`, thêm `using` theo khai báo trong `backend/src/Coaching.Domain/Exercises/IExerciseRepository.cs`.)

`backend/tests/Coaching.Application.Tests/Plans/PublishReadinessTests.cs`:
```csharp
using Coaching.Application.Plans;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PublishReadinessTests
{
    private const string Video = "https://www.youtube.com/watch?v=landmine";

    private readonly Guid _coachId = Guid.NewGuid();
    private readonly FakeExerciseRepository _library = new();

    private Exercise LibraryExercise(string name, string? video = null)
    {
        var exercise = Exercise.Create(_coachId, name, Guid.NewGuid(), Guid.NewGuid());
        exercise.SetVideo(video);
        _library.Exercises.Add(exercise);
        return exercise;
    }

    /// <summary>
    /// Phase 5 buổi/tuần 4 tuần; <paramref name="sessions"/> = (thứ, Id bài từng dòng); bản chụp lấy tên/video từ
    /// <paramref name="snapshots"/> (mặc định: có video).
    /// </summary>
    private Phase NewPhase((int Weekday, Guid[] Exercises)[] sessions, IReadOnlyDictionary<Guid, ExerciseSnapshot>? snapshots = null,
        int sessionsPerWeek = 5)
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), _coachId, Guid.NewGuid(),
            new PhaseInfo("Phase 3", new DateOnly(2026, 12, 8), 4, sessionsPerWeek, null, null));
        phase.ReplaceSessions(
            sessions.Select((s, i) => new SessionDraft(null, $"Buổi {i + 1}", null, null, null, null, s.Weekday,
                s.Exercises.Select(id => new SessionExerciseDraft(null, id, null, null, null, null, null, null)).ToList())).ToList(),
            id => snapshots?.GetValueOrDefault(id) ?? new ExerciseSnapshot("Bài", "Ngực", "Barbell", "https://www.youtube.com/watch?v=x"),
            _ => PlanDose.Default);
        return phase;
    }

    private static void WithMenu(Phase phase) =>
        phase.ReplaceMenu(
            [new MealDraft(null, null, "Bữa sáng", null, null, [new MealItemDraft(null, null, Guid.NewGuid(), 150m)])],
            _ => new FoodSnapshot("Ức gà", FoodGroup.Protein, FoodUnit.Gram, null));

    private Task<PublishReadiness> LoadAsync(Phase phase) => PublishReadiness.LoadAsync(_library, _coachId, phase, CancellationToken.None);

    // @BR-f06a-phat-hanh-vong-doi-008: Landmine press thiếu video có ở 3 buổi → đúng MỘT cảnh báo, mang ExerciseId của bài
    [Fact]
    public async Task BR008_One_warning_per_exercise_even_when_repeated()
    {
        var landmine = LibraryExercise("Landmine press");
        var phase = NewPhase([(0, new[] { landmine.Id }), (1, new[] { landmine.Id }), (3, new[] { landmine.Id }), (4, new[] { Guid.NewGuid() }),
            (5, new[] { Guid.NewGuid() })]);

        var readiness = await LoadAsync(phase);

        var warning = Assert.Single(readiness.Items, i => i.Code == PublishCheckCodes.ExerciseWithoutVideo);
        Assert.Equal((PublishCheckLevels.Warn, "Landmine press chưa có video mẫu.", (Guid?)landmine.Id),
            (warning.Level, warning.Text, warning.ExerciseId));
    }

    // @BR-f06a-phat-hanh-vong-doi-008 @ADR-f06a-phat-hanh-vong-doi-006 (OQ-02): bản chụp chưa có video nhưng thư viện đã thêm → hết cảnh báo,
    // LibraryVideo trả video thư viện (để điền khi phát hành)
    [Fact]
    public async Task ADR006_Library_video_added_later_clears_the_warning()
    {
        var landmine = LibraryExercise("Landmine press", Video);
        var phase = NewPhase([(0, new[] { landmine.Id })], new Dictionary<Guid, ExerciseSnapshot>
        {
            [landmine.Id] = new("Landmine press", "Vai", "Barbell", null),
        });

        var readiness = await LoadAsync(phase);

        Assert.DoesNotContain(readiness.Items, i => i.Code == PublishCheckCodes.ExerciseWithoutVideo);
        Assert.Equal(Video, readiness.LibraryVideo(landmine.Id));
    }

    // @ADR-f06a-phat-hanh-vong-doi-006: bài đã xoá khỏi thư viện → xét bản chụp (không video → cảnh báo theo tên bản chụp; có video → không)
    [Fact]
    public async Task ADR006_Exercise_gone_from_the_library_is_judged_by_its_snapshot()
    {
        var gone = Guid.NewGuid();
        var goneWithVideo = Guid.NewGuid();
        var phase = NewPhase([(0, new[] { gone, goneWithVideo })], new Dictionary<Guid, ExerciseSnapshot>
        {
            [gone] = new("Cable fly", "Ngực", "Cable", null),
            [goneWithVideo] = new("Dips", "Ngực", "Bodyweight", "https://www.youtube.com/watch?v=dips"),
        }, sessionsPerWeek: 1);

        var readiness = await LoadAsync(phase);

        var warning = Assert.Single(readiness.Items, i => i.Code == PublishCheckCodes.ExerciseWithoutVideo);
        Assert.Equal(("Cable fly chưa có video mẫu.", (Guid?)gone), (warning.Text, warning.ExerciseId));
        Assert.Null(readiness.LibraryVideo(gone));
    }

    // @BR-f06a-phat-hanh-vong-doi-009: khai báo 5 buổi, xếp 4 → cảnh báo "4/5"; xếp đủ 5 → mục đạt
    [Theory]
    [InlineData(4, "warn", "sessions_mismatch", "Lịch mới xếp 4/5 buổi mỗi tuần")]
    [InlineData(5, "ok", "schedule_ok", "Lịch đủ 5 buổi mỗi tuần, 4 tuần")]
    public async Task BR009_Scheduled_sessions_versus_declared(int scheduled, string level, string code, string text)
    {
        var phase = NewPhase(Enumerable.Range(0, scheduled).Select(d => (d, new[] { Guid.NewGuid() })).ToArray());

        var item = (await LoadAsync(phase)).Items[0];

        Assert.Equal((level, code, text), (item.Level, item.Code, item.Text));
    }

    // @BR-f06a-phat-hanh-vong-doi-010 (OQ-03): thực đơn không món → cảnh báo (không chặn); có món → "Thực đơn 1 bữa"
    [Fact]
    public async Task BR010_Empty_menu_warns_and_a_menu_passes()
    {
        var empty = NewPhase([(0, new[] { Guid.NewGuid() })], sessionsPerWeek: 1);
        var withMenu = NewPhase([(0, new[] { Guid.NewGuid() })], sessionsPerWeek: 1);
        WithMenu(withMenu);

        Assert.Contains((await LoadAsync(empty)).Items,
            i => (i.Level, i.Code, i.Text) == ("warn", "menu_empty", "Thực đơn chưa có món nào"));
        Assert.Contains((await LoadAsync(withMenu)).Items,
            i => (i.Level, i.Code, i.Text) == ("ok", "menu_ok", "Thực đơn 1 bữa"));
    }

    // @BR-f06a-phat-hanh-vong-doi-011: bỏ cả 5 chỉ số → cảnh báo; theo dõi bước, ngủ, cân nặng → mục đạt liệt kê theo thứ tự prototype
    [Fact]
    public async Task BR011_No_check_in_metric_warns()
    {
        var none = NewPhase([(0, new[] { Guid.NewGuid() })], sessionsPerWeek: 1);
        none.SetCheckInMetrics(CheckInMetric.None);
        var some = NewPhase([(0, new[] { Guid.NewGuid() })], sessionsPerWeek: 1);
        some.SetCheckInMetrics(CheckInMetric.Steps | CheckInMetric.Sleep | CheckInMetric.Weight);

        Assert.Contains((await LoadAsync(none)).Items,
            i => (i.Level, i.Code, i.Text) == ("warn", "checkin_none", "Chưa theo dõi chỉ số check-in nào"));
        Assert.Contains((await LoadAsync(some)).Items,
            i => (i.Level, i.Code, i.Text) == ("ok", "checkin_ok", "Chỉ tiêu check-in: bước, ngủ, cân nặng"));
    }

    // @ADR-f06a-phat-hanh-vong-doi-006: thứ tự hiển thị — lịch, thực đơn, check-in, rồi cảnh báo video; một truy vấn thư viện cho mọi bài
    [Fact]
    public async Task ADR006_Items_follow_the_prototype_order()
    {
        var landmine = LibraryExercise("Landmine press");
        var phase = NewPhase([(0, new[] { landmine.Id })], sessionsPerWeek: 1);

        var codes = (await LoadAsync(phase)).Items.Select(i => i.Code);

        Assert.Equal(new[] { "schedule_ok", "menu_empty", "checkin_ok", "exercise_without_video" }, codes);
    }
}
```

`backend/tests/Coaching.Application.Tests/Plans/PublishPhaseHandlerTests.cs`:

1) Thêm field `private readonly FakeExerciseRepository _exercises = new();` ngay sau `private readonly FakeAuditLog _audit = new();`.
2) Thay factory
```csharp
    private PublishPhaseHandler Handler() =>
        new(_coach.Coach, _students, _phases, _audit, new FakeClock(Today), _unitOfWork);
```
bằng
```csharp
    private PublishPhaseHandler Handler() =>
        new(_coach.Coach, _students, _phases, _exercises, _audit, new FakeClock(Today), _unitOfWork);
```
3) Thêm test cuối class (thêm `using Coaching.Domain.Exercises;`):
```csharp

    // @ADR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-008: phát hành điền video thư viện vào bản chụp thiếu video rồi mới lưu
    [Fact]
    public async Task ADR006_Publish_fills_missing_snapshot_videos_from_the_library()
    {
        var landmine = Exercise.Create(_coach.CoachId, "Landmine press", Guid.NewGuid(), Guid.NewGuid());
        landmine.SetVideo("https://www.youtube.com/watch?v=landmine");
        _exercises.Exercises.Add(landmine);
        var phase = Phase.CreateDraft(_programId, _coach.CoachId, _student.Id,
            new PhaseInfo("Phase 3", new DateOnly(2026, 12, 8), 4, 1, null, null));
        phase.ReplaceSessions(
            [new SessionDraft(null, "Push", null, null, null, null, 0, [new SessionExerciseDraft(null, landmine.Id, null, null, null, null, null, null)])],
            _ => new ExerciseSnapshot("Landmine press", "Vai", "Barbell", null), _ => PlanDose.Default);
        _phases.InProgram.Add(phase);
        _phases.Phases.Add(phase);

        var result = await PublishAsync(phase);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("https://www.youtube.com/watch?v=landmine", Assert.Single(Assert.Single(result.Value.Sessions).Exercises).VideoUrl);
    }
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PublishReadinessTests|FullyQualifiedName~PublishPhaseHandlerTests"`
Expected: FAIL — build error `CS0246: The type or namespace name 'PublishReadiness' could not be found` và `CS1729: 'PublishPhaseHandler' does not contain a constructor that takes 7 arguments`.

- [ ] **Step 4: `PublishReadiness` + gắn vào publish-check và phát hành (xanh)**

`backend/src/Coaching.Application/Plans/PublishReadiness.cs`:
```csharp
using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-006: mục đạt + cảnh báo KHÔNG chặn phát hành (BR-f06a-phat-hanh-vong-doi-008 … 011). Video xét theo thư viện
/// hiện tại (OQ-02 đề xuất a): bài còn trong thư viện (kể cả đang ẩn) → Exercise.VideoUrl; bài không còn → bản chụp. Một truy vấn thư viện
/// cho mọi bài của phase (NFR-f06a-phat-hanh-vong-doi-006).
/// </summary>
internal sealed class PublishReadiness
{
    private static readonly (CheckInMetric Metric, string Label)[] MetricLabels =
    [
        (CheckInMetric.Steps, "bước"),
        (CheckInMetric.Sleep, "ngủ"),
        (CheckInMetric.Weight, "cân nặng"),
        (CheckInMetric.Adherence, "tuân thủ"),
        (CheckInMetric.Waist, "vòng eo"),
    ];

    private readonly IReadOnlyDictionary<Guid, Exercise> _library;

    private PublishReadiness(IReadOnlyDictionary<Guid, Exercise> library, IReadOnlyList<PublishCheckItemDto> items)
    {
        _library = library;
        Items = items;
    }

    /// <summary>Theo thứ tự hiển thị của prototype: lịch, thực đơn, check-in, rồi mỗi bài thiếu video (theo thứ tự xuất hiện).</summary>
    public IReadOnlyList<PublishCheckItemDto> Items { get; }

    /// <summary>@ADR-f06a-phat-hanh-vong-doi-006: video hiện tại của bài trong thư viện; null = bài không còn hoặc chưa có video.</summary>
    public string? LibraryVideo(Guid exerciseId) => _library.TryGetValue(exerciseId, out var exercise) ? exercise.VideoUrl : null;

    public static async Task<PublishReadiness> LoadAsync(IExerciseRepository exercises, Guid coachId, Phase phase, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(exercises);
        ArgumentNullException.ThrowIfNull(phase);

        var sessions = phase.Sessions; // theo Position
        var rows = sessions.SelectMany(s => s.Exercises).ToList();
        var library = (await exercises.ListByIdsAsync(coachId, rows.Select(r => r.ExerciseId).Distinct().ToList(), ct))
            .ToDictionary(e => e.Id);
        var items = new List<PublishCheckItemDto>();

        // @BR-f06a-phat-hanh-vong-doi-009: số buổi đã xếp thứ khác số buổi mỗi tuần đã khai báo → cảnh báo, không chặn
        var scheduled = sessions.Count(s => s.Weekday is not null);
        if (scheduled > 0)
            items.Add(scheduled == phase.SessionsPerWeek
                ? Ok(PublishCheckCodes.ScheduleOk, $"Lịch đủ {phase.SessionsPerWeek} buổi mỗi tuần, {phase.Weeks} tuần")
                : Warn(PublishCheckCodes.SessionsMismatch, $"Lịch mới xếp {scheduled}/{phase.SessionsPerWeek} buổi mỗi tuần"));

        // @BR-f06a-phat-hanh-vong-doi-010 (OQ-03): thực đơn không có món nào → cảnh báo, không chặn
        var meals = phase.Meals;
        items.Add(meals.Any(m => m.Items.Count > 0)
            ? Ok(PublishCheckCodes.MenuOk, $"Thực đơn {meals.Count} bữa")
            : Warn(PublishCheckCodes.MenuEmpty, "Thực đơn chưa có món nào"));

        // @BR-f06a-phat-hanh-vong-doi-011: không theo dõi chỉ số check-in nào → cảnh báo, không chặn
        items.Add(phase.CheckInMetrics == CheckInMetric.None
            ? Warn(PublishCheckCodes.CheckInNone, "Chưa theo dõi chỉ số check-in nào")
            : Ok(PublishCheckCodes.CheckInOk, $"Chỉ tiêu check-in: {Labels(phase.CheckInMetrics)}"));

        // @BR-f06a-phat-hanh-vong-doi-008: một cảnh báo cho mỗi bài (bài lặp ở nhiều buổi → một cảnh báo)
        foreach (var group in rows.GroupBy(r => r.ExerciseId))
        {
            var first = group.First();
            var current = library.GetValueOrDefault(first.ExerciseId);
            var video = current is not null ? current.VideoUrl : first.Snapshot.VideoUrl;
            if (video is null)
                items.Add(new PublishCheckItemDto(PublishCheckLevels.Warn, PublishCheckCodes.ExerciseWithoutVideo,
                    $"{current?.Name ?? first.Snapshot.Name} chưa có video mẫu.", [], first.ExerciseId));
        }

        return new PublishReadiness(library, items);
    }

    private static PublishCheckItemDto Ok(string code, string text) => new(PublishCheckLevels.Ok, code, text, [], null);

    private static PublishCheckItemDto Warn(string code, string text) => new(PublishCheckLevels.Warn, code, text, [], null);

    private static string Labels(CheckInMetric metrics) =>
        string.Join(", ", MetricLabels.Where(m => metrics.HasFlag(m.Metric)).Select(m => m.Label));
}
```

`backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs`:
1) Thêm `using Coaching.Domain.Exercises;` (sau `using Coaching.Application.Students;`).
2) Thay khai báo constructor
```csharp
public sealed class PublishPhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IAuditLog audit,
```
bằng
```csharp
public sealed class PublishPhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IExerciseRepository exercises,
    IAuditLog audit,
```
3) Chèn ngay TRƯỚC dòng `        // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-014: trạng thái theo ngày bắt đầu và`:
```csharp
        // @ADR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-008: bản chụp bài thiếu video nhận video hiện tại của thư viện (một truy
        // vấn thư viện), ở Nháp, trước Publish — học viên nhận video coach vừa thêm
        var readiness = await PublishReadiness.LoadAsync(exercises, coachId, phase, ct);
        phase.FillMissingVideos(readiness.LibraryVideo);

```

`backend/src/Coaching.Application/Plans/Queries/GetPublishCheck.cs`:
1) Thêm `using Coaching.Domain.Exercises;` (sau `using Coaching.Application.Students;`).
2) Thay
```csharp
public sealed class GetPublishCheckHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IClock clock)
```
bằng
```csharp
public sealed class GetPublishCheckHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IExerciseRepository exercises,
    IClock clock)
```
3) Chèn ngay TRƯỚC dòng `        // Xem trước như học viên: ngày đầu tiên học viên mở app = max(ngày bắt đầu, hôm nay)`:
```csharp
        // @BR-f06a-phat-hanh-vong-doi-008 @BR-f06a-phat-hanh-vong-doi-009 @BR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-011
        // @ADR-f06a-phat-hanh-vong-doi-006: mục đạt + cảnh báo — không ảnh hưởng CanPublish
        items.AddRange((await PublishReadiness.LoadAsync(exercises, coach.Id, phase, ct)).Items);

```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS — `PublishReadinessTests` 8 kết quả (6 Fact + Theory 2 dòng) Passed, `PublishPhaseHandlerTests` 17 kết quả Passed (16 cũ + 1 mới); test khác vẫn Passed.

- [ ] **Step 5: Integration test cảnh báo + điền video (đỏ → xanh)**

Thêm vào cuối class `PhaseLifecycleApiTests` (`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseLifecycleApiTests.cs`), thêm `using Coaching.Domain.Plans;`:
```csharp

    // @BR-f06a-phat-hanh-vong-doi-008 @ADR-f06a-phat-hanh-vong-doi-006: bài thiếu video ở 2 buổi → MỘT cảnh báo (vẫn canPublish); coach thêm video
    // trong thư viện → hết cảnh báo; phát hành → bản chụp ở cả 2 buổi nhận video thư viện
    [Fact]
    public async Task BR008_Video_warning_clears_after_library_update_and_publish_fills_snapshots()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var landmine = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Landmine press"));
        var draft = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command("Phase 3", Today.AddDays(7), weeks: 4, sessionsPerWeek: 2));
        draft = await SessionExerciseRequests.SaveOkAsync(admin, draft,
        [
            new SessionDraft(null, "Push", null, null, null, null, 0, [SessionExerciseRequests.Row(landmine.Id)]),
            new SessionDraft(null, "Pull", null, null, null, null, 3, [SessionExerciseRequests.Row(landmine.Id)]),
        ]);

        var before = await PhaseLifecycleRequests.CheckAsync(admin, draft.Id);
        var warning = Assert.Single(before.Items, i => i.Code == "exercise_without_video");
        Assert.Equal(("warn", $"{landmine.Name} chưa có video mẫu.", (Guid?)landmine.Id), (warning.Level, warning.Text, warning.ExerciseId));
        Assert.True(before.CanPublish);

        const string video = "https://www.youtube.com/watch?v=landmine01";
        var updated = await ExerciseRequests.UpdateAsync(admin, landmine, c => c with { VideoUrl = video });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.DoesNotContain((await PhaseLifecycleRequests.CheckAsync(admin, draft.Id)).Items, i => i.Code == "exercise_without_video");

        var published = await PhaseLifecycleRequests.PublishOkAsync(admin, await PhaseRequests.GetAsync(admin, draft.Id));
        Assert.All(published.Sessions.SelectMany(s => s.Exercises), row => Assert.Equal(video, row.VideoUrl));
    }

    // @BR-f06a-phat-hanh-vong-doi-009 @BR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-011: xếp 1/2 buổi, thực đơn trống, không chỉ
    // số check-in → ba cảnh báo, vẫn canPublish và phát hành được
    [Fact]
    public async Task BR009_Warnings_do_not_block_publishing()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Goblet squat"));
        var draft = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command("Phase 3", Today.AddDays(7), weeks: 4, sessionsPerWeek: 2));
        draft = await SessionExerciseRequests.SaveOkAsync(admin, draft,
            [new SessionDraft(null, "Full body", null, null, null, null, 0, [SessionExerciseRequests.Row(exercise.Id)])]);
        draft = await PhaseRequests.SaveOkAsync(admin, draft, c => c with { CheckInMetrics = [] });

        var check = await PhaseLifecycleRequests.CheckAsync(admin, draft.Id);

        Assert.True(check.CanPublish);
        Assert.Contains(check.Items, i => (i.Level, i.Code, i.Text) == ("warn", "sessions_mismatch", "Lịch mới xếp 1/2 buổi mỗi tuần"));
        Assert.Contains(check.Items, i => (i.Level, i.Code) == ("warn", "menu_empty"));
        Assert.Contains(check.Items, i => (i.Level, i.Code) == ("warn", "checkin_none"));
        Assert.Equal("Scheduled", (await PhaseLifecycleRequests.PublishOkAsync(admin, draft)).Status);
    }
```

Run: `dotnet build backend/Coaching.slnx` rồi `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseLifecycle"`
Expected: PASS — `PhaseLifecycleApiTests` 13 Passed (11 của Task 1 + 2 mới), `PhaseLifecycleConcurrencyTests` vẫn Passed. (Chạy hai test mới TRƯỚC Step 4 sẽ FAIL ở `Assert.Single(before.Items, …)` — "no matches".)

- [ ] **Step 6: Acceptance — cảnh báo trước khi phát hành (xanh)**

`backend/tests/Coaching.Acceptance/Steps/PhaseReadinessSteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06a (Task 2): cảnh báo không chặn phát hành trong "Kiểm tra trước khi phát hành" (GET …/publish-check).</summary>
[Binding]
public sealed class PhaseReadinessSteps(PhaseLifecycleApi lifecycle, PhaseApi phases, ExerciseApi exercises, MenuApi menus)
{
    private const string Q = @"""([^""]*)""";

    private PublishCheckDto Check() => lifecycle.LastCheck ?? throw new InvalidOperationException("Scenario chưa kiểm tra phase nào.");

    private IReadOnlyList<PublishCheckItemDto> Items(string code) => Check().Items.Where(i => i.Code == code).ToList();

    // ---------- Given ----------

    // @BR-f06a-phat-hanh-vong-doi-009: nháp đủ buổi và bài, khai báo N buổi mỗi tuần
    [Given("^học viên " + Q + " có phase nháp " + Q + " bắt đầu " + Q + @", (\d+) tuần, khai báo (\d+) buổi mỗi tuần$")]
    public Task DraftDeclaring(string student, string phase, string start, int weeks, int sessionsPerWeek) =>
        lifecycle.CreateDraftAsync(student, phase, StepText.ParseDate(start), weeks, full: true, sessionsPerWeek: sessionsPerWeek);

    // @BR-f06a-phat-hanh-vong-doi-009: chỉ giữ N buổi đầu (đều đã xếp thứ, đều có bài)
    [Given(@"^phase đó mới xếp (\d+) buổi, buổi nào cũng có bài$")]
    public async Task OnlyScheduled(int count)
    {
        var drafts = PlanExerciseApi.Drafts(await phases.GetAsync(phases.Phase)).Take(count).ToList();
        Assert.Equal(count, drafts.Count);
        Assert.All(drafts, d => Assert.True(d.Weekday is not null && d.Exercises.Count > 0));
        await lifecycle.SaveSessionsAsync(phases.Phase, drafts);
    }

    // @BR-f06a-phat-hanh-vong-doi-008: bài thư viện chưa có video, thêm vào cuối N buổi đầu của phase
    [Given("^bài " + Q + @" chưa có video mẫu trong thư viện và có ở (\d+) buổi của phase đó$")]
    public async Task ExerciseWithoutVideoIn(string exercise, int sessions)
    {
        var created = await exercises.CreateOkAsync(exercise, "Đùi trước", "Machine");
        Assert.Null(created.VideoUrl);
        var opened = await phases.GetAsync(phases.Phase);
        var targets = PhaseSessionApi.Ordered(opened).Take(sessions).Select(s => s.Id).ToHashSet();
        Assert.Equal(sessions, targets.Count);
        var drafts = PlanExerciseApi.Drafts(opened, s => targets.Contains(s.Id)
            ? PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep).Append(PlanExerciseApi.NewRow(created.Id))
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep));
        await lifecycle.SaveSessionsAsync(phases.Phase, drafts);
    }

    // @BR-f06a-phat-hanh-vong-doi-008 @ADR-f06a-phat-hanh-vong-doi-006: coach thêm video cho bài trong thư viện (không sửa phase)
    [Given("^coach đã thêm video mẫu cho " + Q + " trong thư viện$")]
    public async Task AddLibraryVideo(string exercise)
    {
        var response = await exercises.TryUpdateAsync(exercise,
            c => c with { VideoUrl = $"https://www.youtube.com/watch?v={Guid.NewGuid():N}" });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // @BR-f06a-phat-hanh-vong-doi-010
    [Given("^thực đơn của phase đó chưa có món nào$")]
    public async Task EmptyMenu()
    {
        var response = await menus.TrySaveMenuAsync(phases.Phase, _ => []);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // @BR-f06a-phat-hanh-vong-doi-011
    [Given("^phase đó không theo dõi chỉ số check-in nào$")]
    public async Task NoCheckInMetrics()
    {
        var response = await phases.TrySaveAsync(phases.Phase, c => c with { CheckInMetrics = [] });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // ---------- When ----------

    // @BR-f06a-phat-hanh-vong-doi-008 … 011
    [When("^coach kiểm tra phase " + Q + " trước khi phát hành$")]
    public Task Check(string phase) => lifecycle.CheckAsync(phase);

    // ---------- Then ----------

    // @BR-f06a-phat-hanh-vong-doi-008: đúng một cảnh báo cho bài, kèm Id bài (link "Thêm video")
    [Then("^kết quả kiểm tra có đúng một cảnh báo thiếu video cho " + Q + "$")]
    public void OneVideoWarning(string exercise)
    {
        var warning = Assert.Single(Items(PublishCheckCodes.ExerciseWithoutVideo));
        Assert.Equal((PublishCheckLevels.Warn, $"{exercise} chưa có video mẫu.", (Guid?)exercises.IdOf(exercise)),
            (warning.Level, warning.Text, warning.ExerciseId));
    }

    // @BR-f06a-phat-hanh-vong-doi-008 @ADR-f06a-phat-hanh-vong-doi-006
    [Then("^kết quả kiểm tra không có cảnh báo thiếu video$")]
    public void NoVideoWarning() => Assert.Empty(Items(PublishCheckCodes.ExerciseWithoutVideo));

    // @BR-f06a-phat-hanh-vong-doi-009
    [Then(@"^kết quả kiểm tra có cảnh báo đã xếp (\d+) trên (\d+) buổi mỗi tuần$")]
    public void SessionsWarning(int scheduled, int declared)
    {
        var warning = Assert.Single(Items(PublishCheckCodes.SessionsMismatch));
        Assert.Equal((PublishCheckLevels.Warn, $"Lịch mới xếp {scheduled}/{declared} buổi mỗi tuần"), (warning.Level, warning.Text));
    }

    // @BR-f06a-phat-hanh-vong-doi-010
    [Then("^kết quả kiểm tra có cảnh báo thực đơn trống$")]
    public void MenuWarning() => Assert.Equal(PublishCheckLevels.Warn, Assert.Single(Items(PublishCheckCodes.MenuEmpty)).Level);

    // @BR-f06a-phat-hanh-vong-doi-011
    [Then("^kết quả kiểm tra có cảnh báo chưa theo dõi chỉ số check-in nào$")]
    public void CheckInWarning() => Assert.Equal(PublishCheckLevels.Warn, Assert.Single(Items(PublishCheckCodes.CheckInNone)).Level);

    // @BR-f06a-phat-hanh-vong-doi-008 … 011: cảnh báo không chặn — không có dòng block, canPublish = true
    [Then("^phase " + Q + " đủ điều kiện phát hành$")]
    public void Publishable(string phase)
    {
        var check = Check();
        Assert.Equal(phase, check.PhaseName);
        Assert.True(check.CanPublish);
        Assert.DoesNotContain(check.Items, i => i.Level == PublishCheckLevels.Block);
    }
}
```

Đã kiểm khi viết plan (cùng cách Task 1 Step 12): mọi câu ở bảng trên khớp đúng 1 binding, không câu nào ở `features/**` khớp ≥ 2.

Run: `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "(Category=BR-f06a-phat-hanh-vong-doi-008|Category=BR-f06a-phat-hanh-vong-doi-009|Category=BR-f06a-phat-hanh-vong-doi-010|Category=BR-f06a-phat-hanh-vong-doi-011)&Category!=web&Category!=manual"`
Expected: `Failed: 0`, `Passed: 5` — BR-008 ×2, 009 ×1, 010 ×1, 011 ×1.

Run (hồi quy Task 1): lệnh acceptance 23 scenario của Task 1 Step 12 → `Passed: 23`.

- [ ] **Step 7: Verify + commit**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj` ; `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj` ; `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Plans"`
Expected: `Failed: 0` cả ba.

```bash
git add backend/src/Coaching.Domain/Plans backend/src/Coaching.Application/Plans \
  backend/tests/Coaching.Domain.Tests/Plans backend/tests/Coaching.Application.Tests/Plans \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseLifecycleApiTests.cs backend/tests/Coaching.Acceptance/Steps/PhaseReadinessSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): F06a T2 cảnh báo trước khi phát hành và điền video thư viện khi phát hành

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```

---



### Task 3: Tự chuyển Đã lên lịch → Đang chạy — `PhaseSchedule`, `Phase.Activate`, `PhaseActivation`, worker 15 phút, tính lại khi đọc

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (+ `Activate`).
- Create: `backend/src/Coaching.Domain/Plans/PhaseSchedule.cs`.
- Modify: `backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` (+ `ListProgramsWithDueScheduledAsync`), `backend/src/Coaching.Domain/Plans/IProgramRepository.cs` (+ `GetAsync`).
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`, `backend/src/Coaching.Infrastructure/Persistence/Repositories/ProgramRepository.cs`.
- Create: `backend/src/Coaching.Application/Plans/PhaseActivation.cs`.
- Modify: `backend/src/Coaching.Application/Plans/Queries/ListPhases.cs`, `backend/src/Coaching.Application/Plans/Queries/GetPhase.cs`, `backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs` (Task 1 tạo — chèn `ActivateDue` trước `Publish`), `backend/src/Coaching.Application/DependencyInjection.cs`.
- Create: `backend/src/Coaching.Infrastructure/Plans/PhaseActivationOptions.cs`, `backend/src/Coaching.Infrastructure/Plans/PhaseActivationWorker.cs`.
- Modify: `backend/src/Coaching.Infrastructure/DependencyInjection.cs`, `backend/src/Coaching.Api/appsettings.json`.
- Modify (test F05 bị activation-on-read ảnh hưởng): `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseDeleteTests.cs` (`BR030_…` dùng ngày bắt đầu tương lai — Step 11).
- Modify (test host): `backend/tests/Coaching.Api.IntegrationTests/ApiFactory.cs`, `backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj` (+ `Microsoft.Extensions.TimeProvider.Testing`), `backend/tests/Coaching.Acceptance/Support/AcceptanceContext.cs`, `backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` (fake cài 2 method repo mới).
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PhaseScheduleTests.cs`; `backend/tests/Coaching.Application.Tests/Plans/PhaseActivationTests.cs`; `backend/tests/Coaching.Api.IntegrationTests/Plans/{PhaseActivationApiTests,PhaseActivationWorkerTests}.cs`; `backend/tests/Coaching.Acceptance/Steps/PhaseActivationSteps.cs`.
- Verify-only: `database/changelog/` không đổi ở task này (`IX_Phases_Status_StartDate` đã có từ Task 1 — v0.9.0).

**Interfaces:**
- Consumes (giả định từ Task 1 — đúng tên/chữ ký trong tech-design; executor kiểm bằng `grep` ở Step 0 trước khi code):
  ```csharp
  // Domain (Task 1)
  public sealed record PhaseTransition(PhaseStatus From, PhaseStatus To, DateOnly StartDate, DateOnly? EndedOn); // Domain/Plans/PhaseTransition.cs
  public PhaseTransition Phase.Publish(DateOnly today, bool programHasRunning, bool startToday);
  //   Draft → Running khi StartDate <= today (và không còn phase chạy); StartDate > today → Scheduled (kể cả khi còn phase chạy).
  //   StartDate <= today && programHasRunning → DomainException phase.publish_running_exists (BR-013, OQ-05). Chặn (DomainException
  //   phase.not_publishable) khi PublishBlockers() khác rỗng — Domain test của task này dựng phase đủ điều kiện (1 buổi xếp thứ Hai có
  //   1 bài) và dựng phase Đã lên lịch bằng Publish(today: start − 1 ngày, programHasRunning: false, …).
  // Domain/Plans/IPhaseRepository.cs (Task 1)
  Task LockProgramAsync(Guid programId, CancellationToken ct = default);                          // UPDLOCK,HOLDLOCK; ném nếu không có transaction
  Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default); // tracked, chỉ dòng Phases, mọi trạng thái
  // Application/Abstractions/IAuditLog.cs (Task 1)
  void RecordSystem(string action, string entityType, string entityId, string? details = null);   // ActorUserId/ActorEmail = null = "Hệ thống"
  // Application/Plans/PhaseAudit.cs (Task 1) — ghi phase.* với Details JSON {"from","to","startDate","endedOn"}
  public static class PhaseAudit
  {
      public const string Activated = "phase.activated";
      public static void Record(IAuditLog audit, string action, Phase phase, PhaseTransition transition);       // actor = coach
      public static void RecordSystem(IAuditLog audit, string action, Phase phase, PhaseTransition transition); // actor = Hệ thống
  }
  // Application/Plans/PhaseErrors.cs (Task 1)
  public static readonly Error Conflict; // "phase.conflict", 409 — vi phạm UX_Phases_ProgramId_Running
  // Application/Plans/Commands/PublishPhase.cs (Task 1): PublishPhaseHandler có, trong delegate ExecuteInTransactionAsync, dòng
  //   `var programPhases = await phases.ListInProgramForUpdateAsync(phase.ProgramId, token);` (sau LockProgramAsync), biến `student`
  //   (Student đã nạp) và `var today = clock.Today;` TRƯỚC lời gọi `phase.Publish(...)`. Step 7 chèn ActivateDue ngay TRƯỚC comment
  //   `// @BR-f06a-phat-hanh-vong-doi-012 …` (sau lỗi chặn + FillMissingVideos của Task 2, trước `var hasRunning` và Publish).
  // Schema (Task 1, v0.9.0): IX_Phases_Status_StartDate, UX_Phases_ProgramId_Running, cột EndedOn.
  // Acceptance (Task 1): PhaseStateSeeder + các Given/Then dùng chung (bảng binding dưới).
  ```
  Sẵn có (đã đọc code): `IUnitOfWork.ExecuteInTransactionAsync<T>` (commit khi Success, rollback + `ChangeTracker.Clear()` khi Failure/exception), `UniqueConstraintException`, `ConcurrencyConflictException` (`Coaching.Application.Common`), `IClock.Today`, `IStudentRepository.GetAsync(id, coachId)`, `Student.CoachingStatus`, `CoachingStatus.{Active,Paused,Ended}`, `IPhaseRepository.ListByStudentAsync/GetAsync`, `PhaseListItemDto.From`, `PhaseDetailDto.From`, `StepText.ParseDate/VietnamTime`, `StudentApi.MoveClockToAsync`, `PhaseApi.{IdOf,GetAsync,ListAsync,TrySaveAsync,Student}`, integration `PhaseRequests.{CreateAsync,ListAsync,GetAsync,SetStatusAsync,ChangeCoachingStatusAsync,CountAsync,PhaseUrl}`, `StudentRequests.CreateAsync`, `ExerciseRequests.CreateAsync`, `SessionExerciseRequests.{Row,SaveOkAsync}`.
- Produces:
  ```csharp
  // Domain/Plans/Phase.cs — @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-004
  public PhaseTransition Activate(DateOnly today, DateOnly newStart);
  //   Scheduled + StartDate <= today → Running, StartDate = newStart. Lỗi (DomainException → 400 nếu lọt ra ngoài):
  //   "phase.activate_not_scheduled" "Chỉ phase đã lên lịch mới chuyển sang đang chạy." (Status != Scheduled)
  //   "phase.activate_not_due" "Phase chưa tới ngày bắt đầu." (StartDate > today)
  //   "phase.next_start_invalid" "Ngày bắt đầu phase kế tiếp chỉ có thể là hôm nay hoặc ngày đã hẹn." (newStart ∉ {today, StartDate})
  //   Trả new PhaseTransition(Scheduled, Running, newStart, null).

  // Domain/Plans/PhaseSchedule.cs — @ADR-f06a-phat-hanh-vong-doi-004
  public static class PhaseSchedule
  {
      public static Phase? NextToActivate(IReadOnlyList<Phase> programPhases, DateOnly today);
      // null nếu có phase Running; ngược lại Scheduled có StartDate <= today, sớm nhất rồi theo Id (BR-015, 016, 017)
  }

  // Domain/Plans/IPhaseRepository.cs — @ADR-f06a-phat-hanh-vong-doi-005
  Task<IReadOnlyList<Guid>> ListProgramsWithDueScheduledAsync(DateOnly today, CancellationToken ct = default);
  //   SELECT DISTINCT ProgramId FROM Phases WHERE Status = 'Scheduled' AND StartDate <= @today (IX_Phases_Status_StartDate), không lọc coach
  // Domain/Plans/IProgramRepository.cs — @ADR-f06a-phat-hanh-vong-doi-004
  Task<Program?> GetAsync(Guid programId, CancellationToken ct = default); // không lọc coach — chỉ cho Hệ thống (PhaseActivation.RunAsync)

  // Application/Plans/PhaseActivation.cs — @ADR-f06a-phat-hanh-vong-doi-004 @ADR-f06a-phat-hanh-vong-doi-005
  public sealed class PhaseActivation(IClock clock, IUnitOfWork unitOfWork, IProgramRepository programs, IStudentRepository students,
      IPhaseRepository phases, IAuditLog audit)
  {
      // (a) trong transaction + khoá ĐANG CÓ của lệnh gọi; áp lên phase đã nạp (thấy thay đổi chưa lưu). Không SaveChanges.
      //     coachingStatus Ended → null (BR-018). Có phase đến hạn → Activate(today, StartDate) + PhaseAudit.RecordSystem(phase.activated).
      public Phase? ActivateDue(IReadOnlyList<Phase> programPhases, DateOnly today, CoachingStatus coachingStatus);
      // (b) tự mở transaction → LockProgramAsync → ListInProgramForUpdateAsync → ActivateDue(…, clock.Today, …) → SaveChanges.
      //     true = vừa chuyển một phase. Idempotent: lần hai không còn phase đến hạn → false, không ghi gì (NFR-001).
      //     UniqueConstraintException / ConcurrencyConflictException (lệnh khác vừa đổi chương trình) → false.
      public Task<bool> RunAsync(Guid programId, CancellationToken ct = default);
  }
  // ListPhasesHandler(CurrentCoach, IStudentRepository, IPhaseRepository, PhaseActivation) — chữ ký HandleAsync không đổi;
  //   danh sách có Scheduled StartDate <= today, không có Running, học viên không Ended → RunAsync rồi đọc lại (một lần).
  // GetPhaseHandler(CurrentCoach, IPhaseRepository, PhaseActivation, IClock) — phase đang xem Scheduled và StartDate <= today → RunAsync rồi nạp lại.

  // Infrastructure/Plans/PhaseActivationOptions.cs
  public sealed class PhaseActivationOptions { public const string SectionName = "PhaseActivation"; public bool Enabled { get; set; } = true; public int IntervalMinutes { get; set; } = 15; }
  // Infrastructure/Plans/PhaseActivationWorker.cs — public để acceptance/integration gọi RunOnceAsync
  public sealed class PhaseActivationWorker(IServiceScopeFactory scopes, IOptions<PhaseActivationOptions> options, TimeProvider time,
      ILogger<PhaseActivationWorker> logger) : BackgroundService
  {
      public Task<int> RunOnceAsync(CancellationToken ct = default); // một vòng quét; trả số phase vừa chuyển
  }
  // DI: services.AddSingleton<PhaseActivationWorker>(); services.AddHostedService(sp => sp.GetRequiredService<PhaseActivationWorker>());
  ```
  Config: `PhaseActivation:Enabled` (mặc định `true`; `ApiFactory` và `AcceptanceContext.Settings` đặt `false`), `PhaseActivation:IntervalMinutes` (15).

  Test helpers (Produces cho Task 4):
  ```csharp
  // Domain.Tests/Plans/PhaseScheduleTests.cs — internal static, Task 4 dùng lại trong PhaseEndTests
  internal static class PhaseLifecycleFixtures
  {
      public static readonly Guid ProgramId;
      public static Phase Draft(string name, DateOnly start, int weeks = 4);      // đủ điều kiện phát hành (1 buổi thứ Hai, 1 bài)
      public static Phase Scheduled(string name, DateOnly start, int weeks = 4);  // Draft rồi Publish(today: start − 1 ngày, programHasRunning: false, …)
      public static Phase Running(string name, DateOnly start, int weeks = 4);    // Draft rồi Publish(today: start, programHasRunning: false, …)
  }
  // Application.Tests/Plans/PhaseActivationTests.cs — internal, Task 4 dùng lại trong EndPhaseHandlerTests
  // Đồng hồ / audit giả: dùng FakeClock(DateOnly) và FakeAuditLog (Entries: FakeAuditEntry(Action, EntityType, EntityId, Details, System))
  // của PlanFakes (Task 1) — KHÔNG tạo FixedClock / RecordingAuditLog riêng.
  internal sealed class LifecyclePhaseRepository : IPhaseRepository   // Program: danh sách phase của MỘT chương trình; LockCalls; Get… trả theo Id
  {
      public List<Phase> Program { get; }
      public int LockCalls { get; }
  }
  internal static class LifecyclePhases                               // phase đủ điều kiện phát hành của một Program, dựng bằng Publish
  {
      public static Phase Draft(Program program, string name, DateOnly start, int weeks = 4);
      public static Phase Scheduled(Program program, string name, DateOnly start, int weeks = 4);
      public static Phase Running(Program program, string name, DateOnly start, int weeks = 4);
  }
  // Acceptance/Steps/PhaseActivationSteps.cs không public helper.
  ```

**Owns:** `@BR-f06a-phat-hanh-vong-doi-015`, `@BR-f06a-phat-hanh-vong-doi-016`, `@BR-f06a-phat-hanh-vong-doi-017`, `@BR-f06a-phat-hanh-vong-doi-018` | `@ADR-f06a-phat-hanh-vong-doi-004`, `@ADR-f06a-phat-hanh-vong-doi-005`
Covers NFR: `NFR-f06a-phat-hanh-vong-doi-001` (chạy nhiều lần vẫn một lần chuyển, một dòng lịch sử; ngừng qua nửa đêm vẫn chạy khi đọc lại) và phần "ngày theo giờ Việt Nam" của `NFR-f06a-phat-hanh-vong-doi-004` cho tự chuyển (scenario Outline 23:59 / 00:00).

**Lệch / Giả định (ghi rõ cho reviewer):**
- "Gọi sau publish" (brief) được đặt **trước** `phase.Publish(...)` trong cùng transaction/khoá: chương trình có phase Đã lên lịch quá hẹn mà chưa ai đọc/worker chưa chạy thì phải được chuyển trước, nếu không phase vừa phát hành (bắt đầu hôm nay) sẽ thành Đang chạy và giành chỗ của phase hẹn sớm hơn (sai BR-017). Đúng thứ tự thì phase hẹn sớm hơn thành Đang chạy và lần phát hành bị từ chối 409 `phase.running_exists` nêu tên phase đó (BR-013, OQ-05) — rollback cả việc tự chuyển; lần đọc sau tự chuyển lại. Gọi sau `Publish` không bao giờ đổi gì (phase vừa phát hành hoặc đã Running, hoặc có Running chặn, hoặc chưa tới hẹn). Integration test `BR017_Publish_first_runs_the_overdue_scheduled_phase` khoá thứ tự này.
- `ListPhasesHandler` chỉ gọi `RunAsync` khi **không** có phase Running trong danh sách và học viên không Ended — tránh khoá + truy vấn ở mỗi lần đọc khi phase kế tiếp đang chờ phase trước (BR-016) hay học viên đã nghỉ (BR-018). Kết quả giống tech-design (RunAsync cũng sẽ không đổi gì), chỉ rẻ hơn.
- `Phase.Activate` kiểm `newStart ∈ {today, StartDate}` ngay từ task này (ADR-004, chữ ký tech-design); tag `@BR-f06a-phat-hanh-vong-doi-025` cho dòng kiểm đó do Task 4 gắn (Task 4 own BR-025).
- Activation-on-read làm GET ghi DB → integration test F05 đang `SetStatusAsync(…, "Scheduled")` với ngày bắt đầu trong quá khứ sẽ thấy phase thành Running khi đọc lại. Reviewer đã rà: `PhaseOverlapApiTests`, `PhaseCloneApiTests`, `PhaseSearchApiTests` chỉ kiểm `phase.overlaps`/số phase/`Ended` (không đổi); riêng `PhaseDeleteTests.BR030_Only_draft_phases_can_be_deleted` đọc lại `Status` bằng GET chi tiết → Task 3 Step 11 đổi ngày bắt đầu sang 07/01/2030. Step 11 chạy lại cả thư mục `Plans` để chứng minh.
- Worker không chạy trong acceptance/integration (`PhaseActivation:Enabled=false`); test gọi `RunOnceAsync` trực tiếp, riêng `PhaseActivationWorkerTests` tự dựng worker với `FakeTimeProvider` + `Enabled=true`.
- `PhaseActivationWorker.RunOnceAsync` quét **mọi** chương trình trong DB dùng chung của integration — test chỉ kiểm phase của mình, không kiểm số trả về.

Ghi chú bind step (regex neo `^…$`; đã `grep` `Steps/*.cs` — các câu dưới chưa có binding nào):

| Step trong living doc (Rule) | Binding |
|---|---|
| `coach "Coach Duobexiuuu" đã đăng nhập` / `hôm nay là "dd/MM/yyyy" theo giờ Việt Nam` (Background) | sẵn có / Task 1 (Task 1 chốt giờ trong ngày — xem Consumes) |
| `học viên "…" có phase "…" đã lên lịch bắt đầu "…" và không có phase nào đang chạy` (015, 018, NFR-001) | Task 1 (Given dùng chung — PhaseStateSeeder) |
| `học viên "…" có phase "…" đã lên lịch bắt đầu "…"` / `… bắt đầu "…", N tuần` / `học viên đó có phase "…" đã lên lịch bắt đầu "…"` (016, 017) | Task 1 |
| `học viên "…" có phase "…" đang chạy từ "…", N tuần` (016) | Task 1 |
| `học viên đó không có phase nào đang chạy` (017) | Task 1 |
| `học viên đó đã kết thúc coaching` (018) | sẵn có `PhaseDraftSteps.ThatStudentEnded` |
| `học viên đó đang tạm dừng coaching` (018) | sẵn có `FoodInMenuSteps` |
| `thời điểm hiện tại là "dd/MM/yyyy HH:mm" theo giờ Việt Nam` (015–018, NFR-001) | Task 1 (MoveClockToAsync + coach GET danh sách phase) |
| `phase "…" đang chạy` / `phase "…" vẫn đã lên lịch` / `phase "…" vẫn đang chạy` (015–018) | Task 1 |
| `lịch sử của phase "…" có đúng một dòng "Đã lên lịch → Đang chạy"` (NFR-001) | Task 1 (lịch sử) |
| `hệ thống không hoạt động từ "dd/MM/yyyy HH:mm" đến "dd/MM/yyyy HH:mm" theo giờ Việt Nam` (015) | **mới** `PhaseActivationSteps.SystemDown` |
| `coach đổi ngày bắt đầu của phase "…" thành "dd/MM/yyyy"` (015, 032) | **Task 5** `PhaseEditLifecycleSteps.ChangeStart` — Task 3 KHÔNG bind; scenario BR-015 "Đổi ngày… về hôm nay" thiếu step tới Task 5 |
| `cơ chế tự chuyển trạng thái chạy hai lần liên tiếp` (NFR-001) | **mới** `PhaseActivationSteps.RunTwice` |

- [ ] **Step 0: Kiểm các chữ ký Task 1 mà task này dùng**

Run (Git Bash, từ root repo):
```bash
grep -n "record PhaseTransition" backend/src/Coaching.Domain/Plans/PhaseTransition.cs
grep -n "public PhaseTransition Publish(DateOnly today, bool programHasRunning, bool startToday)" backend/src/Coaching.Domain/Plans/Phase.cs
grep -n "LockProgramAsync\|ListInProgramForUpdateAsync" backend/src/Coaching.Domain/Plans/IPhaseRepository.cs
grep -n "RecordSystem" backend/src/Coaching.Application/Abstractions/IAuditLog.cs
grep -n "Activated\|public static void Record\|public static void RecordSystem" backend/src/Coaching.Application/Plans/PhaseAudit.cs
grep -n "ListInProgramForUpdateAsync\|\.Publish(" backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs
grep -n "IX_Phases_Status_StartDate" database/changelog/v0.9.0/scripts/0001-phase-lifecycle.sql
```
Expected: mỗi lệnh in ít nhất một dòng. Thiếu dòng nào → dừng, báo lệch hợp đồng với Task 1 (không tự tạo thay Task 1).

- [ ] **Step 1: Viết Domain test cho `PhaseSchedule.NextToActivate` và `Phase.Activate` (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseScheduleTests.cs` (tạo mới):
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>
/// Phase của MỘT chương trình ở các trạng thái F06a, dựng bằng method nghiệp vụ (không set trạng thái từ ngoài). Task 4 dùng lại.
/// Phase đủ điều kiện phát hành: một buổi "Push" xếp thứ Hai (Weekday 0) có một bài.
/// </summary>
internal static class PhaseLifecycleFixtures
{
    public static readonly Guid ProgramId = Guid.NewGuid();

    private static readonly Guid CoachId = Guid.NewGuid();
    private static readonly Guid StudentId = Guid.NewGuid();
    private static readonly Guid BenchId = Guid.NewGuid();
    private static readonly ExerciseSnapshot Bench = new("Bench press", "Ngực", "Barbell", null);

    public static Phase Draft(string name, DateOnly start, int weeks = 4)
    {
        var phase = Phase.CreateDraft(ProgramId, CoachId, StudentId, new PhaseInfo(name, start, weeks, 1, null, null));
        phase.ReplaceSessions(
            [new SessionDraft(null, "Push", "PUSH", null, null, null, 0,
                [new SessionExerciseDraft(null, BenchId, 3, "8-10", null, null, null, null)])],
            id => id == BenchId ? Bench : null, _ => PlanDose.Default);
        return phase;
    }

    /// <summary>
    /// Phát hành hôm trước ngày bắt đầu → Đã lên lịch (BR-014) với ngày hẹn = start. (Phát hành "vào ngày bắt đầu" khi còn phase chạy bị
    /// từ chối — BR-013, OQ-05 — nên không dựng Đã lên lịch theo cách đó.)
    /// </summary>
    public static Phase Scheduled(string name, DateOnly start, int weeks = 4)
    {
        var phase = Draft(name, start, weeks);
        phase.Publish(start.AddDays(-1), programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        return phase;
    }

    /// <summary>Phát hành "vào ngày bắt đầu" khi chương trình chưa có phase chạy → Đang chạy (BR-012) từ start.</summary>
    public static Phase Running(string name, DateOnly start, int weeks = 4)
    {
        var phase = Draft(name, start, weeks);
        phase.Publish(start, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Running, phase.Status);
        return phase;
    }
}

public sealed class PhaseScheduleTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-004: chương trình không có phase chạy, phase Đã lên lịch tới đúng
    // ngày bắt đầu (giờ VN do IClock quyết định — ở đây là tham số today) thì được chọn; trước ngày đó thì không
    [Fact]
    public void BR015_Scheduled_phase_is_next_from_its_start_date()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        Assert.Null(PhaseSchedule.NextToActivate([phase3], D(12, 7)));
        Assert.Same(phase3, PhaseSchedule.NextToActivate([phase3], D(12, 8)));
        Assert.Same(phase3, PhaseSchedule.NextToActivate([phase3], D(12, 10)));
    }

    // @BR-f06a-phat-hanh-vong-doi-016: có phase Đang chạy thì không phase nào được chọn, kể cả đã quá ngày hẹn
    [Fact]
    public void BR016_Running_phase_blocks_every_scheduled_phase()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        Assert.Null(PhaseSchedule.NextToActivate([phase2, phase3], D(12, 8)));
        Assert.Null(PhaseSchedule.NextToActivate([phase3, phase2], D(12, 20)));
    }

    // @BR-f06a-phat-hanh-vong-doi-017: nhiều phase đến hạn → chỉ phase hẹn sớm nhất; cùng ngày hẹn → theo Id (ổn định)
    [Fact]
    public void BR017_Only_the_earliest_due_phase_is_next()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(11, 25), weeks: 1);
        var phase4 = PhaseLifecycleFixtures.Scheduled("Phase 4", D(12, 2));

        Assert.Same(phase3, PhaseSchedule.NextToActivate([phase4, phase3], D(12, 4)));

        var a = PhaseLifecycleFixtures.Scheduled("A", D(12, 2));
        var b = PhaseLifecycleFixtures.Scheduled("B", D(12, 2));
        var expected = new[] { a, b }.OrderBy(p => p.Id).First();
        Assert.Same(expected, PhaseSchedule.NextToActivate([b, a], D(12, 4)));
    }

    // @ADR-f06a-phat-hanh-vong-doi-004: phase Nháp không bao giờ tự chạy, dù ngày bắt đầu đã qua
    [Fact]
    public void ADR004_Draft_phase_is_never_next()
    {
        var draft = PhaseLifecycleFixtures.Draft("Nháp", D(11, 2));

        Assert.Null(PhaseSchedule.NextToActivate([draft], D(12, 4)));
        Assert.Null(PhaseSchedule.NextToActivate([], D(12, 4)));
    }

    // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-001: Scheduled → Running, giữ ngày hẹn khi newStart = StartDate;
    // trả PhaseTransition để ghi lịch sử
    [Fact]
    public void BR015_Activate_moves_a_due_scheduled_phase_to_running()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        var transition = phase3.Activate(D(12, 8), D(12, 8));

        Assert.Equal(PhaseStatus.Running, phase3.Status);
        Assert.Equal(D(12, 8), phase3.StartDate);
        Assert.Equal(new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Running, D(12, 8), null), transition);
    }

    // @ADR-f06a-phat-hanh-vong-doi-004: newStart = hôm nay → ngày bắt đầu dời về hôm nay, ngày kết thúc dự kiến tính lại theo số tuần
    // (4 tuần từ 10/12/2026 → 06/01/2027)
    [Fact]
    public void ADR004_Activate_from_today_moves_the_start_date()
    {
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        var transition = phase3.Activate(D(12, 10), D(12, 10));

        Assert.Equal((PhaseStatus.Running, D(12, 10), new DateOnly(2027, 1, 6)), (phase3.Status, phase3.StartDate, phase3.EndDate));
        Assert.Equal(D(12, 10), transition.StartDate);
    }

    // @ADR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-004: chỉ phase Đã lên lịch đã tới hẹn chuyển được; ngày bắt đầu
    // mới chỉ là hôm nay hoặc ngày hẹn. Lỗi → phase giữ nguyên.
    [Fact]
    public void ADR004_Activate_rejects_wrong_state_early_date_and_other_start()
    {
        var draft = PhaseLifecycleFixtures.Draft("Nháp", D(12, 1));
        Assert.Equal("phase.activate_not_scheduled", ErrorOf(() => draft.Activate(D(12, 4), D(12, 4))));
        Assert.Equal(PhaseStatus.Draft, draft.Status);

        var running = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        Assert.Equal("phase.activate_not_scheduled", ErrorOf(() => running.Activate(D(12, 4), D(12, 4))));

        var early = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        Assert.Equal("phase.activate_not_due", ErrorOf(() => early.Activate(D(12, 7), D(12, 7))));
        Assert.Equal((PhaseStatus.Scheduled, D(12, 8)), (early.Status, early.StartDate));

        Assert.Equal("phase.next_start_invalid", ErrorOf(() => early.Activate(D(12, 10), D(12, 9))));
        Assert.Equal((PhaseStatus.Scheduled, D(12, 8)), (early.Status, early.StartDate));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseScheduleTests"`
Expected: FAIL — lỗi biên dịch `PhaseSchedule` không tồn tại, `Phase` không có `Activate`.

- [ ] **Step 2: Hiện thực `Phase.Activate` và `PhaseSchedule` (xanh)**

`backend/src/Coaching.Domain/Plans/Phase.cs` — chèn ngay **trước** khối summary của `SessionOn` (anchor: dòng `    /// <summary>@BR-f05a-phase-buoi-tap-013: lịch tuần mẫu áp y hệt mọi tuần — ngày trong phase có buổi xếp vào thứ của ngày đó.</summary>`):
```csharp
    /// <summary>
    /// @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-004: Đã lên lịch → Đang chạy khi đã
    /// tới ngày hẹn. <paramref name="newStart"/> = ngày bắt đầu thật: ngày hẹn (tự chuyển) hoặc hôm nay (kết thúc phase trước, Task 4).
    /// Bất biến liên phase (không phase nào khác đang chạy, phase sớm nhất trước — BR-016, 017) do <see cref="PhaseSchedule"/> và handler
    /// giữ dưới khoá chương trình. Kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên.
    /// </summary>
    public PhaseTransition Activate(DateOnly today, DateOnly newStart)
    {
        if (Status != PhaseStatus.Scheduled)
            throw new DomainException("phase.activate_not_scheduled", "Chỉ phase đã lên lịch mới chuyển sang đang chạy.");
        if (StartDate > today)
            throw new DomainException("phase.activate_not_due", "Phase chưa tới ngày bắt đầu.");
        // @ADR-f06a-phat-hanh-vong-doi-004: ngày bắt đầu thật chỉ là hôm nay hoặc ngày đã hẹn
        if (newStart != today && newStart != StartDate)
            throw new DomainException(PhaseStateCodes.NextStartInvalid,
                "Ngày bắt đầu phase kế tiếp chỉ có thể là hôm nay hoặc ngày đã hẹn.");

        StartDate = newStart;
        Status = PhaseStatus.Running;
        return new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Running, StartDate, null);
    }

```

`backend/src/Coaching.Domain/Plans/PhaseSchedule.cs` (tạo mới):
```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-004: quy tắc DUY NHẤT chọn phase tự chạy — dùng chung cho worker, đọc danh sách/chi tiết, phát hành,
/// kết thúc và lưu phase Đã lên lịch, nên kết quả không phụ thuộc đường nào chạy trước.
/// </summary>
public static class PhaseSchedule
{
    /// <summary>
    /// Phase sẽ chuyển Đã lên lịch → Đang chạy hôm nay trong chương trình có <paramref name="programPhases"/> (mọi phase của MỘT chương
    /// trình, kể cả thay đổi chưa lưu). null khi không có.
    /// </summary>
    public static Phase? NextToActivate(IReadOnlyList<Phase> programPhases, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(programPhases);

        // @BR-f06a-phat-hanh-vong-doi-016: chương trình đang có phase chạy → không phase nào tự chạy, kể cả đã quá hẹn
        if (programPhases.Any(p => p.Status == PhaseStatus.Running))
            return null;

        // @BR-f06a-phat-hanh-vong-doi-015 @BR-f06a-phat-hanh-vong-doi-017: phase Đã lên lịch đã tới hẹn, hẹn sớm nhất (rồi theo Id) —
        // các phase đến hạn khác giữ Đã lên lịch
        return programPhases
            .Where(p => p.Status == PhaseStatus.Scheduled && p.StartDate <= today)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .FirstOrDefault();
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseScheduleTests"`
Expected: PASS (7 test).

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS toàn bộ (không hồi quy Domain).

- [ ] **Step 3: Thêm truy vấn worker + nạp chương trình không lọc coach (repo + fake)**

`backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` — chèn ngay trước `    void Add(Phase p);`:
```csharp
    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-005: chương trình có phase Đã lên lịch với ngày bắt đầu &lt;= <paramref name="today"/> (theo
    /// IX_Phases_Status_StartDate). KHÔNG lọc coach — chỉ worker tự chuyển (Hệ thống) được gọi, không lộ ra endpoint.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListProgramsWithDueScheduledAsync(DateOnly today, CancellationToken ct = default);

```

`backend/src/Coaching.Domain/Plans/IProgramRepository.cs` — chèn ngay trước `    void Add(Program p);`:
```csharp
    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-004: chương trình theo Id, KHÔNG lọc coach — chỉ PhaseActivation.RunAsync (Hệ thống) dùng để biết
    /// học viên + coach của chương trình; không lộ ra endpoint.
    /// </summary>
    Task<Program?> GetAsync(Guid programId, CancellationToken ct = default);

```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — chèn ngay trước `    public void Add(Phase p) => db.Phases.Add(p);`:
```csharp
    // @ADR-f06a-phat-hanh-vong-doi-005: một SELECT DISTINCT theo IX_Phases_Status_StartDate (INCLUDE ProgramId), không lọc coach
    public async Task<IReadOnlyList<Guid>> ListProgramsWithDueScheduledAsync(DateOnly today, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.Status == PhaseStatus.Scheduled && p.StartDate <= today)
            .Select(p => p.ProgramId)
            .Distinct()
            .ToListAsync(ct);

```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/ProgramRepository.cs` — chèn ngay trước `    public void Add(Program p) => db.Programs.Add(p);`:
```csharp
    // @ADR-f06a-phat-hanh-vong-doi-004: theo khoá chính, không lọc coach (chỉ cho Hệ thống — PhaseActivation.RunAsync)
    public Task<Program?> GetAsync(Guid programId, CancellationToken ct = default) =>
        db.Programs.AsNoTracking().SingleOrDefaultAsync(p => p.Id == programId, ct);

```

`backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` — fake phải cài đủ interface:
- trong `FakePhaseRepository`, chèn ngay trước `    public void Add(Phase p) => Added.Add(p);`:
```csharp
    public Task<IReadOnlyList<Guid>> ListProgramsWithDueScheduledAsync(DateOnly today, CancellationToken ct = default) =>
        throw new NotImplementedException();

```
- trong `FakeProgramRepository`, chèn ngay trước `    public void Add(Program p) => Programs.Add(p);`:
```csharp
    public Task<Program?> GetAsync(Guid programId, CancellationToken ct = default) =>
        Task.FromResult(Programs.SingleOrDefault(p => p.Id == programId));

```

Run: `dotnet build backend/Coaching.slnx`
Expected: Build succeeded, 0 error (mọi cài đặt `IPhaseRepository`/`IProgramRepository` — `PhaseRepository`, `ProgramRepository`, fake — đều có method mới).

- [ ] **Step 4: Viết Application test cho `PhaseActivation` (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/PhaseActivationTests.cs` (tạo mới — kho phase riêng cho vòng đời `LifecyclePhaseRepository` (mô phỏng identity resolution của EF, khác `FakePhaseRepository`) + `LifecyclePhases`; đồng hồ/audit dùng `FakeClock`/`FakeAuditLog` của Task 1; Task 4 dùng lại):
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

// Đồng hồ và audit giả dùng FakeClock / FakeAuditLog của PlanFakes (Task 1) — KHÔNG khai báo fake riêng (một bộ fake cho cả F06a).

/// <summary>
/// Kho phase của MỘT chương trình (<see cref="Program"/>): Get…/ListInProgramForUpdateAsync trả đúng các object trong danh sách
/// (giống identity resolution của EF — thay đổi trong bộ nhớ thấy ngay). <see cref="LockCalls"/> đếm số lần khoá chương trình.
/// </summary>
internal sealed class LifecyclePhaseRepository : IPhaseRepository
{
    public List<Phase> Program { get; } = [];

    public int LockCalls { get; private set; }

    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        Task.FromResult(Program.SingleOrDefault(p => p.Id == id && p.CoachId == coachId));

    public Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default) =>
        GetAsync(id, coachId, ct);

    public Task LockProgramAsync(Guid programId, CancellationToken ct = default)
    {
        LockCalls++;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(Program.Where(p => p.ProgramId == programId).ToList());

    public Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(Program.Where(p => p.StudentId == studentId && p.CoachId == coachId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name).ToList());

    public Task<IReadOnlyList<Phase>> ListPublishedInProgramAsync(Guid programId, Guid exceptPhaseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Phase>>(Program.Where(p => p.ProgramId == programId && p.Id != exceptPhaseId
            && p.Status is PhaseStatus.Scheduled or PhaseStatus.Running).ToList());

    public Task<IReadOnlyList<Guid>> ListProgramsWithDueScheduledAsync(DateOnly today, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(Program.Where(p => p.Status == PhaseStatus.Scheduled && p.StartDate <= today)
            .Select(p => p.ProgramId).Distinct().ToList());

    public Task<byte[]?> GetVersionAsync(Guid id, Guid coachId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<IReadOnlyList<Phase>> ListByCoachAsync(Guid coachId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<bool> UsesExerciseAsync(Guid exerciseId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<bool> UsesFoodAsync(Guid foodId, CancellationToken ct = default) => throw new NotImplementedException();

    public void Add(Phase p) => Program.Add(p);

    public void Remove(Phase p) => Program.Remove(p);
}

/// <summary>Phase đủ điều kiện phát hành (1 buổi thứ Hai, 1 bài) của chương trình <paramref name="program"/>, dựng bằng method nghiệp vụ.</summary>
internal static class LifecyclePhases
{
    private static readonly Guid BenchId = Guid.NewGuid();

    public static Phase Draft(Program program, string name, DateOnly start, int weeks = 4)
    {
        var phase = Phase.CreateDraft(program.Id, program.CoachId, program.StudentId, new PhaseInfo(name, start, weeks, 1, null, null));
        phase.ReplaceSessions(
            [new SessionDraft(null, "Push", "PUSH", null, null, null, 0,
                [new SessionExerciseDraft(null, BenchId, 3, "8-10", null, null, null, null)])],
            id => id == BenchId ? new ExerciseSnapshot("Bench press", "Ngực", "Barbell", null) : null, _ => PlanDose.Default);
        return phase;
    }

    /// <summary>Phát hành hôm trước ngày bắt đầu → Đã lên lịch (BR-014) với ngày hẹn = start (BR-013 cấm "vào ngày bắt đầu" khi còn phase chạy).</summary>
    public static Phase Scheduled(Program program, string name, DateOnly start, int weeks = 4)
    {
        var phase = Draft(program, name, start, weeks);
        phase.Publish(start.AddDays(-1), programHasRunning: false, startToday: false);
        return phase;
    }

    public static Phase Running(Program program, string name, DateOnly start, int weeks = 4)
    {
        var phase = Draft(program, name, start, weeks);
        phase.Publish(start, programHasRunning: false, startToday: false);
        return phase;
    }
}

public sealed class PhaseActivationTests
{
    private static readonly DateOnly Dec8 = new(2026, 12, 8);

    private readonly Guid _coachId = Guid.NewGuid();
    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Student _student;
    private readonly Program _program;

    public PhaseActivationTests()
    {
        _student = PlanFakes.Student(_coachId, "Hoàng Minh Đức");
        _students.Students.Add(_student);
        _program = Program.Create(_coachId, _student.Id);
        _programs.Programs.Add(_program);
    }

    private PhaseActivation Activation(DateOnly today) =>
        new(new FakeClock(today), _unitOfWork, _programs, _students, _phases, _audit);

    private Phase Add(Phase phase)
    {
        _phases.Program.Add(phase);
        return phase;
    }

    // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-004 @ADR-f06a-phat-hanh-vong-doi-007: tới ngày hẹn → Đang chạy, giữ ngày
    // hẹn, đúng một dòng "phase.activated" do Hệ thống, khoá chương trình rồi mới lưu
    [Fact]
    public async Task BR015_RunAsync_activates_the_due_phase_as_system()
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));

        Assert.False(await Activation(Dec8.AddDays(-1)).RunAsync(_program.Id));
        Assert.Equal(PhaseStatus.Scheduled, phase3.Status);

        Assert.True(await Activation(Dec8).RunAsync(_program.Id));

        Assert.Equal((PhaseStatus.Running, Dec8), (phase3.Status, phase3.StartDate));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(("phase.activated", phase3.Id.ToString(), true), (entry.Action, entry.EntityId, entry.System));
        Assert.Equal(1, _unitOfWork.SaveCount);
        Assert.Equal(2, _phases.LockCalls);
    }

    // NFR-f06a-phat-hanh-vong-doi-001: chạy lần hai (worker + đọc, hay worker lặp) → không còn phase đến hạn → không chuyển, không ghi
    [Fact]
    public async Task NFR001_Running_twice_activates_once()
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));
        var activation = Activation(Dec8);

        Assert.True(await activation.RunAsync(_program.Id));
        Assert.False(await activation.RunAsync(_program.Id));

        Assert.Equal(PhaseStatus.Running, phase3.Status);
        Assert.Single(_audit.Entries);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    // @BR-f06a-phat-hanh-vong-doi-016 @BR-f06a-phat-hanh-vong-doi-017: phase chạy chặn mọi phase hẹn; không có phase chạy → chỉ phase
    // hẹn sớm nhất chạy
    [Fact]
    public async Task BR016_BR017_Running_blocks_and_only_the_earliest_runs()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", new DateOnly(2026, 11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));

        Assert.False(await Activation(Dec8).RunAsync(_program.Id));
        Assert.Equal((PhaseStatus.Running, PhaseStatus.Scheduled), (phase2.Status, phase3.Status));
        Assert.Empty(_audit.Entries);

        _phases.Program.Remove(phase2);
        var phase4 = Add(LifecyclePhases.Scheduled(_program, "Phase 4", Dec8.AddDays(1)));

        Assert.True(await Activation(Dec8.AddDays(2)).RunAsync(_program.Id));
        Assert.Equal((PhaseStatus.Running, PhaseStatus.Scheduled), (phase3.Status, phase4.Status));
    }

    // @BR-f06a-phat-hanh-vong-doi-018: học viên đã kết thúc coaching → không tự chạy; tạm dừng → vẫn chạy
    [Theory]
    [InlineData(CoachingStatus.Ended, PhaseStatus.Scheduled)]
    [InlineData(CoachingStatus.Paused, PhaseStatus.Running)]
    public async Task BR018_Coaching_status_decides_whether_the_phase_runs(CoachingStatus coaching, PhaseStatus expected)
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));
        _student.ChangeCoachingStatus(coaching, "Kiểm thử", Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        await Activation(Dec8).RunAsync(_program.Id);

        Assert.Equal(expected, phase3.Status);
        Assert.Equal(expected == PhaseStatus.Running ? 1 : 0, _audit.Entries.Count);
    }

    // @ADR-f06a-phat-hanh-vong-doi-004: lối vào (a) — áp lên danh sách đã nạp của lệnh gọi, KHÔNG tự khoá / lưu
    [Fact]
    public void ADR004_ActivateDue_works_on_loaded_phases_without_saving()
    {
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));
        var activation = Activation(Dec8);

        Assert.Null(activation.ActivateDue(_phases.Program, Dec8, CoachingStatus.Ended));
        Assert.Same(phase3, activation.ActivateDue(_phases.Program, Dec8, CoachingStatus.Active));

        Assert.Equal(PhaseStatus.Running, phase3.Status);
        Assert.Equal((0, 0), (_unitOfWork.SaveCount, _phases.LockCalls));
        Assert.True(Assert.Single(_audit.Entries).System);
    }

    // @ADR-f06a-phat-hanh-vong-doi-005 NFR-f06a-phat-hanh-vong-doi-002: lệnh khác vừa đưa một phase lên Running (UX_Phases_ProgramId_Running)
    // hoặc vừa lưu phase → lần tự chuyển này bỏ qua (false), không ném ra đường đọc / worker
    [Theory]
    [InlineData("unique")]
    [InlineData("rowversion")]
    public async Task ADR005_Write_conflicts_are_ignored(string conflict)
    {
        Add(LifecyclePhases.Scheduled(_program, "Phase 3", Dec8));
        _unitOfWork.Throw = conflict == "unique"
            ? new UniqueConstraintException(new InvalidOperationException("2601"))
            : new ConcurrencyConflictException(new InvalidOperationException("rowversion"));

        Assert.False(await Activation(Dec8).RunAsync(_program.Id));
    }

    // @ADR-f06a-phat-hanh-vong-doi-005: chương trình không còn (worker quét xong thì bị xoá) → false, không khoá
    [Fact]
    public async Task ADR005_Missing_program_is_ignored()
    {
        Assert.False(await Activation(Dec8).RunAsync(Guid.NewGuid()));
        Assert.Equal(0, _phases.LockCalls);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PhaseActivationTests"`
Expected: FAIL — lỗi biên dịch `PhaseActivation` không tồn tại.

- [ ] **Step 5: Hiện thực `PhaseActivation` + đăng ký DI (xanh)**

`backend/src/Coaching.Application/Plans/PhaseActivation.cs` (tạo mới):
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-004 @ADR-f06a-phat-hanh-vong-doi-005: tự chuyển Đã lên lịch → Đang chạy. Hai lối vào cùng gọi
/// <see cref="PhaseSchedule.NextToActivate"/>: (a) <see cref="ActivateDue"/> trong transaction + khoá của lệnh gọi; (b)
/// <see cref="RunAsync"/> tự mở transaction + khoá (worker, đọc danh sách/chi tiết). "Hôm nay" luôn là IClock.Today (giờ Việt Nam —
/// NFR-f06a-phat-hanh-vong-doi-004).
/// </summary>
public sealed class PhaseActivation(
    IClock clock,
    IUnitOfWork unitOfWork,
    IProgramRepository programs,
    IStudentRepository students,
    IPhaseRepository phases,
    IAuditLog audit)
{
    /// <summary>
    /// Lối vào (a): chuyển phase đến hạn trong <paramref name="programPhases"/> (đã nạp, sau khoá của lệnh gọi; thấy cả thay đổi chưa
    /// lưu). Ghi "phase.activated" do Hệ thống. Không lưu — lệnh gọi SaveChanges. null = không phase nào chuyển.
    /// </summary>
    public Phase? ActivateDue(IReadOnlyList<Phase> programPhases, DateOnly today, CoachingStatus coachingStatus)
    {
        // @BR-f06a-phat-hanh-vong-doi-018: học viên đã kết thúc coaching → phase Đã lên lịch không tự chạy; Tạm dừng vẫn chạy
        if (coachingStatus == CoachingStatus.Ended)
            return null;

        // @BR-f06a-phat-hanh-vong-doi-015 @BR-f06a-phat-hanh-vong-doi-016 @BR-f06a-phat-hanh-vong-doi-017
        if (PhaseSchedule.NextToActivate(programPhases, today) is not { } next)
            return null;

        var transition = next.Activate(today, next.StartDate); // tự chuyển giữ ngày đã hẹn
        PhaseAudit.RecordSystem(audit, PhaseAudit.Activated, next, transition); // @ADR-f06a-phat-hanh-vong-doi-007
        return next;
    }

    /// <summary>
    /// Lối vào (b): transaction riêng → khoá chương trình → nạp phase của chương trình → <see cref="ActivateDue"/> → lưu. true = vừa
    /// chuyển một phase. NFR-f06a-phat-hanh-vong-doi-001: lần chạy lặp/đồng thời chờ khoá rồi thấy không còn phase đến hạn → false,
    /// không ghi lịch sử lần hai.
    /// </summary>
    public async Task<bool> RunAsync(Guid programId, CancellationToken ct = default)
    {
        try
        {
            // mọi bước nạp nằm TRONG delegate: execution strategy có thể chạy lại sau ChangeTracker.Clear()
            var result = await unitOfWork.ExecuteInTransactionAsync<bool>(async token =>
            {
                if (await programs.GetAsync(programId, token) is not { } program)
                    return false;
                if (await students.GetAsync(program.StudentId, program.CoachId, token) is not { } student)
                    return false;

                await phases.LockProgramAsync(program.Id, token); // @ADR-f06a-phat-hanh-vong-doi-003
                var programPhases = await phases.ListInProgramForUpdateAsync(program.Id, token);
                if (ActivateDue(programPhases, clock.Today, student.CoachingStatus) is null)
                    return false;

                await unitOfWork.SaveChangesAsync(token);
                return true;
            }, ct);
            return result.IsSuccess && result.Value;
        }
        catch (Exception ex) when (ex is UniqueConstraintException or ConcurrencyConflictException)
        {
            // NFR-f06a-phat-hanh-vong-doi-002: lệnh khác vừa đổi chương trình (UX_Phases_ProgramId_Running / rowversion) — bỏ lượt này,
            // lần đọc/vòng worker sau tính lại
            return false;
        }
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — chèn ngay sau dòng `        services.AddScoped<ListPhasesHandler>();`:
```csharp
        services.AddScoped<PhaseActivation>(); // @ADR-f06a-phat-hanh-vong-doi-004 @ADR-f06a-phat-hanh-vong-doi-005
```
(file đã có `using Coaching.Application.Plans;` ở dòng 10 — không thêm using.)

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PhaseActivationTests"`
Expected: PASS (9 test case: 5 Fact + 2 Theory × 2).

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS toàn bộ.

- [ ] **Step 6: Viết integration test tự chuyển khi đọc + trước khi phát hành (đỏ)**

`backend/tests/Coaching.Api.IntegrationTests/ApiFactory.cs` — trong `ConfigureWebHost`, chèn ngay sau dòng `        builder.UseSetting("Seed:FoodLibrary", "false");`:
```csharp
        // @ADR-f06a-phat-hanh-vong-doi-005: worker tự chuyển không chạy nền trong test (test gọi RunOnceAsync / dựng worker riêng)
        builder.UseSetting("PhaseActivation:Enabled", "false");
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseActivationApiTests.cs` (tạo mới — ngày tính theo `IClock.Today` thật của host, không cố định):
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-005: tự chuyển Đã lên lịch → Đang chạy khi coach đọc danh sách / chi tiết, và trước khi phát hành.
/// Trạng thái dựng bằng SQL (PhaseRequests.SetStatusAsync) — tạo hết phase nháp TRƯỚC rồi mới đổi trạng thái (tránh 409 chồng ngày).
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseActivationApiTests(ApiFactory factory)
{
    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    private static async Task<PhaseDetailDto> DraftAsync(HttpClient admin, Guid studentId, string name, DateOnly start, int weeks = 4) =>
        await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command(name, start, weeks));

    private Task<int> ActivatedBySystemAsync(Guid phaseId) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()} AND [Action] = 'phase.activated' AND [ActorUserId] IS NULL");

    private static async Task<string> StatusInListAsync(HttpClient admin, Guid studentId, Guid phaseId) =>
        (await PhaseRequests.ListAsync(admin, studentId)).Single(p => p.Id == phaseId).Status;

    // @BR-f06a-phat-hanh-vong-doi-015 NFR-f06a-phat-hanh-vong-doi-001: mở màn Giáo án lúc phase đã tới hẹn → Đang chạy, giữ ngày hẹn,
    // đúng một dòng lịch sử do Hệ thống dù đọc lại nhiều lần
    [Fact]
    public async Task BR015_Listing_runs_the_due_phase_once_as_system()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today);
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");

        Assert.Equal("Running", await StatusInListAsync(admin, student.Id, phase3.Id));
        Assert.Equal("Running", await StatusInListAsync(admin, student.Id, phase3.Id));

        Assert.Equal(Today, (await PhaseRequests.GetAsync(admin, phase3.Id)).StartDate);
        Assert.Equal(1, await ActivatedBySystemAsync(phase3.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-005: mở thẳng phase (chi tiết) đã quá hẹn → Đang chạy; phase hẹn ngày
    // mai vẫn Đã lên lịch
    [Fact]
    public async Task BR015_Opening_a_due_phase_runs_it_and_a_future_one_waits()
    {
        var admin = await factory.AdminClientAsync();
        var waiting = await StudentRequests.CreateAsync(admin);
        var due = await StudentRequests.CreateAsync(admin);
        var tomorrow = await DraftAsync(admin, waiting.Id, "Phase ngày mai", Today.AddDays(1));
        var overdue = await DraftAsync(admin, due.Id, "Phase quá hẹn", Today.AddDays(-2));
        await PhaseRequests.SetStatusAsync(factory, tomorrow.Id, "Scheduled");
        await PhaseRequests.SetStatusAsync(factory, overdue.Id, "Scheduled");

        var opened = await PhaseRequests.GetAsync(admin, overdue.Id);
        Assert.Equal(("Running", Today.AddDays(-2)), (opened.Status, opened.StartDate));

        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, tomorrow.Id)).Status);
        Assert.Equal("Scheduled", await StatusInListAsync(admin, waiting.Id, tomorrow.Id));
        Assert.Equal(0, await ActivatedBySystemAsync(tomorrow.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-016 @BR-f06a-phat-hanh-vong-doi-021: phase trước còn chạy (kể cả đã qua ngày kết thúc dự kiến) →
    // phase kế tiếp đã tới hẹn vẫn chờ
    [Fact]
    public async Task BR016_Running_phase_keeps_the_next_one_waiting()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-14), weeks: 2); // hết dự kiến hôm qua
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today);
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");

        var list = await PhaseRequests.ListAsync(admin, student.Id);

        Assert.Equal(new[] { ("Phase 2", "Running"), ("Phase 3", "Scheduled") }, list.Select(p => (p.Name, p.Status)));
        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, phase3.Id)).Status);
        Assert.Equal(0, await ActivatedBySystemAsync(phase3.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-017: hai phase cùng quá hẹn → chỉ phase hẹn sớm nhất chạy
    [Fact]
    public async Task BR017_Only_the_earliest_due_phase_runs()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-9), weeks: 1);
        var phase4 = await DraftAsync(admin, student.Id, "Phase 4", Today.AddDays(-2));
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        await PhaseRequests.SetStatusAsync(factory, phase4.Id, "Scheduled");

        var list = await PhaseRequests.ListAsync(admin, student.Id);

        Assert.Equal(new[] { ("Phase 3", "Running"), ("Phase 4", "Scheduled") }, list.Select(p => (p.Name, p.Status)));
    }

    // @BR-f06a-phat-hanh-vong-doi-018: học viên đã kết thúc coaching → phase hẹn không tự chạy; tạm dừng → vẫn chạy
    [Theory]
    [InlineData("Ended", "Scheduled")]
    [InlineData("Paused", "Running")]
    public async Task BR018_Coaching_status_decides_whether_the_phase_runs(string coaching, string expected)
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today);
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, coaching);

        Assert.Equal(expected, await StatusInListAsync(admin, student.Id, phase3.Id));
        Assert.Equal(expected, (await PhaseRequests.GetAsync(admin, phase3.Id)).Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-017 @ADR-f06a-phat-hanh-vong-doi-004: chưa ai mở màn từ lúc phase 3 tới hẹn, coach phát hành phase 4
    // bắt đầu hôm nay → phase 3 (hẹn sớm hơn) chạy trước trong cùng lần phát hành nên phase 4 bị từ chối 409 phase.running_exists nêu
    // phase 3 (BR-013, OQ-05) — không phải phase 4 giành chỗ Đang chạy. Lần phát hành rollback; mở phase 3 → tự chuyển khi đọc
    [Fact]
    public async Task BR017_Publish_first_runs_the_overdue_scheduled_phase()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Bench"));
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-9), weeks: 1);
        var phase4 = await DraftAsync(admin, student.Id, "Phase 4", Today, weeks: 1);
        phase4 = await SessionExerciseRequests.SaveOkAsync(admin, phase4,
            [new SessionDraft(null, "Push", null, null, null, null, 0, [SessionExerciseRequests.Row(exercise.Id)])]);
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");

        var response = await admin.PostAsJsonAsync($"{PhaseRequests.PhaseUrl(phase4.Id)}/publish",
            new { version = phase4.Version, startToday = false });

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.running_exists");
        Assert.Equal("Phase Phase 3 đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.",
            await PhaseRequests.TitleAsync(response));
        Assert.Equal("Draft", (await PhaseRequests.GetAsync(admin, phase4.Id)).Status);
        Assert.Equal("Running", (await PhaseRequests.GetAsync(admin, phase3.Id)).Status);
        Assert.Equal(1, await ActivatedBySystemAsync(phase3.Id));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseActivationApiTests"`
Expected: FAIL — các test chờ "Running" nhận "Scheduled" (chưa có activation-on-read); `BR017_Publish_first…` nhận 200 phase 4 "Running" thay vì 409 `phase.running_exists` (Task 1 chưa gọi `ActivateDue` trước `Publish`). `BR016`, case `Ended` của `BR018`, và phần "ngày mai vẫn chờ" đã xanh.

- [ ] **Step 7: Tính lại khi đọc (`ListPhases`, `GetPhase`) + chạy trước khi phát hành (xanh)**

`backend/src/Coaching.Application/Plans/Queries/ListPhases.cs` — thay **toàn bộ** file:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Queries;

public sealed class ListPhasesHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    PhaseActivation activation,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<PhaseListItemDto>>> HandleAsync(Guid studentId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound; // NFR-f05a-phase-buoi-tap-002

        // @BR-f05a-phase-buoi-tap-001: mọi phase trong chương trình của học viên, theo ngày bắt đầu rồi tên
        var list = await phases.ListByStudentAsync(studentId, coach.Id, ct);

        // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-005 NFR-f06a-phat-hanh-vong-doi-001: worker có thể chưa chạy (máy
        // ngủ qua 00:00) — có phase tới hẹn theo đúng quy tắc tự chuyển thì chuyển dưới khoá rồi đọc lại (tối đa một lần). Điều kiện nhanh
        // trên dữ liệu vừa đọc: có phase chạy (BR-016) / học viên đã nghỉ (BR-018) → không khoá, không ghi.
        if (student.CoachingStatus != CoachingStatus.Ended && PhaseSchedule.NextToActivate(list, clock.Today) is { } due)
        {
            await activation.RunAsync(due.ProgramId, ct);
            list = await phases.ListByStudentAsync(studentId, coach.Id, ct);
        }

        return Result<IReadOnlyList<PhaseListItemDto>>.Success(list.Select(PhaseListItemDto.From).ToList());
    }
}
```

`backend/src/Coaching.Application/Plans/Queries/GetPhase.cs` — thay **toàn bộ** file:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

public sealed class GetPhaseHandler(CurrentCoach currentCoach, IPhaseRepository phases, PhaseActivation activation, IClock clock)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f05a-phase-buoi-tap-002: phase của coach khác coi như không tồn tại
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-005: phase đang xem Đã lên lịch và đã tới hẹn → tính lại tự chuyển
        // cho cả chương trình (BR-016/017/018 do PhaseActivation quyết) rồi nạp lại (GetAsync bỏ theo dõi bản cũ — ADR-f05c-nhan-ban-phase-006)
        if (phase.Status == PhaseStatus.Scheduled && phase.StartDate <= clock.Today)
        {
            await activation.RunAsync(phase.ProgramId, ct);
            if (await phases.GetAsync(id, coach.Id, ct) is not { } reloaded)
                return PhaseErrors.NotFound;
            phase = reloaded;
        }

        return PhaseDetailDto.From(phase);
    }
}
```

`backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs` (Task 1, đã có `IExerciseRepository exercises` + khối `FillMissingVideos` của Task 2):
- thêm tham số `PhaseActivation activation` vào **cuối** primary constructor của `PublishPhaseHandler` (sau `IUnitOfWork unitOfWork`) — constructor cuối cùng: `(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases, IExerciseRepository exercises, IAuditLog audit, IClock clock, IUnitOfWork unitOfWork, PhaseActivation activation)`;
- chèn ngay TRƯỚC dòng `        // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-014: trạng thái theo ngày bắt đầu và` (tức sau khoá + nạp `programPhases`, sau `var today = clock.Today;`, sau kiểm lỗi chặn và sau khối `FillMissingVideos` của Task 2; TRƯỚC `var hasRunning = …` và `phase.Publish(...)`):
```csharp
        // @ADR-f06a-phat-hanh-vong-doi-004 @BR-f06a-phat-hanh-vong-doi-017: phase Đã lên lịch quá hẹn (chưa ai đọc / worker chưa chạy)
        // chạy TRƯỚC khi tính hasRunning — nếu không, phase vừa phát hành với ngày bắt đầu hôm nay sẽ giành chỗ Đang chạy của phase hẹn
        // sớm hơn (đúng thứ tự: phase hẹn sớm hơn chạy, phát hành bị 409 phase.running_exists — BR-013). Lỗi ở bước sau → transaction
        // rollback, việc chuyển trong bộ nhớ không được lưu.
        activation.ActivateDue(programPhases, today, student.CoachingStatus);

```
(`today`, `student`, `programPhases` là biến của `PublishAsync` Task 1; học viên Ended đã bị trả 409 `phase.student_ended` trước bước này nên `ActivateDue` không bao giờ nhận Ended ở đây.)

`backend/tests/Coaching.Application.Tests/Plans/PublishPhaseHandlerTests.cs` — **bắt buộc** sửa factory (constructor thêm tham số → không sửa là CS7036):
```csharp
    private PublishPhaseHandler Handler() =>
        new(_coach.Coach, _students, _phases, _exercises, _audit, new FakeClock(Today), _unitOfWork);
```
bằng
```csharp
    private PublishPhaseHandler Handler() =>
        new(_coach.Coach, _students, _phases, _exercises, _audit, new FakeClock(Today), _unitOfWork,
            new PhaseActivation(new FakeClock(Today), _unitOfWork, new FakeProgramRepository(), _students, _phases, _audit));
```
(Phase Đã lên lịch trong các test Task 1/2 đều bắt đầu 08/12 > hôm nay 04/12 hoặc chương trình có phase Đang chạy → `ActivateDue` không đổi gì, kết quả cũ giữ nguyên.)

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseActivationApiTests"`
Expected: PASS (7 test case).

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~Publish"`
Expected: PASS — `PublishPhaseHandlerTests` (Task 1 + Task 2) xanh với factory đã sửa ở trên.

- [ ] **Step 8: Viết integration test cho worker (đỏ)**

`backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj` — chèn ngay sau `    <PackageReference Include="Testcontainers.MsSql" />` (phiên bản quản lý tập trung như `Coaching.Acceptance`):
```xml
    <PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" />
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseActivationWorkerTests.cs` (tạo mới):
```csharp
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Infrastructure.Persistence;
using Coaching.Infrastructure.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-005: worker tự chuyển. Host test tắt worker nền (PhaseActivation:Enabled=false); test gọi
/// RunOnceAsync của bản trong DI, hoặc tự dựng worker với FakeTimeProvider. Trạng thái đọc thẳng DB — KHÔNG qua GET (GET tự tính lại).
/// RunOnceAsync quét mọi chương trình của DB dùng chung → chỉ kiểm phase của chính test.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseActivationWorkerTests(ApiFactory factory)
{
    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    private async Task<Guid> DueScheduledAsync(HttpClient admin)
    {
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 3", Today));
        await PhaseRequests.SetStatusAsync(factory, phase.Id, "Scheduled");
        return phase.Id;
    }

    private async Task<string> StatusInDbAsync(Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database.SqlQuery<string>($"SELECT [Status] AS [Value] FROM [Phases] WHERE [Id] = {phaseId}").SingleAsync();
    }

    private Task<int> ActivatedBySystemAsync(Guid phaseId) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()} AND [Action] = 'phase.activated' AND [ActorUserId] IS NULL");

    private PhaseActivationWorker NewWorker(TimeProvider time, bool enabled) =>
        new(factory.Services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new PhaseActivationOptions { Enabled = enabled, IntervalMinutes = 15 }), time,
            NullLogger<PhaseActivationWorker>.Instance);

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 100; i++)
        {
            if (await condition())
                return;
            await Task.Delay(50);
        }
        Assert.Fail("Hết 5 giây mà worker chưa chuyển phase.");
    }

    // NFR-f06a-phat-hanh-vong-doi-001: một vòng quét chuyển phase đến hạn; vòng thứ hai không chuyển lại, không ghi lịch sử lần hai
    [Fact]
    public async Task NFR001_Two_passes_activate_once()
    {
        var admin = await factory.AdminClientAsync();
        var phaseId = await DueScheduledAsync(admin);
        var worker = factory.Services.GetRequiredService<PhaseActivationWorker>();

        await worker.RunOnceAsync();
        await worker.RunOnceAsync();

        Assert.Equal("Running", await StatusInDbAsync(phaseId));
        Assert.Equal(1, await ActivatedBySystemAsync(phaseId));
    }

    // @ADR-f06a-phat-hanh-vong-doi-005 NFR-f06a-phat-hanh-vong-doi-001: bật → chạy một vòng ngay lúc khởi động (máy vừa thức dậy qua
    // 00:00), rồi mỗi IntervalMinutes (PeriodicTimer theo TimeProvider)
    [Fact]
    public async Task ADR005_Enabled_worker_runs_at_startup_then_every_interval()
    {
        var admin = await factory.AdminClientAsync();
        var first = await DueScheduledAsync(admin);
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        using var worker = NewWorker(time, enabled: true);

        await worker.StartAsync(CancellationToken.None);
        try
        {
            await WaitUntilAsync(async () => await StatusInDbAsync(first) == "Running");

            var second = await DueScheduledAsync(admin);
            await WaitUntilAsync(async () =>
            {
                time.Advance(TimeSpan.FromMinutes(15)); // lặp: tick có thể tới trước khi timer được tạo xong
                return await StatusInDbAsync(second) == "Running";
            });
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    // @ADR-f06a-phat-hanh-vong-doi-005: PhaseActivation:Enabled=false (tắt khẩn cấp / test) → không vòng nào chạy
    [Fact]
    public async Task ADR005_Disabled_worker_does_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var phaseId = await DueScheduledAsync(admin);
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        using var worker = NewWorker(time, enabled: false);

        await worker.StartAsync(CancellationToken.None);
        time.Advance(TimeSpan.FromHours(1));
        await Task.Delay(200);

        Assert.True(worker.ExecuteTask!.IsCompleted);
        Assert.Equal("Scheduled", await StatusInDbAsync(phaseId));
        await worker.StopAsync(CancellationToken.None);
    }

    // @ADR-f06a-phat-hanh-vong-doi-005: lỗi ở một chương trình (ở đây: một phase có Status hỏng làm EF không đọc được) chỉ log Warning,
    // vòng quét vẫn chuyển phase của chương trình khác
    [Fact]
    public async Task ADR005_One_broken_program_does_not_stop_the_pass()
    {
        var admin = await factory.AdminClientAsync();
        var brokenStudent = await StudentRequests.CreateAsync(admin);
        var broken = await PhaseRequests.CreateAsync(admin, brokenStudent.Id, PhaseRequests.Command("Hỏng", Today));
        var sibling = await PhaseRequests.CreateAsync(admin, brokenStudent.Id,
            PhaseRequests.Command("Phase hỏng", Today.AddDays(60)));
        var healthy = await DueScheduledAsync(admin);
        await PhaseRequests.SetStatusAsync(factory, broken.Id, "Scheduled");
        await PhaseRequests.SetStatusAsync(factory, sibling.Id, "Broken");
        try
        {
            await factory.Services.GetRequiredService<PhaseActivationWorker>().RunOnceAsync();

            Assert.Equal("Running", await StatusInDbAsync(healthy));
            Assert.Equal("Scheduled", await StatusInDbAsync(broken));
        }
        finally
        {
            // DB dùng chung cả collection: trả phase hỏng về Nháp để test khác (tìm phase, liệt kê) đọc được
            await PhaseRequests.SetStatusAsync(factory, sibling.Id, "Draft");
        }
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseActivationWorkerTests"`
Expected: FAIL — lỗi biên dịch `Coaching.Infrastructure.Plans` / `PhaseActivationWorker` / `PhaseActivationOptions` không tồn tại.

- [ ] **Step 9: Hiện thực worker + options + DI + appsettings + tắt trong acceptance (xanh)**

`backend/src/Coaching.Infrastructure/Plans/PhaseActivationOptions.cs` (tạo mới):
```csharp
namespace Coaching.Infrastructure.Plans;

/// <summary>@ADR-f06a-phat-hanh-vong-doi-005: cấu hình worker tự chuyển phase (mục "PhaseActivation").</summary>
public sealed class PhaseActivationOptions
{
    public const string SectionName = "PhaseActivation";

    /// <summary>false = tắt worker nền (test; tắt khẩn cấp bằng PhaseActivation__Enabled=false — tính lại khi đọc vẫn chạy).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Chu kỳ quét (phút). Nhỏ hơn 1 được coi là 1.</summary>
    public int IntervalMinutes { get; set; } = 15;
}
```

`backend/src/Coaching.Infrastructure/Plans/PhaseActivationWorker.cs` (tạo mới):
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Coaching.Infrastructure.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-005 NFR-f06a-phat-hanh-vong-doi-001: chạy một vòng quét lúc khởi động rồi mỗi IntervalMinutes
/// (PeriodicTimer theo TimeProvider — test thay bằng FakeTimeProvider). Mỗi vòng: chương trình có phase Đã lên lịch đến hạn (theo
/// IClock.Today — giờ Việt Nam, NFR-f06a-phat-hanh-vong-doi-004) → PhaseActivation.RunAsync trong scope riêng, dưới danh nghĩa Hệ
/// thống. Worker chỉ là "tới sớm": máy ngủ qua 00:00 thì tính lại khi coach đọc vẫn cho cùng kết quả.
/// </summary>
public sealed class PhaseActivationWorker(
    IServiceScopeFactory scopes,
    IOptions<PhaseActivationOptions> options,
    TimeProvider time,
    ILogger<PhaseActivationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;

        await RunSafelyAsync(stoppingToken); // vòng khởi động
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, options.Value.IntervalMinutes)), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await RunSafelyAsync(stoppingToken);
    }

    /// <summary>Một vòng quét; trả số phase vừa chuyển sang Đang chạy. Lỗi của một chương trình chỉ log Warning, quét tiếp.</summary>
    public async Task<int> RunOnceAsync(CancellationToken ct = default)
    {
        IReadOnlyList<Guid> programIds;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var today = scope.ServiceProvider.GetRequiredService<IClock>().Today;
            programIds = await scope.ServiceProvider.GetRequiredService<IPhaseRepository>()
                .ListProgramsWithDueScheduledAsync(today, ct);
        }

        var activated = 0;
        foreach (var programId in programIds)
        {
            try
            {
                // scope riêng mỗi chương trình: DbContext sạch, lỗi một chương trình không làm bẩn chương trình sau
                await using var scope = scopes.CreateAsyncScope();
                if (await scope.ServiceProvider.GetRequiredService<PhaseActivation>().RunAsync(programId, ct))
                    activated++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Không tự chuyển được phase của chương trình {ProgramId}", programId);
            }
        }

        if (activated > 0)
            logger.LogInformation("Đã kích hoạt {Count} phase", activated);
        return activated;
    }

    private async Task RunSafelyAsync(CancellationToken ct)
    {
        try
        {
            await RunOnceAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // lỗi cả vòng (DB tạm mất kết nối…) không dừng worker — vòng sau thử lại
            logger.LogWarning(ex, "Vòng tự chuyển phase lỗi");
        }
    }
}
```

`backend/src/Coaching.Infrastructure/DependencyInjection.cs`:
- chèn `using Coaching.Infrastructure.Plans;` ngay sau dòng `using Coaching.Infrastructure.Persistence;`;
- chèn ngay sau dòng `        services.AddHostedService<EmailQueueWorker>();`:
```csharp

        // @ADR-f06a-phat-hanh-vong-doi-005: worker tự chuyển phase — singleton để test lấy được bản đang chạy và gọi RunOnceAsync
        services.Configure<PhaseActivationOptions>(configuration.GetSection(PhaseActivationOptions.SectionName));
        services.AddSingleton<PhaseActivationWorker>();
        services.AddHostedService(sp => sp.GetRequiredService<PhaseActivationWorker>());
```

`backend/src/Coaching.Api/appsettings.json` — chèn khối mới ngay sau khối `"Seed": { … },` (trước `"Jwt": {`):
```json
  "PhaseActivation": {
    "Enabled": true,
    "IntervalMinutes": 15
  },
```

`backend/tests/Coaching.Acceptance/Support/AcceptanceContext.cs` — trong `Settings`, chèn ngay sau dòng `        ["Seed:FoodLibrary"] = "false",`:
```csharp
        // @ADR-f06a-phat-hanh-vong-doi-005: worker tự chuyển không chạy nền lẫn với step (step "cơ chế tự chuyển … chạy hai lần" gọi
        // RunOnceAsync; "thời điểm hiện tại là …" đi đường tính lại khi đọc)
        ["PhaseActivation:Enabled"] = "false",
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseActivationWorkerTests|FullyQualifiedName~PhaseActivationApiTests"`
Expected: PASS (11 test case).

- [ ] **Step 10: Step bindings acceptance cho BR-015…018 + NFR-001 (đỏ → xanh)**

Trước khi viết, chạy để thấy step chưa bind:
Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f06a-phat-hanh-vong-doi-015|Category=BR-f06a-phat-hanh-vong-doi-016|Category=BR-f06a-phat-hanh-vong-doi-017|Category=BR-f06a-phat-hanh-vong-doi-018|Category=NFR-f06a-phat-hanh-vong-doi-001)&Category!=web&Category!=manual"`
Expected: FAIL — `hệ thống không hoạt động từ …`, `coach đổi ngày bắt đầu của phase … thành …`, `cơ chế tự chuyển trạng thái chạy hai lần liên tiếp` báo "No matching step definition" (các step còn lại đã có từ Task 1 / F05). Sau Step này chỉ còn `coach đổi ngày bắt đầu …` thiếu — Task 5 bind.

`backend/tests/Coaching.Acceptance/Steps/PhaseActivationSteps.cs` (tạo mới):
```csharp
using Coaching.Acceptance.Support;
using Coaching.Infrastructure.Plans;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F06a Task 3 — tự chuyển Đã lên lịch → Đang chạy (BR-f06a-phat-hanh-vong-doi-015…018, NFR-f06a-phat-hanh-vong-doi-001). Given trạng
/// phase, "thời điểm hiện tại là …" (tua đồng hồ + coach mở danh sách phase) và Then trạng thái phase là step dùng chung của Task 1.
/// Worker nền tắt trong acceptance (PhaseActivation:Enabled=false — AcceptanceContext).
/// </summary>
[Binding]
public sealed class PhaseActivationSteps(StudentApi students, PhaseApi phases, AcceptanceContext ctx)
{
    // @BR-f06a-phat-hanh-vong-doi-015 NFR-f06a-phat-hanh-vong-doi-001: "không hoạt động" = không request nào, không worker (đã tắt) trong
    // khoảng đó. Lúc bắt đầu ngừng hệ thống còn chạy: coach mở phase thấy vẫn chờ (chưa tới 00:00 ngày hẹn). Step When sau đó tua tới
    // lúc hoạt động lại và đọc.
    [Given(@"^hệ thống không hoạt động từ ""(\d\d/\d\d/\d{4}) (\d\d):(\d\d)"" đến ""(\d\d/\d\d/\d{4}) (\d\d):(\d\d)"" theo giờ Việt Nam$")]
    public async Task SystemDown(string fromDate, int fromHour, int fromMinute, string toDate, int toHour, int toMinute)
    {
        var from = StepText.VietnamTime(fromDate, fromHour, fromMinute);
        Assert.True(from < StepText.VietnamTime(toDate, toHour, toMinute), "Khoảng ngừng phải kết thúc sau khi bắt đầu.");

        await students.MoveClockToAsync(from);
        Assert.Equal("Scheduled", (await phases.GetAsync(phases.Phase)).Status);
    }

    // When `coach đổi ngày bắt đầu của phase "…" thành "…"` (BR-015 + BR-032) do Task 5 sở hữu (PhaseEditLifecycleSteps.ChangeStart) — Task 3 KHÔNG
    // bind (trùng câu → ambiguous). Scenario BR-015 "Đổi ngày bắt đầu … về hôm nay" thiếu step từ Task 3 tới Task 5 (chấp nhận).

    // NFR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-005: hai vòng quét liên tiếp của worker (bản trong DI của host)
    [When(@"^cơ chế tự chuyển trạng thái chạy hai lần liên tiếp$")]
    public async Task RunTwice()
    {
        var worker = ctx.Host.Services.GetRequiredService<PhaseActivationWorker>();
        await worker.RunOnceAsync();
        await worker.RunOnceAsync();
    }
}
```

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f06a-phat-hanh-vong-doi-015|Category=BR-f06a-phat-hanh-vong-doi-016|Category=BR-f06a-phat-hanh-vong-doi-017|Category=BR-f06a-phat-hanh-vong-doi-018|Category=NFR-f06a-phat-hanh-vong-doi-001)&Category!=web&Category!=manual"`
Expected: 8 scenario PASS (BR-015: Outline 23:59/00:00 + "ngừng qua nửa đêm"; BR-016: 1; BR-017: 1; BR-018: Outline 2; NFR-001: 1) và đúng 1 scenario báo thiếu step — BR-015 "Đổi ngày bắt đầu của phase đã lên lịch về hôm nay thì phase chạy" (`coach đổi ngày bắt đầu của phase … thành …` do Task 5 bind — fail tạm chấp nhận giữa Task 3 → 5). Mọi lỗi khác phải sửa.

- [ ] **Step 11: Hồi quy + commit**

Trước khi chạy hồi quy — sửa test F05 bị activation-on-read ảnh hưởng (reviewer đã rà mọi chỗ gọi `PhaseRequests.SetStatusAsync`): `PhaseDeleteTests.BR030_Only_draft_phases_can_be_deleted` đặt phase `Scheduled` với ngày bắt đầu mặc định `PhaseRequests.Start` = 10/11/2026 (đã qua so với `IClock.Today` thật của host) rồi `Assert.Equal(status, (await PhaseRequests.GetAsync(...)).Status)` — từ Task 3, GET chi tiết tự chuyển phase đó sang `Running` → test đỏ. Trong `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseDeleteTests.cs`, thân `BR030_Only_draft_phases_can_be_deleted`, thay
```csharp
        var phase = await PhaseRequests.CreateAsync(admin, student.Id);
        await PhaseRequests.SetStatusAsync(factory, phase.Id, status);
```
bằng
```csharp
        // @ADR-f06a-phat-hanh-vong-doi-005: ngày bắt đầu ở tương lai xa — GET chi tiết không tự chuyển phase Đã lên lịch (F06a)
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command(start: new DateOnly(2030, 1, 7)));
        await PhaseRequests.SetStatusAsync(factory, phase.Id, status);
```
(Chỉ đoạn này trong `BR030_…` — anchor có thể xuất hiện ở test khác cùng file, sửa đúng method.) Các chỗ còn lại (`PhaseOverlapApiTests`, `PhaseCloneApiTests`, `PhaseSearchApiTests`) chỉ kiểm `phase.overlaps` / số phase / phase `Ended` → không đổi.

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS.

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS.

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: PASS — gồm `PhaseOverlapApiTests`, `PhaseCloneApiTests`, `PhaseDeleteTests`, `PhaseSearchApiTests` (phase đặt Scheduled bằng SQL có thể thành Running khi đọc; các test này chỉ kiểm `phase.overlaps` / số phase, còn `PhaseDeleteTests.BR030_…` đã đổi sang ngày bắt đầu tương lai ở trên).

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "Category!=web&Category!=manual"`
Expected: PASS (mọi feature; scenario F06a của task sau còn step chưa bind thì báo Pending/Undefined — chỉ chấp nhận cho Rule BR-019…035, NFR-002/003/005/006 của Task 4–5 và scenario BR-015 "Đổi ngày bắt đầu… về hôm nay" — xem mục "Ghép plan").

Run: `git status --short database/`
Expected: trống.

```bash
git add backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Domain/Plans/PhaseSchedule.cs \
  backend/src/Coaching.Domain/Plans/IPhaseRepository.cs backend/src/Coaching.Domain/Plans/IProgramRepository.cs \
  backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs \
  backend/src/Coaching.Infrastructure/Persistence/Repositories/ProgramRepository.cs \
  backend/src/Coaching.Application/Plans/PhaseActivation.cs backend/src/Coaching.Application/Plans/Queries/ListPhases.cs \
  backend/src/Coaching.Application/Plans/Queries/GetPhase.cs backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs \
  backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Infrastructure/Plans/ \
  backend/src/Coaching.Infrastructure/DependencyInjection.cs backend/src/Coaching.Api/appsettings.json \
  backend/tests/Coaching.Domain.Tests/Plans/PhaseScheduleTests.cs \
  backend/tests/Coaching.Application.Tests/Plans/PhaseActivationTests.cs backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs \
  backend/tests/Coaching.Api.IntegrationTests/ApiFactory.cs backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseActivationApiTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseActivationWorkerTests.cs   backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseDeleteTests.cs \
  backend/tests/Coaching.Acceptance/Support/AcceptanceContext.cs backend/tests/Coaching.Acceptance/Steps/PhaseActivationSteps.cs
git add backend/tests/Coaching.Application.Tests/Plans/PublishPhaseHandlerTests.cs  # factory Handler() đã sửa ở Step 7
git commit -m "$(cat <<'EOF'
feat(plans): F06a T3 tự chuyển phase Đã lên lịch sang Đang chạy

PhaseSchedule.NextToActivate + Phase.Activate; PhaseActivation (ActivateDue trong lệnh, RunAsync có khoá chương trình);
tính lại khi đọc danh sách/chi tiết và trước khi phát hành; PhaseActivationWorker chạy lúc khởi động rồi mỗi 15 phút.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```

### Task 4: Kết thúc phase + phase kế tiếp — `Phase.End`, `POST …/phases/{id}/end { version, nextStart, reason }`

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (+ `End`; gắn tag BR-025 cho dòng kiểm `newStart` của `Activate`).
- Modify: `backend/src/Coaching.Application/Plans/PhaseErrors.cs` (+ `NextStartInvalid`, `EndReasonTooLong`), `backend/src/Coaching.Application/Plans/PhaseOverlap.cs` (+ `FirstClash` trên danh sách đã nạp, có `exceptIds` + `start` thử).
- Create: `backend/src/Coaching.Application/Plans/Commands/EndPhase.cs` (`EndPhaseCommand` + `EndPhaseNextDto` + `EndPhaseResultDto` + `EndPhaseHandler`).
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs` (`EndPhaseHandler`), `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` (action `End`).
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PhaseEndTests.cs`; `backend/tests/Coaching.Application.Tests/Plans/EndPhaseHandlerTests.cs`; `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseEndApiTests.cs`; `backend/tests/Coaching.Acceptance/Steps/PhaseEndSteps.cs` (dùng `PhaseLifecycleApi.TryEndAsync` của Task 1).
- Verify-only: `database/changelog/` không đổi (cột `EndedOn` + `CK_Phases_EndedOn` đã có từ Task 1 — v0.9.0).

**Interfaces:**
- Consumes (giả định từ Task 1 — đúng tên tech-design; Step 0 kiểm bằng `grep`):
  ```csharp
  // Domain/Plans/Phase.cs (Task 1, ADR-012): cột EndedOn đã map
  public DateOnly? EndedOn { get; private set; }            // null khi chưa Ended; PhaseConfiguration map cột EndedOn (date NULL)
  public PhaseTransition Publish(DateOnly today, bool programHasRunning, bool startToday); // dùng trong Domain test BR-022
  // Domain/Plans/PhaseTransition.cs (Task 1)
  public sealed record PhaseTransition(PhaseStatus From, PhaseStatus To, DateOnly StartDate, DateOnly? EndedOn);
  // Domain/Plans/IPhaseRepository.cs (Task 1)
  Task LockProgramAsync(Guid programId, CancellationToken ct = default);
  Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default); // tracked, mọi trạng thái;
  //   identity resolution: phase đã nạp bằng GetForUpdateAsync trong cùng DbContext là CÙNG object trong danh sách
  // Application/Plans/PhaseLifecycle.cs (Task 1, ADR-001)
  internal static class PhaseLifecycle
  {
          public static Result<PhaseTransition> Try(Func<PhaseTransition> transition); // mã trong PhaseErrors.StateConflictCodes → Error 409 (ErrorKind.Conflict); mã khác ném lại
  }
  // Application/Plans/PhaseErrors.cs (Task 1): public static readonly IReadOnlySet<string> StateConflictCodes; // chứa PhaseStateCodes.EndNotRunning
  // Domain/Plans/PhaseTransition.cs (Task 1): PhaseStateCodes.EndNotRunning = "phase.end_not_running", NextStartInvalid = "phase.next_start_invalid"
  // Application/Plans/PhaseAudit.cs (Task 1, ADR-007)
  public static class PhaseAudit
  {
      public const string Ended = "phase.ended";
      public const string Activated = "phase.activated";
      public static void Record(IAuditLog audit, string action, Phase phase, PhaseTransition transition, string? reason = null);
      //   actor = coach đang đăng nhập; reason != null → Details có "reason" (BR-023)
  }
  // Application/Plans/PhaseDtos.cs (Task 1): PhaseHistoryItemDto(..., string? Reason = null) — PhaseHistoryReader đọc Details.reason
  // Application/Plans/PhaseErrors.cs (Task 1): public static readonly Error Conflict; // "phase.conflict" 409
  // Application/Plans/PhaseDtos.cs (Task 1, ADR-011): PhaseListItemDto và PhaseDetailDto có thêm thuộc tính `DateOnly? EndedOn`
  // Application/Abstractions/IAuditLog.cs (Task 1): void RecordSystem(string action, string entityType, string entityId, string? details = null);
  // Acceptance (Task 1): PhaseStateSeeder + Given/Then dùng chung (bảng binding dưới); Given đặt PhaseApi.CurrentStudent / CurrentPhase và
  //   ghi Id phase vào PhaseApi.Ids theo tên (PhaseApi.IdOf dùng được cho mọi phase dựng bởi Given dùng chung).
  ```
  Từ Task 3: `Phase.Activate(DateOnly today, DateOnly newStart)`, `PhaseSchedule.NextToActivate`, `PhaseActivationWorker.RunOnceAsync`; test helper `PhaseLifecycleFixtures` (Domain.Tests), `LifecyclePhaseRepository`, `LifecyclePhases` (Application.Tests, Task 3); `FakeClock`, `FakeAuditLog` (`FakeAuditEntry.System`) của `PlanFakes` (Task 1).
  Sẵn có: `CurrentCoach`, `StudentErrors.{CoachNotFound,NotFound}`, `PhaseErrors.{NotFound,VersionRequired,VersionConflict,Overlaps}`, `StudentVersion.Parse`, `IUnitOfWork.ExecuteInTransactionAsync`, `UniqueConstraintException`, `ConcurrencyConflictException`, `ResultExtensions.ToActionResult`, `PlanFakes.{CurrentCoach,Student}`, `FakeProgramRepository`, `FakeStudentRepository`, `FakeUnitOfWork`, integration `PhaseRequests.*`, `ExerciseRequests.{NewCoachAsync,StudentClientAsync}`, `StudentRequests.CreateAsync`, acceptance `PhaseApi.{GetAsync,IdOf,AssertErrorAsync,Url}`, `StudentApi.AdminToken`, `AcceptanceContext.SendJsonAsync/LastResponse`, `StepText.ParseDate`.
- Produces:
  ```csharp
  // Domain/Plans/Phase.cs — @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-022
  public PhaseTransition End(DateOnly today);
  //   chỉ Running → Ended, EndedOn = today (giờ VN do lệnh gọi truyền IClock.Today). Khác Running → DomainException
  //   "phase.end_not_running" "Chỉ kết thúc được phase đang chạy." Trả new PhaseTransition(Running, Ended, StartDate, today).

  // Application/Plans/PhaseErrors.cs
  public static readonly Error NextStartInvalid;   // 400 "phase.next_start_invalid" "Ngày bắt đầu phase kế tiếp chỉ có thể là hôm nay hoặc ngày đã hẹn."
  public static readonly Error EndReasonTooLong;   // 400 "phase.end_reason_too_long" "Lý do kết thúc tối đa 500 ký tự." (BR-023, OQ-07)

  // Application/Plans/PhaseOverlap.cs — @ADR-f06a-phat-hanh-vong-doi-010
  public static Phase? FirstClash(Phase phase, IReadOnlyList<Phase> programPhases, IReadOnlyCollection<Guid> exceptIds,
      DateOnly? start = null);
  //   phase Scheduled/Running đầu tiên (theo ngày bắt đầu) trong danh sách đã nạp chung ngày với `phase` (hoặc với khoảng thử
  //   [start, start + 7×Weeks − 1] khi start != null), bỏ chính nó và exceptIds

  // Application/Plans/Commands/EndPhase.cs — @ADR-f06a-phat-hanh-vong-doi-010 @ADR-f06a-phat-hanh-vong-doi-011
  public sealed record EndPhaseCommand(string? Version, string? NextStart = null, string? Reason = null);
  //   NextStart: "today" | "scheduled" | null (= "today"); Reason: tuỳ chọn, trim, rỗng → null, ≤ 500 ký tự (BR-023, OQ-07)
  public sealed record EndPhaseNextDto(Guid PhaseId, string PhaseName, DateOnly StartDate, bool KeptScheduledStart,
      string? OverlapsPhaseName);                   // KeptScheduledStart: chọn/mặc định hôm nay nhưng chồng phase sau nữa → giữ ngày hẹn (BR-026)
  public sealed record EndPhaseResultDto(PhaseDetailDto Phase, EndPhaseNextDto? Next);
  public sealed class EndPhaseHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
      IUnitOfWork unitOfWork, IAuditLog audit, IClock clock)
  {
      public const string NextStartToday = "today";
      public const string NextStartScheduled = "scheduled";
      public const int ReasonMaxLength = 500;
      public Task<Result<EndPhaseResultDto>> HandleAsync(Guid id, EndPhaseCommand command, CancellationToken ct = default);
  }
  // Thứ tự (một transaction — NFR-f06a-phat-hanh-vong-doi-003): coach → version (400 phase.version_required) → nextStart (400
  //   phase.next_start_invalid) → lý do (400 phase.end_reason_too_long) — cả hai trước khi nạp/khoá → [transaction] GetForUpdateAsync
  //   (404 phase.not_found) → học viên → LockProgramAsync → ListInProgramForUpdateAsync → PhaseLifecycle.Try(End(today)) (409
  //   phase.end_not_running) → học viên không Ended: next = NextToActivate(danh sách đã nạp) → start = "scheduled" ? next.StartDate :
  //   (FirstClash(next, …, [phase.Id], start: today) is { } clash ? next.StartDate + ghi nhận clash.Name : today) (BR-026, OQ-08 — không
  //   từ chối) → next.Activate(today, start) → audit phase.ended (Details.reason nếu có) (+ phase.activated, actor coach — OQ-T3)
  //   → SaveChanges (ConcurrencyConflictException → 409 phase.version_conflict; UniqueConstraintException → 409 phase.conflict; cả hai
  //   rollback mọi thay đổi) → 200 EndPhaseResultDto(phase vừa kết thúc (version mới), next | null). Học viên Ended: vẫn kết thúc được,
  //   không kích hoạt phase kế tiếp (ADR-009, OQ-T1).

  // Api/Controllers/Admin/PhasesController.cs
  [HttpPost("{id:guid}/end")]
  public Task<IActionResult> End(Guid id, [FromBody] EndPhaseCommand command, [FromServices] EndPhaseHandler handler,
      CancellationToken cancellationToken);   // 200 EndPhaseResultDto
  ```
  Test helpers: không tạo mới ở acceptance — dùng `PhaseLifecycleApi.TryEndAsync(string phase, string? nextStart, string? reason = null)` (Task 1) và `PhaseLifecycleApi.HistoryAsync` (Task 1, `PhaseHistoryItemDto.Reason`).

**Owns:** `@BR-f06a-phat-hanh-vong-doi-019`, `@BR-f06a-phat-hanh-vong-doi-020`, `@BR-f06a-phat-hanh-vong-doi-021`, `@BR-f06a-phat-hanh-vong-doi-022`, `@BR-f06a-phat-hanh-vong-doi-023`, `@BR-f06a-phat-hanh-vong-doi-024`, `@BR-f06a-phat-hanh-vong-doi-025`, `@BR-f06a-phat-hanh-vong-doi-026`, `@BR-f06a-phat-hanh-vong-doi-027` | `@ADR-f06a-phat-hanh-vong-doi-010`
Covers NFR: `NFR-f06a-phat-hanh-vong-doi-003` (kết thúc + kích hoạt phase kế tiếp trong một transaction; hỏng ở bước lưu — `phase.version_conflict`/`phase.conflict` — thì không phase nào đổi, không dòng lịch sử nào), `NFR-f06a-phat-hanh-vong-doi-006` (đường `end`: 1 nạp phase + 1 khoá + 1 nạp phase cùng chương trình + 1 SaveChanges — đo p95 ở Manual của tech-design). Phần NFR-005 cho `end` (403 học viên, 404 coach khác) kiểm ở integration của task này.

**Lệch / Giả định (ghi rõ cho reviewer):**
- `Phase.EndedOn` (property + map EF) và `endedOn` trong DTO thuộc Task 1 (ADR-011/012 — cột + CK đã có ở v0.9.0). Task này chỉ **gán** `EndedOn` trong `End`. Step 0 dừng lại nếu Task 1 chưa có property.
- Audit ghi **sau** mọi kiểm tra (nextStart, lý do, trạng thái, chọn ngày bắt đầu phase kế tiếp) — trong DB rollback đã bỏ dòng audit, nhưng thứ tự này giữ đúng cả với fake unit of work của Application test (BR-034 ví dụ "không đổi gì thì không có dòng").
- BR-026 (OQ-08): bắt đầu hôm nay mà khoảng ngày mới chồng phase Đã lên lịch khác → KHÔNG từ chối (lệnh `end` không có mã lỗi chồng ngày nào): phase kế tiếp chạy theo ngày đã hẹn, `next.keptScheduledStart = true` + `overlapsPhaseName`. Coach chọn "scheduled" thì `keptScheduledStart = false` (coach tự chọn, không phải hệ thống giữ). `EndPhaseResultDto`/`EndPhaseNextDto` đặt trong `EndPhase.cs` (cùng command — tech-design không chốt file).
- BR-023 (OQ-07): lý do tuỳ chọn — trim, rỗng/khoảng trắng → null (không ghi khoá `reason`), > 500 ký tự sau trim → 400 `phase.end_reason_too_long`, kiểm trước khi khoá. Lý do nằm trong `Details` của dòng `phase.ended` (không thêm cột), đọc lại qua `PhaseHistoryItemDto.Reason` của Task 1.
- NFR-003: tech-design §6 kiểm nguyên tử bằng `phase.conflict` (index Running); integration ở đây dùng **`phase.version_conflict`** (version cũ) vì dựng được tất định qua API và cũng hỏng ở `SaveChanges` SAU khi phase kế tiếp đã chạy trong bộ nhớ — cùng đường rollback; `phase.conflict` được kiểm ở Application test (`ADR010_Version_and_write_conflicts`).
- Học viên coaching Ended: kết thúc vẫn được, không kích hoạt phase kế tiếp (ADR-009 / OQ-T1 — tech-design). Không kiểm `phase.student_ended` cho `end`.
- `nextStart` lạ (vd. `"2026-12-09"` từ step "chọn ngày "09/12/2026" cho phase kế tiếp") bị từ chối 400 **trước** khi nạp/khoá, kể cả khi chương trình không có phase kế tiếp nào — khớp tech-design ("kiểm trước mọi thứ").
- `phase.end_not_running` đi qua `PhaseLifecycle.Try` → 409 (Task 1 đã liệt kê mã này trong `StateConflictCodes`; Step 0 kiểm).
- Then "phase … đã kết thúc" đọc bằng GET chi tiết (`PhaseApi.GetAsync` — Status + `EndedOn`), không qua danh sách.

Ghi chú bind step (regex neo `^…$`; reviewer đã chạy script so khớp mọi step với mọi binding repo + plan — Task 1 bind `… ở dạng nháp` và `phase "…" vẫn đã kết thúc`, Task 4 KHÔNG bind lại; Step 0 kiểm):

| Step trong living doc (Rule) | Binding |
|---|---|
| `hôm nay là "dd/MM/yyyy" theo giờ Việt Nam` (020, 024–027) | sẵn có / Task 1 |
| `học viên "…" có phase "…" đang chạy từ "…", N tuần` (019–027) | Task 1 |
| `học viên đó có phase "…" đã lên lịch bắt đầu "…"` / `…, N tuần` (024–027) / `học viên "…" có phase "…" đã lên lịch bắt đầu "…"` (019 Outline) | Task 1 |
| `học viên "…" có phase "…" đã kết thúc ngày "…"` (019 Outline, 022) | Task 1 (PhaseStateSeeder) |
| `thời điểm hiện tại là "…" theo giờ Việt Nam` (021) | Task 1 |
| `phase "…" đang chạy` / `phase "…" vẫn đang chạy` / `phase "…" vẫn đã lên lịch` / `phase "…" vẫn là nháp` / `phase "…" vẫn đã lên lịch bắt đầu "…"` (019, 021, 024–027) | Task 1 |
| `coach phát hành phase "…"` / `việc phát hành bị từ chối vì phase không còn là nháp` (022) | Task 1 |
| `học viên "…" có phase "…" ở dạng nháp` (019 Outline) | Task 1 `PhaseLifecycleSteps.HasDraftPhase` (KHÔNG bind lại) |
| `coach kết thúc phase "…"` / `… mà không ghi lý do` (019, 020, 023, 024, 027; Task 5/F10 dùng lại cho lịch sử BR-034) | **mới** `End` / `EndWithoutReason` |
| `coach kết thúc phase "…" với lý do "…"` (023) | **mới** `EndWithReason` |
| `coach đã kết thúc phase "…"` (013 — tiền đề) | Task 1 `PhaseLifecycleSteps.AlreadyEnded` (KHÔNG bind lại) |
| `coach kết thúc phase "…" và (không chọn ngày cho phase kế tiếp\|giữ ngày đã hẹn cho phase kế tiếp\|chọn bắt đầu phase kế tiếp hôm nay)` (025, 026) | **mới** `EndWithChoice` |
| `coach kết thúc phase "…" và chọn ngày "dd/MM/yyyy" cho phase kế tiếp` (025) | **mới** `EndWithDate` |
| `phase "…" đã kết thúc` (019, 023, 024, 026, 027) | **mới** `IsEnded` |
| `phase "…" vẫn đã kết thúc` (019, 022) | Task 1 `PhaseLifecycleSteps.StillEnded` (KHÔNG bind lại) |
| `phase "…" đã kết thúc, ngày kết thúc "dd/MM/yyyy"` (020) | **mới** `EndedOn` |
| `phase "…" đang chạy, bắt đầu "dd/MM/yyyy"` (024, 026) | **mới** `RunningFrom` |
| `phase "…" đang chạy, tuần 1 từ "dd/MM/yyyy" đến "dd/MM/yyyy"` (025) | **mới** `RunningFirstWeek` |
| `việc kết thúc bị từ chối vì phase không đang chạy` (019) | **mới** `RejectedNotRunning` |
| `việc kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ` (025) | **mới** `RejectedNextStart` |
| `dòng lịch sử "…" của phase "…" không có lý do` (023) | **mới** `HistoryWithoutReason` |
| `dòng lịch sử "…" của phase "…" có lý do "…"` (023) | **mới** `HistoryWithReason` |
| `coach được báo đã giữ ngày hẹn "dd/MM/yyyy" vì chồng phase "…"` (026) | **mới** `KeptScheduledDate` |
| `coach không nhận thông báo giữ ngày hẹn` (026) | **mới** `NoKeptNotice` |

- [ ] **Step 0: Kiểm các chữ ký Task 1 / Task 3 mà task này dùng**

Run (Git Bash, từ root repo):
```bash
grep -n "public DateOnly? EndedOn" backend/src/Coaching.Domain/Plans/Phase.cs
grep -n "EndedOn" backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs backend/src/Coaching.Application/Plans/PhaseDtos.cs
grep -n "PhaseStateCodes.EndNotRunning" backend/src/Coaching.Application/Plans/PhaseErrors.cs
grep -n "public static Result<PhaseTransition> Try" backend/src/Coaching.Application/Plans/PhaseLifecycle.cs
grep -n "Ended = \"phase.ended\"\|Activated = \"phase.activated\"" backend/src/Coaching.Application/Plans/PhaseAudit.cs
grep -n "\"phase.conflict\"" backend/src/Coaching.Application/Plans/PhaseErrors.cs
grep -n "public PhaseTransition Activate(DateOnly today, DateOnly newStart)" backend/src/Coaching.Domain/Plans/Phase.cs
grep -rn 'Q + " đã kết thúc\$"\|đã kết thúc, ngày kết thúc\|coach kết thúc phase\|đang chạy, bắt đầu\|đang chạy, tuần 1\|việc kết thúc bị từ chối\|dòng lịch sử\|giữ ngày hẹn' backend/tests/Coaching.Acceptance/Steps/
```
Expected: 7 lệnh đầu mỗi lệnh in ≥ 1 dòng (lệnh 2 in dòng của cả hai file); lệnh cuối **không** in gì (chưa ai bind các câu Task này sở hữu — `coach đã kết thúc phase` của Task 1 không khớp mẫu). Thêm: `grep -n "string? Reason" backend/src/Coaching.Application/Plans/PhaseDtos.cs backend/src/Coaching.Application/Plans/PhaseAudit.cs` in ≥ 2 dòng (Task 1). Lệch → dừng, báo lệch hợp đồng.

- [ ] **Step 1: Viết Domain test cho `Phase.End` và "Kết thúc là trạng thái cuối" (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseEndTests.cs` (tạo mới — dùng `PhaseLifecycleFixtures` của Task 3):
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseEndTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    private static Phase Ended(string name, DateOnly start, DateOnly endedOn)
    {
        var phase = PhaseLifecycleFixtures.Running(name, start);
        phase.End(endedOn);
        return phase;
    }

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @ADR-f06a-phat-hanh-vong-doi-001: Đang chạy → Kết thúc, ngày kết thúc
    // thực tế = ngày coach kết thúc (kể cả sau ngày kết thúc dự kiến 07/12); trả PhaseTransition cho lịch sử
    [Fact]
    public void BR019_End_moves_a_running_phase_to_ended_on_today()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        var transition = phase2.End(D(12, 9));

        Assert.Equal((PhaseStatus.Ended, D(12, 9)), (phase2.Status, phase2.EndedOn));
        Assert.Equal(new PhaseTransition(PhaseStatus.Running, PhaseStatus.Ended, D(11, 10), D(12, 9)), transition);
    }

    // @BR-f06a-phat-hanh-vong-doi-020: kết thúc sớm → ngày kết thúc thực tế là hôm nay, ngày kết thúc dự kiến (theo số tuần) không đổi
    [Fact]
    public void BR020_Ending_early_keeps_the_planned_end_date()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(12, 1));

        phase2.End(D(12, 4));

        Assert.Equal((D(12, 4), D(12, 28)), (phase2.EndedOn, phase2.EndDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-019: chỉ phase Đang chạy kết thúc được — Nháp, Đã lên lịch giữ nguyên
    [Fact]
    public void BR019_Only_running_phases_can_be_ended()
    {
        var draft = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 8));
        var scheduled = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        Assert.Equal("phase.end_not_running", ErrorOf(() => draft.End(D(12, 4))));
        Assert.Equal("phase.end_not_running", ErrorOf(() => scheduled.End(D(12, 8))));
        Assert.Equal((PhaseStatus.Draft, (DateOnly?)null), (draft.Status, draft.EndedOn));
        Assert.Equal((PhaseStatus.Scheduled, (DateOnly?)null), (scheduled.Status, scheduled.EndedOn));
    }

    // @BR-f06a-phat-hanh-vong-doi-022: phase đã Kết thúc không chuyển sang trạng thái nào — kết thúc lại, chạy lại, phát hành lại đều bị từ
    // chối; ngày kết thúc thực tế giữ nguyên
    [Fact]
    public void BR022_Ended_phase_never_moves_again()
    {
        var phase1 = Ended("Phase 1", D(11, 3), D(12, 1));

        Assert.Equal("phase.end_not_running", ErrorOf(() => phase1.End(D(12, 4))));
        Assert.Equal("phase.activate_not_scheduled", ErrorOf(() => phase1.Activate(D(12, 4), D(12, 4))));
        Assert.Equal("phase.publish_not_draft", ErrorOf(() => phase1.Publish(D(12, 4), false, false)));
        Assert.Equal((PhaseStatus.Ended, D(12, 1)), (phase1.Status, phase1.EndedOn));
    }

    // @BR-f06a-phat-hanh-vong-doi-021: không có gì tự kết thúc phase — qua ngày kết thúc dự kiến (07/12) phase vẫn Đang chạy và quy tắc
    // tự chuyển không chọn phase nào khác (phase chạy chặn)
    [Fact]
    public void BR021_Running_phase_is_not_ended_by_time()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var phase3 = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        Assert.Null(PhaseSchedule.NextToActivate([phase2, phase3], D(12, 20)));
        Assert.Equal((PhaseStatus.Running, (DateOnly?)null), (phase2.Status, phase2.EndedOn));
    }

    // @BR-f06a-phat-hanh-vong-doi-025: ngày bắt đầu của phase kế tiếp chỉ là hôm nay hoặc ngày đã hẹn
    [Fact]
    public void BR025_Next_phase_starts_today_or_on_its_scheduled_date_only()
    {
        var keep = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var fromToday = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var other = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));

        keep.Activate(D(12, 10), D(12, 8));
        fromToday.Activate(D(12, 10), D(12, 10));

        Assert.Equal(D(12, 8), keep.StartDate);
        Assert.Equal(D(12, 10), fromToday.StartDate);
        Assert.Equal("phase.next_start_invalid", ErrorOf(() => other.Activate(D(12, 10), D(12, 9))));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseEndTests"`
Expected: FAIL — lỗi biên dịch `Phase` không có `End`.

- [ ] **Step 2: Hiện thực `Phase.End` + gắn tag BR-025 (xanh)**

`backend/src/Coaching.Domain/Plans/Phase.cs`:
- chèn ngay **trước** khối summary của `SessionOn` (anchor: dòng `    /// <summary>@BR-f05a-phase-buoi-tap-013: lịch tuần mẫu áp y hệt mọi tuần — ngày trong phase có buổi xếp vào thứ của ngày đó.</summary>`):
```csharp
    /// <summary>
    /// @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-022 @ADR-f06a-phat-hanh-vong-doi-001:
    /// coach kết thúc phase Đang chạy. <paramref name="today"/> = IClock.Today (giờ Việt Nam) của lệnh — là ngày kết thúc thực tế, kể cả
    /// trước/sau ngày kết thúc dự kiến. Kết thúc là trạng thái cuối: không method nào chuyển ra khỏi Ended (BR-022), không gì tự gọi End
    /// (BR-021). Phase kế tiếp do handler chọn (ADR-f06a-phat-hanh-vong-doi-010).
    /// </summary>
    public PhaseTransition End(DateOnly today)
    {
        if (Status != PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.EndNotRunning, "Chỉ kết thúc được phase đang chạy.");

        Status = PhaseStatus.Ended;
        EndedOn = today;
        return new PhaseTransition(PhaseStatus.Running, PhaseStatus.Ended, StartDate, today);
    }

```
- thay dòng comment trong `Activate` (Task 3):
  `        // @ADR-f06a-phat-hanh-vong-doi-004: ngày bắt đầu thật chỉ là hôm nay hoặc ngày đã hẹn`
  bằng
  `        // @ADR-f06a-phat-hanh-vong-doi-004 @BR-f06a-phat-hanh-vong-doi-025: ngày bắt đầu thật chỉ là hôm nay hoặc ngày đã hẹn`

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseEndTests|FullyQualifiedName~PhaseScheduleTests"`
Expected: PASS (6 + 7 test).

- [ ] **Step 3: Viết Application test cho `EndPhaseHandler` (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/EndPhaseHandlerTests.cs` (tạo mới — dùng fake của Task 3 trong `PhaseActivationTests.cs`):
```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class EndPhaseHandlerTests
{
    private const string AnyVersion = "AQ=="; // base64 hợp lệ; LifecyclePhaseRepository không so version

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Student _student;
    private readonly Program _program;

    public EndPhaseHandlerTests()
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

    private Task<Result<EndPhaseResultDto>> EndAsync(Phase phase, DateOnly today, string? nextStart = null, string? version = AnyVersion,
        string? reason = null) =>
        new EndPhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, new FakeClock(today))
            .HandleAsync(phase.Id, new EndPhaseCommand(version, nextStart, reason));

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-023: kết thúc phase đang chạy (không lý do)
    // → Kết thúc từ hôm nay; một dòng "phase.ended" do coach, không có lý do; khoá chương trình; trả phase vừa kết thúc, không phase kế tiếp
    [Fact]
    public async Task BR019_Ending_a_running_phase()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await EndAsync(phase2, D(12, 9));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Ended", phase2.Id), (result.Value.Phase.Status, result.Value.Phase.Id));
        Assert.Null(result.Value.Next);
        Assert.Equal((PhaseStatus.Ended, D(12, 9)), (phase2.Status, phase2.EndedOn));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(("phase.ended", phase2.Id.ToString(), false), (entry.Action, entry.EntityId, entry.System));
        Assert.Null(PhaseAudit.ParseDetails(entry.Details)!.Reason);
        Assert.Equal((1, 1), (_unitOfWork.SaveCount, _phases.LockCalls));
    }

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn — trim rồi lưu vào Details.reason của dòng phase.ended; rỗng / khoảng trắng /
    // không gửi → không có lý do
    [Theory]
    [InlineData("  Học viên chấn thương vai  ", "Học viên chấn thương vai")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public async Task BR023_Reason_is_optional_and_saved_with_the_ended_row(string? reason, string? saved)
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await EndAsync(phase2, D(12, 9), reason: reason);

        Assert.True(result.IsSuccess, result.Error?.Code);
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(("phase.ended", saved), (entry.Action, PhaseAudit.ParseDetails(entry.Details)!.Reason));
    }

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do > 500 ký tự (sau trim) → 400 phase.end_reason_too_long TRƯỚC khi khoá/đổi gì
    [Fact]
    public async Task BR023_Reason_over_500_characters_is_rejected()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await EndAsync(phase2, D(12, 9), reason: new string('a', 501));

        Assert.Equal(("phase.end_reason_too_long", "Lý do kết thúc tối đa 500 ký tự.", ErrorKind.Validation),
            (result.Error!.Code, result.Error.Message, result.Error.Kind));
        Assert.Equal(PhaseStatus.Running, phase2.Status);
        Assert.Equal(0, _phases.LockCalls);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-022 @ADR-f06a-phat-hanh-vong-doi-001: Nháp / Đã lên lịch / Đã kết thúc →
    // 409 phase.end_not_running, không lưu, không lịch sử
    [Theory]
    [InlineData("draft")]
    [InlineData("scheduled")]
    [InlineData("ended")]
    public async Task BR019_Only_a_running_phase_can_be_ended(string state)
    {
        var phase3 = Add(state switch
        {
            "draft" => LifecyclePhases.Draft(_program, "Phase 3", D(12, 8)),
            "scheduled" => LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)),
            _ => LifecyclePhases.Running(_program, "Phase 3", D(11, 3)),
        });
        if (state == "ended")
            phase3.End(D(12, 1));

        var result = await EndAsync(phase3, D(12, 4));

        Assert.Equal(("phase.end_not_running", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-025 @ADR-f06a-phat-hanh-vong-doi-010: phase kế tiếp quá hẹn chạy ngay
    // trong cùng lần kết thúc; coach không chọn → bắt đầu hôm nay; hai dòng lịch sử do coach (OQ-T3)
    [Fact]
    public async Task BR024_Overdue_next_phase_runs_from_today_by_default()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));

        var result = await EndAsync(phase2, D(12, 10));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(PhaseStatus.Ended, phase2.Status);
        Assert.Equal((PhaseStatus.Running, D(12, 10)), (phase3.Status, phase3.StartDate));
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", D(12, 10), false, null), result.Value.Next);
        Assert.Equal(
            new[] { ("phase.ended", phase2.Id.ToString(), false), ("phase.activated", phase3.Id.ToString(), false) },
            _audit.Entries.Select(e => (e.Action, e.EntityId, e.System)));
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    // @BR-f06a-phat-hanh-vong-doi-025: "today" và null cùng nghĩa; "scheduled" giữ ngày đã hẹn
    [Theory]
    [InlineData("today", 10)]
    [InlineData("scheduled", 8)]
    public async Task BR025_Coach_picks_today_or_the_scheduled_date(string nextStart, int startDay)
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));

        Assert.True((await EndAsync(phase2, D(12, 10), nextStart)).IsSuccess);

        Assert.Equal((PhaseStatus.Running, D(12, startDay)), (phase3.Status, phase3.StartDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-025: ngày khác hôm nay và ngày đã hẹn → 400 phase.next_start_invalid TRƯỚC khi khoá/đổi gì
    [Fact]
    public async Task BR025_Other_next_start_is_rejected_before_anything_changes()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));

        var result = await EndAsync(phase2, D(12, 10), "2026-12-09");

        Assert.Equal(("phase.next_start_invalid", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal((PhaseStatus.Running, PhaseStatus.Scheduled), (phase2.Status, phase3.Status));
        Assert.Equal(0, _phases.LockCalls);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08) @ADR-f06a-phat-hanh-vong-doi-010: phase 3 bắt đầu hôm nay (04/12–31/12) sẽ chồng phase 4 (29/12)
    // → KHÔNG từ chối: phase 3 chạy theo ngày đã hẹn 01/12, kết quả báo giữ ngày hẹn vì chồng phase 4; phase 4 giữ Đã lên lịch; hai dòng lịch
    // sử do coach. Phase vừa kết thúc (03/11–30/11) và chính phase 3 không bị tính là chồng ngày
    [Fact]
    public async Task BR026_Starting_next_today_into_another_scheduled_phase_keeps_the_booked_start()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 3)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 1)));
        var phase4 = Add(LifecyclePhases.Scheduled(_program, "Phase 4", D(12, 29)));

        var result = await EndAsync(phase2, D(12, 4), "today");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((PhaseStatus.Ended, PhaseStatus.Running, PhaseStatus.Scheduled), (phase2.Status, phase3.Status, phase4.Status));
        Assert.Equal(D(12, 1), phase3.StartDate);
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", D(12, 1), true, "Phase 4"), result.Value.Next);
        Assert.Equal(new[] { "phase.ended", "phase.activated" }, _audit.Entries.Select(e => e.Action));
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08): khoảng ngày bắt đầu hôm nay (04/12–31/12) không chồng phase 4 (05/01/2027) → bắt đầu hôm nay,
    // không báo giữ ngày hẹn
    [Fact]
    public async Task BR026_Starting_next_today_without_a_clash_starts_today()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 3)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 1)));
        Add(LifecyclePhases.Scheduled(_program, "Phase 4", new DateOnly(2027, 1, 5)));

        var result = await EndAsync(phase2, D(12, 4), "today");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((PhaseStatus.Running, D(12, 4)), (phase3.Status, phase3.StartDate));
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", D(12, 4), false, null), result.Value.Next);
    }

    // @BR-f06a-phat-hanh-vong-doi-025 @BR-f06a-phat-hanh-vong-doi-026 @ADR-f06a-phat-hanh-vong-doi-010: coach chọn giữ ngày đã hẹn → chạy từ
    // ngày hẹn, không phải "hệ thống giữ ngày hẹn" (keptScheduledStart = false); phase vừa kết thúc không bị tính là chồng ngày
    [Fact]
    public async Task BR026_Keeping_the_scheduled_date_ends_fine()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 3)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 1)));
        var phase4 = Add(LifecyclePhases.Scheduled(_program, "Phase 4", D(12, 29)));

        var result = await EndAsync(phase2, D(12, 4), "scheduled");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((PhaseStatus.Ended, PhaseStatus.Running, PhaseStatus.Scheduled), (phase2.Status, phase3.Status, phase4.Status));
        Assert.Equal(D(12, 1), phase3.StartDate);
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", D(12, 1), false, null), result.Value.Next);
    }

    // @BR-f06a-phat-hanh-vong-doi-027: phase hẹn sau hôm nay giữ Đã lên lịch và ngày hẹn; chỉ một dòng lịch sử (kết thúc)
    [Fact]
    public async Task BR027_Future_scheduled_phase_keeps_waiting()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 15)));

        Assert.True((await EndAsync(phase2, D(12, 10))).IsSuccess);

        Assert.Equal((PhaseStatus.Scheduled, D(12, 15)), (phase3.Status, phase3.StartDate));
        Assert.Equal("phase.ended", Assert.Single(_audit.Entries).Action);
    }

    // @ADR-f06a-phat-hanh-vong-doi-010 (ADR-f06a-phat-hanh-vong-doi-009, OQ-T1): học viên đã kết thúc coaching → kết thúc được phase đang
    // chạy, phase kế tiếp quá hẹn KHÔNG chạy
    [Fact]
    public async Task ADR010_Ended_student_phase_ends_without_starting_the_next()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));
        _student.ChangeCoachingStatus(CoachingStatus.Ended, "Hết gói", Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        Assert.True((await EndAsync(phase2, D(12, 10))).IsSuccess);

        Assert.Equal((PhaseStatus.Ended, PhaseStatus.Scheduled), (phase2.Status, phase3.Status));
    }

    // @ADR-f06a-phat-hanh-vong-doi-010: thiếu version → 400 phase.version_required; lưu đụng rowversion → 409 phase.version_conflict;
    // đụng UX_Phases_ProgramId_Running → 409 phase.conflict
    [Fact]
    public async Task ADR010_Version_and_write_conflicts()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        Assert.Equal("phase.version_required", (await EndAsync(phase2, D(12, 4), version: null)).Error!.Code);

        _unitOfWork.Throw = new ConcurrencyConflictException(new InvalidOperationException("rowversion"));
        Assert.Equal("phase.version_conflict", (await EndAsync(phase2, D(12, 4))).Error!.Code);

        var other = Add(LifecyclePhases.Running(_program, "Phase khác", D(11, 10)));
        _unitOfWork.Throw = new UniqueConstraintException(new InvalidOperationException("2601"));
        Assert.Equal("phase.conflict", (await EndAsync(other, D(12, 4))).Error!.Code);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~EndPhaseHandlerTests"`
Expected: FAIL — lỗi biên dịch `EndPhaseHandler` / `EndPhaseCommand` không tồn tại.

- [ ] **Step 4: Hiện thực lỗi mới, `PhaseOverlap.FirstClash`, `EndPhaseHandler` + DI (xanh)**

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — thay khối:
```csharp
    // @BR-f05a-phase-buoi-tap-030
    public static readonly Error NotDraft =
        new("phase.not_draft", "Chỉ xoá được phase Nháp.", ErrorKind.Conflict);
```
bằng:
```csharp
    // @BR-f05a-phase-buoi-tap-030
    public static readonly Error NotDraft =
        new("phase.not_draft", "Chỉ xoá được phase Nháp.", ErrorKind.Conflict);

    // @BR-f06a-phat-hanh-vong-doi-025: nextStart chỉ là "today" | "scheduled" (null = "today")
    public static readonly Error NextStartInvalid =
        new("phase.next_start_invalid", "Ngày bắt đầu phase kế tiếp chỉ có thể là hôm nay hoặc ngày đã hẹn.");

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do kết thúc tuỳ chọn, tối đa 500 ký tự sau trim
    public static readonly Error EndReasonTooLong =
        new("phase.end_reason_too_long", "Lý do kết thúc tối đa 500 ký tự.");
```

`backend/src/Coaching.Application/Plans/PhaseOverlap.cs` — file đã có `FindAsync` (F05a) và `Find(Phase, IReadOnlyList<Phase>, IReadOnlyCollection<Guid>?)` (Task 1; cả hai cùng kết thúc bằng dòng `return clash is null ? null : PhaseErrors.Overlaps(…)` nên KHÔNG dùng dòng đó làm anchor). Làm hai việc:
1) Chèn `FirstClash` ngay TRƯỚC dấu `}` đóng class (sau method `Find` của Task 1).
2) Cho `Find` của Task 1 dùng lại `FirstClash` (một định nghĩa "chồng ngày trên danh sách đã nạp" — `Find` trả `Error` phase.overlaps cho publish, `FirstClash` trả `Phase` để `end` biết tên phase bị chồng cho `overlapsPhaseName`): thay thân `Find` (từ `ArgumentNullException.ThrowIfNull(phase);` tới hết `return clash is null ? null : PhaseErrors.Overlaps(clash.Name, clash.StartDate, clash.EndDate);` bên trong `Find`) bằng
```csharp
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(programPhases);
        var clash = FirstClash(phase, programPhases.Where(p => p.ProgramId == phase.ProgramId).ToList(), exceptIds ?? [], start);
        return clash is null ? null : PhaseErrors.Overlaps(clash.Name, clash.StartDate, clash.EndDate);
```
Chạy lại `PublishPhaseHandlerTests` (Task 1) sau khi sửa — phải vẫn xanh.

Method mới:
```csharp

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-026: như <see cref="FindAsync"/> nhưng so trên
    /// <paramref name="programPhases"/> đã nạp sau khoá (thấy thay đổi chưa lưu — phase vừa kết thúc không còn Running). Bỏ chính
    /// <paramref name="phase"/> và <paramref name="exceptIds"/>. <paramref name="start"/> != null → so khoảng thử
    /// [start, start + 7×Weeks − 1] (end: phase kế tiếp nếu bắt đầu hôm nay) thay cho khoảng hiện tại. Trả phase Đã lên lịch / Đang chạy đầu
    /// tiên (theo ngày bắt đầu) chung ngày, hoặc null.
    /// </summary>
    public static Phase? FirstClash(Phase phase, IReadOnlyList<Phase> programPhases, IReadOnlyCollection<Guid> exceptIds,
        DateOnly? start = null)
    {
        var from = start ?? phase.StartDate;
        var to = start is null ? phase.EndDate : PhaseCalendar.EndDate(from, phase.Weeks);
        return programPhases
            .Where(p => p.Id != phase.Id && !exceptIds.Contains(p.Id)
                && p.Status is PhaseStatus.Scheduled or PhaseStatus.Running)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .FirstOrDefault(p => p.OverlapsWith(from, to)); // chồng ngày đối xứng
    }
```

`backend/src/Coaching.Application/Plans/Commands/EndPhase.cs` (tạo mới):
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011: thân POST …/end. <see cref="NextStart"/>: "today" | "scheduled" | null (= "today") — ngày bắt đầu của
/// phase kế tiếp nếu nó chạy trong cùng lần kết thúc (BR-f06a-phat-hanh-vong-doi-025). <see cref="Reason"/>: lý do kết thúc tuỳ chọn, tối đa
/// 500 ký tự sau trim (@BR-f06a-phat-hanh-vong-doi-023, OQ-07).
/// </summary>
public sealed record EndPhaseCommand(string? Version, string? NextStart = null, string? Reason = null);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-026: phase kế tiếp vừa chạy trong cùng lần kết thúc.
/// <see cref="KeptScheduledStart"/> = coach chọn/mặc định hôm nay nhưng khoảng ngày mới sẽ chồng <see cref="OverlapsPhaseName"/> → hệ thống
/// giữ ngày đã hẹn (OQ-08).
/// </summary>
public sealed record EndPhaseNextDto(Guid PhaseId, string PhaseName, DateOnly StartDate, bool KeptScheduledStart, string? OverlapsPhaseName);

/// <summary>@ADR-f06a-phat-hanh-vong-doi-011: 200 của POST …/end — phase vừa kết thúc (version mới) + phase kế tiếp (null = không có).</summary>
public sealed record EndPhaseResultDto(PhaseDetailDto Phase, EndPhaseNextDto? Next);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-010 NFR-f06a-phat-hanh-vong-doi-003: kết thúc phase Đang chạy và (nếu có) cho phase kế tiếp đến hạn chạy —
/// MỘT transaction dưới khoá chương trình (ADR-f06a-phat-hanh-vong-doi-003): bị từ chối / hỏng ở bất kỳ bước nào (kể cả lúc lưu) thì không
/// phase nào đổi, không dòng lịch sử nào.
/// </summary>
public sealed class EndPhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock)
{
    public const string NextStartToday = "today";
    public const string NextStartScheduled = "scheduled";
    public const int ReasonMaxLength = 500;

    public async Task<Result<EndPhaseResultDto>> HandleAsync(Guid id, EndPhaseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // @BR-f06a-phat-hanh-vong-doi-025: kiểm trước mọi thứ (kể cả khi chương trình không có phase kế tiếp)
        if (command.NextStart is not (null or NextStartToday or NextStartScheduled))
            return PhaseErrors.NextStartInvalid;
        var keepScheduledDate = command.NextStart == NextStartScheduled;

        // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn — trim, rỗng → null; > 500 ký tự → 400, kiểm trước khi khoá/đổi gì
        var reason = string.IsNullOrWhiteSpace(command.Reason) ? null : command.Reason.Trim();
        if (reason is { Length: > ReasonMaxLength })
            return PhaseErrors.EndReasonTooLong;

        try
        {
            // mọi bước nạp nằm TRONG delegate: execution strategy có thể chạy lại sau ChangeTracker.Clear()
            return await unitOfWork.ExecuteInTransactionAsync<EndPhaseResultDto>(async token =>
            {
                // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác coi như không tồn tại
                if (await phases.GetForUpdateAsync(id, coach.Id, version, token) is not { } phase)
                    return PhaseErrors.NotFound;
                if (await students.GetAsync(phase.StudentId, coach.Id, token) is not { } student)
                    return StudentErrors.NotFound;

                await phases.LockProgramAsync(phase.ProgramId, token); // @ADR-f06a-phat-hanh-vong-doi-003
                var programPhases = await phases.ListInProgramForUpdateAsync(phase.ProgramId, token);
                var today = clock.Today;

                // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-022: chỉ Running; sai → 409
                var ended = PhaseLifecycle.Try(() => phase.End(today));
                if (!ended.IsSuccess)
                    return ended.Error!;

                // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-027: phase vừa End không còn Running trong bộ nhớ → quy tắc tự chuyển
                // chọn phase Đã lên lịch đã tới/quá hẹn, sớm nhất; phase hẹn sau hôm nay không bị đụng. Học viên Ended: không kích hoạt
                // (ADR-f06a-phat-hanh-vong-doi-009 / OQ-T1)
                (Phase Phase, PhaseTransition Transition, string? OverlapsName)? started = null;
                if (student.CoachingStatus != CoachingStatus.Ended && PhaseSchedule.NextToActivate(programPhases, today) is { } next)
                {
                    // @BR-f06a-phat-hanh-vong-doi-025: "scheduled" → giữ ngày đã hẹn; không chọn / "today" → thử bắt đầu hôm nay.
                    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08): khoảng ngày bắt đầu hôm nay chồng phase Đã lên lịch khác (bỏ phase vừa kết thúc và
                    // chính next) → KHÔNG từ chối: bắt đầu theo ngày đã hẹn và báo coach tên phase bị chồng — ADR-f06a-phat-hanh-vong-doi-010
                    var clash = keepScheduledDate ? null : PhaseOverlap.FirstClash(next, programPhases, [phase.Id], start: today);
                    var start = keepScheduledDate || clash is not null ? next.StartDate : today;
                    started = (next, next.Activate(today, start), clash?.Name);
                }

                // @ADR-f06a-phat-hanh-vong-doi-007: ghi lịch sử SAU mọi kiểm tra; phase kế tiếp ghi do coach (coach đã chọn ngày — OQ-T3);
                // @BR-f06a-phat-hanh-vong-doi-023: lý do (nếu có) nằm ở Details của dòng phase.ended
                PhaseAudit.Record(audit, PhaseAudit.Ended, phase, ended.Value, reason);
                if (started is { } activated)
                    PhaseAudit.Record(audit, PhaseAudit.Activated, activated.Phase, activated.Transition);

                await unitOfWork.SaveChangesAsync(token);
                return new EndPhaseResultDto(PhaseDetailDto.From(phase), started is { } s
                    ? new EndPhaseNextDto(s.Phase.Id, s.Phase.Name, s.Phase.StartDate, s.OverlapsName is not null, s.OverlapsName)
                    : null);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // phase vừa được lưu / đổi trạng thái ở nơi khác
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.Conflict; // NFR-f06a-phat-hanh-vong-doi-002: UX_Phases_ProgramId_Running
        }
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — chèn ngay sau dòng `        services.AddScoped<DeletePhaseHandler>(); // @BR-f05a-phase-buoi-tap-030`:
```csharp
        services.AddScoped<EndPhaseHandler>(); // @ADR-f06a-phat-hanh-vong-doi-010
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~EndPhaseHandlerTests"`
Expected: PASS (18 test case: 10 Fact — `BR019_Ending…`, `BR023_Reason_over…`, `BR024…`, `BR025_Other…`, `BR026_Starting…keeps_the_booked_start`, `BR026_Starting…without_a_clash…`, `BR026_Keeping…`, `BR027…`, `ADR010_Ended…`, `ADR010_Version…`; Theory `BR019_Only…` × 3, `BR025_Coach…` × 2, `BR023_Reason_is_optional…` × 3).

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS toàn bộ.

- [ ] **Step 5: Viết integration test cho `POST …/end` (đỏ)**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseEndApiTests.cs` (tạo mới — ngày theo `IClock.Today` thật của host; tạo hết phase nháp trước rồi mới đổi trạng thái bằng SQL):
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Infrastructure.Persistence;
using Coaching.Infrastructure.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>@ADR-f06a-phat-hanh-vong-doi-010: kết thúc phase + phase kế tiếp qua API thật.</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseEndApiTests(ApiFactory factory)
{
    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    private static string EndUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/end";

    private static async Task<HttpResponseMessage> EndAsync(HttpClient client, PhaseDetailDto current, string? nextStart = null,
        string? reason = null) =>
        await client.PostAsJsonAsync(EndUrl(current.Id), new { version = current.Version, nextStart, reason });

    /// <summary>200 EndPhaseResultDto (phase vừa kết thúc + phase kế tiếp).</summary>
    private static async Task<EndPhaseResultDto> ResultAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<EndPhaseResultDto>())!;
    }

    private Task<PhaseDetailDto> DraftAsync(HttpClient admin, Guid studentId, string name, DateOnly start, int weeks = 4) =>
        PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command(name, start, weeks));

    /// <summary>Số dòng lịch sử <paramref name="action"/> của phase do coach ghi (ActorUserId có giá trị).</summary>
    private Task<int> AuditAsync(Guid phaseId, string action) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()} AND [Action] = {action} AND [ActorUserId] IS NOT NULL");

    /// <summary>Mọi dòng lịch sử của phase, bất kể hành động / người ghi.</summary>
    private Task<int> AnyAuditAsync(Guid phaseId) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()}");

    private async Task<(string Status, DateOnly? EndedOn)> InDbAsync(Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var phase = await db.Phases.AsNoTracking().SingleAsync(p => p.Id == phaseId);
        return (phase.Status.ToString(), phase.EndedOn);
    }

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-023: kết thúc (không lý do) → 200
    // EndPhaseResultDto: phase Kết thúc, ngày kết thúc thực tế = hôm nay (giờ VN), version mới, không phase kế tiếp; một dòng lịch sử do coach
    [Fact]
    public async Task BR019_Coach_ends_a_running_phase()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-10));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        var current = await PhaseRequests.GetAsync(admin, phase2.Id);

        var result = await ResultAsync(await EndAsync(admin, current));

        var ended = result.Phase;
        Assert.Null(result.Next);
        Assert.Equal(("Ended", (DateOnly?)Today), (ended.Status, ended.EndedOn));
        Assert.NotEqual(current.Version, ended.Version);
        Assert.Equal(("Ended", (DateOnly?)Today), await InDbAsync(phase2.Id));
        Assert.Equal(1, await AuditAsync(phase2.Id, "phase.ended"));

        // @BR-f06a-phat-hanh-vong-doi-022: kết thúc lần nữa → 409, ngày kết thúc giữ nguyên
        await PhaseRequests.AssertProblemAsync(await EndAsync(admin, ended), HttpStatusCode.Conflict, "phase.end_not_running");
    }

    // NFR-f06a-phat-hanh-vong-doi-003 @ADR-f06a-phat-hanh-vong-doi-010: lần kết thúc hỏng ở bước lưu (version cũ → 409 phase.version_conflict)
    // SAU khi phase kế tiếp quá hẹn đã chạy trong bộ nhớ → rollback cả hai: phase 2 vẫn chạy, phase 3 vẫn đã lên lịch, không dòng lịch sử
    // nào; kết thúc lại bằng version mới → phase 3 chạy từ hôm nay, hai dòng lịch sử do coach (BR-024)
    [Fact]
    public async Task NFR003_Failed_end_changes_nothing_then_ending_again_works()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-31)); // hết dự kiến T-4
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-3));  // quá hẹn, T-3…T+24
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        var stale = await PhaseRequests.GetAsync(admin, phase2.Id);
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running"); // UPDATE → rowversion tăng

        var rejected = await EndAsync(admin, stale, "today");

        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal(("Running", (DateOnly?)null), await InDbAsync(phase2.Id));
        Assert.Equal(("Scheduled", (DateOnly?)null), await InDbAsync(phase3.Id));
        Assert.Equal(0, await AnyAuditAsync(phase2.Id));
        Assert.Equal(0, await AnyAuditAsync(phase3.Id));

        var result = await ResultAsync(await EndAsync(admin, await PhaseRequests.GetAsync(admin, phase2.Id), "today"));

        Assert.Equal("Ended", result.Phase.Status);
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", Today, false, null), result.Next);
        var next = await PhaseRequests.GetAsync(admin, phase3.Id);
        Assert.Equal(("Running", Today), (next.Status, next.StartDate));
        Assert.Equal(1, await AuditAsync(phase2.Id, "phase.ended"));
        Assert.Equal(1, await AuditAsync(phase3.Id, "phase.activated"));
    }

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08) @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-027: phase 3 quá hẹn (T-3…T+24) bắt
    // đầu hôm nay sẽ chồng phase 4 (hẹn T+25) → không từ chối: phase 3 chạy theo ngày đã hẹn, kết quả báo keptScheduledStart + tên phase 4;
    // phase 4 giữ Đã lên lịch; hai dòng lịch sử do coach
    [Fact]
    public async Task BR026_Next_phase_keeps_its_booked_start_when_today_would_overlap()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-31)); // hết dự kiến T-4
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-3));  // T-3…T+24
        var phase4 = await DraftAsync(admin, student.Id, "Phase 4", Today.AddDays(25));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        await PhaseRequests.SetStatusAsync(factory, phase4.Id, "Scheduled");

        var result = await ResultAsync(await EndAsync(admin, await PhaseRequests.GetAsync(admin, phase2.Id), "today"));

        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", Today.AddDays(-3), true, "Phase 4"), result.Next);
        var next = await PhaseRequests.GetAsync(admin, phase3.Id);
        Assert.Equal(("Running", Today.AddDays(-3)), (next.Status, next.StartDate));
        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, phase4.Id)).Status);
        Assert.Equal(1, await AuditAsync(phase2.Id, "phase.ended"));
        Assert.Equal(1, await AuditAsync(phase3.Id, "phase.activated"));
    }

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn — > 500 ký tự → 400 phase.end_reason_too_long, phase vẫn chạy; lý do (đã trim)
    // nằm ở dòng lịch sử "Đang chạy → Kết thúc"
    [Fact]
    public async Task BR023_Optional_reason_is_limited_and_kept_in_history()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-10));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        var current = await PhaseRequests.GetAsync(admin, phase2.Id);

        var tooLong = await EndAsync(admin, current, reason: new string('a', 501));

        await PhaseRequests.AssertProblemAsync(tooLong, HttpStatusCode.BadRequest, "phase.end_reason_too_long");
        Assert.Equal("Lý do kết thúc tối đa 500 ký tự.", await PhaseRequests.TitleAsync(tooLong));
        Assert.Equal(("Running", (DateOnly?)null), await InDbAsync(phase2.Id));

        await ResultAsync(await EndAsync(admin, current, reason: "  Học viên chấn thương vai  "));

        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, phase2.Id), r => r.Action == PhaseAudit.Ended);
        Assert.Equal(("Running", "Ended", "Học viên chấn thương vai"), (row.From, row.To, row.Reason));
    }

    // @BR-f06a-phat-hanh-vong-doi-025: nextStart khác "today" / "scheduled" → 400, phase vẫn chạy
    [Fact]
    public async Task BR025_Other_next_start_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-10));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");

        var response = await EndAsync(admin, await PhaseRequests.GetAsync(admin, phase2.Id), Today.AddDays(-1).ToString("yyyy-MM-dd"));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.next_start_invalid");
        Assert.Equal(("Running", (DateOnly?)null), await InDbAsync(phase2.Id));
    }

    // @ADR-f06a-phat-hanh-vong-doi-010 (ADR-f06a-phat-hanh-vong-doi-009, OQ-T1): học viên đã kết thúc coaching → kết thúc được phase đang
    // chạy, phase kế tiếp quá hẹn không chạy
    [Fact]
    public async Task ADR010_Ended_student_phase_ends_without_starting_the_next()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-30));
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-2));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, "Ended");

        var response = await EndAsync(admin, await PhaseRequests.GetAsync(admin, phase2.Id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Ended", (await InDbAsync(phase2.Id)).Status);
        Assert.Equal("Scheduled", (await InDbAsync(phase3.Id)).Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-021: phase đang chạy quá ngày kết thúc dự kiến không tự kết thúc — đọc danh sách / chi tiết, worker quét
    [Fact]
    public async Task BR021_Running_phase_past_its_planned_end_keeps_running()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-40)); // hết dự kiến T-13
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");

        Assert.Equal("Running", (await PhaseRequests.ListAsync(admin, student.Id)).Single().Status);
        Assert.Equal("Running", (await PhaseRequests.GetAsync(admin, phase2.Id)).Status);
        await factory.Services.GetRequiredService<PhaseActivationWorker>().RunOnceAsync();
        Assert.Equal(("Running", (DateOnly?)null), await InDbAsync(phase2.Id));
    }

    // NFR-f06a-phat-hanh-vong-doi-005: học viên gọi /api/admin → 403; phase của coach khác → 404 phase.not_found
    [Fact]
    public async Task NFR005_Only_the_owning_coach_can_end()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-10));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        var current = await PhaseRequests.GetAsync(admin, phase2.Id);

        var asStudent = await EndAsync(await ExerciseRequests.StudentClientAsync(factory), current);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var asOtherCoach = await EndAsync(otherCoach, current);

        Assert.Equal(HttpStatusCode.Forbidden, asStudent.StatusCode);
        await PhaseRequests.AssertProblemAsync(asOtherCoach, HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal("Running", (await InDbAsync(phase2.Id)).Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-010: version cũ (phase vừa được ghi ở nơi khác) → 409 phase.version_conflict, phase vẫn chạy
    [Fact]
    public async Task ADR010_Stale_version_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-10));
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        var stale = await PhaseRequests.GetAsync(admin, phase2.Id);
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running"); // UPDATE → rowversion tăng

        await PhaseRequests.AssertProblemAsync(await EndAsync(admin, stale), HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal("Running", (await InDbAsync(phase2.Id)).Status);
    }

    // NFR-f06a-phat-hanh-vong-doi-002 NFR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-003 (tech-design §6 "end song song
    // RunAsync"): coach kết thúc phase 2 đúng lúc tự chuyển chạy cho cùng chương trình → khoá chương trình tuần tự hoá hai đường: kết thúc
    // thành công, phase 3 (quá hẹn) Đang chạy đúng một lần, đúng một dòng "phase.activated", chương trình ≤ 1 phase Đang chạy
    [Fact]
    public async Task NFR002_End_in_parallel_with_activation_runs_the_next_phase_once()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase2 = await DraftAsync(admin, student.Id, "Phase 2", Today.AddDays(-31)); // T-31…T-4
        var phase3 = await DraftAsync(admin, student.Id, "Phase 3", Today.AddDays(-3));  // quá hẹn, không chồng phase 2
        await PhaseRequests.SetStatusAsync(factory, phase2.Id, "Running");
        await PhaseRequests.SetStatusAsync(factory, phase3.Id, "Scheduled");
        var current = await PhaseRequests.GetAsync(admin, phase2.Id);   // phase đang xem Running → không tự chuyển khi đọc
        Guid programId;
        await using (var read = factory.Services.CreateAsyncScope())
            programId = await read.ServiceProvider.GetRequiredService<AppDbContext>().Phases.AsNoTracking()
                .Where(p => p.Id == phase2.Id).Select(p => p.ProgramId).SingleAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var activation = scope.ServiceProvider.GetRequiredService<PhaseActivation>();
        var ending = EndAsync(admin, current, "scheduled");
        var running = activation.RunAsync(programId);
        await Task.WhenAll(ending, running);

        Assert.Equal(HttpStatusCode.OK, (await ending).StatusCode);
        Assert.Equal("Ended", (await InDbAsync(phase2.Id)).Status);
        Assert.Equal("Running", (await InDbAsync(phase3.Id)).Status);
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phase3.Id.ToString()} AND [Action] = 'phase.activated'"));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [Phases] WHERE [ProgramId] = {programId} AND [Status] = 'Running'"));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseEndApiTests"`
Expected: FAIL — mọi `POST …/end` trả 404/405 (chưa có action), trừ `BR021_…` (đã xanh nhờ Task 3).

- [ ] **Step 6: Thêm action `End` vào `PhasesController` (xanh)**

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — chèn ngay **trước** khối:
```csharp
    // @BR-f05a-phase-buoi-tap-030
    [HttpDelete("{id:guid}")]
```
đoạn:
```csharp
    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-023 @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-026
    // @ADR-f06a-phat-hanh-vong-doi-010: kết thúc phase đang chạy (+ phase kế tiếp đến hạn chạy trong cùng transaction); 200 EndPhaseResultDto
    // (phase vừa kết thúc — version mới — và phase kế tiếp, có cờ giữ ngày hẹn)
    [HttpPost("{id:guid}/end")]
    [ProducesResponseType<EndPhaseResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> End(Guid id, [FromBody] EndPhaseCommand command, [FromServices] EndPhaseHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseEndApiTests"`
Expected: PASS (10 test — gồm `NFR003_Failed_end_changes_nothing_then_ending_again_works`, `BR026_Next_phase_keeps_its_booked_start_when_today_would_overlap`, `BR023_Optional_reason_is_limited_and_kept_in_history`, `NFR002_End_in_parallel_with_activation_runs_the_next_phase_once`).

- [ ] **Step 7: Step bindings acceptance cho BR-019…027 (đỏ → xanh)**

Trước khi viết, chạy để thấy step chưa bind:
Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f06a-phat-hanh-vong-doi-019|Category=BR-f06a-phat-hanh-vong-doi-020|Category=BR-f06a-phat-hanh-vong-doi-021|Category=BR-f06a-phat-hanh-vong-doi-022|Category=BR-f06a-phat-hanh-vong-doi-023|Category=BR-f06a-phat-hanh-vong-doi-024|Category=BR-f06a-phat-hanh-vong-doi-025|Category=BR-f06a-phat-hanh-vong-doi-026|Category=BR-f06a-phat-hanh-vong-doi-027)&Category!=web&Category!=manual"`
Expected: FAIL — các câu "coach kết thúc phase …" (+ "với lý do …"), "phase … đã kết thúc…", "phase … đang chạy, bắt đầu/tuần 1 …", "việc kết thúc bị từ chối …", "dòng lịch sử … lý do …", "coach được báo đã giữ ngày hẹn …", "coach không nhận thông báo giữ ngày hẹn" báo "No matching step definition" (`… ở dạng nháp`, `… vẫn đã kết thúc` là step của Task 1). BR-021 đã xanh (chỉ dùng step Task 1).

Lệnh kết thúc trong acceptance dùng `PhaseLifecycleApi.TryEndAsync(phase, nextStart, reason)` của Task 1 (GET bản mới nhất lấy version → POST `…/end` `{ version, nextStart, reason }`, ghi `ctx.LastResponse`) — KHÔNG tạo `PhaseEndApi` riêng. Then "coach được báo …" đọc `ctx.LastResponse` (`EndPhaseResultDto`) — các Then đọc phase (GET qua `PhaseApi`) không ghi đè `LastResponse`.

`backend/tests/Coaching.Acceptance/Steps/PhaseEndSteps.cs` (tạo mới):
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F06a Task 4 — kết thúc phase và phase kế tiếp (BR-f06a-phat-hanh-vong-doi-019…027). Given trạng thái phase, "hôm nay là …",
/// "thời điểm hiện tại là …", "phase … đang chạy / vẫn đang chạy / vẫn đã lên lịch (bắt đầu …) / vẫn là nháp", "coach đã kết thúc phase …"
/// và bước phát hành là step dùng chung của Task 1. Then đọc chi tiết phase (GET — Status, EndedOn, StartDate, WeekRanges), lịch sử
/// (GET …/history — Reason) hoặc kết quả lệnh kết thúc (ctx.LastResponse — EndPhaseResultDto).
/// </summary>
[Binding]
public sealed class PhaseEndSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseLifecycleApi end)
{
    private const string Q = @"""([^""]*)""";
    private const string Date = @"""(\d\d/\d\d/\d{4})""";

    private static readonly IReadOnlyDictionary<string, string> Statuses = new Dictionary<string, string>
    {
        ["Nháp"] = "Draft",
        ["Đã lên lịch"] = "Scheduled",
        ["Đang chạy"] = "Running",
        ["Kết thúc"] = "Ended",
    };

    /// <summary>Dòng lịch sử duy nhất của phase có (from, to) theo câu "Đang chạy → Kết thúc".</summary>
    private async Task<PhaseHistoryItemDto> HistoryRowAsync(string phaseName, string transition)
    {
        var parts = transition.Split(" → ");
        Assert.Equal(2, parts.Length);
        var (from, to) = (Statuses[parts[0]], Statuses[parts[1]]);
        return Assert.Single(await end.HistoryAsync(phaseName), r => r.From == from && r.To == to);
    }

    /// <summary>200 của lệnh kết thúc vừa gửi (When) — EndPhaseResultDto.</summary>
    private async Task<EndPhaseResultDto> EndResultAsync()
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        return (await ctx.LastResponse.Content.ReadFromJsonAsync<EndPhaseResultDto>())!;
    }

    // Given `học viên "…" có phase "…" ở dạng nháp` là step của Task 1 (PhaseLifecycleSteps.HasDraftPhase) — KHÔNG bind lại (ambiguous).

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-024: coach không chọn ngày cho phase kế tiếp (nextStart null = hôm nay)
    [When(@"^coach kết thúc phase " + Q + "$")]
    public Task End(string phaseName) => end.TryEndAsync(phaseName, null);

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn — không gửi lý do (reason null)
    [When(@"^coach kết thúc phase " + Q + " mà không ghi lý do$")]
    public Task EndWithoutReason(string phaseName) => end.TryEndAsync(phaseName, null);

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): gửi kèm lý do
    [When(@"^coach kết thúc phase " + Q + " với lý do " + Q + "$")]
    public Task EndWithReason(string phaseName, string reason) => end.TryEndAsync(phaseName, null, reason);

    // @BR-f06a-phat-hanh-vong-doi-025 @BR-f06a-phat-hanh-vong-doi-026
    [When(@"^coach kết thúc phase " + Q
        + " và (không chọn ngày cho phase kế tiếp|giữ ngày đã hẹn cho phase kế tiếp|chọn bắt đầu phase kế tiếp hôm nay)$")]
    public Task EndWithChoice(string phaseName, string choice) => end.TryEndAsync(phaseName, choice switch
    {
        "giữ ngày đã hẹn cho phase kế tiếp" => EndPhaseHandler.NextStartScheduled,
        "chọn bắt đầu phase kế tiếp hôm nay" => EndPhaseHandler.NextStartToday,
        _ => null,
    });

    // @BR-f06a-phat-hanh-vong-doi-025: một ngày cụ thể (không phải "today"/"scheduled") — gửi dạng yyyy-MM-dd như web sẽ gửi nếu cho nhập ngày
    [When(@"^coach kết thúc phase " + Q + " và chọn ngày " + Date + " cho phase kế tiếp$")]
    public Task EndWithDate(string phaseName, string date) =>
        end.TryEndAsync(phaseName, StepText.ParseDate(date).ToString("yyyy-MM-dd"));

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-027
    [Then(@"^phase " + Q + " đã kết thúc$")]
    public async Task IsEnded(string phaseName)
    {
        var phase = await phases.GetAsync(phaseName);
        Assert.Equal("Ended", phase.Status);
        Assert.NotNull(phase.EndedOn);
    }

    // Then `phase "…" vẫn đã kết thúc` là step của Task 1 (PhaseLifecycleSteps.StillEnded) — KHÔNG bind lại (ambiguous).

    // @BR-f06a-phat-hanh-vong-doi-020: ngày kết thúc thực tế = ngày coach kết thúc (giờ VN)
    [Then(@"^phase " + Q + " đã kết thúc, ngày kết thúc " + Date + "$")]
    public async Task EndedOn(string phaseName, string date)
    {
        var phase = await phases.GetAsync(phaseName);
        Assert.Equal(("Ended", (DateOnly?)StepText.ParseDate(date)), (phase.Status, phase.EndedOn));
    }

    // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-026
    [Then(@"^phase " + Q + " đang chạy, bắt đầu " + Date + "$")]
    public async Task RunningFrom(string phaseName, string date)
    {
        var phase = await phases.GetAsync(phaseName);
        Assert.Equal(("Running", StepText.ParseDate(date)), (phase.Status, phase.StartDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-025: tuần 1 = 7 ngày từ ngày bắt đầu thật của phase kế tiếp
    [Then(@"^phase " + Q + " đang chạy, tuần 1 từ " + Date + " đến " + Date + "$")]
    public async Task RunningFirstWeek(string phaseName, string from, string to)
    {
        var phase = await phases.GetAsync(phaseName);
        var week1 = phase.WeekRanges.Single(w => w.Number == 1);
        Assert.Equal(("Running", StepText.ParseDate(from), StepText.ParseDate(to)), (phase.Status, week1.Start, week1.End));
    }

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-022
    [Then(@"^việc kết thúc bị từ chối vì phase không đang chạy$")]
    public Task RejectedNotRunning() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.end_not_running");

    // @BR-f06a-phat-hanh-vong-doi-025
    [Then(@"^việc kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ$")]
    public Task RejectedNextStart() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.next_start_invalid");

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): dòng "Đang chạy → Kết thúc" không có lý do
    [Then(@"^dòng lịch sử " + Q + " của phase " + Q + " không có lý do$")]
    public async Task HistoryWithoutReason(string transition, string phaseName) =>
        Assert.Null((await HistoryRowAsync(phaseName, transition)).Reason);

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do coach ghi được lưu cùng dòng kết thúc
    [Then(@"^dòng lịch sử " + Q + " của phase " + Q + " có lý do " + Q + "$")]
    public async Task HistoryWithReason(string transition, string phaseName, string reason) =>
        Assert.Equal(reason, (await HistoryRowAsync(phaseName, transition)).Reason);

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08): bắt đầu hôm nay sẽ chồng phase hẹn sau nữa → phase kế tiếp chạy theo ngày đã hẹn, kết quả
    // báo keptScheduledStart + tên phase bị chồng
    [Then(@"^coach được báo đã giữ ngày hẹn " + Date + " vì chồng phase " + Q + "$")]
    public async Task KeptScheduledDate(string date, string other)
    {
        var next = (await EndResultAsync()).Next;
        Assert.NotNull(next);
        Assert.Equal((true, StepText.ParseDate(date), other), (next.KeptScheduledStart, next.StartDate, next.OverlapsPhaseName));
    }

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08): không chồng → không có thông báo giữ ngày hẹn
    [Then(@"^coach không nhận thông báo giữ ngày hẹn$")]
    public async Task NoKeptNotice()
    {
        var next = (await EndResultAsync()).Next;
        Assert.False(next?.KeptScheduledStart ?? false);
        Assert.Null(next?.OverlapsPhaseName);
    }
}
```

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f06a-phat-hanh-vong-doi-019|Category=BR-f06a-phat-hanh-vong-doi-020|Category=BR-f06a-phat-hanh-vong-doi-021|Category=BR-f06a-phat-hanh-vong-doi-022|Category=BR-f06a-phat-hanh-vong-doi-023|Category=BR-f06a-phat-hanh-vong-doi-024|Category=BR-f06a-phat-hanh-vong-doi-025|Category=BR-f06a-phat-hanh-vong-doi-026|Category=BR-f06a-phat-hanh-vong-doi-027)&Category!=web&Category!=manual"`
Expected: PASS — 18 scenario (019: 1 + Outline 3; 020: Outline 2; 021: 1; 022: 1; 023: 2; 024: 2; 025: Outline 2 + 1; 026: 2; 027: 1).

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f06a-phat-hanh-vong-doi-015|Category=BR-f06a-phat-hanh-vong-doi-016|Category=BR-f06a-phat-hanh-vong-doi-017|Category=BR-f06a-phat-hanh-vong-doi-018|Category=NFR-f06a-phat-hanh-vong-doi-001)&Category!=web&Category!=manual"`
Expected: PASS (9 scenario của Task 3 — không ambiguous với step mới).

- [ ] **Step 8: Hồi quy + commit**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS.

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS.

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Coaching.Api.IntegrationTests.Plans"`
Expected: PASS.

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "Category!=web&Category!=manual"`
Expected: PASS mọi feature trừ scenario F06a của Rule BR-028…035, NFR-002/003/005/006 chưa bind (Task 5) — chỉ được báo Undefined/Pending, không Failed, không Ambiguous.

Run: `git status --short database/`
Expected: trống.

```bash
git add backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Application/Plans/PhaseErrors.cs \
  backend/src/Coaching.Application/Plans/PhaseOverlap.cs backend/src/Coaching.Application/Plans/Commands/EndPhase.cs \
  backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs \
  backend/tests/Coaching.Domain.Tests/Plans/PhaseEndTests.cs backend/tests/Coaching.Application.Tests/Plans/EndPhaseHandlerTests.cs \
  backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseEndApiTests.cs \
  backend/tests/Coaching.Acceptance/Steps/PhaseEndSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): F06a T4 kết thúc phase và chạy phase kế tiếp

Phase.End (EndedOn theo giờ VN); POST /api/admin/phases/{id}/end {version, nextStart, reason} → EndPhaseResultDto: một transaction
dưới khoá chương trình, lý do tuỳ chọn lưu cùng dòng lịch sử kết thúc, phase kế tiếp đến hạn chạy từ hôm nay hoặc ngày đã hẹn — bắt
đầu hôm nay mà chồng phase hẹn sau nữa thì giữ ngày hẹn và báo coach; lịch sử 2 dòng.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```


### Task 5: Thu hồi, xoá và sửa theo trạng thái — `Phase.Unschedule`, `POST …/unschedule`, `SavePhaseHandler` theo trạng thái

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/Phase.cs` (+ `Unschedule()`; gọi `EnsureEditable()` ở đầu 7 mutator).
- Consumes (không sửa): `backend/src/Coaching.Application/Plans/PhaseLifecycle.cs` (`Check(Action)` của Task 1), `backend/src/Coaching.Domain/Plans/PublishBlocker.cs` (`PhaseBlockers.ForScheduledSave(Phase)` của Task 1).
- Create: `backend/src/Coaching.Application/Plans/Commands/UnschedulePhase.cs`.
- Modify: `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` (nhánh theo trạng thái — ADR-008).
- Modify: `backend/src/Coaching.Application/DependencyInjection.cs` (`UnschedulePhaseHandler`).
- Modify: `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` (action `Unschedule`).
- Verify-only: `backend/src/Coaching.Application/Plans/Commands/DeletePhase.cs` — giữ nguyên (đã thoả BR-029: 409 `phase.not_draft`); chỉ thêm test.
- Test: `backend/tests/Coaching.Domain.Tests/Plans/PhaseEditLockTests.cs` (mới); `backend/tests/Coaching.Api.IntegrationTests/Plans/{PhaseEditLifecycleRequests,PhaseEditLifecycleTests}.cs` (mới); `backend/tests/Coaching.Acceptance/Steps/PhaseEditLifecycleSteps.cs` (mới).

**Interfaces:**
- Consumes (giả định — chữ ký theo tech-design, do task trước tạo; implementer kiểm bằng `grep` trước khi bắt đầu, lệch thì sửa chỗ gọi cho khớp, KHÔNG đổi chữ ký của task trước):
  ```csharp
  // Task 1 — Domain/Plans/PhaseTransition.cs (ADR-001)
  public sealed record PhaseTransition(PhaseStatus From, PhaseStatus To, DateOnly StartDate, DateOnly? EndedOn);
  // Task 1 — Domain/Plans/PublishBlocker.cs (ADR-002); Code ∈ "no_sessions" | "session_without_exercises" | "session_unscheduled"
  public sealed record PublishBlocker(string Code, string Message, IReadOnlyList<string> Sessions);
  // Task 1 — Domain/Plans/Phase.cs
  public PhaseTransition Publish(DateOnly today, bool programHasRunning, bool startToday);
  public IReadOnlyList<PublishBlocker> PublishBlockers();                 // trả MỌI vi phạm (không xét ngày — BR-006, OQ-04)
  public void EnsureEditable();   // Running → DomainException("phase.not_editable", "Phase đang chạy chỉ xem được, chưa sửa được.")
                                  // Ended   → DomainException("phase.not_editable", "Phase đã kết thúc, không sửa được.")
  public DateOnly? EndedOn { get; }
  // Task 4 — Domain/Plans/Phase.cs
  public PhaseTransition End(DateOnly today);
  // Task 1 — Application/Plans/PhaseErrors.cs
  public static readonly IReadOnlySet<string> StateConflictCodes; // chứa PhaseStateCodes.{PublishNotDraft, PublishRunningExists, EndNotRunning, UnscheduleNotScheduled, NotEditable}
  public static Error NotPublishable(IReadOnlyList<PublishBlocker> blockers); // 400 "phase.not_publishable" + Extensions["issues"] = [{ code, text, sessions }]
  public static readonly Error Conflict;  // 409 "phase.conflict" (vi phạm UX_Phases_ProgramId_Running)
  // Task 1 — Application/Plans/PhaseLifecycle.cs
  internal static class PhaseLifecycle
  {
      public static Result<PhaseTransition> Try(Func<PhaseTransition> transition);
      public static Error? Check(Action action);   // cho EnsureEditable — Task 5 dùng Check, KHÔNG thêm overload Try(Action)
  }
  // Task 1 — Domain/Plans/PhaseTransition.cs: PhaseStateCodes.UnscheduleNotScheduled = "phase.unschedule_not_scheduled",
  //          PhaseStateCodes.NotEditable = "phase.not_editable" (Unschedule ném bằng hằng này)
  // Task 1 — Domain/Plans/PublishBlocker.cs (@BR-f06a-phat-hanh-vong-doi-031): 3 mã về buổi (cùng danh sách với PublishBlockers())
  public static class PhaseBlockers { public static IReadOnlyList<PublishBlocker> ForScheduledSave(Phase phase); }
  // Task 1 — Application/Plans/PhaseAudit.cs (ADR-007): Details JSON {"from","to","startDate","endedOn"}
  public static class PhaseAudit
  {
      public const string Unscheduled = "phase.unscheduled";
      public const string ScheduledEdited = "phase.scheduled_edited";
      public static void Record(IAuditLog audit, string action, Phase phase, PhaseTransition transition);       // actor = coach
      public static void RecordScheduledEdit(IAuditLog audit, Phase phase);       // phase.scheduled_edited, from = to = Scheduled
  }
  // Task 1 — Domain/Plans/IPhaseRepository.cs (ADR-003)
  Task LockProgramAsync(Guid programId, CancellationToken ct = default);                         // ném nếu không có transaction
  Task<IReadOnlyList<Phase>> ListInProgramForUpdateAsync(Guid programId, CancellationToken ct = default); // tracked
  // Task 3 — Application/Plans/PhaseActivation.cs (ADR-004), đăng ký Scoped
  public sealed class PhaseActivation { public Phase? ActivateDue(IReadOnlyList<Phase> programPhases, DateOnly today, CoachingStatus coachingStatus); }
  // Task 1 — API: GET /api/admin/phases/{id}/history → PhaseHistoryItemDto[] { occurredAt, action, from, to, startDate, endedOn, bySystem, actorName, reason }
  //          POST /api/admin/phases/{id}/publish { version, startToday } → 200 PhaseDetailDto
  ```
  Acceptance (Task 1 sở hữu binding — Task 5 KHÔNG bind lại): `Background` "hôm nay là "dd/MM/yyyy" theo giờ Việt Nam"; Given `học viên "…" có phase nháp "…" bắt đầu "…", N tuần, đủ buổi và bài` (seed có buổi **"Push"** và **"Legs"**, mỗi buổi ≥ 1 bài, đã xếp thứ — Task 5 dựa vào hai tên buổi này), `học viên "…" có phase "…" đã lên lịch bắt đầu "…"`, `học viên "…" có phase "…" đang chạy từ "…", N tuần`, `học viên "…" có phase "…" đã kết thúc ngày "…"`, `thời điểm hiện tại là "dd/MM/yyyy HH:mm" theo giờ Việt Nam`; Then `phase "…" vẫn đã lên lịch bắt đầu "…"`, `phase "…" vẫn đang chạy`, `lịch sử của phase "…" không có dòng nào`. Các Given này ghi Id phase vào `PhaseApi.Ids` theo tên và đặt `PhaseApi.CurrentStudent`/`CurrentPhase`. F05a/F05c sẵn có: `PhaseDraftSteps.Delete` ("coach xoá phase "…""), `PhaseApi`, `PhaseCloneApi.TryCloneAsync/CloneOfAsync`, `PlanExerciseApi` (static `Drafts/Keep/NewRow/Ordered`), `StudentApi.EnsureAsync`, `StepText.ParseDate/VietnamDate`.
- Produces:
  ```csharp
  // Domain/Plans/Phase.cs — @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-001
  public PhaseTransition Unschedule();   // Scheduled → Draft, giữ nội dung + StartDate; khác → DomainException("phase.unschedule_not_scheduled", "Chỉ thu hồi được phase đã lên lịch.")
  // + EnsureEditable() là lệnh đầu của UpdateInfo, ReplaceSessions(3 tham số), ReplaceMenu, PinOriginalMenu, ReplaceSupplements, SetTargets, SetCheckInMetrics


  // Application/Plans/Commands/UnschedulePhase.cs — @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-011
  public sealed record UnschedulePhaseCommand(string? Version);
  public sealed class UnschedulePhaseHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
      IAuditLog audit, IUnitOfWork unitOfWork)
  {
      public Task<Result<PhaseDetailDto>> HandleAsync(Guid id, UnschedulePhaseCommand command, CancellationToken ct = default);
  }
  // Thứ tự kiểm: coach → version null/hỏng → 400 phase.version_required → [transaction] GetForUpdateAsync null → 404 phase.not_found
  //   → Unschedule qua PhaseLifecycle.Try (409 phase.unschedule_not_scheduled) → học viên Ended → 409 phase.student_ended (ADR-009)
  //   → LockProgramAsync → audit phase.unscheduled → SaveChanges (rowversion cũ → 409 phase.version_conflict) → 200 PhaseDetailDto.

  // Application/Plans/Commands/SavePhase.cs — @ADR-f06a-phat-hanh-vong-doi-008 (chữ ký HandleAsync KHÔNG đổi; constructor thêm IClock, IAuditLog, PhaseActivation)
  public sealed class SavePhaseHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
      IExerciseRepository exercises, IExerciseCategoryRepository categories, IFoodRepository foods, IUnitOfWork unitOfWork,
      IClock clock, IAuditLog audit, PhaseActivation activation);
  // Thứ tự: coach → version → [transaction] GetForUpdateAsync → EnsureEditable (409 phase.not_editable) → học viên Ended (409)
  //   → Scheduled: LockProgramAsync → (thân/menu kiểm như cũ) → áp thay đổi → Scheduled: PhaseBlockers.ForScheduledSave (400 phase.not_publishable + issues)
  //   → PhaseOverlap (409 phase.overlaps) → Scheduled: audit phase.scheduled_edited + PhaseActivation.ActivateDue
  //   → SaveChanges (409 version_conflict / phase.conflict / FK). Draft: như F05 (không khoá, không audit).

  // Api/Controllers/Admin/PhasesController.cs
  [HttpPost("{id:guid}/unschedule")]
  public Task<IActionResult> Unschedule(Guid id, [FromBody] UnschedulePhaseCommand command, [FromServices] UnschedulePhaseHandler handler,
      CancellationToken cancellationToken);   // 200 PhaseDetailDto
  ```
  Test helpers:
  ```csharp
  // IntegrationTests/Plans/PhaseEditLifecycleRequests.cs
  internal static class PhaseEditLifecycleRequests
  {
      public static DateOnly VietnamToday { get; }                       // ngày VN theo đồng hồ thật (ApiFactory không thay TimeProvider)
      public static string UnscheduleUrl(Guid id); public static string HistoryUrl(Guid id);
      public static Task<(StudentDetailDto Student, PhaseDetailDto Phase)> ReadyPhaseAsync(HttpClient admin,
          StudentDetailDto? student = null, string name = "Phase 3", DateOnly? start = null);
      //   (học viên mới nếu null) + phase nháp 4 tuần, 2 buổi/tuần: "Push" (Thứ Hai, 1 bài) + "Legs" (Thứ Tư, 1 bài); mặc định bắt đầu hôm nay + 30
      public static Task<List<(string Code, string[] Sessions)>> IssuesAsync(HttpResponseMessage response); // extensions "issues" của phase.not_publishable
      public static Task SetStateAsync(ApiFactory factory, Guid id, string status, DateOnly? endedOn = null); // UPDATE thẳng (thoả CK_Phases_EndedOn)
      public static Task<HttpResponseMessage> UnscheduleAsync(HttpClient client, Guid id, string? version);
      public static Task<List<JsonElement>> HistoryAsync(HttpClient client, Guid id);
      public static List<SessionDraft> Drafts(PhaseDetailDto phase);   // = SessionExerciseRequests.Drafts
      public static string Content(PhaseDetailDto phase);              // chữ ký nội dung (tên, ngày, tuần, buổi + bài + liều) để so "không đổi"
  }
  ```

**Owns:** `@BR-f06a-phat-hanh-vong-doi-028`, `@BR-f06a-phat-hanh-vong-doi-029`, `@BR-f06a-phat-hanh-vong-doi-030`, `@BR-f06a-phat-hanh-vong-doi-031`, `@BR-f06a-phat-hanh-vong-doi-032`, `@BR-f06a-phat-hanh-vong-doi-033`, `@BR-f06a-phat-hanh-vong-doi-035` | `@ADR-f06a-phat-hanh-vong-doi-008`, `@ADR-f06a-phat-hanh-vong-doi-009`
Covers NFR: `NFR-f06a-phat-hanh-vong-doi-005` cho `POST …/unschedule` (coach khác → 404, học viên → 403).

**Lệch / Giả định (ghi rõ cho reviewer):**
- Tech-design đặt test `SavePhaseLifecycleTests` ở Application.Tests; Task 5 đặt kiểm hành vi lưu theo trạng thái ở **integration** (`PhaseEditLifecycleTests`) vì `SavePhaseHandler` cần `GetForUpdateAsync`, `LockProgramAsync`, transaction và rowversion thật — `FakePhaseRepository` chưa cài các method này (đang `NotImplementedException`). Phần thuần (`PhaseBlockers.ForScheduledSave`, `PhaseLifecycle.Check`) đã có test ở Task 1 — Task 5 không thêm Application test.
- `EnsureEditable` do Task 1 tạo ("khung"); Task 5 sở hữu BR-032/033 nên chịu trách nhiệm gọi nó ở **cả 7 mutator** (Step 2). Method nào Task 1 đã gọi sẵn thì giữ nguyên, không thêm lần hai (`grep -n "EnsureEditable();" Phase.cs` trước khi sửa).
- `SavePhaseHandler` kiểm `EnsureEditable` trước học viên Ended (bảng lỗi tech-design: `not_editable` đứng trên `student_ended`); phase Nháp/Đã lên lịch của học viên Ended vẫn 409 `phase.student_ended` như F05a.
- Toàn bộ `SavePhaseHandler` chạy trong `ExecuteInTransactionAsync` (kể cả Nháp — không khoá, không audit): cần nạp phase **trong** delegate (execution strategy có thể chạy lại sau `ChangeTracker.Clear()`), và chỉ biết trạng thái sau khi nạp.
- Step "coach đổi ngày bắt đầu của phase "…" thành "…"" dùng ở BR-015 (Rule của Task 3) và BR-032 (Task 5): **chỉ Task 5 bind** (`PhaseEditLifecycleSteps.ChangeStart` — cần `RememberAsync` cho các Then "giữ nội dung cũ" của BR-032; Task 3 đã bỏ binding trùng để tránh Ambiguous). Scenario BR-015 "Đổi ngày bắt đầu của phase đã lên lịch về hôm nay thì phase chạy" thiếu step từ Task 3 tới Task 5 (fail tạm chấp nhận) và xanh từ Task 5 (nhờ `ActivateDue` trong nhánh Scheduled, Then đọc lại cũng tự chuyển).
- Integration dựng Scheduled/Running/Ended bằng `UPDATE` thẳng (`SetStateAsync`, đặt `EndedOn` cho Ended để thoả `CK_Phases_EndedOn`) — không phụ thuộc chữ ký helper integration của Task 1; Scheduled luôn có ngày bắt đầu ≥ hôm nay + 30 nên activation-on-read (Task 3) không đụng.

Ghi chú bind step (regex neo `^…$`, `Q = @"""([^""]*)"""`, `D = @"""(\d\d/\d\d/\d{4})"""`; đã kiểm `PhaseDraftSteps`, `PhaseCloneSteps`, `PhaseCloneSessionSteps` — câu mới đều khác đuôi/đầu):

| Step trong living doc (Rule) | Binding |
|---|---|
| `học viên "…" có phase "…" đã lên lịch bắt đầu "…"` / `… đang chạy từ "…", N tuần` / `… đã kết thúc ngày "…"` (028, 029, 031, 032, 033, 035) | Task 1 (không bind lại) |
| `phase "…" vẫn đã lên lịch bắt đầu "…"` (030), `phase "…" vẫn đang chạy` (028) | Task 1 |
| `thời điểm hiện tại là "…" theo giờ Việt Nam` (035), `lịch sử của phase "…" không có dòng nào` (035) | Task 1 |
| `coach xoá phase "…"` (029) | F05a `PhaseDraftSteps.Delete` |
| `coach thu hồi phase "…"` (028) | **mới** `PhaseEditLifecycleSteps.Unschedule` |
| `coach đã thu hồi phase "…"` (029 — Given) | **mới** `Unscheduled` |
| `phase "…" là nháp, bắt đầu "…", nội dung không đổi` (028) | **mới** `IsDraftUnchanged` |
| `việc thu hồi bị từ chối vì phase không ở trạng thái đã lên lịch` (028) | **mới** `UnscheduleRejected` |
| `việc xoá bị từ chối vì phase đã phát hành` (029) | **mới** `DeleteRejected` |
| `phase "…" vẫn còn trong chương trình` / `phase "…" không còn trong chương trình` (029) | **mới** `StillInProgram` / `NoLongerInProgram` |
| `học viên "…" có phase "…" đã lên lịch bắt đầu "…" có bài "…" trong buổi "…"` (030) | **mới** `ScheduledWithExercise` |
| `coach lưu phase "…" với bài "…" thay cho "…"` (030) | **mới** `SaveSwap` |
| `buổi "…" của phase đó có bài "…"` (030) | **mới** `SessionHasExercise` |
| `coach lưu phase "…" với buổi "…" không còn bài nào` (031) | **mới** `SaveEmptySession` |
| `coach lưu phase "…" với thêm một bài vào buổi "…"` (031, 035) | **mới** `SaveAppend` |
| `việc lưu bị từ chối, nêu buổi thiếu bài "…"` (031) | **mới** `RejectedMissingExercises` |
| `phase "…" giữ nội dung cũ` / `phase "…" không đổi` (031 / 032) | **mới** `KeepsContent` (một method, hai attribute) |
| `phase "…" được lưu và vẫn đã lên lịch` (031) | **mới** `SavedStillScheduled` |
| `coach lưu phase "…" với số set của một bài thay đổi` (032) | **mới** `SaveSets` |
| `coach đổi ngày bắt đầu của phase "…" thành "…"` (032; BR-015 của Task 3 dùng lại) | **mới** `ChangeStart` |
| `việc lưu bị từ chối vì phase đang chạy` / `… vì phase đã kết thúc` (032 / 033) | **mới** `SaveRejectedLocked` (`(đang chạy\|đã kết thúc)`) |
| `phase "…" vẫn bắt đầu "…"` (032) | **mới** `StillStarts` |
| `coach lưu phase "…" với tên mới "…"` / `phase "…" giữ tên cũ` (033) | **mới** `SaveName` / `KeepsName` |
| `coach có học viên "…"` (033) | **mới** `HasStudent` |
| `coach nhân bản phase "…" cho học viên "…" với ngày bắt đầu "…"` (033) | **mới** `CloneTo` (dùng `PhaseCloneApi.TryCloneAsync`) |
| `học viên "…" có thêm phase nháp "…"` (033) | **mới** `HasNewDraft` |
| `phase "…" của học viên "…" vẫn đã kết thúc` (033) | **mới** `StillEndedOf` |
| `lịch sử của phase "…" có thêm một dòng "sửa phase đã lên lịch" do coach "…" lúc "…"` (035) | **mới** `HistoryHasScheduledEdit` |

- [ ] **Step 1: Viết Domain test — thu hồi và khoá sửa theo trạng thái**

Kiểm trước: `grep -n "public PhaseTransition Publish\|public PhaseTransition End\|public void EnsureEditable\|public IReadOnlyList<PublishBlocker> PublishBlockers" backend/src/Coaching.Domain/Plans/Phase.cs` — phải ra đủ 4 dòng (Task 1, 4).

`backend/tests/Coaching.Domain.Tests/Plans/PhaseEditLockTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>F06a Task 5 — thu hồi (BR-028) và sửa theo trạng thái (BR-030, 032, 033) ở aggregate Phase.</summary>
public sealed class PhaseEditLockTests
{
    /// <summary>Thứ Sáu 04/12/2026 — "hôm nay" của living doc.</summary>
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static readonly Guid Bench = Guid.NewGuid();
    private static readonly Guid Squat = Guid.NewGuid();

    private static ExerciseSnapshot? Library(Guid id) =>
        id == Bench ? new ExerciseSnapshot("Bench press", "Ngực", "Barbell", null)
        : id == Squat ? new ExerciseSnapshot("Back squat", "Đùi trước", "Barbell", null)
        : null;

    private static SessionDraft Session(string name, int weekday, Guid exercise) =>
        new(null, name, null, null, null, null, weekday, [new SessionExerciseDraft(null, exercise, null, null, null, null, null, null)]);

    /// <summary>Phase nháp đủ buổi (Push Thứ Hai, Legs Thứ Tư), bắt đầu <paramref name="start"/>, 4 tuần.</summary>
    private static Phase Ready(DateOnly start)
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("Phase 3", start, 4, 2, "Giữ nhịp giảm 0,2–0,3 kg/tuần.", null));
        phase.ReplaceSessions([Session("Push", 0, Bench), Session("Legs", 2, Squat)], Library, _ => PlanDose.Default);
        return phase;
    }

    /// <summary>Đã lên lịch 08/12/2026 (phát hành 04/12, chương trình không có phase chạy).</summary>
    private static Phase Scheduled()
    {
        var phase = Ready(new DateOnly(2026, 12, 8));
        phase.Publish(Today, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        return phase;
    }

    /// <summary>Đang chạy từ 10/11/2026 (phát hành 04/12, chương trình không có phase chạy — BR-012).</summary>
    private static Phase Running()
    {
        var phase = Ready(new DateOnly(2026, 11, 10));
        phase.Publish(Today, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Running, phase.Status);
        return phase;
    }

    private static Phase Ended()
    {
        var phase = Running();
        phase.End(Today);
        Assert.Equal(PhaseStatus.Ended, phase.Status);
        return phase;
    }

    private static Phase InState(string state) => state switch
    {
        "Running" => Running(),
        "Ended" => Ended(),
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    /// <summary>Chữ ký nội dung: thông tin + buổi + bài (để so "không đổi").</summary>
    private static string Content(Phase p) =>
        $"{p.Name}|{p.StartDate}|{p.Weeks}|{p.SessionsPerWeek}|{p.Goal}|{p.ScheduleNote}|" + string.Join(";", p.Sessions.Select(s =>
            $"{s.Name}@{s.Weekday}:" + string.Join(",", s.Exercises.OrderBy(e => e.Position).Select(e => $"{e.Snapshot.Name}x{e.Dose.Sets}"))));

    private static DomainException Rejected(Action action) => Assert.Throws<DomainException>(action);

    // @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-001: thu hồi phase Đã lên lịch → Nháp, giữ ngày bắt đầu và nội dung
    [Fact]
    public void BR028_Unschedule_returns_a_scheduled_phase_to_draft_keeping_start_and_content()
    {
        var phase = Scheduled();
        var before = Content(phase);

        var transition = phase.Unschedule();

        Assert.Equal(PhaseStatus.Draft, phase.Status);
        Assert.Equal(new DateOnly(2026, 12, 8), phase.StartDate);
        Assert.Equal(before, Content(phase));
        Assert.Null(phase.EndedOn);
        Assert.Equal(new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Draft, new DateOnly(2026, 12, 8), null), transition);
    }

    // @BR-f06a-phat-hanh-vong-doi-028: chỉ phase Đã lên lịch thu hồi được — Nháp, Đang chạy, Kết thúc bị từ chối, phase giữ nguyên
    [Theory]
    [InlineData("Draft")]
    [InlineData("Running")]
    [InlineData("Ended")]
    public void BR028_Only_a_scheduled_phase_can_be_unscheduled(string state)
    {
        var phase = state == "Draft" ? Ready(new DateOnly(2026, 12, 8)) : InState(state);
        var status = phase.Status;

        var error = Rejected(() => phase.Unschedule());

        Assert.Equal(("phase.unschedule_not_scheduled", "Chỉ thu hồi được phase đã lên lịch."), (error.Code, error.Message));
        Assert.Equal(status, phase.Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-030: nội dung phase Đã lên lịch sửa được như phase Nháp (đổi bài, đổi thông tin) và vẫn Đã lên lịch
    [Fact]
    public void BR030_A_scheduled_phase_can_be_edited_like_a_draft()
    {
        var phase = Scheduled();
        var push = phase.Sessions.Single(s => s.Name == "Push");

        phase.ReplaceSessions(
            [new SessionDraft(push.Id, "Push", null, null, null, null, 0,
                [new SessionExerciseDraft(null, Squat, 4, null, null, null, null, null)]),
             Session("Legs", 2, Squat)],
            Library, _ => PlanDose.Default);
        phase.UpdateInfo(new PhaseInfo("Phase 3 sửa", phase.StartDate, phase.Weeks, phase.SessionsPerWeek, phase.Goal, null));
        phase.SetCheckInMetrics(CheckInMetric.None);

        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        Assert.Equal("Phase 3 sửa", phase.Name);
        Assert.Equal("Back squat", Assert.Single(phase.Sessions.Single(s => s.Name == "Push").Exercises).Snapshot.Name);
    }

    // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033: mọi mutator của phase Đang chạy / Kết thúc ném phase.not_editable
    // và phase giữ nguyên (EnsureEditable là lệnh đầu tiên — không có đường sửa lén)
    [Theory]
    [InlineData("Running", "Phase đang chạy chỉ xem được, chưa sửa được.")]
    [InlineData("Ended", "Phase đã kết thúc, không sửa được.")]
    public void BR032_BR033_Running_and_ended_phases_reject_every_change(string state, string message)
    {
        var phase = InState(state);
        var before = Content(phase);
        var (targets, metrics, supplements) = (phase.Targets, phase.CheckInMetrics, phase.Supplements.Count);
        var push = phase.Sessions.Single(s => s.Name == "Push");
        Action[] changes =
        [
            () => phase.UpdateInfo(new PhaseInfo("Phase 2 sửa", phase.StartDate, phase.Weeks, phase.SessionsPerWeek, phase.Goal, null)),
            () => phase.UpdateInfo(new PhaseInfo(phase.Name, new DateOnly(2026, 11, 17), phase.Weeks, phase.SessionsPerWeek, phase.Goal, null)),
            () => phase.ReplaceSessions(
                [new SessionDraft(push.Id, "Push", null, null, null, null, 0,
                    [new SessionExerciseDraft(push.Exercises.Single().Id, Bench, 5, null, null, null, null, null)]),
                 Session("Legs", 2, Squat)],
                Library, _ => PlanDose.Default),
            () => phase.ReplaceSessions([]),
            () => phase.ReplaceMenu([], _ => null),
            () => phase.PinOriginalMenu(),
            () => phase.ReplaceSupplements([new SupplementDraft("Creatine", "5 gram", "PreWorkout", null)]),
            () => phase.SetTargets(ActivityTargets.Empty),
            () => phase.SetCheckInMetrics(CheckInMetric.None),
        ];

        foreach (var change in changes)
        {
            var error = Rejected(change);
            Assert.Equal(("phase.not_editable", message), (error.Code, error.Message));
        }

        Assert.Equal(before, Content(phase));
        Assert.Equal((targets, metrics, supplements), (phase.Targets, phase.CheckInMetrics, phase.Supplements.Count));
    }

    // @BR-f06a-phat-hanh-vong-doi-033: nhân bản phase đã Kết thúc vẫn được — bản mới là Nháp, nguồn không đổi
    [Fact]
    public void BR033_An_ended_phase_can_still_be_cloned()
    {
        var phase = Ended();
        var before = Content(phase);

        var clone = phase.CloneTo(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 12, 8));

        Assert.Equal(PhaseStatus.Draft, clone.Status);
        Assert.Equal((PhaseStatus.Ended, before), (phase.Status, Content(phase)));
    }
}
```

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseEditLockTests"`
Expected: FAIL — build lỗi `CS1061: 'Phase' does not contain a definition for 'Unschedule'`.

- [ ] **Step 2: Cài `Phase.Unschedule` và gọi `EnsureEditable` ở mọi mutator**

Kiểm trước: `grep -n "EnsureEditable();" backend/src/Coaching.Domain/Plans/Phase.cs` — method nào đã có lời gọi (Task 1) thì bỏ qua đúng chỗ đó.

`backend/src/Coaching.Domain/Plans/Phase.cs` — chèn `EnsureEditable();` làm lệnh đầu tiên của 7 mutator (phần còn lại giữ nguyên):
```csharp
    public void UpdateInfo(PhaseInfo info)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        ArgumentNullException.ThrowIfNull(info);
```
```csharp
    public void ReplaceSessions(IReadOnlyList<SessionDraft> sessions, Func<Guid, ExerciseSnapshot?> snapshotFor,
        Func<Guid, PlanDose> defaultDoseFor)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        ArgumentNullException.ThrowIfNull(sessions);
```
(`ReplaceSessions(IReadOnlyList<SessionDraft>)` một tham số gọi sang overload này nên không chèn.)
```csharp
    public void ReplaceMenu(IReadOnlyList<MealDraft> meals, Func<Guid, FoodSnapshot?> snapshotFor)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        ArgumentNullException.ThrowIfNull(meals);
```
```csharp
    public void PinOriginalMenu()
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        var meals = Meals;
```
```csharp
    public void ReplaceSupplements(IReadOnlyList<SupplementDraft> drafts)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        ArgumentNullException.ThrowIfNull(drafts);
```
```csharp
    public void SetTargets(ActivityTargets targets)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        ArgumentNullException.ThrowIfNull(targets);
```
```csharp
    public void SetCheckInMetrics(CheckInMetric metrics)
    {
        EnsureEditable(); // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033
        if ((metrics & ~global::Coaching.Domain.Plans.CheckInMetrics.All) != 0)
```

Thêm method ngay sau `EnsureEditable()` (của Task 1):
```csharp
    /// <summary>
    /// @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-001: thu hồi phase Đã lên lịch về Nháp — giữ nguyên nội dung và
    /// ngày bắt đầu (OQ-09). Trạng thái khác → phase.unschedule_not_scheduled (Application map 409 qua PhaseLifecycle).
    /// </summary>
    public PhaseTransition Unschedule()
    {
        if (Status != PhaseStatus.Scheduled)
            throw new DomainException(PhaseStateCodes.UnscheduleNotScheduled, "Chỉ thu hồi được phase đã lên lịch.");
        Status = PhaseStatus.Draft;
        return new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Draft, StartDate, null);
    }
```

Run: `cd backend && dotnet test tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS toàn bộ Domain.Tests (8 test mới của `PhaseEditLockTests`; `PhaseCloneTests`, `PhaseMenuTests`, `SessionExerciseTests`… vẫn xanh vì chỉ dùng phase Nháp).

- [ ] **Step 3: Kiểm hợp đồng Task 1 dùng ở task này (không viết code mới)**

`PhaseBlockers.ForScheduledSave(Phase)` (Domain, `PublishBlocker.cs` — 3 mã về buổi, không xét ngày, @BR-f06a-phat-hanh-vong-doi-031) và `PhaseLifecycle.Check(Action) : Error?` (Application) đã có từ Task 1 kèm test (`PhasePublishBlockerTests`, `PhaseLifecycleMappingTests`). Task 5 **KHÔNG** tạo `Application/Plans/PhaseBlockers.cs` (trùng tên type `PhaseBlockers` giữa `Coaching.Domain.Plans` và `Coaching.Application.Plans` → CS0104 ambiguous ở mọi file `using` cả hai) và **KHÔNG** thêm overload `PhaseLifecycle.Try(Action)` (dùng `Check`).

Run (Git Bash, từ root repo):
```bash
grep -n "public static IReadOnlyList<PublishBlocker> ForScheduledSave(Phase phase)" backend/src/Coaching.Domain/Plans/PublishBlocker.cs
grep -n "public static Error? Check(Action action)" backend/src/Coaching.Application/Plans/PhaseLifecycle.cs
grep -n "PhaseStateCodes.UnscheduleNotScheduled\|PhaseStateCodes.NotEditable" backend/src/Coaching.Application/Plans/PhaseErrors.cs
grep -n "public static void RecordScheduledEdit(IAuditLog audit, Phase phase)" backend/src/Coaching.Application/Plans/PhaseAudit.cs
```
Expected: mỗi lệnh in ≥ 1 dòng. Thiếu → dừng, báo lệch hợp đồng với Task 1.

Run: `cd backend && dotnet test tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PhaseLifecycleMappingTests"` và `cd backend && dotnet test tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhasePublishBlockerTests"`
Expected: PASS (test của Task 1, không đổi).

- [ ] **Step 4: (gộp vào Step 3 — không còn việc riêng)**

- [ ] **Step 5: Viết integration test — thu hồi, xoá, lưu theo trạng thái, lịch sử sửa**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseEditLifecycleRequests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F06a Task 5 — dựng phase đủ buổi, đặt trạng thái thẳng trong DB, thu hồi, đọc lịch sử.</summary>
internal static class PhaseEditLifecycleRequests
{
    /// <summary>ApiFactory dùng đồng hồ thật — "hôm nay" theo giờ Việt Nam như VietnamClock.</summary>
    public static DateOnly VietnamToday => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

    public static string UnscheduleUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/unschedule";

    public static string HistoryUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/history";

    /// <summary>
    /// Phase nháp đủ buổi để phát hành: 4 tuần, 2 buổi/tuần — "Push" (Thứ Hai, 1 bài) + "Legs" (Thứ Tư, 1 bài). Mặc định học viên mới,
    /// bắt đầu hôm nay + 30 (Scheduled đặt bằng SetStateAsync không bị activation-on-read đụng tới).
    /// </summary>
    public static async Task<(StudentDetailDto Student, PhaseDetailDto Phase)> ReadyPhaseAsync(HttpClient admin,
        StudentDetailDto? student = null, string name = "Phase 3", DateOnly? start = null)
    {
        student ??= await StudentRequests.CreateAsync(admin);
        var bench = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Bench press"));
        var squat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Back squat"), "Đùi trước", "Barbell");
        var created = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command(name, start ?? VietnamToday.AddDays(30), weeks: 4, sessionsPerWeek: 2));
        var phase = await SessionExerciseRequests.SaveOkAsync(admin, created,
        [
            new SessionDraft(null, "Push", null, null, null, null, 0, [SessionExerciseRequests.Row(bench.Id)]),
            new SessionDraft(null, "Legs", null, null, null, null, 2, [SessionExerciseRequests.Row(squat.Id)]),
        ]);
        return (student, phase);
    }

    /// <summary>Đặt trạng thái thẳng trong DB (thoả CK_Phases_EndedOn: chỉ Ended có EndedOn). Version đổi → GET lại trước khi lưu.</summary>
    public static async Task SetStateAsync(ApiFactory factory, Guid id, string status, DateOnly? endedOn = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (status == "Ended")
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [Phases] SET [Status] = {status}, [EndedOn] = {endedOn ?? VietnamToday} WHERE [Id] = {id}");
        else
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [Phases] SET [Status] = {status}, [EndedOn] = NULL WHERE [Id] = {id}");
    }

    public static Task<HttpResponseMessage> UnscheduleAsync(HttpClient client, Guid id, string? version) =>
        client.PostAsJsonAsync(UnscheduleUrl(id), new { version });

    public static async Task<List<JsonElement>> HistoryAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<List<JsonElement>>(HistoryUrl(id)))!;

    public static List<SessionDraft> Drafts(PhaseDetailDto phase) => SessionExerciseRequests.Drafts(phase);

    /// <summary>Chữ ký nội dung (thông tin + buổi + bài + liều) để so "không đổi" — bỏ qua version và trạng thái.</summary>
    public static string Content(PhaseDetailDto p) => JsonSerializer.Serialize(new
    {
        p.Name, p.StartDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote,
        Sessions = p.Sessions.OrderBy(s => s.Position).Select(s => new
        {
            s.Name, s.Weekday,
            Exercises = s.Exercises.OrderBy(e => e.Position).Select(e => new { e.ExerciseId, e.Name, e.Sets, e.Reps, e.Rir, e.RestSeconds }),
        }),
    });

    /// <summary>`issues` của ProblemDetails phase.not_publishable (extensions làm phẳng ra cấp gốc).</summary>
    public static async Task<List<(string Code, string[] Sessions)>> IssuesAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("issues").EnumerateArray()
            .Select(i => (i.GetProperty("code").GetString()!,
                i.GetProperty("sessions").EnumerateArray().Select(s => s.GetString()!).ToArray()))
            .ToList();
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseEditLifecycleTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using R = Coaching.Api.IntegrationTests.Plans.PhaseEditLifecycleRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseEditLifecycleTests(ApiFactory factory)
{
    private async Task<(HttpClient Admin, StudentDetailDto Student, PhaseDetailDto Phase)> InStateAsync(string status)
    {
        var admin = await factory.AdminClientAsync();
        var (student, ready) = await R.ReadyPhaseAsync(admin);
        if (status != "Draft")
            await R.SetStateAsync(factory, ready.Id, status);
        return (admin, student, await PhaseRequests.GetAsync(admin, ready.Id));
    }

    private static async Task<PhaseDetailDto> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    // ---------- Thu hồi ----------

    // @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-007: Đã lên lịch → Nháp, giữ ngày bắt đầu và nội dung, version mới,
    // một dòng lịch sử phase.unscheduled của coach
    [Fact]
    public async Task BR028_Unschedule_returns_a_scheduled_phase_to_draft()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");

        var draft = await OkAsync(await R.UnscheduleAsync(admin, scheduled.Id, scheduled.Version));

        Assert.Equal(("Draft", scheduled.StartDate), (draft.Status, draft.StartDate));
        Assert.NotEqual(scheduled.Version, draft.Version);
        Assert.Equal(R.Content(scheduled), R.Content(await PhaseRequests.GetAsync(admin, scheduled.Id)));
        var row = Assert.Single(await R.HistoryAsync(admin, scheduled.Id));
        Assert.Equal("phase.unscheduled", row.GetProperty("action").GetString());
        Assert.Equal(("Scheduled", "Draft"), (row.GetProperty("from").GetString(), row.GetProperty("to").GetString()));
        Assert.False(row.GetProperty("bySystem").GetBoolean());
    }

    // @BR-f06a-phat-hanh-vong-doi-028: Nháp / Đang chạy / Kết thúc → 409 phase.unschedule_not_scheduled, không đổi gì, không lịch sử
    [Theory]
    [InlineData("Draft")]
    [InlineData("Running")]
    [InlineData("Ended")]
    public async Task BR028_Only_a_scheduled_phase_can_be_unscheduled(string status)
    {
        var (admin, _, phase) = await InStateAsync(status);

        var response = await R.UnscheduleAsync(admin, phase.Id, phase.Version);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.unschedule_not_scheduled");
        Assert.Equal("Chỉ thu hồi được phase đã lên lịch.", await PhaseRequests.TitleAsync(response));
        Assert.Equal(status, (await PhaseRequests.GetAsync(admin, phase.Id)).Status);
        Assert.Empty(await R.HistoryAsync(admin, phase.Id));
    }

    // @ADR-f06a-phat-hanh-vong-doi-011: thu hồi bắt buộc version lúc mở — thiếu → 400, cũ → 409; phase vẫn Đã lên lịch
    [Fact]
    public async Task ADR011_Unschedule_needs_the_current_version()
    {
        var admin = await factory.AdminClientAsync();
        var (_, ready) = await R.ReadyPhaseAsync(admin);
        await R.SetStateAsync(factory, ready.Id, "Scheduled");

        await PhaseRequests.AssertProblemAsync(await R.UnscheduleAsync(admin, ready.Id, null),
            HttpStatusCode.BadRequest, "phase.version_required");
        await PhaseRequests.AssertProblemAsync(await R.UnscheduleAsync(admin, ready.Id, ready.Version),
            HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, ready.Id)).Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-009: học viên đã kết thúc coaching → thu hồi 409 phase.student_ended, phase giữ nguyên
    [Fact]
    public async Task ADR009_Unschedule_is_rejected_for_an_ended_student()
    {
        var (admin, student, scheduled) = await InStateAsync("Scheduled");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, "Ended");

        await PhaseRequests.AssertProblemAsync(await R.UnscheduleAsync(admin, scheduled.Id, scheduled.Version),
            HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, scheduled.Id)).Status);
    }

    // NFR-f06a-phat-hanh-vong-doi-005: coach khác → 404 phase.not_found; học viên → 403; phase giữ nguyên
    [Fact]
    public async Task NFR005_Only_the_owning_coach_can_unschedule()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var studentClient = await ExerciseRequests.StudentClientAsync(factory);

        await PhaseRequests.AssertProblemAsync(await R.UnscheduleAsync(otherCoach, scheduled.Id, scheduled.Version),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await R.UnscheduleAsync(studentClient, scheduled.Id, scheduled.Version)).StatusCode);
        Assert.Equal("Scheduled", (await PhaseRequests.GetAsync(admin, scheduled.Id)).Status);
    }

    // ---------- Xoá ----------

    // @BR-f06a-phat-hanh-vong-doi-029: phase Đã lên lịch / Đang chạy / Kết thúc không xoá được (409 phase.not_draft), vẫn còn
    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Running")]
    [InlineData("Ended")]
    public async Task BR029_Published_phases_cannot_be_deleted(string status)
    {
        var (admin, student, phase) = await InStateAsync(status);

        await PhaseRequests.AssertProblemAsync(await admin.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id)),
            HttpStatusCode.Conflict, "phase.not_draft");
        Assert.Contains(await PhaseRequests.ListAsync(admin, student.Id), p => p.Id == phase.Id);
    }

    // @BR-f06a-phat-hanh-vong-doi-029 @BR-f06a-phat-hanh-vong-doi-028: thu hồi về Nháp rồi xoá được
    [Fact]
    public async Task BR029_Unscheduled_phase_can_then_be_deleted()
    {
        var (admin, student, scheduled) = await InStateAsync("Scheduled");
        await OkAsync(await R.UnscheduleAsync(admin, scheduled.Id, scheduled.Version));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(scheduled.Id))).StatusCode);
        Assert.DoesNotContain(await PhaseRequests.ListAsync(admin, student.Id), p => p.Id == scheduled.Id);
    }

    // ---------- Lưu theo trạng thái ----------

    // @BR-f06a-phat-hanh-vong-doi-030 @BR-f06a-phat-hanh-vong-doi-035 @ADR-f06a-phat-hanh-vong-doi-008: đổi bài trong phase Đã lên lịch →
    // lưu được, vẫn Đã lên lịch, một dòng lịch sử phase.scheduled_edited của coach
    [Fact]
    public async Task BR030_BR035_Scheduled_phase_saves_like_a_draft_and_is_audited()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");
        var incline = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Incline bench press"));
        var sessions = R.Drafts(scheduled)
            .Select(s => s.Name == "Push" ? s with { Exercises = [SessionExerciseRequests.Row(incline.Id)] } : s).ToList();

        var saved = await SessionExerciseRequests.SaveOkAsync(admin, scheduled, sessions);

        Assert.Equal(("Scheduled", scheduled.StartDate), (saved.Status, saved.StartDate));
        Assert.Equal(incline.Name, Assert.Single(saved.Sessions.Single(s => s.Name == "Push").Exercises).Name);
        var row = Assert.Single(await R.HistoryAsync(admin, scheduled.Id));
        Assert.Equal("phase.scheduled_edited", row.GetProperty("action").GetString());
        Assert.Equal(("Scheduled", "Scheduled"), (row.GetProperty("from").GetString(), row.GetProperty("to").GetString()));
        Assert.False(row.GetProperty("bySystem").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("actorName").GetString()));
    }

    // @BR-f06a-phat-hanh-vong-doi-035: lưu phase Nháp không ghi lịch sử
    [Fact]
    public async Task BR035_Saving_a_draft_writes_no_history()
    {
        var (admin, _, draft) = await InStateAsync("Draft");

        await PhaseRequests.SaveOkAsync(admin, draft, c => c with { Goal = "Tăng cơ" });

        Assert.Empty(await R.HistoryAsync(admin, draft.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-031: bỏ hết bài của buổi Legs → 400 phase.not_publishable nêu Legs; buổi chưa xếp thứ → nêu buổi đó;
    // phase giữ nội dung cũ, không lịch sử
    [Fact]
    public async Task BR031_Scheduled_save_that_breaks_publish_conditions_is_rejected()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");

        var emptied = await SessionExerciseRequests.SaveAsync(admin, scheduled,
            R.Drafts(scheduled).Select(s => s.Name == "Legs" ? s with { Exercises = [] } : s).ToList());
        await PhaseRequests.AssertProblemAsync(emptied, HttpStatusCode.BadRequest, "phase.not_publishable");
        var issue = Assert.Single(await R.IssuesAsync(emptied));
        Assert.Equal(("session_without_exercises", new[] { "Legs" }), (issue.Code, issue.Sessions));

        var unplaced = await SessionExerciseRequests.SaveAsync(admin, scheduled,
            R.Drafts(scheduled).Select(s => s.Name == "Legs" ? s with { Weekday = null } : s).ToList());
        await PhaseRequests.AssertProblemAsync(unplaced, HttpStatusCode.BadRequest, "phase.not_publishable");
        Assert.Contains(await R.IssuesAsync(unplaced), i => i.Code == "session_unscheduled" && i.Sessions.SequenceEqual(["Legs"]));

        var after = await PhaseRequests.GetAsync(admin, scheduled.Id);
        Assert.Equal((R.Content(scheduled), "Scheduled"), (R.Content(after), after.Status));
        Assert.Empty(await R.HistoryAsync(admin, scheduled.Id));
    }

    // @BR-f06a-phat-hanh-vong-doi-031: thêm một bài vào buổi Push của phase Đã lên lịch → lưu được, vẫn Đã lên lịch
    [Fact]
    public async Task BR031_Adding_an_exercise_to_a_scheduled_phase_is_saved()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");
        var fly = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Cable fly"));

        var saved = await SessionExerciseRequests.SaveOkAsync(admin, scheduled, R.Drafts(scheduled)
            .Select(s => s.Name == "Push" ? s with { Exercises = [.. s.Exercises, SessionExerciseRequests.Row(fly.Id)] } : s).ToList());

        Assert.Equal("Scheduled", saved.Status);
        Assert.Equal(2, saved.Sessions.Single(s => s.Name == "Push").Exercises.Count);
    }

    // @BR-f06a-phat-hanh-vong-doi-007 @ADR-f06a-phat-hanh-vong-doi-008: đổi ngày phase Đã lên lịch chồng phase Đã lên lịch khác của
    // chương trình → 409 phase.overlaps, giữ ngày cũ
    [Fact]
    public async Task ADR008_Scheduled_save_may_not_overlap_another_published_phase()
    {
        var admin = await factory.AdminClientAsync();
        var start = R.VietnamToday.AddDays(30);
        var (student, first) = await R.ReadyPhaseAsync(admin, start: start);
        var (_, second) = await R.ReadyPhaseAsync(admin, student, "Phase 4", start.AddDays(60));
        await R.SetStateAsync(factory, first.Id, "Scheduled");
        await R.SetStateAsync(factory, second.Id, "Scheduled");
        var current = await PhaseRequests.GetAsync(admin, second.Id);

        var response = await PhaseRequests.SaveAsync(admin, second.Id, PhaseRequests.SaveCommand(current) with { StartDate = start.AddDays(7) });

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal(start.AddDays(60), (await PhaseRequests.GetAsync(admin, second.Id)).StartDate);
    }

    // @ADR-f06a-phat-hanh-vong-doi-008 (BR-f06a-phat-hanh-vong-doi-015 ví dụ 4): đổi ngày bắt đầu phase Đã lên lịch về hôm nay khi
    // chương trình không có phase chạy → lưu xong là Đang chạy
    [Fact]
    public async Task ADR008_Moving_a_scheduled_phase_to_today_runs_it()
    {
        var (admin, _, scheduled) = await InStateAsync("Scheduled");

        var saved = await OkAsync(await PhaseRequests.SaveAsync(admin, scheduled.Id,
            PhaseRequests.SaveCommand(scheduled) with { StartDate = R.VietnamToday }));

        Assert.Equal(("Running", R.VietnamToday), (saved.Status, saved.StartDate));
        Assert.Equal("Running", (await PhaseRequests.GetAsync(admin, scheduled.Id)).Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-032: phase Đang chạy — đổi số set hay đổi ngày bắt đầu → 409 phase.not_editable, phase không đổi
    [Fact]
    public async Task BR032_Running_phase_cannot_be_saved()
    {
        var (admin, _, running) = await InStateAsync("Running");
        var sets = R.Drafts(running).Select(s => s.Name == "Push"
            ? s with { Exercises = s.Exercises.Select(e => e with { Sets = 5 }).ToList() } : s).ToList();

        var changedSets = await SessionExerciseRequests.SaveAsync(admin, running, sets);
        var changedStart = await PhaseRequests.SaveAsync(admin, running.Id,
            PhaseRequests.SaveCommand(running) with { StartDate = running.StartDate.AddDays(7) });

        foreach (var response in new[] { changedSets, changedStart })
        {
            await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.not_editable");
            Assert.Equal("Phase đang chạy chỉ xem được, chưa sửa được.", await PhaseRequests.TitleAsync(response));
        }
        var after = await PhaseRequests.GetAsync(admin, running.Id);
        Assert.Equal((R.Content(running), running.Version), (R.Content(after), after.Version));
    }

    // @BR-f06a-phat-hanh-vong-doi-033: phase Kết thúc — đổi tên → 409 phase.not_editable, giữ tên cũ
    [Fact]
    public async Task BR033_Ended_phase_cannot_be_saved()
    {
        var (admin, _, ended) = await InStateAsync("Ended");

        var response = await PhaseRequests.SaveAsync(admin, ended.Id, PhaseRequests.SaveCommand(ended) with { Name = "Phase 3 sửa" });

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.not_editable");
        Assert.Equal("Phase đã kết thúc, không sửa được.", await PhaseRequests.TitleAsync(response));
        Assert.Equal("Phase 3", (await PhaseRequests.GetAsync(admin, ended.Id)).Name);
    }

    // @ADR-f06a-phat-hanh-vong-doi-009 @BR-f06a-phat-hanh-vong-doi-032: khoá theo trạng thái kiểm trước học viên Ended (bảng lỗi
    // tech-design); phase Đã lên lịch của học viên Ended vẫn 409 phase.student_ended như F05a
    [Fact]
    public async Task ADR009_State_lock_is_reported_before_student_ended()
    {
        var (admin, student, running) = await InStateAsync("Running");
        var (_, scheduled) = await R.ReadyPhaseAsync(admin, student, "Phase 4", R.VietnamToday.AddDays(90));
        await R.SetStateAsync(factory, scheduled.Id, "Scheduled");
        scheduled = await PhaseRequests.GetAsync(admin, scheduled.Id);
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, "Ended");

        await PhaseRequests.AssertProblemAsync(await PhaseRequests.SaveAsync(admin, running.Id, PhaseRequests.SaveCommand(running)),
            HttpStatusCode.Conflict, "phase.not_editable");
        await PhaseRequests.AssertProblemAsync(await PhaseRequests.SaveAsync(admin, scheduled.Id, PhaseRequests.SaveCommand(scheduled)),
            HttpStatusCode.Conflict, "phase.student_ended");
    }
}
```

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseEditLifecycleTests"`
Expected: FAIL — `POST …/unschedule` trả 404 (chưa có route) ở các test thu hồi; `BR032_Running_phase_cannot_be_saved`/`BR033_…` nhận 400 (DomainException `phase.not_editable` lọt qua `GlobalExceptionHandler`) thay vì 409; `BR031_…` nhận 200; `BR030_BR035_…` không có dòng lịch sử; `ADR008_Moving_…` trả `Scheduled`. Các test xoá (`BR029_Published_phases_cannot_be_deleted`) đã PASS (DeletePhase sẵn có).

- [ ] **Step 6: Cài lệnh thu hồi — `UnschedulePhase.cs`, action `Unschedule`, đăng ký DI**

`backend/src/Coaching.Application/Plans/Commands/UnschedulePhase.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>@ADR-f06a-phat-hanh-vong-doi-011: thu hồi phase Đã lên lịch — chỉ cần version lúc mở.</summary>
public sealed record UnschedulePhaseCommand(string? Version);

/// <summary>
/// @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-003 @ADR-f06a-phat-hanh-vong-doi-007 @ADR-f06a-phat-hanh-vong-doi-009:
/// thu hồi phase Đã lên lịch về Nháp trong một transaction có khoá chương trình; ghi lịch sử phase.unscheduled.
/// </summary>
public sealed class UnschedulePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IAuditLog audit,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, UnschedulePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @ADR-f06a-phat-hanh-vong-doi-011: version bắt buộc như PUT
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // Nạp trong delegate: execution strategy có thể chạy lại sau ChangeTracker.Clear()
        return await unitOfWork.ExecuteInTransactionAsync(innerCt => UnscheduleAsync(id, coach.Id, version, innerCt), ct);
    }

    private async Task<Result<PhaseDetailDto>> UnscheduleAsync(Guid id, Guid coachId, byte[] version, CancellationToken ct)
    {
        // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác coi như không tồn tại
        if (await phases.GetForUpdateAsync(id, coachId, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @ADR-f06a-phat-hanh-vong-doi-003: mọi lệnh đổi trạng thái tuần tự hoá theo chương trình
        await phases.LockProgramAsync(phase.ProgramId, ct);

        // @BR-f06a-phat-hanh-vong-doi-028: chỉ Đã lên lịch → 409 phase.unschedule_not_scheduled
        var transition = PhaseLifecycle.Try(phase.Unschedule);
        if (!transition.IsSuccess)
            return transition.Error!;

        // @ADR-f06a-phat-hanh-vong-doi-009: học viên đã kết thúc coaching → không thu hồi (giữ quy tắc F05a); chưa SaveChanges nên
        // trạng thái đổi trong bộ nhớ không được ghi, transaction rollback
        if (await students.GetAsync(phase.StudentId, coachId, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @ADR-f06a-phat-hanh-vong-doi-007: Đã lên lịch → Nháp, coach, ngày bắt đầu giữ nguyên
        PhaseAudit.Record(audit, PhaseAudit.Unscheduled, phase, transition.Value);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict;
        }

        return PhaseDetailDto.From(phase);
    }
}
```
(`StudentVersion.Parse` trả `byte[]?` — `Coaching.Application/Students/StudentVersion.cs`.)

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — chèn ngay trước khối `// @BR-f05a-phase-buoi-tap-030` + `[HttpDelete("{id:guid}")]`:
```csharp
    // @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-011: thu hồi phase Đã lên lịch về Nháp (AdminOnly — NFR-f06a-phat-hanh-vong-doi-005)
    [HttpPost("{id:guid}/unschedule")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Unschedule(Guid id, [FromBody] UnschedulePhaseCommand command,
        [FromServices] UnschedulePhaseHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, command, cancellationToken)).ToActionResult(this);

```

`backend/src/Coaching.Application/DependencyInjection.cs` — ngay sau dòng `services.AddScoped<DeletePhaseHandler>(); // @BR-f05a-phase-buoi-tap-030`:
```csharp
        services.AddScoped<UnschedulePhaseHandler>(); // @BR-f06a-phat-hanh-vong-doi-028
```

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseEditLifecycleTests.BR028|FullyQualifiedName~PhaseEditLifecycleTests.ADR011|FullyQualifiedName~PhaseEditLifecycleTests.ADR009_Unschedule|FullyQualifiedName~PhaseEditLifecycleTests.NFR005|FullyQualifiedName~PhaseEditLifecycleTests.BR029"`
Expected: PASS 11 test thu hồi/xoá (BR028 ×4, ADR011 ×1, ADR009_Unschedule ×1, NFR005 ×1, BR029 ×4). Các test lưu theo trạng thái vẫn FAIL (Step 7).

- [ ] **Step 7: `SavePhaseHandler` theo trạng thái (ADR-008)**

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` — giữ nguyên các record (`SavePhaseCommand`, `MealCommand`, …, `TargetsCommand`); thay toàn bộ class `SavePhaseHandler` bằng:
```csharp
/// <summary>
/// @ADR-f05a-phase-buoi-tap-003 @ADR-f06a-phat-hanh-vong-doi-008: lưu phase theo trạng thái — Nháp như F05 (không khoá, không lịch sử);
/// Đã lên lịch: khoá chương trình, kết quả phải còn đủ buổi để phát hành (BR-031) và không chồng ngày, ghi lịch sử (BR-035), tính lại
/// tự chạy (BR-015); Đang chạy / Kết thúc: 409 phase.not_editable (BR-032, BR-033).
/// </summary>
public sealed class SavePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IExerciseRepository exercises,
    IExerciseCategoryRepository categories,
    IFoodRepository foods,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLog audit,
    PhaseActivation activation)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, SavePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05a-phase-buoi-tap-029 @BR-f05b-thuc-don-chi-tieu-047: bắt buộc version lúc mở — GetForUpdateAsync luôn ghi dòng Phases
        // nên bản cũ bị từ chối cả khi chỉ thực đơn, gốc, bổ sung, chỉ tiêu hay check-in đổi
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // @ADR-f06a-phat-hanh-vong-doi-003: trạng thái chỉ biết sau khi nạp → mọi lần lưu chạy trong transaction, nạp trong delegate
        return await unitOfWork.ExecuteInTransactionAsync(innerCt => SaveAsync(id, coach.Id, version, command, innerCt), ct);
    }

    private async Task<Result<PhaseDetailDto>> SaveAsync(Guid id, Guid coachId, byte[] version, SavePhaseCommand command,
        CancellationToken ct)
    {
        // NFR-f05a-phase-buoi-tap-002: phase của coach khác coi như không tồn tại
        if (await phases.GetForUpdateAsync(id, coachId, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033 @ADR-f06a-phat-hanh-vong-doi-001: Đang chạy / Kết thúc → 409
        // phase.not_editable trước mọi kiểm khác (bảng lỗi tech-design: not_editable trên student_ended)
        if (PhaseLifecycle.Check(phase.EnsureEditable) is { } locked)
            return locked;

        // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007 @BR-f05b-thuc-don-chi-tieu-048 @ADR-f06a-phat-hanh-vong-doi-009: học
        // viên đã kết thúc coaching → không sửa phase nào; Tạm dừng vẫn soạn được
        if (await students.GetAsync(phase.StudentId, coachId, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @BR-f06a-phat-hanh-vong-doi-030 @ADR-f06a-phat-hanh-vong-doi-008: phase Đã lên lịch sửa được như nháp, dưới khoá chương trình
        var scheduled = phase.Status == PhaseStatus.Scheduled;
        if (scheduled)
            await phases.LockProgramAsync(phase.ProgramId, ct);

        // @ADR-f05b-thuc-don-chi-tieu-002: Meals null → giữ nguyên thực đơn; thân hỏng → 400 trước khi đổi gì
        IReadOnlyList<MealDraft>? menu = null;
        if (command.Meals is not null && (menu = MenuMapping.ToDrafts(command.Meals)) is null)
            return PhaseErrors.MenuInvalid;

        // phần tử null trong supplements (thân JSON lỗi) → 400 thay vì NullReferenceException
        if (command.Supplements?.Any(s => s is null) ?? false)
            return PhaseErrors.MenuInvalid;

        // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-003…007 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011:
        // thay toàn bộ thông tin → 400 phase.* (phase giữ nguyên)
        phase.UpdateInfo(command.ToInfo());

        // @BR-f05a-phase-buoi-tap-013 @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 @BR-f05a-phase-buoi-tap-016 @BR-f05a-phase-buoi-tap-017 @BR-f05a-phase-buoi-tap-018 @BR-f05a-phase-buoi-tap-019 @ADR-f05a-phase-buoi-tap-002:
        // Sessions null → giữ nguyên buổi; có → thay trọn danh sách buổi (DomainException → 400 trước khi lưu)
        if (command.Sessions is not null)
        {
            // phần tử null (thân JSON lỗi) → 400 thay vì NullReferenceException
            if (command.Sessions.Any(s => s is null || (s.Exercises?.Any(e => e is null) ?? false)))
                return PhaseErrors.SessionsInvalid;

            // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005:
            // server chụp bản + áp liều mặc định, không tin client; một truy vấn bài + một truy vấn danh mục (NFR-f05a-phase-buoi-tap-001)
            var library = await PlanExerciseLibrary.LoadAsync(exercises, categories, coachId,
                PlanExerciseLibrary.ExerciseIdsOf(command.Sessions), ct);
            phase.ReplaceSessions(command.Sessions, library.SnapshotFor, library.DefaultDoseFor);
        }

        // @BR-f05b-thuc-don-chi-tieu-001 … 012 @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-003: thay trọn thực đơn;
        // server chụp bản thực phẩm, không tin client; một truy vấn thực phẩm (NFR-f05b-thuc-don-chi-tieu-001)
        if (menu is not null)
        {
            var foodLibrary = await PlanFoodLibrary.LoadAsync(foods, coachId, PlanFoodLibrary.FoodIdsOf(menu), ct);
            phase.ReplaceMenu(menu, foodLibrary.SnapshotFor);
        }

        // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: chốt sau khi thay thực đơn — bản gốc là thực đơn của lần lưu này
        if (command.PinOriginalMenu == true)
            phase.PinOriginalMenu();

        // @BR-f05b-thuc-don-chi-tieu-028…034 @ADR-f05b-thuc-don-chi-tieu-011: thay trọn danh sách (DomainException supplement.* → 400)
        if (command.Supplements is { } supplements)
            phase.ReplaceSupplements(supplements
                .Select(s => new SupplementDraft(s!.Name, s.Dose, s.Group, s.Timing))
                .ToList());

        // @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-036
        // @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-039 @BR-f05b-thuc-don-chi-tieu-040
        // @BR-f05b-thuc-don-chi-tieu-041 @BR-f05b-thuc-don-chi-tieu-042: targets null = giữ nguyên; có = thay trọn (400 target.* kèm field)
        if (command.Targets is { } targets)
            phase.SetTargets(targets.ToTargets());

        // @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: checkInMetrics null = giữ nguyên; [] = không chỉ số nào;
        // mã lạ/null → 400 checkin.metric_invalid
        if (command.CheckInMetrics is { } metrics)
            phase.SetCheckInMetrics(CheckInMetrics.Parse(metrics));

        // @BR-f06a-phat-hanh-vong-doi-031 @ADR-f06a-phat-hanh-vong-doi-002: kết quả phải còn đủ buổi để phát hành — 400
        // phase.not_publishable nêu mọi buổi vi phạm; chưa SaveChanges nên phase giữ nội dung cũ
        if (scheduled && PhaseBlockers.ForScheduledSave(phase) is { Count: > 0 } blockers)
            return PhaseErrors.NotPublishable(blockers);

        // @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009 @BR-f06a-phat-hanh-vong-doi-007: không chồng phase Đã lên lịch / Đang
        // chạy khác của chương trình (với phase Đã lên lịch: đọc sau khoá)
        if (await PhaseOverlap.FindAsync(phases, phase, ct) is { } overlap)
            return overlap;

        if (scheduled)
        {
            // @BR-f06a-phat-hanh-vong-doi-035 @ADR-f06a-phat-hanh-vong-doi-007: một dòng "sửa phase đã lên lịch" của coach
            PhaseAudit.RecordScheduledEdit(audit, phase);

            // @ADR-f06a-phat-hanh-vong-doi-004 @ADR-f06a-phat-hanh-vong-doi-005 (BR-f06a-phat-hanh-vong-doi-015 ví dụ 4): đổi ngày bắt đầu
            // về hôm nay khi chương trình không có phase chạy → Đang chạy ngay trong lần lưu này (cùng khoá, cùng transaction)
            var programPhases = await phases.ListInProgramForUpdateAsync(phase.ProgramId, ct);
            activation.ActivateDue(programPhases, clock.Today, student.CoachingStatus);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // @BR-f05a-phase-buoi-tap-029
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.Conflict; // NFR-f06a-phat-hanh-vong-doi-002: UX_Phases_ProgramId_Running
        }
        catch (ReferenceConstraintException e)
        {
            // @ADR-f05b-thuc-don-chi-tieu-012 @ADR-f05c-nhan-ban-phase-006: bài / thực phẩm bị xoá giữa lúc kiểm và lúc ghi (FK SQL 547)
            return PhaseWriteErrors.FromReferenceConstraint(e);
        }

        return PhaseDetailDto.From(phase);
    }
}
```
(`PhaseActivation` được Task 3 đăng ký DI — kiểm `grep -n "PhaseActivation" backend/src/Coaching.Application/DependencyInjection.cs`; `IClock`, `IAuditLog` đã đăng ký ở Infrastructure. `ListInProgramForUpdateAsync` trả cả phase đang lưu — EF identity map trả đúng instance đang theo dõi, nên `ActivateDue` thấy ngày bắt đầu mới chưa lưu.)

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseEditLifecycleTests"`
Expected: PASS (20 test).

- [ ] **Step 8: Hồi quy các test lưu/xoá/chồng ngày/nhân bản của F05**

Run: `cd backend && dotnet test tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Plans"`
Expected: PASS toàn bộ — `PhaseSaveTests`, `PhaseNutritionSaveTests`, `PhaseSessionApiTests`, `SessionExerciseApiTests`, `PhaseMenuApiTests`, `OriginalMenuApiTests`, `PhaseSupplementApiTests`, `PhaseTargetApiTests` (đều lưu phase Nháp: nhánh F05 không đổi), `PhaseOverlapApiTests.BR008_Saving_a_draft_into_a_scheduled_range_is_rejected` (lưu NHÁP chồng phase Đã lên lịch vẫn 409 `phase.overlaps`), `PhaseDeleteTests`, `PhaseCloneApiTests` (nguồn Ended vẫn nhân bản được — `CloneTo` không gọi mutator trên nguồn). Nếu một test F05 lưu phase đã `SetStatusAsync("Scheduled"/"Running")` rồi PUT thì nay nhận 400 `phase.not_publishable` / 409 `phase.not_editable` — đó là hành vi mới đúng spec; sửa test đó cho dùng phase Nháp và ghi `// F06a ADR-008: phase đã phát hành theo luật mới` (không đổi handler).

- [ ] **Step 9: Step bindings Reqnroll cho BR-028…033, 035**

Kiểm trước (không bind trùng): `grep -rn "thu hồi phase\|đổi ngày bắt đầu của phase\|coach có học viên\|của phase đó có bài\|không còn trong chương trình\"" backend/tests/Coaching.Acceptance/Steps` — không được có kết quả (Task 1–4 không bind các câu này).

`backend/tests/Coaching.Acceptance/Steps/PhaseEditLifecycleSteps.cs`:
```csharp
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F06a Task 5 — thu hồi (BR-028), xoá (BR-029), sửa theo trạng thái (BR-030…033), lịch sử sửa phase Đã lên lịch (BR-035). Given
/// trạng thái phase, "thời điểm hiện tại", "phase … vẫn đã lên lịch / vẫn đang chạy", "lịch sử … không có dòng nào" do Task 1 bind.
/// </summary>
[Binding]
public sealed class PhaseEditLifecycleSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseCloneApi clones,
    PlanExerciseApi plans)
{
    private const string Q = @"""([^""]*)""";
    private const string D = @"""(\d\d/\d\d/\d{4})""";

    /// <summary>Nội dung + version của phase ngay trước lệnh When (thu hồi / lưu) — để so "không đổi".</summary>
    private readonly Dictionary<string, (string Content, string Version)> _before = new();

    private static string Content(PhaseDetailDto p) => JsonSerializer.Serialize(new
    {
        p.Name, p.StartDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote,
        Sessions = p.Sessions.OrderBy(s => s.Position).Select(s => new
        {
            s.Name, s.Weekday,
            Exercises = s.Exercises.OrderBy(e => e.Position).Select(e => new { e.ExerciseId, e.Name, e.Sets, e.Reps, e.Rir, e.RestSeconds }),
        }),
    });

    private async Task RememberAsync(string phaseName)
    {
        var p = await phases.GetAsync(phaseName);
        _before[phaseName] = (Content(p), p.Version);
    }

    /// <summary>POST …/unschedule với version mới nhất. Ghi ctx.LastResponse.</summary>
    private async Task<HttpResponseMessage> TryUnscheduleAsync(string phaseName)
    {
        var current = await phases.GetAsync(phaseName);
        return await ctx.SendJsonAsync(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/unschedule",
            new { version = current.Version }, students.AdminToken);
    }

    /// <summary>PUT phase với buổi giữ nguyên (Id, thứ) và dòng bài do <paramref name="rowsOf"/> quyết định. Ghi ctx.LastResponse.</summary>
    private async Task SaveRowsAsync(string phaseName, Func<PhaseSessionDto, IEnumerable<SessionExerciseDraft>> rowsOf)
    {
        await RememberAsync(phaseName);
        var current = await phases.GetAsync(phaseName);
        await phases.TrySaveAsync(phaseName, c => c with { Sessions = PlanExerciseApi.Drafts(current, rowsOf) }, current);
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }

    // ---------- Thu hồi ----------

    // @BR-f06a-phat-hanh-vong-doi-028
    [When("^coach thu hồi phase " + Q + "$")]
    public async Task Unschedule(string phaseName)
    {
        await RememberAsync(phaseName);
        await TryUnscheduleAsync(phaseName);
    }

    // @BR-f06a-phat-hanh-vong-doi-029
    [Given("^coach đã thu hồi phase " + Q + "$")]
    public async Task Unscheduled(string phaseName)
    {
        var response = await TryUnscheduleAsync(phaseName);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // @BR-f06a-phat-hanh-vong-doi-028: Nháp, giữ ngày bắt đầu, nội dung như ngay trước khi thu hồi
    [Then("^phase " + Q + " là nháp, bắt đầu " + D + ", nội dung không đổi$")]
    public async Task IsDraftUnchanged(string phaseName, string date)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var p = await phases.GetAsync(phaseName);
        Assert.Equal(("Draft", StepText.ParseDate(date)), (p.Status, p.StartDate));
        Assert.Equal(_before[phaseName].Content, Content(p));
    }

    // @BR-f06a-phat-hanh-vong-doi-028
    [Then("^việc thu hồi bị từ chối vì phase không ở trạng thái đã lên lịch$")]
    public Task UnscheduleRejected() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.unschedule_not_scheduled");

    // ---------- Xoá ----------

    // @BR-f06a-phat-hanh-vong-doi-029
    [Then("^việc xoá bị từ chối vì phase đã phát hành$")]
    public Task DeleteRejected() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.not_draft");

    // @BR-f06a-phat-hanh-vong-doi-029
    [Then("^phase " + Q + " vẫn còn trong chương trình$")]
    public async Task StillInProgram(string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, await phases.GetStatusAsync(phaseName));
        Assert.Contains(await phases.ListAsync(phases.Student), p => p.Id == phases.IdOf(phaseName));
    }

    // @BR-f06a-phat-hanh-vong-doi-029
    [Then("^phase " + Q + " không còn trong chương trình$")]
    public async Task NoLongerInProgram(string phaseName)
    {
        Assert.Equal(HttpStatusCode.NoContent, ctx.LastResponse!.StatusCode);
        Assert.DoesNotContain(await phases.ListAsync(phases.Student), p => p.Name == phaseName);
        Assert.Equal(HttpStatusCode.NotFound, await phases.GetStatusAsync(phaseName));
    }

    // ---------- Sửa phase Đã lên lịch ----------

    // @BR-f06a-phat-hanh-vong-doi-030: nháp 4 tuần, 2 buổi/tuần — <session> (Thứ Hai, bài <exercise>) + Legs (Thứ Tư) — rồi phát hành
    // (bắt đầu sau hôm nay → Đã lên lịch)
    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + D + " có bài " + Q + " trong buổi " + Q + "$")]
    public async Task ScheduledWithExercise(string fullName, string phaseName, string date, string exercise, string session)
    {
        await students.EnsureAsync(fullName);
        var exerciseId = await plans.EnsureExerciseAsync(exercise);
        var squat = await plans.EnsureExerciseAsync("Back squat");
        await phases.CreateOkAsync(fullName,
            PhaseApi.Command(phaseName) with { StartDate = StepText.ParseDate(date), Weeks = 4, SessionsPerWeek = 2 });
        var saved = await phases.TrySaveAsync(phaseName, c => c with
        {
            Sessions =
            [
                PhaseSessionApi.NewSession(session, 0, exercises: [PlanExerciseApi.NewRow(exerciseId)]),
                PhaseSessionApi.NewSession("Legs", 2, exercises: [PlanExerciseApi.NewRow(squat)]),
            ],
        });
        Assert.True(saved.StatusCode == HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        var draft = await phases.GetAsync(phaseName);
        var published = await ctx.SendJsonAsync(HttpMethod.Post, $"{PhaseApi.Url}/{draft.Id}/publish",
            new { version = draft.Version, startToday = false }, students.AdminToken);
        Assert.True(published.StatusCode == HttpStatusCode.OK, await published.Content.ReadAsStringAsync());
        Assert.Equal("Scheduled", (await phases.GetAsync(phaseName)).Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-030: dòng bài <replaced> đổi thành bài mới <replacement> (dòng mới — server chụp bản thư viện)
    [When("^coach lưu phase " + Q + " với bài " + Q + " thay cho " + Q + "$")]
    public async Task SaveSwap(string phaseName, string replacement, string replaced)
    {
        var replacementId = await plans.EnsureExerciseAsync(replacement);
        await SaveRowsAsync(phaseName, s => PlanExerciseApi.Ordered(s)
            .Select(row => row.Name == replaced ? PlanExerciseApi.NewRow(replacementId) : PlanExerciseApi.Keep(row)));
    }

    // @BR-f06a-phat-hanh-vong-doi-030
    [Then("^buổi " + Q + " của phase đó có bài " + Q + "$")]
    public async Task SessionHasExercise(string session, string exercise) =>
        Assert.Contains(PlanExerciseApi.Rows(await phases.GetAsync(phases.Phase), session), row => row.Name == exercise);

    // @BR-f06a-phat-hanh-vong-doi-031
    [When("^coach lưu phase " + Q + " với buổi " + Q + " không còn bài nào$")]
    public Task SaveEmptySession(string phaseName, string session) =>
        SaveRowsAsync(phaseName, s => s.Name == session
            ? Enumerable.Empty<SessionExerciseDraft>()
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep));

    // @BR-f06a-phat-hanh-vong-doi-031 @BR-f06a-phat-hanh-vong-doi-035: thêm bài "Cable fly" vào cuối buổi
    [When("^coach lưu phase " + Q + " với thêm một bài vào buổi " + Q + "$")]
    public async Task SaveAppend(string phaseName, string session)
    {
        var fly = await plans.EnsureExerciseAsync("Cable fly");
        await SaveRowsAsync(phaseName, s => s.Name == session
            ? PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep).Append(PlanExerciseApi.NewRow(fly))
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep));
    }

    // @BR-f06a-phat-hanh-vong-doi-031: 400 phase.not_publishable, issues nêu đúng buổi thiếu bài
    [Then("^việc lưu bị từ chối, nêu buổi thiếu bài " + Q + "$")]
    public async Task RejectedMissingExercises(string session)
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.not_publishable");
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        var issue = json.RootElement.GetProperty("issues").EnumerateArray()
            .Single(i => i.GetProperty("code").GetString() == "session_without_exercises");
        Assert.Equal([session], issue.GetProperty("sessions").EnumerateArray().Select(s => s.GetString()!).ToArray());
    }

    // @BR-f06a-phat-hanh-vong-doi-031 @BR-f06a-phat-hanh-vong-doi-032: nội dung và version như ngay trước lần lưu bị từ chối
    [Then("^phase " + Q + " giữ nội dung cũ$")]
    [Then("^phase " + Q + " không đổi$")]
    public async Task KeepsContent(string phaseName)
    {
        var p = await phases.GetAsync(phaseName);
        Assert.Equal(_before[phaseName], (Content(p), p.Version));
    }

    // @BR-f06a-phat-hanh-vong-doi-031
    [Then("^phase " + Q + " được lưu và vẫn đã lên lịch$")]
    public async Task SavedStillScheduled(string phaseName)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        Assert.Equal("Scheduled", (await phases.GetAsync(phaseName)).Status);
    }

    // ---------- Phase Đang chạy / Kết thúc ----------

    // @BR-f06a-phat-hanh-vong-doi-032: đổi số set của dòng bài đầu tiên (buổi đầu tiên có bài)
    [When("^coach lưu phase " + Q + " với số set của một bài thay đổi$")]
    public async Task SaveSets(string phaseName)
    {
        var changed = false;
        await SaveRowsAsync(phaseName, s => PlanExerciseApi.Ordered(s).Select(row =>
        {
            var draft = PlanExerciseApi.Keep(row);
            if (changed)
                return draft;
            changed = true;
            return draft with { Sets = row.Sets >= 6 ? row.Sets - 1 : row.Sets + 1 };
        }));
    }

    // @BR-f06a-phat-hanh-vong-doi-032 (BR-f06a-phat-hanh-vong-doi-015 dùng lại: đổi ngày phase Đã lên lịch về hôm nay → chạy)
    [When("^coach đổi ngày bắt đầu của phase " + Q + " thành " + D + "$")]
    public async Task ChangeStart(string phaseName, string date)
    {
        await RememberAsync(phaseName);
        await phases.TrySaveAsync(phaseName, c => c with { StartDate = StepText.ParseDate(date) });
    }

    // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033: 409 phase.not_editable, câu chữ theo trạng thái
    [Then("^việc lưu bị từ chối vì phase (đang chạy|đã kết thúc)$")]
    public async Task SaveRejectedLocked(string state)
    {
        await phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.not_editable");
        Assert.Equal(state == "đang chạy" ? "Phase đang chạy chỉ xem được, chưa sửa được." : "Phase đã kết thúc, không sửa được.",
            await TitleAsync(ctx.LastResponse!));
    }

    // @BR-f06a-phat-hanh-vong-doi-032
    [Then("^phase " + Q + " vẫn bắt đầu " + D + "$")]
    public async Task StillStarts(string phaseName, string date) =>
        Assert.Equal(StepText.ParseDate(date), (await phases.GetAsync(phaseName)).StartDate);

    // @BR-f06a-phat-hanh-vong-doi-033
    [When("^coach lưu phase " + Q + " với tên mới " + Q + "$")]
    public async Task SaveName(string phaseName, string newName)
    {
        await RememberAsync(phaseName);
        await phases.TrySaveAsync(phaseName, c => c with { Name = newName });
    }

    // @BR-f06a-phat-hanh-vong-doi-033: lưu bị từ chối nên Id vẫn theo tên cũ
    [Then("^phase " + Q + " giữ tên cũ$")]
    public async Task KeepsName(string phaseName) => Assert.Equal(phaseName, (await phases.GetAsync(phaseName)).Name);

    // @BR-f06a-phat-hanh-vong-doi-033: học viên đích của nhân bản (không đổi "học viên đó" của scenario)
    [Given("^coach có học viên " + Q + "$")]
    public Task HasStudent(string fullName) => students.EnsureAsync(fullName);

    // @BR-f06a-phat-hanh-vong-doi-033 @ADR-f05c-nhan-ban-phase-003: nhân bản qua PhaseCloneApi (ghi ctx.LastResponse, nhớ bản nhân bản)
    [When("^coach nhân bản phase " + Q + " cho học viên " + Q + " với ngày bắt đầu " + D + "$")]
    public Task CloneTo(string sourcePhase, string targetStudent, string date) =>
        clones.TryCloneAsync(sourcePhase, targetStudent, StepText.ParseDate(date));

    // @BR-f06a-phat-hanh-vong-doi-033
    [Then("^học viên " + Q + " có thêm phase nháp " + Q + "$")]
    public async Task HasNewDraft(string targetStudent, string phaseName)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.Created, await ctx.LastResponse.Content.ReadAsStringAsync());
        var clone = await clones.CloneOfAsync(targetStudent);
        Assert.Equal((phaseName, "Draft"), (clone.Name, clone.Status));
        Assert.Equal(clones.CountsBefore[targetStudent] + 1, (await phases.ListAsync(targetStudent)).Count);
    }

    // @BR-f06a-phat-hanh-vong-doi-033: nguồn (theo học viên, vì bản nhân bản trùng tên) vẫn Kết thúc
    [Then("^phase " + Q + " của học viên " + Q + " vẫn đã kết thúc$")]
    public async Task StillEndedOf(string phaseName, string fullName) =>
        Assert.Equal("Ended", (await phases.ListAsync(fullName)).Single(p => p.Name == phaseName).Status);

    // ---------- Lịch sử sửa phase Đã lên lịch ----------

    // @BR-f06a-phat-hanh-vong-doi-035: đúng một dòng phase.scheduled_edited của coach, thời điểm theo giờ Việt Nam
    [Then("^lịch sử của phase " + Q + @" có thêm một dòng ""sửa phase đã lên lịch"" do coach " + Q + @" lúc ""(\d\d/\d\d/\d{4} \d\d:\d\d)""$")]
    public async Task HistoryHasScheduledEdit(string phaseName, string coach, string at)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        var rows = await ctx.Client().SendAsync(new HttpRequestMessage(HttpMethod.Get, $"{PhaseApi.Url}/{phases.IdOf(phaseName)}/history")
        {
            Headers = { Authorization = new("Bearer", students.AdminToken) },
        });
        Assert.Equal(HttpStatusCode.OK, rows.StatusCode);
        var edit = Assert.Single((await rows.Content.ReadFromJsonAsync<List<JsonElement>>())!,
            r => r.GetProperty("action").GetString() == "phase.scheduled_edited");
        Assert.False(edit.GetProperty("bySystem").GetBoolean());
        Assert.Equal(coach, edit.GetProperty("actorName").GetString());
        var occurredAt = edit.GetProperty("occurredAt").GetDateTimeOffset().ToOffset(StepText.VietnamOffset);
        Assert.Equal(at, occurredAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));
    }
}
```

Run: `cd backend && dotnet test tests/Coaching.Acceptance --filter "(Category=BR-f06a-phat-hanh-vong-doi-028|Category=BR-f06a-phat-hanh-vong-doi-029|Category=BR-f06a-phat-hanh-vong-doi-030|Category=BR-f06a-phat-hanh-vong-doi-031|Category=BR-f06a-phat-hanh-vong-doi-032|Category=BR-f06a-phat-hanh-vong-doi-033|Category=BR-f06a-phat-hanh-vong-doi-035|Category=BR-f06a-phat-hanh-vong-doi-015)&Category!=web&Category!=manual"`
Expected: `Failed: 0`, `Passed: 18` — BR-028 ×2, 029 ×3 (Outline 2 + 1), 030 ×1, 031 ×2, 032 ×2, 033 ×2, 035 ×2, 015 ×4 (gồm "Đổi ngày bắt đầu … về hôm nay thì phase chạy" nay xanh nhờ nhánh Scheduled); không `Ambiguous step definitions`, không `No matching step definition`. Nếu Reqnroll báo Ambiguous giữa `KeepsContent` và một binding khác của câu "phase … không đổi", kiểm Task 1–4 không bind câu đó (không đổi câu chữ living doc).

- [ ] **Step 10: Verify tổng**

Run (dừng docker compose trước nếu máy ít RAM): `cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"`
Expected: build 0 warning; Domain/Application/integration Passed; acceptance: mọi scenario `@api` F05a/F05b/F05c và scenario F06a của Task 1–5 Passed; chỉ còn `No matching step definition found` nếu còn câu của task sau (Task 6/7 là UI — không thêm step nên F06a `@api` phải xanh hết 61 scenario sau Task 5).

- [ ] **Step 11: Commit**

```bash
git add backend/src/Coaching.Domain/Plans/Phase.cs backend/src/Coaching.Application/Plans/Commands/UnschedulePhase.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/src/Coaching.Application/DependencyInjection.cs backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs backend/tests/Coaching.Domain.Tests/Plans/PhaseEditLockTests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseEditLifecycleRequests.cs backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseEditLifecycleTests.cs backend/tests/Coaching.Acceptance/Steps/PhaseEditLifecycleSteps.cs
git commit -m "$(cat <<'EOF'
feat(plans): F06a T5 unschedule, delete and edit phases by status (BR-f06a-phat-hanh-vong-doi-028..033, 035)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```
(Nếu Step 8 phải sửa một test F05 cũ, thêm file đó vào `git add`.)

---

### Task 6: [UI] Màn "Xem trước và phát hành" — `/hoc-vien/:id/giao-an/:phaseId/phat-hanh` (prototype `AdPhatHanh`)

**Files:**
- Modify: `frontend/projects/admin/src/app/plans/plan.models.ts` (`PublishCheck`, `PublishCheckItem`, `PublishPreview`, `PublishBody`, `weekdayName`).
- Modify: `frontend/projects/admin/src/app/plans/plans.api.ts` (`publishCheck`, `publishPhase`).
- Create: `frontend/projects/admin/src/app/plans/phase-publish.component.{ts,html,scss}`.
- Modify: `frontend/projects/admin/src/app/app.routes.ts` (route `phat-hanh`).
- Modify: `frontend/projects/admin/src/app/plans/phase-editor.component.{html,scss}` (nút "Xem trước và phát hành" khi phase Nháp).
- Test: `frontend/projects/admin/src/app/plans/{plan.models.spec.ts, plans.api.spec.ts, phase-publish.component.spec.ts (mới), phase-editor.component.spec.ts}`.

**Interfaces:**
- Consumes (Task 1–2, ADR-011 — hợp đồng API): `GET /api/admin/phases/{id}/publish-check` → `PublishCheckDto` `{ phaseId, phaseName, status, version, today, startDate, endDate, weeks, sessionsPerWeek, programHasRunning, runningPhaseName, canPublish, items: [{ level: "ok"|"warn"|"block", code, text, sessions, exerciseId }], preview: { date, session: { name, exerciseCount, durationMinutes } | null, goal } }`; `POST /api/admin/phases/{id}/publish { version, startToday }` → `200 PhaseDetailDto` (`status` = `Scheduled`|`Running`); lỗi `phase.not_publishable` (400, `issues: [{ code, text, sessions }]`), `phase.version_conflict` (409), `phase.overlaps` / `phase.running_exists` (BR-013, OQ-05) / `phase.student_ended` / `phase.publish_not_draft` / `phase.conflict` (409) — `title` tiếng Việt; `publish-check` có dòng `block` `running_exists` khi ngày bắt đầu ≤ hôm nay và `programHasRunning`. Sẵn có: `problemCode`, `problemTitle` (`../exercises/exercises.api`), `formatDateOnly` (`../students/format`), `StudentsApi.get`, `formatDayMonth`, `PHASE_STATUS_LABEL`, `unsavedChangesGuard` (đã gắn ở route màn Soạn).
- Produces:
  ```ts
  // plan.models.ts — @ADR-f06a-phat-hanh-vong-doi-011
  export type PublishCheckLevel = 'ok' | 'warn' | 'block';
  export interface PublishCheckItem { level: PublishCheckLevel; code: string; text: string; sessions: string[]; exerciseId: string | null; }
  export interface PublishPreview { date: string; session: { name: string; exerciseCount: number; durationMinutes: number | null } | null; goal: string | null; }
  export interface PublishCheck {
    phaseId: string; phaseName: string; status: PhaseStatus; version: string; today: string; startDate: string; endDate: string;
    weeks: number; sessionsPerWeek: number; programHasRunning: boolean; runningPhaseName: string | null; canPublish: boolean;
    items: PublishCheckItem[]; preview: PublishPreview;
  }
  export interface PublishBody { version: string; startToday: boolean; }
  export function weekdayName(date: string): string;   // "2026-12-08" → "Thứ Ba"

  // plans.api.ts
  publishCheck(id: string): Observable<PublishCheck>;               // GET /api/admin/phases/{id}/publish-check
  publishPhase(id: string, body: PublishBody): Observable<PhaseDetail>; // POST /api/admin/phases/{id}/publish

  // phase-publish.component.ts — @ADR-f06a-phat-hanh-vong-doi-013
  export type PublishMode = 'ngay' | 'hen' | 'nhap';
  @Component({ selector: 'app-phase-publish' }) export class PhasePublishComponent { readonly id = input.required<string>(); readonly phaseId = input.required<string>(); }
  // route: { path: 'hoc-vien/:id/giao-an/:phaseId/phat-hanh', title: 'Phát hành phase — Khu vực coach' }
  ```

**Owns:** `@ADR-f06a-phat-hanh-vong-doi-013`
(UI của BR-001…014 — rule do Task 1–3 sở hữu; comment UI ghi `@ADR-f06a-phat-hanh-vong-doi-013` kèm mã BR tham chiếu.)

**Lệch / Giả định:**
- "Giữ ở dạng nháp" + "Lưu nháp" không gọi API (phase đã lưu ở màn Soạn) — chỉ hiện "Đã lưu nháp {tên}." như prototype.
- `startToday` gửi `true` khi chọn "Phát hành ngay" (cả khi ngày bắt đầu ≤ hôm nay — Domain bỏ qua vì `StartDate <= today`).
- OQ-T4 (PO chốt 04/12): `programHasRunning` → ẩn "Phát hành ngay" ở MỌI ngày bắt đầu (server cũng từ chối `phase.running_exists` — BR-013). Ngày bắt đầu sau hôm nay → chỉ "Đặt ngày bắt đầu" (mặc định) + "Giữ ở dạng nháp"; ngày bắt đầu ≤ hôm nay → chỉ "Giữ ở dạng nháp" (mặc định), dòng `block` `running_exists` tắt nút phát hành như mọi lỗi chặn. Bỏ câu prototype "Học viên thấy … ngay khi … kết thúc hoặc được kết thúc sớm." (không còn đúng vì OQ-05). Tech-design §3 UI dòng `startDate <= today` vẫn liệt kê "Phát hành ngay" khi còn phase chạy (nút tắt) — plan theo quyết định OQ-T4 "ẩn khi còn phase chạy, mọi ngày bắt đầu".
- Phần *(suy ra)* theo tech-design: chấm đỏ `var(--alert)` cho dòng `block`; tiêu đề xem trước "{tên} bắt đầu {dd/MM}" khi ngày xem trước khác hôm nay; thẻ "Ngày nghỉ" khi `preview.session == null`; sau phát hành ẩn "Khi nào phát hành" + nút chính, nút phụ thành "Về giáo án"; mở màn khi phase không còn Nháp → chỉ thông báo + "Về giáo án". Bỏ thẻ "Thay đổi so với phase 2" và khối "Phiên bản giáo án" (F06b).
- Không có scenario `@web` (tech-design §6) — kiểm bằng component spec + so trực quan thủ công.

- [ ] **Step 1: Test model + API (đỏ)**

`frontend/projects/admin/src/app/plans/plan.models.spec.ts` — thêm vào import `weekdayName` và thêm cuối file:
```ts
describe('weekdayName', () => {
  // @ADR-f06a-phat-hanh-vong-doi-013: dòng ngày trong khung điện thoại "Thứ Ba, 08/12" (prototype AdPhatHanh)
  it('names the weekday of a DateOnly without timezone drift', () => {
    expect(weekdayName('2026-12-08')).toBe('Thứ Ba');
    expect(weekdayName('2026-12-04')).toBe('Thứ Sáu');
    expect(weekdayName('2026-12-06')).toBe('Chủ nhật');
    expect(weekdayName('2026-12-07')).toBe('Thứ Hai');
  });
});
```

`frontend/projects/admin/src/app/plans/plans.api.spec.ts` — thêm `it` trong `describe('PlansApi')`:
```ts
  // @ADR-f06a-phat-hanh-vong-doi-011 @ADR-f06a-phat-hanh-vong-doi-013: kiểm tra trước khi phát hành + phát hành
  it('reads the publish check and publishes a phase', () => {
    const { api, http } = setup();

    api.publishCheck('p1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1/publish-check' }).flush({});

    api.publishPhase('p1', { version: 'v1', startToday: true }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p1/publish' }).request.body).toEqual({ version: 'v1', startToday: true });
    http.verify();
  });
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/plan*.spec.ts"`
Expected: FAIL — `weekdayName is not a function` / `api.publishCheck is not a function` (build lỗi TS2305/TS2339).

- [ ] **Step 2: Cài model + API**

`frontend/projects/admin/src/app/plans/plan.models.ts` — thêm sau `todayIso`:
```ts
/** @ADR-f06a-phat-hanh-vong-doi-011: GET /api/admin/phases/{id}/publish-check — một dòng "Kiểm tra trước khi phát hành". */
export type PublishCheckLevel = 'ok' | 'warn' | 'block';

export interface PublishCheckItem {
  level: PublishCheckLevel;
  code: string;
  text: string;
  sessions: string[];
  /** Chỉ có ở `exercise_without_video` — link "Thêm video" mở sửa bài trong thư viện. */
  exerciseId: string | null;
}

/** Ngày học viên mở app đầu tiên = max(ngày bắt đầu, hôm nay) — server tính. */
export interface PublishPreview {
  date: string;
  session: { name: string; exerciseCount: number; durationMinutes: number | null } | null;
  goal: string | null;
}

export interface PublishCheck {
  phaseId: string;
  phaseName: string;
  status: PhaseStatus;
  version: string;
  /** IClock.Today (giờ Việt Nam) — chọn lựa chọn "Khi nào phát hành". */
  today: string;
  startDate: string;
  endDate: string;
  weeks: number;
  sessionsPerWeek: number;
  programHasRunning: boolean;
  runningPhaseName: string | null;
  /** = không có dòng `block`. */
  canPublish: boolean;
  items: PublishCheckItem[];
  preview: PublishPreview;
}

/** POST /api/admin/phases/{id}/publish. */
export interface PublishBody {
  version: string;
  startToday: boolean;
}

const WEEKDAY_NAMES = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'] as const;

/** "2026-12-08" → "Thứ Ba" (tính trên DateOnly, không lệch múi giờ). */
export function weekdayName(date: string): string {
  const [y, m, d] = date.split('-').map(Number);
  return WEEKDAY_NAMES[new Date(Date.UTC(y, m - 1, d)).getUTCDay()];
}
```

`frontend/projects/admin/src/app/plans/plans.api.ts` — thêm `PublishBody, PublishCheck` vào import từ `./plan.models`, thêm hai method sau `clonePhase`:
```ts
  /** @ADR-f06a-phat-hanh-vong-doi-011: lỗi chặn + cảnh báo + mục đạt + xem trước (chỉ đọc). */
  publishCheck(id: string): Observable<PublishCheck> {
    return this.http.get<PublishCheck>(this.url(`/phases/${id}/publish-check`));
  }

  /** @ADR-f06a-phat-hanh-vong-doi-011: 200 = phase sau phát hành (Scheduled hoặc Running, version mới). */
  publishPhase(id: string, body: PublishBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/publish`), body);
  }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/plan*.spec.ts"`
Expected: PASS.

- [ ] **Step 3: Component spec màn phát hành (đỏ)**

`frontend/projects/admin/src/app/plans/phase-publish.component.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PhasePublishComponent } from './phase-publish.component';
import { PublishCheck } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const CHECK = '/api/admin/phases/p1/publish-check';
const PUBLISH = '/api/admin/phases/p1/publish';

function check(overrides: Partial<PublishCheck> = {}): PublishCheck {
  return {
    phaseId: 'p1', phaseName: 'Phase 3', status: 'Draft', version: 'v1', today: '2026-12-04', startDate: '2026-12-08',
    endDate: '2027-01-04', weeks: 4, sessionsPerWeek: 5, programHasRunning: false, runningPhaseName: null, canPublish: true,
    items: [
      { level: 'ok', code: 'schedule_ok', text: 'Lịch đủ 5 buổi mỗi tuần, 4 tuần', sessions: [], exerciseId: null },
      { level: 'ok', code: 'checkin_ok', text: 'Chỉ tiêu check-in: bước, ngủ, cân nặng', sessions: [], exerciseId: null },
      { level: 'warn', code: 'exercise_without_video', text: 'Landmine press chưa có video mẫu.', sessions: [], exerciseId: 'x9' },
    ],
    preview: { date: '2026-12-08', session: { name: 'Pull', exerciseCount: 5, durationMinutes: 60 }, goal: 'Giữ nhịp giảm 0,2–0,3 kg/tuần.' },
    ...overrides,
  };
}

describe('PhasePublishComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  async function setup(initial: PublishCheck = check()) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhasePublishComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(CHECK).flush(initial);
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Hoàng Minh Đức', coachingStatus: 'Active' });
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const text = (selector: string) => el.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();
    const button = (label: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement | undefined;
    const link = (label: string) => [...el.querySelectorAll('a')].find((a) => a.textContent?.trim() === label) as HTMLAnchorElement | undefined;
    const modes = () => [...el.querySelectorAll('fieldset label')].map((l) => ({
      title: l.querySelector('.m-title')?.textContent?.trim(),
      description: l.querySelector('.m-desc')?.textContent?.trim(),
      checked: (l.querySelector('input[type="radio"]') as HTMLInputElement).checked,
    }));
    const pick = async (title: string) => {
      const label = [...el.querySelectorAll('fieldset label')].find((l) => l.querySelector('.m-title')?.textContent?.trim() === title)!;
      (label.querySelector('input') as HTMLInputElement).click();
      await render();
    };
    return { fixture, http, el, render, text, button, link, modes, pick };
  }

  // @ADR-f06a-phat-hanh-vong-doi-013: tiêu đề, đường dẫn, khung điện thoại như prototype AdPhatHanh
  it('shows the breadcrumb, heading and the phone preview', async () => {
    const { el, text, link } = await setup();

    expect(text('h1')).toBe('Xem trước và phát hành Phase 3');
    expect([...el.querySelectorAll('.crumbs a')].map((a) => a.getAttribute('href'))).toEqual(['/hoc-vien/s1', '/hoc-vien/s1/giao-an/p1']);
    expect([...el.querySelectorAll('.crumbs a, .crumbs .here')].map((n) => n.textContent?.trim())).toEqual(['Hoàng Minh Đức', 'Soạn Phase 3', 'Phát hành']);
    expect(el.querySelector('section[aria-label="Xem trước như học viên"] h2')?.textContent?.trim()).toBe('Học viên sẽ thấy trên điện thoại');
    expect(text('.p-date')).toBe('Thứ Ba, 08/12');
    expect(text('.p-head')).toBe('Phase 3 bắt đầu 08/12');
    expect([text('.p-label'), text('.p-name'), text('.p-count')]).toEqual(['Buổi hôm nay', 'Pull', '5 bài, khoảng 60 phút']);
    expect([text('.p-goal-label'), text('.p-goal-text')]).toEqual(['Mục tiêu Phase 3', 'Giữ nhịp giảm 0,2–0,3 kg/tuần.']);
    expect(link('Quay lại soạn')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/p1');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-012): bắt đầu hôm nay → "bắt đầu hôm nay"; không buổi → "Ngày nghỉ";
  // không mục tiêu → ẩn thẻ; thiếu thời lượng → chỉ số bài
  it('adapts the preview to today, a rest day and a missing goal', async () => {
    const { el, text } = await setup(check({
      startDate: '2026-12-04', preview: { date: '2026-12-04', session: null, goal: null },
    }));

    expect(text('.p-head')).toBe('Phase 3 bắt đầu hôm nay');
    expect([text('.p-label'), text('.p-name')]).toEqual(['Buổi hôm nay', 'Ngày nghỉ']);
    expect(el.querySelector('.p-count')).toBeNull();
    expect(el.querySelector('.p-goal')).toBeNull();
  });

  it('shows only the exercise count when the session has no duration', async () => {
    const { text } = await setup(check({ preview: { date: '2026-12-08', session: { name: 'Pull', exerciseCount: 5, durationMinutes: null }, goal: null } }));

    expect(text('.p-count')).toBe('5 bài');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-008…011): dòng đạt có dấu check, cảnh báo có chấm vàng + "Thêm video"
  it('lists the checks with icons and the add-video link', async () => {
    const { el, link } = await setup();

    const rows = [...el.querySelectorAll('section[aria-labelledby="h-kt"] li')];
    expect(rows.slice(0, 2).map((r) => r.textContent?.trim())).toEqual(['Lịch đủ 5 buổi mỗi tuần, 4 tuần', 'Chỉ tiêu check-in: bước, ngủ, cân nặng']);
    expect(rows[2].textContent).toContain('Landmine press chưa có video mẫu.');
    expect(rows[0].querySelector('svg[aria-hidden="true"]')).not.toBeNull();
    expect(rows[2].querySelector('.dot[aria-hidden="true"]')?.classList.contains('block')).toBe(false);
    expect(link('Thêm video')?.getAttribute('href')).toBe('/thu-vien/bai-tap/x9/sua');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-014): ngày bắt đầu sau hôm nay → 3 lựa chọn, mặc định "Đặt ngày bắt đầu"
  it('offers three options for a future start and defaults to scheduling', async () => {
    const { modes, button } = await setup();

    expect(modes()).toEqual([
      { title: 'Phát hành ngay', description: 'Học viên thấy Phase 3 từ hôm nay; ngày bắt đầu đổi thành 04/12/2026.', checked: false },
      { title: 'Đặt ngày bắt đầu 08/12/2026', description: 'Trạng thái Đã lên lịch. Tự chạy lúc 00:00 giờ Việt Nam ngày 08/12.', checked: true },
      { title: 'Giữ ở dạng nháp', description: 'Chưa phát hành, học viên chưa thấy.', checked: false },
    ]);
    expect(button('Lên lịch phát hành')?.disabled).toBe(false);
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (OQ-T4, BR-f06a-phat-hanh-vong-doi-013): còn phase đang chạy → ẩn "Phát hành ngay"; ngày bắt đầu sau
  // hôm nay → "Đặt ngày bắt đầu" (mặc định) + "Giữ ở dạng nháp"
  it('hides publish-now while another phase is running', async () => {
    const { modes, button } = await setup(check({ programHasRunning: true, runningPhaseName: 'Phase 2' }));

    expect(modes()).toEqual([
      { title: 'Đặt ngày bắt đầu 08/12/2026', description: 'Trạng thái Đã lên lịch. Tự chạy lúc 00:00 giờ Việt Nam ngày 08/12.', checked: true },
      { title: 'Giữ ở dạng nháp', description: 'Chưa phát hành, học viên chưa thấy.', checked: false },
    ]);
    expect(button('Lên lịch phát hành')?.disabled).toBe(false);
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (OQ-T4, BR-f06a-phat-hanh-vong-doi-013): ngày bắt đầu ≤ hôm nay mà còn phase đang chạy → chỉ "Giữ ở
  // dạng nháp"; dòng chặn running_exists của server hiện trong "Kiểm tra trước khi phát hành"
  it('only keeps the draft when the start date has come while another phase is running', async () => {
    const running = 'Phase Phase 2 đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.';
    const { el, modes, button } = await setup(check({
      startDate: '2026-12-01', programHasRunning: true, runningPhaseName: 'Phase 2', canPublish: false,
      items: [{ level: 'block', code: 'running_exists', text: running, sessions: [], exerciseId: null }],
      preview: { date: '2026-12-04', session: null, goal: null },
    }));

    expect(modes()).toEqual([{ title: 'Giữ ở dạng nháp', description: 'Chưa phát hành, học viên chưa thấy.', checked: true }]);
    expect(el.querySelector('section[aria-labelledby="h-kt"]')?.textContent).toContain(running);
    expect(button('Lưu nháp')?.disabled).toBe(false);
    expect(button('Phát hành ngay')).toBeUndefined();
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-012): ngày bắt đầu ≤ hôm nay → chỉ "Phát hành ngay" (mặc định) + "Giữ nháp"
  it('offers only publish-now and keep-draft when the start date has come', async () => {
    const { modes, button } = await setup(check({ startDate: '2026-12-01', preview: { date: '2026-12-04', session: null, goal: null } }));

    expect(modes()).toEqual([
      { title: 'Phát hành ngay', description: 'Học viên thấy Phase 3 từ hôm nay.', checked: true },
      { title: 'Giữ ở dạng nháp', description: 'Chưa phát hành, học viên chưa thấy.', checked: false },
    ]);
    expect(button('Phát hành ngay')).toBeDefined();
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-012): "Phát hành ngay" → startToday true; server trả Running →
  // "Đã phát hành", ẩn lựa chọn và nút chính, nút phụ "Về giáo án"
  it('publishes now and reports the running phase', async () => {
    const { el, http, button, link, pick, render, text } = await setup();

    await pick('Phát hành ngay');
    button('Phát hành ngay')!.click();
    const req = http.expectOne({ method: 'POST', url: PUBLISH });
    expect(req.request.body).toEqual({ version: 'v1', startToday: true });
    req.flush({ id: 'p1', name: 'Phase 3', status: 'Running', startDate: '2026-12-04', version: 'v2' });
    await render();

    expect(text('p[role="status"]')).toBe('Đã phát hành Phase 3.');
    expect(el.querySelector('fieldset')).toBeNull();
    expect(button('Phát hành ngay')).toBeUndefined();
    expect(link('Về giáo án')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-014): "Lên lịch phát hành" → startToday false; thông báo theo server
  it('schedules the phase and shows the start date from the server', async () => {
    const { http, button, render, text } = await setup();

    button('Lên lịch phát hành')!.click();
    const req = http.expectOne({ method: 'POST', url: PUBLISH });
    expect(req.request.body).toEqual({ version: 'v1', startToday: false });
    req.flush({ id: 'p1', name: 'Phase 3', status: 'Scheduled', startDate: '2026-12-08', version: 'v2' });
    await render();

    expect(text('p[role="status"]')).toBe('Đã lên lịch Phase 3, bắt đầu 08/12/2026.');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013: "Giữ ở dạng nháp" không gọi API
  it('keeps the draft without calling the server', async () => {
    const { http, button, pick, render, text } = await setup();

    await pick('Giữ ở dạng nháp');
    button('Lưu nháp')!.click();
    await render();

    http.expectNone(PUBLISH);
    http.verify();
    expect(text('p[role="status"]')).toBe('Đã lưu nháp Phase 3.');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-003…006): có dòng chặn → chấm đỏ, nút phát hành tắt; "Lưu nháp" vẫn bấm được
  it('disables publishing while a blocking issue remains', async () => {
    const { el, button, pick } = await setup(check({
      canPublish: false,
      items: [{ level: 'block', code: 'session_without_exercises', text: 'Buổi Pull, Legs chưa có bài.', sessions: ['Pull', 'Legs'], exerciseId: null }],
    }));

    expect(el.querySelector('section[aria-labelledby="h-kt"] .dot')?.classList.contains('block')).toBe(true);
    expect(button('Lên lịch phát hành')?.disabled).toBe(true);
    await pick('Phát hành ngay');
    expect(button('Phát hành ngay')?.disabled).toBe(true);
    await pick('Giữ ở dạng nháp');
    expect(button('Lưu nháp')?.disabled).toBe(false);
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-004): server từ chối → câu báo + danh sách issues, tải lại kiểm tra
  it('shows the server issues and reloads the check after a rejected publish', async () => {
    const { el, http, button, render } = await setup();

    button('Lên lịch phát hành')!.click();
    http.expectOne({ method: 'POST', url: PUBLISH }).flush(
      { code: 'phase.not_publishable', title: 'Phase chưa đủ điều kiện phát hành.',
        issues: [{ code: 'session_without_exercises', text: 'Buổi Pull, Legs chưa có bài.', sessions: ['Pull', 'Legs'] }] },
      { status: 400, statusText: 'Bad Request' },
    );
    await render();
    http.expectOne(CHECK).flush(check({ canPublish: false }));
    await render();

    const alert = el.querySelector('[role="alert"]')!;
    expect(alert.querySelector('.msg-line')?.textContent?.trim()).toBe('Phase chưa đủ điều kiện phát hành.');
    expect([...alert.querySelectorAll('.issues li')].map((li) => li.textContent?.trim())).toEqual(['Buổi Pull, Legs chưa có bài.']);
    expect(button('Lên lịch phát hành')?.disabled).toBe(true);
  });

  // @ADR-f06a-phat-hanh-vong-doi-011: phase vừa lưu ở nơi khác → "Tải lại" lấy bản mới và xoá câu báo
  it('offers a reload after a version conflict', async () => {
    const { el, http, button, render } = await setup();

    button('Lên lịch phát hành')!.click();
    http.expectOne({ method: 'POST', url: PUBLISH }).flush(
      { code: 'phase.version_conflict', title: 'Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất.' },
      { status: 409, statusText: 'Conflict' },
    );
    await render();
    http.expectOne(CHECK).flush(check());
    await render();
    button('Tải lại')!.click();
    http.expectOne(CHECK).flush(check({ version: 'v2' }));
    await render();

    expect(el.querySelector('[role="alert"]')).toBeNull();
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-001): phase không còn Nháp → chỉ thông báo + "Về giáo án"
  it('only explains the status when the phase is no longer a draft', async () => {
    const { el, text, link } = await setup(check({ status: 'Scheduled' }));

    expect(text('p[role="status"]')).toBe('Phase 3 đang ở trạng thái Đã lên lịch. Chỉ phát hành được phase Nháp.');
    expect(el.querySelector('fieldset')).toBeNull();
    expect(link('Về giáo án')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an');
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-publish.component.spec.ts"`
Expected: FAIL — `Cannot find module './phase-publish.component'`.

- [ ] **Step 4: Cài `PhasePublishComponent`**

`frontend/projects/admin/src/app/plans/phase-publish.component.ts`:
```ts
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { problemCode, problemTitle } from '../exercises/exercises.api';
import { formatDateOnly } from '../students/format';
import { StudentDetail } from '../students/student.models';
import { StudentsApi } from '../students/students.api';
import { PHASE_STATUS_LABEL, PhaseDetail, PublishCheck, formatDayMonth, weekdayName } from './plan.models';
import { PlansApi } from './plans.api';

/** "Khi nào phát hành" — khoá lựa chọn như `mode` của prototype AdPhatHanh. */
export type PublishMode = 'ngay' | 'hen' | 'nhap';

interface ModeOption {
  key: PublishMode;
  title: string;
  description: string;
}

interface PublishError {
  text: string;
  issues: string[];
  conflict: boolean;
}

const CTA: Record<PublishMode, string> = { ngay: 'Phát hành ngay', hen: 'Lên lịch phát hành', nhap: 'Lưu nháp' };

/** `title` + `issues[].text` (phase.not_publishable) của ProblemDetails; extensions làm phẳng ra cấp gốc. */
function toPublishError(error: unknown): PublishError {
  const code = problemCode(error);
  const raw = code === 'phase.not_publishable' && error instanceof HttpErrorResponse && Array.isArray(error.error?.issues)
    ? (error.error.issues as { text?: unknown }[])
    : [];
  return {
    text: problemTitle(error, 'Không phát hành được phase. Vui lòng thử lại.'),
    issues: raw.map((i) => i.text).filter((t): t is string => typeof t === 'string'),
    conflict: code === 'phase.version_conflict',
  };
}

/**
 * @ADR-f06a-phat-hanh-vong-doi-013: màn "Xem trước và phát hành" — prototype AdPhatHanh (bỏ "Thay đổi so với phase trước" và khối
 * "Phiên bản giáo án" — F06b). Mọi kiểm tra nghiệp vụ ở server (publish-check + publish); câu báo hiện nguyên văn.
 */
@Component({
  selector: 'app-phase-publish',
  imports: [RouterLink],
  templateUrl: './phase-publish.component.html',
  styleUrl: './phase-publish.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhasePublishComponent implements OnInit {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();
  /** Route param `:phaseId`. */
  readonly phaseId = input.required<string>();

  private readonly plans = inject(PlansApi);
  private readonly students = inject(StudentsApi);

  protected readonly check = signal<PublishCheck | null>(null);
  protected readonly student = signal<StudentDetail | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly mode = signal<PublishMode>('hen');
  protected readonly busy = signal(false);
  protected readonly error = signal<PublishError | null>(null);
  protected readonly done = signal<string | null>(null);
  /** Phase sau khi phát hành thành công — không còn là nháp. */
  protected readonly published = signal<PhaseDetail | null>(null);

  protected readonly statusLabel = PHASE_STATUS_LABEL;

  /** @BR-f06a-phat-hanh-vong-doi-014: ngày bắt đầu sau hôm nay (theo server, giờ Việt Nam). */
  private readonly future = computed(() => {
    const c = this.check();
    return c !== null && c.startDate > c.today;
  });

  protected readonly isDraft = computed(() => this.check()?.status === 'Draft');

  // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-014: lựa chọn theo ngày bắt đầu
  protected readonly modes = computed<ModeOption[]>(() => {
    const c = this.check();
    if (!c) return [];
    const now: ModeOption = {
      key: 'ngay',
      title: 'Phát hành ngay',
      description: this.future()
        ? `Học viên thấy ${c.phaseName} từ hôm nay; ngày bắt đầu đổi thành ${formatDateOnly(c.today)}.`
        : `Học viên thấy ${c.phaseName} từ hôm nay.`,
    };
    const scheduled: ModeOption = {
      key: 'hen',
      title: `Đặt ngày bắt đầu ${formatDateOnly(c.startDate)}`,
      description: `Trạng thái Đã lên lịch. Tự chạy lúc 00:00 giờ Việt Nam ngày ${formatDayMonth(c.startDate)}.`,
    };
    const draft: ModeOption = { key: 'nhap', title: 'Giữ ở dạng nháp', description: 'Chưa phát hành, học viên chưa thấy.' };
    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-T4): chương trình còn phase Đang chạy → ẩn "Phát hành ngay" ở mọi ngày bắt đầu
    const options = this.future() ? [now, scheduled, draft] : [now, draft];
    return c.programHasRunning ? options.filter((m) => m.key !== 'ngay') : options;
  });

  protected readonly cta = computed(() => CTA[this.mode()]);

  // @BR-f06a-phat-hanh-vong-doi-003…006: còn dòng chặn thì không phát hành; "Lưu nháp" luôn bấm được
  protected readonly canSubmit = computed(() => !this.busy() && (this.mode() === 'nhap' || (this.check()?.canPublish ?? false)));

  protected readonly previewDate = computed(() => {
    const p = this.check()?.preview;
    return p ? `${weekdayName(p.date)}, ${formatDayMonth(p.date)}` : '';
  });

  protected readonly previewTitle = computed(() => {
    const c = this.check();
    if (!c) return '';
    return c.preview.date === c.today ? `${c.phaseName} bắt đầu hôm nay` : `${c.phaseName} bắt đầu ${formatDayMonth(c.preview.date)}`;
  });

  protected readonly previewCount = computed(() => {
    const s = this.check()?.preview.session;
    if (!s) return '';
    return s.durationMinutes ? `${s.exerciseCount} bài, khoảng ${s.durationMinutes} phút` : `${s.exerciseCount} bài`;
  });

  ngOnInit(): void {
    void this.load();
    void this.loadStudent();
  }

  /** Mở màn và "Tải lại" sau 409: lấy kiểm tra mới, bỏ câu báo cũ. */
  protected async load(): Promise<void> {
    this.error.set(null);
    this.done.set(null);
    await this.refresh();
  }

  protected pick(mode: PublishMode): void {
    this.mode.set(mode);
    this.done.set(null);
  }

  protected async submit(): Promise<void> {
    const c = this.check();
    if (!c || !this.canSubmit()) return;
    this.error.set(null);
    this.done.set(null);
    // Phase đã lưu ở màn Soạn — "Giữ ở dạng nháp" không gọi server
    if (this.mode() === 'nhap') {
      this.done.set(`Đã lưu nháp ${c.phaseName}.`);
      return;
    }
    this.busy.set(true);
    try {
      const p = await firstValueFrom(this.plans.publishPhase(c.phaseId, { version: c.version, startToday: this.mode() === 'ngay' }));
      this.published.set(p);
      // Thông báo theo trạng thái server trả (BR-f06a-phat-hanh-vong-doi-012…014)
      this.done.set(p.status === 'Running'
        ? `Đã phát hành ${p.name}.`
        : `Đã lên lịch ${p.name}, bắt đầu ${formatDateOnly(p.startDate)}.`);
    } catch (error) {
      this.error.set(toPublishError(error));
      await this.refresh();
    } finally {
      this.busy.set(false);
    }
  }

  private async refresh(): Promise<void> {
    try {
      this.check.set(await firstValueFrom(this.plans.publishCheck(this.phaseId())));
      this.loadFailed.set(false);
      // Mặc định như prototype: hẹn ngày khi ngày bắt đầu sau hôm nay, ngược lại phát hành ngay — hoặc lựa chọn đầu tiên còn lại khi
      // "Phát hành ngay" bị ẩn (OQ-T4 → "Giữ ở dạng nháp")
      if (!this.modes().some((m) => m.key === this.mode())) this.mode.set(this.future() ? 'hen' : (this.modes()[0]?.key ?? 'nhap'));
    } catch {
      this.loadFailed.set(true);
    }
  }

  private async loadStudent(): Promise<void> {
    try {
      this.student.set(await firstValueFrom(this.students.get(this.id())));
    } catch {
      // Không có tên vẫn phát hành được.
    }
  }
}
```

`frontend/projects/admin/src/app/plans/phase-publish.component.html`:
```html
@if (loadFailed()) {
  <p class="msg" role="alert"><span class="msg-line">Không tải được phase.</span> <button type="button" class="reload" (click)="load()">Tải lại</button></p>
}
@if (check(); as c) {
  <nav aria-label="Đường dẫn" class="crumbs">
    <a [routerLink]="['/hoc-vien', id()]">{{ student()?.fullName ?? 'Học viên' }}</a><span aria-hidden="true">/</span>
    <a [routerLink]="['/hoc-vien', id(), 'giao-an', c.phaseId]">Soạn {{ c.phaseName }}</a><span aria-hidden="true">/</span>
    <span class="here">Phát hành</span>
  </nav>
  <h1>Xem trước và phát hành {{ c.phaseName }}</h1>

  @if (!isDraft() && !published()) {
    <p class="msg" role="status">{{ c.phaseName }} đang ở trạng thái {{ statusLabel[c.status] }}. Chỉ phát hành được phase Nháp.</p>
    <div class="actions"><a class="ghost" [routerLink]="['/hoc-vien', id(), 'giao-an']">Về giáo án</a></div>
  } @else {
    <div class="body">
      <section class="preview" aria-label="Xem trước như học viên">
        <h2 class="preview-title">Học viên sẽ thấy trên điện thoại</h2>
        <div class="phone">
          <p class="p-date">{{ previewDate() }}</p>
          <p class="p-head">{{ previewTitle() }}</p>
          <div class="p-session">
            <span class="p-label">Buổi hôm nay</span>
            <span class="p-name">{{ c.preview.session?.name ?? 'Ngày nghỉ' }}</span>
            @if (c.preview.session) {
              <span class="p-count">{{ previewCount() }}</span>
            }
          </div>
          @if (c.preview.goal; as goal) {
            <div class="p-goal"><span class="p-goal-label">Mục tiêu {{ c.phaseName }}</span><span class="p-goal-text">{{ goal }}</span></div>
          }
        </div>
      </section>

      <div class="side">
        <section class="card" aria-labelledby="h-kt">
          <h2 id="h-kt" class="card-title">Kiểm tra trước khi phát hành</h2>
          <ul class="checks">
            @for (item of c.items; track $index) {
              <li class="check">
                @if (item.level === 'ok') {
                  <span class="ok-icon"><svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12l5 5 9-10"></path></svg></span>{{ item.text }}
                } @else {
                  <span aria-hidden="true" class="dot" [class.block]="item.level === 'block'"></span>
                  <span>{{ item.text }} @if (item.code === 'exercise_without_video' && item.exerciseId) {<a [routerLink]="['/thu-vien/bai-tap', item.exerciseId, 'sua']">Thêm video</a>}</span>
                }
              </li>
            }
          </ul>
        </section>

        @if (!published()) {
          <fieldset class="card">
            <legend>Khi nào phát hành</legend>
            @for (m of modes(); track m.key) {
              <label class="mode" [class.on]="mode() === m.key">
                <input type="radio" name="mode" [checked]="mode() === m.key" (change)="pick(m.key)">
                <span><span class="m-title">{{ m.title }}</span><span class="m-desc">{{ m.description }}</span></span>
              </label>
            }
          </fieldset>
        }

        @if (error(); as e) {
          <div class="msg" role="alert">
            <p class="msg-line">{{ e.text }} @if (e.conflict) {<button type="button" class="reload" (click)="load()">Tải lại</button>}</p>
            @if (e.issues.length) {
              <ul class="issues">
                @for (t of e.issues; track $index) {
                  <li>{{ t }}</li>
                }
              </ul>
            }
          </div>
        }
        @if (done(); as d) {
          <p class="done" role="status">{{ d }}</p>
        }

        <div class="actions">
          @if (!published()) {
            <button type="button" class="cta" [disabled]="!canSubmit()" (click)="submit()">{{ cta() }}</button>
            <a class="ghost" [routerLink]="['/hoc-vien', id(), 'giao-an', c.phaseId]">Quay lại soạn</a>
          } @else {
            <a class="ghost" [routerLink]="['/hoc-vien', id(), 'giao-an']">Về giáo án</a>
          }
        </div>
      </div>
    </div>
  }
}
```

`frontend/projects/admin/src/app/plans/phase-publish.component.scss` (giá trị nguyên văn tpl AdPhatHanh; `--font-head` = Barlow Condensed của `_tokens.scss`):
```scss
// Giá trị nguyên văn prototype AdPhatHanh (tpl + factory page()) — @ADR-f06a-phat-hanh-vong-doi-013.
:host { display: flex; flex-direction: column; gap: 22px; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 44px) 48px; }
.crumbs { font-size: 14px; color: var(--muted); display: flex; gap: 8px; flex-wrap: wrap; }
.crumbs a { color: var(--muted); }
.crumbs .here { color: var(--ink); }
h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 43px; line-height: 1.05; }

.body { display: flex; flex-wrap: wrap; gap: 24px; align-items: flex-start; }

// Cột xem trước — khung điện thoại
.preview { flex: 0 0 360px; max-width: 100%; display: flex; flex-direction: column; gap: 10px; }
.preview-title { margin: 0; font-size: 15px; font-weight: 600; }
.phone { border: 8px solid var(--ink); border-radius: 36px; overflow: hidden; background: var(--bg); padding: 18px 16px; display: flex;
  flex-direction: column; gap: 12px; }
.p-date { margin: 0; font-size: 12px; color: var(--muted); }
.p-head { margin: -8px 0 0; font-family: var(--font-head); font-weight: 800; font-size: 26px; line-height: 1.15; }
.p-session { background: var(--primary); color: var(--onPrimary); border-radius: 12px; padding: 14px; display: flex; flex-direction: column; gap: 6px; }
.p-label { font-size: 12px; font-weight: 600; }
.p-name { font-family: var(--font-head); font-weight: 800; font-size: 29px; line-height: 1; }
.p-count { font-size: 13px; }
.p-goal { background: var(--surface); border: 1px solid var(--line); border-radius: 14px; padding: 12px; display: flex; flex-direction: column; gap: 4px; }
.p-goal-label { font-size: 12px; color: var(--muted); }
.p-goal-text { font-size: 13px; line-height: 1.5; }

// Cột phải
.side { flex: 999 1 420px; min-width: 0; display: flex; flex-direction: column; gap: 16px; }
.card { margin: 0; background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex;
  flex-direction: column; gap: 10px; }
.card-title { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
legend { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; padding: 0 6px; }
.checks { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 8px; font-size: 14px; }
.check { display: flex; gap: 10px; align-items: center; }
.ok-icon { color: var(--ok); display: inline-flex; }
.dot { width: 16px; height: 16px; border-radius: 50%; background: var(--warn); flex-shrink: 0; }
.dot.block { background: var(--alert); } // suy ra — prototype không có dòng chặn

.mode { display: flex; gap: 12px; align-items: flex-start; padding: 12px 14px; border-radius: 14px; cursor: pointer; font-size: 15px;
  border: 1px solid var(--line); }
.mode.on { background: var(--soft); border: 1.5px solid var(--primary); }
.mode input { width: 18px; height: 18px; accent-color: var(--primary); margin: 2px 0 0; }
.m-title { display: block; font-weight: 600; }
.m-desc { display: block; font-size: 13px; color: var(--ink2); }

.done { margin: 0; padding: 12px 14px; border-radius: 14px; background: var(--okBg); color: var(--okInk); font-size: 14px; }
.actions { display: flex; flex-wrap: wrap; gap: 10px; }
.cta { height: 50px; padding: 0 26px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary);
  font-family: var(--font-head); font-weight: 700; font-size: 20px; cursor: pointer; }
.cta:disabled { opacity: .6; cursor: default; }
.ghost { display: inline-flex; align-items: center; box-sizing: border-box; height: 50px; padding: 0 22px; border-radius: 999px;
  border: 1px solid var(--field); color: var(--ink); text-decoration: none; font-weight: 600; }

// Câu báo lỗi — cùng kiểu .msg của màn Soạn
.msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
.msg-line { margin: 0; }
.issues { margin: 6px 0 0; padding-left: 18px; font-weight: 400; }
.reload { margin-left: 8px; height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
  color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }

@media (max-width: 879.98px) { h1 { font-size: 38px; } }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-publish.component.spec.ts"`
Expected: PASS (15 test).

- [ ] **Step 5: Route + nút "Xem trước và phát hành" trên màn Soạn (test đỏ trước)**

`frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts` — thêm trước dòng `});` cuối cùng của file (trong `describe('PhaseEditorComponent')`):
```ts
  // @ADR-f06a-phat-hanh-vong-doi-013: phase Nháp → nút "Xem trước và phát hành" mở route phat-hanh (guard hỏi nếu còn thay đổi)
  describe('xem trước và phát hành', () => {
    const publishLink = (el: HTMLElement) =>
      [...el.querySelectorAll('a')].find((a) => a.textContent?.trim() === 'Xem trước và phát hành') as HTMLAnchorElement | undefined;

    it('links a draft phase to the publish screen', async () => {
      const { el } = await setup();

      expect(publishLink(el)?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/p1/phat-hanh');
      expect(publishLink(el)?.classList.contains('primary')).toBe(true);
    });

    it('hides the link once the phase is published or the student has ended coaching', async () => {
      const scheduled = await setup(phase({ status: 'Scheduled' }));
      expect(publishLink(scheduled.el)).toBeUndefined();
      TestBed.resetTestingModule();

      const ended = await setup(phase(), 'Ended');
      expect(publishLink(ended.el)).toBeUndefined();
    });
  });
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-editor.component.spec.ts"`
Expected: FAIL — 2 test mới (không có link).

`frontend/projects/admin/src/app/plans/phase-editor.component.html` — trong `.head-actions`, sau nút "Lưu nháp":
```html
      <!-- @ADR-f06a-phat-hanh-vong-doi-013: chỉ phase Nháp; rời màn qua unsavedChangesGuard nếu còn thay đổi -->
      @if (phase()!.status === 'Draft' && !readOnly()) {
        <a class="primary" [routerLink]="['/hoc-vien', id(), 'giao-an', phase()!.id, 'phat-hanh']">Xem trước và phát hành</a>
      }
```

`frontend/projects/admin/src/app/plans/phase-editor.component.scss` — thêm sau khối `.secondary:disabled` (nút chính 44px — CLAUDE.md "Nút chính", cùng `.primary` của màn Giáo án):
```scss
.primary { display: inline-flex; align-items: center; box-sizing: border-box; height: 44px; padding: 0 20px; border-radius: 999px; border: 0;
  background: var(--primary); color: var(--onPrimary); font: inherit; font-weight: 600; font-size: 15px; text-decoration: none; cursor: pointer; }
.primary:hover { color: var(--onPrimary); }
.primary:disabled { opacity: .6; cursor: default; }
```

`frontend/projects/admin/src/app/app.routes.ts` — thêm ngay sau route `hoc-vien/:id/giao-an/:phaseId/them-buoi`:
```ts
      // F06a: màn AdPhatHanh (@ADR-f06a-phat-hanh-vong-doi-013 — route tiếng Việt dưới /hoc-vien/:id/giao-an/:phaseId/…)
      {
        path: 'hoc-vien/:id/giao-an/:phaseId/phat-hanh',
        loadComponent: () => import('./plans/phase-publish.component').then((m) => m.PhasePublishComponent),
        title: 'Phát hành phase — Khu vực coach',
      },
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/**/*.spec.ts" && npx ng build admin`
Expected: PASS toàn bộ spec `plans/`; build admin không lỗi (lazy chunk `phase-publish-component`).

- [ ] **Step 6: Kiểm tay — so trực quan với prototype (Manual)**

Chạy `docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait`; đăng nhập admin `http://localhost:4200`; tạo một phase nháp đủ buổi (bắt đầu sau hôm nay, có một bài thiếu video) → màn Soạn bấm "Xem trước và phát hành". Mở `docs/duobexiuuu-coaching-design.html#AdPhatHanh` cạnh bên, so ở **1280px** và **390px** (DevTools device toolbar):
- H1 43px (390px: 38px), breadcrumb 14px; khung điện thoại viền 8px `--ink`, bo 36px, rộng 360px (390px: co 100%); thẻ buổi nền `--primary` bo 12px; card "Kiểm tra…" và fieldset bo 12px padding 16px 18px, tiêu đề Barlow 700 24px; nhãn lựa chọn bo 14px, chọn nền `--soft` viền 1.5px `--primary`; nút chính 50px Barlow 700 20px, nút phụ 50px viền `--field`; thông báo xong nền `--okBg`.
- Không cuộn ngang ở 390px; các nút xuống dòng (`flex-wrap`).
- Bấm "Thêm video" mở `/thu-vien/bai-tap/{id}/sua`; "Lên lịch phát hành" → "Đã lên lịch …, bắt đầu dd/MM/yyyy." rồi "Về giáo án" thấy badge "Đã lên lịch".
Ghi kết quả (ảnh chụp 2 độ rộng) vào mô tả PR; lệch giá trị nào thì sửa SCSS cho khớp prototype.

- [ ] **Step 7: Commit**

```bash
git add frontend/projects/admin/src/app/plans/plan.models.ts frontend/projects/admin/src/app/plans/plan.models.spec.ts frontend/projects/admin/src/app/plans/plans.api.ts frontend/projects/admin/src/app/plans/plans.api.spec.ts frontend/projects/admin/src/app/plans/phase-publish.component.ts frontend/projects/admin/src/app/plans/phase-publish.component.html frontend/projects/admin/src/app/plans/phase-publish.component.scss frontend/projects/admin/src/app/plans/phase-publish.component.spec.ts frontend/projects/admin/src/app/plans/phase-editor.component.html frontend/projects/admin/src/app/plans/phase-editor.component.scss frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts frontend/projects/admin/src/app/app.routes.ts
git commit -m "$(cat <<'EOF'
feat(plans): F06a T6 preview-and-publish screen for draft phases (ADR-f06a-phat-hanh-vong-doi-013)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```

---

### Task 7: [UI] Màn Soạn theo trạng thái (Đã lên lịch sửa được + "Thu hồi về nháp", Đang chạy/Kết thúc chỉ đọc) + "Kết thúc phase" trên màn Giáo án

**Files:**
- Modify: `frontend/projects/admin/src/app/plans/plan.models.ts` (`endedOn`, `EndPhaseBody`, `EndPhaseNext`, `EndPhaseResult`, `UnschedulePhaseBody`, `vietnamTodayIso`, `phaseStatusNotice`).
- Modify: `frontend/projects/admin/src/app/plans/plans.api.ts` (`unschedulePhase`, `endPhase`).
- Modify: `frontend/projects/admin/src/app/plans/phase-editor.component.{ts,html,scss}`.
- Create: `frontend/projects/admin/src/app/plans/phase-end-panel.component.ts` (*suy ra* — panel kết thúc inline).
- Modify: `frontend/projects/admin/src/app/plans/phase-list.component.ts`.
- Test: `frontend/projects/admin/src/app/plans/{plan.models.spec.ts, plans.api.spec.ts, phase-editor.component.spec.ts, phase-end-panel.component.spec.ts (mới), phase-list.component.spec.ts}`.

**Interfaces:**
- Consumes: Task 4 `POST /api/admin/phases/{id}/end { version, nextStart: "today" | "scheduled" | null, reason: string | null }` → `200 EndPhaseResultDto { phase: PhaseDetailDto (phase vừa kết thúc), next: { phaseId, phaseName, startDate, keptScheduledStart, overlapsPhaseName } | null }` (BR-026, OQ-08: bắt đầu hôm nay mà chồng phase sau nữa → server giữ ngày hẹn, `keptScheduledStart = true`); lỗi `phase.end_reason_too_long` (400, "Lý do kết thúc tối đa 500 ký tự."), `phase.end_not_running`, `phase.version_conflict`, `phase.next_start_invalid`, `phase.conflict`. Task 5 `POST /api/admin/phases/{id}/unschedule { version }` → `200 PhaseDetailDto` (`status = Draft`); `PUT` phase Đã lên lịch → 400 `phase.not_publishable` + `issues[{ code, text, sessions }]`; Đang chạy/Kết thúc → 409 `phase.not_editable`. Task 1/4: `PhaseListItemDto`/`PhaseDetailDto` có `endedOn` (`"yyyy-MM-dd"` | null). Task 6: nút "Xem trước và phát hành" trong `.head-actions` của `phase-editor.component.html`, `.primary` trong `phase-editor.component.scss`. Sẵn có: `formatDateOnly` (`../students/format`), `problemCode`/`problemTitle`, `PlansApi.getPhase`, `StatusBadgeComponent`.
- Produces:
  ```ts
  // plan.models.ts
  // PhaseListItem, PhaseDetail: + endedOn?: string | null   (tuỳ chọn để fixture cũ của spec vẫn hợp lệ)
  export interface EndPhaseBody { version: string; nextStart: 'today' | 'scheduled' | null; reason: string | null; }
  export interface EndPhaseNext { phaseId: string; phaseName: string; startDate: string; keptScheduledStart: boolean; overlapsPhaseName: string | null; }
  export interface EndPhaseResult { phase: PhaseDetail; next: EndPhaseNext | null; }
  export interface UnschedulePhaseBody { version: string; }
  export function vietnamTodayIso(now?: number): string;   // NFR-f06a-phat-hanh-vong-doi-004: "yyyy-MM-dd" theo UTC+7
  export function phaseStatusNotice(p: { status: PhaseStatus; startDate: string; endedOn?: string | null }): string | null;
  //   Scheduled → "Phase đã lên lịch, bắt đầu {dd/MM/yyyy}. Thay đổi được lưu ngay, phase vẫn đã lên lịch."
  //   Running   → "Phase đang chạy chỉ xem được. Sửa giáo án đang chạy sẽ có ở bản cập nhật sau."
  //   Ended     → "Phase đã kết thúc ngày {dd/MM/yyyy}. Chỉ xem được."      Draft → null
  // plans.api.ts
  unschedulePhase(id: string, body: UnschedulePhaseBody): Observable<PhaseDetail>; // POST /api/admin/phases/{id}/unschedule
  endPhase(id: string, body: EndPhaseBody): Observable<EndPhaseResult>;            // POST /api/admin/phases/{id}/end
  // phase-end-panel.component.ts
  @Component({ selector: 'app-phase-end-panel' }) export class PhaseEndPanelComponent {
    readonly phase = input.required<PhaseListItem>();      // phase Đang chạy
    readonly next = input<PhaseListItem | null>(null);     // phase Đã lên lịch tới hẹn sớm nhất (null khi học viên Ended)
    readonly today = input.required<string>();             // vietnamTodayIso() lúc mở panel
    readonly ended = output<EndPhaseResult>();
    readonly cancelled = output<void>();
  }
  ```

Task 7 không có dòng Owns (không own id mới; ADR-f06a-phat-hanh-vong-doi-013 thuộc Task 6). Comment UI vẫn ghi `@ADR-f06a-phat-hanh-vong-doi-013` kèm BR tham chiếu (019–028, 030–033).

**Lệch / Giả định:**
- Tech-design gọi hằng `PHASE_LOCK_NOTICE`; plan dùng hàm `phaseStatusNotice` vì câu "kết thúc ngày {dd/MM/yyyy}" và "bắt đầu {dd/MM/yyyy}" phụ thuộc dữ liệu phase.
- `PhaseListItem` không có `version` → panel kết thúc `GET /api/admin/phases/{id}` lúc mở để lấy version (nút "Kết thúc phase" tắt tới khi có version); 409 `phase.version_conflict` hiện câu báo, coach bấm Huỷ rồi mở lại.
- "Thu hồi về nháp" dùng `window.confirm` (như "Xoá phase"); thành công áp bản server trả (Nháp) — thay đổi chưa lưu trên màn bị bỏ (câu xác nhận đã nói rõ hệ quả với học viên; bản đang soạn của coach thì nạp lại như "Tải lại").
- Panel có ô "Lý do kết thúc (không bắt buộc)" (BR-023, OQ-07 — `textarea` `maxlength=500`, 3 dòng, style input của màn Soạn); gửi `reason` đã trim, rỗng → `null`. Panel không còn xử lý riêng lỗi chồng ngày phase sau nữa (OQ-08 — server giữ ngày hẹn và trả `next.keptScheduledStart`); màn Giáo án hiện câu báo giữ ngày hẹn theo tech-design §3 UI.
- Học viên Ended: "Kết thúc phase" vẫn hiện cho dòng Đang chạy (ADR-009), panel không nêu phase kế tiếp; nút "Lưu nháp" của phase Nháp/Đã lên lịch vẫn hiện nhưng tắt như F05a. Phase Đang chạy/Kết thúc: ẩn nút lưu.
- Không có scenario `@web`; kiểm tay ở 390px/1280px (Step 9).

- [ ] **Step 1: Test model + API (đỏ)**

`frontend/projects/admin/src/app/plans/plan.models.spec.ts` — thêm `phaseStatusNotice, vietnamTodayIso` vào import và thêm cuối file:
```ts
describe('F06a phase status helpers', () => {
  // NFR-f06a-phat-hanh-vong-doi-004: "hôm nay" theo giờ Việt Nam — 17:00 UTC ngày 03/12 đã là 00:00 ngày 04/12 ở Việt Nam
  it('gives today in Vietnam time whatever the machine timezone', () => {
    expect(vietnamTodayIso(Date.UTC(2026, 11, 3, 16, 59))).toBe('2026-12-03');
    expect(vietnamTodayIso(Date.UTC(2026, 11, 3, 17, 0))).toBe('2026-12-04');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-030 … 033): câu trạng thái trên màn Soạn
  it('explains what can be edited in each status', () => {
    expect(phaseStatusNotice({ status: 'Draft', startDate: '2026-12-08' })).toBeNull();
    expect(phaseStatusNotice({ status: 'Scheduled', startDate: '2026-12-08' }))
      .toBe('Phase đã lên lịch, bắt đầu 08/12/2026. Thay đổi được lưu ngay, phase vẫn đã lên lịch.');
    expect(phaseStatusNotice({ status: 'Running', startDate: '2026-11-10' }))
      .toBe('Phase đang chạy chỉ xem được. Sửa giáo án đang chạy sẽ có ở bản cập nhật sau.');
    expect(phaseStatusNotice({ status: 'Ended', startDate: '2026-11-10', endedOn: '2026-12-01' }))
      .toBe('Phase đã kết thúc ngày 01/12/2026. Chỉ xem được.');
  });
});
```

`frontend/projects/admin/src/app/plans/plans.api.spec.ts` — thêm `it` trong `describe('PlansApi')`:
```ts
  // @ADR-f06a-phat-hanh-vong-doi-011: thu hồi + kết thúc
  it('unschedules and ends a phase', () => {
    const { api, http } = setup();

    api.unschedulePhase('p1', { version: 'v1' }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p1/unschedule' }).request.body).toEqual({ version: 'v1' });

    api.endPhase('p2', { version: 'v2', nextStart: 'scheduled', reason: 'Học viên chấn thương vai' }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).request.body)
      .toEqual({ version: 'v2', nextStart: 'scheduled', reason: 'Học viên chấn thương vai' });
    http.verify();
  });
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/plan*.spec.ts"`
Expected: FAIL — `vietnamTodayIso`/`phaseStatusNotice`/`unschedulePhase`/`endPhase` chưa có (TS2305/TS2339).

- [ ] **Step 2: Cài model + API**

`frontend/projects/admin/src/app/plans/plan.models.ts`:
- thêm `import { formatDateOnly } from '../students/format';` dưới các import hiện có;
- trong `interface PhaseListItem` sau `status: PhaseStatus;` và trong `interface PhaseDetail` sau `status: PhaseStatus;` thêm:
```ts
  /** @BR-f06a-phat-hanh-vong-doi-020: ngày kết thúc thực tế (giờ Việt Nam) — chỉ có khi Kết thúc. */
  endedOn?: string | null;
```
- thêm cuối file:
```ts
/** @ADR-f06a-phat-hanh-vong-doi-011: POST /api/admin/phases/{id}/unschedule. */
export interface UnschedulePhaseBody {
  version: string;
}

/** @ADR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-025: nextStart null = hôm nay (server mặc định). */
export interface EndPhaseBody {
  version: string;
  nextStart: 'today' | 'scheduled' | null;
  /** @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn, đã trim; null = không ghi. */
  reason: string | null;
}

/** @ADR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-026: phase kế tiếp chạy trong cùng lần kết thúc. */
export interface EndPhaseNext {
  phaseId: string;
  phaseName: string;
  startDate: string;
  /** true = chọn/mặc định hôm nay nhưng sẽ chồng phase sau nữa → server giữ ngày hẹn (OQ-08). */
  keptScheduledStart: boolean;
  overlapsPhaseName: string | null;
}

/** @ADR-f06a-phat-hanh-vong-doi-011: 200 của POST /api/admin/phases/{id}/end. */
export interface EndPhaseResult {
  /** Phase vừa kết thúc (version mới). */
  phase: PhaseDetail;
  next: EndPhaseNext | null;
}

/** NFR-f06a-phat-hanh-vong-doi-004: "hôm nay" theo giờ Việt Nam (UTC+7 cố định), không theo múi giờ của máy. */
export function vietnamTodayIso(now: number = Date.now()): string {
  return new Date(now + 7 * 60 * 60 * 1000).toISOString().slice(0, 10);
}

/**
 * @ADR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-030 @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033:
 * câu trạng thái trên màn Soạn (*suy ra*); Nháp → null.
 */
export function phaseStatusNotice(p: { status: PhaseStatus; startDate: string; endedOn?: string | null }): string | null {
  switch (p.status) {
    case 'Scheduled':
      return `Phase đã lên lịch, bắt đầu ${formatDateOnly(p.startDate)}. Thay đổi được lưu ngay, phase vẫn đã lên lịch.`;
    case 'Running':
      return 'Phase đang chạy chỉ xem được. Sửa giáo án đang chạy sẽ có ở bản cập nhật sau.';
    case 'Ended':
      return p.endedOn ? `Phase đã kết thúc ngày ${formatDateOnly(p.endedOn)}. Chỉ xem được.` : 'Phase đã kết thúc. Chỉ xem được.';
    default:
      return null;
  }
}
```

`frontend/projects/admin/src/app/plans/plans.api.ts` — thêm `EndPhaseBody, EndPhaseResult, UnschedulePhaseBody` vào import, thêm sau `publishPhase` (Task 6):
```ts
  /** @BR-f06a-phat-hanh-vong-doi-028: 200 = phase đã về Nháp (version mới). */
  unschedulePhase(id: string, body: UnschedulePhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/unschedule`), body);
  }

  /** @BR-f06a-phat-hanh-vong-doi-019 @ADR-f06a-phat-hanh-vong-doi-010: 200 = phase vừa kết thúc + phase kế tiếp (nếu có). */
  endPhase(id: string, body: EndPhaseBody): Observable<EndPhaseResult> {
    return this.http.post<EndPhaseResult>(this.url(`/phases/${id}/end`), body);
  }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/plan*.spec.ts"`
Expected: PASS.

- [ ] **Step 3: Spec màn Soạn theo trạng thái (đỏ)**

`frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts` — thêm trước dòng `});` cuối cùng của file (sau khối `describe('xem trước và phát hành')` của Task 6):
```ts
  // @ADR-f06a-phat-hanh-vong-doi-013: màn Soạn theo trạng thái phase (*suy ra*)
  describe('theo trạng thái phase', () => {
    const notice = (el: HTMLElement) => el.querySelector('p.msg[role="status"]')?.textContent?.trim();

    // @BR-f06a-phat-hanh-vong-doi-030: phase Đã lên lịch sửa được như nháp, nút đổi chữ "Lưu thay đổi"
    it('lets a scheduled phase be edited and saved as a change', async () => {
      const s = await setup(phase({ status: 'Scheduled', startDate: '2026-12-08' }));

      expect(notice(s.el)).toBe('Phase đã lên lịch, bắt đầu 08/12/2026. Thay đổi được lưu ngay, phase vẫn đã lên lịch.');
      expect(s.button('Lưu nháp')).toBeUndefined();
      expect(s.button('Lưu thay đổi')?.disabled).toBe(false);
      expect(s.button('Thu hồi về nháp')?.disabled).toBe(false);
      expect(s.field('Tên buổi').matches(':disabled')).toBe(false);
    });

    // @BR-f06a-phat-hanh-vong-doi-031: lưu bị từ chối → câu báo + mọi buổi vi phạm
    it('lists every session issue when saving a scheduled phase is rejected', async () => {
      const s = await setup(phase({ status: 'Scheduled', startDate: '2026-12-08' }));

      s.button('Lưu thay đổi')!.click();
      s.http.expectOne({ method: 'PUT', url: PHASE }).flush(
        { code: 'phase.not_publishable', title: 'Phase chưa đủ điều kiện phát hành.', issues: [
          { code: 'session_without_exercises', text: 'Buổi Pull A chưa có bài.', sessions: ['Pull A'] },
          { code: 'session_unscheduled', text: 'Buổi Legs chưa xếp vào thứ nào.', sessions: ['Legs'] },
        ] },
        { status: 400, statusText: 'Bad Request' },
      );
      await s.render();

      expect(s.el.querySelector('p.msg[role="alert"]')?.textContent?.trim()).toBe('Phase chưa đủ điều kiện phát hành.');
      expect([...s.el.querySelectorAll('ul.issues li')].map((li) => li.textContent?.trim()))
        .toEqual(['Buổi Pull A chưa có bài.', 'Buổi Legs chưa xếp vào thứ nào.']);
    });

    // @BR-f06a-phat-hanh-vong-doi-028: thu hồi sau khi xác nhận → màn về Nháp
    it('unschedules after confirmation and shows the draft again', async () => {
      const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
      const s = await setup(phase({ status: 'Scheduled', startDate: '2026-12-08' }));

      s.button('Thu hồi về nháp')!.click();
      expect(confirm).toHaveBeenCalledWith('Thu hồi PPL + Upper về nháp? Học viên sẽ không nhận phase này cho tới khi phát hành lại.');
      const req = s.http.expectOne({ method: 'POST', url: `${PHASE}/unschedule` });
      expect(req.request.body).toEqual({ version: 'AAAAAAAAB9E=' });
      req.flush(phase({ status: 'Draft', startDate: '2026-12-08', version: 'AAAAAAAAB+A=' }));
      await s.render();

      expect(s.el.querySelector('.draft-badge')?.textContent?.trim()).toBe('Nháp');
      expect(notice(s.el)).toBeUndefined();
      expect(s.button('Lưu nháp')).toBeDefined();
      expect(s.button('Thu hồi về nháp')).toBeUndefined();
    });

    it('keeps the phase scheduled when the coach cancels the confirmation', async () => {
      vi.spyOn(window, 'confirm').mockReturnValue(false);
      const s = await setup(phase({ status: 'Scheduled', startDate: '2026-12-08' }));

      s.button('Thu hồi về nháp')!.click();

      s.http.expectNone(`${PHASE}/unschedule`);
      expect(s.button('Thu hồi về nháp')).toBeDefined();
    });

    // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033: Đang chạy / Kết thúc chỉ xem — mọi vùng sửa tắt, không nút lưu
    it.each([
      ['Running', null, 'Phase đang chạy chỉ xem được. Sửa giáo án đang chạy sẽ có ở bản cập nhật sau.'],
      ['Ended', '2026-12-01', 'Phase đã kết thúc ngày 01/12/2026. Chỉ xem được.'],
    ] as const)('is read-only for a %s phase', async (status, endedOn, text) => {
      const s = await setup(phase({ status, endedOn }));

      expect(notice(s.el)).toBe(text);
      expect(s.button('Lưu nháp')).toBeUndefined();
      expect(s.button('Lưu thay đổi')).toBeUndefined();
      expect(s.button('Thu hồi về nháp')).toBeUndefined();
      expect(s.field('Tên buổi').matches(':disabled')).toBe(true);
      expect(s.button('Xoá buổi')).toBeUndefined();
      expect(s.q('a.add-session')).toBeNull();
    });
  });
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-editor.component.spec.ts"`
Expected: FAIL — 6 test mới (không có câu trạng thái, nút "Lưu thay đổi"/"Thu hồi về nháp", phase Đang chạy vẫn sửa được); các test cũ vẫn PASS.

- [ ] **Step 4: Màn Soạn theo trạng thái**

`frontend/projects/admin/src/app/plans/phase-editor.component.ts`:
- import: thêm `phaseStatusNotice` vào danh sách import từ `./plan.models`.
- thêm hàm cấp module ngay sau `const LOCAL = 'local-';`:
```ts
/** @BR-f06a-phat-hanh-vong-doi-031: `issues[].text` của phase.not_publishable (extensions làm phẳng ra cấp gốc ProblemDetails). */
function problemIssues(error: unknown): string[] {
  if (problemCode(error) !== 'phase.not_publishable' || !(error instanceof HttpErrorResponse) || !Array.isArray(error.error?.issues)) return [];
  return (error.error.issues as { text?: unknown }[]).map((i) => i.text).filter((t): t is string => typeof t === 'string');
}
```
- thay dòng
```ts
  // @BR-f05a-phase-buoi-tap-031: server vẫn chặn (409 phase.student_ended); màn chỉ tắt Lưu nháp
  protected readonly readOnly = computed(() => this.student()?.coachingStatus === 'Ended');
```
  bằng:
```ts
  // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033: phase Đang chạy / Kết thúc chỉ xem (server 409 phase.not_editable)
  protected readonly locked = computed(() => {
    const status = this.phase()?.status;
    return status === 'Running' || status === 'Ended';
  });
  // @BR-f05a-phase-buoi-tap-031: server vẫn chặn (409 phase.student_ended); màn chỉ tắt Lưu nháp
  protected readonly readOnly = computed(() => this.student()?.coachingStatus === 'Ended' || this.locked());
  // @ADR-f06a-phat-hanh-vong-doi-013: câu trạng thái theo bản đã lưu (không theo ngày đang soạn)
  protected readonly statusNotice = computed(() => {
    const p = this.phase();
    return p ? phaseStatusNotice(p) : null;
  });
  // @BR-f06a-phat-hanh-vong-doi-030: phase Đã lên lịch lưu "thay đổi", không phải "nháp"
  protected readonly saveLabel = computed(() => (this.phase()?.status === 'Scheduled' ? 'Lưu thay đổi' : 'Lưu nháp'));
  /** @BR-f06a-phat-hanh-vong-doi-031: các buổi vi phạm của lần lưu gần nhất. */
  protected readonly issues = signal<string[]>([]);
```
- trong `save()`: sau `this.conflict.set(null);` (đầu hàm) thêm `this.issues.set([]);`; trong nhánh `else {` của `catch` ngay sau dòng `this.error.set(problemTitle(error, 'Không lưu được. Vui lòng thử lại.'));` thêm:
```ts
        this.issues.set(problemIssues(error)); // @BR-f06a-phat-hanh-vong-doi-031
```
- trong `apply()`: sau `this.error.set(null);` thêm `this.issues.set([]);`.
- thêm method ngay sau `save()`:
```ts
  // @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-013: thu hồi phase Đã lên lịch về Nháp (hỏi trước), áp bản server trả
  protected async unschedule(): Promise<void> {
    const p = this.phase();
    if (!p || p.status !== 'Scheduled' || this.busy()) return;
    if (!window.confirm(`Thu hồi ${p.name} về nháp? Học viên sẽ không nhận phase này cho tới khi phát hành lại.`)) return;
    this.error.set(null);
    this.conflict.set(null);
    this.issues.set([]);
    this.busy.set(true);
    try {
      this.apply(await firstValueFrom(this.plans.unschedulePhase(p.id, { version: p.version })));
    } catch (error) {
      if (problemCode(error) === 'phase.version_conflict') this.conflict.set(problemTitle(error, VERSION_CONFLICT));
      else this.error.set(problemTitle(error, 'Không thu hồi được phase. Vui lòng thử lại.'));
    } finally {
      this.busy.set(false);
    }
  }
```

`frontend/projects/admin/src/app/plans/phase-editor.component.html`:
- thay cả khối `<div class="head-actions">…</div>` (bản sau Task 6) bằng:
```html
    <div class="head-actions">
      <span class="draft-badge">{{ statusLabel[phase()!.status] }}</span>
      <!-- @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033: phase Đang chạy / Kết thúc không có nút lưu -->
      @if (!locked()) {
        <button type="button" class="secondary" [disabled]="busy() || readOnly() || pendingDefaults() > 0" (click)="save()">{{ saveLabel() }}</button>
      }
      <!-- @BR-f06a-phat-hanh-vong-doi-028 -->
      @if (phase()!.status === 'Scheduled' && !readOnly()) {
        <button type="button" class="secondary" [disabled]="busy()" (click)="unschedule()">Thu hồi về nháp</button>
      }
      <!-- @ADR-f06a-phat-hanh-vong-doi-013: chỉ phase Nháp; rời màn qua unsavedChangesGuard nếu còn thay đổi -->
      @if (phase()!.status === 'Draft' && !readOnly()) {
        <a class="primary" [routerLink]="['/hoc-vien', id(), 'giao-an', phase()!.id, 'phat-hanh']">Xem trước và phát hành</a>
      }
    </div>
```
- thay
```html
  @if (readOnly()) {
    <p class="msg" role="status">{{ endedNotice }}</p>
  }
```
  bằng:
```html
  @if (student()?.coachingStatus === 'Ended') {
    <p class="msg" role="status">{{ endedNotice }}</p>
  }
  @if (statusNotice(); as n) {
    <p class="msg" role="status">{{ n }}</p>
  }
```
- thay
```html
  @if (error(); as e) {
    <p class="msg" role="alert">{{ e }}</p>
  }
```
  bằng:
```html
  @if (error(); as e) {
    <p class="msg" role="alert">{{ e }}</p>
    @if (issues().length) {
      <ul class="issues">
        @for (t of issues(); track $index) {
          <li>{{ t }}</li>
        }
      </ul>
    }
  }
```

`frontend/projects/admin/src/app/plans/phase-editor.component.scss` — thêm sau dòng `.msg { … }`:
```scss
.issues { margin: -14px 0 0; padding: 0 14px 0 32px; font-size: 14px; color: var(--warn); } // nối liền câu báo phía trên (gap 22px của :host)
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-editor.component.spec.ts"`
Expected: PASS (mọi test cũ + 6 test mới + 2 test Task 6).

- [ ] **Step 5: Spec panel "Kết thúc phase" (đỏ)**

`frontend/projects/admin/src/app/plans/phase-end-panel.component.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { PhaseEndPanelComponent } from './phase-end-panel.component';
import { EndPhaseResult, PhaseDetail, PhaseListItem } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const running: PhaseListItem = { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Running' };
const result = (next: EndPhaseResult['next'] = null): EndPhaseResult => ({ phase: { id: 'p2', status: 'Ended' } as PhaseDetail, next });
const next = (startDate: string): PhaseListItem =>
  ({ id: 'p3', name: 'Phase 3', startDate, endDate: '2027-01-24', weeks: 8, status: 'Scheduled' });

describe('PhaseEndPanelComponent', () => {
  async function setup(nextPhase: PhaseListItem | null = null, today = '2026-12-10') {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhaseEndPanelComponent);
    fixture.componentRef.setInput('phase', running);
    fixture.componentRef.setInput('next', nextPhase);
    fixture.componentRef.setInput('today', today);
    const ended: EndPhaseResult[] = [];
    let cancelled = 0;
    fixture.componentInstance.ended.subscribe((p) => ended.push(p));
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p2' }).flush({ id: 'p2', version: 'v1' });
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const button = (label: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement | undefined;
    const lines = () => [...el.querySelectorAll('p.lead')].map((p) => p.textContent?.trim());
    const options = () => [...el.querySelectorAll('label.mode')].map((l) => ({
      title: l.querySelector('.m-title')?.textContent?.trim(),
      description: l.querySelector('.m-desc')?.textContent?.trim(),
      checked: (l.querySelector('input') as HTMLInputElement).checked,
    }));
    return { http, el, render, button, lines, options, ended, cancelled: () => cancelled };
  }

  // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-023: không phase kế tiếp → xác nhận +
  // ô lý do tuỳ chọn (để trống → reason null), nextStart null
  it('ends a running phase with the optional reason left empty', async () => {
    const { el, http, render, button, lines, ended } = await setup();

    const heading = el.querySelector('section h3')!;
    expect(heading.textContent?.trim()).toBe('Kết thúc Phase 2?');
    expect(el.querySelector('section')?.getAttribute('aria-labelledby')).toBe(heading.id);
    expect(lines()).toEqual(['Ngày kết thúc thực tế là hôm nay 10/12. Phase đã kết thúc không mở lại được.']);
    expect(el.querySelector('fieldset')).toBeNull();
    expect(el.querySelector('label.field .label')?.textContent?.trim()).toBe('Lý do kết thúc (không bắt buộc)');
    const area = el.querySelector('label.field textarea') as HTMLTextAreaElement;
    expect([area.getAttribute('maxlength'), area.getAttribute('rows'), area.value]).toEqual(['500', '3', '']);

    button('Kết thúc phase')!.click();
    const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' });
    expect(req.request.body).toEqual({ version: 'v1', nextStart: null, reason: null });
    req.flush(result());
    await render();

    expect(ended).toEqual([result()]);
  });

  // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do coach ghi được gửi (đã trim)
  it('sends the trimmed reason', async () => {
    const { el, http, render, button } = await setup();

    const area = el.querySelector('label.field textarea') as HTMLTextAreaElement;
    area.value = '  Học viên chấn thương vai  ';
    area.dispatchEvent(new Event('input'));
    await render();
    button('Kết thúc phase')!.click();

    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).request.body)
      .toEqual({ version: 'v1', nextStart: null, reason: 'Học viên chấn thương vai' });
  });

  // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-025: phase kế tiếp quá hẹn → chọn hôm nay (mặc định) hoặc giữ ngày hẹn
  it('lets the coach keep the booked start of an overdue next phase', async () => {
    const { el, http, render, button, lines, options } = await setup(next('2026-11-30'));

    expect(lines()).toEqual([
      'Ngày kết thúc thực tế là hôm nay 10/12. Phase đã kết thúc không mở lại được.',
      'Phase kế tiếp Phase 3 đã tới ngày hẹn 30/11.',
    ]);
    expect(options()).toEqual([
      { title: 'Bắt đầu hôm nay 10/12', description: 'Tuần 1 tính từ hôm nay.', checked: true },
      { title: 'Giữ ngày đã hẹn 30/11', description: 'Học viên vào thẳng tuần 2.', checked: false },
    ]);

    ([...el.querySelectorAll('label.mode input')][1] as HTMLInputElement).click();
    await render();
    button('Kết thúc phase')!.click();

    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).request.body)
      .toEqual({ version: 'v1', nextStart: 'scheduled', reason: null });
  });

  it('sends today by default for an overdue next phase', async () => {
    const { http, button } = await setup(next('2026-12-08'));

    button('Kết thúc phase')!.click();

    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).request.body)
      .toEqual({ version: 'v1', nextStart: 'today', reason: null });
  });

  // @BR-f06a-phat-hanh-vong-doi-024: hẹn đúng hôm nay → nêu phase kế tiếp, không có lựa chọn
  it('does not ask for a date when the next phase is booked for today', async () => {
    const { el, http, button, lines } = await setup(next('2026-12-10'));

    expect(lines()[1]).toBe('Phase kế tiếp Phase 3 đã tới ngày hẹn 10/12.');
    expect(el.querySelector('fieldset')).toBeNull();
    button('Kết thúc phase')!.click();

    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).request.body)
      .toEqual({ version: 'v1', nextStart: null, reason: null });
  });

  // @ADR-f06a-phat-hanh-vong-doi-010: server từ chối (vd. phase vừa được kết thúc ở nơi khác) → câu báo trong panel, không phát sự kiện
  it('shows a server error inside the panel', async () => {
    const { el, http, render, button, ended } = await setup(next('2026-12-08'));

    button('Kết thúc phase')!.click();
    http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).flush(
      { code: 'phase.end_not_running', title: 'Chỉ kết thúc được phase đang chạy.' },
      { status: 409, statusText: 'Conflict' },
    );
    await render();

    expect(el.querySelector('section [role="alert"]')?.textContent?.trim()).toBe('Chỉ kết thúc được phase đang chạy.');
    expect(ended).toEqual([]);
    expect(button('Kết thúc phase')?.disabled).toBe(false);
  });

  it('emits cancelled on Huỷ', async () => {
    const { button, cancelled } = await setup();

    button('Huỷ')!.click();

    expect(cancelled()).toBe(1);
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-end-panel.component.spec.ts"`
Expected: FAIL — `Cannot find module './phase-end-panel.component'`.

- [ ] **Step 6: Cài `PhaseEndPanelComponent`**

`frontend/projects/admin/src/app/plans/phase-end-panel.component.ts`:
```ts
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { problemTitle } from '../exercises/exercises.api';
import { EndPhaseResult, PhaseListItem, formatDayMonth } from './plan.models';
import { PlansApi } from './plans.api';

type NextStart = 'today' | 'scheduled';

/** Số ngày từ <paramref name="from"/> tới <paramref name="to"/> trên DateOnly (không lệch múi giờ). */
function daysBetween(from: string, to: string): number {
  const utc = (d: string) => {
    const [y, m, day] = d.split('-').map(Number);
    return Date.UTC(y, m - 1, day);
  };
  return Math.round((utc(to) - utc(from)) / 86_400_000);
}

/**
 * @ADR-f06a-phat-hanh-vong-doi-013 @ADR-f06a-phat-hanh-vong-doi-010: panel "Kết thúc phase" ngay dưới dòng phase Đang chạy trên màn
 * Giáo án (*suy ra* — prototype không có). Không dùng window.confirm vì có thể phải chọn ngày bắt đầu của phase kế tiếp. Lựa chọn
 * kiểu nhãn radio của AdPhatHanh. Mọi kiểm tra ở server; câu báo hiện nguyên văn.
 */
@Component({
  selector: 'app-phase-end-panel',
  template: `
    <section class="card" [attr.aria-labelledby]="headingId()">
      <h3 [id]="headingId()">Kết thúc {{ phase().name }}?</h3>
      <!-- @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-022 -->
      <p class="lead">Ngày kết thúc thực tế là hôm nay {{ day(today()) }}. Phase đã kết thúc không mở lại được.</p>
      @if (next(); as n) {
        <!-- @BR-f06a-phat-hanh-vong-doi-024 -->
        <p class="lead">Phase kế tiếp {{ n.name }} đã tới ngày hẹn {{ day(n.startDate) }}.</p>
        @if (hasChoice()) {
          <!-- @BR-f06a-phat-hanh-vong-doi-025: chỉ hôm nay hoặc ngày đã hẹn -->
          <fieldset class="choices">
            <legend class="sr-only">Ngày bắt đầu của {{ n.name }}</legend>
            @for (o of options(); track o.key) {
              <label class="mode" [class.on]="nextStart() === o.key">
                <input type="radio" [name]="'next-start-' + phase().id" [checked]="nextStart() === o.key" (change)="nextStart.set(o.key)">
                <span><span class="m-title">{{ o.title }}</span><span class="m-desc">{{ o.description }}</span></span>
              </label>
            }
          </fieldset>
        }
      }
      <!-- @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn, tối đa 500 ký tự -->
      <label class="field">
        <span class="label">Lý do kết thúc (không bắt buộc)</span>
        <textarea rows="3" maxlength="500" [value]="reason()" [disabled]="busy()" (input)="onReason($event)"></textarea>
      </label>
      @if (error(); as e) {
        <p class="msg" role="alert">{{ e }}</p>
      }
      <div class="actions">
        <button type="button" class="primary" [disabled]="busy() || !version()" (click)="end()">Kết thúc phase</button>
        <button type="button" class="secondary" [disabled]="busy()" (click)="cancelled.emit()">Huỷ</button>
      </div>
    </section>
  `,
  styles: `
    :host { display: block; flex: 1 1 100%; min-width: 0; }
    .card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex;
      flex-direction: column; gap: 10px; }
    h3 { margin: 0; font-size: 15px; font-weight: 600; }
    .lead { margin: 0; font-size: 14px; color: var(--ink2); }
    .choices { margin: 0; padding: 0; border: 0; min-width: 0; display: flex; flex-direction: column; gap: 10px; }
    /* Nhãn lựa chọn — nguyên văn AdPhatHanh */
    .mode { display: flex; gap: 12px; align-items: flex-start; padding: 12px 14px; border-radius: 14px; cursor: pointer; font-size: 15px;
      border: 1px solid var(--line); }
    .mode.on { background: var(--soft); border: 1.5px solid var(--primary); }
    .mode input { width: 18px; height: 18px; accent-color: var(--primary); margin: 2px 0 0; }
    .m-title { display: block; font-weight: 600; }
    .m-desc { display: block; font-size: 13px; color: var(--ink2); }
    /* Ô lý do — kiểu input của màn Soạn (tech-design §3 UI) */
    .field { display: flex; flex-direction: column; gap: 6px; }
    .field .label { font-size: 13px; font-weight: 600; color: var(--ink2); }
    .field textarea { border: 1px solid var(--field); border-radius: 10px; padding: 11px 12px; font: inherit; font-size: 14px;
      color: var(--ink); background: var(--surface); resize: vertical; min-width: 0; }
    .field textarea::placeholder { color: var(--faint); }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .primary { display: inline-flex; align-items: center; height: 44px; padding: 0 20px; border-radius: 999px; border: 0; background: var(--primary);
      color: var(--onPrimary); font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .secondary { height: 44px; padding: 0 22px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
      font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .primary:disabled, .secondary:disabled { opacity: .6; cursor: default; }
    .msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
    .sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseEndPanelComponent implements OnInit {
  /** Phase Đang chạy cần kết thúc. */
  readonly phase = input.required<PhaseListItem>();
  /** Phase Đã lên lịch tới hẹn sớm nhất (màn Giáo án tính; null khi không có hoặc học viên đã kết thúc coaching — ADR-009). */
  readonly next = input<PhaseListItem | null>(null);
  /** Hôm nay theo giờ Việt Nam ("yyyy-MM-dd") lúc mở panel. */
  readonly today = input.required<string>();
  /** Kết thúc xong — phase vừa kết thúc + phase kế tiếp (server). */
  readonly ended = output<EndPhaseResult>();
  readonly cancelled = output<void>();

  private readonly api = inject(PlansApi);

  protected readonly version = signal<string | null>(null);
  protected readonly nextStart = signal<NextStart>('today');
  /** @BR-f06a-phat-hanh-vong-doi-023: lý do coach gõ (chưa trim). */
  protected readonly reason = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly headingId = computed(() => `h-end-${this.phase().id}`);
  // Hẹn đúng hôm nay thì hai lựa chọn trùng nhau — không hỏi
  protected readonly hasChoice = computed(() => {
    const n = this.next();
    return n !== null && n.startDate < this.today();
  });
  protected readonly options = computed(() => {
    const n = this.next();
    if (!n) return [];
    const week = Math.floor(daysBetween(n.startDate, this.today()) / 7) + 1; // PhaseCalendar: tuần n từ start + 7(n-1)
    return [
      { key: 'today' as const, title: `Bắt đầu hôm nay ${formatDayMonth(this.today())}`, description: 'Tuần 1 tính từ hôm nay.' },
      { key: 'scheduled' as const, title: `Giữ ngày đã hẹn ${formatDayMonth(n.startDate)}`, description: `Học viên vào thẳng tuần ${week}.` },
    ];
  });

  protected readonly day = formatDayMonth;

  ngOnInit(): void {
    void this.loadVersion();
  }

  // @BR-f06a-phat-hanh-vong-doi-019 @ADR-f06a-phat-hanh-vong-doi-010: một lần gọi — kết thúc + chạy phase kế tiếp trong một transaction
  protected async end(): Promise<void> {
    const version = this.version();
    if (!version || this.busy()) return;
    this.error.set(null);
    this.busy.set(true);
    try {
      this.ended.emit(await firstValueFrom(this.api.endPhase(this.phase().id, {
        version,
        nextStart: this.hasChoice() ? this.nextStart() : null,
        reason: this.reason().trim() || null, // @BR-f06a-phat-hanh-vong-doi-023: rỗng → không ghi lý do
      })));
    } catch (error) {
      this.error.set(problemTitle(error, 'Không kết thúc được phase. Vui lòng thử lại.'));
    } finally {
      this.busy.set(false);
    }
  }

  protected onReason(event: Event): void {
    this.reason.set((event.target as HTMLTextAreaElement).value);
  }

  /** Dòng danh sách không có version — đọc phase lúc mở panel. */
  private async loadVersion(): Promise<void> {
    try {
      this.version.set((await firstValueFrom(this.api.getPhase(this.phase().id))).version);
    } catch {
      this.error.set('Không tải được phase. Vui lòng thử lại.');
    }
  }
}
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-end-panel.component.spec.ts"`
Expected: PASS (7 test).

- [ ] **Step 7: Spec màn Giáo án — ngày kết thúc thực tế, "Kết thúc phase" (đỏ)**

`frontend/projects/admin/src/app/plans/phase-list.component.spec.ts` — thêm trước dòng `});` cuối cùng của file:
```ts
  // @ADR-f06a-phat-hanh-vong-doi-013: kết thúc phase từ màn Giáo án (*suy ra*)
  describe('kết thúc phase', () => {
    const running: PhaseListItem = { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Running' };
    const overdue: PhaseListItem = { id: 'p3', name: 'Phase 3', startDate: '2026-12-08', endDate: '2027-01-04', weeks: 4, status: 'Scheduled' };
    const ended: PhaseListItem = {
      id: 'p1', name: 'Phase 1', startDate: '2026-10-13', endDate: '2026-11-09', weeks: 4, status: 'Ended', endedOn: '2026-11-05',
    };

    beforeEach(() => {
      vi.useFakeTimers({ toFake: ['Date'] });
      vi.setSystemTime(new Date(Date.UTC(2026, 11, 10, 2, 0))); // 10/12/2026 09:00 giờ Việt Nam
    });
    afterEach(() => vi.useRealTimers());

    // @BR-f06a-phat-hanh-vong-doi-020: dòng phase Kết thúc ghi ngày kết thúc thực tế
    it('shows the actual end date of an ended phase', async () => {
      const { el } = await setup([ended, running]);

      expect(el.querySelectorAll('li.phase .meta')[0].textContent?.trim()).toBe('13/10–09/11 · 4 tuần · kết thúc 05/11');
    });

    // @BR-f06a-phat-hanh-vong-doi-019: chỉ dòng Đang chạy có "Kết thúc phase"
    it('offers Kết thúc phase only on the running phase', async () => {
      const { el } = await setup([ended, running, overdue, draft]);

      const rows = [...el.querySelectorAll('li.phase')];
      expect(rows.map((r) => !!r.querySelector('button.end'))).toEqual([false, true, false, false]);
      expect(rows[1].querySelector('button.end')?.textContent?.trim()).toBe('Kết thúc phase');
    });

    // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-025: panel nêu phase kế tiếp quá hẹn; xong → nạp lại + thông báo
    it('ends the running phase from the inline panel and reports the next running phase', async () => {
      const { el, http, render, button } = await setup([running, overdue]);

      button('Kết thúc phase')!.click();
      await render();
      http.expectOne({ method: 'GET', url: '/api/admin/phases/p2' }).flush({ id: 'p2', version: 'v1' });
      await render();
      const panel = el.querySelector('li.phase app-phase-end-panel')!;
      expect(panel.querySelector('h3')?.textContent?.trim()).toBe('Kết thúc Phase 2?');
      expect([...panel.querySelectorAll('p.lead')].map((p) => p.textContent?.trim())[1]).toBe('Phase kế tiếp Phase 3 đã tới ngày hẹn 08/12.');
      expect([...panel.querySelectorAll('.m-title')].map((t) => t.textContent?.trim())).toEqual(['Bắt đầu hôm nay 10/12', 'Giữ ngày đã hẹn 08/12']);
      expect(el.querySelector('li.phase button.end')).toBeNull();

      (panel.querySelector('button.primary') as HTMLButtonElement).click();
      const req = http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' });
      expect(req.request.body).toEqual({ version: 'v1', nextStart: 'today', reason: null });
      req.flush({
        phase: { id: 'p2', status: 'Ended' },
        next: { phaseId: 'p3', phaseName: 'Phase 3', startDate: '2026-12-10', keptScheduledStart: false, overlapsPhaseName: null },
      });
      await render();
      http.expectOne(LIST).flush([{ ...running, status: 'Ended', endedOn: '2026-12-10' }, { ...overdue, status: 'Running', startDate: '2026-12-10' }]);
      await render();

      expect(el.querySelector('app-phase-end-panel')).toBeNull();
      expect(el.querySelector('.msg.ok')?.textContent?.trim()).toBe('Đã kết thúc Phase 2. Phase 3 đang chạy.');
    });

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08): server giữ ngày hẹn vì bắt đầu hôm nay sẽ trùng phase sau nữa → câu báo nêu ngày hẹn và
    // phase bị trùng
    it('tells the coach when the booked start was kept', async () => {
      const { el, http, render, button } = await setup([running, overdue]);

      button('Kết thúc phase')!.click();
      await render();
      http.expectOne({ method: 'GET', url: '/api/admin/phases/p2' }).flush({ id: 'p2', version: 'v1' });
      await render();
      (el.querySelector('app-phase-end-panel button.primary') as HTMLButtonElement).click();
      http.expectOne({ method: 'POST', url: '/api/admin/phases/p2/end' }).flush({
        phase: { id: 'p2', status: 'Ended' },
        next: { phaseId: 'p3', phaseName: 'Phase 3', startDate: '2026-12-08', keptScheduledStart: true, overlapsPhaseName: 'Phase 4' },
      });
      await render();
      http.expectOne(LIST).flush([{ ...running, status: 'Ended', endedOn: '2026-12-10' }, { ...overdue, status: 'Running' }]);
      await render();

      expect(el.querySelector('.msg.ok')?.textContent?.trim())
        .toBe('Đã kết thúc Phase 2. Phase 3 đang chạy từ ngày hẹn 08/12 vì bắt đầu hôm nay sẽ trùng ngày với Phase 4.');
    });

    it('closes the panel on Huỷ', async () => {
      const { el, http, render, button } = await setup([running]);

      button('Kết thúc phase')!.click();
      await render();
      http.expectOne({ method: 'GET', url: '/api/admin/phases/p2' }).flush({ id: 'p2', version: 'v1' });
      await render();
      button('Huỷ')!.click();
      await render();

      expect(el.querySelector('app-phase-end-panel')).toBeNull();
      expect(el.querySelector('li.phase button.end')).not.toBeNull();
    });

    // @ADR-f06a-phat-hanh-vong-doi-009: học viên đã kết thúc coaching vẫn kết thúc được phase đang chạy, nhưng không nêu phase kế tiếp
    it('still lets an ended student\'s running phase be ended, without a next phase', async () => {
      const { el, http, render, button } = await setup([running, overdue], 'Ended');

      button('Kết thúc phase')!.click();
      await render();
      http.expectOne({ method: 'GET', url: '/api/admin/phases/p2' }).flush({ id: 'p2', version: 'v1' });
      await render();

      expect(el.querySelectorAll('app-phase-end-panel p.lead').length).toBe(1);
      expect(el.querySelector('app-phase-end-panel fieldset')).toBeNull();
    });
  });
```
(Thêm `beforeEach` vào import từ `vitest` ở đầu file: `import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';`.)

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-list.component.spec.ts"`
Expected: FAIL — 6 test mới (meta chưa có "kết thúc", không có `button.end`/panel); test cũ PASS.

- [ ] **Step 8: Màn Giáo án — ngày kết thúc thực tế + panel kết thúc**

`frontend/projects/admin/src/app/plans/phase-list.component.ts`:
- import: thêm `PhaseEndPanelComponent` (`./phase-end-panel.component`); thêm `EndPhaseResult, formatDayMonth, vietnamTodayIso` vào import từ `./plan.models`; `imports: [RouterLink, StatusBadgeComponent, PhaseCloneComponent, PhaseEndPanelComponent]`.
- trong template, thay dòng
```html
                <span class="meta num">{{ range(p) }} · {{ p.weeks }} tuần</span>
```
  bằng
```html
                <span class="meta num">{{ meta(p) }}</span>
```
  và thay khối
```html
              @if (p.status === 'Draft' && !readOnly()) {
                <button type="button" class="danger" [attr.aria-label]="'Xoá phase ' + p.name" [disabled]="busy()" (click)="remove(p)">Xoá phase</button>
              }
```
  bằng
```html
              @if (p.status === 'Draft' && !readOnly()) {
                <button type="button" class="danger" [attr.aria-label]="'Xoá phase ' + p.name" [disabled]="busy()" (click)="remove(p)">Xoá phase</button>
              }
              <!-- @BR-f06a-phat-hanh-vong-doi-019 @ADR-f06a-phat-hanh-vong-doi-009: cả khi học viên đã kết thúc coaching -->
              @if (p.status === 'Running' && ending() !== p.id) {
                <button type="button" class="secondary end" [disabled]="busy()" (click)="openEnd(p)">Kết thúc phase</button>
              }
              @if (ending() === p.id) {
                <app-phase-end-panel [phase]="p" [next]="nextDue()" [today]="today()" (ended)="onEnded(p, $event)" (cancelled)="ending.set(null)" />
              }
```
- trong `styles`, thêm sau dòng `.secondary { … }`:
```css
    .secondary.end { height: 40px; } /* nút phụ trong dòng — 40px như control trong bảng */
```
- trong class, thêm sau `protected readonly sessionsPerWeek = signal(4);`:
```ts
  // @ADR-f06a-phat-hanh-vong-doi-013: id phase Đang chạy đang mở panel kết thúc; "hôm nay" giờ Việt Nam lúc mở panel
  protected readonly ending = signal<string | null>(null);
  protected readonly today = signal(vietnamTodayIso());
  // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-017 @ADR-f06a-phat-hanh-vong-doi-009: phase Đã lên lịch tới hẹn sớm nhất
  // sẽ chạy cùng lần kết thúc — học viên đã kết thúc coaching thì không có
  protected readonly nextDue = computed(() => {
    if (this.readOnly()) return null;
    const today = this.today();
    return (this.phases() ?? [])
      .filter((p) => p.status === 'Scheduled' && p.startDate <= today)
      .sort((a, b) => a.startDate.localeCompare(b.startDate) || a.id.localeCompare(b.id))[0] ?? null;
  });
```
- thay method `range(p)` (chỉ template dùng) bằng `meta(p)`:
```ts
  // @BR-f06a-phat-hanh-vong-doi-020: phase Kết thúc ghi ngày kết thúc thực tế
  protected meta(p: PhaseListItem): string {
    const base = `${formatDateRange(p.startDate, p.endDate)} · ${p.weeks} tuần`;
    return p.status === 'Ended' && p.endedOn ? `${base} · kết thúc ${formatDayMonth(p.endedOn)}` : base;
  }
```
- thêm method sau `openClone()`:
```ts
  // @ADR-f06a-phat-hanh-vong-doi-013: mở panel kết thúc ngay dưới dòng (đóng các panel khác)
  protected openEnd(p: PhaseListItem): void {
    this.creating.set(false);
    this.cloning.set(false);
    this.notice.set(null);
    this.today.set(vietnamTodayIso());
    this.ending.set(p.id);
  }

  // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-026: nạp lại để thấy phase kế tiếp đã chạy (nếu có); báo theo `next` của
  // server — khi server giữ ngày hẹn (OQ-08) thì nêu ngày hẹn và phase bị trùng (câu tech-design §3 UI)
  protected async onEnded(p: PhaseListItem, result: EndPhaseResult): Promise<void> {
    this.ending.set(null);
    await this.load();
    const n = result.next;
    const next = !n
      ? ''
      : n.keptScheduledStart
        ? ` ${n.phaseName} đang chạy từ ngày hẹn ${formatDayMonth(n.startDate)} vì bắt đầu hôm nay sẽ trùng ngày với ${n.overlapsPhaseName}.`
        : ` ${n.phaseName} đang chạy.`;
    this.notice.set({ ok: true, text: `Đã kết thúc ${p.name}.${next}` });
  }
```
- `li.phase` đã `flex-wrap: wrap` nên panel (`:host { flex: 1 1 100% }`) xuống dòng riêng, full width ở mọi độ rộng.

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/**/*.spec.ts" && npm run test:ci && npx ng build admin`
Expected: PASS toàn bộ spec admin/shared/client; build admin không lỗi.

- [ ] **Step 9: Kiểm tay — màn Soạn và màn Giáo án theo trạng thái (Manual)**

Compose local (như Task 6 Step 6). Dựng: phase A Đang chạy (phát hành phase bắt đầu hôm nay), phase B Đã lên lịch (bắt đầu sau 7 ngày), phase C Nháp. So với token đang dùng ở `phase-editor`/`phase-list` (không có prototype cho các trạng thái này — *suy ra*), ở **1280px** và **390px**:
- Màn Soạn B: câu "Phase đã lên lịch, bắt đầu …" (`.msg`), nút "Lưu thay đổi" + "Thu hồi về nháp" (44px, viền `--field`); xoá hết bài của một buổi rồi lưu → câu báo + danh sách buổi; "Thu hồi về nháp" → hộp xác nhận → badge "Nháp", nút "Xem trước và phát hành" hiện lại.
- Màn Soạn A: câu "Phase đang chạy chỉ xem được…", mọi ô tắt, không nút lưu, không "Thêm buổi".
- Màn Giáo án: dòng A có "Kết thúc phase" (40px); bấm → panel ngay dưới dòng, full width ở 390px, radio xếp dọc, ô "Lý do kết thúc (không bắt buộc)" (viền `--field`, bo 10px, 3 dòng, không gõ quá 500 ký tự), nút xuống dòng; khi B đã tới hẹn (đặt ngày B ≤ hôm nay trong DB hoặc chờ qua ngày) panel có hai lựa chọn; "Kết thúc phase" (ghi lý do) → thông báo xanh "Đã kết thúc A. B đang chạy.", dòng A ghi "· kết thúc dd/MM"; `GET …/history` của A có `reason`. Thêm phase C' Đã lên lịch chồng khoảng [hôm nay, …] của B → kết thúc với "Bắt đầu hôm nay" → câu "… đang chạy từ ngày hẹn dd/MM vì bắt đầu hôm nay sẽ trùng ngày với C'.".
- Màn "Xem trước và phát hành" của một nháp khi còn phase Đang chạy: không có lựa chọn "Phát hành ngay" (OQ-T4); nháp bắt đầu ≤ hôm nay → dòng chặn "Phase … đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay."
- Không cuộn ngang ở 390px.
Ghi kết quả (ảnh 2 độ rộng) vào mô tả PR.

- [ ] **Step 10: Commit**

```bash
git add frontend/projects/admin/src/app/plans/plan.models.ts frontend/projects/admin/src/app/plans/plan.models.spec.ts frontend/projects/admin/src/app/plans/plans.api.ts frontend/projects/admin/src/app/plans/plans.api.spec.ts frontend/projects/admin/src/app/plans/phase-editor.component.ts frontend/projects/admin/src/app/plans/phase-editor.component.html frontend/projects/admin/src/app/plans/phase-editor.component.scss frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts frontend/projects/admin/src/app/plans/phase-end-panel.component.ts frontend/projects/admin/src/app/plans/phase-end-panel.component.spec.ts frontend/projects/admin/src/app/plans/phase-list.component.ts frontend/projects/admin/src/app/plans/phase-list.component.spec.ts
git commit -m "$(cat <<'EOF'
feat(plans): F06a T7 status-aware phase editor, unschedule button and inline end-phase panel (ADR-f06a-phat-hanh-vong-doi-013)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```
