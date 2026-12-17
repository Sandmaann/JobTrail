import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type DocumentSettings = components['schemas']['DocumentSettingsDto'];

/** Settings of the documents folder. */
@Injectable({ providedIn: 'root' })
export class DocumentSettingsService {
  private readonly api = inject(API_CLIENT);

  get(): Promise<ApiResult<DocumentSettings>> {
    return apiCall(() => this.api.GET('/api/document-settings'));
  }

  update(settings: DocumentSettings): Promise<ApiResult<DocumentSettings>> {
    return apiCall(() => this.api.PUT('/api/document-settings', { body: settings }));
  }
}
