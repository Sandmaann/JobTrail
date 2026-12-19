import { MarkdownText } from '../shared/markdown-text';
import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import { ApplicationsService, type JobPostingResponse } from './applications.service';
import { orNull, webUrlPattern } from './form-values';

/** The posting of an application: details, description, links where it was found; editable. */
@Component({
  selector: 'app-posting-card',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule, MarkdownText],
  templateUrl: './posting-card.html',
  styleUrl: './detail-sections.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PostingCard {
  private readonly service = inject(ApplicationsService);

  readonly posting = input.required<JobPostingResponse | null>();
  readonly changed = output<JobPostingResponse>();

  protected readonly t = de;
  protected readonly editing = signal(false);
  protected readonly addingLink = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = new FormGroup({
    title: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    location: new FormControl('', { nonNullable: true }),
    remote: new FormControl('', { nonNullable: true }),
    salary: new FormControl('', { nonNullable: true }),
    description: new FormControl('', { nonNullable: true }),
  });

  protected readonly linkForm = new FormGroup({
    source: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    url: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.pattern(webUrlPattern)],
    }),
  });

  protected startEdit(posting: JobPostingResponse): void {
    this.form.reset({
      title: posting.title,
      location: posting.location ?? '',
      remote: posting.remote ?? '',
      salary: posting.salary ?? '',
      description: posting.description ?? '',
    });
    this.error.set(null);
    this.editing.set(true);
  }

  protected async save(posting: JobPostingResponse): Promise<void> {
    if (this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    await this.run(async () => {
      const result = await this.service.updatePosting(posting.id, {
        title: v.title.trim(),
        location: orNull(v.location),
        remote: orNull(v.remote),
        salary: orNull(v.salary),
        description: orNull(v.description),
      });
      if (result.ok) {
        this.editing.set(false);
        this.changed.emit(result.data);
      }
      return result;
    });
  }

  protected async addLink(posting: JobPostingResponse): Promise<void> {
    if (this.linkForm.invalid || this.busy()) {
      this.linkForm.markAllAsTouched();
      return;
    }
    const v = this.linkForm.getRawValue();
    await this.run(async () => {
      const result = await this.service.addSighting(posting.id, {
        source: v.source.trim(),
        url: v.url.trim(),
      });
      if (result.ok) {
        this.linkForm.reset();
        this.addingLink.set(false);
        this.changed.emit(result.data);
      }
      return result;
    });
  }

  private async run(action: () => Promise<{ ok: boolean; error?: unknown }>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    const result = await action();
    this.busy.set(false);
    if (!result.ok) {
      this.error.set(problemMessage(result.error));
    }
  }
}
