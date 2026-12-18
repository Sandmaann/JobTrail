import { TestBed } from '@angular/core/testing';
import { BreakpointObserver } from '@angular/cdk/layout';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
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

async function render(
  api: FakeApiClient,
  options: { compact?: boolean; query?: Record<string, string> } = {},
) {
  TestBed.configureTestingModule({
    imports: [ApplicationsPage],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: api.asClient() },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { queryParamMap: convertToParamMap(options.query ?? {}) } },
      },
      {
        provide: BreakpointObserver,
        useValue: { observe: () => of({ matches: !!options.compact, breakpoints: {} }) },
      },
    ],
  });
  const fixture = TestBed.createComponent(ApplicationsPage);
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  await fixture.whenStable();
  // ngOnInit loads asynchronously; let the fake API answer, then render.
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
  return { fixture, element: fixture.nativeElement as HTMLElement, navigate };
}

function companies(element: HTMLElement): string[] {
  return [...element.querySelectorAll('tbody td.company')].map((td) => td.textContent!.trim());
}

const sample = () =>
  new FakeApiClient().on('GET', '/api/applications', {
    status: 200,
    data: [
      summary({ companyName: 'Beta GmbH', title: 'Developer', nextStepDue: addDays(today, 5) }),
      summary({ companyName: 'Alpha AG', title: 'Architect', status: 'Interview', interest: 5 }),
      summary({ companyName: 'Gamma KG', title: 'Tester', nextStepDue: addDays(today, 1) }),
    ],
  });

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

  it('searches company and title and filters by status with counts', async () => {
    const { fixture, element, navigate } = await render(sample());

    const chips = () =>
      [...element.querySelectorAll('.filter-chip')].map((c) =>
        c.textContent!.replace(/\s+/g, ' ').trim(),
      );
    expect(chips()).toEqual([
      de.applications.all,
      `${de.applicationStatus.Applied} 2`,
      `${de.applicationStatus.Interview} 1`,
    ]);

    const input = element.querySelector<HTMLInputElement>('.search input')!;
    input.value = 'arch';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(companies(element)).toEqual(['Alpha AG']);
    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: expect.objectContaining({ q: 'arch' }),
      }),
    );

    input.value = '';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    element.querySelectorAll<HTMLButtonElement>('.filter-chip')[1].click();
    await fixture.whenStable();
    expect(companies(element)).toEqual(['Gamma KG', 'Beta GmbH']);
    expect(element.querySelector('.count')?.textContent).toContain('2 von 3');
  });

  it('sorts by due date first and by a column on click, again for descending', async () => {
    const { fixture, element } = await render(sample());
    expect(companies(element)).toEqual(['Gamma KG', 'Beta GmbH', 'Alpha AG']);

    const header = () => element.querySelectorAll<HTMLButtonElement>('th .sort-button')[0];
    header().click();
    await fixture.whenStable();
    expect(companies(element)).toEqual(['Alpha AG', 'Beta GmbH', 'Gamma KG']);
    expect(element.querySelector('th')?.getAttribute('aria-sort')).toBe('ascending');

    header().click();
    await fixture.whenStable();
    expect(companies(element)).toEqual(['Gamma KG', 'Beta GmbH', 'Alpha AG']);
    expect(element.querySelector('th')?.getAttribute('aria-sort')).toBe('descending');
  });

  it('restores search, status and sorting from the URL', async () => {
    const { element } = await render(sample(), {
      query: { status: 'Applied', sort: 'company' },
    });
    expect(companies(element)).toEqual(['Beta GmbH', 'Gamma KG']);
  });

  it('shows cards instead of the table on small screens', async () => {
    const { element } = await render(sample(), { compact: true });
    expect(element.querySelector('table')).toBeNull();
    const cards = element.querySelectorAll('.cards li');
    expect(cards.length).toBe(3);
    expect(cards[0].textContent).toContain('Gamma KG');
    expect(cards[0].querySelector('a')?.getAttribute('href')).toMatch(/^\/applications\//);
  });
});
