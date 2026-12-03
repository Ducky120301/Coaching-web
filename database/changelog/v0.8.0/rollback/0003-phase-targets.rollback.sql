-- Rollback v0.8.0-0003: bỏ CHECK/DEFAULT có tên rồi mới bỏ cột
ALTER TABLE [Phases] DROP CONSTRAINT IF EXISTS [CK_Phases_SaltKind], [CK_Phases_WaterKind], [CK_Phases_SleepKind], [CK_Phases_StepsKind], [CK_Phases_CheckInMetrics], [DF_Phases_CheckInMetrics];
GO
ALTER TABLE [Phases] DROP COLUMN IF EXISTS [CheckInMetrics], [WeightTarget], [SaltTo], [SaltFrom], [SaltKind], [WaterTo], [WaterFrom], [WaterKind], [SleepTo], [SleepFrom], [SleepKind], [StepsTo], [StepsFrom], [StepsKind];
GO
