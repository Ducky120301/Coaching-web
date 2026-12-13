import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { problemCode, problemTitle } from '../exercises/exercises.api';
import { formatDayMonth } from './plan.models';
import {
  PhaseSummaryView, RESULT_LABEL, ResumePreview, ShiftPreview, VERDICT_LABEL, conclusionEditText, historyText, nextPhaseText, resultEnd, resultStart, resultTarget,
  shiftText, summaryBadge, summaryLead,
} from './phase-summary.models';
import { PlansApi } from './plans.api';

/** Lựa chọn "Xử lý phase" — khoá như `action` của prototype AdChuyenPhase (ket | gia | dung); `tiep` (tiếp tục phase Tạm dừng) *(suy ra)*. */
export type PhaseAction = 'ket' | 'gia' | 'dung' | 'tiep';

interface ActionOption {
  key: PhaseAction;
  title: string;
  description: string;
}

/**
 * @ADR-f10-chuyen-phase-006 (tech-design §3 UI): màn AD07 "Tổng kết và chuyển phase" — prototype AdChuyenPhase. Phase sống: kết quả so với chỉ tiêu, kết luận,
 * lý do và mục tiêu phase tiếp theo, phase kế tiếp, xử lý phase, lịch sử. Phase Đã kết thúc: kết quả, kết luận (sửa được), lịch sử. Mọi kiểm tra ở server;
 * câu báo lỗi hiện nguyên văn.
 */
@Component({
  selector: 'app-phase-summary',
  imports: [RouterLink],
  templateUrl: './phase-summary.component.html',
  styleUrl: './phase-summary.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseSummaryComponent implements OnInit {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();
  /** Route param `:phaseId`. */
  readonly phaseId = input.required<string>();

  private readonly plans = inject(PlansApi);

  protected readonly summary = signal<PhaseSummaryView | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly conclusion = signal('');
  protected readonly nextNote = signal('');
  protected readonly action = signal<PhaseAction>('ket');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly done = signal<string | null>(null);
  // @BR-f10-chuyen-phase-009: số tuần gia hạn (mặc định 1 như prototype "Gia hạn thêm 1 tuần")
  protected readonly extendWeeks = signal(1);
  // @BR-f10-chuyen-phase-029: lý do tuỳ chọn của tạm dừng / tiếp tục / gia hạn
  protected readonly reason = signal('');
  protected readonly extendPreview = signal<ShiftPreview | null>(null);
  protected readonly resumePreview = signal<ResumePreview | null>(null);
  // @BR-f10-chuyen-phase-019: coach đã xem lịch sau khi lùi
  protected readonly scheduleConfirmed = signal(false);
  protected readonly day = formatDayMonth;
  /** @BR-f10-chuyen-phase-009: 1 … (52 − số tuần hiện tại). */
  protected readonly weekChoices = computed(() => Array.from({ length: Math.max(0, 52 - (this.summary()?.weeks ?? 52)) }, (_, i) => i + 1));

  protected readonly resultLabel = RESULT_LABEL;
  protected readonly verdictLabel = VERDICT_LABEL;
  protected readonly resultTarget = resultTarget;
  protected readonly resultStart = resultStart;
  protected readonly resultEnd = resultEnd;
  protected readonly nextPhaseText = nextPhaseText;
  protected readonly editInfo = computed(() => conclusionEditText(this.summary()?.conclusion ?? null));

  /** @ADR-f10-chuyen-phase-001: phase sống (Đang chạy / Tạm dừng) mới có khối "Xử lý phase". */
  protected readonly live = computed(() => {
    const status = this.summary()?.status;
    return status === 'Running' || status === 'Paused';
  });
  protected readonly ended = computed(() => this.summary()?.status === 'Ended');
  protected readonly lead = computed(() => {
    const s = this.summary();
    return s ? summaryLead(s) : '';
  });
  protected readonly badge = computed(() => {
    const s = this.summary();
    return s ? summaryBadge(s) : null;
  });
  /** Prototype liệt kê mới → cũ. */
  protected readonly history = computed(() => [...(this.summary()?.history ?? [])].reverse().map(historyText));
  protected readonly options = computed<ActionOption[]>(() => {
    const s = this.summary();
    return s ? this.optionsFor(s) : [];
  });
  protected readonly cta = computed(() => {
    const s = this.summary();
    return s ? this.ctaFor(this.action(), s) : '';
  });

  ngOnInit(): void {
    void this.load();
  }

  /** `resetInput`: nạp lại ô kết luận / mục tiêu từ server (lần đầu và sau khi lưu thành công); khi xung đột phiên bản chỉ làm mới `version`, giữ chữ coach đã gõ. */
  protected async load(resetInput = true): Promise<void> {
    try {
      const s = await firstValueFrom(this.plans.phaseSummary(this.phaseId()));
      this.summary.set(s);
      if (resetInput) {
        this.conclusion.set(s.conclusion?.conclusion ?? '');
        this.nextNote.set(s.nextPhaseNote ?? '');
      }
      if (!this.options().some((o) => o.key === this.action())) this.action.set('ket');
      this.loadFailed.set(false);
    } catch {
      this.loadFailed.set(true);
    }
  }

  protected pick(key: PhaseAction): void {
    this.action.set(key);
    this.done.set(null);
    this.error.set(null);
    this.reason.set('');
    this.scheduleConfirmed.set(false);
    if (key === 'gia') void this.loadExtendPreview();
    if (key === 'tiep') void this.loadResumePreview();
  }

  protected setWeeks(weeks: number): void {
    this.extendWeeks.set(weeks);
    void this.loadExtendPreview();
  }

  protected async confirm(): Promise<void> {
    const s = this.summary();
    if (!s || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.done.set(null);
    try {
      this.done.set(await this.run(this.action(), s));
      this.scheduleConfirmed.set(false);
      this.reason.set('');
      await this.load();
      if (this.action() === 'gia') await this.loadExtendPreview();
    } catch (error) {
      this.error.set(problemTitle(error, 'Không lưu được thao tác. Vui lòng thử lại.'));
      const code = problemCode(error);
      if (code === 'phase.version_conflict') await this.load(false);
      // NFR-f10-chuyen-phase-003: đề xuất đã cũ / chưa xác nhận → xem đề xuất mới (câu báo của server giữ nguyên)
      if (code === 'phase.shift_stale' || code === 'phase.shift_confirmation_required') {
        if (this.action() === 'gia') await this.loadExtendPreview();
        if (this.action() === 'tiep') await this.loadResumePreview();
      }
    } finally {
      this.busy.set(false);
    }
  }

  // @BR-f10-chuyen-phase-006: sửa / bổ sung kết luận phase đã kết thúc (*suy ra* — prototype chỉ có ô kết luận)
  protected async saveConclusion(): Promise<void> {
    const s = this.summary();
    if (!s || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.done.set(null);
    try {
      await firstValueFrom(this.plans.reviseConclusion(s.id, { conclusion: this.conclusion().trim() }));
      this.done.set('Đã lưu kết luận.');
      await this.load();
    } catch (error) {
      this.error.set(problemTitle(error, 'Không lưu được kết luận. Vui lòng thử lại.'));
    } finally {
      this.busy.set(false);
    }
  }

  /** Thực hiện lựa chọn đang chọn; trả câu báo thành công (prototype `doneText`; tiếp tục *(suy ra)*). */
  private async run(action: PhaseAction, s: PhaseSummaryView): Promise<string> {
    switch (action) {
      case 'gia':
        return this.extend(s);
      case 'dung':
        return this.pause(s);
      case 'tiep':
        return this.resume(s);
      default:
        return this.end(s);
    }
  }

  // @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-012: gửi lại đúng đề xuất lùi coach đang thấy (server tính lại — NFR-f10-chuyen-phase-003)
  private async extend(s: PhaseSummaryView): Promise<string> {
    const shifts = (this.extendPreview()?.shifts ?? []).map((x) => ({ phaseId: x.phaseId, newStart: x.newStart }));
    const phase = await firstValueFrom(this.plans.extendPhase(s.id, {
      version: s.version, weeks: this.extendWeeks(), reason: this.reason().trim() || null, shifts,
    }));
    return `Đã gia hạn ${s.name} đến ${formatDayMonth(phase.endDate)}.`;
  }

  // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015
  private async pause(s: PhaseSummaryView): Promise<string> {
    await firstValueFrom(this.plans.pausePhase(s.id, { version: s.version, reason: this.reason().trim() || null }));
    return `Đã tạm dừng ${s.name}.`;
  }

  // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-024
  private async resume(s: PhaseSummaryView): Promise<string> {
    const shifts = (this.resumePreview()?.shifts ?? []).map((x) => ({ phaseId: x.phaseId, newStart: x.newStart }));
    const phase = await firstValueFrom(this.plans.resumePhase(s.id, {
      version: s.version, scheduleConfirmed: this.scheduleConfirmed(), reason: this.reason().trim() || null, shifts,
    }));
    return `Đã tiếp tục ${s.name}, kết thúc ${formatDayMonth(phase.endDate)}.`;
  }

  // @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012: ngày kết thúc mới + đề xuất lùi (server tính)
  private async loadExtendPreview(): Promise<void> {
    const s = this.summary();
    if (!s) return;
    const weeks = this.extendWeeks();
    this.extendPreview.set(null);
    try {
      const preview = await firstValueFrom(this.plans.extendPreview(s.id, weeks));
      // bỏ qua phản hồi đến muộn của số tuần đã đổi
      if (this.extendWeeks() === weeks) this.extendPreview.set(preview);
    } catch (error) {
      this.error.set(problemTitle(error, 'Không xem trước được gia hạn. Vui lòng thử lại.'));
    }
  }

  // @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-024: lịch sau khi lùi + đề xuất lùi
  private async loadResumePreview(): Promise<void> {
    const s = this.summary();
    if (!s) return;
    this.resumePreview.set(null);
    // @NFR-f10-chuyen-phase-003: đề xuất mới → coach phải xác nhận lại lịch
    this.scheduleConfirmed.set(false);
    try {
      this.resumePreview.set(await firstValueFrom(this.plans.resumePreview(s.id)));
    } catch (error) {
      this.error.set(problemTitle(error, 'Không xem trước được lịch. Vui lòng thử lại.'));
    }
  }

  // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007: kết luận bắt buộc (server kiểm), lý do / mục tiêu tuỳ chọn; nextStart null = hôm nay (F06a)
  private async end(s: PhaseSummaryView): Promise<string> {
    const result = await firstValueFrom(this.plans.endPhase(s.id, {
      version: s.version,
      nextStart: null,
      reason: null,
      conclusion: this.conclusion().trim(),
      nextPhaseNote: this.nextNote().trim() || null,
    }));
    const endedOn = result.phase.endedOn ?? s.today;
    const n = result.next;
    // @BR-f06a-phat-hanh-vong-doi-026: server giữ ngày hẹn khi bắt đầu hôm nay sẽ trùng phase sau nữa — nêu đúng ngày hẹn và phase bị trùng
    if (n?.keptScheduledStart) {
      return `Đã lưu tổng kết. ${s.name} kết thúc ${formatDayMonth(endedOn)}. ${n.phaseName} đang chạy từ ngày hẹn ${formatDayMonth(n.startDate)} vì bắt đầu hôm nay sẽ trùng ngày với ${n.overlapsPhaseName}.`;
    }
    const next = n ? `, ${n.phaseName} chạy từ ${formatDayMonth(n.startDate)}` : '';
    return `Đã lưu tổng kết. ${s.name} kết thúc ${formatDayMonth(endedOn)}${next}.`;
  }

  // @BR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-018: Đang chạy → kết thúc / gia hạn / tạm dừng
  // (prototype); Tạm dừng → kết thúc / tiếp tục *(suy ra)*
  private optionsFor(s: PhaseSummaryView): ActionOption[] {
    return s.status === 'Paused'
      ? [this.endOption(s), this.resumeOption(s)]
      : [this.endOption(s), this.extendOption(s), this.pauseOption()];
  }

  /** Prototype: "Gia hạn thêm 1 tuần" / "Kết thúc 03/12. Phase 3 dời sang 04/12." — trước khi có xem trước: ngày kết thúc theo số tuần. */
  private extendOption(s: PhaseSummaryView): ActionOption {
    const weeks = this.extendWeeks();
    const preview = this.extendPreview();
    const description = preview
      ? `Kết thúc ${formatDayMonth(preview.newEndDate)}.${shiftText(preview.shifts)}`
      : 'Đang tính ngày kết thúc…';
    return { key: 'gia', title: `Gia hạn thêm ${weeks} tuần`, description };
  }

  /** Nguyên văn prototype. */
  private pauseOption(): ActionOption {
    return { key: 'dung', title: 'Tạm dừng', description: 'Giữ lịch còn lại, coach xác nhận lịch khi tiếp tục.' };
  }

  /** *(suy ra)*: "Tiếp tục hôm nay dd/MM" / "Dừng N ngày. Kết thúc dd/MM, còn K buổi." + phase bị lùi. */
  private resumeOption(s: PhaseSummaryView): ActionOption {
    const preview = this.resumePreview();
    const description = preview
      ? `Dừng ${preview.pausedDays} ngày. Kết thúc ${formatDayMonth(preview.newEndDate)}, còn ${preview.remainingSessions.length} buổi.${shiftText(preview.shifts)}`
      : 'Xem lịch sau khi lùi rồi xác nhận.';
    return { key: 'tiep', title: `Tiếp tục hôm nay ${formatDayMonth(s.today)}`, description };
  }

  /** Prototype: "Kết thúc đúng hạn 26/11" / "Phase 3 tự chạy từ 27/11."; kết thúc sớm / muộn, phase kế tiếp nháp hoặc không có *(suy ra)*. */
  private endOption(s: PhaseSummaryView): ActionOption {
    const title = s.today === s.endDate ? `Kết thúc đúng hạn ${formatDayMonth(s.endDate)}` : `Kết thúc hôm nay ${formatDayMonth(s.today)}`;
    const n = s.nextPhase;
    const description = !n
      ? 'Chưa có phase kế tiếp.'
      : n.status === 'Scheduled'
        ? `${n.name} tự chạy từ ${formatDayMonth(n.startDate > s.today ? n.startDate : s.today)}.`
        : `${n.name} còn là nháp, chưa tự chạy.`;
    return { key: 'ket', title, description };
  }

  /** Nguyên văn prototype: "Lưu tổng kết và kết thúc phase", "Gia hạn {phase}", "Tạm dừng {phase}"; "Tiếp tục {phase}" *(suy ra)*. */
  private ctaFor(action: PhaseAction, s: PhaseSummaryView): string {
    switch (action) {
      case 'gia':
        return `Gia hạn ${s.name}`;
      case 'dung':
        return `Tạm dừng ${s.name}`;
      case 'tiep':
        return `Tiếp tục ${s.name}`;
      default:
        return 'Lưu tổng kết và kết thúc phase';
    }
  }
}
