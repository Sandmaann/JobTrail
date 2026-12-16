import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import type { ApplicationResponse } from '../applications/applications.service';
import { apiCall, type ApiResult } from '../shared/api-result';

export type ReplyDraft = components['schemas']['ReplyDraftResponse'];
export type ReplySuggestions = components['schemas']['ReplySuggestions'];
export type CompleteReplyInput = components['schemas']['CompleteReplyInput'];

/** Same limits as the API. */
export const replyTextLimits = { message: 20000, instructions: 2000, body: 20000 } as const;

/** Replies to incoming messages of an application: AI draft and recording the completed reply. */
@Injectable({ providedIn: 'root' })
export class ReplyService {
  private readonly api = inject(API_CLIENT);

  /** Drafts a reply with suggestions for the history; nothing is stored. */
  draft(id: string, message: string, instructions: string | null): Promise<ApiResult<ReplyDraft>> {
    return apiCall(() =>
      this.api.POST('/api/applications/{id}/reply-draft', {
        params: { path: { id } },
        body: { message, instructions },
      }),
    );
  }

  /** Records the incoming message and the reply as linked history entries and changes the status, in one step. */
  complete(id: string, input: CompleteReplyInput): Promise<ApiResult<ApplicationResponse>> {
    return apiCall(() =>
      this.api.POST('/api/applications/{id}/reply-complete', {
        params: { path: { id } },
        body: input,
      }),
    );
  }
}
