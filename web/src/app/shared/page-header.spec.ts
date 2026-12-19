import { Location } from '@angular/common';
import { provideLocationMocks } from '@angular/common/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { PageHeader } from './page-header';

@Component({ template: '' })
class Blank {}

@Component({
  imports: [PageHeader],
  template: `<app-page-header heading="Stelle" back="/postings" />`,
})
class Detail {}

async function setup() {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([
        { path: 'inbox', component: Blank },
        { path: 'postings', component: Blank },
        { path: 'postings/:id', component: Detail },
      ]),
      provideLocationMocks(),
    ],
  });
  const router = TestBed.inject(Router);
  const location = TestBed.inject(Location);
  return { router, location };
}

async function clickBack(): Promise<void> {
  const fixture = TestBed.createComponent(Detail);
  await fixture.whenStable();
  const link = fixture.nativeElement.querySelector('a.back') as HTMLAnchorElement;
  expect(link.getAttribute('href')).toBe('/postings');
  link.dispatchEvent(new MouseEvent('click', { button: 0, cancelable: true }));
  await fixture.whenStable();
}

describe('PageHeader back link', () => {
  it('returns to the page the user came from, with its query', async () => {
    const { router, location } = await setup();
    await router.navigateByUrl('/inbox?minScore=70');
    await router.navigateByUrl('/postings/1');

    await clickBack();

    expect(location.path()).toBe('/inbox?minScore=70');
  });

  it('leads to the fallback when the page was opened directly', async () => {
    const { router, location } = await setup();
    await router.navigateByUrl('/postings/1');
    // Opened directly: the first navigation of the app.
    location.replaceState('/postings/1', '', { navigationId: 1 });

    await clickBack();

    expect(location.path()).toBe('/postings');
  });
});
