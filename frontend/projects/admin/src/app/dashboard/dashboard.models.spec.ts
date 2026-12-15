import { describe, expect, it } from 'vitest';
import {
  CoachTask, DashboardRow, activityText, asGroup, dotColor, positionText, rowAction, taskText, tasksText,
} from './dashboard.models';

const task = (kind: CoachTask['kind'], extra: Partial<CoachTask> = {}): CoachTask =>
  ({ kind, weeks: null, days: null, sessions: null, nextPhase: null, ...extra });

const row = (tasks: CoachTask[]): DashboardRow => ({
  studentId: 's1', fullName: 'Hoàng Minh Đức', email: 'duc.hoang@gmail.com', status: 'active', coachingStatus: 'Active',
  accountStatus: 'Activated', phase: null, position: { kind: 'none', week: null, weeks: null, from: null, to: null, date: null, days: null },
  tasks, lastActivity: null,
});

describe('dashboard.models', () => {
  // @ADR-f08-dashboard-tien-do-006 @BR-f08-dashboard-tien-do-003 @BR-f08-dashboard-tien-do-008: mã + tham số → câu
  it('turns task codes into the Vietnamese task sentences', () => {
    expect(taskText(task('review', { weeks: [2] }))).toBe('Review tuần 2 chờ xem');
    expect(taskText(task('review', { weeks: [2, 3] }))).toBe('2 review chờ xem (tuần 2, 3)');
    expect(taskText(task('overdue', { days: 2, nextPhase: { name: 'Phase 3', status: 'Scheduled' } }))).toBe('Quá 2 ngày, Phase 3 đã lên lịch');
    expect(taskText(task('overdue', { days: 1, nextPhase: { name: 'Phase 3', status: 'Draft' } }))).toBe('Quá 1 ngày, Phase 3 đang nháp');
    // PO chốt 2026-12-15: tên phase nguyên văn như coach đặt
    expect(taskText(task('overdue', { days: 1, nextPhase: { name: 'QA Phase 3', status: 'Draft' } }))).toBe('Quá 1 ngày, QA Phase 3 đang nháp');
    expect(taskText(task('overdue', { days: 1 }))).toBe('Quá 1 ngày');
    expect(taskText(task('missingCheckIn', { days: 2 }))).toBe('Thiếu check-in 2 ngày');
    expect(taskText(task('missingLog', { sessions: 1 }))).toBe('Thiếu nhật ký 1 buổi');
    expect(taskText(task('noPhase'))).toBe('Chưa có phase nào');
    expect(taskText(task('pending'))).toBe('Chưa kích hoạt tài khoản');
  });

  // @BR-f08-dashboard-tien-do-010: nối theo thứ tự, câu sau viết thường; không việc → "Không có việc"
  it('joins tasks in order and says there is nothing to do', () => {
    expect(tasksText([task('ending'), task('noNext')])).toBe('Sắp hết phase, chưa có phase kế tiếp');
    expect(tasksText([])).toBe('Không có việc');
  });

  // @BR-f08-dashboard-tien-do-017
  it('describes the phase position', () => {
    const p = { kind: 'week', week: 2, weeks: 4, from: '2026-11-17', to: '2026-11-23', date: null, days: null } as const;
    expect(positionText(p)).toBe('Tuần 2/4, 17–23/11');
    expect(positionText({ ...p, from: '2026-11-28', to: '2026-12-04' })).toBe('Tuần 2/4, 28/11–04/12');
    expect(positionText({ ...p, kind: 'lastWeek', week: 4, date: '2026-11-29' })).toBe('Tuần 4/4, kết thúc 29/11');
    expect(positionText({ ...p, kind: 'startsOn', date: '2026-12-01' })).toBe('Bắt đầu 01/12');
    expect(positionText({ ...p, kind: 'overdue', days: 2 })).toBe('Quá hạn 2 ngày');
    expect(positionText({ ...p, kind: 'paused', date: '2026-11-15' })).toBe('Tạm dừng từ 15/11');
    expect(positionText({ ...p, kind: 'none' })).toBe('Chưa có phase');
  });

  // @BR-f08-dashboard-tien-do-016
  it('describes the last activity relative to today', () => {
    const today = '2026-11-23';
    expect(activityText({ kind: 'review', week: 2, session: null, at: '2026-11-23T00:30:00+00:00' }, today)).toBe('Nộp review tuần 2 07:30 hôm nay');
    expect(activityText({ kind: 'checkIn', week: null, session: null, at: '2026-11-22T13:40:00+00:00' }, today)).toBe('Check-in 20:40 hôm qua');
    expect(activityText({ kind: 'log', week: null, session: 'Pull', at: '2026-11-20T12:00:00+00:00' }, today)).toBe('Ghi Pull 20/11');
    expect(activityText({ kind: 'credentialsSent', week: null, session: null, at: '2026-11-20T03:00:00+00:00' }, today))
      .toBe('Gửi thông tin đăng nhập 20/11');
    expect(activityText(null, today)).toBe('Chưa có hoạt động');
  });

  // @BR-f09-review-tuan-058 @ADR-f09-review-tuan-011: "Mở review" → review nộp sớm nhất
  it('Mở review dẫn thẳng vào review', () => {
    expect(rowAction(row([{ ...task('review', { weeks: [2] }), review: { phaseId: 'p2', week: 2 } }])))
      .toEqual({ label: 'Mở review', link: ['/hoc-vien', 's1', 'review', 'p2', 2], primary: true });
  });

  // Change 2026-12-15-gui-thong-tin-lan-dau-tren-dashboard: chưa gửi thông tin đăng nhập lần nào → "Gửi thông tin", đã gửi → "Gửi lại thông tin"
  it('offers "Gửi thông tin" to a pending student whose credentials were never sent', () => {
    expect(rowAction(row([task('pending')]))).toEqual({ label: 'Gửi thông tin', link: ['/hoc-vien', 's1'], primary: false });
  });

  it('picks the row action and dot colour from the first task', () => {
    expect(rowAction(row([task('review', { weeks: [2] }), task('missingCheckIn', { days: 1 })])))
      .toEqual({ label: 'Mở review', link: ['/hoc-vien', 's1', 'review'], primary: true });
    expect(rowAction(row([task('ending'), task('noNext')]))).toEqual({ label: 'Soạn phase', link: ['/hoc-vien', 's1', 'giao-an'], primary: false });
    expect(rowAction(row([task('ending')]))).toEqual({ label: 'Tổng kết phase', link: ['/hoc-vien', 's1', 'giao-an'], primary: false });
    expect(rowAction(row([task('missingLog', { sessions: 2 })]))).toEqual({ label: 'Xem hồ sơ', link: ['/hoc-vien', 's1'], primary: false });
    expect(rowAction({ ...row([task('pending')]), lastActivity: { kind: 'credentialsSent', week: null, session: null, at: '2026-11-20T03:00:00Z' } }))
      .toEqual({ label: 'Gửi lại thông tin', link: ['/hoc-vien', 's1'], primary: false });
    expect(rowAction(row([]))).toEqual({ label: 'Xem hồ sơ', link: ['/hoc-vien', 's1'], primary: false });
    expect(dotColor([task('missingLog', { sessions: 1 }), task('review', { weeks: [1] })])).toBe('var(--primary)');
    expect(dotColor([task('missingCheckIn', { days: 1 })])).toBe('var(--warn)');
    expect(dotColor([task('noNext')])).toBe('var(--alert)');
    expect(dotColor([task('pending')])).toBe('var(--muted)');
    expect(dotColor([])).toBe('transparent');
  });

  it('reads the group from the query string, unknown → all', () => {
    expect(asGroup('review')).toBe('review');
    expect(asGroup('xyz')).toBe('all');
    expect(asGroup(null)).toBe('all');
  });
});
