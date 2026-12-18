import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type CalendarEntry = components['schemas']['CalendarEntry'];

/** Due next steps and history entries by date. */
@Injectable({ providedIn: 'root' })
export class CalendarService {
  private readonly api = inject(API_CLIENT);

  /** Entries from `from` to `to` (ISO dates, both inclusive). */
  list(from: string, to: string): Promise<ApiResult<CalendarEntry[]>> {
    return apiCall(() => this.api.GET('/api/calendar', { params: { query: { from, to } } }));
  }
}
