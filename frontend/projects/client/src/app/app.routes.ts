import { Routes } from '@angular/router';
import {
  ActivatePageComponent, ForgotPasswordPageComponent, LoginPageComponent, ResetPasswordPageComponent,
  activationGuard, authGuard, guestGuard,
} from '@coaching/shared';
import { ClientShellComponent } from './shell/client-shell.component';

// @ADR-f01-p1-tai-khoan-hoc-vien-010: route tiếng Việt; mã kích hoạt chỉ trong bộ nhớ, token đặt lại nằm sau '#t='.
// /dat-lai-mat-khau không dùng guestGuard: học viên đang đăng nhập trên máy này vẫn đặt lại được (phiên bị xoá sau khi lưu).
// @ADR-f11-hom-nay-lich-dinh-duong-009: màn học viên lazy theo route; /lich-tap (Task 10), /dinh-duong, /thuat-ngu (Task 11).
export const routes: Routes = [
  { path: 'login', component: LoginPageComponent, canActivate: [guestGuard], title: 'Đăng nhập — Duobexiuuu Coaching' },
  { path: 'kich-hoat', component: ActivatePageComponent, canActivate: [guestGuard, activationGuard], title: 'Kích hoạt tài khoản — Duobexiuuu Coaching' },
  { path: 'quen-mat-khau', component: ForgotPasswordPageComponent, canActivate: [guestGuard], title: 'Quên mật khẩu — Duobexiuuu Coaching' },
  { path: 'dat-lai-mat-khau', component: ResetPasswordPageComponent, title: 'Đặt lại mật khẩu — Duobexiuuu Coaching' },
  {
    path: '',
    component: ClientShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'hom-nay' },
      {
        path: 'hom-nay',
        loadComponent: () => import('./home/client-home.component').then((m) => m.ClientHomeComponent),
        title: 'Hôm nay — Duobexiuuu Coaching',
      },
      {
        path: 'lich-tap',
        loadComponent: () => import('./schedule/schedule-page.component').then((m) => m.SchedulePageComponent),
        title: 'Lịch tập — Duobexiuuu Coaching',
      },
      {
        path: 'dinh-duong',
        loadComponent: () => import('./nutrition/nutrition-page.component').then((m) => m.NutritionPageComponent),
        title: 'Dinh dưỡng — Duobexiuuu Coaching',
      },
      {
        path: 'thuat-ngu',
        loadComponent: () => import('./glossary/glossary-page.component').then((m) => m.GlossaryPageComponent),
        title: 'Thuật ngữ — Duobexiuuu Coaching',
      },
      // @ADR-f09-review-tuan-012: HV07 Tiến độ — phần "Review các tuần" + "Phản hồi của coach" (F09)
      {
        path: 'tien-do',
        loadComponent: () => import('./progress/progress-page.component').then((m) => m.ProgressPageComponent),
        title: 'Tiến độ — Duobexiuuu Coaching',
      },
      // @ADR-f12-nhat-ky-checkin-009: nhật ký buổi theo ngày yyyy-MM-dd
      {
        path: 'nhat-ky/:ngay',
        loadComponent: () => import('./session-log/session-log-page.component').then((m) => m.SessionLogPageComponent),
        title: 'Nhật ký buổi tập — Duobexiuuu Coaching',
      },
      // @ADR-f12-nhat-ky-checkin-009: check-in một ngày ?ngay=yyyy-MM-dd, mặc định hôm nay
      {
        path: 'check-in',
        loadComponent: () => import('./check-in/check-in-page.component').then((m) => m.CheckInPageComponent),
        title: 'Check-in ngày — Duobexiuuu Coaching',
      },
      // @ADR-f09-review-tuan-012: review một tuần của phase
      {
        path: 'review/:phaseId/:tuan',
        loadComponent: () => import('./reviews/review-page.component').then((m) => m.ReviewPageComponent),
        title: 'Review tuần — Duobexiuuu Coaching',
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
