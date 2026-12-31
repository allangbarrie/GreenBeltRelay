import { useState, type ChangeEvent } from 'react'
import { Link } from 'react-router'
import type { Schema } from '../../api/client'
import {
  useAddNoRunner,
  useCurrentEvent,
  useMissingResults,
  usePreviewCsv,
  usePreviewSheet,
  useResultsSheet,
  useSaveResults,
  useStages,
} from '../../api/queries'
import { Checkbox, FormAlert } from '../../components/Fields'
import { penaltiesOf, plusSeconds } from '../../lib/penalties'
import { ErrorMessage, Loading } from '../../components/Status'
import { formError } from '../../lib/forms'
import { formatDuration } from '../../lib/time'

type Preview = Schema<'ImportPreviewDto'>

/**
 * Race day: import results from the timekeepers' sheet, check the preview, save.
 * Importing is safe to repeat: results already saved show as unchanged, and corrected times replace old ones.
 */
export function AdminResultsPage() {
  const event = useCurrentEvent()
  const stages = useStages(event.data?.id)

  if (event.isError) return <ErrorMessage error={event.error} />
  if (event.isPending) return <Loading />
  if (!event.data) return <p>Create an event first.</p>
  if (stages.isError) return <ErrorMessage error={stages.error} />

  return (
    <>
      <h1>Results</h1>
      <p className="lede">{event.data.name}</p>

      <Import eventId={event.data.id} />
      <MissingOverview eventId={event.data.id} />

      <h2>Enter or correct results by stage</h2>
      {stages.isPending ? (
        <Loading />
      ) : (
        <ul className="stage-links">
          {stages.data.map((s) => (
            <li key={s.id}>
              <Link to={`/admin/results/${s.id}`}>
                {s.number}. {s.name}
              </Link>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}

function Import({ eventId }: { eventId: number }) {
  const sheet = useResultsSheet(eventId)
  const previewCsv = usePreviewCsv(eventId)
  const previewSheet = usePreviewSheet(eventId)
  const save = useSaveResults(eventId)
  const [preview, setPreview] = useState<Preview | null>(null)
  const [saved, setSaved] = useState<Schema<'SaveResultsDto'> | null>(null)

  const busy = previewCsv.isPending || previewSheet.isPending || save.isPending
  const showPreview = (result: Preview) => {
    setPreview(result)
    setSaved(null)
    save.reset()
  }

  const fromFile = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    e.target.value = '' // so choosing the same file again (after fixing it) reads it again
    if (!file) return
    // The browser reads the file and sends its text: the API checks it, so there's one set of rules for both sources.
    previewCsv.mutate(await file.text(), { onSuccess: showPreview })
  }

  const fromSheet = () => previewSheet.mutate(undefined, { onSuccess: showPreview })

  const toSave = preview?.rows.filter((r) => r.status === 'New' || r.status === 'Update') ?? []
  const saveAll = () =>
    save.mutate(
      toSave.map((r) => ({
        stageNumber: r.stageNumber!,
        bibNumber: r.bibNumber!,
        time: r.didNotFinish ? null : (r.recordedTime ?? null), // null: no time was taken
        didNotFinish: r.didNotFinish,
      })),
      {
        onSuccess: (result) => {
          setSaved(result)
          setPreview(null)
        },
      },
    )

  return (
    <section className="panel" aria-labelledby="import-heading">
      <h2 id="import-heading">Import results</h2>
      <p className="small muted">
        Columns: stage, bib, time (h:mm:ss; DNF for a runner who didn't finish; blank if no time was taken). A header row is optional; with one,
        the columns can be in any order.
      </p>
      <div className="toolbar">
        <label className={`button${busy ? ' button--disabled' : ''}`}>
          Upload CSV file
          <input type="file" accept=".csv,text/csv" className="visually-hidden" onChange={fromFile} disabled={busy} />
        </label>
        {sheet.data?.url ? (
          <button type="button" className="button" onClick={fromSheet} disabled={busy}>
            {previewSheet.isPending ? 'Reading sheet…' : 'Import from Google Sheet'}
          </button>
        ) : (
          <span className="small muted">
            To import from Google Sheets, add the sheet link on the <Link to={`/admin/events/${eventId}`}>event page</Link>.
          </span>
        )}
      </div>

      <FormAlert message={formError(previewCsv.error ?? previewSheet.error ?? save.error)} />
      {(previewCsv.isPending || previewSheet.isPending) && <Loading label="Checking results…" />}
      {saved && (
        <p className="alert alert--info" role="status">
          Saved: {saved.added} added, {saved.updated} updated
          {saved.unchanged > 0 && `, ${saved.unchanged} already up to date`}.
        </p>
      )}

      {preview && <PreviewTable preview={preview} />}
      {preview && preview.missing.length > 0 && (
        <MissingList
          heading="Still missing after this import"
          intro="Every team runs every stage. These teams would still have no result on the stages in this file:"
          missing={preview.missing}
        />
      )}

      {preview && (
        <div className="form__actions">
          <button type="button" className="button" onClick={saveAll} disabled={busy || toSave.length === 0}>
            {save.isPending ? 'Saving…' : toSave.length === 0 ? 'Nothing to save' : `Save ${toSave.length} result${toSave.length === 1 ? '' : 's'}`}
          </button>
          <button type="button" className="button button--quiet" onClick={() => setPreview(null)} disabled={busy}>
            Cancel
          </button>
          {preview.errors > 0 && (
            <span className="small">
              Rows with problems are not saved. Fix them in the sheet and import again; rows already saved won't be duplicated.
            </span>
          )}
        </div>
      )}
    </section>
  )
}

const statusLabel: Record<Schema<'ImportStatus'>, string> = {
  New: 'New',
  Update: 'Update',
  Unchanged: 'Unchanged',
  Error: 'Problem',
}

function PreviewTable({ preview }: { preview: Preview }) {
  const [showUnchanged, setShowUnchanged] = useState(false)
  const rows = showUnchanged ? preview.rows : preview.rows.filter((r) => r.status !== 'Unchanged')

  return (
    <>
      <p role="status">
        <strong>{preview.rows.length} rows:</strong> {preview.new} new, {preview.updates} to update, {preview.unchanged}{' '}
        unchanged
        {preview.errors > 0 && (
          <>
            , <strong className="text-danger">{preview.errors} with problems</strong>
          </>
        )}
        .
      </p>
      {preview.unchanged > 0 && (
        <Checkbox label="Show unchanged rows" checked={showUnchanged} onChange={(e) => setShowUnchanged(e.target.checked)} />
      )}
      {rows.length > 0 && (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col" className="num">
                  Row
                </th>
                <th scope="col" className="num">
                  Stage
                </th>
                <th scope="col" className="num">
                  Bib
                </th>
                <th scope="col">Runner</th>
                <th scope="col" className="num">
                  Time
                </th>
                <th scope="col">Status</th>
                <th scope="col">Notes</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((r) => (
                <tr key={r.line} className={r.status === 'Error' ? 'row--error' : undefined}>
                  <td className="num">{r.line}</td>
                  <td className="num">{r.stageNumber ?? r.stage}</td>
                  <td className="num">{r.bibNumber ?? r.bib}</td>
                  <td className="wrap">
                    {r.runner}
                    {r.team && <span className="muted small"> {r.team}</span>}
                  </td>
                  <td className="num">
                    {r.didNotFinish ? (
                      <abbr title="Did not finish">DNF</abbr>
                    ) : r.recordedTime ? (
                      formatDuration(r.recordedTime)
                    ) : r.status === 'Error' ? (
                      r.time
                    ) : (
                      <span className="muted">No time</span>
                    )}
                  </td>
                  <td>
                    <span className={`badge badge--${r.status.toLowerCase()}`}>{statusLabel[r.status]}</span>
                    {r.status === 'Update' && (
                      <span className="muted small"> was {r.currentDidNotFinish ? 'DNF' : r.currentTime ? formatDuration(r.currentTime) : 'no time'}</span>
                    )}
                  </td>
                  <td className="small wrap">{[r.error, ...r.notes].filter(Boolean).join(' ')}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}

/** Every team should have a result on every stage: which don't, on stages that have results so far. */
function MissingOverview({ eventId }: { eventId: number }) {
  const missing = useMissingResults(eventId)
  const plus = plusSeconds(penaltiesOf(useCurrentEvent().data).noRunnerSeconds)
  const addNoRunner = useAddNoRunner()
  if (missing.isPending) return null
  if (missing.isError) return <ErrorMessage error={missing.error} />

  const giveCutoff = (m: Schema<'MissingResultsDto'>) => {
    const who = m.teams.length === 1 ? m.teams[0] : `these ${m.teams.length} teams`
    if (window.confirm(`Stage ${m.stageNumber}: give ${who} a "no runner" entry, counted as the stage cutoff ${plus}?`)) {
      addNoRunner.mutate({ stageId: m.stageId })
    }
  }

  return (
    <section>
      <h2>Missing results</h2>
      {missing.data.length === 0 ? (
        <p>Every team has a result on every stage with results so far.</p>
      ) : (
        <>
          <FormAlert message={formError(addNoRunner.error)} />
          <MissingList
            intro={`Every team runs every stage. These teams have no result yet on a stage that has other results. If a team had no runner, mark it (it counts as the cutoff ${plus}); a real time added later replaces it.`}
            missing={missing.data}
            onGiveCutoff={addNoRunner.isPending ? undefined : giveCutoff}
          />
        </>
      )}
    </section>
  )
}

function MissingList({
  heading,
  intro,
  missing,
  onGiveCutoff,
}: {
  heading?: string
  intro: string
  missing: Schema<'MissingResultsDto'>[]
  onGiveCutoff?: (m: Schema<'MissingResultsDto'>) => void
}) {
  return (
    <div className="alert alert--warn">
      {heading && <h3>{heading}</h3>}
      <p className="small">{intro}</p>
      <ul className="missing-list">
        {missing.map((m) => (
          <li key={m.stageId}>
            <Link to={`/admin/results/${m.stageId}`}>
              Stage {m.stageNumber}, {m.stageName}
            </Link>
            : {m.teams.join(', ')}
            {onGiveCutoff && (
              <>
                {' '}
                <button type="button" className="button button--quiet button--small" onClick={() => onGiveCutoff(m)}>
                  Mark no runner<span className="visually-hidden"> on stage {m.stageNumber}</span>
                </button>
              </>
            )}
          </li>
        ))}
      </ul>
    </div>
  )
}
