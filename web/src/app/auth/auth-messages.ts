import { de } from '../i18n/de';
import { AuthResult } from './auth.service';

export function authErrorMessage(result: Exclude<AuthResult, 'ok'>): string {
  const errors = de.auth.errors;
  switch (result) {
    case 'invalid_credentials':
      return errors.invalidCredentials;
    case 'locked_out':
      return errors.lockedOut;
    case 'setup_completed':
      return errors.setupCompleted;
    case 'invalid_input':
      return errors.invalidInput;
    case 'network':
      return errors.network;
    case 'unknown':
      return errors.unknown;
  }
}
