/** Result of an API call: the data, or the problem (with `code`) / network error. */
export type ApiResult<T> = { ok: true; data: T } | { ok: false; error: unknown };

/** Runs an openapi-fetch request and folds response, problem and network failure into an {@link ApiResult}. */
export async function apiCall<T>(
  request: () => Promise<{ data?: T; error?: unknown; response: Response }>,
): Promise<ApiResult<T>> {
  try {
    const { data, error, response } = await request();
    return response.ok ? { ok: true, data: data as T } : { ok: false, error };
  } catch (error) {
    return { ok: false, error };
  }
}
