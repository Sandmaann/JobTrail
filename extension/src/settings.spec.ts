import { isInsecure, normalizeServerUrl, originPattern } from './settings.ts';

describe('normalizeServerUrl', () => {
  it.each([
    ['https://jobtrail.example.org', 'https://jobtrail.example.org'],
    ['https://jobtrail.example.org/', 'https://jobtrail.example.org'],
    [' https://JobTrail.Example.org:8443/jobtrail/ ', 'https://jobtrail.example.org:8443/jobtrail'],
    ['http://192.168.1.20:8080/?x=1#y', 'http://192.168.1.20:8080'],
  ])('accepts %s', (input, expected) => {
    expect(normalizeServerUrl(input)).toBe(expected);
  });

  it.each(['', 'jobtrail.example.org', 'ftp://example.org', 'https://user:pw@example.org'])(
    'rejects %s',
    (input) => {
      expect(normalizeServerUrl(input)).toBeNull();
    },
  );
});

describe('originPattern', () => {
  it('covers the whole origin', () => {
    expect(originPattern('https://jobtrail.example.org:8443/jobtrail')).toBe(
      'https://jobtrail.example.org:8443/*',
    );
  });
});

describe('isInsecure', () => {
  it.each([
    'https://jobtrail.example.org',
    'http://localhost:5118',
    'http://127.0.0.1:8080',
    'http://[::1]:8080',
    'http://10.0.0.5',
    'http://172.16.0.1',
    'http://172.31.255.1',
    'http://192.168.1.20:8080',
    'http://100.101.102.103',
    'http://nas.local:8080',
    'http://nas.lan',
    'http://[fd12:3456::1]',
  ])('allows %s', (url) => {
    expect(isInsecure(url)).toBe(false);
  });

  it.each([
    'http://jobtrail.example.org',
    'http://172.32.0.1',
    'http://8.8.8.8',
    'http://100.128.0.1',
  ])('warns for %s', (url) => {
    expect(isInsecure(url)).toBe(true);
  });
});
