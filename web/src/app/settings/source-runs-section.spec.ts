import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { SourceRunsSection } from './source-runs-section';

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [SourceRunsSection],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(SourceRunsSection);
  await fixture.whenStable();
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('SourceRunsSection', () => {
  it('shows counts and errors of the last runs', async () => {
    const element = await render(
      new FakeApiClient().on('GET', '/api/sources/runs', {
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
            startedAt: '2026-12-14T07:01:00Z',
            finishedAt: '2026-12-14T07:01:05Z',
            fetched: 0,
            new: 0,
            filtered: 0,
            error: 'Unauthorized',
          },
        ],
      }),
    );

    const rows = element.querySelectorAll('tbody tr');
    expect(rows[0].textContent).toContain('40 gefunden, 3 neu, 5 aussortiert');
    expect(rows[1].textContent).toContain('Fehler: Unauthorized');
    expect(rows[1].classList).toContain('failed');
  });

  it('explains when nothing was fetched yet', async () => {
    const element = await render(
      new FakeApiClient().on('GET', '/api/sources/runs', { status: 200, data: [] }),
    );

    expect(element.querySelector('.empty')?.textContent).toContain(de.settings.sources.empty);
  });
});
