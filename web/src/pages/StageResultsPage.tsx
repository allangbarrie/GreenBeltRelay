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
              {rows.length} {rows.length === 1 ? 'runner' : 'runners'}
            </span>
          </div>

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th scope="col" className="num">
                    {category ? 'Cat.' : 'Pos.'}
                  </th>
                  <th scope="col">Runner</th>
                  <th scope="col">Team</th>
                  <th scope="col">Category</th>
                  <th scope="col" className="num">
                    Time
                  </th>
                  <th scope="col" className="num">
                    Behind
                  </th>
                  <th scope="col" className="num">
                    Bib
                  </th>
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr key={row.bibNumber}>
                    <td className="num">{category ? row.categoryPosition : row.position}</td>
                    <td>{row.runner}</td>
                    <td>{row.team}</td>
                    <td>{row.category ?? '—'}</td>
                    <td className="num">
                      {formatDuration(row.countedTime)}
                      {row.cutoffApplied && (
                        <span className="badge badge--warn" title={`Recorded ${formatDuration(row.recordedTime)}`}>
                          Cutoff
                        </span>
                      )}
                    </td>
                    <td className="num muted">{formatGap(category ? row.behindCategoryLeader : row.behindLeader)}</td>
                    <td className="num muted">{row.bibNumber}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="muted small">
            Times slower than the stage cutoff count as the cutoff. Hover over “Cutoff” to see the recorded time.
          </p>
        </>
      )}
    </>
  )
}
