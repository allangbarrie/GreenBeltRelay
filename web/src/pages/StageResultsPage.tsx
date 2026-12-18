import { useMemo, useState } from 'react'
import { Link, useParams } from 'react-router'
import { useStageResults } from '../api/queries'
import { ErrorMessage, Loading } from '../components/Status'
import { formatDuration, formatGap } from '../lib/time'

export function StageResultsPage() {
  const stageId = Number(useParams().stageId)
  const results = useStageResults(stageId)
  const [category, setCategory] = useState('')

  // Filtering happens in the browser: the API already sent every row with its category position.
  const categories = useMemo(
    () => [...new Set(results.data?.rows.map((r) => r.category).filter((c): c is string => !!c))].sort(),
    [results.data],
  )
  const rows = results.data?.rows.filter((r) => !category || r.category === category) ?? []
  const runnerCount = rows.filter((r) => !r.noRunner).length

  if (results.isPending) return <Loading />
  if (results.isError) return <ErrorMessage error={results.error} />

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
                  <th scope="col">Team</th>
                  <th scope="col" className="num">
                    Time
                  </th>
                  <th scope="col" className="num">
                    Behind
                  </th>
                  <th scope="col" className="group-start">
                    Category
                  </th>
                  <th scope="col" className="num">
                    <abbr title="Position in category">Cat. pos.</abbr>
                  </th>
                  <th scope="col" className="num">
                    <abbr title="Time behind the category leader">Cat. behind</abbr>
                  </th>
                  <th scope="col" className="num group-start">
                    Bib
                  </th>
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr key={row.teamId}>
                    <td className="num">{row.position}</td>
                    <td className={row.noRunner ? 'muted' : undefined}>{row.runner}</td>
                    <td>{row.team}</td>
                    <td className="num">
                      {formatDuration(row.countedTime)}
                      {row.cutoffApplied && (
                        <span className="badge badge--warn" title={`Recorded ${formatDuration(row.recordedTime)}`}>
                          Cutoff
                        </span>
                      )}
                      {row.didNotFinish && (
                        <span className="badge badge--warn" title="Did not finish: counts as the stage cutoff">
                          DNF
                        </span>
                      )}
                      {row.noRunner && (
                        <span className="badge badge--warn" title="The team had no runner on this stage, so it counts as the cutoff">
                          Cutoff (no runner)
                        </span>
                      )}
                      {row.earlyStart && (
                        <span
                          className="badge"
                          title={`Started early: counted as the cutoff plus one second. Recorded ${formatDuration(row.recordedTime)}`}
                        >
                          Early start
                        </span>
                      )}
                    </td>
                    <td className="num muted">{formatGap(row.behindLeader)}</td>
                    <td className="group-start">{row.category ?? '—'}</td>
                    <td className="num">{row.categoryPosition ?? '—'}</td>
                    <td className="num muted">{formatGap(row.behindCategoryLeader)}</td>
                    <td className="num muted group-start">{row.bibNumber ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="muted small">
            Times slower than the stage cutoff count as the cutoff, and so do runners who didn't finish (DNF) and teams with
            no runner on the stage. Runners
            who started early count as the cutoff plus one second. Hover over a label to see the recorded time.
            Positions and gaps are shown for the whole field and within each runner's category.
          </p>
        </>
      )}
    </>
  )
}
