import { ApiClient } from '../api/api-client';

export interface FakeResponse {
  status: number;
  data?: unknown;
  error?: unknown;
}

type Handler = (body: unknown) => FakeResponse | Promise<FakeResponse>;

/**
 * Minimal stand-in for the openapi-fetch client: routes `METHOD path` to handlers and records calls.
 * Unknown routes answer 404.
 */
export class FakeApiClient {
  readonly calls: { method: string; path: string; body: unknown }[] = [];
  private readonly handlers = new Map<string, Handler>();

  on(method: 'GET' | 'POST', path: string, handler: Handler | FakeResponse): this {
    this.handlers.set(`${method} ${path}`, typeof handler === 'function' ? handler : () => handler);
    return this;
  }

  asClient(): ApiClient {
    const call = (method: string) => async (path: string, init?: { body?: unknown }) => {
      this.calls.push({ method, path, body: init?.body });
      const handler = this.handlers.get(`${method} ${path}`);
      const result = handler ? await handler(init?.body) : { status: 404 };
      const ok = result.status >= 200 && result.status < 300;
      return {
        data: ok ? result.data : undefined,
        error: ok ? undefined : (result.error ?? {}),
        response: { ok, status: result.status } as Response,
      };
    };
    return { GET: call('GET'), POST: call('POST') } as unknown as ApiClient;
  }
}

/** A fresh installation: setup required, nobody logged in. */
export function freshInstallation(): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/setup/status', { status: 200, data: { setupRequired: true } })
    .on('GET', '/api/auth/me', { status: 401 });
}

/** Setup done; `loggedIn` controls whether /api/auth/me returns a user. */
export function configuredInstallation(loggedIn: boolean): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/setup/status', { status: 200, data: { setupRequired: false } })
    .on(
      'GET',
      '/api/auth/me',
      loggedIn ? { status: 200, data: { email: 'alex@example.org' } } : { status: 401 },
    );
}
