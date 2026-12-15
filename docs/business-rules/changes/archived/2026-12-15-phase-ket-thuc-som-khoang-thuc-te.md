---
state: Archived
type: change
date: 2026-12-15
feature: giao-an/phat-hanh/phat-hanh-vong-doi.feature
br: (không — cách hiển thị BR-f06a-phat-hanh-vong-doi-020 trên màn Giáo án và Lịch tập; theo cùng tinh thần BR-f13-tien-do-hoc-vien-004)
source: fix-bug
---

# Rule change — Phase kết thúc sớm hiện khoảng ngày và số tuần thực tế

> **Feature:** giao-an/phat-hanh/phat-hanh-vong-doi.feature · **Rule:** không có BR mới. BR-f06a-phat-hanh-vong-doi-020 (ngày kết thúc thực tế) và BR-f13-tien-do-hoc-vien-004 ("Phase Đã kết thúc được nêu với khoảng ngày từ ngày bắt đầu tới ngày kết thúc thực tế" — trang Tiến độ đã làm đúng) không nói màn Giáo án (admin) và Lịch tập (HV02) (và màn Xử lý review AD06) hiện gì · **Type:** Bổ sung (hành vi chưa định nghĩa)

## What changed
- **Was:**
  - Admin, màn Giáo án (`/hoc-vien/:id/giao-an`): dòng phase Kết thúc ghi khoảng và số tuần **dự kiến** kèm ngày kết thúc: "05/12–01/01 · 4 tuần · kết thúc 10/12".
  - Học viên, Lịch tập (`/lich-tap`): dòng phase ghi khoảng dự kiến "Phase 1, 05/12–01/01. …"; chip tuần chứa hôm nay vẫn mang ", hiện tại" dù phase đã kết thúc.
  - Admin, màn Xử lý review tuần (AD06): dòng phụ ghi "Phase {n}: {tên}, tuần {n}/{số tuần dự kiến} …" cả với phase đã kết thúc sớm.
- **Now:**
  - Admin: dòng phase Kết thúc = "{bắt đầu}–{ngày kết thúc thực tế} · {số tuần đã chạy} tuần", vd. "05/12–10/12 · 1 tuần". Số tuần đã chạy = tuần có mốc bắt đầu muộn nhất không sau ngày kết thúc thực tế (mốc tuần đã lùi theo ngày tạm dừng; kết thúc sau ngày kết thúc dự kiến thì tính cả tuần quá hạn) — API danh sách phase thêm trường `endedWeeks` (`Phase.EndedWeeks`), không đổi schema. Phase chưa kết thúc giữ khoảng và số tuần dự kiến.
  - Học viên: dòng phase của phase Đã kết thúc ghi tới ngày kết thúc thực tế ("Phase 1, 05/12–10/12. …"); không chip tuần nào là ", hiện tại". Bộ chip tuần giữ nguyên theo BR-f14-chinh-hanh-vi-nho-004 (vẫn xem được tuần 1…N) — đổi số chip là đổi business rule, không làm ở đây.
  - Admin, màn Xử lý review tuần (AD06): review của phase Đã kết thúc ghi "tuần {n}/{số tuần đã chạy}" (cùng `Phase.EndedWeeks`, trường `weekCount` của API review admin), vd. "tuần 1/1"; phase chưa kết thúc giữ số tuần dự kiến.
  - Màn Tổng kết phase (AD07) đã ghi tới ngày kết thúc thực tế từ trước; trang Tiến độ (HV07) đã đúng BR-f13-tien-do-hoc-vien-004 — không đổi.

## Attribution
- **Why:** QA thủ công staging (15/12/2026, SA-02) — phase coach kết thúc sớm vẫn hiện "05/12–01/01 · 4 tuần".

## Living doc reference
- Không đổi `.feature` (cách hiển thị). Test: `backend/tests/Coaching.Domain.Tests/Plans/PhaseEndTests.cs` (SA02_…), `frontend/projects/admin/src/app/plans/phase-list.component.spec.ts`, `frontend/projects/client/src/app/schedule/schedule.models.spec.ts`, `frontend/projects/client/src/app/schedule/schedule-page.component.spec.ts`, `backend/tests/Coaching.Api.IntegrationTests/Reviews/StudentReviewsApiTests.cs` (Review_of_an_early_ended_phase_counts_the_weeks_actually_run — AD06).
