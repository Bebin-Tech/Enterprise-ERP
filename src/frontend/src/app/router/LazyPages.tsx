import { lazy } from 'react';
export const LoginPage = lazy(async () => ({
  default: (await import('../../features/identity/pages/AuthenticationPages')).LoginPage,
}));
export const RegisterCompanyPage = lazy(async () => ({
  default: (await import('../../features/identity/pages/AuthenticationPages')).RegisterCompanyPage,
}));
export const AccountActionPage = lazy(async () => ({
  default: (await import('../../features/identity/pages/AuthenticationPages')).AccountActionPage,
}));
export const AccountPage = lazy(async () => ({
  default: (await import('../../features/identity/pages/AccountPage')).AccountPage,
}));
export const SystemStatusPage = lazy(async () => ({
  default: (await import('../../features/settings/pages/SystemStatusPage')).SystemStatusPage,
}));
