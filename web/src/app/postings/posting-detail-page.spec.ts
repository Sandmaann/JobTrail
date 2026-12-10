import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { PostingDetailPage } from './posting-detail-page';

const posting = {
  id: 'posting-1',
  companyId: 'company-1',
  title: 'Software Developer',
  location: 'Example City',
  remote: 'hybrid',
  salary: null,
  description: 'Build things.',
  createdAt: '2026-12-01T10:00:00Z',
  archivedAt: null,
  sightings: [
    {
      id: 's1',
      source: 'LinkedIn',
      url: 'https://jobs.example.com/1',
      seenAt: '2026-12-01T10:00:00Z',
    },
  ],
};

function api(): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/postings/{id}', { status: 200, data: posting })
    .on('GET', '/api/companies/{id}', {
      status: 200,
      data: { id: 'company-1', name: 'Example Software GmbH' },
    });
}

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [PostingDetailPage],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: fake.asClient() },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: convertToParamMap({ id: 'posting-1' }) } },
      },
    ],
  });
  const fixture = TestBed.createComponent(PostingDetailPage);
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

describe('PostingDetailPage', () => {
  it('shows title, company, description and links', async () => {
    const { element } = await render(api());

    expect(element.querySelector('h1')?.textContent).toContain('Software Developer');
    expect(element.textContent).toContain('Example Software GmbH');
    expect(element.textContent).toContain('Build things.');
    expect(element.querySelector('a[href="https://jobs.example.com/1"]')).not.toBeNull();
  });

  it('creates an application for the posting and opens it', async () => {
    const fake = api().on('POST', '/api/applications', { status: 201, data: { id: 'app-1' } });
    const { element, settle, navigate } = await render(fake);

    element.querySelector<HTMLButtonElement>('button.create-application')!.click();
    await settle();

    expect(navigate).toHaveBeenCalledWith(['/applications', 'app-1']);
  });

  it('archives the posting', async () => {
    let archived = false;
    const fake = api()
      .on('GET', '/api/postings/{id}', () => ({
        status: 200,
        data: { ...posting, archivedAt: archived ? '2026-12-05T10:00:00Z' : null },
      }))
      .on('POST', '/api/postings/{id}/archive', () => {
        archived = true;
        return { status: 204 };
      });
    const { element, settle } = await render(fake);

    element.querySelector<HTMLButtonElement>('button.archive')!.click();
    await settle();

    expect(element.textContent).toContain(de.common.archived);
    expect(element.querySelector('button.archive')?.textContent).toContain(de.common.restore);
  });

  it('shows an error when the posting does not exist', async () => {
    const fake = new FakeApiClient().on('GET', '/api/postings/{id}', {
      status: 404,
      error: { code: 'not_found' },
    });
    const { element } = await render(fake);

    expect(element.textContent).toContain(de.errors.not_found);
  });
});
