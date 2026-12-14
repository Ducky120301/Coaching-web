import { expect } from './expect';
import { ADMIN_URL } from './env';
import { E2EWorld } from './world';
import { apiWeekday } from './feature-dates';

/**
 * Dựng phase qua API admin cho e2e @web (dùng chung F09/F10/F11/F12/F13): tạo bài trong thư viện, lưu nháp buổi + bài rồi phát hành,
 * tạo phiên bản giáo án (F06b). Bên gọi tự đặt tên duy nhất (DB compose giữ dữ liệu).
 */
type Headers = Record<string, string>;
interface Category { id: string; name: string; }

export interface PhaseInfo {
  name: string;
  startDate: string;
  weeks: number;
  sessionsPerWeek: number;
  goal: string | null;
  scheduleNote: string | null;
}

export interface ExerciseRow {
  id: string | null;
  exerciseId: string;
  sets: number | null;
  reps: string | null;
  rir: string | null;
  restSeconds: number | null;
  note: string | null;
}

export interface SessionRow {
  id: string | null;
  name: string;
  type: string | null;
  muscleGroups: string | null;
  durationMinutes: number | null;
  note: string | null;
  weekday: number | null;
  exercises: ExerciseRow[];
}

/** Bài mới trong thư viện (nhóm cơ `muscleGroup`, dụng cụ Machine); trả id. */
interface Categories { muscleGroups: Category[]; equipment: Category[]; }
const categoriesOf = new WeakMap<E2EWorld, Categories>();

/** Nhóm cơ / dụng cụ của thư viện — đọc một lần mỗi scenario. */
async function categories(world: E2EWorld, headers: Headers): Promise<Categories> {
  const cached = categoriesOf.get(world);
  if (cached) return cached;
  const cats = await world.page.request.get(`${ADMIN_URL}/api/admin/exercise-categories`, { headers });
  expect(cats.ok()).toBe(true);
  const loaded = (await cats.json()) as Categories;
  categoriesOf.set(world, loaded);
  return loaded;
}

export async function createExercise(world: E2EWorld, headers: Headers, name: string, muscleGroup = 'Ngực'): Promise<string> {
  const { muscleGroups, equipment } = await categories(world, headers);
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/exercises`, {
    headers,
    data: { name, muscleGroupId: muscleGroups.find((c) => c.name === muscleGroup)!.id, equipmentId: equipment.find((c) => c.name === 'Machine')!.id },
  });
  expect(created.status()).toBe(201);
  return ((await created.json()) as { id: string }).id;
}

/** Lưu nháp thông tin + buổi (PUT) của phase nháp vừa tạo rồi phát hành (không "bắt đầu hôm nay"); trả trạng thái sau phát hành. */
export async function saveAndPublish(world: E2EWorld, headers: Headers, draft: { id: string; version: string }, info: PhaseInfo,
  sessions: SessionRow[]): Promise<string> {
  const saved = await world.page.request.put(`${ADMIN_URL}/api/admin/phases/${draft.id}`, { headers, data: { ...info, sessions, version: draft.version } });
  expect(saved.status()).toBe(200);
  const { version } = (await saved.json()) as { version: string };
  const published = await world.page.request.post(`${ADMIN_URL}/api/admin/phases/${draft.id}/publish`, { headers, data: { version, startToday: false } });
  expect(published.status()).toBe(200);
  return ((await published.json()) as { status: string }).status;
}

/**
 * Phase nháp vừa tạo đủ điều kiện phát hành: một buổi "Push" (thứ của ngày bắt đầu) có một bài mới tên `exerciseName` (`sets` set), rồi phát hành.
 * Trả trạng thái sau phát hành (bắt đầu đã qua → Running, tương lai → Scheduled).
 */
export async function fillPublishablePhase(world: E2EWorld, headers: Headers, draft: { id: string; version: string }, info: PhaseInfo,
  exerciseName: string, sets: number): Promise<string> {
  const exerciseId = await createExercise(world, headers, exerciseName);
  const sessions: SessionRow[] = [{
    id: null, name: 'Push', type: null, muscleGroups: null, durationMinutes: null, note: null, weekday: apiWeekday(info.startDate),
    exercises: [{ id: null, exerciseId, sets, reps: '8-12', rir: null, restSeconds: 120, note: null }],
  }];
  return saveAndPublish(world, headers, draft, { ...info, sessionsPerWeek: sessions.length }, sessions);
}

interface PhaseDetail extends PhaseInfo {
  version: string;
  sessions: (Omit<SessionRow, 'exercises'> & { id: string; exercises: (ExerciseRow & { id: string; name: string; sets: number })[] })[];
}

/**
 * F06b: phiên bản hiệu lực `effectiveDate` (`yyyy-MM-dd`) chỉ đổi số set bài `exerciseName` (tên thật) từ `from` lên `to`; nội dung khác giữ nguyên
 * (thân như "Lưu phiên bản" của trình soạn, thực đơn không gửi = giữ nguyên).
 */
export async function createSetsVersion(world: E2EWorld, headers: Headers, phaseId: string, effectiveDate: string, exerciseName: string,
  from: number, to: number, reason: string): Promise<void> {
  const res = await world.page.request.get(`${ADMIN_URL}/api/admin/phases/${phaseId}`, { headers });
  expect(res.ok()).toBe(true);
  const phase = (await res.json()) as PhaseDetail;
  const rows = phase.sessions.flatMap((s) => s.exercises).filter((e) => e.name === exerciseName);
  expect(rows.map((e) => e.sets)).toContain(from);
  const sessions: SessionRow[] = phase.sessions.map((s) => ({
    id: s.id, name: s.name, type: s.type, muscleGroups: s.muscleGroups, durationMinutes: s.durationMinutes, note: s.note, weekday: s.weekday,
    exercises: s.exercises.map((e) => ({
      id: e.id, exerciseId: e.exerciseId, sets: e.name === exerciseName && e.sets === from ? to : e.sets, reps: e.reps, rir: e.rir,
      restSeconds: e.restSeconds, note: e.note,
    })),
  }));
  const info: PhaseInfo = {
    name: phase.name, startDate: phase.startDate, weeks: phase.weeks, sessionsPerWeek: phase.sessionsPerWeek, goal: phase.goal, scheduleNote: phase.scheduleNote,
  };
  const created = await world.page.request.post(`${ADMIN_URL}/api/admin/phases/${phaseId}/versions`, {
    headers, data: { version: phase.version, effectiveDate, reason, content: { ...info, sessions, version: phase.version } },
  });
  expect(created.status()).toBe(201);
}

/**
 * F14: coach kết thúc phase Đang chạy qua API (POST …/end, kết luận bắt buộc — BR-f10-chuyen-phase-002). Compose chạy đồng hồ thật nên ngày kết thúc
 * thực tế luôn là hôm nay (Phase.End dùng IClock.Today) — không có API dựng phase "đã kết thúc hôm qua".
 */
export async function endPhase(world: E2EWorld, headers: Headers, phaseId: string): Promise<void> {
  const res = await world.page.request.get(`${ADMIN_URL}/api/admin/phases/${phaseId}`, { headers });
  expect(res.ok()).toBe(true);
  const { version } = (await res.json()) as { version: string };
  const ended = await world.page.request.post(`${ADMIN_URL}/api/admin/phases/${phaseId}/end`,
    { headers, data: { version, conclusion: 'Kết thúc phase (e2e).' } });
  expect(ended.status()).toBe(200);
}
