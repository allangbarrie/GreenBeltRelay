import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import type { Schema } from '../../api/client'
import { useCategories, useCurrentEvent, useRecordBreakers, useRecords, useSetRecord, useStages } from '../../api/queries'
import { FormAlert, SelectField, TextField } from '../../components/Fields'
import { ErrorMessage, Loading } from '../../components/Status'
import { fieldErrors, formError } from '../../lib/forms'
import { formatDuration, toTimeSpan } from '../../lib/time'

/** Check this year's record-breaking results, accept them, and edit records by hand. */
export function AdminRecordsPage() {
  const event = useCurrentEvent()

  if (event.isError) return <ErrorMessage error={event.error} />
  if (event.isPending) return <Loading />
  if (!event.data) return <p>Create an event first.</p>

  return (
    <>
      <h1>Records</h1>
      <p className="lede">
        {event.data.name}. <Link to="/records">Records by stage</Link>
      </p>
      <RecordBreakers event={event.data} />
      <SetRecordForm eventId={event.data.id} />
    </>
  )
}

function RecordBreakers({ event }: { event: Schema<'EventDto'> }) {
  const breakers = useRecordBreakers(event.id)
  const setRecord = useSetRecord()

  if (breakers.isPending) return <Loading />
  if (breakers.isError) return <ErrorMessage error={breakers.error} />

  const accept = (b: Schema<'RecordBreakerDto'>) => {
    if (window.confirm(`Make ${b.runner}'s ${formatDuration(b.time)} the ${b.category} record for stage ${b.stageNumber}?`)) {
      setRecord.mutate({ stageNumber: b.stageNumber, categoryId: b.categoryId, time: b.time, holder: b.runner, year: event.year })
    }
  }

  return (
    <section>
      <h2>Records broken this year ({breakers.data.length})</h2>
      <p className="small muted">
        Results faster than the course record for their stage and category, fastest per category only. Early starters
        are left out because they time themselves. Check each one before accepting it.
      </p>
      <FormAlert message={formError(setRecord.error)} />
      {breakers.data.length === 0 ? (
        <p>None so far.</p>
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col" className="num">
                  Stage
                </th>
                <th scope="col">Category</th>
                <th scope="col">Runner</th>
                <th scope="col" className="num">
                  Time
                </th>
                <th scope="col" className="num">
                  Record
                </th>
                <th scope="col">Set by</th>
                <th scope="col">
                  <span className="visually-hidden">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {breakers.data.map((b) => (
                <tr key={`${b.stageNumber}-${b.categoryId}`}>
                  <td className="num">
                    <abbr title={b.stageName}>{b.stageNumber}</abbr>
                  </td>
                  <td>{b.category}</td>
                  <td className="wrap">
                    {b.runner} <span className="muted small">#{b.bibNumber}, {b.team}</span>
                  </td>
                  <td className="num">
                    <strong>{formatDuration(b.time)}</strong>
                    {b.beatsOverall && (
                      <span className="badge badge--new" title="Also faster than every record on this stage for the same sex">
                        Overall
                      </span>
                    )}
                  </td>
                  <td className="num muted">{formatDuration(b.recordTime)}</td>
                  <td className="wrap muted small">{[b.recordHolder, b.recordYear].filter(Boolean).join(', ')}</td>
                  <td className="actions">
                    <button type="button" className="button button--quiet button--small" onClick={() => accept(b)} disabled={setRecord.isPending}>
                      Accept<span className="visually-hidden"> {b.runner} on stage {b.stageNumber}</span>
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

function SetRecordForm({ eventId }: { eventId: number }) {
  const stages = useStages(eventId)
  const categories = useCategories()
  const records = useRecords()
  const setRecord = useSetRecord()
  const [stageNumber, setStageNumber] = useState('1')
  const [categoryId, setCategoryId] = useState('1')
  const [time, setTime] = useState('')
  const [holder, setHolder] = useState('')
  const [year, setYear] = useState('')
  const [timeError, setTimeError] = useState<string>()
  const errors = fieldErrors(setRecord.error)

  const current = records.data?.find((r) => r.stageNumber === Number(stageNumber) && r.categoryId === Number(categoryId))

  const submit = (e: FormEvent) => {
    e.preventDefault()
    const value = toTimeSpan(time)
    setTimeError(value ? undefined : 'Enter the time as h:mm:ss, e.g. 0:48:10.')
    if (!value) return
    setRecord.mutate(
      {
        stageNumber: Number(stageNumber),
        categoryId: Number(categoryId),
        time: value,
        holder: holder.trim() || null,
        year: year ? Number(year) : null,
      },
      {
        onSuccess: () => {
          setTime('')
          setHolder('')
          setYear('')
        },
      },
    )
  }

  return (
    <details className="panel">
      <summary>Set a record by hand</summary>
      <form className="form form--grid" onSubmit={submit} noValidate>
        <FormAlert message={formError(setRecord.error)} />
        <SelectField label="Stage" value={stageNumber} onChange={(e) => setStageNumber(e.target.value)}>
          {stages.data?.map((s) => (
            <option key={s.number} value={s.number}>
              {s.number}. {s.name}
            </option>
          ))}
        </SelectField>
        <SelectField label="Category" value={categoryId} onChange={(e) => setCategoryId(e.target.value)}>
          {categories.data?.map((c) => (
            <option key={c.id} value={c.id}>
              {c.name}
            </option>
          ))}
        </SelectField>
        <p className="small muted form__note">
          {current
            ? `Current record: ${formatDuration(current.time)}${current.holder ? `, ${current.holder}` : ''}${current.year ? ` (${current.year})` : ''}.`
            : 'No record yet for this stage and category.'}
        </p>
        <TextField
          label="Time"
          hint="h:mm:ss"
          inputMode="numeric"
          value={time}
          onChange={(e) => setTime(e.target.value)}
          error={timeError ?? errors.time}
        />
        <TextField label="Holder" value={holder} onChange={(e) => setHolder(e.target.value)} error={errors.holder} maxLength={100} />
        <TextField label="Year" type="number" inputMode="numeric" value={year} onChange={(e) => setYear(e.target.value)} error={errors.year} />
        <div className="form__actions">
          <button type="submit" className="button" disabled={setRecord.isPending || !time}>
            {setRecord.isPending ? 'Saving…' : current ? 'Replace record' : 'Save record'}
          </button>
          {setRecord.isSuccess && <span role="status">Saved.</span>}
        </div>
      </form>
    </details>
  )
}
