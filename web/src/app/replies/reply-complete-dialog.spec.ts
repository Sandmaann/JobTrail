import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { todayIso } from '../shared/dates';
import { FakeApiClient } from '../testing/fake-api-client';
import { sampleApplication } from '../testing/sample-data';
import { ReplyCompleteDialog, type ReplyCompleteDialogData } from './reply-complete-dialog';

const suggestions: ReplyCompleteDialogData['suggestions'] = {
  type: 'Interview',
  receivedOn: '2026-12-15',
  contactId: 'contact-1',
  nextStep: 'Gespräch vorbereiten',
  nextStepDue: '2027-01-11',
  status: 'Interview',
};

function data(overrides: Partial<ReplyCompleteDialogData> = {}): ReplyCompleteDialogData {
  return {
    application: sampleApplication(),
    contacts: [
      {
        id: 'contact-1',
        companyId: 'c',
        name: 'Max Muster',
        role: 'Recruiting',
        email: null,
        phone: null,
        notes: null,
        archivedAt: null,
      },
    ],
    message: ' Einladung ',
    reply: 'Vielen Dank',
    suggestions,
    ...overrides,
  };
}

async function render(dialogData: ReplyCompleteDialogData, status = 200) {
  const fake = new FakeApiClient().on('POST', '/api/applications/{id}/reply-complete', {
    status,
    data: sampleApplication(),
    error: { title: 'Fehler', code: 'invalid_status_transition' },
  });
  const close = vi.fn();
  TestBed.configureTestingModule({
    imports: [ReplyCompleteDialog],
    providers: [
      { provide: API_CLIENT, useValue: fake.asClient() },
      { provide: MAT_DIALOG_DATA, useValue: dialogData },
      { provide: MatDialogRef, useValue: { close } },
    ],
  });
  const fixture = TestBed.createComponent(ReplyCompleteDialog);
  const element = fixture.nativeElement as HTMLElement;
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const toggle = async (selector: string) => {
    element.querySelector<HTMLInputElement>(`${selector} input`)!.click();
    await settle();
  };
  const save = async () => {
    element.querySelector<HTMLButtonElement>('button.save')!.click();
    await settle();
  };
  return { fake, close, element, toggle, save };
}

describe('ReplyCompleteDialog', () => {
  it('records both entries with the suggestions and the status change', async () => {
    const { fake, close, element, save } = await render(data());

    expect(element.querySelector<HTMLInputElement>('input.incoming-on')?.value).toBe('2026-12-15');
    expect(element.querySelector<HTMLInputElement>('input.next-step')?.value).toBe(
      'Gespräch vorbereiten',
    );
    expect(element.querySelector('.incoming-type')?.textContent).toContain(
      de.historyType.Interview,
    );
    expect(element.querySelector('.status')?.textContent).toContain(de.applicationStatus.Interview);
    await save();

    expect(fake.calls.at(-1)?.body).toEqual({
      incoming: {
        occurredOn: '2026-12-15',
        type: 'Interview',
        direction: 'Incoming',
        contactId: 'contact-1',
        content: 'Einladung',
        nextStep: 'Gespräch vorbereiten',
        nextStepDue: '2027-01-11',
      },
      reply: {
        occurredOn: todayIso(),
        type: 'Mail',
        direction: 'Outgoing',
        contactId: 'contact-1',
        content: 'Vielen Dank',
      },
      status: 'Interview',
    });
    expect(close).toHaveBeenCalledOnce();
  });

  it('records only the reply when the incoming message is switched off', async () => {
    const { fake, toggle, save, element } = await render(data({ suggestions: null }));

    await toggle('.record-incoming');
    expect(element.querySelector('input.incoming-on')).toBeNull();
    await save();

    expect(fake.calls.at(-1)?.body).toMatchObject({ incoming: null, status: null });
    expect((fake.calls.at(-1)?.body as { reply: unknown }).reply).not.toBeNull();
  });

  it('cannot save with nothing selected', async () => {
    const suggestionWithoutStatus = { ...suggestions!, status: null };
    const { fake, toggle, element } = await render(data({ suggestions: suggestionWithoutStatus }));

    await toggle('.record-incoming');
    await toggle('.record-reply');

    expect(element.querySelector<HTMLButtonElement>('button.save')?.disabled).toBe(true);
    expect(element.querySelector('.nothing')?.textContent).toContain(de.reply.complete.nothing);
    expect(fake.calls).toHaveLength(0);
  });

  it('ignores a suggested status that is not allowed and keeps the dialog open on errors', async () => {
    const { fake, close, element, save } = await render(
      data({ suggestions: { ...suggestions!, status: 'Preparing' } }),
      400,
    );

    await save();

    expect((fake.calls.at(-1)?.body as { status: unknown }).status).toBeNull();
    expect(close).not.toHaveBeenCalled();
    expect(element.querySelector('[role=alert]')).not.toBeNull();
  });
});
