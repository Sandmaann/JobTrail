import { ComponentRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { sampleApplication } from '../testing/sample-data';
import type { JobPostingInput, JobPostingResponse, SightingInput } from './applications.service';
import { PostingCard } from './posting-card';

const posting = sampleApplication().posting!;

async function render(fake: FakeApiClient, value: JobPostingResponse | null) {
  TestBed.configureTestingModule({
    imports: [PostingCard],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(PostingCard);
  (fixture.componentRef as ComponentRef<PostingCard>).setInput('posting', value);
  const changed: JobPostingResponse[] = [];
  fixture.componentInstance.changed.subscribe((p) => changed.push(p));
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
  return { element, click, type, submit, changed };
}

describe('PostingCard', () => {
  it('says when the application has no posting', async () => {
    const { element } = await render(new FakeApiClient(), null);

    expect(element.textContent).toContain(de.applicationDetail.unsolicited);
  });

  it('edits the posting', async () => {
    const fake = new FakeApiClient().on('PUT', '/api/postings/{id}', {
      status: 200,
      data: { ...posting, title: 'Senior Developer' },
    });
    const { click, type, submit, changed } = await render(fake, posting);

    await click('.edit-posting');
    await type('title', 'Senior Developer');
    await type('location', '');
    await submit();

    const body = fake.calls[0].body as JobPostingInput;
    expect(body.title).toBe('Senior Developer');
    expect(body.location).toBeNull();
    expect(body.description).toBe('Build useful things.');
    expect(changed[0].title).toBe('Senior Developer');
  });

  it('adds a link and rejects non-web links', async () => {
    const fake = new FakeApiClient().on('POST', '/api/postings/{id}/sightings', {
      status: 200,
      data: posting,
    });
    const { element, click, type, submit } = await render(fake, posting);

    await click('.add-link');
    await type('source', 'Company website');
    await type('url', 'ftp://example.com/job');
    await submit();
    expect(fake.calls.length).toBe(0);
    expect(element.textContent).toContain(de.errors.invalid_url);

    await type('url', 'https://example.com/careers/1');
    await submit();
    expect(fake.calls[0].body as SightingInput).toEqual({
      source: 'Company website',
      url: 'https://example.com/careers/1',
    });
  });
});
