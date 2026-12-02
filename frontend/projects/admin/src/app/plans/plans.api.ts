import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { CreatePhaseBody, PhaseDetail, PhaseExerciseDefaults, PhaseListItem, SavePhaseBody } from './plan.models';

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

  exerciseDefaults(exerciseId: string): Observable<PhaseExerciseDefaults> {
    return this.http.get<PhaseExerciseDefaults>(this.url(`/phase-exercise-defaults/${exerciseId}`));
  }
}
