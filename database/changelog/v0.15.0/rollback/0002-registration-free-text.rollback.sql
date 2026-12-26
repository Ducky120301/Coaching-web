-- Rollback v0.15.0-0002: chuỗi JSON → số JSON (Price: bigint; cân nặng, số đo: decimal(9,2), dấu phẩy = dấu chấm).
-- Chữ không đọc được thành số (vd "3tr5", "khoảng 80") thành null — JSON_MODIFY với NULL xoá khoá (chấp nhận mất).
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.Price', TRY_CAST(JSON_VALUE([Registration], '$.Price') AS bigint))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'Price' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.WeightKg', TRY_CAST(REPLACE(JSON_VALUE([Registration], '$.WeightKg'), N',', N'.') AS decimal(9,2)))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'WeightKg' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.ChestCm', TRY_CAST(REPLACE(JSON_VALUE([Registration], '$.ChestCm'), N',', N'.') AS decimal(9,2)))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'ChestCm' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.BellyCm', TRY_CAST(REPLACE(JSON_VALUE([Registration], '$.BellyCm'), N',', N'.') AS decimal(9,2)))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'BellyCm' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.WaistCm', TRY_CAST(REPLACE(JSON_VALUE([Registration], '$.WaistCm'), N',', N'.') AS decimal(9,2)))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'WaistCm' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.HipCm', TRY_CAST(REPLACE(JSON_VALUE([Registration], '$.HipCm'), N',', N'.') AS decimal(9,2)))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'HipCm' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.RightArmCm', TRY_CAST(REPLACE(JSON_VALUE([Registration], '$.RightArmCm'), N',', N'.') AS decimal(9,2)))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'RightArmCm' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.LeftArmCm', TRY_CAST(REPLACE(JSON_VALUE([Registration], '$.LeftArmCm'), N',', N'.') AS decimal(9,2)))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'LeftArmCm' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.RightThighCm', TRY_CAST(REPLACE(JSON_VALUE([Registration], '$.RightThighCm'), N',', N'.') AS decimal(9,2)))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'RightThighCm' AND [type] = 1);
GO
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.LeftThighCm', TRY_CAST(REPLACE(JSON_VALUE([Registration], '$.LeftThighCm'), N',', N'.') AS decimal(9,2)))
WHERE ISJSON([Registration]) = 1 AND EXISTS (SELECT 1 FROM OPENJSON([Registration]) WHERE [key] = N'LeftThighCm' AND [type] = 1);
GO
