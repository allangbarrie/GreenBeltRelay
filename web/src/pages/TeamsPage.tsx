import { useMemo, useState } from 'react'
import { Link } from 'react-router'
import type { Schema } from '../api/client'
import { useCurrentEvent, useMe, useRunnerIndex, useTeams } from '../api/queries'
import { FollowingBadge } from '../components/FollowButton'
import { ErrorMessage, Loading } from '../components/Status'
import { useFavouriteTeam } from '../lib/favourite'

/** Case- and accent-insensitive, so "zoe" finds "Zoë". */
const fold = (text: string) => text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase()

export function TeamsPage() {
  const event = useCurrentEvent()
  const teams = useTeams(event.data?.id)
  const runners = useRunnerIndex(event.data?.id)
  const me = useMe()
  const favourite = useFavouriteTeam(event.data?.id)
  const [query, setQuery] = useState('')

  // Runners who have raced, by team, for "found by runner" matches.
  const runnersByTeam = useMemo(() => {
    const byTeam = new Map<number, Schema<'RunnerIndexDto'>[]>()
    for (const r of runners.data ?? []) byTeam.set(r.teamId, [...(byTeam.get(r.teamId) ?? []), r])
    return byTeam
  }, [runners.data])

  if (event.isPending || teams.isPending) return <Loading />
  if (event.isError && !event.data) return <ErrorMessage error={event.error} />
  if (teams.isError && !teams.data) return <ErrorMessage error={teams.error} />

  // Only show "Manage" links the user can actually use. The API enforces this regardless.
  const isAdmin = me.data?.roles.includes('Administrator') ?? false
  const myTeamIds = new Set(me.data?.teams.map((t) => t.id))
  const canOpen = (teamId: number) => isAdmin || myTeamIds.has(teamId)

  // Search by team name or by the name of anyone who has run for the team.
  const q = fold(query.trim())
  const matches = teams.data
    .map((team) => ({
      team,
      runnerHits: q ? (runnersByTeam.get(team.id) ?? []).filter((r) => fold(r.runner).includes(q)) : [],
    }))
    .filter(({ team, runnerHits }) => !q || fold(team.name).includes(q) || runnerHits.length > 0)
  // The followed team goes first.
  const rows = [...matches.filter((m) => m.team.id === favourite?.id), ...matches.filter((m) => m.team.id !== favourite?.id)]

  return (
    <>
      <h1>Teams</h1>
      <p className="lede">{teams.data.length} teams entered. Choose a team to follow its race stage by stage.</p>
      {me.data && !isAdmin && myTeamIds.size === 0 && (
        <p className="alert alert--info">You aren't captain of any teams yet. Ask a race organiser to add you.</p>
      )}
      <div className="toolbar">
        <label>
          Find a team or runner{' '}
          <input type="search" className="search" value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Team or runner name" />
        </label>
        {q && (
          <span className="muted" aria-live="polite">
            {rows.length} {rows.length === 1 ? 'team' : 'teams'} found
          </span>
        )}
      </div>
      {rows.length === 0 ? (
        <p>
          No team or runner matches “{query.trim()}”. Runners are listed once they have run a stage.
        </p>
      ) : (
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
              {rows.map(({ team, runnerHits }) => (
                <tr key={team.id} className={team.id === favourite?.id ? 'row--favourite' : undefined}>
                  <td className="wrap-phone">
                    <Link to={`/teams/${team.id}/results`}>{team.name}</Link>
                    {team.id === favourite?.id && <FollowingBadge />}
                    {myTeamIds.has(team.id) && <span className="badge">Your team</span>}
                    {runnerHits.length > 0 && (
                      <span className="search-hit">
                        {runnerHits.map((r) => `${r.runner} (stage ${r.stages.join(', ')})`).join('; ')}
                      </span>
                    )}
                    <span className="cell-sub">
                      {team.teamCategory} · {team.runnerCount} {team.runnerCount === 1 ? 'runner' : 'runners'}
                    </span>
                  </td>
                  <td className="hide-phone">{team.teamCategory}</td>
                  <td className="num">{team.firstBib !== null ? `${team.firstBib}–${team.lastBib}` : '—'}</td>
                  <td className="num hide-phone">{team.runnerCount}</td>
                  {me.data && (
                    <td className="actions">
                      {canOpen(team.id) && (
                        <Link to={`/teams/${team.id}`} className="button button--quiet button--small">
                          Manage<span className="visually-hidden"> {team.name}</span>
                        </Link>
                      )}
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
