/**
 * F15 — trang HTML giáo án Claude cho e2e: khối <script type="application/json" id="plan"> rút gọn (tên học viên giả, không ảnh base64),
 * mỗi phase một buổi "Pull" xếp thứ Hai.
 */
export interface ClaudePlanFile {
  name: string;
  mimeType: string;
  buffer: Buffer;
}

export function claudePlanHtml(phases: { name: string; weeks: number }[], startDate = '2026-11-10'): ClaudePlanFile {
  const plan = {
    mode: 'client',
    client: { name: 'Nguyễn Văn Mẫu', startDate, totalWeeks: 4, package: '20', level: 'Trung cấp (1–3 năm)' },
    glossary: [{ category: 'Cơ bản', terms: [['RIR', 'Reps in reserve', 'Số rep còn lại']] }],
    phases: phases.map((p, i) => ({
      name: p.name,
      short: `Phase ${i + 1}`,
      weeks: p.weeks,
      n: 1,
      target: 'Recomposition',
      schedule: { days: [`p${i}_s1`, null, null, null, null, null, null], note: 'Tập 1 buổi/tuần.' },
      sessions: [{
        key: `p${i}_s1`, code: 'PULL', name: 'Pull', title: 'Buổi 1 — PULL', muscles: 'Back',
        exercises: [{ name: 'A. Rack Pull', option: 'Barbell', sets: 3, reps: '8–10', rir: '2', rpe: '8', rest: '120s', bench: '', grip: '', note: '', video: '' }],
      }],
      targets: { steps: '10,000–12,000', water: '3 lít', salt: '5 gram' },
      nutrition: { title: 'Thực đơn', meals: [], expectedTotal: [0, 0, 0, 0], suppGroups: [] },
    })),
  };
  const json = JSON.stringify(plan).replace(/</g, '\\u003c'); // escape < để JSON không đóng thẻ script sớm
  const html = '<!doctype html><html lang="vi"><head><meta charset="utf-8"><title>Giáo án · Nguyễn Văn Mẫu</title></head><body>'
    + `<div id="root"></div><script type="application/json" id="plan">${json}</script></body></html>`;
  return { name: 'giao-an-claude.html', mimeType: 'text/html', buffer: Buffer.from(html, 'utf8') };
}
