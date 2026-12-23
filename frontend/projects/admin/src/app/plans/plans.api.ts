import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { ExtendPhaseBody, PausePhaseBody, PhaseConclusion, PhaseSummaryView, ResumePhaseBody, ResumePreview, ReviseConclusionBody, ShiftPreview } from './phase-summary.models';
import {
  CancelVersionBody, ClonePhaseBody, CreatePhaseBody, EndPhaseBody, EndPhaseResult, PhaseDetail, PhaseExerciseDefaults, PhaseListItem, PhaseSearchItem, PhaseVersionBody, PhaseVersionItem, PhaseVersionDetail, PlanImportCreated, PlanImportDecisions, PlanImportPreview, PublishBody, PublishCheck, SavePhaseBody, UnschedulePhaseBody,
} from './plan.models';

/** F05a — PhasesController (AdminOnly, NFR-f05a-phase-buoi-tap-002). */
@Injectable({ providedIn: 'root' })
export class PlansApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  private url(path: string): string {
    return this.auth.apiUrl(`/api/admin${path}`);
  }

  listPhases(studentId: string): Observable<PhaseListItem[]> {
    return this.http.get<PhaseListItem[]>(this.url(`/students/${studentId}/phases`));
  }

  createPhase(studentId: string, body: CreatePhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/students/${studentId}/phases`), body);
  }

  getPhase(id: string): Observable<PhaseDetail> {
    return this.http.get<PhaseDetail>(this.url(`/phases/${id}`));
  }

  savePhase(id: string, body: SavePhaseBody): Observable<PhaseDetail> {
    return this.http.put<PhaseDetail>(this.url(`/phases/${id}`), body);
  }

  deletePhase(id: string): Observable<void> {
    return this.http.delete<void>(this.url(`/phases/${id}`));
  }

  /** @ADR-f05c-nhan-ban-phase-004: phase nguồn của mọi học viên; từ khoá trống = mọi phase (OQ-03). */
  searchPhases(q: string): Observable<PhaseSearchItem[]> {
    const query = q.trim();
    return this.http.get<PhaseSearchItem[]>(this.url('/phases'), query ? { params: { q: query } } : {});
  }

  /** @ADR-f05c-nhan-ban-phase-009: 201 = phase Nháp mới của học viên đích. */
  clonePhase(studentId: string, body: ClonePhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/students/${studentId}/phases/clone`), body);
  }

  /** @ADR-f15-import-giao-an-claude-001: xem trước — mỗi lần gửi lại file (+ quyết định nếu có); server không lưu bản tạm. */
  previewImport(studentId: string, file: File, decisions: PlanImportDecisions | null): Observable<PlanImportPreview> {
    return this.http.post<PlanImportPreview>(this.url(`/students/${studentId}/phase-imports/preview`), importBody(file, decisions));
  }

  /** @ADR-f15-import-giao-an-claude-002: 201 = các phase nháp vừa tạo (tất cả hoặc không). */
  createImport(studentId: string, file: File, decisions: PlanImportDecisions): Observable<PlanImportCreated> {
    return this.http.post<PlanImportCreated>(this.url(`/students/${studentId}/phase-imports`), importBody(file, decisions));
  }

  /** @ADR-f06a-phat-hanh-vong-doi-011: lỗi chặn + cảnh báo + mục đạt + xem trước (chỉ đọc). */
  publishCheck(id: string): Observable<PublishCheck> {
    return this.http.get<PublishCheck>(this.url(`/phases/${id}/publish-check`));
  }

  /** @ADR-f06a-phat-hanh-vong-doi-011: 200 = phase sau phát hành (Scheduled hoặc Running, version mới). */
  publishPhase(id: string, body: PublishBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/publish`), body);
  }

  /** @BR-f06a-phat-hanh-vong-doi-028: 200 = phase đã về Nháp (version mới). */
  unschedulePhase(id: string, body: UnschedulePhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/unschedule`), body);
  }

  /** @BR-f06a-phat-hanh-vong-doi-019 @ADR-f06a-phat-hanh-vong-doi-010: 200 = phase vừa kết thúc + phase kế tiếp (nếu có). */
  endPhase(id: string, body: EndPhaseBody): Observable<EndPhaseResult> {
    return this.http.post<EndPhaseResult>(this.url(`/phases/${id}/end`), body);
  }

  /** @ADR-f10-chuyen-phase-006: dữ liệu màn AD07 "Tổng kết và chuyển phase". */
  phaseSummary(id: string): Observable<PhaseSummaryView> {
    return this.http.get<PhaseSummaryView>(this.url(`/phases/${id}/summary`));
  }

  /** @BR-f10-chuyen-phase-006: sửa / bổ sung kết luận phase đã kết thúc. */
  reviseConclusion(id: string, body: ReviseConclusionBody): Observable<PhaseConclusion> {
    return this.http.put<PhaseConclusion>(this.url(`/phases/${id}/conclusion`), body);
  }

  /** @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012: ngày kết thúc mới + đề xuất lùi nếu gia hạn `weeks` tuần. */
  extendPreview(id: string, weeks: number): Observable<ShiftPreview> {
    return this.http.get<ShiftPreview>(this.url(`/phases/${id}/extend-preview`), { params: { weeks } });
  }

  /** @BR-f10-chuyen-phase-008: 200 = phase sau khi gia hạn (version mới). */
  extendPhase(id: string, body: ExtendPhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/extend`), body);
  }

  /** @BR-f10-chuyen-phase-014 */
  pausePhase(id: string, body: PausePhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/pause`), body);
  }

  /** @BR-f10-chuyen-phase-019: lịch sau khi lùi nếu tiếp tục hôm nay. */
  resumePreview(id: string): Observable<ResumePreview> {
    return this.http.get<ResumePreview>(this.url(`/phases/${id}/resume-preview`));
  }

  /** @BR-f10-chuyen-phase-018 */
  resumePhase(id: string, body: ResumePhaseBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/resume`), body);
  }

  /** @BR-f06b-phien-ban-giao-an-021 @ADR-f06b-phien-ban-giao-an-007: các phiên bản của phase, mới → cũ. */
  listVersions(id: string): Observable<PhaseVersionItem[]> {
    return this.http.get<PhaseVersionItem[]>(this.url(`/phases/${id}/versions`));
  }

  /** @ADR-f06b-phien-ban-giao-an-007: bản chờ + nội dung bản chụp (editor nạp để sửa). */
  getVersion(id: string, versionId: string): Observable<PhaseVersionDetail> {
    return this.http.get<PhaseVersionDetail>(this.url(`/phases/${id}/versions/${versionId}`));
  }

  /** @BR-f06b-phien-ban-giao-an-001: 201 = phase sau khi tạo (bản chờ mới, hoặc bản đang áp dụng mới khi hiệu lực hôm nay). */
  createVersion(id: string, body: PhaseVersionBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/versions`), body);
  }

  /** @BR-f06b-phien-ban-giao-an-013: 200 = phase sau khi sửa bản chờ. */
  updateVersion(id: string, versionId: string, body: PhaseVersionBody): Observable<PhaseDetail> {
    return this.http.put<PhaseDetail>(this.url(`/phases/${id}/versions/${versionId}`), body);
  }

  /** @BR-f06b-phien-ban-giao-an-014: 200 = phase sau khi huỷ bản chờ. */
  cancelVersion(id: string, versionId: string, body: CancelVersionBody): Observable<PhaseDetail> {
    return this.http.post<PhaseDetail>(this.url(`/phases/${id}/versions/${versionId}/cancel`), body);
  }

  exerciseDefaults(exerciseId: string): Observable<PhaseExerciseDefaults> {
    return this.http.get<PhaseExerciseDefaults>(this.url(`/phase-exercise-defaults/${exerciseId}`));
  }
}

/** Multipart: "file" + "decisions" (JSON, chỉ khi có). */
function importBody(file: File, decisions: PlanImportDecisions | null): FormData {
  const body = new FormData();
  body.append('file', file, file.name);
  if (decisions) body.append('decisions', JSON.stringify(decisions));
  return body;
}
