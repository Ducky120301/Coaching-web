-- Rollback v0.15.0-0004: chuỗi → kiểu cũ (Age: int; HeightCm: decimal(9,2), dấu phẩy = dấu chấm; TransferDate dd/MM/yyyy → yyyy-MM-dd).
-- Chữ không đọc được (vd "khoảng 25", "1m72", "đầu tháng 12") thành null — JSON_MODIFY với NULL xoá khoá (chấp nhận mất).
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.Age', TRY_CAST(JSON_VALUE([Registration], '$.Age') AS int))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'Age' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.HeightCm', TRY_CAST(REPLACE(JSON_VALUE([Registration], '$.HeightCm'), N',', N'.') AS decimal(9,2)))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'HeightCm' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.TransferDate', CONVERT(nvarchar(10), TRY_CONVERT(date, JSON_VALUE([Registration], '$.TransferDate'), 103), 23))
WHERE ISJSON([Registration]) = 1 AND JSON_VALUE([Registration], '$.TransferDate') IS NOT NULL
  AND JSON_VALUE([Registration], '$.TransferDate') NOT LIKE N'[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]';
GO
