import { ComponentRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { companyId } from '../testing/sample-data';
import { ContactsCard } from './contacts-card';
import type { ContactInput, ContactResponse } from './companies.service';

function contact(overrides: Partial<ContactResponse> = {}): ContactResponse {
  return {
    id: 'contact-1',
    companyId,
    name: 'Robin Example',
    role: 'Team lead',
    email: 'robin@example.com',
    phone: null,
    notes: null,
    archivedAt: null,
    ...overrides,
  };
}

async function render(fake: FakeApiClient, contacts: ContactResponse[]) {
  TestBed.configureTestingModule({
    imports: [ContactsCard],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(ContactsCard);
  const ref = fixture.componentRef as ComponentRef<ContactsCard>;
  ref.setInput('companyId', companyId);
  ref.setInput('contacts', contacts);
  let changed = 0;
  fixture.componentInstance.changed.subscribe(() => changed++);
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
  return { element, click, type, submit, changed: () => changed };
}

describe('ContactsCard', () => {
  it('lists contacts with role and mail link', async () => {
    const { element } = await render(new FakeApiClient(), [contact()]);

    expect(element.textContent).toContain('Robin Example');
    expect(element.textContent).toContain('Team lead');
    expect(element.querySelector<HTMLAnchorElement>('a[href^=mailto]')?.href).toBe(
      'mailto:robin@example.com',
    );
  });

  it('adds a contact', async () => {
    const fake = new FakeApiClient().on('POST', '/api/companies/{id}/contacts', {
      status: 201,
      data: contact(),
    });
    const { click, type, submit, changed, element } = await render(fake, []);

    expect(element.textContent).toContain(de.companyDetail.noContacts);
    await click('.add-contact');
    await type('name', 'Sam Example');
    await type('email', 'sam@example.com');
    await submit();

    expect(fake.calls[0].params?.path).toEqual({ id: companyId });
    expect(fake.calls[0].body as ContactInput).toEqual({
      name: 'Sam Example',
      role: null,
      email: 'sam@example.com',
      phone: null,
      notes: null,
    });
    expect(changed()).toBe(1);
  });

  it('validates name and email', async () => {
    const fake = new FakeApiClient();
    const { click, type, submit, element } = await render(fake, []);

    await click('.add-contact');
    await type('email', 'not an email');
    await submit();

    expect(fake.calls.length).toBe(0);
    expect(element.textContent).toContain(de.errors.required);
    expect(element.textContent).toContain(de.auth.errors.email);
  });

  it('edits, archives and restores contacts', async () => {
    const fake = new FakeApiClient()
      .on('PUT', '/api/contacts/{id}', { status: 200, data: contact() })
      .on('POST', '/api/contacts/{id}/archive', { status: 204 })
      .on('POST', '/api/contacts/{id}/restore', { status: 204 });
    const active = await render(fake, [contact()]);

    await active.click('.edit-contact');
    await active.type('role', 'Head of development');
    await active.submit();
    expect((fake.calls[0].body as ContactInput).role).toBe('Head of development');
    await active.click('.archive-contact');
    expect(fake.calls[1].path).toBe('/api/contacts/{id}/archive');
    TestBed.resetTestingModule();

    const archived = await render(fake, [contact({ archivedAt: '2026-12-01T10:00:00+00:00' })]);
    await archived.click('.restore-contact');
    expect(fake.calls[2].path).toBe('/api/contacts/{id}/restore');
  });
});
