import { TestBed } from '@angular/core/testing';
import { ThemeService } from './theme.service';

describe('ThemeService', () => {
  const root = document.documentElement;

  beforeEach(() => {
    localStorage.removeItem('shukatsu.theme');
    root.classList.remove('theme-light', 'theme-dark');
  });

  function create(): ThemeService {
    const service = TestBed.inject(ThemeService);
    TestBed.tick();
    return service;
  }

  it('follows the system by default', () => {
    const service = create();
    expect(service.mode()).toBe('system');
    expect(root.classList.contains('theme-light')).toBe(false);
    expect(root.classList.contains('theme-dark')).toBe(false);
  });

  it('applies and stores a chosen mode', () => {
    const service = create();
    service.set('dark');
    TestBed.tick();
    expect(root.classList.contains('theme-dark')).toBe(true);
    expect(localStorage.getItem('shukatsu.theme')).toBe('dark');

    service.set('system');
    TestBed.tick();
    expect(root.classList.contains('theme-dark')).toBe(false);
    expect(localStorage.getItem('shukatsu.theme')).toBeNull();
  });

  it('restores the stored mode', () => {
    localStorage.setItem('shukatsu.theme', 'light');
    const service = create();
    expect(service.mode()).toBe('light');
    expect(root.classList.contains('theme-light')).toBe(true);
  });
});
