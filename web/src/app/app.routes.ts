import { Routes } from '@angular/router';
import { authGuard, loginGuard, setupGuard } from './auth/auth.guards';

export const routes: Routes = [
  {
    path: 'setup',
    loadComponent: () => import('./auth/setup-page').then((m) => m.SetupPage),
    canActivate: [setupGuard],
  },
  {
    path: 'login',
    loadComponent: () => import('./auth/login-page').then((m) => m.LoginPage),
    canActivate: [loginGuard],
  },
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./dashboard/dashboard-page').then((m) => m.DashboardPage),
    canActivate: [authGuard],
  },
  {
    path: 'applications',
    loadComponent: () => import('./applications/applications-page').then((m) => m.ApplicationsPage),
    canActivate: [authGuard],
  },
  {
    path: 'applications/new',
    loadComponent: () =>
      import('./applications/new-application-page').then((m) => m.NewApplicationPage),
    canActivate: [authGuard],
  },
  {
    path: 'applications/:id/reply',
    loadComponent: () => import('./replies/reply-page').then((m) => m.ReplyPage),
    canActivate: [authGuard],
    canDeactivate: [(page: { canLeave(): Promise<boolean> }) => page.canLeave()],
  },
  {
    path: 'applications/:id',
    loadComponent: () =>
      import('./applications/application-detail-page').then((m) => m.ApplicationDetailPage),
    canActivate: [authGuard],
  },
  {
    path: 'capture',
    loadComponent: () => import('./capture/capture-page').then((m) => m.CapturePage),
    canActivate: [authGuard],
  },
  {
    path: 'inbox',
    loadComponent: () => import('./inbox/inbox-page').then((m) => m.InboxPage),
    canActivate: [authGuard],
  },
  {
    path: 'postings',
    loadComponent: () => import('./postings/saved-postings-page').then((m) => m.SavedPostingsPage),
    canActivate: [authGuard],
  },
  {
    path: 'postings/:id',
    loadComponent: () => import('./postings/posting-detail-page').then((m) => m.PostingDetailPage),
    canActivate: [authGuard],
  },
  {
    path: 'activity',
    loadComponent: () => import('./activity/activity-page').then((m) => m.ActivityPage),
    canActivate: [authGuard],
  },
  {
    path: 'documents',
    loadComponent: () =>
      import('./documents/master-documents-page').then((m) => m.MasterDocumentsPage),
    canActivate: [authGuard],
  },
  {
    path: 'welcome',
    loadComponent: () => import('./wizard/wizard-page').then((m) => m.WizardPage),
    canActivate: [authGuard],
  },
  { path: 'settings', redirectTo: 'settings/profile', pathMatch: 'full' },
  {
    path: 'settings/:area',
    loadComponent: () => import('./settings/settings-page').then((m) => m.SettingsPage),
    canActivate: [authGuard],
  },
  {
    path: 'licenses',
    loadComponent: () => import('./licenses/licenses-page').then((m) => m.LicensesPage),
    canActivate: [authGuard],
  },
  {
    path: 'server-log',
    loadComponent: () => import('./server-log/server-log-page').then((m) => m.ServerLogPage),
    canActivate: [authGuard],
  },
  {
    path: 'ai-log',
    loadComponent: () => import('./ai-log/ai-log-page').then((m) => m.AiLogPage),
    canActivate: [authGuard],
  },
  {
    path: 'ai-log/:id',
    loadComponent: () => import('./ai-log/ai-log-entry-page').then((m) => m.AiLogEntryPage),
    canActivate: [authGuard],
  },
  {
    path: 'companies',
    loadComponent: () => import('./companies/companies-page').then((m) => m.CompaniesPage),
    canActivate: [authGuard],
  },
  {
    path: 'companies/:id/merge',
    loadComponent: () => import('./companies/merge-company-page').then((m) => m.MergeCompanyPage),
    canActivate: [authGuard],
  },
  {
    path: 'companies/:id',
    loadComponent: () => import('./companies/company-detail-page').then((m) => m.CompanyDetailPage),
    canActivate: [authGuard],
  },
  {
    path: 'import',
    loadComponent: () => import('./import/import-page').then((m) => m.ImportPage),
    canActivate: [authGuard],
  },
  { path: '**', redirectTo: '' },
];
