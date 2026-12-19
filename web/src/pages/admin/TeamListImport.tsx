import { useState, type ChangeEvent } from 'react'
import { Link } from 'react-router'
import type { Schema } from '../../api/client'
import { useImportTeamList, usePreviewTeamList } from '../../api/queries'
import { FormAlert, TextAreaField } from '../../components/Fields'
import { Loading } from '../../components/Status'
import { fieldErrors, formError } from '../../lib/forms'

type Preview = Schema<'TeamImportPreviewDto'>

const EXAMPLE = `Team,Category,Captain email
Hilltop Harriers,Open,captain@example.com
Riverside Runners,Women,
Ridgeway Rovers,Mixed,rovers@example.com`

const statusLabel: Record<Schema<'TeamImportStatus'>, string> = {
  New: 'New',
  Skipped: 'Already added',
  Error: 'Problem',
}

/**
 * Adds many teams, and their captains' accounts, from a CSV list: pasted, or read from a file. Like the results
 * import it's two steps: the API checks every row and shows what would happen, then the admin confirms.
 * No emails go out here; invites are sent from the Accounts page when the admin is ready.
 */
export function TeamListImport({ eventId }: { eventId: number }) {
  const previewList = usePreviewTeamList(eventId)
  const importList = useImportTeamList(eventId)
  const [text, setText] = useState('')
  const [preview, setPreview] = useState<Preview | null>(null)
  const [saved, setSaved] = useState<Schema<'TeamImportResultDto'> | null>(null)
  const busy = previewList.isPending || importList.isPending
  const errors = fieldErrors(previewList.error ?? importList.error)

  const check = (list: string) => {
    setSaved(null)
    importList.reset()
    previewList.mutate(list, { onSuccess: setPreview })
  }

  const fromFile = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    e.target.value = '' // so choosing the same file again (after fixing it) reads it again
    if (!file) return
    const contents = await file.text()
    setText(contents) // shown in the box, so it can be fixed there and checked again
    check(contents)
  }

  const save = () =>
    importList.mutate(text, {
      onSuccess: (result) => {
        setSaved(result)
        setPreview(null)
        setText('')
      },
    })

  return (
    <details className="panel">
      <summary>Add teams from a list</summary>
      <p className="small muted">
        One team per row: team name, category (Open, Women, Mixed, Veterans or Super Vets) and, if you have it, the captain's email. A
        header row is optional. Each new team gets the next free block of 15 race numbers. Teams already in the event are left as they are,
        so the same list can be added again after fixing problems.
      </p>
      <TextAreaField
        label="Teams"
        rows={8}
        value={text}
        placeholder={EXAMPLE}
        onChange={(e) => {
          setText(e.target.value)
          setPreview(null)
        }}
        error={errors.text}
        spellCheck={false}
        wrap="off"
      />
      <div className="toolbar">
        <button type="button" className="button" onClick={() => check(text)} disabled={busy || !text.trim()}>
          {previewList.isPending ? 'Checking…' : 'Check list'}
        </button>
        <label className={`button button--quiet${busy ? ' button--disabled' : ''}`}>
          Upload CSV file
          <input type="file" accept=".csv,text/csv" className="visually-hidden" onChange={fromFile} disabled={busy} />
        </label>
      </div>

      <FormAlert message={errors.text ? null : formError(previewList.error ?? importList.error)} />
      {previewList.isPending && <Loading label="Checking teams…" />}
      {saved && <SavedMessage saved={saved} />}

      {preview && <PreviewTable preview={preview} />}
      {preview && (
        <div className="form__actions">
          <button type="button" className="button" onClick={save} disabled={busy || preview.new === 0}>
            {importList.isPending
              ? 'Adding…'
              : preview.new === 0
                ? 'Nothing to add'
                : `Add ${preview.new} team${preview.new === 1 ? '' : 's'}`}
          </button>
          <button type="button" className="button button--quiet" onClick={() => setPreview(null)} disabled={busy}>
            Cancel
          </button>
          {preview.errors > 0 && <span className="small">Rows with problems are left out. Fix them and add the list again.</span>}
        </div>
      )}
    </details>
  )
}

function SavedMessage({ saved }: { saved: Schema<'TeamImportResultDto'> }) {
  return (
    <p className="alert alert--info" role="status">
      Added {saved.teamsAdded} team{saved.teamsAdded === 1 ? '' : 's'}
      {saved.captainsCreated > 0 && (
        <>
          {' '}
          and {saved.captainsCreated} captain account{saved.captainsCreated === 1 ? '' : 's'}. No emails have been sent yet: send the invites
          from <Link to="/admin/accounts">Accounts</Link> when you're ready
        </>
      )}
      .
    </p>
  )
}

function PreviewTable({ preview }: { preview: Preview }) {
  return (
    <>
      <p role="status">
        <strong>
          {preview.rows.length} row{preview.rows.length === 1 ? '' : 's'}:
        </strong>{' '}
        {preview.new} new team{preview.new === 1 ? '' : 's'}
        {preview.newCaptains > 0 && ` (${preview.newCaptains} new captain account${preview.newCaptains === 1 ? '' : 's'})`},{' '}
        {preview.skipped} already added
        {preview.errors > 0 && (
          <>
            , <strong className="text-danger">{preview.errors} with problems</strong>
          </>
        )}
        .
      </p>
      {preview.rows.length > 0 && (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col" className="num">
                  Row
                </th>
                <th scope="col">Team</th>
                <th scope="col">Category</th>
                <th scope="col" className="num">
                  Bibs
                </th>
                <th scope="col">Captain</th>
                <th scope="col">Status</th>
                <th scope="col">Notes</th>
              </tr>
            </thead>
            <tbody>
              {preview.rows.map((r) => (
                <tr key={r.line} className={r.status === 'Error' ? 'row--error' : undefined}>
                  <td className="num">{r.line}</td>
                  <td>{r.team || <span className="muted">—</span>}</td>
                  <td>{r.category}</td>
                  <td className="num">{r.firstBib !== null ? `${r.firstBib}–${r.lastBib}` : '—'}</td>
                  <td>{r.captainEmail || <span className="muted">—</span>}</td>
                  <td>
                    <span className={`badge badge--${r.status.toLowerCase()}`}>{statusLabel[r.status]}</span>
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
