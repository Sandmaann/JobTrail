import { Routes } from '@angular/router';
import { authGuard, loginGuard, setupGuard } from './auth/auth.guards';
import { LoginPage } from './auth/login-page';
import { SetupPage } from './auth/setup-page';
import { Home } from './home/home';

export const routes: Routes = [
  { path: 'setup', component: SetupPage, canActivate: [setupGuard] },
  { path: 'login', component: LoginPage, canActivate: [loginGuard] },
  { path: '', component: Home, canActivate: [authGuard] },
  { path: '**', redirectTo: '' },
];
