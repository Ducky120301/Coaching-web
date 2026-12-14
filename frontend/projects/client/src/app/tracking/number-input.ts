import { HttpErrorResponse } from '@angular/common/http';

/** *(suy ra)* lỗi mạng không có ProblemDetails. */
export const OFFLINE = 'Không kết nối được máy chủ. Thử lại sau.';

// '.' là phân cách nghìn chỉ khi đúng dạng 1.320 / 10.900 / 1.320,5 (nhóm 3 chữ số, không bắt đầu bằng 0); còn lại là dấu thập phân (22.5, 0.500)
const THOUSANDS = /^[1-9]\d{0,2}(\.\d{3})+(,\d+)?$/;

/** Ô số của web học viên: "22,5" → 22.5, "22.5" → 22.5, "1.320" → 1320, "" → null, chữ → NaN. */
export function parseNumber(text: string): number | null {
  const t = text.trim();
  if (t === '') return null;
  return Number((THOUSANDS.test(t) ? t.replace(/\./g, '') : t).replace(',', '.'));
}

/**
 * ProblemDetails của API mang câu lỗi ở `title` (ResultExtensions.ToProblem), dự phòng `detail`; không có → lỗi mạng (status 0) hoặc `fallback`
 * (mặc định cũng là câu lỗi mạng, giữ hành vi cũ của màn nhật ký / check-in).
 */
export function problemText(err: HttpErrorResponse, fallback = OFFLINE): string {
  return err.error?.title ?? err.error?.detail ?? (err.status === 0 ? OFFLINE : fallback);
}
