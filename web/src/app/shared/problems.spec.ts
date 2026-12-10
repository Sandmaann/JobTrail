import { de } from '../i18n/de';
import { problemMessage } from './problems';

describe('problemMessage', () => {
  it('maps known codes', () => {
    expect(problemMessage({ code: 'invalid_url' })).toBe(de.errors.invalid_url);
  });

  it('falls back for unknown codes and shapes', () => {
    expect(problemMessage({ code: 'something_else' })).toBe(de.errors.unknown);
    expect(problemMessage(undefined)).toBe(de.errors.unknown);
  });

  it('reports network failures', () => {
    expect(problemMessage(new TypeError('Failed to fetch'))).toBe(de.errors.network);
  });
});
