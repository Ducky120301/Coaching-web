import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { MyReviewApi } from '../reviews/my-review.api';
import { MyPhaseConclusion, MyReviewList, MyReviewWeek, statusChip } from '../reviews/my-review.models';
import { problemText } from '../tracking/number-input';
import { MyProgressApi } from './my-progress.api';
import { MyProgress, TrendMetric } from './my-progress.models';
import { METRICS, barHeights, dm, editedLine, formatValue, milestoneDate, phaseChip, phaseLine, programLine, weekLabel } from './progress-format';

const TZ = 'Asia/Ho_Chi_Minh';
const LOAD_FAILED = 'Không tải được review các tuần. Thử lại sau.'; // *(suy ra)*
const CONCLUSIONS_FAILED = 'Không tải được kết luận phase. Thử lại sau.'; // *(suy ra)*
const PROGRESS_FAILED = 'Không tải được tiến độ. Thử lại sau.'; // *(suy ra)*
/** Ngày theo giờ Việt Nam, `yyyy-MM-dd`. */
const vnDate = (d: Date) => new Intl.DateTimeFormat('en-CA', { timeZone: TZ }).format(d);
const vnTime = (d: Date) => new Intl.DateTimeFormat('en-GB', { timeZone: TZ, hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(d);
/** "Phase 2" → "phase 2" như prototype ("Tuần 2, phase 2", "Kết luận phase 1"). */
const lower = (s: string) => s.charAt(0).toLowerCase() + s.slice(1);

/**
 * F09 — HV07 "HvTienDo" phần "Review các tuần" + "Phản hồi của coach" (spec OQ-02).
 * F13: dòng chương trình, thẻ phase (Task 7), biểu đồ (Task 8), thay đổi giáo án (Task 9).
 * @BR-f09-review-tuan-024 @BR-f09-review-tuan-025 @BR-f09-review-tuan-026
 * @BR-f13-tien-do-hoc-vien-001 @BR-f13-tien-do-hoc-vien-004 @BR-f13-tien-do-hoc-vien-005 @BR-f13-tien-do-hoc-vien-006 @BR-f13-tien-do-hoc-vien-007 @BR-f13-tien-do-hoc-vien-008 @BR-f13-tien-do-hoc-vien-009 (thẻ phase)
 */
@Component({
  selector: 'app-progress-page',
  imports: [RouterLink],
  templateUrl: './progress-page.component.html',
  styleUrl: './progress-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProgressPageComponent {
  readonly list = signal<MyReviewList | null>(null);
  readonly conclusions = signal<MyPhaseConclusion[]>([]);
  /** Lỗi tải danh sách review và lỗi tải kết luận phase tách riêng — một nguồn lỗi không che phần đã tải của nguồn kia. */
  readonly loadError = signal('');
  readonly conclusionsError = signal('');
  protected readonly chip = statusChip;

  // F13 (HvTienDo phần còn lại) — @ADR-f13-tien-do-hoc-vien-001: một lần gọi /api/client/me/progress; lỗi không che phần F09
  readonly progress = signal<MyProgress | null>(null);
  readonly progressError = signal('');
  readonly program = computed(() => { const s = this.progress()?.programStart; return s ? programLine(s) : ''; });
  readonly phaseCards = computed(() => (this.progress()?.phases ?? []).map((p) => ({
    key: `${p.number}`, line: phaseLine(p), name: p.name, chip: phaseChip(p), current: p.isCurrent, scheduled: p.stage === 'Scheduled',
  })));

  // @BR-f13-tien-do-hoc-vien-010 @BR-f13-tien-do-hoc-vien-012 @BR-f13-tien-do-hoc-vien-014: tuần + nhận xét do server trả; @ADR-f13-tien-do-hoc-vien-006: biểu đồ HTML/CSS
  protected readonly metrics = METRICS;
  readonly metric = signal<TrendMetric>('weight');
  readonly chart = computed(() => {
    const trend = this.progress()?.trend;
    const m = this.metric();
    const weeks = trend?.weeks ?? [];
    const values = weeks.map((w) => w[m]);
    const heights = barHeights(values);
    const label = METRICS.find((x) => x.key === m)!.label;
    return {
      bars: weeks.map((w, i) => ({ key: weekLabel(w), label: weekLabel(w), value: formatValue(m, values[i]), height: heights[i], last: i === weeks.length - 1 })),
      remark: trend?.remarks[m] ?? null,
      aria: `${label} trung bình ${weeks.length} tuần: ${values.map((v) => formatValue(m, v)).join(', ')}`,
    };
  });

  // @BR-f13-tien-do-hoc-vien-016 @BR-f13-tien-do-hoc-vien-018: thứ tự mốc (mới nhất trước) do server trả; @BR-f13-tien-do-hoc-vien-019: không lý do
  readonly milestones = computed(() => (this.progress()?.milestones ?? []).map((m) => ({
    date: milestoneDate(m.effectiveDate), lines: m.lines, edited: m.createdOn ? editedLine(m.createdOn) : null,
  })));

  // @BR-f09-review-tuan-024: thứ tự tuần (mới nhất trước) do server trả; @BR-f09-review-tuan-025: chip theo trạng thái
  readonly weeks = computed(() => (this.list()?.weeks ?? []).map((w) => ({ ...w, title: `Tuần ${w.week}, ${lower(w.phaseName)}`, line: this.line(w) })));
  readonly conclusionCards = computed(() => this.conclusions().map((c) => ({ title: `Kết luận ${lower(c.phaseName)}`, line: `Coach tổng kết ${dm(c.endedOn)}` })));
  // @BR-f09-review-tuan-026: nhận xét tuần + theo bài, ngày coach phản hồi; gộp kết luận phase (F10), mới nhất trước
  readonly feedback = computed(() => [
    ...(this.list()?.feedback ?? []).filter((f) => f.weekComment || f.exercises.length).map((f) => ({
      at: Date.parse(f.respondedAt), title: `Tuần ${f.week} ${lower(f.phaseName)}, ${dm(vnDate(new Date(f.respondedAt)))}`,
      text: f.weekComment, exercises: f.exercises,
    })),
    ...this.conclusions().map((c) => ({
      at: Date.parse(`${c.endedOn}T23:59:59+07:00`), title: `Kết luận ${lower(c.phaseName)}, ${dm(c.endedOn)}`, text: c.conclusion, exercises: [],
    })),
  ].sort((a, b) => b.at - a.at));

  constructor() {
    const api = inject(MyReviewApi);
    api.list().pipe(takeUntilDestroyed()).subscribe({
      next: (l) => this.list.set(l),
      error: (err: HttpErrorResponse) => this.loadError.set(problemText(err, LOAD_FAILED)),
    });
    api.phaseConclusions().pipe(takeUntilDestroyed()).subscribe({
      next: (c) => this.conclusions.set(c),
      error: (err: HttpErrorResponse) => this.conclusionsError.set(problemText(err, CONCLUSIONS_FAILED)),
    });
    inject(MyProgressApi).get().pipe(takeUntilDestroyed()).subscribe({
      next: (p) => this.progress.set(p),
      error: (err: HttpErrorResponse) => this.progressError.set(problemText(err, PROGRESS_FAILED)),
    });
  }

  /** Prototype: "Hạn 23:59 hôm nay", "Nộp 16/11, coach phản hồi 17/11"; "Hạn dd/MM HH:mm", "Nộp dd/MM, trễ" *(suy ra)*. */
  private line(w: MyReviewWeek): string {
    if (w.submittedAt && w.respondedAt) return `Nộp ${dm(vnDate(new Date(w.submittedAt)))}, coach phản hồi ${dm(vnDate(new Date(w.respondedAt)))}`;
    // @BR-f09-review-tuan-008: nhãn Trễ của review nộp sau hạn
    if (w.submittedAt) return `Nộp ${dm(vnDate(new Date(w.submittedAt)))}${w.late ? ', trễ' : ''}`;
    const deadline = new Date(w.deadline);
    const date = vnDate(deadline);
    return date === vnDate(new Date()) ? `Hạn ${vnTime(deadline)} hôm nay` : `Hạn ${dm(date)} ${vnTime(deadline)}`;
  }
}
