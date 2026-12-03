-- v0.8.0-0003: chỉ tiêu hoạt động + chỉ số check-in trên Phases (F05b)
-- @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-036: mỗi chỉ tiêu = Kind (Exact/Range/AtLeast) + From + To,
-- đều NULL = chưa đặt; bước số nguyên (int), ngủ/nước/muối decimal(9,1) — không có mức trần nghiệp vụ (OQ-16); cân nặng là chữ ≤ 200 (BR-f05b-thuc-don-chi-tieu-042)
-- @ADR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-043 @BR-f05b-thuc-don-chi-tieu-046: tập cờ 5 chỉ số, DEFAULT 15 = Cân nặng|Bước|Ngủ|Tuân thủ
-- → phase có trước F05b nhận mặc định của phase mới (NFR-f05b-thuc-don-chi-tieu-003), không cần script dữ liệu
ALTER TABLE [Phases] ADD
    [StepsKind] nvarchar(10) NULL,
    [StepsFrom] int NULL,
    [StepsTo] int NULL,
    [SleepKind] nvarchar(10) NULL,
    [SleepFrom] decimal(9,1) NULL,
    [SleepTo] decimal(9,1) NULL,
    [WaterKind] nvarchar(10) NULL,
    [WaterFrom] decimal(9,1) NULL,
    [WaterTo] decimal(9,1) NULL,
    [SaltKind] nvarchar(10) NULL,
    [SaltFrom] decimal(9,1) NULL,
    [SaltTo] decimal(9,1) NULL,
    [WeightTarget] nvarchar(200) NULL,
    [CheckInMetrics] tinyint NOT NULL CONSTRAINT [DF_Phases_CheckInMetrics] DEFAULT 15;
GO
ALTER TABLE [Phases] ADD
    CONSTRAINT [CK_Phases_CheckInMetrics] CHECK ([CheckInMetrics] BETWEEN 0 AND 31),
    CONSTRAINT [CK_Phases_StepsKind] CHECK ([StepsKind] IN ('Exact', 'Range', 'AtLeast')),
    CONSTRAINT [CK_Phases_SleepKind] CHECK ([SleepKind] IN ('Exact', 'Range', 'AtLeast')),
    CONSTRAINT [CK_Phases_WaterKind] CHECK ([WaterKind] IN ('Exact', 'Range', 'AtLeast')),
    CONSTRAINT [CK_Phases_SaltKind] CHECK ([SaltKind] IN ('Exact', 'Range', 'AtLeast'));
GO
