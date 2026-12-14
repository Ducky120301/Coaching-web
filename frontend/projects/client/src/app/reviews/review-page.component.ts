import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { EMPTY, catchError, switchMap, tap } from 'rxjs';
import { ddMM, formatNumber, weekRange } from '../plan/plan-format';
import { problemText } from '../tracking/number-input';
import { MyReviewApi } from './my-review.api';
import { MyReview, MyReviewBody, MyReviewVideo, MyWeekMetric, statusChip } from './my-review.models';

/** Giới hạn ô nhập theo spec: ghi chú 2000 ký tự (BR-f09-review-tuan-011), mỗi link 2048 ký tự (BR-f09-review-tuan-013). */
export const NOTE_MAX = 2000;
export const LINK_MAX = 2048;

const TZ = 'Asia/Ho_Chi_Minh';
const EMPTY_VALUE = 'chưa nhập';
const LOAD_FAILED = 'Không tải được review. Thử lại sau.'; // *(suy ra)*
// *(suy ra)* câu theo mã khi review chỉ xem (ReviewPolicy)
const BLOCKED: Record<string, string> = {
  'review.already_responded': 'Review đã được coach phản hồi.',
  'review.coaching_ended': 'Bạn đã kết thúc coaching.',
  'review.week_not_ended': 'Tuần này chưa tới ngày cuối.',
};
/** Lỗi theo trường hiện ngay dưới trường liên quan *(suy ra)* (tech-design §UI HvReview); mã khác hiện ở khối hành động. */
export type ReviewField = 'stress' | 'note' | 'links';
const FIELD_OF: Record<string, ReviewField> = {
  'review.stress_required': 'stress', 'review.stress_invalid': 'stress', 'review.note_too_long': 'note',
  'review.link_invalid': 'links', 'review.link_too_long': 'links', 'review.exercise_not_in_week': 'links', 'review.duplicate_exercise': 'links',
};
// Prototype: "Push 2 lưu dở"; hai câu còn lại *(suy ra)* như màn check-in
const GAP: Record<string, string> = { Draft: 'lưu dở', Skipped: 'bỏ buổi', NotLogged: 'chưa ghi' };

/** Một chữ số thập phân, dấu phẩy: "72,4", "7,1", "8,6" như prototype. */
const dec1 = (n: number) => n.toLocaleString('vi-VN', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
const kSteps = (n: number) => formatNumber(n / 1000, 1);
const vnDate = (d: Date) => new Intl.DateTimeFormat('en-CA', { timeZone: TZ }).format(d);
const vnTime = (d: Date) => new Intl.DateTimeFormat('en-GB', { timeZone: TZ, hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(d);

/**
 * F09 HV05 "HvReview" — bám `.kv/sdd/f09-prototype-HvReview.txt`; route /review/:phaseId/:tuan (@ADR-f09-review-tuan-012).
 * Quyền sửa do server quyết (`canEdit`/`blockedCode`) — web chỉ khoá ô và hiện lý do.
 */
@Component({
  selector: 'app-review-page',
  imports: [RouterLink],
  templateUrl: './review-page.component.html',
  styleUrl: './review-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewPageComponent {
  private readonly api = inject(MyReviewApi);
  /** Tăng mỗi lần đổi tuần — phản hồi lưu/nộp của tuần cũ về muộn bị bỏ qua. */
  private seq = 0;

  readonly phaseId = signal('');
  readonly week = signal(0);
  readonly review = signal<MyReview | null>(null);
  readonly stress = signal<number | null>(null);
  readonly note = signal('');
  readonly photoUrl = signal('');
  readonly videos = signal<MyReviewVideo[]>([]);
  readonly adding = signal(false);
  readonly newExercise = signal('');
  readonly newUrl = signal('');
  readonly busy = signal(false);
  readonly notice = signal('');
  readonly error = signal('');
  readonly fieldError = signal<{ field: ReviewField; text: string } | null>(null);
  readonly loadError = signal('');

  protected readonly stressOptions = Array.from({ length: 10 }, (_, i) => i + 1);
  protected readonly noteMax = NOTE_MAX;
  protected readonly linkMax = LINK_MAX;

  readonly chip = computed(() => statusChip(this.review()?.status ?? 'NotSubmitted'));
  readonly submitText = computed(() => ((this.review()?.latestNumber ?? 0) > 0 ? 'Nộp lại bản mới' : `Nộp review tuần ${this.week()}`));
  /** BR-f09-review-tuan-015: mỗi bài tối đa một video — chỉ chọn được bài chưa có link. */
  readonly freeExercises = computed(() =>
    (this.review()?.exercises ?? []).filter((e) => !this.videos().some((v) => v.exerciseId === e.exerciseId)));
  readonly blockedText = computed(() => BLOCKED[this.review()?.blockedCode ?? ''] ?? '');

  /** Prototype: "17–23/11, hạn 23:59 hôm nay"; khác tháng / khác ngày → "dd/MM–dd/MM", "hạn 23:59 24/11" *(suy ra)*. */
  readonly subtitle = computed(() => {
    const r = this.review();
    if (!r) return '';
    const range = r.from.slice(5, 7) === r.to.slice(5, 7) ? `${r.from.slice(8, 10)}–${ddMM(r.to)}` : weekRange(r.from, r.to);
    const deadline = new Date(r.deadline);
    const day = vnDate(deadline) === vnDate(new Date()) ? 'hôm nay' : ddMM(vnDate(deadline));
    return `${range}, hạn ${vnTime(deadline)} ${day}`;
  });

  /** Thẻ "Số liệu tuần" — chỉ số phase không theo dõi thì không có thẻ *(suy ra)*. */
  readonly stats = computed(() => {
    const rep = this.review()?.report;
    if (!rep) return [];
    const find = (key: string) => rep.metrics.find((x) => x.metric === key);
    const days = (m: MyWeekMetric) => `${m.days}/${m.dayCount} ngày`;
    const tile = (key: string, label: string, value: (n: number) => string, prefix: (m: MyWeekMetric) => string = () => '') => {
      const m = find(key);
      return m ? [{ label, value: m.average == null ? EMPTY_VALUE : value(m.average), sub: `${prefix(m)}${days(m)}` }] : [];
    };
    const gap = rep.sessions.notCompleted[0];
    return [
      { label: 'Buổi hoàn thành', value: `${rep.sessions.completed}/${rep.sessions.planned}`, sub: gap ? `${gap.name} ${GAP[gap.status] ?? GAP['NotLogged']}` : '' },
      ...tile('Weight', 'Cân nặng TB', (n) => `${dec1(n)} kg`, (m) => m.change == null ? ''
        : `${m.change > 0 ? '+' : m.change < 0 ? '−' : ''}${dec1(Math.abs(m.change))} kg so với tuần ${this.week() - 1}, `),
      ...tile('Steps', 'Bước TB', (n) => formatNumber(n), (m) => m.targetFrom == null ? ''
        : `Chỉ tiêu ${kSteps(m.targetFrom)}${m.targetTo != null && m.targetTo !== m.targetFrom ? `–${kSteps(m.targetTo)}` : ''}k, `),
      ...tile('Sleep', 'Ngủ TB', (n) => `${dec1(n)} giờ`),
      ...tile('TrainingAdherence', 'Tuân thủ tập', (n) => `${dec1(n)}/10`),
      ...tile('DietAdherence', 'Tuân thủ ăn', (n) => `${dec1(n)}/10`),
    ];
  });

  /**
   * "Tiến triển bài tập": volume tuần + % so với tuần trước theo cách tính F08 ("650 kg, +0,3%") — thay "24 → 26 kg" của prototype
   * (spec F09 Out of Scope, tech-design §UI HvReview).
   */
  readonly lifts = computed(() => (this.review()?.report?.exercises ?? []).filter((e) => e.volume != null).map((e) => ({
    name: e.name,
    delta: `${formatNumber(e.volume!)} kg${e.changePercent == null ? ''
      : `, ${e.changePercent > 0 ? '+' : e.changePercent < 0 ? '−' : ''}${formatNumber(Math.abs(e.changePercent), 1)}%`}`,
  })));
  /** Ngày phản hồi của coach, dd/MM giờ Việt Nam. */
  readonly feedbackDate = computed(() => {
    const at = this.review()?.feedback?.at;
    return at ? ddMM(vnDate(new Date(at))) : '';
  });

  constructor() {
    // switchMap huỷ lần tải của tuần cũ khi đổi route — phản hồi chậm không ghi đè tuần đang xem
    inject(ActivatedRoute).paramMap.pipe(
      tap((p) => {
        this.seq++;
        this.phaseId.set(p.get('phaseId') ?? '');
        this.week.set(Number(p.get('tuan')));
        this.review.set(null);
        this.adding.set(false);
        this.busy.set(false);
        this.notice.set('');
        this.error.set('');
        this.fieldError.set(null);
        this.loadError.set('');
      }),
      switchMap(() => this.api.get(this.phaseId(), this.week()).pipe(
        catchError((e: HttpErrorResponse) => {
          this.loadError.set(problemText(e, LOAD_FAILED));
          return EMPTY;
        }),
      )),
      takeUntilDestroyed(),
    ).subscribe((r) => this.show(r));
  }

  /** Tải lại review sau 409 review.stale — chỉ cập nhật review (latestNumber cho lần nộp sau), không ghi đè form đang gõ. */
  private refresh(seq: number): void {
    this.api.get(this.phaseId(), this.week()).subscribe({
      next: (r) => {
        if (seq === this.seq) this.review.set(r);
      },
      error: () => undefined, // giữ câu lỗi đang hiện
    });
  }

  private show(r: MyReview): void {
    this.review.set(r);
    this.stress.set(r.form.stress);
    this.note.set(r.form.note ?? '');
    this.photoUrl.set(r.form.photoUrl ?? '');
    this.videos.set(r.form.videos);
  }

  private body(): MyReviewBody {
    return {
      stress: this.stress(), note: this.note().trim() || null, photoUrl: this.photoUrl().trim() || null,
      videos: this.videos().map((v) => ({ exerciseId: v.exerciseId, url: v.url })),
    };
  }

  addVideo(): void {
    const exercise = this.freeExercises().find((e) => e.exerciseId === this.newExercise());
    const url = this.newUrl().trim();
    if (!exercise || !url) return;
    this.videos.update((list) => [...list, { exerciseId: exercise.exerciseId, name: exercise.name, url }]);
    this.cancelVideo();
  }

  cancelVideo(): void {
    this.adding.set(false);
    this.newExercise.set('');
    this.newUrl.set('');
  }

  removeVideo(exerciseId: string): void {
    this.videos.update((list) => list.filter((v) => v.exerciseId !== exerciseId));
  }

  // @BR-f09-review-tuan-010 @BR-f09-review-tuan-021: nộp bản mới dựa trên bản mới nhất đang thấy (basedOn) — bản cũ hơn → 409 review.stale
  submit(): void {
    const r = this.review();
    if (!r?.canEdit || this.busy()) return;
    this.send(this.api.submit(this.phaseId(), this.week(), { ...this.body(), basedOn: r.latestNumber }),
      () => `Đã nộp review tuần ${this.week()}. Coach sẽ phản hồi trên trang Tiến độ.`, 'Chưa nộp được review.');
  }

  // @BR-f09-review-tuan-016: lưu nháp không cần stress
  saveDraft(): void {
    if (!this.review()?.canEdit || this.busy()) return;
    this.send(this.api.saveDraft(this.phaseId(), this.week(), this.body()),
      () => `Đã lưu nháp lúc ${vnTime(new Date())}.`, 'Chưa lưu được nháp.'); // câu *(suy ra)*
  }

  private send(request: ReturnType<MyReviewApi['submit']>, done: () => string, failed: string): void {
    const seq = this.seq;
    this.busy.set(true);
    this.notice.set('');
    this.error.set('');
    this.fieldError.set(null);
    request.subscribe({
      next: (r) => {
        if (seq !== this.seq) return; // đã chuyển sang tuần khác trong lúc gửi
        this.busy.set(false);
        this.show(r);
        this.notice.set(done());
      },
      error: (e: HttpErrorResponse) => {
        if (seq !== this.seq) return;
        this.busy.set(false);
        const text = problemText(e, failed);
        const code: string = e.error?.code ?? ''; // ProblemDetails extension "code" (ResultExtensions) — như web admin
        const field = FIELD_OF[code];
        if (field) this.fieldError.set({ field, text });
        else this.error.set(text);
        // NFR-f09-review-tuan-004: đã có bản mới (nộp ở máy khác) → tự tải lại review (bản mới nhất, trạng thái), giữ câu lỗi và nội dung đang gõ
        if (code === 'review.stale') this.refresh(seq);
      },
    });
  }

  protected value(event: Event): string {
    return (event.target as HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement).value;
  }
}
