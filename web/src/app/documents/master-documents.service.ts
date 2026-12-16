import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type MasterDocument = components['schemas']['MasterDocumentDto'];
export type MasterDocumentVersion = components['schemas']['MasterDocumentVersionDto'];
export type MasterDocumentKind = components['schemas']['MasterDocumentKind'];
export type MasterDocumentInput = components['schemas']['MasterDocumentInput'];

/** All kinds in display order. */
export const masterDocumentKinds: readonly MasterDocumentKind[] = [
  'Cv',
  'CoverLetterTemplate',
  'Reference',
  'Certificate',
  'Profile',
  'Other',
];

/** Link to the file of a version: shown in the browser, or downloaded with `download`. */
export function versionFileUrl(documentId: string, versionId: string, download = false): string {
  const url = `/api/master-documents/${documentId}/versions/${versionId}/file`;
  return download ? `${url}?download=true` : url;
}

/** Whether the browser can show the file itself (PDF and images); Word files are downloaded. */
export function canView(version: MasterDocumentVersion): boolean {
  return version.contentType === 'application/pdf' || version.contentType.startsWith('image/');
}

/** File size for display, e.g. `850 KB` or `1,2 MB`. */
export function formatSize(bytes: number): string {
  if (bytes < 1024 * 1024) {
    return `${Math.max(1, Math.round(bytes / 1024))} KB`;
  }
  return `${(bytes / 1024 / 1024).toLocaleString('de-DE', { maximumFractionDigits: 1 })} MB`;
}

/** Master documents (CV, references …) and their versions. Uploads are sent as multipart forms. */
@Injectable({ providedIn: 'root' })
export class MasterDocumentsService {
  private readonly api = inject(API_CLIENT);

  list(): Promise<ApiResult<MasterDocument[]>> {
    return apiCall(() => this.api.GET('/api/master-documents'));
  }

  create(input: MasterDocumentInput, file: File): Promise<ApiResult<MasterDocument>> {
    const form = new FormData();
    form.append('file', file, file.name);
    form.append('name', input.name);
    form.append('kind', input.kind);
    form.append('selectedByDefault', String(input.selectedByDefault));
    return apiCall(() =>
      // openapi-fetch passes FormData through; the browser sets the multipart boundary
      this.api.POST('/api/master-documents', { body: form as never }),
    );
  }

  addVersion(id: string, file: File): Promise<ApiResult<MasterDocument>> {
    const form = new FormData();
    form.append('file', file, file.name);
    return apiCall(() =>
      this.api.POST('/api/master-documents/{id}/versions', {
        params: { path: { id } },
        body: form as never,
      }),
    );
  }

  update(id: string, input: MasterDocumentInput): Promise<ApiResult<MasterDocument>> {
    return apiCall(() =>
      this.api.PUT('/api/master-documents/{id}', { params: { path: { id } }, body: input }),
    );
  }

  delete(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() =>
      this.api.DELETE('/api/master-documents/{id}', { params: { path: { id } } }),
    );
  }
}
