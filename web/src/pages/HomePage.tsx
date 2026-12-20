import { Link } from 'react-router'
import type { Schema } from '../api/client'
import { useCurrentEvent, useMe, useStages, useTeamResults } from '../api/queries'
import { InstallOffer } from '../components/InstallOffer'
import { ErrorMessage, Loading } from '../components/Status'
import { useFavouriteTeam, type FavouriteTeam } from '../lib/favourite'
import { ordinal } from '../lib/ordinal'
import { formatDuration } from '../lib/time'

// The API sends dates as "2027-05-15". JavaScript reads that as midnight UTC, so format it in UTC too;
// otherwise a visitor in a timezone behind UTC would see the day before.
const dateFormat = new Intl.DateTimeFormat('en-GB', {
  weekday: 'long',
  day: 'numeric',
  month: 'long',
  year: 'numeric',
  timeZone: 'UTC',
})

export function HomePage() {
  const event = useCurrentEvent()
  const stages = useStages(event.data?.id)
  const favourite = useFavouriteTeam(event.data?.id)

  if (event.isPending) return <Loading />
  if (event.isError && !event.data) return <ErrorMessage error={event.error} />
  if (!event.data) return <p>No event has been set up yet.</p>

  return (
    <>
      <div className="event-heading">
        {/* <picture> lets the browser pick the white version of the logo when the page is in dark mode. */}
        <picture>
          <source srcSet="/brand/logo-compact-reverse.webp" media="(prefers-color-scheme: dark)" />
          <img src="/brand/logo-compact-colour.webp" alt="The Green Belt Relay logo" width={1216} height={715} className="event-heading__logo" />
        </picture>
        <div>
          <h1>{event.data.name}</h1>
          <p className="lede">Starts {dateFormat.format(new Date(event.data.startDate))}</p>
        </div>
      </div>

      {favourite && <FollowCard team={favourite} />}
      <InstallOffer />

      {stages.isPending ? (
        <Loading />
      ) : stages.isError && !stages.data ? (
        <ErrorMessage error={stages.error} />
      ) : (
        (['Saturday', 'Sunday'] as const).map((day) => {
          const dayStages = stages.data.filter((s) => s.day === day)
          return (
            dayStages.length > 0 && (
              <section key={day} aria-labelledby={`${day}-heading`}>
                <h2 id={`${day}-heading`}>
                  {day} <span className="muted">· stages {dayStages[0].number}–{dayStages[dayStages.length - 1].number}</span>
                </h2>
                <StageTable stages={dayStages} />
              </section>
            )
          )
        })
      )}
    </>
  )
}

function StageTable({ stages }: { stages: Schema<'StageDto'>[] }) {
  // The mountain competition is for the organisers only, so only they see which stages count towards it.
  const isAdmin = useMe().data?.roles.includes('Administrator') ?? false
  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr>
            <th scope="col" className="num">
              Stage
            </th>
            <th scope="col">Finish</th>
            <th scope="col" className="num">
              Cutoff
            </th>
            <th scope="col">
              <span className="visually-hidden">Results</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {stages.map((stage) => (
            <tr key={stage.id}>
              <td className="num">{stage.number}</td>
              <td className="wrap">
                {stage.name}
                {isAdmin && stage.isMountainStage && (
                  <span className="badge" title="Counts towards the mountain competition">
                    Mountain
                  </span>
                )}
              </td>
              <td className="num">{formatDuration(stage.cutoff)}</td>
              <td className="actions">
                <Link to={`/stages/${stage.id}`} className="button button--quiet button--small">
                  Results<span className="visually-hidden"> for stage {stage.number}</span>
                </Link>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

/** The followed team first: where it stands now, one tap from its full race. */
function FollowCard({ team }: { team: FavouriteTeam }) {
  const results = useTeamResults(team.id)
  const data = results.data
  return (
    <Link to={`/teams/${team.id}/results`} className="follow-card">
      <span className="muted">
        <span aria-hidden="true">★ </span>Following
      </span>
      <span className="follow-card__team">{data?.team ?? team.name}</span>
      {data?.afterStage != null && (
        <span className="follow-card__place">
          {data.position ? `${ordinal(data.position)} of ${data.teamCount}` : 'Not placed yet'} · {formatDuration(data.total)}
          <span className="muted"> after stage {data.afterStage}</span>
        </span>
      )}
    </Link>
  )
}
