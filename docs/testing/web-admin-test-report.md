# Báo cáo test Web Admin trên staging — 2026-12-03

Plan: `docs/testing/web-admin-test-plan.md` · chạy bằng Claude in Chrome trên https://coaching-admin-xu4q.onrender.com (sau deploy F05b `bbfda1f`). Dữ liệu QA: tiền tố "QA … 12030832".

| Nhóm | PASS | FAIL | BLOCKED | SKIP |
|---|---|---|---|---|
| HV | 43 | 0 | 2 | 7 |
| BT | 28 | 0 | 0 | 1 |
| TP | 21 | 0 | 0 | 0 |
| GA-SP-LB | 49 | 1 | 1 | 1 |
| DD-CI-UL-RS | 50 | 3 | 3 | 0 |

## FAIL
| TC-DD-11 | FAIL | Món không tính macro `QA Muối 12030832` (1 thìa) hiện **ô trống** ở các cột Carb/Fat/Pro/Calo (td rỗng `data-testid="item-carb"`… ), không phải "—"; tổng bữa/ngày không đổi (đúng). Dòng "Thêm món:" không có nút "+ Khác" (chỉ + Đạm / + Tinh bột / + Chất béo / + Trái cây / + Rau) — phải thêm "+ Đạm" rồi đổi món sang QA Muối | Lỗi nhỏ hiển thị (BR-015); cần bỏ ẩn `QA Muối` để chạy (đã "Bỏ ẩn") |
| TC-DD-20 | FAIL | Sau khi sửa ở thư viện `QA Ức gà 12030832` → tên `QA Ức gà sửa 12030832`, kcal 130, mở lại PH-1 tab Dinh dưỡng: dropdown món hiện **"QA Ức gà sửa 12030832"** (tên mới) thay vì tên bản chụp `QA Ức gà 12030832`. Số liệu vẫn đúng bản chụp (150 g → 180,0 kcal theo 120 cũ) | Cùng kiểu lỗi TC-LB-17 (select hiển thị tên sống từ thư viện theo foodId). Ảnh: C:\Users\Admin\AppData\Local\Temp\claude-chrome-screenshots-jNQaea\screenshot-1796289325503-0.jpg (FAIL-TC-DD-20) |
| TC-RS-01 | FAIL | Rail nền tối rgb(36,18,29), logo "duobexiuuu" Yellowtail 34px màu rgb(255,92,157), có "Khu vực coach", mục đang chọn nền rgba(255,92,157,.16) + inset 3px #FF5C9D, H1 "Học viên" Barlow Condensed 800 48px — đúng. **Nhưng** nội dung chính không giới hạn ~1160px: ở cửa sổ 1536px, khối `.head`/bảng rộng 1223px (APP-STUDENT-LIST/MAIN max-width: none) | Prototype và CLAUDE.md quy định main `max-width:1160px`; code admin không có giá trị 1160 nào (chỉ client shell có). Lỗi nhỏ, chỉ lộ ở màn ≥ ~1450px |
| TC-LB-17 | FAIL | Đổi tên BT-1 thành "QA Bench sửa 12030832" trong thư viện → mở lại PH-1, Buổi 1: ô Bài tập dòng A hiện **"QA Bench sửa 12030832"** (tên mới của thư viện) thay vì tên chụp "QA Bench 12030832" | BR-f05a-phase-buoi-tap-032 / BR-f03-…-021. Nguyên nhân (đọc code `frontend/projects/admin/src/app/plans/phase-editor.component.html` dòng 155–166): option lấy `o.name` từ thư viện khi bài còn hiện; tên chụp `e.name` chỉ dùng ở nhóm "Khác" khi bài không còn trong thư viện. Chưa xác minh bản chụp phía server. Đã đổi tên BT-1 lại "QA Bench 12030832" |

## BLOCKED (chạy tay)
| TC-CI-16 | BLOCKED | — | QA C 12030832 (Đã kết thúc) không có phase ("Chưa có phase nào.") — không mở lại coaching theo chỉ dẫn |
| TC-UL-06 | BLOCKED | — | Cần hộp beforeunload native (F5) — chạy tay |
| TC-RS-03 | BLOCKED | — | Coach đang đăng nhập, `/login` có guestGuard chuyển hướng; xem form cần đăng xuất — chạy tay |
| TC-GA-14 | BLOCKED | — | Bước "Tiếp tục coaching" cho HV-C (đang Đã kết thúc) bị bộ lọc an toàn của agent chặn; HV-C giữ nguyên "Đã kết thúc". Chạy tay |
| TC-HV-38 | BLOCKED | — | HV-A chưa gửi được thông tin đăng nhập (Resend từ chối email +alias: "Chưa gửi được email. Vui lòng thử lại sau.") |
| TC-HV-39 | BLOCKED | — | Như TC-HV-38: không có nút "Gửi lại thông tin đăng nhập" vì chưa gửi lần đầu thành công |


---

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

---

# §8 Thư viện bài tập (BT) — kết quả

TS dùng chung với lượt QA trước: `12030832`. Chạy 03/12/2026 trên staging, Chrome ≥1280px.

| ID | Kết quả | Thực tế | Ghi chú/ảnh |
|---|---|---|---|
| TC-BT-01 | PASS | Chip nhóm cơ: Tất cả, Ngực, Vai, Tay sau, Tay trước, Lưng, Vai sau, Đùi trước, Đùi sau, Mông, Bắp chân, Bụng, Đã ẩn; chip Dụng cụ: Tất cả, Machine, Cable, Dumbbell, Barbell, Smith Machine, Kettlebell, Bodyweight. Dropdown form "Thêm bài mới" đúng 11 nhóm cơ + 7 dụng cụ | |
| TC-BT-02 | PASS | "99 bài, bài nào cũng có video mẫu." (trước khi tạo QA); sau khi thêm QA Bench Barbell: "100 bài, bài nào cũng có video mẫu." | |
| TC-BT-03 | PASS | Form trống → "Nhập tên bài.", "Chọn nhóm cơ.", "Chọn dụng cụ." + "Có ô chưa đúng. Sửa các ô được đánh dấu đỏ."; ở lại /moi | |
| TC-BT-04 | PASS | Gõ 120 ký tự vào "Tên bài" → giá trị dài 100 (maxlength=100) | |
| TC-BT-05 | PASS | "Link video phải là link YouTube (youtube.com hoặc youtu.be)."; không lưu | |
| TC-BT-06 | PASS | 11 → "Sets phải từ 1 đến 10."; 2,5 → "Nhập một số nguyên, VD: 3." | |
| TC-BT-07 | PASS | 12-8, 0 → "Reps phải là một số hoặc khoảng thấp–cao trong 1–100, số thấp không lớn hơn số cao."; abc → "Nhập một số hoặc khoảng, VD: 10–12." | |
| TC-BT-08 | PASS | 6 và 3-1 → "RIR phải là một số hoặc khoảng thấp–cao trong 0–5, số thấp không lớn hơn số cao." | |
| TC-BT-09 | PASS | 10 và 601 → "Thời gian nghỉ phải từ 15 đến 600 giây." | |
| TC-BT-10 | PASS | Cả 2 textarea có maxlength=2000 | Kiểm qua thuộc tính maxlength (không gõ 2100 ký tự thật) |
| TC-BT-11 | PASS | Về /thu-vien/bai-tap?bai=01a23b11-…; panel "Ngực, Barbell / QA Bench 12030832", video nhúng YouTube + "Mở trên YouTube", Sets 3, Reps 8–10, RIR 1–2, Nghỉ 120s, Hướng dẫn kỹ thuật "QA giữ vai", Lỗi hay gặp "QA nảy ngực"; dòng bảng "Xem video" | |
| TC-BT-12 | PASS | Dòng "QA Row 12030832 · Lưng · Cable · Thiếu video"; panel "Chưa có video. Thêm link để học viên xem.", "Chưa có liều mặc định.", "Chưa có hướng dẫn kỹ thuật và lỗi hay gặp cho bài này. Bấm Sửa bài để thêm." | |
| TC-BT-13 | PASS | " qa   bench 12030832 " + Barbell → "Đã có bài cùng tên và dụng cụ."; ở lại /moi | |
| TC-BT-14 | PASS | Lưu được; bảng có 2 dòng "QA Bench 12030832" (Barbell "Xem video", Dumbbell "Thiếu video") | |
| TC-BT-15 | PASS | "ngực" → "Đã có mục cùng tên."; dropdown vẫn 11 nhóm | |
| TC-BT-16 | PASS | Để trống → "Nhập tên mục." | |
| TC-BT-17 | SKIP | — | Mặc định SKIP (danh mục tạo vĩnh viễn) |
| TC-BT-18 | PASS | Tìm "qa bench" + Enter → chỉ 2 dòng "QA Bench 12030832" (Dumbbell, Barbell); tóm tắt "102 bài, 2 bài thiếu video mẫu. Đang hiện 2 bài." | Quan sát phụ (xem cuối file): nếu bấm Enter quá sớm khi trang vừa mở, tóm tắt hiện "0 bài. Đang hiện 2 bài." và mọi chip "(0)" |
| TC-BT-19 | PASS | "zzzqa" → "Không tìm thấy bài phù hợp." (tóm tắt "… Đang hiện 0 bài.") | |
| TC-BT-20 | PASS | Ngực + Barbell → "Barbell Bench Press", "QA Bench 12030832" (Barbell); thêm tìm "qa" → chỉ "QA Bench 12030832" Barbell, không có bản Dumbbell, không có "QA Row" | |
| TC-BT-21 | PASS | "Ẩn bài" → `Đã ẩn bài "QA Row 12030832". Xem lại ở mục Đã ẩn.`; biến khỏi "Tất cả"; tìm "qa row" → "Không tìm thấy bài phù hợp." | |
| TC-BT-22 | PASS | Chip "Đã ẩn" → 1 dòng "QA Row 12030832"; panel có badge "Đã ẩn", nút "Bỏ ẩn" | |
| TC-BT-23 | PASS | Thêm lại QA Row/Lưng/Cable → "Đã có bài cùng tên và dụng cụ. Bài đó đang ẩn." + nút "Bỏ ẩn bài đó"; bấm → về /thu-vien/bai-tap?bai=<id QA Row>, bài hiện lại trong "Tất cả", panel chọn sẵn có nút "Ẩn bài" | |
| TC-BT-24 | PASS | Ẩn lại → "Đã ẩn" → chọn → "Bỏ ẩn" → `Đã bỏ ẩn bài "QA Row 12030832".`; có lại trong "Tất cả" | |
| TC-BT-25 | PASS | "Sửa bài" → /thu-vien/bai-tap/01a23b11-…/sua, H1 "Sửa bài", form điền sẵn; Sets 4 → về thư viện, panel Sets "4" | |
| TC-BT-26 | PASS | 2 tab cùng mở trang sửa; tab B lưu Reps 10-12 trước, tab A (bản cũ) lưu Reps 6-8 → "Bài vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất." + nút "Tải lại"; Tải lại → Reps 10–12 (bản đã lưu trước giữ nguyên) | Thứ tự 2 tab đảo so với plan (tab mở sau lưu trước) do thời điểm tải trang; hành vi xung đột như mong đợi. Reps BT-1 hiện là 10–12 |
| TC-BT-27 | PASS | Trang sửa → "Huỷ" → /thu-vien/bai-tap?bai=<id BT-1>, panel không đổi (Sets 4, Reps 10–12) | |
| TC-BT-28 | PASS | Hộp xác nhận: `Xoá bài "QA Bench 12030832" (Dumbbell) khỏi thư viện? Không hoàn tác được.` → OK → `Đã xoá bài "QA Bench 12030832".`, dòng biến mất; thêm lại cặp tên + Dumbbell → lưu được; xoá lại → còn mỗi bản Barbell | `window.confirm` được thay bằng hàm JS ghi lại câu hỏi và trả OK (tránh hộp thoại native theo quy tắc agent) — câu hỏi khớp nguyên văn |
| TC-BT-29 | PASS | Xoá "QA Bench 12030832" (Barbell) → hộp xác nhận `Xoá bài "QA Bench 12030832" (Barbell) khỏi thư viện? Không hoàn tác được.` → Cancel → bài vẫn còn | Như trên, confirm giả trả Cancel |

## Quan sát phụ (không gắn case)

- Nếu gõ tìm + Enter khi danh sách lần đầu chưa tải xong (~2 giây sau khi mở trang), tóm tắt hiện "0 bài. Đang hiện 2 bài." và mọi chip nhóm cơ "Tất cả (0)", "Ngực (0)"… dù bảng có kết quả. Tải lại trang, chờ xong rồi tìm thì đúng ("102 bài, … Đang hiện 2 bài."). Có vẻ request danh sách đầy đủ (dùng để đếm) bị huỷ bởi request tìm kiếm. Mức độ thấp.

## Tổng kết

- Tổng 29 case: PASS 28 · FAIL 0 · BLOCKED 0 · SKIP 1 (TC-BT-17) · NOT RUN 0

## Dữ liệu QA đã tạo

| Loại | Tên | Trạng thái cuối |
|---|---|---|
| Bài tập (BT-1) | QA Bench 12030832 — Ngực, Barbell, có video, Sets 4, Reps 10–12, RIR 1–2, Nghỉ 120s | Hiện — **để lại cho tester giáo án** (id 01a23b11-f31f-7caf-897e-d199c7d8d7fd) |
| Bài tập (BT-2) | QA Row 12030832 — Lưng, Cable, thiếu video, không liều | Hiện — để lại (id 01a23b12-8a41-74e8-b95e-928203c92bf2) |
| Bài tập | QA Bench 12030832 — Ngực, Dumbbell | Đã xoá (2 lần tạo, 2 lần xoá) |

---

# §9 Thư viện thực phẩm (TP) — kết quả

TS dùng chung với lượt QA trước: `12030832`. Chạy 03/12/2026 trên staging, Chrome ≥1280px.

| ID | Kết quả | Thực tế | Ghi chú/ảnh |
|---|---|---|---|
| TC-TP-01 | PASS | Dropdown "Nhóm *": Đạm, Tinh bột, Chất béo, Trái cây, Rau, Khác (đúng 6). "Đơn vị tính *": gram, quả, scoop, muỗng, thìa (đúng 5). Chip thư viện: Tất cả (n), Đạm, Tinh bột, Chất béo, Trái cây, Rau, Khác, Đã ẩn | |
| TC-TP-02 | PASS | Form trống → "Nhập tên thực phẩm.", "Chọn nhóm.", "Chọn đơn vị tính." + "Có ô chưa đúng. Sửa các ô được đánh dấu đỏ." | |
| TC-TP-03 | PASS | Tên toàn dấu cách + Đạm + gram → "Nhập tên thực phẩm.", không lưu; gõ 120 ký tự → giá trị dài 100 | |
| TC-TP-04 | PASS | gram → "Dinh dưỡng trên 100g"; quả → "Dinh dưỡng trên 1 quả" (scoop/muỗng/thìa → "Dinh dưỡng trên 1 scoop/muỗng/thìa") | Khi chưa chọn đơn vị, tiêu đề là "Dinh dưỡng" |
| TC-TP-05 | PASS | Chỉ kcal 120 → "Nhập đủ cả 4 số liệu hoặc để trống cả 4."; không lưu | |
| TC-TP-06 | PASS | Fat -1 → "Số liệu không được âm."; 2,555 → "Tối đa 2 chữ số thập phân."; abc → "Nhập một số, VD: 2,6." | |
| TC-TP-07 | PASS | Về /thu-vien/thuc-pham; dòng "QA Ức gà 12030832 · Đạm · 100g · 120,0 · 0,0 · 2,6 · 22,5"; kcal giữ 120 (không tự tính 113,4) | khác định dạng: số hiện 1 chữ số thập phân ("120,0", "0,0") thay vì "120", "0" — giống các dòng có sẵn trong thư viện |
| TC-TP-08 | PASS | Dòng "QA Trứng 12030832 · Đạm · 1 quả · 70,0 · 0,5 · 5,0 · 6,0" | |
| TC-TP-09 | PASS | "QA Muối 12030832 · Khác · 1 thìa · — · — · — · —" | |
| TC-TP-10 | PASS | Lưu được; "QA Lớn 12030832 · Khác · 100g · 99999,0 · 0,0 · 0,0 · 0,0" (không có giới hạn tối đa) | |
| TC-TP-11 | PASS | " qa uc ga 12030832 " + Đạm + quả → "Đã có thực phẩm cùng tên."; ở lại /moi | |
| TC-TP-12 | PASS | Tìm "qa uc ga" → chỉ "QA Ức gà 12030832"; tóm tắt "99 thực phẩm. Đang hiện 1 thực phẩm." | |
| TC-TP-13 | PASS | Chip "Khác" + tìm "qa" → "QA Lớn 12030832", "QA Muối 12030832"; không có Ức gà/Trứng | |
| TC-TP-14 | PASS | "zzzqa" → "Không tìm thấy thực phẩm phù hợp." | |
| TC-TP-15 | PASS | Dòng QA Muối → "Ẩn" → `Đã ẩn thực phẩm "QA Muối 12030832". Xem lại ở mục Đã ẩn.`; biến khỏi "Tất cả"; tìm "qa muoi" → "Không tìm thấy thực phẩm phù hợp." | |
| TC-TP-16 | PASS | Chip "Đã ẩn" → dòng "QA Muối 12030832" có badge "Đã ẩn", nút "Bỏ ẩn" | |
| TC-TP-17 | PASS | Thêm "QA Muối 12030832"/Khác/gram → "Đã có thực phẩm cùng tên. Thực phẩm đó đang ẩn." + nút "Bỏ ẩn thực phẩm đó" → bấm → về /thu-vien/thuc-pham, QA Muối hiện lại (Sửa/Ẩn/Xoá) | |
| TC-TP-18 | PASS | Ẩn lại → "Đã ẩn" → "Bỏ ẩn" → `Đã bỏ ẩn thực phẩm "QA Muối 12030832".`; QA Muối có lại trong "Tất cả" | Sau khi bỏ ẩn, màn vẫn ở chip "Đã ẩn" với trạng thái rỗng "Chưa có thực phẩm nào đang ẩn." (không tự chuyển về chip "Tất cả") — chấp nhận được |
| TC-TP-19 | PASS | 2 tab sửa QA Trứng: tab 1 kcal 72 lưu → OK; tab 2 kcal 75 lưu → "Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất." + nút "Tải lại"; Tải lại → kcal 72 | |
| TC-TP-20 | PASS | Sửa Protein 6,5 → về thư viện, dòng QA Trứng "72,0 · 0,5 · 5,0 · 6,5" | |
| TC-TP-21 | PASS | Thêm "QA Xoá 12030832" (Khác, gram, trống số) → "Xoá" → hộp xác nhận `Xoá thực phẩm "QA Xoá 12030832" khỏi thư viện? Không hoàn tác được.` → OK → `Đã xoá thực phẩm "QA Xoá 12030832".`; dòng biến mất | `window.confirm` được thay bằng hàm JS ghi lại câu hỏi và trả OK (tránh hộp thoại native) — câu hỏi khớp nguyên văn |

## Quan sát phụ (không gắn case)

- Lần mở trang đầu (ngay sau khi tải), tóm tắt hiện "95 thực phẩm." trong khi chip là "Tất cả (96)" (tổng các nhóm = 95). Không tái hiện được ở các lần sau (tóm tắt và chip khớp: 99/99). Có thể do dữ liệu đổi giữa 2 request (tester khác) hoặc race tương tự quan sát ở BT.md. Mức độ thấp.

## Tổng kết

- Tổng 21 case: PASS 21 · FAIL 0 · BLOCKED 0 · SKIP 0 · NOT RUN 0

## Dữ liệu QA đã tạo

| Loại | Tên | Trạng thái cuối |
|---|---|---|
| Thực phẩm (TP-1) | QA Ức gà 12030832 — Đạm, gram, 120 kcal / C 0 / F 2,6 / P 22,5 | Hiện — **để lại cho tester thực đơn** |
| Thực phẩm (TP-2) | QA Trứng 12030832 — Đạm, quả, 72 kcal / C 0,5 / F 5 / P 6,5 (id 01a23b17-78e5-7c45-b7d5-a365fb09cc93) | Hiện — để lại |
| Thực phẩm | QA Muối 12030832 — Khác, thìa, không macro | Hiện |
| Thực phẩm | QA Lớn 12030832 — Khác, gram, 99999 kcal | Hiện |
| Thực phẩm (TP-3) | QA Xoá 12030832 | Đã xoá |

---

# Báo cáo §10–12 (GA, SP, TB, LB) — staging

- Thời điểm chạy: 03/12/2026 (giờ VN) · TS = 12030832 (dùng lại dữ liệu QA của HV/BT)
- Agent: Claude (Chrome tester) · Chrome, cửa sổ 1536×730

| ID | Kết quả | Thực tế | Ghi chú/ảnh |
|---|---|---|---|
| TC-GA-01 | PASS | Đúng như mong đợi: URL /hoc-vien/01a23b0a-…/giao-an, H1 "Giáo án", "Giáo án của QA A 12030832.", "Chưa có phase nào. Bấm Tạo phase mới để bắt đầu.", rail "Giáo án" aria-current | |
| TC-GA-02 | PASS | "Nhập tên phase." | |
| TC-GA-03 | PASS | "Chọn ngày bắt đầu phase." | |
| TC-GA-04 | PASS | Gõ 120 ký tự → value dài 100 (maxlength=100) | |
| TC-GA-05 | PASS | Số tuần 1–52 "tuần", số buổi 1–7 "buổi" (mặc định 4 tuần, 4 buổi; ngày mặc định hôm nay 03/12/2026) | |
| TC-GA-06 | PASS | → /hoc-vien/…/giao-an/01a23b1b-86fc-7277-a3b4-db441bfc55e9, H1 "Soạn QA Phase 1 12030832", badge "Nháp" | Sau khi tạo, màn soạn mở sẵn tab "Lịch và buổi tập" |
| TC-GA-07 | PASS | "QA Phase 1 12030832 · 03/12–27/01 · 8 tuần · Nháp" | |
| TC-GA-08 | PASS | "QA Phase 2 12030832" 03/11–30/11 · 4 tuần tạo được (ngày quá khứ); danh sách 2 phase Nháp | |
| TC-GA-09 | PASS | "Huỷ" → form đóng, không tạo phase | |
| TC-GA-10 | PASS | confirm `Xoá phase nháp "QA Phase 2 12030832"? Không hoàn tác được.` → OK → "Đã xoá phase QA Phase 2 12030832."; dòng biến mất | window.confirm giả (trả OK). Câu thông báo hiện ~1 giây trước khi dòng biến khỏi danh sách |
| TC-GA-11 | PASS | confirm giả trả Cancel → phase còn nguyên | |
| TC-GA-13 | PASS | HV-C: "Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase.", không có "Tạo phase mới", "Chưa có phase nào." | |
| TC-SP-01 | PASS | Tên "QA Phase 1 12030832", Ngày bắt đầu 03/12/2026, Thời lượng "8 tuần", Mục tiêu trống | |
| TC-SP-02 | PASS | "Đã lưu nháp lúc 15:54." (đúng giờ VN); F5 → mục tiêu "QA giảm 2 kg, giữ sức mạnh" còn | Sau F5 màn soạn mở tab "Lịch và buổi tập" mặc định |
| TC-SP-03 | PASS | Gõ 250 ký tự → value dài 200 | |
| TC-SP-04 | PASS | Banner "Nhập tên phase.", không lưu | |
| TC-SP-05 | PASS | 4 tuần → card "03/12 đến 30/12, 4 tuần, 4 buổi mỗi tuần"; đổi lại 8 tuần → "Lưu nháp" → "Đã lưu nháp lúc 15:55.", card "03/12 đến 27/01, 8 tuần, 4 buổi mỗi tuần" | Quan sát: banner lỗi "Chọn ngày bắt đầu phase." (từ SP-07) vẫn hiện sau khi đã chọn lại ngày, tới lần lưu kế tiếp mới mất |
| TC-SP-06 | PASS | Tab 2: "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất." + "Tải lại" → Mục tiêu "QA tab1" | Tải lại không hỏi xác nhận |
| TC-SP-07 | PASS | "Chọn ngày bắt đầu phase.", không lưu; khôi phục 03/12/2026 | Chạy trước SP-05 |
| TC-TB-01 | PASS | "Phase chưa có buổi tập." + "+ Thêm buổi"; card "03/12 đến 27/01, 8 tuần, 4 buổi mỗi tuần" | |
| TC-TB-02 | PASS | Dưới ô Tên buổi: "Nhập tên buổi.", không thêm | |
| TC-TB-03 | PASS | Bỏ chọn ngày → "Chưa chọn ngày. Buổi mới sẽ nằm ở mục chưa xếp ngày."; chọn T2 (Nghỉ) → "Ngày đang nghỉ, có thể thêm buổi."; bấm lại T2 → bỏ chọn | Khác plan: màn mở ra đã **chọn sẵn ngày nghỉ đầu tiên** (T2, sau đó T3) chứ không phải "chưa chọn ngày" |
| TC-TB-04 | PASS | Dropdown aria "Bài tập từ thư viện", nhóm Ngực có "QA Bench 12030832", Lưng có "QA Row 12030832"; danh sách "1 QA Bench 12030832 4 × 10–12", "2 QA Row 12030832 3 × 8–10" | |
| TC-TB-05 | PASS | ✕ ở QA Row → bài bị bỏ | |
| TC-TB-06 | PASS | "Đã thêm buổi QA Push A vào thứ Hai." + "Quay lại soạn giáo án"; cột phải T2 = QA Push A | Sau khi thêm, form trống lại và chọn sẵn T3 |
| TC-TB-07 | PASS | T2: "Ngày này đã có QA Push A. Thêm buổi sẽ đưa QA Push A về mục chưa xếp ngày." + tag "Thay QA Push A"; T4 → "Ngày đang nghỉ, có thể thêm buổi." → "Đã thêm buổi QA Pull A vào thứ Tư." | |
| TC-TB-08 | PASS | "Đã thêm buổi QA Legs A, chưa xếp ngày." | |
| TC-TB-09 | PASS | "Huỷ" → confirm `Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?`; Cancel → ở lại (tên còn "QA bỏ dở"); OK → về màn soạn, không có buổi "QA bỏ dở" | window.confirm giả |
| TC-LB-01 | PASS | Thứ 2 = Buổi 1, Thứ 4 = Buổi 2, còn lại OFF; "Chưa xếp ngày cho: Buổi 3 (Chưa chọn)"; 3 chip "Buổi n: Chưa chọn" | Ô ngày chỉ ghi "Buổi n" (không kèm tên buổi) |
| TC-LB-02 | PASS | Thứ 6 chọn Buổi 1 → Thứ 6 = Buổi 1, Thứ 2 tự về OFF | |
| TC-LB-03 | PASS | Thứ 6 chọn Buổi 2 → Thứ 4 về OFF; "Chưa xếp ngày cho: Buổi 1 (Chưa chọn), Buổi 3 (Chưa chọn)". Xếp lại Buổi 1→T2, Buổi 2→T4, Buổi 3→T6 | |
| TC-LB-04 | PASS | "QA nghỉ Thứ 3, Thứ 5" còn sau F5; ô có maxlength=2000 | Kiểm giới hạn bằng thuộc tính maxlength (không dán 2100 ký tự) |
| TC-LB-05 | PASS | 3 buổi đã xếp / 4 buổi mỗi tuần → "Đã lưu nháp lúc 15:59." | |
| TC-LB-06 | PASS | "Chọn kiểu buổi" + đúng 13 kiểu như plan; chọn LEGS → Nhóm cơ "Đùi trước + Đùi sau + Mông + Bắp chân", chip "Buổi 3: LEGS" | Ô ngày Thứ 6 cũng đổi nhãn thành "LEGS" |
| TC-LB-07 | PASS | Tên buổi trống → banner "Nhập tên buổi.", không lưu; khôi phục tên | Banner lỗi cũ còn hiện tới lần lưu kế tiếp (như SP-05) |
| TC-LB-08 | PASS | "Buổi này chưa có bài. Bấm Thêm bài để bắt đầu." → "+ Thêm bài" → chọn QA Row → 3 / 8–10 / 1–2 / 8–9 / 120s | |
| TC-LB-09 | PASS | "Chọn bài tập cho mọi dòng của Buổi 3 trước khi lưu." | |
| TC-LB-10 | PASS | Dòng B = QA Row, Sets 4, Reps 12–15; 2 dòng cùng bài, lưu được ("Đã lưu nháp lúc 16:01.") | |
| TC-LB-11 | PASS | Sets 1–6; Reps 5–6,6–8,8–10,8–12,10–12,12–15,15–20,20–30,AMRAP; RIR 0,1,2,3,4,0–1,1–2,2–3; Nghỉ 45s…240s (7 mức) | RPE: 6,7,8,9,10,7–8,8–9,9–10 |
| TC-LB-12 | PASS | RIR 2 → RPE 8; RPE 9–10 → RIR 0–1 | Chọn qua JS (đặt value + sự kiện change) |
| TC-LB-13 | PASS | Ghi chú dòng A "QA siết core" lưu, còn sau F5; ô ghi chú maxlength=500 | Giới hạn kiểm qua thuộc tính |
| TC-LB-14 | PASS | ↑ ở dòng B → đảo thứ tự, giữ sau F5; "Đưa bài lên" dòng đầu và "Đưa bài xuống" dòng cuối disabled | |
| TC-LB-15 | PASS | ✕ "Xoá bài" → Lưu nháp ("16:02") → còn 1 dòng | |
| TC-LB-21 | PASS | Chip "Buổi 2: …" → card Tên buổi "QA Pull A" | |
| TC-LB-16 | PASS | QA Row ẩn → PH-1, Buổi 1 (QA Push A) "+ Thêm bài" → dropdown dòng mới không có "QA Row 12030832" (có QA Bench). Sau đó "Bỏ ẩn" → `Đã bỏ ẩn bài "QA Row 12030832".` | |
| TC-LB-17 | FAIL | Đổi tên BT-1 thành "QA Bench sửa 12030832" trong thư viện → mở lại PH-1, Buổi 1: ô Bài tập dòng A hiện **"QA Bench sửa 12030832"** (tên mới của thư viện) thay vì tên chụp "QA Bench 12030832" | BR-f05a-phase-buoi-tap-032 / BR-f03-…-021. Nguyên nhân (đọc code `frontend/projects/admin/src/app/plans/phase-editor.component.html` dòng 155–166): option lấy `o.name` từ thư viện khi bài còn hiện; tên chụp `e.name` chỉ dùng ở nhóm "Khác" khi bài không còn trong thư viện. Chưa xác minh bản chụp phía server. Đã đổi tên BT-1 lại "QA Bench 12030832" |
| TC-LB-18 | PASS | QA Row ẩn → Buổi 3 (QA Legs A) dòng A vẫn "QA Row 12030832", nằm trong optgroup "Khác". Đã bỏ ẩn | |
| TC-LB-19 | PASS | Xoá QA Bench → confirm `Xoá bài "QA Bench 12030832" (Barbell) khỏi thư viện? Không hoàn tác được.` → OK → "Bài đang có trong giáo án, chỉ ẩn được."; bài còn | window.confirm giả |
| TC-LB-20 | PASS | Chip "Buổi 3: LEGS" → "Xoá buổi" → confirm `Xoá Buổi 3: LEGS? Các bài trong buổi cũng bị xoá.` → OK → Lưu nháp ("16:05"); còn 2 chip, Thứ 6 = OFF | |
| TC-GA-12 | PASS | HV-B "Tạm dừng" (lý do "QA test phase") → tạo "QA Phase B 12030832" (1 tuần, 1 buổi) được: 03/12 đến 09/12. Sau đó "Tiếp tục coaching" (lý do "QA xong test phase") → "Đang coaching" | Tạo thêm phase nháp trên HV-B |
| TC-GA-14 | BLOCKED | — | Bước "Tiếp tục coaching" cho HV-C (đang Đã kết thúc) bị bộ lọc an toàn của agent chặn; HV-C giữ nguyên "Đã kết thúc". Chạy tay |
| TC-GA-15 | SKIP | — | Chưa có Phát hành trên UI (theo plan) |

## Quan sát phụ (không gắn case)

- Banner lỗi kiểm tra (vd "Chọn ngày bắt đầu phase.", "Nhập tên buổi.") không tự mất khi đã sửa ô; chỉ mất ở lần "Lưu nháp" kế tiếp. Mức độ thấp.
- Màn Thêm buổi luôn chọn sẵn ngày nghỉ đầu tiên (T2, sau khi thêm thì T3…), plan ngầm hiểu mặc định là chưa chọn ngày.
- Ô "Xếp buổi vào ngày" ghi "Buổi n" khi buổi chưa có kiểu, đổi thành tên kiểu (vd "LEGS") khi đã chọn kiểu; không hiện tên buổi.
- Trong lúc chạy có một tab khác (tester khác) mở cùng PH-1; không gặp xung đột lưu.

## Tổng kết

- Tổng 52 case (GA 15, SP 7, TB 9, LB 21 — đã chạy cả P1 và P2): PASS 49 · FAIL 1 · BLOCKED 1 · SKIP 1 · NOT RUN 0
- FAIL: TC-LB-17 — dòng bài trong buổi hiện tên hiện tại trong thư viện, không phải tên chụp lúc thêm.

## Dữ liệu QA đã tạo / để lại

| Loại | Tên | URL / trạng thái |
|---|---|---|
| Phase (PH-1) | QA Phase 1 12030832 (HV-A) — Nháp, 03/12–27/01, 8 tuần, 4 buổi/tuần, mục tiêu "QA tab1", ghi chú lịch "QA nghỉ Thứ 3, Thứ 5" | https://coaching-admin-xu4q.onrender.com/hoc-vien/01a23b0a-c8bf-743b-9b5f-89183193d927/giao-an/01a23b1b-86fc-7277-a3b4-db441bfc55e9 — **để lại cho tester Dinh dưỡng / Check-in**. Buổi 1 "QA Push A" (Thứ 2, Ngực, ghi chú "QA khởi động kỹ") có QA Bench 12030832 4 × 10–12, RIR 1–2, 120s; Buổi 2 "QA Pull A" (Thứ 4, chưa có bài) |
| Phase | QA Phase 2 12030832 (HV-A) | Đã xoá (TC-GA-10) |
| Phase | QA Phase B 12030832 (HV-B) — Nháp, 1 tuần, 1 buổi | /hoc-vien/01a23b09-af99-790b-9918-64de63f137d5/giao-an/01a23b27-8789-7827-a208-dea18a8a8834 — để lại (xoá được bằng "Xoá phase") |
| Học viên | QA B 12030832 | Tạm dừng rồi Tiếp tục → cuối cùng "Đang coaching" |
| Bài tập | QA Bench 12030832 | Đổi tên thành "QA Bench sửa…" rồi đổi lại tên cũ; vẫn hiện |
| Bài tập | QA Row 12030832 | Ẩn rồi bỏ ẩn; vẫn hiện |

---

# Báo cáo phần DD · CI · UL · RS — Web Admin staging

- Thời điểm chạy: 03/12/2026 ~16:07 (giờ VN) · TS = 12030832 (dùng lại dữ liệu QA)
- Agent: Claude (Chrome tester) · Chrome, cửa sổ 1536×816 (desktop) và 390×844
- PH-1: QA Phase 1 12030832 của QA A 12030832

| ID | Kết quả | Thực tế | Ghi chú/ảnh |
|---|---|---|---|
| TC-DD-01 | PASS | Đúng như mong đợi | "Chốt"/"Về thực đơn gốc" disabled; 4 nhóm "Chưa có." |
| TC-DD-02 | PASS | Đúng như mong đợi | "Đã lưu nháp lúc 16:08." |
| TC-DD-03 | PASS | Đúng như mong đợi | Banner "Nhập tên bữa."; ô tên maxlength=100 |
| TC-DD-04 | PASS | Đúng như mong đợi | |
| TC-DD-05 | PASS | Đúng như mong đợi | |
| TC-DD-06 | PASS | Đúng như mong đợi | |
| TC-DD-07 | PASS | Đúng phần BR: sau khi ẩn `QA Muối 12030832`, dropdown "Chọn món thay …" không còn món này (nhóm Khác chỉ có Bột quế, Muối hồng, Organic Lemon juice, QA Lớn) | Khác luồng plan: "+ Đạm" thêm sẵn món đầu nhóm (Cá hồi nuôi) với lượng 100 g, không phải dòng trống; chọn `QA Ức gà` (cùng đơn vị gram) → lượng tự tính 91 g, không hiện "Nhập lượng cho món mới." (câu này chỉ hiện khi đổi sang món khác đơn vị — đúng BR-022). Lúc bắt đầu `QA Muối` đang hiện → đã bấm "Ẩn" ("Đã ẩn thực phẩm "QA Muối 12030832". Xem lại ở mục Đã ẩn.") |
| TC-DD-08 | PASS | Đúng như mong đợi | `150,5` và `0` → banner "Lượng tính theo gram là số nguyên lớn hơn 0."; trống → "Nhập lượng cho mọi món trong thực đơn trước khi lưu." (Ghi chú nhỏ: khi lượng `150,5` chưa hợp lệ, tổng vẫn tính theo 150,5) |
| TC-DD-09 | PASS | Đúng như mong đợi | Dòng: 0,0 / 3,9 / 33,8 / 180,0; bữa "180,0 kcal" (hiển thị 1 chữ số thập phân); tổng ngày Protein 33,8, Calo 180,0; ô tổng không phải input |
| TC-DD-10 | PASS | Đúng như mong đợi | `1,3` → "Lượng tính theo quả là bội số của 0,5 lớn hơn 0."; `2` → 144,0 kcal (2×72); thêm Trứng lần 2 `0,5` → 36,0 kcal, lưu được. Chọn Trứng (khác đơn vị) → ô lượng trống + "Nhập lượng cho món mới." |
| TC-DD-11 | FAIL | Món không tính macro `QA Muối 12030832` (1 thìa) hiện **ô trống** ở các cột Carb/Fat/Pro/Calo (td rỗng `data-testid="item-carb"`… ), không phải "—"; tổng bữa/ngày không đổi (đúng). Dòng "Thêm món:" không có nút "+ Khác" (chỉ + Đạm / + Tinh bột / + Chất béo / + Trái cây / + Rau) — phải thêm "+ Đạm" rồi đổi món sang QA Muối | Lỗi nhỏ hiển thị (BR-015); cần bỏ ẩn `QA Muối` để chạy (đã "Bỏ ẩn") |
| TC-DD-12 | PASS | Đúng như mong đợi | Ức gà 150 g → `QA Bò 12030832`: lượng tự thành 169 g, Pro 33,8 (QA Bò tạo mới cho case này) |
| TC-DD-13 | PASS | Đúng như mong đợi | Đổi sang QA Trứng → ô lượng trống, focus, "Nhập lượng cho món mới."; đổi lại về QA Ức gà → trống, nhập 150 |
| TC-DD-14 | PASS | Đúng như mong đợi | Sau F5: thứ tự bữa QA Trưa, QA Sáng; trong QA Trưa: Trứng 0,5 rồi Trứng 2 |
| TC-DD-15 | PASS | Chốt + lưu được, không dòng nào tô hồng | Khác plan: ngay sau khi chốt "Về thực đơn gốc" vẫn **vô hiệu**; nút chỉ bật khi thực đơn khác bản gốc (đổi lượng → bật). Spec BR-023/026 không nói trạng thái nút → ghi nhận, cần PO xác nhận |
| TC-DD-16 | PASS | Đúng như mong đợi | Ức gà 200 g và món thêm "Bánh mì nguyên cám" 100 g (nút "+ Tinh bột" thêm sẵn món đầu nhóm) tô hồng (class `differs`, nền rgb(253,227,238)); nhãn "Tinh bột, món thêm"; dropdown món thêm có "✕ Bỏ món thêm này" |
| TC-DD-17 | PASS | Đúng như mong đợi | Xoá Trứng 0,5 (không hỏi xác nhận) → "Có món bị bỏ so với thực đơn gốc" |
| TC-DD-18 | PASS | Đúng như mong đợi | Về đúng bản chốt (QA Trưa: Trứng 0,5 + 2; QA Sáng 07:00–07:30: Ức gà 150); không còn tô hồng/câu "bị bỏ"; lưu 16:14 |
| TC-DD-19 | PASS | Đúng như mong đợi | Trứng 2→3 (tô hồng) → Chốt → hết tô hồng → lưu |
| TC-DD-20 | FAIL | Sau khi sửa ở thư viện `QA Ức gà 12030832` → tên `QA Ức gà sửa 12030832`, kcal 130, mở lại PH-1 tab Dinh dưỡng: dropdown món hiện **"QA Ức gà sửa 12030832"** (tên mới) thay vì tên bản chụp `QA Ức gà 12030832`. Số liệu vẫn đúng bản chụp (150 g → 180,0 kcal theo 120 cũ) | Cùng kiểu lỗi TC-LB-17 (select hiển thị tên sống từ thư viện theo foodId). Ảnh: C:\Users\Admin\AppData\Local\Temp\claude-chrome-screenshots-jNQaea\screenshot-1796289325503-0.jpg (FAIL-TC-DD-20) |
| TC-DD-21 | PASS | Đúng như mong đợi | Hộp confirm "Xoá thực phẩm "QA Ức gà sửa 12030832" khỏi thư viện? Không hoàn tác được." → OK → "Thực phẩm đang có trong thực đơn, chỉ ẩn được." (Ghi chú nhỏ: câu báo này vẫn còn hiển thị sau khi đổi tìm kiếm/bấm chip "Đã ẩn") |
| TC-DD-22 | PASS | Đúng như mong đợi | confirm "Xoá QA Trưa? Các món trong bữa cũng bị xoá." → Cancel → bữa còn |
| TC-DD-23 | PASS | Đúng như mong đợi | "Nhập tên thực phẩm bổ sung." |
| TC-DD-24 | PASS | Đúng như mong đợi | Giữ sau F5; nhãn "Chỉ ngày tập"/"Hằng ngày" đúng; 3 ô maxlength=100 |
| TC-DD-25 | PASS | Đúng như mong đợi | Sau F5: QA Omega 3, QA Vitamin D3 |
| TC-CI-01 | PASS | Đúng như mong đợi | PH-1 chưa sửa tab này: 4 ô tick sẵn, "Vòng eo (mỗi tuần)" chưa tick, 5 ô trống |
| TC-CI-02 | PASS | Đúng như mong đợi | Lưu nháp lúc 16:18 |
| TC-CI-03 | PASS | Đúng như mong đợi | Sau F5 hiện "10.000–12.000" |
| TC-CI-04 | PASS | Đúng như mong đợi | Sau F5: "Từ 7 giờ", "3 lít", "Từ 5 gram" (tự thêm đơn vị khi rời ô) |
| TC-CI-05 | PASS | Đúng như mong đợi | Dưới ô: `Chỉ tiêu bước: nhập giá trị "từ".`; banner "Sửa chỉ tiêu chưa hợp lệ trước khi lưu." |
| TC-CI-06 | PASS | Đúng như mong đợi | "Chỉ tiêu nước không được âm." |
| TC-CI-07 | PASS | Đúng như mong đợi | `Chỉ tiêu ngủ: "từ" đang lớn hơn "đến".` |
| TC-CI-08 | PASS | Đúng như mong đợi | "Chỉ tiêu bước là số nguyên." |
| TC-CI-09 | PASS | Đúng như mong đợi | "Chỉ tiêu muối tối đa 1 chữ số thập phân." |
| TC-CI-10 | PASS | Đúng như mong đợi | "Chỉ tiêu nước không hợp lệ." |
| TC-CI-11 | PASS | Đúng như mong đợi | `50000` → hiển thị "50.000", lưu được |
| TC-CI-12 | PASS | Đúng như mong đợi | Lưu "QA Giảm 0,2–0,3 kg/tuần"; ô có maxlength=200 (không dán thử 250 ký tự thật, kiểm bằng thuộc tính) |
| TC-CI-13 | PASS | Đúng như mong đợi | Bỏ "Bước" + tick "Vòng eo" → giữ sau F5; bỏ tick cả 5 → lưu được |
| TC-CI-14 | PASS | Đúng như mong đợi | Tab 2: "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất." + nút "Tải lại" |
| TC-CI-15 | PASS | Đúng như mong đợi | Ở tab Tổng quan bấm Lưu nháp vẫn bị chặn; quay lại ô Bước còn "đến 12.000" + lỗi |
| TC-CI-16 | BLOCKED | — | QA C 12030832 (Đã kết thúc) không có phase ("Chưa có phase nào.") — không mở lại coaching theo chỉ dẫn |
| TC-UL-01 | PASS | Đúng như mong đợi | Không có confirm, về /dashboard |
| TC-UL-02 | PASS | Đúng như mong đợi | confirm "Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?" → Cancel → ở lại, Mục tiêu còn "QA tab1 QA UL" (confirm được giả lập qua override window.confirm) |
| TC-UL-03 | PASS | Đúng như mong đợi | Crumbs "Giáo án" → OK → rời trang; mở lại PH-1 Mục tiêu vẫn "QA tab1" |
| TC-UL-04 | PASS | Đúng như mong đợi | Sửa lượng Ức gà 160 → rail "Hồ sơ" → hỏi đúng câu; Cancel ở lại, lượng còn 160 |
| TC-UL-05 | PASS | Đúng như mong đợi | Tick "Cân nặng" → rail "Thư viện bài tập" → hỏi đúng câu |
| TC-UL-06 | BLOCKED | — | Cần hộp beforeunload native (F5) — chạy tay |
| TC-UL-07 | PASS | Đúng như mong đợi | Lưu nháp 16:22 → rail Dashboard không hỏi |
| TC-RS-01 | FAIL | Rail nền tối rgb(36,18,29), logo "duobexiuuu" Yellowtail 34px màu rgb(255,92,157), có "Khu vực coach", mục đang chọn nền rgba(255,92,157,.16) + inset 3px #FF5C9D, H1 "Học viên" Barlow Condensed 800 48px — đúng. **Nhưng** nội dung chính không giới hạn ~1160px: ở cửa sổ 1536px, khối `.head`/bảng rộng 1223px (APP-STUDENT-LIST/MAIN max-width: none) | Prototype và CLAUDE.md quy định main `max-width:1160px`; code admin không có giá trị 1160 nào (chỉ client shell có). Lỗi nhỏ, chỉ lộ ở màn ≥ ~1450px |
| TC-RS-02 | PASS | Đúng như mong đợi | Hồ sơ QA A: cột chính + cột phải (Thông tin học viên, Ghi chú nội bộ, Tài khoản…); rail có khối "Đang xem học viên" (Hồ sơ, Giáo án) |
| TC-RS-03 | BLOCKED | — | Coach đang đăng nhập, `/login` có guestGuard chuyển hướng; xem form cần đăng xuất — chạy tay |
| TC-RS-04 | PASS | Đúng như mong đợi | Không cuộn ngang (scrollWidth = clientWidth = 375); H1 38px (desktop 48px); rail chuyển lên trên, đủ 4 mục. Ghi chú: khối rail tối ở 390px chỉ rộng ~260px (max-width rail), không trải hết chiều ngang — xem lại với prototype |
| TC-RS-05 | PASS | Đúng như mong đợi | 1 cột, không tràn ngang; "Hồ sơ đã điền" xuống cuối trang |
| TC-RS-06 | PASS | Đúng như mong đợi | Chip xuống dòng, không tràn trang; bảng bài cuộn trong khung (table 617px trong khung 375px). Ghi chú: panel chi tiết nằm cuối danh sách 101 bài (~6200px phía dưới) nên khó thấy sau khi chọn bài |
| TC-RS-07 | PASS | Đúng như mong đợi | Tab Lịch và Dinh dưỡng: trang không cuộn ngang, bảng thực đơn có thanh cuộn ngang riêng; "Lưu nháp" 114×44 trong khung |
| TC-RS-08 | PASS | Đúng như mong đợi | Tab tới link rail: outline 1.6px #FF5C9D (focus-visible) rõ; link đang chọn có `aria-current="page"` |

Ghi chú cách chạy RS ở 390px: cửa sổ Chrome đang maximize nên `resize_window` không đổi được kích thước (innerWidth vẫn 1536). RS-04…07 kiểm bằng iframe cùng origin rộng 390×844 chèn tạm vào trang (media query theo bề rộng iframe; innerWidth=390). RS-01/02/08 kiểm ở 1536×730. Cửa sổ không bị đổi kích thước nên không cần khôi phục.

## Tổng kết phần DD · CI · UL · RS

- Tổng 56 case: **PASS 50 · FAIL 3 · BLOCKED 3 · SKIP 0 · NOT RUN 0**
  - DD (25): PASS 23 · FAIL 2 (TC-DD-11, TC-DD-20)
  - CI (16): PASS 15 · BLOCKED 1 (TC-CI-16)
  - UL (7): PASS 6 · BLOCKED 1 (TC-UL-06)
  - RS (8): PASS 6 · FAIL 1 (TC-RS-01) · BLOCKED 1 (TC-RS-03)

### Lỗi chính (FAIL)
1. TC-DD-20 — Sau khi đổi tên thực phẩm trong thư viện, dropdown món trong thực đơn phase hiện tên mới ("QA Ức gà sửa 12030832") thay vì tên bản chụp; số liệu vẫn theo bản chụp. Bản chụp tên có lưu (aria-label ô lượng vẫn là "Lượng QA Ức gà 12030832") → lỗi hiển thị ở select (chọn option theo foodId từ thư viện sống). Cùng gốc với TC-LB-17. BR-f05b-thuc-don-chi-tieu-010, BR-f04-thu-vien-thuc-pham-013.
2. TC-DD-11 — Món không tính macro hiện ô trống thay vì "—" ở Carb/Fat/Pro/Calo; không có nút "+ Khác" ở dòng "Thêm món:". BR-f05b-thuc-don-chi-tieu-015.
3. TC-RS-01 — Nội dung chính admin không giới hạn max-width 1160px (rộng 1223px ở cửa sổ 1536px).

### Quan sát khác (không tính FAIL)
- "+ Đạm/+ Tinh bột…" thêm sẵn món đầu nhóm với lượng 100 g (plan giả định dòng trống).
- "Về thực đơn gốc" chỉ bật khi thực đơn khác bản gốc (plan mong bật ngay sau khi chốt).
- Thư viện thực phẩm: câu "Thực phẩm đang có trong thực đơn, chỉ ẩn được." vẫn hiển thị sau khi đổi tìm kiếm/chip.
- Khi lượng gram chưa hợp lệ (150,5) tổng vẫn tính theo số đó.
- Lưu ý chạy song song: agent khác cùng soạn PH-1 ở tab khác → TC-CI-14 vẫn ra đúng câu xung đột; không gặp xung đột ngoài ý muốn ở các case khác.

### Dữ liệu QA tạo/sửa trong phần này
- Thực phẩm mới: `QA Bò 12030832` (Đạm, gram, 150 kcal / C 0 / F 5 / P 20).
- `QA Ức gà 12030832` đã đổi thành **`QA Ức gà sửa 12030832`**, kcal 130 (TC-DD-20).
- `QA Muối 12030832`: đã Ẩn (DD-07) rồi Bỏ ẩn (DD-11) → hiện đang **hiện**.
- PH-1 "QA Phase 1 12030832" (QA A): thực đơn 2 bữa QA Trưa (Trứng 0,5; Trứng 3; QA Muối 1 thìa — món thêm) và QA Sáng 07:00–07:30 (Ức gà 160 g, khác gốc); đã chốt thực đơn gốc; bổ sung Pre-workout "QA Caffeine", Vitamin "QA Omega 3", "QA Vitamin D3"; chỉ tiêu: bước 50.000, ngủ "Từ 7 giờ", cân nặng "QA Giảm 0,2–0,3 kg/tuần", nước 3 lít (có thể 2,5 lít), muối "Từ 5 gram"; check-in chỉ tick "Cân nặng".
- Không tạo học viên/phase mới. Thực phẩm QA trong thực đơn PH-1 chỉ xoá được sau khi xoá phase (TC-CL-01 → TC-CL-03).

---

## Kết luận sau khi verify các FAIL (2026-12-03)

| ID | Kết luận | Xử lý |
|---|---|---|
| TC-LB-17 | **Bug thật** (BR-f05a-phase-buoi-tap-032): ô chọn bài hiện tên sống của thư viện (`phase-editor.component.html`), server vẫn giữ bản chụp | Đã sửa: bài đang chọn hiện tên bản chụp; test hồi quy trong `phase-editor.component.spec.ts` |
| TC-DD-20 | **Bug thật** (BR-f05b-thuc-don-chi-tieu-010): ô chọn món hiện tên sống (`menu-editor.component.ts optionGroups`) | Đã sửa: món đang chọn hiện tên bản chụp; test hồi quy trong `menu-editor.component.spec.ts` |
| TC-DD-11 | **Plan sai**: prototype AdSoanGiaoAn để trống ô số của món không tính macro và chỉ có 5 nút "+ Đạm/Tinh bột/Chất béo/Trái cây/Rau" (tech-design F05b dòng 180) | Sửa test plan; app đúng |
| TC-RS-01 | **Plan sai**: `max-width:1160px` trong prototype chỉ có ở trang web học viên; trang admin không giới hạn, app khớp prototype | Sửa test plan; đề xuất chỉnh câu "Main: max-width 1160px" trong CLAUDE.md thành chỉ áp cho client |

## Retest sau deploy `ad67787` (2026-12-03)

| ID | Kết quả | Ghi chú |
|---|---|---|
| TC-LB-17 | PASS | Đổi tên bài trong thư viện → buổi vẫn hiện tên bản chụp "QA Bench 12030832" |
| TC-DD-20 | PASS | Món vẫn hiện tên bản chụp "QA Ức gà 12030832"; số liệu theo bản chụp (160 g → 192,0 kcal) |

Chi tiết: `report-parts/retest-ad67787.md`.
