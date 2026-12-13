---
state: Archived
type: change
date: 2026-12-14
feature: theo-doi/tien-do/tien-do-phase.feature
br: BR-f08-dashboard-tien-do-028
source: to-spec
---

# Rule change — Hoạt động gần đây ghi mỗi bản nộp review và mỗi hành động của coach

> **Feature:** features/theo-doi/tien-do/tien-do-phase.feature · **Rule:** @BR-f08-dashboard-tien-do-028 · **Type:** Thay đổi

## What changed
- **Was (code F08):** mỗi review sinh tối đa một hoạt động "nộp review" (lần nộp gần nhất) và một hoạt động của coach (lần xử lý gần nhất).
- **Now (spec):** mỗi bản nộp, mỗi lần coach phản hồi và mỗi lần coach yêu cầu bổ sung là một hoạt động; lưu nháp không là hoạt động. Evidence: `docs/agentic-workflow/specs/2026-12-14-f09-review-tuan.md` (BR-f09-review-tuan-059). Câu rule F08 giữ nguyên.

## Attribution
- **Why:** F09 thêm nhiều bản nộp cho một review (PRD rule 57); PO uỷ quyền chốt theo đề xuất 14/12/2026 (spec F09 OQ-17).

## Living doc reference
- `features/theo-doi/review/xu-ly-review-tuan.feature` — Rule @BR-f09-review-tuan-059 (tag @chua-lam-f09 cho tới khi code xong)
- `features/theo-doi/tien-do/tien-do-phase.feature` — Rule @BR-f08-dashboard-tien-do-028 giữ nguyên câu chữ (truy vết spec F08)
