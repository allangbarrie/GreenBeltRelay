import { useState } from 'react'
import { Link, useParams } from 'react-router'
import type { Schema } from '../api/client'
import { useDeleteRunner, useMe, useTakeSpareBib, useTeam, useTeamCorrections, useTeamResults } from '../api/queries'
import { ErrorMessage, Loading } from '../components/Status'
import { formError } from '../lib/forms'
import { FormAlert } from '../components/Fields'
import { numberRanges } from '../lib/bibs'
import { formatDuration } from '../lib/time'

/** A team's runners and bibs, with the actions a captain (or administrator) can take. */
export function TeamPage() {
  const teamId = Number(useParams().teamId)
  const team = useTeam(teamId)
  const deleteRunner = useDeleteRunner()
  const isAdmin = useMe().data?.roles.includes('Administrator') ?? false

  if (team.isPending) return <Loading />
  if (team.isError) return <ErrorMessage error={team.error} />

  const { name, teamCategory, runners, bibs, warnings } = team.data
  const freeBibs = bibs.filter((b) => b.runnerId === null)

  const remove = (runner: (typeof runners)[number]) => {
    if (window.confirm(`Remove ${runner.firstName} ${runner.lastName} from ${name}?`)) {
      deleteRunner.mutate(runner.id)
    }
  }

  return (
    <>
      <p className="breadcrumb">
        <Link to="/teams">Teams</Link>
      </p>
      <div className="page-heading">
        <div>
          <h1>{name}</h1>
          <p className="lede">{teamCategory}</p>
        </div>
        <Link to={`/teams/${teamId}/edit`} className="button button--quiet">
          Edit team
        </Link>
      </div>

      {/* The rules aren't enforced (a line-up changes up to race day), so this is a gentle note, not an error. */}
      {warnings.length > 0 && (
        <div className="note note--warn">
          {warnings.map((w) => (
            <p key={w}>{w}</p>
          ))}
        </div>
      )}

      <div className="section-heading">
        <h2>Runners ({runners.length})</h2>
        <Link to={`/teams/${teamId}/runners/new`} className="button">
          Add runner
        </Link>
      </div>
      <FormAlert message={formError(deleteRunner.error)} />

      {runners.length === 0 ? (
        <p>No runners added yet.</p>
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col" className="hide-phone">
                  Category
                </th>
                <th scope="col" className="num">
                  Bib
                </th>
                <th scope="col" className="hide-phone">
                  Early start
                </th>
                <th scope="col">
                  <span className="visually-hidden">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {runners.map((runner) => (
                <tr key={runner.id}>
                  <td className="wrap-phone">
                    {runner.firstName} {runner.lastName}
                    {/* Phones: category, and any early start, under the name. */}
                    <span className="cell-sub">
                      {runner.category}
                      {(runner.earlyStartSaturdayStage ?? runner.earlyStartSundayStage) !== null &&
                        ` · early start: ${earlyStartText(runner.earlyStartSaturdayStage, runner.earlyStartSundayStage)}`}
                    </span>
                  </td>
                  <td className="hide-phone">{runner.category}</td>
                  <td className="num">{runner.bibNumber ?? '—'}</td>
                  <td className="hide-phone">{earlyStartText(runner.earlyStartSaturdayStage, runner.earlyStartSundayStage)}</td>
                  <td className="actions">
                    <Link to={`/teams/${teamId}/runners/${runner.id}`} className="button button--quiet button--small">
                      Edit
                    </Link>
                    <button
                      type="button"
                      className="button button--quiet button--small button--danger-quiet"
                      onClick={() => remove(runner)}
                      disabled={deleteRunner.isPending}
                    >
                      Remove<span className="visually-hidden"> {runner.firstName} {runner.lastName}</span>
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <TeamResults teamId={teamId} />

      <h2>Bibs</h2>
      <p>
        {bibs.length} issued
        {bibs.length > 0 && ` (${numberRanges(bibs.map((b) => b.number))})`}, {freeBibs.length} not yet assigned
        {freeBibs.length > 0 && `: ${freeBibs.map((b) => b.number).join(', ')}`}.
      </p>
      {isAdmin && <TakeSpareBib teamId={teamId} />}
    </>
  )
}

/**
 * Administrators: move a spare number from another team to this one, when a club lends this team a spare from
 * another of its teams. Results go to a number's team, so the number must belong to the team that wears it.
 */
function TakeSpareBib({ teamId }: { teamId: number }) {
  const take = useTakeSpareBib(teamId)
  const [number, setNumber] = useState('')
  const [moved, setMoved] = useState<number | null>(null)

  return (
    <form
      className="spare-bib"
      onSubmit={(e) => {
        e.preventDefault()
        const n = Number(number)
        take.mutate(n, {
          onSuccess: () => {
            setMoved(n)
            setNumber('')
          },
        })
      }}
    >
      <FormAlert message={formError(take.error)} />
      <div className="correction__actions">
        <label htmlFor="spare-bib">Add a spare number from another team</label>
        <input
          id="spare-bib"
          inputMode="numeric"
          pattern="[0-9]*"
          value={number}
          onChange={(e) => {
            setNumber(e.target.value)
            setMoved(null)
          }}
          required
        />
        <button type="submit" className="button button--quiet" disabled={take.isPending}>
          Move it here
        </button>
        {moved !== null && <span role="status">Bib {moved} is now this team&apos;s.</span>}
      </div>
    </form>
  )
}

/** "Stage 4", "Stages 4 and 15" or a dash: the stages the runner starts early on. */
function earlyStartText(saturdayStage: number | null, sundayStage: number | null) {
  const stages = [saturdayStage, sundayStage].filter((s) => s !== null)
  if (stages.length === 0) return '—'
  return stages.length === 1 ? `Stage ${stages[0]}` : `Stages ${stages[0]} and ${stages[1]}`
}

/**
 * The team's result on each stage run so far, with a button to send the organisers a correction, and what became of
 * the corrections already sent.
 */
function TeamResults({ teamId }: { teamId: number }) {
  const results = useTeamResults(teamId)
  const corrections = useTeamCorrections(teamId)

  if (results.isPending || corrections.isPending) return <Loading />
  if (results.isError) return <ErrorMessage error={results.error} />
  if (corrections.isError) return <ErrorMessage error={corrections.error} />

  const run = results.data.stages.filter((s) => s.hasResults)
  const pending = new Set(corrections.data.filter((c) => c.status === 'Pending').map((c) => c.stageId))
  const decided = corrections.data.filter((c) => c.status !== 'Pending').slice(0, 10)

  return (
    <>
      <h2>Results</h2>
      {run.length === 0 ? (
        <p>No stages run yet.</p>
      ) : (
        <>
          <p>
            Something wrong? Send a correction. The organisers check it before it changes the results.
          </p>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th scope="col">Stage</th>
                  <th scope="col">Runner</th>
                  <th scope="col" className="num">
                    Time
                  </th>
                  <th scope="col">
                    <span className="visually-hidden">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {run.map((stage) => (
                  <tr key={stage.stageId}>
                    <td className="num">{stage.stageNumber}</td>
                    <td className="wrap-phone">
                      {runnerText(stage)}
                      {pending.has(stage.stageId) && <span className="badge badge--waiting">Correction waiting</span>}
                    </td>
                    <td className="num">{timeText(stage)}</td>
                    <td className="actions">
                      <Link to={`/teams/${teamId}/stages/${stage.stageId}/correction`} className="button button--quiet button--small">
                        Correct<span className="visually-hidden"> stage {stage.stageNumber}</span>
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}

      {decided.length > 0 && (
        <>
          <h3>Corrections checked</h3>
          <ul className="corrections">
            {decided.map((c) => (
              <li key={c.id}>
                Stage {c.stageNumber}: {proposedText(c.proposed)}.{' '}
                {c.status === 'Approved' ? (
                  <strong className="corrections__approved">Approved</strong>
                ) : (
                  <>
                    <strong className="corrections__rejected">Not approved</strong>
                    {c.reviewNote && `: ${c.reviewNote}`}
                  </>
                )}
              </li>
            ))}
          </ul>
        </>
      )}
    </>
  )
}

function runnerText(stage: Schema<'TeamStageDto'>) {
  if (stage.noRunner) return 'No runner'
  if (stage.bibNumber === null) return 'No result yet'
  return `${stage.runner ?? 'Unknown runner'} (${stage.bibNumber})`
}

function timeText(stage: Schema<'TeamStageDto'>) {
  if (stage.noRunner || stage.bibNumber === null) return '—'
  if (stage.didNotFinish) return 'DNF'
  return stage.recordedTime ? formatDuration(stage.recordedTime) : 'No time'
}

function proposedText(r: Schema<'CorrectionResultDto'>) {
  const who = `${r.runner ?? 'bib'} (${r.bibNumber})`
  if (r.didNotFinish) return `${who}, didn’t finish`
  return r.time ? `${who}, ${formatDuration(r.time)}` : `${who}, no time`
}
