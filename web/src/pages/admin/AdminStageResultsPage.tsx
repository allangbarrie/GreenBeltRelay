import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import type { Schema } from '../../api/client'
import {
  useAddNoRunner,
  useCurrentEvent,
  useDeleteTeamResult,
  useSetResult,
  useStage,
  useStageResults,
  useTeams,
} from '../../api/queries'
import { Checkbox, FormAlert, TextField } from '../../components/Fields'
import { ErrorMessage, Loading } from '../../components/Status'
import { fieldErrors, formError } from '../../lib/forms'
import { penaltiesOf, plusSeconds } from '../../lib/penalties'
import { formatDuration, toTimeSpan } from '../../lib/time'

const TIME_HINT = 'h:mm:ss, e.g. 1:02:44'

/** One stage's results, for adding a missing time or correcting a wrong one by hand. */
export function AdminStageResultsPage() {
  const stageId = Number(useParams().stageId)
  const stage = useStage(stageId)
  const results = useStageResults(stageId)

  if (stage.isPending || results.isPending) return <Loading />
  if (stage.isError) return <ErrorMessage error={stage.error} />
  if (results.isError) return <ErrorMessage error={results.error} />

  return (
    <>
      <p className="breadcrumb">
        <Link to="/admin/results">Results</Link>
      </p>
      <h1>
        Stage {stage.data.number}: {stage.data.name}
      </h1>
      <p className="lede">
        {stage.data.day}, cutoff {formatDuration(stage.data.cutoff)}. <Link to={`/stages/${stageId}`}>Public results page</Link>
      </p>

      <AddResultForm stageId={stageId} />
      <TeamsWithoutResult stageId={stageId} cutoff={stage.data.cutoff} rows={results.data.rows} />

      <h2>Results ({results.data.rows.length})</h2>
      {results.data.rows.length === 0 ? <p>No results yet.</p> : <ResultTable stageId={stageId} rows={results.data.rows} />}
    </>
  )
}

function AddResultForm({ stageId }: { stageId: number }) {
  const setResult = useSetResult(stageId)
  const penalties = penaltiesOf(useCurrentEvent().data)
  const [bib, setBib] = useState('')
  const [time, setTime] = useState('')
  const [didNotFinish, setDidNotFinish] = useState(false)
  const [timeError, setTimeError] = useState<string>()
  const errors = fieldErrors(setResult.error)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    // A blank time is allowed: the runner finished after the timekeepers left, and counts as the cutoff.
    const blank = time.trim() === ''
    const value = didNotFinish || blank ? null : toTimeSpan(time)
    const ok = didNotFinish || blank || value !== null
    setTimeError(ok ? undefined : `Enter the time as ${TIME_HINT}, or leave it blank if no time was taken.`)
    if (!ok) return
    setResult.mutate(
      { bibNumber: Number(bib), time: value, didNotFinish },
      {
        onSuccess: () => {
          setBib('')
          setTime('')
          setDidNotFinish(false)
        },
      },
    )
  }

  return (
    <form className="form form--grid panel" onSubmit={submit} noValidate>
      <h2 className="form__title">Add or replace a result</h2>
      <FormAlert message={formError(setResult.error)} />
      <TextField
        label="Bib"
        type="number"
        min={1}
        inputMode="numeric"
        value={bib}
        onChange={(e) => setBib(e.target.value)}
        error={errors.bibNumber}
      />
      <TextField
        label="Time"
        hint={`${TIME_HINT}. Leave blank if no time was taken: it counts as the cutoff, and can be added later.`}
        inputMode="numeric"
        value={didNotFinish ? '' : time}
        onChange={(e) => setTime(e.target.value)}
        error={timeError ?? errors.time}
        disabled={didNotFinish}
      />
      <Checkbox
        label="Did not finish"
        hint={`Counts as the stage cutoff ${plusSeconds(penalties.didNotFinishSeconds)}`}
        checked={didNotFinish}
        onChange={(e) => setDidNotFinish(e.target.checked)}
      />
      <div className="form__actions">
        <button type="submit" className="button" disabled={setResult.isPending || !bib}>
          {setResult.isPending ? 'Saving…' : 'Save result'}
        </button>
        {setResult.isSuccess && <span role="status">Saved.</span>}
      </div>
    </form>
  )
}

function ResultTable({ stageId, rows }: { stageId: number; rows: Schema<'StageResultRowDto'>[] }) {
  const remove = useDeleteTeamResult(stageId)
  const [editing, setEditing] = useState<number | null>(null)

  const confirmRemove = (row: Schema<'StageResultRowDto'>) => {
    const what = row.noRunner
      ? `${row.team}'s "no runner" entry`
      : `bib ${row.bibNumber}'s result (${row.runner}, ${row.didNotFinish ? 'DNF' : row.recordedTime ? formatDuration(row.recordedTime) : 'no time'})`
    if (window.confirm(`Remove ${what}?`)) {
      remove.mutate(row.teamId)
    }
  }

  return (
    <>
      <FormAlert message={formError(remove.error)} />
      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th scope="col" className="num">
                Pos
              </th>
              <th scope="col" className="num">
                Bib
              </th>
              <th scope="col">Runner</th>
              <th scope="col">Team</th>
              <th scope="col" className="num">
                Recorded
              </th>
              <th scope="col">
                <span className="visually-hidden">Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.teamId}>
                <td className="num">{row.position}</td>
                <td className="num">{row.bibNumber ?? '—'}</td>
                <td className={`wrap${row.noRunner ? ' muted' : ''}`}>{row.runner}</td>
                <td className="wrap">{row.team}</td>
                {editing === row.teamId && row.bibNumber !== null ? (
                  <EditTimeCells stageId={stageId} row={row} bibNumber={row.bibNumber} onDone={() => setEditing(null)} />
                ) : (
                  <>
                    <td className="num">
                      {row.didNotFinish ? (
                        <span className="badge badge--warn">DNF</span>
                      ) : row.recordedTime ? (
                        formatDuration(row.recordedTime)
                      ) : (
                        !row.noRunner && <span className="muted">No time</span>
                      )}
                      {row.earlyStart && <span className="badge badge--warn">Early start</span>}
                      {row.cutoffApplied && <span className="badge badge--warn">Cutoff</span>}
                      {row.noRunner && <span className="badge badge--warn">No runner</span>}
                    </td>
                    <td className="actions">
                      {!row.noRunner && (
                        <button type="button" className="button button--quiet button--small" onClick={() => setEditing(row.teamId)}>
                          Edit<span className="visually-hidden"> bib {row.bibNumber}</span>
                        </button>
                      )}
                      <button
                        type="button"
                        className="button button--quiet button--small button--danger-quiet"
                        onClick={() => confirmRemove(row)}
                        disabled={remove.isPending}
                      >
                        Remove<span className="visually-hidden"> {row.team}'s entry</span>
                      </button>
                    </td>
                  </>
                )}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}

function EditTimeCells({
  stageId,
  row,
  bibNumber,
  onDone,
}: {
  stageId: number
  row: Schema<'StageResultRowDto'>
  bibNumber: number
  onDone: () => void
}) {
  const setResult = useSetResult(stageId)
  const [time, setTime] = useState(row.didNotFinish ? '' : formatDuration(row.recordedTime))
  const [didNotFinish, setDidNotFinish] = useState(row.didNotFinish)
  const blank = time.trim() === '' // no time taken: counts as the cutoff
  const value = blank ? null : toTimeSpan(time)
  const valid = didNotFinish || blank || value !== null

  const submit = (e: FormEvent) => {
    e.preventDefault()
    if (valid) setResult.mutate({ bibNumber, time: didNotFinish ? null : value, didNotFinish }, { onSuccess: onDone })
  }

  // Two cells, as the row being replaced has; the form attribute links the button and input outside a <form>
  // element, which can't sit directly inside a table row.
  const formId = `edit-result-${bibNumber}`
  return (
    <>
      <td className="num">
        <form id={formId} onSubmit={submit} />
        <input
          form={formId}
          className="input--time"
          aria-label={`Time for bib ${bibNumber} (blank if no time was taken)`}
          aria-invalid={!valid || undefined}
          inputMode="numeric"
          value={didNotFinish ? '' : time}
          disabled={didNotFinish}
          onChange={(e) => setTime(e.target.value)}
          onKeyDown={(e) => e.key === 'Escape' && onDone()}
          autoFocus
        />{' '}
        <label className="small">
          <input form={formId} type="checkbox" checked={didNotFinish} onChange={(e) => setDidNotFinish(e.target.checked)} /> DNF
        </label>
        {setResult.isError && <span className="field__error">{formError(setResult.error)}</span>}
      </td>
      <td className="actions">
        <button type="submit" form={formId} className="button button--small" disabled={!valid || setResult.isPending}>
          Save
        </button>
        <button type="button" className="button button--quiet button--small" onClick={onDone}>
          Cancel
        </button>
      </td>
    </>
  )
}

/**
 * Every team runs every stage. Teams with no entry on this stage can be given a "no runner" entry, which counts as
 * the cutoff plus the event's no-runner penalty. If their runner's time turns up later, entering or importing it replaces the entry.
 */
function TeamsWithoutResult({ stageId, cutoff, rows }: { stageId: number; cutoff: string; rows: Schema<'StageResultRowDto'>[] }) {
  const event = useCurrentEvent()
  const teams = useTeams(event.data?.id)
  const addNoRunner = useAddNoRunner()
  const plus = plusSeconds(penaltiesOf(event.data).noRunnerSeconds)

  if (!teams.data) return null
  const withEntry = new Set(rows.map((r) => r.teamId))
  const without = teams.data.filter((t) => !withEntry.has(t.id))
  if (without.length === 0) return null

  const give = (teamIds: number[], names: string) => {
    if (window.confirm(`Give ${names} a "no runner" entry, counted as the cutoff ${plus} (${formatDuration(cutoff)} ${plus})?`)) {
      addNoRunner.mutate({ stageId, teamIds })
    }
  }

  return (
    <section className="alert alert--warn" aria-labelledby="no-result-heading">
      <h3 id="no-result-heading">No result yet ({without.length})</h3>
      <p className="small">
        If a team had no runner on this stage, mark it: it counts as the cutoff {plus}. A real time entered or imported later replaces it.
      </p>
      <FormAlert message={formError(addNoRunner.error)} />
      <ul className="missing-list">
        {without.map((t) => (
          <li key={t.id}>
            {t.name}{' '}
            <button type="button" className="button button--quiet button--small" onClick={() => give([t.id], t.name)} disabled={addNoRunner.isPending}>
              Mark no runner<span className="visually-hidden"> to {t.name}</span>
            </button>
          </li>
        ))}
      </ul>
      {without.length > 1 && (
        <button
          type="button"
          className="button button--quiet"
          onClick={() => give(without.map((t) => t.id), `all ${without.length} teams`)}
          disabled={addNoRunner.isPending}
        >
          Mark all {without.length} as no runner
        </button>
      )}
    </section>
  )
}
