import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { formatDate } from '../shared/dates';
import { activityLink, type ActivityChange, type ActivitySummary } from './activity.service';

const isoDate = /^\d{4}-\d{2}-\d{2}$/;
const isoTimestamp = /^\d{4}-\d{2}-\d{2}T/;

/** Readable value of a changed field: German labels for status, German dates. */
export function formatChangeValue(field: string, value: string | null | undefined): string {
  if (value === null || value === undefined || value === '') {
    return de.common.none;
  }
  const enumLabels: Record<string, Record<string, string>> = {
    Status: de.applicationStatus,
    Type: de.historyType,
    Direction: de.historyDirection,
    Kind: de.companyKind,
  };
  if (enumLabels[field]?.[value]) {
    return enumLabels[field][value];
  }
  if (isoDate.test(value)) {
    return formatDate(value);
  }
  if (isoTimestamp.test(value)) {
    return new Date(value).toLocaleString('de-DE');
  }
  return value;
}

/** Table of activity entries: time, action, area, record (with link) and changed fields. */
@Component({
  selector: 'app-activity-table',
  imports: [DatePipe, RouterLink],
  templateUrl: './activity-table.html',
  styleUrl: './activity-table.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActivityTable {
  readonly items = input.required<ActivitySummary[]>();

  protected readonly t = de;
  protected readonly link = activityLink;

  protected fieldLabel(field: string): string {
    const labels: Record<string, string> = this.t.activity.fields;
    return labels[field] ?? field;
  }

  protected value(change: ActivityChange, which: 'old' | 'new'): string {
    return formatChangeValue(change.field, which === 'old' ? change.oldValue : change.newValue);
  }
}
