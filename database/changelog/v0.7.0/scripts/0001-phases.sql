-- v0.7.0-0001: chương trình, phase, buổi tập, bài trong buổi (F05a)
-- @ADR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-001: một chương trình cho mỗi học viên
CREATE TABLE [Programs] (
    [Id] uniqueidentifier NOT NULL,
    [CoachId] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL CONSTRAINT [DF_Programs_CreatedAt] DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT [PK_Programs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Programs_Coaches_CoachId] FOREIGN KEY ([CoachId]) REFERENCES [Coaches] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Programs_Students_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Students] ([Id]) ON DELETE NO ACTION
);
GO
CREATE UNIQUE INDEX [IX_Programs_StudentId] ON [Programs] ([StudentId]);
GO
CREATE INDEX [IX_Programs_CoachId] ON [Programs] ([CoachId]);
GO
-- @ADR-f05a-phase-buoi-tap-001: phase; Status lưu mã enum dạng chuỗi (@ADR-f05a-phase-buoi-tap-007); Version chặn ghi đè
-- khi lưu nháp (rowversion). Số tuần 1–52 (@BR-f05a-phase-buoi-tap-005), số buổi mỗi tuần 1–7
CREATE TABLE [Phases] (
    [Id] uniqueidentifier NOT NULL,
    [ProgramId] uniqueidentifier NOT NULL,
    [CoachId] uniqueidentifier NOT NULL,
    [StudentId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [StartDate] date NOT NULL,
    [Weeks] int NOT NULL,
    [SessionsPerWeek] int NOT NULL,
    [Goal] nvarchar(200) NULL,
    [ScheduleNote] nvarchar(2000) NULL,
    [Status] nvarchar(20) NOT NULL,
    [Version] rowversion NOT NULL,
    CONSTRAINT [PK_Phases] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Phases_Programs_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [Programs] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [CK_Phases_Weeks] CHECK ([Weeks] BETWEEN 1 AND 52),
    CONSTRAINT [CK_Phases_SessionsPerWeek] CHECK ([SessionsPerWeek] BETWEEN 1 AND 7)
);
GO
-- @BR-f05a-phase-buoi-tap-008: kiểm chồng ngày trong cùng chương trình
CREATE INDEX [IX_Phases_ProgramId_StartDate] ON [Phases] ([ProgramId], [StartDate]);
GO
-- Danh sách phase của học viên (màn Giáo án)
CREATE INDEX [IX_Phases_StudentId_StartDate] ON [Phases] ([StudentId], [StartDate]);
GO
-- @ADR-f05a-phase-buoi-tap-002: lịch tuần mẫu = Weekday của buổi (0 = Thứ Hai … 6 = Chủ nhật, NULL = chưa xếp ngày);
-- mỗi thứ tối đa một buổi = unique lọc (PhaseId, Weekday). Thời lượng dự kiến 45/60/75 phút hoặc NULL.
CREATE TABLE [PhaseSessions] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Type] nvarchar(20) NULL,
    [MuscleGroups] nvarchar(200) NULL,
    [DurationMinutes] int NULL,
    [Note] nvarchar(2000) NULL,
    [Weekday] tinyint NULL,
    CONSTRAINT [PK_PhaseSessions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseSessions_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_PhaseSessions_Weekday] CHECK ([Weekday] BETWEEN 0 AND 6),
    CONSTRAINT [CK_PhaseSessions_DurationMinutes] CHECK ([DurationMinutes] IN (45, 60, 75))
);
GO
CREATE INDEX [IX_PhaseSessions_PhaseId] ON [PhaseSessions] ([PhaseId]);
GO
CREATE UNIQUE INDEX [IX_PhaseSessions_PhaseId_Weekday] ON [PhaseSessions] ([PhaseId], [Weekday]) WHERE [Weekday] IS NOT NULL;
GO
-- @ADR-f05a-phase-buoi-tap-005 @BR-f05a-phase-buoi-tap-032: bản chụp tên/nhóm cơ/dụng cụ/link video lúc thêm;
-- @ADR-f05a-phase-buoi-tap-004: liều (Sets, mã Reps, mã RIR, nghỉ giây) — chỉ lưu RIR;
-- @ADR-f05a-phase-buoi-tap-006 @BR-f05a-phase-buoi-tap-033: FK tới thư viện NO ACTION — bài đang dùng không xoá được
CREATE TABLE [SessionExercises] (
    [Id] uniqueidentifier NOT NULL,
    [SessionId] uniqueidentifier NOT NULL,
    [Position] int NOT NULL,
    [ExerciseId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [MuscleGroup] nvarchar(100) NOT NULL,
    [Equipment] nvarchar(100) NOT NULL,
    [VideoUrl] nvarchar(2048) NULL,
    [Sets] tinyint NOT NULL,
    [Reps] nvarchar(10) NOT NULL,
    [Rir] nvarchar(5) NOT NULL,
    [RestSeconds] smallint NOT NULL,
    [Note] nvarchar(500) NULL,
    CONSTRAINT [PK_SessionExercises] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SessionExercises_PhaseSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [PhaseSessions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_SessionExercises_Exercises_ExerciseId] FOREIGN KEY ([ExerciseId]) REFERENCES [Exercises] ([Id]) ON DELETE NO ACTION
);
GO
CREATE INDEX [IX_SessionExercises_SessionId] ON [SessionExercises] ([SessionId]);
GO
-- @ADR-f05a-phase-buoi-tap-006: "bài có đang dùng không" = 1 truy vấn theo ExerciseId
CREATE INDEX [IX_SessionExercises_ExerciseId] ON [SessionExercises] ([ExerciseId]);
GO
