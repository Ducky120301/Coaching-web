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
