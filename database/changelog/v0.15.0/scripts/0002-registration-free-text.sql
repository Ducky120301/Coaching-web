-- v0.15.0-0002: giá, cân nặng, số đo trong form đăng ký thành chữ tự do (PO đổi 2026-12-26)
-- @BR-f02-ho-so-hoc-vien-008: số JSON (EF ghi từ long/decimal cũ) → chuỗi JSON để EF đọc được kiểu string.
-- Giá giữ nguyên chữ số; cân nặng và số đo đổi dấu chấm thập phân thành dấu phẩy (72.5 → "72,5") như web đã hiển thị.
-- Chỉ đụng giá trị kiểu số (OPENJSON type 2) → chạy lại không đổi gì.
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.Price', CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.Price')))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'Price' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.WeightKg', REPLACE(CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.WeightKg')), N'.', N','))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'WeightKg' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.ChestCm', REPLACE(CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.ChestCm')), N'.', N','))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'ChestCm' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.BellyCm', REPLACE(CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.BellyCm')), N'.', N','))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'BellyCm' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.WaistCm', REPLACE(CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.WaistCm')), N'.', N','))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'WaistCm' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.HipCm', REPLACE(CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.HipCm')), N'.', N','))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'HipCm' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.RightArmCm', REPLACE(CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.RightArmCm')), N'.', N','))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'RightArmCm' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.LeftArmCm', REPLACE(CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.LeftArmCm')), N'.', N','))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'LeftArmCm' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.RightThighCm', REPLACE(CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.RightThighCm')), N'.', N','))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'RightThighCm' AND [type] = 2);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.LeftThighCm', REPLACE(CONVERT(nvarchar(200), JSON_VALUE([Registration], '$.LeftThighCm')), N'.', N','))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'LeftThighCm' AND [type] = 2);
GO
