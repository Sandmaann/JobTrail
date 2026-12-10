import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type CompanySummary = components['schemas']['CompanySummary'];
export type CompanyResponse = components['schemas']['CompanyResponse'];
export type ContactResponse = components['schemas']['ContactResponse'];

/** Companies and their contacts. */
@Injectable({ providedIn: 'root' })
export class CompaniesService {
  private readonly api = inject(API_CLIENT);

  list(includeArchived = false): Promise<ApiResult<CompanySummary[]>> {
    return apiCall(() =>
      this.api.GET('/api/companies', { params: { query: { includeArchived } } }),
    );
  }

  get(id: string): Promise<ApiResult<CompanyResponse>> {
    return apiCall(() => this.api.GET('/api/companies/{id}', { params: { path: { id } } }));
  }
}
