import { TestBed } from '@angular/core/testing';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import {
  configuredInstallation,
  FakeApiClient,
  freshInstallation,
} from '../testing/fake-api-client';
import { authGuard, loginGuard, setupGuard } from './auth.guards';

async function run(guard: CanActivateFn, api: FakeApiClient): Promise<string | true> {
  TestBed.configureTestingModule({
    providers: [{ provide: API_CLIENT, useValue: api.asClient() }],
  });
  const result = await TestBed.runInInjectionContext(() => guard(null!, null!));
  if (result === true) {
    return true;
  }
  return TestBed.inject(Router).serializeUrl(result as UrlTree);
}

describe('auth guards', () => {
  describe('authGuard', () => {
    it('sends a fresh installation to the setup', async () => {
      expect(await run(authGuard, freshInstallation())).toBe('/setup');
    });

    it('sends visitors without session to the login', async () => {
      expect(await run(authGuard, configuredInstallation(false))).toBe('/login');
    });

    it('lets signed-in users pass', async () => {
      expect(await run(authGuard, configuredInstallation(true))).toBe(true);
    });
  });

  describe('setupGuard', () => {
    it('allows the setup only while it is required', async () => {
      expect(await run(setupGuard, freshInstallation())).toBe(true);
    });

    it('sends to the login once setup is done', async () => {
      expect(await run(setupGuard, configuredInstallation(false))).toBe('/login');
    });
  });

  describe('loginGuard', () => {
    it('shows the login without session', async () => {
      expect(await run(loginGuard, configuredInstallation(false))).toBe(true);
    });

    it('skips the login with a session', async () => {
      expect(await run(loginGuard, configuredInstallation(true))).toBe('/');
    });

    it('sends to the setup on a fresh installation', async () => {
      expect(await run(loginGuard, freshInstallation())).toBe('/setup');
    });
  });
});
