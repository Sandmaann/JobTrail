import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { de } from '../i18n/de';
import type { McpFunction, McpFunctionInfo } from './api-tokens.service';

/** Checkboxes for the MCP functions of a token, grouped into reading and writing. */
@Component({
  selector: 'app-mcp-function-picker',
  imports: [MatButtonModule, MatCheckboxModule],
  template: `
    <fieldset class="mcp-picker">
      <legend>{{ t.title }}</legend>
      <p class="muted">{{ t.hint }}</p>
      <div class="helpers">
        <button mat-button type="button" class="all-read" (click)="selectAllRead()">
          {{ t.allRead }}
        </button>
        <button mat-button type="button" class="none" (click)="selected.set([])">
          {{ t.none }}
        </button>
      </div>
      @for (group of groups(); track group.kind) {
        <div class="group" [attr.data-kind]="group.kind">
          <h3>{{ group.kind === 'Read' ? t.read : t.write }}</h3>
          @for (f of group.functions; track f) {
            <mat-checkbox [checked]="isSelected(f)" (change)="toggle(f, $event.checked)">
              {{ t.functions[f] }}
            </mat-checkbox>
          }
        </div>
      }
    </fieldset>
  `,
  styles: `
    .mcp-picker {
      border: 1px solid var(--mat-sys-outline-variant);
      border-radius: 8px;
      padding: 8px 16px 12px;
      margin: 0 0 12px;
    }
    .muted {
      color: var(--mat-sys-on-surface-variant);
      margin: 4px 0;
    }
    .group {
      display: flex;
      flex-direction: column;
    }
    h3 {
      font-size: 0.95rem;
      margin: 8px 0 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class McpFunctionPicker {
  readonly functions = input.required<McpFunctionInfo[]>();
  readonly selected = model<McpFunction[]>([]);

  protected readonly t = de.settings.tokens.mcp;
  protected readonly groups = computed(() =>
    (['Read', 'Write'] as const).map((kind) => ({
      kind,
      functions: this.functions()
        .filter((f) => f.kind === kind)
        .map((f) => f.function),
    })),
  );

  protected isSelected(f: McpFunction): boolean {
    return this.selected().includes(f);
  }

  protected toggle(f: McpFunction, checked: boolean): void {
    const others = this.selected().filter((s) => s !== f);
    this.selected.set(this.ordered(checked ? [...others, f] : others));
  }

  protected selectAllRead(): void {
    const reading = this.functions()
      .filter((f) => f.kind === 'Read')
      .map((f) => f.function);
    this.selected.set(this.ordered([...new Set([...this.selected(), ...reading])]));
  }

  /** In the order of the function list. */
  private ordered(list: McpFunction[]): McpFunction[] {
    return this.functions()
      .map((f) => f.function)
      .filter((f) => list.includes(f));
  }
}
