import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type FetchRunSummary = components['schemas']['FetchRunSummary'];

/** Last fetch of each job source by the worker. */
@Injectable({ providedIn: 'root' })
export class SourceRunsService {
  private readonly api = inject(API_CLIENT);

  latest(): Promise<ApiResult<FetchRunSummary[]>> {
    return apiCall(() => this.api.GET('/api/sources/runs'));
  }
}
