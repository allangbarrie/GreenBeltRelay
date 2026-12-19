import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import type { Schema } from '../../api/client'
import {
  useCreateTeam,
  useCurrentEvent,
  useDeleteTeam,
  useSetCaptain,
  useTeamCategories,
  useTeams,
  useUsers,
} from '../../api/queries'
import { FormAlert, SelectField, TextField } from '../../components/Fields'
import { ErrorMessage, Loading } from '../../components/Status'
import { fieldErrors, formError } from '../../lib/forms'
import { TeamListImport } from './TeamListImport'

const BIBS_PER_TEAM = 15

export function AdminTeamsPage() {
  const event = useCurrentEvent()
  const teams = useTeams(event.data?.id)
  const users = useUsers()
  const teamCategories = useTeamCategories()
  const setCaptain = useSetCaptain()
  const deleteTeam = useDeleteTeam()

  if (event.isError) return <ErrorMessage error={event.error} />
  if (teams.isError) return <ErrorMessage error={teams.error} />
  if (users.isError) return <ErrorMessage error={users.error} />
  if (teamCategories.isError) return <ErrorMessage error={teamCategories.error} />
  if (event.isPending || users.isPending || teamCategories.isPending) return <Loading />
  if (!event.data) return <p>Create an event first.</p>
  if (teams.isPending) return <Loading />

  // The public team list doesn't include captains (their emails are personal data), so work out each
  // team's captain from the admin-only account list instead.
  const captainOf = new Map<number, string>()
  for (const user of users.data) for (const team of user.teams) captainOf.set(team.id, user.id)
  const captains = users.data.filter((u) => u.roles.includes('Captain'))

  const nextBib = Math.max(0, ...teams.data.map((t) => t.lastBib ?? 0)) + 1

  const remove = (team: Schema<'TeamSummaryDto'>) => {
    if (window.confirm(`Delete ${team.name}, its ${team.runnerCount} runners and its bibs? This can't be undone.`)) {
      deleteTeam.mutate(team.id)
    }
  }

  return (
    <>
      <h1>Teams and captains</h1>
      <p className="lede">{event.data.name}</p>

      <CreateTeamForm eventId={event.data.id} teamCategories={teamCategories.data} suggestedFirstBib={nextBib} />
      <TeamListImport eventId={event.data.id} />

      <h2>Teams ({teams.data.length})</h2>
      <FormAlert message={formError(setCaptain.error ?? deleteTeam.error)} />
      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th scope="col">Team</th>
              <th scope="col">Category</th>
              <th scope="col" className="num">
                Bibs
              </th>
              <th scope="col" className="num">
                Runners
              </th>
              <th scope="col">Captain</th>
              <th scope="col">
                <span className="visually-hidden">Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {teams.data.map((team) => (
              <tr key={team.id}>
                <td>{team.name}</td>
                <td>{team.teamCategory}</td>
                <td className="num">{team.firstBib !== null ? `${team.firstBib}–${team.lastBib}` : '—'}</td>
                <td className="num">{team.runnerCount}</td>
                <td>
                  <select
                    aria-label={`Captain of ${team.name}`}
                    value={captainOf.get(team.id) ?? ''}
                    disabled={setCaptain.isPending}
                    onChange={(e) => setCaptain.mutate({ teamId: team.id, userId: e.target.value || null })}
                  >
                    <option value="">No captain</option>
                    {captains.map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.email}
                      </option>
                    ))}
                  </select>
                </td>
                <td className="actions">
                  <Link to={`/teams/${team.id}`} className="button button--quiet button--small">
                    Runners
                  </Link>
                  <button
                    type="button"
                    className="button button--quiet button--small button--danger-quiet"
                    onClick={() => remove(team)}
                    disabled={deleteTeam.isPending}
                  >
                    Delete<span className="visually-hidden"> {team.name}</span>
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {captains.length === 0 && (
        <p className="muted small">
          No captain accounts yet. Create them on the <Link to="/admin/accounts">Accounts</Link> page, or add them with a list of teams.
        </p>
      )}
    </>
  )
}

function CreateTeamForm({
  eventId,
  teamCategories,
  suggestedFirstBib,
}: {
  eventId: number
  teamCategories: Schema<'TeamCategoryDto'>[]
  suggestedFirstBib: number
}) {
  const create = useCreateTeam(eventId)
  const [name, setName] = useState('')
  const [teamCategoryId, setTeamCategoryId] = useState(teamCategories[0]?.id.toString() ?? '')
  // Empty means "use the suggestion", so the suggestion moves on after each team is added.
  const [firstBib, setFirstBib] = useState('')
  const [bibCount, setBibCount] = useState(BIBS_PER_TEAM.toString())
  const errors = fieldErrors(create.error)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    create.mutate(
      {
        name: name.trim(),
        teamCategoryId: Number(teamCategoryId),
        firstBib: Number(firstBib || suggestedFirstBib),
        bibCount: Number(bibCount),
      },
      {
        onSuccess: () => {
          setName('')
          setFirstBib('')
        },
      },
    )
  }

  return (
    <details className="panel">
      <summary>Add a team</summary>
      <form className="form form--grid" onSubmit={submit} noValidate>
        <FormAlert message={formError(create.error)} />
        <TextField label="Team name" value={name} onChange={(e) => setName(e.target.value)} error={errors.name} maxLength={60} />
        <SelectField
          label="Team category"
          value={teamCategoryId}
          onChange={(e) => setTeamCategoryId(e.target.value)}
          error={errors.teamCategoryId}
          hint={teamCategories.find((c) => c.id.toString() === teamCategoryId)?.rules}
        >
          {teamCategories.map((c) => (
            <option key={c.id} value={c.id}>
              {c.name}
            </option>
          ))}
        </SelectField>
        <TextField
          label="First bib"
          type="number"
          min={1}
          inputMode="numeric"
          placeholder={suggestedFirstBib.toString()}
          hint="Leave blank to continue after the last team"
          value={firstBib}
          onChange={(e) => setFirstBib(e.target.value)}
          error={errors.firstBib}
        />
        <TextField
          label="Number of bibs"
          type="number"
          min={1}
          max={50}
          inputMode="numeric"
          value={bibCount}
          onChange={(e) => setBibCount(e.target.value)}
          error={errors.bibCount}
        />
        <div className="form__actions">
          <button type="submit" className="button" disabled={create.isPending || !name.trim()}>
            {create.isPending ? 'Adding…' : 'Add team'}
          </button>
        </div>
      </form>
    </details>
  )
}
