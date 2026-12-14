import { formatTarget } from '../plans/target-text';
import { Activity, ComparisonRow, MetricCode, ProgressMetric, SessionCount } from './student.models';

/** NFR-f08-dashboard-tien-do-004: frontend chỉ định dạng số do API tính — không tính lại trung bình / volume. */
const ONE = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 1 });
const WHOLE = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 });
/** @BR-f14-chinh-hanh-vi-nho-018 @ADR-f14-chinh-hanh-vi-nho-010: giá trị trung bình luôn một chữ số thập phân ("8,0", "7,0 giờ"). */
const ONE_FIXED = new Intl.NumberFormat('vi-VN', { minimumFractionDigits: 1, maximumFractionDigits: 1 });

export const METRIC_ORDER: readonly MetricCode[] = ['weight', 'steps', 'sleep', 'trainingAdherence', 'dietAdherence', 'waist'];

/** Nhãn dòng — nguyên văn prototype AdHoSo ("Cân nặng TB", "Bước TB", "Ngủ TB", "Tuân thủ ăn"); tuân thủ tập / vòng eo suy ra. */
export const METRIC_LABEL: Record<MetricCode, string> = {
  weight: 'Cân nặng TB',
  steps: 'Bước TB',
  sleep: 'Ngủ TB',
  trainingAdherence: 'Tuân thủ tập',
  dietAdherence: 'Tuân thủ ăn',
  waist: 'Vòng eo TB',
};

export const lowerFirst = (text: string): string => (text ? text[0].toLowerCase() + text.slice(1) : text);

/** @BR-f08-dashboard-tien-do-020 @BR-f14-chinh-hanh-vi-nho-018: "72,7 kg", "9.620", "7,0 giờ", "8,0"; không có giá trị → "—". */
export function metricValue(code: MetricCode, value: number | null): string {
  if (value === null) return '—';
  switch (code) {
    case 'weight':
      return `${ONE_FIXED.format(value)} kg`;
    case 'steps':
      return WHOLE.format(value);
    case 'sleep':
      return `${ONE_FIXED.format(value)} giờ`;
    case 'waist':
      return `${ONE_FIXED.format(value)} cm`;
    default:
      return ONE_FIXED.format(value);
  }
}

/** @BR-f08-dashboard-tien-do-024: chữ cân nặng nguyên văn; bước / ngủ theo mẫu ô chỉ tiêu; không có → "—". */
export function metricTarget(m: ProgressMetric): string {
  if (m.targetText) return m.targetText;
  if (!m.target) return '—';
  return formatTarget(m.code === 'steps' ? 'steps' : 'sleep', m.target);
}

/** @BR-f08-dashboard-tien-do-027: "+830", "−0,8 kg", "+10,7%" (dấu trừ U+2212); không có → "—". Không nhãn đánh giá. */
export function changeText(change: number | null, unit: ComparisonRow['unit']): string {
  if (change === null) return '—';
  const format = unit === 'steps' ? WHOLE : ONE;
  const number = format.format(Math.abs(change));
  if (number === '0') return '0'; // không dấu, không "−0"
  const sign = change < 0 ? '−' : '+';
  const suffix = unit === 'kg' ? ' kg' : unit === 'hours' ? ' giờ' : unit === 'cm' ? ' cm' : unit === '%' ? '%' : '';
  return `${sign}${number}${suffix}`;
}

/** @BR-f08-dashboard-tien-do-018 @BR-f08-dashboard-tien-do-019: "9/10". */
export function ratio(s: SessionCount): string {
  return `${s.completed}/${s.planned}`;
}

/** Buổi hoàn thành trung bình mỗi tuần của phase trước ("4,8" như prototype) — @BR-f14-chinh-hanh-vi-nho-018 luôn một chữ số thập phân. */
export function perWeek(s: SessionCount, weeks: number): string {
  return weeks > 0 ? ONE_FIXED.format(s.completed / weeks) : '—';
}

export function volumeKg(kg: number | null): string {
  return kg === null ? '—' : `${ONE.format(kg)} kg`;
}

const dayMonth = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;

/** @BR-f08-dashboard-tien-do-028: câu một hoạt động (học viên, coach, hệ thống). */
export function activityText(a: Activity): string {
  switch (a.kind) {
    case 'reviewSubmitted':
      return `Nộp review tuần ${a.week}`;
    case 'reviewResponded':
      return `Coach phản hồi review tuần ${a.week}`;
    case 'reviewMoreInfo':
      return `Coach yêu cầu bổ sung review tuần ${a.week}`;
    case 'checkIn':
      return `Check-in ngày ${dayMonth(a.date!)}`;
    case 'sessionLogged':
      return a.sessionStatus === 'Completed' ? `Hoàn thành buổi ${a.session}`
        : a.sessionStatus === 'Skipped' ? `Bỏ buổi ${a.session}` : `Lưu dở buổi ${a.session}`;
    case 'phase':
      return a.action === 'phase.activated' || (a.action === 'phase.published' && a.to === 'Running')
        ? `${a.phaseName} bắt đầu chạy`
        : `${a.label} ${a.phaseName}`;
    case 'account':
      switch (a.accountEvent) {
        case 'CredentialsSent':
          return 'Gửi thông tin đăng nhập';
        case 'CredentialsResent':
          return 'Gửi lại thông tin đăng nhập';
        case 'EmailChanged':
          return 'Sửa email đăng nhập';
        case 'ResetLinkSent':
          return 'Gửi link đặt lại mật khẩu';
        default:
          return 'Học viên kích hoạt tài khoản';
      }
  }
}
