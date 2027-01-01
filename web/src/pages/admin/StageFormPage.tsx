import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import type { Schema } from '../../api/client'
import { useDeleteStage, useSaveStage, useStage, useStages } from '../../api/queries'
import { Checkbox, FormAlert, SelectField, TextField } from '../../components/Fields'
import { ErrorMessage, Loading } from '../../components/Status'
import { fieldErrors, formError } from '../../lib/forms'
import { formatDuration, toTimeSpan } from '../../lib/time'

const LAST_SATURDAY_STAGE = 11

/** Add a stage (/admin/events/:eventId/stages/new) or edit one (/admin/events/:eventId/stages/:stageId). */
export function StageFormPage() {
  const params = useParams()
  const eventId = Number(params.eventId)
  const stageId = params.stageId ? Number(params.stageId) : undefined
  const stage = useStage(stageId)
  const stages = useStages(eventId)

  if (stages.isPending || (stageId !== undefined && stage.isPending)) return <Loading />
  if (stages.isError) return <ErrorMessage error={stages.error} />
  if (stageId !== undefined && stage.isError) return <ErrorMessage error={stage.error} />

  const nextNumber = Math.max(0, ...stages.data.map((s) => s.number)) + 1
  return <StageForm key={stageId ?? 'new'} eventId={eventId} stage={stageId !== undefined ? stage.data : undefined} nextNumber={nextNumber} />
}

function StageForm({ eventId, stage, nextNumber }: { eventId: number; stage?: Schema<'StageDto'>; nextNumber: number }) {
  const navigate = useNavigate()
  const save = useSaveStage(eventId, stage?.id)
  const remove = useDeleteStage()
  const eventPage = `/admin/events/${eventId}`

  const [number, setNumber] = useState((stage?.number ?? nextNumber).toString())
  const [name, setName] = useState(stage?.name ?? '')
  const [day, setDay] = useState<Schema<'RaceDay'>>(stage?.day ?? (nextNumber > LAST_SATURDAY_STAGE ? 'Sunday' : 'Saturday'))
  const [cutoff, setCutoff] = useState(stage ? formatDuration(stage.cutoff) : '')
  const [isMountainStage, setIsMountainStage] = useState(stage?.isMountainStage ?? false)
  const [cutoffError, setCutoffError] = useState<string>()
  const errors = fieldErrors(save.error)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    // Checked here first so the admin gets a clear message; the API would only say the JSON was malformed.
    const cutoffValue = toTimeSpan(cutoff)
    setCutoffError(cutoffValue ? undefined : 'Enter the cutoff as h:mm:ss, e.g. 1:45:00.')
    if (!cutoffValue) return
    save.mutate(
      { number: Number(number), name: name.trim(), day, cutoff: cutoffValue, isMountainStage },
      { onSuccess: () => navigate(eventPage) },
    )
  }

  const confirmDelete = () => {
    if (stage && window.confirm(`Delete stage ${stage.number} (${stage.name}) and all its results? This can't be undone.`)) {
      remove.mutate(stage.id, { onSuccess: () => navigate(eventPage) })
    }
  }

  return (
    <div className="narrow">
      <p className="breadcrumb">
        <Link to={eventPage}>Event</Link>
      </p>
      <h1>{stage ? `Stage ${stage.number}` : 'Add a stage'}</h1>
      <form className="form" onSubmit={submit} noValidate>
        <FormAlert message={formError(save.error ?? remove.error)} />
        <TextField
          label="Stage number"
          type="number"
          min={1}
          max={50}
          inputMode="numeric"
          value={number}
          onChange={(e) => setNumber(e.target.value)}
          error={errors.number}
        />
        <TextField
          label="Start"
          hint="Where the stage starts, e.g. a village or landmark"
          value={name}
          onChange={(e) => setName(e.target.value)}
          error={errors.name}
          maxLength={100}
        />
        <SelectField label="Day" value={day} onChange={(e) => setDay(e.target.value as Schema<'RaceDay'>)} error={errors.day}>
          <option value="Saturday">Saturday</option>
          <option value="Sunday">Sunday</option>
        </SelectField>
        <TextField
          label="Cutoff"
          hint="h:mm:ss. Slower times count as the cutoff. Early starters, DNFs and no-runner entries count as the cutoff plus the event's penalties."
          placeholder="1:45:00"
          inputMode="numeric"
          value={cutoff}
          onChange={(e) => setCutoff(e.target.value)}
          error={cutoffError ?? errors.cutoff}
        />
        <Checkbox
          label="Mountain stage"
          hint="Counts towards the King and Queen of the Mountains"
          checked={isMountainStage}
          onChange={(e) => setIsMountainStage(e.target.checked)}
        />
        <div className="form__actions">
          <button type="submit" className="button" disabled={save.isPending || !name.trim()}>
            {save.isPending ? 'Saving…' : stage ? 'Save changes' : 'Add stage'}
          </button>
          <Link to={eventPage}>Cancel</Link>
          {stage && (
            <button type="button" className="button button--quiet button--danger-quiet" onClick={confirmDelete} disabled={remove.isPending}>
              Delete stage
            </button>
          )}
        </div>
      </form>
    </div>
  )
}
