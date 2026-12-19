import { describe, expect, it } from 'vitest'
import { isPublicPage } from './usage'

describe('isPublicPage', () => {
  it.each(['/', '/stages/12', '/leaderboard', '/mountains', '/records', '/teams'])('counts %s', (path) => {
    expect(isPublicPage(path)).toBe(true)
  })

  it.each(['/admin', '/admin/usage', '/login', '/teams/3', '/stages/abc', '/account'])('ignores %s', (path) => {
    expect(isPublicPage(path)).toBe(false)
  })
})
