import { createBrowserRouter, Navigate } from 'react-router'
import { AdminLayout } from './components/AdminLayout'
import { Layout } from './components/Layout'
import { RequireAuth } from './components/RequireAuth'
import { HomePage } from './pages/HomePage'
import { LoginPage } from './pages/LoginPage'
import { MyTeamsPage } from './pages/MyTeamsPage'
import { AdminAccountsPage } from './pages/admin/AdminAccountsPage'
import { AdminTeamsPage } from './pages/admin/AdminTeamsPage'
import { NotFoundPage, RouteErrorPage } from './pages/NotFoundPage'
import { RunnerFormPage } from './pages/RunnerFormPage'
import { StageResultsPage } from './pages/StageResultsPage'
import { TeamEditPage } from './pages/TeamEditPage'
import { TeamPage } from './pages/TeamPage'
import { TeamsPage } from './pages/TeamsPage'

// Client-side routing: the server sends one index.html for every URL and React Router picks the page from
// the address bar. Moving between pages swaps components without a full page reload.
export const router = createBrowserRouter([
  {
    element: <Layout />,
    errorElement: <RouteErrorPage />,
    children: [
      // Public
      { index: true, element: <HomePage /> },
      { path: 'stages/:stageId', element: <StageResultsPage /> },
      { path: 'teams', element: <TeamsPage /> },
      { path: 'login', element: <LoginPage /> },

      // Signed in only
      {
        element: <RequireAuth />,
        children: [
          { path: 'my-teams', element: <MyTeamsPage /> },
          { path: 'teams/:teamId', element: <TeamPage /> },
          { path: 'teams/:teamId/edit', element: <TeamEditPage /> },
          { path: 'teams/:teamId/runners/new', element: <RunnerFormPage /> },
          { path: 'teams/:teamId/runners/:runnerId', element: <RunnerFormPage /> },
        ],
      },

      // Administrators only
      {
        path: 'admin',
        element: <RequireAuth role="Administrator" />,
        children: [
          {
            element: <AdminLayout />,
            children: [
              { index: true, element: <Navigate to="teams" replace /> },
              { path: 'teams', element: <AdminTeamsPage /> },
              { path: 'accounts', element: <AdminAccountsPage /> },
            ],
          },
        ],
      },

      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
