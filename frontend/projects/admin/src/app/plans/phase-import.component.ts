import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ExerciseListItem } from '../exercises/exercise.models';
import { ExercisesApi } from '../exercises/exercises.api';
import { FoodListItem, unitLabel } from '../foods/food.models';
import { FoodsApi } from '../foods/foods.api';
import { StudentDetail } from '../students/student.models';
import { StudentsApi } from '../students/students.api';
import {
  IMPORT_ISSUE_LABEL, IMPORT_REASON_LABEL, ImportIssue, ImportPhase, ImportUnmatched, PlanImportDecisions, PlanImportPreview, SUPPLEMENT_GROUPS,
  formatDateRange,
} from './plan.models';
import { PlansApi } from './plans.api';

export const PLAN_IMPORT_HINT =
  'Chọn trang HTML giáo án do Claude tạo (tối đa 5 MB). Mỗi phase được chọn thành một phase nháp; bài tập và thực phẩm lấy từ thư viện của bạn.';
/** 413 của Kestrel/nginx không có ProblemDetails → cùng câu với `planimport.file_too_large` (@BR-f15-import-giao-an-claude-002). */
export const PLAN_IMPORT_TOO_LARGE = 'File vượt giới hạn 5 MB.';
export const PLAN_IMPORT_FAILED = 'Không đọc được file. Vui lòng thử lại.';
export const PLAN_IMPORT_CREATE_FAILED = 'Không tạo được phase. Vui lòng thử lại.';
/** 409 phase.student_ended (xem trước hoặc tạo). */
export const PLAN_IMPORT_STUDENT_ENDED = 'Học viên đã kết thúc coaching, không import được.';
export const PLAN_IMPORT_PICK_PHASE = 'Chọn ít nhất một phase.';
/** Coach đã tích "Đã xác nhận" nhưng server không nhận giá trị (vd. lượng "0", giờ "sáng") — @BR-f15-import-giao-an-claude-029. */
export const PLAN_IMPORT_INVALID_VALUE = 'Giá trị không hợp lệ';
/** Trễ trước khi hỏi lại server sau khi sửa giá trị đã xác nhận (gõ liên tục chỉ gửi một lần). */
export const PLAN_IMPORT_VALUE_DELAY_MS = 300;
export const PLAN_IMPORT_SEARCH_PLACEHOLDER = 'Tìm trong thư viện';
export const PLAN_IMPORT_SEARCH_EMPTY = 'Không có mục khớp';

/** Khoá tìm: bỏ dấu, đ → d, chữ thường, gộp khoảng trắng — gõ "leg ext" hay "đùi" đều tìm được. */
export function librarySearchKey(text: string): string {
  return text.replace(/đ/g, 'd').replace(/Đ/g, 'D').normalize('NFD').replace(/[̀-ͯ]/g, '')
    .toLowerCase().replace(/\s+/g, ' ').trim();
}

/** Mục khớp mọi từ đã gõ (theo thứ tự bất kỳ); mục đang chọn luôn giữ trong danh sách để ô chọn không mất giá trị. */
export function filterLibrary<T extends { id: string }>(items: readonly T[], query: string, text: (item: T) => string, keep: string): T[] {
  const words = librarySearchKey(query).split(' ').filter((w) => w.length > 0);
  if (words.length === 0) return [...items];
  return items.filter((item) => item.id === keep || words.every((w) => librarySearchKey(text(item)).includes(w)));
}

/** Giá trị "Bỏ" của ô chọn mục thư viện (@BR-f15-import-giao-an-claude-014). */
const DROP = 'drop';

interface IssueGroup {
  phase: number;
  name: string;
  issues: ImportIssue[];
}

interface CreateError {
  title: string;
  lines: string[];
}

/**
 * @ADR-f15-import-giao-an-claude-009: màn "Import giáo án Claude" (`/hoc-vien/:id/giao-an/import`, *suy ra* — prototype không có màn import).
 * File giữ trong bộ nhớ trình duyệt; mỗi lần đổi phase / ngày / ánh xạ thì gửi lại file + quyết định để server tính lại
 * (@ADR-f15-import-giao-an-claude-001). NFR-f15-import-giao-an-claude-001: mọi chữ lấy từ file hiển thị qua binding Angular, không innerHTML.
 */
@Component({
  selector: 'app-phase-import',
  imports: [RouterLink],
  templateUrl: './phase-import.component.html',
  styleUrl: './phase-import.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseImportComponent implements OnInit {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();

  private readonly api = inject(PlansApi);
  private readonly studentsApi = inject(StudentsApi);
  private readonly exercisesApi = inject(ExercisesApi);
  private readonly foodsApi = inject(FoodsApi);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  /** Hẹn hỏi lại server sau khi sửa giá trị đã xác nhận. */
  private valueTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly hint = PLAN_IMPORT_HINT;
  protected readonly invalidValue = PLAN_IMPORT_INVALID_VALUE;
  protected readonly reasonLabel = IMPORT_REASON_LABEL;
  protected readonly issueLabel = IMPORT_ISSUE_LABEL;
  protected readonly student = signal<StudentDetail | null>(null);
  protected readonly exerciseOptions = signal<ExerciseListItem[]>([]);
  protected readonly foodOptions = signal<FoodListItem[]>([]);
  protected readonly file = signal<File | null>(null);
  protected readonly preview = signal<PlanImportPreview | null>(null);
  protected readonly busy = signal(false);
  /** Lần xem trước mới nhất lỗi → bản xem trước đang hiện đã cũ, không cho tạo cho tới khi xem trước thành công. */
  protected readonly stale = signal(false);
  /** Số thứ tự yêu cầu xem trước; kết quả của yêu cầu không phải mới nhất bị bỏ (đổi file cũng làm mất hiệu lực). */
  private seq = 0;
  protected readonly fileError = signal<string | null>(null);
  protected readonly createError = signal<CreateError | null>(null);
  protected readonly selected = signal<number[]>([]);
  protected readonly startDate = signal('');
  /** Tên chưa khớp đã gặp ở các lần xem trước — tên đã chọn mục / bỏ không còn trong bản xem trước mới nhưng vẫn hiện để đổi. */
  protected readonly names = signal<ImportUnmatched[]>([]);
  /** khoá tên → id mục thư viện; null = bỏ; vắng = chưa xử lý. */
  protected readonly choices = signal<Record<string, string | null>>({});
  /** id vấn đề → giá trị coach sửa (vắng = dùng gợi ý). */
  protected readonly values = signal<Record<string, string | null>>({});
  protected readonly confirmed = signal<ReadonlySet<string>>(new Set<string>());
  /** Đã sửa giá trị đã xác nhận mà server chưa kiểm lại → chưa cho tạo. */
  protected readonly valueDirty = signal(false);

  protected readonly unmatchedLeft = computed(() => (this.preview()?.unmatched ?? []).filter((u) => !(u.key in this.choices())).length);
  // @BR-f15-import-giao-an-claude-029: chỉ tính là đã xác nhận khi coach tích VÀ server nhận giá trị (issue.confirmed của bản xem trước mới nhất)
  protected readonly issuesLeft = computed(() => (this.preview()?.issues ?? []).filter((i) => !this.isAccepted(i)).length);
  protected readonly violationCount = computed(() => this.preview()?.violations.length ?? 0);
  // @BR-f15-import-giao-an-claude-029: chỉ tạo được khi không còn tên chưa khớp, giá trị chưa xác nhận, vi phạm
  protected readonly canCreate = computed(() => !this.busy() && !!this.preview() && !this.stale() && !this.valueDirty() && this.selected().length > 0
    && !!this.startDate()
    && this.unmatchedLeft() === 0 && this.issuesLeft() === 0 && this.violationCount() === 0);
  protected readonly remainingText = computed(() => {
    if (this.preview() && this.selected().length === 0) return PLAN_IMPORT_PICK_PHASE;
    const parts = [
      this.unmatchedLeft() ? `${this.unmatchedLeft()} tên chưa khớp` : '',
      this.issuesLeft() ? `${this.issuesLeft()} giá trị chưa xác nhận` : '',
      this.violationCount() ? `${this.violationCount()} vi phạm` : '',
    ].filter((part) => part !== '');
    return parts.length ? `Còn ${parts.join(', ')}.` : null;
  });
  protected readonly issueGroups = computed<IssueGroup[]>(() => {
    const pv = this.preview();
    if (!pv) return [];
    return pv.phases
      .filter((p) => this.selected().includes(p.index))
      .map((p) => ({ phase: p.index, name: p.name ?? `Phase ${p.index + 1}`, issues: pv.issues.filter((i) => i.phase === p.index) }))
      .filter((g) => g.issues.length > 0);
  });

  ngOnInit(): void {
    this.destroyRef.onDestroy(() => this.clearValueTimer());
    void this.loadStudent();
    void this.loadLibrary();
  }

  protected async pick(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    input.value = ''; // chọn lại đúng file đó vẫn bắn change
    this.seq++; // xem trước đang bay của file cũ mất hiệu lực
    this.clearValueTimer();
    this.valueDirty.set(false);
    this.busy.set(false);
    this.stale.set(false);
    this.file.set(file);
    this.preview.set(null);
    this.fileError.set(null);
    this.createError.set(null);
    this.names.set([]);
    this.choices.set({});
    this.values.set({});
    this.confirmed.set(new Set<string>());
    this.selected.set([]);
    this.startDate.set('');
    if (file) await this.refresh(true);
  }

  // @BR-f15-import-giao-an-claude-006
  protected togglePhase(index: number, checked: boolean): void {
    const rest = this.selected().filter((i) => i !== index);
    this.selected.set(checked ? [...rest, index].sort((a, b) => a - b) : rest);
    void this.refresh(false);
  }

  // @BR-f15-import-giao-an-claude-008 @BR-f15-import-giao-an-claude-009: ngày các phase sau do server tính lại
  protected changeStart(value: string): void {
    this.startDate.set(value);
    void this.refresh(false);
  }

  // @BR-f15-import-giao-an-claude-014: mục chọn áp cho mọi chỗ dùng tên đó; "Bỏ" = bỏ mọi dòng tên đó
  protected choose(name: ImportUnmatched, value: string): void {
    const next = { ...this.choices() };
    if (value === '') delete next[name.key];
    else next[name.key] = value === DROP ? null : value;
    this.choices.set(next);
    void this.refresh(false);
  }

  protected readonly searchPlaceholder = PLAN_IMPORT_SEARCH_PLACEHOLDER;
  protected readonly searchEmpty = PLAN_IMPORT_SEARCH_EMPTY;
  /** Chữ đang gõ trong ô tìm của từng tên chưa khớp (theo key). */
  protected readonly searches = signal<Record<string, string>>({});

  protected setSearch(name: ImportUnmatched, value: string): void {
    this.searches.set({ ...this.searches(), [name.key]: value });
  }

  protected searchOf(name: ImportUnmatched): string {
    return this.searches()[name.key] ?? '';
  }

  protected exerciseChoices(name: ImportUnmatched): ExerciseListItem[] {
    return filterLibrary(this.exerciseOptions(), this.searchOf(name), (e) => `${e.name} ${e.equipment} ${e.muscleGroup}`, this.choiceValue(name));
  }

  protected foodChoices(name: ImportUnmatched): FoodListItem[] {
    return filterLibrary(this.foodOptions(), this.searchOf(name), (f) => f.name, this.choiceValue(name));
  }

  protected choiceValue(name: ImportUnmatched): string {
    const current = this.choices();
    if (!(name.key in current)) return '';
    return current[name.key] ?? DROP;
  }

  protected valueOf(issue: ImportIssue): string | null {
    const current = this.values();
    return issue.id in current ? current[issue.id] : issue.suggestion;
  }

  /** Sửa giá trị đã xác nhận → server kiểm lại (trễ PLAN_IMPORT_VALUE_DELAY_MS, gõ liên tục chỉ gửi một lần). */
  protected setValue(issue: ImportIssue, raw: string): void {
    const value = raw.trim();
    this.values.set({ ...this.values(), [issue.id]: value === '' ? null : value });
    if (!this.confirmed().has(issue.id)) return;
    this.valueDirty.set(true);
    this.clearValueTimer();
    this.valueTimer = setTimeout(() => {
      this.valueTimer = null;
      void this.refresh(false);
    }, PLAN_IMPORT_VALUE_DELAY_MS);
  }

  protected isConfirmed(issue: ImportIssue): boolean {
    return this.confirmed().has(issue.id);
  }

  /** Coach đã tích và server nhận giá trị. */
  protected isAccepted(issue: ImportIssue): boolean {
    return this.confirmed().has(issue.id) && issue.confirmed;
  }

  /** Đã tích nhưng server không nhận giá trị (đang chờ kiểm lại thì chưa báo). */
  protected isRejected(issue: ImportIssue): boolean {
    return this.confirmed().has(issue.id) && !issue.confirmed && !this.valueDirty() && !this.busy();
  }

  // @BR-f15-import-giao-an-claude-017 @BR-f15-import-giao-an-claude-019 @BR-f15-import-giao-an-claude-021: coach xác nhận từng giá trị; server
  // kiểm giá trị đã xác nhận (issue.confirmed) nên hỏi lại ngay
  protected confirm(issue: ImportIssue, checked: boolean): void {
    const next = new Set(this.confirmed());
    if (checked) next.add(issue.id);
    else next.delete(issue.id);
    this.confirmed.set(next);
    this.clearValueTimer();
    void this.refresh(false);
  }

  protected placeholderOf(issue: ImportIssue): string {
    return issue.kind === 'time' ? 'HH:mm' : 'Để trống';
  }

  protected controlOf(issue: ImportIssue): 'select' | 'number' | 'textarea' | 'text' {
    if (issue.kind === 'quantity') return 'number';
    if (issue.kind === 'note') return 'textarea';
    return issue.options ? 'select' : 'text';
  }

  protected optionLabel(issue: ImportIssue, option: string): string {
    if (issue.kind === 'group') return SUPPLEMENT_GROUPS.find((g) => g.code === option)?.label ?? option;
    if (issue.kind === 'rest') return `${option} giây`;
    return option.replace('-', '–');
  }

  protected emptyLabel(issue: ImportIssue): string {
    return issue.kind === 'type' ? 'Không có kiểu' : '— Chọn —';
  }

  protected unitText(issue: ImportIssue): string {
    return issue.unit ? unitLabel(issue.unit) : '';
  }

  protected phaseMeta(p: ImportPhase): string {
    const base = `${p.weeks ?? '—'} tuần · ${p.sessionsPerWeek ?? '—'} buổi/tuần`;
    return p.startDate && p.endDate ? `${base} · ${formatDateRange(p.startDate, p.endDate)}` : base;
  }

  protected phaseName(index: number): string {
    return this.preview()?.phases.find((p) => p.index === index)?.name ?? `Phase ${index + 1}`;
  }

  protected decisions(): PlanImportDecisions {
    const choices = this.choices();
    const decided = this.names().filter((n) => n.key in choices);
    return {
      phases: this.selected(),
      startDate: this.startDate() || null,
      exercises: decided.filter((n) => n.kind === 'exercise').map((n) => ({ key: n.key, exerciseId: choices[n.key] })),
      foods: decided.filter((n) => n.kind === 'food').map((n) => ({ key: n.key, foodId: choices[n.key] })),
      confirmations: (this.preview()?.issues ?? [])
        .filter((i) => this.confirmed().has(i.id))
        .map((i) => ({ id: i.id, value: this.valueOf(i) })),
    };
  }

  // @BR-f15-import-giao-an-claude-007: tạo xong về danh sách phase, câu báo "Đã tạo N phase nháp"
  protected async create(): Promise<void> {
    const file = this.file();
    if (!file || !this.canCreate()) return;
    const mine = this.seq;
    this.busy.set(true);
    this.createError.set(null);
    try {
      const created = await firstValueFrom(this.api.createImport(this.id(), file, this.decisions()));
      await this.router.navigate(['/hoc-vien', this.id(), 'giao-an'], { state: { notice: `Đã tạo ${created.phaseIds.length} phase nháp` } });
    } catch (error) {
      this.createError.set(this.createErrorOf(error));
    } finally {
      if (mine === this.seq) this.busy.set(false);
    }
  }

  private async refresh(first: boolean): Promise<void> {
    const file = this.file();
    if (!file) return;
    if (!first && this.selected().length === 0) {
      // không gửi xem trước với phases: []; xem trước đang bay (của lựa chọn cũ) mất hiệu lực
      this.seq++;
      this.busy.set(false);
      return;
    }
    const mine = ++this.seq;
    this.clearValueTimer();
    this.busy.set(true);
    this.createError.set(null);
    try {
      const preview = await firstValueFrom(this.api.previewImport(this.id(), file, first ? null : this.decisions()));
      if (mine !== this.seq) return;
      this.stale.set(false);
      this.valueDirty.set(false);
      this.preview.set(preview);
      this.selected.set(preview.phases.filter((p) => p.selected).map((p) => p.index));
      if (first) this.startDate.set(preview.suggestedStartDate ?? '');
      const known = new Map(this.names().map((n) => [n.key, n] as const));
      for (const name of preview.unmatched) known.set(name.key, name);
      this.names.set([...known.values()]);
      this.fileError.set(null);
    } catch (error) {
      if (mine !== this.seq) return;
      if (first) this.preview.set(null);
      else this.stale.set(true);
      this.fileError.set(fileErrorOf(error));
    } finally {
      if (mine === this.seq) this.busy.set(false);
    }
  }

  /** Lỗi lúc tạo — liệt kê đủ (@BR-f15-import-giao-an-claude-029/030/031). */
  private createErrorOf(error: unknown): CreateError {
    if (!(error instanceof HttpErrorResponse)) return { title: PLAN_IMPORT_CREATE_FAILED, lines: [] };
    const body = error.error ?? {};
    if (error.status === 409 && body.code === 'phase.student_ended') return { title: PLAN_IMPORT_STUDENT_ENDED, lines: [] };
    const title = typeof body.title === 'string' ? body.title : PLAN_IMPORT_CREATE_FAILED;
    switch (body.code) {
      case 'planimport.library_changed':
        return {
          title,
          lines: (body.items ?? []).map((item: { kind: string; name: string }) =>
            `${item.kind === 'food' ? 'Thực phẩm' : 'Bài tập'} "${item.name}" không còn trong thư viện.`),
        };
      case 'planimport.invalid_content':
        return {
          title,
          lines: (body.violations ?? []).map((v: { phase: number; message: string }) => `${this.phaseName(v.phase)}: ${v.message}`),
        };
      case 'planimport.unresolved': {
        const names = this.names();
        const issues = this.preview()?.issues ?? [];
        return {
          title,
          lines: [
            ...(body.unmatched ?? []).map((key: string) => `Chưa khớp thư viện: ${names.find((n) => n.key === key)?.fileName ?? key}`),
            ...(body.pending ?? []).map((id: string) => {
              const issue = issues.find((i) => i.id === id);
              return `Chưa xác nhận: ${issue ? `${issue.where} — ${this.issueLabel[issue.kind]}` : id}`;
            }),
          ],
        };
      }
      default:
        return { title, lines: [] };
    }
  }

  private clearValueTimer(): void {
    if (this.valueTimer !== null) clearTimeout(this.valueTimer);
    this.valueTimer = null;
  }

  private async loadStudent(): Promise<void> {
    try {
      this.student.set(await firstValueFrom(this.studentsApi.get(this.id())));
    } catch {
      // Không có tên vẫn dùng được màn; server vẫn chặn học viên Đã kết thúc (409 phase.student_ended).
    }
  }

  /** Mục đang hiện của thư viện (@BR-f15-import-giao-an-claude-014: chỉ chọn được mục đang hiện). */
  private async loadLibrary(): Promise<void> {
    try {
      const [exercises, foods] = await Promise.all([firstValueFrom(this.exercisesApi.list()), firstValueFrom(this.foodsApi.list())]);
      this.exerciseOptions.set(exercises);
      this.foodOptions.set(foods);
    } catch {
      // Thiếu danh sách thì chỉ chọn được "Bỏ"; tải lại trang để thử lại.
    }
  }
}

/** Lỗi đọc file (@BR-f15-import-giao-an-claude-001/002/003): `title` của ProblemDetails; 413 không có body JSON. */
function fileErrorOf(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 413) return PLAN_IMPORT_TOO_LARGE;
    if (error.status === 409 && error.error?.code === 'phase.student_ended') return PLAN_IMPORT_STUDENT_ENDED;
    if (typeof error.error?.title === 'string') return error.error.title;
  }
  return PLAN_IMPORT_FAILED;
}
