-- Rollback v0.13.0-0001 (tuân thủ 0 đã đổi NULL không khôi phục — tech-design §8)
ALTER TABLE [CheckIns] DROP CONSTRAINT IF EXISTS [CK_CheckIns_Adherence];
GO
ALTER TABLE [CheckIns] DROP COLUMN IF EXISTS [Note];
GO
DROP INDEX IF EXISTS [IX_SetLogs_ExerciseId] ON [SetLogs];
GO
DROP INDEX IF EXISTS [UX_SetLogs_ExerciseLogId_SetNumber] ON [SetLogs];
GO
ALTER TABLE [SetLogs] DROP CONSTRAINT IF EXISTS [FK_SetLogs_ExerciseLogs_ExerciseLogId], [CK_SetLogs_SetNumber];
GO
ALTER TABLE [SetLogs] DROP COLUMN IF EXISTS [ExerciseLogId], [SetNumber];
GO
DROP TABLE IF EXISTS [ExerciseLogs];
GO
ALTER TABLE [SessionLogs] DROP COLUMN IF EXISTS [OriginDate];
GO
