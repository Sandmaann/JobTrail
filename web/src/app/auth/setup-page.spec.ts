import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient, freshInstallation } from '../testing/fake-api-client';
import { SetupPage } from './setup-page';

async function render(api: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [SetupPage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: api.asClient() }],
  });
  const fixture = TestBed.createComponent(SetupPage);
  await fixture.whenStable();
  const element = fixture.nativeElement as HTMLElement;
  const fill = (email: string, password: string, repeat: string) => {
    const inputs = element.querySelectorAll<HTMLInputElement>('input');
    [email, password, repeat].forEach((value, i) => {
      inputs[i].value = value;
      inputs[i].dispatchEvent(new Event('input'));
      inputs[i].dispatchEvent(new Event('blur'));
    });
  };
  const submit = async () => {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  return { element, fill, submit };
}

describe('SetupPage', () => {
  it('requires passwords of at least 12 characters', async () => {
    const api = freshInstallation();
    const { element, fill, submit } = await render(api);

    fill('alex@example.org', 'short', 'short');
    await submit();

    expect(element.textContent).toContain(de.auth.errors.passwordTooShort);
    expect(api.calls.some((c) => c.path === '/api/setup')).toBe(false);
  });

  it('requires matching passwords', async () => {
    const api = freshInstallation();
    const { element, fill, submit } = await render(api);

    fill('alex@example.org', 'correct horse battery', 'correct horse batterz');
    await submit();

    expect(element.textContent).toContain(de.auth.errors.passwordMismatch);
    expect(api.calls.some((c) => c.path === '/api/setup')).toBe(false);
  });

  it('creates the user and opens the setup wizard', async () => {
    const api = freshInstallation().on('POST', '/api/setup', { status: 204 });
    const { fill, submit } = await render(api);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    fill('alex@example.org', 'correct horse battery', 'correct horse battery');
    await submit();

    expect(api.calls.find((c) => c.path === '/api/setup')?.body).toEqual({
      email: 'alex@example.org',
      password: 'correct horse battery',
    });
    expect(navigate).toHaveBeenCalledWith('/welcome');
  });

  it('goes to the login when the setup was already completed elsewhere', async () => {
    const api = freshInstallation().on('POST', '/api/setup', {
      status: 409,
      error: { code: 'setup_completed' },
    });
    const { fill, submit } = await render(api);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    fill('alex@example.org', 'correct horse battery', 'correct horse battery');
    await submit();

    expect(navigate).toHaveBeenCalledWith('/login');
  });
});
