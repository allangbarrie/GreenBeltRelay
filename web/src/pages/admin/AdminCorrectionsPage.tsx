import { useState } from 'react'
import { Link } from 'react-router'
import type { Schema } from '../../api/client'
import { useCurrentEvent, useEventCorrections, useReviewCorrection, type CorrectionStatus } from '../../api/queries'
import { FormAlert } from '../../components/Fields'
import { ErrorMessage, Loading } from '../../components/Status'
import { formError } from '../../lib/forms'
import { formatDuration } from '../../lib/time'

const VIEWS: { status: CorrectionStatus; label: string }[] = [
  { status: 'Pending', label: 'Waiting' },
  { status: 'Approved', label: 'Approved' },
  { status: 'Rejected', label: 'Not approved' },
]

/** Captains' corrections to their teams' results: approve one to change the result, or reject it with a reason. */
export function AdminCorrectionsPage() {
  const event = useCurrentEvent()
  const [status, setStatus] = useState<CorrectionStatus>('Pending')
  const corrections = useEventCorrections(event.data?.id, status)
  const review = useReviewCorrection()

  if (event.isPending) return <Loading />
  if (event.isError) return <ErrorMessage error={event.error} />
  if (!event.data) return <p>No event yet.</p>

  return (
    <>
      <h1>Corrections</h1>
      <p className="lede">
        {event.data.name}. Captains&apos; corrections to their own team&apos;s results. Nothing changes until you
        approve one. If the Google Sheet has the same mistake, fix it there too, or the next import will offer to put
        the old result back.
      </p>

      <div className="button-row" role="group" aria-label="Show">
        {VIEWS.map((v) => (
          <button
            key={v.status}
            type="button"
            className={v.status === status ? 'button button--small' : 'button button--quiet button--small'}
            aria-pressed={v.status === status}
            onClick={() => setStatus(v.status)}
          >
            {v.label}
          </button>
        ))}
      </div>

      <FormAlert message={formError(review.error)} />
      {corrections.isPending ? (
        <Loading />
      ) : corrections.isError ? (
        <ErrorMessage error={corrections.error} />
      ) : corrections.data.length === 0 ? (
        <p>{status === 'Pending' ? 'No corrections waiting.' : 'None yet.'}</p>
      ) : (
        <ul className="correction-list">
          {corrections.data.map((c) => (
            <CorrectionCard key={c.id} correction={c} review={review} />
          ))}
        </ul>
      )}
    </>
  )
}

function CorrectionCard({ correction: c, review }: { correction: Schema<'CorrectionDto'>; review: ReturnType<typeof useReviewCorrection> }) {
  const [rejecting, setRejecting] = useState(false)
  const [reason, setReason] = useState('')
  const busy = review.isPending && review.variables?.id === c.id

  return (
    <li className="correction">
      <div className="correction__heading">
        <h2>
          <Link to={`/teams/${c.teamId}/results`}>{c.team}</Link>, stage {c.stageNumber}: {c.stageName}
        </h2>
        <span className="correction__meta">
          From {c.requestedBy}, {when(c.requestedAt)}
        </span>
      </div>

      <dl className="correction__change">
        <div>
          <dt>{c.status === 'Pending' ? 'Now' : 'Result now'}</dt>
          <dd>{c.current ? resultText(c.current) : 'No result'}</dd>
        </div>
        <div>
          <dt>{c.status === 'Pending' ? 'Captain says' : 'Captain said'}</dt>
          <dd>
            <strong>{resultText(c.proposed)}</strong>
          </dd>
        </div>
      </dl>
      {c.note && <p className="correction__note">“{c.note}”</p>}

      {c.status === 'Pending' ? (
        rejecting ? (
          <form
            className="correction__actions"
            onSubmit={(e) => {
              e.preventDefault()
              review.mutate({ id: c.id, approve: false, reason: reason.trim() || undefined })
            }}
          >
            <label className="visually-hidden" htmlFor={`reason-${c.id}`}>
              Reason for the captain
            </label>
            <input
              id={`reason-${c.id}`}
              placeholder="Reason for the captain (optional)"
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              maxLength={500}
            />
            <button type="submit" className="button button--danger" disabled={busy}>
              Don&apos;t approve
            </button>
            <button type="button" className="button button--quiet" onClick={() => setRejecting(false)}>
              Cancel
            </button>
          </form>
        ) : (
          <div className="correction__actions">
            <button type="button" className="button" disabled={busy} onClick={() => review.mutate({ id: c.id, approve: true })}>
              Approve<span className="visually-hidden"> {c.team} stage {c.stageNumber}</span>
            </button>
            <button type="button" className="button button--quiet" disabled={busy} onClick={() => setRejecting(true)}>
              Don&apos;t approve<span className="visually-hidden"> {c.team} stage {c.stageNumber}</span>
            </button>
          </div>
        )
      ) : (
        <p className="correction__meta">
          {c.status === 'Approved' ? 'Approved' : 'Not approved'} by {c.reviewedBy}
          {c.reviewedAt && `, ${when(c.reviewedAt)}`}
          {c.reviewNote && `: ${c.reviewNote}`}
        </p>
      )}
    </li>
  )
}

function resultText(r: Schema<'CorrectionResultDto'>) {
  if (r.bibNumber === null) return 'No runner'
  const who = `${r.runner ?? 'No runner listed'} (bib ${r.bibNumber})`
  if (r.didNotFinish) return `${who}, didn’t finish`
  return r.time ? `${who}, ${formatDuration(r.time)}` : `${who}, no time`
}

const whenFormat = new Intl.DateTimeFormat('en-GB', { weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' })

function when(value: string) {
  return whenFormat.format(new Date(value))
}
