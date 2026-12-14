import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type ServerLogPage = components['schemas']['ServerLogPage'];
export type ServerLogItem = components['schemas']['ServerLogItem'];
export type ServerLogLevel = components['schemas']['ServerLogLevel'];
export type ServerLogSource = components['schemas']['ServerLogSource'];

export interface ServerLogFilter {
  minLevel: ServerLogLevel | null;
  source: ServerLogSource | null;
  category: string | null;
  page: number;
  pageSize: number;
}

/** Warnings and errors of the app and the worker. */
@Injectable({ providedIn: 'root' })
export class ServerLogService {
  private readonly api = inject(API_CLIENT);

  list(filter: ServerLogFilter): Promise<ApiResult<ServerLogPage>> {
    return apiCall(() =>
      this.api.GET('/api/server-log', {
        params: {
          query: {
            minLevel: filter.minLevel ?? undefined,
            source: filter.source ?? undefined,
            category: filter.category ?? undefined,
            page: filter.page,
            pageSize: filter.pageSize,
          },
        },
      }),
    );
  }

  deleteAll(): Promise<ApiResult<unknown>> {
    return apiCall(() => this.api.DELETE('/api/server-log'));
  }
}
