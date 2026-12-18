import { NavLink, Outlet } from 'react-router'

/** Sub-navigation shared by the admin pages. */
export function AdminLayout() {
  return (
    <>
      <nav className="subnav" aria-label="Admin">
        <NavLink to="/admin/teams">Teams and captains</NavLink>
        <NavLink to="/admin/accounts">Accounts</NavLink>
      </nav>
      <Outlet />
    </>
  )
}
