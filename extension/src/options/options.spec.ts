import type { Settings } from '../settings.ts';
import { texts } from '../texts.ts';
import { renderOptions, type OptionsDeps } from './options.ts';

function fakeDeps(saved: Settings | null = null, overrides: Partial<OptionsDeps> = {}) {
  const deps = {
    load: vi.fn(async () => saved),
    save: vi.fn(async () => undefined),
    requestPermission: vi.fn(async () => true),
    removePermission: vi.fn(async () => undefined),
    test: vi.fn(async () => 'ok' as const),
    ...overrides,
  };
  return deps;
}

async function render(deps: OptionsDeps) {
  const root = document.createElement('main');
  await renderOptions(root, deps);
  const input = (name: string) => root.querySelector<HTMLInputElement>(`input[name=${name}]`)!;
  const type = (name: string, value: string) => {
    input(name).value = value;
    input(name).dispatchEvent(new Event('input'));
  };
  const submit = async () => {
    root.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await new Promise((resolve) => setTimeout(resolve));
  };
  const status = () => root.querySelector('.status')!.textContent;
  const warningShown = () => !root.querySelector<HTMLElement>('.warning')!.hidden;
  return { root, input, type, submit, status, warningShown };
}

describe('renderOptions', () => {
  it('shows the saved settings', async () => {
    const { input } = await render(
      fakeDeps({ serverUrl: 'https://jobtrail.example.org', token: 'jt_saved' }),
    );

    expect(input('serverUrl').value).toBe('https://jobtrail.example.org');
    expect(input('token').value).toBe('jt_saved');
    expect(input('token').type).toBe('password');
  });

  it('asks for access to the server only, saves and tests the connection', async () => {
    const deps = fakeDeps();
    const { type, submit, status, input } = await render(deps);

    type('serverUrl', 'https://jobtrail.example.org/');
    type('token', ' jt_new ');
    await submit();

    expect(deps.requestPermission).toHaveBeenCalledWith('https://jobtrail.example.org/*');
    const settings = { serverUrl: 'https://jobtrail.example.org', token: 'jt_new' };
    expect(deps.save).toHaveBeenCalledWith(settings);
    expect(deps.test).toHaveBeenCalledWith(settings);
    expect(status()).toBe(texts.options.results.ok);
    expect(input('serverUrl').value).toBe('https://jobtrail.example.org');
  });

  it('removes access to the previous server when the address changes', async () => {
    const deps = fakeDeps({ serverUrl: 'http://192.168.1.20:8080', token: 'jt_old' });
    const { type, submit } = await render(deps);

    type('serverUrl', 'https://jobtrail.example.org');
    await submit();

    expect(deps.removePermission).toHaveBeenCalledWith('http://192.168.1.20:8080/*');
  });

  it('rejects an invalid address or token without asking for permissions', async () => {
    const deps = fakeDeps();
    const { type, submit, status } = await render(deps);

    type('serverUrl', 'jobtrail.example.org');
    type('token', 'jt_x');
    await submit();
    expect(status()).toBe(texts.options.invalidUrl);

    type('serverUrl', 'https://jobtrail.example.org');
    type('token', 'secret');
    await submit();
    expect(status()).toBe(texts.options.invalidToken);

    expect(deps.requestPermission).not.toHaveBeenCalled();
    expect(deps.save).not.toHaveBeenCalled();
  });

  it('does not save when access is denied', async () => {
    const deps = fakeDeps(null, { requestPermission: vi.fn(async () => false) });
    const { type, submit, status } = await render(deps);

    type('serverUrl', 'https://jobtrail.example.org');
    type('token', 'jt_new');
    await submit();

    expect(status()).toBe(texts.options.permissionDenied);
    expect(deps.save).not.toHaveBeenCalled();
  });

  it('shows the result of a failed connection test', async () => {
    const deps = fakeDeps(null, { test: vi.fn(async () => 'unauthorized' as const) });
    const { type, submit, status } = await render(deps);

    type('serverUrl', 'https://jobtrail.example.org');
    type('token', 'jt_revoked');
    await submit();

    expect(status()).toBe(texts.options.results.unauthorized);
  });

  it('warns about unencrypted addresses outside the local network', async () => {
    const { type, warningShown } = await render(fakeDeps());

    type('serverUrl', 'http://192.168.1.20:8080');
    expect(warningShown()).toBe(false);

    type('serverUrl', 'http://jobtrail.example.org');
    expect(warningShown()).toBe(true);

    type('serverUrl', 'https://jobtrail.example.org');
    expect(warningShown()).toBe(false);
  });
});
