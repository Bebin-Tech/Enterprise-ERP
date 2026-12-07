import { Navigate, createBrowserRouter } from 'react-router-dom';
import { WorkspaceLayout } from '../layouts/WorkspaceLayout';
import { SystemStatusPage } from '../../features/settings/pages/SystemStatusPage';

export const router = createBrowserRouter([
  {
    element: <WorkspaceLayout />,
    children: [
      { path: '/', element: <Navigate to="/workspace/status" replace /> },
      { path: '/workspace/status', element: <SystemStatusPage /> },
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
