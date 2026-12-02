import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Categories, ExerciseListItem } from '../exercises/exercise.models';
import { ExercisesApi, problemTitle } from '../exercises/exercises.api';
import { StudentDetail } from '../students/student.models';
import { StudentsApi } from '../students/students.api';
import { LibraryGroup, groupLibrary } from './exercise-options';
import { PhaseDetail, PhaseExerciseDefaults, SavePhaseBody, STUDENT_ENDED_NOTICE } from './plan.models';
import { PlansApi } from './plans.api';

/** Nhãn thứ của AdThemBuoi (nút + lịch tuần) — 0 = Thứ Hai … 6 = Chủ nhật (@ADR-f05a-phase-buoi-tap-002). */
const DAY_SHORT = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'] as const;
/** Thứ trong câu "Đã thêm buổi {tên} vào {thứ}." (prototype: "vào thứ Sáu"). */
const DAY_IN_SENTENCE = ['thứ Hai', 'thứ Ba', 'thứ Tư', 'thứ Năm', 'thứ Sáu', 'thứ Bảy', 'Chủ nhật'] as const;
/** Thứ tự option của prototype: "Khoảng 60 phút / 45 / 75". */
const DURATIONS = [60, 45, 75] as const;

/** "3 × 8–10" — mã liều dùng gạch nối, hiển thị gạch ngang (en dash). */
export function doseLine(sets: number, reps: string): string {
  return `${sets} × ${reps.replace('-', '–')}`;
}

interface DayCell { k: number; dow: string; now: string; sel: boolean; free: boolean; }
interface WeekRow { k: number; dow: string; n: string; tag: string; isNew: boolean; }
type SaveSession = SavePhaseBody['sessions'][number];

/**
 * Thêm buổi (/hoc-vien/:id/giao-an/:phaseId/them-buoi) — prototype AdThemBuoi.
 * Thêm = GET phase mới nhất + buổi mới cuối danh sách + PUT trọn phase (@ADR-f05a-phase-buoi-tap-003).
 */
@Component({
  selector: 'app-session-add',
  imports: [RouterLink],
  templateUrl: './session-add.component.html',
  styleUrl: './session-add.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'onBeforeUnload($event)' },
})
export class SessionAddComponent implements OnInit {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();
  /** Route param `:phaseId`. */
  readonly phaseId = input.required<string>();

  private readonly plans = inject(PlansApi);
  private readonly students = inject(StudentsApi);
  private readonly exercises = inject(ExercisesApi);

  protected readonly student = signal<StudentDetail | null>(null);
  protected readonly phase = signal<PhaseDetail | null>(null);
  protected readonly library = signal<ExerciseListItem[]>([]);
  protected readonly categories = signal<Categories | null>(null);
  protected readonly muscleChoices = computed(() => this.categories()?.muscleGroups.map((m) => m.name) ?? []);
  protected readonly loadFailed = signal(false);
  protected readonly name = signal('');
  protected readonly duration = signal<number>(DURATIONS[0]);
  protected readonly day = signal<number | null>(null);
  protected readonly groups = signal<string[]>([]);
  protected readonly items = signal<PhaseExerciseDefaults[]>([]);
  protected readonly note = signal('');
  protected readonly picking = signal(false);
  protected readonly pick = signal('');
  protected readonly touched = signal(false);
  protected readonly saving = signal(false);
  protected readonly done = signal<string | null>(null);
  protected readonly nameError = signal<string | null>(null);
  protected readonly message = signal<string | null>(null);

  protected readonly readOnly = computed(() => this.student()?.coachingStatus === 'Ended');
  protected readonly endedNotice = STUDENT_ENDED_NOTICE;
  protected readonly durations = DURATIONS;
  protected readonly doseLine = doseLine;
  protected readonly editorLink = computed(() => ['/hoc-vien', this.id(), 'giao-an', this.phaseId()]);

  /** Bài không ẩn, nhóm theo thứ tự danh mục nhóm cơ (groupLibrary của Soạn phase). */
  protected readonly libraryGroups = computed<LibraryGroup[]>(() =>
    groupLibrary(this.library().filter((e) => !e.isHidden), this.categories()));

  protected readonly days = computed<DayCell[]>(() => DAY_SHORT.map((dow, k) => {
    const o = this.occupant(k);
    return { k, dow, now: o?.name ?? 'Nghỉ', sel: this.day() === k, free: !o };
  }));

  protected readonly dayNote = computed<{ text: string; tone: 'ok' | 'warn' | 'muted' } | null>(() => {
    if (this.done()) return null;
    const k = this.day();
    if (k === null) return { text: 'Chưa chọn ngày. Buổi mới sẽ nằm ở mục chưa xếp ngày.', tone: 'muted' };
    const o = this.occupant(k);
    return o
      ? { text: `Ngày này đã có ${o.name}. Thêm buổi sẽ đưa ${o.name} về mục chưa xếp ngày.`, tone: 'warn' }
      : { text: 'Ngày đang nghỉ, có thể thêm buổi.', tone: 'ok' };
  });

  protected readonly week = computed<WeekRow[]>(() => {
    const pending = !this.done();
    return DAY_SHORT.map((dow, k) => {
      const o = this.occupant(k);
      const isNew = pending && this.day() === k;
      return {
        k, dow, isNew,
        n: isNew ? this.name().trim() || 'Buổi mới' : o?.name ?? 'Nghỉ',
        tag: isNew ? (o ? `Thay ${o.name}` : 'Buổi mới') : '',
      };
    });
  });

  protected readonly impact = computed(() => {
    const p = this.phase();
    if (!p) return '';
    const placed = p.sessions.filter((s) => s.weekday !== null).length;
    const k = this.day();
    const after = !this.done() && k !== null && !this.occupant(k) ? placed + 1 : placed;
    return `${p.name} sẽ có ${after} buổi đã xếp ngày mỗi tuần (số buổi mỗi tuần đang đặt: ${p.sessionsPerWeek}). `
      + 'Học viên chỉ thấy thay đổi sau khi phát hành.';
  });

  async ngOnInit(): Promise<void> {
    try {
      const [phase, student, library, categories] = await Promise.all([
        firstValueFrom(this.plans.getPhase(this.phaseId())),
        firstValueFrom(this.students.get(this.id())),
        firstValueFrom(this.exercises.list()).catch(() => [] as ExerciseListItem[]),
        firstValueFrom(this.exercises.categories()).catch(() => null),
      ]);
      this.phase.set(phase);
      this.student.set(student);
      this.library.set(library);
      this.categories.set(categories);
      this.day.set(this.firstFreeDay(phase));
    } catch {
      this.loadFailed.set(true);
    }
  }

  /** NFR-f05a-phase-buoi-tap-003: đã nhập mà chưa thêm. */
  hasUnsavedChanges(): boolean {
    return this.touched() && !this.done();
  }

  protected onBeforeUnload(event: BeforeUnloadEvent): void {
    if (!this.hasUnsavedChanges()) return;
    event.preventDefault();
    event.returnValue = '';
  }

  protected setName(value: string): void {
    this.name.set(value);
    this.nameError.set(null);
    this.touch();
  }

  protected setDuration(value: string): void {
    this.duration.set(Number(value));
    this.touch();
  }

  /** Bấm lại thứ đang chọn → bỏ chọn (@BR-f05a-phase-buoi-tap-016). */
  protected pickDay(k: number): void {
    this.day.set(this.day() === k ? null : k);
    this.touch();
  }

  protected toggleGroup(g: string): void {
    const cur = this.groups();
    this.groups.set(cur.includes(g) ? cur.filter((x) => x !== g) : [...cur, g]);
    this.touch();
  }

  protected setNote(value: string): void {
    this.note.set(value);
    this.touch();
  }

  // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-034: liều mặc định do server tính từ thư viện
  protected async addPicked(): Promise<void> {
    const exerciseId = this.pick();
    if (!exerciseId) return;
    try {
      const d = await firstValueFrom(this.plans.exerciseDefaults(exerciseId));
      this.items.set([...this.items(), d]);
      this.pick.set('');
      this.touch();
    } catch (error) {
      this.message.set(problemTitle(error, 'Không lấy được bài tập. Vui lòng thử lại.'));
    }
  }

  protected removeItem(i: number): void {
    this.items.set(this.items().filter((_, x) => x !== i));
    this.touch();
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving() || this.done()) return;
    const name = this.name().trim();
    // @BR-f05a-phase-buoi-tap-017: tên buổi bắt buộc (server kiểm lại)
    if (!name) {
      this.nameError.set('Nhập tên buổi.');
      return;
    }
    this.saving.set(true);
    this.message.set(null);
    try {
      const fresh = await firstValueFrom(this.plans.getPhase(this.phaseId()));
      const weekday = this.day();
      const saved = await firstValueFrom(this.plans.savePhase(fresh.id, this.bodyWithNewSession(fresh, name, weekday)));
      this.phase.set(saved);
      this.resetForm(saved);
      this.done.set(weekday !== null ? `Đã thêm buổi ${name} vào ${DAY_IN_SENTENCE[weekday]}.` : `Đã thêm buổi ${name}, chưa xếp ngày.`);
    } catch (error) {
      this.message.set(problemTitle(error, 'Không thêm được buổi. Vui lòng thử lại.'));
    } finally {
      this.saving.set(false);
    }
  }

  /**
   * Trọn phase mới nhất + buổi mới cuối danh sách (@ADR-f05a-phase-buoi-tap-003).
   * Thứ đã có buổi khác → buổi đó thành chưa xếp ngày (@BR-f05a-phase-buoi-tap-014, @BR-f05a-phase-buoi-tap-015).
   * Chỉ gửi RIR, không gửi RPE (@BR-f05a-phase-buoi-tap-026: server tính RPE = 10 − RIR).
   */
  private bodyWithNewSession(fresh: PhaseDetail, name: string, weekday: number | null): SavePhaseBody {
    const kept: SaveSession[] = fresh.sessions.map((s) => ({
      id: s.id, name: s.name, type: s.type, muscleGroups: s.muscleGroups, durationMinutes: s.durationMinutes, note: s.note,
      weekday: weekday !== null && s.weekday === weekday ? null : s.weekday,
      exercises: s.exercises.map((e) => ({
        id: e.id, exerciseId: e.exerciseId, sets: e.sets, reps: e.reps, rir: e.rir, restSeconds: e.restSeconds, note: e.note,
      })),
    }));
    const chosen = this.muscleChoices().filter((m) => this.groups().includes(m));
    const added: SaveSession = {
      id: null, name, type: null,
      muscleGroups: chosen.length ? chosen.join(' + ') : null,
      durationMinutes: this.duration(),
      note: this.note().trim() || null,
      weekday,
      exercises: this.items().map((e) => ({
        id: null, exerciseId: e.exerciseId, sets: e.sets, reps: e.reps, rir: e.rir, restSeconds: e.restSeconds, note: null,
      })),
    };
    return {
      name: fresh.name, startDate: fresh.startDate, weeks: fresh.weeks, sessionsPerWeek: fresh.sessionsPerWeek,
      goal: fresh.goal, scheduleNote: fresh.scheduleNote, sessions: [...kept, added], version: fresh.version,
    };
  }

  private firstFreeDay(p: PhaseDetail): number | null {
    return [0, 1, 2, 3, 4, 5, 6].find((k) => !p.sessions.some((s) => s.weekday === k)) ?? null;
  }

  /** Sau khi thêm: xoá form để bấm lần nữa không thêm trùng buổi. */
  private resetForm(saved: PhaseDetail): void {
    this.name.set('');
    this.duration.set(DURATIONS[0]);
    this.day.set(this.firstFreeDay(saved));
    this.groups.set([]);
    this.items.set([]);
    this.note.set('');
    this.picking.set(false);
    this.pick.set('');
    this.nameError.set(null);
    this.touched.set(false);
  }

  private occupant(k: number) {
    return this.phase()?.sessions.find((s) => s.weekday === k) ?? null;
  }

  private touch(): void {
    this.touched.set(true);
    this.done.set(null);
    this.message.set(null);
  }
}
