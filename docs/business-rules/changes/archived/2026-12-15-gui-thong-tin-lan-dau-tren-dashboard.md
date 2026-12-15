---
state: Archived
type: change
date: 2026-12-15
feature: theo-doi/dashboard/viec-can-xu-ly.feature
br: (không — câu chữ nút thao tác AD02)
source: fix-bug
---

# Rule change — Dashboard: "Gửi thông tin" cho học viên chưa từng được gửi thông tin đăng nhập

> **Feature:** features/theo-doi/dashboard/viec-can-xu-ly.feature · **Rule:** không có BR (nhãn thao tác của dòng việc "Chưa kích hoạt tài khoản" — tech-design F08 UI; prototype `Admin-Dashboard` chỉ có "Gửi lại thông tin") · **Type:** Bổ sung (hành vi chưa định nghĩa)

## What changed
- **Was:** dòng việc "Chưa kích hoạt tài khoản" (nhóm Chờ kích hoạt — BR-f08-dashboard-tien-do-009) luôn có nút "Gửi lại thông tin", kể cả học viên chưa được gửi thông tin đăng nhập lần nào.
- **Now:** chưa gửi lần nào → "Gửi thông tin"; đã gửi (hoạt động gần nhất là "Gửi thông tin đăng nhập" — BR-f08-dashboard-tien-do-016; tài khoản chưa kích hoạt nên không có hoạt động nào khác) → "Gửi lại thông tin" như prototype. Cả hai vẫn mở trang hồ sơ, nơi khối Tài khoản đăng nhập có nút "Gửi thông tin đăng nhập" / "Gửi lại thông tin đăng nhập" (F01). Không đổi business rule nào.

## Attribution
- **Why:** QA thủ công staging (15/12/2026) — dashboard mời "Gửi lại thông tin" cho học viên chưa từng được gửi.

## Living doc reference
- Không đổi `.feature` (câu chữ UI). Test: `frontend/projects/admin/src/app/dashboard/dashboard.models.spec.ts`.
