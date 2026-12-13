---
state: Archived
type: change
date: 2026-12-13
feature: giao-an/phat-hanh/phat-hanh-vong-doi.feature
br: BR-f06a-phat-hanh-vong-doi-016
source: to-spec
---

# Rule change — Phase Tạm dừng chặn phase Đã lên lịch tự chạy

> **Feature:** features/giao-an/phat-hanh/phat-hanh-vong-doi.feature · **Rule:** @BR-f06a-phat-hanh-vong-doi-016 · **Type:** Thay đổi

## What changed
- **Was (living doc):** "Phase Đã lên lịch không tự chuyển sang Đang chạy khi chương trình đang có phase Đang chạy".
- **Now (spec):** Phase Đã lên lịch không tự chuyển sang Đang chạy khi chương trình có phase Tạm dừng (rule mới, bổ sung cho F06a-016). Evidence: `docs/agentic-workflow/specs/2026-12-13-f10-chuyen-phase.md` (BR-f10-chuyen-phase-016).

## Attribution
- **Why:** F10 thêm trạng thái phase Tạm dừng và tổng kết bắt buộc kết luận (PO chốt 13/12/2026 trong discovery F10).

## Living doc reference
- `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` — rule F10 tương ứng (tag @chua-lam-f10 cho tới khi code xong)
- `features/giao-an/phat-hanh/phat-hanh-vong-doi.feature` — ghi chú F10 ngay trên Rule @BR-f06a-phat-hanh-vong-doi-019 (câu rule F06a giữ nguyên để truy vết spec F06a)
