-- v0.10.0-0001: phiên bản giáo án (F06b)
-- @ADR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-004: mỗi phiên bản lưu bản chụp JSON trọn nội dung (Content) và tóm tắt (Changes).
-- Phase Running có trước v0.10.0 (chỉ dữ liệu QA) KHÔNG được sinh Bản 1 ở đây (PO chốt không chuyển đổi dữ liệu) — lần tạo phiên bản đầu sinh
-- Bản 1 từ nội dung hiện tại (OQ-T3).
CREATE TABLE [PhaseVersions] (
    [Id] uniqueidentifier NOT NULL,
    [PhaseId] uniqueidentifier NOT NULL,
    [Number] int NOT NULL,
    [EffectiveDate] date NOT NULL,
    [Reason] nvarchar(500) NOT NULL,
    [Changes] nvarchar(max) NOT NULL,
    [Content] nvarchar(max) NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [CreatedByUserId] uniqueidentifier NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [UpdatedAt] datetimeoffset NULL,
    CONSTRAINT [PK_PhaseVersions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PhaseVersions_Phases_PhaseId] FOREIGN KEY ([PhaseId]) REFERENCES [Phases] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [UX_PhaseVersions_PhaseId_Number] UNIQUE ([PhaseId], [Number])
);
GO
-- @BR-f06b-phien-ban-giao-an-011 NFR-f06b-phien-ban-giao-an-002: hai phiên bản còn hiệu lực của một phase không cùng ngày (lưới an toàn dưới khoá)
CREATE UNIQUE INDEX [UX_PhaseVersions_PhaseId_EffectiveDate] ON [PhaseVersions] ([PhaseId], [EffectiveDate]) WHERE [Status] IN ('Pending', 'Applied');
GO
-- @BR-f06b-phien-ban-giao-an-012 NFR-f06b-phien-ban-giao-an-002: tối đa một phiên bản chờ mỗi phase
CREATE UNIQUE INDEX [UX_PhaseVersions_PhaseId_Pending] ON [PhaseVersions] ([PhaseId]) WHERE [Status] = 'Pending';
GO
-- @ADR-f06b-phien-ban-giao-an-003: worker tìm phiên bản chờ tới hạn
CREATE INDEX [IX_PhaseVersions_Status_EffectiveDate] ON [PhaseVersions] ([Status], [EffectiveDate]) INCLUDE ([PhaseId]);
GO
