import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { de } from '../i18n/de';
import type { PostingData } from './postings.service';

/**
 * How complete a posting's information is. Postings that need no research show nothing; "not researched yet" looks
 * different from "nothing found". With <code>detailed</code>, the research note and date are shown too.
 */
@Component({
  selector: 'app-posting-data-badge',
  imports: [DatePipe],
  template: `
    @if (state(); as s) {
      <span
        class="data-state"
        [class]="'data-state data-state-' + s"
        [title]="t.postingData.hint[s]"
      >
        {{ t.postingData[s] }}
      </span>
      @if (detailed()) {
        <p class="data-hint">{{ t.postingData.hint[s] }}</p>
        @if (data().note; as note) {
          <p class="data-note">{{ note }}</p>
        }
        @if (data().researchedAt; as at) {
          <p class="data-date">
            {{
              t.postingData.researchedAt.replace('{date}', (at | date: 'dd.MM.yyyy HH:mm') ?? '')
            }}
          </p>
        }
      } @else if (data().note; as note) {
        <span class="data-note">{{ note }}</span>
      }
    }
  `,
  styleUrl: './posting-data-badge.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PostingDataBadge {
  readonly data = input.required<PostingData>();
  readonly detailed = input(false);

  protected readonly t = de;
  protected readonly state = computed(() => {
    const state = this.data().state;
    return state === 'NotRequired' ? null : state;
  });
}
