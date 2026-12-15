import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { catchError, firstValueFrom, forkJoin, of } from 'rxjs';
import { ExercisesApi, problemCode, problemTitle } from '../exercises/exercises.api';
import { FoodListItem } from '../foods/food.models';
import { FoodsApi } from '../foods/foods.api';
import { StudentDetail } from '../students/student.models';
import { StudentsApi } from '../students/students.api';
import { displayRange, restLabel, rirFromRpe, rpeFromRir } from './dose';
import { LibraryGroup, groupLibrary } from './exercise-options';
import { MenuEditorComponent } from './menu-editor.component';
import { dayTotals } from './nutrition-math';
import {
  CheckInMetricCode, DEFAULT_DOSE, MealModel, MenuModel, PHASE_STATUS_LABEL, PendingVersionMeta, PhaseDetail, PhaseVersionBody, REPS_OPTIONS, REST_OPTIONS, RIR_OPTIONS, RPE_OPTIONS, SESSIONS_PER_WEEK_OPTIONS, SESSION_TYPES,
  SETS_OPTIONS, STUDENT_ENDED_NOTICE, SavePhaseBody, SupplementModel, TargetsModel, WEEKDAY_LABELS, WEEK_OPTIONS, defaultMuscles, effectiveDateRange, formatDayMonth, phaseEndDate, phaseStatusNotice,
  versionSavedNotice, vietnamTodayIso,
} from './plan.models';
import { PhaseVersionsComponent } from './phase-versions.component';
import { PlansApi } from './plans.api';
import { SupplementsEditorComponent } from './supplements-editor.component';
import { TargetsEditorComponent, TargetsField } from './targets-editor.component';
import { HasUnsavedChanges, UNSAVED_CHANGES_PROMPT } from './unsaved-changes.guard';

export const VERSION_CONFLICT = 'Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất.';

/** Bản đang soạn (chưa lưu). `key` chỉ để track trong @for, không so khi tính "có thay đổi". */
interface DraftExercise {
  key: number;
  id: string | null;
  exerciseId: string | null;
  name: string;
  sets: number;
  reps: string;
  rir: string;
  rpe: string;
  restSeconds: number;
  note: string;
}

interface DraftSession {
  key: number;
  id: string | null;
  name: string;
  type: string | null;
  muscleGroups: string;
  durationMinutes: number | null;
  note: string | null;
  weekday: number | null;
  exercises: DraftExercise[];
}

interface DraftPhase {
  name: string;
  startDate: string;
  weeks: number;
  sessionsPerWeek: number;
  goal: string;
  scheduleNote: string;
  sessions: DraftSession[];
  /** F05b — thực đơn đang soạn (chỉ trường sửa được; số liệu tính lại ở web). */
  meals: MealModel[];
  /** @ADR-f05b-thuc-don-chi-tieu-006: coach đã bấm "Chốt làm thực đơn gốc", chờ "Lưu nháp". */
  pin: boolean;
  supplements: SupplementModel[];
  targets: TargetsModel;
  checkInMetrics: CheckInMetricCode[];
}

type Tab = 'tong' | 'lich' | 'dd' | 'ci';
type DoseField = 'sets' | 'reps' | 'rir' | 'rpe' | 'restSeconds';

let nextKey = 0;
const pad = (n: number) => String(n).padStart(2, '0');
const serialize = (d: DraftPhase) => JSON.stringify(d, (k, v) => (k === 'key' ? undefined : v));
let localId = 0;
/** "12:00:00" (TimeOnly của API) → "12:00" cho input type=time và body PUT. */
const hhmm = (t: string | null | undefined) => (t ? t.slice(0, 5) : null);

function toMeals(meals: MealModel[]): MealModel[] {
  return meals.map((m) => ({
    id: m.id, originalMealId: m.originalMealId ?? null, name: m.name, startTime: hhmm(m.startTime), endTime: hhmm(m.endTime),
    items: m.items.map((i) => ({
      id: i.id, originalItemId: i.originalItemId ?? null, foodId: i.foodId, name: i.name, group: i.group, unit: i.unit,
      quantity: i.quantity, per: i.per,
    })),
  }));
}

const LOCAL = 'local-';

/** @BR-f06a-phat-hanh-vong-doi-031: `issues[].text` của phase.not_publishable (extensions làm phẳng ra cấp gốc ProblemDetails). */
function problemIssues(error: unknown): string[] {
  if (problemCode(error) !== 'phase.not_publishable' || !(error instanceof HttpErrorResponse) || !Array.isArray(error.error?.issues)) return [];
  return (error.error.issues as { text?: unknown }[]).map((i) => i.text).filter((t): t is string => typeof t === 'string');
}

/**
 * Lineage thật (Id bữa/món gốc của server) của một lineage trong bản nháp: id tạm `local-N` của bản chép cục bộ → lineage server
 * mà bản chép đó mang; id khác giữ nguyên.
 */
function serverLineage(menu: MenuModel | null): { meal: (id?: string | null) => string | null; item: (id?: string | null) => string | null } {
  const meals = new Map<string, string | null>();
  const items = new Map<string, string | null>();
  for (const m of menu?.meals ?? []) {
    if (m.id?.startsWith(LOCAL)) meals.set(m.id, m.originalMealId ?? null);
    for (const i of m.items) if (i.id?.startsWith(LOCAL)) items.set(i.id, i.originalItemId ?? null);
  }
  const resolve = (map: Map<string, string | null>) => (id?: string | null) => (id && id.startsWith(LOCAL) ? map.get(id) ?? null : id ?? null);
  return { meal: resolve(meals), item: resolve(items) };
}

const PIN_NEEDS_QUANTITY = 'Nhập lượng cho mọi món trước khi chốt thực đơn gốc.';

const hasBlankQuantity = (meals: MealModel[]): boolean => meals.some((m) => m.items.some((i) => i.quantity === null));

/**
 * @ADR-f05b-thuc-don-chi-tieu-006 @BR-f05b-thuc-don-chi-tieu-023: chốt trên web = chép thực đơn đang soạn thành bản gốc cục bộ
 * (id tạm) và nối bữa/món vào bản chép → hết đánh dấu khác gốc ngay; server chép lại thật khi lưu với `pinOriginalMenu: true`.
 * Bản chép giữ lineage server của từng bữa/món (vd. sau "Về thực đơn gốc") để `toBody` vẫn gửi nó → server chụp theo nhánh (b)
 * của @ADR-f05b-thuc-don-chi-tieu-003 (bản chụp lúc chốt), không chụp lại thư viện (@BR-f05b-thuc-don-chi-tieu-027).
 */
function pinCopy(meals: MealModel[], previous: MenuModel | null): { meals: MealModel[]; original: MenuModel } {
  const lineage = serverLineage(previous);
  const copies = meals.map((m) => ({
    ...m, id: `${LOCAL}${++localId}`, originalMealId: lineage.meal(m.originalMealId),
    items: m.items.map((i) => ({ ...i, id: `${LOCAL}${++localId}`, originalItemId: lineage.item(i.originalItemId) })),
  }));
  return {
    original: { meals: copies, totals: dayTotals(copies) },
    meals: meals.map((m, mi) => ({
      ...m, originalMealId: copies[mi].id,
      items: m.items.map((i, ii) => ({ ...i, originalItemId: copies[mi].items[ii].id })),
    })),
  };
}

/**
 * BUG-02: sau khi server chốt bản chép cục bộ, lineage id tạm của thực đơn đang soạn → id bữa/món gốc server cùng vị trí
 * (server chép bữa/món theo đúng thứ tự). Id tạm không còn bản tương ứng → null.
 */
function relink(meals: MealModel[], local: MenuModel | null, server: MenuModel | null): MealModel[] {
  const ids = new Map<string, string>();
  (local?.meals ?? []).forEach((m, mi) => {
    const sm = server?.meals[mi];
    if (!m.id || !sm?.id) return;
    ids.set(m.id, sm.id);
    m.items.forEach((i, ii) => {
      const si = sm.items[ii];
      if (i.id && si?.id) ids.set(i.id, si.id);
    });
  });
  const map = (id?: string | null) => (id && id.startsWith(LOCAL) ? ids.get(id) ?? null : id ?? null);
  return meals.map((m) => ({
    ...m, originalMealId: map(m.originalMealId),
    items: m.items.map((i) => ({ ...i, originalItemId: map(i.originalItemId) })),
  }));
}

function toDraft(p: PhaseDetail): DraftPhase {
  return {
    name: p.name, startDate: p.startDate, weeks: p.weeks, sessionsPerWeek: p.sessionsPerWeek, goal: p.goal ?? '', scheduleNote: p.scheduleNote ?? '',
    sessions: p.sessions.map((s) => ({
      key: ++nextKey, id: s.id, name: s.name, type: s.type, muscleGroups: s.muscleGroups ?? '', durationMinutes: s.durationMinutes, note: s.note,
      weekday: s.weekday,
      exercises: s.exercises.map((e) => ({
        key: ++nextKey, id: e.id, exerciseId: e.exerciseId, name: e.name, sets: e.sets, reps: e.reps, rir: e.rir, rpe: e.rpe,
        restSeconds: e.restSeconds, note: e.note ?? '',
      })),
    })),
    meals: toMeals(p.menu.meals),
    pin: false,
    supplements: p.supplements.map((s) => ({ name: s.name, dose: s.dose, group: s.group, timing: s.timing })),
    targets: { ...p.targets },
    checkInMetrics: p.checkInMetrics.map((c) => c.code),
  };
}

/** @ADR-f05a-phase-buoi-tap-003: gửi trọn phase; dòng không `id` là bài mới; chỉ gửi RIR (@ADR-f05a-phase-buoi-tap-004). */
function toBody(d: DraftPhase, version: string, original: MenuModel | null): SavePhaseBody {
  const lineage = serverLineage(d.pin ? original : null);
  return {
    name: d.name.trim(), startDate: d.startDate || null, weeks: d.weeks, sessionsPerWeek: d.sessionsPerWeek,
    goal: d.goal.trim() || null, scheduleNote: d.scheduleNote.trim() || null, version,
    sessions: d.sessions.map((s) => ({
      id: s.id, name: s.name.trim(), type: s.type, muscleGroups: s.muscleGroups.trim() || null, durationMinutes: s.durationMinutes, note: s.note,
      weekday: s.weekday,
      exercises: s.exercises.map((e) => ({
        id: e.id, exerciseId: e.exerciseId as string, sets: e.sets, reps: e.reps, rir: e.rir, restSeconds: e.restSeconds, note: e.note.trim() || null,
      })),
    })),
    // @BR-f05b-thuc-don-chi-tieu-001 … 012: gửi trọn thực đơn; lần chốt chưa lưu gửi lineage server thay id tạm (server nối lại sau khi chốt)
    meals: d.meals.map((m) => ({
      id: m.id ?? null, originalMealId: lineage.meal(m.originalMealId), name: m.name.trim(),
      startTime: m.startTime, endTime: m.endTime,
      items: m.items.map((i) => ({
        id: i.id ?? null, originalItemId: lineage.item(i.originalItemId), foodId: i.foodId, quantity: i.quantity as number,
      })),
    })),
    pinOriginalMenu: d.pin,
    // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-031 @BR-f05b-thuc-don-chi-tieu-034
    supplements: d.supplements.map((s) => ({
      name: s.name.trim(), dose: s.dose?.trim() || null, group: s.group, timing: s.timing?.trim() || null,
    })),
    // @BR-f05b-thuc-don-chi-tieu-035 … 042 (server kiểm lại); @BR-f05b-thuc-don-chi-tieu-043: tập con theo thứ tự cố định
    targets: { ...d.targets, weight: d.targets.weight?.trim() || null },
    checkInMetrics: d.checkInMetrics,
  };
}

/** Soạn phase — prototype AdSoanGiaoAn (tab Tổng quan phase, Lịch và buổi tập, Dinh dưỡng, Check-in và chỉ tiêu). */
@Component({
  selector: 'app-phase-editor',
  imports: [RouterLink, PhaseVersionsComponent, MenuEditorComponent, SupplementsEditorComponent, TargetsEditorComponent],
  templateUrl: './phase-editor.component.html',
  styleUrl: './phase-editor.component.scss',
  host: { '(window:beforeunload)': 'onBeforeUnload($event)' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseEditorComponent implements OnInit, HasUnsavedChanges {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();
  /** Route param `:phaseId`. */
  readonly phaseId = input.required<string>();

  private readonly plans = inject(PlansApi);
  private readonly students = inject(StudentsApi);
  private readonly exercises = inject(ExercisesApi);
  private readonly foodsApi = inject(FoodsApi);
  /** Thư viện thực phẩm (F04 `list()`: sắp theo tên, đủ số liệu; ẩn/không ẩn — editor chỉ cho chọn món không ẩn). */
  protected readonly foods = signal<FoodListItem[]>([]);
  /** Thực đơn gốc đang dùng để so: của server, hoặc bản chép cục bộ sau khi bấm Chốt. */
  protected readonly original = signal<MenuModel | null>(null);
  /** BUG-02 @BR-f05b-thuc-don-chi-tieu-023: thực đơn đang soạn đúng lúc bấm Chốt (đã nối vào bản chép) — chờ "Lưu nháp". */
  private pinnedMeals: MealModel[] | null = null;
  /** false khi targets-editor còn ô chữ không đọc được. */
  protected readonly targetsValid = signal(true);
  /** Lỗi target.* của lần lưu gần nhất, theo extensions.field. */
  protected readonly targetErrors = signal<Partial<Record<TargetsField, string>>>({});

  protected readonly phase = signal<PhaseDetail | null>(null);
  protected readonly draft = signal<DraftPhase | null>(null);
  private readonly baseline = signal('');
  protected readonly student = signal<StudentDetail | null>(null);
  protected readonly library = signal<LibraryGroup[]>([]);
  protected readonly tab = signal<Tab>('lich');
  private readonly selected = signal(0);
  protected readonly busy = signal(false);
  /** Số yêu cầu liều mặc định thư viện đang chờ — chưa lưu khi còn chờ để dòng không lưu với liều tạm. */
  protected readonly pendingDefaults = signal(0);
  protected readonly loadFailed = signal(false);
  protected readonly conflict = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  private readonly savedAt = signal<Date | null>(null);
  /** @ADR-f06b-phien-ban-giao-an-007: phase Đang chạy — 'view' (bản đang áp dụng, chỉ xem) hoặc 'version' (soạn phiên bản). */
  protected readonly mode = signal<'view' | 'version'>('view');
  /** Bản chờ đang sửa; null = tạo phiên bản mới. */
  protected readonly editing = signal<PendingVersionMeta | null>(null);
  protected readonly effectiveDate = signal('');
  protected readonly reason = signal('');
  /** Ngày hiệu lực + lý do lúc mở chế độ phiên bản — gõ khác đi cũng là thay đổi chưa lưu (final review F06b T6-2). */
  private readonly versionStart = signal({ effectiveDate: '', reason: '' });
  /** Thay đổi chưa lưu: nội dung, hoặc ngày hiệu lực / lý do đang soạn phiên bản. */
  private readonly unsaved = computed(() => {
    if (this.dirty()) return true;
    const start = this.versionStart();
    return this.mode() === 'version' && (this.effectiveDate() !== start.effectiveDate || this.reason() !== start.reason);
  });
  /** Câu báo thành công (`.msg.ok`). */
  protected readonly notice = signal<string | null>(null);
  /** NFR-f06b-phien-ban-giao-an-001: hôm nay theo giờ Việt Nam — lấy lại mỗi lần mở chế độ phiên bản. */
  protected readonly today = signal(vietnamTodayIso());

  protected readonly weekOptions = WEEK_OPTIONS;
  protected readonly sessionsPerWeekOptions = SESSIONS_PER_WEEK_OPTIONS;
  protected readonly typeOptions = SESSION_TYPES;
  protected readonly setsOptions = SETS_OPTIONS;
  protected readonly repsOptions = REPS_OPTIONS;
  protected readonly rirOptions = RIR_OPTIONS;
  protected readonly rpeOptions = RPE_OPTIONS;
  protected readonly restOptions = REST_OPTIONS;
  protected readonly statusLabel = PHASE_STATUS_LABEL;
  protected readonly endedNotice = STUDENT_ENDED_NOTICE;
  protected readonly displayRange = displayRange;
  protected readonly restLabel = restLabel;

  // NFR-f05a-phase-buoi-tap-003
  protected readonly dirty = computed(() => {
    const d = this.draft();
    return d !== null && serialize(d) !== this.baseline();
  });
  // @BR-f06a-phat-hanh-vong-doi-033: Kết thúc chỉ xem; @ADR-f06b-phien-ban-giao-an-007: Đang chạy chỉ xem trừ khi đang soạn phiên bản
  // (lưu trực tiếp vẫn 409 phase.not_editable — @BR-f06a-phat-hanh-vong-doi-032)
  protected readonly locked = computed(() => {
    const status = this.phase()?.status;
    // @BR-f10-chuyen-phase-015: phase Tạm dừng chỉ xem (không có chế độ phiên bản)
    return status === 'Ended' || status === 'Paused' || (status === 'Running' && this.mode() !== 'version');
  });
  /** Lưu trực tiếp (Lưu nháp / Lưu thay đổi) chỉ cho Nháp và Đã lên lịch — phase Đang chạy lưu bằng phiên bản. */
  protected readonly canSaveDirect = computed(() => {
    const status = this.phase()?.status;
    return status === 'Draft' || status === 'Scheduled';
  });
  /** @BR-f06b-phien-ban-giao-an-003: phiên bản không đổi ngày bắt đầu và số tuần. */
  protected readonly datesLocked = computed(() => this.phase()?.status === 'Running' || this.phase()?.status === 'Paused');
  /** @ADR-f06b-phien-ban-giao-an-007 @BR-f06b-phien-ban-giao-an-005: nút phiên bản ở chế độ xem; học viên đã kết thúc coaching → không có. */
  protected readonly versionActions = computed(() =>
    this.phase()?.status === 'Running' && this.mode() === 'view' && this.student()?.coachingStatus !== 'Ended');
  protected readonly pendingNotice = computed(() => {
    const v = this.phase()?.pendingVersion;
    return v && this.mode() === 'view' ? `Bản ${v.number} chờ hiệu lực từ ${formatDayMonth(v.effectiveDate)}.` : null;
  });
  /** @BR-f06b-phien-ban-giao-an-008 @BR-f06b-phien-ban-giao-an-009 @BR-f06b-phien-ban-giao-an-010 */
  protected readonly dateRange = computed(() => {
    const p = this.phase();
    return p ? effectiveDateRange(this.today(), p.endDate) : null;
  });
  // @BR-f05a-phase-buoi-tap-031: server vẫn chặn (409 phase.student_ended); màn chỉ tắt Lưu nháp
  protected readonly readOnly = computed(() => this.student()?.coachingStatus === 'Ended' || this.locked());
  // @ADR-f06a-phat-hanh-vong-doi-013: câu trạng thái theo bản đã lưu (không theo ngày đang soạn)
  protected readonly statusNotice = computed(() => {
    const p = this.phase();
    return p ? phaseStatusNotice(p) : null;
  });
  // @BR-f06a-phat-hanh-vong-doi-030: phase Đã lên lịch lưu "thay đổi", không phải "nháp"
  protected readonly saveLabel = computed(() => (this.phase()?.status === 'Scheduled' ? 'Lưu thay đổi' : 'Lưu nháp'));
  /** @BR-f06a-phat-hanh-vong-doi-031: các buổi vi phạm của lần lưu gần nhất. */
  protected readonly issues = signal<string[]>([]);
  protected readonly libraryIds = computed(() => new Set(this.library().flatMap((g) => g.items.map((i) => i.id))));

  protected readonly lead = computed(() => {
    const at = this.savedAt();
    if (at) return `${this.phase()?.status === 'Scheduled' ? 'Đã lưu' : 'Đã lưu nháp'} lúc ${pad(at.getHours())}:${pad(at.getMinutes())}.`;
    const s = this.student();
    return s ? `Giáo án của ${s.fullName}.` : '';
  });

  // @BR-f05a-phase-buoi-tap-006 @BR-f05a-phase-buoi-tap-007: hiển thị theo bản đang soạn
  protected readonly range = computed(() => {
    const d = this.draft();
    if (!d || !d.startDate) return '';
    return `${formatDayMonth(d.startDate)} đến ${formatDayMonth(phaseEndDate(d.startDate, d.weeks))}, ${d.weeks} tuần, ${d.sessionsPerWeek} buổi mỗi tuần`;
  });

  /** Nhãn buổi trong ô thứ (prototype): CODE, trùng CODE thì "CODE (n)", chưa có kiểu thì "Buổi n". */
  protected readonly sessionOptions = computed(() => {
    const sessions = this.draft()?.sessions ?? [];
    return sessions.map((s, index) => ({
      index,
      label: s.type
        ? (sessions.filter((x) => x.type === s.type).length > 1 ? `${s.type} (${index + 1})` : s.type)
        : `Buổi ${index + 1}`,
    }));
  });

  // @BR-f05a-phase-buoi-tap-013: một lịch tuần mẫu cho mọi tuần
  protected readonly days = computed(() => {
    const sessions = this.draft()?.sessions ?? [];
    return WEEKDAY_LABELS.map((label, day) => ({ day, label, session: sessions.findIndex((s) => s.weekday === day) }));
  });

  // @BR-f05a-phase-buoi-tap-016: chỉ nhắc, không chặn lưu
  protected readonly unplaced = computed(() => {
    const sessions = this.draft()?.sessions ?? [];
    const missing = sessions.map((s, i) => ({ s, i })).filter(({ s }) => s.weekday === null);
    return missing.length
      ? 'Chưa xếp ngày cho: ' + missing.map(({ s, i }) => `Buổi ${i + 1} (${s.type ?? 'Chưa chọn'})`).join(', ')
      : '';
  });

  protected readonly current = computed(() => {
    const sessions = this.draft()?.sessions ?? [];
    if (sessions.length === 0) return null;
    const index = Math.min(this.selected(), sessions.length - 1);
    return { index, session: sessions[index] };
  });

  ngOnInit(): void {
    void this.load();
    void this.loadStudent();
    void this.loadLibrary();
    void this.loadFoods();
  }

  hasUnsavedChanges(): boolean {
    return this.unsaved();
  }

  /** NFR-f05a-phase-buoi-tap-003: đóng tab / tải lại trang khi còn thay đổi → trình duyệt hỏi. */
  protected onBeforeUnload(event: BeforeUnloadEvent): void {
    if (!this.unsaved()) return;
    event.preventDefault();
    event.returnValue = '';
  }

  protected sessionLabel(index: number, s: DraftSession): string {
    return `Buổi ${index + 1}: ${s.type ?? 'Chưa chọn'}`;
  }

  protected title(index: number, s: DraftSession): string {
    return `Buổi ${index + 1}${s.type ? `: ${s.type}` : ''}`;
  }

  protected letter(row: number): string {
    return String.fromCharCode(65 + row);
  }

  /** Cũng là "Tải lại" sau 409: lấy bản mới nhất (bỏ bản đang soạn — coach đã đọc câu báo). */
  protected async load(): Promise<void> {
    try {
      this.apply(await firstValueFrom(this.plans.getPhase(this.phaseId())));
      this.loadFailed.set(false);
    } catch {
      this.loadFailed.set(true);
    }
  }

  protected setInfo(field: 'name' | 'startDate' | 'goal' | 'scheduleNote', value: string): void {
    this.edit((d) => {
      d[field] = value;
    });
  }

  protected setNumber(field: 'weeks' | 'sessionsPerWeek', value: string): void {
    this.edit((d) => {
      d[field] = Number(value);
    });
  }

  // @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015
  protected placeSession(day: number, value: string): void {
    this.edit((d) => {
      for (const s of d.sessions) if (s.weekday === day) s.weekday = null; // thứ ≤ 1 buổi
      if (value !== '') d.sessions[Number(value)].weekday = day; // buổi ≤ 1 thứ: thứ cũ của buổi thành OFF
    });
  }

  protected pickSession(index: number): void {
    this.selected.set(index);
  }

  // @BR-f05a-phase-buoi-tap-018: chọn kiểu thì điền sẵn nhóm cơ (STYPES)
  protected setType(value: string): void {
    this.editSession((s) => {
      s.type = value || null;
      const muscles = defaultMuscles(s.type);
      if (muscles) s.muscleGroups = muscles;
    });
  }

  protected setSessionText(field: 'name' | 'muscleGroups', value: string): void {
    this.editSession((s) => {
      s[field] = value;
    });
  }

  // @BR-f05a-phase-buoi-tap-019
  protected removeSession(): void {
    const cur = this.current();
    if (!cur) return;
    if (!window.confirm(`Xoá ${this.title(cur.index, cur.session)}? Các bài trong buổi cũng bị xoá.`)) return;
    this.edit((d) => {
      d.sessions.splice(cur.index, 1);
    });
    this.selected.set(Math.max(0, cur.index - 1));
  }

  protected addExercise(): void {
    this.editSession((s) => {
      s.exercises.push({
        key: ++nextKey, id: null, exerciseId: null, name: '', sets: DEFAULT_DOSE.sets, reps: DEFAULT_DOSE.reps, rir: DEFAULT_DOSE.rir,
        rpe: rpeFromRir(DEFAULT_DOSE.rir), restSeconds: DEFAULT_DOSE.restSeconds, note: '',
      });
    });
  }

  // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-021 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034
  protected async pickExercise(row: number, exerciseId: string): Promise<void> {
    const key = this.current()!.session.exercises[row].key;
    const item = this.library().flatMap((g) => g.items).find((i) => i.id === exerciseId);
    this.editRow(key, (x) => {
      x.id = null; // bài khác = dòng mới, server chụp lại thư viện
      x.exerciseId = exerciseId || null;
      x.name = item?.name ?? '';
    });
    if (!exerciseId) return;
    this.pendingDefaults.update((n) => n + 1);
    try {
      const defaults = await firstValueFrom(this.plans.exerciseDefaults(exerciseId));
      this.editRow(key, (x) => {
        if (x.exerciseId !== exerciseId) return; // coach đã chọn bài khác trong lúc chờ
        x.name = defaults.name;
        x.sets = defaults.sets;
        x.reps = defaults.reps;
        x.rir = defaults.rir;
        x.rpe = defaults.rpe;
        x.restSeconds = defaults.restSeconds;
      });
    } catch {
      // Giữ liều đang hiện; bài ẩn/không tồn tại sẽ bị server từ chối khi lưu (plan.exercise_unavailable).
    } finally {
      this.pendingDefaults.update((n) => n - 1);
    }
  }

  // @BR-f05a-phase-buoi-tap-022
  protected moveExercise(row: number, delta: number): void {
    this.editSession((s) => {
      const target = row + delta;
      if (target < 0 || target >= s.exercises.length) return;
      [s.exercises[row], s.exercises[target]] = [s.exercises[target], s.exercises[row]];
    });
  }

  protected removeExercise(row: number): void {
    this.editSession((s) => {
      s.exercises.splice(row, 1);
    });
  }

  // @BR-f05a-phase-buoi-tap-026: nhập một chỉ số, chỉ số còn lại tự tính
  protected setDose(row: number, field: DoseField, value: string): void {
    this.editSession((s) => {
      const x = s.exercises[row];
      if (field === 'sets' || field === 'restSeconds') x[field] = Number(value);
      else if (field === 'reps') x.reps = value;
      else if (field === 'rir') {
        x.rir = value;
        x.rpe = rpeFromRir(value);
      } else {
        x.rpe = value;
        x.rir = rirFromRpe(value);
      }
    });
  }

  protected setExerciseNote(row: number, value: string): void {
    this.editSession((s) => {
      s.exercises[row].note = value;
    });
  }

  // NFR-f05b-thuc-don-chi-tieu-004: mọi thay đổi ở tab Dinh dưỡng đi qua draft → `dirty` → guard/beforeunload hỏi xác nhận
  protected setMeals(meals: MealModel[]): void {
    // BUG-02 @BR-f05b-thuc-don-chi-tieu-023: bản gốc = thực đơn lúc bấm Chốt → sửa sau đó là khác gốc ("Lưu nháp" chốt đúng bản đó
    // rồi mới lưu thực đơn đang soạn). Riêng nội dung phiên bản (một lệnh, server chốt thực đơn lúc lưu) vẫn chép lại sau mỗi lần sửa.
    const pending = this.draft()?.pin === true && this.mode() === 'version';
    const next = pending ? pinCopy(meals, this.original()) : null;
    if (next) this.original.set(next.original);
    this.edit((d) => {
      d.meals = next ? next.meals : meals;
    });
  }

  protected setSupplements(supplements: SupplementModel[]): void {
    this.edit((d) => {
      d.supplements = supplements;
    });
  }

  protected pinMenu(): void {
    const d = this.draft();
    if (!d) return;
    this.clearMessages();
    // BUG-02 @BR-f05b-thuc-don-chi-tieu-022: lệnh chốt gửi thực đơn lúc bấm Chốt → món chưa có lượng thì server từ chối mãi tới khi chốt lại
    if (hasBlankQuantity(d.meals)) {
      this.error.set(PIN_NEEDS_QUANTITY);
      return;
    }
    const { meals, original } = pinCopy(d.meals, this.original());
    this.original.set(original);
    this.pinnedMeals = meals;
    this.edit((x) => {
      x.meals = meals;
      x.pin = true;
    });
  }

  // NFR-f05b-thuc-don-chi-tieu-004: thay đổi ở tab Check-in và chỉ tiêu đi qua draft → dirty → guard/beforeunload hỏi
  protected setTargets(targets: TargetsModel): void {
    this.targetErrors.set({});
    this.edit((d) => {
      d.targets = targets;
    });
  }

  protected setCheckInMetrics(metrics: CheckInMetricCode[]): void {
    this.edit((d) => {
      d.checkInMetrics = metrics;
    });
  }

  // @BR-f05a-phase-buoi-tap-016 @BR-f05a-phase-buoi-tap-029
  protected async save(): Promise<void> {
    const d = this.draft();
    const p = this.phase();
    if (!d || !p || this.busy() || this.pendingDefaults() > 0) return;
    this.clearMessages();
    if (!this.checkDraft(d)) return;
    this.busy.set(true);
    try {
      const pinned = this.pinnedMeals;
      // phòng thủ: bản chốt còn món chưa có lượng → không gửi lệnh chốt chắc chắn bị từ chối, báo chốt lại
      if (d.pin && pinned && hasBlankQuantity(pinned)) {
        this.tab.set('dd');
        this.error.set(PIN_NEEDS_QUANTITY);
        return;
      }
      if (d.pin && pinned && JSON.stringify(pinned) !== JSON.stringify(d.meals)) {
        // BUG-02 @BR-f05b-thuc-don-chi-tieu-023: chốt đúng thực đơn lúc bấm Chốt, rồi lưu thực đơn đang soạn nối vào bản gốc vừa chốt
        const local = this.original();
        const saved = await firstValueFrom(this.plans.savePhase(p.id, toBody({ ...d, meals: pinned }, p.version, local)));
        const meals = relink(d.meals, local, saved.originalMenu);
        this.phase.set(saved);
        this.original.set(saved.originalMenu && { ...saved.originalMenu, meals: toMeals(saved.originalMenu.meals) });
        this.pinnedMeals = null;
        this.edit((x) => {
          x.meals = meals;
          x.pin = false;
        });
      }
      const cur = this.draft()!;
      this.apply(await firstValueFrom(this.plans.savePhase(p.id, toBody(cur, this.phase()!.version, this.original()))));
      this.savedAt.set(new Date());
    } catch (error) {
      this.report(error, 'Không lưu được. Vui lòng thử lại.');
    } finally {
      this.busy.set(false);
    }
  }

  // @ADR-f06b-phien-ban-giao-an-007 @BR-f06b-phien-ban-giao-an-001: soạn phiên bản từ bản đang áp dụng (nội dung đang hiện)
  protected startVersion(): void {
    const p = this.phase();
    if (!p || this.busy()) return;
    this.clearMessages();
    this.today.set(vietnamTodayIso());
    this.editing.set(null);
    this.effectiveDate.set(effectiveDateRange(this.today(), p.endDate).initial);
    this.reason.set('');
    this.versionStart.set({ effectiveDate: this.effectiveDate(), reason: '' });
    this.mode.set('version');
  }

  // @BR-f06b-phien-ban-giao-an-013: sửa bản chờ — nạp nội dung của chính bản chờ
  protected async editPending(): Promise<void> {
    const p = this.phase();
    const pending = p?.pendingVersion;
    if (!p || !pending || this.busy()) return;
    this.clearMessages();
    this.busy.set(true);
    try {
      const detail = await firstValueFrom(this.plans.getVersion(p.id, pending.id));
      this.loadDraft(detail.phase);
      this.today.set(vietnamTodayIso());
      this.editing.set(pending);
      this.effectiveDate.set(pending.effectiveDate);
      this.reason.set(pending.reason);
      this.versionStart.set({ effectiveDate: pending.effectiveDate, reason: pending.reason });
      this.mode.set('version');
    } catch (error) {
      this.report(error, 'Không tải được bản chờ. Vui lòng thử lại.');
    } finally {
      this.busy.set(false);
    }
  }

  // @BR-f06b-phien-ban-giao-an-014: huỷ bản chờ (hỏi trước)
  protected async cancelPending(): Promise<void> {
    const p = this.phase();
    const pending = p?.pendingVersion;
    if (!p || !pending || this.busy()) return;
    if (!window.confirm(`Huỷ Bản ${pending.number}? Phiên bản này sẽ không được áp dụng.`)) return;
    this.clearMessages();
    this.busy.set(true);
    try {
      this.apply(await firstValueFrom(this.plans.cancelVersion(p.id, pending.id, { version: p.version })));
      this.notice.set(`Đã huỷ Bản ${pending.number}.`);
    } catch (error) {
      this.report(error, 'Không huỷ được bản chờ. Vui lòng thử lại.');
    } finally {
      this.busy.set(false);
    }
  }

  // @ADR-f06b-phien-ban-giao-an-007: "Lưu phiên bản" — tạo mới hoặc sửa bản chờ; server kiểm mọi quy tắc (BR-001 … 013, 026), câu báo nguyên văn
  protected async saveVersion(): Promise<void> {
    const d = this.draft();
    const p = this.phase();
    if (!d || !p || this.busy() || this.pendingDefaults() > 0) return;
    this.clearMessages();
    if (!this.checkDraft(d)) return;
    // Final review F06b T6-1: ô ngày hiệu lực để trống → báo tiếng Việt ngay, không gửi '' (server sẽ trả lỗi bind tiếng Anh)
    if (!this.effectiveDate()) {
      this.error.set('Chọn ngày hiệu lực.');
      return;
    }
    // @BR-f06b-phien-ban-giao-an-006: server kiểm lại
    if (!this.reason().trim()) {
      this.error.set('Nhập lý do của phiên bản.');
      return;
    }
    const editing = this.editing();
    const body: PhaseVersionBody = {
      version: p.version, effectiveDate: this.effectiveDate(), reason: this.reason().trim(), content: toBody(d, p.version, this.original()),
    };
    this.busy.set(true);
    try {
      const saved = await firstValueFrom(editing ? this.plans.updateVersion(p.id, editing.id, body) : this.plans.createVersion(p.id, body));
      const today = this.today();
      this.apply(saved);
      const number = body.effectiveDate === today ? saved.currentVersion?.number : saved.pendingVersion?.number;
      if (number !== undefined) this.notice.set(versionSavedNotice(number, body.effectiveDate, today));
    } catch (error) {
      this.report(error, 'Không lưu được phiên bản. Vui lòng thử lại.');
    } finally {
      this.busy.set(false);
    }
  }

  // "Huỷ" ở khung phiên bản: còn thay đổi thì hỏi cùng câu của unsavedChangesGuard, rồi về bản đang áp dụng
  protected cancelVersionMode(): void {
    if (this.unsaved() && !window.confirm(UNSAVED_CHANGES_PROMPT)) return;
    const p = this.phase();
    if (p) this.apply(p);
  }

  /** Kiểm trên web trước khi gửi — dùng chung Lưu nháp và Lưu phiên bản. */
  private checkDraft(d: DraftPhase): boolean {
    const blank = d.sessions.findIndex((s) => s.exercises.some((e) => !e.exerciseId));
    if (blank >= 0) {
      this.tab.set('lich');
      this.selected.set(blank);
      this.error.set(`Chọn bài tập cho mọi dòng của Buổi ${blank + 1} trước khi lưu.`);
      return false;
    }
    // @BR-f05b-thuc-don-chi-tieu-022: món vừa đổi mà chưa nhập lượng thì chưa lưu
    if (hasBlankQuantity(d.meals)) {
      this.tab.set('dd');
      this.error.set('Nhập lượng cho mọi món trong thực đơn trước khi lưu.');
      return false;
    }
    if (!this.targetsValid()) {
      this.tab.set('ci');
      this.error.set('Sửa chỉ tiêu chưa hợp lệ trước khi lưu.');
      return false;
    }
    this.targetErrors.set({});
    return true;
  }

  /** Lỗi server: 409 phase.version_conflict → câu xung đột + "Tải lại"; còn lại → câu báo (+ buổi vi phạm, + lỗi chỉ tiêu cạnh ô). */
  private report(error: unknown, fallback: string): void {
    if (problemCode(error) === 'phase.version_conflict') {
      this.conflict.set(problemTitle(error, VERSION_CONFLICT));
      return;
    }
    this.error.set(problemTitle(error, fallback));
    this.issues.set(problemIssues(error)); // @BR-f06a-phat-hanh-vong-doi-031
    // @BR-f05b-thuc-don-chi-tieu-036 … 042: lỗi target.* đặt cạnh ô theo extensions.field (ASP.NET làm phẳng ra cấp gốc)
    const field = error instanceof HttpErrorResponse ? error.error?.field : undefined;
    if (problemCode(error)?.startsWith('target.') && typeof field === 'string') {
      this.targetErrors.set({ [field as TargetsField]: problemTitle(error, '') });
      this.tab.set('ci');
    }
  }

  private clearMessages(): void {
    this.error.set(null);
    this.conflict.set(null);
    this.issues.set([]);
    this.notice.set(null);
  }

  // @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-013: thu hồi phase Đã lên lịch về Nháp (hỏi trước), áp bản server trả
  protected async unschedule(): Promise<void> {
    const p = this.phase();
    if (!p || p.status !== 'Scheduled' || this.busy() || this.dirty()) return;
    if (!window.confirm(`Thu hồi ${p.name} về nháp? Học viên sẽ không nhận phase này cho tới khi phát hành lại.`)) return;
    this.error.set(null);
    this.conflict.set(null);
    this.issues.set([]);
    this.busy.set(true);
    try {
      this.apply(await firstValueFrom(this.plans.unschedulePhase(p.id, { version: p.version })));
    } catch (error) {
      if (problemCode(error) === 'phase.version_conflict') this.conflict.set(problemTitle(error, VERSION_CONFLICT));
      else this.error.set(problemTitle(error, 'Không thu hồi được phase. Vui lòng thử lại.'));
    } finally {
      this.busy.set(false);
    }
  }

  private apply(p: PhaseDetail): void {
    this.phase.set(p);
    this.loadDraft(p);
    // @ADR-f06b-phien-ban-giao-an-007: mỗi lần nạp bản server → chế độ xem
    this.mode.set('view');
    this.editing.set(null);
    this.notice.set(null);
    this.conflict.set(null);
    this.error.set(null);
    this.issues.set([]);
    // Ô đọc lại từ DTO. targetsValid giữ theo targets-editor: ô chữ đang lỗi vẫn còn sau "Tải lại" (409) nên vẫn chặn lưu.
    this.targetErrors.set({});
  }

  /** Bản đang soạn + bản gốc từ một PhaseDetail (phase thật, hoặc nội dung bản chờ khi sửa phiên bản — phase() giữ nguyên). */
  private loadDraft(p: PhaseDetail): void {
    const d = toDraft(p);
    this.pinnedMeals = null;
    // Bản gốc của server, giờ ăn chuẩn hoá "HH:mm" như thực đơn đang soạn để so "giống hệt" (BR-027)
    this.original.set(p.originalMenu && { ...p.originalMenu, meals: toMeals(p.originalMenu.meals) });
    this.draft.set(d);
    this.baseline.set(serialize(d));
  }

  private edit(fn: (d: DraftPhase) => void): void {
    const d = JSON.parse(JSON.stringify(this.draft())) as DraftPhase;
    fn(d);
    this.draft.set(d);
  }

  private editSession(fn: (s: DraftSession) => void): void {
    const cur = this.current();
    if (!cur) return;
    this.edit((d) => fn(d.sessions[cur.index]));
  }

  private editRow(key: number, fn: (x: DraftExercise) => void): void {
    this.edit((d) => {
      for (const s of d.sessions) {
        const x = s.exercises.find((e) => e.key === key);
        if (x) fn(x);
      }
    });
  }

  private async loadStudent(): Promise<void> {
    try {
      this.student.set(await firstValueFrom(this.students.get(this.id())));
    } catch {
      // Không có tên vẫn soạn được.
    }
  }

  private async loadLibrary(): Promise<void> {
    try {
      const { items, categories } = await firstValueFrom(forkJoin({
        items: this.exercises.list(),
        categories: this.exercises.categories().pipe(catchError(() => of(null))),
      }));
      this.library.set(groupLibrary(items, categories));
    } catch {
      this.library.set([]);
    }
  }

  private async loadFoods(): Promise<void> {
    try {
      this.foods.set(await firstValueFrom(this.foodsApi.list()));
    } catch {
      this.foods.set([]); // thực đơn vẫn xem/sửa lượng được; không thêm/đổi món được
    }
  }
}
