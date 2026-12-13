import { Given, Then, When } from '@cucumber/cucumber';
import { expect } from '../support/expect';
import { ADMIN, ADMIN_URL } from '../support/env';
import { E2EWorld } from '../support/world';

/**
 * F10 — màn AD07 "Tổng kết và chuyển phase" (prototype AdChuyenPhase). Compose chạy đồng hồ thật: phase bắt đầu hôm nay (giờ VN) và mọi thao tác trong
 * cùng ngày (tạm dừng rồi tiếp tục cùng ngày = dừng 0 ngày — BR-f10-chuyen-phase-020). DB compose giữ dữ liệu → học viên / bài có hậu tố duy nhất.
 */
interface Category { id: string; name: string; }

const unique = () => `e2e${Date.now()}${Math.floor(Math.random() * 1000)}`;

async function authHeaders(world: E2EWorld): Promise<Record<string, string>> {
  const res = await world.page.request.post(`${ADMIN_URL}/api/auth/login`,
    { data: { email: ADMIN.email, password: ADMIN.password, app: 'admin' } });
  expect(res.ok()).toBe(true);
  const { accessToken } = (await res.json()) as { accessToken: string };
  return { authorization: `Bearer ${accessToken}` };
}

/** Ngày nghiệp vụ hôm nay theo giờ Việt Nam (UTC+7), dạng yyyy-MM-dd. */
function todayVn(): string {
  return new Date(Date.now() + 7 * 3600_000).toISOString().slice(0, 10);
}

/** weekday của API (0 = Thứ Hai … 6 = Chủ nhật) của ngày yyyy-MM-dd. */
function weekdayOf(date: string): number {
  const [y, m, d] = date.split('-').map(Number);
  return (new Date(Date.UTC(y, m - 1, d)).getUTCDay() + 6) % 7;
}

async function openSummary(world: E2EWorld): Promise<void> {
  const { studentId, phaseId, phaseName } = world.summaryPlan!;
  await world.page.goto(`${ADMIN_URL}/hoc-vien/${studentId}/giao-an/${phaseId}/tong-ket`);
  await expect(world.page.getByRole('heading', { level: 1, name: `Tổng kết ${phaseName}`, exact: true })).toBeVisible();
}

// Background F10: ngày cụ thể kiểm ở @api (Reqnroll, đồng hồ giả); @web dùng hôm nay thật (như bước "hôm nay là {string}" của account.steps)
Given('hôm nay là {string} theo giờ Việt Nam', function (this: E2EWorld, _date: string) { /* xem chú thích trên */ });

// Phase Đang chạy dựng qua API: học viên mới, một bài mới trong thư viện, phase nháp 1 buổi/tuần xếp đúng thứ hôm nay, phát hành (bắt đầu hôm nay → Đang chạy)
Given('học viên {string} có phase {string} đang chạy từ hôm nay, {int} tuần',
  async function (this: E2EWorld, fullName: string, phaseName: string, weeks: number) {
    const headers = await authHeaders(this);
    const student = await this.page.request.post(`${ADMIN_URL}/api/admin/students`,
      { headers, data: { fullName, email: `f10+${unique()}@example.com` } });
    expect(student.status()).toBe(201);
    const { id: studentId } = (await student.json()) as { id: string };

    const cats = await this.page.request.get(`${ADMIN_URL}/api/admin/exercise-categories`, { headers });
    expect(cats.ok()).toBe(true);
    const { muscleGroups, equipment } = (await cats.json()) as { muscleGroups: Category[]; equipment: Category[] };
    const exercise = await this.page.request.post(`${ADMIN_URL}/api/admin/exercises`, {
      headers,
      data: {
        name: `Goblet squat ${unique()}`,
        muscleGroupId: muscleGroups.find((c) => c.name === 'Đùi trước')!.id,
        equipmentId: equipment.find((c) => c.name === 'Machine')!.id,
      },
    });
    expect(exercise.status()).toBe(201);
    const { id: exerciseId } = (await exercise.json()) as { id: string };

    const startDate = todayVn();
    const info = { name: phaseName, startDate, weeks, sessionsPerWeek: 1, goal: null, scheduleNote: null };
    const created = await this.page.request.post(`${ADMIN_URL}/api/admin/students/${studentId}/phases`, { headers, data: info });
    expect(created.status()).toBe(201);
    const draft = (await created.json()) as { id: string; version: string };
    const sessions = [{
      id: null, name: 'Full body', type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: weekdayOf(startDate),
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
    this.summaryPlan = { studentId, phaseId: draft.id, phaseName };
  });

// @BR-f10-chuyen-phase-014
When('coach tạm dừng phase {string} trên màn tổng kết', async function (this: E2EWorld, phaseName: string) {
  await openSummary(this);
  await this.page.getByRole('radio', { name: /^Tạm dừng/ }).check();
  await this.page.getByRole('button', { name: `Tạm dừng ${phaseName}`, exact: true }).click();
  await expect(this.page.getByRole('status')).toHaveText(`Đã tạm dừng ${phaseName}.`);
});

// @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-019
When('coach tiếp tục phase {string} trên màn tổng kết và xác nhận lịch', async function (this: E2EWorld, phaseName: string) {
  await this.page.getByRole('radio', { name: /^Tiếp tục/ }).check();
  await expect(this.page.getByText('Lịch sau khi lùi', { exact: true })).toBeVisible();
  await this.page.getByRole('checkbox', { name: 'Tôi đã xem lịch sau khi lùi' }).check();
  await this.page.getByRole('button', { name: `Tiếp tục ${phaseName}`, exact: true }).click();
  await expect(this.page.getByRole('status')).toHaveText(new RegExp(`^Đã tiếp tục ${phaseName}, kết thúc \\d\\d/\\d\\d\\.$`));
});

// @BR-f10-chuyen-phase-002
When('coach kết thúc phase {string} trên màn tổng kết với kết luận {string}',
  async function (this: E2EWorld, phaseName: string, conclusion: string) {
    await this.page.getByRole('radio', { name: /^Kết thúc/ }).check();
    await this.page.getByLabel('Kết luận phase', { exact: true }).fill(conclusion);
    await this.page.getByRole('button', { name: 'Lưu tổng kết và kết thúc phase', exact: true }).click();
    await expect(this.page.getByRole('status')).toHaveText(new RegExp(`^Đã lưu tổng kết\\. ${phaseName} kết thúc \\d\\d/\\d\\d\\.$`));
  });

// @BR-f10-chuyen-phase-006: mở lại màn — phase Đã kết thúc, kết luận đã lưu, lịch sử có các dòng vừa làm
Then('màn tổng kết phase {string} báo đã kết thúc với kết luận {string}',
  async function (this: E2EWorld, _phaseName: string, conclusion: string) {
    await openSummary(this);
    await expect(this.page.locator('.badge')).toHaveText('Đã kết thúc');
    await expect(this.page.getByLabel('Kết luận phase', { exact: true })).toHaveValue(conclusion);
    const history = this.page.locator('.history li');
    await expect(history.first()).toContainText('Đã kết thúc');
    await expect(history.filter({ hasText: /\d\d:\d\d Tạm dừng · /})).toHaveCount(1);
    await expect(history.filter({ hasText: 'Đang chạy lại sau 0 ngày tạm dừng' })).toHaveCount(1);
  });
