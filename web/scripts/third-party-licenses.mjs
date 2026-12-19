// Writes the production npm dependencies of the web app with version and license to
// public/third-party-licenses/web.json, for the page "Open-Source-Lizenzen". Runs before every build (prebuild).
import { execSync } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';

const packages = JSON.parse(execSync('npm query .prod', { encoding: 'utf8' }));

function license(p) {
  if (typeof p.license === 'string') return p.license;
  if (p.license && typeof p.license.type === 'string') return p.license.type;
  return 'UNKNOWN';
}

function url(p) {
  const repository = typeof p.repository === 'string' ? p.repository : p.repository?.url;
  const raw = p.homepage ?? repository ?? `https://www.npmjs.com/package/${p.name}`;
  const cleaned = raw
    .replace(/^git\+/, '')
    .replace(/^git:\/\//, 'https://')
    .replace(/\.git$/, '');
  return /^https?:\/\//.test(cleaned) ? cleaned : `https://www.npmjs.com/package/${p.name}`;
}

const seen = new Set();
const list = packages
  .filter((p) => p.name && p.version)
  .map((p) => ({ name: p.name, version: p.version, license: license(p), url: url(p) }))
  .filter((p) => {
    const key = `${p.name}@${p.version}`;
    if (seen.has(key)) return false;
    seen.add(key);
    return true;
  })
  .sort((a, b) => a.name.localeCompare(b.name));

mkdirSync('public/third-party-licenses', { recursive: true });
writeFileSync('public/third-party-licenses/web.json', JSON.stringify(list, null, 2) + '\n');
console.log(
  `Third-party licenses: ${list.length} npm packages written to public/third-party-licenses/web.json`,
);
