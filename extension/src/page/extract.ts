/** What the extension reads from the active tab. */
export interface PageContent {
  url: string;
  title: string;
  /** The schema.org `JobPosting` object from the page's JSON-LD, if any. */
  jobPosting: Record<string, unknown> | null;
  /** The visible main text, limited to `maxTextLength` characters. */
  text: string;
}

/**
 * Runs inside the page (via `scripting.executeScript`), so it must not use imports or anything outside its own body:
 * the browser serializes the function. Reads URL, title, `JobPosting` JSON-LD and the visible main text.
 */
export function extractPage(maxTextLength: number): PageContent {
  const skippedTags = new Set([
    'SCRIPT',
    'STYLE',
    'NOSCRIPT',
    'TEMPLATE',
    'SVG',
    'CANVAS',
    'IFRAME',
    'NAV',
    'HEADER',
    'FOOTER',
    'ASIDE',
    'FORM',
    'BUTTON',
    'SELECT',
    'INPUT',
    'TEXTAREA',
  ]);
  const skippedRoles = new Set(['navigation', 'banner', 'contentinfo', 'complementary', 'dialog']);
  const blockTags = new Set([
    'P',
    'DIV',
    'SECTION',
    'ARTICLE',
    'MAIN',
    'LI',
    'UL',
    'OL',
    'DL',
    'DT',
    'DD',
    'TR',
    'TABLE',
    'H1',
    'H2',
    'H3',
    'H4',
    'H5',
    'H6',
    'BR',
    'BLOCKQUOTE',
    'PRE',
  ]);

  function hasType(value: unknown): boolean {
    return Array.isArray(value) ? value.some(hasType) : value === 'JobPosting';
  }

  function findJobPosting(node: unknown, depth: number): Record<string, unknown> | null {
    if (depth > 5 || node === null || typeof node !== 'object') {
      return null;
    }
    if (Array.isArray(node)) {
      for (const item of node) {
        const found = findJobPosting(item, depth + 1);
        if (found) {
          return found;
        }
      }
      return null;
    }
    const record = node as Record<string, unknown>;
    if (hasType(record['@type'])) {
      return record;
    }
    return '@graph' in record ? findJobPosting(record['@graph'], depth + 1) : null;
  }

  function readJobPosting(): Record<string, unknown> | null {
    for (const script of Array.from(
      document.querySelectorAll('script[type="application/ld+json"]'),
    )) {
      try {
        const found = findJobPosting(JSON.parse(script.textContent ?? ''), 0);
        if (found) {
          return found;
        }
      } catch {
        // invalid JSON-LD on the page: ignore this block
      }
    }
    return null;
  }

  function isSkipped(element: Element): boolean {
    if (skippedTags.has(element.tagName.toUpperCase())) {
      return true;
    }
    const role = element.getAttribute('role');
    if (
      (role && skippedRoles.has(role)) ||
      element.hasAttribute('hidden') ||
      element.getAttribute('aria-hidden') === 'true'
    ) {
      return true;
    }
    const style = getComputedStyle(element);
    return style.display === 'none' || style.visibility === 'hidden';
  }

  function readText(root: Element): string {
    const parts: string[] = [];
    const visit = (node: Node) => {
      if (node.nodeType === Node.TEXT_NODE) {
        parts.push(node.textContent ?? '');
        return;
      }
      if (node.nodeType !== Node.ELEMENT_NODE || isSkipped(node as Element)) {
        return;
      }
      const block = blockTags.has((node as Element).tagName.toUpperCase());
      if (block) {
        parts.push('\n');
      }
      node.childNodes.forEach(visit);
      if (block) {
        parts.push('\n');
      }
    };
    visit(root);
    return parts
      .join('')
      .replace(/[^\S\n]+/g, ' ')
      .replace(/ *\n */g, '\n')
      .replace(/\n{3,}/g, '\n\n')
      .trim();
  }

  const main =
    document.querySelector('main, [role="main"]') ??
    document.querySelector('article') ??
    document.body;
  const text = main ? readText(main) : '';
  return {
    url: location.href,
    title: document.title,
    jobPosting: readJobPosting(),
    text: text.length > maxTextLength ? text.slice(0, maxTextLength) : text,
  };
}
