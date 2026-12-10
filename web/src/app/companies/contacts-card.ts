import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { orNull } from '../applications/form-values';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import { CompaniesService, type ContactInput, type ContactResponse } from './companies.service';

/** Contacts of a company: add, edit, archive and restore. Emits after every change so the page can reload. */
@Component({
  selector: 'app-contacts-card',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './contacts-card.html',
  styleUrl: '../applications/detail-sections.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ContactsCard {
  private readonly service = inject(CompaniesService);

  readonly companyId = input.required<string>();
  readonly contacts = input.required<ContactResponse[]>();
  readonly changed = output<void>();

  protected readonly t = de;
  /** null: form closed; 'new': adding; otherwise the id of the contact being edited. */
  protected readonly editing = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    role: new FormControl('', { nonNullable: true }),
    email: new FormControl('', { nonNullable: true, validators: [Validators.email] }),
    phone: new FormControl('', { nonNullable: true }),
    notes: new FormControl('', { nonNullable: true }),
  });

  protected startNew(): void {
    this.form.reset();
    this.error.set(null);
    this.editing.set('new');
  }

  protected startEdit(contact: ContactResponse): void {
    this.form.reset({
      name: contact.name,
      role: contact.role ?? '',
      email: contact.email ?? '',
      phone: contact.phone ?? '',
      notes: contact.notes ?? '',
    });
    this.error.set(null);
    this.editing.set(contact.id);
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
    const v = this.form.getRawValue();
    const input: ContactInput = {
      name: v.name.trim(),
      role: orNull(v.role),
      email: orNull(v.email),
      phone: orNull(v.phone),
      notes: orNull(v.notes),
    };
    const ok = await this.run(() =>
      editing === 'new'
        ? this.service.addContact(this.companyId(), input)
        : this.service.updateContact(editing, input),
    );
    if (ok) {
      this.editing.set(null);
    }
  }

  protected async archive(contact: ContactResponse): Promise<void> {
    await this.run(() => this.service.archiveContact(contact.id));
  }

  protected async restore(contact: ContactResponse): Promise<void> {
    await this.run(() => this.service.restoreContact(contact.id));
  }

  private async run(action: () => Promise<{ ok: boolean; error?: unknown }>): Promise<boolean> {
    this.busy.set(true);
    this.error.set(null);
    const result = await action();
    this.busy.set(false);
    if (result.ok) {
      this.changed.emit();
    } else {
      this.error.set(problemMessage(result.error));
    }
    return result.ok;
  }
}
