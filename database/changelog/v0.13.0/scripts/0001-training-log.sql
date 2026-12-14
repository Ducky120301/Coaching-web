-- v0.13.0-0001: nhật ký buổi tập + check-in ngày (F12)
-- @ADR-f12-nhat-ky-checkin-001: ngày gốc + bản chụp chỉ tiêu từng bài lúc tạo nhật ký
ALTER TABLE [SessionLogs] ADD [OriginDate] date NULL;
GO
CREATE TABLE [ExerciseLogs] (
    [Id] uniqueidentifier NOT NULL,
    [SessionLogId] uniqueidentifier NOT NULL,
    [Slot] int NOT NULL,
    [ExerciseId] uniqueidentifier NOT NULL,
    [ExerciseName] nvarchar(100) NOT NULL,
    [VideoUrl] nvarchar(2048) NULL,
    [PlannedSets] int NOT NULL,
    [PlannedReps] nvarchar(10) NOT NULL,
    [PlannedRir] nvarchar(10) NOT NULL,
    [RestSeconds] int NOT NULL,
    [CoachNote] nvarchar(500) NULL,
    [ActualRir] tinyint NULL,
    [Note] nvarchar(500) NULL,
    CONSTRAINT [PK_ExerciseLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ExerciseLogs_SessionLogs_SessionLogId] FOREIGN KEY ([SessionLogId]) REFERENCES [SessionLogs] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ExerciseLogs_Exercises_ExerciseId] FOREIGN KEY ([ExerciseId]) REFERENCES [Exercises] ([Id]),
    CONSTRAINT [CK_ExerciseLogs_ActualRir] CHECK ([ActualRir] IS NULL OR [ActualRir] BETWEEN 0 AND 4)
);
GO
CREATE UNIQUE INDEX [UX_ExerciseLogs_SessionLogId_Slot] ON [ExerciseLogs] ([SessionLogId], [Slot]);
GO
-- @ADR-f12-nhat-ky-checkin-002: set khoá theo (bài, số set). FK NO ACTION — tránh multiple cascade paths; set xoá theo SessionLogs
ALTER TABLE [SetLogs] ADD [ExerciseLogId] uniqueidentifier NULL, [SetNumber] int NULL;
GO
ALTER TABLE [SetLogs] ADD
    CONSTRAINT [FK_SetLogs_ExerciseLogs_ExerciseLogId] FOREIGN KEY ([ExerciseLogId]) REFERENCES [ExerciseLogs] ([Id]),
    CONSTRAINT [CK_SetLogs_SetNumber] CHECK ([SetNumber] IS NULL OR [SetNumber] BETWEEN 1 AND 10);
GO
CREATE UNIQUE INDEX [UX_SetLogs_ExerciseLogId_SetNumber] ON [SetLogs] ([ExerciseLogId], [SetNumber]) WHERE [ExerciseLogId] IS NOT NULL;
GO
-- @BR-f12-nhat-ky-checkin-025: lần tập trước theo bài thư viện
CREATE INDEX [IX_SetLogs_ExerciseId] ON [SetLogs] ([ExerciseId]) INCLUDE ([SessionLogId], [Position], [Kg], [Reps]);
GO
-- @ADR-f12-nhat-ky-checkin-006: ghi chú check-in; tuân thủ 1–10 (0 cũ — chỉ dữ liệu test — thành chưa nhập)
ALTER TABLE [CheckIns] ADD [Note] nvarchar(1000) NULL;
GO
UPDATE [CheckIns] SET [TrainingAdherence] = NULL WHERE [TrainingAdherence] = 0;
GO
UPDATE [CheckIns] SET [DietAdherence] = NULL WHERE [DietAdherence] = 0;
GO
ALTER TABLE [CheckIns] ADD CONSTRAINT [CK_CheckIns_Adherence] CHECK (
    ([TrainingAdherence] IS NULL OR [TrainingAdherence] BETWEEN 1 AND 10) AND ([DietAdherence] IS NULL OR [DietAdherence] BETWEEN 1 AND 10));
GO
