import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DomSanitizer } from '@angular/platform-browser';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ICONS, StatusBadgeComponent, formatVnDate, initialsOf } from '@coaching/shared';
import { BehaviorSubject, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged, map, merge, of, switchMap, tap } from 'rxjs';
import { DashboardApi } from './dashboard.api';
import { DashboardGroupsStore } from './dashboard-groups.store';
import {
  Dashboard, DashboardGroupKey, DashboardPhaseFilter, DashboardRow, DashboardStatusFilter, PHASE_FILTERS, STATUS_FILTERS, STATUS_LABEL, STATUS_TONE,
  activityText, asGroup, dotColor, positionText, rowAction, tasksText,
} from './dashboard.models';

/**
 * AD02 Dashboard — trang đích của coach (@ADR-f02-ho-so-hoc-vien-008), nguyên văn page Admin-Dashboard của prototype.
 * @ADR-f08-dashboard-tien-do-006: ghép câu từ mã việc. Nhóm việc chọn ở rail (`?nhom=`), số đếm đưa lên rail qua DashboardGroupsStore.
 */
@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, StatusBadgeComponent],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardComponent {
  private readonly api = inject(DashboardApi);
  private readonly store = inject(DashboardGroupsStore);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly typed$ = new Subject<string>();
  private readonly filters$ = new BehaviorSubject<{ status: DashboardStatusFilter; phase: DashboardPhaseFilter }>({ status: 'all', phase: 'all' });

  protected readonly plusIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.plus);
  protected readonly searchIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.search);
  protected readonly statusFilters = STATUS_FILTERS;
  protected readonly phaseFilters = PHASE_FILTERS;
  protected readonly statusLabel = STATUS_LABEL;
  protected readonly statusTone = STATUS_TONE;
  protected readonly initials = initialsOf;
  protected readonly position = positionText;
  protected readonly tasks = tasksText;
  protected readonly dot = dotColor;
  protected readonly action = rowAction;

  protected readonly data = signal<Dashboard | null>(null);
  protected readonly failed = signal(false);
  protected readonly query = signal('');
  protected readonly group = signal<DashboardGroupKey>('all');
  protected readonly today = computed(() => {
    const today = this.data()?.today;
    return formatVnDate(today ? new Date(`${today}T00:00:00`) : new Date(), true);
  });

  constructor() {
    const query$ = merge(of(''), this.typed$.pipe(debounceTime(250))).pipe(
      map((q) => q.trim()),
      distinctUntilChanged(),
      tap((q) => this.query.set(q)),
    );
    const group$ = inject(ActivatedRoute).queryParamMap.pipe(
      map((params) => asGroup(params.get('nhom'))),
      distinctUntilChanged(),
      tap((g) => this.group.set(g)),
    );
    combineLatest([query$, this.filters$, group$])
      .pipe(
        switchMap(([q, filters, group]) => this.api.get({ q, ...filters, group }).pipe(catchError(() => of(null)))),
        takeUntilDestroyed(),
      )
      .subscribe((data) => {
        this.data.set(data);
        this.failed.set(data === null);
        if (data) this.store.groups.set(data.groups);
      });
  }

  protected onSearch(value: string): void {
    this.typed$.next(value);
  }

  protected onStatus(value: string): void {
    this.filters$.next({ ...this.filters$.value, status: value as DashboardStatusFilter });
  }

  protected onPhase(value: string): void {
    this.filters$.next({ ...this.filters$.value, phase: value as DashboardPhaseFilter });
  }

  protected last(row: DashboardRow): string {
    return activityText(row.lastActivity, this.data()!.today);
  }
}
