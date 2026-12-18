import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient, type FakeResponse } from '../testing/fake-api-client';
import { CapturePage } from './capture-page';
import type { CapturePreview, CaptureRequest } from './capture.service';

const draft = {
  company: 'Example Software GmbH',
  title: 'Software Developer',
  location: 'Example City',
  remote: 'hybrid',
  salary: null,
  description: 'Build things.',
  contact: { name: 'Erika Example', role: 'Team lead', email: null, phone: null },
  source: 'Company website',
  url: 'https://jobs.example.com/1',
};

function preview(overrides: Partial<CapturePreview> = {}): CapturePreview {
  return {
    draft,
    aiUsed: true,
    aiLogId: 'log-1',
    inputTruncated: false,
    existingCompany: null,
    existingPosting: null,
    ...overrides,
  };
}

function api(previewResponse: FakeResponse, aiAvailable = true): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/ai/status', {
      status: 200,
      data: { available: aiAvailable, provider: 'Claude', model: 'fake' },
    })
    .on('POST', '/api/capture/preview', previewResponse)
    .on('POST', '/api/capture', {
      status: 200,
      data: {
        companyId: 'company-1',
        companyCreated: true,
        postingId: 'posting-1',
        postingCreated: true,
        applicationId: null,
      },
    });
}

async function settle(fixture: { whenStable: () => Promise<unknown> }) {
  await fixture.whenStable();
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
}

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [CapturePage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(CapturePage);
  await settle(fixture);
  const element = fixture.nativeElement as HTMLElement;
  const type = async (name: string, value: string) => {
    const input = element.querySelector<HTMLInputElement | HTMLTextAreaElement>(
      `[formControlName=${name}]`,
    )!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };
  const field = (name: string) =>
    element.querySelector<HTMLInputElement | HTMLTextAreaElement>(`[formControlName=${name}]`)!
      .value;
  const submit = async () => {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle(fixture);
  };
  const click = async (text: string) => {
    const button = [...element.querySelectorAll('button')].find((b) =>
      b.textContent?.includes(text),
    )!;
    button.click();
    await settle(fixture);
  };
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  return { fixture, element, type, field, submit, click, navigate };
}

function saved(fake: FakeApiClient): CaptureRequest {
  return fake.calls.find((c) => c.method === 'POST' && c.path === '/api/capture')!
    .body as CaptureRequest;
}

describe('CapturePage', () => {
  it('asks for a link or text before creating a preview', async () => {
    const fake = api({ status: 200, data: preview() });
    const { element, submit } = await render(fake);

    await submit();

    expect(fake.calls.some((c) => c.path === '/api/capture/preview')).toBe(false);
    expect(element.textContent).toContain(de.capture.needInput);
  });

  it('fills the review form from the suggestion and saves the posting', async () => {
    const fake = api({ status: 200, data: preview() });
    const { element, type, field, submit, navigate } = await render(fake);

    await type('text', 'Posting text');
    await submit();

    const request = fake.calls.find((c) => c.path === '/api/capture/preview')!.body;
    expect(request).toEqual({ url: null, text: 'Posting text' });
    expect(field('company')).toBe('Example Software GmbH');
    expect(field('title')).toBe('Software Developer');
    expect(field('url')).toBe('https://jobs.example.com/1');
    expect(element.textContent).toContain('Erika Example');

    await submit();

    const body = saved(fake);
    expect(body.companyName).toBe('Example Software GmbH');
    expect(body.companyId).toBeNull();
    expect(body.existingPostingId).toBeNull();
    expect(body.source).toBe('Company website');
    expect(body.aiLogId).toBe('log-1');
    expect(body.application).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/postings', 'posting-1']);
  });

  it('shows known company and posting and adds the sighting to the known posting', async () => {
    const fake = api({
      status: 200,
      data: preview({
        existingCompany: { id: 'company-9', name: 'Example Software GmbH' },
        existingPosting: {
          id: 'posting-9',
          title: 'Software Developer',
          applicationIds: ['app-9'],
        },
      }),
    });
    const { element, type, submit } = await render(fake);

    await type('url', 'https://jobs.example.com/1');
    await submit();

    expect(element.textContent).toContain(de.capture.knownCompany);
    expect(element.textContent).toContain(de.capture.knownPosting);
    expect(element.querySelector('a[href="/applications/app-9"]')).not.toBeNull();

    await submit();

    const body = saved(fake);
    expect(body.companyId).toBe('company-9');
    expect(body.existingPostingId).toBe('posting-9');
  });

  it('creates an application along with the posting and opens it', async () => {
    const fake = api({ status: 200, data: preview() }).on('POST', '/api/capture', {
      status: 200,
      data: {
        companyId: 'company-1',
        companyCreated: true,
        postingId: 'posting-1',
        postingCreated: true,
        applicationId: 'app-1',
      },
    });
    const { element, type, submit, navigate, fixture } = await render(fake);

    await type('text', 'Posting text');
    await submit();
    element
      .querySelector<HTMLInputElement>('mat-checkbox[formControlName=withApplication] input')!
      .click();
    await settle(fixture);
    await type('nextStep', 'Write cover letter');
    await submit();

    expect(saved(fake).application).toEqual({
      status: 'Preparing',
      appliedOn: null,
      nextStep: 'Write cover letter',
      nextStepDue: null,
    });
    expect(navigate).toHaveBeenCalledWith(['/applications', 'app-1']);
  });

  it('asks to paste the text when the link cannot be loaded', async () => {
    const fake = api({ status: 422, error: { code: 'link_fetch_failed' } });
    const { element, type, submit } = await render(fake);

    await type('url', 'https://portal.example.com/job/1');
    await submit();

    expect(element.textContent).toContain(de.errors.link_fetch_failed);
    expect(element.querySelector('.highlight')).not.toBeNull();
    expect(element.querySelector('[formControlName=title]')).toBeNull();
  });

  it('shows the current step', async () => {
    const { element, click } = await render(
      api({ status: 503, error: { code: 'ai_unavailable' } }, false),
    );
    const current = () => element.querySelector('.steps li.current')?.textContent?.trim();

    expect(current()).toBe(de.capture.steps.source);

    await click(de.capture.manual);

    expect(current()).toBe(de.capture.steps.review);
    expect(element.querySelector('.steps li.done')?.textContent?.trim()).toBe(
      de.capture.steps.source,
    );
  });

  it('explains how to enable AI and still allows manual entry', async () => {
    const fake = api({ status: 503, error: { code: 'ai_unavailable' } }, false);
    const { element, type, field, click } = await render(fake);

    expect(element.textContent).toContain(de.capture.aiOff);

    await type('text', 'Pasted posting');
    await click(de.capture.manual);

    expect(field('company')).toBe('');
    expect(field('description')).toBe('Pasted posting');
  });

  it('marks a draft from structured data when AI is off', async () => {
    const fake = api({ status: 200, data: preview({ aiUsed: false, aiLogId: null }) }, false);
    const { element, type, submit } = await render(fake);

    await type('url', 'https://careers.example.com/jobs/7');
    await submit();

    expect(element.textContent).toContain(de.capture.fromStructuredData);
  });
});
