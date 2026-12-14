import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import { SourceRunsService, type FetchRunSummary } from './source-runs.service';

/** Settings section: when each job source was fetched last, with counts or the error. */
@Component({
  selector: 'app-source-runs-section',
  imports: [DatePipe],
  template: `
    <section class="source-runs">
      <h2>{{ t.settings.sources.title }}</h2>
      <p class="muted">{{ t.settings.sources.intro }}</p>
      @if (error(); as message) {
        <p class="error" role="alert">{{ message }}</p>
      }
      @if (runs(); as list) {
        @if (list.length === 0) {
          <p class="empty">{{ t.settings.sources.empty }}</p>
        } @else {
          <table class="applications">
            <thead>
              <tr>
                <th>{{ t.settings.sources.columns.source }}</th>
                <th>{{ t.settings.sources.columns.lastRun }}</th>
                <th>{{ t.settings.sources.columns.result }}</th>
              </tr>
            </thead>
            <tbody>
              @for (run of list; track run.source) {
                <tr [class.failed]="run.error">
                  <td>{{ run.source }}</td>
                  <td>{{ run.startedAt | date: 'dd.MM.yyyy HH:mm' }}</td>
                  <td>{{ result(run) }}</td>
                </tr>
              }
            </tbody>
          </table>
        }
      }
    </section>
  `,
  styleUrl: './source-runs-section.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SourceRunsSection implements OnInit {
  private readonly service = inject(SourceRunsService);

  protected readonly t = de;
  protected readonly runs = signal<FetchRunSummary[] | null>(null);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    const result = await this.service.latest();
    if (result.ok) {
      this.runs.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected result(run: FetchRunSummary): string {
    if (run.error) {
      return this.t.settings.sources.failed.replace('{error}', run.error);
    }
    if (!run.finishedAt) {
      return this.t.settings.sources.running;
    }
    return this.t.settings.sources.counts
      .replace('{fetched}', run.fetched.toString())
      .replace('{new}', run.new.toString())
      .replace('{filtered}', run.filtered.toString());
  }
}
