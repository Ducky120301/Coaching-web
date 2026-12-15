import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { dayLabel, dayMonth, decimal, fixed, metricRow, sessionCell, setsText, thousand, weekRange } from './review-format';
import { ReviewApi } from './review.api';
import { AdminReview, AdminReviewWeek, LinkMark } from './review.models';

const STEPS = ['Nháp', 'Đã nộp', 'Đã xem', 'Đã phản hồi'];
const SESSION_GAP: Record<string, string> = { Draft: 'lưu dở', Skipped: 'bỏ buổi' };
/** Tối đa số mục một lần yêu cầu bổ sung (@BR-f09-review-tuan-045). */
const MAX_PRESELECTED = 10;

/**
 * F09 AD06 "Admin-Review" — bám `.kv/sdd/f09-prototype-Admin-Review.txt`.
 * @ADR-f09-review-tuan-012 route /hoc-vien/:id/review/:phaseId/:tuan (?ban=n chọn bản cũ).
 * @ADR-f09-review-tuan-006: GET không đổi trạng thái — mở bản mới nhất Đã nộp → POST viewed.
 */
/**
 * BUG-03 @ADR-f09-review-tuan-007: khung yêu cầu bổ sung đang mở mà gợi ý đổi (vd. vừa đánh dấu "Chưa cấp quyền") → gợi ý theo thứ tự server,
 * gợi ý đã có giữ dấu chọn của coach, gợi ý mới được chọn sẵn khi còn chỗ (tối đa 10 — @BR-f09-review-tuan-045); gợi ý không còn bị bỏ,
 * mục coach tự thêm giữ nguyên ở cuối.
 */
function mergeSuggestions(items: { text: string; checked: boolean }[], previous: string[], next: string[]): { text: string; checked: boolean }[] {
  const checked = new Map(items.map((x) => [x.text, x.checked] as const));
  const own = items.filter((x) => !previous.includes(x.text) && !next.includes(x.text));
  let count = items.filter((x) => x.checked && (next.includes(x.text) || own.includes(x))).length;
  const merged = next.map((text) => {
    if (checked.has(text)) return { text, checked: checked.get(text)! };
    const pick = count < MAX_PRESELECTED;
    if (pick) count++;
    return { text, checked: pick };
  });
  return [...merged, ...own];
}

@Component({
  selector: 'app-review-page',
  imports: [RouterLink],
  templateUrl: './review-page.component.html',
  styleUrl: './review-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewPageComponent {
  private readonly api = inject(ReviewApi);
  private readonly router = inject(Router);

  /** Tham số route (withComponentInputBinding). */
  readonly id = input.required<string>();
  readonly phaseId = input.required<string>();
  readonly tuan = input.required<string>();
  readonly ban = input<string>();

  readonly review = signal<AdminReview | null>(null);
  readonly weeks = signal<AdminReviewWeek[]>([]);
  readonly notSubmitted = signal(false);
  readonly loadError = signal(false);
  readonly notFound = signal(false);
  readonly tab = signal<'week' | 'ex'>('week');
  readonly asking = signal(false);
  readonly notice = signal('');
  readonly error = signal('');
  /** BUG-11: lỗi kiểm tra (400) là câu báo thường; chỉ lỗi khác (409 bản mới, mạng…) mới kèm "Tải lại". */
  readonly reloadable = signal(false);
  readonly weekComment = signal('');
  readonly exerciseId = signal('');
  readonly exerciseComments = signal<Record<string, string>>({});
  readonly internalNote = signal('');
  readonly updatePlan = signal(false); // *(suy ra)* mặc định bỏ chọn — tech-design OQ-05 (prototype tích sẵn)
  readonly items = signal<{ text: string; checked: boolean }[]>([]);
  readonly extraItem = signal('');
  readonly busy = signal(false);
  /** Lượt tải hiện hành — bỏ phản hồi đến muộn của tuần / bản đã rời đi. */
  private loadSeq = 0;

  readonly dayLabel = dayLabel;
  readonly sessionCell = sessionCell;
  readonly setsText = setsText;
  readonly thousand = thousand;
  readonly decimal = decimal;
  readonly fixed = fixed;

  readonly week = computed(() => Number(this.tuan()));
  readonly phaseWeeks = computed(() => this.weeks().filter((w) => w.phaseId === this.phaseId()).sort((a, b) => a.week - b.week));
  readonly isLatest = computed(() => this.review()?.number === this.review()?.latestNumber);
  readonly handled = computed(() => this.review()?.status === 'Responded');
  readonly subtitle = computed(() => {
    const r = this.review();
    if (!r) return '';
    const at = new Date(r.submittedAt);
    const time = at.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit', hour12: false, timeZone: 'Asia/Ho_Chi_Minh' });
    const date = at.toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' });
    const today = new Date().toLocaleDateString('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh' });
    // Tech-design F09 UI Admin-Review: "Phase {n}: {tên}, tuần {k}/{tổng} ({dd/MM–dd/MM}). Nộp lúc …"
    return `Phase ${r.phaseNumber}: ${r.phaseName}, tuần ${r.week}/${r.weekCount} (${weekRange(r.from, r.to)}). Nộp lúc ${time} ${date === today ? 'hôm nay' : dayMonth(date)}.${r.late ? ' Trễ.' : ''}`;
  });
  readonly steps = computed(() => {
    const s = this.review()?.status;
    const current = s === 'Submitted' ? 1 : s === 'Viewed' ? 2 : s === 'Responded' || s === 'NeedsMoreInfo' ? 3 : 0;
    return STEPS.map((label, i) => ({ n: i + 1, label: i === 3 && s === 'NeedsMoreInfo' ? 'Cần bổ sung' : label, done: i <= current, now: i === current }));
  });
  readonly metrics = computed(() => (this.review()?.report?.metrics ?? []).map(metricRow));
  readonly hasPrevious = computed(() => this.review()?.report?.hasPrevious ?? false);
  /** "4 (Push 2 lưu dở)" — buổi chưa hoàn thành đầu tiên trong tuần. */
  readonly sessionsText = computed(() => {
    const s = this.review()?.report?.sessions;
    if (!s) return '';
    const gap = s.notCompleted[0];
    return gap ? `${s.completed} (${gap.name} ${SESSION_GAP[gap.status] ?? 'chưa ghi'})` : `${s.completed}`;
  });
  /** @BR-f14-chinh-hanh-vi-nho-012 @ADR-f14-chinh-hanh-vi-nho-011: bài đã có nhận xét không trống trong phản hồi đang soạn, theo thứ tự bài của tuần. */
  readonly commentedText = computed(() => {
    const comments = this.exerciseComments();
    const names = (this.review()?.exercises ?? []).filter((e) => (comments[e.exerciseId] ?? '').trim()).map((e) => e.name);
    return names.length ? `Đã nhận xét: ${names.join(', ')}` : null;
  });
  /** Ngày hiệu lực gợi ý = ngày đầu tuần n+1 (câu checkbox prototype) — server chỉ trả khi phase nhận được phiên bản từ ngày đó (BUG-04). */
  readonly nextWeekStart = computed(() => {
    const from = this.review()?.planUpdateFrom;
    return from ? dayMonth(from) : '';
  });

  constructor() {
    // đổi học viên / tuần / bản → bỏ nháp phản hồi của review trước rồi tải lại
    effect(() => {
      this.id(); this.phaseId(); this.tuan(); this.ban();
      untracked(() => {
        this.resetDraft();
        this.load();
      });
    });
  }

  load(): void {
    const [id, phase, week, number] = [this.id(), this.phaseId(), this.week(), Number(this.ban()) || undefined];
    const seq = ++this.loadSeq;
    const current = () => seq === this.loadSeq;
    this.loadError.set(false);
    this.notFound.set(false);
    this.api.list(id).subscribe((w) => {
      if (current()) this.weeks.set(w);
    });
    this.api.get(id, phase, week, number).subscribe({
      next: (r) => {
        if (!current()) return;
        this.show(r);
        // @ADR-f09-review-tuan-006 @BR-f09-review-tuan-039: chỉ bản mới nhất Đã nộp chuyển sang Đã xem
        if (r.status === 'Submitted' && r.number === r.latestNumber)
          this.api.viewed(id, phase, week, r.number).subscribe({
            next: (v) => {
              if (current()) this.show(v);
            },
            // lỗi khi đánh dấu Đã xem (vd. 409 học viên vừa nộp bản mới) không chặn màn: giữ review đã tải, lần mở sau đánh dấu lại
            error: () => undefined,
          });
      },
      error: (e: HttpErrorResponse) => {
        if (!current()) return;
        this.review.set(null);
        // 404 review.not_submitted = tuần chưa nộp; 404 khác (học viên / phase / tuần không có) = không tìm thấy — mã ở extension "code" (ResultExtensions)
        const notSubmitted = e.status === 404 && e.error?.code === 'review.not_submitted';
        this.notSubmitted.set(notSubmitted);
        this.notFound.set(e.status === 404 && !notSubmitted);
        this.loadError.set(e.status !== 404);
      },
    });
  }

  private resetDraft(): void {
    this.review.set(null);
    this.tab.set('week');
    this.asking.set(false);
    this.notice.set('');
    this.error.set('');
    this.weekComment.set('');
    this.exerciseId.set('');
    this.exerciseComments.set({});
    this.internalNote.set('');
    this.updatePlan.set(false);
    this.extraItem.set('');
  }

  private show(r: AdminReview): void {
    const previous = this.review()?.suggestions ?? [];
    this.review.set(r);
    this.notSubmitted.set(false);
    // @BR-f09-review-tuan-045: tối đa 10 mục mỗi lần yêu cầu → chỉ chọn sẵn 10 gợi ý đầu
    if (!this.asking()) this.items.set(r.suggestions.map((text, i) => ({ text, checked: i < MAX_PRESELECTED })));
    else this.items.set(mergeSuggestions(this.items(), previous, r.suggestions));
    if (!r.exercises.some((e) => e.exerciseId === this.exerciseId())) this.exerciseId.set(r.exercises[0]?.exerciseId ?? '');
  }

  openWeek(w: AdminReviewWeek): void {
    this.router.navigate(['/hoc-vien', this.id(), 'review', w.phaseId, w.week]);
  }

  setExerciseComment(text: string): void {
    this.exerciseComments.update((c) => ({ ...c, [this.exerciseId()]: text }));
  }

  addItem(): void {
    const text = this.extraItem().trim();
    if (!text) return;
    this.items.update((list) => [...list, { text, checked: true }]);
    this.extraItem.set('');
  }

  toggleItem(i: number): void {
    this.items.update((list) => list.map((x, j) => (j === i ? { ...x, checked: !x.checked } : x)));
  }

  // @BR-f09-review-tuan-040: gửi phản hồi theo tuần / theo bài cho đúng bản đang xem
  send(): void {
    const r = this.review();
    if (!r || this.busy()) return;
    const exercises = Object.entries(this.exerciseComments()).filter(([, c]) => c.trim()).map(([exerciseId, comment]) => ({ exerciseId, comment: comment.trim() }));
    this.busy.set(true);
    this.error.set('');
    this.api.respond(this.id(), r.phaseId, r.week, {
      number: r.number, weekComment: this.weekComment().trim() || null, exercises, internalNote: this.internalNote().trim() || null,
    }).subscribe({
      next: (v) => {
        this.busy.set(false);
        this.show(v);
        this.asking.set(false);
        this.notice.set('Đã gửi phản hồi. Học viên xem được trên trang Tiến độ.');
        if (this.updatePlan() && r.planUpdateFrom) this.router.navigate(['/hoc-vien', this.id(), 'giao-an', r.phaseId]);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.fail(e, 'Chưa gửi được phản hồi.');
      },
    });
  }

  sendAsk(): void {
    const r = this.review();
    if (!r || this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.api.moreInfo(this.id(), r.phaseId, r.week, { number: r.number, items: this.items().filter((x) => x.checked).map((x) => x.text) }).subscribe({
      next: (v) => {
        this.busy.set(false);
        this.show(v);
        this.asking.set(false);
        // sửa câu prototype theo spec OQ-01 (Cần bổ sung, không về Đã nộp)
        this.notice.set('Đã gửi yêu cầu bổ sung. Review chuyển sang Cần bổ sung và chờ học viên nộp lại bản mới.');
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.fail(e, 'Chưa gửi được yêu cầu bổ sung.');
      },
    });
  }

  mark(key: string, mark: Exclude<LinkMark, 'Unchecked'>): void {
    const r = this.review();
    if (!r || this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.api.markLink(this.id(), r.phaseId, r.week, { number: r.number, key, mark }).subscribe({
      next: (v) => {
        this.busy.set(false);
        this.show(v);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.fail(e, 'Chưa đánh dấu được link.');
      },
    });
  }

  private fail(e: HttpErrorResponse, fallback: string): void {
    this.reloadable.set(e.status !== 400);
    this.error.set(e.error?.title ?? fallback);
  }

  reload(): void {
    this.error.set('');
    this.load();
  }

  markText(mark: LinkMark): string {
    return mark === 'Ok' ? 'Mở được' : mark === 'NoAccess' ? 'Chưa cấp quyền' : 'Chưa kiểm tra';
  }
}
