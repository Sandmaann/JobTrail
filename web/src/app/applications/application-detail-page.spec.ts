import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { samplePackage } from '../testing/package-samples';
import {
  applicationId,
  sampleApplication,
  sampleCompany,
  sampleEntry,
} from '../testing/sample-data';
import { ApplicationDetailPage } from './application-detail-page';
import type { ApplicationInput, ApplicationResponse } from './applications.service';

function api(application: ApplicationResponse = sampleApplication()): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/applications/{id}', { status: 200, data: application })
    .on('GET', '/api/companies/{id}', (_, init) => {
      const id = init.params?.path?.['id'];
      return id === 'agency-1'
        ? {
            status: 200,
            data: sampleCompany({
              id: 'agency-1',
              name: 'Sample Staffing AG',
              kind: 'Agency',
              contacts: [contact('recruiter-1', 'Sam Recruiter', 'agency-1')],
            }),
          }
        : {
            status: 200,
            data: sampleCompany({
              contacts: [contact('contact-1', 'Robin Example', application.company.id)],
            }),
          };
    })
    .on('GET', '/api/companies', {
      status: 200,
      data: [
        {
          id: application.company.id,
          name: 'Example Software GmbH',
          kind: 'Employer',
          location: null,
          rating: null,
          activeApplicationCount: 1,
          archivedAt: null,
        },
        {
          id: 'agency-1',
          name: 'Sample Staffing AG',
          kind: 'Agency',
          location: null,
          rating: null,
          activeApplicationCount: 0,
          archivedAt: null,
        },
      ],
    });
}

function contact(id: string, name: string, companyId: string) {
  return {
    id,
    companyId,
    name,
    role: null,
    email: null,
    phone: null,
    notes: null,
    archivedAt: null,
  };
}

async function render(fake: FakeApiClient, confirmed = true) {
  TestBed.configureTestingModule({
    imports: [ApplicationDetailPage],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: fake.asClient() },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: convertToParamMap({ id: applicationId }) } },
      },
    ],
  });
  const dialogOpen = vi
    .spyOn(TestBed.inject(MatDialog), 'open')
    .mockReturnValue({ afterClosed: () => of(confirmed) } as ReturnType<MatDialog['open']>);
  const fixture = TestBed.createComponent(ApplicationDetailPage);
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
  /** Clicks an entry of the "more actions" menu. */
  const menuClick = async (selector: string) => {
    await click('.more-actions');
    document.querySelector<HTMLElement>(`.mat-mdc-menu-panel ${selector}`)!.click();
    await settle();
  };
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  return { fixture, element, settle, click, menuClick, dialogOpen, navigate };
}

describe('ApplicationDetailPage', () => {
  it('shows the history entry of a new package and keeps unsaved changes', async () => {
    let application = sampleApplication();
    const fake = api()
      .on('GET', '/api/applications/{id}', () => ({ status: 200, data: application }))
      .on('GET', '/api/applications/{applicationId}/packages', { status: 200, data: [] });
    const { element, click, dialogOpen } = await render(fake);
    dialogOpen.mockReturnValue({
      afterClosed: () => of({ package: samplePackage(), notCombined: [], historyChanged: true }),
    } as ReturnType<MatDialog['open']>);
    await click('button.edit');
    const notes = element.querySelector<HTMLTextAreaElement>('[formControlName=notes]')!;
    notes.value = 'Not saved yet';
    notes.dispatchEvent(new Event('input'));

    application = sampleApplication({
      history: [sampleEntry({ content: 'Unterlagen erstellt: cv.pdf' })],
    });
    await click('.create-package');

    expect(element.querySelector('app-history-timeline')?.textContent).toContain(
      'Unterlagen erstellt: cv.pdf',
    );
    expect(notes.value).toBe('Not saved yet');
  });

  it('shows the application with posting, status and details', async () => {
    const { element } = await render(api());

    expect(element.querySelector('h1')?.textContent).toContain('Software Developer');
    expect(element.textContent).toContain('Example Software GmbH');
    expect(element.querySelector('.status')?.textContent).toContain(de.applicationStatus.Applied);
    expect(element.querySelector<HTMLAnchorElement>('a.reply')?.getAttribute('href')).toBe(
      `/applications/${applicationId}/reply`,
    );
    expect(element.textContent).toContain('Build useful things.');
    expect(element.querySelector<HTMLAnchorElement>('.links a')?.href).toBe(
      'https://jobs.example.com/1',
    );
    expect(element.querySelector('.details .next-step')?.textContent).toContain(
      'Wait for feedback',
    );
    expect(element.querySelector('[formControlName=nextStep]')).toBeNull();
  });

  it('offers only the allowed status transitions', async () => {
    const { click } = await render(api());

    await click('.change-status');

    const options = Array.from(document.querySelectorAll('.status-option')).map((o) =>
      o.textContent?.trim(),
    );
    expect(options).toEqual(
      ['Interview', 'Offer', 'Rejected', 'Withdrawn'].map(
        (s) => de.applicationStatus[s as 'Interview'],
      ),
    );
  });

  it('changes the status', async () => {
    const fake = api().on('POST', '/api/applications/{id}/status', {
      status: 200,
      data: sampleApplication({
        status: 'Interview',
        nextStatuses: ['Offer', 'Rejected', 'Withdrawn'],
      }),
    });
    const { element, click, settle } = await render(fake);

    await click('.change-status');
    (document.querySelector('.status-option') as HTMLElement).click();
    await settle();

    expect(fake.calls.find((c) => c.path === '/api/applications/{id}/status')?.body).toEqual({
      status: 'Interview',
    });
    expect(element.querySelector('.status')?.textContent).toContain(de.applicationStatus.Interview);
  });

  it('says when no further status is possible', async () => {
    const { element } = await render(
      api(sampleApplication({ status: 'Rejected', nextStatuses: [] })),
    );

    expect(element.querySelector('.change-status')).toBeNull();
    expect(element.textContent).toContain(de.applicationDetail.noTransitions);
  });

  it('saves edited details including contact and recruiter choices', async () => {
    const fake = api().on('PUT', '/api/applications/{id}', (body) => ({
      status: 200,
      data: sampleApplication({ notes: (body as ApplicationInput).notes ?? null }),
    }));
    const { element, fixture, settle, click } = await render(fake);

    await click('button.edit');
    const notes = element.querySelector<HTMLTextAreaElement>('[formControlName=notes]')!;
    notes.value = 'Strong team';
    notes.dispatchEvent(new Event('input'));
    const component = fixture.componentInstance as unknown as {
      form: { patchValue(v: object): void };
      recruiters(): { id: string; label: string }[];
      contacts(): { id: string; label: string }[];
    };
    expect(component.contacts()).toEqual([{ id: 'contact-1', label: 'Robin Example' }]);
    expect(component.recruiters()).toEqual([
      { id: 'recruiter-1', label: 'Sam Recruiter – Sample Staffing AG' },
    ]);
    component.form.patchValue({ recruiterContactId: 'recruiter-1' });
    await settle();
    await click('.save');

    const body = fake.calls.find((c) => c.method === 'PUT')?.body as ApplicationInput;
    expect(body.notes).toBe('Strong team');
    expect(body.recruiterContactId).toBe('recruiter-1');
    expect(body.salaryExpectation).toBe(65000);
    expect(element.textContent).toContain(de.common.saved);
    // back in read mode, with the saved notes
    expect(element.querySelector('[formControlName=notes]')).toBeNull();
    expect(element.querySelector('.details .notes')?.textContent).toContain('Strong team');
  });

  it('archives and restores', async () => {
    let archived = false;
    const fake = new FakeApiClient()
      .on('GET', '/api/applications/{id}', () => ({
        status: 200,
        data: sampleApplication({ archivedAt: archived ? '2026-12-01T10:00:00+00:00' : null }),
      }))
      .on('POST', '/api/applications/{id}/archive', () => ((archived = true), { status: 204 }))
      .on('POST', '/api/applications/{id}/restore', () => ((archived = false), { status: 204 }));
    const { element, menuClick } = await render(fake);

    await menuClick('.archive');
    expect(element.textContent).toContain('Archiviert seit 01.12.2026');
    await menuClick('.restore');
    expect(element.querySelector('.archived-note')).toBeNull();
  });

  it('deletes only after confirmation', async () => {
    const fake = api().on('DELETE', '/api/applications/{id}', { status: 204 });
    const declined = await render(fake, false);

    await declined.menuClick('.delete');
    expect(declined.dialogOpen).toHaveBeenCalled();
    expect(fake.calls.some((c) => c.method === 'DELETE')).toBe(false);

    TestBed.resetTestingModule();
    const accepted = await render(fake, true);
    await accepted.menuClick('.delete');
    expect(fake.calls.some((c) => c.method === 'DELETE')).toBe(true);
    expect(accepted.navigate).toHaveBeenCalledWith('/applications');
  });

  it('shows a message when the application does not exist', async () => {
    const fake = new FakeApiClient().on('GET', '/api/applications/{id}', {
      status: 404,
      error: { code: 'not_found' },
    });
    const { element } = await render(fake);

    expect(element.querySelector('[role=alert]')?.textContent).toContain(de.errors.not_found);
  });

  it('shows the history newest first and updates the next step from a new entry', async () => {
    const older = sampleEntry({
      occurredOn: '2026-11-03',
      type: 'Application',
      direction: 'Outgoing',
    });
    const newer = sampleEntry({
      occurredOn: '2026-11-20',
      type: 'Call',
      participant: 'Robin Example',
      feedback: 'Went well',
    });
    const fake = api(sampleApplication({ history: [older, newer] })).on(
      'POST',
      '/api/applications/{id}/history',
      {
        status: 200,
        data: sampleApplication({ history: [older, newer], nextStep: 'Prepare interview' }),
      },
    );
    const { element } = await render(fake);

    const entries = element.querySelectorAll('.timeline .entry');
    expect(entries[0].textContent).toContain(de.historyType.Call);
    expect(entries[0].textContent).toContain('Went well');
    expect(entries[1].textContent).toContain(de.historyType.Application);
  });

  it('discards edits on cancel and returns to the read view', async () => {
    const fake = api();
    const { element, click } = await render(fake);

    await click('button.edit');
    const nextStep = element.querySelector<HTMLInputElement>('[formControlName=nextStep]')!;
    nextStep.value = 'Changed';
    nextStep.dispatchEvent(new Event('input'));
    await click('button.cancel');

    expect(element.querySelector('[formControlName=nextStep]')).toBeNull();
    expect(element.querySelector('.details .next-step')?.textContent).toContain(
      'Wait for feedback',
    );
    expect(fake.calls.some((c) => c.method === 'PUT')).toBe(false);
  });
});
