import { authGuard } from './auth/auth.guards';
import { routes } from './app.routes';

describe('routes', () => {
  it('protect every page except setup and login with the auth guard', () => {
    const unguarded = routes
      .filter((r) => r.loadComponent && !['setup', 'login'].includes(r.path ?? ''))
      .filter((r) => !r.canActivate?.includes(authGuard))
      .map((r) => r.path);

    expect(unguarded).toEqual([]);
  });
});
