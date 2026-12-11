import { texts } from '../texts.ts';
import { renderPopup } from './popup.ts';

describe('renderPopup', () => {
  it('links to the options page when not configured', async () => {
    const root = document.createElement('main');
    const openOptions = vi.fn();

    await renderPopup(root, { version: '0.1.0', load: async () => null, openOptions });
    root.querySelector<HTMLButtonElement>('.open-options')!.click();

    expect(root.textContent).toContain(texts.popup.notConfigured);
    expect(openOptions).toHaveBeenCalled();
  });

  it('shows the name and version when configured', async () => {
    const root = document.createElement('main');

    await renderPopup(root, {
      version: '0.1.0',
      load: async () => ({ serverUrl: 'https://jobtrail.example.org', token: 'jt_x' }),
      openOptions: vi.fn(),
    });

    expect(root.querySelector('h1')?.textContent).toBe('Shukatsu');
    expect(root.textContent).toContain('Version 0.1.0');
    expect(root.querySelector('.open-options')).toBeNull();
  });
});
