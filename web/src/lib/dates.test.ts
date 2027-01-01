import { describe, expect, it } from 'vitest'
import { formatWeekend } from './dates'

describe('formatWeekend', () => {
  it('gives the month once', () => expect(formatWeekend('2027-05-15')).toBe('Saturday 15 and Sunday 16 May'))
  it('gives both months when the weekend crosses into the next', () =>
    expect(formatWeekend('2025-05-31')).toBe('Saturday 31 May and Sunday 1 June'))
})
