import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { AiLogPage } from './ai-log-page';
import type { AiLogPage as Page, AiLogSummary } from './ai-log.service';

const item: AiLogSummary = {
  id: 'log-1',
  createdAt: '2026-12-01T10:00:00Z',
  purpose: 'capture',
  relatedEntityType: 'JobPosting',
  relatedEntityId: 'posting-1',
  provider: 'Claude',
  model: 'claude-haiku-5-5',
  durationMs: 1234,
  inputTokens: 1000,
  outputTokens: 300,
  estimatedCostUsd: 0.00025,
  succeeded: true,
  errorCode: null,
};

function page(items: AiLogSummary[], overrides: Partial<Page> = {}): Page {
  return {
    items,
    totalCount: items.length,
    page: 1,
    pageSize: 50,
    purposes: ['capture'],
    retentionDays: 90,
    totals: {
      calls: items.length,
      inputTokens: 0,
      outputTokens: 0,
      estimatedCostUsd: 0,
      durationMs: 0,
    },
    totalsByPurpose: [],
    ...overrides,
  };
}

async function render(fake: FakeApiClient, confirmed = true) {
  TestBed.configureTestingModule({
    imports: [AiLogPage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const open = vi
    .spyOn(TestBed.inject(MatDialog), 'open')
    .mockReturnValue({ afterClosed: () => of(confirmed) } as ReturnType<MatDialog['open']>);
  const fixture = TestBed.createComponent(AiLogPage);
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
  return { element, settle, type, open, fixture };
}

function lastQuery(fake: FakeApiClient) {
  return fake.calls.filter((c) => c.path === '/api/ai/log' && c.method === 'GET').at(-1)!.params
    ?.query;
}

describe('AiLogPage', () => {
  it('lists AI calls with purpose, link, model, duration, tokens, cost and result', async () => {
    const fake = new FakeApiClient().on('GET', '/api/ai/log', {
      status: 200,
      data: page([item, { ...item, id: 'log-2', succeeded: false, errorCode: 'ai_timeout' }]),
    });
    const { element } = await render(fake);

    const text = element.textContent ?? '';
    expect(text).toContain('Einträge werden nach 90 Tagen automatisch gelöscht');
    expect(text).toContain(de.aiLog.purposes.capture);
    expect(text).toContain('claude-haiku-5-5');
    expect(text).toContain('1000 / 300');
    expect(text).toContain(de.aiLog.ok);
    expect(text).toContain(de.aiLog.failed);
    expect(element.querySelector('a[href="/ai-log/log-1"]')).not.toBeNull();
    expect(element.querySelector('a[href="/postings/posting-1"]')).not.toBeNull();
  });

  it('shows the totals overall and per purpose for the selection', async () => {
    const fake = new FakeApiClient().on('GET', '/api/ai/log', {
      status: 200,
      data: page([item], {
        totalCount: 120,
        totals: {
          calls: 120,
          inputTokens: 250000,
          outputTokens: 40000,
          estimatedCostUsd: 0.4321,
          durationMs: 185000,
        },
        totalsByPurpose: [
          {
            purpose: 'scoring',
            totals: {
              calls: 100,
              inputTokens: 200000,
              outputTokens: 30000,
              estimatedCostUsd: 0.3,
              durationMs: 150000,
            },
          },
          {
            purpose: 'capture',
            totals: {
              calls: 20,
              inputTokens: 50000,
              outputTokens: 10000,
              estimatedCostUsd: 0.1321,
              durationMs: 35000,
            },
          },
        ],
      }),
    });
    const { element } = await render(fake);

    const rows = [...element.querySelectorAll('.totals tbody tr')].map((row) =>
      [...row.querySelectorAll('td')].map((cell) => cell.textContent?.trim()),
    );
    expect(rows).toEqual([
      [de.aiLog.totals.all, '120', '3 min 5 s', '250,000 / 40,000', '0.4321 $'],
      [de.aiLog.purposes.scoring, '100', '2 min 30 s', '200,000 / 30,000', '0.30 $'],
      [de.aiLog.purposes.capture, '20', '35 s', '50,000 / 10,000', '0.1321 $'],
    ]);
  });

  it('shows no totals without entries', async () => {
    const fake = new FakeApiClient().on('GET', '/api/ai/log', { status: 200, data: page([]) });
    const { element } = await render(fake);

    expect(element.querySelector('.totals')).toBeNull();
  });

  it('sends the filters and starts again on page 1', async () => {
    const fake = new FakeApiClient().on('GET', '/api/ai/log', { status: 200, data: page([item]) });
    const { element, type, settle } = await render(fake);

    await type('from', '2026-12-01');
    await type('to', '2026-12-02');
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();

    const query = lastQuery(fake)!;
    expect(query['page']).toBe(1);
    expect(query['from']).toBe(new Date(2026, 11, 1).toISOString());
    expect(query['to']).toBe(new Date(2026, 11, 3).toISOString());
    expect(query['purpose']).toBeUndefined();
    expect(query['succeeded']).toBeUndefined();
  });

  it('pages through the entries', async () => {
    const fake = new FakeApiClient().on('GET', '/api/ai/log', (_, init) => ({
      status: 200,
      data: page([item], { totalCount: 120, page: Number(init.params?.query?.['page']) }),
    }));
    const { element, settle } = await render(fake);

    expect(element.textContent).toContain('1 / 3');
    element.querySelector<HTMLButtonElement>('button.next')!.click();
    await settle();

    expect(lastQuery(fake)!['page']).toBe(2);
    expect(element.textContent).toContain('2 / 3');
  });

  it('deletes all entries after confirmation', async () => {
    let deleted = false;
    const fake = new FakeApiClient()
      .on('GET', '/api/ai/log', () => ({ status: 200, data: page(deleted ? [] : [item]) }))
      .on('DELETE', '/api/ai/log', () => {
        deleted = true;
        return { status: 204 };
      });
    const { element, settle, open } = await render(fake);

    element.querySelector<HTMLButtonElement>('button.delete-all')!.click();
    await settle();

    expect(open).toHaveBeenCalled();
    expect(element.textContent).toContain(de.aiLog.empty);
  });

  it('keeps the entries when deletion is cancelled', async () => {
    const fake = new FakeApiClient().on('GET', '/api/ai/log', { status: 200, data: page([item]) });
    const { element, settle } = await render(fake, false);

    element.querySelector<HTMLButtonElement>('button.delete-all')!.click();
    await settle();

    expect(fake.calls.some((c) => c.method === 'DELETE')).toBe(false);
  });
});
