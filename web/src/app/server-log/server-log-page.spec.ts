import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { ServerLogPage } from './server-log-page';
import type { ServerLogItem, ServerLogPage as Page } from './server-log.service';

const error: ServerLogItem = {
  id: 'log-1',
  createdAt: '2026-12-14T08:00:00Z',
  level: 'Error',
  source: 'Worker',
  category: 'JobTrail.Worker.Jobs.FetchPostingsJob',
  message: 'Fetch from Bundesagentur failed',
  template: 'Fetch from {Source} failed',
  properties: { Source: 'Bundesagentur' },
  exception: 'System.Net.Http.HttpRequestException: timeout',
};

const warning: ServerLogItem = {
  ...error,
  id: 'log-2',
  level: 'Warning',
  source: 'App',
  category: 'JobTrail.Api.Auth.ApiTokenAuthenticationHandler',
  message: 'API token rejected',
  template: 'API token rejected',
  properties: null,
  exception: null,
};

function page(items: ServerLogItem[], overrides: Partial<Page> = {}): Page {
  return {
    items,
    totalCount: items.length,
    page: 1,
    pageSize: 50,
    categories: [warning.category, error.category],
    retentionDays: 14,
    maxEntries: 5000,
    ...overrides,
  };
}

async function render(fake: FakeApiClient, confirmed = true) {
  TestBed.configureTestingModule({
    imports: [ServerLogPage],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const open = vi
    .spyOn(TestBed.inject(MatDialog), 'open')
    .mockReturnValue({ afterClosed: () => of(confirmed) } as ReturnType<MatDialog['open']>);
  const fixture = TestBed.createComponent(ServerLogPage);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  return { element: fixture.nativeElement as HTMLElement, settle, open, fixture };
}

describe('ServerLogPage', () => {
  it('lists entries with level, source, short category and message', async () => {
    const { element } = await render(
      new FakeApiClient().on('GET', '/api/server-log', {
        status: 200,
        data: page([error, warning]),
      }),
    );

    expect(element.textContent).toContain('nach 14 Tagen gelöscht, höchstens 5000');
    const rows = element.querySelectorAll('tr.entry');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Fehler');
    expect(rows[0].textContent).toContain('Worker');
    expect(rows[0].textContent).toContain('FetchPostingsJob');
    expect(rows[0].textContent).not.toContain('JobTrail.Worker.Jobs');
    expect(rows[0].classList).toContain('level-Error');
    expect(rows[1].textContent).toContain('Warnung');
    expect(rows[1].textContent).toContain('API token rejected');
  });

  it('shows template, values and exception in the details', async () => {
    const { element, settle } = await render(
      new FakeApiClient().on('GET', '/api/server-log', { status: 200, data: page([error]) }),
    );
    expect(element.querySelector('tr.details')).toBeNull();

    element.querySelector<HTMLButtonElement>('button.toggle')!.click();
    await settle();

    const details = element.querySelector('tr.details')!;
    expect(details.textContent).toContain('JobTrail.Worker.Jobs.FetchPostingsJob');
    expect(details.textContent).toContain('Fetch from {Source} failed');
    expect(details.textContent).toContain('Bundesagentur');
    expect(details.querySelector('pre.exception')?.textContent).toContain('HttpRequestException');
  });

  it('filters by level and source', async () => {
    const fake = new FakeApiClient().on('GET', '/api/server-log', {
      status: 200,
      data: page([error]),
    });
    const { settle, fixture } = await render(fake);
    const component = fixture.componentInstance;

    component['filters'].patchValue({ minLevel: 'Error', source: 'Worker' });
    await component['applyFilters']();
    await settle();

    const last = fake.calls.filter((c) => c.path === '/api/server-log').at(-1)!;
    expect(last.params?.query).toMatchObject({ minLevel: 'Error', source: 'Worker', page: 1 });
  });

  it('shows an empty state', async () => {
    const { element } = await render(
      new FakeApiClient().on('GET', '/api/server-log', { status: 200, data: page([]) }),
    );

    expect(element.textContent).toContain(de.serverLog.empty);
    expect(element.querySelector<HTMLButtonElement>('button.delete-all')!.disabled).toBe(true);
  });

  it('empties the log after confirmation', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/server-log', { status: 200, data: page([error]) })
      .on('DELETE', '/api/server-log', { status: 204 });
    const { element, settle, open } = await render(fake);

    element.querySelector<HTMLButtonElement>('button.delete-all')!.click();
    await settle();

    expect(open).toHaveBeenCalled();
    expect(fake.calls.some((c) => c.method === 'DELETE' && c.path === '/api/server-log')).toBe(
      true,
    );
    expect(
      fake.calls.filter((c) => c.path === '/api/server-log' && c.method === 'GET').length,
    ).toBe(2);
  });
});
