import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { SavedPostingsPage } from './saved-postings-page';

const posting = {
  id: 'posting-1',
  title: 'Software Developer',
  companyId: 'company-1',
  companyName: 'Example Software GmbH',
  location: 'Example City',
  url: 'https://jobs.example.com/1',
  createdAt: '2026-12-01T10:00:00Z',
  archivedAt: null,
};

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [SavedPostingsPage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(SavedPostingsPage);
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

describe('SavedPostingsPage', () => {
  it('lists saved postings with links to detail, company and the original ad', async () => {
    const fake = new FakeApiClient().on('GET', '/api/postings/saved', {
      status: 200,
      data: [posting],
    });
    const { element } = await render(fake);

    expect(element.textContent).toContain('Software Developer');
    expect(element.textContent).toContain('01.12.2026');
    expect(element.querySelector('a[href="/postings/posting-1"]')).not.toBeNull();
    expect(element.querySelector('a[href="/companies/company-1"]')).not.toBeNull();
    expect(element.querySelector('a[href="https://jobs.example.com/1"]')).not.toBeNull();
  });

  it('shows a hint when there are no saved postings', async () => {
    const fake = new FakeApiClient().on('GET', '/api/postings/saved', { status: 200, data: [] });
    const { element } = await render(fake);

    expect(element.textContent).toContain(de.savedPostings.empty);
  });

  it('creates an application for a posting and opens it', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/postings/saved', { status: 200, data: [posting] })
      .on('POST', '/api/applications', { status: 201, data: { id: 'app-1' } });
    const { element, settle, navigate } = await render(fake);

    element.querySelector<HTMLButtonElement>('button.create-application')!.click();
    await settle();

    const body = fake.calls.find((c) => c.path === '/api/applications')!.body;
    expect(body).toEqual({
      status: 'Preparing',
      companyId: 'company-1',
      jobPostingId: 'posting-1',
      details: {},
    });
    expect(navigate).toHaveBeenCalledWith(['/applications', 'app-1']);
  });

  it('archives a posting and reloads the list', async () => {
    let archived = false;
    const fake = new FakeApiClient()
      .on('GET', '/api/postings/saved', () => ({ status: 200, data: archived ? [] : [posting] }))
      .on('POST', '/api/postings/{id}/archive', () => {
        archived = true;
        return { status: 204 };
      });
    const { element, settle } = await render(fake);

    element.querySelector<HTMLButtonElement>('button.archive')!.click();
    await settle();

    expect(fake.calls.find((c) => c.path === '/api/postings/{id}/archive')?.params?.path).toEqual({
      id: 'posting-1',
    });
    expect(element.textContent).toContain(de.savedPostings.empty);
  });

  it('loads archived postings when the toggle is on', async () => {
    const fake = new FakeApiClient().on('GET', '/api/postings/saved', (_, init) => ({
      status: 200,
      data: init.params?.query?.['includeArchived']
        ? [{ ...posting, archivedAt: '2026-12-05T10:00:00Z' }]
        : [],
    }));
    const { element, settle } = await render(fake);

    element.querySelector<HTMLButtonElement>('mat-slide-toggle button')!.click();
    await settle();

    expect(element.textContent).toContain(de.common.archived);
    expect(element.querySelector('button.archive')?.getAttribute('aria-label')).toBe(
      de.common.restore,
    );
    expect(element.querySelector('button.create-application')).toBeNull();
  });
});
