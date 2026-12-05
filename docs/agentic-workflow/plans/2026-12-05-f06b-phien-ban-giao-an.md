---
doc-id: 2026-12-05-f06b-phien-ban-giao-an
status: ready
---

# F06b — Phiên bản giáo án: Implementation Plan

> Frontmatter `status: draft | ready` là gate (exec-plan yêu cầu spec + tech-design + plan đều `ready`). User mark Ready sau khi review. PO đã chốt OQ-01…OQ-08 (spec §6) và OQ-T1…OQ-T3 (tech-design §9) ngày 05/12/2026.

> **For agentic workers:** REQUIRED SUB-SKILL: Use `exec-plan` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Coach chỉnh phase Đang chạy bằng phiên bản có ngày hiệu lực và lý do (tạo / sửa / huỷ bản chờ), phase có Bản 1 khi bắt đầu chạy, bản chờ tự áp dụng từ 00:00 giờ Việt Nam ngày hiệu lực, nội dung phase của một ngày bất kỳ tra được từ một nguồn duy nhất, nhân bản lấy nội dung bản mới nhất, mọi thao tác phiên bản có lịch sử (BR-f06b-phien-ban-giao-an-001→026, NFR-f06b-phien-ban-giao-an-001→004).

**Architecture:** Mỗi phiên bản là entity con `PhaseVersion` của aggregate `Phase`, lưu bản chụp JSON trọn nội dung `PhaseContent` (ADR-001, ADR-004); bảng nội dung của `Phase` luôn là nội dung bản đang áp dụng hôm nay (ADR-002). Nội dung phiên bản dựng bằng cách áp thân "Lưu phase" lên bản làm việc tạm `Phase.CreateWorkingCopy()` qua `PhaseContentWriter` tách từ `SavePhaseHandler` (ADR-005); tóm tắt thay đổi do hàm thuần `PhaseContentDiff` sinh (ADR-006). Áp dụng bản chờ dùng lại `PhaseActivation` của F06a (worker 15 phút + tính lại khi đọc + trước mọi lệnh ghi phiên bản, dưới khoá dòng `Programs`) (ADR-003). Một changeset Liquibase `v0.10.0` (bảng `PhaseVersions` + 2 filtered unique index). Web admin: màn Soạn có chế độ phiên bản + khối "Phiên bản giáo án" ở tab Tổng quan (ADR-007).

**Tech Stack:** .NET 10, EF Core 10, SQL Server 2022, Liquibase 4.33, System.Text.Json, Reqnroll.xUnit, Testcontainers.MsSql · Angular (zoneless, standalone, Signals), Vitest.

## Global Constraints

Chép nguyên văn từ CLAUDE.md / spec / tech-design — mọi task ngầm bao gồm mục này.

- Làm trên nhánh `main`, không worktree, không JIRA. Không push.
- Dependency rule (CLAUDE.md): "`Api → Application → Domain`; `Infrastructure → Application, Domain`. Domain **không** tham chiếu EF Core, ASP.NET hay bất kỳ package hạ tầng nào." Không thêm package mới.
- DDD (CLAUDE.md): "Invariant nằm **trong aggregate** (method có tên nghiệp vụ: `Publish()`, `Pause()`, `CreateVersion(effectiveDate, reason)`…). Không set property trực tiếp từ bên ngoài. Không dùng anemic model." · "Chỉ tham chiếu aggregate khác bằng Id."
- Phiên bản (CLAUDE.md): "chỉnh phase đang chạy thì tạo `PlanVersion` mới (ngày hiệu lực ≥ hôm nay, lý do, người sửa). Buổi đã ghi giữ chỉ tiêu của phiên bản lúc tập. Giáo án lưu **bản chụp (snapshot)** bài tập/thực phẩm, không tham chiếu sống tới thư viện." (F06b đặt tên entity là `PhaseVersion`.)
- Thời gian (CLAUDE.md): "Mọi phép tính ngày/tuần dùng `IClock` theo **giờ Việt Nam (UTC+7)**. DB lưu `DateTimeOffset`/UTC; ngày nghiệp vụ dùng `DateOnly`." · "Tuyệt đối không gọi `DateTime.Now` trong Domain/Application." (cũng không `DateTime.UtcNow`/`DateTimeOffset.Now`). Domain nhận `DateOnly today` và `DateTimeOffset now` làm tham số; handler lấy từ `IClock.Today` / `IClock.UtcNow`.
- `NFR-f06b-phien-ban-giao-an-001` (spec): "Mọi phép tính "hôm nay", ngày hiệu lực và phiên bản áp dụng dùng ngày theo giờ Việt Nam (UTC+7) của đồng hồ hệ thống; cách xác định phiên bản áp dụng cho một ngày có một nguồn duy nhất để trang Hôm nay (F11) và nhật ký (F12) dùng lại." → nguồn duy nhất = `Phase.VersionOn(DateOnly)`.
- `NFR-f06b-phien-ban-giao-an-002` (spec): "Hai thao tác cùng lúc trên phiên bản của một phase (tạo, sửa, huỷ) không tạo ra hai phiên bản chờ hay hai phiên bản cùng ngày hiệu lực; thao tác đến sau trên dữ liệu đã cũ nhận báo xung đột và không đổi gì." → lệnh phiên bản bắt buộc `version` (rowversion base64, thiếu → 400 `phase.version_required`), nạp bằng `IPhaseRepository.GetForUpdateAsync`, khoá `LockProgramAsync`; `ConcurrencyConflictException` / `UniqueConstraintException` → 409 `phase.version_conflict`. Mọi bước nạp nằm TRONG delegate `ExecuteInTransactionAsync`.
- `NFR-f06b-phien-ban-giao-an-003` (spec): "Chỉ coach sở hữu học viên tạo, sửa, huỷ và xem phiên bản; học viên và coach khác không gọi được các thao tác này (phase của học viên khác xử lý như không tồn tại)." · CLAUDE.md: "Học viên chỉ truy cập dữ liệu của mình. Kiểm tra ở tầng Application/query (lọc theo `StudentId` từ token), **không** chỉ ẩn trên UI." Endpoint mới chỉ ở `PhasesController` (AdminOnly → học viên 403); phase coach khác → 404. Không có dữ liệu mới trong `/api/client`.
- `NFR-f06b-phien-ban-giao-an-004` (spec): "Tạo, sửa, huỷ phiên bản và xem danh sách phiên bản của một phase có p95 dưới 500 ms với phase 4 tuần, 7 buổi, mỗi buổi 10 bài." · CLAUDE.md: "Target hiệu năng: API p95 < 500ms."
- Lỗi (CLAUDE.md): "Lỗi nghiệp vụ → `DomainException`/Result, map ra `ProblemDetails` (400/404/409). Không trả stack trace." · Tech-design §3: "Lỗi: 400 cho các mã kiểm nội dung/ngày/lý do; 404 `phase.not_found` / `phase.version_not_found` (gồm phase của coach khác — NFR-f06b-phien-ban-giao-an-003); 409 `phase.version_not_running`, `phase.student_ended`, `phase.version_pending_exists`, `phase.version_date_taken`, `phase.version_locked`, `phase.version_conflict` (rowversion). `PUT /phases/{id}` (lưu trực tiếp) với phase Running giữ 409 `phase.not_editable` như F06a." DomainException lọt ra → 400 (`GlobalExceptionHandler`); mã 409 Domain ném phải nằm trong `PhaseErrors.StateConflictCodes` và gọi qua `PhaseLifecycle.Attempt/Try/Check`.
- Audit (CLAUDE.md): "Audit log (người thực hiện + thời điểm) cho: phát hành, đổi trạng thái phase, sửa chỉ tiêu, gửi phản hồi, đổi trạng thái coaching." · `BR-f06b-phien-ban-giao-an-020`: "Tạo, sửa và huỷ phiên bản đều ghi một dòng lịch sử phase gồm người thực hiện, thời điểm, số bản, ngày hiệu lực và lý do; thao tác bị từ chối không ghi lịch sử." · Tech-design: `PhaseAudit` thêm `VersionCreated = "phase.version_created"`, `VersionUpdated`, `VersionCancelled`, `VersionApplied`; Details `{"number","effectiveDate","reason"}`. Áp dụng do worker/đọc = Hệ thống (`IAuditLog.RecordSystem`).
- Lý do phiên bản bắt buộc, tối đa 500 ký tự (tech-design Meta: "PO chốt thêm khi thiết kế (05/12): UI phiên bản đặt trên màn Soạn; lý do tối đa 500 ký tự.").
- Quy ước code (CLAUDE.md): "Use case theo CQRS nhẹ: `Commands/` và `Queries/`, mỗi use case gồm 1 handler + 1 validator." (validator = kiểm thân đầu handler như F05/F06a) · "EF Core: mỗi entity 1 `IEntityTypeConfiguration`… Không dùng lazy loading."
- Schema (CLAUDE.md): "thêm changeset vào database/changelog/<version>/ (xml + scripts/*.sql + rollback/*.sql), KHÔNG dùng dotnet ef migrations". Changeset `database/changelog/v0.10.0/` theo khuôn `v0.9.0` (+ changeset tag `v0.10.0`, include vào `db.changelog-master.xml`). EF configuration chỉ map cột, không khai index.
- Test (CLAUDE.md): "Domain test cho mọi invariant/business rule; integration test cho phân quyền (học viên A không đọc được dữ liệu học viên B, học viên không gọi được `/api/admin`)." · "Code và test nên tham chiếu đúng mã BR (ví dụ tên test `BR33_PhaseStart_MustBeAfterPreviousEnd`)." Tên test bắt đầu bằng mã (`BR017_…`, `ADR005_…`, `NFR002_…`).
- Annotation truy vết: comment `// @` + id BR/ADR đầy đủ của F06b (vd. `// @BR-f06b-phien-ban-giao-an-012`, `// @ADR-f06b-phien-ban-giao-an-003`), id NFR không có `@` (vd. `NFR-f06b-phien-ban-giao-an-002`), tại code thực thi rule/quyết định và trên test (TS dùng `// @…`). Mỗi id do đúng một task "Owns"; task khác vẫn ghi comment id đó khi chạm.
- Living doc `features/giao-an/phat-hanh/phien-ban-giao-an.feature`: KHÔNG đổi câu chữ; chỉ thêm/xoá dòng tag `    @ignore @chua-lam-f06b` (lịch ở mục "Ghép plan"). Reqnroll `missingOrPendingStepsOutcome: Error`; binding neo `^…$`, không nhóm bắt tuỳ chọn, mỗi câu step đúng một binding.
- FE (CLAUDE.md): "`docs/duobexiuuu-coaching-design.html` là **nguồn chuẩn duy nhất** về giao diện. Kích thước, màu sắc, font, cỡ chữ, khoảng cách, bo góc, chiều cao control, layout và câu chữ phải **giống prototype**. Không tự "cải tiến", không dùng giá trị mặc định của thư viện UI" · "Không hard-code mã màu trong component. Luôn dùng `var(--…)`." · "**Breakpoint duy nhất: 880px** (`wide = innerWidth >= 880`)." · "Thang cỡ chữ đang dùng: 11 · 11.5 · 12 · 13 · 13.5 · **14 (mặc định)** · 15 · 16 · 20 · 22 · 24 · 26 · 34 · 48px. Không thêm cỡ ngoài thang này nếu prototype không có." · "Tiếng Việt là ngôn ngữ UI duy nhất ở MVP. Định dạng ngày `dd/MM`, tuần `dd/MM–dd/MM`, số thập phân dùng dấu phẩy (0,3 kg)." · "So sánh trực quan với prototype ở 2 độ rộng **390px** và **≥ 1280px** trước khi coi là xong." · "Accessibility giữ như prototype: `aria-current="page"` cho nav active, `aria-label` cho nav, `aria-hidden` cho icon trang trí." Phần không có trong prototype ghi *(suy ra)*, dựng từ token/pattern của `phase-editor`. Câu chữ UI nguyên văn tech-design §3 "Thiết kế giao diện (UI)".
- Lệnh verify (máy ít RAM — chạy test từng project một, dừng docker compose trước khi chạy suite backend):
  - `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~X"`
  - `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
  - FE: `cd frontend && npx ng test admin --watch=false --include="**/plans/<spec>.spec.ts"`; tổng `npm run test:ci && npx ng build admin`.
- Commit message dạng `feat(plans): F06b T<N> …` (Task 1: `refactor(plans): …`), kết thúc bằng đúng hai dòng:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
  ```

---

## File Structure

```
database/changelog/
  v0.10.0/changelog.xml, 0001-phase-versions.xml                    C  Task 2
  v0.10.0/scripts/0001-phase-versions.sql                            C  Task 2 (PhaseVersions + UX_…_Number, UX_…_EffectiveDate, UX_…_Pending, IX_…_Status_EffectiveDate)
  v0.10.0/rollback/0001-phase-versions.rollback.sql                  C  Task 2
  db.changelog-master.xml                                            M  Task 2
backend/src/Coaching.Domain/Plans/
  PhaseContent.cs                                                    C  Task 2 (PhaseContent + SessionContent, SessionExerciseContent, MealContent, MealItemContent,
                                                                              OriginalMealContent, OriginalMealItemContent, SupplementContent)
  PhaseVersion.cs                                                    C  Task 2 (PhaseVersion + PhaseVersionStatus); Task 4 thêm Revise/Cancel/MarkNotApplied
  PhaseContentDiff.cs                                                C  Task 2
  Phase.cs                                                           M  Task 2 (Versions, CaptureContent, ApplyContent, CreateWorkingCopy, StartVersioning, VersionOn,
                                                                              LatestContent, CurrentVersion, PendingVersion; Publish/Activate thêm now/actor),
                                                                         Task 3 (CreateVersion), Task 4 (UpdatePendingVersion, CancelPendingVersion, ApplyDueVersion,
                                                                              HasDueVersion, End đổi)
  PhaseSession.cs, SessionExercise.cs, Meal.cs, MealItem.cs,
  OriginalMeal.cs, OriginalMealItem.cs, PhaseSupplement.cs           M  Task 2 (WithId / Restore — dựng lại từ bản chụp)
  PhaseTransition.cs                                                 M  Task 3 (PhaseStateCodes.Version*), Task 4 (VersionLocked, VersionNotFound)
  IPhaseRepository.cs                                                M  Task 2 (LoadContentAsync), Task 4 (ListProgramsWithDueVersionsAsync, HasDueVersionsAsync)
backend/src/Coaching.Application/
  Plans/PhaseContentWriter.cs                                        C  Task 1
  Plans/Commands/SavePhase.cs                                        M  Task 1 (gọi writer), Task 2 (ActivateDueAsync)
  Plans/PhaseVersionDtos.cs                                          C  Task 2 (PhaseVersionDto, PhaseVersionStatuses, PhaseVersionDetailDto, PhaseContentOnDto,
                                                                              PhaseVersionViews, PhaseVersionActors)
  Plans/Queries/ListPhaseVersions.cs, GetPhaseVersion.cs,
  Plans/Queries/GetPhaseContentOn.cs                                 C  Task 2
  Plans/Queries/GetPhase.cs                                          M  Task 2 (CatchUpAsync)
  Plans/Queries/ListPhases.cs                                        M  Task 4 (bản chờ tới hạn → RunAsync)
  Plans/PhaseActivation.cs                                           M  Task 2 (ActivateDueAsync, CatchUpAsync, now), Task 4 (ApplyDueVersion, RunAsync áp bản tới hạn)
  Plans/Commands/PublishPhase.cs                                     M  Task 2 (ActivateDueAsync, now/actor cho Publish)
  Plans/Commands/EndPhase.cs                                         M  Task 2 (LoadContentAsync + now/actor cho Activate), Task 4 (áp bản tới hạn trước End)
  Plans/PhaseVersionGate.cs                                          C  Task 3; Task 4 thêm áp bản tới hạn
  Plans/Commands/CreatePhaseVersion.cs                               C  Task 3 (PhaseVersionCommand + handler)
  Plans/Commands/UpdatePhaseVersion.cs, CancelPhaseVersion.cs        C  Task 4
  Plans/PhaseErrors.cs                                               M  Task 2 (VersionNotFound, DateRequired), Task 3 (Version*, StateConflictCodes +3), Task 4 (+VersionLocked)
  Plans/PhaseLifecycle.cs                                            M  Task 3 (Attempt<T>)
  Plans/PhaseAudit.cs                                                M  Task 3 (VersionCreated, VersionApplied, VersionDetails, RecordVersion),
                                                                         Task 4 (VersionUpdated, VersionCancelled, RecordVersionSystem, ParseDetails number/effectiveDate)
  Plans/PhaseDtos.cs                                                 M  Task 4 (PhaseHistoryItemDto + VersionNumber/EffectiveDate), Task 5 (PhaseDetailDto + CurrentVersion/PendingVersion)
  Plans/Commands/ClonePhase.cs                                       M  Task 5 (LatestContent)
  DependencyInjection.cs                                             M  Task 1, 2, 3, 4
backend/src/Coaching.Infrastructure/
  Persistence/Configurations/PhaseVersionConfiguration.cs            C  Task 2
  Persistence/Configurations/PhaseConfiguration.cs                   M  Task 2
  Persistence/Repositories/PhaseRepository.cs                        M  Task 2 (Include Versions, Forget, LoadContentAsync), Task 4 (2 truy vấn bản tới hạn)
  Plans/PhaseActivationWorker.cs                                     M  Task 4
  Audit/PhaseHistoryReader.cs                                        M  Task 4
backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs       M  Task 2 (3 GET), Task 3 (POST versions), Task 4 (PUT, POST cancel)
backend/tests/
  Coaching.Domain.Tests/Plans/PhaseContentTests.cs, PhaseFirstVersionTests.cs, PhaseContentDiffTests.cs   C  Task 2
  Coaching.Domain.Tests/Plans/PhaseCreateVersionTests.cs             C  Task 3
  Coaching.Domain.Tests/Plans/PhaseVersionEditTests.cs               C  Task 4
  Coaching.Domain.Tests/Plans/PhaseLatestContentTests.cs             C  Task 5
  Coaching.Application.Tests/Plans/PlanFakes.cs                      M  Task 1 (FakeCategoryRepository, FakeFoodRepository), Task 2 (LoadContentAsync), Task 4 (2 truy vấn)
  Coaching.Application.Tests/Plans/PhaseActivationTests.cs           M  Task 2 (LifecyclePhaseRepository.LoadContentAsync + Loaded), Task 4 (2 truy vấn + test áp bản)
  Coaching.Application.Tests/Plans/PhaseContentWriterTests.cs        C  Task 1
  Coaching.Application.Tests/Plans/PhaseFirstVersionHandlerTests.cs  C  Task 2
  Coaching.Application.Tests/Plans/VersionHandlers.cs                C  Task 3 (factory dựng handler phiên bản); Task 4 sửa
  Coaching.Application.Tests/Plans/CreatePhaseVersionHandlerTests.cs C  Task 3
  Coaching.Application.Tests/Plans/PhaseLifecycleMappingTests.cs     M  Task 3, Task 4 (StateConflictCodes)
  Coaching.Application.Tests/Plans/EditPhaseVersionHandlerTests.cs   C  Task 4
  Coaching.Application.Tests/Plans/ClonePhaseHandlerTests.cs         M  Task 5
  Coaching.Api.IntegrationTests/Plans/PhaseVersionRequests.cs        C  Task 2; Task 3, 4 thêm
  Coaching.Api.IntegrationTests/Plans/PhaseVersionSchemaTests.cs     C  Task 2
  Coaching.Api.IntegrationTests/Plans/PhaseVersionReadApiTests.cs    C  Task 2
  Coaching.Api.IntegrationTests/Plans/PhaseVersionCreateApiTests.cs  C  Task 3
  Coaching.Api.IntegrationTests/Plans/PhaseVersionEditApiTests.cs    C  Task 4
  Coaching.Api.IntegrationTests/Plans/PhaseVersionReadModelTests.cs  C  Task 5
  Coaching.Acceptance/Support/AcceptanceContext.cs, StudentApi.cs    M  Task 2 (tua lùi đồng hồ = dựng lại host)
  Coaching.Acceptance/Support/PhaseVersionApi.cs                     C  Task 2; Task 3, 4, 5 thêm
  Coaching.Acceptance/Steps/PhaseVersionSteps.cs                     C  Task 2
  Coaching.Acceptance/Steps/PhaseVersionCreateSteps.cs               C  Task 3
  Coaching.Acceptance/Steps/PhaseVersionEditSteps.cs                 C  Task 4
  Coaching.Acceptance/Steps/PhaseVersionReadSteps.cs                 C  Task 5
features/giao-an/phat-hanh/phien-ban-giao-an.feature                 M  Task 1 (thêm tag), Task 2–5 (bỏ tag)
frontend/projects/admin/src/app/plans/
  plan.models.ts (+spec), plans.api.ts (+spec)                       M  Task 6 (phiên bản: meta, body, detail, notice), Task 7 (nhãn trạng thái, câu dòng, listVersions)
  phase-editor.component.{ts,html,scss,spec.ts}                      M  Task 6 (chế độ phiên bản), Task 7 (gắn khối danh sách)
  phase-versions.component.{ts,spec.ts}                              C  Task 7
```

## Task map

| Task | Nội dung | Owns |
|---|---|---|
| 1 | Prefactor: tách `PhaseContentWriter` khỏi `SavePhaseHandler` (không đổi hành vi); gắn tag `@ignore @chua-lam-f06b` cho 46 scenario của living doc | ADR-005 |
| 2 | Domain + DB: `PhaseContent`, `PhaseVersion`, `PhaseContentDiff`, `Phase.CaptureContent/ApplyContent/CreateWorkingCopy/VersionOn/LatestContent`, Bản 1 khi chuyển sang Đang chạy (phát hành, tự chạy, kết thúc + phase kế tiếp), Liquibase v0.10.0, EF map JSON, `LoadContentAsync`; đọc: `GET …/versions`, `GET …/versions/{versionId}`, `GET …/content?date=` | BR-017, 018, 021, 022 · ADR-001, 002, 004, 006 |
| 3 | Tạo phiên bản: `Phase.CreateVersion` + `PhaseVersionGate` + `POST …/versions` + audit `phase.version_created` (+ `phase.version_applied` khi hiệu lực hôm nay) | BR-001…012, 019, 026 · NFR-003 |
| 4 | Sửa / huỷ bản chờ + áp dụng bản tới hạn (cổng lệnh, worker, đọc danh sách/chi tiết, trước kết thúc) + kết thúc đánh dấu chưa áp dụng + audit sửa/huỷ/áp dụng + lịch sử có số bản, ngày hiệu lực | BR-013, 014, 015, 016, 020 · ADR-003 · NFR-002 |
| 5 | Đọc: `PhaseDetailDto.currentVersion/pendingVersion`, nội dung phase theo ngày (BR-023/024), nhân bản dùng `LatestContent()`, kiểm NFR-001 (một nguồn) và NFR-004 (p95) | BR-023, 024, 025 · NFR-001, 004 |
| 6 | [UI] Màn Soạn — phase Đang chạy: chế độ xem / soạn phiên bản, khung "Lưu phiên bản", sửa / huỷ bản chờ | ADR-007 |
| 7 | [UI] Khối "Phiên bản giáo án" (`phase-versions.component`, tab Tổng quan, prototype `AdPhatHanh`) | — |

Thứ tự bắt buộc 1 → 2 → 3 → 4 → 5 → 6 → 7.

---

## Ghép plan (đọc trước khi chạy)

1. **Lệch so với cấu trúc PO đưa:** đọc `GET …/versions`, `GET …/versions/{versionId}`, `GET …/content?date=` chuyển lên Task 2 (Task 5 giữ meta trên `PhaseDetailDto`, BR-023/024/025, kiểm NFR-001/004). Lý do: scenario của BR-021/022 (Task 2 sở hữu) phải đọc được Bản 1 và nội dung Bản 1, và scenario của Task 3/4 cần đọc phiên bản để kiểm; ownership BR/ADR không đổi.
2. **Chữ ký dùng chung (task định nghĩa ghi trong ngoặc — task sau KHÔNG định nghĩa lại):**
   - Domain (Task 2): `PhaseContent` (+ 7 record con), `bool PhaseContent.SameAs(PhaseContent)` (bỏ qua Id); `enum PhaseVersionStatus { Pending, Applied, Cancelled, NotApplied }`; `PhaseVersion` (`Id, PhaseId, Number, EffectiveDate, Reason, Changes, Content, Status, CreatedByUserId, CreatedAt, UpdatedAt`, `const ReasonMaxLength = 500`, `const InitialReason = "Phát hành ban đầu"`, `internal static Create(...)`, `internal MarkApplied()`, `internal static StartOfDay(DateOnly)`); `PhaseContentDiff.Describe(PhaseContent, PhaseContent) : IReadOnlyList<string>`; `Phase.Versions`, `Phase.CaptureContent()`, `internal Phase.ApplyContent(PhaseContent)`, `Phase.CreateWorkingCopy(PhaseContent? content = null)`, `Phase.VersionOn(DateOnly)`, `Phase.LatestContent()`, `Phase.CurrentVersion`, `Phase.PendingVersion`, `Phase.Publish(DateOnly today, bool programHasRunning, bool startToday, DateTimeOffset? now = null, Guid? actorUserId = null)`, `Phase.Activate(DateOnly today, DateOnly newStart, DateTimeOffset? now = null, Guid? actorUserId = null)`; `IPhaseRepository.LoadContentAsync(Phase, CancellationToken)`.
   - Domain (Task 3): `Phase.CreateVersion(PhaseContent content, DateOnly effectiveDate, string? reason, DateOnly today, Guid actorUserId, DateTimeOffset now) : PhaseVersion`; private `Apply(PhaseVersion)`, `VersionReason`, `CheckEffectiveDate`, `CheckDateFree`, `PreviousOf`, `ChangesFrom` (Task 4 dùng lại).
   - Domain (Task 4): `Phase.UpdatePendingVersion(Guid, PhaseContent, DateOnly, string?, DateOnly, DateTimeOffset) : PhaseVersion`, `Phase.CancelPendingVersion(Guid, DateOnly, DateTimeOffset) : PhaseVersion`, `Phase.ApplyDueVersion(DateOnly) : PhaseVersion?`, `Phase.HasDueVersion(DateOnly) : bool`; `PhaseVersion.Revise/Cancel/MarkNotApplied`.
   - Application (Task 2): `PhaseActivation.ActivateDueAsync(IReadOnlyList<Phase>, DateOnly, CoachingStatus, CancellationToken)`, `PhaseActivation.CatchUpAsync(Phase, Func<CancellationToken, Task<Phase?>>, CancellationToken)`; `PhaseVersionViews.FromContent(Phase, PhaseContent) : PhaseDetailDto`; `PhaseVersionActors.ResolveAsync(Phase, Coach, ICoachRepository, CancellationToken) : Task<Func<Guid?, string>>`.
   - Application (Task 3): `PhaseVersionCommand(string? Version, DateOnly? EffectiveDate, string? Reason, SavePhaseCommand? Content)`; `PhaseVersionGate.OpenAsync(Guid id, Guid coachId, byte[] version, CancellationToken) : Task<Result<Phase>>`, `PhaseVersionGate.ChangesDates(Phase, SavePhaseCommand) : bool`; `PhaseLifecycle.Attempt<T>(Func<T>) : Result<T>`; `PhaseAudit.RecordVersion(IAuditLog, string, Phase, PhaseVersion)`.
   - Application (Task 4): `PhaseActivation.ApplyDueVersion(Phase, DateOnly) : PhaseVersion?`; `PhaseAudit.RecordVersionSystem(...)`; `CancelPhaseVersionCommand(string? Version)`.
3. **Constructor cuối cùng** (test/factory dựng tay đúng thứ tự):
   - `SavePhaseHandler(CurrentCoach, IStudentRepository, IPhaseRepository, PhaseContentWriter, IUnitOfWork, IClock, IAuditLog, PhaseActivation)` (Task 1).
   - `PhaseContentWriter(IExerciseRepository, IExerciseCategoryRepository, IFoodRepository)` (Task 1).
   - `GetPhaseHandler(CurrentCoach, IPhaseRepository, PhaseActivation)` (Task 2 bỏ `IClock` — CS9113 vì TreatWarningsAsErrors).
   - `ListPhaseVersionsHandler` / `GetPhaseVersionHandler(CurrentCoach, ICoachRepository, IPhaseRepository, PhaseActivation, IClock)`; `GetPhaseContentOnHandler(CurrentCoach, IPhaseRepository, PhaseActivation)` (Task 2).
   - `PhaseVersionGate(IStudentRepository, IPhaseRepository)` (Task 3) → `PhaseVersionGate(IStudentRepository, IPhaseRepository, PhaseActivation, IClock, IUnitOfWork)` (Task 4 — sửa `VersionHandlers.Gate` trong Application.Tests).
   - `CreatePhaseVersionHandler` / `UpdatePhaseVersionHandler(CurrentCoach, PhaseVersionGate, PhaseContentWriter, IAuditLog, IClock, IUnitOfWork)`; `CancelPhaseVersionHandler(CurrentCoach, PhaseVersionGate, IAuditLog, IClock, IUnitOfWork)`.
   - `PhaseActivation`, `PublishPhaseHandler`, `EndPhaseHandler`, `ListPhasesHandler` giữ constructor F06a.
4. **Lịch tag living doc.** Task 1 thêm dòng `    @ignore @chua-lam-f06b` ngay trên cả 46 dòng `    Scenario:` / `    Scenario Outline:`. Task sau xoá dòng tag ngay trên scenario đã chạy được. Số dòng còn lại (`grep -c "@chua-lam-f06b" features/giao-an/phat-hanh/phien-ban-giao-an.feature`): sau Task 1 **46** → Task 2 **41** → Task 3 **17** → Task 4 **5** → Task 5 **0**. Ba scenario do task SAU task sở hữu rule bỏ tag (vì cần lệnh của task sau): BR-017 "Mỗi ngày áp dụng đúng một phiên bản" và BR-018 "Ngày đã qua giữ nội dung của phiên bản lúc đó" — Task 3 (cần tạo phiên bản); BR-018 "Sửa phiên bản chờ không làm đổi Bản 1" và BR-026 "Sửa phiên bản chờ về y hệt phiên bản trước bị từ chối" — Task 4 (cần sửa bản chờ).
5. **Đồng hồ acceptance tua lùi được (Task 2):** Background đặt hôm nay 23/11; BR-021 cần 08/11 và Given "phase … có Bản 2 hiệu lực 24/11" khi hôm nay 26/11 cần tạo bản ở quá khứ. `StudentApi.MoveClockToAsync` lùi = `AcceptanceContext.RestartClockAt(instant)` (FakeTimeProvider mới + dựng lại host trên cùng database) rồi đăng nhập lại coach; tiến = như cũ.
6. **Bản 1 của phase dựng sẵn:** Given "… đang chạy từ …, bài … N set" phát hành thật qua API (Bản 1 hiệu lực ngày bắt đầu, người tạo = coach); học viên đã kết thúc coaching thì tạm đổi Đang coaching để dựng rồi đổi lại. Phase Đang chạy dựng bằng `PhaseStateSeeder` (F06a) không có phiên bản — lần tạo phiên bản đầu sinh Bản 1 từ nội dung hiện tại (OQ-T3).
7. **Step binding — chủ sở hữu:** Task 2 `PhaseVersionSteps`, Task 3 `PhaseVersionCreateSteps`, Task 4 `PhaseVersionEditSteps`, Task 5 `PhaseVersionReadSteps` (bảng ở từng task). Dùng lại binding F06a/F05: `coach "…" đã đăng nhập`, `hôm nay là "…" theo giờ Việt Nam`, `thời điểm hiện tại là "…" theo giờ Việt Nam` (Given + When), `học viên "…" có phase "…" ở dạng nháp`, `… đã lên lịch bắt đầu "…"` (+ `, N tuần`, + `và không có phase nào đang chạy`), `… đã kết thúc ngày "…"`, `học viên "…" đang tạm dừng coaching` / `đã kết thúc coaching`, `học viên "…" có phase nháp "…" bắt đầu "…", N tuần, đủ buổi và bài`, `học viên đó không có phase nào đang chạy`, `coach phát hành phase "…"`, `coach kết thúc phase "…"` (+ `và giữ ngày đã hẹn cho phase kế tiếp`), `coach có học viên "…"`, `học viên "…" đã đăng nhập`, `thao tác bị từ chối vì không có quyền`.
8. **Fail tạm chấp nhận:** không có — scenario chưa làm được bị `@ignore`. Sau mỗi task backend, suite acceptance (filter `Category!=web&Category!=manual`) phải xanh.

---

### Task 1: Prefactor — tách `PhaseContentWriter` khỏi `SavePhaseHandler` (không đổi hành vi) + gắn tag chờ cho living doc

**Files:**
- Create: `backend/src/Coaching.Application/Plans/PhaseContentWriter.cs`
- Modify: `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs:1-225` (bỏ khối áp nội dung dòng 127–182, constructor), `backend/src/Coaching.Application/DependencyInjection.cs:69`
- Modify: `features/giao-an/phat-hanh/phien-ban-giao-an.feature` (46 dòng tag)
- Test (C): `backend/tests/Coaching.Application.Tests/Plans/PhaseContentWriterTests.cs`
- Test (M): `backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` (thêm `FakeCategoryRepository`, `FakeFoodRepository`)

**Interfaces:**
- Consumes (có sẵn): `SavePhaseCommand` (+ `internal ToInfo()`), `TargetsCommand.ToTargets()`, `MenuMapping.ToDrafts`, `PlanExerciseLibrary.LoadAsync/ExerciseIdsOf/SnapshotFor/DefaultDoseFor`, `PlanFoodLibrary.LoadAsync/FoodIdsOf/SnapshotFor`, `PhaseErrors.MenuInvalid/SessionsInvalid`, `Phase.UpdateInfo/ReplaceSessions/ReplaceMenu/PinOriginalMenu/ReplaceSupplements/SetTargets/SetCheckInMetrics`, `CheckInMetrics.Parse`, `Result.Success()/Failure(Error)`.
- Produces:
  ```csharp
  // Application/Plans/PhaseContentWriter.cs
  public sealed class PhaseContentWriter(IExerciseRepository exercises, IExerciseCategoryRepository categories, IFoodRepository foods)
  {
      // Kiểm thân → UpdateInfo → buổi + bài (chụp thư viện) → thực đơn (chụp thực phẩm) → chốt gốc → bổ sung → chỉ tiêu → check-in.
      // Thân hỏng → Result lỗi (PhaseErrors.MenuInvalid / SessionsInvalid); lỗi nội dung → DomainException. Không lưu, không khoá,
      // không kiểm trạng thái phase / học viên.
      public Task<Result> ApplyAsync(Phase target, SavePhaseCommand command, Guid coachId, CancellationToken ct = default);
  }
  // SavePhaseHandler constructor mới:
  // (CurrentCoach, IStudentRepository, IPhaseRepository, PhaseContentWriter, IUnitOfWork, IClock, IAuditLog, PhaseActivation)

  // Application.Tests/Plans/PlanFakes.cs
  internal sealed class FakeCategoryRepository : IExerciseCategoryRepository { public List<ExerciseCategory> Categories { get; } }  // chỉ ListAsync
  internal sealed class FakeFoodRepository : IFoodRepository { public List<Food> Foods { get; } }                                  // chỉ ListByIdsAsync
  ```

**Owns:** `@ADR-f06b-phien-ban-giao-an-005`

- [x] **Step 1: Thêm fake thư viện danh mục / thực phẩm vào `PlanFakes.cs`**

Thêm `using Coaching.Domain.Foods;` (nếu chưa có) ở đầu `backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` và chèn hai lớp sau ngay sau lớp `FakeExerciseRepository`:

```csharp
/// <summary>@ADR-f06b-phien-ban-giao-an-005: danh mục bài giả cho PhaseContentWriter — chỉ ListAsync (mọi mục, không lọc).</summary>
internal sealed class FakeCategoryRepository : IExerciseCategoryRepository
{
    public List<ExerciseCategory> Categories { get; } = [];

    public Task<IReadOnlyList<ExerciseCategory>> ListAsync(Guid coachId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ExerciseCategory>>(Categories.ToList());

    public Task<ExerciseCategory?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<bool> ExistsAsync(Guid coachId, CategoryKind kind, string nameKey, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public void Add(ExerciseCategory c) => throw new NotImplementedException();
}

/// <summary>@ADR-f06b-phien-ban-giao-an-005: thư viện thực phẩm giả cho PhaseContentWriter — chỉ ListByIdsAsync (theo Id).</summary>
internal sealed class FakeFoodRepository : IFoodRepository
{
    public List<Food> Foods { get; } = [];

    public Task<IReadOnlyList<Food>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Food>>(Foods.Where(f => ids.Contains(f.Id)).ToList());

    public Task<Food?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<Food?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<Food?> FindByKeyAsync(Guid coachId, string nameKey, CancellationToken ct = default) => throw new NotImplementedException();

    public Task<IReadOnlyList<Food>> ListAsync(Guid coachId, FoodFilter filter, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public void Add(Food f) => throw new NotImplementedException();

    public void Remove(Food f) => throw new NotImplementedException();
}
```

- [x] **Step 2: Viết test cho `PhaseContentWriter` (đỏ vì lớp chưa có)**

`backend/tests/Coaching.Application.Tests/Plans/PhaseContentWriterTests.cs`:

```csharp
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PhaseContentWriterTests
{
    private readonly Guid _coachId = Guid.NewGuid();
    private readonly FakeExerciseRepository _exercises = new();
    private readonly FakeCategoryRepository _categories = new();
    private readonly FakeFoodRepository _foods = new();

    private PhaseContentWriter Writer() => new(_exercises, _categories, _foods);

    private (Exercise Exercise, Food Food) Library()
    {
        var muscle = ExerciseCategory.Create(_coachId, CategoryKind.MuscleGroup, "Vai", 1);
        var equipment = ExerciseCategory.Create(_coachId, CategoryKind.Equipment, "Machine", 1);
        _categories.Categories.AddRange([muscle, equipment]);
        var exercise = Exercise.Create(_coachId, "Machine shoulder press", muscle.Id, equipment.Id);
        _exercises.Exercises.Add(exercise);
        var food = Food.Create(_coachId, "Ức gà", FoodGroup.Protein, FoodUnit.Gram);
        _foods.Foods.Add(food);
        return (exercise, food);
    }

    private static SavePhaseCommand Command(Phase p) =>
        new(p.Name, p.StartDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote, null, "AQ==");

    // @ADR-f06b-phien-ban-giao-an-005: writer áp đủ mọi phần của thân "Lưu phase" (thông tin, buổi + bài chụp thư viện, thực đơn chụp thực
    // phẩm, bổ sung, chỉ tiêu, check-in) lên phase được truyền vào — cùng kết quả như Lưu nháp F05
    [Fact]
    public async Task ADR005_Writer_applies_every_part_of_the_save_body()
    {
        var (exercise, food) = Library();
        var phase = Phase.CreateDraft(Guid.NewGuid(), _coachId, Guid.NewGuid(),
            new PhaseInfo("Phase 2", new DateOnly(2026, 11, 10), 4, 4, null, null));
        var command = Command(phase) with
        {
            Name = "Phase 2 — giảm tải",
            Sessions = [new SessionDraft(null, "Push", "PUSH", null, null, null, 0,
                [new SessionExerciseDraft(null, exercise.Id, 4, null, null, null, null, null)])],
            Meals = [new MealCommand(null, null, "Bữa trưa", "12:00", "13:00", [new MealItemCommand(null, null, food.Id, 150m)])],
            Supplements = [new SupplementCommand("Whey", "1 scoop", "PostWorkout", null)],
            Targets = new TargetsCommand(new TargetCommand("Exact", 10000m, null), null, null, null, null),
            CheckInMetrics = ["Weight", "Waist"],
        };

        var result = await Writer().ApplyAsync(phase, command, _coachId);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal("Phase 2 — giảm tải", phase.Name);
        var row = Assert.Single(Assert.Single(phase.Sessions).Exercises);
        Assert.Equal(("Machine shoulder press", "Vai", 4), (row.Snapshot.Name, row.Snapshot.MuscleGroup, row.Dose.Sets));
        var item = Assert.Single(Assert.Single(phase.Meals).Items);
        Assert.Equal(("Ức gà", 150m), (item.Snapshot.Name, item.Quantity.Value));
        Assert.Equal("Whey", Assert.Single(phase.Supplements).Name);
        Assert.Equal(new ActivityTarget(TargetKind.Exact, 10000m, null), phase.Targets.Steps);
        Assert.Equal(CheckInMetric.Weight | CheckInMetric.Waist, phase.CheckInMetrics);
    }

    // @ADR-f06b-phien-ban-giao-an-005: thân hỏng (bữa null) → 400 phase.menu_invalid TRƯỚC khi đổi gì (thông tin giữ nguyên)
    [Fact]
    public async Task ADR005_Broken_menu_body_is_rejected_before_anything_changes()
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), _coachId, Guid.NewGuid(),
            new PhaseInfo("Phase 2", new DateOnly(2026, 11, 10), 4, 4, null, null));

        var result = await Writer().ApplyAsync(phase, Command(phase) with { Name = "Đổi tên", Meals = [null] }, _coachId);

        Assert.Equal(PhaseErrors.MenuInvalid, result.Error);
        Assert.Equal("Phase 2", phase.Name);
    }

    // @ADR-f06b-phien-ban-giao-an-005: buổi null → 400 phase.sessions_invalid
    [Fact]
    public async Task ADR005_Null_session_is_rejected()
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), _coachId, Guid.NewGuid(),
            new PhaseInfo("Phase 2", new DateOnly(2026, 11, 10), 4, 4, null, null));

        var result = await Writer().ApplyAsync(phase, Command(phase) with { Sessions = [null!] }, _coachId);

        Assert.Equal(PhaseErrors.SessionsInvalid, result.Error);
    }
}
```

- [x] **Step 3: Chạy test để thấy đỏ**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PhaseContentWriterTests"`
Expected: FAIL biên dịch — `The type or namespace name 'PhaseContentWriter' could not be found`.

- [x] **Step 4: Tạo `PhaseContentWriter` (chuyển nguyên khối dòng 127–182 của `SavePhase.cs`)**

`backend/src/Coaching.Application/Plans/PhaseContentWriter.cs`:

```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-005: áp thân "Lưu phase" (<see cref="SavePhaseCommand"/>) lên một phase — kiểm thân, thông tin, buổi + bài
/// (chụp bản thư viện), thực đơn (chụp bản thực phẩm), chốt gốc, thực phẩm bổ sung, chỉ tiêu, chỉ số check-in. Không lưu, không khoá,
/// không kiểm trạng thái phase / học viên. Lưu phase (F05/F06a) áp lên phase thật; phiên bản (F06b) áp lên bản làm việc tạm
/// (Phase.CreateWorkingCopy) để mọi quy tắc nội dung F05 tự áp cho phiên bản. Thân hỏng → Result lỗi (400); lỗi nội dung → DomainException (400).
/// </summary>
public sealed class PhaseContentWriter(IExerciseRepository exercises, IExerciseCategoryRepository categories, IFoodRepository foods)
{
    public async Task<Result> ApplyAsync(Phase target, SavePhaseCommand command, Guid coachId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(command);

        // @ADR-f05b-thuc-don-chi-tieu-002: Meals null → giữ nguyên thực đơn; thân hỏng → 400 trước khi đổi gì
        IReadOnlyList<MealDraft>? menu = null;
        if (command.Meals is not null && (menu = MenuMapping.ToDrafts(command.Meals)) is null)
            return Result.Failure(PhaseErrors.MenuInvalid);

        // phần tử null trong supplements (thân JSON lỗi) → 400 thay vì NullReferenceException
        if (command.Supplements?.Any(s => s is null) ?? false)
            return Result.Failure(PhaseErrors.MenuInvalid);

        // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-003…007 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011:
        // thay toàn bộ thông tin → 400 phase.* (phase giữ nguyên)
        target.UpdateInfo(command.ToInfo());

        // @BR-f05a-phase-buoi-tap-013 @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 @BR-f05a-phase-buoi-tap-016 @BR-f05a-phase-buoi-tap-017 @BR-f05a-phase-buoi-tap-018 @BR-f05a-phase-buoi-tap-019 @ADR-f05a-phase-buoi-tap-002:
        // Sessions null → giữ nguyên buổi; có → thay trọn danh sách buổi (DomainException → 400 trước khi lưu)
        if (command.Sessions is not null)
        {
            // phần tử null (thân JSON lỗi) → 400 thay vì NullReferenceException
            if (command.Sessions.Any(s => s is null || (s.Exercises?.Any(e => e is null) ?? false)))
                return Result.Failure(PhaseErrors.SessionsInvalid);

            // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005:
            // server chụp bản + áp liều mặc định, không tin client; một truy vấn bài + một truy vấn danh mục (NFR-f05a-phase-buoi-tap-001)
            var library = await PlanExerciseLibrary.LoadAsync(exercises, categories, coachId,
                PlanExerciseLibrary.ExerciseIdsOf(command.Sessions), ct);
            target.ReplaceSessions(command.Sessions, library.SnapshotFor, library.DefaultDoseFor);
        }

        // @BR-f05b-thuc-don-chi-tieu-001 … 012 @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-003: thay trọn thực đơn;
        // server chụp bản thực phẩm, không tin client; một truy vấn thực phẩm (NFR-f05b-thuc-don-chi-tieu-001)
        if (menu is not null)
        {
            var foodLibrary = await PlanFoodLibrary.LoadAsync(foods, coachId, PlanFoodLibrary.FoodIdsOf(menu), ct);
            target.ReplaceMenu(menu, foodLibrary.SnapshotFor);
        }

        // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: chốt sau khi thay thực đơn — bản gốc là thực đơn của lần lưu này
        if (command.PinOriginalMenu == true)
            target.PinOriginalMenu();

        // @BR-f05b-thuc-don-chi-tieu-028…034 @ADR-f05b-thuc-don-chi-tieu-011: thay trọn danh sách (DomainException supplement.* → 400)
        if (command.Supplements is { } supplements)
            target.ReplaceSupplements(supplements
                .Select(s => new SupplementDraft(s!.Name, s.Dose, s.Group, s.Timing))
                .ToList());

        // @ADR-f05b-thuc-don-chi-tieu-002 @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-036
        // @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-039 @BR-f05b-thuc-don-chi-tieu-040
        // @BR-f05b-thuc-don-chi-tieu-041 @BR-f05b-thuc-don-chi-tieu-042: targets null = giữ nguyên; có = thay trọn (400 target.* kèm field)
        if (command.Targets is { } targets)
            target.SetTargets(targets.ToTargets());

        // @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043: checkInMetrics null = giữ nguyên; [] = không chỉ số nào;
        // mã lạ/null → 400 checkin.metric_invalid
        if (command.CheckInMetrics is { } metrics)
            target.SetCheckInMetrics(CheckInMetrics.Parse(metrics));

        return Result.Success();
    }
}
```

- [x] **Step 5: `SavePhaseHandler` gọi writer**

Trong `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs`:

1. Xoá `using Coaching.Domain.Exercises;` và `using Coaching.Domain.Foods;`.
2. Thay constructor (dòng 77–87) bằng:
```csharp
public sealed class SavePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    PhaseContentWriter writer,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLog audit,
    PhaseActivation activation)
```
3. Thay toàn bộ khối từ comment `// @ADR-f05b-thuc-don-chi-tieu-002: Meals null → giữ nguyên thực đơn; thân hỏng → 400 trước khi đổi gì` (dòng 127) tới hết `if (command.CheckInMetrics is { } metrics) phase.SetCheckInMetrics(CheckInMetrics.Parse(metrics));` (dòng 182) bằng:
```csharp
        // @ADR-f06b-phien-ban-giao-an-005: áp nội dung qua PhaseContentWriter (dùng chung với phiên bản F06b) — thân hỏng → 400,
        // lỗi nội dung → DomainException 400; chưa SaveChanges nên phase giữ nguyên
        var written = await writer.ApplyAsync(phase, command, coachId, ct);
        if (!written.IsSuccess)
            return written.Error!;
```
Phần còn lại (blockers Đã lên lịch, chồng ngày, audit, tự chuyển, lưu) giữ nguyên.

- [x] **Step 6: Đăng ký DI**

Trong `backend/src/Coaching.Application/DependencyInjection.cs`, ngay trên dòng `services.AddScoped<SavePhaseHandler>();` thêm:
```csharp
        services.AddScoped<PhaseContentWriter>(); // @ADR-f06b-phien-ban-giao-an-005
```

- [x] **Step 7: Chạy test writer — xanh**

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PhaseContentWriterTests"`
Expected: PASS (3 test).

- [x] **Step 8: Gắn tag chờ cho 46 scenario của living doc**

Chạy (Git Bash, file LF):
```bash
perl -0pi -e 's/^(    Scenario(?: Outline)?:)/    \@ignore \@chua-lam-f06b\n$1/mg' features/giao-an/phat-hanh/phien-ban-giao-an.feature
grep -c "@chua-lam-f06b" features/giao-an/phat-hanh/phien-ban-giao-an.feature
git diff --stat features/giao-an/phat-hanh/phien-ban-giao-an.feature
```
Expected: `46`; diff chỉ có 46 dòng thêm (`46 insertions(+)`), không dòng nào bị xoá. Scenario NFR-002 thành hai dòng tag `    @integration` rồi `    @ignore @chua-lam-f06b`.

- [x] **Step 9: Chạy lại toàn bộ test để chứng minh không đổi hành vi**

Dừng docker compose nếu đang chạy, rồi lần lượt:
```bash
dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj
dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj
dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
```
Expected: cả bốn PASS; acceptance báo 51 test Skipped của `phien-ban-giao-an.feature` (46 scenario, 4 Outline bung thành 9), không test nào Failed.

- [x] **Step 10: Commit**

```bash
git add backend/src/Coaching.Application/Plans/PhaseContentWriter.cs backend/src/Coaching.Application/Plans/Commands/SavePhase.cs backend/src/Coaching.Application/DependencyInjection.cs backend/tests/Coaching.Application.Tests/Plans/PhaseContentWriterTests.cs backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs features/giao-an/phat-hanh/phien-ban-giao-an.feature
git commit -m "$(cat <<'EOF'
refactor(plans): F06b T1 tách PhaseContentWriter khỏi SavePhaseHandler, tag chờ living doc

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```

---
### Task 2: Domain + DB — bản chụp `PhaseContent`, `PhaseVersion`, Bản 1 khi phase chạy, Liquibase v0.10.0, đọc phiên bản / nội dung theo ngày

**Files:**
- Create: `backend/src/Coaching.Domain/Plans/{PhaseContent.cs, PhaseVersion.cs, PhaseContentDiff.cs}`
- Modify: `backend/src/Coaching.Domain/Plans/{Phase.cs, PhaseSession.cs, SessionExercise.cs, Meal.cs, MealItem.cs, OriginalMeal.cs, OriginalMealItem.cs, PhaseSupplement.cs, IPhaseRepository.cs}`
- Create: `database/changelog/v0.10.0/{changelog.xml, 0001-phase-versions.xml, scripts/0001-phase-versions.sql, rollback/0001-phase-versions.rollback.sql}`; Modify: `database/changelog/db.changelog-master.xml`
- Create: `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseVersionConfiguration.cs`; Modify: `backend/src/Coaching.Infrastructure/Persistence/{Configurations/PhaseConfiguration.cs, Repositories/PhaseRepository.cs}`
- Create: `backend/src/Coaching.Application/Plans/PhaseVersionDtos.cs`, `backend/src/Coaching.Application/Plans/Queries/{ListPhaseVersions.cs, GetPhaseVersion.cs, GetPhaseContentOn.cs}`
- Modify: `backend/src/Coaching.Application/Plans/{PhaseActivation.cs, PhaseErrors.cs}`, `backend/src/Coaching.Application/Plans/Commands/{PublishPhase.cs, SavePhase.cs, EndPhase.cs}`, `backend/src/Coaching.Application/Plans/Queries/GetPhase.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/{PhaseContentTests.cs, PhaseFirstVersionTests.cs, PhaseContentDiffTests.cs}`, `backend/tests/Coaching.Application.Tests/Plans/PhaseFirstVersionHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/{PhaseVersionRequests.cs, PhaseVersionSchemaTests.cs, PhaseVersionReadApiTests.cs}`, `backend/tests/Coaching.Acceptance/Support/PhaseVersionApi.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseVersionSteps.cs`
- Test (M): `backend/tests/Coaching.Application.Tests/Plans/{PlanFakes.cs, PhaseActivationTests.cs}`, `backend/tests/Coaching.Acceptance/Support/{AcceptanceContext.cs, StudentApi.cs}`, `features/giao-an/phat-hanh/phien-ban-giao-an.feature`

**Interfaces:**
- Consumes: Task 1 — `PhaseContentWriter` (chưa dùng ở task này); có sẵn — `Phase` (+ child entities), `PhaseFixtures`, `PlanFakes`, `LifecyclePhaseRepository`/`LifecyclePhases`, `PhaseActivation`, `PublishPhaseHandler`, `EndPhaseHandler`, `PhaseDetailDto.From`, `PhaseAudit.SystemActorName`, `ICoachRepository.GetByUserIdAsync`, `CurrentCoach`, `IClock.ToVietnamTime`, `PhaseLifecycleRequests.PublishableDraftAsync/PublishOkAsync/Today`, `StudentRequests.CreateAsync`, `ExerciseRequests.NewCoachAsync/StudentClientAsync`, acceptance `PhaseLifecycleApi` (`SafeStart`, `Goal`, `Owners`, `SaveSessionsAsync`, `PublishOkAsync`, `Today`), `PhaseStateSeeder.SetStartAsync/ScheduledAsync`, `PhaseApi`, `PlanExerciseApi`, `PhaseSessionApi.NewSession`, `StudentApi`.
- Produces:
  ```csharp
  // ── Domain/Plans/PhaseContent.cs ────────────────────────────────────────────────────────────────
  public sealed record PhaseContent(string Name, string? Goal, string? ScheduleNote, int SessionsPerWeek,
      IReadOnlyList<SessionContent> Sessions, IReadOnlyList<MealContent> Meals, IReadOnlyList<OriginalMealContent> OriginalMeals,
      IReadOnlyList<SupplementContent> Supplements, ActivityTargets Targets, CheckInMetric CheckInMetrics)
  { public bool SameAs(PhaseContent other); }   // so nội dung, bỏ qua Id; lineage bữa/món so theo vị trí bản gốc
  public sealed record SessionContent(Guid Id, string Name, SessionType? Type, string? MuscleGroups, int? DurationMinutes, string? Note,
      int? Weekday, IReadOnlyList<SessionExerciseContent> Exercises);
  public sealed record SessionExerciseContent(Guid Id, Guid ExerciseId, ExerciseSnapshot Snapshot, PlanDose Dose, string? Note);
  public sealed record MealContent(Guid Id, string Name, TimeOnly? StartTime, TimeOnly? EndTime, Guid? OriginalMealId,
      IReadOnlyList<MealItemContent> Items);
  public sealed record MealItemContent(Guid Id, Guid FoodId, FoodSnapshot Snapshot, decimal Quantity, Guid? OriginalItemId);
  public sealed record OriginalMealContent(Guid Id, string Name, TimeOnly? StartTime, TimeOnly? EndTime, IReadOnlyList<OriginalMealItemContent> Items);
  public sealed record OriginalMealItemContent(Guid Id, Guid FoodId, FoodSnapshot Snapshot, decimal Quantity);
  public sealed record SupplementContent(string Name, string? Dose, SupplementGroup Group, string? Timing);

  // ── Domain/Plans/PhaseVersion.cs ────────────────────────────────────────────────────────────────
  public enum PhaseVersionStatus { Pending, Applied, Cancelled, NotApplied }
  public sealed class PhaseVersion : Entity<Guid>
  {   // ReasonMaxLength = 500; InitialReason = "Phát hành ban đầu"
      // PhaseId, Number, EffectiveDate, Reason, Changes (IReadOnlyList<string>), Content (PhaseContent), Status, CreatedByUserId (Guid?), CreatedAt, UpdatedAt
      internal static PhaseVersion Create(Guid phaseId, int number, DateOnly effectiveDate, string reason, IReadOnlyList<string> changes,
          PhaseContent content, PhaseVersionStatus status, Guid? createdByUserId, DateTimeOffset createdAt);
      internal void MarkApplied();
      internal static DateTimeOffset StartOfDay(DateOnly day);   // 00:00 +07:00
  }

  // ── Domain/Plans/PhaseContentDiff.cs ────────────────────────────────────────────────────────────
  public static class PhaseContentDiff { public const string Other = "Đổi nội dung khác"; public static IReadOnlyList<string> Describe(PhaseContent before, PhaseContent after); }

  // ── Domain/Plans/Phase.cs (thêm / đổi) ──────────────────────────────────────────────────────────
  public IReadOnlyList<PhaseVersion> Versions { get; }                 // theo Number
  public PhaseVersion? CurrentVersion { get; }                         // Applied có EffectiveDate muộn nhất
  public PhaseVersion? PendingVersion { get; }                         // Pending (tối đa một)
  public PhaseContent CaptureContent();
  internal void ApplyContent(PhaseContent content);                    // ghi thẳng collection (không EnsureEditable); dùng lại dòng cùng Id
  public Phase CreateWorkingCopy(PhaseContent? content = null);        // Draft tạm cùng Id/ProgramId/CoachId/StudentId/StartDate/Weeks/Version, không phiên bản
  public PhaseVersion? VersionOn(DateOnly day);                        // NFR-001 nguồn duy nhất
  public PhaseContent LatestContent();                                 // bản mới nhất chưa Cancelled, không có → CaptureContent()
  public PhaseTransition Publish(DateOnly today, bool programHasRunning, bool startToday, DateTimeOffset? now = null, Guid? actorUserId = null);
  public PhaseTransition Activate(DateOnly today, DateOnly newStart, DateTimeOffset? now = null, Guid? actorUserId = null);
  private void StartVersioning(Guid? actorUserId, DateTimeOffset now); // Bản 1 nếu chưa có phiên bản

  // ── child entities (internal) ───────────────────────────────────────────────────────────────────
  PhaseSession.WithId(Guid) / Restore(SessionContent, int position, IReadOnlyList<SessionExercise>)
  SessionExercise.Restore(SessionExercise? existing, Guid id, SessionExerciseContent, int position)
  Meal.WithId(Guid) / Restore(MealContent, int position, Guid? originalMealId, IReadOnlyList<MealItem>)
  MealItem.Restore(MealItem? existing, Guid id, MealItemContent, int position, Guid? originalItemId)
  OriginalMeal.WithId(Guid) / Restore(OriginalMealContent, int position, IReadOnlyList<OriginalMealItem>)
  OriginalMealItem.Restore(OriginalMealItem? existing, Guid id, OriginalMealItemContent, int position)
  PhaseSupplement.Restore(SupplementContent, int position)

  // ── Domain/Plans/IPhaseRepository.cs (thêm) ─────────────────────────────────────────────────────
  Task LoadContentAsync(Phase phase, CancellationToken ct = default);   // nạp phần chưa nạp (buổi+bài, bữa+món, gốc, bổ sung, phiên bản)

  // ── Application ─────────────────────────────────────────────────────────────────────────────────
  public static class PhaseVersionStatuses { Pending="pending", Applied="applied", Superseded="superseded", Cancelled="cancelled", NotApplied="notApplied" }
  public sealed record PhaseVersionDto(Guid Id, int Number, DateOnly EffectiveDate, string Reason, IReadOnlyList<string> Changes, string Status,
      string CreatedBy, DateTimeOffset CreatedAt);   // CreatedAt +07:00; CreatedBy = tên coach hoặc "Hệ thống"
  public sealed record PhaseVersionDetailDto(PhaseVersionDto Version, PhaseDetailDto Phase);
  public sealed record PhaseContentOnDto(DateOnly Date, int? VersionNumber, PhaseDetailDto? Phase);
  internal static class PhaseVersionViews { public static PhaseDetailDto FromContent(Phase phase, PhaseContent content); }
  internal static class PhaseVersionActors { public static Task<Func<Guid?, string>> ResolveAsync(Phase, Coach, ICoachRepository, CancellationToken); }
  PhaseActivation: public Task<Phase?> ActivateDueAsync(IReadOnlyList<Phase>, DateOnly, CoachingStatus, CancellationToken ct = default);
                   public Task<Phase?> CatchUpAsync(Phase phase, Func<CancellationToken, Task<Phase?>> reload, CancellationToken ct = default);
  PhaseErrors: VersionNotFound (404 phase.version_not_found "Không tìm thấy phiên bản."), DateRequired (400 phase.date_required "Chọn ngày cần xem.")
  ListPhaseVersionsHandler.HandleAsync(Guid id) : Result<IReadOnlyList<PhaseVersionDto>>          // mới → cũ
  GetPhaseVersionHandler.HandleAsync(Guid id, Guid versionId) : Result<PhaseVersionDetailDto>
  GetPhaseContentOnHandler.HandleAsync(Guid id, DateOnly? date) : Result<PhaseContentOnDto>
  // Api: GET /api/admin/phases/{id}/versions (action "Versions"), GET …/versions/{versionId}, GET …/content?date=yyyy-MM-dd
  ```
  Test helpers (Task 3–5 dùng / mở rộng): `PhaseVersionRequests` (`VersionsUrl`, `VersionUrl`, `ContentUrl`, `RunningAsync(admin, start, weeks = 2)`, `ListAsync`, `DetailAsync`, `ContentOnAsync`); acceptance `PhaseVersionApi` (`Today`, `CreateDraftWithExerciseAsync`, `CreateRunningAsync`, `CreateScheduledAsync`, `ListAsync(string|Guid)`, `VersionAsync`, `DetailAsync`, `ContentOnAsync`, `SessionsWithSets`, `Row`); `AcceptanceContext.RestartClockAt(DateTimeOffset)`; `LifecyclePhaseRepository.Loaded`.

**Owns:** `@BR-f06b-phien-ban-giao-an-017`, `@BR-f06b-phien-ban-giao-an-018`, `@BR-f06b-phien-ban-giao-an-021`, `@BR-f06b-phien-ban-giao-an-022` | `@ADR-f06b-phien-ban-giao-an-001`, `@ADR-f06b-phien-ban-giao-an-002`, `@ADR-f06b-phien-ban-giao-an-004`, `@ADR-f06b-phien-ban-giao-an-006`

**Lệch / Giả định:**
- `ApplyContent` dùng lại thực thể con cùng Id (EF cập nhật tại chỗ, bảng nội dung giữ Id của bản chụp); Id bản chụp đang thuộc cha khác (sắp bị bỏ) thì nhận Id mới — EF không theo dõi được hai thực thể cùng khoá trong một lần lưu. Thực phẩm bổ sung luôn Id mới (như `ReplaceSupplements`).
- `Publish`/`Activate` nhận `now`/`actorUserId` tuỳ chọn để không phải sửa ~35 lời gọi trong test F06a; handler luôn truyền. Thiếu `now` → `PhaseVersion.StartOfDay(today)`.
- Phase chỉ nạp dòng `Phases` (`ListInProgramForUpdateAsync`) phải `LoadContentAsync` trước khi tự chạy (Bản 1 chụp nội dung) — `PhaseActivation.ActivateDueAsync` và `EndPhaseHandler` gọi; `ActivateDue` (đồng bộ) giữ cho test F06a.
- `ListPhaseVersions`/`GetPhaseVersion` nạp phase đầy đủ (như `GetPhase`) thay vì projection bỏ `Content` — đơn giản, Task 5 đo NFR-004.
- Diff: "đổi tên phase" của spec viết thường giữa câu; hệ thống lưu "Đổi tên phase" (tech-design), step so không phân biệt hoa thường.

**Step binding (Reqnroll)** — file mới `PhaseVersionSteps.cs`, `Q = @"""([^""]*)"""`:

| Keyword | Regex | Method |
|---|---|---|
| Given | `"^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, bài " + Q + @" (\d+) set$"` | `HasRunningWithExercise` |
| Given | `"^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, bài " + Q + @" (\d+) set$"` | `ThatStudentHasRunningWithExercise` |
| Given | `"^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + ", bài " + Q + @" (\d+) set, và không có phase nào đang chạy$"` | `HasScheduledWithExercise` |
| Given | `"^coach đã sửa phase " + Q + " thành bài " + Q + @" (\d+) set$"` | `EditedScheduled` |
| When | `"^coach xem các phiên bản của phase " + Q + "$"` | `ViewVersions` |
| Then | `"^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + ", lý do " + Q + ", tóm tắt " + Q + "$"` | `VersionWithSummary` |
| Then | `"^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + ", lý do " + Q + "$"` | `VersionWithReason` |
| Then | `@"^Bản (\d+) của phase " + Q + " có bài " + Q + @" (\d+) set$"` | `VersionHasSets` |
| Then | `"^phase " + Q + " không có phiên bản nào$"` | `NoVersions` |

- [x] **Step 1: Domain test bản chụp + bản làm việc (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseContentTests.cs`:

```csharp
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseContentTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly Guid UcGa = Guid.NewGuid();
    private static readonly FoodSnapshot UcGaSnapshot = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(120, 0, 2.6m, 23));

    /// <summary>Phase Nháp có mọi loại nội dung: 5 buổi (PhaseFixtures), 1 bữa đã chốt gốc, 1 thực phẩm bổ sung, chỉ tiêu bước + cân nặng, check-in thêm vòng eo.</summary>
    private static Phase Full()
    {
        var phase = PhaseFixtures.Publishable(Start);
        phase.ReplaceMenu(
            [new MealDraft(null, null, "Bữa trưa", new TimeOnly(12, 0), new TimeOnly(13, 0), [new MealItemDraft(null, null, UcGa, 150m)])],
            id => id == UcGa ? UcGaSnapshot : null);
        phase.PinOriginalMenu();
        phase.ReplaceSupplements([new SupplementDraft("Whey", "1 scoop", "PostWorkout", null)]);
        phase.SetTargets(ActivityTargets.Create(new ActivityTarget(TargetKind.Exact, 10000m, null), null, null, null, "Giữ 70 kg"));
        phase.SetCheckInMetrics(CheckInMetrics.Default | CheckInMetric.Waist);
        return phase;
    }

    // @ADR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-003: bản chụp có mọi nội dung coach soạn, không có ngày bắt đầu / số tuần
    [Fact]
    public void ADR001_Capture_holds_all_content_but_start_and_weeks()
    {
        var phase = Full();

        var content = phase.CaptureContent();

        Assert.Equal((phase.Name, phase.Goal, phase.ScheduleNote, phase.SessionsPerWeek),
            (content.Name, content.Goal, content.ScheduleNote, content.SessionsPerWeek));
        Assert.Equal(phase.Sessions.Select(s => (s.Id, s.Name, s.Weekday)), content.Sessions.Select(s => (s.Id, s.Name, s.Weekday)));
        Assert.Equal(phase.Sessions.SelectMany(s => s.Exercises).Select(e => (e.Id, e.Snapshot, e.Dose)),
            content.Sessions.SelectMany(s => s.Exercises).Select(e => (e.Id, e.Snapshot, e.Dose)));
        var item = Assert.Single(Assert.Single(content.Meals).Items);
        Assert.Equal((UcGaSnapshot, 150m), (item.Snapshot, item.Quantity));
        Assert.Equal(Assert.Single(content.OriginalMeals).Id, Assert.Single(content.Meals).OriginalMealId);
        Assert.Equal(new SupplementContent("Whey", "1 scoop", SupplementGroup.PostWorkout, null), Assert.Single(content.Supplements));
        Assert.Equal(phase.Targets, content.Targets);
        Assert.Equal(CheckInMetrics.Default | CheckInMetric.Waist, content.CheckInMetrics);
        Assert.DoesNotContain(typeof(PhaseContent).GetProperties(), p => p.Name is "StartDate" or "Weeks");
    }

    // @ADR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-005: bản làm việc = phase Nháp tạm cùng Id / ngày / số tuần, cùng nội dung và Id dòng,
    // không mang phiên bản; chụp lại ra bản chụp y hệt
    [Fact]
    public void ADR001_Working_copy_round_trips_the_capture_with_the_same_row_ids()
    {
        var phase = Full();
        phase.Publish(Start, programHasRunning: false, startToday: false);

        var copy = phase.CreateWorkingCopy();

        Assert.Equal((phase.Id, phase.StartDate, phase.Weeks, PhaseStatus.Draft), (copy.Id, copy.StartDate, copy.Weeks, copy.Status));
        Assert.Empty(copy.Versions);
        Assert.True(copy.CaptureContent().SameAs(phase.CaptureContent()));
        Assert.Equal(phase.Sessions.SelectMany(s => s.Exercises).Select(e => e.Id), copy.Sessions.SelectMany(s => s.Exercises).Select(e => e.Id));
        Assert.Equal(phase.Meals.SelectMany(m => m.Items).Select(i => i.Id), copy.Meals.SelectMany(m => m.Items).Select(i => i.Id));
        Assert.Equal(phase.OriginalMeals.Single().Id, copy.Meals.Single().OriginalMealId);
    }

    // @BR-f06b-phien-ban-giao-an-018: sửa bản làm việc không đổi phase gốc lẫn bản chụp đã lấy trước đó
    [Fact]
    public void BR018_Editing_a_working_copy_never_changes_the_source_or_an_earlier_capture()
    {
        var phase = Full();
        var before = phase.CaptureContent();
        var copy = phase.CreateWorkingCopy();

        copy.UpdateInfo(new PhaseInfo("Phase 2 — giảm tải", copy.StartDate, copy.Weeks, copy.SessionsPerWeek, copy.Goal, copy.ScheduleNote));
        copy.ReplaceSessions(copy.Sessions.Select(s => new SessionDraft(s.Id, s.Name, null, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday,
            s.Exercises.Select(e => new SessionExerciseDraft(e.Id, e.ExerciseId, 5, null, null, null, null, null)).ToList())).ToList());

        Assert.True(phase.CaptureContent().SameAs(before));
        Assert.Equal("Phase 3", before.Name);
        Assert.All(before.Sessions.SelectMany(s => s.Exercises), e => Assert.Equal(3, e.Dose.Sets));
        Assert.False(copy.CaptureContent().SameAs(before));
    }

    // @ADR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-026: "y hệt" so nội dung, không so Id (bổ sung / bản gốc nhận Id mới mỗi lần lưu)
    [Fact]
    public void ADR001_SameAs_ignores_ids_but_not_content()
    {
        var content = Full().CaptureContent();
        var reIded = content with
        {
            Sessions = content.Sessions
                .Select(s => s with { Id = Guid.NewGuid(), Exercises = s.Exercises.Select(e => e with { Id = Guid.NewGuid() }).ToList() })
                .ToList(),
        };
        var moved = content with { Sessions = [content.Sessions[0] with { Weekday = 6 }, .. content.Sessions.Skip(1)] };

        Assert.True(reIded.SameAs(content));
        Assert.False(moved.SameAs(content));
        Assert.False((content with { Goal = "Khác" }).SameAs(content));
    }
}
```

- [x] **Step 2: Domain test Bản 1 + phiên bản áp dụng (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseFirstVersionTests.cs`:

```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseFirstVersionTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 40, 0, TimeSpan.FromHours(7));
    private static readonly Guid Coach = Guid.NewGuid();

    // @BR-f06b-phien-ban-giao-an-021: phát hành và chạy ngay → Bản 1 đang áp dụng, hiệu lực ngày bắt đầu, lý do + tóm tắt "Phát hành ban đầu",
    // nội dung = nội dung lúc chuyển, người tạo / thời điểm do lệnh truyền
    [Fact]
    public void BR021_Publishing_into_running_creates_version_1()
    {
        var phase = PhaseFixtures.Publishable(Start);
        var content = phase.CaptureContent();

        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);

        var v1 = Assert.Single(phase.Versions);
        Assert.Equal((1, Start, PhaseVersionStatus.Applied, "Phát hành ban đầu"), (v1.Number, v1.EffectiveDate, v1.Status, v1.Reason));
        Assert.Equal(new[] { "Phát hành ban đầu" }, v1.Changes);
        Assert.True(v1.Content.SameAs(content));
        Assert.Equal((Coach, Now, phase.Id), (v1.CreatedByUserId!.Value, v1.CreatedAt, v1.PhaseId));
        Assert.Equal(v1.Id, phase.CurrentVersion!.Id);
        Assert.Null(phase.PendingVersion);
    }

    // @BR-f06b-phien-ban-giao-an-021: "Phát hành ngay" với ngày bắt đầu tương lai → Bản 1 hiệu lực hôm nay (ngày bắt đầu mới)
    [Fact]
    public void BR021_Start_today_gives_version_1_from_today()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));

        phase.Publish(Today, programHasRunning: false, startToday: true, Now, Coach);

        Assert.Equal(Today, Assert.Single(phase.Versions).EffectiveDate);
    }

    // @BR-f06b-phien-ban-giao-an-022: Nháp và Đã lên lịch chưa có phiên bản nào
    [Fact]
    public void BR022_Draft_and_scheduled_phases_have_no_version()
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(2026, 12, 8));
        Assert.Empty(phase.Versions);

        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);

        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        Assert.Empty(phase.Versions);
        Assert.Null(phase.CurrentVersion);
    }

    // @BR-f06b-phien-ban-giao-an-021: tự chạy (Hệ thống, actor null) → Bản 1 mang nội dung đã sửa lúc còn Đã lên lịch, hiệu lực ngày bắt đầu mới
    [Fact]
    public void BR021_Activation_creates_version_1_with_the_scheduled_edits()
    {
        var phase = PhaseFixtures.Publishable(Start);
        phase.Publish(new DateOnly(2026, 11, 8), programHasRunning: false, startToday: false);
        phase.UpdateInfo(new PhaseInfo("Phase 2 — đã sửa", phase.StartDate, phase.Weeks, phase.SessionsPerWeek, phase.Goal, phase.ScheduleNote));

        phase.Activate(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 10), Now);

        var v1 = Assert.Single(phase.Versions);
        Assert.Equal((new DateOnly(2026, 12, 10), (Guid?)null, "Phase 2 — đã sửa"), (v1.EffectiveDate, v1.CreatedByUserId, v1.Content.Name));
    }

    // @BR-f06b-phien-ban-giao-an-021: lệnh không truyền thời điểm (test F06a cũ) → 00:00 giờ Việt Nam của hôm nay
    [Fact]
    public void BR021_Missing_now_defaults_to_the_start_of_today_in_vietnam()
    {
        var phase = PhaseFixtures.Publishable(Start);

        phase.Publish(Today, programHasRunning: false, startToday: false);

        Assert.Equal(new DateTimeOffset(2026, 11, 23, 0, 0, 0, TimeSpan.FromHours(7)), Assert.Single(phase.Versions).CreatedAt);
    }

    // @BR-f06b-phien-ban-giao-an-017: chỉ có Bản 1 — trước ngày bắt đầu không có bản áp dụng; từ ngày bắt đầu trở đi là Bản 1; phase chưa chạy → null
    [Fact]
    public void BR017_Version_on_a_day_with_only_version_1()
    {
        var phase = PhaseFixtures.Publishable(Start);
        Assert.Null(phase.VersionOn(Start));

        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);

        Assert.Null(phase.VersionOn(Start.AddDays(-1)));
        Assert.Equal(1, phase.VersionOn(Start)!.Number);
        Assert.Equal(1, phase.VersionOn(new DateOnly(2026, 12, 20))!.Number);
    }

    // @BR-f06b-phien-ban-giao-an-025 (Task 5 sở hữu): chưa có phiên bản → nội dung hiện tại; có Bản 1 → nội dung Bản 1
    [Fact]
    public void BR025_Latest_content_falls_back_to_the_current_content()
    {
        var phase = PhaseFixtures.Publishable(Start);
        Assert.True(phase.LatestContent().SameAs(phase.CaptureContent()));

        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);

        Assert.Same(phase.Versions[0].Content, phase.LatestContent());
    }
}
```

- [x] **Step 3: Domain test tóm tắt thay đổi (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseContentDiffTests.cs`:

```csharp
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseContentDiffTests
{
    private static readonly ExerciseSnapshot Msp = new("Machine shoulder press", "Vai", "Machine", null);
    private static readonly ExerciseSnapshot FacePull = new("Face pull", "Vai sau", "Cable", null);
    private static readonly FoodSnapshot UcGa = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, null);

    private static PhaseContent Base() => new("Phase 2", "Recomp", null, 4,
        [new SessionContent(Guid.NewGuid(), "Push", SessionType.Push, null, 60, null, 0,
            [new SessionExerciseContent(Guid.NewGuid(), Guid.NewGuid(), Msp, new PlanDose(3, "8-10", "1-2", 120), null)])],
        [], [], [], ActivityTargets.Empty, CheckInMetrics.Default);

    private static PhaseContent WithFirstRow(PhaseContent c, Func<SessionExerciseContent, SessionExerciseContent> change) =>
        c with
        {
            Sessions = [c.Sessions[0] with { Exercises = [change(c.Sessions[0].Exercises[0]), .. c.Sessions[0].Exercises.Skip(1)] }, .. c.Sessions.Skip(1)],
        };

    // @ADR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-019: đổi liều + đổi tên phase → đúng hai dòng (ví dụ của spec)
    [Fact]
    public void ADR006_Lists_dose_and_name_changes()
    {
        var before = Base();
        var after = WithFirstRow(before with { Name = "Phase 2 — giảm tải" }, e => e with { Dose = e.Dose with { Sets = 4 } });

        Assert.Equal(new[] { "Đổi tên phase", "Machine shoulder press: 3 → 4 set" }, PhaseContentDiff.Describe(before, after));
    }

    // @ADR-f06b-phien-ban-giao-an-006: reps, RIR, nghỉ, ghi chú, thêm / bỏ bài
    [Fact]
    public void ADR006_Lists_exercise_changes()
    {
        var before = Base();
        var facePull = new SessionExerciseContent(Guid.NewGuid(), Guid.NewGuid(), FacePull, PlanDose.Default, null);
        var after = WithFirstRow(before, e => e with { Dose = new PlanDose(3, "10-12", "2", 90), Note = "Chậm" });
        after = after with { Sessions = [after.Sessions[0] with { Exercises = [.. after.Sessions[0].Exercises, facePull] }] };
        var withoutFacePull = after with { Sessions = [after.Sessions[0] with { Exercises = [after.Sessions[0].Exercises[0]] }] };

        Assert.Equal(
            new[]
            {
                "Machine shoulder press: reps 8–10 → 10–12", "Machine shoulder press: RIR 1–2 → 2", "Machine shoulder press: nghỉ 120 → 90 giây",
                "Machine shoulder press: đổi ghi chú", "Thêm bài Face pull vào Push",
            },
            PhaseContentDiff.Describe(before, after));
        Assert.Equal(new[] { "Bỏ bài Face pull khỏi Push" }, PhaseContentDiff.Describe(after, withoutFacePull));
    }

    // @ADR-f06b-phien-ban-giao-an-006: thực đơn — thêm bữa + món, đổi lượng, bỏ món
    [Fact]
    public void ADR006_Lists_menu_changes()
    {
        var before = Base();
        var lunch = new MealContent(Guid.NewGuid(), "Bữa trưa", new TimeOnly(12, 0), null, null,
            [new MealItemContent(Guid.NewGuid(), Guid.NewGuid(), UcGa, 150m, null)]);
        var withLunch = before with { Meals = [lunch] };
        var more = withLunch with { Meals = [lunch with { Items = [lunch.Items[0] with { Quantity = 200m }] }] };
        var empty = withLunch with { Meals = [lunch with { Items = [] }] };

        Assert.Equal(new[] { "Thực đơn: thêm bữa Bữa trưa", "Thực đơn: thêm Ức gà 150 g" }, PhaseContentDiff.Describe(before, withLunch));
        Assert.Equal(new[] { "Thực đơn: Ức gà 150 → 200 g" }, PhaseContentDiff.Describe(withLunch, more));
        Assert.Equal(new[] { "Thực đơn: bỏ Ức gà" }, PhaseContentDiff.Describe(withLunch, empty));
    }

    // @ADR-f06b-phien-ban-giao-an-006: ghi chú lịch tuần, số buổi, bổ sung, chỉ tiêu, check-in
    [Fact]
    public void ADR006_Lists_targets_check_in_and_other_changes()
    {
        var before = Base();
        var after = before with
        {
            ScheduleNote = "Tuần 3 nghỉ vai",
            SessionsPerWeek = 5,
            Supplements = [new SupplementContent("Whey", null, SupplementGroup.PostWorkout, null)],
            Targets = ActivityTargets.Empty with { Steps = new ActivityTarget(TargetKind.Exact, 10000m, null) },
            CheckInMetrics = CheckInMetrics.Default | CheckInMetric.Waist,
        };

        Assert.Equal(
            new[]
            {
                "Đổi ghi chú lịch tuần", "Số buổi mỗi tuần: 4 → 5", "Đổi thực phẩm bổ sung", "Chỉ tiêu bước: chưa đặt → 10.000",
                "Check-in: thêm vòng eo",
            },
            PhaseContentDiff.Describe(before, after));
    }

    // @ADR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-026: không đổi gì (kể cả khác Id) → rỗng; chốt gốc → một dòng;
    // khác nhau mà không có câu riêng (chỉ lineage) → dòng chung
    [Fact]
    public void ADR006_Same_content_has_no_line_and_unknown_changes_get_a_generic_line()
    {
        var before = Base();
        var reIded = before with { Sessions = [before.Sessions[0] with { Id = Guid.NewGuid() }] };
        var original = new OriginalMealContent(Guid.NewGuid(), "Bữa trưa", null, null, []);
        var meal = new MealContent(Guid.NewGuid(), "Bữa trưa", null, null, null, []);
        var unlinked = before with { Meals = [meal], OriginalMeals = [original] };
        var linked = unlinked with { Meals = [meal with { OriginalMealId = original.Id }] };

        Assert.Empty(PhaseContentDiff.Describe(before, reIded));
        Assert.Equal(new[] { "Chốt lại thực đơn gốc" }, PhaseContentDiff.Describe(before, before with { OriginalMeals = [original] }));
        Assert.Equal(new[] { PhaseContentDiff.Other }, PhaseContentDiff.Describe(unlinked, linked));
    }
}
```

- [x] **Step 4: Chạy test Domain để thấy đỏ**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseContentTests|FullyQualifiedName~PhaseFirstVersionTests|FullyQualifiedName~PhaseContentDiffTests"`
Expected: FAIL biên dịch — `PhaseContent`, `PhaseVersionStatus`, `PhaseContentDiff`, `CaptureContent`… không tồn tại.

- [x] **Step 5: Tạo `PhaseContent.cs`**

`backend/src/Coaching.Domain/Plans/PhaseContent.cs`:

```csharp
namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-001: bản chụp trọn nội dung phase của một phiên bản — mọi thứ coach soạn, trừ ngày bắt đầu và số tuần
/// (@BR-f06b-phien-ban-giao-an-003). Thứ tự danh sách = Position 1..n. Id dòng con giữ lại để editor sửa bản chờ mà dòng cũ vẫn giữ bản chụp thư
/// viện; so "y hệt" (<see cref="SameAs"/>) bỏ qua Id. Bất biến (record) — phiên bản cũ không bao giờ bị đổi (@BR-f06b-phien-ban-giao-an-018).
/// </summary>
public sealed record PhaseContent(
    string Name,
    string? Goal,
    string? ScheduleNote,
    int SessionsPerWeek,
    IReadOnlyList<SessionContent> Sessions,
    IReadOnlyList<MealContent> Meals,
    IReadOnlyList<OriginalMealContent> OriginalMeals,
    IReadOnlyList<SupplementContent> Supplements,
    ActivityTargets Targets,
    CheckInMetric CheckInMetrics)
{
    // @ADR-f06b-phien-ban-giao-an-001: bản chụp cũ thiếu trường (cấu trúc phase thêm trường về sau) → danh sách rỗng / chưa đặt chỉ tiêu
    public IReadOnlyList<SessionContent> Sessions { get; init; } = Sessions ?? [];

    public IReadOnlyList<MealContent> Meals { get; init; } = Meals ?? [];

    public IReadOnlyList<OriginalMealContent> OriginalMeals { get; init; } = OriginalMeals ?? [];

    public IReadOnlyList<SupplementContent> Supplements { get; init; } = Supplements ?? [];

    public ActivityTargets Targets { get; init; } = Targets ?? ActivityTargets.Empty;

    /// <summary>@BR-f06b-phien-ban-giao-an-026 @ADR-f06b-phien-ban-giao-an-006: cùng nội dung (bỏ qua Id; lineage so theo vị trí trong bản gốc).</summary>
    public bool SameAs(PhaseContent other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Canonical().SequenceEqual(other.Canonical());
    }

    private IEnumerable<object?> Canonical()
    {
        yield return Name;
        yield return Goal;
        yield return ScheduleNote;
        yield return SessionsPerWeek;
        yield return Sessions.Count;
        foreach (var s in Sessions)
        {
            yield return s.Name;
            yield return s.Type;
            yield return s.MuscleGroups;
            yield return s.DurationMinutes;
            yield return s.Note;
            yield return s.Weekday;
            yield return s.Exercises.Count;
            foreach (var e in s.Exercises)
            {
                yield return e.ExerciseId;
                yield return e.Snapshot;
                yield return e.Dose;
                yield return e.Note;
            }
        }

        var originalMeals = IndexOf(OriginalMeals.Select(m => m.Id));
        var originalItems = IndexOf(OriginalMeals.SelectMany(m => m.Items).Select(i => i.Id));
        yield return OriginalMeals.Count;
        foreach (var m in OriginalMeals)
        {
            yield return m.Name;
            yield return m.StartTime;
            yield return m.EndTime;
            yield return m.Items.Count;
            foreach (var i in m.Items)
            {
                yield return i.FoodId;
                yield return i.Snapshot;
                yield return i.Quantity;
            }
        }

        yield return Meals.Count;
        foreach (var m in Meals)
        {
            yield return m.Name;
            yield return m.StartTime;
            yield return m.EndTime;
            yield return Position(m.OriginalMealId, originalMeals);
            yield return m.Items.Count;
            foreach (var i in m.Items)
            {
                yield return i.FoodId;
                yield return i.Snapshot;
                yield return i.Quantity;
                yield return Position(i.OriginalItemId, originalItems);
            }
        }

        yield return Supplements.Count;
        foreach (var s in Supplements)
            yield return s;
        yield return Targets;
        yield return CheckInMetrics;
    }

    private static Dictionary<Guid, int> IndexOf(IEnumerable<Guid> ids)
    {
        var index = new Dictionary<Guid, int>();
        foreach (var id in ids)
            index.TryAdd(id, index.Count);
        return index;
    }

    private static int Position(Guid? id, IReadOnlyDictionary<Guid, int> index) =>
        id is { } key && index.TryGetValue(key, out var position) ? position : -1;
}

/// <summary>@ADR-f06b-phien-ban-giao-an-001: buổi trong bản chụp (Weekday 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp).</summary>
public sealed record SessionContent(
    Guid Id,
    string Name,
    SessionType? Type,
    string? MuscleGroups,
    int? DurationMinutes,
    string? Note,
    int? Weekday,
    IReadOnlyList<SessionExerciseContent> Exercises)
{
    public IReadOnlyList<SessionExerciseContent> Exercises { get; init; } = Exercises ?? [];
}

/// <summary>@ADR-f06b-phien-ban-giao-an-001: dòng bài — bản chụp thư viện + liều lúc soạn phiên bản.</summary>
public sealed record SessionExerciseContent(Guid Id, Guid ExerciseId, ExerciseSnapshot Snapshot, PlanDose Dose, string? Note);

/// <summary>@ADR-f06b-phien-ban-giao-an-001: bữa — <see cref="OriginalMealId"/> trỏ bữa gốc trong cùng bản chụp.</summary>
public sealed record MealContent(
    Guid Id,
    string Name,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    Guid? OriginalMealId,
    IReadOnlyList<MealItemContent> Items)
{
    public IReadOnlyList<MealItemContent> Items { get; init; } = Items ?? [];
}

/// <summary>@ADR-f06b-phien-ban-giao-an-001: món — bản chụp thực phẩm + lượng theo đơn vị của bản chụp.</summary>
public sealed record MealItemContent(Guid Id, Guid FoodId, FoodSnapshot Snapshot, decimal Quantity, Guid? OriginalItemId);

/// <summary>@ADR-f06b-phien-ban-giao-an-001: bữa của thực đơn gốc đã chốt.</summary>
public sealed record OriginalMealContent(
    Guid Id,
    string Name,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    IReadOnlyList<OriginalMealItemContent> Items)
{
    public IReadOnlyList<OriginalMealItemContent> Items { get; init; } = Items ?? [];
}

public sealed record OriginalMealItemContent(Guid Id, Guid FoodId, FoodSnapshot Snapshot, decimal Quantity);

/// <summary>@ADR-f06b-phien-ban-giao-an-001: thực phẩm bổ sung (không Id — thay trọn mỗi lần lưu).</summary>
public sealed record SupplementContent(string Name, string? Dose, SupplementGroup Group, string? Timing);
```

- [x] **Step 6: Tạo `PhaseVersion.cs`**

`backend/src/Coaching.Domain/Plans/PhaseVersion.cs`:

```csharp
using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-004: trạng thái lưu của phiên bản (chuỗi). "Đã thay" không lưu — suy ra lúc đọc (Applied nhưng không còn là bản
/// đang áp dụng).
/// </summary>
public enum PhaseVersionStatus
{
    Pending,
    Applied,
    Cancelled,
    NotApplied,
}

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-004: một phiên bản của phase (entity con, bảng PhaseVersions) — bản chụp trọn nội
/// dung (<see cref="Content"/>) và tóm tắt thay đổi tính sẵn (<see cref="Changes"/>, @ADR-f06b-phien-ban-giao-an-006). Chỉ <see cref="Phase"/>
/// tạo / đổi phiên bản.
/// </summary>
public sealed class PhaseVersion : Entity<Guid>
{
    public const int ReasonMaxLength = 500;

    /// <summary>@BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-019: lý do và tóm tắt của Bản 1.</summary>
    public const string InitialReason = "Phát hành ban đầu";

    public Guid PhaseId { get; private set; }

    public int Number { get; private set; }

    public DateOnly EffectiveDate { get; private set; }

    public string Reason { get; private set; } = default!;

    public IReadOnlyList<string> Changes { get; private set; } = [];

    public PhaseContent Content { get; private set; } = default!;

    public PhaseVersionStatus Status { get; private set; }

    /// <summary>null = Hệ thống (Bản 1 khi phase tự chạy).</summary>
    public Guid? CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    private PhaseVersion() { }

    private PhaseVersion(Guid id) : base(id) { }

    internal static PhaseVersion Create(Guid phaseId, int number, DateOnly effectiveDate, string reason, IReadOnlyList<string> changes,
        PhaseContent content, PhaseVersionStatus status, Guid? createdByUserId, DateTimeOffset createdAt) =>
        new(Guid.CreateVersion7())
        {
            PhaseId = phaseId,
            Number = number,
            EffectiveDate = effectiveDate,
            Reason = reason,
            Changes = changes,
            Content = content,
            Status = status,
            CreatedByUserId = createdByUserId,
            CreatedAt = createdAt,
        };

    internal void MarkApplied() => Status = PhaseVersionStatus.Applied;

    /// <summary>00:00 giờ Việt Nam của <paramref name="day"/> — thời điểm mặc định khi lệnh không truyền thời điểm.</summary>
    internal static DateTimeOffset StartOfDay(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7));
}
```

- [x] **Step 7: Tạo `PhaseContentDiff.cs`**

`backend/src/Coaching.Domain/Plans/PhaseContentDiff.cs`:

```csharp
using System.Globalization;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-019: tóm tắt thay đổi của một phiên bản so với bản liền trước — hàm thuần, lưu sẵn vào
/// PhaseVersion.Changes lúc tạo / sửa. Buổi ghép theo Id rồi theo tên; bài theo Id rồi theo bài thư viện; bữa theo Id rồi tên; món theo Id rồi thực
/// phẩm. Khác nhau mà không có câu riêng → <see cref="Other"/>; y hệt (<see cref="PhaseContent.SameAs"/>) → rỗng.
/// </summary>
public static class PhaseContentDiff
{
    public const string Other = "Đổi nội dung khác";

    private static readonly NumberFormatInfo Vietnamese = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    private static readonly (CheckInMetric Metric, string Label)[] CheckInLabels =
    [
        (CheckInMetric.Weight, "cân nặng"), (CheckInMetric.Steps, "bước"), (CheckInMetric.Sleep, "ngủ"),
        (CheckInMetric.Adherence, "tuân thủ"), (CheckInMetric.Waist, "vòng eo"),
    ];

    public static IReadOnlyList<string> Describe(PhaseContent before, PhaseContent after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        var lines = new List<string>();
        if (before.Name != after.Name)
            lines.Add("Đổi tên phase");
        if (before.Goal != after.Goal)
            lines.Add("Đổi mục tiêu");
        if (before.ScheduleNote != after.ScheduleNote)
            lines.Add("Đổi ghi chú lịch tuần");
        if (before.SessionsPerWeek != after.SessionsPerWeek)
            lines.Add($"Số buổi mỗi tuần: {before.SessionsPerWeek} → {after.SessionsPerWeek}");
        Sessions(before.Sessions, after.Sessions, lines);
        Menu(before.Meals, after.Meals, lines);
        if (!SameOriginals(before.OriginalMeals, after.OriginalMeals))
            lines.Add("Chốt lại thực đơn gốc");
        if (!before.Supplements.SequenceEqual(after.Supplements))
            lines.Add("Đổi thực phẩm bổ sung");
        Target("bước", before.Targets.Steps, after.Targets.Steps, lines);
        Target("ngủ", before.Targets.Sleep, after.Targets.Sleep, lines);
        Target("nước", before.Targets.Water, after.Targets.Water, lines);
        Target("muối", before.Targets.Salt, after.Targets.Salt, lines);
        if (before.Targets.Weight != after.Targets.Weight)
            lines.Add("Đổi chỉ tiêu cân nặng");
        foreach (var (metric, label) in CheckInLabels)
        {
            var had = before.CheckInMetrics.HasFlag(metric);
            var has = after.CheckInMetrics.HasFlag(metric);
            if (!had && has)
                lines.Add($"Check-in: thêm {label}");
            else if (had && !has)
                lines.Add($"Check-in: bỏ {label}");
        }

        // tóm tắt chỉ để hiển thị — khác nhau mà chưa có câu riêng vẫn phải có một dòng (BR-026 dựa trên SameAs, không dựa trên số dòng)
        if (lines.Count == 0 && !before.SameAs(after))
            lines.Add(Other);
        return lines;
    }

    private static void Sessions(IReadOnlyList<SessionContent> before, IReadOnlyList<SessionContent> after, List<string> lines)
    {
        var unmatched = before.ToList();
        foreach (var next in after)
        {
            var prev = unmatched.Find(s => s.Id == next.Id) ?? unmatched.Find(s => s.Name == next.Name);
            if (prev is null)
            {
                lines.Add($"Thêm buổi {next.Name}");
                continue;
            }

            unmatched.Remove(prev);
            if (prev.Name != next.Name)
                lines.Add($"Đổi tên buổi {prev.Name} → {next.Name}");
            if (prev.Weekday != next.Weekday)
                lines.Add($"Buổi {next.Name}: đổi ngày trong tuần");
            if (prev.Type != next.Type || prev.MuscleGroups != next.MuscleGroups || prev.DurationMinutes != next.DurationMinutes
                || prev.Note != next.Note)
                lines.Add($"Buổi {next.Name}: đổi thông tin buổi");
            Exercises(next.Name, prev.Exercises, next.Exercises, lines);
        }

        lines.AddRange(unmatched.Select(s => $"Bỏ buổi {s.Name}"));
    }

    private static void Exercises(string session, IReadOnlyList<SessionExerciseContent> before, IReadOnlyList<SessionExerciseContent> after,
        List<string> lines)
    {
        var unmatched = before.Select((row, index) => (Row: row, Index: index)).ToList();
        var order = new List<int>();
        foreach (var next in after)
        {
            var found = unmatched.FindIndex(x => x.Row.Id == next.Id);
            if (found < 0)
                found = unmatched.FindIndex(x => x.Row.ExerciseId == next.ExerciseId);
            if (found < 0)
            {
                lines.Add($"Thêm bài {next.Snapshot.Name} vào {session}");
                continue;
            }

            var (prev, index) = unmatched[found];
            unmatched.RemoveAt(found);
            order.Add(index);
            var name = next.Snapshot.Name;
            if (prev.Dose.Sets != next.Dose.Sets)
                lines.Add($"{name}: {prev.Dose.Sets} → {next.Dose.Sets} set");
            if (prev.Dose.Reps != next.Dose.Reps)
                lines.Add($"{name}: reps {Range(prev.Dose.Reps)} → {Range(next.Dose.Reps)}");
            if (prev.Dose.Rir != next.Dose.Rir)
                lines.Add($"{name}: RIR {Range(prev.Dose.Rir)} → {Range(next.Dose.Rir)}");
            if (prev.Dose.RestSeconds != next.Dose.RestSeconds)
                lines.Add($"{name}: nghỉ {prev.Dose.RestSeconds} → {next.Dose.RestSeconds} giây");
            if (prev.Note != next.Note)
                lines.Add($"{name}: đổi ghi chú");
        }

        lines.AddRange(unmatched.Select(x => $"Bỏ bài {x.Row.Snapshot.Name} khỏi {session}"));
        if (!order.SequenceEqual(order.Order()))
            lines.Add($"Buổi {session}: đổi thứ tự bài");
    }

    private static void Menu(IReadOnlyList<MealContent> before, IReadOnlyList<MealContent> after, List<string> lines)
    {
        var unmatched = before.ToList();
        foreach (var next in after)
        {
            var prev = unmatched.Find(m => m.Id == next.Id) ?? unmatched.Find(m => m.Name == next.Name);
            if (prev is null)
            {
                lines.Add($"Thực đơn: thêm bữa {next.Name}");
                lines.AddRange(next.Items.Select(i => $"Thực đơn: thêm {Food(i.Snapshot, i.Quantity)}"));
                continue;
            }

            unmatched.Remove(prev);
            if (prev.Name != next.Name)
                lines.Add($"Thực đơn: đổi tên bữa {prev.Name} → {next.Name}");
            if (prev.StartTime != next.StartTime || prev.EndTime != next.EndTime)
                lines.Add($"Thực đơn: đổi giờ {next.Name}");
            var items = prev.Items.ToList();
            foreach (var item in next.Items)
            {
                var old = items.Find(i => i.Id == item.Id) ?? items.Find(i => i.FoodId == item.FoodId);
                if (old is null)
                {
                    lines.Add($"Thực đơn: thêm {Food(item.Snapshot, item.Quantity)}");
                    continue;
                }

                items.Remove(old);
                if (old.FoodId != item.FoodId)
                    lines.Add($"Thực đơn: {old.Snapshot.Name} → {Food(item.Snapshot, item.Quantity)}");
                else if (old.Quantity != item.Quantity)
                    lines.Add($"Thực đơn: {item.Snapshot.Name} {Number(old.Quantity)} → {Number(item.Quantity)} {Unit(item.Snapshot.Unit)}");
            }

            lines.AddRange(items.Select(i => $"Thực đơn: bỏ {i.Snapshot.Name}"));
        }

        lines.AddRange(unmatched.Select(m => $"Thực đơn: bỏ bữa {m.Name}"));
    }

    private static bool SameOriginals(IReadOnlyList<OriginalMealContent> a, IReadOnlyList<OriginalMealContent> b) =>
        a.Count == b.Count && a.Zip(b).All(p =>
            p.First.Name == p.Second.Name && p.First.StartTime == p.Second.StartTime && p.First.EndTime == p.Second.EndTime
            && p.First.Items.Select(i => (i.FoodId, i.Snapshot, i.Quantity))
                .SequenceEqual(p.Second.Items.Select(i => (i.FoodId, i.Snapshot, i.Quantity))));

    private static void Target(string label, ActivityTarget? before, ActivityTarget? after, List<string> lines)
    {
        if (before != after)
            lines.Add($"Chỉ tiêu {label}: {TargetText(before)} → {TargetText(after)}");
    }

    private static string TargetText(ActivityTarget? target) => target switch
    {
        null => "chưa đặt",
        { Kind: TargetKind.Range, To: { } to } => $"{Number(target.From)}–{Number(to)}",
        { Kind: TargetKind.AtLeast } => $"từ {Number(target.From)}",
        _ => Number(target.From),
    };

    private static string Food(FoodSnapshot snapshot, decimal quantity) => $"{snapshot.Name} {Number(quantity)} {Unit(snapshot.Unit)}";

    private static string Unit(FoodUnit unit) => unit switch
    {
        FoodUnit.Piece => "quả",
        FoodUnit.Scoop => "scoop",
        FoodUnit.Spoon => "muỗng",
        FoodUnit.Teaspoon => "thìa",
        _ => "g",
    };

    private static string Number(decimal value) => value.ToString("#,##0.##", Vietnamese);

    private static string Range(string code) => code.Replace('-', '–');
}
```

- [x] **Step 8: Thêm `WithId` / `Restore` vào các entity con**

`backend/src/Coaching.Domain/Plans/PhaseSession.cs` — thêm ngay sau `internal static PhaseSession New() => new(Guid.CreateVersion7());`:
```csharp
    /// <summary>@ADR-f06b-phien-ban-giao-an-001: buổi dựng lại từ bản chụp — Id do Phase quyết (Id bản chụp hoặc Id mới).</summary>
    internal static PhaseSession WithId(Guid id) => new(id);

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: ghi buổi theo bản chụp của phiên bản (không kiểm lại — bản chụp đã hợp lệ lúc soạn).</summary>
    internal void Restore(SessionContent content, int position, IReadOnlyList<SessionExercise> exercises)
    {
        Position = position;
        Name = content.Name;
        Type = content.Type;
        MuscleGroups = content.MuscleGroups;
        DurationMinutes = content.DurationMinutes;
        Note = content.Note;
        Weekday = content.Weekday;
        _exercises.Clear();
        _exercises.AddRange(exercises);
    }
```

`backend/src/Coaching.Domain/Plans/SessionExercise.cs` — thêm ngay sau method `CopyOf`:
```csharp
    /// <summary>@ADR-f06b-phien-ban-giao-an-002: dòng bài theo bản chụp — dùng lại <paramref name="existing"/> (cùng Id, EF cập nhật tại chỗ) hoặc tạo mới.</summary>
    internal static SessionExercise Restore(SessionExercise? existing, Guid id, SessionExerciseContent content, int position)
    {
        var row = existing ?? new SessionExercise(id);
        row.Position = position;
        row.ExerciseId = content.ExerciseId;
        row.Snapshot = content.Snapshot;
        row.Dose = content.Dose;
        row.Note = content.Note;
        return row;
    }
```

`backend/src/Coaching.Domain/Plans/Meal.cs` — thêm ngay sau `internal static Meal New() => new(Guid.CreateVersion7());`:
```csharp
    /// <summary>@ADR-f06b-phien-ban-giao-an-001: bữa dựng lại từ bản chụp.</summary>
    internal static Meal WithId(Guid id) => new(id);

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: ghi bữa theo bản chụp; <paramref name="originalMealId"/> đã đổi sang Id bữa gốc thật của phase.</summary>
    internal void Restore(MealContent content, int position, Guid? originalMealId, IReadOnlyList<MealItem> items)
    {
        Position = position;
        Name = content.Name;
        StartTime = content.StartTime;
        EndTime = content.EndTime;
        OriginalMealId = originalMealId;
        _items.Clear();
        _items.AddRange(items);
    }
```

`backend/src/Coaching.Domain/Plans/MealItem.cs` — thêm ngay sau method `CopyOf`:
```csharp
    /// <summary>@ADR-f06b-phien-ban-giao-an-002: món theo bản chụp — dùng lại <paramref name="existing"/> hoặc tạo mới với <paramref name="id"/>.</summary>
    internal static MealItem Restore(MealItem? existing, Guid id, MealItemContent content, int position, Guid? originalItemId)
    {
        var row = existing ?? new MealItem(id);
        row.Position = position;
        row.FoodId = content.FoodId;
        row.SetSnapshot(content.Snapshot);
        row.Quantity = new FoodQuantity(content.Quantity);
        row.OriginalItemId = originalItemId;
        return row;
    }
```

`backend/src/Coaching.Domain/Plans/OriginalMeal.cs` — thêm ngay sau constructor `private OriginalMeal(Guid id) : base(id) { }`:
```csharp
    /// <summary>@ADR-f06b-phien-ban-giao-an-001: bữa gốc dựng lại từ bản chụp.</summary>
    internal static OriginalMeal WithId(Guid id) => new(id);

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: ghi bữa gốc theo bản chụp.</summary>
    internal void Restore(OriginalMealContent content, int position, IReadOnlyList<OriginalMealItem> items)
    {
        Position = position;
        Name = content.Name;
        StartTime = content.StartTime;
        EndTime = content.EndTime;
        _items.Clear();
        _items.AddRange(items);
    }
```

`backend/src/Coaching.Domain/Plans/OriginalMealItem.cs` — thêm ở cuối lớp:
```csharp
    /// <summary>@ADR-f06b-phien-ban-giao-an-002: món gốc theo bản chụp — dùng lại <paramref name="existing"/> hoặc tạo mới với <paramref name="id"/>.</summary>
    internal static OriginalMealItem Restore(OriginalMealItem? existing, Guid id, OriginalMealItemContent content, int position)
    {
        var row = existing ?? new OriginalMealItem(id);
        row.Position = position;
        row.FoodId = content.FoodId;
        row.Name = content.Snapshot.Name;
        row.FoodGroup = content.Snapshot.Group;
        row.Unit = content.Snapshot.Unit;
        row.Kcal = content.Snapshot.Nutrition?.Kcal;
        row.Carb = content.Snapshot.Nutrition?.Carb;
        row.Fat = content.Snapshot.Nutrition?.Fat;
        row.Protein = content.Snapshot.Nutrition?.Protein;
        row.QuantityValue = content.Quantity;
        return row;
    }
```

`backend/src/Coaching.Domain/Plans/PhaseSupplement.cs` — thêm ở cuối lớp:
```csharp
    /// <summary>@ADR-f06b-phien-ban-giao-an-002: thực phẩm bổ sung theo bản chụp — luôn Id mới (như ReplaceSupplements).</summary>
    internal static PhaseSupplement Restore(SupplementContent content, int position) => new(Guid.CreateVersion7())
    {
        Position = position,
        Name = content.Name,
        Dose = content.Dose,
        Group = content.Group,
        Timing = content.Timing,
    };
```

- [x] **Step 9: Sửa `Phase.cs` — phiên bản, bản chụp, bản làm việc, Bản 1**

Trong `backend/src/Coaching.Domain/Plans/Phase.cs`:

1. Ngay sau dòng `public IReadOnlyList<PhaseSupplement> Supplements => _supplements.OrderBy(s => s.Position).ToList();` thêm:
```csharp
    private readonly List<PhaseVersion> _versions = [];

    /// <summary>@ADR-f06b-phien-ban-giao-an-004: các phiên bản theo số bản; phase chưa từng chạy → rỗng (@BR-f06b-phien-ban-giao-an-022).</summary>
    public IReadOnlyList<PhaseVersion> Versions => _versions.OrderBy(v => v.Number).ToList();

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: bản đang áp dụng = bản Applied có ngày hiệu lực muộn nhất — bảng nội dung là nội dung bản này.</summary>
    public PhaseVersion? CurrentVersion => _versions.Where(v => v.Status == PhaseVersionStatus.Applied).MaxBy(v => v.EffectiveDate);

    /// <summary>@BR-f06b-phien-ban-giao-an-012: bản chờ hiệu lực (tối đa một).</summary>
    public PhaseVersion? PendingVersion => _versions.FirstOrDefault(v => v.Status == PhaseVersionStatus.Pending);
```

2. Thay chữ ký + thân cuối của `Publish` — chữ ký mới:
```csharp
    public PhaseTransition Publish(DateOnly today, bool programHasRunning, bool startToday, DateTimeOffset? now = null,
        Guid? actorUserId = null)
```
và thay hai dòng cuối (`Status = start <= today ? …;` + `return new PhaseTransition(from, Status, StartDate, null);`) bằng:
```csharp
        Status = start <= today ? PhaseStatus.Running : PhaseStatus.Scheduled;
        // @BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-022: chạy ngay → Bản 1 (người phát hành); Đã lên lịch → chưa có phiên bản
        if (Status == PhaseStatus.Running)
            StartVersioning(actorUserId, now ?? PhaseVersion.StartOfDay(today));
        return new PhaseTransition(from, Status, StartDate, null);
```

3. Thay chữ ký + thân cuối của `Activate` — chữ ký mới:
```csharp
    public PhaseTransition Activate(DateOnly today, DateOnly newStart, DateTimeOffset? now = null, Guid? actorUserId = null)
```
và thay ba dòng cuối (`StartDate = newStart;` `Status = PhaseStatus.Running;` `return …`) bằng:
```csharp
        StartDate = newStart;
        Status = PhaseStatus.Running;
        // @BR-f06b-phien-ban-giao-an-021: Bản 1 hiệu lực từ ngày bắt đầu thật; tự chạy → actor null (Hệ thống), kết thúc phase trước → coach
        StartVersioning(actorUserId, now ?? PhaseVersion.StartOfDay(today));
        return new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Running, StartDate, null);
```

4. Thêm khối sau ngay trước method `SessionOn`:
```csharp
    /// <summary>@ADR-f06b-phien-ban-giao-an-001: bản chụp nội dung hiện tại (trừ ngày bắt đầu, số tuần — @BR-f06b-phien-ban-giao-an-003).</summary>
    public PhaseContent CaptureContent() => new(
        Name, Goal, ScheduleNote, SessionsPerWeek,
        Sessions.Select(s => new SessionContent(s.Id, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday,
            s.Exercises.Select(e => new SessionExerciseContent(e.Id, e.ExerciseId, e.Snapshot, e.Dose, e.Note)).ToList())).ToList(),
        Meals.Select(m => new MealContent(m.Id, m.Name, m.Time?.Start, m.Time?.End, m.OriginalMealId,
            m.Items.Select(i => new MealItemContent(i.Id, i.FoodId, i.Snapshot, i.Quantity.Value, i.OriginalItemId)).ToList())).ToList(),
        OriginalMeals.Select(m => new OriginalMealContent(m.Id, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new OriginalMealItemContent(i.Id, i.FoodId, i.Snapshot, i.Quantity.Value)).ToList())).ToList(),
        Supplements.Select(s => new SupplementContent(s.Name, s.Dose, s.Group, s.Timing)).ToList(),
        Targets,
        CheckInMetrics);

    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-002: bảng nội dung := <paramref name="content"/> (áp dụng một phiên bản / dựng bản làm việc). Ghi thẳng collection,
    /// không qua EnsureEditable. Thực thể con cùng Id được dùng lại (EF cập nhật tại chỗ); Id bản chụp đang là dòng của cha khác nhận Id mới (EF không
    /// theo dõi được hai thực thể cùng khoá); buổi / dòng vắng mặt bị bỏ (FK cascade). Lineage bữa / món trỏ Id bữa / món gốc thật sau khi áp.
    /// </summary>
    internal void ApplyContent(PhaseContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Name = content.Name;
        Goal = content.Goal;
        ScheduleNote = content.ScheduleNote;
        SessionsPerWeek = content.SessionsPerWeek;

        var sessions = _sessions.ToDictionary(s => s.Id);
        var rowIds = _sessions.SelectMany(s => s.Exercises).Select(e => e.Id).ToHashSet();
        var nextSessions = new List<PhaseSession>(content.Sessions.Count);
        for (var i = 0; i < content.Sessions.Count; i++)
        {
            var source = content.Sessions[i];
            var session = sessions.GetValueOrDefault(source.Id) ?? PhaseSession.WithId(source.Id);
            var own = session.Exercises.ToDictionary(e => e.Id);
            var rows = source.Exercises
                .Select((row, j) => SessionExercise.Restore(own.GetValueOrDefault(row.Id), FreeId(row.Id, own.ContainsKey(row.Id), rowIds), row, j + 1))
                .ToList();
            session.Restore(source, i + 1, rows);
            nextSessions.Add(session);
        }
        _sessions.Clear();
        _sessions.AddRange(nextSessions);

        // thực đơn gốc trước — bảng ánh xạ Id gốc trong bản chụp → Id gốc thật cho lineage của thực đơn
        var originals = _originalMeals.ToDictionary(m => m.Id);
        var originalItemIds = _originalMeals.SelectMany(m => m.Items).Select(i => i.Id).ToHashSet();
        var mealLineage = new Dictionary<Guid, Guid>();
        var itemLineage = new Dictionary<Guid, Guid>();
        var nextOriginals = new List<OriginalMeal>(content.OriginalMeals.Count);
        for (var i = 0; i < content.OriginalMeals.Count; i++)
        {
            var source = content.OriginalMeals[i];
            var meal = originals.GetValueOrDefault(source.Id) ?? OriginalMeal.WithId(source.Id);
            mealLineage[source.Id] = meal.Id;
            var own = meal.Items.ToDictionary(x => x.Id);
            var items = new List<OriginalMealItem>(source.Items.Count);
            for (var j = 0; j < source.Items.Count; j++)
            {
                var item = source.Items[j];
                var restored = OriginalMealItem.Restore(own.GetValueOrDefault(item.Id),
                    FreeId(item.Id, own.ContainsKey(item.Id), originalItemIds), item, j + 1);
                itemLineage[item.Id] = restored.Id;
                items.Add(restored);
            }
            meal.Restore(source, i + 1, items);
            nextOriginals.Add(meal);
        }
        _originalMeals.Clear();
        _originalMeals.AddRange(nextOriginals);

        var meals = _meals.ToDictionary(m => m.Id);
        var itemIds = _meals.SelectMany(m => m.Items).Select(x => x.Id).ToHashSet();
        var nextMeals = new List<Meal>(content.Meals.Count);
        for (var i = 0; i < content.Meals.Count; i++)
        {
            var source = content.Meals[i];
            var meal = meals.GetValueOrDefault(source.Id) ?? Meal.WithId(source.Id);
            var own = meal.Items.ToDictionary(x => x.Id);
            var items = source.Items
                .Select((item, j) => MealItem.Restore(own.GetValueOrDefault(item.Id), FreeId(item.Id, own.ContainsKey(item.Id), itemIds), item,
                    j + 1, Lineage(item.OriginalItemId, itemLineage)))
                .ToList();
            meal.Restore(source, i + 1, Lineage(source.OriginalMealId, mealLineage), items);
            nextMeals.Add(meal);
        }
        _meals.Clear();
        _meals.AddRange(nextMeals);

        _supplements.Clear();
        _supplements.AddRange(content.Supplements.Select((s, i) => PhaseSupplement.Restore(s, i + 1)));
        Targets = content.Targets;
        CheckInMetrics = content.CheckInMetrics;
    }

    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-005: bản làm việc tạm (Nháp, không thuộc DbContext, không phiên bản) cùng Id, chương trình, học viên, ngày bắt đầu,
    /// số tuần, version với phase này; nội dung = <paramref name="content"/> (mặc định nội dung hiện tại), giữ Id dòng của bản chụp. Lệnh lưu áp lên bản
    /// này rồi chụp lại thành nội dung phiên bản — phase thật không đổi.
    /// </summary>
    public Phase CreateWorkingCopy(PhaseContent? content = null)
    {
        var copy = new Phase(Id)
        {
            ProgramId = ProgramId,
            CoachId = CoachId,
            StudentId = StudentId,
            StartDate = StartDate,
            Weeks = Weeks,
            Status = PhaseStatus.Draft,
            Version = Version,
            Name = Name,
        };
        copy.ApplyContent(content ?? CaptureContent());
        return copy;
    }

    /// <summary>
    /// @BR-f06b-phien-ban-giao-an-017 NFR-f06b-phien-ban-giao-an-001: NGUỒN DUY NHẤT của "phiên bản áp dụng cho ngày <paramref name="day"/>" — bản còn hiệu
    /// lực (Applied, và Pending khi phase chưa kết thúc) có ngày hiệu lực muộn nhất không sau ngày đó; ngày trước ngày bắt đầu / phase chưa có phiên bản
    /// → null. Phase đã Kết thúc chỉ xét bản Applied (bản chờ không bao giờ áp dụng — BR-016, BR-024).
    /// </summary>
    public PhaseVersion? VersionOn(DateOnly day)
    {
        if (day < StartDate)
            return null;
        return _versions
            .Where(v => v.Status == PhaseVersionStatus.Applied || (Status != PhaseStatus.Ended && v.Status == PhaseVersionStatus.Pending))
            .Where(v => v.EffectiveDate <= day)
            .MaxBy(v => v.EffectiveDate);
    }

    /// <summary>@BR-f06b-phien-ban-giao-an-025: nội dung bản mới nhất chưa bị huỷ (kể cả chờ / chưa áp dụng); chưa có phiên bản → nội dung hiện tại.</summary>
    public PhaseContent LatestContent() =>
        _versions.Where(v => v.Status != PhaseVersionStatus.Cancelled).MaxBy(v => v.Number)?.Content ?? CaptureContent();

    /// <summary>@BR-f06b-phien-ban-giao-an-021: Bản 1 = nội dung lúc chuyển sang Đang chạy, hiệu lực ngày bắt đầu, lý do "Phát hành ban đầu".</summary>
    private void StartVersioning(Guid? actorUserId, DateTimeOffset now)
    {
        if (_versions.Count > 0)
            return;
        _versions.Add(PhaseVersion.Create(Id, 1, StartDate, PhaseVersion.InitialReason, [PhaseVersion.InitialReason], CaptureContent(),
            PhaseVersionStatus.Applied, actorUserId, now));
    }

    private static Guid FreeId(Guid id, bool ownRow, ISet<Guid> taken) => ownRow || !taken.Contains(id) ? id : Guid.CreateVersion7();

    private static Guid? Lineage(Guid? id, IReadOnlyDictionary<Guid, Guid> map) =>
        id is { } key && map.TryGetValue(key, out var mapped) ? mapped : (Guid?)null;
```

- [x] **Step 10: Chạy Domain test — xanh**

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS toàn bộ (test F06a không đổi vì `now`/`actorUserId` tuỳ chọn).

- [x] **Step 11: Liquibase v0.10.0**

`database/changelog/v0.10.0/changelog.xml`:
```xml
<?xml version="1.0" encoding="UTF-8"?>
<!-- v0.10.0 = F06b phiên bản giáo án. Thêm changeset mới TRƯỚC changeset tag. -->
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <include file="0001-phase-versions.xml" relativeToChangelogFile="true"/>

  <changeSet id="v0.10.0-tag" author="duc.hm4@kiotviet.com">
    <tagDatabase tag="v0.10.0"/>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.10.0/0001-phase-versions.xml`:
```xml
<?xml version="1.0" encoding="UTF-8"?>
<databaseChangeLog
    xmlns="http://www.liquibase.org/xml/ns/dbchangelog"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:schemaLocation="http://www.liquibase.org/xml/ns/dbchangelog http://www.liquibase.org/xml/ns/dbchangelog/dbchangelog-4.33.xsd">
  <!-- @ADR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-004: bảng phiên bản, 2 filtered unique index, index cho worker -->
  <changeSet id="v0.10.0-0001-phase-versions" author="duc.hm4@kiotviet.com">
    <comment>F06b: phiên bản giáo án của phase — bản chụp JSON, tối đa một bản chờ, không hai bản còn hiệu lực cùng ngày</comment>
    <sqlFile path="scripts/0001-phase-versions.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO" stripComments="false"/>
    <rollback>
      <sqlFile path="rollback/0001-phase-versions.rollback.sql" relativeToChangelogFile="true" splitStatements="true" endDelimiter="\nGO"/>
    </rollback>
  </changeSet>
</databaseChangeLog>
```

`database/changelog/v0.10.0/scripts/0001-phase-versions.sql`:
```sql
-- v0.10.0-0001: phiên bản giáo án (F06b)
-- @ADR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-004: mỗi phiên bản lưu bản chụp JSON trọn nội dung (Content) và tóm tắt (Changes).
-- Phase Running có trước v0.10.0 (chỉ dữ liệu QA) KHÔNG được sinh Bản 1 ở đây (PO chốt không chuyển đổi dữ liệu) — lần tạo phiên bản đầu sinh
-- Bản 1 từ nội dung hiện tại (OQ-T3).
CREATE TABLE [PhaseVersions] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Number] int NOT NULL,
    [EffectiveDate] date NOT NULL,
    [Reason] nvarchar(500) NOT NULL,
    [Changes] nvarchar(max) NOT NULL,
    [Content] nvarchar(max) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [CreatedByUserId] uniqueidentifier NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [UpdatedAt] datetimeoffset NULL,
    CONSTRAINT [PK_PhaseVersions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseVersions_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [UX_PhaseVersions_PhaseId_Number] UNIQUE ([PhaseId], [Number])
);
GO
-- @BR-f06b-phien-ban-giao-an-011 NFR-f06b-phien-ban-giao-an-002: hai phiên bản còn hiệu lực của một phase không cùng ngày (lưới an toàn dưới khoá)
CREATE UNIQUE INDEX [UX_PhaseVersions_PhaseId_EffectiveDate] ON [PhaseVersions] ([PhaseId], [EffectiveDate]) WHERE [Status] IN ('Pending', 'Applied');
GO
-- @BR-f06b-phien-ban-giao-an-012 NFR-f06b-phien-ban-giao-an-002: tối đa một phiên bản chờ mỗi phase
CREATE UNIQUE INDEX [UX_PhaseVersions_PhaseId_Pending] ON [PhaseVersions] ([PhaseId]) WHERE [Status] = 'Pending';
GO
-- @ADR-f06b-phien-ban-giao-an-003: worker tìm phiên bản chờ tới hạn
CREATE INDEX [IX_PhaseVersions_Status_EffectiveDate] ON [PhaseVersions] ([Status], [EffectiveDate]) INCLUDE ([PhaseId]);
GO
```

`database/changelog/v0.10.0/rollback/0001-phase-versions.rollback.sql`:
```sql
-- Rollback v0.10.0-0001: bỏ bảng phiên bản (index và ràng buộc đi theo bảng)
DROP TABLE IF EXISTS [PhaseVersions];
GO
```

Trong `database/changelog/db.changelog-master.xml` thêm ngay sau dòng include `v0.9.0`:
```xml
  <include file="v0.10.0/changelog.xml" relativeToChangelogFile="true"/>
```

- [x] **Step 12: EF — `PhaseVersionConfiguration`, `PhaseConfiguration`, `IPhaseRepository`, `PhaseRepository`**

`backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseVersionConfiguration.cs`:
```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Coaching.Infrastructure.Persistence.Configurations;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-004: bảng PhaseVersions (Liquibase v0.10.0-0001 — index và ràng buộc do Liquibase
/// quản, không khai ở đây). Content (PhaseContent) và Changes (mảng chuỗi) lưu JSON: enum ghi tên, bỏ qua trường lạ, thiếu trường = mặc định — bản
/// chụp cũ vẫn đọc được khi cấu trúc phase thêm trường. Bản chụp bất biến (Domain chỉ thay cả đối tượng) nên so theo tham chiếu.
/// </summary>
internal sealed class PhaseVersionConfiguration : IEntityTypeConfiguration<PhaseVersion>
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    public void Configure(EntityTypeBuilder<PhaseVersion> builder)
    {
        builder.ToTable("PhaseVersions");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.PhaseId).IsRequired();
        builder.Property(v => v.Number).IsRequired();
        builder.Property(v => v.EffectiveDate).IsRequired();
        builder.Property(v => v.Reason).HasMaxLength(PhaseVersion.ReasonMaxLength).IsRequired();
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(v => v.CreatedByUserId);
        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.UpdatedAt);

        builder.Property(v => v.Content)
            .HasColumnType("nvarchar(max)")
            .IsRequired()
            .HasConversion(c => ToJson(c), json => FromJson<PhaseContent>(json),
                new ValueComparer<PhaseContent>((a, b) => ReferenceEquals(a, b), c => c.GetHashCode(), c => c));

        builder.Property(v => v.Changes)
            .HasColumnType("nvarchar(max)")
            .IsRequired()
            .HasConversion(c => ToJson(c), json => FromJson<List<string>>(json),
                new ValueComparer<IReadOnlyList<string>>((a, b) => ReferenceEquals(a, b), c => c.GetHashCode(), c => c));
    }

    internal static string ToJson<T>(T value) => JsonSerializer.Serialize(value, Json);

    internal static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;
}
```

Trong `backend/src/Coaching.Infrastructure/Persistence/Configurations/PhaseConfiguration.cs`, ngay trước dòng `builder.Ignore(p => p.DomainEvents);` thêm:
```csharp
        // @ADR-f06b-phien-ban-giao-an-004: phiên bản là entity con (bảng PhaseVersions, FK PhaseId, xoá theo phase)
        builder.HasMany(p => p.Versions).WithOne().HasForeignKey(v => v.PhaseId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Versions).UsePropertyAccessMode(PropertyAccessMode.Field); // field _versions
        builder.Ignore(p => p.CurrentVersion);
        builder.Ignore(p => p.PendingVersion);
```

Trong `backend/src/Coaching.Domain/Plans/IPhaseRepository.cs`, ngay trước `void Add(Phase p);` thêm:
```csharp
    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-001: nạp phần nội dung CHƯA nạp của một phase đang được theo dõi (buổi + bài, bữa + món, thực đơn gốc, bổ sung, phiên
    /// bản) — phase chỉ nạp dòng Phases (ListInProgramForUpdateAsync) cần trọn nội dung trước khi chụp Bản 1 hoặc áp phiên bản. Phần đã nạp không nạp lại
    /// (không đè thay đổi chưa lưu).
    /// </summary>
    Task LoadContentAsync(Phase phase, CancellationToken ct = default);
```

Trong `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`:
1. Trong `GetAsync`, thêm `.Include(p => p.Versions) // @ADR-f06b-phien-ban-giao-an-004` ngay sau `.Include(p => p.Supplements)`.
2. Trong `Forget`, thêm `.. phase.Versions,` ngay trước `.. phase.Supplements, phase,` (danh sách `graph`).
3. Thêm method sau ngay trước `public void Add(Phase p)`:
```csharp
    // @ADR-f06b-phien-ban-giao-an-001: phần đã nạp bằng Include (IsLoaded) bỏ qua — không nạp đè thay đổi chưa lưu
    public async Task LoadContentAsync(Phase phase, CancellationToken ct = default)
    {
        var entry = db.Entry(phase);
        var sessions = entry.Collection(p => p.Sessions);
        if (!sessions.IsLoaded)
        {
            await sessions.Query().Include(s => s.Exercises).LoadAsync(ct);
            sessions.IsLoaded = true;
        }
        var meals = entry.Collection(p => p.Meals);
        if (!meals.IsLoaded)
        {
            await meals.Query().Include(m => m.Items).LoadAsync(ct);
            meals.IsLoaded = true;
        }
        var originals = entry.Collection(p => p.OriginalMeals);
        if (!originals.IsLoaded)
        {
            await originals.Query().Include(m => m.Items).LoadAsync(ct);
            originals.IsLoaded = true;
        }
        var supplements = entry.Collection(p => p.Supplements);
        if (!supplements.IsLoaded)
            await supplements.LoadAsync(ct);
        var versions = entry.Collection(p => p.Versions);
        if (!versions.IsLoaded)
            await versions.LoadAsync(ct);
    }
```

- [x] **Step 13: Sửa fake repository trong Application.Tests để biên dịch**

`backend/tests/Coaching.Application.Tests/Plans/PlanFakes.cs` — trong `FakePhaseRepository` thêm:
```csharp
    // F06b: phase trong bộ nhớ đã đủ nội dung
    public Task LoadContentAsync(Phase phase, CancellationToken ct = default) => Task.CompletedTask;
```
`backend/tests/Coaching.Application.Tests/Plans/PhaseActivationTests.cs` — trong `LifecyclePhaseRepository` thêm:
```csharp
    /// <summary>F06b: Id phase đã gọi LoadContentAsync (phase trong bộ nhớ đã đủ nội dung — chỉ ghi lại).</summary>
    public List<Guid> Loaded { get; } = [];

    public Task LoadContentAsync(Phase phase, CancellationToken ct = default)
    {
        Loaded.Add(phase.Id);
        return Task.CompletedTask;
    }
```

- [x] **Step 14: Application test Bản 1 qua handler (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/PhaseFirstVersionHandlerTests.cs`:
```csharp
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PhaseFirstVersionHandlerTests
{
    private const string AnyVersion = "AQ==";

    // @BR-f06b-phien-ban-giao-an-021: phát hành chạy ngay → Bản 1 do coach đang đăng nhập, thời điểm = đồng hồ hệ thống
    [Fact]
    public async Task BR021_Publish_records_version_1_by_the_coach()
    {
        var (currentCoach, coachId) = PlanFakes.CurrentCoach();
        var coach = (await currentCoach.GetAsync())!;
        var students = new FakeStudentRepository();
        var student = PlanFakes.Student(coachId);
        students.Students.Add(student);
        var phases = new FakePhaseRepository();
        var unitOfWork = new FakeUnitOfWork();
        var audit = new FakeAuditLog();
        var clock = new FakeClock(new DateOnly(2026, 11, 23));
        var phase = PlanFakes.PublishablePhase(coachId, Guid.NewGuid(), student.Id, new DateOnly(2026, 11, 10));
        phases.Phases.Add(phase);
        phases.InProgram.Add(phase);
        var handler = new PublishPhaseHandler(currentCoach, students, phases, new FakeExerciseRepository(), audit, clock, unitOfWork,
            new PhaseActivation(clock, unitOfWork, new FakeProgramRepository(), students, phases, audit));

        var result = await handler.HandleAsync(phase.Id, new PublishPhaseCommand(AnyVersion, null));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var v1 = Assert.Single(phase.Versions);
        Assert.Equal((coach.UserId, clock.UtcNow, new DateOnly(2026, 11, 10)), (v1.CreatedByUserId!.Value, v1.CreatedAt, v1.EffectiveDate));
    }

    // @BR-f06b-phien-ban-giao-an-021 @ADR-f06b-phien-ban-giao-an-001: tự chạy nạp trọn nội dung phase rồi mới sinh Bản 1 (Hệ thống)
    [Fact]
    public async Task BR021_Activation_loads_content_then_records_version_1_as_system()
    {
        var coachId = Guid.NewGuid();
        var students = new FakeStudentRepository();
        var student = PlanFakes.Student(coachId);
        students.Students.Add(student);
        var program = Program.Create(coachId, student.Id);
        var programs = new FakeProgramRepository();
        programs.Programs.Add(program);
        var phases = new LifecyclePhaseRepository();
        var phase3 = LifecyclePhases.Scheduled(program, "Phase 3", new DateOnly(2026, 12, 8));
        phases.Program.Add(phase3);
        var activation = new PhaseActivation(new FakeClock(new DateOnly(2026, 12, 8)), new FakeUnitOfWork(), programs, students, phases,
            new FakeAuditLog());

        Assert.True(await activation.RunAsync(program.Id));

        Assert.Contains(phase3.Id, phases.Loaded);
        var v1 = Assert.Single(phase3.Versions);
        Assert.Equal((new DateOnly(2026, 12, 8), (Guid?)null), (v1.EffectiveDate, v1.CreatedByUserId));
    }

    // @BR-f06b-phien-ban-giao-an-021: kết thúc phase + phase kế tiếp giữ ngày hẹn → Bản 1 của phase kế tiếp hiệu lực ngày hẹn, do coach
    [Fact]
    public async Task BR021_Ending_gives_the_next_phase_version_1_from_its_scheduled_date()
    {
        var (currentCoach, coachId) = PlanFakes.CurrentCoach();
        var coach = (await currentCoach.GetAsync())!;
        var students = new FakeStudentRepository();
        var student = PlanFakes.Student(coachId);
        students.Students.Add(student);
        var program = Program.Create(coachId, student.Id);
        var phases = new LifecyclePhaseRepository();
        var phase2 = LifecyclePhases.Running(program, "Phase 2", new DateOnly(2026, 11, 10));
        var phase3 = LifecyclePhases.Scheduled(program, "Phase 3", new DateOnly(2026, 12, 8));
        phases.Program.AddRange([phase2, phase3]);

        var result = await new EndPhaseHandler(currentCoach, students, phases, new FakeUnitOfWork(), new FakeAuditLog(),
                new FakeClock(new DateOnly(2026, 12, 10)))
            .HandleAsync(phase2.Id, new EndPhaseCommand(AnyVersion, EndPhaseHandler.NextStartScheduled));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Contains(phase3.Id, phases.Loaded);
        var v1 = Assert.Single(phase3.Versions);
        Assert.Equal((new DateOnly(2026, 12, 8), (Guid?)coach.UserId), (v1.EffectiveDate, v1.CreatedByUserId));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~PhaseFirstVersionHandlerTests"`
Expected: FAIL — test 1: `CreatedByUserId` null (handler chưa truyền actor); test 2, 3: `Loaded` rỗng.

- [x] **Step 15: Application — truyền thời điểm / người thực hiện, nạp nội dung trước khi tự chạy**

`backend/src/Coaching.Application/Plans/PhaseActivation.cs`:
1. Trong `ActivateDue`, thay `var transition = next.Activate(today, next.StartDate); // tự chuyển giữ ngày đã hẹn` bằng:
```csharp
        // tự chuyển giữ ngày đã hẹn; @BR-f06b-phien-ban-giao-an-021: Bản 1 do Hệ thống, thời điểm theo đồng hồ hệ thống
        var transition = next.Activate(today, next.StartDate, clock.UtcNow);
```
2. Thêm ngay sau method `ActivateDue`:
```csharp
    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-021: như <see cref="ActivateDue"/>, nạp trọn nội dung phase sắp chạy trước (danh sách
    /// sau khoá chỉ có dòng Phases) để Bản 1 chụp đúng nội dung lúc chuyển. Lệnh ghi và RunAsync dùng method này.
    /// </summary>
    public async Task<Phase?> ActivateDueAsync(IReadOnlyList<Phase> programPhases, DateOnly today, CoachingStatus coachingStatus,
        CancellationToken ct = default)
    {
        if (coachingStatus == CoachingStatus.Ended || PhaseSchedule.NextToActivate(programPhases, today) is not { } next)
            return null;
        await phases.LoadContentAsync(next, ct);
        return ActivateDue(programPhases, today, coachingStatus);
    }

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-005: đọc một phase — phase Đã lên lịch đã tới hẹn thì tính lại tự chuyển cho cả chương trình rồi nạp lại bằng
    /// <paramref name="reload"/> (Task 4 thêm: phase Đang chạy có bản chờ tới hạn). Không tới hạn → trả chính phase đã nạp.
    /// </summary>
    public async Task<Phase?> CatchUpAsync(Phase phase, Func<CancellationToken, Task<Phase?>> reload, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(reload);
        if (!(phase.Status == PhaseStatus.Scheduled && phase.StartDate <= clock.Today))
            return phase;
        await RunAsync(phase.ProgramId, ct);
        return await reload(ct);
    }
```
3. Trong `RunAsync`, thay `if (ActivateDue(programPhases, clock.Today, student.CoachingStatus) is null)` bằng:
```csharp
                if (await ActivateDueAsync(programPhases, clock.Today, student.CoachingStatus, token) is null)
```

`backend/src/Coaching.Application/Plans/Queries/GetPhase.cs` — thay toàn bộ lớp bằng:
```csharp
public sealed class GetPhaseHandler(CurrentCoach currentCoach, IPhaseRepository phases, PhaseActivation activation)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f05a-phase-buoi-tap-002: phase của coach khác coi như không tồn tại
        if (await phases.GetAsync(id, coach.Id, ct) is not { } loaded)
            return PhaseErrors.NotFound;

        // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-005: tới hẹn → tính lại tự chuyển cho cả chương trình rồi nạp lại
        // (GetAsync bỏ theo dõi bản cũ — ADR-f05c-nhan-ban-phase-006)
        if (await activation.CatchUpAsync(loaded, token => phases.GetAsync(id, coach.Id, token), ct) is not { } phase)
            return PhaseErrors.NotFound;

        return PhaseDetailDto.From(phase);
    }
}
```
(xoá `using Coaching.Application.Abstractions;` nếu không còn dùng.)

`backend/src/Coaching.Application/Plans/Commands/PublishPhase.cs`:
1. Trong `HandleAsync`, thay lời gọi cuối bằng:
```csharp
        return await unitOfWork.ExecuteInTransactionAsync(
            token => PublishAsync(coach.Id, coach.UserId, id, version, command.StartToday == true, token), ct);
```
2. Chữ ký `PublishAsync` thành `private async Task<Result<PhaseDetailDto>> PublishAsync(Guid coachId, Guid actorUserId, Guid id, byte[] version, bool startToday, CancellationToken ct)`.
3. Thay `activation.ActivateDue(programPhases, today, student.CoachingStatus);` bằng `await activation.ActivateDueAsync(programPhases, today, student.CoachingStatus, ct);`.
4. Thay `var transition = PhaseLifecycle.Try(() => phase.Publish(today, hasRunning, startToday));` bằng:
```csharp
        // @BR-f06b-phien-ban-giao-an-021: chạy ngay → Bản 1 do coach phát hành, thời điểm theo đồng hồ hệ thống
        var transition = PhaseLifecycle.Try(() => phase.Publish(today, hasRunning, startToday, clock.UtcNow, actorUserId));
```

`backend/src/Coaching.Application/Plans/Commands/SavePhase.cs` — thay `activation.ActivateDue(programPhases, clock.Today, student.CoachingStatus);` bằng `await activation.ActivateDueAsync(programPhases, clock.Today, student.CoachingStatus, ct);`.

`backend/src/Coaching.Application/Plans/Commands/EndPhase.cs` — trong khối `if (student.CoachingStatus != CoachingStatus.Ended && PhaseSchedule.NextToActivate(programPhases, today) is { } next)`:
1. Dòng đầu khối thêm:
```csharp
                    // @BR-f06b-phien-ban-giao-an-021: Bản 1 chụp trọn nội dung phase kế tiếp (danh sách sau khoá chỉ có dòng Phases)
                    await phases.LoadContentAsync(next, token);
```
2. Thay `started = (next, next.Activate(today, start), clash?.Name);` bằng `started = (next, next.Activate(today, start, clock.UtcNow, coach.UserId), clash?.Name);`.

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS toàn bộ (gồm `PhaseFirstVersionHandlerTests` và test F06a).

- [x] **Step 16: Application — DTO phiên bản, 3 query đọc, lỗi mới**

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — thêm ngay sau `NotFound`:
```csharp
    // @BR-f06b-phien-ban-giao-an-013 … 015 NFR-f06b-phien-ban-giao-an-003: phiên bản không thuộc phase (phase của coach khác đã là phase.not_found)
    public static readonly Error VersionNotFound =
        new("phase.version_not_found", "Không tìm thấy phiên bản.", ErrorKind.NotFound);

    // @BR-f06b-phien-ban-giao-an-017: GET …/content cần ?date=yyyy-MM-dd
    public static readonly Error DateRequired = new("phase.date_required", "Chọn ngày cần xem.");
```

`backend/src/Coaching.Application/Plans/PhaseVersionDtos.cs`:
```csharp
using Coaching.Domain.Coaches;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>@ADR-f06b-phien-ban-giao-an-004: trạng thái phiên bản trên API ("superseded" = Applied nhưng không còn là bản đang áp dụng).</summary>
public static class PhaseVersionStatuses
{
    public const string Pending = "pending";
    public const string Applied = "applied";
    public const string Superseded = "superseded";
    public const string Cancelled = "cancelled";
    public const string NotApplied = "notApplied";
}

/// <summary>
/// @BR-f06b-phien-ban-giao-an-019 @BR-f06b-phien-ban-giao-an-021: một dòng danh sách phiên bản. <see cref="CreatedBy"/> = tên hiển thị coach, hoặc
/// "Hệ thống" (Bản 1 khi tự chạy); <see cref="CreatedAt"/> theo giờ Việt Nam (+07:00). Không có email.
/// </summary>
public sealed record PhaseVersionDto(
    Guid Id,
    int Number,
    DateOnly EffectiveDate,
    string Reason,
    IReadOnlyList<string> Changes,
    string Status,
    string CreatedBy,
    DateTimeOffset CreatedAt)
{
    /// <summary>Mới → cũ.</summary>
    public static IReadOnlyList<PhaseVersionDto> ListFrom(Phase phase, Func<Guid?, string> actorName,
        Func<DateTimeOffset, DateTimeOffset> toVietnam)
    {
        var current = phase.CurrentVersion;
        return phase.Versions.OrderByDescending(v => v.Number).Select(v => From(v, current, actorName, toVietnam)).ToList();
    }

    public static PhaseVersionDto From(PhaseVersion v, PhaseVersion? current, Func<Guid?, string> actorName,
        Func<DateTimeOffset, DateTimeOffset> toVietnam) =>
        new(v.Id, v.Number, v.EffectiveDate, v.Reason, v.Changes, StatusOf(v, current), actorName(v.CreatedByUserId), toVietnam(v.CreatedAt));

    private static string StatusOf(PhaseVersion v, PhaseVersion? current) => v.Status switch
    {
        PhaseVersionStatus.Pending => PhaseVersionStatuses.Pending,
        PhaseVersionStatus.Cancelled => PhaseVersionStatuses.Cancelled,
        PhaseVersionStatus.NotApplied => PhaseVersionStatuses.NotApplied,
        _ => current is not null && current.Id == v.Id ? PhaseVersionStatuses.Applied : PhaseVersionStatuses.Superseded,
    };
}

/// <summary>GET …/versions/{versionId}: meta + nội dung bản chụp dựng thành PhaseDetailDto (editor nạp bản chờ).</summary>
public sealed record PhaseVersionDetailDto(PhaseVersionDto Version, PhaseDetailDto Phase);

/// <summary>@BR-f06b-phien-ban-giao-an-017 @BR-f06b-phien-ban-giao-an-023: nội dung phase tại một ngày; Phase null = ngày không có bản áp dụng.</summary>
public sealed record PhaseContentOnDto(DateOnly Date, int? VersionNumber, PhaseDetailDto? Phase);

internal static class PhaseVersionViews
{
    /// <summary>@ADR-f06b-phien-ban-giao-an-001: PhaseDetailDto của bản chụp — dựng trên bản làm việc, giữ trạng thái / ngày kết thúc thật của phase.</summary>
    public static PhaseDetailDto FromContent(Phase phase, PhaseContent content) =>
        PhaseDetailDto.From(phase.CreateWorkingCopy(content)) with { Status = phase.Status.ToString(), EndedOn = phase.EndedOn };
}

internal static class PhaseVersionActors
{
    /// <summary>Tên người tạo phiên bản: coach đang đăng nhập, coach khác (tra theo UserId), null → "Hệ thống".</summary>
    public static async Task<Func<Guid?, string>> ResolveAsync(Phase phase, Coach current, ICoachRepository coaches, CancellationToken ct)
    {
        var names = new Dictionary<Guid, string> { [current.UserId] = current.DisplayName };
        foreach (var userId in phase.Versions.Select(v => v.CreatedByUserId).OfType<Guid>().Distinct())
        {
            if (!names.ContainsKey(userId) && await coaches.GetByUserIdAsync(userId, ct) is { } other)
                names[userId] = other.DisplayName;
        }
        return userId => userId is { } id ? names.GetValueOrDefault(id, string.Empty) : PhaseAudit.SystemActorName;
    }
}
```

`backend/src/Coaching.Application/Plans/Queries/ListPhaseVersions.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Coaches;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>@BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-022: các phiên bản của phase, mới → cũ (NFR-f06b-phien-ban-giao-an-003: lọc coach).</summary>
public sealed class ListPhaseVersionsHandler(CurrentCoach currentCoach, ICoachRepository coaches, IPhaseRepository phases,
    PhaseActivation activation, IClock clock)
{
    public async Task<Result<IReadOnlyList<PhaseVersionDto>>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } loaded)
            return PhaseErrors.NotFound;
        if (await activation.CatchUpAsync(loaded, token => phases.GetAsync(id, coach.Id, token), ct) is not { } phase)
            return PhaseErrors.NotFound;

        var names = await PhaseVersionActors.ResolveAsync(phase, coach, coaches, ct);
        return Result<IReadOnlyList<PhaseVersionDto>>.Success(PhaseVersionDto.ListFrom(phase, names, clock.ToVietnamTime));
    }
}
```

`backend/src/Coaching.Application/Plans/Queries/GetPhaseVersion.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Coaches;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>@ADR-f06b-phien-ban-giao-an-001: một phiên bản + nội dung bản chụp (editor nạp bản chờ — ADR-f06b-phien-ban-giao-an-007).</summary>
public sealed class GetPhaseVersionHandler(CurrentCoach currentCoach, ICoachRepository coaches, IPhaseRepository phases,
    PhaseActivation activation, IClock clock)
{
    public async Task<Result<PhaseVersionDetailDto>> HandleAsync(Guid id, Guid versionId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } loaded)
            return PhaseErrors.NotFound;
        if (await activation.CatchUpAsync(loaded, token => phases.GetAsync(id, coach.Id, token), ct) is not { } phase)
            return PhaseErrors.NotFound;
        if (phase.Versions.FirstOrDefault(v => v.Id == versionId) is not { } version)
            return PhaseErrors.VersionNotFound;

        var names = await PhaseVersionActors.ResolveAsync(phase, coach, coaches, ct);
        return new PhaseVersionDetailDto(PhaseVersionDto.From(version, phase.CurrentVersion, names, clock.ToVietnamTime),
            PhaseVersionViews.FromContent(phase, version.Content));
    }
}
```

`backend/src/Coaching.Application/Plans/Queries/GetPhaseContentOn.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @BR-f06b-phien-ban-giao-an-017 @BR-f06b-phien-ban-giao-an-023 NFR-f06b-phien-ban-giao-an-001: nội dung phase tại ngày <c>date</c> — phiên bản áp dụng
/// lấy từ nguồn duy nhất Phase.VersionOn (F11/F12 dùng lại). Phase chưa từng chạy (hoặc chạy từ trước F06b — OQ-T3): nội dung hiện tại, không số bản.
/// </summary>
public sealed class GetPhaseContentOnHandler(CurrentCoach currentCoach, IPhaseRepository phases, PhaseActivation activation)
{
    public async Task<Result<PhaseContentOnDto>> HandleAsync(Guid id, DateOnly? date, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (date is not { } day)
            return PhaseErrors.DateRequired;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } loaded)
            return PhaseErrors.NotFound;
        if (await activation.CatchUpAsync(loaded, token => phases.GetAsync(id, coach.Id, token), ct) is not { } phase)
            return PhaseErrors.NotFound;

        if (phase.Versions.Count == 0)
            return new PhaseContentOnDto(day, null,
                phase.Status is PhaseStatus.Running or PhaseStatus.Ended && day < phase.StartDate ? null : PhaseDetailDto.From(phase));

        return phase.VersionOn(day) is { } version
            ? new PhaseContentOnDto(day, version.Number, PhaseVersionViews.FromContent(phase, version.Content))
            : new PhaseContentOnDto(day, null, null);
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — ngay sau `services.AddScoped<GetPhaseHistoryHandler>();` thêm:
```csharp
        services.AddScoped<ListPhaseVersionsHandler>(); // @BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-022
        services.AddScoped<GetPhaseVersionHandler>(); // @ADR-f06b-phien-ban-giao-an-001
        services.AddScoped<GetPhaseContentOnHandler>(); // @BR-f06b-phien-ban-giao-an-017 NFR-f06b-phien-ban-giao-an-001
```

- [x] **Step 17: Api — 3 endpoint đọc**

Trong `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`, thêm ngay sau action `History`:
```csharp
    // @BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-022: các phiên bản của phase, mới → cũ (AdminOnly — NFR-f06b-phien-ban-giao-an-003)
    [HttpGet("{id:guid}/versions")]
    [ProducesResponseType<IReadOnlyList<PhaseVersionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Versions(Guid id, [FromServices] ListPhaseVersionsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    // @ADR-f06b-phien-ban-giao-an-001: một phiên bản + nội dung bản chụp (editor nạp bản chờ)
    [HttpGet("{id:guid}/versions/{versionId:guid}")]
    [ProducesResponseType<PhaseVersionDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Version(Guid id, Guid versionId, [FromServices] GetPhaseVersionHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, versionId, cancellationToken)).ToActionResult(this);

    // @BR-f06b-phien-ban-giao-an-017 @BR-f06b-phien-ban-giao-an-023 NFR-f06b-phien-ban-giao-an-001: nội dung phase tại ngày (?date=yyyy-MM-dd)
    [HttpGet("{id:guid}/content")]
    [ProducesResponseType<PhaseContentOnDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ContentOn(Guid id, [FromQuery] DateOnly? date, [FromServices] GetPhaseContentOnHandler handler,
        CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, date, cancellationToken)).ToActionResult(this);
```

Run: `dotnet build backend/Coaching.slnx`
Expected: Build succeeded, 0 warning.

- [x] **Step 18: Integration test — schema, Bản 1, đọc (đỏ trước khi DB có v0.10.0 thì đã có ở Step 11; chạy để xác nhận)**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionRequests.cs`:
```csharp
using System.Globalization;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F06b: lời gọi phiên bản (Task 2: đọc; Task 3 thêm tạo; Task 4 thêm sửa, huỷ).</summary>
internal static class PhaseVersionRequests
{
    public static string VersionsUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/versions";

    public static string VersionUrl(Guid id, Guid versionId) => $"{VersionsUrl(id)}/{versionId}";

    public static string ContentUrl(Guid id, DateOnly date) =>
        $"{PhaseRequests.PhaseUrl(id)}/content?date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

    /// <summary>Học viên mới + phase Đang chạy từ <paramref name="start"/> (phát hành thật → Bản 1): 1 buổi/tuần "Full body", 1 bài 3 set.</summary>
    public static async Task<PhaseDetailDto> RunningAsync(HttpClient admin, DateOnly start, int weeks = 2)
    {
        var student = await StudentRequests.CreateAsync(admin, "Học viên Phiên bản");
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, start, weeks);
        var running = await PhaseLifecycleRequests.PublishOkAsync(admin, draft);
        Assert.Equal("Running", running.Status);
        return running;
    }

    public static async Task<List<PhaseVersionDto>> ListAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<List<PhaseVersionDto>>(VersionsUrl(id)))!;

    public static async Task<PhaseVersionDetailDto> DetailAsync(HttpClient client, Guid id, Guid versionId) =>
        (await client.GetFromJsonAsync<PhaseVersionDetailDto>(VersionUrl(id, versionId)))!;

    public static async Task<PhaseContentOnDto> ContentOnAsync(HttpClient client, Guid id, DateOnly date) =>
        (await client.GetFromJsonAsync<PhaseContentOnDto>(ContentUrl(id, date)))!;
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionSchemaTests.cs`:
```csharp
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseVersionSchemaTests(ApiFactory factory)
{
    // @ADR-f06b-phien-ban-giao-an-004 @ADR-f06b-phien-ban-giao-an-001: changeset v0.10.0-0001 tạo PhaseVersions, 2 filtered unique index (BR-011,
    // BR-012), index cho worker, FK xoá theo phase
    [Fact]
    public async Task ADR004_Changelog_v0_10_0_creates_phase_versions()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.10.0-0001-phase-versions"}")
            .SingleAsync());
        Assert.Equal(
            new[] { "Changes", "Content", "CreatedAt", "CreatedByUserId", "EffectiveDate", "Id", "Number", "PhaseId", "Reason", "Status", "UpdatedAt" },
            (await db.Database
                .SqlQuery<string>($"SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {"PhaseVersions"}")
                .ToListAsync()).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(
            new[]
            {
                "IX_PhaseVersions_Status_EffectiveDate:0:0", "PK_PhaseVersions:1:0", "UX_PhaseVersions_PhaseId_EffectiveDate:1:1",
                "UX_PhaseVersions_PhaseId_Number:1:0", "UX_PhaseVersions_PhaseId_Pending:1:1",
            },
            (await db.Database.SqlQuery<string>(
                    $"SELECT CONCAT([name] COLLATE DATABASE_DEFAULT, ':', [is_unique], ':', [has_filter]) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'PhaseVersions') AND [name] IS NOT NULL")
                .ToListAsync()).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal("FK_PhaseVersions_Phases_PhaseId:CASCADE", await db.Database.SqlQuery<string>(
                $"SELECT CONCAT([name] COLLATE DATABASE_DEFAULT, ':', [delete_referential_action_desc] COLLATE DATABASE_DEFAULT) AS [Value] FROM sys.foreign_keys WHERE [parent_object_id] = OBJECT_ID(N'PhaseVersions')")
            .SingleAsync());
    }
}
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionReadApiTests.cs`:
```csharp
using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseVersionReadApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private async Task MoveStartAsync(Guid phaseId, DateOnly start)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [StartDate] = {start.ToDateTime(TimeOnly.MinValue)} WHERE [Id] = {phaseId}");
    }

    // @BR-f06b-phien-ban-giao-an-021: phát hành chạy ngay → đúng Bản 1 đang áp dụng, hiệu lực ngày bắt đầu, lý do / tóm tắt "Phát hành ban đầu", của coach
    [Fact]
    public async Task BR021_Publishing_a_phase_that_runs_now_gives_version_1()
    {
        var admin = await factory.AdminClientAsync();
        var start = Today.AddDays(-3);
        var phase = await PhaseVersionRequests.RunningAsync(admin, start);

        var v1 = Assert.Single(await PhaseVersionRequests.ListAsync(admin, phase.Id));

        Assert.Equal((1, start, "Phát hành ban đầu", PhaseVersionStatuses.Applied), (v1.Number, v1.EffectiveDate, v1.Reason, v1.Status));
        Assert.Equal(new[] { "Phát hành ban đầu" }, v1.Changes);
        Assert.False(string.IsNullOrEmpty(v1.CreatedBy));
        Assert.NotEqual(PhaseAudit.SystemActorName, v1.CreatedBy);
        Assert.Equal(TimeSpan.FromHours(7), v1.CreatedAt.Offset);
    }

    // @BR-f06b-phien-ban-giao-an-022: phase Nháp và Đã lên lịch không có phiên bản nào
    [Fact]
    public async Task BR022_Draft_and_scheduled_phases_have_no_version()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Chưa chạy");
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(10));
        Assert.Empty(await PhaseVersionRequests.ListAsync(admin, draft.Id));

        var scheduled = await PhaseLifecycleRequests.PublishOkAsync(admin, draft);

        Assert.Equal("Scheduled", scheduled.Status);
        Assert.Empty(await PhaseVersionRequests.ListAsync(admin, scheduled.Id));
    }

    // @BR-f06b-phien-ban-giao-an-021: phase Đã lên lịch tới hẹn → mở phase (tự chuyển khi đọc) → Bản 1 của Hệ thống, hiệu lực ngày bắt đầu
    [Fact]
    public async Task BR021_Activation_on_read_gives_version_1_by_the_system()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Tự chạy");
        var scheduled = await PhaseLifecycleRequests.PublishOkAsync(admin,
            await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(7)));
        await MoveStartAsync(scheduled.Id, Today);

        var opened = await PhaseRequests.GetAsync(admin, scheduled.Id);

        Assert.Equal("Running", opened.Status);
        var v1 = Assert.Single(await PhaseVersionRequests.ListAsync(admin, scheduled.Id));
        Assert.Equal((Today, PhaseAudit.SystemActorName), (v1.EffectiveDate, v1.CreatedBy));
    }

    // @BR-f06b-phien-ban-giao-an-017: trước ngày bắt đầu không có bản áp dụng; từ ngày bắt đầu là Bản 1. @ADR-f06b-phien-ban-giao-an-001: bản chụp
    // đi qua DB (JSON) rồi dựng lại ra đúng nội dung phase lúc chạy
    [Fact]
    public async Task BR017_Content_on_a_date_uses_version_1_from_the_start_date()
    {
        var admin = await factory.AdminClientAsync();
        var start = Today.AddDays(-3);
        var phase = await PhaseVersionRequests.RunningAsync(admin, start);

        var before = await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, start.AddDays(-1));
        var onStart = await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, start);
        var v1 = Assert.Single(await PhaseVersionRequests.ListAsync(admin, phase.Id));
        var detail = await PhaseVersionRequests.DetailAsync(admin, phase.Id, v1.Id);

        Assert.Null(before.VersionNumber);
        Assert.Null(before.Phase);
        Assert.Equal(1, onStart.VersionNumber);
        Assert.Equal((phase.Name, "Running", phase.Version), (detail.Phase.Name, detail.Phase.Status, detail.Phase.Version));
        Assert.Equal(JsonSerializer.Serialize(phase.Sessions), JsonSerializer.Serialize(detail.Phase.Sessions));
        Assert.Equal(JsonSerializer.Serialize(phase.Menu), JsonSerializer.Serialize(detail.Phase.Menu));
        Assert.Equal(JsonSerializer.Serialize(phase.Sessions), JsonSerializer.Serialize(onStart.Phase!.Sessions));
    }

    // NFR-f06b-phien-ban-giao-an-003 (Task 3 sở hữu): phase của coach khác → 404; học viên → 403; phiên bản lạ → 404 phase.version_not_found
    [Fact]
    public async Task NFR003_Versions_are_only_visible_to_the_owning_coach()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.NotFound, (await otherCoach.GetAsync(PhaseVersionRequests.VersionsUrl(phase.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync(PhaseVersionRequests.VersionsUrl(phase.Id))).StatusCode);
        await PhaseRequests.AssertProblemAsync(await admin.GetAsync(PhaseVersionRequests.VersionUrl(phase.Id, Guid.NewGuid())),
            HttpStatusCode.NotFound, "phase.version_not_found");
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseVersionSchemaTests|FullyQualifiedName~PhaseVersionReadApiTests"`
Expected: PASS (6 test). Sau đó chạy cả project: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj` → PASS (test F05/F06a không đổi).

- [x] **Step 19: Acceptance — đồng hồ tua lùi, `PhaseVersionApi`, `PhaseVersionSteps`**

`backend/tests/Coaching.Acceptance/Support/AcceptanceContext.cs`:
1. Đổi `public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));` thành `public FakeTimeProvider Clock { get; private set; } = new(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));`.
2. Thêm ngay sau method `TryStart`:
```csharp
    /// <summary>
    /// F06b: tua LÙI đồng hồ — FakeTimeProvider không lùi được nên thay đồng hồ mới tại <paramref name="instant"/> rồi dựng lại host trên cùng database
    /// (dữ liệu giữ nguyên). Token cũ hết dùng được — StudentApi.MoveClockToAsync đăng nhập lại coach.
    /// </summary>
    public void RestartClockAt(DateTimeOffset instant)
    {
        Clock = new FakeTimeProvider(instant);
        TryStart();
        if (StartupError is not null)
            throw new InvalidOperationException("API không khởi động lại được sau khi tua lùi đồng hồ.", StartupError);
    }
```

`backend/tests/Coaching.Acceptance/Support/StudentApi.cs` — thay method `MoveClockToAsync` bằng:
```csharp
    /// <summary>
    /// Tua đồng hồ tới <paramref name="instant"/> rồi đăng nhập lại để phiên coach còn hạn. F06b: lùi = dựng lại host với đồng hồ mới trên cùng database
    /// (<see cref="AcceptanceContext.RestartClockAt"/>) — Background đặt hôm nay 23/11 mà scenario cần 08/11 hoặc tạo phiên bản ở ngày đã qua.
    /// </summary>
    public async Task MoveClockToAsync(DateTimeOffset instant)
    {
        if (instant < ctx.Clock.GetUtcNow())
            ctx.RestartClockAt(instant);
        else
            ctx.Clock.SetUtcNow(instant);
        if (AdminToken is not null)
            await LoginCoachAsync();
    }
```

`backend/tests/Coaching.Acceptance/Support/PhaseVersionApi.cs`:
```csharp
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F06b: dựng phase có phiên bản và đọc phiên bản qua API bằng phiên coach. Đọc (List/Version/Detail/ContentOn) KHÔNG ghi ctx.LastResponse; lệnh
/// Try… (Task 3, 4) ghi. Phase Đang chạy được phát hành thật (Bản 1 — BR-f06b-phien-ban-giao-an-021).
/// </summary>
public sealed class PhaseVersionApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle,
    PlanExerciseApi planExercises, PhaseStateSeeder seeder)
{
    /// <summary>NFR-f06b-phien-ban-giao-an-001: ngày giờ VN của đồng hồ scenario.</summary>
    public DateOnly Today => lifecycle.Today;

    /// <summary>Phase Nháp 1 buổi/tuần ("Push", thứ của ngày bắt đầu) có một bài <paramref name="exercise"/> <paramref name="sets"/> set; ngày bắt đầu đặt bằng DB.</summary>
    public async Task<Guid> CreateDraftWithExerciseAsync(string student, string phase, DateOnly start, int weeks, string exercise, int sets)
    {
        await students.EnsureAsync(student);
        phases.CurrentStudent = student;
        await phases.CreateOkAsync(student,
            new CreatePhaseCommand(phase, PhaseLifecycleApi.SafeStart, weeks, 1, PhaseLifecycleApi.Goal, null));
        lifecycle.Owners[phase] = student;
        var exerciseId = await planExercises.EnsureExerciseAsync(exercise);
        await lifecycle.SaveSessionsAsync(phase,
            [PhaseSessionApi.NewSession("Push", PhaseSession.WeekdayOf(start), exercises: [PlanExerciseApi.NewRow(exerciseId, sets)])]);
        await seeder.SetStartAsync(phases.IdOf(phase), start);
        return phases.IdOf(phase);
    }

    /// <summary>
    /// Phase Đang chạy từ <paramref name="start"/> có Bản 1 (phát hành thật). Học viên đã kết thúc coaching: tạm cho coaching lại để dựng (F05/F06a chặn
    /// tạo / phát hành) rồi trả về Đã kết thúc.
    /// </summary>
    public async Task<Guid> CreateRunningAsync(string student, string phase, DateOnly start, int weeks, string exercise, int sets)
    {
        await students.EnsureAsync(student);
        var ended = (await students.GetAsync(student)).CoachingStatus == "Ended";
        if (ended)
            Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(student, "Active", "Dựng kịch bản")).StatusCode);
        var id = await CreateDraftWithExerciseAsync(student, phase, start, weeks, exercise, sets);
        Assert.Equal("Running", (await lifecycle.PublishOkAsync(phase)).Status);
        if (ended)
            Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(student, "Ended", "Dựng kịch bản")).StatusCode);
        return id;
    }

    /// <summary>Phase Đã lên lịch (4 tuần) có một bài <paramref name="exercise"/> <paramref name="sets"/> set — đặt trạng thái bằng DB (không qua API).</summary>
    public async Task<Guid> CreateScheduledAsync(string student, string phase, DateOnly start, string exercise, int sets)
    {
        var id = await CreateDraftWithExerciseAsync(student, phase, start, 4, exercise, sets);
        await seeder.ScheduledAsync(id, start);
        return id;
    }

    public Task<IReadOnlyList<PhaseVersionDto>> ListAsync(string phase) => ListAsync(phases.IdOf(phase));

    public async Task<IReadOnlyList<PhaseVersionDto>> ListAsync(Guid phaseId) =>
        (await GetOkAsync<List<PhaseVersionDto>>($"{PhaseApi.Url}/{phaseId}/versions"))!;

    public async Task<PhaseVersionDto> VersionAsync(string phase, int number) =>
        Assert.Single((await ListAsync(phase)).Where(v => v.Number == number));

    public async Task<PhaseVersionDetailDto> DetailAsync(string phase, int number)
    {
        var version = await VersionAsync(phase, number);
        return (await GetOkAsync<PhaseVersionDetailDto>($"{PhaseApi.Url}/{phases.IdOf(phase)}/versions/{version.Id}"))!;
    }

    public async Task<PhaseContentOnDto> ContentOnAsync(string phase, DateOnly date) =>
        (await GetOkAsync<PhaseContentOnDto>(
            $"{PhaseApi.Url}/{phases.IdOf(phase)}/content?date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"))!;

    /// <summary>Buổi hiện có (giữ Id) với mọi dòng bài <paramref name="exercise"/> đổi thành <paramref name="sets"/> set.</summary>
    public static List<SessionDraft> SessionsWithSets(PhaseDetailDto phase, string exercise, int sets) =>
        PlanExerciseApi.Drafts(phase, s => PlanExerciseApi.Ordered(s)
                .Select(r => r.Name == exercise ? PlanExerciseApi.Keep(r) with { Sets = sets } : PlanExerciseApi.Keep(r)))
            .ToList();

    /// <summary>Dòng bài duy nhất tên <paramref name="exercise"/>.</summary>
    public static SessionExerciseDto Row(PhaseDetailDto phase, string exercise) =>
        Assert.Single(phase.Sessions.SelectMany(s => s.Exercises).Where(e => e.Name == exercise));

    private async Task<T?> GetOkAsync<T>(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<T>();
    }
}
```

`backend/tests/Coaching.Acceptance/Steps/PhaseVersionSteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06b (Task 2 sở hữu): tiền đề phase Đang chạy / Đã lên lịch có bài, đọc phiên bản, Bản 1. Task 3–5 KHÔNG bind lại các câu ở đây.</summary>
[Binding]
public sealed class PhaseVersionSteps(PhaseApi phases, PhaseVersionApi versions)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // @BR-f06b-phien-ban-giao-an-021 (tiền đề dùng chung F06b): phase Đang chạy có Bản 1 hiệu lực ngày bắt đầu
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, bài " + Q + @" (\d+) set$")]
    public Task HasRunningWithExercise(string student, string phase, string start, int weeks, string exercise, int sets) =>
        versions.CreateRunningAsync(student, phase, Date(start), weeks, exercise, sets);

    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, bài " + Q + @" (\d+) set$")]
    public Task ThatStudentHasRunningWithExercise(string phase, string start, int weeks, string exercise, int sets) =>
        versions.CreateRunningAsync(phases.Student, phase, Date(start), weeks, exercise, sets);

    // @BR-f06b-phien-ban-giao-an-021: phase Đã lên lịch, chương trình chưa có phase chạy
    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + ", bài " + Q + @" (\d+) set, và không có phase nào đang chạy$")]
    public Task HasScheduledWithExercise(string student, string phase, string start, string exercise, int sets) =>
        versions.CreateScheduledAsync(student, phase, Date(start), exercise, sets);

    // @BR-f06b-phien-ban-giao-an-021: sửa phase Đã lên lịch (F06a cho phép) trước khi tự chạy
    [Given("^coach đã sửa phase " + Q + " thành bài " + Q + @" (\d+) set$")]
    public async Task EditedScheduled(string phase, string exercise, int sets)
    {
        var current = await phases.GetAsync(phase);
        var response = await phases.TrySaveAsync(phase, c => c with { Sessions = PhaseVersionApi.SessionsWithSets(current, exercise, sets) },
            current);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // @BR-f06b-phien-ban-giao-an-022
    [When("^coach xem các phiên bản của phase " + Q + "$")]
    public Task ViewVersions(string phase) => versions.ListAsync(phase);

    // @BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-019
    [Then("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + ", lý do " + Q + ", tóm tắt " + Q + "$")]
    public async Task VersionWithSummary(string phase, int number, string effective, string reason, string summary)
    {
        var version = await versions.VersionAsync(phase, number);
        Assert.Equal((Date(effective), reason), (version.EffectiveDate, version.Reason));
        Assert.Equal(new[] { summary }, version.Changes);
    }

    // @BR-f06b-phien-ban-giao-an-021
    [Then("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + ", lý do " + Q + "$")]
    public async Task VersionWithReason(string phase, int number, string effective, string reason)
    {
        var version = await versions.VersionAsync(phase, number);
        Assert.Equal((Date(effective), reason), (version.EffectiveDate, version.Reason));
    }

    // @BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-018: nội dung bản chụp của phiên bản
    [Then(@"^Bản (\d+) của phase " + Q + " có bài " + Q + @" (\d+) set$")]
    public async Task VersionHasSets(int number, string phase, string exercise, int sets) =>
        Assert.Equal(sets, PhaseVersionApi.Row((await versions.DetailAsync(phase, number)).Phase, exercise).Sets);

    // @BR-f06b-phien-ban-giao-an-022
    [Then("^phase " + Q + " không có phiên bản nào$")]
    public async Task NoVersions(string phase) => Assert.Empty(await versions.ListAsync(phase));
}
```

- [x] **Step 20: Bỏ tag 5 scenario của Task 2 rồi chạy acceptance**

Trong `features/giao-an/phat-hanh/phien-ban-giao-an.feature`, xoá dòng `    @ignore @chua-lam-f06b` ngay trên mỗi scenario sau (không đổi dòng nào khác):
- `Scenario: Phase đã lên lịch tự chạy có Bản 1`
- `Scenario: Phase phát hành và chạy ngay có Bản 1 từ hôm nay`
- `Scenario: Bản 1 mang nội dung đã sửa lúc phase còn đã lên lịch`
- `Scenario: Phase kế tiếp giữ ngày hẹn có Bản 1 từ ngày hẹn`
- `Scenario Outline: Phase chưa chạy không có phiên bản`

Run:
```bash
grep -c "@chua-lam-f06b" features/giao-an/phat-hanh/phien-ban-giao-an.feature
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
```
Expected: `41`; acceptance PASS — 6 test mới của `phien-ban-giao-an.feature` (Outline BR-022 bung 2) chạy và đạt, mọi scenario F02/F05/F06a vẫn đạt.

- [x] **Step 21: Chạy lại Domain + Application, rồi commit**

```bash
dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj
dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj
git add database/changelog backend/src backend/tests features/giao-an/phat-hanh/phien-ban-giao-an.feature
git commit -m "$(cat <<'EOF'
feat(plans): F06b T2 bản chụp PhaseContent, PhaseVersion, Bản 1, Liquibase v0.10.0, đọc phiên bản

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```
Expected: cả hai PASS; `git status` sạch sau commit.

---
### Task 3: Tạo phiên bản — `Phase.CreateVersion`, `PhaseVersionGate`, `POST …/versions`, lịch sử `phase.version_created`

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/{Phase.cs, PhaseTransition.cs}`
- Create: `backend/src/Coaching.Application/Plans/PhaseVersionGate.cs`, `backend/src/Coaching.Application/Plans/Commands/CreatePhaseVersion.cs`
- Modify: `backend/src/Coaching.Application/Plans/{PhaseErrors.cs, PhaseLifecycle.cs, PhaseAudit.cs}`, `backend/src/Coaching.Application/DependencyInjection.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/PhaseCreateVersionTests.cs`, `backend/tests/Coaching.Application.Tests/Plans/{VersionHandlers.cs, CreatePhaseVersionHandlerTests.cs}`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionCreateApiTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseVersionCreateSteps.cs`
- Test (M): `backend/tests/Coaching.Application.Tests/Plans/PhaseLifecycleMappingTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionRequests.cs`, `backend/tests/Coaching.Acceptance/Support/PhaseVersionApi.cs`, `features/giao-an/phat-hanh/phien-ban-giao-an.feature`

**Interfaces:**
- Consumes: Task 1 — `PhaseContentWriter.ApplyAsync`; Task 2 — `PhaseContent`/`SameAs`, `PhaseVersion`/`PhaseVersionStatus`, `PhaseContentDiff.Describe`, `Phase.CaptureContent/ApplyContent/CreateWorkingCopy/CurrentVersion/VersionOn`, private `StartVersioning`, `PhaseVersionRequests`, `PhaseVersionApi` (+ `ListAsync`, `VersionAsync`, `DetailAsync`, `ContentOnAsync`, `SessionsWithSets`, `Row`), `PhaseVersionSteps`; có sẵn — `PhaseLifecycle.Try/Check`, `PhaseErrors.StateConflictCodes`, `PhaseAudit`, `StudentVersion.Parse`, `MenuApi.ToCommands/NewMeal/NewItem/EnsureFoodAsync`, `PhaseApi.ToCommand/AssertErrorAsync`, `PhaseLifecycleApi.HistoryAsync/StudentToken`, `PhaseRequests.SaveCommand/SetStatusAsync/AssertProblemAsync/CountAsync`, `SessionExerciseRequests.Drafts`.
- Produces:
  ```csharp
  // ── Domain/Plans/PhaseTransition.cs — PhaseStateCodes (thêm) ────────────────────────────────────
  public const string VersionNotRunning = "phase.version_not_running";                       // 409
  public const string VersionReasonRequired = "phase.version_reason_required";               // 400
  public const string VersionReasonTooLong = "phase.version_reason_too_long";                // 400
  public const string VersionEffectivePast = "phase.version_effective_past";                 // 400
  public const string VersionEffectiveAfterEnd = "phase.version_effective_after_end";        // 400
  public const string VersionEffectiveOverdueTodayOnly = "phase.version_effective_overdue_today_only"; // 400
  public const string VersionDateTaken = "phase.version_date_taken";                         // 409
  public const string VersionPendingExists = "phase.version_pending_exists";                 // 409
  public const string VersionNoChange = "phase.version_no_change";                           // 400

  // ── Domain/Plans/Phase.cs (thêm) ────────────────────────────────────────────────────────────────
  public PhaseVersion CreateVersion(PhaseContent content, DateOnly effectiveDate, string? reason, DateOnly today, Guid actorUserId, DateTimeOffset now);
  //   Running? → lý do → ngày hiệu lực → (phase chưa có phiên bản: Bản 1 — OQ-T3) → trùng ngày → đã có bản chờ (ngày > hôm nay) → khác bản liền trước
  //   → Pending, Number = max + 1, Changes = Describe(bản liền trước, content); hiệu lực hôm nay → áp dụng ngay (Applied + ApplyContent)
  private void Apply(PhaseVersion version);                                  // MarkApplied + ApplyContent (Task 4 dùng lại)
  private void EnsureRunningForVersion();                                    // Task 4 dùng lại
  private static string VersionReason(string? reason);                      // trim, rỗng → required, > 500 → too long (Task 4 dùng lại)
  private void CheckEffectiveDate(DateOnly effectiveDate, DateOnly today);   // BR-008/009/010 (Task 4 dùng lại)
  private void CheckDateFree(DateOnly effectiveDate, Guid? except);          // BR-011 (Task 4 dùng lại)
  private PhaseVersion PreviousOf(DateOnly effectiveDate, Guid? except);     // bản Applied/Pending ngày < effectiveDate, muộn nhất
  private static IReadOnlyList<string> ChangesFrom(PhaseVersion previous, PhaseContent content); // BR-026 → no_change; còn lại Describe

  // ── Application ─────────────────────────────────────────────────────────────────────────────────
  public sealed record PhaseVersionCommand(string? Version, DateOnly? EffectiveDate, string? Reason, SavePhaseCommand? Content);
  public sealed class PhaseVersionGate(IStudentRepository students, IPhaseRepository phases)   // Task 4 đổi constructor
  {
      public Task<Result<Phase>> OpenAsync(Guid id, Guid coachId, byte[] version, CancellationToken ct);
      //   GetForUpdateAsync (404) → Running (409 version_not_running) → học viên chưa Ended (409 student_ended) → LockProgramAsync
      public static bool ChangesDates(Phase phase, SavePhaseCommand content);  // BR-003
  }
  public sealed class CreatePhaseVersionHandler(CurrentCoach currentCoach, PhaseVersionGate gate, PhaseContentWriter writer, IAuditLog audit,
      IClock clock, IUnitOfWork unitOfWork)
  { public Task<Result<PhaseDetailDto>> HandleAsync(Guid id, PhaseVersionCommand command, CancellationToken ct = default); }
  PhaseErrors: VersionNotRunning (409), VersionDatesFixed (400 phase.version_dates_fixed "Phiên bản không đổi được ngày bắt đầu và số tuần của phase."),
               VersionEffectiveRequired (400 phase.version_effective_required "Chọn ngày hiệu lực."),
               VersionContentRequired (400 phase.version_content_required "Thiếu nội dung phiên bản. Tải lại phase rồi thử lại.");
               StateConflictCodes += VersionNotRunning, VersionDateTaken, VersionPendingExists
  PhaseLifecycle: public static Result<T> Attempt<T>(Func<T> action);       // mã ∈ StateConflictCodes → 409, khác → ném lại (400)
  PhaseAudit: VersionCreated = "phase.version_created", VersionApplied = "phase.version_applied",
              string VersionDetails(PhaseVersion) /* {"number","effectiveDate","reason"} */, void RecordVersion(IAuditLog, string action, Phase, PhaseVersion)
  // Api: POST /api/admin/phases/{id}/versions → 201 PhaseDetailDto (Location = GET …/versions)
  ```
  Test helpers: `VersionHandlers` (Application.Tests — `Coach`, `Phases`, `Students`, `Audit`, `UnitOfWork`, `Gate(today)`, `Writer()`, `Create(today)`); `PhaseVersionRequests.CreateAsync(client, current, effectiveDate, reason, content)`, `WithSets(d, sets)`; `PhaseVersionApi.TryCreateAsync`, `GivenVersionAsync`, `WithSetsAsync`, `WithMealItemAsync`, `WithSteps`, `CountBefore`, `HistoryBefore`, `LastPhase`.

**Owns:** `@BR-f06b-phien-ban-giao-an-001`, `@BR-f06b-phien-ban-giao-an-002`, `@BR-f06b-phien-ban-giao-an-003`, `@BR-f06b-phien-ban-giao-an-004`, `@BR-f06b-phien-ban-giao-an-005`, `@BR-f06b-phien-ban-giao-an-006`, `@BR-f06b-phien-ban-giao-an-007`, `@BR-f06b-phien-ban-giao-an-008`, `@BR-f06b-phien-ban-giao-an-009`, `@BR-f06b-phien-ban-giao-an-010`, `@BR-f06b-phien-ban-giao-an-011`, `@BR-f06b-phien-ban-giao-an-012`, `@BR-f06b-phien-ban-giao-an-019`, `@BR-f06b-phien-ban-giao-an-026` · NFR: `NFR-f06b-phien-ban-giao-an-003`

**Lệch / Giả định:**
- Câu chữ lỗi Domain (tech-design chỉ cho mã): xem Step 3. `phase.version_effective_required` / `phase.version_content_required` là kiểm thân (thiếu trường), không có trong bảng lỗi tech-design.
- `UniqueConstraintException` (filtered unique index) → 409 `phase.version_conflict` như rowversion (cùng nghĩa "vừa được lưu ở nơi khác").
- Áp dụng bản chờ đã tới hạn trước lệnh (ADR-003) do Task 4 thêm vào `PhaseVersionGate`; ở Task 3, bản chờ tính là "Pending có ngày > hôm nay" nên không vướng.

**Step binding (Reqnroll)** — file mới `PhaseVersionCreateSteps.cs`, `Q = @"""([^""]*)"""`:

| Keyword | Regex | Method |
|---|---|---|
| Given | `"^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + "$"` | `HasVersion` |
| Given | `"^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " với bài " + Q + @" (\d+) set$"` | `HasVersionWithSets` |
| Given | `"^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " với tên " + Q + "$"` | `HasVersionWithName` |
| When | `"^coach tạo phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set, hiệu lực " + Q + ", lý do " + Q + "$"` | `CreateWithSets` |
| When | `"^coach tạo phiên bản cho phase " + Q + " với thực đơn ngày tập thêm món " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$"` | `CreateWithMealItem` |
| When | `"^coach tạo phiên bản cho phase " + Q + @" với chỉ tiêu bước mỗi ngày ([\d.]+) bước, hiệu lực " + Q + ", lý do " + Q + "$"` | `CreateWithSteps` |
| When | `"^coach tạo phiên bản cho phase " + Q + " với tên " + Q + ", mục tiêu " + Q + " và ghi chú lịch tuần " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$"` | `CreateWithInfo` |
| When | `"^coach tạo phiên bản cho phase " + Q + @" với số tuần (\d+), hiệu lực " + Q + ", lý do " + Q + "$"` | `CreateWithWeeks` |
| When | `"^coach tạo phiên bản cho phase " + Q + " với ngày bắt đầu " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$"` | `CreateWithStart` |
| When | `"^coach tạo phiên bản cho phase " + Q + " với nội dung y hệt Bản 1, hiệu lực " + Q + ", lý do " + Q + "$"` | `CreateSame` |
| When | `"^coach tạo phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set và tên " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$"` | `CreateWithSetsAndName` |
| When | `"^coach tạo phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set, hiệu lực " + Q + " mà không ghi lý do$"` | `CreateWithoutReason` |
| When | `"^học viên đó gọi thao tác tạo phiên bản cho phase " + Q + "$"` | `StudentCreates` |
| When | `"^coach xem phiên bản áp dụng của phase " + Q + " cho ngày " + Q + " và ngày " + Q + "$"` | `ViewAppliedOn` |
| Then | `"^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " đang chờ$"` | `PendingVersion` |
| Then | `"^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " đang áp dụng$"` | `AppliedVersion` |
| Then | `@"^Bản (\d+) của phase " + Q + " có thực đơn ngày tập thêm món " + Q + "$"` | `VersionHasMealItem` |
| Then | `@"^Bản (\d+) của phase " + Q + @" có chỉ tiêu bước mỗi ngày ([\d.]+) bước$"` | `VersionHasSteps` |
| Then | `@"^Bản (\d+) của phase " + Q + " có tên " + Q + ", mục tiêu " + Q + " và ghi chú lịch tuần " + Q + "$"` | `VersionHasInfo` |
| Then | `@"^Bản (\d+) của phase " + Q + " do " + Q + " tạo lúc " + Q + "$"` | `VersionCreatedBy` |
| Then | `"^phase " + Q + " chỉ có Bản 1$"` | `OnlyVersion1` |
| Then | `"^phase " + Q + @" có (\d+) phiên bản$"` | `VersionCount` |
| Then | `"^phase " + Q + " không thêm phiên bản nào$"` | `NoNewVersion` |
| Then | `@"^tóm tắt thay đổi của Bản (\d+) gồm " + Q + " và " + Q + "$"` | `SummaryHas` |
| Then | `"^ngày " + Q + " của phase " + Q + @" áp dụng Bản (\d+)$"` | `DayAppliesVersion` |
| Then | `"^nội dung ngày " + Q + " của phase " + Q + " có bài " + Q + @" (\d+) set$"` | `DayContentHasSets` |
| Then | `"^việc tạo phiên bản bị từ chối vì phiên bản không đổi được ngày bắt đầu và số tuần$"` | `RejectedDatesFixed` |
| Then | `"^việc tạo phiên bản bị từ chối vì phase không đang chạy$"` | `RejectedNotRunning` |
| Then | `"^việc tạo phiên bản bị từ chối vì học viên đã kết thúc coaching$"` | `RejectedStudentEnded` |
| Then | `"^việc tạo phiên bản bị từ chối vì thiếu lý do$"` | `RejectedReasonRequired` |
| Then | `"^việc tạo phiên bản bị từ chối vì ngày hiệu lực đã qua$"` | `RejectedEffectivePast` |
| Then | `"^việc tạo phiên bản bị từ chối vì ngày hiệu lực sau ngày kết thúc dự kiến của phase$"` | `RejectedAfterEnd` |
| Then | `"^việc tạo phiên bản bị từ chối vì phase đã qua ngày kết thúc dự kiến chỉ nhận hiệu lực hôm nay$"` | `RejectedOverdue` |
| Then | `"^việc tạo phiên bản bị từ chối vì đã có phiên bản cùng ngày hiệu lực$"` | `RejectedDateTaken` |
| Then | `"^việc tạo phiên bản bị từ chối vì phase đang có phiên bản chờ hiệu lực$"` | `RejectedPendingExists` |
| Then | `"^việc tạo phiên bản bị từ chối vì phiên bản không có thay đổi$"` | `RejectedNoChange` |

- [x] **Step 1: Domain test tạo phiên bản (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseCreateVersionTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>"Hôm nay" 23/11/2026; phase 2 Đang chạy từ 10/11, 4 tuần (kết thúc dự kiến 07/12), 5 buổi mỗi buổi 1 bài "Bench press" 3 set.</summary>
public sealed class PhaseCreateVersionTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 40, 0, TimeSpan.FromHours(7));
    private static readonly Guid Coach = Guid.NewGuid();

    private static DomainException ErrorOf(Action action) => Assert.Throws<DomainException>(action);

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static Phase Running(DateOnly? publishedOn = null)
    {
        var phase = PhaseFixtures.Publishable(Start, name: "Phase 2");
        phase.Publish(publishedOn ?? Today, programHasRunning: false, startToday: false, Now, Coach);
        return phase;
    }

    private static PhaseContent WithSets(PhaseContent c, int sets) =>
        c with
        {
            Sessions = [c.Sessions[0] with { Exercises = [c.Sessions[0].Exercises[0] with { Dose = c.Sessions[0].Exercises[0].Dose with { Sets = sets } }] },
                .. c.Sessions.Skip(1)],
        };

    private static PhaseVersion Create(Phase phase, DateOnly effective, int sets = 4, string? reason = "vai trái mỏi", DateOnly? today = null) =>
        phase.CreateVersion(WithSets(phase.CaptureContent(), sets), effective, reason, today ?? Today, Coach, Now);

    private static int SetsOf(PhaseContent c) => c.Sessions[0].Exercises[0].Dose.Sets;

    private static int SetsOf(Phase p) => p.Sessions[0].Exercises[0].Dose.Sets;

    // @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-018: phiên bản hiệu lực 24/11 → Bản 2 chờ (4 set); hôm nay phase vẫn 3 set
    [Fact]
    public void BR001_A_version_for_tomorrow_waits_and_leaves_today_unchanged()
    {
        var phase = Running();

        var v2 = Create(phase, D(11, 24));

        Assert.Equal((2, PhaseVersionStatus.Pending, D(11, 24)), (v2.Number, v2.Status, v2.EffectiveDate));
        Assert.Equal((4, 3), (SetsOf(v2.Content), SetsOf(phase)));
        Assert.Equal(v2.Id, phase.PendingVersion!.Id);
        Assert.Equal(3, SetsOf(phase.Versions[0].Content));
    }

    // @BR-f06b-phien-ban-giao-an-002: tên, mục tiêu, ghi chú lịch tuần đổi được qua phiên bản (phase đổi khi bản áp dụng)
    [Fact]
    public void BR002_Name_goal_and_schedule_note_change_through_a_version()
    {
        var phase = Running();
        var content = phase.CaptureContent() with { Name = "Phase 2 — giảm tải", Goal = "Giữ sức, giảm tải vai", ScheduleNote = "Tuần 3 nghỉ vai" };

        var v2 = phase.CreateVersion(content, D(11, 24), "vai trái mỏi", Today, Coach, Now);

        Assert.Equal(("Phase 2 — giảm tải", "Giữ sức, giảm tải vai", "Tuần 3 nghỉ vai"), (v2.Content.Name, v2.Content.Goal, v2.Content.ScheduleNote));
        Assert.Equal("Phase 2", phase.Name);
    }

    // @BR-f06b-phien-ban-giao-an-004: Nháp, Đã lên lịch, Kết thúc → phase.version_not_running
    [Fact]
    public void BR004_Only_a_running_phase_takes_versions()
    {
        var draft = PhaseFixtures.Publishable(Start);
        var scheduled = PhaseFixtures.Publishable(D(12, 8));
        scheduled.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);
        var ended = Running();
        ended.End(Today);

        foreach (var phase in new[] { draft, scheduled, ended })
            Assert.Equal(PhaseStateCodes.VersionNotRunning, ErrorOf(() => Create(phase, D(11, 24))).Code);
    }

    // @BR-f06b-phien-ban-giao-an-006: lý do bắt buộc, không rỗng sau trim, tối đa 500 ký tự; bị từ chối thì không thêm phiên bản
    [Theory]
    [InlineData(null, PhaseStateCodes.VersionReasonRequired)]
    [InlineData("", PhaseStateCodes.VersionReasonRequired)]
    [InlineData("   ", PhaseStateCodes.VersionReasonRequired)]
    public void BR006_A_version_needs_a_reason(string? reason, string code)
    {
        var phase = Running();

        Assert.Equal(code, ErrorOf(() => Create(phase, D(11, 24), reason: reason)).Code);
        Assert.Single(phase.Versions);
    }

    [Fact]
    public void BR006_Reason_is_trimmed_and_at_most_500_characters()
    {
        var phase = Running();

        Assert.Equal(PhaseStateCodes.VersionReasonTooLong, ErrorOf(() => Create(phase, D(11, 24), reason: new string('a', 501))).Code);
        Assert.Equal("vai trái mỏi", Create(phase, D(11, 24), reason: "  vai trái mỏi  ").Reason);
    }

    // @BR-f06b-phien-ban-giao-an-007: người tạo và thời điểm do lệnh truyền (coach đang thực hiện, đồng hồ hệ thống)
    [Fact]
    public void BR007_Creator_and_time_come_from_the_command()
    {
        var v2 = Create(Running(), D(11, 24));

        Assert.Equal((Coach, Now), (v2.CreatedByUserId!.Value, v2.CreatedAt));
    }

    // @BR-f06b-phien-ban-giao-an-008: không sớm hơn hôm nay; hiệu lực hôm nay → đang áp dụng ngay (bảng nội dung đổi), Bản 1 thành bản cũ
    [Fact]
    public void BR008_Effective_date_is_today_or_later_and_today_applies_now()
    {
        var phase = Running();
        Assert.Equal(PhaseStateCodes.VersionEffectivePast, ErrorOf(() => Create(phase, D(11, 22))).Code);

        var v2 = Create(phase, Today);

        Assert.Equal(PhaseVersionStatus.Applied, v2.Status);
        Assert.Equal(4, SetsOf(phase));
        Assert.Equal(v2.Id, phase.CurrentVersion!.Id);
        Assert.Equal(v2.Id, phase.VersionOn(Today)!.Id);
    }

    // @BR-f06b-phien-ban-giao-an-009: không muộn hơn ngày kết thúc dự kiến 07/12
    [Fact]
    public void BR009_Effective_date_is_at_most_the_planned_end()
    {
        var phase = Running();

        Assert.Equal(PhaseStateCodes.VersionEffectiveAfterEnd, ErrorOf(() => Create(phase, D(12, 8))).Code);
        Assert.Equal(D(12, 7), Create(phase, D(12, 7)).EffectiveDate);
    }

    // @BR-f06b-phien-ban-giao-an-010: phase đã qua ngày kết thúc dự kiến (hôm nay 09/12) chỉ nhận hiệu lực hôm nay
    [Fact]
    public void BR010_An_overdue_phase_only_takes_today()
    {
        var phase = Running(publishedOn: D(12, 9));

        Assert.Equal(PhaseStateCodes.VersionEffectiveOverdueTodayOnly, ErrorOf(() => Create(phase, D(12, 10), today: D(12, 9))).Code);
        Assert.Equal(PhaseVersionStatus.Applied, Create(phase, D(12, 9), today: D(12, 9)).Status);
    }

    // @BR-f06b-phien-ban-giao-an-011: hai phiên bản còn hiệu lực không cùng ngày (kể cả ngày hôm nay đã áp dụng)
    [Fact]
    public void BR011_Two_versions_never_share_an_effective_date()
    {
        var pending = Running();
        Create(pending, D(11, 24));
        Assert.Equal(PhaseStateCodes.VersionDateTaken, ErrorOf(() => Create(pending, D(11, 24), sets: 5)).Code);

        var applied = Running();
        Create(applied, Today);
        Assert.Equal(PhaseStateCodes.VersionDateTaken, ErrorOf(() => Create(applied, Today, sets: 5)).Code);
        Assert.Equal(2, applied.Versions.Count);
    }

    // @BR-f06b-phien-ban-giao-an-012: tối đa một bản chờ; bản đã áp dụng hôm nay không tính là bản chờ
    [Fact]
    public void BR012_At_most_one_pending_version()
    {
        var phase = Running();
        Create(phase, D(11, 28));
        Assert.Equal(PhaseStateCodes.VersionPendingExists, ErrorOf(() => Create(phase, D(12, 1), sets: 5)).Code);

        var other = Running();
        Create(other, Today);
        Assert.Equal((3, PhaseVersionStatus.Pending), (Create(other, D(11, 28), sets: 5).Number, other.PendingVersion!.Status));
    }

    // @BR-f06b-phien-ban-giao-an-026: nội dung y hệt bản liền trước → phase.version_no_change, không thêm phiên bản
    [Fact]
    public void BR026_A_version_must_differ_from_the_previous_one()
    {
        var phase = Running();

        Assert.Equal(PhaseStateCodes.VersionNoChange,
            ErrorOf(() => phase.CreateVersion(phase.CaptureContent(), D(11, 24), "ghi mốc", Today, Coach, Now)).Code);
        Assert.Single(phase.Versions);
    }

    // @BR-f06b-phien-ban-giao-an-019 @ADR-f06b-phien-ban-giao-an-006: tóm tắt so với bản liền trước, tính lúc tạo
    [Fact]
    public void BR019_Summary_lists_changes_against_the_previous_version()
    {
        var phase = Running();
        var content = WithSets(phase.CaptureContent(), 4) with { Name = "Phase 2 — giảm tải" };

        var v2 = phase.CreateVersion(content, D(11, 24), "vai trái mỏi", Today, Coach, Now);

        Assert.Equal(new[] { "Đổi tên phase", "Bench press: 3 → 4 set" }, v2.Changes);
    }

    // @BR-f06b-phien-ban-giao-an-017: Bản 1 từ 10/11, Bản 2 từ 24/11 → 23/11 dùng Bản 1, 24/11 trở đi dùng Bản 2; Bản 2 hiệu lực hôm nay → hôm nay dùng Bản 2
    [Fact]
    public void BR017_Each_day_uses_the_latest_version_not_after_it()
    {
        var phase = Running();
        Create(phase, D(11, 24));

        Assert.Equal((1, 2, 2), (phase.VersionOn(D(11, 23))!.Number, phase.VersionOn(D(11, 24))!.Number, phase.VersionOn(D(11, 30))!.Number));
        var today = Running();
        Create(today, Today);
        Assert.Equal(2, today.VersionOn(Today)!.Number);
    }

    // @BR-f06b-phien-ban-giao-an-018 @ADR-f06b-phien-ban-giao-an-002: áp dụng phiên bản không đổi bản chụp Bản 1; dòng cùng Id được dùng lại (EF cập nhật tại chỗ)
    [Fact]
    public void BR018_Applying_a_version_keeps_version_1_and_reuses_rows()
    {
        var phase = Running();
        var sessionId = phase.Sessions[0].Id;
        var rowId = phase.Sessions[0].Exercises[0].Id;

        Create(phase, Today);

        Assert.Equal(3, SetsOf(phase.Versions[0].Content));
        Assert.Equal((sessionId, rowId), (phase.Sessions[0].Id, phase.Sessions[0].Exercises[0].Id));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseCreateVersionTests"`
Expected: FAIL biên dịch — `PhaseStateCodes.VersionNotRunning` / `Phase.CreateVersion` không tồn tại.

- [x] **Step 2: Mã lỗi Domain**

Trong `backend/src/Coaching.Domain/Plans/PhaseTransition.cs`, thêm vào cuối lớp `PhaseStateCodes`:
```csharp
    // F06b — phiên bản giáo án (tech-design §3 API Contracts)
    public const string VersionNotRunning = "phase.version_not_running"; // @BR-f06b-phien-ban-giao-an-004 — 409
    public const string VersionReasonRequired = "phase.version_reason_required"; // @BR-f06b-phien-ban-giao-an-006
    public const string VersionReasonTooLong = "phase.version_reason_too_long"; // @BR-f06b-phien-ban-giao-an-006
    public const string VersionEffectivePast = "phase.version_effective_past"; // @BR-f06b-phien-ban-giao-an-008
    public const string VersionEffectiveAfterEnd = "phase.version_effective_after_end"; // @BR-f06b-phien-ban-giao-an-009
    public const string VersionEffectiveOverdueTodayOnly = "phase.version_effective_overdue_today_only"; // @BR-f06b-phien-ban-giao-an-010
    public const string VersionDateTaken = "phase.version_date_taken"; // @BR-f06b-phien-ban-giao-an-011 — 409
    public const string VersionPendingExists = "phase.version_pending_exists"; // @BR-f06b-phien-ban-giao-an-012 — 409
    public const string VersionNoChange = "phase.version_no_change"; // @BR-f06b-phien-ban-giao-an-026
```

- [x] **Step 3: `Phase.CreateVersion` + helper dùng chung**

Trong `backend/src/Coaching.Domain/Plans/Phase.cs`: thêm `using System.Globalization;` ở đầu file; thêm khối sau ngay trước method `StartVersioning` (Task 2):
```csharp
    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-004: tạo phiên bản của phase Đang chạy từ bản chụp <paramref name="content"/> (dựng trên bản làm việc —
    /// ADR-f06b-phien-ban-giao-an-005). Kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên. Hiệu lực hôm nay → áp dụng ngay (bảng nội dung = bản này).
    /// </summary>
    public PhaseVersion CreateVersion(PhaseContent content, DateOnly effectiveDate, string? reason, DateOnly today, Guid actorUserId,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        // @BR-f06b-phien-ban-giao-an-004 @BR-f06b-phien-ban-giao-an-001
        EnsureRunningForVersion();
        // @BR-f06b-phien-ban-giao-an-006
        var text = VersionReason(reason);
        // @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010
        CheckEffectiveDate(effectiveDate, today);
        // OQ-T3: phase chạy từ trước v0.10.0 chưa có Bản 1 → Bản 1 từ nội dung hiện tại, hiệu lực ngày bắt đầu, Hệ thống
        StartVersioning(null, now);
        // @BR-f06b-phien-ban-giao-an-011
        CheckDateFree(effectiveDate, except: null);
        // @BR-f06b-phien-ban-giao-an-012: bản chờ = Pending có ngày hiệu lực sau hôm nay
        if (_versions.FirstOrDefault(v => v.Status == PhaseVersionStatus.Pending && v.EffectiveDate > today) is { } pending)
            throw new DomainException(PhaseStateCodes.VersionPendingExists,
                $"Bản {pending.Number} đang chờ hiệu lực. Sửa hoặc huỷ bản đó trước.");
        // @BR-f06b-phien-ban-giao-an-026 @BR-f06b-phien-ban-giao-an-019
        var changes = ChangesFrom(PreviousOf(effectiveDate, except: null), content);
        // @BR-f06b-phien-ban-giao-an-007: người tạo + thời điểm do lệnh truyền (coach đang đăng nhập, đồng hồ hệ thống)
        var version = PhaseVersion.Create(Id, _versions.Max(v => v.Number) + 1, effectiveDate, text, changes, content,
            PhaseVersionStatus.Pending, actorUserId, now);
        _versions.Add(version);
        // @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-017: hiệu lực hôm nay → áp dụng từ 00:00 hôm nay
        if (effectiveDate == today)
            Apply(version);
        return version;
    }

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: áp dụng = Applied + bảng nội dung chép bản chụp.</summary>
    private void Apply(PhaseVersion version)
    {
        version.MarkApplied();
        ApplyContent(version.Content);
    }

    // @BR-f06b-phien-ban-giao-an-004: chỉ phase Đang chạy có phiên bản mới / sửa / huỷ (Application map 409)
    private void EnsureRunningForVersion()
    {
        if (Status != PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.VersionNotRunning, "Chỉ phase đang chạy mới chỉnh được bằng phiên bản.");
    }

    // @BR-f06b-phien-ban-giao-an-006: bắt buộc, trim, tối đa 500 ký tự (tech-design Meta)
    private static string VersionReason(string? reason)
    {
        var text = reason?.Trim();
        if (string.IsNullOrEmpty(text))
            throw new DomainException(PhaseStateCodes.VersionReasonRequired, "Nhập lý do của phiên bản.");
        if (text.Length > PhaseVersion.ReasonMaxLength)
            throw new DomainException(PhaseStateCodes.VersionReasonTooLong, $"Lý do tối đa {PhaseVersion.ReasonMaxLength} ký tự.");
        return text;
    }

    // @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010 NFR-f06b-phien-ban-giao-an-001: today = ngày giờ VN
    private void CheckEffectiveDate(DateOnly effectiveDate, DateOnly today)
    {
        if (effectiveDate < today)
            throw new DomainException(PhaseStateCodes.VersionEffectivePast, "Ngày hiệu lực không được trước hôm nay.");
        if (today > EndDate)
        {
            if (effectiveDate != today)
                throw new DomainException(PhaseStateCodes.VersionEffectiveOverdueTodayOnly,
                    "Phase đã qua ngày kết thúc dự kiến nên phiên bản chỉ có hiệu lực từ hôm nay.");
        }
        else if (effectiveDate > EndDate)
            throw new DomainException(PhaseStateCodes.VersionEffectiveAfterEnd,
                $"Ngày hiệu lực không được sau ngày kết thúc dự kiến {EndDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.");
    }

    // @BR-f06b-phien-ban-giao-an-011: phiên bản còn hiệu lực (chờ / đã áp dụng) khác cùng ngày → từ chối
    private void CheckDateFree(DateOnly effectiveDate, Guid? except)
    {
        if (_versions.Any(v => v.Id != except && v.EffectiveDate == effectiveDate
                && v.Status is PhaseVersionStatus.Pending or PhaseVersionStatus.Applied))
            throw new DomainException(PhaseStateCodes.VersionDateTaken,
                $"Đã có phiên bản hiệu lực ngày {effectiveDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.");
    }

    // @BR-f06b-phien-ban-giao-an-026: "liền trước" = bản còn hiệu lực có ngày muộn nhất trước ngày hiệu lực (luôn có: Bản 1 từ ngày bắt đầu)
    private PhaseVersion PreviousOf(DateOnly effectiveDate, Guid? except) =>
        _versions
            .Where(v => v.Id != except && v.EffectiveDate < effectiveDate
                && v.Status is PhaseVersionStatus.Pending or PhaseVersionStatus.Applied)
            .MaxBy(v => v.EffectiveDate)
        ?? throw new InvalidOperationException("Phase đang chạy phải có phiên bản trước ngày hiệu lực.");

    // @BR-f06b-phien-ban-giao-an-026 @ADR-f06b-phien-ban-giao-an-006: y hệt bản liền trước → từ chối; khác → tóm tắt tính sẵn
    private static IReadOnlyList<string> ChangesFrom(PhaseVersion previous, PhaseContent content)
    {
        if (previous.Content.SameAs(content))
            throw new DomainException(PhaseStateCodes.VersionNoChange, "Phiên bản không có thay đổi nào so với phiên bản trước.");
        return PhaseContentDiff.Describe(previous.Content, content);
    }
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseCreateVersionTests"`
Expected: PASS (17 test, Theory tính 3).

- [x] **Step 4: Application test handler tạo phiên bản (đỏ)**

`backend/tests/Coaching.Application.Tests/Plans/VersionHandlers.cs`:
```csharp
using Coaching.Application.Coaches;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Application.Tests.Plans;

/// <summary>F06b: dựng handler phiên bản với fake dùng chung (Task 4 đổi constructor PhaseVersionGate — chỉ sửa ở đây).</summary>
internal sealed class VersionHandlers
{
    public (CurrentCoach Coach, Guid CoachId) Coach { get; } = PlanFakes.CurrentCoach();

    public FakePhaseRepository Phases { get; } = new();

    public FakeStudentRepository Students { get; } = new();

    public FakeAuditLog Audit { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public PhaseVersionGate Gate(DateOnly today) => new(Students, Phases);

    public PhaseContentWriter Writer() => new(new FakeExerciseRepository(), new FakeCategoryRepository(), new FakeFoodRepository());

    public CreatePhaseVersionHandler Create(DateOnly today) =>
        new(Coach.Coach, Gate(today), Writer(), Audit, new FakeClock(today), UnitOfWork);
}
```

`backend/tests/Coaching.Application.Tests/Plans/CreatePhaseVersionHandlerTests.cs`:
```csharp
using System.Text.Json;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class CreatePhaseVersionHandlerTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private const string AnyVersion = "AQ==";

    private readonly VersionHandlers _h = new();
    private readonly Student _student;

    public CreatePhaseVersionHandlerTests()
    {
        _student = PlanFakes.Student(_h.Coach.CoachId);
        _h.Students.Students.Add(_student);
    }

    private Phase Running()
    {
        var phase = PlanFakes.PublishablePhase(_h.Coach.CoachId, Guid.NewGuid(), _student.Id, Start, name: "Phase 2");
        phase.Publish(Today, programHasRunning: false, startToday: false);
        _h.Phases.Phases.Add(phase);
        return phase;
    }

    private static SavePhaseCommand Body(Phase p, string? goal = "Giảm tải vai") =>
        new(p.Name, p.StartDate, p.Weeks, p.SessionsPerWeek, goal, p.ScheduleNote, null, AnyVersion);

    private Task<Result<PhaseDetailDto>> CreateAsync(Phase phase, DateOnly effective, SavePhaseCommand? body = null,
        string? reason = "vai trái mỏi") =>
        _h.Create(Today).HandleAsync(phase.Id, new PhaseVersionCommand(AnyVersion, effective, reason, body ?? Body(phase)));

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _h.UnitOfWork.SaveCount);
        Assert.Empty(_h.Audit.Entries);
    }

    // thiếu version / ngày hiệu lực / nội dung → 400 trước khi mở transaction
    [Fact]
    public async Task BR001_Missing_parts_of_the_body_are_rejected_before_anything()
    {
        var phase = Running();
        var handler = _h.Create(Today);

        Assert.Equal(PhaseErrors.VersionRequired,
            (await handler.HandleAsync(phase.Id, new PhaseVersionCommand(null, Today, "x", Body(phase)))).Error);
        Assert.Equal(PhaseErrors.VersionEffectiveRequired,
            (await handler.HandleAsync(phase.Id, new PhaseVersionCommand(AnyVersion, null, "x", Body(phase)))).Error);
        Assert.Equal(PhaseErrors.VersionContentRequired,
            (await handler.HandleAsync(phase.Id, new PhaseVersionCommand(AnyVersion, Today, "x", null))).Error);
        Assert.Equal(0, _h.UnitOfWork.Transactions);
    }

    // NFR-f06b-phien-ban-giao-an-003: phase không thuộc coach → 404 phase.not_found
    [Fact]
    public async Task NFR003_A_phase_of_another_coach_is_not_found()
    {
        var phase = PlanFakes.PublishablePhase(Guid.NewGuid(), Guid.NewGuid(), _student.Id, Start);
        _h.Phases.Phases.Add(phase);

        Assert.Equal(PhaseErrors.NotFound, (await CreateAsync(phase, Today.AddDays(1))).Error);
        AssertNothingSaved();
    }

    // @BR-f06b-phien-ban-giao-an-004: phase Nháp → 409 phase.version_not_running, không ghi gì
    [Fact]
    public async Task BR004_A_draft_phase_is_rejected_with_409()
    {
        var draft = PlanFakes.PublishablePhase(_h.Coach.CoachId, Guid.NewGuid(), _student.Id, Start);
        _h.Phases.Phases.Add(draft);

        var error = (await CreateAsync(draft, Today.AddDays(1))).Error!;

        Assert.Equal(("phase.version_not_running", ErrorKind.Conflict), (error.Code, error.Kind));
        AssertNothingSaved();
    }

    // @BR-f06b-phien-ban-giao-an-005: học viên đã kết thúc coaching → 409 phase.student_ended; tạm dừng vẫn chỉnh được
    [Fact]
    public async Task BR005_Ended_coaching_blocks_but_paused_does_not()
    {
        var phase = Running();
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);
        Assert.Equal(PhaseErrors.StudentEnded, (await CreateAsync(phase, Today.AddDays(1))).Error);
        AssertNothingSaved();

        PlanFakes.WithCoaching(_student, CoachingStatus.Paused);
        Assert.True((await CreateAsync(phase, Today.AddDays(1))).IsSuccess);
    }

    // @BR-f06b-phien-ban-giao-an-003: thân đổi ngày bắt đầu hoặc số tuần → 400 phase.version_dates_fixed
    [Fact]
    public async Task BR003_Changing_start_or_weeks_is_rejected()
    {
        var phase = Running();

        Assert.Equal(PhaseErrors.VersionDatesFixed, (await CreateAsync(phase, Today.AddDays(1), Body(phase) with { Weeks = 6 })).Error);
        Assert.Equal(PhaseErrors.VersionDatesFixed,
            (await CreateAsync(phase, Today.AddDays(1), Body(phase) with { StartDate = new DateOnly(2026, 11, 12) })).Error);
        AssertNothingSaved();
    }

    // @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-007: tạo bản chờ — khoá chương trình, một transaction, một lần lưu, một dòng
    // lịch sử phase.version_created của coach {"number","effectiveDate","reason"}; phase hôm nay giữ nội dung cũ
    [Fact]
    public async Task BR001_Creating_a_pending_version_saves_once_with_one_history_line()
    {
        var phase = Running();

        var result = await CreateAsync(phase, new DateOnly(2026, 11, 24));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", 1, 1), (result.Value.Goal, _h.UnitOfWork.Transactions, _h.UnitOfWork.SaveCount));
        Assert.Equal(phase.ProgramId, Assert.Single(_h.Phases.Locks));
        var entry = Assert.Single(_h.Audit.Entries);
        Assert.Equal((PhaseAudit.VersionCreated, false, phase.Id.ToString()), (entry.Action, entry.System, entry.EntityId));
        using var details = JsonDocument.Parse(entry.Details!);
        Assert.Equal((2, "2026-11-24", "vai trái mỏi"), (details.RootElement.GetProperty("number").GetInt32(),
            details.RootElement.GetProperty("effectiveDate").GetString(), details.RootElement.GetProperty("reason").GetString()));
        Assert.Equal(("Giảm tải vai", PhaseVersionStatus.Pending), (phase.PendingVersion!.Content.Goal, phase.PendingVersion.Status));
    }

    // @BR-f06b-phien-ban-giao-an-008: hiệu lực hôm nay → áp dụng ngay, hai dòng lịch sử (tạo + áp dụng) của coach
    [Fact]
    public async Task BR008_A_version_for_today_applies_now()
    {
        var phase = Running();

        var result = await CreateAsync(phase, Today);

        Assert.Equal("Giảm tải vai", result.Value.Goal);
        Assert.Equal(new[] { (PhaseAudit.VersionCreated, false), (PhaseAudit.VersionApplied, false) },
            _h.Audit.Entries.Select(e => (e.Action, e.System)));
    }

    // @BR-f06b-phien-ban-giao-an-006: thiếu lý do → DomainException (400), không lưu
    [Fact]
    public async Task BR006_A_missing_reason_is_rejected_without_saving()
    {
        var phase = Running();

        var error = await Assert.ThrowsAsync<DomainException>(() => CreateAsync(phase, Today.AddDays(1), reason: "  "));

        Assert.Equal(PhaseStateCodes.VersionReasonRequired, error.Code);
        AssertNothingSaved();
    }

    // @BR-f06b-phien-ban-giao-an-012: đã có bản chờ → 409 phase.version_pending_exists
    [Fact]
    public async Task BR012_A_second_pending_version_is_rejected_with_409()
    {
        var phase = Running();
        Assert.True((await CreateAsync(phase, new DateOnly(2026, 11, 28))).IsSuccess);

        var error = (await CreateAsync(phase, new DateOnly(2026, 12, 1), Body(phase, "Khác"))).Error!;

        Assert.Equal((PhaseStateCodes.VersionPendingExists, ErrorKind.Conflict), (error.Code, error.Kind));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~CreatePhaseVersionHandlerTests"`
Expected: FAIL biên dịch — `PhaseVersionGate`, `CreatePhaseVersionHandler`, `PhaseVersionCommand`, `PhaseErrors.VersionDatesFixed`… không tồn tại.

- [x] **Step 5: Application — lỗi, `Attempt`, audit**

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — thêm ngay sau `DateRequired` (Task 2):
```csharp
    // @BR-f06b-phien-ban-giao-an-004: phiên bản chỉ cho phase Đang chạy
    public static readonly Error VersionNotRunning =
        new(PhaseStateCodes.VersionNotRunning, "Chỉ phase đang chạy mới chỉnh được bằng phiên bản.", ErrorKind.Conflict);

    // @BR-f06b-phien-ban-giao-an-003
    public static readonly Error VersionDatesFixed =
        new("phase.version_dates_fixed", "Phiên bản không đổi được ngày bắt đầu và số tuần của phase.");

    public static readonly Error VersionEffectiveRequired = new("phase.version_effective_required", "Chọn ngày hiệu lực.");

    public static readonly Error VersionContentRequired =
        new("phase.version_content_required", "Thiếu nội dung phiên bản. Tải lại phase rồi thử lại.");
```
và trong `StateConflictCodes` thêm ba dòng sau `PhaseStateCodes.NotEditable,`:
```csharp
        PhaseStateCodes.VersionNotRunning, // @BR-f06b-phien-ban-giao-an-004
        PhaseStateCodes.VersionDateTaken, // @BR-f06b-phien-ban-giao-an-011
        PhaseStateCodes.VersionPendingExists, // @BR-f06b-phien-ban-giao-an-012
```

`backend/src/Coaching.Application/Plans/PhaseLifecycle.cs` — thêm method sau `Check`:
```csharp
    /// <summary>F06b: như <see cref="Try"/> cho method nghiệp vụ trả giá trị khác PhaseTransition (vd. Phase.CreateVersion).</summary>
    public static Result<T> Attempt<T>(Func<T> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        try
        {
            return Result<T>.Success(action());
        }
        catch (DomainException e) when (PhaseErrors.StateConflictCodes.Contains(e.Code))
        {
            return new Error(e.Code, e.Message, ErrorKind.Conflict);
        }
    }
```

`backend/src/Coaching.Application/Plans/PhaseAudit.cs` — thêm hằng ngay sau `public const string ScheduledEdited = "phase.scheduled_edited";`:
```csharp
    // @BR-f06b-phien-ban-giao-an-020: lịch sử phiên bản (Task 4 thêm VersionUpdated, VersionCancelled)
    public const string VersionCreated = "phase.version_created";
    public const string VersionApplied = "phase.version_applied";
```
và thêm method ngay sau `RecordScheduledEdit`:
```csharp
    /// <summary>@BR-f06b-phien-ban-giao-an-020: Details của dòng lịch sử phiên bản — {"number","effectiveDate","reason"} (ngày yyyy-MM-dd).</summary>
    public static string VersionDetails(PhaseVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["number"] = version.Number,
            ["effectiveDate"] = version.EffectiveDate.ToString(DateFormat, CultureInfo.InvariantCulture),
            ["reason"] = version.Reason,
        });
    }

    // @BR-f06b-phien-ban-giao-an-020: người thực hiện = coach đang đăng nhập (IAuditLog lấy từ ICurrentUser), thời điểm = IClock
    public static void RecordVersion(IAuditLog audit, string action, Phase phase, PhaseVersion version) =>
        audit.Record(action, EntityType, phase.Id.ToString(), VersionDetails(version));
```

- [x] **Step 6: `PhaseVersionGate` + `CreatePhaseVersionHandler` + DI + endpoint**

`backend/src/Coaching.Application/Plans/PhaseVersionGate.cs`:
```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-004 @ADR-f06a-phat-hanh-vong-doi-003: phần đầu chung của tạo / sửa / huỷ phiên bản, chạy TRONG transaction của lệnh:
/// nạp phase của coach (so rowversion) → Đang chạy → học viên chưa kết thúc coaching → khoá chương trình. Task 4 thêm: áp dụng bản chờ đã tới hạn.
/// </summary>
public sealed class PhaseVersionGate(IStudentRepository students, IPhaseRepository phases)
{
    public async Task<Result<Phase>> OpenAsync(Guid id, Guid coachId, byte[] version, CancellationToken ct)
    {
        // NFR-f06b-phien-ban-giao-an-003: phase của coach khác = không tồn tại; NFR-f06b-phien-ban-giao-an-002: rowversion lúc mở
        if (await phases.GetForUpdateAsync(id, coachId, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @BR-f06b-phien-ban-giao-an-004: kiểm trước học viên (như phát hành F06a)
        if (phase.Status != PhaseStatus.Running)
            return PhaseErrors.VersionNotRunning;

        // @BR-f06b-phien-ban-giao-an-005: đã kết thúc coaching → 409; tạm dừng vẫn chỉnh được
        if (await students.GetAsync(phase.StudentId, coachId, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // NFR-f06b-phien-ban-giao-an-002: tuần tự hoá mọi thao tác phiên bản / vòng đời của một chương trình
        await phases.LockProgramAsync(phase.ProgramId, ct);
        return phase;
    }

    /// <summary>@BR-f06b-phien-ban-giao-an-003: thân phiên bản phải giữ đúng ngày bắt đầu và số tuần của phase.</summary>
    public static bool ChangesDates(Phase phase, SavePhaseCommand content) =>
        content.StartDate != phase.StartDate || content.Weeks != phase.Weeks;
}
```

`backend/src/Coaching.Application/Plans/Commands/CreatePhaseVersion.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-005: thân POST/PUT …/versions — <see cref="Version"/> rowversion của phase lúc mở (bắt buộc); <see cref="Content"/> =
/// thân "Lưu phase" (phần null = giữ như bản xuất phát). Trường lạ (người tạo, thời điểm…) bị bỏ qua (@BR-f06b-phien-ban-giao-an-007).
/// </summary>
public sealed record PhaseVersionCommand(string? Version, DateOnly? EffectiveDate, string? Reason, SavePhaseCommand? Content);

/// <summary>
/// @BR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-005: tạo phiên bản cho phase Đang chạy — nội dung = thân lưu áp lên bản làm việc của
/// bản đang áp dụng; bất biến trong Phase.CreateVersion. Một transaction dưới khoá chương trình; bị từ chối ở bất kỳ bước nào → không ghi gì, không
/// dòng lịch sử (@BR-f06b-phien-ban-giao-an-020).
/// </summary>
public sealed class CreatePhaseVersionHandler(
    CurrentCoach currentCoach,
    PhaseVersionGate gate,
    PhaseContentWriter writer,
    IAuditLog audit,
    IClock clock,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, PhaseVersionCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired; // NFR-f06b-phien-ban-giao-an-002
        if (command.EffectiveDate is not { } effectiveDate)
            return PhaseErrors.VersionEffectiveRequired;
        if (command.Content is not { } content)
            return PhaseErrors.VersionContentRequired;

        try
        {
            // mọi bước nạp nằm TRONG delegate: execution strategy có thể chạy lại sau ChangeTracker.Clear()
            return await unitOfWork.ExecuteInTransactionAsync<PhaseDetailDto>(async token =>
            {
                var opened = await gate.OpenAsync(id, coach.Id, version, token);
                if (!opened.IsSuccess)
                    return opened.Error!;
                var phase = opened.Value;

                // @BR-f06b-phien-ban-giao-an-003
                if (PhaseVersionGate.ChangesDates(phase, content))
                    return PhaseErrors.VersionDatesFixed;

                // @ADR-f06b-phien-ban-giao-an-005 @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-002: mọi quy tắc nội dung F05 áp lên bản làm việc
                var working = phase.CreateWorkingCopy();
                var written = await writer.ApplyAsync(working, content, coach.Id, token);
                if (!written.IsSuccess)
                    return written.Error!;

                // @BR-f06b-phien-ban-giao-an-007: người tạo = coach đang đăng nhập, thời điểm = đồng hồ hệ thống (không lấy từ thân)
                var created = PhaseLifecycle.Attempt(() =>
                    phase.CreateVersion(working.CaptureContent(), effectiveDate, command.Reason, clock.Today, coach.UserId, clock.UtcNow));
                if (!created.IsSuccess)
                    return created.Error!;

                // @BR-f06b-phien-ban-giao-an-020: một dòng tạo (+ một dòng áp dụng khi hiệu lực hôm nay), lưu cùng unit of work
                PhaseAudit.RecordVersion(audit, PhaseAudit.VersionCreated, phase, created.Value);
                if (created.Value.Status == PhaseVersionStatus.Applied)
                    PhaseAudit.RecordVersion(audit, PhaseAudit.VersionApplied, phase, created.Value);

                await unitOfWork.SaveChangesAsync(token);
                return PhaseDetailDto.From(phase);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // NFR-f06b-phien-ban-giao-an-002: rowversion
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.VersionConflict; // NFR-f06b-phien-ban-giao-an-002: UX_PhaseVersions_* (lưới an toàn)
        }
        catch (ReferenceConstraintException e)
        {
            return PhaseWriteErrors.FromReferenceConstraint(e); // bài / thực phẩm bị xoá giữa lúc kiểm và lúc ghi (áp dụng hôm nay)
        }
    }
}
```

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm ngay sau `services.AddScoped<GetPhaseContentOnHandler>();`:
```csharp
        services.AddScoped<PhaseVersionGate>(); // @ADR-f06b-phien-ban-giao-an-004
        services.AddScoped<CreatePhaseVersionHandler>(); // @BR-f06b-phien-ban-giao-an-001
```

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — thêm ngay sau action `ContentOn`:
```csharp
    // @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-008: tạo phiên bản → 201 PhaseDetailDto (version mới); AdminOnly —
    // NFR-f06b-phien-ban-giao-an-003 (học viên 403, phase coach khác 404)
    [HttpPost("{id:guid}/versions")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateVersion(Guid id, [FromBody] PhaseVersionCommand command,
        [FromServices] CreatePhaseVersionHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, command, cancellationToken);
        return result.IsSuccess ? CreatedAtAction(nameof(Versions), new { id }, result.Value) : result.Error!.ToProblem(this);
    }
```

- [x] **Step 7: Cập nhật test tập mã 409 rồi chạy Application**

Trong `backend/tests/Coaching.Application.Tests/Plans/PhaseLifecycleMappingTests.cs`, thay test `ADR001_State_conflict_codes_are_exactly_the_five_state_codes` bằng:
```csharp
    // @ADR-f06a-phat-hanh-vong-doi-001: mã Domain map 409 — 5 mã vòng đời F06a + 3 mã phiên bản F06b (@BR-f06b-phien-ban-giao-an-004,
    // @BR-f06b-phien-ban-giao-an-011, @BR-f06b-phien-ban-giao-an-012); thêm mã trạng thái mới phải thêm vào đây
    [Fact]
    public void ADR001_State_conflict_codes_are_the_lifecycle_and_version_state_codes()
    {
        Assert.Equal(
            new[]
            {
                PhaseStateCodes.EndNotRunning, PhaseStateCodes.NotEditable, PhaseStateCodes.PublishNotDraft,
                PhaseStateCodes.PublishRunningExists, PhaseStateCodes.UnscheduleNotScheduled, PhaseStateCodes.VersionDateTaken,
                PhaseStateCodes.VersionNotRunning, PhaseStateCodes.VersionPendingExists,
            },
            PhaseErrors.StateConflictCodes.Order(StringComparer.Ordinal));
    }
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS toàn bộ (gồm 10 test `CreatePhaseVersionHandlerTests`).

- [x] **Step 8: Integration test tạo phiên bản**

Trong `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionRequests.cs`, thêm `using Coaching.Application.Plans.Commands;` và các method sau vào cuối lớp:
```csharp
    /// <summary>POST …/versions với version của <paramref name="current"/>.</summary>
    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, PhaseDetailDto current, DateOnly effectiveDate, string? reason,
        SavePhaseCommand content) =>
        client.PostAsJsonAsync(VersionsUrl(current.Id), new PhaseVersionCommand(current.Version, effectiveDate, reason, content));

    /// <summary>Thân lưu từ <paramref name="d"/> với dòng bài đầu tiên của buổi đầu đổi thành <paramref name="sets"/> set (giữ Id dòng).</summary>
    public static SavePhaseCommand WithSets(PhaseDetailDto d, int sets)
    {
        var drafts = SessionExerciseRequests.Drafts(d);
        drafts[0] = drafts[0] with { Exercises = [drafts[0].Exercises[0] with { Sets = sets }, .. drafts[0].Exercises.Skip(1)] };
        return PhaseRequests.SaveCommand(d) with { Sessions = drafts };
    }
```

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionCreateApiTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseVersionCreateApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private Task<int> VersionAuditRowsAsync(Guid phaseId) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()} AND [Action] = 'phase.version_created'");

    // @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-018: hiệu lực ngày mai → 201, Bản 2 chờ (4 set), hôm nay phase vẫn 3 set
    [Fact]
    public async Task BR001_Creating_a_version_for_tomorrow_keeps_it_pending()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));

        var response = await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(1), "vai trái mỏi", PhaseVersionRequests.WithSets(phase, 4));

        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var versions = await PhaseVersionRequests.ListAsync(admin, phase.Id);
        Assert.Equal(new[] { (2, PhaseVersionStatuses.Pending), (1, PhaseVersionStatuses.Applied) }, versions.Select(v => (v.Number, v.Status)));
        Assert.Equal(4, (await PhaseVersionRequests.DetailAsync(admin, phase.Id, versions[0].Id)).Phase.Sessions[0].Exercises[0].Sets);
        Assert.Equal(3, (await PhaseRequests.GetAsync(admin, phase.Id)).Sessions[0].Exercises[0].Sets);
        Assert.Equal(1, await VersionAuditRowsAsync(phase.Id));
    }

    // @BR-f06b-phien-ban-giao-an-008 @ADR-f06b-phien-ban-giao-an-002: hiệu lực hôm nay → phase đổi ngay, Bản 1 thành bản cũ
    [Fact]
    public async Task BR008_A_version_for_today_applies_now()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));

        var response = await PhaseVersionRequests.CreateAsync(admin, phase, Today, "vai trái mỏi", PhaseVersionRequests.WithSets(phase, 4));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(4, (await PhaseRequests.GetAsync(admin, phase.Id)).Sessions[0].Exercises[0].Sets);
        Assert.Equal(new[] { PhaseVersionStatuses.Applied, PhaseVersionStatuses.Superseded },
            (await PhaseVersionRequests.ListAsync(admin, phase.Id)).Select(v => v.Status));
    }

    // @BR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-026: đổi số tuần / thiếu lý do / không đổi gì → 400,
    // không phiên bản mới, không dòng lịch sử
    [Fact]
    public async Task BR003_BR006_BR026_Invalid_versions_are_rejected_without_history()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));

        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(1), "đổi lịch",
            PhaseVersionRequests.WithSets(phase, 4) with { Weeks = 3 }), HttpStatusCode.BadRequest, "phase.version_dates_fixed");
        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(1), "   ",
            PhaseVersionRequests.WithSets(phase, 4)), HttpStatusCode.BadRequest, "phase.version_reason_required");
        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(1), "ghi mốc",
            PhaseRequests.SaveCommand(phase)), HttpStatusCode.BadRequest, "phase.version_no_change");

        Assert.Single(await PhaseVersionRequests.ListAsync(admin, phase.Id));
        Assert.Equal(0, await VersionAuditRowsAsync(phase.Id));
    }

    // @BR-f06b-phien-ban-giao-an-007: người tạo / thời điểm trong thân bị bỏ qua — ghi coach đang đăng nhập + giờ hệ thống
    [Fact]
    public async Task BR007_Creator_and_time_in_the_body_are_ignored()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));

        var response = await admin.PostAsJsonAsync(PhaseVersionRequests.VersionsUrl(phase.Id), new
        {
            version = phase.Version,
            effectiveDate = Today.AddDays(1),
            reason = "vai trái mỏi",
            content = PhaseVersionRequests.WithSets(phase, 4),
            createdBy = "Người lạ",
            createdAt = "2020-01-01T00:00:00Z",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var v2 = (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0];
        Assert.NotEqual("Người lạ", v2.CreatedBy);
        Assert.True(Math.Abs((v2.CreatedAt - DateTimeOffset.UtcNow).TotalMinutes) < 5, v2.CreatedAt.ToString("O"));
    }

    // @BR-f06b-phien-ban-giao-an-012: đã có bản chờ → 409 phase.version_pending_exists
    [Fact]
    public async Task BR012_A_second_pending_version_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        Assert.Equal(HttpStatusCode.Created, (await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(2), "chỉnh",
            PhaseVersionRequests.WithSets(phase, 4))).StatusCode);
        var current = await PhaseRequests.GetAsync(admin, phase.Id);

        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, current, Today.AddDays(4), "chỉnh thêm",
            PhaseVersionRequests.WithSets(current, 5)), HttpStatusCode.Conflict, "phase.version_pending_exists");
    }

    // @BR-f06b-phien-ban-giao-an-004: phase Nháp → 409 phase.version_not_running
    [Fact]
    public async Task BR004_A_draft_phase_takes_no_version()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Nháp");
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(5));

        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CreateAsync(admin, draft, Today.AddDays(6), "chỉnh",
            PhaseVersionRequests.WithSets(draft, 4)), HttpStatusCode.Conflict, "phase.version_not_running");
    }

    // OQ-T3: phase Đang chạy từ trước v0.10.0 (không có phiên bản) → lần tạo đầu sinh Bản 1 (Hệ thống, hiệu lực ngày bắt đầu) rồi Bản 2
    [Fact]
    public async Task OQT3_A_running_phase_without_versions_gets_version_1_on_first_change()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Cũ");
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, Today.AddDays(-3), weeks: 2);
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");
        var running = await PhaseRequests.GetAsync(admin, draft.Id);

        Assert.Equal(HttpStatusCode.Created, (await PhaseVersionRequests.CreateAsync(admin, running, Today.AddDays(1), "chỉnh",
            PhaseVersionRequests.WithSets(running, 4))).StatusCode);

        var versions = await PhaseVersionRequests.ListAsync(admin, draft.Id);
        Assert.Equal(new[] { 2, 1 }, versions.Select(v => v.Number));
        Assert.Equal((Today.AddDays(-3), PhaseAudit.SystemActorName), (versions[1].EffectiveDate, versions[1].CreatedBy));
    }

    // NFR-f06b-phien-ban-giao-an-003: coach khác → 404, học viên → 403; phase không thêm phiên bản
    [Fact]
    public async Task NFR003_Only_the_owning_coach_creates_versions()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.NotFound, (await PhaseVersionRequests.CreateAsync(otherCoach, phase, Today.AddDays(1), "x",
            PhaseVersionRequests.WithSets(phase, 4))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PhaseVersionRequests.CreateAsync(student, phase, Today.AddDays(1), "x",
            PhaseVersionRequests.WithSets(phase, 4))).StatusCode);
        Assert.Single(await PhaseVersionRequests.ListAsync(admin, phase.Id));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseVersionCreateApiTests"`
Expected: PASS (8 test).

- [x] **Step 9: Acceptance — mở rộng `PhaseVersionApi`**

Trong `backend/tests/Coaching.Acceptance/Support/PhaseVersionApi.cs`:
1. Thêm `using System.Text.RegularExpressions;`.
2. Đổi constructor thành `public sealed class PhaseVersionApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle, PlanExerciseApi planExercises, PhaseStateSeeder seeder, MenuApi menus)`.
3. Thêm vào lớp:
```csharp
    /// <summary>Số phiên bản ngay trước lệnh Try… gần nhất (Then "không thêm phiên bản nào").</summary>
    public int CountBefore { get; private set; }

    /// <summary>Số dòng lịch sử phase ngay trước lệnh Try… gần nhất (Task 4: "lịch sử … không thêm dòng nào").</summary>
    public int HistoryBefore { get; private set; }

    /// <summary>Phase của lệnh phiên bản gần nhất (Then "tóm tắt thay đổi của Bản …" không nêu tên phase).</summary>
    public string? LastPhase { get; private set; }

    /// <summary>
    /// POST …/versions { version, effectiveDate, reason, content } — nội dung dựng từ bản đang áp dụng (GET phase) bằng <paramref name="content"/>.
    /// Ghi ctx.LastResponse. <paramref name="accessToken"/> null = phiên coach.
    /// </summary>
    public async Task<HttpResponseMessage> TryCreateAsync(string phase, Func<PhaseDetailDto, Task<SavePhaseCommand>> content,
        DateOnly effectiveDate, string? reason, string? accessToken = null)
    {
        var current = await phases.GetAsync(phase);
        CountBefore = (await ListAsync(phase)).Count;
        HistoryBefore = (await lifecycle.HistoryAsync(phase)).Count;
        LastPhase = phase;
        var body = new PhaseVersionCommand(current.Version, effectiveDate, reason, await content(current));
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/versions", body,
            accessToken ?? students.AdminToken);
        await response.Content.LoadIntoBufferAsync();
        return response;
    }

    /// <summary>
    /// Given "phase … có Bản N hiệu lực D": tạo qua API; D trước hôm nay → tua lùi đồng hồ về 00:00 giờ VN ngày D (dựng lại host), tạo, rồi tua
    /// tiến về thời điểm cũ. Assert 201 và đúng số bản.
    /// </summary>
    public async Task GivenVersionAsync(string phase, int number, DateOnly effectiveDate, Func<PhaseDetailDto, Task<SavePhaseCommand>> content)
    {
        var resume = ctx.Clock.GetUtcNow();
        var rewind = effectiveDate < Today;
        if (rewind)
            await students.MoveClockToAsync(new DateTimeOffset(effectiveDate.ToDateTime(TimeOnly.MinValue), StepText.VietnamOffset));
        var response = await TryCreateAsync(phase, content, effectiveDate, $"Dựng Bản {number}");
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        if (rewind)
            await students.MoveClockToAsync(resume);
        Assert.Contains(await ListAsync(phase), v => v.Number == number && v.EffectiveDate == effectiveDate);
    }

    /// <summary>Đổi mọi dòng <paramref name="exercise"/> thành <paramref name="sets"/> set; phase chưa có bài đó → thêm một dòng vào buổi đầu.</summary>
    public async Task<SavePhaseCommand> WithSetsAsync(PhaseDetailDto current, string exercise, int sets)
    {
        var drafts = SessionsWithSets(current, exercise, sets);
        if (!current.Sessions.SelectMany(s => s.Exercises).Any(e => e.Name == exercise))
        {
            var row = PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(exercise), sets);
            if (drafts.Count == 0)
                drafts.Add(PhaseSessionApi.NewSession("Push", 0, exercises: [row]));
            else
                drafts[0] = drafts[0] with { Exercises = [.. drafts[0].Exercises, row] };
        }
        return PhaseApi.ToCommand(current) with { Sessions = drafts };
    }

    /// <summary>"thực đơn ngày tập thêm món "Ức gà 150 g"": thêm bữa "Bữa trưa" có món đó (thực đơn dùng chung mọi ngày — F05b).</summary>
    public async Task<SavePhaseCommand> WithMealItemAsync(PhaseDetailDto current, string item)
    {
        var (food, quantity) = ParseMealItem(item);
        var foodId = await menus.EnsureFoodAsync(food, "gram");
        var meals = MenuApi.ToCommands(current.Menu).ToList();
        meals.Add(MenuApi.NewMeal("Bữa trưa", "12:00", "13:00", MenuApi.NewItem(foodId, quantity)));
        return PhaseApi.ToCommand(current) with { Meals = meals };
    }

    /// <summary>"10.000" bước mỗi ngày → chỉ tiêu bước Exact (giữ các chỉ tiêu khác).</summary>
    public static SavePhaseCommand WithSteps(PhaseDetailDto current, decimal steps) =>
        PhaseApi.ToCommand(current) with
        {
            Targets = new TargetsCommand(new TargetCommand("Exact", steps, null), Target(current.Targets.Sleep), Target(current.Targets.Water),
                Target(current.Targets.Salt), current.Targets.Weight),
        };

    public static decimal ParseSteps(string text) => decimal.Parse(text.Replace(".", "", StringComparison.Ordinal), CultureInfo.InvariantCulture);

    public static (string Food, decimal Quantity) ParseMealItem(string item)
    {
        var match = Regex.Match(item, @"^(.+) (\d+) g$");
        Assert.True(match.Success, $"Không đọc được món \"{item}\" (dạng \"Tên 150 g\").");
        return (match.Groups[1].Value, decimal.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
    }

    private static TargetCommand? Target(TargetDto? target) => target is null ? null : new TargetCommand(target.Kind, target.From, target.To);
```

- [x] **Step 10: Acceptance — `PhaseVersionCreateSteps`**

`backend/tests/Coaching.Acceptance/Steps/PhaseVersionCreateSteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06b (Task 3 sở hữu): tạo phiên bản, phiên bản dựng sẵn, nội dung theo ngày, từ chối khi tạo. Task 4–5 KHÔNG bind lại các câu ở đây.</summary>
[Binding]
public sealed class PhaseVersionCreateSteps(PhaseApi phases, PhaseVersionApi versions, PhaseLifecycleApi lifecycle)
{
    private const string Q = @"""([^""]*)""";

    private Dictionary<DateOnly, PhaseContentOnDto> _viewed = new();

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static Task<SavePhaseCommand> Done(SavePhaseCommand command) => Task.FromResult(command);

    // ---------- Given: phiên bản dựng sẵn (tạo thật qua API; ngày đã qua → tua lùi đồng hồ) ----------

    // @BR-f06b-phien-ban-giao-an-001 (tiền đề dùng chung): đổi ghi chú lịch tuần — khác mọi nội dung các When dùng
    [Given("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + "$")]
    public Task HasVersion(string phase, int number, string effective) =>
        versions.GivenVersionAsync(phase, number, Date(effective),
            current => Done(PhaseApi.ToCommand(current) with { ScheduleNote = $"Ghi chú lịch tuần của Bản {number}" }));

    [Given("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " với bài " + Q + @" (\d+) set$")]
    public Task HasVersionWithSets(string phase, int number, string effective, string exercise, int sets) =>
        versions.GivenVersionAsync(phase, number, Date(effective), current => versions.WithSetsAsync(current, exercise, sets));

    [Given("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " với tên " + Q + "$")]
    public Task HasVersionWithName(string phase, int number, string effective, string name) =>
        versions.GivenVersionAsync(phase, number, Date(effective), current => Done(PhaseApi.ToCommand(current) with { Name = name }));

    // ---------- When: tạo phiên bản ----------

    // @BR-f06b-phien-ban-giao-an-001
    [When("^coach tạo phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set, hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithSets(string phase, string exercise, int sets, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => versions.WithSetsAsync(current, exercise, sets), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-001
    [When("^coach tạo phiên bản cho phase " + Q + " với thực đơn ngày tập thêm món " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithMealItem(string phase, string item, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => versions.WithMealItemAsync(current, item), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-001
    [When("^coach tạo phiên bản cho phase " + Q + @" với chỉ tiêu bước mỗi ngày ([\d.]+) bước, hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithSteps(string phase, string steps, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => Done(PhaseVersionApi.WithSteps(current, PhaseVersionApi.ParseSteps(steps))), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-002
    [When("^coach tạo phiên bản cho phase " + Q + " với tên " + Q + ", mục tiêu " + Q + " và ghi chú lịch tuần " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithInfo(string phase, string name, string goal, string note, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => Done(PhaseApi.ToCommand(current) with { Name = name, Goal = goal, ScheduleNote = note }),
            Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-003
    [When("^coach tạo phiên bản cho phase " + Q + @" với số tuần (\d+), hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithWeeks(string phase, int weeks, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => Done(PhaseApi.ToCommand(current) with { Weeks = weeks }), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-003
    [When("^coach tạo phiên bản cho phase " + Q + " với ngày bắt đầu " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithStart(string phase, string start, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => Done(PhaseApi.ToCommand(current) with { StartDate = Date(start) }), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-026
    [When("^coach tạo phiên bản cho phase " + Q + " với nội dung y hệt Bản 1, hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateSame(string phase, string effective, string reason) =>
        versions.TryCreateAsync(phase, current => Done(PhaseApi.ToCommand(current)), Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-019
    [When("^coach tạo phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set và tên " + Q + ", hiệu lực " + Q + ", lý do " + Q + "$")]
    public Task CreateWithSetsAndName(string phase, string exercise, int sets, string name, string effective, string reason) =>
        versions.TryCreateAsync(phase, async current => await versions.WithSetsAsync(current, exercise, sets) with { Name = name },
            Date(effective), reason);

    // @BR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-020
    [When("^coach tạo phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set, hiệu lực " + Q + " mà không ghi lý do$")]
    public Task CreateWithoutReason(string phase, string exercise, int sets, string effective) =>
        versions.TryCreateAsync(phase, current => versions.WithSetsAsync(current, exercise, sets), Date(effective), null);

    // NFR-f06b-phien-ban-giao-an-003: học viên (đăng nhập bằng step F06a "học viên … đã đăng nhập") gọi /api/admin → 403
    [When("^học viên đó gọi thao tác tạo phiên bản cho phase " + Q + "$")]
    public Task StudentCreates(string phase) =>
        versions.TryCreateAsync(phase, current => Done(PhaseApi.ToCommand(current) with { Goal = "Thử" }), versions.Today.AddDays(1), "thử",
            lifecycle.StudentToken);

    // @BR-f06b-phien-ban-giao-an-017 NFR-f06b-phien-ban-giao-an-001
    [When("^coach xem phiên bản áp dụng của phase " + Q + " cho ngày " + Q + " và ngày " + Q + "$")]
    public async Task ViewAppliedOn(string phase, string first, string second)
    {
        _viewed = new Dictionary<DateOnly, PhaseContentOnDto>();
        foreach (var day in new[] { Date(first), Date(second) })
            _viewed[day] = await versions.ContentOnAsync(phase, day);
    }

    // ---------- Then ----------

    // @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-012
    [Then("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " đang chờ$")]
    public async Task PendingVersion(string phase, int number, string effective)
    {
        var version = await versions.VersionAsync(phase, number);
        Assert.Equal((Date(effective), PhaseVersionStatuses.Pending), (version.EffectiveDate, version.Status));
    }

    // @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-010
    [Then("^phase " + Q + @" có Bản (\d+) hiệu lực " + Q + " đang áp dụng$")]
    public async Task AppliedVersion(string phase, int number, string effective)
    {
        var version = await versions.VersionAsync(phase, number);
        Assert.Equal((Date(effective), PhaseVersionStatuses.Applied), (version.EffectiveDate, version.Status));
    }

    // @BR-f06b-phien-ban-giao-an-001
    [Then(@"^Bản (\d+) của phase " + Q + " có thực đơn ngày tập thêm món " + Q + "$")]
    public async Task VersionHasMealItem(int number, string phase, string item)
    {
        var (food, quantity) = PhaseVersionApi.ParseMealItem(item);
        var menu = (await versions.DetailAsync(phase, number)).Phase.Menu;
        Assert.Contains(menu.Meals.SelectMany(m => m.Items), i => i.Name == food && i.Quantity == quantity);
    }

    // @BR-f06b-phien-ban-giao-an-001
    [Then(@"^Bản (\d+) của phase " + Q + @" có chỉ tiêu bước mỗi ngày ([\d.]+) bước$")]
    public async Task VersionHasSteps(int number, string phase, string steps) =>
        Assert.Equal(new TargetDto("Exact", PhaseVersionApi.ParseSteps(steps), null), (await versions.DetailAsync(phase, number)).Phase.Targets.Steps);

    // @BR-f06b-phien-ban-giao-an-002
    [Then(@"^Bản (\d+) của phase " + Q + " có tên " + Q + ", mục tiêu " + Q + " và ghi chú lịch tuần " + Q + "$")]
    public async Task VersionHasInfo(int number, string phase, string name, string goal, string note)
    {
        var content = (await versions.DetailAsync(phase, number)).Phase;
        Assert.Equal((name, goal, note), (content.Name, content.Goal, content.ScheduleNote));
    }

    // @BR-f06b-phien-ban-giao-an-007
    [Then(@"^Bản (\d+) của phase " + Q + " do " + Q + " tạo lúc " + Q + "$")]
    public async Task VersionCreatedBy(int number, string phase, string coach, string at)
    {
        var version = await versions.VersionAsync(phase, number);
        var parts = at.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal((coach, StepText.VietnamTime(parts[0], time.Hour, time.Minute)), (version.CreatedBy, version.CreatedAt.ToOffset(StepText.VietnamOffset)));
    }

    // @BR-f06b-phien-ban-giao-an-003 … 006, 008 … 010, 026, NFR-f06b-phien-ban-giao-an-003: bị từ chối → không thêm phiên bản
    [Then("^phase " + Q + " chỉ có Bản 1$")]
    public async Task OnlyVersion1(string phase) => Assert.Equal(1, Assert.Single(await versions.ListAsync(phase)).Number);

    // @BR-f06b-phien-ban-giao-an-011 @BR-f06b-phien-ban-giao-an-012
    [Then("^phase " + Q + @" có (\d+) phiên bản$")]
    public async Task VersionCount(string phase, int count) => Assert.Equal(count, (await versions.ListAsync(phase)).Count);

    // @BR-f06b-phien-ban-giao-an-004
    [Then("^phase " + Q + " không thêm phiên bản nào$")]
    public async Task NoNewVersion(string phase) => Assert.Equal(versions.CountBefore, (await versions.ListAsync(phase)).Count);

    // @BR-f06b-phien-ban-giao-an-019: "đổi tên phase" của spec viết thường giữa câu — so không phân biệt hoa thường
    [Then(@"^tóm tắt thay đổi của Bản (\d+) gồm " + Q + " và " + Q + "$")]
    public async Task SummaryHas(int number, string first, string second)
    {
        var changes = (await versions.VersionAsync(versions.LastPhase!, number)).Changes;
        foreach (var line in new[] { first, second })
            Assert.Contains(changes, c => string.Equals(c, line, StringComparison.OrdinalIgnoreCase));
    }

    // @BR-f06b-phien-ban-giao-an-017 @BR-f06b-phien-ban-giao-an-014: đọc lại qua GET …/content?date=
    [Then("^ngày " + Q + " của phase " + Q + @" áp dụng Bản (\d+)$")]
    public async Task DayAppliesVersion(string day, string phase, int number) =>
        Assert.Equal(number, (await versions.ContentOnAsync(phase, Date(day))).VersionNumber);

    // @BR-f06b-phien-ban-giao-an-018 @BR-f06b-phien-ban-giao-an-023
    [Then("^nội dung ngày " + Q + " của phase " + Q + " có bài " + Q + @" (\d+) set$")]
    public async Task DayContentHasSets(string day, string phase, string exercise, int sets) =>
        Assert.Equal(sets, PhaseVersionApi.Row((await versions.ContentOnAsync(phase, Date(day))).Phase!, exercise).Sets);

    [Then("^việc tạo phiên bản bị từ chối vì phiên bản không đổi được ngày bắt đầu và số tuần$")]
    public Task RejectedDatesFixed() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_dates_fixed");

    [Then("^việc tạo phiên bản bị từ chối vì phase không đang chạy$")]
    public Task RejectedNotRunning() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_not_running");

    [Then("^việc tạo phiên bản bị từ chối vì học viên đã kết thúc coaching$")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    [Then("^việc tạo phiên bản bị từ chối vì thiếu lý do$")]
    public Task RejectedReasonRequired() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_reason_required");

    [Then("^việc tạo phiên bản bị từ chối vì ngày hiệu lực đã qua$")]
    public Task RejectedEffectivePast() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_effective_past");

    [Then("^việc tạo phiên bản bị từ chối vì ngày hiệu lực sau ngày kết thúc dự kiến của phase$")]
    public Task RejectedAfterEnd() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_effective_after_end");

    [Then("^việc tạo phiên bản bị từ chối vì phase đã qua ngày kết thúc dự kiến chỉ nhận hiệu lực hôm nay$")]
    public Task RejectedOverdue() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_effective_overdue_today_only");

    [Then("^việc tạo phiên bản bị từ chối vì đã có phiên bản cùng ngày hiệu lực$")]
    public Task RejectedDateTaken() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_date_taken");

    [Then("^việc tạo phiên bản bị từ chối vì phase đang có phiên bản chờ hiệu lực$")]
    public Task RejectedPendingExists() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_pending_exists");

    [Then("^việc tạo phiên bản bị từ chối vì phiên bản không có thay đổi$")]
    public Task RejectedNoChange() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_no_change");
}
```

Run: `dotnet build backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj`
Expected: Build succeeded, 0 warning.

- [x] **Step 11: Bỏ tag 24 scenario của Task 3 rồi chạy acceptance**

Trong `features/giao-an/phat-hanh/phien-ban-giao-an.feature`, xoá dòng `    @ignore @chua-lam-f06b` ngay trên mỗi scenario sau:
- BR-001: `Tạo phiên bản đổi liều một bài`; `Mọi loại nội dung đều đổi được qua phiên bản` (Outline)
- BR-002: `Đổi tên và mục tiêu phase qua phiên bản`
- BR-003: `Phiên bản đổi ngày bắt đầu hoặc số tuần bị từ chối` (Outline)
- BR-004: `Không tạo được phiên bản cho phase không đang chạy` (Outline)
- BR-005: `Học viên đang tạm dừng coaching vẫn được chỉnh giáo án`; `Học viên đã kết thúc coaching không chỉnh được giáo án`
- BR-006: `Phiên bản không có lý do bị từ chối`
- BR-007: `Phiên bản ghi người tạo và thời điểm tạo`
- BR-008: `Phiên bản có hiệu lực ngay hôm nay`; `Ngày hiệu lực đã qua bị từ chối`; `Vừa qua nửa đêm giờ Việt Nam thì hôm nay là ngày mới`
- BR-009: `Hiệu lực đúng ngày kết thúc dự kiến được nhận`; `Hiệu lực sau ngày kết thúc dự kiến bị từ chối`
- BR-010: `Phase quá ngày kết thúc dự kiến nhận phiên bản hiệu lực hôm nay`; `Phase quá ngày kết thúc dự kiến không nhận phiên bản cho ngày sau`
- BR-011: `Phiên bản trùng ngày hiệu lực với phiên bản đã có bị từ chối`
- BR-012: `Đang có phiên bản chờ thì không tạo thêm phiên bản chờ khác`; `Phiên bản đã áp dụng hôm nay không tính là phiên bản chờ`
- BR-026: `Phiên bản không thay đổi gì bị từ chối` (KHÔNG bỏ tag `Sửa phiên bản chờ về y hệt phiên bản trước bị từ chối` — Task 4)
- BR-017: `Mỗi ngày áp dụng đúng một phiên bản`
- BR-018: `Ngày đã qua giữ nội dung của phiên bản lúc đó` (KHÔNG bỏ tag `Sửa phiên bản chờ không làm đổi Bản 1` — Task 4)
- BR-019: `Tóm tắt liệt kê các thay đổi so với phiên bản trước`
- NFR-003: `Học viên không tạo được phiên bản`

Run:
```bash
grep -c "@chua-lam-f06b" features/giao-an/phat-hanh/phien-ban-giao-an.feature
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
```
Expected: `17`; acceptance PASS — thêm 28 test của `phien-ban-giao-an.feature` (24 scenario, Outline bung) đạt, không test nào Failed.

- [x] **Step 12: Chạy Domain + Application + Integration rồi commit**

```bash
dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj
dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj
dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj
git add backend/src backend/tests features/giao-an/phat-hanh/phien-ban-giao-an.feature
git commit -m "$(cat <<'EOF'
feat(plans): F06b T3 tạo phiên bản — Phase.CreateVersion, PhaseVersionGate, POST versions, lịch sử version_created

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```
Expected: cả ba PASS.

---
### Task 4: Sửa / huỷ bản chờ, áp dụng bản tới hạn, kết thúc đánh dấu chưa áp dụng, lịch sử phiên bản

**Files:**
- Modify: `backend/src/Coaching.Domain/Plans/{Phase.cs, PhaseVersion.cs, PhaseTransition.cs, IPhaseRepository.cs}`
- Create: `backend/src/Coaching.Application/Plans/Commands/{UpdatePhaseVersion.cs, CancelPhaseVersion.cs}`
- Modify: `backend/src/Coaching.Application/Plans/{PhaseVersionGate.cs, PhaseActivation.cs, PhaseAudit.cs, PhaseDtos.cs, PhaseErrors.cs}`, `backend/src/Coaching.Application/Plans/Commands/EndPhase.cs`, `backend/src/Coaching.Application/Plans/Queries/ListPhases.cs`, `backend/src/Coaching.Application/DependencyInjection.cs`
- Modify: `backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs`, `backend/src/Coaching.Infrastructure/Plans/PhaseActivationWorker.cs`, `backend/src/Coaching.Infrastructure/Audit/PhaseHistoryReader.cs`
- Modify: `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/PhaseVersionEditTests.cs`, `backend/tests/Coaching.Application.Tests/Plans/EditPhaseVersionHandlerTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionEditApiTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseVersionEditSteps.cs`
- Test (M): `backend/tests/Coaching.Application.Tests/Plans/{PlanFakes.cs, PhaseActivationTests.cs, VersionHandlers.cs, PhaseLifecycleMappingTests.cs}`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionRequests.cs`, `backend/tests/Coaching.Acceptance/Support/PhaseVersionApi.cs`, `features/giao-an/phat-hanh/phien-ban-giao-an.feature`

**Interfaces:**
- Consumes: Task 2 — `PhaseVersion`, `Phase.ApplyContent/VersionOn/LatestContent/CreateWorkingCopy`, `PhaseActivation.ActivateDueAsync/CatchUpAsync`, `IPhaseRepository.LoadContentAsync`, `PhaseVersionRequests`, `PhaseVersionApi`; Task 3 — `Phase.CreateVersion` + private `Apply`, `EnsureRunningForVersion`, `VersionReason`, `CheckEffectiveDate`, `CheckDateFree`, `PreviousOf`, `ChangesFrom`; `PhaseVersionCommand`, `PhaseVersionGate`, `PhaseLifecycle.Attempt`, `PhaseAudit.VersionCreated/VersionApplied/VersionDetails/RecordVersion`, `VersionHandlers`, `PhaseVersionRequests.CreateAsync/WithSets`, `PhaseVersionApi.TryCreateAsync/WithSetsAsync/HistoryBefore/LastPhase`; có sẵn — `PhaseHistoryItemDto`, `PhaseAuditDetails`, `PhaseActivationWorker.RunOnceAsync`, `PhaseLifecycleApi.HistoryAsync`.
- Produces:
  ```csharp
  // ── Domain ──────────────────────────────────────────────────────────────────────────────────────
  PhaseStateCodes.VersionLocked = "phase.version_locked";        // 409
  PhaseStateCodes.VersionNotFound = "phase.version_not_found";   // handler kiểm trước (404); Domain phòng thủ
  PhaseVersion: internal void Revise(PhaseContent content, IReadOnlyList<string> changes, DateOnly effectiveDate, string reason, DateTimeOffset at);
                internal void Cancel(DateTimeOffset at); internal void MarkNotApplied();
  Phase: public PhaseVersion UpdatePendingVersion(Guid versionId, PhaseContent content, DateOnly effectiveDate, string? reason, DateOnly today, DateTimeOffset now);
         public PhaseVersion CancelPendingVersion(Guid versionId, DateOnly today, DateTimeOffset now);
         public PhaseVersion? ApplyDueVersion(DateOnly today);   // Running + Pending ngày ≤ hôm nay → Applied + ApplyContent; idempotent
         public bool HasDueVersion(DateOnly today);
         End(today): áp bản tới hạn trước, rồi mọi Pending còn lại → NotApplied (BR-016)
         CreateVersion: gọi ApplyDueVersion(today) sau kiểm Running (phòng thủ)
  IPhaseRepository: Task<IReadOnlyList<Guid>> ListProgramsWithDueVersionsAsync(DateOnly today, CancellationToken ct = default);  // không lọc coach — chỉ worker
                    Task<bool> HasDueVersionsAsync(Guid phaseId, DateOnly today, CancellationToken ct = default);

  // ── Application ─────────────────────────────────────────────────────────────────────────────────
  PhaseActivation: public PhaseVersion? ApplyDueVersion(Phase phase, DateOnly today);   // + audit Hệ thống phase.version_applied; không lưu
                   RunAsync: sau ActivateDueAsync, mọi phase Running của chương trình → LoadContentAsync + ApplyDueVersion; có thay đổi → lưu, true
                   CatchUpAsync: tới hẹn tự chạy HOẶC phase.HasDueVersion(today) → RunAsync + reload
  public sealed class PhaseVersionGate(IStudentRepository students, IPhaseRepository phases, PhaseActivation activation, IClock clock, IUnitOfWork unitOfWork)
  //   OpenAsync: … khoá → ApplyDueVersion (có áp → SaveChanges ngay, cùng transaction)
  public sealed class UpdatePhaseVersionHandler(CurrentCoach, PhaseVersionGate, PhaseContentWriter, IAuditLog, IClock, IUnitOfWork)
  { public Task<Result<PhaseDetailDto>> HandleAsync(Guid id, Guid versionId, PhaseVersionCommand command, CancellationToken ct = default); }
  public sealed record CancelPhaseVersionCommand(string? Version);
  public sealed class CancelPhaseVersionHandler(CurrentCoach, PhaseVersionGate, IAuditLog, IClock, IUnitOfWork)
  { public Task<Result<PhaseDetailDto>> HandleAsync(Guid id, Guid versionId, CancelPhaseVersionCommand command, CancellationToken ct = default); }
  PhaseAudit: VersionUpdated = "phase.version_updated", VersionCancelled = "phase.version_cancelled",
              void RecordVersionSystem(IAuditLog, string action, Phase, PhaseVersion);
  PhaseAuditDetails(string? From, string? To, DateOnly? StartDate, DateOnly? EndedOn, string? Reason = null, int? Number = null, DateOnly? EffectiveDate = null)
  PhaseHistoryItemDto(…, string? Reason = null, int? VersionNumber = null, DateOnly? EffectiveDate = null)
  PhaseErrors.StateConflictCodes += VersionLocked
  // Api: PUT /api/admin/phases/{id}/versions/{versionId} → 200 PhaseDetailDto; POST …/versions/{versionId}/cancel { version } → 200 PhaseDetailDto
  ```
  Test helpers: `PhaseVersionRequests.UpdateAsync/CancelAsync`; `PhaseVersionApi.TryUpdateAsync/TryCancelAsync/CreateConcurrentlyAsync/ConcurrentStatuses`.

**Owns:** `@BR-f06b-phien-ban-giao-an-013`, `@BR-f06b-phien-ban-giao-an-014`, `@BR-f06b-phien-ban-giao-an-015`, `@BR-f06b-phien-ban-giao-an-016`, `@BR-f06b-phien-ban-giao-an-020` | `@ADR-f06b-phien-ban-giao-an-003` · NFR: `NFR-f06b-phien-ban-giao-an-002`

**Lệch / Giả định:**
- `PhaseVersionGate` lưu ngay sau khi áp bản tới hạn (cùng transaction): EF không biết `UX_PhaseVersions_PhaseId_Pending` (index chỉ ở Liquibase) nên trong MỘT lần lưu có thể INSERT bản chờ mới trước khi UPDATE bản chờ cũ thành Applied → vi phạm index. Cùng lý do lần lưu hai bước của `EndPhaseHandler` F06a.
- Tech-design ghi "nhãn tiếng Việt cho 4 action phiên bản" trong `PhaseHistoryReader`; reader hiện chưa trả nhãn cho action nào (chưa có màn lịch sử — F10), nên Task 4 chỉ thêm số bản + ngày hiệu lực (+ lý do sẵn có) vào `PhaseHistoryItemDto` — đủ cho BR-020.
- `ListPhases` kiểm bản chờ tới hạn bằng một truy vấn EXISTS theo phase Đang chạy (index `IX_PhaseVersions_Status_EffectiveDate`).

**Step binding (Reqnroll)** — file mới `PhaseVersionEditSteps.cs`, `Q = @"""([^""]*)"""`:

| Keyword | Regex | Method |
|---|---|---|
| When | `@"^coach sửa Bản (\d+) của phase " + Q + " về bài " + Q + @" (\d+) set$"` | `UpdateBack` |
| When | `@"^coach sửa Bản (\d+) của phase " + Q + " thành bài " + Q + @" (\d+) set, hiệu lực " + Q + "$"` | `UpdateSetsAndDate` |
| When | `@"^coach sửa Bản (\d+) của phase " + Q + " thành bài " + Q + @" (\d+) set$"` | `UpdateSets` |
| When | `@"^coach sửa ngày hiệu lực Bản (\d+) của phase " + Q + " thành " + Q + "$"` | `UpdateDate` |
| When | `@"^coach huỷ Bản (\d+) của phase " + Q + "$"` | `Cancel` |
| Given | `@"^coach đã huỷ Bản (\d+) của phase " + Q + "$"` | `Cancelled` |
| When | `"^coach tạo đồng thời hai phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set, hiệu lực " + Q + " và " + Q + "$"` | `CreateConcurrently` |
| Then | `@"^Bản (\d+) của phase " + Q + " có bài " + Q + @" (\d+) set, hiệu lực " + Q + "$"` | `VersionHasSetsFrom` |
| Then | `@"^Bản (\d+) của phase " + Q + " vẫn có bài " + Q + @" (\d+) set$"` | `VersionStillHasSets` |
| Then | `@"^Bản (\d+) của phase " + Q + " vẫn hiệu lực " + Q + "$"` | `VersionStillFrom` |
| Then | `@"^Bản (\d+) của phase " + Q + " ở trạng thái chưa áp dụng$"` | `VersionNotApplied` |
| Then | `"^ngày " + Q + " của phase " + Q + @" không áp dụng Bản (\d+)$"` | `DayDoesNotApplyVersion` |
| Then | `"^phase " + Q + " vẫn có Bản 1$"` | `StillHasVersion1` |
| Then | `"^việc sửa phiên bản bị từ chối vì phiên bản không có thay đổi$"` | `UpdateRejectedNoChange` |
| Then | `"^việc sửa phiên bản bị từ chối vì ngày hiệu lực đã qua$"` | `UpdateRejectedPast` |
| Then | `"^việc sửa phiên bản bị từ chối vì phiên bản đã có hiệu lực$"` | `UpdateRejectedLocked` |
| Then | `"^việc huỷ phiên bản bị từ chối vì phiên bản đã có hiệu lực$"` | `CancelRejectedLocked` |
| Then | `"^lịch sử của phase " + Q + @" có dòng tạo Bản (\d+) hiệu lực " + Q + ", lý do " + Q + ", của " + Q + " lúc " + Q + "$"` | `HistoryCreated` |
| Then | `"^lịch sử của phase " + Q + @" có dòng huỷ Bản (\d+) hiệu lực " + Q + " của " + Q + " lúc " + Q + "$"` | `HistoryCancelled` |
| Then | `"^lịch sử của phase " + Q + " không thêm dòng nào$"` | `HistoryUnchanged` |
| Then | `"^một lần tạo thành công, lần còn lại bị từ chối vì xung đột$"` | `OneWinsOneConflicts` |
| Then | `"^phase " + Q + " có đúng một phiên bản chờ hiệu lực$"` | `ExactlyOnePending` |

- [x] **Step 1: Domain test sửa / huỷ / áp dụng / kết thúc (đỏ)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseVersionEditTests.cs`:
```csharp
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>"Hôm nay" 23/11/2026; phase 2 Đang chạy từ 10/11 (4 tuần), Bản 1 "Bench press" 3 set.</summary>
public sealed class PhaseVersionEditTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 40, 0, TimeSpan.FromHours(7));
    private static readonly DateTimeOffset Later = new(2026, 11, 23, 11, 0, 0, TimeSpan.FromHours(7));
    private static readonly Guid Coach = Guid.NewGuid();

    private static DomainException ErrorOf(Action action) => Assert.Throws<DomainException>(action);

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static Phase Running()
    {
        var phase = PhaseFixtures.Publishable(Start, name: "Phase 2");
        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);
        return phase;
    }

    private static PhaseContent WithSets(PhaseContent c, int sets) =>
        c with
        {
            Sessions = [c.Sessions[0] with { Exercises = [c.Sessions[0].Exercises[0] with { Dose = c.Sessions[0].Exercises[0].Dose with { Sets = sets } }] },
                .. c.Sessions.Skip(1)],
        };

    private static int SetsOf(PhaseContent c) => c.Sessions[0].Exercises[0].Dose.Sets;

    private static int SetsOf(Phase p) => p.Sessions[0].Exercises[0].Dose.Sets;

    private static PhaseVersion Pending(Phase phase, DateOnly effective, int sets = 4) =>
        phase.CreateVersion(WithSets(phase.CaptureContent(), sets), effective, "vai trái mỏi", Today, Coach, Now);

    private static PhaseVersion Update(Phase phase, PhaseVersion version, int sets, DateOnly? effective = null, DateOnly? today = null) =>
        phase.UpdatePendingVersion(version.Id, WithSets(version.Content, sets), effective ?? version.EffectiveDate, version.Reason, today ?? Today, Later);

    // @BR-f06b-phien-ban-giao-an-013: bản chờ sửa được nội dung, ngày hiệu lực, lý do — vẫn là Bản 2, ghi thời điểm sửa
    [Fact]
    public void BR013_A_pending_version_can_change_content_and_date()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 28));

        Update(phase, v2, 5, D(11, 30));

        Assert.Equal((2, D(11, 30), 5, Later), (v2.Number, v2.EffectiveDate, SetsOf(v2.Content), v2.UpdatedAt!.Value));
        Assert.Equal(new[] { "Bench press: 3 → 5 set" }, v2.Changes);
        Assert.Equal((1, 2), (phase.VersionOn(D(11, 28))!.Number, phase.VersionOn(D(11, 30))!.Number));
    }

    // @BR-f06b-phien-ban-giao-an-013: đổi ngày hiệu lực về trước hôm nay → từ chối, bản chờ giữ nguyên; đổi về hôm nay → áp dụng ngay
    [Fact]
    public void BR013_Moving_a_pending_version_to_the_past_is_rejected_and_to_today_applies_it()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 28));

        Assert.Equal(PhaseStateCodes.VersionEffectivePast, ErrorOf(() => Update(phase, v2, 4, D(11, 20))).Code);
        Assert.Equal((D(11, 28), 4), (v2.EffectiveDate, SetsOf(v2.Content)));

        Update(phase, v2, 5, Today);

        Assert.Equal((PhaseVersionStatus.Applied, 5), (v2.Status, SetsOf(phase)));
    }

    // @BR-f06b-phien-ban-giao-an-014: huỷ bản chờ → Đã huỷ, không bao giờ áp dụng; ngày hiệu lực của nó dùng bản trước
    [Fact]
    public void BR014_A_cancelled_version_never_applies()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 28));

        phase.CancelPendingVersion(v2.Id, Today, Later);

        Assert.Equal((PhaseVersionStatus.Cancelled, Later), (v2.Status, v2.UpdatedAt!.Value));
        Assert.Equal(1, phase.VersionOn(D(11, 28))!.Number);
        Assert.Null(phase.ApplyDueVersion(D(11, 28)));
        Assert.Equal(3, SetsOf(phase));
    }

    // @BR-f06b-phien-ban-giao-an-015: bản đã tới ngày hiệu lực (kể cả Bản 1) không sửa, không huỷ; bản đã huỷ cũng không
    [Fact]
    public void BR015_Versions_in_effect_are_locked()
    {
        var phase = Running();
        var v1 = phase.Versions[0];
        var v2 = Pending(phase, Today);

        Assert.Equal(PhaseStateCodes.VersionLocked, ErrorOf(() => Update(phase, v2, 5)).Code);
        Assert.Equal(PhaseStateCodes.VersionLocked, ErrorOf(() => phase.CancelPendingVersion(v1.Id, Today, Later)).Code);
        var v3 = Pending(phase, D(11, 28), sets: 5);
        phase.CancelPendingVersion(v3.Id, Today, Later);
        Assert.Equal(PhaseStateCodes.VersionLocked, ErrorOf(() => phase.CancelPendingVersion(v3.Id, Today, Later)).Code);
        Assert.Equal(PhaseStateCodes.VersionNotFound, ErrorOf(() => phase.CancelPendingVersion(Guid.NewGuid(), Today, Later)).Code);
        Assert.Equal(4, SetsOf(v2.Content));
    }

    // @BR-f06b-phien-ban-giao-an-015: hôm nay 24/11, bản hiệu lực 24/11 (đã tới hạn) → không sửa được
    [Fact]
    public void BR015_A_pending_version_reaching_its_date_is_locked()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 24));

        Assert.Equal(PhaseStateCodes.VersionLocked, ErrorOf(() => Update(phase, v2, 5, today: D(11, 24))).Code);
        Assert.Equal(PhaseVersionStatus.Applied, v2.Status); // lệnh áp dụng bản tới hạn trước khi kiểm
    }

    // @BR-f06b-phien-ban-giao-an-026 @BR-f06b-phien-ban-giao-an-018: sửa bản chờ về y hệt Bản 1 → từ chối; sửa bản chờ không đổi Bản 1
    [Fact]
    public void BR026_Updating_back_to_the_previous_content_is_rejected_and_version_1_never_changes()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 28));

        Assert.Equal(PhaseStateCodes.VersionNoChange, ErrorOf(() => Update(phase, v2, 3)).Code);
        Update(phase, v2, 5);
        Assert.Equal((3, 5), (SetsOf(phase.Versions[0].Content), SetsOf(v2.Content)));
    }

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-017: tới ngày hiệu lực → áp dụng (bảng nội dung = bản đó); gọi lại không đổi gì
    [Fact]
    public void ADR003_A_due_version_is_applied_once()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 24));

        Assert.Null(phase.ApplyDueVersion(Today));
        Assert.True(phase.HasDueVersion(D(11, 24)));
        Assert.Same(v2, phase.ApplyDueVersion(D(11, 24)));
        Assert.Null(phase.ApplyDueVersion(D(11, 24)));

        Assert.Equal((PhaseVersionStatus.Applied, 4, false), (v2.Status, SetsOf(phase), phase.HasDueVersion(D(11, 24))));
    }

    // @BR-f06b-phien-ban-giao-an-016: kết thúc 26/11 khi còn bản chờ 28/11 → bản đó "chưa áp dụng", ngày 28/11 không dùng nó
    [Fact]
    public void BR016_Ending_marks_pending_versions_not_applied()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 28));

        phase.End(D(11, 26));

        Assert.Equal(PhaseVersionStatus.NotApplied, v2.Status);
        Assert.Equal(1, phase.VersionOn(D(11, 28))!.Number);
        Assert.Equal(3, SetsOf(phase));
    }

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-024 (Task 5 sở hữu): kết thúc 26/11 mà bản 24/11 chưa kịp áp dụng → áp dụng trước
    [Fact]
    public void ADR003_Ending_first_applies_a_due_version()
    {
        var phase = Running();
        var v2 = Pending(phase, D(11, 24));

        phase.End(D(11, 26));

        Assert.Equal((PhaseVersionStatus.Applied, 4), (v2.Status, SetsOf(phase)));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseVersionEditTests"`
Expected: FAIL biên dịch — `UpdatePendingVersion`, `CancelPendingVersion`, `ApplyDueVersion`, `HasDueVersion`, `PhaseStateCodes.VersionLocked` không tồn tại.

- [x] **Step 2: Domain — mã lỗi, `PhaseVersion`, `Phase`**

`backend/src/Coaching.Domain/Plans/PhaseTransition.cs` — thêm vào cuối `PhaseStateCodes`:
```csharp
    public const string VersionLocked = "phase.version_locked"; // @BR-f06b-phien-ban-giao-an-015 — 409
    public const string VersionNotFound = "phase.version_not_found"; // handler kiểm trước (404); Domain phòng thủ
```

`backend/src/Coaching.Domain/Plans/PhaseVersion.cs` — thêm sau `MarkApplied()`:
```csharp
    /// <summary>@BR-f06b-phien-ban-giao-an-013: sửa bản chờ — nội dung, tóm tắt (so lại bản liền trước), ngày hiệu lực, lý do; ghi thời điểm sửa.</summary>
    internal void Revise(PhaseContent content, IReadOnlyList<string> changes, DateOnly effectiveDate, string reason, DateTimeOffset at)
    {
        Content = content;
        Changes = changes;
        EffectiveDate = effectiveDate;
        Reason = reason;
        UpdatedAt = at;
    }

    /// <summary>@BR-f06b-phien-ban-giao-an-014: huỷ — không bao giờ được áp dụng.</summary>
    internal void Cancel(DateTimeOffset at)
    {
        Status = PhaseVersionStatus.Cancelled;
        UpdatedAt = at;
    }

    /// <summary>@BR-f06b-phien-ban-giao-an-016: phase kết thúc trước ngày hiệu lực.</summary>
    internal void MarkNotApplied() => Status = PhaseVersionStatus.NotApplied;
```

`backend/src/Coaching.Domain/Plans/Phase.cs`:
1. Trong `CreateVersion`, ngay sau dòng `EnsureRunningForVersion();` thêm:
```csharp
        // @ADR-f06b-phien-ban-giao-an-003: bản chờ đã tới hạn mà chưa áp dụng → áp dụng trước (lệnh đã làm qua PhaseVersionGate — phòng thủ)
        ApplyDueVersion(today);
```
2. Thay toàn bộ method `End` bằng:
```csharp
    public PhaseTransition End(DateOnly today)
    {
        if (Status != PhaseStatus.Running)
            throw new DomainException(PhaseStateCodes.EndNotRunning, "Chỉ kết thúc được phase đang chạy.");

        // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-024: bản chờ đã tới hạn mà chưa áp dụng → áp dụng trước khi kết thúc
        ApplyDueVersion(today);
        Status = PhaseStatus.Ended;
        EndedOn = today;
        // @BR-f06b-phien-ban-giao-an-016: bản chờ còn lại không bao giờ được áp dụng
        foreach (var pending in _versions.Where(v => v.Status == PhaseVersionStatus.Pending))
            pending.MarkNotApplied();
        return new PhaseTransition(PhaseStatus.Running, PhaseStatus.Ended, StartDate, today);
    }
```
3. Thêm khối sau ngay sau method `CreateVersion`:
```csharp
    /// <summary>
    /// @BR-f06b-phien-ban-giao-an-013 @BR-f06b-phien-ban-giao-an-015: sửa bản chờ (ngày hiệu lực sau hôm nay) — kiểm như tạo (lý do, ngày, trùng ngày,
    /// khác bản liền trước); đổi ngày về hôm nay → áp dụng ngay. Bản khác không đổi (@BR-f06b-phien-ban-giao-an-018).
    /// </summary>
    public PhaseVersion UpdatePendingVersion(Guid versionId, PhaseContent content, DateOnly effectiveDate, string? reason, DateOnly today,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        EnsureRunningForVersion();
        ApplyDueVersion(today);
        var version = EditablePending(versionId, today);
        var text = VersionReason(reason);
        CheckEffectiveDate(effectiveDate, today);
        CheckDateFree(effectiveDate, except: version.Id);
        // @BR-f06b-phien-ban-giao-an-026
        var changes = ChangesFrom(PreviousOf(effectiveDate, except: version.Id), content);
        version.Revise(content, changes, effectiveDate, text, now);
        if (effectiveDate == today)
            Apply(version);
        return version;
    }

    /// <summary>@BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-015: huỷ bản chờ (ngày hiệu lực sau hôm nay).</summary>
    public PhaseVersion CancelPendingVersion(Guid versionId, DateOnly today, DateTimeOffset now)
    {
        EnsureRunningForVersion();
        ApplyDueVersion(today);
        var version = EditablePending(versionId, today);
        version.Cancel(now);
        return version;
    }

    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-017: bản chờ có ngày hiệu lực ≤ hôm nay → Applied + bảng nội dung = bản đó (từ 00:00
    /// giờ VN ngày hiệu lực). Chỉ phase Đang chạy; gọi lại không đổi gì (idempotent). null = không có bản tới hạn.
    /// </summary>
    public PhaseVersion? ApplyDueVersion(DateOnly today)
    {
        if (Status != PhaseStatus.Running)
            return null;
        var due = _versions.Where(v => v.Status == PhaseVersionStatus.Pending && v.EffectiveDate <= today).MaxBy(v => v.EffectiveDate);
        if (due is null)
            return null;
        Apply(due);
        return due;
    }

    /// <summary>@ADR-f06b-phien-ban-giao-an-003: có bản chờ tới hạn chưa áp dụng (đọc → tính lại).</summary>
    public bool HasDueVersion(DateOnly today) =>
        Status == PhaseStatus.Running && _versions.Any(v => v.Status == PhaseVersionStatus.Pending && v.EffectiveDate <= today);

    // @BR-f06b-phien-ban-giao-an-015: chỉ bản Pending có ngày hiệu lực SAU hôm nay sửa / huỷ được
    private PhaseVersion EditablePending(Guid versionId, DateOnly today)
    {
        var version = _versions.FirstOrDefault(v => v.Id == versionId)
            ?? throw new DomainException(PhaseStateCodes.VersionNotFound, "Không tìm thấy phiên bản.");
        if (version.Status != PhaseVersionStatus.Pending || version.EffectiveDate <= today)
            throw new DomainException(PhaseStateCodes.VersionLocked,
                "Phiên bản đã có hiệu lực hoặc không còn chờ nên không sửa, không huỷ được. Muốn đổi, tạo phiên bản mới.");
        return version;
    }
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
Expected: PASS toàn bộ (gồm 9 test `PhaseVersionEditTests`; `PhaseEndTests` F06a không đổi).

- [x] **Step 3: Repository — truy vấn bản chờ tới hạn**

`backend/src/Coaching.Domain/Plans/IPhaseRepository.cs` — thêm ngay sau `ListProgramsWithDueScheduledAsync`:
```csharp
    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-003: chương trình có phase Đang chạy với phiên bản chờ hiệu lực ≤ <paramref name="today"/>. KHÔNG lọc coach — chỉ worker
    /// (Hệ thống) gọi, không lộ ra endpoint.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListProgramsWithDueVersionsAsync(DateOnly today, CancellationToken ct = default);

    /// <summary>@ADR-f06b-phien-ban-giao-an-003: phase (đã lọc coach ở lệnh gọi) có phiên bản chờ hiệu lực ≤ <paramref name="today"/>.</summary>
    Task<bool> HasDueVersionsAsync(Guid phaseId, DateOnly today, CancellationToken ct = default);
```

`backend/src/Coaching.Infrastructure/Persistence/Repositories/PhaseRepository.cs` — thêm ngay sau `ListProgramsWithDueScheduledAsync`:
```csharp
    // @ADR-f06b-phien-ban-giao-an-003: theo IX_PhaseVersions_Status_EffectiveDate (INCLUDE PhaseId), không lọc coach
    public async Task<IReadOnlyList<Guid>> ListProgramsWithDueVersionsAsync(DateOnly today, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.Status == PhaseStatus.Running
                && p.Versions.Any(v => v.Status == PhaseVersionStatus.Pending && v.EffectiveDate <= today))
            .Select(p => p.ProgramId)
            .Distinct()
            .ToListAsync(ct);

    public Task<bool> HasDueVersionsAsync(Guid phaseId, DateOnly today, CancellationToken ct = default) =>
        db.Set<PhaseVersion>().AnyAsync(v => v.PhaseId == phaseId && v.Status == PhaseVersionStatus.Pending && v.EffectiveDate <= today, ct);
```

Fake trong Application.Tests:
- `PlanFakes.cs` → `FakePhaseRepository` thêm:
```csharp
    public Task<IReadOnlyList<Guid>> ListProgramsWithDueVersionsAsync(DateOnly today, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<bool> HasDueVersionsAsync(Guid phaseId, DateOnly today, CancellationToken ct = default) =>
        Task.FromResult(Phases.Any(p => p.Id == phaseId && p.HasDueVersion(today)));
```
- `PhaseActivationTests.cs` → `LifecyclePhaseRepository` thêm:
```csharp
    public Task<IReadOnlyList<Guid>> ListProgramsWithDueVersionsAsync(DateOnly today, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(Program.Where(p => p.HasDueVersion(today)).Select(p => p.ProgramId).Distinct().ToList());

    public Task<bool> HasDueVersionsAsync(Guid phaseId, DateOnly today, CancellationToken ct = default) =>
        Task.FromResult(Program.Any(p => p.Id == phaseId && p.HasDueVersion(today)));
```

- [x] **Step 4: Application test sửa / huỷ / áp dụng (đỏ)**

Trong `backend/tests/Coaching.Application.Tests/Plans/VersionHandlers.cs`, thay `Gate` và thêm hai factory:
```csharp
    public PhaseActivation Activation(DateOnly today) =>
        new(new FakeClock(today), UnitOfWork, new FakeProgramRepository(), Students, Phases, Audit);

    public PhaseVersionGate Gate(DateOnly today) => new(Students, Phases, Activation(today), new FakeClock(today), UnitOfWork);

    public UpdatePhaseVersionHandler Update(DateOnly today) =>
        new(Coach.Coach, Gate(today), Writer(), Audit, new FakeClock(today), UnitOfWork);

    public CancelPhaseVersionHandler Cancel(DateOnly today) => new(Coach.Coach, Gate(today), Audit, new FakeClock(today), UnitOfWork);
```

`backend/tests/Coaching.Application.Tests/Plans/EditPhaseVersionHandlerTests.cs`:
```csharp
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class EditPhaseVersionHandlerTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private const string AnyVersion = "AQ==";

    private readonly VersionHandlers _h = new();
    private readonly Student _student;

    public EditPhaseVersionHandlerTests()
    {
        _student = PlanFakes.Student(_h.Coach.CoachId);
        _h.Students.Students.Add(_student);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static SavePhaseCommand Body(Phase p, string goal) =>
        new(p.Name, p.StartDate, p.Weeks, p.SessionsPerWeek, goal, p.ScheduleNote, null, AnyVersion);

    /// <summary>Phase 2 Đang chạy + Bản 2 chờ hiệu lực <paramref name="effective"/> (mục tiêu "Giảm tải vai"), tạo qua handler lúc hôm nay 23/11.</summary>
    private async Task<(Phase Phase, PhaseVersion V2)> RunningWithPendingAsync(DateOnly effective)
    {
        var phase = PlanFakes.PublishablePhase(_h.Coach.CoachId, Guid.NewGuid(), _student.Id, Start, name: "Phase 2");
        phase.Publish(Today, programHasRunning: false, startToday: false);
        _h.Phases.Phases.Add(phase);
        var created = await _h.Create(Today).HandleAsync(phase.Id, new PhaseVersionCommand(AnyVersion, effective, "vai trái mỏi", Body(phase, "Giảm tải vai")));
        Assert.True(created.IsSuccess, created.Error?.Code);
        _h.Audit.Entries.Clear();
        return (phase, phase.PendingVersion!);
    }

    // @BR-f06b-phien-ban-giao-an-013 @BR-f06b-phien-ban-giao-an-020: sửa bản chờ → nội dung + ngày mới, một dòng lịch sử phase.version_updated của coach
    [Fact]
    public async Task BR013_Updating_a_pending_version_records_one_history_line()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 28));

        var result = await _h.Update(Today).HandleAsync(phase.Id, v2.Id,
            new PhaseVersionCommand(AnyVersion, D(11, 30), "vai trái mỏi", Body(phase, "Giảm tải vai, thêm cardio")));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((D(11, 30), "Giảm tải vai, thêm cardio"), (v2.EffectiveDate, v2.Content.Goal));
        Assert.Equal(new[] { (PhaseAudit.VersionUpdated, false) }, _h.Audit.Entries.Select(e => (e.Action, e.System)));
    }

    // @BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-020: huỷ bản chờ → Đã huỷ, một dòng phase.version_cancelled của coach
    [Fact]
    public async Task BR014_Cancelling_a_pending_version_records_one_history_line()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 28));

        var result = await _h.Cancel(Today).HandleAsync(phase.Id, v2.Id, new CancelPhaseVersionCommand(AnyVersion));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(PhaseVersionStatus.Cancelled, v2.Status);
        Assert.Equal(new[] { (PhaseAudit.VersionCancelled, false) }, _h.Audit.Entries.Select(e => (e.Action, e.System)));
    }

    // @BR-f06b-phien-ban-giao-an-015: huỷ Bản 1 → 409 phase.version_locked, không lịch sử; phiên bản lạ → 404 phase.version_not_found
    [Fact]
    public async Task BR015_Versions_in_effect_are_locked_and_unknown_versions_are_not_found()
    {
        var (phase, _) = await RunningWithPendingAsync(D(11, 28));
        var saves = _h.UnitOfWork.SaveCount;

        var locked = (await _h.Cancel(Today).HandleAsync(phase.Id, phase.Versions[0].Id, new CancelPhaseVersionCommand(AnyVersion))).Error!;
        var missing = (await _h.Cancel(Today).HandleAsync(phase.Id, Guid.NewGuid(), new CancelPhaseVersionCommand(AnyVersion))).Error!;

        Assert.Equal((PhaseStateCodes.VersionLocked, ErrorKind.Conflict), (locked.Code, locked.Kind));
        Assert.Equal(PhaseErrors.VersionNotFound, missing);
        Assert.Equal(saves, _h.UnitOfWork.SaveCount);
        Assert.Empty(_h.Audit.Entries);
    }

    // @ADR-f06b-phien-ban-giao-an-003: hôm nay 24/11, bản chờ 24/11 chưa áp dụng → cổng lệnh áp dụng trước (Hệ thống, lưu ngay) rồi mới tạo Bản 3
    [Fact]
    public async Task ADR003_The_gate_applies_a_due_version_before_the_command()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 24));
        var saves = _h.UnitOfWork.SaveCount;

        var result = await _h.Create(D(11, 24)).HandleAsync(phase.Id,
            new PhaseVersionCommand(AnyVersion, D(11, 28), "chỉnh thêm", Body(phase, "Giảm tải vai, thêm cardio")));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(PhaseVersionStatus.Applied, v2.Status);
        Assert.Equal(new[] { (PhaseAudit.VersionApplied, true), (PhaseAudit.VersionCreated, false) },
            _h.Audit.Entries.Select(e => (e.Action, e.System)));
        Assert.Equal(saves + 2, _h.UnitOfWork.SaveCount);
    }

    // @ADR-f06b-phien-ban-giao-an-003: worker / đọc — RunAsync áp dụng bản tới hạn của phase Đang chạy (Hệ thống) và lưu
    [Fact]
    public async Task ADR003_RunAsync_applies_due_versions_as_system()
    {
        var coachId = Guid.NewGuid();
        var students = new FakeStudentRepository();
        var student = PlanFakes.Student(coachId);
        students.Students.Add(student);
        var program = Program.Create(coachId, student.Id);
        var programs = new FakeProgramRepository();
        programs.Programs.Add(program);
        var phases = new LifecyclePhaseRepository();
        var phase2 = LifecyclePhases.Running(program, "Phase 2", Start);
        phase2.CreateVersion(phase2.CaptureContent() with { Goal = "Giảm tải vai" }, D(11, 24), "vai trái mỏi", Today, Guid.NewGuid(),
            DateTimeOffset.UnixEpoch);
        phases.Program.Add(phase2);
        var audit = new FakeAuditLog();
        var unitOfWork = new FakeUnitOfWork();

        Assert.True(await new PhaseActivation(new FakeClock(D(11, 24)), unitOfWork, programs, students, phases, audit).RunAsync(program.Id));

        Assert.Equal(("Giảm tải vai", 1), (phase2.Goal, unitOfWork.SaveCount));
        Assert.Contains(phase2.Id, phases.Loaded);
        Assert.Equal((PhaseAudit.VersionApplied, true), (Assert.Single(audit.Entries).Action, audit.Entries[0].System));
    }

    // @BR-f06b-phien-ban-giao-an-016 @ADR-f06b-phien-ban-giao-an-003: kết thúc — bản tới hạn áp dụng trước (Hệ thống), bản chờ sau đó → chưa áp dụng
    [Fact]
    public async Task BR016_Ending_applies_due_and_marks_later_pending_not_applied()
    {
        var (phase, v2) = await RunningWithPendingAsync(D(11, 28));
        var phases = new LifecyclePhaseRepository();
        phases.Program.Add(phase);

        var result = await new EndPhaseHandler(_h.Coach.Coach, _h.Students, phases, _h.UnitOfWork, _h.Audit, new FakeClock(D(11, 26)))
            .HandleAsync(phase.Id, new EndPhaseCommand(AnyVersion));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(PhaseVersionStatus.NotApplied, v2.Status);
        Assert.Equal(new[] { PhaseAudit.Ended }, _h.Audit.Entries.Select(e => e.Action));
    }
}
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~EditPhaseVersionHandlerTests"`
Expected: FAIL biên dịch — `UpdatePhaseVersionHandler`, `CancelPhaseVersionHandler`, `CancelPhaseVersionCommand`, constructor 5 tham số của `PhaseVersionGate` chưa có.

- [x] **Step 5: Application — audit, lịch sử, `PhaseActivation`, cổng lệnh**

`backend/src/Coaching.Application/Plans/PhaseErrors.cs` — trong `StateConflictCodes` thêm sau `PhaseStateCodes.VersionPendingExists,`:
```csharp
        PhaseStateCodes.VersionLocked, // @BR-f06b-phien-ban-giao-an-015
```

`backend/src/Coaching.Application/Plans/PhaseAudit.cs`:
1. Thêm hằng ngay sau `VersionApplied`:
```csharp
    public const string VersionUpdated = "phase.version_updated";
    public const string VersionCancelled = "phase.version_cancelled";
```
2. Trong `ParseDetails`, thay biểu thức `new PhaseAuditDetails(...)` bằng:
```csharp
                : new PhaseAuditDetails(Text(root, "from"), Text(root, "to"), Date(root, "startDate"), Date(root, "endedOn"),
                    Text(root, "reason"), Int(root, "number"), Date(root, "effectiveDate"));
```
3. Thêm sau `RecordVersion`:
```csharp
    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-020: áp dụng bản tới hạn do worker / đọc / cổng lệnh ghi "Hệ thống"
    public static void RecordVersionSystem(IAuditLog audit, string action, Phase phase, PhaseVersion version) =>
        audit.RecordSystem(action, EntityType, phase.Id.ToString(), VersionDetails(version));

    private static int? Int(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : (int?)null;
```
4. Thay record cuối file bằng:
```csharp
/// <summary>
/// Details của một dòng lịch sử phase; From/To là tên <see cref="PhaseStatus"/>; Reason ở phase.ended (khi coach ghi) và dòng phiên bản;
/// Number/EffectiveDate chỉ ở dòng phiên bản (@BR-f06b-phien-ban-giao-an-020).
/// </summary>
public sealed record PhaseAuditDetails(string? From, string? To, DateOnly? StartDate, DateOnly? EndedOn, string? Reason = null,
    int? Number = null, DateOnly? EffectiveDate = null);
```

`backend/src/Coaching.Application/Plans/PhaseDtos.cs` — thay record `PhaseHistoryItemDto` bằng:
```csharp
/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: một dòng lịch sử phase (cũ → mới). <see cref="OccurredAt"/> theo giờ VN
/// (+07:00); <see cref="ActorName"/> = tên hiển thị coach, hoặc "Hệ thống" khi <see cref="BySystem"/>. Không có email.
/// @BR-f06a-phat-hanh-vong-doi-023: <see cref="Reason"/> = lý do kết thúc (phase.ended) hoặc lý do phiên bản.
/// @BR-f06b-phien-ban-giao-an-020: <see cref="VersionNumber"/> / <see cref="EffectiveDate"/> chỉ ở dòng phase.version_*.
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
    DateOnly? EffectiveDate = null);
```

`backend/src/Coaching.Infrastructure/Audit/PhaseHistoryReader.cs` — thay dòng `details?.Reason); // @BR-f06a-phat-hanh-vong-doi-023: lý do kết thúc (chỉ phase.ended)` bằng:
```csharp
                details?.Reason, // @BR-f06a-phat-hanh-vong-doi-023 lý do kết thúc; @BR-f06b-phien-ban-giao-an-020 lý do phiên bản
                details?.Number, details?.EffectiveDate); // @BR-f06b-phien-ban-giao-an-020: số bản, ngày hiệu lực
```

`backend/src/Coaching.Application/Plans/PhaseActivation.cs`:
1. Thêm method ngay sau `ActivateDueAsync`:
```csharp
    /// <summary>
    /// @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-017: áp dụng bản chờ đã tới hạn của <paramref name="phase"/> (đã nạp trọn nội dung), ghi
    /// "phase.version_applied" do Hệ thống. Không lưu — lệnh gọi lưu. null = không có bản tới hạn.
    /// </summary>
    public PhaseVersion? ApplyDueVersion(Phase phase, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        if (phase.ApplyDueVersion(today) is not { } applied)
            return null;
        PhaseAudit.RecordVersionSystem(audit, PhaseAudit.VersionApplied, phase, applied);
        return applied;
    }
```
2. Trong `CatchUpAsync`, thay điều kiện `if (!(phase.Status == PhaseStatus.Scheduled && phase.StartDate <= clock.Today))` bằng:
```csharp
        var today = clock.Today;
        // @ADR-f06b-phien-ban-giao-an-003: phase Đang chạy có bản chờ tới hạn cũng tính lại khi đọc (worker có thể chưa chạy)
        if (!(phase.Status == PhaseStatus.Scheduled && phase.StartDate <= today) && !phase.HasDueVersion(today))
```
3. Trong `RunAsync`, thay khối từ `if (await ActivateDueAsync(programPhases, clock.Today, student.CoachingStatus, token) is null)` tới hết `return true;` (trong delegate) bằng:
```csharp
                var today = clock.Today;
                var activated = await ActivateDueAsync(programPhases, today, student.CoachingStatus, token) is not null;

                // @ADR-f06b-phien-ban-giao-an-003: phase Đang chạy có bản chờ tới hạn → áp dụng (Hệ thống), kể cả học viên đã kết thúc coaching
                var applied = false;
                foreach (var running in programPhases.Where(p => p.Status == PhaseStatus.Running).ToList())
                {
                    await phases.LoadContentAsync(running, token);
                    applied |= ApplyDueVersion(running, today) is not null;
                }

                if (!activated && !applied)
                    return false;
                await unitOfWork.SaveChangesAsync(token);
                return true;
```

`backend/src/Coaching.Application/Plans/PhaseVersionGate.cs` — đổi constructor + thêm `using Coaching.Application.Abstractions;`:
```csharp
public sealed class PhaseVersionGate(IStudentRepository students, IPhaseRepository phases, PhaseActivation activation, IClock clock,
    IUnitOfWork unitOfWork)
```
và thay dòng cuối `return phase;` của `OpenAsync` (sau `LockProgramAsync`) bằng:
```csharp
        // @ADR-f06b-phien-ban-giao-an-003: bản chờ đã tới hạn (worker / đọc chưa kịp) áp dụng TRƯỚC lệnh, Hệ thống ghi lịch sử; lưu ngay trong cùng
        // transaction — EF không biết UX_PhaseVersions_PhaseId_Pending (chỉ ở Liquibase) nên một lần lưu có thể chèn bản chờ mới trước khi đổi bản cũ
        if (activation.ApplyDueVersion(phase, clock.Today) is not null)
            await unitOfWork.SaveChangesAsync(ct);
        return phase;
```
Cập nhật summary của lớp: thay câu "Task 4 thêm: áp dụng bản chờ đã tới hạn." bằng "→ áp dụng bản chờ đã tới hạn (@ADR-f06b-phien-ban-giao-an-003).".

- [x] **Step 6: Application — lệnh sửa / huỷ, kết thúc, danh sách phase, DI, endpoint, worker**

`backend/src/Coaching.Application/Plans/Commands/UpdatePhaseVersion.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @BR-f06b-phien-ban-giao-an-013 @ADR-f06b-phien-ban-giao-an-005: sửa bản chờ — nội dung = thân lưu áp lên bản làm việc của chính bản chờ (editor nạp
/// GET …/versions/{versionId}); bất biến trong Phase.UpdatePendingVersion. Một transaction dưới khoá chương trình; bị từ chối → không ghi gì.
/// </summary>
public sealed class UpdatePhaseVersionHandler(
    CurrentCoach currentCoach,
    PhaseVersionGate gate,
    PhaseContentWriter writer,
    IAuditLog audit,
    IClock clock,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, Guid versionId, PhaseVersionCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired; // NFR-f06b-phien-ban-giao-an-002
        if (command.EffectiveDate is not { } effectiveDate)
            return PhaseErrors.VersionEffectiveRequired;
        if (command.Content is not { } content)
            return PhaseErrors.VersionContentRequired;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<PhaseDetailDto>(async token =>
            {
                var opened = await gate.OpenAsync(id, coach.Id, version, token);
                if (!opened.IsSuccess)
                    return opened.Error!;
                var phase = opened.Value;
                if (phase.Versions.FirstOrDefault(v => v.Id == versionId) is not { } target)
                    return PhaseErrors.VersionNotFound;
                if (PhaseVersionGate.ChangesDates(phase, content))
                    return PhaseErrors.VersionDatesFixed; // @BR-f06b-phien-ban-giao-an-003

                var working = phase.CreateWorkingCopy(target.Content);
                var written = await writer.ApplyAsync(working, content, coach.Id, token);
                if (!written.IsSuccess)
                    return written.Error!;

                // @BR-f06b-phien-ban-giao-an-013 @BR-f06b-phien-ban-giao-an-015 @BR-f06b-phien-ban-giao-an-026 (409 phase.version_locked qua Attempt)
                var updated = PhaseLifecycle.Attempt(() =>
                    phase.UpdatePendingVersion(versionId, working.CaptureContent(), effectiveDate, command.Reason, clock.Today, clock.UtcNow));
                if (!updated.IsSuccess)
                    return updated.Error!;

                // @BR-f06b-phien-ban-giao-an-020
                PhaseAudit.RecordVersion(audit, PhaseAudit.VersionUpdated, phase, updated.Value);
                if (updated.Value.Status == PhaseVersionStatus.Applied)
                    PhaseAudit.RecordVersion(audit, PhaseAudit.VersionApplied, phase, updated.Value);

                await unitOfWork.SaveChangesAsync(token);
                return PhaseDetailDto.From(phase);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // NFR-f06b-phien-ban-giao-an-002
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.VersionConflict; // NFR-f06b-phien-ban-giao-an-002
        }
        catch (ReferenceConstraintException e)
        {
            return PhaseWriteErrors.FromReferenceConstraint(e);
        }
    }
}
```

`backend/src/Coaching.Application/Plans/Commands/CancelPhaseVersion.cs`:
```csharp
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>Thân POST …/versions/{versionId}/cancel — rowversion của phase lúc mở (bắt buộc — NFR-f06b-phien-ban-giao-an-002).</summary>
public sealed record CancelPhaseVersionCommand(string? Version);

/// <summary>@BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-015: huỷ bản chờ (một transaction dưới khoá chương trình; một dòng lịch sử).</summary>
public sealed class CancelPhaseVersionHandler(
    CurrentCoach currentCoach,
    PhaseVersionGate gate,
    IAuditLog audit,
    IClock clock,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, Guid versionId, CancelPhaseVersionCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<PhaseDetailDto>(async token =>
            {
                var opened = await gate.OpenAsync(id, coach.Id, version, token);
                if (!opened.IsSuccess)
                    return opened.Error!;
                var phase = opened.Value;
                if (phase.Versions.All(v => v.Id != versionId))
                    return PhaseErrors.VersionNotFound;

                var cancelled = PhaseLifecycle.Attempt(() => phase.CancelPendingVersion(versionId, clock.Today, clock.UtcNow));
                if (!cancelled.IsSuccess)
                    return cancelled.Error!;

                PhaseAudit.RecordVersion(audit, PhaseAudit.VersionCancelled, phase, cancelled.Value); // @BR-f06b-phien-ban-giao-an-020
                await unitOfWork.SaveChangesAsync(token);
                return PhaseDetailDto.From(phase);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // NFR-f06b-phien-ban-giao-an-002
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.VersionConflict;
        }
    }
}
```

`backend/src/Coaching.Application/Plans/Commands/EndPhase.cs` — ngay sau dòng `var today = clock.Today;` (trong delegate) thêm:
```csharp
                // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-024: bản chờ đã tới hạn áp dụng trước khi kết thúc (Hệ thống ghi lịch sử);
                // Phase.End đánh dấu bản chờ còn lại "chưa áp dụng" (@BR-f06b-phien-ban-giao-an-016)
                if (phase.Status == PhaseStatus.Running && phase.ApplyDueVersion(today) is { } applied)
                    PhaseAudit.RecordVersionSystem(audit, PhaseAudit.VersionApplied, phase, applied);
```

`backend/src/Coaching.Application/Plans/Queries/ListPhases.cs` — ngay sau khối `if (student.CoachingStatus != CoachingStatus.Ended && PhaseSchedule.NextToActivate(list, clock.Today) is { } due) { … }` thêm:
```csharp
        // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-023: phase Đang chạy có bản chờ tới hạn → áp dụng trước khi đọc (tên phase hôm nay)
        else if (list.FirstOrDefault(p => p.Status == PhaseStatus.Running) is { } running
                 && await phases.HasDueVersionsAsync(running.Id, clock.Today, ct))
        {
            await activation.RunAsync(running.ProgramId, ct);
            list = await phases.ListByStudentAsync(studentId, coach.Id, ct);
        }
```

`backend/src/Coaching.Infrastructure/Plans/PhaseActivationWorker.cs` — trong `RunOnceAsync`, thay khối nạp `programIds` bằng:
```csharp
        await using (var scope = scopes.CreateAsyncScope())
        {
            var today = scope.ServiceProvider.GetRequiredService<IClock>().Today;
            var repository = scope.ServiceProvider.GetRequiredService<IPhaseRepository>();
            // @ADR-f06b-phien-ban-giao-an-003: cả chương trình có phiên bản chờ tới hạn (một cơ chế thời gian cho trạng thái và phiên bản)
            programIds = (await repository.ListProgramsWithDueScheduledAsync(today, ct))
                .Union(await repository.ListProgramsWithDueVersionsAsync(today, ct))
                .ToList();
        }
```
và đổi câu log `logger.LogInformation("Đã kích hoạt {Count} phase", activated);` thành `logger.LogInformation("Đã kích hoạt phase / áp dụng phiên bản ở {Count} chương trình", activated);`.

`backend/src/Coaching.Application/DependencyInjection.cs` — thêm sau `services.AddScoped<CreatePhaseVersionHandler>();`:
```csharp
        services.AddScoped<UpdatePhaseVersionHandler>(); // @BR-f06b-phien-ban-giao-an-013
        services.AddScoped<CancelPhaseVersionHandler>(); // @BR-f06b-phien-ban-giao-an-014
```

`backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — thêm sau action `CreateVersion`:
```csharp
    // @BR-f06b-phien-ban-giao-an-013 @BR-f06b-phien-ban-giao-an-015: sửa bản chờ → 200 PhaseDetailDto; đã có hiệu lực → 409 phase.version_locked
    [HttpPut("{id:guid}/versions/{versionId:guid}")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateVersion(Guid id, Guid versionId, [FromBody] PhaseVersionCommand command,
        [FromServices] UpdatePhaseVersionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, versionId, command, cancellationToken)).ToActionResult(this);

    // @BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-015: huỷ bản chờ → 200 PhaseDetailDto
    [HttpPost("{id:guid}/versions/{versionId:guid}/cancel")]
    [ProducesResponseType<PhaseDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelVersion(Guid id, Guid versionId, [FromBody] CancelPhaseVersionCommand command,
        [FromServices] CancelPhaseVersionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, versionId, command, cancellationToken)).ToActionResult(this);
```

Trong `backend/tests/Coaching.Application.Tests/Plans/PhaseLifecycleMappingTests.cs`, thêm `PhaseStateCodes.VersionLocked,` vào mảng kỳ vọng ngay sau `PhaseStateCodes.VersionDateTaken,` và đổi comment "3 mã phiên bản" thành "4 mã phiên bản (+ @BR-f06b-phien-ban-giao-an-015)".

Run:
```bash
dotnet build backend/Coaching.slnx
dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj
```
Expected: Build 0 warning; Application PASS toàn bộ (gồm 6 test `EditPhaseVersionHandlerTests`).

- [x] **Step 7: Integration test sửa / huỷ / áp dụng / kết thúc / lịch sử / đồng thời**

Trong `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionRequests.cs` thêm vào cuối lớp:
```csharp
    public static Task<HttpResponseMessage> UpdateAsync(HttpClient client, PhaseDetailDto current, Guid versionId, DateOnly effectiveDate,
        string? reason, SavePhaseCommand content) =>
        client.PutAsJsonAsync(VersionUrl(current.Id, versionId), new PhaseVersionCommand(current.Version, effectiveDate, reason, content));

    public static Task<HttpResponseMessage> CancelAsync(HttpClient client, PhaseDetailDto current, Guid versionId) =>
        client.PostAsJsonAsync($"{VersionUrl(current.Id, versionId)}/cancel", new CancelPhaseVersionCommand(current.Version));

    /// <summary>Phase Đang chạy (start = hôm nay − 3, 2 tuần) + Bản 2 chờ hiệu lực <paramref name="effectiveDate"/> (4 set). Trả phase mới nhất + Id Bản 2.</summary>
    public static async Task<(PhaseDetailDto Phase, Guid V2)> RunningWithPendingAsync(HttpClient admin, DateOnly today, DateOnly effectiveDate)
    {
        var phase = await RunningAsync(admin, today.AddDays(-3));
        var response = await CreateAsync(admin, phase, effectiveDate, "vai trái mỏi", WithSets(phase, 4));
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var current = await PhaseRequests.GetAsync(admin, phase.Id);
        return (current, (await ListAsync(admin, phase.Id))[0].Id);
    }
```
(thêm `using System.Net;` nếu chưa có.)

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionEditApiTests.cs`:
```csharp
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Infrastructure.Persistence;
using Coaching.Infrastructure.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseVersionEditApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    /// <summary>Đưa ngày hiệu lực của bản chờ về hôm nay bằng DB (mô phỏng đã qua 00:00 giờ VN của ngày hiệu lực).</summary>
    private async Task MakeDueAsync(Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [PhaseVersions] SET [EffectiveDate] = {Today.ToDateTime(TimeOnly.MinValue)} WHERE [PhaseId] = {phaseId} AND [Status] = 'Pending'");
    }

    // @BR-f06b-phien-ban-giao-an-013: sửa bản chờ → 200, nội dung 5 set, hiệu lực mới
    [Fact]
    public async Task BR013_Updating_a_pending_version()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        var detail = await PhaseVersionRequests.DetailAsync(admin, phase.Id, v2);

        var response = await PhaseVersionRequests.UpdateAsync(admin, phase, v2, Today.AddDays(4), "vai trái mỏi",
            PhaseVersionRequests.WithSets(detail.Phase, 5));

        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var updated = await PhaseVersionRequests.DetailAsync(admin, phase.Id, v2);
        Assert.Equal((Today.AddDays(4), 5), (updated.Version.EffectiveDate, updated.Phase.Sessions[0].Exercises[0].Sets));
    }

    // @BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-020: huỷ → Đã huỷ, ngày đó dùng Bản 1, lịch sử có dòng huỷ với số bản / ngày / lý do
    [Fact]
    public async Task BR014_Cancelling_a_pending_version()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        Assert.Equal(HttpStatusCode.OK, (await PhaseVersionRequests.CancelAsync(admin, phase, v2)).StatusCode);

        Assert.Equal(PhaseVersionStatuses.Cancelled, (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0].Status);
        Assert.Equal(1, (await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, Today.AddDays(2))).VersionNumber);
        var row = (await PhaseLifecycleRequests.HistoryAsync(admin, phase.Id)).Last();
        Assert.Equal((PhaseAudit.VersionCancelled, 2, Today.AddDays(2), "vai trái mỏi", false),
            (row.Action, row.VersionNumber, row.EffectiveDate, row.Reason, row.BySystem));
    }

    // @BR-f06b-phien-ban-giao-an-015: bản đang áp dụng / Bản 1 → 409 phase.version_locked
    [Fact]
    public async Task BR015_Versions_in_effect_cannot_be_changed()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        var v1 = (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0].Id;

        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.CancelAsync(admin, phase, v1), HttpStatusCode.Conflict,
            "phase.version_locked");
        await PhaseRequests.AssertProblemAsync(await PhaseVersionRequests.UpdateAsync(admin, phase, v1, Today, "x",
            PhaseVersionRequests.WithSets(phase, 5)), HttpStatusCode.Conflict, "phase.version_locked");
    }

    // @ADR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-017: qua 00:00 ngày hiệu lực → mở phase áp dụng bản đó (Hệ thống ghi lịch sử)
    [Fact]
    public async Task ADR003_A_due_version_is_applied_when_the_phase_is_read()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, _) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        await MakeDueAsync(phase.Id);

        var opened = await PhaseRequests.GetAsync(admin, phase.Id);

        Assert.Equal(4, opened.Sessions[0].Exercises[0].Sets);
        Assert.Equal(PhaseVersionStatuses.Applied, (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0].Status);
        var row = (await PhaseLifecycleRequests.HistoryAsync(admin, phase.Id)).Last();
        Assert.Equal((PhaseAudit.VersionApplied, true, 2), (row.Action, row.BySystem, row.VersionNumber));
    }

    // @ADR-f06b-phien-ban-giao-an-003: worker 15 phút áp dụng bản tới hạn (không cần ai mở phase)
    [Fact]
    public async Task ADR003_The_worker_applies_due_versions()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        await MakeDueAsync(phase.Id);

        Assert.True(await factory.Services.GetRequiredService<PhaseActivationWorker>().RunOnceAsync() >= 1);

        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhaseVersions] WHERE [Id] = {v2} AND [Status] = 'Applied'"));
    }

    // @BR-f06b-phien-ban-giao-an-016: kết thúc phase khi còn bản chờ → bản đó "chưa áp dụng", phase giữ nội dung Bản 1
    [Fact]
    public async Task BR016_Ending_a_phase_leaves_its_pending_version_not_applied()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, _) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        var response = await admin.PostAsJsonAsync($"{PhaseRequests.PhaseUrl(phase.Id)}/end", new { version = phase.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PhaseVersionStatuses.NotApplied, (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0].Status);
        Assert.Equal(3, (await PhaseRequests.GetAsync(admin, phase.Id)).Sessions[0].Exercises[0].Sets);
    }

    // @BR-f06b-phien-ban-giao-an-020: tạo phiên bản → dòng lịch sử có người thực hiện, thời điểm, số bản, ngày hiệu lực, lý do
    [Fact]
    public async Task BR020_Creating_a_version_writes_a_history_line()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, _) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        var row = (await PhaseLifecycleRequests.HistoryAsync(admin, phase.Id)).Single(r => r.Action == PhaseAudit.VersionCreated);

        Assert.Equal((2, Today.AddDays(2), "vai trái mỏi", false), (row.VersionNumber, row.EffectiveDate, row.Reason, row.BySystem));
        Assert.False(string.IsNullOrEmpty(row.ActorName));
        Assert.Equal(TimeSpan.FromHours(7), row.OccurredAt.Offset);
    }

    // NFR-f06b-phien-ban-giao-an-002: hai lần tạo bản chờ cùng lúc (cùng version) → một 201, một 409; đúng một bản chờ
    [Fact]
    public async Task NFR002_Two_concurrent_creates_leave_one_pending_version()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        var content = PhaseVersionRequests.WithSets(phase, 4);

        var statuses = await Task.WhenAll(
            PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(2), "a", content),
            PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(3), "b", content));

        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, statuses.Select(r => r.StatusCode).Order());
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhaseVersions] WHERE [PhaseId] = {phase.Id} AND [Status] = 'Pending'"));
    }
}
```
Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseVersionEditApiTests"`
Expected: PASS (8 test). Sau đó cả project `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj` → PASS.

- [x] **Step 8: Acceptance — mở rộng `PhaseVersionApi`, `PhaseVersionEditSteps`**

Trong `backend/tests/Coaching.Acceptance/Support/PhaseVersionApi.cs` thêm vào lớp:
```csharp
    /// <summary>Mã HTTP của lần tạo đồng thời gần nhất (NFR-f06b-phien-ban-giao-an-002).</summary>
    public IReadOnlyList<HttpStatusCode> ConcurrentStatuses { get; private set; } = [];

    /// <summary>
    /// PUT …/versions/{id} — nội dung dựng từ bản chụp của Bản <paramref name="number"/> (như editor nạp bản chờ); ngày hiệu lực / lý do mặc định giữ
    /// như cũ. Ghi ctx.LastResponse.
    /// </summary>
    public async Task<HttpResponseMessage> TryUpdateAsync(string phase, int number, Func<PhaseDetailDto, SavePhaseCommand> change,
        DateOnly? effectiveDate = null)
    {
        var current = await phases.GetAsync(phase);
        var target = await VersionAsync(phase, number);
        var detail = await DetailAsync(phase, number);
        LastPhase = phase;
        var body = new PhaseVersionCommand(current.Version, effectiveDate ?? target.EffectiveDate, target.Reason, change(detail.Phase));
        var response = await ctx.SendJsonAsync(HttpMethod.Put, $"{PhaseApi.Url}/{current.Id}/versions/{target.Id}", body, students.AdminToken);
        await response.Content.LoadIntoBufferAsync();
        return response;
    }

    /// <summary>POST …/versions/{id}/cancel { version }. Ghi ctx.LastResponse.</summary>
    public async Task<HttpResponseMessage> TryCancelAsync(string phase, int number)
    {
        var current = await phases.GetAsync(phase);
        var target = await VersionAsync(phase, number);
        HistoryBefore = (await lifecycle.HistoryAsync(phase)).Count;
        LastPhase = phase;
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/versions/{target.Id}/cancel",
            new CancelPhaseVersionCommand(current.Version), students.AdminToken);
        await response.Content.LoadIntoBufferAsync();
        return response;
    }

    /// <summary>NFR-f06b-phien-ban-giao-an-002: tạo song song (cùng version đọc trước) với các ngày hiệu lực khác nhau.</summary>
    public async Task<IReadOnlyList<HttpStatusCode>> CreateConcurrentlyAsync(string phase, string exercise, int sets,
        params DateOnly[] effectiveDates)
    {
        var current = await phases.GetAsync(phase);
        var content = await WithSetsAsync(current, exercise, sets);
        var statuses = await Task.WhenAll(effectiveDates.Select(async date =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/versions")
            {
                Content = JsonContent.Create(new PhaseVersionCommand(current.Version, date, "chỉnh đồng thời", content)),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
            using var response = await ctx.Client().SendAsync(request);
            return response.StatusCode;
        }));
        ConcurrentStatuses = statuses;
        return statuses;
    }

    public static SavePhaseCommand WithSets(PhaseDetailDto content, string exercise, int sets) =>
        PhaseApi.ToCommand(content) with { Sessions = SessionsWithSets(content, exercise, sets) };
```

`backend/tests/Coaching.Acceptance/Steps/PhaseVersionEditSteps.cs`:
```csharp
using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06b (Task 4 sở hữu): sửa / huỷ bản chờ, kết thúc, lịch sử phiên bản, tạo đồng thời. Task 5 KHÔNG bind lại các câu ở đây.</summary>
[Binding]
public sealed class PhaseVersionEditSteps(PhaseApi phases, PhaseVersionApi versions, PhaseLifecycleApi lifecycle)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static DateTimeOffset At(string ddMMyyyyHHmm)
    {
        var parts = ddMMyyyyHHmm.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        return StepText.VietnamTime(parts[0], time.Hour, time.Minute);
    }

    // @BR-f06b-phien-ban-giao-an-026: sửa bản chờ về nội dung y hệt bản liền trước
    [When(@"^coach sửa Bản (\d+) của phase " + Q + " về bài " + Q + @" (\d+) set$")]
    public Task UpdateBack(int number, string phase, string exercise, int sets) =>
        versions.TryUpdateAsync(phase, number, content => PhaseVersionApi.WithSets(content, exercise, sets));

    // @BR-f06b-phien-ban-giao-an-013
    [When(@"^coach sửa Bản (\d+) của phase " + Q + " thành bài " + Q + @" (\d+) set, hiệu lực " + Q + "$")]
    public Task UpdateSetsAndDate(int number, string phase, string exercise, int sets, string effective) =>
        versions.TryUpdateAsync(phase, number, content => PhaseVersionApi.WithSets(content, exercise, sets), Date(effective));

    // @BR-f06b-phien-ban-giao-an-015 @BR-f06b-phien-ban-giao-an-018
    [When(@"^coach sửa Bản (\d+) của phase " + Q + " thành bài " + Q + @" (\d+) set$")]
    public Task UpdateSets(int number, string phase, string exercise, int sets) =>
        versions.TryUpdateAsync(phase, number, content => PhaseVersionApi.WithSets(content, exercise, sets));

    // @BR-f06b-phien-ban-giao-an-013
    [When(@"^coach sửa ngày hiệu lực Bản (\d+) của phase " + Q + " thành " + Q + "$")]
    public Task UpdateDate(int number, string phase, string effective) =>
        versions.TryUpdateAsync(phase, number, PhaseApi.ToCommand, Date(effective));

    // @BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-015 @BR-f06b-phien-ban-giao-an-020
    [When(@"^coach huỷ Bản (\d+) của phase " + Q + "$")]
    public Task Cancel(int number, string phase) => versions.TryCancelAsync(phase, number);

    // @BR-f06b-phien-ban-giao-an-014 (tiền đề BR-025)
    [Given(@"^coach đã huỷ Bản (\d+) của phase " + Q + "$")]
    public async Task Cancelled(int number, string phase)
    {
        var response = await versions.TryCancelAsync(phase, number);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // NFR-f06b-phien-ban-giao-an-002
    [When("^coach tạo đồng thời hai phiên bản cho phase " + Q + " với bài " + Q + @" (\d+) set, hiệu lực " + Q + " và " + Q + "$")]
    public Task CreateConcurrently(string phase, string exercise, int sets, string first, string second) =>
        versions.CreateConcurrentlyAsync(phase, exercise, sets, Date(first), Date(second));

    // @BR-f06b-phien-ban-giao-an-013
    [Then(@"^Bản (\d+) của phase " + Q + " có bài " + Q + @" (\d+) set, hiệu lực " + Q + "$")]
    public async Task VersionHasSetsFrom(int number, string phase, string exercise, int sets, string effective)
    {
        var detail = await versions.DetailAsync(phase, number);
        Assert.Equal((sets, Date(effective)), (PhaseVersionApi.Row(detail.Phase, exercise).Sets, detail.Version.EffectiveDate));
    }

    // @BR-f06b-phien-ban-giao-an-015 @BR-f06b-phien-ban-giao-an-018 @BR-f06b-phien-ban-giao-an-026
    [Then(@"^Bản (\d+) của phase " + Q + " vẫn có bài " + Q + @" (\d+) set$")]
    public async Task VersionStillHasSets(int number, string phase, string exercise, int sets) =>
        Assert.Equal(sets, PhaseVersionApi.Row((await versions.DetailAsync(phase, number)).Phase, exercise).Sets);

    // @BR-f06b-phien-ban-giao-an-013
    [Then(@"^Bản (\d+) của phase " + Q + " vẫn hiệu lực " + Q + "$")]
    public async Task VersionStillFrom(int number, string phase, string effective) =>
        Assert.Equal(Date(effective), (await versions.VersionAsync(phase, number)).EffectiveDate);

    // @BR-f06b-phien-ban-giao-an-016
    [Then(@"^Bản (\d+) của phase " + Q + " ở trạng thái chưa áp dụng$")]
    public async Task VersionNotApplied(int number, string phase) =>
        Assert.Equal(PhaseVersionStatuses.NotApplied, (await versions.VersionAsync(phase, number)).Status);

    // @BR-f06b-phien-ban-giao-an-016 @BR-f06b-phien-ban-giao-an-017
    [Then("^ngày " + Q + " của phase " + Q + @" không áp dụng Bản (\d+)$")]
    public async Task DayDoesNotApplyVersion(string day, string phase, int number) =>
        Assert.NotEqual(number, (await versions.ContentOnAsync(phase, Date(day))).VersionNumber);

    // @BR-f06b-phien-ban-giao-an-015
    [Then("^phase " + Q + " vẫn có Bản 1$")]
    public async Task StillHasVersion1(string phase) =>
        Assert.Equal(PhaseVersionStatuses.Applied, (await versions.VersionAsync(phase, 1)).Status);

    [Then("^việc sửa phiên bản bị từ chối vì phiên bản không có thay đổi$")]
    public Task UpdateRejectedNoChange() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_no_change");

    [Then("^việc sửa phiên bản bị từ chối vì ngày hiệu lực đã qua$")]
    public Task UpdateRejectedPast() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.version_effective_past");

    [Then("^việc sửa phiên bản bị từ chối vì phiên bản đã có hiệu lực$")]
    public Task UpdateRejectedLocked() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_locked");

    [Then("^việc huỷ phiên bản bị từ chối vì phiên bản đã có hiệu lực$")]
    public Task CancelRejectedLocked() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.version_locked");

    // @BR-f06b-phien-ban-giao-an-020
    [Then("^lịch sử của phase " + Q + @" có dòng tạo Bản (\d+) hiệu lực " + Q + ", lý do " + Q + ", của " + Q + " lúc " + Q + "$")]
    public async Task HistoryCreated(string phase, int number, string effective, string reason, string actor, string at) =>
        Assert.Contains(await lifecycle.HistoryAsync(phase), r => r.Action == PhaseAudit.VersionCreated && r.VersionNumber == number
            && r.EffectiveDate == Date(effective) && r.Reason == reason && r.ActorName == actor && r.OccurredAt == At(at));

    // @BR-f06b-phien-ban-giao-an-020
    [Then("^lịch sử của phase " + Q + @" có dòng huỷ Bản (\d+) hiệu lực " + Q + " của " + Q + " lúc " + Q + "$")]
    public async Task HistoryCancelled(string phase, int number, string effective, string actor, string at) =>
        Assert.Contains(await lifecycle.HistoryAsync(phase), r => r.Action == PhaseAudit.VersionCancelled && r.VersionNumber == number
            && r.EffectiveDate == Date(effective) && r.ActorName == actor && r.OccurredAt == At(at));

    // @BR-f06b-phien-ban-giao-an-020: thao tác bị từ chối không ghi lịch sử
    [Then("^lịch sử của phase " + Q + " không thêm dòng nào$")]
    public async Task HistoryUnchanged(string phase) => Assert.Equal(versions.HistoryBefore, (await lifecycle.HistoryAsync(phase)).Count);

    // NFR-f06b-phien-ban-giao-an-002
    [Then("^một lần tạo thành công, lần còn lại bị từ chối vì xung đột$")]
    public void OneWinsOneConflicts() =>
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, versions.ConcurrentStatuses.Order());

    [Then("^phase " + Q + " có đúng một phiên bản chờ hiệu lực$")]
    public async Task ExactlyOnePending(string phase) =>
        Assert.Single((await versions.ListAsync(phase)).Where(v => v.Status == PhaseVersionStatuses.Pending));
}
```
(`DateTimeOffset ==` so cùng thời điểm, không phụ thuộc offset.)

Run: `dotnet build backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj`
Expected: Build succeeded, 0 warning.

- [x] **Step 9: Bỏ tag 12 scenario của Task 4 rồi chạy acceptance**

Trong `features/giao-an/phat-hanh/phien-ban-giao-an.feature`, xoá dòng `    @ignore @chua-lam-f06b` ngay trên mỗi scenario sau:
- BR-026: `Sửa phiên bản chờ về y hệt phiên bản trước bị từ chối`
- BR-013: `Sửa phiên bản chờ`; `Sửa phiên bản chờ về ngày đã qua bị từ chối`
- BR-014: `Huỷ phiên bản chờ`
- BR-015: `Không sửa được phiên bản đã tới ngày hiệu lực`; `Không huỷ được Bản 1`
- BR-016: `Phiên bản chờ của phase đã kết thúc không được áp dụng`
- BR-018: `Sửa phiên bản chờ không làm đổi Bản 1`
- BR-020: `Tạo phiên bản ghi lịch sử phase`; `Huỷ phiên bản ghi lịch sử phase`; `Tạo phiên bản bị từ chối không ghi lịch sử`
- NFR-002: `Hai lần tạo phiên bản chờ cùng lúc chỉ một lần thành công` (giữ dòng `    @integration`)

Run:
```bash
grep -c "@chua-lam-f06b" features/giao-an/phat-hanh/phien-ban-giao-an.feature
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
```
Expected: `5`; acceptance PASS — thêm 12 test của `phien-ban-giao-an.feature` đạt, mọi scenario F06a (kết thúc, tự chạy) vẫn đạt.

- [x] **Step 10: Chạy Domain + Application rồi commit**

```bash
dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj
dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj
git add backend/src backend/tests features/giao-an/phat-hanh/phien-ban-giao-an.feature
git commit -m "$(cat <<'EOF'
feat(plans): F06b T4 sửa/huỷ bản chờ, áp dụng bản tới hạn, kết thúc đánh dấu chưa áp dụng, lịch sử phiên bản

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```
Expected: cả hai PASS.

---
### Task 5: Đọc — meta phiên bản trên `PhaseDetailDto`, nội dung phase theo ngày (Đang chạy / Kết thúc), nhân bản lấy bản mới nhất

**Files:**
- Modify: `backend/src/Coaching.Application/Plans/PhaseDtos.cs` (`PhaseDetailDto` + `CurrentVersion`/`PendingVersion`, 2 record meta)
- Modify: `backend/src/Coaching.Application/Plans/Commands/ClonePhase.cs`
- Test (C): `backend/tests/Coaching.Domain.Tests/Plans/PhaseLatestContentTests.cs`, `backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionReadModelTests.cs`, `backend/tests/Coaching.Acceptance/Steps/PhaseVersionReadSteps.cs`
- Test (M): `backend/tests/Coaching.Application.Tests/Plans/ClonePhaseHandlerTests.cs`, `backend/tests/Coaching.Acceptance/Support/PhaseVersionApi.cs`, `features/giao-an/phat-hanh/phien-ban-giao-an.feature`

**Interfaces:**
- Consumes: Task 2 — `Phase.CurrentVersion/PendingVersion/VersionOn/LatestContent/CreateWorkingCopy`, `GetPhaseContentOnHandler`, `PhaseVersionRequests.RunningAsync/ListAsync/ContentOnAsync`, `PhaseVersionApi.CreateRunningAsync/ListAsync/Row`; Task 3 — `Phase.CreateVersion`, `PhaseVersionRequests.CreateAsync/WithSets`, `PhaseVersionApi.TryCreateAsync/WithSetsAsync`; Task 4 — `Phase.CancelPendingVersion`, `End` mới, `PhaseVersionRequests.RunningWithPendingAsync/CancelAsync/UpdateAsync`, `ListPhasesHandler` áp bản tới hạn khi đọc; có sẵn — `Phase.CloneTo`, `ClonePhaseHandler`, `PhaseCloneApi.TryCloneAsync/CloneOfAsync/Clones`, `PhaseLifecycleApi.TryEndAsync`, `ExerciseRequests.CreateAsync/UniqueName`, `SessionExerciseRequests.Row/SaveOkAsync`.
- Produces:
  ```csharp
  // Application/Plans/PhaseDtos.cs
  public sealed record PhaseVersionMetaDto(int Number, DateOnly EffectiveDate);                        // bản đang áp dụng
  public sealed record PendingVersionDto(Guid Id, int Number, DateOnly EffectiveDate, string Reason);  // bản chờ (tối đa một)
  public sealed record PhaseDetailDto(…19 tham số cũ…, DateOnly? EndedOn = null, PhaseVersionMetaDto? CurrentVersion = null,
      PendingVersionDto? PendingVersion = null);  // From(p) điền từ p.CurrentVersion / p.PendingVersion
  // ClonePhaseHandler: bản nhân bản = source.CreateWorkingCopy(source.LatestContent()).CloneTo(…) — không mang phiên bản
  ```
  Test helper: `PhaseVersionApi.CreateEndedWithThreeVersionsAsync(student, phase, exercise, finalSets)`.

**Owns:** `@BR-f06b-phien-ban-giao-an-023`, `@BR-f06b-phien-ban-giao-an-024`, `@BR-f06b-phien-ban-giao-an-025` · NFR: `NFR-f06b-phien-ban-giao-an-001`, `NFR-f06b-phien-ban-giao-an-004`

**Lệch / Giả định:**
- BR-023/024 không cần code đọc mới: bảng nội dung = bản đang áp dụng (ADR-002, Task 2), áp bản tới hạn khi đọc / trước kết thúc (Task 4), `VersionOn` của phase Kết thúc chỉ xét bản Applied (Task 2). Task này khoá hành vi bằng test và thêm meta phiên bản cho web (Task 6).
- NFR-004 đo bằng integration test `Category=manual` (không chạy trong suite mặc định — máy ít RAM, số liệu thời gian dễ chập chờn); chạy tay ở Step 7.

**Step binding (Reqnroll)** — file mới `PhaseVersionReadSteps.cs`, `Q = @"""([^""]*)"""`:

| Keyword | Regex | Method |
|---|---|---|
| Given | `"^học viên " + Q + " có phase " + Q + " đã kết thúc với Bản 1, Bản 2 và Bản 3 đều đã áp dụng, Bản 3 có bài " + Q + @" (\d+) set$"` | `EndedWithThreeVersions` |
| When | `"^coach xem phase đang chạy của học viên " + Q + "$"` | `ViewRunningPhase` |
| When | `"^coach nhân bản phase " + Q + " cho học viên " + Q + " bắt đầu " + Q + "$"` | `Clone` |
| Then | `"^phase đang chạy của học viên " + Q + " hôm nay có tên " + Q + "$"` | `RunningPhaseNamed` |
| Then | `"^nội dung hiện tại của phase " + Q + " có bài " + Q + @" (\d+) set$"` | `CurrentContentHasSets` |
| Then | `"^học viên " + Q + " có phase nháp mới với bài " + Q + @" (\d+) set$"` | `CloneHasSets` |
| Then | `"^phase nháp mới đó không có phiên bản nào$"` | `CloneHasNoVersion` |

- [x] **Step 1: Domain test bản mới nhất + nội dung phase đã kết thúc (đỏ ở phần nhân bản qua handler; Domain phải xanh ngay — khoá hành vi)**

`backend/tests/Coaching.Domain.Tests/Plans/PhaseLatestContentTests.cs`:
```csharp
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

/// <summary>Phase 2 Đang chạy từ 10/11 (4 tuần), Bản 1 "Bench press" 3 set, phát hành 23/11.</summary>
public sealed class PhaseLatestContentTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 40, 0, TimeSpan.FromHours(7));
    private static readonly Guid Coach = Guid.NewGuid();

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static Phase Running()
    {
        var phase = PhaseFixtures.Publishable(Start, name: "Phase 2");
        phase.Publish(Today, programHasRunning: false, startToday: false, Now, Coach);
        return phase;
    }

    private static PhaseContent WithSets(PhaseContent c, int sets) =>
        c with
        {
            Sessions = [c.Sessions[0] with { Exercises = [c.Sessions[0].Exercises[0] with { Dose = c.Sessions[0].Exercises[0].Dose with { Sets = sets } }] },
                .. c.Sessions.Skip(1)],
        };

    private static int SetsOf(PhaseContent c) => c.Sessions[0].Exercises[0].Dose.Sets;

    private static PhaseVersion Create(Phase phase, DateOnly effective, int sets, DateOnly today) =>
        phase.CreateVersion(WithSets(phase.CaptureContent(), sets), effective, "điều chỉnh", today, Coach, Now);

    // @BR-f06b-phien-ban-giao-an-025: bản mới nhất chưa huỷ — kể cả bản chờ
    [Fact]
    public void BR025_Latest_content_includes_a_pending_version()
    {
        var phase = Running();
        Create(phase, D(11, 28), 4, Today);

        Assert.Equal(4, SetsOf(phase.LatestContent()));
    }

    // @BR-f06b-phien-ban-giao-an-025: bản chờ đã huỷ bị bỏ qua → Bản 1
    [Fact]
    public void BR025_Latest_content_skips_cancelled_versions()
    {
        var phase = Running();
        var v2 = Create(phase, D(11, 28), 4, Today);
        phase.CancelPendingVersion(v2.Id, Today, Now);

        Assert.Equal(3, SetsOf(phase.LatestContent()));
    }

    // @BR-f06b-phien-ban-giao-an-025: phase đã kết thúc có Bản 1 → 3 → nội dung Bản 3; bản nhân bản (từ bản làm việc) không mang phiên bản nào
    [Fact]
    public void BR025_A_clone_takes_the_latest_version_and_no_version_at_all()
    {
        var phase = Running();
        Create(phase, D(11, 24), 4, D(11, 24));
        Create(phase, D(11, 25), 5, D(11, 25));
        phase.End(D(11, 26));

        var clone = phase.CreateWorkingCopy(phase.LatestContent()).CloneTo(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), D(12, 7));

        Assert.Equal((PhaseStatus.Draft, 5, D(12, 7)), (clone.Status, clone.Sessions[0].Exercises[0].Dose.Sets, clone.StartDate));
        Assert.Empty(clone.Versions);
        Assert.NotEqual(phase.Id, clone.Id);
    }

    // @BR-f06b-phien-ban-giao-an-024: kết thúc 26/11 — Bản 2 (24/11) đang áp dụng, Bản 3 (28/11) chờ → nội dung hiện tại và mọi ngày sau là Bản 2
    [Fact]
    public void BR024_An_ended_phase_keeps_the_version_applied_on_its_end_date()
    {
        var phase = Running();
        Create(phase, D(11, 24), 4, D(11, 24));
        var v3 = Create(phase, D(11, 28), 5, D(11, 26));

        phase.End(D(11, 26));

        Assert.Equal((4, 2, 2, PhaseVersionStatus.NotApplied),
            (phase.Sessions[0].Exercises[0].Dose.Sets, phase.VersionOn(D(11, 26))!.Number, phase.VersionOn(D(11, 30))!.Number, v3.Status));
        Assert.Equal(2, phase.CurrentVersion!.Number);
    }
}
```

Run: `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~PhaseLatestContentTests"`
Expected: PASS (4 test — hành vi đã có từ Task 2–4; test khoá BR-024/025 ở Domain).

- [x] **Step 2: Application test nhân bản lấy bản mới nhất (đỏ)**

Trong `backend/tests/Coaching.Application.Tests/Plans/ClonePhaseHandlerTests.cs` thêm vào cuối lớp:
```csharp
    // @BR-f06b-phien-ban-giao-an-025: nguồn có bản chờ → bản nhân bản mang nội dung bản chờ, không mang phiên bản; nguồn không đổi
    [Fact]
    public async Task BR025_A_source_with_a_pending_version_is_cloned_from_that_version()
    {
        var target = Target();
        var source = PlanFakes.PublishablePhase(_coachId, Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 11, 10), name: "Phase 2");
        source.Publish(new DateOnly(2026, 11, 23), programHasRunning: false, startToday: false);
        source.CreateVersion(source.CaptureContent() with { Goal = "Giảm tải vai" }, new DateOnly(2026, 11, 28), "vai trái mỏi",
            new DateOnly(2026, 11, 23), Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        _phases.Phases.Add(source);

        var result = await CloneAsync(target.Id, source.Id);

        Assert.True(result.IsSuccess, result.Error?.Code);
        var clone = Assert.Single(_phases.Added);
        Assert.Equal(("Giảm tải vai", PhaseStatus.Draft), (clone.Goal, clone.Status));
        Assert.Empty(clone.Versions);
        Assert.Equal("Recomp · giảm mỡ, tăng cơ", source.Goal);
    }
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~ClonePhaseHandlerTests"`
Expected: FAIL — `BR025_…`: Goal là "Recomp · giảm mỡ, tăng cơ" (handler còn nhân bản từ nội dung hiện tại).

- [x] **Step 3: Nhân bản dùng `LatestContent()`**

Trong `backend/src/Coaching.Application/Plans/Commands/ClonePhase.cs`, thay dòng `var clone = source.CloneTo(program.Id, coach.Id, student.Id, command.StartDate);` bằng:
```csharp
        // @BR-f06b-phien-ban-giao-an-025: nguồn có phiên bản → nội dung bản mới nhất chưa huỷ (kể cả bản chờ); bản nhân bản không mang phiên bản nào
        // (CloneTo trên bản làm việc — Phase.CreateWorkingCopy không chép phiên bản); nguồn chưa có phiên bản → LatestContent = nội dung hiện tại
        var clone = source.CreateWorkingCopy(source.LatestContent()).CloneTo(program.Id, coach.Id, student.Id, command.StartDate);
```

Run: `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
Expected: PASS toàn bộ (test F05c giữ nguyên kết quả: nguồn chưa có phiên bản → bản làm việc cùng nội dung).

- [x] **Step 4: `PhaseDetailDto` có meta phiên bản**

Trong `backend/src/Coaching.Application/Plans/PhaseDtos.cs`:
1. Thêm ngay trước record `PhaseDetailDto`:
```csharp
/// <summary>@ADR-f06b-phien-ban-giao-an-007 @BR-f06b-phien-ban-giao-an-023: bản đang áp dụng (null = phase chưa có phiên bản).</summary>
public sealed record PhaseVersionMetaDto(int Number, DateOnly EffectiveDate);

/// <summary>@BR-f06b-phien-ban-giao-an-012 @BR-f06b-phien-ban-giao-an-013: bản chờ hiệu lực (tối đa một) — web sửa / huỷ.</summary>
public sealed record PendingVersionDto(Guid Id, int Number, DateOnly EffectiveDate, string Reason);
```
2. Thay hai dòng cuối danh sách tham số `DateOnly? EndedOn = null) // @BR-f06a-phat-hanh-vong-doi-020 @ADR-f06a-phat-hanh-vong-doi-011` bằng:
```csharp
    DateOnly? EndedOn = null, // @BR-f06a-phat-hanh-vong-doi-020 @ADR-f06a-phat-hanh-vong-doi-011
    PhaseVersionMetaDto? CurrentVersion = null, // @BR-f06b-phien-ban-giao-an-023: bản đang áp dụng (bảng nội dung = bản này — ADR-002)
    PendingVersionDto? PendingVersion = null) // @BR-f06b-phien-ban-giao-an-012
```
3. Trong `From(Phase p)`, thay dòng cuối `p.EndedOn);` bằng:
```csharp
        p.EndedOn,
        p.CurrentVersion is { } current ? new PhaseVersionMetaDto(current.Number, current.EffectiveDate) : null,
        p.PendingVersion is { } pending ? new PendingVersionDto(pending.Id, pending.Number, pending.EffectiveDate, pending.Reason) : null);
```

Run: `dotnet build backend/Coaching.slnx`
Expected: Build succeeded, 0 warning (`PhaseVersionViews.FromContent` dựng từ bản làm việc không có phiên bản → hai trường null).

- [x] **Step 5: Integration test đọc theo phiên bản, nhân bản, meta, một nguồn (NFR-001), hiệu năng (NFR-004)**

`backend/tests/Coaching.Api.IntegrationTests/Plans/PhaseVersionReadModelTests.cs`:
```csharp
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseVersionReadModelTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private async Task MakeDueAsync(Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [PhaseVersions] SET [EffectiveDate] = {Today.ToDateTime(TimeOnly.MinValue)} WHERE [PhaseId] = {phaseId} AND [Status] = 'Pending'");
    }

    private static async Task<PhaseDetailDto> CloneAsync(HttpClient admin, Guid sourceId, DateOnly start)
    {
        var target = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var response = await admin.PostAsJsonAsync($"/api/admin/students/{target.Id}/phases/clone", new ClonePhaseCommand(sourceId, start));
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    // @BR-f06b-phien-ban-giao-an-023: qua ngày hiệu lực của bản đổi tên → danh sách + chi tiết phase hôm nay mang tên mới; ngày trước đó vẫn tên cũ
    [Fact]
    public async Task BR023_Todays_name_follows_the_version_in_effect()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        Assert.Equal(HttpStatusCode.Created, (await PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(2), "giảm tải",
            PhaseVersionRequests.WithSets(phase, 4) with { Name = "Phase 3 — giảm tải" })).StatusCode);
        await MakeDueAsync(phase.Id);

        var list = await PhaseRequests.ListAsync(admin, phase.StudentId);

        Assert.Equal("Phase 3 — giảm tải", Assert.Single(list).Name);
        Assert.Equal("Phase 3 — giảm tải", (await PhaseRequests.GetAsync(admin, phase.Id)).Name);
        Assert.Equal(phase.Name, (await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, Today.AddDays(-1))).Phase!.Name);
    }

    // @BR-f06b-phien-ban-giao-an-024: kết thúc hôm nay khi Bản 2 đang áp dụng và Bản 3 chờ → nội dung hiện tại + mọi ngày sau là Bản 2
    [Fact]
    public async Task BR024_An_ended_phase_keeps_the_version_applied_on_its_end_date()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseVersionRequests.RunningAsync(admin, Today.AddDays(-3));
        Assert.Equal(HttpStatusCode.Created, (await PhaseVersionRequests.CreateAsync(admin, phase, Today, "b2",
            PhaseVersionRequests.WithSets(phase, 4))).StatusCode);
        var applied = await PhaseRequests.GetAsync(admin, phase.Id);
        Assert.Equal(HttpStatusCode.Created, (await PhaseVersionRequests.CreateAsync(admin, applied, Today.AddDays(2), "b3",
            PhaseVersionRequests.WithSets(applied, 5))).StatusCode);
        var beforeEnd = await PhaseRequests.GetAsync(admin, phase.Id);

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"{PhaseRequests.PhaseUrl(phase.Id)}/end",
            new { version = beforeEnd.Version })).StatusCode);

        var ended = await PhaseRequests.GetAsync(admin, phase.Id);
        var later = await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, Today.AddDays(5));
        Assert.Equal(("Ended", 4, 2), (ended.Status, ended.Sessions[0].Exercises[0].Sets, ended.CurrentVersion!.Number));
        Assert.Equal((2, 4), (later.VersionNumber, later.Phase!.Sessions[0].Exercises[0].Sets));
    }

    // @BR-f06b-phien-ban-giao-an-025: nhân bản phase có bản chờ → mang nội dung bản chờ, không phiên bản; bản chờ đã huỷ → mang Bản 1
    [Fact]
    public async Task BR025_A_clone_takes_the_latest_version_that_is_not_cancelled()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        var fromPending = await CloneAsync(admin, phase.Id, Today.AddDays(40));
        Assert.Equal(HttpStatusCode.OK, (await PhaseVersionRequests.CancelAsync(admin, phase, v2)).StatusCode);
        var fromVersion1 = await CloneAsync(admin, phase.Id, Today.AddDays(40));

        Assert.Equal(("Draft", 4), (fromPending.Status, fromPending.Sessions[0].Exercises[0].Sets));
        Assert.Empty(await PhaseVersionRequests.ListAsync(admin, fromPending.Id));
        Assert.Equal(3, fromVersion1.Sessions[0].Exercises[0].Sets);
    }

    // @ADR-f06b-phien-ban-giao-an-007: chi tiết phase có bản đang áp dụng và bản chờ (web hiện câu trạng thái, nút sửa / huỷ bản chờ)
    [Fact]
    public async Task BR012_Phase_detail_carries_the_current_and_pending_versions()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));

        Assert.Equal(new PhaseVersionMetaDto(1, Today.AddDays(-3)), phase.CurrentVersion);
        Assert.Equal(new PendingVersionDto(v2, 2, Today.AddDays(2), "vai trái mỏi"), phase.PendingVersion);
    }

    // NFR-f06b-phien-ban-giao-an-001: một nguồn — nội dung "hôm nay" qua GET …/content?date=hôm nay (VersionOn) trùng chi tiết phase (bảng nội dung)
    // và số bản trùng currentVersion; "hôm nay" là ngày giờ Việt Nam của IClock
    [Fact]
    public async Task NFR001_Content_on_today_and_the_phase_detail_agree()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, _) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        var vietnamToday = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);

        var onToday = await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, Today);

        Assert.Equal(vietnamToday, Today);
        Assert.Equal(phase.CurrentVersion!.Number, onToday.VersionNumber);
        Assert.Equal(JsonSerializer.Serialize(phase.Sessions), JsonSerializer.Serialize(onToday.Phase!.Sessions));
        Assert.Equal(2, (await PhaseVersionRequests.ContentOnAsync(admin, phase.Id, Today.AddDays(2))).VersionNumber);
    }

    // NFR-f06b-phien-ban-giao-an-004: tạo, sửa, huỷ, xem danh sách phiên bản p95 < 500 ms với phase 4 tuần × 7 buổi × 10 bài (chạy tay)
    [Fact]
    [Trait("Category", "manual")]
    public async Task NFR004_Version_commands_and_list_are_fast_on_a_full_phase()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Hiệu năng");
        var exercises = new List<Guid>();
        for (var i = 0; i < 10; i++)
            exercises.Add((await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Bài"))).Id);
        var draft = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase lớn", Today.AddDays(-3), 4, 7));
        var full = await SessionExerciseRequests.SaveOkAsync(admin, draft, Enumerable.Range(0, 7)
            .Select(day => new SessionDraft(null, $"Buổi {day + 1}", null, null, null, null, day,
                exercises.Select(id => SessionExerciseRequests.Row(id)).ToList()))
            .ToList());
        var phase = await PhaseLifecycleRequests.PublishOkAsync(admin, full);
        var timings = new Dictionary<string, List<long>> { ["create"] = [], ["update"] = [], ["cancel"] = [], ["list"] = [] };

        async Task<T> TimeAsync<T>(string name, Func<Task<T>> call)
        {
            var watch = Stopwatch.StartNew();
            var result = await call();
            timings[name].Add(watch.ElapsedMilliseconds);
            return result;
        }

        for (var i = 0; i < 20; i++)
        {
            var created = await TimeAsync("create", () => PhaseVersionRequests.CreateAsync(admin, phase, Today.AddDays(1), "đo",
                PhaseVersionRequests.WithSets(phase, 4)));
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var versions = await TimeAsync("list", () => PhaseVersionRequests.ListAsync(admin, phase.Id));
            var current = (await created.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
            var detail = await PhaseVersionRequests.DetailAsync(admin, phase.Id, versions[0].Id);
            var updated = await TimeAsync("update", () => PhaseVersionRequests.UpdateAsync(admin, current, versions[0].Id, Today.AddDays(2), "đo",
                PhaseVersionRequests.WithSets(detail.Phase, 5)));
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            current = (await updated.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
            var cancelled = await TimeAsync("cancel", () => PhaseVersionRequests.CancelAsync(admin, current, versions[0].Id));
            Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
            phase = (await cancelled.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        }

        foreach (var (name, values) in timings)
        {
            var sorted = values.Order().ToList();
            var p95 = sorted[(int)Math.Ceiling(0.95 * sorted.Count) - 1];
            Assert.True(p95 < 500, $"{name}: p95 = {p95} ms ({string.Join(", ", sorted)})");
        }
    }
}
```

Run: `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~PhaseVersionReadModelTests&Category!=manual"`
Expected: PASS (5 test).

- [x] **Step 6: Acceptance — dựng phase đã kết thúc 3 bản, `PhaseVersionReadSteps`**

Trong `backend/tests/Coaching.Acceptance/Support/PhaseVersionApi.cs` thêm vào lớp:
```csharp
    /// <summary>
    /// BR-f06b-phien-ban-giao-an-025 ví dụ 2: phase Kết thúc hôm nay có Bản 1 → 3 đều đã áp dụng (Bản 3 = <paramref name="finalSets"/> set). Dựng thật
    /// qua API bằng tua lùi đồng hồ: phát hành ngày bắt đầu (hôm nay − 21), Bản 2 / Bản 3 hiệu lực ngày kế tiếp (áp dụng ngay), về hôm nay rồi kết thúc.
    /// </summary>
    public async Task CreateEndedWithThreeVersionsAsync(string student, string phase, string exercise, int finalSets)
    {
        var resume = ctx.Clock.GetUtcNow();
        var start = Today.AddDays(-21);
        await students.MoveClockToAsync(new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), StepText.VietnamOffset));
        await CreateRunningAsync(student, phase, start, 4, exercise, finalSets - 2);
        for (var number = 2; number <= 3; number++)
        {
            var day = start.AddDays(number - 1);
            var sets = finalSets - 3 + number;
            await students.MoveClockToAsync(new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), StepText.VietnamOffset));
            var response = await TryCreateAsync(phase, current => WithSetsAsync(current, exercise, sets), day, $"Dựng Bản {number}");
            Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        }
        await students.MoveClockToAsync(resume);
        var ended = await lifecycle.TryEndAsync(phase, null);
        Assert.True(ended.StatusCode == HttpStatusCode.OK, await ended.Content.ReadAsStringAsync());
        Assert.Equal(new[] { 3, 2, 1 }, (await ListAsync(phase)).Select(v => v.Number));
    }
```

`backend/tests/Coaching.Acceptance/Steps/PhaseVersionReadSteps.cs`:
```csharp
using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F06b (Task 5 sở hữu): nội dung phase theo phiên bản áp dụng, phase đã kết thúc, nhân bản lấy bản mới nhất.</summary>
[Binding]
public sealed class PhaseVersionReadSteps(AcceptanceContext ctx, PhaseApi phases, PhaseVersionApi versions, PhaseCloneApi clones)
{
    private const string Q = @"""([^""]*)""";

    private string? _cloneTarget;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // @BR-f06b-phien-ban-giao-an-025 (tiền đề): phase đã kết thúc với Bản 1 → 3 đều đã áp dụng
    [Given("^học viên " + Q + " có phase " + Q + " đã kết thúc với Bản 1, Bản 2 và Bản 3 đều đã áp dụng, Bản 3 có bài " + Q + @" (\d+) set$")]
    public Task EndedWithThreeVersions(string student, string phase, string exercise, int sets) =>
        versions.CreateEndedWithThreeVersionsAsync(student, phase, exercise, sets);

    // @BR-f06b-phien-ban-giao-an-023: coach mở màn Giáo án (danh sách — áp bản tới hạn khi đọc)
    [When("^coach xem phase đang chạy của học viên " + Q + "$")]
    public Task ViewRunningPhase(string student) => phases.ListAsync(student);

    // @BR-f06b-phien-ban-giao-an-025
    [When("^coach nhân bản phase " + Q + " cho học viên " + Q + " bắt đầu " + Q + "$")]
    public async Task Clone(string source, string target, string start)
    {
        _cloneTarget = target;
        await clones.TryCloneAsync(source, target, Date(start));
    }

    // @BR-f06b-phien-ban-giao-an-023: tên trên danh sách và chi tiết phase hôm nay = tên của bản đang áp dụng
    [Then("^phase đang chạy của học viên " + Q + " hôm nay có tên " + Q + "$")]
    public async Task RunningPhaseNamed(string student, string name)
    {
        var running = Assert.Single((await phases.ListAsync(student)).Where(p => p.Status == "Running"));
        Assert.Equal(name, running.Name);
        Assert.Equal(name, (await phases.GetAsync(phases.Ids.Single(kv => kv.Value == running.Id).Key)).Name);
    }

    // @BR-f06b-phien-ban-giao-an-024
    [Then("^nội dung hiện tại của phase " + Q + " có bài " + Q + @" (\d+) set$")]
    public async Task CurrentContentHasSets(string phase, string exercise, int sets) =>
        Assert.Equal(sets, PhaseVersionApi.Row(await phases.GetAsync(phase), exercise).Sets);

    // @BR-f06b-phien-ban-giao-an-025
    [Then("^học viên " + Q + " có phase nháp mới với bài " + Q + @" (\d+) set$")]
    public async Task CloneHasSets(string student, string exercise, int sets)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.Created, await ctx.LastResponse.Content.ReadAsStringAsync());
        var clone = await clones.CloneOfAsync(student);
        Assert.Equal(("Draft", sets), (clone.Status, PhaseVersionApi.Row(clone, exercise).Sets));
    }

    // @BR-f06b-phien-ban-giao-an-025: bản nhân bản không mang theo phiên bản nào
    [Then("^phase nháp mới đó không có phiên bản nào$")]
    public async Task CloneHasNoVersion() => Assert.Empty(await versions.ListAsync(clones.Clones[_cloneTarget!]));
}
```

Run: `dotnet build backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj`
Expected: Build succeeded, 0 warning.

- [x] **Step 7: Bỏ tag 5 scenario cuối, chạy acceptance và đo NFR-004**

Trong `features/giao-an/phat-hanh/phien-ban-giao-an.feature`, xoá dòng `    @ignore @chua-lam-f06b` ngay trên:
- `Scenario: Tên phase hôm nay theo phiên bản đang áp dụng`
- `Scenario: Phase đã kết thúc giữ nội dung phiên bản áp dụng ngày kết thúc`
- `Scenario: Nhân bản lấy nội dung phiên bản chờ`
- `Scenario: Nhân bản phase đã kết thúc lấy phiên bản mới nhất`
- `Scenario: Nhân bản bỏ qua phiên bản đã huỷ`

Run:
```bash
grep -c "@chua-lam-f06b" features/giao-an/phat-hanh/phien-ban-giao-an.feature
dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"
dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~NFR004_Version_commands_and_list_are_fast_on_a_full_phase"
```
Expected: `grep` in `0` (exit 1 vì không còn dòng — đúng); acceptance PASS — cả 51 test của `phien-ban-giao-an.feature` đạt, mọi feature khác vẫn đạt; NFR-004 PASS (p95 mỗi thao tác < 500 ms; nếu đỏ, ghi số đo vào báo cáo task và dừng để quyết định — không nới ngưỡng).

- [x] **Step 8: Chạy cả suite backend + trace coverage rồi commit**

```bash
dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj
dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj
dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "Category!=manual"
bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-05-f06b-phien-ban-giao-an
git add backend/src backend/tests features/giao-an/phat-hanh/phien-ban-giao-an.feature
git commit -m "$(cat <<'EOF'
feat(plans): F06b T5 meta phiên bản trên chi tiết phase, nội dung theo phiên bản, nhân bản lấy bản mới nhất

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```
Expected: ba suite PASS; `trace-coverage` chỉ còn báo `ADR-f06b-phien-ban-giao-an-007` (Task 6) chưa có annotation, mọi BR/ADR backend đã có.

---
### Task 6: [UI] Màn Soạn — phase Đang chạy: chế độ xem / soạn phiên bản

Screen (tech-design §3 "Thiết kế giao diện (UI)"): **Màn Soạn — phase Đang chạy** (`phase-editor`, route `/hoc-vien/:id/giao-an/:phaseId`). Design: `docs/duobexiuuu-coaching-design.html` — pattern màn Soạn (`AdSoanGiaoAn`) + card F06a; luồng phiên bản *(suy ra)*, không có Figma.

**Files:**
- Modify: `frontend/projects/admin/src/app/plans/plan.models.ts`, `frontend/projects/admin/src/app/plans/plan.models.spec.ts`
- Modify: `frontend/projects/admin/src/app/plans/plans.api.ts`, `frontend/projects/admin/src/app/plans/plans.api.spec.ts`
- Modify: `frontend/projects/admin/src/app/plans/phase-editor.component.{ts,html,scss,spec.ts}`

**Interfaces:**
- Consumes: Task 2–5 API — `GET /api/admin/phases/{id}` (`currentVersion`, `pendingVersion`), `GET …/versions/{versionId}` → `{ version, phase }`, `POST …/versions` (201 PhaseDetail), `PUT …/versions/{versionId}` (200 PhaseDetail), `POST …/versions/{versionId}/cancel` `{ version }` (200 PhaseDetail); câu lỗi server (`title`) hiện nguyên văn. Có sẵn — `PhaseEditorComponent` (`draft`, `baseline`, `apply`, `toDraft`, `toBody`, `serialize`, `problemIssues`), `UNSAVED_CHANGES_PROMPT`, `vietnamTodayIso`, `formatDayMonth`, `addDays`, `phaseStatusNotice`.
- Produces:
  ```ts
  // plan.models.ts
  export interface PhaseVersionMeta { number: number; effectiveDate: string; }
  export interface PendingVersionMeta extends PhaseVersionMeta { id: string; reason: string; }
  export type PhaseVersionStatus = 'pending' | 'applied' | 'superseded' | 'cancelled' | 'notApplied';
  export interface PhaseVersionItem { id: string; number: number; effectiveDate: string; reason: string; changes: string[];
    status: PhaseVersionStatus; createdBy: string; createdAt: string; }
  export interface PhaseVersionDetail { version: PhaseVersionItem; phase: PhaseDetail; }
  export interface PhaseVersionBody { version: string; effectiveDate: string; reason: string; content: SavePhaseBody; }
  export interface CancelVersionBody { version: string; }
  // PhaseDetail thêm: currentVersion?: PhaseVersionMeta | null; pendingVersion?: PendingVersionMeta | null;
  export function effectiveDateRange(today: string, endDate: string): { min: string; max: string; initial: string };
  export function versionSavedNotice(number: number, effectiveDate: string, today: string): string;
  // phaseStatusNotice: tham số thêm currentVersion?; Running → "Phase đang chạy, đang áp dụng Bản {n} từ {dd/MM}. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực."
  // plans.api.ts
  getVersion(id, versionId): Observable<PhaseVersionDetail>; createVersion(id, body: PhaseVersionBody): Observable<PhaseDetail>;
  updateVersion(id, versionId, body: PhaseVersionBody): Observable<PhaseDetail>; cancelVersion(id, versionId, body: CancelVersionBody): Observable<PhaseDetail>;
  ```

**Owns:** `@ADR-f06b-phien-ban-giao-an-007`

**Lệch / Giả định (UI *(suy ra)*):**
- Tiêu đề khung "Lưu phiên bản": "Phiên bản mới" (tạo) / "Sửa Bản {n}" (sửa bản chờ), 15px 600 như tiêu đề card panel F06a. Câu thành công khi huỷ bản chờ: "Đã huỷ Bản {n}." (tech-design không nêu).
- Câu "Bản {n} chờ hiệu lực từ {dd/MM}." đặt cùng hàng các câu trạng thái (`.msg role=status`) dưới tiêu đề, nút "Sửa bản chờ" / "Huỷ bản chờ" ở `.head-actions`.
- Phase Đang chạy chưa có phiên bản (dữ liệu trước F06b): câu trạng thái "Phase đang chạy. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.".
- Ở chế độ phiên bản ẩn "+ Thêm buổi" (màn Thêm buổi lưu thẳng — phase Đang chạy bị 409); "Xoá buổi" vẫn có (sửa trong bản làm việc).
- Kiểm trên web trước khi gửi: lý do trống → "Nhập lý do của phiên bản." (cùng câu server).

- [x] **Step 1: Test model + API (đỏ)**

Trong `frontend/projects/admin/src/app/plans/plan.models.spec.ts`:
1. Thêm `effectiveDateRange, versionSavedNotice` vào import từ `./plan.models`.
2. Trong test `explains what can be edited in each status`, thay khối kỳ vọng Running bằng:
```ts
    expect(phaseStatusNotice({ status: 'Running', startDate: '2026-11-10' }))
      .toBe('Phase đang chạy. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.');
    // @ADR-f06b-phien-ban-giao-an-007
    expect(phaseStatusNotice({ status: 'Running', startDate: '2026-11-10', currentVersion: { number: 2, effectiveDate: '2026-11-24' } }))
      .toBe('Phase đang chạy, đang áp dụng Bản 2 từ 24/11. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.');
```
3. Thêm vào cuối file:
```ts
describe('F06b phiên bản giáo án', () => {
  // @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010: [hôm nay, kết thúc dự kiến], mặc định ngày mai
  // (ngày mai vượt → hôm nay); phase đã quá ngày kết thúc dự kiến → chỉ hôm nay
  it('bounds the effective date between today and the planned end', () => {
    expect(effectiveDateRange('2026-11-23', '2026-12-07')).toEqual({ min: '2026-11-23', max: '2026-12-07', initial: '2026-11-24' });
    expect(effectiveDateRange('2026-12-07', '2026-12-07')).toEqual({ min: '2026-12-07', max: '2026-12-07', initial: '2026-12-07' });
    expect(effectiveDateRange('2026-12-09', '2026-12-07')).toEqual({ min: '2026-12-09', max: '2026-12-09', initial: '2026-12-09' });
  });

  // @ADR-f06b-phien-ban-giao-an-007: câu thành công sau "Lưu phiên bản"
  it('words the saved line by effective date', () => {
    expect(versionSavedNotice(2, '2026-11-24', '2026-11-23')).toBe('Đã lưu Bản 2, hiệu lực từ 24/11.');
    expect(versionSavedNotice(2, '2026-11-23', '2026-11-23')).toBe('Đã lưu Bản 2, đang áp dụng từ hôm nay.');
  });
});
```

Trong `frontend/projects/admin/src/app/plans/plans.api.spec.ts`, thêm test vào cuối `describe('PlansApi')`:
```ts
  // @ADR-f06b-phien-ban-giao-an-007: phiên bản — đọc bản chờ, tạo, sửa, huỷ
  it('reads, creates, edits and cancels a version', () => {
    const { api, http } = setup();
    const content = { name: 'Phase 2', startDate: '2026-11-10', weeks: 4, sessionsPerWeek: 4, goal: null, scheduleNote: null, sessions: [], version: 'v1' };
    const body = { version: 'v1', effectiveDate: '2026-11-24', reason: 'vai trái mỏi', content };

    api.getVersion('p1', 'v2').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1/versions/v2' });

    api.createVersion('p1', body).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p1/versions' }).request.body).toEqual(body);

    api.updateVersion('p1', 'v2', body).subscribe();
    expect(http.expectOne({ method: 'PUT', url: '/api/admin/phases/p1/versions/v2' }).request.body).toEqual(body);

    api.cancelVersion('p1', 'v2', { version: 'v1' }).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/phases/p1/versions/v2/cancel' }).request.body).toEqual({ version: 'v1' });
  });
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/plan.models.spec.ts" --include="**/plans/plans.api.spec.ts"`
Expected: FAIL biên dịch — `effectiveDateRange`, `versionSavedNotice`, `getVersion`… chưa có.

- [x] **Step 2: Model + API**

Trong `frontend/projects/admin/src/app/plans/plan.models.ts`:
1. Trong `interface PhaseDetail`, thêm ngay sau `checkInMetrics: CheckInMetricModel[];`:
```ts
  /** @ADR-f06b-phien-ban-giao-an-007: bản đang áp dụng (null = phase chưa có phiên bản). */
  currentVersion?: PhaseVersionMeta | null;
  /** @BR-f06b-phien-ban-giao-an-012: bản chờ hiệu lực (tối đa một). */
  pendingVersion?: PendingVersionMeta | null;
```
2. Thêm vào cuối file:
```ts
/** @ADR-f06b-phien-ban-giao-an-007: bản đang áp dụng của phase Đang chạy / Kết thúc. */
export interface PhaseVersionMeta {
  number: number;
  effectiveDate: string;
}

/** @BR-f06b-phien-ban-giao-an-012 @BR-f06b-phien-ban-giao-an-013: bản chờ — web sửa / huỷ. */
export interface PendingVersionMeta extends PhaseVersionMeta {
  id: string;
  reason: string;
}

export type PhaseVersionStatus = 'pending' | 'applied' | 'superseded' | 'cancelled' | 'notApplied';

/** GET /api/admin/phases/{id}/versions — một dòng (mới → cũ); `createdAt` ISO có offset +07:00. */
export interface PhaseVersionItem {
  id: string;
  number: number;
  effectiveDate: string;
  reason: string;
  changes: string[];
  status: PhaseVersionStatus;
  createdBy: string;
  createdAt: string;
}

/** GET …/versions/{versionId}: meta + nội dung bản chụp (cùng dạng PhaseDetail — editor nạp bản chờ). */
export interface PhaseVersionDetail {
  version: PhaseVersionItem;
  phase: PhaseDetail;
}

/** POST …/versions và PUT …/versions/{versionId}: `content` = thân lưu như Lưu nháp. */
export interface PhaseVersionBody {
  version: string;
  effectiveDate: string;
  reason: string;
  content: SavePhaseBody;
}

/** POST …/versions/{versionId}/cancel. */
export interface CancelVersionBody {
  version: string;
}

/**
 * @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010 @ADR-f06b-phien-ban-giao-an-007: ô "Ngày hiệu lực"
 * — min hôm nay, max ngày kết thúc dự kiến, mặc định ngày mai (ngày mai vượt max → hôm nay); phase đã quá ngày kết thúc dự kiến → min = max = hôm nay.
 */
export function effectiveDateRange(today: string, endDate: string): { min: string; max: string; initial: string } {
  if (today > endDate) return { min: today, max: today, initial: today };
  const tomorrow = addDays(today, 1);
  return { min: today, max: endDate, initial: tomorrow > endDate ? today : tomorrow };
}

/** @ADR-f06b-phien-ban-giao-an-007: câu `.msg.ok` sau "Lưu phiên bản" (tech-design §3 UI). */
export function versionSavedNotice(number: number, effectiveDate: string, today: string): string {
  return effectiveDate === today
    ? `Đã lưu Bản ${number}, đang áp dụng từ hôm nay.`
    : `Đã lưu Bản ${number}, hiệu lực từ ${formatDayMonth(effectiveDate)}.`;
}
```
3. Thay chữ ký và nhánh `Running` của `phaseStatusNotice`:
```ts
export function phaseStatusNotice(p: { status: PhaseStatus; startDate: string; endedOn?: string | null; currentVersion?: PhaseVersionMeta | null }): string | null {
```
```ts
    case 'Running':
      // @ADR-f06b-phien-ban-giao-an-007: chỉnh phase đang chạy bằng phiên bản (F06a: chỉ xem)
      return p.currentVersion
        ? `Phase đang chạy, đang áp dụng Bản ${p.currentVersion.number} từ ${formatDayMonth(p.currentVersion.effectiveDate)}. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.`
        : 'Phase đang chạy. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.';
```

Trong `frontend/projects/admin/src/app/plans/plans.api.ts`:
1. Thêm `CancelVersionBody, PhaseVersionBody, PhaseVersionDetail` vào import từ `./plan.models`.
2. Thêm method trước `exerciseDefaults`:
```ts
  /** @ADR-f06b-phien-ban-giao-an-007: bản chờ + nội dung bản chụp (editor nạp để sửa). */
  getVersion(id: string, versionId: string): Observable<PhaseVersionDetail> {
    return this.http.get<PhaseVersionDetail>(this.url(`/phases/${id}/versions/${versionId}`));
  }

  /** @BR-f06b-phien-ban-giao-an-001: 201 = phase sau khi tạo (bản chờ mới, hoặc bản đang áp dụng mới khi hiệu lực hôm nay). */
  createVersion(id: string, body: PhaseVersionBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/versions`), body);
  }

  /** @BR-f06b-phien-ban-giao-an-013: 200 = phase sau khi sửa bản chờ. */
  updateVersion(id: string, versionId: string, body: PhaseVersionBody): Observable<PhaseDetail> {
    return this.http.put<PhaseDetail>(this.url(`/phases/${id}/versions/${versionId}`), body);
  }

  /** @BR-f06b-phien-ban-giao-an-014: 200 = phase sau khi huỷ bản chờ. */
  cancelVersion(id: string, versionId: string, body: CancelVersionBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/versions/${versionId}/cancel`), body);
  }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/plan.models.spec.ts" --include="**/plans/plans.api.spec.ts"`
Expected: PASS.

- [x] **Step 3: Test màn Soạn chế độ phiên bản (đỏ)**

Trong `frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts`:
1. Đổi import vitest thành `import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';`.
2. Trong test `it.each([...])('is read-only for a %s phase'…)`, thay dòng Running bằng:
```ts
      ['Running', null, 'Phase đang chạy. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.'],
```
3. Thêm khối sau ngay trước dấu `});` đóng `describe('PhaseEditorComponent')`:
```ts
  describe('phiên bản giáo án (F06b)', () => {
    beforeEach(() => {
      vi.useFakeTimers({ toFake: ['Date'] });
      vi.setSystemTime(new Date('2026-11-23T03:00:00Z')); // 10:00 ngày 23/11 giờ Việt Nam
    });
    afterEach(() => vi.useRealTimers());

    const running = (overrides: Partial<PhaseDetail> = {}) => phase({
      status: 'Running', startDate: '2026-11-10', endDate: '2026-12-07', currentVersion: { number: 1, effectiveDate: '2026-11-10' },
      pendingVersion: null, ...overrides,
    });
    const pending = { id: 'v2', number: 2, effectiveDate: '2026-11-28', reason: 'vai trái mỏi' };
    const notices = (el: HTMLElement) => [...el.querySelectorAll('p.msg[role="status"]')].map((p) => p.textContent?.trim());
    const dateInput = (el: HTMLElement) => el.querySelector('.version-box input[type="date"]') as HTMLInputElement;
    const reasonInput = (el: HTMLElement) => el.querySelector('.version-box textarea') as HTMLTextAreaElement;

    async function versionMode(initial = running()) {
      const s = await setup(initial);
      s.button('Tạo phiên bản mới')!.click();
      s.fixture.detectChanges();
      return s;
    }

    // @ADR-f06b-phien-ban-giao-an-007: chế độ xem — câu trạng thái nêu bản đang áp dụng, nút "Tạo phiên bản mới", vùng sửa tắt, không "Lưu nháp"
    it('shows the version in effect and offers a new version', async () => {
      const s = await setup(running());

      expect(notices(s.el)).toContain('Phase đang chạy, đang áp dụng Bản 1 từ 10/11. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực.');
      expect(s.button('Tạo phiên bản mới')?.classList.contains('primary')).toBe(true);
      expect(s.button('Lưu nháp')).toBeUndefined();
      expect(s.field('Tên buổi').matches(':disabled')).toBe(true);
      expect(s.q('.version-box')).toBeNull();
    });

    // @ADR-f06b-phien-ban-giao-an-007 @BR-f06b-phien-ban-giao-an-003 @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009: chế độ soạn —
    // mở sửa mọi tab trừ ngày bắt đầu / số tuần; ngày hiệu lực mặc định ngày mai trong [hôm nay, kết thúc dự kiến]
    it('opens version mode with tomorrow as the default effective date', async () => {
      const s = await versionMode();

      const date = dateInput(s.el);
      expect([date.value, date.min, date.max]).toEqual(['2026-11-24', '2026-11-23', '2026-12-07']);
      expect(s.q('.version-box h2').textContent?.trim()).toBe('Phiên bản mới');
      expect(reasonInput(s.el).maxLength).toBe(500);
      expect(s.field('Tên buổi').matches(':disabled')).toBe(false);
      expect(s.field('Số tuần của phase').matches(':disabled')).toBe(true);
      expect(s.button('Tạo phiên bản mới')).toBeUndefined();
      expect(s.q('a.add-session')).toBeNull();
      s.tab('Phần giáo án', 'Tổng quan phase').click();
      s.fixture.detectChanges();
      expect([s.q<HTMLInputElement>('#bd').disabled, s.q<HTMLSelectElement>('#tl').disabled, s.q<HTMLInputElement>('#tp').disabled])
        .toEqual([true, true, false]);
    });

    // @BR-f06b-phien-ban-giao-an-010: phase đã quá ngày kết thúc dự kiến → chỉ chọn được hôm nay
    it('only offers today for an overdue running phase', async () => {
      vi.setSystemTime(new Date('2026-12-09T03:00:00Z'));
      const s = await versionMode();

      const date = dateInput(s.el);
      expect([date.value, date.min, date.max]).toEqual(['2026-12-09', '2026-12-09', '2026-12-09']);
    });

    // @BR-f06b-phien-ban-giao-an-001: "Lưu phiên bản" → POST …/versions { version, effectiveDate, reason (đã trim), content }; về chế độ xem với
    // câu "Đã lưu Bản n, hiệu lực từ dd/MM." và nút sửa / huỷ bản chờ
    it('saves a new pending version and returns to view mode', async () => {
      const s = await versionMode();
      s.choose(s.cell(0, 'Sets'), '4');
      s.type(reasonInput(s.el), ' vai trái mỏi ');

      s.button('Lưu phiên bản')!.click();
      const req = s.http.expectOne({ method: 'POST', url: `${PHASE}/versions` });
      expect(req.request.body).toMatchObject({ version: 'AAAAAAAAB9E=', effectiveDate: '2026-11-24', reason: 'vai trái mỏi' });
      expect(req.request.body.content.sessions[0].exercises[0].sets).toBe(4);
      req.flush(running({ pendingVersion: { ...pending, effectiveDate: '2026-11-24' } }));
      await s.render();

      expect(s.q('.msg.ok').textContent?.trim()).toBe('Đã lưu Bản 2, hiệu lực từ 24/11.');
      expect(s.q('.version-box')).toBeNull();
      expect(notices(s.el)).toContain('Bản 2 chờ hiệu lực từ 24/11.');
      expect([s.button('Sửa bản chờ')?.className, s.button('Huỷ bản chờ')?.className]).toEqual(['primary', 'secondary']);
    });

    // @BR-f06b-phien-ban-giao-an-008: hiệu lực hôm nay → "Đã lưu Bản n, đang áp dụng từ hôm nay."
    it('says the version applies from today when the effective date is today', async () => {
      const s = await versionMode();
      s.choose(s.cell(0, 'Sets'), '4');
      s.type(dateInput(s.el), '2026-11-23');
      s.type(reasonInput(s.el), 'vai trái mỏi');

      s.button('Lưu phiên bản')!.click();
      s.http.expectOne({ method: 'POST', url: `${PHASE}/versions` })
        .flush(running({ currentVersion: { number: 2, effectiveDate: '2026-11-23' } }));
      await s.render();

      expect(s.q('.msg.ok').textContent?.trim()).toBe('Đã lưu Bản 2, đang áp dụng từ hôm nay.');
    });

    // @BR-f06b-phien-ban-giao-an-006: chưa ghi lý do → báo ngay, không gửi
    it('asks for a reason before sending', async () => {
      const s = await versionMode();

      s.button('Lưu phiên bản')!.click();
      s.fixture.detectChanges();

      s.http.expectNone(`${PHASE}/versions`);
      expect(s.q('[role="alert"] .msg').textContent?.trim()).toBe('Nhập lý do của phiên bản.');
    });

    // @ADR-f06b-phien-ban-giao-an-007: lỗi server hiện nguyên văn trong role=alert, vẫn ở chế độ soạn
    it('shows the server message of a rejected version', async () => {
      const s = await versionMode();
      s.type(reasonInput(s.el), 'ghi mốc');

      s.button('Lưu phiên bản')!.click();
      s.http.expectOne({ method: 'POST', url: `${PHASE}/versions` }).flush(
        { code: 'phase.version_no_change', title: 'Phiên bản không có thay đổi nào so với phiên bản trước.' },
        { status: 400, statusText: 'Bad Request' });
      await s.render();

      expect(s.q('[role="alert"] .msg').textContent?.trim()).toBe('Phiên bản không có thay đổi nào so với phiên bản trước.');
      expect(s.q('.version-box')).not.toBeNull();
    });

    // @BR-f06b-phien-ban-giao-an-013: sửa bản chờ — nạp nội dung của chính bản chờ, ngày + lý do của nó; lưu bằng PUT …/versions/{id}
    it('edits the pending version from its own content', async () => {
      const s = await setup(running({ pendingVersion: pending }));
      expect(notices(s.el)).toContain('Bản 2 chờ hiệu lực từ 28/11.');

      s.button('Sửa bản chờ')!.click();
      s.http.expectOne({ method: 'GET', url: `${PHASE}/versions/v2` }).flush({
        version: { id: 'v2', number: 2, effectiveDate: '2026-11-28', reason: 'vai trái mỏi', changes: ['Barbell Bench Press: 3 → 4 set'],
          status: 'pending', createdBy: 'Coach Duobexiuuu', createdAt: '2026-11-23T10:40:00+07:00' },
        phase: running({ sessions: [{ ...phase().sessions[0], exercises: [{ ...bench, sets: 4 }, arnold] }, ...phase().sessions.slice(1)] }),
      });
      await s.render();

      expect(s.q('.version-box h2').textContent?.trim()).toBe('Sửa Bản 2');
      expect([dateInput(s.el).value, reasonInput(s.el).value, s.rowValues(0)[1]]).toEqual(['2026-11-28', 'vai trái mỏi', '4']);
      s.choose(s.cell(0, 'Sets'), '5');
      s.button('Lưu phiên bản')!.click();
      const req = s.http.expectOne({ method: 'PUT', url: `${PHASE}/versions/v2` });
      expect(req.request.body).toMatchObject({ effectiveDate: '2026-11-28', reason: 'vai trái mỏi' });
      expect(req.request.body.content.sessions[0].exercises[0].sets).toBe(5);
      req.flush(running({ pendingVersion: pending }));
      await s.render();

      expect(s.q('.msg.ok').textContent?.trim()).toBe('Đã lưu Bản 2, hiệu lực từ 28/11.');
    });

    // @BR-f06b-phien-ban-giao-an-014: huỷ bản chờ sau khi xác nhận → POST …/versions/{id}/cancel { version }
    it('cancels the pending version after confirming', async () => {
      const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
      const s = await setup(running({ pendingVersion: pending }));

      s.button('Huỷ bản chờ')!.click();

      expect(confirm).toHaveBeenCalledWith('Huỷ Bản 2? Phiên bản này sẽ không được áp dụng.');
      const req = s.http.expectOne({ method: 'POST', url: `${PHASE}/versions/v2/cancel` });
      expect(req.request.body).toEqual({ version: 'AAAAAAAAB9E=' });
      req.flush(running());
      await s.render();
      expect(s.q('.msg.ok').textContent?.trim()).toBe('Đã huỷ Bản 2.');
      expect(s.button('Tạo phiên bản mới')).toBeDefined();
    });

    // @ADR-f06b-phien-ban-giao-an-007: "Huỷ" khi còn thay đổi → hỏi như rời màn (unsavedChangesGuard); không đồng ý → ở lại; đồng ý → về bản đang áp dụng
    it('asks before leaving version mode with unsaved changes', async () => {
      const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
      const s = await versionMode();
      s.choose(s.cell(0, 'Sets'), '4');

      s.button('Huỷ')!.click();
      s.fixture.detectChanges();
      expect(confirm).toHaveBeenCalledWith('Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?');
      expect(s.q('.version-box')).not.toBeNull();

      confirm.mockReturnValue(true);
      s.button('Huỷ')!.click();
      s.fixture.detectChanges();
      expect(s.q('.version-box')).toBeNull();
      expect(s.rowValues(0)[1]).toBe('3');
    });

    // @BR-f06b-phien-ban-giao-an-005: học viên đã kết thúc coaching → không có nút phiên bản
    it('offers no version actions once the coaching has ended', async () => {
      const s = await setup(running({ pendingVersion: pending }), 'Ended');

      expect(s.button('Tạo phiên bản mới')).toBeUndefined();
      expect(s.button('Sửa bản chờ')).toBeUndefined();
      expect(s.button('Huỷ bản chờ')).toBeUndefined();
    });
  });
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-editor.component.spec.ts"`
Expected: FAIL — test F06b không tìm thấy nút "Tạo phiên bản mới" / `.version-box`; test Running cũ đỏ vì câu trạng thái chưa đổi (đã đổi ở Step 2 → chỉ còn đỏ phần F06b).

- [x] **Step 4: `phase-editor.component.ts`**

1. Thay import model và guard:
```ts
import {
  CheckInMetricCode, DEFAULT_DOSE, MealModel, MenuModel, PHASE_STATUS_LABEL, PendingVersionMeta, PhaseDetail, PhaseVersionBody, REPS_OPTIONS, REST_OPTIONS, RIR_OPTIONS, RPE_OPTIONS, SESSIONS_PER_WEEK_OPTIONS, SESSION_TYPES,
  SETS_OPTIONS, STUDENT_ENDED_NOTICE, SavePhaseBody, SupplementModel, TargetsModel, WEEKDAY_LABELS, WEEK_OPTIONS, defaultMuscles, effectiveDateRange, formatDayMonth, phaseEndDate, phaseStatusNotice,
  versionSavedNotice, vietnamTodayIso,
} from './plan.models';
```
và `import { HasUnsavedChanges, UNSAVED_CHANGES_PROMPT } from './unsaved-changes.guard';`.

2. Thêm ngay sau `private readonly savedAt = signal<Date | null>(null);`:
```ts
  /** @ADR-f06b-phien-ban-giao-an-007: phase Đang chạy — 'view' (bản đang áp dụng, chỉ xem) hoặc 'version' (soạn phiên bản). */
  protected readonly mode = signal<'view' | 'version'>('view');
  /** Bản chờ đang sửa; null = tạo phiên bản mới. */
  protected readonly editing = signal<PendingVersionMeta | null>(null);
  protected readonly effectiveDate = signal('');
  protected readonly reason = signal('');
  /** Câu báo thành công (`.msg.ok`). */
  protected readonly notice = signal<string | null>(null);
  /** NFR-f06b-phien-ban-giao-an-001: hôm nay theo giờ Việt Nam — lấy lại mỗi lần mở chế độ phiên bản. */
  protected readonly today = signal(vietnamTodayIso());
```

3. Thay computed `locked` bằng:
```ts
  // @BR-f06a-phat-hanh-vong-doi-033: Kết thúc chỉ xem; @ADR-f06b-phien-ban-giao-an-007: Đang chạy chỉ xem trừ khi đang soạn phiên bản
  // (lưu trực tiếp vẫn 409 phase.not_editable — @BR-f06a-phat-hanh-vong-doi-032)
  protected readonly locked = computed(() => {
    const status = this.phase()?.status;
    return status === 'Ended' || (status === 'Running' && this.mode() !== 'version');
  });
  /** Lưu trực tiếp (Lưu nháp / Lưu thay đổi) chỉ cho Nháp và Đã lên lịch — phase Đang chạy lưu bằng phiên bản. */
  protected readonly canSaveDirect = computed(() => {
    const status = this.phase()?.status;
    return status === 'Draft' || status === 'Scheduled';
  });
  /** @BR-f06b-phien-ban-giao-an-003: phiên bản không đổi ngày bắt đầu và số tuần. */
  protected readonly datesLocked = computed(() => this.phase()?.status === 'Running');
  /** @ADR-f06b-phien-ban-giao-an-007 @BR-f06b-phien-ban-giao-an-005: nút phiên bản ở chế độ xem; học viên đã kết thúc coaching → không có. */
  protected readonly versionActions = computed(() =>
    this.phase()?.status === 'Running' && this.mode() === 'view' && this.student()?.coachingStatus !== 'Ended');
  protected readonly pendingNotice = computed(() => {
    const v = this.phase()?.pendingVersion;
    return v && this.mode() === 'view' ? `Bản ${v.number} chờ hiệu lực từ ${formatDayMonth(v.effectiveDate)}.` : null;
  });
  /** @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010 */
  protected readonly dateRange = computed(() => {
    const p = this.phase();
    return p ? effectiveDateRange(this.today(), p.endDate) : null;
  });
```

4. Thay toàn bộ method `save()` bằng:
```ts
  // @BR-f05a-phase-buoi-tap-016 @BR-f05a-phase-buoi-tap-029
  protected async save(): Promise<void> {
    const d = this.draft();
    const p = this.phase();
    if (!d || !p || this.busy() || this.pendingDefaults() > 0) return;
    this.clearMessages();
    if (!this.checkDraft(d)) return;
    this.busy.set(true);
    try {
      this.apply(await firstValueFrom(this.plans.savePhase(p.id, toBody(d, p.version, this.original()))));
      this.savedAt.set(new Date());
    } catch (error) {
      this.report(error, 'Không lưu được. Vui lòng thử lại.');
    } finally {
      this.busy.set(false);
    }
  }

  // @ADR-f06b-phien-ban-giao-an-007 @BR-f06b-phien-ban-giao-an-001: soạn phiên bản từ bản đang áp dụng (nội dung đang hiện)
  protected startVersion(): void {
    const p = this.phase();
    if (!p || this.busy()) return;
    this.clearMessages();
    this.today.set(vietnamTodayIso());
    this.editing.set(null);
    this.effectiveDate.set(effectiveDateRange(this.today(), p.endDate).initial);
    this.reason.set('');
    this.mode.set('version');
  }

  // @BR-f06b-phien-ban-giao-an-013: sửa bản chờ — nạp nội dung của chính bản chờ
  protected async editPending(): Promise<void> {
    const p = this.phase();
    const pending = p?.pendingVersion;
    if (!p || !pending || this.busy()) return;
    this.clearMessages();
    this.busy.set(true);
    try {
      const detail = await firstValueFrom(this.plans.getVersion(p.id, pending.id));
      this.loadDraft(detail.phase);
      this.today.set(vietnamTodayIso());
      this.editing.set(pending);
      this.effectiveDate.set(pending.effectiveDate);
      this.reason.set(pending.reason);
      this.mode.set('version');
    } catch (error) {
      this.report(error, 'Không tải được bản chờ. Vui lòng thử lại.');
    } finally {
      this.busy.set(false);
    }
  }

  // @BR-f06b-phien-ban-giao-an-014: huỷ bản chờ (hỏi trước)
  protected async cancelPending(): Promise<void> {
    const p = this.phase();
    const pending = p?.pendingVersion;
    if (!p || !pending || this.busy()) return;
    if (!window.confirm(`Huỷ Bản ${pending.number}? Phiên bản này sẽ không được áp dụng.`)) return;
    this.clearMessages();
    this.busy.set(true);
    try {
      this.apply(await firstValueFrom(this.plans.cancelVersion(p.id, pending.id, { version: p.version })));
      this.notice.set(`Đã huỷ Bản ${pending.number}.`);
    } catch (error) {
      this.report(error, 'Không huỷ được bản chờ. Vui lòng thử lại.');
    } finally {
      this.busy.set(false);
    }
  }

  // @ADR-f06b-phien-ban-giao-an-007: "Lưu phiên bản" — tạo mới hoặc sửa bản chờ; server kiểm mọi quy tắc (BR-001 … 013, 026), câu báo nguyên văn
  protected async saveVersion(): Promise<void> {
    const d = this.draft();
    const p = this.phase();
    if (!d || !p || this.busy() || this.pendingDefaults() > 0) return;
    this.clearMessages();
    if (!this.checkDraft(d)) return;
    // @BR-f06b-phien-ban-giao-an-006: server kiểm lại
    if (!this.reason().trim()) {
      this.error.set('Nhập lý do của phiên bản.');
      return;
    }
    const editing = this.editing();
    const body: PhaseVersionBody = {
      version: p.version, effectiveDate: this.effectiveDate(), reason: this.reason().trim(), content: toBody(d, p.version, this.original()),
    };
    this.busy.set(true);
    try {
      const saved = await firstValueFrom(editing ? this.plans.updateVersion(p.id, editing.id, body) : this.plans.createVersion(p.id, body));
      this.apply(saved);
      const number = body.effectiveDate === this.today() ? saved.currentVersion?.number : saved.pendingVersion?.number;
      if (number !== undefined) this.notice.set(versionSavedNotice(number, body.effectiveDate, this.today()));
    } catch (error) {
      this.report(error, 'Không lưu được phiên bản. Vui lòng thử lại.');
    } finally {
      this.busy.set(false);
    }
  }

  // "Huỷ" ở khung phiên bản: còn thay đổi thì hỏi cùng câu của unsavedChangesGuard, rồi về bản đang áp dụng
  protected cancelVersionMode(): void {
    if (this.dirty() && !window.confirm(UNSAVED_CHANGES_PROMPT)) return;
    const p = this.phase();
    if (p) this.apply(p);
  }

  /** Kiểm trên web trước khi gửi — dùng chung Lưu nháp và Lưu phiên bản. */
  private checkDraft(d: DraftPhase): boolean {
    const blank = d.sessions.findIndex((s) => s.exercises.some((e) => !e.exerciseId));
    if (blank >= 0) {
      this.tab.set('lich');
      this.selected.set(blank);
      this.error.set(`Chọn bài tập cho mọi dòng của Buổi ${blank + 1} trước khi lưu.`);
      return false;
    }
    // @BR-f05b-thuc-don-chi-tieu-022: món vừa đổi mà chưa nhập lượng thì chưa lưu
    if (d.meals.some((m) => m.items.some((i) => i.quantity === null))) {
      this.tab.set('dd');
      this.error.set('Nhập lượng cho mọi món trong thực đơn trước khi lưu.');
      return false;
    }
    if (!this.targetsValid()) {
      this.tab.set('ci');
      this.error.set('Sửa chỉ tiêu chưa hợp lệ trước khi lưu.');
      return false;
    }
    this.targetErrors.set({});
    return true;
  }

  /** Lỗi server: 409 phase.version_conflict → câu xung đột + "Tải lại"; còn lại → câu báo (+ buổi vi phạm, + lỗi chỉ tiêu cạnh ô). */
  private report(error: unknown, fallback: string): void {
    if (problemCode(error) === 'phase.version_conflict') {
      this.conflict.set(problemTitle(error, VERSION_CONFLICT));
      return;
    }
    this.error.set(problemTitle(error, fallback));
    this.issues.set(problemIssues(error)); // @BR-f06a-phat-hanh-vong-doi-031
    // @BR-f05b-thuc-don-chi-tieu-036 … 042: lỗi target.* đặt cạnh ô theo extensions.field (ASP.NET làm phẳng ra cấp gốc)
    const field = error instanceof HttpErrorResponse ? error.error?.field : undefined;
    if (problemCode(error)?.startsWith('target.') && typeof field === 'string') {
      this.targetErrors.set({ [field as TargetsField]: problemTitle(error, '') });
      this.tab.set('ci');
    }
  }

  private clearMessages(): void {
    this.error.set(null);
    this.conflict.set(null);
    this.issues.set([]);
    this.notice.set(null);
  }
```

5. Thay method `apply` bằng:
```ts
  private apply(p: PhaseDetail): void {
    this.phase.set(p);
    this.loadDraft(p);
    // @ADR-f06b-phien-ban-giao-an-007: mỗi lần nạp bản server → chế độ xem
    this.mode.set('view');
    this.editing.set(null);
    this.notice.set(null);
    this.conflict.set(null);
    this.error.set(null);
    this.issues.set([]);
    // Ô đọc lại từ DTO. targetsValid giữ theo targets-editor: ô chữ đang lỗi vẫn còn sau "Tải lại" (409) nên vẫn chặn lưu.
    this.targetErrors.set({});
  }

  /** Bản đang soạn + bản gốc từ một PhaseDetail (phase thật, hoặc nội dung bản chờ khi sửa phiên bản — phase() giữ nguyên). */
  private loadDraft(p: PhaseDetail): void {
    const d = toDraft(p);
    // Bản gốc của server, giờ ăn chuẩn hoá "HH:mm" như thực đơn đang soạn để so "giống hệt" (BR-027)
    this.original.set(p.originalMenu && { ...p.originalMenu, meals: toMeals(p.originalMenu.meals) });
    this.draft.set(d);
    this.baseline.set(serialize(d));
  }
```

- [x] **Step 5: `phase-editor.component.html`**

1. Trong `.head-actions`, thay khối
```html
      @if (!locked()) {
        <button type="button" class="secondary" [disabled]="busy() || readOnly() || pendingDefaults() > 0" (click)="save()">{{ saveLabel() }}</button>
      }
```
bằng:
```html
      @if (canSaveDirect()) {
        <button type="button" class="secondary" [disabled]="busy() || readOnly() || pendingDefaults() > 0" (click)="save()">{{ saveLabel() }}</button>
      }
      <!-- @ADR-f06b-phien-ban-giao-an-007: phase Đang chạy (chế độ xem) chỉnh bằng phiên bản -->
      @if (versionActions()) {
        @if (phase()!.pendingVersion) {
          <button type="button" class="primary" [disabled]="busy()" (click)="editPending()">Sửa bản chờ</button>
          <button type="button" class="secondary" [disabled]="busy()" (click)="cancelPending()">Huỷ bản chờ</button>
        } @else {
          <button type="button" class="primary" [disabled]="busy()" (click)="startVersion()">Tạo phiên bản mới</button>
        }
      }
```
2. Ngay sau khối `@if (statusNotice(); as n) { … }` thêm:
```html
  @if (pendingNotice(); as n) {
    <p class="msg" role="status">{{ n }}</p>
  }
  @if (notice(); as n) {
    <p class="msg ok" role="status">{{ n }}</p>
  }
```
3. Ngay trước `<div role="tablist" aria-label="Phần giáo án" class="tabs">` thêm:
```html
  <!-- @ADR-f06b-phien-ban-giao-an-007: khung "Lưu phiên bản" trên đầu nội dung (tech-design §3 UI) -->
  @if (mode() === 'version' && dateRange(); as r) {
    <section class="version-box" aria-labelledby="h-pv">
      <h2 id="h-pv" class="vb-title">{{ editing() ? 'Sửa Bản ' + editing()!.number : 'Phiên bản mới' }}</h2>
      <div class="vb-grid">
        <label class="lbl">Ngày hiệu lực
          <input class="ctl" type="date" [min]="r.min" [max]="r.max" [value]="effectiveDate()" (input)="effectiveDate.set($any($event.target).value)">
        </label>
        <label class="lbl">Lý do
          <textarea class="big area" rows="3" maxlength="500" [value]="reason()" (input)="reason.set($any($event.target).value)"></textarea>
        </label>
      </div>
      <div class="vb-actions">
        <button type="button" class="primary" [disabled]="busy() || pendingDefaults() > 0" (click)="saveVersion()">Lưu phiên bản</button>
        <button type="button" class="secondary" [disabled]="busy()" (click)="cancelVersionMode()">Huỷ</button>
      </div>
    </section>
  }
```
4. Thêm `[disabled]="datesLocked()"` vào `<input id="bd" …>`, `<select id="tl" …>` và `<select class="ctl" (change)="setNumber('weeks', …)">` trong nhãn "Số tuần của phase".
5. Đổi hai điều kiện `@if (!readOnly()) {` bao quanh link `a.add-session` ("+ Thêm buổi") thành `@if (!readOnly() && canSaveDirect()) {`.

- [x] **Step 6: `phase-editor.component.scss`**

Thêm vào cuối file:
```scss
.primary:disabled { opacity: .6; cursor: default; }
.msg.ok { background: var(--okBg); color: var(--okInk); }

// @ADR-f06b-phien-ban-giao-an-007: khung "Lưu phiên bản" — card nguyên văn tech-design §3 UI; ô theo .ctl / .big.area của màn Soạn
.version-box { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex;
  flex-direction: column; gap: 10px; }
.vb-title { margin: 0; font-family: inherit; font-size: 15px; font-weight: 600; } // (suy ra) — như tiêu đề panel F06a
.vb-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 12px; }
.vb-actions { display: flex; flex-wrap: wrap; gap: 8px; }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-editor.component.spec.ts"`
Expected: PASS (mọi test cũ + 11 test F06b).

- [x] **Step 7: Chạy toàn bộ FE + build, kiểm trực quan**

Run:
```bash
cd frontend && npm run test:ci && npx ng build admin
```
Expected: PASS, build không lỗi.

Kiểm tay (compose: `docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build --wait`, admin http://localhost:4200): mở phase Đang chạy → "Tạo phiên bản mới" → khung "Lưu phiên bản" ở 390px (ô xếp một cột, nút xuống dòng, trang không cuộn ngang) và ≥ 1280px (hai ô cạnh nhau); so khoảng cách / bo góc / cỡ chữ với card màn Soạn và prototype `AdPhatHanh`. Tắt compose sau khi xem.

- [x] **Step 8: Commit**

```bash
git add frontend/projects/admin/src/app/plans
git commit -m "$(cat <<'EOF'
feat(plans): F06b T6 màn Soạn — chế độ phiên bản cho phase đang chạy

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```

---
### Task 7: [UI] Khối "Phiên bản giáo án" (`phase-versions.component`, tab Tổng quan)

Screen (tech-design §3 "Thiết kế giao diện (UI)"): **Khối "Phiên bản giáo án"** (component mới `phase-versions.component`, ở tab Tổng quan của màn Soạn, mọi phase đã từng chạy). Design: `docs/duobexiuuu-coaching-design.html`, page `AdPhatHanh` — section `h-pb` "Phiên bản giáo án phase 2 đang chạy" (card `background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; gap: 10px`; h2 Barlow 700 24px; câu dẫn 13px `var(--muted)`; `ol` gap 8px; dòng đang áp dụng `background: var(--soft); border-radius: 12px; padding: 10px 12px; font-size: 14px`; dòng cũ `border: 1px solid var(--line); …; color: var(--ink2)`).

**Files:**
- Create: `frontend/projects/admin/src/app/plans/phase-versions.component.ts`, `frontend/projects/admin/src/app/plans/phase-versions.component.spec.ts`
- Modify: `frontend/projects/admin/src/app/plans/plan.models.ts` (+spec), `frontend/projects/admin/src/app/plans/plans.api.ts` (+spec)
- Modify: `frontend/projects/admin/src/app/plans/phase-editor.component.{ts,html,spec.ts}`

**Interfaces:**
- Consumes: Task 2 API `GET /api/admin/phases/{id}/versions` → `PhaseVersionItem[]` (mới → cũ); Task 6 — `PhaseVersionItem`, `PhaseVersionStatus`, `PhaseDetail.version`; có sẵn — `StatusBadgeComponent` (`dbx-status-badge`, tone `ok | warn | paused | ended`), `formatDayMonth`, `BadgeTone`.
- Produces:
  ```ts
  // plan.models.ts
  export const INITIAL_VERSION_REASON = 'Phát hành ban đầu';
  export const PHASE_VERSION_STATUS: Record<PhaseVersionStatus, { label: string; tone: BadgeTone }>;
  export function versionLineRest(v: PhaseVersionItem): string;   // phần câu sau "Bản {n}" (in đậm riêng)
  // plans.api.ts
  listVersions(id: string): Observable<PhaseVersionItem[]>;
  // phase-versions.component.ts — <app-phase-versions [phaseId] [phaseName] [phaseStatus] [version] />; nạp lại khi phaseId / version đổi
  ```

**Lệch / Giả định (UI *(suy ra)*):**
- Tiêu đề: "Phiên bản giáo án {tên phase} đang chạy" (prototype) / "… đã kết thúc" cho phase Kết thúc.
- Dòng nền `var(--soft)` cho bản "Đang áp dụng" và "Chờ hiệu lực" (prototype tô bản mới nhất); bản khác viền `var(--line)` chữ `var(--ink2)`. Chip trạng thái đặt cuối dòng (tech-design §3 UI).
- Danh sách rỗng (phase chạy từ trước F06b): "Phase chưa có phiên bản nào."; lỗi tải: "Không tải được các phiên bản." + nút "Tải lại" (kiểu `.reload` màn Soạn).

- [ ] **Step 1: Test model, API, component (đỏ)**

`frontend/projects/admin/src/app/plans/plan.models.spec.ts` — thêm `PHASE_VERSION_STATUS, PhaseVersionItem, versionLineRest` vào import và thêm vào cuối file:
```ts
describe('F06b danh sách phiên bản', () => {
  const item = (overrides: Partial<PhaseVersionItem> = {}): PhaseVersionItem => ({
    id: 'v2', number: 2, effectiveDate: '2026-11-24', reason: 'vai trái mỏi', changes: ['Machine shoulder press: 3 → 4 set', 'Đổi tên phase'],
    status: 'pending', createdBy: 'Coach Duobexiuuu', createdAt: '2026-11-23T10:40:00+07:00', ...overrides,
  });

  // @ADR-f06b-phien-ban-giao-an-007: câu dòng theo prototype AdPhatHanh; Bản 1 "Phát hành ban đầu, dd/MM."
  it('words a version line like the prototype', () => {
    expect(versionLineRest(item()))
      .toBe(', hiệu lực 24/11. Machine shoulder press: 3 → 4 set; Đổi tên phase. Lý do: vai trái mỏi. Coach Duobexiuuu sửa 23/11 10:40.');
    expect(versionLineRest(item({ number: 1, effectiveDate: '2026-11-10', reason: 'Phát hành ban đầu', changes: ['Phát hành ban đầu'],
      createdBy: 'Hệ thống', createdAt: '2026-11-08T09:00:00.1234567+07:00' })))
      .toBe(', hiệu lực 10/11. Phát hành ban đầu, 08/11.');
  });

  // @ADR-f06b-phien-ban-giao-an-007: chip trạng thái (tech-design §3 UI)
  it('labels each version status', () => {
    expect(Object.entries(PHASE_VERSION_STATUS).map(([k, v]) => `${k}:${v.label}:${v.tone}`)).toEqual([
      'applied:Đang áp dụng:ok', 'pending:Chờ hiệu lực:warn', 'superseded:Đã thay:ended', 'cancelled:Đã huỷ:paused',
      'notApplied:Chưa áp dụng:paused',
    ]);
  });
});
```

`frontend/projects/admin/src/app/plans/plans.api.spec.ts` — trong test `reads, creates, edits and cancels a version` (Task 6) thêm đầu thân test:
```ts
    api.listVersions('p1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/phases/p1/versions' }).flush([]);
```

`frontend/projects/admin/src/app/plans/phase-versions.component.spec.ts`:
```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { PhaseStatus, PhaseVersionItem } from './plan.models';
import { PhaseVersionsComponent } from './phase-versions.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const URL = '/api/admin/phases/p1/versions';

const ITEMS: PhaseVersionItem[] = [
  { id: 'v3', number: 3, effectiveDate: '2026-11-30', reason: 'nhầm', changes: ['Đổi mục tiêu'], status: 'cancelled', createdBy: 'Coach Duobexiuuu',
    createdAt: '2026-11-25T08:00:00+07:00' },
  { id: 'v2', number: 2, effectiveDate: '2026-11-24', reason: 'vai trái mỏi', changes: ['Machine shoulder press: 3 → 4 set', 'Đổi tên phase'],
    status: 'applied', createdBy: 'Coach Duobexiuuu', createdAt: '2026-11-23T10:40:00+07:00' },
  { id: 'v1', number: 1, effectiveDate: '2026-11-10', reason: 'Phát hành ban đầu', changes: ['Phát hành ban đầu'], status: 'superseded',
    createdBy: 'Hệ thống', createdAt: '2026-11-08T09:00:00+07:00' },
];

describe('PhaseVersionsComponent', () => {
  async function setup(status: PhaseStatus = 'Running') {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhaseVersionsComponent);
    fixture.componentRef.setInput('phaseId', 'p1');
    fixture.componentRef.setInput('phaseName', 'Phase 2');
    fixture.componentRef.setInput('phaseStatus', status);
    fixture.componentRef.setInput('version', 'AAAAAAAAB9E=');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    return { fixture, http, el, render };
  }

  // @ADR-f06b-phien-ban-giao-an-007: prototype AdPhatHanh — tiêu đề, câu dẫn, mỗi dòng "Bản n, hiệu lực …" + chip; mới → cũ; bản đang áp dụng nền soft
  it('lists the versions newest first with the prototype sentences and status chips', async () => {
    const s = await setup();
    s.http.expectOne({ method: 'GET', url: URL }).flush(ITEMS);
    await s.render();

    expect(s.el.querySelector('h2')?.textContent?.trim()).toBe('Phiên bản giáo án Phase 2 đang chạy');
    expect(s.el.querySelector('.lead')?.textContent?.trim())
      .toBe('Chỉnh phần chưa diễn ra bằng phiên bản mới có ngày hiệu lực. Các buổi đã ghi giữ chỉ tiêu cũ.');
    const rows = [...s.el.querySelectorAll('li')];
    expect(rows.map((r) => r.querySelector('.text')?.textContent?.trim())).toEqual([
      'Bản 3, hiệu lực 30/11. Đổi mục tiêu. Lý do: nhầm. Coach Duobexiuuu sửa 25/11 08:00.',
      'Bản 2, hiệu lực 24/11. Machine shoulder press: 3 → 4 set; Đổi tên phase. Lý do: vai trái mỏi. Coach Duobexiuuu sửa 23/11 10:40.',
      'Bản 1, hiệu lực 10/11. Phát hành ban đầu, 08/11.',
    ]);
    expect(rows.map((r) => r.querySelector('strong')?.textContent)).toEqual(['Bản 3', 'Bản 2', 'Bản 1']);
    expect(rows.map((r) => r.querySelector('dbx-status-badge')?.textContent?.trim())).toEqual(['Đã huỷ', 'Đang áp dụng', 'Đã thay']);
    expect(rows.map((r) => r.classList.contains('now'))).toEqual([false, true, false]);
  });

  // @ADR-f06b-phien-ban-giao-an-007: lưu / huỷ phiên bản đổi version của phase → nạp lại danh sách
  it('reloads when the phase version changes', async () => {
    const s = await setup();
    s.http.expectOne(URL).flush(ITEMS.slice(1));
    await s.render();

    s.fixture.componentRef.setInput('version', 'AAAAAAAAB9I=');
    s.fixture.detectChanges();
    s.http.expectOne(URL).flush(ITEMS);
    await s.render();

    expect(s.el.querySelectorAll('li')).toHaveLength(3);
  });

  // (suy ra): phase Kết thúc — tiêu đề "đã kết thúc"; danh sách rỗng; lỗi tải có "Tải lại"
  it('titles an ended phase, says when there is no version and retries after an error', async () => {
    const s = await setup('Ended');
    s.http.expectOne(URL).flush({ title: 'Lỗi' }, { status: 500, statusText: 'Server Error' });
    await s.render();

    expect(s.el.querySelector('h2')?.textContent?.trim()).toBe('Phiên bản giáo án Phase 2 đã kết thúc');
    expect(s.el.querySelector('[role="alert"]')?.textContent).toContain('Không tải được các phiên bản.');

    (s.el.querySelector('button.reload') as HTMLButtonElement).click();
    s.http.expectOne(URL).flush([]);
    await s.render();
    expect(s.el.querySelector('.empty')?.textContent?.trim()).toBe('Phase chưa có phiên bản nào.');
  });
});
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-versions.component.spec.ts" --include="**/plans/plan.models.spec.ts" --include="**/plans/plans.api.spec.ts"`
Expected: FAIL biên dịch — `phase-versions.component`, `versionLineRest`, `PHASE_VERSION_STATUS`, `listVersions` chưa có.

- [ ] **Step 2: Model + API**

`frontend/projects/admin/src/app/plans/plan.models.ts` — thêm vào cuối file:
```ts
/** @BR-f06b-phien-ban-giao-an-021: lý do và tóm tắt của Bản 1. */
export const INITIAL_VERSION_REASON = 'Phát hành ban đầu';

/** @ADR-f06b-phien-ban-giao-an-007: chip trạng thái phiên bản (tech-design §3 UI). */
export const PHASE_VERSION_STATUS: Record<PhaseVersionStatus, { label: string; tone: BadgeTone }> = {
  applied: { label: 'Đang áp dụng', tone: 'ok' },
  pending: { label: 'Chờ hiệu lực', tone: 'warn' },
  superseded: { label: 'Đã thay', tone: 'ended' },
  cancelled: { label: 'Đã huỷ', tone: 'paused' },
  notApplied: { label: 'Chưa áp dụng', tone: 'paused' },
};

/**
 * @ADR-f06b-phien-ban-giao-an-007: câu một dòng phiên bản theo prototype AdPhatHanh — phần sau "Bản {n}" (in đậm riêng):
 * ", hiệu lực {dd/MM}. {thay đổi nối '; '}. Lý do: {lý do}. {người tạo} sửa {dd/MM HH:mm}."; Bản 1: ", hiệu lực {dd/MM}. Phát hành ban đầu, {dd/MM}."
 * `createdAt` là giờ Việt Nam (+07:00) từ server — cắt chuỗi, không đổi múi giờ máy.
 */
export function versionLineRest(v: PhaseVersionItem): string {
  const day = formatDayMonth(v.createdAt.slice(0, 10));
  const from = `, hiệu lực ${formatDayMonth(v.effectiveDate)}.`;
  if (v.reason === INITIAL_VERSION_REASON && v.changes.length === 1 && v.changes[0] === INITIAL_VERSION_REASON) {
    return `${from} Phát hành ban đầu, ${day}.`;
  }
  return `${from} ${v.changes.join('; ')}. Lý do: ${v.reason}. ${v.createdBy} sửa ${day} ${v.createdAt.slice(11, 16)}.`;
}
```

`frontend/projects/admin/src/app/plans/plans.api.ts` — thêm `PhaseVersionItem` vào import và method trước `getVersion`:
```ts
  /** @BR-f06b-phien-ban-giao-an-021 @ADR-f06b-phien-ban-giao-an-007: các phiên bản của phase, mới → cũ. */
  listVersions(id: string): Observable<PhaseVersionItem[]> {
    return this.http.get<PhaseVersionItem[]>(this.url(`/phases/${id}/versions`));
  }
```

- [ ] **Step 3: `phase-versions.component.ts`**

`frontend/projects/admin/src/app/plans/phase-versions.component.ts`:
```ts
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { StatusBadgeComponent } from '@coaching/shared';
import { firstValueFrom } from 'rxjs';
import { PHASE_VERSION_STATUS, PhaseStatus, PhaseVersionItem, versionLineRest } from './plan.models';
import { PlansApi } from './plans.api';

/**
 * @ADR-f06b-phien-ban-giao-an-007: khối "Phiên bản giáo án" ở tab Tổng quan của màn Soạn (phase đã từng chạy) — nguyên văn section h-pb của prototype
 * AdPhatHanh: card, tiêu đề, câu dẫn, danh sách mới → cũ, mỗi dòng một câu + chip trạng thái. Nạp lại khi phaseId / version của phase đổi (lưu, huỷ).
 */
@Component({
  selector: 'app-phase-versions',
  imports: [StatusBadgeComponent],
  template: `
    <section class="card" aria-labelledby="h-pb">
      <h2 id="h-pb">{{ title() }}</h2>
      <p class="lead">Chỉnh phần chưa diễn ra bằng phiên bản mới có ngày hiệu lực. Các buổi đã ghi giữ chỉ tiêu cũ.</p>
      @if (failed()) {
        <p class="msg" role="alert">Không tải được các phiên bản. <button type="button" class="reload" (click)="load()">Tải lại</button></p>
      }
      @if (items(); as list) {
        @if (list.length === 0) {
          <p class="empty">Phase chưa có phiên bản nào.</p>
        } @else {
          <ol>
            @for (v of list; track v.id) {
              <li [class.now]="v.status === 'applied' || v.status === 'pending'">
                <span class="text"><strong>Bản {{ v.number }}</strong>{{ rest(v) }}</span>
                <dbx-status-badge [tone]="statuses[v.status].tone">{{ statuses[v.status].label }}</dbx-status-badge>
              </li>
            }
          </ol>
        }
      }
    </section>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    /* Nguyên văn AdPhatHanh section h-pb */
    .card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex;
      flex-direction: column; gap: 10px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
    .lead { margin: 0; font-size: 13px; color: var(--muted); }
    ol { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 8px; }
    li { border: 1px solid var(--line); border-radius: 12px; padding: 10px 12px; font-size: 14px; color: var(--ink2); display: flex;
      flex-wrap: wrap; gap: 8px; align-items: flex-start; justify-content: space-between; }
    li.now { border: 0; background: var(--soft); color: var(--ink); }
    .text { flex: 1 1 240px; min-width: 0; }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
    /* Câu báo + "Tải lại" — kiểu màn Soạn */
    .msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
    .reload { margin-left: 8px; height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
      color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseVersionsComponent {
  readonly phaseId = input.required<string>();
  readonly phaseName = input.required<string>();
  readonly phaseStatus = input.required<PhaseStatus>();
  /** rowversion của phase — tạo / sửa / huỷ phiên bản đổi version → nạp lại. */
  readonly version = input.required<string>();

  private readonly api = inject(PlansApi);

  protected readonly items = signal<PhaseVersionItem[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly statuses = PHASE_VERSION_STATUS;
  protected readonly rest = versionLineRest;
  // prototype: "Phiên bản giáo án phase 2 đang chạy"; phase Kết thúc (suy ra): "… đã kết thúc"
  protected readonly title = computed(() =>
    `Phiên bản giáo án ${this.phaseName()} ${this.phaseStatus() === 'Ended' ? 'đã kết thúc' : 'đang chạy'}`);

  constructor() {
    effect(() => {
      this.phaseId();
      this.version();
      untracked(() => void this.load());
    });
  }

  protected async load(): Promise<void> {
    try {
      this.items.set(await firstValueFrom(this.api.listVersions(this.phaseId())));
      this.failed.set(false);
    } catch {
      this.items.set(null);
      this.failed.set(true);
    }
  }
}
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-versions.component.spec.ts" --include="**/plans/plan.models.spec.ts" --include="**/plans/plans.api.spec.ts"`
Expected: PASS.

- [ ] **Step 4: Gắn khối vào tab Tổng quan của màn Soạn (test trước)**

Trong `frontend/projects/admin/src/app/plans/phase-editor.component.spec.ts`, thêm vào khối `describe('phiên bản giáo án (F06b)')` (Task 6):
```ts
    // @ADR-f06b-phien-ban-giao-an-007: tab Tổng quan của phase đã từng chạy có khối "Phiên bản giáo án"; phase Nháp không có
    it('shows the version list on the overview tab of a phase that has run', async () => {
      const s = await setup(running());
      s.tab('Phần giáo án', 'Tổng quan phase').click();
      s.fixture.detectChanges();

      s.http.expectOne({ method: 'GET', url: `${PHASE}/versions` }).flush([
        { id: 'v1', number: 1, effectiveDate: '2026-11-10', reason: 'Phát hành ban đầu', changes: ['Phát hành ban đầu'], status: 'applied',
          createdBy: 'Coach Duobexiuuu', createdAt: '2026-11-08T09:00:00+07:00' },
      ]);
      await s.render();

      expect(s.q('app-phase-versions h2').textContent?.trim()).toBe('Phiên bản giáo án PPL + Upper đang chạy');
      expect(s.q('app-phase-versions li .text').textContent?.trim()).toBe('Bản 1, hiệu lực 10/11. Phát hành ban đầu, 08/11.');
    });

    it('has no version list for a draft phase', async () => {
      const s = await setup(phase());
      s.tab('Phần giáo án', 'Tổng quan phase').click();
      s.fixture.detectChanges();

      s.http.expectNone(`${PHASE}/versions`);
      expect(s.q('app-phase-versions')).toBeNull();
    });
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-editor.component.spec.ts"`
Expected: FAIL — `app-phase-versions` chưa có trên màn.

Trong `frontend/projects/admin/src/app/plans/phase-editor.component.ts`: thêm `import { PhaseVersionsComponent } from './phase-versions.component';` và thêm `PhaseVersionsComponent` vào mảng `imports` của `@Component`.

Trong `frontend/projects/admin/src/app/plans/phase-editor.component.html`, trong khối `@if (tab() === 'tong') { … }`, ngay sau `</fieldset></section>` thêm:
```html
    <!-- @ADR-f06b-phien-ban-giao-an-007: khối "Phiên bản giáo án" cho phase đã từng chạy (prototype AdPhatHanh) -->
    @if (phase()!.status === 'Running' || phase()!.status === 'Ended') {
      <app-phase-versions [phaseId]="phase()!.id" [phaseName]="phase()!.name" [phaseStatus]="phase()!.status" [version]="phase()!.version" />
    }
```

Run: `cd frontend && npx ng test admin --watch=false --include="**/plans/phase-editor.component.spec.ts"`
Expected: PASS.

- [ ] **Step 5: Chạy toàn bộ FE + build, kiểm trực quan, kiểm truy vết**

Run:
```bash
cd frontend && npm run test:ci && npx ng build admin
cd .. && bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-05-f06b-phien-ban-giao-an
```
Expected: FE PASS, build không lỗi; `trace-coverage` sạch (mọi BR/ADR của F06b có annotation ở code + test).

Kiểm tay (compose như Task 6): phase Đang chạy có Bản 1 + Bản 2 chờ → tab "Tổng quan phase": khối "Phiên bản giáo án …" đặt dưới card tổng quan, câu từng dòng đúng prototype, chip đúng màu; ở 390px chip xuống dòng dưới câu, không cuộn ngang; ở ≥ 1280px so card / cỡ chữ / khoảng cách với section `h-pb` của `AdPhatHanh` trong prototype. Tạo / huỷ bản chờ → danh sách tự cập nhật. Tắt compose sau khi xem.

- [ ] **Step 6: Commit**

```bash
git add frontend/projects/admin/src/app/plans
git commit -m "$(cat <<'EOF'
feat(plans): F06b T7 khối "Phiên bản giáo án" trên tab Tổng quan

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_012osAYV4cu5BPWJGSLMxJLQ
EOF
)"
```
