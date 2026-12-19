import { Link } from 'react-router'
import { useCurrentEvent, useMe, useTeams } from '../api/queries'
import { ErrorMessage, Loading } from '../components/Status'

export function TeamsPage() {
  const event = useCurrentEvent()
  const teams = useTeams(event.data?.id)
  const me = useMe()

  if (event.isPending || teams.isPending) return <Loading />
  if (event.isError) return <ErrorMessage error={event.error} />
  if (teams.isError) return <ErrorMessage error={teams.error} />

  // Only show "Manage" links the user can actually use. The API enforces this regardless.
  const isAdmin = me.data?.roles.includes('Administrator') ?? false
  const myTeamIds = new Set(me.data?.teams.map((t) => t.id))
  const canOpen = (teamId: number) => isAdmin || myTeamIds.has(teamId)

  return (
    <>
      <h1>Teams</h1>
      <p className="lede">{teams.data.length} teams entered</p>
      {me.data && !isAdmin && myTeamIds.size === 0 && (
        <p className="alert alert--info">You aren't captain of any teams yet. Ask a race organiser to add you.</p>
      )}
      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th scope="col">Team</th>
              <th scope="col" className="hide-phone">
                Category
              </th>
              <th scope="col" className="num">
                Bibs
              </th>
              <th scope="col" className="num hide-phone">
                Runners
              </th>
              {me.data && (
                <th scope="col">
                  <span className="visually-hidden">Manage</span>
                </th>
              )}
            </tr>
          </thead>
          <tbody>
            {teams.data.map((team) => (
              <tr key={team.id}>
                <td className="wrap-phone">
                  {team.name}
                  {myTeamIds.has(team.id) && <span className="badge">Your team</span>}
                  <span className="cell-sub">
                    {team.teamCategory} · {team.runnerCount} {team.runnerCount === 1 ? 'runner' : 'runners'}
                  </span>
                </td>
                <td className="hide-phone">{team.teamCategory}</td>
                <td className="num">{team.firstBib !== null ? `${team.firstBib}–${team.lastBib}` : '—'}</td>
                <td className="num hide-phone">{team.runnerCount}</td>
                {me.data && <td className="actions">{canOpen(team.id) && <Link to={`/teams/${team.id}`} className="button button--quiet button--small">
                        Manage
                      </Link>}</td>}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}
