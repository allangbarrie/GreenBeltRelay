import { useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { useCurrentEvent, useLeaderboard, useStages } from '../api/queries'
import { Movement } from '../components/Movement'
import { MiniRouteMap } from '../components/RouteMap'
import { ErrorMessage, Loading } from '../components/Status'
import { useFavouriteTeam } from '../lib/favourite'
import { penaltiesOf, plusSeconds } from '../lib/penalties'
import { formatDuration, formatGap } from '../lib/time'
import { ordinal } from '../lib/ordinal'
import { stageStates } from '../lib/progress'
import { FINISH, ROUTE_STAGES } from '../lib/route'

/** Team standings after any stage. The stage is in the address (?after=4) so a link shows the same table. */
export function LeaderboardPage() {
  const event = useCurrentEvent()
  const [params, setParams] = useSearchParams()
  const after = params.get('after') ? Number(params.get('after')) : undefined
  const board = useLeaderboard(event.data?.id, after)
  const stages = useStages(event.data?.id).data ?? []
  const [category, setCategory] = useState('')
  const favourite = useFavouriteTeam(event.data?.id)

  if (event.isError && !event.data) return <ErrorMessage error={event.error} />
  if (board.isError && !board.data) return <ErrorMessage error={board.error} />
  if (event.isPending || (event.data && board.isPending)) return <Loading />
  if (!event.data || !board.data) return <p>No event yet.</p>
  const penalties = penaltiesOf(event.data)

  const { afterStage, stagesWithResults, rows: allRows } = board.data
  const categories = [...new Set(allRows.map((r) => r.teamCategory))].sort()
  const rows = allRows.filter((r) => !category || r.teamCategory === category)
  // One category on its own: the gap that matters is to that category's leader, so "Behind" shows that instead of the
  // race leader's (and "Cat. behind" would only repeat it).
  const gapOf = (r: (typeof rows)[number]) => formatGap(category ? r.behindCategoryLeader : r.behindLeader)
  // The map and the sentence beside it show the race as it stood after the chosen stage.
  const states = stageStates(stages, stagesWithResults.map((s) => s.number).filter((number) => number <= (afterStage ?? 0)))
  const next = stages.find((s) => states.get(s.number) === 'next')
  const favouriteRow = favourite && rows.find((r) => r.teamId === favourite.id)

  return (
    <div className="board">
      <div className="board__top">
        <div>
          <h1>Leaderboard</h1>
          <p className="board__progress">
            {afterStage === null
              ? event.data.name
              : next
                ? `After stage ${afterStage} of ${stages.length}. Stage ${next.number} starts at ${next.name}; the finish is in ${FINISH}.`
                : stages.length > 0
                  ? `After all ${stages.length} stages, finishing in ${FINISH}.`
                  : `After stage ${afterStage}.`}
          </p>
        </div>
        {stages.length === ROUTE_STAGES && <MiniRouteMap stages={stages} states={states} />}
      </div>

      {afterStage === null ? (
        <p>No results yet. Check back once the first stage is in.</p>
      ) : (
        <>
          <div className="toolbar">
            <label>
              After stage{' '}
              <select
                value={afterStage}
                onChange={(e) => {
                  const latest = stagesWithResults.at(-1)?.number
                  // The latest stage is the default, so it gets the plain URL; that keeps moving as results come in.
                  setParams(Number(e.target.value) === latest ? {} : { after: e.target.value })
                }}
              >
                {stagesWithResults.map((s) => (
                  <option key={s.number} value={s.number}>
                    {s.number}. {s.name}
                  </option>
                ))}
              </select>
            </label>
            <label>
              Category{' '}
              <select value={category} onChange={(e) => setCategory(e.target.value)}>
                <option value="">All teams</option>
                {categories.map((c) => (
                  <option key={c}>{c}</option>
                ))}
              </select>
            </label>
            {favouriteRow && (
              <a href={`#team-${favouriteRow.teamId}`} className="button button--quiet button--small">
                <span aria-hidden="true">★</span> Jump to {favouriteRow.team}
              </a>
            )}
            {board.isPlaceholderData && <span className="muted small">Updating…</span>}
          </div>

          <div className="table-wrap">
            <table className="standings">
              <thead>
                <tr>
                  <th scope="col" className="num">
                    Pos.
                  </th>
                  <th scope="col" className="hide-phone">
                    <span className="visually-hidden">Change since the stage before</span>
                  </th>
                  <th scope="col">Team</th>
                  <th scope="col" className="num">
                    Total
                  </th>
                  <th scope="col" className="num hide-phone">
                    {category ? <abbr title={`Time behind the ${category} leader`}>Behind</abbr> : 'Behind'}
                  </th>
                  <th scope="col" className="group-start hide-phone">
                    Category
                  </th>
                  <th scope="col" className="num hide-phone">
                    <abbr title="Position in category">Cat. pos.</abbr>
                  </th>
                  {!category && (
                    <th scope="col" className="num hide-phone">
                      <abbr title="Time behind the category leader">Cat. behind</abbr>
                    </th>
                  )}
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr
                    key={row.teamId}
                    id={`team-${row.teamId}`}
                    className={[row.position === null && 'row--incomplete', row.teamId === favourite?.id && 'row--favourite'].filter(Boolean).join(' ') || undefined}
                  >
                    <td className="num">
                      <span className={row.position === 1 ? 'place place--first' : 'place'}>{row.position ?? '—'}</span>
                    </td>
                    <td className="hide-phone">
                      <Movement now={row.position} before={row.previousPosition} />
                    </td>
                    <td className="wrap">
                      {row.teamId === favourite?.id && (
                        <span className="standings__star">
                          <span aria-hidden="true">★</span>
                          <span className="visually-hidden">Following</span>{' '}
                        </span>
                      )}
                      {/* A team no longer eligible for the team results keeps its place, its name in grey. */}
                      <Link
                        to={`/teams/${row.teamId}/results`}
                        className={row.notEligible ? 'team-link team--out' : 'team-link'}
                        title={row.notEligible ? `No longer eligible for the team results: ${row.notEligible}` : undefined}
                      >
                        {row.team}
                        {row.notEligible && <span className="visually-hidden"> (no longer eligible)</span>}
                      </Link>
                      {/* Phones: the category, the place within it and the change of position, under the name. */}
                      <span className="cell-sub">
                        {row.categoryPosition ? `${ordinal(row.categoryPosition)} ${row.teamCategory}` : row.teamCategory}
                        {row.notEligible && ', not eligible'} <Movement now={row.position} before={row.previousPosition} />
                      </span>
                    </td>
                    <td className="num">
                      {formatDuration(row.total)}
                      {row.missingStages.length > 0 && (
                        <span className="badge badge--warn" title="Not placed until the team has a time for every stage">
                          No time for stage {row.missingStages.join(', ')}
                        </span>
                      )}
                      <span className="cell-sub">{gapOf(row) || (row.position && !row.notEligible && 'Leader')}</span>
                    </td>
                    <td className="num muted hide-phone">{gapOf(row)}</td>
                    <td className="group-start hide-phone">{row.teamCategory}</td>
                    <td className="num hide-phone">{row.categoryPosition ?? '—'}</td>
                    {!category && <td className="num muted hide-phone">{formatGap(row.behindCategoryLeader)}</td>}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="muted small">
            Totals add up each team's counted stage times: slow times count as the stage cutoff, early starters as
            the cutoff {plusSeconds(penalties.earlyStartSeconds)}, runners who didn't finish{' '}
            {plusSeconds(penalties.didNotFinishSeconds)} and teams with no runner {plusSeconds(penalties.noRunnerSeconds)}. A team is only placed once it has a time for every stage so far. Arrows show the
            change since the stage before. Teams in <span className="team--out">grey</span> are still racing but no
            longer eligible for the team results: every runner must run one stage on Saturday and one on Sunday, and
            finish them, unless the organisers allow a substitute for an injured runner.
          </p>
        </>
      )}
    </div>
  )
}
