import { BreakpointObserver } from '@angular/cdk/layout';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import type { ApplicationSummary } from '../applications/applications.service';
import { de } from '../i18n/de';
import type { InboxPosting } from '../inbox/inbox.service';
import { addDays, todayIso } from '../shared/dates';
import { FakeApiClient } from '../testing/fake-api-client';
import { DashboardPage } from './dashboard-page';

const today = todayIso();

function app(overrides: Partial<ApplicationSummary>): ApplicationSummary {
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

function posting(id: string, score: number | null, status: InboxPosting['status'] = 'New') {
  return {
    id,
    title: `Posting ${id}`,
    companyId: 'company-1',
    companyName: 'Sample Logistics AG',
    location: 'Example City',
    state: null,
    distanceKm: 12,
    remote: null,
    url: null,
    sources: ['Adzuna'],
    createdAt: '2026-12-14T07:00:00Z',
    status,
    score: score === null ? null : { value: score, reasoning: null, gaps: null, scoredAt: null },
    filter: null,
    data: { state: 'NotRequired', note: null, researchedAt: null },
  } as unknown as InboxPosting;
}

async function render(api: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [DashboardPage],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: api.asClient() },
      {
        provide: BreakpointObserver,
        useValue: {
          observe: () => of({ matches: false, breakpoints: {} }),
          isMatched: () => false,
        },
      },
    ],
  });
  const fixture = TestBed.createComponent(DashboardPage);
  await fixture.whenStable();
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

function api(
  applications: ApplicationSummary[],
  inbox: InboxPosting[] = [],
  saved: unknown[] = [],
): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/applications', { status: 200, data: applications })
    .on('GET', '/api/postings/inbox', { status: 200, data: inbox })
    .on('GET', '/api/postings/saved', { status: 200, data: saved })
    .on('GET', '/api/calendar', { status: 200, data: [] });
}

/** Text of each match, with its child elements separated by a space. */
const texts = (el: HTMLElement, selector: string) =>
  [...el.querySelectorAll(selector)].map((e) =>
    [...e.querySelectorAll('.main, .muted, .chip, .count')]
      .map((part) => part.textContent?.trim())
      .join(' '),
  );

describe('DashboardPage', () => {
  it('lists overdue, due and waiting applications and saved postings', async () => {
    const el = await render(
      api(
        [
          app({
            companyName: 'Overdue AG',
            nextStep: 'Call back',
            nextStepDue: addDays(today, -2),
          }),
          app({ companyName: 'Soon GmbH', nextStep: 'Interview', nextStepDue: addDays(today, 3) }),
          app({ companyName: 'Later KG', nextStepDue: addDays(today, 20) }),
          app({
            companyName: 'Quiet SE',
            appliedOn: addDays(today, -30),
            lastContactOn: addDays(today, -20),
          }),
          app({ companyName: 'Fresh UG', appliedOn: addDays(today, -3) }),
          app({ companyName: 'Done AG', status: 'Rejected', nextStepDue: addDays(today, -5) }),
        ],
        [],
        [{ id: 'saved-1', title: 'Data Engineer', companyName: 'Example Data GmbH' }],
      ),
    );

    expect(texts(el, '.overdue li')).toEqual([expect.stringContaining('Overdue AG Call back')]);
    expect(texts(el, '.due-soon li')).toEqual([expect.stringContaining('Soon GmbH Interview')]);
    expect(texts(el, '.waiting li')).toEqual([expect.stringContaining('Quiet SE')]);
    expect(texts(el, '.saved li')).toEqual([expect.stringContaining('Data Engineer')]);
  });

  it('says so when nothing is open', async () => {
    const el = await render(api([app({ appliedOn: today })]));
    expect(el.querySelector('.open app-empty-state')?.textContent).toContain(
      de.dashboard.nothingOpen,
    );
  });

  it('shows the five best new inbox postings', async () => {
    const inbox = [
      posting('a', 40),
      posting('b', 90),
      posting('c', null),
      posting('d', 75),
      posting('e', 60),
      posting('f', 55),
      posting('g', 99, 'Interesting'),
    ];
    const el = await render(api([], inbox));
    expect([...el.querySelectorAll('.postings .main')].map((e) => e.textContent)).toEqual([
      'Posting b',
      'Posting d',
      'Posting e',
      'Posting f',
      'Posting a',
    ]);
  });

  it('counts applications by status', async () => {
    const el = await render(
      api([app({}), app({}), app({ status: 'Interview' }), app({ status: 'Offer' })]),
    );
    expect(texts(el, '.counts li')).toEqual([
      `${de.applicationStatus.Applied} 2`,
      `${de.applicationStatus.Interview} 1`,
      `${de.applicationStatus.Offer} 1`,
    ]);
  });
});
