# Retest sau fix ad67787 (staging, 2026-12-03)

Môi trường: https://coaching-admin-xu4q.onrender.com (bundle tải lại với `?v=ad67787`). Phase nháp "QA Phase 1 12030832" của học viên "QA A 12030832". Không lưu phase.

| ID | Kết quả | Thực tế | Ghi chú |
|---|---|---|---|
| TC-DD-20 | PASS | Tab "Dinh dưỡng", bữa "QA Sáng": dòng món có select hiển thị "QA Ức gà 12030832" (tên snapshot), lượng 160 gram → Carb 0,0 / Fat 4,2 / Pro 36,0 / Calo 192,0 (= 160 × 120 kcal/100g theo snapshot cũ, không phải 130 của thư viện). Các select món khác vẫn liệt kê tên thư viện "QA Ức gà sửa 12030832" làm option, riêng dòng đang chọn món này dùng tên snapshot. | Không lưu phase. |
| TC-LB-17 | PASS | Đổi tên bài thư viện "QA Bench 12030832" → "QA Bench sửa 12030832", bấm "Lưu bài" → quay về `/thu-vien/bai-tap?bai=…`, danh sách hiện tên mới. Mở lại phase → tab "Lịch và buổi tập" → buổi "QA Push A": select bài tập hiển thị "QA Bench 12030832" (snapshot). Sau đó đổi tên bài thư viện lại thành "QA Bench 12030832" và lưu thành công (thư viện không còn "QA Bench sửa"). | Không lưu phase. Dữ liệu đã trả về như cũ. |

Tổng: PASS 2 · FAIL 0 · BLOCKED 0 · SKIP 0 · NOT RUN 0

Dữ liệu QA đã sửa: bài tập thư viện "QA Bench 12030832" (đổi tên rồi đổi lại, id 01a23b11-f31f-7caf-897e-d199c7d8d7fd). Không tạo dữ liệu mới.
