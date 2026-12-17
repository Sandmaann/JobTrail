import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { API_CLIENT } from '../api/api-client';
import type { MasterDocument } from '../documents/master-documents.service';
import { de } from '../i18n/de';
import { todayIso } from '../shared/dates';
import { FakeApiClient } from '../testing/fake-api-client';
import { samplePackage } from '../testing/package-samples';
import { CreatePackageDialog } from './create-package-dialog';

const createPath = '/api/applications/{applicationId}/packages';
const pdf = 'application/pdf';

function document(id: string, byDefault: boolean, contentType = pdf): MasterDocument {
  const version = (number: number) => ({
    id: `${id}-v${number}`,
    number,
    fileName: `${id}-${number}`,
    contentType,
    size: 1000,
    uploadedAt: '2026-12-01T08:00:00Z',
  });
  return {
    id,
    name: id,
    kind: 'Other',
    selectedByDefault: byDefault,
    createdAt: '2026-12-01T08:00:00Z',
    versions: [version(2), version(1)],
  };
}

interface Setup {
  documents?: MasterDocument[];
  letter?: string | null;
  isComplete?: boolean;
}

function api({ documents = [], letter = null, isComplete = true }: Setup): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/master-documents', { status: 200, data: documents })
    .on('GET', '/api/applications/{id}/cover-letter', {
      status: 200,
      data: { text: letter, updatedAt: null },
    })
    .on('GET', '/api/cover-letter-layout', {
      status: 200,
      data: { settings: {}, files: [], isComplete },
    })
    .on('POST', createPath, {
      status: 201,
      data: { package: samplePackage(), notCombined: [] },
    });
}

async function render(fake: FakeApiClient) {
  const close = vi.fn();
  TestBed.configureTestingModule({
    imports: [CreatePackageDialog],
    providers: [
      { provide: API_CLIENT, useValue: fake.asClient() },
      { provide: MAT_DIALOG_DATA, useValue: { applicationId: 'application-1' } },
      { provide: MatDialogRef, useValue: { close } },
    ],
  });
  const fixture = TestBed.createComponent(CreatePackageDialog);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const click = async (target: string | HTMLElement) => {
    (typeof target === 'string' ? element.querySelector<HTMLElement>(target)! : target).click();
    await settle();
  };
  const type = async (name: string, value: string) => {
    const input = element.querySelector<HTMLInputElement>(`[formControlName=${name}]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle();
  };
  const submit = async () => {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();
  };
  const boxes = () => [...element.querySelectorAll<HTMLInputElement>('.document input')];
  const created = () => fake.calls.find((c) => c.path === createPath)?.body;
  return { element, close, click, type, submit, boxes, created };
}

describe('CreatePackageDialog', () => {
  it('preselects the default documents and the cover letter', async () => {
    const documents = [document('cv', true), document('reference', false)];
    const { boxes, close, created, submit } = await render(api({ documents, letter: 'Text' }));

    expect(boxes().map((b) => b.checked)).toEqual([true, false]);
    await submit();

    expect(created()).toEqual({
      documentVersionIds: ['cv-v2'],
      coverLetter: { title: null, subject: null, date: todayIso() },
      combine: true,
      addHistoryEntry: true,
      coverLetterFileName: null,
      combinedFileName: null,
    });
    expect(close).toHaveBeenCalledWith({
      package: samplePackage(),
      notCombined: [],
      historyChanged: true,
    });
  });

  it('sends the documents in list order with the chosen names and options', async () => {
    const documents = [document('cv', false), document('reference', true)];
    const { boxes, click, created, submit, type } = await render(
      api({ documents, letter: 'Text' }),
    );

    await click(boxes()[0]);
    await type('subject', ' Bewerbung als Tester ');
    await type('date', '2026-12-20');
    await type('combinedFileName', 'Unterlagen Erika');
    await click('.history input');
    await submit();

    expect(created()).toEqual({
      documentVersionIds: ['cv-v2', 'reference-v2'],
      coverLetter: { title: null, subject: 'Bewerbung als Tester', date: '2026-12-20' },
      combine: true,
      addHistoryEntry: false,
      coverLetterFileName: null,
      combinedFileName: 'Unterlagen Erika',
    });
  });

  it('leaves the cover letter out on request', async () => {
    const { click, created, element, submit } = await render(
      api({ documents: [document('cv', true)], letter: 'Text' }),
    );

    await click('.cover-letter input');
    expect(element.querySelector('.preview')).toBeNull();
    await submit();

    expect(created()).toMatchObject({ coverLetter: null, documentVersionIds: ['cv-v2'] });
  });

  it('says why there is no cover letter', async () => {
    const { element } = await render(api({ documents: [document('cv', true)] }));

    expect(element.querySelector('.letter-problem')?.textContent).toContain(
      de.packages.create.noLetter,
    );
    expect(element.querySelector<HTMLInputElement>('.cover-letter input')!.disabled).toBe(true);
  });

  it('says when the layout is incomplete', async () => {
    const { element } = await render(api({ letter: 'Text', isComplete: false }));

    expect(element.querySelector('.letter-problem')?.textContent).toContain(
      de.errors.cover_letter_layout_incomplete,
    );
  });

  it('cannot create an empty package', async () => {
    const { created, element, submit } = await render(api({}));

    expect(element.querySelector<HTMLButtonElement>('button.create')!.disabled).toBe(true);
    expect(element.querySelector('.no-documents')).not.toBeNull();
    await submit();

    expect(created()).toBeUndefined();
  });

  it('names files that cannot go into the combined PDF', async () => {
    const documents = [document('cv', true), document('photo', true, 'image/png')];
    const { element } = await render(api({ documents }));

    expect(element.querySelector('.not-combined')?.textContent).toContain('photo-2');
  });

  it('does not offer a combined PDF without any PDF', async () => {
    const { created, element, submit } = await render(
      api({ documents: [document('photo', true, 'image/png')] }),
    );

    expect(element.querySelector('.combine')).toBeNull();
    await submit();

    expect(created()).toMatchObject({ combine: false });
  });

  it('shows the cover letter PDF with the entered values', async () => {
    const open = vi.spyOn(window, 'open').mockReturnValue(null);
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:letter');
    const fake = api({ letter: 'Text' }).on('POST', '/api/applications/{id}/cover-letter/pdf', {
      status: 200,
      data: new Blob(['%PDF-1.7']),
    });
    const { click, close, type } = await render(fake);

    await type('title', 'Anschreiben Muster');
    await click('.preview');

    const call = fake.calls.find((c) => c.path.endsWith('/pdf'));
    expect(call?.body).toEqual({ title: 'Anschreiben Muster', subject: null, date: todayIso() });
    expect(open).toHaveBeenCalledWith('blob:letter', '_blank', 'noopener');
    expect(close).not.toHaveBeenCalled();
  });

  it('keeps the dialog open and shows the problem when creating fails', async () => {
    const fake = api({ letter: 'Text' }).on('POST', createPath, {
      status: 422,
      error: { code: 'pdf_text_too_long', values: { lines: 3 } },
    });
    const { close, element, submit } = await render(fake);

    await submit();

    expect(element.querySelector('[role=alert]')?.textContent).toContain('etwa 3');
    expect(close).not.toHaveBeenCalled();
  });

  it('needs a date for the cover letter', async () => {
    const { created, submit, type } = await render(api({ letter: 'Text' }));

    await type('date', '');
    await submit();

    expect(created()).toBeUndefined();
  });
});
