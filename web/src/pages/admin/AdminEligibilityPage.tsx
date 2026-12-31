import { useState } from 'react'
import { Link } from 'react-router'
import type { Schema } from '../../api/client'
import { useCurrentEvent, useDecideEligibility, useEligibility, useTeams, type EligibilityDecision } from '../../api/queries'
import { FormAlert } from '../../components/Fields'
import { ErrorMessage, Loading } from '../../components/Status'
import { formError } from '../../lib/forms'

type TeamEligibility = Schema<'TeamEligibilityDto'>
type Decide = ReturnType<typeof useDecideEligibility>

/**
 * Teams' eligibility for the team results. A did-not-finish or a stage with no runner rules a team out on its own.
 * A substitution waits here for the organisers: allowed if a runner was injured, otherwise not eligible. They can
 * also rule out any team for another reason.
 */
export function AdminEligibilityPage() {
  const event = useCurrentEvent()
  const eligibility = useEligibility(event.data?.id)

  if (event.isPending) return <Loading />
  if (event.isError) return <ErrorMessage error={event.error} />
  if (!event.data) return <p>No event yet.</p>

  return (
    <>
      <h1>Eligibility</h1>
      <p className="lede">
        Every runner must complete one stage on Saturday and one on Sunday. A runner who didn&apos;t finish, or a stage
        with no runner, rules a team out automatically. Substitutions are allowed if a runner was injured, so they wait
        here for you to decide. Until you do, the team is shown as eligible. A team that&apos;s not eligible keeps its
        place, with its name in grey and your reason beside it.
      </p>
      {eligibility.isPending ? (
        <Loading />
      ) : eligibility.isError ? (
        <ErrorMessage error={eligibility.error} />
      ) : (
        <EligibilityLists eventId={event.data.id} teams={eligibility.data} />
      )}
    </>
  )
}

function EligibilityLists({ eventId, teams }: { eventId: number; teams: TeamEligibility[] }) {
  const decide = useDecideEligibility(eventId)
  const out = teams.filter((t) => t.notEligible !== null)
  const toDecide = teams.filter((t) => t.notEligible === null && t.toDecide.length > 0 && t.decision === 'None')
  const allowed = teams.filter((t) => t.notEligible === null && t.decision === 'Allowed')

  return (
    <>
      <FormAlert message={formError(decide.error)} />

      <h2>To decide</h2>
      {toDecide.length === 0 ? <p>No substitutions waiting.</p> : <TeamList teams={toDecide} decide={decide} />}

      <h2>Not eligible</h2>
      {out.length === 0 ? <p>None.</p> : <TeamList teams={out} decide={decide} />}

      <h2>Substitutions allowed</h2>
      {allowed.length === 0 ? <p>None.</p> : <TeamList teams={allowed} decide={decide} />}

      <h2>Rule out another team</h2>
      <RuleOut eventId={eventId} ruledOut={out.map((t) => t.teamId)} decide={decide} />
    </>
  )
}

function TeamList({ teams, decide }: { teams: TeamEligibility[]; decide: Decide }) {
  return (
    <ul className="correction-list">
      {teams.map((t) => (
        <TeamCard key={t.teamId} team={t} decide={decide} />
      ))}
    </ul>
  )
}

function TeamCard({ team: t, decide }: { team: TeamEligibility; decide: Decide }) {
  const [note, setNote] = useState('')
  const [missingReason, setMissingReason] = useState(false)
  const busy = decide.isPending && decide.variables?.teamId === t.teamId
  const send = (decision: EligibilityDecision) => decide.mutate({ teamId: t.teamId, decision, note: note.trim() || undefined })

  return (
    <li className="correction">
      <div className="correction__heading">
        <h3>
          <Link to={`/teams/${t.teamId}/results`}>{t.team}</Link>
        </h3>
        <span className="correction__meta">{t.category}</span>
      </div>

      {t.out && <p>{t.out}. To change this, correct the result.</p>}
      {t.toDecide.length > 0 && (
        <ul className="eligibility__substitutions">
          {t.toDecide.map((s) => (
            <li key={s}>{s}</li>
          ))}
        </ul>
      )}

      {/* A result already rules this team out, so its substitutions need no decision. (Correct the result, and it goes
          back to "To decide" if it has any.) */}
      {t.decision === 'None' ? (
        t.out === null &&
        t.toDecide.length > 0 && (
          <form
            className="correction__actions"
            onSubmit={(e) => {
              e.preventDefault()
              if (!note.trim()) {
                setMissingReason(true)
                return
              }
              send('NotEligible')
            }}
          >
            <label className="visually-hidden" htmlFor={`note-${t.teamId}`}>
              Reason for {t.team}
            </label>
            <input
              id={`note-${t.teamId}`}
              placeholder="Reason (shown publicly if not eligible)"
              value={note}
              onChange={(e) => {
                setNote(e.target.value)
                setMissingReason(false)
              }}
              maxLength={200}
              aria-invalid={missingReason || undefined}
              aria-describedby={missingReason ? `note-${t.teamId}-error` : undefined}
            />
            <button type="button" className="button" disabled={busy} onClick={() => send('Allowed')}>
              Allow (injury)<span className="visually-hidden"> {t.team}</span>
            </button>
            <button type="submit" className="button button--danger" disabled={busy}>
              Not eligible<span className="visually-hidden"> {t.team}</span>
            </button>
            {missingReason && (
              <span id={`note-${t.teamId}-error`} className="field__error">
                Give the reason: it&apos;s shown with the team&apos;s results.
              </span>
            )}
          </form>
        )
      ) : (
        <div className="correction__actions">
          <span className="correction__meta">
            {t.decision === 'Allowed' ? 'Allowed' : 'Ruled not eligible'}
            {t.note && `: ${t.note}`}
          </span>
          <button type="button" className="button button--quiet button--small" disabled={busy} onClick={() => send('None')}>
            Take back<span className="visually-hidden"> the decision on {t.team}</span>
          </button>
        </div>
      )}
    </li>
  )
}

/** Rules out a team for a reason the results don't show. */
function RuleOut({ eventId, ruledOut, decide }: { eventId: number; ruledOut: number[]; decide: Decide }) {
  const teams = useTeams(eventId)
  const [teamId, setTeamId] = useState('')
  const [note, setNote] = useState('')
  const choices = teams.data?.filter((t) => !ruledOut.includes(t.id)) ?? []

  return (
    <form
      className="correction__actions"
      onSubmit={(e) => {
        e.preventDefault()
        decide.mutate(
          { teamId: Number(teamId), decision: 'NotEligible', note: note.trim() },
          {
            onSuccess: () => {
              setTeamId('')
              setNote('')
            },
          },
        )
      }}
    >
      <label className="visually-hidden" htmlFor="rule-out-team">
        Team
      </label>
      <select id="rule-out-team" value={teamId} onChange={(e) => setTeamId(e.target.value)} required>
        <option value="">Choose a team</option>
        {choices.map((t) => (
          <option key={t.id} value={t.id}>
            {t.name}
          </option>
        ))}
      </select>
      <label className="visually-hidden" htmlFor="rule-out-note">
        Reason
      </label>
      <input
        id="rule-out-note"
        placeholder="Reason (shown publicly)"
        value={note}
        onChange={(e) => setNote(e.target.value)}
        maxLength={200}
        required
      />
      <button type="submit" className="button button--danger" disabled={decide.isPending}>
        Not eligible
      </button>
    </form>
  )
}
