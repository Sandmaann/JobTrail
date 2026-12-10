import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import {
  configuredInstallation,
  FakeApiClient,
  freshInstallation,
} from '../testing/fake-api-client';
import { AuthService } from './auth.service';

function setup(api: FakeApiClient): AuthService {
  TestBed.configureTestingModule({
    providers: [{ provide: API_CLIENT, useValue: api.asClient() }],
  });
  return TestBed.inject(AuthService);
}

describe('AuthService', () => {
  it('reports a required setup on a fresh installation', async () => {
    const auth = setup(freshInstallation());

    await auth.ensureLoaded();

    expect(auth.setupRequired()).toBe(true);
    expect(auth.isLoggedIn()).toBe(false);
  });

  it('restores an existing session', async () => {
    const auth = setup(configuredInstallation(true));

    await auth.ensureLoaded();

    expect(auth.isLoggedIn()).toBe(true);
    expect(auth.email()).toBe('alex@example.org');
  });

  it('loads only once', async () => {
    const api = configuredInstallation(false);
    const auth = setup(api);

    await Promise.all([auth.ensureLoaded(), auth.ensureLoaded()]);

    expect(api.calls.filter((c) => c.path === '/api/setup/status').length).toBe(1);
  });

  it('logs in and loads the user', async () => {
    const api = configuredInstallation(false);
    const auth = setup(api);
    api.on('POST', '/api/auth/login', () => {
      api.on('GET', '/api/auth/me', { status: 200, data: { email: 'alex@example.org' } });
      return { status: 204 };
    });

    const result = await auth.login('alex@example.org', 'correct horse battery', true);

    expect(result).toBe('ok');
    expect(auth.isLoggedIn()).toBe(true);
    expect(api.calls.find((c) => c.path === '/api/auth/login')?.body).toEqual({
      email: 'alex@example.org',
      password: 'correct horse battery',
      rememberMe: true,
    });
  });

  it.each([
    ['invalid_credentials', 'invalid_credentials'],
    ['locked_out', 'locked_out'],
    ['something_else', 'unknown'],
  ])('maps the error code %s to %s', async (code, expected) => {
    const api = configuredInstallation(false).on('POST', '/api/auth/login', {
      status: 401,
      error: { code },
    });
    const auth = setup(api);

    expect(await auth.login('alex@example.org', 'wrong', false)).toBe(expected);
  });

  it('reports network errors', async () => {
    const api = configuredInstallation(false).on('POST', '/api/auth/login', () => {
      throw new TypeError('Failed to fetch');
    });
    const auth = setup(api);

    expect(await auth.login('alex@example.org', 'pw', false)).toBe('network');
  });

  it('completes the setup and signs in', async () => {
    const api = freshInstallation();
    const auth = setup(api);
    await auth.ensureLoaded();
    api.on('POST', '/api/setup', () => {
      api.on('GET', '/api/auth/me', { status: 200, data: { email: 'alex@example.org' } });
      return { status: 204 };
    });

    const result = await auth.setup('alex@example.org', 'correct horse battery');

    expect(result).toBe('ok');
    expect(auth.setupRequired()).toBe(false);
    expect(auth.isLoggedIn()).toBe(true);
  });

  it('reports rejected setup input', async () => {
    const api = freshInstallation().on('POST', '/api/setup', {
      status: 400,
      error: { errors: {} },
    });
    const auth = setup(api);

    expect(await auth.setup('alex@example.org', 'short')).toBe('invalid_input');
  });

  it('logs out', async () => {
    const api = configuredInstallation(true).on('POST', '/api/auth/logout', { status: 204 });
    const auth = setup(api);
    await auth.ensureLoaded();

    await auth.logout();

    expect(auth.isLoggedIn()).toBe(false);
  });
});
