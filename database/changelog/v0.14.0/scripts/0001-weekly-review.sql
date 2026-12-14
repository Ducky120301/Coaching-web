-- v0.14.0-0001: review tuần (F09)
-- @ADR-f09-review-tuan-001 @ADR-f09-review-tuan-002 @ADR-f09-review-tuan-010 NFR-f09-review-tuan-004
ALTER TABLE [WeeklyReviews] ADD [DeadlineAt] datetimeoffset NULL, [IsLate] bit NOT NULL CONSTRAINT [DF_WeeklyReviews_IsLate] DEFAULT 0,
  [LatestNumber] int NOT NULL CONSTRAINT [DF_WeeklyReviews_LatestNumber] DEFAULT 1;
GO
-- NFR-f09-review-tuan-004: một review mỗi (học viên, phase, tuần)
CREATE UNIQUE INDEX [UX_WeeklyReviews_StudentId_PhaseId_WeekNumber] ON [WeeklyReviews]([StudentId],[PhaseId],[WeekNumber]);
GO
-- @ADR-f09-review-tuan-001: các bản nộp bất biến (video theo bài + bản chụp số liệu là JSON)
CREATE TABLE [WeeklyReviewSubmissions] (
  [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_WeeklyReviewSubmissions] PRIMARY KEY,
  [WeeklyReviewId] uniqueidentifier NOT NULL CONSTRAINT [FK_WeeklyReviewSubmissions_WeeklyReviews] REFERENCES [WeeklyReviews]([Id]) ON DELETE CASCADE,
  [Number] int NOT NULL, [SubmittedAt] datetimeoffset NOT NULL,
  [Stress] tinyint NULL CONSTRAINT [CK_WeeklyReviewSubmissions_Stress] CHECK ([Stress] IS NULL OR [Stress] BETWEEN 1 AND 10),
  [Note] nvarchar(2000) NULL, [PhotoUrl] nvarchar(2048) NULL, [PhotoMark] nvarchar(10) NOT NULL CONSTRAINT [DF_WeeklyReviewSubmissions_PhotoMark] DEFAULT 'Unchecked',
  [Videos] nvarchar(max) NOT NULL CONSTRAINT [DF_WeeklyReviewSubmissions_Videos] DEFAULT '[]', [Snapshot] nvarchar(max) NULL);
GO
CREATE UNIQUE INDEX [UX_WeeklyReviewSubmissions_ReviewId_Number] ON [WeeklyReviewSubmissions]([WeeklyReviewId],[Number]);
GO
-- @ADR-f09-review-tuan-001: hành động coach (phản hồi / yêu cầu bổ sung) trên một bản
CREATE TABLE [WeeklyReviewResponses] (
  [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_WeeklyReviewResponses] PRIMARY KEY,
  [WeeklyReviewId] uniqueidentifier NOT NULL CONSTRAINT [FK_WeeklyReviewResponses_WeeklyReviews] REFERENCES [WeeklyReviews]([Id]) ON DELETE CASCADE,
  [Kind] nvarchar(10) NOT NULL CONSTRAINT [CK_WeeklyReviewResponses_Kind] CHECK ([Kind] IN ('Responded','MoreInfo')),
  [SubmissionNumber] int NOT NULL, [At] datetimeoffset NOT NULL, [ByUserId] uniqueidentifier NOT NULL,
  [WeekComment] nvarchar(2000) NULL, [ExerciseComments] nvarchar(max) NOT NULL CONSTRAINT [DF_WeeklyReviewResponses_ExerciseComments] DEFAULT '[]',
  [InternalNote] nvarchar(2000) NULL, [Items] nvarchar(max) NOT NULL CONSTRAINT [DF_WeeklyReviewResponses_Items] DEFAULT '[]');
GO
CREATE INDEX [IX_WeeklyReviewResponses_ReviewId] ON [WeeklyReviewResponses]([WeeklyReviewId]);
GO
-- @ADR-f09-review-tuan-002: nháp là bảng riêng, không phải bản nộp
CREATE TABLE [WeeklyReviewDrafts] (
  [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_WeeklyReviewDrafts] PRIMARY KEY,
  [StudentId] uniqueidentifier NOT NULL CONSTRAINT [FK_WeeklyReviewDrafts_Students] REFERENCES [Students]([Id]),
  [PhaseId] uniqueidentifier NOT NULL CONSTRAINT [FK_WeeklyReviewDrafts_Phases] REFERENCES [Phases]([Id]),
  [WeekNumber] int NOT NULL, [Stress] tinyint NULL CONSTRAINT [CK_WeeklyReviewDrafts_Stress] CHECK ([Stress] IS NULL OR [Stress] BETWEEN 1 AND 10),
  [Note] nvarchar(2000) NULL, [PhotoUrl] nvarchar(2048) NULL, [Videos] nvarchar(max) NOT NULL CONSTRAINT [DF_WeeklyReviewDrafts_Videos] DEFAULT '[]',
  [UpdatedAt] datetimeoffset NOT NULL);
GO
CREATE UNIQUE INDEX [UX_WeeklyReviewDrafts_StudentId_PhaseId_WeekNumber] ON [WeeklyReviewDrafts]([StudentId],[PhaseId],[WeekNumber]);
GO
-- @ADR-f09-review-tuan-010: hạn review riêng (null cả hai = mặc định 23:59 ngày cuối tuần)
ALTER TABLE [Students] ADD [ReviewDeadlineOffsetDays] tinyint NULL, [ReviewDeadlineTime] time(0) NULL,
  CONSTRAINT [CK_Students_ReviewDeadline] CHECK (([ReviewDeadlineOffsetDays] IS NULL AND [ReviewDeadlineTime] IS NULL)
    OR ([ReviewDeadlineOffsetDays] BETWEEN 0 AND 6 AND [ReviewDeadlineTime] IS NOT NULL));
GO
-- review F08 cũ (chỉ dữ liệu test): một bản 1 không có bản chụp, không stress
INSERT INTO [WeeklyReviewSubmissions]([Id],[WeeklyReviewId],[Number],[SubmittedAt])
  SELECT NEWID(), [Id], 1, [SubmittedAt] FROM [WeeklyReviews]
  WHERE NOT EXISTS (SELECT 1 FROM [WeeklyReviewSubmissions] x WHERE x.[WeeklyReviewId] = [WeeklyReviews].[Id]);
GO
-- review F08 cũ: hành động coach cũ thành một phản hồi rỗng (người thực hiện = coach của học viên)
INSERT INTO [WeeklyReviewResponses]([Id],[WeeklyReviewId],[Kind],[SubmissionNumber],[At],[ByUserId])
  SELECT NEWID(), r.[Id], CASE r.[Status] WHEN 'Responded' THEN 'Responded' ELSE 'MoreInfo' END, 1, r.[RespondedAt], c.[UserId]
  FROM [WeeklyReviews] r JOIN [Students] s ON s.[Id] = r.[StudentId] JOIN [Coaches] c ON c.[Id] = s.[CoachId]
  WHERE r.[RespondedAt] IS NOT NULL AND r.[Status] IN ('Responded','NeedsMoreInfo')
    AND NOT EXISTS (SELECT 1 FROM [WeeklyReviewResponses] x WHERE x.[WeeklyReviewId] = r.[Id]);
GO
