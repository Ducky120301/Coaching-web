-- Rollback v0.15.0-0001: trả "Để tùy coach chọn" về "Để coach chọn"
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.ProgramStyle', N'Để coach chọn')
WHERE ISJSON([Registration]) = 1 AND JSON_VALUE([Registration], '$.ProgramStyle') = N'Để tùy coach chọn';
GO
