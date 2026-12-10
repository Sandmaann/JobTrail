import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type AiLogPage = components['schemas']['AiLogPage'];
export type AiLogSummary = components['schemas']['AiLogSummary'];
export type AiLogEntry = components['schemas']['AiLogEntry'];

export interface AiLogFilter {
  purpose: string | null;
  succeeded: boolean | null;
  /** Local date (YYYY-MM-DD), inclusive. */
  from: string | null;
  /** Local date (YYYY-MM-DD), inclusive. */
  to: string | null;
  page: number;
  pageSize: number;
}

/** Start of a local day as ISO timestamp with offset. */
export function startOfDay(iso: string, addDays = 0): string {
  const [year, month, day] = iso.split('-').map(Number);
  return new Date(year, month - 1, day + addDays).toISOString();
}

/** Route for the record an AI call belongs to, or null if there is no page for it. */
export function relatedLink(type: string | null | undefined, id: string | null | undefined) {
  if (!type || !id) {
    return null;
  }
  const routes: Record<string, string> = {
    JobPosting: '/postings',
    JobApplication: '/applications',
    Company: '/companies',
  };
  return routes[type] ? [routes[type], id] : null;
}

/** The AI log: what was sent to the AI and what came back. */
@Injectable({ providedIn: 'root' })
export class AiLogService {
  private readonly api = inject(API_CLIENT);

  list(filter: AiLogFilter): Promise<ApiResult<AiLogPage>> {
    return apiCall(() =>
      this.api.GET('/api/ai/log', {
        params: {
          query: {
            purpose: filter.purpose ?? undefined,
            succeeded: filter.succeeded ?? undefined,
            from: filter.from ? startOfDay(filter.from) : undefined,
            to: filter.to ? startOfDay(filter.to, 1) : undefined,
            page: filter.page,
            pageSize: filter.pageSize,
          },
        },
      }),
    );
  }

  get(id: string): Promise<ApiResult<AiLogEntry>> {
    return apiCall(() => this.api.GET('/api/ai/log/{id}', { params: { path: { id } } }));
  }

  deleteAll(): Promise<ApiResult<unknown>> {
    return apiCall(() => this.api.DELETE('/api/ai/log'));
  }
}
