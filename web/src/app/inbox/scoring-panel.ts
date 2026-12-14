import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import { InboxService, type AiBudgets } from './inbox.service';

const maxLimit = 1000;

/** Today's AI scoring budget with the manual override; the worker picks changes up within ten minutes. */
@Component({
  selector: 'app-scoring-panel',
  imports: [MatButtonModule, MatFormFieldModule, MatInputModule, ReactiveFormsModule],
  templateUrl: './scoring-panel.html',
  styleUrl: './scoring-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ScoringPanel {
  private readonly service = inject(InboxService);

  readonly budgets = input.required<AiBudgets>();
  readonly changed = output<AiBudgets>();

  /** Only scoring for now; mail extraction and research follow with the alert mails. */
  protected readonly status = computed(() => {
    const budgets = this.budgets();
    const scoring = budgets.budgets.find((b) => b.kind === 'Scoring');
    return {
      aiAvailable: budgets.aiAvailable,
      limit: scoring?.limit ?? 0,
      dailyLimit: scoring?.dailyLimit ?? 0,
      used: scoring?.used ?? 0,
      waiting: scoring?.waiting ?? 0,
    };
  });

  protected readonly t = de;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly saved = signal(false);
  protected readonly more = new FormControl(10, {
    nonNullable: true,
    validators: [Validators.required, Validators.min(1), Validators.max(maxLimit)],
  });
  protected readonly limit = new FormControl<number | null>(null, [
    Validators.required,
    Validators.min(0),
    Validators.max(maxLimit),
  ]);

  protected usage(): string {
    const s = this.status();
    return this.t.inbox.scoring.usage
      .replace('{used}', s.used.toString())
      .replace('{limit}', s.limit.toString())
      .replace('{waiting}', s.waiting.toString());
  }

  protected async scoreMore(): Promise<void> {
    if (this.more.valid) {
      await this.run(() => this.service.allowMore('Scoring', this.more.value));
    }
  }

  protected async setLimit(): Promise<void> {
    if (this.limit.valid && this.limit.value !== null) {
      const value = this.limit.value;
      await this.run(() => this.service.setTodayLimit('Scoring', value));
    }
  }

  private async run(action: () => ReturnType<InboxService['budgets']>): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.saved.set(false);
    const result = await action();
    this.busy.set(false);
    if (result.ok) {
      this.error.set(null);
      this.saved.set(true);
      this.changed.emit(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
