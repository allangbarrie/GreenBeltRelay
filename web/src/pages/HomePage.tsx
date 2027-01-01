import { Link } from 'react-router'
import type { Schema } from '../api/client'
import { useCurrentEvent, useLeaderboard, useMe, useStages } from '../api/queries'
import { InstallOffer } from '../components/InstallOffer'
import { RouteMap } from '../components/RouteMap'
import { ErrorMessage, Loading } from '../components/Status'
import { formatWeekend } from '../lib/dates'
import { useFavouriteTeam, type FavouriteTeam } from '../lib/favourite'
import { ordinal } from '../lib/ordinal'
import { leaders, stageStates, type StageState } from '../lib/progress'
import { FINISH, ROUTE_STAGES } from '../lib/route'
import { formatDuration } from '../lib/time'

export function HomePage() {
  const event = useCurrentEvent()
  const stages = useStages(event.data?.id)
  // The standings say which stages have results and who leads. They refresh by themselves as results come in.
  const board = useLeaderboard(event.data?.id)
  const favourite = useFavouriteTeam(event.data?.id)

  if (event.isPending) return <Loading />
  if (event.isError && !event.data) return <ErrorMessage error={event.error} />
  if (!event.data) return <p>No event has been set up yet.</p>

  const list = stages.data ?? []
  const states = stageStates(list, board.data?.stagesWithResults.map((s) => s.number) ?? [])

  return (
    <div className="home">
      <div className="home__top">
        <div className="home__intro">
          <h1>{event.data.name}</h1>
          <p>
            {list.length > 0 && `${list.length} stages around London, from ${list[0].name} to ${FINISH}, on `}
            {formatWeekend(event.data.startDate)}.
          </p>
          {board.data && <Leading board={board.data} lastStage={list.at(-1)?.number} />}
          <Link to="/leaderboard" className="button home__cta">
            See the leaderboard
          </Link>
          {favourite && <Following team={favourite} board={board.data} />}
        </div>
        {list.length === ROUTE_STAGES && <RouteMap stages={list} states={states} />}
      </div>

      <InstallOffer />

      {stages.isPending ? (
        <Loading />
      ) : stages.isError && !stages.data ? (
        <ErrorMessage error={stages.error} />
      ) : (
        <div className="home__days">
          {(['Saturday', 'Sunday'] as const).map((day) => (
            <Day key={day} day={day} stages={list.filter((s) => s.day === day)} states={states} />
          ))}
        </div>
      )}
    </div>
  )
}

function Day({ day, stages, states }: { day: string; stages: Schema<'StageDto'>[]; states: Map<number, StageState> }) {
  // The mountain competition is for the organisers only, so only they see which stages count towards it.
  const isAdmin = useMe().data?.roles.includes('Administrator') ?? false
  if (stages.length === 0) return null
  return (
    <section aria-labelledby={`${day}-heading`}>
      <div className="day__heading">
        <h2 id={`${day}-heading`}>{day}</h2>
        <span aria-hidden="true">Cutoff</span>
      </div>
      <ol className="stage-list">
        {stages.map((stage) => {
          const state = states.get(stage.number) ?? 'todo'
          return (
            <li key={stage.id}>
              <Link to={`/stages/${stage.id}`} className={`stage-row stage-row--${state}`}>
                <span className="stage-row__number">
                  <span className="visually-hidden">Stage</span>{' '}
                  {stage.number}
                </span>{' '}
                <span>
                  <span className="stage-row__name">{stage.name}</span>
                  {isAdmin && stage.isMountainStage && (
                    <span className="badge" title="Counts towards the mountain competition">
                      Mountain
                    </span>
                  )}
                </span>{' '}
                <span className="stage-row__status">{state === 'done' ? 'Results in' : state === 'next' && 'Next up'}</span>{' '}
                <span className="stage-row__cutoff">
                  <span className="visually-hidden">cutoff</span>{' '}
                  {formatDuration(stage.cutoff)}
                </span>
              </Link>
            </li>
          )
        })}
      </ol>
    </section>
  )
}

/** "Riverside Harriers lead after stage 14 in 14:12:08." Nothing until the first results. */
function Leading({ board, lastStage }: { board: Schema<'LeaderboardDto'>; lastStage?: number }) {
  const first = leaders(board.rows)
  if (board.afterStage === null || first.length === 0) return null
  const names = first.map((row) => row.team).join(' and ')
  const finished = board.afterStage === lastStage
  return (
    <p>
      <strong>{names}</strong>{' '}
      {finished
        ? first.length > 1 ? 'finished level in first place' : 'finished first'
        : `${first.length > 1 ? 'are level in the lead' : 'lead'} after stage ${board.afterStage}`}{' '}
      in <strong>{formatDuration(first[0].total)}</strong>.
    </p>
  )
}

/** The followed team: where it stands now, one tap from its full race. */
function Following({ team, board }: { team: FavouriteTeam; board?: Schema<'LeaderboardDto'> }) {
  const row = board?.rows.find((r) => r.teamId === team.id)
  return (
    <Link to={`/teams/${team.id}/results`} className="home__follow">
      <span aria-hidden="true">★</span>
      <span>
        <span className="visually-hidden">Following</span>{' '}
        {row?.team ?? team.name}
        {row && board?.afterStage != null && `: ${row.position ? ordinal(row.position) : 'not placed yet'}, ${formatDuration(row.total)}`}
      </span>
    </Link>
  )
}
