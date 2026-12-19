import type { Penalties } from '../lib/penalties'
import { plusSeconds } from '../lib/penalties'
import { formatDuration } from '../lib/time'

interface Flags {
  recordedTime?: string | null
  cutoffApplied: boolean
  didNotFinish: boolean
  noRunner: boolean
  earlyStart: boolean
}

/** The labels after a counted time that explain why it isn't simply the time run: Cutoff, DNF, No runner, Early start. */
export function ResultBadges({ row, penalties }: { row: Flags; penalties: Penalties }) {
  return (
    <>
      {row.cutoffApplied && (
        <span
          className="badge badge--warn"
          title={row.recordedTime ? `Ran ${formatDuration(row.recordedTime)}: counts as the cutoff` : 'No time taken: counts as the cutoff'}
        >
          Cutoff
        </span>
      )}
      {row.didNotFinish && (
        <span className="badge badge--warn" title={`Did not finish: counts as the cutoff ${plusSeconds(penalties.didNotFinishSeconds)}`}>
          DNF
        </span>
      )}
      {row.noRunner && (
        <span className="badge badge--warn" title={`The team had no runner on this stage: counts as the cutoff ${plusSeconds(penalties.noRunnerSeconds)}`}>
          No runner
        </span>
      )}
      {row.earlyStart && (
        <span
          className="badge"
          title={`Started early: counts as the cutoff ${plusSeconds(penalties.earlyStartSeconds)}${row.recordedTime ? `. Ran ${formatDuration(row.recordedTime)}` : ''}`}
        >
          Early start
        </span>
      )}
    </>
  )
}
