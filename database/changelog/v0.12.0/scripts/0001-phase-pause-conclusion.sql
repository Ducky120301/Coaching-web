-- v0.12.0-0001: F10 tổng kết, tạm dừng, gia hạn, chuyển phase
-- @ADR-f10-chuyen-phase-004: kết luận + lý do và mục tiêu phase tiếp theo lưu trên Phases (1–1 với phase), người / lúc sửa kết luận cuối
ALTER TABLE [Phases] ADD
    [Conclusion] nvarchar(2000) NULL,
    [NextPhaseNote] nvarchar(2000) NULL,
    [ConclusionUpdatedAt] datetimeoffset NULL,
    [ConclusionUpdatedByUserId] uniqueidentifier NULL;
GO
-- @ADR-f10-chuyen-phase-002: khoảng tạm dừng của phase (aggregate Phase sở hữu); ResumedOn NULL = đang dừng; [PausedOn, ResumedOn) là ngày dừng
CREATE TABLE [PhasePauses] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [PausedOn] date NOT NULL,
    [ResumedOn] date NULL,
    CONSTRAINT [PK_PhasePauses] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhasePauses_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [CK_PhasePauses_ResumedOn] CHECK ([ResumedOn] IS NULL OR [ResumedOn] >= [PausedOn])
);
GO
CREATE INDEX [IX_PhasePauses_PhaseId] ON [PhasePauses] ([PhaseId]) INCLUDE ([PausedOn], [ResumedOn]);
GO
-- @ADR-f10-chuyen-phase-002: mỗi phase tối đa một khoảng dừng đang mở
CREATE UNIQUE INDEX [UX_PhasePauses_PhaseId_Open] ON [PhasePauses] ([PhaseId]) WHERE [ResumedOn] IS NULL;
GO
-- @ADR-f10-chuyen-phase-001 NFR-f10-chuyen-phase-002: tối đa một phase sống (Đang chạy hoặc Tạm dừng) mỗi chương trình — thay index v0.9.0
DROP INDEX [UX_Phases_ProgramId_Running] ON [Phases];
GO
CREATE UNIQUE INDEX [UX_Phases_ProgramId_Live] ON [Phases] ([ProgramId]) WHERE [Status] IN ('Running', 'Paused');
GO
