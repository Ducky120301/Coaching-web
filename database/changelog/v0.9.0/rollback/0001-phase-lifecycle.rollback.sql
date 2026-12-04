-- Rollback v0.9.0-0001: bỏ index, CHECK rồi mới bỏ cột
DROP INDEX IF EXISTS [IX_Phases_Status_StartDate] ON [Phases];
GO
DROP INDEX IF EXISTS [UX_Phases_ProgramId_Running] ON [Phases];
GO
ALTER TABLE [Phases] DROP CONSTRAINT IF EXISTS [CK_Phases_EndedOn];
GO
ALTER TABLE [Phases] DROP COLUMN IF EXISTS [EndedOn];
GO
