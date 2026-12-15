import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { problemCode, problemTitle } from '../exercises/exercises.api';
import { formatDateOnly } from '../students/format';
import { StudentDetail } from '../students/student.models';
import { StudentsApi } from '../students/students.api';
import { daysBetween } from './phase-summary.models';
import { PHASE_STATUS_LABEL, PhaseDetail, PublishCheck, formatDayMonth, weekdayName } from './plan.models';
import { PlansApi } from './plans.api';

/** "Khi nào phát hành" — khoá lựa chọn như `mode` của prototype AdPhatHanh. */
export type PublishMode = 'ngay' | 'hen' | 'nhap';

interface ModeOption {
  key: PublishMode;
  title: string;
  description: string;
}

interface PublishError {
  text: string;
  issues: string[];
  conflict: boolean;
}

const CTA: Record<PublishMode, string> = { ngay: 'Phát hành ngay', hen: 'Lên lịch phát hành', nhap: 'Lưu nháp' };

/** `title` + `issues[].text` (phase.not_publishable) của ProblemDetails; extensions làm phẳng ra cấp gốc. */
function toPublishError(error: unknown): PublishError {
  const code = problemCode(error);
  const raw = code === 'phase.not_publishable' && error instanceof HttpErrorResponse && Array.isArray(error.error?.issues)
    ? (error.error.issues as { text?: unknown }[])
    : [];
  return {
    text: problemTitle(error, 'Không phát hành được phase. Vui lòng thử lại.'),
    issues: raw.map((i) => i.text).filter((t): t is string => typeof t === 'string'),
    conflict: code === 'phase.version_conflict',
  };
}

/**
 * @ADR-f06a-phat-hanh-vong-doi-013: màn "Xem trước và phát hành" — prototype AdPhatHanh (bỏ "Thay đổi so với phase trước" và khối
 * "Phiên bản giáo án" — F06b). Mọi kiểm tra nghiệp vụ ở server (publish-check + publish); câu báo hiện nguyên văn.
 */
@Component({
  selector: 'app-phase-publish',
  imports: [RouterLink],
  templateUrl: './phase-publish.component.html',
  styleUrl: './phase-publish.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhasePublishComponent implements OnInit {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();
  /** Route param `:phaseId`. */
  readonly phaseId = input.required<string>();

  private readonly plans = inject(PlansApi);
  private readonly students = inject(StudentsApi);

  protected readonly check = signal<PublishCheck | null>(null);
  protected readonly student = signal<StudentDetail | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly mode = signal<PublishMode>('hen');
  protected readonly busy = signal(false);
  protected readonly error = signal<PublishError | null>(null);
  protected readonly done = signal<string | null>(null);
  /** Phase sau khi phát hành thành công — không còn là nháp. */
  protected readonly published = signal<PhaseDetail | null>(null);

  protected readonly statusLabel = PHASE_STATUS_LABEL;

  /** @BR-f06a-phat-hanh-vong-doi-014: ngày bắt đầu sau hôm nay (theo server, giờ Việt Nam). */
  private readonly future = computed(() => {
    const c = this.check();
    return c !== null && c.startDate > c.today;
  });

  protected readonly isDraft = computed(() => this.check()?.status === 'Draft');

  // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-014: lựa chọn theo ngày bắt đầu
  protected readonly modes = computed<ModeOption[]>(() => {
    const c = this.check();
    if (!c) return [];
    const now: ModeOption = {
      key: 'ngay',
      title: 'Phát hành ngay',
      description: this.future()
        ? `Học viên thấy ${c.phaseName} từ hôm nay; ngày bắt đầu đổi thành ${formatDateOnly(c.today)}.`
        : `Học viên thấy ${c.phaseName} từ hôm nay.`,
    };
    const scheduled: ModeOption = {
      key: 'hen',
      title: `Đặt ngày bắt đầu ${formatDateOnly(c.startDate)}`,
      description: `Trạng thái Đã lên lịch. Tự chạy lúc 00:00 giờ Việt Nam ngày ${formatDayMonth(c.startDate)}.`,
    };
    const draft: ModeOption = { key: 'nhap', title: 'Giữ ở dạng nháp', description: 'Chưa phát hành, học viên chưa thấy.' };
    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-T4): chương trình còn phase Đang chạy → ẩn "Phát hành ngay" ở mọi ngày bắt đầu
    const options = this.future() ? [now, scheduled, draft] : [now, draft];
    return c.programHasRunning ? options.filter((m) => m.key !== 'ngay') : options;
  });

  protected readonly cta = computed(() => CTA[this.mode()]);

  // @BR-f06a-phat-hanh-vong-doi-003…006: còn dòng chặn thì không phát hành; "Lưu nháp" luôn bấm được
  protected readonly canSubmit = computed(() => !this.busy() && (this.mode() === 'nhap' || (this.check()?.canPublish ?? false)));

  /** Khung điện thoại theo lựa chọn: "Phát hành ngay" với ngày bắt đầu sau hôm nay → bản xem trước bắt đầu hôm nay (PO chốt 2026-12-05). */
  protected readonly preview = computed(() => {
    const c = this.check();
    if (!c) return null;
    return this.mode() === 'ngay' && c.previewToday ? c.previewToday : c.preview;
  });

  protected readonly previewDate = computed(() => {
    const p = this.preview();
    return p ? `${weekdayName(p.date)}, ${formatDayMonth(p.date)}` : '';
  });

  protected readonly previewTitle = computed(() => {
    const c = this.check();
    const p = this.preview();
    if (!c || !p) return '';
    // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-006 (PO ủy quyền 2026-12-15): ngày bắt đầu đã qua → phase giữ
    // ngày bắt đầu, học viên vào thẳng tuần đang chạy (tuần n = 7 ngày từ start + 7(n-1)); đã qua cả ngày kết thúc dự kiến → nêu ngày đó
    if (c.startDate < c.today) {
      const started = `${c.phaseName} đã bắt đầu ${formatDayMonth(c.startDate)}`;
      if (c.today > c.endDate) return `${started}, đã qua ngày kết thúc dự kiến ${formatDayMonth(c.endDate)}`;
      const week = Math.floor(daysBetween(c.startDate, c.today) / 7) + 1;
      return `${started}, đang tuần ${week}/${c.weeks}`;
    }
    return p.date === c.today ? `${c.phaseName} bắt đầu hôm nay` : `${c.phaseName} bắt đầu ${formatDayMonth(p.date)}`;
  });

  /** PO chốt 05/12: ngày xem trước khác hôm nay → "Buổi ngày đầu" (hôm nay giữ "Buổi hôm nay" như prototype). */
  protected readonly previewLabel = computed(() => {
    const c = this.check();
    const p = this.preview();
    return c && p && p.date !== c.today ? 'Buổi ngày đầu' : 'Buổi hôm nay';
  });

  protected readonly previewCount = computed(() => {
    const s = this.preview()?.session;
    if (!s) return '';
    return s.durationMinutes ? `${s.exerciseCount} bài, khoảng ${s.durationMinutes} phút` : `${s.exerciseCount} bài`;
  });

  ngOnInit(): void {
    void this.load();
    void this.loadStudent();
  }

  /** Mở màn và "Tải lại" sau 409: lấy kiểm tra mới, bỏ câu báo cũ. */
  protected async load(): Promise<void> {
    this.error.set(null);
    this.done.set(null);
    await this.refresh();
  }

  protected pick(mode: PublishMode): void {
    this.mode.set(mode);
    this.done.set(null);
  }

  protected async submit(): Promise<void> {
    const c = this.check();
    if (!c || !this.canSubmit()) return;
    this.error.set(null);
    this.done.set(null);
    // Phase đã lưu ở màn Soạn — "Giữ ở dạng nháp" không gọi server
    if (this.mode() === 'nhap') {
      this.done.set(`Đã lưu nháp ${c.phaseName}.`);
      return;
    }
    this.busy.set(true);
    try {
      const p = await firstValueFrom(this.plans.publishPhase(c.phaseId, { version: c.version, startToday: this.mode() === 'ngay' }));
      this.published.set(p);
      // Thông báo theo trạng thái server trả (BR-f06a-phat-hanh-vong-doi-012…014)
      this.done.set(p.status === 'Running'
        ? `Đã phát hành ${p.name}.`
        : `Đã lên lịch ${p.name}, bắt đầu ${formatDateOnly(p.startDate)}.`);
    } catch (error) {
      this.error.set(toPublishError(error));
      await this.refresh();
    } finally {
      this.busy.set(false);
    }
  }

  private async refresh(): Promise<void> {
    try {
      this.check.set(await firstValueFrom(this.plans.publishCheck(this.phaseId())));
      this.loadFailed.set(false);
      // Mặc định như prototype: hẹn ngày khi ngày bắt đầu sau hôm nay, ngược lại phát hành ngay — hoặc lựa chọn đầu tiên còn lại khi
      // "Phát hành ngay" bị ẩn (OQ-T4 → "Giữ ở dạng nháp")
      if (!this.modes().some((m) => m.key === this.mode())) this.mode.set(this.future() ? 'hen' : (this.modes()[0]?.key ?? 'nhap'));
    } catch {
      this.loadFailed.set(true);
    }
  }

  private async loadStudent(): Promise<void> {
    try {
      this.student.set(await firstValueFrom(this.students.get(this.id())));
    } catch {
      // Không có tên vẫn phát hành được.
    }
  }
}
