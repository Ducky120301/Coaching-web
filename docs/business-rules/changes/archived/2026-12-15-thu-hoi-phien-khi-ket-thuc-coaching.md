---
state: Archived
type: change
date: 2026-12-15
feature: hoc-vien/tai-khoan/thong-tin-dang-nhap.feature
br: BR-f01-p1-tai-khoan-hoc-vien-028
source: security-review
---

# Rule change — Kết thúc coaching thu hồi phiên đăng nhập đang có của học viên (thu hồi + chỉ đọc)

> **Feature:** features/hoc-vien/tai-khoan/thong-tin-dang-nhap.feature · **Rule:** @BR-f01-p1-tai-khoan-hoc-vien-028 · **Type:** Thêm mới

## What changed
- **Was:** đổi trạng thái coaching (BR-f02-ho-so-hoc-vien-019) không chạm tài khoản: các phiên đang có của học viên Đã kết thúc vẫn gia hạn được vô thời hạn.
- **Now:** coaching chuyển sang Đã kết thúc → mọi refresh token còn sống của học viên bị thu hồi (lý do `CoachingEnded`, vừa cột `nvarchar(20)`, không đổi schema) trong cùng transaction với lệnh đổi trạng thái — học viên bị đăng xuất trên mọi thiết bị ở lần gia hạn kế tiếp.
- **Không đổi:** học viên Đã kết thúc vẫn đăng nhập lại, gia hạn phiên, kích hoạt và dùng Quên mật khẩu như thường để xem lại lịch sử (review, phản hồi, nhật ký, check-in, tiến độ, lý do bị từ chối) — đúng các living doc F08/F09/F11/F12. Truy cập chỉ đọc: thao tác ghi đã bị chặn theo rule sẵn có của từng tính năng (lưu nháp / nộp review @BR-f09-review-tuan-020, dời buổi @BR-f11-hom-nay-lich-dinh-duong-020, ghi / sửa nhật ký @BR-f12-nhat-ky-checkin-005, check-in @BR-f12-nhat-ky-checkin-006). Tạm dừng và sửa email không thuộc rule này.
- **Phần còn lại chấp nhận:** access token đã cấp (15 phút, F00) vẫn gọi được `/api/client/*` tới khi hết hạn — không kiểm DB ở mỗi request; các lệnh ghi vẫn bị chặn theo trạng thái coaching đọc từ DB.

## Attribution
- **Why:** rà soát bảo mật 15/12/2026. Bản đầu (chặn đăng nhập / gia hạn / Quên mật khẩu) bị PO từ chối vì mâu thuẫn living doc F08/F09/F11/F12 cho học viên Đã kết thúc xem lịch sử; PO chốt phương án "Thu hồi + chỉ đọc".

## Living doc reference
- `features/hoc-vien/tai-khoan/thong-tin-dang-nhap.feature` — Rule @BR-f01-p1-tai-khoan-hoc-vien-028 (3 scenario @api, chạy trong nhóm acceptance Hoc_Vien.Tai_Khoan)
- Spec: `docs/agentic-workflow/specs/2026-11-25-f01-p1-tai-khoan-hoc-vien.md` mục "Kết thúc coaching"
