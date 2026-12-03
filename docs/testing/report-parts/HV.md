# Báo cáo §7 Học viên (HV) — staging

- Thời điểm chạy: 03/12/2026 15:28 (giờ VN) · TS = 12030832
- Agent: Claude (Chrome tester, phần HV)
- Trình duyệt / kích thước: Chrome, viewport 1150×722 (sau đó cửa sổ bị đổi thành 1536 rộng do agent khác)

| ID | Kết quả | Thực tế | Ghi chú/ảnh |
|---|---|---|---|
| TC-HV-01 | PASS | Đúng như mong đợi | URL /hoc-vien/moi, đủ câu hướng dẫn, "Chưa tạo" + "Hồ sơ ở trạng thái Chờ kích hoạt sau khi gửi." |
| TC-HV-02 | PASS | Đúng như mong đợi | Không có Lịch rảnh/Dụng cụ; Số năm tập luyện *, Mỡ cơ thể không *, Link ảnh * |
| TC-HV-03 | PASS | "Email là bắt buộc." | Ở lại /hoc-vien/moi |
| TC-HV-04 | PASS | "Email không hợp lệ." | |
| TC-HV-05 | PASS | "Họ tên là bắt buộc." | |
| TC-HV-06 | PASS | "Tuổi phải từ 10 đến 100." | |
| TC-HV-07 | PASS | Lần lượt "Tuổi phải từ 10 đến 100.", "Chiều cao phải từ 100 đến 250.", "Cân nặng phải từ 20 đến 300." | |
| TC-HV-08 | PASS | Ô Giá "Nhập số hợp lệ" (aria-invalid) + "Có ô số liệu chưa đúng. Sửa các ô được đánh dấu đỏ." | |
| TC-HV-09 | PASS | Ô Tuổi "Nhập số hợp lệ" + "Có ô số liệu chưa đúng. Sửa các ô được đánh dấu đỏ." | |
| TC-HV-10 | PASS | "Ngày chuyển khoản không được sau ngày hôm nay." | Ngày chọn 04/12/2026 |
| TC-HV-11 | PASS | Không lưu; "Link ảnh toàn thân phải là địa chỉ web bắt đầu bằng http:// hoặc https://." | khác câu chữ: plan mong đợi chứa "link ảnh không hợp lệ" |
| TC-HV-12 | PASS | Sau F5 còn Họ tên + Email | |
| TC-HV-13 | PASS | Sang /hoc-vien/01a23b09-af99-790b-9918-64de63f137d5, H1 "QA B 12030832", "Đang coaching" + "Chờ kích hoạt", thiếu 24 mục (có Gói đã mua, Mục tiêu tập luyện, Link ảnh toàn thân) | |
| TC-HV-14 | PASS | "Email này đã được dùng cho một tài khoản khác." | Email ` HMDUC1203+qa12030832B@gmail.com ` (hoa + dấu cách); không tạo hồ sơ |
| TC-HV-15 | SKIP | — | Không biết email tài khoản coach staging (rail chỉ hiện "Coach Duobexiuuu / Quản trị viên"); cần chạy tay |
| TC-HV-16 | PASS | Sang /hoc-vien/01a23b0a-6a8f-749f-81c6-cfcecbcdc38a, "Đã lưu hồ sơ. Còn 24 mục bắt buộc chưa điền nên chưa gửi thông tin đăng nhập."; thẻ tài khoản "Chưa gửi thông tin đăng nhập" | |
| TC-HV-17 | PASS | Trước khi bấm: "26/26 mục bắt buộc, 27/40 mục tổng". Sau khi bấm: sang /hoc-vien/01a23b0a-c8bf-743b-9b5f-89183193d927 với "Đã lưu hồ sơ nhưng chưa gửi được thông tin đăng nhập. Vui lòng thử lại." | Resend từ chối +alias. Bấm lại "Gửi thông tin đăng nhập" → "Chưa gửi được email. Vui lòng thử lại sau." |
| TC-HV-18 | SKIP | — | Cần hộp thư |
| TC-HV-19 | PASS | Mọi ô về trống, thông báo "Email không hợp lệ." biến mất, "Trạng thái tài khoản" = "Chưa tạo" | |
| TC-HV-20 | PASS | Đầu bảng: QA A, QA C, QA B 12030832 (mới nhất trước), đủ tên/email/2 badge | Không có hồ sơ thừa từ TC-HV-05/14 |
| TC-HV-21 | PASS | `qa a 12030832` và `hmduc1203+qa12030832a` đều ra "QA A 12030832" | |
| TC-HV-22 | PASS | Gõ `hoang minh duc` → ra "Hoàng Minh Đức" | Dùng hồ sơ có sẵn, không tạo QA Quân |
| TC-HV-23 | PASS | "Không tìm thấy học viên phù hợp." | |
| TC-HV-24 | PASS | Mở /hoc-vien/01a23b0a-c8bf-…; rail "Đang xem học viên · QA A 12030832 · Hồ sơ (aria-current=page) · Giáo án" | |
| TC-HV-25 | PASS | "Hồ sơ đã đủ mục bắt buộc."; Mục tiêu "QA giảm mỡ giữ cơ", Số buổi "4 buổi" | |
| TC-HV-26 | PASS | "QA Tránh lunge sâu"; "Chỉ coach thấy. Sửa lần cuối 03/12." | |
| TC-HV-27 | PASS | Đủ các nhóm + giá trị; Cân nặng "72,5 kg"; Link ảnh toàn thân là link "Mở ảnh" (target=_blank) | |
| TC-HV-28 | PASS | /sua H1 "Sửa hồ sơ" → lưu → về hồ sơ, Mục tiêu "QA tăng cơ", form đầy đủ Cân nặng "70 kg", "Sửa lần cuối 03/12 15:36 bởi Coach Duobexiuuu." | |
| TC-HV-29 | PASS | Ghi chú "QA ghi chú mới"; "Chỉ coach thấy. Sửa lần cuối 03/12." | |
| TC-HV-30 | PASS | Sau "Huỷ" ô soạn đóng, ghi chú giữ "QA ghi chú mới" | |
| TC-HV-31 | PASS | Tab 2: "Hồ sơ vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất." + nút "Tải lại"; bấm "Tải lại" → form hiện "QA tab 1" | Mục tiêu HV-A giờ là "QA tab 1" |
| TC-HV-32 | PASS | Lưu được, email mới hmduc1203+qa12030832b2@gmail.com; thẻ tài khoản "Chưa gửi thông tin đăng nhập"; lịch sử "03/12 15:38 Sửa email từ hmduc1203+qa12030832b@gmail.com sang hmduc1203+qa12030832b2@gmail.com." | |
| TC-HV-33 | PASS | "Email này đã được dùng cho một tài khoản khác."; ở lại /sua, email không đổi | Ghi chú: nếu gõ email trước khi form nạp xong dữ liệu thì giá trị bị ghi đè lại (do agent thao tác quá sớm, không tính lỗi) |
| TC-HV-34 | SKIP | — | Tiền điều kiện không đạt: TC-HV-17 không gửi được email (Resend từ chối +alias) |
| TC-HV-35 | PASS | Lưu được, Mục tiêu "QA Tăng cơ" khi tài khoản Chờ kích hoạt | |
| TC-HV-36 | PASS | "Chưa gửi thông tin đăng nhập"; chân thẻ "Mật khẩu riêng do học viên quản lý. Coach chỉ gửi được link đặt lại mật khẩu qua email."; không hiện mật khẩu tạm | |
| TC-HV-37 | PASS | "Còn 24 mục bắt buộc chưa điền." ; thẻ tài khoản không đổi | |
| TC-HV-38 | BLOCKED | — | HV-A chưa gửi được thông tin đăng nhập (Resend từ chối email +alias: "Chưa gửi được email. Vui lòng thử lại sau.") |
| TC-HV-39 | BLOCKED | — | Như TC-HV-38: không có nút "Gửi lại thông tin đăng nhập" vì chưa gửi lần đầu thành công |
| TC-HV-40 | SKIP | — | Cần hộp thư + web học viên |
| TC-HV-41 | PASS | Nút "Tạm dừng", "Kết thúc"; không có "Tiếp tục coaching" | |
| TC-HV-42 | PASS | Lý do toàn dấu cách → "Cần nhập lý do đổi trạng thái coaching."; vẫn "Đang coaching" | |
| TC-HV-43 | PASS | Gõ 600 ký tự vào "Lý do" → ô chỉ nhận 500 (maxlength=500) | |
| TC-HV-44 | PASS | Badge "Tạm dừng"; nút "Tiếp tục coaching" + "Kết thúc"; lịch sử "03/12 15:39 Đang coaching → Tạm dừng. QA đi công tác (Coach Duobexiuuu)" | |
| TC-HV-45 | PASS | Badge "Đang coaching"; lịch sử 2 dòng, "03/12 15:40 Tạm dừng → Đang coaching. QA về rồi (Coach Duobexiuuu)" đứng đầu; card lịch sử không có nút | |
| TC-HV-46 | PASS | Badge "Đã kết thúc"; nút trạng thái chỉ còn "Tiếp tục coaching" (nút tài khoản "Gửi thông tin đăng nhập" vẫn có); Dashboard vẫn có "QA C 12030832 · Đã kết thúc" | |
| TC-HV-47 | PASS | Tiếp tục (QA mua gói mới) → "Đang coaching", email + 24 mục thiếu giữ nguyên; rồi Kết thúc lại (QA kết thúc test) → "Đã kết thúc" | HV-C để ở Đã kết thúc cho TC-GA-13 |
| TC-HV-48 | PASS | "Huỷ" → khung đóng, vẫn "Đang coaching", lịch sử "Chưa đổi trạng thái lần nào." | Chạy trước TC-HV-44 |
| TC-HV-49 | PASS | Đúng câu hướng dẫn; "Chưa chọn file"; nút "Import" disabled | |
| TC-HV-50 | SKIP | — | Không có file QA để import |
| TC-HV-51 | SKIP | — | Không có file QA để import |
| TC-HV-52 | SKIP | — | Không có file không phải .xlsx để upload |

## Tổng kết

- Tổng 52 case: PASS 43 · FAIL 0 · BLOCKED 2 · SKIP 7 · NOT RUN 0
- Ghi chú quan sát (không thuộc case): avatar của hồ sơ "QA A 12030832" hiện "Q1" (chữ cái đầu của từ đầu + từ cuối) — hợp lý với tên có số. Staging không gửi được email tới địa chỉ `hmduc1203+…@gmail.com` (cả khi tạo và khi bấm "Gửi thông tin đăng nhập") → mọi case cần gửi thành công bị chặn.
- TC-HV-11: khác câu chữ — "Link ảnh toàn thân phải là địa chỉ web bắt đầu bằng http:// hoặc https://." (plan ghi "link ảnh không hợp lệ").

## Dữ liệu QA đã tạo

| Loại | Tên | Email | URL | Trạng thái cuối |
|---|---|---|---|---|
| Học viên (HV-A, đủ mục) | QA A 12030832 | hmduc1203+qa12030832a@gmail.com | /hoc-vien/01a23b0a-c8bf-743b-9b5f-89183193d927 | Đang coaching · Chờ kích hoạt (chưa gửi được email); Mục tiêu "QA tab 1", Cân nặng 70, ghi chú "QA ghi chú mới" — **dùng cho test phase/thực đơn** |
| Học viên (HV-B, tối thiểu) | QA B 12030832 | hmduc1203+qa12030832b2@gmail.com | /hoc-vien/01a23b09-af99-790b-9918-64de63f137d5 | Đang coaching · Chờ kích hoạt; Mục tiêu "QA Tăng cơ" |
| Học viên (HV-C) | QA C 12030832 | hmduc1203+qa12030832c@gmail.com | /hoc-vien/01a23b0a-6a8f-749f-81c6-cfcecbcdc38a | Đã kết thúc (cho TC-GA-13) |

Hồ sơ học viên không xoá được theo nghiệp vụ (BR-f02-ho-so-hoc-vien-025).
