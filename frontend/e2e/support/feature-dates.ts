/** "Hôm nay" của feature F13 (Background) — mọi ngày feature dời cùng khoảng tới hôm nay thật (giờ Việt Nam). */
const FEATURE_TODAY = '23/11/2026';
const iso = (vn: string) => vn.split('/').reverse().join('-');
const dayNumber = (isoDate: string) => Date.parse(`${isoDate}T00:00:00Z`) / 86_400_000;
const addDays = (isoDate: string, days: number) => new Date((dayNumber(isoDate) + days) * 86_400_000).toISOString().slice(0, 10);
let scenarioNow: number | undefined;
/**
 * Mốc giờ của scenario: chốt ở lần dùng đầu tiên, `resetScenarioClock` (Before trong world.ts) xoá — mọi bước của một scenario dùng cùng "hôm nay"
 * kể cả khi scenario chạy qua nửa đêm giờ Việt Nam.
 */
const now = () => (scenarioNow ??= Date.now());
export const resetScenarioClock = () => { scenarioNow = undefined; };
/** Hôm nay thật theo giờ Việt Nam, `yyyy-MM-dd`. */
export const realToday = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date(now()));
/** Ngày nghiệp vụ theo giờ Việt Nam (UTC+7) cộng `days`, dạng yyyy-MM-dd. */
export const vnDate = (days = 0): string => new Date(now() + 7 * 3600_000 + days * 86_400_000).toISOString().slice(0, 10);
/** weekday của API (0 = Thứ Hai … 6 = Chủ nhật). */
export function apiWeekday(isoDate: string): number {
  const [y, m, d] = isoDate.split('-').map(Number);
  return (new Date(Date.UTC(y, m - 1, d)).getUTCDay() + 6) % 7;
}
/** "dd/MM/yyyy" của feature → `yyyy-MM-dd` thật. */
export const shiftFeatureDate = (featureVn: string, featureToday = FEATURE_TODAY) =>
  addDays(realToday(), dayNumber(iso(featureVn)) - dayNumber(iso(featureToday)));
/** `yyyy-MM-dd` → "dd/MM" (so với câu UI). */
export const ddMMOf = (isoDate: string) => `${isoDate.slice(8, 10)}/${isoDate.slice(5, 7)}`;
/** Câu feature có "dd/MM" (vd. "10/11–07/12", "Phase 2, từ 08/12", "Hiệu lực từ 24/11") → câu với ngày thật. */
export const shiftText = (text: string) =>
  text.replace(/(\d\d)\/(\d\d)(?!\/)/g, (_m, d: string, mo: string) => ddMMOf(shiftFeatureDate(`${d}/${mo}/2026`)));
