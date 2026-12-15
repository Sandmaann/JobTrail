import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';
import { startOfDay } from '../ai-log/ai-log.service';

export type ApiTokenSummary = components['schemas']['ApiTokenSummary'];
export type ApiTokenScope = components['schemas']['ApiTokenScope'];
export type CreatedApiToken = components['schemas']['CreatedApiToken'];
export type McpFunction = components['schemas']['McpFunction'];
export type McpFunctionInfo = components['schemas']['McpFunctionInfo'];

export type ExpiryChoice = 'oneYear' | 'custom' | 'never';

/** Expiry timestamp for the choice: one year from now, end of the chosen local day, or none. */
export function expiresAt(
  choice: ExpiryChoice,
  customDate: string,
  now: Date = new Date(),
): string | null {
  switch (choice) {
    case 'oneYear': {
      const expires = new Date(now);
      expires.setFullYear(expires.getFullYear() + 1);
      return expires.toISOString();
    }
    case 'custom':
      return customDate ? startOfDay(customDate, 1) : null;
    case 'never':
      return null;
  }
}

/** Personal API tokens (browser extension, MCP server). */
@Injectable({ providedIn: 'root' })
export class ApiTokensService {
  private readonly api = inject(API_CLIENT);

  list(): Promise<ApiResult<ApiTokenSummary[]>> {
    return apiCall(() => this.api.GET('/api/tokens'));
  }

  create(
    name: string,
    scope: ApiTokenScope,
    expiresAt: string | null,
    mcpFunctions: McpFunction[] = [],
  ): Promise<ApiResult<CreatedApiToken>> {
    return apiCall(() =>
      this.api.POST('/api/tokens', { body: { name, scope, expiresAt, mcpFunctions } }),
    );
  }

  /** All MCP functions with their kind, in display order. */
  mcpFunctions(): Promise<ApiResult<McpFunctionInfo[]>> {
    return apiCall(() => this.api.GET('/api/tokens/mcp-functions'));
  }

  setMcpFunctions(id: string, mcpFunctions: McpFunction[]): Promise<ApiResult<ApiTokenSummary>> {
    return apiCall(() =>
      this.api.PUT('/api/tokens/{id}/mcp-functions', {
        params: { path: { id } },
        body: { mcpFunctions },
      }),
    );
  }

  revoke(id: string): Promise<ApiResult<unknown>> {
    return apiCall(() => this.api.POST('/api/tokens/{id}/revoke', { params: { path: { id } } }));
  }
}
