---
state: Archived
type: change
date: 2026-12-15
feature: theo-doi/tien-do/tien-do-phase.feature
br: BR-f08-dashboard-tien-do-026
source: to-spec
---

# Rule change — Trung bình phase tính trên những tuần theo dõi chỉ số

> **Feature:** features/theo-doi/tien-do/tien-do-phase.feature · **Rule:** @BR-f08-dashboard-tien-do-026 · **Type:** Thay đổi

## What changed
- **Was:** trung bình phase tính trên mọi ngày có giá trị, bộ chỉ số và chỉ tiêu theo phiên bản ở ngày cuối được tính của phase — chỉ số bị bỏ giữa phase mất trung bình.
- **Now (spec):** chỉ số có mặt khi ít nhất một tuần theo dõi (BR-f14-chinh-hanh-vi-nho-019), trung bình trên ngày có giá trị của những tuần theo dõi (BR-f14-chinh-hanh-vi-nho-020), chỉ tiêu của tuần cuối theo dõi (BR-f14-chinh-hanh-vi-nho-021). Ảnh hưởng cả BR-f08-dashboard-tien-do-025 ("phase không theo dõi" = không tuần nào theo dõi). Evidence: `docs/agentic-workflow/specs/2026-12-15-f14-chinh-hanh-vi-nho.md`.

## Attribution
- **Why:** chạy thử F08–F13 (`.kv/sdd/minors-batch-triage.md`); PO chốt theo đề xuất 15/12/2026, PO ủy quyền.

## Living doc reference
- `features/theo-doi/tien-do/tien-do-phase.feature` — Rule @BR-f14-chinh-hanh-vi-nho-019, -020, -021; comment dưới Rule @BR-f08-dashboard-tien-do-026 (tag @ignore @chua-lam-f14 cho tới khi code xong)
