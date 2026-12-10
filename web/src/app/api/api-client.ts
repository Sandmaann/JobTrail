import { InjectionToken } from '@angular/core';
import createClient, { type Client } from 'openapi-fetch';
import type { paths } from './schema';

/** Typed client for the JobTrail API, generated from openapi/jobtrail.json (run `npm run generate:api`). */
export type ApiClient = Client<paths>;

export const API_CLIENT = new InjectionToken<ApiClient>('API_CLIENT', {
  providedIn: 'root',
  // Same origin: the Api serves the web app, the dev server proxies /api.
  factory: () => createClient<paths>({ baseUrl: '', credentials: 'same-origin' }),
});
