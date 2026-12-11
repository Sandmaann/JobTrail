import { createApiClient } from '../api/client.ts';
import type { ReadResult } from '../page/active-tab.ts';
import { texts } from '../texts.ts';
import type { CapturePreview } from './capture.ts';
import { renderPopup, type PopupDeps } from './popup.ts';

const settings = { serverUrl: 'https://jobtrail.example.org', token: 'jt_test' };
const page: ReadResult = {
  ok: true,
  page: {
    url: 'https://jobs.example.com/1',
    title: 'Software Developer',
    jobPosting: null,
    text: 'Software Developer at Example Software GmbH',
  },
};

const preview: CapturePreview = {
  draft: {
    company: 'Example Software GmbH',
    title: 'Software Developer',
    location: 'Example City',
    remote: 'hybrid',
    salary: null,
    description: 'Build things.',
    contact: null,
    source: 'Company website',
    url: 'https://jobs.example.com/1',
  },
  aiUsed: true,
  aiLogId: 'log-1',
  inputTruncated: false,
  existingCompany: null,
  existingPosting: null,
};

type Route = (body: unknown) => Response | Promise<Response>;

function setup(routes: Record<string, Route>, overrides: Partial<PopupDeps> = {}) {
  const requests: { path: string; body: unknown }[] = [];
  const fetchImpl = async (request: Request) => {
    const path = `${request.method} ${new URL(request.url).pathname}`;
    const body = request.method === 'POST' ? await request.json() : null;
    requests.push({ path, body });
    const route = routes[path];
    return route ? route(body) : new Response(null, { status: 404 });
  };
  const deps = {
    load: vi.fn(async () => settings),
    openOptions: vi.fn(),
    readTab: vi.fn(async () => page),
    createClient: vi.fn(() => createApiClient(settings.serverUrl, settings.token, fetchImpl)),
    openTab: vi.fn(),
    ...overrides,
  };
  return { deps, requests };
}

const ok = (data: unknown) => () => Response.json(data);
const problem = (status: number, code?: string) => () =>
  Response.json(
    { status, code },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  );
const nothingKnown = ok({ company: null, posting: null });

async function render(deps: PopupDeps) {
  const root = document.createElement('main');
  await renderPopup(root, deps);
  await settle();
  return root;
}

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

function input(root: HTMLElement, name: string) {
  return root.querySelector<HTMLInputElement>(`input[name=${name}]`)!;
}

async function click(root: HTMLElement, selector: string) {
  root.querySelector<HTMLButtonElement>(selector)!.click();
  await settle();
  await settle();
}

describe('renderPopup', () => {
  it('links to the options page when not configured', async () => {
    const { deps } = setup({}, { load: vi.fn(async () => null) });
    const root = await render(deps);

    await click(root, '.open-options');

    expect(root.textContent).toContain(texts.popup.notConfigured);
    expect(deps.openOptions).toHaveBeenCalled();
    expect(deps.readTab).not.toHaveBeenCalled();
  });

  it('reports pages it cannot read', async () => {
    const { deps } = setup(
      {},
      { readTab: vi.fn(async () => ({ ok: false, reason: 'restricted' }) as const) },
    );
    const root = await render(deps);

    expect(root.textContent).toContain(texts.popup.restricted);
  });

  it('shows the AI preview with editable fields and sends the page text', async () => {
    const { deps, requests } = setup({
      'GET /api/capture/known': nothingKnown,
      'POST /api/capture/preview': ok(preview),
    });
    const root = await render(deps);

    expect(input(root, 'company').value).toBe('Example Software GmbH');
    expect(input(root, 'title').value).toBe('Software Developer');
    expect(input(root, 'location').value).toBe('Example City');
    expect(input(root, 'remote').value).toBe('hybrid');
    expect(input(root, 'salary').value).toBe('');
    expect(requests.find((r) => r.path === 'POST /api/capture/preview')?.body).toEqual({
      url: 'https://jobs.example.com/1',
      text: 'Software Developer at Example Software GmbH',
    });
  });

  it('saves the edited posting alone and opens it in JobTrail', async () => {
    const { deps, requests } = setup({
      'GET /api/capture/known': nothingKnown,
      'POST /api/capture/preview': ok(preview),
      'POST /api/capture': ok({
        companyId: 'company-1',
        companyCreated: true,
        postingId: 'posting-1',
        postingCreated: true,
        applicationId: null,
      }),
    });
    const root = await render(deps);

    input(root, 'salary').value = '60–70k';
    await click(root, '.save-posting');

    expect(requests.find((r) => r.path === 'POST /api/capture')?.body).toMatchObject({
      companyName: 'Example Software GmbH',
      title: 'Software Developer',
      salary: '60–70k',
      description: 'Build things.',
      url: 'https://jobs.example.com/1',
      aiLogId: 'log-1',
      application: null,
    });
    expect(root.textContent).toContain(texts.popup.savedPosting);
    await click(root, '.open-record');
    expect(deps.openTab).toHaveBeenCalledWith('https://jobtrail.example.org/postings/posting-1');
  });

  it('saves with an application and links to the application', async () => {
    const { deps, requests } = setup({
      'GET /api/capture/known': nothingKnown,
      'POST /api/capture/preview': ok(preview),
      'POST /api/capture': ok({
        companyId: 'company-1',
        companyCreated: false,
        postingId: 'posting-1',
        postingCreated: true,
        applicationId: 'application-1',
      }),
    });
    const root = await render(deps);

    await click(root, '.save-application');
    await click(root, '.open-record');

    expect(requests.find((r) => r.path === 'POST /api/capture')?.body).toMatchObject({
      application: { status: 'Preparing' },
    });
    expect(deps.openTab).toHaveBeenCalledWith(
      'https://jobtrail.example.org/applications/application-1',
    );
  });

  it('shows a known posting and adds the sighting to it', async () => {
    const known = {
      id: 'posting-9',
      title: 'Software Developer',
      applicationIds: ['application-9'],
    };
    const company = { id: 'company-9', name: 'Example Software GmbH' };
    const { deps, requests } = setup({
      'GET /api/capture/known': ok({ company, posting: known }),
      'POST /api/capture/preview': ok({
        ...preview,
        existingCompany: company,
        existingPosting: known,
      }),
      'POST /api/capture': ok({
        companyId: 'company-9',
        companyCreated: false,
        postingId: 'posting-9',
        postingCreated: false,
        applicationId: null,
      }),
    });
    const root = await render(deps);

    expect(root.textContent).toContain(
      'Bereits in JobTrail: Software Developer (Example Software GmbH)',
    );
    expect(root.textContent).toContain('1 Bewerbung(en) dazu');
    await click(root, '.save-posting');

    expect(requests.find((r) => r.path === 'POST /api/capture')?.body).toMatchObject({
      companyId: 'company-9',
      existingPostingId: 'posting-9',
    });
    expect(root.textContent).toContain(texts.popup.savedSighting);
  });

  it('requires company and title', async () => {
    const { deps, requests } = setup({
      'GET /api/capture/known': nothingKnown,
      'POST /api/capture/preview': ok(preview),
    });
    const root = await render(deps);

    input(root, 'title').value = ' ';
    await click(root, '.save-posting');

    expect(root.textContent).toContain(texts.popup.required);
    expect(requests.some((r) => r.path === 'POST /api/capture')).toBe(false);
  });

  it.each([
    [problem(401), texts.popup.errors.unauthorized],
    [problem(422, 'capture_not_a_posting'), texts.popup.errors.notAPosting],
    [problem(503, 'ai_unavailable'), texts.popup.errors.aiUnavailable],
    [problem(504, 'ai_timeout'), texts.popup.errors.aiTimeout],
  ])('explains a failed preview', async (route, message) => {
    const { deps } = setup({
      'GET /api/capture/known': nothingKnown,
      'POST /api/capture/preview': route,
    });
    const root = await render(deps);

    expect(root.querySelector('.error')?.textContent).toBe(message);
    expect(root.querySelector('.retry')).not.toBeNull();
  });

  it('offers the options page when the token is rejected', async () => {
    const { deps } = setup({
      'GET /api/capture/known': problem(401),
      'POST /api/capture/preview': problem(401),
    });
    const root = await render(deps);

    await click(root, '.open-options');

    expect(deps.openOptions).toHaveBeenCalled();
  });

  it('reports an unreachable server and retries', async () => {
    let calls = 0;
    const { deps } = setup({
      'GET /api/capture/known': nothingKnown,
      'POST /api/capture/preview': () => {
        calls++;
        if (calls === 1) {
          throw new TypeError('Failed to fetch');
        }
        return Response.json(preview);
      },
    });
    const root = await render(deps);
    expect(root.querySelector('.error')?.textContent).toBe(texts.popup.errors.unreachable);

    await click(root, '.retry');

    expect(input(root, 'company').value).toBe('Example Software GmbH');
  });
});
