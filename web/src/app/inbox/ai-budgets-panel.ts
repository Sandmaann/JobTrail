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
import {
  InboxService,
  type AiBudgetKind,
  type AiBudgets,
  type AiBudgetStatus,
} from './inbox.service';

const maxLimit = 1000;

/** Order in the panel: the steps a posting goes through. */
const kinds: AiBudgetKind[] = ['MailExtraction', 'Research', 'Scoring'];

interface BudgetForm {
  more: FormControl<number>;
  limit: FormControl<number | null>;
}

/**
 * Today's AI limits (reading alert mails, web research, scoring) with the manual overrides; the worker picks changes up
 * on its next run.
 */
@Component({
  selector: 'app-ai-budgets-panel',
  imports: [MatButtonModule, MatFormFieldModule, MatInputModule, ReactiveFormsModule],
  templateUrl: './ai-budgets-panel.html',
  styleUrl: './ai-budgets-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AiBudgetsPanel {
  private readonly service = inject(InboxService);

  readonly budgets = input.required<AiBudgets>();
  readonly changed = output<AiBudgets>();

  protected readonly t = de;
  protected readonly rows = computed(() =>
    kinds
      .map((kind) => this.budgets().budgets.find((b) => b.kind === kind))
      .filter((b): b is AiBudgetStatus => b !== undefined),
  );
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly saved = signal<AiBudgetKind | null>(null);
  protected readonly forms = Object.fromEntries(
    kinds.map((kind) => [
      kind,
      {
        more: new FormControl(10, {
          nonNullable: true,
          validators: [Validators.required, Validators.min(1), Validators.max(maxLimit)],
        }),
        limit: new FormControl<number | null>(null, [
          Validators.required,
          Validators.min(0),
          Validators.max(maxLimit),
        ]),
      },
    ]),
  ) as Record<AiBudgetKind, BudgetForm>;

  protected usage(budget: AiBudgetStatus): string {
    return this.t.inbox.budgets.kinds[budget.kind].usage
      .replace('{used}', budget.used.toString())
      .replace('{limit}', budget.limit.toString())
      .replace('{waiting}', budget.waiting.toString());
  }

  protected async allowMore(kind: AiBudgetKind): Promise<void> {
    const more = this.forms[kind].more;
    if (more.valid) {
      await this.run(kind, () => this.service.allowMore(kind, more.value));
    }
  }

  protected async setLimit(kind: AiBudgetKind): Promise<void> {
    const limit = this.forms[kind].limit;
    if (limit.valid && limit.value !== null) {
      const value = limit.value;
      await this.run(kind, () => this.service.setTodayLimit(kind, value));
    }
  }

  private async run(
    kind: AiBudgetKind,
    action: () => ReturnType<InboxService['budgets']>,
  ): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.saved.set(null);
    const result = await action();
    this.busy.set(false);
    if (result.ok) {
      this.error.set(null);
      this.saved.set(kind);
      this.changed.emit(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
