import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { de } from '../i18n/de';
import { confirm } from '../shared/confirm-dialog';
import { formatDate, todayIso } from '../shared/dates';
import { problemMessage } from '../shared/problems';
import {
  ApplicationsService,
  historyDirections,
  historyEntryTypes,
  type ApplicationResponse,
  type HistoryDirection,
  type HistoryEntryInput,
  type HistoryEntryResponse,
  type HistoryEntryType,
} from './applications.service';
import { orNull } from './form-values';

/** History of an application as a timeline (newest first) with a form to add or edit entries. */
@Component({
  selector: 'app-history-timeline',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
  ],
  templateUrl: './history-timeline.html',
  styleUrl: './detail-sections.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HistoryTimeline {
  private readonly service = inject(ApplicationsService);
  private readonly dialog = inject(MatDialog);

  readonly application = input.required<ApplicationResponse>();
  readonly changed = output<ApplicationResponse>();

  protected readonly t = de;
  protected readonly types = historyEntryTypes;
  protected readonly directions = historyDirections;
  protected readonly formatDate = formatDate;

  /** null: form closed; 'new': adding; otherwise the id of the entry being edited. */
  protected readonly editing = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly entries = computed(() =>
    [...this.application().history].sort((a, b) => b.occurredOn.localeCompare(a.occurredOn)),
  );

  /** Entries an entry can reply to: all except the one being edited. */
  protected readonly replyCandidates = computed(() =>
    this.entries().filter((e) => e.id !== this.editing()),
  );

  protected readonly form = new FormGroup({
    occurredOn: new FormControl(todayIso(), {
      nonNullable: true,
      validators: [Validators.required],
    }),
    type: new FormControl<HistoryEntryType>('Mail', { nonNullable: true }),
    direction: new FormControl<HistoryDirection>('Incoming', { nonNullable: true }),
    participant: new FormControl('', { nonNullable: true }),
    content: new FormControl('', { nonNullable: true }),
    feedback: new FormControl('', { nonNullable: true }),
    nextStep: new FormControl('', { nonNullable: true }),
    nextStepDue: new FormControl('', { nonNullable: true }),
    inReplyToId: new FormControl<string | null>(null),
  });

  protected startNew(): void {
    this.form.reset();
    this.form.controls.occurredOn.setValue(todayIso());
    this.error.set(null);
    this.editing.set('new');
  }

  protected startEdit(entry: HistoryEntryResponse): void {
    this.form.reset({
      occurredOn: entry.occurredOn,
      type: entry.type,
      direction: entry.direction,
      participant: entry.participant ?? '',
      content: entry.content ?? '',
      feedback: entry.feedback ?? '',
      nextStep: entry.nextStep ?? '',
      nextStepDue: entry.nextStepDue ?? '',
      inReplyToId: entry.inReplyToId,
    });
    this.error.set(null);
    this.editing.set(entry.id);
  }

  protected cancel(): void {
    this.editing.set(null);
  }

  protected async save(): Promise<void> {
    const editing = this.editing();
    if (editing === null || this.busy()) {
      return;
    }
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const id = this.application().id;
    const input = this.toInput();
    this.busy.set(true);
    this.error.set(null);
    const result =
      editing === 'new'
        ? await this.service.addHistoryEntry(id, input)
        : await this.service.updateHistoryEntry(id, editing, input);
    this.busy.set(false);
    if (result.ok) {
      this.editing.set(null);
      this.changed.emit(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected async remove(entry: HistoryEntryResponse): Promise<void> {
    const confirmed = await confirm(this.dialog, {
      title: this.t.applicationDetail.deleteEntryTitle,
      message: this.t.applicationDetail.deleteEntryMessage,
      confirm: this.t.common.delete,
    });
    if (!confirmed) {
      return;
    }
    const result = await this.service.deleteHistoryEntry(this.application().id, entry.id);
    if (result.ok) {
      if (this.editing() === entry.id) {
        this.editing.set(null);
      }
      this.changed.emit(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  /** Short label of an entry, e.g. for the "in reply to" choice. */
  protected label(entry: HistoryEntryResponse): string {
    return `${formatDate(entry.occurredOn)} · ${this.t.historyType[entry.type]}`;
  }

  protected replyLabel(id: string | null): string | null {
    const entry = id ? this.entries().find((e) => e.id === id) : undefined;
    return entry ? this.label(entry) : null;
  }

  private toInput(): HistoryEntryInput {
    const v = this.form.getRawValue();
    return {
      occurredOn: v.occurredOn,
      type: v.type,
      direction: v.direction,
      participant: orNull(v.participant),
      content: orNull(v.content),
      feedback: orNull(v.feedback),
      nextStep: orNull(v.nextStep),
      nextStepDue: orNull(v.nextStepDue),
      inReplyToId: v.inReplyToId,
    };
  }
}
