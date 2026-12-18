import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { applicationId, companyId, sampleCompany } from '../testing/sample-data';
import { CompanyDetailPage } from './company-detail-page';
import type { CompanyInput, CompanyResponse, JobPostingSummary } from './companies.service';
import type { ApplicationSummary } from '../applications/applications.service';

const application: ApplicationSummary = {
  id: applicationId,
  companyId,
  companyName: 'Example Software GmbH',
  title: 'Software Developer',
  status: 'Interview',
  appliedOn: '2026-11-02',
  interest: 4,
  nextStep: null,
  nextStepDue: null,
  lastContactOn: null,
  archivedAt: null,
};

const posting: JobPostingSummary = {
  id: 'posting-1',
  title: 'Software Developer',
  location: 'Example City',
  url: 'https://jobs.example.com/1',
  createdAt: '2026-11-01T10:00:00+00:00',
  archivedAt: null,
  status: 'Interesting',
  applicationIds: [applicationId],
};

function api(
  company: CompanyResponse = sampleCompany(),
  applications: ApplicationSummary[] = [application],
  postings: JobPostingSummary[] = [posting],
): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/companies/{id}', { status: 200, data: company })
    .on('GET', '/api/applications', { status: 200, data: applications })
    .on('GET', '/api/postings', { status: 200, data: postings });
}

async function render(fake: FakeApiClient, confirmed = true) {
  TestBed.configureTestingModule({
    imports: [CompanyDetailPage],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: fake.asClient() },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: convertToParamMap({ id: companyId }) } },
      },
    ],
  });
  const dialogOpen = vi
    .spyOn(TestBed.inject(MatDialog), 'open')
    .mockReturnValue({ afterClosed: () => of(confirmed) } as ReturnType<MatDialog['open']>);
  const fixture = TestBed.createComponent(CompanyDetailPage);
  const element = fixture.nativeElement as HTMLElement;
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const click = async (selector: string) => {
    element.querySelector<HTMLElement>(selector)!.click();
    await settle();
  };
  /** Opens the "more actions" menu and returns the entry, or null if it is not offered. */
  const menuItem = async (selector: string) => {
    await click('.more-actions');
    return document.querySelector<HTMLElement>(`.mat-mdc-menu-panel ${selector}`);
  };
  const menuClick = async (selector: string) => {
    (await menuItem(selector))!.click();
    await settle();
  };
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  return { element, settle, click, menuItem, menuClick, dialogOpen, navigate };
}

describe('CompanyDetailPage', () => {
  it('shows company data, applications and postings with links', async () => {
    const { element } = await render(api());

    expect(element.querySelector('h1')?.textContent).toContain('Example Software GmbH');
    expect(element.querySelector('[formControlName=name]')).toBeNull();
    expect(element.querySelector('.company-data .facts')).not.toBeNull();
    const applicationLink = element.querySelector<HTMLAnchorElement>('.company-applications a')!;
    expect(applicationLink.getAttribute('href')).toBe(`/applications/${applicationId}`);
    expect(element.querySelector('.company-applications')?.textContent).toContain(
      de.applicationStatus.Interview,
    );
    const postingLinks = element.querySelectorAll<HTMLAnchorElement>('.company-postings a');
    expect(postingLinks[0].getAttribute('href')).toBe('/postings/posting-1');
    expect(postingLinks[1].href).toBe('https://jobs.example.com/1');
    expect(postingLinks[2].getAttribute('href')).toBe(`/applications/${applicationId}`);
  });

  it('asks for all applications and postings of the company, archived included', async () => {
    const fake = api();
    await render(fake);

    expect(fake.calls.find((c) => c.path === '/api/applications')?.params?.query).toEqual({
      companyId,
      includeArchived: true,
    });
    expect(fake.calls.find((c) => c.path === '/api/postings')?.params?.query).toEqual({
      companyId,
      includeArchived: true,
    });
  });

  it('saves edited company data', async () => {
    const fake = api().on('PUT', '/api/companies/{id}', (body) => ({
      status: 200,
      data: sampleCompany({ name: (body as CompanyInput).name }),
    }));
    const { element, settle, click } = await render(fake);

    await click('button.edit');
    const name = element.querySelector<HTMLInputElement>('[formControlName=name]')!;
    name.value = 'Example Software SE';
    name.dispatchEvent(new Event('input'));
    const website = element.querySelector<HTMLInputElement>('[formControlName=website]')!;
    website.value = 'https://example.com';
    website.dispatchEvent(new Event('input'));
    await settle();
    await click('.save');

    const body = fake.calls.find((c) => c.method === 'PUT')?.body as CompanyInput;
    expect(body).toEqual({
      name: 'Example Software SE',
      kind: 'Employer',
      location: null,
      website: 'https://example.com',
      rating: null,
      notes: null,
    });
    expect(element.textContent).toContain(de.common.saved);
  });

  it('offers delete only without related data and asks first', async () => {
    const withData = await render(api());
    expect(await withData.menuItem('.delete')).toBeNull();
    TestBed.resetTestingModule();

    const fake = api(sampleCompany(), [], []).on('DELETE', '/api/companies/{id}', { status: 204 });
    const empty = await render(fake);
    await empty.menuClick('.delete');

    expect(empty.dialogOpen).toHaveBeenCalled();
    expect(fake.calls.some((c) => c.method === 'DELETE')).toBe(true);
    expect(empty.navigate).toHaveBeenCalledWith('/companies');
  });

  it('does not delete when the dialog is cancelled', async () => {
    const fake = api(sampleCompany(), [], []);
    const { menuClick } = await render(fake, false);

    await menuClick('.delete');

    expect(fake.calls.some((c) => c.method === 'DELETE')).toBe(false);
  });

  it('archives and restores', async () => {
    let archived = false;
    const fake = api()
      .on('GET', '/api/companies/{id}', () => ({
        status: 200,
        data: sampleCompany({ archivedAt: archived ? '2026-12-01T10:00:00+00:00' : null }),
      }))
      .on('POST', '/api/companies/{id}/archive', () => ((archived = true), { status: 204 }))
      .on('POST', '/api/companies/{id}/restore', () => ((archived = false), { status: 204 }));
    const { element, menuClick } = await render(fake);

    await menuClick('.archive');
    expect(element.textContent).toContain('Archiviert seit 01.12.2026');
    await menuClick('.restore');
    expect(element.querySelector('.archived-note')).toBeNull();
  });
});
