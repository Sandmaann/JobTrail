import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type DocumentPackage = components['schemas']['DocumentPackageDto'];
export type PackageFile = components['schemas']['PackageFileDto'];
export type CreatePackageInput = components['schemas']['CreatePackageInput'];
export type CreatedPackage = components['schemas']['CreatePackageResponse'];
export type CoverLetterPdfInput = components['schemas']['CoverLetterPdfInput'];

/** Link to a file of a package: shown in the browser, or downloaded with `download`. */
export function packageFileUrl(packageId: string, fileId: string, download = false): string {
  const url = `/api/packages/${packageId}/files/${fileId}`;
  return download ? `${url}?download=true` : url;
}

export function packageZipUrl(packageId: string): string {
  return `/api/packages/${packageId}/zip`;
}

/** Full network path of a package folder, with the separators of the prefix (`\\NAS\…` or `smb://nas/…`). */
export function networkFolderPath(prefix: string, folderPath: string): string {
  return prefix.includes('\\')
    ? `${prefix}\\${folderPath.replaceAll('/', '\\')}`
    : `${prefix}/${folderPath}`;
}

/** Document packages of an application: create, add files, mark as sent. */
@Injectable({ providedIn: 'root' })
export class PackagesService {
  private readonly api = inject(API_CLIENT);

  list(applicationId: string): Promise<ApiResult<DocumentPackage[]>> {
    return apiCall(() =>
      this.api.GET('/api/applications/{applicationId}/packages', {
        params: { path: { applicationId } },
      }),
    );
  }

  create(applicationId: string, input: CreatePackageInput): Promise<ApiResult<CreatedPackage>> {
    return apiCall(() =>
      this.api.POST('/api/applications/{applicationId}/packages', {
        params: { path: { applicationId } },
        body: input,
      }),
    );
  }

  addFile(id: string, file: File): Promise<ApiResult<DocumentPackage>> {
    const form = new FormData();
    form.append('file', file, file.name);
    return apiCall(() =>
      // openapi-fetch passes FormData through; the browser sets the multipart boundary
      this.api.POST('/api/packages/{id}/files', { params: { path: { id } }, body: form as never }),
    );
  }

  markSent(
    id: string,
    sent: boolean,
    addHistoryEntry: boolean,
  ): Promise<ApiResult<DocumentPackage>> {
    return apiCall(() =>
      this.api.PUT('/api/packages/{id}/sent', {
        params: { path: { id } },
        body: { sent, addHistoryEntry },
      }),
    );
  }

  /** The cover letter PDF as it would go into a package; nothing is stored. */
  async previewCoverLetter(
    applicationId: string,
    input: CoverLetterPdfInput,
  ): Promise<ApiResult<Blob>> {
    // the OpenAPI document does not describe the PDF body
    return (await apiCall(() =>
      this.api.POST('/api/applications/{id}/cover-letter/pdf', {
        params: { path: { id: applicationId } },
        body: input,
        parseAs: 'blob',
      }),
    )) as ApiResult<Blob>;
  }
}
