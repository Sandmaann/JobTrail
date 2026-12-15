import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import type { JobPostingResponse } from '../applications/applications.service';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { formatSalaryRange, SalaryEstimatePanel } from './salary-estimate-panel';

const posting: JobPostingResponse = {
  id: 'posting-1',
  companyId: 'company-1',
  title: 'Software Developer',
  location: 'Example City',
  remote: null,
  salary: 'nach Vereinbarung',
  description: null,
  createdAt: '2026-12-01T10:00:00Z',
  archivedAt: null,
  status: 'Interesting',
  score: null,
  filter: null,
  data: { state: 'NotRequired', note: null, researchedAt: null },
  salaryEstimate: null,
  sightings: [],
};

const estimated: JobPostingResponse = {
  ...posting,
  salaryEstimate: {
    min: 55000,
    max: 68000,
    reasoning: 'Tarifvertrag als Grundlage.',
    sources: ['https://tarif.example/tv'],
    estimatedAt: '2026-12-15T09:00:00Z',
  },
};

function api(aiAvailable = true): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/ai/status', {
      status: 200,
      data: { available: aiAvailable, provider: 'Claude', model: 'fake' },
    })
    .on('POST', '/api/postings/{id}/salary-estimate', { status: 200, data: estimated });
}

async function render(fake: FakeApiClient, value: JobPostingResponse = posting) {
  TestBed.configureTestingModule({
    imports: [SalaryEstimatePanel],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(SalaryEstimatePanel);
  fixture.componentRef.setInput('posting', value);
  const changed: JobPostingResponse[] = [];
  fixture.componentInstance.changed.subscribe((p) => changed.push(p));
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const button = () => element.querySelector<HTMLButtonElement>('button.estimate')!;
  return { fixture, element, button, changed, settle };
}

describe('SalaryEstimatePanel', () => {
  it('estimates on click and reports the updated posting', async () => {
    const fake = api();
    const { element, button, changed, settle } = await render(fake);

    expect(element.textContent).toContain('nach Vereinbarung');
    expect(element.textContent).toContain(de.salaryEstimate.none);
    expect(button().textContent).toContain(de.salaryEstimate.estimate);

    button().click();
    await settle();

    expect(fake.calls.some((c) => c.path === '/api/postings/{id}/salary-estimate')).toBe(true);
    expect(changed).toEqual([estimated]);
  });

  it('shows range, reasoning, sources and the advertised salary', async () => {
    const { element, button } = await render(api(), estimated);

    expect(element.querySelector('.range')?.textContent).toContain(formatSalaryRange(55000, 68000));
    expect(element.textContent).toContain('Tarifvertrag als Grundlage.');
    expect(element.querySelector('.sources a')?.getAttribute('href')).toBe(
      'https://tarif.example/tv',
    );
    expect(element.textContent).toContain('nach Vereinbarung');
    expect(button().textContent).toContain(de.salaryEstimate.again);
  });

  it('is disabled with a hint without AI', async () => {
    const { element, button } = await render(api(false));

    expect(button().disabled).toBe(true);
    expect(element.textContent).toContain(de.salaryEstimate.aiOff);
  });

  it('shows the error of a failed estimate', async () => {
    const fake = api().on('POST', '/api/postings/{id}/salary-estimate', {
      status: 502,
      error: { code: 'ai_invalid_response' },
    });
    const { element, button, changed, settle } = await render(fake);

    button().click();
    await settle();

    expect(element.querySelector('[role=alert]')?.textContent).toContain(
      de.errors.ai_invalid_response,
    );
    expect(changed).toEqual([]);
  });
});

describe('formatSalaryRange', () => {
  it('shows one value when both ends are equal', () => {
    expect(formatSalaryRange(60000, 60000)).not.toContain('–');
  });
});
