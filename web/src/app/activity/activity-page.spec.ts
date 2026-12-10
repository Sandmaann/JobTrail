import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { ActivityPage } from './activity-page';
import type { ActivityPage as Page, ActivitySummary } from './activity.service';
import { formatChangeValue } from './activity-table';

const statusChange: ActivitySummary = {
  id: 'a1',
  createdAt: '2026-12-01T10:00:00Z',
  action: 'StatusChanged',
  area: 'Application',
  entityType: 'JobApplication',
  entityId: 'app-1',
  displayName: 'Example Software GmbH – Software Developer',
  changes: [{ field: 'Status', oldValue: 'Applied', newValue: 'Interview' }],
  linkTarget: 'Application',
  linkId: 'app-1',
};

const deletedCompany: ActivitySummary = {
  id: 'a2',
  createdAt: '2026-11-30T10:00:00Z',
  action: 'Deleted',
  area: 'Company',
  entityType: 'Company',
  entityId: 'company-9',
  displayName: 'Sample Logistics AG',
  changes: [],
  linkTarget: null,
  linkId: null,
};

function page(items: ActivitySummary[], overrides: Partial<Page> = {}): Page {
  return {
    items,
    totalCount: items.length,
    page: 1,
    pageSize: 50,
    retentionDays: 365,
    ...overrides,
  };
}

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [ActivityPage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(ActivityPage);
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
  return { element, settle, type };
}

function lastQuery(fake: FakeApiClient) {
  return fake.calls.filter((c) => c.path === '/api/activity').at(-1)!.params?.query ?? {};
}

describe('ActivityPage', () => {
  it('lists entries with action, area, link and readable changes', async () => {
    const fake = new FakeApiClient().on('GET', '/api/activity', {
      status: 200,
      data: page([statusChange, deletedCompany]),
    });
    const { element } = await render(fake);

    const text = element.textContent ?? '';
    expect(text).toContain('Einträge werden nach 365 Tagen automatisch gelöscht');
    expect(text).toContain(de.activity.actions.StatusChanged);
    expect(text).toContain(de.activity.areas.Application);
    expect(text).toContain('Status:');
    expect(text).toContain(`${de.applicationStatus.Applied} → ${de.applicationStatus.Interview}`);
    expect(element.querySelector('a[href="/applications/app-1"]')?.textContent).toContain(
      'Example Software GmbH – Software Developer',
    );
    // deleted records keep their name but have no link
    expect(text).toContain('Sample Logistics AG');
    expect(element.querySelectorAll('tbody a').length).toBe(1);
  });

  it('sends search and period and starts again on page 1', async () => {
    const fake = new FakeApiClient().on('GET', '/api/activity', { status: 200, data: page([]) });
    const { element, settle, type } = await render(fake);

    await type('search', ' Example ');
    await type('from', '2026-12-01');
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();

    const query = lastQuery(fake);
    expect(query['search']).toBe('Example');
    expect(query['from']).toBe(new Date(2026, 11, 1).toISOString());
    expect(query['to']).toBeUndefined();
    expect(query['page']).toBe(1);
    expect(element.textContent).toContain(de.activity.empty);
  });

  it('pages through the entries', async () => {
    const fake = new FakeApiClient().on('GET', '/api/activity', (_, init) => ({
      status: 200,
      data: page([statusChange], { totalCount: 75, page: Number(init.params?.query?.['page']) }),
    }));
    const { element, settle } = await render(fake);

    element.querySelector<HTMLButtonElement>('button.next')!.click();
    await settle();

    expect(lastQuery(fake)['page']).toBe(2);
    expect(element.textContent).toContain('2 / 2');
  });
});

describe('formatChangeValue', () => {
  it('formats empty values, dates, timestamps and enum values', () => {
    expect(formatChangeValue('Notes', null)).toBe(de.common.none);
    expect(formatChangeValue('AppliedOn', '2026-12-01')).toBe('01.12.2026');
    expect(formatChangeValue('Type', 'Call')).toBe(de.historyType.Call);
    expect(formatChangeValue('ArchivedAt', '2026-12-01T10:00:00.0000000+00:00')).toContain('2026');
    expect(formatChangeValue('Notes', 'free text')).toBe('free text');
  });
});
