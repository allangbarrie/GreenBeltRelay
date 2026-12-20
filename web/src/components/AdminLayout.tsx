import { NavLink, Outlet } from 'react-router'
import { useCurrentEvent, useEligibility, useEventCorrections, waitingForDecision } from '../api/queries'

/** Sub-navigation shared by the admin pages. */
export function AdminLayout() {
  // How many captains' corrections are waiting, checked every minute while an admin page is open.
  const event = useCurrentEvent()
  const waiting = useEventCorrections(event.data?.id).data?.length ?? 0
  // Teams with substitutions waiting for a decision.
  const toDecide = waitingForDecision(useEligibility(event.data?.id).data)

  return (
    <>
      <nav className="subnav" aria-label="Admin">
        <NavLink to="/admin/results">Results</NavLink>
        <NavLink to="/admin/corrections">
          Corrections
          {waiting > 0 && (
            <span className="count" title={`${waiting} waiting for approval`}>
              {waiting}
              <span className="visually-hidden"> waiting</span>
            </span>
          )}
        </NavLink>
        <NavLink to="/admin/eligibility">
          Eligibility
          {toDecide > 0 && (
            <span className="count" title={`${toDecide} team${toDecide === 1 ? '' : 's'} to decide on`}>
              {toDecide}
              <span className="visually-hidden"> to decide</span>
            </span>
          )}
        </NavLink>
        <NavLink to="/admin/early-starters">Early starters</NavLink>
        <NavLink to="/admin/records">Records</NavLink>
        <NavLink to="/admin/events">Events and stages</NavLink>
        <NavLink to="/admin/teams">Teams and captains</NavLink>
        <NavLink to="/admin/accounts">Accounts</NavLink>
        <NavLink to="/admin/usage">Usage</NavLink>
      </nav>
      <Outlet />
    </>
  )
}
