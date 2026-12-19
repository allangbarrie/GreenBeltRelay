import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import type { Schema } from '../api/client'
import { useCategories, useSaveRunner, useStages, useTeam } from '../api/queries'
import { FormAlert, SelectField, TextField } from '../components/Fields'
import { ErrorMessage, Loading } from '../components/Status'
import { fieldErrors, formError } from '../lib/forms'

/** Add a runner (/teams/:teamId/runners/new) or edit one (/teams/:teamId/runners/:runnerId). */
export function RunnerFormPage() {
  const params = useParams()
  const teamId = Number(params.teamId)
  const runnerId = params.runnerId ? Number(params.runnerId) : undefined
  const team = useTeam(teamId)
  const categories = useCategories()
  const stages = useStages(team.data?.eventId)

  if (team.isPending || categories.isPending || stages.isPending) return <Loading />
  if (team.isError) return <ErrorMessage error={team.error} />
  if (categories.isError) return <ErrorMessage error={categories.error} />
  if (stages.isError) return <ErrorMessage error={stages.error} />

  const runner = runnerId === undefined ? undefined : team.data.runners.find((r) => r.id === runnerId)
  if (runnerId !== undefined && !runner) return <ErrorMessage error={new Error('Runner not found')} />

  // The form is a separate component so its state starts from the loaded data, with no effect needed to copy it in.
  return <RunnerForm team={team.data} categories={categories.data} stages={stages.data} runner={runner} />
}

interface RunnerFormProps {
  team: Schema<'TeamDetailDto'>
  categories: Schema<'CategoryDto'>[]
  stages: Schema<'StageDto'>[]
  runner?: Schema<'RunnerDto'>
}

function RunnerForm({ team, categories, stages, runner }: RunnerFormProps) {
  const navigate = useNavigate()
  const save = useSaveRunner(team.id, runner?.id)
  const [values, setValues] = useState({
    firstName: runner?.firstName ?? '',
    lastName: runner?.lastName ?? '',
    categoryId: runner?.categoryId.toString() ?? '',
    bibId: runner?.bibId?.toString() ?? '',
    earlyStartSaturdayStage: runner?.earlyStartSaturdayStage?.toString() ?? '',
    earlyStartSundayStage: runner?.earlyStartSundayStage?.toString() ?? '',
  })
  const set = <K extends keyof typeof values>(key: K, value: (typeof values)[K]) =>
    setValues((v) => ({ ...v, [key]: value }))

  // A bib can be chosen if nobody has it, or if it's this runner's own.
  const availableBibs = team.bibs.filter((b) => b.runnerId === null || b.runnerId === runner?.id)
  const errors = fieldErrors(save.error)
  const teamPage = `/teams/${team.id}`

  const submit = (e: FormEvent) => {
    e.preventDefault()
    save.mutate(
      {
        firstName: values.firstName.trim(),
        lastName: values.lastName.trim(),
        categoryId: Number(values.categoryId),
        bibId: values.bibId ? Number(values.bibId) : null,
        earlyStartSaturdayStage: values.earlyStartSaturdayStage ? Number(values.earlyStartSaturdayStage) : null,
        earlyStartSundayStage: values.earlyStartSundayStage ? Number(values.earlyStartSundayStage) : null,
      },
      { onSuccess: () => navigate(teamPage) },
    )
  }

  return (
    <div className="narrow">
      <p className="breadcrumb">
        <Link to={teamPage}>{team.name}</Link>
      </p>
      <h1>{runner ? `Edit ${runner.firstName} ${runner.lastName}` : 'Add a runner'}</h1>

      <form className="form" onSubmit={submit} noValidate>
        <FormAlert message={formError(save.error)} />
        <TextField
          label="First name"
          value={values.firstName}
          onChange={(e) => set('firstName', e.target.value)}
          error={errors.firstName}
          autoComplete="off"
          required
          maxLength={50}
        />
        <TextField
          label="Last name"
          value={values.lastName}
          onChange={(e) => set('lastName', e.target.value)}
          error={errors.lastName}
          autoComplete="off"
          required
          maxLength={50}
        />
        <SelectField
          label="Category"
          value={values.categoryId}
          onChange={(e) => set('categoryId', e.target.value)}
          error={errors.categoryId}
          required
        >
          <option value="" disabled>
            Choose a category
          </option>
          {categories.map((c) => (
            <option key={c.id} value={c.id}>
              {c.name}
            </option>
          ))}
        </SelectField>
        <SelectField
          label="Bib"
          value={values.bibId}
          onChange={(e) => set('bibId', e.target.value)}
          error={errors.bibId}
          hint={availableBibs.length === 0 ? 'All of this team’s bibs are assigned.' : undefined}
        >
          <option value="">Not assigned yet</option>
          {availableBibs.map((b) => (
            <option key={b.id} value={b.id}>
              {b.number}
            </option>
          ))}
        </SelectField>

        <fieldset className="fieldset">
          <legend>Early start</legend>
          <p className="field__hint">
            Runners who start early time themselves. Their time counts as the stage cutoff plus the early-start penalty (normally 1 second), whatever time they run.
            Choose the stage, so its timekeepers know not to wait for them at the start.
          </p>
          {(['Saturday', 'Sunday'] as const).map((day) => {
            const key = day === 'Saturday' ? 'earlyStartSaturdayStage' : 'earlyStartSundayStage'
            return (
              <SelectField
                key={day}
                label={day}
                value={values[key]}
                onChange={(e) => set(key, e.target.value)}
                error={errors[key]}
              >
                <option value="">Normal start</option>
                {stages
                  .filter((s) => s.day === day)
                  .map((s) => (
                    <option key={s.id} value={s.number}>
                      Starts early on stage {s.number}: {s.name}
                    </option>
                  ))}
              </SelectField>
            )
          })}
        </fieldset>

        <div className="form__actions">
          <button
            type="submit"
            className="button"
            disabled={save.isPending || !values.firstName.trim() || !values.lastName.trim() || !values.categoryId}
          >
            {save.isPending ? 'Saving…' : runner ? 'Save changes' : 'Add runner'}
          </button>
          <Link to={teamPage}>Cancel</Link>
        </div>
      </form>
    </div>
  )
}
