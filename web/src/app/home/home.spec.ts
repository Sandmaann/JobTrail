import { TestBed } from '@angular/core/testing';
import { de } from '../i18n/de';
import { Home } from './home';

describe('Home', () => {
  it('renders the welcome title', async () => {
    const fixture = TestBed.createComponent(Home);
    await fixture.whenStable();
    const heading = (fixture.nativeElement as HTMLElement).querySelector('h1');
    expect(heading?.textContent).toContain(de.home.title);
  });
});
