# Test plan thủ công — Web Admin (Khu vực coach)

> Phạm vi: mọi chức năng **đã làm** của Web Admin tính tới 03/12/2026 (F00 đăng nhập & phiên, F01 tài khoản học viên phía coach, F02 hồ sơ học viên + import Excel, F03 thư viện bài tập, F04 thư viện thực phẩm, F05a phase & buổi tập, F05b thực đơn & chỉ tiêu).
> Nguồn: living docs `features/**/*.feature` (mã BR), `docs/agentic-workflow/specs/*.md`, template Angular `frontend/projects/admin/src/app/**`. Câu chữ trong ngoặc kép là **nguyên văn UI/API**.

## 1. Mục tiêu

Kiểm tra bằng tay, chỉ qua giao diện trình duyệt, rằng Web Admin trên staging chạy đúng các business rule (BR) quan sát được từ UI: happy path + lỗi validate chính. Kết quả dùng để quyết định Admin (P1–P2) đủ ổn để làm tiếp P3/Client.

## 2. Môi trường

| Mục | Giá trị |
|---|---|
| Web Admin (staging) | https://coaching-admin-xu4q.onrender.com |
| API (staging) | https://coaching-api-om37.onrender.com (không gọi trực tiếp; chỉ để biết khi chờ "đánh thức") |
| Web học viên (chỉ dùng ở TC-AUTH đối chiếu, tuỳ chọn) | https://coaching-client.onrender.com |
| Trình duyệt | Chrome (Claude in Chrome), cửa sổ ≥ 1280px; responsive kiểm ở 390px |
| Tài khoản admin | Do người giao việc cung cấp (email + mật khẩu coach). **Không** ghi mật khẩu vào báo cáo. |
| Giờ nghiệp vụ | Giờ Việt Nam (UTC+7). "Hôm nay" = ngày hiện tại theo giờ VN. |

Lưu ý staging:
- Render free tier ngủ khi không dùng: lần mở đầu tiên có thể mất 30–60 giây (API "thức dậy"). Nếu lần đầu báo "Không kết nối được hệ thống. Vui lòng thử lại." thì chờ 60 giây rồi thử lại 1 lần trước khi ghi FAIL.
- Staging gửi **email thật** qua Resend. Không có hộp thư để đọc → mọi bước cần mở email (mật khẩu tạm, link đặt lại) là **ngoài phạm vi Chrome** → SKIP.
- Đăng nhập bị giới hạn 10 yêu cầu/phút/IP và khoá 5 phút sau 5 lần sai mật khẩu liên tiếp của **cùng tài khoản**. Các case cố tình sai mật khẩu chỉ dùng email không tồn tại, **không** nhập sai mật khẩu của tài khoản admin quá 3 lần.

## 3. Dữ liệu chuẩn bị

Đặt `TS` = thời điểm bắt đầu chạy dạng `MMddHHmm` (vd. `12031430`). Mọi dữ liệu tạo ra phải có tiền tố **"QA "** (hoặc "QA-" ở ô không cho khoảng trắng đầu) để dọn và phân biệt.

| Khoá | Giá trị | Dùng ở |
|---|---|---|
| HV-A (đủ mục) | Họ tên `QA A TS`, email `hmduc1203+qaTSa@gmail.com` | Hồ sơ, giáo án, soạn phase |
| HV-B (tối thiểu) | Họ tên `QA B TS`, email `hmduc1203+qaTSb@gmail.com` | Hồ sơ thiếu mục, trạng thái coaching |
| HV-C (đổi trạng thái) | Họ tên `QA C TS`, email `hmduc1203+qaTSc@gmail.com` | Kết thúc coaching / chặn tạo phase |
| BT-1 | Bài tập `QA Bench TS` | Thư viện bài tập, chọn bài vào buổi |
| BT-2 | Bài tập `QA Row TS` | Ẩn/hiện, xoá |
| TP-1 | Thực phẩm `QA Ức gà TS` (gram, có dinh dưỡng) | Thư viện thực phẩm, thực đơn |
| TP-2 | Thực phẩm `QA Trứng TS` (quả) | Đơn vị khác gram |
| TP-3 | Thực phẩm `QA Xoá TS` | Xoá |
| PH-1 | Phase `QA Phase 1 TS` của HV-A | Soạn phase |

Bộ giá trị "đủ mục bắt buộc" cho form Tạo hồ sơ (dùng cho HV-A):
- Tài khoản và gói: Họ và tên, Email đăng nhập, Gói đã mua = `Pack 1`, Giá = `3500000`, Ngày chuyển khoản = hôm nay, Địa chỉ = `QA Hà Nội`, Tuổi = `28`, Chiều cao = `170`.
- Số đo cơ thể hiện tại: Cân nặng = `72,5`.
- Tập luyện hiện tại: Số năm tập luyện = `2 năm`, Thời gian dành cho tập mỗi tuần = `4 buổi, 60 phút`, Cân nặng và chiều cao trước khi tập tạ = `60 kg, 1m70`, Mục tiêu tập luyện = `QA giảm mỡ giữ cơ`, Tiền sử bệnh lý và chấn thương = `Không`.
- Ăn uống, sinh hoạt…: Sẵn sàng đầu tư… = `Sẵn sàng`, Mức độ hoạt động = `Vừa`, Mức độ căng thẳng = `Vừa`, Thời gian ngủ mỗi ngày = `7–8 tiếng`, Chế độ dinh dưỡng hiện tại = `QA ăn 3 bữa`, Giờ có thể ăn và giờ đi tập = `Ăn 7h, 12h, 19h. Tập 17h30`.
- Chương trình tập sắp tới: Số buổi tập mỗi tuần = `4 buổi`, Phong cách giáo án muốn theo = `Upper / Lower`, Link ảnh toàn thân = `https://drive.google.com/open?id=qa`.
- Kỳ vọng và cảm nhận: 3 ô chữ = `QA`.

> Email dạng `+alias`: Resend có thể từ chối gửi. Việc **tạo hồ sơ vẫn phải thành công**; nếu gửi email lỗi thì UI phải báo "Đã lưu hồ sơ nhưng chưa gửi được thông tin đăng nhập. Vui lòng thử lại." hoặc "Chưa gửi được email. Vui lòng thử lại sau." — ghi rõ câu thực tế vào cột Ghi chú (không tính FAIL nếu hồ sơ đã tạo và câu báo đúng một trong hai câu trên).

## 4. Quy ước kết quả

| Kết quả | Khi nào |
|---|---|
| PASS | Thực tế khớp toàn bộ "Kết quả mong đợi". |
| FAIL | Có ít nhất một điểm lệch (sai câu chữ, sai hành vi, lỗi không mong đợi). Ghi **thực tế** + chụp màn hình, tên ảnh `FAIL-<ID>.png`. |
| BLOCKED | Không chạy được do case trước FAIL/thiếu dữ liệu/staging sập. Ghi case gây chặn. |
| SKIP | Ngoài phạm vi Chrome (cần hộp thư, DB, API, file cục bộ, chờ > 15 phút…) hoặc được đánh dấu SKIP sẵn. Ghi lý do. |

## 5. Hướng dẫn cho agent thực thi

1. Chạy theo thứ tự mục; trong mỗi mục theo thứ tự ID (nhiều case dùng dữ liệu case trước).
2. Ưu tiên chạy hết **P1** (139 case — bộ lõi phủ mọi BR quan sát được từ UI) trước; còn thời gian mới chạy P2 (91 case). Dữ liệu cần cho case sau vẫn phải tạo ở case P2 tương ứng (vd. TC-BT-14, TC-TP-09) — khi bỏ qua P2, vẫn làm các bước tạo dữ liệu đó.
3. Với mỗi case: làm đúng các bước, so với kết quả mong đợi, ghi một dòng vào bảng báo cáo (mục cuối). FAIL → ghi câu/hiện tượng thực tế nguyên văn + tên ảnh chụp.
4. Tìm phần tử theo **nhãn tiếng Việt** ghi trong case (label, chữ nút, tiêu đề). Không đoán selector.
5. **Không** sửa/xoá/ẩn bất kỳ dữ liệu nào **không** có tiền tố "QA ". Không đổi trạng thái coaching của học viên thật.
6. Không nhập sai mật khẩu tài khoản admin quá 3 lần liên tiếp (tránh khoá 5 phút).
7. Câu thông báo phải khớp **nguyên văn** (cả dấu chấm cuối). Khác chính tả/dấu → FAIL (ghi rõ khác ở đâu).
8. Dọn dẹp cuối (mục 15): xoá/ẩn dữ liệu QA nếu UI cho phép. Hồ sơ học viên **không xoá được** theo nghiệp vụ (BR-f02-ho-so-hoc-vien-025) → chuyển các hồ sơ QA sang "Đã kết thúc".
9. Ngày giờ hiển thị theo giờ VN, định dạng `dd/MM` hoặc `dd/MM/yyyy`; số thập phân dùng dấu phẩy.

---

## 6. Đăng nhập & phiên (AUTH)

Màn `/login`: tiêu đề "Lift the fxxking weights.", ô "Email", ô "Mật khẩu", nút "Đăng nhập". Sau đăng nhập vào `/dashboard` (tiêu đề "Học viên"). Rail trái: "Dashboard", "Tạo hồ sơ học viên", "Thư viện bài tập", "Thư viện thực phẩm"; dưới đáy rail là khối avatar + tên coach, bấm vào mở menu có "Đăng xuất".

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-AUTH-01 | BR-f00-codebase-001, BR-f00-codebase-015 | Chưa đăng nhập (cửa sổ ẩn danh hoặc đã đăng xuất) | Mở `https://coaching-admin-xu4q.onrender.com/dashboard` | Bị chuyển tới `/login?returnUrl=%2Fdashboard` (hoặc tương đương), thấy form đăng nhập, không thấy danh sách học viên | P1 |
| TC-AUTH-02 | BR-f00-codebase-004 | Đang ở `/login` | Nhập email + mật khẩu admin đúng → bấm "Đăng nhập" | Vào `/dashboard`, tiêu đề "Học viên"; rail hiện tên coach; tab trình duyệt có tiêu đề "Học viên — Khu vực coach" | P1 |
| TC-AUTH-03 | BR-f00-codebase-006 | Đã đăng xuất, ở `/login` | Email `qa-khong-ton-tai-TS@example.com`, mật khẩu `SaiMatKhau123` → "Đăng nhập" | Hiện lỗi (role alert): "Email hoặc mật khẩu không đúng, hoặc bạn đã thử quá nhiều lần. Vui lòng thử lại sau vài phút." Vẫn ở `/login` | P1 |
| TC-AUTH-04 | BR-f00-codebase-006 | Ở `/login` | Email admin đúng, mật khẩu `SaiMatKhau123` (chỉ **1 lần**) → "Đăng nhập" | Cùng câu lỗi y hệt TC-AUTH-03 (không tiết lộ email có tồn tại) | P1 |
| TC-AUTH-05 | — | Ở `/login` | Để trống cả 2 ô → bấm "Đăng nhập" | Không đăng nhập được; trình duyệt/ form chặn ô bắt buộc hoặc báo lỗi; không vào `/dashboard` | P2 |
| TC-AUTH-06 | BR-f00-codebase-004 | Có sẵn một tài khoản học viên **đã kích hoạt** do người giao việc cung cấp (nếu không có → SKIP) | Đăng nhập web admin bằng tài khoản học viên đó | Lỗi "Tài khoản này không có quyền vào khu vực coach." Vẫn ở `/login` | P2 |
| TC-AUTH-07 | BR-f00-codebase-015 | Chưa đăng nhập | Mở `/thu-vien/bai-tap` → bị đưa về `/login?returnUrl=…` → đăng nhập đúng | Sau đăng nhập được đưa về đúng `/thu-vien/bai-tap` (tiêu đề "Thư viện bài tập") | P1 |
| TC-AUTH-08 | BR-f00-codebase-015 | Chưa đăng nhập | Mở `/login?returnUrl=https%3A%2F%2Fexample.com` → đăng nhập đúng | Ở lại trong web admin, về `/dashboard`; **không** bị chuyển sang example.com | P1 |
| TC-AUTH-09 | — | Đã đăng nhập | Mở `/login` | Bị đưa về khu vực coach (không hiện lại form đăng nhập) | P2 |
| TC-AUTH-10 | BR-f00-codebase-013 | Đã đăng nhập | Bấm khối tên coach ở đáy rail → chọn "Đăng xuất" | Về `/login`. Bấm nút Back của trình duyệt / mở lại `/dashboard` → vẫn bị đưa về `/login` | P1 |
| TC-AUTH-11 | BR-f00-codebase-014 | Đã đăng nhập, mở web admin ở 2 tab (tab 2: `/thu-vien/thuc-pham`) | Ở tab 1 đăng xuất. Chuyển sang tab 2, bấm một link rail bất kỳ (hoặc tải lại trang) | Tab 2 cũng ở trạng thái chưa đăng nhập, về `/login` | P1 |
| TC-AUTH-12 | BR-f00-codebase-010 | Đã đăng nhập | Để trang `/dashboard` mở, không thao tác **≥ 16 phút** (lượt truy cập 15 phút hết hạn), rồi gõ tìm học viên hoặc bấm "Thư viện bài tập" | Thao tác thành công, **không** phải đăng nhập lại (tự gia hạn phiên). Nếu không thể chờ → SKIP | P2 |
| TC-AUTH-13 | BR-f00-codebase-010 | Đã đăng nhập | Đóng tab, mở tab mới vào `/dashboard` | Vẫn đăng nhập (không về `/login`) | P2 |
| TC-AUTH-14 | BR-f00-codebase-007, -008 | — | Khoá 5 phút sau 5 lần sai / giới hạn 10 yêu cầu/phút | **SKIP** — làm khoá tài khoản admin dùng chung; đã có test @api | P2 |
| TC-AUTH-15 | — | Luồng kích hoạt, quên/đặt lại mật khẩu | — | **SKIP** — chỉ có ở web học viên và cần hộp thư (ngoài phạm vi Chrome / ngoài phạm vi Web Admin) | P2 |

---

## 7. Học viên (HV) — danh sách, tạo, xem, sửa, tài khoản, trạng thái coaching, import

Màn chính:
- `/dashboard`: tiêu đề "Học viên", nút "Tạo hồ sơ học viên", ô tìm (placeholder "Tìm theo tên hoặc email"), bảng cột "Học viên" / "Trạng thái coaching" / "Tài khoản". Rỗng: "Chưa có hồ sơ học viên nào." Không khớp: "Không tìm thấy học viên phù hợp."
- `/hoc-vien/moi`: tiêu đề "Tạo hồ sơ học viên"; card "Import từ Excel"; các nhóm "Tài khoản và gói", "Số đo cơ thể hiện tại", "Tập luyện hiện tại", "Ăn uống, sinh hoạt và môi trường sống", "Chương trình tập sắp tới", "Kỳ vọng và cảm nhận", "Chỉ coach thấy". Nút "Lưu và gửi thông tin đăng nhập", "Chỉ lưu hồ sơ", "Xoá trắng hồ sơ". Cột phải: "Hồ sơ đã điền", "Trạng thái tài khoản", "Học viên sẽ nhận gì".
- `/hoc-vien/:id`: tên học viên (H1), email, badge trạng thái coaching + tài khoản; nút "Giáo án", nút tài khoản ("Gửi thông tin đăng nhập" / "Gửi lại thông tin đăng nhập" / "Gửi link đặt lại mật khẩu"), nút trạng thái ("Tạm dừng", "Kết thúc", "Tiếp tục coaching"); card "Mục bắt buộc còn thiếu", "Thông tin học viên" (+ "Xem đủ form đăng ký", link "Sửa thông tin"), "Ghi chú nội bộ", "Tài khoản đăng nhập", "Lịch sử coaching". Rail có khối "Đang xem học viên" với "Hồ sơ", "Giáo án".
- `/hoc-vien/:id/sua`: tiêu đề "Sửa hồ sơ", nút "Lưu thay đổi".

### 7.1 Tạo hồ sơ

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-HV-01 | — | Đã đăng nhập | Bấm rail "Tạo hồ sơ học viên" | URL `/hoc-vien/moi`, H1 "Tạo hồ sơ học viên"; thấy card "Import từ Excel" và câu "Điền theo câu trả lời của học viên trong form đăng ký. Mục có dấu * là bắt buộc trước khi gửi tài khoản. Hồ sơ tự lưu trên máy này."; cột phải "Trạng thái tài khoản" ghi "Chưa tạo" và "Hồ sơ ở trạng thái Chờ kích hoạt sau khi gửi." | P1 |
| TC-HV-02 | BR-f02-import-excel-001, -007 | Ở form tạo | Quan sát danh sách ô | **Không** có ô "Lịch rảnh" hay "Dụng cụ"; có "Số năm tập luyện" (ô chữ, có *), "Mỡ cơ thể và cách đo" (không có *), "Link ảnh toàn thân" (có *) | P2 |
| TC-HV-03 | BR-f02-ho-so-hoc-vien-002 | Ở form tạo, đã bấm "Xoá trắng hồ sơ" | Nhập Họ và tên `QA Thiếu email TS`, để trống email → bấm "Chỉ lưu hồ sơ" | Không lưu, không chuyển trang; thông báo "Email là bắt buộc." (hoặc ô "Email đăng nhập" bị đánh dấu "Chưa điền") | P1 |
| TC-HV-04 | BR-f02-ho-so-hoc-vien-002 | Như trên | Email `qa@mail` → "Chỉ lưu hồ sơ" | Không lưu; thông báo "Email không hợp lệ." | P1 |
| TC-HV-05 | BR-f02-ho-so-hoc-vien-003 | "Xoá trắng hồ sơ" | Họ và tên chỉ gồm 3 dấu cách, email `hmduc1203+qaTSx@gmail.com` → "Chỉ lưu hồ sơ" | Không lưu; thông báo "Họ tên là bắt buộc." Dashboard không có hồ sơ mới | P1 |
| TC-HV-06 | BR-f02-ho-so-hoc-vien-008 | Họ tên `QA B TS`, email HV-B | Nhập Tuổi `9` → "Chỉ lưu hồ sơ" | Không lưu; thông báo chứa "Tuổi phải từ 10 đến 100" | P1 |
| TC-HV-07 | BR-f02-ho-so-hoc-vien-008 | Như trên | Tuổi `101` → lưu. Rồi xoá Tuổi, Chiều cao `250,1` → lưu. Rồi xoá Chiều cao, Cân nặng `720` → lưu | Lần lượt bị từ chối với câu chứa "Tuổi phải từ 10 đến 100", "Chiều cao phải từ 100 đến 250", "Cân nặng phải từ 20 đến 300" | P2 |
| TC-HV-08 | BR-f02-ho-so-hoc-vien-008 | Như trên, các ô số khác trống | Giá `-1` → lưu | Không lưu; ô Giá báo "Nhập số hợp lệ" hoặc thông báo chứa "Giá phải từ 0 đồng" | P2 |
| TC-HV-09 | — | Như trên | Tuổi `abc` → lưu | Ô Tuổi đỏ kèm "Nhập số hợp lệ"; thông báo "Có ô số liệu chưa đúng. Sửa các ô được đánh dấu đỏ." Không lưu | P2 |
| TC-HV-10 | BR-f02-ho-so-hoc-vien-010 | Như trên, xoá ô sai | Ngày chuyển khoản = ngày mai → lưu | Không lưu; "Ngày chuyển khoản không được sau ngày hôm nay." | P1 |
| TC-HV-11 | BR-f02-ho-so-hoc-vien-011, BR-f02-import-excel-006 | Như trên, Ngày chuyển khoản trống | Link ảnh toàn thân `drive.google.com/abc` → lưu | Không lưu; thông báo chứa "link ảnh không hợp lệ" | P1 |
| TC-HV-12 | NFR nháp F02 | Form tạo đang có Họ tên `QA B TS` | Tải lại trang (F5) | Các ô đã nhập vẫn còn (nháp lưu trên máy) | P2 |
| TC-HV-13 | BR-f02-ho-so-hoc-vien-003, -004, -005, -006 | Form chỉ còn Họ tên `QA B TS` + email HV-B (xoá ô sai) | Bấm "Chỉ lưu hồ sơ" | Chuyển sang `/hoc-vien/<id>`; H1 "QA B TS"; badge "Đang coaching" và "Chờ kích hoạt"; card "Mục bắt buộc còn thiếu" liệt kê các mục thiếu (có "Gói đã mua", "Mục tiêu tập luyện", "Link ảnh toàn thân") | P1 |
| TC-HV-14 | BR-f02-ho-so-hoc-vien-001 | HV-B đã tạo | Tạo hồ sơ mới: Họ tên `QA Trùng TS`, email = email HV-B viết HOA một phần, có dấu cách đầu/cuối (vd. ` HMDUC1203+qaTSb@gmail.com `) → "Chỉ lưu hồ sơ" | Không tạo; "Email này đã được dùng cho một tài khoản khác." | P1 |
| TC-HV-15 | BR-f02-ho-so-hoc-vien-001 | — | Tạo hồ sơ `QA Trùng coach TS` với email = email tài khoản admin đang đăng nhập | Không tạo; "Email này đã được dùng cho một tài khoản khác." | P2 |
| TC-HV-16 | BR-f01-p1-tai-khoan-hoc-vien-002 | "Xoá trắng hồ sơ" | Họ tên `QA C TS`, email HV-C, để trống mục bắt buộc khác → "Lưu và gửi thông tin đăng nhập" | Hồ sơ vẫn được lưu, sang trang hồ sơ với "Đã lưu hồ sơ. Còn N mục bắt buộc chưa điền nên chưa gửi thông tin đăng nhập."; thẻ "Tài khoản đăng nhập" ghi "Chưa gửi thông tin đăng nhập" | P1 |
| TC-HV-17 | BR-f01-p1-tai-khoan-hoc-vien-001, -002, -026 | "Xoá trắng hồ sơ" | Nhập **đủ** bộ giá trị HV-A (mục 3) + Ghi chú nội bộ `QA Tránh lunge sâu` → xem cột "Hồ sơ đã điền" → "Lưu và gửi thông tin đăng nhập" | Trước khi bấm: dòng tổng "x/y mục bắt buộc, …" với x = y. Sau khi bấm: ở lại form, "Đã lưu hồ sơ và gửi thông tin đăng nhập."; "Trạng thái tài khoản" = "Đã gửi thông tin, chờ kích hoạt" + "Gửi đến <email> lúc <giờ>. Mật khẩu tạm hết hạn sau 72 giờ." Nếu Resend từ chối +alias: sang trang hồ sơ với "Đã lưu hồ sơ nhưng chưa gửi được thông tin đăng nhập. Vui lòng thử lại." → ghi chú, vẫn PASS phần tạo hồ sơ | P1 |
| TC-HV-18 | BR-f01-p1-tai-khoan-hoc-vien-003 | — | Kiểm tra email mời tới hộp thư HV-A | **SKIP** — ngoài phạm vi Chrome (cần hộp thư) | P2 |
| TC-HV-19 | — | Form tạo có dữ liệu | Bấm "Xoá trắng hồ sơ" | Mọi ô về trống, thông báo cũ biến mất, "Trạng thái tài khoản" về "Chưa tạo" | P2 |

### 7.2 Danh sách & tìm kiếm

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-HV-20 | BR-f02-ho-so-hoc-vien-023 | Đã tạo lần lượt HV-B, HV-C, HV-A | Bấm rail "Dashboard" | 3 hồ sơ QA ở đầu bảng, mới nhất trước: "QA A TS", "QA C TS", "QA B TS"; mỗi dòng có tên, email, badge trạng thái coaching, badge tài khoản | P1 |
| TC-HV-21 | BR-f02-ho-so-hoc-vien-024 | Như trên | Gõ vào ô tìm lần lượt: `qa a TS` (chữ thường), phần đầu email `hmduc1203+qaTSa` | Mỗi lần kết quả có "QA A TS" | P1 |
| TC-HV-22 | BR-f02-ho-so-hoc-vien-024 | Có hồ sơ tên có dấu (hồ sơ có sẵn bất kỳ, hoặc tạo `QA Quân TS` chỉ họ tên + email `hmduc1203+qaTSq@gmail.com`) | Gõ từ khoá không dấu tương ứng (vd. `quan`) | Kết quả có hồ sơ tên có dấu (không phân biệt dấu) | P2 |
| TC-HV-23 | BR-f02-ho-so-hoc-vien-024 | — | Gõ `zzzqaTS` | "Không tìm thấy học viên phù hợp." | P1 |
| TC-HV-24 | — | Có kết quả | Bấm tên "QA A TS" | Mở `/hoc-vien/<id>` của HV-A; rail hiện khối "Đang xem học viên" với tên, "Hồ sơ" (đang chọn), "Giáo án" | P1 |

### 7.3 Xem & sửa hồ sơ, ghi chú

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-HV-25 | BR-f02-ho-so-hoc-vien-004 | HV-A | Mở hồ sơ HV-A | "Mục bắt buộc còn thiếu": "Hồ sơ đã đủ mục bắt buộc." "Thông tin học viên": Mục tiêu tập luyện `QA giảm mỡ giữ cơ`, Số buổi tập mỗi tuần `4 buổi` | P1 |
| TC-HV-26 | BR-f02-ho-so-hoc-vien-016 | HV-A | Xem card "Ghi chú nội bộ" | Hiện `QA Tránh lunge sâu`; dòng bắt đầu "Chỉ coach thấy." | P1 |
| TC-HV-27 | — | HV-A | Mở "Xem đủ form đăng ký" | Các nhóm + giá trị đã nhập; Cân nặng `72,5`; Link ảnh toàn thân là link "Mở ảnh" | P2 |
| TC-HV-28 | BR-f02-ho-so-hoc-vien-012, -013 | HV-A | "Sửa thông tin" → `/hoc-vien/<id>/sua` (H1 "Sửa hồ sơ") → Cân nặng `70`, Mục tiêu tập luyện `QA tăng cơ` → "Lưu thay đổi" | Về trang hồ sơ; Mục tiêu = `QA tăng cơ`; form đầy đủ Cân nặng `70`; dòng "Sửa lần cuối <giờ ngày hiện tại> bởi <tên coach>." | P1 |
| TC-HV-29 | BR-f02-ho-so-hoc-vien-014 | HV-A | "Sửa ghi chú" → `QA ghi chú mới` → "Lưu ghi chú" | Ghi chú mới hiển thị; "Chỉ coach thấy. Sửa lần cuối <hôm nay>." | P1 |
| TC-HV-30 | — | Sau TC-HV-29 | "Sửa ghi chú" → gõ thêm chữ → "Huỷ" | Ghi chú giữ nguyên `QA ghi chú mới`, ô soạn đóng | P2 |
| TC-HV-31 | BR-f02-ho-so-hoc-vien-015 | HV-A | Mở `/hoc-vien/<id>/sua` ở **2 tab**. Tab 1: Mục tiêu `QA tab 1` → "Lưu thay đổi". Tab 2 (không tải lại): Mục tiêu `QA tab 2` → "Lưu thay đổi" | Tab 2: "Hồ sơ vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất." + nút "Tải lại"; hồ sơ giữ `QA tab 1`. Bấm "Tải lại" → form hiện `QA tab 1` | P1 |
| TC-HV-32 | BR-f01-p1-tai-khoan-hoc-vien-007, -010, -027 | HV-B (Chờ kích hoạt, chưa gửi) | Sửa: Email → `hmduc1203+qaTSb2@gmail.com` → "Lưu thay đổi" | Lưu được; hồ sơ hiện email mới; thẻ tài khoản vẫn "Chưa gửi thông tin đăng nhập"; lịch sử tài khoản có "Sửa email từ <cũ> sang <mới>." | P1 |
| TC-HV-33 | BR-f01-p1-tai-khoan-hoc-vien-008 | HV-B | Sửa email HV-B thành email HV-A → "Lưu thay đổi" | Không đổi; "Email này đã được dùng cho một tài khoản khác." | P2 |
| TC-HV-34 | BR-f01-p1-tai-khoan-hoc-vien-009 | HV-A đã gửi thông tin thành công ở TC-HV-17 (nếu không → SKIP) | Mở sửa HV-A, đổi email → `hmduc1203+qaTSa2@gmail.com` | Dưới ô email có "Đổi email sẽ huỷ mật khẩu tạm cũ và gửi thông tin đăng nhập mới tới email mới." Lưu → thành công, hoặc "Chưa gửi được email. Vui lòng thử lại sau." và email giữ nguyên email cũ | P2 |
| TC-HV-35 | BR-f02-ho-so-hoc-vien-022 | HV-B (Chờ kích hoạt) | Sửa Mục tiêu tập luyện `QA Tăng cơ` → "Lưu thay đổi" | Lưu được dù tài khoản Chờ kích hoạt | P2 |

### 7.4 Tài khoản đăng nhập (phía coach)

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-HV-36 | BR-f01-p1-tai-khoan-hoc-vien-025, -026 | HV-B chưa gửi | Xem thẻ "Tài khoản đăng nhập" | "Chưa gửi thông tin đăng nhập"; chân thẻ "Mật khẩu riêng do học viên quản lý. Coach chỉ gửi được link đặt lại mật khẩu qua email." Không chỗ nào hiện mật khẩu tạm | P1 |
| TC-HV-37 | BR-f01-p1-tai-khoan-hoc-vien-002 | HV-B còn thiếu mục bắt buộc | Bấm "Gửi thông tin đăng nhập" | Không gửi; "Còn N mục bắt buộc chưa điền." | P1 |
| TC-HV-38 | BR-f01-p1-tai-khoan-hoc-vien-026, -027 | HV-A đã gửi thành công | Xem thẻ "Tài khoản đăng nhập" | "Đã gửi lúc <giờ>, mật khẩu tạm còn hạn đến <giờ + 72h>"; lịch sử có "Gửi thông tin đăng nhập lần đầu."; nút header "Gửi lại thông tin đăng nhập" | P1 |
| TC-HV-39 | BR-f01-p1-tai-khoan-hoc-vien-005, -006, -027 | Như trên | "Gửi lại thông tin đăng nhập" | "Đã gửi lại thông tin đăng nhập." và lịch sử thêm "Gửi lại thông tin đăng nhập. Mật khẩu tạm cũ bị huỷ."; hoặc nếu Resend lỗi: "Chưa gửi được email. Vui lòng thử lại sau." và lịch sử **không** đổi | P2 |
| TC-HV-40 | BR-f01-p1-tai-khoan-hoc-vien-004, -005 | — | Đăng nhập học viên bằng mật khẩu tạm / hết hạn | **SKIP** — cần hộp thư và web học viên | P2 |

### 7.5 Trạng thái coaching

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-HV-41 | BR-f02-ho-so-hoc-vien-017 | HV-C "Đang coaching" | Mở hồ sơ HV-C, xem nút header | Có "Tạm dừng" và "Kết thúc"; **không** có "Tiếp tục coaching" | P1 |
| TC-HV-42 | BR-f02-ho-so-hoc-vien-018 | HV-C | "Tạm dừng" → khung "Tạm dừng", ô "Lý do" để trống (hoặc toàn dấu cách) → "Xác nhận" | "Cần nhập lý do đổi trạng thái coaching."; vẫn "Đang coaching" | P1 |
| TC-HV-43 | BR-f02-ho-so-hoc-vien-018 | Khung đang mở | Dán chuỗi 600 ký tự vào "Lý do" | Ô chỉ nhận tối đa 500 ký tự | P2 |
| TC-HV-44 | BR-f02-ho-so-hoc-vien-020, -022 | HV-C | "Tạm dừng" → Lý do `QA đi công tác` → "Xác nhận" | Badge "Tạm dừng"; nút thành "Tiếp tục coaching" + "Kết thúc"; "Lịch sử coaching" có "<giờ ngày> Đang coaching → Tạm dừng. QA đi công tác (<tên coach>)" | P1 |
| TC-HV-45 | BR-f02-ho-so-hoc-vien-019, -021 | HV-C Tạm dừng | "Tiếp tục coaching" → Lý do `QA về rồi` → "Xác nhận" | Badge "Đang coaching"; lịch sử 2 dòng, "Tạm dừng → Đang coaching" đứng đầu; không có nút sửa/xoá dòng lịch sử | P1 |
| TC-HV-46 | BR-f02-ho-so-hoc-vien-019, -025 | HV-C | "Kết thúc" → Lý do `QA hết gói` → "Xác nhận" | Badge "Đã kết thúc"; chỉ còn nút "Tiếp tục coaching"; Dashboard vẫn có "QA C TS" với "Đã kết thúc" (không bị xoá) | P1 |
| TC-HV-47 | BR-f02-ho-so-hoc-vien-019 | HV-C Đã kết thúc | "Tiếp tục coaching" → Lý do `QA mua gói mới` → "Xác nhận" | Badge "Đang coaching"; dữ liệu hồ sơ giữ nguyên. **Sau đó** "Kết thúc" lại (lý do `QA kết thúc test`) để dùng cho TC-GA-13 | P2 |
| TC-HV-48 | — | Khung lý do đang mở | Bấm "Huỷ" | Khung đóng, trạng thái và lịch sử không đổi | P2 |

### 7.6 Import Excel

Card "Import từ Excel": câu "Tải file .xlsx câu trả lời Google Form (tối đa 5 MB, 500 dòng). Hồ sơ được tạo ở Chờ kích hoạt, chưa gửi email.", nút "Chọn file .xlsx", chữ "Chưa chọn file", nút "Import". Kết quả: "Đã tạo X, bỏ qua Y" + bảng "Dòng / Email / Cột / Lý do".

> File trong repo (`docs/FORM hồ sơ excel để import.xlsx`) là biểu mẫu, không phải dữ liệu QA, và hồ sơ import **không xoá được** → không import file này lên staging. Các case cần chọn file là **SKIP**, trừ khi người giao việc cung cấp file chỉ gồm dòng có họ tên "QA …" **và** agent upload được file cục bộ.

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-HV-49 | — | Ở `/hoc-vien/moi` | Quan sát card "Import từ Excel" | Đúng câu hướng dẫn trên; "Chưa chọn file"; nút "Import" bị vô hiệu khi chưa chọn file | P2 |
| TC-HV-50 | BR-f02-import-excel-012, -028, -029, -034 | Có file QA hợp lệ 2 dòng | Chọn file → "Import" | "Đã tạo 2, bỏ qua 0"; 2 hồ sơ mới ở Dashboard, "Đang coaching" + "Chờ kích hoạt", thẻ tài khoản "Chưa gửi thông tin đăng nhập". Không có file → **SKIP** | P2 |
| TC-HV-51 | BR-f02-import-excel-025 | Sau TC-HV-50 | Import lại đúng file đó | "Đã tạo 0, bỏ qua 2"; bảng báo trùng email từng dòng. Không có file → **SKIP** | P2 |
| TC-HV-52 | BR-f02-import-excel-014 | Có file không phải .xlsx | Chọn → "Import" | "File phải là Excel .xlsx đọc được." Không có file → **SKIP** | P2 |

---

## 8. Thư viện bài tập (BT)

Màn `/thu-vien/bai-tap`: H1 "Thư viện bài tập", nút "Thêm bài mới", ô tìm (placeholder "Tìm theo tên bài, gõ xong bấm Enter"), hàng chip nhóm cơ ("Tất cả (n)", từng nhóm cơ, "Đã ẩn"), hàng chip "Dụng cụ" ("Tất cả" + từng dụng cụ), bảng "Bài tập / Nhóm cơ / Dụng cụ / Video mẫu" (ô video ghi "Xem video" hoặc "Thiếu video"). Bấm tên bài → panel chi tiết bên phải có "Sửa bài", "Ẩn bài"/"Bỏ ẩn", "Xoá bài".
Form `/thu-vien/bai-tap/moi` (H1 "Thêm bài mới") / `/:id/sua` (H1 "Sửa bài"): "Tên bài *", "Nhóm cơ *" (+ "+ Thêm nhóm cơ"), "Dụng cụ *" (+ "+ Thêm dụng cụ"), "Link video YouTube"; nhóm "Liều mặc định": "Sets", "Reps", "RIR", "Nghỉ" (giây); nhóm "Hướng dẫn": "Hướng dẫn kỹ thuật", "Lỗi hay gặp"; nút "Lưu bài", "Huỷ".

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-BT-01 | BR-f03-thu-vien-bai-tap-005 | Đã đăng nhập | Rail "Thư viện bài tập" → xem chip; bấm "Thêm bài mới" → mở dropdown "Nhóm cơ" và "Dụng cụ" | Nhóm cơ có ít nhất: Ngực, Vai, Tay sau, Tay trước, Lưng, Vai sau, Đùi trước, Đùi sau, Mông, Bắp chân, Bụng. Dụng cụ có ít nhất: Machine, Cable, Dumbbell, Barbell, Smith Machine, Kettlebell, Bodyweight | P1 |
| TC-BT-02 | — | Ở trang thư viện | Đọc dòng tóm tắt dưới tiêu đề | Dạng "N bài, M bài thiếu video mẫu." hoặc "N bài, bài nào cũng có video mẫu." (hoặc "0 bài.") | P2 |
| TC-BT-03 | BR-f03-thu-vien-bai-tap-002, -003, -004 | Form "Thêm bài mới" trống | Bấm "Lưu bài" | Không lưu; dưới ô: "Nhập tên bài.", "Chọn nhóm cơ.", "Chọn dụng cụ."; thông báo "Có ô chưa đúng. Sửa các ô được đánh dấu đỏ." | P1 |
| TC-BT-04 | BR-f03-thu-vien-bai-tap-002 | Form thêm | Dán chuỗi 120 ký tự vào "Tên bài" | Ô chỉ nhận 100 ký tự | P2 |
| TC-BT-05 | BR-f03-thu-vien-bai-tap-007 | Form thêm: Tên `QA Bench TS`, Nhóm cơ "Ngực", Dụng cụ "Barbell" | "Link video YouTube" = `https://vimeo.com/123` → "Lưu bài" | Không lưu; báo "Link video phải là link YouTube (youtube.com hoặc youtu.be)." | P1 |
| TC-BT-06 | BR-f03-thu-vien-bai-tap-009 | Như trên, xoá link | Sets `11` → "Lưu bài"; rồi Sets `2,5` | `11` → "Sets phải từ 1 đến 10." ; `2,5` → dưới ô "Nhập một số nguyên, VD: 3." | P1 |
| TC-BT-07 | BR-f03-thu-vien-bai-tap-010 | Sets trống | Reps `12-8` → lưu; rồi Reps `0` → lưu; rồi Reps `abc` | `12-8`, `0` → "Reps phải là một số hoặc khoảng thấp–cao trong 1–100, số thấp không lớn hơn số cao."; `abc` → "Nhập một số hoặc khoảng, VD: 10–12." | P1 |
| TC-BT-08 | BR-f03-thu-vien-bai-tap-011 | Reps trống | RIR `6` → lưu; RIR `3-1` → lưu | Cả hai: "RIR phải là một số hoặc khoảng thấp–cao trong 0–5, số thấp không lớn hơn số cao." | P2 |
| TC-BT-09 | BR-f03-thu-vien-bai-tap-012 | RIR trống | Nghỉ `10` → lưu; Nghỉ `601` → lưu | Cả hai: "Thời gian nghỉ phải từ 15 đến 600 giây." | P2 |
| TC-BT-10 | BR-f03-thu-vien-bai-tap-013, -014 | Form thêm | Dán 2100 ký tự vào "Hướng dẫn kỹ thuật" và "Lỗi hay gặp" | Mỗi ô chỉ nhận 2000 ký tự | P2 |
| TC-BT-11 | BR-f03-thu-vien-bai-tap-007, -009..-012 | Form thêm sạch | Tên `QA Bench TS`, Nhóm cơ "Ngực", Dụng cụ "Barbell", Link `https://youtu.be/dQw4w9WgXcQ`, Sets `3`, Reps `8-10`, RIR `1-2`, Nghỉ `120`, Hướng dẫn kỹ thuật `QA giữ vai`, Lỗi hay gặp `QA nảy ngực` → "Lưu bài" | Về `/thu-vien/bai-tap?bai=<id>`, bài được chọn sẵn; panel: tên, khung video nhúng + link "Mở trên YouTube", liều Sets "3", Reps "8–10", RIR "1–2", Nghỉ "120s", 2 mục "Hướng dẫn kỹ thuật"/"Lỗi hay gặp"; cột Video mẫu "Xem video" | P1 |
| TC-BT-12 | BR-f03-thu-vien-bai-tap-008 | — | Thêm `QA Row TS`, Nhóm cơ "Lưng", Dụng cụ "Cable", không link, không liều → "Lưu bài" | Lưu được; bảng ghi "Thiếu video"; panel "Chưa có video. Thêm link để học viên xem.", "Chưa có liều mặc định.", "Chưa có hướng dẫn kỹ thuật và lỗi hay gặp cho bài này. Bấm Sửa bài để thêm." | P1 |
| TC-BT-13 | BR-f03-thu-vien-bai-tap-001 | BT-1 có (Barbell) | Thêm bài tên ` qa   bench ts ` (chữ thường, thừa khoảng trắng; thay `ts` bằng giá trị TS), Nhóm cơ "Ngực", Dụng cụ "Barbell" → "Lưu bài" | Không lưu; "Đã có bài cùng tên và dụng cụ." | P1 |
| TC-BT-14 | BR-f03-thu-vien-bai-tap-001 | BT-1 có | Thêm `QA Bench TS`, Nhóm cơ "Ngực", Dụng cụ "Dumbbell" → "Lưu bài" | Lưu được (khác dụng cụ); thư viện có 2 dòng "QA Bench TS" (Barbell, Dumbbell) | P2 |
| TC-BT-15 | BR-f03-thu-vien-bai-tap-006 | Form thêm | Bấm "+ Thêm nhóm cơ" → nhập `ngực` → "Thêm" | Báo "Đã có mục cùng tên."; không thêm mục | P2 |
| TC-BT-16 | BR-f03-thu-vien-bai-tap-006 | Form thêm | "+ Thêm dụng cụ" → để trống → "Thêm" | "Nhập tên mục." | P2 |
| TC-BT-17 | BR-f03-thu-vien-bai-tap-006 | Chỉ chạy khi người giao việc cho phép tạo danh mục vĩnh viễn (danh mục không xoá được qua UI); mặc định **SKIP** | "+ Thêm dụng cụ" → `QA Band TS` → "Thêm" | Dụng cụ mới được chọn sẵn trong dropdown và dùng được để lưu bài | P2 |
| TC-BT-18 | BR-f03-thu-vien-bai-tap-018 | BT-1, BT-2 có | Ô tìm gõ `qa bench` (thường, không dấu) → Enter | Bảng chỉ còn các dòng "QA Bench TS"; dòng tóm tắt thêm "Đang hiện N bài." | P1 |
| TC-BT-19 | BR-f03-thu-vien-bai-tap-018 | — | Tìm `zzzqa` → Enter | "Không tìm thấy bài phù hợp." | P2 |
| TC-BT-20 | BR-f03-thu-vien-bai-tap-019 | Xoá ô tìm | Bấm chip nhóm cơ "Ngực" rồi chip dụng cụ "Barbell"; sau đó gõ tìm `qa` → Enter | Chỉ còn bài thoả **cả** Ngực + Barbell (+ tên chứa "qa"): có "QA Bench TS" Barbell, không có bản Dumbbell, không có "QA Row TS" | P1 |
| TC-BT-21 | BR-f03-thu-vien-bai-tap-015, -016 | Bỏ lọc (chip "Tất cả" ở cả hai hàng, xoá tìm) | Bấm "QA Row TS" → "Ẩn bài" | Thông báo `Đã ẩn bài "QA Row TS". Xem lại ở mục Đã ẩn.`; bài biến mất khỏi danh sách "Tất cả"; tìm `qa row` cũng không ra | P1 |
| TC-BT-22 | BR-f03-thu-vien-bai-tap-016 | Sau TC-BT-21 | Bấm chip "Đã ẩn" | Thấy "QA Row TS"; panel có badge "Đã ẩn", nút "Bỏ ẩn" | P1 |
| TC-BT-23 | BR-f03-thu-vien-bai-tap-001 | BT-2 đang ẩn | Thêm bài mới `QA Row TS`, "Lưng", "Cable" → "Lưu bài" | Không lưu; "Đã có bài cùng tên và dụng cụ. Bài đó đang ẩn." kèm nút "Bỏ ẩn bài đó". Bấm nút → về thư viện, bài được bỏ ẩn và chọn sẵn | P2 |
| TC-BT-24 | BR-f03-thu-vien-bai-tap-015 | BT-2 đang ẩn (nếu TC-BT-23 đã bỏ ẩn thì ẩn lại) | Ở "Đã ẩn", chọn bài → "Bỏ ẩn" | `Đã bỏ ẩn bài "QA Row TS".`; bài trở lại danh sách "Tất cả" | P1 |
| TC-BT-25 | BR-f03-thu-vien-bai-tap-020 | BT-1 | Bấm "Sửa bài" → `/thu-vien/bai-tap/<id>/sua` (H1 "Sửa bài") → Sets `4` → "Lưu bài" | Về thư viện, panel Sets "4" | P1 |
| TC-BT-26 | BR-f03-thu-vien-bai-tap-020 | BT-1 | Mở trang sửa BT-1 ở 2 tab. Tab 1: Reps `6-8` → "Lưu bài". Tab 2: Reps `10-12` → "Lưu bài" | Tab 2: "Bài vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất." + nút "Tải lại"; bài giữ Reps "6–8" | P1 |
| TC-BT-27 | — | Trang sửa BT-1 | Bấm "Huỷ" | Về thư viện, BT-1 vẫn được chọn, không đổi gì | P2 |
| TC-BT-28 | BR-f03-thu-vien-bai-tap-017 | Bài `QA Bench TS` **Dumbbell** (TC-BT-14) chưa dùng trong giáo án | Chọn bài → "Xoá bài" → hộp xác nhận `Xoá bài "QA Bench TS" (Dumbbell) khỏi thư viện? Không hoàn tác được.` → OK | `Đã xoá bài "QA Bench TS".`; bài biến mất. Thêm lại đúng cặp tên + Dumbbell → lưu được (cặp được dùng lại), rồi xoá lại | P1 |
| TC-BT-29 | — | — | Chọn một bài QA → "Xoá bài" → bấm Cancel ở hộp xác nhận | Bài vẫn còn | P2 |

---

## 9. Thư viện thực phẩm (TP)

Màn `/thu-vien/thuc-pham`: H1 "Thư viện thực phẩm", nút "Thêm thực phẩm", ô tìm (placeholder "Tìm theo tên thực phẩm, gõ xong bấm Enter"), chip nhóm ("Tất cả (n)", Đạm, Tinh bột, Chất béo, Trái cây, Rau, Khác, "Đã ẩn"), bảng "Thực phẩm / Nhóm / Tính trên / kcal / Carb / Fat / Pro" + nút dòng "Sửa", "Ẩn"/"Bỏ ẩn", "Xoá".
Form `/thu-vien/thuc-pham/moi` (H1 "Thêm thực phẩm") / `/:id/sua` (H1 "Sửa thực phẩm"): "Tên thực phẩm *", "Nhóm *", "Đơn vị tính *"; nhóm "Dinh dưỡng trên 100g" / "Dinh dưỡng trên 1 quả"… với ô "kcal", "Carb (g)", "Fat (g)", "Protein (g)" và gợi ý "Để trống cả 4 ô nếu là gia vị không tính macro."; nút "Lưu thực phẩm", "Huỷ".

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-TP-01 | BR-f04-thu-vien-thuc-pham-003, -004 | Đã đăng nhập | Rail "Thư viện thực phẩm" → "Thêm thực phẩm" → mở dropdown "Nhóm" và "Đơn vị tính" | Nhóm đúng 6: Đạm, Tinh bột, Chất béo, Trái cây, Rau, Khác. Đơn vị đúng 5: gram, quả, scoop, muỗng, thìa | P1 |
| TC-TP-02 | BR-f04-thu-vien-thuc-pham-001, -003, -004 | Form trống | "Lưu thực phẩm" | Dưới ô: "Nhập tên thực phẩm.", "Chọn nhóm.", "Chọn đơn vị tính."; thông báo "Có ô chưa đúng. Sửa các ô được đánh dấu đỏ." | P1 |
| TC-TP-03 | BR-f04-thu-vien-thuc-pham-001 | Form | Tên chỉ dấu cách, Nhóm "Đạm", Đơn vị "gram" → lưu; dán 120 ký tự vào tên | Lần 1: "Nhập tên thực phẩm."; ô tên chỉ nhận 100 ký tự | P2 |
| TC-TP-04 | BR-f04-thu-vien-thuc-pham-005 | Form | Chọn Đơn vị "gram" rồi đổi sang "quả" | Tiêu đề nhóm dinh dưỡng đổi "Dinh dưỡng trên 100g" → "Dinh dưỡng trên 1 quả" | P1 |
| TC-TP-05 | BR-f04-thu-vien-thuc-pham-007 | Tên `QA Ức gà TS`, "Đạm", "gram" | Chỉ nhập kcal `120`, để trống 3 ô còn lại → lưu | Không lưu; "Nhập đủ cả 4 số liệu hoặc để trống cả 4." (hoặc câu server "Nhập đủ cả 4 số kcal, Carb, Fat, Protein hoặc để trống cả 4.") | P1 |
| TC-TP-06 | BR-f04-thu-vien-thuc-pham-006 | Như trên | Fat `-1` (3 ô khác có số) → lưu; rồi Fat `2,555` → lưu; rồi Fat `abc` | `-1` → "Số liệu không được âm."; `2,555` → "Tối đa 2 chữ số thập phân."; `abc` → "Nhập một số, VD: 2,6." | P1 |
| TC-TP-07 | BR-f04-thu-vien-thuc-pham-005, -006, -012 | Như trên | kcal `120`, Carb `0`, Fat `2,6`, Protein `22,5` → "Lưu thực phẩm" | Về thư viện; dòng "QA Ức gà TS", Nhóm "Đạm", Tính trên "100g", kcal 120, Carb 0, Fat 2,6, Pro 22,5 (dấu phẩy thập phân). kcal giữ nguyên 120 dù 4×0+9×2,6+4×22,5 = 113,4 | P1 |
| TC-TP-08 | BR-f04-thu-vien-thuc-pham-005 | — | Thêm `QA Trứng TS`, "Đạm", "quả", kcal `70`, Carb `0,5`, Fat `5`, Protein `6` → lưu | Dòng mới, Tính trên "1 quả" | P1 |
| TC-TP-09 | BR-f04-thu-vien-thuc-pham-007 | — | Thêm `QA Muối TS`, "Khác", "thìa", để trống cả 4 ô → lưu | Lưu được; các cột số hiện "—" | P2 |
| TC-TP-10 | BR-f04-thu-vien-thuc-pham-006 | — | Thêm `QA Lớn TS`, "Khác", "gram", kcal `99999`, Carb `0`, Fat `0`, Protein `0` → lưu | Lưu được (không có giới hạn tối đa hợp lý) hoặc nếu báo "Số liệu dinh dưỡng quá lớn." → ghi chú | P2 |
| TC-TP-11 | BR-f04-thu-vien-thuc-pham-002 | TP-1 có | Thêm ` qa uc ga TS ` (không dấu, thường, thừa khoảng trắng), "Đạm", đơn vị "quả" (khác TP-1) → lưu | Không lưu; "Đã có thực phẩm cùng tên." (trùng tên bất kể đơn vị) | P1 |
| TC-TP-12 | BR-f04-thu-vien-thuc-pham-010 | TP-1, TP-2 có | Tìm `qa uc ga` → Enter | Chỉ dòng "QA Ức gà TS"; tóm tắt "N thực phẩm. Đang hiện 1 thực phẩm." | P1 |
| TC-TP-13 | BR-f04-thu-vien-thuc-pham-011 | Xoá tìm | Chip "Khác" rồi tìm `qa` → Enter | Chỉ thực phẩm QA thuộc nhóm Khác (`QA Muối TS`, `QA Lớn TS`), không có TP-1/TP-2 | P1 |
| TC-TP-14 | BR-f04-thu-vien-thuc-pham-010 | — | Tìm `zzzqa` → Enter | "Không tìm thấy thực phẩm phù hợp." | P2 |
| TC-TP-15 | BR-f04-thu-vien-thuc-pham-008 | Bỏ lọc | Dòng `QA Muối TS` → "Ẩn" | `Đã ẩn thực phẩm "QA Muối TS". Xem lại ở mục Đã ẩn.`; dòng biến mất khỏi "Tất cả" và khỏi kết quả tìm `qa muoi` | P1 |
| TC-TP-16 | BR-f04-thu-vien-thuc-pham-008 | Sau TC-TP-15 | Chip "Đã ẩn" | Thấy `QA Muối TS` có badge "Đã ẩn", nút "Bỏ ẩn" | P1 |
| TC-TP-17 | BR-f04-thu-vien-thuc-pham-002 | `QA Muối TS` đang ẩn | Thêm thực phẩm `QA Muối TS`, "Khác", "gram" → lưu | "Đã có thực phẩm cùng tên. Thực phẩm đó đang ẩn." + nút "Bỏ ẩn thực phẩm đó" → bấm: thực phẩm được bỏ ẩn | P2 |
| TC-TP-18 | BR-f04-thu-vien-thuc-pham-008 | Có thực phẩm QA đang ẩn (ẩn lại nếu cần) | "Đã ẩn" → "Bỏ ẩn" | `Đã bỏ ẩn thực phẩm "QA Muối TS".`; về lại "Tất cả" | P2 |
| TC-TP-19 | BR-f04-thu-vien-thuc-pham-014 | TP-2 | "Sửa" TP-2 ở 2 tab. Tab 1: kcal `72` → lưu. Tab 2: kcal `75` → lưu | Tab 2: "Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất." + "Tải lại"; giữ 72 | P1 |
| TC-TP-20 | — | TP-2 | "Sửa" → đổi Protein `6,5` → "Lưu thực phẩm" | Về thư viện, Pro 6,5 | P2 |
| TC-TP-21 | BR-f04-thu-vien-thuc-pham-009 | Thêm `QA Xoá TS` ("Khác", "gram", trống số) chưa dùng | "Xoá" → hộp xác nhận `Xoá thực phẩm "QA Xoá TS" khỏi thư viện? Không hoàn tác được.` → OK | `Đã xoá thực phẩm "QA Xoá TS".`; dòng biến mất | P1 |

---

## 10. Giáo án — danh sách phase (GA)

Màn `/hoc-vien/:id/giao-an` (mở từ nút "Giáo án" ở hồ sơ hoặc mục "Giáo án" trong khối rail "Đang xem học viên"): H1 "Giáo án", "Giáo án của <tên>.", nút "Tạo phase mới". Form "Phase mới": "Tên phase", "Ngày bắt đầu" (mặc định hôm nay), "Số tuần của phase" (1–52 "tuần"), "Số buổi tập mỗi tuần" (1–7 "buổi"), nút "Tạo phase", "Huỷ". Mỗi phase: tên (link), "dd/MM–dd/MM · N tuần" (dạng khoảng ngày), badge trạng thái ("Nháp"…), nút "Xoá phase" (chỉ phase Nháp).

> Chỉ có phase **Nháp** trên UI hiện tại (chưa có Phát hành). Các BR cần phase "Đã lên lịch"/"Đang chạy" (BR-f05a-phase-buoi-tap-008) **không** dựng được qua UI → SKIP.

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-GA-01 | — | HV-A, chưa có phase | Hồ sơ HV-A → nút "Giáo án" | URL `/hoc-vien/<id>/giao-an`; H1 "Giáo án"; "Giáo án của QA A TS."; "Chưa có phase nào. Bấm Tạo phase mới để bắt đầu."; rail "Đang xem học viên" có mục "Giáo án" đang chọn | P1 |
| TC-GA-02 | BR-f05a-phase-buoi-tap-003 | Như trên | "Tạo phase mới" → để trống "Tên phase" → "Tạo phase" | Không tạo; "Nhập tên phase." | P1 |
| TC-GA-03 | BR-f05a-phase-buoi-tap-004 | Form Phase mới | Tên `QA Phase lỗi TS`, xoá "Ngày bắt đầu" → "Tạo phase" | Không tạo; "Chọn ngày bắt đầu phase." | P1 |
| TC-GA-04 | BR-f05a-phase-buoi-tap-003 | Form | Dán 120 ký tự vào "Tên phase" | Ô chỉ nhận 100 ký tự | P2 |
| TC-GA-05 | BR-f05a-phase-buoi-tap-005, -012 | Form | Mở dropdown "Số tuần của phase" và "Số buổi tập mỗi tuần" | Số tuần từ "1 tuần" đến "52 tuần"; số buổi "1 buổi" … "7 buổi" (không chọn được ngoài khoảng) | P2 |
| TC-GA-06 | BR-f05a-phase-buoi-tap-001, -002 | Form | Tên `QA Phase 1 TS`, Ngày bắt đầu = hôm nay, "8 tuần", "4 buổi" → "Tạo phase" | Chuyển tới `/hoc-vien/<id>/giao-an/<phaseId>`, H1 "Soạn QA Phase 1 TS", badge "Nháp" | P1 |
| TC-GA-07 | BR-f05a-phase-buoi-tap-007 | Sau TC-GA-06 | Quay lại "Giáo án" | Dòng "QA Phase 1 TS" có khoảng ngày từ hôm nay đến hôm nay + 55 ngày, "· 8 tuần", badge "Nháp" | P1 |
| TC-GA-08 | BR-f05a-phase-buoi-tap-002, -004, -009 | Có PH-1 | "Tạo phase mới": `QA Phase 2 TS`, Ngày bắt đầu = **cùng ngày** PH-1 trừ 30 ngày (quá khứ), "4 tuần", "3 buổi" → "Tạo phase" | Tạo được (ngày quá khứ được phép, 2 phase Nháp chồng ngày được phép); danh sách có 2 phase Nháp | P1 |
| TC-GA-09 | — | Form đang mở | Bấm "Huỷ" | Form đóng, không tạo phase | P2 |
| TC-GA-10 | BR-f05a-phase-buoi-tap-030 | Có `QA Phase 2 TS` | "Xoá phase" ở dòng đó → hộp xác nhận `Xoá phase nháp "QA Phase 2 TS"? Không hoàn tác được.` → OK | "Đã xoá phase QA Phase 2 TS."; dòng biến mất | P1 |
| TC-GA-11 | — | Như trên | "Xoá phase" → Cancel | Phase còn nguyên | P2 |
| TC-GA-12 | BR-f05a-phase-buoi-tap-031 | HV-B đổi sang "Tạm dừng" (lý do `QA test phase`) | Mở Giáo án HV-B → tạo `QA Phase B TS` (1 tuần, 1 buổi) | Tạo được (học viên Tạm dừng vẫn chuẩn bị được phase). Sau đó đổi HV-B về "Tiếp tục coaching" | P2 |
| TC-GA-13 | BR-f05a-phase-buoi-tap-031 | HV-C "Đã kết thúc" (TC-HV-46/47) | Mở `/hoc-vien/<id HV-C>/giao-an` | Thông báo "Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase."; **không** có nút "Tạo phase mới"; rỗng ghi "Chưa có phase nào." | P1 |
| TC-GA-14 | BR-f05a-phase-buoi-tap-031 | HV-C có phase nháp: trước khi kết thúc, "Tiếp tục coaching" HV-C, tạo `QA Phase C TS`, rồi "Kết thúc" lại | Mở Giáo án HV-C → mở `QA Phase C TS` | Không có nút "Xoá phase"; trong màn soạn có cùng thông báo kết thúc, nút "Lưu nháp" bị vô hiệu, các ô bị khoá, không có "Xoá buổi"/"+ Thêm buổi" | P2 |
| TC-GA-15 | BR-f05a-phase-buoi-tap-008 | Cần phase Đã lên lịch/Đang chạy | — | **SKIP** — chưa có chức năng phát hành trên UI | P2 |

---

## 11. Soạn phase — tab "Tổng quan phase" (SP)

Màn `/hoc-vien/:id/giao-an/:phaseId`: crumbs "<tên học viên> / Giáo án / Soạn <tên phase>", H1 "Soạn <tên phase>", dòng phụ "Giáo án của <tên>." (sau khi lưu: "Đã lưu nháp lúc HH:mm."), badge "Nháp", nút "Lưu nháp". 4 tab: "Tổng quan phase", "Lịch và buổi tập", "Dinh dưỡng", "Check-in và chỉ tiêu".

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-SP-01 | — | PH-1 | Mở PH-1, tab "Tổng quan phase" | Ô "Tên phase" = `QA Phase 1 TS`, "Ngày bắt đầu" = hôm nay, "Thời lượng" = "8 tuần", "Mục tiêu phase" trống | P1 |
| TC-SP-02 | BR-f05a-phase-buoi-tap-010 | PH-1 | "Mục tiêu phase" = `QA giảm 2 kg, giữ sức mạnh` → "Lưu nháp" | Dòng phụ "Đã lưu nháp lúc HH:mm."; tải lại trang (F5) → mục tiêu còn | P1 |
| TC-SP-03 | BR-f05a-phase-buoi-tap-010 | PH-1 | Dán 250 ký tự vào "Mục tiêu phase" | Ô chỉ nhận 200 ký tự | P2 |
| TC-SP-04 | BR-f05a-phase-buoi-tap-003 | PH-1 | Xoá hết "Tên phase" → "Lưu nháp" | Không lưu; thông báo "Nhập tên phase." | P1 |
| TC-SP-05 | BR-f05a-phase-buoi-tap-007 | PH-1, khôi phục tên | Đổi "Thời lượng" = "4 tuần" → sang tab "Lịch và buổi tập" | Card "Thiết lập phase" hiện "dd/MM đến dd/MM, 4 tuần, 4 buổi mỗi tuần" với ngày kết thúc = bắt đầu + 27 ngày. Đổi lại "8 tuần" → "Lưu nháp" | P1 |
| TC-SP-06 | BR-f05a-phase-buoi-tap-029 | PH-1 | Mở PH-1 ở 2 tab. Tab 1: sửa Mục tiêu `QA tab1` → "Lưu nháp". Tab 2: sửa Mục tiêu `QA tab2` → "Lưu nháp" | Tab 2: "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất." + "Tải lại"; bấm "Tải lại" → Mục tiêu `QA tab1` | P1 |
| TC-SP-07 | BR-f05a-phase-buoi-tap-004 | PH-1 | Xoá "Ngày bắt đầu" → "Lưu nháp" | Không lưu; "Chọn ngày bắt đầu phase." Khôi phục ngày hôm nay | P2 |

---

## 12. Soạn phase — tab "Lịch và buổi tập" (LB) & màn "Thêm buổi" (TB)

Tab "Lịch và buổi tập": card "Thiết lập phase" ("Số tuần của phase", "Số buổi tập mỗi tuần", "Ghi chú lịch tuần", khối "Xếp buổi vào ngày" gồm 7 ô Thứ 2…Chủ nhật, mỗi ô dropdown "OFF"/"Buổi n…"; dòng "Chưa xếp ngày cho: …" nếu có). Card buổi: tab chip "Buổi 1: PUSH"…, tiêu đề buổi, nút "Xoá buổi", "Tên buổi", "Kiểu buổi" ("Chọn kiểu buổi"/PUSH…), "Nhóm cơ"; bảng "# / Bài tập / Sets / Reps / RIR / RPE / Nghỉ / Ghi chú" + nút ↑ ↓ ✕; nút "+ Thêm bài", link "+ Thêm buổi", gợi ý "Chọn RIR thì RPE tự nhảy theo (RIR + RPE = 10), và ngược lại." Phase chưa có buổi: "Phase chưa có buổi tập."
Màn `/…/them-buoi`: H1 "Thêm buổi vào lịch tuần", "Tên buổi", "Thời lượng dự kiến" ("Khoảng 60 phút"/45/75), "Ngày trong tuần" (T2…CN, ghi tên buổi hoặc "Nghỉ"), "Nhóm cơ chính" (chip), "Bài tập trong buổi" ("Chọn từ thư viện" → dropdown + "Thêm vào buổi"), "Ghi chú cho học viên", cột phải "Lịch tuần sau khi thêm", nút "Thêm buổi vào lịch", "Huỷ".

### 12.1 Thêm buổi

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-TB-01 | — | PH-1 chưa có buổi | Tab "Lịch và buổi tập" | "Phase chưa có buổi tập." + link "+ Thêm buổi"; dòng card "dd/MM đến dd/MM, 8 tuần, 4 buổi mỗi tuần" | P1 |
| TC-TB-02 | BR-f05a-phase-buoi-tap-017 | PH-1 | "+ Thêm buổi" → để trống "Tên buổi" → "Thêm buổi vào lịch" | Không thêm; dưới ô "Nhập tên buổi." | P1 |
| TC-TB-03 | BR-f05a-phase-buoi-tap-016 | Màn Thêm buổi | Không chọn ngày | Câu dưới ngày: "Chưa chọn ngày. Buổi mới sẽ nằm ở mục chưa xếp ngày." Bấm 1 ngày đang "Nghỉ" (vd. T2) → "Ngày đang nghỉ, có thể thêm buổi."; bấm lại T2 → bỏ chọn, câu "Chưa chọn ngày…" | P2 |
| TC-TB-04 | BR-f05a-phase-buoi-tap-020, -034 | BT-1 hiện, BT-2 hiện | "Chọn từ thư viện" → dropdown "Bài tập từ thư viện": tìm BT-1 (trong nhóm "Ngực") → "Thêm vào buổi"; thêm tiếp BT-2 | Danh sách bài: "1 QA Bench TS" kèm liều theo thư viện (vd. "4 × 6–8" nếu TC-BT-25/26 đã đổi Sets 4, Reps 6–8), "2 QA Row TS" kèm "3 × 8–10" (mặc định vì BT-2 không có liều) | P1 |
| TC-TB-05 | — | Như trên | Bấm "✕" (Bỏ QA Row TS) | Bài bị bỏ khỏi danh sách | P2 |
| TC-TB-06 | BR-f05a-phase-buoi-tap-013 | Như trên | Tên `QA Push A`, "Khoảng 60 phút", ngày T2, chip "Ngực", ghi chú `QA khởi động kỹ` → "Thêm buổi vào lịch" | "Đã thêm buổi QA Push A vào thứ Hai." + link "Quay lại soạn giáo án"; cột "Lịch tuần sau khi thêm" có T2 = QA Push A | P1 |
| TC-TB-07 | BR-f05a-phase-buoi-tap-014 | Đã có QA Push A ở T2 | Bấm "Quay lại soạn giáo án" → "+ Thêm buổi" → Tên `QA Pull A`, chọn T2 | Câu cảnh báo "Ngày này đã có QA Push A. Thêm buổi sẽ đưa QA Push A về mục chưa xếp ngày."; cột phải T2 tag "Thay QA Push A". Đổi sang T4 → "Ngày đang nghỉ, có thể thêm buổi." → "Thêm buổi vào lịch" → "Đã thêm buổi QA Pull A vào thứ Tư." | P1 |
| TC-TB-08 | BR-f05a-phase-buoi-tap-016 | — | Thêm buổi `QA Legs A`, **không** chọn ngày, không bài → "Thêm buổi vào lịch" | "Đã thêm buổi QA Legs A, chưa xếp ngày." | P1 |
| TC-TB-09 | — | Màn Thêm buổi, gõ tên `QA bỏ dở` | Bấm "Huỷ" (hoặc crumbs "Soạn …") | Hộp xác nhận "Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?" → Cancel: ở lại; OK: về màn soạn, không có buổi "QA bỏ dở" | P2 |

### 12.2 Lịch tuần & buổi trong màn soạn

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-LB-01 | BR-f05a-phase-buoi-tap-013, -016 | PH-1 có 3 buổi (TC-TB-06..08) | Mở tab "Lịch và buổi tập" | Ô Thứ 2 = buổi QA Push A, Thứ 4 = QA Pull A, ngày khác "OFF"; dòng "Chưa xếp ngày cho: Buổi 3 (Chưa chọn)"; 3 chip buổi | P1 |
| TC-LB-02 | BR-f05a-phase-buoi-tap-015 | Như trên | Ô "Thứ 6" chọn buổi QA Push A (Buổi 1) | Thứ 6 = QA Push A, Thứ 2 tự về "OFF" (một buổi chỉ ở một thứ) | P1 |
| TC-LB-03 | BR-f05a-phase-buoi-tap-014 | Như trên | Ô "Thứ 6" chọn buổi QA Pull A | Thứ 6 = QA Pull A; Thứ 4 về "OFF" và QA Push A về "Chưa xếp ngày cho: …" (một thứ chỉ một buổi). Sau đó xếp: Push A→Thứ 2, Pull A→Thứ 4, Legs A→Thứ 6 | P1 |
| TC-LB-04 | BR-f05a-phase-buoi-tap-011 | — | "Ghi chú lịch tuần" = `QA nghỉ Thứ 3, Thứ 5` → "Lưu nháp" → F5 | Ghi chú còn. Dán 2100 ký tự → ô chỉ nhận 2000 | P2 |
| TC-LB-05 | BR-f05a-phase-buoi-tap-012, -016 | "Số buổi tập mỗi tuần" = 4 buổi, chỉ 3 buổi đã xếp | "Lưu nháp" | Lưu được ("Đã lưu nháp lúc HH:mm.") dù số buổi đã xếp (3) khác số buổi mỗi tuần (4) | P1 |
| TC-LB-06 | BR-f05a-phase-buoi-tap-018 | Chọn chip "Buổi 3…" (QA Legs A) | Mở "Kiểu buổi" | Có "Chọn kiểu buổi" + đúng 13 kiểu: PUSH, PULL, LEGS, UPPER, LOWER, FULL BODY, POS, ANT, ARMS, CHEST + BACK, SHOULDERS + ARMS, GLUTES, QUADS. Chọn LEGS → ô "Nhóm cơ" gợi ý "Đùi trước + Đùi sau + Mông + Bắp chân" (nếu đang trống); chip đổi "Buổi 3: LEGS" | P1 |
| TC-LB-07 | BR-f05a-phase-buoi-tap-017 | Buổi QA Legs A | Xoá hết "Tên buổi" → "Lưu nháp" | Không lưu; thông báo "Nhập tên buổi." Khôi phục tên | P1 |
| TC-LB-08 | BR-f05a-phase-buoi-tap-034 | Buổi QA Legs A (chưa bài) | "Buổi này chưa có bài. Bấm Thêm bài để bắt đầu." → "+ Thêm bài" → dòng A, dropdown "Chọn bài tập" → chọn BT-2 | Dòng A = QA Row TS, liều mặc định Sets 3, Reps 8–10, RIR 1–2, RPE 8–9, Nghỉ 120s | P1 |
| TC-LB-09 | BR-f05a-phase-buoi-tap-016 | Có dòng chưa chọn bài | "+ Thêm bài" (dòng B để "Chọn bài tập") → "Lưu nháp" | Không lưu; "Chọn bài tập cho mọi dòng của Buổi 3 trước khi lưu." | P1 |
| TC-LB-10 | BR-f05a-phase-buoi-tap-021 | Dòng B trống | Dòng B chọn BT-2 (lần 2), Sets 4, Reps "12–15" | 2 dòng cùng "QA Row TS" với liều khác nhau; lưu được | P1 |
| TC-LB-11 | BR-f05a-phase-buoi-tap-023, -024, -025, -027 | Dòng A | Mở dropdown Sets, Reps, RIR, Nghỉ | Sets: 1–6. Reps: 5–6, 6–8, 8–10, 8–12, 10–12, 12–15, 15–20, 20–30, AMRAP. RIR: 0, 1, 2, 3, 4, 0–1, 1–2, 2–3. Nghỉ: 45, 60, 90, 120, 150, 180, 240 (giây) | P2 |
| TC-LB-12 | BR-f05a-phase-buoi-tap-026 | Dòng A | RIR chọn "2" → xem RPE; rồi RPE chọn "9–10" → xem RIR | RIR 2 → RPE tự thành "8"; RPE 9–10 → RIR tự thành "0–1" | P1 |
| TC-LB-13 | BR-f05a-phase-buoi-tap-028 | Dòng A | Ghi chú (placeholder "Viết ghi chú") = `QA siết core`; dán 600 ký tự vào ghi chú dòng B | Dòng A lưu ghi chú; ô dòng B chỉ nhận 500 ký tự | P2 |
| TC-LB-14 | BR-f05a-phase-buoi-tap-022 | 2 dòng A, B | Dòng B bấm "↑" (Đưa bài lên) → "Lưu nháp" → F5 | Thứ tự đảo, giữ sau khi tải lại. Nút "↑" dòng đầu và "↓" dòng cuối bị vô hiệu | P1 |
| TC-LB-15 | — | 2 dòng | Bấm "✕" (Xoá bài) ở 1 dòng → "Lưu nháp" | Còn 1 dòng | P2 |
| TC-LB-16 | BR-f05a-phase-buoi-tap-020 | BT-2 đang **ẩn** (ẩn tạm trong thư viện) | Mở PH-1, buổi QA Push A → "+ Thêm bài" → mở dropdown bài | Không có "QA Row TS" trong danh sách chọn. (Bài đã có sẵn ở buổi QA Legs A vẫn hiển thị, xem TC-LB-18). Sau đó bỏ ẩn BT-2 | P1 |
| TC-LB-17 | BR-f05a-phase-buoi-tap-032, BR-f03-thu-vien-bai-tap-021 | BT-1 có trong buổi QA Push A (TC-TB-04) | Vào thư viện sửa BT-1: tên `QA Bench sửa TS` → lưu. Quay lại PH-1, buổi QA Push A | Dòng bài vẫn ghi tên cũ "QA Bench TS" (bản chụp lúc thêm), không đổi theo thư viện | P1 |
| TC-LB-18 | BR-f05a-phase-buoi-tap-032 | BT-2 có trong buổi QA Legs A | Ẩn BT-2 trong thư viện → mở PH-1, buổi QA Legs A | Bài "QA Row TS" vẫn ở buổi (nằm trong nhóm "Khác" của dropdown dòng đó). Sau đó bỏ ẩn BT-2 | P2 |
| TC-LB-19 | BR-f05a-phase-buoi-tap-033, BR-f03-thu-vien-bai-tap-017 | BT-1 nằm trong PH-1 (Nháp) | Thư viện bài tập → chọn BT-1 → "Xoá bài" → OK | Không xoá; "Bài đang có trong giáo án, chỉ ẩn được." | P1 |
| TC-LB-20 | BR-f05a-phase-buoi-tap-019 | PH-1, buổi QA Legs A ở Thứ 6 | Chọn chip buổi đó → "Xoá buổi" → hộp xác nhận "Xoá Buổi 3: LEGS? Các bài trong buổi cũng bị xoá." (tên theo tiêu đề buổi) → OK → "Lưu nháp" | Buổi biến mất cùng bài; ô Thứ 6 về "OFF" | P1 |
| TC-LB-21 | — | — | Tab chip buổi: bấm "Buổi 2…" | Card hiển thị đúng buổi QA Pull A | P2 |

---

## 13. Soạn phase — tab "Dinh dưỡng" (DD)

Card "Thực đơn theo bữa": nút "Chốt làm thực đơn gốc", "Về thực đơn gốc"; câu "Đổi món thì lượng tự tính lại để giữ đúng lượng đạm, tinh bột hoặc chất béo như món cũ. Dòng tô hồng là món đã đổi hoặc món thêm."; 4 ô tổng ngày "Carb (g)", "Fat (g)", "Protein (g)", "Calo (kcal)"; bảng "Lượng / Thực phẩm / Carb / Fat / Pro / Calo"; mỗi bữa: ô tên bữa, "Giờ ăn" (giờ bắt đầu – giờ kết thúc), kcal bữa, nút ↑ ↓ ✕; mỗi món: ô lượng + đơn vị, dropdown "Chọn món thay …" (cuối có "✕ Không chọn (xoá dòng này)"), ↑ ↓ ✕; dòng "Thêm món:" với nút "+ Đạm", "+ Tinh bột", …; dòng "Tổng"; nút "+ Thêm bữa". Rỗng: "Thực đơn chưa có bữa. Bấm Thêm bữa để bắt đầu."
Card "Thực phẩm bổ sung": 4 nhóm "Pre-workout", "Post-workout" (Chỉ ngày tập), "Vitamin", "Vi chất" (Hằng ngày); mỗi dòng ô "Tên", "Liều dùng", "Thời điểm" + ↑ ↓ ✕; nút "+ Thêm"; rỗng "Chưa có."
Mọi thay đổi chỉ lưu khi bấm "Lưu nháp".

Dữ liệu thêm cho mục này: thực phẩm `QA Bò TS` (Đạm, gram, kcal `150`, Carb `0`, Fat `5`, Protein `20`) tạo ở thư viện trước khi chạy TC-DD-10.

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-DD-01 | BR-f05b-thuc-don-chi-tieu-001, -007 | PH-1, chưa có thực đơn | Tab "Dinh dưỡng" | "Thực đơn chưa có bữa. Bấm Thêm bữa để bắt đầu."; "Chốt làm thực đơn gốc" bị vô hiệu; "Về thực đơn gốc" bị vô hiệu; 4 nhóm bổ sung đều "Chưa có." | P1 |
| TC-DD-02 | BR-f05b-thuc-don-chi-tieu-007 | Như trên | "+ Thêm bữa" 2 lần → "Lưu nháp" | 2 bữa "Bữa 1", "Bữa 2" chưa món, chưa giờ; lưu được ("Đã lưu nháp lúc …") | P1 |
| TC-DD-03 | BR-f05b-thuc-don-chi-tieu-002 | Có 2 bữa | Xoá hết tên "Bữa 1" → "Lưu nháp" | Không lưu; "Nhập tên bữa." Đặt lại tên `QA Sáng`, "Bữa 2" → `QA Trưa`; ô tên chỉ nhận 100 ký tự | P1 |
| TC-DD-04 | BR-f05b-thuc-don-chi-tieu-003 | Bữa QA Sáng | Chỉ nhập giờ kết thúc `08:00` (giờ bắt đầu trống) → "Lưu nháp" | Không lưu; "Bữa có giờ kết thúc thì phải có giờ bắt đầu." | P1 |
| TC-DD-05 | BR-f05b-thuc-don-chi-tieu-004 | Bữa QA Sáng | Giờ bắt đầu `09:00`, kết thúc `08:00` → "Lưu nháp" | Không lưu; "Giờ bắt đầu của bữa đang sau giờ kết thúc." | P1 |
| TC-DD-06 | BR-f05b-thuc-don-chi-tieu-003 | Bữa QA Sáng | Giờ bắt đầu `07:00`, kết thúc trống → "Lưu nháp"; sau đó kết thúc `07:30` → "Lưu nháp" | Cả hai lần lưu được | P2 |
| TC-DD-07 | BR-f05b-thuc-don-chi-tieu-008 | TP-1 hiện, `QA Muối TS` đang ẩn (ẩn lại nếu cần) | Bữa QA Sáng: "Thêm món:" bấm "+ Đạm" → dòng mới (lượng trống) → dropdown "Chọn món thay …" chọn `QA Ức gà TS`; mở thử dropdown để tìm `QA Muối TS` trong nhóm "Khác" | Món `QA Ức gà TS` thêm vào, có báo "Nhập lượng cho món mới."; dropdown **không** có `QA Muối TS` (thực phẩm ẩn) | P1 |
| TC-DD-08 | BR-f05b-thuc-don-chi-tieu-011 | Món Ức gà (gram) | Lượng `150,5` → "Lưu nháp"; rồi `0` → "Lưu nháp" | Không lưu; báo "Lượng tính theo gram là số nguyên lớn hơn 0." (hoặc lỗi lượng dưới ô). Để trống → "Nhập lượng cho mọi món trong thực đơn trước khi lưu." | P1 |
| TC-DD-09 | BR-f05b-thuc-don-chi-tieu-013, -016, -017, -018 | Món Ức gà | Lượng `150` | Dòng món: Carb 0, Fat 3,9, Pro 33,8, Calo 180 (Ức gà kcal 120/100g — nếu đã đổi số ở thư viện thì tính theo số lúc thêm); kcal bữa QA Sáng "180 kcal"; ô tổng ngày Protein 33,8, Calo 180; không sửa tay được ô tổng | P1 |
| TC-DD-10 | BR-f05b-thuc-don-chi-tieu-012, -014, -009 | TP-2 `QA Trứng TS` (quả) | Bữa QA Trưa: "+ Đạm" → chọn `QA Trứng TS` → lượng `1,3` → "Lưu nháp"; sửa lượng `2` | `1,3` → không lưu, "Lượng tính theo quả là bội số của 0,5 lớn hơn 0."; `2` → số liệu = 2 × số của 1 quả (vd. kcal 2 × 72 = 144 nếu TC-TP-19 đổi kcal 72 trước khi thêm). Thêm tiếp `QA Trứng TS` lần 2 trong cùng bữa, lượng `0,5` → hợp lệ (một thực phẩm xuất hiện nhiều lần) | P1 |
| TC-DD-11 | BR-f05b-thuc-don-chi-tieu-015 | `QA Lớn TS` hoặc thực phẩm QA không tính macro đang hiện (vd. bỏ ẩn `QA Muối TS`) | Bữa QA Trưa: bấm một nút nhóm bất kỳ (vd. "+ Đạm"), rồi ở ô chọn món đổi sang thực phẩm không tính macro (`QA Muối TS`), lượng `1` (prototype không có nút "+ Khác") | Các cột Carb/Fat/Pro/Calo của món để trống (như prototype); tổng bữa/ngày không đổi | P2 |
| TC-DD-12 | BR-f05b-thuc-don-chi-tieu-020, -021 | `QA Bò TS` có trong thư viện; bữa QA Sáng có Ức gà 150 g | Dropdown "Chọn món thay QA Ức gà TS" → chọn `QA Bò TS` | Lượng tự thành `169` g (150 × 22,5 / 20 = 168,75 → làm tròn 169); Pro ≈ 33,8 giữ như cũ | P1 |
| TC-DD-13 | BR-f05b-thuc-don-chi-tieu-022 | Bữa QA Sáng có `QA Bò TS` 169 g | Đổi món sang `QA Trứng TS` (khác đơn vị) | Lượng **không** tự tính: ô lượng trống + "Nhập lượng cho món mới."; nhập `2`. Rồi đổi lại về `QA Ức gà TS` → lượng trống, nhập `150` | P1 |
| TC-DD-14 | BR-f05b-thuc-don-chi-tieu-005, -006 | 2 bữa, bữa QA Trưa ≥ 2 món | Bấm "↓" ở bữa QA Sáng (đưa xuống); trong QA Trưa bấm "↑" ở món thứ 2 → "Lưu nháp" → F5 | Thứ tự bữa và món giữ đúng sau khi tải lại | P1 |
| TC-DD-15 | BR-f05b-thuc-don-chi-tieu-023, -026 | Thực đơn có món, chưa chốt | Trước khi chốt: không dòng nào tô hồng. Bấm "Chốt làm thực đơn gốc" → "Lưu nháp" | Chốt thành công; "Về thực đơn gốc" bật; không dòng nào tô hồng | P1 |
| TC-DD-16 | BR-f05b-thuc-don-chi-tieu-024 | Đã chốt | Đổi lượng Ức gà `150` → `200`; thêm món mới ("+ Tinh bột" → chọn thực phẩm QA/ có sẵn bất kỳ đang hiện, lượng `100`) | Dòng Ức gà và dòng món mới tô hồng; dòng món mới có nhãn ", món thêm"; dropdown của món thêm có "✕ Bỏ món thêm này" | P1 |
| TC-DD-17 | BR-f05b-thuc-don-chi-tieu-025 | Đã chốt | Xoá (✕) một món có trong bản gốc (vd. `QA Trứng TS` 0,5 quả) | Bữa đó hiện "Có món bị bỏ so với thực đơn gốc" | P1 |
| TC-DD-18 | BR-f05b-thuc-don-chi-tieu-027 | Sau TC-DD-16/17 | Bấm "Về thực đơn gốc" | Thực đơn về đúng bản đã chốt (bữa, giờ ăn, món, lượng, thứ tự); không còn dòng tô hồng / câu "Có món bị bỏ…"; "Lưu nháp" | P1 |
| TC-DD-19 | BR-f05b-thuc-don-chi-tieu-023 | Đã chốt | Đổi lượng một món → "Chốt làm thực đơn gốc" → "Lưu nháp" | Bản gốc mới thay bản cũ: không còn dòng tô hồng | P2 |
| TC-DD-20 | BR-f05b-thuc-don-chi-tieu-010, BR-f04-thu-vien-thuc-pham-013 | TP-1 có trong thực đơn PH-1 | Thư viện thực phẩm: sửa TP-1 kcal → `130`, tên → `QA Ức gà sửa TS` → lưu. Quay lại PH-1 tab Dinh dưỡng | Món trong thực đơn vẫn tên `QA Ức gà TS`, số liệu theo kcal 120 cũ (bản chụp) | P1 |
| TC-DD-21 | BR-f05b-thuc-don-chi-tieu-049, BR-f04-thu-vien-thuc-pham-009 | TP-1 có trong thực đơn | Thư viện thực phẩm → dòng TP-1 → "Xoá" → OK | Không xoá; "Thực phẩm đang có trong thực đơn, chỉ ẩn được." | P1 |
| TC-DD-22 | — | Bữa QA Trưa | Bấm ✕ của bữa → hộp xác nhận "Xoá QA Trưa? Các món trong bữa cũng bị xoá." → Cancel | Bữa vẫn còn | P2 |
| TC-DD-23 | BR-f05b-thuc-don-chi-tieu-028, -030 | Card "Thực phẩm bổ sung" | Nhóm "Pre-workout" → "+ Thêm" → để trống "Tên" → "Lưu nháp" | Không lưu; "Nhập tên thực phẩm bổ sung." | P1 |
| TC-DD-24 | BR-f05b-thuc-don-chi-tieu-028, -029, -031, -032, -033 | Như trên | Pre-workout: Tên `QA Caffeine`, Liều dùng `200 mg`, Thời điểm `30 phút trước tập`; Vitamin: `QA Vitamin D3`, `2000 IU`, `Sáng` → "Lưu nháp" → F5 | Lưu được, giữ sau tải lại. Nhóm Pre-workout/Post-workout ghi "Chỉ ngày tập", Vitamin/Vi chất ghi "Hằng ngày". Ô Tên/Liều dùng/Thời điểm mỗi ô chỉ nhận 100 ký tự | P1 |
| TC-DD-25 | BR-f05b-thuc-don-chi-tieu-034 | Vitamin có 1 dòng | Thêm `QA Omega 3` vào Vitamin → "↑" đưa lên đầu → "Lưu nháp" → F5 | Thứ tự `QA Omega 3`, `QA Vitamin D3` được giữ | P2 |

---

## 14. Soạn phase — tab "Check-in và chỉ tiêu" (CI)

Ô: "Chỉ tiêu bước mỗi ngày" (Vd: 10.000–12.000), "Giấc ngủ" (Vd: Từ 7 giờ), "Cân nặng" (Vd: Giảm 0,2–0,3 kg/tuần), "Nước" (Vd: 3 lít), "Muối" (Vd: Từ 5 gram). Khối "Học viên check-in hằng ngày": checkbox "Cân nặng", "Bước", "Ngủ", "Tuân thủ tập và ăn", "Vòng eo (mỗi tuần)". Lỗi hiện ngay dưới ô khi rời ô.

| ID | BR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-CI-01 | BR-f05b-thuc-don-chi-tieu-046, -043 | Phase mới (tạo `QA Phase CI TS` cho HV-A, hoặc PH-1 chưa sửa tab này) | Tab "Check-in và chỉ tiêu" | Đã tick sẵn "Cân nặng", "Bước", "Ngủ", "Tuân thủ tập và ăn"; "Vòng eo (mỗi tuần)" chưa tick; 5 ô chỉ tiêu trống | P1 |
| TC-CI-02 | BR-f05b-thuc-don-chi-tieu-035 | PH-1 | Để trống mọi ô → "Lưu nháp" | Lưu được | P2 |
| TC-CI-03 | BR-f05b-thuc-don-chi-tieu-036, -039, -041 | PH-1 | Bước = `10.000–12.000` → rời ô → "Lưu nháp" → F5 | Lưu; hiển thị lại "10.000–12.000 bước" (hoặc "10.000–12.000") | P1 |
| TC-CI-04 | BR-f05b-thuc-don-chi-tieu-036 | PH-1 | Giấc ngủ = `Từ 7` → rời ô; Nước = `3` ; Muối = `Từ 5` → "Lưu nháp" → F5 | Hiện lại "Từ 7 giờ", "3 lít", "Từ 5 gram" | P1 |
| TC-CI-05 | BR-f05b-thuc-don-chi-tieu-036 | — | Bước = `đến 12.000` → rời ô | Dưới ô: `Chỉ tiêu bước: nhập giá trị "từ".` ; "Lưu nháp" bị chặn: "Sửa chỉ tiêu chưa hợp lệ trước khi lưu." | P1 |
| TC-CI-06 | BR-f05b-thuc-don-chi-tieu-037 | — | Nước = `-1` → rời ô | "Chỉ tiêu nước không được âm." | P1 |
| TC-CI-07 | BR-f05b-thuc-don-chi-tieu-038 | — | Giấc ngủ = `9–7` → rời ô | `Chỉ tiêu ngủ: "từ" đang lớn hơn "đến".` | P1 |
| TC-CI-08 | BR-f05b-thuc-don-chi-tieu-039 | — | Bước = `8000,5` → rời ô | "Chỉ tiêu bước là số nguyên." | P1 |
| TC-CI-09 | BR-f05b-thuc-don-chi-tieu-040 | — | Muối = `5,25` → rời ô | "Chỉ tiêu muối tối đa 1 chữ số thập phân." | P1 |
| TC-CI-10 | — | — | Nước = `khoảng 3 lít` → rời ô | "Chỉ tiêu nước không hợp lệ." | P2 |
| TC-CI-11 | BR-f05b-thuc-don-chi-tieu-041 | — | Bước = `50000` → rời ô → "Lưu nháp" | Lưu được (không có mức tối đa nghiệp vụ) | P2 |
| TC-CI-12 | BR-f05b-thuc-don-chi-tieu-042 | — | Cân nặng = `QA Giảm 0,2–0,3 kg/tuần` → "Lưu nháp"; dán 250 ký tự | Lưu; ô chỉ nhận 200 ký tự | P2 |
| TC-CI-13 | BR-f05b-thuc-don-chi-tieu-043, -044, -045 | — | Bỏ tick "Bước", tick "Vòng eo (mỗi tuần)" → "Lưu nháp" → F5 | Trạng thái tick giữ đúng; bỏ tick hết 5 ô → lưu được (tập rỗng) | P1 |
| TC-CI-14 | BR-f05b-thuc-don-chi-tieu-047 | PH-1 mở 2 tab | Tab 1: Nước `2,5` → "Lưu nháp". Tab 2: Nước `4` → "Lưu nháp" | Tab 2: "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất." | P1 |
| TC-CI-15 | — | Ô Bước đang lỗi (TC-CI-05) | Chuyển sang tab "Tổng quan phase" → bấm "Lưu nháp" | Vẫn bị chặn với "Sửa chỉ tiêu chưa hợp lệ trước khi lưu."; quay lại tab CI thấy ô lỗi còn nguyên chữ đã gõ. Sửa ô về trống/đúng để tiếp tục | P2 |
| TC-CI-16 | BR-f05b-thuc-don-chi-tieu-048 | Phase của HV-C (Đã kết thúc) — TC-GA-14 | Mở phase đó, tab "Dinh dưỡng" và "Check-in và chỉ tiêu" | Các ô, nút thêm, checkbox bị khoá; "Lưu nháp" vô hiệu. Nếu không có phase của HV-C → SKIP | P2 |

---

## 15. Rời trang khi chưa lưu (UL)

Câu xác nhận trong app: "Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?" (hộp confirm của trình duyệt). Khi tải lại / đóng tab: hộp cảnh báo mặc định của trình duyệt ("Rời khỏi trang web?").

| ID | BR/NFR | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|---|
| TC-UL-01 | NFR-f05a-phase-buoi-tap-003 | PH-1 đã lưu, không có thay đổi | Bấm rail "Dashboard" | Rời trang ngay, **không** hỏi | P1 |
| TC-UL-02 | NFR-f05a-phase-buoi-tap-003 | PH-1, tab Tổng quan | Sửa Mục tiêu (không lưu) → bấm rail "Dashboard" → **Cancel** | Hộp hỏi đúng câu trên; Cancel → ở lại, chữ vừa sửa còn | P1 |
| TC-UL-03 | NFR-f05a-phase-buoi-tap-003 | Như TC-UL-02 | Bấm crumbs "Giáo án" → **OK** | Rời trang; mở lại PH-1 thấy mục tiêu cũ (thay đổi bị bỏ) | P1 |
| TC-UL-04 | NFR-f05b-thuc-don-chi-tieu-004 | PH-1 tab "Dinh dưỡng" | Sửa lượng một món (không lưu) → bấm link "Hồ sơ" ở rail | Hộp hỏi câu trên (Cancel để ở lại) | P1 |
| TC-UL-05 | NFR-f05b-thuc-don-chi-tieu-004 | PH-1 tab "Check-in và chỉ tiêu" | Tick/bỏ tick 1 checkbox → bấm rail "Thư viện bài tập" | Hộp hỏi câu trên | P2 |
| TC-UL-06 | NFR-f05a-phase-buoi-tap-003 | PH-1 có thay đổi chưa lưu | Nhấn F5 (tải lại) | Trình duyệt hiện hộp cảnh báo rời trang mặc định. Nếu agent không quan sát được hộp native → ghi SKIP | P2 |
| TC-UL-07 | NFR-f05a-phase-buoi-tap-003 | PH-1 có thay đổi | Bấm "Lưu nháp" → rồi bấm rail "Dashboard" | Không hỏi nữa (đã lưu) | P2 |

---

## 16. Responsive & nhận diện giao diện (RS)

Breakpoint duy nhất 880px. Kiểm ở **390px** (mobile) và **≥ 1280px** (desktop) bằng cách đổi kích thước cửa sổ / DevTools device toolbar.

| ID | Tiền điều kiện | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|---|
| TC-RS-01 | 1280px, đã đăng nhập | Mở `/dashboard` | Rail trái nền tối, logo chữ ký "duobexiuuu" màu hồng, dòng "Khu vực coach"; mục đang chọn có nền hồng nhạt + vạch hồng bên trái; nội dung chính co giãn theo bề rộng (prototype admin không giới hạn 1160px — mức này chỉ áp cho web học viên); H1 "Học viên" font condensed đậm | P2 |
| TC-RS-02 | 1280px | Mở `/hoc-vien/<id HV-A>` | Bố cục 2 cột (cột chính + cột phải các card); khối rail "Đang xem học viên" | P2 |
| TC-RS-03 | 390px | Mở `/login` | Form vừa khung, không cuộn ngang, nút "Đăng nhập" rộng đủ chạm | P2 |
| TC-RS-04 | 390px | Mở `/dashboard` | Không cuộn ngang toàn trang (bảng có thể tự cuộn trong khung); H1 cỡ nhỏ hơn bản desktop; vẫn điều hướng được tới các mục rail | P2 |
| TC-RS-05 | 390px | Mở `/hoc-vien/moi` | Các nhóm ô xếp 1 cột, không tràn ngang; cột "Hồ sơ đã điền" xuống dưới hoặc ẩn hợp lý | P2 |
| TC-RS-06 | 390px | Mở `/thu-vien/bai-tap`, chọn 1 bài | Chip cuộn/xuống dòng không tràn trang; panel chi tiết hiển thị được | P2 |
| TC-RS-07 | 390px | Mở PH-1 tab "Lịch và buổi tập" và "Dinh dưỡng" | 7 ô ngày và bảng bài/bảng thực đơn không làm vỡ trang (cuộn trong khung nếu cần); nút "Lưu nháp" bấm được | P2 |
| TC-RS-08 | 1280px | Tab bàn phím (Tab) qua các link rail | Phần tử đang focus có viền focus thấy rõ; link đang chọn có `aria-current` (không cần kiểm DOM nếu không xem được) | P2 |

---

## 17. Dọn dẹp dữ liệu QA (CL)

Chạy cuối cùng, kể cả khi có FAIL. Chỉ đụng dữ liệu có tiền tố "QA ".

| ID | Các bước | Kết quả mong đợi | Ưu tiên |
|---|---|---|---|
| TC-CL-01 | Ở Giáo án của HV-A (và HV-B, HV-C nếu có phase — HV-C phải "Tiếp tục coaching" tạm thời): "Xoá phase" mọi phase QA Nháp | Mọi phase QA bị xoá ("Đã xoá phase …") | P1 |
| TC-CL-02 | BR-f05a-phase-buoi-tap-033: sau khi xoá phase, vào Thư viện bài tập → xoá BT-1 (`QA Bench sửa TS`), BT-2 và mọi bài QA khác | Xoá được ("Đã xoá bài …") vì không còn phase nào dùng | P1 |
| TC-CL-03 | BR-f05b-thuc-don-chi-tieu-049: Thư viện thực phẩm → tìm `qa` (chọn cả chip "Đã ẩn") → "Xoá" từng thực phẩm QA | Xoá được hết ("Đã xoá thực phẩm …") | P1 |
| TC-CL-04 | Hồ sơ HV-A, HV-B, HV-C và mọi hồ sơ QA khác (kể cả từ import): nếu không ở "Đã kết thúc" → "Kết thúc", lý do `QA dọn dữ liệu test` | Mọi hồ sơ QA ở "Đã kết thúc" (hồ sơ không xoá được — BR-f02-ho-so-hoc-vien-025) | P1 |
| TC-CL-05 | Ghi vào báo cáo danh sách dữ liệu QA **không** dọn được (vd. danh mục nhóm cơ/dụng cụ QA nếu đã chạy TC-BT-17, hồ sơ QA) | Có danh sách | P2 |

---

## 18. Tổng hợp số case

| Mục | Số case |
|---|---|
| 6. Đăng nhập & phiên (AUTH) | 15 |
| 7. Học viên (HV) | 52 |
| 8. Thư viện bài tập (BT) | 29 |
| 9. Thư viện thực phẩm (TP) | 21 |
| 10. Giáo án — danh sách phase (GA) | 15 |
| 11. Soạn phase — Tổng quan (SP) | 7 |
| 12. Thêm buổi (TB 9) + Lịch và buổi tập (LB 21) | 30 |
| 13. Dinh dưỡng (DD) | 25 |
| 14. Check-in và chỉ tiêu (CI) | 16 |
| 15. Rời trang khi chưa lưu (UL) | 7 |
| 16. Responsive (RS) | 8 |
| 17. Dọn dẹp (CL) | 5 |
| **Tổng** | **230** (P1: 139 · P2: 91) |

---

## 19. Mẫu báo cáo

Agent thực thi trả về **đúng** khối dưới đây (markdown), một dòng cho mỗi case đã có trong plan theo thứ tự ID, kể cả SKIP/BLOCKED. Không bỏ dòng.

```markdown
# Báo cáo chạy test Web Admin — staging

- Thời điểm chạy: <dd/MM/yyyy HH:mm> (giờ VN) · TS = <giá trị TS>
- Người/agent chạy: <tên>
- Trình duyệt / kích thước: <Chrome x.y, 1280×800 và 390×844>
- Tổng: PASS <n> · FAIL <n> · BLOCKED <n> · SKIP <n>

| ID | Kết quả | Thực tế | Ghi chú/ảnh |
|---|---|---|---|
| TC-AUTH-01 | PASS | Đúng như mong đợi | |
| TC-AUTH-02 | FAIL | Hiện "…" thay vì "…" | FAIL-TC-AUTH-02.png |
| TC-AUTH-14 | SKIP | — | Ngoài phạm vi: khoá tài khoản dùng chung |
| … | … | … | … |

## Lỗi chính (FAIL) — tóm tắt
1. <ID> — <mô tả ngắn, BR liên quan>

## Dữ liệu QA còn lại không dọn được
- <loại> — <tên> — <lý do>
```

Quy ước cột: **Kết quả** ∈ {PASS, FAIL, BLOCKED, SKIP}; **Thực tế** ghi nguyên văn câu/hiện tượng quan sát được khi FAIL (khi PASS ghi "Đúng như mong đợi"); **Ghi chú/ảnh** ghi tên ảnh `FAIL-<ID>.png`, lý do SKIP/BLOCKED, hoặc ghi chú (vd. Resend từ chối email +alias).
