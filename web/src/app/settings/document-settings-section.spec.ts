import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { DocumentSettingsSection } from './document-settings-section';

const path = '/api/document-settings';

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [DocumentSettingsSection],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(DocumentSettingsSection);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const input = element.querySelector('input')!;
  const save = async (value: string) => {
    input.value = value;
    input.dispatchEvent(new Event('input'));
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();
  };
  return { element, input, save };
}

describe('DocumentSettingsSection', () => {
  it('shows and saves the network path', async () => {
    const fake = new FakeApiClient()
      .on('GET', path, { status: 200, data: { networkPath: '\\\\ALT\\docs' } })
      .on('PUT', path, { status: 200, data: { networkPath: '\\\\NAS\\docs' } });
    const { element, input, save } = await render(fake);
    expect(input.value).toBe('\\\\ALT\\docs');

    await save(' \\\\NAS\\docs\\ ');

    expect(fake.calls.find((c) => c.method === 'PUT')?.body).toEqual({
      networkPath: '\\\\NAS\\docs\\',
    });
    // the server removes the separator at the end
    expect(input.value).toBe('\\\\NAS\\docs');
    expect(element.querySelector('.saved')).not.toBeNull();
  });

  it('clears the network path', async () => {
    const fake = new FakeApiClient()
      .on('GET', path, { status: 200, data: { networkPath: '/mnt/docs' } })
      .on('PUT', path, { status: 200, data: { networkPath: null } });
    const { save } = await render(fake);

    await save('  ');

    expect(fake.calls.find((c) => c.method === 'PUT')?.body).toEqual({ networkPath: null });
  });

  it('shows why saving failed', async () => {
    const fake = new FakeApiClient()
      .on('GET', path, { status: 200, data: { networkPath: null } })
      .on('PUT', path, { status: 400, error: { code: 'out_of_range' } });
    const { element, save } = await render(fake);

    await save('x');

    expect(element.querySelector('[role=alert]')?.textContent).toContain(de.errors.out_of_range);
    expect(element.querySelector('.saved')).toBeNull();
  });
});
