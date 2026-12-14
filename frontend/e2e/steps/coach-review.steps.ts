import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN_URL, CLIENT_URL } from '../support/env';
import { createExercise, saveAndPublish } from '../support/phase-api';
import { E2EWorld } from '../support/world';
import { expectStudentReviewStatus } from './student-review.steps';
import { apiWeekday, vnDate } from '../support/feature-dates';
import { OWN_PASSWORD, adminHeaders, createActivatedStudent, unique } from './student-plan.steps';

/**
 * F09 — coach xử lý review tuần (AD06, prototype Admin-Review), thẻ "Hạn review tuần" trên hồ sơ (AdHoSo), "Mở review" trên Dashboard.
 * Compose chạy đồng hồ thật (bước "hôm nay là … theo giờ Việt Nam" là no-op ở phase-summary.steps): phase của Background dời sang bắt đầu
 * 20 ngày trước hôm nay thật → hôm nay là ngày cuối tuần 3, tuần 2 và 3 đều đã tới ngày cuối nên học viên nộp được (BR-f09-review-tuan-004).
 * Thứ tự nộp giữ như feature (tuần 2 trước tuần 3) nên review nộp sớm nhất vẫn là tuần 2. DB compose giữ dữ liệu → email có hậu tố duy nhất;
 * Dashboard tìm học viên theo email.
 */
const WEEKDAY_INDEX: Record<string, number> = { 'thứ Hai': 0, 'thứ Ba': 1, 'thứ Tư': 2, 'thứ Năm': 3, 'thứ Sáu': 4, 'thứ Bảy': 5, 'Chủ nhật': 6 };
/** Số ngày từ ngày bắt đầu phase tới hôm nay thật (hôm nay = ngày cuối tuần 3). */
const DAYS_SINCE_START = 20;

interface ReviewState {
  studentId: string;
  fullName: string;
  email: string;
  phaseId: string;
}

const states = new WeakMap<E2EWorld, ReviewState>();
function state(world: E2EWorld): ReviewState {
  const s = states.get(world);
  if (!s) throw new Error('Chưa dựng học viên + phase của Background F09');
  return s;
}

/** "dd/MM/yyyy" → "yyyy-MM-dd". */
const iso = (vn: string) => vn.split('/').reverse().join('-');

async function studentHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${CLIENT_URL}/api/auth/login`,
    { data: { email: state(world).email, password: OWN_PASSWORD, app: 'client' } });
  expect(res.status()).toBe(200);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

async function openReview(world: E2EWorld, week: number): Promise<void> {
  const { studentId, phaseId, fullName } = state(world);
  await world.page.goto(`${ADMIN_URL}/hoc-vien/${studentId}/review/${phaseId}/${week}`);
  await expect(world.page.getByRole('heading', { level: 1, name: fullName, exact: true })).toBeVisible();
  await expect(world.page.getByRole('list', { name: 'Trạng thái review' })).toBeVisible();
}

// ---- Background F09 (coach) ----

/**
 * Học viên mới đã kích hoạt + phase Đang chạy dựng qua API admin, bắt đầu 20 ngày trước (lịch tuần `schedule` của feature dời giữ khoảng cách giữa
 * các thứ). Mỗi buổi một bài riêng (F14 BR-012 cần nhiều bài trong tuần review). Dùng chung cho Background F09 và dashboard F14 (coach-dashboard.steps).
 */
export async function createStudentWithRunningPhase(world: E2EWorld, fullName: string, phaseName: string, start: string, weeks: number,
  schedule: string): Promise<{ studentId: string; email: string; phaseId: string }> {
  const student = await createActivatedStudent(world, fullName, 'f09');
  world.student = { id: student.id, fullName, email: student.email };

  const headers = await adminHeaders(world);
  const plan = [...schedule.matchAll(/(thứ (?:Hai|Ba|Tư|Năm|Sáu|Bảy)|Chủ nhật) tập "([^"]*)"/g)].map((m) => ({ weekday: WEEKDAY_INDEX[m[1]], name: m[2] }));
  expect(plan.length).toBeGreaterThan(0);
  const suffix = unique();
  const exerciseIds: string[] = [];
  for (const s of plan) exerciseIds.push(await createExercise(world, headers, `${s.name} press ${suffix}`));
  const startDate = vnDate(-DAYS_SINCE_START);
  const shift = apiWeekday(startDate) - apiWeekday(iso(start)); // dời cả lịch tuần, giữ khoảng cách giữa các thứ
  const sessions = plan.map((s, i) => ({
    id: null, name: s.name, type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: (s.weekday + shift + 7) % 7,
    exercises: [{ id: null, exerciseId: exerciseIds[i], sets: 3, reps: '8-12', rir: null, restSeconds: 120, note: null }],
  }));
  const info = { name: phaseName, startDate, weeks, sessionsPerWeek: sessions.length, goal: null, scheduleNote: null };
  const phase = await world.page.request.post(`${ADMIN_URL}/api/admin/students/${student.id}/phases`, { headers, data: info });
  expect(phase.status()).toBe(201);
  const draft = (await phase.json()) as { id: string; version: string };
  expect(await saveAndPublish(world, headers, draft, info, sessions)).toBe('Running');
  states.set(world, { studentId: student.id, fullName, email: student.email, phaseId: draft.id });
  return { studentId: student.id, email: student.email, phaseId: draft.id };
}

/** Học viên của scenario nộp lần đầu review tuần `week` qua API client (basedOn 0); giờ nộp là giờ thật. */
export async function submitReview(world: E2EWorld, week: number): Promise<void> {
  const headers = await studentHeaders(world);
  const res = await world.page.request.post(`${CLIENT_URL}/api/client/me/reviews/${state(world).phaseId}/${week}/submissions`,
    { headers, data: { basedOn: 0, stress: 5, note: `Tuần ${week} ổn.`, photoUrl: null, videos: [] } });
  expect(res.status()).toBe(200);
}

// Học viên mới (hồ sơ đủ mục → gửi thông tin đăng nhập → kích hoạt bằng mật khẩu riêng qua API) + phase Đang chạy dựng qua API admin.
Given(/^học viên "([^"]*)" có phase "([^"]*)" đang chạy từ "([^"]*)", (\d+) tuần, (.+)$/,
  async function (this: E2EWorld, fullName: string, phaseName: string, start: string, weeks: string, schedule: string) {
    await createStudentWithRunningPhase(this, fullName, phaseName, start, Number(weeks), schedule);
  });

// Học viên nộp lần đầu qua API client (basedOn 0); giờ nộp là giờ thật — thứ tự nộp giữ như feature.
Given('học viên đó đã nộp review tuần {int} lúc {string}', async function (this: E2EWorld, week: number, _at: string) {
  await submitReview(this, week);
});

// @BR-f09-review-tuan-039: mở bản mới nhất Đã nộp → Đã xem
Given('coach đã mở review tuần {int} của học viên {string}', async function (this: E2EWorld, week: number, _fullName: string) {
  await openReview(this, week);
  await expect(this.page.getByRole('list', { name: 'Trạng thái review' }).locator('li.now')).toContainText('Đã xem');
});

// ---- Phản hồi / yêu cầu bổ sung (AD06) ----

// @BR-f09-review-tuan-040 @BR-f09-review-tuan-043
When('coach phản hồi review tuần {int} với nhận xét tuần {string}', async function (this: E2EWorld, week: number, comment: string) {
  await this.page.getByLabel(`Nhận xét tuần ${week}`, { exact: true }).fill(comment);
  await this.page.getByRole('button', { name: 'Gửi phản hồi', exact: true }).click();
});

// @BR-f09-review-tuan-047
When('coach yêu cầu bổ sung review tuần {int} với mục {string}', async function (this: E2EWorld, _week: number, item: string) {
  await this.page.getByRole('button', { name: 'Yêu cầu bổ sung', exact: true }).click();
  // "với mục X" = yêu cầu đúng một mục X (như bước @api). Gợi ý chọn sẵn (tech-design AD06) tính trên dữ liệu thật của compose: tuần 2 chưa
  // check-in, chưa ghi buổi → 7 + 5 = 12 gợi ý; giữ cả thì gửi 13 mục và bị từ chối (@BR-f09-review-tuan-045) → bỏ chọn hết gợi ý trước.
  const ask = this.page.getByRole('group', { name: 'Cần học viên bổ sung' });
  const checked = ask.getByRole('checkbox', { checked: true });
  // Fieldset render sau lượt change detection kế tiếp: chờ nó hiện rồi mới đếm, nếu không vòng bỏ chọn thấy 0 và bỏ qua.
  await expect(ask).toBeVisible();
  for (let n = await checked.count(); n > 0; n--) {
    await checked.first().uncheck();
    await expect(checked).toHaveCount(n - 1);
  }
  await this.page.getByLabel('Thêm mục khác', { exact: true }).fill(item);
  await this.page.getByRole('button', { name: 'Thêm', exact: true }).click();
  await expect(this.page.getByLabel(item, { exact: true })).toBeChecked();
  await expect(checked).toHaveCount(1);
  await this.page.getByRole('button', { name: 'Gửi yêu cầu bổ sung', exact: true }).click();
});

// Dùng chung cho file học viên (F09 T18): đang ở web học viên thì đọc chip trạng thái của màn HV05 (student-review.steps)
Then('review tuần {int} ở trạng thái {string}', async function (this: E2EWorld, week: number, status: string) {
  if (this.page.url().startsWith(CLIENT_URL)) return expectStudentReviewStatus(this.page, week, status);
  await expect(this.page.getByRole('group', { name: 'Chọn tuần' }).getByRole('button', { pressed: true })).toHaveText(`Tuần ${week}`);
  await expect(this.page.getByRole('list', { name: 'Trạng thái review' }).locator('li.now')).toContainText(status);
});

// ---- Hạn review riêng (AdHoSo) ----

// @BR-f09-review-tuan-055 "1 ngày sau, 23:59"
When('coach đặt hạn review riêng {string} cho học viên {string}', async function (this: E2EWorld, deadline: string, _fullName: string) {
  const match = /^(\d) ngày sau, (\d\d:\d\d)$/.exec(deadline);
  expect(match).not.toBeNull();
  const [, days, time] = match!;
  await this.page.goto(`${ADMIN_URL}/hoc-vien/${state(this).studentId}`);
  const card = this.page.getByRole('region', { name: 'Hạn review tuần' });
  await expect(card).toContainText('Mặc định: 23:59 ngày cuối mỗi tuần phase.');
  await card.getByRole('button', { name: 'Đổi hạn', exact: true }).click();
  await card.getByLabel('Số ngày sau ngày cuối tuần', { exact: true }).selectOption(days);
  await card.getByLabel('Giờ', { exact: true }).fill(time);
  await card.getByRole('button', { name: 'Lưu', exact: true }).click();
});

Then('học viên {string} có hạn review riêng {string}', async function (this: E2EWorld, _fullName: string, deadline: string) {
  const [, days, time] = /^(\d) ngày sau, (\d\d:\d\d)$/.exec(deadline)!;
  const card = this.page.getByRole('region', { name: 'Hạn review tuần' });
  await expect(card).toContainText(`Riêng: ${days} ngày sau ngày cuối tuần, ${time}.`);
  // tải lại vẫn thấy → đã lưu ở server
  await this.page.reload();
  await expect(this.page.getByRole('region', { name: 'Hạn review tuần' })).toContainText(`Riêng: ${days} ngày sau ngày cuối tuần, ${time}.`);
});

// ---- "Mở review" từ Dashboard (@BR-f09-review-tuan-058) ----

When('coach mở review từ việc cần xử lý của học viên {string}', async function (this: E2EWorld, _fullName: string) {
  const { email } = state(this);
  await this.page.goto(`${ADMIN_URL}/dashboard?nhom=review`);
  await this.page.getByLabel('Tìm học viên', { exact: true }).fill(email);
  const row = this.page.getByRole('row').filter({ hasText: email });
  await expect(row).toHaveCount(1);
  await row.getByRole('link', { name: 'Mở review', exact: true }).click();
});

Then('coach đang xem review tuần {int} của học viên {string}', async function (this: E2EWorld, week: number, fullName: string) {
  const { studentId, phaseId } = state(this);
  await expect(this.page).toHaveURL(new RegExp(`/hoc-vien/${studentId}/review/${phaseId}/${week}$`));
  await expect(this.page.getByRole('heading', { level: 1, name: fullName, exact: true })).toBeVisible();
  await expect(this.page.getByRole('group', { name: 'Chọn tuần' }).getByRole('button', { pressed: true })).toHaveText(`Tuần ${week}`);
});

// ---- F14 — "Đã nhận xét" khi soạn phản hồi theo bài (AD06, tab "Theo bài") ----

/** Tên hai bài đầu của tuần (thứ tự của ô chọn "Bài" #exs = thứ tự bài của tuần) mà scenario vừa nhận xét. */
const commentedOf = new WeakMap<E2EWorld, string[]>();

/** Chọn bài `name` trong #exs rồi gõ nhận xét (chuỗi rỗng = xoá hết nhận xét của bài). */
async function commentExercise(world: E2EWorld, name: string, comment: string): Promise<void> {
  await world.page.locator('#exs').selectOption({ label: name });
  await world.page.locator('#fbe').fill(comment);
}

// @BR-f14-chinh-hanh-vi-nho-012: viết bài thứ hai trước bài đầu → danh sách vẫn theo thứ tự bài của tuần, không theo thứ tự viết
async function commentFirstTwo(world: E2EWorld): Promise<void> {
  await world.page.getByRole('tab', { name: 'Theo bài', exact: true }).click();
  const options = world.page.locator('#exs option');
  await expect(options.nth(1)).toBeAttached(); // tuần 2 có ít nhất hai bài (mỗi buổi một bài riêng)
  const names = (await options.allTextContents()).map((t) => t.trim()).slice(0, 2);
  await commentExercise(world, names[1], `Nhận xét ${names[1]}.`);
  await commentExercise(world, names[0], `Nhận xét ${names[0]}.`);
  commentedOf.set(world, names);
}

When('coach viết nhận xét cho hai bài đầu của tuần {int}', async function (this: E2EWorld, _week: number) {
  await commentFirstTwo(this);
});

Given('coach đã viết nhận xét cho hai bài đầu của tuần {int}', async function (this: E2EWorld, _week: number) {
  await commentFirstTwo(this);
  await expect(this.page.locator('.commented')).toHaveText(`Đã nhận xét: ${commentedOf.get(this)!.join(', ')}`);
});

// @BR-f14-chinh-hanh-vi-nho-012: bài xoá hết nhận xét không còn trong danh sách
When('coach xoá hết nhận xét của bài thứ hai', async function (this: E2EWorld) {
  await commentExercise(this, commentedOf.get(this)![1], '');
});

// @BR-f14-chinh-hanh-vi-nho-012
Then('coach thấy {string} gồm đúng hai bài đó theo thứ tự bài của tuần', async function (this: E2EWorld, label: string) {
  await expect(this.page.locator('.commented')).toHaveText(`${label}: ${commentedOf.get(this)!.join(', ')}`);
});

// @BR-f14-chinh-hanh-vi-nho-012
Then('coach thấy {string} chỉ gồm bài đầu của tuần {int}', async function (this: E2EWorld, label: string, _week: number) {
  await expect(this.page.locator('.commented')).toHaveText(`${label}: ${commentedOf.get(this)![0]}`);
});
