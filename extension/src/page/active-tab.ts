import { extractPage, type PageContent } from './extract.ts';

/** Matches the server's input limit for the AI extraction. */
export const maxTextLength = 60_000;

export type ReadResult =
  { ok: true; page: PageContent } | { ok: false; reason: 'no-tab' | 'restricted' };

/**
 * Reads the active tab. Called only after the user clicked the extension (`activeTab` grants access to this one tab
 * for this action); no other tabs, no following links.
 */
export async function readActiveTab(): Promise<ReadResult> {
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  if (tab?.id === undefined || !tab.url || !/^https?:/.test(tab.url)) {
    return tab ? { ok: false, reason: 'restricted' } : { ok: false, reason: 'no-tab' };
  }
  try {
    const [injection] = await chrome.scripting.executeScript({
      target: { tabId: tab.id },
      func: extractPage,
      args: [maxTextLength],
    });
    const page = injection?.result as PageContent | undefined;
    return page ? { ok: true, page } : { ok: false, reason: 'restricted' };
  } catch {
    // pages the browser protects (add-on stores, settings, PDF viewer)
    return { ok: false, reason: 'restricted' };
  }
}

/**
 * The text sent to JobTrail: the structured posting data (if the page has it) followed by the visible text, within
 * the server's limit.
 */
export function captureText(page: PageContent): string {
  const structured = page.jobPosting
    ? `Structured posting data (schema.org JobPosting):\n${JSON.stringify(page.jobPosting, null, 2)}\n\n`
    : '';
  return (structured + page.text).slice(0, maxTextLength);
}
