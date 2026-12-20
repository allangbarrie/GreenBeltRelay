import { describe, expect, it } from 'vitest'
import { numberRanges } from './bibs'

describe('numberRanges', () => {
  it('joins runs of numbers', () => expect(numberRanges([10, 9, 1, 2, 3, 7])).toBe('1–3, 7, 9–10'))
  it('is empty for no numbers', () => expect(numberRanges([])).toBe(''))
})
