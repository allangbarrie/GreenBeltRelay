import { describe, expect, it } from 'vitest'
import type { Schema } from './client'
import { waitingForDecision } from './queries'

const team = (overrides: Partial<Schema<'TeamEligibilityDto'>>): Schema<'TeamEligibilityDto'> => ({
  teamId: 1,
  team: 'Canal Path AC',
  category: 'Mixed',
  out: null,
  toDecide: ['Sam Sample (bib 31) ran stage 14 without running a Saturday stage'],
  decision: 'None',
  note: null,
  notEligible: null,
  ...overrides,
})

describe('waitingForDecision', () => {
  it('counts undecided substitutions, but not for a team a result already rules out', () => {
    const dnf = 'Alex Smith (bib 45) didn’t finish stage 3'
    expect(waitingForDecision(undefined)).toBe(0)
    expect(waitingForDecision([team({}), team({ out: dnf, notEligible: dnf }), team({ decision: 'Allowed' }), team({ toDecide: [] })])).toBe(1)
  })
})
