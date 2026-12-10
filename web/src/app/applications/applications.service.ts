import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type ApplicationStatus = components['schemas']['ApplicationStatus'];
export type ApplicationSummary = components['schemas']['ApplicationSummary'];
export type ApplicationResponse = components['schemas']['ApplicationResponse'];
export type CreateApplicationInput = components['schemas']['CreateApplicationInput'];
export type CompanySummary = components['schemas']['CompanySummary'];

export const applicationStatuses: readonly ApplicationStatus[] = [
  'Preparing',
  'Applied',
  'Interview',
  'Offer',
  'Rejected',
  'Withdrawn',
];

/** Applications and the company lookup needed to create them. */
@Injectable({ providedIn: 'root' })
export class ApplicationsService {
  private readonly api = inject(API_CLIENT);

  async list(
    status: ApplicationStatus | null,
    includeArchived: boolean,
  ): Promise<ApiResult<ApplicationSummary[]>> {
    return apiCall(() =>
      this.api.GET('/api/applications', {
        params: { query: { status: status ?? undefined, includeArchived } },
      }),
    );
  }

  async create(input: CreateApplicationInput): Promise<ApiResult<ApplicationResponse>> {
    return apiCall(() => this.api.POST('/api/applications', { body: input }));
  }

  async companies(): Promise<ApiResult<CompanySummary[]>> {
    return apiCall(() => this.api.GET('/api/companies', { params: { query: {} } }));
  }
}
