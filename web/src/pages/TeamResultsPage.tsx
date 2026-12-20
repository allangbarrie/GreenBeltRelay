import { Link, useParams } from 'react-router'
import type { Schema } from '../api/client'
import { useCurrentEvent, useTeamResults } from '../api/queries'
import { FollowButton } from '../components/FollowButton'
import { Movement } from '../components/Movement'
import { ResultBadges } from '../components/ResultBadges'
import { ErrorMessage, Loading } from '../components/Status'
import { ordinal } from '../lib/ordinal'
import { penaltiesOf } from '../lib/penalties'
import { formatDuration, formatGap } from '../lib/time'

type StageRow = Schema<'TeamStageDto'>

/** One team's race, stage by stage: for spectators following a team. Public, and refreshed live as results come in. */
export function TeamResultsPage() {
  const teamId = Number(useParams().teamId)
  const results = useTeamResults(teamId)
  const penalties = penaltiesOf(useCurrentEvent().data)

  if (results.isPending) return <Loading />
  if (results.isError && !results.data) return <ErrorMessage error={results.error} />

  const team = results.data
  const run = team.stages.filter((s) => s.hasResults)
  const next = team.stages.find((s) => !s.hasResults)
  const latest = run.at(-1)

  return (
    <>
      <p className="breadcrumb">
        <Link to="/teams">Teams</Link>
      </p>
      <div className="page-heading">
        <h1>{team.team}</h1>
        <FollowButton team={{ id: team.teamId, name: team.team, eventId: team.eventId }} />
      </div>
      <p className="lede">
        {team.teamCategory}
        {latest && ` · after stage ${latest.stageNumber}, ${latest.stageName}`}
      </p>

      {run.length === 0 ? (
        <p>The race hasn't started yet. Results appear here as each stage comes in.</p>
      ) : (
        <>
          <dl className="stats stats--team">
            <div>
              <dt>Position</dt>
              <dd>{team.position ? ordinal(team.position) : '—'}</dd>
              <dd className="stats__note">{team.position ? `of ${team.teamCount} teams` : 'Not placed yet'}</dd>
            </div>
            <div>
              <dt>In {team.teamCategory}</dt>
              <dd>{team.categoryPosition ? ordinal(team.categoryPosition) : '—'}</dd>
              <Gap gap={team.behindCategoryLeader} placed={team.categoryPosition !== null} />
            </div>
            <div>
              <dt>Total</dt>
              <dd>{formatDuration(team.total)}</dd>
              <Gap gap={team.behindLeader} placed={team.position !== null} suffix=" behind the leader" />
            </div>
          </dl>

          {team.notEligible && (
            <div className="note">
              <p>
                {/* The reason may be the organisers' own words, so don't add a second full stop. */}
                <strong>No longer eligible for the team results:</strong> {team.notEligible.replace(/\.$/, '')}. The
                team can keep racing and keeps its place.
              </p>
            </div>
          )}

          {team.missingStages.length > 0 && (
            <div className="note note--warn">
              <p>
                No time yet for stage {team.missingStages.join(', ')}. The team is placed again once it has a time for every
                stage so far.
              </p>
            </div>
          )}

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th scope="col" className="num">
                    Stage
                  </th>
                  <th scope="col">Runner</th>
                  <th scope="col" className="hide-phone">
                    Finish
                  </th>
                  <th scope="col" className="num">
                    Time
                  </th>
                  <th scope="col" className="num hide-phone">
                    <abbr title="Place on this stage">Stage pos.</abbr>
                  </th>
                  <th scope="col" className="num group-start hide-phone">
                    Total
                  </th>
                  <th scope="col" className="num">
                    <abbr title="Overall position after this stage">Overall</abbr>
                  </th>
                </tr>
              </thead>
              <tbody>
                {run.map((stage, i) => (
                  <tr key={stage.stageId}>
                    <td className="num">
                      <Link to={`/stages/${stage.stageId}`}>
                        {stage.stageNumber}
                        <span className="visually-hidden"> results</span>
                      </Link>
                    </td>
                    <td className={`wrap-phone${stage.runner ? '' : ' muted'}`}>
                      {runnerName(stage)}
                      {stage.runnerCategory && <span className="muted hide-phone"> · {stage.runnerCategory}</span>}
                      {/* Phones: the finish under the runner. */}
                      <span className="cell-sub">{stage.stageName}</span>
                    </td>
                    <td className="hide-phone wrap">{stage.stageName}</td>
                    <td className="num">
                      {stage.countedTime ? formatDuration(stage.countedTime) : '—'}
                      <ResultBadges row={stage} penalties={penalties} />
                      <span className="cell-sub">{stagePlace(stage)}</span>
                    </td>
                    <td className="num hide-phone">{stagePlace(stage)}</td>
                    <td className="num group-start hide-phone">{formatDuration(stage.runningTotal)}</td>
                    <td className="num">
                      {stage.position ?? '—'} <Movement now={stage.position} before={i > 0 ? run[i - 1].position : null} />
                      <span className="cell-sub">{formatDuration(stage.runningTotal)}</span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {next && (
            <p className="muted">
              Next: stage {next.stageNumber}, {next.stageName}.
            </p>
          )}
          <p className="muted small">
            Each stage shows the team's place on that stage, its total so far, and its overall position after the stage.
            Times slower than the cutoff, early starts, runners who didn't finish and stages with no runner count as on
            the stage results pages.
          </p>
        </>
      )}
    </>
  )
}

function runnerName(stage: StageRow) {
  if (stage.noRunner) return 'No runner'
  if (stage.runner) return stage.runner
  return stage.countedTime ? 'Unknown runner' : 'No time yet'
}

/** "12th of 60" on the stage. */
function stagePlace(stage: StageRow) {
  return stage.stagePosition ? `${ordinal(stage.stagePosition)} of ${stage.stageEntries}` : ''
}

/** "+3:10 behind", or "Leading" for the leader; nothing while the team isn't placed. */
function Gap({ gap, placed, suffix = ' behind' }: { gap: string | null; placed: boolean; suffix?: string }) {
  if (!placed) return null
  const text = formatGap(gap)
  return <dd className="stats__note">{text ? `${text}${suffix}` : 'Leading'}</dd>
}
