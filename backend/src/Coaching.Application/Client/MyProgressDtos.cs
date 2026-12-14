namespace Coaching.Application.Client;

// @ADR-f13-tien-do-hoc-vien-005: DTO RIÊNG phía học viên — không có lý do, người sửa, số bản, Id phiên bản, mục tiêu phase, phase Nháp
// (NFR-f13-tien-do-hoc-vien-002). Ngày nghiệp vụ là DateOnly (JSON "yyyy-MM-dd"). Không property nào chứa "Note" (ClientDtoTests).

/// <summary>Stage = "Ended" | "Running" | "Paused" | "Scheduled".</summary>
public sealed record MyProgressPhaseDto(int Number, string Name, string Stage, DateOnly Start, DateOnly? End, int Weeks, int? Week, int? OverdueDays,
    DateOnly? PausedSince, int? WaitsForNumber, bool IsCurrent);

public sealed record MyTrendWeekDto(int PhaseNumber, int Week, decimal? Weight, decimal? Steps, decimal? Sleep);

public sealed record MyTrendRemarksDto(string? Weight, string? Steps, string? Sleep);

public sealed record MyTrendDto(IReadOnlyList<MyTrendWeekDto> Weeks, MyTrendRemarksDto Remarks);

/// <summary>Kind = "Published" | "Changed"; CreatedOn = ngày (giờ VN) coach tạo phiên bản, null với mốc phát hành.</summary>
public sealed record MyMilestoneDto(DateOnly EffectiveDate, string Kind, IReadOnlyList<string> Lines, DateOnly? CreatedOn);

/// <summary>GET /api/client/me/progress — ADR-f13-tien-do-hoc-vien-001.</summary>
public sealed record MyProgressDto(DateOnly Today, DateOnly? ProgramStart, IReadOnlyList<MyProgressPhaseDto> Phases, MyTrendDto Trend,
    IReadOnlyList<MyMilestoneDto> Milestones);
