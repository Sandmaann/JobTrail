// Builds the extension for each browser into dist/<browser>: bundles the scripts with esbuild, copies the static
// files and writes the browser's manifest. CI uploads each folder as a ZIP. Run with `--watch` while developing.
import { context, type BuildOptions } from 'esbuild';
import { cp, mkdir, readFile, rm, writeFile } from 'node:fs/promises';
import { browsers, buildManifest, type Browser } from './manifest.ts';

const watch = process.argv.includes('--watch');
const { version } = JSON.parse(await readFile('package.json', 'utf8')) as { version: string };

/** Entry points, bundled to `<name>.js`. */
const entryPoints = { popup: 'src/popup/popup.ts', options: 'src/options/options.ts' };

/** Static files copied as they are. */
const staticFiles = [
  'src/popup/popup.html',
  'src/popup/popup.css',
  'src/options/options.html',
  'src/options/options.css',
];

async function build(browser: Browser): Promise<void> {
  const outdir = `dist/${browser}`;
  await rm(outdir, { recursive: true, force: true });
  await mkdir(outdir, { recursive: true });

  const options: BuildOptions = {
    entryPoints,
    outdir,
    bundle: true,
    format: 'esm',
    target: ['firefox128', 'chrome120'],
    sourcemap: watch ? 'inline' : false,
    minify: false,
    logLevel: 'info',
  };
  const ctx = await context(options);
  if (watch) {
    await ctx.watch();
  } else {
    await ctx.rebuild();
    await ctx.dispose();
  }

  for (const file of staticFiles) {
    await cp(file, `${outdir}/${file.split('/').at(-1)}`);
  }
  await writeFile(
    `${outdir}/manifest.json`,
    JSON.stringify(buildManifest(browser, version), null, 2),
  );
}

for (const browser of browsers) {
  await build(browser);
}
