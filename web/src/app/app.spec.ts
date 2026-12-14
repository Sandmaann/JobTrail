import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { API_CLIENT } from './api/api-client';
import { App } from './app';
import { AuthService } from './auth/auth.service';
import { de } from './i18n/de';
import { configuredInstallation, FakeApiClient } from './testing/fake-api-client';

async function render(api: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [App],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: api.asClient() }],
  });
  await TestBed.inject(AuthService).ensureLoaded();
  const fixture = TestBed.createComponent(App);
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('App', () => {
  it('shows the app name in the toolbar', async () => {
    const element = await render(configuredInstallation(false));
    expect(element.querySelector('mat-toolbar')?.textContent).toContain(de.app.name);
  });

  it('contains a router outlet for the pages', async () => {
    const element = await render(configuredInstallation(false));
    expect(element.querySelector('router-outlet')).not.toBeNull();
  });

  it('shows the logout button only with a session', async () => {
    expect((await render(configuredInstallation(false))).textContent).not.toContain(de.auth.logout);
    TestBed.resetTestingModule();
    expect((await render(configuredInstallation(true))).textContent).toContain(de.auth.logout);
  });

  it('shows the number of new postings next to the inbox link', async () => {
    const api = configuredInstallation(true).on('GET', '/api/postings/inbox/count', {
      status: 200,
      data: { new: 7 },
    });
    const element = await render(api);
    await new Promise((resolve) => setTimeout(resolve));

    const link = element.querySelector('a.inbox-link');
    expect(link?.textContent).toContain(de.nav.inbox);
    expect(link?.querySelector('.badge')?.textContent?.trim()).toBe('7');
  });
});
