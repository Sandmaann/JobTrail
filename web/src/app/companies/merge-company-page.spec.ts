import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { FakeApiClient } from '../testing/fake-api-client';
import { sampleCompany } from '../testing/sample-data';
import { MergeCompanyPage } from './merge-company-page';

const target = sampleCompany({ id: 'target', name: 'Muster GmbH', website: null, contacts: [] });
const other = sampleCompany({
  id: 'other',
  name: 'Muster Group',
  website: 'https://muster.example.com',
  contacts: [],
});

function api(): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/companies/{id}', (_body, init) => ({
      status: 200,
      data: init.params?.path?.['id'] === 'other' ? other : target,
    }))
    .on('GET', '/api/companies', {
      status: 200,
      data: [
        { id: 'target', name: 'Muster GmbH', kind: 'Employer', activeApplicationCount: 0 },
        { id: 'other', name: 'Muster Group', kind: 'Employer', activeApplicationCount: 0 },
      ],
    })
    .on('GET', '/api/postings', { status: 200, data: [{ id: 'p1' }, { id: 'p2' }] })
    .on('GET', '/api/applications', { status: 200, data: [{ id: 'a1' }] })
    .on('POST', '/api/companies/{id}/merge', { status: 200, data: target });
}

async function render(fake: FakeApiClient, confirmed = true) {
  TestBed.configureTestingModule({
    imports: [MergeCompanyPage],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: fake.asClient() },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: convertToParamMap({ id: 'target' }) } },
      },
    ],
  });
  vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({
    afterClosed: () => of(confirmed),
  } as ReturnType<MatDialog['open']>);
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  const fixture = TestBed.createComponent(MergeCompanyPage);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const pick = async (id: string) => {
    fixture.componentInstance['otherId'].setValue(id);
    await settle();
  };
  return { element, settle, pick, navigate };
}

describe('MergeCompanyPage', () => {
  it('offers the other companies only', async () => {
    const { element } = await render(api());

    expect(element.querySelector('h1')?.textContent).toContain('Muster GmbH');
    expect(element.querySelector('table')).toBeNull();
  });

  it('compares both companies and summarizes what moves', async () => {
    const { element, pick } = await render(api());

    await pick('other');

    const website = element.querySelector('tr[data-field=website]')!;
    expect(website.textContent).toContain('https://muster.example.com');
    expect(element.querySelector('.summary')?.textContent).toContain('2 Stellen');
    expect(element.querySelector('.summary')?.textContent).toContain('1 Bewerbungen');
  });

  it('merges with the chosen values and opens the company', async () => {
    const fake = api();
    const { element, pick, settle, navigate } = await render(fake);
    await pick('other');

    element.querySelector<HTMLButtonElement>('button.merge')!.click();
    await settle();

    const call = fake.calls.find((c) => c.method === 'POST');
    expect(call?.params?.path).toEqual({ id: 'target' });
    expect(call?.body).toMatchObject({
      sourceId: 'other',
      result: { name: 'Muster GmbH', website: 'https://muster.example.com' },
    });
    expect(navigate).toHaveBeenCalledWith(['/companies', 'target']);
  });

  it('does nothing when the merge is not confirmed', async () => {
    const fake = api();
    const { element, pick, settle } = await render(fake, false);
    await pick('other');

    element.querySelector<HTMLButtonElement>('button.merge')!.click();
    await settle();

    expect(fake.calls.some((c) => c.method === 'POST')).toBe(false);
  });
});
