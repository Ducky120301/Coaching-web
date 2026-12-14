const STUDENT_URL = /^\/hoc-vien\/([^/?#]+)/;

/** Học viên đang xem theo URL `/hoc-vien/:id/**`; `/hoc-vien/moi` (tạo hồ sơ) và route khác → null. */
export function viewedStudentId(url: string): string | null {
  const match = STUDENT_URL.exec(url);
  if (!match || match[1] === 'moi') return null;
  return decodeURIComponent(match[1]);
}

const SUMMARY_URL = /^\/hoc-vien\/[^/?#]+\/giao-an\/[^/?#]+\/tong-ket(?:[/?#]|$)/;
const PLAN_URL = /^\/hoc-vien\/[^/?#]+\/giao-an(?:[/?#]|$)/;

const REVIEW_URL = /^\/hoc-vien\/[^/?#]+\/review(?:[/?#]|$)/;

/** Mục đang mở trong khối "Đang xem học viên": Review tuần (AD06), màn tổng kết (AD07), Giáo án (mọi màn dưới /giao-an) hoặc không mục nào. */
export function viewedSection(url: string): 'giao-an' | 'tong-ket' | 'review' | null {
  if (REVIEW_URL.test(url)) return 'review';
  if (SUMMARY_URL.test(url)) return 'tong-ket';
  return PLAN_URL.test(url) ? 'giao-an' : null;
}

const PHASE_URL = /^\/hoc-vien\/[^/?#]+\/giao-an\/([^/?#]+)/;

/** Phase trong URL `/hoc-vien/:id/giao-an/:phaseId/**`; không có → null. */
export function viewedPhaseId(url: string): string | null {
  const match = PHASE_URL.exec(url);
  return match ? decodeURIComponent(match[1]) : null;
}
