import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { configuredInstallation, FakeApiClient } from '../testing/fake-api-client';
import { LoginPage } from './login-page';

async function render(api: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [LoginPage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: api.asClient() }],
  });
  const fixture = TestBed.createComponent(LoginPage);
  await fixture.whenStable();
  const element = fixture.nativeElement as HTMLElement;
  const type = (selector: string, value: string) => {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const submit = async () => {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  return { fixture, element, type, submit };
}

describe('LoginPage', () => {
  it('shows the app name above the form', async () => {
    const { element } = await render(configuredInstallation(false));

    expect(element.querySelector('.brand')?.textContent?.trim()).toBe(de.app.name);
  });

  it('does not call the API with an invalid form', async () => {
    const api = configuredInstallation(false);
    const { element, submit } = await render(api);

    await submit();

    expect(api.calls.some((c) => c.path === '/api/auth/login')).toBe(false);
    expect(element.textContent).toContain(de.auth.errors.required);
  });

  it('logs in and navigates to the start page', async () => {
    const api = configuredInstallation(false).on('POST', '/api/auth/login', { status: 204 });
    const { type, submit } = await render(api);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    type('input[type=email]', 'alex@example.org');
    type('input[type=password]', 'correct horse battery');
    await submit();

    expect(navigate).toHaveBeenCalledWith('/');
  });

  it('shows a German message for wrong credentials', async () => {
    const api = configuredInstallation(false).on('POST', '/api/auth/login', {
      status: 401,
      error: { code: 'invalid_credentials' },
    });
    const { element, type, submit } = await render(api);

    type('input[type=email]', 'alex@example.org');
    type('input[type=password]', 'wrong password');
    await submit();

    expect(element.querySelector('[role=alert]')?.textContent).toContain(
      de.auth.errors.invalidCredentials,
    );
  });
});
