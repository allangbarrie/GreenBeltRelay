import type { Schema } from '../api/client'

export type StageState = 'done' | 'next' | 'todo'

/**
 * How far the race has got, from the stages that have results. The next stage is the first one after the latest with
 * results: an earlier stage still waiting for its results has been run, so it isn't "next". Before the race has any
 * results, no stage is picked out.
 */
export function stageStates(stages: Schema<'StageDto'>[], withResults: number[]): Map<number, StageState> {
  const done = new Set(withResults)
  const latest = Math.max(0, ...withResults)
  const next = Math.min(...stages.map((s) => s.number).filter((number) => latest > 0 && number > latest))
  return new Map(stages.map(({ number }) => [number, done.has(number) ? 'done' : number === next ? 'next' : 'todo']))
}

/**
 * The teams in front: more than one if they're level. Teams no longer eligible for the team results are passed over,
 * as they can't win; they keep their place on the leaderboard, in grey.
 */
export function leaders(rows: Schema<'LeaderboardRowDto'>[]): Schema<'LeaderboardRowDto'>[] {
  const placed = rows.filter((row) => row.position !== null && !row.notEligible)
  const best = Math.min(...placed.map((row) => row.position!))
  return placed.filter((row) => row.position === best)
}
