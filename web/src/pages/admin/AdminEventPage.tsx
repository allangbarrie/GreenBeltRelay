import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import type { Schema } from '../../api/client'
import {
  useCopyStages,
  useDeleteEvent,
  useEvents,
  useResultsSheet,
  useSetPenalties,
  useSetResultsSheet,
  useStages,
  useUpdateEvent,
} from '../../api/queries'
import { FormAlert, SelectField, TextField } from '../../components/Fields'
import { ErrorMessage, Loading } from '../../components/Status'
import { fieldErrors, formError } from '../../lib/forms'
import { formatDuration } from '../../lib/time'

/** One event: its details, its results sheet and its stages. */
export function AdminEventPage() {
  const eventId = Number(useParams().eventId)
  const events = useEvents()
  const stages = useStages(eventId)

  if (events.isPending || stages.isPending) return <Loading />
  if (events.isError) return <ErrorMessage error={events.error} />
  if (stages.isError) return <ErrorMessage error={stages.error} />

  const event = events.data.find((e) => e.id === eventId)
  if (!event) return <p>That event doesn't exist. It may have been deleted.</p>

  return (
    <>
      <p className="breadcrumb">
        <Link to="/admin/events">Events and stages</Link>
      </p>
      <h1>{event.name}</h1>

      <EventForm key={event.id} event={event} />
      <ResultsSheetForm eventId={event.id} />
      <PenaltiesForm key={`penalties-${event.id}`} event={event} />

      <div className="section-heading">
        <h2>Stages ({stages.data.length})</h2>
        <Link className="button" to={`/admin/events/${event.id}/stages/new`}>
          Add stage
        </Link>
      </div>
      {stages.data.length === 0 ? (
        <CopyStagesForm eventId={event.id} otherEvents={events.data.filter((e) => e.id !== event.id)} />
      ) : (
        <StageTable eventId={event.id} stages={stages.data} />
      )}

      <DeleteEvent event={event} />
    </>
  )
}

function EventForm({ event }: { event: Schema<'EventDto'> }) {
  const save = useUpdateEvent(event.id)
  const [name, setName] = useState(event.name)
  const [year, setYear] = useState(event.year.toString())
  const [startDate, setStartDate] = useState(event.startDate)
  const errors = fieldErrors(save.error)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    save.mutate({ name: name.trim(), year: Number(year), startDate })
  }

  return (
    <details className="panel">
      <summary>Event details</summary>
      <form className="form form--grid" onSubmit={submit} noValidate>
        <FormAlert message={formError(save.error)} />
        <TextField label="Name" value={name} onChange={(e) => setName(e.target.value)} error={errors.name} maxLength={100} />
        <TextField label="Year" type="number" value={year} onChange={(e) => setYear(e.target.value)} error={errors.year} />
        <TextField
          label="First day"
          type="date"
          value={startDate}
          onChange={(e) => setStartDate(e.target.value)}
          error={errors.startDate}
        />
        <div className="form__actions">
          <button type="submit" className="button" disabled={save.isPending || !name.trim() || !startDate}>
            {save.isPending ? 'Saving…' : 'Save details'}
          </button>
          {save.isSuccess && <span role="status">Saved.</span>}
        </div>
      </form>
    </details>
  )
}

function ResultsSheetForm({ eventId }: { eventId: number }) {
  const sheet = useResultsSheet(eventId)
  if (sheet.isPending) return null
  if (sheet.isError) return <ErrorMessage error={sheet.error} />
  return <ResultsSheetFields eventId={eventId} sheet={sheet.data} />
}

function ResultsSheetFields({ eventId, sheet }: { eventId: number; sheet: Schema<'ResultsSheetDto'> }) {
  const save = useSetResultsSheet(eventId)
  const [url, setUrl] = useState(sheet.url ?? '')
  const errors = fieldErrors(save.error)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    save.mutate(url.trim() || null)
  }

  return (
    <details className="panel" open={!sheet.url}>
      <summary>Results sheet {sheet.url ? '(linked)' : '(not linked)'}</summary>
      <form className="form" onSubmit={submit} noValidate>
        {sheet.serviceAccountEmail ? (
          <p className="small">
            Share the Google Sheet with <strong>{sheet.serviceAccountEmail}</strong> (Viewer is enough), then paste its
            link here. Columns: stage, bib and time (h:mm:ss), with or without a header row.
          </p>
        ) : (
          <p className="alert alert--info">
            Importing from Google Sheets isn't set up on the server yet, so only CSV upload works. You can still save the
            link now.
          </p>
        )}
        <FormAlert message={formError(save.error)} />
        <TextField
          label="Google Sheet link"
          type="url"
          placeholder="https://docs.google.com/spreadsheets/d/…"
          value={url}
          onChange={(e) => setUrl(e.target.value)}
          error={errors.url}
        />
        <div className="form__actions">
          <button type="submit" className="button" disabled={save.isPending}>
            {save.isPending ? 'Saving…' : url.trim() ? 'Save link' : 'Remove link'}
          </button>
          {save.isSuccess && <span role="status">Saved.</span>}
        </div>
      </form>
    </details>
  )
}

/**
 * How far beyond the stage cutoff early starters, runners who didn't finish and teams with no runner count.
 * Counted times are worked out when results are read, so a change applies to every result at once.
 */
function PenaltiesForm({ event }: { event: Schema<'EventDto'> }) {
  const save = useSetPenalties(event.id)
  const [values, setValues] = useState({
    earlyStartSeconds: event.penalties.earlyStartSeconds.toString(),
    didNotFinishSeconds: event.penalties.didNotFinishSeconds.toString(),
    noRunnerSeconds: event.penalties.noRunnerSeconds.toString(),
  })
  const errors = fieldErrors(save.error)
  const valid = Object.values(values).every((v) => /^\d+$/.test(v.trim()) && Number(v) <= 3600)
  const { earlyStartSeconds: e, didNotFinishSeconds: d, noRunnerSeconds: n } = values
  const outOfOrder = valid && !(Number(e) < Number(d) && Number(d) < Number(n))

  const field = (name: keyof typeof values, label: string, hint: string) => (
    <TextField
      label={label}
      hint={hint}
      type="number"
      min={0}
      max={3600}
      inputMode="numeric"
      value={values[name]}
      onChange={(ev) => setValues({ ...values, [name]: ev.target.value })}
      error={errors[name]}
    />
  )

  const submit = (ev: FormEvent) => {
    ev.preventDefault()
    if (!valid) return
    save.mutate({ earlyStartSeconds: Number(e), didNotFinishSeconds: Number(d), noRunnerSeconds: Number(n) })
  }

  const { earlyStartSeconds, didNotFinishSeconds, noRunnerSeconds } = event.penalties
  return (
    <details className="panel">
      <summary>
        Penalties (+{earlyStartSeconds}s, +{didNotFinishSeconds}s, +{noRunnerSeconds}s)
      </summary>
      <form className="form form--grid" onSubmit={submit} noValidate>
        <p className="small">
          Seconds added to the stage cutoff. A runner who finishes over the cutoff counts as the cutoff itself. Changes
          apply to every result in {event.name} straight away.
        </p>
        <FormAlert message={formError(save.error)} />
        {field('earlyStartSeconds', 'Early starter', 'Whatever time they ran')}
        {field('didNotFinishSeconds', 'Did not finish', 'Started but didn’t finish')}
        {field('noRunnerSeconds', 'No runner', 'The team had nobody on the stage')}
        {outOfOrder && (
          <p className="alert alert--warn small">
            Usually each is bigger than the one before, so early starters place ahead of DNFs, and DNFs ahead of
            teams with no runner. You can still save these.
          </p>
        )}
        <div className="form__actions">
          <button type="submit" className="button" disabled={save.isPending || !valid}>
            {save.isPending ? 'Saving…' : 'Save penalties'}
          </button>
          {!valid && <span className="field__error">Each must be a whole number of seconds, 0 to 3600.</span>}
          {save.isSuccess && <span role="status">Saved.</span>}
        </div>
      </form>
    </details>
  )
}

function StageTable({ eventId, stages }: { eventId: number; stages: Schema<'StageDto'>[] }) {
  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr>
            <th scope="col" className="num">
              Stage
            </th>
            <th scope="col">Finish</th>
            <th scope="col">Day</th>
            <th scope="col" className="num">
              Cutoff
            </th>
            <th scope="col">Mountain</th>
            <th scope="col">
              <span className="visually-hidden">Actions</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {stages.map((s, i) => (
            // A line between Saturday's and Sunday's stages.
            <tr key={s.id} className={i > 0 && s.day !== stages[i - 1].day ? 'group-start' : undefined}>
              <td className="num">{s.number}</td>
              <td>{s.name}</td>
              <td>{s.day}</td>
              <td className="num">{formatDuration(s.cutoff)}</td>
              <td>{s.isMountainStage ? 'Yes' : ''}</td>
              <td className="actions">
                <Link to={`/admin/events/${eventId}/stages/${s.id}`}>
                  Edit<span className="visually-hidden"> stage {s.number}</span>
                </Link>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

function CopyStagesForm({ eventId, otherEvents }: { eventId: number; otherEvents: Schema<'EventDto'>[] }) {
  const copy = useCopyStages()
  const [source, setSource] = useState(otherEvents[0]?.id.toString() ?? '')

  if (otherEvents.length === 0) return <p>No stages yet. Add them one at a time.</p>

  const submit = (e: FormEvent) => {
    e.preventDefault()
    copy.mutate({ eventId, sourceEventId: Number(source) })
  }

  return (
    <form className="form form--grid panel" onSubmit={submit} noValidate>
      <p>No stages yet. Copy them from an earlier year and edit any that changed, or add them one at a time.</p>
      <FormAlert message={formError(copy.error)} />
      <SelectField label="Copy stages from" value={source} onChange={(e) => setSource(e.target.value)}>
        {otherEvents.map((ev) => (
          <option key={ev.id} value={ev.id}>
            {ev.name}
          </option>
        ))}
      </SelectField>
      <div className="form__actions">
        <button type="submit" className="button" disabled={copy.isPending}>
          {copy.isPending ? 'Copying…' : 'Copy stages'}
        </button>
      </div>
    </form>
  )
}

function DeleteEvent({ event }: { event: Schema<'EventDto'> }) {
  const navigate = useNavigate()
  const remove = useDeleteEvent()

  const confirmDelete = () => {
    const typed = window.prompt(
      `This deletes ${event.name} with all its stages, teams, runners and results. It can't be undone.\n\nType the year (${event.year}) to confirm.`,
    )
    if (typed?.trim() === event.year.toString()) {
      remove.mutate(event.id, { onSuccess: () => navigate('/admin/events') })
    }
  }

  return (
    <section className="danger-zone">
      <h2>Delete event</h2>
      <FormAlert message={formError(remove.error)} />
      <button type="button" className="button button--danger" onClick={confirmDelete} disabled={remove.isPending}>
        Delete {event.name}
      </button>
    </section>
  )
}
