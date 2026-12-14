-- Rollback v0.14.0-0001 (bản nộp / phản hồi / nháp / hạn riêng mất; dòng WeeklyReviews giữ nguyên)
ALTER TABLE [Students] DROP CONSTRAINT [CK_Students_ReviewDeadline];
GO
ALTER TABLE [Students] DROP COLUMN [ReviewDeadlineOffsetDays], [ReviewDeadlineTime];
GO
DROP TABLE [WeeklyReviewDrafts];
GO
DROP TABLE [WeeklyReviewResponses];
GO
DROP TABLE [WeeklyReviewSubmissions];
GO
DROP INDEX [UX_WeeklyReviews_StudentId_PhaseId_WeekNumber] ON [WeeklyReviews];
GO
ALTER TABLE [WeeklyReviews] DROP CONSTRAINT [DF_WeeklyReviews_IsLate], [DF_WeeklyReviews_LatestNumber];
GO
ALTER TABLE [WeeklyReviews] DROP COLUMN [DeadlineAt], [IsLate], [LatestNumber];
GO
