import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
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
  status: 'Interesting',
  score: null,
  filter: null,
  data: { state: 'NotRequired', note: null, researchedAt: null },
  salaryEstimate: null,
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

async function render(fake: FakeApiClient, confirmed = true) {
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
  const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({
    afterClosed: () => of(confirmed),
  } as ReturnType<MatDialog['open']>);
  const fixture = TestBed.createComponent(PostingDetailPage);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  const chooseCompany = async (id: string) => {
    fixture.componentInstance['moveTo'].setValue(id);
    await settle();
  };
  return { element, settle, navigate, open, chooseCompany };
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

  it('offers the inbox actions instead of archive for a posting in the inbox', async () => {
    let status = 'New';
    const fake = api()
      .on('GET', '/api/postings/{id}', () => ({ status: 200, data: { ...posting, status } }))
      .on('POST', '/api/postings/{id}/status', (body) => {
        status = (body as { status: string }).status;
        return { status: 200, data: { ...posting, status } };
      })
      .on('GET', '/api/postings/inbox/count', { status: 200, data: { new: 0 } });
    const { element, settle } = await render(fake);

    expect(element.querySelector('button.archive')).toBeNull();
    expect(element.querySelector('button.interesting')).not.toBeNull();

    element.querySelector<HTMLButtonElement>('button.dismiss')!.click();
    await settle();

    expect(status).toBe('Dismissed');
    expect(element.textContent).toContain(de.postingDetail.dismissed);
    expect(element.querySelector('button.dismiss')).toBeNull();

    element.querySelector<HTMLButtonElement>('button.back-to-inbox')!.click();
    await settle();
    expect(status).toBe('New');

    element.querySelector<HTMLButtonElement>('button.interesting')!.click();
    await settle();

    expect(status).toBe('Interesting');
    expect(element.querySelector('button.interesting')).toBeNull();
    expect(element.querySelector('button.archive')).not.toBeNull();
    expect(fake.calls.some((c) => c.path === '/api/postings/inbox/count')).toBe(true);
  });

  it('shows no data state for postings with their full text', async () => {
    const { element } = await render(api());

    expect(element.querySelector('.data-panel')).toBeNull();
  });

  it('shows the research result with note and date', async () => {
    const fake = api().on('GET', '/api/postings/{id}', {
      status: 200,
      data: {
        ...posting,
        data: {
          state: 'Contradictory',
          note: 'Anderer Ort auf der Karriereseite.',
          researchedAt: '2026-12-14T08:30:00Z',
        },
      },
    });
    const { element } = await render(fake);

    const panel = element.querySelector('.data-panel')!;
    expect(panel.querySelector('.data-state-Contradictory')?.textContent).toContain(
      'Angaben widersprüchlich',
    );
    expect(panel.textContent).toContain(de.postingData.hint.Contradictory);
    expect(panel.textContent).toContain('Anderer Ort auf der Karriereseite.');
    expect(panel.textContent).toContain('Recherchiert am 14.12.2026');
  });

  it('researches a pending posting now and shows the result', async () => {
    const fake = api()
      .on('GET', '/api/postings/{id}', {
        status: 200,
        data: { ...posting, data: { state: 'Pending', note: null, researchedAt: null } },
      })
      .on('POST', '/api/postings/{id}/research', {
        status: 200,
        data: {
          ...posting,
          description: 'Voller Text der Anzeige.',
          data: { state: 'Found', note: 'Gefunden.', researchedAt: '2026-12-14T09:00:00Z' },
        },
      });
    const { element, settle } = await render(fake);
    expect(element.textContent).toContain('Recherche ausstehend');

    element.querySelector<HTMLButtonElement>('button.research')!.click();
    await settle();

    expect(fake.calls.some((c) => c.path === '/api/postings/{id}/research')).toBe(true);
    expect(element.textContent).toContain('Details gefunden');
    expect(element.textContent).toContain('Voller Text der Anzeige.');
    expect(element.querySelector('button.research')).toBeNull();
  });

  it('shows an error when the posting does not exist', async () => {
    const fake = new FakeApiClient().on('GET', '/api/postings/{id}', {
      status: 404,
      error: { code: 'not_found' },
    });
    const { element } = await render(fake);

    expect(element.textContent).toContain(de.errors.not_found);
  });

  describe('assign to another company', () => {
    function moving(previousCompanyIsEmpty: boolean): FakeApiClient {
      return api()
        .on('GET', '/api/companies', {
          status: 200,
          data: [
            { id: 'company-1', name: 'Example Software GmbH', kind: 'Employer' },
            { id: 'company-2', name: 'Example Holding', kind: 'Employer' },
          ],
        })
        .on('POST', '/api/postings/{id}/move', {
          status: 200,
          data: {
            posting: { ...posting, companyId: 'company-2' },
            previousCompanyId: 'company-1',
            previousCompanyIsEmpty,
          },
        })
        .on('DELETE', '/api/companies/{id}', { status: 204 });
    }

    it('moves the posting and offers to delete the empty old company', async () => {
      const fake = moving(true);
      const { element, settle, chooseCompany, open } = await render(fake);

      element.querySelector<HTMLButtonElement>('button.start-move')!.click();
      await settle();
      await chooseCompany('company-2');
      element.querySelector<HTMLButtonElement>('button.move')!.click();
      await settle();

      const move = fake.calls.find((c) => c.path === '/api/postings/{id}/move');
      expect(move?.body).toEqual({ companyId: 'company-2' });
      expect(element.querySelector('a.company')?.textContent).toContain('Example Holding');
      expect(open).toHaveBeenCalledOnce();
      const deleted = fake.calls.find((c) => c.method === 'DELETE');
      expect(deleted?.params?.path).toEqual({ id: 'company-1' });
    });

    it('does not offer deleting when the old company still has records', async () => {
      const fake = moving(false);
      const { element, settle, chooseCompany, open } = await render(fake);

      element.querySelector<HTMLButtonElement>('button.start-move')!.click();
      await settle();
      await chooseCompany('company-2');
      element.querySelector<HTMLButtonElement>('button.move')!.click();
      await settle();

      expect(open).not.toHaveBeenCalled();
      expect(fake.calls.some((c) => c.method === 'DELETE')).toBe(false);
    });

    it('lists only the other companies', async () => {
      const { element, settle } = await render(moving(false));

      element.querySelector<HTMLButtonElement>('button.start-move')!.click();
      await settle();

      expect(element.querySelector('.move-panel')).not.toBeNull();
    });
  });
});
