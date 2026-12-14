import { testConnection } from './connection.ts';

const settings = { serverUrl: 'https://jobtrail.example.org', token: 'jt_test' };

describe('testConnection', () => {
  it.each([
    [200, 'ok'],
    [401, 'unauthorized'],
    [403, 'forbidden'],
    [500, 'error'],
  ] as const)('maps status %i to %s', async (status, expected) => {
    const fetchImpl = vi.fn(async () =>
      status === 200
        ? Response.json({ company: null, posting: null })
        : new Response(null, { status }),
    );

    expect(await testConnection(settings, fetchImpl)).toBe(expected);
  });

  it('reports an unreachable server', async () => {
    const fetchImpl = vi.fn(async () => {
      throw new TypeError('Failed to fetch');
    });

    expect(await testConnection(settings, fetchImpl)).toBe('unreachable');
  });
});
