import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import type { AiBudgets } from '../inbox/inbox.service';
import { FakeApiClient } from '../testing/fake-api-client';
import { AiBudgetsSection } from './ai-budgets-section';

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

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [AiBudgetsSection],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(AiBudgetsSection);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  return { element: fixture.nativeElement as HTMLElement, settle };
}

const click = (element: HTMLElement, selector: string) =>
  element.querySelector<HTMLButtonElement>(selector)!.click();

describe('AiBudgetsSection', () => {
  it('shows the three AI limits in order', async () => {
    const { element } = await render(
      new FakeApiClient().on('GET', '/api/ai-budgets', { status: 200, data: budgets() }),
    );

    const titles = [...element.querySelectorAll('.budget h3')].map((h) => h.textContent?.trim());
    expect(titles).toEqual(['Alert-Mails lesen', 'Web-Recherche', 'Bewertung']);
    expect(element.textContent).toContain('Heute 4 von 20 Mails gelesen · 2 warten im Postfach');
    expect(element.textContent).toContain(
      'Heute 7 von 20 Recherchen · 5 Stellen warten auf Recherche',
    );
    expect(element.textContent).toContain(
      'Heute 12 von 50 Bewertungen genutzt · 3 Stellen ohne Bewertung',
    );
  });

  it('allows more of one kind or raises today’s limit for it', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/ai-budgets', { status: 200, data: budgets() })
      .on('POST', '/api/ai-budgets/{kind}/more', { status: 200, data: budgets(60) })
      .on('PUT', '/api/ai-budgets/{kind}/today-limit', { status: 200, data: budgets(80) });
    const { element, settle } = await render(fake);

    click(element, '.budget-Scoring button.allow-more');
    await settle();
    const more = fake.calls.find((c) => c.path === '/api/ai-budgets/{kind}/more')!;
    expect([more.params?.path?.['kind'], more.body]).toEqual(['Scoring', { count: 10 }]);
    expect(element.textContent).toContain('Heute 12 von 60 Bewertungen genutzt');
    expect(element.querySelector('.budget-Scoring')!.textContent).toContain(de.inbox.budgets.saved);

    const limit = element.querySelector<HTMLInputElement>('.budget-Research input.limit-input')!;
    limit.value = '80';
    limit.dispatchEvent(new Event('input'));
    await settle();
    click(element, '.budget-Research button.set-limit');
    await settle();
    const set = fake.calls.find((c) => c.path === '/api/ai-budgets/{kind}/today-limit')!;
    expect([set.params?.path?.['kind'], set.body]).toEqual(['Research', { limit: 80 }]);
    expect(element.textContent).toContain('Tageslimit für heute angepasst (sonst 50).');
  });

  it('explains what waits without AI', async () => {
    const { element } = await render(
      new FakeApiClient().on('GET', '/api/ai-budgets', { status: 200, data: budgets(50, false) }),
    );

    expect(element.textContent).toContain(de.inbox.budgets.noAi);
    expect(element.querySelector('button.allow-more')).toBeNull();
  });
});
