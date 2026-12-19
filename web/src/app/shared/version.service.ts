import { Injectable, inject } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from './api-result';

export type AppVersion = components['schemas']['AppVersion'];

/** Where the update steps are explained (general guide; it points Synology users to their own). */
export const updateGuideUrl =
  'https://github.com/Sandmaann/JobTrail/blob/main/docs/installation.md#update';

const hiddenKey = 'jobtrail.update-hint.hidden';

/** Running version and newest release; the server asks GitHub at most once a day. */
@Injectable({ providedIn: 'root' })
export class VersionService {
  private readonly api = inject(API_CLIENT);

  get(): Promise<ApiResult<AppVersion>> {
    return apiCall(() => this.api.GET('/api/version'));
  }

  /** The hint for this version was hidden; it comes back with the next version. */
  isHidden(version: string): boolean {
    return localStorage.getItem(hiddenKey) === version;
  }

  hide(version: string): void {
    localStorage.setItem(hiddenKey, version);
  }
}
