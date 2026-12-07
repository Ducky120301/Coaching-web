import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { formatVnDayTime } from './format';
import { activityText } from './progress-format';
import { Activity } from './student.models';
import { StudentsApi } from './students.api';

/** Khối "Hoạt động gần đây" của tab Tổng quan — nguyên văn section h-tl của prototype AdHoSo (@BR-f08-dashboard-tien-do-028). */
@Component({
  selector: 'app-student-activities',
  template: `
    <section aria-labelledby="h-tl">
      <h2 id="h-tl">Hoạt động gần đây</h2>
      @if (items(); as list) {
        @if (list.length > 0) {
          <ol>
            @for (a of list; track $index) {
              <li><span class="time">{{ time(a.at) }}</span><span class="text">{{ text(a) }}</span></li>
            }
          </ol>
        } @else {
          <p class="empty">Chưa có hoạt động</p>
        }
      } @else if (failed()) {
        <p class="empty">Không tải được hoạt động gần đây. <button type="button" class="link-btn" (click)="load()">Thử lại</button></p>
      }
    </section>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    section { display: flex; flex-direction: column; gap: 10px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
    ol { margin: 0; padding: 0 0 0 18px; border-left: 2px solid var(--soft); list-style: none; display: flex; flex-direction: column; gap: 12px; }
    li { display: flex; flex-wrap: wrap; gap: 4px 12px; font-size: 14px; }
    .time { width: 110px; color: var(--muted); }
    .text { flex: 1; min-width: 220px; }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
    .link-btn { border: 0; background: transparent; padding: 0; color: var(--primary); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer;
      text-decoration: underline; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StudentActivitiesComponent implements OnInit {
  readonly studentId = input.required<string>();

  private readonly api = inject(StudentsApi);

  protected readonly items = signal<Activity[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly time = formatVnDayTime;
  protected readonly text = activityText;

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    try {
      this.items.set(await firstValueFrom(this.api.activities(this.studentId())));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }
}
