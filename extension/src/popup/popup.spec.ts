import { renderPopup } from './popup.ts';

describe('renderPopup', () => {
  it('shows the name and version', () => {
    const root = document.createElement('main');

    renderPopup(root, '0.1.0');

    expect(root.querySelector('h1')?.textContent).toBe('Shukatsu');
    expect(root.textContent).toContain('Version 0.1.0');
  });
});
