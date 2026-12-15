import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type CoverLetter = components['schemas']['CoverLetterResponse'];

/** The cover letter of an application: AI draft and editing by hand. */
@Injectable({ providedIn: 'root' })
export class CoverLetterService {
  private readonly api = inject(API_CLIENT);

  get(id: string): Promise<ApiResult<CoverLetter>> {
    return apiCall(() =>
      this.api.GET('/api/applications/{id}/cover-letter', { params: { path: { id } } }),
    );
  }

  update(id: string, text: string | null): Promise<ApiResult<CoverLetter>> {
    return apiCall(() =>
      this.api.PUT('/api/applications/{id}/cover-letter', {
        params: { path: { id } },
        body: { text },
      }),
    );
  }

  /** Writes a new draft with the AI; replaces the current text. */
  draft(id: string, instructions: string | null): Promise<ApiResult<CoverLetter>> {
    return apiCall(() =>
      this.api.POST('/api/applications/{id}/cover-letter/draft', {
        params: { path: { id } },
        body: { instructions },
      }),
    );
  }
}
