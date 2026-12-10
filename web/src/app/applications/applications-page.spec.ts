import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { addDays, formatDate, todayIso } from '../shared/dates';
import { FakeApiClient } from '../testing/fake-api-client';
import { ApplicationsPage } from './applications-page';
import type { ApplicationSummary } from './applications.service';

const today = todayIso();

function summary(overrides: Partial<ApplicationSummary>): ApplicationSummary {
  return {
    id: crypto.randomUUID(),
    companyId: crypto.randomUUID(),
    companyName: 'Example Software GmbH',
    title: 'Software Developer',
    status: 'Applied',
    appliedOn: today,
    interest: 3,
    nextStep: null,
    nextStepDue: null,
    lastContactOn: null,
    archivedAt: null,
    ...overrides,
  };
}

async function render(api: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [ApplicationsPage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: api.asClient() }],
  });
  const fixture = TestBed.createComponent(ApplicationsPage);
  await fixture.whenStable();
  // ngOnInit loads asynchronously; let the fake API answer, then render.
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
  return { fixture, element: fixture.nativeElement as HTMLElement };
}

describe('ApplicationsPage', () => {
  it('lists applications with status, dates and posting title', async () => {
    const api = new FakeApiClient().on('GET', '/api/applications', {
      status: 200,
      data: [
        summary({ nextStep: 'Call back', nextStepDue: addDays(today, 3) }),
        summary({ companyName: 'Sample Robotics AG', title: null, status: 'Preparing' }),
      ],
    });

    const { element } = await render(api);

    const rows = element.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Example Software GmbH');
    expect(rows[0].textContent).toContain(de.applicationStatus.Applied);
    expect(rows[0].textContent).toContain(formatDate(addDays(today, 3)));
    expect(rows[1].textContent).toContain(de.applications.unsolicited);
    expect(rows[1].textContent).toContain(de.applicationStatus.Preparing);
  });

  it('highlights overdue next steps', async () => {
    const api = new FakeApiClient().on('GET', '/api/applications', {
      status: 200,
      data: [
        summary({ nextStep: 'Reply', nextStepDue: addDays(today, -1) }),
        summary({ nextStep: 'Call', nextStepDue: today }),
      ],
    });

    const { element } = await render(api);

    const rows = element.querySelectorAll('tbody tr');
    expect(rows[0].classList).toContain('overdue');
    expect(rows[0].textContent).toContain(de.applications.overdue);
    expect(rows[1].classList).not.toContain('overdue');
  });

  it('shows an empty state', async () => {
    const { element } = await render(
      new FakeApiClient().on('GET', '/api/applications', { status: 200, data: [] }),
    );

    expect(element.textContent).toContain(de.applications.empty);
  });

  it('asks the API without archived applications by default', async () => {
    const api = new FakeApiClient().on('GET', '/api/applications', { status: 200, data: [] });

    await render(api);

    expect(api.calls[0].params?.query).toEqual({ status: undefined, includeArchived: false });
  });

  it('shows a message when loading fails', async () => {
    const { element } = await render(
      new FakeApiClient().on('GET', '/api/applications', { status: 500 }),
    );

    expect(element.querySelector('[role=alert]')?.textContent).toContain(de.errors.unknown);
  });
});
