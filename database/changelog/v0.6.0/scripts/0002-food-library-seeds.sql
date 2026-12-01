-- v0.6.0-0002: đánh dấu coach đã được nạp thư viện thực phẩm ban đầu
-- @ADR-f04-thu-vien-thuc-pham-006: mỗi coach chỉ nạp một lần — coach đã sửa/xoá thực phẩm không bao giờ bị nạp lại hay nhân đôi
CREATE TABLE [FoodLibrarySeeds] (
    [CoachId] uniqueidentifier NOT NULL,
    [SeededAt] datetimeoffset NOT NULL,
    [FoodsAdded] int NOT NULL,
    CONSTRAINT [PK_FoodLibrarySeeds] PRIMARY KEY ([CoachId]),
    CONSTRAINT [FK_FoodLibrarySeeds_Coaches_CoachId] FOREIGN KEY ([CoachId]) REFERENCES [Coaches] ([Id]) ON DELETE NO ACTION
);
GO
