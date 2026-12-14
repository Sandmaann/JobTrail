import createClient from 'openapi-fetch';
import type { paths } from './schema';

/** Typed client for the JobTrail API, generated from the OpenAPI document (`npm run generate:api`). */
export type ApiClient = ReturnType<typeof createClient<paths>>;

/** A client for the given server that authenticates with a personal API token. */
export function createApiClient(
  baseUrl: string,
  token: string,
  fetchImpl: (request: Request) => Promise<Response> = (request) => fetch(request),
): ApiClient {
  return createClient<paths>({
    baseUrl: baseUrl.replace(/\/+$/, ''),
    headers: { Authorization: `Bearer ${token}` },
    fetch: fetchImpl,
  });
}
