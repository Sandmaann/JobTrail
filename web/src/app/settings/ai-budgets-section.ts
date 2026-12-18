import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { AiBudgetsPanel } from '../inbox/ai-budgets-panel';
import { InboxService, type AiBudgets } from '../inbox/inbox.service';

/** The AI daily limits in the settings; moved here from the inbox. */
@Component({
  selector: 'app-ai-budgets-section',
  imports: [AiBudgetsPanel],
  template: `
    @if (budgets(); as all) {
      <app-ai-budgets-panel [budgets]="all" (changed)="budgets.set($event)" />
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AiBudgetsSection implements OnInit {
  private readonly service = inject(InboxService);
  protected readonly budgets = signal<AiBudgets | null>(null);

  async ngOnInit(): Promise<void> {
    const result = await this.service.budgets();
    if (result.ok) {
      this.budgets.set(result.data);
    }
  }
}
