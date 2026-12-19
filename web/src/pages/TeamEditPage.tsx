import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import type { Schema } from '../api/client'
import { useTeam, useTeamCategories, useUpdateTeam } from '../api/queries'
import { FormAlert, SelectField, TextField } from '../components/Fields'
import { ErrorMessage, Loading } from '../components/Status'
import { fieldErrors, formError } from '../lib/forms'

/** Rename a team or change its category. Open to the team's captain and administrators. */
export function TeamEditPage() {
  const teamId = Number(useParams().teamId)
  const team = useTeam(teamId)
  const teamCategories = useTeamCategories()

  if (team.isPending || teamCategories.isPending) return <Loading />
  if (team.isError) return <ErrorMessage error={team.error} />
  if (teamCategories.isError) return <ErrorMessage error={teamCategories.error} />

  return <TeamForm team={team.data} teamCategories={teamCategories.data} />
}

function TeamForm({ team, teamCategories }: { team: Schema<'TeamDetailDto'>; teamCategories: Schema<'TeamCategoryDto'>[] }) {
  const navigate = useNavigate()
  const update = useUpdateTeam(team.id)
  const [name, setName] = useState(team.name)
  const [teamCategoryId, setTeamCategoryId] = useState(team.teamCategoryId.toString())
  const errors = fieldErrors(update.error)
  const teamPage = `/teams/${team.id}`

  const submit = (e: FormEvent) => {
    e.preventDefault()
    update.mutate({ name: name.trim(), teamCategoryId: Number(teamCategoryId) }, { onSuccess: () => navigate(teamPage) })
  }

  return (
    <div className="narrow">
      <p className="breadcrumb">
        <Link to={teamPage}>{team.name}</Link>
      </p>
      <h1>Edit team</h1>
      <form className="form" onSubmit={submit} noValidate>
        <FormAlert message={formError(update.error)} />
        <TextField
          label="Team name"
          value={name}
          onChange={(e) => setName(e.target.value)}
          error={errors.name}
          required
          maxLength={60}
        />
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
        <div className="form__actions">
          <button type="submit" className="button" disabled={update.isPending || !name.trim()}>
            {update.isPending ? 'Saving…' : 'Save changes'}
          </button>
          <Link to={teamPage}>Cancel</Link>
        </div>
      </form>
    </div>
  )
}
