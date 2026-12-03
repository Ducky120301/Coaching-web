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
