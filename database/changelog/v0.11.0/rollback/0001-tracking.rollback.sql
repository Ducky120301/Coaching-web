-- Rollback v0.11.0-0001: bỏ 5 bảng theo dõi (index và ràng buộc đi theo bảng; SetLogs trước SessionLogs vì FK)
DROP TABLE IF EXISTS [SetLogs];
GO
DROP TABLE IF EXISTS [SessionLogs];
GO
DROP TABLE IF EXISTS [CheckIns];
GO
DROP TABLE IF EXISTS [WeeklyReviews];
GO
DROP TABLE IF EXISTS [SessionMoves];
GO
