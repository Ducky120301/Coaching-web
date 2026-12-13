-- Rollback v0.12.0-0001: chỉ an toàn khi không còn phase Paused (UX_Phases_ProgramId_Running không phủ Paused — tech-design §8)
DROP INDEX IF EXISTS [UX_Phases_ProgramId_Live] ON [Phases];
GO
CREATE UNIQUE INDEX [UX_Phases_ProgramId_Running] ON [Phases] ([ProgramId]) WHERE [Status] = 'Running';
GO
DROP TABLE IF EXISTS [PhasePauses];
GO
ALTER TABLE [Phases] DROP COLUMN IF EXISTS [Conclusion], [NextPhaseNote], [ConclusionUpdatedAt], [ConclusionUpdatedByUserId];
GO
