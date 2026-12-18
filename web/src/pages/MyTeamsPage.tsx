import { Link } from 'react-router'
import { useMe } from '../api/queries'

/** Captains' starting point. Inside RequireAuth, so the user is always signed in here. */
export function MyTeamsPage() {
  const me = useMe().data!
  const isAdmin = me.roles.includes('Administrator')

  return (
    <>
      <h1>My teams</h1>
      {isAdmin && (
        <p className="lede">
          You're an administrator, so you can manage any team from the <Link to="/teams">Teams</Link> page.
        </p>
      )}
      {me.teams.length === 0 ? (
        !isAdmin && <p>You aren't captain of any teams yet. Ask a race organiser to add you.</p>
      ) : (
        <ul className="card-list">
          {me.teams.map((team) => (
            <li key={team.id}>
              <Link to={`/teams/${team.id}`} className="card">
                {team.name}
              </Link>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
