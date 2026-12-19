import { Clipboard } from '@angular/cdk/clipboard';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { applicationId, sampleApplication, sampleCompany } from '../testing/sample-data';
import { ReplyCompleteDialog, type ReplyCompleteDialogData } from './reply-complete-dialog';
import { ReplyPage } from './reply-page';
import type { ReplyDraft } from './reply.service';

const drafted: ReplyDraft = {
  subject: 'Re: Einladung',
  body: 'Sehr geehrter Herr Muster,\n\nvielen Dank & bis Dienstag.',
  suggestions: {
    type: 'Interview',
    receivedOn: '2026-12-15',
    contactId: 'contact-1',
    nextStep: 'Gespräch vorbereiten',
    nextStepDue: '2027-01-11',
    status: 'Interview',
  },
};

function contact(id: string, name: string, email: string | null, archivedAt: string | null = null) {
  return { id, companyId: 'c', name, role: null, email, phone: null, notes: null, archivedAt };
}

function api(options: { ai?: boolean } = {}) {
  return new FakeApiClient()
    .on('GET', '/api/applications/{id}', { status: 200, data: sampleApplication() })
    .on('GET', '/api/companies/{id}', {
      status: 200,
      data: sampleCompany({
        contacts: [
          contact('contact-1', 'Max Muster', 'max@muster.example'),
          contact('contact-2', 'Otto Alt', null, '2026-01-01T00:00:00Z'),
        ],
      }),
    })
    .on('GET', '/api/ai/status', {
      status: 200,
      data: { available: options.ai ?? true, provider: 'Claude', model: 'fake' },
    })
    .on('POST', '/api/applications/{id}/reply-draft', { status: 200, data: drafted });
}

/** `results` are what the dialogs close with, in order (confirm dialogs: boolean; completion: application). */
async function render(fake: FakeApiClient, ...results: unknown[]) {
  TestBed.configureTestingModule({
    imports: [ReplyPage],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: fake.asClient() },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: convertToParamMap({ id: applicationId }) } },
      },
    ],
  });
  const open = vi
    .spyOn(TestBed.inject(MatDialog), 'open')
    .mockImplementation(
      () => ({ afterClosed: () => of(results.shift()) }) as ReturnType<MatDialog['open']>,
    );
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  const clipboard = vi.spyOn(TestBed.inject(Clipboard), 'copy').mockReturnValue(true);
  const fixture = TestBed.createComponent(ReplyPage);
  const element = fixture.nativeElement as HTMLElement;
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const type = async (selector: string, value: string) => {
    const field = element.querySelector<HTMLInputElement | HTMLTextAreaElement>(selector)!;
    field.value = value;
    field.dispatchEvent(new Event('input'));
    await settle();
  };
  const click = async (selector: string) => {
    element.querySelector<HTMLElement>(selector)!.click();
    await settle();
  };
  const page = fixture.componentInstance;
  return { element, settle, type, click, open, navigate, clipboard, page };
}

function completionData(open: ReturnType<typeof vi.fn>): ReplyCompleteDialogData {
  const call = open.mock.calls.find((c) => c[0] === ReplyCompleteDialog)!;
  return (call[1] as { data: ReplyCompleteDialogData }).data;
}

describe('ReplyPage', () => {
  it('drafts a reply from the message and instructions', async () => {
    const fake = api();
    const { element, type, click } = await render(fake);

    expect(element.querySelector('h1')?.textContent).toContain(de.reply.title);
    await type('textarea.message', ' Einladung zum Gespräch ');
    await type('input.instructions-input', ' zusagen ');
    await click('button.create');

    expect(fake.calls.find((c) => c.method === 'POST')).toMatchObject({
      path: '/api/applications/{id}/reply-draft',
      body: { message: 'Einladung zum Gespräch', instructions: 'zusagen' },
    });
    expect(element.querySelector<HTMLInputElement>('input.subject')?.value).toBe('Re: Einladung');
    expect(element.querySelector<HTMLTextAreaElement>('textarea.body')?.value).toBe(drafted.body);
    expect(element.querySelector('button.create')?.textContent).toContain(de.reply.again);
  });

  it('does not draft without a message', async () => {
    const fake = api();
    const { click } = await render(fake);

    await click('button.create');

    expect(fake.calls.some((c) => c.method === 'POST')).toBe(false);
  });

  it('builds the mail link with recipient, subject and body', async () => {
    const { element, type, click } = await render(api());
    await type('textarea.message', 'Einladung');
    await click('button.create');

    const href = element.querySelector<HTMLAnchorElement>('a.mailto')!.getAttribute('href');

    expect(href).toBe(
      'mailto:max@muster.example?subject=Re%3A%20Einladung&body=' +
        encodeURIComponent(drafted.body),
    );
  });

  it('opens the completion dialog after copying, with message, reply and suggestions', async () => {
    const changed = sampleApplication();
    const { type, click, open, clipboard, navigate } = await render(api(), changed);
    await type('textarea.message', 'Einladung');
    await click('button.create');

    await click('button.copy');

    expect(clipboard).toHaveBeenCalledWith(drafted.body);
    const data = completionData(open);
    expect(data.message).toBe('Einladung');
    expect(data.reply).toBe(`${de.reply.subjectPrefix} Re: Einladung\n\n${drafted.body}`);
    expect(data.suggestions).toEqual(drafted.suggestions);
    expect(data.contacts.map((c) => c.name)).toEqual(['Max Muster']);
    expect(navigate).toHaveBeenCalledWith(['/applications', changed.id], { replaceUrl: true });
  });

  it('opens the completion dialog after opening the mail', async () => {
    const { element, type, click, open } = await render(api());
    await type('textarea.message', 'Einladung');
    await click('button.create');
    const link = element.querySelector<HTMLAnchorElement>('a.mailto')!;
    link.addEventListener('click', (e) => e.preventDefault());

    link.click();

    expect(open).toHaveBeenCalledWith(ReplyCompleteDialog, expect.anything());
  });

  it('asks before leaving with text that was not recorded', async () => {
    const { type, page, open } = await render(api(), false, true);

    await type('textarea.message', 'Einladung');

    expect(await page.canLeave()).toBe(false);
    expect(await page.canLeave()).toBe(true);
    expect(open).toHaveBeenCalledTimes(2);
  });

  it('leaves without asking when nothing was entered or the reply was recorded', async () => {
    const { type, click, page, open } = await render(api(), sampleApplication());

    expect(await page.canLeave()).toBe(true);
    await type('textarea.message', 'Einladung');
    await click('button.create');
    await click('button.complete');
    expect(await page.canLeave()).toBe(true);
    expect(open).toHaveBeenCalledTimes(1);
  });

  it('stays on the page when the completion dialog is cancelled', async () => {
    const { type, click, navigate, page } = await render(api(), undefined);
    await type('textarea.message', 'Einladung');
    await click('button.create');

    await click('button.complete');

    expect(navigate).not.toHaveBeenCalled();
    expect(page.hasUnsavedText()).toBe(true);
  });

  it('without AI disables drafting but still allows recording', async () => {
    const { element, click, open } = await render(api({ ai: false }));

    expect(element.querySelector<HTMLButtonElement>('button.create')?.disabled).toBe(true);
    expect(element.querySelector('.ai-off')?.textContent).toContain(de.reply.aiOff);
    await click('button.complete');
    expect(completionData(open).suggestions).toBeNull();
  });
});
