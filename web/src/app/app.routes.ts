import { Routes } from '@angular/router';
import { authGuard, roleGuard } from './core/auth';

export const routes: Routes = [
  { path: 'login', title: 'Entrar | Cuadra', loadComponent: () => import('./pages/login').then((m) => m.Login) },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layout/shell').then((m) => m.Shell),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'inicio' },
      { path: 'inicio', title: 'Inicio | Cuadra', loadComponent: () => import('./pages/home').then((m) => m.Home) },
      { path: 'transacciones', title: 'Transacciones | Cuadra', loadComponent: () => import('./pages/transactions').then((m) => m.Transactions) },
      { path: 'excepciones', title: 'Excepciones | Cuadra', loadComponent: () => import('./pages/exceptions').then((m) => m.Exceptions) },
      { path: 'importar', title: 'Importar | Cuadra', canActivate: [roleGuard('Admin', 'Analyst')], loadComponent: () => import('./pages/imports').then((m) => m.Imports) },
      { path: 'metricas', title: 'Métricas | Cuadra', loadComponent: () => import('./pages/metrics').then((m) => m.MetricsPage) },
      { path: 'reglas', title: 'Reglas | Cuadra', canActivate: [roleGuard('Admin')], loadComponent: () => import('./pages/rules').then((m) => m.RulesPage) },
      { path: 'usuarios', title: 'Usuarios | Cuadra', canActivate: [roleGuard('Admin')], loadComponent: () => import('./pages/users').then((m) => m.Users) },
      { path: 'auditoria', title: 'Auditoría | Cuadra', canActivate: [roleGuard('Admin', 'Auditor')], loadComponent: () => import('./pages/audit').then((m) => m.Audit) },
    ],
  },
  { path: '**', redirectTo: '' },
];
