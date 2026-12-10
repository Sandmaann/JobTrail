import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { CompaniesPage } from './companies-page';
import type { CompanyInput, CompanySummary } from './companies.service';

function company(overrides: Partial<CompanySummary>): CompanySummary {
  return {
    id: crypto.randomUUID(),
    name: 'Example Software GmbH',
    kind: 'Employer',
    location: null,
    rating: null,
    activeApplicationCount: 0,
    archivedAt: null,
    ...overrides,
  };
}

const companies = [
  company({ name: 'Example Software GmbH', location: 'Example City', activeApplicationCount: 2 }),
  company({ name: 'Sample Staffing AG', kind: 'Agency' }),
];

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [CompaniesPage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(CompaniesPage);
  const element = fixture.nativeElement as HTMLElement;
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const type = async (selector: string, value: string) => {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle();
  };
  return { element, settle, type };
}

describe('CompaniesPage', () => {
  it('lists companies with kind and active applications', async () => {
    const { element } = await render(
      new FakeApiClient().on('GET', '/api/companies', { status: 200, data: companies }),
    );

    const rows = element.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Example City');
    expect(rows[0].textContent).toContain('2');
    expect(rows[1].textContent).toContain(de.companyKind.Agency);
  });

  it('filters by the search text', async () => {
    const { element, type } = await render(
      new FakeApiClient().on('GET', '/api/companies', { status: 200, data: companies }),
    );

    await type('input.search', 'staff');

    const rows = element.querySelectorAll('tbody tr');
    expect(rows.length).toBe(1);
    expect(rows[0].textContent).toContain('Sample Staffing AG');
  });

  it('loads archived companies when the toggle is on', async () => {
    const fake = new FakeApiClient().on('GET', '/api/companies', { status: 200, data: [] });
    const { element, settle } = await render(fake);

    element.querySelector<HTMLButtonElement>('mat-slide-toggle button')!.click();
    await settle();

    expect(fake.calls.map((c) => c.params?.query?.['includeArchived'])).toEqual([false, true]);
  });

  it('creates a company and opens it', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/companies', { status: 200, data: [] })
      .on('POST', '/api/companies', { status: 201, data: { id: 'new-company' } });
    const { element, settle, type } = await render(fake);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    element.querySelector<HTMLButtonElement>('.new-company')!.click();
    await settle();
    await type('[formControlName=name]', ' Sample Robotics AG ');
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();

    expect(fake.calls.find((c) => c.method === 'POST')?.body as CompanyInput).toEqual({
      name: 'Sample Robotics AG',
      kind: 'Employer',
    });
    expect(navigate).toHaveBeenCalledWith(['/companies', 'new-company']);
  });

  it('shows an empty state', async () => {
    const { element } = await render(
      new FakeApiClient().on('GET', '/api/companies', { status: 200, data: [] }),
    );

    expect(element.textContent).toContain(de.companies.empty);
  });
});
