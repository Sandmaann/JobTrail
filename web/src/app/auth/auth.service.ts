import { computed, inject, Injectable, signal } from '@angular/core';
import { API_CLIENT } from '../api/api-client';

export const MIN_PASSWORD_LENGTH = 12;

/** Outcome of login and setup; error codes match the API's ProblemDetails `code`. */
export type AuthResult =
  | 'ok'
  | 'invalid_credentials'
  | 'locked_out'
  | 'setup_completed'
  | 'invalid_input'
  | 'network'
  | 'unknown';

interface ProblemWithCode {
  code?: string;
}

const knownCodes: readonly AuthResult[] = ['invalid_credentials', 'locked_out', 'setup_completed'];

/** Session state of the single user, backed by the cookie the API sets. */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly api = inject(API_CLIENT);
  private readonly _email = signal<string | null>(null);
  private readonly _setupRequired = signal(false);
  private loading: Promise<void> | null = null;

  readonly email = this._email.asReadonly();
  readonly setupRequired = this._setupRequired.asReadonly();
  readonly isLoggedIn = computed(() => this._email() !== null);

  /** Loads setup status and session once; guards await this before deciding. */
  ensureLoaded(): Promise<void> {
    this.loading ??= this.load().catch((error: unknown) => {
      this.loading = null;
      throw error;
    });
    return this.loading;
  }

  async login(email: string, password: string, rememberMe: boolean): Promise<AuthResult> {
    return this.run(async () => {
      const { error, response } = await this.api.POST('/api/auth/login', {
        body: { email, password, rememberMe },
      });
      if (response.ok) {
        await this.refreshUser();
        return 'ok';
      }
      return toResult(error);
    });
  }

  async setup(email: string, password: string): Promise<AuthResult> {
    return this.run(async () => {
      const { error, response } = await this.api.POST('/api/setup', { body: { email, password } });
      if (response.ok) {
        this._setupRequired.set(false);
        await this.refreshUser();
        return 'ok';
      }
      if (response.status === 400) {
        return 'invalid_input';
      }
      return toResult(error);
    });
  }

  async logout(): Promise<void> {
    await this.api.POST('/api/auth/logout');
    this._email.set(null);
  }

  private async load(): Promise<void> {
    const { data } = await this.api.GET('/api/setup/status');
    this._setupRequired.set(data?.setupRequired ?? false);
    if (!this._setupRequired()) {
      await this.refreshUser();
    }
  }

  private async refreshUser(): Promise<void> {
    const { data } = await this.api.GET('/api/auth/me');
    this._email.set(data?.email ?? null);
  }

  private async run(action: () => Promise<AuthResult>): Promise<AuthResult> {
    try {
      return await action();
    } catch {
      return 'network';
    }
  }
}

function toResult(error: unknown): AuthResult {
  const code = (error as ProblemWithCode | undefined)?.code;
  return knownCodes.find((known) => known === code) ?? 'unknown';
}
