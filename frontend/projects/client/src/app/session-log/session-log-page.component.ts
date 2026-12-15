import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { ddMM, formatNumber, weekdayLong } from '../plan/plan-format';
import { MyTrackingApi } from '../tracking/my-tracking.api';
import { parseNumber, problemText } from '../tracking/number-input';
import { MyLogExercise, MySessionLog, MySessionLogSummary } from '../tracking/my-tracking.models';

// *(suy ra)* câu theo mã lỗi khi nhật ký chỉ xem — tech-design §3 UI
const BLOCKED: Record<string, string> = {
  'training_log.phase_not_running': 'Phase đang tạm dừng, không ghi được buổi mới.',
  'training_log.phase_ended': 'Phase đã kết thúc, không ghi được buổi mới.', // @BR-f14-chinh-hanh-vi-nho-002
  'training_log.coaching_ended': 'Bạn đã kết thúc coaching.',
  'training_log.future_day': 'Chưa tới ngày này.',
  'training_log.not_editable': 'Nhật ký này không sửa được.',
};
const NUMBER_INVALID = 'Số không hợp lệ.'; // *(suy ra)*
const REPS_REQUIRED = 'Nhập số reps của set.'; // cùng câu với lỗi set_log.reps_required của API
const RELOAD_FAILED = 'Đã lưu, nhưng chưa tải lại được nhật ký. Tải lại trang để xem số liệu mới.'; // *(suy ra)*
const LOAD_FAILED = 'Không tải được nhật ký. Thử lại sau.'; // *(suy ra)*

type SetField = 'kg' | 'reps';
/** Ô bị đánh dấu theo mã lỗi lưu set của API (SessionLog.RecordSet). */
const SET_FIELD: Record<string, SetField> = {
  'set_log.kg_invalid': 'kg',
  'set_log.reps_invalid': 'reps',
  'set_log.reps_required': 'reps',
};

const dash = (code: string) => code.replace('-', '–');
const kgText = (kg: number) => formatNumber(kg, 2);
const setText = (kg: number | null, reps: number | null) => `${kg != null ? `${kgText(kg)} kg × ` : ''}${reps ?? ''}`;

/**
 * HV03 "Nhật ký buổi tập" (prototype HvNhatKy) — /nhat-ky/:ngay.
 * @ADR-f12-nhat-ky-checkin-009: lưu một set khi "Xong" hoặc rời ô reps có giá trị; bỏ "Xong" của set đã lưu = xoá set ("Xong" = set đã lưu,
 * không có cờ riêng). Quyền ghi do server quyết (`canEdit`/`blockedCode`) — web chỉ khoá ô và hiện lý do.
 */
@Component({
  selector: 'app-session-log-page',
  imports: [RouterLink],
  templateUrl: './session-log-page.component.html',
  styleUrl: './session-log-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SessionLogPageComponent {
  private readonly api = inject(MyTrackingApi);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  readonly date = inject(ActivatedRoute).snapshot.paramMap.get('ngay') ?? '';
  readonly log = signal<MySessionLog | null>(null);
  readonly notFound = signal(false);
  readonly current = signal(1);
  readonly savedAt = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  /** Lỗi lưu/xoá một set: hiện ngay dưới bảng set của bài (không ở cuối trang), đánh dấu ô sai nếu biết ô nào. */
  readonly setError = signal<{ slot: number; n: number; field: SetField | null; message: string } | null>(null);
  readonly confirmSkip = signal(false);
  readonly extraRows = signal<Record<number, number>>({});
  readonly wide = signal(typeof window !== 'undefined' && window.innerWidth >= 880);
  /** Ô đang gõ chưa lưu: key `${slot}-${n}`. */
  readonly drafts = signal<Record<string, { kg: string; reps: string }>>({});
  /** RIR/ghi chú mới nhất theo bài (API ghi đè cả hai cùng lúc nên luôn gửi giá trị hiện tại, không lấy từ nhật ký đã tải). */
  private readonly pendingRir = signal<Record<number, string>>({});
  private readonly pendingNote = signal<Record<number, string | null>>({});
  /** Lần tải lại mới nhất; phản hồi của lần tải cũ hơn bị bỏ (tránh ghi đè set vừa lưu sau). */
  private loadSeq = 0;
  /** Số lệnh ghi đang chờ máy chủ trả lời. */
  private inflight = 0;
  /** Việc chờ lần tải lại mới nhất về (bỏ ô nháp của set đã lưu/xoá) — chạy khi dữ liệu mới đã có để không nháy giá trị cũ. */
  private afterReload: (() => void)[] = [];
  /** Bài có ghi chú lưu hỏng: giữ chữ đang gõ; lần ghi thành công kế tiếp (bất kỳ) hoặc lần rời ô sau gửi lại. */
  private readonly unsavedNote = new Set<number>();

  readonly exercise = computed(() => this.log()?.exercises.find((e) => e.slot === this.current()) ?? null);
  /** Khối bài đang ghi dựng lại theo bài (track slot) để ô nhập/ghi chú không mang chữ của bài trước sang. */
  readonly currentBlock = computed(() => {
    const e = this.exercise();
    return e ? [e] : [];
  });
  readonly index = computed(() => (this.log()?.exercises.findIndex((e) => e.slot === this.current()) ?? -1) + 1);
  /** Prototype: hẹp chỉ liệt kê bài đã có set. */
  readonly listed = computed(() => {
    const all = this.log()?.exercises ?? [];
    return this.wide() ? all : all.filter((e) => e.sets.length > 0);
  });
  readonly blockedText = computed(() => {
    const code = this.log()?.blockedCode;
    return code ? (BLOCKED[code] ?? null) : null;
  });
  readonly badge = computed(() => {
    const log = this.log();
    if (!log) return null;
    const p = `${log.progress.logged}/${log.progress.total} bài`;
    switch (log.status) {
      case 'Draft': return { text: `Lưu dở, ${p}`, cls: 'badge--draft' };
      case 'Completed': return { text: `Hoàn thành, ${p}`, cls: 'badge--done' }; // *(suy ra)*
      case 'Skipped': return { text: 'Bỏ buổi', cls: 'badge--skipped' }; // *(suy ra)*
      default: return { text: `Chưa ghi, ${p}`, cls: 'badge--new' }; // *(suy ra)*
    }
  });
  readonly subtitle = computed(() => {
    const log = this.log();
    return log ? `${weekdayLong(log.date)} ${ddMM(log.date)}${log.weekNumber ? `, tuần ${log.weekNumber}` : ''}` : '';
  });
  readonly savedText = computed(() => {
    const at = this.savedAt();
    if (!at) return null;
    const time = new Intl.DateTimeFormat('vi-VN', { hour: '2-digit', minute: '2-digit', hour12: false, timeZone: 'Asia/Ho_Chi_Minh' })
      .format(new Date(at));
    return `Đã lưu lên máy chủ lúc ${time}. Mở máy khác vẫn thấy dữ liệu này.`;
  });

  protected readonly dash = dash;
  protected readonly rirs = ['0', '1', '2', '3', '4+'];

  constructor() {
    if (typeof window !== 'undefined') {
      const onResize = () => this.wide.set(window.innerWidth >= 880);
      window.addEventListener('resize', onResize);
      inject(DestroyRef).onDestroy(() => window.removeEventListener('resize', onResize));
    }
    this.load(true);
  }

  load(initial = false): void {
    const seq = ++this.loadSeq;
    this.api.sessionLog(this.date).subscribe({
      next: (log) => {
        if (seq !== this.loadSeq) return; // đã có lần tải mới hơn (sau một lệnh ghi khác)
        this.log.set(log);
        if (initial) {
          this.savedAt.set(log.savedAt);
          this.current.set(log.exercises.find((e) => e.sets.length === 0)?.slot ?? log.exercises[0]?.slot ?? 1);
        }
        if (this.inflight === 0) {
          // nhật ký vừa tải đã chứa mọi lệnh ghi → RIR/ghi chú lấy lại từ máy chủ
          this.pendingRir.set({});
          this.pendingNote.update((p) => Object.fromEntries(Object.entries(p).filter(([slot]) => this.unsavedNote.has(+slot))));
        }
        this.afterReload.splice(0).forEach((f) => f());
      },
      error: (err: HttpErrorResponse) => {
        if (seq !== this.loadSeq) return;
        if (err.status === 404 && initial) this.notFound.set(true);
        else this.error.set(initial ? LOAD_FAILED : RELOAD_FAILED); // lệnh ghi trước đó đã thành công
      },
    });
  }

  rows(e: MyLogExercise): number[] {
    const last = Math.max(e.plannedSets, ...e.sets.map((s) => s.number), 0) + (this.extraRows()[e.slot] ?? 0);
    return Array.from({ length: Math.min(10, Math.max(1, last)) }, (_, i) => i + 1);
  }

  /** *(suy ra)* thêm dòng set, tối đa 10 (BR set_log.too_many). */
  addRow(e: MyLogExercise): void {
    if (this.rows(e).length < 10) this.extraRows.update((r) => ({ ...r, [e.slot]: (r[e.slot] ?? 0) + 1 }));
  }

  saved(e: MyLogExercise, n: number) {
    return e.sets.find((s) => s.number === n) ?? null;
  }

  cell(e: MyLogExercise, n: number): { kg: string; reps: string } {
    const s = this.saved(e, n);
    return this.drafts()[`${e.slot}-${n}`] ?? { kg: s?.kg != null ? kgText(s.kg) : '', reps: s ? String(s.reps) : '' };
  }

  /** Placeholder kg = kg lần trước của set đó (thiếu thì set cuối lần trước), reps = chỉ tiêu. */
  kgHint(e: MyLogExercise, n: number): string {
    const prev = e.previous?.sets[n - 1]?.kg ?? e.previous?.sets.at(-1)?.kg;
    return prev != null ? kgText(prev) : '';
  }

  invalid(e: MyLogExercise, n: number, field: SetField): boolean {
    const err = this.setError();
    return err != null && err.slot === e.slot && err.n === n && err.field === field;
  }

  edit(e: MyLogExercise, n: number, field: 'kg' | 'reps', value: string): void {
    this.drafts.update((d) => ({ ...d, [`${e.slot}-${n}`]: { ...this.cell(e, n), [field]: value } }));
  }

  summary(e: MyLogExercise): string {
    if (e.sets.length === 0) return `${e.plannedSets} × ${dash(e.plannedReps)}, RIR ${dash(e.plannedRir)}`;
    const kgs = [...new Set(e.sets.map((s) => s.kg))];
    const body = kgs.length === 1
      ? setText(kgs[0], null) + e.sets.map((s) => s.reps).join(', ')
      : e.sets.map((s) => setText(s.kg, s.reps)).join(', ');
    return e.actualRir ? `${body} (RIR ${e.actualRir})` : body;
  }

  coachText(e: MyLogExercise): string | null {
    const parts: string[] = [];
    if (e.coachNote) parts.push(`Ghi chú coach: ${e.coachNote.trim().replace(/\.$/, '')}.`);
    if (e.previous) parts.push(`Lần trước (${ddMM(e.previous.date)}): ${e.previous.sets.map((s) => setText(s.kg, s.reps)).join(', ')}.`);
    return parts.length ? parts.join(' ') : null;
  }

  volumeText(e: MyLogExercise): string {
    if (e.slot === this.current() && e.sets.length === 0) return 'Đang ghi';
    return e.sets.length ? `${formatNumber(e.volume)} kg` : '';
  }

  // @ADR-f12-nhat-ky-checkin-009: "Xong" của set đã lưu → xoá set; chưa lưu → lưu set
  toggleSet(e: MyLogExercise, n: number): void {
    if (this.saved(e, n)) {
      this.run(this.api.deleteSet(this.date, e.slot, n), () => this.clearDraft(e, n), (err) => this.failSet(e, n, null, this.message(err)));
      return;
    }
    this.saveSet(e, n, true);
  }

  // @ADR-f12-nhat-ky-checkin-009: rời ô reps có giá trị → lưu set. Rời sang chính nút "Xong" của dòng thì để nút xử lý (tránh lưu hai lần
  // rồi nút hiểu nhầm là bỏ "Xong").
  blurReps(e: MyLogExercise, n: number, event: Event): void {
    const to = (event as FocusEvent).relatedTarget as HTMLElement | null | undefined;
    if (to?.dataset?.['done'] === `${e.slot}-${n}`) return;
    if (this.cell(e, n).reps.trim() !== '') this.saveSet(e, n, false);
  }

  private currentRir(e: MyLogExercise): string | null {
    return this.pendingRir()[e.slot] ?? e.actualRir;
  }

  currentNote(e: MyLogExercise): string | null {
    const p = this.pendingNote();
    return e.slot in p ? p[e.slot] : e.note;
  }

  /** `noteText` = nội dung ô ghi chú lúc bấm (có thể chưa rời ô). */
  pickRir(e: MyLogExercise, value: string, noteText: string): void {
    this.saveExercise(e, value, noteText.trim() || null);
  }

  blurNote(e: MyLogExercise, text: string): void {
    const note = text.trim() || null;
    if (note === this.currentNote(e) && !this.unsavedNote.has(e.slot)) return;
    this.saveExercise(e, this.currentRir(e), note);
  }

  /**
   * Ghi nhận RIR/ghi chú mới ngay (lệnh sau mang giá trị mới nhất). Lưu hỏng: RIR của chính bài này trả về giá trị cũ (RIR bài khác và RIR
   * mới hơn của bài này giữ nguyên); ghi chú giữ chữ đang gõ nhưng đánh dấu chưa lưu để lần ghi thành công kế tiếp hoặc lần rời ô sau gửi lại.
   */
  private saveExercise(e: MyLogExercise, actualRir: string | null, note: string | null, resend = true): void {
    const rirBefore = this.pendingRir()[e.slot];
    if (actualRir != null) this.pendingRir.update((p) => ({ ...p, [e.slot]: actualRir }));
    this.pendingNote.update((p) => ({ ...p, [e.slot]: note }));
    this.run(this.api.saveExercise(this.date, e.slot, { actualRir, note }), undefined, () => {
      this.pendingRir.update((p) => {
        if (actualRir == null || p[e.slot] !== actualRir) return p; // không đổi RIR, hoặc đã có RIR mới hơn
        const { [e.slot]: _, ...rest } = p;
        return rirBefore === undefined ? rest : { ...rest, [e.slot]: rirBefore };
      });
      this.unsavedNote.add(e.slot);
    }, () => this.unsavedNote.delete(e.slot), resend);
  }

  /**
   * @BR-f14-chinh-hanh-vi-nho-001 @ADR-f14-chinh-hanh-vi-nho-006: sau một lần ghi thành công, gửi lại mọi ghi chú còn chưa lưu với ghi chú mới nhất và RIR
   * mới nhất máy chủ đã nhận. Lần gửi lại không tự kích hoạt vòng gửi lại khác; hỏng thì chờ lần thành công sau.
   */
  private resendUnsavedNotes(): void {
    for (const slot of [...this.unsavedNote]) {
      const e = this.log()?.exercises.find((x) => x.slot === slot);
      if (e) this.saveExercise(e, this.currentRir(e), this.currentNote(e), false);
    }
  }

  setStatus(status: 'Draft' | 'Completed' | 'Skipped'): void {
    // *(suy ra)* bỏ buổi khi đã có set → hỏi xác nhận inline
    if (status === 'Skipped' && !this.confirmSkip() && (this.log()?.exercises.some((e) => e.sets.length > 0) ?? false)) {
      this.confirmSkip.set(true);
      return;
    }
    this.confirmSkip.set(false);
    this.run(this.api.setStatus(this.date, status));
  }

  /** *(suy ra)* hẹp: "Bài trước"/"Bài tiếp". */
  step(delta: number): void {
    const slots = this.log()?.exercises.map((e) => e.slot) ?? [];
    const i = slots.indexOf(this.current()) + delta;
    if (i >= 0 && i < slots.length) this.current.set(slots[i]);
  }

  /** `explicit` = bấm "Xong" (✓): lỗi kiểm trên máy thì đưa focus về ô sai; lưu ngầm khi rời ô thì chỉ đánh dấu. */
  private saveSet(e: MyLogExercise, n: number, explicit: boolean): void {
    const c = this.cell(e, n);
    const reps = parseNumber(c.reps);
    const kg = parseNumber(c.kg);
    // @BR-f12-nhat-ky-checkin-010: set phải có reps — bấm "Xong" khi ô reps trống thì báo (rời ô reps trống không gọi tới đây)
    if (reps == null) {
      this.failSet(e, n, 'reps', `Chưa lưu được: ${REPS_REQUIRED}`, explicit);
      return;
    }
    if (Number.isNaN(reps) || (kg != null && Number.isNaN(kg))) {
      this.failSet(e, n, Number.isNaN(reps) ? 'reps' : 'kg', `Chưa lưu được: ${NUMBER_INVALID}`, explicit);
      return;
    }
    this.run(this.api.saveSet(this.date, e.slot, n, { kg, reps }), () => this.clearDraft(e, n),
      (err) => this.failSet(e, n, SET_FIELD[err.error?.code] ?? null, this.message(err)));
  }

  /**
   * Lỗi của một set: báo cạnh bảng set và đánh dấu ô sai (aria-invalid). Chỉ đưa focus về ô sai (focus cũng cuộn ô vào tầm nhìn) khi
   * người dùng vừa bấm "Xong" — lưu ngầm khi rời ô và lỗi máy chủ về sau không kéo focus khỏi chỗ đang gõ.
   */
  private failSet(e: MyLogExercise, n: number, field: SetField | null, message: string, focus = false): true {
    this.error.set(null);
    this.setError.set({ slot: e.slot, n, field, message });
    if (field && focus) this.host.nativeElement.querySelector<HTMLInputElement>(`#set-${e.slot}-${n}-${field}`)?.focus();
    return true;
  }

  private clearDraft(e: MyLogExercise, n: number): void {
    this.drafts.update((d) => {
      const { [`${e.slot}-${n}`]: _, ...rest } = d;
      return rest;
    });
  }

  /**
   * Mỗi lệnh ghi xong thì tải lại nhật ký (tiến độ, volume, tóm tắt). `done` chạy khi lần tải lại MỚI NHẤT về (lần tải cũ về muộn bị bỏ),
   * để ô nháp của set vừa lưu không bị xoá bởi dữ liệu cũ.
   */
  private run(call: Observable<MySessionLogSummary>, done?: () => void, failed?: (err: HttpErrorResponse) => true | void, ok?: () => void,
    resend = true): void {
    this.error.set(null);
    this.setError.set(null);
    this.inflight++;
    call.subscribe({
      next: (summary) => {
        this.inflight--;
        ok?.();
        this.savedAt.set(summary.savedAt);
        if (done) this.afterReload.push(done);
        // @BR-f14-chinh-hanh-vi-nho-001 @ADR-f14-chinh-hanh-vi-nho-006
        if (resend) this.resendUnsavedNotes();
        this.load(false);
      },
      error: (err: HttpErrorResponse) => {
        this.inflight--;
        // `failed` trả true = đã tự báo lỗi (lỗi của một set báo cạnh bảng set)
        if (failed?.(err) !== true) this.error.set(this.message(err));
      },
    });
  }

  private message(err: HttpErrorResponse): string {
    return `Chưa lưu được: ${problemText(err)}`;
  }
}
