import { ChangeDetectionStrategy, Component, OnInit, computed, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { de } from '../i18n/de';
import { PageHeader } from '../shared/page-header';

type Part = 'server' | 'web' | 'other';

export interface LicenseEntry {
  name: string;
  version: string;
  license: string;
  url: string;
}

interface Row extends LicenseEntry {
  part: Part;
}

/** Not packages, but part of what runs: the .NET runtime in the image and the place data. */
const fixed: Row[] = [
  {
    name: '.NET und ASP.NET Core (Laufzeit)',
    version: '10',
    license: 'MIT',
    url: 'https://github.com/dotnet/runtime',
    part: 'other',
  },
  {
    name: 'GeoNames (Ortsdaten)',
    version: 'cities500',
    license: 'CC-BY-4.0',
    url: 'https://www.geonames.org',
    part: 'other',
  },
];

/** Lists generated at build time (scripts/third-party-licenses.*), served as static files. */
const sources: { part: Exclude<Part, 'other'>; path: string }[] = [
  { part: 'server', path: '/third-party-licenses/server.json' },
  { part: 'web', path: '/third-party-licenses/web.json' },
];

/** All third-party packages with version and license, searchable. */
@Component({
  selector: 'app-licenses-page',
  imports: [PageHeader, ReactiveFormsModule, MatFormFieldModule, MatInputModule, MatIconModule],
  templateUrl: './licenses-page.html',
  styleUrl: './licenses-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LicensesPage implements OnInit {
  protected readonly t = de;
  protected readonly search = new FormControl('', { nonNullable: true });
  private readonly query = toSignal(this.search.valueChanges, { initialValue: '' });
  protected readonly rows = signal<Row[] | null>(null);
  protected readonly incomplete = signal(false);

  protected readonly shown = computed(() => {
    const words = this.query().trim().toLowerCase().split(/\s+/).filter(Boolean);
    return (this.rows() ?? []).filter((row) => {
      const text = `${row.name} ${row.license} ${row.version}`.toLowerCase();
      return words.every((w) => text.includes(w));
    });
  });

  protected readonly countText = computed(() =>
    this.t.licenses.count.replace('{count}', String(this.shown().length)),
  );

  async ngOnInit(): Promise<void> {
    const lists = await Promise.all(sources.map((s) => load(s.path)));
    this.incomplete.set(lists.some((l) => l === null));
    const rows = sources.flatMap((s, i) => (lists[i] ?? []).map((e) => ({ ...e, part: s.part })));
    rows.sort((a, b) => a.name.localeCompare(b.name, 'de'));
    this.rows.set([...rows, ...fixed]);
  }
}

async function load(path: string): Promise<LicenseEntry[] | null> {
  try {
    const response = await fetch(path);
    if (!response.ok) {
      return null;
    }
    const data: unknown = await response.json();
    return Array.isArray(data) ? data.filter(isEntry) : null;
  } catch {
    return null;
  }
}

function isEntry(value: unknown): value is LicenseEntry {
  const e = value as Partial<LicenseEntry> | null;
  return (
    !!e &&
    typeof e.name === 'string' &&
    typeof e.version === 'string' &&
    typeof e.license === 'string' &&
    typeof e.url === 'string' &&
    /^https?:\/\//.test(e.url)
  );
}
