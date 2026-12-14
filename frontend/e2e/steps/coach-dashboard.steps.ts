import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN_URL, CLIENT_URL } from '../support/env';
import { vnDate } from '../support/feature-dates';
import { createExercise, saveAndPublish } from '../support/phase-api';
import { E2EWorld } from '../support/world';
import { createStudentWithRunningPhase, submitReview } from './coach-review.steps';
import { OWN_PASSWORD, adminHeaders, createActivatedStudent, unique } from './student-plan.steps';

/**
 * F14 — web quản trị: việc cần xử lý (AD02, prototype Admin-Dashboard), nhóm việc trên rail, tiến độ phase trên hồ sơ (AdHoSo, section h-ss).
 * Compose chạy đồng hồ thật và DB giữ dữ liệu của mọi lần chạy (dashboard gồm mọi học viên của coach) → học viên có email duy nhất, tìm theo email.
 */
type Headers = Record<string, string>;

/** Học viên chỉ có hồ sơ (họ tên + email duy nhất) — Chờ kích hoạt, thuộc nhóm "Tất cả". */
async function createProfile(world: E2EWorld, fullName: string): Promise<void> {
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/students`,
    { headers: await adminHeaders(world), data: { fullName, email: `f14+${unique()}@example.com` } });
  expect(created.status()).toBe(201);
  const { id, email } = (await created.json()) as { id: string; email: string };
  world.student = { id, fullName, email };
}

async function openDashboard(world: E2EWorld): Promise<void> {
  await world.page.goto(`${ADMIN_URL}/dashboard`);
  await expect(world.page.getByRole('heading', { level: 1, name: 'Việc cần xử lý', exact: true })).toBeVisible();
}

/** Mục nhóm việc trên rail (subnav của prototype Admin-Dashboard) — tên mục kèm số đếm `.cnt`. */
const groupLink = (world: E2EWorld, label: string) => world.page.locator('.subnav a.sub').filter({ hasText: label });

interface DashboardBody {
  groups: { key: string; count: number }[];
  rows: { studentId: string; tasks: { kind: string; review: { phaseId: string; week: number } | null }[] }[];
}

/**
 * DB compose giữ review Đã nộp của các scenario trước → coach đánh dấu Đã xem (POST …/viewed bản mới nhất, như khi mở AD06) mọi review chờ xem
 * cho tới khi nhóm "Review chờ xem" trống. Mỗi lượt xử lý review đích (nộp sớm nhất) của từng học viên.
 */
async function viewAllSubmittedReviews(world: E2EWorld, headers: Headers): Promise<void> {
  for (let round = 0; round < 50; round++) {
    const res = await world.page.request.get(`${ADMIN_URL}/api/admin/dashboard`, { headers, params: { group: 'review' } });
    expect(res.ok()).toBe(true);
    const body = (await res.json()) as DashboardBody;
    if (body.groups.find((g) => g.key === 'review')?.count === 0) return;
    for (const row of body.rows) {
      const target = row.tasks.find((t) => t.kind === 'review')?.review;
      if (!target) continue;
      const url = `${ADMIN_URL}/api/admin/students/${row.studentId}/reviews/${target.phaseId}/${target.week}`;
      const review = await world.page.request.get(url, { headers });
      expect(review.ok()).toBe(true);
      const { latestNumber } = (await review.json()) as { latestNumber: number };
      const viewed = await world.page.request.post(`${url}/viewed`, { headers, data: { number: latestNumber } });
      expect(viewed.ok()).toBe(true);
    }
  }
  throw new Error('Nhóm "Review chờ xem" vẫn còn review sau 50 lượt đánh dấu Đã xem');
}

// ---- Tìm / nhóm rỗng (@BR-f14-chinh-hanh-vi-nho-014) ----

Given('coach có ít nhất một học viên', async function (this: E2EWorld) {
  await createProfile(this, 'Học viên F14');
});

// @BR-f14-chinh-hanh-vi-nho-014: tìm không ra học viên nào
When('coach tìm học viên {string}', async function (this: E2EWorld, keyword: string) {
  await openDashboard(this);
  await this.page.getByLabel('Tìm học viên', { exact: true }).fill(keyword);
});

// @BR-f14-chinh-hanh-vi-nho-014: câu tìm/lọc không khớp khác câu nhóm việc rỗng
Then('coach thấy {string}', async function (this: E2EWorld, text: string) {
  await expect(this.page.getByText(text, { exact: true })).toBeVisible();
});

// @BR-f14-chinh-hanh-vi-nho-014: có học viên, nhóm "Review chờ xem" trống. Giả định các scenario e2e chạy tuần tự (e2e/cucumber.mjs không bật
// parallel) — chạy song song thì scenario khác có thể nộp review chen giữa lúc đánh dấu Đã xem và lúc xem nhóm.
Given('coach có học viên nhưng không review nào chờ xem', async function (this: E2EWorld) {
  await createProfile(this, 'Học viên F14');
  await viewAllSubmittedReviews(this, await adminHeaders(this));
});

When('coach xem nhóm việc {string}', async function (this: E2EWorld, label: string) {
  await openDashboard(this);
  await groupLink(this, label).click();
  await expect(groupLink(this, label)).toHaveAttribute('aria-current', 'page');
});

// ---- Nhóm việc trên rail ở mọi trang (@BR-f14-chinh-hanh-vi-nho-015) ----

Given('học viên {string} có một review tuần chờ xem', async function (this: E2EWorld, fullName: string) {
  await createStudentWithRunningPhase(this, fullName, 'Phase 2', '10/11/2026', 4, 'thứ Ba tập "Pull"');
  await submitReview(this, 2);
});

// Mở thẳng đường dẫn hồ sơ (tải lại trang) — chưa mở dashboard trong lần tải này
When('coach mở thẳng hồ sơ của học viên {string}', async function (this: E2EWorld, fullName: string) {
  await this.page.goto(`${ADMIN_URL}/hoc-vien/${this.student!.id}`);
  await expect(this.page.getByRole('heading', { level: 1, name: fullName, exact: true })).toBeVisible();
});

// @BR-f14-chinh-hanh-vi-nho-015: số đếm không tìm kiếm, không lọc
Then('coach thấy nhóm việc {string} kèm số đếm không nhỏ hơn {int}', async function (this: E2EWorld, label: string, min: number) {
  const count = groupLink(this, label).locator('.cnt');
  await expect(count).toHaveText(/^\s*\d+\s*$/);
  expect(Number((await count.textContent())!.trim())).toBeGreaterThanOrEqual(min);
});

// ---- Tên học viên dẫn tới hồ sơ (@BR-f14-chinh-hanh-vi-nho-016) ----

Given('coach có học viên {string}', async function (this: E2EWorld, fullName: string) {
  await createProfile(this, fullName);
});

// @BR-f14-chinh-hanh-vi-nho-016: tìm theo email duy nhất (DB giữ học viên cùng tên của lần chạy trước) rồi bấm tên
When('coach chọn tên {string} trong việc cần xử lý', async function (this: E2EWorld, fullName: string) {
  await openDashboard(this);
  await this.page.getByLabel('Tìm học viên', { exact: true }).fill(this.student!.email);
  const row = this.page.getByRole('row').filter({ hasText: this.student!.email });
  await expect(row).toHaveCount(1);
  await row.locator('a.name').filter({ hasText: fullName }).click();
});

// @BR-f14-chinh-hanh-vi-nho-016
Then('coach đang xem hồ sơ của học viên {string}', async function (this: E2EWorld, fullName: string) {
  await expect(this.page).toHaveURL(new RegExp(`/hoc-vien/${this.student!.id}$`));
  await expect(this.page.getByRole('heading', { level: 1, name: fullName, exact: true })).toBeVisible();
});

// ---- Tiến độ phase trên hồ sơ (@BR-f14-chinh-hanh-vi-nho-018) ----

// Phase Đang chạy theo dõi Ngủ + Tuân thủ (tập, ăn), bắt đầu 7n + 1 ngày trước → tuần n đã qua trọn; học viên check-in mỗi ngày của tuần n qua API client
Given('học viên {string} có phase đang chạy theo dõi tuân thủ ăn và ngủ, tuần {int} check-in tuân thủ ăn {int} và ngủ {int} giờ mỗi ngày đã qua',
  async function (this: E2EWorld, fullName: string, week: number, diet: number, sleep: number) {
    const student = await createActivatedStudent(this, fullName, 'f14');
    this.student = { id: student.id, fullName, email: student.email };

    const headers = await adminHeaders(this);
    const exerciseId = await createExercise(this, headers, `Chest press ${unique()}`);
    const startOffset = -(7 * week + 1);
    const startDate = vnDate(startOffset);
    const info = { name: `Phase 1 ${unique()}`, startDate, weeks: 4, sessionsPerWeek: 1, goal: null, scheduleNote: null };
    const created = await this.page.request.post(`${ADMIN_URL}/api/admin/students/${student.id}/phases`, { headers, data: info });
    expect(created.status()).toBe(201);
    const draft = (await created.json()) as { id: string; version: string };
    const sessions = [{
      id: null, name: 'Push', type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: 0,
      exercises: [{ id: null, exerciseId, sets: 3, reps: '8-12', rir: null, restSeconds: 120, note: null }],
    }];
    const body = { ...info, checkInMetrics: ['Sleep', 'Adherence'] }; // thân lưu nháp: chỉ số check-in phase theo dõi
    expect(await saveAndPublish(this, headers, draft, body, sessions)).toBe('Running');

    const login = await this.page.request.post(`${CLIENT_URL}/api/auth/login`,
      { data: { email: student.email, password: OWN_PASSWORD, app: 'client' } });
    expect(login.status()).toBe(200);
    const { accessToken } = (await login.json()) as { accessToken: string };
    for (let day = 0; day < 7; day++) {
      const date = vnDate(startOffset + 7 * (week - 1) + day);
      const res = await this.page.request.put(`${CLIENT_URL}/api/client/me/check-ins/${date}`,
        { headers: { authorization: `Bearer ${accessToken}` }, data: { sleepHours: sleep, dietAdherence: diet } });
      expect(res.status()).toBe(200);
    }
  });

When('coach xem tiến độ phase đó trên hồ sơ học viên', async function (this: E2EWorld) {
  await this.page.goto(`${ADMIN_URL}/hoc-vien/${this.student!.id}`);
  await expect(this.page.locator('section[aria-labelledby="h-ss"] table')).toBeVisible();
});

/** Ô của chỉ số `label` ở tuần `week` trong bảng "Chỉ tiêu và thực tế" (ô 0 = chỉ tiêu, ô n = tuần n): "8,0 7/7 ngày". */
async function expectWeekValue(world: E2EWorld, label: string, week: number, value: string): Promise<void> {
  const table = world.page.locator('section[aria-labelledby="h-ss"] table');
  await expect(table.locator('thead th').nth(week + 1)).toHaveText(new RegExp(`^\\s*Tuần ${week}\\s*$`));
  const row = table.getByRole('row').filter({ has: world.page.getByRole('rowheader', { name: label, exact: true }) });
  const escaped = value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  await expect(row.locator('td').nth(week)).toHaveText(new RegExp(`^\\s*${escaped}\\s+\\d+/\\d+ ngày\\s*$`));
}

// @BR-f14-chinh-hanh-vi-nho-018: giá trị tròn vẫn có một chữ số thập phân viết bằng dấu phẩy
Then('tuần {int} có tuân thủ ăn {string} và ngủ {string}', async function (this: E2EWorld, week: number, diet: string, sleep: string) {
  await expectWeekValue(this, 'Tuân thủ ăn', week, diet);
  await expectWeekValue(this, 'Ngủ TB', week, sleep);
});
