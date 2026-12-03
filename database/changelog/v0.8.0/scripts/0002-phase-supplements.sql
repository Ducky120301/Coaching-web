-- v0.8.0-0002: thực phẩm bổ sung của phase (F05b)
-- @ADR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-034:
-- chữ tự do, nhóm cố định (ngày áp dụng suy ra, không lưu), Position = thứ tự trên toàn phase
CREATE TABLE [PhaseSupplements] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Dose] nvarchar(100) NULL,
    [Group] nvarchar(20) NOT NULL,
    [Timing] nvarchar(100) NULL,
    CONSTRAINT [PK_PhaseSupplements] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseSupplements_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_PhaseSupplements_Group] CHECK ([Group] IN ('PreWorkout', 'PostWorkout', 'Vitamin', 'Micronutrient'))
);
GO
CREATE INDEX [IX_PhaseSupplements_PhaseId] ON [PhaseSupplements] ([PhaseId]);
GO
