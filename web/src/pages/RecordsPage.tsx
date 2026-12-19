import { useState } from 'react'
import type { Schema } from '../api/client'
import { useCategories, useCurrentEvent, useRecords, useStages } from '../api/queries'
import { ErrorMessage, Loading } from '../components/Status'
import { formatDuration, parseDuration } from '../lib/time'

type CourseRecord = Schema<'RecordDto'>

// The view is "fastest-Male", "fastest-Female" or a category id.
const FASTEST_MEN = 'fastest-Male'
const FASTEST_WOMEN = 'fastest-Female'

/** Course records by stage: the fastest men and women overall, or one runner category. */
export function RecordsPage() {
  const event = useCurrentEvent()
  const stages = useStages(event.data?.id)
  const records = useRecords()
  const categories = useCategories()
  const [view, setView] = useState(FASTEST_MEN)

  if (records.isError && !records.data) return <ErrorMessage error={records.error} />
  if (categories.isError && !categories.data) return <ErrorMessage error={categories.error} />
  if (records.isPending || categories.isPending) return <Loading />

  // Records are kept by stage number across years; this year's stages give the names.
  const stageName = new Map(stages.data?.map((s) => [s.number, s.name]))
  const rows = recordsFor(view, records.data)
  const showCategory = view.startsWith('fastest-')

  return (
    <>
      <h1>Course records</h1>
      <div className="toolbar">
        <label>
          Show{' '}
          <select value={view} onChange={(e) => setView(e.target.value)}>
            <option value={FASTEST_MEN}>Fastest men</option>
            <option value={FASTEST_WOMEN}>Fastest women</option>
            <optgroup label="By category">
              {categories.data.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name}
                </option>
              ))}
            </optgroup>
          </select>
        </label>
      </div>

      {rows.length === 0 ? (
        <p>No records yet.</p>
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col" className="num">
                  Stage
                </th>
                <th scope="col">Finish</th>
                <th scope="col" className="num">
                  Time
                </th>
                <th scope="col" className="hide-phone">
                  Holder
                </th>
                {showCategory && (
                  <th scope="col" className="hide-phone">
                    Category
                  </th>
                )}
                <th scope="col" className="num hide-phone">
                  Year
                </th>
              </tr>
            </thead>
            <tbody>
              {rows.map((r) => (
                <tr key={`${r.stageNumber}-${r.categoryId}`}>
                  <td className="num">{r.stageNumber}</td>
                  <td className="wrap-phone">
                    {stageName.get(r.stageNumber) ?? ''}
                    {/* Phones: who holds it, and when, under the finish. */}
                    <span className="cell-sub">
                      {[r.holder ?? 'Holder not recorded', showCategory ? r.category : null, r.year].filter(Boolean).join(' · ')}
                    </span>
                  </td>
                  <td className="num">{formatDuration(r.time)}</td>
                  <td className="hide-phone">{r.holder ?? <span className="muted">Not recorded</span>}</td>
                  {showCategory && <td className="hide-phone">{r.category}</td>}
                  <td className="num hide-phone">{r.year ?? ''}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}

/** One record per stage: the chosen category's, or the fastest of either sex across its categories. */
function recordsFor(view: string, records: CourseRecord[]): CourseRecord[] {
  if (!view.startsWith('fastest-')) return records.filter((r) => r.categoryId === Number(view))

  const sex = view.slice('fastest-'.length)
  const fastest = new Map<number, CourseRecord>()
  for (const r of records) {
    if (r.sex !== sex) continue
    const best = fastest.get(r.stageNumber)
    if (!best || seconds(r.time) < seconds(best.time)) fastest.set(r.stageNumber, r)
  }
  return [...fastest.values()].sort((a, b) => a.stageNumber - b.stageNumber)
}

const seconds = (time: string) => parseDuration(time) ?? Infinity
