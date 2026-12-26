-- v0.15.0-0003: đổi lựa chọn Phong cách giáo án thành "ĐỂ TÙY COACH CHỌN (Up to the Coach)" (PO đổi 2026-12-26)
-- @BR-f02-ho-so-hoc-vien-009
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.ProgramStyle', N'ĐỂ TÙY COACH CHỌN (Up to the Coach)')
WHERE ISJSON([Registration]) = 1 AND JSON_VALUE([Registration], '$.ProgramStyle') IN (N'Để tùy coach chọn', N'Để coach chọn');
GO
