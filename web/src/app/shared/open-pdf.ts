/** Shows a PDF from the API in a new tab. */
export function openPdf(pdf: Blob): void {
  const url = URL.createObjectURL(pdf);
  window.open(url, '_blank', 'noopener');
  // the tab needs the address only until the PDF is loaded
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
