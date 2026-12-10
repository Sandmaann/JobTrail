import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Pages of the app: need a completed setup and a session. */
export const authGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.ensureLoaded();
  if (auth.setupRequired()) {
    return router.parseUrl('/setup');
  }
  return auth.isLoggedIn() ? true : router.parseUrl('/login');
};

/** Setup page: only while no user exists. */
export const setupGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.ensureLoaded();
  return auth.setupRequired() ? true : router.parseUrl('/login');
};

/** Login page: not needed with a session, not possible before setup. */
export const loginGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.ensureLoaded();
  if (auth.setupRequired()) {
    return router.parseUrl('/setup');
  }
  return auth.isLoggedIn() ? router.parseUrl('/') : true;
};
