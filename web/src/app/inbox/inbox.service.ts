import { inject, Injectable, signal } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type InboxPosting = components['schemas']['InboxPosting'];
export type AiBudgets = components['schemas']['AiBudgetsResponse'];
export type AiBudgetStatus = components['schemas']['AiBudgetStatus'];
export type AiBudgetKind = AiBudgetStatus['kind'];
export type PostingStatus = InboxPosting['status'];

/** Postings fetched by the worker, their status, the AI scoring budget, and the count for the navigation. */
@Injectable({ providedIn: 'root' })
export class InboxService {
  private readonly api = inject(API_CLIENT);
  private readonly _newCount = signal<number | null>(null);

  /** New postings, for the navigation; null until loaded. */
  readonly newCount = this._newCount.asReadonly();

  list(dismissed: boolean, source: string | null): Promise<ApiResult<InboxPosting[]>> {
    return apiCall(() =>
      this.api.GET('/api/postings/inbox', {
        params: { query: { dismissed, ...(source ? { source } : {}) } },
      }),
    );
  }

  async refreshCount(): Promise<void> {
    const result = await apiCall(() => this.api.GET('/api/postings/inbox/count'));
    if (result.ok) {
      this._newCount.set(result.data.new);
    }
  }

  changeStatus(id: string, status: PostingStatus): Promise<ApiResult<unknown>> {
    return apiCall(() =>
      this.api.POST('/api/postings/{id}/status', { params: { path: { id } }, body: { status } }),
    );
  }

  budgets(): Promise<ApiResult<AiBudgets>> {
    return apiCall(() => this.api.GET('/api/ai-budgets'));
  }

  allowMore(kind: AiBudgetKind, count: number): Promise<ApiResult<AiBudgets>> {
    return apiCall(() =>
      this.api.POST('/api/ai-budgets/{kind}/more', { params: { path: { kind } }, body: { count } }),
    );
  }

  setTodayLimit(kind: AiBudgetKind, limit: number): Promise<ApiResult<AiBudgets>> {
    return apiCall(() =>
      this.api.PUT('/api/ai-budgets/{kind}/today-limit', {
        params: { path: { kind } },
        body: { limit },
      }),
    );
  }
}
