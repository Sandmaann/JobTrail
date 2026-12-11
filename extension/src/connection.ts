import { createApiClient } from './api/client.ts';
import type { Settings } from './settings.ts';

export type ConnectionResult = 'ok' | 'unauthorized' | 'forbidden' | 'unreachable' | 'error';

/** Checks server URL and token with the cheapest capture call (known check for a placeholder link, no AI). */
export async function testConnection(
  settings: Settings,
  fetchImpl?: (request: Request) => Promise<Response>,
): Promise<ConnectionResult> {
  const client = createApiClient(settings.serverUrl, settings.token, fetchImpl);
  try {
    const { response } = await client.GET('/api/capture/known', {
      params: { query: { url: 'https://example.invalid/' } },
    });
    switch (response.status) {
      case 200:
        return 'ok';
      case 401:
        return 'unauthorized';
      case 403:
        return 'forbidden';
      default:
        return 'error';
    }
  } catch {
    return 'unreachable';
  }
}
