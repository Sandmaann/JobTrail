import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { AiLogEntryPage, prettyJson } from './ai-log-entry-page';
import type { AiLogEntry } from './ai-log.service';

const entry: AiLogEntry = {
  id: 'log-1',
  createdAt: '2026-12-01T10:00:00Z',
  purpose: 'capture',
  relatedEntityType: 'JobPosting',
  relatedEntityId: 'posting-1',
  provider: 'Claude',
  model: 'claude-haiku-5-5',
  instructions: 'Extract the posting.',
  input: 'Posting text',
  response: '{"title":"Developer"}',
  durationMs: 1234,
  inputTokens: 1000,
  outputTokens: 300,
  estimatedCostUsd: 0.00025,
  succeeded: true,
  errorCode: null,
  errorMessage: null,
};

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [AiLogEntryPage],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: fake.asClient() },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: convertToParamMap({ id: 'log-1' }) } },
      },
    ],
  });
  const fixture = TestBed.createComponent(AiLogEntryPage);
  await fixture.whenStable();
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('AiLogEntryPage', () => {
  it('shows instructions, input and the pretty-printed response', async () => {
    const element = await render(
      new FakeApiClient().on('GET', '/api/ai/log/{id}', { status: 200, data: entry }),
    );

    expect(element.querySelector('.instructions')?.textContent).toBe('Extract the posting.');
    expect(element.querySelector('.input')?.textContent).toBe('Posting text');
    expect(element.querySelector('.response')?.textContent).toBe('{\n  "title": "Developer"\n}');
    expect(element.textContent).toContain('Claude · claude-haiku-5-5');
    expect(element.querySelector('a[href="/postings/posting-1"]')).not.toBeNull();
  });

  it('shows the error of a failed call', async () => {
    const element = await render(
      new FakeApiClient().on('GET', '/api/ai/log/{id}', {
        status: 200,
        data: {
          ...entry,
          succeeded: false,
          errorCode: 'ai_timeout',
          errorMessage: 'Too slow.',
          response: null,
        },
      }),
    );

    expect(element.textContent).toContain('ai_timeout');
    expect(element.textContent).toContain('Too slow.');
    expect(element.textContent).toContain(de.aiLog.noResponse);
  });

  it('shows an error for an unknown entry', async () => {
    const element = await render(
      new FakeApiClient().on('GET', '/api/ai/log/{id}', {
        status: 404,
        error: { code: 'not_found' },
      }),
    );

    expect(element.textContent).toContain(de.errors.not_found);
  });

  it('leaves text that is not JSON unchanged', () => {
    expect(prettyJson('not json')).toBe('not json');
    expect(prettyJson(null)).toBe('');
  });
});
