-- v0.15.0-0001: đổi lựa chọn Phong cách giáo án "Để coach chọn" → "Để tùy coach chọn"
-- @BR-f02-ho-so-hoc-vien-009
UPDATE [Students]
SET [Registration] = JSON_MODIFY([Registration], '$.ProgramStyle', N'Để tùy coach chọn')
WHERE ISJSON([Registration]) = 1 AND JSON_VALUE([Registration], '$.ProgramStyle') = N'Để coach chọn';
GO
