import type { Schema } from '../../api/client'
import { useCurrentEvent, useEarlyStarters } from '../../api/queries'
import { ErrorMessage, Loading } from '../../components/Status'

/**
 * Who starts early on each stage, for the timekeepers: those runners have already gone, so nobody waits for them at
 * the start. Captains choose the stage on each runner's details.
 */
export function AdminEarlyStartersPage() {
  const event = useCurrentEvent()
  const stages = useEarlyStarters(event.data?.id)

  if (event.isPending) return <Loading />
  if (event.isError) return <ErrorMessage error={event.error} />
  if (!event.data) return <p>There&apos;s no event yet.</p>
  if (stages.isPending) return <Loading />
  if (stages.isError) return <ErrorMessage error={stages.error} />

  const total = stages.data.reduce((n, s) => n + s.starters.length, 0)

  return (
    <>
      <h1>Early starters</h1>
      <p className="lede">
        Runners who start their stage early and time themselves. Tell each stage&apos;s timekeepers, so they don&apos;t
        wait for them at the start: they&apos;ve already gone. Captains choose the stage on each runner&apos;s details.
      </p>
      {total === 0 ? (
        <p className="muted">No early starters yet.</p>
      ) : (
        (['Saturday', 'Sunday'] as const).map((day) => (
          <section key={day}>
            <h2>{day}</h2>
            {stages.data
              .filter((s) => s.day === day)
              .map((stage) => (
                <StageStarters key={stage.stageId} stage={stage} />
              ))}
          </section>
        ))
      )}
    </>
  )
}

function StageStarters({ stage }: { stage: Schema<'StageEarlyStartersDto'> }) {
  const title = `Stage ${stage.stageNumber}: ${stage.stageName}`
  if (stage.starters.length === 0) {
    return (
      <p>
        <strong>{title}</strong> <span className="muted">none</span>
      </p>
    )
  }

  return (
    <div className="table-wrap">
      <table>
        <caption>
          {title} ({stage.starters.length})
        </caption>
        <thead>
          <tr>
            <th scope="col" className="num">
              Bib
            </th>
            <th scope="col">Runner</th>
            <th scope="col">Team</th>
          </tr>
        </thead>
        <tbody>
          {stage.starters.map((s) => (
            <tr key={`${s.team}-${s.runner}-${s.bibNumber}`}>
              <td className="num">{s.bibNumber ?? '—'}</td>
              <td>{s.runner}</td>
              <td>{s.team}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
