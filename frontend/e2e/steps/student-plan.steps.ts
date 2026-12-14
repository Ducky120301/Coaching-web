import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL, CLIENT_URL } from '../support/env';
import { E2EWorld } from '../support/world';

/**
 * F11 — web học viên: Hôm nay, Lịch tập (prototype HvHomNay, HvLich), Thuật ngữ (HvThuatNgu). Compose chạy đồng hồ thật nên @web dùng "hôm nay"
 * thật (bước "hôm nay là … theo giờ Việt Nam" là no-op ở phase-summary.steps). DB compose giữ dữ liệu → email / tên bài có hậu tố duy nhất.
 */
export interface Category { id: string; name: string; }
interface CapturedMail { to: string; subject: string; textBody: string; sentAt: string; }

const CREDENTIALS_SUBJECT = 'Thông tin đăng nhập Duobexiuuu Coaching';
export const OWN_PASSWORD = 'Coach2025';
const WEEKDAYS = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];

/** Hồ sơ đủ trường bắt buộc — thiếu thì API gửi thông tin đăng nhập trả 400 (BR-f01-p1-tai-khoan-hoc-vien-002). */
export const FULL_REGISTRATION = {
  pack: 'Pack 2', price: 3500000, transferDate: '2026-01-15', address: 'Hà Nội', age: 28, heightCm: 170, weightKg: 72.5,
  trainingYears: '1–2 năm', weeklyTrainingTime: '5 buổi, mỗi buổi 75 phút', weightHeightBeforeLifting: '65 kg, 168 cm',
  trainingGoal: 'Giảm mỡ, giữ cơ', medicalHistory: 'Không', foodBudgetReadiness: 'Sẵn sàng', activityLevel: 'Vừa',
  stressLevel: 'Vừa', sleepDuration: '7–8 tiếng', currentDiet: 'Ăn 3 bữa chính', mealAndTrainingTimes: 'Ăn 7h, 12h, 19h. Tập 17h30–19h.',
  sessionsPerWeek: '4 buổi', programStyle: 'Upper / Lower', bodyPhotoUrl: 'https://drive.google.com/open?id=abc',
  expectations: 'Giáo án rõ ràng', previousCoaching: 'Chưa từng', investmentReason: 'Muốn khỏe hơn',
};

export const unique = () => `e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;

/** Ngày nghiệp vụ theo giờ Việt Nam (UTC+7) cộng `days`, dạng yyyy-MM-dd. */
export function vnDate(days = 0): string {
  return new Date(Date.now() + 7 * 3600_000 + days * 86_400_000).toISOString().slice(0, 10);
}

/** weekday của API (0 = Thứ Hai … 6 = Chủ nhật). */
export function apiWeekday(iso: string): number {
  const [y, m, d] = iso.split('-').map(Number);
  return (new Date(Date.UTC(y, m - 1, d)).getUTCDay() + 6) % 7;
}

export const ddMM = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
const weekdayLong = (iso: string) => {
  const [y, m, d] = iso.split('-').map(Number);
  return WEEKDAYS[new Date(Date.UTC(y, m - 1, d)).getUTCDay()];
};

export async function adminHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/auth/login`,
    { data: { email: ADMIN.email, password: ADMIN.password, app: 'admin' } });
  expect(res.ok()).toBe(true);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

export async function tempPasswordFor(world: E2EWorld, email: string): Promise<string> {
  const deadline = Date.now() + 15_000;
  for (;;) {
    const res = await world.page.request.get(`${ADMIN_URL}/api/test/emails`, { params: { to: email.trim().toLowerCase() } });
    expect(res.ok()).toBe(true);
    const mail = ((await res.json()) as CapturedMail[]).find((m) => m.subject === CREDENTIALS_SUBJECT);
    const match = mail && /Mật khẩu tạm:\s*(\S+)/.exec(mail.textBody);
    if (match) return match[1];
    if (Date.now() > deadline) throw new Error(`Không thấy thư "${CREDENTIALS_SUBJECT}" gửi tới ${email}`);
    await new Promise((r) => setTimeout(r, 250));
  }
}

// Background F11: học viên mới (hồ sơ → gửi thông tin đăng nhập → kích hoạt bằng mật khẩu riêng qua API) rồi đăng nhập web học viên.
Given('học viên {string} đã đăng nhập', async function (this: E2EWorld, fullName: string) {
  const headers = await adminHeaders(this);
  const created = await this.page.request.post(`${ADMIN_URL}/api/admin/students`,
    { headers, data: { fullName, email: `f11+${unique()}@example.com`, registration: FULL_REGISTRATION } });
  expect(created.status()).toBe(201);
  const student = (await created.json()) as { id: string; email: string };
  const sent = await this.page.request.post(`${ADMIN_URL}/api/admin/students/${student.id}/credentials`, { headers, data: {} });
  expect(sent.status()).toBe(200);
  const temp = await tempPasswordFor(this, student.email);
  const login = await this.page.request.post(`${CLIENT_URL}/api/auth/login`, { data: { email: student.email, password: temp, app: 'client' } });
  expect(login.status()).toBe(200);
  const { activationToken } = (await login.json()) as { activationToken: string };
  const activated = await this.page.request.post(`${CLIENT_URL}/api/auth/activate`,
    { data: { activationToken, password: OWN_PASSWORD, confirmPassword: OWN_PASSWORD } });
  expect(activated.status()).toBe(200);
  this.student = { id: student.id, fullName, email: student.email };

  await this.page.goto(`${CLIENT_URL}/login`);
  await this.login(this.page, student.email, OWN_PASSWORD);
  await expect(this.page).toHaveURL(/\/hom-nay$/);
});

// Phase Đang chạy dựng qua API admin: một bài mới, phase 1 buổi/tuần xếp đúng thứ hôm nay, phát hành (bắt đầu hôm nay → Đang chạy)
Given('học viên đó có phase {string} đang chạy từ hôm nay, {int} tuần, hôm nay tập {string}',
  async function (this: E2EWorld, phaseName: string, weeks: number, sessionName: string) {
    const headers = await adminHeaders(this);
    const cats = await this.page.request.get(`${ADMIN_URL}/api/admin/exercise-categories`, { headers });
    expect(cats.ok()).toBe(true);
    const { muscleGroups, equipment } = (await cats.json()) as { muscleGroups: Category[]; equipment: Category[] };
    const exercise = await this.page.request.post(`${ADMIN_URL}/api/admin/exercises`, {
      headers,
      data: {
        name: `Chest press ${unique()}`,
        muscleGroupId: muscleGroups.find((c) => c.name === 'Ngực')!.id,
        equipmentId: equipment.find((c) => c.name === 'Machine')!.id,
      },
    });
    expect(exercise.status()).toBe(201);
    const { id: exerciseId } = (await exercise.json()) as { id: string };

    const startDate = vnDate();
    const info = { name: phaseName, startDate, weeks, sessionsPerWeek: 1, goal: null, scheduleNote: null };
    const created = await this.page.request.post(`${ADMIN_URL}/api/admin/students/${this.student!.id}/phases`, { headers, data: info });
    expect(created.status()).toBe(201);
    const draft = (await created.json()) as { id: string; version: string };
    const sessions = [{
      id: null, name: sessionName, type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: apiWeekday(startDate),
      exercises: [{ id: null, exerciseId, sets: null, reps: null, rir: null, restSeconds: null, note: null }],
    }];
    const saved = await this.page.request.put(`${ADMIN_URL}/api/admin/phases/${draft.id}`,
      { headers, data: { ...info, sessions, version: draft.version } });
    expect(saved.status()).toBe(200);
    const { version } = (await saved.json()) as { version: string };
    const published = await this.page.request.post(`${ADMIN_URL}/api/admin/phases/${draft.id}/publish`,
      { headers, data: { version, startToday: false } });
    expect(published.status()).toBe(200);
    expect(((await published.json()) as { status: string }).status).toBe('Running');
    this.studentPlan = { phaseId: draft.id, phaseName, sessionName };
  });

// @BR-f11-hom-nay-lich-dinh-duong-011 @BR-f11-hom-nay-lich-dinh-duong-016: trên Lịch tập (prototype HvLich), buổi hôm nay chọn sẵn, dời sang ngày mai (đang nghỉ)
When('học viên dời buổi {string} của hôm nay sang ngày mai', async function (this: E2EWorld, sessionName: string) {
  const tomorrow = vnDate(1);
  await this.page.getByRole('link', { name: 'Lịch tập' }).first().click();
  await expect(this.page.getByRole('heading', { level: 1, name: 'Lịch và giáo án', exact: true })).toBeVisible();
  await expect(this.page.locator('#h-buoi')).toHaveText(sessionName);
  await this.page.getByLabel('Dời buổi sang', { exact: true }).selectOption({ label: `${weekdayLong(tomorrow)} ${ddMM(tomorrow)} (đang nghỉ)` });
  await expect(this.page.getByRole('status')).toHaveText(`Đã dời ${sessionName} sang ${weekdayLong(tomorrow)} ${ddMM(tomorrow)}.`);
});

// @BR-f11-hom-nay-lich-dinh-duong-010 @BR-f11-hom-nay-lich-dinh-duong-017: trang Hôm nay (prototype HvHomNay) — lời chào "hôm nay nghỉ", "Buổi kế tiếp"
Then('hôm nay học viên nghỉ và buổi kế tiếp là {string} vào ngày mai', async function (this: E2EWorld, sessionName: string) {
  const tomorrow = vnDate(1);
  await this.page.getByRole('link', { name: 'Hôm nay' }).first().click();
  await expect(this.page.getByRole('heading', { level: 1 })).toContainText('hôm nay nghỉ');
  const next = this.page.getByText('Buổi kế tiếp', { exact: true }).locator('..');
  await expect(next).toContainText(sessionName);
  await expect(next).toContainText(ddMM(tomorrow));
});

// ---- Thuật ngữ (prototype HvThuatNgu) ----

// @BR-f11-hom-nay-lich-dinh-duong-024: học viên vừa tạo ở Background chưa có phase nào (coach chưa soạn) — không cần dựng gì thêm
Given('học viên đó chưa có phase nào', function (this: E2EWorld) {
  expect(this.studentPlan).toBeNull();
});

When('học viên xem thuật ngữ', async function (this: E2EWorld) {
  await this.page.getByRole('link', { name: 'Thuật ngữ' }).first().click();
  await expect(this.page.getByRole('heading', { level: 1, name: 'Thuật ngữ', exact: true })).toBeVisible();
});

// @BR-f11-hom-nay-lich-dinh-duong-024 @ADR-f11-hom-nay-lich-dinh-duong-008: thuật ngữ tĩnh hiện kèm giải thích
Then('học viên thấy thuật ngữ {string} kèm giải thích', async function (this: E2EWorld, term: string) {
  // trong template literal phải viết \\s (viết \s sẽ mất dấu gạch ngược); tên thuật ngữ thoát ký tự đặc biệt của RegExp
  const escaped = term.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const dt = this.page.locator('dt', { hasText: new RegExp(`^\\s*${escaped}\\s*$`) });
  await expect(dt).toHaveCount(1);
  await expect(dt.locator('xpath=following-sibling::dd[1]')).not.toBeEmpty();
});
