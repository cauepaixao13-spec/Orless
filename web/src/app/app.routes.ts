import { Routes } from '@angular/router';
import { authGuard } from './core/auth.guard';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./pages/login').then(m => m.LoginPage) },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./shared/layout').then(m => m.Layout),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', loadComponent: () => import('./pages/dashboard').then(m => m.DashboardPage) },
      { path: 'accounts', loadComponent: () => import('./pages/accounts').then(m => m.AccountsPage) },
      { path: 'accounts/:id', loadComponent: () => import('./pages/account-detail').then(m => m.AccountDetailPage) },
      { path: 'alerts', loadComponent: () => import('./pages/alerts').then(m => m.AlertsPage) },
      { path: 'alerts/:id', loadComponent: () => import('./pages/alert-detail').then(m => m.AlertDetailPage) },
      { path: 'guidance', loadComponent: () => import('./pages/guidance').then(m => m.GuidancePage) },
    ],
  },
  { path: '**', redirectTo: '' },
];
