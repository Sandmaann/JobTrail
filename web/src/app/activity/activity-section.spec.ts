import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { ActivitySection } from './activity-section';
import type { ActivitySummary } from './activity.service';

function item(id: string): ActivitySummary {
  return {
    id,
    createdAt: '2026-12-01T10:00:00Z',
    action: 'Created',
    area: 'HistoryEntry',
    entityType: 'HistoryEntry',
    entityId: id,
    displayName: `Entry ${id}`,
    changes: [],
    linkTarget: 'Application',
    linkId: 'app-1',
  };
}

async function render(fake: FakeApiClient, inputs: Record<string, string>) {
  TestBed.configureTestingModule({
    imports: [ActivitySection],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(ActivitySection);
  for (const [key, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(key, value);
  }
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  return { element: fixture.nativeElement as HTMLElement, settle };
}

describe('ActivitySection', () => {
  it('loads the activity of an application and more on request', async () => {
    const fake = new FakeApiClient().on('GET', '/api/activity', (_, init) => {
      const page = Number(init.params?.query?.['page']);
      return {
        status: 200,
        data: {
          items: page === 1 ? [item('1')] : [item('2')],
          totalCount: 2,
          page,
          pageSize: 20,
          retentionDays: 365,
        },
      };
    });
    const { element, settle } = await render(fake, { applicationId: 'app-1' });

    expect(fake.calls[0].params?.query?.['applicationId']).toBe('app-1');
    expect(element.textContent).toContain('Entry 1');

    element.querySelector<HTMLButtonElement>('button.more')!.click();
    await settle();

    expect(element.textContent).toContain('Entry 1');
    expect(element.textContent).toContain('Entry 2');
    expect(element.querySelector('button.more')).toBeNull();
  });

  it('filters by company and shows a hint without entries', async () => {
    const fake = new FakeApiClient().on('GET', '/api/activity', {
      status: 200,
      data: { items: [], totalCount: 0, page: 1, pageSize: 20, retentionDays: 365 },
    });
    const { element } = await render(fake, { companyId: 'company-1' });

    expect(fake.calls[0].params?.query?.['companyId']).toBe('company-1');
    expect(element.textContent).toContain(de.activity.emptySection);
  });
});
