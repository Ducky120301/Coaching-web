import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { AuthService, ICONS, UserMenuComponent } from '@coaching/shared';
import { filter, map } from 'rxjs';

interface NavItem {
  path: string;
  label: string;
  icon: SafeHtml;
  /** Route khác cũng đánh dấu mục này (vd. /nhat-ky thuộc "Lịch tập", /review thuộc "Tiến độ"). */
  also?: string[];
}

/**
 * @ADR-f11-hom-nay-lich-dinh-duong-009: shell web học viên — prototype HvHomNay (rail ≥ 880px, tab bar < 880px). 5 mục theo thứ tự prototype
 * (Hôm nay, Lịch tập, Tiến độ — F09, Dinh dưỡng, Thuật ngữ). Rail có nút "Check-in hôm nay" (F12). Tab bar 6 cột: 5 mục + menu người dùng
 * (prototype 5 cột không có menu người dùng — tech-design F09 OQ-03 *(suy ra)*).
 */
@Component({
  selector: 'app-client-shell',
  imports: [RouterOutlet, RouterLink, UserMenuComponent],
  template: `
    <div class="root">
      <aside class="rail">
        <p class="sig">duobexiuuu</p>
        <nav aria-label="Điều hướng chính">
          @for (item of items; track item.path) {
            <a [routerLink]="item.path" [attr.aria-current]="active(item) ? 'page' : null">
              <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                   stroke-linecap="round" stroke-linejoin="round" [innerHTML]="item.icon"></svg>{{ item.label }}</a>
          }
        </nav>
        <!-- @ADR-f12-nhat-ky-checkin-009: nút "Check-in hôm nay" giữa nav và khối người dùng (prototype, chỉ rail) -->
        <a class="checkin-cta" routerLink="/check-in">Check-in hôm nay</a>
        <div class="user-block">
          <dbx-user-menu [name]="auth.user()?.fullName ?? ''" roleLabel="Học viên" />
        </div>
      </aside>
      <main><router-outlet /></main>
      <nav class="tabbar" aria-label="Điều hướng chính">
        @for (item of items; track item.path) {
          <a [routerLink]="item.path" [attr.aria-current]="active(item) ? 'page' : null">
            <svg aria-hidden="true" width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="item.icon"></svg>{{ item.label }}</a>
        }
        <dbx-user-menu class="tab-user" [name]="auth.user()?.fullName ?? ''" roleLabel="Học viên" variant="tab" />
      </nav>
    </div>
  `,
  styles: `
    .root { min-height: 100vh; box-sizing: border-box; background: var(--bg); color: var(--ink); font-family: var(--font-body);
      display: flex; flex-direction: column; }
    .rail { display: none; }
    main { flex: 1; min-width: 0; width: 100%; max-width: 1160px; box-sizing: border-box; display: flex; flex-direction: column;
      gap: 20px; padding: 16px 20px 24px; }
    /* <router-outlet> (cao 0) là con đầu của main: là flex item thì gap 20px chèn trước trang, đẩy trang xuống 20px so với prototype.
       Ẩn nó khỏi bố cục; gap vẫn giữ cho các trang :host { display: contents } (Hôm nay, Lịch tập) dùng làm khoảng cách giữa khối. */
    main > router-outlet { display: none; }
    .tabbar { position: sticky; bottom: 0; margin-top: auto; border-top: 1px solid var(--line); background: var(--chrome);
      display: grid; grid-template-columns: repeat(6, minmax(max-content, 1fr)); padding: 6px 4px 14px; z-index: 2; }
    /* 6 cột (thêm menu người dùng) hẹp hơn 5 cột prototype: ở 390px "Dinh dưỡng" (~66px) > cột 1fr (~64px) sẽ xuống dòng làm tab bar
       cao 93px thay vì 78px. Cột tối thiểu max-content + nhãn một dòng giữ đúng chiều cao prototype, không đổi cỡ chữ. */
    .tabbar a { text-decoration: none; display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 8px 0;
      font-size: 12px; color: var(--muted); white-space: nowrap; }
    .tabbar a[aria-current='page'] { color: var(--primary); font-weight: 600; }
    @media (min-width: 880px) {
      .root { flex-direction: row; }
      .rail { flex: 0 0 240px; box-sizing: border-box; background: var(--chrome); border-right: 1px solid var(--line);
        padding: 28px 16px; display: flex; flex-direction: column; gap: 28px;
        /* Yêu cầu PO 2026-12-23: rail đứng yên khi trang cuộn (nút Đăng xuất luôn thấy); rail cao hơn màn hình thì cuộn riêng */
        position: sticky; top: 0; align-self: flex-start; height: 100vh; overflow-y: hidden; }
      /* Menu dài hơn màn hình thì chỉ menu cuộn — khối người dùng (Đăng xuất) luôn ghim ở đáy rail */
      .rail nav { flex: 0 1 auto; min-height: 0; overflow-y: auto; }
      .tabbar { display: none; }
      main { padding: 40px 48px 56px; }
    }
    .sig { margin: 0 8px; font-family: var(--font-sig); font-size: 34px; color: var(--sig); line-height: 1; }
    .rail nav { display: flex; flex-direction: column; gap: 4px; }
    .rail nav a { text-decoration: none; display: flex; align-items: center; gap: 12px; padding: 12px; border-radius: 12px; font-size: 15px; }
    .rail nav a[aria-current='page'] { font-weight: 600; }
    .checkin-cta { display: flex; align-items: center; justify-content: center; height: 44px; border-radius: 999px; background: var(--primary);
      color: var(--onPrimary); text-decoration: none; font-weight: 600; font-size: 14px; }
    .user-block { margin-top: auto; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClientShellComponent {
  protected readonly auth = inject(AuthService);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly icon = (svg: string) => this.sanitizer.bypassSecurityTrustHtml(svg);
  private readonly router = inject(Router);
  private readonly url = toSignal(
    this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map((e) => e.urlAfterRedirects)),
    { initialValue: this.router.url },
  );

  // @ADR-f11-hom-nay-lich-dinh-duong-009: route tiếng Việt (ADR-f01-p1-tai-khoan-hoc-vien-010)
  protected readonly items: NavItem[] = [
    // @ADR-f12-nhat-ky-checkin-009: prototype HvCheckIn đánh dấu "Hôm nay" (S.side.homnay) ở màn check-in
    { path: '/hom-nay', label: 'Hôm nay', icon: this.icon(ICONS.today), also: ['/check-in'] },
    // @ADR-f12-nhat-ky-checkin-009: prototype HvNhatKy đánh dấu "Lịch tập" (S.side.lich) khi ghi nhật ký buổi
    { path: '/lich-tap', label: 'Lịch tập', icon: this.icon(ICONS.calendar), also: ['/nhat-ky/'] },
    // @ADR-f09-review-tuan-012: prototype HvReview đánh dấu "Tiến độ" (S.side.tiendo) khi xem/nộp review tuần
    { path: '/tien-do', label: 'Tiến độ', icon: this.icon(ICONS.trend), also: ['/review/'] },
    { path: '/dinh-duong', label: 'Dinh dưỡng', icon: this.icon(ICONS.bowl) },
    { path: '/thuat-ngu', label: 'Thuật ngữ', icon: this.icon(ICONS.book) },
  ];

  /**
   * Mục đang mở theo URL (thay RouterLinkActive — directive đó gỡ aria-current tự đặt nên không gộp được route phụ `also`).
   * @ADR-f12-nhat-ky-checkin-009
   */
  protected active(item: NavItem): boolean {
    const path = this.url().split(/[?#]/)[0];
    return path === item.path || path.startsWith(`${item.path}/`) || (item.also?.some((p) => path.startsWith(p)) ?? false);
  }
}
