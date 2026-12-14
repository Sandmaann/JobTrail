import { TestBed } from '@angular/core/testing';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { SettingsPage } from './settings-page';
import { expiresAt, type ApiTokenSummary } from './api-tokens.service';

const active: ApiTokenSummary = {
  id: 'token-1',
  name: 'Firefox',
  scope: 'Capture',
  createdAt: '2026-12-01T10:00:00Z',
  expiresAt: '2027-12-01T10:00:00Z',
  lastUsedAt: '2026-12-05T09:30:00Z',
  revokedAt: null,
  isActive: true,
};

const revoked: ApiTokenSummary = {
  ...active,
  id: 'token-2',
  name: 'Old laptop',
  scope: 'Full',
  expiresAt: null,
  lastUsedAt: null,
  revokedAt: '2026-12-03T10:00:00Z',
  isActive: false,
};

async function render(fake: FakeApiClient, confirmed = true) {
  TestBed.configureTestingModule({
    imports: [SettingsPage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const open = vi
    .spyOn(TestBed.inject(MatDialog), 'open')
    .mockReturnValue({ afterClosed: () => of(confirmed) } as ReturnType<MatDialog['open']>);
  const copy = vi.spyOn(TestBed.inject(Clipboard), 'copy').mockReturnValue(true);
  const fixture = TestBed.createComponent(SettingsPage);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const type = async (name: string, value: string) => {
    const input = element.querySelector<HTMLInputElement>(`[formControlName=${name}]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };
  const submit = async () => {
    element.querySelector('form.create')!.dispatchEvent(new Event('submit'));
    await settle();
  };
  return { element, settle, type, submit, open, copy };
}

describe('SettingsPage', () => {
  it('links to the server log', async () => {
    const { element } = await render(
      new FakeApiClient().on('GET', '/api/tokens', { status: 200, data: [] }),
    );

    const link = element.querySelector<HTMLAnchorElement>('section.server-log a')!;
    expect(link.getAttribute('href')).toBe('/server-log');
    expect(link.textContent).toContain(de.settings.serverLog.open);
  });

  it('lists tokens with scope, dates and status', async () => {
    const fake = new FakeApiClient().on('GET', '/api/tokens', {
      status: 200,
      data: [active, revoked],
    });
    const { element } = await render(fake);

    const rows = element.querySelectorAll('tbody tr');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('Firefox');
    expect(rows[0].textContent).toContain(de.settings.tokens.scopes.Capture);
    expect(rows[0].textContent).toContain('01.12.2027');
    expect(rows[0].textContent).toContain(de.settings.tokens.status.active);
    expect(rows[0].querySelector('.revoke')).not.toBeNull();
    expect(rows[1].textContent).toContain(de.settings.tokens.scopes.Full);
    expect(rows[1].textContent).toContain(de.settings.tokens.never);
    expect(rows[1].textContent).toContain(de.settings.tokens.status.revoked);
    expect(rows[1].querySelector('.revoke')).toBeNull();
  });

  it('creates a token and shows its value once with a copy button', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/tokens', { status: 200, data: [] })
      .on('POST', '/api/tokens', {
        status: 200,
        data: { token: active, value: 'jt_secret-value' },
      });
    const { element, type, submit, copy, settle } = await render(fake);

    await type('name', 'Firefox');
    await submit();

    const body = fake.calls.find((c) => c.method === 'POST')!.body as {
      name: string;
      scope: string;
      expiresAt: string | null;
    };
    expect(body.name).toBe('Firefox');
    expect(body.scope).toBe('Capture');
    expect(new Date(body.expiresAt!).getFullYear()).toBe(new Date().getFullYear() + 1);
    expect(element.querySelector('.value')?.textContent).toBe('jt_secret-value');
    expect(element.textContent).toContain(de.settings.tokens.createdNote);

    element.querySelector<HTMLButtonElement>('.copy')!.click();
    await settle();
    expect(copy).toHaveBeenCalledWith('jt_secret-value');
    expect(element.querySelector('.copy')?.textContent).toContain(de.settings.tokens.copied);

    element.querySelector<HTMLButtonElement>('.done')!.click();
    await settle();
    expect(element.querySelector('.value')).toBeNull();
  });

  it('does not create a token without a name', async () => {
    const fake = new FakeApiClient().on('GET', '/api/tokens', { status: 200, data: [] });
    const { submit } = await render(fake);

    await submit();

    expect(fake.calls.some((c) => c.method === 'POST')).toBe(false);
  });

  it('revokes a token after confirmation', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/tokens', { status: 200, data: [active] })
      .on('POST', '/api/tokens/{id}/revoke', { status: 204 });
    const { element, settle, open } = await render(fake);

    element.querySelector<HTMLButtonElement>('.revoke')!.click();
    await settle();

    expect(open).toHaveBeenCalled();
    const call = fake.calls.find((c) => c.path === '/api/tokens/{id}/revoke')!;
    expect(call.params?.path).toEqual({ id: 'token-1' });
  });

  it('does not revoke when the dialog is cancelled', async () => {
    const fake = new FakeApiClient().on('GET', '/api/tokens', { status: 200, data: [active] });
    const { element, settle } = await render(fake, false);

    element.querySelector<HTMLButtonElement>('.revoke')!.click();
    await settle();

    expect(fake.calls.some((c) => c.path === '/api/tokens/{id}/revoke')).toBe(false);
  });
});

describe('expiresAt', () => {
  const now = new Date(2026, 11, 11, 8, 0, 0);

  it('is one year ahead, the end of a chosen day, or none', () => {
    expect(expiresAt('oneYear', '', now)).toBe(new Date(2027, 11, 11, 8, 0, 0).toISOString());
    expect(expiresAt('custom', '2027-03-01', now)).toBe(new Date(2027, 2, 2).toISOString());
    expect(expiresAt('never', '', now)).toBeNull();
  });
});
