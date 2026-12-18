import { describe, expect, it } from 'vitest'
import { DEFAULT_PENALTIES, penaltiesOf, plusSeconds } from './penalties'

describe('penalties', () => {
  it('reads as seconds added to the cutoff', () => {
    expect(plusSeconds(1)).toBe('+ 1 second')
    expect(plusSeconds(0)).toBe('+ 0 seconds')
    expect(plusSeconds(20)).toBe('+ 20 seconds')
  })

  it('falls back to the defaults until the event has loaded', () => {
    expect(penaltiesOf(undefined)).toBe(DEFAULT_PENALTIES)
    const penalties = { earlyStartSeconds: 5, didNotFinishSeconds: 6, noRunnerSeconds: 7 }
    expect(penaltiesOf({ penalties })).toBe(penalties)
  })
})
