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
      { path: 'connections', loadComponent: () => import('./pages/connections').then(m => m.ConnectionsPage) },
      { path: 'alerts', loadComponent: () => import('./pages/alerts').then(m => m.AlertsPage) },
      { path: 'alerts/:id', loadComponent: () => import('./pages/alert-detail').then(m => m.AlertDetailPage) },
      { path: 'import', loadComponent: () => import('./pages/import').then(m => m.ImportPage) },
      { path: 'settings', loadComponent: () => import('./pages/settings').then(m => m.SettingsPage) },
      { path: 'guidance', loadComponent: () => import('./pages/guidance').then(m => m.GuidancePage) },
    ],
  },
  { path: '**', redirectTo: '' },
];
