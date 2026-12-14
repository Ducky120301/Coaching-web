import { Given, Then, When } from '@cucumber/cucumber';
import { Page } from 'playwright';
import { expect } from '../support/expect';
import { ADMIN_URL, CLIENT_URL } from '../support/env';
import { E2EWorld } from '../support/world';
import { Category, OWN_PASSWORD, adminHeaders, apiWeekday, ddMM, unique, vnDate } from './student-plan.steps';
import { backgroundPhase } from './student-tracking.steps';

/**
 * F09 — học viên nộp review tuần (HvReview, `/review/:phaseId/:tuan`) và xem Tiến độ (HvTienDo, `/tien-do`).
 * Compose chạy đồng hồ thật (bước "hôm nay là …" ở phase-summary.steps và "bây giờ là …" ở đây là no-op): phase của Background dời sang bắt đầu
 * 13 ngày trước hôm nay thật — như feature (phase từ 10/11, hôm nay 23/11) hôm nay là ngày cuối tuần 2, tuần 1 và 2 đã tới ngày cuối, tuần 3 chưa.
 * Ngày "dd/MM/yyyy" trong feature dời cùng khoảng đó. Lần nộp / phản hồi dựng qua API diễn ra lúc thật (không đặt được "lúc …"): nộp tuần 1 hôm nay
 * vẫn sau hạn tuần 1 (Trễ như feature); ngày coach phản hồi kiểm theo ngày thật của lần phản hồi.
 * Lịch Background đọc từ bước F12 (student-tracking.steps); phase được dựng lần đầu cần tới (bước F12 chỉ ghi nhớ lịch).
 */
const DAYS_SINCE_START = 13;
/** Bài trong giáo án phase — tên ở feature, thêm hậu tố duy nhất vì DB compose giữ dữ liệu. */
const EXERCISE = 'Incline dumbbell press';

interface StudentReviewState {
  phaseId: string;
  phaseName: string;
  /** Ngày bắt đầu phase thật và theo feature, `yyyy-MM-dd`. */
  start: string;
  featureStart: string;
  exercises: Record<string, { id: string; name: string }>;
  /** Ngày thật (`yyyy-MM-dd`, giờ Việt Nam) của lần coach phản hồi theo tuần. */
  respondedOn: Record<number, string>;
}

const states = new WeakMap<E2EWorld, StudentReviewState>();

/** "dd/MM/yyyy" → "yyyy-MM-dd". */
const iso = (vn: string) => vn.split('/').reverse().join('-');
const dayNumber = (isoDate: string) => Date.parse(`${isoDate}T00:00:00Z`) / 86_400_000;
const addDays = (isoDate: string, days: number) => new Date((dayNumber(isoDate) + days) * 86_400_000).toISOString().slice(0, 10);
/** Ngày của feature ("dd/MM/yyyy") → ngày thật tương ứng (dời theo ngày bắt đầu phase). */
const realDate = (s: StudentReviewState, featureVn: string) => addDays(s.start, dayNumber(iso(featureVn)) - dayNumber(s.featureStart));
const escape = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

/** Dựng (một lần) phase Đang chạy của Background qua API admin, bắt đầu 13 ngày trước hôm nay thật, mỗi buổi có bài "Incline dumbbell press …". */
async function ensurePhase(world: E2EWorld): Promise<StudentReviewState> {
  const existing = states.get(world);
  if (existing) return existing;
  const spec = backgroundPhase(world);
  if (!spec) throw new Error('Chưa có lịch phase của Background F09 (bước "học viên đó có phase … đang chạy từ …")');
  const headers = await adminHeaders(world);
  const cats = await world.page.request.get(`${ADMIN_URL}/api/admin/exercise-categories`, { headers });
  expect(cats.ok()).toBe(true);
  const { muscleGroups, equipment } = (await cats.json()) as { muscleGroups: Category[]; equipment: Category[] };
  const name = `${EXERCISE} ${unique()}`;
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/exercises`, {
    headers,
    data: { name, muscleGroupId: muscleGroups.find((c) => c.name === 'Ngực')!.id, equipmentId: equipment.find((c) => c.name === 'Machine')!.id },
  });
  expect(created.status()).toBe(201);
  const { id: exerciseId } = (await created.json()) as { id: string };

  const start = vnDate(-DAYS_SINCE_START);
  const shift = apiWeekday(start) - apiWeekday(spec.start); // dời cả lịch tuần, giữ khoảng cách giữa các thứ
  const sessions = spec.sessions.map((s) => ({
    id: null, name: s.name, type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: (s.weekday + shift + 7) % 7,
    exercises: [{ id: null, exerciseId, sets: 3, reps: '8-12', rir: null, restSeconds: 120, note: null }],
  }));
  const info = { name: spec.name, startDate: start, weeks: spec.weeks, sessionsPerWeek: sessions.length, goal: null, scheduleNote: null };
  const phase = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${world.student!.id}/phases`, { headers, data: info });
  expect(phase.status()).toBe(201);
  const draft = (await phase.json()) as { id: string; version: string };
  const saved = await world.page.request.put(`${ADMIN_URL}/api/admin/phases/${draft.id}`, { headers, data: { ...info, sessions, version: draft.version } });
  expect(saved.status()).toBe(200);
  const { version } = (await saved.json()) as { version: string };
  const published = await world.page.request.post(`${ADMIN_URL}/api/admin/phases/${draft.id}/publish`, { headers, data: { version, startToday: false } });
  expect(published.status()).toBe(200);
  expect(((await published.json()) as { status: string }).status).toBe('Running');

  const state: StudentReviewState = {
    phaseId: draft.id, phaseName: spec.name, start, featureStart: spec.start,
    exercises: { [EXERCISE]: { id: exerciseId, name } }, respondedOn: {},
  };
  states.set(world, state);
  return state;
}

async function studentHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${CLIENT_URL}/api/auth/login`,
    { data: { email: world.student!.email, password: OWN_PASSWORD, app: 'client' } });
  expect(res.status()).toBe(200);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

/** Mở màn HV05 review một tuần, chờ tải xong. */
async function openReview(world: E2EWorld, week: number): Promise<void> {
  const { phaseId } = await ensurePhase(world);
  await world.page.goto(`${CLIENT_URL}/review/${phaseId}/${week}`);
  await expect(world.page.getByRole('heading', { level: 1, name: `Review tuần ${week}`, exact: true })).toBeVisible();
}

/** Chip trạng thái trên màn HV05 (dùng chung với bước "review tuần … ở trạng thái …" của coach-review.steps). */
export async function expectStudentReviewStatus(page: Page, week: number, status: string): Promise<void> {
  await expect(page.getByRole('heading', { level: 1, name: `Review tuần ${week}`, exact: true })).toBeVisible();
  await expect(page.locator('.chips .chip').first()).toHaveText(status);
}

/** Dòng phụ hạn trên Tiến độ cho tuần chưa nộp: "Hạn 23:59 hôm nay" / "Hạn dd/MM 23:59". */
const deadlineLine = (realIso: string, time: string) => (realIso === vnDate() ? `Hạn ${time} hôm nay` : `Hạn ${ddMM(realIso)} ${time}`);
const reviewList = (page: Page) => page.getByRole('region', { name: 'Review các tuần' });
const weekTitle = (s: StudentReviewState, week: number) => `Tuần ${week}, ${s.phaseName.charAt(0).toLowerCase()}${s.phaseName.slice(1)}`;

// ---- Thời điểm (đồng hồ thật — xem chú thích đầu file) ----

Given('bây giờ là {string} theo giờ Việt Nam', function (this: E2EWorld, _at: string) { /* xem chú thích đầu file */ });

// ---- Nộp review (@BR-f09-review-tuan-004) ----

When('học viên nộp review tuần {int} với stress {int}', async function (this: E2EWorld, week: number, stress: number) {
  await openReview(this, week);
  await this.page.getByRole('radio', { name: String(stress), exact: true }).click();
  await this.page.getByRole('button', { name: `Nộp review tuần ${week}`, exact: true }).click();
  await expect(this.page.getByRole('status').filter({ hasText: `Đã nộp review tuần ${week}. Coach sẽ phản hồi trên trang Tiến độ.` })).toBeVisible();
});

// ---- Nháp (@BR-f09-review-tuan-016) ----

Given('học viên đã lưu nháp review tuần {int} với stress {int} và link ảnh bốn góc {string}',
  async function (this: E2EWorld, week: number, stress: number, photoUrl: string) {
    await openReview(this, week);
    await this.page.getByRole('radio', { name: String(stress), exact: true }).click();
    await this.page.getByLabel('Link thư mục Drive ảnh bốn góc', { exact: true }).fill(photoUrl);
    await this.page.getByRole('button', { name: 'Lưu nháp', exact: true }).click();
    await expect(this.page.getByRole('status').filter({ hasText: 'Đã lưu nháp lúc' })).toBeVisible();
  });

When('học viên đăng nhập lại và xem review tuần {int}', async function (this: E2EWorld, week: number) {
  await this.page.locator('.rail').getByRole('button', { name: /Học viên/ }).click();
  await this.page.getByRole('menuitem', { name: 'Đăng xuất', exact: true }).click();
  await expect(this.page).toHaveURL(/\/login$/);
  await this.login(this.page, this.student!.email, OWN_PASSWORD);
  await expect(this.page).toHaveURL(/\/hom-nay$/);
  await openReview(this, week);
});

Then('học viên thấy nháp review tuần {int} có stress {int} và link ảnh bốn góc {string}',
  async function (this: E2EWorld, week: number, stress: number, photoUrl: string) {
    await expectStudentReviewStatus(this.page, week, 'Nháp');
    await expect(this.page.getByRole('radio', { name: String(stress), exact: true })).toHaveAttribute('aria-checked', 'true');
    await expect(this.page.getByLabel('Link thư mục Drive ảnh bốn góc', { exact: true })).toHaveValue(photoUrl);
  });

// ---- Danh sách review trên Tiến độ (@BR-f09-review-tuan-024, @BR-f09-review-tuan-025, @BR-f09-review-tuan-008) ----

// Nộp qua API client (basedOn 0) lúc thật
Given('học viên đã nộp review tuần {int} lúc {string}', async function (this: E2EWorld, week: number, _at: string) {
  const { phaseId } = await ensurePhase(this);
  const res = await this.page.request.post(`${CLIENT_URL}/api/client/me/reviews/${phaseId}/${week}/submissions`,
    { headers: await studentHeaders(this), data: { basedOn: 0, stress: 5, note: `Tuần ${week} ổn.`, photoUrl: null, videos: [] } });
  expect(res.status()).toBe(200);
});

When('học viên xem danh sách review', async function (this: E2EWorld) {
  await ensurePhase(this);
  await this.page.goto(`${CLIENT_URL}/hom-nay`);
  await this.page.getByRole('link', { name: 'Tiến độ', exact: true }).first().click();
  await expect(this.page).toHaveURL(/\/tien-do$/);
  await expect(this.page.getByRole('heading', { level: 1, name: 'Tiến độ', exact: true })).toBeVisible();
});

Then('danh sách review lần lượt là tuần {int} hạn {string} và tuần {int} hạn {string} có nhãn {string}',
  async function (this: E2EWorld, first: number, firstDeadline: string, second: number, secondDeadline: string, label: string) {
    const s = await ensurePhase(this);
    const [firstDay, firstTime] = firstDeadline.split(' ');
    const [secondDay, secondTime] = secondDeadline.split(' ');
    const weeks = reviewList(this.page).getByRole('link');
    await expect(weeks).toHaveCount(2);
    await expect(weeks.nth(0)).toContainText(weekTitle(s, first));
    await expect(weeks.nth(0)).toContainText(deadlineLine(realDate(s, firstDay), firstTime.slice(0, 5)));
    await expect(weeks.nth(1)).toContainText(weekTitle(s, second));
    await expect(weeks.nth(1)).toContainText(`${label.toLowerCase()}`); // "Nộp dd/MM, trễ"
    // Hạn + nhãn của tuần đã nộp đọc trên màn review của tuần đó (Tiến độ chỉ ghi ngày nộp)
    await weeks.nth(1).click();
    await expect(this.page.getByRole('heading', { level: 1, name: `Review tuần ${second}`, exact: true })).toBeVisible();
    await expect(this.page.locator('.chips')).toContainText(label);
    await expect(this.page.getByText(new RegExp(`hạn ${escape(secondTime.slice(0, 5))} ${escape(ddMM(realDate(s, secondDay)))}$`))).toBeVisible();
    await this.page.goBack();
    await expect(this.page.getByRole('heading', { level: 1, name: 'Tiến độ', exact: true })).toBeVisible();
  });

Then('danh sách review không có tuần {int}', async function (this: E2EWorld, week: number) {
  const s = await ensurePhase(this);
  await expect(reviewList(this.page).getByRole('link').first()).toBeVisible();
  await expect(reviewList(this.page).getByRole('link').filter({ hasText: weekTitle(s, week) })).toHaveCount(0);
});

// ---- Phản hồi của coach (@BR-f09-review-tuan-026) ----

// Coach phản hồi qua API admin lúc thật (bản mới nhất), nhận xét bài theo bài của giáo án phase
Given('coach đã phản hồi review tuần {int} lúc {string} với nhận xét tuần {string} và nhận xét bài {string} là {string}',
  async function (this: E2EWorld, week: number, _at: string, weekComment: string, exercise: string, comment: string) {
    const s = await ensurePhase(this);
    const headers = await adminHeaders(this);
    const url = `${ADMIN_URL}/api/admin/students/${this.student!.id}/reviews/${s.phaseId}/${week}`;
    // RespondReviewCommand.Number bắt buộc (null → 409 review.stale): phản hồi bản mới nhất coach đang thấy
    const current = await this.page.request.get(url, { headers });
    expect(current.status()).toBe(200);
    const { latestNumber } = (await current.json()) as { latestNumber: number };
    const res = await this.page.request.post(`${url}/response`, {
      headers,
      data: { number: latestNumber, weekComment, exercises: [{ exerciseId: s.exercises[exercise].id, comment }], internalNote: null },
    });
    expect(res.status()).toBe(200);
    s.respondedOn[week] = vnDate();
  });

When('học viên xem review tuần {int}', async function (this: E2EWorld, week: number) {
  await openReview(this, week);
});

Then('học viên thấy nhận xét tuần {string} ngày {string}', async function (this: E2EWorld, weekComment: string, _day: string) {
  const s = await ensurePhase(this);
  const feedback = this.page.getByRole('region', { name: 'Phản hồi của coach' });
  await expect(feedback).toContainText(weekComment);
  const [respondedOn] = Object.values(s.respondedOn);
  await expect(feedback).toContainText(ddMM(respondedOn)); // ngày thật của lần phản hồi (xem chú thích đầu file)
});

Then('học viên thấy nhận xét bài {string} là {string}', async function (this: E2EWorld, exercise: string, comment: string) {
  const s = await ensurePhase(this);
  await expect(this.page.getByRole('region', { name: 'Phản hồi của coach' })).toContainText(`${s.exercises[exercise].name}: ${comment}`);
});
