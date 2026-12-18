import { Navigate, Outlet, useLocation } from 'react-router'
import { useMe } from '../api/queries'
import { ErrorMessage, Loading } from './Status'

/**
 * Wraps routes that need a signed-in user, optionally with a particular role. Signed-out visitors go to the sign-in page, which brings them
 * back here afterwards (?returnTo=...).
 *
 * This only decides what to *show*. The real protection is in the API, which checks every request:
 * anyone can edit this JavaScript in their browser, so the front end must never be the only check.
 */
export function RequireAuth({ role }: { role?: 'Administrator' | 'Captain' }) {
  const me = useMe()
  const location = useLocation()

  if (me.isPending) return <Loading />
  if (me.isError) return <ErrorMessage error={me.error} />
  if (!me.data) {
    const returnTo = encodeURIComponent(location.pathname + location.search)
    return <Navigate to={`/login?returnTo=${returnTo}`} replace />
  }
  if (role && !me.data.roles.includes(role)) {
    return (
      <div className="alert" role="alert">
        This page is for {role === 'Administrator' ? 'race organisers' : 'team captains'} only.
      </div>
    )
  }
  return <Outlet />
}
