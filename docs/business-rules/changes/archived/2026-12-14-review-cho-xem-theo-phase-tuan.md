---
state: Archived
type: change
date: 2026-12-14
feature: theo-doi/dashboard/viec-can-xu-ly.feature
br: BR-f08-dashboard-tien-do-008
source: to-spec
---

# Rule change — Review chờ xem phân biệt theo phase và tuần, mở review dẫn thẳng vào review

> **Feature:** features/theo-doi/dashboard/viec-can-xu-ly.feature · **Rule:** @BR-f08-dashboard-tien-do-008 · **Type:** Thay đổi

## What changed
- **Was (living doc):** "Học viên chưa kết thúc coaching thuộc nhóm "Review chờ xem" khi có ít nhất một review tuần ở trạng thái Đã nộp; mỗi học viên được tính một lần, việc nêu số review và các tuần" — các review gộp theo số tuần; thao tác "Mở review" tạm dẫn vào hồ sơ học viên.
- **Now (spec):** Review chờ xem được phân biệt theo phase và tuần; việc mở review dẫn tới review Đã nộp có bản mới nhất nộp sớm nhất. Evidence: `docs/agentic-workflow/specs/2026-12-14-f09-review-tuan.md` (BR-f09-review-tuan-057, BR-f09-review-tuan-058). Câu rule F08 giữ nguyên.

## Attribution
- **Why:** F09 có màn xử lý review (AD06) theo phase + tuần; PO uỷ quyền chốt theo đề xuất 14/12/2026 (spec F09 OQ-17).

## Living doc reference
- `features/theo-doi/review/xu-ly-review-tuan.feature` — Rule @BR-f09-review-tuan-057, @BR-f09-review-tuan-058 (tag @chua-lam-f09 cho tới khi code xong)
- `features/theo-doi/dashboard/viec-can-xu-ly.feature` — Rule @BR-f08-dashboard-tien-do-008 giữ nguyên câu chữ (truy vết spec F08)
