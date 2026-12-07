import { Navigate, createBrowserRouter } from 'react-router-dom';
import { WorkspaceLayout } from '../layouts/WorkspaceLayout';
import {
  LoginPage,
  RegisterCompanyPage,
  AccountActionPage,
  AccountPage,
  SystemStatusPage,
} from './LazyPages';

export const router = createBrowserRouter([
  { path: '/auth/login', element: <LoginPage /> },
  { path: '/auth/register', element: <RegisterCompanyPage /> },
  { path: '/auth/:action', element: <AccountActionPage /> },
  {
    element: <WorkspaceLayout />,
    children: [
      { path: '/', element: <Navigate to="/workspace/status" replace /> },
      { path: '/workspace/status', element: <SystemStatusPage /> },
      { path: '/account', element: <AccountPage /> },
      {
        path: '*',
        element: (
          <div className="details-panel">
            <h1>Page not found</h1>
            <p>This page is unavailable.</p>
            <a href="/workspace/status">Return to workspace status</a>
          </div>
        ),
      },
    ],
  },
]);
