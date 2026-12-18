import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type ApplicationStatus = components['schemas']['ApplicationStatus'];
export type ApplicationSummary = components['schemas']['ApplicationSummary'];
export type ApplicationResponse = components['schemas']['ApplicationResponse'];
export type ApplicationInput = components['schemas']['ApplicationInput'];
export type CreateApplicationInput = components['schemas']['CreateApplicationInput'];
export type HistoryEntryResponse = components['schemas']['HistoryEntryResponse'];
export type HistoryEntryInput = components['schemas']['HistoryEntryInput'];
export type HistoryEntryType = components['schemas']['HistoryEntryType'];
export type HistoryDirection = components['schemas']['HistoryDirection'];
export type JobPostingResponse = components['schemas']['JobPostingResponse'];
export type JobPostingInput = components['schemas']['JobPostingInput'];
export type SightingInput = components['schemas']['SightingInput'];

export const applicationStatuses: readonly ApplicationStatus[] = [
  'Preparing',
  'Applied',
  'Interview',
  'TechnicalInterview',
  'FurtherInterview',
  'Offer',
  'Rejected',
  'Withdrawn',
];

export const historyEntryTypes: readonly HistoryEntryType[] = [
  'Application',
  'Mail',
  'Call',
  'Interview',
  'Offer',
  'Rejection',
  'Note',
  'Other',
];

export const historyDirections: readonly HistoryDirection[] = ['Incoming', 'Outgoing', 'Internal'];

/** Applications, their history and their postings. */
@Injectable({ providedIn: 'root' })
export class ApplicationsService {
  private readonly api = inject(API_CLIENT);

  list(
    status: ApplicationStatus | null,
    includeArchived: boolean,
  ): Promise<ApiResult<ApplicationSummary[]>> {
    return apiCall(() =>
      this.api.GET('/api/applications', {
        params: { query: { status: status ?? undefined, includeArchived } },
      }),
    );
  }

  /** All applications of a company, archived ones included. */
  listForCompany(companyId: string): Promise<ApiResult<ApplicationSummary[]>> {
    return apiCall(() =>
      this.api.GET('/api/applications', {
        params: { query: { companyId, includeArchived: true } },
      }),
    );
  }

  get(id: string): Promise<ApiResult<ApplicationResponse>> {
    return apiCall(() => this.api.GET('/api/applications/{id}', { params: { path: { id } } }));
  }

  create(input: CreateApplicationInput): Promise<ApiResult<ApplicationResponse>> {
    return apiCall(() => this.api.POST('/api/applications', { body: input }));
  }

  update(id: string, input: ApplicationInput): Promise<ApiResult<ApplicationResponse>> {
    return apiCall(() =>
      this.api.PUT('/api/applications/{id}', { params: { path: { id } }, body: input }),
    );
  }

  changeStatus(id: string, status: ApplicationStatus): Promise<ApiResult<ApplicationResponse>> {
    return apiCall(() =>
      this.api.POST('/api/applications/{id}/status', {
        params: { path: { id } },
        body: { status },
      }),
    );
  }

  archive(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() =>
      this.api.POST('/api/applications/{id}/archive', { params: { path: { id } } }),
    );
  }

  restore(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() =>
      this.api.POST('/api/applications/{id}/restore', { params: { path: { id } } }),
    );
  }

  delete(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() => this.api.DELETE('/api/applications/{id}', { params: { path: { id } } }));
  }

  addHistoryEntry(id: string, input: HistoryEntryInput): Promise<ApiResult<ApplicationResponse>> {
    return apiCall(() =>
      this.api.POST('/api/applications/{id}/history', { params: { path: { id } }, body: input }),
    );
  }

  updateHistoryEntry(
    id: string,
    entryId: string,
    input: HistoryEntryInput,
  ): Promise<ApiResult<ApplicationResponse>> {
    return apiCall(() =>
      this.api.PUT('/api/applications/{id}/history/{entryId}', {
        params: { path: { id, entryId } },
        body: input,
      }),
    );
  }

  deleteHistoryEntry(id: string, entryId: string): Promise<ApiResult<ApplicationResponse>> {
    return apiCall(() =>
      this.api.DELETE('/api/applications/{id}/history/{entryId}', {
        params: { path: { id, entryId } },
      }),
    );
  }

  updatePosting(id: string, input: JobPostingInput): Promise<ApiResult<JobPostingResponse>> {
    return apiCall(() =>
      this.api.PUT('/api/postings/{id}', { params: { path: { id } }, body: input }),
    );
  }

  addSighting(id: string, input: SightingInput): Promise<ApiResult<JobPostingResponse>> {
    return apiCall(() =>
      this.api.POST('/api/postings/{id}/sightings', { params: { path: { id } }, body: input }),
    );
  }
}
