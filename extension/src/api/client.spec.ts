import { createApiClient } from './client.ts';

describe('createApiClient', () => {
  it('sends the token as bearer and strips a trailing slash from the server URL', async () => {
    const fetchImpl = vi.fn<(request: Request) => Promise<Response>>(async () =>
      Response.json({ company: null, posting: null }),
    );
    const client = createApiClient('https://jobtrail.example.org/', 'jt_test', fetchImpl);

    await client.GET('/api/capture/known', {
      params: { query: { url: 'https://jobs.example.com/1' } },
    });

    const request = fetchImpl.mock.calls[0]![0];
    expect(request.url).toBe(
      'https://jobtrail.example.org/api/capture/known?url=https%3A%2F%2Fjobs.example.com%2F1',
    );
    expect(request.headers.get('Authorization')).toBe('Bearer jt_test');
  });
});
