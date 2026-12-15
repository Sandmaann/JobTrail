import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type CoverLetterProfile = components['schemas']['CoverLetterProfileDto'];

/** CV, guidance and sample letter the AI writes cover letters from. */
@Injectable({ providedIn: 'root' })
export class CoverLetterProfileService {
  private readonly api = inject(API_CLIENT);

  get(): Promise<ApiResult<CoverLetterProfile>> {
    return apiCall(() => this.api.GET('/api/cover-letter-profile'));
  }

  update(profile: CoverLetterProfile): Promise<ApiResult<CoverLetterProfile>> {
    return apiCall(() => this.api.PUT('/api/cover-letter-profile', { body: profile }));
  }
}
