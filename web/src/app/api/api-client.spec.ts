import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from './api-client';

describe('API_CLIENT', () => {
  it('provides a typed client with HTTP methods', () => {
    const client = TestBed.inject(API_CLIENT);
    expect(typeof client.GET).toBe('function');
    expect(typeof client.POST).toBe('function');
  });
});
