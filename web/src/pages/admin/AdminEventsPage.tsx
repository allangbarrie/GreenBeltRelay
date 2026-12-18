import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import type { Schema } from '../../api/client'
import { useCopyStages, useCreateEvent, useEvents } from '../../api/queries'
import { FormAlert, SelectField, TextField } from '../../components/Fields'
import { ErrorMessage, Loading } from '../../components/Status'
import { formatShortDate } from '../../lib/dates'
import { fieldErrors, formError } from '../../lib/forms'

/** Every year's event, and setting up the next one. */
export function AdminEventsPage() {
  const events = useEvents()

  if (events.isPending) return <Loading />
  if (events.isError) return <ErrorMessage error={events.error} />

  return (
    <>
      <h1>Events and stages</h1>
      <p className="lede">The newest event is the one the public pages, teams and results import use.</p>

      <CreateEventForm events={events.data} />

      <h2>Events</h2>
      {events.data.length === 0 ? (
        <p>No events yet.</p>
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Year</th>
                <th scope="col">Name</th>
                <th scope="col">Starts</th>
                <th scope="col">
                  <span className="visually-hidden">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {events.data.map((ev) => (
                <tr key={ev.id}>
                  <td>{ev.year}</td>
                  <td>{ev.name}</td>
                  <td>{formatShortDate(ev.startDate)}</td>
                  <td className="actions">
                    <Link to={`/admin/events/${ev.id}`}>
                      Details and stages<span className="visually-hidden"> for {ev.name}</span>
                    </Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}

function CreateEventForm({ events }: { events: Schema<'EventDto'>[] }) {
  const navigate = useNavigate()
  const save = useCreateEvent()
  const copy = useCopyStages()
  const latest = events[0]
  // The year after the newest event (or this year, for the very first). A lazy initial value: worked out once,
  // when the form first appears, rather than on every render.
  const [year, setYear] = useState(() => ((latest?.year ?? new Date().getFullYear() - 1) + 1).toString())
  const [name, setName] = useState(`Green Belt Relay ${year}`)
  const [startDate, setStartDate] = useState('')
  // Usually the route is the same as last year: copy its stages unless told otherwise.
  const [copyFrom, setCopyFrom] = useState(latest?.id.toString() ?? '')
  const errors = fieldErrors(save.error)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    save.mutate(
      { name: name.trim(), year: Number(year), startDate },
      {
        // Two requests in a row: create the event, then copy stages into it using the id it was given.
        onSuccess: async (created) => {
          if (copyFrom) {
            await copy.mutateAsync({ eventId: created.id, sourceEventId: Number(copyFrom) }).catch(() => undefined)
          }
          navigate(`/admin/events/${created.id}`)
        },
      },
    )
  }

  return (
    <details className="panel">
      <summary>Add an event</summary>
      <form className="form form--grid" onSubmit={submit} noValidate>
        <FormAlert message={formError(save.error)} />
        <TextField label="Name" value={name} onChange={(e) => setName(e.target.value)} error={errors.name} maxLength={100} />
        <TextField
          label="Year"
          type="number"
          inputMode="numeric"
          value={year}
          onChange={(e) => setYear(e.target.value)}
          error={errors.year}
        />
        <TextField
          label="First day"
          type="date"
          value={startDate}
          onChange={(e) => setStartDate(e.target.value)}
          error={errors.startDate}
          hint="The Saturday"
        />
        <SelectField label="Stages" value={copyFrom} onChange={(e) => setCopyFrom(e.target.value)}>
          {events.map((ev) => (
            <option key={ev.id} value={ev.id}>
              Copy from {ev.name}
            </option>
          ))}
          <option value="">Start with no stages</option>
        </SelectField>
        <div className="form__actions">
          <button type="submit" className="button" disabled={save.isPending || copy.isPending || !name.trim() || !startDate}>
            {save.isPending || copy.isPending ? 'Adding…' : 'Add event'}
          </button>
        </div>
      </form>
    </details>
  )
}
