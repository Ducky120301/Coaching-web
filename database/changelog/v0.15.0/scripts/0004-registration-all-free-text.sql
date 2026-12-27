-- v0.15.0-0004: mọi mục form đăng ký là chữ tự do (PO đổi 2026-12-27)
-- Tuổi, chiều cao: số JSON → chuỗi JSON (chiều cao đổi dấu chấm thập phân thành dấu phẩy: 172.5 → "172,5").
-- Ngày chuyển khoản: chuỗi yyyy-MM-dd (EF ghi từ DateOnly) → dd/MM/yyyy như web đã hiển thị.
-- Chỉ đụng giá trị đúng dạng cũ → chạy lại không đổi gì.
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.Age', CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.Age')))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'Age' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.HeightCm', REPLACE(CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.HeightCm')), N'.', N','))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'HeightCm' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.TransferDate', CONVERT(nvarchar(10), CONVERT(date, JSON_VALUE([Registration], '$.TransferDate'), 23), 103))
WHERE ISJSON([Registration]) = 1
  AND JSON_VALUE([Registration], '$.TransferDate') LIKE N'[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]'
  AND TRY_CONVERT(date, JSON_VALUE([Registration], '$.TransferDate'), 23) IS NOT NULL;
GO
