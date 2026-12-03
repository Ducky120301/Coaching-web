-- v0.8.0-0001: thực đơn của phase + thực đơn gốc (F05b)
-- @ADR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-001: một thực đơn mỗi phase = các dòng PhaseMeals của phase, dùng chung mọi ngày
-- @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004: giờ ăn có cả hai đầu, không có, hoặc chỉ có giờ bắt đầu (OQ-08);
-- không có bữa chỉ có giờ kết thúc; có cả hai thì bắt đầu không sau kết thúc
-- @BR-f05b-thuc-don-chi-tieu-005: Position = thứ tự coach sắp. @ADR-f05b-thuc-don-chi-tieu-008: OriginalMealId không có FK
CREATE TABLE [PhaseMeals] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [StartTime] time(0) NULL,
    [EndTime] time(0) NULL,
    [OriginalMealId] uniqueidentifier NULL,
    CONSTRAINT [PK_PhaseMeals] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseMeals_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_PhaseMeals_Time_EndNeedsStart] CHECK ([EndTime] IS NULL OR [StartTime] IS NOT NULL),
    CONSTRAINT [CK_PhaseMeals_Time_Order] CHECK ([StartTime] IS NULL OR [EndTime] IS NULL OR [StartTime] <= [EndTime])
);
GO
CREATE INDEX [IX_PhaseMeals_PhaseId] ON [PhaseMeals] ([PhaseId]);
GO
-- @ADR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-010: bản chụp thực phẩm (tên, nhóm, đơn vị, 4 số liệu hoặc cả 4 NULL = không tính macro)
-- @ADR-f05b-thuc-don-chi-tieu-004 @BR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-012: lượng decimal(9,1), không có mức tối đa nghiệp vụ (OQ-12); luật đầy đủ ở Domain
-- @ADR-f05b-thuc-don-chi-tieu-012 @BR-f05b-thuc-don-chi-tieu-049: FK NO ACTION tới Foods — thực phẩm có trong thực đơn không xoá được
-- @BR-f05b-thuc-don-chi-tieu-006: Position = thứ tự món trong bữa
CREATE TABLE [PhaseMealItems] (
    [Id] uniqueidentifier NOT NULL,
    [MealId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [FoodId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [FoodGroup] nvarchar(20) NOT NULL,
    [Unit] nvarchar(20) NOT NULL,
    [Kcal] decimal(9,2) NULL,
    [Carb] decimal(9,2) NULL,
    [Fat] decimal(9,2) NULL,
    [Protein] decimal(9,2) NULL,
    [Quantity] decimal(9,1) NOT NULL,
    [OriginalItemId] uniqueidentifier NULL,
    CONSTRAINT [PK_PhaseMealItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseMealItems_PhaseMeals_MealId] FOREIGN KEY ([MealId]) REFERENCES [PhaseMeals] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_PhaseMealItems_Foods_FoodId] FOREIGN KEY ([FoodId]) REFERENCES [Foods] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [CK_PhaseMealItems_Quantity] CHECK ([Quantity] > 0),
    CONSTRAINT [CK_PhaseMealItems_Nutrition_AllOrNone] CHECK (([Kcal] IS NULL AND [Carb] IS NULL AND [Fat] IS NULL AND [Protein] IS NULL) OR ([Kcal] IS NOT NULL AND [Carb] IS NOT NULL AND [Fat] IS NOT NULL AND [Protein] IS NOT NULL))
);
GO
CREATE INDEX [IX_PhaseMealItems_MealId] ON [PhaseMealItems] ([MealId]);
GO
CREATE INDEX [IX_PhaseMealItems_FoodId] ON [PhaseMealItems] ([FoodId]);
GO
-- @ADR-f05b-thuc-don-chi-tieu-001 @ADR-f05b-thuc-don-chi-tieu-006: thực đơn gốc = bản sao bất biến lúc chốt (bảng riêng, không lineage)
CREATE TABLE [PhaseOriginalMeals] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [StartTime] time(0) NULL,
    [EndTime] time(0) NULL,
    CONSTRAINT [PK_PhaseOriginalMeals] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseOriginalMeals_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_PhaseOriginalMeals_Time_EndNeedsStart] CHECK ([EndTime] IS NULL OR [StartTime] IS NOT NULL),
    CONSTRAINT [CK_PhaseOriginalMeals_Time_Order] CHECK ([StartTime] IS NULL OR [EndTime] IS NULL OR [StartTime] <= [EndTime])
);
GO
CREATE INDEX [IX_PhaseOriginalMeals_PhaseId] ON [PhaseOriginalMeals] ([PhaseId]);
GO
-- @ADR-f05b-thuc-don-chi-tieu-012 @BR-f05b-thuc-don-chi-tieu-049: thực phẩm chỉ còn trong thực đơn gốc vẫn là đang dùng (FK NO ACTION)
CREATE TABLE [PhaseOriginalMealItems] (
    [Id] uniqueidentifier NOT NULL,
    [OriginalMealId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [FoodId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [FoodGroup] nvarchar(20) NOT NULL,
    [Unit] nvarchar(20) NOT NULL,
    [Kcal] decimal(9,2) NULL,
    [Carb] decimal(9,2) NULL,
    [Fat] decimal(9,2) NULL,
    [Protein] decimal(9,2) NULL,
    [Quantity] decimal(9,1) NOT NULL,
    CONSTRAINT [PK_PhaseOriginalMealItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseOriginalMealItems_PhaseOriginalMeals_OriginalMealId] FOREIGN KEY ([OriginalMealId]) REFERENCES [PhaseOriginalMeals] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_PhaseOriginalMealItems_Foods_FoodId] FOREIGN KEY ([FoodId]) REFERENCES [Foods] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [CK_PhaseOriginalMealItems_Quantity] CHECK ([Quantity] > 0),
    CONSTRAINT [CK_PhaseOriginalMealItems_Nutrition_AllOrNone] CHECK (([Kcal] IS NULL AND [Carb] IS NULL AND [Fat] IS NULL AND [Protein] IS NULL) OR ([Kcal] IS NOT NULL AND [Carb] IS NOT NULL AND [Fat] IS NOT NULL AND [Protein] IS NOT NULL))
);
GO
CREATE INDEX [IX_PhaseOriginalMealItems_OriginalMealId] ON [PhaseOriginalMealItems] ([OriginalMealId]);
GO
CREATE INDEX [IX_PhaseOriginalMealItems_FoodId] ON [PhaseOriginalMealItems] ([FoodId]);
GO
