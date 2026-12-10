import { ComponentRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { sampleApplication, sampleEntry } from '../testing/sample-data';
import type { ApplicationResponse, HistoryEntryInput } from './applications.service';
import { HistoryTimeline } from './history-timeline';

async function render(fake: FakeApiClient, application: ApplicationResponse, confirmed = true) {
  TestBed.configureTestingModule({
    imports: [HistoryTimeline],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({
    afterClosed: () => of(confirmed),
  } as ReturnType<MatDialog['open']>);
  const fixture = TestBed.createComponent(HistoryTimeline);
  const ref = fixture.componentRef as ComponentRef<HistoryTimeline>;
  ref.setInput('application', application);
  const changed: ApplicationResponse[] = [];
  fixture.componentInstance.changed.subscribe((a) => changed.push(a));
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
  const type = async (name: string, value: string) => {
    const input = element.querySelector<HTMLInputElement | HTMLTextAreaElement>(
      `[formControlName=${name}]`,
    )!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle();
  };
  const submit = async () => {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();
  };
  return { fixture, element, click, type, submit, changed };
}

describe('HistoryTimeline', () => {
  it('shows an empty state', async () => {
    const { element } = await render(new FakeApiClient(), sampleApplication());

    expect(element.textContent).toContain(de.applicationDetail.noHistory);
  });

  it('adds an entry with next step and reports the updated application', async () => {
    const updated = sampleApplication({ nextStep: 'Prepare interview', history: [sampleEntry()] });
    const fake = new FakeApiClient().on('POST', '/api/applications/{id}/history', {
      status: 200,
      data: updated,
    });
    const { element, click, type, submit, changed } = await render(fake, sampleApplication());

    await click('.add-entry');
    await type('content', 'Invitation to an interview');
    await type('feedback', 'Sounds promising');
    await type('nextStep', 'Prepare interview');
    await type('nextStepDue', '2026-12-20');
    await submit();

    const body = fake.calls[0].body as HistoryEntryInput;
    expect(body.content).toBe('Invitation to an interview');
    expect(body.feedback).toBe('Sounds promising');
    expect(body.nextStep).toBe('Prepare interview');
    expect(body.nextStepDue).toBe('2026-12-20');
    expect(body.participant).toBeNull();
    expect(changed).toEqual([updated]);
    expect(element.querySelector('.entry-form')).toBeNull();
  });

  it('edits an existing entry', async () => {
    const entry = sampleEntry({ content: 'First version', type: 'Call' });
    const fake = new FakeApiClient().on('PUT', '/api/applications/{id}/history/{entryId}', {
      status: 200,
      data: sampleApplication({ history: [entry] }),
    });
    const { element, click, type, submit } = await render(
      fake,
      sampleApplication({ history: [entry] }),
    );

    await click('.edit-entry');
    expect(element.querySelector<HTMLTextAreaElement>('[formControlName=content]')?.value).toBe(
      'First version',
    );
    await type('content', 'Second version');
    await submit();

    const call = fake.calls[0];
    expect(call.params?.path).toEqual({ id: sampleApplication().id, entryId: entry.id });
    expect((call.body as HistoryEntryInput).content).toBe('Second version');
    expect((call.body as HistoryEntryInput).type).toBe('Call');
  });

  it('deletes an entry after confirmation', async () => {
    const entry = sampleEntry();
    const fake = new FakeApiClient().on('DELETE', '/api/applications/{id}/history/{entryId}', {
      status: 200,
      data: sampleApplication(),
    });
    const { click, changed } = await render(fake, sampleApplication({ history: [entry] }));

    await click('.delete-entry');

    expect(fake.calls[0].method).toBe('DELETE');
    expect(changed.length).toBe(1);
  });

  it('keeps the entry when deletion is not confirmed', async () => {
    const fake = new FakeApiClient();
    const { click } = await render(fake, sampleApplication({ history: [sampleEntry()] }), false);

    await click('.delete-entry');

    expect(fake.calls.length).toBe(0);
  });

  it('shows replies with the entry they answer', async () => {
    const question = sampleEntry({ occurredOn: '2026-11-10', type: 'Mail', direction: 'Incoming' });
    const answer = sampleEntry({
      occurredOn: '2026-11-11',
      type: 'Call',
      direction: 'Outgoing',
      inReplyToId: question.id,
    });
    const { element } = await render(
      new FakeApiClient(),
      sampleApplication({ history: [question, answer] }),
    );

    expect(element.querySelector('.timeline .entry')?.textContent).toContain(
      `${de.applicationDetail.inReplyTo}: 10.11.2026 · ${de.historyType.Mail}`,
    );
  });
});
