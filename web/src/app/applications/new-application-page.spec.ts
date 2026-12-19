import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { NewApplicationPage } from './new-application-page';
import type { CreateApplicationInput } from './applications.service';

const existingCompany = {
  id: '11111111-1111-1111-1111-111111111111',
  name: 'Example Software GmbH',
  kind: 'Employer',
  location: null,
  rating: null,
  activeApplicationCount: 0,
  archivedAt: null,
};

function api(): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/companies', { status: 200, data: [existingCompany] })
    .on('POST', '/api/applications', { status: 201, data: { id: 'new-id' } });
}

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [NewApplicationPage],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(NewApplicationPage);
  await fixture.whenStable();
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
  const element = fixture.nativeElement as HTMLElement;
  const type = async (name: string, value: string) => {
    const input = element.querySelector<HTMLInputElement | HTMLTextAreaElement>(
      `[formControlName=${name}]`,
    )!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };
  const submit = async () => {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  return { fixture, element, type, submit, navigate };
}

function sentInput(fake: FakeApiClient): CreateApplicationInput {
  return fake.calls.find((c) => c.method === 'POST' && c.path === '/api/applications')!
    .body as CreateApplicationInput;
}

describe('NewApplicationPage', () => {
  it('groups the form into company, posting and state', async () => {
    const { element } = await render(
      new FakeApiClient().on('GET', '/api/companies', { status: 200, data: [] }),
    );

    const headings = [...element.querySelectorAll('.form-section h2')].map((h) =>
      h.textContent?.replace(/^\d/, '').trim(),
    );
    expect(headings).toEqual([
      de.newApplication.sections.company,
      de.newApplication.sections.posting,
      de.newApplication.sections.state,
    ]);
  });

  it('requires a company and a posting title', async () => {
    const fake = api();
    const { element, submit } = await render(fake);

    await submit();

    expect(fake.calls.some((c) => c.method === 'POST')).toBe(false);
    expect(element.textContent).toContain(de.errors.required);
  });

  it('creates an application with a new company and posting and opens it', async () => {
    const fake = api();
    const { element, type, submit, navigate } = await render(fake);

    await type('company', 'Sample Robotics AG');
    expect(element.textContent).toContain('Neue Firma „Sample Robotics AG“ wird angelegt');
    await type('postingTitle', 'Software Developer');
    await type('postingUrl', 'https://jobs.example.com/1');
    await type('nextStep', 'Wait for feedback');
    await submit();

    const input = sentInput(fake);
    expect(input.companyId).toBeNull();
    expect(input.newCompany).toEqual({ name: 'Sample Robotics AG' });
    expect(input.newPosting?.title).toBe('Software Developer');
    expect(input.newPosting?.url).toBe('https://jobs.example.com/1');
    expect(input.newPosting?.location).toBeNull();
    expect(input.status).toBe('Applied');
    expect(input.details.nextStep).toBe('Wait for feedback');
    expect(navigate).toHaveBeenCalledWith(['/applications', 'new-id'], { replaceUrl: true });
  });

  it('uses an existing company when the name matches', async () => {
    const fake = api();
    const { type, submit } = await render(fake);

    await type('company', 'example software gmbh');
    await type('postingTitle', 'Developer');
    await submit();

    expect(sentInput(fake).companyId).toBe(existingCompany.id);
    expect(sentInput(fake).newCompany).toBeNull();
  });

  it('creates an unsolicited application without posting', async () => {
    const fake = api();
    const { element, type, submit, fixture } = await render(fake);

    await type('company', 'Example Software GmbH');
    element.querySelector<HTMLInputElement>('mat-checkbox input')!.click();
    await fixture.whenStable();
    await submit();

    expect(sentInput(fake).newPosting).toBeNull();
  });

  it('rejects a link that is not http or https', async () => {
    const fake = api();
    const { element, type, submit } = await render(fake);

    await type('company', 'Example Software GmbH');
    await type('postingTitle', 'Developer');
    await type('postingUrl', 'javascript:alert(1)');
    await submit();

    expect(fake.calls.some((c) => c.method === 'POST')).toBe(false);
    expect(element.textContent).toContain(de.errors.invalid_url);
  });

  it('shows the API problem when creating fails', async () => {
    const fake = api().on('POST', '/api/applications', {
      status: 400,
      error: { code: 'invalid_reference' },
    });
    const { element, type, submit } = await render(fake);

    await type('company', 'Example Software GmbH');
    await type('postingTitle', 'Developer');
    await submit();

    expect(element.querySelector('[role=alert]')?.textContent).toContain(
      de.errors.invalid_reference,
    );
  });
});
