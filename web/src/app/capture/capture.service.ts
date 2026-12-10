import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type AiStatus = components['schemas']['AiStatus'];
export type CapturePreviewRequest = components['schemas']['CapturePreviewRequest'];
export type CapturePreview = components['schemas']['CapturePreview'];
export type CaptureDraft = components['schemas']['CaptureDraft'];
export type CaptureRequest = components['schemas']['CaptureRequest'];
export type CaptureResult = components['schemas']['CaptureResult'];

/** Capture of postings: AI status, preview (load, extract, known?) and save. */
@Injectable({ providedIn: 'root' })
export class CaptureService {
  private readonly api = inject(API_CLIENT);

  aiStatus(): Promise<ApiResult<AiStatus>> {
    return apiCall(() => this.api.GET('/api/ai/status'));
  }

  preview(request: CapturePreviewRequest): Promise<ApiResult<CapturePreview>> {
    return apiCall(() => this.api.POST('/api/capture/preview', { body: request }));
  }

  save(request: CaptureRequest): Promise<ApiResult<CaptureResult>> {
    return apiCall(() => this.api.POST('/api/capture', { body: request }));
  }
}
