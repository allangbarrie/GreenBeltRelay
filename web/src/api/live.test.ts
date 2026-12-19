import { QueryClient } from '@tanstack/react-query'
import { describe, expect, it, vi } from 'vitest'
import { invalidateForResults } from './live'

function setup() {
  const queryClient = new QueryClient()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const keysInvalidated = () => invalidate.mock.calls.map(([filters]) => filters?.queryKey)
  return { queryClient, keysInvalidated }
}

describe('invalidateForResults', () => {
  it('refreshes the stages that changed, the event’s standings and followed teams', async () => {
    const { queryClient, keysInvalidated } = setup()
    await invalidateForResults(queryClient, { eventId: 1, stageIds: [4, 5] })
    expect(keysInvalidated()).toEqual([
      ['stages', 4, 'results'],
      ['stages', 5, 'results'],
      ['events', 1, 'standings'],
      ['team-results'],
    ])
  })

  it('refreshes every stage when the message doesn’t say which', async () => {
    const { queryClient, keysInvalidated } = setup()
    await invalidateForResults(queryClient, { eventId: 1, stageIds: [] })
    expect(keysInvalidated()).toEqual([['stages'], ['events', 1, 'standings'], ['team-results']])
  })
})
