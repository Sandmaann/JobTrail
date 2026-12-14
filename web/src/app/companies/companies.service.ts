import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type CompanyKind = components['schemas']['CompanyKind'];
export type CompanySummary = components['schemas']['CompanySummary'];
export type CompanyResponse = components['schemas']['CompanyResponse'];
export type CompanyInput = components['schemas']['CompanyInput'];
export type ContactResponse = components['schemas']['ContactResponse'];
export type ContactInput = components['schemas']['ContactInput'];
export type JobPostingSummary = components['schemas']['JobPostingSummary'];
export type MergeCompaniesInput = components['schemas']['MergeCompaniesInput'];

export const companyKinds: readonly CompanyKind[] = ['Employer', 'Agency'];

/** Companies, their contacts and their postings. */
@Injectable({ providedIn: 'root' })
export class CompaniesService {
  private readonly api = inject(API_CLIENT);

  list(includeArchived = false, search?: string): Promise<ApiResult<CompanySummary[]>> {
    return apiCall(() =>
      this.api.GET('/api/companies', {
        params: { query: { includeArchived, search: search || undefined } },
      }),
    );
  }

  get(id: string): Promise<ApiResult<CompanyResponse>> {
    return apiCall(() => this.api.GET('/api/companies/{id}', { params: { path: { id } } }));
  }

  create(input: CompanyInput): Promise<ApiResult<CompanyResponse>> {
    return apiCall(() => this.api.POST('/api/companies', { body: input }));
  }

  update(id: string, input: CompanyInput): Promise<ApiResult<CompanyResponse>> {
    return apiCall(() =>
      this.api.PUT('/api/companies/{id}', { params: { path: { id } }, body: input }),
    );
  }

  archive(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() =>
      this.api.POST('/api/companies/{id}/archive', { params: { path: { id } } }),
    );
  }

  restore(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() =>
      this.api.POST('/api/companies/{id}/restore', { params: { path: { id } } }),
    );
  }

  delete(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() => this.api.DELETE('/api/companies/{id}', { params: { path: { id } } }));
  }

  merge(id: string, input: MergeCompaniesInput): Promise<ApiResult<CompanyResponse>> {
    return apiCall(() =>
      this.api.POST('/api/companies/{id}/merge', { params: { path: { id } }, body: input }),
    );
  }

  addContact(companyId: string, input: ContactInput): Promise<ApiResult<ContactResponse>> {
    return apiCall(() =>
      this.api.POST('/api/companies/{id}/contacts', {
        params: { path: { id: companyId } },
        body: input,
      }),
    );
  }

  updateContact(id: string, input: ContactInput): Promise<ApiResult<ContactResponse>> {
    return apiCall(() =>
      this.api.PUT('/api/contacts/{id}', { params: { path: { id } }, body: input }),
    );
  }

  archiveContact(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() => this.api.POST('/api/contacts/{id}/archive', { params: { path: { id } } }));
  }

  restoreContact(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() => this.api.POST('/api/contacts/{id}/restore', { params: { path: { id } } }));
  }

  postings(companyId: string): Promise<ApiResult<JobPostingSummary[]>> {
    return apiCall(() =>
      this.api.GET('/api/postings', { params: { query: { companyId, includeArchived: true } } }),
    );
  }
}
