import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type CoverLetterLayout = components['schemas']['CoverLetterLayoutDto'];
export type CoverLetterLayoutFile = components['schemas']['CoverLetterLayoutFileDto'];
export type CoverLetterLayoutSettings = components['schemas']['CoverLetterLayoutSettings'];
export type CoverLetterFileSlot = components['schemas']['CoverLetterFileSlot'];

/** Template, fonts, signature and positions of the cover letter PDF. */
@Injectable({ providedIn: 'root' })
export class CoverLetterLayoutService {
  private readonly api = inject(API_CLIENT);

  get(): Promise<ApiResult<CoverLetterLayout>> {
    return apiCall(() => this.api.GET('/api/cover-letter-layout'));
  }

  update(settings: CoverLetterLayoutSettings): Promise<ApiResult<CoverLetterLayout>> {
    return apiCall(() => this.api.PUT('/api/cover-letter-layout', { body: settings }));
  }

  setFile(slot: CoverLetterFileSlot, file: File): Promise<ApiResult<CoverLetterLayout>> {
    const form = new FormData();
    form.append('file', file, file.name);
    return apiCall(() =>
      // openapi-fetch passes FormData through; the browser sets the multipart boundary
      this.api.PUT('/api/cover-letter-layout/files/{slot}', {
        params: { path: { slot } },
        body: form as never,
      }),
    );
  }

  removeFile(slot: CoverLetterFileSlot): Promise<ApiResult<CoverLetterLayout>> {
    return apiCall(() =>
      this.api.DELETE('/api/cover-letter-layout/files/{slot}', { params: { path: { slot } } }),
    );
  }

  /** A PDF with a sample letter in the saved layout. */
  async sample(): Promise<ApiResult<Blob>> {
    // the OpenAPI document does not describe the PDF body
    return (await apiCall(() =>
      this.api.POST('/api/cover-letter-layout/sample', { parseAs: 'blob' }),
    )) as ApiResult<Blob>;
  }
}
