import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL, CLIENT_URL } from '../support/env';
import { apiWeekday, vnDate } from '../support/feature-dates';
import { createExercise, endPhase, saveAndPublish } from '../support/phase-api';
import { E2EWorld } from '../support/world';

/**
 * F11 — web học viên: Hôm nay, Lịch tập (prototype HvHomNay, HvLich), Thuật ngữ (HvThuatNgu). Compose chạy đồng hồ thật nên @web dùng "hôm nay"
 * thật (bước "hôm nay là … theo giờ Việt Nam" là no-op ở phase-summary.steps). DB compose giữ dữ liệu → email / tên bài có hậu tố duy nhất.
 */
interface CapturedMail { to: string; subject: string; textBody: string; sentAt: string; }

const CREDENTIALS_SUBJECT = 'Thông tin đăng nhập Duobexiuuu Coaching';
export const OWN_PASSWORD = 'Coach2025';
const WEEKDAYS = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];

/** Hồ sơ đủ trường bắt buộc — thiếu thì API gửi thông tin đăng nhập trả 400 (BR-f01-p1-tai-khoan-hoc-vien-002). */
export const FULL_REGISTRATION = {
  pack: 'Pack 2', price: '3.500.000đ', transferDate: '15/01/2026', address: 'Hà Nội', age: '28', heightCm: '170', weightKg: '72,5',
  trainingYears: '1–2 năm', weeklyTrainingTime: '5 buổi, mỗi buổi 75 phút', weightHeightBeforeLifting: '65 kg, 168 cm',
  trainingGoal: 'Giảm mỡ, giữ cơ', medicalHistory: 'Không', foodBudgetReadiness: 'Sẵn sàng', activityLevel: 'Vừa',
  stressLevel: 'Vừa', sleepDuration: '7–8 tiếng', currentDiet: 'Ăn 3 bữa chính', mealAndTrainingTimes: 'Ăn 7h, 12h, 19h. Tập 17h30–19h.',
  sessionsPerWeek: '4 buổi', programStyle: 'Upper / Lower', bodyPhotoUrl: 'https://drive.google.com/open?id=abc',
  expectations: 'Giáo án rõ ràng', previousCoaching: 'Chưa từng', investmentReason: 'Muốn khỏe hơn',
};

export const unique = () => `e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;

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

/**
 * Học viên mới đã kích hoạt: hồ sơ đủ mục → gửi thông tin đăng nhập → kích hoạt bằng mật khẩu riêng (OWN_PASSWORD) qua API.
 * `tag` là tiền tố email (f11, f09, f14…); email có hậu tố duy nhất vì DB compose giữ dữ liệu.
 */
export async function createActivatedStudent(world: E2EWorld, fullName: string, tag: string): Promise<{ id: string; email: string }> {
  const headers = await adminHeaders(world);
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/students`,
    { headers, data: { fullName, email: `${tag}+${unique()}@example.com`, registration: FULL_REGISTRATION } });
  expect(created.status()).toBe(201);
  const student = (await created.json()) as { id: string; email: string };
  const sent = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${student.id}/credentials`, { headers, data: {} });
  expect(sent.status()).toBe(200);
  const temp = await tempPasswordFor(world, student.email);
  const login = await world.page.request.post(`${CLIENT_URL}/api/auth/login`, { data: { email: student.email, password: temp, app: 'client' } });
  expect(login.status()).toBe(200);
  const { activationToken } = (await login.json()) as { activationToken: string };
  const activated = await world.page.request.post(`${CLIENT_URL}/api/auth/activate`,
    { data: { activationToken, password: OWN_PASSWORD, confirmPassword: OWN_PASSWORD } });
  expect(activated.status()).toBe(200);
  return student;
}

// Background F11: học viên mới (hồ sơ → gửi thông tin đăng nhập → kích hoạt bằng mật khẩu riêng qua API) rồi đăng nhập web học viên.
Given('học viên {string} đã đăng nhập', async function (this: E2EWorld, fullName: string) {
  const student = await createActivatedStudent(this, fullName, 'f11');
  this.student = { id: student.id, fullName, email: student.email };

  await this.page.goto(`${CLIENT_URL}/login`);
  await this.login(this.page, student.email, OWN_PASSWORD);
  await expect(this.page).toHaveURL(/\/hom-nay$/);
});

// Phase Đang chạy dựng qua API admin: một bài mới, phase 1 buổi/tuần xếp đúng thứ hôm nay, phát hành (bắt đầu hôm nay → Đang chạy)
Given('học viên đó có phase {string} đang chạy từ hôm nay, {int} tuần, hôm nay tập {string}',
  async function (this: E2EWorld, phaseName: string, weeks: number, sessionName: string) {
    await publishStudentPhase(this, phaseName, vnDate(), weeks, sessionName);
  });

/**
 * Phase của học viên đang đăng nhập dựng qua API admin: một bài mới, 1 buổi/tuần xếp đúng thứ của ngày bắt đầu, phát hành (bắt đầu hôm nay hoặc
 * đã qua → Đang chạy). `extra` thêm trường vào thân lưu nháp (vd. `supplements`).
 */
async function publishStudentPhase(world: E2EWorld, phaseName: string, startDate: string, weeks: number, sessionName: string,
  extra: Record<string, unknown> = {}): Promise<string> {
  const headers = await adminHeaders(world);
  const exerciseId = await createExercise(world, headers, `Chest press ${unique()}`);

  const info = { name: phaseName, startDate, weeks, sessionsPerWeek: 1, goal: null, scheduleNote: null };
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${world.student!.id}/phases`, { headers, data: info });
  expect(created.status()).toBe(201);
  const draft = (await created.json()) as { id: string; version: string };
  const sessions = [{
    id: null, name: sessionName, type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: apiWeekday(startDate),
    exercises: [{ id: null, exerciseId, sets: null, reps: null, rir: null, restSeconds: null, note: null }],
  }];
  const body = { ...info, ...extra }; // thân lưu nháp: thông tin phase + trường thêm (saveAndPublish trải ra PUT)
  expect(await saveAndPublish(world, headers, draft, body, sessions)).toBe('Running');
  world.studentPlan = { phaseId: draft.id, phaseName, sessionName };
  return draft.id;
}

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

// ---- F14 — chỉnh hành vi nhỏ: Hôm nay (HvHomNay), Lịch tập (HvLich), Dinh dưỡng (HvDinhDuong) ----

When('học viên xem trang hôm nay', async function (this: E2EWorld) {
  await this.page.goto(`${CLIENT_URL}/hom-nay`);
  await expect(this.page.locator('.hero .desc')).toBeVisible(); // thẻ buổi hôm nay đã render (câu "Mở đầu bằng …" luôn có)
});

// @BR-f14-chinh-hanh-vi-nho-022: câu hướng dẫn ghi set đi kèm buổi hôm nay khi buổi Chưa ghi hoặc Lưu dở
Then('buổi hôm nay có câu {string}', async function (this: E2EWorld, text: string) {
  await expect(this.page.locator('.hero .desc')).toContainText(text);
});

// @BR-f14-chinh-hanh-vi-nho-022: buổi Hoàn thành không còn câu hướng dẫn ghi set
Then('buổi hôm nay không có câu {string}', async function (this: E2EWorld, text: string) {
  await expect(this.page.locator('.hero .desc')).toContainText('Mở đầu bằng');
  await expect(this.page.locator('.hero .desc')).not.toContainText(text);
});

// @BR-f14-chinh-hanh-vi-nho-005: phase Đang chạy quá hạn — bắt đầu (số tuần × 7 − 1 + n) ngày trước → ngày kết thúc dự kiến là n ngày trước
Given('học viên đó có phase {string} đang chạy, {int} tuần, đã qua ngày kết thúc dự kiến {int} ngày',
  async function (this: E2EWorld, phaseName: string, weeks: number, days: number) {
    await publishStudentPhase(this, phaseName, vnDate(-(weeks * 7 - 1 + days)), weeks, 'Push');
  });

// @BR-f14-chinh-hanh-vi-nho-008: compose chạy đồng hồ thật và API kết thúc phase lấy hôm nay làm ngày kết thúc thực tế (phase-api endPhase) → phase
// bắt đầu n ngày trước, kết thúc hôm nay thay cho "hôm qua": ngày kết thúc thực tế (ngày thứ n+1) vẫn thuộc tuần 2 với n = 8, như feature
Given('học viên đó có phase {string} {int} tuần bắt đầu {int} ngày trước, đã kết thúc hôm qua',
  async function (this: E2EWorld, phaseName: string, weeks: number, days: number) {
    const phaseId = await publishStudentPhase(this, phaseName, vnDate(-days), weeks, 'Push');
    await endPhase(this, await adminHeaders(this), phaseId);
  });

When('học viên xem lịch tập', async function (this: E2EWorld) {
  await this.page.goto(`${CLIENT_URL}/lich-tap`);
  await expect(this.page.getByRole('heading', { level: 1, name: 'Lịch và giáo án', exact: true })).toBeVisible();
});

// @BR-f14-chinh-hanh-vi-nho-005: chip tuần đang chọn "Tuần 5 (dd/MM), hiện tại"
Then('lịch đang mở tuần {int}, tuần hiện tại', async function (this: E2EWorld, week: number) {
  await expect(this.page.locator('[role="tab"][aria-selected="true"]')).toHaveText(new RegExp(`^\\s*Tuần ${week} \\(\\d\\d/\\d\\d\\), hiện tại\\s*$`));
});

// @BR-f14-chinh-hanh-vi-nho-008: chip tuần đang chọn "Tuần 2 (dd/MM)…"
Then('lịch đang mở tuần {int}', async function (this: E2EWorld, week: number) {
  await expect(this.page.locator('[role="tab"][aria-selected="true"]')).toHaveText(new RegExp(`^\\s*Tuần ${week} \\(\\d\\d/\\d\\d\\)`));
});

/** Nhãn nhóm thực phẩm bổ sung (UI) → mã nhóm của API (SupplementCommand.Group). */
const SUPPLEMENT_GROUP: Record<string, string> = {
  'Pre-workout': 'PreWorkout', 'Post-workout': 'PostWorkout', 'Vitamin': 'Vitamin', 'Vi chất': 'Micronutrient',
};

// @BR-f14-chinh-hanh-vi-nho-011: phase Đang chạy từ hôm nay có một thực phẩm bổ sung thuộc nhóm được nêu
Given('học viên đó có phase {string} đang chạy từ hôm nay với thực phẩm bổ sung {string} nhóm {string}',
  async function (this: E2EWorld, phaseName: string, supplement: string, group: string) {
    expect(SUPPLEMENT_GROUP[group]).toBeDefined();
    await publishStudentPhase(this, phaseName, vnDate(), 4, 'Push',
      { supplements: [{ name: supplement, dose: '5 g', group: SUPPLEMENT_GROUP[group], timing: null }] });
  });

When('học viên xem dinh dưỡng', async function (this: E2EWorld) {
  await this.page.goto(`${CLIENT_URL}/dinh-duong`);
  await expect(this.page.getByRole('heading', { level: 1, name: 'Dinh dưỡng', exact: true })).toBeVisible();
});

// @BR-f14-chinh-hanh-vi-nho-011: "{tên nhóm}, {Chỉ ngày tập | Mỗi ngày}"
Then('nhóm {string} được nêu {string}', async function (this: E2EWorld, group: string, text: string) {
  const section = this.page.locator('section.supp').filter({ has: this.page.locator('h3', { hasText: group }) });
  await expect(section.locator('.when')).toHaveText(text);
});
