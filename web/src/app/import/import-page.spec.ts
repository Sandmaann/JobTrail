import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { ImportPage } from './import-page';
import { toBase64, type ImportPreview, type ImportRequest } from './import.service';

const summary = {
  companies: 2,
  contacts: 1,
  applications: 2,
  postings: 1,
  historyEntries: 1,
  skippedApplications: 0,
  skippedHistoryEntries: 0,
};

function preview(overrides: Partial<ImportPreview> = {}): ImportPreview {
  return {
    summary,
    fileProblems: [],
    unknownStatuses: [],
    applications: [
      {
        row: 2,
        company: 'Example Software GmbH',
        title: 'Backend Developer',
        status: 'Beworben',
        mappedStatus: 'Applied',
        appliedOn: '2026-11-03',
        action: 'Create',
        newCompany: true,
        problems: [],
      },
      {
        row: 3,
        company: 'Example Software GmbH',
        title: 'Frontend Developer',
        status: 'Beworben',
        mappedStatus: 'Applied',
        appliedOn: '2026-11-04',
        action: 'Create',
        newCompany: true,
        problems: [],
      },
    ],
    history: [],
    canImport: true,
    ...overrides,
  };
}

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [ImportPage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(ImportPage);
  const element = fixture.nativeElement as HTMLElement;
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const choose = async (selector: string, content: string, name: string) => {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    Object.defineProperty(input, 'files', {
      value: [new File([content], name, { type: 'text/csv' })],
    });
    input.dispatchEvent(new Event('change'));
    await settle();
  };
  const click = async (selector: string) => {
    element.querySelector<HTMLElement>(selector)!.click();
    await settle();
    await settle();
  };
  return { fixture, element, settle, choose, click };
}

function requests(fake: FakeApiClient, path: string): ImportRequest[] {
  return fake.calls.filter((c) => c.path === path).map((c) => c.body as ImportRequest);
}

describe('ImportPage', () => {
  it('encodes files as base64', async () => {
    expect(await toBase64(new Blob(['Firma;Ort\nMüller AG;Köln']))).toBe(
      btoa(String.fromCharCode(...new TextEncoder().encode('Firma;Ort\nMüller AG;Köln'))),
    );
  });

  it('needs the applications file before the preview', async () => {
    const { element } = await render(new FakeApiClient());

    expect(element.querySelector<HTMLButtonElement>('.show-preview')!.disabled).toBe(true);
  });

  it('sends both files for the preview and shows rows and summary', async () => {
    const fake = new FakeApiClient().on('POST', '/api/import/preview', {
      status: 200,
      data: preview(),
    });
    const { element, choose, click } = await render(fake);

    await choose('.applications-file', 'Firma\nExample Software GmbH', 'Bewerbungen.csv');
    await choose('.history-file', 'Datum;Firma', 'Verlauf.csv');
    await click('.show-preview');

    const sent = requests(fake, '/api/import/preview')[0];
    expect(atob(sent.applications)).toBe('Firma\nExample Software GmbH');
    expect(atob(sent.history!)).toBe('Datum;Firma');
    expect(element.querySelectorAll('.import-applications tbody tr').length).toBe(2);
    expect(element.textContent).toContain(`2 ${de.import.summaryItems.companies}`);
    expect(element.textContent).toContain(de.import.newCompany);
    expect(element.querySelector<HTMLButtonElement>('.run-import')!.disabled).toBe(false);
  });

  it('shows file problems and blocks the import', async () => {
    const fake = new FakeApiClient().on('POST', '/api/import/preview', {
      status: 200,
      data: preview({
        applications: [],
        canImport: false,
        fileProblems: [{ code: 'missing_column', column: 'Firma', value: 'Bewerbungen' }],
      }),
    });
    const { element, choose, click } = await render(fake);

    await choose('.applications-file', 'Name', 'Bewerbungen.csv');
    await click('.show-preview');

    expect(element.querySelector('.file-problem')?.textContent).toContain(
      'In „Bewerbungen“ fehlt die Spalte „Firma“.',
    );
    expect(element.querySelector<HTMLButtonElement>('.run-import')!.disabled).toBe(true);
    expect(element.textContent).toContain(de.import.blocked);
  });

  it('maps unknown statuses and refreshes the preview', async () => {
    const fake = new FakeApiClient().on('POST', '/api/import/preview', (body) => {
      const mapped = Object.keys((body as ImportRequest).statusMappings ?? {}).length > 0;
      return { status: 200, data: preview({ unknownStatuses: ['Wartet'], canImport: mapped }) };
    });
    const { element, choose, click, settle } = await render(fake);
    await choose('.applications-file', 'Firma', 'Bewerbungen.csv');
    await click('.show-preview');

    element.querySelector<HTMLElement>('.status-mapping mat-select')!.click();
    await settle();
    (
      Array.from(document.querySelectorAll('mat-option')).find((o) =>
        o.textContent?.includes(de.applicationStatus.Applied),
      ) as HTMLElement
    ).click();
    await settle();
    await settle();

    const last = requests(fake, '/api/import/preview').at(-1)!;
    expect(last.statusMappings).toEqual({ Wartet: 'Applied' });
    expect(element.querySelector<HTMLButtonElement>('.run-import')!.disabled).toBe(false);
  });

  it('lets the user assign or skip history rows of a company with several applications', async () => {
    const history = [
      {
        row: 2,
        date: '2026-11-05',
        company: 'Example Software GmbH',
        type: 'Mail',
        mappedType: 'Mail' as const,
        action: 'NeedsDecision' as const,
        applicationRow: null,
        candidateRows: [2, 3],
        problems: [
          { code: 'several_applications', column: 'Firma', value: 'Example Software GmbH' },
        ],
      },
    ];
    const fake = new FakeApiClient().on('POST', '/api/import/preview', {
      status: 200,
      data: preview({ history, canImport: false }),
    });
    const { element, choose, click, settle } = await render(fake);
    await choose('.applications-file', 'Firma', 'Bewerbungen.csv');
    await click('.show-preview');
    expect(element.textContent).toContain(
      '„Example Software GmbH“ hat mehrere Bewerbungen – bitte zuordnen.',
    );

    element.querySelector<HTMLElement>('.assignment mat-select')!.click();
    await settle();
    const options = Array.from(document.querySelectorAll('mat-option')).map((o) =>
      o.textContent?.trim(),
    );
    expect(options).toEqual([
      'Zeile 2: Backend Developer',
      'Zeile 3: Frontend Developer',
      de.import.skipEntry,
    ]);
    (document.querySelectorAll('mat-option')[1] as HTMLElement).click();
    await settle();
    await settle();

    expect(requests(fake, '/api/import/preview').at(-1)!.historyAssignments).toEqual([
      { historyRow: 2, applicationRow: 3 },
    ]);
  });

  it('imports with the decisions and shows the result', async () => {
    const fake = new FakeApiClient()
      .on('POST', '/api/import/preview', { status: 200, data: preview() })
      .on('POST', '/api/import', { status: 200, data: summary });
    const { element, choose, click } = await render(fake);
    await choose('.applications-file', 'Firma', 'Bewerbungen.csv');
    await click('.show-preview');

    await click('.run-import');

    const sent = requests(fake, '/api/import')[0];
    expect(sent.applications).toBe(requests(fake, '/api/import/preview')[0].applications);
    expect(element.textContent).toContain(de.import.done);
    expect(element.textContent).toContain(`2 ${de.import.summaryItems.applications}`);
  });

  it('shows the problem when the import is refused', async () => {
    const fake = new FakeApiClient()
      .on('POST', '/api/import/preview', { status: 200, data: preview() })
      .on('POST', '/api/import', { status: 409, error: { code: 'import_unresolved' } });
    const { element, choose, click } = await render(fake);
    await choose('.applications-file', 'Firma', 'Bewerbungen.csv');
    await click('.show-preview');

    await click('.run-import');

    expect(element.querySelector('[role=alert]')?.textContent).toContain(
      de.errors.import_unresolved,
    );
  });
});
