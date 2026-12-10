import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type ImportRequest = components['schemas']['ImportRequest'];
export type ImportPreview = components['schemas']['ImportPreview'];
export type ImportSummary = components['schemas']['ImportSummary'];
export type ImportProblem = components['schemas']['ImportProblem'];
export type ImportRowAction = components['schemas']['ImportRowAction'];
export type ImportApplicationRow = components['schemas']['ImportApplicationRow'];
export type ImportHistoryRow = components['schemas']['ImportHistoryRow'];

/** Preview and import of the spreadsheet tracker. */
@Injectable({ providedIn: 'root' })
export class ImportService {
  private readonly api = inject(API_CLIENT);

  preview(request: ImportRequest): Promise<ApiResult<ImportPreview>> {
    return apiCall(() => this.api.POST('/api/import/preview', { body: request }));
  }

  import(request: ImportRequest): Promise<ApiResult<ImportSummary>> {
    return apiCall(() => this.api.POST('/api/import', { body: request }));
  }
}

/** File content as base64, the JSON form of the API's byte arrays. */
export async function toBase64(file: Blob): Promise<string> {
  const bytes = new Uint8Array(await file.arrayBuffer());
  let binary = '';
  const chunk = 0x8000;
  for (let i = 0; i < bytes.length; i += chunk) {
    binary += String.fromCharCode(...bytes.subarray(i, i + chunk));
  }
  return btoa(binary);
}
