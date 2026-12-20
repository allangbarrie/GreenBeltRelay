import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import type { Schema } from '../api/client'
import { useSendCorrection, useTeam, useTeamCorrections, useTeamResults, useWithdrawCorrection } from '../api/queries'
import { Checkbox, FormAlert, SelectField, TextAreaField, TextField } from '../components/Fields'
import { ErrorMessage, Loading } from '../components/Status'
import { fieldErrors, formError } from '../lib/forms'
import { formatDuration, toTimeSpan } from '../lib/time'

/**
 * A captain corrects their team's result on one stage (/teams/:teamId/stages/:stageId/correction): who ran it and
 * their time. It goes to the organisers, and changes nothing until one of them approves it.
 */
export function CorrectionPage() {
  const params = useParams()
  const teamId = Number(params.teamId)
  const stageId = Number(params.stageId)
  const team = useTeam(teamId)
  const results = useTeamResults(teamId)
  const corrections = useTeamCorrections(teamId)

  if (team.isPending || results.isPending || corrections.isPending) return <Loading />
  if (team.isError) return <ErrorMessage error={team.error} />
  if (results.isError) return <ErrorMessage error={results.error} />
  if (corrections.isError) return <ErrorMessage error={corrections.error} />

  const stage = results.data.stages.find((s) => s.stageId === stageId)
  if (!stage) return <ErrorMessage error={new Error('Stage not found')} />
  const pending = corrections.data.find((c) => c.stageId === stageId && c.status === 'Pending')

  // The form is a separate component so its state starts from the loaded data, with no effect needed to copy it in.
  return <CorrectionForm team={team.data} stage={stage} pending={pending} />
}

interface CorrectionFormProps {
  team: Schema<'TeamDetailDto'>
  stage: Schema<'TeamStageDto'>
  pending?: Schema<'CorrectionDto'>
}

function CorrectionForm({ team, stage, pending }: CorrectionFormProps) {
  const navigate = useNavigate()
  const send = useSendCorrection(team.id, stage.stageId)
  const withdraw = useWithdrawCorrection(team.id, stage.stageId)
  const teamPage = `/teams/${team.id}`

  // Starts from the correction already waiting, if there is one, otherwise from the result as it stands.
  const start = pending?.proposed ?? {
    bibNumber: stage.bibNumber,
    time: stage.recordedTime,
    didNotFinish: stage.didNotFinish,
  }
  const [bibNumber, setBibNumber] = useState(start.bibNumber?.toString() ?? '')
  const [time, setTime] = useState(formatDuration(start.time))
  const [didNotFinish, setDidNotFinish] = useState(start.didNotFinish)
  const [note, setNote] = useState(pending?.note ?? '')
  const [timeError, setTimeError] = useState<string>()

  // Every bib of the team, named by its runner where one is listed.
  const runnerByBib = new Map(team.runners.filter((r) => r.bibNumber !== null).map((r) => [r.bibNumber!, r]))
  const errors = fieldErrors(send.error)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    const blank = time.trim() === ''
    const value = didNotFinish || blank ? null : toTimeSpan(time)
    if (!didNotFinish && !blank && value === null) {
      setTimeError('Enter the time as h:mm:ss, for example 0:42:15, or leave it blank if you don’t know it.')
      return
    }
    setTimeError(undefined)
    send.mutate(
      { bibNumber: Number(bibNumber), time: value, didNotFinish, note: note.trim() || null },
      { onSuccess: () => navigate(teamPage) },
    )
  }

  const withdrawIt = () => {
    if (window.confirm('Withdraw this correction? The result stays as it is.')) {
      withdraw.mutate(undefined, { onSuccess: () => navigate(teamPage) })
    }
  }

  return (
    <div className="narrow">
      <p className="breadcrumb">
        <Link to={teamPage}>{team.name}</Link>
      </p>
      <h1>
        Correct stage {stage.stageNumber}: {stage.stageName}
      </h1>
      <p className="lede">
        The organisers check every correction before it changes the results. Until then, the results show what they
        show now.
      </p>

      <div className="note">
        <p>
          <strong>Result now:</strong> {describe(stage)}
        </p>
        {pending && (
          <p>
            <strong>Waiting for approval:</strong> your correction sent {sentAt(pending.requestedAt)}. Sending this form
            again replaces it.
          </p>
        )}
      </div>

      <form className="form" onSubmit={submit} noValidate>
        <FormAlert message={formError(send.error) ?? formError(withdraw.error)} />
        <SelectField
          label="Who ran it"
          value={bibNumber}
          onChange={(e) => setBibNumber(e.target.value)}
          error={errors.bibNumber}
          required
        >
          <option value="" disabled>
            Choose a runner
          </option>
          {team.bibs.map((b) => {
            const runner = runnerByBib.get(b.number)
            return (
              <option key={b.id} value={b.number}>
                {runner ? `${runner.firstName} ${runner.lastName} (bib ${b.number})` : `Bib ${b.number} (no runner listed)`}
              </option>
            )
          })}
        </SelectField>
        <TextField
          label="Time"
          hint="h:mm:ss, for example 0:42:15. Leave it blank if you don’t know it."
          value={didNotFinish ? '' : time}
          onChange={(e) => setTime(e.target.value)}
          error={timeError ?? errors.time}
          disabled={didNotFinish}
          inputMode="numeric"
          autoComplete="off"
          className="input--time"
        />
        <Checkbox
          label="Didn’t finish"
          hint="Started but didn't finish the stage."
          checked={didNotFinish}
          onChange={(e) => setDidNotFinish(e.target.checked)}
        />
        <TextAreaField
          label="Note for the organisers (optional)"
          hint="Anything that helps them check it, for example “Sam’s watch says 42:15”."
          value={note}
          onChange={(e) => setNote(e.target.value)}
          error={errors.note}
          maxLength={500}
          rows={3}
          className="textarea--prose"
        />
        <div className="form__actions">
          <button type="submit" className="button" disabled={send.isPending}>
            {pending ? 'Update correction' : 'Send correction'}
          </button>
          {pending && (
            <button type="button" className="button button--quiet button--danger-quiet" onClick={withdrawIt} disabled={withdraw.isPending}>
              Withdraw it
            </button>
          )}
          <Link to={teamPage} className="button button--quiet">
            Cancel
          </Link>
        </div>
      </form>
    </div>
  )
}

/** "Sam Jones (bib 17), 0:42:15", for the result as it stands. */
function describe(stage: Schema<'TeamStageDto'>) {
  if (!stage.hasResults || (stage.bibNumber === null && !stage.noRunner)) return 'no result yet.'
  if (stage.noRunner) return 'no runner.'
  const who = `${stage.runner ?? 'Unknown runner'} (bib ${stage.bibNumber})`
  if (stage.didNotFinish) return `${who}, didn’t finish.`
  return stage.recordedTime ? `${who}, ${formatDuration(stage.recordedTime)}.` : `${who}, no time taken.`
}

const sentFormat = new Intl.DateTimeFormat('en-GB', { weekday: 'short', hour: '2-digit', minute: '2-digit' })

function sentAt(value: string) {
  return sentFormat.format(new Date(value))
}
