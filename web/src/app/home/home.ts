import { ChangeDetectionStrategy, Component } from '@angular/core';
import { de } from '../i18n/de';

@Component({
  selector: 'app-home',
  template: `
    <h1>{{ t.home.title }}</h1>
    <p>{{ t.home.intro }}</p>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Home {
  protected readonly t = de;
}
