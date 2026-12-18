import { TestBed } from '@angular/core/testing';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, convertToParamMap, provideRouter, type ParamMap } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { SettingsPage } from './settings-page';
import { expiresAt, type ApiTokenSummary } from './api-tokens.service';
import { toSettingsArea } from './settings-areas';

function checkbox(element: Element, label: string): HTMLInputElement {
  const box = [...element.querySelectorAll('mat-checkbox')].find((c) =>
    c.textContent?.includes(label),
  )!;
  return box.querySelector('input')!;
}

const active: ApiTokenSummary = {
  id: 'token-1',
  name: 'Firefox',
  scope: 'Capture',
  createdAt: '2026-12-01T10:00:00Z',
  expiresAt: '2027-12-01T10:00:00Z',
  lastUsedAt: '2026-12-05T09:30:00Z',
  revokedAt: null,
  isActive: true,
  mcpFunctions: [],
};

const mcpFunctions = [
  { function: 'SearchPostings', kind: 'Read' },
  { function: 'GetPosting', kind: 'Read' },
  { function: 'AddHistoryEntry', kind: 'Write' },
];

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

async function render(fake: FakeApiClient, confirmed = true, area = 'access') {
  const params = new BehaviorSubject<ParamMap>(convertToParamMap({ area }));
  TestBed.configureTestingModule({
    imports: [SettingsPage],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: fake.asClient() },
      {
        provide: ActivatedRoute,
        useValue: { paramMap: params, snapshot: { paramMap: params.value } },
      },
    ],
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
  const showArea = async (next: string) => {
    params.next(convertToParamMap({ area: next }));
    await settle();
  };
  return { element, settle, type, submit, open, copy, showArea };
}

describe('SettingsPage', () => {
  it('shows only the area from the URL and links every area', async () => {
    const { element, showArea } = await render(
      new FakeApiClient().on('GET', '/api/tokens', { status: 200, data: [] }),
      true,
      'system',
    );
    const visible = () =>
      [...element.querySelectorAll<HTMLElement>('.area')]
        .filter((a) => !a.hidden)
        .map((a) => a.dataset['area']);

    expect(visible()).toEqual(['system']);
    expect(element.querySelector('.area-link.active')?.getAttribute('href')).toBe(
      '/settings/system',
    );
    expect([...element.querySelectorAll('.area-link')].map((a) => a.getAttribute('href'))).toEqual([
      '/settings/profile',
      '/settings/ai',
      '/settings/sources',
      '/settings/documents',
      '/settings/access',
      '/settings/system',
    ]);

    await showArea('documents');
    expect(visible()).toEqual(['documents']);
  });

  it('keeps unsaved input when switching areas', async () => {
    const { element, type, showArea } = await render(
      new FakeApiClient().on('GET', '/api/tokens', { status: 200, data: [] }),
    );

    await type('name', 'Half typed');
    await showArea('profile');
    await showArea('access');

    expect(element.querySelector<HTMLInputElement>('[formControlName=name]')!.value).toBe(
      'Half typed',
    );
  });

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

  it('creates a token with the chosen MCP functions', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/tokens', { status: 200, data: [] })
      .on('GET', '/api/tokens/mcp-functions', { status: 200, data: mcpFunctions })
      .on('POST', '/api/tokens', { status: 200, data: { token: active, value: 'jt_x' } });
    const { element, type, submit, settle } = await render(fake);
    const picker = element.querySelector('.new-mcp')!;

    expect(picker.textContent).toContain(de.settings.tokens.mcp.read);
    expect(picker.textContent).toContain(de.settings.tokens.mcp.write);
    picker.querySelector<HTMLButtonElement>('.all-read')!.click();
    await settle();
    checkbox(picker, de.settings.tokens.mcp.functions.AddHistoryEntry).click();
    await settle();
    checkbox(picker, de.settings.tokens.mcp.functions.SearchPostings).click();
    await settle();
    await type('name', 'Claude Code');
    await submit();

    const body = fake.calls.find((c) => c.method === 'POST')!.body as { mcpFunctions: string[] };
    expect(body.mcpFunctions).toEqual(['GetPosting', 'AddHistoryEntry']);
  });

  it('changes the MCP functions of a token', async () => {
    const withMcp: ApiTokenSummary = { ...active, mcpFunctions: ['GetPosting'] };
    const fake = new FakeApiClient()
      .on('GET', '/api/tokens', { status: 200, data: [withMcp] })
      .on('GET', '/api/tokens/mcp-functions', { status: 200, data: mcpFunctions })
      .on('PUT', '/api/tokens/{id}/mcp-functions', (body) => ({
        status: 200,
        data: { ...withMcp, ...(body as object) },
      }));
    const { element, settle } = await render(fake);

    expect(element.querySelector('.mcp-count')?.textContent).toContain('1 von 3');
    element.querySelector<HTMLButtonElement>('.edit-mcp')!.click();
    await settle();
    const editor = element.querySelector('.mcp-editor')!;
    expect(checkbox(editor, de.settings.tokens.mcp.functions.GetPosting).checked).toBe(true);
    editor.querySelector<HTMLButtonElement>('.none')!.click();
    await settle();
    element.querySelector<HTMLButtonElement>('.save-mcp')!.click();
    await settle();

    const put = fake.calls.find((c) => c.method === 'PUT')!;
    expect(put.body).toEqual({ mcpFunctions: [] });
    expect(put.params?.path).toEqual({ id: 'token-1' });
    expect(element.querySelector('.mcp-editor')).toBeNull();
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

describe('toSettingsArea', () => {
  it('falls back to the search profile for unknown areas', () => {
    expect(toSettingsArea('ai')).toBe('ai');
    expect(toSettingsArea('nope')).toBe('profile');
    expect(toSettingsArea(null)).toBe('profile');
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
