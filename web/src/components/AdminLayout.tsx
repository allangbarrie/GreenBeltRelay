import { NavLink, Outlet } from 'react-router'

/** Sub-navigation shared by the admin pages. */
export function AdminLayout() {
  return (
    <>
      <nav className="subnav" aria-label="Admin">
        <NavLink to="/admin/results">Results</NavLink>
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
