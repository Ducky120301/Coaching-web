import { Routes } from '@angular/router';
import { LoginPageComponent, authGuard, guestGuard } from '@coaching/shared';
import { unsavedChangesGuard } from './plans/unsaved-changes.guard';
import { AdminShellComponent } from './shell/admin-shell.component';

// @ADR-f02-ho-so-hoc-vien-008: route tiếng Việt; dashboard (F08) là trang đích thay trang-chu
export const routes: Routes = [
  { path: 'login', component: LoginPageComponent, canActivate: [guestGuard], title: 'Đăng nhập — Khu vực coach' },
  {
    path: '',
    component: AdminShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'trang-chu', redirectTo: 'dashboard' },
      // F08: AD02 Dashboard việc cần xử lý (prototype Admin-Dashboard) — trang đích
      {
        path: 'dashboard',
        loadComponent: () => import('./dashboard/dashboard.component').then((m) => m.DashboardComponent),
        title: 'Dashboard — Khu vực coach',
      },
      {
        path: 'hoc-vien/moi',
        loadComponent: () => import('./students/student-form.component').then((m) => m.StudentFormComponent),
        data: { mode: 'create' },
        title: 'Tạo hồ sơ học viên — Khu vực coach',
      },
      {
        path: 'hoc-vien/:id',
        loadComponent: () => import('./students/student-profile.component').then((m) => m.StudentProfileComponent),
        title: 'Hồ sơ học viên — Khu vực coach',
      },
      {
        path: 'hoc-vien/:id/sua',
        loadComponent: () => import('./students/student-form.component').then((m) => m.StudentFormComponent),
        data: { mode: 'edit' },
        title: 'Sửa hồ sơ — Khu vực coach',
      },
      // F05a: màn theo học viên dưới /hoc-vien/:id/… (@ADR-f02-ho-so-hoc-vien-008)
      {
        path: 'hoc-vien/:id/giao-an',
        loadComponent: () => import('./plans/phase-list.component').then((m) => m.PhaseListComponent),
        title: 'Giáo án — Khu vực coach',
      },
      // F15: @ADR-f15-import-giao-an-claude-009 — trang import riêng, đặt TRƯỚC `:phaseId` để "import" không bị hiểu là id phase
      {
        path: 'hoc-vien/:id/giao-an/import',
        loadComponent: () => import('./plans/phase-import.component').then((m) => m.PhaseImportComponent),
        title: 'Import giáo án Claude — Khu vực coach',
      },
      {
        path: 'hoc-vien/:id/giao-an/:phaseId',
        loadComponent: () => import('./plans/phase-editor.component').then((m) => m.PhaseEditorComponent),
        canDeactivate: [unsavedChangesGuard],
        title: 'Soạn phase — Khu vực coach',
      },
      {
        path: 'hoc-vien/:id/giao-an/:phaseId/them-buoi',
        loadComponent: () => import('./plans/session-add.component').then((m) => m.SessionAddComponent),
        canDeactivate: [unsavedChangesGuard],
        title: 'Thêm buổi — Khu vực coach',
      },
      // F06a: màn AdPhatHanh (@ADR-f06a-phat-hanh-vong-doi-013 — route tiếng Việt dưới /hoc-vien/:id/giao-an/:phaseId/…)
      {
        path: 'hoc-vien/:id/giao-an/:phaseId/phat-hanh',
        loadComponent: () => import('./plans/phase-publish.component').then((m) => m.PhasePublishComponent),
        title: 'Phát hành phase — Khu vực coach',
      },
      // F10: màn AdChuyenPhase (tech-design §3 UI — route tiếng Việt dưới /hoc-vien/:id/giao-an/:phaseId/…)
      {
        path: 'hoc-vien/:id/giao-an/:phaseId/tong-ket',
        loadComponent: () => import('./plans/phase-summary.component').then((m) => m.PhaseSummaryComponent),
        title: 'Tổng kết và chuyển phase — Khu vực coach',
      },
      // F09: màn Admin-Review (@ADR-f09-review-tuan-012 — route tiếng Việt dưới /hoc-vien/:id/…)
      {
        path: 'hoc-vien/:id/review',
        loadComponent: () => import('./reviews/review-entry.component').then((m) => m.ReviewEntryComponent),
        title: 'Review tuần — Khu vực coach',
      },
      {
        path: 'hoc-vien/:id/review/:phaseId/:tuan',
        loadComponent: () => import('./reviews/review-page.component').then((m) => m.ReviewPageComponent),
        title: 'Review tuần — Khu vực coach',
      },
      // F03: route tiếng Việt theo @ADR-f02-ho-so-hoc-vien-008
      {
        path: 'thu-vien/bai-tap',
        loadComponent: () => import('./exercises/exercise-library.component').then((m) => m.ExerciseLibraryComponent),
        title: 'Thư viện bài tập — Khu vực coach',
      },
      {
        path: 'thu-vien/bai-tap/moi',
        loadComponent: () => import('./exercises/exercise-form.component').then((m) => m.ExerciseFormComponent),
        data: { mode: 'create' },
        title: 'Thêm bài mới — Khu vực coach',
      },
      {
        path: 'thu-vien/bai-tap/:id/sua',
        loadComponent: () => import('./exercises/exercise-form.component').then((m) => m.ExerciseFormComponent),
        data: { mode: 'edit' },
        title: 'Sửa bài — Khu vực coach',
      },
      // F04: route tiếng Việt theo @ADR-f02-ho-so-hoc-vien-008
      {
        path: 'thu-vien/thuc-pham',
        loadComponent: () => import('./foods/food-library.component').then((m) => m.FoodLibraryComponent),
        title: 'Thư viện thực phẩm — Khu vực coach',
      },
      {
        path: 'thu-vien/thuc-pham/moi',
        loadComponent: () => import('./foods/food-form.component').then((m) => m.FoodFormComponent),
        data: { mode: 'create' },
        title: 'Thêm thực phẩm — Khu vực coach',
      },
      {
        path: 'thu-vien/thuc-pham/:id/sua',
        loadComponent: () => import('./foods/food-form.component').then((m) => m.FoodFormComponent),
        data: { mode: 'edit' },
        title: 'Sửa thực phẩm — Khu vực coach',
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
