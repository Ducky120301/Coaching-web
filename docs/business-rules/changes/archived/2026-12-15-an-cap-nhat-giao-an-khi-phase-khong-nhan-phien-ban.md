---
state: Archived
type: change
date: 2026-12-15
feature: theo-doi/review
br: (không — hành vi UI AD06)
source: fix-bug
---

# Rule change — AD06 ẩn "Cập nhật giáo án từ tuần n+1" khi phase không nhận được phiên bản từ ngày đó

> **Feature:** AD06 Xử lý review tuần (prototype `Admin-Review`) · **Rule:** không có BR (spec F09 §Ngoài phạm vi: lựa chọn chỉ là lối tắt sang Soạn giáo án) · **Type:** Bổ sung (hành vi chưa định nghĩa)

## What changed
- **Was:** checkbox "Cập nhật giáo án từ tuần {n+1}… ngày hiệu lực {dd/MM}" luôn hiện, kể cả phase đã kết thúc hoặc ngày đầu tuần n+1 đã qua.
- **Now:** chỉ hiện khi phase nhận được phiên bản hiệu lực từ ngày đầu tuần n+1 theo đúng quy tắc phiên bản (phase Đang chạy — BR-f06b-phien-ban-giao-an-004; ngày hiệu lực không trước hôm nay, không sau ngày kết thúc dự kiến, phase quá hạn chỉ hôm nay — BR-f06b-phien-ban-giao-an-008…010). Server tính và trả `planUpdateFrom` (null = ẩn). Không đổi business rule nào.

## Attribution
- **Why:** QA thủ công staging BUG-04 (15/12/2026) — phase đã kết thúc vẫn mời cập nhật giáo án với ngày hiệu lực đã qua (06/12).

## Living doc reference
- Không đổi `.feature` (hành vi UI). Test: `PhaseCreateVersionTests.BR004_AcceptsVersionFrom_only_a_valid_date_of_a_running_phase`, `review-page.component.spec.ts`.
