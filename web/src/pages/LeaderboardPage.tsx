import { useState } from 'react'
import { useSearchParams } from 'react-router'
import type { Schema } from '../api/client'
import { useCurrentEvent, useLeaderboard } from '../api/queries'
import { ErrorMessage, Loading } from '../components/Status'
import { penaltiesOf, plusSeconds } from '../lib/penalties'
import { formatDuration, formatGap } from '../lib/time'
import { ordinal } from '../lib/ordinal'

/** Team standings after any stage. The stage is in the address (?after=4) so a link shows the same table. */
export function LeaderboardPage() {
  const event = useCurrentEvent()
  const [params, setParams] = useSearchParams()
  const after = params.get('after') ? Number(params.get('after')) : undefined
  const board = useLeaderboard(event.data?.id, after)
  const [category, setCategory] = useState('')

  if (event.isError) return <ErrorMessage error={event.error} />
  if (board.isError) return <ErrorMessage error={board.error} />
  if (event.isPending || (event.data && board.isPending)) return <Loading />
  if (!event.data || !board.data) return <p>No event yet.</p>
  const penalties = penaltiesOf(event.data)

  const { afterStage, stagesWithResults, rows: allRows } = board.data
  const categories = [...new Set(allRows.map((r) => r.teamCategory))].sort()
  const rows = allRows.filter((r) => !category || r.teamCategory === category)
  const stageName = stagesWithResults.find((s) => s.number === afterStage)?.name

  return (
    <>
      <h1>Leaderboard</h1>
      <p className="lede">
        {event.data.name}
        {afterStage !== null && (
          <>
            : after stage {afterStage}
            {stageName && `, ${stageName}`}
          </>
        )}
      </p>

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
            {board.isPlaceholderData && <span className="muted small">Updating…</span>}
          </div>

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th scope="col" className="num">
                    Pos.
                  </th>
                  <th scope="col">
                    <span className="visually-hidden">Change since the stage before</span>
                  </th>
                  <th scope="col">Team</th>
                  <th scope="col" className="num">
                    Total
                  </th>
                  <th scope="col" className="num hide-phone">
                    Behind
                  </th>
                  <th scope="col" className="group-start hide-phone">
                    Category
                  </th>
                  <th scope="col" className="num hide-phone">
                    <abbr title="Position in category">Cat. pos.</abbr>
                  </th>
                  <th scope="col" className="num hide-phone">
                    <abbr title="Time behind the category leader">Cat. behind</abbr>
                  </th>
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr key={row.teamId} className={row.position === null ? 'row--incomplete' : undefined}>
                    <td className="num">{row.position ?? '—'}</td>
                    <td>
                      <Movement row={row} />
                    </td>
                    <td className="wrap-phone">
                      {row.team}
                      {/* Phones: the category, and the place within it, under the name. */}
                      <span className="cell-sub">
                        {row.categoryPosition ? `${ordinal(row.categoryPosition)} ${row.teamCategory}` : row.teamCategory}
                      </span>
                    </td>
                    <td className="num">
                      {formatDuration(row.total)}
                      {row.missingStages.length > 0 && (
                        <span className="badge badge--warn" title="Not placed until the team has a time for every stage">
                          No time for stage {row.missingStages.join(', ')}
                        </span>
                      )}
                      <span className="cell-sub">{formatGap(row.behindLeader)}</span>
                    </td>
                    <td className="num muted hide-phone">{formatGap(row.behindLeader)}</td>
                    <td className="group-start hide-phone">{row.teamCategory}</td>
                    <td className="num hide-phone">{row.categoryPosition ?? '—'}</td>
                    <td className="num muted hide-phone">{formatGap(row.behindCategoryLeader)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="muted small">
            Totals add up each team's counted stage times: slow times count as the stage cutoff, early starters as
            the cutoff {plusSeconds(penalties.earlyStartSeconds)}, runners who didn't finish{' '}
            {plusSeconds(penalties.didNotFinishSeconds)} and teams with no runner {plusSeconds(penalties.noRunnerSeconds)}. A team is only placed once it has a time for every stage so far. Arrows show the
            change since the stage before.
          </p>
        </>
      )}
    </>
  )
}

/** ▲2 / ▼1 since the previous stage, with the words for screen readers. */
function Movement({ row }: { row: Schema<'LeaderboardRowDto'> }) {
  if (row.position === null || row.previousPosition === null) return null
  const change = row.previousPosition - row.position
  if (change === 0) return null
  const up = change > 0
  return (
    <span className={up ? 'move move--up' : 'move move--down'} title={`Was ${row.previousPosition}`}>
      <span aria-hidden="true">
        {up ? '▲' : '▼'}
        {Math.abs(change)}
      </span>
      <span className="visually-hidden">
        {up ? 'Up' : 'Down'} {Math.abs(change)} from {row.previousPosition}
      </span>
    </span>
  )
}
