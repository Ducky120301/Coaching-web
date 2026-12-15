---
state: Archived
type: change
date: 2026-12-15
feature: hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature
br: (không — hành vi web khi ?tuan= ngoài khoảng của BR-f14-chinh-hanh-vi-nho-004)
source: fix-bug
---

# Rule change — Lịch tập: `/lich-tap?tuan=n` với tuần không thuộc phase báo ngắn và sửa URL

> **Feature:** features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature · **Rule:** không có BR (BR-f14-chinh-hanh-vi-nho-004 chỉ nói tuần ngoài khoảng bị từ chối — API trả 400 `plan.week_invalid`; spec/tech-design F11, F14 và prototype `HvLich` không nói web làm gì) · **Type:** Bổ sung (hành vi chưa định nghĩa)

## What changed
- **Was:** `?tuan=` ngoài khoảng xem được (vd. `?tuan=5` của phase 4 tuần) → web lặng lẽ mở tuần mặc định (tuần hiện tại), URL vẫn `?tuan=5`.
- **Now:** vẫn mở tuần mặc định như cũ (không gọi API cho tuần không có), thêm câu báo ngắn dưới chip tuần "Phase này không có tuần 5. Đang xem tuần 1." (`role="status"`, màu `--warn`) và thay URL thành `?tuan=<tuần đang xem>` (replaceUrl, không thêm lịch sử). Chọn tuần khác thì bỏ câu báo. `?tuan=` không phải số cũng được báo như vậy. Không đổi business rule nào.

## Attribution
- **Why:** QA thủ công staging (15/12/2026, BUG-12) — mở `/lich-tap?tuan=5` thấy tuần hiện tại mà không biết tuần 5 không tồn tại.

## Living doc reference
- Không đổi `.feature` (hành vi UI). Test: `frontend/projects/client/src/app/schedule/schedule-page.component.spec.ts`.
