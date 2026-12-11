import type { components } from '../api/schema';
import { texts } from '../texts.ts';

export type CapturePreview = components['schemas']['CapturePreview'];
export type CaptureRequest = components['schemas']['CaptureRequest'];
export type CaptureResult = components['schemas']['CaptureResult'];
export type CaptureKnownResult = components['schemas']['CaptureKnownResult'];

/** The fields the user can change in the popup. */
export interface EditedFields {
  company: string;
  title: string;
  location: string;
  remote: string;
  salary: string;
}

const orNull = (value: string | null | undefined) => (value?.trim() ? value.trim() : null);

/**
 * The request to save the reviewed preview. The known company is used only while its name is unchanged; the known
 * posting gets the sighting only then and when the user keeps "add to known posting" on (as in the web app).
 */
export function toCaptureRequest(
  preview: CapturePreview,
  fields: EditedFields,
  addToKnown: boolean,
  withApplication: boolean,
): CaptureRequest {
  const company = fields.company.trim();
  const sameCompany = preview.existingCompany?.name === company;
  return {
    companyName: company,
    companyId: sameCompany ? preview.existingCompany!.id : null,
    existingPostingId: sameCompany && addToKnown ? (preview.existingPosting?.id ?? null) : null,
    title: fields.title.trim(),
    location: orNull(fields.location),
    remote: orNull(fields.remote),
    salary: orNull(fields.salary),
    description: preview.draft.description ?? null,
    source: preview.draft.source ?? null,
    url: preview.draft.url ?? null,
    aiLogId: preview.aiLogId,
    application: withApplication ? { status: 'Preparing' } : null,
  };
}

/** Text for a failed API call, from the HTTP status and the problem's `code`; null status means no response. */
export function errorText(status: number | null, error: unknown): string {
  const e = texts.popup.errors;
  const code =
    error && typeof error === 'object' && 'code' in error
      ? String((error as { code: unknown }).code)
      : null;
  if (status === null) {
    return e.unreachable;
  }
  switch (code) {
    case 'capture_not_a_posting':
      return e.notAPosting;
    case 'ai_unavailable':
      return e.aiUnavailable;
    case 'ai_rate_limited':
      return e.aiRateLimited;
    case 'ai_timeout':
      return e.aiTimeout;
  }
  switch (status) {
    case 401:
      return e.unauthorized;
    case 403:
      return e.forbidden;
    case 400:
      return e.invalid;
    default:
      return e.unknown;
  }
}

/** Page of the saved record in the JobTrail web app. */
export function recordUrl(serverUrl: string, result: CaptureResult): string {
  return result.applicationId
    ? `${serverUrl}/applications/${result.applicationId}`
    : `${serverUrl}/postings/${result.postingId}`;
}

export function savedText(result: CaptureResult): string {
  if (result.applicationId) {
    return texts.popup.savedApplication;
  }
  return result.postingCreated ? texts.popup.savedPosting : texts.popup.savedSighting;
}
