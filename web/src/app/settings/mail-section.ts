import { Clipboard } from '@angular/cdk/clipboard';
import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import {
  MailService,
  type MailRunSummary,
  type MailSenders,
  type MailStatus,
} from './mail.service';
import { lines } from './search-profile.service';

/**
 * Settings section: state of the alert mailbox (address, last run, unrecognized mails and reading them again), the
 * sender allowlist and the alias domains.
 */
@Component({
  selector: 'app-mail-section',
  imports: [DatePipe, MatButtonModule, MatFormFieldModule, MatInputModule, ReactiveFormsModule],
  templateUrl: './mail-section.html',
  styleUrl: './source-runs-section.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MailSection implements OnInit {
  private readonly service = inject(MailService);
  private readonly clipboard = inject(Clipboard);

  protected readonly t = de;
  protected readonly status = signal<MailStatus | null>(null);
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly copied = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly senders = new FormControl('', { nonNullable: true });
  protected readonly aliasDomains = new FormControl('', { nonNullable: true });

  async ngOnInit(): Promise<void> {
    const [status, senders] = await Promise.all([this.service.status(), this.service.senders()]);
    if (status.ok) {
      this.status.set(status.data);
    }
    if (senders.ok) {
      this.showSenders(senders.data);
    }
    const failed = !status.ok ? status : !senders.ok ? senders : null;
    if (failed) {
      this.error.set(problemMessage(failed.error));
    }
  }

  protected copyAddress(address: string): void {
    this.copied.set(this.clipboard.copy(address));
  }

  protected result(run: MailRunSummary): string {
    if (run.error) {
      return this.t.settings.mail.failed.replace('{error}', run.error);
    }
    if (!run.finishedAt) {
      return this.t.settings.mail.running;
    }
    return this.t.settings.mail.counts
      .replace('{read}', run.read.toString())
      .replace('{extracted}', run.extracted.toString())
      .replace('{unrecognized}', run.unrecognized.toString())
      .replace('{postings}', run.postings.toString())
      .replace('{new}', run.new.toString())
      .replace('{waiting}', run.waiting.toString());
  }

  protected async save(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.saved.set(false);
    const result = await this.service.updateSenders(
      lines(this.senders.value),
      lines(this.aliasDomains.value),
    );
    this.busy.set(false);
    if (result.ok) {
      this.error.set(null);
      this.saved.set(true);
      this.showSenders(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected async reprocess(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    const result = await this.service.reprocess();
    this.busy.set(false);
    if (result.ok) {
      this.error.set(null);
      this.status.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private showSenders(senders: MailSenders): void {
    this.senders.setValue(senders.allowedSenders.join('\n'));
    this.aliasDomains.setValue(senders.aliasDomains.join('\n'));
  }
}
