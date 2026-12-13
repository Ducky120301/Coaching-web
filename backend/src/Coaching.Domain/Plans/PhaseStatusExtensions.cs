namespace Coaching.Domain.Plans;

public static class PhaseStatusExtensions
{
    /// <summary>
    /// @ADR-f10-chuyen-phase-001: phase "sống" chiếm chương trình — mỗi chương trình tối đa một (UX_Phases_ProgramId_Live); phase Đã lên lịch không tự
    /// chạy, phát hành từ hôm nay trở về trước bị từ chối, chồng ngày được kiểm khi chương trình có phase sống (@BR-f10-chuyen-phase-016
    /// @BR-f10-chuyen-phase-017).
    /// </summary>
    public static bool IsLive(this PhaseStatus status) => status is PhaseStatus.Running or PhaseStatus.Paused;
}
