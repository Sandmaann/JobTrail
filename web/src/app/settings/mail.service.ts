import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type MailStatus = components['schemas']['MailStatus'];
export type MailRunSummary = components['schemas']['MailRunSummary'];
export type MailSenders = components['schemas']['MailSendersDto'];

/** The alert mail source: state of the worker's mailbox runs, the sender allowlist and reprocessing. */
@Injectable({ providedIn: 'root' })
export class MailService {
  private readonly api = inject(API_CLIENT);

  status(): Promise<ApiResult<MailStatus>> {
    return apiCall(() => this.api.GET('/api/mail/status'));
  }

  senders(): Promise<ApiResult<MailSenders>> {
    return apiCall(() => this.api.GET('/api/mail/senders'));
  }

  updateSenders(allowedSenders: string[], aliasDomains: string[]): Promise<ApiResult<MailSenders>> {
    return apiCall(() =>
      this.api.PUT('/api/mail/senders', { body: { allowedSenders, aliasDomains } }),
    );
  }

  /** The worker reads the "not recognized" mails again within a minute. */
  reprocess(): Promise<ApiResult<MailStatus>> {
    return apiCall(() => this.api.POST('/api/mail/reprocess'));
  }
}
