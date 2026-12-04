-- v0.9.0-0001: vòng đời phase (F06a)
-- @BR-f06a-phat-hanh-vong-doi-020 @ADR-f06a-phat-hanh-vong-doi-012: ngày kết thúc thực tế (giờ VN), chỉ có khi Ended.
-- Mọi phase có trước F06a là Draft (F05 chưa có đường đổi trạng thái) nên không cần script dữ liệu.
ALTER TABLE [Phases] ADD [EndedOn] date NULL;
GO
ALTER TABLE [Phases] ADD CONSTRAINT [CK_Phases_EndedOn]
    CHECK (([Status] = 'Ended' AND [EndedOn] IS NOT NULL) OR ([Status] <> 'Ended' AND [EndedOn] IS NULL));
GO
-- @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: tối đa một phase Đang chạy mỗi chương trình (lưới an toàn dưới khoá
-- UPDLOCK trên Programs). F10 thêm Paused phải đổi filter thành [Status] IN ('Running','Paused').
CREATE UNIQUE INDEX [UX_Phases_ProgramId_Running] ON [Phases] ([ProgramId]) WHERE [Status] = 'Running';
GO
-- @ADR-f06a-phat-hanh-vong-doi-005: worker tìm chương trình có phase Đã lên lịch đến hạn
CREATE INDEX [IX_Phases_Status_StartDate] ON [Phases] ([Status], [StartDate]) INCLUDE ([ProgramId]);
GO
