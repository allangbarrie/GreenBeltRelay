import { describe, expect, it } from 'vitest'
import { formatDuration, formatGap, parseDuration, toTimeSpan } from './time'

describe('parseDuration', () => {
  it.each([
    ['00:00:00', 0],
    ['01:22:30', 4950],
    ['1.03:41:05', 99665], // over 24 hours: .NET adds a day part
    ['01:22:30.5000000', 4950], // fractional seconds are dropped
    ['-00:01:00', -60],
  ])('%s -> %i seconds', (input, expected) => {
    expect(parseDuration(input)).toBe(expected)
  })

  it.each([null, undefined, '', 'abc', '1:2:3'])('rejects %s', (input) => {
    expect(parseDuration(input)).toBeNull()
  })
})

describe('formatDuration', () => {
  it('drops the leading zero on hours', () => {
    expect(formatDuration('01:02:04')).toBe('1:02:04')
  })

  it('keeps counting hours past 24 (the old app wrapped back to 3:41:05)', () => {
    expect(formatDuration('1.03:41:05')).toBe('27:41:05')
  })

  it('is blank when there is no value', () => {
    expect(formatDuration(null)).toBe('')
  })
})

describe('formatGap', () => {
  it('is blank for the leader', () => {
    expect(formatGap('00:00:00')).toBe('')
  })

  it('shows minutes and seconds under an hour', () => {
    expect(formatGap('00:01:18')).toBe('+1:18')
  })

  it('shows hours when needed', () => {
    expect(formatGap('01:02:05')).toBe('+1:02:05')
  })
})

describe('toTimeSpan', () => {
  it.each([
    ['1:02:44', '01:02:44'],
    ['01:02:44', '01:02:44'],
    [' 0:45:00 ', '00:45:00'],
    ['23:59:59', '23:59:59'],
  ])('%s -> %s', (input, expected) => {
    expect(toTimeSpan(input)).toBe(expected)
  })

  it.each(['', '45:00', '1:2:3', '1:60:00', '24:00:00', '0:00:00', 'soon'])('rejects "%s"', (input) => {
    expect(toTimeSpan(input)).toBeNull()
  })
})
