-- v0.6.0-0001: thư viện thực phẩm (F04)
-- @ADR-f04-thu-vien-thuc-pham-001: thực phẩm của coach; [Group]/[Unit] lưu mã enum dạng chuỗi (@ADR-f04-thu-vien-thuc-pham-003);
-- số liệu dinh dưỡng là 4 cột decimal(9,2) NULL (@ADR-f04-thu-vien-thuc-pham-004); Version chặn ghi đè (@BR-f04-thu-vien-thuc-pham-014)
CREATE TABLE [Foods] (
    [Id] uniqueidentifier NOT NULL,
    [CoachId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [NameKey] nvarchar(200) NOT NULL,
    [SearchKey] nvarchar(200) NOT NULL,
    [Group] nvarchar(20) NOT NULL,
    [Unit] nvarchar(20) NOT NULL,
    [Kcal] decimal(9,2) NULL,
    [Carb] decimal(9,2) NULL,
    [Fat] decimal(9,2) NULL,
    [Protein] decimal(9,2) NULL,
    [IsHidden] bit NOT NULL CONSTRAINT [DF_Foods_IsHidden] DEFAULT 0,
    [Version] rowversion NOT NULL,
    CONSTRAINT [PK_Foods] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Foods_Coaches_CoachId] FOREIGN KEY ([CoachId]) REFERENCES [Coaches] ([Id]) ON DELETE NO ACTION,
    -- @BR-f04-thu-vien-thuc-pham-007 @BR-f04-thu-vien-thuc-pham-006 @ADR-f04-thu-vien-thuc-pham-004: đủ cả 4 số (≥ 0) hoặc trống cả 4
    CONSTRAINT [CK_Foods_Nutrition] CHECK (
        ([Kcal] IS NULL AND [Carb] IS NULL AND [Fat] IS NULL AND [Protein] IS NULL)
        OR ([Kcal] IS NOT NULL AND [Carb] IS NOT NULL AND [Fat] IS NOT NULL AND [Protein] IS NOT NULL
            AND [Kcal] >= 0 AND [Carb] >= 0 AND [Fat] >= 0 AND [Protein] >= 0))
);
GO
-- @BR-f04-thu-vien-thuc-pham-002 @ADR-f04-thu-vien-thuc-pham-001: duy nhất theo tên chuẩn hoá trong thư viện của coach,
-- kể cả thực phẩm đang ẩn và bất kể đơn vị tính (không gồm Unit)
CREATE UNIQUE INDEX [IX_Foods_CoachId_NameKey] ON [Foods] ([CoachId], [NameKey]);
GO
-- Danh sách thực phẩm: 1 truy vấn theo (CoachId, IsHidden) + LIKE trên SearchKey (NFR-f04-thu-vien-thuc-pham-001)
CREATE INDEX [IX_Foods_CoachId_IsHidden] ON [Foods] ([CoachId], [IsHidden]);
GO
