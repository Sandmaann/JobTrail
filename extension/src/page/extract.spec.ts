import { extractPage } from './extract.ts';
import { captureText } from './active-tab.ts';

// Invented sample pages; no real companies or people.
const withJsonLd = `
  <head>
    <title>Software Developer – Example Software GmbH</title>
    <script type="application/ld+json">{"@context":"https://schema.org","@type":"WebSite","name":"Jobs"}</script>
    <script type="application/ld+json">
      {"@context":"https://schema.org","@type":"JobPosting","title":"Software Developer",
       "hiringOrganization":{"@type":"Organization","name":"Example Software GmbH"},
       "jobLocation":{"address":{"addressLocality":"Example City"}}}
    </script>
  </head>
  <body>
    <nav>Home · Jobs · Login</nav>
    <main>
      <h1>Software Developer</h1>
      <p>Build &nbsp;	 things with us.</p>
      <ul><li>C#</li><li>TypeScript</li></ul>
      <div hidden>Hidden tracking text</div>
      <div style="display:none">Invisible text</div>
      <button>Apply now</button>
    </main>
    <footer>Imprint</footer>
  </body>`;

const withGraph = `
  <head>
    <title>Data Analyst</title>
    <script type="application/ld+json">
      {"@context":"https://schema.org","@graph":[{"@type":"BreadcrumbList"},{"@type":["JobPosting"],"title":"Data Analyst"}]}
    </script>
    <script type="application/ld+json">{ not json</script>
  </head>
  <body><article><h2>Data Analyst</h2><p>Analyse data.</p></article></body>`;

const withoutJsonLd = `
  <head><title>Careers</title></head>
  <body>
    <header>Sample Logistics AG</header>
    <div role="navigation">Menu</div>
    <div><h1>Warehouse Lead</h1><p>Lead a team in Sample Town.</p></div>
    <aside>Other jobs</aside>
  </body>`;

function load(html: string) {
  document.documentElement.innerHTML = html;
}

describe('extractPage', () => {
  it('reads the JobPosting JSON-LD and the visible main text', () => {
    load(withJsonLd);

    const page = extractPage(60_000);

    expect(page.title).toBe('Software Developer – Example Software GmbH');
    expect(page.url).toBe(location.href);
    expect(page.jobPosting?.['title']).toBe('Software Developer');
    expect(page.text).toBe('Software Developer\n\nBuild things with us.\n\nC#\n\nTypeScript');
  });

  it('finds the posting in a nested @graph and ignores invalid blocks', () => {
    load(withGraph);

    const page = extractPage(60_000);

    expect(page.jobPosting?.['title']).toBe('Data Analyst');
    expect(page.text).toBe('Data Analyst\n\nAnalyse data.');
  });

  it('falls back to the body without navigation, header and side content', () => {
    load(withoutJsonLd);

    const page = extractPage(60_000);

    expect(page.jobPosting).toBeNull();
    expect(page.text).toBe('Warehouse Lead\n\nLead a team in Sample Town.');
  });

  it('limits the text', () => {
    load(withoutJsonLd);

    expect(extractPage(10).text).toBe('Warehouse ');
  });
});

describe('captureText', () => {
  it('puts the structured data before the visible text', () => {
    const text = captureText({
      url: 'https://jobs.example.com/1',
      title: 'Job',
      jobPosting: { '@type': 'JobPosting', title: 'Software Developer' },
      text: 'Build things.',
    });

    expect(text).toContain('"title": "Software Developer"');
    expect(text.endsWith('Build things.')).toBe(true);
  });

  it('is just the visible text without structured data', () => {
    expect(captureText({ url: 'u', title: 't', jobPosting: null, text: 'Build things.' })).toBe(
      'Build things.',
    );
  });
});
