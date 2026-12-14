---
state: Archived
type: change
date: 2026-12-15
feature: giao-an/phat-hanh/tong-ket-chuyen-phase.feature
br: BR-f10-chuyen-phase-025
source: to-spec
---

# Rule change — Xem trước gia hạn/tiếp tục từ chối học viên đã kết thúc coaching

> **Feature:** features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature · **Rule:** @BR-f10-chuyen-phase-025 · **Type:** Thay đổi

## What changed
- **Was:** chỉ lệnh gia hạn, tạm dừng, tiếp tục bị từ chối; xem trước vẫn trả ngày kết thúc mới.
- **Now (spec):** xem trước gia hạn và tiếp tục cũng từ chối "Học viên đã kết thúc coaching." (BR-f14-chinh-hanh-vi-nho-023). Câu rule F10 giữ nguyên. Evidence: `docs/agentic-workflow/specs/2026-12-15-f14-chinh-hanh-vi-nho.md`.

## Attribution
- **Why:** chạy thử F08–F13 (`.kv/sdd/minors-batch-triage.md`); PO chốt theo đề xuất 15/12/2026, PO ủy quyền.

## Living doc reference
- `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` — Rule @BR-f14-chinh-hanh-vi-nho-023 (tag @ignore @chua-lam-f14 cho tới khi code xong)
