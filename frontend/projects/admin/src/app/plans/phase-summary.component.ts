import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { problemCode, problemTitle } from '../exercises/exercises.api';
import { formatDayMonth } from './plan.models';
import {
  PhaseSummaryView, RESULT_LABEL, VERDICT_LABEL, conclusionEditText, historyText, nextPhaseText, resultEnd, resultStart, resultTarget, summaryBadge, summaryLead,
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
  }

  protected async confirm(): Promise<void> {
    const s = this.summary();
    if (!s || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.done.set(null);
    try {
      this.done.set(await this.run(this.action(), s));
      await this.load();
    } catch (error) {
      this.error.set(problemTitle(error, 'Không lưu được thao tác. Vui lòng thử lại.'));
      if (problemCode(error) === 'phase.version_conflict') await this.load(false);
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

  /** Thực hiện lựa chọn đang chọn; trả câu báo thành công (prototype `doneText`). */
  private async run(_action: PhaseAction, s: PhaseSummaryView): Promise<string> {
    return this.end(s);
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

  // @BR-f10-chuyen-phase-001: phase Đang chạy hoặc Tạm dừng kết thúc được
  private optionsFor(s: PhaseSummaryView): ActionOption[] {
    return [this.endOption(s)];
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
