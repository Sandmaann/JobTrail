import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import {
  historyEntryTypes,
  type ApplicationResponse,
  type ApplicationStatus,
  type HistoryEntryType,
} from '../applications/applications.service';
import { orNull } from '../applications/form-values';
import type { ContactResponse } from '../companies/companies.service';
import { de } from '../i18n/de';
import { todayIso } from '../shared/dates';
import { problemMessage } from '../shared/problems';
import { ReplyService, type ReplySuggestions } from './reply.service';

export interface ReplyCompleteDialogData {
  application: ApplicationResponse;
  contacts: readonly ContactResponse[];
  message: string;
  reply: string;
  suggestions: ReplySuggestions | null;
}

/** Types offered for an incoming message or a reply: all except the application itself and internal notes. */
const replyEntryTypes = historyEntryTypes.filter((t) => t !== 'Application' && t !== 'Note');

/**
 * Completion of a reply: records the incoming message and the reply as linked history entries (both on by default)
 * and an optional status change, prefilled with the AI suggestions. Closes with the changed application, or with
 * nothing when cancelled.
 */
@Component({
  selector: 'app-reply-complete-dialog',
  imports: [
    MatButtonModule,
    MatCheckboxModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    ReactiveFormsModule,
  ],
  templateUrl: './reply-complete-dialog.html',
  styleUrl: './reply-complete-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReplyCompleteDialog {
  private readonly service = inject(ReplyService);
  private readonly ref =
    inject<MatDialogRef<ReplyCompleteDialog, ApplicationResponse>>(MatDialogRef);
  protected readonly data = inject<ReplyCompleteDialogData>(MAT_DIALOG_DATA);

  protected readonly t = de;
  protected readonly types = replyEntryTypes;
  protected readonly statuses: readonly ApplicationStatus[] = this.data.application.nextStatuses;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = new FormGroup({
    recordIncoming: new FormControl(true, { nonNullable: true }),
    incomingOn: new FormControl(this.data.suggestions?.receivedOn ?? todayIso(), {
      nonNullable: true,
      validators: [Validators.required],
    }),
    incomingType: new FormControl<HistoryEntryType>(this.data.suggestions?.type ?? 'Mail', {
      nonNullable: true,
    }),
    contactId: new FormControl<string | null>(this.data.suggestions?.contactId ?? null),
    nextStep: new FormControl(this.data.suggestions?.nextStep ?? '', { nonNullable: true }),
    nextStepDue: new FormControl(this.data.suggestions?.nextStepDue ?? '', { nonNullable: true }),
    recordReply: new FormControl(true, { nonNullable: true }),
    replyOn: new FormControl(todayIso(), {
      nonNullable: true,
      validators: [Validators.required],
    }),
    replyType: new FormControl<HistoryEntryType>('Mail', { nonNullable: true }),
    status: new FormControl<ApplicationStatus | null>(this.statusSuggestion()),
  });

  constructor() {
    // A date is only required for an entry that is recorded; disabled controls do not count for validity.
    const toggle = (control: FormControl<string>, on: boolean) =>
      on ? control.enable({ emitEvent: false }) : control.disable({ emitEvent: false });
    this.form.controls.recordIncoming.valueChanges.subscribe((on) =>
      toggle(this.form.controls.incomingOn, on),
    );
    this.form.controls.recordReply.valueChanges.subscribe((on) =>
      toggle(this.form.controls.replyOn, on),
    );
  }

  protected contactLabel(contact: ContactResponse): string {
    return contact.role ? `${contact.name} (${contact.role})` : contact.name;
  }

  protected nothingSelected(): boolean {
    const v = this.form.getRawValue();
    return !v.recordIncoming && !v.recordReply && v.status === null;
  }

  protected async save(): Promise<void> {
    if (this.busy() || this.nothingSelected()) {
      return;
    }
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    const result = await this.service.complete(this.data.application.id, {
      incoming: v.recordIncoming
        ? {
            occurredOn: v.incomingOn,
            type: v.incomingType,
            direction: 'Incoming',
            contactId: v.contactId,
            content: orNull(this.data.message),
            nextStep: orNull(v.nextStep),
            nextStepDue: orNull(v.nextStep) ? orNull(v.nextStepDue) : null,
          }
        : null,
      reply: v.recordReply
        ? {
            occurredOn: v.replyOn,
            type: v.replyType,
            direction: 'Outgoing',
            contactId: v.contactId,
            content: orNull(this.data.reply),
          }
        : null,
      status: v.status,
    });
    this.busy.set(false);
    if (result.ok) {
      this.ref.close(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private statusSuggestion(): ApplicationStatus | null {
    const suggested = this.data.suggestions?.status ?? null;
    return suggested && this.data.application.nextStatuses.includes(suggested) ? suggested : null;
  }
}
