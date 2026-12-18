import { DOCUMENT } from '@angular/common';
import { effect, inject, Injectable, signal } from '@angular/core';

export type ThemeMode = 'light' | 'dark' | 'system';

export const themeModes: readonly ThemeMode[] = ['system', 'light', 'dark'];

const storageKey = 'shukatsu.theme';

/**
 * Light, dark or system colour scheme. The choice is kept in the browser only;
 * the root element gets a `theme-light` or `theme-dark` class, "system" sets none
 * so the stylesheet follows `prefers-color-scheme`.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly root = inject(DOCUMENT).documentElement;
  readonly mode = signal<ThemeMode>(readStored());

  constructor() {
    effect(() => {
      const mode = this.mode();
      this.root.classList.toggle('theme-light', mode === 'light');
      this.root.classList.toggle('theme-dark', mode === 'dark');
      try {
        if (mode === 'system') {
          localStorage.removeItem(storageKey);
        } else {
          localStorage.setItem(storageKey, mode);
        }
      } catch {
        // storage can be blocked; the choice then lasts for this visit only
      }
    });
  }

  set(mode: ThemeMode): void {
    this.mode.set(mode);
  }
}

function readStored(): ThemeMode {
  try {
    const stored = localStorage.getItem(storageKey);
    return stored === 'light' || stored === 'dark' ? stored : 'system';
  } catch {
    return 'system';
  }
}
