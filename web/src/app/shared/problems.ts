import { de } from '../i18n/de';

type ErrorCode = keyof typeof de.errors;

/**
 * German message for an API problem response (by its `code`), a network failure or anything else. Placeholders like
 * `{lines}` are filled from the `values` of the problem.
 */
export function problemMessage(error: unknown): string {
  if (error instanceof TypeError) {
    return de.errors.network;
  }
  const code = (error as { code?: unknown } | null | undefined)?.code;
  if (typeof code === 'string' && code in de.errors) {
    const values = (error as { values?: Record<string, unknown> }).values ?? {};
    return Object.entries(values).reduce<string>(
      (message, [name, value]) => message.replace(`{${name}}`, String(value)),
      de.errors[code as ErrorCode],
    );
  }
  return de.errors.unknown;
}
