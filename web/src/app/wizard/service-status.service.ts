import { inject, Injectable } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import type { components } from '../api/schema';
import { apiCall, type ApiResult } from '../shared/api-result';

export type ServiceStatus = components['schemas']['ServiceStatus'];

/** Which services with keys are set up on the server. */
@Injectable({ providedIn: 'root' })
export class ServiceStatusService {
  private readonly api = inject(API_CLIENT);

  get(): Promise<ApiResult<ServiceStatus>> {
    return apiCall(() => this.api.GET('/api/services'));
  }
}
