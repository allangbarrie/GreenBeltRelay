import { createBrowserRouter, Navigate } from 'react-router'
import { AdminLayout } from './components/AdminLayout'
import { Layout } from './components/Layout'
import { RequireAuth } from './components/RequireAuth'
import { HomePage } from './pages/HomePage'
import { LeaderboardPage } from './pages/LeaderboardPage'
import { ForgotPasswordPage, ResetPasswordPage } from './pages/PasswordResetPages'
import { LoginPage } from './pages/LoginPage'
import { CorrectionPage } from './pages/CorrectionPage'
import { MountainsPage } from './pages/MountainsPage'
import { PrivacyPage } from './pages/PrivacyPage'
import { RecordsPage } from './pages/RecordsPage'
import { AdminAccountsPage } from './pages/admin/AdminAccountsPage'
import { AdminEarlyStartersPage } from './pages/admin/AdminEarlyStartersPage'
import { AdminEventPage } from './pages/admin/AdminEventPage'
import { AdminEventsPage } from './pages/admin/AdminEventsPage'
import { AdminCorrectionsPage } from './pages/admin/AdminCorrectionsPage'
import { AdminEligibilityPage } from './pages/admin/AdminEligibilityPage'
import { AdminRecordsPage } from './pages/admin/AdminRecordsPage'
import { AdminResultsPage } from './pages/admin/AdminResultsPage'
import { AdminStageResultsPage } from './pages/admin/AdminStageResultsPage'
import { AdminTeamsPage } from './pages/admin/AdminTeamsPage'
import { AdminUsagePage } from './pages/admin/AdminUsagePage'
import { StageFormPage } from './pages/admin/StageFormPage'
import { NotFoundPage, RouteErrorPage } from './pages/NotFoundPage'
import { RunnerFormPage } from './pages/RunnerFormPage'
import { StageResultsPage } from './pages/StageResultsPage'
import { TeamEditPage } from './pages/TeamEditPage'
import { TeamPage } from './pages/TeamPage'
import { TeamResultsPage } from './pages/TeamResultsPage'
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
      { path: 'leaderboard', element: <LeaderboardPage /> },
      { path: 'teams', element: <TeamsPage /> },
      { path: 'teams/:teamId/results', element: <TeamResultsPage /> },
      { path: 'login', element: <LoginPage /> },
      { path: 'privacy', element: <PrivacyPage /> },
      { path: 'forgot-password', element: <ForgotPasswordPage /> },
      { path: 'reset-password', element: <ResetPasswordPage /> },

      // Signed in only
      {
        element: <RequireAuth />,
        children: [
          { path: 'teams/:teamId', element: <TeamPage /> },
          { path: 'teams/:teamId/edit', element: <TeamEditPage /> },
          { path: 'teams/:teamId/runners/new', element: <RunnerFormPage /> },
          { path: 'teams/:teamId/runners/:runnerId', element: <RunnerFormPage /> },
          { path: 'teams/:teamId/stages/:stageId/correction', element: <CorrectionPage /> },
        ],
      },

      // Administrators only
      {
        element: <RequireAuth role="Administrator" />,
        children: [
          { path: 'mountains', element: <MountainsPage /> },
          { path: 'records', element: <RecordsPage /> },
        ],
      },
      {
        path: 'admin',
        element: <RequireAuth role="Administrator" />,
        children: [
          {
            element: <AdminLayout />,
            children: [
              { index: true, element: <Navigate to="results" replace /> },
              { path: 'results', element: <AdminResultsPage /> },
              { path: 'results/:stageId', element: <AdminStageResultsPage /> },
              { path: 'corrections', element: <AdminCorrectionsPage /> },
              { path: 'eligibility', element: <AdminEligibilityPage /> },
              { path: 'early-starters', element: <AdminEarlyStartersPage /> },
              { path: 'records', element: <AdminRecordsPage /> },
              { path: 'events', element: <AdminEventsPage /> },
              { path: 'events/:eventId', element: <AdminEventPage /> },
              { path: 'events/:eventId/stages/new', element: <StageFormPage /> },
              { path: 'events/:eventId/stages/:stageId', element: <StageFormPage /> },
              { path: 'teams', element: <AdminTeamsPage /> },
              { path: 'accounts', element: <AdminAccountsPage /> },
              { path: 'usage', element: <AdminUsagePage /> },
            ],
          },
        ],
      },

      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
