import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { DomSanitizer } from '@angular/platform-browser';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService, ICONS, UserMenuComponent, initialsOf } from '@coaching/shared';
import { catchError, debounceTime, distinctUntilChanged, filter, map, merge, of, startWith, switchMap } from 'rxjs';
import { DashboardGroupsStore } from '../dashboard/dashboard-groups.store';
import { GROUPS, asGroup } from '../dashboard/dashboard.models';
import { PlansApi } from '../plans/plans.api';
import { StudentsApi } from '../students/students.api';
import { viewedPhaseId, viewedSection, viewedStudentId } from './viewed-student';

/** Gom các lần kích hoạt tải số đếm sát nhau (lệnh ghi + điều hướng sau đó) thành một lần gọi /api/admin/dashboard. */
const RAIL_REFRESH_DEBOUNCE_MS = 150;

interface CoachProfile { id: string; displayName: string; email: string; }

@Component({
  selector: 'app-admin-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, UserMenuComponent],
  template: `
    <div class="root">
      <aside class="rail">
        <div class="brand">
          <p class="sig">duobexiuuu</p>
          <p class="area muted">Khu vực coach</p>
        </div>
        <nav aria-label="Admin">
          <a routerLink="/dashboard" routerLinkActive ariaCurrentWhenActive="page">
            <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="homeIcon"></svg>Dashboard</a>
          <!-- Nhóm việc — nguyên văn subnav của prototype Admin-Dashboard (@BR-f08-dashboard-tien-do-014); @BR-f14-chinh-hanh-vi-nho-015 luôn hiện -->
          <div class="subnav">
            @for (g of groupList; track g.key) {
              <a class="sub" routerLink="/dashboard" [queryParams]="g.key === 'all' ? {} : { nhom: g.key }"
                 [attr.aria-current]="currentGroup() === g.key ? 'page' : null">{{ g.label }}@if (countOf(g.key); as c) {<span class="cnt" [class.hot]="g.key === 'review'">{{ c.count }}</span>}</a>
            }
          </div>
          @if (viewed(); as v) {
            <!-- Khối "Đang xem học viên" — prototype AdSoanGiaoAn; F05a chỉ có Hồ sơ + Giáo án -->
            <div class="viewing">
              <div class="who">
                <span aria-hidden="true" class="ava">{{ initials(v.name) }}</span>
                <span class="who-text"><span class="cap">Đang xem học viên</span><span class="name">{{ v.name }}</span></span>
              </div>
              <a class="sub" [routerLink]="['/hoc-vien', v.id]" routerLinkActive [routerLinkActiveOptions]="{ exact: true }"
                 ariaCurrentWhenActive="page">Hồ sơ</a>
              <!-- F09 @ADR-f09-review-tuan-012: thứ tự prototype Admin-Review — Hồ sơ, Review tuần, Giáo án -->
              <a class="sub" [routerLink]="['/hoc-vien', v.id, 'review']" [attr.aria-current]="section() === 'review' ? 'page' : null">Review tuần</a>
              <a class="sub" [routerLink]="['/hoc-vien', v.id, 'giao-an']" [attr.aria-current]="section() === 'giao-an' ? 'page' : null">Giáo án</a>
              <!-- @ADR-f10-chuyen-phase-006: mục prototype AdChuyenPhase — trỏ tới phase sống (Đang chạy / Tạm dừng); không có → ẩn -->
              @if (livePhaseId(); as phaseId) {
                <a class="sub" [routerLink]="['/hoc-vien', v.id, 'giao-an', phaseId, 'tong-ket']"
                   [attr.aria-current]="section() === 'tong-ket' && urlPhaseId() === phaseId ? 'page' : null">Tổng kết và chuyển phase</a>
              }
            </div>
          }
          <a routerLink="/hoc-vien/moi" routerLinkActive ariaCurrentWhenActive="page">
            <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="userPlusIcon"></svg>Tạo hồ sơ học viên</a>
          <a routerLink="/thu-vien/bai-tap" routerLinkActive ariaCurrentWhenActive="page">
            <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="dumbbellIcon"></svg>Thư viện bài tập</a>
          <a routerLink="/thu-vien/thuc-pham" routerLinkActive ariaCurrentWhenActive="page">
            <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" stroke-linejoin="round" [innerHTML]="bowlIcon"></svg>Thư viện thực phẩm</a>
        </nav>
        <div class="user-block">
          <dbx-user-menu [name]="coachName() ?? auth.user()?.fullName ?? ''" roleLabel="Quản trị viên" />
        </div>
      </aside>
      <main><router-outlet /></main>
    </div>
  `,
  styles: `
    .root { min-height: 100vh; box-sizing: border-box; background: var(--bg); color: var(--ink); font-family: var(--font-body); display: flex; flex-wrap: wrap; }
    .rail { flex: 1 1 220px; max-width: 260px; min-width: 220px; box-sizing: border-box; background: var(--chrome);
      border-right: 1px solid var(--line); padding: 24px 16px; display: flex; flex-direction: column; gap: 28px; }
    .brand { padding: 0 8px; }
    .sig { margin: 0; font-family: var(--font-sig); font-size: 34px; color: var(--sig); line-height: 1; }
    .area { margin: 4px 0 0; font-size: 13px; color: var(--muted); }
    nav { display: flex; flex-direction: column; gap: 2px; }
    nav a { text-decoration: none; display: flex; align-items: center; gap: 10px; padding: 11px 12px; border-radius: 12px; font-size: 15px; font-weight: 600; }
    /* Khối "Đang xem học viên" — giá trị nguyên văn prototype AdSoanGiaoAn (#C9A9B8 = --coverMuted, #FCEFF4 = --coverInk, #24121D = --ink) */
    .viewing { margin: 4px 0 10px; border-radius: 14px; background: rgba(255, 255, 255, .05); padding: 10px 8px 8px; display: flex;
      flex-direction: column; gap: 1px; }
    .who { display: flex; align-items: center; gap: 9px; padding: 0 4px 8px; }
    .ava { width: 28px; height: 28px; flex-shrink: 0; border-radius: 50%; background: var(--sig); color: var(--ink); display: flex;
      align-items: center; justify-content: center; font-weight: 700; font-size: 11px; }
    .who-text { min-width: 0; }
    .cap { display: block; font-size: 11px; color: var(--coverMuted); }
    .name { display: block; font-size: 14px; font-weight: 700; color: var(--coverInk); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    nav a.sub { gap: 8px; padding: 7px 10px 7px 14px; border-radius: 10px; font-size: 13.5px; font-weight: 400; }
    /* Subnav nhóm việc — nguyên văn prototype Admin-Dashboard (.sub màu #C9A9B8 = --coverMuted; mục chọn đậm 600) */
    .subnav { display: flex; flex-direction: column; gap: 1px; margin: 2px 0 8px 21px; padding-left: 10px; border-left: 1px solid rgba(255, 255, 255, .14); }
    .subnav a.sub { padding: 7px 10px 7px 12px; color: var(--coverMuted) !important; }
    .subnav a.sub[aria-current="page"] { color: var(--onPrimary) !important; font-weight: 600; }
    .cnt { margin-left: auto; min-width: 22px; text-align: center; border-radius: 999px; padding: 1px 7px; font-size: 11.5px; font-weight: 700;
      background: rgba(255, 255, 255, .1); }
    .cnt.hot { background: var(--primary); color: var(--onPrimary); }
    .user-block { margin-top: auto; }
    /* Yêu cầu PO 2026-12-23: rail đứng yên khi trang cuộn (nút Đăng xuất luôn thấy); rail cao hơn màn hình thì cuộn riêng.
       Chỉ khi rail nằm cạnh nội dung (≥ 880px) — hẹp hơn thì rail xuống dòng phía trên nội dung, giữ cuộn bình thường. */
    @media (min-width: 880px) {
      .rail { position: sticky; top: 0; align-self: flex-start; height: 100vh; overflow-y: hidden; }
      /* Menu dài hơn màn hình thì chỉ menu cuộn — khối người dùng (Đăng xuất) luôn ghim ở đáy rail */
      nav { flex: 0 1 auto; min-height: 0; overflow-y: auto; }
    }
    /* Khung thôi: padding + gap do từng trang đặt theo đúng page trong prototype (router-outlet là phần tử con, không được là flex item có gap). */
    main { flex: 999 1 560px; min-width: 0; box-sizing: border-box; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminShellComponent {
  private readonly sanitizer = inject(DomSanitizer);
  private readonly router = inject(Router);
  private readonly students = inject(StudentsApi);
  private readonly plans = inject(PlansApi);
  protected readonly auth = inject(AuthService);
  protected readonly homeIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.home);
  protected readonly userPlusIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.userPlus);
  protected readonly dumbbellIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.dumbbell);
  protected readonly bowlIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.bowl);
  protected readonly initials = initialsOf;
  private readonly groupStore = inject(DashboardGroupsStore);
  protected readonly groups = this.groupStore.groups;
  /** Nhóm đang chọn khi ở /dashboard (`?nhom=`); ở trang khác → không mục con nào được chọn. */
  protected readonly currentGroup = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => e.urlAfterRedirects),
      startWith(this.router.url),
      map((url) => {
        const parsed = this.router.parseUrl(url);
        return parsed.root.children['primary']?.segments[0]?.path === 'dashboard' ? asGroup(parsed.queryParams['nhom'] ?? null) : null;
      }),
    ),
    { initialValue: null },
  );

  protected readonly groupList = GROUPS;
  protected countOf(key: string): { count: number } | null {
    const g = this.groups()?.find((x) => x.key === key);
    return g ? { count: g.count } : null;
  }

  constructor() {
    // @BR-f14-chinh-hanh-vi-nho-015 @ADR-f14-chinh-hanh-vi-nho-009: /dashboard tự đặt số đếm (sau tìm / lọc) — trang khác thì rail tự tải.
    // BUG-01: tải lại sau mỗi lần điều hướng và mỗi thay đổi dữ liệu (tạo học viên, kết thúc coaching, mở review…) → không cần F5
    // Chỉ đổi query/fragment (vd. ?bai=, ?tuan=) không phải sang trang khác → bỏ qua; lệnh ghi rồi điều hướng ngay → gom một lần tải.
    const pageChanges = this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => e.urlAfterRedirects.split(/[?#]/)[0]),
      distinctUntilChanged(),
    );
    merge(pageChanges, this.groupStore.invalidated$)
      .pipe(
        debounceTime(RAIL_REFRESH_DEBOUNCE_MS),
        filter(() => this.router.parseUrl(this.router.url).root.children['primary']?.segments[0]?.path !== 'dashboard'),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.groupStore.refresh());
  }
  /** Tên coach lấy từ hệ thống (hồ sơ coach). */
  protected readonly coachName = toSignal(
    inject(HttpClient).get<CoachProfile>(this.auth.apiUrl('/api/admin/profile')).pipe(
      map((p) => p.displayName),
      catchError(() => of(null)),
    ),
    { initialValue: null },
  );
  /** Học viên đang xem theo URL `/hoc-vien/:id/**`; tên tải lại chỉ khi đổi học viên. */
  protected readonly viewed = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => viewedStudentId(e.urlAfterRedirects)),
      startWith(viewedStudentId(this.router.url)),
      distinctUntilChanged(),
      switchMap((id) => id === null
        ? of(null)
        : this.students.get(id).pipe(
            map((s) => ({ id, name: s.fullName })),
            catchError(() => of({ id, name: '' })),
            startWith({ id, name: '' }),
          )),
    ),
    { initialValue: null },
  );

  /** Mục đang mở trong khối "Đang xem học viên" (Giáo án / Tổng kết và chuyển phase) — chỉ một mục mang aria-current. */
  protected readonly section = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => viewedSection(e.urlAfterRedirects)),
      startWith(viewedSection(this.router.url)),
    ),
    { initialValue: null },
  );

  /** Phase trong URL — mục "Tổng kết và chuyển phase" chỉ mang aria-current khi đúng phase của mục. */
  protected readonly urlPhaseId = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => viewedPhaseId(e.urlAfterRedirects)),
      startWith(viewedPhaseId(this.router.url)),
    ),
    { initialValue: null },
  );

  /** @ADR-f10-chuyen-phase-001: phase sống (Đang chạy / Tạm dừng) của học viên đang xem; tải lại khi đổi học viên. */
  protected readonly livePhaseId = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => e.urlAfterRedirects),
      startWith(this.router.url),
      // tải lại khi đổi học viên và mỗi lần vào một màn /tong-ket (phase vừa kết thúc / chuyển → mục rail trỏ đúng phase sống)
      map((url) => ({ id: viewedStudentId(url), key: `${viewedStudentId(url)}|${viewedSection(url) === 'tong-ket' ? url : ''}` })),
      distinctUntilChanged((a, b) => a.key === b.key),
      switchMap(({ id }) => id === null
        ? of(null)
        : this.plans.listPhases(id).pipe(
            map((list) => list.find((p) => p.status === 'Running' || p.status === 'Paused')?.id ?? null),
            catchError(() => of(null)),
            startWith(null),
          )),
    ),
    { initialValue: null },
  );
}
