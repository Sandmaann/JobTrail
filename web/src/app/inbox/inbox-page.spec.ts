import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { InboxPage } from './inbox-page';
import type { AiBudgets, InboxPosting } from './inbox.service';

const scored: InboxPosting = {
  id: 'posting-1',
  title: 'Backend Developer',
  companyId: 'company-1',
  companyName: 'Example Software GmbH',
  location: 'Example City',
  state: 'NRW',
  distanceKm: 35,
  remote: 'Hybrid',
  url: 'https://jobs.example.com/1',
  sources: ['Bundesagentur', 'Adzuna'],
  createdAt: '2026-12-14T07:00:00Z',
  status: 'New',
  score: {
    value: 87,
    reasoning: 'Passt gut zum Profil.',
    gaps: 'Kubernetes',
    scoredAt: '2026-12-14T07:10:00Z',
  },
  filter: null,
  data: { state: 'NotRequired', note: null, researchedAt: null },
};

const unscored: InboxPosting = {
  ...scored,
  id: 'posting-2',
  title: 'Frontend Developer',
  state: null,
  distanceKm: null,
  remote: null,
  url: null,
  sources: ['Adzuna'],
  score: null,
  data: { state: 'Pending', note: null, researchedAt: null },
};

const dismissed: InboxPosting = {
  ...scored,
  id: 'posting-3',
  title: 'Praktikum Developer',
  status: 'Dismissed',
  score: null,
  filter: { reason: 'ExcludedWord', detail: 'Praktikum' },
  data: { state: 'NotRequired', note: null, researchedAt: null },
};

function budgets(scoringLimit = 50, aiAvailable = true): AiBudgets {
  return {
    aiAvailable,
    budgets: [
      {
        kind: 'Scoring',
        day: '2026-12-14',
        limit: scoringLimit,
        dailyLimit: 50,
        used: 12,
        waiting: 3,
      },
      { kind: 'MailExtraction', day: '2026-12-14', limit: 20, dailyLimit: 20, used: 4, waiting: 2 },
      { kind: 'Research', day: '2026-12-14', limit: 20, dailyLimit: 20, used: 7, waiting: 5 },
    ],
  };
}

function api(items: () => InboxPosting[] = () => [scored, unscored]): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/postings/inbox', (_, init) => ({
      status: 200,
      data: init.params?.query?.['dismissed'] ? [dismissed] : items(),
    }))
    .on('GET', '/api/postings/inbox/count', { status: 200, data: { new: 2 } })
    .on('GET', '/api/ai-budgets', { status: 200, data: budgets() })
    .on('GET', '/api/sources/runs', {
      status: 200,
      data: [
        {
          source: 'Bundesagentur',
          startedAt: '2026-12-14T07:00:00Z',
          finishedAt: '2026-12-14T07:01:00Z',
          fetched: 40,
          new: 3,
          filtered: 5,
          error: null,
        },
        {
          source: 'Adzuna',
          startedAt: '2026-12-14T07:00:00Z',
          finishedAt: '2026-12-14T07:01:00Z',
          fetched: 10,
          new: 1,
          filtered: 0,
          error: null,
        },
      ],
    });
}

async function render(fake: FakeApiClient, query: Record<string, string> = {}) {
  TestBed.configureTestingModule({
    imports: [InboxPage],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: fake.asClient() },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { queryParamMap: convertToParamMap(query) } },
      },
    ],
  });
  const fixture = TestBed.createComponent(InboxPage);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  return { element, settle, navigate };
}

function click(element: HTMLElement, selector: string, index = 0): void {
  element.querySelectorAll<HTMLButtonElement>(selector)[index].click();
}

/** Opens the "more" menu of the posting at `index` and returns its panel. */
async function openMenu(
  element: HTMLElement,
  index: number,
  settle: () => Promise<void>,
): Promise<HTMLElement | null> {
  const button = element.querySelectorAll('li.posting')[index].querySelector<HTMLElement>('.more');
  if (!button) {
    return null;
  }
  button.click();
  await settle();
  return [...document.querySelectorAll<HTMLElement>('.mat-mdc-menu-panel')].at(-1) ?? null;
}

async function closeMenu(settle: () => Promise<void>): Promise<void> {
  document.querySelector<HTMLElement>('.cdk-overlay-backdrop')?.click();
  await settle();
}

describe('InboxPage', () => {
  it('lists new postings with score, reasoning, gaps, sources and links', async () => {
    const { element, settle } = await render(api());

    const items = element.querySelectorAll('li.posting');
    expect(items.length).toBe(2);
    expect(items[0].textContent).not.toContain('Passt gut zum Profil.');
    click(element, 'button.toggle-reasoning');
    await settle();
    expect(items[0].textContent).toContain('87');
    expect(items[0].textContent).toContain('Passt gut zum Profil.');
    expect(items[0].textContent).toContain('Kubernetes');
    expect(items[0].textContent).toContain('Bundesagentur, Adzuna');
    expect(items[1].querySelector('.badge')?.getAttribute('aria-label')).toBe(de.score.unscored);
    expect(element.querySelector('a[href="/postings/posting-1"]')).not.toBeNull();
    expect(element.querySelector('a[href="/companies/company-1"]')).not.toBeNull();
    const menu = await openMenu(element, 0, settle);
    expect(menu?.querySelector('a[href="https://jobs.example.com/1"]')).not.toBeNull();
    await closeMenu(settle);
  });

  it('shows state, distance and remote share next to the place, and nothing unknown', async () => {
    const { element } = await render(api());

    const [first, second] = element.querySelectorAll('li.posting');
    expect(first.querySelector('.place')?.textContent).toContain('Example City, NRW');
    expect(first.querySelector('.distance')?.textContent).toContain('35 km');
    expect(first.querySelector('.remote')?.textContent).toContain('Remote: Hybrid');
    expect(second.querySelector('.place')?.textContent).toContain('Example City');
    expect(second.querySelector('.distance')).toBeNull();
    expect(second.querySelector('.remote')).toBeNull();
  });

  it('sums up today’s AI use in one line with a link to the limits', async () => {
    const { element } = await render(api());

    const status = element.querySelector('.ai-status')!;
    expect(status.textContent).toContain('Bewertung 12/50 (3 warten)');
    expect(status.textContent).toContain('Alert-Mails lesen 4/20 (2 warten)');
    expect(status.querySelector('a.limits')?.getAttribute('href')).toBe('/settings/ai');
    expect(element.querySelector('.budget')).toBeNull();
    expect(element.textContent).not.toContain('40 gefunden');
  });

  it('says so when there is no AI', async () => {
    const fake = api().on('GET', '/api/ai-budgets', { status: 200, data: budgets(50, false) });
    const { element } = await render(fake);

    expect(element.querySelector('.ai-status')?.textContent).toContain(de.inbox.status.noAi);
  });

  it('shows the data state only for postings that need research, with distinct labels', async () => {
    const found: InboxPosting = {
      ...scored,
      id: 'posting-4',
      data: {
        state: 'Found',
        note: 'Auf der Karriereseite gefunden.',
        researchedAt: '2026-12-14T08:00:00Z',
      },
    };
    const notFound: InboxPosting = {
      ...scored,
      id: 'posting-5',
      data: { state: 'NotFound', note: null, researchedAt: '2026-12-14T08:00:00Z' },
    };
    const contradictory: InboxPosting = {
      ...scored,
      id: 'posting-6',
      data: { state: 'Contradictory', note: 'Anderer Ort.', researchedAt: '2026-12-14T08:00:00Z' },
    };
    const { element, settle } = await render(
      api(() => [scored, unscored, found, notFound, contradictory]),
    );

    const items = element.querySelectorAll('li.posting');
    expect(items[0].querySelector('.data-state')).toBeNull();
    expect(items[1].querySelector('.data-state-Pending')?.textContent).toContain(
      'Recherche ausstehend',
    );
    expect(items[2].querySelector('.data-state-Found')?.textContent).toContain('Details gefunden');
    expect(items[2].textContent).toContain('Auf der Karriereseite gefunden.');
    expect(items[3].querySelector('.data-state-NotFound')?.textContent).toContain(
      'Nur Quell-Infos',
    );
    expect(items[4].querySelector('.data-state-Contradictory')?.textContent).toContain(
      'Angaben widersprüchlich',
    );
    const researchable: boolean[] = [];
    for (let i = 0; i < items.length; i++) {
      const menu = await openMenu(element, i, settle);
      researchable.push(!!menu?.querySelector('button.research'));
      await closeMenu(settle);
    }
    expect(researchable).toEqual([false, true, false, true, true]);
  });

  it('researches a posting now and reloads the list and limits', async () => {
    const fake = api().on('POST', '/api/postings/{id}/research', { status: 200, data: {} });
    const { element, settle } = await render(fake);

    (await openMenu(element, 1, settle))!.querySelector<HTMLElement>('button.research')!.click();
    await settle();

    const call = fake.calls.find((c) => c.path === '/api/postings/{id}/research')!;
    expect(call.params?.path?.['id']).toBe('posting-2');
    expect(fake.calls.filter((c) => c.path === '/api/ai-budgets').length).toBe(2);
  });

  it('explains when today’s research limit is used up', async () => {
    const fake = api().on('POST', '/api/postings/{id}/research', {
      status: 409,
      error: { code: 'budget_exhausted' },
    });
    const { element, settle } = await render(fake);

    (await openMenu(element, 1, settle))!.querySelector<HTMLElement>('button.research')!.click();
    await settle();

    expect(element.textContent).toContain(de.errors.budget_exhausted);
  });

  it('marks a posting interesting or dismisses it and reloads', async () => {
    let items = [scored, unscored];
    const fake = api(() => items).on('POST', '/api/postings/{id}/status', () => {
      items = [unscored];
      return { status: 200, data: {} };
    });
    const { element, settle } = await render(fake);

    click(element, 'button.interesting');
    await settle();
    click(element, 'button.dismiss');
    await settle();

    const calls = fake.calls.filter((c) => c.path === '/api/postings/{id}/status');
    expect(calls.map((c) => [c.params?.path?.['id'], c.body])).toEqual([
      ['posting-1', { status: 'Interesting' }],
      ['posting-2', { status: 'Dismissed' }],
    ]);
    expect(element.querySelectorAll('li.posting').length).toBe(1);
  });

  it('creates an application from a posting and opens it', async () => {
    const fake = api().on('POST', '/api/applications', { status: 201, data: { id: 'app-1' } });
    const { element, settle, navigate } = await render(fake);

    click(element, 'button.create-application');
    await settle();

    expect(fake.calls.find((c) => c.path === '/api/applications')!.body).toEqual({
      status: 'Preparing',
      companyId: 'company-1',
      jobPostingId: 'posting-1',
      details: {},
    });
    expect(navigate).toHaveBeenCalledWith(['/applications', 'app-1']);
  });

  it('shows dismissed postings with the filter reason and can bring them back', async () => {
    const fake = api().on('POST', '/api/postings/{id}/status', { status: 200, data: {} });
    const { element, settle } = await render(fake);

    element.querySelector<HTMLElement>('mat-slide-toggle button')!.click();
    await settle();

    expect(element.textContent).toContain('Aussortiert: enthält „Praktikum“');
    click(element, 'button.back-to-inbox');
    await settle();
    const call = fake.calls.find((c) => c.path === '/api/postings/{id}/status')!;
    expect([call.params?.path?.['id'], call.body]).toEqual(['posting-3', { status: 'New' }]);
  });

  it('filters by source', async () => {
    const fake = api();
    const { element, settle } = await render(fake);

    element.querySelector<HTMLElement>('.mat-mdc-select-trigger')!.click();
    await settle();
    const adzuna = Array.from(document.querySelectorAll<HTMLElement>('mat-option')).find(
      (o) => o.textContent?.trim() === 'Adzuna',
    )!;
    adzuna.click();
    await settle();

    const last = fake.calls.filter((c) => c.path === '/api/postings/inbox').at(-1)!;
    expect(last.params?.query).toEqual({ dismissed: false, source: 'Adzuna' });
  });

  it('filters by score, distance and remote share in the browser and keeps it in the URL', async () => {
    const far: InboxPosting = { ...scored, id: 'posting-7', title: 'Far away', distanceKm: 140 };
    const { element, settle, navigate } = await render(api(() => [scored, unscored, far]));
    const titles = () =>
      [...element.querySelectorAll('li.posting h2')].map((h) => h.textContent?.trim());

    const select = async (field: string, option: string) => {
      element.querySelector<HTMLElement>(`.${field} .mat-mdc-select-trigger`)!.click();
      await settle();
      [...document.querySelectorAll<HTMLElement>('mat-option')]
        .find((o) => o.textContent?.trim() === option)!
        .click();
      await settle();
    };

    await select('distance-filter', '100 km');
    // unknown distance stays
    expect(titles()).toEqual(['Backend Developer', 'Frontend Developer']);
    await select('score-filter', '60');
    expect(titles()).toEqual(['Backend Developer']);
    expect(element.querySelector('.count')?.textContent).toContain('1 von 3 Stellen');
    expect(navigate).toHaveBeenLastCalledWith(
      [],
      expect.objectContaining({
        queryParams: { dismissed: null, source: null, minScore: 60, remote: null, maxKm: 100 },
      }),
    );

    click(element, 'button.reset');
    await settle();
    expect(titles().length).toBe(3);
  });

  it('restores the filters from the URL', async () => {
    const fake = api();
    const { element } = await render(fake, { remote: 'true', source: 'Adzuna' });

    expect(
      [...element.querySelectorAll('li.posting h2')].map((h) => h.textContent?.trim()),
    ).toEqual(['Backend Developer']);
    const last = fake.calls.filter((c) => c.path === '/api/postings/inbox').at(-1)!;
    expect(last.params?.query).toEqual({ dismissed: false, source: 'Adzuna' });
  });
});
