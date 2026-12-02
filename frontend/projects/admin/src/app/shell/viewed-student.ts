const STUDENT_URL = /^\/hoc-vien\/([^/?#]+)/;

/** Học viên đang xem theo URL `/hoc-vien/:id/**`; `/hoc-vien/moi` (tạo hồ sơ) và route khác → null. */
export function viewedStudentId(url: string): string | null {
  const match = STUDENT_URL.exec(url);
  if (!match || match[1] === 'moi') return null;
  return decodeURIComponent(match[1]);
}
