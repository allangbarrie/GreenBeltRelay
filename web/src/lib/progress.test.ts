import { describe, expect, it } from 'vitest'
import type { Schema } from '../api/client'
import { leaders, stageStates } from './progress'

const stages = [1, 2, 3, 4].map((number) => ({ id: number, number, name: `Place ${number}`, day: 'Saturday', cutoff: '01:00:00', isMountainStage: false }) as Schema<'StageDto'>)
const states = (withResults: number[]) => [...stageStates(stages, withResults).values()]

describe('stageStates', () => {
  it('picks out no stage before the first results', () => {
    expect(states([])).toEqual(['todo', 'todo', 'todo', 'todo'])
  })

  it('makes the stage after the latest results next', () => {
    expect(states([1, 2])).toEqual(['done', 'done', 'next', 'todo'])
  })

  it('does not call an earlier stage still waiting for results next', () => {
    expect(states([1, 3])).toEqual(['done', 'todo', 'done', 'next'])
  })

  it('has nothing next once every stage has results', () => {
    expect(states([1, 2, 3, 4])).toEqual(['done', 'done', 'done', 'done'])
  })
})

describe('leaders', () => {
  const row = (team: string, position: number | null, notEligible?: string) => ({ team, position, notEligible }) as Schema<'LeaderboardRowDto'>
  const names = (rows: Schema<'LeaderboardRowDto'>[]) => leaders(rows).map((r) => r.team)

  it('finds the team in first place', () => expect(names([row('A', 1), row('B', 2)])).toEqual(['A']))
  it('finds every team sharing first place', () => expect(names([row('A', 1), row('B', 1), row('C', 3)])).toEqual(['A', 'B']))
  it('passes over a team that is no longer eligible', () => expect(names([row('A', 1, 'DNF'), row('B', 2)])).toEqual(['B']))
  it('finds nobody when no team is placed', () => expect(names([row('A', null)])).toEqual([]))
})
