import { describe, expect, it } from 'vitest';
import { activityText, changeText, metricTarget, metricValue, perWeek, ratio, volumeKg } from './progress-format';
import { Activity } from './student.models';

const activity = (extra: Partial<Activity>): Activity => ({
  at: '2026-11-23T07:30:00+07:00', kind: 'reviewSubmitted', actor: 'student', week: null, date: null, session: null, sessionStatus: null,
  phaseName: null, action: null, label: null, to: null, accountEvent: null, ...extra,
});

describe('progress-format', () => {
  // @BR-f08-dashboard-tien-do-020: số kiểu Việt, không có giá trị → "—"
  it('formats metric values the Vietnamese way', () => {
    expect(metricValue('weight', 72.7)).toBe('72,7 kg');
    expect(metricValue('weight', 72)).toBe('72,0 kg'); // @BR-f14-chinh-hanh-vi-nho-018
    expect(metricValue('steps', 6666.67)).toBe('6.667');
    expect(metricValue('sleep', 7)).toBe('7,0 giờ'); // @BR-f14-chinh-hanh-vi-nho-018
    expect(metricValue('dietAdherence', 8.2)).toBe('8,2');
    expect(metricValue('sleep', null)).toBe('—');
  });

  // @BR-f14-chinh-hanh-vi-nho-018: đúng một chữ số thập phân (prototype AdHoSo "8,0", "7,0 giờ", "4,8"); bước số nguyên
  it('shows averages with exactly one decimal', () => {
    expect(metricValue('dietAdherence', 8)).toBe('8,0');
    expect(metricValue('sleep', 7)).toBe('7,0 giờ');
    expect(metricValue('weight', 72.66)).toBe('72,7 kg');
    expect(metricValue('steps', 9620)).toBe('9.620');
    expect(metricValue('weight', null)).toBe('—');
    expect(perWeek({ completed: 24, planned: 25 }, 5)).toBe('4,8');
    expect(perWeek({ completed: 20, planned: 20 }, 5)).toBe('4,0');
    expect(changeText(0.2, 'hours')).toBe('+0,2 giờ');
    expect(changeText(1, 'kg')).toBe('+1 kg'); // thay đổi giữ quy tắc cũ (spec OQ-07)
  });

  // @BR-f08-dashboard-tien-do-024: cân nặng nguyên văn, bước theo khoảng, tuân thủ "—"
  it('shows the target as the coach wrote it', () => {
    expect(metricTarget({ code: 'weight', target: null, targetText: 'Giảm 0,2–0,4 kg/tuần', average: 72.7, days: 5 })).toBe('Giảm 0,2–0,4 kg/tuần');
    expect(metricTarget({ code: 'steps', target: { kind: 'Range', from: 10000, to: 12000 }, targetText: null, average: 9620, days: 5 }))
      .toBe('10.000–12.000');
    expect(metricTarget({ code: 'sleep', target: { kind: 'AtLeast', from: 7, to: null }, targetText: null, average: null, days: 0 })).toBe('Từ 7 giờ');
    expect(metricTarget({ code: 'dietAdherence', target: null, targetText: null, average: 8.2, days: 5 })).toBe('—');
  });

  // @BR-f08-dashboard-tien-do-027: chênh lệch kèm đơn vị, % volume, hai tỉ lệ
  it('formats the changes between two phases', () => {
    expect(changeText(-0.8, 'kg')).toBe('−0,8 kg');
    expect(changeText(830, 'steps')).toBe('+830');
    expect(changeText(10.7, '%')).toBe('+10,7%');
    expect(changeText(0.2, 'hours')).toBe('+0,2 giờ');
    expect(changeText(null, 'kg')).toBe('—');
    expect(ratio({ planned: 20, completed: 19 })).toBe('19/20');
    expect(perWeek({ planned: 20, completed: 19 }, 4)).toBe('4,8');
    expect(volumeKg(1480)).toBe('1.480 kg');
  });

  // @BR-f08-dashboard-tien-do-028
  it('turns activities into sentences', () => {
    expect(activityText(activity({ kind: 'reviewSubmitted', week: 2 }))).toBe('Nộp review tuần 2');
    expect(activityText(activity({ kind: 'reviewResponded', actor: 'coach', week: 1 }))).toBe('Coach phản hồi review tuần 1');
    expect(activityText(activity({ kind: 'checkIn', date: '2026-11-23' }))).toBe('Check-in ngày 23/11');
    expect(activityText(activity({ kind: 'sessionLogged', session: 'Push 2', sessionStatus: 'Draft' }))).toBe('Lưu dở buổi Push 2');
    expect(activityText(activity({ kind: 'sessionLogged', session: 'Pull 2', sessionStatus: 'Completed' }))).toBe('Hoàn thành buổi Pull 2');
    expect(activityText(activity({ kind: 'phase', actor: 'system', phaseName: 'Phase 2', action: 'phase.activated', to: 'Running' })))
      .toBe('Phase 2 bắt đầu chạy');
    expect(activityText(activity({ kind: 'phase', actor: 'coach', phaseName: 'Phase 1', action: 'phase.ended', label: 'Kết thúc phase' })))
      .toBe('Kết thúc phase Phase 1');
    expect(activityText(activity({ kind: 'account', actor: 'coach', accountEvent: 'CredentialsSent' }))).toBe('Gửi thông tin đăng nhập');
  });

  it('covers the remaining activity sentences and a zero change', () => {
    expect(activityText(activity({ kind: 'reviewMoreInfo', actor: 'coach', week: 3 }))).toBe('Coach yêu cầu bổ sung review tuần 3');
    expect(activityText(activity({ kind: 'sessionLogged', session: 'Legs', sessionStatus: 'Skipped' }))).toBe('Bỏ buổi Legs');
    expect(activityText(activity({ kind: 'phase', phaseName: 'Phase 3', action: 'phase.published', to: 'Running' }))).toBe('Phase 3 bắt đầu chạy');
    expect(activityText(activity({ kind: 'account', accountEvent: 'CredentialsResent' }))).toBe('Gửi lại thông tin đăng nhập');
    expect(activityText(activity({ kind: 'account', accountEvent: 'EmailChanged' }))).toBe('Sửa email đăng nhập');
    expect(activityText(activity({ kind: 'account', accountEvent: 'ResetLinkSent' }))).toBe('Gửi link đặt lại mật khẩu');
    expect(activityText(activity({ kind: 'account', accountEvent: 'Activated' }))).toBe('Học viên kích hoạt tài khoản');
    expect(changeText(0, 'kg')).toBe('0');
    expect(changeText(-0.04, 'kg')).toBe('0');
  });
});
