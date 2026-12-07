-- v0.11.0-0001: dữ liệu theo dõi tối thiểu (F08)
-- @ADR-f08-dashboard-tien-do-001: chỉ cột F08 đọc; F12 (nhật ký, check-in), F09 (review), F11 (dời buổi) thêm cột + lệnh ghi bằng changeset mới.
-- @ADR-f08-dashboard-tien-do-002: nhật ký gắn ngày tập thực tế — mỗi phase mỗi ngày tối đa một nhật ký; dời buổi là một dòng SessionMoves.
CREATE TABLE [SessionLogs] (
    [Id] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Date] date NOT NULL,
    [SessionName] nvarchar(100) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_SessionLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SessionLogs_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Students] ([Id]),
    CONSTRAINT [FK_SessionLogs_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]),
    CONSTRAINT [CK_SessionLogs_Status] CHECK ([Status] IN ('Draft', 'Completed', 'Skipped'))
);
GO
-- @ADR-f08-dashboard-tien-do-002: mỗi phase mỗi ngày tối đa một nhật ký (F12 không ghi trùng được)
CREATE UNIQUE INDEX [UX_SessionLogs_PhaseId_Date] ON [SessionLogs] ([PhaseId], [Date]);
GO
-- NFR-f08-dashboard-tien-do-001: dashboard đọc nhật ký hai ngày qua + hoạt động gần nhất theo học viên
CREATE INDEX [IX_SessionLogs_StudentId_Date] ON [SessionLogs] ([StudentId], [Date]) INCLUDE ([Status], [UpdatedAt]);
GO
CREATE TABLE [SetLogs] (
    [Id] uniqueidentifier NOT NULL,
    [SessionLogId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [ExerciseId] uniqueidentifier NOT NULL,
    [ExerciseName] nvarchar(100) NOT NULL,
    [Kg] decimal(6,2) NULL,
    [Reps] int NULL,
    CONSTRAINT [PK_SetLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SetLogs_SessionLogs_SessionLogId] FOREIGN KEY ([SessionLogId]) REFERENCES [SessionLogs] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_SetLogs_Exercises_ExerciseId] FOREIGN KEY ([ExerciseId]) REFERENCES [Exercises] ([Id]),
    CONSTRAINT [CK_SetLogs_Kg] CHECK ([Kg] IS NULL OR [Kg] >= 0),
    CONSTRAINT [CK_SetLogs_Reps] CHECK ([Reps] IS NULL OR [Reps] >= 0)
);
GO
CREATE INDEX [IX_SetLogs_SessionLogId] ON [SetLogs] ([SessionLogId]);
GO
CREATE TABLE [CheckIns] (
    [Id] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [Date] date NOT NULL,
    [WeightKg] decimal(5,2) NULL,
    [Steps] int NULL,
    [SleepHours] decimal(4,2) NULL,
    [TrainingAdherence] tinyint NULL,
    [DietAdherence] tinyint NULL,
    [WaistCm] decimal(5,2) NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_CheckIns] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CheckIns_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Students] ([Id])
);
GO
-- @ADR-f08-dashboard-tien-do-001 (F12 BR-75): một check-in mỗi ngày
CREATE UNIQUE INDEX [UX_CheckIns_StudentId_Date] ON [CheckIns] ([StudentId], [Date]) INCLUDE ([UpdatedAt]);
GO
CREATE TABLE [WeeklyReviews] (
    [Id] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [WeekNumber] int NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [SubmittedAt] datetimeoffset NOT NULL,
    [RespondedAt] datetimeoffset NULL,
    CONSTRAINT [PK_WeeklyReviews] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_WeeklyReviews_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Students] ([Id]),
    CONSTRAINT [FK_WeeklyReviews_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]),
    CONSTRAINT [CK_WeeklyReviews_Status] CHECK ([Status] IN ('Submitted', 'Viewed', 'Responded', 'NeedsMoreInfo')),
    CONSTRAINT [CK_WeeklyReviews_WeekNumber] CHECK ([WeekNumber] >= 1)
);
GO
-- NFR-f08-dashboard-tien-do-001: dashboard đọc review Đã nộp theo học viên
CREATE INDEX [IX_WeeklyReviews_StudentId_Status] ON [WeeklyReviews] ([StudentId], [Status]) INCLUDE ([WeekNumber], [SubmittedAt]);
GO
CREATE TABLE [SessionMoves] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [FromDate] date NOT NULL,
    [ToDate] date NOT NULL,
    CONSTRAINT [PK_SessionMoves] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SessionMoves_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_SessionMoves_Dates] CHECK ([FromDate] <> [ToDate])
);
GO
-- @ADR-f08-dashboard-tien-do-002: mỗi buổi dự kiến (ngày gốc) dời tối đa một lần
CREATE UNIQUE INDEX [UX_SessionMoves_PhaseId_FromDate] ON [SessionMoves] ([PhaseId], [FromDate]);
GO
