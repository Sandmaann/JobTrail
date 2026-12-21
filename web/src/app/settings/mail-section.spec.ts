import { Clipboard } from '@angular/cdk/clipboard';
import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { MailSection } from './mail-section';
import type { MailRunSummary } from './mail.service';

const run: MailRunSummary = {
  startedAt: '2026-12-14T07:30:00Z',
  finishedAt: '2026-12-14T07:31:00Z',
  read: 5,
  extracted: 3,
  unrecognized: 2,
  postings: 12,
  new: 7,
  waiting: 1,
  error: null,
};

function api(
  latestRun: MailRunSummary | null = run,
  mailboxAddress: string | null = 'x7k2q@mail.example.com',
  reprocessRequestedAt: string | null = null,
): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/mail/status', {
      status: 200,
      data: { latestRun, unrecognizedTotal: 9, mailboxAddress, reprocessRequestedAt },
    })
    .on('GET', '/api/mail/senders', {
      status: 200,
      data: { allowedSenders: ['stepstone.de', 'indeed.com'], aliasDomains: ['passmail.net'] },
    });
}

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [MailSection],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(MailSection);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  return { element: fixture.nativeElement as HTMLElement, settle };
}

describe('MailSection', () => {
  it('shows the mailbox address and copies it', async () => {
    const { element, settle } = await render(api());
    const copy = vi.spyOn(TestBed.inject(Clipboard), 'copy').mockReturnValue(true);

    expect(element.querySelector('.mailbox-address')!.textContent).toBe('x7k2q@mail.example.com');
    (element.querySelector('.copy-address') as HTMLElement).click();
    await settle();

    expect(copy).toHaveBeenCalledWith('x7k2q@mail.example.com');
    expect(element.textContent).toContain(de.settings.mail.addressCopied);
  });

  it('shows no address before the first run', async () => {
    const { element } = await render(api(null, null));

    expect(element.querySelector('.mailbox-address')).toBeNull();
  });

  it('shows the last run with its counts and the unrecognized mails', async () => {
    const { element } = await render(api());

    expect(element.textContent).toContain('Letzter Abruf: 14.12.2026');
    expect(element.textContent).toContain(
      '5 Mails gefunden, 3 von der KI gelesen, 2 nicht erkannt, 12 Stellen, davon 7 neu · 1 warten auf das Tageslimit',
    );
    expect(element.textContent).toContain('Nicht erkannt in den letzten 90 Tagen: 9 Mails');
  });

  it('shows the error of a failed run', async () => {
    const { element } = await render(api({ ...run, error: 'Login failed' }));

    const result = element.querySelector('.run-result')!;
    expect(result.textContent).toContain('Fehler: Login failed');
    expect(result.classList).toContain('failed');
  });

  it('explains where the mailbox is set up before the first run', async () => {
    const { element } = await render(api(null));

    expect(element.textContent).toContain(de.settings.mail.noRun);
  });

  it('edits the sender allowlist one per line', async () => {
    const fake = api().on('PUT', '/api/mail/senders', {
      status: 200,
      data: { allowedSenders: ['stepstone.de', 'jobs@example.com'], aliasDomains: [] },
    });
    const { element, settle } = await render(fake);
    const textarea = element.querySelector<HTMLTextAreaElement>('.senders textarea')!;
    const aliases = element.querySelector<HTMLTextAreaElement>('.alias-domains textarea')!;
    expect(textarea.value).toBe('stepstone.de\nindeed.com');
    expect(aliases.value).toBe('passmail.net');

    textarea.value = 'stepstone.de\n\n  jobs@example.com  \n';
    textarea.dispatchEvent(new Event('input'));
    aliases.value = '\n';
    aliases.dispatchEvent(new Event('input'));
    element.querySelector<HTMLButtonElement>('button.save-senders')!.click();
    await settle();

    expect(
      fake.calls.find((c) => c.path === '/api/mail/senders' && c.method === 'PUT')!.body,
    ).toEqual({
      allowedSenders: ['stepstone.de', 'jobs@example.com'],
      aliasDomains: [],
    });
    expect(element.textContent).toContain(de.settings.mail.saved);
  });

  it('shows why the allowlist was rejected', async () => {
    const fake = api().on('PUT', '/api/mail/senders', {
      status: 400,
      error: { code: 'invalid_value' },
    });
    const { element, settle } = await render(fake);

    element.querySelector<HTMLButtonElement>('button.save-senders')!.click();
    await settle();

    expect(element.querySelector('[role="alert"]')).not.toBeNull();
  });

  it('requests reading the unrecognized mails again', async () => {
    const fake = api().on('POST', '/api/mail/reprocess', {
      status: 200,
      data: {
        latestRun: run,
        unrecognizedTotal: 9,
        mailboxAddress: 'x7k2q@mail.example.com',
        reprocessRequestedAt: '2026-12-14T08:00:00Z',
      },
    });
    const { element, settle } = await render(fake);

    element.querySelector<HTMLButtonElement>('button.reprocess')!.click();
    await settle();

    expect(fake.calls.some((c) => c.path === '/api/mail/reprocess' && c.method === 'POST')).toBe(
      true,
    );
    expect(element.querySelector('button.reprocess')).toBeNull();
    expect(element.querySelector('.reprocess-pending')!.textContent).toContain('14.12.2026');
  });

  it('shows a pending request instead of the button', async () => {
    const { element } = await render(api(run, 'x7k2q@mail.example.com', '2026-12-14T08:00:00Z'));

    expect(element.querySelector('button.reprocess')).toBeNull();
    expect(element.querySelector('.reprocess-pending')).not.toBeNull();
  });

  it('offers no reprocessing before the first run', async () => {
    const { element } = await render(api(null));

    expect(element.querySelector('button.reprocess')).toBeNull();
  });
});
