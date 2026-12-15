import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';
import type { ApplicationResponse, JobPostingResponse } from '../applications/applications.service';

export type SavedPostingSummary = components['schemas']['SavedPostingSummary'];
export type MovePostingResult = components['schemas']['MovePostingResult'];
export type PostingData = components['schemas']['PostingData'];
export type PostingDataState = PostingData['state'];

/** Postings saved without an application: list, detail, archive, and creating an application for one. */
@Injectable({ providedIn: 'root' })
export class PostingsService {
  private readonly api = inject(API_CLIENT);

  listSaved(includeArchived: boolean): Promise<ApiResult<SavedPostingSummary[]>> {
    return apiCall(() =>
      this.api.GET('/api/postings/saved', { params: { query: { includeArchived } } }),
    );
  }

  move(id: string, companyId: string): Promise<ApiResult<MovePostingResult>> {
    return apiCall(() =>
      this.api.POST('/api/postings/{id}/move', { params: { path: { id } }, body: { companyId } }),
    );
  }

  /** Looks for the original posting on the web now; counts against today's research limit. */
  research(id: string): Promise<ApiResult<JobPostingResponse>> {
    return apiCall(() =>
      this.api.POST('/api/postings/{id}/research', { params: { path: { id } } }),
    );
  }

  /** Estimates the salary with the AI and web search and stores it on the posting. */
  estimateSalary(id: string): Promise<ApiResult<JobPostingResponse>> {
    return apiCall(() =>
      this.api.POST('/api/postings/{id}/salary-estimate', { params: { path: { id } } }),
    );
  }

  get(id: string): Promise<ApiResult<JobPostingResponse>> {
    return apiCall(() => this.api.GET('/api/postings/{id}', { params: { path: { id } } }));
  }

  archive(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() => this.api.POST('/api/postings/{id}/archive', { params: { path: { id } } }));
  }

  restore(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() => this.api.POST('/api/postings/{id}/restore', { params: { path: { id } } }));
  }

  /** Creates an application in status "preparing" for the posting. */
  createApplication(posting: {
    id: string;
    companyId: string;
  }): Promise<ApiResult<ApplicationResponse>> {
    return apiCall(() =>
      this.api.POST('/api/applications', {
        body: {
          status: 'Preparing',
          companyId: posting.companyId,
          jobPostingId: posting.id,
          details: {},
        },
      }),
    );
  }
}
