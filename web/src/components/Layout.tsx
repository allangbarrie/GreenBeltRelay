import { Link, NavLink, Outlet, useNavigate } from 'react-router'
import { useLiveResults, type LiveStatus } from '../api/live'
import { useCurrentEvent, useEligibility, useEventCorrections, useLogout, useMe, waitingForDecision } from '../api/queries'
import { usePageViews } from '../api/usage'
import { OfflineNotice } from './OfflineNotice'

export function Layout() {
  const me = useMe()
  const logout = useLogout()
  const navigate = useNavigate()
  const user = me.data
  const isAdmin = user?.roles.includes('Administrator') ?? false
  // Captains' corrections waiting for approval, and teams' substitutions waiting for a decision: only fetched for
  // administrators.
  const event = useCurrentEvent()
  const corrections = useEventCorrections(event.data?.id, 'Pending', isAdmin).data?.length ?? 0
  const decisions = waitingForDecision(useEligibility(event.data?.id, isAdmin).data)
  const waiting = corrections + decisions
  const live = useLiveResults()
  usePageViews()

  const signOut = () => logout.mutate(undefined, { onSuccess: () => navigate('/') })

  return (
    <div className="shell">
      <a className="skip-link" href="#main">
        Skip to content
      </a>
      <header className="site-header">
        <div className="site-header__inner">
          <Link to="/" className="brand">
            {/* The logo is the link's name: "The Green Belt Relay", home. 1546x598 is the file's own size, so the
                browser keeps its shape while it loads. */}
            <img src="/brand/logo-landscape-reverse.webp" alt="The Green Belt Relay home" width={1546} height={598} className="brand__logo" />
          </Link>
          <nav aria-label="Main">
            <NavLink to="/" end>
              Results
            </NavLink>
            <NavLink to="/leaderboard">Leaderboard</NavLink>
            {/* Mountains and records are for the organisers only. */}
            {isAdmin && <NavLink to="/mountains">Mountains</NavLink>}
            {isAdmin && <NavLink to="/records">Records</NavLink>}
            <NavLink to="/teams">Teams</NavLink>
            {isAdmin && (
              <NavLink to="/admin">
                Admin
                {waiting > 0 && (
                  <span className="count" title={waitingTitle(corrections, decisions)}>
                    {waiting}
                    <span className="visually-hidden"> waiting</span>
                  </span>
                )}
              </NavLink>
            )}
          </nav>
          <LiveIndicator status={live} />
          <div className="account">
            {user ? (
              <>
                <span className="account__email" title={user.roles.join(', ')}>
                  {user.email}
                </span>
                <button
                  type="button"
                  className="button button--quiet"
                  onClick={signOut}
                  disabled={logout.isPending}
                  title={`Signed in as ${user.email}`}
                >
                  Sign out
                </button>
              </>
            ) : (
              !me.isPending && (
                <Link to="/login" className="button button--quiet">
                  Sign in
                </Link>
              )
            )}
          </div>
        </div>
      </header>
      <main id="main" className="content">
        <OfflineNotice />
        <Outlet />
      </main>
      <footer className="site-footer">
        <span>© {copyrightYear} Green Belt Relay. All rights reserved.</span>
        <Link to="/privacy">Privacy and cookies</Link>
      </footer>
    </div>
  )
}

// Worked out once when the app loads, which is plenty for a year in a footer.
const copyrightYear = new Date().getFullYear()

const liveText: Record<LiveStatus, { label: string; title: string }> = {
  connecting: { label: 'Connecting…', title: 'Connecting for live updates' },
  live: { label: 'Live', title: 'Results update on this page as soon as they are saved' },
  reconnecting: { label: 'Reconnecting…', title: 'Lost the live connection; trying again' },
  offline: { label: 'Offline', title: 'No live updates right now. Reload the page to see new results.' },
}

/** Shows whether results will update by themselves. role="status" announces changes to screen readers. */
function LiveIndicator({ status }: { status: LiveStatus }) {
  const { label, title } = liveText[status]
  return (
    <span className={`live live--${status}`} role="status" title={title}>
      <span className="live__dot" aria-hidden="true" />
      {label}
    </span>
  )
}

function waitingTitle(corrections: number, decisions: number) {
  const parts = []
  if (corrections > 0) parts.push(`${corrections} correction${corrections === 1 ? '' : 's'} waiting for approval`)
  if (decisions > 0) parts.push(`${decisions} team${decisions === 1 ? '' : 's'} to decide on (eligibility)`)
  return parts.join(', ')
}
