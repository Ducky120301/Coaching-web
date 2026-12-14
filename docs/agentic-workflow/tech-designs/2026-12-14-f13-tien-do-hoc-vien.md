---
doc-id: 2026-12-14-f13-tien-do-hoc-vien
status: ready
---

# Technical Design: F13 — Trang Tiến độ học viên (HV07), phần còn lại

## Meta

| Field | Value |
|-------|-------|
| Author | Claude (cho PO Hoangduc1203BK) |
| Date | 2026-12-14 |
| Spec | `docs/agentic-workflow/specs/2026-12-14-f13-tien-do-hoc-vien.md` |
| BDD | `features/hoc-vien/tien-do/tien-do-hoc-vien.feature` (BR 001–019, NFR 001–003); tag cả file `@ignore @chua-lam-f13` |
| Design | Prototype `docs/duobexiuuu-coaching-design.html`, page key `HvTienDo` (dòng 462–511) — bản trích `.kv/sdd/f09-prototype-HvTienDo.txt` |
| JIRA | — |

---

## 1. Tổng quan

### Vấn đề
Trang `/tien-do` (F09) mới có "Review các tuần", thẻ kết luận phase và "Phản hồi của coach". Còn thiếu dòng chương trình, dải thẻ phase, biểu đồ "Trung bình theo tuần" và "Thay đổi giáo án". Dữ liệu nguồn đều đã có: phase + khoảng tạm dừng (F10), tiến độ tuần (F08), phiên bản giáo án (F06b). Chưa có API học viên nào trả các phần này.

### Goals
- Một API học viên `GET /api/client/me/progress` trả: ngày bắt đầu chương trình, danh sách phase, xu hướng 6 tuần, mốc thay đổi giáo án.
- Trung bình tuần lấy từ chính `PhaseProgressLoader` của F08 (NFR-f13-tien-do-hoc-vien-003).
- Bổ sung ba khối UI vào trang `/tien-do` theo prototype `HvTienDo`. Phần F09 giữ nguyên.

### Non-Goals
- Đổi phần review/phản hồi/kết luận phase (F09/F10).
- Thư viện chart; đổi schema; email/thông báo.
- Mọi mục ở spec §5 Out of Scope.

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- `backend/src/Coaching.Application/Client/StudentPlanReader.cs`: `LoadAsync` lấy học viên theo token, đọc phase (`IPhaseRepository.ListByStudentAsync` — không Include con, `Pauses` AutoInclude), tự chạy phase Đã lên lịch tới hẹn (`PhaseActivation.CatchUpAsync`), lọc `StudentPhases.IsVisible`. Trả `StudentContext(Student, Phases, Current, Upcoming, Today)`.
- `backend/src/Coaching.Domain/Plans/StudentPhases.cs`: `IsVisible`, `HasContent`, `Current`, `Upcoming`, `WaitsForCurrent`.
- `backend/src/Coaching.Domain/Plans/PhaseTimeline.cs`: `WeekOf(day)`, `EndDate` (đã cộng ngày dừng), `WeekRange(n)`. `Phase.TimelineOn(today)`, `Phase.PausedSince`, `Phase.EndedOn`.
- `backend/src/Coaching.Application/Tracking/PhaseProgressLoader.cs` (internal) + `backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs`: `PhaseProgress.Weeks[]` có `Number`, `From`, `Metrics[]` (`MetricProgress(TrackedMetric, Target, Average, Days)`). Chỉ số phase không theo dõi thì không có trong `Metrics`.
- `backend/src/Coaching.Domain/Plans/PhaseVersion.cs`: `Number`, `EffectiveDate` (đã lùi khi tạm dừng — F10), `Changes`, `Status`, `CreatedAt`; Bản 1 tạo khi phase chạy. `PhaseRepository.GetAsync` Include `Versions` kèm `Content` JSON (nặng). `PhaseContentDiff.Describe` sinh dòng `"Chốt lại thực đơn gốc"` (`PhaseContentDiff.cs:40`).
- FE: `frontend/projects/client/src/app/progress/progress-page.component.{ts,html,scss}` (F09), `reviews/my-review.api.ts` là mẫu API client.
- Architecture test `backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs` quét DTO của mọi action `ClientControllerBase`.

### Kiến trúc tổng quan (high-level / system context)
N/A — gói trong một luồng đọc của API học viên (Api → Application/Client → Domain + 2 repository có sẵn). Không có consumer khác, không có integration ngoài.

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f13-tien-do-hoc-vien-001`
  - **Quyết định**: Một endpoint `GET /api/client/me/progress` trên controller mới `MyProgressController : ClientControllerBase`, handler `GetMyProgressHandler` (`Application/Client/Queries/GetMyProgress.cs`). Handler gọi `StudentPlanReader.LoadAsync` (học viên theo token, phase thấy được, catch-up kích hoạt), rồi ghép ba phần.
  - **Lý do**: Trang gọi một lần; tái dùng đúng chỗ đã thực thi rule "học viên thấy phase nào" (BR-f11-003) nên phase Nháp không bao giờ vào handler.
  - **Trade-off chấp nhận**: Một DTO lớn; đổi một khối phải chạm DTO chung.

- `ADR-f13-tien-do-hoc-vien-002`
  - **Quyết định**: Domain service `ProgramPhases.Of(IReadOnlyList<Phase> visible, DateOnly today)` (`Domain/Plans/ProgramPhases.cs`) → `ProgramPhases(DateOnly? ProgramStart, IReadOnlyList<ProgramPhase> Items)`. `ProgramPhase(int Number, Phase Phase, PhaseStage Stage, DateOnly Start, DateOnly? End, int? Week, int? OverdueDays, DateOnly? PausedSince, int? WaitsForNumber, bool IsCurrent)`. Số thứ tự = vị trí theo `StartDate`, rồi `Name`, `Id` (cùng thứ tự `ListByStudentAsync`). `End`: Ended → `EndedOn`; Running/Paused → `TimelineOn(today).EndDate`; Scheduled → null. Running: `today > EndDate` → `OverdueDays = today − EndDate`, ngược lại `Week = TimelineOn(today).WeekOf(today)`. Paused → `PausedSince`. Scheduled → `WaitsForNumber` = số của phase sống khi `StudentPhases.WaitsForCurrent` đúng. `IsCurrent` = phase Running/Paused. `ProgramStart` = min `StartDate` của phase có nội dung.
  - **Lý do**: BR-f13-tien-do-hoc-vien-001…009 là quy tắc thuần ngày/trạng thái, test được ở Domain không cần DB; dùng `PhaseTimeline` nên lùi theo tạm dừng tự đúng.
  - **Trade-off chấp nhận**: Số "Phase n" có thể đổi khi coach phát hành một phase có ngày bắt đầu chen giữa (chấp nhận — spec OQ-04).

- `ADR-f13-tien-do-hoc-vien-003`
  - **Quyết định**: Xu hướng tuần: handler duyệt phase có nội dung theo `StartDate` giảm dần, mỗi phase nạp trọn (`IPhaseRepository.GetAsync`) và tính `PhaseProgressLoader.LoadAsync(tracking, phase, today)`, dừng khi đã gom đủ 6 tuần. Domain `WeeklyTrend.Of(IReadOnlyList<(int PhaseNumber, PhaseProgress Progress)>)` (`Domain/Tracking/WeeklyTrend.cs`) lấy mọi `WeekProgress`, sắp theo `From`, giữ 6 tuần cuối; mỗi tuần → `TrendWeek(int PhaseNumber, int Week, decimal? Weight, decimal? Steps, decimal? Sleep)` lấy `Average` của `TrackedMetric.Weight/Steps/Sleep` (thiếu chỉ số → null), làm tròn `Math.Round(x, 1|0, MidpointRounding.AwayFromZero)` (cân, ngủ 1 số lẻ; bước 0). Nhận xét `TrendNote.For(metric, weeks)`: tuần sớm nhất và muộn nhất có giá trị (khác nhau), `diff = last − first` trên giá trị đã làm tròn, `apart = index(last) − index(first)`; câu "Giảm {|diff|} kg so với {apart} tuần trước." / "Tăng …" / "Không đổi so với {apart} tuần trước."; đơn vị "kg", "bước", "giờ"; số định dạng vi-VN (dấu phẩy thập phân, dấu chấm phân nghìn) — ghép ở Domain.
  - **Lý do**: NFR-f13-tien-do-hoc-vien-003 — cùng loader/calculator với tab coach nên cùng con số; BR-f13-tien-do-hoc-vien-014, -015 kiểm được bằng unit test Domain và `@api`.
  - **Trade-off chấp nhận**: Loader đọc cả nhật ký + set dù biểu đồ không dùng volume (≤ 2–3 phase cho 6 tuần, vẫn trong p95 500 ms).

- `ADR-f13-tien-do-hoc-vien-004`
  - **Quyết định**: Mốc giáo án đọc bằng projection không kéo `Content`: thêm `IPhaseRepository.ListVersionInfosAsync(IReadOnlyCollection<Guid> phaseIds)` → `PhaseVersionInfo(Guid PhaseId, int Number, DateOnly EffectiveDate, IReadOnlyList<string> Changes, PhaseVersionStatus Status, DateTimeOffset CreatedAt)` (record ở `Domain/Plans/PhaseVersionInfo.cs`). Domain `PlanMilestones.Of(ProgramPhases phases, IReadOnlyList<PhaseVersionInfo> versions)` (`Domain/Plans/PlanMilestones.cs`): mỗi phase có nội dung một mốc `Published` (ngày = `Phase.StartDate`, dòng "Phát hành phase {n}: {tên}.", `CreatedAt` = null); mỗi phiên bản `Number > 1` và `Status ∈ {Pending, Applied}` một mốc `Changed` (ngày = `EffectiveDate`, dòng = `Changes` bỏ dòng bằng `PhaseContentDiff.OriginalMenuLine`; rỗng → `["Cập nhật giáo án."]`, `CreatedAt`). Sắp `EffectiveDate` giảm dần; cùng ngày (chỉ xảy ra giữa mốc phát hành và phiên bản tạo đúng ngày bắt đầu, F06b cấm hai phiên bản chờ/áp dụng cùng ngày) thì mốc `Changed` trước `Published`, rồi `CreatedAt` giảm dần cho ổn định. `PhaseContentDiff` đổi literal dòng 40 thành `public const string OriginalMenuLine = "Chốt lại thực đơn gốc"`.
  - **Lý do**: BR-f13-tien-do-hoc-vien-016…019; tránh nạp JSON nội dung của mọi phiên bản mọi phase (NFR-f13-tien-do-hoc-vien-004); so bằng hằng số thay vì chuỗi rời rạc.
  - **Trade-off chấp nhận**: Thêm một method repository; câu "Coach sửa dd/MM" dùng ngày tạo (không phải ngày sửa gần nhất của bản chờ).

- `ADR-f13-tien-do-hoc-vien-005`
  - **Quyết định**: DTO học viên riêng `Application/Client/MyProgressDtos.cs` — không có `Reason`, `CreatedBy*`, `Number` của phiên bản, `Id` của phiên bản, `Goal`/`NextPhaseNote`. Mốc chỉ có `EffectiveDate`, `Kind`, `Lines`, `CreatedOn` (`DateOnly?` giờ VN qua `IClock.ToVietnamTime`). Không thêm gì vào danh sách miễn của `ClientDtoTests`.
  - **Lý do**: NFR-f13-tien-do-hoc-vien-002 và quyết định F11 (DTO học viên không có lý do/người sửa/số bản).
  - **Trade-off chấp nhận**: Không có khoá ổn định cho mốc ở FE (track theo index).

- `ADR-f13-tien-do-hoc-vien-006`
  - **Quyết định**: FE vẽ biểu đồ bằng HTML/CSS đúng prototype (grid 6 cột, cột `span` cao theo %), không thêm thư viện chart. Chiều cao cột = `15 + (v − min) / (max − min) × 70` % với `min`/`max` của các tuần có giá trị trong chỉ số đang chọn; `max = min` → 50 %. Định dạng số ở FE (`Intl.NumberFormat('vi-VN')`, cân/ngủ `minimumFractionDigits: 1`).
  - **Lý do**: Prototype là cột HTML; PRD F08 để chọn thư viện ở tech-design — không cần thư viện cho 6 cột.
  - **Trade-off chấp nhận**: Thang min/max làm cột chênh lệch nhỏ trông lớn (giống prototype).

- `ADR-f13-tien-do-hoc-vien-007`
  - **Quyết định**: Không đổi schema (không changeset Liquibase).
  - **Lý do**: Mọi số liệu suy ra từ bảng có sẵn (`Phases`, `PhasePauses`, `PhaseVersions`, `CheckIns`, `SessionLogs`).
  - **Trade-off chấp nhận**: Tính lại mỗi lần đọc.

### Component Design
- **Domain/Plans**
  - `ProgramPhases` (C): `static ProgramPhases Of(IReadOnlyList<Phase> visible, DateOnly today)`; enum `PhaseStage { Ended, Running, Paused, Scheduled }`; record `ProgramPhase` như ADR-002. Ném `ArgumentException` nếu danh sách có phase Draft (handler đã lọc).
  - `PhaseVersionInfo` (C): record như ADR-004.
  - `PlanMilestones` (C): `static IReadOnlyList<PlanMilestone> Of(ProgramPhases phases, IReadOnlyList<PhaseVersionInfo> versions)`; `PlanMilestone(DateOnly EffectiveDate, MilestoneKind Kind, IReadOnlyList<string> Lines, DateTimeOffset? CreatedAt)`; `enum MilestoneKind { Published, Changed }`. Bỏ phiên bản của phase không có trong `phases.Items` hoặc Scheduled.
  - `PhaseContentDiff` (M): hằng `OriginalMenuLine`.
  - `IPhaseRepository` (M): `ListVersionInfosAsync`.
- **Domain/Tracking**
  - `WeeklyTrend` (C): `static WeeklyTrend Of(IReadOnlyList<(int PhaseNumber, PhaseProgress Progress)> phases)` → `Weeks: IReadOnlyList<TrendWeek>`, `Note(TrackedMetric)` → `string?`. Hằng `MaxWeeks = 6`.
- **Infrastructure**
  - `PhaseRepository.ListVersionInfosAsync` (M): `db.Set<PhaseVersion>().AsNoTracking().Where(v => ids.Contains(v.PhaseId)).Select(v => new PhaseVersionInfo(...))` — không chọn `Content`.
- **Application/Client**
  - `MyProgressDtos.cs` (C), `Queries/GetMyProgress.cs` (C) — `GetMyProgressHandler(StudentPlanReader reader, IPhaseRepository phases, ITrackingRepository tracking, IClock clock)`. Đăng ký trong `Application/DependencyInjection.cs`.
- **Api**: `Controllers/Client/MyProgressController.cs` (C).
- **FE client**: `progress/my-progress.models.ts`, `progress/my-progress.api.ts`, `progress/progress-format.ts` (C, kèm spec); `progress/progress-page.component.{ts,html,scss,spec.ts}` (M).

### API Contracts
`GET /api/client/me/progress` — `ClientControllerBase` (StudentOnly; coach → 403; chưa đăng nhập → 401). Không tham số. 200:

```json
{
  "today": "2026-11-23",
  "programStart": "2026-10-13",
  "phases": [
    { "number": 1, "name": "Accumulation 1", "stage": "Ended", "start": "2026-10-13", "end": "2026-11-09",
      "weeks": 4, "week": null, "overdueDays": null, "pausedSince": null, "waitsForNumber": null, "isCurrent": false },
    { "number": 2, "name": "Accumulation 2", "stage": "Running", "start": "2026-11-10", "end": "2026-12-07",
      "weeks": 4, "week": 2, "overdueDays": null, "pausedSince": null, "waitsForNumber": null, "isCurrent": true },
    { "number": 3, "name": "Intensification", "stage": "Scheduled", "start": "2026-12-08", "end": null,
      "weeks": 4, "week": null, "overdueDays": null, "pausedSince": null, "waitsForNumber": null, "isCurrent": false }
  ],
  "trend": {
    "weeks": [ { "phaseNumber": 1, "week": 1, "weight": 73.8, "steps": 8900, "sleep": null } ],
    "remarks": { "weight": "Giảm 1,4 kg so với 5 tuần trước.", "steps": null, "sleep": null }
  },
  "milestones": [
    { "effectiveDate": "2026-11-24", "kind": "Changed", "lines": ["Machine shoulder press: 3 → 4 set"], "createdOn": "2026-11-23" },
    { "effectiveDate": "2026-11-10", "kind": "Published", "lines": ["Phát hành phase 2: Accumulation 2."], "createdOn": null }
  ]
}
```
- `phases` rỗng khi chỉ có Nháp hoặc chưa có phase (FE hiện "Coach đang chuẩn bị giáo án.").
- Lỗi: không có hồ sơ học viên → 404 `student.not_found` (như các API học viên khác). Không có lỗi nghiệp vụ khác.

### Data Model / Database Changes
N/A — không đổi schema (ADR-f13-tien-do-hoc-vien-007). Đọc thêm `PhaseVersions` bằng projection theo index FK `PhaseId` có sẵn.

### Data Flow
1. FE `/tien-do` gọi song song `GET /api/client/me/reviews`, `/phase-conclusions` (F09/F10) và `/progress` (F13).
2. `GetMyProgressHandler`: `reader.LoadAsync()` → `StudentContext` (phase không Nháp, `Today`).
3. `ProgramPhases.Of(context.Phases, today)`.
4. Phase có nội dung theo `StartDate` giảm dần → `phases.GetAsync` + `PhaseProgressLoader.LoadAsync` tới khi đủ 6 tuần → `WeeklyTrend.Of`.
5. `phases.ListVersionInfosAsync(ids phase có nội dung)` → `PlanMilestones.Of`.
6. Map DTO; `createdOn = DateOnly.FromDateTime(clock.ToVietnamTime(createdAt).DateTime)`.

### Thiết kế giao diện (UI)
- **Design link**: prototype `docs/duobexiuuu-coaching-design.html` page `HvTienDo` (không Figma); bản trích `.kv/sdd/f09-prototype-HvTienDo.txt` (`.kv/` không commit — thiếu thì trích lại dòng 462–511). Phần không có trong prototype ghi *(suy ra)*.
- **Màn**: `/tien-do` (`progress-page.component`) — thêm vào trang F09, thứ tự DOM như prototype:
  1. `header.head` (đã có): h1 "Tiến độ" + `p` `margin: 0; font-size: 14px; color: var(--ink2)` "Chương trình bắt đầu {dd/MM/yyyy}." — chỉ khi `programStart` (BR-f13-tien-do-hoc-vien-001).
  2. `ol aria-label="Các phase"` `margin: 0; padding: 0; list-style: none; display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 10px`. Mỗi `li` `border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column; gap: 4px`:
     - Ended: `background: var(--surface); border: 1px solid var(--line)`; span1 `font-size: 12px; color: var(--muted)` "Phase {n}, {dd/MM}–{dd/MM}"; span2 `font-weight: 600; font-size: 16px` tên; chip `align-self: flex-start; border-radius: 999px; padding: 3px 10px; font-size: 12px; font-weight: 600; background: var(--pausedBg); color: var(--ink2)` "Đã kết thúc".
     - Running (isCurrent): `background: var(--soft); border: 1.5px solid var(--primary)`; span1 màu `var(--navInk)`; chip `background: var(--primary); color: var(--onPrimary)` "Đang chạy, tuần {k}/{tổng}" hoặc "Đang chạy, quá hạn {d} ngày".
     - Paused (isCurrent): khung như Running; chip *(suy ra)* `background: var(--warnBg); color: var(--warn)` "Tạm dừng từ {dd/MM}".
     - Scheduled: `border: 1px dashed var(--dashed); color: var(--ink2)`; span1 `font-size: 12px` "Phase {n}, từ {dd/MM}" hoặc *(suy ra)* "Phase {n}, khi phase {m} kết thúc"; span2 tên phase (thay "Coach đang chuẩn bị" — spec OQ-02); không chip.
     - `phases` rỗng *(suy ra)*: thay `ol` bằng `p.empty` "Coach đang chuẩn bị giáo án." (BR-f13-tien-do-hoc-vien-009).
  3. Lưới `.cols` (đã có). Cột trái: **trước** "Review các tuần" thêm `section aria-labelledby="h-chart"` `background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column; gap: 14px`:
     - hàng đầu `display: flex; flex-wrap: wrap; justify-content: space-between; gap: 10px; align-items: center`: h2 "Trung bình theo tuần" (Barlow 700 24px); `div role="tablist" aria-label="Chỉ số"` `display: flex; gap: 6px` gồm 3 `button role="tab"` "Cân nặng" / "Bước" / "Giấc ngủ" (mặc định Cân nặng), kiểu chip: `height: 44px; padding: 0 16px; border-radius: 999px; font: inherit; font-size: 14px` — chọn `background: var(--primary); color: var(--onPrimary); border: 0; font-weight: 600`, không chọn `background: var(--surface); color: var(--ink); border: 1px solid var(--field)`; `aria-selected`.
     - `div role="img"` `aria-label` "{Chỉ số} trung bình {n} tuần: {giá trị, …}" — `display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 10px; align-items: end; height: 200px; border-bottom: 1px solid var(--line)`; mỗi tuần `div` `display: flex; flex-direction: column; align-items: center; gap: 6px; height: 100%; justify-content: flex-end`: `span` `font-size: 12px; font-weight: 600` giá trị (định dạng vi-VN; *(suy ra)* "–" khi null, không có cột); cột `span` `display: block; width: 100%; max-width: 44px; border-radius: 10px 10px 4px 4px; height: {ADR-006}%` nền `var(--primary)` cho tuần cuối, `var(--soft)` cho tuần khác.
     - nhãn `div` `display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 10px; margin-top: -6px`, mỗi `span` `font-size: 11px; color: var(--muted); text-align: center` "P{n} T{k}".
     - `p` `margin: 0; font-size: 13px; color: var(--ink2)` = `remarks[metric]` (không render khi null; tên `remarks` vì ClientDtoTests chặn property chứa "Note").
     - Không có tuần *(suy ra)*: giữ h2, thay tablist+biểu đồ bằng `p.empty` "Chưa có tuần tập nào để vẽ biểu đồ."
     - Học viên < 6 tuần: các tuần đứng từ trái, cột còn lại trống *(suy ra)*.
  4. Cột phải: **sau** "Phản hồi của coach" thêm `section aria-labelledby="h-ch"` `display: flex; flex-direction: column; gap: 8px`: h2 "Thay đổi giáo án"; `ol` `margin: 0; padding: 0 0 0 16px; border-left: 2px solid var(--soft); list-style: none; display: flex; flex-direction: column; gap: 14px`; mỗi `li` `display: flex; flex-direction: column; gap: 2px`: `span` `font-size: 13px; color: var(--primary); font-weight: 600` "Hiệu lực từ {dd/MM}"; mỗi dòng `lines` một `span` `font-size: 14px` *(suy ra — prototype một câu)*; mốc `Changed` thêm `span` `font-size: 12px; color: var(--muted)` "Coach sửa {dd/MM}." (không có "Lý do: …" — spec OQ-01; mốc phát hành không có dòng "Coach phát hành" — spec OQ-09). Rỗng *(suy ra)*: `p.empty` "Chưa có thay đổi giáo án."
- **Lỗi** *(suy ra)*: `/progress` lỗi → `p.err` `role="alert"` "Không tải được tiến độ. Thử lại sau." ở đầu trang; phần F09 vẫn hiện.
- **Responsive**: breakpoint 880px như `.cols`/h1 sẵn có; lưới phase `auto-fit minmax(220px)` tự xuống dòng ở 390px; tablist `flex-wrap` theo hàng đầu. So ảnh 390px và 1280px.

---

## 4. Các phương án đã cân nhắc
- **Tính trung bình tuần bằng một truy vấn SQL tổng hợp check-in theo tuần**: nhanh hơn nhưng phải tái hiện mốc tuần lùi theo tạm dừng, chỉ số theo phiên bản, ngày kết thúc phase trong SQL — vi phạm NFR-f13-tien-do-hoc-vien-003 (hai cách tính). Bỏ.
- **Ba endpoint riêng (phases, trend, milestones)**: tách quan tâm nhưng ba lần `LoadAsync` + catch-up trên một trang. Bỏ.
- **Đọc ngày phát hành từ AuditLogs cho mốc phát hành**: cần projection audit riêng phía học viên; spec OQ-09 bỏ dòng này. Bỏ.

---

## 5. Implementation Map

| # | File | Thay đổi | BR / ADR |
|---|------|----------|----------|
| 1 | `backend/src/Coaching.Domain/Plans/ProgramPhases.cs` (+ test `Coaching.Domain.Tests/Plans/ProgramPhasesTests.cs`) | C | BR 001–009 · ADR 002 |
| 2 | `backend/src/Coaching.Domain/Tracking/WeeklyTrend.cs` (+ test `Coaching.Domain.Tests/Tracking/WeeklyTrendTests.cs`) | C | BR 010–015 · ADR 003 |
| 3 | `backend/src/Coaching.Domain/Plans/{PhaseVersionInfo,PlanMilestones}.cs`, `PhaseContentDiff.cs` (+ test `PlanMilestonesTests.cs`) | C/M | BR 016–019 · ADR 004 |
| 4 | `IPhaseRepository.cs`, `Infrastructure/Persistence/Repositories/PhaseRepository.cs` (+ integration test) | M | ADR 004, 007 |
| 5 | `Application/Client/{MyProgressDtos.cs, Queries/GetMyProgress.cs}`, `DependencyInjection.cs`, `Api/Controllers/Client/MyProgressController.cs` (+ Application/API tests, acceptance steps) | C/M | ADR 001, 005 · NFR 001–004 |
| 6 | FE `progress/*` | C/M | ADR 006 · UI |

Thứ tự build: 1 → 2 → 3 → 4 → 5 → 6.

---

## 6. Test Strategy

### Acceptance / E2E
Đã khoá ở `features/hoc-vien/tien-do/tien-do-hoc-vien.feature` (`@api` qua Reqnroll `Coaching.Acceptance`, `@web` qua CucumberJS + Playwright). Không viết lại ở đây.

### Unit / Integration
- Domain: mỗi BR một nhóm test tên `BR0xx_…` (`ProgramPhasesTests`, `WeeklyTrendTests`, `PlanMilestonesTests`) — biên nửa đêm, tạm dừng, quá hạn, kết thúc giữa tuần, làm tròn `MidpointRounding.AwayFromZero`.
- Application: `GetMyProgressHandlerTests` — dừng nạp khi đủ 6 tuần; phiên bản phase Scheduled không ra; ngày `createdOn` theo giờ VN.
- Integration (`Coaching.Api.IntegrationTests/Client/MyProgressApiTests.cs`): học viên A không thấy phase của B; coach → 403; chưa đăng nhập → 401; JSON không chứa lý do phiên bản, `nextPhaseNote`, tên phase Nháp (NFR-f13-tien-do-hoc-vien-002); `ListVersionInfosAsync` không đọc `Content`; trung bình tuần bằng `GET /api/admin/students/{id}/phases/{phaseId}/progress` (NFR-f13-tien-do-hoc-vien-003). `ClientDtoTests` tự quét DTO mới.
- FE (Vitest): `progress-format.spec.ts` (định dạng số, chiều cao cột, nhãn chip), `my-progress.api.spec.ts`, `progress-page.component.spec.ts` (render các khối, rỗng, lỗi).

### Automated verification
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~ProgramPhases|FullyQualifiedName~WeeklyTrend|FullyQualifiedName~PlanMilestones"`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj --filter "FullyQualifiedName~GetMyProgress"`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyProgress|FullyQualifiedName~ClientDtoTests"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
- `cd frontend && npx ng test client --watch=false && npx ng build client`
- `cd frontend && npm run e2e -- --tags "@BR-f13-tien-do-hoc-vien-005 or …"` trên compose.
- `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-14-f13-tien-do-hoc-vien`

### Manual verification
- So ảnh `/tien-do` với prototype ở 390px và 1280px (dữ liệu: Accumulation 1 + Accumulation 2 tuần 2 + Intensification). Khác biệt được chấp nhận: không có dòng "Lý do", thẻ phase 3 hiện tên thay "Coach đang chuẩn bị", câu nhận xét theo BR-f13-tien-do-hoc-vien-014, câu tóm tắt thay đổi theo `Changes` thật.

---

## 7. Risks & Mitigations

| Rủi ro | Mức | Giảm thiểu |
|---|---|---|
| Nạp trọn nhiều phase ngắn (1 tuần) để đủ 6 tuần làm chậm API | Thấp | Dừng ngay khi đủ 6 tuần; test hiệu năng với 10 phase (NFR-f13-tien-do-hoc-vien-004) |
| `Changes` tương lai thêm dòng lộ dữ liệu nội bộ | Trung bình | Hằng `OriginalMenuLine` + test JSON không chứa lý do; mọi dòng mới của `PhaseContentDiff` phải soát phía học viên |
| Lệch số với tab coach nếu ai đó "tối ưu" riêng cho học viên | Trung bình | Integration test so hai API (NFR-f13-tien-do-hoc-vien-003) |
| Số "Phase n" đổi khi coach phát hành phase chen ngày | Thấp | Chấp nhận (spec OQ-04) |

---

## 8. Cross-Cutting Concerns

### Security
Học viên từ token qua `StudentPlanReader`; phase lọc theo học viên + coach; Nháp loại trước khi vào Domain; DTO riêng (ADR-f13-tien-do-hoc-vien-005).

### Performance
Truy vấn: hồ sơ (1) + danh sách phase (1) + mỗi phase cần cho 6 tuần (6 split + logs + moves + check-in ≈ 9) + phiên bản (1). Thường 2 phase → ~21 truy vấn nhẹ, mục tiêu p95 < 500 ms.

### Monitoring & Observability
N/A — endpoint đọc, dùng log request sẵn có.

### Backward Compatibility
Thêm endpoint mới; `PhaseContentDiff` chỉ đổi literal thành hằng cùng giá trị. API F09 giữ nguyên.

### Migration & Rollout
N/A — không schema, không cờ; deploy cùng FE.

---

## 9. Open Questions

| # | Question | Owner | Resolution |
|---|---|---|---|
| OQ-01 | Thẻ phase Tạm dừng dùng màu gì (prototype không có)? | PO | Chip `--warnBg`/`--warn`, khung như phase đang chạy *(suy ra)* — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-02 | Nhiều dòng tóm tắt một mốc hiển thị thế nào? | PO | Mỗi dòng một `span` 14px *(suy ra)* — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-03 | Ít hơn 6 tuần: dàn đều hay giữ lưới 6 cột? | PO | Giữ lưới 6 cột, tuần đứng từ trái *(suy ra)* — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
