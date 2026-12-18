import { createBrowserRouter } from 'react-router'
import { Layout } from './components/Layout'
import { RequireAuth } from './components/RequireAuth'
import { HomePage } from './pages/HomePage'
import { LoginPage } from './pages/LoginPage'
import { MyTeamsPage } from './pages/MyTeamsPage'
import { NotFoundPage, RouteErrorPage } from './pages/NotFoundPage'
import { StageResultsPage } from './pages/StageResultsPage'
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
        ],
      },

      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
