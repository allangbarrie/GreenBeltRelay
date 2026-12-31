import { useMemo, useState } from 'react'
import { Link, useParams } from 'react-router'
import { useCurrentEvent, useStageResults } from '../api/queries'
import { ResultBadges } from '../components/ResultBadges'
import { ErrorMessage, Loading } from '../components/Status'
import { ordinal } from '../lib/ordinal'
import { penaltiesOf, plusSeconds } from '../lib/penalties'
import { formatDuration, formatGap } from '../lib/time'

export function StageResultsPage() {
  const stageId = Number(useParams().stageId)
  const results = useStageResults(stageId)
  const penalties = penaltiesOf(useCurrentEvent().data)
  const [category, setCategory] = useState('')

  // Filtering happens in the browser: the API already sent every row with its category position.
  const categories = useMemo(
    () => [...new Set(results.data?.rows.map((r) => r.category).filter((c): c is string => !!c))].sort(),
    [results.data],
  )
  const rows = results.data?.rows.filter((r) => !category || r.category === category) ?? []
  // As on the leaderboard: with one category chosen, "Behind" is the gap to that category's leader.
  const gapOf = (r: (typeof rows)[number]) => formatGap(category ? r.behindCategoryLeader : r.behindLeader)
  const runnerCount = rows.filter((r) => !r.noRunner).length

  if (results.isPending) return <Loading />
  if (results.isError && !results.data) return <ErrorMessage error={results.error} />

  const { stageNumber, stageName } = results.data

  return (
    <>
      <p className="breadcrumb">
        <Link to="/">All stages</Link>
      </p>
      <h1>
        Stage {stageNumber}: {stageName}
      </h1>

      {results.data.rows.length === 0 ? (
        <p>Results not in yet. Check back later.</p>
      ) : (
        <>
          <div className="toolbar">
            <label>
              Category{' '}
              <select value={category} onChange={(e) => setCategory(e.target.value)}>
                <option value="">All runners</option>
                {categories.map((c) => (
                  <option key={c}>{c}</option>
                ))}
              </select>
            </label>
            <span className="muted" aria-live="polite">
              {runnerCount} {runnerCount === 1 ? 'runner' : 'runners'}
            </span>
          </div>

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th scope="col" className="num">
                    Pos.
                  </th>
                  <th scope="col">Runner</th>
                  <th scope="col" className="hide-phone">
                    Team
                  </th>
                  <th scope="col" className="num">
                    Time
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
                  <th scope="col" className="num group-start hide-phone">
                    Bib
                  </th>
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr key={row.teamId}>
                    <td className="num">{row.position}</td>
                    <td className={`wrap-phone${row.noRunner ? ' muted' : ''}`}>
                      {row.runner}
                      {/* Phones: the team, and the place within the category, under the name. */}
                      <span className="cell-sub">
                        {row.team}
                        {row.category && row.categoryPosition && ` · ${ordinal(row.categoryPosition)} ${row.category}`}
                      </span>
                    </td>
                    <td className="hide-phone">{row.team}</td>
                    <td className="num">
                      {formatDuration(row.countedTime)}
                      <ResultBadges row={row} penalties={penalties} />
                      <span className="cell-sub">{gapOf(row)}</span>
                    </td>
                    <td className="num muted hide-phone">{gapOf(row)}</td>
                    <td className="group-start hide-phone">{row.category ?? '—'}</td>
                    <td className="num hide-phone">{row.categoryPosition ?? '—'}</td>
                    {!category && <td className="num muted hide-phone">{formatGap(row.behindCategoryLeader)}</td>}
                    <td className="num muted group-start hide-phone">{row.bibNumber ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="muted small">
            Times slower than the stage cutoff, or not taken, count as the cutoff (hover over a label to see the time they
            ran, if known). Early
            starters count as the cutoff {plusSeconds(penalties.earlyStartSeconds)}, runners who didn't finish (DNF){' '}
            {plusSeconds(penalties.didNotFinishSeconds)}, and teams with no runner {plusSeconds(penalties.noRunnerSeconds)}.
            Runners who count the same time are placed by the time they ran, with unknown times last. Positions and gaps
            are shown for the whole field and within each runner's category.
          </p>
        </>
      )}
    </>
  )
}
