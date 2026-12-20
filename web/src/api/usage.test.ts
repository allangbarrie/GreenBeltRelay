import { describe, expect, it } from 'vitest'
import { countedPath } from './usage'

describe('countedPath', () => {
  it.each(['/', '/stages/12', '/leaderboard', '/teams', '/teams/3/results', '/privacy'])('counts %s as it is', (path) => {
    expect(countedPath(path)).toBe(path)
  })

  it.each(['/teams/3', '/teams/3/edit', '/teams/3/runners/new', '/teams/3/runners/57', '/teams/3/stages/2/correction'])('counts captain page %s under the team', (path) => {
    expect(countedPath(path)).toBe('/teams/3')
  })

  it.each(['/admin', '/admin/usage', '/mountains', '/records', '/login', '/forgot-password', '/teams/abc/results', '/teams/3/other', '/stages/abc', '/account'])('ignores %s', (path) => {
    expect(countedPath(path)).toBeNull()
  })
})
