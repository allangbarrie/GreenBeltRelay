import { Link, NavLink, Outlet, useNavigate } from 'react-router'
import { useLogout, useMe } from '../api/queries'

export function Layout() {
  const me = useMe()
  const logout = useLogout()
  const navigate = useNavigate()
  const user = me.data

  const signOut = () => logout.mutate(undefined, { onSuccess: () => navigate('/') })

  return (
    <div className="shell">
      <a className="skip-link" href="#main">
        Skip to content
      </a>
      <header className="site-header">
        <div className="site-header__inner">
          <Link to="/" className="brand">
            <img src="/favicon.svg" alt="" width={28} height={28} />
            Green Belt Relay
          </Link>
          <nav aria-label="Main">
            <NavLink to="/" end>
              Results
            </NavLink>
            <NavLink to="/teams">Teams</NavLink>
            {user && <NavLink to="/my-teams">My teams</NavLink>}
            {user?.roles.includes('Administrator') && <NavLink to="/admin">Admin</NavLink>}
          </nav>
          <div className="account">
            {user ? (
              <>
                <span className="account__email" title={user.roles.join(', ')}>
                  {user.email}
                </span>
                <button type="button" className="button button--quiet" onClick={signOut} disabled={logout.isPending}>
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
        <Outlet />
      </main>
    </div>
  )
}
