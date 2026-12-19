import { useCurrentEvent, useMountains } from '../api/queries'
import { ErrorMessage, Loading } from '../components/Status'
import { formatDuration, formatGap } from '../lib/time'
import { ordinal } from '../lib/ordinal'

/** The mountain competition: each team's total over the mountain stages. */
export function MountainsPage() {
  const event = useCurrentEvent()
  const mountains = useMountains(event.data?.id)

  if (event.isError && !event.data) return <ErrorMessage error={event.error} />
  if (mountains.isError && !mountains.data) return <ErrorMessage error={mountains.error} />
  if (event.isPending || (event.data && mountains.isPending)) return <Loading />
  if (!event.data || !mountains.data) return <p>No event yet.</p>

  const { stages, rows } = mountains.data

  return (
    <>
      <h1>Mountains</h1>
      <p className="lede">
        {event.data.name}
        {stages.length > 0 && <>: stages {stages.map((s) => s.number).join(', ')}</>}
      </p>

      {stages.length === 0 ? (
        <p>No mountain stages this year.</p>
      ) : rows.length === 0 ? (
        <p>No mountain stage results yet.</p>
      ) : (
        <>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th scope="col" className="num">
                    Pos.
                  </th>
                  <th scope="col">Team</th>
                  <th scope="col" className="hide-phone">
                    Category
                  </th>
                  <th scope="col" className="num hide-phone">
                    <abbr title="Position in category">Cat. pos.</abbr>
                  </th>
                  {stages.map((s, i) => (
                    <th key={s.number} scope="col" className={i === 0 ? 'num group-start hide-phone' : 'num hide-phone'}>
                      <abbr title={s.name}>Stage {s.number}</abbr>
                    </th>
                  ))}
                  <th scope="col" className="num group-start">
                    Total
                  </th>
                  <th scope="col" className="num hide-phone">
                    Behind
                  </th>
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr key={row.teamId} className={row.position === null ? 'row--incomplete' : undefined}>
                    <td className="num">{row.position ?? '—'}</td>
                    <td className="wrap-phone">
                      {row.team}
                      {/* Phones: the category place and each mountain stage's time, under the name. */}
                      <span className="cell-sub">
                        {row.categoryPosition ? `${ordinal(row.categoryPosition)} ${row.teamCategory}` : row.teamCategory}
                      </span>
                      <span className="cell-sub">
                        {row.stageTimes
                          .map((time, i) => `Stage ${stages[i].number} ${time ? formatDuration(time) : '—'}`)
                          .join(' · ')}
                      </span>
                    </td>
                    <td className="hide-phone">{row.teamCategory}</td>
                    <td className="num hide-phone">{row.categoryPosition ?? '—'}</td>
                    {row.stageTimes.map((time, i) => (
                      <td key={stages[i].number} className={i === 0 ? 'num group-start hide-phone' : 'num hide-phone'}>
                        {time ? formatDuration(time) : <span className="muted">—</span>}
                      </td>
                    ))}
                    <td className="num group-start">
                      <strong>{formatDuration(row.total)}</strong>
                      <span className="cell-sub">{formatGap(row.behindLeader)}</span>
                    </td>
                    <td className="num muted hide-phone">{formatGap(row.behindLeader)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="muted small">
            Totals count the mountain stages run so far, using each team's counted time (cutoff and early-start rules
            apply). Teams without a time on one of those stages are listed last, unplaced.
          </p>
        </>
      )}
    </>
  )
}
