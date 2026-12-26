-- Rollback v0.15.0-0003: trả về "Để tùy coach chọn"
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.ProgramStyle', N'Để tùy coach chọn')
WHERE ISJSON([Registration]) = 1 AND JSON_VALUE([Registration], '$.ProgramStyle') = N'ĐỂ TÙY COACH CHỌN (Up to the Coach)';
GO
