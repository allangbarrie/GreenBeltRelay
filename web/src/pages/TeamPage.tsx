import { Link, useParams } from 'react-router'
import { useDeleteRunner, useTeam } from '../api/queries'
import { ErrorMessage, Loading } from '../components/Status'
import { formError } from '../lib/forms'
import { FormAlert } from '../components/Fields'

/** A team's runners and bibs, with the actions a captain (or administrator) can take. */
export function TeamPage() {
  const teamId = Number(useParams().teamId)
  const team = useTeam(teamId)
  const deleteRunner = useDeleteRunner()

  if (team.isPending) return <Loading />
  if (team.isError) return <ErrorMessage error={team.error} />

  const { name, teamCategory, runners, bibs, warnings } = team.data
  const freeBibs = bibs.filter((b) => b.runnerId === null)

  const remove = (runner: (typeof runners)[number]) => {
    if (window.confirm(`Remove ${runner.firstName} ${runner.lastName} from ${name}?`)) {
      deleteRunner.mutate(runner.id)
    }
  }

  return (
    <>
      <p className="breadcrumb">
        <Link to="/teams">Teams</Link>
      </p>
      <div className="page-heading">
        <div>
          <h1>{name}</h1>
          <p className="lede">{teamCategory}</p>
        </div>
        <Link to={`/teams/${teamId}/edit`} className="button button--quiet">
          Edit team
        </Link>
      </div>

      {/* The rules aren't enforced (a line-up changes up to race day), so this is a gentle note, not an error. */}
      {warnings.length > 0 && (
        <div className="note note--warn">
          {warnings.map((w) => (
            <p key={w}>{w}</p>
          ))}
        </div>
      )}

      <div className="section-heading">
        <h2>Runners ({runners.length})</h2>
        <Link to={`/teams/${teamId}/runners/new`} className="button">
          Add runner
        </Link>
      </div>
      <FormAlert message={formError(deleteRunner.error)} />

      {runners.length === 0 ? (
        <p>No runners added yet.</p>
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col" className="hide-phone">
                  Category
                </th>
                <th scope="col" className="num">
                  Bib
                </th>
                <th scope="col" className="hide-phone">
                  Early start
                </th>
                <th scope="col">
                  <span className="visually-hidden">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {runners.map((runner) => (
                <tr key={runner.id}>
                  <td className="wrap-phone">
                    {runner.firstName} {runner.lastName}
                    {/* Phones: category, and any early start, under the name. */}
                    <span className="cell-sub">
                      {runner.category}
                      {(runner.earlyStartSaturdayStage ?? runner.earlyStartSundayStage) !== null &&
                        ` · early start: ${earlyStartText(runner.earlyStartSaturdayStage, runner.earlyStartSundayStage)}`}
                    </span>
                  </td>
                  <td className="hide-phone">{runner.category}</td>
                  <td className="num">{runner.bibNumber ?? '—'}</td>
                  <td className="hide-phone">{earlyStartText(runner.earlyStartSaturdayStage, runner.earlyStartSundayStage)}</td>
                  <td className="actions">
                    <Link to={`/teams/${teamId}/runners/${runner.id}`} className="button button--quiet button--small">
                      Edit
                    </Link>
                    <button
                      type="button"
                      className="button button--quiet button--small button--danger-quiet"
                      onClick={() => remove(runner)}
                      disabled={deleteRunner.isPending}
                    >
                      Remove<span className="visually-hidden"> {runner.firstName} {runner.lastName}</span>
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <h2>Bibs</h2>
      <p>
        {bibs.length} issued
        {bibs.length > 0 && ` (${bibs[0].number}–${bibs[bibs.length - 1].number})`}, {freeBibs.length} not yet assigned
        {freeBibs.length > 0 && `: ${freeBibs.map((b) => b.number).join(', ')}`}.
      </p>
    </>
  )
}

/** "Stage 4", "Stages 4 and 15" or a dash: the stages the runner starts early on. */
function earlyStartText(saturdayStage: number | null, sundayStage: number | null) {
  const stages = [saturdayStage, sundayStage].filter((s) => s !== null)
  if (stages.length === 0) return '—'
  return stages.length === 1 ? `Stage ${stages[0]}` : `Stages ${stages[0]} and ${stages[1]}`
}
