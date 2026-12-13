---
state: Archived
type: add
date: 2026-12-13
feature: giao-an/phat-hanh/phat-hanh-vong-doi.feature
br: BR-f10-chuyen-phase-002
source: to-spec
---

# Rule change — Kết thúc phase bắt buộc có kết luận

> **Feature:** features/giao-an/phat-hanh/phat-hanh-vong-doi.feature · **Rule:** @BR-f10-chuyen-phase-002 · **Type:** Thêm mới vào feature đã có

## What changed
- **Was (living doc):** Kết thúc phase không cần kết luận (chỉ lý do tuỳ chọn, @BR-f06a-phat-hanh-vong-doi-023).
- **Now (spec):** Phase chỉ kết thúc được khi kèm kết luận không trống, tối đa 2000 ký tự; các scenario kết thúc của F06a (019, 020, 024, 025, 026, 027, 034) phải kèm kết luận. Evidence: `docs/agentic-workflow/specs/2026-12-13-f10-chuyen-phase.md` (BR-f10-chuyen-phase-002).

## Attribution
- **Why:** F10 thêm trạng thái phase Tạm dừng và tổng kết bắt buộc kết luận (PO chốt 13/12/2026 trong discovery F10).

## Living doc reference
- `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` — rule F10 tương ứng (tag @chua-lam-f10 cho tới khi code xong)
- `features/giao-an/phat-hanh/phat-hanh-vong-doi.feature` — ghi chú F10 ngay trên Rule @BR-f06a-phat-hanh-vong-doi-019 (câu rule F06a giữ nguyên để truy vết spec F06a)
