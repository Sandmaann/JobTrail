import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MarkdownText } from './markdown-text';

@Component({
  imports: [MarkdownText],
  template: `<app-markdown-text [text]="text()" />`,
})
class Host {
  readonly text = signal('');
}

async function render(text: string): Promise<HTMLElement> {
  const fixture = TestBed.createComponent(Host);
  fixture.componentInstance.text.set(text);
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('MarkdownText', () => {
  it('renders headings, lists and bold text', async () => {
    const el = await render('## Deine Aufgaben\n\n- **Planung** von Projekten\n- Betreuung');

    expect(el.querySelector('h2')?.textContent).toBe('Deine Aufgaben');
    expect(el.querySelectorAll('li').length).toBe(2);
    expect(el.querySelector('li strong')?.textContent).toBe('Planung');
  });

  it('keeps line breaks of plain text', async () => {
    const el = await render('Zeile eins\nZeile zwei');

    expect(el.querySelector('br')).not.toBeNull();
  });

  it('opens links in a new tab', async () => {
    const el = await render('[Zur Stelle](https://example.org/job)');

    const link = el.querySelector('a');
    expect(link?.getAttribute('href')).toBe('https://example.org/job');
    expect(link?.getAttribute('target')).toBe('_blank');
    expect(link?.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('shows raw HTML and images as text, never as elements', async () => {
    const el = await render(
      'Text <img src="https://example.org/pixel.gif" onerror="alert(1)"> <script>alert(1)</script>\n\n![Logo](https://example.org/logo.png)',
    );

    expect(el.querySelector('img')).toBeNull();
    expect(el.querySelector('script')).toBeNull();
    expect(el.textContent).toContain('<script>alert(1)</script>');
    expect(el.textContent).toContain('Logo');
  });

  it('drops javascript links', async () => {
    const el = await render('[Klick](javascript:alert(1))');

    expect(el.querySelector('a')).toBeNull();
    expect(el.textContent).toContain('Klick');
  });
});
