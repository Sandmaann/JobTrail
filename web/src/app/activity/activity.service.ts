import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';
import { startOfDay } from '../ai-log/ai-log.service';

export type ActivityPage = components['schemas']['ActivityPage'];
export type ActivitySummary = components['schemas']['ActivitySummary'];
export type ActivityChange = components['schemas']['ActivityChange'];
export type ActivityArea = components['schemas']['ActivityArea'];
export type ActivityAction = components['schemas']['ActivityAction'];

export const activityAreas: readonly ActivityArea[] = [
  'Application',
  'HistoryEntry',
  'Company',
  'Contact',
  'Posting',
  'Import',
  'Account',
  'ApiToken',
  'SearchProfile',
  'CoverLetterProfile',
  'CoverLetterLayout',
  'MasterDocument',
  'DocumentPackage',
];

export const activityActions: readonly ActivityAction[] = [
  'Created',
  'Changed',
  'StatusChanged',
  'Archived',
  'Restored',
  'Deleted',
  'Imported',
  'Captured',
  'LoggedIn',
  'LoginFailed',
  'Revoked',
  'Merged',
  'Moved',
  'Fetched',
];

export interface ActivityFilter {
  area?: ActivityArea | null;
  action?: ActivityAction | null;
  applicationId?: string | null;
  companyId?: string | null;
  /** Local date (YYYY-MM-DD), inclusive. */
  from?: string | null;
  /** Local date (YYYY-MM-DD), inclusive. */
  to?: string | null;
  search?: string | null;
  page: number;
  pageSize: number;
}

/** Route for the link of an activity entry, or null if the record no longer exists. */
export function activityLink(item: ActivitySummary): string[] | null {
  if (!item.linkTarget || !item.linkId) {
    return null;
  }
  const routes = { Application: '/applications', Company: '/companies', Posting: '/postings' };
  return [routes[item.linkTarget], item.linkId];
}

/** The activity history. */
@Injectable({ providedIn: 'root' })
export class ActivityService {
  private readonly api = inject(API_CLIENT);

  list(filter: ActivityFilter): Promise<ApiResult<ActivityPage>> {
    return apiCall(() =>
      this.api.GET('/api/activity', {
        params: {
          query: {
            area: filter.area ?? undefined,
            action: filter.action ?? undefined,
            applicationId: filter.applicationId ?? undefined,
            companyId: filter.companyId ?? undefined,
            from: filter.from ? startOfDay(filter.from) : undefined,
            to: filter.to ? startOfDay(filter.to, 1) : undefined,
            search: filter.search?.trim() || undefined,
            page: filter.page,
            pageSize: filter.pageSize,
          },
        },
      }),
    );
  }
}
