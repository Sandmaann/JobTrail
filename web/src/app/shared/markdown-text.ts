import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterRenderEffect,
  computed,
  inject,
  input,
} from '@angular/core';
import { Marked } from 'marked';

/**
 * Markdown as found in posting texts: line breaks kept, raw HTML shown as text, images only as their text (no requests
 * to other servers, no tracking pixels), links only to web and mail addresses. Angular's sanitizer cleans the result;
 * links open in a new tab.
 */
const markdown = new Marked({
  async: false,
  gfm: true,
  breaks: true,
  renderer: {
    html: ({ text }) => escapeHtml(text),
    image: ({ text }) => escapeHtml(text),
    // Only web and mail links; anything else (javascript:, data: …) stays plain text.
    link(token) {
      return /^(https?:|mailto:)/i.test(token.href) ? false : this.parser.parseInline(token.tokens);
    },
  },
});

function escapeHtml(text: string): string {
  return text
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

/** Renders a posting text written in Markdown, e.g. headings, lists and bold text. */
@Component({
  selector: 'app-markdown-text',
  template: `<div class="markdown" [innerHTML]="html()"></div>`,
  styles: `
    :host {
      display: block;
      overflow-wrap: anywhere;
    }
    .markdown > :first-child {
      margin-top: 0;
    }
    .markdown > :last-child {
      margin-bottom: 0;
    }
    .markdown :is(h1, h2, h3, h4, h5, h6) {
      font: var(--mat-sys-title-small);
      margin: var(--app-space-3) 0 var(--app-space-1);
    }
    .markdown :is(ul, ol) {
      padding-left: 20px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MarkdownText {
  readonly text = input.required<string>();

  protected readonly html = computed(() => markdown.parse(this.text()) as string);

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  constructor() {
    afterRenderEffect(() => {
      this.html();
      for (const link of this.host.nativeElement.querySelectorAll('a[href]')) {
        link.setAttribute('target', '_blank');
        link.setAttribute('rel', 'noopener noreferrer');
      }
    });
  }
}
