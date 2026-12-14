import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { AuthService } from '@coaching/shared';
import { MyReviewApi } from '../reviews/my-review.api';
import { MyReviewList, MyReviewWeek, statusChip } from '../reviews/my-review.models';
import { problemText } from '../tracking/number-input';

/** Khớp `MyPhaseConclusionDto` của GET /api/client/me/phase-conclusions (F10). Ngày `yyyy-MM-dd`. */
interface Conclusion { phaseName: string; startDate: string; endedOn: string; conclusion: string; }

const TZ = 'Asia/Ho_Chi_Minh';
const LOAD_FAILED = 'Không tải được tiến độ. Thử lại sau.'; // *(suy ra)*
const dm = (iso: string) => `${iso.slice(8, 10)}/${iso.slice(5, 7)}`;
/** Ngày theo giờ Việt Nam, `yyyy-MM-dd`. */
const vnDate = (d: Date) => new Intl.DateTimeFormat('en-CA', { timeZone: TZ }).format(d);
const vnTime = (d: Date) => new Intl.DateTimeFormat('en-GB', { timeZone: TZ, hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(d);
/** "Phase 2" → "phase 2" như prototype ("Tuần 2, phase 2", "Kết luận phase 1"). */
const lower = (s: string) => s.charAt(0).toLowerCase() + s.slice(1);

/**
 * F09 — HV07 "HvTienDo" chỉ phần "Review các tuần" + "Phản hồi của coach" (spec OQ-02); thẻ phase, biểu đồ, thay đổi giáo án ngoài phạm vi.
 * @BR-f09-review-tuan-024 @BR-f09-review-tuan-025 @BR-f09-review-tuan-026
 */
@Component({
  selector: 'app-progress-page',
  imports: [RouterLink],
  templateUrl: './progress-page.component.html',
  styleUrl: './progress-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProgressPageComponent {
  private readonly auth = inject(AuthService);
  readonly list = signal<MyReviewList | null>(null);
  readonly conclusions = signal<Conclusion[]>([]);
  readonly loadError = signal('');
  protected readonly chip = statusChip;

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
    const fail = (err: HttpErrorResponse) => this.loadError.set(problemText(err, LOAD_FAILED));
    inject(MyReviewApi).list().pipe(takeUntilDestroyed()).subscribe({ next: (l) => this.list.set(l), error: fail });
    inject(HttpClient).get<Conclusion[]>(this.auth.apiUrl('/api/client/me/phase-conclusions')).pipe(takeUntilDestroyed())
      .subscribe({ next: (c) => this.conclusions.set(c), error: fail });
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
