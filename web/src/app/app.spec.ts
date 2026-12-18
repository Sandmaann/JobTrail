import { BreakpointObserver, type BreakpointState } from '@angular/cdk/layout';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from './api/api-client';
import { App } from './app';
import { compactQuery } from './shared/breakpoints';
import { AuthService } from './auth/auth.service';
import { de } from './i18n/de';
import { navGroups, primaryNavItems } from './nav-items';
import { configuredInstallation, FakeApiClient } from './testing/fake-api-client';

function fakeBreakpoints(compact: boolean): Partial<BreakpointObserver> {
  return {
    isMatched: (query: string | readonly string[]) => compact && query === compactQuery,
    observe: () => of({ matches: compact, breakpoints: {} } satisfies BreakpointState),
  };
}

async function render(api: FakeApiClient, compact = false) {
  localStorage.removeItem('shukatsu.nav-collapsed');
  TestBed.configureTestingModule({
    imports: [App],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: api.asClient() },
      { provide: BreakpointObserver, useValue: fakeBreakpoints(compact) },
    ],
  });
  await TestBed.inject(AuthService).ensureLoaded();
  const fixture = TestBed.createComponent(App);
  await fixture.whenStable();
  return { fixture, element: fixture.nativeElement as HTMLElement };
}

function withInboxCount(count: number): FakeApiClient {
  return configuredInstallation(true).on('GET', '/api/postings/inbox/count', {
    status: 200,
    data: { new: count },
  });
}

describe('App', () => {
  it('contains a router outlet for the pages', async () => {
    const { element } = await render(configuredInstallation(false));
    expect(element.querySelector('router-outlet')).not.toBeNull();
  });

  it('shows no navigation without a session', async () => {
    const { element } = await render(configuredInstallation(false));
    expect(element.querySelector('nav')).toBeNull();
    expect(element.querySelector('button.account')).toBeNull();
  });

  it('shows the grouped side navigation on wide screens', async () => {
    const { element } = await render(configuredInstallation(true));
    const sidebar = element.querySelector('nav.sidebar');
    expect(sidebar?.textContent).toContain(de.app.name);
    expect(element.querySelectorAll('.group-label').length).toBe(navGroups.length);
    const items = navGroups.flatMap((g) => g.items);
    expect(element.querySelectorAll('nav.sidebar a.nav-item').length).toBe(items.length);
    expect(element.querySelector('nav.bottom-bar')).toBeNull();
  });

  it('collapses the side navigation to icons and remembers it', async () => {
    const { fixture, element } = await render(configuredInstallation(true));
    element.querySelector<HTMLButtonElement>('button.collapse')!.click();
    await fixture.whenStable();
    expect(element.querySelector('nav.sidebar')?.classList).toContain('collapsed');
    expect(element.querySelector('.group-label')).toBeNull();
    expect(localStorage.getItem('shukatsu.nav-collapsed')).toBe('true');
  });

  it('shows a bottom bar with the main targets on small screens', async () => {
    const { element } = await render(configuredInstallation(true), true);
    expect(element.querySelector('nav.sidebar')).toBeNull();
    expect(element.querySelector('header.topbar')?.textContent).toContain(de.app.name);
    const links = element.querySelectorAll('nav.bottom-bar a.bottom-item');
    expect(links.length).toBe(primaryNavItems.length);
    expect(element.querySelector('nav.bottom-bar .more')?.textContent).toContain(de.nav.more);
  });

  it('shows the number of new postings next to the inbox link', async () => {
    for (const compact of [false, true]) {
      TestBed.resetTestingModule();
      const { fixture, element } = await render(withInboxCount(7), compact);
      await new Promise((resolve) => setTimeout(resolve));
      await fixture.whenStable();

      const link = element.querySelector('a.inbox-link');
      expect(link?.textContent).toContain(de.nav.inbox);
      expect(link?.querySelector('.badge')?.textContent?.trim()).toBe('7');
    }
  });

  it('offers the theme switch and logout in the account menu', async () => {
    const { fixture, element } = await render(configuredInstallation(true));
    element.querySelector<HTMLButtonElement>('button.account')!.click();
    await fixture.whenStable();
    const menu = document.querySelector('.mat-mdc-menu-panel');
    expect(menu?.querySelectorAll('.theme-option').length).toBe(3);
    expect(menu?.textContent).toContain(de.auth.logout);
  });
});
