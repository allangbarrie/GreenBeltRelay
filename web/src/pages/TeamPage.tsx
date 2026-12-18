import { Link, useParams } from 'react-router'
import { useTeam } from '../api/queries'
import { ErrorMessage, Loading } from '../components/Status'

/** A team's runners and bibs. Read-only for now; adding and editing runners comes in phase 4. */
export function TeamPage() {
  const teamId = Number(useParams().teamId)
  const team = useTeam(teamId)

  if (team.isPending) return <Loading />
  if (team.isError) return <ErrorMessage error={team.error} />

  const { name, teamCategory, runners, bibs } = team.data
  const freeBibs = bibs.filter((b) => b.runnerId === null)

  return (
    <>
      <p className="breadcrumb">
        <Link to="/my-teams">My teams</Link>
      </p>
      <h1>{name}</h1>
      <p className="lede">{teamCategory}</p>

      <h2>Runners ({runners.length})</h2>
      {runners.length === 0 ? (
        <p>No runners added yet.</p>
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Category</th>
                <th scope="col" className="num">
                  Bib
                </th>
              </tr>
            </thead>
            <tbody>
              {runners.map((runner) => (
                <tr key={runner.id}>
                  <td>
                    {runner.firstName} {runner.lastName}
                  </td>
                  <td>{runner.category}</td>
                  <td className="num">{runner.bibNumber ?? '—'}</td>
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
