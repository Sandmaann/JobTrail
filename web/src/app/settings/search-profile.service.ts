import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type SearchProfile = components['schemas']['SearchProfileDto'];

/** Entries of a text area, one per line, trimmed and without empty lines. */
export function lines(text: string): string[] {
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter((line) => line.length > 0);
}

/** The search profile the worker searches, filters and scores with. */
@Injectable({ providedIn: 'root' })
export class SearchProfileService {
  private readonly api = inject(API_CLIENT);

  get(): Promise<ApiResult<SearchProfile>> {
    return apiCall(() => this.api.GET('/api/search-profile'));
  }

  update(profile: SearchProfile): Promise<ApiResult<SearchProfile>> {
    return apiCall(() => this.api.PUT('/api/search-profile', { body: profile }));
  }
}
