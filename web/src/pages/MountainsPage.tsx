import { useCurrentEvent, useMountains } from '../api/queries'
import { ErrorMessage, Loading } from '../components/Status'
import { formatDuration, formatGap } from '../lib/time'

/** The mountain competition: each team's total over the mountain stages. */
export function MountainsPage() {
  const event = useCurrentEvent()
  const mountains = useMountains(event.data?.id)

  if (event.isError) return <ErrorMessage error={event.error} />
  if (mountains.isError) return <ErrorMessage error={mountains.error} />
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
                  <th scope="col">Category</th>
                  <th scope="col" className="num">
                    <abbr title="Position in category">Cat. pos.</abbr>
                  </th>
                  {stages.map((s, i) => (
                    <th key={s.number} scope="col" className={i === 0 ? 'num group-start' : 'num'}>
                      <abbr title={s.name}>Stage {s.number}</abbr>
                    </th>
                  ))}
                  <th scope="col" className="num group-start">
                    Total
                  </th>
                  <th scope="col" className="num">
                    Behind
                  </th>
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr key={row.teamId} className={row.position === null ? 'row--incomplete' : undefined}>
                    <td className="num">{row.position ?? '—'}</td>
                    <td>{row.team}</td>
                    <td>{row.teamCategory}</td>
                    <td className="num">{row.categoryPosition ?? '—'}</td>
                    {row.stageTimes.map((time, i) => (
                      <td key={stages[i].number} className={i === 0 ? 'num group-start' : 'num'}>
                        {time ? formatDuration(time) : <span className="muted">—</span>}
                      </td>
                    ))}
                    <td className="num group-start">
                      <strong>{formatDuration(row.total)}</strong>
                    </td>
                    <td className="num muted">{formatGap(row.behindLeader)}</td>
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
